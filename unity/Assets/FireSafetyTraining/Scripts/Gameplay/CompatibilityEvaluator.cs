namespace FireSafetyTraining
{
    public static class CompatibilityEvaluator
    {
        /// <summary>
        /// Uses the proposal's table (section 3.6 (1)-(2), Scripts/Core/ExtinguisherRules.cs) for every
        /// scene, so the old CompatibilityDatabase asset can no longer disagree with the rules.
        /// The database argument is kept only so existing callers still compile.
        /// Returns false for an unknown (badly serialized) fire or extinguisher value; callers treat
        /// that as a configuration error, as before.
        /// </summary>
        public static bool TryEvaluate(
            CompatibilityDatabase database,
            FireType fireType,
            ExtinguisherType extinguisherType,
            out CompatibilityResult result)
        {
            if (!ProposalRules.IsKnown(fireType) || !ProposalRules.IsKnown(extinguisherType))
            {
                result = CompatibilityResult.Ineffective;
                return false;
            }
            result = ProposalRules.ToCompatibility(ProposalRules.Effect(fireType, extinguisherType));
            return true;
        }
    }
}
