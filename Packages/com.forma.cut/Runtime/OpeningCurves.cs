using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Forma.Cut
{
    public enum Shape { Rectangle, Polygon, Circle, Arch, Hexagon, Triangle, Bezier, Modern, Industrial, Gothic, Fantasy, SciFi }

    public sealed partial class Opening
    {
        public float chordError;
        public int segmentLimit;
        public float Error=>chordError==0?.002f:chordError;
        public int Limit=>segmentLimit==0?512:segmentLimit;
        const string LimitError="Segment cap too low for the requested tolerance. Raise the cap or increase the error.";
        public void ShapeAs(Shape shape,int count=5)
        {
            var size=Size;
            float w=size.x,h=size.y,mid=w*.5f;
            void Set(params Vector2[] xy)=>points=xy.Select(NewPoint).ToArray();
            Vector2 P(float x,float y)=>new Vector2(x*w,y*h);
            void Arc(int i,Vector2 pole)
            {
                int j=Next(i);
                points[i].curved=points[i].conic=true;
                points[i].outHandle=pole-points[i].xy;
                points[j].inHandle=pole-points[j].xy;
            }
            void Curve(int i,Vector2 first,Vector2 second)
            {
                points[i].curved=true;
                points[i].outHandle=first-points[i].xy;
                points[Next(i)].inHandle=second-points[Next(i)].xy;
            }
            switch(shape)
            {
                case Shape.Rectangle:
                case Shape.Modern:
                    Set(P(0,0),P(1,0),P(1,1),P(0,1));
                    if(shape==Shape.Modern) points[2].radius=points[3].radius=Mathf.Min(w,h)*.15f;
                    break;
                case Shape.Circle:
                    float r=Mathf.Min(w,h)*.5f;
                    origin+=size*.5f-Vector2.one*r;
                    Set(new Vector2(r,0),new Vector2(2*r,r),new Vector2(r,2*r),new Vector2(0,r));
                    Arc(0,new Vector2(2*r,0)); Arc(1,new Vector2(2*r,2*r));
                    Arc(2,new Vector2(0,2*r)); Arc(3,Vector2.zero);
                    break;
                case Shape.Arch:
                    float spring=h-Mathf.Min(mid,h*.75f);
                    Set(P(0,0),P(1,0),new Vector2(w,spring),P(.5f,1),new Vector2(0,spring));
                    Arc(2,P(1,1)); Arc(3,P(0,1));
                    break;
                case Shape.Gothic:
                case Shape.Fantasy:
                    Set(P(0,0),P(1,0),P(1,.53f),P(.5f,1),P(0,.53f));
                    bool gothic=shape==Shape.Gothic;
                    Curve(2,P(1,.76f),gothic?P(.77f,.91f):P(.55f,.76f));
                    Curve(3,gothic?P(.23f,.91f):P(.45f,.76f),P(0,.76f));
                    break;
                case Shape.Bezier:
                    Set(P(0,0),P(1,0),P(1,.76f),P(.55f,1),P(0,.55f));
                    Curve(2,P(1,.93f),P(.73f,1)); Curve(3,P(.17f,1),P(0,.82f));
                    break;
                case Shape.Industrial:
                    Set(P(0,0),P(1,0),P(1,.84f),P(.8f,1),P(.2f,1),P(0,.84f));
                    break;
                case Shape.SciFi:
                    Set(P(.16f,0),P(.84f,0),P(1,.13f),P(1,.76f),P(.72f,1),P(.28f,1),P(0,.76f),P(0,.13f));
                    break;
                case Shape.Triangle: Set(P(0,0),P(1,0),P(.5f,1)); break;
                case Shape.Hexagon: Set(P(.25f,0),P(.75f,0),P(1,.5f),P(.75f,1),P(.25f,1),P(0,.5f)); break;
                case Shape.Polygon:
                    if(count<3 || count>64) throw new ArgumentException("Choose 3 to 64 sides.");
                    var vertices=Enumerable.Range(0,count).Select(i=>{
                        double angle=Math.PI*((2.0*i-1)/count-.5);
                        return new Vector2((float)Math.Cos(angle),(float)Math.Sin(angle));
                    }).ToArray();
                    var lo=vertices.Aggregate(Vector2.Min);
                    var span=vertices.Aggregate(Vector2.Max)-lo;
                    Set(vertices.Select(v=>P((v.x-lo.x)/span.x,(v.y-lo.y)/span.y)).ToArray());
                    break;
                default: throw new ArgumentException("Unsupported shape.");
            }
        }

        static float Gap(Vector2 a,Vector2 b,Vector2 v)
        {
            if((b-a).sqrMagnitude==0) return (a-v).magnitude;
            return (WallLoop.Closest(a,b,v)-v).magnitude;
        }
        // Positive rational weights keep a conic inside its control triangle.
        // The distances of the poles to each chord bound the entire segment.
        void Flatten(List<Vector2> output,Vector2 a,Vector2 b,Vector2 c,Vector2 d,float weight,int depth)
        {
            if(output.Count>Limit) throw new ArgumentException(LimitError);
            if(Gap(a,d,b)<=Error && (weight>0 || Gap(a,d,c)<=Error)) return;
            if(depth>=20) throw new ArgumentException(LimitError);
            if(weight>0)
            {
                var left=(a+b*weight)/(1+weight);
                var right=(d+b*weight)/(1+weight);
                var mid=(left+right)*.5f;
                float next=Mathf.Sqrt((1+weight)*.5f);
                Flatten(output,a,left,left,mid,next,depth+1);
                output.Add(mid);
                Flatten(output,mid,right,right,d,next,depth+1);
            }
            else
            {
                var ab=(a+b)*.5f; var bc=(b+c)*.5f; var cd=(c+d)*.5f;
                var left=(ab+bc)*.5f; var right=(bc+cd)*.5f;
                var mid=(left+right)*.5f;
                Flatten(output,a,ab,left,mid,0,depth+1);
                output.Add(mid);
                Flatten(output,mid,right,cd,d,0,depth+1);
            }
        }

        public Vector2[] EdgePath(int i)
        {
            var a=points[i]; var b=points[Next(i)];
            var start=origin+a.xy; var end=origin+b.xy;
            var path=new List<Vector2>{start};
            if(a.curved)
                Flatten(path,start,start+a.outHandle,end+b.inHandle,end,a.conic?Mathf.Sqrt(.5f):0,0);
            path.Add(end);
            return path.ToArray();
        }
        public static Vector2[] Simplify(IList<Vector2> trace,float error)
        {
            if(trace==null || trace.Count<3 || !(error>0) || float.IsInfinity(error))
                throw new ArgumentException("Trace at least three points with a positive tolerance.");
            var path=trace.ToList();
            if(path.Any(p=>float.IsNaN(p.sqrMagnitude)||float.IsInfinity(p.sqrMagnitude)))
                throw new ArgumentException("Invalid trace point.");
            path.Add(path[0]);
            var pending=new Stack<(int,int)>();
            pending.Push((0,path.Count-1));
            var keep=new SortedSet<int>{0};
            while(pending.Count>0)
            {
                var (a,b)=pending.Pop();
                float worst=error;
                int split=-1;
                for(int i=a+1;i<b;i++)
                {
                    float gap=Gap(path[a],path[b],path[i]);
                    if(gap>worst) { worst=gap; split=i; }
                }
                if(split<0) continue;
                keep.Add(split);
                if(keep.Count>256) throw new ArgumentException("Trace needs more than 256 controls. Increase tolerance.");
                pending.Push((a,split)); pending.Push((split,b));
            }
            var result=keep.Select(i=>path[i]).ToArray();
            if(result.Length<3) throw new ArgumentException("Trace collapsed. Reduce tolerance.");
            double area=0;
            for(int i=0;i<result.Length;i++)
            {
                var a=result[i]; var b=result[(i+1)%result.Length];
                area+=(double)a.x*b.y-(double)a.y*b.x;
            }
            if(area<0) Array.Reverse(result);
            return result;
        }
        public void Trace(IList<Vector2> wallPoints,float error)
        {
            var loop=Simplify(wallPoints,error);
            origin=Vector2.zero;
            points=loop.Select(NewPoint).ToArray();
            Normalize();
        }
    }
}


