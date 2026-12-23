using System.Collections.Generic;
using UnityEngine;
using RuleCore = VRFireSafety.Core;

namespace FireSafetyTraining
{
    /// <summary>
    /// The three training places (classroom, dormitory, office), built in code. The plans are invented for this
    /// project and need the expert's check (NFR-03). All three share one plan on the upper floor (y = 4):
    ///
    ///   west                                                                        east
    ///   main stairs | side room          | main room        | alcoves        |  fire exit door > fire stairs
    ///   (on fire)   ------------------ corridor (z -3 to 0) ------------------                > assembly point
    ///
    /// Side room: dormitory kitchen (F4) or office store room (F2). Alcoves: restroom (dormitory), lift (office)
    /// and the stairs up (dormitory, office). In the evacuation stages the west end is on fire and full of smoke,
    /// so the way out is east.
    /// </summary>
    public sealed class TrainingVenue
    {
        public const float FloorY = 4f;
        private const float WallHeight = 3f;
        private const float DoorWidth = 1.2f;
        private const float DoorHeight = 2.2f;

        public Transform Root;
        public StageDoor RoomDoor;
        public StageDoor FireExitDoor;
        public StageInteractable AlarmButton;
        public StageInteractable LiftButton;
        public StageInteractable Breaker;
        public AlarmSound Alarm;
        public SceneryFire SpreadFire;
        public Vector3 SpawnPosition;
        public float SpawnYaw;
        public Vector3 FirePosition;
        public readonly List<Vector3> RackSlots = new List<Vector3>();
        public readonly List<ParticleSystem> Smoke = new List<ParticleSystem>();

        /// <summary>The correct way out, used to estimate the reference time.</summary>
        public readonly List<Vector3> Route = new List<Vector3>();

        public StageZone RoomFireWarning, RoomFire, Room, SmokeArea, WarningArea, HazardArea, HazardSideRoom, Lift, Upstairs, Restroom, FireStairs, Assembly;

        private float doorX;

        private static readonly Color Wall = new Color(0.86f, 0.84f, 0.8f);
        private static readonly Color Floor = new Color(0.55f, 0.55f, 0.58f);
        private static readonly Color DoorBrown = new Color(0.55f, 0.38f, 0.22f);
        private static readonly Color SignGreen = new Color(0.05f, 0.5f, 0.2f);
        private static readonly Color Dark = new Color(0.15f, 0.15f, 0.15f);

        private struct Opening
        {
            public float From, To;
            public Opening(float from, float to) { From = from; To = to; }
        }

        public static TrainingVenue Build(RuleCore.ScenarioInfo scenario)
        {
            var v = new TrainingVenue { Root = new GameObject("Venue " + scenario.Id).transform };
            RuleCore.Venue place = scenario.Venue;
            bool evacuation = scenario.IsEvacuation;
            // F2 burns in the office store room and F4 in the dormitory kitchen; the rest start in the main room.
            bool useSideRoom = scenario.Id == "F2" || scenario.Id == "F4";
            bool hasSideRoom = place != RuleCore.Venue.Classroom;

            v.BuildShell(place, hasSideRoom);
            v.BuildFireStairsAndAssembly();
            v.BuildAlcoves(place);

            float x0 = useSideRoom ? -15f : -5f, x1 = useSideRoom ? -7f : 5f, depth = useSideRoom ? 6f : 8f;
            string roomName = place == RuleCore.Venue.Classroom ? "classroom"
                : place == RuleCore.Venue.Dormitory ? (useSideRoom ? "shared_kitchen" : "dorm_room")
                : (useSideRoom ? "store_room" : "office_room");
            v.Room = new StageZone("room", new Vector3(x0, FloorY - 1f, 0f), new Vector3(x1, FloorY + 4f, depth));
            v.BuildRoomEquipment(x0, x1, roomName, !evacuation);
            v.BuildFurniture(scenario, x0, x1, depth);
            v.Decorate(scenario, x0, x1, depth);

            Vector3 corner = new Vector3(x0 + 1.7f, FloorY, depth - 1.5f);
            if (!evacuation)
            {
                v.SpawnPosition = new Vector3(x1 - 2.6f, FloorY + 0.05f, 2.4f);
                v.SpawnYaw = Yaw(v.FirePosition - v.SpawnPosition);
                v.SpreadFire = SceneryFire.Create("SpreadFire", v.Root, new Vector3(x0 + 0.35f, FloorY, depth - 2.6f), new Vector3(0.3f, 0f, 1.4f), 0f);
            }
            else
            {
                v.SpawnPosition = new Vector3(x1 - 3.5f, FloorY + 0.05f, 4f);
                v.SpawnYaw = Yaw(new Vector3(x1 - 2f, FloorY, 0f) - v.SpawnPosition);
                v.BuildEvacuationHazards(place, corner);
            }

            float doorX = x1 - 2f;
            v.doorX = doorX;
            v.Route.Add(v.SpawnPosition);
            v.Route.Add(new Vector3(x1 - 0.8f, FloorY, 1f)); // alarm button beside the door
            v.Route.Add(new Vector3(doorX, FloorY, 0.6f));
            v.Route.Add(new Vector3(doorX, FloorY, -1.5f));
            v.Route.Add(new Vector3(15f, FloorY, -1.5f));
            v.Route.Add(new Vector3(17.5f, FloorY, -1.5f));
            v.Route.Add(new Vector3(26.5f, 0f, -1.5f));
            v.Route.Add(new Vector3(31.5f, 0f, -1.5f));

            v.SmokeArea = new StageZone("smoke_corridor", new Vector3(-20f, FloorY - 1f, -3f), new Vector3(SmokeEnd(place), FloorY + 4f, -0.2f));
            v.WarningArea = new StageZone("warning_main_stairs", new Vector3(-12f, FloorY - 1f, -3f), new Vector3(-7f, FloorY + 4f, 0f));
            v.HazardArea = new StageZone("fire_main_stairs", new Vector3(-20f, FloorY - 1f, -3f), new Vector3(-12f, FloorY + 4f, 0f));
            v.FireStairs = new StageZone("alternate_route", new Vector3(16.2f, -1f, -3.2f), new Vector3(26.5f, 8f, 0.2f));
            v.Assembly = new StageZone("assembly", new Vector3(31f, -1f, -4.5f), new Vector3(37f, 4f, 1.5f));
            return v;
        }

        /// <summary>
        /// Twice the time of the correct route at medium speed plus 2 s for each thing to use (section 3.6 (7)).
        /// Only a starting value: the measured time goes in the rule settings.
        /// </summary>
        public double EstimatedReferenceSeconds()
        {
            float length = 0f;
            for (int i = 1; i < Route.Count; i++) length += Vector3.Distance(Route[i - 1], Route[i]);
            return System.Math.Round(2.0 * (length / TrainingComfort.Speeds[1] + 3 * 2.0));
        }

