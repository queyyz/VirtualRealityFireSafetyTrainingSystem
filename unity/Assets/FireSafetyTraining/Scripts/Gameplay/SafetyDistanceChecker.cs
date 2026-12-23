using UnityEngine;

namespace FireSafetyTraining
{
    [DisallowMultipleComponent]
    public sealed class SafetyDistanceChecker : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SprayController sprayController;
        [SerializeField] private ScoreEvaluator scoreEvaluator;
        [SerializeField] private Transform xrCamera;
        [SerializeField] private FireScenarioData scenarioData;

        [Header("Safety distance")]
        [SerializeField, Min(0f)] private float defaultSafeDistanceMeters = 1.5f;

        private bool hasDistanceViolation;
        private string observedSessionId;

        private void OnEnable()
        {
            hasDistanceViolation = false;
            observedSessionId = scoreEvaluator != null && scoreEvaluator.SessionLog != null
                ? scoreEvaluator.SessionLog.sessionId
                : null;

            if (sprayController != null)
                sprayController.SprayTargetUpdated += OnSprayTargetUpdated;
        }

        private void OnDisable()
        {
            if (sprayController != null)
                sprayController.SprayTargetUpdated -= OnSprayTargetUpdated;
        }

        private void Update()
        {
            ResetViolationForNewSession();
        }

        private void OnSprayTargetUpdated(SprayController.SprayTargetUpdate targetUpdate)
        {
            ResetViolationForNewSession();

            if (!targetUpdate.hasTarget || targetUpdate.fireSimulation == null || xrCamera == null)
                return;

            float safeDistance = scenarioData != null
                ? scenarioData.SafeDistanceMeters
                : defaultSafeDistanceMeters;

            float distance = Vector3.Distance(xrCamera.position, targetUpdate.fireSimulation.transform.position);
            if (distance < safeDistance)
                hasDistanceViolation = true;

            if (scoreEvaluator != null)
                scoreEvaluator.SetSafeDistanceMaintained(!hasDistanceViolation);
        }

        private void ResetViolationForNewSession()
        {
            if (scoreEvaluator == null || scoreEvaluator.SessionLog == null)
                return;

            string currentSessionId = scoreEvaluator.SessionLog.sessionId;
            if (currentSessionId == observedSessionId)
                return;

            observedSessionId = currentSessionId;
            hasDistanceViolation = false;
        }

        private void OnValidate()
        {
            defaultSafeDistanceMeters = Mathf.Max(0f, defaultSafeDistanceMeters);
        }
    }
}
