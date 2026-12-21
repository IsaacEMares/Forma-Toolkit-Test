using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Forma.Cut;
using Forma.Cut.Editor;

public static class DrawCheck
{
    static void Check(bool ok,string title)
    {
        if(!ok) throw new Exception("FORMA FAILED "+title);
        Debug.Log("FORMA PASS "+title);
    }
    static Ray RayAt(WallAuthoring w,float x,float y,bool back=false)=>
        new Ray(w.transform.TransformPoint(x,y,back?2:-2),w.transform.forward*(back?-1:1));
    static bool Near(float x,float y)=>Math.Abs(x-y)<.0001f;
    static int Count(WallAuthoring w)=>w.Read(out var doc,out _)?doc.openings.Count:-1;
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var w=WallCommands.CreateWall();
        w.transform.SetPositionAndRotation(new Vector3(22,4,-7),Quaternion.Euler(15,54,6));
        w.transform.localScale=Vector3.one*1.5f;
        var d=new OpeningDraft(w,OpeningKind.Door);
        int revision=w.Record.Revision;
        Check(!d.Begin(RayAt(w,-1,1),.05f) && !d.Started,"outside face ignored");
        Check(d.Begin(RayAt(w,2.21f,2.19f),.05f) && d.First==new Vector2(2.2f,2.2f),"rotated and scaled first corner grid");
        Check(d.Drag(RayAt(w,1.01f,.014f),.05f) && d.Last.Y==SnapKind.Edge &&
            Near(d.Size.x,1.2f) && Near(d.Size.y,2.2f) && d.Valid(out _),"rotated 1.2 x 2.2 door and floor priority");
        var last=d.Last.Point;
        Check(!d.Drag(new Ray(w.transform.position,w.transform.right),.05f) && d.Last.Point==last,"parallel ray keeps last preview");
        Check(d.Drag(RayAt(w,.8f,.2f),.05f,false,true,false) && d.Last.X==SnapKind.Axis &&
            Near(d.Origin.x,1),"axis lock");
        d.SetSize(new Vector2(1.4f,d.Size.y));
        d.Floor();
        Check(d.PinRight && d.PinTop && Near(d.Origin.x,.8f) && Near(d.Origin.x+d.Size.x,2.2f) &&
            d.Origin.y==0 && Near(d.Head,2.2f),"typed width and floor preserve right edge and head");
        Check(Near(d.Clearance,.8f) && Near(d.Above,.8f),"solid clearances");
        Check(w.Record.Revision==revision && Count(w)==0 && w.Proxies.Length==0,"no edits before apply");
        Check(d.Apply(out var reason) && !d.Apply(out _) && Count(w)==1 && w.Proxies.Length==1,"apply once "+reason);
        Undo.PerformUndo();
        Check(Count(w)==0 && w.Proxies.Length==0,"undo drawing");
        Undo.PerformRedo();
        Check(Count(w)==1 && w.Proxies.Length==1,"redo drawing");
        var window=new OpeningDraft(w,OpeningKind.Window);
        Check(!window.Begin(RayAt(w,1.3f,1),.05f),"click through existing opening ignored");
        Check(window.Snap(new Vector2(.81f,2.19f),.04f).X==SnapKind.Vertex,"vertex outranks edge");
        var adjacent=window.Snap(new Vector2(4,2.19f),.04f);
        Check(adjacent.Y==SnapKind.Adjacent && Near(adjacent.Point.y,2.2f),"adjacent opening alignment");
        Check(window.Snap(new Vector2(3.01f,1.51f),.04f).X==SnapKind.Centre,"centre outranks grid");
        Check(window.Snap(new Vector2(3.01f,1.51f),.04f,true).X==SnapKind.Free,"snap bypass");
        Check(window.Begin(RayAt(w,4,1,true),.05f) && Near(window.Plane,.3f) &&
            window.Drag(RayAt(w,5,2,true),.05f) && window.Valid(out _),"back face drawing");
        window.SetSill(0);
        Check(!window.Apply(out _) && Count(w)==1,"invalid floor window rejected");
        window.SetSill(1);
        Check(window.Valid(out _),"corrected draft recovers");
        window.Cancel();
        Check(!window.Apply(out _) && Count(w)==1,"cancel leaves committed wall intact");
        var stale=new OpeningDraft(w,OpeningKind.Window);
        stale.Begin(RayAt(w,4,1),.05f);
        stale.Drag(RayAt(w,5,2),.05f);
        w.transform.position+=Vector3.one;
        Check(!stale.Apply(out _),"changed wall transform blocks commit");
        w.transform.localScale=new Vector3(1,2,1);
        bool denied=false;
        try { new OpeningDraft(w,OpeningKind.Door); } catch(InvalidOperationException) { denied=true; }
        Check(denied,"nonuniform frame refused");
    }

    public static void Prefab()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var w=WallCommands.CreateWall();
        string path="Assets/Draw"+Guid.NewGuid().ToString("N");
        PrefabUtility.SaveAsPrefabAsset(w.gameObject,path+".prefab");
        EditorSceneManager.SaveScene(scene,path+".unity");
        var stage=PrefabStageUtility.OpenPrefab(path+".prefab");
        Check(stage!=null && !WallCommands.Editable(w),"stage excludes main scene");
        var root=stage.prefabContentsRoot.GetComponent<WallAuthoring>();
        Check(WallCommands.Editable(root),"prefab contents editable");
        var draft=new OpeningDraft(root,OpeningKind.Door);
        draft.Begin(RayAt(root,1,2.2f),.05f);
        draft.Drag(RayAt(root,2.2f,.01f),.05f);
        Check(draft.Apply(out var error) && Count(root)==1,"prefab draw "+error);
        Check(root.Proxies.Length==1 && root.Proxies.Single().gameObject.scene==stage.scene,"proxy belongs to stage");
        Undo.PerformUndo();
        Check(Count(root)==0 && root.Proxies.Length==0,"prefab undo");
        Undo.PerformRedo();
        Check(Count(root)==1 && root.Proxies.Length==1,"prefab redo");
        PrefabUtility.SaveAsPrefabAsset(root.gameObject,path+".prefab");
        Check(Count(AssetDatabase.LoadAssetAtPath<GameObject>(path+".prefab").GetComponent<WallAuthoring>())==1,
            "prefab saved with authored opening");
        Check(Count(w)==0,"main scene remains untouched");
    }
}
