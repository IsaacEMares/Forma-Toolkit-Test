using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace Forma.Cut.Editor
{
    sealed partial class OpeningInspector
    {
        int sides=5;
        float traceError=.015f;
        OpeningPreset preset;
        bool tracing;
        readonly List<Vector2> stroke=new List<Vector2>();
        string applyLabel;
        void ShapePanel(WallDocument doc,Opening o)
        {
            if(tracing)
            {
                EditorGUILayout.HelpBox("Drag a closed shape on the wall. Release to preview. Escape cancels.",MessageType.Info);
                if(GUILayout.Button("Cancel trace")) CancelDrag();
                return;
            }
            EditorGUI.BeginChangeCheck();
            float error=EditorGUILayout.DelayedFloatField("Chord error (mm)",o.Error*1000);
            int cap=EditorGUILayout.DelayedIntField("Segment cap",o.Limit);
            if(EditorGUI.EndChangeCheck())
            {
                if(!(error>=.01f && error<=1000) || cap<3 || cap>2048)
                    message="Use 0.01–1000 mm and a cap of 3–2048.";
                else
                {
                    o.chordError=error/1000; o.segmentLimit=cap;
                    Commit(doc,o,Proxy.Wall.Record.Revision);
                }
                return;
            }
            EditorGUILayout.LabelField(o.points.Length+" controls   /   "+o.Outline().Length+" segments",EditorStyles.miniLabel);
            sides=EditorGUILayout.IntSlider("Polygon sides",sides,3,32);
            using(new EditorGUI.DisabledScope(!o.enabled))
            {
                int choice=-1;
                for(int row=0;row<4;row++)
                using(new EditorGUILayout.HorizontalScope())
                    for(int col=0;col<3;col++)
                    {
                        int index=row*3+col;
                        var shape=(Shape)index;
                        var rect=GUILayoutUtility.GetRect(1,66,GUILayout.ExpandWidth(true));
                        if(GUI.Button(rect,new GUIContent("",shape.ToString()))) choice=index;
                        if(Event.current.type==EventType.Repaint)
                        {
                            var icon=Opening.Rectangle("icon",o.kind,Vector2.zero,new Vector2(1,1.25f));
                            icon.ShapeAs(shape,sides);
                            OpeningPreset.Draw(new Rect(rect.x,rect.y+2,rect.width,42),icon);
                        }
                        GUI.Label(new Rect(rect.x,rect.yMax-22,rect.width,18),shape==Shape.SciFi?"Sci-fi":shape.ToString(),EditorStyles.centeredGreyMiniLabel);
                    }
                if(choice>=0)
                {
                    o.ShapeAs((Shape)choice,sides);
                    PreviewShape(doc,o);
                    return;
                }
                traceError=EditorGUILayout.FloatField("Trace error (m)",traceError);
                if(GUILayout.Button("Trace freehand in Scene"))
                {
                    tracing=true; stroke.Clear(); message=null; SceneView.RepaintAll();
                }
            }
            EditorGUILayout.Space();
            preset=(OpeningPreset)EditorGUILayout.ObjectField("Saved preset",preset,typeof(OpeningPreset),false);
            if(preset)
            {
                try
                {
                    OpeningPreset.Draw(GUILayoutUtility.GetRect(1,60,GUILayout.ExpandWidth(true)),preset.Read());
                    using(new EditorGUI.DisabledScope(!o.enabled))
                        if(GUILayout.Button("Preview preset")) { preset.LoadInto(o); PreviewShape(doc,o); }
                }
                catch(ArgumentException ex) { message=ex.Message; }
            }
            if(GUILayout.Button("Save current outline as preset"))
            {
                var path=EditorUtility.SaveFilePanelInProject("Save Forma preset","Opening","asset","Choose a new asset.");
                if(!string.IsNullOrEmpty(path))
                {
                    preset=ScriptableObject.CreateInstance<OpeningPreset>();
                    preset.Capture(o);
                    AssetDatabase.CreateAsset(preset,AssetDatabase.GenerateUniqueAssetPath(path));
                }
            }
        }
        void PreviewShape(WallDocument doc,Opening o)
        {
            try { ShowPreview(doc,o.points[0].id,"Apply shape"); }
            catch(Exception ex) { ClearPreview(); message=ex.Message; }
        }
        void ShowPreview(WallDocument doc,string edge,string label)
        {
            if(!doc.Validate(out message)) { Reject(doc,message); return; }
            var wall=Proxy.Wall;
            if(!wall.Surface) { message="Repair wall children first."; return; }
            previewMesh=new Mesh{name="Forma opening preview",hideFlags=HideFlags.HideAndDontSave};
            try { WallMesh.Build(doc,previewMesh); }
            catch { DestroyImmediate(previewMesh); previewMesh=null; throw; }
            rejected=null;
            previewFilter=wall.Surface.GetComponent<MeshFilter>();
            original=previewFilter.sharedMesh;
            var renderer=previewFilter.GetComponent<MeshRenderer>();
            originalMaterials=renderer.sharedMaterials;
            var slots=new List<Material>(originalMaterials);
            if(slots.Count==4 && previewMesh.subMeshCount==5) slots.Add(wall.trim?wall.trim:slots[0]);
            if(slots.Count==5 && previewMesh.subMeshCount==4) slots.RemoveAt(4);
            renderer.sharedMaterials=slots.ToArray();
            previewFilter.sharedMesh=previewMesh;
            proposal=doc;
            proposedEdge=edge;
            applyLabel=label;
            proposalRevision=wall.Record.Revision;
            SceneView.RepaintAll(); Repaint();
        }
        void TraceScene(WallDocument doc,Opening o,WallFrame frame,Ray ray,int id)
        {
            var ev=Event.current;
            bool hit=frame.TryProject(ray,plane,out var p) && p.x>=0 && p.x<=doc.width && p.y>=0 && p.y<=doc.height;
            if(hit && !ev.alt && !Tools.viewToolActive && Tools.current!=Tool.View)
            {
                if(ev.type==EventType.Layout) HandleUtility.AddDefaultControl(id);
                if(ev.type==EventType.MouseDown && ev.button==0 && GUIUtility.hotControl==0 && HandleUtility.nearestControl==id)
                {
                    control=GUIUtility.hotControl=id; revision=Proxy.Wall.Record.Revision;
                    matrix=frame.LocalToWorld; stroke.Add(p); ev.Use();
                }
                if(control!=0 && ev.type==EventType.MouseDrag && ev.button==0)
                {
                    if(stroke.Count<4096 && (stroke[stroke.Count-1]-p).sqrMagnitude>1e-10f) stroke.Add(p);
                    ev.Use(); SceneView.RepaintAll();
                }
            }
            if(control!=0 && ev.rawType==EventType.MouseUp && ev.button==0)
            {
                ev.Use();
                try
                {
                    if(stroke.Count>=4096) throw new ArgumentException("Trace too long. Draw a shorter stroke.");
                    if(hit) stroke.Add(p);
                    o.Trace(stroke,traceError);
                    PreviewShape(doc,o);
                }
                catch(ArgumentException ex) { message=ex.Message; }
                CancelDrag(); Repaint();
            }
            if(ev.type!=EventType.Repaint || stroke.Count<2) return;
            Vector3 P(Vector2 v)=>frame.LocalToWorld.MultiplyPoint3x4(new Vector3(v.x,v.y,plane+(plane==0?-.005f:.005f)));
            using(new Handles.DrawingScope(Color.cyan))
            {
                for(int i=1;i<stroke.Count;i++) Handles.DrawLine(P(stroke[i-1]),P(stroke[i]),3);
                Handles.DrawDottedLine(P(stroke[stroke.Count-1]),P(stroke[0]),4);
            }
        }
    }
}
