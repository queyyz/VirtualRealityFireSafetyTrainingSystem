using UnityEngine;

namespace FireSafetyTraining
{
    [CreateAssetMenu(fileName = "FireScenario", menuName = "Fire Safety Training/Scenario")]
    public sealed class FireScenarioData : ScriptableObject
    {
        [SerializeField] private string scenarioId = "room-a";
        [SerializeField] private string displayName = "General room";
        [SerializeField] private FireType fireType = FireType.ClassA;
        [SerializeField, Range(0f, 100f)] private float startingIntensity = 100f;
        [SerializeField, Min(0f)] private float safeDistanceMeters = 1.5f;
        [SerializeField] private Vector3 fireBaseLocalPosition;

        public string ScenarioId => scenarioId;
        public string DisplayName => displayName;
        public FireType FireType => fireType;
        public float StartingIntensity => startingIntensity;
        public float SafeDistanceMeters => safeDistanceMeters;
        public Vector3 FireBaseLocalPosition => fireBaseLocalPosition;
    }
}
