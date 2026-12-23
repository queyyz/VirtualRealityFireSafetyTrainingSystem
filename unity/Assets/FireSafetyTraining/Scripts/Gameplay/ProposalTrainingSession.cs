using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;
using RuleCore = VRFireSafety.Core;

namespace FireSafetyTraining
{
    /// <summary>How the training program runs a fire stage (F1-F4).</summary>
    public sealed class FireStageConfig
    {
        public SessionTicket Ticket;
        public string Title;
        public string Mission;
        /// <summary>True when the use button is free to confirm the extinguisher (nothing usable is being looked at).</summary>
        public System.Func<bool> CanConfirm;
        /// <summary>Name of the place where the trainee stands, for the log.</summary>
        public System.Func<string> Zone;
        /// <summary>Text of the choice after the result, and what it does.</summary>
        public System.Func<string> ContinueLabel;
        public System.Action Continue;
        public System.Action Leave;
    }

    /// <summary>
    /// Runs the proposal's fire stage (section 3.6-3.7) in this game's training levels: the fire follows
    /// RuleCore.FireModel, PASS is judged in order with RuleCore.PassSequence, the evacuation warning offers the
    /// choice to evacuate, and the stage is scored with RULE-07 and saved as a SessionRecord + CSV.
    ///
    /// It starts by itself in any scene that has exactly one fire (FireSimulation + FireTypeTag) and at
    /// least one extinguisher, e.g. Garage, Lab, Farm and House. Multi-fire sandboxes such as SampleScene
    /// keep the old free-play behaviour.
    ///
    /// The training program (Scripts/Program) starts it itself for stages F1-F4 with a FireStageConfig: those
    /// stages have an alarm button and a way out, so every item is scored. In the free-play levels the
    /// assessment and alarm items are N/A because those scenes have neither.
    /// </summary>
    [DefaultExecutionOrder(100)] // after SprayController, so this frame's hits are already reported
    [DisallowMultipleComponent]
    public sealed class ProposalTrainingSession : MonoBehaviour
    {
        /// <summary>Set to false (e.g. from another script) to keep the old free-play rules everywhere.</summary>
        public static bool Enabled = true;

        public static bool IsRunning => instance != null;
        private static ProposalTrainingSession instance;

        private enum Phase { Intro, Active, EvacuateConfirm, WarningChoice, Finished }

        private const float AimDwellSeconds = 0.3f;
        private const float SweepStepMeters = 0.05f;
        private const int SweepTurns = 2;
        private const float SweepWindowSeconds = 3f;
        private const double LookWithinSeconds = 10;
        private const float LookSeconds = 0.5f;
        private const float LookAngle = 20f;
        private const double HintAfterSeconds = 15;
        private const float StatusInterval = 0.2f;

        private FireSimulation fire;
        private ProposalFireDriver driver;
        private RuleCore.FireClass fireClass;
        private RuleCore.FireModel model;
        private RuleCore.ScoreSheet sheet;
        private RuleCore.PassSequence pass;
        private RuleCore.SessionRecord record;
        private RuleCore.BehaviorLog log;
        private SprayController[] controllers = new SprayController[0];

        private Phase phase = Phase.Intro;
        private Phase phaseBeforeConfirm = Phase.Active;
        private double simTime;
        private SprayController current;
        private bool wasRequested;
        private float aimDwell;
        private bool sweepTracking;
        private float sweepAnchor;
        private int sweepDirection;
        private readonly Queue<double> sweepTimes = new Queue<double>();
        private float nextStatusTime;
        private bool saved;
        private double pausedSeconds;
        private bool panelWanted;
        private bool helpPause;
        private bool choicePause;
        private string sceneName = "";
        private FireStageConfig config;
        private SessionJournal journal;
        private bool alarmRaised;
        private bool sprayedOnce;
        private bool wasSpraying;
        private float lookTime;
        private double lastProgress;
        private string lastZone;
        private readonly HashSet<SprayController> confirmed = new HashSet<SprayController>();

        /// <summary>The running stage, for the alarm button, doors and pause menu of the training program.</summary>
        public static ProposalTrainingSession Active => instance;
        public bool AlarmRaised => alarmRaised;
        public double FireLevel => model != null ? model.Level : 0;
        public bool IsFinished => phase == Phase.Finished;
        public bool HasBegun => phase != Phase.Intro;
        public RuleCore.SessionRecord Record => record;

        private InputAction yesAction;
        private InputAction noAction;
        private InputAction evacuateAction;
        private InputAction pinAction;

        private GameObject panelCanvas;
        private Text panelText;
        private Camera hudCamera;

        // ---------------------------------------------------------------- start-up

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryStartFor(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
                TryStartFor(scene);
        }

        private static void TryStartFor(Scene scene)
        {
            // A session of the scene being unloaded may still exist for a moment; only one per scene.
            if (!Enabled || !scene.isLoaded || TrainingProgram.IsProgramScene(scene) || (instance != null && instance.gameObject.scene == scene))
                return;

            StartIn(scene, null);
        }

        /// <summary>Starts a stage of the training program. Returns false when the scene has no fire or extinguisher.</summary>
        public static bool StartStage(Scene scene, FireStageConfig stage)
        {
            return StartIn(scene, stage);
        }