        /// <summary>
        /// Name of the place for the log, the same in every venue: the first room is "room", names starting with "smoke" or
        /// "fire" are smoke and fire. The warning zone inside the room is not a place of its own.
        /// </summary>
        public string ZoneAt(Vector3 p)
        {
            // The doorway belongs to neither side: the same limits as InFirstRoom and OutsideFirstRoom in EvacuationSession.
            if (p.y > FloorY - 1f && p.z >= -0.5f && p.z <= 0.3f && Mathf.Abs(p.x - doorX) < DoorWidth / 2f + 0.2f) return "door";
            foreach (StageZone z in new[] { Assembly, FireStairs, Lift, Upstairs, Restroom, HazardSideRoom, HazardArea, WarningArea, RoomFire, Room, SmokeArea })
                if (z.Contains(p)) return z.Id;
            if (p.y > FloorY - 1f && p.x < 16.2f && p.z <= 0f) return "corridor";
            return "outside";
        }

        // ---------------------------------------------------------------- building

        private void BuildShell(RuleCore.Venue place, bool hasSideRoom)
        {
            WorldKit.Box("Ground", Root, new Vector3(10f, -0.1f, 0f), new Vector3(140f, 0.2f, 140f), new Color(0.36f, 0.45f, 0.3f));
            WorldKit.Box("GroundFloor", Root, new Vector3(-2f, 1.9f, 2.5f), new Vector3(36f, 3.8f, 11f), new Color(0.75f, 0.72f, 0.68f));
            WorldKit.Box("UpperFloor", Root, new Vector3(-2f, 3.9f, 2.5f), new Vector3(36f, 0.2f, 11f), Floor);
            WorldKit.Box("Ceiling", Root, new Vector3(-2f, 7.1f, 2.5f), new Vector3(36.4f, 0.2f, 11.4f), new Color(0.93f, 0.93f, 0.93f));

            WallAlongX("WallNorth", 8.1f, -20.2f, 16.2f);
            WallAlongX("WallSouth", -3.1f, -20.2f, 16.2f);
            WallAlongZ("WallWest", -20.1f, -3.2f, 8.2f);
            WallAlongZ("WallEast", 16.1f, -3.2f, 8.2f, new Opening(-2.1f, -0.9f));

            // North side of the corridor, with an opening for every room and alcove this place has.
            var openings = new List<Opening>();
            if (hasSideRoom) openings.Add(new Opening(-9.6f, -8.4f));
            openings.Add(new Opening(2.4f, 3.6f));
            if (hasSideRoom)
            {
                openings.Add(new Opening(6.4f, 7.6f));   // restroom or lift
                openings.Add(new Opening(10f, 11.4f));   // stairs up
            }
            WallAlongX("CorridorWall", -0.1f, -20f, 16f, openings.ToArray());
            var teal = new Color(0.36f, 0.56f, 0.6f);
            float from = -20f;
            foreach (Opening o in openings)
            {
                Decor.Panel(Root, new Vector3(from, FloorY, -0.2f), new Vector3(o.From, FloorY, -0.2f), Vector3.back, teal);
                from = o.To;
            }
            Decor.Panel(Root, new Vector3(from, FloorY, -0.2f), new Vector3(16f, FloorY, -0.2f), Vector3.back, teal);
            Decor.Panel(Root, new Vector3(-20f, FloorY, -3f), new Vector3(16f, FloorY, -3f), Vector3.forward, teal);
            Decor.Floor(Root, new Vector3(-2f, FloorY + 0.01f, -1.6f), 36f, 2.8f, Decor.Pattern.Tile, new Color(0.82f, 0.83f, 0.82f));
            WallAlongZ("RoomWallWest", -5.1f, 0f, 8f);
            WallAlongZ("RoomWallEast", 5.1f, 0f, 8f);
            if (hasSideRoom)
            {
                WallAlongZ("SideWallWest", -15.1f, 0f, 6f);
                WallAlongZ("SideWallEast", -6.9f, 0f, 6f);
                WallAlongX("SideWallNorth", 6.1f, -15.2f, -6.8f);
            }

            RoomDoor = StageDoor.Create("room_door", "เปิด/ปิดประตูห้อง", Root, new Vector3(2.4f, FloorY, -0.1f), Vector3.right, DoorWidth, DoorHeight, DoorBrown, "office:door_2");
            FireExitDoor = StageDoor.Create("fire_exit_door", "เปิด/ปิดประตูหนีไฟ", Root, new Vector3(16.1f, FloorY, -2.1f), Vector3.forward, DoorWidth, DoorHeight, new Color(0.7f, 0.1f, 0.08f));

            foreach (float x in new[] { -4f, 13.3f })
            {
                WorldKit.Box("ArrowSignBack", Root, new Vector3(x, 6.55f, -0.22f), new Vector3(1.7f, 0.4f, 0.02f), SignGreen, false);
                WorldKit.Label("ทางหนีไฟ  >", Root, new Vector3(x, 6.55f, -0.25f), Vector3.forward, 0.2f, Color.white);
            }
            WorldKit.Box("ExitSignBack", Root, new Vector3(15.98f, 6.55f, -1.5f), new Vector3(0.02f, 0.45f, 1.7f), SignGreen, false);
            WorldKit.Label("ทางหนีไฟ  FIRE EXIT", Root, new Vector3(15.95f, 6.55f, -1.5f), Vector3.right, 0.18f, Color.white);
            Put("work:mesh_fireHose", new Vector3(-0.5f, 5f, -2.98f + 0.16f), 180f, default, false);
            foreach (float x in new[] { -4f, 13.3f }) Put("home:plant_big", new Vector3(x + 1.6f, FloorY, -2.7f));
            for (float x = -14f; x < 16f; x += 6f) Put("office:ceiling_lamp_1", new Vector3(x, 6.89f, -1.5f), 0f, default, false);
            WorldKit.Label("บันไดหลัก", Root, new Vector3(-19.97f, 6.2f, -1.5f), Vector3.left, 0.25f, Dark);
        }

