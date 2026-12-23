using System.Collections.Generic;
using UnityEngine;
using RuleCore = VRFireSafety.Core;

namespace FireSafetyTraining
{
    /// <summary>
    /// Lives in the TrainingProgram scene. Builds the chosen place around the XR rig, the six extinguishers and
    /// the fire that the scene contains, starts the stage, and opens the menus.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class TrainingProgramDirector : MonoBehaviour
    {
        [SerializeField] private FireSimulation fire;

        private readonly Dictionary<RuleCore.ExtinguisherType, GameObject> extinguishers = new Dictionary<RuleCore.ExtinguisherType, GameObject>();
        private RuleCore.ScenarioInfo scenario;
        private LessonSession lesson;
        private bool aborted;

        public TrainingVenue Venue { get; private set; }
        public TrainingPlayer Player { get; private set; }
        public EvacuationSession Evacuation { get; private set; }
        public LessonSession Lesson => lesson;

        private void Awake()
        {
            TrainingRuleSettings.Current.ApplyReviews();
            scenario = TrainingProgram.Current;
            FindSceneObjects();

            Vector3 spawn = new Vector3(0f, 0.05f, 0f);
            float yaw = 0f;
            if (scenario == null)
            {
                BuildMenuRoom();
            }
            else if (scenario.Venue == RuleCore.Venue.LessonRoom)
            {
                spawn = LessonSession.Spawn;
            }
            else
            {
                Venue = TrainingVenue.Build(scenario);
                spawn = Venue.SpawnPosition;
                yaw = Venue.SpawnYaw;
                if (scenario.IsFire) PlaceFireAndRack();
            }
            Player = TrainingPlayer.Create(spawn, yaw);
            if (Player == null || Player.Head == null)
            {
                enabled = false; // the reason is in the log; without a camera nothing can be shown
                return;
            }
            Physics.SyncTransforms(); // colliders were just moved and their bounds are read in Start

            FireExtinguisherInventory.ProgramMode = true;
            FireExtinguisherInventory.HotbarVisible = scenario != null && scenario.IsFire;
            TrainingScoreboard.Header = scenario == null ? "" : scenario.Id + "  " + scenario.Title;
        }

        private void OnDestroy()
        {
            FireExtinguisherInventory.ProgramMode = false;
            FireExtinguisherInventory.HotbarVisible = true;
            TrainingScoreboard.Header = null;
            MenuPanel.CloseCurrent();
        }

        private void FindSceneObjects()
        {
            Decor.DayLight();
            foreach (SprayController c in FindObjectsByType<SprayController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                ExtinguisherTypeTag tag = c.GetComponent<ExtinguisherTypeTag>();
                if (tag == null) continue;
                Renderer look = c.GetComponentInChildren<Renderer>(true);
                if (WorldKit.BaseMaterial == null && look != null) WorldKit.BaseMaterial = look.sharedMaterial;
                Rigidbody rigidbody = c.GetComponent<Rigidbody>();
                if (rigidbody != null) rigidbody.isKinematic = true;
                ExtinguisherLook.Apply(c);
                extinguishers[ProposalRules.ToCore(tag.Type)] = c.gameObject;
                c.gameObject.SetActive(false);
            }
            if (fire == null) fire = FindFirstObjectByType<FireSimulation>(FindObjectsInactive.Include);
            if (fire != null && (scenario == null || !scenario.IsFire)) fire.gameObject.SetActive(false);
        }

        /// <summary>A calm room behind the main menu, with the six extinguishers on show.</summary>
        private void BuildMenuRoom()
        {
            var wall = new Color(0.9f, 0.88f, 0.84f);
            Decor.Room(transform, 0f, -5.9f, 5.9f, -5.9f, 5.9f, 0f, 0f, new Color(0.72f, 0.24f, 0.2f));
            Decor.Floor(transform, new Vector3(0f, 0.006f, 0f), 11.8f, 11.8f, Decor.Pattern.Tile, new Color(0.7f, 0.73f, 0.78f));
            WorldKit.Box("MenuCeiling", transform, new Vector3(0f, 4.05f, 0f), new Vector3(12f, 0.1f, 12f), new Color(0.95f, 0.95f, 0.95f));
            WorldKit.PointLight(transform, new Vector3(0f, 3.2f, 1.5f), new Color(1f, 0.93f, 0.82f), 11f, 2.4f);
            foreach (float x in new[] { -2.5f, 2.5f }) TrainingModels.Place("office:ceiling_lamp_1", transform, new Vector3(x, 3.88f, 2.5f), 0f, new Vector3(1.4f, 0f, 0f), false);
            foreach (float x in new[] { -4.9f, 4.9f }) TrainingModels.Place("work:mesh_plant_b_01", transform, new Vector3(x, 0f, 5.1f), x * 20f, new Vector3(0f, 1.9f, 0f));
            Decor.Window(transform, new Vector3(-5.9f, 2.1f, 2.6f), Vector3.right, 2f, 1.4f, new Color(0.96f, 0.72f, 0.42f));
            Decor.Window(transform, new Vector3(5.9f, 2.1f, 2.6f), Vector3.left, 2f, 1.4f, new Color(0.96f, 0.72f, 0.42f));
            WorldKit.Box("MenuFloor", transform, new Vector3(0f, -0.1f, 0f), new Vector3(12f, 0.2f, 12f), new Color(0.3f, 0.33f, 0.38f));
            WorldKit.Box("MenuWallN", transform, new Vector3(0f, 2f, 6f), new Vector3(12.2f, 4f, 0.2f), wall);
            WorldKit.Box("MenuWallS", transform, new Vector3(0f, 2f, -6f), new Vector3(12.2f, 4f, 0.2f), wall);
            WorldKit.Box("MenuWallW", transform, new Vector3(-6f, 2f, 0f), new Vector3(0.2f, 4f, 12.2f), wall);
            WorldKit.Box("MenuWallE", transform, new Vector3(6f, 2f, 0f), new Vector3(0.2f, 4f, 12.2f), wall);
            WorldKit.Box("MenuShelf", transform, new Vector3(0f, 0.3f, 4.6f), new Vector3(8f, 0.6f, 0.7f), new Color(0.62f, 0.45f, 0.3f));
            int i = 0;
            foreach (GameObject item in extinguishers.Values)
            {
                item.SetActive(true);
                item.transform.SetPositionAndRotation(new Vector3(-3.25f + 1.3f * i++, 0.6f + ExtinguisherLook.HalfHeight(item), 4.6f), Quaternion.Euler(0f, 25f, 0f));
            }
        }

        private void PlaceFireAndRack()
        {
            if (fire == null || fire.GetComponent<FireTypeTag>() == null) return; // StartFire reports it
            // The hit box starts 5 cm below the fire object, so lift it: the aim zone is measured from the fuel.
            fire.transform.SetPositionAndRotation(Venue.FirePosition + Vector3.up * 0.05f, Quaternion.identity);
            fire.GetComponent<FireTypeTag>().SetType(ToGame(scenario.FireClass));
            Transform flames = fire.transform.Find("ImportedFireVFX");
            if (flames != null) flames.localPosition = new Vector3(0f, 0.15f, 0f); // the flames start at the fuel, not above it
            fire.gameObject.SetActive(true);

            RuleCore.ExtinguisherType[] rack = RuleCore.ExtinguisherRules.RackFor(scenario.FireClass);
            for (int i = 0; i < rack.Length; i++)
            {
                if (!extinguishers.TryGetValue(rack[i], out GameObject item)) continue;
                float halfHeight = ExtinguisherLook.HalfHeight(item);
                item.transform.SetPositionAndRotation(Venue.RackSlots[i] + Vector3.up * halfHeight, Quaternion.Euler(0f, -90f, 0f));
                item.SetActive(true);
                WorldKit.Label(RuleCore.ExtinguisherRules.ThaiName(rack[i]).Replace("คาร์บอนไดออกไซด์ (CO2)", " CO2"), Venue.Root,
                    Venue.RackSlots[i] + new Vector3(0.27f, 1.12f + (i % 2) * 0.17f, 0f), Vector3.right, 0.11f, new Color(0.15f, 0.15f, 0.15f));
            }
        }

        private static FireType ToGame(RuleCore.FireClass fireClass)
        {
            switch (fireClass)
            {
                case RuleCore.FireClass.A: return FireType.ClassA;
                case RuleCore.FireClass.B: return FireType.ClassB;
                case RuleCore.FireClass.C: return FireType.ClassC;
                default: return FireType.ClassF; // this game calls class K "F"
            }
        }

        private void Start()
        {
            if (scenario == null) TrainingMenus.FreshMain();
            else if (scenario.IsFire) StartFire();
            else if (scenario.IsEvacuation)
                Evacuation = EvacuationSession.Begin(Venue, Player, TrainingProgram.Ticket(), TrainingProgram.AlarmRaised, ShowResult);
            else
                lesson = LessonSession.Begin(Player, TrainingProgram.Ticket(), extinguishers, ShowResult);
        }

        // ---------------------------------------------------------------- fire stages

        private void StartFire()
        {
            bool started = ProposalTrainingSession.StartStage(gameObject.scene, new FireStageConfig
            {
                Ticket = TrainingProgram.Ticket(),
                Title = scenario.Id + "  " + scenario.Title,
                Mission = Mission(scenario.Id),
                CanConfirm = () => Player.Target == null,
                Zone = () => Venue.ZoneAt(Player.Feet),
                ContinueLabel = ContinueLabel,
                Continue = ContinueAfterFire,
                Evacuate = text => TrainingProgram.GoToEvacuation(ProposalTrainingSession.Active.AlarmRaised, text),
                Leave = TrainingProgram.GoToMenu
            });
            if (!started)
            {
                Debug.LogError("Training program: the scene has no fire or no extinguishers for " + scenario.Id);
                TrainingMenus.Main(0, "เปิดด่านไม่ได้: ฉากไม่มีไฟหรือถังดับเพลิง");
                return;
            }

            Venue.AlarmButton.Used = () =>
            {
                ProposalTrainingSession session = ProposalTrainingSession.Active;
                if (session == null || session.AlarmRaised) return;
                session.RaiseAlarm();
                if (!session.AlarmRaised) return;
                Venue.Alarm.Ring();
                Player.Toast("แจ้งเหตุแล้ว");
            };
            Venue.RoomDoor.Interactable.Prompt = "ออกทางประตู (อพยพ)";
            Venue.RoomDoor.Interactable.Used = () =>
            {
                ProposalTrainingSession session = ProposalTrainingSession.Active;
                if (session == null) return;
                session.LogUse("room_door", "asks_to_evacuate");
                session.AskEvacuate();
            };
            if (Venue.Breaker != null) Venue.Breaker.Used = () =>
            {
                ProposalTrainingSession session = ProposalTrainingSession.Active;
                if (session == null) return;
                session.LogUse("breaker", "switched_off");
                // Whether this changes the fire class is a question for the expert (section 3.6 (2)).
                Player.Toast("ตัดไฟแล้ว แต่ยังให้ถือว่าเป็นไฟประเภท C ห้ามใช้น้ำหรือโฟม", 5f);
            };
        }

        private static string Mission(string id)
        {
            switch (id)
            {
                case "F1": return "กระดาษและโต๊ะไม้ในห้องเรียนลุกไหม้ ใกล้ผ้าม่าน";
                case "F2": return "ทินเนอร์หกบนพื้นห้องเก็บของสำนักงานและลุกไหม้";
                case "F3": return "ปลั๊กพ่วงและเครื่องใช้ไฟฟ้าบนโต๊ะทำงานลุกไหม้";
                case "F4": return "น้ำมันทอดในกระทะของครัวหอพักลุกไหม้";
                default: return "";
            }
        }

        private string ContinueLabel()
        {
            RuleCore.ScenarioInfo next = TrainingProgram.NextInPlan();
            return next != null ? "ไปด่าน " + next.Id : "ฝึกด่านนี้อีกครั้ง";
        }

        private void ContinueAfterFire()
        {
            if (TrainingProgram.IsEvaluation) TrainingProgram.GoToNextInPlan();
            else TrainingProgram.Repeat();
        }

        // ---------------------------------------------------------------- result, pause, abort

        /// <summary>After a fire stage that led here, its own result comes first, then this one (FR-04.05).</summary>
        private void ShowResult(string text)
        {
            if (TrainingProgram.FireResult == null) ShowOwnResult(text);
            else MenuPanel.Open("ผลด่าน " + TrainingProgram.FireResultId, TrainingProgram.FireResult,
                new List<MenuEntry> { new MenuEntry("ดูผลด่าน " + scenario.Id, () => ShowOwnResult(text)) });
        }

        private void ShowOwnResult(string text)
        {
            var items = new List<MenuEntry>();
            RuleCore.ScenarioInfo next = TrainingProgram.NextInPlan();
            if (next != null) items.Add(new MenuEntry("ไปด่าน " + next.Id, TrainingProgram.GoToNextInPlan));
            else if (TrainingProgram.IsEvaluation) text += "\n\nจบชุดประเมินแล้ว ขอบคุณ ถอดแว่นและแจ้งผู้ประเมินได้เลย";
            else items.Add(new MenuEntry("ฝึกด่านนี้อีกครั้ง", TrainingProgram.Repeat));
            items.Add(new MenuEntry("กลับเมนู", TrainingProgram.GoToMenu));
            MenuPanel.Open("ผลด่าน " + scenario.Id, text, items);
        }

        private bool IsStageRunning()
        {
            if (scenario == null || aborted) return false;
            if (lesson != null) return lesson.IsRunning;
            if (Evacuation != null) return Evacuation.IsRunning;
            ProposalTrainingSession session = ProposalTrainingSession.Active;
            return session != null && session.HasBegun && !session.IsFinished;
        }

        private void Update()
        {
            if (Venue != null && Venue.SpreadFire != null && ProposalTrainingSession.Active != null)
            {
                // From level 60 the fire is seen to reach what can burn next to it, e.g. the curtain (section 3.6 (6)).
                float level = (float)ProposalTrainingSession.Active.FireLevel;
                Venue.SpreadFire.SetLevel(level >= TrainingRuleSettings.Current.evacuateLevel ? level : 0f);
            }

            if (scenario == null || TrainingPause.IsPaused) return;
            // EvacuationSession and LessonSession read the use button themselves; the fire session only confirms with it.
            if (scenario.IsFire && Player.Target != null && TrainingInput.UsePressed)
            {
                TrainingInput.TakeUse();
                Player.Target.Used?.Invoke();
            }
            if (!TrainingInput.PausePressed) return;
            if (IsStageRunning()) TrainingMenus.Pause(Abort);
            else if (ProposalTrainingSession.Active != null && !ProposalTrainingSession.Active.HasBegun)
                TrainingProgram.GoToMenu(); // still reading the introduction: nothing to stop
        }

        /// <summary>Stops at once, without asking why (FR-05.02).</summary>
        public void Abort()
        {
            if (!IsStageRunning()) return;
            aborted = true;
            RuleCore.SessionRecord record;
            if (lesson != null) { lesson.Abort("trainee"); record = lesson.Record; }
            else if (Evacuation != null) { Evacuation.Abort("trainee"); record = Evacuation.Record; }
            else { ProposalTrainingSession.Active.Abort("trainee"); record = ProposalTrainingSession.Active.Record; }
            TrainingMenus.Aborted(record);
        }
    }
}