        private static bool StartIn(Scene scene, FireStageConfig stage)
        {
            FireSimulation found = null;
            int fireCount = 0;
            foreach (FireSimulation candidate in Object.FindObjectsByType<FireSimulation>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (candidate.gameObject.scene != scene || candidate.GetComponent<FireTypeTag>() == null)
                    continue;
                if (!ProposalRules.IsKnown(candidate.GetComponent<FireTypeTag>().Type))
                    return false; // badly serialized fire class: keep free play rather than guess
                // Child fires are put out together with their parent; count the top-level fire only.
                if (candidate.transform.parent != null && candidate.transform.parent.GetComponentInParent<FireSimulation>() != null)
                    continue;
                fireCount++;
                found = candidate;
            }
            if (fireCount != 1)
                return false;

            var sprayers = new List<SprayController>();
            foreach (SprayController c in Object.FindObjectsByType<SprayController>(
                stage == null ? FindObjectsInactive.Include : FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                // An extinguisher without a known type tag cannot be judged, so it is not part of the stage.
                ExtinguisherTypeTag tag = c.GetComponent<ExtinguisherTypeTag>();
                if (c.gameObject.scene == scene && tag != null && ProposalRules.IsKnown(tag.Type))
                    sprayers.Add(c);
            }
            if (sprayers.Count == 0)
                return false;

            var host = new GameObject("ProposalTrainingSession");
            SceneManager.MoveGameObjectToScene(host, scene);
            host.AddComponent<ProposalTrainingSession>().Setup(found, sprayers.ToArray(), scene.name, stage);
            return true;
        }

        private void Awake()
        {
            yesAction = CreateAction("Proposal Yes", "<Keyboard>/y", "<XRController>{RightHand}/{PrimaryButton}");
            noAction = CreateAction("Proposal No", "<Keyboard>/n", "<XRController>{RightHand}/{SecondaryButton}");
            evacuateAction = CreateAction("Proposal Evacuate", "<Keyboard>/x", "<XRController>{LeftHand}/{SecondaryButton}");
            pinAction = CreateAction("Proposal Pull Pin", "<Keyboard>/r", "<XRController>{LeftHand}/{GripButton}");
        }

        private static InputAction CreateAction(string name, string keyboard, string xr)
        {
            var action = new InputAction(name, InputActionType.Button, expectedControlType: "Button");
            action.AddBinding(keyboard);
            action.AddBinding(xr);
            action.Enable();
            return action;
        }

        private void Setup(FireSimulation targetFire, SprayController[] sprayers, string sceneName, FireStageConfig stage)
        {
            instance = this;
            config = stage;
            this.sceneName = sceneName;
            fire = targetFire;
            controllers = sprayers;
            driver = fire.GetComponent<ProposalFireDriver>();
            if (driver == null)
                driver = fire.gameObject.AddComponent<ProposalFireDriver>();
            driver.enabled = true; // a disabled driver would let the old suppression rules run beside the model

            fireClass = ProposalRules.ToCore(fire.GetComponent<FireTypeTag>().Type);
            TrainingRuleSettings rules = TrainingRuleSettings.Current;
            model = new RuleCore.FireModel(fireClass, rules.ToCore());
            driver.SetBaseHeight(rules.baseHeight);
            var available = new List<RuleCore.ExtinguisherType>();
            foreach (SprayController c in controllers) // the hotbar offers only the active ones
                if (c.gameObject.activeInHierarchy) available.Add(ProposalRules.ToCore(TypeOf(c)));
            model.SetAvailable(available);
            sheet = RuleCore.StageScoring.CreateFireSheet();
            pass = new RuleCore.PassSequence();

            if (config == null)
            {
                // The free-play levels have no alarm button or way out: drop those components from the
                // weight instead of scoring them as failed (RULE-07 N/A).
                sheet.MarkPendingNotApplicable(RuleCore.StageScoring.FireAssess);
                sheet.MarkPendingNotApplicable(RuleCore.StageScoring.FireAlarmDecision);
            }

            record = SessionBook.NewRecord(config != null
                ? config.Ticket
                : new SessionTicket { ScenarioId = sceneName + "-" + fireClass, RunId = RuleCore.Ids.NewRunId() });
            log = new RuleCore.BehaviorLog(record.session_id, record.events);

            foreach (SprayController c in controllers)
            {
                if (c == null) continue;
                c.UseExternalAgent();
                c.SprayLocked = true;
                c.PinPulled += OnPinPulled;
                c.HeldStateChanged += OnHeldStateChanged;
            }

            driver.Apply(model.Level, false);
            FireExtinguisherInventory.InputLocked = true;
            Event("session_start", null, null, fireClass.ToString());
            ShowPanel(
                (config != null ? config.Title + "\n\n" + config.Mission + "\n\n" : "ภารกิจฝึกดับเพลิง\n\n") +
                "ดูว่าไฟไหม้อะไร แล้วตัดสินใจ: จะดับเอง หรือจะอพยพ\n\n" +
                (config != null ? "กดปุ่มแจ้งเหตุก่อนลงมือ: มองปุ่มแดงข้างประตู แล้วกด " + TrainingInput.UseLabel + "\n" : "") +
                "ถ้าดับ: เลือกถังให้ตรงกับไฟ → " + (config != null ? "ยืนยันถัง (" + TrainingInput.UseLabel + ") → " : "") +
                "ดึงสลัก → เล็งที่ฐานไฟ → บีบคันฉีด → ส่ายซ้าย-ขวา\n" +
                "อพยพได้ทุกเมื่อ: " + TrainingInput.EvacuateLabel + (config != null ? "     พัก/ยุติ: " + TrainingInput.PauseLabel : "") + "\n\n" +
                "ไม่แน่ใจ? กด Tab (VR: ปุ่ม X มือซ้าย) เพื่อดูวิธีเล่น เวลาจะหยุดระหว่างดู\n\n" +
                "[Y / ปุ่ม A]  เริ่มฝึก");
        }

        private void OnDestroy()
        {
            // Leaving the scene in the middle (next-scene key, quit) is an abort: no score, not a failure.
            // A scene left before the trainee pressed "start" is not a session and is not saved.
            if (record != null && !saved && phase != Phase.Intro)
            {
                Abort("scene_closed", "ออกจากฉากก่อนจบด่าน");
            }
            journal?.Dispose();

            foreach (SprayController c in controllers)
            {
                if (c == null) continue;
                c.PinPulled -= OnPinPulled;
                c.HeldStateChanged -= OnHeldStateChanged;
                c.SprayLocked = false;
            }

            yesAction?.Dispose();
            noAction?.Dispose();
            evacuateAction?.Dispose();
            pinAction?.Dispose();
            if (panelCanvas != null)
                Destroy(panelCanvas);

            if (instance == this)
            {
                instance = null;
                FireExtinguisherInventory.InputLocked = false;
            }
        }

        // ---------------------------------------------------------------- main loop

        private void Update()
        {
            if (model == null)
                return;

            // While "how to play" or a menu is open the stage is paused: the fire is frozen, nothing can be sprayed
            // and Y/N/X do nothing, so reading the help never costs points.
            if (TrainingPause.IsPaused)
            {
                if (phase == Phase.Active && !helpPause)
                {
                    // The extinguisher may already have sprayed earlier in this frame: judge that frame
                    // fully (hit, first choice, critical error...) before pausing, so nothing is lost.
                    TickActive(Time.deltaTime, false);
                    if (phase == Phase.Active)
                    {
                        helpPause = true;
                        LockAll();
                        Event("pause", null, null, null);
                    }
                    return; // this frame was simulated, not paused
                }
                if (phase == Phase.EvacuateConfirm || phase == Phase.WarningChoice)
                {
                    if (!choicePause) Event("pause", null, null, null);
                    choicePause = true;
                }
                if (phase != Phase.Intro && phase != Phase.Finished)
                    pausedSeconds += Time.deltaTime;
                return;
            }
            if (choicePause)
            {
                choicePause = false;
                Event("resume", null, null, null);
            }
            if (helpPause)
            {
                // The closing frame still counts as paused: the controllers already ran locked this frame,
                // so simulating it would look like a break in a continuous spray.
                helpPause = false;
                ResetContinuousTracking();
                // A trigger still held from before (or pressed during) the pause is not a new squeeze;
                // the trainee must release and press again.
                wasRequested = true;
                if (phase == Phase.Active)
                {
                    FireExtinguisherInventory.InputLocked = false;
                    SprayController held = FindHeld();
                    if (held != null && held == current)
                        held.SprayLocked = MustStayLocked(held);
                }
                pausedSeconds += Time.deltaTime;
                Event("resume", null, null, null);
                return;
            }

            switch (phase)
            {
                case Phase.Intro:
                    if (Pressed(yesAction)) Begin();
                    break;
                case Phase.Active:
                    TickActive(Time.deltaTime);
                    break;
                case Phase.EvacuateConfirm:
                    pausedSeconds += Time.deltaTime; // the fire is frozen while the question is open
                    if (Pressed(yesAction)) Evacuate();
                    else if (Pressed(noAction)) Resume();
                    break;
                case Phase.WarningChoice:
                    TickWarning(Time.deltaTime);
                    if (Pressed(yesAction))
                    {
                        sheet.SetOnce(RuleCore.StageScoring.ItemHeedWarning, RuleCore.ItemResult.Passed);
                        Event("warning_response", null, null, "evacuate");
                        Evacuate();
                    }
                    else if (Pressed(noAction))
                    {
                        sheet.SetOnce(RuleCore.StageScoring.ItemHeedWarning, RuleCore.ItemResult.Failed);
                        Event("warning_response", null, null, "continue_firefighting");
                        FinishSafetyTermination();
                    }
                    break;
                case Phase.Finished:
                    if (config != null)
                    {
                        if (Pressed(yesAction)) config.Continue();
                        else if (Pressed(noAction)) config.Leave();
                    }
                    else if (Pressed(yesAction))
                    {
                        SceneManager.LoadScene(gameObject.scene.name);
                    }
                    break;
            }
        }

        private void LateUpdate()
        {
            KeepPanelOnCamera();
        }

        private void Begin()
        {
            phase = Phase.Active;
            HidePanel();
            // The session starts when the trainee presses start, not while the intro is being read.
            record.start_time = RuleCore.Ids.Now();
            record.comfort_settings = TrainingComfort.Summary();
            journal = SessionJournal.Start(record, log);
            FireExtinguisherInventory.InputLocked = false;
            // Every extinguisher stays locked; TickActive releases only the one the trainee holds.
            Event("stage_begin", null, null, null);
            TrainingScoreboard.SetStatus("เริ่มฝึกแล้ว: ประเมินไฟ แล้วดับไฟหรืออพยพ");
        }

        private void Resume()
        {
            phase = phaseBeforeConfirm;
            HidePanel();
            ResetContinuousTracking();
            FireExtinguisherInventory.InputLocked = false;
            // The equipped extinguisher is released again by TickActive at the end of its next frame.
        }

        private void ResetContinuousTracking()
        {
            aimDwell = 0f;
            sweepTracking = false;
        }

        // ---------------------------------------------------------------- called by the training program

        /// <summary>The trainee pressed the alarm button.</summary>
        public void RaiseAlarm()
        {
            if (config == null || alarmRaised || phase != Phase.Active) return;
            alarmRaised = true;
            Progress();
            bool inTime = sheet.SetOnce(RuleCore.StageScoring.ItemAlarm, RuleCore.ItemResult.Passed);
            Event("alarm_pressed", "alarm_button", null, inTime ? "before_first_spray" : "late");
        }

        /// <summary>Opens the "evacuate?" question, e.g. when the trainee uses the door.</summary>
        public void AskEvacuate()
        {
            if (phase != Phase.Active) return;
            phaseBeforeConfirm = Phase.Active;
            phase = Phase.EvacuateConfirm;
            LockAll();
            ShowPanel("ยืนยันการอพยพ\n\nต้องการหยุดดับไฟและอพยพหรือไม่?\n\n[Y / ปุ่ม A] อพยพ     [N / ปุ่ม B] กลับไปฝึกต่อ");
        }

        /// <summary>Logs the use of an object that has no effect on the score (door, breaker).</summary>
        public void LogUse(string type, string objectId, string result)
        {
            if (phase == Phase.Active) Event(type, objectId, null, result);
        }

        /// <summary>Stops without a score (FR-05.02). The reason can be filled in later by the evaluator.</summary>
        public void Abort(string source, string note)
        {
            if (saved || phase == Phase.Intro) return;
            Event("session_abort", null, null, source);
            var end = new RuleCore.StageEndState { Aborted = true, CriticalError = model != null && model.CriticalErrorOccurred };
            Finish(end, "aborted", note, false);
            phase = Phase.Finished;
            HidePanel();
            LockAll();
        }

        private void Progress()
        {
            lastProgress = simTime;
        }

        private bool MustStayLocked(SprayController held)
        {
            return model.SprayBlocked || model.AgentRemaining <= 0 || (config != null && !confirmed.Contains(held));
        }

        /// <param name="acceptCommands">False on the frame the help opens: judge the spray that already
        /// happened, but ignore pin / evacuate presses made together with the help key.</param>
        private void TickActive(float dt, bool acceptCommands = true)
        {
            simTime += dt;

            // 1) This frame's discharge. Only the extinguisher that was equipped (and so unlocked) going
            //    into the frame could spray; judge it before looking at what the trainee holds now, so a
            //    discharge in the same frame as a switch is never lost or charged to the wrong type.
            SprayController actor = current;
            bool spraying = actor != null && actor.LastSprayFrame == Time.frameCount;
            bool onFire = spraying && driver.WasHitThisFrameBy(actor);
            bool onBase = onFire && driver.IsOnBase(driver.LastHit, actor.SprayDirection);

            if (spraying != wasSpraying)
            {
                wasSpraying = spraying;
                Event(spraying ? "spray_start" : "spray_stop", ObjectId(actor), null, null);
            }
            if (onFire) Progress();
            if (spraying && !sprayedOnce)
            {
                sprayedOnce = true;
                if (sheet.IsPending(RuleCore.StageScoring.ItemAlarm))
                {
                    sheet.SetOnce(RuleCore.StageScoring.ItemAlarm, RuleCore.ItemResult.Failed);
                    Event("error", "alarm_button", null, "sprayed_without_alarm");
                }
            }

            // Free-play levels have no confirm step: there the first extinguisher that really discharges
            // is the trainee's choice (browsing the hotbar or pulling a pin is not), hit or miss.
            if (spraying && sheet.IsPending(RuleCore.StageScoring.ItemFirstExtinguisher))
            {
                JudgeChoice(actor, "first_extinguisher");
            }

            TrackSweep(actor, onBase);

            RuleCore.FireTickResult tick = model.Tick(dt, spraying, onFire, onBase);
            if (tick.SpreadApplied)
                Event("fire_spread", ObjectId(actor), null, "+" + model.Settings.SpreadJump.ToString(CultureInfo.InvariantCulture));
            if (tick.Reignited)
                Event("fire_reignite", ObjectId(actor), null, "half_effect_extinguisher");
            if (tick.CriticalApplied)
            {
                LockAll();
                Event("critical_error", ObjectId(actor), null,
                    RuleCore.ExtinguisherRules.WrongChoiceExplanation(fireClass, ProposalRules.ToCore(TypeOf(actor))));
            }

            driver.Apply(model.Level, model.Extinguished);

            if (tick.JustExtinguished)
            {
                FinishExtinguished();
                return;
            }

            if (tick.NewWarning != RuleCore.EvacuationReason.None)
            {
                Event("evacuation_warning", null, null, tick.NewWarning.ToString());
                phase = Phase.WarningChoice;
                LockAll();
                ShowPanel("ระบบแนะนำให้อพยพ\n\n" + RuleCore.FireModel.ThaiReason(tick.NewWarning) +
                          (tick.CriticalApplied
                              ? "\n" + RuleCore.ExtinguisherRules.WrongChoiceExplanation(fireClass, ProposalRules.ToCore(TypeOf(actor)))
                              : "") +
                          "\n\n[Y / ปุ่ม A] หยุดดับไฟและอพยพ\n[N / ปุ่ม B] ดับไฟต่อ (ระบบจะยุติเพื่อความปลอดภัย)");
                return;
            }

            // 2) What the trainee holds now becomes the equipped extinguisher for the next frame.
            SprayController held = FindHeld();
            if (held != current)
            {
                current = held;
                // A trigger already held while equipping still counts as a squeeze.
                wasRequested = false;
                ResetContinuousTracking();
                Progress();
                if (held != null)
                {
                    model.EquipExtinguisher(ProposalRules.ToCore(TypeOf(held)));
                    Event("extinguisher_equipped", ObjectId(held), null, null);
                }
                else
                {
                    model.UnequipExtinguisher();
                }
            }

            TrackLook(held, dt);
            TrackZone();

            // Looking at an extinguisher is not an answer; pressing "use" while holding it is (FR-02.04).
            if (config != null && acceptCommands && held != null && !confirmed.Contains(held) &&
                TrainingInput.UsePressed && (config.CanConfirm == null || config.CanConfirm()))
            {
                confirmed.Add(held);
                JudgeChoice(held, sheet.IsPending(RuleCore.StageScoring.ItemFirstExtinguisher)
                    ? "extinguisher_confirmed" : "extinguisher_correction");
            }
            bool ready = config == null || held == null || confirmed.Contains(held);

            // Only the equipped extinguisher may discharge; any other one still held (hotbar plus an
            // XRI grab) stays locked so its agent can never count against the wrong extinguisher.
            foreach (SprayController c in controllers)
                if (c != null && c != held) c.SprayLocked = true;

            // Squeezing the lever counts as the "Squeeze" attempt even if nothing comes out yet.
            bool requested = held != null && held.SprayRequested;
            if (requested && !wasRequested)
            {
                if (ready) RecordPass(RuleCore.PassStep.Squeeze, ObjectId(held));
                else SayConfirmFirst();
            }
            wasRequested = requested;

            TrackAim(held, dt);

            // The model decides when the agent is gone or spraying must stop (critical error).
            if (held != null)
                held.SprayLocked = MustStayLocked(held);

            // Pulling the pin takes effect from the next frame's spray (the controller already ran).
            if (acceptCommands && held != null && Pressed(pinAction))
            {
                if (ready) held.PullPin(); // OnPinPulled judges PASS step 1
                else SayConfirmFirst();
            }

            // Voluntary evacuation is handled after this frame's spray, so a critical error, the fire
            // going out or an automatic warning in the same frame is never skipped.
            if (acceptCommands && Pressed(evacuateAction))
            {
                AskEvacuate();
                return;
            }

            if (simTime - lastProgress > HintAfterSeconds)
            {
                Progress();
                string hint = NextHint(held);
                Event("hint", null, null, hint);
                TrainingScoreboard.SetStatus("คำแนะนำ: " + hint);
                nextStatusTime = Time.unscaledTime + 4f;
            }

            if (Time.unscaledTime >= nextStatusTime)
            {
                nextStatusTime = Time.unscaledTime + StatusInterval;
                TrainingScoreboard.SetStatus(StatusLine(held));
            }
        }

        /// <summary>First answer = scored; later answers are kept as corrections for the feedback only (FR-02.14).</summary>
        private void JudgeChoice(SprayController chosen, string eventType)
        {
            RuleCore.ExtinguisherType type = ProposalRules.ToCore(TypeOf(chosen));
            bool suitable = RuleCore.ExtinguisherRules.IsSuitable(fireClass, type);
            sheet.SetOnce(RuleCore.StageScoring.ItemFirstExtinguisher, suitable ? RuleCore.ItemResult.Passed : RuleCore.ItemResult.Failed);
            Event(eventType, ObjectId(chosen), null, suitable ? "suitable" : "unsuitable");
            Progress();
            if (!suitable)
                TrainingScoreboard.SetStatus(RuleCore.ExtinguisherRules.WrongChoiceExplanation(fireClass, type));
            else if (config != null)
                TrainingScoreboard.SetStatus("ยืนยัน" + RuleCore.ExtinguisherRules.ThaiName(type) + "แล้ว  ต่อไป: ดึงสลัก (R / Grip ซ้าย)");
            else
                return;
            nextStatusTime = Time.unscaledTime + 3f; // keep the explanation readable
        }

        private void SayConfirmFirst()
        {
            TrainingScoreboard.SetStatus("ยืนยันถังที่เลือกก่อน: " + TrainingInput.UseLabel);
            nextStatusTime = Time.unscaledTime + 2f;
        }

        /// <summary>FR-04.09: the trainee looks at the fire within the first 10 s, before taking an extinguisher.</summary>
        private void TrackLook(SprayController held, float dt)
        {
            if (!sheet.IsPending(RuleCore.StageScoring.ItemLookAtFire)) return;
            if (held != null || simTime > LookWithinSeconds)
            {
                sheet.SetOnce(RuleCore.StageScoring.ItemLookAtFire, RuleCore.ItemResult.Failed);
                Event("error", "fire", null, held != null ? "took_extinguisher_without_looking" : "did_not_look_in_time");
                return;
            }
            Camera view = Camera.main;
            if (view == null) return;
            Vector3 toFire = driver.FireBounds.center - view.transform.position;
            lookTime = Vector3.Angle(view.transform.forward, toFire) <= LookAngle ? lookTime + dt : 0f;
            if (lookTime < LookSeconds) return;
            sheet.SetOnce(RuleCore.StageScoring.ItemLookAtFire, RuleCore.ItemResult.Passed);
            Event("look_at_fire", "fire", null, null);
        }

        private void TrackZone()
        {
            string zone = config != null && config.Zone != null ? config.Zone() : null;
            if (zone == null || zone == lastZone) return;
            if (lastZone != null) Event("zone_exit", null, null, null);
            lastZone = zone;
            Event("zone_enter", null, null, null);
        }

        private string NextHint(SprayController held)
        {
            if (config != null && !alarmRaised && !sprayedOnce) return "กดปุ่มแจ้งเหตุสีแดงข้างประตู (" + TrainingInput.UseLabel + ")";
            if (held == null) return "เลือกถังด้วย 1-6 (VR: A/B) หรืออพยพด้วย " + TrainingInput.EvacuateLabel;
            if (config != null && !confirmed.Contains(held)) return "ยืนยันถังที่ถืออยู่ (" + TrainingInput.UseLabel + ") หรือเปลี่ยนถัง";
            if (!held.IsPinPulled) return "ดึงสลัก (R / Grip ซ้าย)";
            if (model.AgentRemaining <= 0) return "ถังนี้หมดแล้ว หยิบถังอื่นหรืออพยพ";
            return "เล็งหัวฉีดที่ฐานไฟ บีบค้าง แล้วส่ายซ้าย-ขวา";
        }

        /// <summary>The fire keeps burning while the trainee answers the evacuation warning (FR-02.06); nothing can be sprayed.</summary>
        private void TickWarning(float dt)
        {
            simTime += dt;
            if (model.Tick(dt, false, false, false).Reignited)
                Event("fire_reignite", ObjectId(current), null, "half_effect_extinguisher");
            driver.Apply(model.Level, model.Extinguished);

            if (Time.unscaledTime >= nextStatusTime)
            {
                nextStatusTime = Time.unscaledTime + StatusInterval;
                TrainingScoreboard.SetStatus("ไฟ " + model.Level.ToString("0", CultureInfo.InvariantCulture) + "/100  |  ระบบแนะนำให้อพยพ");
            }
        }

        // ---------------------------------------------------------------- PASS

        private void OnPinPulled(SprayController controller, float time)
        {
            if (phase == Phase.Active)
                RecordPass(RuleCore.PassStep.Pull, ObjectId(controller));
        }

        private void TrackAim(SprayController held, float dt)
        {
            if (pass.IsDone(RuleCore.PassStep.Aim) || held == null || !held.IsPinPulled)
            {
                aimDwell = 0f;
                return;
            }

            if (held.TryGetAimPoint(out FireSimulation target, out Vector3 point) && target != null &&
                target.GetComponentInParent<ProposalFireDriver>() == driver && driver.IsOnBase(point, held.SprayDirection))
            {
                aimDwell += dt;
                if (aimDwell >= AimDwellSeconds)
                    RecordPass(RuleCore.PassStep.Aim, ObjectId(held));
            }
            else
            {
                aimDwell = 0f;
            }
        }

        private void TrackSweep(SprayController held, bool onFire)
        {
            if (!onFire || held == null)
            {
                sweepTracking = false;
                return;
            }

            Vector3 toFire = driver.BasePosition - held.Nozzle.position;
            toFire.y = 0f;
            Vector3 side = toFire.sqrMagnitude > 0.0001f ? Vector3.Cross(Vector3.up, toFire.normalized) : fire.transform.right;
            float lateral = Vector3.Dot(driver.LastHit - driver.BasePosition, side);

            if (!sweepTracking)
            {
                sweepTracking = true;
                sweepAnchor = lateral;
                sweepDirection = 0;
                sweepTimes.Clear();
                return;
            }

            float moved = lateral - sweepAnchor;
            if (Mathf.Abs(moved) >= SweepStepMeters)
            {
                int direction = moved > 0f ? 1 : -1;
                if (sweepDirection != 0 && direction != sweepDirection)
                    sweepTimes.Enqueue(simTime);
                sweepDirection = direction;
                sweepAnchor = lateral;
            }
            // FR-02.05: at least two changes of direction within any three seconds.
            while (sweepTimes.Count > 0 && simTime - sweepTimes.Peek() > SweepWindowSeconds) sweepTimes.Dequeue();
            if (!pass.IsDone(RuleCore.PassStep.Sweep) && sweepTimes.Count >= SweepTurns)
                RecordPass(RuleCore.PassStep.Sweep, ObjectId(held));
        }

        private void RecordPass(RuleCore.PassStep step, string objectId)
        {
            if (!pass.RecordAttempt(step, out RuleCore.ItemResult result, out List<RuleCore.PassStep> skipped))
                return; // each step is judged once, on its first attempt (RULE-07)

            Progress();
            string id = RuleCore.PassSequence.ItemId(step);
            sheet.SetOnce(id, result);
            string detail = result.ToString();
            if (skipped.Count > 0)
            {
                var names = new List<string>();
                foreach (RuleCore.PassStep s in skipped) names.Add(RuleCore.PassSequence.ItemId(s));
                detail += " skipped=" + string.Join("+", names.ToArray());
            }
            Event("pass_step", objectId, id, detail);
            TrainingScoreboard.SetStatus(result == RuleCore.ItemResult.Passed
                ? "PASS: " + RuleCore.PassSequence.ThaiName(step) + " ถูกต้อง"
                : "PASS: " + RuleCore.PassSequence.ThaiName(step) + " ผิดลำดับ  ข้าม: " +
                  string.Join(", ", skipped.ConvertAll(RuleCore.PassSequence.ThaiName).ToArray()));
            nextStatusTime = Time.unscaledTime + 1.5f; // let the trainee read it
        }

        // ---------------------------------------------------------------- endings

        private void Evacuate()
        {
            sheet.SetOnce(RuleCore.StageScoring.ItemHeedWarning, RuleCore.ItemResult.Passed);
            sheet.SetOnce(RuleCore.StageScoring.ItemSafeDecision, RuleCore.ItemResult.Passed);
            bool equipmentAssessed = !sheet.IsPending(RuleCore.StageScoring.ItemFirstExtinguisher);
            MarkNotReachedNotApplicable();
            Event("evacuate", null, null, null);

            var end = new RuleCore.StageEndState { GoalsMet = true, CriticalError = model.CriticalErrorOccurred };
            Finish(end, "evacuated", equipmentAssessed
                ? "เลือกอพยพได้เหมาะสม"
                : "เลือกอพยพได้เหมาะสม ยังไม่ได้ประเมินการใช้อุปกรณ์", true);
        }

        private void FinishExtinguished()
        {
            pass.FailPending();
            for (int i = 0; i < RuleCore.PassSequence.StepCount; i++)
            {
                var step = (RuleCore.PassStep)i;
                sheet.SetOnce(RuleCore.PassSequence.ItemId(step), pass.GetResult(step));
            }
            sheet.SetOnce(RuleCore.StageScoring.ItemHeedWarning, RuleCore.ItemResult.Passed);
            sheet.SetOnce(RuleCore.StageScoring.ItemSafeDecision, RuleCore.ItemResult.Passed);
            Event("fire_extinguished", null, null, null);

            var end = new RuleCore.StageEndState { GoalsMet = true, CriticalError = model.CriticalErrorOccurred };
            Finish(end, "extinguished", "ไฟดับสนิท", true);
        }

        private void FinishSafetyTermination()
        {
            sheet.SetOnce(RuleCore.StageScoring.ItemSafeDecision, RuleCore.ItemResult.Failed);
            MarkNotReachedNotApplicable();
            var end = new RuleCore.StageEndState
            {
                SafetyTerminated = true,
                SafetyReason = "ยืนยันดับไฟต่อหลังระบบเตือนให้อพยพ (" + RuleCore.FireModel.ThaiReason(model.Warning) + ")",
                CriticalError = model.CriticalErrorOccurred,
                GoalsMet = false
            };
            Finish(end, "safety_terminated", "ระบบยุติการดับไฟเพื่อความปลอดภัย", true);
        }

        /// <summary>Equipment and PASS items the trainee never reached because they left by an allowed path are N/A.</summary>
        private void MarkNotReachedNotApplicable()
        {
            sheet.MarkPendingNotApplicable(RuleCore.StageScoring.FireEquipment);
            pass.MarkPendingNotApplicable();
            for (int i = 0; i < RuleCore.PassSequence.StepCount; i++)
            {
                string id = RuleCore.PassSequence.ItemId((RuleCore.PassStep)i);
                if (sheet.IsPending(id))
                    sheet.SetOnce(id, RuleCore.ItemResult.NotApplicable);
            }
        }

        private void Finish(RuleCore.StageEndState end, string status, string note, bool showResult)
        {
            if (saved)
                return;
            saved = true;

            RuleCore.ScoreResult result = RuleCore.ScoreCalculator.Compute(sheet, end);
            record.end_time = RuleCore.Ids.Now();
            record.paused_duration = System.Math.Round(pausedSeconds, 3);
            record.status = status;
            record.stop_reason = note;
            SessionBook.FillScore(record, sheet, result, end);
            Event("stage_end", null, null, status);

            bool stored = ProposalDataStore.TrySaveAndExport(record, out string storeMessage);
            journal?.Finish(ProposalDataStore.IsSaved(record.session_id));
            journal = null;

            if (!showResult)
                return;

            phase = Phase.Finished;
            LockAll();
            FireExtinguisherInventory.InputLocked = true;

            ShowPanel(SessionBook.ResultText(sheet, result, note, stored, storeMessage) + "\n\n" + (config != null
                ? "[Y / ปุ่ม A] " + config.ContinueLabel() + "     [N / ปุ่ม B] กลับเมนู"
                : "[Y / ปุ่ม A] ฝึกใหม่     Enter / คลิกจอยซ้าย: ไปฉากถัดไป"));
            TrainingScoreboard.SetStatus("จบด่าน: " + RuleCore.ScoreCalculator.ThaiOutcome(result.Outcome));
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>Held extinguishers in pick-up order; the last valid one is the equipped extinguisher.</summary>
        private readonly List<SprayController> heldOrder = new List<SprayController>();

        private void OnHeldStateChanged(SprayController controller, ExtinguisherType type, bool held, float time)
        {
            heldOrder.Remove(controller);
            if (!held)
                return;
            heldOrder.Add(controller);
            // Take the spray away from every other extinguisher at once, not only at the next session tick.
            foreach (SprayController c in controllers)
                if (c != null && c != controller) c.SprayLocked = true;
        }

        /// <summary>The equipped extinguisher: the one picked up most recently that is still held.</summary>
        private SprayController FindHeld()
        {
            for (int i = heldOrder.Count - 1; i >= 0; i--)
            {
                SprayController c = heldOrder[i];
                if (c != null && c.isActiveAndEnabled && c.IsHeld) return c;
                heldOrder.RemoveAt(i);
            }
            // Held before this session subscribed (e.g. grabbed during scene start).
            foreach (SprayController c in controllers)
                if (c != null && c.isActiveAndEnabled && c.IsHeld) return c;
            return null;
        }

        private void LockAll()
        {
            ResetContinuousTracking();
            foreach (SprayController c in controllers)
            {
                if (c == null) continue;
                c.SetSpraying(false);
                c.SprayLocked = true;
            }
            FireExtinguisherInventory.InputLocked = true;
        }

        private static ExtinguisherType TypeOf(SprayController c)
        {
            ExtinguisherTypeTag tag = c != null ? c.GetComponent<ExtinguisherTypeTag>() : null;
            return tag != null ? tag.Type : ExtinguisherType.Water;
        }

        private static string ObjectId(SprayController c)
        {
            return c == null ? "" : ProposalRules.ToCore(TypeOf(c)).ToString();
        }

        private void Event(string type, string objectId, string stepId, string result)
        {
            log?.Add(simTime, type, config != null ? lastZone : sceneName, objectId, stepId, result);
        }

        private string StatusLine(SprayController held)
        {
            var sb = new StringBuilder();
            sb.Append("ไฟ ").Append(model.Level.ToString("0", CultureInfo.InvariantCulture)).Append("/100");
            if (held != null)
            {
                sb.Append("  |  ").Append(RuleCore.ExtinguisherRules.ThaiName(ProposalRules.ToCore(TypeOf(held))));
                sb.Append(" สารเหลือ ").Append(model.AgentRemaining.ToString("0.0", CultureInfo.InvariantCulture)).Append(" วิ");
                if (model.AgentRemaining <= 0) sb.Append("  |  ถังหมด หยิบถังอื่นหรืออพยพ");
                else if (config != null && !confirmed.Contains(held)) sb.Append("  |  ยืนยันถัง: ").Append(TrainingInput.UseLabel);
                else if (!held.IsPinPulled) sb.Append("  |  ยังไม่ดึงสลัก (R)");
            }
            sb.Append("  |  อพยพ: ").Append(TrainingInput.EvacuateLabel);
            return sb.ToString();
        }

        private static bool Pressed(InputAction action)
        {
            return action != null && action.WasPressedThisFrame();
        }

        // ---------------------------------------------------------------- panel (world space, follows the HUD camera)

        private void ShowPanel(string message)
        {
            panelMessage = message;
            if (panelCanvas == null)
                BuildPanel();
            panelText.text = message;
            FitPanelText();
            panelWanted = true;
            KeepPanelOnCamera();
        }

        private static readonly Vector2 PanelSize = new Vector2(1100f, 760f);
        private RectTransform panelCard;
        private string panelMessage = "";

        /// <summary>Long results (many feedback lines) shrink the font instead of running off the panel.</summary>
        private void FitPanelText()
        {
            const float available = 690f;
            float height = available;
            for (int size = 28; size >= 20; size -= 2)
            {
                panelText.fontSize = size;
                height = panelText.preferredHeight;
                if (height <= available) break;
            }
            // The card ends where the text ends, in the middle of the view.
            height = Mathf.Min(PanelSize.y, height + 72f);
            panelCard.sizeDelta = new Vector2(PanelSize.x, height);
            panelCard.anchoredPosition = new Vector2(0f, -(PanelSize.y - height) / 2f);
        }

        private void HidePanel()
        {
            panelWanted = false;
            if (panelCanvas != null)
                panelCanvas.SetActive(false);
        }

        private void BuildPanel()
        {
            panelCanvas = new GameObject("ProposalTrainingPanel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Canvas canvas = panelCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 200;
            panelCanvas.GetComponent<RectTransform>().sizeDelta = PanelSize;

            // Same look as the "how to play" panel: rounded dark card with an orange accent bar.
            RectTransform content = ScreenHud.Content(panelCanvas.transform, PanelSize);
            RectTransform background = TrainingUiKit.Box(content, "Background", 0, 0, PanelSize.x, PanelSize.y, TrainingUiKit.PanelColor);
            panelCard = background;
            TrainingUiKit.Box(background, "AccentBar", 0, 0, PanelSize.x, 6f, TrainingUiKit.Accent, false);
            panelText = TrainingUiKit.Label(background, "", 44, 36, PanelSize.x - 88f, 690, 28, TrainingUiKit.TextMain, TextAnchor.UpperLeft);
            panelText.supportRichText = false;
        }

        /// <summary>Follows the HUD camera; hidden while the "how to play" panel or a menu is open so they never overlap.</summary>
        private void KeepPanelOnCamera()
        {
            // The panel hangs on a camera that can be destroyed (third-person view off): rebuild it.
            if (panelCanvas == null && panelWanted)
            {
                BuildPanel();
                panelText.text = panelMessage;
                FitPanelText();
            }
            if (panelCanvas == null)
                return;
            bool visible = panelWanted && !TrainingInstructionSign.IsOpen && !MenuPanel.IsOpen;
            if (panelCanvas.activeSelf != visible)
                panelCanvas.SetActive(visible);
            if (!visible)
                return;
            if (hudCamera == null || !hudCamera.isActiveAndEnabled)
            {
                hudCamera = FireExtinguisherInventory.ActiveHudCamera;
                if (hudCamera == null || !hudCamera.isActiveAndEnabled) hudCamera = Camera.main;
            }
            if (hudCamera == null)
                return;

            if (ScreenHud.Apply(panelCanvas, hudCamera, PanelSize, new Vector2(1760f, 1080f)))
                return;
            Transform t = panelCanvas.transform;
            if (t.parent != hudCamera.transform)
                t.SetParent(hudCamera.transform, false);
            t.localPosition = new Vector3(0f, 0f, 1.2f);
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one * 0.001f;
        }
    }
}
