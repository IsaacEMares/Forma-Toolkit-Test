using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Forma.Cut;
using Forma.Cut.Editor;

public static class LinkCheck
{
    static string Ticket=>Path.Combine(Application.dataPath,"..","link-scenes.txt");
    static void Check(bool ok,string label)
    {
        if(!ok) throw new Exception("FORMA FAILED "+label);
        Debug.Log("FORMA PASS "+label);
    }
    static WallDocument Read(WallAuthoring w)
    {
        if(!w.Read(out var doc,out var why)) throw new Exception(why);
        return doc;
    }
    static void Apply(WallAuthoring wall,WallDocument doc)
    {
        if(!WallCommands.Apply(wall,doc,wall.Record.Revision,out var why)) throw new Exception(why);
    }
    static void Commit(OpeningLinks.Batch batch)
    {
        if(!batch.Commit(out var error)) throw new Exception("Batch failed "+error);
    }
    static WallAuthoring Wall(float width)
    {
        var w=WallCommands.CreateWall();
        var d=Read(w);
        d.width=width;
        d.openings.Add(Opening.Rectangle(d.id,OpeningKind.Window,new Vector2(.5f,1),Vector2.one));
        Apply(w,d);
        return w;
    }
    static WallAuthoring Find(Scene scene)=>scene.GetRootGameObjects().Select(g=>g.GetComponent<WallAuthoring>()).First(w=>w);
    static string Payload(WallAuthoring wall)=>wall.Record.Payloads[0].base64;
    public static void Run()
    {
        string prefix="Assets/Link"+Guid.NewGuid().ToString("N");
        var first=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var a=Wall(6);
        var source=Read(a).openings[0];
        var rules=new OpeningRules{minimumSpacing=.25f,minimumHostWidth=4,fixedSill=true,proportionalWidth=true};
        var asset=OpeningLinks.Create(prefix+".asset",source,6,rules);
        var bad=OpeningLinks.Link(a,source.id,asset,3,.1f);
        Check(!bad.Ready && !bad.Commit(out _) && Read(a).openings.Count==1,"spacing conflict has no side effects");
        Commit(OpeningLinks.Link(a,source.id,asset,3,.5f));
        EditorSceneManager.SaveScene(first,prefix+"A.unity");
        var second=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        SceneManager.SetActiveScene(second);
        var b=Wall(4.8f);
        var bid=Read(b).openings[0].id;
        Commit(OpeningLinks.Link(b,bid,asset,2,.6f));
        Check(OpeningLinks.Publish(a,source.id,rules).Count==5 && b.Proxies.Length==2 && a.Proxies.Length==3,"five linked windows on two walls");
        var db=Read(b);
        Check(Mathf.Abs(db.openings[0].Size.x-.8f)<.0001f,"proportional width");
        var detached=db.openings[1].id;
        Commit(OpeningLinks.Variant(b,detached,null));
        string local=JsonUtility.ToJson(Read(b).openings[1]);
        db=Read(b);
        db.openings[0].framed=true;
        db.openings[0].frameThickness=.025f; db.openings[0].frameWidth=.04f;
        Apply(b,db);
        Check(Read(b).openings[0].overrides.Contains("Frame"),"local trim override recorded");
        var da=Read(a);
        da.openings[0].ShapeAs(Shape.Arch);
        da.openings[0].origin.y=1.15f;
        Apply(a,da);
        var beforeA=Payload(a); var beforeB=Payload(b);
        var tooWide=rules; tooWide.minimumHostWidth=5;
        var invalid=OpeningLinks.Publish(a,source.id,tooWide);
        Check(!invalid.Ready && !invalid.Commit(out _) && Payload(a)==beforeA && Payload(b)==beforeB &&
              asset.Rules.minimumHostWidth==4,"incompatible host blocks whole batch");
        var preview=OpeningLinks.Publish(a,source.id,rules);
        Check(preview.Count==4 && preview.Ready && Payload(a)==beforeA && Payload(b)==beforeB,"four consumers preview without writes");
        Commit(preview);
        db=Read(b);
        Check(Read(a).openings.Concat(db.openings).Count(o=>o.points.Any(p=>p.curved))==4 &&
              JsonUtility.ToJson(db.openings[1])==local,"arch propagated to four and detached copy unchanged");
        Check(db.openings[0].framed && db.openings[0].origin.y==1.15f && db.openings[0].overrides.Contains("Frame"),"fixed sill and independent trim");
        Undo.PerformUndo();
        Check(Payload(a)==beforeA && Payload(b)==beforeB && asset.Read().points.Length==4,"one undo restores two scenes and master");
        Undo.PerformRedo();
        Check(Read(b).openings[0].points.Any(p=>p.curved) && asset.Read().points.Any(p=>p.curved),"redo restores linked edits");
        beforeB=Payload(b);
        db=Read(b); db.width=3.9f;
        Check(!WallCommands.Apply(b,db,b.Record.Revision,out _) && Payload(b)==beforeB,"shrinking below minimum preserves overrides");
        var stale=OpeningLinks.Publish(a,source.id,rules);
        db=Read(b); db.width=5;
        Apply(b,db);
        Check(!stale.Commit(out _) && Mathf.Abs(Read(b).openings[0].Size.x-5f/6)<.0001f,"stale preview refused after proportional resize");
        var pathA=prefix+"A.unity"; var pathB=prefix+"B.unity";
        AssetDatabase.SaveAssetIfDirty(asset);
        Check(EditorSceneManager.SaveScene(first,pathA) && EditorSceneManager.SaveScene(second,pathB),"save linked scenes");
        SceneManager.SetActiveScene(first);
        EditorSceneManager.CloseScene(second,true);
        var closed=OpeningLinks.Publish(a,source.id,rules);
        Check(!closed.Ready && closed.Error.Contains(pathB),"closed consumer blocks master edit");
        string moved=prefix+"Moved.unity";
        Check(string.IsNullOrEmpty(AssetDatabase.MoveAsset(pathB,moved)) &&
              OpeningLinks.Publish(a,source.id,rules).Error.Contains(moved),"index follows moved scene");
        Check(OpeningLinks.Variant(a,source.id,null).Ready,"detach available while consumer closed");
        File.WriteAllLines(Ticket,new[]{pathA,moved});
    }
    public static void Reload()
    {
        var files=File.ReadAllLines(Ticket);
        var a=Find(EditorSceneManager.OpenScene(files[0]));
        var b=Find(EditorSceneManager.OpenScene(files[1],OpenSceneMode.Additive));
        var o=Read(a).openings[0];
        var asset=OpeningLinks.Find(o.link);
        Check(asset && asset.Read().points.Any(p=>p.curved) && Read(b).openings[0].framed,"master and overrides survive restart");
        var preview=OpeningLinks.Publish(a,o.id,asset.Rules);
        Check(preview.Ready && preview.Count==4,"two reopened scenes indexed");
        Commit(OpeningLinks.Variant(b,Read(b).openings[0].id,Array.Empty<string>()));
        Check(!Read(b).openings[0].framed,"reset local override");
    }
}