        private void BuildFireStairsAndAssembly()
        {
            var concrete = new Color(0.6f, 0.6f, 0.62f);
            WorldKit.Box("FireStairLanding", Root, new Vector3(17.05f, 3.9f, -1.5f), new Vector3(2.1f, 0.2f, 3f), concrete);
            GameObject ramp = WorldKit.Box("FireStairs", Root, new Vector3(22f, 1.95f, -1.5f), new Vector3(9.15f, 0.2f, 3f), concrete);
            ramp.transform.localRotation = Quaternion.Euler(0f, 0f, -26.565f);
            WorldKit.Box("FireStairWallSouth", Root, new Vector3(21.1f, 3.5f, -3.3f), new Vector3(9.8f, 7f, 0.2f), Wall);
            WorldKit.Box("FireStairWallNorth", Root, new Vector3(21.1f, 3.5f, 0.3f), new Vector3(9.8f, 7f, 0.2f), Wall);

            WorldKit.Box("AssemblyMarking", Root, new Vector3(34f, 0.01f, -1.5f), new Vector3(6f, 0.02f, 6f), new Color(0.2f, 0.7f, 0.3f), false);
            WorldKit.Cylinder("AssemblyPost", Root, new Vector3(34f, 1.2f, -1.5f), 0.12f, 2.4f, SignGreen);
            WorldKit.Box("AssemblySign", Root, new Vector3(33.9f, 2.6f, -1.5f), new Vector3(0.06f, 0.8f, 2f), SignGreen);
            BuildNeighbourhood();
            Put("city:Natures_Big Tree", new Vector3(41f, 0f, 5f), 40f);
            Put("city:Natures_Big Tree", new Vector3(43f, 0f, -8f), 160f);
            Put("city:Natures_Fir Tree", new Vector3(46f, 0f, -1f));
            Put("city:Natures_Fir Tree", new Vector3(36f, 0f, -14f));
            Put("city:Natures_Big Tree", new Vector3(33f, 0f, 10f), 250f);
            WorldKit.Label("จุดรวมพล", Root, new Vector3(33.85f, 2.6f, -1.5f), Vector3.right, 0.35f, Color.white);
        }

        private void BuildAlcoves(RuleCore.Venue place)
        {
            if (place == RuleCore.Venue.Classroom) return;

            // Restroom (dormitory) or lift (office): a dead end behind an opening.
            WallAlongZ("AlcoveWest", 6.1f, 0f, 2.2f);
            WallAlongZ("AlcoveEast", 7.9f, 0f, 2.2f);
            WallAlongX("AlcoveBack", 2.3f, 6f, 8f);
            var alcoveMin = new Vector3(6.2f, FloorY - 1f, 0.15f);
            var alcoveMax = new Vector3(7.8f, FloorY + 4f, 2.2f);
            if (place == RuleCore.Venue.Dormitory)
            {
                Restroom = new StageZone("restroom", alcoveMin, alcoveMax);
                WorldKit.Label("ห้องน้ำ", Root, new Vector3(7f, 6.45f, -0.23f), Vector3.forward, 0.2f, Dark);
                WorldKit.Box("Basin", Root, new Vector3(7f, 4.8f, 2f), new Vector3(0.6f, 0.2f, 0.4f), Color.white);
            }
            else
            {
                Lift = new StageZone("elevator", alcoveMin, alcoveMax);
                WorldKit.Label("ลิฟต์", Root, new Vector3(7f, 6.45f, -0.23f), Vector3.forward, 0.2f, Dark);
                WorldKit.Box("LiftFloor", Root, new Vector3(7f, 4.01f, 1.1f), new Vector3(1.6f, 0.02f, 2f), new Color(0.35f, 0.36f, 0.4f), false);
                GameObject button = WorldKit.Box("LiftButton", Root, new Vector3(8.2f, 5.2f, -0.23f), new Vector3(0.14f, 0.22f, 0.06f), new Color(0.85f, 0.85f, 0.88f));
                LiftButton = StageInteractable.Add(button, "elevator_button", "กดปุ่มลิฟต์");
            }

            // Stairs up: a ramp that ends at a wall; going up far enough is the mistake.
            WallAlongZ("StairsUpWest", 9.8f, 0f, 2.8f);
            WallAlongZ("StairsUpEast", 11.6f, 0f, 2.8f);
            WallAlongX("StairsUpBack", 2.8f, 9.7f, 11.7f);
            GameObject up = WorldKit.Box("StairsUp", Root, new Vector3(10.7f, 4.56f, 1.45f), new Vector3(1.6f, 0.2f, 3.1f), new Color(0.6f, 0.6f, 0.62f));
            up.transform.localRotation = Quaternion.Euler(-28f, 0f, 0f);
            WorldKit.Label("ขึ้นชั้นบน", Root, new Vector3(10.7f, 6.45f, -0.23f), Vector3.forward, 0.2f, Dark);
            Upstairs = new StageZone("upstairs", new Vector3(9.9f, FloorY + 0.35f, 0.4f), new Vector3(11.5f, FloorY + 4f, 2.8f));
        }

        /// <summary>Alarm button, rack and the way out, always on the door side so the exit is behind the trainee.</summary>
        private void BuildRoomEquipment(float x0, float x1, string roomName, bool withRack)
        {
            var alarmPosition = new Vector3(x1 - 0.04f, 5.3f, 0.9f);
            GameObject alarm = WorldKit.Box("AlarmButton", Root, alarmPosition, new Vector3(0.08f, 0.26f, 0.26f), new Color(0.9f, 0.05f, 0.05f));
            WorldKit.Box("AlarmPlate", Root, alarmPosition + new Vector3(0.03f, 0.1f, 0f), new Vector3(0.012f, 0.62f, 0.42f), Color.white, false);
            WorldKit.Cylinder("AlarmPush", Root, alarmPosition + new Vector3(-0.045f, 0f, 0f), 0.14f, 0.03f, Color.white, false).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            WorldKit.Cylinder("AlarmPush", Root, alarmPosition + new Vector3(-0.055f, 0f, 0f), 0.1f, 0.03f, new Color(0.65f, 0.03f, 0.03f), false).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            WorldKit.Label("แจ้งเหตุเพลิงไหม้", Root, alarmPosition + new Vector3(-0.05f, 0.25f, 0f), Vector3.right, 0.055f, new Color(0.8f, 0.05f, 0.05f));
            AlarmButton = StageInteractable.Add(alarm, "alarm_button", "กดปุ่มแจ้งเหตุเพลิงไหม้");
            Alarm = AlarmSound.Create(Root, new Vector3(x1 - 1f, 6.6f, -1f));

            if (x1 < 0f)
            {
                // The stage happens in the side room: its own door replaces the main room's as the way out.
                RoomDoor.Interactable.ObjectId = "main_room_door";
                RoomDoor = StageDoor.Create("room_door", "เปิด/ปิดประตูห้อง", Root, new Vector3(x1 - 2.6f, FloorY, -0.1f), Vector3.right, DoorWidth, DoorHeight, DoorBrown, "office:door_2");
            }

            if (!withRack) return;
            WorldKit.Box("RackShelf", Root, new Vector3(x1 - 0.3f, 4.2f, 2.95f), new Vector3(0.5f, 0.4f, 2.5f), new Color(0.45f, 0.45f, 0.48f));
            WorldKit.Label("ชั้นวางถังดับเพลิง", Root, new Vector3(x1 - 0.03f, 6f, 2.95f), Vector3.right, 0.16f, Dark);
            for (int i = 0; i < 4; i++) RackSlots.Add(new Vector3(x1 - 0.3f, 4.4f, 2.05f + i * 0.6f));
        }

