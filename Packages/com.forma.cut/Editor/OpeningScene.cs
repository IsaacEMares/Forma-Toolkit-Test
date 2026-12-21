using System;
using UnityEditor;
using UnityEngine;

namespace Forma.Cut.Editor
{
    sealed partial class OpeningInspector
    {
        int control,revision,handle;
        Vector2 startPoint,delta;
        float plane;
        Matrix4x4 matrix;
        void CancelDrag()
        {
            if(control!=0 && GUIUtility.hotControl==control) GUIUtility.hotControl=0;
            control=0; handle=0; tracing=false; stroke.Clear();
            delta=Vector2.zero;
        }
        void OnSceneGUI()
        {
            var wall=Proxy.Wall;
            if(!WallCommands.Editable(wall) || !wall.Read(out var doc,out _) ||
               !WallFrame.Inspect(wall.transform,out var frame,out _))
            { CancelDrag(); return; }
            var ev=Event.current;
            if(ev.rawType==EventType.KeyDown && ev.keyCode==KeyCode.Escape && (batch!=null || proposal!=null || rejected!=null || control!=0 || tracing))
            {
                ev.Use(); CancelDrag(); ClearPreview(); Repaint(); return;
            }
            if(batch!=null) { DrawBatch(); return; }
            ResolveDraft(doc,wall);
            if(proposal!=null) doc=proposal;
            else if(rejected!=null) doc=JsonUtility.FromJson<WallDocument>(JsonUtility.ToJson(rejected));
            var o=doc.openings.Find(v=>v.id==Proxy.Id);
            if(o==null) return;
            if(control!=0 && (ev.rawType==EventType.Ignore || GUIUtility.hotControl!=control ||
                revision!=wall.Record.Revision || !matrix.Equals(frame.LocalToWorld)))
            { CancelDrag(); return; }
            int id=GUIUtility.GetControlID("Forma.Opening".GetHashCode(),FocusType.Passive);
            var ray=HandleUtility.GUIPointToWorldRay(ev.mousePosition);
            if(control==0) plane=Vector3.Dot(ray.direction,frame.Normal)>0?0:doc.thickness;
            if(tracing) { TraceScene(doc,o,frame,ray,id); return; }
            Vector3 P(Vector2 v)=>frame.LocalToWorld.MultiplyPoint3x4(new Vector3(v.x,v.y,plane+(plane==0?-.004f:.004f)));
            Vector3 Corner(int i)=>P(o.origin+o.points[i].xy);
            bool editing=proposal==null && (rejected==null || mode==Mode.Points) && !ev.alt && !Tools.viewToolActive && Tools.current!=Tool.View;
            if(control!=0)
            {
                if(ev.type==EventType.MouseDrag && ev.button==0 && editing && frame.TryProject(ray,plane,out var hit))
                {
                    delta=hit-startPoint;
                    if(ev.shift && mode==Mode.Move)
                    {
                        if(Mathf.Abs(delta.x)>Mathf.Abs(delta.y)) delta.y=0; else delta.x=0;
                    }
                    ev.Use(); SceneView.RepaintAll();
                }
                if(mode==Mode.Move)
                {
                    o.origin+=delta;
                    if(o.kind==OpeningKind.Door && Mathf.Abs(o.origin.y)<.04f) o.origin.y=0;
                }
                else if(handle!=0)
                {
                    int i=SelectedEdge(o),j=o.Next(i);
                    if(handle==1)
                    {
                        o.points[i].outHandle+=delta;
                        if(o.points[i].conic) o.points[j].inHandle+=delta;
                    }
                    else o.points[j].inHandle+=delta;
                }
                else o.Move(selection,delta,falloff);
                if(ev.rawType==EventType.MouseUp && ev.button==0)
                {
                    bool changed=delta.sqrMagnitude>1e-10f;
                    CancelDrag();
                    ev.Use();
                    if(changed) Commit(doc,o,revision);
                    return;
                }
            }
            var center=P(o.origin+o.Size*.5f);
            if(mode!=Mode.Shapes && mode!=Mode.Depth && editing && control==0 && (ev.type==EventType.Layout || ev.type==EventType.MouseDown))
            {
                float distance=mode==Mode.Move?Vector2.Distance(HandleUtility.WorldToGUIPoint(center),ev.mousePosition):float.MaxValue;
                int point=-1,edge=-1;
                if(mode!=Mode.Move)
                {
                    for(int i=0;i<o.points.Length;i++)
                    {
                        float d=float.MaxValue;
                        if(o.points[i].curved)
                        {
                            var path=o.EdgePath(i);
                            for(int n=1;n<path.Length;n++)
                                d=Mathf.Min(d,HandleUtility.DistanceToLine(P(path[n-1]),P(path[n])));
                        }
                        else d=HandleUtility.DistanceToLine(Corner(i),Corner(o.Next(i)));
                        if(d<distance) { edge=i; distance=d; }
                    }
                    if(mode==Mode.Points)
                    {
                        float best=10;
                        for(int i=0;i<o.points.Length;i++)
                        {
                            float d=Vector2.Distance(HandleUtility.WorldToGUIPoint(Corner(i)),ev.mousePosition);
                            if(d<best) { point=i; best=d; distance=d; }
                        }
                    }
                }
                int pole=0;
                if(mode==Mode.Edges)
                {
                    int k=SelectedEdge(o);
                    var a=o.points[k]; var b=o.points[o.Next(k)];
                    if(a.curved)
                    {
                        if(Vector2.Distance(HandleUtility.WorldToGUIPoint(P(o.origin+a.xy+a.outHandle)),ev.mousePosition)<10) pole=1;
                        else if(!a.conic && Vector2.Distance(HandleUtility.WorldToGUIPoint(P(o.origin+b.xy+b.inHandle)),ev.mousePosition)<10) pole=2;
                        if(pole!=0) distance=0;
                    }
                }
                if(distance<11)
                {
                    if(ev.type==EventType.Layout) HandleUtility.AddControl(id,0);
                    if(ev.type==EventType.MouseDown && ev.button==0 && HandleUtility.nearestControl==id &&
                       GUIUtility.hotControl==0 && frame.TryProject(ray,plane,out var local))
                    {
                        int clicks=ev.clickCount;
                        bool shift=ev.shift;
                        ev.Use();
                        handle=pole;
                        if(handle==0 && point<0 && edge>=0)
                        {
                            SelectEdge(o,edge);
                            if(clicks>=2 && !o.points[edge].curved)
                            {
                                var v=o.Edge(edge);
                                float t=Vector2.Dot(local-o.origin-o.points[edge].xy,v)/v.sqrMagnitude;
                                if(t>.0001f && t<.9999f)
                                {
                                    o.Split(edge,t);
                                    selection.Clear();
                                    selection.Add(o.points[edge+1].id);
                                    Commit(doc,o,wall.Record.Revision);
                                }
                            }
                            return;
                        }
                        if(point>=0)
                        {
                            string key=o.points[point].id;
                            if(!shift && !selection.Contains(key)) selection.Clear();
                            bool removed=shift && selection.Remove(key);
                            if(!removed) selection.Add(key);
                            Repaint(); SceneView.RepaintAll();
                            if(removed) return;
                        }
                        startPoint=local; revision=wall.Record.Revision; matrix=frame.LocalToWorld;
                        GUIUtility.hotControl=control=id;
                    }
                }
            }
            if(ev.type!=EventType.Repaint) return;
            bool ok=doc.Validate(out var cause);
            if(!ok)
            {
                using(new Handles.DrawingScope(Color.red))
                {
                    foreach(var fault in doc.faults)
                    {
                        if(float.IsNaN(fault.a.sqrMagnitude+fault.b.sqrMagnitude) ||
                           float.IsInfinity(fault.a.sqrMagnitude+fault.b.sqrMagnitude)) continue;
                        var a=P(fault.a); var b=P(fault.b);
                        Handles.DrawLine(a,b,6);
                        if(doc.faults.Count<=2)
                            Handles.Label((a+b)*.5f,"  "+fault.id.Substring(0,Math.Min(8,fault.id.Length)),EditorStyles.whiteBoldLabel);
                    }
                }
                Handles.BeginGUI();
                GUI.Box(new Rect(12,48,Mathf.Min(520,SceneView.currentDrawingSceneView.position.width-24),60),
                    cause.Split(new[]{" Edge IDs"},StringSplitOptions.None)[0]+"  Apply unavailable.",EditorStyles.helpBox);
                Handles.EndGUI();
                if(rejected!=null && mode!=Mode.Points) return;
            }
            Vector2[] loop;
            try { loop=o.Outline(); }
            catch(ArgumentException) { loop=Array.ConvertAll(o.points,p=>p.xy+o.origin); }
            using(new Handles.DrawingScope(!ok?new Color(1,.65f,.15f):o.enabled?Color.cyan:Color.yellow))
            {
                for(int i=0;i<loop.Length;i++) Handles.DrawLine(P(loop[i]),P(loop[(i+1)%loop.Length]),3);
                if(proposal!=null) return;
                void Dot(Vector3 v)=>Handles.DotHandleCap(0,v,Quaternion.identity,HandleUtility.GetHandleSize(v)*.075f,EventType.Repaint);
                if(mode==Mode.Move) Dot(center);
                if(mode==Mode.Points || mode==Mode.Edges)
                    for(int i=0;i<o.points.Length;i++)
                    {
                        var a=Corner(i);
                        if(mode==Mode.Points && selection.Contains(o.points[i].id))
                        {
                            using(new Handles.DrawingScope(Color.yellow))
                            {
                                Dot(a);
                                if(falloff>0) Handles.DrawWireDisc(a,frame.Normal,falloff*frame.Scale.x);
                            }
                        }
                        else Dot(a);
                        if(mode==Mode.Edges) Handles.Label(a,"  "+(i+1),EditorStyles.whiteBoldLabel);
                    }
                if(ok && mode==Mode.Edges)
                {
                    int i=SelectedEdge(o);
                    var a=Corner(i); var b=Corner(o.Next(i));
                    using(new Handles.DrawingScope(Color.yellow))
                    {
                        if(o.points[i].curved)
                        {
                            if(ok)
                            {
                                var curve=o.EdgePath(i);
                                for(int n=1;n<curve.Length;n++) Handles.DrawLine(P(curve[n-1]),P(curve[n]),4);
                            }
                            var p=o.points[i]; var q=o.points[o.Next(i)];
                            var h=P(o.origin+p.xy+p.outHandle);
                            var k=p.conic?h:P(o.origin+q.xy+q.inHandle);
                            Handles.DrawDottedLine(a,h,4); Handles.DrawDottedLine(b,k,4);
                            Dot(h); if(!p.conic) Dot(k);
                            return;
                        }
                        Handles.DrawLine(a,b,5);
                        if(interval)
                        {
                            var direction=(b-a).normalized*frame.Scale.x;
                            Dot(a+start*direction); Dot(a+end*direction);
                        }
                    }
                }
            }
        }
    }
}
