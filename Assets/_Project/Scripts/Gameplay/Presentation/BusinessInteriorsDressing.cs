using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Dresses the other Ashford businesses to match The Rusty Spur's movie-set interior polish:
    ///   1. Back-Room Grow Op (Weed, GrowRoom x 44.7..48.0, z 52.9..57.6, floor y 0.02):
    ///      overhead magenta/full-spectrum LED grow panels, lush potted herb plants grounded flush
    ///      on the floor, hydroponic reservoir drum, backlit curing mason jars, digital CO2 monitor,
    ///      and emerald neon wall plaque.
    ///   2. Pack &amp; Card Shop (Packs, around SchemeStation_Packs @ 59.7, 0.02, 19.2):
    ///      vintage collector's kiosk booth with striped crimson/cream awning, dark walnut display
    ///      wall, backlit collector shelves with 18 foil booster packs &amp; graded card slabs, neon
    ///      signage, warm spotlights, and grounded checkered floor deck.
    ///   3. Vape Kiosk (Vapes, around SchemeStation_Vape @ 93.2, 0.02, 19.6):
    ///      sleek obsidian &amp; chrome Cloud Lounge kiosk canopy with electric-cyan &amp; hot-magenta LED
    ///      edge strips, backlit acrylic flavor-pod wall with 24 glowing e-liquid bottles &amp; mods,
    ///      neon header plaque, and lounge point lighting.
    /// </summary>
    public sealed class BusinessInteriorsDressing : MonoBehaviour
    {
        private readonly List<Material> _ownedMaterials = new List<Material>();

        private Material _woodDark;
        private Material _obsidian;
        private Material _chrome;
        private Material _glassShelf;
        private Material _crimson;
        private Material _cream;
        private Material _potBlack;
        private Material _soilDark;
        private Material _leafDark;
        private Material _leafBright;
        private Material _budAmber;
        private Material _drumBlue;

        private Material _glowPurple;
        private Material _glowGreen;
        private Material _glowCyan;
        private Material _glowMagenta;
        private Material _glowGold;
        private Material _glowWarm;
        private Material[] _accentColors;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInActiveScene();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureInActiveScene();
        }

        private static void EnsureInActiveScene()
        {
            string name = SceneManager.GetActiveScene().name ?? "";
            if (name.IndexOf("Ashford", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (FindAnyObjectByType<BusinessInteriorsDressing>() != null) return;
            GameObject go = new GameObject("BusinessInteriors_MovieDressing");
            go.AddComponent<BusinessInteriorsDressing>();
        }

        private void Start()
        {
            BuildMaterials();
            BuildGrowRoomInterior();
            BuildPackShopKiosk();
            BuildVapeLoungeKiosk();
            BuildChopShopBay();
            BuildShroomCellarBooth();
            BuildKitchenLabBooth();
            BuildPressRoomBooth();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
        }

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader emissive = Shader.Find("Underlord/EmissiveGlow");
            if (emissive == null) emissive = lit;

            _woodDark = MakeLit(lit, new Color(0.20f, 0.12f, 0.07f, 1f), 0.04f, 0.42f);
            _obsidian = MakeLit(lit, new Color(0.09f, 0.10f, 0.13f, 1f), 0.25f, 0.68f);
            _chrome = MakeLit(lit, new Color(0.78f, 0.82f, 0.86f, 1f), 0.86f, 0.90f);
            _glassShelf = MakeLit(lit, new Color(0.24f, 0.30f, 0.34f, 1f), 0.20f, 0.92f);
            _crimson = MakeLit(lit, new Color(0.68f, 0.12f, 0.14f, 1f), 0.05f, 0.35f);
            _cream = MakeLit(lit, new Color(0.92f, 0.87f, 0.76f, 1f), 0.02f, 0.28f);
            _potBlack = MakeLit(lit, new Color(0.14f, 0.13f, 0.12f, 1f), 0.05f, 0.25f);
            _soilDark = MakeLit(lit, new Color(0.16f, 0.11f, 0.08f, 1f), 0.0f, 0.10f);
            _leafDark = MakeLit(lit, new Color(0.12f, 0.42f, 0.16f, 1f), 0.02f, 0.28f);
            _leafBright = MakeLit(lit, new Color(0.22f, 0.64f, 0.24f, 1f), 0.02f, 0.35f);
            _budAmber = MakeLit(lit, new Color(0.62f, 0.74f, 0.22f, 1f), 0.05f, 0.48f);
            _drumBlue = MakeLit(lit, new Color(0.12f, 0.32f, 0.64f, 1f), 0.10f, 0.55f);

            _glowPurple = MakeGlow(emissive, new Color(0.88f, 0.36f, 1f, 1f), new Color(2.1f, 0.65f, 2.5f, 1f));
            _glowGreen = MakeGlow(emissive, new Color(0.25f, 0.95f, 0.42f, 1f), new Color(0.45f, 2.2f, 0.85f, 1f));
            _glowCyan = MakeGlow(emissive, new Color(0.18f, 0.92f, 1f, 1f), new Color(0.35f, 2.1f, 2.4f, 1f));
            _glowMagenta = MakeGlow(emissive, new Color(1f, 0.22f, 0.68f, 1f), new Color(2.4f, 0.40f, 1.55f, 1f));
            _glowGold = MakeGlow(emissive, new Color(1f, 0.80f, 0.26f, 1f), new Color(2.3f, 1.65f, 0.40f, 1f));
            _glowWarm = MakeGlow(emissive, new Color(1f, 0.88f, 0.62f, 1f), new Color(2.2f, 1.75f, 0.95f, 1f));

            Color[] palette =
            {
                new Color(0.95f, 0.74f, 0.20f, 1f), // Holo Gold
                new Color(0.18f, 0.82f, 0.94f, 1f), // Ice Cyan
                new Color(0.92f, 0.22f, 0.54f, 1f), // Berry Magenta
                new Color(0.26f, 0.84f, 0.44f, 1f), // Mint Emerald
                new Color(0.68f, 0.32f, 0.96f, 1f), // Ultra Violet
                new Color(0.96f, 0.42f, 0.16f, 1f)  // Mango Sunset
            };
            _accentColors = new Material[palette.Length];
            for (int i = 0; i < palette.Length; i++)
                _accentColors[i] = MakeLit(lit, palette[i], 0.35f, 0.88f);
        }

        // ------------------------------------------------------------------ 1. BACK-ROOM GROW OP (WEED)

        private void BuildGrowRoomInterior()
        {
            GameObject group = new GameObject("Dressing_GrowRoom");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float floorY = 0.02f;

            // Two suspended full-spectrum LED grow light rigs under the ceiling (y = 2.52)
            float[] rigZ = { 54.4f, 56.2f };
            for (int i = 0; i < rigZ.Length; i++)
            {
                float z = rigZ[i];
                Cyl(root, "GrowRig_RodL_" + i, new Vector3(45.75f, 2.68f, z), new Vector3(0.025f, 0.16f, 0.025f), _chrome);
                Cyl(root, "GrowRig_RodR_" + i, new Vector3(46.95f, 2.68f, z), new Vector3(0.025f, 0.16f, 0.025f), _chrome);
                Box(root, "GrowRig_Housing_" + i, new Vector3(46.35f, 2.52f, z), new Vector3(1.48f, 0.07f, 0.56f), _obsidian);
                Box(root, "GrowRig_LED_A_" + i, new Vector3(46.35f, 2.48f, z - 0.14f), new Vector3(1.36f, 0.02f, 0.10f), _glowPurple);
                Box(root, "GrowRig_LED_B_" + i, new Vector3(46.35f, 2.48f, z), new Vector3(1.36f, 0.02f, 0.08f), _glowWarm);
                Box(root, "GrowRig_LED_C_" + i, new Vector3(46.35f, 2.48f, z + 0.14f), new Vector3(1.36f, 0.02f, 0.10f), _glowPurple);
            }

            // Atmospheric purple-magenta + warm botanical point lights
            AddPointLight(root, "GrowLight_Violet", new Vector3(46.4f, 2.30f, 55.2f), new Color(0.92f, 0.48f, 1f), 2.4f, 6.8f);
            AddPointLight(root, "GrowLight_Warm", new Vector3(46.2f, 2.25f, 56.5f), new Color(0.74f, 1f, 0.62f), 1.8f, 6.2f);

            // Lush potted herb plants grounded flush on floorY = 0.02 along north & east walls (clear of doorway & GrowStation)
            Vector3[] plantSpots =
            {
                new Vector3(45.55f, floorY, 56.85f),
                new Vector3(46.25f, floorY, 56.90f),
                new Vector3(46.95f, floorY, 56.85f),
                new Vector3(47.45f, floorY, 56.55f),
                new Vector3(47.48f, floorY, 54.35f),
                new Vector3(45.55f, floorY, 54.20f)
            };
            for (int i = 0; i < plantSpots.Length; i++)
            {
                BuildPottedHerbPlant(root, "GrowPlant_" + i, plantSpots[i], 0.88f + (i % 3) * 0.10f);
            }

            // Blue hydroponic nutrient reservoir drum + brass valve grounded on floor (north-east corner)
            Cyl(root, "HydroDrum_Body", new Vector3(47.42f, floorY + 0.36f, 57.15f), new Vector3(0.46f, 0.36f, 0.46f), _drumBlue);
            Cyl(root, "HydroDrum_Rim", new Vector3(47.42f, floorY + 0.73f, 57.15f), new Vector3(0.48f, 0.025f, 0.48f), _obsidian);
            Cyl(root, "HydroDrum_Valve", new Vector3(47.18f, floorY + 0.24f, 57.15f), new Vector3(0.06f, 0.08f, 0.06f), _chrome, Quaternion.Euler(0f, 0f, 90f));

            // Backlit curing shelf on north wall (z = 57.38) with 6 green-bud mason jars
            Box(root, "CureShelf_Board", new Vector3(46.25f, 1.56f, 57.34f), new Vector3(1.85f, 0.05f, 0.26f), _woodDark);
            Box(root, "CureShelf_LED", new Vector3(46.25f, 1.52f, 57.30f), new Vector3(1.72f, 0.02f, 0.03f), _glowGreen);
            for (int j = 0; j < 6; j++)
            {
                float jx = 45.48f + j * 0.30f;
                Cyl(root, "CureJar_Glass_" + j, new Vector3(jx, 1.69f, 57.34f), new Vector3(0.12f, 0.10f, 0.12f), _glassShelf);
                Sph(root, "CureJar_Bud_" + j, new Vector3(jx, 1.68f, 57.34f), new Vector3(0.09f, 0.12f, 0.09f), _leafBright);
                Cyl(root, "CureJar_Lid_" + j, new Vector3(jx, 1.80f, 57.34f), new Vector3(0.11f, 0.02f, 0.11f), _chrome);
            }

            // Emerald neon greenhouse plaque + digital CO2 monitor on north wall
            BuildNeonPlaque(root, "Grow_NeonPlaque", new Vector3(46.25f, 2.15f, 57.42f), Quaternion.Euler(0f, 180f, 0f), 1.30f, 0.44f, _glowGreen, _glowPurple);
            Box(root, "Grow_MonitorFrame", new Vector3(47.88f, 1.62f, 54.55f), new Vector3(0.04f, 0.34f, 0.46f), _obsidian);
            Box(root, "Grow_MonitorScreen", new Vector3(47.85f, 1.62f, 54.55f), new Vector3(0.02f, 0.24f, 0.36f), _glowGreen);

            // Dedicated Weed Dispensary Store Counter + Trim & Infuse Process Bench
            BuildSchemeStoreCounter(root, "Grow_StoreCounter", new Vector3(45.28f, floorY, 54.85f), "Grow Op Dispensary", "herb", "ashford_grow", _woodDark, _glowGreen);
            BuildSchemeProcessBench(root, "Grow_ProcessBench", new Vector3(46.45f, floorY, 56.10f), "Weed Trim & Infuse Bench", "herb", _obsidian, _glowPurple);
        }

        private void BuildPottedHerbPlant(Transform parent, string name, Vector3 basePos, float scale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = basePos;
            Transform t = go.transform;

            float potH = 0.28f * scale;
            Cyl(t, "Pot", new Vector3(0f, potH * 0.5f, 0f), new Vector3(0.28f * scale, potH * 0.5f, 0.28f * scale), _potBlack);
            Cyl(t, "Soil", new Vector3(0f, potH + 0.01f, 0f), new Vector3(0.24f * scale, 0.015f, 0.24f * scale), _soilDark);
            Cyl(t, "Stem", new Vector3(0f, potH + 0.22f * scale, 0f), new Vector3(0.035f * scale, 0.22f * scale, 0.035f * scale), _leafDark);

            // Layered lush foliage + amber-green top buds
            Sph(t, "CanopyLow", new Vector3(0f, potH + 0.32f * scale, 0f), new Vector3(0.46f * scale, 0.24f * scale, 0.46f * scale), _leafDark);
            Sph(t, "CanopyMidA", new Vector3(-0.10f * scale, potH + 0.48f * scale, 0.06f * scale), new Vector3(0.32f * scale, 0.22f * scale, 0.32f * scale), _leafBright);
            Sph(t, "CanopyMidB", new Vector3(0.11f * scale, potH + 0.46f * scale, -0.05f * scale), new Vector3(0.30f * scale, 0.22f * scale, 0.30f * scale), _leafBright);
            Sph(t, "TopCola", new Vector3(0f, potH + 0.64f * scale, 0f), new Vector3(0.18f * scale, 0.22f * scale, 0.18f * scale), _budAmber);
        }

        // ------------------------------------------------------------------ 2. PACK & CARD SHOP (PACKS)

        private void BuildPackShopKiosk()
        {
            // Centered around SchemeStation_Packs at (59.70, 0.75, 19.20), open front facing south (+Z)
            GameObject group = new GameObject("Dressing_PackShop");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float cx = 59.70f;
            const float floorY = 0.02f;
            const float backZ = 17.85f;

            // Grounded shop floor deck
            Box(root, "PackShop_Deck", new Vector3(cx, floorY + 0.03f, 19.25f), new Vector3(3.30f, 0.06f, 2.95f), _woodDark);
            Box(root, "PackShop_Carpet", new Vector3(cx, floorY + 0.065f, 19.45f), new Vector3(2.90f, 0.01f, 2.30f), _crimson);

            // Back walnut collector wall + side wing panels (solid back wall only; front completely open)
            GameObject backWall = Box(root, "PackShop_BackWall", new Vector3(cx, floorY + 1.48f, backZ), new Vector3(3.30f, 2.96f, 0.14f), _woodDark);
            backWall.AddComponent<BoxCollider>();
            Box(root, "PackShop_SideL", new Vector3(cx - 1.58f, floorY + 1.48f, 18.85f), new Vector3(0.14f, 2.96f, 2.10f), _woodDark);
            Box(root, "PackShop_SideR", new Vector3(cx + 1.58f, floorY + 1.48f, 18.85f), new Vector3(0.14f, 2.96f, 2.10f), _woodDark);

            // Striped crimson-and-cream retro hobby shop awning over the front
            Box(root, "PackShop_Roof", new Vector3(cx, floorY + 2.96f, 19.15f), new Vector3(3.42f, 0.12f, 2.90f), _woodDark);
            for (int s = 0; s < 7; s++)
            {
                float sx = cx - 1.44f + s * 0.48f;
                Material stripeMat = (s % 2 == 0) ? _crimson : _cream;
                Box(root, "PackShop_Awning_" + s, new Vector3(sx, floorY + 2.74f, 20.68f), new Vector3(0.46f, 0.10f, 0.62f), stripeMat, Quaternion.Euler(22f, 0f, 0f));
            }

            // Neon "RARE PACKS" collector sign above the awning + warm collector spotlight
            BuildNeonPlaque(root, "PackShop_NeonHeader", new Vector3(cx, floorY + 3.28f, 20.55f), Quaternion.Euler(0f, 180f, 0f), 2.35f, 0.54f, _glowGold, _glowCyan);
            AddPointLight(root, "PackShop_WarmSpot", new Vector3(cx, floorY + 2.55f, 19.55f), new Color(1f, 0.84f, 0.50f), 2.8f, 7.5f);
            AddPointLight(root, "PackShop_HoloGlow", new Vector3(cx, floorY + 1.85f, 18.45f), new Color(0.32f, 0.88f, 1f), 1.5f, 4.8f);

            // 3 Backlit collector display shelves stocked with 18 holographic booster packs & graded card slabs
            float[] shelfY = { 1.18f, 1.66f, 2.14f };
            for (int r = 0; r < shelfY.Length; r++)
            {
                float sy = floorY + shelfY[r];
                Box(root, "PackShop_Shelf_" + r, new Vector3(cx, sy, backZ + 0.20f), new Vector3(2.86f, 0.045f, 0.26f), _glassShelf);
                Box(root, "PackShop_ShelfLED_" + r, new Vector3(cx, sy - 0.03f, backZ + 0.14f), new Vector3(2.74f, 0.018f, 0.03f), (r == 1) ? _glowCyan : _glowGold);

                for (int c = 0; c < 6; c++)
                {
                    float px = cx - 1.15f + c * 0.46f;
                    Material cardMat = _accentColors[(r * 6 + c) % _accentColors.Length];
                    // Booster pack / graded slab standing upright on the shelf
                    Box(root, "PackSlab_" + r + "_" + c, new Vector3(px, sy + 0.16f, backZ + 0.20f), new Vector3(0.18f, 0.26f, 0.035f), cardMat, Quaternion.Euler(-8f, 0f, 0f));
                    Box(root, "PackRim_" + r + "_" + c, new Vector3(px, sy + 0.27f, backZ + 0.21f), new Vector3(0.18f, 0.035f, 0.04f), _glowGold, Quaternion.Euler(-8f, 0f, 0f));
                }
            }

            // Framed vintage card poster plaques on left & right interior wing walls
            BuildNeonPlaque(root, "PackShop_PosterL", new Vector3(cx - 1.48f, floorY + 1.85f, 19.05f), Quaternion.Euler(0f, -90f, 0f), 0.92f, 0.62f, _glowGold, _crimson);
            BuildNeonPlaque(root, "PackShop_PosterR", new Vector3(cx + 1.48f, floorY + 1.85f, 19.05f), Quaternion.Euler(0f, 90f, 0f), 0.92f, 0.62f, _glowCyan, _glowGold);

            // Dedicated Pack Shop Supply/Trade Counter + Heat-Seal Process Bench
            BuildSchemeStoreCounter(root, "PackShop_StoreCounter", new Vector3(cx - 0.95f, floorY, 19.85f), "Pack & Card Counter", "packs", "ashford_pack_shop", _woodDark, _glowGold);
            BuildSchemeProcessBench(root, "PackShop_ProcessBench", new Vector3(cx + 0.95f, floorY, 19.85f), "Pack Seal & Holo Bench", "packs", _crimson, _glowCyan);
        }

        // ------------------------------------------------------------------ 3. VAPE LOUNGE KIOSK (VAPES)

        private void BuildVapeLoungeKiosk()
        {
            // Centered around SchemeStation_Vape at (93.20, 0.75, 19.60), open front facing south (+Z)
            GameObject group = new GameObject("Dressing_VapeLounge");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float cx = 93.20f;
            const float floorY = 0.02f;
            const float backZ = 18.20f;

            // Sleek obsidian floor deck with glowing cyan perimeter strip
            Box(root, "Vape_Deck", new Vector3(cx, floorY + 0.03f, 19.55f), new Vector3(3.10f, 0.06f, 2.85f), _obsidian);
            Box(root, "Vape_DeckEdge", new Vector3(cx, floorY + 0.065f, 20.94f), new Vector3(3.04f, 0.02f, 0.04f), _glowCyan);

            // Matte obsidian back wall & chrome corner pillars (open front for walk-up)
            GameObject backWall = Box(root, "Vape_BackWall", new Vector3(cx, floorY + 1.44f, backZ), new Vector3(3.10f, 2.88f, 0.14f), _obsidian);
            backWall.AddComponent<BoxCollider>();
            Cyl(root, "Vape_PillarL", new Vector3(cx - 1.46f, floorY + 1.44f, 20.78f), new Vector3(0.09f, 1.44f, 0.09f), _chrome);
            Cyl(root, "Vape_PillarR", new Vector3(cx + 1.46f, floorY + 1.44f, 20.78f), new Vector3(0.09f, 1.44f, 0.09f), _chrome);

            // Sleek cantilevered canopy rimmed with electric-cyan & hot-magenta neon tubes
            Box(root, "Vape_Canopy", new Vector3(cx, floorY + 2.86f, 19.55f), new Vector3(3.28f, 0.14f, 2.95f), _obsidian);
            Box(root, "Vape_CanopyNeonF", new Vector3(cx, floorY + 2.84f, 21.03f), new Vector3(3.22f, 0.05f, 0.04f), _glowCyan);
            Box(root, "Vape_CanopyNeonL", new Vector3(cx - 1.64f, floorY + 2.84f, 19.55f), new Vector3(0.04f, 0.05f, 2.90f), _glowMagenta);
            Box(root, "Vape_CanopyNeonR", new Vector3(cx + 1.64f, floorY + 2.84f, 19.55f), new Vector3(0.04f, 0.05f, 2.90f), _glowMagenta);

            // Glowing neon "CLOUD LOUNGE" header sign + vivid cyan/magenta lounge lighting
            BuildNeonPlaque(root, "Vape_NeonHeader", new Vector3(cx, floorY + 3.22f, 20.92f), Quaternion.Euler(0f, 180f, 0f), 2.30f, 0.50f, _glowMagenta, _glowCyan);
            AddPointLight(root, "Vape_LightCyan", new Vector3(cx - 0.65f, floorY + 2.45f, 19.65f), new Color(0.22f, 0.90f, 1f), 2.5f, 7.2f);
            AddPointLight(root, "Vape_LightMagenta", new Vector3(cx + 0.65f, floorY + 2.45f, 19.65f), new Color(1f, 0.30f, 0.76f), 2.3f, 7.2f);

            // 3 Backlit acrylic flavor-pod display shelves stocked with 24 colorful e-liquid bottles & vape mods
            float[] shelfY = { 1.12f, 1.60f, 2.08f };
            for (int r = 0; r < shelfY.Length; r++)
            {
                float sy = floorY + shelfY[r];
                Box(root, "Vape_Shelf_" + r, new Vector3(cx, sy, backZ + 0.20f), new Vector3(2.74f, 0.04f, 0.24f), _glassShelf);
                Box(root, "Vape_ShelfLED_" + r, new Vector3(cx, sy - 0.025f, backZ + 0.14f), new Vector3(2.64f, 0.02f, 0.03f), (r % 2 == 0) ? _glowCyan : _glowMagenta);

                for (int c = 0; c < 8; c++)
                {
                    float px = cx - 1.19f + c * 0.34f;
                    Material podMat = _accentColors[(r * 8 + c) % _accentColors.Length];
                    if (c % 2 == 0)
                    {
                        // E-liquid dropper bottle
                        Cyl(root, "VapeJuice_" + r + "_" + c, new Vector3(px, sy + 0.10f, backZ + 0.20f), new Vector3(0.075f, 0.09f, 0.075f), podMat);
                        Cyl(root, "VapeCap_" + r + "_" + c, new Vector3(px, sy + 0.21f, backZ + 0.20f), new Vector3(0.035f, 0.03f, 0.035f), _chrome);
                    }
                    else
                    {
                        // Sleek metallic vape mod
                        Box(root, "VapeMod_" + r + "_" + c, new Vector3(px, sy + 0.12f, backZ + 0.20f), new Vector3(0.065f, 0.20f, 0.035f), podMat);
                        Box(root, "VapeTip_" + r + "_" + c, new Vector3(px, sy + 0.24f, backZ + 0.20f), new Vector3(0.04f, 0.04f, 0.03f), _obsidian);
                    }
                }
            }

            // Dedicated Vape Lounge Counter + Syringe Fill & Steep Bench
            BuildSchemeStoreCounter(root, "Vape_StoreCounter", new Vector3(cx - 0.88f, floorY, 20.10f), "Cloud Lounge Counter", "pods", "ashford_vape_kiosk", _obsidian, _glowCyan);
            BuildSchemeProcessBench(root, "Vape_ProcessBench", new Vector3(cx + 0.88f, floorY, 20.10f), "Vape Pod Fill Bench", "pods", _obsidian, _glowMagenta);
        }

        // ------------------------------------------------------------------ 4. CHOP SHOP GARAGE BAY (PARTS)

        private void BuildChopShopBay()
        {
            GameObject group = new GameObject("Dressing_ChopShop");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float cx = 97.00f;
            const float floorY = 0.02f;
            const float backZ = 18.00f;

            Box(root, "Chop_Deck", new Vector3(cx, floorY + 0.03f, 19.50f), new Vector3(3.40f, 0.06f, 3.10f), _obsidian);
            GameObject backWall = Box(root, "Chop_BackWall", new Vector3(cx, floorY + 1.50f, backZ), new Vector3(3.40f, 3.00f, 0.14f), _obsidian);
            backWall.AddComponent<BoxCollider>();
            Cyl(root, "Chop_PostL", new Vector3(cx - 1.60f, floorY + 1.50f, 20.90f), new Vector3(0.10f, 1.50f, 0.10f), _chrome);
            Cyl(root, "Chop_PostR", new Vector3(cx + 1.60f, floorY + 1.50f, 20.90f), new Vector3(0.10f, 1.50f, 0.10f), _chrome);
            Box(root, "Chop_Canopy", new Vector3(cx, floorY + 2.96f, 19.50f), new Vector3(3.60f, 0.14f, 3.20f), _obsidian);
            Box(root, "Chop_HazardStripe", new Vector3(cx, floorY + 2.86f, 21.12f), new Vector3(3.52f, 0.08f, 0.04f), _glowGold);

            BuildNeonPlaque(root, "Chop_NeonHeader", new Vector3(cx, floorY + 3.30f, 21.02f), Quaternion.Euler(0f, 180f, 0f), 2.40f, 0.50f, _glowGold, _crimson);
            AddPointLight(root, "Chop_WorkLight", new Vector3(cx, floorY + 2.65f, 19.60f), new Color(1f, 0.78f, 0.36f), 2.8f, 7.8f);

            // Red mechanic tool chest & stacked tires grounded on floor
            Box(root, "Chop_ToolChest", new Vector3(cx - 1.10f, floorY + 0.52f, backZ + 0.36f), new Vector3(0.95f, 1.00f, 0.50f), _crimson);
            for (int t = 0; t < 3; t++)
                Cyl(root, "Chop_Tire_" + t, new Vector3(cx + 1.18f, floorY + 0.14f + t * 0.24f, backZ + 0.42f), new Vector3(0.62f, 0.11f, 0.62f), _potBlack);

            BuildSchemeStoreCounter(root, "Chop_StoreCounter", new Vector3(cx - 0.90f, floorY, 20.15f), "Chop Shop Parts Fence", "parts", "ashford_chop_shop", _crimson, _glowGold);
            BuildSchemeProcessBench(root, "Chop_ProcessBench", new Vector3(cx + 0.90f, floorY, 20.15f), "Torch & Strip Bench", "parts", _obsidian, _glowGold);
        }

        // ------------------------------------------------------------------ 5. SHROOM CELLAR BOOTH (CAPS)

        private void BuildShroomCellarBooth()
        {
            GameObject group = new GameObject("Dressing_ShroomCellar");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float cx = 35.00f;
            const float floorY = 0.02f;
            const float backZ = 53.80f;

            Box(root, "Shroom_Deck", new Vector3(cx, floorY + 0.03f, 52.35f), new Vector3(3.30f, 0.06f, 3.00f), _woodDark);
            GameObject backWall = Box(root, "Shroom_BackWall", new Vector3(cx, floorY + 1.46f, backZ), new Vector3(3.30f, 2.92f, 0.14f), _woodDark);
            backWall.AddComponent<BoxCollider>();
            Box(root, "Shroom_Canopy", new Vector3(cx, floorY + 2.88f, 52.35f), new Vector3(3.45f, 0.14f, 3.05f), _obsidian);
            Box(root, "Shroom_SporeRim", new Vector3(cx, floorY + 2.80f, 50.82f), new Vector3(3.36f, 0.05f, 0.04f), _glowCyan);

            BuildNeonPlaque(root, "Shroom_NeonHeader", new Vector3(cx, floorY + 3.22f, 50.88f), Quaternion.identity, 2.25f, 0.48f, _glowPurple, _glowCyan);
            AddPointLight(root, "Shroom_BioLightA", new Vector3(cx - 0.55f, floorY + 2.40f, 52.20f), new Color(0.28f, 0.92f, 0.88f), 2.5f, 7.2f);
            AddPointLight(root, "Shroom_BioLightB", new Vector3(cx + 0.55f, floorY + 2.40f, 52.20f), new Color(0.76f, 0.38f, 1f), 2.1f, 6.8f);

            // Fruiting spore jars on 2 backlit shelves
            for (int r = 0; r < 2; r++)
            {
                float sy = floorY + 1.25f + r * 0.55f;
                Box(root, "Shroom_Shelf_" + r, new Vector3(cx, sy, backZ - 0.22f), new Vector3(2.70f, 0.045f, 0.26f), _glassShelf);
                for (int c = 0; c < 6; c++)
                {
                    float jx = cx - 1.05f + c * 0.42f;
                    Cyl(root, "SporeJar_" + r + "_" + c, new Vector3(jx, sy + 0.12f, backZ - 0.22f), new Vector3(0.14f, 0.11f, 0.14f), _glassShelf);
                    Sph(root, "SporeCap_" + r + "_" + c, new Vector3(jx, sy + 0.15f, backZ - 0.22f), new Vector3(0.11f, 0.08f, 0.11f), (c % 2 == 0) ? _glowCyan : _glowPurple);
                }
            }

            BuildSchemeStoreCounter(root, "Shroom_StoreCounter", new Vector3(cx - 0.90f, floorY, 51.65f), "Shroom Cellar Counter", "caps", "ashford_shroom_cellar", _woodDark, _glowCyan);
            BuildSchemeProcessBench(root, "Shroom_ProcessBench", new Vector3(cx + 0.90f, floorY, 51.65f), "Mycology Fruiting Bench", "caps", _obsidian, _glowPurple);
        }

        // ------------------------------------------------------------------ 6. KITCHEN ELIXIR LAB BOOTH (ELIXIR)

        private void BuildKitchenLabBooth()
        {
            GameObject group = new GameObject("Dressing_KitchenLab");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float cx = 101.80f;
            const float floorY = 0.02f;
            const float backZ = 18.00f;

            Box(root, "Lab_Deck", new Vector3(cx, floorY + 0.03f, 19.50f), new Vector3(3.40f, 0.06f, 3.10f), _obsidian);
            GameObject backWall = Box(root, "Lab_BackWall", new Vector3(cx, floorY + 1.50f, backZ), new Vector3(3.40f, 3.00f, 0.14f), _chrome);
            backWall.AddComponent<BoxCollider>();
            Box(root, "Lab_ExhaustHood", new Vector3(cx, floorY + 2.94f, 19.50f), new Vector3(3.55f, 0.16f, 3.15f), _chrome);
            Box(root, "Lab_NeonTrim", new Vector3(cx, floorY + 2.84f, 21.08f), new Vector3(3.44f, 0.05f, 0.04f), _glowCyan);

            BuildNeonPlaque(root, "Lab_NeonHeader", new Vector3(cx, floorY + 3.28f, 21.00f), Quaternion.Euler(0f, 180f, 0f), 2.35f, 0.50f, _glowCyan, _glowWarm);
            AddPointLight(root, "Lab_LightBlue", new Vector3(cx, floorY + 2.55f, 19.55f), new Color(0.36f, 0.82f, 1f), 2.7f, 7.6f);

            // Illuminated glassware shelf with boiling flasks
            Box(root, "Lab_Shelf", new Vector3(cx, floorY + 1.48f, backZ + 0.24f), new Vector3(2.85f, 0.05f, 0.30f), _glassShelf);
            for (int f = 0; f < 6; f++)
            {
                float fx = cx - 1.10f + f * 0.44f;
                Sph(root, "LabFlask_" + f, new Vector3(fx, floorY + 1.62f, backZ + 0.24f), new Vector3(0.18f, 0.18f, 0.18f), (f % 2 == 0) ? _glowCyan : _glowGold);
                Cyl(root, "LabNeck_" + f, new Vector3(fx, floorY + 1.76f, backZ + 0.24f), new Vector3(0.05f, 0.09f, 0.05f), _glassShelf);
            }

            BuildSchemeStoreCounter(root, "Lab_StoreCounter", new Vector3(cx - 0.90f, floorY, 20.15f), "Kitchen Lab Reagent Counter", "elixir", "ashford_kitchen_lab", _obsidian, _glowCyan);
            BuildSchemeProcessBench(root, "Lab_ProcessBench", new Vector3(cx + 0.90f, floorY, 20.15f), "Elixir Distill & Boil Bench", "elixir", _chrome, _glowGold);
        }

        // ------------------------------------------------------------------ 7. BRICK PRESS ROOM BOOTH (BLOCKS)

        private void BuildPressRoomBooth()
        {
            GameObject group = new GameObject("Dressing_PressRoom");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float cx = 106.60f;
            const float floorY = 0.02f;
            const float backZ = 18.00f;

            Box(root, "Press_Deck", new Vector3(cx, floorY + 0.03f, 19.50f), new Vector3(3.40f, 0.06f, 3.10f), _obsidian);
            GameObject backWall = Box(root, "Press_BackWall", new Vector3(cx, floorY + 1.50f, backZ), new Vector3(3.40f, 3.00f, 0.14f), _obsidian);
            backWall.AddComponent<BoxCollider>();
            Box(root, "Press_Canopy", new Vector3(cx, floorY + 2.94f, 19.50f), new Vector3(3.55f, 0.16f, 3.15f), _obsidian);
            Box(root, "Press_HazardBar", new Vector3(cx, floorY + 2.84f, 21.08f), new Vector3(3.44f, 0.06f, 0.04f), _glowGold);

            BuildNeonPlaque(root, "Press_NeonHeader", new Vector3(cx, floorY + 3.28f, 21.00f), Quaternion.Euler(0f, 180f, 0f), 2.35f, 0.50f, _glowGold, _glowWarm);
            AddPointLight(root, "Press_LightAmber", new Vector3(cx, floorY + 2.55f, 19.55f), new Color(1f, 0.80f, 0.42f), 2.6f, 7.6f);

            // Stacked wrapped wholesale bricks on wooden pallet grounded on floor
            Box(root, "Press_Pallet", new Vector3(cx, floorY + 0.12f, backZ + 0.46f), new Vector3(1.65f, 0.14f, 0.72f), _woodDark);
            for (int b = 0; b < 6; b++)
            {
                float bx = cx - 0.55f + (b % 3) * 0.55f;
                float by = floorY + 0.28f + (b / 3) * 0.20f;
                Box(root, "Press_Brick_" + b, new Vector3(bx, by, backZ + 0.46f), new Vector3(0.42f, 0.16f, 0.30f), _cream);
            }

            BuildSchemeStoreCounter(root, "Press_StoreCounter", new Vector3(cx - 0.90f, floorY, 20.15f), "Press Room Wholesale Counter", "blocks", "ashford_press_room", _woodDark, _glowGold);
            BuildSchemeProcessBench(root, "Press_ProcessBench", new Vector3(cx + 0.90f, floorY, 20.15f), "Hydraulic Brick Press Bench", "blocks", _obsidian, _glowWarm);
        }

        // ------------------------------------------------------------------ Interactive Store & Process Stations

        private void BuildSchemeStoreCounter(Transform parent, string name, Vector3 floorPos, string shopTitle, string productId, string siteId, Material bodyMat, Material accentGlow)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos;
            go.layer = 8; // Interactable layer

            Box(go.transform, "Desk", new Vector3(0f, 0.48f, 0f), new Vector3(1.05f, 0.96f, 0.56f), bodyMat);
            Box(go.transform, "Top", new Vector3(0f, 0.98f, 0f), new Vector3(1.12f, 0.06f, 0.62f), _chrome);
            Box(go.transform, "GlowStrip", new Vector3(0f, 0.86f, 0.29f), new Vector3(0.96f, 0.05f, 0.03f), accentGlow);
            Box(go.transform, "Register", new Vector3(0.22f, 1.12f, 0f), new Vector3(0.32f, 0.22f, 0.26f), _obsidian);
            Box(go.transform, "Screen", new Vector3(0.22f, 1.14f, 0.135f), new Vector3(0.24f, 0.12f, 0.02f), accentGlow);

            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.58f, 0f);
            col.size = new Vector3(1.16f, 1.16f, 0.68f);

            SchemeStoreCounterInteractable store = go.AddComponent<SchemeStoreCounterInteractable>();
            store.Configure(shopTitle, productId, siteId);
        }

        private void BuildSchemeProcessBench(Transform parent, string name, Vector3 floorPos, string benchTitle, string productId, Material bodyMat, Material accentGlow)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos;
            go.layer = 8; // Interactable layer

            Box(go.transform, "BenchBase", new Vector3(0f, 0.46f, 0f), new Vector3(1.00f, 0.92f, 0.56f), bodyMat);
            Box(go.transform, "WorkTop", new Vector3(0f, 0.95f, 0f), new Vector3(1.08f, 0.06f, 0.62f), _chrome);
            Box(go.transform, "Apparatus", new Vector3(0f, 1.18f, 0f), new Vector3(0.46f, 0.40f, 0.34f), _obsidian);
            Box(go.transform, "StatusLED", new Vector3(0f, 1.24f, 0.18f), new Vector3(0.34f, 0.10f, 0.02f), accentGlow);

            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.62f, 0f);
            col.size = new Vector3(1.12f, 1.24f, 0.68f);

            SchemeProcessBenchInteractable bench = go.AddComponent<SchemeProcessBenchInteractable>();
            bench.Configure(benchTitle, productId);
        }

        // ------------------------------------------------------------------ primitives & materials

        private void BuildNeonPlaque(Transform parent, string name, Vector3 pos, Quaternion rot, float w, float h, Material borderMat, Material innerMat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            Transform t = go.transform;
            Box(t, "Back", Vector3.zero, new Vector3(w, h, 0.05f), _obsidian);
            Box(t, "TubeTop", new Vector3(0f, h * 0.40f, 0.035f), new Vector3(w * 0.90f, 0.04f, 0.03f), borderMat);
            Box(t, "TubeBot", new Vector3(0f, -h * 0.40f, 0.035f), new Vector3(w * 0.90f, 0.04f, 0.03f), borderMat);
            Box(t, "TubeMid", new Vector3(0f, 0f, 0.04f), new Vector3(w * 0.72f, 0.10f, 0.03f), innerMat);
        }

        private static void AddPointLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private Material MakeLit(Shader shader, Color color, float metallic, float smoothness)
        {
            Material m = new Material(shader);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            _ownedMaterials.Add(m);
            return m;
        }

        private Material MakeGlow(Shader shader, Color baseCol, Color emCol)
        {
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emCol);
            _ownedMaterials.Add(m);
            return m;
        }

        private static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static GameObject Cyl(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static GameObject Sph(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }
    }
}
