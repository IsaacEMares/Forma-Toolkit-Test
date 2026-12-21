using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Forma.Editor
{
    [CustomEditor(typeof(FormaRecipe))]
    internal sealed class RecipeInspector : UnityEditor.Editor
    {
        GeometryProfile seed;
        ModifierStack template;
        FormaRecipe.Preview preview;
        string status;
        bool showIds,showExcluded;
        void OnEnable()=>SceneView.duringSceneGui+=Draw;
        void OnDisable() { SceneView.duringSceneGui-=Draw; SceneView.RepaintAll(); }
        void Draw(SceneView view)
        {
            if(preview==null) return;
            using(new Handles.DrawingScope(new Color(.15f,.85f,1,.18f)))
                foreach(var face in preview.Faces)
                    if(face.Profile) Handles.DrawAAConvexPolygon(face.Points);
        }
        public override void OnInspectorGUI()
        {
            var recipe=(FormaRecipe)target;
            if(!recipe.Supported) { EditorGUILayout.HelpBox("Unsupported recipe version.",MessageType.Error); return; }
            serializedObject.Update();
            EditorGUILayout.LabelField("Selection   /   schema 1",EditorStyles.boldLabel);
            foreach(string field in new[]{"scene","role","room","useFloor","floor","exteriorOnly","material","faces","filterAngle","direction","maxAngle"})
                EditorGUILayout.PropertyField(serializedObject.FindProperty(field));
            seed=(GeometryProfile)EditorGUILayout.ObjectField("Seed profile",seed,typeof(GeometryProfile),true);
            var id=serializedObject.FindProperty("seedFace");
            if(seed && RecordIdentity.TryPersistentKey(seed.GetComponent<FormaRecord>(),out var key))
            {
                var ids=ProfileFace.Build(seed,key).Select(f=>f.Id).ToList();
                var names=new[]{"Choose face","Front","Back"}.Concat(seed.Corners.Select((c,i)=>"Side "+(i+1))).ToArray();
                int index=EditorGUILayout.Popup("Seed face",ids.IndexOf(id.stringValue)+1,names);
                if(index>0) id.stringValue=ids[index-1];
                else if(ids.Contains(id.stringValue)) id.stringValue="";
            }
            if(!string.IsNullOrEmpty(id.stringValue)) EditorGUILayout.SelectableLabel(id.stringValue,EditorStyles.wordWrappedMiniLabel,GUILayout.Height(40));
            EditorGUILayout.LabelField("Commands   /   one pass per profile",EditorStyles.boldLabel);
            var commands=serializedObject.FindProperty("commands");
            for(int i=0;i<commands.arraySize;i++)
            {
                var n=recipe.commands[i];
                var amount=commands.GetArrayElementAtIndex(i).FindPropertyRelative("amount");
                string label=(i+1)+"  "+n.kind+(n.enabled?"":" (off)");
                if(n.kind==ModifierKind.TrimFrame) amount.vector2Value=new Vector2(EditorGUILayout.DelayedFloatField(label+" margin",amount.vector2Value.x),0);
                else if(n.Output==ResultKind.Profile) EditorGUILayout.PropertyField(amount,new GUIContent(label));
                else EditorGUILayout.LabelField(label);
            }
            if(serializedObject.ApplyModifiedProperties()) { preview=null; status=null; SceneView.RepaintAll(); }
            using(new EditorGUI.DisabledScope(recipe.HasRun))
            {
                template=(ModifierStack)EditorGUILayout.ObjectField("Record from",template,typeof(ModifierStack),true);
                using(new EditorGUI.DisabledScope(!template))
                    if(GUILayout.Button("Replace commands from stack"))
                    {
                        if(recipe.Record(template,out status)) status="Recorded. The example profile is excluded.";
                        preview=null;
                    }
            }
            EditorGUILayout.HelpBox("Blank filters match all. Drag a profile or stack from the Hierarchy. A dry run highlights face matches, including locked profiles. Apply writes modifiers to eligible profiles only.",MessageType.Info);
            if(GUILayout.Button("Dry run"))
            {
                preview=recipe.DryRun();
                status=null;
                SceneView.RepaintAll();
            }
            if(preview!=null)
            {
                EditorGUILayout.LabelField(preview.Count+" updates   •   "+preview.Faces.Count+" faces   •   +"+preview.Added.Count+"   −"+preview.Removed.Count);
                if(preview.Faces.Count>0 && GUILayout.Button("Select matched objects (includes locks)"))
                {
                    Selection.objects=preview.Faces.Where(f=>f.Profile).Select(f=>(Object)f.Profile.gameObject).Distinct().ToArray();
                    GUIUtility.ExitGUI();
                }
                foreach(var line in preview.Conflicts) EditorGUILayout.HelpBox(line,MessageType.Error);
                foreach(var line in preview.Matches) EditorGUILayout.LabelField(line);
                showExcluded=EditorGUILayout.Foldout(showExcluded,"Excluded ("+preview.Excluded.Count+")");
                if(showExcluded) foreach(var line in preview.Excluded) EditorGUILayout.LabelField(line);
                showIds=EditorGUILayout.Foldout(showIds,"Changed face IDs");
                if(showIds) foreach(var line in preview.Added.Select(x=>"+ "+x).Concat(preview.Removed.Select(x=>"- "+x)))
                    EditorGUILayout.LabelField(line,EditorStyles.wordWrappedMiniLabel);
                using(new EditorGUI.DisabledScope(preview.Conflicts.Count>0))
                    if(GUILayout.Button("Apply preview and save selection"))
                    {
                        recipe.Apply(preview,out status);
                        preview=null;
                        SceneView.RepaintAll();
                    }
            }
            if(status!=null) EditorGUILayout.HelpBox(status,MessageType.Info);
        }
    }
}

