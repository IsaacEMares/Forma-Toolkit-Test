using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Forma.Cut
{
    public enum RevealProfile { Straight, Tapered, Stepped }
    public enum JambStyle { Square, Chamfered }
    public sealed partial class Opening
    {
        public RevealProfile profile;
        public float recessDepth=.15f, inset=.03f, stepFraction=.5f;
        public bool framed, omitSill;
        public float frameOffset, frameWidth=.06f, frameThickness=.025f;
        public JambStyle jamb;
        public float Depth(WallDocument d)=>depthMode==DepthMode.Through?d.thickness:recessDepth;

        internal bool DepthValid(WallDocument d,Vector2[] loop,out string error)
        {
            float eps=d.Tolerance,depth=Depth(d);
            error="Leave solid wall behind the recess. Use Through for a full cut.";
            if(!(depth>eps) || (depthMode==DepthMode.Recess && !(d.thickness-depth>eps))) return false;
            error="Choose a supported reveal and frame style with finite dimensions.";
            if(!Enum.IsDefined(typeof(RevealProfile),profile) || !Enum.IsDefined(typeof(JambStyle),jamb) ||
                float.IsInfinity(Mathf.Abs(inset)+Mathf.Abs(stepFraction)+Mathf.Abs(recessDepth)+
                Mathf.Abs(frameOffset)+Mathf.Abs(frameWidth)+Mathf.Abs(frameThickness)) ||
                float.IsNaN(inset+stepFraction+recessDepth+frameOffset+frameWidth+frameThickness)) return false;
            if(profile==RevealProfile.Stepped && !(stepFraction*depth>eps && (1-stepFraction)*depth>eps))
            { error="Keep the step inside the cut depth."; return false; }
            if(profile!=RevealProfile.Straight && (!(inset>eps) || Offset(loop,inset,eps,false)==null))
            { error="Inset collapses or crosses an edge. Reduce the inset or widen the opening."; return false; }
            error=null;
            return true;
        }

        // Positive distances move towards the interior of a CCW opening.
        // A floor edge stays on the floor, including at sloping jambs.
        internal static Vector2[] Offset(Vector2[] path,float distance,float eps,bool trim)
        {
            if(distance==0) return path;
            int n=path.Length;
            var result=new List<Vector2>(n);
            for(int i=0;i<n;i++)
            {
                var a=path[(i+n-1)%n]; var b=path[i]; var c=path[(i+1)%n];
                var u=(b-a).normalized; var v=(c-b).normalized;
                var left=new Vector2(-u.y,u.x); var right=new Vector2(-v.y,v.x);
                float denom=1+Vector2.Dot(u,v);
                if(denom<1e-6f) return null;
                var m=(left+right)/denom;
                if(b.y==0 && (a.y==0 || c.y==0))
                {
                    if(a.y==0 && c.y==0) { result.Add(b); continue; }
                    var normal=a.y==0?right:left;
                    if(Mathf.Abs(normal.x)<.25f) return null;
                    m=new Vector2(1/normal.x,0);
                }
                else if(m.sqrMagnitude>16)
                {
                    if(!trim || Vector2.Dot(left,v)<=0) return null;
                    result.Add(b+distance*left);
                    result.Add(b+distance*right);
                    continue;
                }
                result.Add(b+m*distance);
            }
            var ring=result.ToArray();
            if(!WallLoop.Simple(ring,eps)) return null;
            if(ring.Length==n)
                for(int i=0;i<n;i++)
                {
                    int j=(i+1)%n;
                    if(Vector2.Dot(ring[j]-ring[i],path[j]-path[i])<=0) return null;
                    if(!trim && (ring[i].y<0 || (path[i].y>0 && ring[i].y<=eps))) return null;
                }
            return ring;
        }

        internal bool FrameRings(WallDocument d,float width,out Vector2[][] rings)
        {
            rings=null;
            float eps=d.Tolerance;
            if(!(frameOffset>=0 && width>eps && frameThickness>eps)) return false;
            var path=Outline();
            var inner=Offset(path,-frameOffset,eps,true);
            if(inner==null) return false;
            var outer=inner.Length==path.Length?Offset(inner,-width,eps,true):
                Offset(path,-(frameOffset+width),eps,true);
            if(outer==null || inner.Length!=outer.Length) return false;
            var front=jamb==JambStyle.Square?outer:Offset(outer,width*.25f,eps,false);
            if(front==null || front.Length!=inner.Length) return false;
            foreach(var ring in new[]{outer,inner,front})
                if(ring.Any(p=>p.x<0 || p.x>d.width || p.y<0 || p.y>d.height)) return false;
            foreach(var other in d.openings)
            {
                if(!other.enabled || other==this) continue;
                var neighbour=other.Outline();
                if(WallLoop.Conflict(outer,neighbour,eps)) return false;
                if(!other.framed || other.frameWidth<=eps || other.frameOffset<0) continue;
                var border=Offset(neighbour,-(other.frameOffset+other.frameWidth),eps,true);
                if(border!=null && WallLoop.Conflict(outer,border,eps)) return false;
            }
            rings=new[]{inner,outer,front};
            return true;
        }
        public string FrameWarning(WallDocument d)
        {
            if(!enabled || !framed || FrameRings(d,frameWidth,out _)) return null;
            float lo=0,hi=Mathf.Max(0,frameWidth);
            for(int k=0;k<14;k++)
            {
                float mid=(lo+hi)*.5f;
                if(FrameRings(d,mid,out _)) lo=mid; else hi=mid;
            }
            return "Frame skipped. Check clearance, corners and dimensions. Largest safe width found at this offset: "+
                (Mathf.Floor(lo*10000)/10).ToString("0.0")+" mm.";
        }
    }
}
