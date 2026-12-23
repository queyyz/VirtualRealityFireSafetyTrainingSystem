using System.Linq;
using NUnit.Framework;
using VRFireSafety.Core;

namespace VRFireSafety.Tests
{
    /// <summary>TC-10 and TC-25: score, boundaries and status (FR-04.02 to FR-04.04, FR-04.09, FR-04.10).</summary>
    public class ScoringTests
    {
        private const ItemResult P = ItemResult.Passed, X = ItemResult.Failed, N = ItemResult.NotApplicable;

        /// <summary>Builds a sheet straight from the SRS weights and item counts, e.g. "15:P 30:PXP".</summary>
        private static ScoreSheet Sheet(string spec)
        {
            var s = new ScoreSheet();
            int k = 0;
            foreach (var part in spec.Split(' '))
            {
                var a = part.Split(':');
                var c = s.AddComponent("c" + k, "c" + k, double.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture));
                for (int i = 0; i < a[1].Length; i++)
                    c.Items.Add(new ScoreItem { Id = "c" + k + "i" + i, FailFeedback = "แนะนำ c" + k + "i" + i, Result = a[1][i] == 'P' ? P : a[1][i] == 'X' ? X : a[1][i] == 'N' ? N : ItemResult.Pending });
                k++;
            }
            return s;
        }

        // Fire weights 20/30/20/20/10 (items 1,2,1,4,1 per warning); evacuation 15/30/25/15/15.
        [TestCase("20:P 30:PP 20:P 20:PPPP 10:P", 100, 100, TestName = "TC-10-01")]
        [TestCase("20:P 30:PP 20:P 20:PPPX 10:P", 95, 100, TestName = "TC-10-02")]
        [TestCase("20:P 30:PP 20:N 20:NNNN 10:P", 100, 60, TestName = "TC-10-03")]
        [TestCase("20:X 30:PP 20:P 20:PPPP 10:P", 80, 100, TestName = "TC-10-04")]
        [TestCase("20:P 30:XP 20:P 20:PPPP 10:P", 85, 100, TestName = "TC-10-05")]
        [TestCase("20:P 30:PP 20:X 20:PPPP 10:N", 77.7777778, 90, TestName = "TC-10-06")]
        [TestCase("15:P 30:PPP 25:P 15:PX 15:P", 92.5, 100, TestName = "TC-10-07")]
        [TestCase("20:P 30:PP 20:P 20:P.X. 10:N", 83.3333333, 90, TestName = "TC-10-08")]
        [TestCase("15:P 30:PPP 25:P 15:N 15:P", 100, 85, TestName = "TC-10-09")]
        [TestCase("15:P 30:PPX 25:P 15:P 15:P", 90, 100, TestName = "TC-10-10")]
        [TestCase("15:P 30:PPP 25:N 15:N 15:P", 100, 60, TestName = "TC-10-11")]
        public void Total(string spec, double total, double weight)
        {
            var r = ScoreCalculator.Compute(Sheet(spec), new StageEndState { GoalsMet = true });
            Assert.That(r.RawTotal, Is.EqualTo(total).Within(1e-6));
            Assert.That(r.ApplicableWeight, Is.EqualTo(weight).Within(1e-6));
        }

        [TestCase(TestName = "TC-10-12")]
        public void ElevatorInE3_MissesTheGoal()
        {
            var r = ScoreCalculator.Compute(Sheet("15:P 30:PP 25:X 15:P 15:P"), new StageEndState { GoalsMet = false });
            Assert.That(r.RawTotal, Is.EqualTo(75).Within(1e-6));
            Assert.That(r.Outcome, Is.EqualTo(SessionOutcome.NeedsPractice));
        }

        [TestCase(0, SessionOutcome.NeedsPractice, "0.0", TestName = "TC-10-13")]
        [TestCase(79, SessionOutcome.NeedsPractice, "79.0", TestName = "TC-10-14")]
        [TestCase(79.96, SessionOutcome.NeedsPractice, "80.0", TestName = "TC-10-15")]
        [TestCase(80, SessionOutcome.Pass, "80.0", TestName = "TC-10-16")]
        [TestCase(80.04, SessionOutcome.Pass, "80.0", TestName = "TC-10-17")]
        [TestCase(100, SessionOutcome.Pass, "100.0", TestName = "TC-10-18")]
        public void Boundary80(double score, SessionOutcome expected, string shown)
        {
            var c = System.Globalization.CultureInfo.InvariantCulture;
            var r = ScoreCalculator.Compute(Sheet(score.ToString(c) + ":P " + (100 - score).ToString(c) + ":X"), new StageEndState { GoalsMet = true });
            Assert.That(r.Outcome, Is.EqualTo(expected));
            Assert.That(r.DisplayTotal.ToString("0.0", c), Is.EqualTo(shown));
        }

