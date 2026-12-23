using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using RuleCore = VRFireSafety.Core;

namespace FireSafetyTraining
{
    /// <summary>The menus of the training program: stage choice, comfort, pause and evaluator.</summary>
    public static class TrainingMenus
    {
        private static readonly Regex ParticipantPattern = new Regex("^[A-Za-z0-9_-]{1,20}$");
        private static string selectedStage;

        // ---------------------------------------------------------------- main menu

        /// <summary>Arriving at the menu: nobody's earlier choice counts (FR-01.04).</summary>
        public static void FreshMain()
        {
            selectedStage = null;
            Main();
        }

        public static void Main(int focus = 0, string message = null)
        {
            var items = new List<MenuEntry>();
            foreach (RuleCore.ScenarioInfo s in RuleCore.ScenarioCatalog.All)
            {
                RuleCore.ScenarioInfo scenario = s;
                int index = items.Count;
                bool open = TrainingProgram.CanStart(s);
                string label = s.Id + "  " + s.Title + (s.ExpertReviewed ? "" : open ? "  (ร่าง)" : "  (ล็อก)");
                items.Add(new MenuEntry(label, () =>
                {
                    selectedStage = scenario.Id;
                    Main(index, "เลือก " + scenario.Id + " แล้ว กด \"เริ่มฝึก\"");
                }, open ? null : "ด่านนี้รอผู้เชี่ยวชาญตรวจ ยังเลือกไม่ได้", selectedStage == s.Id));
            }
            items.Add(new MenuEntry("เริ่มฝึก" + (selectedStage != null ? "  " + selectedStage : ""), StartSelected));
            items.Add(new MenuEntry("ตั้งค่าความสบาย", () => Comfort(() => Main())));
            items.Add(new MenuEntry("ผู้ประเมิน", Evaluator));
            items.Add(new MenuEntry("ฉากฝึกอิสระ", () => FreePlayPlaces()));
            items.Add(new MenuEntry("ออกจากเกม", Application.Quit));

            string body = "เลือกด่าน 1 ด่าน แล้วกด \"เริ่มฝึก\"  ·  ไม่เคยเล่นให้เริ่มที่ L0  ·  Tab / ปุ่ม X ซ้าย = วิธีเล่น";
            if (TrainingProgram.AllowDraft) body += "\n(ร่าง) = ยังไม่ผ่านการตรวจของผู้เชี่ยวชาญ เปิดไว้เพื่อทดสอบ";
            if (TrainingProgram.Notice != null) body += "\n" + TrainingProgram.Notice;
            MenuPanel panel = MenuPanel.Open("ฝึกดับเพลิงและอพยพ", body, items, null, 2, focus);
            if (message != null) panel.ShowMessage(message);
        }

        /// <summary>Free practice: no score to pass, any extinguisher, one fire at a time.</summary>
        private static void FreePlayPlaces()
        {
            Action back = () => Main();
            var items = new List<MenuEntry>();
            foreach (FreePlayPlace place in FreePlayRoom.Places)
            {
                string scene = place.Scene;
                items.Add(new MenuEntry(place.Title, () => SceneManager.LoadScene(scene)));
            }
            items.Add(new MenuEntry("กลับ", back));
            MenuPanel.Open("ฝึกอิสระ", "เลือกสถานที่  ·  ลองได้ครบทั้ง 6 ถัง  ·  พัก/กลับเมนู: " + TrainingInput.PauseLabel + "", items, back);
        }

        /// <summary>FR-01.04: without a choice nothing is loaded and no session is created.</summary>
        private static void StartSelected()
        {
            if (selectedStage == null)
            {
                MenuPanel.Current.ShowMessage("ยังไม่ได้เลือกด่าน ให้เลือกด่านก่อนเริ่ม");
                return;
            }
            TrainingProgram.Notice = null;
            if (!TrainingProgram.StartTraining(selectedStage))
                MenuPanel.Current.ShowMessage("ด่านนี้ยังเลือกไม่ได้");
        }

        // ---------------------------------------------------------------- comfort (FR-05.03, FR-05.04)

