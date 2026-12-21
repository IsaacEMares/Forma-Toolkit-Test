using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Forma
{
    public enum ModifierKind { Offset, Scale, TrimFrame, BoxCollider }
    public enum ResultKind { Profile, Frame, Box }

    [Serializable]
    public struct Modifier
    {
        public const string Source="source";
        public string id,input;
        public ModifierKind kind;
        public bool enabled;
        public Vector2 amount;
        [HideInInspector] public Vector2 recipeBaseline;
        public ResultKind Output => kind==ModifierKind.TrimFrame ? ResultKind.Frame :
            kind==ModifierKind.BoxCollider ? ResultKind.Box : ResultKind.Profile;

        public static Modifier Create(ModifierKind kind,string input=Source) => new Modifier {
            id=Guid.NewGuid().ToString("N"),input=input,enabled=true,kind=kind,
            amount=kind==ModifierKind.Scale ? Vector2.one :
                kind==ModifierKind.TrimFrame ? new Vector2(.1f,0) : Vector2.zero
        };
        public Modifier Duplicate()
        {
            var copy=this;
            copy.id=Guid.NewGuid().ToString("N");
            return copy;
        }
    }

#if UNITY_6000_7_OR_NEWER
    // The editor registers its activation listener for the lifetime of the domain.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    [ExecuteAlways,DisallowMultipleComponent,RequireComponent(typeof(GeometryProfile))]
    [AddComponentMenu("Forma/Modifier Stack")]
    public sealed class ModifierStack : MonoBehaviour
    {
        [SerializeField,HideInInspector] List<Modifier> nodes=new List<Modifier>();
        [SerializeField,HideInInspector] int revision;
        public static event Action<ModifierStack> Activated;
        void OnEnable()=>Activated?.Invoke(this);
        public int Revision=>revision;
        public IReadOnlyList<Modifier> Nodes=>nodes.AsReadOnly();

        public static bool Validate(IReadOnlyList<Modifier> list,out string error)
        {
            var seen=new HashSet<string>{Modifier.Source};
            var map=new Dictionary<string,Modifier>();
            foreach(var n in list)
            {
                error="Invalid or duplicate modifier ID "+n.id;
                if(string.IsNullOrWhiteSpace(n.id) || n.id==Modifier.Source || map.ContainsKey(n.id)) return false;
                map.Add(n.id,n);
            }
            foreach(var n in list)
            {
                var a=n.amount;
                error="Invalid settings for "+n.id;
                if(!Enum.IsDefined(typeof(ModifierKind),n.kind) || !WallFrame.Finite(a.x) || !WallFrame.Finite(a.y)
                    || (n.kind==ModifierKind.Scale && (a.x<=0 || a.y<=0))
                    || (n.kind==ModifierKind.TrimFrame && a.x<=0)) return false;
                if(n.input!=Modifier.Source)
                {
                    string pair=n.id+" needs "+n.input;
                    error="Missing input. "+pair;
                    if(n.input==null || !map.TryGetValue(n.input,out var parent)) return false;
                    error="Profile input required. "+pair+" which produces "+parent.Output;
                    if(parent.Output!=ResultKind.Profile) return false;
                    error="Cycle or invalid order. "+pair+" earlier in the stack.";
                    if(!seen.Contains(n.input)) return false;
                }
                seen.Add(n.id);
            }
            error=null;
            return true;
        }

        public bool Replace(IEnumerable<Modifier> changes,int expected)
        {
            if(expected!=revision || GetComponent<FormaRecord>().SchemaVersion!=FormaRecord.Schema) return false;
            var next=changes.ToList();
            if(!Validate(next,out _) || nodes.SequenceEqual(next)) return false;
            nodes=next;
            revision++;
            return true;
        }
    }
}




