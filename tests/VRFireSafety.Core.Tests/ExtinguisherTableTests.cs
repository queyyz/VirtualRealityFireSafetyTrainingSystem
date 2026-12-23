using System.Collections.Generic;
using NUnit.Framework;
using VRFireSafety.Core;

namespace VRFireSafety.Tests
{
    /// <summary>TC-04: decision table of 4 fire classes x 6 extinguishers (FR-02.02, FR-02.03, FR-02.09, FR-02.13).
    /// Expected values come from SRS 1.3 and the proposal table 3.6(1), not from the code.</summary>
    public class ExtinguisherTableTests
    {
        private const double Start = 20;

        // Proposal table 3.6(1), written out here so the texts are not checked against the code's own table.
        private static readonly HashSet<(FireClass, ExtinguisherType)> Suitable = new()
        {
            (FireClass.A, ExtinguisherType.Water), (FireClass.A, ExtinguisherType.Foam), (FireClass.A, ExtinguisherType.DryChemicalABC),
            (FireClass.B, ExtinguisherType.Foam), (FireClass.B, ExtinguisherType.DryChemicalABC), (FireClass.B, ExtinguisherType.CO2),
            (FireClass.C, ExtinguisherType.DryChemicalABC), (FireClass.C, ExtinguisherType.CO2), (FireClass.C, ExtinguisherType.CleanAgent),
            (FireClass.K, ExtinguisherType.WetChemical)
        };
        private static readonly HashSet<(FireClass, ExtinguisherType)> AwaitingExpert = new()
        {
            (FireClass.A, ExtinguisherType.WetChemical), (FireClass.B, ExtinguisherType.CleanAgent),
            (FireClass.B, ExtinguisherType.WetChemical), (FireClass.C, ExtinguisherType.WetChemical)
        };

        private static FireModel Equip(FireClass fire, ExtinguisherType type)
        {
            var m = new FireModel(fire, new FireModelSettings());
            m.EquipExtinguisher(type);
            return m;
        }

        // Suitable: 1 s at the base changes the level by +1 - 8 = -7.
        [TestCase(FireClass.A, ExtinguisherType.Water, TestName = "TC-04-01")]
        [TestCase(FireClass.A, ExtinguisherType.Foam, TestName = "TC-04-02")]
        [TestCase(FireClass.A, ExtinguisherType.DryChemicalABC, TestName = "TC-04-03")]
        [TestCase(FireClass.B, ExtinguisherType.Foam, TestName = "TC-04-08")]
        [TestCase(FireClass.B, ExtinguisherType.DryChemicalABC, TestName = "TC-04-09")]
        [TestCase(FireClass.B, ExtinguisherType.CO2, TestName = "TC-04-10")]
        [TestCase(FireClass.C, ExtinguisherType.DryChemicalABC, TestName = "TC-04-15")]
        [TestCase(FireClass.C, ExtinguisherType.CO2, TestName = "TC-04-16")]
        [TestCase(FireClass.C, ExtinguisherType.CleanAgent, TestName = "TC-04-17")]
        [TestCase(FireClass.K, ExtinguisherType.WetChemical, TestName = "TC-04-24")]
        public void Suitable_ReducesAndExtinguishes(FireClass fire, ExtinguisherType type)
        {
            var m = Equip(fire, type);
            m.Tick(1, true, true, true);
            Assert.That(m.Level, Is.EqualTo(Start - 7).Within(1e-6));
            m.Tick(1, true, true, true);
            m.Tick(1, true, true, true);
            Assert.That(m.Extinguished, Is.True);
        }

        // Half effect: +1 - 4 = -3 per second, never out, back to the level before the burst within 5 s.
        [TestCase(FireClass.A, ExtinguisherType.CO2, TestName = "TC-04-04")]
        [TestCase(FireClass.A, ExtinguisherType.CleanAgent, TestName = "TC-04-05")]
        [TestCase(FireClass.K, ExtinguisherType.Foam, TestName = "TC-04-20")]
        [TestCase(FireClass.K, ExtinguisherType.DryChemicalABC, TestName = "TC-04-21")]
        [TestCase(FireClass.K, ExtinguisherType.CO2, TestName = "TC-04-22")]
        [TestCase(FireClass.K, ExtinguisherType.CleanAgent, TestName = "TC-04-23")]
        public void HalfEffect_NeverExtinguishes_AndReignites(FireClass fire, ExtinguisherType type)
        {
            var m = Equip(fire, type);
            m.Tick(1, true, true, true);
            double afterOneSecond = m.Level;
            double lowest = m.Level;
            for (int i = 0; i < 8; i++)
            {
                m.Tick(1, true, true, true);
                if (m.Level < lowest) lowest = m.Level;
            }
            for (int i = 0; i < 5; i++) m.Tick(1, false, false, false);
            Assert.Multiple(() =>
            {
                Assert.That(afterOneSecond, Is.EqualTo(Start - 3).Within(1e-6), "half of 8 per second");
                Assert.That(lowest, Is.GreaterThan(0), "level must stay above 0");
                Assert.That(m.Extinguished, Is.False);
                Assert.That(m.Level, Is.GreaterThanOrEqualTo(Start), "back within 5 s");
            });
        }

