using System.Collections.Generic;
using UnityEngine;

namespace FireSafetyTraining
{
    [DisallowMultipleComponent]
    public sealed class PASSProcedureTracker : MonoBehaviour
    {
        private sealed class FirePassState
        {
            public FireSimulation fire;
            public bool aimComplete;
            public float aimDuration;
            public float bestAimAccuracy;
            public bool squeezeComplete;
            public float currentSqueezeDuration;
            public float lastTargetUpdateTime;
            public bool hasLastTargetUpdate;
            public bool sweepLeft;
            public bool sweepRight;
            public bool hasPreviousHitPoint;
            public float previousSidePosition;
            public float minimumSidePosition = float.MaxValue;
            public float maximumSidePosition = float.MinValue;
        }

        [Header("References")]
        [SerializeField] private SprayController sprayController;
        [SerializeField] private ScoreEvaluator scoreEvaluator;
        [SerializeField] private Transform nozzle;
        [SerializeField] private FireScenarioData scenarioData;
        [SerializeField] private FireSimulation[] fireTargets;

        [Header("PASS criteria")]
        [SerializeField, Range(1f, 45f)] private float aimAngleToleranceDegrees = 15f;
        [SerializeField, Min(0f)] private float minimumAimDurationSeconds = 0.25f;
        [SerializeField, Min(0f)] private float minimumSqueezeDurationSeconds = 0.5f;
        [SerializeField, Min(0f)] private float minimumSweepDistanceMeters = 0.5f;
        [SerializeField, Min(0f)] private float minimumSweepStepMeters = 0.05f;

        private readonly Dictionary<FireSimulation, FirePassState> fireStates =
            new Dictionary<FireSimulation, FirePassState>();
        private bool pinPulled;
        private bool sprayActive;

        private void Awake()
        {
            if (fireTargets == null)
                return;

            foreach (FireSimulation fire in fireTargets)
            {
                if (fire != null)
                    GetOrCreateState(fire);
            }
        }

        private void OnEnable()
        {
            if (sprayController == null)
                return;

            pinPulled = sprayController.IsPinPulled;
            sprayActive = sprayController.IsSpraying;
            sprayController.PinPulled += OnPinPulled;
            sprayController.SprayTargetUpdated += OnSprayTargetUpdated;
            sprayController.SprayActivityChanged += OnSprayActivityChanged;
            UpdateScoreEvaluator();
        }

        private void OnDisable()
        {
            if (sprayController != null)
            {
                sprayController.PinPulled -= OnPinPulled;
                sprayController.SprayTargetUpdated -= OnSprayTargetUpdated;
                sprayController.SprayActivityChanged -= OnSprayActivityChanged;
            }
        }

        private void Update()
        {
            if (nozzle == null || !pinPulled || sprayActive)
                return;

            float deltaTime = Time.deltaTime;
            foreach (FirePassState state in fireStates.Values)
            {
                if (state.fire == null || state.aimComplete)
                    continue;

                Vector3 fireBase = GetFireBasePosition(state.fire);
                Vector3 directionToBase = fireBase - nozzle.position;
                if (directionToBase.sqrMagnitude <= Mathf.Epsilon)
                    continue;

                float angle = Vector3.Angle(nozzle.forward, directionToBase);
                if (angle <= aimAngleToleranceDegrees)
                {
                    state.aimDuration += deltaTime;
                    float normalizedAccuracy = Mathf.Clamp01(1f - angle / aimAngleToleranceDegrees);
                    state.bestAimAccuracy = Mathf.Max(state.bestAimAccuracy, normalizedAccuracy);
                    if (state.aimDuration >= minimumAimDurationSeconds)
                        state.aimComplete = true;
                }
                else
                {
                    state.aimDuration = 0f;
                }
            }

            UpdateScoreEvaluator();
        }

        private void OnPinPulled(SprayController controller, float time)
        {
            pinPulled = true;
            UpdateScoreEvaluator();
        }

        private void OnSprayActivityChanged(SprayController controller, bool spraying, float time)
        {
            sprayActive = spraying;
            if (!spraying)
            {
                foreach (FirePassState state in fireStates.Values)
                {
                    state.currentSqueezeDuration = 0f;
                    state.hasLastTargetUpdate = false;
                    state.hasPreviousHitPoint = false;
                }
            }

            UpdateScoreEvaluator();
        }

