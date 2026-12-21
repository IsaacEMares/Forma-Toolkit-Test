using System;
using System.Linq;
using System.Reflection;
using Forma.Cut;
using Forma.Cut.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Run in an isolated project with graphics enabled and no -quit.
public sealed class ReloadProbe : EditorWindow
{
    [SerializeField] UnityEditor.Editor inspector;
    [SerializeField] string payload;
    [SerializeField] int revision;
    const string Ticket="Forma.ReloadProbe.Active";
    FieldInfo Field(string name)=>inspector.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic);
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var wall=WallCommands.CreateWall(true);
        wall.Read(out var d,out _);
        var niche=d.openings[2];
        niche.depthMode=DepthMode.Recess;
        niche.recessDepth=.15f;
        niche.framed=true;
        niche.frameWidth=.06f;
        niche.frameThickness=.025f;
        if(!WallCommands.Apply(wall,d,wall.Record.Revision,out var error)) throw new Exception(error);
        var probe=GetWindow<ReloadProbe>();
        probe.inspector=UnityEditor.Editor.CreateEditor(wall.Proxies.First(p=>p.Id==niche.id));
        probe.payload=wall.Record.Payloads[0].base64;
        probe.revision=wall.Record.Revision;
        probe.Field("proposalRevision").SetValue(probe.inspector,probe.revision);
        probe.Show();
        GetWindow<SceneView>().Focus();
        SessionState.SetBool(Ticket,true);
        EditorUtility.RequestScriptReload();
    }
    [InitializeOnLoadMethod]
    static void Resume()
    {
        if(!SessionState.GetBool(Ticket,false)) return;
        SessionState.SetBool(Ticket,false);
        EditorApplication.delayCall+=()=> {
            try { GetWindow<SceneView>().Focus(); EditorApplication.delayCall+=Test; }
            catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        };
    }
    static void Test()
    {
            try { Resources.FindObjectsOfTypeAll<ReloadProbe>().Single().Verify(); }
            catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
    [NonSerialized] bool checking;
    [NonSerialized] Exception failure;
    [NonSerialized] int draws;
    void OnGUI()
    {
        if(!checking) return;
        try { inspector.OnInspectorGUI(); draws++; }
        catch(Exception e) { failure=e; }
    }
    void Draw()
    {
        checking=true;
        int before=draws;
        var scene=GetWindow<SceneView>();
        void DrawInspector(SceneView v)
        {
            if(v!=scene || Event.current.type!=EventType.Layout) return;
            Handles.BeginGUI();
            try { OnGUI(); }
            finally { Handles.EndGUI(); }
        }
        SceneView.duringSceneGui+=DrawInspector;
        try { scene.SendEvent(new Event{type=EventType.MouseDown,button=0,mousePosition=new Vector2(100,120)}); }
        finally { SceneView.duringSceneGui-=DrawInspector; }
        checking=false;
        if(failure!=null) { Debug.LogException(failure); throw new Exception("Inspector failed"); }
        if(before==draws) throw new Exception("No Inspector draw");
    }
    void Verify()
    {
        var proxy=(OpeningProxy)inspector.target;
        var wall=proxy.Wall;
        var field=Field("rejected");
        Debug.Log("FORMA reload rejected null="+(field.GetValue(inspector)==null));
        Draw();
        if(field.GetValue(inspector)!=null || Field("proposal").GetValue(inspector)!=null) throw new Exception("Preview survived reload");
        Debug.Log("FORMA PASS selected opening after script reload");
        wall.Read(out var d,out _);
        d.openings.RemoveAll(o=>o.id==proxy.Id);
        Field("proposalRevision").SetValue(inspector,revision);
        field.SetValue(inspector,d);
        Draw();
        if(field.GetValue(inspector)!=null) throw new Exception("Stale rejected edit");
        Debug.Log("FORMA PASS missing opening drops stale edit");
        wall.Read(out d,out _);
        var o=d.openings.First(x=>x.id==proxy.Id);
        o.points[3].xy=new Vector2(1.2f,.5f);
        field.SetValue(inspector,d);
        Field("proposalRevision").SetValue(inspector,revision);
        Draw();
        if(field.GetValue(inspector)==null) throw new Exception("Real invalid edit lost");
        Debug.Log("FORMA PASS genuine invalid edit remains repairable");
        wall.Refresh();
        if(wall.Issue!=null || wall.Record.Revision!=revision || wall.Record.Payloads[0].base64!=payload ||
            wall.Surface.GetComponent<MeshCollider>().sharedMesh.subMeshCount!=5) throw new Exception("Wall changed");
        Debug.Log("FORMA PASS framed niche, collision and revision preserved");
        DestroyImmediate(inspector);
        Close();
        EditorApplication.Exit(0);
    }
}
