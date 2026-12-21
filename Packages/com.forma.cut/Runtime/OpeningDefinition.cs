using System;
using UnityEngine;

namespace Forma.Cut
{
    [Serializable]
    public struct OpeningRules
    {
        public bool proportionalWidth,fixedSill;
        public float minimumSpacing,minimumHostWidth;
    }

    // Instances contain resolved geometry so a built player needs no asset lookup.
    public sealed class OpeningDefinition : ScriptableObject
    {
        [SerializeField,HideInInspector] string profile;
        [SerializeField,HideInInspector] float referenceWidth;
        [SerializeField,HideInInspector] OpeningRules rules;
        public OpeningRules Rules=>rules;
        public float ReferenceWidth=>referenceWidth;
        public Opening Read()
        {
            if(string.IsNullOrEmpty(profile)) throw new InvalidOperationException("Empty opening definition.");
            return JsonUtility.FromJson<Opening>(profile);
        }
#if UNITY_EDITOR
        public void Capture(Opening value,float width,OpeningRules settings)
        {
            var copy=JsonUtility.FromJson<Opening>(JsonUtility.ToJson(value));
            copy.link=null;
            copy.overrides.Clear();
            profile=JsonUtility.ToJson(copy);
            referenceWidth=width;
            rules=settings;
        }
#endif
    }
}
