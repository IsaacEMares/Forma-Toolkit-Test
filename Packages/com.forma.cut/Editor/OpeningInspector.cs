using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Forma.Cut.Editor
{
    [CustomEditor(typeof(OpeningProxy))]
    sealed partial class OpeningInspector : UnityEditor.Editor
    {
        enum Mode { Move, Points, Edges, Shapes, Depth }
        Mode mode;
        readonly HashSet<string> selection=new HashSet<string>();
        string edgeId,message;
        int divisions=3;
        float start=.9f,end=1.3f,offset=.25f,falloff,slide;
        bool interval=true;
        // Unity hot reload can deserialize null inline documents as empty walls.
        // These drafts and their temporary meshes belong to one editor lifetime.
        [NonSerialized] WallDocument proposal,rejected;
        bool repairs;
        void Reject(WallDocument candidate,string reason)
        {
            if(candidate.openings.Any(x=>x.points.Any(p=>{
                float length=(p.xy+x.origin).sqrMagnitude;
                return float.IsNaN(length) || float.IsInfinity(length);
            })))
            { message=reason; Repaint(); return; }
            rejected=candidate;
            proposalRevision=Proxy.Wall.Record.Revision;
            message=reason;
            Repaint(); SceneView.RepaintAll();
        }
        void RepairPanel(WallDocument source,Opening o)
        {
            EditorGUILayout.LabelField("Minimum spacing", (source.Tolerance*1000).ToString("G4")+" mm");
            int edge=SelectedEdge(o);
            EditorGUILayout.LabelField("Weld edge", (edge+1)+" → "+(o.Next(edge)+1));
            if(GUILayout.Button("Preview weld")) Repair(source,"weld",x=>x.Weld(edge));
            if(GUILayout.Button("Preview winding correction"))
                Repair(source,"winding correction",x=>{
                    var p=x.points;
                    double area=0;
                    for(int i=0;i<p.Length;i++)
                    {
                        var a=p[i].xy; var b=p[x.Next(i)].xy;
                        area+=(double)a.x*b.y-(double)a.y*b.x;
                    }
                    if(area>=0) throw new ArgumentException("No clockwise winding to correct.");
                    x.ReverseWinding();
                });
            if(GUILayout.Button("Preview duplicate removal"))
                Repair(source,"duplicate removal",x=>{
                    if(x.RemoveDuplicates(source.Tolerance)==0)
                        throw new ArgumentException("No adjacent duplicate points within tolerance.");
                });
            using(new EditorGUI.DisabledScope(!o.enabled))
                if(GUILayout.Button("Preview fill opening")) Repair(source,"fill",x=>x.enabled=false);
        }
        void Repair(WallDocument source,string label,Action<Opening> change)
        {
            try
            {
                // Work on a detached copy. Filling disables the saved cut.
                if(label=="fill" && !Proxy.Wall.Read(out source,out message)) return;
                var copy=JsonUtility.FromJson<WallDocument>(JsonUtility.ToJson(source));
                var item=copy.openings.First(x=>x.id==Proxy.Id);
                change(item);
                item.Normalize();
                if(!copy.Validate(out message)) return;
                ShowPreview(copy,item.points[0].id,"Apply "+label);
            }
            catch(Exception ex) { message=ex.Message; }
        }
        [NonSerialized] int proposalRevision;
        [NonSerialized] string proposedEdge;
        [NonSerialized] Mesh previewMesh;
        [NonSerialized] MeshFilter previewFilter;
        [NonSerialized] Mesh original;
        [NonSerialized] Material[] originalMaterials;
        void DepthPanel(WallDocument doc,Opening o)
        {
            EditorGUILayout.LabelField("Cut from front (−Z)",EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            var cut=(DepthMode)EditorGUILayout.EnumPopup("Cut",o.depthMode);
            if(cut!=o.depthMode && cut==DepthMode.Recess &&
                !(o.recessDepth>0 && o.recessDepth<doc.thickness)) o.recessDepth=doc.thickness*.5f;
            o.depthMode=cut;
            if(cut==DepthMode.Recess)
            {
                o.recessDepth=EditorGUILayout.DelayedFloatField("Depth (m)",o.recessDepth);
                EditorGUILayout.LabelField("Remaining wall",(doc.thickness-o.recessDepth).ToString("0.####")+" m");
            }
            var style=(RevealProfile)EditorGUILayout.EnumPopup("Reveal",o.profile);
            if(style!=o.profile)
            {
                if(o.inset<=0) o.inset=.03f;
                if(o.stepFraction<=0) o.stepFraction=.5f;
            }
            o.profile=style;
            if(style!=RevealProfile.Straight) o.inset=EditorGUILayout.DelayedFloatField("Inset (m)",o.inset);
            if(style==RevealProfile.Stepped)
                o.stepFraction=EditorGUILayout.DelayedFloatField("Step depth (%)",o.stepFraction*100)/100;
            EditorGUILayout.Space();
            bool frame=EditorGUILayout.Toggle("Automatic frame",o.framed);
            if(frame && !o.framed)
            {
                if(o.frameWidth<=0) o.frameWidth=.06f;
                if(o.frameThickness<=0) o.frameThickness=.025f;
            }
            o.framed=frame;
            if(frame)
            {
                o.frameOffset=EditorGUILayout.DelayedFloatField("Offset (m)",o.frameOffset);
                o.frameWidth=EditorGUILayout.DelayedFloatField("Width (m)",o.frameWidth);
                o.frameThickness=EditorGUILayout.DelayedFloatField("Thickness (m)",o.frameThickness);
                o.jamb=(JambStyle)EditorGUILayout.EnumPopup("Jamb",o.jamb);
                o.omitSill=EditorGUILayout.Toggle("Omit sill",o.omitSill);
                EditorGUILayout.HelpBox("Set the shared Trim material on the wall. Floor doors always omit the sill.",MessageType.Info);
            }
            if(EditorGUI.EndChangeCheck())
            {
                if(!doc.Validate(out message)) return;
                Commit(doc,o,Proxy.Wall.Record.Revision);
            }
        }
        OpeningProxy Proxy=>(OpeningProxy)target;
        void OnEnable()=>Undo.undoRedoPerformed+=ResetEdit;
        void OnDisable()
        {
            Undo.undoRedoPerformed-=ResetEdit;
            CancelDrag();
            ClearPreview();
        }
        void ResetEdit()
        {
            CancelDrag();
            ClearPreview();
            selection.Clear();
            message=null;
            Repaint();
        }
        void ClearPreview()
        {
            if(previewFilter && previewFilter.sharedMesh==previewMesh)
            {
                previewFilter.sharedMesh=original;
                if(originalMaterials!=null) previewFilter.GetComponent<MeshRenderer>().sharedMaterials=originalMaterials;
            }
            originalMaterials=null;
            if(previewMesh) DestroyImmediate(previewMesh);
            previewFilter=null;
            original=null;
            previewMesh=null;
            proposal=null; rejected=null; batch=null; settingsKey=null; message=null;
            SceneView.RepaintAll();
        }
        Opening ResolveDraft(WallDocument source,WallAuthoring wall)
        {
            var draft=rejected??proposal;
            if(draft==null) return null;
            var item=draft.openings?.Find(x=>x!=null && x.id==Proxy.Id);
            if(item!=null && draft.id==source.id && item.hostId==source.id &&
               wall.Record.Revision==proposalRevision && WallCommands.Editable(wall) &&
               (proposal==null || (previewFilter && previewMesh && previewFilter.sharedMesh==previewMesh)))
                return item;
            CancelDrag();
            ClearPreview();
            message="Preview expired. Review the current wall.";
            return null;
        }
        int SelectedEdge(Opening o)
        {
            int index=Array.FindIndex(o.points,p=>p.id==edgeId);
            if(index>=0) return index;
            edgeId=o.points[1].id;
            return 1;
        }
        void SelectEdge(Opening o,int i)
        {
            edgeId=o.points[i].id;
            bool step=o.IsStep(i);
            offset=step?o.Offset(i):.25f;
            interval=!step && o.points.Length==4;
            float len=o.Edge(i).magnitude;
            start=len>1.3f?.9f:len/3;
            end=len>1.3f?1.3f:len*2/3;
            message=null;
            SceneView.RepaintAll(); Repaint();
        }
        void Commit(WallDocument doc,Opening o,int revision)
        {
            o.Normalize();
            if(!doc.Validate(out string reason)) { Reject(doc,reason); return; }
            rejected=null;
            WallCommands.Apply(Proxy.Wall,doc,revision,out message);
            SceneView.RepaintAll(); Repaint();
        }

        void Preview(WallDocument doc,Opening o,int i)
        {
            try
            {
                int moved=interval?o.Step(i,start,end,offset):o.Extrude(i,offset);
                o.Normalize();
                ShowPreview(doc,o.points[moved].id,"Apply step");
            }
            catch(Exception ex) { ClearPreview(); message=ex.Message; }
        }

        public override void OnInspectorGUI()
        {
            var wall=Proxy.Wall;
            if(!wall || !wall.Read(out var doc,out _) || !doc.openings.Any(v=>v.id==Proxy.Id))
            { EditorGUILayout.HelpBox("Missing source. Reattach this handle or repair the wall children.",MessageType.Warning); return; }
            var o=doc.openings.First(v=>v.id==Proxy.Id);
            EditorGUILayout.LabelField("FORMA   /   "+o.kind+"   •   "+o.points.Length+" control points",EditorStyles.boldLabel);
            if(batch!=null) { BatchPanel(); return; }
            var draftOpening=ResolveDraft(doc,wall);
            if(rejected!=null)
            {
                rejected.Validate(out var cause);
                EditorGUILayout.HelpBox(cause,MessageType.Error);
                using(new EditorGUI.DisabledScope(true)) GUILayout.Button("Apply");
                if(GUILayout.Button("Discard invalid edit")) { ClearPreview(); return; }
                RepairPanel(rejected,draftOpening);
                if(message!=cause && !string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message,MessageType.Warning);
                return;
            }
            string warning=o.FrameWarning(doc);
            if(warning!=null) EditorGUILayout.HelpBox(warning,MessageType.Warning);
            if(proposal!=null)
            {
                EditorGUILayout.HelpBox("Visual preview only. Apply to update collision and save the new outline.",MessageType.Info);
                using(new EditorGUILayout.HorizontalScope())
                {
                    if(GUILayout.Button(applyLabel))
                    {
                        var edited=proposal;
                        ClearPreview();
                        if(WallCommands.Apply(wall,edited,proposalRevision,out message))
                        {
                            int index=Array.FindIndex(draftOpening.points,p=>p.id==proposedEdge);
                            if(index>=0) SelectEdge(draftOpening,index);
                        }
                    }
                    if(GUILayout.Button("Cancel")) ClearPreview();
                }
                return;
            }
            using(new EditorGUI.DisabledScope(!WallCommands.Editable(wall)))
            {
                bool enabledCut=EditorGUILayout.Toggle("Cut enabled",o.enabled);
                if(enabledCut!=o.enabled) { o.enabled=enabledCut; Commit(doc,o,wall.Record.Revision); return; }
                var next=(Mode)GUILayout.Toolbar((int)mode,new[]{"Move","Points","Edges","Shapes","Depth"});
                if(next!=mode)
                {
                    CancelDrag(); mode=next;
                    if(mode==Mode.Edges) SelectEdge(o,SelectedEdge(o));
                    SceneView.RepaintAll();
                }
                if(mode==Mode.Move)
                {
                    EditorGUI.BeginChangeCheck();
                    o.origin.x=EditorGUILayout.DelayedFloatField("Left (m)",o.origin.x);
                    o.origin.y=EditorGUILayout.DelayedFloatField("Sill (m)",o.origin.y);
                    float w=EditorGUILayout.DelayedFloatField("Width (m)",o.Size.x);
                    float h=EditorGUILayout.DelayedFloatField("Height (m)",o.Size.y);
                    if(EditorGUI.EndChangeCheck())
                    {
                        if(w<=0 || h<=0) message="Use positive dimensions.";
                        else { o.Resize(new Vector2(w,h)); Commit(doc,o,wall.Record.Revision); }
                    }
                    if(o.kind==OpeningKind.Door && GUILayout.Button("Set on floor"))
                    { o.origin.y=0; Commit(doc,o,wall.Record.Revision); }
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        if(GUILayout.Button("Mirror left/right")) { o.Mirror(true); Commit(doc,o,wall.Record.Revision); }
                        if(GUILayout.Button("Mirror top/bottom")) { o.Mirror(false); Commit(doc,o,wall.Record.Revision); }
                    }
                }
                else if(mode==Mode.Points) PointPanel(doc,o);
                else if(mode==Mode.Edges) EdgePanel(doc,o);
                else if(mode==Mode.Depth) DepthPanel(doc,o);
                else ShapePanel(doc,o);
                if(proposal==null && rejected==null && !tracing) LinksPanel(doc,o);
                repairs=EditorGUILayout.Foldout(repairs,"Geometry repairs",true);
                if(repairs && proposal==null && rejected==null) RepairPanel(doc,o);
            }
            if(!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message,MessageType.Warning);
            if(GUILayout.Button("Select wall")) Selection.activeGameObject=wall.gameObject;
        }
        void PointPanel(WallDocument doc,Opening o)
        {
            EditorGUILayout.HelpBox("Drag dots. Shift-click to select several. Double-click a straight edge to split it.",MessageType.Info);
            falloff=Mathf.Max(0,EditorGUILayout.FloatField("Soft selection (m)",falloff));
            int i=Array.FindIndex(o.points,p=>selection.Contains(p.id));
            if(i<0) return;
            EditorGUILayout.LabelField("Selected",selection.Count.ToString());
            EditorGUI.BeginChangeCheck();
            float r=EditorGUILayout.DelayedFloatField("Corner radius (m)",o.points[i].radius);
            if(EditorGUI.EndChangeCheck())
            {
                for(int j=0;j<o.points.Length;j++) if(selection.Contains(o.points[j].id)) o.points[j].radius=r;
                Commit(doc,o,Proxy.Wall.Record.Revision);
                return;
            }
            if(selection.Count!=1) return;
            EditorGUI.BeginChangeCheck();
            var p=o.origin+o.points[i].xy;
            float x=EditorGUILayout.DelayedFloatField("Wall X",p.x);
            float y=EditorGUILayout.DelayedFloatField("Wall Y",p.y);
            if(EditorGUI.EndChangeCheck())
            {
                o.Move(selection,new Vector2(x,y)-p,falloff);
                Commit(doc,o,Proxy.Wall.Record.Revision);
                return;
            }
            slide=EditorGUILayout.FloatField("Slide (m)",slide);
            if(GUILayout.Button("Slide along edge"))
            {
                try { o.Slide(i,slide); Commit(doc,o,Proxy.Wall.Record.Revision); }
                catch(ArgumentException ex) { message=ex.Message; }
            }
            EditorGUILayout.LabelField("Positive follows the next point.",EditorStyles.miniLabel);
        }
        void EdgePanel(WallDocument doc,Opening o)
        {
            int i=SelectedEdge(o);
            int index=EditorGUILayout.Popup("Directed edge",i,o.points.Select((v,j)=>$"{j+1} → {o.Next(j)+1}    {o.Edge(j).magnitude:0.###} m").ToArray());
            if(index!=i) { SelectEdge(o,index); i=index; }
            EditorGUILayout.HelpBox(o.points[i].curved?"Drag the yellow handles or enter local offsets. Convert to a straight edge before splitting.":"Click an edge or double-click to split. Positive offset cuts into the wall. Negative offset brings material into the opening.",MessageType.Info);
            var a=o.points[i];
            int j=o.Next(i);
            if(a.curved)
            {
                EditorGUILayout.LabelField(a.conic?"Elliptical arc":"Cubic Bézier",EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                var h1=EditorGUILayout.Vector2Field("First handle offset (m)",a.outHandle);
                var h2=o.points[j].inHandle;
                if(!a.conic) h2=EditorGUILayout.Vector2Field("End handle offset (m)",h2);
                if(EditorGUI.EndChangeCheck())
                {
                    o.points[i].outHandle=h1;
                    o.points[j].inHandle=a.conic?a.xy+h1-o.points[j].xy:h2;
                    Commit(doc,o,Proxy.Wall.Record.Revision);
                    return;
                }
                if(GUILayout.Button("Convert to straight edge"))
                {
                    o.points[i].curved=o.points[i].conic=false;
                    o.points[i].outHandle=o.points[j].inHandle=Vector2.zero;
                    Commit(doc,o,Proxy.Wall.Record.Revision);
                }
                return;
            }
            if(GUILayout.Button("Convert to cubic Bézier"))
            {
                o.points[i].curved=true;
                o.points[i].outHandle=o.Edge(i)/3;
                o.points[j].inHandle=-o.Edge(i)/3;
                Commit(doc,o,Proxy.Wall.Record.Revision);
                return;
            }
            bool existing=o.IsStep(i);
            if(!existing)
            {
                interval=EditorGUILayout.Toggle("Only part of edge",interval);
                if(interval)
                {
                    start=EditorGUILayout.FloatField("Start (m)",start);
                    end=EditorGUILayout.FloatField("End (m)",end);
                }
            }
            else interval=false;
            offset=EditorGUILayout.FloatField("Offset (m)",offset);
            using(new EditorGUI.DisabledScope(!o.enabled))
                if(GUILayout.Button(existing?"Preview step adjustment":"Preview step",GUILayout.Height(26)))
                { Preview(doc,o,i); return; }
            divisions=EditorGUILayout.IntSlider("Equal segments",divisions,2,16);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Subdivide"))
                {
                    o.Subdivide(i,divisions);
                    SelectEdge(o,i+1);
                    Commit(doc,o,Proxy.Wall.Record.Revision);
                }
                if(GUILayout.Button("Preview weld end to start")) Repair(doc,"weld",x=>x.Weld(i));
            }
        }
    }
}
