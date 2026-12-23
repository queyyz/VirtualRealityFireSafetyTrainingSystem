using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FireSafetyTraining.Editor
{
    /// <summary>Builds the APK for Meta Quest: Builds/Quest/DisasterSimulater.apk.</summary>
    public static class QuestBuild
    {
        private const string Levels = "Assets/FireSafetyTraining/Scenes/TrainingLevels/";

        /// <summary>Only the scenes the menu can open; the big sandbox scene would just make the app larger.</summary>
        private static readonly string[] Scenes =
        {
            "Assets/FireSafetyTraining/Scenes/TrainingProgram.unity",
            Levels + "Garage.unity", Levels + "Lab.unity", Levels + "Farm.unity", Levels + "House.unity"
        };

        [MenuItem("Tools/Fire Safety Training/Build Quest APK")]
        public static void Build()
        {
            const string output = "Builds/Quest/DisasterSimulater.apk";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            CollectTrainingModels.Collect();
            EditorUserBuildSettings.buildAppBundle = false;
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            });
            BuildSummary summary = report.summary;
            Debug.Log("Quest build: " + summary.result + ", " + summary.totalErrors + " errors, " + summary.totalSize / 1048576 + " MB, " + summary.totalTime);
            if (Application.isBatchMode) EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
            else if (summary.result != BuildResult.Succeeded) throw new BuildFailedException("Quest build failed; see the Console.");
        }
    }
}
