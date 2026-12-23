using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireSafetyTraining
{
    [DisallowMultipleComponent]
    public sealed class SprayController : MonoBehaviour
    {
        [Serializable]
        public struct SprayTargetUpdate
        {
            public bool hasTarget;
            public FireSimulation fireSimulation;
            public FireType fireType;
            public Vector3 hitPoint;
            public Vector3 nozzlePosition;
            public Vector3 nozzleForward;
            public float time;
        }

        [Serializable]
        public sealed class SpraySessionSummary
        {
            public FireType fireType;
            public ExtinguisherType extinguisherType;
            public CompatibilityResult compatibilityResult;
            public bool hasCompatibilityResult;
            public float startTime;
            public float duration;
            public float intensityBefore;
            public float intensityAfter;
            public int sessionId;
        }

        private sealed class ActiveSpraySession
        {
            public FireSimulation fire;
            public FireType fireType;
            public ExtinguisherType extinguisherType;
            public CompatibilityResult result;
            public bool hasResult;
            public float startTime;
            public float lastHitTime;
            public float intensityBefore;
        }

        [Header("Nozzle and spray")]
        [SerializeField] private Transform nozzle;
        [SerializeField, Min(0f)] private float sprayDistance = 30f;
        [SerializeField, Min(0f)] private float sprayRadius = 0.35f;
        [SerializeField, Min(0f)] private float suppressantPerSecond = 10f;
        [SerializeField, Min(0f)] private float maxSuppressant = 100f;
        [SerializeField] private bool unlimitedSuppressant;
        [SerializeField] private LayerMask hitLayers = Physics.DefaultRaycastLayers;

        [Header("Fire intensity rates per second")]
        [SerializeField, Min(0f)] private float extinguishRate = 50f;
        [SerializeField, Min(0f)] private float partialRate = 16f;
        [SerializeField, Min(0f)] private float dangerousIncreaseRate = 15f;
        [SerializeField, Min(0f)] private float lostTargetEndDelay = 0.5f;

        [Header("Data")]
        [SerializeField] private CompatibilityDatabase compatibilityDatabase;
        [SerializeField] private ExtinguisherTypeTag extinguisherTypeTag;

        [Header("Spray effect asset")]
        [SerializeField] private bool enableSprayEffect = true;
        [SerializeField] private Vector3 sprayEffectLocalEulerAngles = new Vector3(90f, 90f, 90f);

        private readonly RaycastHit[] hitBuffer = new RaycastHit[128];
        private int fireTargetLayerMask;
        private float nextFireLayerRefreshTime;
        private float remainingSuppressant;
        private bool isHeld;
        private bool pinPulled;
        private bool sprayRequested;
        private bool effectiveSpraying;
        private readonly Dictionary<FireSimulation, ActiveSpraySession> activeSessions =
            new Dictionary<FireSimulation, ActiveSpraySession>();
        private static readonly HashSet<int> missingCompatibilityWarnings = new HashSet<int>();
        private int nextSessionId;
        private ParticleSystem plume;

        public Transform Nozzle => nozzle;

        public float RemainingSuppressant => remainingSuppressant;
        public float MaxSuppressant => maxSuppressant;
        public bool IsHeld => isHeld;
        public bool IsPinPulled => pinPulled;
        public bool IsSpraying => isHeld && pinPulled && sprayRequested && !sprayLocked &&
                                  (unlimitedSuppressant || remainingSuppressant > 0f);

        /// <summary>True while the trainee holds the trigger/Space, even if nothing comes out yet.</summary>
        public bool SprayRequested => sprayRequested;

        private bool sprayLocked;

        /// <summary>Set by the proposal training session: after a critical error or once the stage ends no agent may leave the nozzle.</summary>
        public bool SprayLocked
        {
            get => sprayLocked;
            set
            {
                if (sprayLocked == value) return;
                sprayLocked = value;
                if (value) EndAllSessions();
                UpdateActivityState();
            }
        }

        public event Action<SpraySessionSummary> SpraySessionEnded;
        public event Action<SprayTargetUpdate> SprayTargetUpdated;
        public event Action<SprayController, float> PinPulled;
        public event Action<FireType, ExtinguisherType, CompatibilityResult, float> SprayHit;
        public event Action<FireType, ExtinguisherType, float> DangerousUseDetected;
        public event Action<SprayController, ExtinguisherType, bool, float> HeldStateChanged;
        public event Action<SprayController, bool, float> SprayActivityChanged;
        public event Action SuppressantDepleted;

        private void Awake()
        {
            remainingSuppressant = maxSuppressant;
            if (extinguisherTypeTag == null)
                extinguisherTypeTag = GetComponent<ExtinguisherTypeTag>();
            EnsureNozzle();
            RefreshFireTargetLayerMask();
        }

        private void EnsureNozzle()
        {
            if (nozzle != null) return;

            nozzle = transform.Find("Nozzle");
            if (nozzle != null) return;

            // Some older/sample scenes have an extinguisher but no serialized nozzle reference.
            // Create a forward-facing origin so both the spray visuals and fire raycast can work.
            GameObject nozzleObject = new GameObject("Nozzle");
            nozzleObject.transform.SetParent(transform, false);
            // Extinguisher root is centered; put the fallback nozzle near the top and forward.
            nozzleObject.transform.localPosition = new Vector3(0f, 2f, 0.3f);
            nozzleObject.transform.localRotation = Quaternion.identity;
            nozzle = nozzleObject.transform;
        }

        public void PullPin()
        {
            if (pinPulled)
                return;

            pinPulled = true;
            PinPulled?.Invoke(this, Time.timeSinceLevelLoad);
            UpdateActivityState();
        }

        public void SetHeld(bool held)
        {
            if (isHeld == held) return;

            isHeld = held;
            if (!held)
            {
                EndAllSessions();
                sprayRequested = false;
            }

            if (extinguisherTypeTag != null)
                HeldStateChanged?.Invoke(this, extinguisherTypeTag.Type, held, Time.timeSinceLevelLoad);
            UpdateActivityState();
        }

        public void SetSpraying(bool spraying)
        {
            if (!spraying)
                EndAllSessions();
            sprayRequested = spraying;
            UpdateActivityState();
        }

        /// <summary>
        /// Proposal training: the fire model (Scripts/Core/FireModel.cs, 10 s of agent per extinguisher)
        /// decides when the agent runs out, so this controller stops counting its own supply.
        /// </summary>
        public void UseExternalAgent()
        {
            unlimitedSuppressant = true;
            remainingSuppressant = maxSuppressant;
        }

        /// <summary>
        /// Casts along the spray direction and reports the fire the nozzle is pointed at, whether or not
        /// the trainee is spraying. Used to judge the PASS "Aim" step before the lever is squeezed.
        /// </summary>
        public bool TryGetAimPoint(out FireSimulation fire, out Vector3 hitPoint)
        {
            return TryFindFire(out fire, out _, out hitPoint);
        }

        public Vector3 SprayDirection => GetSprayDirection();

        /// <summary>Time.frameCount of the last frame in which this controller actually discharged agent.</summary>
        public int LastSprayFrame { get; private set; } = -1;

        public void Refill()
        {
            // Refilling would hide the "agent empty" warning of the proposal's training stage.
            if (ProposalTrainingSession.IsRunning)
            {
                TrainingScoreboard.SetStatus("โหมดฝึกตามเอกสาร: เติมสารในถังไม่ได้");
                return;
            }

            remainingSuppressant = maxSuppressant;
            // The inventory's R command grants unlimited use for this extinguisher.
            unlimitedSuppressant = true;
        }

        private void Update()
        {
            if (!IsSpraying)
                return;

            float currentTime = Time.timeSinceLevelLoad;
            var targetUpdate = new SprayTargetUpdate
            {
                hasTarget = false,
                nozzlePosition = nozzle != null ? nozzle.position : Vector3.zero,
                nozzleForward = GetSprayDirection(),
                time = currentTime
            };

            if (nozzle == null || extinguisherTypeTag == null || suppressantPerSecond <= 0f)
            {
                SprayTargetUpdated?.Invoke(targetUpdate);
                EndSessionsForLostTargets(currentTime);
                return;
            }

            float deltaTime = Time.deltaTime;

            // Agent really left the nozzle this frame. The proposal session reads this instead of
            // IsSpraying, so it never depends on the Update order of the inventory and this controller.
            if (deltaTime > 0f)
                LastSprayFrame = Time.frameCount;

            if (!unlimitedSuppressant)
            {
                float usedAmount = Mathf.Min(suppressantPerSecond * deltaTime, remainingSuppressant);
                remainingSuppressant -= usedAmount;
            }

            if (TryFindFire(out FireSimulation fireSimulation, out FireTypeTag fireTypeTag, out Vector3 hitPoint))
            {
                targetUpdate.hasTarget = true;
                if (plume != null) SprayPlume.Reach(plume, Vector3.Distance(nozzle.position, hitPoint));
                targetUpdate.fireSimulation = fireSimulation;
                targetUpdate.fireType = fireTypeTag.Type;
                targetUpdate.hitPoint = hitPoint;
                ActiveSpraySession session = GetOrStartSession(fireSimulation, fireTypeTag.Type, currentTime);
                session.lastHitTime = currentTime;
                if (CompatibilityEvaluator.TryEvaluate(
                        compatibilityDatabase,
                        fireTypeTag.Type,
                        extinguisherTypeTag.Type,
                        out CompatibilityResult result))
                {
                    FireTarget fireTarget = fireSimulation.GetComponent<FireTarget>();
                    if (fireTarget != null)
                        fireTarget.RecordSpray(extinguisherTypeTag.Type);
                    session.result = result;
                    session.hasResult = true;
                    // A hit on a child fire belongs to the proposal fire that owns it.
                    ProposalFireDriver driver = fireSimulation.GetComponentInParent<ProposalFireDriver>();
                    if (driver != null && driver.enabled)
                    {
                        // The proposal's fire model owns this fire's level: just report who hit it and where.
                        driver.ReportHit(this, hitPoint);
                        if (result == CompatibilityResult.Dangerous)
                            DangerousUseDetected?.Invoke(fireTypeTag.Type, extinguisherTypeTag.Type, currentTime);
                    }
                    else
                    {
                        ApplyResult(fireSimulation, fireTypeTag.Type, extinguisherTypeTag.Type, result, deltaTime);
                    }
                    SprayHit?.Invoke(fireTypeTag.Type, extinguisherTypeTag.Type, result, currentTime);
                    if (fireSimulation.IsExtinguished)
                        EndSession(fireSimulation);
                }
                else
                {
                    int pairKey = ((int)extinguisherTypeTag.Type * 100) + (int)fireTypeTag.Type;
                    if (missingCompatibilityWarnings.Add(pairKey))
                        Debug.LogError($"SprayController has no compatibility entry for {extinguisherTypeTag.Type} / {fireTypeTag.Type}, or the CompatibilityDatabase is not assigned.", this);
                }
            }

            SprayTargetUpdated?.Invoke(targetUpdate);

            EndSessionsForLostTargets(currentTime);

            if (!unlimitedSuppressant && remainingSuppressant <= 0f)
            {
                remainingSuppressant = 0f;
                sprayRequested = false;
                EndAllSessions();
                SuppressantDepleted?.Invoke();
                UpdateActivityState();
            }
        }

        private bool TryFindFire(out FireSimulation fireSimulation, out FireTypeTag fireTypeTag, out Vector3 hitPoint)
        {
            fireSimulation = null;
            fireTypeTag = null;
            hitPoint = Vector3.zero;
            if (sprayDistance <= 0f || nozzle == null)
                return false;

            // Some scenes place fire colliders on a custom layer that is missing from
            // the extinguisher's serialized hitLayers mask. Always include layers
            // containing fire targets so the smoke can still reach those fires.
            if (Time.time >= nextFireLayerRefreshTime)
            {
                RefreshFireTargetLayerMask();
                nextFireLayerRefreshTime = Time.time + 0.5f;
            }

            int hitCount = Physics.SphereCastNonAlloc(
                nozzle.position,
                sprayRadius,
                GetSprayDirection(),
                hitBuffer,
                sprayDistance,
                hitLayers.value | fireTargetLayerMask,
                QueryTriggerInteraction.Ignore);

            int closestFireHitIndex = -1;
            float closestDistance = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                Collider candidate = hitBuffer[i].collider;
                if (candidate == null || IsOwnCollider(candidate))
                    continue;

                Transform candidateTransform = candidate.transform;
                FireSimulation candidateFire = candidateTransform.GetComponentInParent<FireSimulation>();
                FireTypeTag candidateType = candidateTransform.GetComponentInParent<FireTypeTag>();
                if (candidateFire == null || candidateType == null || candidateFire.IsExtinguished)
                    continue;

                if (hitBuffer[i].distance < closestDistance)
                {
                    closestDistance = hitBuffer[i].distance;
                    closestFireHitIndex = i;
                    fireSimulation = candidateFire;
                    fireTypeTag = candidateType;
                }
            }

            if (closestFireHitIndex < 0)
                return false;

            hitPoint = hitBuffer[closestFireHitIndex].point;

            // Proposal training scores aiming and suppression, so a wall between the nozzle and the fire
            // must block the spray. (Free play keeps its old behaviour.)
            if (ProposalTrainingSession.IsRunning && IsBlocked(hitPoint))
            {
                fireSimulation = null;
                fireTypeTag = null;
                hitPoint = Vector3.zero;
                return false;
            }
            return true;
        }

        private readonly RaycastHit[] occlusionBuffer = new RaycastHit[32];

        private bool IsBlocked(Vector3 target)
        {
            Vector3 origin = nozzle.position;
            Vector3 toTarget = target - origin;
            float distance = toTarget.magnitude - 0.05f;
            if (distance <= 0f)
                return false;

            Camera viewCamera = Camera.main;
            Transform playerRoot = viewCamera != null ? viewCamera.transform.root : null;
            int count = Physics.RaycastNonAlloc(origin, toTarget.normalized, occlusionBuffer, distance,
                hitLayers.value, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = occlusionBuffer[i].collider;
                if (c == null || IsOwnCollider(c) || c is CharacterController)
                    continue;
                if (c.GetComponentInParent<FireSimulation>() != null)
                    continue;
                if (playerRoot != null && c.transform.root == playerRoot)
                    continue; // the player's own rig, hands or held items
                return true;
            }
            return false;
        }

        private void RefreshFireTargetLayerMask()
        {
            fireTargetLayerMask = 0;
            FireSimulation[] fires = FindObjectsOfType<FireSimulation>();
            foreach (FireSimulation fire in fires)
            {
                if (fire == null || !fire.gameObject.activeInHierarchy)
                    continue;

                fireTargetLayerMask |= 1 << fire.gameObject.layer;
                Collider[] colliders = fire.GetComponentsInChildren<Collider>(true);
                foreach (Collider fireCollider in colliders)
                    if (fireCollider != null)
                        fireTargetLayerMask |= 1 << fireCollider.gameObject.layer;
            }
        }

        private Vector3 GetSprayDirection()
        {
            if (nozzle == null)
                return Vector3.zero;

            // The nozzle can be adjusted per extinguisher; the plume and the aim check share this direction.
            return (nozzle.rotation * Quaternion.Euler(sprayEffectLocalEulerAngles) * Vector3.up).normalized;
        }

        private ActiveSpraySession GetOrStartSession(FireSimulation fireSimulation, FireType fireType, float time)
        {
            if (activeSessions.TryGetValue(fireSimulation, out ActiveSpraySession session))
                return session;

            session = new ActiveSpraySession
            {
                fire = fireSimulation,
                fireType = fireType,
                extinguisherType = extinguisherTypeTag != null ? extinguisherTypeTag.Type : default,
                startTime = time,
                lastHitTime = time,
                intensityBefore = fireSimulation.Intensity
            };
            activeSessions.Add(fireSimulation, session);
            fireSimulation.Extinguished += OnFireExtinguished;
            return session;
        }

        private void EndSessionsForLostTargets(float time)
        {
            if (activeSessions.Count == 0)
                return;

            List<FireSimulation> endedSessions = null;
            foreach (KeyValuePair<FireSimulation, ActiveSpraySession> pair in activeSessions)
            {
                if (time - pair.Value.lastHitTime <= lostTargetEndDelay)
                    continue;

                if (endedSessions == null)
                    endedSessions = new List<FireSimulation>();
                endedSessions.Add(pair.Key);
            }

            if (endedSessions == null)
                return;

            foreach (FireSimulation fireSimulation in endedSessions)
                EndSession(fireSimulation);
        }

        private void EndAllSessions()
        {
            if (activeSessions.Count == 0)
                return;

            var fireSimulations = new List<FireSimulation>(activeSessions.Keys);
            foreach (FireSimulation fireSimulation in fireSimulations)
                EndSession(fireSimulation);
        }

        private void EndSession(FireSimulation fireSimulation)
        {
            if (!activeSessions.TryGetValue(fireSimulation, out ActiveSpraySession session))
                return;

            activeSessions.Remove(fireSimulation);
            if (fireSimulation != null)
                fireSimulation.Extinguished -= OnFireExtinguished;
            float endTime = Time.timeSinceLevelLoad;
            SpraySessionEnded?.Invoke(new SpraySessionSummary
            {
                sessionId = ++nextSessionId,
                fireType = session.fireType,
                extinguisherType = session.extinguisherType,
                compatibilityResult = session.result,
                hasCompatibilityResult = session.hasResult,
                startTime = session.startTime,
                duration = Mathf.Max(0f, endTime - session.startTime),
                intensityBefore = session.intensityBefore,
                intensityAfter = session.fire != null ? session.fire.Intensity : 0f
            });
        }

        private void OnFireExtinguished(FireSimulation fireSimulation)
        {
            if (fireSimulation != null && fireSimulation.GetComponent<FireTarget>() == null &&
                fireSimulation.GetComponentInParent<ProposalFireDriver>() == null &&
                activeSessions.TryGetValue(fireSimulation, out ActiveSpraySession session))
            {
                // SampleScene contains legacy fire objects without FireTarget. Award
                // the suitable-match score from the spray session when those fires go out.
                int points = session.hasResult && session.result == CompatibilityResult.Extinguish ? 2 : 0;
                TrainingScoreboard.RecordFireScore(
                    fireSimulation.name,
                    points,
                    session.extinguisherType,
                    session.fireType);
            }

            EndSession(fireSimulation);
        }

        private bool IsOwnCollider(Collider candidate)
        {
            Transform candidateTransform = candidate.transform;
            return candidateTransform == transform || candidateTransform.IsChildOf(transform);
        }

        private void ApplyResult(
            FireSimulation fireSimulation,
            FireType fireType,
            ExtinguisherType extinguisherType,
            CompatibilityResult result,
            float deltaTime)
        {
            switch (result)
            {
                case CompatibilityResult.Extinguish:
                    fireSimulation.DecreaseIntensity(extinguishRate * deltaTime);
                    break;
                case CompatibilityResult.Partial:
                    fireSimulation.DecreaseIntensity(partialRate * deltaTime);
                    break;
                case CompatibilityResult.Ineffective:
                    break;
                case CompatibilityResult.Dangerous:
                    fireSimulation.IncreaseIntensity(dangerousIncreaseRate * deltaTime);
                    DangerousUseDetected?.Invoke(fireType, extinguisherType, Time.timeSinceLevelLoad);
                    break;
            }
        }

        private void OnValidate()
        {
            sprayDistance = Mathf.Max(0f, sprayDistance);
            sprayRadius = Mathf.Max(0f, sprayRadius);
            suppressantPerSecond = Mathf.Max(0f, suppressantPerSecond);
            maxSuppressant = Mathf.Max(0f, maxSuppressant);
            extinguishRate = Mathf.Max(0f, extinguishRate);
            partialRate = Mathf.Max(0f, partialRate);
            dangerousIncreaseRate = Mathf.Max(0f, dangerousIncreaseRate);
            lostTargetEndDelay = Mathf.Max(0f, lostTargetEndDelay);
        }

        private void OnDisable()
        {
            SetSpraying(false);
            SetHeld(false);
            EndAllSessions();
        }

        private void UpdateActivityState()
        {
            bool isEffectivelySpraying = IsSpraying;
            if (effectiveSpraying == isEffectivelySpraying) return;

            effectiveSpraying = isEffectivelySpraying;
            Debug.Log($"SprayController '{name}': spraying={effectiveSpraying}, held={isHeld}, pinPulled={pinPulled}, suppressant={remainingSuppressant:0.0}", this);
            SetSprayVisualsActive(effectiveSpraying);
            SprayActivityChanged?.Invoke(this, effectiveSpraying, Time.timeSinceLevelLoad);
        }

        private void SetSprayVisualsActive(bool active)
        {
            if (!enableSprayEffect || nozzle == null)
                return;
            if (!active)
            {
                if (plume != null) plume.Stop(true, ParticleSystemStopBehavior.StopEmitting); // what is in the air drifts on
                return;
            }
            if (plume == null)
                plume = SprayPlume.Create(nozzle, extinguisherTypeTag != null ? extinguisherTypeTag.Type : ExtinguisherType.CarbonDioxide);
            plume.transform.rotation = Quaternion.LookRotation(GetSprayDirection());
            plume.Play(true);
        }
    }
}
