using UnityEngine;

namespace FireSafetyTraining
{
    [CreateAssetMenu(fileName = "ScoreSettings", menuName = "Fire Safety Training/Score Settings")]
    public sealed class ScoreSettings : ScriptableObject
    {
        [Header("Maximum points by criterion")]
        [Min(0)] public int extinguisherChoice = 25;
        [Min(0)] public int passProcedure = 25;
        [Min(0)] public int safeDistance = 10;
        [Min(0)] public int aimAccuracy = 20;
        [Min(0)] public int completionTime = 20;

        [Header("Penalties")]
        [Min(0)] public int ineffectivePenalty = 10;
        [Min(0)] public int dangerousPenalty = 35;
        [Min(0)] public int mistakePenalty = 3;
    }
}
