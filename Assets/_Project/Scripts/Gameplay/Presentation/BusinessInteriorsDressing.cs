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
    ///   2. Pack &amp; Card Shop (Packs, x 58.05..61.95, z 15.2..21.2, 3.9m x 6.0m x 3.4m enclosed walk-in):
    ///      4-wall walnut boutique with front glass display windows, 2.0m open doorway archway, striped
    ///      retro awning, roof parapet &amp; neon blade sign, full beamed ceiling with hanging brass track
    ///      lights, velvet holo display vitrine, framed posters, back collector wall, Store Counter &amp; Bench.
    ///   3. Vape Lounge (Vapes, x 91.2..95.2, z 15.4..21.4, 4.0m x 6.0m x 3.4m enclosed walk-in):
    ///      4-wall cyberpunk obsidian boutique with smoked-glass front windows, 2.0m open neon archway,
    ///      roof parapet &amp; neon blade sign, full ceiling with cyan/magenta neon coves &amp; ring pendants,
    ///      4-tier illuminated flavor bar with 36 bottles/mods, velvet tasting bar + stools, Store Counter &amp; Bench.
    ///   4. Chop Shop Garage (Parts, x 95.4..99.8, z 15.0..21.4, 4.4m x 6.4m x 3.4m enclosed walk-in):
    ///      4-wall corrugated dark-steel mechanic garage with rolled-up garage bay door header (2.4m wide),
    ///      industrial side windows, roof parapet &amp; blade sign, overhead yellow I-beam chain hoist,
    ///      halogen work lamps, rolling red tool chest, tire stacks, oil drums, tool pegboard, Counter &amp; Bench.
    ///   5. Shroom Cellar (Caps, x 32.4..37.6, z 50.2..55.4, 5.2m x 5.2m x 3.4m enclosed walk-in, facing -Z):
    ///      4-wall stone &amp; timber mycology house with front cellar windows, 2.0m timber doorway, roof
    ///      parapet &amp; blade sign, copper misting ceiling pipes, bioluminescent fruiting racks, backlit
    ///      inoculation jar wall, moody teal/violet lighting, Store Counter &amp; Fruiting Bench.
    ///   6. Kitchen Elixir Lab (Elixir, x 100.2..104.8, z 15.0..21.4, 4.6m x 6.4m x 3.4m enclosed walk-in):
    ///      4-wall stainless-steel underground chemistry lab with glass front door frame &amp; lab windows,
    ///      roof exhaust stacks &amp; blade sign, ceiling vent ducts &amp; clinical light banks, full fume hood,
    ///      boiling cobalt/gold condenser racks, clinical + amber lighting, Store Counter &amp; Condenser Bench.
    ///   7. Brick Press Room (Blocks, x 105.2..110.0, z 15.0..21.4, 4.8m x 6.4m x 3.4m enclosed walk-in):
    ///      4-wall reinforced dark-steel industrial warehouse vault with steel roll-up bay framing (2.2m wide),
    ///      armored windows, amber roof beacons &amp; blade sign, ceiling girders &amp; cage pendants, towering
    ///      hydraulic press gantry, stacked brick pallets, steel shelving, Store Counter &amp; Press Bench.
    ///
    /// All coordinates in this file are OLD Ashford block coordinates. ASHFORD BASE-TOWN REWORK v3 (2026-12-30,
    /// docs/team/ashford-layout-v3.md): after each building is built, its Dressing_* group root is translated ONCE
    /// by its cluster delta (GrowRoom C1 -23/0, PackShop C2 -25/0, Vape/Chop/Kitchen/Press C4 -7/0, ShroomCellar C5 -4.4/+36.8).
    /// </summary>
    public sealed class BusinessInteriorsDressing : MonoBehaviour
    {
        // ASHFORD BASE-TOWN REWORK (2026-12-30) — cluster relocation deltas (translation-only, see
        // BaseTownRework / docs/team/ashford-rework-spec.md). Each Dressing_* group is built at the origin with
        // its children at OLD-block absolute world coords, then rigidly translated ONCE after the building is
        // fully built, so every child (walls, counters, benches, neon plaques, point lights, props) moves together.
        private const float MotelDx = -23f, MotelDz = 0f;      // C1: Grow Room (44.7..47.9, 53..57.6 -> 21.7..24.9, 53..57.6)
        private const float RowADx = -25f, RowADz = 0f;        // C2: PackShop / diner gap (58.05..61.95, 15.2..21.2 -> 33.05..36.95, 15.2..21.2)
        private const float KiosksDx = -7f, KiosksDz = 0f;     // C4: Vape / Chop / Kitchen / Press strip (91..110 -> 84..103, 15..21.4)
        private const float ShroomDx = -4.4f, ShroomDz = 36.8f; // C5: Shroom Cellar (32.4..37.6, 50.2..55.4 -> 28..33.2, 87..92.2)

        private static void TranslateGroup(Transform root, float dx, float dz)
        {
            root.position = new Vector3(dx, 0f, dz);
        }

        private readonly List<Material> _ownedMaterials = new List<Material>();

        // Architectural & structural materials
        private Material _woodDark;
        private Material _woodWarm;
        private Material _brickExterior;
        private Material _concreteFloor;
        private Material _obsidian;
        private Material _steelDark;
        private Material _steelBrushed;
        private Material _chrome;
        private Material _brass;
        private Material _mylar;
        private Material _stoneCellar;
        private Material _glassShelf;
        private Material _windowGlass;
        private Material _smokedGlass;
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

        private struct EnclosedShellSpec
        {
            public string Prefix;
            public float MinX;
            public float MaxX;
            public float MinZ;
            public float MaxZ;
            public float FloorY;
            public float WallHeight;
            public float DoorWidth;
            public float DoorHeight;
            public bool FrontFacesPositiveZ; // true = doorway at MaxZ (+Z), false = doorway at MinZ (-Z)
            public bool RollUpBayDoor;       // true = industrial rolled-up bay drum above doorway
            public Material FloorMat;
            public Material WallMat;
            public Material TrimMat;
            public Material CeilingMat;
            public Material WindowMat;
            public Material NeonPrimary;
            public Material NeonSecondary;
        }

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
            BuildPackShopBuilding();
            BuildVapeLoungeBuilding();
            BuildChopShopBuilding();
            BuildShroomCellarBuilding();
            BuildKitchenLabBuilding();
            BuildPressRoomBuilding();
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
            _brickExterior = MakeLit(lit, new Color(0.44f, 0.20f, 0.15f, 1f), 0.02f, 0.20f);
            _concreteFloor = MakeLit(lit, new Color(0.22f, 0.23f, 0.25f, 1f), 0.08f, 0.26f);
            _obsidian = MakeLit(lit, new Color(0.08f, 0.09f, 0.12f, 1f), 0.26f, 0.68f);
            _steelDark = MakeLit(lit, new Color(0.16f, 0.18f, 0.21f, 1f), 0.68f, 0.56f);
            _steelBrushed = MakeLit(lit, new Color(0.62f, 0.66f, 0.70f, 1f), 0.80f, 0.74f);
            _chrome = MakeLit(lit, new Color(0.80f, 0.84f, 0.88f, 1f), 0.88f, 0.92f);
            _brass = MakeLit(lit, new Color(0.80f, 0.63f, 0.26f, 1f), 0.84f, 0.78f);
            _mylar = MakeLit(lit, new Color(0.84f, 0.88f, 0.92f, 1f), 0.94f, 0.96f);
            _stoneCellar = MakeLit(lit, new Color(0.22f, 0.23f, 0.24f, 1f), 0.04f, 0.22f);
            _glassShelf = MakeLit(lit, new Color(0.24f, 0.32f, 0.36f, 1f), 0.22f, 0.94f);
            _windowGlass = MakeGlass(lit, new Color(0.46f, 0.74f, 0.86f, 0.26f), 0.95f);
            _smokedGlass = MakeGlass(lit, new Color(0.14f, 0.18f, 0.30f, 0.36f), 0.95f);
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

            TranslateGroup(root, MotelDx, MotelDz);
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

        // ------------------------------------------------------------------ Shared Enclosed 4-Wall Walk-In Shell

        /// <summary>
        /// Builds a complete 4-wall enclosed walk-in building with solid back/left/right walls,
        /// front storefront wall with an open walk-in doorway archway and flanking glass display windows,
        /// full ceiling, stepped roof parapet &amp; cornice, neon header sign, and projecting exterior neon blade sign.
        /// Guarantees zero colliders inside the walk-in doorway opening.
        /// </summary>
        private void BuildEnclosedShell(Transform root, EnclosedShellSpec s)
        {
            const float wallT = 0.16f;
            float cx = (s.MinX + s.MaxX) * 0.5f;
            float cz = (s.MinZ + s.MaxZ) * 0.5f;
            float w = s.MaxX - s.MinX;
            float d = s.MaxZ - s.MinZ;
            float deckTopY = s.FloorY + 0.06f;
            float h = s.WallHeight;
            float signDir = s.FrontFacesPositiveZ ? 1f : -1f;
            float frontZ = s.FrontFacesPositiveZ ? s.MaxZ : s.MinZ;
            float backZ = s.FrontFacesPositiveZ ? s.MinZ : s.MaxZ;
            float frontWallCenterZ = frontZ - signDir * (wallT * 0.5f);
            float backWallCenterZ = backZ + signDir * (wallT * 0.5f);

            // 1. Grounded full floor deck
            Box(root, s.Prefix + "_FloorDeck", new Vector3(cx, s.FloorY + 0.03f, cz), new Vector3(w, 0.06f, d), s.FloorMat);

            // 2. Solid Back, Left, and Right walls (with BoxColliders)
            GameObject backWall = Box(root, s.Prefix + "_BackWall",
                new Vector3(cx, deckTopY + h * 0.5f, backWallCenterZ), new Vector3(w, h, wallT), s.WallMat);
            backWall.AddComponent<BoxCollider>();

            GameObject leftWall = Box(root, s.Prefix + "_LeftWall",
                new Vector3(s.MinX + wallT * 0.5f, deckTopY + h * 0.5f, cz), new Vector3(wallT, h, d), s.WallMat);
            leftWall.AddComponent<BoxCollider>();

            GameObject rightWall = Box(root, s.Prefix + "_RightWall",
                new Vector3(s.MaxX - wallT * 0.5f, deckTopY + h * 0.5f, cz), new Vector3(wallT, h, d), s.WallMat);
            rightWall.AddComponent<BoxCollider>();

            // Interior baseboard & crown trim along back, left, right walls
            float innerMinX = s.MinX + wallT;
            float innerMaxX = s.MaxX - wallT;
            float innerW = w - wallT * 2f;
            float innerD = d - wallT * 2f;
            Box(root, s.Prefix + "_BaseBack", new Vector3(cx, deckTopY + 0.07f, backZ + signDir * (wallT + 0.02f)), new Vector3(innerW, 0.14f, 0.04f), s.TrimMat);
            Box(root, s.Prefix + "_BaseLeft", new Vector3(innerMinX + 0.02f, deckTopY + 0.07f, cz), new Vector3(0.04f, 0.14f, innerD), s.TrimMat);
            Box(root, s.Prefix + "_BaseRight", new Vector3(innerMaxX - 0.02f, deckTopY + 0.07f, cz), new Vector3(0.04f, 0.14f, innerD), s.TrimMat);
            Box(root, s.Prefix + "_CrownBack", new Vector3(cx, deckTopY + h - 0.08f, backZ + signDir * (wallT + 0.03f)), new Vector3(innerW, 0.12f, 0.06f), s.TrimMat);
            Box(root, s.Prefix + "_CrownLeft", new Vector3(innerMinX + 0.03f, deckTopY + h - 0.08f, cz), new Vector3(0.06f, 0.12f, innerD), s.TrimMat);
            Box(root, s.Prefix + "_CrownRight", new Vector3(innerMaxX - 0.03f, deckTopY + h - 0.08f, cz), new Vector3(0.06f, 0.12f, innerD), s.TrimMat);

            // 3. Front Storefront Wall: open walk-in doorway archway + flanking glass display windows
            float doorHalf = s.DoorWidth * 0.5f;
            float doorMinX = cx - doorHalf;
            float doorMaxX = cx + doorHalf;
            float leftFlankW = Mathf.Max(0.18f, doorMinX - s.MinX);
            float rightFlankW = Mathf.Max(0.18f, s.MaxX - doorMaxX);
            float leftFlankCx = s.MinX + leftFlankW * 0.5f;
            float rightFlankCx = s.MaxX - rightFlankW * 0.5f;

            const float kneeH = 0.88f;
            const float winTopY = 2.38f;
            float winH = winTopY - kneeH;
            float upperH = h - winTopY;

            // Left & Right front flanks (lower bulkhead + glass window + upper fascia + mullions)
            float[] flankCx = { leftFlankCx, rightFlankCx };
            float[] flankW = { leftFlankW, rightFlankW };
            string[] flankTag = { "FrontL", "FrontR" };
            for (int f = 0; f < 2; f++)
            {
                float fx = flankCx[f];
                float fw = flankW[f];
                GameObject knee = Box(root, s.Prefix + "_" + flankTag[f] + "_Knee",
                    new Vector3(fx, deckTopY + kneeH * 0.5f, frontWallCenterZ), new Vector3(fw, kneeH, wallT), s.WallMat);
                knee.AddComponent<BoxCollider>();

                GameObject glass = Box(root, s.Prefix + "_" + flankTag[f] + "_Window",
                    new Vector3(fx, deckTopY + kneeH + winH * 0.5f, frontWallCenterZ), new Vector3(Mathf.Max(0.10f, fw - 0.12f), winH, 0.04f), s.WindowMat);
                glass.AddComponent<BoxCollider>();

                Box(root, s.Prefix + "_" + flankTag[f] + "_Upper",
                    new Vector3(fx, deckTopY + winTopY + upperH * 0.5f, frontWallCenterZ), new Vector3(fw, upperH, wallT), s.WallMat);

                // Window sill & top frame bar + vertical center mullion
                Box(root, s.Prefix + "_" + flankTag[f] + "_Sill",
                    new Vector3(fx, deckTopY + kneeH + 0.025f, frontWallCenterZ), new Vector3(fw, 0.06f, wallT + 0.08f), s.TrimMat);
                Box(root, s.Prefix + "_" + flankTag[f] + "_WinHeader",
                    new Vector3(fx, deckTopY + winTopY - 0.025f, frontWallCenterZ), new Vector3(fw, 0.06f, wallT + 0.06f), s.TrimMat);
                Box(root, s.Prefix + "_" + flankTag[f] + "_Mullion",
                    new Vector3(fx, deckTopY + kneeH + winH * 0.5f, frontWallCenterZ), new Vector3(0.05f, winH, 0.07f), s.TrimMat);
            }

            // Doorway transom above open walk-in archway (NO collider in or over the doorway)
            float transomH = Mathf.Max(0.24f, h - s.DoorHeight);
            Box(root, s.Prefix + "_DoorTransom",
                new Vector3(cx, deckTopY + s.DoorHeight + transomH * 0.5f, frontWallCenterZ), new Vector3(s.DoorWidth + 0.04f, transomH, wallT), s.WallMat);

            // Doorway archway jambs & header frame
            Box(root, s.Prefix + "_DoorJambL",
                new Vector3(doorMinX - 0.04f, deckTopY + s.DoorHeight * 0.5f, frontWallCenterZ), new Vector3(0.09f, s.DoorHeight, wallT + 0.06f), s.TrimMat);
            Box(root, s.Prefix + "_DoorJambR",
                new Vector3(doorMaxX + 0.04f, deckTopY + s.DoorHeight * 0.5f, frontWallCenterZ), new Vector3(0.09f, s.DoorHeight, wallT + 0.06f), s.TrimMat);
            Box(root, s.Prefix + "_DoorLintel",
                new Vector3(cx, deckTopY + s.DoorHeight + 0.05f, frontWallCenterZ), new Vector3(s.DoorWidth + 0.20f, 0.10f, wallT + 0.08f), s.TrimMat);
            Box(root, s.Prefix + "_DoorGlowBar",
                new Vector3(cx, deckTopY + s.DoorHeight + 0.12f, frontZ + signDir * 0.03f), new Vector3(s.DoorWidth + 0.12f, 0.045f, 0.04f), s.NeonPrimary);

            // Optional industrial rolled-up garage bay shutter drum above doorway
            if (s.RollUpBayDoor)
            {
                Box(root, s.Prefix + "_BayDrumHousing",
                    new Vector3(cx, deckTopY + s.DoorHeight + 0.26f, frontWallCenterZ - signDir * 0.12f), new Vector3(s.DoorWidth + 0.14f, 0.36f, 0.28f), _steelDark);
                Cyl(root, s.Prefix + "_BayShutterRoll",
                    new Vector3(cx, deckTopY + s.DoorHeight + 0.18f, frontWallCenterZ + signDir * 0.02f), new Vector3(0.24f, s.DoorWidth * 0.5f, 0.24f), _steelBrushed, Quaternion.Euler(0f, 0f, 90f));
                BuildHazardStrip(root, s.Prefix + "_BayHeaderHazard",
                    new Vector3(cx, deckTopY + s.DoorHeight + 0.06f, frontZ + signDir * 0.05f), s.DoorWidth + 0.16f, 0.10f, 10, true);
            }

            // Exterior front corner pilasters
            Box(root, s.Prefix + "_CornerPilasterL",
                new Vector3(s.MinX + 0.08f, deckTopY + h * 0.5f, frontZ + signDir * 0.02f), new Vector3(0.16f, h, 0.12f), s.TrimMat);
            Box(root, s.Prefix + "_CornerPilasterR",
                new Vector3(s.MaxX - 0.08f, deckTopY + h * 0.5f, frontZ + signDir * 0.02f), new Vector3(0.16f, h, 0.12f), s.TrimMat);

            // 4. Full Ceiling Slab + Stepped Roof Parapet & Projecting Cornice
            float ceilY = deckTopY + h;
            Box(root, s.Prefix + "_Ceiling", new Vector3(cx, ceilY + 0.08f, cz), new Vector3(w + 0.04f, 0.16f, d + 0.04f), s.CeilingMat);
            Box(root, s.Prefix + "_CorniceFront", new Vector3(cx, ceilY + 0.16f, frontZ + signDir * 0.10f), new Vector3(w + 0.22f, 0.14f, 0.24f), s.TrimMat);
            Box(root, s.Prefix + "_ParapetFront", new Vector3(cx, ceilY + 0.44f, frontWallCenterZ), new Vector3(w + 0.06f, 0.46f, 0.18f), s.WallMat);
            Box(root, s.Prefix + "_ParapetLeft", new Vector3(s.MinX + 0.08f, ceilY + 0.36f, cz), new Vector3(0.16f, 0.30f, d), s.WallMat);
            Box(root, s.Prefix + "_ParapetRight", new Vector3(s.MaxX - 0.08f, ceilY + 0.36f, cz), new Vector3(0.16f, 0.30f, d), s.WallMat);
            Box(root, s.Prefix + "_ParapetCap", new Vector3(cx, ceilY + 0.69f, frontWallCenterZ), new Vector3(w + 0.16f, 0.07f, 0.24f), s.TrimMat);

            // 5. Exterior Neon Header Sign on Parapet (tubes face outward toward street) + Double-Sided Exterior Neon Blade Sign
            Quaternion frontSignRot = s.FrontFacesPositiveZ ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
            float headerW = Mathf.Clamp(w - 0.90f, 2.40f, 3.30f);
            BuildNeonPlaque(root, s.Prefix + "_NeonHeader",
                new Vector3(cx, ceilY + 0.44f, frontZ + signDir * 0.12f), frontSignRot, headerW, 0.48f, s.NeonPrimary, s.NeonSecondary);

            // Projecting double-sided blade sign mounted forward from front-left corner (readable from both directions on the street)
            float bladeX = s.MinX + 0.34f;
            float bladeZ = frontZ + signDir * 0.46f;
            float bladeY = deckTopY + 2.55f;
            BuildDoubleSidedBladeSign(root, s.Prefix + "_BladeSign",
                new Vector3(bladeX, bladeY, bladeZ), Quaternion.Euler(0f, 90f, 0f), 0.72f, 1.04f, s.NeonPrimary, s.NeonSecondary);
            Box(root, s.Prefix + "_BladeArmT", new Vector3(bladeX, bladeY + 0.34f, frontZ + signDir * 0.22f), new Vector3(0.05f, 0.05f, 0.46f), _obsidian);
            Box(root, s.Prefix + "_BladeArmB", new Vector3(bladeX, bladeY - 0.34f, frontZ + signDir * 0.22f), new Vector3(0.05f, 0.05f, 0.46f), _obsidian);
        }

        // ------------------------------------------------------------------ 2. PACK & CARD SHOP (PACKS)

        private void BuildPackShopBuilding()
        {
            // Enclosed 3.9m x 6.0m x 3.4m walk-in boutique: X 58.05..61.95 (between Hardware 58.0 and Car Wash 62.0),
            // Z 15.20..21.20, doorway at z = 21.20 (+Z).
            // Scene objects inside: SchemeStation_Packs (59.70, 0.75, 19.20), Prop_Scheme_PackBin (60.35, 0, 20.20),
            // PropertySign_ashford_pack_shop (59.00, 0.70, 20.95).
            GameObject group = new GameObject("Dressing_PackShop");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float minX = 58.05f;
            const float maxX = 61.95f;
            const float minZ = 15.20f;
            const float maxZ = 21.20f;
            const float cx = (minX + maxX) * 0.5f; // 60.00
            const float floorY = 0.02f;
            const float deckTopY = floorY + 0.06f;
            const float wallH = 3.40f;
            const float ceilY = deckTopY + wallH;
            const float backInnerZ = minZ + 0.16f; // 15.36

            BuildEnclosedShell(root, new EnclosedShellSpec
            {
                Prefix = "PackShop",
                MinX = minX,
                MaxX = maxX,
                MinZ = minZ,
                MaxZ = maxZ,
                FloorY = floorY,
                WallHeight = wallH,
                DoorWidth = 2.00f,
                DoorHeight = 2.50f,
                FrontFacesPositiveZ = true,
                RollUpBayDoor = false,
                FloorMat = _woodDark,
                WallMat = _woodDark,
                TrimMat = _woodWarm,
                CeilingMat = _woodDark,
                WindowMat = _windowGlass,
                NeonPrimary = _glowGold,
                NeonSecondary = _glowCyan
            });

            // Exterior vintage brick facade accent band above awning + striped crimson/cream retro awning
            Box(root, "PackShop_BrickFascia", new Vector3(cx, ceilY + 0.44f, maxZ + 0.02f), new Vector3(3.86f, 0.44f, 0.04f), _brickExterior);
            for (int s = 0; s < 7; s++)
            {
                float sx = cx - 1.56f + s * 0.52f;
                Material stripeMat = (s % 2 == 0) ? _crimson : _cream;
                Box(root, "PackShop_Awning_" + s, new Vector3(sx, deckTopY + 2.94f, maxZ + 0.34f), new Vector3(0.51f, 0.09f, 0.66f), stripeMat, Quaternion.Euler(22f, 0f, 0f));
                Box(root, "PackShop_Valance_" + s, new Vector3(sx, deckTopY + 2.74f, maxZ + 0.63f), new Vector3(0.50f, 0.15f, 0.05f), stripeMat);
            }

            // Long checkered crimson/cream retro lounge rug down the center aisle (z 16.4..20.4)
            for (int gx = 0; gx < 4; gx++)
            {
                for (int gz = 0; gz < 9; gz++)
                {
                    float tx = cx - 0.66f + gx * 0.44f;
                    float tz = 16.45f + gz * 0.44f;
                    Material tileMat = ((gx + gz) % 2 == 0) ? _crimson : _cream;
                    Box(root, "PackShop_Rug_" + gx + "_" + gz, new Vector3(tx, deckTopY + 0.005f, tz), new Vector3(0.43f, 0.01f, 0.43f), tileMat);
                }
            }

            // Exposed dark-wood ceiling beams + twin hanging brass track light rails with 6 spotlights
            float[] beamZ = { 16.40f, 18.20f, 20.00f };
            for (int b = 0; b < beamZ.Length; b++)
            {
                Box(root, "PackShop_Beam_" + b, new Vector3(cx, ceilY - 0.09f, beamZ[b]), new Vector3(3.56f, 0.16f, 0.16f), _woodWarm);
            }
            float[] railX = { cx - 0.92f, cx + 0.92f };
            for (int r = 0; r < railX.Length; r++)
            {
                Box(root, "PackShop_TrackRail_" + r, new Vector3(railX[r], ceilY - 0.24f, 18.20f), new Vector3(0.05f, 0.05f, 4.40f), _brass);
                Cyl(root, "PackShop_TrackStemA_" + r, new Vector3(railX[r], ceilY - 0.12f, 16.40f), new Vector3(0.025f, 0.12f, 0.025f), _brass);
                Cyl(root, "PackShop_TrackStemB_" + r, new Vector3(railX[r], ceilY - 0.12f, 20.00f), new Vector3(0.025f, 0.12f, 0.025f), _brass);
                for (int l = 0; l < 3; l++)
                {
                    float lz = 16.65f + l * 1.55f;
                    Cyl(root, "PackShop_SpotCan_" + r + "_" + l, new Vector3(railX[r], ceilY - 0.34f, lz), new Vector3(0.11f, 0.09f, 0.11f), _brass, Quaternion.Euler(0f, 0f, (r == 0) ? -20f : 20f));
                    Sph(root, "PackShop_SpotBulb_" + r + "_" + l, new Vector3(railX[r], ceilY - 0.41f, lz), new Vector3(0.08f, 0.08f, 0.08f), _glowWarm);
                }
            }

            // Warm boutique interior lighting + holo showcase accent
            AddPointLight(root, "PackShop_WarmFront", new Vector3(cx, ceilY - 0.45f, 19.35f), new Color(1f, 0.85f, 0.54f), 2.8f, 8.5f);
            AddPointLight(root, "PackShop_WarmBack", new Vector3(cx, ceilY - 0.55f, 16.55f), new Color(1f, 0.82f, 0.50f), 2.4f, 7.5f);
            AddPointLight(root, "PackShop_HoloGlow", new Vector3(cx, deckTopY + 1.85f, backInnerZ + 0.65f), new Color(0.32f, 0.88f, 1f), 1.4f, 5.0f);

            // Back collector wall: grounded velvet holo display vitrine cabinet (z = 15.65)
            Box(root, "PackShop_VitrineBase", new Vector3(cx, deckTopY + 0.36f, backInnerZ + 0.28f), new Vector3(3.16f, 0.72f, 0.48f), _woodWarm);
            Box(root, "PackShop_VitrineVelvet", new Vector3(cx, deckTopY + 0.74f, backInnerZ + 0.28f), new Vector3(3.04f, 0.04f, 0.42f), _crimson);
            Box(root, "PackShop_VitrineTop", new Vector3(cx, deckTopY + 1.18f, backInnerZ + 0.28f), new Vector3(3.18f, 0.04f, 0.50f), _glassShelf);
            Box(root, "PackShop_VitrineFrameL", new Vector3(cx - 1.56f, deckTopY + 0.96f, backInnerZ + 0.50f), new Vector3(0.04f, 0.44f, 0.04f), _brass);
            Box(root, "PackShop_VitrineFrameR", new Vector3(cx + 1.56f, deckTopY + 0.96f, backInnerZ + 0.50f), new Vector3(0.04f, 0.44f, 0.04f), _brass);
            Box(root, "PackShop_VitrineLED", new Vector3(cx, deckTopY + 1.15f, backInnerZ + 0.46f), new Vector3(3.02f, 0.02f, 0.03f), _glowGold);
            for (int v = 0; v < 6; v++)
            {
                float vx = cx - 1.25f + v * 0.50f;
                Box(root, "VitrineStand_" + v, new Vector3(vx, deckTopY + 0.79f, backInnerZ + 0.28f), new Vector3(0.24f, 0.06f, 0.16f), _crimson);
                Box(root, "VitrineCard_" + v, new Vector3(vx, deckTopY + 0.94f, backInnerZ + 0.27f), new Vector3(0.18f, 0.26f, 0.03f), _accentColors[v % _accentColors.Length], Quaternion.Euler(-14f, 0f, 0f));
                Box(root, "VitrineGrade_" + v, new Vector3(vx, deckTopY + 1.06f, backInnerZ + 0.30f), new Vector3(0.18f, 0.035f, 0.035f), _glowGold, Quaternion.Euler(-14f, 0f, 0f));
            }

            // 3 Backlit upper collector display shelves stocked with 18 holographic booster packs & graded card slabs
            float[] shelfY = { 1.46f, 1.92f, 2.38f };
            for (int r = 0; r < shelfY.Length; r++)
            {
                float sy = deckTopY + shelfY[r];
                Box(root, "PackShop_Shelf_" + r, new Vector3(cx, sy, backInnerZ + 0.18f), new Vector3(3.26f, 0.045f, 0.28f), _glassShelf);
                Box(root, "PackShop_ShelfLED_" + r, new Vector3(cx, sy - 0.03f, backInnerZ + 0.12f), new Vector3(3.14f, 0.02f, 0.03f), (r == 1) ? _glowCyan : _glowGold);
                for (int c = 0; c < 6; c++)
                {
                    float px = cx - 1.30f + c * 0.52f;
                    Material cardMat = _accentColors[(r * 6 + c) % _accentColors.Length];
                    Box(root, "PackSlab_" + r + "_" + c, new Vector3(px, sy + 0.155f, backInnerZ + 0.18f), new Vector3(0.19f, 0.26f, 0.035f), cardMat, Quaternion.Euler(-8f, 0f, 0f));
                    Box(root, "PackRim_" + r + "_" + c, new Vector3(px, sy + 0.265f, backInnerZ + 0.19f), new Vector3(0.19f, 0.035f, 0.04f), _glowGold, Quaternion.Euler(-8f, 0f, 0f));
                }
            }
            BuildNeonPlaque(root, "PackShop_BackNeon", new Vector3(cx, deckTopY + 2.94f, backInnerZ + 0.05f), Quaternion.identity, 2.10f, 0.36f, _glowGold, _glowCyan);

            // 6 Framed vintage collector posters along left & right walnut walls (facing inward into the shop)
            float[] posterZ = { 16.65f, 18.25f, 19.85f };
            for (int p = 0; p < posterZ.Length; p++)
            {
                BuildFramedPoster(root, "PackShop_PosterL_" + p, new Vector3(minX + 0.19f, deckTopY + 2.02f, posterZ[p]), Quaternion.Euler(0f, 90f, 0f), 0.78f, 0.96f, _accentColors[p % _accentColors.Length], _glowGold);
                BuildFramedPoster(root, "PackShop_PosterR_" + p, new Vector3(maxX - 0.19f, deckTopY + 2.02f, posterZ[p]), Quaternion.Euler(0f, -90f, 0f), 0.78f, 0.96f, _accentColors[(p + 3) % _accentColors.Length], _glowCyan);
            }

            // Front display window showcase pedestals (visible from the sidewalk through the glass!)
            float[] winSpotX = { minX + 0.52f, maxX - 0.52f };
            for (int w = 0; w < 2; w++)
            {
                Box(root, "PackShop_WinDisplay_" + w, new Vector3(winSpotX[w], deckTopY + 0.96f, maxZ - 0.26f), new Vector3(0.56f, 0.12f, 0.24f), _crimson);
                Box(root, "PackShop_WinCard_" + w, new Vector3(winSpotX[w], deckTopY + 1.18f, maxZ - 0.26f), new Vector3(0.24f, 0.34f, 0.04f), _accentColors[w * 2], Quaternion.Euler(10f, 0f, 0f));
                Box(root, "PackShop_WinGlow_" + w, new Vector3(winSpotX[w], deckTopY + 1.36f, maxZ - 0.24f), new Vector3(0.24f, 0.04f, 0.04f), _glowGold);
            }

            // Dedicated Pack Shop Supply/Trade Counter + Heat-Seal Process Bench (flanking center aisle, clear of SchemeStation_Packs)
            BuildSchemeStoreCounter(root, "PackShop_StoreCounter", new Vector3(minX + 0.68f, deckTopY, 17.55f), "Pack & Card Counter", "packs", "ashford_pack_shop", _woodWarm, _glowGold, 90f);
            BuildSchemeProcessBench(root, "PackShop_ProcessBench", new Vector3(maxX - 0.68f, deckTopY, 17.55f), "Pack Seal & Holo Bench", "packs", _crimson, _glowCyan, -90f);

            TranslateGroup(root, RowADx, RowADz);
        }

        // ------------------------------------------------------------------ 3. VAPE LOUNGE (VAPES)

        private void BuildVapeLoungeBuilding()
        {
            // Enclosed 4.0m x 6.0m x 3.4m cyberpunk neon boutique: X 91.20..95.20, Z 15.40..21.40, doorway at z = 21.40 (+Z).
            // Scene objects inside: SchemeStation_Vape (93.20, 0.75, 19.60), Prop_Scheme_VapeRack (93.90, 0, 20.50),
            // PropertySign_ashford_vape_kiosk (92.60, 0.70, 21.20).
            GameObject group = new GameObject("Dressing_VapeLounge");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float minX = 91.20f;
            const float maxX = 95.20f;
            const float minZ = 15.40f;
            const float maxZ = 21.40f;
            const float cx = (minX + maxX) * 0.5f; // 93.20
            const float floorY = 0.02f;
            const float deckTopY = floorY + 0.06f;
            const float wallH = 3.40f;
            const float ceilY = deckTopY + wallH;
            const float backInnerZ = minZ + 0.16f; // 15.56

            BuildEnclosedShell(root, new EnclosedShellSpec
            {
                Prefix = "Vape",
                MinX = minX,
                MaxX = maxX,
                MinZ = minZ,
                MaxZ = maxZ,
                FloorY = floorY,
                WallHeight = wallH,
                DoorWidth = 2.00f,
                DoorHeight = 2.50f,
                FrontFacesPositiveZ = true,
                RollUpBayDoor = false,
                FloorMat = _obsidian,
                WallMat = _obsidian,
                TrimMat = _chrome,
                CeilingMat = _obsidian,
                WindowMat = _smokedGlass,
                NeonPrimary = _glowMagenta,
                NeonSecondary = _glowCyan
            });

            // Glowing electric-cyan & hot-magenta perimeter floor accent strips inside the lounge
            Box(root, "Vape_FloorGlowL", new Vector3(minX + 0.22f, deckTopY + 0.01f, 18.40f), new Vector3(0.05f, 0.02f, 5.50f), _glowCyan);
            Box(root, "Vape_FloorGlowR", new Vector3(maxX - 0.22f, deckTopY + 0.01f, 18.40f), new Vector3(0.05f, 0.02f, 5.50f), _glowMagenta);
            Box(root, "Vape_FloorGlowDoor", new Vector3(cx, deckTopY + 0.01f, maxZ - 0.12f), new Vector3(1.96f, 0.02f, 0.06f), _glowCyan);

            // Recessed cyan/magenta neon ceiling coves + 3 suspended chrome & neon pendant light bars
            Box(root, "Vape_CoveF", new Vector3(cx, ceilY - 0.06f, maxZ - 0.55f), new Vector3(3.20f, 0.04f, 0.07f), _glowCyan);
            Box(root, "Vape_CoveB", new Vector3(cx, ceilY - 0.06f, minZ + 0.55f), new Vector3(3.20f, 0.04f, 0.07f), _glowMagenta);
            Box(root, "Vape_CoveL", new Vector3(minX + 0.42f, ceilY - 0.06f, 18.40f), new Vector3(0.07f, 0.04f, 4.90f), _glowCyan);
            Box(root, "Vape_CoveR", new Vector3(maxX - 0.42f, ceilY - 0.06f, 18.40f), new Vector3(0.07f, 0.04f, 4.90f), _glowMagenta);

            float[] pendZ = { 16.85f, 18.40f, 19.95f };
            for (int p = 0; p < pendZ.Length; p++)
            {
                Cyl(root, "Vape_PendRodL_" + p, new Vector3(cx - 0.55f, ceilY - 0.22f, pendZ[p]), new Vector3(0.02f, 0.22f, 0.02f), _chrome);
                Cyl(root, "Vape_PendRodR_" + p, new Vector3(cx + 0.55f, ceilY - 0.22f, pendZ[p]), new Vector3(0.02f, 0.22f, 0.02f), _chrome);
                Box(root, "Vape_PendBar_" + p, new Vector3(cx, ceilY - 0.44f, pendZ[p]), new Vector3(1.48f, 0.07f, 0.14f), _obsidian);
                Box(root, "Vape_PendGlow_" + p, new Vector3(cx, ceilY - 0.49f, pendZ[p]), new Vector3(1.36f, 0.03f, 0.08f), (p % 2 == 0) ? _glowCyan : _glowMagenta);
            }

            // Side-wall vertical neon accent ribs (cyberpunk lounge ambiance)
            for (int r = 0; r < 4; r++)
            {
                float rz = 16.35f + r * 1.35f;
                Box(root, "Vape_WallRibL_" + r, new Vector3(minX + 0.19f, deckTopY + 1.65f, rz), new Vector3(0.04f, 2.75f, 0.08f), _chrome);
                Box(root, "Vape_WallNeonL_" + r, new Vector3(minX + 0.21f, deckTopY + 1.65f, rz), new Vector3(0.02f, 2.55f, 0.03f), (r % 2 == 0) ? _glowCyan : _glowMagenta);
                Box(root, "Vape_WallRibR_" + r, new Vector3(maxX - 0.19f, deckTopY + 1.65f, rz), new Vector3(0.04f, 2.75f, 0.08f), _chrome);
                Box(root, "Vape_WallNeonR_" + r, new Vector3(maxX - 0.21f, deckTopY + 1.65f, rz), new Vector3(0.02f, 2.55f, 0.03f), (r % 2 == 0) ? _glowMagenta : _glowCyan);
            }

            // Rich cyberpunk interior point lights
            AddPointLight(root, "Vape_LightCyan", new Vector3(cx - 0.65f, ceilY - 0.55f, 19.45f), new Color(0.20f, 0.90f, 1f), 2.7f, 8.5f);
            AddPointLight(root, "Vape_LightMagenta", new Vector3(cx + 0.65f, ceilY - 0.55f, 16.95f), new Color(1f, 0.28f, 0.76f), 2.6f, 8.5f);

            // Stylized neon cloud logo wall art high on back wall
            BuildNeonCloudLogo(root, "Vape_CloudLogo", new Vector3(cx, deckTopY + 2.86f, backInnerZ + 0.08f));

            // Grounded velvet-plum tasting bar counter along back wall + 3 chrome-and-velvet bar stools
            Box(root, "Vape_TastingBase", new Vector3(cx, deckTopY + 0.44f, backInnerZ + 0.28f), new Vector3(3.36f, 0.88f, 0.44f), _obsidian);
            Box(root, "Vape_TastingTop", new Vector3(cx, deckTopY + 0.90f, backInnerZ + 0.32f), new Vector3(3.44f, 0.05f, 0.52f), _velvetPlum);
            Box(root, "Vape_TastingLED", new Vector3(cx, deckTopY + 0.86f, backInnerZ + 0.57f), new Vector3(3.36f, 0.025f, 0.03f), _glowCyan);
            BuildBarStool(root, "Vape_StoolL", new Vector3(cx - 1.05f, deckTopY, backInnerZ + 0.98f), _chrome, _velvetPlum);
            BuildBarStool(root, "Vape_StoolC", new Vector3(cx, deckTopY, backInnerZ + 0.98f), _chrome, _velvetPlum);
            BuildBarStool(root, "Vape_StoolR", new Vector3(cx + 1.05f, deckTopY, backInnerZ + 0.98f), _chrome, _velvetPlum);

            // 4-tier illuminated glass flavor-bar wall stocked with 36 colorful e-liquid bottles & metallic vape mods
            float[] shelfY = { 1.14f, 1.50f, 1.86f, 2.22f };
            for (int r = 0; r < shelfY.Length; r++)
            {
                float sy = deckTopY + shelfY[r];
                Box(root, "Vape_Shelf_" + r, new Vector3(cx, sy, backInnerZ + 0.20f), new Vector3(3.32f, 0.04f, 0.26f), _glassShelf);
                Box(root, "Vape_ShelfLED_" + r, new Vector3(cx, sy - 0.025f, backInnerZ + 0.14f), new Vector3(3.20f, 0.02f, 0.03f), (r % 2 == 0) ? _glowCyan : _glowMagenta);

                for (int c = 0; c < 9; c++)
                {
                    float px = cx - 1.44f + c * 0.36f;
                    Material podMat = _accentColors[(r * 9 + c) % _accentColors.Length];
                    if (c % 2 == 0)
                    {
                        Cyl(root, "VapeJuice_" + r + "_" + c, new Vector3(px, sy + 0.095f, backInnerZ + 0.20f), new Vector3(0.07f, 0.085f, 0.07f), podMat);
                        Cyl(root, "VapeCap_" + r + "_" + c, new Vector3(px, sy + 0.20f, backInnerZ + 0.20f), new Vector3(0.032f, 0.03f, 0.032f), _chrome);
                    }
                    else
                    {
                        Box(root, "VapeMod_" + r + "_" + c, new Vector3(px, sy + 0.11f, backInnerZ + 0.20f), new Vector3(0.065f, 0.19f, 0.036f), podMat);
                        Box(root, "VapeTip_" + r + "_" + c, new Vector3(px, sy + 0.225f, backInnerZ + 0.20f), new Vector3(0.036f, 0.04f, 0.028f), _chrome);
                    }
                }
            }

            // Dedicated Vape Lounge Counter + Syringe Fill & Steep Bench (flanking center aisle, clear of SchemeStation_Vape)
            BuildSchemeStoreCounter(root, "Vape_StoreCounter", new Vector3(minX + 0.68f, deckTopY, 18.00f), "Cloud Lounge Counter", "pods", "ashford_vape_kiosk", _obsidian, _glowCyan, 90f);
            BuildSchemeProcessBench(root, "Vape_ProcessBench", new Vector3(maxX - 0.68f, deckTopY, 18.00f), "Vape Pod Fill Bench", "pods", _obsidian, _glowMagenta, -90f);

            TranslateGroup(root, KiosksDx, KiosksDz);
        }

        private void BuildNeonCloudLogo(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Transform t = go.transform;
            Sph(t, "CloudCore", new Vector3(0f, 0.04f, 0f), new Vector3(0.46f, 0.28f, 0.10f), _glowCyan);
            Sph(t, "CloudL", new Vector3(-0.24f, -0.02f, 0f), new Vector3(0.32f, 0.24f, 0.10f), _glowMagenta);
            Sph(t, "CloudR", new Vector3(0.24f, -0.02f, 0f), new Vector3(0.32f, 0.24f, 0.10f), _glowMagenta);
            Box(t, "CloudBase", new Vector3(0f, -0.10f, 0.01f), new Vector3(0.62f, 0.05f, 0.04f), _glowCyan);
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

        // ------------------------------------------------------------------ 4. CHOP SHOP GARAGE (PARTS)

        private void BuildChopShopBuilding()
        {
            // Enclosed 4.4m x 6.4m x 3.4m corrugated-steel mechanic garage: X 95.40..99.80, Z 15.00..21.40,
            // rolled-up garage bay door header at z = 21.40 (+Z).
            // Scene objects inside: SchemeStation_Chop (97.00, 0.75, 19.60), PropertySign_ashford_chop_shop (95.90, 0.70, 20.95).
            GameObject group = new GameObject("Dressing_ChopShop");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float minX = 95.40f;
            const float maxX = 99.80f;
            const float minZ = 15.00f;
            const float maxZ = 21.40f;
            const float cx = (minX + maxX) * 0.5f; // 97.60
            const float floorY = 0.02f;
            const float deckTopY = floorY + 0.06f;
            const float wallH = 3.40f;
            const float ceilY = deckTopY + wallH;
            const float backInnerZ = minZ + 0.16f; // 15.16

            BuildEnclosedShell(root, new EnclosedShellSpec
            {
                Prefix = "Chop",
                MinX = minX,
                MaxX = maxX,
                MinZ = minZ,
                MaxZ = maxZ,
                FloorY = floorY,
                WallHeight = wallH,
                DoorWidth = 2.40f,
                DoorHeight = 2.58f,
                FrontFacesPositiveZ = true,
                RollUpBayDoor = true,
                FloorMat = _concreteFloor,
                WallMat = _steelDark,
                TrimMat = _obsidian,
                CeilingMat = _steelDark,
                WindowMat = _windowGlass,
                NeonPrimary = _glowAmberBeacon,
                NeonSecondary = _glowRed
            });

            // Hazard floor strip across the garage bay entry threshold
            BuildHazardStrip(root, "Chop_FloorHazard", new Vector3(cx, deckTopY + 0.008f, maxZ - 0.14f), 2.38f, 0.14f, 10);

            // Corrugated steel interior ribs on back, left, and right walls
            for (int rib = 0; rib < 11; rib++)
            {
                float rx = minX + 0.34f + rib * 0.37f;
                Box(root, "Chop_BackRib_" + rib, new Vector3(rx, deckTopY + wallH * 0.5f, backInnerZ + 0.02f), new Vector3(0.06f, wallH - 0.24f, 0.04f), _obsidian);
            }
            for (int rib = 0; rib < 7; rib++)
            {
                float rz = minZ + 0.65f + rib * 0.85f;
                Box(root, "Chop_SideRibL_" + rib, new Vector3(minX + 0.18f, deckTopY + wallH * 0.5f, rz), new Vector3(0.04f, wallH - 0.24f, 0.06f), _obsidian);
                Box(root, "Chop_SideRibR_" + rib, new Vector3(maxX - 0.18f, deckTopY + wallH * 0.5f, rz), new Vector3(0.04f, wallH - 0.24f, 0.06f), _obsidian);
            }

            // Overhead safety-yellow I-beam with chain hoist trolley + steel roof girders (safely above head height)
            Box(root, "Chop_IBeamWeb", new Vector3(cx, ceilY - 0.42f, 17.80f), new Vector3(4.06f, 0.20f, 0.06f), _hazardYellow);
            Box(root, "Chop_IBeamTop", new Vector3(cx, ceilY - 0.31f, 17.80f), new Vector3(4.06f, 0.04f, 0.18f), _hazardYellow);
            Box(root, "Chop_IBeamBot", new Vector3(cx, ceilY - 0.53f, 17.80f), new Vector3(4.06f, 0.04f, 0.18f), _hazardYellow);
            Box(root, "Chop_HoistTrolley", new Vector3(cx + 0.18f, ceilY - 0.60f, 17.80f), new Vector3(0.34f, 0.14f, 0.26f), _obsidian);
            Cyl(root, "Chop_HoistChain", new Vector3(cx + 0.18f, ceilY - 0.84f, 17.80f), new Vector3(0.035f, 0.20f, 0.035f), _chrome);
            Box(root, "Chop_HoistHook", new Vector3(cx + 0.18f, ceilY - 1.06f, 17.80f), new Vector3(0.10f, 0.12f, 0.06f), _hazardYellow);

            // 4 Suspended bright halogen shop work lamps (2x2 grid)
            float[] lampZ = { 16.55f, 19.65f };
            for (int lz = 0; lz < lampZ.Length; lz++)
            {
                for (int lx = -1; lx <= 1; lx += 2)
                {
                    float xPos = cx + lx * 1.05f;
                    Cyl(root, "Chop_LampStem_" + lz + "_" + (lx + 1), new Vector3(xPos, ceilY - 0.14f, lampZ[lz]), new Vector3(0.025f, 0.14f, 0.025f), _obsidian);
                    Box(root, "Chop_HalogenHood_" + lz + "_" + (lx + 1), new Vector3(xPos, ceilY - 0.28f, lampZ[lz]), new Vector3(0.84f, 0.07f, 0.24f), _obsidian);
                    Box(root, "Chop_HalogenTube_" + lz + "_" + (lx + 1), new Vector3(xPos, ceilY - 0.33f, lampZ[lz]), new Vector3(0.76f, 0.03f, 0.14f), _glowLabWhite);
                }
            }

            AddPointLight(root, "Chop_HalogenFront", new Vector3(cx, ceilY - 0.55f, 19.55f), new Color(1f, 0.90f, 0.68f), 2.9f, 9.0f);
            AddPointLight(root, "Chop_AmberBack", new Vector3(cx, ceilY - 0.65f, 16.40f), new Color(1f, 0.60f, 0.22f), 2.2f, 7.5f);

            // Workbench pegboard on back wall stocked with chrome wrenches, crowbar & circular saw blade
            Box(root, "Chop_PegboardFrame", new Vector3(cx, deckTopY + 1.88f, backInnerZ + 0.05f), new Vector3(2.60f, 1.02f, 0.04f), _obsidian);
            Box(root, "Chop_PegboardFace", new Vector3(cx, deckTopY + 1.88f, backInnerZ + 0.075f), new Vector3(2.48f, 0.90f, 0.02f), _steelDark);
            for (int w = 0; w < 7; w++)
            {
                float wx = cx - 1.02f + w * 0.22f;
                float wh = 0.24f + (w % 3) * 0.08f;
                Box(root, "Chop_Wrench_" + w, new Vector3(wx, deckTopY + 1.92f, backInnerZ + 0.10f), new Vector3(0.038f, wh, 0.02f), _chrome);
                Cyl(root, "Chop_WrenchHead_" + w, new Vector3(wx, deckTopY + 1.92f + wh * 0.5f, backInnerZ + 0.10f), new Vector3(0.075f, 0.015f, 0.075f), _chrome, Quaternion.Euler(90f, 0f, 0f));
            }
            Cyl(root, "Chop_SawBlade", new Vector3(cx + 0.84f, deckTopY + 1.92f, backInnerZ + 0.10f), new Vector3(0.36f, 0.015f, 0.36f), _chrome, Quaternion.Euler(90f, 0f, 0f));
            Box(root, "Chop_Crowbar", new Vector3(cx + 0.48f, deckTopY + 1.86f, backInnerZ + 0.10f), new Vector3(0.04f, 0.56f, 0.025f), _crimson, Quaternion.Euler(0f, 0f, -12f));

            // Rolling red mechanic tool chest on 4 casters grounded flush on deckTopY (back-left)
            BuildToolChest(root, "Chop_ToolChest", new Vector3(minX + 0.98f, deckTopY, backInnerZ + 0.38f));

            // Stacked rubber tires with chrome hub rims grounded flush on deckTopY (back-right)
            for (int t = 0; t < 4; t++)
            {
                float ty = deckTopY + 0.11f + t * 0.22f;
                Cyl(root, "Chop_Tire_" + t, new Vector3(maxX - 0.72f, ty, backInnerZ + 0.46f), new Vector3(0.66f, 0.11f, 0.66f), _rubberDark);
                Cyl(root, "Chop_Rim_" + t, new Vector3(maxX - 0.72f, ty + 0.005f, backInnerZ + 0.46f), new Vector3(0.34f, 0.112f, 0.34f), _chrome);
            }

            // Three heavy steel oil drums grounded flush on deckTopY
            BuildOilDrum(root, "Chop_OilDrumBL", new Vector3(minX + 0.48f, deckTopY, backInnerZ + 1.10f), _drumRust);
            BuildOilDrum(root, "Chop_OilDrumBR", new Vector3(maxX - 0.52f, deckTopY, backInnerZ + 1.25f), _drumBlue);
            BuildOilDrum(root, "Chop_OilDrumMid", new Vector3(cx, deckTopY, backInnerZ + 0.42f), _drumRust);

            // Dedicated Chop Shop Parts Fence + Torch & Strip Bench (flanking center aisle, clear of SchemeStation_Chop)
            BuildSchemeStoreCounter(root, "Chop_StoreCounter", new Vector3(minX + 0.72f, deckTopY, 17.85f), "Chop Shop Parts Fence", "parts", "ashford_chop_shop", _crimson, _glowGold, 90f);
            BuildSchemeProcessBench(root, "Chop_ProcessBench", new Vector3(maxX - 0.72f, deckTopY, 17.85f), "Torch & Strip Bench", "parts", _obsidian, _glowGold, -90f);

            TranslateGroup(root, KiosksDx, KiosksDz);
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

        // ------------------------------------------------------------------ 5. SHROOM CELLAR (CAPS)

        private void BuildShroomCellarBuilding()
        {
            // Enclosed 5.2m x 5.2m x 3.4m stone & timber mycology house: X 32.40..37.60, Z 50.20..55.40,
            // doorway facing south (-Z) at z = 50.20.
            GameObject group = new GameObject("Dressing_ShroomCellar");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float minX = 32.40f;
            const float maxX = 37.60f;
            const float minZ = 50.20f;
            const float maxZ = 55.40f;
            const float cx = (minX + maxX) * 0.5f; // 35.00
            const float floorY = 0.02f;
            const float deckTopY = floorY + 0.06f;
            const float wallH = 3.40f;
            const float ceilY = deckTopY + wallH;
            const float backInnerZ = maxZ - 0.16f; // 55.24

            BuildEnclosedShell(root, new EnclosedShellSpec
            {
                Prefix = "Shroom",
                MinX = minX,
                MaxX = maxX,
                MinZ = minZ,
                MaxZ = maxZ,
                FloorY = floorY,
                WallHeight = wallH,
                DoorWidth = 2.00f,
                DoorHeight = 2.50f,
                FrontFacesPositiveZ = false,
                RollUpBayDoor = false,
                FloorMat = _stoneCellar,
                WallMat = _stoneCellar,
                TrimMat = _woodDark,
                CeilingMat = _woodDark,
                WindowMat = _windowGlass,
                NeonPrimary = _glowViolet,
                NeonSecondary = _glowCyan
            });

            // Heavy dark timber ceiling beams + interior wall pilasters
            float[] beamZ = { 51.40f, 52.80f, 54.20f };
            for (int b = 0; b < beamZ.Length; b++)
            {
                Box(root, "Shroom_Beam_" + b, new Vector3(cx, ceilY - 0.11f, beamZ[b]), new Vector3(4.84f, 0.20f, 0.18f), _woodDark);
                Box(root, "Shroom_PilasterL_" + b, new Vector3(minX + 0.20f, deckTopY + wallH * 0.5f, beamZ[b]), new Vector3(0.12f, wallH, 0.14f), _woodDark);
                Box(root, "Shroom_PilasterR_" + b, new Vector3(maxX - 0.20f, deckTopY + wallH * 0.5f, beamZ[b]), new Vector3(0.12f, wallH, 0.14f), _woodDark);
            }

            // Overhead copper misting ceiling pipe network with 10 chrome misting nozzles & back supply risers
            float[] pipeX = { cx - 1.35f, cx + 1.35f };
            for (int p = 0; p < pipeX.Length; p++)
            {
                Cyl(root, "Shroom_PipeRun_" + p, new Vector3(pipeX[p], ceilY - 0.28f, 52.80f), new Vector3(0.055f, 2.20f, 0.055f), _copperPipe, Quaternion.Euler(90f, 0f, 0f));
                Cyl(root, "Shroom_PipeRiser_" + p, new Vector3(pipeX[p], deckTopY + 1.56f, backInnerZ - 0.16f), new Vector3(0.05f, 1.56f, 0.05f), _copperPipe);
                for (int n = 0; n < 5; n++)
                {
                    float nz = 51.10f + n * 0.85f;
                    Cyl(root, "Shroom_Nozzle_" + p + "_" + n, new Vector3(pipeX[p], ceilY - 0.34f, nz), new Vector3(0.03f, 0.05f, 0.03f), _chrome);
                }
            }
            Cyl(root, "Shroom_PipeCross", new Vector3(cx, ceilY - 0.28f, backInnerZ - 0.16f), new Vector3(0.055f, 1.38f, 0.055f), _copperPipe, Quaternion.Euler(0f, 0f, 90f));

            // 4 Hanging bioluminescent cage pendant lamps
            float[] pendZ = { 51.85f, 53.75f };
            for (int pz = 0; pz < pendZ.Length; pz++)
            {
                for (int px = -1; px <= 1; px += 2)
                {
                    float xPos = cx + px * 0.92f;
                    Cyl(root, "Shroom_LampCord_" + pz + "_" + (px + 1), new Vector3(xPos, ceilY - 0.24f, pendZ[pz]), new Vector3(0.02f, 0.24f, 0.02f), _obsidian);
                    Cyl(root, "Shroom_LampShade_" + pz + "_" + (px + 1), new Vector3(xPos, ceilY - 0.48f, pendZ[pz]), new Vector3(0.26f, 0.08f, 0.26f), _copperPipe);
                    Sph(root, "Shroom_LampBulb_" + pz + "_" + (px + 1), new Vector3(xPos, ceilY - 0.56f, pendZ[pz]), new Vector3(0.14f, 0.14f, 0.14f), ((pz + px) % 2 == 0) ? _glowCyan : _glowViolet);
                }
            }

            // Moody teal & violet bioluminescent interior lighting
            AddPointLight(root, "Shroom_BioLightA", new Vector3(cx - 0.85f, ceilY - 0.65f, 52.30f), new Color(0.22f, 0.94f, 0.88f), 2.8f, 8.8f);
            AddPointLight(root, "Shroom_BioLightB", new Vector3(cx + 0.85f, ceilY - 0.65f, 53.65f), new Color(0.72f, 0.34f, 1f), 2.6f, 8.8f);

            // Twin grounded 3-tier steel misting racks along back wall + 2 flanking racks on back side walls
            BuildShroomMistingRack(root, "Shroom_RackBL", new Vector3(cx - 1.48f, deckTopY, backInnerZ - 0.34f), true);
            BuildShroomMistingRack(root, "Shroom_RackBR", new Vector3(cx + 1.48f, deckTopY, backInnerZ - 0.34f), false);
            BuildShroomMistingRack(root, "Shroom_RackSideL", new Vector3(minX + 0.52f, deckTopY, 53.95f), false, 90f);
            BuildShroomMistingRack(root, "Shroom_RackSideR", new Vector3(maxX - 0.52f, deckTopY, 53.95f), true, -90f);

            // Center 3-tier backlit glass inoculation jar wall between the back racks (15 glowing spore jars)
            float[] jarY = { 0.86f, 1.34f, 1.82f };
            for (int tier = 0; tier < jarY.Length; tier++)
            {
                float sy = deckTopY + jarY[tier];
                Box(root, "Shroom_JarShelf_" + tier, new Vector3(cx, sy, backInnerZ - 0.20f), new Vector3(1.52f, 0.045f, 0.28f), _glassShelf);
                Box(root, "Shroom_JarShelfLED_" + tier, new Vector3(cx, sy - 0.03f, backInnerZ - 0.14f), new Vector3(1.42f, 0.02f, 0.03f), (tier % 2 == 0) ? _glowCyan : _glowViolet);
                for (int j = 0; j < 5; j++)
                {
                    float jx = cx - 0.56f + j * 0.28f;
                    Cyl(root, "InocJar_" + tier + "_" + j, new Vector3(jx, sy + 0.115f, backInnerZ - 0.20f), new Vector3(0.11f, 0.10f, 0.11f), _glassShelf);
                    Sph(root, "InocSpore_" + tier + "_" + j, new Vector3(jx, sy + 0.105f, backInnerZ - 0.20f), new Vector3(0.08f, 0.10f, 0.08f), ((tier + j) % 2 == 0) ? _glowCyan : _glowViolet);
                    Cyl(root, "InocLid_" + tier + "_" + j, new Vector3(jx, sy + 0.225f, backInnerZ - 0.20f), new Vector3(0.10f, 0.018f, 0.10f), _chrome);
                }
            }

            // Neon spore emblem mounted high on center back wall
            BuildNeonSporeEmblem(root, "Shroom_SporeEmblem", new Vector3(cx, deckTopY + 2.68f, backInnerZ - 0.08f));

            // Dedicated Shroom Cellar Counter & Fruiting Bench (flanking wide center aisle)
            BuildSchemeStoreCounter(root, "Shroom_StoreCounter", new Vector3(minX + 0.72f, deckTopY, 52.05f), "Shroom Cellar Counter", "caps", "ashford_shroom_cellar", _woodDark, _glowCyan, 90f);
            BuildSchemeProcessBench(root, "Shroom_ProcessBench", new Vector3(maxX - 0.72f, deckTopY, 52.05f), "Mycology Fruiting Bench", "caps", _obsidian, _glowViolet, -90f);

            TranslateGroup(root, ShroomDx, ShroomDz);
        }

        private void BuildShroomMistingRack(Transform parent, string name, Vector3 floorPos, bool cyanFirst, float yaw = 0f)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos;
            if (Mathf.Abs(yaw) > 0.01f) go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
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
            Cyl(t, "EmblemStem", new Vector3(0f, -0.10f, 0f), new Vector3(0.09f, 0.16f, 0.06f), _glowCyan);
            Sph(t, "EmblemCap", new Vector3(0f, 0.10f, 0f), new Vector3(0.52f, 0.28f, 0.09f), _glowViolet);
            Sph(t, "EmblemSpotL", new Vector3(-0.14f, 0.14f, -0.04f), new Vector3(0.08f, 0.08f, 0.04f), _glowCyan);
            Sph(t, "EmblemSpotR", new Vector3(0.14f, 0.13f, -0.04f), new Vector3(0.07f, 0.07f, 0.04f), _glowCyan);
        }

        // ------------------------------------------------------------------ 6. KITCHEN ELIXIR LAB (ELIXIR)

        private void BuildKitchenLabBuilding()
        {
            // Enclosed 4.6m x 6.4m x 3.4m stainless-steel underground chemistry lab: X 100.20..104.80, Z 15.00..21.40,
            // doorway at z = 21.40 (+Z).
            GameObject group = new GameObject("Dressing_KitchenLab");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float minX = 100.20f;
            const float maxX = 104.80f;
            const float minZ = 15.00f;
            const float maxZ = 21.40f;
            const float cx = (minX + maxX) * 0.5f; // 102.50
            const float floorY = 0.02f;
            const float deckTopY = floorY + 0.06f;
            const float wallH = 3.40f;
            const float ceilY = deckTopY + wallH;
            const float backInnerZ = minZ + 0.16f; // 15.16

            BuildEnclosedShell(root, new EnclosedShellSpec
            {
                Prefix = "Lab",
                MinX = minX,
                MaxX = maxX,
                MinZ = minZ,
                MaxZ = maxZ,
                FloorY = floorY,
                WallHeight = wallH,
                DoorWidth = 2.00f,
                DoorHeight = 2.50f,
                FrontFacesPositiveZ = true,
                RollUpBayDoor = false,
                FloorMat = _obsidian,
                WallMat = _steelBrushed,
                TrimMat = _steelDark,
                CeilingMat = _steelBrushed,
                WindowMat = _windowGlass,
                NeonPrimary = _glowCyan,
                NeonSecondary = _glowWarm
            });

            // Yellow-black hazard threshold strip at lab entry doorway
            BuildHazardStrip(root, "Lab_FloorHazard", new Vector3(cx, deckTopY + 0.008f, maxZ - 0.14f), 1.98f, 0.14f, 10);

            // Stainless horizontal wall panel seams on back wall
            Box(root, "Lab_WallSeamA", new Vector3(cx, deckTopY + 1.10f, backInnerZ + 0.02f), new Vector3(4.24f, 0.03f, 0.02f), _steelDark);
            Box(root, "Lab_WallSeamB", new Vector3(cx, deckTopY + 2.20f, backInnerZ + 0.02f), new Vector3(4.24f, 0.03f, 0.02f), _steelDark);

            // Overhead stainless ceiling vent ducts + twin exterior roof exhaust stacks
            float[] ductX = { cx - 1.25f, cx + 1.25f };
            for (int d = 0; d < ductX.Length; d++)
            {
                Cyl(root, "Lab_CeilDuct_" + d, new Vector3(ductX[d], ceilY - 0.22f, 18.20f), new Vector3(0.28f, 2.70f, 0.28f), _chrome, Quaternion.Euler(90f, 0f, 0f));
                Cyl(root, "Lab_RoofStack_" + d, new Vector3(ductX[d], ceilY + 0.62f, 16.40f), new Vector3(0.36f, 0.56f, 0.36f), _chrome);
                Cyl(root, "Lab_RoofCap_" + d, new Vector3(ductX[d], ceilY + 1.22f, 16.40f), new Vector3(0.46f, 0.05f, 0.46f), _steelDark);
            }

            // 4 Bright clinical blue-white fluorescent ceiling light troffers
            float[] lightZ = { 16.65f, 18.20f, 19.75f };
            for (int l = 0; l < lightZ.Length; l++)
            {
                Box(root, "Lab_TrofferFrame_" + l, new Vector3(cx, ceilY - 0.06f, lightZ[l]), new Vector3(1.64f, 0.07f, 0.32f), _obsidian);
                Box(root, "Lab_TrofferTube_" + l, new Vector3(cx, ceilY - 0.105f, lightZ[l]), new Vector3(1.52f, 0.025f, 0.22f), _glowLabWhite);
            }

            // Full-width brushed stainless-steel fume hood along back wall with glass sash & internal work lights
            Box(root, "Lab_FumeHoodBox", new Vector3(cx, ceilY - 0.42f, backInnerZ + 0.52f), new Vector3(4.12f, 0.56f, 1.02f), _steelBrushed);
            Box(root, "Lab_FumeSash", new Vector3(cx, ceilY - 0.74f, backInnerZ + 1.02f), new Vector3(4.02f, 0.18f, 0.03f), _windowGlass);
            Box(root, "Lab_FumeTubeL", new Vector3(cx - 0.95f, ceilY - 0.72f, backInnerZ + 0.52f), new Vector3(1.40f, 0.04f, 0.08f), _glowLabWhite);
            Box(root, "Lab_FumeTubeR", new Vector3(cx + 0.95f, ceilY - 0.72f, backInnerZ + 0.52f), new Vector3(1.40f, 0.04f, 0.08f), _glowLabWhite);

            // Clinical blue-white + warm amber reaction interior lighting
            AddPointLight(root, "Lab_ClinicalLight", new Vector3(cx - 0.50f, ceilY - 0.55f, 19.30f), new Color(0.76f, 0.94f, 1f), 2.8f, 9.0f);
            AddPointLight(root, "Lab_AmberGlow", new Vector3(cx + 0.55f, ceilY - 0.75f, 16.35f), new Color(1f, 0.74f, 0.30f), 2.2f, 7.5f);

            // Grounded 2-tier stainless chemistry rack along back wall with 8 glowing cobalt/gold boiling flasks & condenser coils
            for (int px = -1; px <= 1; px += 2)
            {
                Cyl(root, "Lab_RackPostF_" + (px + 1), new Vector3(cx + px * 1.80f, deckTopY + 1.10f, backInnerZ + 0.50f), new Vector3(0.035f, 1.10f, 0.035f), _chrome);
                Cyl(root, "Lab_RackPostB_" + (px + 1), new Vector3(cx + px * 1.80f, deckTopY + 1.10f, backInnerZ + 0.14f), new Vector3(0.035f, 1.10f, 0.035f), _chrome);
            }
            Box(root, "Lab_ShelfLow", new Vector3(cx, deckTopY + 0.96f, backInnerZ + 0.32f), new Vector3(3.68f, 0.05f, 0.42f), _steelBrushed);
            Box(root, "Lab_ShelfHigh", new Vector3(cx, deckTopY + 1.66f, backInnerZ + 0.32f), new Vector3(3.68f, 0.05f, 0.36f), _glassShelf);
            Box(root, "Lab_ShelfLED", new Vector3(cx, deckTopY + 1.62f, backInnerZ + 0.24f), new Vector3(3.54f, 0.02f, 0.03f), _glowCyan);

            for (int f = 0; f < 8; f++)
            {
                float fx = cx - 1.54f + f * 0.44f;
                Material liquidMat = (f % 2 == 0) ? _glowCyan : _glowGold;
                Sph(root, "LabFlaskHi_" + f, new Vector3(fx, deckTopY + 1.79f, backInnerZ + 0.32f), new Vector3(0.18f, 0.18f, 0.18f), liquidMat);
                Cyl(root, "LabNeckHi_" + f, new Vector3(fx, deckTopY + 1.93f, backInnerZ + 0.32f), new Vector3(0.05f, 0.08f, 0.05f), _glassShelf);
                Cyl(root, "LabBeakerLo_" + f, new Vector3(fx, deckTopY + 1.10f, backInnerZ + 0.32f), new Vector3(0.12f, 0.11f, 0.12f), _glassShelf);
                Cyl(root, "LabLiquidLo_" + f, new Vector3(fx, deckTopY + 1.07f, backInnerZ + 0.32f), new Vector3(0.095f, 0.07f, 0.095f), (f % 2 == 0) ? _glowGold : _glowCyan);
                if (f % 2 == 0)
                {
                    Cyl(root, "LabCoilPipe_" + f, new Vector3(fx + 0.22f, deckTopY + 2.02f, backInnerZ + 0.32f), new Vector3(0.028f, 0.24f, 0.028f), _copperPipe, Quaternion.Euler(0f, 0f, 90f));
                    Cyl(root, "LabCondenser_" + f, new Vector3(fx + 0.22f, deckTopY + 1.40f, backInnerZ + 0.38f), new Vector3(0.07f, 0.24f, 0.07f), _glassShelf);
                    Cyl(root, "LabCoilCore_" + f, new Vector3(fx + 0.22f, deckTopY + 1.40f, backInnerZ + 0.38f), new Vector3(0.03f, 0.22f, 0.03f), _copperPipe);
                }
            }

            // Side-wall grounded pressurized gas cylinders (back-right) & yellow chemical safety cabinet (back-left)
            for (int c = 0; c < 2; c++)
            {
                float czTank = backInnerZ + 1.15f + c * 0.42f;
                Cyl(root, "Lab_GasTank_" + c, new Vector3(maxX - 0.42f, deckTopY + 0.62f, czTank), new Vector3(0.26f, 0.62f, 0.26f), (c == 0) ? _drumBlue : _chrome);
                Sph(root, "Lab_GasDome_" + c, new Vector3(maxX - 0.42f, deckTopY + 1.24f, czTank), new Vector3(0.26f, 0.20f, 0.26f), (c == 0) ? _drumBlue : _chrome);
                Cyl(root, "Lab_GasValve_" + c, new Vector3(maxX - 0.42f, deckTopY + 1.38f, czTank), new Vector3(0.06f, 0.08f, 0.06f), _brass);
            }
            Box(root, "Lab_SafetyCab", new Vector3(minX + 0.44f, deckTopY + 0.78f, backInnerZ + 1.35f), new Vector3(0.46f, 1.56f, 0.88f), _hazardYellow);
            Box(root, "Lab_SafetyCabSeam", new Vector3(minX + 0.68f, deckTopY + 0.78f, backInnerZ + 1.35f), new Vector3(0.02f, 1.44f, 0.03f), _obsidian);
            Box(root, "Lab_SafetyCabSign", new Vector3(minX + 0.68f, deckTopY + 1.18f, backInnerZ + 1.35f), new Vector3(0.02f, 0.22f, 0.42f), _crimson);

            // Dedicated Kitchen Lab Reagent Counter + Elixir Distill & Boil Bench (flanking center aisle)
            BuildSchemeStoreCounter(root, "Lab_StoreCounter", new Vector3(minX + 0.72f, deckTopY, 18.45f), "Kitchen Lab Reagent Counter", "elixir", "ashford_kitchen_lab", _obsidian, _glowCyan, 90f);
            BuildSchemeProcessBench(root, "Lab_ProcessBench", new Vector3(maxX - 0.72f, deckTopY, 18.45f), "Elixir Distill & Boil Bench", "elixir", _chrome, _glowGold, -90f);

            TranslateGroup(root, KiosksDx, KiosksDz);
        }

        // ------------------------------------------------------------------ 7. BRICK PRESS ROOM (BLOCKS)

        private void BuildPressRoomBuilding()
        {
            // Enclosed 4.8m x 6.4m x 3.4m industrial warehouse vault: X 105.20..110.00, Z 15.00..21.40,
            // steel roll-up bay framing at z = 21.40 (+Z).
            GameObject group = new GameObject("Dressing_PressRoom");
            group.transform.SetParent(transform, false);
            Transform root = group.transform;

            const float minX = 105.20f;
            const float maxX = 110.00f;
            const float minZ = 15.00f;
            const float maxZ = 21.40f;
            const float cx = (minX + maxX) * 0.5f; // 107.60
            const float floorY = 0.02f;
            const float deckTopY = floorY + 0.06f;
            const float wallH = 3.40f;
            const float ceilY = deckTopY + wallH;
            const float backInnerZ = minZ + 0.16f; // 15.16

            BuildEnclosedShell(root, new EnclosedShellSpec
            {
                Prefix = "Press",
                MinX = minX,
                MaxX = maxX,
                MinZ = minZ,
                MaxZ = maxZ,
                FloorY = floorY,
                WallHeight = wallH,
                DoorWidth = 2.20f,
                DoorHeight = 2.58f,
                FrontFacesPositiveZ = true,
                RollUpBayDoor = true,
                FloorMat = _concreteFloor,
                WallMat = _steelDark,
                TrimMat = _obsidian,
                CeilingMat = _obsidian,
                WindowMat = _smokedGlass,
                NeonPrimary = _glowAmberBeacon,
                NeonSecondary = _glowWarm
            });

            // Hazard threshold strip at warehouse bay doorway
            BuildHazardStrip(root, "Press_FloorHazard", new Vector3(cx, deckTopY + 0.008f, maxZ - 0.14f), 2.18f, 0.14f, 10);

            // Twin amber warning beacons mounted on front roof parapet corners
            for (int b = -1; b <= 1; b += 2)
            {
                float bx = cx + b * 2.02f;
                Cyl(root, "Press_BeaconBase_" + (b + 1), new Vector3(bx, ceilY + 0.76f, maxZ - 0.08f), new Vector3(0.18f, 0.05f, 0.18f), _obsidian);
                Cyl(root, "Press_BeaconDome_" + (b + 1), new Vector3(bx, ceilY + 0.88f, maxZ - 0.08f), new Vector3(0.14f, 0.09f, 0.14f), _glowAmberBeacon);
            }

            // Heavy steel roof girders + 4 hanging industrial amber/warm cage pendant lamps
            float[] girderZ = { 16.50f, 18.20f, 19.90f };
            for (int g = 0; g < girderZ.Length; g++)
            {
                Box(root, "Press_Girder_" + g, new Vector3(cx, ceilY - 0.12f, girderZ[g]), new Vector3(4.46f, 0.20f, 0.18f), _steelDark);
            }
            float[] pendZ = { 16.75f, 19.65f };
            for (int pz = 0; pz < pendZ.Length; pz++)
            {
                for (int px = -1; px <= 1; px += 2)
                {
                    float xPos = cx + px * 1.05f;
                    Cyl(root, "Press_LampRod_" + pz + "_" + (px + 1), new Vector3(xPos, ceilY - 0.24f, pendZ[pz]), new Vector3(0.025f, 0.24f, 0.025f), _steelDark);
                    Cyl(root, "Press_LampShade_" + pz + "_" + (px + 1), new Vector3(xPos, ceilY - 0.48f, pendZ[pz]), new Vector3(0.32f, 0.09f, 0.32f), _obsidian);
                    Sph(root, "Press_LampBulb_" + pz + "_" + (px + 1), new Vector3(xPos, ceilY - 0.56f, pendZ[pz]), new Vector3(0.15f, 0.15f, 0.15f), (pz == 0) ? _glowAmberBeacon : _glowWarm);
                }
            }

            AddPointLight(root, "Press_LightAmber", new Vector3(cx, ceilY - 0.60f, 19.20f), new Color(1f, 0.74f, 0.32f), 2.8f, 9.0f);
            AddPointLight(root, "Press_BackGlow", new Vector3(cx, ceilY - 0.65f, 16.20f), new Color(1f, 0.56f, 0.16f), 2.4f, 8.0f);

            // Towering hydraulic press gantry centered at back wall with yellow/black hazard crosshead
            BuildHydraulicPressGantry(root, "Press_HydraulicGantry", new Vector3(cx, deckTopY, backInnerZ + 0.50f));

            // Stacked wooden pallets of wrapped white wholesale bricks grounded flush on deckTopY (left flank)
            BuildBrickPallet(root, "Press_PalletBackL", new Vector3(minX + 0.78f, deckTopY, backInnerZ + 0.54f));
            BuildBrickPallet(root, "Press_PalletMidL", new Vector3(minX + 0.78f, deckTopY, backInnerZ + 1.48f));

            // Twin heavy 3-tier industrial steel shelving units grounded flush on deckTopY (right flank)
            BuildIndustrialBrickShelf(root, "Press_SteelShelfBackR", new Vector3(maxX - 0.72f, deckTopY, backInnerZ + 0.52f));
            BuildIndustrialBrickShelf(root, "Press_SteelShelfMidR", new Vector3(maxX - 0.72f, deckTopY, backInnerZ + 1.48f));

            // Dedicated Press Room Wholesale Counter + Hydraulic Brick Press Bench (flanking center aisle)
            BuildSchemeStoreCounter(root, "Press_StoreCounter", new Vector3(minX + 0.74f, deckTopY, 18.70f), "Press Room Wholesale Counter", "blocks", "ashford_press_room", _woodDark, _glowGold, 90f);
            BuildSchemeProcessBench(root, "Press_ProcessBench", new Vector3(maxX - 0.74f, deckTopY, 18.70f), "Hydraulic Brick Press Bench", "blocks", _obsidian, _glowWarm, -90f);

            TranslateGroup(root, KiosksDx, KiosksDz);
        }

        private void BuildHydraulicPressGantry(Transform parent, string name, Vector3 floorPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos;
            Transform t = go.transform;

            // Grounded anvil base plate + twin vertical steel gantry columns
            Box(t, "AnvilBase", new Vector3(0f, 0.18f, 0f), new Vector3(1.24f, 0.36f, 0.62f), _obsidian);
            Box(t, "AnvilBed", new Vector3(0f, 0.40f, 0f), new Vector3(1.06f, 0.08f, 0.52f), _steelBrushed);
            Box(t, "ColumnL", new Vector3(-0.54f, 1.42f, 0f), new Vector3(0.15f, 2.84f, 0.24f), _steelDark);
            Box(t, "ColumnR", new Vector3(0.54f, 1.42f, 0f), new Vector3(0.15f, 2.84f, 0.24f), _steelDark);

            // Massive top crosshead beam with yellow/black hazard stripe bar
            Box(t, "Crosshead", new Vector3(0f, 2.74f, 0f), new Vector3(1.38f, 0.30f, 0.36f), _obsidian);
            BuildHazardStrip(t, "CrossheadHazard", new Vector3(0f, 2.74f, 0.19f), 1.30f, 0.12f, 6, true);

            // Hydraulic cylinder, chrome piston ram, steel press platen & pressed brick
            Cyl(t, "HydroCylinder", new Vector3(0f, 2.24f, 0f), new Vector3(0.30f, 0.38f, 0.30f), _steelDark);
            Cyl(t, "HydroPiston", new Vector3(0f, 1.60f, 0f), new Vector3(0.15f, 0.42f, 0.15f), _chrome);
            Box(t, "PressPlaten", new Vector3(0f, 1.12f, 0f), new Vector3(0.84f, 0.11f, 0.44f), _hazardYellow);
            Box(t, "PressedBrick", new Vector3(0f, 0.54f, 0f), new Vector3(0.48f, 0.18f, 0.32f), _brickWrap);
            Box(t, "PressGauge", new Vector3(0.54f, 1.78f, 0.14f), new Vector3(0.15f, 0.15f, 0.04f), _glowAmberBeacon);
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

        private void BuildDoubleSidedBladeSign(Transform parent, string name, Vector3 pos, Quaternion rot, float w, float h, Material borderMat, Material innerMat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            Transform t = go.transform;
            Box(t, "Back", Vector3.zero, new Vector3(w, h, 0.06f), _obsidian);
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = (side > 0) ? "F" : "B";
                Box(t, "TubeTop_" + tag, new Vector3(0f, h * 0.40f, side * 0.04f), new Vector3(w * 0.88f, 0.04f, 0.03f), borderMat);
                Box(t, "TubeBot_" + tag, new Vector3(0f, -h * 0.40f, side * 0.04f), new Vector3(w * 0.88f, 0.04f, 0.03f), borderMat);
                Box(t, "TubeMid_" + tag, new Vector3(0f, 0f, side * 0.045f), new Vector3(w * 0.68f, 0.10f, 0.03f), innerMat);
            }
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

        private Material MakeGlass(Shader shader, Color color, float smoothness)
        {
            Material m = new Material(shader);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", 0.10f);
            m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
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
