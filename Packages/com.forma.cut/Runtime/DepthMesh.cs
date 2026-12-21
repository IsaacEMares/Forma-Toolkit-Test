using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Forma.Cut
{
    // All planes share scan levels. Each reveal follows the exact split points
    // of its two neighbours even when the two contours have different heights.
    internal sealed class DepthMesh
    {
        readonly WallDocument doc;
        readonly List<Vector3> vertices=new List<Vector3>();
        readonly List<Vector3> normals=new List<Vector3>();
        readonly List<Vector2> tex=new List<Vector2>();
        readonly List<int>[] faces=Enumerable.Range(0,5).Select(_=>new List<int>()).ToArray();
        readonly HashSet<(Vector3,Vector3)> edges=new HashSet<(Vector3,Vector3)>();
        float[] levels;
        public DepthMesh(WallDocument wall) { doc=wall; }
        static Vector3 At(Vector2 p,float z)=>new Vector3(p.x,p.y,z);
        void Edge(Vector3 a,Vector3 b)
        {
            if(!edges.Add((a,b))) throw new ArgumentException("Overlapping wall edges. Reduce the reveal inset.");
        }
        void Tri(int slot,Vector3 a,Vector3 b,Vector3 c)
        {
            var cross=Vector3.Cross(b-a,c-a);
            float length=cross.magnitude;
            if(!(length>0) || float.IsInfinity(length)) throw new ArgumentException("Collapsed profile triangle.");
            var n=cross/length;
            if(slot!=4)
            {
                Edge(a,b); Edge(b,c); Edge(c,a);
            }
            var u=Mathf.Abs(n.z)>.99999f?Vector3.right:Vector3.Cross(Vector3.forward,n).normalized;
            var v=Mathf.Abs(n.z)>.99999f?Vector3.up:Vector3.Cross(n,u);
            void Add(Vector3 point)
            {
                if(!(point.x>=0 && point.x<=doc.width && point.y>=0 && point.y<=doc.height &&
                    point.z<=doc.thickness && (slot==4 || point.z>=0)))
                    throw new ArgumentException("Profile outside wall bounds.");
                faces[slot].Add(vertices.Count);
                vertices.Add(point); normals.Add(n);
                tex.Add(new Vector2(Vector3.Dot(point,u),Vector3.Dot(point,v)));
            }
            Add(a); Add(b); Add(c);
        }
        void Quad(int slot,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            Tri(slot,a,b,c); Tri(slot,a,c,d);
        }
        void Plane(Vector2[][] paths,float depth,int slot,bool cap=false)
        {
            double expected=cap?0:(double)doc.width*doc.height,area=0;
            foreach(var path in paths)
                for(int i=0;i<path.Length;i++)
                {
                    var a=path[i];var b=path[(i+1)%path.Length];
                    expected+=(cap?.5:-.5)*((double)a.x*b.y-(double)b.x*a.y);
                }
            WallMesh.Scan(doc,paths,levels,cap,(a,b,c)=>{
                var p=At(a,depth); var q=At(b,depth); var r=At(c,depth);
                float twice=Vector3.Cross(q-p,r-p).z;
                if(!(twice>0)) throw new ArgumentException("Invalid planar winding.");
                area+=twice*.5;
                if(slot==1) Tri(slot,p,q,r); else Tri(slot,p,r,q);
            });
            if(Math.Abs(area-expected)>doc.Tolerance*(doc.width+doc.height))
                throw new ArgumentException("Profile area mismatch.");
        }
        List<Vector3> Split(Vector2 a,Vector2 b,float z)
        {
            var result=new List<Vector3>{At(a,z)};
            foreach(float y in levels)
                if(y>Mathf.Min(a.y,b.y) && y<Mathf.Max(a.y,b.y))
                    result.Add(new Vector3(WallMesh.X(a,b,y),y,z));
            if(a.y>b.y) result.Reverse(1,result.Count-1);
            result.Add(At(b,z));
            return result;
        }
        void Bridge(Vector2[] start,Vector2[] end,float z0,float z1)
        {
            for(int i=0;i<start.Length;i++)
            {
                int j=(i+1)%start.Length;
                if(start[i].y==0 && start[j].y==0) continue;
                var a=Split(start[i],start[j],z0);
                var b=Split(end[i],end[j],z1);
                int p=0,q=0;
                while(p+1<a.Count || q+1<b.Count)
                {
                    if(q+1==b.Count || (p+1<a.Count &&
                       (a[p+1]-b[q]).sqrMagnitude<=(b[q+1]-a[p]).sqrMagnitude))
                    { Tri(2,a[p],b[q],a[p+1]); p++; }
                    else { Tri(2,a[p],b[q],b[q+1]); q++; }
                }
            }
        }
        static double Turn(Vector3 a,Vector3 b,Vector3 c)=>
            ((double)b.x-a.x)*(c.z-a.z)-((double)b.z-a.z)*(c.x-a.x);
        // Trace the remaining bottom boundaries. A through door separates
        // islands here. A floor recess leaves a connected strip behind it.
        void Floor()
        {
            var next=new Dictionary<Vector3,Vector3>();
            foreach(var (a,b) in edges)
                if(!edges.Contains((b,a)))
                {
                    if(a.y!=0 || b.y!=0 || next.ContainsKey(b))
                        throw new ArgumentException("Unjoined reveal edge.");
                    next.Add(b,a);
                }
            while(next.Count>0)
            {
                var ring=new List<Vector3>();
                var first=next.Keys.First(); var p=first;
                do
                {
                    ring.Add(p);
                    if(!next.TryGetValue(p,out var q)) throw new ArgumentException("Open floor contour.");
                    next.Remove(p); p=q;
                } while(!first.Equals(p));
                while(ring.Count>2)
                {
                    int n=ring.Count;
                    for(int i=0;i<n;i++)
                    {
                        var a=ring[(i+n-1)%n]; var b=ring[i]; var c=ring[(i+1)%n];
                        if(Turn(a,b,c)<=0 || ring.Any(x=>!x.Equals(a) && !x.Equals(b) && !x.Equals(c) &&
                           Turn(a,b,x)>=0 && Turn(b,c,x)>=0 && Turn(c,a,x)>=0)) continue;
                        Tri(3,a,b,c);
                        ring.RemoveAt(i);
                        break;
                    }
                    if(n==ring.Count) throw new ArgumentException("Cannot close the wall base.");
                }
            }
            foreach(var (a,b) in edges)
                if(!edges.Contains((b,a))) throw new ArgumentException("Unpaired wall edge.");
        }
        void Frame(Opening o)
        {
            if(!o.FrameRings(doc,o.frameWidth,out var rings)) return;
            var inner=rings[0]; var outer=rings[1]; var front=rings[2];
            int count=inner.Length;
            float sill=inner.Min(p=>p.y);
            float z=-o.frameThickness;
            bool Skip(int i)
            {
                var a=inner[i]; var b=inner[(i+1)%count];
                return (sill==0 || o.omitSill) && a.y==sill && b.y==sill;
            }
            Vector3[] Section(int i)
            {
                var points=new List<Vector3>{At(inner[i],0),At(outer[i],0)};
                if(o.jamb==JambStyle.Chamfered) points.Add(At(outer[i],z*.65f));
                points.Add(At(front[i],z)); points.Add(At(inner[i],z));
                return points.ToArray();
            }
            for(int i=0;i<count;i++)
            {
                if(Skip(i)) continue;
                int j=(i+1)%count;
                var a=Section(i); var b=Section(j);
                for(int k=0;k<a.Length;k++)
                {
                    int l=(k+1)%a.Length;
                    Quad(4,a[k],a[l],b[l],b[k]);
                }
                for(int k=1;k+1<a.Length;k++)
                {
                    if(Skip((i+count-1)%count)) Tri(4,a[0],a[k+1],a[k]);
                    if(Skip(j)) Tri(4,b[0],b[k],b[k+1]);
                }
            }
        }
        public void Build(Mesh mesh)
        {
            var cuts=doc.openings.Where(o=>o.enabled).OrderBy(o=>o.id,StringComparer.Ordinal).ToArray();
            var paths=cuts.Select(o=>o.Outline()).ToArray();
            var ends=paths.Select((path,i)=>cuts[i].profile==RevealProfile.Straight?path:
                Opening.Offset(path,cuts[i].inset,doc.Tolerance,false)).ToArray();
            levels=paths.Concat(ends).SelectMany(p=>p).Select(p=>p.y).Concat(new[]{0f,doc.height})
                .Distinct().OrderBy(y=>y).ToArray();
            float t=doc.thickness,w=doc.width,h=doc.height;
            Plane(paths,0,0);
            Plane(ends.Where((_,i)=>cuts[i].depthMode==DepthMode.Through).ToArray(),t,1);
            for(int i=0;i<cuts.Length;i++)
            {
                var o=cuts[i]; var depth=o.Depth(doc);
                if(o.profile==RevealProfile.Stepped)
                {
                    float step=depth*o.stepFraction;
                    Bridge(paths[i],paths[i],0,step);
                    Bridge(paths[i],ends[i],step,step);
                    Bridge(ends[i],ends[i],step,depth);
                }
                else Bridge(paths[i],ends[i],0,depth);
                if(o.depthMode==DepthMode.Recess) Plane(new[]{ends[i]},depth,2,true);
            }
            for(int i=1;i<levels.Length;i++)
            {
                float a=levels[i-1],b=levels[i];
                Quad(3,new Vector3(0,b,0),new Vector3(0,a,0),new Vector3(0,a,t),new Vector3(0,b,t));
                Quad(3,new Vector3(w,a,0),new Vector3(w,b,0),new Vector3(w,b,t),new Vector3(w,a,t));
            }
            Quad(3,new Vector3(w,h,0),new Vector3(0,h,0),new Vector3(0,h,t),new Vector3(w,h,t));
            Floor();
            foreach(var o in cuts) if(o.framed) Frame(o);
            mesh.Clear();
            mesh.indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16;
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0,tex);
            mesh.subMeshCount=faces[4].Count==0?4:5;
            for(int i=0;i<mesh.subMeshCount;i++) mesh.SetTriangles(faces[i],i,false);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
        }
    }
}
