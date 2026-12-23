using System;
using System.Collections.Generic;
using UnityEngine;
using RuleCore = VRFireSafety.Core;

namespace FireSafetyTraining
{
    /// <summary>Lesson L0 (FR-01.01, FR-01.02): four fires and six extinguishers to look at. No score.</summary>
    public sealed class LessonSession : MonoBehaviour
    {
        private readonly HashSet<RuleCore.FireClass> viewed = new HashSet<RuleCore.FireClass>();
        private TrainingPlayer player;
        private SessionBook book;
        private Action<string> finished;
        private double time;
        private double pausedSeconds;
        private bool pauseLogged;
        private bool running;

        public static readonly Vector3 Spawn = new Vector3(0f, 0.05f, -1f);
        public int ViewedCount => viewed.Count;
        public bool IsRunning => running;
        public RuleCore.SessionRecord Record => book.Record;

        public static LessonSession Begin(TrainingPlayer player, SessionTicket ticket, Dictionary<RuleCore.ExtinguisherType, GameObject> samples, Action<string> onFinished)
        {
            var lesson = new GameObject("LessonRoom").AddComponent<LessonSession>();
            lesson.player = player;
            lesson.finished = onFinished;
            lesson.book = new SessionBook(ticket);
            lesson.Build(samples);
            lesson.running = true;
            lesson.Log("session_start", null, null);
            player.Toast("ดูไฟให้ครบ 4 ประเภท: มองแท่น แล้วกด " + TrainingInput.UseLabel, 6f);
            return lesson;
        }

        private void Log(string type, string target, string result)
        {
            book.Event(time, type, "lesson_room", target, result);
        }

