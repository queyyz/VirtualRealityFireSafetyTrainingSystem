#if UNITY_EDITOR
using System;
using System.IO;
using FireSafetyTraining.Testing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Unity.XR.CoreUtils;

namespace FireSafetyTraining.Editor
{
    public static class BuildClassAScene
    {
        private const string SourceScenePath = "Assets/FireSafetyTraining/Scenes/Sandbox/SampleScene.unity";
        private const string OutputScenePath = "Assets/FireSafetyTraining/Scenes/SceneA_ClassA.unity";
        private const string FirePrefabPath = "Assets/FireSafetyTraining/Prefabs/Fires/Fire_ClassA.prefab";
        private const string WaterPrefabPath = "Assets/FireSafetyTraining/Prefabs/Extinguishers/Extinguisher_Water.prefab";
        private const string DataFolder = "Assets/FireSafetyTraining/Data";
        private const string MaterialFolder = "Assets/FireSafetyTraining/Materials";
        private const string CreditsPath = "Assets/FireSafetyTraining/Credits/AssetCredits.csv";

        [MenuItem("Tools/Fire Safety Training/Build Scene A - Class A")]
        public static void Build()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != SourceScenePath)
            {
                Debug.LogError("Open Assets/Scenes/SampleScene.unity before building Scene A. No scene was changed.");
                return;
            }

            if (scene.isDirty)
            {
                Debug.LogError("SampleScene has unsaved changes. Save or revert them before building Scene A. No scene was changed.");
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(OutputScenePath) != null)
            {
                Debug.LogError($"{OutputScenePath} already exists. It was not overwritten.");
                return;
            }

            if (FindRoots<XROrigin>(scene) != 1)
            {
                Debug.LogError("SampleScene must contain exactly one existing XR Origin. The builder will not create another one.");
                return;
            }

            if (FindRoots<XRInteractionManager>(scene) != 1)
            {
                Debug.LogError("SampleScene must contain exactly one XR Interaction Manager. The builder will not add another one.");
                return;
            }

            if (FindXrCamera(scene) == null)
            {
                Debug.LogError("The existing XR Origin has no Camera reference. Assign it before building Scene A.");
                return;
            }

            int fireLayer = LayerMask.NameToLayer("Fire");
            int extinguisherLayer = LayerMask.NameToLayer("Extinguisher");
            if (fireLayer < 0 || extinguisherLayer < 0 || LayerMask.NameToLayer("Interactable") < 0)
            {
                Debug.LogError("Required project layers Fire, Extinguisher, and Interactable must exist. No scene was changed.");
                return;
            }

            CompatibilityDatabase database = AssetDatabase.LoadAssetAtPath<CompatibilityDatabase>(DataFolder + "/CompatibilityDatabase.asset");
            ScoreSettings scoreSettings = AssetDatabase.LoadAssetAtPath<ScoreSettings>(DataFolder + "/ScoreSettings.asset");
            FireScenarioData scenario = AssetDatabase.LoadAssetAtPath<FireScenarioData>(DataFolder + "/Scenario_ClassA.asset");
            if (database == null || scoreSettings == null || scenario == null)
            {
                Debug.LogError("CompatibilityDatabase, ScoreSettings, or Scenario_ClassA is missing. No scene was changed.");
                return;
            }

            EnsureFolder(MaterialFolder);
            Material woodMaterial = CreateMaterial("Placeholder_Wood.mat", new Color(0.30f, 0.19f, 0.11f));
            Material fabricMaterial = CreateMaterial("Placeholder_Fabric.mat", new Color(0.20f, 0.29f, 0.35f));
            Material metalMaterial = CreateMaterial("Placeholder_Metal.mat", new Color(0.28f, 0.31f, 0.33f));
            Material extinguisherMaterial = CreateMaterial("Placeholder_ExtinguisherRed.mat", new Color(0.72f, 0.035f, 0.025f));
            Material flameMaterial = CreateMaterial("Placeholder_Flame.mat", new Color(1f, 0.29f, 0.035f, 0.9f), "Universal Render Pipeline/Particles/Unlit");
            RecordCredit("Placeholder_Wood", "Original color material for primitive placeholders", "No external asset; generated in project");
            RecordCredit("Placeholder_Fabric", "Original color material for primitive placeholders", "No external asset; generated in project");
            RecordCredit("Placeholder_Metal", "Original color material for primitive placeholders", "No external asset; generated in project");
            RecordCredit("Placeholder_ExtinguisherRed", "Original color material for primitive placeholders", "No external asset; generated in project");
            RecordCredit("Placeholder_Flame", "Original particle material for primitive placeholder fire", "No external asset; generated in project");

