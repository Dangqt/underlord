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
// Depth pass (2026-12-29): richer clutter - hanging tool wall (east), paint shelf + colour swatch board, broom/step-stool
// corner, tarp + sack piles, coiled hose, ceiling-hung sign plates (hardware); dartboard cabinet, bar mats + floor runner,
// glass racks, wall bottle shelves, coat hook rail, pendant lamps with emissive bulbs, back-room barrel rack + bottle
// crates, jukebox stool, wall pictures (Rusty Spur / Blue Lantern). Every build runs KeepZones + CheckKeepOuts (walk lanes,
// doorways, counters) and a new-clutter-vs-existing-furniture overlap check; counts are logged.
// Wave 5 (2026-12-29): Ashford grow room supply dressing (group Ashford_GrowRoom_Furniture: wall nutrient shelf, soil
// bags, west supply rack, ceiling/wall-corner ducts + riser, east wall fan, timer / clipboard / thermometer plates,
// coiled tubing) + both hardware stores (pegboard tool wall, rope coil, counter paint display + parts bins, shelf
// price-tag cards). Bar interiors (hero stool / table zone) untouched this wave.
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
        // keep-out / clip verification (depth pass): lanes, doorways, counters + new clutter vs existing furniture
        private struct NamedBox
        {
            public string Name; public float MinX, MaxX, MinZ, MaxZ;
            public NamedBox(string n, float x0, float x1, float z0, float z1) { Name = n; MinX = Mathf.Min(x0, x1); MaxX = Mathf.Max(x0, x1); MinZ = Mathf.Min(z0, z1); MaxZ = Mathf.Max(z0, z1); }
        }
        private static readonly List<Bounds> _allParts = new List<Bounds>();
        private static readonly List<Bounds> _colliders = new List<Bounds>();
        private static readonly List<NamedBox> _keep = new List<NamedBox>();
        private static bool _clutterPhase;
        private static int _oldColliderCount, _oldPartCount, _clutterParts, _growParts;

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
            _allParts.Clear(); _colliders.Clear(); _keep.Clear();
            _clutterPhase = false; _oldColliderCount = 0; _oldPartCount = 0; _clutterParts = 0; _growParts = 0;
            KeepZones(cityB);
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
                AshfordGrowRoom(root);   // wave 5: grow room supply dressing (NE lot GrowRoom)
            }
            else
            {
                CityBHardware(root);
                CityBBar(root);
            }

            CheckKeepOuts(System.IO.Path.GetFileNameWithoutExtension(scenePath));
            EditorSceneManager.MarkSceneDirty(scene);
            bool ok = EditorSceneManager.SaveScene(scene, scenePath);
            int n = root.GetComponentsInChildren<Transform>(true).Length - 1;
            Debug.Log("[StoreFurniture] " + System.IO.Path.GetFileNameWithoutExtension(scenePath) + ": " + n + " furniture parts under " + RootName + ", " + _colliders.Count + " colliders (saved " + ok + "); clutter parts " + _clutterParts + " (grow room " + _growParts + ")");
        }

        // Walk lanes / doorways / counters / anchors that must stay clear of floor-standing colliders (checked every run).
        private static void Keep(string name, float x0, float x1, float z0, float z1) { _keep.Add(new NamedBox(name, x0, x1, z0, z1)); }

        private static void KeepZones(bool cityB)
        {
            if (!cityB)
            {
                Keep("Hardware door lane", 44.75f, 47.25f, 20.0f, 21.75f);
                Keep("Hardware counter lane", 40.8f, 51.2f, 10.0f, 11.1f);
                Keep("Hardware north aisle", 41.5f, 50.5f, 7.35f, 9.95f);
                Keep("Hardware east aisle", 50.6f, 56.9f, 8.0f, 14.5f);
                Keep("Hardware centre-south walk", 39.4f, 41.5f, 8.0f, 17.8f);
                Keep("Hardware back aisle", 37.0f, 56.5f, 5.0f, 6.3f);
                Keep("Spur door lane", 26.6f, 27.7f, 20.2f, 21.75f);
                Keep("Spur bar counter lane", 9.8f, 22.2f, 13.9f, 15.1f);
                Keep("Spur pool walk east", 9.95f, 10.8f, 16.2f, 18.4f);
                Keep("Spur pool walk west", 6.6f, 7.5f, 15.2f, 16.5f);
                Keep("Spur back-room lane", 23.6f, 25.9f, 6.3f, 10.9f);
                Keep("Spur back-room shelves lane", 9.5f, 22.0f, 3.4f, 4.8f);
                // wave 5: grow room (NE lot GrowRoom interior x 44.70..47.90, z 53.00..57.60) - door lane, centre aisle and
                // the existing rack / bench / tent footprints
                Keep("Grow door lane", 45.8f, 46.8f, 53.0f, 54.5f);
                Keep("Grow centre aisle", 45.1f, 47.1f, 54.6f, 56.05f);
                Keep("Grow drying rack", 45.05f, 46.2f, 53.8f, 54.75f);
                Keep("Grow tent", 45.3f, 47.3f, 56.05f, 57.35f);
                Keep("Grow side bench", 46.5f, 47.3f, 57.05f, 57.55f);
            }
            else
            {
                Keep("CBHW door lane", 48.75f, 51.25f, 20.0f, 21.75f);
                Keep("CBHW counter lane", 44.8f, 55.2f, 10.0f, 11.1f);
                Keep("CBHW north aisle", 45.7f, 54.3f, 7.35f, 9.95f);
                Keep("CBHW centre aisle", 48.6f, 51.2f, 5.2f, 7.35f);
                Keep("CBHW east aisle", 54.6f, 56.7f, 8.0f, 17.5f);
                Keep("CBHW SW walk", 43.6f, 45.6f, 8.0f, 17.8f);
                Keep("CBHW back aisle", 41.0f, 56.0f, 5.2f, 6.3f);
                Keep("Bar door lane", 67.0f, 68.1f, 20.2f, 21.75f);
                Keep("Bar counter lane", 73.8f, 86.2f, 13.9f, 15.1f);
                Keep("Bar pool walk west", 79.6f, 80.3f, 16.5f, 18.3f);
                Keep("Bar pool walk south", 80.3f, 82.9f, 15.2f, 16.6f);
                Keep("Bar back-room lane", 67.2f, 68.6f, 6.3f, 10.9f);
                Keep("Bar back-room aisle", 68.8f, 83.3f, 6.6f, 7.9f);
            }
        }

        private static bool Overlap(Bounds a, Bounds b, float shrink)
        {
            return a.max.x - shrink > b.min.x && a.min.x + shrink < b.max.x && a.max.y - shrink > b.min.y && a.min.y + shrink < b.max.y && a.max.z - shrink > b.min.z && a.min.z + shrink < b.max.z;
        }

        private static void CheckKeepOuts(string sceneName)
        {
            int hits = 0;
            for (int i = 0; i < _colliders.Count; i++)
            {
                Bounds b = _colliders[i];
                if (b.min.y >= 1.0f || b.max.y <= 0.16f) continue;   // floor-standing colliders only (counter-top / wall colliders are dressing)
                for (int k = 0; k < _keep.Count; k++)
                {
                    NamedBox nb = _keep[k];
                    if (b.max.x > nb.MinX && b.min.x < nb.MaxX && b.max.z > nb.MinZ && b.min.z < nb.MaxZ)
                    {
                        hits++;
                        if (hits <= 12) Debug.LogWarning("[StoreFurniture] keepout '" + nb.Name + "' hit by collider at x " + b.center.x.ToString("F2") + " z " + b.center.z.ToString("F2") + " y " + b.center.y.ToString("F2"));
                    }
                }
            }
            int overlap = 0;
            for (int i = _oldColliderCount; i < _colliders.Count; i++)
                for (int j = 0; j < _oldColliderCount; j++)
                    if (Overlap(_colliders[i], _colliders[j], 0.01f))
                    {
                        overlap++;
                        if (overlap <= 10) Debug.LogWarning("[StoreFurniture] new collider overlaps existing furniture at x " + _colliders[i].center.x.ToString("F2") + " z " + _colliders[i].center.z.ToString("F2"));
                    }
            int clip = 0;
            for (int i = _oldPartCount; i < _allParts.Count; i++)
                for (int j = 0; j < _oldColliderCount; j++)
                    if (Overlap(_allParts[i], _colliders[j], 0.02f))
                    {
                        clip++;
                        if (clip <= 12) Debug.LogWarning("[StoreFurniture] new part overlaps existing furniture at x " + _allParts[i].center.x.ToString("F2") + " z " + _allParts[i].center.z.ToString("F2") + " y " + _allParts[i].center.y.ToString("F2"));
                    }
            Debug.Log("[StoreFurniture] keepout check (" + sceneName + "): lane/door/counter hits " + hits + " / " + _colliders.Count + " colliders (" + _keep.Count + " zones), new-vs-existing collider overlaps " + overlap + ", new-part clips " + clip + " (" + _clutterParts + " clutter parts vs " + _oldPartCount + " existing parts)");
        }

        private static void BeginClutter()
        {
            _clutterPhase = true;
            _oldColliderCount = _colliders.Count;
            _oldPartCount = _allParts.Count;
            _clutterParts = 0;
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
            // ---- depth pass clutter: hanging tool wall (east), paint shelf + swatch board, broom/ladder corner,
            // tarp + sack piles, coiled hose, ceiling-hung sign plates (hand truck = existing HW_Dolly by the door)
            BeginClutter();
            HangingToolWall(g, "HW_ToolWall_East", 57.75f, 15.30f, 17.00f, 1.25f, 2.55f, false);
            PaintShelf(g, "HW_PaintShelf", 57.08f, 57.68f, 12.65f, 13.95f, 1.86f, false);
            BroomCorner(g, "HW_BroomCorner", 57.70f, 21.25f, false);
            TarpStack(g, "HW_TarpStack", 56.1f, 20.9f, 1.0f, 0.72f, 8f);
            SackPile(g, "HW_SackPile", 36.05f, 7.0f, 5, 31);
            HoseCoil(g, "HW_HoseCoil", 57.72f, 1.55f, 14.55f, false, "Furniture_Hose");
            CeilingSign(g, "HW_HangSign_A", 46.0f, 3.75f, 12.2f, 5.10f, 1.30f, 0.38f, "Furniture_Chalk", "Ashford_Accent_Rust", 2);
            CeilingSign(g, "HW_HangSign_B", 46.0f, 3.75f, 17.6f, 5.10f, 1.30f, 0.38f, "Furniture_Chalk", "Furniture_Blue", 2);
            CeilingSign(g, "HW_HangSign_C", 38.6f, 3.95f, 19.6f, 5.10f, 1.10f, 0.34f, "Furniture_Chalk", "Furniture_Red", 2);
            // ---- wave 5: west-wall pegboard above the ingredient barrels (z 16.95..19.15, y 1.14..2.40), rope coil in the
            // barrel gap (z 13.50), paint-can stack + swatch fan + parts bins on the free east half of the counter, price
            // tags clipped to the east shelves. (Rusty Spur / bar interior untouched this wave: hero stool/table zone.)
            PegboardToolWall(g, "HW_Pegboard_West", 34.25f, 16.95f, 19.15f, 1.14f, 2.40f, true, 3);
            RopeCoil(g, "HW_RopeCoil_W", 34.25f, 1.90f, 13.50f, true, 0.46f);
            // counter top y = 1.22 (Hardware_Counter_Top): paint display at 44.35 (clear of CounterDetails 41.1..43.4 and
            // the bottle-case prefab at 47.6), parts bins at 50.32 (east of the Wave-4 hero cash register at 49.12..49.62)
            CounterPaintDisplay(g, "HW_CounterPaint", 44.35f, 10.52f, 1.22f, "Ashford_Accent_Rust");
            CounterPartsBins(g, "HW_CounterBins", 50.32f, 10.52f, 1.22f, 3);
            ShelfPriceTags(g, "HW_ShelfTags_EastC", 57.09f, -1f, 17.45f, 20.35f, new[] { 1.1975f, 1.7075f }, 3, 91);
            ShelfPriceTags(g, "HW_ShelfTags_EastB", 57.09f, -1f, 9.60f, 12.20f, new[] { 0.6875f, 1.1975f }, 2, 92);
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
            // ---- depth pass clutter: dartboard cabinet, bar mats + floor runner, glass racks, wall bottle shelves,
            // coat hooks, pendant lamps (emissive bulbs), back-room barrel rack + bottle crates, jukebox stool, wall pictures
            BeginClutter();
            DartCabinet(g, "Spur_DartCabinet", 8.3f, 11.1f, 1.85f, 1);
            BarMat(g, "Spur_BarMat_1", 11.3f, 1.287f, 14.42f, 0.62f, 0.32f);
            BarMat(g, "Spur_BarMat_2", 13.6f, 1.287f, 14.42f, 0.62f, 0.32f);
            BarMat(g, "Spur_BarMat_3", 15.9f, 1.287f, 14.42f, 0.62f, 0.32f);
            FloorRunner(g, "Spur_BarRunner", 12.0f, 20.0f, 13.05f, 0.80f);
            GlassRack(g, "Spur_GlassRack_A", 16.0f, 18.4f, 2.01f, 11.225f, 3);
            GlassRack(g, "Spur_GlassRack_B", 19.0f, 21.4f, 2.01f, 11.225f, 3);
            WallBottleShelf(g, "Spur_WallShelf_A", 11.0f, 21.6f, 2.55f, 11.10f, 1);
            WallBottleShelf(g, "Spur_WallShelf_B", 11.0f, 21.6f, 2.95f, 11.10f, 2);
            WallBottleShelf(g, "Spur_WallShelf_C", 25.9f, 29.3f, 2.30f, 11.10f, 3);
            CoatHookRail(g, "Spur_CoatHooks", 23.2f, 25.4f, 1.58f, 21.75f);
            PendantLamp(g, "Spur_Pendant_A", 12.2f, 4.30f, 14.55f, 2.42f, 0.34f, "Furniture_Brass");
            PendantLamp(g, "Spur_Pendant_B", 14.8f, 4.30f, 14.55f, 2.42f, 0.34f, "Furniture_Green");
            PendantLamp(g, "Spur_Pendant_C", 18.4f, 4.30f, 14.55f, 2.42f, 0.34f, "Furniture_Brass");
            PendantLamp(g, "Spur_Pendant_Pool", 8.75f, 4.30f, 17.30f, 2.15f, 0.40f, "Furniture_Green");
            BarrelRack(g, "Spur_BarrelRack", 7.6f, 2.25f, 2, 2);
            BottleCrateStack(g, "Spur_BackBottleCrates_A", 13.6f, 8.6f, 6f, 2, 51);
            BottleCrateStack(g, "Spur_BackBottleCrates_B", 17.3f, 9.7f, -8f, 1, 52);
            JukeStool(g, "Spur_JukeStool", 7.85f, 20.8f, "Furniture_Red");
            WallPicture(g, "Spur_Picture_East", 29.70f, 2.55f, 14.65f, 270f, 1.0f, 0.70f, 1, "Kit_Wood_Dark", "Furniture_Blue");
            WallPicture(g, "Spur_Picture_West", 6.30f, 2.35f, 15.50f, 90f, 0.75f, 0.60f, 2, "Kit_Wood_Dark", "Ashford_Accent_Dust");
            WallPicture(g, "Spur_Picture_BackA", 22.2f, 2.55f, 2.25f, 0f, 0.90f, 0.68f, 3, "Kit_Wood_Dark", "Furniture_Green");
            WallPicture(g, "Spur_Picture_BackB", 16.2f, 2.95f, 2.25f, 0f, 1.10f, 0.75f, 1, "Kit_Wood_Dark", "Ashford_Accent_Rust");
        }

        // =====================================================================================================
        //  Wave 5: grow room supply dressing (Ashford NE lot GrowRoom, GrowRoomBuilder.cs)
        //  Interior x 44.70..47.90, z 53.00..57.60, floor y 0.02, ceiling 2.82; door x 45.80..46.80 (h 2.10) on the front
        //  wall z 53.0. Existing: tray bench x 47.22..47.82 z 54.60..56.20, jar shelf x 47.64..47.86 z 53.45..54.37 (top
        //  y 1.30), drying rack x 45.0..46.1 z 53.83..54.67, grow tent x 45.32..47.27 z 56.08..57.32, side bench
        //  x 46.55..47.25 z 57.10..57.50. New pieces stay out of the door lane, the centre aisle and those footprints.
        //  Wall / ceiling pieces: no colliders. Floor pieces: colliders on the main body only.
        // =====================================================================================================
        private const float G = 0.02f;   // grow room floor top

        private static void AshfordGrowRoom(Transform root)
        {
            Transform g = Group(root, "Ashford_GrowRoom_Furniture");
            int before = _clutterParts;
            // front wall west of the door: 2-board nutrient shelf with bottles + a jar; soil bags on the floor below it
            GrowWallShelf(g, "Grow_NutrientShelf_FrontW", 44.82f, 45.72f, 53.00f, 1.16f, 1.62f, 71);
            GrowSoilBags(g, "Grow_SoilBags_A", 45.12f, 53.34f, 6f, true);
            GrowSoilBags(g, "Grow_SoilBags_B", 47.22f, 53.27f, -8f, false);
            // west wall: narrow supply rack (4 shelves + folded tarps on top) between the drying rack and the tent
            GrowSupplyRack(g, "Grow_SupplyRack_West", 44.73f, 44.99f, 54.80f, 56.00f, 1.82f, 73);
            // ceiling / wall-corner ducts + corner riser; east wall fan + coiled tubing; thermometer / timer plates
            GrowDucts(g);
            GrowWallFan(g, "Grow_WallFan_East", 47.90f, 2.20f, 53.90f);
            GrowThermoPlates(g);
            HoseCoil(g, "Grow_TubingCoil_East", 47.90f, 2.02f, 56.78f, false, "Furniture_Hose");
            _growParts = _clutterParts - before;
        }

        // Nutrient bottle: body cylinder + cap.
        private static void GrowBottle(Transform g, string name, float x, float yBase, float z, float h, float dia, string body, string cap)
        {
            Part(g, name + "_Body", PrimitiveType.Cylinder, x, yBase + h * 0.5f, z, dia, h * 0.5f, dia, body, false, true);
            Part(g, name + "_Cap", PrimitiveType.Cylinder, x, yBase + h + 0.018f, z, dia * 0.46f, 0.02f, dia * 0.46f, cap, false, true);
        }

        // Wide-mouth jar: pale glass cylinder + paper label band + brass lid.
        private static void GrowJar(Transform g, string name, float x, float yBase, float z, float dia, float h, string lidMat)
        {
            Part(g, name + "_Glass", PrimitiveType.Cylinder, x, yBase + h * 0.5f, z, dia, h * 0.5f, dia, "Furniture_Glass", false, true);
            Part(g, name + "_Band", PrimitiveType.Cylinder, x, yBase + h * 0.46f, z, dia * 1.03f, h * 0.16f, dia * 1.03f, "Furniture_Chalk", false, true);
            Part(g, name + "_Lid", PrimitiveType.Cylinder, x, yBase + h + 0.014f, z, dia * 1.06f, 0.014f, dia * 1.06f, lidMat, false, true);
        }

        // Wall-mounted 2-board supply shelf on a +Z facing wall (wallZ = interior wall face).
        private static void GrowWallShelf(Transform parent, string name, float x0, float x1, float wallZ, float yA, float yB, int seed)
        {
            Transform g = Group(parent, name, new Vector3((x0 + x1) * 0.5f, G, wallZ));
            float cx = (x0 + x1) * 0.5f, w = x1 - x0;
            float[] ys = { yA, yB };
            for (int s = 0; s < 2; s++)
            {
                float y = ys[s];
                Part(g, name + "_Board" + (s + 1), PrimitiveType.Cube, cx, y, wallZ + 0.115f, w, 0.035f, 0.23f, "Kit_Wood_Dark", false);
                Part(g, name + "_Bracket" + (s + 1) + "A", PrimitiveType.Cube, x0 + 0.10f, y - 0.085f, wallZ + 0.075f, 0.035f, 0.14f, 0.15f, "Kit_Trim_Dark", false);
                Part(g, name + "_Bracket" + (s + 1) + "B", PrimitiveType.Cube, x1 - 0.10f, y - 0.085f, wallZ + 0.075f, 0.035f, 0.14f, 0.15f, "Kit_Trim_Dark", false);
            }
            var rnd = new System.Random(seed);
            string[] bodies = { "Furniture_Chalk", "Furniture_Blue", "Kit_Glass_Dark", "M_Bottle_Amber", "Furniture_Teal", "Furniture_Green" };
            string[] caps = { "Furniture_Blue", "Furniture_Red", "Furniture_Chalk", "Furniture_Green", "Furniture_Brass" };
            for (int s = 0; s < 2; s++)
            {
                float yTop = ys[s] + 0.0175f;
                for (int i = 0; i < 5; i++)
                {
                    float bx = x0 + 0.11f + i * (w - 0.22f) / 4f;
                    if (s == 1 && i == 2) { GrowJar(g, name + "_Jar", bx, yTop, wallZ + 0.115f, 0.10f, 0.14f, "Furniture_Brass"); continue; }
                    float bh = (s == 0 ? 0.20f : 0.16f) + (float)rnd.NextDouble() * 0.10f;
                    GrowBottle(g, name + "_Bottle" + s + "_" + i, bx, yTop, wallZ + 0.112f + ((float)rnd.NextDouble() - 0.5f) * 0.05f,
                        bh, 0.068f + (float)rnd.NextDouble() * 0.025f, bodies[(i + s * 2) % bodies.Length], caps[(i + s) % caps.Length]);
                }
            }
            Part(g, name + "_LabelStrip", PrimitiveType.Cube, cx, yA - 0.032f, wallZ + 0.236f, w - 0.12f, 0.045f, 0.008f, "Furniture_Chalk", false);
        }

        // Stacked soil bags on the floor (rounded bags: sphere + label patch). Collider on the bottom bag only.
        private static void GrowSoilBags(Transform parent, string name, float x, float z, float yaw, bool big)
        {
            Transform g = Group(parent, name, new Vector3(x, G, z));
            float cs = Mathf.Cos(yaw * Mathf.Deg2Rad), sn = Mathf.Sin(yaw * Mathf.Deg2Rad);
            Part(g, name + "_BagA", PrimitiveType.Sphere, x, G + 0.12f, z, 0.50f, 0.24f, 0.34f, "D_Sack", true, false, 0f, yaw);
            Part(g, name + "_LabelA", PrimitiveType.Cube, x + sn * 0.168f, G + 0.125f, z + cs * 0.168f, 0.20f, 0.085f, 0.014f, "Furniture_Green", false, false, 0f, yaw);
            if (!big) return;
            Part(g, name + "_BagB", PrimitiveType.Sphere, x + 0.03f * cs, G + 0.335f, z - 0.03f * sn, 0.46f, 0.22f, 0.32f, "Furniture_Tan", false, false, 0f, yaw + 7f);
            Part(g, name + "_LabelB", PrimitiveType.Cube, x + 0.03f * cs + sn * 0.155f, G + 0.34f, z - 0.03f * sn + cs * 0.155f, 0.18f, 0.075f, 0.014f, "Furniture_Chalk", false, false, 0f, yaw + 7f);
        }

        // Watering can: body + rim + rising spout + rose head + top handle (local +Z = spout side, yaw rotates it).
        private static void WateringCan(Transform parent, string name, float x, float yBase, float z, float yaw, string bodyMat)
        {
            Transform g = Group(parent, name, new Vector3(x, yBase, z));
            float sn = Mathf.Sin(yaw * Mathf.Deg2Rad), cs = Mathf.Cos(yaw * Mathf.Deg2Rad);
            Part(g, name + "_Body", PrimitiveType.Cylinder, x, yBase + 0.11f, z, 0.16f, 0.11f, 0.16f, bodyMat, false, true);
            Part(g, name + "_Rim", PrimitiveType.Cylinder, x, yBase + 0.225f, z, 0.17f, 0.012f, 0.17f, "Kit_Trim_Dark", false, true);
            Part(g, name + "_Spout", PrimitiveType.Cylinder, x + sn * 0.16f, yBase + 0.155f, z + cs * 0.16f, 0.036f, 0.105f, 0.036f, bodyMat, false, true, 42f, yaw, 0f);
            Part(g, name + "_Rose", PrimitiveType.Cylinder, x + sn * 0.235f, yBase + 0.238f, z + cs * 0.235f, 0.075f, 0.014f, 0.075f, "D_Galvanized", false, true, 42f, yaw, 0f);
            Part(g, name + "_HandleTop", PrimitiveType.Cube, x - sn * 0.05f, yBase + 0.255f, z - cs * 0.05f, 0.028f, 0.028f, 0.17f, bodyMat, false, false, 0f, yaw);
            Part(g, name + "_HandlePost", PrimitiveType.Cube, x - sn * 0.115f, yBase + 0.185f, z - cs * 0.115f, 0.028f, 0.14f, 0.028f, bodyMat, false);
        }

        // Narrow freestanding supply rack against the west wall (open toward +X). 5 boards at 0.12 / 0.56 / 1.00 / 1.44 /
        // 1.80 above the grow floor; bottles, jars, a watering can and folded tarps. Collider on the lowest board only.
        private static void GrowSupplyRack(Transform parent, string name, float x0, float x1, float z0, float z1, float height, int seed)
        {
            Transform g = Group(parent, name, new Vector3((x0 + x1) * 0.5f, G, (z0 + z1) * 0.5f));
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, w = x1 - x0, len = z1 - z0;
            foreach (float px in new[] { x0 + 0.02f, x1 - 0.02f })
                foreach (float pz in new[] { z0 + 0.02f, z1 - 0.02f })
                    Deco(g, name + "_Post", PrimitiveType.Cube, px, G + height * 0.5f, pz, 0.04f, height, 0.04f, "Kit_Wood_Dark");
            float[] by = { 0.12f, 0.56f, 1.00f, 1.44f, 1.80f };
            var rnd = new System.Random(seed);
            string[] bodies = { "Furniture_Chalk", "M_Bottle_Amber", "Furniture_Blue", "Kit_Glass_Dark", "Furniture_Green", "Furniture_Teal" };
            string[] caps = { "Furniture_Red", "Furniture_Chalk", "Furniture_Blue", "Furniture_Brass" };
            for (int b = 0; b < by.Length; b++)
            {
                float yBoard = G + by[b] + 0.0175f;
                Part(g, name + "_Board" + b, PrimitiveType.Cube, cx, yBoard, cz, w - 0.02f, 0.035f, len - 0.02f, "Kit_Wood_Dark", b == 0);
                float top = yBoard + 0.0175f;
                if (b == 0)
                {
                    // 2 big nutrient jugs + wide jar
                    GrowBottle(g, name + "_JugA", cx, top, z0 + 0.20f, 0.30f, 0.11f, "Furniture_Chalk", "Furniture_Blue");
                    GrowBottle(g, name + "_JugB", cx, top, z0 + 0.42f, 0.27f, 0.11f, "M_Bottle_Amber", "Furniture_Red");
                    GrowJar(g, name + "_JarA", cx, top, z0 + 0.68f, 0.11f, 0.15f, "Furniture_Brass");
                    GrowBottle(g, name + "_BottleA", cx, top, z0 + 0.90f, 0.24f, 0.08f, "Furniture_Blue", "Furniture_Chalk");
                }
                else if (b == 1)
                {
                    // watering can + 4 bottles
                    WateringCan(g, name + "_WateringCan", cx, top, z0 + 0.24f, 0f, "Furniture_Green");
                    for (int i = 0; i < 4; i++)
                        GrowBottle(g, name + "_BottleB" + i, cx, top, z0 + 0.60f + i * 0.13f, 0.20f + (float)rnd.NextDouble() * 0.07f, 0.075f, bodies[i % bodies.Length], caps[i % caps.Length]);
                }
                else if (b == 2)
                {
                    // 3 bottles + 2 jars
                    GrowBottle(g, name + "_BottleC0", cx, top, z0 + 0.18f, 0.26f, 0.085f, "Furniture_Chalk", "Furniture_Red");
                    GrowJar(g, name + "_JarB", cx, top, z0 + 0.38f, 0.11f, 0.15f, "Furniture_Brass");
                    GrowJar(g, name + "_JarC", cx, top, z0 + 0.58f, 0.10f, 0.13f, "Furniture_Chalk");
                    GrowBottle(g, name + "_BottleC1", cx, top, z0 + 0.78f, 0.23f, 0.085f, "M_Bottle_Amber", "Furniture_Chalk");
                    GrowBottle(g, name + "_BottleC2", cx, top, z0 + 0.98f, 0.25f, 0.08f, "Furniture_Green", "Furniture_Blue");
                }
                else if (b == 3)
                {
                    for (int i = 0; i < 5; i++)
                        GrowBottle(g, name + "_BottleD" + i, cx, top, z0 + 0.63f + i * 0.115f, 0.18f + (float)rnd.NextDouble() * 0.08f, 0.07f + (float)rnd.NextDouble() * 0.015f, bodies[(i + 2) % bodies.Length], caps[(i + 1) % caps.Length]);
                }
                else
                {
                    // folded tarps on the top board
                    Part(g, name + "_TarpFold0", PrimitiveType.Cube, cx, top + 0.026f, z0 + 0.36f, 0.22f, 0.05f, 0.44f, "Furniture_Tarp", false, false, 0f, 3f, 0f);
                    Part(g, name + "_TarpFold1", PrimitiveType.Cube, cx - 0.005f, top + 0.074f, z0 + 0.37f, 0.20f, 0.045f, 0.40f, "Furniture_Tan", false, false, 0f, -4f, 0f);
                    Part(g, name + "_TarpStrap", PrimitiveType.Cube, cx, top + 0.099f, z0 + 0.37f, 0.21f, 0.012f, 0.035f, "Kit_Trim_Dark", false);
                }
            }
        }

        // Ceiling / wall-corner ducts (west + back), 2 supply grilles, cross-section bands and a floor-to-duct riser in the
        // back-west corner. Only the riser has a collider.
        private static void GrowDucts(Transform parent)
        {
            Transform g = Group(parent, "Grow_Ducts", new Vector3(44.87f, 0f, 55.28f));
            Part(g, "Grow_Duct_West", PrimitiveType.Cube, 44.87f, 2.69f, 55.28f, 0.30f, 0.26f, 4.44f, "D_Galvanized", false);
            for (int i = 0; i < 4; i++)
                Part(g, "Grow_Duct_WestBand" + i, PrimitiveType.Cube, 44.87f, 2.69f, 53.60f + i * 1.10f, 0.315f, 0.275f, 0.05f, "Kit_Trim_Dark", false);
            for (int i = 0; i < 2; i++)
            {
                float gz = 54.35f + i * 1.45f;
                Part(g, "Grow_Duct_Grille" + i, PrimitiveType.Cube, 45.03f, 2.69f, gz, 0.02f, 0.17f, 0.40f, "Kit_Trim_Dark", false);
                for (int s = 0; s < 3; s++)
                    Part(g, "Grow_Duct_Slat" + i + "_" + s, PrimitiveType.Cube, 45.042f, 2.64f + s * 0.05f, gz, 0.012f, 0.025f, 0.36f, "Furniture_Chalk", false);
            }
            Part(g, "Grow_Duct_Back", PrimitiveType.Cube, 46.43f, 2.71f, 57.47f, 2.82f, 0.22f, 0.22f, "D_Galvanized", false);
            for (int i = 0; i < 3; i++)
                Part(g, "Grow_Duct_BackBand" + i, PrimitiveType.Cube, 45.75f + i * 0.70f, 2.71f, 57.47f, 0.05f, 0.235f, 0.235f, "Kit_Trim_Dark", false);
            Part(g, "Grow_Vent_Riser", PrimitiveType.Cylinder, 44.86f, 1.30f, 57.42f, 0.16f, 1.28f, 0.16f, "D_Galvanized", true, true);
            Part(g, "Grow_Vent_Flange", PrimitiveType.Cylinder, 44.86f, G + 0.015f, 57.42f, 0.28f, 0.015f, 0.28f, "Kit_Trim_Dark", false, true);
            Part(g, "Grow_Vent_CollarA", PrimitiveType.Cylinder, 44.86f, 0.72f, 57.42f, 0.19f, 0.035f, 0.19f, "Kit_Trim_Dark", false, true);
            Part(g, "Grow_Vent_CollarB", PrimitiveType.Cylinder, 44.86f, 1.62f, 57.42f, 0.19f, 0.035f, 0.19f, "Kit_Trim_Dark", false, true);
        }

        // Square wall fan box on the east wall (faces -X): frame, back plate, hub, 4 blades, guard wires, bracket, conduit.
        private static void GrowWallFan(Transform parent, string name, float wallX, float y, float z)
        {
            Transform g = Group(parent, name, new Vector3(wallX, 0f, z));
            Part(g, name + "_Frame", PrimitiveType.Cube, wallX - 0.045f, y, z, 0.09f, 0.46f, 0.46f, "Kit_Trim_Dark", false);
            Part(g, name + "_Back", PrimitiveType.Cube, wallX - 0.07f, y, z, 0.06f, 0.38f, 0.38f, "D_Galvanized", false);
            Part(g, name + "_Hub", PrimitiveType.Cylinder, wallX - 0.115f, y, z, 0.09f, 0.035f, 0.09f, "Kit_Trim_Dark", false, true, 0f, 0f, 90f);
            for (int i = 0; i < 4; i++)
                Part(g, name + "_Blade" + i, PrimitiveType.Cube, wallX - 0.10f, y, z, 0.012f, 0.30f, 0.075f, "Furniture_Rubber", false, false, i * 90f, 0f, 0f);
            Part(g, name + "_GuardH", PrimitiveType.Cube, wallX - 0.14f, y, z, 0.012f, 0.02f, 0.42f, "Kit_Trim_Dark", false);
            Part(g, name + "_GuardV", PrimitiveType.Cube, wallX - 0.14f, y, z, 0.012f, 0.42f, 0.02f, "Kit_Trim_Dark", false);
            Part(g, name + "_Mount", PrimitiveType.Cube, wallX - 0.02f, y + 0.27f, z, 0.04f, 0.08f, 0.10f, "Kit_Trim_Dark", false);
            Part(g, name + "_Conduit", PrimitiveType.Cube, wallX - 0.016f, 1.42f, z - 0.28f, 0.03f, 1.12f, 0.03f, "D_Galvanized", false);
            Part(g, name + "_Socket", PrimitiveType.Cube, wallX - 0.02f, 0.92f, z - 0.28f, 0.045f, 0.12f, 0.08f, "Furniture_Chalk", false);
        }

        // Hanging plates: round timer dial + clipboard over the door lintel (front wall z 53.0), vertical thermometer on the
        // west wall (x 44.70) in the front corner.
        private static void GrowThermoPlates(Transform parent)
        {
            Transform g = Group(parent, "Grow_ThermoPlates", new Vector3(46.30f, 0f, 53.0f));
            // round timer plate above the door (lintel x 45.80..46.80, y 2.12..2.82)
            Part(g, "Grow_Timer_Rim", PrimitiveType.Cylinder, 46.36f, 2.44f, 53.025f, 0.27f, 0.0225f, 0.27f, "Kit_Trim_Dark", false, true, 90f);
            Part(g, "Grow_Timer_Face", PrimitiveType.Cylinder, 46.36f, 2.44f, 53.046f, 0.22f, 0.008f, 0.22f, "Furniture_Chalk", false, true, 90f);
            Part(g, "Grow_Timer_HandH", PrimitiveType.Cube, 46.36f, 2.475f, 53.056f, 0.022f, 0.085f, 0.01f, "Kit_Trim_Dark", false);
            Part(g, "Grow_Timer_HandM", PrimitiveType.Cube, 46.395f, 2.44f, 53.056f, 0.07f, 0.02f, 0.01f, "Furniture_Red", false);
            Part(g, "Grow_Timer_Hook", PrimitiveType.Cube, 46.36f, 2.60f, 53.022f, 0.06f, 0.05f, 0.02f, "D_Galvanized", false);
            // clipboard checklist
            Part(g, "Grow_Clipboard_Board", PrimitiveType.Cube, 46.02f, 2.42f, 53.012f, 0.20f, 0.26f, 0.02f, "Furniture_Wood", false);
            Part(g, "Grow_Clipboard_Paper", PrimitiveType.Cube, 46.02f, 2.41f, 53.025f, 0.16f, 0.20f, 0.008f, "Furniture_Chalk", false);
            for (int i = 0; i < 3; i++)
                Part(g, "Grow_Clipboard_Line" + i, PrimitiveType.Cube, 46.02f, 2.46f - i * 0.045f, 53.031f, 0.11f - i * 0.02f, 0.016f, 0.006f, "Kit_Trim_Dark", false);
            Part(g, "Grow_Clipboard_Clip", PrimitiveType.Cube, 46.02f, 2.535f, 53.028f, 0.07f, 0.035f, 0.016f, "D_Galvanized", false);
            // vertical thermometer on the west wall (faces +X) at z 53.44, clear of the drying rack (z >= 53.83)
            Part(g, "Grow_Thermo_Frame", PrimitiveType.Cube, 44.712f, 2.06f, 53.44f, 0.024f, 0.62f, 0.17f, "Kit_Wood_Dark", false);
            Part(g, "Grow_Thermo_Face", PrimitiveType.Cube, 44.726f, 2.06f, 53.44f, 0.018f, 0.54f, 0.12f, "Furniture_Chalk", false);
            Part(g, "Grow_Thermo_Tube", PrimitiveType.Cube, 44.737f, 2.05f, 53.425f, 0.010f, 0.30f, 0.024f, "Furniture_Red", false);
            Part(g, "Grow_Thermo_Bulb", PrimitiveType.Sphere, 44.737f, 1.86f, 53.425f, 0.046f, 0.046f, 0.046f, "Furniture_Red", false);
            for (int i = 0; i < 4; i++)
                Part(g, "Grow_Thermo_Tick" + i, PrimitiveType.Cube, 44.737f, 1.92f + i * 0.08f, 53.475f, 0.008f, 0.014f, 0.05f, "Kit_Trim_Dark", false);
        }

        // =====================================================================================================
        //  Wave 5: hardware-store extras (both stores) - pegboard tool wall, rope coil, counter paint display + parts
        //  bins, shelf price-tag cards. All wall / counter pieces: no colliders (no keep-out impact).
        // =====================================================================================================
        // Decoration primitive without a collider (Part with collider = false, cylinderScale = false).
        private static GameObject Deco(Transform parent, string name, PrimitiveType type, float cx, float cy, float cz, float sx, float sy, float sz, string matName, float rotX = 0f, float rotY = 0f, float rotZ = 0f)
        {
            return Part(parent, name, type, cx, cy, cz, sx, sy, sz, matName, false, false, rotX, rotY, rotZ);
        }

        private static void PegboardToolWall(Transform parent, string name, float wallX, float z0, float z1, float y0, float y1, bool facesEast, int seed)
        {
            Transform g = Group(parent, name, new Vector3(wallX, F, (z0 + z1) * 0.5f));
            float dir = facesEast ? 1f : -1f;      // +1: wall on the west side (tools face +X); -1: wall on the east side
            float zc = (z0 + z1) * 0.5f, zl = z1 - z0, yc = (y0 + y1) * 0.5f, yl = y1 - y0;
            float fx = wallX + dir * 0.055f;       // tool plane in front of the 4 cm board
            Deco(g, name + "_Board", PrimitiveType.Cube, wallX + dir * 0.02f, yc, zc, 0.04f, yl, zl, "D_Wood_Pale");
            for (int i = 0; i < 2; i++)
                Deco(g, name + "_FrameH" + i, PrimitiveType.Cube, wallX + dir * 0.03f, i == 0 ? y1 + 0.025f : y0 - 0.025f, zc, 0.06f, 0.05f, zl + 0.10f, "Kit_Wood_Dark");
            for (int i = 0; i < 2; i++)
                Deco(g, name + "_FrameV" + i, PrimitiveType.Cube, wallX + dir * 0.03f, yc, i == 0 ? z0 - 0.025f : z1 + 0.025f, 0.06f, yl + 0.02f, 0.05f, "Kit_Wood_Dark");
            Deco(g, name + "_ToolRail", PrimitiveType.Cube, fx + dir * 0.012f, y1 - 0.11f, zc, 0.024f, 0.05f, zl - 0.14f, "Kit_Trim_Dark");
            float cA = z0 + zl * 0.14f, cB = z0 + zl * 0.38f, cC = z0 + zl * 0.62f, cD = z0 + zl * 0.86f;
            float yT = y1 - 0.36f, yB = y0 + 0.30f;
            // ---- top row: claw hammer (A), pipe wrench (B), handsaw (C), mallet (D)
            Deco(g, name + "_HammerHandle", PrimitiveType.Cube, fx, yT - 0.02f, cA, 0.032f, 0.34f, 0.045f, "Kit_Wood_Dark");
            Deco(g, name + "_HammerHead", PrimitiveType.Cube, fx, yT + 0.15f, cA + 0.02f, 0.055f, 0.10f, 0.21f, "Kit_Metal_Rust");
            Deco(g, name + "_PipeWrenchBar", PrimitiveType.Cube, fx, yT, cB, 0.032f, 0.42f, 0.05f, "Furniture_Red");
            Deco(g, name + "_PipeWrenchJawA", PrimitiveType.Cube, fx, yT + 0.17f, cB + 0.03f, 0.055f, 0.11f, 0.13f, "Kit_Metal_Rust");
            Deco(g, name + "_PipeWrenchJawB", PrimitiveType.Cube, fx, yT + 0.09f, cB + 0.03f, 0.05f, 0.06f, 0.11f, "Kit_Metal_Rust");
            Deco(g, name + "_SawBlade", PrimitiveType.Cube, fx, yT, cC + 0.08f, 0.018f, 0.20f, 0.44f, "D_Galvanized");
            Deco(g, name + "_SawTeeth", PrimitiveType.Cube, fx, yT - 0.113f, cC + 0.08f, 0.02f, 0.028f, 0.44f, "Kit_Trim_Dark");
            Deco(g, name + "_SawHandle", PrimitiveType.Cube, fx, yT + 0.02f, cC - 0.16f, 0.04f, 0.15f, 0.12f, "Furniture_Blue");
            Deco(g, name + "_MalletHandle", PrimitiveType.Cube, fx, yT - 0.04f, cD, 0.035f, 0.32f, 0.045f, "Kit_Wood_Dark");
            Deco(g, name + "_MalletHead", PrimitiveType.Cube, fx, yT + 0.11f, cD, 0.08f, 0.14f, 0.19f, "Furniture_Tan");
            // ---- bottom row: adjustable wrench (A), screwdriver rail (B), pliers (C), hacksaw (D)
            Deco(g, name + "_WrenchBar", PrimitiveType.Cube, fx, yB - 0.01f, cA, 0.03f, 0.26f, 0.055f, "D_Galvanized");
            Deco(g, name + "_WrenchJawA", PrimitiveType.Cube, fx, yB + 0.14f, cA + 0.02f, 0.04f, 0.08f, 0.14f, "D_Galvanized");
            Deco(g, name + "_WrenchJawB", PrimitiveType.Cube, fx, yB - 0.155f, cA, 0.04f, 0.05f, 0.09f, "D_Galvanized");
            Deco(g, name + "_DriverRail", PrimitiveType.Cube, fx + dir * 0.012f, yB + 0.09f, cB, 0.03f, 0.055f, 0.34f, "Kit_Wood_Dark");
            for (int i = 0; i < 3; i++)
            {
                float dz = cB - 0.11f + i * 0.11f;
                Deco(g, name + "_DriverHandle" + i, PrimitiveType.Cube, fx + dir * 0.02f, yB + 0.02f, dz, 0.035f, 0.13f, 0.045f, i == 0 ? "Furniture_Red" : (i == 1 ? "Furniture_Blue" : "Furniture_Yellow"));
                Deco(g, name + "_DriverShaft" + i, PrimitiveType.Cube, fx + dir * 0.02f, yB - 0.11f, dz, 0.016f, 0.15f, 0.016f, "D_Galvanized");
            }
            Deco(g, name + "_PliersA", PrimitiveType.Cube, fx + dir * 0.012f, yB - 0.01f, cC - 0.02f, 0.03f, 0.26f, 0.035f, "Furniture_Red", 0f, 0f, 13f);
            Deco(g, name + "_PliersB", PrimitiveType.Cube, fx + dir * 0.012f, yB - 0.01f, cC + 0.02f, 0.03f, 0.26f, 0.035f, "Furniture_Red", 0f, 0f, -13f);
            Deco(g, name + "_HackFrame", PrimitiveType.Cube, fx, yB + 0.03f, cD - 0.01f, 0.03f, 0.055f, 0.40f, "Furniture_Red");
            Deco(g, name + "_HackBlade", PrimitiveType.Cube, fx, yB - 0.035f, cD - 0.01f, 0.018f, 0.045f, 0.38f, "D_Galvanized");
            Deco(g, name + "_HackGrip", PrimitiveType.Cube, fx, yB - 0.06f, cD - 0.22f, 0.045f, 0.12f, 0.07f, "Furniture_Blue");
            // ---- hooks + hanging price-tag cards under the bottom row
            var rnd = new System.Random(seed * 331 + 5);
            float[] hz = { (cA + cB) * 0.5f, (cB + cC) * 0.5f, (cC + cD) * 0.5f, cD };
            for (int i = 0; i < hz.Length; i++)
            {
                float hy = yB - 0.20f + ((float)rnd.NextDouble() - 0.5f) * 0.02f;
                Deco(g, name + "_Hook" + i, PrimitiveType.Cube, fx + dir * 0.01f, hy + 0.03f, hz[i], 0.04f, 0.03f, 0.03f, "D_Galvanized");
                Deco(g, name + "_Tag" + i, PrimitiveType.Cube, fx + dir * 0.008f, hy - 0.03f, hz[i], 0.012f, 0.09f, 0.06f, "Furniture_Chalk");
                Deco(g, name + "_TagBar" + i, PrimitiveType.Cube, fx + dir * 0.012f, hy - 0.015f, hz[i], 0.008f, 0.022f, 0.042f, "Furniture_Red");
            }
        }

        private static void RopeCoil(Transform parent, string name, float wallX, float y, float z, bool facesEast, float dia)
        {
            Transform g = Group(parent, name, new Vector3(wallX, 0f, z));
            float dir = facesEast ? 1f : -1f;
            Deco(g, name + "_Board", PrimitiveType.Cube, wallX + dir * 0.015f, y, z, 0.03f, 0.16f, 0.16f, "Kit_Wood_Dark");
            Deco(g, name + "_Peg", PrimitiveType.Cylinder, wallX + dir * 0.06f, y, z, 0.05f, 0.03f, 0.05f, "Kit_Trim_Dark", 0f, 0f, 90f);
            float[] f = { 1f, 0.80f, 0.60f, 0.40f };
            for (int i = 0; i < f.Length; i++)
                Deco(g, name + "_Coil" + i, PrimitiveType.Cylinder, wallX + dir * (0.085f + i * 0.02f), y, z, dia * f[i], 0.022f, dia * f[i],
                    i % 2 == 0 ? "Furniture_Tan" : "Furniture_Straw", 0f, 0f, 90f);
            Deco(g, name + "_Tail", PrimitiveType.Cube, wallX + dir * 0.10f, y - dia * 0.5f - 0.05f, z + 0.02f, 0.035f, 0.14f, 0.035f, "Furniture_Tan");
        }

        // Small no-collider paint can for counter tops.
        private static void CounterCan(Transform parent, string name, float x, float z, float yBase, string lidMat)
        {
            Part(parent, name + "_Tin", PrimitiveType.Cylinder, x, yBase + 0.11f, z, 0.20f, 0.11f, 0.20f, "Kit_Metal_Rust", false, true);
            Part(parent, name + "_Label", PrimitiveType.Cylinder, x, yBase + 0.115f, z, 0.204f, 0.05f, 0.204f, lidMat, false, true);
            Part(parent, name + "_Lid", PrimitiveType.Cylinder, x, yBase + 0.232f, z, 0.212f, 0.012f, 0.212f, lidMat, false, true);
        }

        // Counter-top paint display: 3 cans (2 + 1 stacked), loose lids, fanned colour swatch cards on a wood base,
        // leaning price-tag cards. ~0.95 m wide, centred on x (counter z ~10.52).
        private static void CounterPaintDisplay(Transform parent, string name, float x, float z, float yTop, string accentMat)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            CounterCan(g, name + "_CanA", x - 0.26f, z + 0.02f, yTop, "Furniture_Red");
            CounterCan(g, name + "_CanB", x - 0.02f, z - 0.02f, yTop, "Furniture_Blue");
            CounterCan(g, name + "_CanC", x - 0.14f, z, yTop + 0.244f, "Furniture_Green");
            Part(g, name + "_LidFlat", PrimitiveType.Cylinder, x + 0.05f, yTop + 0.012f, z + 0.22f, 0.21f, 0.012f, 0.21f, accentMat, false, true);
            Part(g, name + "_LidLean", PrimitiveType.Cylinder, x - 0.39f, yTop + 0.10f, z + 0.05f, 0.21f, 0.012f, 0.21f, "Furniture_Yellow", false, true, 0f, 0f, 68f);
            // swatch fan stand
            float sx = x + 0.30f;
            Part(g, name + "_SwatchBase", PrimitiveType.Cube, sx, yTop + 0.03f, z, 0.34f, 0.06f, 0.24f, "Kit_Wood_Dark", false);
            string[] cols = { "Furniture_Red", "Furniture_Yellow", "Furniture_Blue", "Furniture_Green", "D_Paint_White", "Furniture_Teal" };
            for (int i = 0; i < 6; i++)
                Part(g, name + "_Swatch" + i, PrimitiveType.Cube, sx - 0.13f + i * 0.052f, yTop + 0.17f, z - 0.02f + i * 0.008f, 0.016f, 0.22f, 0.15f, cols[i], false, false, 0f, -28f + i * 11f, 0f);
            // leaning price cards along the counter front
            for (int i = 0; i < 4; i++)
            {
                Part(g, name + "_Tag" + i, PrimitiveType.Cube, x - 0.28f + i * 0.16f, yTop + 0.035f, z + 0.19f, 0.11f, 0.07f, 0.012f, "Furniture_Chalk", false, false, -24f, (i - 1.5f) * 12f, 0f);
                Part(g, name + "_TagBar" + i, PrimitiveType.Cube, x - 0.28f + i * 0.16f, yTop + 0.05f, z + 0.203f, 0.075f, 0.022f, 0.012f, i % 2 == 0 ? "Furniture_Red" : "Kit_Trim_Dark", false, false, -24f, (i - 1.5f) * 12f, 0f);
            }
        }

        // Row of open-front parts bins on a counter top (0.30 m pitch: count * 0.30 wide), hardware bits poking out,
        // label cards and a standing price card in the last bin.
        private static void CounterPartsBins(Transform parent, string name, float x, float z, float yTop, int count)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            string[] cols = { "Furniture_Blue", "Furniture_Red", "Furniture_Teal", "Furniture_Green" };
            for (int i = 0; i < count; i++)
            {
                float bx = x + (i - (count - 1) * 0.5f) * 0.30f;
                string c = cols[i % cols.Length];
                Part(g, name + "_Bin" + i + "_Bottom", PrimitiveType.Cube, bx, yTop + 0.012f, z, 0.28f, 0.024f, 0.38f, c, false);
                Part(g, name + "_Bin" + i + "_Back", PrimitiveType.Cube, bx, yTop + 0.12f, z - 0.18f, 0.28f, 0.24f, 0.02f, c, false);
                Part(g, name + "_Bin" + i + "_Front", PrimitiveType.Cube, bx, yTop + 0.055f, z + 0.18f, 0.28f, 0.11f, 0.02f, c, false);
                Part(g, name + "_Bin" + i + "_SideL", PrimitiveType.Cube, bx - 0.13f, yTop + 0.10f, z, 0.02f, 0.20f, 0.36f, c, false);
                Part(g, name + "_Bin" + i + "_SideR", PrimitiveType.Cube, bx + 0.13f, yTop + 0.10f, z, 0.02f, 0.20f, 0.36f, c, false);
                Part(g, name + "_Bin" + i + "_Inside", PrimitiveType.Cube, bx, yTop + 0.10f, z - 0.015f, 0.235f, 0.15f, 0.31f, "Kit_Trim_Dark", false);
                Part(g, name + "_Bin" + i + "_ItemA", PrimitiveType.Cylinder, bx - 0.05f + i * 0.02f, yTop + 0.155f, z + 0.04f, 0.05f, 0.035f, 0.05f, "D_Galvanized", false, true);
                Part(g, name + "_Bin" + i + "_ItemB", PrimitiveType.Cube, bx + 0.06f, yTop + 0.15f, z - 0.04f, 0.07f, 0.05f, 0.09f, i % 2 == 0 ? "Furniture_Brass" : "Kit_Metal_Rust", false, false, 0f, 20f + i * 15f, 0f);
                Part(g, name + "_Bin" + i + "_Label", PrimitiveType.Cube, bx, yTop + 0.055f, z + 0.192f, 0.18f, 0.085f, 0.012f, "Furniture_Chalk", false);
                Part(g, name + "_Bin" + i + "_LabelBar", PrimitiveType.Cube, bx, yTop + 0.062f, z + 0.197f, 0.12f, 0.022f, 0.012f, "Furniture_Red", false);
            }
            float px = x + (count - 1) * 0.15f;
            Part(g, name + "_PriceCard", PrimitiveType.Cube, px, yTop + 0.225f, z + 0.06f, 0.10f, 0.11f, 0.012f, "Furniture_Chalk", false, false, -12f, 8f, 0f);
            Part(g, name + "_PriceBar", PrimitiveType.Cube, px + 0.008f, yTop + 0.225f, z + 0.068f, 0.07f, 0.03f, 0.012f, "Furniture_Red", false, false, -12f, 8f, 0f);
        }

        // Price-tag cards clipped over shelf-board front edges (faceX = board front face, dir = outward X sign).
        private static void ShelfPriceTags(Transform parent, string name, float faceX, float dir, float z0, float z1, float[] shelfTops, int perRow, int seed)
        {
            Transform g = Group(parent, name, new Vector3(faceX, 0f, (z0 + z1) * 0.5f));
            var rnd = new System.Random(seed * 173 + 9);
            for (int r = 0; r < shelfTops.Length; r++)
                for (int i = 0; i < perRow; i++)
                {
                    float t = perRow <= 1 ? 0.5f : i / (float)(perRow - 1);
                    float z = z0 + 0.15f + t * (z1 - z0 - 0.30f) + ((float)rnd.NextDouble() - 0.5f) * 0.10f;
                    float y = shelfTops[r] + ((float)rnd.NextDouble() - 0.5f) * 0.016f;
                    Part(g, name + "_Card" + r + "_" + i, PrimitiveType.Cube, faceX + dir * 0.006f, y, z, 0.010f, 0.075f, 0.11f, "Furniture_Chalk", false, false, 0f, 0f, ((float)rnd.NextDouble() - 0.5f) * 6f);
                    Part(g, name + "_CardBar" + r + "_" + i, PrimitiveType.Cube, faceX + dir * 0.010f, y + 0.016f, z, 0.008f, 0.024f, 0.075f, i % 2 == 0 ? "Furniture_Red" : "Kit_Trim_Dark", false);
                }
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
            // ---- depth pass clutter (City_B hardware): tool wall, paint shelf + swatches, broom corner, hand truck
            // by the door, tarp + sack piles, coiled hose, hanging sign plates
            BeginClutter();
            HangingToolWall(g, "CBHW_ToolWall_East", 61.75f, 18.50f, 20.30f, 1.25f, 2.55f, false);
            PaintShelf(g, "CBHW_PaintShelf", 61.15f, 61.75f, 12.35f, 13.60f, 1.86f, false);
            BroomCorner(g, "CBHW_BroomCorner", 61.70f, 21.15f, false);
            Dolly(g, "CBHW_Dolly", 52.9f, 21.25f);
            TarpStack(g, "CBHW_TarpStack", 59.9f, 18.6f, 1.0f, 0.72f, -6f);
            SackPile(g, "CBHW_SackPile", 40.6f, 6.9f, 4, 37);
            HoseCoil(g, "CBHW_HoseCoil", 61.72f, 1.55f, 15.55f, false, "Furniture_Hose");
            CeilingSign(g, "CBHW_HangSign_A", 50.0f, 3.75f, 12.2f, 5.10f, 1.30f, 0.38f, "Furniture_Chalk", "CityB_Accent_A", 2);
            CeilingSign(g, "CBHW_HangSign_B", 50.0f, 3.75f, 17.6f, 5.10f, 1.30f, 0.38f, "Furniture_Chalk", "CityB_Accent_B", 2);
            CeilingSign(g, "CBHW_HangSign_C", 41.6f, 3.95f, 19.5f, 5.10f, 1.10f, 0.34f, "Furniture_Chalk", "Furniture_Blue", 2);
            // ---- wave 5: east-wall pegboard above the barrels (z 15.20..17.02, y 1.16..2.42), rope coil in the west-wall
            // gap (z 16.55), paint-can stack + swatch fan + parts bins on the free east half of the counter, price tags on
            // the west shelves. (Blue Lantern bar interior untouched this wave: hero stool/table zone.)
            // pegboard z 16.00..17.82: the existing CBHW_HoseCoil hangs at z 15.55 (15.33..15.77) and the tool wall starts 18.50
            PegboardToolWall(g, "CBHW_Pegboard_East", 61.75f, 16.00f, 17.82f, 1.16f, 2.42f, false, 5);
            RopeCoil(g, "CBHW_RopeCoil_W", 38.25f, 1.88f, 16.55f, true, 0.44f);
            // counter top y = 1.22: paint display at 50.75, parts bins at 52.15 (west of the Wave-4 hero cash register at
            // 53.12..53.62, east of CounterDetails 45.1..47.4)
            CounterPaintDisplay(g, "CBHW_CounterPaint", 50.75f, 10.52f, 1.22f, "CityB_Accent_A");
            CounterPartsBins(g, "CBHW_CounterBins", 52.15f, 10.52f, 1.22f, 3);
            ShelfPriceTags(g, "CBHW_ShelfTags_WestB", 38.91f, 1f, 9.85f, 12.55f, new[] { 0.6875f, 1.1975f }, 3, 93);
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
            // ---- depth pass clutter (Blue Lantern): dartboard cabinet, bar mats + floor runner, glass racks, wall
            // bottle shelves, coat hooks, pendant lamps (emissive bulbs), back-room barrel rack + bottle crates,
            // jukebox stool, wall pictures
            BeginClutter();
            DartCabinet(g, "Bar_DartCabinet", 69.4f, 11.1f, 1.85f, 2);
            BarMat(g, "Bar_BarMat_1", 75.2f, 1.287f, 14.42f, 0.62f, 0.32f);
            BarMat(g, "Bar_BarMat_2", 77.4f, 1.287f, 14.42f, 0.62f, 0.32f);
            BarMat(g, "Bar_BarMat_3", 82.2f, 1.287f, 14.42f, 0.62f, 0.32f);
            FloorRunner(g, "Bar_BarRunner", 75.5f, 84.5f, 13.05f, 0.80f);
            GlassRack(g, "Bar_GlassRack_A", 77.0f, 79.4f, 2.01f, 11.225f, 3);
            GlassRack(g, "Bar_GlassRack_B", 80.0f, 82.4f, 2.01f, 11.225f, 3);
            WallBottleShelf(g, "Bar_WallShelf_A", 71.2f, 85.4f, 2.55f, 11.10f, 4);
            WallBottleShelf(g, "Bar_WallShelf_B", 71.2f, 85.4f, 2.95f, 11.10f, 5);
            CoatHookRail(g, "Bar_CoatHooks", 73.6f, 75.8f, 1.58f, 21.75f);
            PendantLamp(g, "Bar_Pendant_A", 75.0f, 4.30f, 14.55f, 2.42f, 0.34f, "Furniture_Brass");
            PendantLamp(g, "Bar_Pendant_B", 77.4f, 4.30f, 14.55f, 2.42f, 0.34f, "Furniture_Green");
            PendantLamp(g, "Bar_Pendant_C", 82.2f, 4.30f, 14.55f, 2.42f, 0.34f, "Furniture_Brass");
            PendantLamp(g, "Bar_Pendant_D", 84.4f, 4.30f, 14.55f, 2.42f, 0.34f, "Furniture_Green");
            PendantLamp(g, "Bar_Pendant_Pool", 81.6f, 4.30f, 17.40f, 2.15f, 0.40f, "Furniture_Green");
            BarrelRack(g, "Bar_BarrelRack", 68.3f, 2.25f, 2, 2);
            BottleCrateStack(g, "Bar_BackBottleCrates_A", 79.4f, 3.25f, 3f, 2, 61);
            BottleCrateStack(g, "Bar_BackBottleCrates_B", 82.2f, 3.3f, -5f, 1, 62);
            JukeStool(g, "Bar_JukeStool", 88.25f, 20.7f, "Furniture_Red");
            WallPicture(g, "Bar_Picture_East", 89.70f, 2.55f, 14.80f, 270f, 1.0f, 0.70f, 2, "Kit_Wood_Dark", "Furniture_Teal");
            WallPicture(g, "Bar_Picture_West", 66.30f, 2.45f, 15.00f, 90f, 0.90f, 0.66f, 1, "Kit_Wood_Dark", "Furniture_Blue");
            WallPicture(g, "Bar_Picture_BackA", 80.3f, 2.62f, 2.25f, 0f, 0.90f, 0.68f, 3, "Kit_Wood_Dark", "Furniture_Green");
            WallPicture(g, "Bar_Picture_BackB", 72.4f, 2.70f, 2.25f, 0f, 1.00f, 0.72f, 1, "Kit_Wood_Dark", "CityB_Accent_B");
            // ---- wave 3 (Red Mesa cantina flavour): desert-sun plates, sombreros, chilli ristras, wall lanterns, wagon
            // wheels, saddle / boot / hat racks, serape, cabinet bottle row, table candles, saddle stand, keg + crate stacks
            BlueLanternCantina(g);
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
        //  Depth-pass clutter builders (tool wall, paint shelf + swatches, broom corner, tarps, sacks, hose coil,
        //  ceiling-hung sign plates, dartboard cabinet, bar mats, glass racks, wall bottle shelves, coat hooks,
        //  pendant lamp shades, barrel rack, bottle crates, jukebox stool, wall pictures)
        //  Floor-standing pieces get one collider on the main body; everything else is no-collider dressing.
        // =====================================================================================================

        private static void HangingToolWall(Transform parent, string name, float wallX, float z0, float z1, float y0, float y1, bool facesEast)
        {
            Transform g = Group(parent, name, new Vector3(wallX, F, (z0 + z1) * 0.5f));
            float dir = facesEast ? 1f : -1f;         // +1: wall on the west side, tools face +X ; -1: wall on the east side, tools face -X
            float zc = (z0 + z1) * 0.5f, zl = z1 - z0, yc = (y0 + y1) * 0.5f, yl = y1 - y0;
            float fx = wallX + dir * 0.062f;          // tool plane (in front of the 4.5 cm board)
            Part(g, name + "_Board", PrimitiveType.Cube, wallX + dir * 0.0225f, yc, zc, 0.045f, yl, zl, "Furniture_Wood");
            Part(g, name + "_RailTop", PrimitiveType.Cube, wallX + dir * 0.05f, y1 + 0.02f, zc, 0.05f, 0.07f, zl + 0.10f, "Kit_Wood_Dark");
            Part(g, name + "_RailBot", PrimitiveType.Cube, wallX + dir * 0.05f, y0 - 0.02f, zc, 0.05f, 0.07f, zl + 0.10f, "Kit_Wood_Dark");
            Part(g, name + "_RailA", PrimitiveType.Cube, wallX + dir * 0.05f, yc, z0 - 0.025f, 0.05f, yl + 0.11f, 0.06f, "Kit_Wood_Dark");
            Part(g, name + "_RailB", PrimitiveType.Cube, wallX + dir * 0.05f, yc, z1 + 0.025f, 0.05f, yl + 0.11f, 0.06f, "Kit_Wood_Dark");
            float[] zs = { z0 + 0.19f, z0 + zl * 0.5f, z1 - 0.19f };
            // top row: three hammers (handle + head)
            for (int i = 0; i < 3; i++)
            {
                Part(g, name + "_HammerHandle" + i, PrimitiveType.Cube, fx, y1 - 0.24f, zs[i], 0.035f, 0.34f, 0.05f, "Kit_Wood_Dark");
                Part(g, name + "_HammerHead" + i, PrimitiveType.Cube, fx, y1 - 0.08f, zs[i] + 0.02f, 0.06f, 0.10f, 0.22f, "Kit_Metal_Rust");
            }
            // middle row: saw (left), big wrench (centre), spirit level (right)
            float ym = y0 + yl * 0.50f;
            Part(g, name + "_SawBlade", PrimitiveType.Cube, fx, ym, zs[0] + 0.08f, 0.02f, 0.24f, 0.52f, "D_Galvanized");
            Part(g, name + "_SawHandle", PrimitiveType.Cube, fx, ym + 0.04f, zs[0] - 0.22f, 0.045f, 0.16f, 0.13f, "Furniture_Red");
            Part(g, name + "_WrenchBar", PrimitiveType.Cube, fx, ym, zs[1], 0.03f, 0.36f, 0.06f, "D_Galvanized");
            Part(g, name + "_WrenchJawA", PrimitiveType.Cube, fx, ym + 0.20f, zs[1], 0.04f, 0.10f, 0.14f, "D_Galvanized");
            Part(g, name + "_WrenchJawB", PrimitiveType.Cube, fx, ym - 0.19f, zs[1], 0.04f, 0.08f, 0.11f, "D_Galvanized");
            Part(g, name + "_LevelBody", PrimitiveType.Cube, fx, ym, zs[2], 0.045f, 0.08f, 0.56f, "Furniture_Yellow");
            Part(g, name + "_LevelVialA", PrimitiveType.Cube, fx + dir * 0.026f, ym, zs[2] - 0.12f, 0.012f, 0.035f, 0.09f, "Furniture_Green");
            Part(g, name + "_LevelVialB", PrimitiveType.Cube, fx + dir * 0.026f, ym, zs[2] + 0.12f, 0.012f, 0.035f, 0.09f, "Furniture_Green");
            // bottom row: pliers (left), screwdriver rack (centre), hacksaw (right)
            float yb = y0 + yl * 0.22f;
            Part(g, name + "_PliersA", PrimitiveType.Cube, fx, yb, zs[0] - 0.03f, 0.03f, 0.26f, 0.035f, "Furniture_Red", false, false, 14f);
            Part(g, name + "_PliersB", PrimitiveType.Cube, fx, yb, zs[0] + 0.03f, 0.03f, 0.26f, 0.035f, "Furniture_Red", false, false, -14f);
            Part(g, name + "_DriverRack", PrimitiveType.Cube, fx, yb + 0.11f, zs[1], 0.04f, 0.06f, 0.36f, "Kit_Wood_Dark");
            for (int i = 0; i < 3; i++)
            {
                float dz = zs[1] - 0.11f + i * 0.11f;
                Part(g, name + "_DriverHandle" + i, PrimitiveType.Cube, fx + dir * 0.01f, yb + 0.02f, dz, 0.035f, 0.14f, 0.045f, i == 0 ? "Furniture_Red" : (i == 1 ? "Furniture_Blue" : "Furniture_Yellow"));
                Part(g, name + "_DriverShaft" + i, PrimitiveType.Cube, fx + dir * 0.01f, yb - 0.12f, dz, 0.016f, 0.16f, 0.016f, "D_Galvanized");
            }
            Part(g, name + "_HackFrame", PrimitiveType.Cube, fx, yb, zs[2] - 0.02f, 0.03f, 0.06f, 0.46f, "Furniture_Blue");
            Part(g, name + "_HackBlade", PrimitiveType.Cube, fx, yb - 0.07f, zs[2] - 0.02f, 0.018f, 0.05f, 0.44f, "D_Galvanized");
        }

        private static void PaintShelf(Transform parent, string name, float x0, float x1, float z0, float z1, float height, bool aislePlusX)
        {
            Transform g = Group(parent, name, new Vector3((x0 + x1) * 0.5f, F, (z0 + z1) * 0.5f));
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, w = x1 - x0, d = z1 - z0;
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Part(g, name + "_Post", PrimitiveType.Cube, cx + sx * (w * 0.5f - 0.035f), F + height * 0.5f, cz + sz * (d * 0.5f - 0.035f), 0.07f, height, 0.07f, "Kit_Wood_Dark");
            float gap = (height - 0.06f) / 3f;
            float faceX = aislePlusX ? x1 : x0, fdir = aislePlusX ? 1f : -1f;
            string[] cols = { "Furniture_Red", "Furniture_Blue", "Furniture_Green", "Furniture_Yellow", "Furniture_Orange", "Furniture_Purple", "Furniture_Teal", "D_Paint_White" };
            for (int b = 0; b < 3; b++)
            {
                float y = F + 0.06f + b * gap;
                Part(g, name + "_Board" + (b + 1), PrimitiveType.Cube, cx, y, cz, w - 0.02f, 0.035f, d - 0.02f, "Kit_Wood_Dark");
                if (b < 2)
                {
                    int n = Mathf.Clamp(Mathf.FloorToInt((d - 0.16f) / 0.26f), 2, 6);
                    for (int i = 0; i < n; i++)
                    {
                        float pz = cz - (d - 0.34f) * 0.5f + i * (d - 0.34f) / Mathf.Max(1, n - 1);
                        PaintCan(g, name + "_Can" + b + "_" + i, cx, pz, y + 0.0175f, cols[(b * 3 + i) % cols.Length]);
                        if (i == 0) PaintCan(g, name + "_Can" + b + "_" + i + "b", cx, pz, y + 0.0175f + 0.24f, cols[(b * 3 + i + 4) % cols.Length]);
                    }
                }
            }
            // colour swatch board hung on the aisle face above the top board (2 rows x 4 chips)
            float py0 = F + 0.06f + 2f * gap + 0.06f;
            Part(g, name + "_SwatchBoard", PrimitiveType.Cube, faceX + fdir * 0.028f, py0 + 0.20f, cz, 0.055f, 0.40f, d - 0.06f, "Furniture_Chalk");
            for (int r = 0; r < 2; r++)
                for (int c = 0; c < 4; c++)
                    Part(g, name + "_Swatch" + r + c, PrimitiveType.Cube, faceX + fdir * 0.063f, py0 + 0.11f + r * 0.17f, cz - (d - 0.30f) * 0.5f + c * (d - 0.30f) / 3f, 0.012f, 0.13f, 0.16f, cols[(r * 4 + c) % cols.Length], false);
        }

        private static void BroomCorner(Transform parent, string name, float wallX, float z, bool facesEast)
        {
            Transform g = Group(parent, name, new Vector3(wallX, F, z));
            float dir = facesEast ? 1f : -1f;      // -1: wall on the east (+X) side
            Part(g, name + "_HookRail", PrimitiveType.Cube, wallX + dir * 0.02f, 1.53f, z, 0.04f, 0.07f, 0.66f, "Kit_Wood_Dark");
            for (int i = 0; i < 2; i++)
            {
                float bz = z - 0.13f + i * 0.26f;
                // broom leaning on the wall: handle top at the hook rail, head on the floor 20 cm out from the wall
                Part(g, name + "_Handle" + i, PrimitiveType.Cylinder, wallX + dir * 0.10f, F + 0.78f, bz, 0.032f, 0.72f, 0.032f, i == 0 ? "Kit_Wood_Dark" : "Furniture_Blue", false, true, 0f, 0f, dir * 8f);
                Part(g, name + "_Head" + i, PrimitiveType.Cube, wallX + dir * 0.215f, F + 0.07f, bz, 0.10f, 0.10f, 0.34f, "Furniture_Tan");
                Part(g, name + "_HeadBand" + i, PrimitiveType.Cube, wallX + dir * 0.215f, F + 0.135f, bz, 0.11f, 0.03f, 0.36f, "Furniture_Red", false);
            }
            // folded step stool leaning on the wall below the hook rail (one collider)
            float sx = wallX + dir * 0.17f;
            Part(g, name + "_StoolFrameA", PrimitiveType.Cube, sx, F + 0.32f, z, 0.05f, 0.66f, 0.42f, "Furniture_Blue", true, false, 0f, 0f, dir * 11f);
            Part(g, name + "_StoolFrameB", PrimitiveType.Cube, sx + dir * 0.10f, F + 0.32f, z, 0.05f, 0.66f, 0.42f, "Furniture_Blue", false, false, 0f, 0f, dir * 11f);
            Part(g, name + "_StoolTread", PrimitiveType.Cube, sx + dir * 0.065f, F + 0.635f, z, 0.22f, 0.05f, 0.44f, "Kit_Trim_Dark", false);
            Part(g, name + "_Dustpan", PrimitiveType.Cube, wallX + dir * 0.21f, F + 0.035f, z - 0.36f, 0.26f, 0.05f, 0.26f, "Furniture_Red", false);
        }

        private static void TarpStack(Transform parent, string name, float x, float z, float w, float d, float yaw)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            float cs = Mathf.Cos(yaw * Mathf.Deg2Rad), sn = Mathf.Sin(yaw * Mathf.Deg2Rad);
            string[] mats = { "Furniture_Tarp", "Furniture_Tan", "Furniture_Tarp" };
            for (int i = 0; i < 3; i++)
            {
                float ox = i % 2 == 0 ? -0.03f : 0.04f, oz = i == 1 ? 0.05f : -0.04f;
                float px = x + ox * cs + oz * sn, pz = z - ox * sn + oz * cs;
                Part(g, name + "_Fold" + i, PrimitiveType.Cube, px, F + 0.07f + i * 0.115f, pz, w - i * 0.06f, 0.11f, d - i * 0.04f, mats[i], i == 0, false, 0f, yaw + (i == 1 ? 5f : -3f));
            }
            // rolled-up tarp lying on the floor beside the stack
            float rx = x + (d * 0.5f + 0.12f) * sn, rz = z + (d * 0.5f + 0.12f) * cs;
            Part(g, name + "_Roll", PrimitiveType.Cylinder, rx, F + 0.085f, rz, 0.17f, 0.26f, 0.17f, "Furniture_Tarp", false, true, 90f, yaw, 0f);
            Part(g, name + "_RollTie", PrimitiveType.Cylinder, rx, F + 0.085f, rz, 0.18f, 0.025f, 0.18f, "Furniture_Tan", false, true, 90f, yaw, 0f);
        }

        private static void SackPile(Transform parent, string name, float x, float z, int count, int seed)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            float[,] pos = { { -0.27f, 0.13f, -0.05f, 8f }, { 0.25f, 0.13f, 0.04f, -6f }, { 0.0f, 0.13f, 0.30f, 14f }, { -0.14f, 0.36f, 0.06f, -10f }, { 0.16f, 0.36f, 0.14f, 12f } };
            for (int i = 0; i < count && i < pos.GetLength(0); i++)
                Part(g, name + "_Bag" + i, PrimitiveType.Sphere, x + pos[i, 0], F + pos[i, 1], z + pos[i, 2], 0.52f, 0.26f, 0.36f, i == 3 ? "Furniture_Tan" : (i == 2 ? "D_Sack" : "Furniture_Tan"), i == 0, false, 0f, pos[i, 3]);
        }

        private static void HoseCoil(Transform parent, string name, float wallX, float y, float z, bool facesEast, string mat)
        {
            Transform g = Group(parent, name, new Vector3(wallX, 0f, z));
            float dir = facesEast ? 1f : -1f;
            Part(g, name + "_Peg", PrimitiveType.Cube, wallX + dir * 0.04f, y, z, 0.08f, 0.12f, 0.12f, "Kit_Wood_Dark");
            float[] dia = { 0.44f, 0.34f, 0.24f, 0.14f };
            for (int i = 0; i < dia.Length; i++)
                Part(g, name + "_Coil" + i, PrimitiveType.Cylinder, wallX + dir * (0.11f + i * 0.022f), y, z, dia[i], 0.018f, dia[i], i % 2 == 0 ? mat : "Furniture_Rubber", false, true, 0f, 0f, 90f);
            Part(g, name + "_Nozzle", PrimitiveType.Cylinder, wallX + dir * 0.12f, y - 0.27f, z + 0.02f, 0.035f, 0.07f, 0.035f, "Furniture_Brass", false, true);
            Part(g, name + "_NozzleHead", PrimitiveType.Cube, wallX + dir * 0.12f, y - 0.36f, z + 0.02f, 0.035f, 0.09f, 0.05f, "Furniture_Brass");
        }

        private static void CeilingSign(Transform parent, string name, float x, float y, float z, float ceilY, float w, float h, string faceMat, string accentMat, int bars)
        {
            Transform g = Group(parent, name, new Vector3(x, 0f, z));
            float top = y + h * 0.5f + 0.05f;
            for (int s = 0; s < 2; s++)
                Part(g, name + "_Rod" + s, PrimitiveType.Cube, x + (s == 0 ? -1f : 1f) * (w * 0.5f - 0.22f), (top + ceilY) * 0.5f, z, 0.025f, ceilY - top, 0.025f, "Kit_Trim_Dark");
            Part(g, name + "_Frame", PrimitiveType.Cube, x, y, z, w + 0.08f, h + 0.08f, 0.05f, "Kit_Wood_Dark");
            Part(g, name + "_Face", PrimitiveType.Cube, x, y, z + 0.036f, w, h, 0.016f, faceMat);
            Part(g, name + "_Stripe", PrimitiveType.Cube, x, y + h * 0.28f, z + 0.048f, w - 0.14f, h * 0.22f, 0.012f, accentMat, false);
            for (int i = 0; i < bars; i++)
                Part(g, name + "_Text" + i, PrimitiveType.Cube, x, y - h * 0.12f - i * 0.07f, z + 0.048f, (w - 0.30f) * (i == 0 ? 0.9f : 0.62f), 0.035f, 0.012f, "Kit_Trim_Dark", false);
        }

        private static void DartCabinet(Transform parent, string name, float x, float zWall, float y, int seed)
        {
            // frame around the existing 0.74 m dartboard back board (opening 0.77 m, 12 cm deep -> board sits recessed),
            // two doors folded flat on the wall, chalk scoreboard above. y = the Dartboard() height (centre = F + y).
            Transform g = Group(parent, name, new Vector3(x, 0f, zWall));
            float yc = F + y, d = 0.12f, rw = 0.07f;
            Part(g, name + "_Top", PrimitiveType.Cube, x, yc + 0.385f + rw * 0.5f, zWall + d * 0.5f, 0.77f + rw * 2f + 0.06f, rw, d, "Kit_Wood_Dark");
            Part(g, name + "_Bottom", PrimitiveType.Cube, x, yc - 0.385f - rw * 0.5f, zWall + d * 0.5f, 0.77f + rw * 2f + 0.06f, rw, d, "Kit_Wood_Dark");
            Part(g, name + "_SideL", PrimitiveType.Cube, x - 0.385f - rw * 0.5f, yc, zWall + d * 0.5f, rw, 0.77f, d, "Kit_Wood_Dark");
            Part(g, name + "_SideR", PrimitiveType.Cube, x + 0.385f + rw * 0.5f, yc, zWall + d * 0.5f, rw, 0.77f, d, "Kit_Wood_Dark");
            for (int s = 0; s < 2; s++)
            {
                float dx = x + (s == 0 ? -1f : 1f) * (0.455f + 0.02f + 0.20f);
                Part(g, name + "_Door" + s, PrimitiveType.Cube, dx, yc, zWall + 0.018f, 0.40f, 0.88f, 0.03f, "Furniture_Wood");
                Part(g, name + "_DoorPanel" + s, PrimitiveType.Cube, dx, yc, zWall + 0.034f, 0.30f, 0.70f, 0.012f, "Kit_Wood_Dark", false);
            }
            float sy = yc + 0.455f + 0.20f;
            Part(g, name + "_ScoreBoard", PrimitiveType.Cube, x, sy, zWall + 0.022f, 0.56f, 0.24f, 0.036f, "Kit_Wood_Dark");
            Part(g, name + "_ScoreFace", PrimitiveType.Cube, x, sy, zWall + 0.043f, 0.48f, 0.17f, 0.012f, "D_Chalkboard", false);
            Part(g, name + "_ScoreText", PrimitiveType.Cube, x - 0.06f, sy, zWall + 0.051f, 0.24f, 0.035f, 0.010f, "Furniture_Chalk", false);
        }

        private static void BarMat(Transform parent, string name, float x, float y, float z, float w, float d)
        {
            Transform g = Group(parent, name, new Vector3(x, 0f, z));
            Part(g, name + "_Rubber", PrimitiveType.Cube, x, y + 0.007f, z, w, 0.014f, d, "Furniture_Rubber", false);
            for (int i = 0; i < 2; i++)
                Part(g, name + "_Rib" + i, PrimitiveType.Cube, x, y + 0.0155f, z + (i == 0 ? -d * 0.22f : d * 0.22f), w - 0.06f, 0.004f, 0.025f, "Kit_Trim_Dark", false);
        }

        private static void FloorRunner(Transform parent, string name, float x0, float x1, float z, float d)
        {
            Transform g = Group(parent, name, new Vector3((x0 + x1) * 0.5f, 0f, z));
            float cx = (x0 + x1) * 0.5f, len = x1 - x0;
            Part(g, name + "_Base", PrimitiveType.Cube, cx, F + 0.010f, z, len, 0.016f, d, "Furniture_Rubber", false);
            for (int i = 0; i < 5; i++)
                Part(g, name + "_Rib" + i, PrimitiveType.Cube, x0 + 0.20f + i * (len - 0.40f) / 4f, F + 0.019f, z, 0.05f, 0.006f, d - 0.10f, "Kit_Trim_Dark", false);
        }

        private static void GlassRack(Transform parent, string name, float x0, float x1, float y, float z, int cols)
        {
            Transform g = Group(parent, name, new Vector3((x0 + x1) * 0.5f, 0f, z));
            float cx = (x0 + x1) * 0.5f, w = x1 - x0;
            Part(g, name + "_Tray", PrimitiveType.Cube, cx, y + 0.022f, z, w, 0.044f, 0.22f, "Kit_Wood_Dark");
            Part(g, name + "_RailFront", PrimitiveType.Cube, cx, y + 0.065f, z + 0.10f, w, 0.03f, 0.025f, "Kit_Metal_Rust");
            Part(g, name + "_RailBack", PrimitiveType.Cube, cx, y + 0.065f, z - 0.10f, w, 0.03f, 0.025f, "Kit_Wood_Dark");
            for (int i = 0; i < cols; i++)
            {
                float gx = cols <= 1 ? cx : x0 + 0.18f + i * (w - 0.36f) / (cols - 1);
                Part(g, name + "_Bowl" + i, PrimitiveType.Cylinder, gx, y + 0.155f, z, 0.075f, 0.055f, 0.075f, "Furniture_Glass", false, true);
                Part(g, name + "_Stem" + i, PrimitiveType.Cylinder, gx, y + 0.072f, z, 0.018f, 0.040f, 0.018f, "Furniture_Glass", false, true);
                Part(g, name + "_Foot" + i, PrimitiveType.Cylinder, gx, y + 0.048f, z, 0.070f, 0.007f, 0.070f, "Furniture_Glass", false, true);
            }
        }

        // Wall shelf with a row of bottles on a partition wall facing +Z (zWall = wall face).
        private static void WallBottleShelf(Transform parent, string name, float x0, float x1, float y, float zWall, int seed)
        {
            Transform g = Group(parent, name, new Vector3((x0 + x1) * 0.5f, 0f, zWall));
            float cx = (x0 + x1) * 0.5f, w = x1 - x0;
            Part(g, name + "_Board", PrimitiveType.Cube, cx, y, zWall + 0.11f, w, 0.035f, 0.22f, "Kit_Wood_Dark");
            for (int s = 0; s < 2; s++)
            {
                float bx = s == 0 ? x0 + 0.22f : x1 - 0.22f;
                Part(g, name + "_Bracket" + s, PrimitiveType.Cube, bx, y - 0.09f, zWall + 0.085f, 0.045f, 0.18f, 0.17f, "Kit_Wood_Dark");
            }
            var rnd = new System.Random(seed * 449 + 7);
            string[] mats = { "Kit_Glass_Dark", "Furniture_Green", "M_Bottle_Amber", "Kit_Glass_Dark", "Furniture_Teal" };
            int n = Mathf.Max(3, Mathf.FloorToInt((w - 0.20f) / 0.27f));
            for (int i = 0; i < n; i++)
            {
                float bx = x0 + 0.20f + (i + 0.5f) * (w - 0.40f) / n + ((float)rnd.NextDouble() - 0.5f) * 0.04f;
                float bh = 0.20f + (float)rnd.NextDouble() * 0.10f;
                string bm = mats[rnd.Next(mats.Length)];
                Part(g, name + "_Bottle" + i, PrimitiveType.Cylinder, bx, y + 0.0175f + bh * 0.5f, zWall + 0.12f, 0.066f, bh * 0.5f, 0.066f, bm, false, true);
                if (i % 3 == 0) Part(g, name + "_Cap" + i, PrimitiveType.Cylinder, bx, y + 0.0175f + bh + 0.02f, zWall + 0.12f, 0.028f, 0.02f, 0.028f, "Furniture_Brass", false, true);
            }
        }

        // Coat hook rail on the interior face of the front wall (zWall = 21.75; the rail sits 5 cm proud into the room,
        // clear of the greybox false window panes whose inner face is at z 21.73).
        private static void CoatHookRail(Transform parent, string name, float x0, float x1, float y, float zWall)
        {
            Transform g = Group(parent, name, new Vector3((x0 + x1) * 0.5f, 0f, zWall));
            float cx = (x0 + x1) * 0.5f, w = x1 - x0, zr = zWall - 0.07f;
            Part(g, name + "_Rail", PrimitiveType.Cube, cx, y, zr, w, 0.10f, 0.035f, "Kit_Wood_Dark");
            const int n = 5;
            for (int i = 0; i < n; i++)
            {
                float hx = x0 + 0.18f + i * (w - 0.36f) / (n - 1);
                Part(g, name + "_HookPlate" + i, PrimitiveType.Cube, hx, y, zr - 0.026f, 0.05f, 0.08f, 0.02f, "Furniture_Brass");
                Part(g, name + "_Hook" + i, PrimitiveType.Cube, hx, y - 0.02f, zr - 0.075f, 0.028f, 0.028f, 0.10f, "Furniture_Brass");
            }
            float c1 = x0 + 0.18f + 2f * (w - 0.36f) / (n - 1);
            Part(g, name + "_Coat", PrimitiveType.Cube, c1, y - 0.35f, zr - 0.10f, 0.34f, 0.70f, 0.10f, "Furniture_Tarp");
            Part(g, name + "_CoatCollar", PrimitiveType.Cube, c1, y - 0.045f, zr - 0.10f, 0.20f, 0.07f, 0.12f, "Furniture_Tarp");
            float c2 = x0 + 0.18f + 3f * (w - 0.36f) / (n - 1);
            Part(g, name + "_HatCrown", PrimitiveType.Cylinder, c2, y - 0.10f, zr - 0.12f, 0.19f, 0.06f, 0.19f, "Kit_Trim_Dark", false, true);
            Part(g, name + "_HatBrim", PrimitiveType.Cylinder, c2, y - 0.165f, zr - 0.12f, 0.34f, 0.008f, 0.34f, "Kit_Trim_Dark", false, true);
        }

        // Hanging pendant lamp: metal shade (3 stacked frusta) + brass socket + cord to the ceiling + glowing bulb
        // (Kit_Glow_Warm = EmissiveGlow; no realtime light). bottomY = lowest point of the shade lip.
        private static void PendantLamp(Transform parent, string name, float x, float ceilY, float z, float bottomY, float shadeDia, string shadeMat)
        {
            Transform g = Group(parent, name, new Vector3(x, 0f, z));
            Part(g, name + "_Lip", PrimitiveType.Cylinder, x, bottomY + 0.012f, z, shadeDia + 0.03f, 0.012f, shadeDia + 0.03f, "Kit_Trim_Dark", false, true);
            Part(g, name + "_ShadeLo", PrimitiveType.Cylinder, x, bottomY + 0.08f, z, shadeDia * 0.97f, 0.07f, shadeDia * 0.97f, shadeMat, false, true);
            Part(g, name + "_ShadeMid", PrimitiveType.Cylinder, x, bottomY + 0.19f, z, shadeDia * 0.70f, 0.06f, shadeDia * 0.70f, shadeMat, false, true);
            Part(g, name + "_ShadeHi", PrimitiveType.Cylinder, x, bottomY + 0.28f, z, shadeDia * 0.38f, 0.05f, shadeDia * 0.38f, shadeMat, false, true);
            Part(g, name + "_Socket", PrimitiveType.Cylinder, x, bottomY + 0.35f, z, 0.07f, 0.03f, 0.07f, "Furniture_Brass", false, true);
            float cordTop = bottomY + 0.36f;
            Part(g, name + "_Cord", PrimitiveType.Cylinder, x, (cordTop + ceilY) * 0.5f, z, 0.018f, (ceilY - cordTop) * 0.5f, 0.018f, "Kit_Trim_Dark", false, true);
            Part(g, name + "_CeilCap", PrimitiveType.Cylinder, x, ceilY - 0.02f, z, 0.10f, 0.02f, 0.10f, "Kit_Trim_Dark", false, true);
            Part(g, name + "_Bulb", PrimitiveType.Sphere, x, bottomY + 0.05f, z, 0.13f, 0.12f, 0.13f, "Kit_Glow_Warm");
        }

        // Barrel rack: cols x rows barrels lying on their sides (heads facing the room, +Z), wood frame with front rails.
        private static void BarrelRack(Transform parent, string name, float cx, float zWall, int cols, int rows)
        {
            Transform g = Group(parent, name, new Vector3(cx, F, zWall));
            float pitch = 0.60f, bw = cols * pitch + 0.14f, bh = rows * 0.58f + 0.12f, depth = 0.80f;
            for (int s = 0; s < 2; s++)
            {
                float sx = cx + (s == 0 ? -1f : 1f) * (bw * 0.5f + 0.03f);
                Part(g, name + "_Side" + s, PrimitiveType.Cube, sx, F + bh * 0.5f, zWall + depth * 0.5f + 0.06f, 0.06f, bh, depth, "Kit_Wood_Dark", s == 0);
            }
            Part(g, name + "_Top", PrimitiveType.Cube, cx, F + bh + 0.025f, zWall + depth * 0.5f + 0.06f, bw + 0.16f, 0.05f, depth + 0.06f, "Kit_Wood_Dark");
            Part(g, name + "_Back", PrimitiveType.Cube, cx, F + bh * 0.5f, zWall + 0.03f, bw, bh, 0.04f, "Kit_Wood_Dark");
            for (int r = 0; r <= rows; r++)
                Part(g, name + "_Rail" + r, PrimitiveType.Cube, cx, F + 0.06f + r * 0.58f, zWall + 0.06f + depth - 0.03f, bw, 0.06f, 0.06f, "Kit_Trim_Dark");
            string[] bm = { "Kit_Metal_Rust", "Kit_Wood_Dark", "Kit_Metal_Rust", "Furniture_Teal" };
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    float bx = cx + (c - (cols - 1) * 0.5f) * pitch;
                    float by = F + 0.36f + r * 0.58f;
                    int idx = r * cols + c;
                    Part(g, name + "_Barrel" + idx, PrimitiveType.Cylinder, bx, by, zWall + 0.50f, 0.52f, 0.34f, 0.52f, bm[idx % bm.Length], true, true, 90f);
                    Part(g, name + "_HoopA" + idx, PrimitiveType.Cylinder, bx, by, zWall + 0.31f, 0.55f, 0.022f, 0.55f, "Kit_Trim_Dark", false, true, 90f);
                    Part(g, name + "_HoopB" + idx, PrimitiveType.Cylinder, bx, by, zWall + 0.69f, 0.55f, 0.022f, 0.55f, "Kit_Trim_Dark", false, true, 90f);
                }
        }

        private static void BottleCrate(Transform parent, string name, float x, float z, float y, float yaw, string mat, bool collider)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            float cs = Mathf.Cos(yaw * Mathf.Deg2Rad), sn = Mathf.Sin(yaw * Mathf.Deg2Rad);
            Part(g, name + "_Box", PrimitiveType.Cube, x, F + y + 0.14f, z, 0.48f, 0.28f, 0.34f, mat, collider, false, 0f, yaw);
            Part(g, name + "_Inner", PrimitiveType.Cube, x, F + y + 0.283f, z, 0.42f, 0.02f, 0.28f, "Kit_Trim_Dark", false, false, 0f, yaw);
            Part(g, name + "_Band", PrimitiveType.Cube, x + sn * 0.172f, F + y + 0.14f, z + cs * 0.172f, 0.30f, 0.08f, 0.012f, "Furniture_Chalk", false, false, 0f, yaw);
            for (int i = 0; i < 4; i++)
            {
                float lx = i % 2 == 0 ? -0.11f : 0.11f, lz = i < 2 ? -0.07f : 0.07f;
                float wx = x + lx * cs + lz * sn, wz = z - lx * sn + lz * cs;
                Part(g, name + "_Neck" + i, PrimitiveType.Cylinder, wx, F + y + 0.33f, wz, 0.055f, 0.05f, 0.055f, i % 2 == 0 ? "Kit_Glass_Dark" : "M_Bottle_Amber", false, true);
            }
        }

        private static void BottleCrateStack(Transform parent, string name, float x, float z, float yaw, int count, int seed)
        {
            float cs = Mathf.Cos(yaw * Mathf.Deg2Rad), sn = Mathf.Sin(yaw * Mathf.Deg2Rad);
            string[] mats = { "Furniture_Red", "Furniture_Blue", "Furniture_Green" };
            BottleCrate(parent, name + "_A", x - 0.25f * cs, z + 0.25f * sn, 0f, yaw, mats[seed % 3], true);
            if (count >= 2) BottleCrate(parent, name + "_B", x + 0.25f * cs, z - 0.25f * sn, 0f, yaw + 4f, mats[(seed + 1) % 3], true);
            if (count >= 3) BottleCrate(parent, name + "_C", x - 0.25f * cs + 0.03f, z + 0.25f * sn + 0.02f, 0.28f, yaw - 7f, mats[(seed + 2) % 3], false);
        }

        private static void JukeStool(Transform parent, string name, float x, float z, string seatMat)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            Part(g, name + "_Base", PrimitiveType.Cylinder, x, F + 0.025f, z, 0.38f, 0.025f, 0.38f, "Kit_Trim_Dark", true, true);
            Part(g, name + "_Post", PrimitiveType.Cylinder, x, F + 0.31f, z, 0.07f, 0.28f, 0.07f, "Furniture_Brass", true, true);
            Part(g, name + "_FootRing", PrimitiveType.Cylinder, x, F + 0.24f, z, 0.30f, 0.015f, 0.30f, "Furniture_Brass", false, true);
            Part(g, name + "_SeatRim", PrimitiveType.Cylinder, x, F + 0.615f, z, 0.41f, 0.012f, 0.41f, "Furniture_Brass", false, true);
            Part(g, name + "_Seat", PrimitiveType.Cylinder, x, F + 0.66f, z, 0.40f, 0.05f, 0.40f, seatMat, true, true);
        }

        // Framed wall picture (wall at local z = 0, faces local +Z; yaw: 0 = +Z, 90 = +X, 270 = -X).
        private static void WallPicture(Transform parent, string name, float x, float y, float z, float yaw, float w, float h, int style, string frameMat, string canvasMat)
        {
            Transform g = Group(parent, name, new Vector3(x, 0f, z));
            float cs = Mathf.Cos(yaw * Mathf.Deg2Rad), sn = Mathf.Sin(yaw * Mathf.Deg2Rad);
            Part(g, name + "_Frame", PrimitiveType.Cube, x + 0.02f * sn, y, z + 0.02f * cs, w + 0.10f, h + 0.10f, 0.04f, frameMat, false, false, 0f, yaw);
            Part(g, name + "_Canvas", PrimitiveType.Cube, x + 0.042f * sn, y, z + 0.042f * cs, w, h, 0.02f, canvasMat, false, false, 0f, yaw);
            Part(g, name + "_Horizon", PrimitiveType.Cube, x + 0.056f * sn, y - h * 0.24f, z + 0.056f * cs, w * 0.84f, h * 0.16f, 0.012f, style == 2 ? "Ashford_Accent_Dust" : "Furniture_Chalk", false, false, 0f, yaw);
            Part(g, name + "_Sun", PrimitiveType.Cylinder, x + 0.062f * sn, y + h * 0.14f, z + 0.062f * cs, Mathf.Min(w, h) * 0.30f, 0.006f, Mathf.Min(w, h) * 0.30f, style == 1 ? "Furniture_Yellow" : "Furniture_Brass", false, true, 90f, yaw, 0f);
            Part(g, name + "_Bar", PrimitiveType.Cube, x + 0.056f * sn, y + h * 0.32f, z + 0.056f * cs, w * 0.34f, h * 0.06f, 0.012f, style == 3 ? "Furniture_Chalk" : frameMat == "Kit_Wood_Dark" ? "Kit_Trim_Dark" : "Furniture_Chalk", false, false, 0f, yaw);
        }

        // =====================================================================================================
        //  Wave 3: Red Mesa cantina clutter (City_B "The Blue Lantern") - desert-sun plates, sombreros, chilli ristras,
        //  wall lanterns (Kit_Glow_Warm), wagon wheel, saddle / boot / hat racks, serape, cabinet bottle row, table
        //  candles, saddle stand, barrel & crate stacks. Wall pieces: anchor (x, y, z) on the interior wall face + yaw
        //  (0 = +Z, 90 = +X, 180 = -Z, 270 = -X); out-normal = (sin yaw, 0, cos yaw); u = wall tangent, d = out offset.
        //  Wall / ceiling dressing: no colliders. Floor pieces: colliders on the main bodies only.
        // =====================================================================================================
        private static Vector3 OnWall(float x, float z, float yaw, float u, float d, float y)
        {
            float cs = Mathf.Cos(yaw * Mathf.Deg2Rad), sn = Mathf.Sin(yaw * Mathf.Deg2Rad);
            return new Vector3(x + u * cs + d * sn, y, z - u * sn + d * cs);
        }

        private static void CantinaPlate(Transform parent, string name, float x, float y, float z, float yaw, float dia, string plateMat, string trimMat)
        {
            Transform g = Group(parent, name, new Vector3(x, 0f, z));
            Vector3 c = OnWall(x, z, yaw, 0f, 0.018f, y);
            Part(g, name + "_Rim", PrimitiveType.Cylinder, c.x, c.y, c.z, dia + 0.06f, 0.018f, dia + 0.06f, trimMat, false, true, 90f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0.03f, y);
            Part(g, name + "_Disc", PrimitiveType.Cylinder, c.x, c.y, c.z, dia, 0.025f, dia, plateMat, false, true, 90f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0.058f, y);
            Part(g, name + "_Ring", PrimitiveType.Cylinder, c.x, c.y, c.z, dia * 0.58f, 0.01f, dia * 0.58f, trimMat, false, true, 90f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0.07f, y);
            Part(g, name + "_Boss", PrimitiveType.Sphere, c.x, c.y, c.z, dia * 0.24f, dia * 0.24f, 0.07f, plateMat, false, false, 0f, yaw, 0f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f + 22.5f, ar = a * Mathf.Deg2Rad;
                c = OnWall(x, z, yaw, Mathf.Cos(ar) * dia * 0.40f, 0.036f, y + Mathf.Sin(ar) * dia * 0.40f);
                Part(g, name + "_Ray" + i, PrimitiveType.Cube, c.x, c.y, c.z, dia * 0.22f, 0.04f, 0.024f, trimMat, false, false, 0f, yaw, a);
            }
        }

        private static void CantinaSombrero(Transform parent, string name, float x, float y, float z, float yaw, float dia, string strawMat, string bandMat)
        {
            Transform g = Group(parent, name, new Vector3(x, 0f, z));
            Vector3 c = OnWall(x, z, yaw, 0f, 0.02f, y);
            Part(g, name + "_Edge", PrimitiveType.Cylinder, c.x, c.y, c.z, dia + 0.03f, 0.018f, dia + 0.03f, bandMat, false, true, 90f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0.036f, y);
            Part(g, name + "_Brim", PrimitiveType.Cylinder, c.x, c.y, c.z, dia, 0.020f, dia, strawMat, false, true, 90f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0.075f, y + 0.01f);
            Part(g, name + "_Band", PrimitiveType.Cylinder, c.x, c.y, c.z, dia * 0.46f, 0.035f, dia * 0.46f, bandMat, false, true, 90f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0.085f, y + 0.015f);
            Part(g, name + "_Crown", PrimitiveType.Sphere, c.x, c.y, c.z, dia * 0.42f, dia * 0.40f, dia * 0.26f, strawMat, false, false, 0f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0.10f, y + 0.015f);
            Part(g, name + "_CrownTop", PrimitiveType.Sphere, c.x, c.y, c.z, dia * 0.24f, dia * 0.20f, dia * 0.16f, strawMat, false, false, 0f, yaw, 0f);
            for (int s = 0; s < 2; s++)
            {
                c = OnWall(x, z, yaw, (s == 0 ? -1f : 1f) * dia * 0.30f, 0.036f, y - dia * 0.33f);
                Part(g, name + "_Tassel" + s, PrimitiveType.Cube, c.x, c.y, c.z, 0.025f, 0.11f, 0.025f, bandMat, false, false, 0f, yaw, 0f);
            }
        }

        private static void CantinaRistra(Transform parent, string name, float x, float yTop, float z, float yaw, float len, string chiliMat, string stemMat)
        {
            Transform g = Group(parent, name, new Vector3(x, 0f, z));
            Vector3 c = OnWall(x, z, yaw, 0f, 0.055f, yTop + 0.03f);
            Part(g, name + "_Hook", PrimitiveType.Cylinder, c.x, c.y, c.z, 0.085f, 0.011f, 0.085f, "Furniture_Brass", false, true, 90f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0.055f, yTop - len * 0.5f + 0.02f);
            Part(g, name + "_Cord", PrimitiveType.Cube, c.x, c.y, c.z, 0.018f, len - 0.04f, 0.018f, "Furniture_Straw", false, false, 0f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0.06f, yTop - 0.045f);
            Part(g, name + "_Knot", PrimitiveType.Sphere, c.x, c.y, c.z, 0.12f, 0.10f, 0.10f, stemMat, false, false, 0f, yaw, 0f);
            int n = Mathf.Max(4, Mathf.RoundToInt((len - 0.10f) / 0.075f));
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                float yy = yTop - 0.10f - u * (len - 0.20f);
                float side = (i % 2 == 0) ? 1f : -1f;
                float w = Mathf.Lerp(1f, 0.62f, u);
                c = OnWall(x, z, yaw, side * 0.035f * w, 0.065f, yy);
                Part(g, name + "_Pod" + i, PrimitiveType.Sphere, c.x, c.y, c.z, 0.06f * w, 0.15f * w, 0.06f * w, i % 3 == 2 ? "Furniture_Red" : chiliMat, false, false, 0f, yaw, 0f);
            }
            c = OnWall(x, z, yaw, 0.01f, 0.065f, yTop - len + 0.05f);
            Part(g, name + "_Tip", PrimitiveType.Sphere, c.x, c.y, c.z, 0.045f, 0.12f, 0.045f, chiliMat, false, false, 0f, yaw, 0f);
        }

        // Wall-bracket lantern: iron frame + 2 crossed Kit_Glow_Warm panes (no realtime light). (x, y, z) = bracket anchor.
        private static void CantinaLantern(Transform parent, string name, float x, float y, float z, float yaw, string frameMat)
        {
            Transform g = Group(parent, name, new Vector3(x, 0f, z));
            Vector3 c = OnWall(x, z, yaw, 0f, 0.02f, y);
            Part(g, name + "_BackPlate", PrimitiveType.Cube, c.x, c.y, c.z, 0.11f, 0.30f, 0.04f, frameMat, false, false, 0f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0.15f, y + 0.13f);
            Part(g, name + "_Arm", PrimitiveType.Cube, c.x, c.y, c.z, 0.035f, 0.035f, 0.26f, frameMat, false, false, 0f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0.12f, y + 0.065f);
            Part(g, name + "_Brace", PrimitiveType.Cube, c.x, c.y, c.z, 0.03f, 0.03f, 0.22f, frameMat, false, false, -42f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0.275f, y + 0.085f);
            Part(g, name + "_Hook", PrimitiveType.Cube, c.x, c.y, c.z, 0.02f, 0.09f, 0.02f, frameMat, false, false, 0f, yaw, 0f);
            float ly = y - 0.135f;
            c = OnWall(x, z, yaw, 0f, 0.275f, ly + 0.155f);
            Part(g, name + "_CapLo", PrimitiveType.Cylinder, c.x, c.y, c.z, 0.23f, 0.0175f, 0.23f, frameMat, false);
            c = OnWall(x, z, yaw, 0f, 0.275f, ly + 0.195f);
            Part(g, name + "_CapHi", PrimitiveType.Cylinder, c.x, c.y, c.z, 0.11f, 0.03f, 0.11f, frameMat, false);
            c = OnWall(x, z, yaw, 0f, 0.275f, ly + 0.225f);
            Part(g, name + "_CapTop", PrimitiveType.Sphere, c.x, c.y, c.z, 0.06f, 0.05f, 0.06f, frameMat, false, false, 0f, yaw, 0f);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    c = OnWall(x, z, yaw, sx * 0.075f, 0.275f + sz * 0.075f, ly);
                    Part(g, name + "_Post", PrimitiveType.Cube, c.x, c.y, c.z, 0.024f, 0.24f, 0.024f, frameMat, false, false, 0f, yaw, 0f);
                }
            c = OnWall(x, z, yaw, 0f, 0.275f, ly);
            Part(g, name + "_GlassA", PrimitiveType.Cube, c.x, c.y, c.z, 0.125f, 0.20f, 0.10f, "Kit_Glow_Warm", false, false, 0f, yaw, 0f);
            Part(g, name + "_GlassB", PrimitiveType.Cube, c.x, c.y, c.z, 0.10f, 0.20f, 0.125f, "Kit_Glow_Warm", false, false, 0f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0.275f, ly - 0.13f);
            Part(g, name + "_Base", PrimitiveType.Cylinder, c.x, c.y, c.z, 0.17f, 0.0175f, 0.17f, frameMat, false);
            c = OnWall(x, z, yaw, 0f, 0.275f, ly - 0.165f);
            Part(g, name + "_Finial", PrimitiveType.Sphere, c.x, c.y, c.z, 0.05f, 0.06f, 0.05f, frameMat, false, false, 0f, yaw, 0f);
        }

        // Wall wagon wheel (10 rim segments + iron tyre + 8 spokes + hub), centre at height y, radius r to the rim centre.
        private static void CantinaWheel(Transform parent, string name, float x, float y, float z, float yaw, float r, string woodMat, string ironMat)
        {
            Transform g = Group(parent, name, new Vector3(x, 0f, z));
            const int seg = 10, spokes = 8;
            float rimLen = r * 2f * Mathf.PI / seg * 1.04f;
            for (int i = 0; i < seg; i++)
            {
                float a = i * 360f / seg, ar = a * Mathf.Deg2Rad;
                Vector3 c = OnWall(x, z, yaw, Mathf.Cos(ar) * r, 0.075f, y + Mathf.Sin(ar) * r);
                Part(g, name + "_Rim" + i, PrimitiveType.Cube, c.x, c.y, c.z, rimLen, 0.075f, 0.075f, woodMat, false, false, 0f, yaw, a + 90f);
                c = OnWall(x, z, yaw, Mathf.Cos(ar) * (r + 0.045f), 0.075f, y + Mathf.Sin(ar) * (r + 0.045f));
                Part(g, name + "_Tyre" + i, PrimitiveType.Cube, c.x, c.y, c.z, rimLen * 0.96f, 0.03f, 0.085f, ironMat, false, false, 0f, yaw, a + 90f);
            }
            for (int i = 0; i < spokes; i++)
            {
                float a = i * 360f / spokes + 22.5f, ar = a * Mathf.Deg2Rad;
                Vector3 c = OnWall(x, z, yaw, Mathf.Cos(ar) * r * 0.56f, 0.075f, y + Mathf.Sin(ar) * r * 0.56f);
                Part(g, name + "_Spoke" + i, PrimitiveType.Cube, c.x, c.y, c.z, r * 0.72f, 0.05f, 0.045f, woodMat, false, false, 0f, yaw, a);
            }
            Vector3 h = OnWall(x, z, yaw, 0f, 0.075f, y);
            Part(g, name + "_Hub", PrimitiveType.Cylinder, h.x, h.y, h.z, r * 0.36f, 0.065f, r * 0.36f, woodMat, false, true, 90f, yaw, 0f);
            Part(g, name + "_HubBand", PrimitiveType.Cylinder, h.x, h.y, h.z, r * 0.38f, 0.0175f, r * 0.38f, ironMat, false, true, 90f, yaw, 0f);
        }

        // Saddle slung on a wall rail with a folded serape blanket. y = rail height.
        private static void CantinaSaddleWall(Transform parent, string name, float x, float y, float z, float yaw)
        {
            Transform g = Group(parent, name, new Vector3(x, 0f, z));
            Vector3 c = OnWall(x, z, yaw, 0f, 0.02f, y);
            Part(g, name + "_Rail", PrimitiveType.Cube, c.x, c.y, c.z, 0.96f, 0.08f, 0.035f, "Kit_Wood_Dark", false, false, 0f, yaw, 0f);
            for (int s = 0; s < 2; s++)
            {
                c = OnWall(x, z, yaw, (s == 0 ? -1f : 1f) * 0.30f, 0.06f, y + 0.01f);
                Part(g, name + "_Peg" + s, PrimitiveType.Cube, c.x, c.y, c.z, 0.04f, 0.11f, 0.10f, "Kit_Wood_Dark", false, false, 0f, yaw, 0f);
            }
            // folded serape blanket over the rail
            c = OnWall(x, z, yaw, 0.02f, 0.05f, y - 0.22f);
            Part(g, name + "_Blanket", PrimitiveType.Cube, c.x, c.y, c.z, 0.36f, 0.42f, 0.03f, "Furniture_Red", false, false, 0f, yaw, 0f);
            for (int i = 0; i < 2; i++)
            {
                c = OnWall(x, z, yaw, 0.02f, 0.068f, y - 0.11f - i * 0.20f);
                Part(g, name + "_BlanketStripe" + i, PrimitiveType.Cube, c.x, c.y, c.z, 0.36f, 0.055f, 0.012f, i == 0 ? "Furniture_SunGold" : "Furniture_Agave", false, false, 0f, yaw, 0f);
            }
            // saddle: seat, cantle, pommel + horn, 2 skirts, 2 straps + stirrups, 2 studs
            float sd = 0.20f;
            c = OnWall(x, z, yaw, 0f, sd, y - 0.46f);
            Part(g, name + "_Seat", PrimitiveType.Cube, c.x, c.y, c.z, 0.56f, 0.08f, 0.26f, "Furniture_Leather", false, false, 0f, yaw, 0f);
            c = OnWall(x, z, yaw, -0.27f, sd + 0.02f, y - 0.38f);
            Part(g, name + "_Cantle", PrimitiveType.Cube, c.x, c.y, c.z, 0.06f, 0.26f, 0.28f, "Furniture_Leather", false, false, 0f, yaw, -12f);
            c = OnWall(x, z, yaw, 0.26f, sd + 0.02f, y - 0.38f);
            Part(g, name + "_Pommel", PrimitiveType.Cube, c.x, c.y, c.z, 0.07f, 0.22f, 0.20f, "Furniture_Leather", false, false, 0f, yaw, 14f);
            c = OnWall(x, z, yaw, 0.27f, sd + 0.08f, y - 0.27f);
            Part(g, name + "_Horn", PrimitiveType.Cylinder, c.x, c.y, c.z, 0.11f, 0.10f, 0.11f, "Furniture_Leather", false, true, 0f, yaw, 90f);
            for (int s = 0; s < 2; s++)
            {
                float su = s == 0 ? -1f : 1f;
                c = OnWall(x, z, yaw, su * 0.24f, 0.12f, y - 0.62f);
                Part(g, name + "_Skirt" + s, PrimitiveType.Cube, c.x, c.y, c.z, 0.20f, 0.44f, 0.035f, "Furniture_Leather", false, false, 0f, yaw, su * 5f);
                c = OnWall(x, z, yaw, su * 0.27f, 0.12f, y - 0.48f);
                Part(g, name + "_Strap" + s, PrimitiveType.Cube, c.x, c.y, c.z, 0.035f, 0.30f, 0.02f, "Furniture_Leather", false, false, 0f, yaw, 0f);
                c = OnWall(x, z, yaw, su * 0.29f, 0.14f, y - 0.88f);
                Part(g, name + "_Stirrup" + s, PrimitiveType.Cube, c.x, c.y, c.z, 0.035f, 0.13f, 0.11f, "Kit_Metal_Rust", false, false, 0f, yaw, 0f);
                c = OnWall(x, z, yaw, su * 0.15f, sd + 0.135f, y - 0.46f);
                Part(g, name + "_Stud" + s, PrimitiveType.Cylinder, c.x, c.y, c.z, 0.07f, 0.012f, 0.07f, "Furniture_SunGold", false, true, 90f, yaw, 0f);
            }
        }

        // Wall boot rack: framed board + shelf + 2 pairs of cowboy boots (shaft, foot, toe, cuff, strap). y = shelf height.
        private static void CantinaBootRack(Transform parent, string name, float x, float y, float z, float yaw)
        {
            Transform g = Group(parent, name, new Vector3(x, 0f, z));
            Vector3 c = OnWall(x, z, yaw, 0f, 0.02f, y + 0.10f);
            Part(g, name + "_Board", PrimitiveType.Cube, c.x, c.y, c.z, 0.86f, 0.86f, 0.035f, "Furniture_Wood", false, false, 0f, yaw, 0f);
            for (int i = 0; i < 2; i++)
            {
                c = OnWall(x, z, yaw, 0f, 0.03f, y + 0.10f + (i == 0 ? 0.43f : -0.43f));
                Part(g, name + "_TrimH" + i, PrimitiveType.Cube, c.x, c.y, c.z, 0.92f, 0.06f, 0.04f, "Kit_Wood_Dark", false, false, 0f, yaw, 0f);
                c = OnWall(x, z, yaw, i == 0 ? -0.43f : 0.43f, 0.03f, y + 0.10f);
                Part(g, name + "_TrimV" + i, PrimitiveType.Cube, c.x, c.y, c.z, 0.06f, 0.92f, 0.04f, "Kit_Wood_Dark", false, false, 0f, yaw, 0f);
            }
            c = OnWall(x, z, yaw, 0f, 0.10f, y);
            Part(g, name + "_Shelf", PrimitiveType.Cube, c.x, c.y, c.z, 0.86f, 0.04f, 0.16f, "Kit_Wood_Dark", false, false, 0f, yaw, 0f);
            for (int s = 0; s < 2; s++)
            {
                float su = s == 0 ? -1f : 1f;
                c = OnWall(x, z, yaw, su * 0.30f, 0.07f, y - 0.12f);
                Part(g, name + "_Bracket" + s, PrimitiveType.Cube, c.x, c.y, c.z, 0.04f, 0.20f, 0.10f, "Kit_Wood_Dark", false, false, 0f, yaw, 0f);
                for (int b = 0; b < 2; b++)
                {
                    float bu = su * 0.19f + (b == 0 ? -0.065f : 0.065f);
                    string tag = name + "_Boot" + s + b;
                    c = OnWall(x, z, yaw, bu, 0.105f, y + 0.02f + 0.17f);
                    Part(g, tag + "_Shaft", PrimitiveType.Cube, c.x, c.y, c.z, 0.105f, 0.34f, 0.12f, "Furniture_Leather", false, false, 0f, yaw, 0f);
                    c = OnWall(x, z, yaw, bu, 0.165f, y + 0.02f + 0.05f);
                    Part(g, tag + "_Foot", PrimitiveType.Cube, c.x, c.y, c.z, 0.105f, 0.10f, 0.24f, "Furniture_Leather", false, false, 0f, yaw, 0f);
                    c = OnWall(x, z, yaw, bu, 0.285f, y + 0.02f + 0.085f);
                    Part(g, tag + "_Toe", PrimitiveType.Cube, c.x, c.y, c.z, 0.10f, 0.07f, 0.06f, "Kit_Trim_Dark", false, false, 0f, yaw, 0f);
                    c = OnWall(x, z, yaw, bu, 0.105f, y + 0.02f + 0.315f);
                    Part(g, tag + "_Cuff", PrimitiveType.Cube, c.x, c.y, c.z, 0.115f, 0.05f, 0.13f, "Furniture_Terracotta", false, false, 0f, yaw, 0f);
                    c = OnWall(x, z, yaw, bu, 0.105f, y + 0.02f + 0.16f);
                    Part(g, tag + "_Strap", PrimitiveType.Cube, c.x, c.y, c.z, 0.03f, 0.26f, 0.128f, "Kit_Wood_Dark", false, false, 0f, yaw, 0f);
                }
            }
        }

        // Wall hat rack: rail + 5 brass pegs + 2 hats (brim, crown, band) + optional hanging serape with 2 stripes.
        private static void CantinaHatRack(Transform parent, string name, float x, float y, float z, float yaw, bool serape)
        {
            Transform g = Group(parent, name, new Vector3(x, 0f, z));
            Vector3 c = OnWall(x, z, yaw, 0f, 0.022f, y);
            Part(g, name + "_Rail", PrimitiveType.Cube, c.x, c.y, c.z, 1.06f, 0.09f, 0.04f, "Kit_Wood_Dark", false, false, 0f, yaw, 0f);
            for (int i = 0; i < 5; i++)
            {
                c = OnWall(x, z, yaw, -0.44f + i * 0.22f, 0.07f, y - 0.01f);
                Part(g, name + "_Peg" + i, PrimitiveType.Cube, c.x, c.y, c.z, 0.04f, 0.04f, 0.12f, "Furniture_Brass", false, false, -14f, yaw, 0f);
            }
            for (int i = 0; i < 2; i++)
            {
                float hu = i == 0 ? -0.33f : 0.11f;
                string hm = i == 0 ? "Furniture_Leather" : "Furniture_Straw";
                c = OnWall(x, z, yaw, hu, 0.10f, y - 0.02f);
                Part(g, name + "_HatBrim" + i, PrimitiveType.Cylinder, c.x, c.y, c.z, 0.46f, 0.016f, 0.46f, hm, false, true, 90f, yaw, 0f);
                c = OnWall(x, z, yaw, hu, 0.125f, y + 0.02f);
                Part(g, name + "_HatCrown" + i, PrimitiveType.Sphere, c.x, c.y, c.z, 0.24f, 0.24f, 0.15f, hm, false, false, 0f, yaw, 0f);
                c = OnWall(x, z, yaw, hu, 0.10f, y - 0.075f);
                Part(g, name + "_HatBand" + i, PrimitiveType.Cylinder, c.x, c.y, c.z, 0.25f, 0.03f, 0.25f, i == 0 ? "Furniture_Terracotta" : "Furniture_Chili", false, true, 90f, yaw, 0f);
            }
            if (serape)
            {
                c = OnWall(x, z, yaw, 0.36f, 0.075f, y - 0.34f);
                Part(g, name + "_Serape", PrimitiveType.Cube, c.x, c.y, c.z, 0.30f, 0.66f, 0.035f, "Furniture_Red", false, false, 0f, yaw, 0f);
                for (int i = 0; i < 2; i++)
                {
                    c = OnWall(x, z, yaw, 0.36f, 0.095f, y - 0.20f - i * 0.16f);
                    Part(g, name + "_SerapeStripe" + i, PrimitiveType.Cube, c.x, c.y, c.z, 0.30f, 0.055f, 0.012f, i == 0 ? "Furniture_SunGold" : "Furniture_Agave", false, false, 0f, yaw, 0f);
                }
            }
        }

        // Floor saddle stand (cross feet + post + cross bar, saddle, 2 skirts/straps/stirrups, bedroll). Colliders on the feet + post.
        private static void CantinaSaddleStand(Transform parent, string name, float x, float z, float yaw)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            Vector3 c;
            c = OnWall(x, z, yaw, 0f, 0f, F + 0.05f);
            Part(g, name + "_FootA", PrimitiveType.Cube, c.x, c.y, c.z, 0.70f, 0.07f, 0.10f, "Kit_Wood_Dark", true, false, 0f, yaw, 0f);
            Part(g, name + "_FootB", PrimitiveType.Cube, c.x, c.y, c.z, 0.10f, 0.07f, 0.52f, "Kit_Wood_Dark", true, false, 0f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0f, F + 0.50f);
            Part(g, name + "_Post", PrimitiveType.Cube, c.x, c.y, c.z, 0.11f, 0.92f, 0.11f, "Kit_Wood_Dark", true, false, 0f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0f, F + 0.98f);
            Part(g, name + "_CrossBar", PrimitiveType.Cube, c.x, c.y, c.z, 0.62f, 0.08f, 0.16f, "Kit_Wood_Dark", false, false, 0f, yaw, 0f);
            c = OnWall(x, z, yaw, 0f, 0f, F + 1.06f);
            Part(g, name + "_Seat", PrimitiveType.Cube, c.x, c.y, c.z, 0.56f, 0.09f, 0.30f, "Furniture_Leather", false, false, 0f, yaw, 0f);
            c = OnWall(x, z, yaw, -0.27f, 0f, F + 1.15f);
            Part(g, name + "_Cantle", PrimitiveType.Cube, c.x, c.y, c.z, 0.07f, 0.28f, 0.32f, "Furniture_Leather", false, false, 0f, yaw, -12f);
            c = OnWall(x, z, yaw, 0.26f, 0f, F + 1.15f);
            Part(g, name + "_Pommel", PrimitiveType.Cube, c.x, c.y, c.z, 0.08f, 0.24f, 0.24f, "Furniture_Leather", false, false, 0f, yaw, 14f);
            c = OnWall(x, z, yaw, 0.27f, 0f, F + 1.26f);
            Part(g, name + "_Horn", PrimitiveType.Cylinder, c.x, c.y, c.z, 0.12f, 0.11f, 0.12f, "Furniture_Leather", false, true, 0f, yaw, 90f);
            for (int s = 0; s < 2; s++)
            {
                float sd = s == 0 ? -1f : 1f;
                c = OnWall(x, z, yaw, 0f, sd * 0.17f, F + 0.82f);
                Part(g, name + "_Skirt" + s, PrimitiveType.Cube, c.x, c.y, c.z, 0.22f, 0.46f, 0.035f, "Furniture_Leather", false, false, sd * 5f, yaw, 0f);
                c = OnWall(x, z, yaw, 0.04f, sd * 0.215f, F + 0.60f);
                Part(g, name + "_Strap" + s, PrimitiveType.Cube, c.x, c.y, c.z, 0.035f, 0.30f, 0.02f, "Furniture_Leather", false, false, 0f, yaw, 0f);
                c = OnWall(x, z, yaw, 0.04f, sd * 0.225f, F + 0.43f);
                Part(g, name + "_Stirrup" + s, PrimitiveType.Cube, c.x, c.y, c.z, 0.13f, 0.13f, 0.035f, "Kit_Metal_Rust", false, false, 0f, yaw, 0f);
            }
            c = OnWall(x, z, yaw, -0.34f, 0f, F + 1.00f);
            Part(g, name + "_Bedroll", PrimitiveType.Cylinder, c.x, c.y, c.z, 0.16f, 0.28f, 0.16f, "Furniture_Red", false, true, 0f, yaw, 90f);
        }

        // Bottle row standing on the backbar cabinet top (y 1.0, in front of shelf 1 at 1.5): 10 bottles + caps.
        private static void CantinaCabinetBottles(Transform parent, string name, float x0, float x1, float y, float z, int count, int seed)
        {
            Transform g = Group(parent, name, new Vector3((x0 + x1) * 0.5f, F, z));
            var rnd = new System.Random(seed * 733 + 17);
            string[] mats = { "Kit_Glass_Dark", "Furniture_Green", "M_Bottle_Amber", "Kit_Glass_Dark", "Furniture_Terracotta" };
            for (int i = 0; i < count; i++)
            {
                float bx = x0 + 0.18f + i * (x1 - x0 - 0.36f) / Mathf.Max(1, count - 1) + ((float)rnd.NextDouble() - 0.5f) * 0.05f;
                float bz = z + ((float)rnd.NextDouble() - 0.5f) * 0.03f;
                float bh = 0.22f + (float)rnd.NextDouble() * 0.08f;
                string bm = mats[rnd.Next(mats.Length)];
                Cyl(g, name + "_Bottle" + i, bx, y, bz, 0.068f, bh, bm);
                Cyl(g, name + "_Cap" + i, bx, y + bh, bz, 0.03f, 0.025f, i % 3 == 0 ? "Furniture_Brass" : "Kit_Trim_Dark");
            }
        }

        // Little terracotta table candle holder + candle + glowing flame (Kit_Glow_Warm).
        private static void CantinaTableCandle(Transform parent, string name, float x, float z, float yTop)
        {
            Transform g = Group(parent, name, new Vector3(x, F, z));
            Cyl(g, name + "_Base", x, yTop, z, 0.13f, 0.025f, "Furniture_Terracotta");
            Cyl(g, name + "_Candle", x, yTop + 0.025f, z, 0.055f, 0.10f, "Furniture_Chalk");
            Part(g, name + "_Flame", PrimitiveType.Sphere, x, yTop + 0.155f, z, 0.04f, 0.06f, 0.04f, "Kit_Glow_Warm", false);
        }

        // ---- Red Mesa cantina clutter block for the Blue Lantern (called at the end of CityBBar's clutter phase) ----
        private static void BlueLanternCantina(Transform g)
        {
            // back partition wall, bar side (z 11.10, faces +Z): arch sun plate over the back-room door, dart plate,
            // upper band above the bottle shelves (y >= 3.3, clears the 3.3 m bottle tops), wagon wheel + ristras east
            CantinaPlate(g, "Bar_Plate_Arch", 67.75f, 3.06f, 11.10f, 0f, 0.62f, "Furniture_Terracotta", "Furniture_SunGold");
            CantinaRistra(g, "Bar_Ristra_ArchW", 67.10f, 3.28f, 11.10f, 0f, 0.44f, "Furniture_Chili", "Furniture_Agave");
            CantinaRistra(g, "Bar_Ristra_ArchE", 68.40f, 3.28f, 11.10f, 0f, 0.44f, "Furniture_Chili", "Furniture_Agave");
            CantinaPlate(g, "Bar_Plate_Dart", 69.40f, 3.12f, 11.10f, 0f, 0.38f, "Furniture_Agave", "Furniture_SunGold");
            CantinaRistra(g, "Bar_Ristra_WestEnd", 66.62f, 2.90f, 11.10f, 0f, 0.48f, "Furniture_Chili", "Furniture_Agave");
            CantinaPlate(g, "Bar_Plate_UpperA", 71.70f, 3.70f, 11.10f, 0f, 0.48f, "Furniture_Terracotta", "Furniture_SunGold");
            CantinaSombrero(g, "Bar_Sombrero_UpperA", 73.20f, 3.72f, 11.10f, 0f, 0.76f, "Furniture_Straw", "Furniture_Chili");
            CantinaPlate(g, "Bar_Plate_UpperB", 76.00f, 3.70f, 11.10f, 0f, 0.50f, "Furniture_Agave", "Furniture_SunGold");
            CantinaSombrero(g, "Bar_Sombrero_UpperB", 78.40f, 3.72f, 11.10f, 0f, 0.76f, "Furniture_Straw", "Furniture_Terracotta");
            CantinaPlate(g, "Bar_Plate_UpperC", 81.00f, 3.70f, 11.10f, 0f, 0.50f, "Furniture_Terracotta", "Furniture_SunGold");
            CantinaSombrero(g, "Bar_Sombrero_UpperC", 83.40f, 3.72f, 11.10f, 0f, 0.76f, "Furniture_Straw", "Furniture_Chili");
            CantinaWheel(g, "Bar_Wheel_Back", 88.15f, 2.58f, 11.10f, 0f, 0.52f, "Furniture_Wood", "Kit_Metal_Rust");
            CantinaRistra(g, "Bar_Ristra_BackW", 87.02f, 3.02f, 11.10f, 0f, 0.50f, "Furniture_Chili", "Furniture_Agave");
            CantinaRistra(g, "Bar_Ristra_BackE", 89.30f, 3.02f, 11.10f, 0f, 0.50f, "Furniture_Chili", "Furniture_Agave");
            // front wall interior (z 21.75, faces -Z): lanterns flanking the room, sombreros + ristras + sun plate between windows
            CantinaLantern(g, "Bar_Lantern_FrontE", 68.80f, 2.56f, 21.75f, 180f, "Furniture_Wrought");
            CantinaRistra(g, "Bar_Ristra_FrontA", 70.05f, 2.95f, 21.75f, 180f, 0.50f, "Furniture_Chili", "Furniture_Agave");
            CantinaSombrero(g, "Bar_Sombrero_FrontA", 71.35f, 2.50f, 21.75f, 180f, 0.72f, "Furniture_Straw", "Furniture_Chili");
            CantinaRistra(g, "Bar_Ristra_FrontB", 78.30f, 2.95f, 21.75f, 180f, 0.50f, "Furniture_Chili", "Furniture_Agave");
            CantinaPlate(g, "Bar_Plate_Front", 80.20f, 2.42f, 21.75f, 180f, 0.64f, "Furniture_Terracotta", "Furniture_SunGold");
            CantinaRistra(g, "Bar_Ristra_FrontC", 82.05f, 2.95f, 21.75f, 180f, 0.50f, "Furniture_Chili", "Furniture_Agave");
            CantinaSombrero(g, "Bar_Sombrero_FrontB", 83.05f, 2.48f, 21.75f, 180f, 0.70f, "Furniture_Straw", "Furniture_Agave");
            CantinaLantern(g, "Bar_Lantern_FrontW", 86.90f, 2.56f, 21.75f, 180f, "Furniture_Wrought");
            CantinaRistra(g, "Bar_Ristra_FrontD", 88.30f, 2.95f, 21.75f, 180f, 0.46f, "Furniture_Chili", "Furniture_Agave");
            // west wall (x 66.25, faces +X): sun plate above the crate, sombrero, ristra, boot rack, saddle, hat rack + serape
            CantinaPlate(g, "Bar_Plate_WestA", 66.25f, 2.50f, 12.30f, 90f, 0.58f, "Furniture_Agave", "Furniture_SunGold");
            CantinaSombrero(g, "Bar_Sombrero_WestA", 66.25f, 2.55f, 13.45f, 90f, 0.80f, "Furniture_Straw", "Furniture_Chili");
            CantinaRistra(g, "Bar_Ristra_WestA", 66.25f, 2.80f, 17.08f, 90f, 0.44f, "Furniture_Chili", "Furniture_Agave");
            CantinaBootRack(g, "Bar_BootRack", 66.25f, 1.42f, 17.95f, 90f);
            CantinaSaddleWall(g, "Bar_SaddleWall", 66.25f, 1.92f, 19.55f, 90f);
            CantinaHatRack(g, "Bar_HatRack", 66.25f, 1.86f, 20.95f, 90f, true);
            // east wall (x 89.75, faces -X): plate above the booth, sombrero + ristra past the poster
            CantinaPlate(g, "Bar_Plate_EastA", 89.75f, 2.75f, 13.50f, 270f, 0.58f, "Furniture_Terracotta", "Furniture_SunGold");
            CantinaSombrero(g, "Bar_Sombrero_EastA", 89.75f, 2.62f, 20.78f, 270f, 0.74f, "Furniture_Straw", "Furniture_Chili");
            CantinaRistra(g, "Bar_Ristra_EastA", 89.75f, 2.98f, 21.32f, 270f, 0.48f, "Furniture_Chili", "Furniture_Agave");
            // back room back wall (z 2.25, faces +Z): wagon wheel + 2 ristras (between picture A, the shelf and the kegs)
            CantinaWheel(g, "Bar_BackRoomWheel", 82.55f, 2.02f, 2.25f, 0f, 0.42f, "Furniture_Wood", "Kit_Metal_Rust");
            CantinaRistra(g, "Bar_BackRoomRistraA", 78.35f, 2.90f, 2.25f, 0f, 0.52f, "Furniture_Chili", "Furniture_Agave");
            CantinaRistra(g, "Bar_BackRoomRistraB", 83.50f, 2.90f, 2.25f, 0f, 0.52f, "Furniture_Chili", "Furniture_Agave");
            // bottle row on the backbar cabinet top (y 1.0, z 11.56), candles on the two front tables
            CantinaCabinetBottles(g, "Bar_CabinetBottles", 71.0f, 85.8f, 1.0f, 11.56f, 10, 31);
            CantinaTableCandle(g, "Bar_TableCandle_A", 70.22f, 19.72f, 0.87f);
            CantinaTableCandle(g, "Bar_TableCandle_B", 87.22f, 19.72f, 0.87f);
            // floor pieces (colliders): saddle stand on the west side, corner keg + crates beside the door (x <= 66.97,
            // clear of the 67.0..68.1 door lane), back-room keg + crate stack (clear of the back-room aisle z 6.6..7.9)
            CantinaSaddleStand(g, "Bar_SaddleStand", 66.92f, 17.55f, 90f);
            Barrel(g, "Bar_CornerKeg_A", 66.70f, 20.82f, 0.27f, 0.76f, "Kit_Wood_Dark");
            Crate(g, "Bar_CornerCrate_A", 66.68f, 20.24f, 0.52f, 0.46f, 0.50f, 0f, "Furniture_Wood");
            Crate(g, "Bar_CornerCrate_B", 66.68f, 20.25f, 0.44f, 0.40f, 0.38f, 0.50f, "Furniture_Terracotta");
            Barrel(g, "Bar_BackCantinaKeg_A", 70.55f, 4.50f, 0.27f, 0.76f, "Kit_Wood_Dark");
            Barrel(g, "Bar_BackCantinaKeg_B", 70.55f, 4.50f, 0.27f, 0.76f, "Furniture_Terracotta", 0.76f);
            Crate(g, "Bar_BackCantinaCrate_A", 71.38f, 4.62f, 0.72f, 0.68f, 0.62f, 0f, "Furniture_Wood");
            Crate(g, "Bar_BackCantinaCrate_B", 71.40f, 4.64f, 0.52f, 0.50f, 0.42f, 0.62f, "Furniture_Terracotta");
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
                Bounds pb = r.bounds;
                _allParts.Add(pb);
                if (col != null) _colliders.Add(pb);
                if (_clutterPhase) _clutterParts++;
            }
            return go;
        }

        private static Material Material(string name)
        {
            Material m;
            if (Mats.TryGetValue(name, out m) && m != null) return m;
            string path = MatDir + "/" + name + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) m = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Bar/" + name + ".mat");
            if (m == null) m = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Dressing/" + name + ".mat");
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
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", name == "Furniture_Glass" ? 0.55f : (name == "Furniture_Brass" ? 0.45f : 0.18f));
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
                case "Furniture_Tarp": return new Color(0.200f, 0.271f, 0.341f, 1f);      // #334557 folded / rolled tarps
                case "Furniture_Tan": return new Color(0.737f, 0.678f, 0.549f, 1f);       // #BCAD8C sack cloth / broom bristles
                case "Furniture_Rubber": return new Color(0.110f, 0.110f, 0.122f, 1f);    // #1C1C1F bar mats / runners
                case "Furniture_Yellow": return new Color(0.851f, 0.698f, 0.227f, 1f);    // #D9B23A spirit level / swatch
                case "Furniture_Orange": return new Color(0.878f, 0.482f, 0.153f, 1f);    // #E07B27 swatch
                case "Furniture_Purple": return new Color(0.416f, 0.290f, 0.549f, 1f);    // #6A4A8C swatch
                case "Furniture_Teal": return new Color(0.173f, 0.498f, 0.525f, 1f);      // #2C7F86 swatch / barrel
                case "Furniture_Hose": return new Color(0.247f, 0.420f, 0.290f, 1f);      // #3F6B4A coiled garden hose
                case "Furniture_Wood": return new Color(0.541f, 0.408f, 0.251f, 1f);      // #8A6840 pegboard / crate doors
                case "Furniture_Glass": return new Color(0.62f, 0.72f, 0.74f, 1f);        // pale glass tint (glass racks)
                // wave 3: Red Mesa cantina colours (also referenced by CityDressingBuilder's City_B street props)
                case "Furniture_Terracotta": return new Color(0.659f, 0.353f, 0.204f, 1f); // #A85A34 clay pots / crate paint
                case "Furniture_Chili": return new Color(0.702f, 0.157f, 0.102f, 1f);      // #B3281A dried chilli ristras / tassels
                case "Furniture_Agave": return new Color(0.369f, 0.502f, 0.392f, 1f);      // #5E8064 agave / cactus pads
                case "Furniture_Leather": return new Color(0.478f, 0.294f, 0.165f, 1f);    // #7A4B2A saddle / boots / hats
                case "Furniture_SunGold": return new Color(0.851f, 0.643f, 0.255f, 1f);    // #D9A441 desert-sun rays / studs
                case "Furniture_Straw": return new Color(0.780f, 0.647f, 0.400f, 1f);      // #C7A566 sombrero / cords
                case "Furniture_Wrought": return new Color(0.165f, 0.149f, 0.137f, 1f);    // #2A2623 wrought-iron lantern frames
                default: return new Color(0.6f, 0.55f, 0.48f, 1f);
            }
        }
    }
}
