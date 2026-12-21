using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;

namespace Forma.Editor
{
    public sealed class FormaRecipe : ScriptableObject
    {
        [SerializeField,HideInInspector] int schema=1;
        public SceneAsset scene;
        public string role,room;
        public bool useFloor;
        public int floor;
        public bool exteriorOnly;
        public Material material;
        public FaceSet faces;
        public bool filterAngle;
        public Vector3 direction=Vector3.forward;
        [Range(0,180)] public float maxAngle=30;
        [HideInInspector] public string seedFace;
        [HideInInspector] public List<Modifier> commands=new List<Modifier>();
        [SerializeField,HideInInspector] string template;
        [SerializeField,HideInInspector] string[] snapshot=Array.Empty<string>();
        [SerializeField,HideInInspector] bool recordedRun;
        public bool HasRun=>recordedRun;
        public bool Supported=>schema==1;
        public int SnapshotSize=>snapshot.Length;

        [MenuItem("Tools/Forma/Create Selection Recipe")]
        public static void Create()
        {
            var asset=CreateInstance<FormaRecipe>();
            asset.scene=AssetDatabase.LoadAssetAtPath<SceneAsset>(SceneManager.GetActiveScene().path);
            asset.commands.Add(Modifier.Create(ModifierKind.TrimFrame));
            ProjectWindowUtil.CreateAsset(asset,"Forma Recipe.asset");
        }
        public bool Record(ModifierStack source,out string error)
        {
            error="Choose a saved profile with at least one modifier.";
            if(!Supported || !source || source.Nodes.Count==0 ||
                !RecordIdentity.TryPersistentKey(source.GetComponent<FormaRecord>(),out var key) ||
                !ModifierStack.Validate(source.Nodes,out error)) return false;
            if(recordedRun) { error="Record into a new recipe to preserve the saved commands."; return false; }
            Undo.RecordObject(this,"Record Forma recipe");
            template=key;
            commands=source.Nodes.ToList();
            EditorUtility.SetDirty(this);
            return true;
        }

        public sealed class Preview
        {
            public readonly List<string> Matches=new List<string>(),Excluded=new List<string>(),
                Conflicts=new List<string>(),Added=new List<string>(),Removed=new List<string>();
            public readonly List<ProfileFace> Faces=new List<ProfileFace>();
            internal readonly Dictionary<GeometryProfile,List<Modifier>> Writes=new Dictionary<GeometryProfile,List<Modifier>>();
            internal readonly List<string> Checks=new List<string>();
            internal string[] Ids=>Faces.Select(f=>f.Id).OrderBy(id=>id,StringComparer.Ordinal).ToArray();
            public int Count=>Writes.Count;
            internal bool Same(Preview other)=>other!=null && Conflicts.Count==0 && other.Conflicts.Count==0 &&
                Checks.SequenceEqual(other.Checks) && Ids.SequenceEqual(other.Ids) &&
                Matches.SequenceEqual(other.Matches) && Excluded.SequenceEqual(other.Excluded);
        }

