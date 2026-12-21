using System;
using System.Collections.Generic;
using UnityEngine;
using Forma.Cut;

public static class MeshCheck
{
    static void Require(bool ok,string label)
    {
        if(!ok) throw new Exception("FORMA FAILED "+label);
    }
    static void Audit(WallDocument d,Mesh m,double expected)
    {
        WallMesh.Build(d,m);
        var p=m.vertices; var uv=m.uv; var normals=m.normals;
        var edges=new HashSet<(Vector3,Vector3)>();
        var areas=new double[4];
        double volume=0;
        var reveals=new HashSet<Vector3>();
        void Edge(Vector3 a,Vector3 b)
        {
            Require(edges.Add((a,b)),"duplicate directed edge");
        }
        for(int slot=0;slot<4;slot++)
        {
            var t=m.GetTriangles(slot);
            for(int i=0;i<t.Length;i+=3)
            {
                int u=t[i],v=t[i+1],w=t[i+2];
                var a=p[u]; var b=p[v]; var c=p[w];
                Edge(a,b); Edge(b,c); Edge(c,a);
                var cross=Vector3.Cross(b-a,c-a);
                float size=cross.magnitude;
                Require(size>0,"collapsed triangle");
                var n=cross/size;
                Require(Vector3.Dot(n,normals[u])>.9999f && normals[u]==normals[v] && normals[v]==normals[w],"hard normals");
                if(slot<2) Require(n==(slot==0?Vector3.back:Vector3.forward),"plane winding");
                else Require(n.z==0,"side winding");
                var mid=(a+b+c)/3;
                if(slot==2 && mid.x>3.9f && mid.x<5.1f) reveals.Add(n);
                if(a.y==0 && b.y==0 && c.y==0)
                    Require(Math.Max(a.x,Math.Max(b.x,c.x))<=1 || Math.Min(a.x,Math.Min(b.x,c.x))>=2.2f,"door threshold");
                Require(Math.Abs((uv[u]-uv[v]).magnitude-(a-b).magnitude)<.000002f &&
                        Math.Abs((uv[v]-uv[w]).magnitude-(b-c).magnitude)<.000002f &&
                        Math.Abs((uv[w]-uv[u]).magnitude-(c-a).magnitude)<.000002f,"UV metres");
                areas[slot]+=size*.5;
                volume+=Vector3.Dot(a,cross)/6.0;
            }
        }
        foreach(var e in edges) Require(edges.Contains((e.Item2,e.Item1)),"missing reverse edge");
        Require(Math.Abs(areas[0]-expected)<.00002 && Math.Abs(areas[1]-expected)<.00002 &&
                Math.Abs(volume-expected*d.thickness)<.00002,"face area or signed volume");
        Require(reveals.SetEquals(new[]{Vector3.left,Vector3.right,Vector3.up,Vector3.down}),"four window reveals");
        Debug.Log($"FORMA PASS {areas[0]:F5} m2 both sides, volume {volume:F5}, closed edges, UVs, normals, reveals and threshold");
    }
    public static void Run()
    {
        var d=new WallDocument();
        var m=new Mesh();
        try
        {
            WallMesh.Build(d,m);
            Require(m.vertexCount==24 && m.triangles.Length==36,"indexed box");
            Debug.Log("FORMA PASS indexed box with 24 vertices and 12 triangles");
            var door=Opening.Rectangle(d.id,OpeningKind.Door,new Vector2(1,0),new Vector2(1.2f,2.2f));
            d.openings.Add(door);
            d.openings.Add(Opening.Rectangle(d.id,OpeningKind.Window,new Vector2(4,1),Vector2.one));
            Audit(d,m,14.36);
            door.Step(1,.9f,1.3f,.25f);
            Audit(d,m,14.26);
            // One representable float above the window sill. A center fan
            // would round its midpoint onto one of the two horizontal edges.
            d.openings.Add(Opening.Rectangle(d.id,OpeningKind.Window,new Vector2(3,1.00000012f),new Vector2(.5f,.5f)));
            Audit(d,m,14.01);
        }
        finally { UnityEngine.Object.DestroyImmediate(m); }
    }
}