        private void Build(Dictionary<RuleCore.ExtinguisherType, GameObject> samples)
        {
            var wall = new Color(0.88f, 0.86f, 0.82f);
            var dark = new Color(0.15f, 0.15f, 0.15f);
            Transform r = transform;
            WorldKit.Box("Floor", r, new Vector3(0f, -0.1f, 0f), new Vector3(12.4f, 0.2f, 12.4f), new Color(0.5f, 0.52f, 0.56f));
            WorldKit.Box("Ceiling", r, new Vector3(0f, 3.6f, 0f), new Vector3(12.4f, 0.2f, 12.4f), new Color(0.93f, 0.93f, 0.93f));
            WorldKit.Box("WallN", r, new Vector3(0f, 1.75f, 6.1f), new Vector3(12.4f, 3.5f, 0.2f), wall);
            WorldKit.Box("WallS", r, new Vector3(0f, 1.75f, -6.1f), new Vector3(12.4f, 3.5f, 0.2f), wall);
            WorldKit.Box("WallW", r, new Vector3(-6.1f, 1.75f, 0f), new Vector3(0.2f, 3.5f, 12.4f), wall);
            WorldKit.Box("WallE", r, new Vector3(6.1f, 1.75f, 0f), new Vector3(0.2f, 3.5f, 12.4f), wall);
            Decor.Room(r, 0f, -6f, 6f, -6f, 6f, 0f, 0f, new Color(0.36f, 0.5f, 0.66f));
            Decor.Floor(r, new Vector3(0f, 0.006f, 0f), 12f, 12f, Decor.Pattern.Tile, new Color(0.76f, 0.79f, 0.83f));
            WorldKit.PointLight(r, new Vector3(0f, 3f, 0.5f), new Color(1f, 0.94f, 0.85f), 11f, 2.2f);
            foreach (float x in new[] { -2.5f, 2.5f })
                foreach (float z in new[] { -2.5f, 2.5f })
                    TrainingModels.Place("office:ceiling_lamp_1", r, new Vector3(x, 3.38f, z), 0f, new Vector3(1.4f, 0f, 0f), false);
            Decor.Window(r, new Vector3(-6f, 2.05f, 0f), Vector3.right, 2.2f, 1.3f, new Color(0.96f, 0.72f, 0.42f));
            Decor.Poster(r, new Vector3(6f, 1.95f, 2.6f), Vector3.left, "ใช้ถัง 4 ขั้น", "1  ดึงสลัก\n2  เล็งที่ฐานไฟ\n3  บีบคันฉีด\n4  ส่ายซ้าย-ขวา", new Color(0.8f, 0.2f, 0.15f));
            Decor.Poster(r, new Vector3(6f, 1.95f, -2.6f), Vector3.left, "ปลอดภัยไว้ก่อน", "• แจ้งเหตุก่อนดับ\n• มีทางหนีข้างหลัง\n• ไฟใหญ่ให้ออกทันที", new Color(0.12f, 0.5f, 0.3f));
            foreach (float x in new[] { -5.5f, 5.5f }) TrainingModels.Place("work:mesh_plant_b_01", r, new Vector3(x, 0f, -5.4f), 0f, new Vector3(0f, 1.7f, 0f));
            WorldKit.Label("บทเรียน L0: ประเภทไฟและถังดับเพลิง", r, new Vector3(0f, 3.05f, 5.98f), Vector3.forward, 0.26f, dark);

            for (int i = 0; i < RuleCore.ExtinguisherRules.AllClasses.Length; i++)
            {
                RuleCore.FireClass fire = RuleCore.ExtinguisherRules.AllClasses[i];
                float x = -4.5f + i * 3f;
                GameObject stand = WorldKit.Box("Station " + fire, r, new Vector3(x, 0.4f, 4f), new Vector3(1.4f, 0.8f, 1.1f), new Color(0.35f, 0.35f, 0.4f));
                WorldKit.Box("StationTop", r, new Vector3(x, 0.79f, 4f), new Vector3(1.46f, 0.03f, 1.16f), new Color(0.9f, 0.9f, 0.88f), false);
                WorldKit.Box("StationBand", r, new Vector3(x, 0.62f, 3.445f), new Vector3(1.4f, 0.2f, 0.012f), ClassColors[i], false);
                Decor.Shadow(r, new Vector3(x, 0f, 4f), 1.4f, 1.1f);
                // A tall invisible target, so looking at the flames works as well as looking at the stand.
                var reach = stand.AddComponent<BoxCollider>();
                reach.center = new Vector3(0f, 0.9f, 0f);
                reach.size = new Vector3(1f, 1.4f, 1f);
                AddFuel(r, fire, new Vector3(x, 0.8f, 4f));
                SceneryFire.Create("LessonFire " + fire, r, new Vector3(x, 0.95f, 4f), new Vector3(0.5f, 0f, 0.4f), 15f);
                WorldKit.Label(fire.ToString(), r, new Vector3(x, 2.65f, 5.95f), Vector3.forward, 0.45f, new Color(0.8f, 0.1f, 0.05f));
                WorldKit.Label(RuleCore.ExtinguisherRules.Examples(fire), r, new Vector3(x, 2.2f, 5.95f), Vector3.forward, 0.18f, dark);
                StageInteractable.Add(stand, "lesson_class_" + fire, "ดูข้อมูลไฟประเภท " + fire).Used = () => ShowClass(fire);
            }

            WorldKit.Box("SampleTable", r, new Vector3(0f, 0.375f, -4.4f), new Vector3(9.5f, 0.75f, 0.8f), new Color(0.6f, 0.45f, 0.3f));
            for (int i = 0; i < RuleCore.ExtinguisherRules.AllTypes.Length; i++)
            {
                RuleCore.ExtinguisherType type = RuleCore.ExtinguisherRules.AllTypes[i];
                float x = 3.75f - i * 1.5f; // left to right for someone facing the table
                WorldKit.Label(RuleCore.ExtinguisherRules.ThaiName(type), r, new Vector3(x, 1.95f + (i % 2) * 0.25f, -5.95f), Vector3.back, 0.15f, dark);
                GameObject target = WorldKit.Box("Sample " + type, r, new Vector3(x, 1.17f, -4.4f), new Vector3(0.5f, 0.9f, 0.5f), Color.white);
                target.GetComponent<Renderer>().enabled = false;
                StageInteractable.Add(target, "lesson_extinguisher_" + type, "ดูข้อมูล" + RuleCore.ExtinguisherRules.ThaiName(type)).Used = () => ShowExtinguisher(type);
                if (samples.TryGetValue(type, out GameObject sample))
                {
                    sample.SetActive(true);
                    sample.transform.SetPositionAndRotation(new Vector3(x, 0.75f + ExtinguisherLook.HalfHeight(sample), -4.4f), Quaternion.identity);
                }
            }

            GameObject exit = WorldKit.Box("ExitPanel", r, new Vector3(5.95f, 1.4f, 0f), new Vector3(0.1f, 1f, 1.6f), new Color(0.05f, 0.5f, 0.2f));
            WorldKit.Label("จบบทเรียน", r, new Vector3(5.88f, 1.4f, 0f), Vector3.right, 0.22f, Color.white);
            StageInteractable.Add(exit, "lesson_exit", "จบบทเรียน").Used = Complete;
        }

        private static readonly Color[] ClassColors =
        {
            new Color(0.25f, 0.64f, 0.3f), new Color(0.85f, 0.28f, 0.25f), new Color(0.18f, 0.44f, 0.84f), new Color(0.56f, 0.35f, 0.78f)
        };

