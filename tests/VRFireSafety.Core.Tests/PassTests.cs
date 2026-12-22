using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using VRFireSafety.Core;

namespace VRFireSafety.Tests
{
    /// <summary>TC-05: order of the PASS steps (FR-02.05, FR-04.09).</summary>
    public class PassTests
    {
        // P=Pull A=Aim Q=Squeeze W=Sweep. "failed" lists the steps judged wrong on their first attempt.
        [TestCase("PAQW", "", TestName = "TC-05-01")]
        [TestCase("PQAW", "Q", TestName = "TC-05-02")]
        [TestCase("APQW", "A", TestName = "TC-05-03")]
        [TestCase("PAW", "WQ", TestName = "TC-05-04")]
        [TestCase("QPAQW", "Q", TestName = "TC-05-05")]
        [TestCase("", "PAQW", TestName = "TC-05-06")]
        public void Order(string attempts, string failed)
        {
            const string keys = "PAQW";
            var p = new PassSequence();
            foreach (char c in attempts) p.RecordAttempt((PassStep)keys.IndexOf(c), out _, out _);
            p.FailPending();
            var actual = keys.Where((c, i) => p.GetResult((PassStep)i) == ItemResult.Failed);
            Assert.That(actual, Is.EquivalentTo(failed));
        }

        [TestCase(TestName = "TC-05-07")]
        public void SkippedStep_IsReported()
        {
            var p = new PassSequence();
            p.RecordAttempt(PassStep.Pull, out _, out _);
            bool judged = p.RecordAttempt(PassStep.Squeeze, out ItemResult r, out List<PassStep> skipped);
            Assert.That(judged, Is.True);
            Assert.That(r, Is.EqualTo(ItemResult.Failed));
            Assert.That(skipped, Is.EqualTo(new[] { PassStep.Aim }));
            Assert.That(PassSequence.ThaiName(PassStep.Aim), Does.Contain("ฐานไฟ"));
            Assert.That(p.RecordAttempt(PassStep.Squeeze, out r, out _), Is.False, "first attempt counts");
            Assert.That(r, Is.EqualTo(ItemResult.Failed));
        }

        [TestCase(TestName = "TC-05-08")]
        public void StepsNotReachedBecauseOfEvacuation_AreNotApplicable()
        {
            var p = new PassSequence();
            p.RecordAttempt(PassStep.Pull, out _, out _);
            p.MarkPendingNotApplicable();
            Assert.That(p.IsDone(PassStep.Pull), Is.True);
            Assert.That(p.GetResult(PassStep.Pull), Is.EqualTo(ItemResult.Passed));
            Assert.That(p.GetResult(PassStep.Sweep), Is.EqualTo(ItemResult.NotApplicable));
        }
    }
}
