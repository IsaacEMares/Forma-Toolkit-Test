using System;
using System.Linq;
using Forma;
using Forma.Editor;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class RecipeCheck
{
    static void Check(bool condition,string label)
    {
        if(!condition) throw new Exception("FORMA FAILED "+label);
        Debug.Log("FORMA PASS "+label);
    }
    static GeometryProfile Make(string name,int floor,bool exterior,bool locked=false,string room="Hall")
    {
        var p=new GameObject(name).AddComponent<GeometryProfile>();
        using var so=new SerializedObject(p.GetComponent<FormaRecord>());
        so.FindProperty("roleOverride").stringValue="Window";
        so.FindProperty("floor").intValue=floor;
        so.FindProperty("room").stringValue=room;
        so.FindProperty("exterior").boolValue=exterior;
        so.FindProperty("recipeLocked").boolValue=locked;
        so.ApplyModifiedPropertiesWithoutUndo();
        return p;
    }
    public static void Run()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var a=Make("Eligible",2,true);
        var b=Make("Locked",2,true,true);
        var c=Make("Interior",2,false);
        var d=Make("Downstairs",1,true);
        var e=Make("Bedroom",2,true,false,"Bedroom");
        b.transform.position=Vector3.right*4;
        c.transform.position=Vector3.right*15;
        d.transform.position=Vector3.forward*3;
        e.transform.position=Vector3.forward*6;
        var template=Make("Template",2,true).gameObject.AddComponent<ModifierStack>();
        template.transform.position=Vector3.forward*12;
        var frame=Modifier.Create(ModifierKind.TrimFrame);
        template.Replace(new[]{frame},0);
        var path="Assets/Recipes"+Guid.NewGuid().ToString("N");
        EditorSceneManager.SaveScene(scene,path+".unity");
        var r=ScriptableObject.CreateInstance<FormaRecipe>();
        AssetDatabase.CreateAsset(r,path+".asset");
        r.scene=AssetDatabase.LoadAssetAtPath<SceneAsset>(path+".unity");
        r.role="Window"; r.useFloor=true; r.floor=2; r.exteriorOnly=true; r.room="Hall";
        Check(r.Record(template,out _),"capture valid frame command");
        var preview=r.DryRun();
        Check(preview.Count==1 && preview.Faces.Count==12 && preview.Excluded.Count==5 &&
            preview.Excluded.Any(x=>x.Contains("locked")) && !a.GetComponent<ModifierStack>(),"floor two exterior dry run and lock exclusion");
        Check(r.Apply(preview,out _) && !b.GetComponent<ModifierStack>() && !c.GetComponent<ModifierStack>() &&
            a.GetComponent<ModifierStack>().Nodes.Count==1,"single frame on eligible profile only");
        Undo.PerformUndo();
        Check(!a.GetComponent<ModifierStack>() && r.SnapshotSize==0,"undo attached stack and snapshot");
        Undo.PerformRedo();
        var stack=a.GetComponent<ModifierStack>();
        Check(stack && stack.Nodes.Count==1 && r.SnapshotSize==12,"redo recipe");
        var retry=r.DryRun();
        Check(retry.Count==0 && retry.Added.Count==0 && r.Apply(retry,out _) && stack.Revision==1,"retry does not duplicate frame");
        frame.amount=new Vector2(.3f,0);
        r.commands[0]=frame;
        Check(!r.Apply(retry,out _) && stack.Revision==1,"stale preview rejected");
        Check(r.Apply(r.DryRun(),out _) && stack.Nodes.Count==1 && stack.Nodes[0].amount.x==.3f,"update margin in place");
        r.room="";
        var wider=r.DryRun();
        Check(wider.Added.Count==6 && wider.Count==1,"snapshot detects expanded scope");
        r.room="Hall";
        r.seedFace=r.DryRun().Faces.First(f=>f.Profile==a && f.Site==a.Corners[0].nextEdgeId).Id;
        r.faces=FaceSet.Loop;
        var loop=r.DryRun();
        r.faces=FaceSet.Ring;
        var ring=r.DryRun();
        Check(loop.Faces.Count==4 && ring.Faces.Count==4 && !loop.Faces.Any(f=>f.Site=="front") &&
            ring.Faces.Any(f=>f.Site=="front"),"orthogonal quad loop and ring");
        r.faces=FaceSet.Connected;
        Check(r.DryRun().Faces.Count==12,"shared edge finds adjacent profile");
        r.faces=FaceSet.Coplanar;
        Check(r.DryRun().Faces.Count==2,"coplanar faces");
        r.faces=FaceSet.All; r.filterAngle=true; r.maxAngle=1;
        Check(r.DryRun().Faces.Count==2 && r.DryRun().Faces.All(f=>f.Site=="back"),"normal angle filter");
        r.filterAngle=false;
        r.material=AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
        using(var so=new SerializedObject(a.GetComponent<FormaRecord>()))
        {
            so.FindProperty("selectionMaterial").objectReferenceValue=r.material;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        Check(r.material && r.DryRun().Faces.Count==6,"profile material filter");
        r.material=null;
        r.faces=FaceSet.Single; r.seedFace="missing";
        Check(r.DryRun().Conflicts.Count==1,"lost semantic seed blocks replay");
        r.faces=FaceSet.All;
        EditorUtility.SetDirty(r);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
        EditorSceneManager.OpenScene(path+".unity");
        r=AssetDatabase.LoadAssetAtPath<FormaRecipe>(path+".asset");
        var after=r.DryRun();

        Check(after.Count==0 && after.Added.Count==0 && after.Conflicts.Count==0,"snapshot survives scene reload");
        stack=GameObject.Find("Eligible").GetComponent<ModifierStack>();
        var edit=stack.Nodes[0];
        edit.amount=Vector2.one;
        stack.Replace(new[]{edit},stack.Revision);
        Check(r.DryRun().Conflicts.Count==1 && !r.Apply(r.DryRun(),out _) && stack.Nodes[0].amount==Vector2.one,"manual change reported and preserved");
        template=GameObject.Find("Template").GetComponent<ModifierStack>();
        var offset=Modifier.Create(ModifierKind.Offset);
        var trim=Modifier.Create(ModifierKind.TrimFrame,offset.id);
        var box=Modifier.Create(ModifierKind.BoxCollider,offset.id);
        template.Replace(new[]{offset,trim,box},template.Revision);
        var group=ScriptableObject.CreateInstance<FormaRecipe>();
        AssetDatabase.CreateAsset(group,path+"-group.asset");
        group.scene=r.scene;
        group.role="Window"; group.useFloor=true; group.floor=2; group.exteriorOnly=true;
        Check(group.Record(template,out _) && group.DryRun().Count==2,"branch recipe on two profiles");
        var run=group.DryRun();
        Check(group.Apply(run,out _) && stack.Nodes.Count==4 && stack.Nodes[2].input==stack.Nodes[1].id &&
            stack.Nodes[3].input==stack.Nodes[1].id && stack.Nodes[0].amount==Vector2.one,"branch remap preserves unrelated edits");
        Undo.PerformUndo();
        Check(stack.Nodes.Count==1 && !GameObject.Find("Bedroom").GetComponent<ModifierStack>() && !group.HasRun,"one undo for existing and new stacks");
        Undo.PerformRedo();
        Check(stack.Nodes.Count==4 && group.DryRun().Count==0,"one redo for multi-target recipe");
        using(var version=new SerializedObject(group))
        {
            version.FindProperty("schema").intValue=99;
            version.ApplyModifiedPropertiesWithoutUndo();
        }
        Check(group.DryRun().Conflicts.Count==1 && !group.Apply(run,out _),"reject unsupported schema");
    }
}