        // Decision table: aborted, incomplete data, safety, critical, goal met, score.
        [TestCase(true, false, false, false, true, 100, SessionOutcome.Aborted, false, TestName = "TC-10-19")]
        [TestCase(false, true, false, false, true, 100, SessionOutcome.Incomplete, false, TestName = "TC-10-20")]
        [TestCase(false, false, true, false, true, 100, SessionOutcome.SafetyTermination, true, TestName = "TC-10-21")]
        [TestCase(false, false, true, true, false, 50, SessionOutcome.SafetyTermination, true, TestName = "TC-10-22")]
        [TestCase(false, false, false, true, true, 90, SessionOutcome.NeedsPractice, true, TestName = "TC-10-23")]
        [TestCase(false, false, false, false, false, 85, SessionOutcome.NeedsPractice, true, TestName = "TC-10-24")]
        [TestCase(false, false, false, false, true, 70, SessionOutcome.NeedsPractice, true, TestName = "TC-10-25")]
        [TestCase(false, false, false, false, true, 90, SessionOutcome.Pass, true, TestName = "TC-10-26")]
        public void Status(bool aborted, bool incomplete, bool safety, bool critical, bool goal, double score, SessionOutcome expected, bool hasScore)
        {
            var end = new StageEndState { Aborted = aborted, DataIncomplete = incomplete, SafetyTerminated = safety, CriticalError = critical, GoalsMet = goal };
            var r = ScoreCalculator.Compute(Sheet(score + ":P " + (100 - score) + ":X"), end);
            Assert.That(r.Outcome, Is.EqualTo(expected));
            Assert.That(r.HasScore, Is.EqualTo(hasScore));
            Assert.That(r.OutcomeReason, Is.Not.Empty);
            Assert.That(ScoreCalculator.ThaiOutcome(r.Outcome), Does.Match("[ก-๙]"));
        }

        [TestCase(TestName = "TC-10-27")]
        public void NoApplicableWeight_IsIncompleteWithoutScore()
        {
            var r = ScoreCalculator.Compute(Sheet("20:N 30:NN"), new StageEndState { GoalsMet = true });
            Assert.That(r.Outcome, Is.EqualTo(SessionOutcome.Incomplete));
            Assert.That(r.HasScore, Is.False);
        }

        [TestCase(TestName = "TC-10-28")]
        public void FireSheet_MatchesSrsWeightsAndItems()
        {
            var s = StageScoring.CreateFireSheet();
            Assert.That(s.Components.Select(c => c.Weight), Is.EqualTo(new double[] { 20, 30, 20, 20, 10 }));
            Assert.That(s.Components.Select(c => c.Items.Count), Is.EqualTo(new[] { 1, 2, 1, 4, 1 }));
        }

        [TestCase(TestName = "TC-10-29")]
        public void EvacuationSheet_MatchesSrsWeights()
        {
            Assert.That(StageScoring.CreateEvacuationSheet("E1").Components.Select(c => c.Weight), Is.EqualTo(new double[] { 15, 30, 25, 15, 15 }));
        }

        // FR-04.10: route items E1=1, E2=3, E3=2; one safety item in every stage.
        [TestCase("E1", 1, TestName = "TC-10-30")]
        [TestCase("E2", 3, TestName = "TC-10-31")]
        [TestCase("E3", 2, TestName = "TC-10-32")]
        public void EvacuationItems_MatchSrsPerStage(string stage, int routeItems)
        {
            var s = StageScoring.CreateEvacuationSheet(stage);
            Assert.Multiple(() =>
            {
                Assert.That(s.FindComponent(StageScoring.EvacRoute).Items, Has.Count.EqualTo(routeItems), stage + " route items");
                Assert.That(s.FindComponent(StageScoring.EvacSafety).Items, Has.Count.EqualTo(1), stage + " safety items");
            });
        }