        public Preview DryRun()
        {
            var result=new Preview();
            try { Plan(result); }
            catch(Exception e) { result.Conflicts.Add(e.Message); }
            return result;
        }
        void Plan(Preview result)
        {
            if(!Supported || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Requires recipe schema 1 in Edit Mode.");
            using(var data=new SerializedObject(this))
            {
                var filter=data.FindProperty("material");
#if UNITY_6000_7_OR_NEWER
                if(!material && filter.objectReferenceEntityIdValue!=default)
#else
                if(!material && filter.objectReferenceInstanceIDValue!=0)
#endif
                    throw new InvalidOperationException("The material filter is missing. Choose a replacement.");
            }
            var path=AssetDatabase.GetAssetPath(scene);
            var target=SceneManager.GetSceneByPath(path);
            if(!scene || !target.IsValid() || !target.isLoaded || string.IsNullOrEmpty(path))
                throw new InvalidOperationException("Choose a saved, loaded scene.");
            var guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(this));
            if(string.IsNullOrEmpty(guid)) throw new InvalidOperationException("Save this recipe as an asset first.");
            if(commands.Count==0) throw new InvalidOperationException("Record at least one command.");
            if(!ModifierStack.Validate(commands,out var error)) throw new InvalidOperationException(error);
            if(filterAngle && (!(direction.sqrMagnitude>1e-10f) || !(maxAngle>=0 && maxAngle<=180)))
                throw new InvalidOperationException("Choose a direction and an angle from 0 to 180.");
            result.Checks.Add(EditorJsonUtility.ToJson(this));
            var all=new List<ProfileFace>();
            var keys=new Dictionary<GeometryProfile,string>();
            foreach(var root in target.GetRootGameObjects())
            foreach(var p in root.GetComponentsInChildren<GeometryProfile>(true))
            {
                var r=p.GetComponent<FormaRecord>();
                if(!RecordIdentity.TryPersistentKey(r,out var key))
                { result.Conflicts.Add(p.name+" requires a saved scene occurrence."); continue; }
                keys.Add(p,key);
                all.AddRange(ProfileFace.Build(p,key));
            }
            var selected=ProfileFace.Select(all,faces,all.FirstOrDefault(f=>f.Id==seedFace))
                .Where(f=>!filterAngle || Vector3.Angle(direction,f.Normal)<=maxAngle).ToLookup(f=>f.Profile);
            foreach(var pair in keys.OrderBy(k=>k.Value,StringComparer.Ordinal))
            {
                var p=pair.Key;
                string key=pair.Value;
                var r=p.GetComponent<FormaRecord>();
                var renderer=p.GetComponent<Renderer>();
                var mat=r.SelectionMaterial ? r.SelectionMaterial : renderer ? renderer.sharedMaterial : null;
                string why=key==template ? "recording source" :
                    !selected.Contains(p) ? "face or angle" :
                    !string.IsNullOrEmpty(role) && !string.Equals(r.Role,role,StringComparison.OrdinalIgnoreCase) ? "role" :
                    useFloor && floor!=r.Floor ? "floor" :
                    !string.IsNullOrEmpty(room) && !string.Equals(room,r.Room,StringComparison.OrdinalIgnoreCase) ? "room" :
                    exteriorOnly && !r.Exterior ? "interior" :
                    material && mat!=material ? "material" : null;
                if(why!=null) { result.Excluded.Add(p.name+" • "+why); continue; }
                result.Faces.AddRange(selected[p]);
                var stack=p.GetComponent<ModifierStack>();
                result.Checks.Add(key+"|"+p.Revision+"|"+r.Revision+"|"+(stack ? EditorJsonUtility.ToJson(stack) : "new"));
                if(r.RecipeLocked || r.IsProtected("modifiers") || r.IsProtected("geometry") ||
                   r.IsProtected("position") || ((p.hideFlags|p.gameObject.hideFlags|r.hideFlags)&HideFlags.NotEditable)!=0 ||
                   (stack && (!stack.enabled || (stack.hideFlags&HideFlags.NotEditable)!=0)))
                { result.Excluded.Add(p.name+" • locked"); continue; }
                if(r.SchemaVersion!=FormaRecord.Schema || !WallFrame.Inspect(p.transform,out _,out _))
                { result.Conflicts.Add(p.name+" • unsupported schema or transform"); continue; }
                var nodes=stack ? stack.Nodes.ToList() : new List<Modifier>();
                bool changed=false;
                foreach(var command in commands)
                {
                    var n=command;
                    // IDs are scoped to the owning stack. Map dependencies into the same namespace.
                    string Map(string id)=>id==Modifier.Source?id:"recipe-"+guid+"-"+id;
                    n.id=Map(command.id);
                    n.input=Map(command.input);
                    n.recipeBaseline=n.amount;
                    int index=nodes.FindIndex(m=>m.id==n.id);
                    if(index<0) { nodes.Add(n); changed=true; continue; }
                    var old=nodes[index];
                    if(old.Equals(n)) continue;
                    if(old.kind!=n.kind || old.input!=n.input || old.enabled!=n.enabled || !old.amount.Equals(old.recipeBaseline))
                    { result.Conflicts.Add(p.name+" • hand-edited "+n.id); continue; }
                    nodes[index]=n;
                    changed=true;
                }
                if(!ModifierStack.Validate(nodes,out var issue)) { result.Conflicts.Add(p.name+" • "+issue); continue; }
                result.Matches.Add(p.name+(changed?" • apply":" • up to date"));
                if(changed) result.Writes.Add(p,nodes);
            }
            result.Added.AddRange(result.Ids.Except(snapshot));
            result.Removed.AddRange(snapshot.Except(result.Ids));
        }

        public bool Apply(Preview preview,out string message)
        {
            var current=DryRun();
            message="Preview is stale or has conflicts. Run again.";
            if(!current.Same(preview)) return false;
            if(current.Count==0 && current.Added.Count==0 && current.Removed.Count==0)
            { message="Already up to date."; return true; }
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            try
            {
                var tx=new FormaTransaction("Apply Forma recipe");
                foreach(var pair in current.Writes)
                {
                    var stack=pair.Key.GetComponent<ModifierStack>();
                    if(!stack) stack=Undo.AddComponent<ModifierStack>(pair.Key.gameObject);
                    if(!stack) throw new InvalidOperationException("Unable to attach a stack.");
                    tx.Modifiers(stack,pair.Value,stack.Revision);
                }
                if(current.Count>0 && !tx.Commit(out _,out var issue)) throw new InvalidOperationException(issue);
                Undo.RegisterCompleteObjectUndo(this,"Update Forma selection snapshot");
                snapshot=current.Ids;
                recordedRun=true;
                EditorUtility.SetDirty(this);
                Undo.SetCurrentGroupName("Apply Forma recipe");
                Undo.CollapseUndoOperations(group);
                message="Updated "+current.Count+" profiles.";
                return true;
            }
            catch(Exception ex) { Undo.RevertAllDownToGroup(group); message=ex.Message; return false; }
            finally { Undo.IncrementCurrentGroup(); }
        }
    }
}


