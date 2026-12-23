using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using RuleCore = VRFireSafety.Core;

namespace FireSafetyTraining
{
    /// <summary>
    /// Local storage for the proposal's session records (section 5.2): one JSON file per session and an
    /// always-current CSV pair for the evaluator. Nothing is sent over the network.
    /// </summary>
    public static class ProposalDataStore
    {
        public static string RootFolder => Path.Combine(Application.persistentDataPath, "VRFireSafety");
        public static string SessionsFolder => Path.Combine(RootFolder, "sessions");
        public static string ExportsFolder => Path.Combine(RootFolder, "exports");

        /// <summary>The form RuleCore.Ids generates. Files with any other name are not ours: never read, never deleted.</summary>
        private static readonly System.Text.RegularExpressions.Regex SessionIdPattern =
            new System.Text.RegularExpressions.Regex("^S-[0-9]{12}-[0-9a-f]{6}\\z");

        public static bool IsSessionId(string id) => id != null && SessionIdPattern.IsMatch(id);
        public static string FileFor(string sessionId) => Path.Combine(SessionsFolder, sessionId + ".json");

        /// <summary>True when the finished session is on disk and readable, not only when a file of that name exists.</summary>
        public static bool IsSaved(string sessionId)
        {
            if (!IsSessionId(sessionId) || !File.Exists(FileFor(sessionId))) return false;
            RuleCore.SessionRecord record = ReadSession(FileFor(sessionId));
            return record != null && !string.IsNullOrEmpty(record.scenario_id) && !string.IsNullOrEmpty(record.status) &&
                   !string.IsNullOrEmpty(record.end_time);
        }

        /// <summary>Reads one session file; null when it is damaged or holds another session than its name says.</summary>
        private static RuleCore.SessionRecord ReadSession(string file)
        {
            try
            {
                var record = JsonUtility.FromJson<RuleCore.SessionRecord>(File.ReadAllText(file, Encoding.UTF8));
                if (record == null || record.session_id != Path.GetFileNameWithoutExtension(file)) return null;
                // Files of rule version 0.3 and older kept these as text: such a session is exported without its score.
                if (record.events == null) record.events = new List<RuleCore.BehaviorEvent>();
                if (record.component_scores == null) record.component_scores = new List<RuleCore.ComponentScore>();
                if (record.feedback == null) record.feedback = new List<string>();
                return record;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Unreadable session file " + file + ": " + e.Message);
                return null;
            }
        }

        /// <summary>Saves the session, then rewrites exports/sessions.csv and exports/events.csv from every saved session.</summary>
        public static bool TrySaveAndExport(RuleCore.SessionRecord record, out string message)
        {
            // The id becomes a file name: accept only the generated "S-..." form.
            if (record == null || !IsSessionId(record.session_id))
            {
                message = "รหัสรอบฝึกไม่ถูกต้อง ไม่ได้บันทึก";
                return false;
            }

            try
            {
                RuleCore.CsvExport.WriteAtomic(FileFor(record.session_id), JsonUtility.ToJson(record, true));
            }
            catch (Exception e)
            {
                Debug.LogError("Saving session " + record.session_id + " failed: " + e);
                message = "บันทึกผลไม่สำเร็จ: " + e.Message;
                return false;
            }

            try
            {
                List<RuleCore.SessionRecord> all = LoadAll(out int damaged);
                WriteCsvPair(all);
                message = "บันทึกแล้ว และอัปเดต CSV ที่ " + ExportsFolder;
                if (damaged > 0) message += " (ข้ามไฟล์เสียหาย " + damaged + " ไฟล์)";
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("CSV export failed: " + e);
                message = "บันทึกผลแล้ว แต่อัปเดต CSV ไม่สำเร็จ: " + e.Message;
                return false;
            }
        }

