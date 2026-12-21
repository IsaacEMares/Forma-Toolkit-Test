using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Forma.Editor
{
    public static class AnchorSolver
    {
        const float Eps=.0001f;
        static bool Finite(float f)=>!float.IsInfinity(f) && !float.IsNaN(f);
        static bool Cycle(Transform t,AnchorBinding origin,HashSet<Transform> path,HashSet<Transform> done)
        {
            if(!t || done.Contains(t)) return false;
            if(t==origin.transform || !path.Add(t)) return true;
            var a=t.GetComponent<AnchorBinding>();
            if(Cycle(t.parent,origin,path,done) || (a && a.Spec.host && Cycle(a.Spec.host.transform,origin,path,done))) return true;
            path.Remove(t);
            done.Add(t);
            return false;
        }

        static bool Inside(Vector2[] loop,Vector2 p,float clearance)
        {
            bool inside=false;
            for(int i=0;i<loop.Length;i++)
            {
                var a=loop[i];
                var b=loop[(i+1)%loop.Length];
                var ab=b-a;
                var near=a+ab*Mathf.Clamp01(Vector2.Dot(p-a,ab)/ab.sqrMagnitude);
                if(Vector2.Distance(p,near)+Eps<clearance) return false;
                if((a.y>p.y)!=(b.y>p.y) && p.x<a.x+(p.y-a.y)*ab.x/ab.y) inside=!inside;
            }
            return inside;
        }

        public static bool Preview(AnchorBinding binding,AnchorSpec spec,out Vector3 world,out string error,
            string point=null,Vector2 proposed=default)
        {
            world=default;
            var h=spec.host;
            error="Select a scene attachment.";
            if(!binding) return false;
            string prefix=binding.name+" ["+binding.Id+"] ";
            error=prefix+"missing host "+binding.HostId+". Rebind explicitly.";
            if(!h) return false;
            error=prefix+"host must be in the same editable scene.";
            if(h.gameObject.scene!=binding.gameObject.scene || !h.gameObject.scene.isLoaded ||
                EditorSceneManager.IsPreviewScene(h.gameObject.scene) || EditorUtility.IsPersistent(binding)) return false;
            error=prefix+"cycle through "+h.GetComponent<FormaRecord>().LocalId;
            if(Cycle(h.transform,binding,new HashSet<Transform>(),new HashSet<Transform>())) return false;
            if(!WallFrame.Inspect(h.transform,out var frame,out error)) return false;
            var corners=h.Corners;
            var pts=corners.Select(c=>c.pointId==point?proposed:c.xy).ToArray();
            var f=spec.fraction;
            error=prefix+"invalid fraction or local value.";
            if(!Finite(f.sqrMagnitude) || !Finite(spec.offset.sqrMagnitude) || !Finite(spec.locked.sqrMagnitude)) return false;
            Vector3 pos;
            switch(spec.site)
            {
                case AnchorSite.Face:
                    if(pts.Length!=4 || f.x<0 || f.x>1 || f.y<0 || f.y>1) return false;
                    pos=Vector2.Lerp(Vector2.Lerp(pts[0],pts[1],f.x),Vector2.Lerp(pts[3],pts[2],f.x),f.y);
                    break;
                case AnchorSite.Edge:
                    if(f.x<0 || f.x>1) return false;
                    int i=Array.FindIndex(corners.ToArray(),c=>c.nextEdgeId==spec.edge);
                    error=prefix+"missing edge "+spec.edge+". Rebind explicitly.";
                    if(i<0) return false;
                    pos=Vector2.Lerp(pts[i],pts[(i+1)%pts.Length],f.x);
                    break;
                case AnchorSite.Socket:
                    error=prefix+"missing socket "+spec.socket+". Rebind explicitly.";
                    if(spec.socket<0 || spec.socket>=h.Anchors.Count) return false;
                    pos=h.Anchors[spec.socket];
                    break;
                default: return false;
            }
            pos+=spec.offset;
            if(spec.lockX) pos.x=spec.locked.x;
            if(spec.lockY) pos.y=spec.locked.y;
            var r=spec.rules;
            if(r)
            {
                string rule=prefix+"rules "+AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(r))+" ";
                error=rule+"invalid dimensions.";
                if(!Finite(r.grid)||!Finite(r.clearance)||!Finite(r.height)||r.grid<0||r.clearance<0) return false;
                if(r.fixedHeight)
                {
                    error=rule+"height conflicts with lockY.";
                    if(spec.lockY && Mathf.Abs(pos.y-r.height)>Eps) return false;
                    pos.y=r.height;
                }
                bool center=r.centerHorizontally && spec.ignore!=Waiver.Symmetry;
                if(center)
                {
                    float mid=(pts.Min(v=>v.x)+pts.Max(v=>v.x))*.5f;
                    error=rule+"symmetry conflicts with lockX.";
                    if(spec.lockX && Mathf.Abs(pos.x-mid)>Eps) return false;
                    pos.x=mid;
                }
                if(r.grid>0 && spec.ignore!=Waiver.Grid)
                {
                    float x=Mathf.Round(pos.x/r.grid)*r.grid, y=Mathf.Round(pos.y/r.grid)*r.grid;
                    error=rule+"grid conflicts with "+(spec.lockX?"lockX ":"")+(center?"symmetry ":"")+
                        (spec.lockY?"lockY ":"")+(r.fixedHeight?"height":"");
                    if(((spec.lockX||center) && Mathf.Abs(pos.x-x)>Eps) ||
                       ((spec.lockY||r.fixedHeight) && Mathf.Abs(pos.y-y)>Eps)) return false;
                    if(!spec.lockX && !center) pos.x=x;
                    if(!spec.lockY && !r.fixedHeight) pos.y=y;
                }
                error=rule+"clearance from profile boundary violated.";
                if(r.clearance>0 && !Inside(pts,pos,r.clearance)) return false;
            }
            world=frame.LocalToWorld.MultiplyPoint3x4(pos);
            error=prefix+"invalid world position.";
            if(!Finite(world.sqrMagnitude)) return false;
            error=null;
            return true;
        }
    }
}