        /// <summary>Places a model if the project has it. What may burn or block the way stays the same without it.</summary>
        private GameObject Put(string model, Vector3 at, float yaw = 0f, Vector3 size = default, bool solid = true)
        {
            return TrainingModels.Place(model, Root, at, yaw, size, solid);
        }

        // Yaw for each pack so that its front looks at the given side.
        private const float HomeWest = 0f, HomeNorth = 90f, HomeEast = 180f, HomeSouth = -90f;

        private void BuildFurniture(RuleCore.ScenarioInfo scenario, float x0, float x1, float depth)
        {
            float middle = (x0 + x1) / 2f;
            for (int i = 0; i < 4; i++)
                Put("office:ceiling_lamp_1", new Vector3(middle + (i % 2 == 0 ? -2f : 2f), 6.89f, i < 2 ? depth * 0.3f : depth * 0.7f), 0f, default, false);

            var wood = new Color(0.7f, 0.55f, 0.35f);
            Vector3 corner = new Vector3(x0 + 1.7f, FloorY, depth - 1.5f);
            FirePosition = corner;

            switch (scenario.Id)
            {
                case "F1": // paper pile and wooden table, curtain next to it
                    if (Put("home:newspapers", corner + new Vector3(-0.2f, 0f, 0f), 10f, new Vector3(0.6f, 0.22f, 0.6f)) == null)
                        WorldKit.Box("PaperPile", Root, corner + new Vector3(0f, 0.15f, 0f), new Vector3(0.8f, 0.3f, 0.6f), new Color(0.95f, 0.95f, 0.9f));
                    else
                    {
                        Put("home:newspapers", corner + new Vector3(0.25f, 0f, 0.05f), 55f, new Vector3(0.5f, 0.14f, 0.5f));
                        Put("home:newspapers", corner + new Vector3(0.05f, 0f, -0.3f), 100f, new Vector3(0.45f, 0.09f, 0.45f), false);
                    }
                    if (Put("home:desk", corner + new Vector3(0.3f, 0f, 1.1f), HomeSouth) == null)
                        WorldKit.Box("WoodenTable", Root, corner + new Vector3(0.3f, 0.375f, 1f), new Vector3(1.4f, 0.75f, 0.6f), new Color(0.5f, 0.32f, 0.18f));
                    break;
                case "F2": // thinner spilled on the store room floor
                    WorldKit.Box("Spill", Root, corner + new Vector3(0f, 0.01f, 0f), new Vector3(1.8f, 0.02f, 1.2f), new Color(0.3f, 0.32f, 0.25f), false);
                    GameObject can = WorldKit.Cylinder("ThinnerCan", Root, corner + new Vector3(1.1f, 0.15f, 0.4f), 0.28f, 0.45f, new Color(0.2f, 0.4f, 0.7f));
                    can.transform.localRotation = Quaternion.Euler(90f, 40f, 0f);
                    WorldKit.Label("ทินเนอร์ สารไวไฟ", Root, corner + new Vector3(0f, 1.9f, 1.47f), Vector3.forward, 0.18f, new Color(0.75f, 0.1f, 0.05f));
                    break;
                case "F3": // power strip and appliances on a desk
                    if (Put("home:desk", corner, HomeSouth, new Vector3(0.7f, 0.7f, 1.4f)) == null)
                        WorldKit.Box("Desk", Root, corner + new Vector3(0f, 0.35f, 0f), new Vector3(1.3f, 0.7f, 0.7f), wood);
                    WorldKit.Box("PowerStrip", Root, corner + new Vector3(0f, 0.74f, -0.2f), new Vector3(0.5f, 0.06f, 0.1f), Color.white, false);
                    if (Put("office:pc_monitor", corner + new Vector3(0.3f, 0.7f, 0.12f), 180f, default, false) == null)
                        WorldKit.Box("Monitor", Root, corner + new Vector3(0.2f, 1.05f, 0.15f), new Vector3(0.6f, 0.4f, 0.06f), Dark, false);
                    Put("office:pc_keyboard", corner + new Vector3(0.3f, 0.7f, -0.2f), 180f, default, false);
                    FirePosition = corner + new Vector3(0f, 0.7f, 0f);
                    GameObject breaker = WorldKit.Box("Breaker", Root, new Vector3(x1 - 0.05f, 5.4f, 5.4f), new Vector3(0.1f, 0.5f, 0.35f), new Color(0.75f, 0.76f, 0.78f));
                    WorldKit.Label("เบรกเกอร์", Root, new Vector3(x1 - 0.12f, 5.8f, 5.4f), Vector3.right, 0.12f, Dark);
                    Breaker = StageInteractable.Add(breaker, "breaker", "สับเบรกเกอร์ตัดไฟ");
                    break;
                case "F4": // frying oil in a pan on the stove
                    float top = 0.8f;
                    if (TrainingModels.Find("home:base_oven") == null)
                        WorldKit.Box("Stove", Root, corner + new Vector3(0f, 0.4f, 0f), new Vector3(1.4f, 0.8f, 0.8f), new Color(0.75f, 0.76f, 0.78f));
                    else
                    {
                        // The stove stands in a row of kitchen units along the wall.
                        corner.z = depth - 0.36f;
                        top = 0.92f;
                        Put("home:fridge_base_door_r", corner + new Vector3(-1.32f, 0f, 0f), HomeSouth);
                        Put("home:base_drawers", corner + new Vector3(-0.66f, 0f, 0f), HomeSouth);
                        Put("home:base_oven", corner, HomeSouth);
                        Put("home:base_drawers", corner + new Vector3(0.66f, 0f, 0f), HomeSouth);
                        Put("home:kitchen_sink", corner + new Vector3(1.32f, 0f, 0f), HomeSouth);
                        Put("home:base_drawers", corner + new Vector3(1.98f, 0f, 0f), HomeSouth);
                        Put("home:kettle", corner + new Vector3(0.75f, 0.9f, 0.05f), HomeSouth, default, false);
                        Put("work:mesh_microwave", corner + new Vector3(1.98f, 0.9f, 0.05f), 0f, new Vector3(0.5f, 0f, 0f), false);
                    }
                    WorldKit.Cylinder("Pan", Root, corner + new Vector3(0f, top + 0.05f, 0f), 0.4f, 0.1f, Dark, false);
                    FirePosition = corner + new Vector3(0f, top, 0f);
                    break;
            }

            if (x1 < 0f)
            {
                if (scenario.Id == "F4")
                {
                    Put("home:table", new Vector3(x0 + 5.6f, FloorY, depth - 0.9f), HomeNorth);
                    Put("home:chair", new Vector3(x0 + 5.1f, FloorY, depth - 1.75f), HomeNorth);
                    Put("home:chair", new Vector3(x0 + 6.1f, FloorY, depth - 1.75f), HomeNorth);
                    return;
                }
                if (Put("office:modern_shelves", new Vector3(x0 + 4.6f, FloorY, depth - 0.25f)) == null)
                    WorldKit.Box("Shelf", Root, new Vector3(x0 + 4.6f, 4.9f, depth - 0.35f), new Vector3(2.2f, 1.8f, 0.5f), wood);
                Put("office:modern_shelves", new Vector3(x0 + 5.9f, FloorY, depth - 0.25f));
                foreach (float x in new[] { 4.3f, 4.9f, 5.7f })
                    Put("work:mesh_paperbox", new Vector3(x0 + x, FloorY + 1.56f, depth - 0.25f), 0f, new Vector3(0.45f, 0f, 0f), false);
                Put("work:mesh_toolbox", new Vector3(x0 + 7.2f, FloorY, depth - 0.4f), 20f);
                Put("office:ladder_small", new Vector3(x0 + 3.2f, FloorY, depth - 0.6f), 30f);
                Put("home:box", new Vector3(x0 + 0.4f, FloorY, depth - 3.1f), 10f, new Vector3(0.45f, 0.45f, 0.75f));
                Put("home:box", new Vector3(x0 + 0.4f, FloorY, depth - 2.2f), -15f, new Vector3(0.45f, 0.45f, 0.75f));
                Put("home:box", new Vector3(x0 + 0.4f, FloorY + 0.45f, depth - 2.7f), 80f, new Vector3(0.4f, 0.4f, 0.6f));
                return;
            }
            if (scenario.Venue == RuleCore.Venue.Classroom)
            {
                WorldKit.Box("Blackboard", Root, new Vector3(0.6f, 5.6f, 7.97f), new Vector3(4f, 1.2f, 0.04f), new Color(0.1f, 0.25f, 0.15f), false);
                WorldKit.Box("BlackboardFrame", Root, new Vector3(0.6f, 5.6f, 7.985f), new Vector3(4.14f, 1.34f, 0.03f), new Color(0.55f, 0.38f, 0.22f), false);
                WorldKit.Box("ChalkTray", Root, new Vector3(0.6f, 4.98f, 7.93f), new Vector3(4f, 0.04f, 0.1f), new Color(0.55f, 0.38f, 0.22f), false);
                WorldKit.Label("วันนี้เรียนเรื่อง  ความปลอดภัยจากไฟ", Root, new Vector3(0.6f, 5.8f, 7.945f), Vector3.forward, 0.19f, new Color(0.95f, 0.96f, 0.9f));
                WorldKit.Label("รู้ทางออก  ·  มีสติ  ·  แจ้งเหตุก่อน", Root, new Vector3(0.6f, 5.42f, 7.945f), Vector3.forward, 0.14f, new Color(1f, 0.9f, 0.55f));
                foreach (float x in new[] { -3f, -1f })
                    foreach (float z in new[] { 1.6f, 3.2f })
                    {
                        if (Put("office:desk", new Vector3(x, FloorY, z), 0f, new Vector3(1.1f, 0.74f, 0.6f)) == null)
                            WorldKit.Box("StudentDesk", Root, new Vector3(x, 4.36f, z), new Vector3(0.9f, 0.72f, 0.5f), wood);
                        Put("home:chair", new Vector3(x, FloorY, z - 0.55f), HomeNorth);
                    }
                Put("home:bookshelf", new Vector3(-4.8f, FloorY, 1f), HomeEast);
                Put("work:mesh_window", new Vector3(-4.93f, 5f, 3f), -90f, default, false);
                Put("home:desk", new Vector3(1.6f, FloorY, 6.4f), HomeNorth);
                Put("home:laptop", new Vector3(1.6f, FloorY + 0.71f, 6.4f), HomeNorth, default, false);
                Put("home:plant_big", new Vector3(4.6f, FloorY, 7.5f));
                Put("home:trashcan", new Vector3(4.6f, FloorY, 5.2f));
            }
            else if (scenario.Venue == RuleCore.Venue.Dormitory)
            {
                foreach (float z in new[] { 1.6f, 4.4f })
                    if (Put("home:bed", new Vector3(-3.82f, FloorY, z), HomeEast) == null)
                        WorldKit.Box("Bed", Root, new Vector3(-3.9f, 4.25f, z), new Vector3(2f, 0.5f, 1f), new Color(0.45f, 0.55f, 0.75f));
                if (Put("home:wardrobe", new Vector3(0.5f, FloorY, 7.65f), HomeSouth) == null)
                    WorldKit.Box("Wardrobe", Root, new Vector3(1f, 5f, 7.6f), new Vector3(1.6f, 2f, 0.6f), wood);
                Put("home:wardrobe", new Vector3(1.45f, FloorY, 7.65f), HomeSouth);
                Put("home:bedside_table", new Vector3(-4.8f, FloorY, 3f), HomeEast);
                Put("home:bedside_lamp", new Vector3(-4.8f, FloorY + 0.62f, 3f), 0f, default, false);
                Put("home:carpet_square", new Vector3(-1.4f, FloorY, 3f), 0f, new Vector3(1f, 0f, 2.6f), false);
                Put("home:desk", new Vector3(4.66f, FloorY, 6f), HomeWest);
                Put("home:laptop", new Vector3(4.7f, FloorY + 0.71f, 6f), HomeWest, default, false);
                Put("home:officechair", new Vector3(3.9f, FloorY, 6f), HomeEast);
                Put("home:plant_big", new Vector3(-4.6f, FloorY, 7.5f));
                Put("work:mesh_window", new Vector3(-2.2f, 5f, 7.93f), 0f, default, false);
            }
            else
            {
                foreach (float x in new[] { -3f, -0.6f })
                {
                    if (Put(x < -2f ? "office:full_desk_1" : "office:full_desk_2", new Vector3(x, FloorY, 2f), 0f, new Vector3(1.4f, 0f, 0f)) == null)
                        WorldKit.Box("OfficeDesk", Root, new Vector3(x, 4.36f, 2f), new Vector3(1.4f, 0.72f, 0.7f), wood);
                    Put("office:office_chair", new Vector3(x, FloorY, 2.9f), 180f);
                }
                Put("work:mesh_printer_01", new Vector3(0.4f, FloorY, 7.4f));
                Put("work:mesh_cabinets", new Vector3(1.5f, FloorY, 7.6f));
                Put("work:mesh_cabinets", new Vector3(2.1f, FloorY, 7.6f));
                Put("work:mesh_whiteBoard", new Vector3(4.55f, FloorY, 6.6f), 90f, new Vector3(1.5f, 0f, 0f));
                Put("home:plant_big", new Vector3(3.4f, FloorY, 7.6f));
                Put("work:mesh_bin_01", new Vector3(-1.8f, FloorY, 2f));
                Put("work:mesh_window", new Vector3(-4.93f, 5f, 3.4f), -90f, default, false);
            }
        }