        public static void Comfort(Action back, int focus = 0)
        {
            Action<int> again = i => Comfort(back, i);
            var items = new List<MenuEntry>
            {
                new MenuEntry("ความเร็วเดิน: " + TrainingComfort.Speed.ToString("0.0") + " เมตร/วินาที", () =>
                {
                    TrainingComfort.SpeedIndex = (TrainingComfort.SpeedIndex + 1) % TrainingComfort.Speeds.Length;
                    again(0);
                }),
                new MenuEntry("หมุนครั้งละ: " + TrainingComfort.TurnDegrees + " องศา", () =>
                {
                    TrainingComfort.TurnIndex = (TrainingComfort.TurnIndex + 1) % TrainingComfort.Turns.Length;
                    again(1);
                }),
                new MenuEntry("ลดขอบภาพขณะเคลื่อนที่: " + (TrainingComfort.Vignette ? "เปิด" : "ปิด"), () =>
                {
                    TrainingComfort.Vignette = !TrainingComfort.Vignette;
                    again(2);
                }),
                new MenuEntry("ลดเสียง  (ตอนนี้ " + TrainingComfort.Volume + "%)", () => { TrainingComfort.Volume -= 10; again(3); }),
                new MenuEntry("เพิ่มเสียง", () => { TrainingComfort.Volume += 10; again(4); }),
                new MenuEntry("กลับ", back)
            };
            TrainingPlayer player = UnityEngine.Object.FindFirstObjectByType<TrainingPlayer>();
            if (player != null) player.ApplyComfort();
            MenuPanel.Open("ตั้งค่าความสบาย", "กด A / Enter เพื่อเปลี่ยนค่า  ·  เสียงเตือนภัยดังอย่างน้อย 50% เสมอ", items, back, 1, focus);
        }

        // ---------------------------------------------------------------- pause (FR-05.01, FR-05.02)

        public static void Pause(Action abort)
        {
            var items = new List<MenuEntry>
            {
                new MenuEntry("ฝึกต่อ", MenuPanel.CloseCurrent),
                new MenuEntry("ตั้งค่าความสบาย", () => Comfort(() => Pause(abort))),
                new MenuEntry("ยุติการฝึก", abort)
            };
            MenuPanel.Open("พักการฝึก", "ไฟและเวลาหยุดอยู่ พักได้นานเท่าที่ต้องการ\nรู้สึกเวียนหัวหรือไม่สบาย ให้ถอดแว่นหรือยุติได้ทันที",
                items, MenuPanel.CloseCurrent);
        }

        /// <summary>Pause menu of the free-play levels.</summary>
        public static void FreePlay()
        {
            var items = new List<MenuEntry>
            {
                new MenuEntry("เล่นต่อ", MenuPanel.CloseCurrent),
                new MenuEntry("ตั้งค่าความสบาย", () => Comfort(FreePlay))
            };
            if (Application.CanStreamedLevelBeLoaded(TrainingProgram.SceneName))
                items.Add(new MenuEntry("กลับโปรแกรมฝึก", TrainingProgram.GoToMenu));
            MenuPanel.Open("พัก", "ไฟและเวลาหยุดอยู่", items, MenuPanel.CloseCurrent);
        }

        /// <summary>After an abort. The session is saved already; the evaluator may add the reason (FR-05.05).</summary>
        public static void Aborted(RuleCore.SessionRecord record)
        {
            var items = new List<MenuEntry> { new MenuEntry("กลับเมนู", TrainingProgram.GoToMenu) };
            items.Add(new MenuEntry("ผู้ประเมินระบุสาเหตุ", () =>
            {
                if (!EvaluatorPin.IsSet) StopReason(record);
                else EnterPin("ผู้ประเมิน", "ใส่ PIN 6 หลักเพื่อระบุสาเหตุ", pin =>
                {
                    if (EvaluatorPin.Check(pin)) StopReason(record);
                    else Aborted(record);
                }, () => Aborted(record));
            }));
            if (TrainingProgram.FireResult != null)
                items.Add(new MenuEntry("ดูผลด่าน " + TrainingProgram.FireResultId, () => MenuPanel.Open("ผลด่าน " + TrainingProgram.FireResultId,
                    TrainingProgram.FireResult, new List<MenuEntry> { new MenuEntry("ย้อนกลับ", () => Aborted(record)) }, () => Aborted(record))));
            bool saved = ProposalDataStore.IsSaved(record.session_id);
            if (!saved)
                items.Insert(0, new MenuEntry("ลองบันทึกอีกครั้ง", () =>
                {
                    if (ProposalDataStore.TrySaveAndExport(record, out string error) || ProposalDataStore.IsSaved(record.session_id)) Aborted(record);
                    else MenuPanel.Current.ShowMessage(error);
                }));
            MenuPanel.Open("ยุติการฝึกแล้ว", (saved ? "บันทึกเหตุการณ์ก่อนยุติไว้แล้ว" : "<color=#FF7B7B>ยังบันทึกผลไม่ได้ ตรวจพื้นที่ว่างในเครื่อง</color>") +
                " ไม่มีคะแนนและไม่ถือว่าไม่ผ่าน", items, TrainingProgram.GoToMenu);
        }

