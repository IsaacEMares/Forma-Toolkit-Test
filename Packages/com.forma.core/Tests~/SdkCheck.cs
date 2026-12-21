using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Forma;
using Forma.Editor;

public static class SdkCheck
{
    const string Id="example.frame";
    static string Ticket=>Path.Combine(RecoveryJournal.Root,"sdk-fixture.txt");
    static void Check(bool ok,string label)
    {
        if(!ok) throw new Exception("FORMA FAILED "+label);
        Debug.Log("FORMA PASS "+label);
    }
    static bool Prepare(FormaRecord r,string input,out FormaTransaction tx)=>
        FormaSdk.Prepare(r,Id,CapabilityKind.Command,"margin",1,input,r.Revision,out tx,out _);
    static bool Loaded()=>AppDomain.CurrentDomain.GetAssemblies().Any(a=>a.GetType("Forma.Sample.FrameProvider")!=null);
    static FormaRecord Open()
    {
        string[] fixture=File.ReadAllLines(Ticket);
        EditorSceneManager.OpenScene(fixture[0]);
        var r=GameObject.Find("SDK fixture").GetComponent<FormaRecord>();
        Check(r.Payloads.Count==1 && r.Payloads[0].providerId==Id && r.Payloads[0].format==1 &&
            r.Payloads[0].base64==fixture[1],"exact opaque payload on disk");
        return r;
    }
    public static void Install()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var record=new GameObject("SDK fixture").AddComponent<FormaRecord>();
        string path="Assets/SDK"+Guid.NewGuid().ToString("N")+".unity";
        EditorSceneManager.SaveScene(scene,path);
        var p=FormaSdk.Find(Id);
        Check(Loaded() && p!=null && p.Capabilities.Select(c=>c.Kind).Distinct().Count()==5,"five registered capability kinds");
        Check(!Prepare(record,"-3",out _) && record.Revision==0,"invalid command blocked");
        Check(!Prepare(record,"bad",out _) && record.Revision==0,"provider exception contained");
        Check(Prepare(record,"0.375",out var edit) && record.Payloads.Count==0,"command preview is detached");
        Check(edit.Commit(out _,out _) && record.Payloads.Count==1,"commit provider envelope");
        Undo.PerformUndo();
        Check(record.Payloads.Count==0 && record.Revision==0,"undo provider write");
        Undo.PerformRedo();
        Check(record.Payloads.Count==1 && record.Revision==1,"redo provider write");
        Check(!FormaSdk.Inspect(record,Id,"summary",2,out _),"unknown inspector API refused");
        Check(FormaSdk.Prepare(record,Id,CapabilityKind.Bake,"preset",1,"",1,out var bake,out _) &&
            bake.Commit(out _,out _) && File.ReadAllBytes(Path.Combine(bake.OutputDirectory,"0.bin")).SequenceEqual(record.Payloads[0].Bytes()),
            "bake uses journaled output");
        EditorSceneManager.SaveScene(scene);
        Directory.CreateDirectory(RecoveryJournal.Root);
        File.WriteAllLines(Ticket,new[]{path,record.Payloads[0].base64});
    }
    sealed class Binary : IFormaCodec
    {
        public object Create()=>new byte[]{0,255,0};
        public object Read(int format,byte[] bytes)=>bytes;
        public byte[] Write(object value)=>(byte[])value;
    }
    static FormaProvider Reader(int min,int max)=>new FormaProvider(Id,1,AdapterArea.ExternalFormat,min,max,new Binary(),
        Capability.Inspector("size",1,v=>((byte[])v).Length.ToString()),
        Capability.Command("reset",1,(v,s)=>new byte[]{0,1,255},"Use replace v2."));
    public static void Missing()
    {
        Check(!Loaded() && FormaSdk.Find(Id)==null,"plugin type and registration absent");
        var r=Open();
        string payload=r.Payloads[0].base64;
        Check(FormaSdk.Status(r.Payloads[0]).Contains("unavailable") && !Prepare(r,"1",out _),"missing provider stays read-only");
        Check(RecordIdentity.SetParameter(r,"height",2.75f,r.Revision),"unrelated Core tool works");
        EditorSceneManager.SaveScene(r.gameObject.scene);
        Check(r.Payloads[0].base64==payload,"save while plugin absent");
        using(FormaSdk.Register(Reader(2,3)))
            Check(!FormaSdk.Inspect(r,Id,"size",1,out _),"reader rejects obsolete data");
        using(FormaSdk.Register(Reader(1,2)))
            Check(FormaSdk.Inspect(r,Id,"size",1,out _) &&
                !FormaSdk.Prepare(r,Id,CapabilityKind.Command,"reset",1,"",r.Revision,out _,out _),"legacy read without implicit upgrade");
        using(FormaSdk.Register(Reader(1,1)))
        {
            var newer=new ProviderPayload{providerId=Id,format=2,base64=payload};
            Check(!FormaSdk.Find(Id).Reads(2) && FormaSdk.Status(newer).Contains("read-only"),"older reader preserves future data");
            bool duplicate=false;
            try { FormaSdk.Register(Reader(1,1)); } catch(InvalidOperationException){duplicate=true;}
            Check(duplicate,"duplicate registration refused");
        }
        bool unsupported=false;
        try { FormaSdk.Register(new FormaProvider("future",2,AdapterArea.Camera,1,1,new Binary())); }
        catch(NotSupportedException) { unsupported=true; }
        Check(unsupported && FormaSdk.Find("future")==null,"unsupported SDK rejected");
        var first=Reader(1,1);
        var lease=FormaSdk.Register(first);
        Check(FormaSdk.Prepare(r,Id,CapabilityKind.Command,"reset",1,"",r.Revision,out var tx,out var note) &&
            note=="Use replace v2.","deprecation surfaced");
        lease.Dispose();
        using(FormaSdk.Register(first))
            Check(!tx.Commit(out _,out _) && r.Payloads[0].base64==payload,"re-register invalidates pending edit");
        var other=new GameObject("Future fixture").AddComponent<FormaRecord>();
        using(FormaSdk.Register(Reader(1,2)))
        {
            Check(FormaSdk.Prepare(other,Id,CapabilityKind.Command,"reset",1,"",0,out var binary,out _) &&
                binary.Commit(out _,out _) && other.Payloads[0].Bytes().SequenceEqual(new byte[]{0,1,255}),
                "binary payload with null and non-UTF8 byte");
        }
        using(FormaSdk.Register(Reader(1,1)))
        {
            Check(!FormaSdk.Inspect(other,Id,"size",1,out _) &&
                !FormaSdk.Prepare(other,Id,CapabilityKind.Command,"reset",1,"",1,out _,out _) &&
                other.Payloads[0].format==2 && other.Revision==1,"actual newer payload blocks older provider");
        }
        foreach(AdapterArea area in Enum.GetValues(typeof(AdapterArea)))
        {
            var provider=new FormaProvider("fixture."+area,1,area,1,1,new Binary());
            using(FormaSdk.Register(provider))
                Check(FormaSdk.Adapters(area).Contains(provider) &&
                    !FormaSdk.Adapters(area==AdapterArea.Camera?AdapterArea.Rendering:AdapterArea.Camera).Contains(provider),
                    "isolated adapter "+area);
        }
    }
    public static void Reinstall()
    {
        Check(Loaded() && FormaSdk.Find(Id)!=null,"provider restored");
        var r=Open();
        Check(FormaSdk.Inspect(r,Id,"summary",1,out var text) && text=="Brass • 黄銅 / 0.375 m","reinstalled settings decoded");
        Check(r.TryRead("height",out var h) && h==2.75f,"unrelated edit survived");
        Check(Prepare(r,"0.5",out var edit) && edit.Commit(out _,out _) && r.Payloads.Count==1,"provider editable after reinstall");
    }
}