        /// <summary>Colours, floor, window and small things of each room; kept off the way from the start to the fire and the door.</summary>
        private void Decorate(RuleCore.ScenarioInfo scenario, float x0, float x1, float depth)
        {
            bool sideRoom = x1 < 0f;
            RuleCore.Venue place = scenario.Venue;
            float middle = (x0 + x1) / 2f;
            Color paint = sideRoom && scenario.Id == "F2" ? new Color(0.62f, 0.6f, 0.52f)
                : place == RuleCore.Venue.Classroom ? new Color(0.5f, 0.68f, 0.56f)
                : place == RuleCore.Venue.Dormitory ? new Color(0.62f, 0.7f, 0.82f)
                : new Color(0.45f, 0.55f, 0.68f);
            Color curtain = place == RuleCore.Venue.Classroom ? new Color(0.95f, 0.8f, 0.5f)
                : place == RuleCore.Venue.Dormitory ? new Color(0.93f, 0.62f, 0.55f) : new Color(0.7f, 0.76f, 0.82f);
            bool wood = !sideRoom && place != RuleCore.Venue.Office;
            Decor.Room(Root, FloorY, x0, x1, 0f, depth, x1 - 2.6f, x1 - 1.4f, paint);
            Decor.Floor(Root, new Vector3(middle, FloorY + 0.01f, depth / 2f), x1 - x0, depth, wood ? Decor.Pattern.Wood : sideRoom && scenario.Id == "F2" ? Decor.Pattern.Concrete : Decor.Pattern.Tile,
                wood ? new Color(0.8f, 0.6f, 0.4f) : sideRoom && scenario.Id == "F2" ? new Color(0.62f, 0.62f, 0.62f) : new Color(0.78f, 0.8f, 0.84f));
            Decor.Window(Root, new Vector3(x0, FloorY + 1.75f, depth - 2.6f), Vector3.right, 1.3f, 1.15f, curtain);
            Decor.Clock(Root, new Vector3(x1 - 2f, FloorY + 2.55f, 0f), Vector3.forward);
            WorldKit.PointLight(Root, new Vector3(middle, FloorY + 2.1f, depth * 0.45f), new Color(1f, 0.93f, 0.82f), 9f, 1.5f);

            if (sideRoom)
            {
                if (scenario.Id == "F4")
                {
                    // Table laid for a meal, extractor hood and a shelf above the worktop.
                    float tableY = FloorY + 0.76f;
                    foreach (float dx in new[] { -0.4f, 0.4f })
                    {
                        Put("home:plate", new Vector3(x0 + 5.6f + dx, tableY, depth - 1.05f), 0f, default, false);
                        Put("home:cup", new Vector3(x0 + 5.6f + dx * 0.55f, tableY, depth - 0.8f), 60f, default, false);
                    }
                    Put("home:bottle", new Vector3(x0 + 5.6f, tableY, depth - 0.7f), 0f, default, false);
                    float stove = FirePosition.x;
                    WorldKit.Box("Hood", Root, new Vector3(stove, FloorY + 2.25f, depth - 0.25f), new Vector3(0.7f, 0.12f, 0.48f), new Color(0.75f, 0.77f, 0.8f), false);
                    WorldKit.Box("HoodPipe", Root, new Vector3(stove, FloorY + 2.65f, depth - 0.16f), new Vector3(0.28f, 0.7f, 0.28f), new Color(0.68f, 0.7f, 0.74f), false);
                    WorldKit.Box("WallShelf", Root, new Vector3(stove + 1.7f, FloorY + 1.75f, depth - 0.12f), new Vector3(1.5f, 0.04f, 0.24f), new Color(0.6f, 0.42f, 0.26f), false);
                    Put("home:plant_small", new Vector3(stove + 1.15f, FloorY + 1.77f, depth - 0.12f), 0f, default, false);
                    foreach (float dx in new[] { 1.5f, 1.65f, 1.8f }) Put("home:bottle", new Vector3(stove + dx, FloorY + 1.77f, depth - 0.12f), 0f, default, false);
                    Put("home:cup", new Vector3(stove + 2.05f, FloorY + 1.77f, depth - 0.12f), 0f, default, false);
                    Put("home:cup", new Vector3(stove + 2.2f, FloorY + 1.77f, depth - 0.12f), 40f, default, false);
                    Put("home:trashcan", new Vector3(x1 - 0.4f, FloorY, depth - 0.4f));
                    Put("home:painting_frame_big_horizontal", new Vector3(x1 - 0.03f, FloorY + 1.5f, depth - 1.6f), HomeWest, default, false);
                    Decor.NoticeBoard(Root, new Vector3(x0 + 2.4f, FloorY + 1.65f, 0f), Vector3.forward, 1.2f, 0.8f);
                }
                else
                {
                    Put("work:mesh_cleaning_cart", new Vector3(x0 + 1.1f, FloorY, 0.55f), 90f);
                    Put("work:mesh_safebox_01", new Vector3(x0 + 2.4f, FloorY, 0.4f), 180f);
                    Put("work:mesh_paperbox", new Vector3(x0 + 3.2f, FloorY, 0.35f), 8f, new Vector3(0.5f, 0f, 0f));
                    Put("work:mesh_paperbox", new Vector3(x0 + 3.2f, FloorY + 0.3f, 0.35f), -6f, new Vector3(0.45f, 0f, 0f), false);
                    Put("work:mesh_caution_wetfloor", new Vector3(x1 - 0.6f, FloorY, depth - 1.6f), -60f);
                    Decor.Poster(Root, new Vector3(x0 + 4.4f, FloorY + 1.7f, 0f), Vector3.forward, "ห้องเก็บของ", "• เก็บให้เป็นระเบียบ\n• อย่าขวางทางเดิน\n• ห้ามสูบบุหรี่", new Color(0.85f, 0.5f, 0.1f));
                }
                return;
            }

            Decor.AirConditioner(Root, new Vector3(-0.2f, FloorY + 2.6f, 0f), Vector3.forward);
            if (place == RuleCore.Venue.Classroom)
            {
                Decor.ThaiFlag(Root, new Vector3(0.6f, FloorY + 2.62f, 8f), Vector3.back, 0.66f);
                Decor.NoticeBoard(Root, new Vector3(5f, FloorY + 1.7f, 6.6f), Vector3.left);
                Decor.Poster(Root, new Vector3(-2.6f, FloorY + 1.75f, 8f), Vector3.back, "ห้องเรียนน่าอยู่", "• ปิดไฟเมื่อเลิกใช้\n• เก็บเก้าอี้เข้าที่\n• ทิ้งขยะลงถัง", new Color(0.2f, 0.55f, 0.4f));
                foreach (float x in new[] { -3f, -1f })
                    foreach (float z in new[] { 1.6f, 3.2f })
                        Put(x < -2f == z < 2f ? "office:book_pile_1" : "office:notepad", new Vector3(x + 0.2f, FloorY + 0.745f, z), 25f * x, new Vector3(x < -2f == z < 2f ? 0.28f : 0.21f, 0f, 0f), false);
                Put("home:cup", new Vector3(2.05f, FloorY + 0.71f, 6.45f), 30f, default, false);
                Put("home:plant_small", new Vector3(1.05f, FloorY + 0.71f, 6.5f), 0f, default, false);
                foreach (float z in new[] { 0.72f, 1.25f }) Put("home:bookpile", new Vector3(-4.78f, FloorY + 2.02f, z), 0f, default, false);
                Decor.Poster(Root, new Vector3(-3.9f, FloorY + 1.75f, 0f), Vector3.forward, "ก่อนออกจากห้อง", "• จำทางหนีไฟ 2 ทาง\n• อย่าวางของขวาง\n   ประตู", new Color(0.16f, 0.42f, 0.7f));
            }
            else if (place == RuleCore.Venue.Dormitory)
            {
                Put("home:carpet_round", new Vector3(1f, FloorY + 0.01f, 4.6f), 0f, default, false);
                Put("home:painting_frame_big_horizontal", new Vector3(-0.9f, FloorY + 1.45f, 0.03f), HomeNorth, default, false);
                Put("home:painting_frame_small", new Vector3(-2f, FloorY + 1.45f, 0.03f), HomeNorth, default, false);
                Put("home:painting_frame_big_vertical", new Vector3(4.97f, FloorY + 1.3f, 7.1f), HomeWest, default, false);
                Put("home:plant_small", new Vector3(4.75f, FloorY + 0.71f, 5.45f), 0f, default, false);
                Put("home:bookpile_small", new Vector3(4.8f, FloorY + 0.71f, 6.55f), 0f, default, false);
                Put("home:cup", new Vector3(4.45f, FloorY + 0.71f, 6.4f), 0f, default, false);
                Put("home:armchair", new Vector3(2.9f, FloorY, 7.3f), HomeSouth);
                Put("home:trashcan", new Vector3(4.6f, FloorY, 7.4f));
                Decor.NoticeBoard(Root, new Vector3(5f, FloorY + 1.7f, 5.5f), Vector3.left, 1.1f, 0.75f);
            }
            else
            {
                Put("work:mesh_waterCooler", new Vector3(-4.7f, FloorY, 0.5f), -90f);
                Put("work:mesh_coatrack_01", new Vector3(-3.9f, FloorY, 0.45f));
                Put("work:mesh_plant_b_01", new Vector3(4.55f, FloorY, 7.6f), 0f, new Vector3(0f, 1.7f, 0f));
                Put("work:mesh_shelf_01", new Vector3(-0.9f, FloorY, 7.6f));
                Put("home:plant_small", new Vector3(-1.4f, FloorY + 0.97f, 7.65f), 0f, default, false);
                Put("office:book_pile_2", new Vector3(-0.6f, FloorY + 0.97f, 7.65f), 20f, default, false);
                foreach (float x in new[] { -3f, -0.6f }) Put("home:cup", new Vector3(x + 0.58f, FloorY + 0.74f, 2.2f), 50f, default, false);
                Put("home:painting_frame_big_horizontal", new Vector3(-1.9f, FloorY + 1.45f, 0.03f), HomeNorth, default, false);
                Put("home:painting_frame_small", new Vector3(1.1f, FloorY + 1.45f, 0.03f), HomeNorth, default, false);
                Decor.Poster(Root, new Vector3(-0.9f, FloorY + 1.85f, 8f), Vector3.back, "ทำงานปลอดภัย", "• ถอดปลั๊กหลังเลิกงาน\n• อย่าพ่วงปลั๊กหลายชั้น", new Color(0.16f, 0.42f, 0.7f), 0.7f);
            }

            // Corridor: along the south wall, clear of the way out.
            Put("office:sofa_1", new Vector3(1.1f, FloorY, -2.5f));
            Put("home:painting_frame_big_horizontal", new Vector3(1.1f, FloorY + 1.45f, -2.97f), HomeNorth, default, false);
            Decor.NoticeBoard(Root, new Vector3(4.6f, FloorY + 1.7f, -3f), Vector3.forward);
            Decor.Lockers(Root, new Vector3(8.4f, FloorY, -3f), Vector3.forward, 8, place == RuleCore.Venue.Classroom ? new Color(0.3f, 0.6f, 0.52f) : new Color(0.32f, 0.48f, 0.7f));
            Decor.Window(Root, new Vector3(11.9f, FloorY + 1.75f, -3f), Vector3.forward, 1.4f, 1.1f, Color.white, false);
            Decor.Window(Root, new Vector3(-5f, FloorY + 1.75f, -3f), Vector3.forward, 1.4f, 1.1f, Color.white, false);
        }

