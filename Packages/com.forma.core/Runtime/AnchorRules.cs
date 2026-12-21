using UnityEngine;

namespace Forma
{
    [CreateAssetMenu(menuName="Forma/Anchor rules",fileName="Anchor Rules")]
    public sealed class AnchorRules : ScriptableObject
    {
        public bool fixedHeight;
        public float height=1.5f;
        [Min(0)] public float clearance;
        [Min(0)] public float grid;
        public bool centerHorizontally;
    }
}
