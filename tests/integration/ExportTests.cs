using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using NUnit.Framework;
using VRFireSafety.Core;

namespace VRFireSafety.Integration
{
    /// <summary>IT-04: records of the whole test database → CSV files → read back (TC-12, TC-17, TC-20, TC-22, TC-26).</summary>
    public class ExportTests
    {
        private List<SessionRecord> records;
        private string folder;

        [OneTimeSetUp]
        public void Load()
        {
            folder = Path.Combine(Path.GetTempPath(), "vrfs-csv-" + Guid.NewGuid().ToString("N"));
            records = TestData.SessionIds.Select(id =>
            {
                var s = TestData.Json("sessions", id, "session.json");
                var score = TestData.Score(id);
                return new SessionRecord
                {
                    session_id = id, training_run_id = (string)s["training_run_id"], participant_id = (string)s["participant_id"],
                    scenario_id = (string)s["scenario_id"], mode = (string)s["mode"], start_time = (string)s["start_time"], end_time = (string)s["end_time"],
                    paused_duration = s["paused_duration"].GetValue<double>(), status = (string)s["status"], stop_reason = (string)s["stop_reason"],
                    has_score = score != null, total_score = score == null ? 0 : score["total_score"].GetValue<double>(),
                    critical_error = score != null && (bool)score["critical_error"], feedback = score == null ? new List<string>() : score["feedback"].AsArray().Select(f => (string)f).ToList(),
                    rule_version = (string)s["rule_version"],
                    events = TestData.Events(id).Select(e => new BehaviorEvent
                    {
                        event_id = (string)e["event_id"], session_id = (string)e["session_id"], timestamp = e["timestamp"].GetValue<double>(), wall_time = (string)e["wall_time"],
                        event_type = (string)e["event_type"], zone_id = (string)e["zone_id"], object_id = (string)e["object_id"], step_id = (string)e["step_id"], result = (string)e["result"]
                    }).ToList()
                };
            }).ToList();
            CsvExport.WriteAtomic(Path.Combine(folder, "sessions.csv"), CsvExport.BuildSessionsCsv(records));
            CsvExport.WriteAtomic(Path.Combine(folder, "events.csv"), CsvExport.BuildEventsCsv(records));
        }

        [OneTimeTearDown]
        public void Clean() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

        /// <summary>A small RFC 4180 reader, written for the test so that the export is not checked with its own code.</summary>
        private static List<Dictionary<string, string>> Read(string file)
        {
            string text = File.ReadAllText(file, Encoding.UTF8);
            var rows = new List<List<string>> { new List<string>() };
            var cell = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (quoted)
                {
                    if (ch != '"') cell.Append(ch);
                    else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else quoted = false;
                }
                else if (ch == '"') quoted = true;
                else if (ch == ',' || ch == '\n')
                {
                    rows[rows.Count - 1].Add(cell.ToString());
                    cell.Clear();
                    if (ch == '\n') rows.Add(new List<string>());
                }
                else if (ch != '\r') cell.Append(ch);
            }
            rows.RemoveAt(rows.Count - 1);
            Assert.That(rows.Select(r => r.Count).Distinct().Count(), Is.EqualTo(1), "every row has the same number of cells");
            return rows.Skip(1).Select(r => rows[0].Zip(r, (k, v) => new { k, v }).ToDictionary(x => x.k, x => x.v)).ToList();
        }

        private List<Dictionary<string, string>> Sessions { get { return Read(Path.Combine(folder, "sessions.csv")); } }
        private List<Dictionary<string, string>> Events { get { return Read(Path.Combine(folder, "events.csv")); } }

        [TestCase(TestName = "IT-04-01 (TC-17) one row per session and per event")]
        public void RowsMatchTheDatabase()
        {
            var manifest = TestData.Json("manifest.json");
            Assert.That(Sessions, Has.Count.EqualTo((int)manifest["sessions"]));
            Assert.That(Events, Has.Count.EqualTo((int)manifest["events"]));
            Assert.That(Events.Select(e => e["event_id"]), Is.EqualTo(records.SelectMany(r => r.events).Select(e => e.event_id)));
        }

