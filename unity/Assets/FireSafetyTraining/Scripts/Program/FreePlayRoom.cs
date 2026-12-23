using UnityEngine;
using UnityEngine.SceneManagement;

namespace FireSafetyTraining
{
    public struct FreePlayPlace
    {
        public string Scene;
        public string Title;
        public FreePlayPlace(string scene, string title) { Scene = scene; Title = title; }
    }

    /// <summary>
    /// Furnishes the free-practice scenes. The scenes themselves hold the floor, the back wall, the fire at (0, 0, 4)
    /// and the row of extinguishers at z = -1; everything here stands around them and leaves that lane free.
    /// </summary>
    public static class FreePlayRoom
    {
        public static readonly FreePlayPlace[] Places =
        {
            new FreePlayPlace("Garage", "โรงรถ: ไฟประเภท B"),
            new FreePlayPlace("Lab", "ห้องแล็บ: ไฟประเภท C"),
            new FreePlayPlace("Farm", "ฟาร์ม: ไฟประเภท A"),
            new FreePlayPlace("House", "บ้าน: ไฟประเภท B")
        };

        private static Transform root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || !scene.path.Contains("TrainingLevels")) return;
            GameObject floor = GameObject.Find(scene.name + "_TrainingFloor");
            if (floor == null) return;
            if (WorldKit.BaseMaterial == null) WorldKit.BaseMaterial = floor.GetComponent<Renderer>().sharedMaterial;
            root = new GameObject("FreePlayRoom").transform;
            Decor.DayLight();
            switch (scene.name)
            {
                case "Garage": Garage(); break;
                case "Lab": Lab(); break;
                case "Farm": Farm(); break;
                case "House": House(); break;
            }
        }

        private static void Put(string model, float x, float y, float z, float yaw = 0f, float width = 0f, bool solid = true)
        {
            TrainingModels.Place(model, root, new Vector3(x, y, z), yaw, new Vector3(width, 0f, 0f), solid);
        }

        /// <summary>Side walls, the wall behind the trainee and a ceiling with lamps.</summary>
        private static void Walls(Color wall, Color ceiling, Color paint, Decor.Pattern floor, Color floorColor)
        {
            Decor.Room(root, 0f, -5.8f, 5.8f, -3.8f, 7.7f, 0f, 0f, paint);
            Decor.Floor(root, new Vector3(0f, 0.004f, 1.95f), 11.6f, 11.5f, floor, floorColor);
            WorldKit.PointLight(root, new Vector3(0f, 2.3f, 3.5f), new Color(1f, 0.93f, 0.82f), 10f, 1.3f);
            WorldKit.Box("WallWest", root, new Vector3(-5.9f, 2f, 2f), new Vector3(0.2f, 4f, 12f), wall);
            WorldKit.Box("WallEast", root, new Vector3(5.9f, 2f, 2f), new Vector3(0.2f, 4f, 12f), wall);
            WorldKit.Box("WallNorth", root, new Vector3(0f, 2f, 7.8f), new Vector3(12f, 4f, 0.2f), wall);
            WorldKit.Box("WallSouth", root, new Vector3(0f, 2f, -3.9f), new Vector3(12f, 4f, 0.2f), wall);
            WorldKit.Box("Ceiling", root, new Vector3(0f, 4.05f, 2f), new Vector3(12f, 0.1f, 12f), ceiling);
            foreach (float x in new[] { -2.5f, 2.5f })
                foreach (float z in new[] { 0f, 5f })
                    Put("office:ceiling_lamp_1", x, 3.88f, z, 0f, 1.4f, false);
        }

        private static void Garage()
        {
            Walls(new Color(0.78f, 0.76f, 0.71f), new Color(0.6f, 0.6f, 0.6f), new Color(0.32f, 0.42f, 0.52f), Decor.Pattern.Concrete, new Color(0.64f, 0.65f, 0.66f));
            foreach (float x in new[] { -2.6f, 2.6f })
                WorldKit.Box("ParkingLine", root, new Vector3(x, 0.008f, 4.2f), new Vector3(0.1f, 0.008f, 6f), new Color(0.95f, 0.78f, 0.15f), false);
            Decor.Tyres(root, new Vector3(-3.6f, 0f, 7f), 4);
            Decor.Tyres(root, new Vector3(-2.9f, 0f, 7.15f), 2);
            Decor.Window(root, new Vector3(5.8f, 2.2f, 2.4f), Vector3.left, 1.5f, 1f, Color.white, false);
            Decor.Poster(root, new Vector3(-5.8f, 2.3f, -1.4f), Vector3.right, "โรงรถปลอดภัย", "• เช็ดน้ำมันที่หกทันที\n• ปิดฝาถังเชื้อเพลิง\n• ห้ามจุดไฟ", new Color(0.85f, 0.5f, 0.1f));
            Decor.Clock(root, new Vector3(0f, 3.35f, 7.7f), Vector3.back);
            Put("garage:Hose", 5.68f, 1.3f, 0.2f, 180f, 0f, false);
            Put("farm:Shovel", -5.6f, 0f, 1.1f, 90f, 0f, false);
            Put("work:mesh_cleaning_cart", 4.9f, 0f, -1f, 90f);
            WorldKit.Box("OilSpill", root, new Vector3(0f, 0.005f, 4f), new Vector3(1.8f, 0.01f, 1.3f), new Color(0.12f, 0.12f, 0.1f), false);
            GameObject can = WorldKit.Cylinder("OilCan", root, new Vector3(1.1f, 0.15f, 4.4f), 0.28f, 0.45f, new Color(0.7f, 0.15f, 0.1f));
            can.transform.localRotation = Quaternion.Euler(90f, 40f, 0f);
            Put("garage:Garage door", 0f, 0f, 7.66f, 90f, 0f, false);
            Put("garage:Table", -4.7f, 0f, 3f, 90f);
            Put("garage:Bench Grinder", -4.7f, 0.79f, 2.5f, 90f, 0f, false);
            Put("garage:Saw", -4.7f, 0.79f, 3.4f, 90f, 0f, false);
            Put("garage:Drilling machine", -5f, 0f, 5.2f, 90f);
            Put("garage:3 shelves", -5.55f, 1.4f, 0.5f, 180f, 0f, false);
            Put("garage:Red suitcase", 5.2f, 0f, 0.8f, 15f);
            Put("garage:White suitcase", 5.2f, 0.1f, 0.8f, -5f);
            Put("work:mesh_toolbox", 4.9f, 0f, 2f, -70f);
            Put("garage:Small stool", -3.4f, 0f, 2.6f);
            Put("garage:Longboard", 5.6f, 0f, 4.2f);
            Put("office:shelves", 5.6f, 0f, 5.8f, 90f, 1.3f);
            Put("farm:Barell", 4.9f, 0f, 7f, 0f, 0.65f);
            Put("farm:Barell", 4.1f, 0f, 7.1f, 80f, 0.65f);
            Put("home:box", -5.2f, 0f, 6.8f, 20f, 0.5f);
        }

        private static void Lab()
        {
            Walls(new Color(0.8f, 0.84f, 0.87f), new Color(0.9f, 0.9f, 0.9f), new Color(0.38f, 0.62f, 0.72f), Decor.Pattern.Tile, new Color(0.7f, 0.75f, 0.78f));
            Decor.Window(root, new Vector3(-5.8f, 2.25f, 2.8f), Vector3.right, 2.2f, 1.2f, Color.white, false);
            Decor.Window(root, new Vector3(5.8f, 2.25f, 2.8f), Vector3.left, 2.2f, 1.2f, Color.white, false);
            Decor.Clock(root, new Vector3(0f, 3.1f, 7.7f), Vector3.back);
            Decor.AirConditioner(root, new Vector3(-3.3f, 3.2f, 7.7f), Vector3.back);
            Decor.Poster(root, new Vector3(-1.5f, 2.2f, 7.7f), Vector3.back, "กฎห้องแล็บ", "• สวมแว่นและเสื้อคลุม\n• ห้ามกินอาหาร\n• ถอดปลั๊กหลังใช้", new Color(0.16f, 0.42f, 0.7f));
            Put("scifi:Server Rack", 5.3f, 0f, 7.2f, 180f);
            Put("work:mesh_plant_b_01", 1.4f, 0f, 7.3f, 0f, 0.6f);
            Put("work:mesh_aidKit", -5.1f, 0.94f, 5f, 90f, 0f, false);
            // The fire is an electrical one: computers on a bench.
            Put("office:full_desk_1", -0.75f, 0f, 5.2f);
            Put("office:full_desk_2", 0.85f, 0f, 5.2f);
            WorldKit.Box("PowerStrip", root, new Vector3(0f, 0.04f, 4f), new Vector3(0.6f, 0.08f, 0.12f), Color.white, false);
            foreach (float x in new[] { -5.2f, 5.2f })
                foreach (float z in new[] { 1.6f, 4f })
                {
                    WorldKit.Box("Bench", root, new Vector3(x, 0.45f, z), new Vector3(0.9f, 0.9f, 2.2f), new Color(0.93f, 0.95f, 0.96f));
                    WorldKit.Box("BenchTop", root, new Vector3(x, 0.92f, z), new Vector3(1f, 0.04f, 2.3f), new Color(0.2f, 0.23f, 0.27f));
                    Put("lab:Flask_04", x, 0.94f, z - 0.7f, 0f, 0f, false);
                    Put("lab:Flask_05", x + 0.1f, 0.94f, z - 0.2f, 0f, 0f, false);
                    Put("lab:Flask_06", x - 0.1f, 0.94f, z + 0.3f, 0f, 0f, false);
                    Put("lab:Flask_03", x, 0.94f, z + 0.8f, 0f, 0f, false);
                }
            Put("garage:Small stool", -4.2f, 0f, 1.6f);
            Put("garage:Small stool", 4.2f, 0f, 4f);
            Put("work:mesh_whiteBoard", 3.4f, 0f, 7.2f);
            Put("work:mesh_cabinets", -3f, 0f, 7.35f);
            Put("work:mesh_cabinets", -3.6f, 0f, 7.35f);
            Put("work:mesh_printer_01", -5f, 0f, 6.8f, 60f);
            Put("work:mesh_bin_01", 5.2f, 0f, 6f);
        }

        private static void Farm()
        {
            GameObject backdrop = GameObject.Find("Farm_Backdrop");
            if (backdrop != null) backdrop.GetComponent<Renderer>().enabled = false; // open air; it still stops the trainee
            WorldKit.Box("Field", root, new Vector3(0f, -0.2f, 10f), new Vector3(90f, 0.3f, 90f), new Color(0.38f, 0.5f, 0.24f));
            WorldKit.Box("Yard", root, new Vector3(0f, 0.005f, 2f), new Vector3(11.8f, 0.01f, 11.8f), new Color(0.5f, 0.42f, 0.3f), false);
            for (int i = 0; i < 6; i++)
            {
                float along = -5.2f + i * 2.08f;
                Put("farm:Fence", along, 0f, 7.8f);
                Put("farm:Fence", -5.9f, 0f, along + 2f, 90f);
                Put("farm:Fence", 5.9f, 0f, along + 2f, 90f);
                Put("farm:Fence", along, 0f, -3.9f);
            }
            // The rails alone could be stepped through.
            foreach (float x in new[] { -5.95f, 5.95f }) Blocker(new Vector3(x, 1.5f, 2f), new Vector3(0.1f, 3f, 12f));
            foreach (float z in new[] { -3.95f, 7.85f }) Blocker(new Vector3(0f, 1.5f, z), new Vector3(12f, 3f, 0.1f));
            if (TrainingModels.Find("farm:HaiSquare") == null)
                WorldKit.Box("Hay", root, new Vector3(0f, 0.25f, 4.6f), new Vector3(2.2f, 0.5f, 0.6f), new Color(0.8f, 0.66f, 0.36f));
            Put("farm:HaiSquare", -0.5f, 0f, 4.5f, 8f);
            Put("farm:HaiSquare", 0.6f, 0f, 4.7f, -12f);
            Put("farm:HaiCylinder", -4.6f, 0f, 6.4f);
            Put("farm:HaiCylinder", -4.4f, 0f, 4.6f, 40f);
            Put("farm:HaiSquare", 4.6f, 0f, 6.8f);
            Put("farm:HaiSquare", 4.6f, 0.5f, 6.8f, 6f);
            Put("farm:Barell", 5.1f, 0f, 2.6f);
            Put("farm:Bucket", 4.4f, 0f, 2.3f);
            Put("farm:Box", -5.1f, 0f, 1.6f, 15f);
            Put("farm:WheelCart", 4.6f, 0f, 4.6f, 20f);
            Put("farm:House", -13f, 0f, 24f, 150f);
            Put("farm:BarnBase", 22f, 0f, 34f, 200f);
            Put("farm:ChickenHouse", 8.4f, 0f, 9.5f, 200f);
            Put("farm:FoodTrough", 8.6f, 0f, 5f, 90f, 2.4f);
            Put("farm:Shovel", 5.3f, 0f, 1.6f, 0f, 0f, false);
            Put("farm:Stool", -4.5f, 0f, 2.6f, 0f, 0.5f);
            Put("farm:Gate", 0f, 0f, -3.8f, 0f, 1.9f, false);
            for (int i = 0; i < 5; i++) Put("farm:Log", -8.2f + (i % 3) * 0.24f, 0f, 8.5f + i * 0.13f, i * 40f);
            foreach (float x in new[] { -7.5f, -3f, 1.5f, 7f }) Put("city:Natures_Bush_02", x, 0f, 11f + Mathf.Abs(x) * 0.3f, x * 30f, 1.7f);
            foreach (float x in new[] { -24f, -5f, 7f, 27f, 34f }) Put(x > 6f && x < 8f ? "city:Natures_Fir Tree" : "city:Natures_Big Tree", x, 0f, 38f - Mathf.Abs(x) * 0.2f, x * 20f);
            Put("farm:Well", -13f, 0f, 14f);
            Put("farm:Silo", 13f, 0f, 24f);
            Put("farm:WindMill", -16f, 0f, 28f);
            Put("farm:OldShed", 3f, 0f, 20f, 180f, 6f);
            Put("city:Natures_Big Tree", -9f, 0f, 20f);
            Put("city:Natures_Big Tree", 12f, 0f, 10f, 100f);
            Put("city:Natures_Fir Tree", -14f, 0f, 4f);
            Put("city:Natures_Fir Tree", 20f, 0f, 16f);
        }

        private static void House()
        {
            Walls(new Color(0.95f, 0.9f, 0.8f), new Color(0.97f, 0.96f, 0.94f), new Color(0.6f, 0.72f, 0.66f), Decor.Pattern.Wood, new Color(0.8f, 0.6f, 0.4f));
            var curtain = new Color(0.93f, 0.62f, 0.5f);
            Decor.Window(root, new Vector3(-5.8f, 2.15f, 2.4f), Vector3.right, 1.8f, 1.25f, curtain);
            Decor.Window(root, new Vector3(5.8f, 2.15f, 3f), Vector3.left, 1.8f, 1.25f, curtain);
            Decor.Clock(root, new Vector3(1.7f, 2.7f, 7.7f), Vector3.back);
            Put("home:carpet_square", -3.6f, 0.008f, 2.4f, 0f, 1.4f, false);
            Put("home:cup", -3.6f, 0.4f, 2.2f, 30f, 0f, false);
            Put("home:plant_small", -3.6f, 0.4f, 2.7f, 0f, 0f, false);
            Put("home:painting_frame_big_horizontal", -4.4f, 1.9f, 7.67f, -90f, 0f, false);
            Put("home:painting_frame_small", 3f, 1.9f, 7.67f, -90f, 0f, false);
            Put("home:painting_frame_small", 3.8f, 1.9f, 7.67f, -90f, 0f, false);
            Put("home:plate", 4.6f, 0.76f, 2.6f, 0f, 0f, false);
            Put("home:plate", 4.6f, 0.76f, 3.4f, 0f, 0f, false);
            Put("home:bottle", 4.75f, 0.76f, 3f, 0f, 0f, false);
            Put("home:base_oven", 5.4f, 0f, 5.66f);
            Put("home:kitchen_sink", 5.4f, 0f, 5.02f);
            Put("home:plant_big", -5.3f, 0f, 0.4f);
            WorldKit.Box("Spill", root, new Vector3(0f, 0.005f, 4f), new Vector3(1.5f, 0.01f, 1f), new Color(0.3f, 0.32f, 0.25f), false);
            WorldKit.Cylinder("ThinnerCan", root, new Vector3(1f, 0.2f, 4.5f), 0.24f, 0.4f, new Color(0.2f, 0.4f, 0.7f));
            Put("home:couch", -5f, 0f, 2.4f, 180f);
            Put("home:coffeetable", -3.6f, 0f, 2.4f);
            Put("home:armchair", -4.6f, 0f, 5f, 150f);
            Put("home:floorlamp", -5.4f, 0f, 6.8f, 0f, 0f, false);
            Put("home:bookshelf", -2.6f, 0f, 7.5f, -90f);
            Put("home:cabinet", 0f, 0f, 7.4f, -90f);
            Put("home:television", 0f, 0.82f, 7.4f, -90f, 0f, false);
            Put("home:plant_big", 1.6f, 0f, 7.3f);
            Put("home:table", 4.6f, 0f, 3f);
            Put("home:chair", 3.8f, 0f, 2.5f, 180f);
            Put("home:chair", 3.8f, 0f, 3.5f, 180f);
            Put("home:fridge_base_door_r", 5.4f, 0f, 7f);
            Put("home:base_drawers", 5.4f, 0f, 6.3f);
            Put("home:kettle", 5.4f, 0.9f, 6.3f, 0f, 0f, false);
            Put("home:trashcan", 5.4f, 0f, 0.6f);
        }

        private static void Blocker(Vector3 center, Vector3 size)
        {
            GameObject wall = WorldKit.Box("Blocker", root, center, size, Color.gray);
            wall.GetComponent<Renderer>().enabled = false;
        }
    }
}
