// Core rules for the VR Fire Safety Training System.
// This folder must stay free of UnityEngine references (see the asmdef) and
// must compile as C# 5 so it can be checked outside Unity (Tools/CoreTestRunner).
namespace VRFireSafety.Core
{
    /// <summary>Fire classes studied in the project (section 3.6 (1)). Class D is out of scope (4.4).</summary>
    public enum FireClass { A, B, C, K }

    /// <summary>The six extinguisher types explained in lesson L0.</summary>
    public enum ExtinguisherType { Water, Foam, DryChemicalABC, CO2, CleanAgent, WetChemical }

    /// <summary>What spraying a given extinguisher does to a given fire (section 3.6 (2)).</summary>
    public enum SprayEffect { Effective, Ineffective, Reignite, Spread, Critical }

    /// <summary>Why the system tells the trainee to evacuate (section 3.6 (6)).</summary>
    public enum EvacuationReason { None, FireTooLarge, AgentEmpty, CriticalError, TimeLimit }

    public enum ItemResult { Pending, Passed, Failed, NotApplicable }

    /// <summary>Session status shown after a stage (section 3.7).</summary>
    public enum SessionOutcome { Pass, NeedsPractice, SafetyTermination, Aborted, Incomplete }

    /// <summary>PASS: Pull the pin, Aim at the base, Squeeze the lever, Sweep side to side (RULE-04).</summary>
    public enum PassStep { Pull = 0, Aim = 1, Squeeze = 2, Sweep = 3 }
}
