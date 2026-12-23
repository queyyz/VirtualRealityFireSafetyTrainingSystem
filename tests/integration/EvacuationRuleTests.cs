using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using NUnit.Framework;
using VRFireSafety.Core;

namespace VRFireSafety.Integration
{
    /// <summary>IT-03: rules of the evacuation stages and the stage catalog (TC-06, TC-08), run outside Unity.</summary>
    public class EvacuationRuleTests
    {
        private List<string> log;

        private EvacuationTracker Tracker(string stage)
        {
            log = new List<string>();
            return new EvacuationTracker(stage, 120, false, (type, zone, item, result) => log.Add(type + ":" + result));
        }

        private static JsonArray Path(string json) { return JsonNode.Parse(json).AsArray(); }

        [TestCase(TestName = "IT-03-01 (TC-08-01)")]
        public void CapEndsTheStageOnlyAfter300Seconds()
        {
            var t = Tracker("E1");
            t.Tick(300, ReplayTests.At("corridor"));
            Assert.That(t.End, Is.EqualTo(EvacuationEnd.None));
            t.Tick(0.1, ReplayTests.At("corridor"));
            Assert.That(t.End, Is.EqualTo(EvacuationEnd.TimeCap));
            Assert.That(ScoreCalculator.Compute(t.Sheet, t.BuildEndState()).Outcome, Is.EqualTo(SessionOutcome.NeedsPractice));
        }

        [TestCase(TestName = "IT-03-02 (TC-08-02)")]
        public void NoSafeExit_EndsForSafety()
        {
            var t = Tracker("E1");
            var p = ReplayTests.At("corridor");
            p.SafeExitExists = false;
            Assert.That(t.Tick(1, p), Is.EqualTo(EvacuationEnd.NoSafeExit));
            Assert.That(ScoreCalculator.Compute(t.Sheet, t.BuildEndState()).Outcome, Is.EqualTo(SessionOutcome.SafetyTermination));
        }

        [TestCase("upstairs", "went_upstairs", TestName = "IT-03-03 (TC-08-04)")]
        [TestCase("restroom", "entered_restroom", TestName = "IT-03-04 (TC-08-05)")]
        public void WrongPlaceInE2_IsLoggedOnce(string zone, string error)
        {
            var t = Tracker("E2");
            ReplayTests.Walk(t, Path("[[0,\"room\"],[5,\"corridor\"],[8,\"" + zone + "\"],[12,\"corridor\"],[20,\"assembly\"]]"), 2);
            Assert.That(log.Where(x => x.StartsWith("violation:")), Is.EqualTo(new[] { "violation:" + error }));
        }

        [TestCase(TestName = "IT-03-05 (TC-08-06)")]
        public void TurningBackFromSmoke_IsNotAMistake()
        {
            var t = Tracker("E2");
            ReplayTests.Walk(t, Path("[[0,\"room\"],[5,\"corridor\"],[8,\"smoke_low\"],[9,\"corridor\"],[20,\"assembly\"]]"), 2);
            Assert.That(log.Where(x => x.StartsWith("violation:")), Is.Empty);
        }

        [TestCase(TestName = "IT-03-06 (TC-08-07)")]
        public void FireDoor_ChangesTheAdviceButNotTheScore()
        {
            var results = new List<ScoreResult>();
            foreach (bool close in new[] { true, false })
            {
                var t = Tracker("E2");
                t.RaiseAlarm();
                t.Tick(1, ReplayTests.At("corridor"));
                t.DoorMoved("fire_exit_door", true, false);
                if (close) t.DoorMoved("fire_exit_door", false, true);
                t.Tick(1, ReplayTests.At("assembly"));
                Assert.That(t.FireDoorClosed, Is.EqualTo(close));
                results.Add(ScoreCalculator.Compute(t.Sheet, t.BuildEndState()));
            }
            Assert.That(results[0].RawTotal, Is.EqualTo(results[1].RawTotal));
            Assert.That(results[0].Outcome, Is.EqualTo(results[1].Outcome));
        }

        [TestCase(TestName = "IT-03-07 (TC-08-08)")]
        public void NoSmokeOnThePath_SafetyIsNotApplicable()
        {
            var t = Tracker("E2");
            ReplayTests.Walk(t, Path("[[0,\"room\"],[5,\"corridor\"],[20,\"assembly\"]]"), 2);
            Assert.That(t.Sheet.FindComponent(StageScoring.EvacSafety).IsApplicable, Is.False);
        }

        [TestCase(TestName = "IT-03-08 (FR-04.10)")]
        public void EveryWarningIsJudged()
        {
            // Two warnings, only the first obeyed: 1 of 2 items, so 7.5 of 15.
            var t = Tracker("E3");
            t.RaiseAlarm();
            foreach (string zone in new[] { "corridor", "warning", "corridor", "warning" }) t.Tick(1, ReplayTests.At(zone));
            var fire = ReplayTests.At("corridor");
            fire.InWarningZone = fire.InHazard = true;
            t.Tick(1, fire);
            ScoreCalculator.Compute(t.Sheet, t.BuildEndState());
            var warning = t.Sheet.FindComponent(StageScoring.EvacWarning);
            var differences = new List<string>();
            if (warning.ApplicableCount != 2 || warning.PassedCount != 1) differences.Add("warning items " + warning.PassedCount + "/" + warning.ApplicableCount + ", expected 1/2");
            TestData.Report(differences);
        }

