using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using NUnit.Framework;
using VRFireSafety.Core;

namespace VRFireSafety.Integration
{
    /// <summary>
    /// IT-01 and IT-02: replays the event-and-score suite (test data DS-01) through the rule classes together
    /// and compares the ending, every score component, the total and the status with the hand-written results.
    /// </summary>
    public class ReplayTests
    {
        private static readonly Dictionary<string, FireClass> Fires = new Dictionary<string, FireClass>
            { { "F1", FireClass.A }, { "F2", FireClass.B }, { "F3", FireClass.C }, { "F4", FireClass.K } };
        private static readonly Dictionary<string, ExtinguisherType> Types = new Dictionary<string, ExtinguisherType>
        {
            { "water", ExtinguisherType.Water }, { "foam", ExtinguisherType.Foam }, { "abc", ExtinguisherType.DryChemicalABC },
            { "co2", ExtinguisherType.CO2 }, { "clean_agent", ExtinguisherType.CleanAgent }, { "wet_chemical", ExtinguisherType.WetChemical }
        };
        private static readonly Dictionary<EvacuationReason, string> Causes = new Dictionary<EvacuationReason, string>
        {
            { EvacuationReason.FireTooLarge, "level_60" }, { EvacuationReason.AgentEmpty, "agent_empty" },
            { EvacuationReason.CriticalError, "critical_error" }, { EvacuationReason.TimeLimit, "over_60_seconds" }
        };
        private static readonly Dictionary<SessionOutcome, string> Outcomes = new Dictionary<SessionOutcome, string>
        {
            { SessionOutcome.Pass, "passed" }, { SessionOutcome.NeedsPractice, "needs_practice" },
            { SessionOutcome.SafetyTermination, "safety_terminated" }, { SessionOutcome.Aborted, "aborted" }, { SessionOutcome.Incomplete, "incomplete" }
        };

        /// <summary>
        /// Exact differences found on 23 Dec 2026 with game commit b707c49; see docs/vv/defect-log.md. The first text
        /// names the defects. When one of them is fixed the totals change, so update or remove the case here.
        /// </summary>
        private static readonly Dictionary<string, string[]> Known = new Dictionary<string, string[]>
        {
            { "SC-05", new[] { "DEF-06", "warning P 15/15, expected N N/A/15", "weight 75, expected 60" } },
            { "SC-06", new[] { "DEF-06", "warning P 15/15, expected N N/A/15", "weight 100, expected 85" } },
            { "SC-07", new[] { "DEF-06", "warning P 15/15, expected N N/A/15", "weight 100, expected 85" } },
            { "SC-12", new[] { "DEF-06", "warning P 15/15, expected N N/A/15", "total 90, expected 88.24", "weight 100, expected 85" } },
            { "SC-13", new[] { "DEF-05, DEF-06", "route X 20/30, expected X 0/30", "warning P 15/15, expected N N/A/15", "total 86.67, expected 50", "weight 75, expected 60", "status passed, expected needs_practice" } },
            { "SC-19", new[] { "DEF-05, DEF-06, DEF-07", "safety X 10/25, expected X 0/25", "warning P 15/15, expected N N/A/15", "total 85, expected 70.59", "weight 100, expected 85", "status passed, expected needs_practice", "goal met True, expected false" } },
            { "SC-27", new[] { "DEF-05, DEF-06", "route X 20/30, expected X 0/30", "safety X 10/25, expected X 0/25", "warning P 15/15, expected N N/A/15", "total 45, expected 0", "weight 100, expected 85" } },
            { "SC-31", new[] { "DEF-06, DEF-07", "warning P 15/15, expected N N/A/15", "total 85, expected 82.35", "weight 100, expected 85", "status passed, expected needs_practice", "goal met True, expected false" } },
            { "SC-32", new[] { "DEF-06, DEF-07", "warning P 15/15, expected N N/A/15", "weight 100, expected 85", "status passed, expected needs_practice", "goal met True, expected false" } },
            { "SC-33", new[] { "DEF-06, DEF-07", "warning P 15/15, expected N N/A/15", "total 85, expected 82.35", "weight 100, expected 85", "status passed, expected needs_practice", "goal met True, expected false" } },
            { "SC-15", new[] { "DEF-04", "ended with warning level_60 at 56 s, expected warning agent_empty at 21 s" } },
            { "SC-16", new[] { "DEF-04", "ended with warning level_60 at 55.1 s, expected warning agent_empty at 21 s" } },
            { "SC-29", new[] { "DEF-04", "ended with warning level_60 at 56 s, expected warning agent_empty at 21 s" } }
        };
        private static IEnumerable<TestCaseData> Of(char kind)
        {
            foreach (JsonNode c in TestData.Cases)
            {
                string id = (string)c["id"], stage = (string)c["stage"];
                if (stage[0] == kind && c["items"] != null)
                    yield return new TestCaseData(c).SetName((kind == 'F' ? "IT-01 " : "IT-02 ") + id + " " + stage);
            }
        }

