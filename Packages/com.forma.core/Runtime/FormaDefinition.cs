using UnityEngine;

namespace Forma
{
    [CreateAssetMenu(menuName="Forma/Shared definition",fileName="Forma Definition")]
    public sealed class FormaDefinition : ScriptableObject
    {
        [Tooltip("Used by records without a role override.")]
        public string defaultRole = "Object";
        [TextArea] public string notes;
    }
}