        [TestCase(FireStageEnd.Extinguished, ItemResult.NotApplicable, ItemResult.Passed, TestName = "IT-03-12 (FR-04.03) fire out")]
        [TestCase(FireStageEnd.EvacuatedByChoice, ItemResult.NotApplicable, ItemResult.Passed, TestName = "IT-03-12 (FR-04.03) evacuated by choice")]
        [TestCase(FireStageEnd.EvacuatedAfterWarning, ItemResult.Passed, ItemResult.Passed, TestName = "IT-03-12 (FR-04.03) evacuated after the warning")]
        [TestCase(FireStageEnd.ContinuedAfterWarning, ItemResult.Failed, ItemResult.Failed, TestName = "IT-03-12 (FR-04.03) went on after the warning")]
        public void FireStage_WarningItemOnlyCountsAfterAWarning(FireStageEnd how, ItemResult warning, ItemResult decision)
        {
            var sheet = StageScoring.CreateFireSheet();
            StageEndState end = StageScoring.FinishFireStage(sheet, new PassSequence(), how, false);
            Assert.That(sheet.Find(StageScoring.ItemHeedWarning).Result, Is.EqualTo(warning));
            Assert.That(sheet.Find(StageScoring.ItemSafeDecision).Result, Is.EqualTo(decision));
            Assert.That(end.GoalsMet, Is.EqualTo(how != FireStageEnd.ContinuedAfterWarning));
        }

        [TestCase(TestName = "IT-03-13 (FR-04.10) stopped in front of the fire")]
        public void StayingInTheWarningZoneUntilTheCap_IsNotFollowingTheWarning()
        {
            var t = Tracker("E1");
            t.Tick(1, ReplayTests.At("corridor"));
            t.Tick(300, ReplayTests.At("warning"));
            Assert.That(t.End, Is.EqualTo(EvacuationEnd.TimeCap));
            Assert.That(t.Sheet.Find(StageScoring.ItemEvacHeedWarning).Result, Is.EqualTo(ItemResult.Failed));
        }

        [TestCase(true, ItemResult.Failed, TestName = "IT-03-14 (FR-04.10) walked into the fire after the warning")]
        [TestCase(false, ItemResult.NotApplicable, TestName = "IT-03-14 (FR-03.07) no safe exit left while warned")]
        public void SafetyStopInFrontOfTheFire_WarningWasNotFollowed(bool intoFire, ItemResult goal)
        {
            var t = Tracker("E1");
            t.Tick(1, ReplayTests.At("corridor"));
            t.Tick(1, ReplayTests.At("warning"));
            var p = ReplayTests.At("warning");
            if (intoFire) p.InHazard = true; else p.SafeExitExists = false;
            t.Tick(1, p);
            Assert.That(t.Sheet.Find(StageScoring.ItemEvacHeedWarning).Result, Is.EqualTo(ItemResult.Failed));
            Assert.That(t.Sheet.Find(StageScoring.ItemReachAssembly).Result, Is.EqualTo(goal));
            Assert.That(ScoreCalculator.Compute(t.Sheet, t.BuildEndState()).Outcome, Is.EqualTo(SessionOutcome.SafetyTermination));
        }

        [TestCase(TestName = "IT-03-09 (TC-06-03, FR-01.05)")]
        public void StagesAreLockedUntilTheExpertReview()
        {
            Assert.That(ScenarioCatalog.All.Select(s => s.Id), Is.EqualTo(new[] { "L0", "F1", "F2", "F3", "F4", "E1", "E2", "E3" }));
            Assert.That(ScenarioCatalog.All.Where(s => ScenarioCatalog.CanSelect(s, false)), Is.Empty);
            Assert.That(ScenarioCatalog.CanSelect(null, true), Is.False);
        }

        [TestCase("F1", "E1", TestName = "IT-03-10 (TC-23) F1")]
        [TestCase("F2", "E3", TestName = "IT-03-10 (TC-23) F2")]
        [TestCase("F3", "E3", TestName = "IT-03-10 (TC-23) F3")]
        [TestCase("F4", "E2", TestName = "IT-03-10 (TC-23) F4")]
        public void FireStageLeadsToTheEvacuationOfTheSamePlace(string fire, string evacuation)
        {
            var from = ScenarioCatalog.Find(fire);
            Assert.That(from.EvacuationId, Is.EqualTo(evacuation));
            Assert.That(ScenarioCatalog.Find(evacuation).Venue, Is.EqualTo(from.Venue));
        }

        [TestCase(TestName = "IT-03-11 (FR-02.07)")]
        public void AlarmRaisedInTheFireStage_CountsInTheEvacuation()
        {
            var t = new EvacuationTracker("E1", 120, true, null);
            t.Tick(1, ReplayTests.At("corridor"));
            Assert.That(t.Sheet.Find(StageScoring.ItemEvacAlarm).Result, Is.EqualTo(ItemResult.Passed));
        }
    }
}
