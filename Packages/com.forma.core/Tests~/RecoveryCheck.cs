using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Forma;
using Forma.Editor;

public static class RecoveryCheck
{
    static void Check(bool ok,string label)
    {
        if(!ok) throw new Exception("FORMA FAILED "+label);
        Debug.Log("FORMA PASS "+label);
    }
    static string Ticket=>Path.Combine(RecoveryJournal.Root,"restart-test.txt");
    public static void Interrupt()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var p=new GameObject("Host").AddComponent<GeometryProfile>();
        var r=p.GetComponent<FormaRecord>();
        var stack=p.gameObject.AddComponent<ModifierStack>();
        var a=new GameObject("Follower").AddComponent<AnchorBinding>();
        var path="Assets/Recovery"+Guid.NewGuid().ToString("N")+".unity";
        var definition=ScriptableObject.CreateInstance<FormaDefinition>();
        definition.defaultRole="Exterior";
        AssetDatabase.CreateAsset(definition,path+".asset");
        using(var so=new SerializedObject(r))
        {
            so.FindProperty("definition").objectReferenceValue=definition;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        r.TrySet("width",4,0);
        EditorSceneManager.SaveScene(scene,path);
        var bind=new FormaTransaction("Fixture");
        bind.Bind(a,new AnchorSpec{host=p,fraction=new Vector2(.5f,.5f)},0);
        Check(bind.Commit(out _,out _),"fixture attachment");
        EditorSceneManager.SaveScene(scene);
        var before=SourceBranch.Snapshot(new[]{r,a.GetComponent<FormaRecord>()});
        var raw=JsonUtility.ToJson(before,true);
        var branch=SandboxWindow.PreviewTrim(before,.2f);
        Check(branch.Compare(before).Length==1 && stack.Nodes.Count==0 &&
            JsonUtility.ToJson(before,true)==raw && definition.defaultRole=="Exterior","sandbox leaves shared source intact");
        Check(before.items.Any(e=>e.definition.Contains("Exterior")),"shared definition copied");
        branch.items.Reverse();
        Check(branch.Compare(before).Length==1,"stable comparison ignores order");
        var folder=SandboxWindow.SaveCopy(raw,"Original");
        Check(File.ReadAllText(Path.Combine(RecoveryJournal.Root,"Branches",folder,"source.json"))==raw,"private outputs");
        var legacy=JsonUtility.FromJson<SourceBranch>(raw);
        legacy.format=0;
        foreach(var e in legacy.items) e.revision=-1;
        string fixture=JsonUtility.ToJson(legacy);
        var migrated=SourceBranch.Migrate(fixture,out var changes);
        Check(changes.Contains("0 → 1") && changes.Contains("1 → 2") && legacy.items[0].revision==-1 &&
            before.Compare(JsonUtility.FromJson<SourceBranch>(migrated)).Length==0,"sequential migration on copy");
        Check(SourceBranch.Migrate(fixture,out _)==migrated && SourceBranch.Migrate(migrated,out var none)==migrated &&
            none=="","repeat migration without drift");
        legacy.format=99;
        bool blocked=false;
        try { SourceBranch.Migrate(JsonUtility.ToJson(legacy),out _); } catch(InvalidOperationException){blocked=true;}
        Check(blocked,"newer snapshot read-only");
        var edit=new FormaTransaction("Interrupted bake");
        edit.Parameter(r,"width",6,r.Revision,new byte[]{2,3,5});
        edit.Move(p,p.Corners[2].pointId,new Vector2(6,3),0);
        edit.Modifiers(stack,new[]{Modifier.Create(ModifierKind.TrimFrame)},0);
        Check(edit.Commit(out _,out var issue),"bake "+issue);
        EditorSceneManager.SaveScene(scene);
        Check(RecoveryJournal.Pending().Contains(edit.Id) && a.transform.position.x==2.5f,"interrupted before completion marker");
        File.WriteAllLines(Ticket,new[]{path,edit.Id});
    }

    public static void Restart()
    {
        string[] ticket=File.ReadAllLines(Ticket);
        string id=ticket[1];
        var scene=EditorSceneManager.OpenScene(ticket[0]);
        var p=GameObject.Find("Host").GetComponent<GeometryProfile>();
        var r=p.GetComponent<FormaRecord>();
        var a=GameObject.Find("Follower").GetComponent<AnchorBinding>();
        Check(RecoveryJournal.Pending().Contains(id),"restart discovered pending bake");
        Check(RecoveryJournal.Recover(id,false,out var review) && r.Revision==2,"read-only review "+review);
        Undo.RegisterCompleteObjectUndo(r,"Diverge");
        r.TrySet("width",7,2);
        Check(!RecoveryJournal.Recover(id,true,out _) && r.Revision==3 && a.transform.position.x==2.5f,"reject diverged source atomically");
        Undo.PerformUndo();
        Check(RecoveryJournal.Recover(id,true,out var result),"restore after restart "+result);
        Check(r.Revision==1 && r.TryRead("width",out var width) && width==4 && string.IsNullOrEmpty(r.OutputManifest) &&
            r.Definition.defaultRole=="Exterior" && p.Revision==0 && p.Corners[2].xy.x==4 &&
            p.GetComponent<ModifierStack>().Nodes.Count==0 && a.transform.position.x==2 &&
            a.Spec.host==p && a.Revision==1,"verified mixed source recovery");
        Check(RecoveryJournal.Pending().Contains(id),"recovery remains pending until save");
        EditorSceneManager.SaveScene(scene);
        Check(!RecoveryJournal.Pending().Contains(id) && !RecoveryJournal.Recover(id,true,out _),"closed journal cannot replay");
        using(var so=new SerializedObject(r))
        {
            so.FindProperty("schemaVersion").intValue=99;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        var read=SourceBranch.Snapshot(new[]{r});
        bool denied=false;
        try { SandboxWindow.PreviewTrim(read,.1f); } catch(InvalidOperationException){denied=true;}
        Check(denied && read.items[0].ReadOnly && !r.TrySet("width",1,1) && !FormaHierarchy.RemoveLeaf(r),"unknown record read-only");
    }
}