        /// <summary>Street, houses and greenery around the assembly point.</summary>
        private void BuildNeighbourhood()
        {
            var white = new Color(0.95f, 0.96f, 0.95f);
            Decor.Floor(Root, new Vector3(31f, 0.012f, -1.5f), 10f, 9f, Decor.Pattern.Tile, new Color(0.72f, 0.7f, 0.66f), 3f);
            foreach (int side in new[] { -1, 1 })
            {
                WorldKit.Box("AssemblyLine", Root, new Vector3(34f, 0.025f, -1.5f + side * 3f), new Vector3(6.1f, 0.012f, 0.12f), white, false);
                WorldKit.Box("AssemblyLine", Root, new Vector3(34f + side * 3f, 0.025f, -1.5f), new Vector3(0.12f, 0.012f, 6.1f), white, false);
                Put("city:Props_Traffic cone", new Vector3(37.6f, 0f, -1.5f + side * 3.6f), 0f, new Vector3(0.45f, 0f, 0f));
                Put("city:Natures_Grass Fence", new Vector3(33.5f, 0f, -1.5f + side * 6.4f), 90f, new Vector3(0.7f, 0.8f, 7f));
                Put("city:Props_Bench_2", new Vector3(34f, 0f, -1.5f + side * 5.2f), side > 0 ? 180f : 0f, new Vector3(2f, 0f, 0f));
                Put("city:Props_Street Light", new Vector3(46f, 0f, -1.5f + side * 12f), 0f);
                Put("city:Natures_Pot Bush_big", new Vector3(28f, 0f, -1.5f + side * 3.4f));
            }
            Put("city:Props_Hydrant", new Vector3(39.5f, 0f, 2.6f), 0f, new Vector3(0f, 0.85f, 0f));
            Put("city:Props_Dustbin", new Vector3(36.2f, 0f, 3.9f), 0f, new Vector3(0.6f, 0f, 0f));
            Put("city:Natures_Bush_02", new Vector3(40f, 0f, -5f), 20f, new Vector3(1.8f, 0f, 0f));
            Put("city:Natures_Bush_02", new Vector3(42.5f, 0f, 1.6f), 90f, new Vector3(2.2f, 0f, 0f));
            Put("city:Natures_Bush_01", new Vector3(39f, 0f, 9f));
            Put("city:Natures_Bush_01", new Vector3(39.5f, 0f, -11f));
            Put("city:Natures_Rock_Big", new Vector3(44f, 0f, -4.4f), 0f, new Vector3(1.6f, 0f, 0f));
            for (int i = -2; i <= 2; i++) Put("city:Road Lane_01", new Vector3(58f, -0.12f, i * 20f), 0f, default, false);
            Put("city:Vehicle_Truck_color01", new Vector3(54.5f, 0.08f, -9f), 0f, default, false);
            Put("city:Vehicle_Ambulance", new Vector3(54.5f, 0.08f, 3f), 0f, default, false);
            Put("city:Vehicle_Car_color01", new Vector3(61.5f, 0.08f, 14f), 180f, default, false);
            string[] houses = { "city:Building_House_01_color01", "city:Building_Coffee Shop", "city:Building_House_03_color02", "city:Building_Residential_color02", "city:Building_Books Shop" };
            for (int i = 0; i < houses.Length; i++) Put(houses[i], new Vector3(77f, 0f, -42f + i * 21f), -90f, default, false);
            Put("city:Building Sky_big_color01", new Vector3(98f, 0f, -16f), -90f, default, false);
            Put("city:Building Sky_small_color02", new Vector3(98f, 0f, 14f), -90f, default, false);
        }