        private static IEnumerable<TestCaseData> FireCases() { return Of('F'); }
        private static IEnumerable<TestCaseData> EvacuationCases() { return Of('E'); }

        private static double Num(JsonNode n) { return n.GetValue<double>(); }

        [TestCaseSource(nameof(FireCases))]
        public void FireStage(JsonNode c)
        {
            var run = c["run"];
            FireClass fire = Fires[(string)c["stage"]];
            var model = new FireModel(fire, new FireModelSettings());
            model.SetAvailable(ExtinguisherRules.RackFor(fire)); // as the game does when the stage starts
            var sheet = StageScoring.CreateFireSheet();
            var pass = new PassSequence();
            var confirms = (run["confirm"] ?? new JsonArray()).AsArray().ToList();
            var steps = (run["pass"] ?? new JsonArray()).AsArray().ToList();
            var sprays = (run["spray"] ?? new JsonArray()).AsArray().ToList();
            double alarm = run["alarm"] != null ? Num(run["alarm"]) : double.MaxValue, look = Num(run["look"]);
            double pick = confirms.Count > 0 ? Num(confirms[0]["t"]) - 0.5 : double.MaxValue;
            double leave = run["evacuateAt"] != null ? Num(run["evacuateAt"]) : double.MaxValue;
            var differences = new List<string>();
            string kind = null, cause = null;
            double at = 0;

            for (int i = 0; i < 1200 && kind == null; i++)
            {
                double t = i / 10.0;
                if (t >= leave) { kind = "evacuate"; at = t; break; }
                while (confirms.Count > 0 && Num(confirms[0]["t"]) <= t)
                {
                    ExtinguisherType type = Types[(string)confirms[0]["type"]];
                    sheet.SetOnce(StageScoring.ItemFirstExtinguisher, ExtinguisherRules.IsSuitable(fire, type) ? ItemResult.Passed : ItemResult.Failed);
                    model.EquipExtinguisher(type);
                    confirms.RemoveAt(0);
                }
                while (steps.Count > 0 && Num(steps[0][0]) <= t)
                {
                    pass.RecordAttempt((PassStep)Enum.Parse(typeof(PassStep), (string)steps[0][1], true), out _, out _);
                    steps.RemoveAt(0);
                }
                JsonNode spray = sprays.FirstOrDefault(s => t >= Num(s["from"]) - 1e-9 && t < Num(s["to"]) - 1e-9);
                string aim = spray != null ? (string)spray["aim"] : "miss";
                FireTickResult tick = model.Tick(0.1, spray != null, aim != "miss", aim == "base");
                if (model.Level < 0 || model.Level > 100) differences.Add("level " + model.Level + " at " + t);
                if (tick.JustExtinguished) { kind = "fire_out"; at = t + 0.1; }
                else if (tick.NewWarning != EvacuationReason.None) { kind = "warning"; cause = Causes[tick.NewWarning]; at = t + 0.1; }
            }

            // The end of a fire stage is decided in the Unity layer, so this part follows FR-04.09, not the game's code.
            string choice = (string)run["choice"];
            double firstSpray = (run["spray"] ?? new JsonArray()).AsArray().Select(s => Num(s["from"])).DefaultIfEmpty(double.MaxValue).Min();
            sheet.SetOnce(StageScoring.ItemLookAtFire, look <= 10 && look < pick ? ItemResult.Passed : ItemResult.Failed);
            sheet.SetOnce(StageScoring.ItemAlarm, alarm < Math.Min(firstSpray, at) ? ItemResult.Passed : ItemResult.Failed);
            sheet.SetOnce(StageScoring.ItemSafeDecision, choice == "continue" ? ItemResult.Failed : ItemResult.Passed);
            sheet.SetOnce(StageScoring.ItemHeedWarning, kind != "warning" ? ItemResult.NotApplicable : choice == "continue" ? ItemResult.Failed : ItemResult.Passed);
            if (kind == "fire_out") pass.FailPending(); else pass.MarkPendingNotApplicable();
            for (int i = 0; i < PassSequence.StepCount; i++) sheet.SetOnce(PassSequence.ItemId((PassStep)i), pass.GetResult((PassStep)i));
            sheet.MarkPendingNotApplicable(StageScoring.FireEquipment);
            var end = new StageEndState { GoalsMet = choice != "continue", SafetyTerminated = choice == "continue", CriticalError = model.CriticalErrorOccurred };

            var sim = c["sim"];
            if (kind != (string)sim["kind"] || cause != (string)sim["cause"] || Math.Abs(at - Num(sim["at"])) > 0.15)
                differences.Add("ended with " + kind + " " + cause + " at " + F(at) + " s, expected " + sim["kind"] + " " + sim["cause"] + " at " + F(Num(sim["at"])) + " s");
            Compare(c, sheet, end, differences);
            Report(c, differences);
        }

