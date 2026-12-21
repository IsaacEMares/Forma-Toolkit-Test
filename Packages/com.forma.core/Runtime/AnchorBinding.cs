using System;
using UnityEngine;

namespace Forma
{
    public enum AnchorSite { Face, Edge, Socket }
    public enum Waiver { None, Grid, Symmetry }
    [Serializable]
    public struct AnchorSpec
    {
        public GeometryProfile host;
        public AnchorSite site;
        public string edge;
        public int socket;
        public Vector2 fraction;
        public Vector3 offset;
        public AnchorRules rules;
        public bool lockX,lockY;
        public Vector2 locked;
        public Waiver ignore;
        public bool manual;
    }

    [DisallowMultipleComponent,RequireComponent(typeof(FormaRecord))]
    [AddComponentMenu("Forma/Anchor Binding")]
    public sealed class AnchorBinding : MonoBehaviour
    {
        [SerializeField] AnchorSpec spec=new AnchorSpec { fraction=new Vector2(.5f,.5f) };
        [SerializeField] int revision;
        [SerializeField] Vector3 appliedLocal;
        [SerializeField] string hostId;
        [SerializeField] string id=Guid.NewGuid().ToString("N");
        public AnchorSpec Spec=>spec;
        public string Id=>id;
        public string HostId=>hostId;
        public int Revision=>revision;
        public bool Moved=>revision>0 && (transform.localPosition-appliedLocal).sqrMagnitude>1e-10f;
        public bool Locked=>GetComponent<FormaRecord>().IsProtected("position");
        public void Store(AnchorSpec value)
        {
            if(GetComponent<FormaRecord>().SchemaVersion!=FormaRecord.Schema) throw new InvalidOperationException("Read-only source.");
            spec=value;
            hostId=value.host.GetComponent<FormaRecord>().LocalId;
            appliedLocal=transform.localPosition;
            revision++;
        }
    }
}

