using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FireSafetyTraining.Editor
{
    /// <summary>Lists the models the training places use, so they are in the build and can be placed by name.</summary>
    public static class CollectTrainingModels
    {
        private const string Asset = "Assets/Resources/" + TrainingModels.ResourcePath + ".asset";
        private const string Extinguishers = "Assets/FireSafetyTraining/Prefabs/Extinguishers/";

        private static readonly string[,] Folders =
        {
            { "home", "Assets/ThirdParty/CleanCozyHousePack" },
            { "office", "Assets/ThirdParty/VNB - Office Set 2" },
            { "work", "Assets/ThirdParty/PolygonalMind" },
            { "lab", "Assets/ThirdParty/FreeLabAssets" },
            { "garage", "Assets/ThirdParty/Simple Garage" },
            { "farm", "Assets/ThirdParty/MarpaStudio" },
            { "scifi", "Assets/ThirdParty/ScifiOfficeLite" },
            { "city", "Assets/ThirdParty/SimplePoly City - Low Poly Assets" }
        };

        // name in the game = pack : file
        private static readonly string[] Wanted =
        {
            "home:bed", "home:bedside_table", "home:bedside_lamp", "home:wardrobe", "home:desk", "home:chair", "home:officechair",
            "home:bookshelf", "home:newspapers", "home:box", "home:base_drawers", "home:base_oven", "home:kitchen_sink", "home:cabinet",
            "home:fridge_base_door_r", "home:table", "home:kettle", "home:toaster", "home:laptop", "home:trashcan", "home:plant_big",
            "home:carpet_square", "home:armchair", "home:couch", "home:coffeetable", "home:television", "home:floorlamp",
            "office:desk", "office:full_desk_1", "office:full_desk_2", "office:office_chair", "office:pc_monitor", "office:pc_keyboard",
            "office:modern_shelves", "office:shelves", "office:ladder_small", "office:ceiling_lamp_1", "office:door_2",
            "work:mesh_cabinets", "work:mesh_printer_01", "work:mesh_whiteBoard", "work:mesh_window", "work:mesh_paperbox", "work:mesh_toolbox",
            "work:mesh_fireHose", "work:mesh_cleaning_sprayBottle", "work:mesh_bin_01", "work:mesh_microwave",
            "lab:Flask_03", "lab:Flask_04", "lab:Flask_05", "lab:Flask_06",
            "garage:Table", "garage:Drilling machine", "garage:Bench Grinder", "garage:3 shelves", "garage:Red suitcase", "garage:White suitcase",
            "garage:Small stool", "garage:Longboard", "garage:Garage door", "garage:Saw",
            "farm:Barell", "farm:Box", "farm:Bucket", "farm:Fence", "farm:HaiCylinder", "farm:HaiSquare", "farm:Rake", "farm:Well", "farm:Silo",
            "farm:WindMill", "farm:OldShed", "farm:WheelCart",
            // decoration
            "home:bookpile", "home:bookpile_small", "home:bottle", "home:carpet_round", "home:cup", "home:painting_frame_big_horizontal",
            "home:painting_frame_big_vertical", "home:painting_frame_small", "home:plant_small", "home:plate",
            "office:book_pile_1", "office:book_pile_2", "office:notepad", "office:sofa_1",
            "work:mesh_plant_b_01", "work:mesh_shelf_01", "work:mesh_waterCooler", "work:mesh_coatrack_01", "work:mesh_cleaning_cart",
            "work:mesh_safebox_01", "work:mesh_caution_wetfloor", "work:mesh_aidKit",
            "garage:Hose", "scifi:Server Rack",
            "farm:House", "farm:BarnBase", "farm:ChickenHouse", "farm:FoodTrough", "farm:Shovel", "farm:Stool", "farm:Gate", "farm:Log",
            "city:Natures_Big Tree", "city:Natures_Fir Tree", "city:Natures_Bush_01", "city:Natures_Bush_02", "city:Natures_Grass Fence",
            "city:Natures_Pot Bush_big", "city:Natures_Rock_Big", "city:Props_Bench_2", "city:Props_Dustbin", "city:Props_Hydrant",
            "city:Props_Street Light", "city:Props_Traffic cone", "city:Road Lane_01", "city:Vehicle_Truck_color01", "city:Vehicle_Ambulance",
            "city:Vehicle_Car_color01", "city:Building_House_01_color01", "city:Building_House_03_color02", "city:Building_Coffee Shop",
            "city:Building_Books Shop", "city:Building_Residential_color02", "city:Building Sky_big_color01", "city:Building Sky_small_color02"
        };

        [MenuItem("Tools/Fire Safety Training/Collect Models")]
        public static void Collect()
        {
            var entries = new List<TrainingModels.Entry>
            {
                Extinguisher(ExtinguisherType.Water, "WATER_extinguisher_01 (3)"),
                Extinguisher(ExtinguisherType.Foam, "FOAM_extinguisher_01 (2)"),
                Extinguisher(ExtinguisherType.DryChemicalABC, "Dry_Chemical_extinguisher_01 (1)"),
                Extinguisher(ExtinguisherType.CarbonDioxide, "CO2_extinguisher_01 (1)"),
                Extinguisher(ExtinguisherType.CleanAgent, "Clean_Agent_extinguisher_01"),
                Extinguisher(ExtinguisherType.WetChemical, "Wet Chemical_extinguisher_01 (2)")
            };
            foreach (string wanted in Wanted)
            {
                string[] part = wanted.Split(':');
                GameObject model = Find(part[0], part[1]);
                if (model == null) Debug.LogWarning("Training model not found: " + wanted);
                else entries.Add(new TrainingModels.Entry { name = wanted, model = model });
            }

            var asset = AssetDatabase.LoadAssetAtPath<TrainingModels>(Asset);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<TrainingModels>();
                AssetDatabase.CreateAsset(asset, Asset);
            }
            asset.entries = entries.ToArray();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            Debug.Log("Collected " + entries.Count + " training models.");
        }

        private static TrainingModels.Entry Extinguisher(ExtinguisherType type, string file)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Extinguishers + file + ".prefab");
            if (model == null) Debug.LogWarning("Extinguisher model not found: " + file);
            return new TrainingModels.Entry { name = "extinguisher_" + type, model = model };
        }

        /// <summary>Prefers a prefab over the raw model, and the variant without an outline (one material less to draw).</summary>
        private static GameObject Find(string pack, string file)
        {
            for (int i = 0; i < Folders.GetLength(0); i++)
            {
                if (Folders[i, 0] != pack) continue;
                GameObject best = null;
                int bestRank = int.MaxValue;
                foreach (string guid in AssetDatabase.FindAssets("t:GameObject", new[] { Folders[i, 1] }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (System.IO.Path.GetFileNameWithoutExtension(path) != file) continue;
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    int materials = 0;
                    foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true)) materials += r.sharedMaterials.Length;
                    int rank = (path.EndsWith(".prefab") ? 0 : 1000) + materials;
                    if (rank >= bestRank) continue;
                    bestRank = rank;
                    best = model;
                }
                return best;
            }
            return null;
        }
    }
}
