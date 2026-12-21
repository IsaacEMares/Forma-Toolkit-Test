using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Forma.Editor
{
    // Standalone hierarchy operations. Unity owns the hierarchy snapshots.
    public static class FormaHierarchy
    {
        static bool Editable(GameObject go) =>
            go && (!go.TryGetComponent<FormaRecord>(out var source) || source.SchemaVersion==FormaRecord.Schema) && go.scene.IsValid() && go.scene.isLoaded &&
            !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorSceneManager.IsPreviewScene(go.scene) &&
            !EditorUtility.IsPersistent(go) && !PrefabUtility.IsPartOfPrefabInstance(go) &&
            (go.hideFlags & (HideFlags.NotEditable | HideFlags.DontSaveInEditor))==0;

        static bool Execute(GameObject go,string label,Action action)
        {
            var scene=go.scene;
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            try
            {
                Undo.SetCurrentGroupName(label);
                action();
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(group);
                return true;
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
            finally { Undo.IncrementCurrentGroup(); }
        }

        public static bool Reparent(FormaRecord target,Transform parent)
        {
            if(!target || !Editable(target.gameObject) || target.transform.parent==parent) return false;
            if(!ReferenceEquals(parent,null) && (!parent || !Editable(parent.gameObject) ||
                parent.gameObject.scene!=target.gameObject.scene || parent.IsChildOf(target.transform))) return false;
            const string label="Reparent Forma object";
            return Execute(target.gameObject,label,()=>Undo.SetTransformParent(target.transform,parent,label));
        }

        public static bool RemoveLeaf(FormaRecord target)
        {
            if(!target || !Editable(target.gameObject) || target.transform.childCount!=0) return false;
            return Execute(target.gameObject,"Remove Forma object",()=>Undo.DestroyObjectImmediate(target.gameObject));
        }
    }
}

