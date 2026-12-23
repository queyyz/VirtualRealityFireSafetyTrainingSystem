using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace VRFireSafety.Core
{
    /// <summary>
    /// CSV export for the evaluator (FR-16, UC-08): UTF-8 with BOM so Excel shows Thai,
    /// empty cells for missing scores, and an atomic write so a failed export never
    /// damages an existing file (TC-26).
    /// </summary>
    public static class CsvExport
    {
        /// <summary>One row per session with the score details, next to the event file of the SDD.</summary>
        public static readonly string[] SessionColumns =
        {
            "session_id", "training_run_id", "participant_id", "scenario_id", "mode", "start_time", "end_time",
            "paused_duration", "status", "stop_reason", "comfort_settings", "component_scores", "applicable_weight",
            "total_score", "critical_error", "outcome", "feedback", "rule_version"
        };

        /// <summary>SDD table 6: one row per event (FR-06.04).</summary>
        public static readonly string[] EventColumns =
        {
            "participant_id", "training_run_id", "session_id", "scenario_id", "mode", "event_id", "timestamp", "event_type",
            "zone_id", "object_id", "step_id", "result", "status", "stop_reason", "total_score", "rule_version"
        };

        public static string Escape(string value)
        {
            if (value == null) return "";
            bool quote = value.IndexOf(',') >= 0 || value.IndexOf('"') >= 0 || value.IndexOf('\n') >= 0 || value.IndexOf('\r') >= 0;
            // Cells starting with these characters can run as formulas in spreadsheet apps.
            if (value.Length > 0 && "=+-@".IndexOf(value[0]) >= 0 && !IsNumber(value))
            {
                value = "'" + value;
            }
            if (!quote) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>A number, or a position "x;y;z": neither can run as a formula.</summary>
        private static bool IsNumber(string value)
        {
            foreach (string part in value.Split(';'))
            {
                double d;
                if (!double.TryParse(part, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out d)) return false;
            }
            return true;
        }

        private static string Num(double d)
        {
            return d.ToString("0.###", CultureInfo.InvariantCulture);
        }

        /// <summary>Not rounded; empty when there is no score.</summary>
        private static string Score(SessionRecord s, double value)
        {
            return s.has_score ? value.ToString("R", CultureInfo.InvariantCulture) : "";
        }

        /// <summary>For example "move_speed=1.5;snap_turn=30;vignette=true;volume=80".</summary>
        private static string Comfort(ComfortSettings c)
        {
            if (c == null) return "";
            return "move_speed=" + Num(c.move_speed) + ";snap_turn=" + c.snap_turn.ToString(CultureInfo.InvariantCulture) +
                   ";vignette=" + (c.vignette ? "true" : "false") + ";volume=" + c.volume.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>For example "assess=20/20;equipment=N/A".</summary>
        public static string Components(IEnumerable<ComponentScore> components)
        {
            var sb = new StringBuilder();
            foreach (var c in components)
            {
                if (sb.Length > 0) sb.Append(';');
                sb.Append(c.component_id).Append('=').Append(c.applicable == 0 ? "N/A" : Num(c.score) + "/" + Num(c.weight));
            }
            return sb.ToString();
        }

        public static string BuildSessionsCsv(IEnumerable<SessionRecord> sessions)
        {
            var sb = new StringBuilder();
            sb.Append(string.Join(",", SessionColumns)).Append("\r\n");
            foreach (var s in sessions)
            {
                string[] row =
                {
                    s.session_id, s.training_run_id, s.participant_id, s.scenario_id, s.mode, s.start_time, s.end_time,
                    Num(s.paused_duration), s.status, s.stop_reason, Comfort(s.comfort_settings), s.has_score ? Components(s.component_scores) : "",
                    Score(s, s.applicable_weight), Score(s, s.total_score), s.critical_error ? "true" : "false", s.outcome,
                    string.Join(" | ", s.feedback.ToArray()), s.rule_version
                };
                AppendRow(sb, row);
            }
            return sb.ToString();
        }

        public static string BuildEventsCsv(IEnumerable<SessionRecord> sessions)
        {
            var sb = new StringBuilder();
            sb.Append(string.Join(",", EventColumns)).Append("\r\n");
            foreach (var s in sessions)
            {
                if (s.events == null) continue;
                foreach (var e in s.events)
                {
                    string[] row =
                    {
                        s.participant_id, s.training_run_id, e.session_id, s.scenario_id, s.mode, e.event_id, Num(e.timestamp), e.event_type,
                        e.zone_id, e.object_id, e.step_id, e.result, s.status, s.stop_reason, Score(s, s.total_score), s.rule_version
                    };
                    AppendRow(sb, row);
                }
            }
            return sb.ToString();
        }

        private static void AppendRow(StringBuilder sb, string[] row)
        {
            for (int i = 0; i < row.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Escape(row[i]));
            }
            sb.Append("\r\n");
        }

        /// <summary>
        /// Write to a temp file, then swap it in. If anything fails the old file is left untouched
        /// and the exception is passed on so the caller can report the failure.
        /// </summary>
        public static void WriteAtomic(string path, string content)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            try
            {
                File.WriteAllText(tmp, content, new UTF8Encoding(true));
                // Read back before reporting success (section 5.3: check the write before saying it worked).
                string check = File.ReadAllText(tmp, Encoding.UTF8);
                if (check != content) throw new IOException("Verification of " + tmp + " failed");
                if (File.Exists(path))
                {
                    File.Replace(tmp, path, null);
                }
                else
                {
                    File.Move(tmp, path);
                }
            }
            finally
            {
                if (File.Exists(tmp))
                {
                    try { File.Delete(tmp); } catch (Exception) { }
                }
            }
        }
    }
}
