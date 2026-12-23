using System;
using System.Collections.Generic;
using System.Globalization;

namespace VRFireSafety.Core
{
    /// <summary>BehaviorEvent from the data dictionary (section 5.2). Public fields so Unity's JsonUtility can save it.</summary>
    [Serializable]
    public sealed class BehaviorEvent
    {
        public string event_id;
        public string session_id;
        /// <summary>Seconds since the session started, pauses excluded.</summary>
        public double timestamp;
        public string wall_time;
        public string event_type;
        public string zone_id;
        public string object_id;
        public string step_id;
        public string result;
    }

    /// <summary>Session + Score from the data dictionary (section 5.2), flattened for saving and CSV.</summary>
    [Serializable]
    public sealed class SessionRecord
    {
        public string session_id;
        public string training_run_id;
        public string participant_id;
        public string scenario_id;
        public string mode;
        public string start_time;
        public string end_time;
        public double paused_duration;
        public string status;
        public string stop_reason;
        public string comfort_settings;
        public string component_scores;
        public string applicable_weight;
        /// <summary>Empty when there is no score (L0, aborted, incomplete).</summary>
        public string total_score;
        public bool critical_error;
        public string outcome;
        public string feedback;
        public string rule_version;
        public List<BehaviorEvent> events = new List<BehaviorEvent>();
    }

    /// <summary>Records the key events of one session (RULE-06, FR-08).</summary>
    public sealed class BehaviorLog
    {
        private readonly string sessionId;
        private readonly List<BehaviorEvent> events;
        private int counter;

        /// <summary>Called right after an event is added, e.g. to write it to disk at once (FR-05.06).</summary>
        public Action<BehaviorEvent> Added;

        public BehaviorLog(string sessionId, List<BehaviorEvent> target)
        {
            this.sessionId = sessionId;
            events = target ?? new List<BehaviorEvent>();
        }

        public List<BehaviorEvent> Events { get { return events; } }

        public BehaviorEvent Add(double simTime, string eventType, string zoneId, string objectId, string stepId, string result)
        {
            counter++;
            var e = new BehaviorEvent
            {
                event_id = sessionId + "-" + counter.ToString("D4", CultureInfo.InvariantCulture),
                session_id = sessionId,
                timestamp = Math.Round(simTime, 3),
                wall_time = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz", CultureInfo.InvariantCulture),
                event_type = eventType ?? "",
                zone_id = zoneId ?? "",
                object_id = objectId ?? "",
                step_id = stepId ?? "",
                result = result ?? ""
            };
            events.Add(e);
            if (Added != null) Added(e);
            return e;
        }
    }

    public static class Ids
    {
        public static string NewSessionId() { return "S-" + Short(); }
        public static string NewRunId() { return "R-" + Short(); }

        private static string Short()
        {
            return DateTime.Now.ToString("yyMMddHHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
        }

        public static string Now()
        {
            return DateTime.Now.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);
        }
    }
}
