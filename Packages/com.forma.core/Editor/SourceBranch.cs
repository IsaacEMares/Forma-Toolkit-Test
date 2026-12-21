using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Forma.Editor
{
    // Only data crosses the sandbox boundary. No GameObjects, delegates or shared asset handles.
    [Serializable]
    public sealed class SourceBranch
    {
        public const int Format=2;
        public int format;
        public List<Entry> items=new List<Entry>();
        [Serializable]
        public sealed class Entry
        {
            public string key,localId,label,record,profile,stack,anchor,host,rules,definition,material,links;
            public int schema,revision,profileRevision,stackRevision,anchorRevision;
            public Vector3 position,scale;
            public Quaternion rotation;
            public string parent;
            public bool ReadOnly=>schema!=FormaRecord.Schema;
        }

        [Serializable]
        internal sealed class Values
        {
            public int revision;
            public string outputManifest;
            public List<FormaParameter> parameters;
            public List<ProviderPayload> payloads;
        }

        static string Reference(UnityEngine.Object obj)=>obj ? GlobalObjectId.GetGlobalObjectIdSlow(obj).ToString() : "";
        static string Data(UnityEngine.Object obj)=>obj ? JsonUtility.ToJson(obj) : "";
        public static Entry Capture(FormaRecord r)
        {
            if(!r || EditorUtility.IsPersistent(r) || EditorSceneManager.IsPreviewScene(r.gameObject.scene) ||
                !RecordIdentity.TryPersistentKey(r,out var id))
                throw new InvalidOperationException("Save the scene and its source records first.");
            var p=r.GetComponent<GeometryProfile>();
            var stack=r.GetComponent<ModifierStack>();
            var a=r.GetComponent<AnchorBinding>();
            var t=r.transform;
            var mat=r.SelectionMaterial;
            var renderer=r.GetComponent<Renderer>();
            if(!mat && renderer) mat=renderer.sharedMaterial;
            return new Entry {
                key=id,localId=r.LocalId,label=r.name,schema=r.SchemaVersion,revision=r.Revision,
                profileRevision=p?p.Revision:-1,stackRevision=stack?stack.Revision:-1,anchorRevision=a?a.Revision:-1,
                position=t.localPosition,rotation=t.localRotation,scale=t.localScale,parent=Reference(t.parent),
                record=StableData(r),profile=Data(p),stack=Data(stack),anchor=a?StableData(a):"",
                definition=Reference(r.Definition)+"|"+Data(r.Definition),
                rules=a ? Reference(a.Spec.rules)+"|"+Data(a.Spec.rules) : "",
                host=a?Reference(a.Spec.host):"",links=string.Join("|",r.Links.Select(x=>Reference(x))),
                material=mat ? Reference(mat)+"|"+mat.shader.name+"|"+mat.renderQueue : ""
            };
        }
        static string StableData(UnityEngine.Object source)
        {
            // Remove transient instance numbers. Persistent references are captured separately.
            return System.Text.RegularExpressions.Regex.Replace(Data(source),
                @"(?<!\\)""instanceID""\s*:\s*-?\d+",@"""instanceID"":0");
        }

        public static SourceBranch Snapshot(IEnumerable<FormaRecord> records)
        {
            var branch=new SourceBranch {format=Format,items=records.Distinct().Select(Capture)
                .OrderBy(e=>e.key,StringComparer.Ordinal).ToList()};
            branch.Index();
            return branch;
        }
        internal Dictionary<string,Entry> Index()
        {
            if(format!=Format || items==null || items.Any(e=>e==null || string.IsNullOrEmpty(e.key)))
                throw new InvalidOperationException("Unsupported or incomplete snapshot. Open read-only.");
            return items.ToDictionary(e=>e.key,StringComparer.Ordinal);
        }
        public string[] Compare(SourceBranch other)
        {
            var left=Index();
            var right=other.Index();
            return left.Keys.Union(right.Keys).OrderBy(k=>k,StringComparer.Ordinal).Select(k=>
                !left.ContainsKey(k) ? "+ "+right[k].label+" "+k :
                !right.ContainsKey(k) ? "- "+left[k].label+" "+k :
                JsonUtility.ToJson(left[k])!=JsonUtility.ToJson(right[k]) ? "Changed "+left[k].label+" "+k : null)
                .Where(s=>s!=null).ToArray();
        }
        public static string Migrate(string raw,out string log)
        {
            var copy=JsonUtility.FromJson<SourceBranch>(raw);
            if(copy==null || copy.format<0 || copy.format>Format || copy.items==null ||
               copy.items.Any(i=>i==null || i.ReadOnly))
                throw new InvalidOperationException("Unsupported branch or source schema. Read-only.");
            var changes=new List<string>();
            if(copy.format==0)
            {
                foreach(var e in copy.items)
                {
                    var data=JsonUtility.FromJson<Values>(e.record);
                    if(data==null) throw new InvalidOperationException("Missing source payload.");
                    e.revision=data.revision;
                }
                copy.format=1;
                changes.Add("0 → 1   Extracted record revisions.");
            }
            if(copy.format==1)
            {
                foreach(var e in copy.items)
                {
                    e.profileRevision=Revision(e.profile);
                    e.stackRevision=Revision(e.stack);
                    e.anchorRevision=Revision(e.anchor);
                }
                copy.format=2;
                changes.Add("1 → 2   Indexed component revisions.");
            }
            copy.Index();
            log=string.Join("\n",changes);
            return changes.Count==0 ? raw : JsonUtility.ToJson(copy,true);
        }
        static int Revision(string data)=>string.IsNullOrEmpty(data)?-1:JsonUtility.FromJson<Values>(data).revision;
    }
}

