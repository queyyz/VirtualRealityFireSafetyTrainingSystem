using System;
using UnityEngine;
using RuleCore = VRFireSafety.Core;

namespace FireSafetyTraining
{
    /// <summary>
    /// Tunable numbers of the simulation, tied to a rule version so every saved session says which values it
    /// used. Edit Resources/FireSafetyTraining/TrainingRuleSettings.asset after the pilot or the expert review.
    /// </summary>
    [CreateAssetMenu(menuName = "Fire Safety Training/Rule settings")]
    public sealed class TrainingRuleSettings : ScriptableObject
    {
        [Header("Change this whenever a value below changes")]
        public string ruleVersion = RuleCore.ExtinguisherRules.RuleVersion;

        [Header("Fire level (0-100)")]
        public float startLevel = 20f;
        public float growthPerSecond = 1f;
        public float suppressionPerSecond = 8f;
        public float offBaseFactor = 0.5f;
        public float spreadJump = 15f;
        public float halfEffectFactor = 0.5f;
        public float reigniteSeconds = 5f;
        public float agentSeconds = 10f;
        [Tooltip("Height of the aim zone above the floor of the fire, metres")]
        public float baseHeight = 0.3f;

        [Header("Evacuation warning")]
        public float evacuateLevel = 60f;
        public float evacuateAfterSeconds = 60f;

        [Header("Evacuation stages: reference time in seconds, 0 = estimate from the route length")]
        public float referenceE1;
        public float referenceE2;
        public float referenceE3;
        [Tooltip("The fire exit becomes unsafe after this many seconds; 0 = never")]
        public float exitUnsafeAfterSeconds;

        [Header("Stages the fire expert has signed off (F1, E1, ...)")]
        public string[] expertReviewed = new string[0];

        private static TrainingRuleSettings current;

        public static TrainingRuleSettings Current
        {
            get
            {
                if (current == null) current = Resources.Load<TrainingRuleSettings>("FireSafetyTraining/TrainingRuleSettings");
                if (current == null) current = CreateInstance<TrainingRuleSettings>();
                return current;
            }
        }

        public RuleCore.FireModelSettings ToCore()
        {
            return new RuleCore.FireModelSettings
            {
                StartLevel = startLevel,
                GrowthPerSecond = growthPerSecond,
                CorrectSuppressionPerSecond = suppressionPerSecond,
                OffBaseFactor = offBaseFactor,
                SpreadJump = spreadJump,
                HalfEffectFactor = halfEffectFactor,
                ReigniteSeconds = reigniteSeconds,
                AgentSeconds = agentSeconds,
                EvacuateLevel = evacuateLevel,
                EvacuateAfterSeconds = evacuateAfterSeconds
            };
        }

        public float ReferenceFor(string stageId)
        {
            switch (stageId)
            {
                case "E1": return referenceE1;
                case "E2": return referenceE2;
                case "E3": return referenceE3;
                default: return 0f;
            }
        }

        /// <summary>Copies the expert's sign-off into the stage list (FR-01.05).</summary>
        public void ApplyReviews()
        {
            foreach (RuleCore.ScenarioInfo s in RuleCore.ScenarioCatalog.All)
                s.ExpertReviewed = Array.IndexOf(expertReviewed, s.Id) >= 0;
        }
    }
}
