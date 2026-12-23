using System;

namespace VRFireSafety.Core
{
    public enum EvacuationEnd { None, Arrived, TimeCap, EnteredHazard, NoSafeExit }

    /// <summary>Where the trainee is and what they do during one simulation step.</summary>
    public struct EvacuationInput
    {
        public string Zone;
        public bool InFirstRoom;
        /// <summary>Clearly outside the first room (not just standing in the doorway).</summary>
        public bool OutsideFirstRoom;
        public bool InSmoke;
        public bool IsLow;
        public bool InWarningZone;
        public bool InHazard;
        public bool InElevator;
        public bool Upstairs;
        public bool InRestroom;
        public bool AtAssembly;
        public bool SafeExitExists;
        public double X, Y, Z;
        public double HeadingDegrees;
    }

    /// <summary>
    /// Rules of the evacuation stages E1-E3 (FR-03.02 to FR-03.08, FR-04.10), free of Unity so they can be
    /// tested alone. The game reports where the trainee is; this class logs, scores and decides the end.
    /// </summary>
    public sealed class EvacuationTracker
    {
        public const double CapSeconds = 300;
        /// <summary>Standing in smoke this long in total counts as "did not stay low".</summary>
        public const double StandingInSmokeSeconds = 2;
        private const double PathInterval = 1;
        private const double TurnDegrees = 60;

        private readonly string stage;
        private readonly ScoreSheet sheet;
        private readonly Action<string, string, string, string> log; // type, zone, object, result
        private readonly double referenceSeconds;
        private bool first = true;
        private bool leftRoom;
        private bool wasInRoom, wasElevator, wasUpstairs, wasRestroom, wasWarning;
        private bool smokeSeen;
        private bool elevatorUsed;
        private int warnings;
        private string openWarning; // item of the warning the trainee has not answered yet
        private double standingInSmoke;
        private double nextPath;
        private double lastHeading;
        private string zone = "";

        public EvacuationTracker(string stageId, double referenceSeconds, bool alarmAlreadyRaised, Action<string, string, string, string> log)
        {
            stage = stageId;
            sheet = StageScoring.CreateEvacuationSheet(stageId);
            this.referenceSeconds = referenceSeconds;
            this.log = log ?? delegate { };
            if (alarmAlreadyRaised)
            {
                AlarmRaised = true;
                sheet.SetOnce(StageScoring.ItemEvacAlarm, ItemResult.Passed);
            }
        }

        public ScoreSheet Sheet { get { return sheet; } }
        /// <summary>Evacuation time, pauses excluded (the game does not call Tick while paused).</summary>
        public double Elapsed { get; private set; }
        public EvacuationEnd End { get; private set; }
        public bool AlarmRaised { get; private set; }
        public bool LeftFirstRoom { get { return leftRoom; } }
        /// <summary>Message to show now, or null. Set by the last Tick.</summary>
        public string Warning { get; private set; }

        public void RaiseAlarm()
        {
            if (AlarmRaised) return;
            AlarmRaised = true;
            bool inTime = sheet.SetOnce(StageScoring.ItemEvacAlarm, ItemResult.Passed);
            log("alarm_pressed", zone, "alarm_button", inTime ? "before_leaving" : "late");
        }

