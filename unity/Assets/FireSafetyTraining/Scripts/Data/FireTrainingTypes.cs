namespace FireSafetyTraining
{
    /// <summary>Training fire classes used by this simulator.</summary>
    public enum FireType
    {
        ClassA,
        ClassB,
        ClassC,
        ClassF
    }

    public enum ExtinguisherType
    {
        Water,
        Foam,
        CarbonDioxide,
        DryChemicalABC,
        WetChemical,
        CleanAgent
    }

    public enum CompatibilityResult
    {
        Extinguish,
        Partial,
        Ineffective,
        Dangerous
    }

    [System.Serializable]
    public sealed class CompatibilityEntry
    {
        public ExtinguisherType extinguisherType;
        public FireType fireType;
        public CompatibilityResult result;
        [UnityEngine.TextArea] public string explanation;
    }
}
