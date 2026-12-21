using UnityEngine;

namespace Forma.Cut
{
    public static class WallLoop
    {
        static double Side(Vector2 a,Vector2 b,Vector2 c)
            =>((double)b.x-a.x)*(c.y-a.y)-((double)b.y-a.y)*(c.x-a.x);
        public static Vector2 Closest(Vector2 a,Vector2 b,Vector2 p)
        {
            var v=b-a;
            return a+v*Mathf.Clamp01(Vector2.Dot(p-a,v)/v.sqrMagnitude);
        }
        public static float Distance(Vector2 a,Vector2 b,Vector2 c,Vector2 d)
        {
            if(Side(a,b,c)*Side(a,b,d)<0 && Side(c,d,a)*Side(c,d,b)<0) return 0;
            return Mathf.Min((Closest(a,b,c)-c).magnitude,(Closest(a,b,d)-d).magnitude,
                (Closest(c,d,a)-a).magnitude,(Closest(c,d,b)-b).magnitude);
        }
        public static bool Contains(Vector2[] loop,Vector2 p)
        {
            bool inside=false;
            for(int i=0;i<loop.Length;i++)
            {
                var a=loop[i]; var b=loop[(i+1)%loop.Length];
                if((a.y>p.y)!=(b.y>p.y) && p.x<a.x+(p.y-a.y)*(b.x-a.x)/(b.y-a.y)) inside=!inside;
            }
            return inside;
        }
        public static bool Conflict(Vector2[] a,Vector2[] b,float eps)
        {
            return Conflict(a,b,eps,out _,out _);
        }
        internal static bool Conflict(Vector2[] a,Vector2[] b,float eps,out int first,out int second)
        {
            first=second=-1;
            for(int i=0;i<a.Length;i++)
                for(int j=0;j<b.Length;j++)
                    if(Distance(a[i],a[(i+1)%a.Length],b[j],b[(j+1)%b.Length])<=eps) { first=i; second=j; return true; }
            return Contains(a,b[0]) || Contains(b,a[0]);
        }
        public static bool Simple(Vector2[] loop,float eps)
        {
            return Simple(loop,eps,out _,out _,out _);
        }
        internal static bool Simple(Vector2[] loop,float eps,out int first,out int second,out string why)
        {
            first=second=-1;
            why=null;
            double area=0;
            int n=loop.Length;
            for(int i=0;i<n;i++)
            {
                var a=loop[i]; var b=loop[(i+1)%n];
                first=i;
                why="Non-finite, duplicate or too short edge.";
                if(!((b-a).sqrMagnitude>eps*eps) || float.IsInfinity((b-a).sqrMagnitude)) return false;
            }
            for(int i=0;i<n;i++)
            {
                first=i;
                var a=loop[i]; var b=loop[(i+1)%n];
                var prev=loop[(i+n-1)%n];
                if(Vector2.Dot(b-a,prev-a)>0 && System.Math.Abs(Side(prev,a,b))<eps*Mathf.Min((b-a).magnitude,(prev-a).magnitude))
                { second=(i+n-1)%n; why="Adjacent edges double back."; return false; }
                area+=Side(loop[0],a,b);
                for(int j=i+2;j<n;j++)
                {
                    if(i==0 && j==n-1) continue;
                    var c=loop[j]; var d=loop[(j+1)%n];
                    if(Mathf.Max(a.x,b.x)+eps<Mathf.Min(c.x,d.x) || Mathf.Max(c.x,d.x)+eps<Mathf.Min(a.x,b.x) ||
                       Mathf.Max(a.y,b.y)+eps<Mathf.Min(c.y,d.y) || Mathf.Max(c.y,d.y)+eps<Mathf.Min(a.y,b.y)) continue;
                    if(Distance(a,b,c,d)<=eps)
                    { second=j; why="Edges cross, touch or leave too little material."; return false; }
                }
            }
            first=-1;
            if(area>eps*eps) { why=null; return true; }
            why=area<0?"Clockwise outline. Preview winding correction.":"Outline has negligible area.";
            return false;
        }
    }
}
