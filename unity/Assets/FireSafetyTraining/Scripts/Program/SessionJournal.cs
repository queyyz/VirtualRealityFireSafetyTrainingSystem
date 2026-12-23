using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using RuleCore = VRFireSafety.Core;

namespace FireSafetyTraining
{
    /// <summary>
    /// Writes every event of a running session to disk as it happens (FR-05.06). The file is deleted once the
    /// session has been saved normally, so a file found at the next start belongs to a session that was cut off
    /// (app crash, empty battery); it is then saved as "incomplete" with all its events.
    /// </summary>
    public sealed class SessionJournal : IDisposable
    {
        private const string Extension = ".journal";
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private static readonly HashSet<string> Running = new HashSet<string>();

        private static string Folder => Path.Combine(ProposalDataStore.RootFolder, "running");

        private readonly RuleCore.BehaviorLog log;
        private readonly string path;
        private StreamWriter writer;
        private bool created; // only a journal this session made may be deleted by it

        private SessionJournal(RuleCore.SessionRecord record, RuleCore.BehaviorLog log)
        {
            this.log = log;
            path = Path.Combine(Folder, record.session_id + Extension);
            Running.Add(path);
            try
            {
                Directory.CreateDirectory(Folder);
                writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), Utf8) { AutoFlush = true };
                created = true;
                // First line: the session without its events. Each further line: one event.
                List<RuleCore.BehaviorEvent> events = record.events;
                record.events = new List<RuleCore.BehaviorEvent>();
                string header = JsonUtility.ToJson(record);
                record.events = events;
                writer.WriteLine(header);
                foreach (RuleCore.BehaviorEvent e in events) writer.WriteLine(JsonUtility.ToJson(e));
            }
            catch (Exception e)
            {
                Fail(e);
            }
            log.Added += Write;
        }

        /// <summary>True when a cut-off session of this id still waits to be recovered.</summary>
        public static bool Exists(string sessionId) => File.Exists(Path.Combine(Folder, sessionId + Extension));

        public static SessionJournal Start(RuleCore.SessionRecord record, RuleCore.BehaviorLog log)
        {
            return new SessionJournal(record, log);
        }

        private void Write(RuleCore.BehaviorEvent e)
        {
            if (writer == null) return;
            try { writer.WriteLine(JsonUtility.ToJson(e)); }
            catch (Exception error) { Fail(error); }
        }

        private void Fail(Exception e)
        {
            // The training goes on: the session is still saved in full when it ends.
            Debug.LogError("Session journal failed: " + e);
            Close();
        }

        private void Close()
        {
            if (writer == null) return;
            try { writer.Dispose(); }
            catch (Exception) { /* the disk error was reported already */ }
            writer = null;
        }

        /// <summary>The session is over. <paramref name="saved"/> = its normal file is on disk, so the journal can go.</summary>
        public void Finish(bool saved)
        {
            log.Added -= Write;
            Close();
            Running.Remove(path);
            if (!saved || !created) return;
            try { File.Delete(path); }
            catch (Exception e) { Debug.LogWarning("Could not delete " + path + ": " + e.Message); }
        }

        public void Dispose()
        {
            log.Added -= Write;
            Close();
            Running.Remove(path);
        }

        /// <summary>Saves sessions that were cut off as "incomplete". Returns how many were recovered.</summary>
        public static int RecoverUnfinished()
        {
            if (!Directory.Exists(Folder)) return 0;
            int recovered = 0;
            foreach (string file in ProposalDataStore.OwnFiles(Folder, Extension))
            {
                if (Running.Contains(file)) continue;
                try
                {
                    RuleCore.SessionRecord record = Read(file);
                    if (record == null || record.session_id + Extension != Path.GetFileName(file))
                    {
                        Debug.LogWarning("Unreadable session journal kept: " + file);
                        continue;
                    }
                    // Saved completely, but the app stopped before the journal was deleted.
                    if (ProposalDataStore.IsSaved(record.session_id))
                    {
                        File.Delete(file);
                        continue;
                    }
                    // A damaged result file: put it aside and rebuild the session from the journal.
                    string result = ProposalDataStore.FileFor(record.session_id);
                    if (File.Exists(result)) File.Move(result, result + ".damaged");
                    RuleCore.BehaviorEvent last = record.events.Count > 0 ? record.events[record.events.Count - 1] : null;
                    record.end_time = last != null ? last.wall_time : record.start_time;
                    record.status = "incomplete";
                    // The end was logged but the result never reached its file: the score is lost, so this session did not end.
                    if (last != null && last.event_type == "session_ended") record.events.Remove(last);
                    foreach (RuleCore.BehaviorEvent e in record.events)
                        if (e.event_type == "critical_error") record.critical_error = true;
                    ProposalDataStore.TrySaveAndExport(record, out _);
                    if (!ProposalDataStore.IsSaved(record.session_id)) continue;
                    File.Delete(file);
                    recovered++;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("Could not recover " + file + ": " + e.Message);
                }
            }
            return recovered;
        }

        private static RuleCore.SessionRecord Read(string file)
        {
            string[] lines = File.ReadAllLines(file, Utf8);
            if (lines.Length == 0) return null;
            RuleCore.SessionRecord record;
            try { record = JsonUtility.FromJson<RuleCore.SessionRecord>(lines[0]); }
            catch (ArgumentException) { return null; }
            if (record == null || string.IsNullOrEmpty(record.session_id)) return null;
            if (record.events == null) record.events = new List<RuleCore.BehaviorEvent>();
            for (int i = 1; i < lines.Length; i++)
            {
                try
                {
                    var e = JsonUtility.FromJson<RuleCore.BehaviorEvent>(lines[i]);
                    if (e != null && !string.IsNullOrEmpty(e.event_id)) record.events.Add(e);
                }
                catch (ArgumentException)
                {
                    break; // the last line can be half written
                }
            }
            return record;
        }
    }

    /// <summary>Who and what a session belongs to; passed on from stage to stage.</summary>
    public sealed class SessionTicket
    {
        public string ScenarioId;
        public string RunId;
        public string ParticipantId = "";
    }

    /// <summary>Record, event log and journal of one session of L0 or E1-E3.</summary>
    public sealed class SessionBook
    {
        private readonly SessionJournal journal;
        private readonly RuleCore.BehaviorLog log;
        private bool finished;

        public RuleCore.SessionRecord Record { get; }

        public SessionBook(SessionTicket ticket)
        {
            Record = NewRecord(ticket);
            log = new RuleCore.BehaviorLog(Record.session_id, Record.events);
            journal = SessionJournal.Start(Record, log);
        }

        /// <summary>What the trainee sees the game on, logged with the start event.</summary>
        public static string Display => UnityEngine.XR.XRSettings.isDeviceActive ? "vr" : "desktop";

        public static RuleCore.SessionRecord NewRecord(SessionTicket ticket)
        {
            string id = RuleCore.Ids.NewSessionId();
            while (File.Exists(ProposalDataStore.FileFor(id)) || SessionJournal.Exists(id)) id = RuleCore.Ids.NewSessionId();
            return new RuleCore.SessionRecord
            {
                session_id = id,
                training_run_id = ticket.RunId,
                participant_id = ticket.ParticipantId ?? "",
                scenario_id = ticket.ScenarioId,
                mode = TrainingProgram.IsEvaluation ? "evaluation" : "training",
                start_time = RuleCore.Ids.Now(),
                status = "in_progress",
                comfort_settings = TrainingComfort.ToRecord(),
                rule_version = TrainingRuleSettings.Current.ruleVersion
            };
        }

        public void Event(double time, string type, string zone, string target, string result)
        {
            if (!finished) log.Add(time, type, zone, target, null, result);
        }

        /// <summary>Scores (unless there is no sheet), saves and exports. Returns the score or null.</summary>
        /// <param name="endReason">EndReason of the module contract (openapi.yaml), e.g. assembly.</param>
        public RuleCore.ScoreResult Finish(double time, RuleCore.ScoreSheet sheet, RuleCore.StageEndState end, string endReason,
            double pausedSeconds, out bool stored, out string storeMessage)
        {
            stored = false;
            storeMessage = "";
            if (finished) return null;

            RuleCore.ScoreResult result = null;
            if (sheet != null)
            {
                result = RuleCore.ScoreCalculator.Compute(sheet, end);
                FillScore(Record, sheet, result, end);
            }
            else
            {
                Record.status = end.Aborted ? RuleCore.ScoreCalculator.StatusCode(RuleCore.SessionOutcome.Aborted) : "lesson_completed";
            }
            Record.end_time = RuleCore.Ids.Now();
            Record.paused_duration = Math.Round(pausedSeconds, 3);
            Event(time, "session_ended", null, null, endReason);
            finished = true;
            stored = ProposalDataStore.TrySaveAndExport(Record, out storeMessage);
            journal.Finish(ProposalDataStore.IsSaved(Record.session_id));
            return result;
        }

        public static void FillScore(RuleCore.SessionRecord record, RuleCore.ScoreSheet sheet, RuleCore.ScoreResult result, RuleCore.StageEndState end)
        {
            record.status = RuleCore.ScoreCalculator.StatusCode(result.Outcome);
            record.critical_error = end.CriticalError;
            record.has_score = result.HasScore;
            if (!result.HasScore) return; // aborted or incomplete: not judged
            record.component_scores = sheet.ToRecord();
            record.applicable_weight = result.ApplicableWeight;
            record.total_score = result.RawTotal;
            record.outcome = record.status;
            record.feedback = result.Feedback;
        }

        /// <summary>The result as the trainee reads it (FR-04.05).</summary>
        public static string ResultText(RuleCore.ScoreSheet sheet, RuleCore.ScoreResult result, string note, bool stored, string storeMessage)
        {
            var text = new StringBuilder();
            text.Append("ผล: ").Append(RuleCore.ScoreCalculator.ThaiOutcome(result.Outcome));
            if (result.HasScore)
                text.Append("   คะแนน ").Append(result.DisplayTotal.ToString("0.0", CultureInfo.InvariantCulture)).Append(" / 100");
            text.Append('\n').Append(result.OutcomeReason);
            if (!string.IsNullOrEmpty(note)) text.Append(" · ").Append(note);
            text.Append("\n\n");
            foreach (RuleCore.ScoreComponent c in sheet.Components)
            {
                text.Append("• ").Append(c.Label).Append(": ");
                text.Append(c.IsApplicable
                    ? c.Earned.ToString("0.#", CultureInfo.InvariantCulture) + "/" + c.Weight.ToString("0", CultureInfo.InvariantCulture)
                    : "N/A").Append('\n');
            }
            if (result.Feedback.Count > 0)
            {
                text.Append("\nสิ่งที่ควรปรับ:\n");
                foreach (string f in result.Feedback) text.Append("- ").Append(f).Append('\n');
            }
            text.Append('\n').Append(stored ? "บันทึกผลแล้ว" : storeMessage);
            return text.ToString();
        }
    }
}
