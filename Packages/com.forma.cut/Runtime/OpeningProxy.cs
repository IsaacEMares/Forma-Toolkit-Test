using UnityEngine;
namespace Forma.Cut
{
    [DisallowMultipleComponent]
    public sealed class OpeningProxy : MonoBehaviour
    {
        [SerializeField,HideInInspector] string openingId;
        public string Id=>openingId;
        public WallAuthoring Wall=>transform.parent?transform.parent.GetComponent<WallAuthoring>():null;
        public void Initialize(string id) { if(string.IsNullOrEmpty(openingId)) openingId=id; }
        public void Align(Opening o)
        {
            transform.localPosition=o.origin;
            transform.localRotation=Quaternion.identity;
            transform.localScale=Vector3.one;
        }
    }
}
