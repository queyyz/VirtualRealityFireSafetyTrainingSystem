using UnityEngine;

namespace FireSafetyTraining
{
    /// <summary>
    /// Makes a Fire_VFX object a separately targetable fire. Add this to each fire
    /// effect and optionally point gameplayRoot at the burning object that owns it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FireVfxTarget : MonoBehaviour
    {
        [Header("Fire classification")]
        [SerializeField] private FireType fireType = FireType.ClassA;
        [SerializeField] private ExtinguisherType preferredExtinguisher = ExtinguisherType.Water;
        [SerializeField, Range(0f, 100f)] private float startingIntensity = 100f;

        [Header("Hit target")]
        [Tooltip("Optional fuel/object root. Leave empty to use this Fire_VFX object.")]
        [SerializeField] private Transform gameplayRoot;
        [SerializeField] private Vector3 hitBoxCenter;
        [SerializeField] private Vector3 hitBoxSize = new Vector3(1f, 1f, 1f);

        private FireSimulation fireSimulation;
        private FireTypeTag fireTypeTag;
        private FireTarget fireTarget;

        public void Configure(FireType type, ExtinguisherType preferred,
            Transform targetRoot = null, Vector3? boxCenter = null, Vector3? boxSize = null)
        {
            fireType = type;
            preferredExtinguisher = preferred;
            if (targetRoot != null)
                gameplayRoot = targetRoot;
            if (boxCenter.HasValue)
                hitBoxCenter = boxCenter.Value;
            if (boxSize.HasValue)
                hitBoxSize = boxSize.Value;
        }

        private void Awake()
        {
            Transform targetRoot = gameplayRoot != null ? gameplayRoot : transform;
            EnsureHitCollider(targetRoot);

            fireSimulation = GetOrAdd<FireSimulation>(targetRoot.gameObject);
            fireTypeTag = GetOrAdd<FireTypeTag>(targetRoot.gameObject);
            fireTarget = GetOrAdd<FireTarget>(targetRoot.gameObject);

            fireTypeTag.SetType(fireType);
            fireSimulation.SetIntensity(startingIntensity);
            fireTarget.Configure(preferredExtinguisher, gameObject);
        }

        private void OnValidate()
        {
            startingIntensity = Mathf.Clamp(startingIntensity, 0f, 100f);
            hitBoxSize = new Vector3(
                Mathf.Max(.05f, hitBoxSize.x),
                Mathf.Max(.05f, hitBoxSize.y),
                Mathf.Max(.05f, hitBoxSize.z));
        }

        private void EnsureHitCollider(Transform targetRoot)
        {
            if (targetRoot.GetComponentInChildren<Collider>(true) != null)
                return;

            BoxCollider hitCollider = targetRoot.gameObject.AddComponent<BoxCollider>();
            hitCollider.center = hitBoxCenter;
            hitCollider.size = hitBoxSize;
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            T component = target.GetComponent<T>();
            return component != null ? component : target.AddComponent<T>();
        }
    }
}
