using System;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;
using Forma.Editor;

namespace Forma.Sample
{
    [InitializeOnLoad]
    public static class FrameProvider
    {
        [Serializable] sealed class Settings { public float margin=.1f; public string finish="Brass • 黄銅"; }
        sealed class Codec : IFormaCodec
        {
            public object Create()=>new Settings();
            public object Read(int version,byte[] data)=>JsonUtility.FromJson<Settings>(Encoding.UTF8.GetString(data));
            public byte[] Write(object value)=>Encoding.UTF8.GetBytes(JsonUtility.ToJson((Settings)value));
        }
        static FrameProvider()
        {
            var provider=new FormaProvider("example.frame",1,AdapterArea.General,1,1,new Codec(),
                Capability.Command("margin",1,(v,input)=>
                {
                    ((Settings)v).margin=float.Parse(input,NumberStyles.Float,CultureInfo.InvariantCulture);
                    return v;
                }),
                Capability.Validator("range",1,v=>
                    ((Settings)v).margin>0 && ((Settings)v).margin<=2 ? null : "Enter a margin above zero and at most 2 metres."),
                Capability.Inspector("summary",1,v=>((Settings)v).finish+" / "+((Settings)v).margin.ToString(CultureInfo.InvariantCulture)+" m"),
                Capability.Bake("preset",1,v=>new Codec().Write(v)));
            var lease=FormaSdk.Register(provider);
            AssemblyReloadEvents.beforeAssemblyReload+=lease.Dispose;
        }
    }
}
