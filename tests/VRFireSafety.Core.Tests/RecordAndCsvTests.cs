using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using VRFireSafety.Core;

namespace VRFireSafety.Tests
{
    /// <summary>TC-09, TC-17, TC-20 and TC-26: event records and CSV export (FR-04.01, FR-06.04, FR-06.05, DR-01).</summary>
    public class RecordAndCsvTests
    {
        private static SessionRecord Record()
        {
            var r = new SessionRecord { session_id = "S-1", training_run_id = "R-1", participant_id = "P07", scenario_id = "F1", mode = "evaluation", status = "passed", has_score = true, total_score = 79.96, feedback = new System.Collections.Generic.List<string> { "ไฟ, ควัน" }, rule_version = "0.1-draft" };
            var log = new BehaviorLog(r.session_id, r.events);
            log.Add(0, "session_started", null, null, null, null);
            log.Add(3.14159, "alarm_pressed", "room", "alarm_1", null, "ok");
            return r;
        }

        [TestCase(TestName = "TC-09-01")]
        public void Events_AreNumberedInOrderWithTimes()
        {
            var e = Record().events;
            Assert.That(e.Select(x => x.event_id), Is.EqualTo(new[] { "S-1-0001", "S-1-0002" }));
            Assert.That(e[1].timestamp, Is.EqualTo(3.142));
            Assert.That(DateTimeOffset.TryParse(e[1].wall_time, out _), Is.True);
            Assert.That(new BehaviorLog("S-2", null).Events, Is.Empty);
        }

        [TestCase(TestName = "TC-09-02")]
        public void Ids_AreUnique()
        {
            Assert.That(Enumerable.Range(0, 200).Select(_ => Ids.NewSessionId()).Distinct().Count(), Is.EqualTo(200));
            Assert.That(Ids.NewRunId(), Does.StartWith("R-"));
            Assert.That(DateTimeOffset.TryParse(Ids.Now(), out _), Is.True);
        }

        [TestCase("a,b", "\"a,b\"", TestName = "TC-17-01")]
        [TestCase("say \"hi\"", "\"say \"\"hi\"\"\"", TestName = "TC-17-02")]
        [TestCase("line\nbreak", "\"line\nbreak\"", TestName = "TC-17-03")]
        [TestCase("=SUM(A1)", "'=SUM(A1)", TestName = "TC-17-04")]
        [TestCase("-5", "-5", TestName = "TC-17-05")]
        [TestCase(null, "", TestName = "TC-17-06")]
        [TestCase("-1.5;0;-2", "-1.5;0;-2", TestName = "TC-17-09")]
        [TestCase("-1;=A1", "'-1;=A1", TestName = "TC-17-10")]
        public void Escape(string value, string expected)
        {
            Assert.That(CsvExport.Escape(value), Is.EqualTo(expected));
        }

        [TestCase(ExtinguisherType.Water, "water", TestName = "TC-17-11")]
        [TestCase(ExtinguisherType.Foam, "foam", TestName = "TC-17-12")]
        [TestCase(ExtinguisherType.DryChemicalABC, "abc", TestName = "TC-17-13")]
        [TestCase(ExtinguisherType.CO2, "co2", TestName = "TC-17-14")]
        [TestCase(ExtinguisherType.CleanAgent, "clean_agent", TestName = "TC-17-15")]
        [TestCase(ExtinguisherType.WetChemical, "wet_chemical", TestName = "TC-17-16")]
        public void ExtinguisherCode(ExtinguisherType type, string code)
        {
            Assert.That(ExtinguisherRules.Code(type), Is.EqualTo(code));
        }

        [TestCase(TestName = "TC-17-07")]
        public void SessionsCsv_HasOneRowPerSessionAndEmptyScoreStaysEmpty()
        {
            var a = Record();
            var b = new SessionRecord { session_id = "S-2", critical_error = true };
            b.events = null;
            var lines = CsvExport.BuildSessionsCsv(new[] { a, b }).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            Assert.That(lines, Has.Length.EqualTo(3));
            Assert.That(lines[1], Does.Contain("\"ไฟ, ควัน\""));
            Assert.That(lines[1], Does.Contain(",79.96,"), "the raw score, not 80.0");
            Assert.That(lines[2].Split(','), Has.Length.EqualTo(CsvExport.SessionColumns.Length));
            Assert.That(lines[2].Split(',')[Array.IndexOf(CsvExport.SessionColumns, "total_score")], Is.Empty);
            Assert.That(CsvExport.BuildEventsCsv(new[] { a, b }).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries), Has.Length.EqualTo(3));
        }

        [TestCase(TestName = "TC-17-08")]
        public void EveryExportedFile_HasTheFr0604Columns()
        {
            var required = new[] { "participant_id", "training_run_id", "session_id", "status", "total_score", "rule_version" };
            Assert.Multiple(() =>
            {
                Assert.That(required.Except(CsvExport.SessionColumns), Is.Empty, "missing in sessions.csv");
                Assert.That(required.Except(CsvExport.EventColumns), Is.Empty, "missing in events.csv");
                Assert.That(CsvExport.EventColumns, Does.Contain("event_type"));
            });
        }

        [TestCase(TestName = "TC-20-01")]
        public void Columns_HaveNoNameField()
        {
            Assert.That(CsvExport.SessionColumns.Concat(CsvExport.EventColumns).Where(c => c.Contains("name") || c.Contains("email")), Is.Empty);
        }

        [TestCase(TestName = "TC-26-01")]
        public void FailedWrite_KeepsTheOldFile()
        {
            string dir = Path.Combine(Path.GetTempPath(), "vrfs-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "out.csv");
            try
            {
                CsvExport.WriteAtomic(path, "เดิม");
                CsvExport.WriteAtomic(path, "ใหม่");
                Assert.That(File.ReadAllBytes(path).Take(3), Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }), "UTF-8 BOM");
                // A lone surrogate cannot be stored as UTF-8, so the read-back check fails on every system.
                Assert.That(() => CsvExport.WriteAtomic(path, "เสีย\uD800"), Throws.InstanceOf<IOException>());
                AssertOldFileKept(path);
                if (OperatingSystem.IsWindows()) // only Windows refuses to replace an open file
                {
                    using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                        Assert.That(() => CsvExport.WriteAtomic(path, "เสีย"), Throws.InstanceOf<Exception>());
                    AssertOldFileKept(path);
                }
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        private static void AssertOldFileKept(string path)
        {
            Assert.That(File.ReadAllText(path), Is.EqualTo("ใหม่"));
            Assert.That(File.Exists(path + ".tmp"), Is.False);
        }
    }
}
