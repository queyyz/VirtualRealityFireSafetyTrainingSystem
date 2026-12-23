using System;
using UnityEngine;

namespace FireSafetyTraining
{
    /// <summary>One scoreable fire. Put the imported fire VFX below this object.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FireSimulation), typeof(FireTypeTag), typeof(Collider))]
    public sealed class FireTarget : MonoBehaviour
    {
        [SerializeField] private ExtinguisherType bestExtinguisher;
        [SerializeField] private GameObject fireVisual;
        [SerializeField] private int exactMatchPoints = 5;
        [SerializeField] private int suitableMatchPoints = 2;

        private FireSimulation simulation;
        private ExtinguisherType lastExtinguisher;
        private bool hasSpray;
        private bool scoreRecorded;
        private bool reportedWrongUse;

        public static event Action<FireTarget, int, ExtinguisherType, FireType> Scored;
        public FireType Type => GetComponent<FireTypeTag>().Type;
        public ExtinguisherType BestExtinguisher => bestExtinguisher;
        public bool HasVisual => fireVisual != null;
        public GameObject Visual => fireVisual;

        public void Configure(ExtinguisherType preferredExtinguisher, GameObject visual)
        {
            bestExtinguisher = preferredExtinguisher;
            if (visual != null)
                fireVisual = visual;
        }

        private void Awake()
        {
            simulation = GetComponent<FireSimulation>();
            if (fireVisual == null && transform.childCount > 0)
                fireVisual = transform.GetChild(0).gameObject;
        }

        private void OnEnable()
        {
            if (simulation == null) simulation = GetComponent<FireSimulation>();
            simulation.Extinguished += HandleExtinguished;
        }

        private void OnDisable()
        {
            if (simulation != null) simulation.Extinguished -= HandleExtinguished;
        }

        public void RecordSpray(ExtinguisherType type)
        {
            lastExtinguisher = type;
            hasSpray = true;
            bool suitable = CompatibilityEvaluator.TryEvaluate(null, Type, type, out CompatibilityResult result) &&
                            result == CompatibilityResult.Extinguish;
            if (!suitable && !reportedWrongUse)
            {
                reportedWrongUse = true;
                PublishScore(0, type);
            }
            else if (suitable)
            {
                reportedWrongUse = false;
            }
        }

        public void RestoreAfterRelight()
        {
            if (fireVisual != null)
                fireVisual.SetActive(true);

            hasSpray = false;
            scoreRecorded = false;
            reportedWrongUse = false;
        }

        private void HandleExtinguished(FireSimulation fire)
        {
            if (scoreRecorded) return;
            scoreRecorded = true;
            if (fireVisual != null) fireVisual.SetActive(false);
            ExtinguisherType exactMatch = bestExtinguisher;
            int points = 0;
            if (hasSpray && lastExtinguisher == exactMatch)
                points = exactMatchPoints;
            else if (hasSpray && CompatibilityEvaluator.TryEvaluate(null, Type, lastExtinguisher, out CompatibilityResult result) &&
                     result == CompatibilityResult.Extinguish)
                points = suitableMatchPoints;
            PublishScore(points, lastExtinguisher);
        }

        private void PublishScore(int points, ExtinguisherType extinguisherType)
        {
            // A fire run by the proposal's training stage is scored with RULE-07 by ProposalTrainingSession;
            // adding free-play points here would leak into the sandbox total.
            ProposalFireDriver proposalDriver = GetComponentInParent<ProposalFireDriver>();
            if (proposalDriver != null && proposalDriver.enabled)
                return;

            // Keep the event available for other listeners, and update the HUD directly
            // so scoring does not depend on event subscription/scene bootstrap timing.
            Scored?.Invoke(this, points, extinguisherType, Type);
            TrainingScoreboard.RecordTargetScore(this, points, extinguisherType, Type);
        }

    }
}
