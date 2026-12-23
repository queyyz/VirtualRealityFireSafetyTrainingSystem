#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FireSafetyTraining.Editor
{
    public static class CreateDefaultTrainingData
    {
        [MenuItem("Tools/Fire Safety Training/Create Default Data Assets")]
        public static void CreateAssets()
        {
            const string folder = "Assets/FireSafetyTraining/Data";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/FireSafetyTraining", "Data");

            CreateCompatibility(folder + "/CompatibilityDatabase.asset");
            CreateScore(folder + "/ScoreSettings.asset");
            CreateScenario(folder + "/Scenario_ClassA.asset", "room-a", "General room", FireType.ClassA);
            CreateScenario(folder + "/Scenario_ClassB.asset", "garage-b", "Garage", FireType.ClassB);
            CreateScenario(folder + "/Scenario_ClassC.asset", "electrical-c", "Electrical room", FireType.ClassC);
            CreateScenario(folder + "/Scenario_ClassF.asset", "kitchen-f", "Kitchen", FireType.ClassF);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Default fire training assets created or already present under Assets/FireSafetyTraining/Data.");
        }

        private static void CreateScenario(string path, string scenarioId, string displayName, FireType fireType)
        {
            if (AssetDatabase.LoadAssetAtPath<FireScenarioData>(path) != null) return;

            var scenario = ScriptableObject.CreateInstance<FireScenarioData>();
            var serialized = new SerializedObject(scenario);
            serialized.FindProperty("scenarioId").stringValue = scenarioId;
            serialized.FindProperty("displayName").stringValue = displayName;
            serialized.FindProperty("fireType").intValue = (int)fireType;
            serialized.FindProperty("startingIntensity").floatValue = 100f;
            serialized.FindProperty("safeDistanceMeters").floatValue = 1.5f;
            serialized.FindProperty("fireBaseLocalPosition").vector3Value = Vector3.zero;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(scenario, path);
        }

        private static void CreateCompatibility(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<CompatibilityDatabase>(path) != null) return;
            var database = ScriptableObject.CreateInstance<CompatibilityDatabase>();
            var entries = new List<CompatibilityEntry>();
            AddRow(entries, ExtinguisherType.Water, CompatibilityResult.Extinguish, CompatibilityResult.Dangerous, CompatibilityResult.Dangerous, CompatibilityResult.Ineffective);
            AddRow(entries, ExtinguisherType.Foam, CompatibilityResult.Extinguish, CompatibilityResult.Extinguish, CompatibilityResult.Dangerous, CompatibilityResult.Ineffective);
            AddRow(entries, ExtinguisherType.CarbonDioxide, CompatibilityResult.Ineffective, CompatibilityResult.Extinguish, CompatibilityResult.Extinguish, CompatibilityResult.Ineffective);
            AddRow(entries, ExtinguisherType.DryChemicalABC, CompatibilityResult.Extinguish, CompatibilityResult.Extinguish, CompatibilityResult.Extinguish, CompatibilityResult.Ineffective);
            AddRow(entries, ExtinguisherType.WetChemical, CompatibilityResult.Ineffective, CompatibilityResult.Ineffective, CompatibilityResult.Ineffective, CompatibilityResult.Extinguish);
            AddRow(entries, ExtinguisherType.CleanAgent, CompatibilityResult.Extinguish, CompatibilityResult.Extinguish, CompatibilityResult.Extinguish, CompatibilityResult.Ineffective);

            var serialized = new SerializedObject(database);
            SerializedProperty list = serialized.FindProperty("entries");
            list.arraySize = entries.Count;
            for (int i = 0; i < entries.Count; i++)
            {
                SerializedProperty item = list.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("extinguisherType").intValue = (int)entries[i].extinguisherType;
                item.FindPropertyRelative("fireType").intValue = (int)entries[i].fireType;
                item.FindPropertyRelative("result").intValue = (int)entries[i].result;
                item.FindPropertyRelative("explanation").stringValue = "Training baseline only. Have a qualified fire-safety professional verify this pairing and explanation against the applicable NFPA edition and local requirements.";
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(database, path);
        }

        private static void AddRow(List<CompatibilityEntry> entries, ExtinguisherType type,
            CompatibilityResult a, CompatibilityResult b, CompatibilityResult c, CompatibilityResult k)
        {
            entries.Add(NewEntry(type, FireType.ClassA, a));
            entries.Add(NewEntry(type, FireType.ClassB, b));
            entries.Add(NewEntry(type, FireType.ClassC, c));
            entries.Add(NewEntry(type, FireType.ClassF, k));
        }

        private static CompatibilityEntry NewEntry(ExtinguisherType type, FireType fire, CompatibilityResult result)
            => new CompatibilityEntry { extinguisherType = type, fireType = fire, result = result };

        private static void CreateScore(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<ScoreSettings>(path) != null) return;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<ScoreSettings>(), path);
        }
    }
}
#endif
