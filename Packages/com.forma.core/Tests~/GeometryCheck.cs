using System;
using System.Linq;
using Forma;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GeometryCheck
{
    static void Check(bool ok,string label)
    {
        if(!ok) throw new Exception("FORMA FAILED "+label);
        Debug.Log("FORMA PASS "+label);
    }
    static bool Near(Vector3 a,Vector3 b) => (a-b).magnitude<.0001f;
    static GeometryProfile Profile(string name) => new GameObject(name).AddComponent<GeometryProfile>();
    static Vector3 World(GeometryProfile p,int i) => p.transform.TransformPoint(p.Corners[i].xy);
    static Vector3 Normal(GeometryProfile p) => Vector3.Cross(World(p,1)-World(p,0),World(p,2)-World(p,0)).normalized;

    public static void Run()
    {
        RecordCheck.Run();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var plain=Profile("Plain");
        var turned=Profile("Turned");
        turned.transform.SetPositionAndRotation(new Vector3(8,1,-3),Quaternion.Euler(0,90,0));
        var id=turned.Corners[2].pointId;
        var edge=turned.Corners[2].nextEdgeId;
        foreach(var p in new[]{plain,turned})
        {
            Check(WallFrame.Inspect(p.transform,out var f,out _),"frame "+p.name);
            var goal=new Vector2(4.25f,2.75f);
            Vector3 hit=p.transform.TransformPoint(new Vector3(goal.x,goal.y,.2f));
            var ray=new Ray(hit+f.Normal*7,-f.Normal);
            Check(f.TryProject(ray,.2f,out var xy) && Near(xy,goal),"projection "+p.name);
            Check(p.TryMove(p.Corners[2].pointId,xy,0,out _) && Near(Normal(p),f.Normal),"edit and normal "+p.name);
            Check(!f.TryProject(new Ray(hit,p.transform.right),0,out _) && !f.TryProject(new Ray(hit,f.Normal),0,out _),"parallel and behind "+p.name);
        }
        Check(Near(turned.transform.rotation*Normal(plain),Normal(turned)) && Near(Normal(turned),Vector3.right),"90 degree normals");
        Check(Enumerable.Range(0,4).All(i=>Mathf.Abs(Vector3.Distance(World(turned,i),World(turned,(i+1)%4))-Vector3.Distance(World(plain,i),World(plain,(i+1)%4)))<.0001f),"rotated edge lengths");
        Check(!turned.TryMove(id,new Vector2(-1,1),1,out _) && !turned.TryMove(id,Vector2.zero,0,out _) &&
          !turned.TryMove(id,new Vector2(float.NaN,0),1,out _) && turned.Revision==1,"reject crossings, stale edits and NaN");
        Check(turned.TrySetAnchor(0,new Vector3(1,.3f,.12f)),"anchor input");
        var file="Assets/Frame"+Guid.NewGuid().ToString("N")+".unity";
        EditorSceneManager.SaveScene(scene,file);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        scene=EditorSceneManager.OpenScene(file);
        turned=GameObject.Find("Turned").GetComponent<GeometryProfile>();
        Check(turned.Corners[2].pointId==id && turned.Corners[2].nextEdgeId==edge && turned.Revision==2,"stable control IDs on reload");
        var parent=new GameObject("Parent").transform;
        parent.rotation=Quaternion.Euler(15,30,5);
        turned.transform.SetParent(parent,false);
        parent.localScale=new Vector3(2,3,4);
        turned.transform.localRotation=Quaternion.Euler(0,40,0);
        int count=scene.rootCount;
        Check(!WallFrame.Inspect(turned.transform,out var skew,out var error) && error.Contains("Shear") && !skew.CanNormalize &&
          !turned.TryMove(id,Vector2.one,2,out _) && !turned.TryNormalizedCopy(out _,out _) && scene.rootCount==count && turned.Revision==2,"reject inherited shear without writes");
        turned.transform.localRotation=Quaternion.identity;
        Check(!WallFrame.Inspect(turned.transform,out var scaled,out _) && scaled.CanNormalize,"detect inherited nonuniform scale");
        Check(turned.TryNormalizedCopy(out var clone,out _) && clone.transform.localScale==Vector3.one &&
            Enumerable.Range(0,4).All(i=>Near(World(turned,i),World(clone,i))) &&
            Near(clone.transform.TransformPoint(clone.Anchors[0]),turned.transform.TransformPoint(turned.Anchors[0])) &&
            Mathf.Abs(clone.Depth-.8f)<.0001f && turned.Revision==2,"normalize geometry, depth and anchor");
        foreach(float scale in new[]{0f,-1f}) {
            parent.localScale=new Vector3(scale,1,1);
            Check(!WallFrame.Inspect(turned.transform,out var bad,out _) && !bad.CanNormalize,"block scale "+scale);
        }
        parent.localScale=Vector3.one*2;
        Check(WallFrame.Inspect(turned.transform,out var uniform,out _) &&
            uniform.TryProject(new Ray(World(turned,2)+uniform.Normal,-uniform.Normal),0,out var local) &&
            Near(local,turned.Corners[2].xy),"uniform scale round trip");
        Check(EditorApplication.ExecuteMenuItem("Tools/Forma/Create Geometry Profile") &&
          Selection.activeGameObject.GetComponent<GeometryProfile>() && Selection.activeGameObject.GetComponent<FormaRecord>(),"editor creation");
    }
}
