using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Forma.Editor
{
    // Synchronous editor-only batch. One change per component. Construct a fresh batch for a retry.
    public sealed partial class FormaTransaction
    {
        public readonly string Id = Guid.NewGuid().ToString("N");
        public readonly int Seed;
        public const int Schema = 1;
        readonly string title;
        readonly List<Edit> edits = new List<Edit>();
        bool finished;
        public bool IsPreview => !finished;
        public string ManifestPath => "FormaGenerated/" + Id + "/manifest.json";
        public string OutputDirectory => Path.Combine(Application.dataPath,"..","FormaGenerated",Id);

        [Serializable]
        public struct Change
        {
            public string targetId, action, parameter;
            public int before, after;
            public Vector2 value;
        }
        [Serializable]
        public sealed class Receipt
        {
            public int schema, seed;
            public string operationId, label, output;
            public Change[] changes;
            public string[] warnings;
        }
        sealed class Edit
        {
            public Component component;
            public bool providerCommand;
            public FormaRecord owner;
            public string snapshot,ownerState;
            public Transform parent;
            public Matrix4x4 matrix;
            public Change change;
            public byte[] output;
            public Func<string> check;
            public Func<bool> apply;
        }
        public FormaTransaction(string name,int seed=0)
        {
            title=string.IsNullOrWhiteSpace(name)?"Forma edit":name;
            Seed=seed;
        }
        static string Key(FormaRecord r)
        {
            return RecordIdentity.TryPersistentKey(r,out var key) ? key : "live/"+r.LiveId;
        }
        void Add(Component target,Change change,Func<string> check,Func<bool> apply,byte[] output=null)
        {
            if(finished || !target || edits.Any(e=>e.component==target))
                throw new InvalidOperationException("Select a distinct component in an open transaction.");
            var owner=target.GetComponent<FormaRecord>();
            if(!owner) throw new InvalidOperationException("Attach a Forma record first.");
            change.targetId=Key(owner);
            change.after=checked(change.before+1);
            edits.Add(new Edit { component=target,owner=owner,change=change,
                snapshot=EditorJsonUtility.ToJson(target),ownerState=EditorJsonUtility.ToJson(owner),
                matrix=target.transform.localToWorldMatrix,parent=target.transform.parent,
                check=check,apply=apply,output=output==null?null:(byte[])output.Clone() });
        }

        public void Parameter(FormaRecord r,string key,float value,int revision,byte[] output=null)
        {
            Add(r,new Change { action="parameter",parameter=key,value=new Vector2(value,0),before=revision },
                ()=>!r.CanSet(key,value,revision) ? "Stale, invalid or protected parameter." :
                    r.TryRead(key,out var old) && old.Equals(value) ? "Parameter is unchanged." : null,
                ()=>r.TrySet(key,value,revision),output);
        }

        public void Move(GeometryProfile p,string pointId,Vector2 xy,int revision)
        {
            Add(p,new Change {action="point",parameter=pointId,value=xy,before=revision},
                ()=>!p.CanMove(pointId,xy,revision,out var why) ? why :
                    p.Corners.Any(c=>c.pointId==pointId && c.xy.Equals(xy)) ? "Point is unchanged." : null,
                ()=>p.TryMove(pointId,xy,revision,out _));
        }

        public void Modifiers(ModifierStack stack,IEnumerable<Modifier> nodes,int revision)
        {
            var next=nodes.ToArray();
            Add(stack,new Change {action="modifiers",parameter="stack",before=revision},
                ()=>stack.Revision!=revision ? "Stale modifier stack." :
                    !ModifierStack.Validate(next,out var reason) ? reason :
                    stack.Nodes.SequenceEqual(next) ? "Stack is unchanged." : null,
                ()=>stack.Replace(next,revision));
        }

        public bool Preview(out Receipt receipt,out string error)
        {
            receipt=null;
            error=null;
            if(finished || edits.Count==0 || EditorApplication.isPlayingOrWillChangePlaymode)
                error="An open edit with targets in Edit Mode is required.";
            if(error!=null) return false;
            var warnings=new List<string>();
            foreach(var e in edits)
            {
                var c=e.component;
                if(!c || !e.owner || EditorUtility.IsPersistent(c) || !c.gameObject.scene.isLoaded ||
                    (e.providerCommand ? !FormaSdk.CanEditSource(c.gameObject) : EditorSceneManager.IsPreviewScene(c.gameObject.scene)) || e.owner.SchemaVersion!=FormaRecord.Schema ||
                    (c.hideFlags & HideFlags.NotEditable)!=0)
                { error="Target unavailable or read-only."; return false; }
                if(c.transform.parent!=e.parent || !c.transform.localToWorldMatrix.Equals(e.matrix) ||
                    Key(e.owner)!=e.change.targetId || EditorJsonUtility.ToJson(c)!=e.snapshot ||
                    EditorJsonUtility.ToJson(e.owner)!=e.ownerState)
                { error="The target changed. Start a fresh preview."; return false; }
                error=e.check();
                if(error!=null) return false;
                if(e.change.targetId.StartsWith("live/"))
                {
                    if(e.output!=null) { error="Save the scene before generating files."; return false; }
                    warnings.Add("Temporary ID on "+c.name+". Save before sharing the reference.");
                }
            }
            if(!PlanAnchors(warnings,out error)) return false;
            receipt=new Receipt {schema=Schema,seed=Seed,operationId=Id,label=title,
                output=edits.Any(e=>e.output!=null)?ManifestPath:null,
                changes=edits.Select(e=>e.change).Concat(followers.Where(f=>!requested.ContainsKey(f.binding)).Select(f=>f.change)).ToArray(),warnings=warnings.ToArray()};
            return true;
        }

        public void Cancel() { finished=true; edits.Clear(); }

        void Stage(Receipt receipt)
        {
            if(receipt.output==null) return;
            var folder=OutputDirectory;
            if(Directory.Exists(folder)) throw new IOException("Output revision already exists.");
            Directory.CreateDirectory(folder);
            // Write the manifest last. No source points to abandoned revisions.
            for(int i=0;i<edits.Count;i++)
                if(edits[i].output!=null) File.WriteAllBytes(Path.Combine(folder,i+".bin"),edits[i].output);
            File.WriteAllText(Path.Combine(folder,"manifest.json"),JsonUtility.ToJson(receipt,true));
        }

        public bool Commit(out Receipt receipt,out string error)
        {
            if(!Preview(out receipt,out error)) return false;
            finished=true;
            int group=-1;
            FormaRecord[] journal=null;
            try
            {
                if(receipt.output!=null)
                {
                    var records=edits.Select(e=>e.owner).Concat(followers.Select(f=>f.binding.GetComponent<FormaRecord>())).Distinct().ToArray();
                    RecoveryJournal.Begin(Id,records);
                    journal=records;
                }
                Stage(receipt);
                Undo.IncrementCurrentGroup();
                group=Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName(title);
                Undo.RegisterCompleteObjectUndo(edits.Select(e=>(UnityEngine.Object)e.component).Concat(followers.SelectMany(f=>new UnityEngine.Object[]{f.binding,f.binding.transform})).Distinct().ToArray(),title);
                foreach(var e in edits)
                {
                    if(!e.apply()) throw new InvalidOperationException("Commit rejected by "+e.component.name);
                    if(e.output!=null)
                    {
                        using var so=new SerializedObject(e.owner);
                        so.FindProperty("outputManifest").stringValue=ManifestPath;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    if(PrefabUtility.IsPartOfPrefabInstance(e.component))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(e.component);
                    EditorUtility.SetDirty(e.component);
                    EditorSceneManager.MarkSceneDirty(e.component.gameObject.scene);
                }
                foreach(var follow in followers) follow.Apply();
                if(journal!=null) RecoveryJournal.Applied(Id,journal);
                Undo.CollapseUndoOperations(group);
                if(journal!=null) RecoveryJournal.Finish(Id,"committed");
            }
            catch(Exception ex)
            {
                if(group>=0) Undo.RevertAllDownToGroup(group);
                error=ex.Message;
                if(journal!=null)
                    try { RecoveryJournal.Finish(Id,"rolled back"); }
                    catch(Exception io) { error+=" Journal pending. "+io.Message; }
                receipt=null;
                return false;
            }
            finally { if(group>=0) Undo.IncrementCurrentGroup(); }
            SessionState.SetString("Forma.LastCommit",JsonUtility.ToJson(receipt,true));
            return true;
        }
    }
}





