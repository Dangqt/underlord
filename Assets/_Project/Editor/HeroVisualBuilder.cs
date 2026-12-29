// HeroVisualBuilder.cs - UNDERLORD Visual Pipeline Phase 2 + Wave 3: Hero 3D Landmarks, Street Decals & Horizons (Antigravity).
//
// Menus:
//   Underlord/Apply Hero 3D Upgrades           (-executeMethod Underlord.EditorTools.HeroVisualBuilder.Apply)
//   Underlord/Apply City B Hero 3D Upgrades    (-executeMethod Underlord.EditorTools.HeroVisualBuilder.ApplyCityB)
//
// Ownership: Antigravity-only. Places all sculpted upgrades strictly under isolated root "Visual_HeroUpgrades"
// (never touches City_Dressing, Store_Furniture, Scripts, Tests, or gameplay colliders/interactables).
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.EditorTools
{
    public static class HeroVisualBuilder
    {
        public const string AshfordScenePath = "Assets/_Project/Scenes/City_Ashford.unity";
        public const string CityBScenePath = "Assets/_Project/Scenes/City_B.unity";
        public const string ModelsFolder = "Assets/_Project/Art/Models/Hero";
        public const string HeroMatFolder = "Assets/_Project/Art/Materials/Hero";
        public const string ProcFolder = "Assets/_Project/Art/Textures/Proc";
        public const string MicroFolder = "Assets/_Project/Art/Textures/Micro";
        public const string DecalsTexFolder = "Assets/_Project/Art/Textures/Decals";
        public const string VehiclesTexFolder = "Assets/_Project/Art/Textures/Vehicles";
        public const string SignsTexFolder = "Assets/_Project/Art/Textures/Signs";
        public const string RootName = "Visual_HeroUpgrades";
        public const string LitShaderName = "Universal Render Pipeline/Lit";
        public const string EmissiveShaderName = "Underlord/EmissiveGlow";

        // Omit ContributeGI so adding/updating hero meshes under Visual_HeroUpgrades never shifts
        // City_Ashford's baked LightingData lightmap indices; hero models sample the LightProbeGroup + realtime sun/practicals cleanly.
        private const StaticEditorFlags HeroStaticFlags =
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;

        private static readonly string[] SupersededStillPrimitives =
        {
            "Still_Base", "Still_Pot", "Still_Neck", "Still_Worm_1", "Still_Worm_2", "Still_Worm_3",
            "Still_CondenserStand", "Still_Condenser", "Still_Crate"
        };

        private static readonly string[] SupersededWaterTowerPrimitives =
        {
            "WaterTower_Leg_1", "WaterTower_Leg_2", "WaterTower_Leg_3", "WaterTower_Leg_4",
            "WaterTower_Brace_X", "WaterTower_Brace_Z", "WaterTower_Tank", "WaterTower_Cap"
        };

        private static readonly string[] SupersededPumpjackPrimitives =
        {
            "Pumpjack_Skid", "Pumpjack_Frame_L", "Pumpjack_Frame_R", "Pumpjack_Saddle",
            "Pumpjack_Beam", "Pumpjack_HorseHead", "Pumpjack_Counterweight", "Pumpjack_Wellhead", "Pumpjack_Rod"
        };

        private static readonly string[] SupersededBillboardPrimitives =
        {
            "Billboard_Post_L", "Billboard_Post_R", "Billboard_Board", "Billboard_Stripe_1", "Billboard_Stripe_2"
        };

        private static readonly string[] SupersededAshfordJukeboxPrimitives = { "Spur_Jukebox", "Spur_Jukebox_Glow" };
        private static readonly string[] SupersededCityBJukeboxPrimitives = { "Bar_Jukebox", "Bar_Jukebox_Glow" };

        private static readonly string[] SupersededMotelPrimitives =
        {
            "Motel_Bed_Base", "Motel_Bed_Mattress", "Motel_Bed_Pillow",
            "Motel_Nightstand", "Motel_Lamp_Base", "Motel_Lamp_Shade",
            "Motel_Dresser", "Motel_TV", "Motel_Chair"
        };

        private static readonly string[] SupersededAshfordBarSeatingPrimitives =
        {
            "Spur_Stool_1", "Spur_Stool_2", "Spur_Stool_3", "Spur_Stool_4",
            "Spur_Table_1_Top", "Spur_Table_1_Post", "Spur_Table_1_ChairA", "Spur_Table_1_ChairB",
            "Spur_Table_2_Top", "Spur_Table_2_Post", "Spur_Table_2_ChairA", "Spur_Table_2_ChairB",
            "Spur_Table_3_Top", "Spur_Table_3_Post", "Spur_Table_3_ChairA", "Spur_Table_3_ChairB"
        };

        private static readonly string[] SupersededCityBBarSeatingPrimitives =
        {
            "Bar_Stool_1", "Bar_Stool_2", "Bar_Stool_3",
            "Bar_Table_1_Top", "Bar_Table_1_Post", "Bar_Table_1_ChairA", "Bar_Table_1_ChairB",
            "Bar_Table_2_Top", "Bar_Table_2_Post", "Bar_Table_2_ChairA", "Bar_Table_2_ChairB"
        };

        private static readonly string[] SupersededMotelWalkwayPrimitives =
        {
            "Motel_Vending", "Motel_Vending_Panel", "Motel_Ice"
        };

        private static readonly string[] SupersededCarWashPrimitives =
        {
            "CarWash_ChangeMachine", "CarWash_ChangeMachine_Glow",
            "CarWash_Vacuum_1", "CarWash_Vacuum_1_Head",
            "CarWash_Vacuum_2", "CarWash_Vacuum_2_Head",
            "CarWash_ServiceDoor"
        };

        private static readonly string[] SupersededTrashCanPrimitives =
        {
            "Dressing_TrashCan_1", "Dressing_TrashCan_2"
        };

        private static readonly string[] SupersededHardwareDoors = { "Hardware_DoorLeaf_L", "Hardware_DoorLeaf_R" };
        private static readonly string[] SupersededAshfordSpurDoors = { "Spur_DoorLeaf" };
        private static readonly string[] SupersededCityBBarDoors = { "Bar_DoorLeaf" };
        private static readonly string[] SupersededCityBStorefrontDoors = { "Storefront_ServiceDoor" };
        private static readonly string[] SupersededMotelParkedCar = { "Motel_ParkedCar_Body", "Motel_ParkedCar_Cabin" };
        private static readonly string[] SupersededAshfordClosedMotelDoors =
        {
            "Motel_Door_Room1", "Motel_Door_Room2", "Motel_Door_Room3", "Motel_Door_Room4",
            "Motel_Door_Room5", "Motel_Door_Room6", "Motel_Door_Room7"
        };
        private static readonly string[] SupersededCityBClosedMotelDoors =
        {
            "Motel_Door_Room3", "Motel_Door_Room5", "Motel_Door_Room7"
        };
        private static readonly string[] SupersededCarWashSign =
        {
            "CarWash_SignFace", "CarWash_SignLetter_1", "CarWash_SignLetter_2", "CarWash_SignLetter_3"
        };

        [MenuItem("Underlord/Apply Hero 3D Upgrades", false, 84)]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[HeroVisual] Exit Play Mode before applying hero 3D upgrades.");
                return;
            }

            AssetDatabase.Refresh();
            EnsureFolder(HeroMatFolder);

            Dictionary<string, Material> mats = BuildHeroMaterials();
            Dictionary<string, Material> decals = BuildDecalMaterials();
            ConfigureAllHeroModels(mats);
            AssetDatabase.SaveAssets();

            Scene scene = EditorSceneManager.OpenScene(AshfordScenePath, OpenSceneMode.Single);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogError("[HeroVisual] could not open " + AshfordScenePath);
                return;
            }

            GameObject root = RecreateHeroRoot(scene);
            int placed = 0;

            // 1. Heartland Horizon Terrain Skirt
            placed += PlaceModel(scene, root.transform, "Env_Ashford_HorizonTerrain.obj", "Ashford_HorizonTerrain", Vector3.zero, 0f, 1f, mats);

            // 2. Hero Alley Copper Still (exact Still_Prop origin: 33.2, 0.10, 12.0)
            placed += PlaceModel(scene, root.transform, "Prop_Hero_AlleyStill.obj", "Hero_AlleyStill", new Vector3(33.2f, 0.10f, 12.0f), 0f, 1f, mats);
            int hiddenStill = HideSupersededGroupRenderers(scene, "Zone_AlleyStill/Still_Prop", SupersededStillPrimitives);

            // 3. Wave 3: Hero Cross-Braced Water Tower (exact WaterTower_Prop origin: 108, 0, 51)
            placed += PlaceModel(scene, root.transform, "Prop_Hero_WaterTower.obj", "Hero_WaterTower", new Vector3(108f, 0f, 51f), 0f, 1f, mats);
            int hiddenTower = HideSupersededGroupRenderers(scene, "Zone_Dressing/WaterTower_Prop", SupersededWaterTowerPrimitives);

            // 3b. Wave 4 + Wave 5: Articulated Hero Oil Pumpjack (104, 0, 10) with live WalkingBeam child + Roadside Billboard (70, 0, 46)
            placed += PlacePumpjackWithBeam(scene, root.transform, "Hero_Pumpjack", new Vector3(104f, 0f, 10f), 0f, mats);
            int hiddenPump = HideSupersededGroupRenderers(scene, "Zone_Dressing/Pumpjack_Prop", SupersededPumpjackPrimitives);
            placed += PlaceModel(scene, root.transform, "Prop_Hero_Billboard.obj", "Hero_Billboard", new Vector3(70f, 0f, 46f), 0f, 1f, mats);
            int hiddenBill = HideSupersededGroupRenderers(scene, "Zone_Dressing/Billboard_Prop", SupersededBillboardPrimitives);

            // 3c. Wave 4 + Wave 5: Hero Interior Showcase Props (Jukebox, Tap Tower, Registers, Motel Room & Spur Seating)
            placed += PlaceModel(scene, root.transform, "Prop_Hero_Jukebox.obj", "Hero_SpurJukebox", new Vector3(6.70f, 0.10f, 19.95f), 90f, 1f, mats);
            int hiddenJuke = HideSupersededGroupRenderers(scene, "Zone_RustySpur", SupersededAshfordJukeboxPrimitives);
            placed += PlaceModel(scene, root.transform, "Prop_Hero_BarTapTower.obj", "Hero_SpurTapTower", new Vector3(14.5f, 1.28f, 14.55f), 0f, 1f, mats);
            placed += PlaceModel(scene, root.transform, "Prop_Hero_CashRegister.obj", "Hero_SpurRegister", new Vector3(17.8f, 1.28f, 14.55f), 0f, 1f, mats);
            placed += PlaceModel(scene, root.transform, "Prop_Hero_CashRegister.obj", "Hero_HardwareRegister", new Vector3(49.4f, 1.22f, 10.55f), 0f, 1f, mats);

            // Wave 5: Ashford Room 8 Motel Interior Hero Furniture (colliders & Motel_Bed anchor intact)
            Transform motelGrp = new GameObject("Hero_MotelInterior").transform;
            motelGrp.SetParent(root.transform, false);
            placed += PlaceModel(scene, motelGrp, "Prop_Hero_MotelBed.obj", "Hero_MotelBed", new Vector3(39.80f, 0.10f, 54.40f), 0f, 1f, mats);
            placed += PlaceModel(scene, motelGrp, "Prop_Hero_NightstandLamp.obj", "Hero_MotelNightstandLamp", new Vector3(39.60f, 0.10f, 52.80f), 0f, 1f, mats);
            placed += PlaceModel(scene, motelGrp, "Prop_Hero_MotelDresser.obj", "Hero_MotelDresser", new Vector3(43.45f, 0.10f, 52.70f), -90f, 1f, mats);
            placed += PlaceModel(scene, motelGrp, "Prop_Hero_PubChair.obj", "Hero_MotelChair", new Vector3(42.825f, 0.10f, 51.725f), -135f, 1f, mats);
            placed += PlaceModel(scene, motelGrp, "Prop_Hero_MotelRug.obj", "Hero_MotelRug", new Vector3(41.55f, 0.105f, 53.70f), 0f, 1f, mats);
            placed += PlaceModel(scene, motelGrp, "Prop_Hero_WallFrame.obj", "Hero_MotelWallArt", new Vector3(41.55f, 1.72f, 55.74f), 0f, 1f, mats);
            int hiddenMotel = HideSupersededGroupRenderers(scene, "Zone_Motel", SupersededMotelPrimitives);

            // Wave 5: Rusty Spur Chrome Bar Stools + Pedestal Pub Tables & Slat-Back Chairs (colliders intact)
            Transform spurSeatGrp = new GameObject("Hero_SpurSeating").transform;
            spurSeatGrp.SetParent(root.transform, false);
            float[] spurStoolX = { 11.4f, 13.4f, 15.4f, 18.6f };
            for (int i = 0; i < spurStoolX.Length; i++)
                placed += PlaceModel(scene, spurSeatGrp, "Prop_Hero_BarStool.obj", "Hero_SpurStool_" + (i + 1), new Vector3(spurStoolX[i], 0.10f, 15.45f), i * 25f, 1f, mats);
            float[] spurTableX = { 11.0f, 15.5f, 20.0f };
            float[] spurTableZ = { 19.4f, 19.6f, 19.4f };
            for (int i = 0; i < spurTableX.Length; i++)
            {
                placed += PlaceModel(scene, spurSeatGrp, "Prop_Hero_PubTable.obj", "Hero_SpurTable_" + (i + 1), new Vector3(spurTableX[i], 0.10f, spurTableZ[i]), 0f, 1f, mats);
                placed += PlaceModel(scene, spurSeatGrp, "Prop_Hero_PubChair.obj", "Hero_SpurTable_" + (i + 1) + "_ChairA", new Vector3(spurTableX[i] - 0.80f, 0.10f, spurTableZ[i]), 90f, 1f, mats);
                placed += PlaceModel(scene, spurSeatGrp, "Prop_Hero_PubChair.obj", "Hero_SpurTable_" + (i + 1) + "_ChairB", new Vector3(spurTableX[i] + 0.80f, 0.10f, spurTableZ[i]), -90f, 1f, mats);
            }
            int hiddenBarSeat = HideSupersededGroupRenderers(scene, "Zone_RustySpur", SupersededAshfordBarSeatingPrimitives);

            // Wave 6: Articulated 6-Panel Hero Doors (hinge edge at local X=0, StaticEditorFlags=0 for DoorFeel!)
            Transform doorsGrp = new GameObject("Hero_Doors").transform;
            doorsGrp.SetParent(root.transform, false);
            placed += PlaceDynamicModel(scene, doorsGrp, "Prop_Hero_DoorLeaf.obj", "Hero_Door_MotelRoom8", new Vector3(41.00f, 0.10f, 50.10f), -72f, new Vector3(1.00f, 1.00f, 1.00f), mats);
            placed += PlaceDynamicModel(scene, doorsGrp, "Prop_Hero_DoorLeaf.obj", "Hero_Door_Spur", new Vector3(26.60f, 0.10f, 22.02f), 180f, new Vector3(1.05f, 1.00f, 1.00f), mats);
            placed += PlaceDynamicModel(scene, doorsGrp, "Prop_Hero_DoorLeaf.obj", "Hero_Door_Hardware_L", new Vector3(44.75f, 0.10f, 22.02f), 180f, new Vector3(1.20f, 1.11f, 1.00f), mats);
            placed += PlaceDynamicModel(scene, doorsGrp, "Prop_Hero_DoorLeaf.obj", "Hero_Door_Hardware_R", new Vector3(47.25f, 0.10f, 22.02f), 0f, new Vector3(1.20f, 1.11f, 1.00f), mats);
            placed += PlaceDynamicModel(scene, doorsGrp, "Prop_Hero_DoorLeaf.obj", "Hero_Door_CarWashService", new Vector3(87.00f, 0.10f, 21.99f), 0f, new Vector3(1.10f, 0.98f, 1.00f), mats);
            int hiddenDoors = HideSupersededGroupRenderers(scene, "Zone_RustySpur", SupersededAshfordSpurDoors)
                + HideSupersededGroupRenderers(scene, "Zone_HardwareStore", SupersededHardwareDoors);

            // Wave 6: Hero Exterior & Street Props (Motel Vending/ICE, Car Wash Vacuums/Changer, Hooded Trash Cans)
            Transform extGrp = new GameObject("Hero_StreetAmenities").transform;
            extGrp.SetParent(root.transform, false);
            placed += PlaceModel(scene, extGrp, "Prop_Hero_VendingMachine.obj", "Hero_MotelVending", new Vector3(9.75f, 0.10f, 49.60f), 0f, 1f, mats);
            placed += PlaceModel(scene, extGrp, "Prop_Hero_IceBox.obj", "Hero_MotelIceBox", new Vector3(25.05f, 0.10f, 49.60f), 0f, 1f, mats);
            placed += PlaceModel(scene, extGrp, "Prop_Hero_ChangeMachine.obj", "Hero_CarWashChangeMachine", new Vector3(62.625f, 0.10f, 22.18f), 0f, 1f, mats);
            placed += PlaceModel(scene, extGrp, "Prop_Hero_CarWashVacuum.obj", "Hero_CarWashVacuum_1", new Vector3(64.0f, 0.10f, 22.75f), 0f, 1f, mats);
            placed += PlaceModel(scene, extGrp, "Prop_Hero_CarWashVacuum.obj", "Hero_CarWashVacuum_2", new Vector3(89.0f, 0.10f, 22.75f), 0f, 1f, mats);
            placed += PlaceModel(scene, extGrp, "Prop_Hero_TrashCan.obj", "Hero_TrashCan_1", new Vector3(36.0f, 0.10f, 23.30f), 0f, 1f, mats);
            placed += PlaceModel(scene, extGrp, "Prop_Hero_TrashCan.obj", "Hero_TrashCan_2", new Vector3(56.0f, 0.10f, 36.70f), 180f, 1f, mats);
            int hiddenExt = HideSupersededGroupRenderers(scene, "Zone_Motel", SupersededMotelWalkwayPrimitives)
                + HideSupersededGroupRenderers(scene, "Zone_CarWash", SupersededCarWashPrimitives)
                + HideSupersededGroupRenderers(scene, "Zone_Dressing", SupersededTrashCanPrimitives);

            // Wave 7: Textured Hero Pickup Truck replacing 2-cube Motel_ParkedCar + sculpted closed motel doors + retro neon signs
            placed += PlaceModel(scene, extGrp, "Prop_Hero_PickupTruck.obj", "Hero_MotelPickup", new Vector3(29.0f, 0.02f, 43.5f), 0f, 1f, mats);
            hiddenExt += HideSupersededGroupRenderers(scene, "Zone_Motel", SupersededMotelParkedCar);
            for (int r = 1; r <= 7; r++)
            {
                float cx = 4f + (r - 0.5f) * 5f;
                placed += PlaceModelScaled(scene, doorsGrp, "Prop_Hero_DoorLeaf.obj", "Hero_MotelClosedDoor_" + r,
                    new Vector3(cx - 0.45f, 0.10f, 49.98f), 0f, new Vector3(0.90f, 0.95f, 1.00f), mats);
            }
            hiddenDoors += HideSupersededGroupRenderers(scene, "Zone_Motel", SupersededAshfordClosedMotelDoors);
            // Crisp textured retro neon signs (Car Wash tower, Rusty Spur roof marquee, Motel neon pylon)
            Transform signsGrp = new GameObject("Hero_TexturedSigns").transform;
            signsGrp.SetParent(root.transform, false);
            placed += PlaceSignQuad(signsGrp, "Hero_Sign_CarWash", mats["M_Sign_CarWashFace"], new Vector3(76.0f, 6.80f, 22.43f), 180f, 10.35f, 2.20f);
            hiddenExt += HideSupersededGroupRenderers(scene, "Zone_CarWash", SupersededCarWashSign);
            placed += PlaceSignQuad(signsGrp, "Hero_Sign_SpurRoof", mats["M_Sign_SpurFace"], new Vector3(18.0f, 5.86f, 21.84f), 180f, 6.08f, 1.56f);
            placed += PlaceSignQuad(signsGrp, "Hero_Sign_MotelPylon_F", mats["M_Sign_MotelFace"], new Vector3(5.6f, 4.78f, 40.2f) + Quaternion.Euler(0f, 12f, 0f) * new Vector3(0f, 0f, -0.26f), 12f, 1.52f, 2.75f);
            placed += PlaceSignQuad(signsGrp, "Hero_Sign_MotelPylon_B", mats["M_Sign_MotelFace"], new Vector3(5.6f, 4.78f, 40.2f) + Quaternion.Euler(0f, 12f, 0f) * new Vector3(0f, 0f,  0.26f), 192f, 1.52f, 2.75f);

            // 4. Wave 3: Motel Neon Sign Pylon (west edge of motel court facing Main Street)
            placed += PlaceModel(scene, root.transform, "Prop_Hero_MotelPylon.obj", "Hero_MotelPylon", new Vector3(5.6f, 0.10f, 40.2f), 12f, 1f, mats);

            // 5. Wave 3: Rusty Spur Rooftop Neon Sign + Oak Fermentation Barrels
            placed += PlaceModel(scene, root.transform, "Prop_Hero_SpurRoofSign.obj", "Hero_SpurRoofSign", new Vector3(18.0f, 4.55f, 21.5f), 0f, 1f, mats);
            Transform barrels = new GameObject("Hero_OakBarrels").transform;
            barrels.SetParent(root.transform, false);
            placed += PlaceModel(scene, barrels, "Prop_Hero_OakBarrel.obj", "OakBarrel_Alley_01", new Vector3(30.65f, 0.10f, 15.2f), 15f, 1f, mats);
            placed += PlaceModel(scene, barrels, "Prop_Hero_OakBarrel.obj", "OakBarrel_Alley_02", new Vector3(30.65f, 0.10f, 16.0f), 75f, 0.96f, mats);
            placed += PlaceModel(scene, barrels, "Prop_Hero_OakBarrel.obj", "OakBarrel_Spur_01", new Vector3(6.65f, 0.10f, 22.6f), 40f, 1f, mats);

            // 6. Wave 3: Gooseneck Streetlamp Fixtures at Ashford's 4 Main Street lamp spots
            Transform lamps = new GameObject("Hero_GooseneckLamps").transform;
            lamps.SetParent(root.transform, false);
            placed += PlaceModel(scene, lamps, "Prop_Hero_GooseneckLamp.obj", "GooseneckLamp_1", new Vector3(20.0f, 0.10f, 23.45f), 0f, 1f, mats);
            placed += PlaceModel(scene, lamps, "Prop_Hero_GooseneckLamp.obj", "GooseneckLamp_2", new Vector3(66.0f, 0.10f, 23.45f), 0f, 1f, mats);
            placed += PlaceModel(scene, lamps, "Prop_Hero_GooseneckLamp.obj", "GooseneckLamp_3", new Vector3(46.0f, 0.10f, 36.55f), 180f, 1f, mats);
            placed += PlaceModel(scene, lamps, "Prop_Hero_GooseneckLamp.obj", "GooseneckLamp_4", new Vector3(92.0f, 0.10f, 36.55f), 180f, 1f, mats);
            int hiddenLamps = HideAllChildRenderers(scene, "StreetLamps");

            // 7. Wave 3: PBR Street & Sidewalk Grounding Decals (manholes, storm drain grates, oil stains)
            placed += BuildStreetDecals(root.transform, decals, isCityB: false);

            // 8. Perimeter Heartland Trees (strictly outside town walls x 0..120, z 0..60)
            Transform treesGroup = new GameObject("Perimeter_Trees").transform;
            treesGroup.SetParent(root.transform, false);
            Vector4[] treeSpecs =
            {
                new Vector4(-14f,  46f,  25f, 1.15f),
                new Vector4(-22f,  14f, 110f, 1.25f),
                new Vector4(-16f, -12f, 200f, 1.05f),
                new Vector4( 18f,  74f,  45f, 1.20f),
                new Vector4( 52f,  78f, 155f, 1.30f),
                new Vector4( 94f,  75f, 270f, 1.18f),
                new Vector4(136f,  52f,  80f, 1.22f),
                new Vector4(142f,  10f, 195f, 1.28f),
                new Vector4(132f, -14f, 310f, 1.10f),
                new Vector4( 82f, -16f,  60f, 1.25f),
                new Vector4( 34f, -18f, 140f, 1.15f),
                new Vector4(-32f,  68f, 235f, 1.35f),
            };
            for (int i = 0; i < treeSpecs.Length; i++)
            {
                Vector4 t = treeSpecs[i];
                placed += PlaceModel(scene, treesGroup, "Prop_Hero_HeartlandTree.obj", "Perimeter_Tree_" + (i + 1).ToString("00"),
                    new Vector3(t.x, -0.06f, t.y), t.z, t.w, mats);
            }

            // 9. Perimeter Highway Utility Poles
            Transform polesGroup = new GameObject("Highway_PowerPoles").transform;
            polesGroup.SetParent(root.transform, false);
            float[] xs = { -16f, -52f, -92f, -138f, 136f, 172f, 214f, 260f };
            for (int i = 0; i < xs.Length; i++)
            {
                placed += PlaceModel(scene, polesGroup, "Prop_Hero_PowerPole.obj", "Highway_Pole_" + (i + 1).ToString("00"),
                    new Vector3(xs[i], -0.05f, 38.2f), 90f, 1f, mats);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, AshfordScenePath);
            VisualPipelineTools.EnsureAshfordForceTextAndRoots();
            Debug.Log("[HeroVisual] Ashford: placed " + placed + " hero objects/decals under " + RootName
                + ", hid still=" + hiddenStill + " tower=" + hiddenTower + " pump=" + hiddenPump + " bill=" + hiddenBill
                + " juke=" + hiddenJuke + " motel=" + hiddenMotel + " barSeat=" + hiddenBarSeat
                + " doors=" + hiddenDoors + " ext=" + hiddenExt + " lamps=" + hiddenLamps + "; saved=" + saved);
        }

        [MenuItem("Underlord/Apply City B Hero 3D Upgrades", false, 85)]
        public static void ApplyCityB()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            AssetDatabase.Refresh();
            EnsureFolder(HeroMatFolder);

            Dictionary<string, Material> mats = BuildHeroMaterials();
            Dictionary<string, Material> decals = BuildDecalMaterials();
            ConfigureAllHeroModels(mats);
            AssetDatabase.SaveAssets();

            Scene scene = EditorSceneManager.OpenScene(CityBScenePath, OpenSceneMode.Single);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogError("[HeroVisual] could not open " + CityBScenePath);
                return;
            }

            GameObject root = RecreateHeroRoot(scene);
            int placed = 0;

            // 1. Dedicated Red Mesa Desert Horizon Terrain + Monument Valley flat-top mesas
            placed += PlaceModel(scene, root.transform, "Env_CityB_RedMesaHorizon.obj", "CityB_RedMesaHorizon", Vector3.zero, 0f, 1f, mats);

            // 2. Hero Alley Copper Still at City_B Still_Prop (37.2, 0.10, 12.0)
            placed += PlaceModel(scene, root.transform, "Prop_Hero_AlleyStill.obj", "Hero_AlleyStill", new Vector3(37.2f, 0.10f, 12.0f), 0f, 1f, mats);
            int hiddenStill = HideSupersededGroupRenderers(scene, "Zone_AlleyStill/Still_Prop", SupersededStillPrimitives);

            // 3. Hero Water Tower at City_B NW WaterTower_Prop (16, 0, 51) + Wave 4/5 Articulated Pumpjack (104, 0, 10) + Billboard (44, 0, 46)
            placed += PlaceModel(scene, root.transform, "Prop_Hero_WaterTower.obj", "Hero_WaterTower", new Vector3(16f, 0f, 51f), 0f, 1f, mats);
            int hiddenTower = HideSupersededGroupRenderers(scene, "Zone_Dressing/WaterTower_Prop", SupersededWaterTowerPrimitives);
            placed += PlacePumpjackWithBeam(scene, root.transform, "Hero_Pumpjack", new Vector3(104f, 0f, 10f), 0f, mats);
            int hiddenPump = HideSupersededGroupRenderers(scene, "Zone_Dressing/Pumpjack_Prop", SupersededPumpjackPrimitives);
            placed += PlaceModel(scene, root.transform, "Prop_Hero_Billboard.obj", "Hero_Billboard", new Vector3(44f, 0f, 46f), 0f, 1f, mats);
            int hiddenBill = HideSupersededGroupRenderers(scene, "Zone_Dressing/Billboard_Prop", SupersededBillboardPrimitives);

            // 3b. Wave 4/5 City_B Interior Showcase Props (Blue Lantern Jukebox, Tap Tower, Registers, Motel & Bar Seating)
            placed += PlaceModel(scene, root.transform, "Prop_Hero_Jukebox.obj", "Hero_BarJukebox", new Vector3(89.35f, 0.10f, 19.95f), -90f, 1f, mats);
            int hiddenJuke = HideSupersededGroupRenderers(scene, "Zone_Bar", SupersededCityBJukeboxPrimitives);
            placed += PlaceModel(scene, root.transform, "Prop_Hero_BarTapTower.obj", "Hero_BarTapTower", new Vector3(78.5f, 1.28f, 14.55f), 0f, 1f, mats);
            placed += PlaceModel(scene, root.transform, "Prop_Hero_CashRegister.obj", "Hero_BarRegister", new Vector3(82.0f, 1.28f, 14.55f), 0f, 1f, mats);
            placed += PlaceModel(scene, root.transform, "Prop_Hero_CashRegister.obj", "Hero_HardwareRegister", new Vector3(53.4f, 1.22f, 10.55f), 0f, 1f, mats);

            // Wave 5: City_B Room 1 Motel Interior Hero Furniture
            Transform motelGrpB = new GameObject("Hero_MotelInterior").transform;
            motelGrpB.SetParent(root.transform, false);
            placed += PlaceModel(scene, motelGrpB, "Prop_Hero_MotelBed.obj", "Hero_MotelBed", new Vector3(74.20f, 0.10f, 54.40f), 0f, 1f, mats);
            placed += PlaceModel(scene, motelGrpB, "Prop_Hero_NightstandLamp.obj", "Hero_MotelNightstandLamp", new Vector3(74.40f, 0.10f, 52.80f), 180f, 1f, mats);
            placed += PlaceModel(scene, motelGrpB, "Prop_Hero_MotelDresser.obj", "Hero_MotelDresser", new Vector3(70.60f, 0.10f, 52.70f), 90f, 1f, mats);
            placed += PlaceModel(scene, motelGrpB, "Prop_Hero_MotelRug.obj", "Hero_MotelRug", new Vector3(72.45f, 0.105f, 53.70f), 0f, 1f, mats);
            placed += PlaceModel(scene, motelGrpB, "Prop_Hero_WallFrame.obj", "Hero_MotelWallArt", new Vector3(72.45f, 1.72f, 55.74f), 0f, 1f, mats);
            int hiddenMotelB = HideSupersededGroupRenderers(scene, "Zone_Motel", SupersededMotelPrimitives);

            // Wave 5: Blue Lantern Bar Stools + Pedestal Pub Tables & Chairs
            Transform barSeatGrpB = new GameObject("Hero_BarSeating").transform;
            barSeatGrpB.SetParent(root.transform, false);
            float[] barStoolX = { 75.4f, 77.4f, 79.4f };
            for (int i = 0; i < barStoolX.Length; i++)
                placed += PlaceModel(scene, barSeatGrpB, "Prop_Hero_BarStool.obj", "Hero_BarStool_" + (i + 1), new Vector3(barStoolX[i], 0.10f, 15.45f), i * 30f, 1f, mats);
            float[] barTableX = { 70.5f, 87.5f };
            for (int i = 0; i < barTableX.Length; i++)
            {
                placed += PlaceModel(scene, barSeatGrpB, "Prop_Hero_PubTable.obj", "Hero_BarTable_" + (i + 1), new Vector3(barTableX[i], 0.10f, 19.4f), 0f, 1f, mats);
                placed += PlaceModel(scene, barSeatGrpB, "Prop_Hero_PubChair.obj", "Hero_BarTable_" + (i + 1) + "_ChairA", new Vector3(barTableX[i] - 0.80f, 0.10f, 19.4f), 90f, 1f, mats);
                placed += PlaceModel(scene, barSeatGrpB, "Prop_Hero_PubChair.obj", "Hero_BarTable_" + (i + 1) + "_ChairB", new Vector3(barTableX[i] + 0.80f, 0.10f, 19.4f), -90f, 1f, mats);
            }
            int hiddenBarSeatB = HideSupersededGroupRenderers(scene, "Zone_Bar", SupersededCityBBarSeatingPrimitives);

            // Wave 6: City_B Articulated 6-Panel Hero Doors (hinge edge at local X=0, StaticEditorFlags=0 for DoorFeel!)
            Transform doorsGrpB = new GameObject("Hero_Doors").transform;
            doorsGrpB.SetParent(root.transform, false);
            placed += PlaceDynamicModel(scene, doorsGrpB, "Prop_Hero_DoorLeaf.obj", "Hero_Door_MotelRoom1", new Vector3(72.00f, 0.10f, 50.10f), -72f, new Vector3(1.00f, 1.00f, 1.00f), mats);
            placed += PlaceDynamicModel(scene, doorsGrpB, "Prop_Hero_DoorLeaf.obj", "Hero_Door_Bar", new Vector3(68.10f, 0.10f, 22.02f), 0f, new Vector3(1.05f, 1.00f, 1.00f), mats);
            placed += PlaceDynamicModel(scene, doorsGrpB, "Prop_Hero_DoorLeaf.obj", "Hero_Door_Hardware_L", new Vector3(48.75f, 0.10f, 22.02f), 180f, new Vector3(1.20f, 1.11f, 1.00f), mats);
            placed += PlaceDynamicModel(scene, doorsGrpB, "Prop_Hero_DoorLeaf.obj", "Hero_Door_Hardware_R", new Vector3(51.25f, 0.10f, 22.02f), 0f, new Vector3(1.20f, 1.11f, 1.00f), mats);
            placed += PlaceDynamicModel(scene, doorsGrpB, "Prop_Hero_DoorLeaf.obj", "Hero_Door_StorefrontService", new Vector3(31.40f, 0.10f, 21.99f), 0f, new Vector3(1.10f, 0.98f, 1.00f), mats);
            int hiddenDoorsB = HideSupersededGroupRenderers(scene, "Zone_Bar", SupersededCityBBarDoors)
                + HideSupersededGroupRenderers(scene, "Zone_HardwareStore", SupersededHardwareDoors)
                + HideSupersededGroupRenderers(scene, "Zone_Storefront", SupersededCityBStorefrontDoors);

            // Wave 6: City_B Hero Exterior & Street Props (Motel Vending/ICE + Hooded Trash Cans)
            Transform extGrpB = new GameObject("Hero_StreetAmenities").transform;
            extGrpB.SetParent(root.transform, false);
            placed += PlaceModel(scene, extGrpB, "Prop_Hero_VendingMachine.obj", "Hero_MotelVending", new Vector3(76.05f, 0.10f, 49.60f), 0f, 1f, mats);
            placed += PlaceModel(scene, extGrpB, "Prop_Hero_IceBox.obj", "Hero_MotelIceBox", new Vector3(91.05f, 0.10f, 49.60f), 0f, 1f, mats);
            placed += PlaceModel(scene, extGrpB, "Prop_Hero_TrashCan.obj", "Hero_TrashCan_1", new Vector3(40.0f, 0.10f, 23.30f), 0f, 1f, mats);
            placed += PlaceModel(scene, extGrpB, "Prop_Hero_TrashCan.obj", "Hero_TrashCan_2", new Vector3(64.0f, 0.10f, 36.70f), 180f, 1f, mats);
            int hiddenExtB = HideSupersededGroupRenderers(scene, "Zone_Motel", SupersededMotelWalkwayPrimitives)
                + HideSupersededGroupRenderers(scene, "Zone_Dressing", SupersededTrashCanPrimitives);

            // Wave 7: City_B Textured Hero Classic Sedan + sculpted closed motel doors + Blue Lantern & Red Mesa Billboard signs
            placed += PlaceModel(scene, extGrpB, "Prop_Hero_Sedan.obj", "Hero_MotelSedan", new Vector3(95.0f, 0.02f, 43.5f), 0f, 1f, mats);
            hiddenExtB += HideSupersededGroupRenderers(scene, "Zone_Motel", SupersededMotelParkedCar);
            int[] closedB = { 3, 5, 7 };
            for (int i = 0; i < closedB.Length; i++)
            {
                float cx = 70f + (closedB[i] - 0.5f) * 5f;
                placed += PlaceModelScaled(scene, doorsGrpB, "Prop_Hero_DoorLeaf.obj", "Hero_MotelClosedDoor_" + closedB[i],
                    new Vector3(cx - 0.45f, 0.10f, 49.98f), 0f, new Vector3(0.90f, 0.95f, 1.00f), mats);
            }
            hiddenDoorsB += HideSupersededGroupRenderers(scene, "Zone_Motel", SupersededCityBClosedMotelDoors);
            Transform signsGrpB = new GameObject("Hero_TexturedSigns").transform;
            signsGrpB.SetParent(root.transform, false);
            placed += PlaceSignQuad(signsGrpB, "Hero_Sign_BlueLanternRoof", mats["M_Sign_BlueLanternFace"], new Vector3(78.0f, 5.86f, 21.84f), 180f, 6.08f, 1.56f);
            placed += PlaceSignQuad(signsGrpB, "Hero_Sign_RedMesaBillboard", mats["M_Sign_RedMesaBillboard"], new Vector3(44.0f, 5.80f, 45.84f), 0f, 10.80f, 2.98f);
            placed += PlaceSignQuad(signsGrpB, "Hero_Sign_MotelPylon_F", mats["M_Sign_MotelFace"], new Vector3(71.5f, 4.78f, 40.2f) + Quaternion.Euler(0f, -10f, 0f) * new Vector3(0f, 0f, -0.26f), -10f, 1.52f, 2.75f);

            // 4. Red Mesa Motel Neon Pylon (motel is north-east X 70..110) + Blue Lantern Roof Sign (bar X 66..90) + Oak Barrels
            placed += PlaceModel(scene, root.transform, "Prop_Hero_MotelPylon.obj", "Hero_MotelPylon", new Vector3(71.5f, 0.10f, 40.2f), -10f, 1f, mats);
            placed += PlaceModel(scene, root.transform, "Prop_Hero_SpurRoofSign.obj", "Hero_BarRoofSign", new Vector3(78.0f, 4.55f, 21.5f), 0f, 1f, mats);
            Transform barrels = new GameObject("Hero_OakBarrels").transform;
            barrels.SetParent(root.transform, false);
            placed += PlaceModel(scene, barrels, "Prop_Hero_OakBarrel.obj", "OakBarrel_Alley_01", new Vector3(34.65f, 0.10f, 15.2f), 20f, 1f, mats);
            placed += PlaceModel(scene, barrels, "Prop_Hero_OakBarrel.obj", "OakBarrel_Bar_01", new Vector3(89.3f, 0.10f, 22.6f), 55f, 1f, mats);

            // 5. Street decals + desert perimeter poles
            placed += BuildStreetDecals(root.transform, decals, isCityB: true);
            Transform polesGroup = new GameObject("Highway_PowerPoles").transform;
            polesGroup.SetParent(root.transform, false);
            float[] xs = { -18f, -58f, -104f, 138f, 180f, 228f };
            for (int i = 0; i < xs.Length; i++)
            {
                placed += PlaceModel(scene, polesGroup, "Prop_Hero_PowerPole.obj", "Highway_Pole_" + (i + 1).ToString("00"),
                    new Vector3(xs[i], -0.05f, 38.2f), 90f, 1f, mats);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, CityBScenePath);
            Debug.Log("[HeroVisual] City_B (Red Mesa): placed " + placed + " hero objects/decals under " + RootName
                + ", hid still=" + hiddenStill + " tower=" + hiddenTower + " pump=" + hiddenPump + " bill=" + hiddenBill
                + " juke=" + hiddenJuke + " motel=" + hiddenMotelB + " barSeat=" + hiddenBarSeatB
                + " doors=" + hiddenDoorsB + " ext=" + hiddenExtB + "; saved=" + saved);
        }

        private static GameObject RecreateHeroRoot(Scene scene)
        {
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == RootName) UnityEngine.Object.DestroyImmediate(r);
            }
            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            return root;
        }

        private static int PlaceModel(Scene scene, Transform parent, string objFile, string name, Vector3 pos, float yaw, float scale, Dictionary<string, Material> mats)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "/" + objFile);
            if (asset == null)
            {
                Debug.LogWarning("[HeroVisual] missing model asset: " + ModelsFolder + "/" + objFile);
                return 0;
            }
            GameObject go = PrefabUtility.InstantiatePrefab(asset, scene) as GameObject;
            if (go == null) return 0;
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            AssignMaterialsByGroupName(go, mats);
            StripCollidersAndMarkStatic(go, HeroStaticFlags);
            return 1;
        }

        private static int PlaceDynamicModel(Scene scene, Transform parent, string objFile, string name, Vector3 pos, float yaw, Vector3 scale, Dictionary<string, Material> mats)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "/" + objFile);
            if (asset == null)
            {
                Debug.LogWarning("[HeroVisual] missing model asset: " + ModelsFolder + "/" + objFile);
                return 0;
            }
            GameObject go = PrefabUtility.InstantiatePrefab(asset, scene) as GameObject;
            if (go == null) return 0;
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            AssignMaterialsByGroupName(go, mats);
            StripCollidersAndMarkStatic(go, 0);
            return 1;
        }

        private static int PlaceModelScaled(Scene scene, Transform parent, string objFile, string name, Vector3 pos, float yaw, Vector3 scale, Dictionary<string, Material> mats)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "/" + objFile);
            if (asset == null) return 0;
            GameObject go = PrefabUtility.InstantiatePrefab(asset, scene) as GameObject;
            if (go == null) return 0;
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            AssignMaterialsByGroupName(go, mats);
            StripCollidersAndMarkStatic(go, HeroStaticFlags);
            return 1;
        }

        private static int PlaceSignQuad(Transform parent, string name, Material mat, Vector3 pos, float yaw, float width, float height)
        {
            if (mat == null) return 0;
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Collider c = go.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = new Vector3(width, height, 1f);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            go.layer = 0;
            GameObjectUtility.SetStaticEditorFlags(go, HeroStaticFlags);
            return 1;
        }

        private static int PlacePumpjackWithBeam(Scene scene, Transform parent, string name, Vector3 pos, float yaw, Dictionary<string, Material> mats)
        {
            GameObject baseAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "/Prop_Hero_Pumpjack.obj");
            if (baseAsset == null) return 0;
            GameObject rootGo = PrefabUtility.InstantiatePrefab(baseAsset, scene) as GameObject;
            if (rootGo == null) return 0;
            rootGo.name = name;
            rootGo.transform.SetParent(parent, false);
            rootGo.transform.position = pos;
            rootGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            rootGo.transform.localScale = Vector3.one;
            AssignMaterialsByGroupName(rootGo, mats);
            StripCollidersAndMarkStatic(rootGo, HeroStaticFlags);

            // Direct child "WalkingBeam" pivoted at Samson-post saddle (0.45, 5.45, 0), oriented with local +Z toward
            // wellhead (-X) so AmbientPumpjackMotion's Quaternion.AngleAxis(angle, Vector3.right) pitches the horsehead
            // up and down smoothly. Must NOT be BatchingStatic so runtime localRotation animates cleanly!
            GameObject beamAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "/Prop_Hero_Pumpjack_Beam.obj");
            if (beamAsset != null)
            {
                GameObject beamGo = PrefabUtility.InstantiatePrefab(beamAsset, scene) as GameObject;
                if (beamGo != null)
                {
                    beamGo.name = "WalkingBeam";
                    beamGo.transform.SetParent(rootGo.transform, false);
                    beamGo.transform.localPosition = new Vector3(0.45f, 5.45f, 0f);
                    beamGo.transform.localRotation = Quaternion.Euler(7.0f, -90f, 0f);
                    beamGo.transform.localScale = Vector3.one;
                    AssignMaterialsByGroupName(beamGo, mats);
                    StripCollidersAndMarkStatic(beamGo, 0);
                }
            }
            return 1;
        }

        private static int BuildStreetDecals(Transform parent, Dictionary<string, Material> decals, bool isCityB)
        {
            Transform grp = new GameObject("Street_Decals").transform;
            grp.SetParent(parent, false);
            int count = 0;

            // Manhole covers along Main Street asphalt (y = 0.038, +8 mm above road top 0.03)
            float[] mhX = { 16.5f, 38.0f, 62.5f, 88.0f };
            for (int i = 0; i < mhX.Length; i++)
            {
                count += PlaceDecalQuad(grp, "Decal_Manhole_" + (i + 1), decals["Manhole"],
                    new Vector3(mhX[i], 0.038f, (i % 2 == 0) ? 28.4f : 31.6f), 0.95f, 0.95f, i * 37f);
            }

            // Curb storm drain grates along north & south curbs
            Vector3[] drainPos =
            {
                new Vector3(24.5f, 0.037f, 24.55f),
                new Vector3(54.0f, 0.037f, 24.55f),
                new Vector3(41.0f, 0.037f, 35.45f),
                new Vector3(79.0f, 0.037f, 35.45f),
            };
            for (int i = 0; i < drainPos.Length; i++)
            {
                count += PlaceDecalQuad(grp, "Decal_DrainGrate_" + (i + 1), decals["DrainGrate"], drainPos[i], 1.15f, 0.65f, 0f);
            }

            // Feathered asphalt oil / grime stains (motel court, alley mouth, main street, car wash/storefront apron)
            Vector4[] oilSpecs = isCityB
                ? new[]
                {
                    new Vector4(82.0f, 43.0f, 2.2f, 15f),
                    new Vector4(36.0f, 22.8f, 1.8f, 45f),
                    new Vector4(51.0f, 27.5f, 2.5f, 110f),
                    new Vector4(76.0f, 26.8f, 2.0f, 200f),
                }
                : new[]
                {
                    new Vector4(20.0f, 43.2f, 2.2f, 18f),
                    new Vector4(32.0f, 22.6f, 1.7f, 65f),
                    new Vector4(47.5f, 27.2f, 2.4f, 125f),
                    new Vector4(73.0f, 25.0f, 2.6f, 210f),
                    new Vector4(14.5f, 26.8f, 2.0f, 300f),
                };
            for (int i = 0; i < oilSpecs.Length; i++)
            {
                Vector4 o = oilSpecs[i];
                float y = o.y > 37f ? 0.014f : (o.y < 24f ? 0.108f : 0.036f);
                count += PlaceDecalQuad(grp, "Decal_OilStain_" + (i + 1), decals["OilStain"],
                    new Vector3(o.x, y, o.y), o.z, o.z * 0.78f, o.w);
            }
            return count;
        }

        private static int PlaceDecalQuad(Transform parent, string name, Material mat, Vector3 pos, float sx, float sz, float yaw)
        {
            if (mat == null) return 0;
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Collider c = go.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            go.transform.localScale = new Vector3(sx, sz, 1f);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            go.layer = 0;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return 1;
        }

        private static int HideAllChildRenderers(Scene scene, string groupRelPath)
        {
            int hidden = 0;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Transform t = roots[r].transform.Find(groupRelPath);
                if (t == null) continue;
                MeshRenderer[] mrs = t.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    if (mrs[i].enabled) { mrs[i].enabled = false; EditorUtility.SetDirty(mrs[i]); }
                    hidden++;
                }
            }
            return hidden;
        }

        private static int HideSupersededGroupRenderers(Scene scene, string groupRelPath, string[] childNames)
        {
            int hidden = 0;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Transform t = roots[r].transform.Find(groupRelPath);
                if (t == null) continue;
                for (int i = 0; i < childNames.Length; i++)
                {
                    Transform child = t.Find(childNames[i]);
                    if (child == null) continue;
                    MeshRenderer mr = child.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        if (mr.enabled) { mr.enabled = false; EditorUtility.SetDirty(mr); }
                        hidden++;
                    }
                }
            }
            return hidden;
        }

        private static void ConfigureAllHeroModels(Dictionary<string, Material> mats)
        {
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_AlleyStill.obj", mats, 55f);
            ConfigureHeroModel(ModelsFolder + "/Env_Ashford_HorizonTerrain.obj", mats, 28f);
            ConfigureHeroModel(ModelsFolder + "/Env_CityB_RedMesaHorizon.obj", mats, 26f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_HeartlandTree.obj", mats, 22f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_PowerPole.obj", mats, 45f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_WaterTower.obj", mats, 45f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_MotelPylon.obj", mats, 35f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_SpurRoofSign.obj", mats, 35f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_OakBarrel.obj", mats, 55f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_GooseneckLamp.obj", mats, 55f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_Pumpjack.obj", mats, 40f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_Pumpjack_Beam.obj", mats, 40f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_Billboard.obj", mats, 35f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_Jukebox.obj", mats, 45f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_BarTapTower.obj", mats, 55f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_CashRegister.obj", mats, 40f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_MotelBed.obj", mats, 40f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_NightstandLamp.obj", mats, 50f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_MotelDresser.obj", mats, 35f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_MotelRug.obj", mats, 25f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_WallFrame.obj", mats, 25f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_BarStool.obj", mats, 55f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_PubTable.obj", mats, 50f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_PubChair.obj", mats, 35f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_DoorLeaf.obj", mats, 35f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_VendingMachine.obj", mats, 35f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_IceBox.obj", mats, 35f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_CarWashVacuum.obj", mats, 55f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_ChangeMachine.obj", mats, 35f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_TrashCan.obj", mats, 50f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_PickupTruck.obj", mats, 40f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_Sedan.obj", mats, 40f);
        }

        private static Dictionary<string, Material> BuildDecalMaterials()
        {
            Dictionary<string, Material> d = new Dictionary<string, Material>(StringComparer.Ordinal);
            Shader lit = Shader.Find(LitShaderName);
            string[] names = { "Manhole", "DrainGrate", "OilStain" };
            for (int i = 0; i < names.Length; i++)
            {
                string n = names[i];
                string basePath = DecalsTexFolder + "/T_Decal_" + n + "_Base.png";
                string nrmPath = DecalsTexFolder + "/T_Decal_" + n + "_Normal.png";
                string msPath = DecalsTexFolder + "/T_Decal_" + n + "_MetSmooth.png";
                ConfigureDecalTex(basePath, isNormal: false, srgb: true, alphaTrans: true);
                ConfigureDecalTex(nrmPath, isNormal: true, srgb: false, alphaTrans: false);
                ConfigureDecalTex(msPath, isNormal: false, srgb: false, alphaTrans: false);

                Material mat = EnsureMat("M_Decal_" + n, lit);
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture>(basePath));
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture>(nrmPath));
                mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture>(msPath));
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_BumpScale", n == "OilStain" ? 0.35f : 0.90f);
                mat.SetFloat("_Metallic", n == "OilStain" ? 0f : 0.65f);
                mat.SetFloat("_Smoothness", 1f);
                mat.SetFloat("_SmoothnessTextureChannel", 0f);
                mat.SetFloat("_Surface", 1f); // Transparent
                mat.SetFloat("_Blend", 0f);   // Alpha
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.renderQueue = 2990;
                EditorUtility.SetDirty(mat);
                d[n] = mat;
            }
            return d;
        }

        private static void ConfigureDecalTex(string assetPath, bool isNormal, bool srgb, bool alphaTrans)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return;
            bool dirty = false;
            TextureImporterType wt = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != wt) { ti.textureType = wt; dirty = true; }
            if (ti.sRGBTexture != (!isNormal && srgb)) { ti.sRGBTexture = (!isNormal && srgb); dirty = true; }
            if (ti.alphaIsTransparency != alphaTrans) { ti.alphaIsTransparency = alphaTrans; dirty = true; }
            if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
            if (ti.maxTextureSize != 512) { ti.maxTextureSize = 512; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }

        private static Dictionary<string, Material> BuildHeroMaterials()
        {
            Dictionary<string, Material> d = new Dictionary<string, Material>(StringComparer.Ordinal);
            Shader lit = Shader.Find(LitShaderName);
            Shader glow = Shader.Find(EmissiveShaderName);
            if (glow == null) glow = lit;

            // Still materials
            d["M_Still_Copper"]   = MakePbrMat("M_Still_Copper",   lit, Hex("#B86238"), "Proc",  "MetalRust", 2f, 2f, 0.72f, 0.75f, 0.92f, useProc: true);
            d["M_Still_Brass"]    = MakePbrMat("M_Still_Brass",    lit, Hex("#C89B44"), "Micro", "Metal",     3f, 3f, 0.80f, 0.40f, 0.78f, useProc: false);
            d["M_Still_Iron"]     = MakePbrMat("M_Still_Iron",     lit, Hex("#3A3D42"), "Micro", "Metal",     3f, 3f, 0.70f, 0.55f, 0.52f, useProc: false);
            d["M_Still_Dial"]     = MakePbrMat("M_Still_Dial",     lit, Hex("#D0C9BA"), "Micro", "Surface",   2f, 2f, 0.00f, 0.15f, 0.55f, useProc: false);
            d["M_Still_Concrete"] = MakePbrMat("M_Still_Concrete", lit, Hex("#8E877D"), "Proc",  "Sidewalk",  2f, 2f, 0.00f, 0.85f, 0.90f, useProc: true);
            d["M_Still_Wood"]     = MakePbrMat("M_Still_Wood",     lit, Hex("#7B5738"), "Proc",  "Wood",      2f, 2f, 0.00f, 0.85f, 0.95f, useProc: true);
            d["M_Still_WoodDark"] = MakePbrMat("M_Still_WoodDark", lit, Hex("#473221"), "Proc",  "Wood",      2f, 2f, 0.00f, 0.80f, 0.90f, useProc: true);
            d["M_Still_Glass"]    = MakePbrMat("M_Still_Glass",    lit, Hex("#B47A38"), "Micro", "Surface",   2f, 2f, 0.00f, 0.12f, 0.82f, useProc: false);
            d["M_Still_Ember"]    = MakeGlowMat("M_Still_Ember",   glow, Hex("#FF7B2E"), 2.0f);

            // Ashford Horizon & Landmarks
            d["M_Horizon_Plains"] = MakePbrMat("M_Horizon_Plains", lit, Hex("#8A6E56"), "Proc", "DustGround", 2.5f, 2.5f, 0.0f, 0.75f, 0.90f, useProc: true);
            d["M_Horizon_Mesa"]   = MakePbrMat("M_Horizon_Mesa",   lit, Hex("#7A5243"), "Proc", "Stucco",     1.5f, 1.5f, 0.0f, 0.85f, 0.85f, useProc: true);
            d["M_Horizon_Road"]   = MakePbrMat("M_Horizon_Road",   lit, new Color(0.50f, 0.49f, 0.50f, 1f), "Proc", "Asphalt", 2.0f, 2.0f, 0.0f, 0.95f, 0.95f, useProc: true);
            d["M_Horizon_Silo"]   = MakePbrMat("M_Horizon_Silo",   lit, Hex("#8C8B88"), "Proc", "Corrugated", 1.0f, 1.0f, 0.55f, 0.75f, 0.85f, useProc: true);

            // City_B Red Mesa Desert Horizon
            d["M_RedMesa_Sand"]   = MakePbrMat("M_RedMesa_Sand",   lit, Hex("#9C5E44"), "Proc", "DustGround", 2.5f, 2.5f, 0.0f, 0.80f, 0.85f, useProc: true);
            d["M_RedMesa_Cliff"]  = MakePbrMat("M_RedMesa_Cliff",  lit, Hex("#863E2E"), "Proc", "Brick",      1.0f, 1.0f, 0.0f, 0.90f, 0.80f, useProc: true);

            // Water Tower, Motel Pylon, Spur Roof Sign & Lamps
            d["M_Tower_Concrete"] = MakePbrMat("M_Tower_Concrete", lit, Hex("#847F76"), "Proc",  "Sidewalk",    2f, 2f, 0.00f, 0.85f, 0.85f, useProc: true);
            d["M_Tower_Steel"]    = MakePbrMat("M_Tower_Steel",    lit, Hex("#3E434A"), "Micro", "Metal",       3f, 3f, 0.75f, 0.45f, 0.52f, useProc: false);
            d["M_Tower_Rust"]     = MakePbrMat("M_Tower_Rust",     lit, Hex("#7E4936"), "Proc",  "MetalRust",   2f, 2f, 0.55f, 0.85f, 0.85f, useProc: true);
            d["M_Tower_Wood"]     = MakePbrMat("M_Tower_Wood",     lit, Hex("#6F543C"), "Proc",  "Wood",        2f, 2f, 0.00f, 0.85f, 0.85f, useProc: true);
            d["M_Tower_TankWood"] = MakePbrMat("M_Tower_TankWood", lit, Hex("#88684D"), "Proc",  "Siding",      2f, 2f, 0.00f, 0.90f, 0.85f, useProc: true);
            d["M_Tower_Roof"]     = MakePbrMat("M_Tower_Roof",     lit, Hex("#4C4648"), "Proc",  "RoofShingle", 2f, 2f, 0.00f, 0.90f, 0.85f, useProc: true);
            d["M_Sign_Frame"]     = MakePbrMat("M_Sign_Frame",     lit, Hex("#7A342B"), "Micro", "Metal",       2f, 2f, 0.45f, 0.35f, 0.48f, useProc: false);
            d["M_Sign_NeonWarm"]  = MakeGlowMat("M_Sign_NeonWarm",   glow, Hex("#FFB05A"), 1.45f);
            d["M_Sign_NeonAccent"] = MakeGlowMat("M_Sign_NeonAccent", glow, Hex("#FF5C58"), 1.45f);

            // Trees & Utility Poles
            d["M_Tree_Bark"]       = MakePbrMat("M_Tree_Bark",       lit, Hex("#5C4634"), "Proc",  "Wood",    2f, 2f, 0.0f, 0.95f, 0.85f, useProc: true);
            d["M_Tree_CanopyMain"] = MakePbrMat("M_Tree_CanopyMain", lit, Hex("#46593C"), "Micro", "Surface", 2f, 2f, 0.0f, 0.35f, 0.24f, useProc: false);
            d["M_Tree_CanopyAlt"]  = MakePbrMat("M_Tree_CanopyAlt",  lit, Hex("#5C6B42"), "Micro", "Surface", 2f, 2f, 0.0f, 0.35f, 0.22f, useProc: false);
            d["M_Pole_Wood"]       = MakePbrMat("M_Pole_Wood",       lit, Hex("#614B38"), "Proc",  "Wood",    1.5f, 1.5f, 0.0f, 0.85f, 0.85f, useProc: true);
            d["M_Pole_Metal"]      = MakePbrMat("M_Pole_Metal",      lit, Hex("#5A5E64"), "Micro", "Metal",   2f,   2f,   0.7f, 0.45f, 0.60f, useProc: false);
            d["M_Pole_Ceramic"]    = MakePbrMat("M_Pole_Ceramic",    lit, Hex("#9FA8A6"), "Micro", "Surface", 2f,   2f,   0.0f, 0.15f, 0.72f, useProc: false);

            // Wave 5: Hero Interior PBR Materials (Motel Room & Bar Seating)
            d["M_Hero_Chrome"]     = MakePbrMat("M_Hero_Chrome",     lit, Hex("#D2D7DE"), "Micro", "Metal",   3f, 3f, 0.90f, 0.18f, 0.82f, useProc: false);
            d["M_Hero_RedVinyl"]   = MakePbrMat("M_Hero_RedVinyl",   lit, Hex("#8E1E24"), "Micro", "Fabric",  3f, 3f, 0.02f, 0.42f, 0.56f, useProc: false);
            d["M_Hero_LinenWhite"] = MakePbrMat("M_Hero_LinenWhite", lit, Hex("#E4DDD0"), "Micro", "Fabric",  4f, 4f, 0.00f, 0.48f, 0.18f, useProc: false);
            d["M_Hero_Quilt"]      = MakePbrMat("M_Hero_Quilt",      lit, Hex("#6E2B25"), "Micro", "Fabric",  4f, 4f, 0.00f, 0.58f, 0.20f, useProc: false);
            d["M_Hero_RugNavy"]    = MakePbrMat("M_Hero_RugNavy",    lit, Hex("#293A4C"), "Micro", "Fabric",  4f, 4f, 0.00f, 0.65f, 0.16f, useProc: false);
            d["M_Hero_Walnut"]     = MakePbrMat("M_Hero_Walnut",     lit, Hex("#4C3120"), "Micro", "Wood",    2f, 2f, 0.00f, 0.55f, 0.36f, useProc: false);
            d["M_Hero_CrtGlass"]   = MakePbrMat("M_Hero_CrtGlass",   lit, Hex("#161D20"), "Micro", "Surface", 2f, 2f, 0.15f, 0.08f, 0.85f, useProc: false);
            Material artMat = MakePbrMat("M_Hero_ArtCanvas", lit, Color.white, "Micro", "Fabric", 3f, 3f, 0.00f, 0.22f, 0.20f, useProc: false);
            Texture artTex = LoadSignTex("T_Sign_ArtSunset.png");
            if (artTex != null) { artMat.SetTexture("_BaseMap", artTex); artMat.SetTextureScale("_BaseMap", Vector2.one); }
            EditorUtility.SetDirty(artMat);
            d["M_Hero_ArtCanvas"] = artMat;

            // Wave 7: Textured Automotive PBR Hero Materials
            d["M_Car_Maroon"]    = MakeVehicleMat("M_Car_Maroon", lit, Hex("#6B2426"), "Paint",  1.5f, 0.45f, 0.45f, 0.92f);
            d["M_Car_Teal"]      = MakeVehicleMat("M_Car_Teal",   lit, Hex("#2D565C"), "Paint",  1.5f, 0.45f, 0.45f, 0.92f);
            d["M_Car_Tire"]      = MakeVehicleMat("M_Car_Tire",   lit, Color.white,    "Tire",   2.0f, 0.00f, 0.85f, 0.45f);
            d["M_Car_Grille"]    = MakeVehicleMat("M_Car_Grille", lit, Color.white,    "Grille", 1.5f, 0.85f, 0.90f, 0.85f);
            d["M_Car_Glass"]     = MakeVehicleMat("M_Car_Glass",  lit, Color.white,    "Glass",  1.0f, 0.15f, 0.08f, 0.95f);
            d["M_Car_Headlight"] = MakeGlowMat("M_Car_Headlight", glow, Hex("#FFE6B0"), 1.65f);
            d["M_Car_Taillight"] = MakeGlowMat("M_Car_Taillight", glow, Hex("#FF2E2A"), 1.45f);

            // Wave 7: Retro Weathered Neon & Billboard Sign Materials
            d["M_Sign_SpurFace"]         = MakeSignMat("M_Sign_SpurFace",         lit, "T_Sign_SpurMarquee.png",        0.55f);
            d["M_Sign_BlueLanternFace"]  = MakeSignMat("M_Sign_BlueLanternFace",  lit, "T_Sign_BlueLanternMarquee.png", 0.55f);
            d["M_Sign_MotelFace"]        = MakeSignMat("M_Sign_MotelFace",        lit, "T_Sign_MotelNeon.png",          0.55f);
            d["M_Sign_CarWashFace"]      = MakeSignMat("M_Sign_CarWashFace",      lit, "T_Sign_CarWashMarquee.png",     0.25f);
            d["M_Sign_RedMesaBillboard"] = MakeSignMat("M_Sign_RedMesaBillboard", lit, "T_Sign_BillboardRedMesa.png",   0.18f);
            Material shade = MakePbrMat("M_Hero_LampShade", lit, Hex("#F2E4C8"), "Micro", "Fabric", 3f, 3f, 0.00f, 0.28f, 0.20f, useProc: false);
            shade.EnableKeyword("_EMISSION");
            shade.SetColor("_EmissionColor", Hex("#FFCF82") * 0.65f);
            EditorUtility.SetDirty(shade);
            d["M_Hero_LampShade"] = shade;

            return d;
        }

        private static Material MakeGlowMat(string name, Shader glow, Color c, float hdrMult)
        {
            Material mat = EnsureMat(name, glow);
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", c * hdrMult);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c * hdrMult);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture LoadSignTex(string file)
        {
            string p = SignsTexFolder + "/" + file;
            TextureImporter ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti != null)
            {
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
                if (!ti.sRGBTexture) { ti.sRGBTexture = true; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
                if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture>(p);
        }

        private static Material MakeSignMat(string name, Shader lit, string file, float emitIntensity)
        {
            Material mat = EnsureMat(name, lit);
            Texture tex = LoadSignTex(file);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", Vector2.one);
            mat.SetFloat("_Metallic", 0.05f);
            mat.SetFloat("_Smoothness", 0.35f);
            if (emitIntensity > 0.01f && tex != null)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", tex);
                mat.SetColor("_EmissionColor", Color.white * emitIntensity);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material MakeVehicleMat(string name, Shader lit, Color tint, string kind, float tile, float metallic, float bumpScale, float smooth)
        {
            Material mat = EnsureMat(name, lit);
            mat.SetColor("_BaseColor", tint);
            Texture baseTex = AssetDatabase.LoadAssetAtPath<Texture>(VehiclesTexFolder + "/T_Car_" + kind + "_Base.png");
            Texture nrmTex  = AssetDatabase.LoadAssetAtPath<Texture>(VehiclesTexFolder + "/T_Car_" + kind + "_Normal.png");
            Texture msTex   = AssetDatabase.LoadAssetAtPath<Texture>(VehiclesTexFolder + "/T_Car_" + kind + "_MetSmooth.png");
            Texture occTex  = AssetDatabase.LoadAssetAtPath<Texture>(VehiclesTexFolder + "/T_Car_" + kind + "_Occ.png");
            if (baseTex != null) { mat.SetTexture("_BaseMap", baseTex); mat.SetTextureScale("_BaseMap", new Vector2(tile, tile)); }
            if (nrmTex != null)
            {
                mat.SetTexture("_BumpMap", nrmTex);
                mat.SetTextureScale("_BumpMap", new Vector2(tile, tile));
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (occTex != null)
            {
                mat.SetTexture("_OcclusionMap", occTex);
                mat.SetFloat("_OcclusionStrength", 0.85f);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            if (msTex != null)
            {
                mat.SetTexture("_MetallicGlossMap", msTex);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_SmoothnessTextureChannel", 0f);
            }
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_WorkflowMode", 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material MakePbrMat(string name, Shader lit, Color tint, string folderKind, string surfaceName,
            float tileX, float tileY, float metallic, float bumpScale, float smoothScale, bool useProc)
        {
            Material mat = EnsureMat(name, lit);
            mat.SetColor("_BaseColor", tint);

            string folder = useProc ? ProcFolder : MicroFolder;
            string prefix = useProc ? "T_PN_" : "T_Micro_";
            Texture baseTex = useProc ? AssetDatabase.LoadAssetAtPath<Texture>(folder + "/" + prefix + surfaceName + "_Base.png") : null;
            Texture nrmTex = AssetDatabase.LoadAssetAtPath<Texture>(folder + "/" + prefix + surfaceName + "_Normal.png");
            Texture msTex = AssetDatabase.LoadAssetAtPath<Texture>(folder + "/" + prefix + surfaceName + "_MetSmooth.png");
            Texture occTex = AssetDatabase.LoadAssetAtPath<Texture>(folder + "/" + prefix + surfaceName + "_Occ.png");

            mat.SetTexture("_BaseMap", baseTex);
            mat.SetTextureScale("_BaseMap", new Vector2(tileX, tileY));
            if (nrmTex != null)
            {
                mat.SetTexture("_BumpMap", nrmTex);
                mat.SetTextureScale("_BumpMap", new Vector2(tileX, tileY));
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (occTex != null)
            {
                mat.SetTexture("_OcclusionMap", occTex);
                mat.SetFloat("_OcclusionStrength", 0.85f);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            if (msTex != null)
            {
                mat.SetTexture("_MetallicGlossMap", msTex);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_SmoothnessTextureChannel", 0f);
            }
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothScale);
            mat.SetFloat("_WorkflowMode", 1f);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_EnvironmentReflections", 1f);
            mat.SetFloat("_ReceiveShadows", 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureMat(string name, Shader sh)
        {
            string path = HeroMatFolder + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh);
                mat.name = name;
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != sh)
            {
                mat.shader = sh;
            }
            return mat;
        }

        private static void ConfigureHeroModel(string assetPath, Dictionary<string, Material> mats, float smoothingAngle)
        {
            ModelImporter imp = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (imp == null) return;
            imp.importAnimation = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importBlendShapes = false;
            imp.isReadable = false;
            imp.generateSecondaryUV = true;
            imp.meshCompression = ModelImporterMeshCompression.Medium;
            imp.importNormals = ModelImporterNormals.Calculate;
            imp.normalSmoothingAngle = smoothingAngle;
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            imp.materialLocation = ModelImporterMaterialLocation.InPrefab;

            foreach (KeyValuePair<string, Material> kv in mats)
            {
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            }
            imp.SaveAndReimport();
        }

        private static void AssignMaterialsByGroupName(GameObject go, Dictionary<string, Material> mats)
        {
            MeshRenderer[] mrs = go.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                MeshRenderer mr = mrs[i];
                string n = mr.gameObject.name;
                Material matched = null;
                foreach (KeyValuePair<string, Material> kv in mats)
                {
                    if (n.EndsWith("_" + kv.Key, StringComparison.Ordinal) || n == kv.Key)
                    {
                        matched = kv.Value;
                        break;
                    }
                }
                if (matched != null)
                {
                    Material[] arr = new Material[Mathf.Max(1, mr.sharedMaterials.Length)];
                    for (int s = 0; s < arr.Length; s++) arr[s] = matched;
                    mr.sharedMaterials = arr;
                    EditorUtility.SetDirty(mr);
                }
            }
        }

        private static void StripCollidersAndMarkStatic(GameObject go, StaticEditorFlags flags)
        {
            Collider[] cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) UnityEngine.Object.DestroyImmediate(cols[i]);
            Transform[] all = go.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                all[i].gameObject.layer = 0;
                GameObjectUtility.SetStaticEditorFlags(all[i].gameObject, flags);
            }
        }

        private static Color Hex(string hex)
        {
            Color c;
            return ColorUtility.TryParseHtmlString(hex, out c) ? c : Color.magenta;
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            string[] parts = assetFolder.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
