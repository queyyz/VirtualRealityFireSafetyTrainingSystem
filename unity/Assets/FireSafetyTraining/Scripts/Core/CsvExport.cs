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
        public static readonly string[] SessionColumns =
        {
            "session_id", "training_run_id", "participant_id", "scenario_id", "mode", "start_time", "end_time",
            "paused_duration", "status", "stop_reason", "comfort_settings", "component_scores", "applicable_weight",
            "total_score", "critical_error", "outcome", "feedback", "rule_version"
        };

        public static readonly string[] EventColumns =
        {
            "event_id", "session_id", "timestamp", "wall_time", "event_type", "zone_id", "object_id", "step_id", "result",
            "participant_id", "training_run_id", "status", "total_score", "rule_version"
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

        private static bool IsNumber(string value)
        {
            double d;
            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out d);
        }

        private static string Num(double d)
        {
            return d.ToString("0.###", CultureInfo.InvariantCulture);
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
                    Num(s.paused_duration), s.status, s.stop_reason, s.comfort_settings, s.component_scores, s.applicable_weight,
                    s.total_score, s.critical_error ? "true" : "false", s.outcome, s.feedback, s.rule_version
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
                        e.event_id, e.session_id, Num(e.timestamp), e.wall_time, e.event_type, e.zone_id, e.object_id, e.step_id, e.result,
                        s.participant_id, s.training_run_id, s.status, s.total_score, s.rule_version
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
