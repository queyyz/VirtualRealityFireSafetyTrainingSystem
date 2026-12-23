using System.Collections.Generic;
using UnityEngine;

namespace FireSafetyTraining
{
    [CreateAssetMenu(fileName = "CompatibilityDatabase", menuName = "Fire Safety Training/Compatibility Database")]
    public sealed class CompatibilityDatabase : ScriptableObject
    {
        [SerializeField] private List<CompatibilityEntry> entries = new List<CompatibilityEntry>();

        public IReadOnlyList<CompatibilityEntry> Entries => entries;

        public bool TryGetResult(ExtinguisherType extinguisher, FireType fire, out CompatibilityResult result)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                CompatibilityEntry entry = entries[i];
                if (entry != null && entry.extinguisherType == extinguisher && entry.fireType == fire)
                {
                    result = entry.result;
                    return true;
                }
            }

            result = default;
            return false;
        }

        private void OnValidate()
        {
            var seen = new HashSet<int>();
            foreach (CompatibilityEntry entry in entries)
            {
                if (entry == null) continue;
                int key = ((int)entry.extinguisherType * 100) + (int)entry.fireType;
                if (!seen.Add(key))
                    Debug.LogWarning($"Duplicate compatibility entry: {entry.extinguisherType} / {entry.fireType}", this);
            }
        }
    }
}
