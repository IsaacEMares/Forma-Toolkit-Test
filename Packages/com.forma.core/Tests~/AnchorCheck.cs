using System;
using System.Linq;
using Forma;
using Forma.Editor;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class AnchorCheck
{
    static void Check(bool ok,string label)
    {
        if(!ok) throw new Exception("FORMA FAILED "+label);
        Debug.Log("FORMA PASS "+label);
    }
    static bool Bind(AnchorBinding a,AnchorSpec spec)
    {
        var tx=new FormaTransaction("Attach");
        tx.Bind(a,spec,a.Revision);
        return tx.Commit(out _,out _);
    }
    static bool Resize(GeometryProfile h,float x)
    {
        var tx=new FormaTransaction("Resize");
        tx.Move(h,h.Corners[2].pointId,new Vector2(x,3),h.Revision);
        return tx.Commit(out _,out _);
    }
    public static void Run()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var wall=new GameObject("Wall").AddComponent<GeometryProfile>();
        var lamp=new GameObject("Lamp").AddComponent<AnchorBinding>();
        var window=new GameObject("Window").AddComponent<AnchorBinding>();
        var face=new AnchorSpec { host=wall,fraction=new Vector2(.5f,.5f),offset=Vector3.forward*.2f };
        Check(Bind(lamp,face) && lamp.transform.position==new Vector3(2,1.5f,.2f),"bind face with local offset");
        var keep=face;
        keep.manual=true;
        var hand=new Vector3(1,1,.25f);
        window.transform.position=hand;
        Check(Bind(window,keep) && window.transform.position==hand,"protect manual window");
        var tx=new FormaTransaction("Resize");
        tx.Move(wall,wall.Corners[2].pointId,new Vector2(6,3),wall.Revision);
        Check(tx.Preview(out var receipt,out _) && receipt.changes.Length==2 && receipt.warnings.Any(w=>w.Contains(window.Id)) &&
            lamp.transform.position.x==2,"preview lists followers and retained override");
        Check(tx.Commit(out _,out _) && lamp.transform.position.x==2.5f && window.transform.position==hand,"lamp follows resize and window survives");
        Undo.PerformUndo();
        Check(wall.Corners[2].xy.x==4 && lamp.transform.position.x==2 && lamp.Revision==1,"one undo wall and lamp");
        Undo.PerformRedo();
        Check(wall.Corners[2].xy.x==6 && lamp.transform.position.x==2.5f && !lamp.Moved,"redo wall and lamp");
        lamp.transform.position=hand;
        Check(Resize(wall,7) && lamp.transform.position==hand && lamp.Moved,"uncommitted hand edit preserved");
        var edge=face;
        edge.site=AnchorSite.Edge;
        edge.edge=wall.Corners[2].nextEdgeId;
        Check(Bind(lamp,edge) && lamp.transform.position==new Vector3(3.5f,3,.2f),"edge fraction and explicit realignment");
        edge.edge="lost-edge";
        Check(!Bind(lamp,edge) && lamp.Spec.edge!=edge.edge,"missing edge never guessed");
        var socket=face;
        socket.site=AnchorSite.Socket;
        Check(!Bind(lamp,socket),"missing socket rejected");
        Check(wall.TrySetAnchor(0,new Vector3(2,2,0)) && Bind(lamp,socket) &&
            lamp.transform.position==new Vector3(2,2,.2f),"socket coordinates");
        var rules=ScriptableObject.CreateInstance<AnchorRules>();
        rules.fixedHeight=true;
        rules.height=1.3f;
        rules.grid=.5f;
        var constrained=face;
        constrained.rules=rules;
        constrained.lockY=true;
        constrained.locked.y=1;
        Check(!AnchorSolver.Preview(lamp,constrained,out _,out var issue) && issue.Contains(lamp.Id) &&
            issue.Contains("lockY") && issue.Contains("height"),"hard conflict names both constraints");
        constrained.ignore=Waiver.Grid;
        Check(!Bind(lamp,constrained),"waiver cannot bypass hard rule");
        constrained.lockY=false;
        constrained.ignore=Waiver.None;
        Check(!AnchorSolver.Preview(lamp,constrained,out _,out issue) && issue.Contains("grid"),"grid conflict");
        constrained.ignore=Waiver.Grid;
        rules.centerHorizontally=true;
        Check(AnchorSolver.Preview(lamp,constrained,out var candidate,out _) &&
            candidate==new Vector3(3.5f,1.3f,.2f) && lamp.Spec.site==AnchorSite.Socket,"relax grid only in preview");
        rules.clearance=2;
        Check(!Bind(lamp,constrained),"boundary clearance");
        rules.clearance=0;
        rules.fixedHeight=false;
        constrained.ignore=Waiver.None;
        Check(AnchorSolver.Preview(lamp,constrained,out candidate,out _) && candidate.x==3.5f,"symmetry and grid");
        var lampProfile=lamp.gameObject.AddComponent<GeometryProfile>();
        var back=wall.gameObject.AddComponent<AnchorBinding>();
        var cyclic=face;
        cyclic.host=lampProfile;
        Check(!Bind(back,cyclic),"cycle rejected");
        var chain=new GameObject("Shade").AddComponent<AnchorBinding>();
        Check(Bind(chain,cyclic) && Bind(lamp,face) && Resize(wall,8) &&
            chain.transform.position.x==lamp.transform.position.x+2,"nested lamp attachment follows");
        using(var so=new SerializedObject(wall))
        {
            so.FindProperty("corners").GetArrayElementAtIndex(2).FindPropertyRelative("protect").boolValue=true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        Check(!Resize(wall,9) && wall.Corners[2].xy.x==8,"protected point cannot move");
        using(var so=new SerializedObject(lamp.GetComponent<FormaRecord>()))
        {
            var fields=so.FindProperty("protectedFields");
            fields.arraySize=1;
            fields.GetArrayElementAtIndex(0).stringValue="position";
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        var pinned=lamp.transform.position;
        Check(Bind(lamp,socket) && lamp.transform.position==pinned,"locked attachment position");
        var path="Assets/Anchor"+Guid.NewGuid().ToString("N")+".unity";
        EditorSceneManager.SaveScene(scene,path);
        EditorSceneManager.OpenScene(path);
        lamp=GameObject.Find("Lamp").GetComponent<AnchorBinding>();
        wall=GameObject.Find("Wall").GetComponent<GeometryProfile>();
        Check(lamp.Spec.host==wall && lamp.Locked && wall.Corners[2].protect,"bindings and locks survive reload");
        var id=lamp.HostId;
        Undo.DestroyObjectImmediate(wall.gameObject);
        Check(!AnchorSolver.Preview(lamp,lamp.Spec,out _,out issue) && issue.Contains(id) &&
            lamp.transform.position==pinned && lamp.HostId==id,"removed host reports retained ID and pose");
        var replacement=new GameObject("Replacement").AddComponent<GeometryProfile>();
        face.host=replacement;
        Check(Bind(lamp,face) && lamp.Spec.host==replacement,"explicit rebind");
        var pending=new FormaTransaction("Stale binding");
        pending.Bind(lamp,face,lamp.Revision);
        Check(pending.Preview(out _,out _) && Resize(replacement,6) && !pending.Commit(out _,out _) &&
            lamp.transform.position==pinned,"stale binding rejects changed host and lock survives resize");
        var unrelated=new GameObject("Other wall").AddComponent<GeometryProfile>();
        var broken=unrelated.gameObject.AddComponent<AnchorBinding>();
        var self=face;
        self.host=unrelated;
        broken.Store(self);
        Check(Resize(replacement,7) && !AnchorSolver.Preview(broken,broken.Spec,out _,out _),
            "unrelated cycle does not block other building");
    }
}