        /// <summary>
        /// How far east the corridor smoke reaches. E1 is passed only without walking into smoke (FR-04.04), so there it
        /// ends before the room door (x = 3) and the way out is clear; in E2 the trainee has to stay low in it.
        /// </summary>
        private static float SmokeEnd(RuleCore.Venue place)
        {
            return place == RuleCore.Venue.Classroom ? 0f : 10f;
        }

        private void BuildEvacuationHazards(RuleCore.Venue place, Vector3 corner)
        {
            SceneryFire.Create("StairFire", Root, new Vector3(-15f, FloorY, -1.5f), new Vector3(3f, 0f, 2.4f), 90f);
            if (place == RuleCore.Venue.Dormitory)
            {
                // The shared kitchen burns; the trainee starts in a bedroom.
                SceneryFire.Create("KitchenFire", Root, new Vector3(-10f, FloorY, 1.4f), new Vector3(2f, 0f, 1.4f), 85f);
            }
            else
            {
                SceneryFire.Create("RoomFire", Root, corner, new Vector3(1.4f, 0f, 1f), 70f);
                RoomFire = new StageZone("fire_room", corner + new Vector3(-1.7f, -1f, -0.8f), corner + new Vector3(0.9f, 4f, 1.5f));
                RoomFireWarning = new StageZone("room_fire_warning", corner + new Vector3(-1.7f, -1f, -1.8f), corner + new Vector3(1.9f, 4f, 1.5f));
                Smoke.Add(WorldKit.Smoke(Root, new Vector3(-1f, 6.7f, 5.5f), new Vector3(8f, 4f, 0.1f), 8f));
            }
            // The main room is entered from the corridor only through its door; the side room is lost.
            if (place != RuleCore.Venue.Classroom)
                HazardSideRoom = new StageZone("fire_side_room", new Vector3(-15f, FloorY - 1f, 0f), new Vector3(-7f, FloorY + 4f, 6f));
            foreach (float x in new[] { -13f, -8f, -3f, 2f, 7f })
                if (x < SmokeEnd(place))
                    Smoke.Add(WorldKit.Smoke(Root, new Vector3(x, 6.7f, -1.5f), new Vector3(5f, 2.6f, 0.1f), x < -5f ? 14f : 6f));
        }

