using System;
using System.Linq;
using UnityEngine;
using Forma.Cut;
using Forma.Cut.Editor;

public static class ValidationCheck
{
    static void Check(bool ok,string label)
    {
        if(!ok) throw new Exception("FORMA FAILED "+label);
        Debug.Log("FORMA PASS "+label);
    }
    public static void Run()
    {
        var wall=WallCommands.CreateWall(true);
        var rev=wall.Record.Revision;
        wall.Read(out var d,out _);
        var mesh=wall.Surface.GetComponent<MeshFilter>().sharedMesh;
        var verts=mesh.vertices;
        var o=d.openings[0];
        var point=o.points[3];
        o.points[3].xy=new Vector2(1.45f,.7f);
        Check(!d.Validate(out var why) && d.faults.Count==2 &&
            d.faults.Any(f=>f.id==o.points[1].id) && d.faults.Any(f=>f.id==point.id) &&
            why.Contains("cross"),"crossing identifies both directed edges");
        Check(!WallCommands.Apply(wall,d,rev,out _) && wall.Record.Revision==rev &&
            wall.Surface.GetComponent<MeshCollider>().sharedMesh==mesh && mesh.vertices.SequenceEqual(verts),
            "rejected edit leaves revision, mesh and collision intact");
        o.points[3]=point;
        Check(d.Validate(out _) && d.faults.Count==0,"moving back clears the fault");
        o.points[3].xy.x=float.NaN;
        Check(!d.Validate(out _),"non-finite coordinate rejected");
        o.points[3]=point;
        o.Split(2,.5f);
        o.points[3].xy=o.points[2].xy;
        Check(!d.Validate(out _) && o.RemoveDuplicates(d.Tolerance)==1 && d.Validate(out _),"duplicate removal");
        o.ShapeAs(Shape.Arch);
        var original=o.Outline();
        o.ReverseWinding();
        Check(!d.Validate(out var issue) && issue.Contains("Clockwise"),"reversed winding detected");
        o.ReverseWinding();
        Check(d.Validate(out _) && original.Zip(o.Outline(),(a,b)=>a==b).All(x=>x),"arch winding repair preserves controls");
        var other=d.openings[1];
        other.origin.x=o.origin.x+o.Size.x+d.Tolerance*.5f;
        Check(!d.Validate(out _) && d.faults.Count>=2,"thin web rejected");
        other.origin.x=o.origin.x+o.Size.x;
        Check(!d.Validate(out _),"touch rejected");
        other.enabled=false;
        Check(d.Validate(out _) && other.points.Length==4,"fill retains original controls");
        UnityEngine.Object.DestroyImmediate(wall.gameObject);
    }
}
