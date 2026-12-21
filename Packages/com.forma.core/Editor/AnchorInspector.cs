using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Forma.Editor
{
    [CustomEditor(typeof(AnchorBinding))]
    internal sealed class AnchorInspector : UnityEditor.Editor
    {
        AnchorSpec draft;
        int revision;
        string message;
        void ResetDraft()
        {
            var a=(AnchorBinding)target;
            draft=a.Spec;
            revision=a.Revision;
            message=null;
            SceneView.RepaintAll();
        }
        void OnEnable() { ResetDraft(); Undo.undoRedoPerformed+=ResetDraft; }
        void OnDisable()=>Undo.undoRedoPerformed-=ResetDraft;

        [MenuItem("Tools/Forma/Attach Anchor")]
        internal static void Attach()
        {
            var go=Selection.activeGameObject;
            if(!go || (go.TryGetComponent<FormaRecord>(out var owner) && owner.SchemaVersion!=FormaRecord.Schema) || EditorApplication.isPlayingOrWillChangePlaymode || !go.scene.isLoaded ||
                EditorUtility.IsPersistent(go) || EditorSceneManager.IsPreviewScene(go.scene))
            {
                EditorUtility.DisplayDialog("Forma","Select the lamp, window or other attachment in an editable scene.","OK");
                return;
            }
            if(!go.GetComponent<AnchorBinding>()) Undo.AddComponent<AnchorBinding>(go);
            EditorGUIUtility.PingObject(go);
        }

        [MenuItem("Tools/Forma/Review Anchors")]
        internal static void Review()
        {
            var sceneCount=UnityEngine.SceneManagement.SceneManager.sceneCount;
            var list=Enumerable.Range(0,sceneCount).Select(UnityEngine.SceneManagement.SceneManager.GetSceneAt)
                .Where(s=>s.isLoaded).SelectMany(s=>s.GetRootGameObjects())
                .SelectMany(g=>g.GetComponentsInChildren<AnchorBinding>(true))
                .Where(a=>!AnchorSolver.Preview(a,a.Spec,out var pos,out _) ||
                    (!a.Spec.manual && !a.Locked && a.transform.position!=pos)).ToArray();
            if(list.Length>0) Selection.activeGameObject=list[0].gameObject;
            EditorUtility.DisplayDialog("Forma",list.Length==0 ? "No unresolved anchors." :
                "Review the first attachment in the Inspector.\n"+string.Join("\n",list.Take(12).Select(a=>a.name+"  "+a.Id)),"OK");
        }

        public override void OnInspectorGUI()
        {
            if(((Component)target).GetComponent<FormaRecord>().SchemaVersion!=FormaRecord.Schema)
            { EditorGUILayout.HelpBox("Unsupported source schema. Read-only.",MessageType.Warning); return; }
            var a=(AnchorBinding)target;
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(a) ||
                EditorSceneManager.IsPreviewScene(a.gameObject.scene)) return;
            if(revision!=a.Revision) ResetDraft();
            if(a.Moved) EditorGUILayout.HelpBox("Manual move detected. Keep current position to preserve it, or apply to realign.",MessageType.Warning);
            bool locked=EditorGUILayout.Toggle("Protect position",a.Locked);
            if(locked!=a.Locked)
            {
                using var record=new SerializedObject(a.GetComponent<FormaRecord>());
                var fields=record.FindProperty("protectedFields");
                if(locked)
                {
                    fields.arraySize++;
                    fields.GetArrayElementAtIndex(fields.arraySize-1).stringValue="position";
                }
                else for(int i=fields.arraySize-1;i>=0;i--)
                    if(fields.GetArrayElementAtIndex(i).stringValue=="position") fields.DeleteArrayElementAtIndex(i);
                record.FindProperty("revision").intValue++;
                record.ApplyModifiedProperties();
                SceneView.RepaintAll();
            }
            EditorGUI.BeginChangeCheck();
            var h=(GeometryProfile)EditorGUILayout.ObjectField("Host",draft.host,typeof(GeometryProfile),true);
            if(h!=draft.host) { draft.host=h; draft.edge=null; draft.socket=-1; }
            draft.site=(AnchorSite)EditorGUILayout.EnumPopup("Bind to",draft.site);
            if(draft.site==AnchorSite.Face) draft.fraction=EditorGUILayout.Vector2Field("Face fractions (0 to 1)",draft.fraction);
            if(draft.site==AnchorSite.Edge && h)
            {
                var ids=h.Corners.Select(c=>c.nextEdgeId).ToList();
                int index=EditorGUILayout.Popup("Edge",ids.IndexOf(draft.edge)+1,new[]{"Choose edge"}.Concat(ids.Select((id,i)=>
                    "Point "+(i+1)+" to "+((i+1)%ids.Count+1))).ToArray());
                if(index>0) draft.edge=ids[index-1];
                else if(ids.Contains(draft.edge)) draft.edge=null;
                draft.fraction.x=EditorGUILayout.Slider("Along edge",draft.fraction.x,0,1);
            }
            if(draft.site==AnchorSite.Socket && h)
            {
                var labels=new[]{"Choose socket"}.Concat(h.Anchors.Select((p,i)=>i+"  "+p)).ToArray();
                int index=EditorGUILayout.Popup("Socket",draft.socket>=0 && draft.socket<h.Anchors.Count?draft.socket+1:0,labels);
                if(index>0 || draft.socket<h.Anchors.Count) draft.socket=index-1;
            }
            draft.offset=EditorGUILayout.Vector3Field("Local offset (m)",draft.offset);
            draft.rules=(AnchorRules)EditorGUILayout.ObjectField("Project rules",draft.rules,typeof(AnchorRules),false);
            draft.lockX=EditorGUILayout.Toggle("Lock local X",draft.lockX);
            if(draft.lockX) draft.locked.x=EditorGUILayout.FloatField("X",draft.locked.x);
            draft.lockY=EditorGUILayout.Toggle("Lock local Y",draft.lockY);
            if(draft.lockY) draft.locked.y=EditorGUILayout.FloatField("Y",draft.locked.y);
            draft.ignore=(Waiver)EditorGUILayout.EnumPopup("Relax preference",draft.ignore);
            draft.manual=EditorGUILayout.Toggle("Keep current position",draft.manual);
            if(EditorGUI.EndChangeCheck()) { message=null; SceneView.RepaintAll(); }
            bool ok=AnchorSolver.Preview(a,draft,out var world,out var issue);
            EditorGUILayout.HelpBox(ok ? "Preview in world space "+(draft.manual||a.Locked?a.transform.position:world) :
                issue,ok?MessageType.Info:MessageType.Warning);
            if(message!=null) EditorGUILayout.HelpBox(message,MessageType.Warning);
            using(new EditorGUI.DisabledScope(!ok))
                if(GUILayout.Button(a.Moved && !draft.manual && !a.Locked ? "Apply and realign" : "Apply binding"))
                {
                    var tx=new FormaTransaction("Bind Forma attachment");
                    tx.Bind(a,draft,revision);
                    if(tx.Commit(out _,out message)) ResetDraft();
                }
            if(GUILayout.Button("Discard preview")) ResetDraft();
        }
        void OnSceneGUI()
        {
            var a=(AnchorBinding)target;
            if(!SceneView.currentDrawingSceneView || a.Locked || draft.manual || !AnchorSolver.Preview(a,draft,out var p,out _)) return;
            using(new Handles.DrawingScope(Color.yellow))
            {
                Handles.DrawDottedLine(a.transform.position,p,4);
                Handles.DrawWireDisc(p,SceneView.currentDrawingSceneView.camera.transform.forward,HandleUtility.GetHandleSize(p)*.08f);
            }
        }
    }
}


