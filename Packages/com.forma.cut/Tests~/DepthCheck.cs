using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
using UnityEngine;
using Forma.Cut;
using Forma.Cut.Editor;

public static class DepthCheck
{
    static void Check(bool ok,string label)
    {
        if(!ok) throw new Exception("FORMA FAILED "+label);
        Debug.Log("FORMA PASS "+label);
    }
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var wall=WallCommands.CreateWall(true);
        wall.Read(out var doc,out _);
        var o=doc.openings[2];
        var filter=wall.Surface.GetComponent<MeshFilter>();
        var collider=wall.Surface.GetComponent<MeshCollider>();
        void Apply()
        {
            if(!WallCommands.Apply(wall,doc,wall.Record.Revision,out string error)) throw new Exception(error);
            Physics.SyncTransforms();
        }
        float Probe(float x,float y,bool back=false)
        {
            var start=wall.transform.TransformPoint(x,y,back?1:-1);
            return collider.Raycast(new Ray(start,wall.transform.forward*(back?-1:1)),out var hit,3)
                ?wall.transform.InverseTransformPoint(hit.point).z:-10;
        }
        o.depthMode=DepthMode.Recess; o.recessDepth=.15f;
        Apply();
        Check(Mathf.Abs(Probe(4.5f,1.5f)-.15f)<.0001f,"half depth niche");
        Check(Mathf.Abs(Probe(4.5f,1.5f,true)-.3f)<.0001f,"solid back at 0.30");
        o.recessDepth=.299999f;
        Check(!doc.Validate(out _),"thin backing rejected");
        o.recessDepth=.15f;
        o.profile=RevealProfile.Tapered; o.inset=.1f;
        Apply();
        Check(Mathf.Abs(Probe(4.05f,1.5f)-.075f)<.0001f,"tapered niche");
        o.profile=RevealProfile.Stepped; o.stepFraction=.4f;
        Apply();
        Check(Mathf.Abs(Probe(4.05f,1.5f)-.06f)<.0001f,"step depth");
        o.inset=.51f;
        Check(!doc.Validate(out _),"collapsed inset rejected");
        o.inset=.05f;
        o.depthMode=DepthMode.Through;
        o.framed=true; o.frameWidth=.06f; o.frameThickness=.025f;
        Apply();
        Check(Probe(4.5f,1.5f)==-10 && Probe(4.5f,1.5f,true)==-10,"through both directions");
        Check(filter.sharedMesh.subMeshCount==5 && Mathf.Abs(Probe(3.97f,1.5f)+.025f)<.0001f,"front frame");
        o.points[2].xy.x+=.12f;
        Apply();
        var mesh=filter.sharedMesh;
        Check(mesh.GetTriangles(4).Any(i=>mesh.vertices[i].x>5.16f),"trim follows vertex edit");
        o.omitSill=true; o.jamb=JambStyle.Chamfered;
        Apply();
        Check(Mathf.Abs(Probe(4.5f,.97f))<.00001f && mesh.subMeshCount==5,"chamfered frame without sill");
        o.frameWidth=2;
        Apply();
        Check(mesh.subMeshCount==4 && o.FrameWarning(doc)!=null && Probe(4.5f,1.5f)==-10,"oversized trim isolated");
        o.frameWidth=.04f;
        o.ShapeAs(Shape.Arch);
        o.profile=RevealProfile.Tapered;
        Apply();
        Check(mesh.subMeshCount==5,"framed curved through");
        var door=doc.openings[0];
        door.profile=RevealProfile.Stepped; door.inset=.06f; door.stepFraction=.5f;
        door.framed=true; door.frameWidth=.06f; door.frameThickness=.025f;
        Apply();
        Check(Probe(1.6f,.05f)==-10,"floor remains open");
        door.depthMode=DepthMode.Recess; door.recessDepth=.15f;
        Apply();
        Check(Mathf.Abs(Probe(1.6f,.05f)-.15f)<.0001f,"floor recess");
        door.depthMode=DepthMode.Through; door.profile=RevealProfile.Straight;
        door.Step(1,.9f,1.05f,-.15f);
        door.frameWidth=.09f;
        Apply();
        Check(door.FrameWarning(doc)!=null && Probe(1.6f,1)==-10,"narrow inside corner keeps opening");
        Undo.PerformUndo();
        Check(Mathf.Abs(Probe(1.6f,.05f)-.15f)<.0001f,"undo depth change");
        string path=AssetDatabase.GenerateUniqueAssetPath("Assets/DepthFixture.unity");
        Check(EditorSceneManager.SaveScene(wall.gameObject.scene,path),"save framed niche");
        File.WriteAllText(Ticket,path);
    }
    static string Ticket=>Path.Combine(Application.dataPath,"..","depth-fixture.txt");
    public static void Reload()
    {
        var scene=EditorSceneManager.OpenScene(File.ReadAllText(Ticket));
        var wall=scene.GetRootGameObjects().Select(g=>g.GetComponent<WallAuthoring>()).First(w=>w);
        wall.Refresh();
        if(!wall.Read(out var doc,out var error)) throw new Exception(error);
        var door=doc.openings[0];
        Check(door.framed && door.depthMode==DepthMode.Recess && door.profile==RevealProfile.Stepped &&
            door.recessDepth==.15f && door.inset==.06f,"stepped recess settings survive restart");
        var mesh=wall.Surface.GetComponent<MeshFilter>().sharedMesh;
        Check(mesh.subMeshCount==5 && wall.Surface.GetComponent<MeshRenderer>().sharedMaterials.Length==5 &&
             doc.openings[2].jamb==JambStyle.Chamfered,"frame material slot restored");
        Check(wall.Surface.GetComponent<MeshCollider>().Raycast(new Ray(wall.transform.TransformPoint(1.6f,1,-1),
            wall.transform.forward),out var hit,3) && Mathf.Abs(hit.distance-1.15f)<.0001f,"niche collider after restart");
    }
}
