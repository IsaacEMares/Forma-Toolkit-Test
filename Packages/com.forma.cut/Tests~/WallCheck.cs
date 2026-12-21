using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UIElements;
using Forma;
using Forma.Editor;
using Forma.Cut;
using Forma.Cut.Editor;

public static class WallCheck
{
    static void Check(bool pass,string label)
    {
        if(!pass) throw new Exception("FORMA FAILED "+label);
        Debug.Log("FORMA PASS "+label);
    }
    static WallDocument Doc(WallAuthoring w)
    {
        if(!w.Read(out var d,out var why)) throw new Exception(why);
        return d;
    }
    static Mesh MeshOf(WallAuthoring w)=>w.Surface.GetComponent<MeshFilter>().sharedMesh;
    static float Area(Mesh m,int slot)
    {
        var p=m.vertices;
        var t=m.GetTriangles(slot);
        float a=0;
        for(int i=0;i<t.Length;i+=3) a+=Vector3.Cross(p[t[i+1]]-p[t[i]],p[t[i+2]]-p[t[i]]).magnitude*.5f;
        return a;
    }
    static bool Solid(WallAuthoring w,float x,float y)
    {
        Physics.SyncTransforms();
        return w.Surface.GetComponent<MeshCollider>().Raycast(new Ray(w.transform.TransformPoint(x,y,-1),
            w.transform.forward),out _,3);
    }
    static string Ticket=>Path.Combine(Application.dataPath,"..","wall-fixture.txt");
    public static void Run()
    {
        FormaHub.Open();
        var hub=EditorWindow.GetWindow<FormaHub>();
        if(hub.rootVisualElement.childCount==0) hub.CreateGUI();
        Check(hub.rootVisualElement.Query<Label>().ToList().Any(v=>v.text=="Shape Cutter wall"),"installed Hub command");
        hub.Close();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var example=WallCommands.CreateWall(true);
        Check(example.Proxies.Length==3 && !Solid(example,1.6f,1) && !Solid(example,3,1) && !Solid(example,4.5f,1.5f),"example wall with three cuts");
        Undo.PerformUndo();
        Check(!example,"one Undo removes example");
        var w=WallCommands.CreateWall();
        var mesh=MeshOf(w);
        Check(mesh && mesh.subMeshCount==4 && Area(mesh,0)==18 && Area(mesh,2)==0,"plain wall");
        Check(w.Surface.GetComponent<MeshRenderer>().sharedMaterials.All(m=>m),"default materials");
        Check(WallCommands.Add(w,OpeningKind.Door,out var door,out _),"floor door");
        Check(WallCommands.Add(w,OpeningKind.Window,out var window,out _),"window");
        Check(Math.Abs(Area(mesh,0)-14.36f)<.0001f && Math.Abs(Area(mesh,1)-14.36f)<.0001f,"fixture areas 14.36");
        Check(Math.Abs(Area(mesh,2)-2.88f)<.0001f,"door jambs and head plus four window reveals");
        Check(!Solid(w,1.6f,1) && !Solid(w,4.5f,1.5f) && Solid(w,4.5f,.5f),"door window and sill collider");
        Check(!Physics.Raycast(new Vector3(1.6f,-.2f,.15f),Vector3.up,.5f),"no threshold");
        var doc=Doc(w);
        var copy=new Mesh();
        doc.openings.Reverse();
        WallMesh.Build(doc,copy);
        Check(copy.vertices.SequenceEqual(mesh.vertices) && copy.triangles.SequenceEqual(mesh.triangles),"deterministic mesh independent of order");
        UnityEngine.Object.DestroyImmediate(copy);
        doc.openings[0].origin=doc.openings[1].origin+Vector2.one*.1f;
        Check(!WallCommands.Apply(w,doc,w.Record.Revision,out _) && Solid(w,3,1),"overlap rejected");
        doc=Doc(w);
        doc.openings[0].origin.x=doc.Tolerance*.5f;
        Check(!doc.Validate(out _),"tiny web blocked");
        doc=Doc(w);
        doc.width=float.NaN;
        Check(!doc.Validate(out _),"nonfinite dimensions blocked");
        doc=Doc(w);
        doc.openings[0].points[2].xy.x=-1;
        Check(!doc.Validate(out _),"invalid profile blocked");
        Check(WallCommands.Add(w,OpeningKind.Door,out var second,out var msg),"second door "+msg);
        var secondId=second.Id;
        Check(!Solid(w,3,1) && w.Proxies.Length==3,"three source openings and handles");
        Undo.PerformUndo();
        Check(w.Proxies.Length==2 && Doc(w).openings.Count==2 && Solid(w,3,1),"undo opening and proxy");
        Undo.PerformRedo();
        Check(w.Proxies.Length==3 && w.Proxies.Any(p=>p.Id==secondId) && !Solid(w,3,1),"redo opening and proxy");
        door.transform.localPosition=Vector3.up*20;
        w.Refresh();
        Check(door.transform.localPosition==Vector3.right,"source wins over handle transform");
        var id=window.Id;
        Undo.DestroyObjectImmediate(window.gameObject);
        WallCommands.Repair(w);
        WallCommands.Repair(w);
        Check(w.Proxies.Count(p=>p.Id==id)==1 && Doc(w).openings.Count==3,"repair missing proxy without duplicate cut");
        w.transform.SetPositionAndRotation(new Vector3(4,1,3),Quaternion.Euler(0,47,0));
        Check(!Solid(w,3,1) && Solid(w,5.5f,1),"rotated wall collision");
        doc=Doc(w);
        var disabled=doc.openings.First(o=>o.id==secondId);
        disabled.enabled=false;
        Check(WallCommands.Apply(w,doc,w.Record.Revision,out _) && Solid(w,3,1) && !Solid(w,1.6f,1) &&
            !Solid(w,4.5f,1.5f),"disable one door only");
        var path="Assets/Wall"+Guid.NewGuid().ToString("N")+".unity";
        EditorSceneManager.SaveScene(scene,path);
        File.WriteAllLines(Ticket,new[]{path,secondId,disabled.points[2].id});
    }
    public static void Reopen()
    {
        var lines=File.ReadAllLines(Ticket);
        EditorSceneManager.OpenScene(lines[0]);
        var w=GameObject.Find("Forma Wall").GetComponent<WallAuthoring>();
        w.Refresh();
        var doc=Doc(w);
        var o=doc.openings.Single(v=>v.id==lines[1]);
        Check(!o.enabled && o.points[2].id==lines[2] && o.points.Length==4 && w.Proxies.Length==3,"persistent controls after restart");
        Check(Solid(w,3,1) && !Solid(w,4.5f,1.5f) && !Solid(w,1.6f,1),"only disabled doorway filled after reopen");
        o.enabled=true;
        Check(WallCommands.Apply(w,doc,w.Record.Revision,out _) && !Solid(w,3,1),"re-enable without redrawing");
        int prior=w.Record.Revision;
        var next=Doc(w);
        next.openings[0].origin.x=.7f;
        Check(WallCommands.Apply(w,next,prior,out _) && !WallCommands.Apply(w,doc,prior,out _),"stale wall edit rejected");
        Undo.PerformUndo();
        Check(w.Proxies.First(v=>v.Id==doc.openings[0].id).transform.localPosition==Vector3.right,"undo restores proxy origin");
        var extra=UnityEngine.Object.Instantiate(w.Proxies[0],w.transform);
        w.Refresh();
        Check(Doc(w).openings.Count==3 && Math.Abs(Area(MeshOf(w),0)-11.72f)<.0001f,"duplicate proxy cannot subtract twice");
        UnityEngine.Object.DestroyImmediate(extra.gameObject);
        var clone=UnityEngine.Object.Instantiate(w);
        clone.Refresh();
        Check(MeshOf(clone)!=MeshOf(w),"independent derived meshes");
        var d=Doc(clone);
        d.width=8;
        Check(WallCommands.Apply(clone,d,clone.Record.Revision,out _) && MeshOf(clone).bounds.size.x==8 &&
            MeshOf(w).bounds.size.x==6,"copy edit isolated");
    }
}

