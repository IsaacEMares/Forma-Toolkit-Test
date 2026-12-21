using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Forma.Editor
{
    public enum FaceSet { All, Single, Loop, Ring, Connected, Coplanar }

    public sealed class ProfileFace
    {
        public readonly GeometryProfile Profile;
        public readonly string Id,Site;
        public readonly Vector3[] Points;
        public readonly Vector3 Normal;
        ProfileFace(GeometryProfile profile,string key,string site,Vector3[] points)
        {
            Profile=profile;
            Id=key+"/"+site;
            Site=site;
            Points=points;
            Normal=Vector3.Cross(points[1]-points[0],points[2]-points[0]).normalized;
        }
        public static IEnumerable<ProfileFace> Build(GeometryProfile p,string key)
        {
            var front=p.Corners.Select(c=>p.transform.TransformPoint(c.xy)).ToArray();
            var back=p.Corners.Select(c=>p.transform.TransformPoint((Vector3)c.xy+Vector3.forward*p.Depth)).ToArray();
            yield return new ProfileFace(p,key,"front",front.Reverse().ToArray());
            yield return new ProfileFace(p,key,"back",back);
            for(int i=0;i<front.Length;i++)
            {
                int j=(i+1)%front.Length;
                yield return new ProfileFace(p,key,p.Corners[i].nextEdgeId,new[]{front[i],front[j],back[j],back[i]});
            }
        }
        static bool Near(Vector3 a,Vector3 b)=>(a-b).sqrMagnitude<1e-10f;
        int Edge(Vector3 a,Vector3 b)
        {
            for(int i=0;i<Points.Length;i++)
            {
                var x=Points[i];
                var y=Points[(i+1)%Points.Length];
                if((Near(a,x)&&Near(b,y))||(Near(a,y)&&Near(b,x))) return i;
            }
            return -1;
        }
        static IEnumerable<ProfileFace> Strip(ProfileFace seed,List<ProfileFace> all,int axis)
        {
            var current=seed;
            var seen=new HashSet<ProfileFace>();
            while(seen.Add(current))
            {
                yield return current;
                if(current.Points.Length!=4) yield break;
                var a=current.Points[axis];
                var b=current.Points[(axis+1)%4];
                var next=all.FirstOrDefault(f=>f.Profile==current.Profile && f!=current && f.Edge(a,b)>=0);
                if(next==null || next.Points.Length!=4) yield break;
                axis=(next.Edge(a,b)+2)%4;
                current=next;
            }
        }
        public static IEnumerable<ProfileFace> Select(List<ProfileFace> all,FaceSet mode,ProfileFace seed)
        {
            if(mode==FaceSet.All) return all;
            if(seed==null) throw new InvalidOperationException("Seed face is missing. Pick a seed again.");
            if(mode==FaceSet.Single) return new[]{seed};
            if(mode==FaceSet.Loop || mode==FaceSet.Ring) return Strip(seed,all,mode==FaceSet.Loop?1:0);
            if(mode==FaceSet.Coplanar)
                return all.Where(f=>Mathf.Abs(Vector3.Dot(f.Normal,seed.Normal))>.99999f &&
                    f.Points.All(p=>Mathf.Abs(Vector3.Dot(p-seed.Points[0],seed.Normal))<.0001f));
            var found=new HashSet<ProfileFace>{seed};
            var queue=new Queue<ProfileFace>();
            queue.Enqueue(seed);
            while(queue.Count>0)
            {
                var points=queue.Dequeue().Points;
                for(int i=0;i<points.Length;i++)
                    foreach(var face in all)
                        if(!found.Contains(face) && face.Edge(points[i],points[(i+1)%points.Length])>=0)
                        { found.Add(face); queue.Enqueue(face); }
            }
            return found;
        }
    }
}
