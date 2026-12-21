using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Forma.Cut
{
    public enum OpeningKind { Door, Window }
    public enum DepthMode { Through, Recess }
    [Serializable]
    public struct OpeningPoint
    {
        public string id,parentStart,parentEnd,offsetParent;
        public float fraction,radius;
        public Vector2 xy,inHandle,outHandle;
        public bool curved,conic;
    }
    [Serializable]
    public sealed partial class Opening
    {
        public string id,hostId,link;
        public List<string> overrides=new List<string>();
        public bool enabled=true;
        public OpeningKind kind;
        public DepthMode depthMode;
        public Vector2 origin;
        public OpeningPoint[] points;
        public static Opening Rectangle(string host,OpeningKind kind,Vector2 origin,Vector2 size)
        {
            var o=new Opening{hostId=host,id=Guid.NewGuid().ToString("N"),kind=kind,origin=origin,
                points=Enumerable.Range(0,4).Select(_=>new OpeningPoint{id=Guid.NewGuid().ToString("N")}).ToArray()};
            o.Resize(size);
            return o;
        }
    }

    [Serializable]
    public sealed class WallDocument
    {
        public const string Provider="com.forma.cut.wall";
        public string id=Guid.NewGuid().ToString("N");
        public float width=6,height=3,thickness=.3f;
        public List<Opening> openings=new List<Opening>();
        public float Tolerance=>Mathf.Max(.00001f,Mathf.Max(width,height)*.000001f);
        static bool Real(float v)=>!float.IsInfinity(v)&&!float.IsNaN(v);
        public readonly struct FaultEdge
        {
            public readonly Vector2 a,b;
            public readonly string id;
            public FaultEdge(Vector2[] loop,int i,string key)
            { a=loop[i]; b=loop[(i+1)%loop.Length]; id=key; }
        }
        [NonSerialized] public List<FaultEdge> faults=new List<FaultEdge>();
        bool Report(string reason,out string issue,Opening o,Vector2[] loop,List<int> map,int i,int j=-1)
        {
            void Mark(int k)
            {
                int source=map==null?k:map[k];
                var edge=new FaultEdge(loop,k,o.points[source].id);
                faults.Add(edge);
            }
            if(i<0) for(int k=0;k<loop.Length;k++) Mark(k);
            else Mark(i);
            if(j>=0) Mark(j);
            issue=reason+" "+(faults.Count>2?"Check the whole outline.":"Edge IDs "+string.Join(", ",faults.Select(f=>f.id)));
            return false;
        }
        public bool Validate(out string issue)
        {
            faults??=new List<FaultEdge>();
            faults.Clear();
            issue="Use positive finite wall dimensions and a valid document ID.";
            float eps=Tolerance;
            if(!Real(width)||!Real(height)||!Real(thickness)||width<=eps||height<=eps||thickness<=eps||
               string.IsNullOrEmpty(id)||openings==null) return false;
            var ids=new HashSet<string>{id};
            var active=new List<(Opening opening,Vector2[] path,List<int> owners)>();
            foreach(var o in openings)
            {
                issue="Invalid opening ID, host or unsupported profile.";
                if(o==null || string.IsNullOrEmpty(o.id) || !ids.Add(o.id) || o.hostId!=id ||
                   o.points==null || o.points.Length<3 || o.points.Length>256 || !Enum.IsDefined(typeof(DepthMode),o.depthMode) ||
                   !Enum.IsDefined(typeof(OpeningKind),o.kind)) return false;
                foreach(var p in o.points)
                    if(string.IsNullOrEmpty(p.id) || !ids.Add(p.id) || !Real(p.inHandle.sqrMagnitude) || !Real(p.outHandle.sqrMagnitude) || !Real(p.radius)) return false;
                issue="Use a simple counterclockwise outline without crossings, backtracking or tiny edges.";
                var control=o.points.Select(p=>o.origin+p.xy).ToArray();
                if(!Real(o.origin.x)||!Real(o.origin.y)) return false;
                if(!WallLoop.Simple(control,eps,out int a,out int b,out var reason))
                    return Report(reason,out issue,o,control,null,a,b);
                var owners=new List<int>();
                Vector2[] loop;
                try { loop=o.Outline(owners); }
                catch(ArgumentException e) { issue=e.Message; return false; }
                if(!WallLoop.Simple(loop,eps,out a,out b,out reason))
                    return Report(reason,out issue,o,loop,owners,a,b);
                if(!o.enabled) continue;
                issue="Leave solid side and top borders. Only a flat door edge may touch the floor.";
                for(int i=0;i<loop.Length;i++)
                {
                    var p=loop[i];
                    if(p.x<=eps || p.x>=width-eps || p.y>=height-eps || p.y<0 ||
                        (p.y<=eps && (o.kind!=OpeningKind.Door || p.y!=0 ||
                         (loop[(i+loop.Length-1)%loop.Length].y!=0 && loop[(i+1)%loop.Length].y!=0))))
                        return Report(issue,out issue,o,loop,owners,i,(i+loop.Length-1)%loop.Length);
                }
                foreach(var other in active)
                {
                    issue="Openings overlap or touch. Move or resize one first.";
                    if(WallLoop.Conflict(loop,other.path,eps,out a,out b))
                    {
                        Report(issue,out _,other.opening,other.path,other.owners,b);
                        return Report(issue,out issue,o,loop,owners,a);
                    }
                }
                if(!o.DepthValid(this,loop,out issue)) return false;
                active.Add((o,loop,owners));
            }
            issue=null;
            return true;
        }
    }
}
