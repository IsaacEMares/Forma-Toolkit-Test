using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Forma;
using Forma.Editor;

public static class ModifierCheck
{
    static void Check(bool ok,string label)
    {
        if(!ok) throw new Exception("FORMA FAILED "+label);
        Debug.Log("FORMA PASS "+label);
    }
    static bool Write(ModifierStack stack,params Modifier[] nodes)
    {
        var tx=new FormaTransaction("Modifiers");
        tx.Modifiers(stack,nodes,stack.Revision);
        return tx.Commit(out _,out _);
    }
    static ModifierEvaluation.Result RunJob(ModifierEvaluation e)
    {
        var job=e.Begin();
        var result=Task.Run(job.Compute).GetAwaiter().GetResult();
        if(!e.Publish(job,result)) throw new Exception("Fresh result rejected");
        return result;
    }
    public static void Run()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var a=new GameObject("Building A").AddComponent<ModifierStack>();
        var b=new GameObject("Building B").AddComponent<ModifierStack>();
        var window=Modifier.Create(ModifierKind.Offset);
        var trim=Modifier.Create(ModifierKind.TrimFrame,window.id);
        var box=Modifier.Create(ModifierKind.BoxCollider,window.id);
        var branch=Modifier.Create(ModifierKind.Scale);
        branch.amount=new Vector2(2,3);
        Check(Write(a,window,trim,box,branch) && Write(b,window,trim,box),"two independent stacks");
        using var first=new ModifierEvaluation(a);
        using var second=new ModifierEvaluation(b);
        var initial=RunJob(first);
        var other=RunJob(second);
        Check(initial.Changed.Count==4 && initial.Values[branch.id].Points[2]==new Vector2(8,9),"typed scale");
        window.amount=new Vector2(2,1);
        Check(Write(a,window,trim,box,branch),"move window A");
        var moved=RunJob(first);
        Check(moved.Changed.SequenceEqual(new[]{window.id,trim.id,box.id}) &&
            initial.Values[branch.id]==moved.Values[branch.id],"only descendants recomputed");
        Check(moved.Values[trim.id].Points[2]==new Vector2(1.9f,.9f) &&
            moved.Values[box.id].Points[1]==new Vector2(6,4),"trim and collider follow A");
        var cached=RunJob(second);
        Check(cached.Changed.Count==0 && cached.Values[trim.id]==other.Values[trim.id],"B retains cached objects");
        Check(!ModifierStack.Validate(new[]{trim,window},out var why) && why.Contains(trim.id) &&
            why.Contains(window.id) && !Write(a,trim,window,box,branch) && a.Revision==2,"invalid order reports both IDs without writing");
        var cycle=window;
        cycle.input=branch.id;
        var loop=branch;
        loop.input=window.id;
        Check(!Write(a,cycle,loop),"cycle rejected");
        var bad=branch;
        bad.input=box.id;
        Check(!Write(a,window,box,bad),"wrong port type rejected");
        Check(Write(a,window,box,trim,branch) && RunJob(first).Changed.Count==0,"independent reorder reuses outputs");
        var copy=trim.Duplicate();
        window.enabled=false;
        Check(copy.id!=trim.id && Write(a,window,box,trim,branch,copy) &&
            RunJob(first).Values[copy.id].Points[0]==Vector2.zero,"duplicate branch and bypass");
        Undo.PerformUndo();
        Check(a.Nodes.Count==4 && a.Nodes[0].enabled,"undo stack");
        Undo.PerformRedo();
        Check(a.Nodes.Count==5 && !a.Nodes[0].enabled,"redo stack");
        var old=first.Begin();
        var late=old.Compute();
        window.enabled=true;
        window.amount=Vector2.one*7;
        Check(Write(a,window,trim,box,branch),"newer edit");
        var fresh=RunJob(first);
        Check(old.Token.IsCancellationRequested && !first.Publish(old,late) && first.Last==fresh &&
            first.Last.Values[box.id].Points[0]==window.amount,"reverse delivery discards superseded job");
        var pending=first.Begin();
        var stale=pending.Compute();
        Undo.PerformUndo();
        Check(!first.Publish(pending,stale),"undo invalidates pending result");
        var p=a.GetComponent<GeometryProfile>();
        var corner=p.Corners[2];
        var edit=new FormaTransaction("Resize");
        edit.Move(p,corner.pointId,new Vector2(5,4),p.Revision);
        Check(edit.Commit(out _,out _) && RunJob(first).Changed.Count==5,"source hash invalidates all descendants");
        var job=first.Begin();
        var value=job.Compute();
        Check(!Task.Run(()=>first.Publish(job,value)).Result && first.Publish(job,value),"only editor thread publishes");
        var path="Assets/Modifiers"+Guid.NewGuid().ToString("N")+".unity";
        EditorSceneManager.SaveScene(scene,path);
        EditorSceneManager.OpenScene(path);
        var restored=GameObject.Find("Building A").GetComponent<ModifierStack>();
        Check(restored.Nodes.Count==5 && restored.Nodes[4].id==copy.id &&
            restored.Nodes[4].input==window.id,"stack and branch IDs survive reload");
        var preview=ModifierPreview.Get(restored);
        void WaitForPreview()
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            do { preview.Tick(); System.Threading.Thread.Sleep(1); }
            while(!preview.Ready && preview.Error==null && timer.ElapsedMilliseconds<4000);
        }
        WaitForPreview();
        Check(preview.Ready && preview.Engine.Last.Changed.Count==5,"preview scheduler publishes");
        Check(Write(restored,window,trim,box,branch) && !preview.Ready,"editing hides stale preview");
        WaitForPreview();
        Check(preview.Ready && preview.Engine.Last.Values[box.id].Points[0]==window.amount &&
            preview.Engine.Last.Changed.Count==3,"scheduled refresh updates affected outputs only");
        var another=first.Last;
        using var evaluator=new ModifierEvaluation(restored);
        var verify=evaluator.Begin();
        Check(!evaluator.Publish(verify,another),"mismatched result ticket rejected");
    }
}

