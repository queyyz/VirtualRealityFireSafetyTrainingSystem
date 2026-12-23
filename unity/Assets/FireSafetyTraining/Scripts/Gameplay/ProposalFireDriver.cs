using UnityEngine;

namespace FireSafetyTraining
{
    /// <summary>
    /// Lets the proposal's fire model (Scripts/Core/FireModel.cs) own one fire: SprayController reports
    /// where the agent lands, ProposalTrainingSession ticks the model, and this component shows the level
    /// on the existing FireSimulation and fire visual.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FireSimulation))]
    public sealed class ProposalFireDriver : MonoBehaviour
    {
        [SerializeField, Range(0.05f, 0.8f)] private float baseHeightFraction = 0.35f;
        [SerializeField, Min(0.05f)] private float minimumBaseHeight = 0.15f;
        [SerializeField] private float smallestVisualScale = 0.5f;
        [SerializeField] private float largestVisualScale = 1.5f;

        private FireSimulation simulation;
        private Transform visual;
        private Vector3 visualBaseScale = Vector3.one;
        private Bounds fireBounds;
        private float baseHeightLimit;
        private int hitFrame = -1;
        private Vector3 lastHit;

        public FireSimulation Simulation => simulation;
        public Vector3 LastHit => lastHit;
        public Bounds FireBounds => fireBounds;
        public Vector3 BasePosition => new Vector3(fireBounds.center.x, fireBounds.min.y, fireBounds.center.z);

        private void Awake()
        {
            simulation = GetComponent<FireSimulation>();
            FireTarget target = GetComponent<FireTarget>();
            if (target != null && target.Visual != null)
                visual = target.Visual.transform;
            if (visual != null)
            {
                visualBaseScale = visual.localScale;
                // Let the fire particles follow the visual's scale so the fire visibly grows and shrinks.
                foreach (ParticleSystem particles in visual.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ParticleSystem.MainModule main = particles.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
            }
            fireBounds = ComputeBounds();
        }

        private SprayController lastHitSource;

        /// <summary>Called by SprayController in the frames where agent reaches this fire.</summary>
        public void ReportHit(SprayController source, Vector3 point)
        {
            hitFrame = Time.frameCount;
            lastHit = point;
            lastHitSource = source;
        }

        /// <summary>True when <paramref name="source"/> put agent on this fire in the current frame.</summary>
        public bool WasHitThisFrameBy(SprayController source)
        {
            return hitFrame == Time.frameCount && source != null && lastHitSource == source;
        }

        /// <summary>Height of the aim zone above the bottom of the fire, metres (FR-02.05: 30 cm).</summary>
        public void SetBaseHeight(float metres)
        {
            baseHeightLimit = metres;
        }

        /// <summary>
        /// True when the stream reaches the lower part of the fire (PASS "Aim at the base"). A stream from above
        /// enters the hit box higher up, so it is followed until it is down at the base or leaves the fire.
        /// </summary>
        public bool IsOnBase(Vector3 point, Vector3 direction)
        {
            float baseHeight = baseHeightLimit > 0f
                ? baseHeightLimit
                : Mathf.Max(minimumBaseHeight, fireBounds.size.y * baseHeightFraction);
            float top = fireBounds.min.y + baseHeight;
            if (point.y <= top) return true;
            if (direction.y >= -0.001f) return false;
            Vector3 atBase = point + direction * ((top - point.y) / direction.y);
            return atBase.x >= fireBounds.min.x && atBase.x <= fireBounds.max.x &&
                   atBase.z >= fireBounds.min.z && atBase.z <= fireBounds.max.z;
        }

        /// <summary>Show the model's level. A fire the model has not put out keeps at least level 1 so it is never hidden early.</summary>
        public void Apply(double level, bool extinguished)
        {
            float shown = extinguished ? 0f : Mathf.Max(1f, (float)level);
            simulation.SetIntensity(shown);
            if (visual != null && !extinguished)
                visual.localScale = visualBaseScale * Mathf.Lerp(smallestVisualScale, largestVisualScale, shown / 100f);
        }

        private Bounds ComputeBounds()
        {
            bool has = false;
            var bounds = new Bounds(transform.position, Vector3.zero);
            foreach (Collider c in GetComponentsInChildren<Collider>(true))
            {
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                if (!has) { bounds = c.bounds; has = true; }
                else bounds.Encapsulate(c.bounds);
            }
            if (!has)
            {
                foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || r is ParticleSystemRenderer || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (!has) { bounds = r.bounds; has = true; }
                    else bounds.Encapsulate(r.bounds);
                }
            }
            if (!has || bounds.size.y < 0.05f)
                bounds = new Bounds(transform.position + Vector3.up * 0.5f, new Vector3(1f, 1f, 1f));
            return bounds;
        }
    }
}
