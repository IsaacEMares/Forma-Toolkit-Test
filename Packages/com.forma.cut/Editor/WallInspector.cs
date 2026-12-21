using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Forma.Cut.Editor
{
    [CustomEditor(typeof(WallAuthoring))]
    sealed partial class WallInspector : UnityEditor.Editor
    {
        string message;
        public override void OnInspectorGUI()
        {
            var wall=(WallAuthoring)target;
            if(!wall.Read(out var doc,out var error)) { EditorGUILayout.HelpBox(error,MessageType.Error); return; }
            EditorGUILayout.LabelField("FORMA   /   Wall in metres",EditorStyles.boldLabel);
            if(DrawPanel(wall)) return;
            using(new EditorGUI.DisabledScope(!WallCommands.Editable(wall)))
            {
                EditorGUI.BeginChangeCheck();
                doc.width=EditorGUILayout.DelayedFloatField("Width",doc.width);
                doc.height=EditorGUILayout.DelayedFloatField("Height",doc.height);
                doc.thickness=EditorGUILayout.DelayedFloatField("Thickness",doc.thickness);
                if(EditorGUI.EndChangeCheck()) WallCommands.Apply(wall,doc,wall.Record.Revision,out message);
                serializedObject.Update();
                foreach(var slot in new[]{"front","back","reveal","edge","trim"})
                    EditorGUILayout.PropertyField(serializedObject.FindProperty(slot));
                if(serializedObject.ApplyModifiedProperties()) wall.Refresh();
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Openings   /   "+doc.openings.Count,EditorStyles.boldLabel);
                using(new EditorGUILayout.HorizontalScope())
                {
                    if(GUILayout.Button("Add door")) WallCommands.Add(wall,OpeningKind.Door,out _,out message);
                    if(GUILayout.Button("Add window")) WallCommands.Add(wall,OpeningKind.Window,out _,out message);
                }
                var proxies=wall.Proxies;
                foreach(var o in doc.openings)
                {
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        bool on=EditorGUILayout.ToggleLeft(o.kind+"   "+o.Size.x+" × "+o.Size.y+" m",o.enabled);
                        if(on!=o.enabled)
                        {
                            o.enabled=on;
                            WallCommands.Apply(wall,doc,wall.Record.Revision,out message);
                        }
                        var proxy=proxies.FirstOrDefault(p=>p.Id==o.id);
                        using(new EditorGUI.DisabledScope(!proxy))
                            if(GUILayout.Button("Edit",GUILayout.Width(64))) Selection.activeGameObject=proxy.gameObject;
                    }
                }
                if(GUILayout.Button("Repair children")) { WallCommands.Repair(wall); message=wall.Issue; }
            }
            if(!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message,MessageType.Warning);
            EditorGUILayout.HelpBox("Select an opening to move or resize it. Uncheck it here to fill the wall and keep its points.",MessageType.Info);
        }
    }

}
