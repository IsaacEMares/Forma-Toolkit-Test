using UnityEngine;

namespace Forma
{
    // Immutable sample of a transform. Refresh before every edit or ray query.
    public readonly struct WallFrame
    {
        const float Epsilon = 0.00001f;
        public readonly Matrix4x4 LocalToWorld, WorldToLocal;
        public readonly Vector3 Scale;
        public readonly Quaternion Rotation;
        public readonly bool Editable;
        public readonly bool CanNormalize;
        public Vector3 Normal => Rotation * Vector3.forward;
        public Vector3 Origin => LocalToWorld.MultiplyPoint3x4(Vector3.zero);

        WallFrame(Matrix4x4 matrix, Vector3 scale, Quaternion rotation, bool editable)
        {
            LocalToWorld = matrix;
            WorldToLocal = matrix.inverse;
            Scale = scale;
            Rotation = rotation;
            Editable = editable;
            CanNormalize = true;
        }

        internal static bool Finite(float x) => !float.IsInfinity(x) && !float.IsNaN(x);

        public static bool Inspect(Transform owner, out WallFrame frame, out string message)
        {
            frame = default;
            message = "Select a scene transform.";
            if (!owner) return false;
            bool scaledAncestor = false;
            for (var t=owner; t!=null; t=t.parent)
            {
                Vector3 s=t.localScale;
                if (!(s.x>Epsilon && s.y>Epsilon && s.z>Epsilon))
                {
                    message="Zero, near-zero or negative scale on "+t.name+". Restore positive scale on every axis.";
                    return false;
                }
                scaledAncestor |= !Uniform(s);
            }
            Matrix4x4 m=owner.localToWorldMatrix;
            for(int i=0;i<16;i++)
                if(!Finite(m[i])) { message="Invalid transform. Reset the transform chain."; return false; }
            Vector3 x=m.GetColumn(0), y=m.GetColumn(1), z=m.GetColumn(2);
            Vector3 scale=new Vector3(x.magnitude,y.magnitude,z.magnitude);
            if(!Finite(scale.sqrMagnitude) || Mathf.Min(scale.x,scale.y,scale.z)<=Epsilon ||
                !Finite(m.determinant) || m.determinant<=0)
            {
                message="Singular or mirrored world transform. Restore positive, usable scale.";
                return false;
            }
            x/=scale.x; y/=scale.y; z/=scale.z;
            if(Mathf.Abs(Vector3.Dot(x,y))>Epsilon || Mathf.Abs(Vector3.Dot(y,z))>Epsilon ||
               Mathf.Abs(Vector3.Dot(z,x))>Epsilon)
            {
                message="Shear detected. Remove nonuniform parent scale or realign the child before editing.";
                return false;
            }
            bool ok=!scaledAncestor && Uniform(scale);
            frame=new WallFrame(m,scale,Quaternion.LookRotation(z,y),ok);
            message=ok ? "Ready for wall-local editing." : "Nonuniform scale. Create a normalized profile copy or restore uniform scale.";
            return ok;
        }

        static bool Uniform(Vector3 s) =>
            Mathf.Max(s.x,s.y,s.z)-Mathf.Min(s.x,s.y,s.z)<=Epsilon*Mathf.Max(s.x,s.y,s.z);

        // Local XY is the profile. The face's signed local Z is supplied by the caller.
        public bool TryProject(Ray ray,float localZ,out Vector2 point)
        {
            point=default;
            if(!Editable || !Finite(localZ) || Mathf.Abs(Vector3.Dot(ray.direction,Normal))<Epsilon)
                return false;
            Vector3 origin=WorldToLocal.MultiplyPoint3x4(ray.origin);
            Vector3 direction=WorldToLocal.MultiplyVector(ray.direction);
            float t=(localZ-origin.z)/direction.z;
            if(!Finite(t) || t<0) return false;
            Vector3 p=origin+direction*t;
            if(!Finite(p.x) || !Finite(p.y)) return false;
            point=new Vector2(p.x,p.y);
            return true;
        }
    }
}