        private void OnSprayTargetUpdated(SprayController.SprayTargetUpdate targetUpdate)
        {
            if (!targetUpdate.hasTarget || targetUpdate.fireSimulation == null)
            {
                ResetTargetContinuity();
                return;
            }

            FirePassState state = GetOrCreateState(targetUpdate.fireSimulation);
            if (sprayActive)
            {
                if (state.hasLastTargetUpdate)
                    state.currentSqueezeDuration += Mathf.Max(0f, targetUpdate.time - state.lastTargetUpdateTime);
                state.lastTargetUpdateTime = targetUpdate.time;
                state.hasLastTargetUpdate = true;

                if (state.currentSqueezeDuration >= minimumSqueezeDurationSeconds)
                    state.squeezeComplete = true;

                UpdateSweep(state, targetUpdate);
            }

            UpdateScoreEvaluator();
        }

        private void ResetTargetContinuity()
        {
            foreach (FirePassState state in fireStates.Values)
            {
                state.currentSqueezeDuration = 0f;
                state.hasLastTargetUpdate = false;
                state.hasPreviousHitPoint = false;
            }
        }

        private void UpdateSweep(FirePassState state, SprayController.SprayTargetUpdate targetUpdate)
        {
            Vector3 fireBase = GetFireBasePosition(state.fire);
            Vector3 directionToNozzle = targetUpdate.nozzlePosition - fireBase;
            Vector3 sideAxis = Vector3.Cross(Vector3.up, directionToNozzle.normalized);
            if (sideAxis.sqrMagnitude <= Mathf.Epsilon)
                sideAxis = state.fire.transform.right;
            else
                sideAxis.Normalize();

            float sidePosition = Vector3.Dot(targetUpdate.hitPoint - fireBase, sideAxis);
            state.minimumSidePosition = Mathf.Min(state.minimumSidePosition, sidePosition);
            state.maximumSidePosition = Mathf.Max(state.maximumSidePosition, sidePosition);

            if (state.hasPreviousHitPoint)
            {
                float movement = sidePosition - state.previousSidePosition;
                if (movement >= minimumSweepStepMeters)
                    state.sweepRight = true;
                else if (movement <= -minimumSweepStepMeters)
                    state.sweepLeft = true;
            }

            state.previousSidePosition = sidePosition;
            state.hasPreviousHitPoint = true;
        }

        private Vector3 GetFireBasePosition(FireSimulation fire)
        {
            if (scenarioData == null)
                return fire.transform.position;

            return fire.transform.TransformPoint(scenarioData.FireBaseLocalPosition);
        }

        private FirePassState GetOrCreateState(FireSimulation fire)
        {
            if (!fireStates.TryGetValue(fire, out FirePassState state))
            {
                state = new FirePassState { fire = fire };
                fireStates.Add(fire, state);
            }

            return state;
        }

        private void UpdateScoreEvaluator()
        {
            if (scoreEvaluator == null)
                return;

            bool allStepsComplete = pinPulled && fireStates.Count > 0;
            float totalAimAccuracy = 0f;

            foreach (FirePassState state in fireStates.Values)
            {
                bool sweepComplete = state.sweepLeft && state.sweepRight &&
                                     state.maximumSidePosition - state.minimumSidePosition >= minimumSweepDistanceMeters;
                if (!state.aimComplete || !state.squeezeComplete || !sweepComplete)
                    allStepsComplete = false;

                totalAimAccuracy += state.bestAimAccuracy;
            }

            scoreEvaluator.SetPassProcedureComplete(allStepsComplete);
            float normalizedAimAccuracy = fireStates.Count > 0 ? totalAimAccuracy / fireStates.Count : 0f;
            scoreEvaluator.SetAimAccuracy(normalizedAimAccuracy);
        }

        private void OnValidate()
        {
            aimAngleToleranceDegrees = Mathf.Clamp(aimAngleToleranceDegrees, 1f, 45f);
            minimumAimDurationSeconds = Mathf.Max(0f, minimumAimDurationSeconds);
            minimumSqueezeDurationSeconds = Mathf.Max(0f, minimumSqueezeDurationSeconds);
            minimumSweepDistanceMeters = Mathf.Max(0f, minimumSweepDistanceMeters);
            minimumSweepStepMeters = Mathf.Max(0f, minimumSweepStepMeters);
        }
    }
}
