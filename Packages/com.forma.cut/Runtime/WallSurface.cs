using UnityEngine;
namespace Forma.Cut
{
    [DisallowMultipleComponent,RequireComponent(typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider))]
    public sealed class WallSurface : MonoBehaviour {}
}
