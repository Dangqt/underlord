using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Dresses every Ashford scheme building to match The Rusty Spur's studio movie-set interior polish:
    ///   1. Back-Room Grow Op (Weed, GrowRoom x 44.7..47.9, z 53.0..57.6, floor y 0.02):
    ///      reflective mylar wall panels, suspended aluminum exhaust ducting &amp; oscillating wall fan,
    ///      full-spectrum magenta/warm LED grow light arrays, lush multi-tier potted cannabis plants
    ///      with amber colas, hydroponic drip reservoir + tubing, 2-tier backlit curing mason jar wall,
    ///      digital CO2 monitor, and emerald neon signage.
    ///   2. Pack &amp; Card Shop (Packs, around SchemeStation_Packs @ 59.7, 0.02, 19.2):
    ///      cozy collector's boutique with striped crimson/cream retro awning, glass front display
    ///      vitrine with glowing graded holographic cards on velvet stands, walnut wood-paneled walls
    ///      with framed collector posters, warm track spotlights, checkered lounge rug, neon header &amp;
    ///      blade signs, plus Store Counter &amp; Pack Process Bench.
    ///   3. Vape Lounge (Vapes, around SchemeStation_Vape @ 93.2, 0.02, 19.6):
    ///      sleek cyberpunk boutique with matte obsidian &amp; brushed-chrome architectural frame, glowing
    ///      electric-cyan &amp; hot-magenta neon ceiling coves, illuminated 4-tier glass flavor-bar wall
    ///      with 36 colorful e-liquid bottles &amp; metallic mods, chrome-and-velvet bar stools &amp; tasting
    ///      counter, neon cloud logo wall art, plus Store Counter &amp; Vape Process Bench.
    ///   4. Chop Shop Garage (Parts, around SchemeStation_Chop @ 97.0, 0.02, 19.6):
    ///      gritty movie mechanic bay with corrugated dark-steel framing, overhead yellow safety I-beam
    ///      with chain hoist, bright halogen shop work lamps, rolling red mechanic tool chest, stacked
    ///      rubber tires, steel oil drums, workbench pegboard with chrome tools, amber hazard neon,
    ///      plus Store Counter &amp; Torch/Strip Bench.
    ///   5. Shroom Cellar (Caps, around x 35.0, z 52.35, facing -Z):
    ///      underground mycology lab with dark timber &amp; stone cellar framing, twin steel misting racks
    ///      with glowing bioluminescent cyan &amp; violet mushroom fruiting tubs, glass inoculation jars,
    ///      copper humidity pipes, moody teal/violet lighting, neon spore emblem, plus Store Counter &amp;
    ///      Fruiting Bench.
    ///   6. Kitchen Elixir Lab (Elixir, around x 101.8, z 19.5):
    ///      stainless chemistry joint with brushed steel fume hood &amp; exhaust ducts, glass condenser
    ///      coils &amp; glowing cobalt/gold boiling flasks on steel racks, yellow-black hazard floor trim,
    ///      clinical blue-white + warm amber lab lighting, plus Store Counter &amp; Condenser Bench.
    ///   7. Brick Press Room (Blocks, around x 106.6, z 19.5):
    ///      heavy industrial warehouse vault with reinforced dark steel frame, towering hydraulic press
    ///      gantry with yellow/black hazard stripes, stacked wooden pallets of wrapped white wholesale
    ///      bricks, amber warning beacon glow, industrial steel shelving, plus Store Counter &amp; Press Bench.
    /// </summary>
    public sealed class BusinessInteriorsDressing : MonoBehaviour
    {
        private readonly List<Material> _ownedMaterials = new List<Material>();

        // Architectural & structural materials
        private Material _woodDark;
        private Material _woodWarm;
        private Material _obsidian;
        private Material _steelDark;
        private Material _steelBrushed;
        private Material _chrome;
        private Material _mylar;
        private Material _stoneCellar;
        private Material _glassShelf;
        private Material _copperPipe;

        // Prop & fabric materials
        private Material _crimson;
        private Material _cream;
        private Material _velvetPlum;
        private Material _potBlack;
        private Material _soilDark;
        private Material _leafDark;
        private Material _leafBright;
        private Material _budAmber;
        private Material _drumBlue;
        private Material _drumRust;
        private Material _hazardYellow;
        private Material _rubberDark;
        private Material _brickWrap;

        // Emissive neon & lamp materials
        private Material _glowPurple;
        private Material _glowViolet;
        private Material _glowGreen;
        private Material _glowCyan;
        private Material _glowMagenta;
        private Material _glowGold;
        private Material _glowWarm;
        private Material _glowLabWhite;
        private Material _glowAmberBeacon;
        private Material _glowRed;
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
            _woodWarm = MakeLit(lit, new Color(0.42f, 0.27f, 0.14f, 1f), 0.03f, 0.36f);
            _obsidian = MakeLit(lit, new Color(0.08f, 0.09f, 0.12f, 1f), 0.26f, 0.68f);
            _steelDark = MakeLit(lit, new Color(0.16f, 0.18f, 0.21f, 1f), 0.68f, 0.56f);
            _steelBrushed = MakeLit(lit, new Color(0.62f, 0.66f, 0.70f, 1f), 0.80f, 0.74f);
            _chrome = MakeLit(lit, new Color(0.80f, 0.84f, 0.88f, 1f), 0.88f, 0.92f);
            _mylar = MakeLit(lit, new Color(0.84f, 0.88f, 0.92f, 1f), 0.94f, 0.96f);
            _stoneCellar = MakeLit(lit, new Color(0.22f, 0.23f, 0.24f, 1f), 0.04f, 0.22f);
            _glassShelf = MakeLit(lit, new Color(0.24f, 0.32f, 0.36f, 1f), 0.22f, 0.94f);
            _copperPipe = MakeLit(lit, new Color(0.72f, 0.44f, 0.24f, 1f), 0.82f, 0.78f);

            _crimson = MakeLit(lit, new Color(0.66f, 0.11f, 0.14f, 1f), 0.05f, 0.35f);
            _cream = MakeLit(lit, new Color(0.92f, 0.87f, 0.76f, 1f), 0.02f, 0.28f);
            _velvetPlum = MakeLit(lit, new Color(0.26f, 0.10f, 0.28f, 1f), 0.02f, 0.20f);
            _potBlack = MakeLit(lit, new Color(0.13f, 0.12f, 0.12f, 1f), 0.05f, 0.25f);
            _soilDark = MakeLit(lit, new Color(0.16f, 0.11f, 0.08f, 1f), 0.0f, 0.10f);
            _leafDark = MakeLit(lit, new Color(0.11f, 0.40f, 0.15f, 1f), 0.02f, 0.28f);
            _leafBright = MakeLit(lit, new Color(0.22f, 0.64f, 0.24f, 1f), 0.02f, 0.35f);
            _budAmber = MakeLit(lit, new Color(0.66f, 0.76f, 0.22f, 1f), 0.06f, 0.48f);
            _drumBlue = MakeLit(lit, new Color(0.12f, 0.32f, 0.64f, 1f), 0.18f, 0.56f);
            _drumRust = MakeLit(lit, new Color(0.56f, 0.20f, 0.12f, 1f), 0.32f, 0.42f);
            _hazardYellow = MakeLit(lit, new Color(0.92f, 0.72f, 0.10f, 1f), 0.12f, 0.54f);
            _rubberDark = MakeLit(lit, new Color(0.09f, 0.09f, 0.10f, 1f), 0.02f, 0.18f);
            _brickWrap = MakeLit(lit, new Color(0.93f, 0.92f, 0.89f, 1f), 0.04f, 0.62f);

            _glowPurple = MakeGlow(emissive, new Color(0.88f, 0.36f, 1f, 1f), new Color(2.1f, 0.65f, 2.5f, 1f));
            _glowViolet = MakeGlow(emissive, new Color(0.62f, 0.28f, 1f, 1f), new Color(1.45f, 0.50f, 2.6f, 1f));
            _glowGreen = MakeGlow(emissive, new Color(0.25f, 0.95f, 0.42f, 1f), new Color(0.45f, 2.2f, 0.85f, 1f));
            _glowCyan = MakeGlow(emissive, new Color(0.18f, 0.92f, 1f, 1f), new Color(0.35f, 2.1f, 2.4f, 1f));
            _glowMagenta = MakeGlow(emissive, new Color(1f, 0.22f, 0.68f, 1f), new Color(2.4f, 0.40f, 1.55f, 1f));
            _glowGold = MakeGlow(emissive, new Color(1f, 0.80f, 0.26f, 1f), new Color(2.3f, 1.65f, 0.40f, 1f));
            _glowWarm = MakeGlow(emissive, new Color(1f, 0.88f, 0.62f, 1f), new Color(2.2f, 1.75f, 0.95f, 1f));
            _glowLabWhite = MakeGlow(emissive, new Color(0.86f, 0.95f, 1f, 1f), new Color(2.0f, 2.35f, 2.6f, 1f));
            _glowAmberBeacon = MakeGlow(emissive, new Color(1f, 0.56f, 0.10f, 1f), new Color(2.8f, 1.35f, 0.18f, 1f));
            _glowRed = MakeGlow(emissive, new Color(1f, 0.20f, 0.18f, 1f), new Color(2.4f, 0.32f, 0.24f, 1f));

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
            // GrowRoom interior: x 44.70..47.90, z 53.00..57.60, floorY 0.02, ceilingY 2.82
            // Doorway at x 45.80..46.80, z 53.00; GrowStation bench at x 47.22..47.82, z 54.60..56.20
            GameObject group = new GameObject("Dressing_GrowRoom");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float floorY = 0.02f;
            const float ceilY = 2.82f;

            // Reflective mylar wall panels with dark framing seams on west, north & east walls
            for (int p = 0; p < 3; p++)
            {
                float pz = 53.85f + p * 1.45f;
                Box(root, "Mylar_West_" + p, new Vector3(44.73f, floorY + 1.38f, pz), new Vector3(0.02f, 2.52f, 1.32f), _mylar);
                Box(root, "Mylar_East_" + p, new Vector3(47.87f, floorY + 1.38f, pz), new Vector3(0.02f, 2.52f, 1.32f), _mylar);
                Box(root, "MylarSeam_W_" + p, new Vector3(44.74f, floorY + 1.38f, pz + 0.69f), new Vector3(0.025f, 2.56f, 0.04f), _obsidian);
                Box(root, "MylarSeam_E_" + p, new Vector3(47.86f, floorY + 1.38f, pz + 0.69f), new Vector3(0.025f, 2.56f, 0.04f), _obsidian);
            }
            for (int p = 0; p < 2; p++)
            {
                float px = 45.52f + p * 1.56f;
                Box(root, "Mylar_North_" + p, new Vector3(px, floorY + 1.38f, 57.57f), new Vector3(1.44f, 2.52f, 0.02f), _mylar);
            }
            // Grounded dark baseboard trim around walls
            Box(root, "Grow_BaseboardW", new Vector3(44.74f, floorY + 0.06f, 55.30f), new Vector3(0.04f, 0.12f, 4.54f), _obsidian);
            Box(root, "Grow_BaseboardE", new Vector3(47.86f, floorY + 0.06f, 55.30f), new Vector3(0.04f, 0.12f, 4.54f), _obsidian);
            Box(root, "Grow_BaseboardN", new Vector3(46.30f, floorY + 0.06f, 57.56f), new Vector3(3.14f, 0.12f, 0.04f), _obsidian);

            // Suspended aluminum exhaust ducting + carbon filter canister along west ceiling
            Cyl(root, "GrowDuct_Main", new Vector3(45.05f, ceilY - 0.18f, 55.25f), new Vector3(0.24f, 1.95f, 0.24f), _chrome, Quaternion.Euler(90f, 0f, 0f));
            Cyl(root, "GrowDuct_CarbonFilter", new Vector3(45.05f, ceilY - 0.20f, 57.10f), new Vector3(0.32f, 0.36f, 0.32f), _steelBrushed, Quaternion.Euler(90f, 0f, 0f));
            for (int h = 0; h < 3; h++)
            {
                float hz = 53.75f + h * 1.45f;
                Cyl(root, "GrowDuct_Strap_" + h, new Vector3(45.05f, ceilY - 0.08f, hz), new Vector3(0.27f, 0.04f, 0.27f), _obsidian, Quaternion.Euler(90f, 0f, 0f));
                Box(root, "GrowDuct_Hanger_" + h, new Vector3(45.05f, ceilY - 0.05f, hz), new Vector3(0.04f, 0.10f, 0.04f), _steelDark);
            }

            // Wall-mounted oscillating circulation fan housing on east wall (above head height)
            Box(root, "GrowFan_Mount", new Vector3(47.84f, 2.12f, 53.68f), new Vector3(0.06f, 0.22f, 0.16f), _obsidian);
            Cyl(root, "GrowFan_Arm", new Vector3(47.72f, 2.12f, 53.68f), new Vector3(0.05f, 0.10f, 0.05f), _steelDark, Quaternion.Euler(0f, 0f, 90f));
            Cyl(root, "GrowFan_Motor", new Vector3(47.62f, 2.12f, 53.68f), new Vector3(0.14f, 0.07f, 0.14f), _obsidian, Quaternion.Euler(0f, 0f, 90f));
            Cyl(root, "GrowFan_Cage", new Vector3(47.54f, 2.12f, 53.68f), new Vector3(0.42f, 0.05f, 0.42f), _chrome, Quaternion.Euler(0f, 0f, 90f));
            Box(root, "GrowFan_BladeA", new Vector3(47.53f, 2.12f, 53.68f), new Vector3(0.02f, 0.32f, 0.07f), _obsidian, Quaternion.Euler(25f, 0f, 0f));
            Box(root, "GrowFan_BladeB", new Vector3(47.53f, 2.12f, 53.68f), new Vector3(0.02f, 0.07f, 0.32f), _obsidian, Quaternion.Euler(25f, 0f, 0f));

            // Two suspended full-spectrum magenta/warm LED grow light arrays under ceiling (y = 2.52)
            float[] rigZ = { 54.4f, 56.2f };
            for (int i = 0; i < rigZ.Length; i++)
            {
                float z = rigZ[i];
                Cyl(root, "GrowRig_RodL_" + i, new Vector3(45.75f, 2.68f, z), new Vector3(0.025f, 0.15f, 0.025f), _chrome);
                Cyl(root, "GrowRig_RodR_" + i, new Vector3(46.95f, 2.68f, z), new Vector3(0.025f, 0.15f, 0.025f), _chrome);
                Box(root, "GrowRig_Housing_" + i, new Vector3(46.35f, 2.52f, z), new Vector3(1.48f, 0.08f, 0.58f), _obsidian);
                Box(root, "GrowRig_Heatsink_" + i, new Vector3(46.35f, 2.57f, z), new Vector3(1.36f, 0.03f, 0.44f), _steelBrushed);
                Box(root, "GrowRig_LED_A_" + i, new Vector3(46.35f, 2.475f, z - 0.18f), new Vector3(1.38f, 0.02f, 0.08f), _glowMagenta);
                Box(root, "GrowRig_LED_B_" + i, new Vector3(46.35f, 2.475f, z - 0.06f), new Vector3(1.38f, 0.02f, 0.07f), _glowWarm);
                Box(root, "GrowRig_LED_C_" + i, new Vector3(46.35f, 2.475f, z + 0.06f), new Vector3(1.38f, 0.02f, 0.07f), _glowPurple);
                Box(root, "GrowRig_LED_D_" + i, new Vector3(46.35f, 2.475f, z + 0.18f), new Vector3(1.38f, 0.02f, 0.08f), _glowMagenta);
            }

            // Atmospheric purple-magenta + warm botanical point lights
            AddPointLight(root, "GrowLight_Violet", new Vector3(46.35f, 2.30f, 55.20f), new Color(0.94f, 0.44f, 1f), 2.6f, 7.2f);
            AddPointLight(root, "GrowLight_Warm", new Vector3(46.25f, 2.25f, 56.55f), new Color(0.76f, 1f, 0.62f), 2.0f, 6.4f);

            // Lush multi-tier potted cannabis plants grounded flush on floorY = 0.02 (clear of doorway & GrowStation)
            Vector3[] plantSpots =
            {
                new Vector3(45.35f, floorY, 56.92f),
                new Vector3(46.02f, floorY, 56.95f),
                new Vector3(46.72f, floorY, 56.92f),
                new Vector3(47.42f, floorY, 56.52f),
                new Vector3(47.46f, floorY, 54.18f),
                new Vector3(45.22f, floorY, 53.72f)
            };
            for (int i = 0; i < plantSpots.Length; i++)
            {
                BuildPottedHerbPlant(root, "GrowPlant_" + i, plantSpots[i], 0.92f + (i % 3) * 0.10f);
            }

            // Blue hydroponic nutrient reservoir drum + valve + drip manifold tubing grounded on floorY
            Cyl(root, "HydroDrum_Body", new Vector3(47.46f, floorY + 0.36f, 57.16f), new Vector3(0.46f, 0.36f, 0.46f), _drumBlue);
            Cyl(root, "HydroDrum_BandA", new Vector3(47.46f, floorY + 0.24f, 57.16f), new Vector3(0.48f, 0.02f, 0.48f), _obsidian);
            Cyl(root, "HydroDrum_BandB", new Vector3(47.46f, floorY + 0.50f, 57.16f), new Vector3(0.48f, 0.02f, 0.48f), _obsidian);
            Cyl(root, "HydroDrum_Rim", new Vector3(47.46f, floorY + 0.735f, 57.16f), new Vector3(0.48f, 0.025f, 0.48f), _obsidian);
            Cyl(root, "HydroDrum_Valve", new Vector3(47.20f, floorY + 0.24f, 57.16f), new Vector3(0.06f, 0.08f, 0.06f), _chrome, Quaternion.Euler(0f, 0f, 90f));
            // Drip manifold tubing along north wall feeding the back row of plants
            Cyl(root, "HydroTube_Main", new Vector3(46.28f, floorY + 0.07f, 57.32f), new Vector3(0.032f, 1.08f, 0.032f), _rubberDark, Quaternion.Euler(0f, 0f, 90f));
            for (int d = 0; d < 3; d++)
            {
                float dx = 45.35f + d * 0.68f;
                Cyl(root, "HydroTube_Drop_" + d, new Vector3(dx, floorY + 0.16f, 57.14f), new Vector3(0.02f, 0.16f, 0.02f), _rubberDark, Quaternion.Euler(48f, 0f, 0f));
            }

            // 2-tier backlit curing glass jar wall on north wall (z = 57.38) with 12 bud-filled mason jars
            float[] cureY = { 1.46f, 1.88f };
            for (int tier = 0; tier < cureY.Length; tier++)
            {
                float sy = cureY[tier];
                Box(root, "CureShelf_Board_" + tier, new Vector3(46.25f, sy, 57.38f), new Vector3(1.94f, 0.045f, 0.26f), _woodDark);
                Box(root, "CureShelf_LED_" + tier, new Vector3(46.25f, sy - 0.03f, 57.34f), new Vector3(1.82f, 0.02f, 0.03f), (tier == 0) ? _glowWarm : _glowGreen);
                for (int j = 0; j < 6; j++)
                {
                    float jx = 45.45f + j * 0.32f;
                    Cyl(root, "CureJar_Glass_" + tier + "_" + j, new Vector3(jx, sy + 0.125f, 57.38f), new Vector3(0.12f, 0.10f, 0.12f), _glassShelf);
                    Sph(root, "CureJar_Bud_" + tier + "_" + j, new Vector3(jx, sy + 0.115f, 57.38f), new Vector3(0.09f, 0.12f, 0.09f), ((tier + j) % 2 == 0) ? _leafBright : _budAmber);
                    Cyl(root, "CureJar_Lid_" + tier + "_" + j, new Vector3(jx, sy + 0.235f, 57.38f), new Vector3(0.11f, 0.02f, 0.11f), _chrome);
                }
            }

            // Emerald neon greenhouse plaque on north wall + doorway header accent
            BuildNeonPlaque(root, "Grow_NeonPlaque", new Vector3(46.25f, 2.38f, 57.50f), Quaternion.Euler(0f, 180f, 0f), 1.48f, 0.44f, _glowGreen, _glowPurple);
            BuildNeonPlaque(root, "Grow_DoorHeader", new Vector3(46.30f, 2.42f, 53.06f), Quaternion.identity, 1.02f, 0.28f, _glowGreen, _glowWarm);

            // Digital CO2 & humidity wall monitor on east wall with power conduit grounded to baseboard
            Box(root, "Grow_MonitorFrame", new Vector3(47.84f, 1.62f, 54.42f), new Vector3(0.05f, 0.36f, 0.48f), _obsidian);
            Box(root, "Grow_MonitorScreen", new Vector3(47.81f, 1.63f, 54.42f), new Vector3(0.02f, 0.24f, 0.38f), _glowGreen);
            Box(root, "Grow_MonitorLedA", new Vector3(47.81f, 1.48f, 54.30f), new Vector3(0.02f, 0.03f, 0.06f), _glowCyan);
            Box(root, "Grow_MonitorLedB", new Vector3(47.81f, 1.48f, 54.52f), new Vector3(0.02f, 0.03f, 0.06f), _glowAmberBeacon);
            Cyl(root, "Grow_MonitorConduit", new Vector3(47.85f, floorY + 0.75f, 54.42f), new Vector3(0.025f, 0.72f, 0.025f), _steelDark);

            // Dedicated Weed Dispensary Store Counter + Trim & Infuse Process Bench (clear of walk aisle)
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
            Cyl(t, "PotRim", new Vector3(0f, potH - 0.015f, 0f), new Vector3(0.31f * scale, 0.02f * scale, 0.31f * scale), _obsidian);
            Cyl(t, "Soil", new Vector3(0f, potH + 0.01f, 0f), new Vector3(0.24f * scale, 0.015f, 0.24f * scale), _soilDark);
            Cyl(t, "Stem", new Vector3(0f, potH + 0.28f * scale, 0f), new Vector3(0.036f * scale, 0.28f * scale, 0.036f * scale), _leafDark);

            // Multi-tier lush foliage + amber colas
            Sph(t, "CanopyLow", new Vector3(0f, potH + 0.30f * scale, 0f), new Vector3(0.50f * scale, 0.24f * scale, 0.50f * scale), _leafDark);
            Sph(t, "CanopyMidA", new Vector3(-0.12f * scale, potH + 0.46f * scale, 0.07f * scale), new Vector3(0.34f * scale, 0.22f * scale, 0.34f * scale), _leafBright);
            Sph(t, "CanopyMidB", new Vector3(0.12f * scale, potH + 0.45f * scale, -0.06f * scale), new Vector3(0.32f * scale, 0.22f * scale, 0.32f * scale), _leafBright);
            Sph(t, "CanopyHigh", new Vector3(0f, potH + 0.58f * scale, 0f), new Vector3(0.28f * scale, 0.20f * scale, 0.28f * scale), _leafDark);
            Sph(t, "TopColaMain", new Vector3(0f, potH + 0.72f * scale, 0f), new Vector3(0.17f * scale, 0.24f * scale, 0.17f * scale), _budAmber);
            Sph(t, "SideColaA", new Vector3(-0.13f * scale, potH + 0.57f * scale, 0.08f * scale), new Vector3(0.12f * scale, 0.16f * scale, 0.12f * scale), _budAmber);
            Sph(t, "SideColaB", new Vector3(0.13f * scale, potH + 0.56f * scale, -0.07f * scale), new Vector3(0.12f * scale, 0.16f * scale, 0.12f * scale), _budAmber);
        }

        // ------------------------------------------------------------------ 2. PACK & CARD SHOP (PACKS)

        private void BuildPackShopKiosk()
        {
            // Centered around SchemeStation_Packs at (59.70, 0.75, 19.20), gap x 58..62, open front facing south (+Z)
            GameObject group = new GameObject("Dressing_PackShop");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float cx = 59.70f;
            const float floorY = 0.02f;
            const float deckTopY = floorY + 0.06f;
            const float backZ = 17.85f;

            // Grounded walnut floor deck + checkered crimson/cream retro lounge rug
            Box(root, "PackShop_Deck", new Vector3(cx, floorY + 0.03f, 19.30f), new Vector3(3.48f, 0.06f, 3.04f), _woodDark);
            for (int gx = 0; gx < 6; gx++)
            {
                for (int gz = 0; gz < 4; gz++)
                {
                    float tx = cx - 1.05f + gx * 0.42f;
                    float tz = 18.85f + gz * 0.42f;
                    Material tileMat = ((gx + gz) % 2 == 0) ? _crimson : _cream;
                    Box(root, "PackShop_Rug_" + gx + "_" + gz, new Vector3(tx, deckTopY + 0.005f, tz), new Vector3(0.41f, 0.01f, 0.41f), tileMat);
                }
            }

            // Walnut wood-paneled back wall (solid collider) & side wing walls with pilasters & trim
            GameObject backWall = Box(root, "PackShop_BackWall", new Vector3(cx, deckTopY + 1.48f, backZ), new Vector3(3.48f, 2.96f, 0.14f), _woodDark);
            backWall.AddComponent<BoxCollider>();
            Box(root, "PackShop_SideL", new Vector3(cx - 1.67f, deckTopY + 1.48f, 18.95f), new Vector3(0.14f, 2.96f, 2.24f), _woodDark);
            Box(root, "PackShop_SideR", new Vector3(cx + 1.67f, deckTopY + 1.48f, 18.95f), new Vector3(0.14f, 2.96f, 2.24f), _woodDark);
            for (int p = -1; p <= 1; p++)
            {
                Box(root, "PackShop_Pilaster_" + (p + 1), new Vector3(cx + p * 1.05f, deckTopY + 1.48f, backZ + 0.09f), new Vector3(0.10f, 2.92f, 0.05f), _woodWarm);
            }
            Box(root, "PackShop_CrownTrim", new Vector3(cx, deckTopY + 2.86f, backZ + 0.11f), new Vector3(3.34f, 0.12f, 0.08f), _woodWarm);

            // Roof & striped crimson/cream retro awning with scalloped valance
            Box(root, "PackShop_Roof", new Vector3(cx, deckTopY + 2.98f, 19.22f), new Vector3(3.60f, 0.14f, 3.00f), _woodDark);
            for (int s = 0; s < 7; s++)
            {
                float sx = cx - 1.50f + s * 0.50f;
                Material stripeMat = (s % 2 == 0) ? _crimson : _cream;
                Box(root, "PackShop_Awning_" + s, new Vector3(sx, deckTopY + 2.74f, 20.78f), new Vector3(0.49f, 0.10f, 0.68f), stripeMat, Quaternion.Euler(22f, 0f, 0f));
                Box(root, "PackShop_Valance_" + s, new Vector3(sx, deckTopY + 2.54f, 21.08f), new Vector3(0.48f, 0.16f, 0.05f), stripeMat);
            }

            // Overhead warm track spotlight rail + 4 angled spotlight cans
            Box(root, "PackShop_TrackRail", new Vector3(cx, deckTopY + 2.82f, 19.65f), new Vector3(2.80f, 0.04f, 0.06f), _obsidian);
            for (int l = 0; l < 4; l++)
            {
                float lx = cx - 1.05f + l * 0.70f;
                Cyl(root, "PackShop_SpotCan_" + l, new Vector3(lx, deckTopY + 2.72f, 19.65f), new Vector3(0.11f, 0.08f, 0.11f), _obsidian, Quaternion.Euler(-28f, 0f, 0f));
                Sph(root, "PackShop_SpotBulb_" + l, new Vector3(lx, deckTopY + 2.66f, 19.58f), new Vector3(0.08f, 0.08f, 0.08f), _glowWarm);
            }

            // Neon "RARE PACKS" header sign + projecting corner blade sign + warm boutique lighting
            BuildNeonPlaque(root, "PackShop_NeonHeader", new Vector3(cx, deckTopY + 3.30f, 20.68f), Quaternion.Euler(0f, 180f, 0f), 2.55f, 0.56f, _glowGold, _glowCyan);
            BuildNeonPlaque(root, "PackShop_BladeSign", new Vector3(cx - 1.82f, deckTopY + 2.18f, 20.38f), Quaternion.Euler(0f, 90f, 0f), 0.72f, 1.10f, _glowGold, _glowMagenta);
            Box(root, "PackShop_BladeArmT", new Vector3(cx - 1.72f, deckTopY + 2.55f, 20.38f), new Vector3(0.24f, 0.04f, 0.04f), _obsidian);
            Box(root, "PackShop_BladeArmB", new Vector3(cx - 1.72f, deckTopY + 1.80f, 20.38f), new Vector3(0.24f, 0.04f, 0.04f), _obsidian);

            AddPointLight(root, "PackShop_WarmSpot", new Vector3(cx, deckTopY + 2.52f, 19.55f), new Color(1f, 0.84f, 0.50f), 3.0f, 7.8f);
            AddPointLight(root, "PackShop_HoloGlow", new Vector3(cx, deckTopY + 1.78f, 18.45f), new Color(0.32f, 0.88f, 1f), 1.6f, 5.2f);

            // Grounded glass display vitrine cabinet along back wall with glowing graded holo cards on crimson velvet stands
            Box(root, "PackShop_VitrineBase", new Vector3(cx, deckTopY + 0.34f, backZ + 0.32f), new Vector3(2.84f, 0.68f, 0.44f), _woodDark);
            Box(root, "PackShop_VitrineVelvet", new Vector3(cx, deckTopY + 0.70f, backZ + 0.32f), new Vector3(2.74f, 0.04f, 0.38f), _crimson);
            Box(root, "PackShop_VitrineTop", new Vector3(cx, deckTopY + 1.12f, backZ + 0.32f), new Vector3(2.86f, 0.04f, 0.46f), _glassShelf);
            Box(root, "PackShop_VitrineFrameL", new Vector3(cx - 1.40f, deckTopY + 0.91f, backZ + 0.52f), new Vector3(0.04f, 0.42f, 0.04f), _chrome);
            Box(root, "PackShop_VitrineFrameR", new Vector3(cx + 1.40f, deckTopY + 0.91f, backZ + 0.52f), new Vector3(0.04f, 0.42f, 0.04f), _chrome);
            Box(root, "PackShop_VitrineLED", new Vector3(cx, deckTopY + 1.09f, backZ + 0.48f), new Vector3(2.72f, 0.02f, 0.03f), _glowGold);
            for (int v = 0; v < 5; v++)
            {
                float vx = cx - 1.04f + v * 0.52f;
                Box(root, "VitrineStand_" + v, new Vector3(vx, deckTopY + 0.75f, backZ + 0.32f), new Vector3(0.24f, 0.06f, 0.16f), _crimson);
                Box(root, "VitrineCard_" + v, new Vector3(vx, deckTopY + 0.90f, backZ + 0.31f), new Vector3(0.18f, 0.25f, 0.03f), _accentColors[v % _accentColors.Length], Quaternion.Euler(-14f, 0f, 0f));
                Box(root, "VitrineGrade_" + v, new Vector3(vx, deckTopY + 1.01f, backZ + 0.34f), new Vector3(0.18f, 0.035f, 0.035f), _glowGold, Quaternion.Euler(-14f, 0f, 0f));
            }

            // 3 Backlit upper collector display shelves stocked with 18 holographic booster packs & graded card slabs
            float[] shelfY = { 1.38f, 1.82f, 2.26f };
            for (int r = 0; r < shelfY.Length; r++)
            {
                float sy = deckTopY + shelfY[r];
                Box(root, "PackShop_Shelf_" + r, new Vector3(cx, sy, backZ + 0.22f), new Vector3(2.96f, 0.045f, 0.26f), _glassShelf);
                Box(root, "PackShop_ShelfLED_" + r, new Vector3(cx, sy - 0.03f, backZ + 0.16f), new Vector3(2.84f, 0.018f, 0.03f), (r == 1) ? _glowCyan : _glowGold);

                for (int c = 0; c < 6; c++)
                {
                    float px = cx - 1.20f + c * 0.48f;
                    Material cardMat = _accentColors[(r * 6 + c) % _accentColors.Length];
                    Box(root, "PackSlab_" + r + "_" + c, new Vector3(px, sy + 0.155f, backZ + 0.22f), new Vector3(0.18f, 0.26f, 0.035f), cardMat, Quaternion.Euler(-8f, 0f, 0f));
                    Box(root, "PackRim_" + r + "_" + c, new Vector3(px, sy + 0.265f, backZ + 0.23f), new Vector3(0.18f, 0.035f, 0.04f), _glowGold, Quaternion.Euler(-8f, 0f, 0f));
                }
            }

            // 4 Framed vintage collector posters on left & right walnut wing walls
            BuildFramedPoster(root, "PackShop_PosterL1", new Vector3(cx - 1.58f, deckTopY + 1.85f, 18.65f), Quaternion.Euler(0f, -90f, 0f), 0.72f, 0.92f, _accentColors[0], _glowGold);
            BuildFramedPoster(root, "PackShop_PosterL2", new Vector3(cx - 1.58f, deckTopY + 1.85f, 19.52f), Quaternion.Euler(0f, -90f, 0f), 0.72f, 0.92f, _accentColors[2], _glowCyan);
            BuildFramedPoster(root, "PackShop_PosterR1", new Vector3(cx + 1.58f, deckTopY + 1.85f, 18.65f), Quaternion.Euler(0f, 90f, 0f), 0.72f, 0.92f, _accentColors[1], _glowCyan);
            BuildFramedPoster(root, "PackShop_PosterR2", new Vector3(cx + 1.58f, deckTopY + 1.85f, 19.52f), Quaternion.Euler(0f, 90f, 0f), 0.72f, 0.92f, _accentColors[4], _glowGold);

            // Dedicated Pack Shop Supply/Trade Counter + Heat-Seal Process Bench (flush on deckTopY)
            BuildSchemeStoreCounter(root, "PackShop_StoreCounter", new Vector3(cx - 0.98f, deckTopY, 19.85f), "Pack & Card Counter", "packs", "ashford_pack_shop", _woodDark, _glowGold);
            BuildSchemeProcessBench(root, "PackShop_ProcessBench", new Vector3(cx + 0.98f, deckTopY, 19.85f), "Pack Seal & Holo Bench", "packs", _crimson, _glowCyan);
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
            const float deckTopY = floorY + 0.06f;
            const float backZ = 18.10f;

            // Sleek matte obsidian floor deck with glowing electric-cyan & hot-magenta perimeter strips
            Box(root, "Vape_Deck", new Vector3(cx, floorY + 0.03f, 19.55f), new Vector3(3.32f, 0.06f, 2.98f), _obsidian);
            Box(root, "Vape_DeckEdgeF", new Vector3(cx, deckTopY + 0.008f, 21.00f), new Vector3(3.26f, 0.016f, 0.045f), _glowCyan);
            Box(root, "Vape_DeckEdgeL", new Vector3(cx - 1.62f, deckTopY + 0.008f, 19.55f), new Vector3(0.045f, 0.016f, 2.90f), _glowMagenta);
            Box(root, "Vape_DeckEdgeR", new Vector3(cx + 1.62f, deckTopY + 0.008f, 19.55f), new Vector3(0.045f, 0.016f, 2.90f), _glowMagenta);

            // Matte obsidian back wall (solid collider) with brushed-chrome architectural ribs & corner columns
            GameObject backWall = Box(root, "Vape_BackWall", new Vector3(cx, deckTopY + 1.46f, backZ), new Vector3(3.32f, 2.92f, 0.14f), _obsidian);
            backWall.AddComponent<BoxCollider>();
            for (int r = -1; r <= 1; r++)
            {
                Box(root, "Vape_ChromeRib_" + (r + 1), new Vector3(cx + r * 1.56f, deckTopY + 1.46f, backZ + 0.08f), new Vector3(0.08f, 2.90f, 0.05f), _chrome);
            }
            Cyl(root, "Vape_PillarL", new Vector3(cx - 1.56f, deckTopY + 1.46f, 20.88f), new Vector3(0.10f, 1.46f, 0.10f), _chrome);
            Cyl(root, "Vape_PillarR", new Vector3(cx + 1.56f, deckTopY + 1.46f, 20.88f), new Vector3(0.10f, 1.46f, 0.10f), _chrome);
            Cyl(root, "Vape_PillarBaseL", new Vector3(cx - 1.56f, deckTopY + 0.06f, 20.88f), new Vector3(0.16f, 0.06f, 0.16f), _obsidian);
            Cyl(root, "Vape_PillarBaseR", new Vector3(cx + 1.56f, deckTopY + 0.06f, 20.88f), new Vector3(0.16f, 0.06f, 0.16f), _obsidian);

            // Cyberpunk cantilevered canopy with recessed electric-cyan & hot-magenta neon ceiling coves
            Box(root, "Vape_Canopy", new Vector3(cx, deckTopY + 2.92f, 19.55f), new Vector3(3.48f, 0.16f, 3.06f), _obsidian);
            Box(root, "Vape_CanopyTrim", new Vector3(cx, deckTopY + 2.98f, 21.08f), new Vector3(3.48f, 0.04f, 0.04f), _chrome);
            Box(root, "Vape_CanopyNeonF", new Vector3(cx, deckTopY + 2.86f, 21.08f), new Vector3(3.42f, 0.05f, 0.04f), _glowCyan);
            Box(root, "Vape_CanopyNeonL", new Vector3(cx - 1.74f, deckTopY + 2.86f, 19.55f), new Vector3(0.04f, 0.05f, 3.02f), _glowMagenta);
            Box(root, "Vape_CanopyNeonR", new Vector3(cx + 1.74f, deckTopY + 2.86f, 19.55f), new Vector3(0.04f, 0.05f, 3.02f), _glowMagenta);
            // Recessed glowing ceiling cove bars underneath the canopy
            Box(root, "Vape_CoveF", new Vector3(cx, deckTopY + 2.82f, 20.45f), new Vector3(2.80f, 0.03f, 0.06f), _glowCyan);
            Box(root, "Vape_CoveB", new Vector3(cx, deckTopY + 2.82f, 18.65f), new Vector3(2.80f, 0.03f, 0.06f), _glowMagenta);
            Box(root, "Vape_CoveL", new Vector3(cx - 1.38f, deckTopY + 2.82f, 19.55f), new Vector3(0.06f, 0.03f, 1.84f), _glowCyan);
            Box(root, "Vape_CoveR", new Vector3(cx + 1.38f, deckTopY + 2.82f, 19.55f), new Vector3(0.06f, 0.03f, 1.84f), _glowMagenta);

            // Neon "CLOUD LOUNGE" header sign + stylized neon cloud logo wall art
            BuildNeonPlaque(root, "Vape_NeonHeader", new Vector3(cx, deckTopY + 3.28f, 21.00f), Quaternion.Euler(0f, 180f, 0f), 2.48f, 0.52f, _glowMagenta, _glowCyan);
            BuildNeonCloudLogo(root, "Vape_CloudLogo", new Vector3(cx, deckTopY + 2.54f, backZ + 0.12f));

            AddPointLight(root, "Vape_LightCyan", new Vector3(cx - 0.72f, deckTopY + 2.45f, 19.65f), new Color(0.20f, 0.90f, 1f), 2.6f, 7.6f);
            AddPointLight(root, "Vape_LightMagenta", new Vector3(cx + 0.72f, deckTopY + 2.45f, 19.65f), new Color(1f, 0.28f, 0.76f), 2.4f, 7.6f);

            // Grounded velvet tasting counter ledge along back wall + 2 sleek chrome bar stools on the flanks
            Box(root, "Vape_TastingBase", new Vector3(cx, deckTopY + 0.42f, backZ + 0.30f), new Vector3(2.96f, 0.84f, 0.40f), _obsidian);
            Box(root, "Vape_TastingTop", new Vector3(cx, deckTopY + 0.86f, backZ + 0.34f), new Vector3(3.04f, 0.05f, 0.48f), _velvetPlum);
            Box(root, "Vape_TastingLED", new Vector3(cx, deckTopY + 0.82f, backZ + 0.57f), new Vector3(2.96f, 0.025f, 0.03f), _glowCyan);
            BuildBarStool(root, "Vape_StoolL", new Vector3(cx - 1.24f, deckTopY, 18.92f), _chrome, _velvetPlum);
            BuildBarStool(root, "Vape_StoolR", new Vector3(cx + 1.24f, deckTopY, 18.92f), _chrome, _velvetPlum);

            // 4 Backlit glass flavor-bar shelves stocked with 36 colorful e-liquid bottles & metallic vape mods
            float[] shelfY = { 1.06f, 1.40f, 1.74f, 2.08f };
            for (int r = 0; r < shelfY.Length; r++)
            {
                float sy = deckTopY + shelfY[r];
                Box(root, "Vape_Shelf_" + r, new Vector3(cx, sy, backZ + 0.22f), new Vector3(2.92f, 0.038f, 0.24f), _glassShelf);
                Box(root, "Vape_ShelfLED_" + r, new Vector3(cx, sy - 0.024f, backZ + 0.16f), new Vector3(2.82f, 0.02f, 0.03f), (r % 2 == 0) ? _glowCyan : _glowMagenta);

                for (int c = 0; c < 9; c++)
                {
                    float px = cx - 1.28f + c * 0.32f;
                    Material podMat = _accentColors[(r * 9 + c) % _accentColors.Length];
                    if (c % 2 == 0)
                    {
                        Cyl(root, "VapeJuice_" + r + "_" + c, new Vector3(px, sy + 0.095f, backZ + 0.22f), new Vector3(0.07f, 0.085f, 0.07f), podMat);
                        Cyl(root, "VapeCap_" + r + "_" + c, new Vector3(px, sy + 0.20f, backZ + 0.22f), new Vector3(0.032f, 0.03f, 0.032f), _chrome);
                    }
                    else
                    {
                        Box(root, "VapeMod_" + r + "_" + c, new Vector3(px, sy + 0.11f, backZ + 0.22f), new Vector3(0.065f, 0.19f, 0.036f), podMat);
                        Box(root, "VapeTip_" + r + "_" + c, new Vector3(px, sy + 0.225f, backZ + 0.22f), new Vector3(0.036f, 0.04f, 0.028f), _chrome);
                    }
                }
            }

            // Dedicated Vape Lounge Counter + Syringe Fill & Steep Bench (flush on deckTopY)
            BuildSchemeStoreCounter(root, "Vape_StoreCounter", new Vector3(cx - 0.92f, deckTopY, 20.10f), "Cloud Lounge Counter", "pods", "ashford_vape_kiosk", _obsidian, _glowCyan);
            BuildSchemeProcessBench(root, "Vape_ProcessBench", new Vector3(cx + 0.92f, deckTopY, 20.10f), "Vape Pod Fill Bench", "pods", _obsidian, _glowMagenta);
        }

        private void BuildNeonCloudLogo(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Transform t = go.transform;
            Sph(t, "CloudCore", new Vector3(0f, 0.04f, 0f), new Vector3(0.42f, 0.26f, 0.10f), _glowCyan);
            Sph(t, "CloudL", new Vector3(-0.22f, -0.02f, 0f), new Vector3(0.30f, 0.22f, 0.10f), _glowMagenta);
            Sph(t, "CloudR", new Vector3(0.22f, -0.02f, 0f), new Vector3(0.30f, 0.22f, 0.10f), _glowMagenta);
            Box(t, "CloudBase", new Vector3(0f, -0.09f, 0.01f), new Vector3(0.56f, 0.05f, 0.04f), _glowCyan);
        }

        private void BuildBarStool(Transform parent, string name, Vector3 floorPos, Material metalMat, Material cushionMat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos;
            Transform t = go.transform;
            Cyl(t, "Base", new Vector3(0f, 0.02f, 0f), new Vector3(0.32f, 0.02f, 0.32f), metalMat);
            Cyl(t, "Stem", new Vector3(0f, 0.31f, 0f), new Vector3(0.05f, 0.28f, 0.05f), metalMat);
            Cyl(t, "FootRing", new Vector3(0f, 0.22f, 0f), new Vector3(0.24f, 0.018f, 0.24f), metalMat);
            Cyl(t, "Seat", new Vector3(0f, 0.62f, 0f), new Vector3(0.34f, 0.045f, 0.34f), cushionMat);
        }

        // ------------------------------------------------------------------ 4. CHOP SHOP GARAGE BAY (PARTS)

        private void BuildChopShopBay()
        {
            // Centered around SchemeStation_Chop at (97.00, 0.75, 19.60), open front facing south (+Z)
            GameObject group = new GameObject("Dressing_ChopShop");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float cx = 97.00f;
            const float floorY = 0.02f;
            const float deckTopY = floorY + 0.06f;
            const float backZ = 17.95f;

            // Grounded industrial dark-steel garage deck + hazard front floor strip
            Box(root, "Chop_Deck", new Vector3(cx, floorY + 0.03f, 19.50f), new Vector3(3.52f, 0.06f, 3.12f), _steelDark);
            BuildHazardStrip(root, "Chop_FloorHazard", new Vector3(cx, deckTopY + 0.005f, 21.00f), 3.44f, 0.12f, 12);

            // Corrugated dark-steel back wall (solid collider) with vertical steel corrugation ribs
            GameObject backWall = Box(root, "Chop_BackWall", new Vector3(cx, deckTopY + 1.50f, backZ), new Vector3(3.52f, 3.00f, 0.14f), _steelDark);
            backWall.AddComponent<BoxCollider>();
            for (int rib = 0; rib < 11; rib++)
            {
                float rx = cx - 1.60f + rib * 0.32f;
                Box(root, "Chop_CorrugRib_" + rib, new Vector3(rx, deckTopY + 1.50f, backZ + 0.085f), new Vector3(0.06f, 2.94f, 0.04f), _obsidian);
            }

            // Heavy steel garage framing columns & canopy
            Box(root, "Chop_PostL", new Vector3(cx - 1.68f, deckTopY + 1.50f, 20.94f), new Vector3(0.14f, 3.00f, 0.14f), _steelDark);
            Box(root, "Chop_PostR", new Vector3(cx + 1.68f, deckTopY + 1.50f, 20.94f), new Vector3(0.14f, 3.00f, 0.14f), _steelDark);
            Box(root, "Chop_Canopy", new Vector3(cx, deckTopY + 2.98f, 19.50f), new Vector3(3.68f, 0.16f, 3.22f), _steelDark);
            BuildHazardStrip(root, "Chop_CanopyHazard", new Vector3(cx, deckTopY + 2.86f, 21.12f), 3.60f, 0.10f, 14, true);

            // Overhead safety-yellow I-beam with chain hoist trolley (clear above head height)
            Box(root, "Chop_IBeamWeb", new Vector3(cx, deckTopY + 2.66f, 19.35f), new Vector3(3.46f, 0.18f, 0.06f), _hazardYellow);
            Box(root, "Chop_IBeamTop", new Vector3(cx, deckTopY + 2.75f, 19.35f), new Vector3(3.46f, 0.04f, 0.16f), _hazardYellow);
            Box(root, "Chop_IBeamBot", new Vector3(cx, deckTopY + 2.57f, 19.35f), new Vector3(3.46f, 0.04f, 0.16f), _hazardYellow);
            Box(root, "Chop_HoistTrolley", new Vector3(cx + 0.15f, deckTopY + 2.52f, 19.35f), new Vector3(0.32f, 0.14f, 0.24f), _obsidian);
            Cyl(root, "Chop_HoistChain", new Vector3(cx + 0.15f, deckTopY + 2.30f, 19.35f), new Vector3(0.035f, 0.18f, 0.035f), _chrome);
            Box(root, "Chop_HoistHook", new Vector3(cx + 0.15f, deckTopY + 2.10f, 19.35f), new Vector3(0.10f, 0.12f, 0.06f), _hazardYellow);

            // Twin bright halogen shop work lamps + amber hazard neon header
            for (int l = -1; l <= 1; l += 2)
            {
                float lx = cx + l * 0.92f;
                Box(root, "Chop_HalogenHood_" + (l + 1), new Vector3(lx, deckTopY + 2.84f, 19.85f), new Vector3(0.76f, 0.07f, 0.24f), _steelDark);
                Box(root, "Chop_HalogenTube_" + (l + 1), new Vector3(lx, deckTopY + 2.79f, 19.85f), new Vector3(0.68f, 0.03f, 0.14f), _glowLabWhite);
            }
            BuildNeonPlaque(root, "Chop_NeonHeader", new Vector3(cx, deckTopY + 3.34f, 21.02f), Quaternion.Euler(0f, 180f, 0f), 2.50f, 0.52f, _glowAmberBeacon, _glowRed);
            AddPointLight(root, "Chop_HalogenLight", new Vector3(cx, deckTopY + 2.60f, 19.60f), new Color(1f, 0.88f, 0.62f), 2.9f, 8.2f);
            AddPointLight(root, "Chop_AmberAccent", new Vector3(cx, deckTopY + 2.15f, 18.65f), new Color(1f, 0.56f, 0.18f), 1.6f, 5.4f);

            // Workbench pegboard on back wall stocked with chrome wrenches, bars & circular saw blade
            Box(root, "Chop_PegboardFrame", new Vector3(cx, deckTopY + 1.78f, backZ + 0.13f), new Vector3(2.26f, 0.94f, 0.04f), _obsidian);
            Box(root, "Chop_PegboardFace", new Vector3(cx, deckTopY + 1.78f, backZ + 0.155f), new Vector3(2.14f, 0.84f, 0.02f), _steelDark);
            for (int w = 0; w < 6; w++)
            {
                float wx = cx - 0.88f + w * 0.22f;
                float wh = 0.22f + (w % 3) * 0.08f;
                Box(root, "Chop_Wrench_" + w, new Vector3(wx, deckTopY + 1.82f, backZ + 0.18f), new Vector3(0.038f, wh, 0.02f), _chrome);
                Cyl(root, "Chop_WrenchHead_" + w, new Vector3(wx, deckTopY + 1.82f + wh * 0.5f, backZ + 0.18f), new Vector3(0.075f, 0.015f, 0.075f), _chrome, Quaternion.Euler(90f, 0f, 0f));
            }
            Cyl(root, "Chop_SawBlade", new Vector3(cx + 0.68f, deckTopY + 1.82f, backZ + 0.18f), new Vector3(0.32f, 0.015f, 0.32f), _chrome, Quaternion.Euler(90f, 0f, 0f));
            Box(root, "Chop_Crowbar", new Vector3(cx + 0.38f, deckTopY + 1.76f, backZ + 0.18f), new Vector3(0.04f, 0.52f, 0.025f), _crimson, Quaternion.Euler(0f, 0f, -12f));

            // Red rolling mechanic tool chest on 4 casters grounded flush on deckTopY
            BuildToolChest(root, "Chop_ToolChest", new Vector3(cx - 1.12f, deckTopY, backZ + 0.42f));

            // Stacked rubber tires with chrome hub rims grounded flush on deckTopY
            for (int t = 0; t < 3; t++)
            {
                float ty = deckTopY + 0.11f + t * 0.22f;
                Cyl(root, "Chop_Tire_" + t, new Vector3(cx + 1.18f, ty, backZ + 0.46f), new Vector3(0.64f, 0.11f, 0.64f), _rubberDark);
                Cyl(root, "Chop_Rim_" + t, new Vector3(cx + 1.18f, ty + 0.005f, backZ + 0.46f), new Vector3(0.34f, 0.112f, 0.34f), _chrome);
            }

            // Two heavy steel oil drums grounded flush on deckTopY along the flanks
            BuildOilDrum(root, "Chop_OilDrumL", new Vector3(cx - 1.38f, deckTopY, 19.16f), _drumRust);
            BuildOilDrum(root, "Chop_OilDrumR", new Vector3(cx + 1.38f, deckTopY, 19.16f), _drumBlue);

            // Dedicated Chop Shop Parts Fence + Torch & Strip Bench (flush on deckTopY)
            BuildSchemeStoreCounter(root, "Chop_StoreCounter", new Vector3(cx - 0.92f, deckTopY, 20.15f), "Chop Shop Parts Fence", "parts", "ashford_chop_shop", _crimson, _glowGold);
            BuildSchemeProcessBench(root, "Chop_ProcessBench", new Vector3(cx + 0.92f, deckTopY, 20.15f), "Torch & Strip Bench", "parts", _obsidian, _glowGold);
        }

        private void BuildToolChest(Transform parent, string name, Vector3 floorPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos;
            Transform t = go.transform;

            // 4 rubber casters grounded at y = 0..0.08
            float[] cx = { -0.38f, 0.38f };
            float[] cz = { -0.18f, 0.18f };
            for (int ix = 0; ix < 2; ix++)
                for (int iz = 0; iz < 2; iz++)
                    Cyl(t, "Caster_" + ix + "_" + iz, new Vector3(cx[ix], 0.04f, cz[iz]), new Vector3(0.08f, 0.04f, 0.08f), _rubberDark);

            Box(t, "Body", new Vector3(0f, 0.56f, 0f), new Vector3(0.96f, 0.96f, 0.50f), _crimson);
            Box(t, "TopMat", new Vector3(0f, 1.055f, 0f), new Vector3(0.94f, 0.03f, 0.48f), _rubberDark);
            for (int d = 0; d < 5; d++)
            {
                float dy = 0.22f + d * 0.17f;
                Box(t, "DrawerPull_" + d, new Vector3(0f, dy, 0.26f), new Vector3(0.76f, 0.03f, 0.025f), _chrome);
            }
        }

        private void BuildOilDrum(Transform parent, string name, Vector3 floorPos, Material bodyMat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos;
            Transform t = go.transform;
            Cyl(t, "Body", new Vector3(0f, 0.42f, 0f), new Vector3(0.46f, 0.42f, 0.46f), bodyMat);
            Cyl(t, "BandA", new Vector3(0f, 0.26f, 0f), new Vector3(0.48f, 0.02f, 0.48f), _obsidian);
            Cyl(t, "BandB", new Vector3(0f, 0.58f, 0f), new Vector3(0.48f, 0.02f, 0.48f), _obsidian);
            Cyl(t, "Rim", new Vector3(0f, 0.845f, 0f), new Vector3(0.47f, 0.015f, 0.47f), _steelDark);
        }

        // ------------------------------------------------------------------ 5. SHROOM CELLAR BOOTH (CAPS)

        private void BuildShroomCellarBooth()
        {
            // Underground mycology cellar around x 35.0, z 52.35, open front facing south (-Z)
            GameObject group = new GameObject("Dressing_ShroomCellar");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float cx = 35.00f;
            const float floorY = 0.02f;
            const float deckTopY = floorY + 0.06f;
            const float backZ = 53.80f;

            // Grounded stone & dark-timber cellar floor deck
            Box(root, "Shroom_Deck", new Vector3(cx, floorY + 0.03f, 52.35f), new Vector3(3.48f, 0.06f, 3.06f), _stoneCellar);
            Box(root, "Shroom_DeckTrim", new Vector3(cx, deckTopY + 0.008f, 50.86f), new Vector3(3.44f, 0.016f, 0.08f), _woodDark);

            // Stone cellar back wall (solid collider) framed by dark timber posts & lintel beams
            GameObject backWall = Box(root, "Shroom_BackWall", new Vector3(cx, deckTopY + 1.46f, backZ), new Vector3(3.48f, 2.92f, 0.14f), _stoneCellar);
            backWall.AddComponent<BoxCollider>();
            Box(root, "Shroom_TimberPostBL", new Vector3(cx - 1.66f, deckTopY + 1.46f, backZ - 0.10f), new Vector3(0.16f, 2.92f, 0.16f), _woodDark);
            Box(root, "Shroom_TimberPostBR", new Vector3(cx + 1.66f, deckTopY + 1.46f, backZ - 0.10f), new Vector3(0.16f, 2.92f, 0.16f), _woodDark);
            Box(root, "Shroom_TimberPostFL", new Vector3(cx - 1.66f, deckTopY + 1.46f, 50.90f), new Vector3(0.16f, 2.92f, 0.16f), _woodDark);
            Box(root, "Shroom_TimberPostFR", new Vector3(cx + 1.66f, deckTopY + 1.46f, 50.90f), new Vector3(0.16f, 2.92f, 0.16f), _woodDark);
            Box(root, "Shroom_Canopy", new Vector3(cx, deckTopY + 2.92f, 52.35f), new Vector3(3.62f, 0.16f, 3.12f), _woodDark);
            Box(root, "Shroom_SporeRim", new Vector3(cx, deckTopY + 2.82f, 50.80f), new Vector3(3.48f, 0.05f, 0.04f), _glowCyan);

            // Overhead copper humidity / misting pipe manifold
            Cyl(root, "Shroom_PipeTop", new Vector3(cx, deckTopY + 2.58f, backZ - 0.26f), new Vector3(0.055f, 1.56f, 0.055f), _copperPipe, Quaternion.Euler(0f, 0f, 90f));
            Cyl(root, "Shroom_PipeDropL", new Vector3(cx - 1.54f, deckTopY + 1.30f, backZ - 0.26f), new Vector3(0.05f, 1.30f, 0.05f), _copperPipe);
            Cyl(root, "Shroom_PipeDropR", new Vector3(cx + 1.54f, deckTopY + 1.30f, backZ - 0.26f), new Vector3(0.05f, 1.30f, 0.05f), _copperPipe);
            for (int n = 0; n < 5; n++)
            {
                float nx = cx - 1.10f + n * 0.55f;
                Cyl(root, "Shroom_Nozzle_" + n, new Vector3(nx, deckTopY + 2.52f, backZ - 0.26f), new Vector3(0.03f, 0.05f, 0.03f), _chrome);
            }

            // Twin grounded 3-tier steel misting racks with glowing bioluminescent mushroom fruiting tubs
            BuildShroomMistingRack(root, "Shroom_RackL", new Vector3(cx - 0.94f, deckTopY, backZ - 0.36f), true);
            BuildShroomMistingRack(root, "Shroom_RackR", new Vector3(cx + 0.94f, deckTopY, backZ - 0.36f), false);

            // Center glass inoculation jar shelf between the racks
            Box(root, "Shroom_JarShelf", new Vector3(cx, deckTopY + 1.24f, backZ - 0.24f), new Vector3(0.86f, 0.045f, 0.28f), _glassShelf);
            Box(root, "Shroom_JarShelfLED", new Vector3(cx, deckTopY + 1.205f, backZ - 0.18f), new Vector3(0.78f, 0.02f, 0.03f), _glowCyan);
            for (int j = 0; j < 4; j++)
            {
                float jx = cx - 0.30f + j * 0.20f;
                Cyl(root, "InocJar_" + j, new Vector3(jx, deckTopY + 1.36f, backZ - 0.24f), new Vector3(0.11f, 0.10f, 0.11f), _glassShelf);
                Sph(root, "InocSpore_" + j, new Vector3(jx, deckTopY + 1.35f, backZ - 0.24f), new Vector3(0.08f, 0.10f, 0.08f), (j % 2 == 0) ? _glowCyan : _glowViolet);
                Cyl(root, "InocLid_" + j, new Vector3(jx, deckTopY + 1.47f, backZ - 0.24f), new Vector3(0.10f, 0.018f, 0.10f), _chrome);
            }

            // Neon spore emblem on center back wall + overhead "SHROOM CELLAR" neon header sign
            BuildNeonSporeEmblem(root, "Shroom_SporeEmblem", new Vector3(cx, deckTopY + 2.02f, backZ - 0.12f));
            BuildNeonPlaque(root, "Shroom_NeonHeader", new Vector3(cx, deckTopY + 3.28f, 50.84f), Quaternion.identity, 2.40f, 0.50f, _glowViolet, _glowCyan);

            AddPointLight(root, "Shroom_BioLightA", new Vector3(cx - 0.62f, deckTopY + 2.38f, 52.20f), new Color(0.22f, 0.94f, 0.88f), 2.6f, 7.6f);
            AddPointLight(root, "Shroom_BioLightB", new Vector3(cx + 0.62f, deckTopY + 2.38f, 52.20f), new Color(0.72f, 0.34f, 1f), 2.4f, 7.4f);

            // Dedicated Shroom Cellar Counter & Fruiting Bench (rotated 180 to face south -Z approach)
            BuildSchemeStoreCounter(root, "Shroom_StoreCounter", new Vector3(cx - 0.92f, deckTopY, 51.65f), "Shroom Cellar Counter", "caps", "ashford_shroom_cellar", _woodDark, _glowCyan, 180f);
            BuildSchemeProcessBench(root, "Shroom_ProcessBench", new Vector3(cx + 0.92f, deckTopY, 51.65f), "Mycology Fruiting Bench", "caps", _obsidian, _glowViolet, 180f);
        }

        private void BuildShroomMistingRack(Transform parent, string name, Vector3 floorPos, bool cyanFirst)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos;
            Transform t = go.transform;

            // 4 vertical steel uprights grounded at y = 0..2.10
            float[] ux = { -0.44f, 0.44f };
            float[] uz = { -0.18f, 0.18f };
            for (int ix = 0; ix < 2; ix++)
                for (int iz = 0; iz < 2; iz++)
                    Cyl(t, "Post_" + ix + "_" + iz, new Vector3(ux[ix], 1.05f, uz[iz]), new Vector3(0.032f, 1.05f, 0.032f), _steelBrushed);

            // 3 tiers with bioluminescent mushroom fruiting tubs
            float[] tierY = { 0.44f, 1.08f, 1.72f };
            for (int r = 0; r < tierY.Length; r++)
            {
                float sy = tierY[r];
                Box(t, "Shelf_" + r, new Vector3(0f, sy, 0f), new Vector3(0.92f, 0.035f, 0.40f), _steelDark);
                Box(t, "Tub_" + r, new Vector3(0f, sy + 0.10f, 0f), new Vector3(0.80f, 0.16f, 0.32f), _glassShelf);
                Box(t, "Substrate_" + r, new Vector3(0f, sy + 0.06f, 0f), new Vector3(0.74f, 0.06f, 0.26f), _soilDark);

                Material capMat = ((r % 2 == 0) == cyanFirst) ? _glowCyan : _glowViolet;
                for (int m = 0; m < 4; m++)
                {
                    float mx = -0.26f + m * 0.17f;
                    float mh = 0.08f + (m % 2) * 0.04f;
                    Cyl(t, "Stem_" + r + "_" + m, new Vector3(mx, sy + 0.12f + mh * 0.5f, 0f), new Vector3(0.03f, mh * 0.5f, 0.03f), _cream);
                    Sph(t, "Cap_" + r + "_" + m, new Vector3(mx, sy + 0.14f + mh, 0f), new Vector3(0.11f, 0.065f, 0.11f), capMat);
                }
            }
        }

        private void BuildNeonSporeEmblem(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Transform t = go.transform;
            Cyl(t, "EmblemStem", new Vector3(0f, -0.10f, 0f), new Vector3(0.08f, 0.14f, 0.06f), _glowCyan);
            Sph(t, "EmblemCap", new Vector3(0f, 0.08f, 0f), new Vector3(0.46f, 0.24f, 0.08f), _glowViolet);
            Sph(t, "EmblemSpotL", new Vector3(-0.12f, 0.12f, -0.04f), new Vector3(0.07f, 0.07f, 0.04f), _glowCyan);
            Sph(t, "EmblemSpotR", new Vector3(0.12f, 0.11f, -0.04f), new Vector3(0.06f, 0.06f, 0.04f), _glowCyan);
        }

        // ------------------------------------------------------------------ 6. KITCHEN ELIXIR LAB BOOTH (ELIXIR)

        private void BuildKitchenLabBooth()
        {
            // Stainless chemistry lab around x 101.8, z 19.5, open front facing south (+Z)
            GameObject group = new GameObject("Dressing_KitchenLab");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float cx = 101.80f;
            const float floorY = 0.02f;
            const float deckTopY = floorY + 0.06f;
            const float backZ = 18.00f;

            // Grounded clinical lab deck with yellow-black hazard floor trim along front edge
            Box(root, "Lab_Deck", new Vector3(cx, floorY + 0.03f, 19.50f), new Vector3(3.48f, 0.06f, 3.10f), _obsidian);
            BuildHazardStrip(root, "Lab_FloorHazard", new Vector3(cx, deckTopY + 0.005f, 20.99f), 3.40f, 0.12f, 12);

            // Brushed stainless-steel back wall (solid collider) + industrial steel corner posts
            GameObject backWall = Box(root, "Lab_BackWall", new Vector3(cx, deckTopY + 1.50f, backZ), new Vector3(3.48f, 3.00f, 0.14f), _steelBrushed);
            backWall.AddComponent<BoxCollider>();
            Box(root, "Lab_WallSeamA", new Vector3(cx, deckTopY + 1.00f, backZ + 0.08f), new Vector3(3.44f, 0.03f, 0.02f), _steelDark);
            Box(root, "Lab_WallSeamB", new Vector3(cx, deckTopY + 2.00f, backZ + 0.08f), new Vector3(3.44f, 0.03f, 0.02f), _steelDark);
            Cyl(root, "Lab_PostL", new Vector3(cx - 1.66f, deckTopY + 1.50f, 20.92f), new Vector3(0.09f, 1.50f, 0.09f), _steelBrushed);
            Cyl(root, "Lab_PostR", new Vector3(cx + 1.66f, deckTopY + 1.50f, 20.92f), new Vector3(0.09f, 1.50f, 0.09f), _steelBrushed);

            // Brushed stainless-steel fume hood canopy + twin cylindrical exhaust vent ducts
            Box(root, "Lab_FumeHoodTop", new Vector3(cx, deckTopY + 2.94f, 19.50f), new Vector3(3.62f, 0.20f, 3.18f), _steelBrushed);
            Box(root, "Lab_FumeHoodSlant", new Vector3(cx, deckTopY + 2.74f, backZ + 0.62f), new Vector3(3.38f, 0.26f, 0.96f), _steelBrushed);
            Box(root, "Lab_FumeSash", new Vector3(cx, deckTopY + 2.58f, backZ + 1.08f), new Vector3(3.32f, 0.14f, 0.03f), _glassShelf);
            Cyl(root, "Lab_VentDuctL", new Vector3(cx - 0.88f, deckTopY + 3.42f, backZ + 0.56f), new Vector3(0.32f, 0.42f, 0.32f), _chrome);
            Cyl(root, "Lab_VentDuctR", new Vector3(cx + 0.88f, deckTopY + 3.42f, backZ + 0.56f), new Vector3(0.32f, 0.42f, 0.32f), _chrome);
            Box(root, "Lab_NeonTrim", new Vector3(cx, deckTopY + 2.82f, 21.10f), new Vector3(3.52f, 0.05f, 0.04f), _glowCyan);

            // Clinical blue-white lab light tubes inside fume hood + warm amber reaction glow
            Box(root, "Lab_TubeL", new Vector3(cx - 0.78f, deckTopY + 2.60f, backZ + 0.62f), new Vector3(1.24f, 0.04f, 0.08f), _glowLabWhite);
            Box(root, "Lab_TubeR", new Vector3(cx + 0.78f, deckTopY + 2.60f, backZ + 0.62f), new Vector3(1.24f, 0.04f, 0.08f), _glowLabWhite);
            BuildNeonPlaque(root, "Lab_NeonHeader", new Vector3(cx, deckTopY + 3.32f, 21.02f), Quaternion.Euler(0f, 180f, 0f), 2.45f, 0.50f, _glowCyan, _glowWarm);

            AddPointLight(root, "Lab_ClinicalLight", new Vector3(cx - 0.45f, deckTopY + 2.50f, 19.65f), new Color(0.76f, 0.94f, 1f), 2.7f, 7.8f);
            AddPointLight(root, "Lab_AmberGlow", new Vector3(cx + 0.55f, deckTopY + 2.15f, 18.75f), new Color(1f, 0.74f, 0.30f), 1.9f, 6.2f);

            // Grounded 2-tier stainless chemistry rack with glowing cobalt/gold boiling flasks & condenser coils
            for (int px = -1; px <= 1; px += 2)
            {
                Cyl(root, "Lab_RackPostF_" + (px + 1), new Vector3(cx + px * 1.40f, deckTopY + 1.05f, backZ + 0.46f), new Vector3(0.035f, 1.05f, 0.035f), _chrome);
                Cyl(root, "Lab_RackPostB_" + (px + 1), new Vector3(cx + px * 1.40f, deckTopY + 1.05f, backZ + 0.14f), new Vector3(0.035f, 1.05f, 0.035f), _chrome);
            }
            Box(root, "Lab_ShelfLow", new Vector3(cx, deckTopY + 0.94f, backZ + 0.30f), new Vector3(2.88f, 0.05f, 0.38f), _steelBrushed);
            Box(root, "Lab_ShelfHigh", new Vector3(cx, deckTopY + 1.62f, backZ + 0.30f), new Vector3(2.88f, 0.05f, 0.34f), _glassShelf);
            Box(root, "Lab_ShelfLED", new Vector3(cx, deckTopY + 1.585f, backZ + 0.24f), new Vector3(2.76f, 0.02f, 0.03f), _glowCyan);

            // 6 Glowing cobalt & gold boiling flasks + condenser coil tubes connecting upper & lower tiers
            for (int f = 0; f < 6; f++)
            {
                float fx = cx - 1.10f + f * 0.44f;
                Material liquidMat = (f % 2 == 0) ? _glowCyan : _glowGold;
                // Upper boiling flask
                Sph(root, "LabFlaskHi_" + f, new Vector3(fx, deckTopY + 1.75f, backZ + 0.30f), new Vector3(0.18f, 0.18f, 0.18f), liquidMat);
                Cyl(root, "LabNeckHi_" + f, new Vector3(fx, deckTopY + 1.89f, backZ + 0.30f), new Vector3(0.05f, 0.08f, 0.05f), _glassShelf);
                // Lower reaction beaker
                Cyl(root, "LabBeakerLo_" + f, new Vector3(fx, deckTopY + 1.08f, backZ + 0.30f), new Vector3(0.12f, 0.11f, 0.12f), _glassShelf);
                Cyl(root, "LabLiquidLo_" + f, new Vector3(fx, deckTopY + 1.05f, backZ + 0.30f), new Vector3(0.095f, 0.07f, 0.095f), (f % 2 == 0) ? _glowGold : _glowCyan);
                // Condenser coil pipe linking pairs
                if (f % 2 == 0)
                {
                    Cyl(root, "LabCoilPipe_" + f, new Vector3(fx + 0.22f, deckTopY + 1.98f, backZ + 0.30f), new Vector3(0.028f, 0.24f, 0.028f), _copperPipe, Quaternion.Euler(0f, 0f, 90f));
                    Cyl(root, "LabCondenser_" + f, new Vector3(fx + 0.22f, deckTopY + 1.38f, backZ + 0.36f), new Vector3(0.07f, 0.24f, 0.07f), _glassShelf);
                    Cyl(root, "LabCoilCore_" + f, new Vector3(fx + 0.22f, deckTopY + 1.38f, backZ + 0.36f), new Vector3(0.03f, 0.22f, 0.03f), _copperPipe);
                }
            }

            // Dedicated Kitchen Lab Reagent Counter + Elixir Distill & Boil Bench (flush on deckTopY)
            BuildSchemeStoreCounter(root, "Lab_StoreCounter", new Vector3(cx - 0.90f, deckTopY, 20.15f), "Kitchen Lab Reagent Counter", "elixir", "ashford_kitchen_lab", _obsidian, _glowCyan);
            BuildSchemeProcessBench(root, "Lab_ProcessBench", new Vector3(cx + 0.90f, deckTopY, 20.15f), "Elixir Distill & Boil Bench", "elixir", _chrome, _glowGold);
        }

        // ------------------------------------------------------------------ 7. BRICK PRESS ROOM BOOTH (BLOCKS)

        private void BuildPressRoomBooth()
        {
            // Heavy industrial warehouse vault around x 106.6, z 19.5, open front facing south (+Z)
            GameObject group = new GameObject("Dressing_PressRoom");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float cx = 106.60f;
            const float floorY = 0.02f;
            const float deckTopY = floorY + 0.06f;
            const float backZ = 18.00f;

            // Reinforced dark-steel warehouse deck + hazard front floor strip
            Box(root, "Press_Deck", new Vector3(cx, floorY + 0.03f, 19.50f), new Vector3(3.48f, 0.06f, 3.10f), _steelDark);
            BuildHazardStrip(root, "Press_FloorHazard", new Vector3(cx, deckTopY + 0.005f, 20.99f), 3.40f, 0.12f, 12);

            // Reinforced dark-steel vault back wall (solid collider) with heavy vertical ribs & corner columns
            GameObject backWall = Box(root, "Press_BackWall", new Vector3(cx, deckTopY + 1.50f, backZ), new Vector3(3.48f, 3.00f, 0.14f), _steelDark);
            backWall.AddComponent<BoxCollider>();
            for (int r = -1; r <= 1; r++)
            {
                Box(root, "Press_SteelRib_" + (r + 1), new Vector3(cx + r * 1.48f, deckTopY + 1.50f, backZ + 0.09f), new Vector3(0.14f, 2.96f, 0.08f), _obsidian);
            }
            Box(root, "Press_VaultPostL", new Vector3(cx - 1.66f, deckTopY + 1.50f, 20.92f), new Vector3(0.16f, 3.00f, 0.16f), _obsidian);
            Box(root, "Press_VaultPostR", new Vector3(cx + 1.66f, deckTopY + 1.50f, 20.92f), new Vector3(0.16f, 3.00f, 0.16f), _obsidian);
            Box(root, "Press_Canopy", new Vector3(cx, deckTopY + 2.96f, 19.50f), new Vector3(3.64f, 0.18f, 3.18f), _obsidian);
            BuildHazardStrip(root, "Press_CanopyHazard", new Vector3(cx, deckTopY + 2.84f, 21.10f), 3.56f, 0.10f, 14, true);

            // Twin amber warning beacons mounted on front canopy corners + neon header
            for (int b = -1; b <= 1; b += 2)
            {
                float bx = cx + b * 1.52f;
                Cyl(root, "Press_BeaconBase_" + (b + 1), new Vector3(bx, deckTopY + 3.09f, 20.98f), new Vector3(0.16f, 0.04f, 0.16f), _obsidian);
                Cyl(root, "Press_BeaconDome_" + (b + 1), new Vector3(bx, deckTopY + 3.19f, 20.98f), new Vector3(0.13f, 0.08f, 0.13f), _glowAmberBeacon);
            }
            BuildNeonPlaque(root, "Press_NeonHeader", new Vector3(cx, deckTopY + 3.34f, 21.02f), Quaternion.Euler(0f, 180f, 0f), 2.45f, 0.50f, _glowAmberBeacon, _glowWarm);

            AddPointLight(root, "Press_LightAmber", new Vector3(cx, deckTopY + 2.55f, 19.55f), new Color(1f, 0.72f, 0.28f), 2.8f, 8.0f);
            AddPointLight(root, "Press_BeaconGlow", new Vector3(cx, deckTopY + 3.20f, 21.10f), new Color(1f, 0.54f, 0.10f), 1.8f, 5.8f);

            // Towering hydraulic press gantry centered at back wall with yellow/black hazard crosshead
            BuildHydraulicPressGantry(root, "Press_HydraulicGantry", new Vector3(cx, deckTopY, backZ + 0.44f));

            // Stacked wooden pallet of wrapped white wholesale bricks grounded flush on deckTopY (left flank)
            BuildBrickPallet(root, "Press_PalletL", new Vector3(cx - 1.14f, deckTopY, backZ + 0.48f));

            // Heavy 3-tier industrial steel shelving unit grounded flush on deckTopY (right flank)
            BuildIndustrialBrickShelf(root, "Press_SteelShelfR", new Vector3(cx + 1.18f, deckTopY, backZ + 0.46f));

            // Dedicated Press Room Wholesale Counter + Hydraulic Brick Press Bench (flush on deckTopY)
            BuildSchemeStoreCounter(root, "Press_StoreCounter", new Vector3(cx - 0.90f, deckTopY, 20.15f), "Press Room Wholesale Counter", "blocks", "ashford_press_room", _woodDark, _glowGold);
            BuildSchemeProcessBench(root, "Press_ProcessBench", new Vector3(cx + 0.90f, deckTopY, 20.15f), "Hydraulic Brick Press Bench", "blocks", _obsidian, _glowWarm);
        }

        private void BuildHydraulicPressGantry(Transform parent, string name, Vector3 floorPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos;
            Transform t = go.transform;

            // Grounded anvil base plate + twin vertical steel gantry columns
            Box(t, "AnvilBase", new Vector3(0f, 0.18f, 0f), new Vector3(1.12f, 0.36f, 0.56f), _obsidian);
            Box(t, "AnvilBed", new Vector3(0f, 0.40f, 0f), new Vector3(0.96f, 0.08f, 0.48f), _steelBrushed);
            Box(t, "ColumnL", new Vector3(-0.48f, 1.24f, 0f), new Vector3(0.14f, 2.48f, 0.22f), _steelDark);
            Box(t, "ColumnR", new Vector3(0.48f, 1.24f, 0f), new Vector3(0.14f, 2.48f, 0.22f), _steelDark);

            // Massive top crosshead beam with yellow/black hazard stripe bar
            Box(t, "Crosshead", new Vector3(0f, 2.42f, 0f), new Vector3(1.24f, 0.28f, 0.34f), _obsidian);
            BuildHazardStrip(t, "CrossheadHazard", new Vector3(0f, 2.42f, 0.18f), 1.18f, 0.12f, 6, true);

            // Hydraulic cylinder, chrome piston ram, steel press platen & pressed brick
            Cyl(t, "HydroCylinder", new Vector3(0f, 1.98f, 0f), new Vector3(0.28f, 0.34f, 0.28f), _steelDark);
            Cyl(t, "HydroPiston", new Vector3(0f, 1.44f, 0f), new Vector3(0.14f, 0.36f, 0.14f), _chrome);
            Box(t, "PressPlaten", new Vector3(0f, 1.04f, 0f), new Vector3(0.76f, 0.10f, 0.40f), _hazardYellow);
            Box(t, "PressedBrick", new Vector3(0f, 0.54f, 0f), new Vector3(0.44f, 0.18f, 0.30f), _brickWrap);
            Box(t, "PressGauge", new Vector3(0.48f, 1.68f, 0.13f), new Vector3(0.14f, 0.14f, 0.04f), _glowAmberBeacon);
        }

        private void BuildBrickPallet(Transform parent, string name, Vector3 floorPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos;
            Transform t = go.transform;

            // Grounded wooden pallet runners & deck slats (y = 0..0.14)
            Box(t, "RunnerL", new Vector3(-0.34f, 0.05f, 0f), new Vector3(0.10f, 0.10f, 0.56f), _woodWarm);
            Box(t, "RunnerC", new Vector3(0f, 0.05f, 0f), new Vector3(0.10f, 0.10f, 0.56f), _woodWarm);
            Box(t, "RunnerR", new Vector3(0.34f, 0.05f, 0f), new Vector3(0.10f, 0.10f, 0.56f), _woodWarm);
            Box(t, "Deck", new Vector3(0f, 0.12f, 0f), new Vector3(0.86f, 0.04f, 0.60f), _woodWarm);

            // 3 stacked layers of wrapped white wholesale bricks
            for (int layer = 0; layer < 3; layer++)
            {
                float by = 0.22f + layer * 0.17f;
                for (int c = 0; c < 2; c++)
                {
                    float bx = -0.20f + c * 0.40f;
                    Box(t, "Brick_" + layer + "_" + c, new Vector3(bx, by, 0f), new Vector3(0.36f, 0.15f, 0.44f), _brickWrap);
                    Box(t, "Strap_" + layer + "_" + c, new Vector3(bx, by, 0f), new Vector3(0.37f, 0.025f, 0.45f), _obsidian);
                }
            }
        }

        private void BuildIndustrialBrickShelf(Transform parent, string name, Vector3 floorPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos;
            Transform t = go.transform;

            float[] ux = { -0.38f, 0.38f };
            float[] uz = { -0.20f, 0.20f };
            for (int ix = 0; ix < 2; ix++)
                for (int iz = 0; iz < 2; iz++)
                    Box(t, "Post_" + ix + "_" + iz, new Vector3(ux[ix], 1.05f, uz[iz]), new Vector3(0.045f, 2.10f, 0.045f), _steelDark);

            float[] shelfY = { 0.42f, 1.08f, 1.74f };
            for (int r = 0; r < shelfY.Length; r++)
            {
                float sy = shelfY[r];
                Box(t, "Board_" + r, new Vector3(0f, sy, 0f), new Vector3(0.82f, 0.04f, 0.44f), _steelBrushed);
                Box(t, "StockA_" + r, new Vector3(-0.18f, sy + 0.10f, 0f), new Vector3(0.30f, 0.15f, 0.28f), _brickWrap);
                Box(t, "StockB_" + r, new Vector3(0.18f, sy + 0.10f, 0f), new Vector3(0.30f, 0.15f, 0.28f), (r == 2) ? _drumBlue : _brickWrap);
            }
        }

        // ------------------------------------------------------------------ Interactive Store & Process Stations

        private void BuildSchemeStoreCounter(Transform parent, string name, Vector3 floorPos, string shopTitle, string productId, string siteId, Material bodyMat, Material accentGlow, float yaw = 0f)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos;
            if (Mathf.Abs(yaw) > 0.01f) go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.layer = 8; // Interactable layer

            Box(go.transform, "Plinth", new Vector3(0f, 0.04f, 0f), new Vector3(1.08f, 0.08f, 0.58f), _obsidian);
            Box(go.transform, "Desk", new Vector3(0f, 0.50f, 0f), new Vector3(1.05f, 0.92f, 0.56f), bodyMat);
            Box(go.transform, "Top", new Vector3(0f, 0.99f, 0f), new Vector3(1.12f, 0.06f, 0.62f), _chrome);
            Box(go.transform, "GlowStrip", new Vector3(0f, 0.86f, 0.29f), new Vector3(0.96f, 0.05f, 0.03f), accentGlow);
            Box(go.transform, "Register", new Vector3(0.22f, 1.13f, 0f), new Vector3(0.32f, 0.22f, 0.26f), _obsidian);
            Box(go.transform, "Screen", new Vector3(0.22f, 1.15f, 0.135f), new Vector3(0.24f, 0.12f, 0.02f), accentGlow);

            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.58f, 0f);
            col.size = new Vector3(1.16f, 1.16f, 0.68f);

            SchemeStoreCounterInteractable store = go.AddComponent<SchemeStoreCounterInteractable>();
            store.Configure(shopTitle, productId, siteId);
        }

        private void BuildSchemeProcessBench(Transform parent, string name, Vector3 floorPos, string benchTitle, string productId, Material bodyMat, Material accentGlow, float yaw = 0f)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos;
            if (Mathf.Abs(yaw) > 0.01f) go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.layer = 8; // Interactable layer

            Box(go.transform, "Plinth", new Vector3(0f, 0.04f, 0f), new Vector3(1.04f, 0.08f, 0.58f), _obsidian);
            Box(go.transform, "BenchBase", new Vector3(0f, 0.48f, 0f), new Vector3(1.00f, 0.88f, 0.56f), bodyMat);
            Box(go.transform, "WorkTop", new Vector3(0f, 0.95f, 0f), new Vector3(1.08f, 0.06f, 0.62f), _chrome);
            Box(go.transform, "Apparatus", new Vector3(0f, 1.18f, 0f), new Vector3(0.46f, 0.40f, 0.34f), _obsidian);
            Box(go.transform, "StatusLED", new Vector3(0f, 1.24f, 0.18f), new Vector3(0.34f, 0.10f, 0.02f), accentGlow);

            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.62f, 0f);
            col.size = new Vector3(1.12f, 1.24f, 0.68f);

            SchemeProcessBenchInteractable bench = go.AddComponent<SchemeProcessBenchInteractable>();
            bench.Configure(benchTitle, productId);
        }

        // ------------------------------------------------------------------ Reusable architectural accents

        private void BuildFramedPoster(Transform parent, string name, Vector3 pos, Quaternion rot, float w, float h, Material artMat, Material accentGlow)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            Transform t = go.transform;
            Box(t, "Frame", Vector3.zero, new Vector3(w, h, 0.04f), _woodWarm);
            Box(t, "Mat", new Vector3(0f, 0f, 0.022f), new Vector3(w - 0.08f, h - 0.08f, 0.01f), _cream);
            Box(t, "Art", new Vector3(0f, 0.04f, 0.03f), new Vector3(w - 0.18f, h - 0.24f, 0.01f), artMat);
            Box(t, "Badge", new Vector3(0f, -h * 0.34f, 0.032f), new Vector3(w * 0.56f, 0.06f, 0.012f), accentGlow);
        }

        private void BuildHazardStrip(Transform parent, string name, Vector3 pos, float width, float thickness, int segments, bool verticalFace = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            Transform t = go.transform;
            float segW = width / Mathf.Max(1, segments);
            for (int i = 0; i < segments; i++)
            {
                float sx = -width * 0.5f + segW * (i + 0.5f);
                Material mat = (i % 2 == 0) ? _hazardYellow : _obsidian;
                Vector3 scale = verticalFace
                    ? new Vector3(segW, thickness, 0.035f)
                    : new Vector3(segW, 0.012f, thickness);
                Box(t, "Seg_" + i, new Vector3(sx, 0f, 0f), scale, mat);
            }
        }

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
