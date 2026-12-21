using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Forma.Editor
{
    public sealed partial class FormaTransaction
    {
        sealed class Follow
        {
            internal AnchorBinding binding;
            internal AnchorSpec spec;
            internal Vector3 position;
            internal Change change;
            internal void Apply()
            {
                if(binding.transform.position!=position) binding.transform.position=position;
                binding.Store(spec);
                foreach(Component c in new Component[]{binding,binding.transform})
                {
                    if(PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
                    EditorUtility.SetDirty(c);
                }
            }
        }
        readonly List<Follow> followers=new List<Follow>();
        readonly Dictionary<AnchorBinding,AnchorSpec> requested=new Dictionary<AnchorBinding,AnchorSpec>();

        public void Bind(AnchorBinding binding,AnchorSpec spec,int revision)
        {
            var host=spec.host;
            int sourceRevision=host ? host.Revision : -1;
            var matrix=host ? host.transform.localToWorldMatrix : default;
            string rules=spec.rules ? EditorJsonUtility.ToJson(spec.rules) : null;
            Add(binding,new Change{action="bind",parameter=binding.Id,before=revision},
                ()=>binding.Revision!=revision ? "Stale anchor "+binding.Id :
                    host && (host.Revision!=sourceRevision || !host.transform.localToWorldMatrix.Equals(matrix))
                        ? "Host changed. Preview again for "+binding.Id :
                    rules!=(spec.rules ? EditorJsonUtility.ToJson(spec.rules) : null)
                        ? "Rules changed. Preview again for "+binding.Id : null,()=>true);
            requested.Add(binding,spec);
        }

        bool PlanAnchors(List<string> warnings,out string error)
        {
            followers.Clear();
            error=null;
            var moves=edits.Where(e=>e.component is GeometryProfile).ToDictionary(e=>(GeometryProfile)e.component);
            var scenes=moves.Keys.Select(p=>p.gameObject.scene).Concat(requested.Keys.Select(a=>a.gameObject.scene)).Distinct();
            var all=scenes.SelectMany(s=>s.GetRootGameObjects()).SelectMany(g=>g.GetComponentsInChildren<AnchorBinding>(true)).ToArray();
            // Limit evaluation to the edited roots and their dependants. A broken
            // graph in another building must not block this edit.
            var children=all.Where(a=>a.Spec.host && !requested.ContainsKey(a))
                .ToLookup(a=>a.Spec.host);
            var affected=new HashSet<AnchorBinding>(requested.Keys);
            var queue=new Queue<AnchorBinding>(requested.Keys);
            foreach(var root in moves.Keys)
                foreach(var child in children[root])
                    if(affected.Add(child)) queue.Enqueue(child);
            while(queue.Count>0)
                foreach(var profile in queue.Dequeue().GetComponentsInChildren<GeometryProfile>(true))
                    foreach(var child in children[profile])
                        if(affected.Add(child)) queue.Enqueue(child);
            var delta=new Dictionary<Transform,Vector3>();
            var completed=new HashSet<AnchorBinding>();
            var visiting=new HashSet<AnchorBinding>();
            string issue=null;

            bool Visit(AnchorBinding a)
            {
                if(!affected.Contains(a) || completed.Contains(a)) return true;
                if(!visiting.Add(a)) { issue="Anchor cycle at "+a.Id; return false; }
                bool direct=requested.TryGetValue(a,out var spec);
                if(!direct) spec=a.Spec;
                var host=spec.host;
                if(!host && !direct) { visiting.Remove(a); return true; }
                Vector3 shift=Vector3.zero;
                if(host)
                {
                    for(var t=host.transform;t;t=t.parent)
                    {
                        var parent=t.GetComponent<AnchorBinding>();
                        if(!parent) continue;
                        if(!Visit(parent)) return false;
                        if(delta.TryGetValue(t,out shift)) break;
                    }
                }
                visiting.Remove(a);
                completed.Add(a);
                Edit move=null;
                if(host) moves.TryGetValue(host,out move);
                if(!direct && move==null && shift==Vector3.zero) return true;
                if(a.GetComponent<FormaRecord>().SchemaVersion!=FormaRecord.Schema)
                { issue="Unsupported anchor source. Read-only "+a.Id; return false; }
                if(!direct && (a.Moved || spec.manual || a.Locked || !a.enabled ||
                    ((a.hideFlags|a.transform.hideFlags)&HideFlags.NotEditable)!=0))
                {
                    warnings.Add("Preserved override or lock on "+a.name+" ["+a.Id+"]");
                    return true;
                }
                if(!AnchorSolver.Preview(a,spec,out var pos,out issue,move?.change.parameter,move?.change.value??default)) return false;
                pos+=shift;
                if(spec.manual || a.Locked) pos=a.transform.position;
                if((a.transform.hideFlags&HideFlags.NotEditable)!=0 || !WallFrame.Inspect(a.transform,out _,out issue))
                { issue="Attachment transform unavailable "+a.Id+" "+issue; return false; }
                if(!direct && pos==a.transform.position) return true;
                delta[a.transform]=pos-a.transform.position;
                followers.Add(new Follow { binding=a,spec=spec,position=pos,
                    change=new Change{action="follow",targetId=Key(a.GetComponent<FormaRecord>()),parameter=a.Id,
                        value=pos,before=a.Revision,after=a.Revision+1} });
                return true;
            }
            foreach(var a in affected)
                if(!Visit(a)) { error=issue; return false; }
            return true;
        }
    }
}