            GameObject firePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FirePrefabPath);
            if (firePrefab == null)
                firePrefab = CreateFirePrefab(fireLayer, woodMaterial, flameMaterial);

            GameObject waterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WaterPrefabPath);
            if (waterPrefab == null)
                waterPrefab = CreateWaterPrefab(extinguisherLayer, database, scenario, metalMaterial, extinguisherMaterial);

            if (firePrefab == null || waterPrefab == null)
            {
                Debug.LogError("A prefab could not be created. Inspect the Console; the scene was not saved.");
                return;
            }

            GameObject environment = new GameObject("Room_Environment_A");
            GameObject furniture = new GameObject("LivingRoom_Office_Primitives");
            furniture.transform.SetParent(environment.transform, false);

            Transform floor = FindRootByName(scene, "Plane");
            if (floor == null)
            {
                Debug.LogError("SampleScene no longer contains its expected Plane. No scene was saved.");
                UnityEngine.Object.DestroyImmediate(environment);
                UnityEngine.Object.DestroyImmediate(furniture);
                return;
            }

            floor.name = "Room_Floor";
            floor.position = Vector3.zero;
            floor.localScale = new Vector3(0.8f, 1f, 0.8f);
            floor.gameObject.isStatic = true;

            CreateBox("Back_Wall", furniture.transform, new Vector3(0f, 1.45f, 4.15f), new Vector3(8f, 2.9f, 0.16f), fabricMaterial);
            CreateBox("Left_Wall", furniture.transform, new Vector3(-4f, 1.45f, 0.1f), new Vector3(0.16f, 2.9f, 8f), fabricMaterial);
            CreateBox("Right_Wall", furniture.transform, new Vector3(4f, 1.45f, 0.1f), new Vector3(0.16f, 2.9f, 8f), fabricMaterial);

            CreateSofa(furniture.transform, new Vector3(-1.35f, 0f, 2.55f), fabricMaterial, woodMaterial);
            CreateBox("Coffee_Table_Top", furniture.transform, new Vector3(-1.3f, 0.42f, 1.55f), new Vector3(1.15f, 0.09f, 0.68f), woodMaterial);
            CreateBox("Coffee_Table_Leg_FrontLeft", furniture.transform, new Vector3(-1.78f, 0.2f, 1.28f), new Vector3(0.07f, 0.4f, 0.07f), metalMaterial);
            CreateBox("Coffee_Table_Leg_FrontRight", furniture.transform, new Vector3(-0.82f, 0.2f, 1.28f), new Vector3(0.07f, 0.4f, 0.07f), metalMaterial);
            CreateBox("Coffee_Table_Leg_BackLeft", furniture.transform, new Vector3(-1.78f, 0.2f, 1.82f), new Vector3(0.07f, 0.4f, 0.07f), metalMaterial);
            CreateBox("Coffee_Table_Leg_BackRight", furniture.transform, new Vector3(-0.82f, 0.2f, 1.82f), new Vector3(0.07f, 0.4f, 0.07f), metalMaterial);
            CreateBox("Office_Desk_Top", furniture.transform, new Vector3(2.35f, 0.78f, 2.1f), new Vector3(1.35f, 0.12f, 0.72f), woodMaterial);
            CreateBox("Office_Desk_Pedestal_Left", furniture.transform, new Vector3(1.85f, 0.37f, 2.1f), new Vector3(0.34f, 0.7f, 0.62f), metalMaterial);
            CreateBox("Office_Desk_Pedestal_Right", furniture.transform, new Vector3(2.85f, 0.37f, 2.1f), new Vector3(0.34f, 0.7f, 0.62f), metalMaterial);
            CreateBox("Bookcase_Frame", furniture.transform, new Vector3(3.35f, 1.05f, 3.25f), new Vector3(0.9f, 2.1f, 0.35f), woodMaterial);
            CreateBox("Bookcase_Shelf_1", furniture.transform, new Vector3(3.35f, 0.6f, 3.05f), new Vector3(0.94f, 0.06f, 0.42f), metalMaterial);
            CreateBox("Bookcase_Shelf_2", furniture.transform, new Vector3(3.35f, 1.15f, 3.05f), new Vector3(0.94f, 0.06f, 0.42f), metalMaterial);
            CreateBox("Bookcase_Shelf_3", furniture.transform, new Vector3(3.35f, 1.7f, 3.05f), new Vector3(0.94f, 0.06f, 0.42f), metalMaterial);

            GameObject fire = PrefabUtility.InstantiatePrefab(firePrefab, scene) as GameObject;
            GameObject extinguisher = PrefabUtility.InstantiatePrefab(waterPrefab, scene) as GameObject;
            if (fire == null || extinguisher == null)
            {
                Debug.LogError("A prefab instance could not be created. The scene was not saved.");
                if (fire != null) UnityEngine.Object.DestroyImmediate(fire);
                if (extinguisher != null) UnityEngine.Object.DestroyImmediate(extinguisher);
                UnityEngine.Object.DestroyImmediate(environment);
                return;
            }

            fire.name = "Fire_ClassA_LivingRoom";
            fire.transform.SetParent(environment.transform, false);
            fire.transform.position = new Vector3(0.65f, 0f, 2.8f);
            extinguisher.name = "Extinguisher_Water";
            extinguisher.transform.position = new Vector3(0.65f, 0.38f, 0.9f);

            GameObject manager = new GameObject("TrainingManager");
            ScoreEvaluator evaluator = manager.AddComponent<ScoreEvaluator>();
            SetReference(evaluator, "scoreSettings", scoreSettings);
            SetReference(evaluator, "scenario", scenario);
            SetReference(evaluator, "compatibilityDatabase", database);
            SetArrayReference(evaluator, "sprayControllers", new UnityEngine.Object[] { extinguisher.GetComponent<SprayController>() });

            SprayController sprayController = extinguisher.GetComponent<SprayController>();
            Transform nozzle = extinguisher.transform.Find("Nozzle");
            XRGrabInteractable grabInteractable = extinguisher.GetComponent<XRGrabInteractable>();

            FireHazardEffect hazard = fire.GetComponent<FireHazardEffect>();
            SetReference(hazard, "sprayController", sprayController);
            SetReference(hazard, "extinguisherInteractable", grabInteractable);

            PASSProcedureTracker passTracker = extinguisher.GetComponent<PASSProcedureTracker>();
            SetReference(passTracker, "scoreEvaluator", evaluator);
            SetReference(passTracker, "scenarioData", scenario);
            SetArrayReference(passTracker, "fireTargets", new UnityEngine.Object[] { fire.GetComponent<FireSimulation>() });

            SafetyDistanceChecker distanceChecker = manager.AddComponent<SafetyDistanceChecker>();
            SetReference(distanceChecker, "sprayController", sprayController);
            SetReference(distanceChecker, "scoreEvaluator", evaluator);
            SetReference(distanceChecker, "xrCamera", FindXrCamera(scene));
            SetReference(distanceChecker, "scenarioData", scenario);

            SessionResultsWorldSpaceUI resultsUI = manager.AddComponent<SessionResultsWorldSpaceUI>();
            SetReference(resultsUI, "xrCamera", FindXrCamera(scene));
            SetReference(resultsUI, "scoreSettings", scoreSettings);

            FireSprayKeyboardTest keyboardTest = manager.AddComponent<FireSprayKeyboardTest>();
            SetReference(keyboardTest, "sprayController", sprayController);
            SetReference(keyboardTest, "fireSimulation", fire.GetComponent<FireSimulation>());
            SetReference(keyboardTest, "scoreEvaluator", evaluator);
            SetReference(keyboardTest, "resultsUI", resultsUI);
            SetReference(keyboardTest, "xrCamera", FindXrCamera(scene));
            SetReference(keyboardTest, "xrOriginForKeyboardMovement", FindXrOrigin(scene).transform);
            SetReference(keyboardTest, "scenarioData", scenario);
            SetFloat(keyboardTest, "keyboardMoveSpeedMetersPerSecond", 0.75f);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, OutputScenePath);
            if (!saved)
            {
                Debug.LogError("Scene A could not be saved. Check the Console and Project window.");
                return;
            }

            RecordCredit("Fire_ClassA", "Original procedural prefab made from Unity primitive geometry", "No external asset; generated in project");
            RecordCredit("Extinguisher_Water", "Original procedural training placeholder made from Unity primitive geometry", "No external asset; generated in project");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeGameObject = manager;
            Debug.Log($"Scene A created at {OutputScenePath}. Existing XR Origin was reused; no external assets were imported.");
        }

        private static int FindRoots<T>(Scene scene) where T : Component
        {
            int count = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
                count += root.GetComponentsInChildren<T>(true).Length;
            return count;
        }

        private static XROrigin FindXrOrigin(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                XROrigin origin = root.GetComponentInChildren<XROrigin>(true);
                if (origin != null)
                    return origin;
            }
            return null;
        }

        private static Transform FindXrCamera(Scene scene)
        {
            XROrigin origin = FindXrOrigin(scene);
            return origin != null && origin.Camera != null ? origin.Camera.transform : null;
        }

        private static Transform FindRootByName(Scene scene, string objectName)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == objectName)
                    return root.transform;
            }
            return null;
        }

        private static GameObject CreateFirePrefab(int fireLayer, Material fuelMaterial, Material flameMaterial)
        {
            GameObject root = new GameObject("Fire_ClassA");
            root.name = "Fire_ClassA";
            root.layer = fireLayer;
            BoxCollider fireCollider = root.AddComponent<BoxCollider>();
            fireCollider.center = new Vector3(0f, 0.3f, 0f);
            fireCollider.size = new Vector3(0.52f, 0.6f, 0.42f);
            fireCollider.isTrigger = false;
            CreateChildPrimitive("Fuel_Block", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.16f, 0f),
                Quaternion.identity, new Vector3(0.52f, 0.32f, 0.42f), fuelMaterial, false);

            FireTypeTag typeTag = root.AddComponent<FireTypeTag>();
            SetEnum(typeTag, "fireType", (int)FireType.ClassA);
            FireSimulation simulation = root.AddComponent<FireSimulation>();
            SetFloat(simulation, "intensity", 100f);

            GameObject particleObject = new GameObject("FlameParticles");
            particleObject.transform.SetParent(root.transform, false);
            particleObject.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            ParticleSystem particles = particleObject.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = particles.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f);
            main.startColor = new Color(1f, 0.31f, 0.035f, 0.92f);
            main.maxParticles = 24;
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(16f);
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.16f;
            ParticleSystemRenderer particleRenderer = particles.GetComponent<ParticleSystemRenderer>();
            particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            particleRenderer.sharedMaterial = flameMaterial;

            FireVisuals visuals = root.AddComponent<FireVisuals>();
            SetReference(visuals, "fireSimulation", simulation);
            SerializedObject visualData = new SerializedObject(visuals);
            SerializedProperty particleList = visualData.FindProperty("particleSystems");
            particleList.arraySize = 1;
            SerializedProperty binding = particleList.GetArrayElementAtIndex(0);
            binding.FindPropertyRelative("particleSystem").objectReferenceValue = particles;
            binding.FindPropertyRelative("intensityToSize").animationCurveValue = AnimationCurve.Linear(0f, 0f, 100f, 1f);
            binding.FindPropertyRelative("intensityToEmissionRate").animationCurveValue = AnimationCurve.Linear(0f, 0f, 100f, 16f);
            binding.FindPropertyRelative("intensityToOpacity").animationCurveValue = AnimationCurve.Linear(0f, 0f, 100f, 1f);
            visualData.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<FireHazardEffect>();

            return SavePrefab(root, FirePrefabPath);
        }

        private static GameObject CreateWaterPrefab(int extinguisherLayer, CompatibilityDatabase database,
            FireScenarioData scenario, Material metalMaterial, Material redMaterial)
        {
            GameObject root = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            root.name = "Extinguisher_Water";
            root.layer = extinguisherLayer;
            root.transform.localScale = new Vector3(0.17f, 0.34f, 0.17f);
            root.GetComponent<Renderer>().sharedMaterial = redMaterial;

            Rigidbody body = root.AddComponent<Rigidbody>();
            body.mass = 3f;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            ExtinguisherTypeTag typeTag = root.AddComponent<ExtinguisherTypeTag>();
            SetEnum(typeTag, "extinguisherType", (int)ExtinguisherType.Water);
            XRGrabInteractable grab = root.AddComponent<XRGrabInteractable>();
            grab.throwOnDetach = true;

            CreateNozzle(root.transform, metalMaterial);
            CreateChildPrimitive("Head", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.34f, 0f),
                Quaternion.identity, new Vector3(0.22f, 0.08f, 0.2f), metalMaterial, false);
            CreateChildPrimitive("Lever", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.43f, 0.02f),
                Quaternion.identity, new Vector3(0.2f, 0.035f, 0.12f), metalMaterial, false);

            SprayController spray = root.AddComponent<SprayController>();
            SetReference(spray, "compatibilityDatabase", database);
            SetReference(spray, "extinguisherTypeTag", typeTag);
            SetInt(spray, "hitLayers", 1 << LayerMask.NameToLayer("Fire"));
            SetFloat(spray, "sprayDistance", 1000f);
            SetFloat(spray, "sprayRadius", 0.35f);
            SetFloat(spray, "suppressantPerSecond", 10f);
            SetFloat(spray, "maxSuppressant", 100f);

            SprayControllerXRIAdapter adapter = root.AddComponent<SprayControllerXRIAdapter>();
            SetReference(adapter, "sprayController", spray);
            PASSProcedureTracker passTracker = root.AddComponent<PASSProcedureTracker>();
            SetReference(passTracker, "sprayController", spray);
            SetReference(spray, "nozzle", root.transform.Find("Nozzle"));
            SetReference(passTracker, "nozzle", root.transform.Find("Nozzle"));
            SetReference(passTracker, "scenarioData", scenario);

            return SavePrefab(root, WaterPrefabPath);
        }

        private static void CreateNozzle(Transform parent, Material material)
        {
            GameObject nozzle = new GameObject("Nozzle");
            nozzle.transform.SetParent(parent, false);
            nozzle.transform.localPosition = new Vector3(0f, 0.85f, 0.5f);
            nozzle.transform.localRotation = Quaternion.identity;

            CreateChildPrimitive("NozzleTube", PrimitiveType.Cylinder, nozzle.transform, Vector3.zero,
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.035f, 0.11f, 0.035f), material, false);
        }

        private static void CreateSofa(Transform parent, Vector3 position, Material fabric, Material wood)
        {
            CreateBox("Sofa_Base", parent, position + new Vector3(0f, 0.28f, 0f), new Vector3(2f, 0.45f, 0.82f), fabric);
            CreateBox("Sofa_Back", parent, position + new Vector3(0f, 0.73f, -0.33f), new Vector3(2f, 0.68f, 0.18f), fabric);
            CreateBox("Sofa_Arm_Left", parent, position + new Vector3(-0.91f, 0.52f, 0.03f), new Vector3(0.18f, 0.42f, 0.78f), fabric);
            CreateBox("Sofa_Arm_Right", parent, position + new Vector3(0.91f, 0.52f, 0.03f), new Vector3(0.18f, 0.42f, 0.78f), fabric);
            CreateBox("Sofa_Front_Base", parent, position + new Vector3(0f, 0.12f, 0.05f), new Vector3(1.85f, 0.18f, 0.74f), wood);
        }

        private static GameObject CreateBox(string objectName, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = objectName;
            box.transform.SetParent(parent, false);
            box.transform.position = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            box.isStatic = true;
            return box;
        }

        private static GameObject CreateChildPrimitive(string objectName, PrimitiveType primitiveType, Transform parent,
            Vector3 localPosition, Quaternion localRotation, Vector3 localScale, Material material, bool keepCollider)
        {
            GameObject child = GameObject.CreatePrimitive(primitiveType);
            child.name = objectName;
            child.transform.SetParent(parent, false);
            child.transform.localPosition = localPosition;
            child.transform.localRotation = localRotation;
            child.transform.localScale = localScale;
            child.GetComponent<Renderer>().sharedMaterial = material;
            if (!keepCollider)
                UnityEngine.Object.DestroyImmediate(child.GetComponent<Collider>());
            return child;
        }

        private static GameObject SavePrefab(GameObject temporaryRoot, string assetPath)
        {
            EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            bool success;
            PrefabUtility.SaveAsPrefabAsset(temporaryRoot, assetPath, out success);
            UnityEngine.Object.DestroyImmediate(temporaryRoot);
            return success ? AssetDatabase.LoadAssetAtPath<GameObject>(assetPath) : null;
        }

        private static Material CreateMaterial(string fileName, Color color, string shaderName = "Universal Render Pipeline/Lit")
        {
            string path = MaterialFolder + "/" + fileName;
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;

            Shader shader = Shader.Find(shaderName);
            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                throw new InvalidOperationException($"Required URP shader was not found: {shaderName}");

            Material material = new Material(shader) { name = Path.GetFileNameWithoutExtension(fileName) };
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            else if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);

            if (shaderName == "Universal Render Pipeline/Particles/Unlit")
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder))
                return;

            string parent = Path.GetDirectoryName(assetFolder).Replace('\\', '/');
            string folderName = Path.GetFileName(assetFolder);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folderName);
        }

        private static void SetReference(Component component, string propertyName, UnityEngine.Object value)
        {
            if (component == null)
                return;
            var serialized = new SerializedObject(component);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError($"Could not find serialized field '{propertyName}' on {component.GetType().Name}.", component);
                return;
            }
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        private static void SetArrayReference(Component component, string propertyName, UnityEngine.Object[] values)
        {
            var serialized = new SerializedObject(component);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError($"Could not find serialized field '{propertyName}' on {component.GetType().Name}.", component);
                return;
            }
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        private static void SetFloat(Component component, string propertyName, float value)
        {
            var serialized = new SerializedObject(component);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null)
            {
                property.floatValue = value;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetInt(Component component, string propertyName, int value)
        {
            var serialized = new SerializedObject(component);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property != null)
            {
                property.intValue = value;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetEnum(Component component, string propertyName, int value)
        {
            SetInt(component, propertyName, value);
        }

        private static void RecordCredit(string assetName, string source, string license)
        {
            if (!File.Exists(CreditsPath))
                return;

            string csv = File.ReadAllText(CreditsPath);
            if (csv.IndexOf(assetName + ",", StringComparison.Ordinal) >= 0)
                return;

            string row = $"{assetName},\"{source}\",Project-generated,,\"{license}\",,No external attribution,Not applicable,Primitive geometry only,,Created in project; no downloaded or imported asset.\n";
            File.AppendAllText(CreditsPath, row);
        }
    }
}
#endif