        public EvacuationEnd Tick(double dt, EvacuationInput p)
        {
            Warning = null;
            if (End != EvacuationEnd.None) return End;
            if (dt < 0) dt = 0;
            Elapsed += dt;

            if (first)
            {
                first = false;
                zone = p.Zone;
                lastHeading = p.HeadingDegrees;
                wasInRoom = p.InFirstRoom;
                log("zone_entered", p.Zone, null, null);
                // Evacuating from the corridor after a fire stage: the first room is already behind.
                if (p.OutsideFirstRoom) LeaveRoom(p.Zone);
            }
            else if (p.Zone != zone)
            {
                log("zone_exited", zone, null, null);
                log("zone_entered", p.Zone, null, null);
                zone = p.Zone;
            }

            if (Elapsed >= nextPath)
            {
                nextPath = Math.Floor(Elapsed / PathInterval) * PathInterval + PathInterval;
                log("path_point", p.Zone, null, Num(p.X) + ";" + Num(p.Y) + ";" + Num(p.Z));
            }
            if (Math.Abs(DeltaAngle(lastHeading, p.HeadingDegrees)) >= TurnDegrees)
            {
                lastHeading = p.HeadingDegrees;
                log("turn", p.Zone, null, Num(p.HeadingDegrees));
            }

            if (!leftRoom && p.OutsideFirstRoom) LeaveRoom(p.Zone);
            if (leftRoom && p.InFirstRoom && !wasInRoom)
                Error(StageScoring.ItemNoReturn, "returned_to_room", p.Zone, "ออกจากห้องแล้วห้ามย้อนกลับเข้าไป");
            // The doorway belongs to neither side, so the last clear side is remembered.
            if (p.InFirstRoom) wasInRoom = true;
            else if (p.OutsideFirstRoom) wasInRoom = false;

            if (p.InElevator && !wasElevator)
            {
                elevatorUsed = true;
                Error(StageScoring.ItemNoElevator, "entered_elevator", p.Zone, "ห้ามใช้ลิฟต์เมื่อเกิดเพลิงไหม้ ให้ใช้บันไดหนีไฟ");
            }
            wasElevator = p.InElevator;
            if (p.Upstairs && !wasUpstairs)
                Error(StageScoring.ItemNoUpstairs, "went_upstairs", p.Zone, "ห้ามหนีขึ้นชั้นบน ให้ลงไปทางออก");
            wasUpstairs = p.Upstairs;
            if (p.InRestroom && !wasRestroom)
                Error(StageScoring.ItemNoRestroom, "entered_restroom", p.Zone, "ห้ามหลบในห้องน้ำ เพราะไม่มีทางออก");
            wasRestroom = p.InRestroom;

            if (p.InSmoke && sheet.Find(StageScoring.ItemCrouchInSmoke) != null)
            {
                if (!smokeSeen) log("smoke_enter", p.Zone, null, p.IsLow ? "low" : "standing");
                if (!p.IsLow)
                {
                    if (!smokeSeen || standingInSmoke == 0) Warning = "มีควัน ให้ก้มต่ำ";
                    standingInSmoke += dt;
                    if (standingInSmoke > StandingInSmokeSeconds && sheet.IsPending(StageScoring.ItemCrouchInSmoke))
                        Error(StageScoring.ItemCrouchInSmoke, "standing_in_smoke", p.Zone, "มีควัน ให้ก้มต่ำ");
                }
                smokeSeen = true;
            }

            if (p.InWarningZone && !wasWarning)
            {
                warnings++;
                if (warnings > 1) sheet.FindComponent(StageScoring.EvacWarning).Items.Add(StageScoring.EvacuationWarningItem(warnings));
                openWarning = StageScoring.EvacuationWarningItem(warnings).Id;
                log("warning", p.Zone, null, "blocked_route");
                Warning = "ข้างหน้ามีไฟ ห้ามเข้าใกล้ ให้ถอยออกแล้วไปทางบันไดหนีไฟ";
            }
            else if (!p.InWarningZone && wasWarning && !p.InHazard)
            {
                AnswerWarning(ItemResult.Passed);
                log("warning_response", p.Zone, null, "turned_back");
            }
            wasWarning = p.InWarningZone;

            if (p.InHazard)
            {
                AnswerWarning(ItemResult.Failed);
                log("critical_error", p.Zone, null, "entered_fire");
                return Finish(EvacuationEnd.EnteredHazard);
            }
            if (Elapsed > CapSeconds) return Finish(EvacuationEnd.TimeCap); // arriving after the cap is too late
            if (p.AtAssembly) return Finish(EvacuationEnd.Arrived);
            if (!p.SafeExitExists) return Finish(EvacuationEnd.NoSafeExit);
            return EvacuationEnd.None;
        }

        /// <summary>Optional good practice, shown as advice only (FR-03.08).</summary>
        public bool FireDoorClosed { get; private set; }

        public void DoorMoved(string doorId, bool open, bool passedFireExit)
        {
            log(open ? "door_open" : "door_close", zone, doorId, null);
            if (doorId == "fire_exit_door" && passedFireExit) FireDoorClosed = !open;
        }

