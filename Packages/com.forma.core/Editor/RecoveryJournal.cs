using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Forma.Editor
{
    [InitializeOnLoad]
    public static class RecoveryJournal
    {
        public static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,"..","FormaRecovery"));
        public static string Folder(string id)
        {
            if(!Guid.TryParseExact(id,"N",out _)) throw new ArgumentException("Invalid operation ID.");
            return Path.Combine(Root,id);
        }
        public static string[] Pending()=>!Directory.Exists(Root)?Array.Empty<string>():
            Directory.GetDirectories(Root).Where(d=>Guid.TryParseExact(Path.GetFileName(d),"N",out _) &&
            File.Exists(Path.Combine(d,"before.json")) && !File.Exists(Path.Combine(d,"done")))
            .Select(Path.GetFileName).ToArray();

        static RecoveryJournal() { Subscribe(); }
        internal static void Subscribe()
        {
            EditorSceneManager.sceneSaved-=OnSaved;
            EditorSceneManager.sceneSaved+=OnSaved;
            EditorApplication.delayCall-=Notify;
            EditorApplication.delayCall+=Notify;
        }
        static void OnSaved(UnityEngine.SceneManagement.Scene scene)
        {
            foreach(string id in Pending())
            {
                var dir=Folder(id);
                if(!File.Exists(Path.Combine(dir,"restoring"))) continue;
                try
                {
                    var before=JsonUtility.FromJson<SourceBranch>(File.ReadAllText(Path.Combine(dir,"before.json")));
                    bool relevant=false,verified=true;
                    foreach(var item in before.Index().Values)
                    {
                        var r=Resolve<FormaRecord>(item.key);
                        if(r.gameObject.scene==scene) relevant=true;
                        else if(r.gameObject.scene.isDirty) { verified=false; break; }
                        if(JsonUtility.ToJson(SourceBranch.Capture(r))!=JsonUtility.ToJson(item))
                        { verified=false; break; }
                    }
                    if(relevant && verified) Finish(id,"saved after recovery");
                }
                catch(Exception e) { Debug.LogWarning("Forma recovery pending. "+e.Message); }
            }
        }
        static void Notify()
        {
            int count=Pending().Length;
            if(count>0) Debug.LogWarning("Forma has "+count+" interrupted operations. Review Tools → Forma → Sandbox and Recovery.");
        }

        internal static void Write(string path,string data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                byte[] bytes=System.Text.Encoding.UTF8.GetBytes(data);
                file.Write(bytes,0,bytes.Length);
                file.Flush(true);
            }
            File.Move(temp,path);
        }
        public static void Begin(string id,IEnumerable<FormaRecord> records)
        {
            var backup=SourceBranch.Snapshot(records);
            if(backup.items.Count==0 || backup.items.Any(e=>e.ReadOnly))
                throw new InvalidOperationException("A supported source schema is required.");
            Write(Path.Combine(Folder(id),"before.json"),JsonUtility.ToJson(backup,true));
        }
        public static void Applied(string id,IEnumerable<FormaRecord> records)=>
            Write(Path.Combine(Folder(id),"after.json"),JsonUtility.ToJson(SourceBranch.Snapshot(records),true));
        internal static void Finish(string id,string state)=>Write(Path.Combine(Folder(id),"done"),state);

        static T Resolve<T>(string key) where T:UnityEngine.Object
        {
            if(string.IsNullOrEmpty(key)) return null;
            if(!GlobalObjectId.TryParse(key,out var global) ||
                !(GlobalObjectId.GlobalObjectIdentifierToObjectSlow(global) is T target))
                throw new InvalidOperationException("Load the original scene and dependencies for "+key);
            return target;
        }
        [Serializable] sealed class AnchorData
        {
            public AnchorSpec spec=default;
            public int revision=0;
            public Vector3 appliedLocal=default;
            public string hostId="";
        }
        static void RestoreOne(FormaRecord record,SourceBranch.Entry old,SourceBranch.Entry current)
        {
            var components=new List<Component>();
            if(old.record!=current.record) components.Add(record);
            if(old.profile!=current.profile) components.Add(record.GetComponent<GeometryProfile>());
            if(old.stack!=current.stack) components.Add(record.GetComponent<ModifierStack>());
            if(old.anchor!=current.anchor) components.Add(record.GetComponent<AnchorBinding>());
            if(!old.position.Equals(current.position)) components.Add(record.transform);
            if(components.Any(c=>!c || (c.hideFlags&HideFlags.NotEditable)!=0))
                throw new InvalidOperationException("Component unavailable or protected.");
            if(components.Count==0) throw new InvalidOperationException("Unsupported source change.");
            Undo.RegisterCompleteObjectUndo(components.ToArray(),"Recover Forma source");
            foreach(var c in components)
            {
                if(c==record)
                {
                    var data=JsonUtility.FromJson<SourceBranch.Values>(old.record);
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(data),record);
                    record.OnAfterDeserialize();
                }
                else if(c is Transform t) t.localPosition=old.position;
                else if(c is AnchorBinding a)
                {
                    var data=JsonUtility.FromJson<AnchorData>(old.anchor);
                    data.spec.host=Resolve<GeometryProfile>(old.host);
                    data.spec.rules=Resolve<AnchorRules>(old.rules.Split('|')[0]);
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(data),a);
                }
                else JsonUtility.FromJsonOverwrite(c is GeometryProfile ? old.profile : old.stack,c);
                if(PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
                EditorUtility.SetDirty(c);
            }
            EditorSceneManager.MarkSceneDirty(record.gameObject.scene);
        }

        public static bool Recover(string id,bool commit,out string report)
        {
            int group=-1;
            try
            {
                if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Use Edit Mode.");
                string dir=Folder(id);
                if(File.Exists(Path.Combine(dir,"done"))) throw new InvalidOperationException("Journal already closed.");
                var before=JsonUtility.FromJson<SourceBranch>(File.ReadAllText(Path.Combine(dir,"before.json")));
                var initial=before.Index();
                string path=Path.Combine(dir,"after.json");
                var after=File.Exists(path)?JsonUtility.FromJson<SourceBranch>(File.ReadAllText(path)).Index():initial;
                var changed=new List<FormaRecord>();
                foreach(var pair in initial)
                {
                    var record=Resolve<FormaRecord>(pair.Key);
                    var live=SourceBranch.Capture(record);
                    if(live.ReadOnly || pair.Value.ReadOnly || live.localId!=pair.Value.localId ||
                        !after.TryGetValue(pair.Key,out var expected) || expected.ReadOnly)
                        throw new InvalidOperationException("Unknown schema or identity mismatch. Read-only.");
                    string data=JsonUtility.ToJson(live);
                    if(data==JsonUtility.ToJson(pair.Value)) continue;
                    if(data!=JsonUtility.ToJson(expected))
                        throw new InvalidOperationException("Source diverged. Preserving "+live.label+" "+live.key);
                    changed.Add(record);
                }
                report=changed.Count+" of "+initial.Count+" sources need restoration. "+string.Join(", ",changed.Select(r=>r.name));
                if(!commit) return true;
                Undo.IncrementCurrentGroup();
                group=Undo.GetCurrentGroup();
                foreach(var r in changed)
                {
                    var live=SourceBranch.Capture(r);
                    RestoreOne(r,initial[live.key],live);
                }
                foreach(var r in changed)
                {
                    var restored=SourceBranch.Capture(r);
                    if(JsonUtility.ToJson(restored)!=JsonUtility.ToJson(initial[restored.key]))
                        throw new InvalidOperationException("Restore verification failed for "+r.name);
                }
                Undo.CollapseUndoOperations(group);
                string marker=Path.Combine(dir,"restoring");
                if(changed.Count==0 && initial.Keys.All(k=>!Resolve<FormaRecord>(k).gameObject.scene.isDirty))
                    Finish(id,"already restored");
                else if(!File.Exists(marker)) Write(marker,"waiting for scene save");
                report="Verified "+initial.Count+" sources. Restored "+changed.Count+". Save the scene to persist restored changes.";
                return true;
            }
            catch(Exception ex)
            {
                if(group>=0) Undo.RevertAllDownToGroup(group);
                report=ex.Message;
                return false;
            }
            finally { if(group>=0) Undo.IncrementCurrentGroup(); }
        }
    }
}