        /// <summary>True when a session of this participant is already saved on this device (FR-06.02).</summary>
        public static bool HasParticipant(string participantId)
        {
            foreach (RuleCore.SessionRecord s in LoadAll(out _))
                if (string.Equals(s.participant_id, participantId, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Writes both CSV files. WriteAtomic reads each one back and keeps the old file if anything fails (FR-06.05).</summary>
        public static bool TryExport(out string message)
        {
            try
            {
                List<RuleCore.SessionRecord> all = LoadAll(out int damaged);
                WriteCsvPair(all);
                message = "ส่งออก " + all.Count + " รอบแล้ว ที่ " + ExportsFolder;
                if (damaged > 0) message += " (ข้ามไฟล์เสียหาย " + damaged + " ไฟล์)";
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("CSV export failed: " + e);
                message = "ส่งออกไม่สำเร็จ ข้อมูลเดิมยังอยู่ครบ: " + e.Message;
                return false;
            }
        }

        /// <summary>Checks first that neither file is open in another program, so the two never end up from different exports.</summary>
        private static void WriteCsvPair(List<RuleCore.SessionRecord> all)
        {
            string sessions = Path.Combine(ExportsFolder, "sessions.csv");
            string events = Path.Combine(ExportsFolder, "events.csv");
            string sessionsCsv = RuleCore.CsvExport.BuildSessionsCsv(all);
            string eventsCsv = RuleCore.CsvExport.BuildEventsCsv(all);
            foreach (string path in new[] { sessions, events })
                if (File.Exists(path))
                    using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            byte[] oldEvents = File.Exists(events) ? File.ReadAllBytes(events) : null;
            RuleCore.CsvExport.WriteAtomic(events, eventsCsv);
            try
            {
                RuleCore.CsvExport.WriteAtomic(sessions, sessionsCsv);
            }
            catch (Exception)
            {
                // Put the old events back, so both files still show the same sessions.
                if (oldEvents != null) File.WriteAllBytes(events, oldEvents);
                else File.Delete(events);
                throw;
            }
        }

        /// <summary>Deletes every saved session and export of this game on this device. Only called after the evaluator confirms.</summary>
        public static bool TryDeleteAll(out string message)
        {
            int deleted = 0;
            try
            {
                foreach (string file in DataFiles())
                {
                    File.Delete(file);
                    deleted++;
                }
                message = "ลบข้อมูลแล้ว " + deleted + " ไฟล์";
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("Deleting data failed: " + e);
                message = "ลบได้ " + deleted + " ไฟล์ แล้วเกิดข้อผิดพลาด: " + e.Message;
                return false;
            }
        }

        private static List<string> DataFiles()
        {
            var files = new List<string>();
            files.AddRange(OwnFiles(SessionsFolder, ".json"));
            files.AddRange(OwnFiles(SessionsFolder, ".json.damaged"));
            string running = Path.Combine(RootFolder, "running");
            files.AddRange(OwnFiles(running, ".journal"));
            foreach (string name in new[] { "sessions.csv", "events.csv" })
                if (File.Exists(Path.Combine(ExportsFolder, name))) files.Add(Path.Combine(ExportsFolder, name));
            return files;
        }

        /// <summary>Files in <paramref name="folder"/> named as a generated session id plus the extension.</summary>
        public static List<string> OwnFiles(string folder, string extension)
        {
            var files = new List<string>();
            if (!Directory.Exists(folder)) return files;
            foreach (string file in Directory.GetFiles(folder))
            {
                string name = Path.GetFileName(file);
                if (name.EndsWith(extension, StringComparison.Ordinal) && IsSessionId(name.Substring(0, name.Length - extension.Length)))
                    files.Add(file);
            }
            return files;
        }

        public static List<RuleCore.SessionRecord> LoadAll(out int damaged)
        {
            damaged = 0;
            var list = new List<RuleCore.SessionRecord>();
            foreach (string file in OwnFiles(SessionsFolder, ".json"))
            {
                RuleCore.SessionRecord record = ReadSession(file);
                if (record == null) damaged++;
                else list.Add(record);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.start_time, b.start_time));
            return list;
        }
    }
}
