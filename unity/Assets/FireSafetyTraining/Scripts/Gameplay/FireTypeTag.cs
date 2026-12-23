using UnityEngine;

namespace FireSafetyTraining
{
    [DisallowMultipleComponent]
    public sealed class FireTypeTag : MonoBehaviour
    {
        [SerializeField] private FireType fireType = FireType.ClassA;

        public FireType Type => fireType;

        public void SetType(FireType type)
        {
            fireType = type;
        }
    }
}
