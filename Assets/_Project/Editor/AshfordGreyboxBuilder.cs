// AshfordGreyboxBuilder.cs — UNDERLORD M1 greybox for City_Ashford (T-002).
// Look: plan.html v3.2 (detailed low-poly + dusk hero mood). The materials this builder emits are the T-009 greybox tier
// (URP Simple Lit, 128 px Point placeholder tiles) and stay valid under v3.2, where URP Lit is the default shader and
// painted 256/512 atlases replace the placeholder tiles at the art pass.
//
// Menu:  Underlord/Build Ashford Greybox                    (day lighting + day sky gradient)
//        Underlord/Build Ashford Greybox (Night Lighting)   (same geometry, DUSK / twilight preset + dusk sky gradient; the v3.2 hero mood)
//
// Builds the 120 x 60 m Ashford block from primitives, creates the named anchors and the lighting root,
// generates the PS1 pixel textures (PixelTextures -> Assets/_Project/Art/Textures/*.png), creates/refreshes the
// URP Simple Lit materials in Assets/_Project/Art/Materials, the Sky_Day / Sky_Dusk skybox materials, and saves
// Assets/_Project/Scenes/City_Ashford.unity with EditorSceneManager.
//
// The SPEC block below and the tables in docs/art/ashford-greybox.md and docs/art/palette.md are the same
// numbers. If you change one, change the other (both are plain-text checkable).
//
// Editor-only. Uses UnityEngine / UnityEditor / AssetDatabase only: no URP types, no AI Navigation,
// no TextMeshPro, no Input System and no project runtime scripts (the generator stops at geometry + anchors +
// lights + materials; SceneWiringBuilder attaches the runtime components — see ashford-greybox.md §7–§9).
// Ran for real in Unity 6000.7.1f1 on 2026-12-27 (City_Ashford.unity, 13 anchors, materials + textures).
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Underlord.EditorTools
{
    public static class AshfordGreyboxBuilder
    {
        public const string ScenePath = GreyboxKit.SceneFolder + "/City_Ashford.unity";

        // =========================================================================================
        //  SPEC — mirrors docs/art/ashford-greybox.md. Axes: X = east, Z = north, Y = up.
        //  Yaw: 0 = +Z (north), 90 = +X (east), 180 = -Z (south), 270 = -X (west).
        // =========================================================================================

        // ---- Block & Main Street -----------------------------------------------------------------
        public const float BlockMinX = 0f, BlockMaxX = 120f, BlockMinZ = 0f, BlockMaxZ = 60f;
        public const float SlabTop = 0.10f;                 // top of every sidewalk / floor slab
        public const float RoadMinZ = 24f, RoadMaxZ = 36f;  // Main Street asphalt (12 m wide)
        public const float SidewalkDepth = 2f;              // south 22..24, north 36..38
        public const float InteractRange = 3f;              // PlayerInteractor raycast (plan.html §07)
        public const float MinAnchorSpacing = 3f;           // kit rule, ashford-greybox.md §6

        // ---- Zone: Motel (north side, west) --------------------------------------------------------
        public const float MotelMinX = 4f, MotelMaxX = 44f, MotelMinZ = 50f, MotelMaxZ = 56f;
        public const float MotelRoomWidth = 5f;
        public const int MotelRoomCount = 8;
        public const int MotelPlayerRoom = 8;               // east-end room = the player's room
        public const float MotelDoorWidth = 1.0f, MotelDoorTop = 2.30f;
        public const float MotelWallTop = 3.30f, MotelRoofTop = 3.55f;
        public const float MotelWalkwayMinZ = 47.4f;        // covered walkway 47.4..50
        public const float MotelCanopyBottom = 2.70f, MotelCanopyTop = 2.85f;
        public const float MotelCourtMinZ = 38f;            // parking court 38..47.4

        // ---- Zone: Hardware Store (south side) -------------------------------------------------
        public const float HardwareMinX = 34f, HardwareMaxX = 58f, HardwareMinZ = 4f, HardwareMaxZ = 22f;
        public const float HardwareDoorMinX = 44.75f, HardwareDoorMaxX = 47.25f, HardwareDoorTop = 2.50f;
        public const float HardwareWallTop = 5.10f, HardwareRoofTop = 5.35f;
        public const float HardwareCounterMinX = 41f, HardwareCounterMaxX = 51f;
        public const float HardwareCounterMinZ = 10.2f, HardwareCounterMaxZ = 10.9f;

        // ---- Zone: Alley still (gap between the Spur and the Hardware Store) ---------------------
        public const float AlleyMinX = 30f, AlleyMaxX = 34f, AlleyMinZ = 6f, AlleyMaxZ = 22f;
        public const float AlleyEndWallTop = 3.40f;

        // ---- Zone: The Rusty Spur (south side, west) -------------------------------------------
        public const float SpurMinX = 6f, SpurMaxX = 30f, SpurMinZ = 2f, SpurMaxZ = 22f;
        public const float SpurDoorMinX = 26.6f, SpurDoorMaxX = 27.7f, SpurDoorTop = 2.30f;
        public const float SpurPartitionMinZ = 10.9f, SpurPartitionMaxZ = 11.1f;   // back-room wall
        public const float SpurBackDoorMinX = 24f, SpurBackDoorMaxX = 25.5f, SpurBackDoorTop = 2.30f; // east of the back bar, facing the crate
        public const float SpurWallTop = 4.30f, SpurRoofTop = 4.55f;
        public const float SpurCounterMinX = 10f, SpurCounterMaxX = 22f;
        public const float SpurCounterMinZ = 14.2f, SpurCounterMaxZ = 14.9f, SpurCounterTop = 1.28f;

        // ---- Zone: Car wash facade (south side, east; non-enterable) ---------------------------
        public const float CarWashMinX = 62f, CarWashMaxX = 90f, CarWashMinZ = 8f, CarWashMaxZ = 22f;
        public const float CarWashBodyTop = 5.60f, CarWashParapetTop = 6.30f, CarWashTowerTop = 8.40f;

        // ---- Boundary walls ------------------------------------------------------------------------
        public const float BoundaryHeight = 2.40f, BoundaryThickness = 0.30f, RoadBarrierHeight = 1.00f;

        // ---- Lighting (docs/art/palette.md sec. 4; hexes checked against the doc) ------------------
        // Day = gameplay day preset. Night = gameplay night preset, tuned to a DUSK / twilight hero mood:
        // deep purple ambient + amber horizon sky (PixelTextures Sky_Dusk_Gradient), cool violet fill light,
        // warm point lights stay. See palette.md sec. 4.3.
        public const string DaySunHex = "#FFF1D6", DaySkyHex = "#BFD6E8", DayEquatorHex = "#D9C7A8", DayGroundHex = "#6B5B47", DayFogHex = "#D9C7A8";
        public const string NightSunHex = "#8C86D8", NightSkyHex = "#3B2A6B", NightEquatorHex = "#7A3F62", NightGroundHex = "#2A1830", NightFogHex = "#4E2B57";
        public const string LampHex = "#FFC178", WalkwayHex = "#FFD2A0", RoomHex = "#FFD9A0", ShopHex = "#FFF0D8", BarHex = "#FFB878", BackRoomHex = "#FFC890", AlleyHex = "#FF9F4A", SignLightHex = "#FF8A2B";
        public const float DaySunIntensity = 1.4f, NightSunIntensity = 0.30f;
        public const float DaySunEulerX = 48f, DaySunEulerY = 30f, NightSunEulerX = 24f, NightSunEulerY = 150f;
        public const float DayFogDensity = 0.0040f, NightFogDensity = 0.0080f;
        public const float LampIntensity = 7.0f, LampRange = 16f;

        // ---- Anchors (ashford-greybox.md §7) ----------------------------------------------------
        public struct AnchorSpec
        {
            public readonly string Name;
            public readonly float X, Y, Z, Yaw;
            public AnchorSpec(string name, float x, float y, float z, float yaw) { Name = name; X = x; Y = y; Z = z; Yaw = yaw; }
        }

        public static readonly AnchorSpec[] Anchors =
        {
            new AnchorSpec("Motel_Spawn",         41.6f, 0.10f, 51.3f, 180f), // player start, Room 8, facing the door
            new AnchorSpec("Motel_Bed",           39.8f, 0.62f, 54.4f,   0f), // top of the mattress (y = 0.62) — save + sleep
            new AnchorSpec("Hardware_Counter",    46.0f, 0.10f, 12.1f, 180f), // standing spot, facing the shop counter
            new AnchorSpec("Hardware_NpcPoint",   46.0f, 0.10f,  9.5f,   0f), // shopkeeper feet, behind the counter
            new AnchorSpec("Alley_Still",         32.2f, 0.10f, 12.0f,  90f), // standing spot, facing the still
            new AnchorSpec("Spur_SaleCounter",    21.0f, 0.10f, 16.3f, 180f), // standing spot, facing the Spur bar till
            new AnchorSpec("Spur_BackRoomCrate",  24.5f, 0.10f,  7.0f, 180f), // standing spot 1.0 m north of the crate (Darlene output)
            new AnchorSpec("Spur_RustySpurDoor",  27.2f, 0.10f, 23.1f, 180f), // sidewalk, facing the Spur door
            new AnchorSpec("Spur_DarlenePoint",   14.3f, 0.10f,  8.6f,   0f), // Darlene feet, back room
            new AnchorSpec("Spur_RandyPoint",     17.0f, 0.10f, 13.4f,   0f), // Randy feet, behind the bar
            new AnchorSpec("Storefront_Marker",   76.0f, 0.10f, 23.4f, 180f), // sidewalk, facing the car-wash facade
            new AnchorSpec("Customer_Spawn_A",     8.0f, 0.10f, 37.0f,  90f), // extra: customers enter, north sidewalk west
            new AnchorSpec("Cop_Spawn_A",        112.0f, 0.10f, 37.0f, 270f), // extra: night cop enters, north sidewalk east
        };

        // =========================================================================================
        //  MENU
        // =========================================================================================
        [MenuItem("Underlord/Build Ashford Greybox", false, 100)]
        public static void BuildDay() { Build(false); }

        [MenuItem("Underlord/Build Ashford Greybox (Night Lighting)", false, 101)]
        public static void BuildNight() { Build(true); }

        public static void Build(bool night)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[AshfordGreyboxBuilder] Exit Play Mode before building the greybox.");
                return;
            }
            if (File.Exists(ScenePath))
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "Rebuild Ashford greybox?",
                    "This regenerates " + ScenePath + " from scratch.\n\nEvery generated object, anchor, light and any script attached to them in that scene is replaced. Continue?",
                    "Overwrite scene", "Cancel");
                if (!overwrite) return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GreyboxKit.EnsureFolders();
            PixelTextures.EnsureAll(); // 12 pixel textures (128 px, Point) + Sky_Dusk / Sky_Day gradients -> Art/Textures/*.png
            for (int i = 0; i < GreyboxKit.Materials.Length; i++) GreyboxKit.GetMaterial(GreyboxKit.Materials[i].Id); // create / refresh every .mat
            AssetDatabase.SaveAssets();

            Transform geometry = Geo.Group("Ashford_Geometry", null);
            Transform anchors = Geo.Group("Ashford_Anchors", null);
            Transform lighting = Geo.Group("Ashford_Lighting", null);

            BuildGround(geometry);
            BuildBoundary(geometry);
            BuildMotel(geometry);
            BuildHardwareStore(geometry);
            BuildAlleyStill(geometry);
            BuildRustySpur(geometry);
            BuildCarWash(geometry);
            BuildDressing(geometry);
            BuildAnchors(anchors);
            BuildLighting(lighting, night);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("[AshfordGreyboxBuilder] SaveScene failed for " + ScenePath);
                return;
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AshfordGreyboxBuilder] Built City_Ashford (" + (night ? "night" : "day") + " lighting), "
                      + Anchors.Length + " anchors, saved to " + ScenePath
                      + ". Manual steps next: docs/art/ashford-greybox.md §9.");
        }

        // =========================================================================================
        //  GROUND, ROAD, SIDEWALKS, BOUNDARY
        // =========================================================================================
        static void BuildGround(Transform root)
        {
            Transform g = Geo.Group("Ground", root);

            // Dust base, 4 m beyond the block so the edge never shows void. One collider for the whole ground plane.
            Geo.Box("Ground_Dust", g, BlockMinX - 4f, BlockMaxX + 4f, -0.5f, 0f, BlockMinZ - 4f, BlockMaxZ + 4f, MatId.GroundDirt);

            Geo.Box("Road_Asphalt", g, BlockMinX, BlockMaxX, 0f, 0.03f, RoadMinZ, RoadMaxZ, MatId.Asphalt, false);
            Geo.Box("Sidewalk_South", g, BlockMinX, BlockMaxX, 0f, SlabTop, RoadMinZ - SidewalkDepth, RoadMinZ, MatId.Sidewalk);
            Geo.Box("Sidewalk_North", g, BlockMinX, BlockMaxX, 0f, SlabTop, RoadMaxZ, RoadMaxZ + SidewalkDepth, MatId.Sidewalk);

            // Centre-line dashes: 2 m long, every 6 m, pale dust paint (no colliders).
            for (int i = 0; i < 20; i++)
            {
                float cx = 3f + i * 6f;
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
            // The road ends are closed by a 1 m concrete barrier, so the block is fully walkable and fully contained.
            Geo.Box("Boundary_West_RoadBarrier", g, BlockMinX, BlockMinX + t, 0f, r, RoadMinZ, RoadMaxZ, MatId.WallConcrete);
            Geo.Box("Boundary_East_RoadBarrier", g, BlockMaxX - t, BlockMaxX, 0f, r, RoadMinZ, RoadMaxZ, MatId.WallConcrete);
        }

        // =========================================================================================
        //  ZONE: MOTEL  (8 rooms, Room 8 = player's room; covered walkway; parking court)
        // =========================================================================================
        static float MotelRoomCenterX(int room) { return MotelMinX + (room - 0.5f) * MotelRoomWidth; }

        static void BuildMotel(Transform root)
        {
            Transform z = Geo.Group("Zone_Motel", root);
            float x0 = MotelMinX, x1 = MotelMaxX, z0 = MotelMinZ, z1 = MotelMaxZ;
            const float wt = 0.2f;

            Geo.Box("Motel_Floor", z, x0 - 0.2f, x1 + 0.2f, -0.05f, SlabTop, z0 - 0.2f, z1 + 0.2f, MatId.Sidewalk);

            // Walls. The front (south) wall carries the doorway of the player's room.
            float doorCx = MotelRoomCenterX(MotelPlayerRoom);            // 41.5
            float dL = doorCx - MotelDoorWidth * 0.5f;                   // 41.0
            float dR = doorCx + MotelDoorWidth * 0.5f;                   // 42.0
            Geo.Box("Motel_Wall_Front_L", z, x0, dL, SlabTop, MotelWallTop, z0, z0 + wt, MatId.WallPrimary);
            Geo.Box("Motel_Wall_Front_R", z, dR, x1, SlabTop, MotelWallTop, z0, z0 + wt, MatId.WallPrimary);
            Geo.Box("Motel_Wall_Front_Lintel", z, dL, dR, MotelDoorTop, MotelWallTop, z0, z0 + wt, MatId.WallPrimary);
            Geo.Box("Motel_Wall_Back", z, x0, x1, SlabTop, MotelWallTop, z1 - wt, z1, MatId.WallPrimary);
            Geo.Box("Motel_Wall_West", z, x0, x0 + wt, SlabTop, MotelWallTop, z0 + wt, z1 - wt, MatId.WallPrimary);
            Geo.Box("Motel_Wall_East", z, x1 - wt, x1, SlabTop, MotelWallTop, z0 + wt, z1 - wt, MatId.WallPrimary);

            // Partition walls between rooms: centred at X = 9, 14, 19, 24, 29, 34, 39 (0.2 thick).
            for (int i = 1; i < MotelRoomCount; i++)
            {
                float px = x0 + i * MotelRoomWidth;
                Geo.Box("Motel_Partition_" + i, z, px - 0.1f, px + 0.1f, SlabTop, MotelWallTop, z0 + wt, z1 - wt, MatId.WallPrimary);
            }

            // Roof slab with a 0.2 m eave south and 0.4 m over the walkway.
            Geo.Box("Motel_Roof", z, x0 - 0.2f, x1 + 0.2f, MotelWallTop, MotelRoofTop, z0 - 0.4f, z1 + 0.2f, MatId.WallConcrete);

            // Closed door leaves (rooms 1..7) and window panes (all rooms) straddling the front face Z = 50.
            for (int i = 1; i <= MotelRoomCount; i++)
            {
                float c = MotelRoomCenterX(i);
                if (i != MotelPlayerRoom)
                    Geo.Box("Motel_Door_Room" + i, z, c - 0.45f, c + 0.45f, SlabTop, SlabTop + 2.05f, z0 - 0.04f, z0 + 0.02f, MatId.TrimDark, false);
                Geo.Box("Motel_Window_Room" + i, z, c + 0.9f, c + 2.1f, 1.20f, 2.20f, z0 - 0.02f, z0 + 0.02f, MatId.GlassDark, false);
            }

            // ---- Room 8 interior (X 39.1..43.8, Z 50.2..55.8): bed, nightstand, lamp, dresser, TV, chair ----
            Geo.Box("Motel_Bed_Base", z, 39.25f, 40.35f, SlabTop, 0.50f, 53.3f, 55.5f, MatId.WoodDark);
            Geo.Box("Motel_Bed_Mattress", z, 39.28f, 40.32f, 0.50f, 0.62f, 53.33f, 55.47f, MatId.WallPrimary);
            Geo.Box("Motel_Bed_Pillow", z, 39.50f, 40.10f, 0.62f, 0.72f, 54.9f, 55.35f, MatId.Sidewalk, false);
            Geo.Box("Motel_Nightstand", z, 39.3f, 39.9f, SlabTop, 0.62f, 52.5f, 53.1f, MatId.WoodDark);
            Geo.Box("Motel_Lamp_Base", z, 39.5f, 39.7f, 0.62f, 0.92f, 52.7f, 52.9f, MatId.TrimDark, false);
            Geo.Box("Motel_Lamp_Shade", z, 39.42f, 39.78f, 0.92f, 1.18f, 52.62f, 52.98f, MatId.GlowWarm, false);
            Geo.Box("Motel_Dresser", z, 43.1f, 43.8f, SlabTop, 1.00f, 51.8f, 53.6f, MatId.WoodDark);
            Geo.Box("Motel_TV", z, 43.25f, 43.65f, 1.00f, 1.48f, 52.15f, 52.95f, MatId.TrimDark, false);
            Geo.Box("Motel_Chair", z, 42.6f, 43.05f, SlabTop, 0.55f, 51.5f, 51.95f, MatId.WoodDark);

            // ---- Covered walkway: slab 47.4..50, canopy 2.70..2.85, five posts, two glow fixtures ----
            Geo.Box("Motel_Walkway_Slab", z, x0, x1, -0.05f, SlabTop, MotelWalkwayMinZ, z0, MatId.Sidewalk);
            Geo.Box("Motel_Walkway_Canopy", z, x0, x1, MotelCanopyBottom, MotelCanopyTop, MotelWalkwayMinZ - 0.1f, z0, MatId.WallConcrete);
            float[] postX = { 4.3f, 14f, 24f, 34f, 43.7f };
            for (int i = 0; i < postX.Length; i++)
                Geo.Box("Motel_Walkway_Post_" + (i + 1), z, postX[i] - 0.075f, postX[i] + 0.075f, SlabTop, MotelCanopyBottom, MotelWalkwayMinZ + 0.05f, MotelWalkwayMinZ + 0.2f, MatId.TrimDark);
            Geo.Box("Motel_WalkwayLight_A", z, 15.8f, 16.2f, 2.62f, MotelCanopyBottom, 48.7f, 48.9f, MatId.GlowWarm, false);
            Geo.Box("Motel_WalkwayLight_B", z, 41.3f, 41.7f, 2.62f, MotelCanopyBottom, 48.7f, 48.9f, MatId.GlowWarm, false);

            // Dressing against the walkway wall: vending machine (rooms 2/3) and ice box (room 5).
            Geo.Box("Motel_Vending", z, 9.3f, 10.2f, SlabTop, 1.95f, 49.2f, z0, MatId.AccentB);
            Geo.Box("Motel_Vending_Panel", z, 9.38f, 10.12f, 1.05f, 1.85f, 49.16f, 49.2f, MatId.GlassDark, false);
            Geo.Box("Motel_Ice", z, 24.6f, 25.5f, SlabTop, 1.25f, 49.2f, z0, MatId.WallConcrete);

            // ---- Parking court 38..47.4 (asphalt apron), wheel stops, one rusted parked car ----
            Geo.Box("Motel_ParkingCourt", z, x0, x1, 0f, 0.02f, MotelCourtMinZ, MotelWalkwayMinZ, MatId.Asphalt, false);
            float[] stopX = { 8f, 15f, 22f, 36f };
            for (int i = 0; i < stopX.Length; i++)
                Geo.Box("Motel_WheelStop_" + (i + 1), z, stopX[i] - 0.8f, stopX[i] + 0.8f, 0.02f, 0.17f, 45.6f, 45.75f, MatId.WallConcrete, false);
            Geo.Box("Motel_ParkedCar_Body", z, 28.15f, 29.85f, 0.18f, 0.95f, 41.4f, 45.6f, MatId.AccentB);
            Geo.Box("Motel_ParkedCar_Cabin", z, 28.25f, 29.75f, 0.95f, 1.55f, 42.6f, 44.2f, MatId.AccentB);
        }

        // =========================================================================================
        //  ZONE: HARDWARE STORE  (buy counter, shopkeeper point, shelves, ingredient barrels)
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

            // Double door standing open flat against the outside face (decorative, no extra colliders).
            Geo.Box("Hardware_DoorLeaf_L", z, 43.5f, 44.7f, SlabTop, HardwareDoorTop, z1, z1 + 0.06f, MatId.TrimDark, false);
            Geo.Box("Hardware_DoorLeaf_R", z, dR + 0.05f, 48.5f, SlabTop, HardwareDoorTop, z1, z1 + 0.06f, MatId.TrimDark, false);

            // False window panes straddling the front face (Z = 21.75..22.0 -> panes at 21.73..21.77).
            float[] winX = { 36.4f, 40.2f, 48.6f, 52.6f };
            for (int i = 0; i < winX.Length; i++)
                Geo.Box("Hardware_Window_" + (i + 1), z, winX[i], winX[i] + 3.2f, 1.10f, 2.90f, z1 - wt - 0.02f, z1 - wt + 0.02f, MatId.GlassDark, false);

            // Buy counter (body + top slab) with the register prop on the west side.
            Geo.Box("Hardware_Counter_Prop", z, HardwareCounterMinX, HardwareCounterMaxX, SlabTop, 1.15f, HardwareCounterMinZ, HardwareCounterMaxZ, MatId.WoodDark);
            Geo.Box("Hardware_Counter_Top", z, HardwareCounterMinX - 0.1f, HardwareCounterMaxX + 0.1f, 1.15f, 1.22f, HardwareCounterMinZ - 0.05f, HardwareCounterMaxZ + 0.05f, MatId.TrimDark);
            Geo.Box("Hardware_Register_Prop", z, 42.2f, 42.9f, 1.22f, 1.52f, 10.3f, 10.7f, MatId.TrimDark, false);

            // Back-wall shelving bays (gap X 44..48 leaves the shopkeeper point at X 46 clear).
            float[] shelfX = { 35.2f, 40.0f, 48.0f, 52.8f };
            for (int i = 0; i < shelfX.Length; i++)
                Geo.Box("Hardware_BackShelf_" + (i + 1), z, shelfX[i], shelfX[i] + 4.0f, SlabTop, 2.30f, 4.35f, 4.95f, MatId.WoodDark);

            // Five ingredient barrels along the west wall (one per plan.html §01 ingredient; dressing only).
            float[] barrelZ = { 12.6f, 14.4f, 16.2f, 18.0f, 19.8f };
            for (int i = 0; i < barrelZ.Length; i++)
                Geo.Cyl("Hardware_IngredientBarrel_" + (i + 1), z, 34.85f, SlabTop, barrelZ[i], 0.32f, 0.90f, (i % 2 == 0) ? MatId.MetalRust : MatId.WoodDark);

            // Two customer-side display islands with one item block each.
            Geo.Box("Hardware_Display_1", z, 37.6f, 39.2f, SlabTop, 0.95f, 15.0f, 16.6f, MatId.WoodDark);
            Geo.Box("Hardware_Display_1_Item", z, 37.95f, 38.45f, 0.95f, 1.30f, 15.5f, 16.1f, MatId.MetalRust, false);
            Geo.Box("Hardware_Display_2", z, 52.8f, 54.4f, SlabTop, 0.95f, 15.0f, 16.6f, MatId.WoodDark);
            Geo.Box("Hardware_Display_2_Item", z, 53.15f, 53.65f, 0.95f, 1.30f, 15.5f, 16.1f, MatId.AccentA, false);

            // Sign board + three letter bars on the street face; ceiling light tubes inside.
            Geo.Box("Hardware_Sign_Prop", z, 40.0f, 52.0f, 3.70f, 4.70f, z1, z1 + 0.18f, MatId.AccentA);
            float[] letterX = { 41.3f, 44.3f, 48.3f };
            for (int i = 0; i < letterX.Length; i++)
                Geo.Box("Hardware_Sign_Letter_" + (i + 1), z, letterX[i], letterX[i] + 2.4f, 3.95f, 4.45f, z1 + 0.18f, z1 + 0.24f, MatId.TrimDark, false);
            Geo.Box("Hardware_LightTube_1", z, 42f, 50f, 4.95f, 5.05f, 16.9f, 17.1f, MatId.GlowWarm, false);
            Geo.Box("Hardware_LightTube_2", z, 42f, 50f, 4.95f, 5.05f, 7.9f, 8.1f, MatId.GlowWarm, false);
        }

        // =========================================================================================
        //  ZONE: ALLEY STILL  (4 m alley 30..34 x 6..22; still, workbench, dumpster, bulb)
        // =========================================================================================
        static void BuildAlleyStill(Transform root)
        {
            Transform z = Geo.Group("Zone_AlleyStill", root);

            Geo.Box("Alley_Floor", z, AlleyMinX, AlleyMaxX, -0.05f, SlabTop, AlleyMinZ - 0.2f, AlleyMaxZ, MatId.Sidewalk);
            Geo.Box("Alley_Wall_End", z, AlleyMinX, AlleyMaxX, SlabTop, AlleyEndWallTop, AlleyMinZ - 0.3f, AlleyMinZ, MatId.WallConcrete);

            // ---- Still prop (against the Hardware Store west wall, X = 34): base, pot, neck, worm, condenser, crate ----
            Geo.Group("Still_Prop", z).position = new Vector3(33.2f, SlabTop, 12.0f);
            Transform still = z.Find("Still_Prop");
            Geo.Box("Still_Base", still, 32.8f, 33.6f, SlabTop, 0.55f, 11.6f, 12.4f, MatId.WallConcrete);
            Geo.Cyl("Still_Pot", still, 33.2f, 0.55f, 12.0f, 0.32f, 0.80f, MatId.MetalRust);
            Geo.Cyl("Still_Neck", still, 33.2f, 1.35f, 12.0f, 0.08f, 0.45f, MatId.MetalRust, false);
            Geo.Box("Still_Worm_1", still, 33.10f, 33.30f, 1.72f, 1.84f, 11.55f, 11.75f, MatId.MetalRust, false);
            Geo.Box("Still_Worm_2", still, 33.10f, 33.30f, 1.60f, 1.72f, 11.35f, 11.55f, MatId.MetalRust, false);
            Geo.Box("Still_Worm_3", still, 33.10f, 33.30f, 1.48f, 1.60f, 11.15f, 11.35f, MatId.MetalRust, false);
            Geo.Box("Still_CondenserStand", still, 32.85f, 33.55f, SlabTop, 0.55f, 10.65f, 11.15f, MatId.WallConcrete);
            Geo.Cyl("Still_Condenser", still, 33.2f, 0.55f, 10.9f, 0.22f, 0.90f, MatId.MetalRust);
            Geo.Box("Still_Crate", still, 32.75f, 33.65f, SlabTop, 0.62f, 12.65f, 13.25f, MatId.WoodDark);

            // Workbench along the Spur's east wall (X = 30) with three jars; keeps a 2.05 m walking lane.
            Geo.Box("Alley_WorkBench", z, 30.15f, 30.75f, SlabTop, 0.90f, 10.4f, 13.2f, MatId.WoodDark);
            Geo.Box("Alley_Jar_1", z, 30.34f, 30.56f, 0.90f, 1.12f, 10.60f, 10.82f, MatId.GlassDark, false);
            Geo.Box("Alley_Jar_2", z, 30.34f, 30.56f, 0.90f, 1.12f, 11.10f, 11.32f, MatId.GlassDark, false);
            Geo.Box("Alley_Jar_3", z, 30.34f, 30.56f, 0.90f, 1.12f, 12.40f, 12.62f, MatId.AccentA, false);

            // Dumpster near the street mouth (leaves 2.55 m clear to the east wall).
            Geo.Box("Alley_Dumpster", z, 30.15f, 31.45f, SlabTop, 1.35f, 19.0f, 20.1f, MatId.MetalRust);
            Geo.Box("Alley_Dumpster_Lid", z, 30.15f, 31.45f, 1.35f, 1.43f, 19.0f, 20.1f, MatId.TrimDark);

            // Faded posters straddling the Spur's east wall face (X = 30).
            Geo.Box("Alley_Poster_A", z, 29.98f, 30.02f, 1.40f, 2.40f, 14.8f, 16.0f, MatId.AccentA, false);
            Geo.Box("Alley_Poster_B", z, 29.98f, 30.02f, 1.30f, 2.20f, 8.6f, 9.4f, MatId.AccentB, false);

            // Bulb on an arm from the Hardware Store wall (the real Light is under Ashford_Lighting/Alley).
            Geo.Box("Alley_BulbArm", z, 33.7f, 34.0f, 3.00f, 3.10f, 11.85f, 12.15f, MatId.TrimDark, false);
            Geo.Box("Alley_Bulb", z, 33.45f, 33.65f, 2.82f, 2.98f, 11.90f, 12.10f, MatId.GlowWarm, false);
        }

        // =========================================================================================
        //  ZONE: THE RUSTY SPUR  (bar room, back room with crate, Darlene + Randy, sign)
        // =========================================================================================
        static void BuildRustySpur(Transform root)
        {
            Transform z = Geo.Group("Zone_RustySpur", root);
            float x0 = SpurMinX, x1 = SpurMaxX, z0 = SpurMinZ, z1 = SpurMaxZ;
            const float wt = 0.25f;

            Geo.Box("Spur_Floor", z, x0 - 0.2f, x1 + 0.2f, -0.05f, SlabTop, z0 - 0.2f, z1 + 0.2f, MatId.Sidewalk);

            // Shell walls. Front (north) face at Z = 22 carries the 1.1 m door at X 26.6..27.7.
            Geo.Box("Spur_Wall_Front_L", z, x0, SpurDoorMinX, SlabTop, SpurWallTop, z1 - wt, z1, MatId.WallSecondary);
            Geo.Box("Spur_Wall_Front_R", z, SpurDoorMaxX, x1, SlabTop, SpurWallTop, z1 - wt, z1, MatId.WallSecondary);
            Geo.Box("Spur_Wall_Front_Lintel", z, SpurDoorMinX, SpurDoorMaxX, SpurDoorTop, SpurWallTop, z1 - wt, z1, MatId.WallSecondary);
            Geo.Box("Spur_Wall_Back", z, x0, x1, SlabTop, SpurWallTop, z0, z0 + wt, MatId.WallSecondary);
            Geo.Box("Spur_Wall_West", z, x0, x0 + wt, SlabTop, SpurWallTop, z0 + wt, z1 - wt, MatId.WallSecondary);
            Geo.Box("Spur_Wall_East", z, x1 - wt, x1, SlabTop, SpurWallTop, z0 + wt, z1 - wt, MatId.WallSecondary);
            Geo.Box("Spur_Roof", z, x0 - 0.2f, x1 + 0.2f, SpurWallTop, SpurRoofTop, z0 - 0.2f, z1 + 0.2f, MatId.WallConcrete);

            // Back-room partition at Z 10.9..11.1 with a 1.5 m opening at X 24.0..25.5 (walk in facing the crate).
            // The opening is east of the back bar (X 10.5..22.5) so the back-bar run is continuous.
            Geo.Box("Spur_Wall_Partition_L", z, x0 + wt, SpurBackDoorMinX, SlabTop, SpurWallTop, SpurPartitionMinZ, SpurPartitionMaxZ, MatId.WallSecondary);
            Geo.Box("Spur_Wall_Partition_R", z, SpurBackDoorMaxX, x1 - wt, SlabTop, SpurWallTop, SpurPartitionMinZ, SpurPartitionMaxZ, MatId.WallSecondary);
            Geo.Box("Spur_Wall_Partition_Lintel", z, SpurBackDoorMinX, SpurBackDoorMaxX, SpurBackDoorTop, SpurWallTop, SpurPartitionMinZ, SpurPartitionMaxZ, MatId.WallSecondary);

            // Door leaf propped open flat against the outside face; false window panes straddle Z = 21.75.
            Geo.Box("Spur_DoorLeaf", z, SpurDoorMaxX, SpurDoorMaxX + 1.05f, SlabTop, SpurDoorTop - 0.05f, z1, z1 + 0.06f, MatId.WoodDark, false);
            float[] winX = { 9.4f, 12.8f, 17.6f, 28.2f };
            float[] winW = { 2.4f, 2.4f, 2.4f, 1.2f };
            for (int i = 0; i < winX.Length; i++)
                Geo.Box("Spur_Window_" + (i + 1), z, winX[i], winX[i] + winW[i], 1.15f, 2.55f, z1 - wt - 0.02f, z1 - wt + 0.02f, MatId.GlassDark, false);

            // ---- Sign: rust-amber board, neon face, three dark "letter" bars ----
            Geo.Box("Spur_Sign_Prop", z, 19.5f, 26.0f, 3.05f, 4.05f, z1, z1 + 0.16f, MatId.AccentB);
            Geo.Box("Spur_Sign_Neon", z, 20.0f, 25.5f, 3.30f, 3.80f, z1 + 0.16f, z1 + 0.22f, MatId.SignNeon, false);
            Geo.Box("Spur_Sign_Letter_1", z, 20.6f, 21.9f, 3.42f, 3.68f, z1 + 0.22f, z1 + 0.27f, MatId.TrimDark, false);
            Geo.Box("Spur_Sign_Letter_2", z, 22.3f, 24.2f, 3.42f, 3.68f, z1 + 0.22f, z1 + 0.27f, MatId.TrimDark, false);
            Geo.Box("Spur_Sign_Letter_3", z, 24.6f, 25.1f, 3.42f, 3.68f, z1 + 0.22f, z1 + 0.27f, MatId.TrimDark, false);

            // ---- Main bar room (Z 11.1..21.75) ----
            // Bar counter + top. Randy stands behind it; the sale-counter anchor is on the patron side at X 21.
            Geo.Box("Spur_BarCounter_Prop", z, SpurCounterMinX, SpurCounterMaxX, SlabTop, 1.20f, SpurCounterMinZ, SpurCounterMaxZ, MatId.WoodDark);
            Geo.Box("Spur_BarCounter_Top", z, SpurCounterMinX - 0.1f, SpurCounterMaxX + 0.1f, 1.20f, SpurCounterTop, SpurCounterMinZ - 0.1f, SpurCounterMaxZ + 0.1f, MatId.AccentA);
            Geo.Box("Spur_Till_Prop", z, 19.8f, 20.6f, SpurCounterTop, 1.56f, 14.3f, 14.8f, MatId.TrimDark, false);

            // Back bar against the partition: cabinet, two shelves, six bottles.
            Geo.Box("Spur_BackBar_Cabinet", z, 10.5f, 22.5f, SlabTop, 1.00f, SpurPartitionMaxZ, SpurPartitionMaxZ + 0.65f, MatId.WoodDark);
            Geo.Box("Spur_BackBar_Shelf_1", z, 10.5f, 22.5f, 1.50f, 1.56f, SpurPartitionMaxZ, SpurPartitionMaxZ + 0.25f, MatId.WoodDark);
            Geo.Box("Spur_BackBar_Shelf_2", z, 10.5f, 22.5f, 1.95f, 2.01f, SpurPartitionMaxZ, SpurPartitionMaxZ + 0.25f, MatId.WoodDark);
            float[] bottleX = { 11.5f, 13.0f, 14.5f, 19.0f, 20.5f, 22.0f };
            for (int i = 0; i < bottleX.Length; i++)
                Geo.Cyl("Spur_Bottle_" + (i + 1), z, bottleX[i], 1.56f, SpurPartitionMaxZ + 0.125f, 0.05f, 0.30f, MatId.GlassDark, false);

            // Four stools in front of the bar; X 19.4..22.6 stays clear for the player at the sale counter.
            float[] stoolX = { 11.4f, 13.4f, 15.4f, 18.6f };
            for (int i = 0; i < stoolX.Length; i++)
                Geo.Cyl("Spur_Stool_" + (i + 1), z, stoolX[i], SlabTop, 15.45f, 0.18f, 0.80f, MatId.TrimDark);

            // Three tables with two chairs each.
            float[] tableX = { 11.0f, 15.5f, 20.0f };
            float[] tableZ = { 19.4f, 19.6f, 19.4f };
            for (int i = 0; i < tableX.Length; i++)
            {
                string n = "Spur_Table_" + (i + 1);
                Geo.Cyl(n + "_Top", z, tableX[i], 0.82f, tableZ[i], 0.45f, 0.05f, MatId.WoodDark);
                Geo.Cyl(n + "_Post", z, tableX[i], SlabTop, tableZ[i], 0.06f, 0.72f, MatId.TrimDark, false);
                Geo.Box(n + "_ChairA", z, tableX[i] - 1.01f, tableX[i] - 0.59f, SlabTop, 0.55f, tableZ[i] - 0.21f, tableZ[i] + 0.21f, MatId.WoodDark);
                Geo.Box(n + "_ChairB", z, tableX[i] + 0.59f, tableX[i] + 1.01f, SlabTop, 0.55f, tableZ[i] - 0.21f, tableZ[i] + 0.21f, MatId.WoodDark);
            }

            // Jukebox against the west wall (rust-amber body, small neon panel on its east face).
            Geo.Box("Spur_Jukebox", z, 6.3f, 7.1f, SlabTop, 1.65f, 19.6f, 20.3f, MatId.AccentB);
            Geo.Box("Spur_Jukebox_Glow", z, 7.1f, 7.13f, 1.25f, 1.55f, 19.72f, 20.18f, MatId.SignNeon, false);

            // Ceiling fixtures (the real Lights are under Ashford_Lighting).
            Geo.Box("Spur_LightFixture_Bar", z, 13f, 19f, 4.20f, 4.28f, 17.0f, 17.2f, MatId.GlowWarm, false);
            Geo.Box("Spur_LightFixture_Back", z, 16f, 20f, 4.20f, 4.28f, 6.0f, 6.2f, MatId.GlowWarm, false);

            // ---- Back room (Z 2.25..10.9): crate (Darlene's output), crate stacks, shelves, desk ----
            Geo.Box("Spur_Crate_Prop", z, 24.0f, 25.0f, SlabTop, 0.90f, 5.0f, 6.0f, MatId.WoodDark);
            Geo.Box("Spur_Crate_Stack_A", z, 22.5f, 23.5f, SlabTop, 0.90f, 5.1f, 6.1f, MatId.WoodDark);
            Geo.Box("Spur_Crate_Stack_B", z, 22.6f, 23.4f, 0.90f, 1.55f, 5.2f, 6.0f, MatId.WoodDark);
            Geo.Box("Spur_Crate_Stack_C", z, 25.4f, 26.4f, SlabTop, 0.85f, 5.0f, 6.0f, MatId.MetalRust);
            Geo.Box("Spur_BackShelf_1", z, 9.0f, 13.0f, SlabTop, 2.20f, 2.35f, 2.95f, MatId.WoodDark);
            Geo.Box("Spur_BackShelf_2", z, 14.0f, 18.0f, SlabTop, 2.20f, 2.35f, 2.95f, MatId.WoodDark);
            Geo.Box("Spur_Desk", z, 27.6f, 29.6f, SlabTop, 0.85f, 3.0f, 3.8f, MatId.WoodDark);
        }

        // =========================================================================================
        //  ZONE: CAR WASH FACADE  (closed, non-enterable dressed storefront "Sparkle Car Wash")
        // =========================================================================================
        static void BuildCarWash(Transform root)
        {
            Transform z = Geo.Group("Zone_CarWash", root);

            Geo.Box("CarWash_Floor", z, CarWashMinX - 0.2f, CarWashMaxX + 0.2f, -0.05f, SlabTop, CarWashMinZ - 0.2f, CarWashMaxZ + 0.2f, MatId.Sidewalk);
            // One solid closed body: the facade is deliberately non-enterable.
            Geo.Box("CarWash_Body", z, CarWashMinX, CarWashMaxX, SlabTop, CarWashBodyTop, CarWashMinZ, CarWashMaxZ, MatId.WallConcrete);
            Geo.Box("CarWash_Parapet", z, CarWashMinX - 0.1f, CarWashMaxX + 0.1f, CarWashBodyTop, CarWashParapetTop, CarWashMaxZ - 0.15f, CarWashMaxZ + 0.15f, MatId.WallConcrete);

            // Three closed roll-up bay doors + rust-amber lintels.
            float[] bayX = { 65f, 73f, 81f };
            for (int i = 0; i < bayX.Length; i++)
            {
                float a = bayX[i], b = a + 5f;
                Geo.Box("CarWash_BayDoor_" + (i + 1), z, a, b, SlabTop, 3.70f, CarWashMaxZ - 0.06f, CarWashMaxZ + 0.04f, MatId.GlassDark, false);
                Geo.Box("CarWash_BayLintel_" + (i + 1), z, a - 0.25f, b + 0.25f, 3.70f, 4.00f, CarWashMaxZ - 0.08f, CarWashMaxZ + 0.08f, MatId.AccentB, false);
            }
            // Coin office window (west end) and service door (east end) — both flat panels, non-enterable.
            Geo.Box("CarWash_OfficeWindow", z, 63.0f, 64.6f, 1.10f, 2.60f, CarWashMaxZ - 0.05f, CarWashMaxZ + 0.05f, MatId.GlassDark, false);
            Geo.Box("CarWash_ServiceDoor", z, 87.0f, 88.1f, SlabTop, 2.20f, CarWashMaxZ - 0.06f, CarWashMaxZ + 0.04f, MatId.WoodDark, false);

            // Sign tower above the parapet: rust-amber box, neon face, three dark "letter" bars.
            Geo.Box("CarWash_SignTower", z, 70f, 82f, 5.20f, CarWashTowerTop, 21.6f, 22.35f, MatId.AccentB);
            Geo.Box("CarWash_SignFace", z, 70.8f, 81.2f, 5.70f, 7.90f, 22.35f, 22.41f, MatId.SignNeon, false);
            float[] letterX = { 71.6f, 74.4f, 78.4f };
            float[] letterW = { 2.0f, 3.2f, 2.0f };
            for (int i = 0; i < letterX.Length; i++)
                Geo.Box("CarWash_SignLetter_" + (i + 1), z, letterX[i], letterX[i] + letterW[i], 6.45f, 7.15f, 22.41f, 22.47f, MatId.TrimDark, false);

            // Sidewalk dressing: change machine against the wall, two vacuum stations.
            Geo.Box("CarWash_ChangeMachine", z, 62.3f, 62.95f, SlabTop, 1.70f, CarWashMaxZ, CarWashMaxZ + 0.35f, MatId.AccentB);
            Geo.Box("CarWash_ChangeMachine_Glow", z, 62.36f, 62.89f, 1.15f, 1.45f, CarWashMaxZ + 0.35f, CarWashMaxZ + 0.38f, MatId.SignNeon, false);
            Geo.Cyl("CarWash_Vacuum_1", z, 64.0f, SlabTop, 22.75f, 0.10f, 1.30f, MatId.TrimDark);
            Geo.Box("CarWash_Vacuum_1_Head", z, 63.8f, 64.2f, 1.40f, 1.70f, 22.55f, 22.95f, MatId.AccentA, false);
            Geo.Cyl("CarWash_Vacuum_2", z, 89.0f, SlabTop, 22.75f, 0.10f, 1.30f, MatId.TrimDark);
            Geo.Box("CarWash_Vacuum_2_Head", z, 88.8f, 89.2f, 1.40f, 1.70f, 22.55f, 22.95f, MatId.AccentA, false);
        }

        // =========================================================================================
        //  ZONE: DRESSING  (pumpjack SE, water tower NE, billboard, trash cans)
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
            Geo.Box("Pumpjack_Rod", pj, 100.94f, 101.06f, 1.10f, 4.70f, 9.94f, 10.06f, MatId.TrimDark, false);

            // ---- Water tower, NE lot around (108, 51) ----
            Geo.Group("WaterTower_Prop", z).position = new Vector3(108f, 0f, 51f);
            Transform wt = z.Find("WaterTower_Prop");
            float[] legX = { 106.1f, 109.9f };
            float[] legZ = { 49.1f, 52.9f };
            int leg = 0;
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                    Geo.Box("WaterTower_Leg_" + (++leg), wt, legX[i] - 0.15f, legX[i] + 0.15f, 0f, 9.0f, legZ[j] - 0.15f, legZ[j] + 0.15f, MatId.TrimDark);
            Geo.Box("WaterTower_Brace_X", wt, 105.95f, 110.05f, 4.42f, 4.58f, 50.92f, 51.08f, MatId.TrimDark, false);
            Geo.Box("WaterTower_Brace_Z", wt, 107.92f, 108.08f, 4.42f, 4.58f, 48.95f, 53.05f, MatId.TrimDark, false);
            Geo.Cyl("WaterTower_Tank", wt, 108f, 9.0f, 51f, 3.0f, 3.6f, MatId.MetalRust);
            Geo.Cyl("WaterTower_Cap", wt, 108f, 12.6f, 51f, 3.1f, 0.25f, MatId.TrimDark, false);

            // ---- Billboard facing the street, NE lot ----
            Geo.Group("Billboard_Prop", z).position = new Vector3(70f, 0f, 46f);
            Transform bb = z.Find("Billboard_Prop");
            Geo.Box("Billboard_Post_L", bb, 65.4f, 65.6f, 0f, 4.2f, 45.9f, 46.1f, MatId.TrimDark);
            Geo.Box("Billboard_Post_R", bb, 74.4f, 74.6f, 0f, 4.2f, 45.9f, 46.1f, MatId.TrimDark);
            Geo.Box("Billboard_Board", bb, 64.5f, 75.5f, 4.2f, 7.4f, 45.9f, 46.1f, MatId.AccentA);
            Geo.Box("Billboard_Stripe_1", bb, 66.0f, 74.0f, 5.60f, 6.10f, 45.85f, 45.90f, MatId.TrimDark, false);
            Geo.Box("Billboard_Stripe_2", bb, 66.0f, 72.0f, 4.60f, 5.10f, 45.85f, 45.90f, MatId.TrimDark, false);

            // ---- Trash cans on the sidewalks ----
            Geo.Cyl("Dressing_TrashCan_1", z, 36.0f, SlabTop, 23.3f, 0.25f, 0.90f, MatId.MetalRust);
            Geo.Cyl("Dressing_TrashCan_2", z, 56.0f, SlabTop, 36.7f, 0.25f, 0.90f, MatId.MetalRust);
        }

        // =========================================================================================
        //  ANCHORS — plain named empties, no colliders, no scripts (registry: ashford-greybox.md §7)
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
        //  LIGHTING — sun/moon (directional), 4 street lamps, 8 interior / alley / sign point lights
        //  Lighting root only: Ashford_Lighting/{Sun, StreetLamps, ...}. No realtime GI, all Mixed.
        // =========================================================================================
        static void BuildLighting(Transform root, bool night)
        {
            // ---- Sun (day) / moon (night) ----
            GameObject sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = night
                ? Quaternion.Euler(NightSunEulerX, NightSunEulerY, 0f)
                : Quaternion.Euler(DaySunEulerX, DaySunEulerY, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = GreyboxKit.ParseHex(night ? NightSunHex : DaySunHex);
            sun.intensity = night ? NightSunIntensity : DaySunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            RenderSettings.sun = sun;

            // ---- Street lamps: on only in the night preset ----
            Transform lamps = Geo.Group("StreetLamps", root);
            AddStreetLamp(lamps, "StreetLamp_1", 20.0f, 23.45f, 1f, night);
            AddStreetLamp(lamps, "StreetLamp_2", 66.0f, 23.45f, 1f, night);
            AddStreetLamp(lamps, "StreetLamp_3", 46.0f, 36.55f, -1f, night);
            AddStreetLamp(lamps, "StreetLamp_4", 92.0f, 36.55f, -1f, night);

            // ---- Interior / alley / sign lights: on in both presets ----
            Transform inside = Geo.Group("Interior", root);
            AddPointLight(inside, "Motel_WalkwayLight_1", 16.0f, 2.55f, 48.8f, WalkwayHex, 2.8f, 8f);
            AddPointLight(inside, "Motel_WalkwayLight_2", 41.5f, 2.55f, 48.8f, WalkwayHex, 2.8f, 8f);
            AddPointLight(inside, "Motel_RoomLight", 41.5f, 2.35f, 53.0f, RoomHex, 1.8f, 5.5f);
            AddPointLight(inside, "Hardware_Light_1", 46.0f, 4.60f, 16.5f, ShopHex, 3.2f, 12f);
            AddPointLight(inside, "Hardware_Light_2", 46.0f, 4.60f, 8.0f, ShopHex, 3.2f, 12f);
            AddPointLight(inside, "Spur_Light_Bar", 16.0f, 3.90f, 17.6f, BarHex, 3.0f, 11f);
            AddPointLight(inside, "Spur_Light_Back", 18.0f, 3.90f, 6.8f, BackRoomHex, 2.2f, 8f);
            AddPointLight(inside, "Alley_Light", 33.45f, 2.75f, 12.0f, AlleyHex, 2.8f, 8f);
            AddPointLight(inside, "CarWash_SignLight", 76.0f, 6.60f, 23.6f, SignLightHex, 2.5f, 9f);

            // ---- Environment (RenderSettings; a LightingSettings asset, if the project uses one, wins on bake) ----
            // Gradient skybox: Sky_Dusk.mat (purple -> amber) for the night/dusk preset, Sky_Day.mat otherwise.
            // Built-in Skybox/Panoramic + a 16 x 256 gradient PNG. If shader or texture is missing the skybox is left on
            // the project default (ambient tri-light + fog still apply). Manual fallback: docs/art/palette.md sec. 4.3.
            Material sky = GetSkyboxMaterial(night);
            if (sky != null) RenderSettings.skybox = sky;
            else Debug.LogWarning("[AshfordGreyboxBuilder] Skybox/Panoramic or the sky gradient texture is missing; RenderSettings.skybox left unchanged. Manual stops: docs/art/palette.md sec. 4.3.");

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = GreyboxKit.ParseHex(night ? NightSkyHex : DaySkyHex);
            RenderSettings.ambientEquatorColor = GreyboxKit.ParseHex(night ? NightEquatorHex : DayEquatorHex);
            RenderSettings.ambientGroundColor = GreyboxKit.ParseHex(night ? NightGroundHex : DayGroundHex);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = GreyboxKit.ParseHex(night ? NightFogHex : DayFogHex);
            RenderSettings.fogDensity = night ? NightFogDensity : DayFogDensity;
        }

        /// <summary>
        /// Sky_Dusk.mat / Sky_Day.mat from Unity's built-in Skybox/Panoramic shader + the 16 x 256 gradient PNG from
        /// PixelTextures. Returns null when the shader or texture is unavailable (caller keeps the project default skybox).
        /// Property names / enum values used: _MainTex, _Mapping (1 = Latitude Longitude Layout), _ImageType (0 = 360
        /// Degrees), _Exposure, _Rotation - ran in Unity 6000.7.1f1 (2026-12-27 Ashford + City B builds produced the
        /// materials without errors). Visual check only: if the gradient shows upside-down, tick Flip Vertical on the
        /// PNG or use the manual stops in palette.md sec. 4.3.
        /// </summary>
        public static Material GetSkyboxMaterial(bool night) // public: CityBGreyboxBuilder reuses Sky_Dusk.mat
        {
            Shader shader = Shader.Find("Skybox/Panoramic");
            if (shader == null) return null;
            string name = night ? "Sky_Dusk" : "Sky_Day";
            string texName = night ? "Sky_Dusk_Gradient" : "Sky_Day_Gradient";
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(PixelTextures.AssetPath(texName));
            if (tex == null) return null;

            GreyboxKit.EnsureFolder(GreyboxKit.MaterialFolder);
            string path = GreyboxKit.MaterialFolder + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                mat.name = name;
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_Mapping")) mat.SetFloat("_Mapping", 1f);     // Latitude Longitude Layout
            if (mat.HasProperty("_ImageType")) mat.SetFloat("_ImageType", 0f); // 360 Degrees
            if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", 1f);
            if (mat.HasProperty("_Rotation")) mat.SetFloat("_Rotation", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Pole + arm + head + lens up to 6 m, with a point light at the head. armDir: +1 = arm toward +Z, -1 = toward -Z.</summary>
        static void AddStreetLamp(Transform parent, string name, float x, float z, float armDir, bool on)
        {
            Transform g = Geo.Group(name, parent);
            Geo.Cyl("Pole", g, x, SlabTop, z, 0.09f, 5.90f, MatId.TrimDark); // 0.10 .. 6.00
            float armZ0 = armDir > 0f ? z - 0.08f : z - 1.4f + 0.08f;
            float armZ1 = armDir > 0f ? z + 1.4f + 0.08f : z + 0.08f;
            Geo.Box("Arm", g, x - 0.08f, x + 0.08f, 5.85f, 5.95f, armZ0 - 0.0f, armZ1 - 0.0f, MatId.TrimDark, false);
            float headZ0 = armDir > 0f ? z + 1.15f : z - 1.65f;
            float headZ1 = armDir > 0f ? z + 1.65f : z - 1.15f;
            Geo.Box("Head", g, x - 0.3f, x + 0.3f, 5.70f, 5.86f, headZ0, headZ1, MatId.TrimDark, false);
            float lensZ0 = armDir > 0f ? z + 1.23f : z - 1.57f;
            float lensZ1 = armDir > 0f ? z + 1.57f : z - 1.23f;
            Geo.Box("Lens", g, x - 0.22f, x + 0.22f, 5.66f, 5.70f, lensZ0, lensZ1, MatId.GlowWarm, false);

            Light l = AddPointLight(g, "Light", x, 5.55f, z + armDir * 1.4f, LampHex, LampIntensity, LampRange);
            l.enabled = on;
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
