using System;
using System.Collections.Generic;
using UnityEngine;

namespace Forma
{
    [Serializable]
    public struct ProfileCorner
    {
        public string pointId, nextEdgeId;
        public Vector2 xy;
        public bool protect;
        public ProfileCorner(Vector2 p)
        {
            pointId=Guid.NewGuid().ToString("N");
            nextEdgeId=Guid.NewGuid().ToString("N");
            xy=p;
            protect=false;
        }
    }

    // Linear control loop. Stable IDs belong to the source, never the preview.
    [DisallowMultipleComponent, RequireComponent(typeof(FormaRecord))]
    [AddComponentMenu("Forma/Geometry Profile")]
    public sealed class GeometryProfile : MonoBehaviour
    {
        [SerializeField] List<ProfileCorner> corners = new List<ProfileCorner>{
            new ProfileCorner(new Vector2(0,0)), new ProfileCorner(new Vector2(4,0)),
            new ProfileCorner(new Vector2(4,3)), new ProfileCorner(new Vector2(0,3))};
        [SerializeField] float depth=.2f;
        [SerializeField] List<Vector3> anchors = new List<Vector3>();
        [SerializeField] int revision;
        public int Revision => revision;
        public float Depth => depth;
        public IReadOnlyList<ProfileCorner> Corners => corners.AsReadOnly();
        public IReadOnlyList<Vector3> Anchors => anchors.AsReadOnly();

        static double Side(Vector2 a,Vector2 b,Vector2 p) =>
            ((double)b.x-a.x)*(p.y-a.y)-((double)b.y-a.y)*(p.x-a.x);

        static bool Valid(List<ProfileCorner> points, float d)
        {
            if(points.Count<3 || !WallFrame.Finite(d) || d<=.00001f) return false;
            double area=0;
            var keys=new HashSet<string>();
            for(int i=0;i<points.Count;i++)
            {
                var c=points[i];
                if(string.IsNullOrEmpty(c.pointId) || string.IsNullOrEmpty(c.nextEdgeId)
                    || !keys.Add(c.pointId) || !keys.Add(c.nextEdgeId)) return false;
                Vector2 a=c.xy,b=points[(i+1)%points.Count].xy;
                if(!WallFrame.Finite(a.x) || !WallFrame.Finite(a.y) || (a-b).sqrMagnitude<1e-10f) return false;
                area+=Side(Vector2.zero,a,b);
                for(int j=i+2;j<points.Count;j++)
                {
                    if(i==0 && j==points.Count-1) continue;
                    Vector2 u=points[j].xy,v=points[(j+1)%points.Count].xy;
                    if(Mathf.Max(a.x,b.x)<Mathf.Min(u.x,v.x) || Mathf.Max(u.x,v.x)<Mathf.Min(a.x,b.x)
                        || Mathf.Max(a.y,b.y)<Mathf.Min(u.y,v.y) || Mathf.Max(u.y,v.y)<Mathf.Min(a.y,b.y)) continue;
                    if(Side(a,b,u)*Side(a,b,v)<=0 && Side(u,v,a)*Side(u,v,b)<=0) return false;
                }
            }
            return area>1e-10 && !double.IsInfinity(area);
        }

        public bool CanMove(string pointId,Vector2 xy,int expectedRevision,out string diagnostic)
        {
            if(!WallFrame.Inspect(transform,out _,out diagnostic)) return false;
            if(revision!=expectedRevision) { diagnostic="Profile changed. Refresh selection."; return false; }
            int i=corners.FindIndex(p=>p.pointId==pointId);
            if(i<0) { diagnostic="Unknown point ID."; return false; }
            var record=GetComponent<FormaRecord>();
            if(record.SchemaVersion!=FormaRecord.Schema || corners[i].protect || record.IsProtected(pointId) || record.IsProtected("geometry"))
            { diagnostic="Protected point "+pointId; return false; }
            var next=new List<ProfileCorner>(corners);
            var item=next[i];
            item.xy=xy;
            next[i]=item;
            if(!Valid(next,depth)) { diagnostic="Invalid loop. Check crossings, dimensions and winding."; return false; }
            diagnostic=null;
            return true;
        }

        public bool TryMove(string pointId,Vector2 xy,int expectedRevision,out string diagnostic)
        {
            if(!CanMove(pointId,xy,expectedRevision,out diagnostic)) return false;
            int i=corners.FindIndex(p=>p.pointId==pointId);
            var item=corners[i];
            if(item.xy.Equals(xy)) return true;
            item.xy=xy;
            corners[i]=item;
            revision++;
            return true;
        }

        public bool TrySetAnchor(int index, Vector3 local)
        {
            if(GetComponent<FormaRecord>().SchemaVersion!=FormaRecord.Schema || !WallFrame.Inspect(transform,out _,out _) || index<0 || index>anchors.Count ||
                !WallFrame.Finite(local.sqrMagnitude)) return false;
            if(index==anchors.Count) anchors.Add(local); else anchors[index]=local;
            revision++;
            return true;
        }

        // Creates a standalone geometry source only. No arbitrary components are cloned.
        public bool TryNormalizedCopy(out GeometryProfile copy,out string diagnostic)
        {
            copy=null;
            WallFrame.Inspect(transform,out var frame,out diagnostic);
            if(!frame.CanNormalize || !gameObject.scene.isLoaded) return false;
            var loop=new List<ProfileCorner>(corners.Count);
            foreach(var c in corners)
            {
                var p=c;
                p.xy=Vector2.Scale(p.xy,frame.Scale);
                loop.Add(p);
            }
            var moved=anchors.ConvertAll(a=>Vector3.Scale(a,frame.Scale));
            float d=depth*frame.Scale.z;
            if(!Valid(loop,d) || moved.Exists(a=>!WallFrame.Finite(a.sqrMagnitude)))
            { diagnostic="Scaled dimensions outside supported range."; return false; }
            var go=new GameObject(name+" (normalized profile)");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,gameObject.scene);
            go.transform.SetPositionAndRotation(frame.Origin,frame.Rotation);
            copy=go.AddComponent<GeometryProfile>();
            copy.corners=loop;
            copy.depth=d;
            copy.anchors=moved;
            diagnostic="Created independent geometry with unit scale.";
            return true;
        }
    }
}