        [TestCaseSource(nameof(EvacuationCases))]
        public void EvacuationStage(JsonNode c)
        {
            var run = c["run"];
            var log = new BehaviorLog((string)c["session_id"], null);
            EvacuationTracker tracker = null;
            tracker = new EvacuationTracker((string)c["stage"], TestData.Reference, false,
                (type, zone, item, result) => log.Add(tracker == null ? 0 : tracker.Elapsed, type, zone, item, null, result));
            Walk(tracker, run["path"].AsArray(), run["alarm"] != null ? Num(run["alarm"]) : double.MaxValue);

            var differences = new List<string>();
            StageEndState end = tracker.BuildEndState();
            Compare(c, tracker.Sheet, end, differences);
            if (end.GoalsMet != (bool)c["expect"]["goal"]) differences.Add("goal met " + end.GoalsMet + ", expected " + c["expect"]["goal"]);
            List<JsonNode> expected = TestData.Events((string)c["session_id"]);
            string ending = tracker.End == EvacuationEnd.Arrived ? "assembly" : tracker.End == EvacuationEnd.TimeCap ? "time_over" : tracker.End.ToString();
            if (ending != (string)expected.Last()["result"]) differences.Add("ended with " + ending + ", expected " + expected.Last()["result"]);
            // The names differ (DEF-10), so the events are compared by meaning and order.
            string wrong = string.Join(",", log.Events.Where(e => e.event_type == "error" && e.result != "left_room_without_alarm").Select(e => e.result));
            string expectedWrong = string.Join(",", expected.Where(e => (string)e["event_type"] == "violation").Select(e => (string)e["result"]));
            if (wrong != expectedWrong) differences.Add("mistakes [" + wrong + "], expected [" + expectedWrong + "]");
            foreach (var pair in new[] { new[] { "alarm_pressed", "alarm_pressed" }, new[] { "warning_shown", "warning" }, new[] { "warning_response", "warning_response" }, new[] { "zone_enter", "zone_entered" }, new[] { "reached_assembly", "assembly_reached" } })
            {
                int actual = log.Events.Count(e => e.event_type == pair[0]), planned = expected.Count(e => (string)e["event_type"] == pair[1]);
                if (actual != planned) differences.Add(pair[0] + " logged " + actual + " times, expected " + planned);
            }
            var times = log.Events.Select(e => e.timestamp).ToList();
            if (!times.SequenceEqual(times.OrderBy(x => x))) differences.Add("event times go back");
            int points = log.Events.Count(e => e.event_type == "path_point");
            if (Math.Abs(points - tracker.Elapsed) > 1.5) differences.Add(points + " path points in " + F(tracker.Elapsed) + " s");
            Report(c, differences);
        }