        [TestCase(TestName = "TC-25-01")]
        public void FirstDecisionCounts_LaterOneIsFeedbackOnly()
        {
            var s = StageScoring.CreateFireSheet();
            Assert.That(s.IsPending(StageScoring.ItemFirstExtinguisher), Is.True);
            Assert.That(s.SetOnce(StageScoring.ItemFirstExtinguisher, X), Is.True);
            Assert.That(s.SetOnce(StageScoring.ItemFirstExtinguisher, P), Is.False);
            var item = s.Find(StageScoring.ItemFirstExtinguisher);
            Assert.That(item.Result, Is.EqualTo(X));
            Assert.That(item.Corrections, Has.Count.EqualTo(1));
            Assert.That(ScoreCalculator.Compute(s, new StageEndState()).Feedback, Does.Contain(item.FailFeedback));
        }

        [TestCase(FireStageEnd.Extinguished, N, P, X, TestName = "TC-10-33")]
        [TestCase(FireStageEnd.EvacuatedByChoice, N, P, N, TestName = "TC-10-34")]
        [TestCase(FireStageEnd.EvacuatedAfterWarning, P, P, N, TestName = "TC-10-35")]
        [TestCase(FireStageEnd.ContinuedAfterWarning, X, X, N, TestName = "TC-10-36")]
        public void FireStageEnd_SettlesTheItemsLeft(FireStageEnd how, ItemResult warning, ItemResult decision, ItemResult untouchedSteps)
        {
            var s = StageScoring.CreateFireSheet();
            StageEndState end = StageScoring.FinishFireStage(s, new PassSequence(), how, false);
            Assert.That(s.Find(StageScoring.ItemHeedWarning).Result, Is.EqualTo(warning));
            Assert.That(s.Find(StageScoring.ItemSafeDecision).Result, Is.EqualTo(decision));
            foreach (PassStep step in System.Enum.GetValues(typeof(PassStep)))
                Assert.That(s.Find(PassSequence.ItemId(step)).Result, Is.EqualTo(untouchedSteps), step.ToString());
            Assert.That(end.GoalsMet, Is.EqualTo(how != FireStageEnd.ContinuedAfterWarning));
            Assert.That(end.SafetyTerminated, Is.EqualTo(how == FireStageEnd.ContinuedAfterWarning));
        }

        [TestCase(SessionOutcome.Pass, "passed", TestName = "TC-10-37")]
        [TestCase(SessionOutcome.NeedsPractice, "needs_practice", TestName = "TC-10-38")]
        [TestCase(SessionOutcome.SafetyTermination, "safety_terminated", TestName = "TC-10-39")]
        [TestCase(SessionOutcome.Aborted, "aborted", TestName = "TC-10-40")]
        [TestCase(SessionOutcome.Incomplete, "incomplete", TestName = "TC-10-41")]
        public void StatusCode_IsTheDocumentedOne(SessionOutcome outcome, string code)
        {
            Assert.That(ScoreCalculator.StatusCode(outcome), Is.EqualTo(code));
        }

        [TestCase(TestName = "TC-25-02")]
        public void SameMistakeTwice_LosesPointsOnce()
        {
            var s = Sheet("20:. 80:P");
            s.SetOnce("c0i0", X);
            s.SetOnce("c0i0", X);
            var r = ScoreCalculator.Compute(s, new StageEndState { GoalsMet = true });
            Assert.That(r.RawTotal, Is.EqualTo(80).Within(1e-6));
            Assert.That(s.Find("c0i0").Corrections, Is.Empty);
        }

        [TestCase(TestName = "TC-25-03")]
        public void ComponentNotOnThePath_ShowsNA()
        {
            var s = Sheet("20:P 80:.");
            s.MarkPendingNotApplicable("c1");
            s.MarkPendingNotApplicable("missing");
            Assert.That(CsvExport.Components(s.ToRecord()), Is.EqualTo("c0=20/20;c1=N/A"));
            Assert.That(s.FindComponent("c1").Earned, Is.EqualTo(0));
            Assert.That(() => s.SetOnce("missing", P), Throws.ArgumentException);
            Assert.That(s.IsPending("missing"), Is.False);
        }
    }
}
