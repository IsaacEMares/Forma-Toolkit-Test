using System;
using UnityEngine;
using UnityEditor;

namespace Forma.Cut.Editor
{
    sealed partial class WallInspector
    {
        OpeningDraft draft;
        bool hidden;
        int control;
        SceneView owner;
        Vector2? shiftStart;
        int axis;
        string cue;

        void StartDrawing(WallAuthoring wall,OpeningKind kind)
        {
            try { draft=new OpeningDraft(wall,kind); }
            catch(Exception ex) { message=ex.Message; return; }
            hidden=Tools.hidden;
            Tools.hidden=true;
            message=null;
            cue="Choose the first corner";
            EditorApplication.focusChanged+=FocusChanged;
            EditorApplication.update+=Watch;
            SceneView.RepaintAll();
        }
        void Watch()
        {
            if(control!=0 && (!owner || EditorWindow.focusedWindow!=owner)) Stop();
            else if(draft!=null && (!draft.Wall || EditorApplication.isPlayingOrWillChangePlaymode)) Stop();
        }
        void FocusChanged(bool focused) { if(!focused && control!=0) Stop(); }
        void OnDisable()=>Stop();
        void Release()
        {
            if(control!=0 && GUIUtility.hotControl==control) GUIUtility.hotControl=0;
            control=0;
            owner=null;
            axis=0;
            shiftStart=null;
        }
        void Stop()
        {
            if(draft==null) return;
            Release();
            EditorApplication.focusChanged-=FocusChanged;
            EditorApplication.update-=Watch;
            Tools.hidden=hidden;
            draft.Cancel();
            draft=null;
            SceneView.RepaintAll();
            Repaint();
        }

        bool DrawPanel(WallAuthoring wall)
        {
            if(draft==null)
            {
                using(new EditorGUI.DisabledScope(!WallCommands.Editable(wall)))
                using(new EditorGUILayout.HorizontalScope())
                {
                    if(GUILayout.Button("Draw door",GUILayout.Height(26))) StartDrawing(wall,OpeningKind.Door);
                    if(GUILayout.Button("Draw window",GUILayout.Height(26))) StartDrawing(wall,OpeningKind.Window);
                }
                return draft!=null;
            }
            var ev=Event.current;
            if(ev.rawType==EventType.KeyDown && ev.keyCode==KeyCode.Escape)
            { ev.Use(); Stop(); return true; }
            EditorGUILayout.LabelField("Draw "+draft.Kind,EditorStyles.boldLabel);
            if(!draft.Started || control!=0)
            {
                draft.Snapping=EditorGUILayout.Toggle("Snapping",draft.Snapping);
                if(draft.Snapping)
                    draft.Grid=Mathf.Max(0,EditorGUILayout.DelayedFloatField("Grid spacing (m)",draft.Grid));
                EditorGUILayout.HelpBox("Drag opposite corners on the wall. Hold Shift during a drag to constrain one axis. Ctrl bypasses snaps. Alt navigates. Escape cancels.",MessageType.Info);
                EditorGUILayout.LabelField(cue,EditorStyles.boldLabel);
            }
            if(draft.Started)
            {
                using(new EditorGUI.DisabledScope(control!=0))
                {
                    string side=draft.PinRight?"right":"left";
                    EditorGUILayout.LabelField("Pinned edges",side+" and "+(draft.PinTop?"top":"bottom"));
                    EditorGUI.BeginChangeCheck();
                    float w=EditorGUILayout.DelayedFloatField("Width (m)",draft.Size.x);
                    float h=EditorGUILayout.DelayedFloatField("Height (m)",draft.Size.y);
                    if(EditorGUI.EndChangeCheck()) { draft.SetSize(new Vector2(w,h)); SceneView.RepaintAll(); }
                    EditorGUI.BeginChangeCheck();
                    float y=EditorGUILayout.DelayedFloatField("Sill (m)",draft.Origin.y);
                    if(EditorGUI.EndChangeCheck()) { draft.SetSill(y); SceneView.RepaintAll(); }
                    if(draft.Kind==OpeningKind.Door && GUILayout.Button("Snap to floor • keep head"))
                    { draft.Floor(); SceneView.RepaintAll(); }
                }
                EditorGUILayout.LabelField("Head height",$"{draft.Head:0.###} m");
                EditorGUILayout.LabelField("Space above",$"{draft.Above:0.###} m");
                EditorGUILayout.LabelField("Minimum clearance",$"{draft.Clearance:0.###} m");
            }
            bool valid=draft.Valid(out var issue);
            if(!valid && (draft.Started || !draft.Current))
                EditorGUILayout.HelpBox(!draft.Current?"Wall changed. Restart drawing.":issue,MessageType.Warning);
            if(message!=null) EditorGUILayout.HelpBox(message,MessageType.Warning);
            using(new EditorGUILayout.HorizontalScope())
            {
                using(new EditorGUI.DisabledScope(!valid || control!=0))
                    if(GUILayout.Button("Apply",GUILayout.Height(26)))
                    {
                        if(draft.Apply(out message)) Stop();
                        return true;
                    }
                if(GUILayout.Button("Cancel",GUILayout.Height(26))) Stop();
            }
            return true;
        }

