using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireSafetyTraining
{
    [DisallowMultipleComponent]
    public sealed class ScoreEvaluator : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private ScoreSettings scoreSettings;
        [SerializeField] private FireScenarioData scenario;
        [SerializeField] private CompatibilityDatabase compatibilityDatabase;
        [SerializeField] private SprayController[] sprayControllers;

        [Header("Scoring rules")]
        [SerializeField, Min(0f)] private float completionTimeLimitSeconds = 180f;
        [SerializeField, Range(0, 100)] private int gradeAThreshold = 90;
        [SerializeField, Range(0, 100)] private int gradeBThreshold = 80;
        [SerializeField, Range(0, 100)] private int gradeCThreshold = 70;
        [SerializeField, Range(0, 100)] private int gradeDThreshold = 60;
        [SerializeField] private bool startSessionOnEnable = true;

        private readonly Dictionary<SprayController, Action<SprayController.SpraySessionSummary>> spraySessionHandlers =
            new Dictionary<SprayController, Action<SprayController.SpraySessionSummary>>();

        private TrainingSessionLog sessionLog;
        private float sessionStartTime;
        private int accumulatedPenaltyPoints;
        private bool isSessionActive;
        private bool hasSelectedExtinguisher;
        private ExtinguisherType firstSelectedExtinguisher;
        private bool passProcedureComplete;
        private bool safeDistanceMaintained;
        private float aimAccuracy;

        public TrainingSessionLog SessionLog => sessionLog;
        public bool IsSessionActive => isSessionActive;

        private void OnEnable()
        {
            SubscribeToSprayControllers();
            if (startSessionOnEnable)
                StartSession();
        }

        private void OnDisable()
        {
            UnsubscribeFromSprayControllers();
        }

        public void StartSession()
        {
            sessionStartTime = Time.timeSinceLevelLoad;
            accumulatedPenaltyPoints = 0;
            hasSelectedExtinguisher = false;
            firstSelectedExtinguisher = default;
            passProcedureComplete = false;
            safeDistanceMaintained = false;
            aimAccuracy = 0f;

            sessionLog = new TrainingSessionLog
            {
                sessionId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff"),
                scenarioId = scenario != null ? scenario.ScenarioId : string.Empty,
                startedAtUtc = DateTime.UtcNow.ToString("o")
            };
            isSessionActive = true;
        }

        public SessionSummary EndSession()
        {
            if (sessionLog == null)
                StartSession();

            if (isSessionActive)
            {
                sessionLog.elapsedSeconds = Mathf.Max(0f, Time.timeSinceLevelLoad - sessionStartTime);
                foreach (SprayController controller in spraySessionHandlers.Keys)
                {
                    if (controller != null)
                        controller.SetSpraying(false);
                }
            }
            isSessionActive = false;
            SessionSummary summary = BuildSummary();
            sessionLog.elapsedSeconds = summary.elapsedSeconds;
            sessionLog.wrongSprayCount = summary.wrongSprayCount;
            sessionLog.finalScore = summary.score;
            sessionLog.maxScore = summary.maxScore;
            sessionLog.grade = summary.grade;
            return summary;
        }

        public SessionSummary GetSummary()
        {
            return BuildSummary();
        }

        public string SaveSessionLog()
        {
            if (isSessionActive || sessionLog == null)
                EndSession();

            return SessionLogger.SaveJson(sessionLog);
        }

        public void SetPassProcedureComplete(bool complete)
        {
            passProcedureComplete = complete;
        }

        public void SetSafeDistanceMaintained(bool maintained)
        {
            safeDistanceMaintained = maintained;
        }

        public void SetAimAccuracy(float normalizedAccuracy)
        {
            aimAccuracy = Mathf.Clamp01(normalizedAccuracy);
        }

        private void SubscribeToSprayControllers()
        {
            if (sprayControllers == null) return;

            foreach (SprayController controller in sprayControllers)
            {
                if (controller == null || spraySessionHandlers.ContainsKey(controller)) continue;

                Action<SprayController.SpraySessionSummary> sessionHandler = RecordSpraySession;
                spraySessionHandlers.Add(controller, sessionHandler);
                controller.SpraySessionEnded += sessionHandler;
                controller.HeldStateChanged += OnHeldStateChanged;
            }
        }

        private void UnsubscribeFromSprayControllers()
        {
            foreach (KeyValuePair<SprayController, Action<SprayController.SpraySessionSummary>> pair in spraySessionHandlers)
            {
                if (pair.Key == null) continue;
                pair.Key.SpraySessionEnded -= pair.Value;
                pair.Key.HeldStateChanged -= OnHeldStateChanged;
            }

            spraySessionHandlers.Clear();
        }

        private void OnHeldStateChanged(SprayController controller, ExtinguisherType extinguisherType, bool held, float time)
        {
            if (!isSessionActive) return;

            AddEvent(new TrainingEventRecord
            {
                eventType = held ? "ExtinguisherSelected" : "ExtinguisherReleased",
                startTime = time,
                lastTime = time,
                extinguisherType = extinguisherType
            });

            if (held && !hasSelectedExtinguisher)
            {
                hasSelectedExtinguisher = true;
                firstSelectedExtinguisher = extinguisherType;
            }
        }

        private void RecordSpraySession(SprayController.SpraySessionSummary spraySession)
        {
            if (!isSessionActive || sessionLog == null || spraySession == null || !spraySession.hasCompatibilityResult)
                return;

            bool isMistake = spraySession.compatibilityResult == CompatibilityResult.Ineffective ||
                             spraySession.compatibilityResult == CompatibilityResult.Dangerous;
            AddEvent(new TrainingEventRecord
            {
                eventType = "SpraySessionEnded",
                sprayAttemptId = spraySession.sessionId,
                startTime = spraySession.startTime,
                lastTime = spraySession.startTime + spraySession.duration,
                extinguisherType = spraySession.extinguisherType,
                fireType = spraySession.fireType,
                compatibilityResult = spraySession.compatibilityResult,
                hasFireResult = true,
                countedAsMistake = isMistake
            });

            if (!isMistake)
                return;

            sessionLog.wrongSprayCount++;
            int outcomePenalty = spraySession.compatibilityResult == CompatibilityResult.Dangerous
                ? scoreSettings != null ? scoreSettings.dangerousPenalty : 0
                : scoreSettings != null ? scoreSettings.ineffectivePenalty : 0;
            accumulatedPenaltyPoints += outcomePenalty + (scoreSettings != null ? scoreSettings.mistakePenalty : 0);
        }

        private SessionSummary BuildSummary()
        {
            float elapsed = sessionLog == null
                ? 0f
                : isSessionActive
                    ? Mathf.Max(0f, Time.timeSinceLevelLoad - sessionStartTime)
                    : sessionLog.elapsedSeconds;

            int choicePoints = CalculateChoicePoints();
            int passPoints = scoreSettings != null && passProcedureComplete ? scoreSettings.passProcedure : 0;
            int distancePoints = scoreSettings != null && safeDistanceMaintained ? scoreSettings.safeDistance : 0;
            int aimPoints = scoreSettings != null ? Mathf.RoundToInt(scoreSettings.aimAccuracy * aimAccuracy) : 0;
            int timePoints = CalculateTimePoints(elapsed);
            int maxPoints = scoreSettings != null
                ? Mathf.Max(0, scoreSettings.extinguisherChoice) + Mathf.Max(0, scoreSettings.passProcedure) +
                  Mathf.Max(0, scoreSettings.safeDistance) + Mathf.Max(0, scoreSettings.aimAccuracy) +
                  Mathf.Max(0, scoreSettings.completionTime)
                : 0;
            int basePoints = choicePoints + passPoints + distancePoints + aimPoints + timePoints;
            int finalScore = Mathf.Clamp(basePoints - accumulatedPenaltyPoints, 0, maxPoints);
            string grade = GetGrade(finalScore, maxPoints);

            return new SessionSummary
            {
                scenarioId = scenario != null ? scenario.ScenarioId : string.Empty,
                extinguisherChoicePoints = choicePoints,
                passProcedurePoints = passPoints,
                safeDistancePoints = distancePoints,
                aimAccuracyPoints = aimPoints,
                completionTimePoints = timePoints,
                penaltyPoints = accumulatedPenaltyPoints,
                score = finalScore,
                maxScore = maxPoints,
                grade = grade,
                elapsedSeconds = elapsed,
                wrongSprayCount = sessionLog != null ? sessionLog.wrongSprayCount : 0,
                events = sessionLog != null ? new List<TrainingEventRecord>(sessionLog.events) : new List<TrainingEventRecord>()
            };
        }

        private int CalculateChoicePoints()
        {
            if (scoreSettings == null || scenario == null || compatibilityDatabase == null || !hasSelectedExtinguisher)
                return 0;

            if (!CompatibilityEvaluator.TryEvaluate(compatibilityDatabase, scenario.FireType, firstSelectedExtinguisher, out CompatibilityResult result))
                return 0;

            switch (result)
            {
                case CompatibilityResult.Extinguish:
                    return scoreSettings.extinguisherChoice;
                case CompatibilityResult.Partial:
                    return Mathf.RoundToInt(scoreSettings.extinguisherChoice * 0.5f);
                default:
                    return 0;
            }
        }

        private int CalculateTimePoints(float elapsedSeconds)
        {
            if (scoreSettings == null || completionTimeLimitSeconds <= 0f)
                return 0;

            float remainingFraction = Mathf.Clamp01(1f - elapsedSeconds / completionTimeLimitSeconds);
            return Mathf.RoundToInt(scoreSettings.completionTime * remainingFraction);
        }

        private string GetGrade(int score, int maxScore)
        {
            float percentage = maxScore > 0 ? score * 100f / maxScore : 0f;
            if (percentage >= gradeAThreshold) return "A";
            if (percentage >= gradeBThreshold) return "B";
            if (percentage >= gradeCThreshold) return "C";
            if (percentage >= gradeDThreshold) return "D";
            return "F";
        }

        private void AddEvent(TrainingEventRecord record)
        {
            if (sessionLog != null)
                sessionLog.events.Add(record);
        }

        private void OnValidate()
        {
            completionTimeLimitSeconds = Mathf.Max(0f, completionTimeLimitSeconds);
        }
    }
}
