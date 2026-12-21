using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Forma.Cut.Editor
{
    // Rebuild from asset dependencies at each preview and commit. Never trust
    // a cached scene path after a rename, move, import or additive scene load.
    internal sealed class OpeningIndex
    {
        internal readonly List<WallAuthoring> walls=new List<WallAuthoring>();
        internal readonly List<string> unknown=new List<string>();
        internal OpeningIndex(OpeningDefinition asset,string key)
        {
            string path=AssetDatabase.GetAssetPath(asset);
            var loaded=new HashSet<string>();
            for(int i=0;i<SceneManager.sceneCount;i++)
            {
                var scene=SceneManager.GetSceneAt(i);
                if(!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
                loaded.Add(scene.path);
                foreach(var wall in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WallAuthoring>(true)))
                {
                    if(!wall.Read(out var d,out _))
                    {
                        if(wall.definitions==null || wall.definitions.Contains(asset))
                            unknown.Add(scene.name+" / "+wall.name+" has unreadable wall data.");
                        continue;
                    }
                    if(d.openings.Any(o=>o.link==key)) walls.Add(wall);
                }
            }
            foreach(string guid in AssetDatabase.FindAssets("t:Scene",new[]{"Assets"})
                .Concat(AssetDatabase.FindAssets("t:Prefab",new[]{"Assets"})))
            {
                string file=AssetDatabase.GUIDToAssetPath(guid);
                if(loaded.Contains(file)) continue;
                if(AssetDatabase.GetDependencies(file,false).Contains(path))
                    unknown.Add("Unresolved consumer "+file+". Open the scene additively or detach a local copy.");
            }
        }
    }

    public static partial class OpeningLinks
    {
        public sealed class Batch
        {
            internal sealed class Entry
            {
                internal WallAuthoring wall;
                internal int revision;
                internal WallDocument doc;
                internal string scene;
                internal Matrix4x4 matrix;
                internal List<Opening> affected=new List<Opening>();
                internal string conflict;
            }
            internal readonly List<Entry> entries=new List<Entry>();
            internal OpeningDefinition asset;
            internal Opening master;
            internal OpeningRules rules;
            internal float basis;
            internal string key,snapshot;
            internal readonly List<string> errors=new List<string>();
            public string Error=>string.Join("\n",errors);
            public bool Ready=>entries.Count>0 && errors.Count==0;
            public int Count=>entries.Sum(e=>e.affected.Count);

            internal void Add(WallAuthoring wall,Action<Entry> update)
            {
                var e=new Entry{wall=wall,scene=wall.gameObject.scene.path,revision=wall.Record.Revision,
                    matrix=wall.transform.localToWorldMatrix};
                entries.Add(e);
                try
                {
                    if(!WallCommands.Editable(wall) || wall.Record.IsProtected("providers") ||
                        EditorSceneManager.IsPreviewScene(wall.gameObject.scene))
                        throw new ArgumentException("Select an editable wall in a regular scene.");
                    if(!wall.Read(out e.doc,out var why)) throw new ArgumentException(why);
                    update(e);
                    if(!e.doc.Validate(out why)) throw new ArgumentException(why);
                    CheckRules(e.doc,master==null?null:key,rules);
                    var mesh=new Mesh();
                    try { WallMesh.Build(e.doc,mesh); }
                    finally { UnityEngine.Object.DestroyImmediate(mesh); }
                }
                catch(Exception ex)
                {
                    e.conflict=ex.Message;
                    errors.Add(wall.gameObject.scene.name+" / "+wall.name+" — "+ex.Message);
                }
            }
            public bool Commit(out string error)
            {
                error=Error;
                if(!Ready) return false;
                try
                {
                    if(key!=null && (!asset || Key(asset)!=key || EditorJsonUtility.ToJson(asset)!=snapshot))
                        throw new ArgumentException("Definition changed. Preview again.");
                    if(master!=null)
                    {
                        var index=new OpeningIndex(asset,key);
                        if(index.unknown.Count!=0 || !new HashSet<WallAuthoring>(index.walls).SetEquals(entries.Select(e=>e.wall)))
                            throw new ArgumentException("Consumer list changed. Preview again.");
                        if(!AssetDatabase.IsOpenForEdit(asset)) throw new ArgumentException("Definition is read-only.");
                    }
                    foreach(var e in entries)
                    {
                        if(!WallCommands.Editable(e.wall) || e.wall.Record.Revision!=e.revision ||
                            e.wall.gameObject.scene.path!=e.scene || !e.wall.transform.localToWorldMatrix.Equals(e.matrix))
                            throw new ArgumentException("Wall changed. Preview again.");
                        CheckRules(e.doc,master==null?null:key,rules);
                    }
                }
                catch(Exception ex) { error=ex.Message; return false; }

                Undo.IncrementCurrentGroup();
                int group=Undo.GetCurrentGroup();
                try
                {
                    foreach(var e in entries)
                        if(!WallCommands.ApplyResolved(e.wall,e.doc,e.revision,true,out error))
                            throw new InvalidOperationException(error);
                    if(master!=null)
                    {
                        Undo.RegisterCompleteObjectUndo(asset,"Publish opening definition");
                        asset.Capture(master,basis,rules);
                        EditorUtility.SetDirty(asset);
                    }
                    Undo.SetCurrentGroupName("Edit linked openings");
                    Undo.CollapseUndoOperations(group);
                    return true;
                }
                catch(Exception ex)
                {
                    Undo.RevertAllDownToGroup(group);
                    foreach(var e in entries) if(e.wall) e.wall.Refresh();
                    error=ex.Message;
                    return false;
                }
                finally { Undo.IncrementCurrentGroup(); }
            }
        }
        static Batch Begin(OpeningDefinition asset)=>new Batch{asset=asset,key=Key(asset),
            snapshot=EditorJsonUtility.ToJson(asset),rules=asset.Rules,basis=asset.ReferenceWidth};
        public static Batch Link(WallAuthoring wall,string id,OpeningDefinition asset,int count=1,float spacing=.2f)
        {
            var plan=Begin(asset);
            plan.Add(wall,e=>{
                if(count<1 || count>128 || !(spacing>=0) || float.IsInfinity(spacing))
                    throw new ArgumentException("Use 1–128 instances and a non-negative gap.");
                var o=e.doc.openings.First(x=>x.id==id);
                if(!string.IsNullOrEmpty(o.link) && o.link!=plan.key) throw new ArgumentException("Detach before changing definitions.");
                o.link=plan.key;
                Resolve(o,asset.Read(),plan.rules,plan.basis,e.doc.width);
                e.affected.Add(o);
                for(int i=1;i<count;i++)
                {
                    var origin=o.origin+Vector2.right*(i*(o.Size.x+spacing));
                    var copy=Opening.Rectangle(e.doc.id,o.kind,origin,o.Size);
                    copy.link=plan.key;
                    Resolve(copy,asset.Read(),plan.rules,plan.basis,e.doc.width);
                    e.doc.openings.Add(copy);
                    e.affected.Add(copy);
                }
            });
            return plan;
        }
        public static Batch Variant(WallAuthoring wall,string id,string[] keep)
        {
            if(!wall.Read(out var current,out var why)) throw new ArgumentException(why);
            var selected=current.openings.First(o=>o.id==id);
            var plan=keep==null?new Batch():Begin(Find(selected.link));
            plan.Add(wall,e=>{
                var o=e.doc.openings.First(x=>x.id==id);
                o.overrides.RemoveAll(Groups.Contains);
                if(keep==null) o.link=null;
                else
                {
                    o.overrides.AddRange(Groups.Intersect(keep));
                    Resolve(o,plan.asset.Read(),plan.rules,plan.basis,e.doc.width);
                }
                e.affected.Add(o);
            });
            return plan;
        }
        public static Batch Publish(WallAuthoring wall,string id,OpeningRules rules)
        {
            if(!wall.Read(out var current,out var why)) throw new ArgumentException(why);
            var source=current.openings.First(o=>o.id==id);
            var plan=Begin(Find(source.link));
            plan.master=source; plan.basis=current.width; plan.rules=rules;
            var index=new OpeningIndex(plan.asset,plan.key);
            plan.errors.AddRange(index.unknown);
            if(!index.walls.Contains(wall)) plan.errors.Add("The source must be in a loaded regular scene.");
            foreach(var consumer in index.walls)
                plan.Add(consumer,e=>{
                    foreach(var o in e.doc.openings.Where(x=>x.link==plan.key))
                    {
                        e.affected.Add(o);
                        if(wall==consumer && id==o.id) o.overrides.RemoveAll(Groups.Contains);
                        Resolve(o,source,rules,plan.basis,e.doc.width);
                    }
                });
            return plan;
        }
    }
}