        [TestCase(TestName = "TC-04-07")]
        public void WaterOnB_JumpsFifteenOnce()
        {
            var m = Equip(FireClass.B, ExtinguisherType.Water);
            for (int i = 0; i < 10; i++) m.Tick(1, false, false, false); // 30, as in the FR-02.03 example
            m.Tick(0, true, true, true);
            Assert.That(m.Level, Is.EqualTo(45).Within(1e-6));
            m.Tick(1, true, true, true);
            Assert.That(m.Level, Is.EqualTo(46).Within(1e-6), "same burst does not jump again");
            m.Tick(1, false, false, false);
            m.Tick(0, true, true, true);
            Assert.That(m.Level, Is.EqualTo(62).Within(1e-6), "a new burst jumps again");
        }

        [TestCase(FireClass.C, ExtinguisherType.Water, TestName = "TC-04-13")]
        [TestCase(FireClass.C, ExtinguisherType.Foam, TestName = "TC-04-14")]
        [TestCase(FireClass.K, ExtinguisherType.Water, TestName = "TC-04-19")]
        public void Critical_StopsSprayAndWarns(FireClass fire, ExtinguisherType type)
        {
            var m = Equip(fire, type);
            var r = m.Tick(0.1, true, true, true);
            Assert.Multiple(() =>
            {
                Assert.That(r.CriticalApplied, Is.True);
                Assert.That(m.CriticalErrorOccurred, Is.True);
                Assert.That(r.NewWarning, Is.EqualTo(EvacuationReason.CriticalError));
                Assert.That(m.Tick(0.1, true, true, true).Sprayed, Is.False, "spraying stopped");
                Assert.That(ExtinguisherRules.WrongChoiceExplanation(fire, type), Does.Contain("วิกฤต"));
            });
        }

        // The documents do not define these pairs yet. Asked in TC-02 / TBD-01.
        [TestCase(FireClass.A, ExtinguisherType.WetChemical, TestName = "TC-04-06")]
        [TestCase(FireClass.B, ExtinguisherType.CleanAgent, TestName = "TC-04-11")]
        [TestCase(FireClass.B, ExtinguisherType.WetChemical, TestName = "TC-04-12")]
        [TestCase(FireClass.C, ExtinguisherType.WetChemical, TestName = "TC-04-18")]
        public void Undefined(FireClass fire, ExtinguisherType type)
        {
            Assert.Ignore("No expected result until the fire expert answers TBD-01.");
        }

        [TestCase(TestName = "TC-04-25")]
        public void Rack_HasFourTypesPerStage()
        {
            foreach (var f in new[] { FireClass.A, FireClass.B, FireClass.C })
                Assert.That(ExtinguisherRules.RackFor(f), Is.EquivalentTo(new[] { ExtinguisherType.Water, ExtinguisherType.Foam, ExtinguisherType.DryChemicalABC, ExtinguisherType.CO2 }));
            Assert.That(ExtinguisherRules.RackFor(FireClass.K), Is.EquivalentTo(new[] { ExtinguisherType.Water, ExtinguisherType.DryChemicalABC, ExtinguisherType.CO2, ExtinguisherType.WetChemical }));
        }

        [TestCase(TestName = "TC-04-26")]
        public void Texts_AreThaiAndComplete()
        {
            foreach (var f in ExtinguisherRules.AllClasses)
            {
                Assert.That(ExtinguisherRules.ThaiName(f), Does.Match("[ก-๙]"));
                Assert.That(ExtinguisherRules.Examples(f), Is.Not.Empty);
                Assert.That(ExtinguisherRules.SuitableText(f), Is.Not.Empty);
                Assert.That(ExtinguisherRules.ForbiddenText(f), Is.Not.Empty);
                foreach (var t in ExtinguisherRules.AllTypes)
                    if (!AwaitingExpert.Contains((f, t)))
                        Assert.That(ExtinguisherRules.WrongChoiceExplanation(f, t), Suitable.Contains((f, t)) ? Is.Empty : Does.Match("[ก-๙]"), f + " " + t);
            }
            var labels = new HashSet<string>();
            foreach (var t in ExtinguisherRules.AllTypes)
            {
                Assert.That(ExtinguisherRules.ThaiName(t), Does.Match("[ก-๙]"));
                Assert.That(ExtinguisherRules.SuitsClassesText(t), Is.Not.EqualTo("-"));
                Assert.That(labels.Add(ExtinguisherRules.ShortLabel(t)), Is.True);
            }
        }
    }
}
