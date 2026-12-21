using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Forma.Cut
{
    public sealed partial class Opening
    {
        public Vector2 Size=>points.Aggregate(Vector2.zero,(v,p)=>Vector2.Max(v,p.xy));
        public void Normalize()
        {
            var min=points.Select(p=>p.xy).Aggregate(Vector2.Min);
            origin+=min;
            for(int i=0;i<points.Length;i++) points[i].xy-=min;
        }
        public void Resize(Vector2 size)
        {
            var old=Size;
            if(old.x==0 || old.y==0)
            {
                points[0].xy=Vector2.zero;
                points[1].xy=new Vector2(size.x,0);
                points[2].xy=size;
                points[3].xy=new Vector2(0,size.y);
                return;
            }
            Vector2 scale=new Vector2(size.x/old.x,size.y/old.y);
            for(int i=0;i<points.Length;i++)
            {
                points[i].xy=Vector2.Scale(points[i].xy,scale);
                points[i].inHandle=Vector2.Scale(points[i].inHandle,scale);
                points[i].outHandle=Vector2.Scale(points[i].outHandle,scale);
                points[i].radius*=Mathf.Min(scale.x,scale.y);
            }
        }
        public int Next(int i)=>(i+1)%points.Length;
        public int Previous(int i)=>(i+points.Length-1)%points.Length;
        public Vector2 Edge(int i)=>points[Next(i)].xy-points[i].xy;
        public Vector2 Outward(int i)
        {
            var e=Edge(i).normalized;
            return new Vector2(e.y,-e.x);
        }
        static OpeningPoint NewPoint(Vector2 xy)=>new OpeningPoint{id=Guid.NewGuid().ToString("N"),xy=xy};
        public void Split(int edge,params float[] fractions)
        {
            var a=points[edge];
            var b=points[Next(edge)];
            var list=points.ToList();
            float last=0;
            int index=edge;
            foreach(float t in fractions)
            {
                if(!(t>last && t<1)) throw new ArgumentException("Split positions must increase inside the edge.");
                var p=NewPoint(Vector2.Lerp(a.xy,b.xy,t));
                p.parentStart=a.id;
                p.parentEnd=b.id;
                p.fraction=t;
                list.Insert(++index,p);
                last=t;
            }
            points=list.ToArray();
        }
        public void Subdivide(int edge,int count)
        {
            if(count<2 || count>64) throw new ArgumentException("Choose 2 to 64 segments.");
            Split(edge,Enumerable.Range(1,count-1).Select(n=>(float)n/count).ToArray());
        }
        public bool IsStep(int i)
        {
            var a=points[i];
            var b=points[Next(i)];
            return a.offsetParent==points[Previous(i)].id && b.offsetParent==points[Next(Next(i))].id;
        }
        public float Offset(int i)=>IsStep(i)?Vector2.Dot(points[i].xy-points[Previous(i)].xy,Outward(i)):0;
        // Positive distance is into the solid, to the right of the CCW contour.
        public int Extrude(int edge,float distance)
        {
            bool existing=IsStep(edge);
            int left=existing?Previous(edge):edge;
            int right=existing?Next(Next(edge)):Next(edge);
            var a=points[left];
            var b=points[right];
            var dir=(b.xy-a.xy).normalized;
            var shift=new Vector2(dir.y,-dir.x)*distance;
            if(existing)
            {
                if(Mathf.Abs(distance)<.000001f)
                {
                    int second=Next(edge);
                    points=points.Where((_,i)=>i!=edge && i!=second).ToArray();
                    return Array.FindIndex(points,p=>p.id==a.id);
                }
                points[edge].xy=a.xy+shift;
                points[Next(edge)].xy=b.xy+shift;
                return edge;
            }
            if(Mathf.Abs(distance)<.000001f) return edge;
            var p=NewPoint(a.xy+shift);
            var q=NewPoint(b.xy+shift);
            p.offsetParent=a.id;
            q.offsetParent=b.id;
            var list=points.ToList();
            list.InsertRange(edge+1,new[]{p,q});
            points=list.ToArray();
            return edge+1;
        }
        public int Step(int edge,float start,float end,float distance)
        {
            if(Mathf.Abs(distance)<.000001f) return edge;
            float length=Edge(edge).magnitude;
            if(!(start>0 && end>start && end<length))
                throw new ArgumentException("Both limits must lie inside the selected edge.");
            Split(edge,start/length,end/length);
            return Extrude(edge+1,distance);
        }
        public void Move(ICollection<string> ids,Vector2 delta,float falloff)
        {
            var anchors=points.Where(p=>ids.Contains(p.id)).Select(p=>p.xy).ToArray();
            if(anchors.Length==0) return;
            for(int i=0;i<points.Length;i++)
            {
                float weight=ids.Contains(points[i].id)?1:0;
                if(weight==0 && falloff>0)
                {
                    var p=points[i].xy;
                    float t=1-anchors.Min(a=>Vector2.Distance(a,p))/falloff;
                    weight=Mathf.SmoothStep(0,1,Mathf.Clamp01(t));
                }
                points[i].xy+=delta*weight;
            }
        }
        public void Slide(int i,float distance)
        {
            int j=distance>0?Next(i):Previous(i);
            var v=points[j].xy-points[i].xy;
            if(Mathf.Abs(distance)>=v.magnitude) throw new ArgumentException("Slide stops before the adjacent point.");
            points[i].xy+=v.normalized*Mathf.Abs(distance);
        }
        public void Weld(int edge)
        {
            if(points.Length<=3) throw new ArgumentException("An opening needs three or more points.");
            int remove=Next(edge);
            points=points.Where((_,i)=>i!=remove).ToArray();
        }
        public int RemoveDuplicates(float tolerance)
        {
            int before=points.Length;
            for(int i=points.Length-1;i>=0;i--)
            {
                if(i>=points.Length || Edge(i).magnitude>tolerance) continue;
                int j=Next(i);
                if(points[i].curved || points[i].radius!=0 || points[j].radius!=0)
                    throw new ArgumentException("Straighten the duplicate segment and remove its radii first.");
                points[i].curved=points[j].curved;
                points[i].conic=points[j].conic;
                points[i].outHandle=points[j].outHandle;
                Weld(i);
            }
            return before-points.Length;
        }
        public void ReverseWinding()
        {
            var original=(OpeningPoint[])points.Clone();
            for(int i=0;i<points.Length;i++)
            {
                var prev=original[Previous(i)];
                points[i].curved=prev.curved;
                points[i].conic=prev.conic;
                points[i].inHandle=original[i].outHandle;
                points[i].outHandle=prev.conic?prev.xy+prev.outHandle-original[i].xy:original[i].inHandle;
            }
            Array.Reverse(points);
        }
        public void Mirror(bool horizontal)
        {
            var original=(OpeningPoint[])points.Clone();
            var sign=horizontal?new Vector2(-1,1):new Vector2(1,-1);
            var s=Size;
            for(int i=0;i<points.Length;i++)
            {
                var prev=original[Previous(i)];
                points[i].curved=prev.curved;
                points[i].conic=prev.conic;
                points[i].inHandle=Vector2.Scale(original[i].outHandle,sign);
                points[i].outHandle=Vector2.Scale(prev.conic?prev.xy+prev.outHandle-original[i].xy:original[i].inHandle,sign);
                if(horizontal) points[i].xy.x=s.x-points[i].xy.x;
                else points[i].xy.y=s.y-points[i].xy.y;
            }
            Array.Reverse(points);
        }

        // Circular fillets are sampled from control points. Never overwrite the source corners.
        public Vector2[] Outline()=>Outline(null);
        internal Vector2[] Outline(List<int> owners)
        {
            if(!(Error>=.00001f && Error<=1) || Limit<3 || Limit>2048)
                throw new ArgumentException("Use error 0.00001–1 m and a cap of 3–2048.");
            var result=new List<Vector2>();
            var trim=new float[points.Length];
            for(int i=0;i<points.Length;i++)
            {
                var p=points[i];
                if(owners!=null) while(owners.Count<result.Count) owners.Add(i-1);
                var center=origin+p.xy;
                if((p.curved || points[Previous(i)].curved) && p.radius!=0)
                    throw new ArgumentException("Remove the corner radius before joining a curve.");
                if(p.radius==0)
                {
                    result.Add(center);
                    if(p.curved)
                    {
                        var q=points[Next(i)];
                        var end=origin+q.xy;
                        Flatten(result,center,center+p.outHandle,end+q.inHandle,end,p.conic?Mathf.Sqrt(.5f):0,0);
                    }
                    continue;
                }
                var u=Edge(Previous(i)).normalized;
                var v=Edge(i).normalized;
                float turn=Vector2.SignedAngle(u,v);
                if(!(p.radius>0) || Mathf.Abs(turn)<.01f || Mathf.Abs(turn)>179.9f)
                    throw new ArgumentException("Radius requires a non-straight corner.");
                trim[i]=p.radius*Mathf.Tan(Mathf.Abs(turn)*Mathf.Deg2Rad*.5f);
                var start=center-u*trim[i];
                var radial=Outward(Previous(i))*Mathf.Sign(turn)*p.radius;
                var pivot=start-radial;
                double maxAngle=2*Math.Acos(Math.Max(-1,1-(double)Error/p.radius));
                double needed=Math.Ceiling(Math.Abs(turn)*Math.PI/(180*maxAngle));
                if(needed+result.Count+1>Limit) throw new ArgumentException(LimitError);
                int count=Math.Max(1,(int)needed);
                result.Add(start);
                for(int n=1;n<count;n++)
                {
                    float angle=turn*Mathf.Deg2Rad*n/count;
                    result.Add(pivot+radial*Mathf.Cos(angle)+new Vector2(-radial.y,radial.x)*Mathf.Sin(angle));
                }
                result.Add(center+v*trim[i]);
            }
            for(int i=0;i<points.Length;i++)
                if(trim[i]+trim[Next(i)]>=Edge(i).magnitude) throw new ArgumentException("Reduce corner radius or increase spacing.");
            if(result.Count>Limit) throw new ArgumentException(LimitError);
            if(owners!=null) while(owners.Count<result.Count) owners.Add(points.Length-1);
            return result.ToArray();
        }
    }
}
