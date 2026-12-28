// StoreFurnitureBuilder.cs - UNDERLORD: interior furniture for the enterable stores (user: "add furniture inside the stores").
// Menu: Underlord/Add Store Furniture  (Underlord.EditorTools.StoreFurnitureBuilder.Build)
//
// Adds a scene root "Store_Furniture" (destroyed + rebuilt on every run -> idempotent) with low-poly, collider-bearing
// furniture built from Unity primitives + the existing Kit_/Ashford_/CityB_ materials (+ four small Furniture_ materials
// created on demand): tall shelf units, double-sided gondola shelves, paint tables with cans, crate/pallet stacks,
// basket stacks, step ladders, hand truck, door mat, wall tool rack (Ashford Hardware + City_B Hardware); booths, a pool
// table, kegs, dartboard, coat rack, wall signs, bench (Ashford Rusty Spur); booths/pool/kegs/dartboard/bench for City_B's
// bar (The Blue Lantern). Everything is placed on free floor measured from the greybox SPEC constants so the existing
// props (counters, back shelves, barrels, displays, stools, tables, jukebox, crates) and the doors / walk paths stay clear.
// Furniture is non-static (realtime lights + ambient light it; no lightmap rebake needed).
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Underlord.EditorTools
{
    public static class StoreFurnitureBuilder
    {
        public const string RootName = "Store_Furniture";
        private const string MatDir = "Assets/_Project/Art/Materials";
        private const string FurnMatDir = "Assets/_Project/Art/Materials/Furniture";
        private const string AshfordScene = "Assets/_Project/Scenes/City_Ashford.unity";
        private const string CityBScene = "Assets/_Project/Scenes/City_B.unity";
        private const float F = 0.10f;   // SlabTop: floor height in both scenes

        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        private static Shader _lit;

        [MenuItem("Underlord/Add Store Furniture")]
        public static void Build()
        {
            BuildScene(AshfordScene, false);
            BuildScene(CityBScene, true);
            AssetDatabase.SaveAssets();
            Debug.Log("[StoreFurniture] built furniture in City_Ashford and City_B");
        }

        public static void BuildAshford() { BuildScene(AshfordScene, false); }
        public static void BuildCityB() { BuildScene(CityBScene, true); }

        private static void BuildScene(string scenePath, bool cityB)
        {
            Mats.Clear();
            _lit = Shader.Find("Universal Render Pipeline/Lit");
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            GameObject old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            Transform root = new GameObject(RootName).transform;
            root.position = Vector3.zero;

            if (!cityB)
            {
                AshfordHardware(root);
                AshfordSpur(root);
            }
            else
            {
                CityBHardware(root);
                CityBBar(root);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            bool ok = EditorSceneManager.SaveScene(scene, scenePath);
            int n = root.GetComponentsInChildren<Transform>(true).Length - 1;
            Debug.Log("[StoreFurniture] " + System.IO.Path.GetFileNameWithoutExtension(scenePath) + ": " + n + " furniture parts under " + RootName + " (saved " + ok + ")");
        }

        // =====================================================================================================
        //  Layouts
        // =====================================================================================================

        // Ashford Hardware Store: interior x 34.25..57.75, z 4.25..21.75. Existing: back shelves z 4.35..4.95 (x 35.2..56.8),
        // barrels west wall x 34.85 z 12.6..19.8, counter x 41..51 z 10.2..10.9, displays (37.6..39.2 / 52.8..54.4, z 15..16.6),
        // door x 44.75..47.25 at z 22.
        private static void AshfordHardware(Transform root)
        {
            Transform g = Group(root, "Ashford_Hardware_Furniture");
            // tall shelving against the east wall (x 57.75 inner)
            ShelfUnit(g, "HW_EastShelf_A", 57.08f, 57.68f, 5.6f, 8.6f, 2.1f, 4, 1);
            ShelfUnit(g, "HW_EastShelf_B", 57.08f, 57.68f, 9.4f, 12.4f, 2.1f, 4, 2);
            ShelfUnit(g, "HW_EastShelf_C", 57.08f, 57.68f, 17.2f, 20.6f, 2.1f, 4, 3);
            // double-sided gondola shelves in front of the back shelves (isles kept 1.65 m+)
            Gondola(g, "HW_Gondola_A", 41.6f, 44.4f, 6.6f, 7.2f, 1.55f);
            Gondola(g, "HW_Gondola_B", 47.6f, 50.4f, 6.6f, 7.2f, 1.55f);
            // SW corner crate stack + step ladder
            Crate(g, "HW_Crate_A", 35.2f, 5.4f, 1.05f, 0.95f, 0.8f, 0.70f, 0.62f);
            Crate(g, "HW_Crate_B", 36.4f, 5.5f, 0.9f, 0.9f, 0.65f, 0.80f, 0.62f);
            Crate(g, "HW_Crate_C", 35.55f, 5.55f, 0.6f, 0.55f, 0.5f, 0.70f, 1.25f);
            StepLadder(g, "HW_Ladder", 35.45f, 9.6f, 0.95f);
            // paint corner: table with cans + floor stacks (SW front)
            PaintTable(g, "HW_PaintTable", 37.3f, 18.9f, 1.9f, 1.0f, 0.86f);
            PaintCanStack(g, "HW_PaintStack_A", 38.9f, 18.6f, 3);
            PaintCanStack(g, "HW_PaintStack_B", 38.9f, 19.4f, 2);
            // pallet with cartons (SE front corner)
            Pallet(g, "HW_Pallet", 54.9f, 19.4f, 1.25f, 1.25f, 3);
            // shopping baskets beside the door + door mat + hand truck
            BasketStack(g, "HW_Baskets", 43.95f, 20.9f, 3);
            Part(g, "HW_DoorMat", PrimitiveType.Cube, 46.0f, F + 0.012f, 21.0f, 2.0f, 0.02f, 1.2f, "Kit_Trim_Dark", false);
            Dolly(g, "HW_Dolly", 48.0f, 21.1f);
            // wall tool rack on the west wall between the back shelves and the barrels
            ToolRack(g, "HW_ToolRack", 34.29f, 10.0f, 12.4f, 1.25f, 2.25f, true);
            // details: cash-wrap dressing on the counter, shelf clutter, wall clock + posters, mop bucket, floor cans
            CounterDetails(g, "HW_CounterDetails", 41.45f, 1.22f, 10.55f);
            ShelfClutter(g, "HW_BackShelfClutter", 44.2f, 47.8f, 2.31f, 4.65f, 11, 5);
            ShelfClutter(g, "HW_DisplayClutter", 52.9f, 54.3f, 0.95f, 15.8f, 12, 2);
            WallClock(g, "HW_Clock", 55.4f, 3.55f, 4.28f, false);
            FramedPoster(g, "HW_Poster_A", 34.31f, 3.2f, 8.4f, 1.1f, 1.4f, "Furniture_Blue", true);
            FramedPoster(g, "HW_Poster_B", 34.31f, 2.9f, 15.0f, 1.2f, 1.0f, "Furniture_Red", true);
            FramedPoster(g, "HW_Poster_C", 57.72f, 3.1f, 14.6f, 1.2f, 1.2f, "Furniture_Green", false);
            MopBucket(g, "HW_MopBucket", 36.4f, 20.9f);
            Cyl(g, "HW_FloorCan_A", 49.7f, F, 19.6f, 0.09f, 0.14f, "Furniture_Red");
            Cyl(g, "HW_FloorCan_B", 36.7f, F, 17.6f, 0.09f, 0.14f, "Furniture_Blue");
        }

        // Ashford Rusty Spur: front bar x 6.25..29.75, z 11.1..21.75 (counter x 10..22 z 14.2..15.0, stools x 11.4/13.4/15.4/18.6
        // z 15.45, tables x 11/15.5/20 z ~19.4 + chairs, jukebox x 6.3..7.1 z 19.6..20.3, backbar x 10.5..22.5 z 11.1..11.75,
        // door x 26.6..27.7 z 22); back room z 2.25..10.9 (shelves x 9..13 & 14..18 z 2.35..2.95, crates x 22.5..26.4 z 5..6.1,
        // desk x 27.6..29.6 z 3.0..3.8).
        private static void AshfordSpur(Transform root)
        {
            Transform g = Group(root, "Ashford_Spur_Furniture");
            // booth in the west corner (front bar, south of the backbar / north of the jukebox)
            Booth(g, "Spur_Booth_West", 6.28f, 8.0f, 12.3f, 14.9f);
            // pool table between the counter and the front tables (west-centre)
            PoolTable(g, "Spur_PoolTable", 8.75f, 17.3f, 2.3f, 1.25f);
            // kegs beside the bar's east end
            Barrel(g, "Spur_Keg_A", 22.85f, 15.75f, 0.28f, 0.78f, "Kit_Metal_Rust");
            Barrel(g, "Spur_Keg_B", 23.0f, 16.55f, 0.28f, 0.78f, "Kit_Metal_Rust");
            Barrel(g, "Spur_Keg_C", 22.85f, 16.35f, 0.28f, 0.78f, "Kit_Wood_Dark", 0.78f);
            // dartboard on the free piece of the partition wall (west of the backbar)
            Dartboard(g, "Spur_Dartboard", 8.3f, 11.1f, 1.85f);
            // coat rack at the east corner beside the door
            CoatRack(g, "Spur_CoatRack", 29.0f, 21.0f);
            // bench along the front wall between the back-room door and the front door
            Bench(g, "Spur_Bench", 22.9f, 25.7f, 21.62f, true);
            // small wall signs on the west wall
            WallSign(g, "Spur_WallSign_A", 6.28f, 16.4f, 2.55f, true, 0.85f, 0.55f, "Ashford_Accent_Dust");
            WallSign(g, "Spur_WallSign_B", 6.28f, 17.55f, 2.45f, true, 0.85f, 0.55f, "Ashford_Accent_Rust");
            // crate stack by the back-room corner
            Crate(g, "Spur_FrontCrate_A", 28.35f, 12.2f, 0.85f, 0.85f, 0.65f, 0.70f, 0.62f);
            Crate(g, "Spur_FrontCrate_B", 28.4f, 13.15f, 0.8f, 0.8f, 0.55f, 0.75f, 0.62f);
            // back room: kegs under the shelves + crate
            Barrel(g, "Spur_BackKeg_A", 19.4f, 2.65f, 0.28f, 0.78f, "Kit_Metal_Rust");
            Barrel(g, "Spur_BackKeg_B", 20.2f, 2.65f, 0.28f, 0.78f, "Kit_Metal_Rust");
            Barrel(g, "Spur_BackKeg_C", 21.0f, 2.65f, 0.28f, 0.78f, "Kit_Wood_Dark", 0.78f);
            Crate(g, "Spur_BackCrate", 19.6f, 8.6f, 1.0f, 0.9f, 0.7f, 0.70f, 0.62f);
            // small work table on the back-room west side
            Table(g, "Spur_BackTable", 11.2f, 7.2f, 1.7f, 0.9f, 0.84f);
            // details: bar taps, glass rows, table-top dressing, wall clock, posters, rug, mop bucket
            TapTower(g, "Spur_Taps", 17.2f, 1.30f, 14.55f);
            GlassRow(g, "Spur_BackbarBottles", 11.2f, 15.6f, 2.02f, 11.22f, 6, true);
            GlassRow(g, "Spur_BackbarGlasses", 16.2f, 18.6f, 1.57f, 11.22f, 5, false);
            GlassRow(g, "Spur_SpeedRail", 12.0f, 20.0f, 1.30f, 14.88f, 7, true);
            TableTopDecor(g, "Spur_TableDecor_A", 11.0f, 19.4f, 0.87f);
            TableTopDecor(g, "Spur_TableDecor_B", 15.5f, 19.6f, 0.87f);
            TableTopDecor(g, "Spur_TableDecor_C", 20.0f, 19.4f, 0.87f);
            WallClock(g, "Spur_Clock", 22.3f, 3.3f, 11.13f, false);
            FramedPoster(g, "Spur_Poster_A", 6.31f, 2.75f, 19.2f, 1.1f, 1.5f, "Furniture_Blue", true);
            FramedPoster(g, "Spur_Poster_B", 29.69f, 2.8f, 16.0f, 1.2f, 1.4f, "Furniture_Red", false);
            FramedPoster(g, "Spur_Poster_C", 29.69f, 2.6f, 18.4f, 1.0f, 1.2f, "Ashford_Accent_Dust", false);
            Rug(g, "Spur_Rug", 14.2f, 17.7f, 3.6f, 2.2f, "Furniture_Red");
            MopBucket(g, "Spur_MopBucket", 6.9f, 9.9f);
            Part(g, "Spur_Chalk", PrimitiveType.Cube, 9.3f, F + 0.88f, 17.05f, 0.05f, 0.05f, 0.05f, "Furniture_Chalk", false);
            Part(g, "Spur_BarTowel", PrimitiveType.Cube, 21.6f, 1.295f, 14.55f, 0.34f, 0.025f, 0.22f, "Furniture_Chalk", false);
            Part(g, "Spur_TipJar", PrimitiveType.Cylinder, 20.9f, 1.325f, 14.55f, 0.12f, 0.09f, 0.12f, "Kit_Glass_Dark", false, true);
        }

        // City_B Hardware Store: interior x 38.25..61.75, z 4.25..21.75. Existing: back shelves x 39.2..56, z 4.35..4.95,
        // barrels x 61.15 z 14.4/17.4, counter x 45..55 z 10.2..10.9, display x 41.6..43.2 z 15..16.6, door x 48.75..51.25.
        private static void CityBHardware(Transform root)
        {
            Transform g = Group(root, "CityB_Hardware_Furniture");
            ShelfUnit(g, "CBHW_WestShelf_A", 38.32f, 38.92f, 5.9f, 8.9f, 2.1f, 4, 4);
            ShelfUnit(g, "CBHW_WestShelf_B", 38.32f, 38.92f, 9.7f, 12.7f, 2.1f, 4, 5);
            ShelfUnit(g, "CBHW_WestShelf_C", 38.32f, 38.92f, 17.3f, 20.4f, 2.1f, 4, 6);
            Gondola(g, "CBHW_Gondola_A", 45.9f, 48.5f, 6.6f, 7.2f, 1.55f);
            Gondola(g, "CBHW_Gondola_B", 51.3f, 54.1f, 6.6f, 7.2f, 1.55f);
            PaintTable(g, "CBHW_PaintTable", 40.0f, 18.9f, 1.9f, 1.0f, 0.86f);
            PaintCanStack(g, "CBHW_PaintStack_A", 41.6f, 18.55f, 3);
            Pallet(g, "CBHW_Pallet", 57.4f, 19.2f, 1.25f, 1.25f, 3);
            Crate(g, "CBHW_Crate_A", 40.2f, 5.6f, 0.95f, 0.9f, 0.65f, 0.70f, 0.62f);
            Crate(g, "CBHW_Crate_B", 40.35f, 5.65f, 0.55f, 0.5f, 0.45f, 0.70f, 1.25f);
            BasketStack(g, "CBHW_Baskets", 47.75f, 20.9f, 3);
            Part(g, "CBHW_DoorMat", PrimitiveType.Cube, 50.0f, F + 0.012f, 21.0f, 2.0f, 0.02f, 1.2f, "Kit_Trim_Dark", false);
            StepLadder(g, "CBHW_Ladder", 60.9f, 12.4f, 0.95f);
            ToolRack(g, "CBHW_ToolRack", 38.29f, 13.6f, 16.0f, 1.25f, 2.25f, true);
            CounterDetails(g, "CBHW_CounterDetails", 45.45f, 1.22f, 10.55f);
            ShelfClutter(g, "CBHW_BackShelfClutter", 48.2f, 51.8f, 2.31f, 4.65f, 21, 5);
            WallClock(g, "CBHW_Clock", 58.2f, 3.55f, 4.28f, false);
            FramedPoster(g, "CBHW_Poster_A", 38.31f, 3.2f, 14.9f, 1.1f, 1.4f, "Furniture_Blue", true);
            FramedPoster(g, "CBHW_Poster_B", 61.69f, 2.9f, 13.4f, 1.2f, 1.2f, "Furniture_Green", false);
            MopBucket(g, "CBHW_MopBucket", 59.6f, 20.6f);
            Cyl(g, "CBHW_FloorCan_A", 52.6f, F, 19.4f, 0.09f, 0.14f, "Furniture_Red");
        }

        // City_B Bar "The Blue Lantern": front bar x 66.25..89.75, z 11.1..21.75. Existing: counter x 74..86 z 14.2..15.0,
        // stools x 75.4/77.4/79.4 z 15.45, tables x 70.5 & 87.5 z 19.4 + chairs, jukebox x 88.95..89.75 z 19.6..20.3,
        // backbar x 70.5..86.5 z 11.1..11.75, door x 67..68.1 z 22, back-room door x 67..68.5 z 11.
        private static void CityBBar(Transform root)
        {
            Transform g = Group(root, "CityB_Bar_Furniture");
            // booth on the east wall between the counter and the jukebox
            Booth(g, "Bar_Booth_East", 89.72f, 88.0f, 12.3f, 14.9f);
            // pool table in front-centre (between the counter and the front tables, clear of the door path)
            PoolTable(g, "Bar_PoolTable", 81.6f, 17.4f, 2.3f, 1.25f);
            // kegs beside the bar's west end
            Barrel(g, "Bar_Keg_A", 72.6f, 15.7f, 0.28f, 0.78f, "Kit_Metal_Rust");
            Barrel(g, "Bar_Keg_B", 72.4f, 16.5f, 0.28f, 0.78f, "Kit_Metal_Rust");
            Barrel(g, "Bar_Keg_C", 72.6f, 16.35f, 0.28f, 0.78f, "Kit_Wood_Dark", 0.78f);
            // dartboard on the partition wall (west of the backbar)
            Dartboard(g, "Bar_Dartboard", 69.4f, 11.1f, 1.85f);
            CoatRack(g, "Bar_CoatRack", 88.8f, 21.1f);
            Bench(g, "Bar_Bench", 73.4f, 76.2f, 21.62f, true);
            WallSign(g, "Bar_WallSign_A", 89.71f, 16.4f, 2.55f, false, 0.85f, 0.55f, "CityB_Accent_A");
            WallSign(g, "Bar_WallSign_B", 89.71f, 17.55f, 2.45f, false, 0.85f, 0.55f, "CityB_Accent_B");
            Crate(g, "Bar_FrontCrate_A", 66.6f, 12.3f, 0.8f, 0.8f, 0.6f, 0.70f, 0.62f);
            // back room kegs + crate + table
            Barrel(g, "Bar_BackKeg_A", 79.2f, 2.65f, 0.28f, 0.78f, "Kit_Metal_Rust");
            Barrel(g, "Bar_BackKeg_B", 80.0f, 2.65f, 0.28f, 0.78f, "Kit_Metal_Rust");
            Barrel(g, "Bar_BackKeg_C", 80.8f, 2.65f, 0.28f, 0.78f, "Kit_Wood_Dark", 0.78f);
            Crate(g, "Bar_BackCrate", 71.5f, 8.6f, 1.0f, 0.9f, 0.7f, 0.70f, 0.62f);
            Table(g, "Bar_BackTable", 84.4f, 7.6f, 1.7f, 0.9f, 0.84f);
            TapTower(g, "Bar_Taps", 79.9f, 1.30f, 14.55f);
            GlassRow(g, "Bar_BackbarBottles", 71.0f, 76.0f, 2.02f, 11.22f, 6, true);
            GlassRow(g, "Bar_BackbarGlasses", 76.8f, 79.6f, 1.57f, 11.22f, 5, false);
            GlassRow(g, "Bar_SpeedRail", 75.6f, 84.6f, 1.30f, 14.88f, 7, true);
            TableTopDecor(g, "Bar_TableDecor_A", 70.5f, 19.4f, 0.87f);
            TableTopDecor(g, "Bar_TableDecor_B", 87.5f, 19.4f, 0.87f);
            WallClock(g, "Bar_Clock", 86.8f, 3.3f, 11.13f, false);
            FramedPoster(g, "Bar_Poster_A", 89.69f, 2.75f, 19.6f, 1.1f, 1.5f, "CityB_Accent_A", false);
            FramedPoster(g, "Bar_Poster_B", 66.31f, 2.7f, 16.4f, 1.1f, 1.3f, "CityB_Accent_B", true);
            Rug(g, "Bar_Rug", 77.1f, 17.6f, 3.0f, 2.0f, "Furniture_Blue");
            MopBucket(g, "Bar_MopBucket", 89.0f, 9.8f);
            Part(g, "Bar_Chalk", PrimitiveType.Cube, 82.2f, F + 0.88f, 17.15f, 0.05f, 0.05f, 0.05f, "Furniture_Chalk", false);
            Part(g, "Bar_BarTowel", PrimitiveType.Cube, 78.7f, 1.295f, 14.55f, 0.34f, 0.025f, 0.22f, "Furniture_Chalk", false);
            Part(g, "Bar_TipJar", PrimitiveType.Cylinder, 85.4f, 1.325f, 14.55f, 0.12f, 0.09f, 0.12f, "Kit_Glass_Dark", false, true);
        }

        // =====================================================================================================
        //  Furniture builders
        // =====================================================================================================

        private static void ShelfUnit(Transform parent, string name, float x0, float x1, float z0, float z1, float height, int boards, int seed)
        {
            Transform g = Group(parent, name, new Vector3((x0 + x1) * 0.5f, F, (z0 + z1) * 0.5f));
            float w = x1 - x0, d = z1 - z0;
            // 4 corner posts
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Part(g, name + "_Post", PrimitiveType.Cube, (x0 + x1) * 0.5f + sx * (w * 0.5f - 0.035f), F + height * 0.5f, (z0 + z1) * 0.5f + sz * (d * 0.5f - 0.035f), 0.07f, height, 0.07f, "Kit_Wood_Dark");
            // back panel (thin) on the wall side is skipped; shelves get a thin back rail
            float gap = (height - 0.06f) / boards;
            var rnd = new System.Random(seed * 9173 + 11);
            for (int b = 0; b < boards; b++)
            {
                float y = F + 0.06f + b * gap;
                Part(g, name + "_Board_" + (b + 1), PrimitiveType.Cube, (x0 + x1) * 0.5f, y, (z0 + z1) * 0.5f, w - 0.02f, 0.035f, d - 0.02f, "Kit_Wood_Dark");
                // items on the shelf
                int items = w > d ? 3 : 2;
                for (int i = 0; i < items; i++)
                {
                    float t = (i + 0.5f) / items;
                    float cw = 0.22f + (float)rnd.NextDouble() * 0.22f;
                    float ch = 0.18f + (float)rnd.NextDouble() * 0.22f;
                    float cx = w > d ? x0 + (x1 - x0) * t : (x0 + x1) * 0.5f + ((float)rnd.NextDouble() - 0.5f) * (w * 0.5f);
                    float cz = w > d ? (z0 + z1) * 0.5f + ((float)rnd.NextDouble() - 0.5f) * (d * 0.45f) : z0 + (z1 - z0) * t;
                    string[] mats = { "M_Furniture_Cardboard", "Furniture_Red", "Furniture_Blue", "Kit_Metal_Rust", "Ashford_Accent_Dust" };
                    string mat = mats[rnd.Next(mats.Length)];
                    Part(g, name + "_Item", PrimitiveType.Cube, cx, y + 0.02f + ch * 0.5f, cz, cw, ch, Mathf.Min(cw, d * 0.55f), mat);
                }
            }
        }

        private static void Gondola(Transform parent, string name, float x0, float x1, float z0, float z1, float height)
        {
            Transform g = Group(parent, name, new Vector3((x0 + x1) * 0.5f, F, (z0 + z1) * 0.5f));
            float w = x1 - x0, d = z1 - z0, cz = (z0 + z1) * 0.5f, cx = (x0 + x1) * 0.5f;
            Part(g, name + "_Spine", PrimitiveType.Cube, cx, F + height * 0.5f, cz, w, height, 0.06f, "Kit_Wood_Dark");
            Part(g, name + "_Kick_L", PrimitiveType.Cube, cx, F + 0.09f, cz - d * 0.42f, w, 0.18f, 0.04f, "Kit_Trim_Dark");
            Part(g, name + "_Kick_R", PrimitiveType.Cube, cx, F + 0.09f, cz + d * 0.42f, w, 0.18f, 0.04f, "Kit_Trim_Dark");
            float[] ys = { 0.30f, 0.80f, 1.28f };
            var rnd = new System.Random(name.GetHashCode() & 0x7fffffff);
            string[] mats = { "M_Furniture_Cardboard", "Furniture_Red", "Furniture_Blue", "Kit_Metal_Rust" };
            foreach (float y in ys)
            {
                Part(g, name + "_Shelf_L", PrimitiveType.Cube, cx, F + y, cz - d * 0.25f, w - 0.04f, 0.035f, d * 0.44f, "Kit_Wood_Dark");
                Part(g, name + "_Shelf_R", PrimitiveType.Cube, cx, F + y, cz + d * 0.25f, w - 0.04f, 0.035f, d * 0.44f, "Kit_Wood_Dark");
                for (int i = 0; i < 3; i++)
                {
                    float bx = x0 + 0.28f + i * (w - 0.56f) / 2f;
                    float h = 0.16f + (float)rnd.NextDouble() * 0.16f;
                    float ww = 0.26f + (float)rnd.NextDouble() * 0.14f;
                    Part(g, name + "_ItemL", PrimitiveType.Cube, bx, F + y + 0.02f + h * 0.5f, cz - d * 0.25f, ww, h, 0.24f, mats[rnd.Next(mats.Length)]);
                    if (rnd.NextDouble() > 0.35) Part(g, name + "_ItemR", PrimitiveType.Cube, bx + 0.06f, F + y + 0.02f + h * 0.5f, cz + d * 0.25f, ww, h, 0.24f, mats[rnd.Next(mats.Length)]);
                }
            }
        }

        private static void Crate(Transform parent, string name, float x, float z, float w, float d, float h, float y, string mat)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            Part(g, name + "_Body", PrimitiveType.Cube, x, F + y + h * 0.5f, z, w, h, d, mat);
            // detail: 4 corner battens, top lid rim, plank gap lines, stencil label
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Part(g, name + "_Batten", PrimitiveType.Cube, x + sx * (w * 0.5f - 0.025f), F + y + h * 0.5f, z + sz * (d * 0.5f - 0.025f), 0.065f, h + 0.02f, 0.065f, "Kit_Trim_Dark", false);
            Part(g, name + "_Rim", PrimitiveType.Cube, x, F + y + h + 0.02f, z, w + 0.04f, 0.035f, d + 0.04f, "Kit_Trim_Dark", false);
            for (int i = 0; i < 2; i++)
                Part(g, name + "_Plank", PrimitiveType.Cube, x, F + y + h + 0.04f, z - d * 0.22f + i * d * 0.44f, w * 0.86f, 0.012f, 0.035f, "Kit_Trim_Dark", false);
            Part(g, name + "_Stencil", PrimitiveType.Cube, x, F + y + h * 0.62f, z + d * 0.5f + 0.006f, w * 0.42f, h * 0.24f, 0.012f, "M_Furniture_Cardboard", false);
        }

        private static void Crate(Transform parent, string name, float x, float z, float w, float d, float h, float y, float unused) => Crate(parent, name, x, z, w, d, h, y, "Kit_Wood_Dark");

        private static void Table(Transform parent, string name, float cx, float cz, float w, float d, float h)
        {
            Transform g = Group(parent, name, new Vector3(cx, F, cz));
            Part(g, name + "_Top", PrimitiveType.Cube, cx, F + h, cz, w, 0.05f, d, "Kit_Wood_Dark");
            Part(g, name + "_Apron", PrimitiveType.Cube, cx, F + h - 0.075f, cz, w - 0.16f, 0.09f, d - 0.16f, "Kit_Wood_Dark", false);
            Part(g, name + "_LowerShelf", PrimitiveType.Cube, cx, F + 0.22f, cz, w - 0.2f, 0.035f, d - 0.2f, "Kit_Wood_Dark", false);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Part(g, name + "_Leg", PrimitiveType.Cube, cx + sx * (w * 0.5f - 0.08f), F + (h - 0.05f) * 0.5f, cz + sz * (d * 0.5f - 0.08f), 0.07f, h - 0.05f, 0.07f, "Kit_Wood_Dark");
        }

        private static void PaintTable(Transform parent, string name, float cx, float cz, float w, float d, float h)
        {
            Table(parent, name, cx, cz, w, d, h);
            float[,] cans = { { -0.62f, -0.18f }, { -0.22f, -0.22f }, { 0.16f, -0.16f }, { 0.58f, -0.2f }, { -0.42f, 0.2f }, { 0.02f, 0.18f }, { 0.44f, 0.22f } };
            string[] cols = { "Furniture_Red", "Furniture_Blue", "Ashford_Accent_Dust", "Kit_Metal_Rust" };
            for (int i = 0; i < cans.GetLength(0); i++)
            {
                PaintCan(parent, name + "_Can" + (i + 1), cx + cans[i, 0], cz + cans[i, 1], F + h + 0.025f, cols[i % cols.Length]);
                if (i % 3 == 0) PaintCan(parent, name + "_Can" + (i + 1) + "b", cx + cans[i, 0] + 0.02f, cz + cans[i, 1] + 0.01f, F + h + 0.025f + 0.24f, cols[(i + 1) % cols.Length]);
            }
        }

        private static void PaintCan(Transform parent, string name, float x, float z, float yBase, string mat)
        {
            Transform g = Group(parent, name, new Vector3(x, yBase, z));
            Part(g, name + "_Tin", PrimitiveType.Cylinder, x, yBase + 0.115f, z, 0.20f, 0.115f, 0.20f, "Kit_Metal_Rust", true, true);
            Part(g, name + "_Lid", PrimitiveType.Cylinder, x, yBase + 0.238f, z, 0.21f, 0.012f, 0.21f, mat, false, true);
        }

        private static void PaintCanStack(Transform parent, string name, float x, float z, int count)
        {
            string[] cols = { "Furniture_Red", "Furniture_Blue", "Ashford_Accent_Dust" };
            for (int i = 0; i < count; i++) PaintCan(parent, name + "_" + (i + 1), x + (i % 2) * 0.05f, z + (i % 2) * 0.04f, F + i * 0.26f, cols[i % cols.Length]);
            PaintCan(parent, name + "_side", x + 0.3f, z + 0.12f, F, cols[0]);
        }

        private static void Pallet(Transform parent, string name, float cx, float cz, float w, float d, int boxes)
        {
            Transform g = Group(parent, name, new Vector3(cx, F, cz));
            Part(g, name + "_Pallet", PrimitiveType.Cube, cx, F + 0.07f, cz, w, 0.12f, d, "Kit_Wood_Dark");
            Part(g, name + "_CardA", PrimitiveType.Cube, cx - w * 0.24f, F + 0.13f + 0.26f, cz, w * 0.44f, 0.52f, d * 0.86f, "M_Furniture_Cardboard");
            Part(g, name + "_CardB", PrimitiveType.Cube, cx + w * 0.24f, F + 0.13f + 0.22f, cz, w * 0.44f, 0.44f, d * 0.86f, "M_Furniture_Cardboard");
            if (boxes >= 2) Part(g, name + "_CardC", PrimitiveType.Cube, cx - w * 0.2f, F + 0.13f + 0.52f + 0.18f, cz + 0.04f, w * 0.38f, 0.36f, d * 0.7f, "M_Furniture_Cardboard");
            if (boxes >= 3) Part(g, name + "_CardD", PrimitiveType.Cube, cx + w * 0.26f, F + 0.13f + 0.44f + 0.15f, cz - 0.05f, w * 0.34f, 0.30f, d * 0.6f, "Furniture_Blue");
            Part(g, name + "_TapeA", PrimitiveType.Cube, cx - w * 0.24f, F + 0.13f + 0.52f + 0.006f, cz, w * 0.08f, 0.012f, d * 0.88f, "Ashford_Accent_Dust", false);
        }

        private static void BasketStack(Transform parent, string name, float x, float z, int count)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            for (int i = 0; i < count; i++)
            {
                float y = F + i * 0.13f;
                Part(g, name + "_Basket" + (i + 1), PrimitiveType.Cube, x, y + 0.11f, z, 0.52f, 0.22f, 0.38f, "Furniture_Red");
                Part(g, name + "_Basket" + (i + 1) + "_In", PrimitiveType.Cube, x, y + 0.225f, z, 0.44f, 0.02f, 0.30f, "Kit_Trim_Dark", false);
            }
        }

        private static void StepLadder(Transform parent, string name, float x, float z, float h)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            foreach (float sz in new[] { -0.26f, 0.26f })
            {
                Part(g, name + "_RailA", PrimitiveType.Cube, x, F + h * 0.5f, z + sz, 0.06f, h, 0.05f, "Kit_Metal_Rust");
                Part(g, name + "_RailB", PrimitiveType.Cube, x + 0.38f, F + h * 0.42f, z + sz, 0.05f, h * 0.85f, 0.045f, "Kit_Metal_Rust");
            }
            for (int s = 0; s < 3; s++)
                Part(g, name + "_Step" + (s + 1), PrimitiveType.Cube, x + 0.015f + s * 0.025f, F + 0.28f + s * 0.26f, z, 0.2f, 0.035f, 0.52f, "Kit_Wood_Dark");
            Part(g, name + "_Top", PrimitiveType.Cube, x, F + h + 0.03f, z, 0.26f, 0.05f, 0.56f, "Kit_Trim_Dark");
        }

        private static void Dolly(Transform parent, string name, float x, float z)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            Part(g, name + "_Toe", PrimitiveType.Cube, x, F + 0.035f, z - 0.05f, 0.46f, 0.05f, 0.22f, "Kit_Metal_Rust");
            Part(g, name + "_Frame", PrimitiveType.Cube, x, F + 0.60f, z + 0.12f, 0.46f, 1.10f, 0.05f, "Kit_Metal_Rust");
            Part(g, name + "_Handle", PrimitiveType.Cube, x, F + 1.17f, z + 0.02f, 0.46f, 0.05f, 0.24f, "Kit_Trim_Dark");
            foreach (float sx in new[] { -0.17f, 0.17f })
                Part(g, name + "_Wheel", PrimitiveType.Cylinder, x + sx, F + 0.12f, z - 0.05f, 0.24f, 0.035f, 0.24f, "Kit_Trim_Dark", true, true, 0f, 0f, 90f);
        }

        private static void ToolRack(Transform parent, string name, float wallX, float z0, float z1, float y0, float y1, bool westWallFacesEast)
        {
            Transform g = Group(parent, name, new Vector3(wallX, F, (z0 + z1) * 0.5f));
            float zc = (z0 + z1) * 0.5f, zl = z1 - z0;
            Part(g, name + "_Board", PrimitiveType.Cube, wallX, y0 + (y1 - y0) * 0.5f, zc, 0.035f, y1 - y0, zl, "Kit_Wood_Dark");
            // hanging tools (simple bars / handles) on the board face
            float fx = wallX + (westWallFacesEast ? 0.05f : -0.05f);
            float[] ys = { y0 + 0.28f, y0 + 0.62f, y0 + 0.86f };
            for (int i = 0; i < 3; i++)
            {
                Part(g, name + "_Tool" + (i + 1), PrimitiveType.Cube, fx, F + ys[i], z0 + 0.25f + i * (zl - 0.5f) / 2f, 0.035f, 0.34f, 0.07f, i % 2 == 0 ? "Kit_Metal_Rust" : "Kit_Trim_Dark");
                Part(g, name + "_ToolHead" + (i + 1), PrimitiveType.Cube, fx, F + ys[i] + 0.15f, z0 + 0.25f + i * (zl - 0.5f) / 2f, 0.045f, 0.10f, 0.20f, "Kit_Metal_Rust", false);
            }
        }

        private static void Booth(Transform parent, string name, float xWall, float xRoom, float z0, float z1)
        {
            // A booth along a wall: two facing bench seats (wall bench + room-side bench) with a table between.
            Transform g = Group(parent, name, new Vector3((xWall + xRoom) * 0.5f, F, (z0 + z1) * 0.5f));
            float dir = xRoom >= xWall ? 1f : -1f;
            float xc = (xWall + xRoom) * 0.5f, zc = (z0 + z1) * 0.5f, w = Mathf.Abs(xRoom - xWall), l = z1 - z0;
            float seatD = 0.44f, seatH = 0.46f;
            float xWallBench = xWall + dir * (seatD * 0.5f + 0.02f);
            float xRoomBench = xRoom - dir * (seatD * 0.5f + 0.02f);
            Part(g, name + "_SeatWall", PrimitiveType.Cube, xWallBench, F + seatH + 0.06f, zc, seatD, 0.18f, l - 0.1f, "Furniture_Red");
            Part(g, name + "_BackWall", PrimitiveType.Cube, xWallBench - dir * 0.17f, F + 0.78f, zc, 0.12f, 0.62f, l - 0.1f, "Furniture_Red");
            Part(g, name + "_SeatRoom", PrimitiveType.Cube, xRoomBench, F + seatH + 0.06f, zc, seatD, 0.18f, l - 0.1f, "Furniture_Red");
            Part(g, name + "_BackRoom", PrimitiveType.Cube, xRoomBench + dir * 0.17f, F + 0.78f, zc, 0.12f, 0.62f, l - 0.1f, "Furniture_Red");
            Part(g, name + "_Table", PrimitiveType.Cube, xc, F + 0.74f, zc, Mathf.Max(0.45f, w - seatD * 2f - 0.12f), 0.05f, l - 0.45f, "Kit_Wood_Dark");
            Part(g, name + "_TableLeg", PrimitiveType.Cube, xc, F + 0.37f, zc, 0.08f, 0.74f, 0.08f, "Kit_Trim_Dark");
        }

        private static void PoolTable(Transform parent, string name, float cx, float cz, float w, float d)
        {
            Transform g = Group(parent, name, new Vector3(cx, F, cz));
            float h = 0.84f;
            Part(g, name + "_Body", PrimitiveType.Cube, cx, F + h - 0.14f, cz, w, 0.22f, d, "Kit_Wood_Dark");
            Part(g, name + "_Felt", PrimitiveType.Cube, cx, F + h - 0.02f, cz, w - 0.18f, 0.03f, d - 0.18f, "M_Furniture_Felt", false);
            // rails
            foreach (float sz in new[] { -1f, 1f })
                Part(g, name + "_RailZ", PrimitiveType.Cube, cx, F + h + 0.03f, cz + sz * (d * 0.5f - 0.06f), w, 0.07f, 0.11f, "Kit_Wood_Dark");
            foreach (float sx in new[] { -1f, 1f })
                Part(g, name + "_RailX", PrimitiveType.Cube, cx + sx * (w * 0.5f - 0.06f), F + h + 0.03f, cz, 0.11f, 0.07f, d, "Kit_Wood_Dark");
            // 4 legs
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Part(g, name + "_Leg", PrimitiveType.Cube, cx + sx * (w * 0.5f - 0.14f), F + (h - 0.25f) * 0.5f, cz + sz * (d * 0.5f - 0.12f), 0.11f, h - 0.25f, 0.11f, "Kit_Wood_Dark");
            // pockets (4 corners + 2 sides) + racked balls
            float[,] pockets = { { -1f, -1f }, { 1f, -1f }, { -1f, 1f }, { 1f, 1f }, { 0f, -1f }, { 0f, 1f } };
            for (int i = 0; i < pockets.GetLength(0); i++)
                Part(g, name + "_Pocket" + (i + 1), PrimitiveType.Cylinder, cx + pockets[i, 0] * (w * 0.5f - 0.06f), F + h + 0.055f, cz + pockets[i, 1] * (d * 0.5f - 0.055f), 0.13f, 0.014f, 0.13f, "Kit_Trim_Dark", false, true);
            // ball triangle near the centre spot
            string[] ballMats = { "Ashford_Accent_Dust", "Furniture_Red", "Furniture_Blue", "Kit_Trim_Dark" };
            int b = 0;
            for (int row = 0; row < 4; row++)
                for (int col = 0; col <= row; col++)
                {
                    float bx = cx + 0.22f + row * 0.105f, bz = cz + (col - row * 0.5f) * 0.105f;
                    Part(g, name + "_Ball" + (++b), PrimitiveType.Cylinder, bx, F + h + 0.02f, bz, 0.055f, 0.0275f, 0.055f, ballMats[b % ballMats.Length], false, true);
                }
            // two cues lying on the felt
            Part(g, name + "_Cue", PrimitiveType.Cube, cx - 0.15f, F + h + 0.02f, cz - 0.42f, 1.35f, 0.016f, 0.016f, "Ashford_Accent_Dust", false, false, 8f, 0f, 0f, 0.16f);
            Part(g, name + "_Cue2", PrimitiveType.Cube, cx - 0.10f, F + h + 0.02f, cz - 0.36f, 1.35f, 0.016f, 0.016f, "Ashford_Accent_Dust", false, false, 11f, 0f, 0f, 0.14f);
        }

        private static void Barrel(Transform parent, string name, float x, float z, float r, float h, string mat, float y = 0f)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            Part(g, name + "_Body", PrimitiveType.Cylinder, x, F + y + h * 0.5f, z, r * 2f, h * 0.5f, r * 2f, mat, true, true);
            Part(g, name + "_Hoop", PrimitiveType.Cylinder, x, F + y + h * 0.55f, z, r * 2f + 0.02f, 0.025f, r * 2f + 0.02f, "Kit_Trim_Dark", false, true);
            if (y > 0.01f) Part(g, name + "_Hoop2", PrimitiveType.Cylinder, x, F + y + h * 0.25f, z, r * 2f + 0.02f, 0.025f, r * 2f + 0.02f, "Kit_Trim_Dark", false, true);
        }

        private static void Dartboard(Transform parent, string name, float x, float zWall, float y)
        {
            // Dartboard on the bar side (+Z face) of the partition wall at z = zWall.
            Transform g = Group(parent, name, new Vector3(x, F, zWall));
            Part(g, name + "_Back", PrimitiveType.Cube, x, F + y, zWall + 0.012f, 0.74f, 0.74f, 0.024f, "Kit_Wood_Dark");
            Part(g, name + "_Board", PrimitiveType.Cylinder, x, F + y, zWall + 0.045f, 0.56f, 0.012f, 0.56f, "Furniture_Red", false, true, 90f, 0f, 0f);
            Part(g, name + "_Ring", PrimitiveType.Cylinder, x, F + y, zWall + 0.065f, 0.30f, 0.008f, 0.30f, "Furniture_Green", false, true, 90f, 0f, 0f);
            Part(g, name + "_Bull", PrimitiveType.Cylinder, x, F + y, zWall + 0.08f, 0.09f, 0.008f, 0.09f, "Ashford_Accent_Rust", false, true, 90f, 0f, 0f);
        }

        private static void CoatRack(Transform parent, string name, float x, float z)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            Part(g, name + "_Post", PrimitiveType.Cylinder, x, F + 0.9f, z, 0.07f, 0.9f, 0.07f, "Kit_Wood_Dark", true, true);
            Part(g, name + "_Base", PrimitiveType.Cylinder, x, F + 0.03f, z, 0.42f, 0.03f, 0.42f, "Kit_Trim_Dark");
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f * Mathf.Deg2Rad;
                Part(g, name + "_Hook" + (i + 1), PrimitiveType.Cube, x + Mathf.Sin(a) * 0.15f, F + 1.72f, z + Mathf.Cos(a) * 0.15f, 0.05f, 0.05f, 0.30f, "Kit_Trim_Dark", false, false, i * 90f, 0f, 0f);
            }
            Part(g, name + "_Coat", PrimitiveType.Cube, x + 0.12f, F + 1.32f, z + 0.02f, 0.30f, 0.72f, 0.16f, "Furniture_Blue");
        }

        private static void Bench(Transform parent, string name, float x0, float x1, float z, bool backAtWall)
        {
            Transform g = Group(parent, name, new Vector3((x0 + x1) * 0.5f, F, z));
            float cx = (x0 + x1) * 0.5f, w = x1 - x0;
            Part(g, name + "_Seat", PrimitiveType.Cube, cx, F + 0.45f, z, w, 0.06f, 0.42f, "Kit_Wood_Dark");
            Part(g, name + "_Back", PrimitiveType.Cube, cx, F + 0.72f, z + (backAtWall ? 0.19f : -0.19f), w, 0.46f, 0.06f, "Kit_Wood_Dark");
            foreach (float sx in new[] { -1f, 1f })
                Part(g, name + "_Leg", PrimitiveType.Cube, cx + sx * (w * 0.5f - 0.14f), F + 0.22f, z, 0.09f, 0.44f, 0.38f, "Kit_Trim_Dark");
        }

        private static void WallSign(Transform parent, string name, float x, float z, float y, bool facesEast, float w, float h, string mat)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            Part(g, name + "_Frame", PrimitiveType.Cube, x, F + y, z, 0.03f, h + 0.08f, w + 0.08f, "Kit_Trim_Dark");
            Part(g, name + "_Face", PrimitiveType.Cube, x + (facesEast ? 0.018f : -0.018f), F + y, z, 0.012f, h, w, mat, false);
            Part(g, name + "_Stripe", PrimitiveType.Cube, x + (facesEast ? 0.028f : -0.028f), F + y + 0.05f, z, 0.008f, 0.07f, w * 0.7f, "Ashford_Accent_Dust", false);
        }

        // =====================================================================================================
        //  Small detail dressing (counters, tables, bottles/glasses, wall clocks, posters, rugs, mops)
        // =====================================================================================================

        private static void Cyl(Transform g, string name, float x, float y, float z, float dia, float height, string mat, bool collider = false)
        {
            Part(g, name, PrimitiveType.Cylinder, x, y + height * 0.5f, z, dia, height * 0.5f, dia, mat, collider, true);
        }

        /// <summary>Cash-wrap counter detail: register screen, card reader, bell, pen cup, flyer stack, tape roll, sample stand.</summary>
        private static void CounterDetails(Transform parent, string name, float x0, float y, float z)
        {
            Transform g = Group(parent, name, new Vector3(x0, F, z));
            // register with tilted screen + green display strip
            Part(g, name + "_RegBody", PrimitiveType.Cube, x0 + 0.45f, y + 0.10f, z, 0.42f, 0.20f, 0.34f, "Kit_Trim_Dark");
            Part(g, name + "_RegScreen", PrimitiveType.Cube, x0 + 0.45f, y + 0.30f, z - 0.02f, 0.34f, 0.24f, 0.05f, "Kit_Trim_Dark", false, false, -18f, 0f, 0f);
            Part(g, name + "_RegGlow", PrimitiveType.Cube, x0 + 0.45f, y + 0.31f, z - 0.05f, 0.26f, 0.12f, 0.012f, "Furniture_Green", false, false, -18f, 0f, 0f);
            Part(g, name + "_RegKeys", PrimitiveType.Cube, x0 + 0.45f, y + 0.215f, z + 0.10f, 0.36f, 0.03f, 0.14f, "Furniture_Chalk", false);
            // card reader, bell, pen cup with pens, flyers, tape, sample stand
            Part(g, name + "_CardReader", PrimitiveType.Cube, x0 + 0.82f, y + 0.06f, z + 0.02f, 0.10f, 0.12f, 0.16f, "Kit_Trim_Dark", false, false, 22f, 0f, 0f);
            Cyl(g, name + "_BellBase", x0 + 1.02f, y, z, 0.11f, 0.025f, "Kit_Trim_Dark");
            Cyl(g, name + "_BellDome", x0 + 1.02f, y + 0.025f, z, 0.085f, 0.045f, "Furniture_Brass");
            Cyl(g, name + "_PenCup", x0 + 1.24f, y, z, 0.075f, 0.11f, "Furniture_Blue");
            for (int i = 0; i < 3; i++)
                Cyl(g, name + "_Pen" + i, x0 + 1.22f + i * 0.02f, y + 0.08f, z - 0.02f + i * 0.02f, 0.014f, 0.16f, i == 0 ? "Furniture_Red" : "Kit_Trim_Dark");
            for (int i = 0; i < 4; i++)
                Part(g, name + "_Flyer" + i, PrimitiveType.Cube, x0 + 1.56f + i * 0.008f, y + 0.006f + i * 0.012f, z + 0.02f, 0.21f, 0.008f, 0.29f, "Furniture_Chalk", false, false, 0f, 4f * i, 0f);
            Part(g, name + "_TapeRoll", PrimitiveType.Cylinder, x0 + 1.82f, y + 0.03f, z - 0.06f, 0.11f, 0.024f, 0.11f, "M_Furniture_Cardboard", false, true, 90f, 0f, 0f);
            // paint sample stand at the west end
            Part(g, name + "_SampleStand", PrimitiveType.Cube, x0 - 0.35f, y + 0.22f, z, 0.42f, 0.44f, 0.06f, "Kit_Wood_Dark");
            for (int i = 0; i < 6; i++)
                Part(g, name + "_Sample" + i, PrimitiveType.Cube, x0 - 0.35f + (i % 3 - 1) * 0.125f, y + 0.11f + (i / 3) * 0.2f, z + 0.035f, 0.10f, 0.15f, 0.012f, new[] { "Furniture_Red", "Furniture_Blue", "Ashford_Accent_Dust", "Furniture_Green", "Kit_Metal_Rust", "Furniture_Chalk" }[i], false);
        }

        /// <summary>Table-top dressing for the existing bar tables: bottle, two glasses, ashtray, napkin caddy.</summary>
        private static void TableTopDecor(Transform parent, string name, float x, float z, float yTop)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            Cyl(g, name + "_Bottle", x + 0.10f, yTop, z + 0.06f, 0.065f, 0.26f, "Kit_Glass_Dark");
            Cyl(g, name + "_BottleCap", x + 0.10f, yTop + 0.26f, z + 0.06f, 0.03f, 0.03f, "Furniture_Brass");
            Cyl(g, name + "_GlassA", x - 0.14f, yTop, z + 0.12f, 0.07f, 0.11f, "Kit_Glass_Dark");
            Cyl(g, name + "_GlassB", x - 0.02f, yTop, z - 0.16f, 0.07f, 0.11f, "Kit_Glass_Dark");
            Part(g, name + "_Ashtray", PrimitiveType.Cube, x + 0.22f, yTop + 0.012f, z - 0.12f, 0.11f, 0.024f, 0.11f, "Kit_Metal_Rust");
            Part(g, name + "_Caddy", PrimitiveType.Cube, x + 0.24f, yTop + 0.07f, z + 0.16f, 0.10f, 0.14f, 0.07f, "Furniture_Red");
            Part(g, name + "_Napkin", PrimitiveType.Cube, x + 0.24f, yTop + 0.15f, z + 0.16f, 0.09f, 0.05f, 0.06f, "Furniture_Chalk", false);
        }

        /// <summary>Beer tap tower on the bar counter (brass column + three taps + drip tray).</summary>
        private static void TapTower(Transform parent, string name, float x, float y, float z)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            Part(g, name + "_Base", PrimitiveType.Cube, x, y + 0.015f, z, 0.34f, 0.03f, 0.20f, "Kit_Trim_Dark");
            Cyl(g, name + "_Column", x, y + 0.03f, z, 0.075f, 0.36f, "Furniture_Brass", true);
            Part(g, name + "_TBar", PrimitiveType.Cube, x, y + 0.40f, z, 0.46f, 0.05f, 0.06f, "Furniture_Brass");
            for (int i = 0; i < 3; i++)
            {
                float tx = x - 0.16f + i * 0.16f;
                Part(g, name + "_Tap" + i, PrimitiveType.Cube, tx, y + 0.34f, z + 0.06f, 0.045f, 0.045f, 0.13f, "Kit_Metal_Rust", false);
                Part(g, name + "_Handle" + i, PrimitiveType.Cube, tx, y + 0.46f, z + 0.11f, 0.035f, 0.16f, 0.035f, "Kit_Trim_Dark", false, false, 14f, 0f, 0f);
                Part(g, name + "_Badge" + i, PrimitiveType.Cube, tx, y + 0.26f, z + 0.045f, 0.06f, 0.09f, 0.012f, new[] { "Furniture_Red", "Furniture_Blue", "Furniture_Green" }[i], false);
            }
        }

        /// <summary>Row of glasses/bottles on a backbar shelf, plus a speed-rail with 4 small bottles on the bar's inner edge.</summary>
        private static void GlassRow(Transform parent, string name, float x0, float x1, float y, float z, int count, bool bottles)
        {
            Transform g = Group(parent, name, new Vector3(x0, F, z));
            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0.5f : i / (float)(count - 1);
                float x = x0 + 0.12f + t * (x1 - x0 - 0.24f);
                if (bottles)
                {
                    Cyl(g, name + "_B" + i, x, y, z, 0.055f, 0.24f, i % 3 == 0 ? "Furniture_Green" : "Kit_Glass_Dark");
                    Cyl(g, name + "_C" + i, x, y + 0.24f, z, 0.026f, 0.03f, "Furniture_Brass");
                }
                else Cyl(g, name + "_G" + i, x, y, z, 0.06f, 0.10f, "Kit_Glass_Dark");
            }
        }

        /// <summary>Round wall clock (rim + face + two hands) on a wall facing +/-X or +/-Z.</summary>
        private static void WallClock(Transform parent, string name, float x, float y, float z, bool alongX)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            GameObject rim = Part(g, name + "_Rim", PrimitiveType.Cylinder, x, F + y, z, 0.42f, 0.022f, 0.42f, "Kit_Trim_Dark", false, true, alongX ? 0f : 90f, 0f, alongX ? 90f : 0f);
            Part(g, name + "_Face", PrimitiveType.Cylinder, x + (alongX ? 0.012f : 0f), F + y + (alongX ? 0f : 0.012f), z + (alongX ? 0f : 0.012f), 0.36f, 0.008f, 0.36f, "Furniture_Chalk", false, true, alongX ? 0f : 90f, 0f, alongX ? 90f : 0f);
            Part(g, name + "_HandH", PrimitiveType.Cube, x + (alongX ? 0.03f : 0f), F + y + (alongX ? 0f : 0.03f), z + (alongX ? 0f : 0.03f), alongX ? 0.012f : 0.03f, 0.03f, alongX ? 0.17f : 0.012f, "Kit_Trim_Dark", false);
            Part(g, name + "_HandM", PrimitiveType.Cube, x + (alongX ? 0.03f : 0f), F + y + 0.05f, z + (alongX ? 0f : 0.03f), alongX ? 0.012f : 0.025f, 0.12f, alongX ? 0.025f : 0.012f, "Kit_Trim_Dark", false);
        }

        /// <summary>Framed poster (dark frame + coloured sheet + 2 text bars) on a wall facing +/-X.</summary>
        private static void FramedPoster(Transform parent, string name, float x, float y, float z, float w, float h, string colour, bool facesEast)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            float d = facesEast ? 0.02f : -0.02f;
            Part(g, name + "_Frame", PrimitiveType.Cube, x, F + y, z, 0.03f, h, w, "Kit_Trim_Dark");
            Part(g, name + "_Sheet", PrimitiveType.Cube, x + d, F + y, z, 0.012f, h - 0.09f, w - 0.09f, colour, false);
            Part(g, name + "_BarA", PrimitiveType.Cube, x + d * 1.5f, F + y + h * 0.16f, z, 0.008f, 0.08f, w * 0.62f, "Furniture_Chalk", false);
            Part(g, name + "_BarB", PrimitiveType.Cube, x + d * 1.5f, F + y - h * 0.08f, z, 0.008f, 0.05f, w * 0.44f, "Kit_Trim_Dark", false);
        }

        /// <summary>Flat rug (thin two-tone box) on the floor.</summary>
        private static void Rug(Transform parent, string name, float cx, float cz, float w, float d, string mat)
        {
            Transform g = Group(parent, name, new Vector3(cx, F, cz));
            Part(g, name + "_Mat", PrimitiveType.Cube, cx, F + 0.012f, cz, w, 0.016f, d, mat, false);
            Part(g, name + "_Border", PrimitiveType.Cube, cx, F + 0.018f, cz, w - 0.16f, 0.012f, d - 0.16f, "Kit_Trim_Dark", false);
            Part(g, name + "_Centre", PrimitiveType.Cube, cx, F + 0.022f, cz, w - 0.34f, 0.012f, d - 0.34f, "Ashford_Accent_Dust", false);
        }

        /// <summary>Mop + bucket in a corner.</summary>
        private static void MopBucket(Transform parent, string name, float x, float z)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            Cyl(g, name + "_Bucket", x, F, z, 0.34f, 0.30f, "Furniture_Blue", true);
            Cyl(g, name + "_Water", x, F + 0.26f, z, 0.29f, 0.02f, "Kit_Glass_Dark");
            Part(g, name + "_Handle", PrimitiveType.Cube, x, F + 0.5f, z + 0.15f, 0.03f, 0.45f, 0.03f, "Kit_Metal_Rust", false, false, 22f, 0f, 0f);
            Part(g, name + "_MopHead", PrimitiveType.Cube, x + 0.02f, F + 0.24f, z + 0.02f, 0.16f, 0.14f, 0.16f, "Furniture_Chalk", false);
        }

        /// <summary>Extra shelf clutter: small cans / jars / booklets on a shelf board.</summary>
        private static void ShelfClutter(Transform parent, string name, float x0, float x1, float y, float z, int seed, int count)
        {
            Transform g = Group(parent, name, new Vector3(x0, F, z));
            var rnd = new System.Random(seed);
            string[] mats = { "Furniture_Red", "Furniture_Blue", "Furniture_Green", "Ashford_Accent_Dust", "Kit_Metal_Rust", "Furniture_Chalk", "M_Furniture_Cardboard" };
            for (int i = 0; i < count; i++)
            {
                float x = x0 + 0.2f + (float)rnd.NextDouble() * (x1 - x0 - 0.4f);
                float zz = z + ((float)rnd.NextDouble() - 0.5f) * 0.26f;
                string mat = mats[rnd.Next(mats.Length)];
                if (rnd.NextDouble() < 0.5) Cyl(g, name + "_Can" + i, x, y, zz, 0.10f + (float)rnd.NextDouble() * 0.04f, 0.13f + (float)rnd.NextDouble() * 0.08f, mat);
                else Part(g, name + "_Box" + i, PrimitiveType.Cube, x, y + 0.06f, zz, 0.16f + (float)rnd.NextDouble() * 0.14f, 0.12f + (float)rnd.NextDouble() * 0.1f, 0.2f + (float)rnd.NextDouble() * 0.1f, mat);
            }
        }

        // =====================================================================================================
        //  Primitives + materials
        // =====================================================================================================

        private static Transform Group(Transform parent, string name)
        {
            return Group(parent, name, parent != null ? parent.position : Vector3.zero);
        }

        private static Transform Group(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
        }

        private static GameObject Part(Transform parent, string name, PrimitiveType type, float cx, float cy, float cz, float sx, float sy, float sz,
            string matName, bool collider = true, bool cylinderScale = false, float rotX = 0f, float rotY = 0f, float rotZ = 0f, float yaw = 0f)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.position = new Vector3(cx, cy, cz);
            go.transform.rotation = Quaternion.Euler(rotX, yaw != 0f ? yaw : rotY, rotZ);
            if (type == PrimitiveType.Cylinder && !cylinderScale) go.transform.localScale = new Vector3(sx, sy, sz);
            else go.transform.localScale = new Vector3(sx, sy, sz);
            Collider col = go.GetComponent<Collider>();
            if (!collider && col != null) Object.DestroyImmediate(col);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = Material(matName);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            return go;
        }

        private static Material Material(string name)
        {
            Material m;
            if (Mats.TryGetValue(name, out m) && m != null) return m;
            string path = MatDir + "/" + name + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                // furniture-specific materials created on demand under Art/Materials/Furniture
                string fpath = FurnMatDir + "/" + name + ".mat";
                m = AssetDatabase.LoadAssetAtPath<Material>(fpath);
                if (m == null)
                {
                    if (!AssetDatabase.IsValidFolder(FurnMatDir)) AssetDatabase.CreateFolder(MatDir, "Furniture");
                    if (_lit == null) _lit = Shader.Find("Universal Render Pipeline/Lit");
                    m = new Material(_lit != null ? _lit : Shader.Find("Standard"));
                    m.name = name;
                    Color c = ColorFor(name);
                    m.SetColor("_BaseColor", c);
                    m.color = c;
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.18f);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                    AssetDatabase.CreateAsset(m, fpath);
                }
            }
            Mats[name] = m;
            return m;
        }

        private static Color ColorFor(string name)
        {
            switch (name)
            {
                case "Furniture_Felt": return new Color(0.118f, 0.420f, 0.235f, 1f);      // #1E6B3C pool felt
                case "Furniture_Green": return new Color(0.16f, 0.34f, 0.20f, 1f);
                case "Furniture_Red": return new Color(0.58f, 0.17f, 0.15f, 1f);          // #942B26 vinyl / baskets
                case "Furniture_Blue": return new Color(0.20f, 0.32f, 0.50f, 1f);         // #33527F
                case "Furniture_Cardboard":
                case "M_Furniture_Cardboard": return new Color(0.66f, 0.52f, 0.34f, 1f); // #A88557
                case "Furniture_Chalk": return new Color(0.91f, 0.88f, 0.82f, 1f);        // #E8E0D1 paper / clock face
                case "Furniture_Brass": return new Color(0.80f, 0.62f, 0.28f, 1f);        // #CC9E47 taps / bell
                default: return new Color(0.6f, 0.55f, 0.48f, 1f);
            }
        }
    }
}
