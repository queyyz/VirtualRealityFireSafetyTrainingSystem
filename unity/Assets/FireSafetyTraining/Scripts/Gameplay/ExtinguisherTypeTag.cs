using UnityEngine;

namespace FireSafetyTraining
{
    [DisallowMultipleComponent]
    public sealed class ExtinguisherTypeTag : MonoBehaviour
    {
        [SerializeField] private ExtinguisherType extinguisherType = ExtinguisherType.Water;

        public ExtinguisherType Type => extinguisherType;
    }
}
