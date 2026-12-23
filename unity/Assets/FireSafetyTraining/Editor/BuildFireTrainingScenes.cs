#if UNITY_EDITOR
using System.IO;
using FireSafetyTraining;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Unity.XR.CoreUtils;

namespace FireSafetyTraining.Editor
{
    public static class BuildFireTrainingScenes
    {
        private const string OutputFolder = "Assets/FireSafetyTraining/Scenes/TrainingLevels";
        private const string FireVfxPath = "Assets/ThirdParty/VFXPACK_FIRE_WALLCOEUR/Prefab/VFX_Fire.prefab";
        private const string XrOriginPath = "Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
        private static readonly (string name, FireType type, ExtinguisherType best)[] Levels =
        {
            ("Garage", FireType.ClassB, ExtinguisherType.Foam),
            ("Lab", FireType.ClassC, ExtinguisherType.CleanAgent),
            ("Farm", FireType.ClassA, ExtinguisherType.Water),
            ("House", FireType.ClassB, ExtinguisherType.Foam)
        };

        [MenuItem("Tools/Fire Safety Training/Build Garage Lab Farm House Scenes")]
        public static void BuildAll()
        {
            GameObject fireVfx = AssetDatabase.LoadAssetAtPath<GameObject>(FireVfxPath);
            GameObject xrPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(XrOriginPath);
            if (fireVfx == null || xrPrefab == null)
            {
                Debug.LogError($"Required asset missing. Fire VFX: {FireVfxPath}; XR Origin: {XrOriginPath}");
                return;
            }

            foreach (var level in Levels)
            {
                string existingPath = $"{OutputFolder}/{level.name}.unity";
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(existingPath) != null &&
                    !EditorUtility.DisplayDialog("Replace training scenes?",
                        $"{existingPath} already exists. Rebuilding replaces this generated scene.", "Replace", "Cancel"))
                    return;
            }

            EnsureFolder("Assets/FireSafetyTraining/Scenes");
            EnsureFolder(OutputFolder);
            var buildScenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var level in Levels)
            {
                string path = $"{OutputFolder}/{level.name}.unity";
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                BuildLevel(scene, level.name, level.type, level.best, fireVfx, xrPrefab);
                EditorSceneManager.SaveScene(scene, path);
                EditorSceneManager.CloseScene(scene, true);
                if (!buildScenes.Exists(item => item.path == path))
                    buildScenes.Add(new EditorBuildSettingsScene(path, true));
            }

