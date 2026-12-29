using System;
using System.Linq;
using NUnit.Framework;
using VRFireSafety.Core;

namespace VRFireSafety.Tests
{
    /// <summary>TC-03-25, TC-03-26, TC-25-04 and TC-25-05: warnings have text and sound (UI-01), a safety stop says why above the score (UI-03).</summary>
    public class WarningAndResultTests
    {
        private const int Rate = 22050;

        [TestCase(TestName = "TC-03-25")]
        public void EveryWarning_HasThaiTextAndSound()
        {
            var fire = new[] { EvacuationReason.FireTooLarge, EvacuationReason.AgentEmpty, EvacuationReason.CriticalError, EvacuationReason.TimeLimit }.Select(FireModel.ReasonCode);
            var constants = typeof(WarningCatalog).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()).ToArray();
            Assert.That(WarningCatalog.All.Select(w => w.Code), Is.EquivalentTo(constants)); // each code once, none forgotten
            Assert.That(fire, Is.SubsetOf(constants));

            foreach (var w in WarningCatalog.All)
            {
                Assert.That(w.Text, Does.Match("[ก-๙]"), w.Code);
                var sound = WarningCatalog.Samples(w.Tone, Rate);
                Assert.That(sound.Length / (double)Rate, Is.InRange(0.3, 2.0), w.Code);
                Assert.That(sound.Max(x => Math.Abs(x)), Is.InRange(0.5f, 1f), w.Code); // the alarm bell peaks at 0.35
            }
            var tones = Enum.GetValues(typeof(WarningTone)).Cast<WarningTone>().Select(t => WarningCatalog.Samples(t, Rate)).ToArray();
            for (int i = 0; i < tones.Length; i++)
                for (int k = 0; k < i; k++) Assert.That(tones[i], Is.Not.EqualTo(tones[k]));
        }

        [TestCase(TestName = "TC-03-26")]
        public void WarningTone_FitsWhatTheTextAsksFor()
        {
            Func<WarningTone, string[]> codes = tone => WarningCatalog.All.Where(w => w.Tone == tone).Select(w => w.Code).ToArray();
            Assert.That(codes(WarningTone.Evacuate), Is.EquivalentTo(new[] { "level_60", "agent_empty", "critical_error", "over_60_seconds" }));
            Assert.That(codes(WarningTone.TurnBack), Is.EquivalentTo(new[] { "blocked_route", "returned_to_room", "entered_elevator", "elevator_not_working", "went_upstairs", "entered_restroom" }));
            Assert.That(codes(WarningTone.Caution), Is.EquivalentTo(new[] { "wrong_extinguisher", "pass_out_of_order", "breaker_off_still_class_c", "standing_in_smoke" }));
        }

        private static string[] Page(StageEndState end)
        {
            var sheet = new ScoreSheet();
            sheet.AddComponent("a", "หัวข้อ", 100).Items.Add(new ScoreItem { Id = "i", Result = ItemResult.Passed });
            return ResultPage.Text(sheet, ScoreCalculator.Compute(sheet, end), "หมายเหตุ", true, "").Split('\n');
        }

        [TestCase(TestName = "TC-25-04")]
        public void SafetyStop_ShowsTheReasonAboveTheScore()
        {
            var page = Page(new StageEndState { GoalsMet = false, SafetyTerminated = true, SafetyReason = "เหตุที่ยุติ" });
            Assert.That(page.Take(4), Is.EqualTo(new[] { "ผล: ยุติเพื่อความปลอดภัย", "เหตุผล: เหตุที่ยุติ · หมายเหตุ", "คะแนน 100.0 / 100", "" }));
        }

        [TestCase(TestName = "TC-25-05")]
        public void OtherResults_KeepTheScoreOnTheFirstLine()
        {
            Assert.That(Page(new StageEndState { GoalsMet = true })[0], Is.EqualTo("ผล: ผ่าน   คะแนน 100.0 / 100"));
            var aborted = Page(new StageEndState { Aborted = true });
            Assert.That(aborted[0], Is.EqualTo("ผล: หยุดกลางคัน"));
            Assert.That(aborted, Has.None.Contains(" / 100")); // no total
        }
    }
}
