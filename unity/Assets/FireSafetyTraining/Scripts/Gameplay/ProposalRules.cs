using System;
using RuleCore = VRFireSafety.Core;

namespace FireSafetyTraining
{
    /// <summary>
    /// Bridge between this game's types and the proposal's rule core (Scripts/Core).
    /// Class F in this game is the proposal's class K (kitchen oil/fat).
    /// </summary>
    public static class ProposalRules
    {
        public static RuleCore.FireClass ToCore(FireType fire)
        {
            switch (fire)
            {
                case FireType.ClassA: return RuleCore.FireClass.A;
                case FireType.ClassB: return RuleCore.FireClass.B;
                case FireType.ClassC: return RuleCore.FireClass.C;
                case FireType.ClassF: return RuleCore.FireClass.K;
                default: throw new ArgumentOutOfRangeException(nameof(fire), fire, "Unknown fire class");
            }
        }

        public static RuleCore.ExtinguisherType ToCore(ExtinguisherType type)
        {
            switch (type)
            {
                case ExtinguisherType.Water: return RuleCore.ExtinguisherType.Water;
                case ExtinguisherType.Foam: return RuleCore.ExtinguisherType.Foam;
                case ExtinguisherType.CarbonDioxide: return RuleCore.ExtinguisherType.CO2;
                case ExtinguisherType.DryChemicalABC: return RuleCore.ExtinguisherType.DryChemicalABC;
                case ExtinguisherType.CleanAgent: return RuleCore.ExtinguisherType.CleanAgent;
                case ExtinguisherType.WetChemical: return RuleCore.ExtinguisherType.WetChemical;
                default: throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown extinguisher type");
            }
        }

        public static bool IsKnown(FireType fire)
        {
            return Enum.IsDefined(typeof(FireType), fire);
        }

        public static bool IsKnown(ExtinguisherType type)
        {
            return Enum.IsDefined(typeof(ExtinguisherType), type);
        }

        public static RuleCore.SprayEffect Effect(FireType fire, ExtinguisherType type)
        {
            return RuleCore.ExtinguisherRules.GetEffect(ToCore(fire), ToCore(type));
        }

        /// <summary>Collapse the proposal's five effects into this game's four compatibility results.</summary>
        public static CompatibilityResult ToCompatibility(RuleCore.SprayEffect effect)
        {
            switch (effect)
            {
                case RuleCore.SprayEffect.Effective: return CompatibilityResult.Extinguish;
                case RuleCore.SprayEffect.Spread:
                case RuleCore.SprayEffect.Critical: return CompatibilityResult.Dangerous;
                default: return CompatibilityResult.Ineffective; // Ineffective, and CO2 on class A (reignites)
            }
        }
    }
}