            EditorBuildSettings.scenes = buildScenes.ToArray();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Created Garage, Lab, Farm and House fire-training scenes and added them to Build Settings.");
        }

        private static void BuildLevel(Scene scene, string sceneName, FireType fireType,
            ExtinguisherType preferred, GameObject fireVfx, GameObject xrPrefab)
        {
            SceneManager.SetActiveScene(scene);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = sceneName + "_TrainingFloor";
            ground.transform.position = new Vector3(0f, -0.15f, 3f);
            ground.transform.localScale = new Vector3(12f, 0.3f, 14f);
            Color floorColor = sceneName == "Lab" ? new Color(.48f,.52f,.55f) : new Color(.32f,.34f,.3f);
            ground.GetComponent<Renderer>().sharedMaterial = MakeMaterial(sceneName + "_Floor", floorColor);

            var backWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backWall.name = sceneName + "_Backdrop";
            backWall.transform.position = new Vector3(0f, 2f, 8f);
            backWall.transform.localScale = new Vector3(12f, 4f, .25f);
            backWall.GetComponent<Renderer>().sharedMaterial = MakeMaterial(sceneName + "_Wall", new Color(.42f,.43f,.4f));

            var lightObject = new GameObject("TrainingLight");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var manager = new GameObject("XRInteractionManager");
            manager.AddComponent<XRInteractionManager>();
            var xr = PrefabUtility.InstantiatePrefab(xrPrefab, scene) as GameObject;
            xr.name = "XR Origin";
            if (xr.GetComponent<XROrigin>() == null)
                Debug.LogWarning("The Starter Assets XR prefab has no XROrigin component.", xr);
            if (xr.GetComponentInChildren<Camera>() != null)
                xr.transform.position = new Vector3(0f, 0f, -3f);

            var fire = new GameObject("FireTarget_" + fireType);
            fire.transform.position = new Vector3(0f, 0f, 4f);
            var collider = fire.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, .55f, 0f);
            collider.size = new Vector3(1.4f, 1.2f, .9f);
            var tag = fire.AddComponent<FireTypeTag>();
            SetEnum(tag, "fireType", (int)fireType);
            fire.AddComponent<FireSimulation>();
            var target = fire.AddComponent<FireTarget>();
            SetEnum(target, "bestExtinguisher", (int)preferred);
            GameObject visual = PrefabUtility.InstantiatePrefab(fireVfx, scene) as GameObject;
            visual.name = "ImportedFireVFX";
            visual.transform.SetParent(fire.transform, false);
            visual.transform.localPosition = new Vector3(0f, .35f, 0f);
            visual.transform.localScale = Vector3.one * .8f;
            SetReference(target, "fireVisual", visual);
            visual.AddComponent<FireVfxTarget>().Configure(fireType, preferred, fire.transform,
                new Vector3(0f, .55f, 0f), new Vector3(1.4f, 1.2f, .9f));

            var extinguisherTypes = new[]
            {
                ExtinguisherType.DryChemicalABC, ExtinguisherType.CarbonDioxide, ExtinguisherType.Foam,
                ExtinguisherType.CleanAgent, ExtinguisherType.Water, ExtinguisherType.WetChemical
            };
            var colors = new[] { Color.red, Color.green, Color.yellow, Color.white, Color.black, Color.blue };
            for (int i = 0; i < extinguisherTypes.Length; i++)
                CreateExtinguisher(scene, extinguisherTypes[i], colors[i], new Vector3(-2.5f + i, .43f, -1f));
        }

        private static void CreateExtinguisher(Scene scene, ExtinguisherType type, Color color, Vector3 position)
        {
            var tank = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tank.name = "Extinguisher_" + type;
            tank.transform.position = position;
            tank.transform.localScale = new Vector3(.22f, .42f, .22f);
            tank.GetComponent<Renderer>().sharedMaterial = MakeMaterial("Extinguisher_" + type, color);
            tank.AddComponent<Rigidbody>().mass = 2f;
            var tag = tank.AddComponent<ExtinguisherTypeTag>();
            SetEnum(tag, "extinguisherType", (int)type);
            var grab = tank.AddComponent<XRGrabInteractable>();
            // Extinguishers are selected as training equipment, not thrown objects.
            // Do not apply controller release velocity when a select interaction ends.
            grab.throwOnDetach = false;
            var nozzle = new GameObject("Nozzle").transform;
            nozzle.SetParent(tank.transform, false);
            nozzle.localPosition = new Vector3(0f, .85f, .5f);
            nozzle.localRotation = Quaternion.identity;
            var spray = tank.AddComponent<SprayController>();
            SetReference(spray, "nozzle", nozzle);
            SetReference(spray, "extinguisherTypeTag", tag);
            SetFloat(spray, "extinguishRate", 50f);
            SetFloat(spray, "sprayDistance", 1000f);
            var adapter = tank.AddComponent<SprayControllerXRIAdapter>();
            SetReference(adapter, "sprayController", spray);
            SceneManager.MoveGameObjectToScene(tank, scene);
        }

        private static Material MakeMaterial(string name, Color color)
        {
            const string materialFolder = "Assets/FireSafetyTraining/Materials/Generated";
            EnsureFolder("Assets/FireSafetyTraining/Materials");
            EnsureFolder(materialFolder);
            string assetPath = materialFolder + "/" + name.Replace(' ', '_') + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null) return existing;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = name, color = color };
            AssetDatabase.CreateAsset(material, assetPath);
            return material;
        }

        private static void SetEnum(Object component, string property, int value)
        {
            var serialized = new SerializedObject(component);
            serialized.FindProperty(property).intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object component, string property, float value)
        {
            var serialized = new SerializedObject(component);
            serialized.FindProperty(property).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetReference(Object component, string property, Object value)
        {
            var serialized = new SerializedObject(component);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string folder = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder);
        }
    }
}
#endif
