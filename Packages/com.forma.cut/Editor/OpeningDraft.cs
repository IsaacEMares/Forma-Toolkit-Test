using System;
using UnityEngine;
using UnityEditor;

namespace Forma.Cut.Editor
{
    public enum SnapKind { Axis=1, Vertex, Edge, Adjacent, Centre, Grid, Free }

    public readonly struct SnapPoint
    {
        public readonly Vector2 Point;
        public readonly SnapKind X,Y;
        public SnapPoint(Vector2 p,SnapKind x,SnapKind y) { Point=p; X=x; Y=y; }
        static string Label(SnapKind kind)=>kind==SnapKind.Free?"Free":"#"+(int)kind+" "+kind;
        public string Cue=>X==Y?Label(X):"X "+Label(X)+"   Y "+Label(Y);
    }

    // One draft owns a detached document. The live record changes only on Apply.
    public sealed class OpeningDraft
    {
        public readonly WallAuthoring Wall;
        public readonly OpeningKind Kind;
        public readonly WallFrame Frame;
        public readonly int Revision;
        readonly WallDocument doc;
        readonly string original;
        readonly Opening item;
        public float Grid=.1f;
        public bool Snapping=true;
        public bool Started {get; private set;}
        public bool Closed {get; private set;}
        public bool PinRight {get; private set;}
        public bool PinTop {get; private set;}
        public float Plane {get; private set;}
        public Vector2 First {get; private set;}
        public SnapPoint Last {get; private set;}
        public Vector2 Origin=>item.origin;
        public Vector2 Size=>item.Size;
        public float Head=>Origin.y+Size.y;
        public float Above=>doc.height-Head;
        public float Clearance
        {
            get
            {
                var lo=Origin;
                var hi=lo+Size;
                float distance=Mathf.Min(lo.x,doc.width-hi.x,Above);
                if(Kind==OpeningKind.Window || lo.y>0) distance=Mathf.Min(distance,lo.y);
                foreach(var other in doc.openings)
                {
                    if(other==item || !other.enabled) continue;
                    var corners=new[]{lo,new Vector2(hi.x,lo.y),hi,new Vector2(lo.x,hi.y)};
                    var loop=other.Outline();
                    for(int i=0;i<4;i++) for(int j=0;j<loop.Length;j++)
                        distance=Mathf.Min(distance,WallLoop.Distance(corners[i],corners[(i+1)%4],loop[j],loop[(j+1)%loop.Length]));
                }
                return distance;
            }
        }

        public OpeningDraft(WallAuthoring wall,OpeningKind kind)
        {
            if(!WallCommands.Editable(wall)) throw new InvalidOperationException("Select an editable wall.");
            if(!WallFrame.Inspect(wall.transform,out Frame,out var why) || !wall.Read(out doc,out why))
                throw new InvalidOperationException(why);
            Wall=wall; Kind=kind;
            Revision=wall.Record.Revision;
            original=EditorJsonUtility.ToJson(wall.Record);
            item=Opening.Rectangle(doc.id,kind,Vector2.zero,Vector2.zero);
        }
        public bool Current=>!Closed && WallCommands.Editable(Wall) && Wall.Record.Revision==Revision &&
            Wall.transform.localToWorldMatrix.Equals(Frame.LocalToWorld) && EditorJsonUtility.ToJson(Wall.Record)==original;

        static void Consider(float raw,float target,float range,SnapKind kind,ref float best,ref SnapKind pick)
        {
            float d=Mathf.Abs(raw-target);
            if(d>range || (int)kind>(int)pick || (kind==pick && d>=Mathf.Abs(raw-best))) return;
            best=target; pick=kind;
        }

