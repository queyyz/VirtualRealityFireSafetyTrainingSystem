using System;
using UnityEngine;
using RuleCore = VRFireSafety.Core;

namespace FireSafetyTraining
{
    /// <summary>
    /// Runs an evacuation stage (E1-E3): tells RuleCore.EvacuationTracker where the trainee is, works the doors,
    /// the alarm and the lift button, and shows the warnings. All judging happens in the tracker.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class EvacuationSession : MonoBehaviour
    {
        private const double HintAfterSeconds = 15;

        private TrainingVenue venue;
        private TrainingPlayer player;
        private SessionBook book;
        private RuleCore.EvacuationTracker tracker;
        private Action<string> finished;
        private bool pauseLogged;
        private double pausedSeconds;
        private double lastProgress;
        private string lastZone;
        private float statusTime;
        private float[] smokeRates;

        public RuleCore.EvacuationTracker Tracker => tracker;
        public RuleCore.SessionRecord Record => book.Record;
        public bool IsRunning { get; private set; }

        /// <param name="onFinished">Receives the result text.</param>
        public static EvacuationSession Begin(TrainingVenue venue, TrainingPlayer player, SessionTicket ticket, bool alarmRaised, Action<string> onFinished)
        {
            var session = new GameObject("EvacuationSession").AddComponent<EvacuationSession>();
            session.venue = venue;
            session.player = player;
            session.finished = onFinished;
            session.book = new SessionBook(ticket);

            TrainingRuleSettings rules = TrainingRuleSettings.Current;
            double reference = rules.ReferenceFor(ticket.ScenarioId);
            if (reference <= 0) reference = venue.EstimatedReferenceSeconds();
            session.tracker = new RuleCore.EvacuationTracker(ticket.ScenarioId, reference, alarmRaised, session.Log);
            session.Log("session_started", venue.Room.Id, SessionBook.Display, "reference_" + reference.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
            if (alarmRaised) session.Log("alarm_pressed", venue.Room.Id, "alarm_button", "already_raised"); // in the fire stage (FR-04.07)

            session.smokeRates = new float[venue.Smoke.Count];
            for (int i = 0; i < venue.Smoke.Count; i++) session.smokeRates[i] = venue.Smoke[i].emission.rateOverTime.constant;

            venue.AlarmButton.Used = session.PressAlarm;
            venue.RoomDoor.Interactable.Used = () => session.MoveDoor(venue.RoomDoor);
            venue.FireExitDoor.Interactable.Used = () => session.MoveDoor(venue.FireExitDoor);
            if (venue.LiftButton != null) venue.LiftButton.Used = session.PressLift;
            if (alarmRaised) venue.Alarm.Ring();

            session.IsRunning = true;
            player.Toast("อพยพไปจุดรวมพล" + (alarmRaised ? "" : "  อย่าลืมกดแจ้งเหตุก่อนออกจากห้อง"), 6f);
            return session;
        }

        private void Log(string type, string zone, string target, string result)
        {
            book.Event(tracker != null ? tracker.Elapsed : 0, type, zone, target, result);
        }

        private void Update()
        {
            if (!IsRunning) return;
            if (TrainingPause.IsPaused)
            {
                if (!pauseLogged) Log("session_paused", lastZone, null, null);
                pauseLogged = true;
                pausedSeconds += Time.deltaTime;
                return;
            }
            if (pauseLogged)
            {
                pauseLogged = false;
                Log("session_resumed", lastZone, null, null);
            }

            if (TrainingInput.UsePressed && player.Target != null) player.Target.Used?.Invoke();

            RuleCore.EvacuationEnd end = tracker.Tick(Time.deltaTime, Observe());
            if (tracker.Warning != null)
            {
                player.Toast(tracker.Warning, 4f);
                Progress();
            }
            if (end != RuleCore.EvacuationEnd.None)
            {
                Finish();
                return;
            }

            for (int i = 0; i < smokeRates.Length; i++) // the smoke gets thicker with time
            {
                ParticleSystem.EmissionModule emission = venue.Smoke[i].emission;
                emission.rateOverTime = smokeRates[i] * Mathf.Min(2f, 1f + (float)tracker.Elapsed / 150f);
            }

            if (tracker.Elapsed - lastProgress > HintAfterSeconds)
            {
                string hint = NextHint();
                Log("hint", lastZone, null, null);
                player.Toast("คำแนะนำ: " + hint, 5f);
                Progress();
            }
            if (Time.unscaledTime >= statusTime)
            {
                statusTime = Time.unscaledTime + 0.5f;
                TrainingScoreboard.SetStatus("เวลา " + (int)tracker.Elapsed + " วิ  |  " + (tracker.AlarmRaised ? "แจ้งเหตุแล้ว" : "ยังไม่แจ้งเหตุ") +
                    "  |  ก้มต่ำ: " + TrainingInput.CrouchLabel + "  |  พัก: " + TrainingInput.PauseLabel);
            }
        }

        private RuleCore.EvacuationInput Observe()
        {
            Vector3 p = player.Feet;
            string zone = venue.ZoneAt(p);
            if (zone != lastZone)
            {
                lastZone = zone;
                Progress();
            }
            float unsafeAfter = TrainingRuleSettings.Current.exitUnsafeAfterSeconds;
            bool beyondExit = venue.FireStairs.Contains(p) || venue.Assembly.Contains(p) || zone == "outside";
            return new RuleCore.EvacuationInput
            {
                Zone = zone,
                InFirstRoom = venue.Room.Contains(p) && p.z > 0.3f,
                OutsideFirstRoom = !venue.Room.Contains(p) && p.z < -0.5f,
                InSmoke = venue.SmokeArea.Contains(p),
                IsLow = player.IsLow,
                InWarningZone = venue.WarningArea.Contains(p) || venue.RoomFireWarning.Contains(p),
                InHazard = venue.HazardArea.Contains(p) || venue.RoomFire.Contains(p) || venue.HazardSideRoom.Contains(p),
                InElevator = venue.Lift.Contains(p),
                Upstairs = venue.Upstairs.Contains(p),
                InRestroom = venue.Restroom.Contains(p),
                AtAssembly = venue.Assembly.Contains(p),
                SafeExitExists = beyondExit || unsafeAfter <= 0f || tracker.Elapsed < unsafeAfter,
                X = p.x, Y = p.y, Z = p.z,
                HeadingDegrees = player.Heading
            };
        }

        private void Progress()
        {
            lastProgress = tracker.Elapsed;
        }

        private void PressAlarm()
        {
            if (tracker.AlarmRaised) return;
            tracker.RaiseAlarm();
            venue.Alarm.Ring();
            player.Toast("แจ้งเหตุแล้ว ออกจากอาคารทางบันไดหนีไฟ");
            Progress();
        }

        private void PressLift()
        {
            Log("object_used", lastZone, "elevator_button", "not_working");
            player.Toast("ลิฟต์ใช้งานไม่ได้เมื่อเกิดเพลิงไหม้ ให้ใช้บันไดหนีไฟ");
            Progress();
        }

        private void MoveDoor(StageDoor door)
        {
            door.SetOpen(!door.IsOpen);
            tracker.DoorMoved(door.Interactable.ObjectId, door.IsOpen, player.Feet.x > 16.2f);
            Progress();
        }

        private string NextHint()
        {
            if (!tracker.LeftFirstRoom)
                return tracker.AlarmRaised ? "เปิดประตูห้องแล้วออกไปทางเดิน" : "กดปุ่มแจ้งเหตุสีแดงข้างประตู แล้วออกจากห้อง";
            if (venue.FireStairs.Contains(player.Feet) || lastZone == "outside") return "ลงบันไดหนีไฟ แล้วไปที่ป้ายจุดรวมพล";
            return "ไปตามป้ายทางหนีไฟสีเขียว ก้มต่ำเมื่อมีควัน";
        }

        private void Finish()
        {
            IsRunning = false;
            RuleCore.StageEndState end = tracker.BuildEndState();
            string endReason, note;
            switch (tracker.End)
            {
                case RuleCore.EvacuationEnd.Arrived:
                    endReason = "assembly";
                    note = "ถึงจุดรวมพลใน " + (int)tracker.Elapsed + " วินาที";
                    break;
                case RuleCore.EvacuationEnd.TimeCap:
                    endReason = "time_over";
                    note = "ใช้เวลาเกิน 5 นาที";
                    break;
                default:
                    // The contract has one reason for a safety stop. Walking into fire is told apart by its critical_error event.
                    endReason = "no_safe_exit";
                    note = "ระบบหยุดการจำลองเพื่อความปลอดภัย";
                    break;
            }
            bool stairsStage = Record.scenario_id != "E1";
            if (stairsStage && tracker.End == RuleCore.EvacuationEnd.Arrived)
                Log("fire_door_after_exit", lastZone, "fire_exit_door", tracker.FireDoorClosed ? "closed" : "left_open");

            RuleCore.ScoreResult result = book.Finish(tracker.Elapsed, tracker.Sheet, end, endReason, pausedSeconds, out bool stored, out string storeMessage);
            string text = SessionBook.ResultText(tracker.Sheet, result, note, stored, storeMessage);
            if (stairsStage && tracker.End == RuleCore.EvacuationEnd.Arrived)
                text += tracker.FireDoorClosed
                    ? "\nทำได้ดี: ปิดประตูหนีไฟหลังออกมาแล้ว (ไม่มีผลต่อคะแนน)"
                    : "\nแนะนำเพิ่ม: ปิดประตูหนีไฟหลังออกมา เพื่อกันควันเข้าบันได (ไม่มีผลต่อคะแนน)";
            finished?.Invoke(text);
        }

        /// <summary>Stops without a score (FR-05.02).</summary>
        public void Abort(string source)
        {
            if (!IsRunning) return;
            IsRunning = false;
            Log("session_aborted", lastZone, null, source);
            book.Finish(tracker.Elapsed, tracker.Sheet, new RuleCore.StageEndState { Aborted = true }, "aborted", pausedSeconds, out _, out _);
        }

        private void OnDestroy()
        {
            Abort("scene_closed");
        }
    }
}