        private static void StopReason(RuleCore.SessionRecord record)
        {
            var items = new List<MenuEntry>();
            // Shown text and the value that is saved (SDD table 5).
            foreach (string[] r in new[]
            {
                new[] { "อาการไม่สบาย", "discomfort" }, new[] { "ไม่ต้องการฝึกต่อ", "not_willing" },
                new[] { "ปัญหาอุปกรณ์", "device_problem" }, new[] { "ไม่ระบุ", "unspecified" }
            })
            {
                string reason = r[1];
                items.Add(new MenuEntry(r[0], () =>
                {
                    record.stop_reason = reason;
                    if (ProposalDataStore.TrySaveAndExport(record, out string error)) TrainingProgram.GoToMenu();
                    else MenuPanel.Current.ShowMessage(error);
                }));
            }
            MenuPanel.Open("สาเหตุที่ยุติ", "เลือกสาเหตุ 1 ข้อ", items, () => Aborted(record));
        }

        // ---------------------------------------------------------------- evaluator (F-06)

        public static void Evaluator()
        {
            if (!EvaluatorPin.IsSet)
            {
                EnterPin("ตั้ง PIN ผู้ประเมิน", "ใช้ครั้งแรก: ตั้ง PIN 6 หลัก", first =>
                    EnterPin("ยืนยัน PIN", "ใส่ PIN เดิมอีกครั้ง", second =>
                    {
                        if (first != second)
                        {
                            Main(0, "PIN สองครั้งไม่ตรงกัน ยังไม่ได้ตั้ง");
                            return;
                        }
                        EvaluatorPin.Set(first);
                        EvaluatorMenu("ตั้ง PIN แล้ว");
                    }));
                return;
            }
            EnterPin("ผู้ประเมิน", "ใส่ PIN 6 หลัก", pin =>
            {
                if (EvaluatorPin.Check(pin)) EvaluatorMenu(null);
                else Main(0, "PIN ไม่ถูกต้อง");
            });
        }

        private static void EvaluatorMenu(string message)
        {
            var items = new List<MenuEntry>
            {
                new MenuEntry("เตรียมรอบประเมิน", () => EnterParticipant("")),
                new MenuEntry("ส่งออก CSV", () =>
                {
                    ProposalDataStore.TryExport(out string result);
                    EvaluatorMenu(result);
                }),
                new MenuEntry("อนุญาตด่านฉบับร่าง: " + (TrainingProgram.AllowDraft ? "เปิด" : "ปิด"), () =>
                {
                    TrainingProgram.AllowDraft = !TrainingProgram.AllowDraft;
                    EvaluatorMenu(null);
                }),
                new MenuEntry("ลบข้อมูลทั้งหมด", AskDelete),
                new MenuEntry("กลับ", () => Main())
            };
            string body = "ข้อมูลอยู่ในเครื่องนี้เท่านั้น: " + ProposalDataStore.RootFolder;
            if (!string.IsNullOrEmpty(message)) body += "\n\n" + message;
            MenuPanel.Open("เมนูผู้ประเมิน", body, items, () => Main());
        }

        private static void AskDelete()
        {
            int count = ProposalDataStore.LoadAll(out int damaged).Count + damaged;
            MenuPanel.Open("ลบข้อมูลทั้งหมด?", "จะลบรอบฝึก " + count + " รอบและไฟล์ CSV ในเครื่องนี้ ลบแล้วกู้คืนไม่ได้\nควรส่งออกและคัดลอกไฟล์ออกจากเครื่องก่อน",
                new List<MenuEntry>
                {
                    new MenuEntry("ไม่ลบ", () => EvaluatorMenu(null)),
                    new MenuEntry("ลบถาวร", () =>
                    {
                        ProposalDataStore.TryDeleteAll(out string result);
                        EvaluatorMenu(result);
                    })
                }, () => EvaluatorMenu(null));
        }