        // ---------------------------------------------------------------- walls

        private void WallAlongX(string name, float z, float from, float to, params Opening[] openings)
        {
            float x = from;
            foreach (Opening o in openings)
            {
                WallPiece(name, new Vector3((x + o.From) / 2f, FloorY + WallHeight / 2f, z), new Vector3(o.From - x, WallHeight, 0.2f));
                Lintel(name, new Vector3((o.From + o.To) / 2f, 0f, z), new Vector3(o.To - o.From, 0f, 0.2f));
                x = o.To;
            }
            WallPiece(name, new Vector3((x + to) / 2f, FloorY + WallHeight / 2f, z), new Vector3(to - x, WallHeight, 0.2f));
        }

        private void WallAlongZ(string name, float x, float from, float to, params Opening[] openings)
        {
            float z = from;
            foreach (Opening o in openings)
            {
                WallPiece(name, new Vector3(x, FloorY + WallHeight / 2f, (z + o.From) / 2f), new Vector3(0.2f, WallHeight, o.From - z));
                Lintel(name, new Vector3(x, 0f, (o.From + o.To) / 2f), new Vector3(0.2f, 0f, o.To - o.From));
                z = o.To;
            }
            WallPiece(name, new Vector3(x, FloorY + WallHeight / 2f, (z + to) / 2f), new Vector3(0.2f, WallHeight, to - z));
        }

        private void Lintel(string name, Vector3 center, Vector3 size)
        {
            center.y = FloorY + (DoorHeight + WallHeight) / 2f;
            size.y = WallHeight - DoorHeight;
            WallPiece(name + "Lintel", center, size);
        }

        private void WallPiece(string name, Vector3 center, Vector3 size)
        {
            WorldKit.Box(name, Root, center, size, Wall);
        }

        private static float Yaw(Vector3 direction)
        {
            return Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, Vector3.up), Vector3.up).eulerAngles.y;
        }
    }
}
