using System;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Forma.Cut
{
    [ExecuteAlways,DisallowMultipleComponent,RequireComponent(typeof(FormaRecord))]
    public sealed class WallAuthoring : MonoBehaviour
    {
        public Material front,back,reveal,edge,trim;
#if UNITY_EDITOR
        // Real asset references make dependencies discoverable in unopened scenes.
        [HideInInspector] public OpeningDefinition[] definitions=Array.Empty<OpeningDefinition>();
#endif
        public FormaRecord Record=>GetComponent<FormaRecord>();
        public WallSurface Surface=>GetComponentsInChildren<WallSurface>(true).FirstOrDefault(s=>s.transform.parent==transform);
        public OpeningProxy[] Proxies=>GetComponentsInChildren<OpeningProxy>(true).Where(p=>p.transform.parent==transform).ToArray();
        Mesh generated;
        Material fallbackMaterial;
        OpeningProxy[] handles=Array.Empty<OpeningProxy>();
        FormaRecord source;
        int revision=-1;
        WallDocument current;
        public string Issue {get;private set;}
        public bool Read(out WallDocument doc,out string reason)
        {
            doc=null;
            reason="Missing or incompatible wall data.";
            var record=Record;
            if(!record || record.SchemaVersion!=FormaRecord.Schema) return false;
            var data=record.Payloads.Where(v=>v.providerId==WallDocument.Provider).ToArray();
            if(data.Length!=1 || data[0].format!=1) return false;
            try
            {
                doc=JsonUtility.FromJson<WallDocument>(Encoding.UTF8.GetString(data[0].Bytes()));
                return doc!=null && doc.Validate(out reason);
            }
            catch(Exception ex) { reason=ex.Message; return false; }
        }

        void OnEnable() { source=Record; revision=-1; }
        void OnValidate() { revision=-1; }
        void OnTransformChildrenChanged() { revision=-1; }
        void Start() { if(!generated) Refresh(); }
        void Update()
        {
            if(source && revision!=source.Revision) Refresh();
            if(current==null || Application.isPlaying) return;
            if(surfaceTransform && (surfaceTransform.localPosition!=Vector3.zero ||
               surfaceTransform.localRotation!=Quaternion.identity || surfaceTransform.localScale!=Vector3.one))
                ResetSurface();
            foreach(var proxy in handles)
                if(proxy) foreach(var o in current.openings)
                    if(o.id==proxy.Id && (!proxy.transform.localPosition.Equals((Vector3)o.origin) ||
                        proxy.transform.localRotation!=Quaternion.identity || proxy.transform.localScale!=Vector3.one))
                        proxy.Align(o);
        }
        Transform surfaceTransform;
        void ResetSurface()
        {
            surfaceTransform.localPosition=Vector3.zero;
            surfaceTransform.localRotation=Quaternion.identity;
            surfaceTransform.localScale=Vector3.one;
        }
        public void Refresh()
        {
            if(Record) revision=Record.Revision;
            if(!Read(out var doc,out var reason)) { Issue=reason; current=null; return; }
            var child=Surface;
            if(!child) { Issue="Restore the generated surface with Repair children."; return; }
            var filter=child.GetComponent<MeshFilter>();
            var renderer=child.GetComponent<MeshRenderer>();
            var collider=child.GetComponent<MeshCollider>();
            if(!generated) generated=new Mesh{name="Forma wall (generated)",hideFlags=HideFlags.DontSave};
            try { WallMesh.Build(doc,generated); }
            catch(ArgumentException ex) { Issue=ex.Message; return; }
            collider.sharedMesh=null;
            filter.sharedMesh=generated;
            collider.sharedMesh=generated;
            var pipeline=GraphicsSettings.currentRenderPipeline;
            var fallback=pipeline?pipeline.defaultMaterial:null;
#if UNITY_EDITOR
            if(!fallback) fallback=UnityEditor.AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
#endif
            if(!fallback && !front)
            {
                if(!fallbackMaterial) fallbackMaterial=new Material(Shader.Find("Standard")){hideFlags=HideFlags.DontSave};
                fallback=fallbackMaterial;
            }
            Material main=front?front:fallback;
            var materials=new[]{main,back?back:main,reveal?reveal:main,edge?edge:main};
            renderer.sharedMaterials=generated.subMeshCount==5?materials.Append(trim?trim:main).ToArray():materials;
            surfaceTransform=child.transform;
            ResetSurface();
            handles=Proxies;
            foreach(var proxy in handles)
            {
                var item=doc.openings.Find(o=>o.id==proxy.Id);
                if(item!=null) proxy.Align(item);
            }
            current=doc;
            revision=Record.Revision;
            Issue=null;
        }
        void OnDisable()
        {
            if(fallbackMaterial)
            {
                if(Application.isPlaying) Destroy(fallbackMaterial);
                else DestroyImmediate(fallbackMaterial);
            }
            if(!generated) return;
            if(Application.isPlaying) Destroy(generated);
            else DestroyImmediate(generated);
        }
    }
}