        [TestCase(TestName = "IT-04-02 (TC-17) text with commas, quotes and Thai survives")]
        public void TextSurvives()
        {
            Assert.That(records.Any(r => r.feedback.Any(f => f.Contains(",")) && r.feedback.Any(f => f.Contains("\""))), Is.True, "the test data has such text");
            Assert.That(Sessions.Select(s => s["feedback"]), Is.EqualTo(records.Select(r => string.Join(" | ", r.feedback))));
        }

        [TestCase(TestName = "IT-04-03 (TC-17) only sessions without a score have an empty score")]
        public void EmptyScores()
        {
            foreach (var s in Sessions)
                Assert.That(s["total_score"] == "", Is.EqualTo(new[] { "lesson_completed", "aborted", "incomplete" }.Contains(s["status"])), s["session_id"]);
        }

        [TestCase(TestName = "IT-04-04 (TC-12, TC-22) repeated participant keeps both runs")]
        public void RepeatedParticipant()
        {
            Assert.That(Sessions.Where(s => s["participant_id"] == "P07").Select(s => s["training_run_id"]).Distinct().Count(), Is.EqualTo(2));
        }

        [TestCase(TestName = "IT-04-05 (TC-23) linked stages share the training run")]
        public void LinkedStages()
        {
            var run = Sessions.ToDictionary(s => s["session_id"], s => s["training_run_id"]);
            var linked = TestData.Cases.Where(c => c["linked_session_id"] != null).ToList();
            Assert.That(linked, Has.Count.EqualTo(8));
            foreach (var c in linked) Assert.That(run[(string)c["linked_session_id"]], Is.EqualTo(run[(string)c["session_id"]]), (string)c["id"]);
        }

        [TestCase(TestName = "IT-04-06 (TC-20) files hold codes only")]
        public void NoPersonalData()
        {
            Assert.That(Sessions.Select(s => s["participant_id"]).Distinct(), Is.All.Match("^(|SYN-[0-9]{2}|P07)$"));
        }

        [TestCase(TestName = "IT-04-07 (TC-26) a failed export keeps the old file")]
        public void FailedExport_KeepsTheOldFile()
        {
            string path = Path.Combine(folder, "sessions.csv");
            byte[] before = File.ReadAllBytes(path);
            string blocker = path + ".tmp";
            Directory.CreateDirectory(blocker); // the temporary file cannot be created, on every system
            try { Assert.That(() => CsvExport.WriteAtomic(path, "x"), Throws.InstanceOf<Exception>()); }
            finally { Directory.Delete(blocker); }
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
        }

        /// <summary>SDD 1.0 table 6: one row per event with these columns (FR-06.04).</summary>
        private static readonly string[] SddColumns =
        {
            "participant_id", "training_run_id", "session_id", "scenario_id", "mode", "event_id", "timestamp", "event_type",
            "zone_id", "object_id", "step_id", "result", "status", "stop_reason", "total_score", "rule_version"
        };

        [TestCase(TestName = "IT-04-08 (FR-06.04) every event row has the columns of the SDD and the right values")]
        public void EventRowsAreComplete()
        {
            List<Dictionary<string, string>> rows = Events;
            var differences = new List<string>();
            if (!rows[0].Keys.SequenceEqual(SddColumns)) differences.Add("events.csv has the columns " + string.Join(",", rows[0].Keys));
            var source = records.SelectMany(r => r.events.Select(e => new { r, e })).ToList();
            foreach (string column in SddColumns.Where(rows[0].ContainsKey))
            {
                var field = typeof(BehaviorEvent).GetField(column);
                for (int i = 0; i < source.Count; i++)
                {
                    object value = field != null ? field.GetValue(source[i].e) : typeof(SessionRecord).GetField(column).GetValue(source[i].r);
                    if (column == "total_score" && !source[i].r.has_score) value = "";
                    string expected = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture), actual = rows[i][column];
                    if (expected == actual || (value is double d && double.Parse(actual, System.Globalization.CultureInfo.InvariantCulture) == d)) continue;
                    differences.Add("wrong " + column + " in " + source[i].e.event_id + ": " + actual);
                }
            }
            Assert.That(source.Any(x => x.e.event_type == "path_point" && x.e.result.StartsWith("-")), Is.True, "the test data has a negative x (DEF-12)");
            TestData.Report(differences.Distinct().ToList());
        }
    }
}
