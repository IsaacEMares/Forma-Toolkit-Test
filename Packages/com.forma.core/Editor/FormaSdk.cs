using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Forma.Editor
{
    public enum AdapterArea { General, Rendering, Camera, Navigation, Networking, ExternalFormat }
    public enum CapabilityKind { Serializer, Command, Inspector, Validator, Bake }
    public interface IFormaCodec
    {
        object Create();
        object Read(int format,byte[] bytes);
        byte[] Write(object value);
    }

    public sealed class Capability
    {
        public readonly string Id,Deprecation;
        public readonly int Version;
        public readonly CapabilityKind Kind;
        internal readonly Delegate Handler;
        Capability(string id,int version,CapabilityKind kind,Delegate handler,string deprecation)
        {
            if(string.IsNullOrWhiteSpace(id) || version<1 || handler==null)
                throw new ArgumentException("A capability needs an ID, version and handler.");
            Id=id; Version=version; Kind=kind; Handler=handler; Deprecation=deprecation;
        }
        public static Capability Command(string id,int v,Func<object,string,object> edit,string deprecated=null)
            =>new Capability(id,v,CapabilityKind.Command,edit,deprecated);
        public static Capability Inspector(string id,int v,Func<object,string> describe,string deprecated=null)
            =>new Capability(id,v,CapabilityKind.Inspector,describe,deprecated);
        public static Capability Validator(string id,int v,Func<object,string> error,string deprecated=null)
            =>new Capability(id,v,CapabilityKind.Validator,error,deprecated);
        public static Capability Bake(string id,int v,Func<object,byte[]> generate,string deprecated=null)
            =>new Capability(id,v,CapabilityKind.Bake,generate,deprecated);
        internal static Capability Serializer(int v,IFormaCodec codec)
            =>new Capability("codec",v,CapabilityKind.Serializer,(Func<object,byte[]>)codec.Write,null);
    }

    public sealed class FormaProvider
    {
        public readonly string Id;
        public readonly int MinFormat,Format,Api;
        public readonly AdapterArea Area;
        public readonly IReadOnlyList<Capability> Capabilities;
        internal readonly IFormaCodec Codec;
        public FormaProvider(string id,int api,AdapterArea area,int minFormat,int format,IFormaCodec codec,params Capability[] capabilities)
        {
            if(string.IsNullOrWhiteSpace(id) || id.Trim()!=id || minFormat<1 || format<minFormat ||
                codec==null || !Enum.IsDefined(typeof(AdapterArea),area))
                throw new ArgumentException("Invalid provider descriptor.");
            var all=capabilities.Concat(new[]{Capability.Serializer(format,codec)}).ToArray();
            if(all.Any(c=>c==null) || all.GroupBy(c=>(c.Kind,c.Id,c.Version)).Any(g=>g.Count()>1))
                throw new ArgumentException("Duplicate or missing capability.");
            Id=id; Api=api; Area=area; MinFormat=minFormat; Format=format; Codec=codec;
            Capabilities=Array.AsReadOnly(all);
        }
        public bool Reads(int version)=>version>=MinFormat && version<=Format;
        public Capability Find(CapabilityKind kind,string id,int version)=>
            Capabilities.FirstOrDefault(c=>c.Kind==kind && c.Id==id && c.Version==version);
    }

#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class FormaSdk
    {
        public const int Api=1;
        static readonly Dictionary<string,FormaProvider> providers=new Dictionary<string,FormaProvider>(StringComparer.Ordinal);
        static readonly Dictionary<string,object> registrations=new Dictionary<string,object>();
        internal static object Registration(string id)=>registrations.TryGetValue(id,out var ticket)?ticket:null;
        public static FormaProvider[] Providers=>providers.Values.OrderBy(p=>p.Id,StringComparer.Ordinal).ToArray();
        public static FormaProvider[] Adapters(AdapterArea area)=>Providers.Where(p=>p.Area==area).ToArray();
        public static FormaProvider Find(string id)=>id!=null && providers.TryGetValue(id,out var provider)?provider:null;
        sealed class Lease : IDisposable
        {
            FormaProvider owner;
            internal Lease(FormaProvider p) { owner=p; }
            public void Dispose()
            {
                if(owner!=null && Find(owner.Id)==owner) { providers.Remove(owner.Id); registrations.Remove(owner.Id); }
                owner=null;
            }
        }
        public static IDisposable Register(FormaProvider p)
        {
            if(p==null || p.Api!=Api) throw new NotSupportedException("Requires Forma SDK API "+Api);
            if(providers.ContainsKey(p.Id)) throw new InvalidOperationException("Provider already registered. "+p.Id);
            providers.Add(p.Id,p);
            registrations.Add(p.Id,new object());
            return new Lease(p);
        }
        public static string Status(ProviderPayload data)
        {
            var p=Find(data.providerId);
            if(p==null) return "Provider unavailable. Data preserved.";
            if(!p.Reads(data.format)) return "Unsupported format. Data preserved read-only.";
            return data.format==p.Format ? "Supported format." : "Legacy format. Read-only.";
        }
        static ProviderPayload? Get(FormaRecord r,FormaProvider p)
        {
            if(!r || r.SchemaVersion!=FormaRecord.Schema || p==null || Find(p.Id)!=p)
                throw new InvalidOperationException("Missing provider or incompatible record.");
            var entries=r.Payloads.Where(e=>e.providerId==p.Id).ToArray();
            if(entries.Length>1) throw new InvalidOperationException("Ambiguous provider payload.");
            if(entries.Length==0) return null;
            if(!p.Reads(entries[0].format)) throw new NotSupportedException(Status(entries[0]));
            return entries[0];
        }
        static object Decode(FormaProvider p,ProviderPayload? entry)
        {
            var value=entry.HasValue?p.Codec.Read(entry.Value.format,entry.Value.Bytes()):p.Codec.Create();
            return value??throw new InvalidOperationException("Codec returned no data.");
        }
        static void Validate(FormaProvider p,object data)
        {
            foreach(var c in p.Capabilities.Where(c=>c.Kind==CapabilityKind.Validator))
            {
                string error=((Func<object,string>)c.Handler)(data);
                if(!string.IsNullOrEmpty(error)) throw new InvalidOperationException(c.Id+" • "+error);
            }
        }
        public static bool Inspect(FormaRecord r,string provider,string id,int version,out string description)
        {
            try
            {
                var p=Find(provider);
                var entry=Get(r,p);
                var cap=p.Find(CapabilityKind.Inspector,id,version)??throw new NotSupportedException("Unknown inspector version.");
                description=((Func<object,string>)cap.Handler)(Decode(p,entry));
                return true;
            }
            catch(Exception ex) { description=ex.Message; return false; }
        }
        // Only the current prefab contents can opt into source edits. Never run a
        // bake in a preview scene or edit an object in the surrounding context.
        public static bool CanEditSource(UnityEngine.GameObject go)
        {
            if(!go || !go.scene.isLoaded || EditorUtility.IsPersistent(go)) return false;
            var stage=PrefabStageUtility.GetCurrentPrefabStage();
            if(stage!=null) return go.scene==stage.scene && stage.IsPartOfPrefabContents(go);
            return !EditorSceneManager.IsPreviewScene(go.scene);
        }
        public static bool Prepare(FormaRecord r,string provider,CapabilityKind kind,string id,int version,
            string argument,int expectedRevision,out FormaTransaction transaction,out string message)
        {
            transaction=null;
            try
            {
                var p=Find(provider);
                var entry=Get(r,p);
                if(EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(r) ||
                    !CanEditSource(r.gameObject) || (kind==CapabilityKind.Bake && EditorSceneManager.IsPreviewScene(r.gameObject.scene)) ||
                    expectedRevision!=r.Revision || r.IsProtected(provider) || r.IsProtected("providers") ||
                    (entry.HasValue && entry.Value.format!=p.Format))
                    throw new InvalidOperationException("Read-only or stale provider source.");
                var cap=p.Find(kind,id,version)??throw new NotSupportedException("Unknown capability version.");
                var ticket=Registration(p.Id);
                var original=EditorJsonUtility.ToJson(r);
                object value=Decode(p,entry);
                byte[] output=null;
                string wire;
                if(kind==CapabilityKind.Command)
                {
                    value=((Func<object,string,object>)cap.Handler)(value,argument)??throw new InvalidOperationException("Empty command result.");
                    Validate(p,value);
                    wire=Convert.ToBase64String(p.Codec.Write(value));
                    Validate(p,Decode(p,new ProviderPayload{providerId=p.Id,format=p.Format,base64=wire}));
                    if(entry.HasValue && entry.Value.base64==wire) throw new InvalidOperationException("Already up to date.");
                }
                else if(kind==CapabilityKind.Bake && entry.HasValue)
                {
                    Validate(p,value);
                    output=((Func<object,byte[]>)cap.Handler)(value)??throw new InvalidOperationException("No bake output.");
                    wire=entry.Value.base64;
                }
                else throw new InvalidOperationException("Choose a command or bake an existing payload.");
                if(ticket!=Registration(p.Id) || original!=EditorJsonUtility.ToJson(r)) throw new InvalidOperationException("Source changed during evaluation.");
                var tx=new FormaTransaction(p.Id+" / "+id,r.Seed);
                tx.ProviderEdit(r,p,cap,wire,expectedRevision,output);
                if(!tx.Preview(out _,out message)) return false;
                transaction=tx;
                message=cap.Deprecation;
                return true;
            }
            catch(Exception ex) { message=ex.Message; return false; }
        }
    }

    public sealed partial class FormaTransaction
    {
        internal void ProviderEdit(FormaRecord r,FormaProvider p,Capability cap,string wire,int revision,byte[] output)
        {
            var ticket=FormaSdk.Registration(p.Id);
            Add(r,new Change{action=cap.Kind.ToString(),parameter=p.Id+"/"+cap.Id+"@"+cap.Version,before=revision},
                ()=>ticket!=FormaSdk.Registration(p.Id) || FormaSdk.Find(p.Id)!=p || r.Revision!=revision ? "Provider or source changed." : null,
                ()=>
                {
                    using var so=new SerializedObject(r);
                    var list=so.FindProperty("payloads");
                    int i=0;
                    while(i<list.arraySize && list.GetArrayElementAtIndex(i).FindPropertyRelative("providerId").stringValue!=p.Id) i++;
                    if(i==list.arraySize) list.arraySize++;
                    var item=list.GetArrayElementAtIndex(i);
                    item.FindPropertyRelative("providerId").stringValue=p.Id;
                    item.FindPropertyRelative("format").intValue=p.Format;
                    item.FindPropertyRelative("base64").stringValue=wire;
                    so.FindProperty("revision").intValue=revision+1;
                    return so.ApplyModifiedPropertiesWithoutUndo();
                },output);
            edits[edits.Count-1].providerCommand=cap.Kind==CapabilityKind.Command;
        }
    }
}



