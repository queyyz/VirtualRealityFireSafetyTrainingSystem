using System;
using System.Collections.Generic;

namespace FireSafetyTraining
{
    [Serializable]
    public sealed class TrainingEventRecord
    {
        public string eventType;
        public int sprayAttemptId;
        public float startTime;
        public float lastTime;
        public int hitSampleCount;
        public ExtinguisherType extinguisherType;
        public FireType fireType;
        public CompatibilityResult compatibilityResult;
        public bool hasFireResult;
        public bool countedAsMistake;
    }

    [Serializable]
    public sealed class TrainingSessionLog
    {
        public string sessionId;
        public string scenarioId;
        public string startedAtUtc;
        public float elapsedSeconds;
        public int wrongSprayCount;
        public int finalScore;
        public int maxScore;
        public string grade;
        public List<TrainingEventRecord> events = new List<TrainingEventRecord>();
    }

    [Serializable]
    public sealed class SessionSummary
    {
        public string scenarioId;
        public int extinguisherChoicePoints;
        public int passProcedurePoints;
        public int safeDistancePoints;
        public int aimAccuracyPoints;
        public int completionTimePoints;
        public int penaltyPoints;
        public int score;
        public int maxScore;
        public string grade;
        public float elapsedSeconds;
        public int wrongSprayCount;
        public List<TrainingEventRecord> events = new List<TrainingEventRecord>();
    }
}
