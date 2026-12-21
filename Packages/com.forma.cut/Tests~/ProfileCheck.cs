using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Forma.Cut;
using Forma.Cut.Editor;

public static class ProfileCheck
{
    static void Check(bool ok,string label)
    {
        if(!ok) throw new Exception("FORMA FAILED "+label);
        Debug.Log("FORMA PASS "+label);
    }
    static bool Near(float a,float b)=>Math.Abs(a-b)<.0001f;
    static string Ticket=>Path.Combine(Application.dataPath,"..","profile-ticket.txt");
    static WallDocument Read(WallAuthoring w)
    {
        if(!w.Read(out var doc,out var why)) throw new Exception(why);
        return doc;
    }
    static void Apply(WallAuthoring w,WallDocument d)
    {
        if(!WallCommands.Apply(w,d,w.Record.Revision,out var why)) throw new Exception(why);
    }
    static bool Solid(WallAuthoring w,float x,float y)
    {
        Physics.SyncTransforms();
        return w.Surface.GetComponent<MeshCollider>().Raycast(new Ray(w.transform.TransformPoint(x,y,-1),w.transform.forward),out _,3);
    }
    static void CheckMesh(Mesh mesh,float expected)
    {
        var v=mesh.vertices; var tex=mesh.uv;
        float volume=0,area=0;
        var edges=new Dictionary<(Vector3,Vector3),int>();
        void Count(Vector3 a,Vector3 b)
        {
            var key=(a,b);
            if(edges.ContainsKey((b,a))) key=(b,a);
            edges.TryGetValue(key,out int n);
            edges[key]=n+1;
        }
        bool uv=true;
        for(int slot=0;slot<mesh.subMeshCount;slot++)
        {
            var t=mesh.GetTriangles(slot);
            for(int i=0;i<t.Length;i+=3)
            {
                var a=v[t[i]]; var b=v[t[i+1]]; var c=v[t[i+2]];
                var normal=Vector3.Cross(b-a,c-a);
                if(normal.sqrMagnitude==0) throw new Exception("Degenerate triangle");
                if(slot==0) area+=normal.magnitude*.5f;
                if(slot<2) uv&=tex[t[i]]==(Vector2)a;
                volume+=Vector3.Dot(a,Vector3.Cross(b,c))/6;
                Count(a,b); Count(b,c); Count(c,a);
            }
        }
        Check(edges.Values.All(n=>n==2),"closed solid edge incidence");
        Check(uv && Near(area,expected) && Near(volume,expected*.3f),"area "+area+" volume "+volume+" UVs");
    }
    public static void Run()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var w=WallCommands.CreateWall();
        WallCommands.Add(w,OpeningKind.Door,out var proxy,out _);
        WallCommands.Add(w,OpeningKind.Window,out _,out _);
        var doc=Read(w);
        doc.openings[1].overrides.Add("manualTrim");
        Apply(w,doc);
        var original=w.Record.Payloads[0].base64;
        var door=doc.openings[0];
        string window=JsonUtility.ToJson(doc.openings[1]);
        var ids=door.points.Select(p=>p.id).ToArray();
        int edge=door.Step(1,.9f,1.3f,.25f);
        Check(door.points.Length==8 && ids.All(id=>door.points.Any(p=>p.id==id)),"four extra corners and original IDs");
        Check(door.points[2].parentStart==ids[1] && door.points[5].parentEnd==ids[2] &&
            Near(door.points[2].fraction,.9f/2.2f),"parent interval retained");
        Check(door.IsStep(edge) && Near(door.Offset(edge),.25f) && door.Outward(edge)==Vector2.right,"positive offset enters solid");
        Check(door.points[1].xy==new Vector2(1.2f,0) && door.points[6].xy==new Vector2(1.2f,2.2f) &&
            door.points[3].xy==new Vector2(1.45f,.9f) && door.points[4].xy==new Vector2(1.45f,1.3f) &&
            Enumerable.Range(0,8).All(i=>door.Edge(i).x==0 || door.Edge(i).y==0),"fixed ends and no diagonal taper");
        Apply(w,doc);
        CheckMesh(w.Surface.GetComponent<MeshFilter>().sharedMesh,14.26f);
        Check(!Solid(w,2.44f,1.1f) && Solid(w,2.46f,1.1f) && Solid(w,2.3f,.8f) && Solid(w,2.3f,1.4f),"stepped collider");
        Check(!Physics.CapsuleCast(new Vector3(1.6f,.4f,-1),new Vector3(1.6f,1.4f,-1),.4f,Vector3.forward,2),"capsule clearance");
        Undo.PerformUndo();
        Check(w.Record.Payloads[0].base64==original && Solid(w,2.3f,1.1f),"exact undo of all four corners");
        Undo.PerformRedo();
        Check(Read(w).openings[0].points.Length==8 && !Solid(w,2.3f,1.1f),"redo restores step");
        var path="Assets/Stepped"+Guid.NewGuid().ToString("N")+".unity";
        EditorSceneManager.SaveScene(scene,path);
        File.WriteAllLines(Ticket,new[]{path,door.points[edge].id,window});
        var disabled=Read(w);
        disabled.openings[0].enabled=false;
        Apply(w,disabled);
        Check(Solid(w,1.6f,1.1f) && !Solid(w,4.5f,1.5f),"disable stepped door preserves window");
    }
    public static void Reload()
    {
        var ticket=File.ReadAllLines(Ticket);
        EditorSceneManager.OpenScene(ticket[0]);
        var w=GameObject.Find("Forma Wall").GetComponent<WallAuthoring>();
        w.Refresh();
        var doc=Read(w);
        var o=doc.openings[0];
        int edge=Array.FindIndex(o.points,p=>p.id==ticket[1]);
        Check(o.IsStep(edge) && JsonUtility.ToJson(doc.openings[1])==ticket[2],"restart preserves step ID and manual window override");
        o.Extrude(edge,-.25f);
        Apply(w,doc);
        Check(Solid(w,2.05f,1.1f) && !Solid(w,1.94f,1.1f),"reversed step protrudes into door");
        CheckMesh(w.Surface.GetComponent<MeshFilter>().sharedMesh,14.46f);
        o.Extrude(edge,0);
        Check(o.points.Length==6 && doc.Validate(out _),"collapse removes connectors without duplicates");
        Apply(w,doc);
        CheckMesh(w.Surface.GetComponent<MeshFilter>().sharedMesh,14.36f);
        var before=o.points.Length;
        o.Step(1,.2f,.5f,0);
        Check(o.points.Length==before,"zero step is a no-op");
        o.Subdivide(6-1,3);
        Check(o.points.Length==8 && Near(o.Edge(5).magnitude,o.Edge(6).magnitude),"equal subdivision on closing edge");
        o.Weld(5);
        Check(o.points.Length==7 && doc.Validate(out _),"weld adjacent corners");
        o.Slide(6,.1f);
        Check(doc.Validate(out _),"slide along closing edge");
        o.Mirror(true);
        Check(doc.Validate(out _),"mirror restores CCW winding");
        o.Mirror(false);
        Check(doc.Validate(out _),"vertical mirror preserves floor contact");
        var a=doc.openings[1];
        var ids=new[]{a.points[2].id,a.points[3].id};
        a.Move(ids,new Vector2(0,.2f),1.5f);
        a.Normalize();
        Check(a.origin.y>1 && a.origin.y<1.2f && Near(a.origin.y+a.Size.y,2.2f),"multi-point move with smooth falloff");
        a.points[2].radius=.15f;
        Check(a.Outline().Length>4 && doc.Validate(out _),"rounded corner retains four controls");
        Apply(w,doc);
        Check(!Solid(w,4.5f,1.5f) && Solid(w,4.99f,2.19f),"radius changes collider");
        a.points[2].radius=5;
        Check(!doc.Validate(out _),"oversized fillet rejected");
        a.points[2].radius=0;
        a.points[1].xy=new Vector2(.3f,1.6f);
        Check(!doc.Validate(out _),"crossing rejected");
        var inner=Read(w);
        inner.openings.Add(Opening.Rectangle(inner.id,OpeningKind.Window,new Vector2(4.3f,1.25f),new Vector2(.2f,.2f)));
        Check(!inner.Validate(out _),"nested cut rejected");
        var coincident=Read(w);
        coincident.openings.Add(Opening.Rectangle(coincident.id,OpeningKind.Window,new Vector2(5,1.2f),new Vector2(.3f,.6f)));
        Check(!coincident.Validate(out _),"coincident edges rejected");
    }
}
