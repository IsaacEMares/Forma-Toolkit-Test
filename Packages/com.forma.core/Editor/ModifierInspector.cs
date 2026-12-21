using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Forma.Editor
{
    [CustomEditor(typeof(ModifierStack))]
    internal sealed class ModifierInspector : UnityEditor.Editor
    {
        string message;
        ModifierKind kind;
        string input=Modifier.Source;
        void OnEnable()=>ModifierPreview.Updated+=Repaint;
        void OnDisable()=>ModifierPreview.Updated-=Repaint;

        [MenuItem("Tools/Forma/Attach Modifier Stack")]
        internal static void Attach()
        {
            var go=Selection.activeGameObject;
            if(!go || (go.TryGetComponent<FormaRecord>(out var owner) && owner.SchemaVersion!=FormaRecord.Schema) || !go.GetComponent<GeometryProfile>() || !go.scene.IsValid() ||
                EditorUtility.IsPersistent(go) || EditorSceneManager.IsPreviewScene(go.scene) ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Forma","Select a Geometry Profile in a regular scene in Edit Mode.","OK");
                return;
            }
            if(!go.TryGetComponent<ModifierStack>(out var stack)) stack=Undo.AddComponent<ModifierStack>(go);
            if(stack) ModifierPreview.Get(stack);
            EditorGUIUtility.PingObject(go);
        }
        static string Label(Modifier n)=>n.kind+"   "+n.id.Substring(Math.Max(0,n.id.Length-6));
        static string Pick(string current,IEnumerable<Modifier> options)
        {
            var profiles=options.Where(n=>n.Output==ResultKind.Profile).ToArray();
            var ids=new[]{Modifier.Source}.Concat(profiles.Select(n=>n.id)).ToArray();
            int selected=Math.Max(0,Array.IndexOf(ids,current));
            return ids[EditorGUILayout.Popup("Input",selected,new[]{"Source profile"}.Concat(profiles.Select(Label)).ToArray())];
        }
        void Apply(ModifierStack stack,List<Modifier> changes)
        {
            var tx=new FormaTransaction("Edit Forma modifiers");
            tx.Modifiers(stack,changes,stack.Revision);
            tx.Commit(out _,out message);
            GUIUtility.ExitGUI();
        }
        public override void OnInspectorGUI()
        {
            if(((Component)target).GetComponent<FormaRecord>().SchemaVersion!=FormaRecord.Schema)
            { EditorGUILayout.HelpBox("Unsupported source schema. Read-only.",MessageType.Warning); return; }
            var s=(ModifierStack)target;
            if(!s.isActiveAndEnabled || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorUtility.IsPersistent(s) || EditorSceneManager.IsPreviewScene(s.gameObject.scene))
            {
                EditorGUILayout.HelpBox("Enable this stack on an active scene profile in Edit Mode.",MessageType.Info);
                return;
            }
            var list=s.Nodes.ToList();
            if(!ModifierStack.Validate(list,out var error)) { EditorGUILayout.HelpBox(error,MessageType.Error); return; }
            var state=ModifierPreview.Get(s);
            EditorGUILayout.LabelField("Revision "+s.Revision,state.Ready ?
                state.Engine.Last.Changed.Count+" of "+list.Count+" recalculated" : state.Error??"Evaluating...");
            if(message!=null) EditorGUILayout.HelpBox(message,MessageType.Warning);
            if(state.Error!=null) EditorGUILayout.HelpBox(state.Error,MessageType.Error);
            for(int i=0;i<list.Count;i++)
            {
                var n=list[i];
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUI.BeginChangeCheck();
                    n.enabled=EditorGUILayout.ToggleLeft(new GUIContent(Label(n),n.id),n.enabled,EditorStyles.boldLabel);
                    n.input=Pick(n.input,list.Take(i));
                    if(n.Output==ResultKind.Profile)
                    {
                        string label=n.kind==ModifierKind.Scale ? "Scale " : "Offset (m) ";
                        n.amount.x=EditorGUILayout.DelayedFloatField(label+"X",n.amount.x);
                        n.amount.y=EditorGUILayout.DelayedFloatField(label+"Y",n.amount.y);
                    }
                    if(n.kind==ModifierKind.TrimFrame) n.amount.x=EditorGUILayout.DelayedFloatField("Margin (m)",n.amount.x);
                    if(EditorGUI.EndChangeCheck()) { list[i]=n; Apply(s,list); }
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        using(new EditorGUI.DisabledScope(i==0))
                            if(GUILayout.Button("Up")) { list.RemoveAt(i); list.Insert(i-1,n); Apply(s,list); }
                        using(new EditorGUI.DisabledScope(i==list.Count-1))
                            if(GUILayout.Button("Down")) { list.RemoveAt(i); list.Insert(i+1,n); Apply(s,list); }
                        if(GUILayout.Button("Duplicate")) { list.Insert(i+1,n.Duplicate()); Apply(s,list); }
                        if(GUILayout.Button("Remove")) { list.RemoveAt(i); Apply(s,list); }
                    }
                }
            }
            EditorGUILayout.Space();
            kind=(ModifierKind)EditorGUILayout.EnumPopup("New modifier",kind);
            input=Pick(input,list);
            if(GUILayout.Button("Add modifier"))
            {
                var n=Modifier.Create(kind,input);
                if(n.Output==ResultKind.Profile) input=n.id;
                list.Add(n);
                Apply(s,list);
            }
            EditorGUILayout.HelpBox("Share an input to branch. Blue outlines show profiles, gold frames show trim and green boxes show collider bounds. Previews only.",MessageType.Info);
        }

        void OnSceneGUI()
        {
            var s=(ModifierStack)target;
            if(!s.isActiveAndEnabled || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorSceneManager.IsPreviewScene(s.gameObject.scene)) return;
            var state=ModifierPreview.Get(s);
            if(!state.Ready) return;
            foreach(var value in state.Engine.Last.Values.Values)
            {
                var node=value.Node;
                if(!node.enabled) continue;
                var pts=value.Points;
                Color color=node.Output==ResultKind.Profile ? Color.cyan :
                    node.Output==ResultKind.Frame ? new Color(1,.7f,.15f) : Color.green;
                using(new Handles.DrawingScope(color,s.transform.localToWorldMatrix))
                {
                    if(node.Output==ResultKind.Profile)
                        for(int i=0;i<pts.Length;i++) Handles.DrawLine(pts[i],pts[(i+1)%pts.Length]);
                    else for(int i=0;i<pts.Length;i+=2)
                    {
                        float d=node.Output==ResultKind.Box ? value.Depth : 0;
                        Handles.DrawWireCube((Vector3)((pts[i]+pts[i+1])*.5f)+Vector3.forward*(d*.5f),
                            (Vector3)(pts[i+1]-pts[i])+Vector3.forward*d);
                    }
                }
            }
        }
    }
}



