using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Forma.Editor
{
    public static class RecordIdentity
    {
        // Never persist the Unity instance ID, scene handle or hierarchy path.
        public static bool TryPersistentKey(FormaRecord record, out string key)
        {
            key = null;
            if (!record) return false;
            var scene = record.gameObject.scene;
            if (scene.IsValid() && (string.IsNullOrEmpty(scene.path) ||
                UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(scene))) return false;
            var id=GlobalObjectId.GetGlobalObjectIdSlow(record);
            if (id.identifierType==0 || id.targetObjectId==0 || id.assetGUID.Equals(default(GUID))) return false;
            key=id.ToString();
            return true;
        }

        public static string DocumentId(FormaRecord record)
        {
            var path=record.gameObject.scene.IsValid() ? record.gameObject.scene.path : AssetDatabase.GetAssetPath(record);
            return string.IsNullOrEmpty(path) ? "" : AssetDatabase.AssetPathToGUID(path);
        }

        // Each loaded scene owns a separate index, even when it is the same scene asset.
        public static Dictionary<string,FormaRecord> Index(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) throw new ArgumentException("Scene must be loaded.");
            var map = new Dictionary<string,FormaRecord>(StringComparer.Ordinal);
            foreach (var root in scene.GetRootGameObjects())
                foreach(var record in root.GetComponentsInChildren<FormaRecord>(true))
                {
                    if (!TryPersistentKey(record,out string key))
                        throw new InvalidOperationException("Save the scene before indexing " + record.name);
                    if (map.ContainsKey(key))
                        throw new InvalidOperationException("Ambiguous Forma occurrence " + key);
                    map.Add(key,record);
                }
            return map;
        }

        public static bool SetParameter(FormaRecord target,string key,float value,int revision)
        {
            if (!target || EditorUtility.IsPersistent(target)) return false;
            if (!target.CanSet(key,value,revision)) return false;
            if (target.TryRead(key,out var current) && current.Equals(value)) return true;
            var tx=new FormaTransaction("Edit Forma parameter",target.Seed);
            tx.Parameter(target,key,value,revision);
            return tx.Commit(out _,out _);
        }
    }

    [CustomEditor(typeof(FormaRecord))]
    internal sealed class RecordInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var record=(FormaRecord)target;
            serializedObject.Update();
            EditorGUILayout.LabelField("FORMA    /    " + record.Role, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Schema " + record.SchemaVersion + "     Revision " + record.Revision);
            var parent=record.Parent;
            EditorGUILayout.LabelField("Parent record",parent ? parent.name : "None");
            if(RecordIdentity.TryPersistentKey(record,out var key))
            {
                EditorGUILayout.LabelField("Document",RecordIdentity.DocumentId(record));
                if(GUILayout.Button("Copy occurrence ID")) EditorGUIUtility.systemCopyBuffer=key;
            }
            else EditorGUILayout.HelpBox("Save the scene for a persistent occurrence ID.",MessageType.Info);
            EditorGUILayout.LabelField("Local ID",record.LocalId);
            if(record.SchemaVersion!=FormaRecord.Schema)
            {
                EditorGUILayout.HelpBox("Unsupported schema. Open in a compatible version of Forma.",MessageType.Warning);
                return;
            }
            EditorGUILayout.Space();
            EditorGUI.BeginChangeCheck();
            foreach(var field in new[]{"definition","roleOverride","floor","room","exterior","recipeLocked","selectionMaterial","seed","parameters","protectedFields","operations","links"})
                EditorGUILayout.PropertyField(serializedObject.FindProperty(field),true);
            if(EditorGUI.EndChangeCheck() && serializedObject.hasModifiedProperties)
            {
                serializedObject.FindProperty("revision").intValue++;
                serializedObject.ApplyModifiedProperties();
            }
            foreach(var entry in record.Payloads)
                EditorGUILayout.HelpBox(entry.providerId+"   /   format "+entry.format+"\n"+FormaSdk.Status(entry),MessageType.Info);
            foreach(var item in record.Parameters)
                if(!record.TryRead(item.name,out _))
                {
                    EditorGUILayout.HelpBox("Each parameter needs a unique, non-empty name.",MessageType.Warning);
                    break;
                }
            EditorGUILayout.HelpBox("Protected fields block parameter commands. You can still edit them here as the author.",MessageType.Info);
        }
    }

    internal static class RecordMenu
    {
        [MenuItem("Tools/Forma/Attach Source Record")]
        internal static void Attach()
        {
            var go=Selection.activeGameObject;
            if(!go || EditorUtility.IsPersistent(go) || !go.scene.IsValid() || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Forma","Select one editable scene GameObject outside Play Mode.","OK");
                return;
            }
            if (!go.TryGetComponent<FormaRecord>(out var record))
                record=Undo.AddComponent<FormaRecord>(go);
            EditorGUIUtility.PingObject(go);
            if(record) UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
    }
}



