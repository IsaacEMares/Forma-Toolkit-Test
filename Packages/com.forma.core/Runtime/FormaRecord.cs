using System;
using System.Collections.Generic;
using UnityEngine;

namespace Forma
{
    [Serializable]
    public struct FormaParameter
    {
        public string name;
        public float value;
    }

    [Serializable]
    public sealed class FormaOperation
    {
        public string kind;
        public bool enabled = true;
        public List<FormaParameter> inputs = new List<FormaParameter>();
    }

    // Core owns the wire representation. Provider assemblies never appear in scene data.
    [Serializable]
    public struct ProviderPayload
    {
        public string providerId;
        public int format;
        public string base64;
        public byte[] Bytes()=>Convert.FromBase64String(base64);
    }

    [DisallowMultipleComponent, AddComponentMenu("Forma/Source Record")]
    public sealed class FormaRecord : MonoBehaviour, ISerializationCallbackReceiver
    {
        public const int Schema = 1;
        [SerializeField, HideInInspector] int schemaVersion = Schema;
        [SerializeField, HideInInspector] string localId = Guid.NewGuid().ToString("N");
        [SerializeField, HideInInspector] int revision;
        [SerializeField, HideInInspector] string outputManifest;
        public string OutputManifest => outputManifest;
        [SerializeField] FormaDefinition definition;
        [SerializeField] string roleOverride;
        [SerializeField] int floor;
        [SerializeField] string room;
        [SerializeField] bool exterior;
        [SerializeField] bool recipeLocked;
        [SerializeField] Material selectionMaterial;
        public int Floor=>floor;
        public string Room=>room;
        public bool Exterior=>exterior;
        public bool RecipeLocked=>recipeLocked;
        public Material SelectionMaterial=>selectionMaterial;
        [SerializeField] int seed;
        [SerializeField] List<FormaParameter> parameters = new List<FormaParameter>();
        [SerializeField] List<string> protectedFields = new List<string>();
        [SerializeField] List<FormaOperation> operations = new List<FormaOperation>();
        // Unity remaps references inside a cloned hierarchy and preserves outside references.
        [SerializeField] List<FormaRecord> links = new List<FormaRecord>();
        [SerializeField, HideInInspector] List<ProviderPayload> payloads=new List<ProviderPayload>();
        public IReadOnlyList<ProviderPayload> Payloads=>payloads.AsReadOnly();
        [NonSerialized] Dictionary<string,int> index;
        [NonSerialized] string liveId;

        public int SchemaVersion => schemaVersion;
        public string LocalId => localId;
        public int Revision => revision;
        public string LiveId => liveId ??= Guid.NewGuid().ToString("N");
        public string Role => !string.IsNullOrWhiteSpace(roleOverride) ? roleOverride :
            definition ? definition.defaultRole : "Object";
        public int Seed => seed;
        public FormaDefinition Definition => definition;
        public IReadOnlyList<FormaRecord> Links => links.AsReadOnly();
        public IReadOnlyList<FormaOperation> Operations => operations.AsReadOnly();
        public IReadOnlyList<FormaParameter> Parameters => parameters.AsReadOnly();
        public bool IsProtected(string key) => protectedFields.Contains(key);
        // The hierarchy owns the pose and parenting. Do not serialize a competing copy.
        public FormaRecord Parent => transform.parent ? transform.parent.GetComponentInParent<FormaRecord>(true) : null;

        void BuildIndex()
        {
            if (index != null) return;
            index = new Dictionary<string,int>(StringComparer.Ordinal);
            for (int i=0;i<parameters.Count;i++)
            {
                var key = parameters[i].name;
                if (string.IsNullOrWhiteSpace(key)) continue;
                index[key] = index.ContainsKey(key) ? -1 : i;
            }
        }
        public bool TryRead(string key, out float value)
        {
            value=0;
            if (schemaVersion!=Schema || string.IsNullOrWhiteSpace(key)) return false;
            BuildIndex();
            if (!index.TryGetValue(key,out int i) || i<0) return false;
            value=parameters[i].value;
            return true;
        }
        public bool CanSet(string key, float value, int expectedRevision)
        {
            if (schemaVersion!=Schema || expectedRevision!=revision || string.IsNullOrWhiteSpace(key)
                || IsProtected(key) || float.IsNaN(value) || float.IsInfinity(value)) return false;
            BuildIndex();
            return !index.TryGetValue(key,out int slot) || slot>=0;
        }
        public bool TrySet(string key, float value, int expectedRevision)
        {
            if(!CanSet(key,value,expectedRevision)) return false;
            var item = new FormaParameter{name=key,value=value};
            if (index.TryGetValue(key,out int i))
            {
                if (i<0) return false;
                if (parameters[i].value.Equals(value)) return true;
                parameters[i]=item;
            }
            else
            {
                index.Add(key,parameters.Count);
                parameters.Add(item);
            }
            revision++;
            return true;
        }
        public void OnBeforeSerialize() {}
        public void OnAfterDeserialize() { index=null; }
        void OnValidate() { index=null; }
    }
}