        private static void AddFuel(Transform r, RuleCore.FireClass fire, Vector3 top)
        {
            switch (fire)
            {
                case RuleCore.FireClass.A:
                    if (TrainingModels.Place("home:newspapers", r, top, 20f, new Vector3(0.55f, 0f, 0f), false) != null) break;
                    WorldKit.Box("Paper", r, top + new Vector3(0f, 0.1f, 0f), new Vector3(0.5f, 0.2f, 0.4f), new Color(0.95f, 0.95f, 0.9f), false);
                    break;
                case RuleCore.FireClass.B:
                    WorldKit.Cylinder("ThinnerCan", r, top + new Vector3(0.4f, 0.2f, 0.25f), 0.25f, 0.4f, new Color(0.2f, 0.4f, 0.7f), false);
                    WorldKit.Box("Spill", r, top + new Vector3(0f, 0.01f, 0f), new Vector3(0.6f, 0.02f, 0.5f), new Color(0.3f, 0.3f, 0.2f), false);
                    break;
                case RuleCore.FireClass.C:
                    TrainingModels.Place("home:toaster", r, top + new Vector3(0.35f, 0f, 0.2f), 60f, default, false);
                    WorldKit.Box("PowerStrip", r, top + new Vector3(0f, 0.04f, 0f), new Vector3(0.6f, 0.08f, 0.12f), Color.white, false);
                    break;
                case RuleCore.FireClass.K:
                    WorldKit.Cylinder("Pan", r, top + new Vector3(0f, 0.05f, 0f), 0.6f, 0.1f, new Color(0.15f, 0.15f, 0.15f), false);
                    break;
            }
        }

        private void ShowClass(RuleCore.FireClass fire)
        {
            bool first = viewed.Add(fire);
            Log("lesson_view", "class_" + fire, first ? "first_view" : "repeat_view");
            Show(RuleCore.ExtinguisherRules.ThaiName(fire),
                "ตัวอย่าง: " + RuleCore.ExtinguisherRules.Examples(fire) +
                "\n\n<color=#7CE38B>ใช้ได้: " + RuleCore.ExtinguisherRules.SuitableText(fire) + "</color>" +
                "\n<color=#FF7B7B>ห้ามใช้ / ไม่เหมาะ: " + RuleCore.ExtinguisherRules.ForbiddenText(fire) + "</color>" +
                "\n\nดูแล้ว " + viewed.Count + "/4 ประเภท" + (viewed.Count == 4 ? "  ไปที่ป้ายเขียวด้านขวาเพื่อจบบทเรียน" : ""));
        }

        private void ShowExtinguisher(RuleCore.ExtinguisherType type)
        {
            Log("lesson_view", "extinguisher_" + type, null);
            Show(RuleCore.ExtinguisherRules.ThaiName(type),
                "ใช้กับไฟประเภท: " + RuleCore.ExtinguisherRules.SuitsClassesText(type) +
                "\n\nวิธีใช้ PASS: ดึงสลัก → เล็งหัวฉีดที่ฐานไฟ → บีบคันบังคับ → ส่ายหัวฉีดซ้าย-ขวา" +
                "\n\nใช้กับไฟขนาดเล็กเท่านั้น และต้องมีทางหนีอยู่ด้านหลังเสมอ");
        }

        private static void Show(string title, string body)
        {
            MenuPanel.Open(title, body, new List<MenuEntry> { new MenuEntry("ปิด", MenuPanel.CloseCurrent) }, MenuPanel.CloseCurrent);
        }

        private void Update()
        {
            if (!running) return;
            if (TrainingPause.IsPaused)
            {
                if (!pauseLogged) Log("pause", null, null);
                pauseLogged = true;
                pausedSeconds += Time.deltaTime;
                return;
            }
            if (pauseLogged)
            {
                pauseLogged = false;
                Log("resume", null, null);
            }
            time += Time.deltaTime;
            TrainingScoreboard.SetStatus("ดูแล้ว " + viewed.Count + "/4 ประเภท (ไม่คิดคะแนน)  |  พัก: " + TrainingInput.PauseLabel);
            if (TrainingInput.UsePressed && player.Target != null) player.Target.Used?.Invoke();
        }

        /// <summary>Leaving before all four were seen is allowed; the record says how many were (FR-01.02).</summary>
        private void Complete()
        {
            string seen = "viewed_" + viewed.Count + "_of_4";
            Log("lesson_complete", null, seen);
            running = false;
            string note = viewed.Count == 4 ? "ดูครบ 4 ประเภท" : "ดูไม่ครบ: " + viewed.Count + "/4 ประเภท";
            book.Finish(time, null, new RuleCore.StageEndState(), viewed.Count == 4 ? "completed" : "completed_partial", note, pausedSeconds,
                out bool stored, out string storeMessage);
            finished?.Invoke(note + "\nบทเรียน L0 ไม่คิดคะแนน\n\n" + (stored ? "บันทึกแล้ว" : storeMessage));
        }

        public void Abort(string source, string note)
        {
            if (!running) return;
            running = false;
            Log("session_abort", null, source);
            book.Finish(time, null, new RuleCore.StageEndState { Aborted = true }, "aborted", note, pausedSeconds, out _, out _);
        }

        private void OnDestroy()
        {
            Abort("scene_closed", "ออกจากฉากก่อนจบบทเรียน");
        }
    }
}
