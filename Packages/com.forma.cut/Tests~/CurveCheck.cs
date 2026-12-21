using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Forma.Cut;
using Forma.Cut.Editor;

public static class CurveCheck
{
    static void Check(bool pass,string label)
    {
        if(!pass) throw new Exception("FORMA FAILED "+label);
        Debug.Log("FORMA PASS "+label);
    }
    static string Ticket=>Path.Combine(Application.dataPath,"..","curve-ticket.txt");
    static WallDocument Read(WallAuthoring w)
    {
        if(!w.Read(out var doc,out var why)) throw new Exception(why);
        return doc;
    }
    static void Apply(WallAuthoring w,WallDocument doc)
    {
        if(!WallCommands.Apply(w,doc,w.Record.Revision,out var why)) throw new Exception(why);
    }
    static void MeshCheck(Mesh mesh)
    {
        var v=mesh.vertices;
        var t=mesh.triangles;
        var edges=new Dictionary<(Vector3,Vector3),int>();
        void Edge(Vector3 a,Vector3 b)
        {
            var k=edges.ContainsKey((b,a))?(b,a):(a,b);
            edges.TryGetValue(k,out int n);
            edges[k]=n+1;
        }
        for(int i=0;i<t.Length;i+=3)
        {
            var a=v[t[i]];var b=v[t[i+1]];var c=v[t[i+2]];
            if(!(Vector3.Cross(b-a,c-a).sqrMagnitude>0)) throw new Exception("Degenerate face at "+a);
            Edge(a,b); Edge(b,c); Edge(c,a);
        }
        if(edges.Values.Any(n=>n!=2)) throw new Exception("Open seam");
    }
    public static void Run()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var w=WallCommands.CreateWall();
        WallCommands.Add(w,OpeningKind.Door,out _,out _);
        WallCommands.Add(w,OpeningKind.Window,out _,out _);
        var path="Assets/Curve"+Guid.NewGuid().ToString("N");
        foreach(Shape kind in Enum.GetValues(typeof(Shape)))
        {
            var sample=Read(w);
            var shape=sample.openings[1];
            shape.ShapeAs(kind,7);
            Check(sample.Validate(out var why),"shape "+kind+" "+why);
            var mesh=new Mesh();
            WallMesh.Build(sample,mesh);
            MeshCheck(mesh);
            UnityEngine.Object.DestroyImmediate(mesh);
            shape.Mirror(true);
            Check(sample.Validate(out _) && shape.Outline().All(p=>p.x>=3.9999f && p.x<=5.0001f),"mirrored "+kind);
            if(kind>=Shape.Modern)
            {
                var preset=ScriptableObject.CreateInstance<OpeningPreset>();
                preset.Capture(shape);
                AssetDatabase.CreateAsset(preset,path+kind+".asset");
            }
        }
        var doc=Read(w);
        var arch=doc.openings[0];
        arch.ShapeAs(Shape.Arch);
        arch.Resize(new Vector2(1.6f,2.4f));
        arch.chordError=.02f;
        Apply(w,doc);
        var anchors=arch.points.ToArray();
        int coarse=arch.Outline().Length;
        arch.chordError=.0005f;
        Apply(w,doc);
        Check(arch.Outline().Length>coarse && arch.points.SequenceEqual(anchors) && arch.Size==new Vector2(1.6f,2.4f),"resolution changes samples only");
        var expected=arch.Outline();
        arch.Mirror(true);
        Check(expected.All(p=>arch.Outline().Any(v=>Vector2.Distance(v,new Vector2(3.6f-p.x,p.y))<.00001f)),"arc reflection preserves endpoints");
        doc=Read(w);
        var circle=doc.openings[1];
        circle.ShapeAs(Shape.Circle);
        circle.chordError=.001f;
        var loop=circle.Outline();
        var center=circle.origin+circle.Size*.5f;
        Check(loop.Select((p,i)=>.5f-Vector2.Distance(center,(p+loop[(i+1)%loop.Length])*.5f)).Max()<=.00101f,"circle chord error bounded");
        Apply(w,doc);
        MeshCheck(w.Surface.GetComponent<MeshFilter>().sharedMesh);
        Check(w.Surface.GetComponent<MeshCollider>().sharedMesh==w.Surface.GetComponent<MeshFilter>().sharedMesh,"curved wall render and collider agree");
        circle.segmentLimit=5;
        Check(!doc.Validate(out var error) && error.Contains("cap"),"insufficient cap reported");
        Check(!WallCommands.Apply(w,doc,w.Record.Revision,out _) && Read(w).openings[1].Limit==512,"invalid cap leaves source unchanged");
        Undo.PerformUndo();
        Check(!Read(w).openings[1].points.Any(p=>p.curved),"undo curve");
        Undo.PerformRedo();
        Check(Read(w).openings[1].points.All(p=>p.conic),"redo curve");
        var trace=new List<Vector2>{new Vector2(4,1),new Vector2(4,2),new Vector2(4.5f,2.004f),new Vector2(5,2),new Vector2(5,1)};
        var simplified=Opening.Simplify(trace,.01f);
        Check(simplified.Length==4 && WallLoop.Simple(simplified,.00001f),"clockwise freehand trace simplified and oriented");
        Check(Opening.Simplify(trace,.001f).Length==5,"trace tolerance retains detail");
        var custom=Read(w);
        custom.openings[1].Trace(trace,.01f);
        Check(custom.Validate(out _),"freehand replacement");
        var point=custom.openings[1].points;
        point[0].curved=true;
        point[0].outHandle=new Vector2(0,2);
        point[1].inHandle=new Vector2(0,2);
        Check(!custom.Validate(out _),"post-tessellation crossing rejected");
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene,path+".unity");
        File.WriteAllLines(Ticket,new[]{path,w.Record.Payloads[0].base64});
    }
    public static void Reload()
    {
        var ticket=File.ReadAllLines(Ticket);
        EditorSceneManager.OpenScene(ticket[0]+".unity");
        var w=GameObject.Find("Forma Wall").GetComponent<WallAuthoring>();
        w.Refresh();
        var doc=Read(w);
        var o=doc.openings[0];
        Check(w.Record.Payloads[0].base64==ticket[1] && o.Size==new Vector2(1.6f,2.4f) && o.points.Length==5,"exact arch source retained after restart");
        var controls=o.points.ToArray();
        o.chordError=.005f;
        Apply(w,doc);
        Check(Read(w).openings[0].points.SequenceEqual(controls),"post-reopen resolution preserves controls");
        foreach(Shape kind in Enum.GetValues(typeof(Shape)))
        {
            if(kind<Shape.Modern) continue;
            var asset=AssetDatabase.LoadAssetAtPath<OpeningPreset>(ticket[0]+kind+".asset");
            string id=o.id;
            asset.LoadInto(o);
            Check(id==o.id && doc.Validate(out _) && !asset.Read().points.Any(a=>o.points.Any(b=>b.id==a.id)),"saved preset "+kind);
        }
    }
}
