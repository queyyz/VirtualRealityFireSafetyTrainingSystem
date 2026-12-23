using NUnit.Framework;
using VRFireSafety.Core;

namespace VRFireSafety.Tests
{
    /// <summary>TC-03: boundary values of the fire level, the agent time and the 60 s limit
    /// (FR-02.01, FR-02.02, FR-02.06, FR-02.10, FR-02.11, FR-02.12).</summary>
    public class FireLevelTests
    {
        private static FireModel Model(ExtinguisherType? type = null, FireModelSettings s = null)
        {
            var m = new FireModel(FireClass.A, s ?? new FireModelSettings());
            if (type.HasValue) m.EquipExtinguisher(type.Value);
            return m;
        }

        private static EvacuationReason Run(FireModel m, int seconds, bool spray = false, bool onFire = false, bool onBase = false)
        {
            for (int i = 0; i < seconds; i++) m.Tick(1, spray, onFire, onBase);
            return m.Warning;
        }

        [TestCase(0, 20, TestName = "TC-03-01")]
        [TestCase(1, 21, TestName = "TC-03-02")]
        [TestCase(10, 30, TestName = "TC-03-03")]
        public void Level_GrowsOnePerSecond(int seconds, double expected)
        {
            var m = Model();
            Run(m, seconds);
            Assert.That(m.Level, Is.EqualTo(expected).Within(1e-6));
        }

        [TestCase(EvacuationReason.None, "", TestName = "TC-03-20")]
        [TestCase(EvacuationReason.FireTooLarge, "level_60", TestName = "TC-03-21")]
        [TestCase(EvacuationReason.AgentEmpty, "agent_empty", TestName = "TC-03-22")]
        [TestCase(EvacuationReason.CriticalError, "critical_error", TestName = "TC-03-23")]
        [TestCase(EvacuationReason.TimeLimit, "over_60_seconds", TestName = "TC-03-24")]
        public void ReasonCode(EvacuationReason reason, string code)
        {
            Assert.That(FireModel.ReasonCode(reason), Is.EqualTo(code));
        }

        [TestCase(39, EvacuationReason.None, TestName = "TC-03-04")]
        [TestCase(40, EvacuationReason.FireTooLarge, TestName = "TC-03-05")]
        [TestCase(41, EvacuationReason.FireTooLarge, TestName = "TC-03-06")]
        public void Warning_AtLevel60(int seconds, EvacuationReason expected)
        {
            var m = Model();
            Assert.That(Run(m, seconds), Is.EqualTo(expected), "level " + m.Level);
        }

        [TestCase(59, EvacuationReason.None, TestName = "TC-03-07")]
        [TestCase(60, EvacuationReason.None, TestName = "TC-03-08")]
        [TestCase(61, EvacuationReason.TimeLimit, TestName = "TC-03-09")]
        public void Warning_AfterMoreThan60Seconds(int seconds, EvacuationReason expected)
        {
            var m = Model(null, new FireModelSettings { GrowthPerSecond = 0 }); // isolates the time condition
            Assert.That(Run(m, seconds), Is.EqualTo(expected));
        }

        [TestCase(9, 1, EvacuationReason.None, TestName = "TC-03-10")]
        [TestCase(10, 0, EvacuationReason.AgentEmpty, TestName = "TC-03-11")]
        [TestCase(11, 0, EvacuationReason.AgentEmpty, TestName = "TC-03-12")]
        public void Agent_LastsTenSeconds(int seconds, double left, EvacuationReason expected)
        {
            var m = Model(ExtinguisherType.DryChemicalABC);
            Assert.That(Run(m, seconds, true), Is.EqualTo(expected));
            Assert.That(m.AgentRemaining, Is.EqualTo(left).Within(1e-6));
        }

        [TestCase(true, 13, TestName = "TC-03-13")]
        [TestCase(false, 17, TestName = "TC-03-14")]
        public void Spray_BaseOrOffBase(bool onBase, double expected)
        {
            var m = Model(ExtinguisherType.Water);
            m.Tick(1, true, true, onBase);
            Assert.That(m.Level, Is.EqualTo(expected).Within(1e-6));
        }

        [TestCase(TestName = "TC-03-15")]
        public void LevelZero_IsOutAndStopsGrowing()
        {
            var m = Model(ExtinguisherType.Water, new FireModelSettings { StartLevel = 7 });
            var r = m.Tick(1, true, true, true);
            Assert.That(r.JustExtinguished, Is.True);
            m.Tick(5, false, false, false);
            Assert.That(m.Level, Is.EqualTo(0));
            Assert.That(m.Warning, Is.EqualTo(EvacuationReason.None));
        }

        [TestCase(TestName = "TC-03-16")]
        public void JustAboveZero_IsNotOut()
        {
            var m = Model(ExtinguisherType.Water, new FireModelSettings { StartLevel = 8 });
            m.Tick(1, true, true, true);
            Assert.That(m.Level, Is.EqualTo(1).Within(1e-6));
            Assert.That(m.Extinguished, Is.False);
        }

        [TestCase(TestName = "TC-03-17")]
        public void AgentCountsOnlyWhileSqueezing_AndPerExtinguisher()
        {
            var m = Model(ExtinguisherType.Water);
            Run(m, 4, true);
            Run(m, 3);
            Assert.That(m.AgentRemaining, Is.EqualTo(6).Within(1e-6));
            m.EquipExtinguisher(ExtinguisherType.Foam);
            Assert.That(m.AgentRemaining, Is.EqualTo(10).Within(1e-6));
            m.EquipExtinguisher(ExtinguisherType.Water);
            Assert.That(m.AgentRemaining, Is.EqualTo(6).Within(1e-6));
            m.UnequipExtinguisher();
            Assert.That(m.AgentRemaining, Is.EqualTo(0));
            Assert.That(m.Tick(1, true, true, true).Sprayed, Is.False);
        }

        [TestCase(TestName = "TC-03-18")]
        public void Level_IsCappedAt100()
        {
            var m = Model(null, new FireModelSettings { StartLevel = 99 });
            Run(m, 5);
            Assert.That(m.Level, Is.EqualTo(100));
        }

        [TestCase(TestName = "TC-03-19")]
        public void EveryWarningReason_HasThaiText()
        {
            foreach (var r in new[] { EvacuationReason.FireTooLarge, EvacuationReason.AgentEmpty, EvacuationReason.CriticalError, EvacuationReason.TimeLimit })
                Assert.That(FireModel.ThaiReason(r), Does.Match("[ก-๙]"));
            Assert.That(FireModel.ThaiReason(EvacuationReason.None), Is.Empty);
        }
    }
}
