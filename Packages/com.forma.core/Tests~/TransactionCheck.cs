using System;
using System.IO;
using Forma;
using Forma.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class TransactionCheck
{
    static void Check(bool ok,string label)
    {
        if(!ok) throw new Exception("FORMA FAILED "+label);
        Debug.Log("FORMA PASS "+label);
    }
    static bool Width(FormaRecord r,float expected) => r.TryRead("width",out var val) && val==expected;
    public static void Run()
    {
        GeometryCheck.Run();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var p=new GameObject("Profile").AddComponent<GeometryProfile>();
        var a=p.GetComponent<FormaRecord>();
        var b=new GameObject("Other").AddComponent<FormaRecord>();
        var file="Assets/Transaction"+Guid.NewGuid().ToString("N")+".unity";
        EditorSceneManager.SaveScene(scene,file);
        Undo.ClearAll();
        var original=p.Corners[1];
        var drag=new ProfileDrag(p,original);
        Check(drag.Update(new Vector2(5,0),out _) && p.Revision==0 && !scene.isDirty,"preview is read only");
        drag.Cancel();
        Check(!drag.Finish(out _) && p.Revision==0 && !scene.isDirty,"cancel drag");
        drag=new ProfileDrag(p,original);
        drag.Update(new Vector2(5,0),out _);
        drag.Update(new Vector2(6,0),out _);
        Check(drag.Finish(out _) && p.Revision==1 && p.Corners[1].xy.x==6 && scene.isDirty,"commit gesture once");
        Undo.PerformUndo();
        Check(p.Revision==0 && p.Corners[1].xy==original.xy,"one drag undo");
        Undo.PerformRedo();
        Check(p.Revision==1 && p.Corners[1].xy.x==6,"one drag redo");
        var stale=new FormaTransaction("Stale");
        stale.Parameter(a,"width",5,0);
        stale.Parameter(b,"width",5,0);
        Check(stale.Preview(out var report,out _) && report.changes.Length==2 && a.Revision==0,"batch preview");
        RecordIdentity.SetParameter(b,"width",2,0);
        Check(!stale.Commit(out _,out _) && a.Revision==0 && Width(b,2),"stale batch writes nothing");
        var invalid=new FormaTransaction("Invalid");
        invalid.Parameter(a,"width",4,0);
        invalid.Move(p,original.pointId,Vector2.zero,1);
        Check(!invalid.Commit(out _,out _) && a.Revision==0 && p.Revision==1,"invalid second target blocks batch");
        var fail=new FormaTransaction("File failure");
        fail.Parameter(a,"width",7,0,new byte[]{1});
        Directory.CreateDirectory(Path.GetDirectoryName(fail.OutputDirectory));
        File.WriteAllText(fail.OutputDirectory,"block directory creation");
        Check(!fail.Commit(out _,out var message) && !string.IsNullOrEmpty(message)
            && a.Revision==0 && string.IsNullOrEmpty(a.OutputManifest),"real output failure preserves source");
        File.Delete(fail.OutputDirectory);
        var tx=new FormaTransaction("Two records",17);
        tx.Parameter(a,"width",3,0,new byte[]{42});
        tx.Parameter(b,"width",4,1);
        Check(tx.Commit(out report,out _) && Width(a,3) && Width(b,4) && report.seed==17 &&
            report.changes[1].after==2 && report.changes[0].targetId!=report.changes[1].targetId,"atomic batch and receipt");
        Check(File.Exists(Path.Combine(tx.OutputDirectory,"manifest.json")) && a.OutputManifest==tx.ManifestPath,"manifest published");
        Check(!tx.Commit(out _,out _),"no double commit");
        Undo.PerformUndo();
        Check(a.Revision==0 && string.IsNullOrEmpty(a.OutputManifest) && b.Revision==1 && Width(b,2),"undo batch and manifest");
        Undo.PerformRedo();
        Check(Width(a,3) && Width(b,4) && a.OutputManifest==tx.ManifestPath,"redo batch and manifest");
        var replacement=new FormaTransaction("Replace");
        replacement.Parameter(a,"width",9,1,new byte[]{7});
        Check(replacement.Commit(out _,out _) && a.OutputManifest==replacement.ManifestPath,"second output revision");
        Undo.PerformUndo();
        Check(a.OutputManifest==tx.ManifestPath && File.Exists(Path.Combine(tx.OutputDirectory,"0.bin")),"prior artifact retained");
        EditorSceneManager.SaveScene(scene);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        EditorSceneManager.OpenScene(file);
        var restored=GameObject.Find("Profile").GetComponent<FormaRecord>();
        Check(restored.OutputManifest==tx.ManifestPath && Width(restored,3),"manifest pointer survives reload");
        var leaf=new GameObject("Temporary leaf").AddComponent<FormaRecord>();
        leaf.transform.position=Vector3.right;
        Undo.RegisterCreatedObjectUndo(leaf.gameObject,"Create test record");
        Check(FormaHierarchy.Reparent(leaf,restored.transform) && leaf.transform.parent==restored.transform,"reparent");
        Check(!FormaHierarchy.Reparent(restored,leaf.transform) && !FormaHierarchy.RemoveLeaf(restored),"prevent cycle and subtree deletion");
        Undo.PerformUndo();
        Check(!leaf.transform.parent && leaf.transform.position==Vector3.right,"undo reparent");
        Undo.PerformRedo();
        Check(leaf.transform.parent==restored.transform,"redo reparent");
        Check(FormaHierarchy.RemoveLeaf(leaf) && !leaf,"remove leaf");
        Undo.PerformUndo();
        Check(restored.transform.Find("Temporary leaf").GetComponent<FormaRecord>()!=null,"undo leaf removal");
    }
}

