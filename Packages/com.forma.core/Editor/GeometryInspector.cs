using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Forma.Editor
{
    [CustomEditor(typeof(GeometryProfile))]
    internal sealed class GeometryInspector : UnityEditor.Editor
    {
        string message;
        Vector3 socket;

        [MenuItem("Tools/Forma/Create Geometry Profile")]
        internal static void Create()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage()!=null)
            {
                EditorUtility.DisplayDialog("Forma","Return to a regular scene in Edit Mode to create a profile.","OK");
                return;
            }
            var go=new GameObject("Forma Profile");
            go.AddComponent<GeometryProfile>();
            Undo.RegisterCreatedObjectUndo(go,"Create Forma profile");
            Selection.activeGameObject=go;
        }

        ProfileDrag drag;
        int control;
        void OnDisable() { CancelPreview(); }
        void CancelPreview()
        {
            drag?.Cancel();
            drag=null;
            control=0;
            SceneView.RepaintAll();
        }

        void Move(GeometryProfile p,string id, Vector2 next)
        {
            var tx=new FormaTransaction("Move profile point");
            tx.Move(p,id,next,p.Revision);
            tx.Commit(out _,out message);
            SceneView.RepaintAll();
        }
        public override void OnInspectorGUI()
        {
            if(((Component)target).GetComponent<FormaRecord>().SchemaVersion!=FormaRecord.Schema)
            { EditorGUILayout.HelpBox("Unsupported source schema. Read-only.",MessageType.Warning); return; }
            var p=(GeometryProfile)target;
            bool valid=WallFrame.Inspect(p.transform,out var f,out string status);
            EditorGUILayout.LabelField("FORMA   /   Profile "+p.Revision,EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(status,valid?MessageType.Info:MessageType.Warning);
            EditorGUILayout.LabelField("Local XY in metres", "Depth "+p.Depth.ToString("0.###")+" m");
            bool sceneObject=!EditorUtility.IsPersistent(p) && !EditorSceneManager.IsPreviewScene(p.gameObject.scene)
                && !EditorApplication.isPlayingOrWillChangePlaymode;
            using(new EditorGUI.DisabledScope(!valid || !sceneObject))
            {
                int i=0;
                foreach(var c in p.Corners)
                {
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField(new GUIContent("Point "+(++i),c.pointId),GUILayout.Width(60));
                    bool protect=GUILayout.Toggle(c.protect,new GUIContent("Lock",c.pointId),GUILayout.Width(49));
                    if(protect!=c.protect)
                    {
                        serializedObject.Update();
                        serializedObject.FindProperty("corners").GetArrayElementAtIndex(i-1).FindPropertyRelative("protect").boolValue=protect;
                        serializedObject.FindProperty("revision").intValue++;
                        serializedObject.ApplyModifiedProperties();
                    }
                    EditorGUI.BeginChangeCheck();
                    GUILayout.Label("X",GUILayout.Width(12));
                    float x=EditorGUILayout.DelayedFloatField(c.xy.x);
                    GUILayout.Label("Y",GUILayout.Width(12));
                    float y=EditorGUILayout.DelayedFloatField(c.xy.y);
                    EditorGUILayout.EndHorizontal();
                    var xy=new Vector2(x,y);
                    if(EditorGUI.EndChangeCheck()) Move(p,c.pointId,xy);
                }
            }
            using(new EditorGUI.DisabledScope(!valid || !sceneObject))
            {
                socket=EditorGUILayout.Vector3Field("New local socket (m)",socket);
                if(GUILayout.Button("Add socket ("+p.Anchors.Count+")"))
                {
                    Undo.RecordObject(p,"Add Forma socket");
                    if(p.TrySetAnchor(p.Anchors.Count,socket))
                    {
                        if(PrefabUtility.IsPartOfPrefabInstance(p)) PrefabUtility.RecordPrefabInstancePropertyModifications(p);
                        message=null;
                    }
                    else message="Invalid socket coordinates.";
                }
            }
            if(!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message,MessageType.Warning);
            EditorGUILayout.HelpBox("The outline previews local XY and positive Z depth. A normalized copy includes geometry and anchor positions only.",MessageType.None);
            using(new EditorGUI.DisabledScope(!f.CanNormalize || !sceneObject))
                if(GUILayout.Button("Create normalized profile copy"))
                {
                    if(p.TryNormalizedCopy(out var copy,out var report))
                    {
                        Undo.RegisterCreatedObjectUndo(copy.gameObject,"Normalize Forma profile");
                        Selection.activeGameObject=copy.gameObject;
                    }
                    else message=report;
                }
        }

        void OnSceneGUI()
        {
            var p=(GeometryProfile)target;
            var ev=Event.current;
            var raw=ev.rawType;
            bool ok=WallFrame.Inspect(p.transform,out var f,out _);
            if(!f.CanNormalize || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorSceneManager.IsPreviewScene(p.gameObject.scene))
            { if(drag!=null) CancelPreview(); return; }

            if(drag!=null && (raw==EventType.Ignore || Tools.current!=Tool.Move ||
                (raw==EventType.KeyDown && ev.keyCode==KeyCode.Escape)))
            {
                if(GUIUtility.hotControl==control) GUIUtility.hotControl=0;
                CancelPreview();
                message=null;
                if(raw==EventType.KeyDown) ev.Use();
                return;
            }
            var pts=p.Corners;
            Vector3 Position(ProfileCorner c) => f.LocalToWorld.MultiplyPoint3x4(
                drag!=null && drag.Point==c.pointId ? drag.Position : c.xy);
            using(new Handles.DrawingScope(message!=null ? Color.red : ok ? new Color(.33f,1,.8f):Color.yellow))
            for(int i=0;i<pts.Count;i++)
            {
                var a=Position(pts[i]);
                var b=Position(pts[(i+1)%pts.Count]);
                var offset=f.LocalToWorld.MultiplyVector(Vector3.forward*p.Depth);
                Handles.DrawLine(a,b);
                Handles.DrawDottedLine(a+offset,b+offset,4);
                Handles.DrawLine(a,a+offset);
                if(pts[i].protect || !ok || Tools.current!=Tool.Move || (ev.alt && drag==null)) continue;
                float size=HandleUtility.GetHandleSize(a)*.075f;
                int before=GUIUtility.hotControl;
                EditorGUI.BeginChangeCheck();
                var point=Handles.Slider2D(a,f.Normal,f.Rotation*Vector3.right,f.Rotation*Vector3.up,
                    size,Handles.DotHandleCap,Vector2.zero);
                bool changed=EditorGUI.EndChangeCheck();
                if(raw==EventType.MouseDown && before==0 && GUIUtility.hotControl!=0)
                {
                    control=GUIUtility.hotControl;
                    drag=new ProfileDrag(p,pts[i]);
                    message=null;
                }
                if(changed && drag!=null && drag.Point==pts[i].pointId)
                {
                    drag.Update(f.WorldToLocal.MultiplyPoint3x4(point),out message);
                    Repaint();
                }
            }
            if(drag!=null && raw==EventType.MouseUp && ev.button==0)
            {
                drag.Finish(out message);
                CancelPreview();
                Repaint();
            }
            else if(drag!=null && GUIUtility.hotControl!=control) CancelPreview();
        }
    }

    public sealed class ProfileDrag
    {
        readonly GeometryProfile source;
        readonly int revision;
        readonly Matrix4x4 matrix;
        readonly Vector2 start;
        readonly string initial;
        bool closed;
        FormaTransaction preview;
        public string Point {get;}
        public Vector2 Position {get; private set;}
        public ProfileDrag(GeometryProfile profile,ProfileCorner corner)
        {
            source=profile;
            revision=profile.Revision;
            matrix=profile.transform.localToWorldMatrix;
            initial=EditorJsonUtility.ToJson(profile);
            Point=corner.pointId;
            Position=start=corner.xy;
        }
        public bool Update(Vector2 xy,out string error)
        {
            error=null;
            preview?.Cancel();
            preview=null;
            Position=xy;
            if(closed || !source || !matrix.Equals(source.transform.localToWorldMatrix) ||
                source.Revision!=revision || EditorJsonUtility.ToJson(source)!=initial)
            { error="Profile changed during the drag."; return false; }
            if(xy.Equals(start)) return true;
            preview=new FormaTransaction("Drag Forma point");
            preview.Move(source,Point,xy,revision);
            return preview.Preview(out _,out error);
        }
        public void Cancel() { closed=true; preview?.Cancel(); preview=null; }
        public bool Finish(out string error)
        {
            error=null;
            if(closed) return false;
            closed=true;
            if(preview==null) return Position.Equals(start);
            return preview.Commit(out _,out error);
        }
    }
}


