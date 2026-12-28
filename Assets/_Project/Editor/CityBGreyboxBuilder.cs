// CityBGreyboxBuilder.cs - UNDERLORD M5 kitbash greybox for City_B (T-033).
//
// Menu:  Underlord/Build City B Greybox
//
// A second 120 x 60 m block built from the same kit helpers as City_Ashford, with a NEW LAYOUT, the City B identity
// palette (CityB_* materials, GreyboxKit.CityBOverrides) and a NEON-DUSK lighting preset. Spec: docs/art/city-b-greybox.md
// (mirrors the SPEC block below); rules: docs/art/kit-rules.md sec. 6.
//
//   CityB_Geometry            Zone_Motel (north EAST, player room = Room 1 at the west end)
//                             Zone_Storefront (south WEST, dressed non-enterable facade)
//                             Zone_AlleyStill (X 34..38, between storefront and hardware)
//                             Zone_HardwareStore (south middle, X 38..62)
//                             Zone_Bar (south EAST, X 66..90 - City B's dive bar; anchors keep the Spur_* names)
//                             Zone_Dressing (pumpjack SE, water tower NW, billboard, trash cans) / Ground / Boundary
//   CityB_Anchors             the same 13 anchor names the runtime binds, at City B coordinates
//   CityB_Lighting            Sun (cool moon-fill), 4 cool street lamps, 10 interior / neon point lights, skybox Sky_Dusk
//
// Coarser than Ashford (about 190 primitives instead of 253): same five zone types, street, boundary, anchors.
// Identity materials: the 6 CityB_* assets (CityB_Wall_Primary, CityB_Wall_Secondary, CityB_Ground_Dirt, CityB_Accent_A,
// CityB_Accent_B, CityB_Sign_Neon) + the 8 shared Kit_* assets, created through GreyboxKit.GetMaterial(id, CityB).
// The 12 generated 128 px placeholder tiles (PixelTextures T_*) are reused for the City B identity slots; the painted
// City B atlases + 512 px trim sheet are the v3.2 art pass (not generated here). Skybox: reuses Sky_Dusk.mat.
//
// Saves Assets/_Project/Scenes/City_B.unity with EditorSceneManager; asks before overwriting an existing scene.
// Editor-only. UnityEngine / UnityEditor + GreyboxKit / PixelTextures only. Ran for real in Unity 6000.7.1f1 on
// 2026-12-27: built Assets/_Project/Scenes/City_B.unity (8 shared Kit_* + 6 CityB_* materials, 13 anchors). City B
// has no NavMesh / lighting bake yet (Underlord/Bake City B World is optional and has not been run).
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Underlord.EditorTools
{
    public static class CityBGreyboxBuilder
    {
        public const string ScenePath = GreyboxKit.SceneFolder + "/City_B.unity";
        const string City = GreyboxKit.CityB;

        // =========================================================================================
        //  SPEC - mirrors docs/art/city-b-greybox.md. Axes: X = east, Z = north, Y = up.
        //  Yaw: 0 = +Z (north), 90 = +X (east), 180 = -Z (south), 270 = -X (west).
        // =========================================================================================

        // ---- Block & Main Street (same reference footprint as Ashford) ----------------------------
        public const float BlockMinX = 0f, BlockMaxX = 120f, BlockMinZ = 0f, BlockMaxZ = 60f;
        public const float SlabTop = 0.10f;
        public const float RoadMinZ = 24f, RoadMaxZ = 36f;
        public const float SidewalkDepth = 2f;

        // ---- Zone_Motel (north EAST half; player's room = Room 1 at the west end) -----------------
        public const float MotelMinX = 70f, MotelMaxX = 110f, MotelMinZ = 50f, MotelMaxZ = 56f;
        public const float MotelRoomWidth = 5f;
        public const int MotelRoomCount = 8;
        public const int MotelPlayerRoom = 1;
        public const float MotelDoorWidth = 1.0f, MotelDoorTop = 2.30f;
        public const float MotelWallTop = 3.30f, MotelRoofTop = 3.55f;
        public const float MotelWalkwayMinZ = 47.4f;
        public const float MotelCanopyBottom = 2.70f, MotelCanopyTop = 2.85f;
        public const float MotelCourtMinZ = 38f;

        // ---- Zone_HardwareStore (south middle) -----------------------------------------------------
        public const float HardwareMinX = 38f, HardwareMaxX = 62f, HardwareMinZ = 4f, HardwareMaxZ = 22f;
        public const float HardwareDoorMinX = 48.75f, HardwareDoorMaxX = 51.25f, HardwareDoorTop = 2.50f;
        public const float HardwareWallTop = 5.10f, HardwareRoofTop = 5.35f;
        public const float HardwareCounterMinX = 45f, HardwareCounterMaxX = 55f, HardwareCounterMinZ = 10.2f, HardwareCounterMaxZ = 10.9f;

        // ---- Zone_AlleyStill (X 34..38, between the storefront and the Hardware Store) -----------
        public const float AlleyMinX = 34f, AlleyMaxX = 38f, AlleyMinZ = 6f, AlleyMaxZ = 22f;
        public const float AlleyEndWallTop = 3.40f;

        // ---- Zone_Bar (south EAST, X 66..90: City B's dive bar "The Blue Lantern") ----------------
        public const float BarMinX = 66f, BarMaxX = 90f, BarMinZ = 2f, BarMaxZ = 22f;
        public const float BarDoorMinX = 67f, BarDoorMaxX = 68.1f, BarDoorTop = 2.30f;
        public const float BarPartitionMinZ = 10.9f, BarPartitionMaxZ = 11.1f;
        public const float BarBackDoorMinX = 67f, BarBackDoorMaxX = 68.5f, BarBackDoorTop = 2.30f;
        public const float BarWallTop = 4.30f, BarRoofTop = 4.55f;
        public const float BarCounterMinX = 74f, BarCounterMaxX = 86f, BarCounterMinZ = 14.2f, BarCounterMaxZ = 14.9f, BarCounterTop = 1.28f;

        // ---- Zone_Storefront (south WEST; dressed, non-enterable facade) -------------------------
        public const float StorefrontMinX = 6f, StorefrontMaxX = 34f, StorefrontMinZ = 8f, StorefrontMaxZ = 22f;
        public const float StorefrontBodyTop = 5.60f, StorefrontParapetTop = 6.30f, StorefrontTowerTop = 8.40f;

        // ---- Boundary ------------------------------------------------------------------------------
        public const float BoundaryHeight = 2.40f, BoundaryThickness = 0.30f, RoadBarrierHeight = 1.00f;

        // ---- Lighting: neon-dusk preset (docs/art/palette.md sec. 4; city-b-greybox.md sec. 4) ---
        // Cooler moon-fill than Ashford, cool street lamps, warm bar interior, coral + teal neon accents.
        public const string MoonHex = "#6F8FE0";
        public const float MoonEulerX = 30f, MoonEulerY = 140f, MoonIntensity = 0.28f;
        public const string AmbientSkyHex = "#1E2A55", AmbientEquatorHex = "#3C3A6A", AmbientGroundHex = "#12172A";
        public const string FogHex = "#222A50";
        public const float FogDensity = 0.0080f;
        public const string LampHex = "#C8D6F2";
        public const float LampIntensity = 6.5f, LampRange = 16f;
        public const string WalkwayHex = "#FFD2A0", RoomHex = "#FFD9A0", ShopHex = "#E6F0FF", BarHex = "#FFB878", BackRoomHex = "#FFC890";
        public const string AlleyNeonHex = "#5FD8D0", SignSpillHex = "#FF4F6A";

        // ---- Anchors (SAME 13 names as City_Ashford - runtime contract; City B coordinates) --------
        public struct AnchorSpec
        {
            public readonly string Name;
            public readonly float X, Y, Z, Yaw;
            public AnchorSpec(string name, float x, float y, float z, float yaw) { Name = name; X = x; Y = y; Z = z; Yaw = yaw; }
        }

        public static readonly AnchorSpec[] Anchors =
        {
            new AnchorSpec("Motel_Spawn",         72.5f, 0.10f, 51.3f, 180f), // Room 1 (west end of the motel strip), facing the door
            new AnchorSpec("Motel_Bed",           74.2f, 0.62f, 54.4f,   0f), // top of the mattress (y = 0.62)
            new AnchorSpec("Hardware_Counter",    50.0f, 0.10f, 12.1f, 180f), // standing spot at the Hardware counter
            new AnchorSpec("Hardware_NpcPoint",   50.0f, 0.10f,  9.5f,   0f), // shopkeeper feet behind the counter
            new AnchorSpec("Alley_Still",         36.2f, 0.10f, 12.0f,  90f), // standing spot facing the still
            new AnchorSpec("Spur_SaleCounter",    83.0f, 0.10f, 16.3f, 180f), // standing spot at the bar till (till end of the counter)
            new AnchorSpec("Spur_BackRoomCrate",  76.5f, 0.10f,  7.0f, 180f), // standing spot 1.0 m north of the back-room crate
            new AnchorSpec("Spur_RustySpurDoor",  67.55f, 0.10f, 23.1f, 180f), // sidewalk in front of the 1.1 m bar door
            new AnchorSpec("Spur_DarlenePoint",   70.2f, 0.10f,  8.2f,   0f), // Darlene feet, bar back room
            new AnchorSpec("Spur_RandyPoint",     80.0f, 0.10f, 13.4f,   0f), // Randy feet behind the bar
            new AnchorSpec("Storefront_Marker",   25.0f, 0.10f, 23.4f, 180f), // sidewalk in front of the storefront facade
            new AnchorSpec("Customer_Spawn_A",   108.0f, 0.10f, 37.0f, 270f), // extra: customers enter, north sidewalk east end, walking west
            new AnchorSpec("Cop_Spawn_A",          8.0f, 0.10f, 37.0f,  90f), // extra: night cop enters, north sidewalk west end, walking east
        };

        // =========================================================================================
        //  MENU
        // =========================================================================================
        [MenuItem("Underlord/Build City B Greybox", false, 120)]
        public static void BuildCityB()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[CityBGreyboxBuilder] Exit Play Mode before building the City B greybox.");
                return;
            }
            if (File.Exists(ScenePath))
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "Rebuild City B greybox?",
                    "This regenerates " + ScenePath + " from scratch.\n\nEvery generated object, anchor, light and any script attached to them in that scene is replaced. Continue?",
                    "Overwrite scene", "Cancel");
                if (!overwrite) return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GreyboxKit.EnsureFolders();
            PixelTextures.EnsureAll(); // shared placeholder tiles + sky gradients (skybox Sky_Dusk is reused)

            string previousCity = GreyboxKit.DefaultCity;
            GreyboxKit.DefaultCity = City;
            try
            {
                for (int i = 0; i < GreyboxKit.Materials.Length; i++) GreyboxKit.GetMaterial(GreyboxKit.Materials[i].Id, City);
                AssetDatabase.SaveAssets();

                Transform geometry = Geo.Group("CityB_Geometry", null);
                Transform anchors = Geo.Group("CityB_Anchors", null);
                Transform lighting = Geo.Group("CityB_Lighting", null);

                BuildGround(geometry);
                BuildBoundary(geometry);
                BuildMotel(geometry);
                BuildHardwareStore(geometry);
                BuildAlleyStill(geometry);
                BuildBar(geometry);
                BuildStorefront(geometry);
                BuildDressing(geometry);
                BuildAnchors(anchors);
                BuildLighting(lighting);
            }
            finally
            {
                GreyboxKit.DefaultCity = previousCity; // always restore Ashford for the next Ashford build
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("[CityBGreyboxBuilder] SaveScene failed for " + ScenePath);
                return;
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CityBGreyboxBuilder] Built City_B (neon-dusk lighting), " + Anchors.Length + " anchors, saved to " + ScenePath
                      + ". Materials: 8 shared Kit_* + 6 CityB_* (CityB_Sign_Neon emissive). Manual steps: docs/art/city-b-greybox.md sec. 6.");
        }

        // =========================================================================================
        //  GROUND, ROAD, SIDEWALKS, BOUNDARY
        // =========================================================================================
        static void BuildGround(Transform root)
        {
            Transform g = Geo.Group("Ground", root);
            Geo.Box("Ground_Dust", g, BlockMinX - 4f, BlockMaxX + 4f, -0.5f, 0f, BlockMinZ - 4f, BlockMaxZ + 4f, MatId.GroundDirt);
            Geo.Box("Road_Asphalt", g, BlockMinX, BlockMaxX, 0f, 0.03f, RoadMinZ, RoadMaxZ, MatId.Asphalt, false);
            Geo.Box("Sidewalk_South", g, BlockMinX, BlockMaxX, 0f, SlabTop, RoadMinZ - SidewalkDepth, RoadMinZ, MatId.Sidewalk);
            Geo.Box("Sidewalk_North", g, BlockMinX, BlockMaxX, 0f, SlabTop, RoadMaxZ, RoadMaxZ + SidewalkDepth, MatId.Sidewalk);
            // 8 centre dashes, 2 m long, every 15 m (coarser than Ashford's 20 dashes every 6 m)
            for (int i = 0; i < 8; i++)
            {
                float cx = 9f + i * 15f;
                Geo.Box("Road_Dash_" + (i + 1), g, cx - 1f, cx + 1f, 0.03f, 0.045f, 29.925f, 30.075f, MatId.AccentA, false);
            }
        }

        static void BuildBoundary(Transform root)
        {
            Transform g = Geo.Group("Boundary", root);
            float t = BoundaryThickness, h = BoundaryHeight, r = RoadBarrierHeight;
            Geo.Box("Boundary_South", g, BlockMinX, BlockMaxX, 0f, h, BlockMinZ, BlockMinZ + t, MatId.WallConcrete);
            Geo.Box("Boundary_North", g, BlockMinX, BlockMaxX, 0f, h, BlockMaxZ - t, BlockMaxZ, MatId.WallConcrete);
            Geo.Box("Boundary_West_LotA", g, BlockMinX, BlockMinX + t, 0f, h, BlockMinZ + t, RoadMinZ, MatId.WallConcrete);
            Geo.Box("Boundary_West_LotB", g, BlockMinX, BlockMinX + t, 0f, h, RoadMaxZ, BlockMaxZ - t, MatId.WallConcrete);
            Geo.Box("Boundary_East_LotA", g, BlockMaxX - t, BlockMaxX, 0f, h, BlockMinZ + t, RoadMinZ, MatId.WallConcrete);
            Geo.Box("Boundary_East_LotB", g, BlockMaxX - t, BlockMaxX, 0f, h, RoadMaxZ, BlockMaxZ - t, MatId.WallConcrete);
            Geo.Box("Boundary_West_RoadBarrier", g, BlockMinX, BlockMinX + t, 0f, r, RoadMinZ, RoadMaxZ, MatId.WallConcrete);
            Geo.Box("Boundary_East_RoadBarrier", g, BlockMaxX - t, BlockMaxX, 0f, r, RoadMinZ, RoadMaxZ, MatId.WallConcrete);
        }

        // =========================================================================================
        //  ZONE_MOTEL  (north EAST half; 8 rooms; Room 1 = player's room at the west end)
        // =========================================================================================
        static float MotelRoomCenterX(int room) { return MotelMinX + (room - 0.5f) * MotelRoomWidth; }

        static void BuildMotel(Transform root)
        {
            Transform z = Geo.Group("Zone_Motel", root);
            float x0 = MotelMinX, x1 = MotelMaxX, z0 = MotelMinZ, z1 = MotelMaxZ;
            const float wt = 0.2f;

            Geo.Box("Motel_Floor", z, x0 - 0.2f, x1 + 0.2f, -0.05f, SlabTop, z0 - 0.2f, z1 + 0.2f, MatId.Sidewalk);

            float doorCx = MotelRoomCenterX(MotelPlayerRoom); // 72.5
            float dL = doorCx - MotelDoorWidth * 0.5f;        // 72.0
            float dR = doorCx + MotelDoorWidth * 0.5f;        // 73.0
            Geo.Box("Motel_Wall_Front_L", z, x0, dL, SlabTop, MotelWallTop, z0, z0 + wt, MatId.WallPrimary);
            Geo.Box("Motel_Wall_Front_R", z, dR, x1, SlabTop, MotelWallTop, z0, z0 + wt, MatId.WallPrimary);
            Geo.Box("Motel_Wall_Front_Lintel", z, dL, dR, MotelDoorTop, MotelWallTop, z0, z0 + wt, MatId.WallPrimary);
            Geo.Box("Motel_Wall_Back", z, x0, x1, SlabTop, MotelWallTop, z1 - wt, z1, MatId.WallPrimary);
            Geo.Box("Motel_Wall_West", z, x0, x0 + wt, SlabTop, MotelWallTop, z0 + wt, z1 - wt, MatId.WallPrimary);
            Geo.Box("Motel_Wall_East", z, x1 - wt, x1, SlabTop, MotelWallTop, z0 + wt, z1 - wt, MatId.WallPrimary);

            // Partitions at X = 75, 80, 85, 90, 95, 100, 105.
            for (int i = 1; i < MotelRoomCount; i++)
            {
                float px = x0 + i * MotelRoomWidth;
                Geo.Box("Motel_Partition_" + i, z, px - 0.1f, px + 0.1f, SlabTop, MotelWallTop, z0 + wt, z1 - wt, MatId.WallPrimary);
            }

            Geo.Box("Motel_Roof", z, x0 - 0.2f, x1 + 0.2f, MotelWallTop, MotelRoofTop, z0 - 0.4f, z1 + 0.2f, MatId.WallConcrete);

            // Coarser dressing: closed door props on rooms 3, 5, 7; window panes on rooms 1, 3, 5, 7.
            float[] closedRooms = { 3f, 5f, 7f };
            for (int i = 0; i < closedRooms.Length; i++)
            {
                float c = MotelRoomCenterX((int)closedRooms[i]);
                Geo.Box("Motel_Door_Room" + (int)closedRooms[i], z, c - 0.45f, c + 0.45f, SlabTop, SlabTop + 2.05f, z0 - 0.04f, z0 + 0.02f, MatId.TrimDark, false);
            }
            float[] windowRooms = { 1f, 3f, 5f, 7f };
            for (int i = 0; i < windowRooms.Length; i++)
            {
                float c = MotelRoomCenterX((int)windowRooms[i]);
                Geo.Box("Motel_Window_Room" + (int)windowRooms[i], z, c + 0.9f, c + 2.1f, 1.20f, 2.20f, z0 - 0.02f, z0 + 0.02f, MatId.GlassDark, false);
            }

            // ---- Room 1 (X 70.2..74.9, Z 50.2..55.8): bed against the east partition, dresser + TV on the west wall ----
            Geo.Box("Motel_Bed_Base", z, 73.65f, 74.75f, SlabTop, 0.50f, 53.3f, 55.5f, MatId.WoodDark);
            Geo.Box("Motel_Bed_Mattress", z, 73.68f, 74.72f, 0.50f, 0.62f, 53.33f, 55.47f, MatId.WallPrimary);
            Geo.Box("Motel_Bed_Pillow", z, 73.90f, 74.50f, 0.62f, 0.72f, 54.9f, 55.35f, MatId.Sidewalk, false);
            Geo.Box("Motel_Nightstand", z, 74.1f, 74.7f, SlabTop, 0.62f, 52.5f, 53.1f, MatId.WoodDark);
            Geo.Box("Motel_Dresser", z, 70.25f, 70.95f, SlabTop, 1.00f, 51.8f, 53.6f, MatId.WoodDark);
            Geo.Box("Motel_TV", z, 70.35f, 70.85f, 1.00f, 1.48f, 52.15f, 52.95f, MatId.TrimDark, false);

            // ---- Covered walkway (slab 47.4..50, canopy 2.70..2.85, 4 posts, 2 glow fixtures) ----
            Geo.Box("Motel_Walkway_Slab", z, x0, x1, -0.05f, SlabTop, MotelWalkwayMinZ, z0, MatId.Sidewalk);
            Geo.Box("Motel_Walkway_Canopy", z, x0, x1, MotelCanopyBottom, MotelCanopyTop, MotelWalkwayMinZ - 0.1f, z0, MatId.WallConcrete);
            float[] postX = { 70.3f, 83.5f, 96.5f, 109.7f };
            for (int i = 0; i < postX.Length; i++)
                Geo.Box("Motel_Walkway_Post_" + (i + 1), z, postX[i] - 0.075f, postX[i] + 0.075f, SlabTop, MotelCanopyBottom, MotelWalkwayMinZ + 0.05f, MotelWalkwayMinZ + 0.2f, MatId.TrimDark);
            Geo.Box("Motel_WalkwayLight_A", z, 81.8f, 82.2f, 2.62f, MotelCanopyBottom, 48.7f, 48.9f, MatId.GlowWarm, false);
            Geo.Box("Motel_WalkwayLight_B", z, 107.3f, 107.7f, 2.62f, MotelCanopyBottom, 48.7f, 48.9f, MatId.GlowWarm, false);

            // Dressing against the walkway wall: vending machine (room 2) and ice box (room 5).
            Geo.Box("Motel_Vending", z, 75.6f, 76.5f, SlabTop, 1.95f, 49.2f, z0, MatId.AccentB);
            Geo.Box("Motel_Ice", z, 90.6f, 91.5f, SlabTop, 1.25f, 49.2f, z0, MatId.WallConcrete);

            // ---- Parking court 38..47.4, 3 wheel stops, one parked car (X 94.2..95.8) ----
            Geo.Box("Motel_ParkingCourt", z, x0, x1, 0f, 0.02f, MotelCourtMinZ, MotelWalkwayMinZ, MatId.Asphalt, false);
            float[] stopX = { 74f, 88f, 102f };
            for (int i = 0; i < stopX.Length; i++)
                Geo.Box("Motel_WheelStop_" + (i + 1), z, stopX[i] - 0.8f, stopX[i] + 0.8f, 0.02f, 0.17f, 45.6f, 45.75f, MatId.WallConcrete, false);
            Geo.Box("Motel_ParkedCar_Body", z, 94.2f, 95.8f, 0.18f, 0.95f, 41.4f, 45.6f, MatId.AccentB);
            Geo.Box("Motel_ParkedCar_Cabin", z, 94.3f, 95.7f, 0.95f, 1.55f, 42.6f, 44.2f, MatId.AccentB);
        }

        // =========================================================================================
        //  ZONE_HARDWARESTORE  (south middle, X 38..62; door X 48.75..51.25; counter X 45..55)
        // =========================================================================================
        static void BuildHardwareStore(Transform root)
        {
            Transform z = Geo.Group("Zone_HardwareStore", root);
            float x0 = HardwareMinX, x1 = HardwareMaxX, z0 = HardwareMinZ, z1 = HardwareMaxZ;
            const float wt = 0.25f;

            Geo.Box("Hardware_Floor", z, x0 - 0.2f, x1 + 0.2f, -0.05f, SlabTop, z0 - 0.2f, z1 + 0.2f, MatId.Sidewalk);

            float dL = HardwareDoorMinX, dR = HardwareDoorMaxX;
            Geo.Box("Hardware_Wall_Front_L", z, x0, dL, SlabTop, HardwareWallTop, z1 - wt, z1, MatId.WallPrimary);
            Geo.Box("Hardware_Wall_Front_R", z, dR, x1, SlabTop, HardwareWallTop, z1 - wt, z1, MatId.WallPrimary);
            Geo.Box("Hardware_Wall_Front_Lintel", z, dL, dR, HardwareDoorTop, HardwareWallTop, z1 - wt, z1, MatId.WallPrimary);
            Geo.Box("Hardware_Wall_Back", z, x0, x1, SlabTop, HardwareWallTop, z0, z0 + wt, MatId.WallPrimary);
            Geo.Box("Hardware_Wall_West", z, x0, x0 + wt, SlabTop, HardwareWallTop, z0 + wt, z1 - wt, MatId.WallPrimary);
            Geo.Box("Hardware_Wall_East", z, x1 - wt, x1, SlabTop, HardwareWallTop, z0 + wt, z1 - wt, MatId.WallPrimary);
            Geo.Box("Hardware_Roof", z, x0 - 0.2f, x1 + 0.2f, HardwareWallTop, HardwareRoofTop, z0 - 0.2f, z1 + 0.2f, MatId.WallConcrete);

            // Double door lying open flat on the outside face; two false window panes (coarser than Ashford's four).
            Geo.Box("Hardware_DoorLeaf_L", z, 47.5f, 48.7f, SlabTop, HardwareDoorTop, z1, z1 + 0.06f, MatId.TrimDark, false);
            Geo.Box("Hardware_DoorLeaf_R", z, dR + 0.05f, 52.5f, SlabTop, HardwareDoorTop, z1, z1 + 0.06f, MatId.TrimDark, false);
            float[] winX = { 40.4f, 53.6f };
            for (int i = 0; i < winX.Length; i++)
                Geo.Box("Hardware_Window_" + (i + 1), z, winX[i], winX[i] + 3.2f, 1.10f, 2.90f, z1 - wt - 0.02f, z1 - wt + 0.02f, MatId.GlassDark, false);

            // Buy counter (X 45..55) with the register prop west of the X = 50 ray line.
            Geo.Box("Hardware_Counter_Prop", z, HardwareCounterMinX, HardwareCounterMaxX, SlabTop, 1.15f, HardwareCounterMinZ, HardwareCounterMaxZ, MatId.WoodDark);
            Geo.Box("Hardware_Counter_Top", z, HardwareCounterMinX - 0.1f, HardwareCounterMaxX + 0.1f, 1.15f, 1.22f, HardwareCounterMinZ - 0.05f, HardwareCounterMaxZ + 0.05f, MatId.TrimDark);
            Geo.Box("Hardware_Register_Prop", z, 46.2f, 46.9f, 1.22f, 1.52f, 10.3f, 10.7f, MatId.TrimDark, false);

            // Back-wall shelves: 3 bays; gap X 48..52 keeps the shopkeeper point at X 50 clear.
            float[] shelfX = { 39.2f, 44.0f, 52.0f };
            for (int i = 0; i < shelfX.Length; i++)
                Geo.Box("Hardware_BackShelf_" + (i + 1), z, shelfX[i], shelfX[i] + 4.0f, SlabTop, 2.30f, 4.35f, 4.95f, MatId.WoodDark);

            // Two ingredient barrels along the east wall (coarser than Ashford's five.
            Geo.Cyl("Hardware_IngredientBarrel_1", z, 61.15f, SlabTop, 14.4f, 0.32f, 0.90f, MatId.MetalRust);
            Geo.Cyl("Hardware_IngredientBarrel_2", z, 61.15f, SlabTop, 17.4f, 0.32f, 0.90f, MatId.WoodDark);

            // One customer-side display island.
            Geo.Box("Hardware_Display_1", z, 41.6f, 43.2f, SlabTop, 0.95f, 15.0f, 16.6f, MatId.WoodDark);
            Geo.Box("Hardware_Display_1_Item", z, 41.95f, 42.45f, 0.95f, 1.30f, 15.5f, 16.1f, MatId.MetalRust, false);

            // Sign board (AccentA = CityB_Accent_A teal) + 3 letter bars; one ceiling light tube.
            Geo.Box("Hardware_Sign_Prop", z, 44.0f, 56.0f, 3.70f, 4.70f, z1, z1 + 0.18f, MatId.AccentA);
            float[] letterX = { 45.3f, 48.3f, 52.3f };
            for (int i = 0; i < letterX.Length; i++)
                Geo.Box("Hardware_Sign_Letter_" + (i + 1), z, letterX[i], letterX[i] + 2.4f, 3.95f, 4.45f, z1 + 0.18f, z1 + 0.24f, MatId.TrimDark, false);
            Geo.Box("Hardware_LightTube_1", z, 46f, 54f, 4.95f, 5.05f, 16.9f, 17.1f, MatId.GlowWarm, false);
        }

        // =========================================================================================
        //  ZONE_ALLEYSTILL  (X 34..38 between the storefront and the Hardware Store; still at X 37.2)
        // =========================================================================================
        static void BuildAlleyStill(Transform root)
        {
            Transform z = Geo.Group("Zone_AlleyStill", root);

            Geo.Box("Alley_Floor", z, AlleyMinX, AlleyMaxX, -0.05f, SlabTop, AlleyMinZ - 0.2f, AlleyMaxZ, MatId.Sidewalk);
            Geo.Box("Alley_Wall_End", z, AlleyMinX, AlleyMaxX, SlabTop, AlleyEndWallTop, AlleyMinZ - 0.3f, AlleyMinZ, MatId.WallConcrete);

            // ---- Still prop against the Hardware Store west wall (X = 38) ----
            Geo.Group("Still_Prop", z).position = new Vector3(37.2f, SlabTop, 12.0f);
            Transform still = z.Find("Still_Prop");
            Geo.Box("Still_Base", still, 36.8f, 37.6f, SlabTop, 0.55f, 11.6f, 12.4f, MatId.WallConcrete);
            Geo.Cyl("Still_Pot", still, 37.2f, 0.55f, 12.0f, 0.32f, 0.80f, MatId.MetalRust);
            Geo.Cyl("Still_Neck", still, 37.2f, 1.35f, 12.0f, 0.08f, 0.45f, MatId.MetalRust, false);
            Geo.Box("Still_Worm_1", still, 37.10f, 37.30f, 1.72f, 1.84f, 11.55f, 11.75f, MatId.MetalRust, false);
            Geo.Box("Still_Worm_2", still, 37.10f, 37.30f, 1.60f, 1.72f, 11.35f, 11.55f, MatId.MetalRust, false);
            Geo.Cyl("Still_Condenser", still, 37.2f, 0.55f, 10.9f, 0.22f, 0.90f, MatId.MetalRust);
            Geo.Box("Still_Crate", still, 36.75f, 37.65f, SlabTop, 0.62f, 12.65f, 13.25f, MatId.WoodDark);

            // Workbench along the storefront's east wall (X = 34) with two jars; 2.05 m walking lane.
            Geo.Box("Alley_WorkBench", z, 34.15f, 34.75f, SlabTop, 0.90f, 10.4f, 13.2f, MatId.WoodDark);
            Geo.Box("Alley_Jar_1", z, 34.34f, 34.56f, 0.90f, 1.12f, 10.60f, 10.82f, MatId.GlassDark, false);
            Geo.Box("Alley_Jar_2", z, 34.34f, 34.56f, 0.90f, 1.12f, 11.10f, 11.32f, MatId.AccentA, false);

            // Dumpster near the street mouth (2.55 m clear to the Hardware Store wall).
            Geo.Box("Alley_Dumpster", z, 34.15f, 35.45f, SlabTop, 1.35f, 19.0f, 20.1f, MatId.MetalRust);
            Geo.Box("Alley_Dumpster_Lid", z, 34.15f, 35.45f, 1.35f, 1.43f, 19.0f, 20.1f, MatId.TrimDark);

            // One faded poster straddling the storefront's east wall face (X = 34).
            Geo.Box("Alley_Poster_A", z, 33.98f, 34.02f, 1.40f, 2.40f, 14.8f, 16.0f, MatId.AccentA, false);

            // Teal neon tube on an arm from the Hardware Store wall (City B's alley light colour).
            Geo.Box("Alley_BulbArm", z, 37.7f, 38.0f, 3.00f, 3.10f, 11.85f, 12.15f, MatId.TrimDark, false);
            Geo.Box("Alley_Bulb", z, 37.45f, 37.65f, 2.82f, 2.98f, 11.90f, 12.10f, MatId.GlowWarm, false);
        }

        // =========================================================================================
        //  ZONE_BAR  (City B's dive bar "The Blue Lantern", X 66..90; anchors keep the Spur_* names)
        // =========================================================================================
        static void BuildBar(Transform root)
        {
            Transform z = Geo.Group("Zone_Bar", root);
            float x0 = BarMinX, x1 = BarMaxX, z0 = BarMinZ, z1 = BarMaxZ;
            const float wt = 0.25f;

            Geo.Box("Bar_Floor", z, x0 - 0.2f, x1 + 0.2f, -0.05f, SlabTop, z0 - 0.2f, z1 + 0.2f, MatId.Sidewalk);

            // Front (north) face at Z = 22: door X 67.0..68.1 at the west end.
            Geo.Box("Bar_Wall_Front_L", z, x0, BarDoorMinX, SlabTop, BarWallTop, z1 - wt, z1, MatId.WallSecondary);
            Geo.Box("Bar_Wall_Front_R", z, BarDoorMaxX, x1, SlabTop, BarWallTop, z1 - wt, z1, MatId.WallSecondary);
            Geo.Box("Bar_Wall_Front_Lintel", z, BarDoorMinX, BarDoorMaxX, BarDoorTop, BarWallTop, z1 - wt, z1, MatId.WallSecondary);
            Geo.Box("Bar_Wall_Back", z, x0, x1, SlabTop, BarWallTop, z0, z0 + wt, MatId.WallSecondary);
            Geo.Box("Bar_Wall_West", z, x0, x0 + wt, SlabTop, BarWallTop, z0 + wt, z1 - wt, MatId.WallSecondary);
            Geo.Box("Bar_Wall_East", z, x1 - wt, x1, SlabTop, BarWallTop, z0 + wt, z1 - wt, MatId.WallSecondary);
            Geo.Box("Bar_Roof", z, x0 - 0.2f, x1 + 0.2f, BarWallTop, BarRoofTop, z0 - 0.2f, z1 + 0.2f, MatId.WallConcrete);

            // Back-room partition at Z 10.9..11.1 with the 1.5 m opening X 67.0..68.5 directly opposite the street door.
            Geo.Box("Bar_Wall_Partition_L", z, x0 + wt, BarBackDoorMinX, SlabTop, BarWallTop, BarPartitionMinZ, BarPartitionMaxZ, MatId.WallSecondary);
            Geo.Box("Bar_Wall_Partition_R", z, BarBackDoorMaxX, x1 - wt, SlabTop, BarWallTop, BarPartitionMinZ, BarPartitionMaxZ, MatId.WallSecondary);
            Geo.Box("Bar_Wall_Partition_Lintel", z, BarBackDoorMinX, BarBackDoorMaxX, BarBackDoorTop, BarWallTop, BarPartitionMinZ, BarPartitionMaxZ, MatId.WallSecondary);

            Geo.Box("Bar_DoorLeaf", z, BarDoorMaxX, BarDoorMaxX + 1.05f, SlabTop, BarDoorTop - 0.05f, z1, z1 + 0.06f, MatId.WoodDark, false);
            Geo.Box("Bar_Window_1", z, 74.0f, 76.4f, 1.15f, 2.55f, z1 - wt - 0.02f, z1 - wt + 0.02f, MatId.GlassDark, false);
            Geo.Box("Bar_Window_2", z, 84.0f, 86.4f, 1.15f, 2.55f, z1 - wt - 0.02f, z1 - wt + 0.02f, MatId.GlassDark, false);

            // ---- Sign above the door: coral board (AccentB), neon face (SignNeon = CityB_Sign_Neon), 3 dark letter bars ----
            Geo.Box("Bar_Sign_Prop", z, 66.5f, 73.0f, 3.05f, 4.05f, z1, z1 + 0.16f, MatId.AccentB);
            Geo.Box("Bar_Sign_Neon", z, 67.0f, 72.5f, 3.30f, 3.80f, z1 + 0.16f, z1 + 0.22f, MatId.SignNeon, false);
            Geo.Box("Bar_Sign_Letter_1", z, 67.6f, 68.9f, 3.42f, 3.68f, z1 + 0.22f, z1 + 0.27f, MatId.TrimDark, false);
            Geo.Box("Bar_Sign_Letter_2", z, 69.3f, 71.2f, 3.42f, 3.68f, z1 + 0.22f, z1 + 0.27f, MatId.TrimDark, false);
            Geo.Box("Bar_Sign_Letter_3", z, 71.6f, 72.1f, 3.42f, 3.68f, z1 + 0.22f, z1 + 0.27f, MatId.TrimDark, false);

            // ---- Bar room (Z 11.1..21.75): counter X 74..86, back bar X 70.5..86.5, till at X 82.8..83.6 ----
            Geo.Box("Bar_Counter_Prop", z, BarCounterMinX, BarCounterMaxX, SlabTop, 1.20f, BarCounterMinZ, BarCounterMaxZ, MatId.WoodDark);
            Geo.Box("Bar_Counter_Top", z, BarCounterMinX - 0.1f, BarCounterMaxX + 0.1f, 1.20f, BarCounterTop, BarCounterMinZ - 0.1f, BarCounterMaxZ + 0.1f, MatId.AccentA);
            Geo.Box("Bar_Till_Prop", z, 82.8f, 83.6f, BarCounterTop, 1.56f, 14.3f, 14.8f, MatId.TrimDark, false);

            Geo.Box("Bar_BackBar_Cabinet", z, 70.5f, 86.5f, SlabTop, 1.00f, BarPartitionMaxZ, BarPartitionMaxZ + 0.65f, MatId.WoodDark);
            Geo.Box("Bar_BackBar_Shelf_1", z, 70.5f, 86.5f, 1.50f, 1.56f, BarPartitionMaxZ, BarPartitionMaxZ + 0.25f, MatId.WoodDark);
            Geo.Box("Bar_BackBar_Shelf_2", z, 70.5f, 86.5f, 1.95f, 2.01f, BarPartitionMaxZ, BarPartitionMaxZ + 0.25f, MatId.WoodDark);

            // 3 stools; X 81.4..84.6 stays clear for the player at the sale counter (83.0, 16.3).
            float[] stoolX = { 75.4f, 77.4f, 79.4f };
            for (int i = 0; i < stoolX.Length; i++)
                Geo.Cyl("Bar_Stool_" + (i + 1), z, stoolX[i], SlabTop, 15.45f, 0.18f, 0.80f, MatId.TrimDark);

            // 2 tables with 2 chairs each, both clear of the door -> sale counter line.
            float[] tableX = { 70.5f, 87.5f };
            for (int i = 0; i < tableX.Length; i++)
            {
                string n = "Bar_Table_" + (i + 1);
                Geo.Cyl(n + "_Top", z, tableX[i], 0.82f, 19.4f, 0.45f, 0.05f, MatId.WoodDark);
                Geo.Cyl(n + "_Post", z, tableX[i], SlabTop, 19.4f, 0.06f, 0.72f, MatId.TrimDark, false);
                Geo.Box(n + "_ChairA", z, tableX[i] - 1.01f, tableX[i] - 0.59f, SlabTop, 0.55f, 19.19f, 19.61f, MatId.WoodDark);
                Geo.Box(n + "_ChairB", z, tableX[i] + 0.59f, tableX[i] + 1.01f, SlabTop, 0.55f, 19.19f, 19.61f, MatId.WoodDark);
            }

            // Jukebox against the east wall (glow panel on its west face).
            Geo.Box("Bar_Jukebox", z, 88.95f, 89.75f, SlabTop, 1.65f, 19.6f, 20.3f, MatId.AccentB);
            Geo.Box("Bar_Jukebox_Glow", z, 88.92f, 88.95f, 1.25f, 1.55f, 19.72f, 20.18f, MatId.SignNeon, false);

            Geo.Box("Bar_LightFixture_Room", z, 75f, 81f, 4.20f, 4.28f, 17.0f, 17.2f, MatId.GlowWarm, false);
            Geo.Box("Bar_LightFixture_Back", z, 74f, 78f, 4.20f, 4.28f, 6.0f, 6.2f, MatId.GlowWarm, false);

            // ---- Back room (Z 2.25..10.9): crate X 76..77, stacks, one shelf on the back wall ----
            Geo.Box("Bar_Crate_Prop", z, 76.0f, 77.0f, SlabTop, 0.90f, 5.0f, 6.0f, MatId.WoodDark);
            Geo.Box("Bar_Crate_Stack_A", z, 74.5f, 75.5f, SlabTop, 0.90f, 5.1f, 6.1f, MatId.WoodDark);
            Geo.Box("Bar_Crate_Stack_B", z, 74.6f, 75.4f, 0.90f, 1.55f, 5.2f, 6.0f, MatId.WoodDark);
            Geo.Box("Bar_BackShelf_1", z, 84.0f, 88.0f, SlabTop, 2.20f, 2.35f, 2.95f, MatId.WoodDark);
        }

        // =========================================================================================
        //  ZONE_STOREFRONT  (south WEST, X 6..34; dressed, non-enterable facade)
        // =========================================================================================
        static void BuildStorefront(Transform root)
        {
            Transform z = Geo.Group("Zone_Storefront", root);

            Geo.Box("Storefront_Floor", z, StorefrontMinX - 0.2f, StorefrontMaxX + 0.2f, -0.05f, SlabTop, StorefrontMinZ - 0.2f, StorefrontMaxZ + 0.2f, MatId.Sidewalk);
            Geo.Box("Storefront_Body", z, StorefrontMinX, StorefrontMaxX, SlabTop, StorefrontBodyTop, StorefrontMinZ, StorefrontMaxZ, MatId.WallConcrete);
            Geo.Box("Storefront_Parapet", z, StorefrontMinX - 0.1f, StorefrontMaxX + 0.1f, StorefrontBodyTop, StorefrontParapetTop, StorefrontMaxZ - 0.15f, StorefrontMaxZ + 0.15f, MatId.WallConcrete);

            float[] bayX = { 10f, 17.5f, 25f };
            for (int i = 0; i < bayX.Length; i++)
            {
                float a = bayX[i], b = a + 5f;
                Geo.Box("Storefront_BayDoor_" + (i + 1), z, a, b, SlabTop, 3.70f, StorefrontMaxZ - 0.06f, StorefrontMaxZ + 0.04f, MatId.GlassDark, false);
                Geo.Box("Storefront_BayLintel_" + (i + 1), z, a - 0.25f, b + 0.25f, 3.70f, 4.00f, StorefrontMaxZ - 0.08f, StorefrontMaxZ + 0.08f, MatId.AccentB, false);
            }
            Geo.Box("Storefront_OfficeWindow", z, 7.0f, 8.6f, 1.10f, 2.60f, StorefrontMaxZ - 0.05f, StorefrontMaxZ + 0.05f, MatId.GlassDark, false);
            Geo.Box("Storefront_ServiceDoor", z, 31.4f, 32.5f, SlabTop, 2.20f, StorefrontMaxZ - 0.06f, StorefrontMaxZ + 0.04f, MatId.WoodDark, false);

            Geo.Box("Storefront_SignTower", z, 19f, 31f, 5.20f, StorefrontTowerTop, 21.6f, 22.35f, MatId.AccentB);
            Geo.Box("Storefront_SignFace", z, 19.8f, 30.2f, 5.70f, 7.90f, 22.35f, 22.41f, MatId.SignNeon, false);
            float[] letterX = { 20.6f, 23.4f, 27.4f };
            float[] letterW = { 2.0f, 3.2f, 2.0f };
            for (int i = 0; i < letterX.Length; i++)
                Geo.Box("Storefront_SignLetter_" + (i + 1), z, letterX[i], letterX[i] + letterW[i], 6.45f, 7.15f, 22.41f, 22.47f, MatId.TrimDark, false);

            Geo.Box("Storefront_ChangeMachine", z, 6.3f, 6.95f, SlabTop, 1.70f, StorefrontMaxZ, StorefrontMaxZ + 0.35f, MatId.AccentB);
            Geo.Box("Storefront_ChangeMachine_Glow", z, 6.36f, 6.89f, 1.15f, 1.45f, StorefrontMaxZ + 0.35f, StorefrontMaxZ + 0.38f, MatId.SignNeon, false);
            Geo.Cyl("Storefront_Bollard_1", z, 9.0f, SlabTop, 22.75f, 0.10f, 1.30f, MatId.TrimDark);
            Geo.Cyl("Storefront_Bollard_2", z, 33.0f, SlabTop, 22.75f, 0.10f, 1.30f, MatId.TrimDark);
        }

        // =========================================================================================
        //  ZONE_DRESSING  (pumpjack SE, water tower NW, billboard, trash cans)
        // =========================================================================================
        static void BuildDressing(Transform root)
        {
            Transform z = Geo.Group("Zone_Dressing", root);

            // ---- Pumpjack silhouette, SE lot around (104, 10) ----
            Geo.Group("Pumpjack_Prop", z).position = new Vector3(104f, 0f, 10f);
            Transform pj = z.Find("Pumpjack_Prop");
            Geo.Box("Pumpjack_Skid", pj, 101.6f, 106.4f, 0f, 0.45f, 8.6f, 11.4f, MatId.MetalRust);
            Geo.Box("Pumpjack_Frame_L", pj, 103.4f, 103.9f, 0.45f, 5.00f, 9.4f, 10.6f, MatId.MetalRust);
            Geo.Box("Pumpjack_Frame_R", pj, 105.2f, 105.7f, 0.45f, 5.00f, 9.4f, 10.6f, MatId.MetalRust);
            Geo.Box("Pumpjack_Saddle", pj, 103.4f, 105.7f, 5.00f, 5.45f, 9.4f, 10.6f, MatId.MetalRust);
            Geo.BoxRot("Pumpjack_Beam", pj, new Vector3(104.5f, 5.62f, 10f), new Vector3(7.2f, 0.35f, 0.40f), new Vector3(0f, 0f, 7f), MatId.TrimDark);
            Geo.Box("Pumpjack_HorseHead", pj, 100.62f, 101.17f, 4.65f, 5.95f, 9.8f, 10.2f, MatId.TrimDark);
            Geo.Box("Pumpjack_Counterweight", pj, 107.5f, 108.4f, 5.50f, 6.60f, 9.65f, 10.35f, MatId.MetalRust);
            Geo.Box("Pumpjack_Wellhead", pj, 100.7f, 101.3f, 0f, 1.10f, 9.7f, 10.3f, MatId.MetalRust);

            // ---- Water tower, NW dust lot around (16, 51) ----
            Geo.Group("WaterTower_Prop", z).position = new Vector3(16f, 0f, 51f);
            Transform wt = z.Find("WaterTower_Prop");
            float[] legX = { 14.1f, 17.9f };
            float[] legZ = { 49.1f, 52.9f };
            int leg = 0;
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                    Geo.Box("WaterTower_Leg_" + (++leg), wt, legX[i] - 0.15f, legX[i] + 0.15f, 0f, 9.0f, legZ[j] - 0.15f, legZ[j] + 0.15f, MatId.TrimDark);
            Geo.Cyl("WaterTower_Tank", wt, 16f, 9.0f, 51f, 3.0f, 3.6f, MatId.MetalRust);
            Geo.Cyl("WaterTower_Cap", wt, 16f, 12.6f, 51f, 3.1f, 0.25f, MatId.TrimDark, false);

            // ---- Billboard facing the street, NW dust lot around (44, 46) ----
            Geo.Group("Billboard_Prop", z).position = new Vector3(44f, 0f, 46f);
            Transform bb = z.Find("Billboard_Prop");
            Geo.Box("Billboard_Post_L", bb, 39.4f, 39.6f, 0f, 4.2f, 45.9f, 46.1f, MatId.TrimDark);
            Geo.Box("Billboard_Post_R", bb, 48.4f, 48.6f, 0f, 4.2f, 45.9f, 46.1f, MatId.TrimDark);
            Geo.Box("Billboard_Board", bb, 38.5f, 49.5f, 4.2f, 7.4f, 45.9f, 46.1f, MatId.AccentA);
            Geo.Box("Billboard_Stripe_1", bb, 40.0f, 48.0f, 5.60f, 6.10f, 45.85f, 45.90f, MatId.TrimDark, false);

            // ---- Trash cans on the sidewalks ----
            Geo.Cyl("Dressing_TrashCan_1", z, 40.0f, SlabTop, 23.3f, 0.25f, 0.90f, MatId.MetalRust);
            Geo.Cyl("Dressing_TrashCan_2", z, 64.0f, SlabTop, 36.7f, 0.25f, 0.90f, MatId.MetalRust);
        }

        // =========================================================================================
        //  ANCHORS - the same 13 names as City_Ashford, plain named empties
        // =========================================================================================
        static void BuildAnchors(Transform root)
        {
            for (int i = 0; i < Anchors.Length; i++)
            {
                AnchorSpec a = Anchors[i];
                Geo.Empty(a.Name, root, new Vector3(a.X, a.Y, a.Z), a.Yaw);
            }
        }

        // =========================================================================================
        //  LIGHTING - neon-dusk preset: cool moon-fill, cool street lamps, warm bar, coral + teal neon
        // =========================================================================================
        static void BuildLighting(Transform root)
        {
            GameObject sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(MoonEulerX, MoonEulerY, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = GreyboxKit.ParseHex(MoonHex);
            sun.intensity = MoonIntensity;
            sun.shadows = LightShadows.Soft;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            RenderSettings.sun = sun;

            // Street lamps: cool white-blue, on (the neon-dusk preset is City B's default look).
            Transform lamps = Geo.Group("StreetLamps", root);
            AddStreetLamp(lamps, "StreetLamp_1", 10.0f, 23.45f, 1f);
            AddStreetLamp(lamps, "StreetLamp_2", 74.0f, 23.45f, 1f);
            AddStreetLamp(lamps, "StreetLamp_3", 30.0f, 36.55f, -1f);
            AddStreetLamp(lamps, "StreetLamp_4", 86.0f, 36.55f, -1f);

            Transform inside = Geo.Group("Interior", root);
            AddPointLight(inside, "Motel_WalkwayLight_1", 82.0f, 2.55f, 48.8f, WalkwayHex, 2.6f, 8f);
            AddPointLight(inside, "Motel_WalkwayLight_2", 107.5f, 2.55f, 48.8f, WalkwayHex, 2.6f, 8f);
            AddPointLight(inside, "Motel_RoomLight", 72.5f, 2.35f, 53.0f, RoomHex, 1.8f, 5.5f);
            AddPointLight(inside, "Hardware_Light_1", 50.0f, 4.60f, 16.5f, ShopHex, 3.0f, 12f);
            AddPointLight(inside, "Hardware_Light_2", 50.0f, 4.60f, 8.0f, ShopHex, 3.0f, 12f);
            AddPointLight(inside, "Bar_Light_Room", 78.0f, 3.90f, 17.6f, BarHex, 3.0f, 11f);
            AddPointLight(inside, "Bar_Light_Back", 76.0f, 3.90f, 6.8f, BackRoomHex, 2.2f, 8f);
            AddPointLight(inside, "Alley_Light", 37.45f, 2.75f, 12.0f, AlleyNeonHex, 2.6f, 8f);
            AddPointLight(inside, "Storefront_SignLight", 25.0f, 6.60f, 23.6f, SignSpillHex, 3.0f, 10f);
            AddPointLight(inside, "Bar_SignLight", 69.75f, 3.55f, 23.5f, SignSpillHex, 2.6f, 8f);

            // Dusk skybox reused from the Ashford builder (Sky_Dusk.mat; gradient created by PixelTextures.EnsureAll above).
            Material sky = AshfordGreyboxBuilder.GetSkyboxMaterial(true);
            if (sky != null) RenderSettings.skybox = sky;
            else Debug.LogWarning("[CityBGreyboxBuilder] Sky_Dusk.mat / Skybox/Panoramic unavailable; RenderSettings.skybox left unchanged (docs/art/palette.md sec. 4.3).");

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = GreyboxKit.ParseHex(AmbientSkyHex);
            RenderSettings.ambientEquatorColor = GreyboxKit.ParseHex(AmbientEquatorHex);
            RenderSettings.ambientGroundColor = GreyboxKit.ParseHex(AmbientGroundHex);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = GreyboxKit.ParseHex(FogHex);
            RenderSettings.fogDensity = FogDensity;
        }

        /// <summary>Pole + arm + head + lens up to 6 m, with a cool point light at the head. armDir: +1 = arm toward +Z, -1 = toward -Z.</summary>
        static void AddStreetLamp(Transform parent, string name, float x, float z, float armDir)
        {
            Transform g = Geo.Group(name, parent);
            Geo.Cyl("Pole", g, x, SlabTop, z, 0.09f, 5.90f, MatId.TrimDark); // 0.10 .. 6.00
            float armZ0 = armDir > 0f ? z - 0.08f : z - 1.4f + 0.08f;
            float armZ1 = armDir > 0f ? z + 1.4f + 0.08f : z + 0.08f;
            Geo.Box("Arm", g, x - 0.08f, x + 0.08f, 5.85f, 5.95f, armZ0, armZ1, MatId.TrimDark, false);
            float headZ0 = armDir > 0f ? z + 1.15f : z - 1.65f;
            float headZ1 = armDir > 0f ? z + 1.65f : z - 1.15f;
            Geo.Box("Head", g, x - 0.3f, x + 0.3f, 5.70f, 5.86f, headZ0, headZ1, MatId.TrimDark, false);
            float lensZ0 = armDir > 0f ? z + 1.23f : z - 1.57f;
            float lensZ1 = armDir > 0f ? z + 1.57f : z - 1.23f;
            Geo.Box("Lens", g, x - 0.22f, x + 0.22f, 5.66f, 5.70f, lensZ0, lensZ1, MatId.GlowWarm, false);
            AddPointLight(g, "Light", x, 5.55f, z + armDir * 1.4f, LampHex, LampIntensity, LampRange);
        }

        static Light AddPointLight(Transform parent, string name, float x, float y, float z, string hex, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, y, z);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = GreyboxKit.ParseHex(hex);
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Mixed;
            return l;
        }
    }
}
