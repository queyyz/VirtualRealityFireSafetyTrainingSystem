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

    /// <summary>The comfort settings the session was played with (FR-05.03).</summary>
    [Serializable]
    public sealed class ComfortSettings
    {
        public double move_speed;
        public int snap_turn;
        public bool vignette;
        public int volume;
    }

    /// <summary>One of the five components of a score. No applicable items = N/A; the score is then 0 and must not be read.</summary>
    [Serializable]
    public sealed class ComponentScore
    {
        public string component_id;
        public double weight;
        public int passed;
        public int applicable;
        public double score;
    }

    /// <summary>
    /// Session + Score from the data dictionary (section 5.2), flattened for saving and CSV. Unity's JsonUtility cannot
    /// write null: an empty text stands for "no value", and the score fields only count when has_score is true.
    /// </summary>
    [Serializable]
    public sealed class SessionRecord
    {
        public string session_id;
        public string training_run_id;
        public string participant_id;
        public string scenario_id;
        /// <summary>training or evaluation.</summary>
        public string mode;
        public string start_time;
        public string end_time;
        public double paused_duration;
        /// <summary>lesson_completed, passed, needs_practice, safety_terminated, aborted or incomplete.</summary>
        public string status;
        /// <summary>Only for an aborted session: discomfort, not_willing, device_problem or unspecified (FR-05.05).</summary>
        public string stop_reason;
        public ComfortSettings comfort_settings = new ComfortSettings();
        /// <summary>False when there is no score (L0, aborted, incomplete).</summary>
        public bool has_score;
        public List<ComponentScore> component_scores = new List<ComponentScore>();
        public double applicable_weight;
        /// <summary>Not rounded, so the pass mark of 80 can be checked again from the file (FR-04.04).</summary>
        public double total_score;
        public bool critical_error;
        /// <summary>Same as status for a scored session, otherwise empty.</summary>
        public string outcome;
        public List<string> feedback = new List<string>();
        public string rule_version;
        public List<BehaviorEvent> events = new List<BehaviorEvent>();
    }

    /// <summary>Records the key events of one session (RULE-06, FR-08).</summary>
    public sealed class BehaviorLog
    {
        /// <summary>Every event type the game may log (FR-04.01). A reader treats any other type as a damaged file (SDD table 5).</summary>
        public static readonly string[] EventTypes =
        {
            "session_started", "session_paused", "session_resumed", "session_aborted", "session_ended",
            "topic_viewed", "zone_entered", "zone_exited", "path_point", "turned", "door_opened", "door_closed",
            "alarm_pressed", "object_used", "fire_door_after_exit", "hint",
            "fire_looked_at", "ext_picked", "ext_confirmed", "ext_corrected", "pass_step", "spray_started", "spray_stopped",
            "fire_spread", "fire_reignited", "fire_out", "evacuate_chosen", "assembly_reached",
            "warning", "warning_response", "violation", "critical_error"
        };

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
