using System;
using System.Linq;
using UnityEngine;
using UnityEditor;

namespace Forma.Cut.Editor
{
    public sealed class OpeningPreset : ScriptableObject
    {
        [SerializeField,HideInInspector] int schema=1;
        [SerializeField,HideInInspector] string data;
        public void Capture(Opening source)
        {
            if(schema!=1) throw new ArgumentException("Unknown preset version.");
            data=JsonUtility.ToJson(source);
        }
        public Opening Read()
        {
            if(schema!=1 || string.IsNullOrEmpty(data)) throw new ArgumentException("Missing or incompatible preset.");
            return JsonUtility.FromJson<Opening>(data);
        }
        public void LoadInto(Opening target)
        {
            var copy=Read();
            copy.Resize(target.Size);
            var map=copy.points.ToDictionary(p=>p.id,p=>Guid.NewGuid().ToString("N"));
            string Remap(string id)=>!string.IsNullOrEmpty(id) && map.TryGetValue(id,out var key)?key:null;
            for(int i=0;i<copy.points.Length;i++)
            {
                ref var p=ref copy.points[i];
                p.id=Remap(p.id); p.parentStart=Remap(p.parentStart);
                p.parentEnd=Remap(p.parentEnd); p.offsetParent=Remap(p.offsetParent);
            }
            target.points=copy.points;
            target.chordError=copy.chordError;
            target.segmentLimit=copy.segmentLimit;
        }
        internal static void Draw(Rect rect,Opening o)
        {
            if(Event.current.type!=EventType.Repaint) return;
            var outline=o.Outline();
            var center=o.Size*.5f+o.origin;
            float scale=Mathf.Min((rect.width-8)/o.Size.x,(rect.height-8)/o.Size.y);
            Vector3 Screen(Vector2 v)=>rect.center+Vector2.Scale(v-center,new Vector2(scale,-scale));
            using(new Handles.DrawingScope(new Color(.38f,.94f,.84f)))
                Handles.DrawAAPolyLine(2.3f,outline.Concat(outline.Take(1)).Select(Screen).ToArray());
        }
    }
    [CustomEditor(typeof(OpeningPreset))]
    sealed class PresetInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            try
            {
                var o=((OpeningPreset)target).Read();
                EditorGUILayout.LabelField(o.points.Length+" controls   /   "+o.Outline().Length+" segments");
                OpeningPreset.Draw(GUILayoutUtility.GetRect(1,148,GUILayout.ExpandWidth(true)),o);
            }
            catch(ArgumentException ex) { EditorGUILayout.HelpBox(ex.Message,MessageType.Warning); }
        }
    }
}