        void OnSceneGUI()
        {
            if(draft==null) return;
            var ev=Event.current;
            var view=SceneView.currentDrawingSceneView;
            if(!view || (owner && view!=owner)) return;
            if(ev.rawType==EventType.KeyDown && ev.keyCode==KeyCode.Escape)
            { ev.Use(); Stop(); return; }
            if(control!=0 && (ev.rawType==EventType.Ignore || GUIUtility.hotControl!=control))
            { Stop(); return; }
            if(!draft.Current) { if(control!=0) Stop(); return; }
            int id=GUIUtility.GetControlID("Forma.DrawOpening".GetHashCode(),FocusType.Passive);
            var ray=HandleUtility.GUIPointToWorldRay(ev.mousePosition);
            var f=draft.Frame;
            bool hit=draft.Hit(ray,out var raw,out var plane);
            Vector3 World(Vector2 p)
            {
                float z=draft.Started?draft.Plane:plane;
                return f.LocalToWorld.MultiplyPoint3x4(new Vector3(p.x,p.y,z+(z==0?-.006f:.006f)));
            }
            float range=Mathf.Clamp(HandleUtility.GetHandleSize(World(raw))*.1f/f.Scale.x,.005f,.12f);
            bool free=ev.control || ev.command;
            bool navigate=ev.alt || Tools.current==Tool.View || Tools.viewToolActive;
            if(!draft.Started && hit && !navigate)
            {
                if(ev.type==EventType.Layout) HandleUtility.AddDefaultControl(id);
                if(ev.type==EventType.MouseMove) view.Repaint();
                if(ev.type==EventType.MouseDown && ev.button==0 && GUIUtility.hotControl==0 &&
                    HandleUtility.nearestControl==id && draft.Begin(ray,range,free))
                {
                    owner=view;
                    GUIUtility.hotControl=control=id;
                    cue=draft.Last.Cue;
                    ev.Use();
                    Repaint();
                }
                if(ev.type==EventType.Repaint)
                {
                    var snap=draft.Snap(raw,range,free);
                    var point=World(snap.Point);
                    using(new Handles.DrawingScope(Color.cyan))
                    {
                        Handles.DotHandleCap(0,point,Quaternion.identity,.07f*HandleUtility.GetHandleSize(point),EventType.Repaint);
                        Handles.Label(point,"   "+snap.Cue,EditorStyles.whiteBoldLabel);
                    }
                }
            }
            if(!draft.Started) return;
            if(control!=0)
            {
                if(!navigate && ev.type==EventType.MouseDrag && ev.button==0)
                {
                    if(!ev.shift) { axis=0; shiftStart=null; }
                    else if(draft.Frame.TryProject(ray,draft.Plane,out var p))
                    {
                        shiftStart??=draft.Last.Point;
                        var delta=p-shiftStart.Value;
                        if(axis==0 && delta.sqrMagnitude>1e-10f) axis=Mathf.Abs(delta.x)>Mathf.Abs(delta.y)?2:1;
                    }
                    if(draft.Drag(ray,range,free,axis==1,axis==2)) cue=draft.Last.Cue;
                    ev.Use(); view.Repaint(); Repaint();
                }
                if(ev.rawType==EventType.MouseUp && ev.button==0)
                {
                    Release();
                    ev.Use();
                    view.Repaint();
                    Repaint();
                }
            }
            if(ev.type!=EventType.Repaint) return;
            var lo=draft.Origin;
            var hi=lo+draft.Size;
            var corners=new[]{World(lo),World(new Vector2(hi.x,lo.y)),World(hi),World(new Vector2(lo.x,hi.y))};
            var color=draft.Valid(out _)?new Color(.2f,1f,.83f):new Color(1f,.3f,.18f);
            Handles.DrawSolidRectangleWithOutline(corners,new Color(color.r,color.g,color.b,.17f),color);
            using(new Handles.DrawingScope(color))
            {
                Handles.DotHandleCap(0,World(draft.First),Quaternion.identity,.055f*HandleUtility.GetHandleSize(World(draft.First)),EventType.Repaint);
                var mid=(lo+hi)*.5f;
                Handles.Label(World(new Vector2(mid.x,hi.y)),$"{draft.Size.x:0.###} m wide   •   head {draft.Head:0.###} m",EditorStyles.whiteBoldLabel);
                Handles.Label(World(new Vector2(hi.x,mid.y)),$"  {draft.Size.y:0.###} m high",EditorStyles.whiteBoldLabel);
                Handles.Label(World(new Vector2(mid.x,lo.y)),$"Sill {lo.y:0.###} m   •   clearance {draft.Clearance:0.###} m",EditorStyles.whiteBoldLabel);
                Handles.Label(World(mid),control!=0?cue:"Apply in Inspector",EditorStyles.whiteBoldLabel);
            }
        }
    }
}
