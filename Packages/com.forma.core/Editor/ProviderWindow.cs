using UnityEditor;
using UnityEngine;

namespace Forma.Editor
{
    public sealed class ProviderWindow : EditorWindow
    {
        Vector2 scroll;
        string argument="",report;
        FormaTransaction preview;
        FormaRecord targetRecord;
        [MenuItem("Tools/Forma/SDK and Compatibility")]
        public static void Open()=>GetWindow<ProviderWindow>("Forma SDK");
        void Clear() { preview?.Cancel(); preview=null; report=null; }
        void OnSelectionChange() { Clear(); Repaint(); }
        void OnDisable()=>Clear();
        void OnGUI()
        {
            var selected=Selection.activeGameObject;
            var record=selected?selected.GetComponent<FormaRecord>():null;
            if(targetRecord!=record) { Clear(); targetRecord=record; }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Forma SDK   /   API "+FormaSdk.Api,EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(record ? "Selected source • "+record.name+"   /   revision "+record.Revision :
                "Select a scene object with a Forma Source Record to inspect or preview provider actions.",MessageType.Info);
            if(record)
                foreach(var item in record.Payloads)
                    EditorGUILayout.HelpBox(item.providerId+"   /   format "+item.format+"\n"+FormaSdk.Status(item),MessageType.Info);
            var providers=FormaSdk.Providers;
            if(providers.Length==0) EditorGUILayout.HelpBox("No optional providers registered. The Frame provider example is available in the Forma Core package samples.",MessageType.Info);
            EditorGUI.BeginChangeCheck();
            argument=EditorGUILayout.TextField("Command input",argument);
            if(EditorGUI.EndChangeCheck()) Clear();
            foreach(var p in providers)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField(p.Id,EditorStyles.boldLabel);
                EditorGUILayout.LabelField(p.Area+"   /   readable formats "+p.MinFormat+" – "+p.Format);
                foreach(var cap in p.Capabilities)
                {
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(cap.Kind+" • "+cap.Id+" v"+cap.Version);
                        using(new EditorGUI.DisabledScope(!record))
                        {
                            if(cap.Kind==CapabilityKind.Inspector && GUILayout.Button("Inspect",GUILayout.Width(72)))
                            {
                                Clear();
                                FormaSdk.Inspect(record,p.Id,cap.Id,cap.Version,out report);
                            }
                            if((cap.Kind==CapabilityKind.Command || cap.Kind==CapabilityKind.Bake) &&
                                GUILayout.Button("Preview",GUILayout.Width(72)))
                            {
                                Clear();
                                if(FormaSdk.Prepare(record,p.Id,cap.Kind,cap.Id,cap.Version,argument,record.Revision,out preview,out report))
                                    report=p.Id+" / "+cap.Id+" v"+cap.Version+" on "+record.name+
                                        (cap.Kind==CapabilityKind.Bake?" • new output revision":" • input "+argument);
                            }
                        }
                    }
                    if(!string.IsNullOrWhiteSpace(cap.Deprecation)) EditorGUILayout.HelpBox(cap.Deprecation,MessageType.Warning);
                }
            }
            if(!string.IsNullOrEmpty(report)) EditorGUILayout.HelpBox(report,MessageType.Info);
            if(preview!=null)
            {
                if(GUILayout.Button("Apply preview"))
                {
                    if(preview.Commit(out _,out report)) report="Applied. Save the scene to persist.";
                    preview=null;
                }
                if(GUILayout.Button("Cancel")) Clear();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
