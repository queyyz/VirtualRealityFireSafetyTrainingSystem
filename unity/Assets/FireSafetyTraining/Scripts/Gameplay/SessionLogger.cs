using System;
using System.IO;
using UnityEngine;

namespace FireSafetyTraining
{
    public static class SessionLogger
    {
        public static string SaveJson(TrainingSessionLog sessionLog)
        {
            if (sessionLog == null)
                throw new ArgumentNullException(nameof(sessionLog));

            string directory = Path.Combine(Application.persistentDataPath, "TrainingLogs");
            Directory.CreateDirectory(directory);

            string safeSessionId = string.IsNullOrWhiteSpace(sessionLog.sessionId)
                ? DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")
                : sessionLog.sessionId;
            string filePath = Path.Combine(directory, $"Session_{safeSessionId}.json");
            File.WriteAllText(filePath, JsonUtility.ToJson(sessionLog, true));
            return filePath;
        }
    }
}