        private static void EnterParticipant(string start)
        {
            Entry("รหัสผู้ทดลอง", "ห้ามใช้ชื่อจริง ใช้ A-Z 0-9 - _ ไม่เกิน 20 ตัว", start, "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_", 20, false,
                id =>
                {
                    if (!ParticipantPattern.IsMatch(id))
                    {
                        MenuPanel.Current.ShowMessage("ใส่รหัสก่อน");
                        return;
                    }
                    if (ProposalDataStore.HasParticipant(id)) WarnUsed(id);
                    else ConfirmParticipant(id);
                }, () => Main()); // the trainee may hold the controls now: back never opens the evaluator menu
        }

        /// <summary>FR-06.02: never overwrite; go back for another id, or add a new run under the same one.</summary>
        private static void WarnUsed(string id)
        {
            MenuPanel.Open("รหัส " + id + " มีข้อมูลแล้ว", "ข้อมูลเดิมจะไม่ถูกเขียนทับหรือลบ ตรวจรหัสอีกครั้งกับแบบประเมิน",
                new List<MenuEntry>
                {
                    new MenuEntry("ป้อนรหัสใหม่", () => EnterParticipant("")),
                    new MenuEntry("รหัสถูกต้อง สร้างรอบใหม่ภายใต้รหัสเดิม", () => ConfirmParticipant(id))
                }, () => EnterParticipant(id));
        }

        private static void ConfirmParticipant(string id)
        {
            MenuPanel.Open("ผู้ทดลองยืนยันรหัส", "รหัสของคุณคือ\n\n<size=60>" + id + "</size>\n\nตรงกับแบบประเมินที่ทำก่อนฝึกหรือไม่?",
                new List<MenuEntry>
                {
                    new MenuEntry("ไม่ตรง กลับไปแก้", () => EnterParticipant(id)),
                    new MenuEntry("ตรง เริ่มรอบประเมิน", () =>
                    {
                        if (!TrainingProgram.StartEvaluation(id))
                            MenuPanel.Current.ShowMessage("ยังเริ่มไม่ได้: มีด่านในชุดประเมินที่รอผู้เชี่ยวชาญตรวจ");
                    })
                }, () => EnterParticipant(id));
        }

        // ---------------------------------------------------------------- on-screen keyboard

        private static void EnterPin(string title, string body, Action<string> done, Action back = null)
        {
            Entry(title, body, "", "1234567890", 6, true, done, back ?? (() => Main()));
        }

        private static void Entry(string title, string body, string text, string keys, int maxLength, bool secret, Action<string> done, Action back, int focus = 0, bool typing = false)
        {
            Action<string, int> again = (t, i) => Entry(title, body, t, keys, maxLength, secret, done, back, i, true);
            Action<char, int> add = (c, i) =>
            {
                string next = text.Length < maxLength ? text + c : text;
                if (secret && next.Length == maxLength) done(next);
                else again(next, i);
            };
            Action<int> erase = i => again(text.Length > 0 ? text.Substring(0, text.Length - 1) : "", i);

            var items = new List<MenuEntry>();
            foreach (char k in keys)
            {
                char key = k;
                int index = items.Count;
                items.Add(new MenuEntry(key.ToString(), () => add(key, index)));
            }
            int eraseIndex = items.Count;
            items.Add(new MenuEntry("ลบ", () => erase(eraseIndex)));
            if (!secret) items.Add(new MenuEntry("ตกลง", () => done(text)));

            string shown = secret ? new string('*', text.Length) : text;
            MenuPanel panel = MenuPanel.Open(title, body + "\n\n<size=44>" + (shown.Length > 0 ? shown : "_") + "</size>", items, back, 10, focus);
            panel.TypingContinues = typing;
            panel.Typed = c =>
            {
                char upper = char.ToUpperInvariant(c);
                if (c == '\b') erase(panel.Selected);
                else if (keys.IndexOf(upper) >= 0) add(upper, secret ? 0 : items.Count - 1); // Enter then means "ok"
            };
        }
    }
}