        public StageEndState BuildEndState()
        {
            var state = new StageEndState { GoalsMet = GoalsMet() };
            if (End == EvacuationEnd.EnteredHazard)
            {
                state.SafetyTerminated = true;
                state.CriticalError = true;
                state.SafetyReason = "เดินเข้าเส้นทางที่มีไฟหลังได้รับคำเตือน";
            }
            else if (End == EvacuationEnd.NoSafeExit)
            {
                state.SafetyTerminated = true;
                state.SafetyReason = "ไม่มีทางออกที่ปลอดภัยแล้ว ระบบจึงหยุดการจำลอง";
            }
            return state;
        }

        /// <summary>
        /// FR-04.04. Entering fire ends the stage before the assembly point, so arriving means that every warning was
        /// followed and that E2 was left by the alternative route.
        /// </summary>
        private bool GoalsMet()
        {
            if (End != EvacuationEnd.Arrived) return false;
            bool inTime = Elapsed <= referenceSeconds;
            if (stage == "E1") return inTime && !smokeSeen;
            if (stage == "E3") return inTime && !elevatorUsed;
            return true;
        }

        private void AnswerWarning(ItemResult result)
        {
            if (openWarning != null) sheet.SetOnce(openWarning, result);
            openWarning = null;
        }

        private EvacuationEnd Finish(EvacuationEnd end)
        {
            End = end;
            if (end == EvacuationEnd.Arrived)
            {
                bool inTime = Elapsed <= referenceSeconds;
                sheet.SetOnce(StageScoring.ItemReachAssembly, inTime ? ItemResult.Passed : ItemResult.Failed);
                log("assembly_reached", zone, null, Num(Elapsed) + (inTime ? "s:in_time" : "s:late"));
            }
            else if (end == EvacuationEnd.TimeCap)
            {
                sheet.SetOnce(StageScoring.ItemReachAssembly, ItemResult.Failed);
                log("time_cap", zone, null, Num(CapSeconds) + "s");
            }
            else
            {
                // The simulation stopped the trainee, so the goal could not be attempted.
                sheet.SetOnce(StageScoring.ItemReachAssembly, ItemResult.NotApplicable);
                if (end == EvacuationEnd.NoSafeExit) log("no_safe_exit", zone, null, null);
            }

            // Never in smoke on this path: not applicable. Everything else without a mistake is passed.
            Settle(StageScoring.ItemCrouchInSmoke, smokeSeen ? ItemResult.Passed : ItemResult.NotApplicable);
            Settle(StageScoring.ItemNoReturn, ItemResult.Passed);
            Settle(StageScoring.ItemNoUpstairs, ItemResult.Passed);
            Settle(StageScoring.ItemNoRestroom, ItemResult.Passed);
            Settle(StageScoring.ItemNoElevator, ItemResult.Passed);
            // Still in front of the fire: not followed, unless the simulation stopped the trainee. No warning at all: N/A.
            AnswerWarning(end == EvacuationEnd.NoSafeExit ? ItemResult.NotApplicable : ItemResult.Failed);
            Settle(StageScoring.ItemEvacHeedWarning, ItemResult.NotApplicable);
            Settle(StageScoring.ItemEvacAlarm, ItemResult.Failed);
            return end;
        }

        private void Settle(string item, ItemResult result)
        {
            if (sheet.IsPending(item)) sheet.SetOnce(item, result);
        }

        private void LeaveRoom(string where)
        {
            leftRoom = true;
            log("leave_room", where, null, null);
            if (sheet.IsPending(StageScoring.ItemEvacAlarm))
            {
                sheet.SetOnce(StageScoring.ItemEvacAlarm, ItemResult.Failed);
                log("violation", where, "alarm_button", "left_room_without_alarm");
            }
        }

        private void Error(string item, string what, string where, string message)
        {
            // Every mistake is logged; the item loses points once, and only in stages that score it.
            if (sheet.Find(item) != null) sheet.SetOnce(item, ItemResult.Failed);
            log("violation", where, item, what);
            Warning = message;
        }

        private static double DeltaAngle(double a, double b)
        {
            double d = (b - a) % 360;
            if (d > 180) d -= 360;
            if (d < -180) d += 360;
            return d;
        }

        private static string Num(double d)
        {
            return d.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
