using UnityEngine;

namespace FireSafetyTraining
{
    internal static class FireTrainingBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureTrainingUi()
        {
            TrainingScoreboard scoreboard = Object.FindObjectOfType<TrainingScoreboard>();
            GameObject manager = scoreboard != null ? scoreboard.gameObject : new GameObject("FireTrainingDashboard");

            if (scoreboard == null)
                manager.AddComponent<TrainingScoreboard>();
            if (manager.GetComponent<TrainingSceneNavigator>() == null)
                manager.AddComponent<TrainingSceneNavigator>();
            if (manager.GetComponent<FireExtinguisherInventory>() == null)
                manager.AddComponent<FireExtinguisherInventory>();
            if (manager.GetComponent<ThirdPersonCameraToggle>() == null)
                manager.AddComponent<ThirdPersonCameraToggle>();
            if (manager.GetComponent<TrainingInstructionSign>() == null)
                manager.AddComponent<TrainingInstructionSign>();
        }
    }
}