        [TestCase(FireClass.C, ExtinguisherType.Water, true, TestName = "IT-01 FR-02.09 water on C stops the spray")]
        [TestCase(FireClass.C, ExtinguisherType.Foam, true, TestName = "IT-01 FR-02.09 foam on C stops the spray")]
        [TestCase(FireClass.K, ExtinguisherType.Water, true, TestName = "IT-01 FR-02.09 water on K stops the spray")]
        [TestCase(FireClass.C, ExtinguisherType.Water, false, TestName = "IT-01 FR-02.09 water on C beside the fire")]
        public void DangerousExtinguisher_StopsAtOnce(FireClass fire, ExtinguisherType type, bool onFire)
        {
            var model = new FireModel(fire, new FireModelSettings());
            model.EquipExtinguisher(type);
            FireTickResult first = model.Tick(0.1, true, onFire, onFire);
            double left = model.AgentRemaining;
            bool sprayed = false;
            for (int i = 0; i < 20; i++) sprayed |= model.Tick(0.1, true, onFire, onFire).Sprayed; // the trainee keeps squeezing
            var differences = new List<string>();
            if (!model.CriticalErrorOccurred || first.NewWarning != EvacuationReason.CriticalError) differences.Add("no critical error when the spray starts");
            if (sprayed || model.AgentRemaining != left) differences.Add("the spray goes on");
            if (onFire) TestData.Report(differences);
            else TestData.Report(differences, "DEF-11", "no critical error when the spray starts", "the spray goes on");
        }

        private static void Report(JsonNode c, List<string> differences)
        {
            if (Known.TryGetValue((string)c["id"], out string[] known)) TestData.Report(differences, known[0], known.Skip(1).ToArray());
            else TestData.Report(differences);
        }

        /// <summary>Feeds the zones of a path to the tracker in steps of 0.125 s, which adds up without rounding errors.</summary>
        internal static void Walk(EvacuationTracker tracker, JsonArray path, double alarm)
        {
            const double dt = 0.125;
            for (int i = 0; i < 3000 && tracker.End == EvacuationEnd.None; i++)
            {
                double t = (i + 1) * dt;
                if (t >= alarm) tracker.RaiseAlarm();
                string zone = (string)path.Last(p => Num(p[0]) <= t)[1];
                tracker.Tick(dt, At(zone));
            }
        }

        internal static EvacuationInput At(string zone)
        {
            return new EvacuationInput
            {
                Zone = zone, InFirstRoom = zone == "room", OutsideFirstRoom = zone != "room" && zone != "door",
                InSmoke = zone.StartsWith("smoke", StringComparison.Ordinal), IsLow = zone == "smoke_low", InWarningZone = zone == "warning",
                InElevator = zone == "elevator", Upstairs = zone == "upstairs", InRestroom = zone == "restroom",
                AtAssembly = zone == "assembly", SafeExitExists = true
            };
        }

        private static void Compare(JsonNode c, ScoreSheet sheet, StageEndState end, List<string> differences)
        {
            ScoreResult result = ScoreCalculator.Compute(sheet, end);
            string[] parts = ((string)c["items"]).Split(' ');
            for (int i = 0; i < parts.Length; i++)
            {
                double weight = double.Parse(parts[i].Split(':')[0], CultureInfo.InvariantCulture);
                string planned = parts[i].Split(':')[1], marks = planned.Replace("N", "");
                double? expected = marks.Length == 0 ? (double?)null : weight * marks.Count(m => m == 'P') / marks.Length;
                ScoreComponent component = sheet.Components[i];
                double? actual = component.IsApplicable ? component.Earned : (double?)null;
                string judged = string.Concat(component.Items.Select(x => x.Result == ItemResult.Passed ? "P" : x.Result == ItemResult.Failed ? "X" : x.Result == ItemResult.NotApplicable ? "N" : "?"));
                if (judged != planned || component.Weight != weight || expected.HasValue != actual.HasValue || Math.Abs((expected ?? 0) - (actual ?? 0)) > 1e-6)
                    differences.Add(component.Id + " " + judged + " " + F(actual) + "/" + F(component.Weight) + ", expected " + planned + " " + F(expected) + "/" + F(weight));
            }
            var e = c["expect"];
            if (!result.HasScore) differences.Add("no score");
            if (Math.Abs(result.RawTotal - Num(e["total"])) > 1e-4) differences.Add("total " + F(result.RawTotal) + ", expected " + F(Num(e["total"])));
            if (Math.Abs(result.ApplicableWeight - Num(e["weight"])) > 1e-6) differences.Add("weight " + F(result.ApplicableWeight) + ", expected " + F(Num(e["weight"])));
            if (Outcomes[result.Outcome] != (string)e["status"]) differences.Add("status " + Outcomes[result.Outcome] + ", expected " + e["status"]);
            if (end.CriticalError != (bool)e["critical"]) differences.Add("critical_error " + end.CriticalError);
        }

        private static string F(double? d) { return d.HasValue ? d.Value.ToString("0.##", CultureInfo.InvariantCulture) : "N/A"; }
    }
}