        public SnapPoint Snap(Vector2 raw,float range,bool free=false)
        {
            float x=raw.x,y=raw.y;
            SnapKind sx=SnapKind.Free,sy=SnapKind.Free;
            if(free || !Snapping) return new SnapPoint(raw,sx,sy);
            void Box(Vector2 lo,Vector2 hi,bool other)
            {
                float nx=Mathf.Abs(raw.x-lo.x)<=Mathf.Abs(raw.x-hi.x)?lo.x:hi.x;
                float ny=Mathf.Abs(raw.y-lo.y)<=Mathf.Abs(raw.y-hi.y)?lo.y:hi.y;
                if((new Vector2(nx,ny)-raw).sqrMagnitude<=range*range)
                {
                    if(sx!=SnapKind.Vertex || (new Vector2(x,y)-raw).sqrMagnitude>(new Vector2(nx,ny)-raw).sqrMagnitude)
                    { x=nx; y=ny; sx=sy=SnapKind.Vertex; }
                    return;
                }
                if(raw.y>=lo.y && raw.y<=hi.y)
                    Consider(raw.x,nx,range,SnapKind.Edge,ref x,ref sx);
                if(raw.x>=lo.x && raw.x<=hi.x)
                    Consider(raw.y,ny,range,SnapKind.Edge,ref y,ref sy);
                if(other)
                {
                    Consider(raw.x,nx,range,SnapKind.Adjacent,ref x,ref sx);
                    Consider(raw.y,ny,range,SnapKind.Adjacent,ref y,ref sy);
                }
                Consider(raw.x,(lo.x+hi.x)*.5f,range,SnapKind.Centre,ref x,ref sx);
                Consider(raw.y,(lo.y+hi.y)*.5f,range,SnapKind.Centre,ref y,ref sy);
            }
            Box(Vector2.zero,new Vector2(doc.width,doc.height),false);
            foreach(var o in doc.openings)
            {
                if(o==item || !o.enabled) continue;
                var loop=o.Outline();
                for(int i=0;i<loop.Length;i++)
                {
                    var a=loop[i]; var b=loop[(i+1)%loop.Length];
                    if((raw-a).sqrMagnitude<=range*range && (sx!=SnapKind.Vertex || (raw-a).sqrMagnitude<(raw-new Vector2(x,y)).sqrMagnitude))
                    { x=a.x; y=a.y; sx=sy=SnapKind.Vertex; }
                    var closest=WallLoop.Closest(a,b,raw);
                    if((closest-raw).sqrMagnitude<=range*range)
                    {
                        if(a.y!=b.y) Consider(raw.x,closest.x,range,SnapKind.Edge,ref x,ref sx);
                        if(a.x!=b.x) Consider(raw.y,closest.y,range,SnapKind.Edge,ref y,ref sy);
                    }
                    Consider(raw.x,a.x,range,SnapKind.Adjacent,ref x,ref sx);
                    Consider(raw.y,a.y,range,SnapKind.Adjacent,ref y,ref sy);
                }
                var center=o.origin+o.Size*.5f;
                Consider(raw.x,center.x,range,SnapKind.Centre,ref x,ref sx);
                Consider(raw.y,center.y,range,SnapKind.Centre,ref y,ref sy);
            }
            if(Grid>0 && !float.IsInfinity(Grid))
            {
                Consider(raw.x,Mathf.Round(raw.x/Grid)*Grid,range,SnapKind.Grid,ref x,ref sx);
                Consider(raw.y,Mathf.Round(raw.y/Grid)*Grid,range,SnapKind.Grid,ref y,ref sy);
            }
            return new SnapPoint(new Vector2(x,y),sx,sy);
        }

        public bool Hit(Ray ray,out Vector2 raw,out float plane)
        {
            plane=Vector3.Dot(ray.direction,Frame.Normal)>0 ? 0 : doc.thickness;
            if(!Frame.TryProject(ray,plane,out raw) || raw.x<0 || raw.x>doc.width || raw.y<0 || raw.y>doc.height)
                return false;
            foreach(var o in doc.openings)
                if(o!=item && o.enabled && WallLoop.Contains(o.Outline(),raw)) return false;
            return true;
        }
        public bool Begin(Ray ray,float range,bool free=false)
        {
            if(!Current || Started || !Hit(ray,out var point,out var plane)) return false;
            Plane=plane;
            Last=Snap(point,range,free);
            First=item.origin=Last.Point;
            Started=true;
            doc.openings.Add(item);
            return true;
        }
        public bool Drag(Ray ray,float range,bool free=false,bool lockX=false,bool lockY=false)
        {
            if(!Started || Closed || !Frame.TryProject(ray,Plane,out var point)) return false;
            var snap=Snap(point,range,free);
            var next=snap.Point;
            if(lockX) next.x=Last.Point.x;
            if(lockY) next.y=Last.Point.y;
            Last=new SnapPoint(next,lockX?SnapKind.Axis:snap.X,lockY?SnapKind.Axis:snap.Y);
            PinRight=next.x<First.x;
            PinTop=next.y<First.y;
            item.origin=Vector2.Min(First,next);
            item.Resize(Vector2.Max(First,next)-item.origin);
            return true;
        }
        public void SetSize(Vector2 size)
        {
            if(PinRight) item.origin.x=First.x-size.x;
            if(PinTop) item.origin.y=First.y-size.y;
            item.Resize(size);
        }
        public void SetSill(float y)
        {
            item.origin.y=y;
            First=new Vector2(First.x,PinTop?Head:y);
        }
        public void Floor()
        {
            if(Kind!=OpeningKind.Door || !Started) return;
            float top=Head;
            PinTop=true;
            First=new Vector2(First.x,top);
            item.origin.y=0;
            item.Resize(new Vector2(Size.x,top));
        }
        public bool Valid(out string why)
        {
            why="Draw two opposite corners.";
            if(!Started || Closed) return false;
            why="The wall changed. Cancel and start a new drawing.";
            return Current && doc.Validate(out why);
        }
        public bool Apply(out string why)
        {
            if(!Valid(out why) || !WallCommands.Apply(Wall,doc,Revision,out why)) return false;
            Closed=true;
            return true;
        }
        public void Cancel()=>Closed=true;
    }
}

