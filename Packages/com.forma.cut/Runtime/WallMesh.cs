using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Forma.Cut
{
    public static class WallMesh
    {
        // Each horizontal band has ordered, noncrossing boundaries. Split its top
        // and bottom at every shared junction so adjacent bands share exact edges.
        struct Rail
        {
            public float lower,upper;
            public Rail(float low,float high) { lower=low; upper=high; }
        }
        internal static float X(Vector2 a,Vector2 b,float y)
        {
            if(a.y>b.y) (a,b)=(b,a);
            return y==a.y?a.x:y==b.y?b.x:
                (float)(a.x+((double)y-a.y)*(b.x-a.x)/(b.y-a.y));
        }
        internal static void Scan(WallDocument doc,Vector2[][] loops,float[] ys,bool interior,
            Action<Vector2,Vector2,Vector2> Triangle)
        {
            var joints=ys.Select(_=>new SortedSet<float>{0,doc.width}).ToArray();
            var bands=new List<Rail>[ys.Length-1];
            for(int j=0;j<bands.Length;j++)
            {
                float lo=ys[j],hi=ys[j+1];
                var rails=bands[j]=new List<Rail>{new Rail(0,0),new Rail(doc.width,doc.width)};
                foreach(var loop in loops)
                for(int i=0;i<loop.Length;i++)
                {
                    var a=loop[i]; var b=loop[(i+1)%loop.Length];
                    if(a.y>b.y) (a,b)=(b,a);
                    if(a.y>lo || b.y<hi) continue;
                    var rail=new Rail(X(a,b,lo),X(a,b,hi));
                    rails.Add(rail);
                    joints[j].Add(rail.lower); joints[j+1].Add(rail.upper);
                }
                rails.Sort((a,b)=>((double)a.lower+a.upper).CompareTo((double)b.lower+b.upper));
                if(rails.Count%2!=0) throw new ArgumentException("Unpaired profile crossing.");
            }
            for(int j=0;j<bands.Length;j++)
            for(int k=interior?1:0;k+1<bands[j].Count;k+=2)
            {
                var left=bands[j][k]; var right=bands[j][k+1];
                var bottom=joints[j].GetViewBetween(left.lower,right.lower).ToArray();
                var top=joints[j+1].GetViewBetween(left.upper,right.upper).ToArray();
                // Advance along one horizontal chain at a time, preferring
                // the shorter diagonal. A pointed end has just one vertex.
                int l=0,h=0;
                while(l+1<bottom.Length || h+1<top.Length)
                {
                    var a=new Vector2(bottom[l],ys[j]);
                    var b=new Vector2(top[h],ys[j+1]);
                    if(h+1==top.Length || (l+1<bottom.Length &&
                       Math.Abs(bottom[l+1]-b.x)<=Math.Abs(top[h+1]-a.x)))
                        Triangle(a,new Vector2(bottom[++l],ys[j]),b);
                    else
                        Triangle(a,new Vector2(top[++h],ys[j+1]),b);
                }
            }
        }
        public static void Build(WallDocument doc,Mesh mesh)
        {
            if(!doc.Validate(out var reason)) throw new ArgumentException(reason);
            if(doc.openings.Any(o=>o.enabled && (o.framed || o.profile!=RevealProfile.Straight || o.depthMode==DepthMode.Recess)))
            { new DepthMesh(doc).Build(mesh); return; }
            var loops=doc.openings.Where(o=>o.enabled).Select(o=>o.Outline()).ToArray();
            var levels=new SortedSet<float>{0,doc.height};
            foreach(var loop in loops) foreach(var p in loop) levels.Add(p.y);
            var ys=levels.ToArray();
            var vertices=new List<Vector3>();
            var uv=new List<Vector2>();
            var normals=new List<Vector3>();
            var faces=Enumerable.Range(0,4).Select(_=>new List<int>()).ToArray();
            var boundary=new Dictionary<(Vector2,Vector2),bool>();
            var z=Vector3.forward*doc.thickness;
            // Front/back pairs share indices within each plane. Keep UV and
            // normal seams separate where the wall turns into a reveal.
            var indices=new Dictionary<Vector2,int>();
            int Pair(Vector2 point)
            {
                if(indices.TryGetValue(point,out int index)) return index;
                index=vertices.Count;
                indices.Add(point,index);
                vertices.Add(point); vertices.Add((Vector3)point+z);
                normals.Add(Vector3.back); normals.Add(Vector3.forward);
                uv.Add(point); uv.Add(point);
                return index;
            }
            void Edge(Vector2 a,Vector2 b)
            {
                if(!boundary.Remove((b,a))) boundary.Add((a,b),true);
            }
            void Triangle(Vector2 a,Vector2 b,Vector2 c)
            {
                int u=Pair(a),v=Pair(b),w=Pair(c);
                faces[0].Add(u); faces[0].Add(w); faces[0].Add(v);
                faces[1].Add(u+1); faces[1].Add(v+1); faces[1].Add(w+1);
                Edge(a,b); Edge(b,c); Edge(c,a);
            }
            Scan(doc,loops,ys,false,Triangle);
            foreach(var pair in boundary.Keys)
            {
                var (a,b)=pair;
                bool outer=(a.x==b.x && (a.x==0 || a.x==doc.width)) ||
                           (a.y==b.y && (a.y==0 || a.y==doc.height));
                int slot=outer?3:2;
                var delta=b-a;
                // Vector2.normalized returns zero on very short band splits.
                var dir=delta/delta.magnitude;
                var n=new Vector3(dir.y,-dir.x,0);
                int start=vertices.Count;
                float u=Vector2.Dot(a,dir);
                void Side(Vector2 v,float x,float depth)
                {
                    vertices.Add(new Vector3(v.x,v.y,depth));
                    normals.Add(n); uv.Add(new Vector2(x,depth));
                }
                Side(a,u,0); Side(b,u+delta.magnitude,0);
                Side(b,u+delta.magnitude,doc.thickness); Side(a,u,doc.thickness);
                var face=faces[slot];
                face.Add(start); face.Add(start+1); face.Add(start+2);
                face.Add(start); face.Add(start+2); face.Add(start+3);
            }
            // Audit the candidate before touching the currently displayed mesh.
            var directed=new HashSet<(Vector3,Vector3)>();
            double expected=(double)doc.width*doc.height;
            foreach(var loop in loops)
                for(int i=0;i<loop.Length;i++)
                {
                    var a=loop[i]; var b=loop[(i+1)%loop.Length];
                    expected-=((double)a.x*b.y-(double)b.x*a.y)*.5;
                }
            void CheckEdge(Vector3 a,Vector3 b)
            {
                if(!(a.x>=0 && a.x<=doc.width && a.y>=0 && a.y<=doc.height &&
                    (a.z==0 || a.z==doc.thickness)) || !directed.Add((a,b)))
                    throw new ArgumentException("Wall triangles overlap or exceed the wall bounds.");
            }
            for(int slot=0;slot<4;slot++)
            {
                var f=faces[slot];
                double area=0;
                for(int i=0;i<f.Count;i+=3)
                {
                    var a=vertices[f[i]]; var b=vertices[f[i+1]]; var c=vertices[f[i+2]];
                    var cross=Vector3.Cross(b-a,c-a);
                    float dot=Vector3.Dot(cross,normals[f[i]]);
                    if(!(dot>0) || float.IsInfinity(dot))
                        throw new ArgumentException("Collapsed or reversed triangle. Increase spacing between cuts.");
                    CheckEdge(a,b); CheckEdge(b,c); CheckEdge(c,a);
                    area+=dot*.5;
                }
                if(slot<2 && Math.Abs(area-expected)>doc.Tolerance*(doc.width+doc.height))
                    throw new ArgumentException("Wall area does not match the opening outlines.");
            }
            foreach(var edge in directed)
                if(!directed.Contains((edge.Item2,edge.Item1)))
                    throw new ArgumentException("Open mesh seam. Increase spacing between cuts.");
            mesh.Clear();
            mesh.indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16;
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0,uv);
            mesh.subMeshCount=4;
            for(int i=0;i<4;i++) mesh.SetTriangles(faces[i],i,false);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
        }
    }
}
