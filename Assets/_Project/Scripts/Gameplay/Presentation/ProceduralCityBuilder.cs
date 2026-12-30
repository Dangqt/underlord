using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// 3D Runtime Procedural City Builder driven by Worley F1 cellular noise (F1CityGenerator).
    /// Constructs 7 distinct Schedule I-inspired towns scaled by city tier (Tier 2..8:
    /// Red Mesa -> Millport -> St. Jude Parish -> Timberline -> Cedar Crest -> Caldera -> New York)
    /// at a clean world offset (0, 0, 400) so authored City_Ashford / City_B geometry is untouched.
    ///
    /// Triggered automatically when travelling via [M] Map to any procedural city (Cities 3..8),
    /// OR press [F7] anytime during play to preview and walk through all 7 towns (Tier 2..8) live!
    /// </summary>
    public sealed class ProceduralCityBuilder : MonoBehaviour
    {
        private enum TownBiome
        {
            RedMesa,
            Millport,
            StJude,
            Timberline,
            CedarCrest,
            Caldera,
            NewYork
        }

        private sealed class TownBiomeProfile
        {
            public TownBiome biome;
            public string displayName;
            public Color[] facadeColors;
            public Color towerColor;
            public Color fringeColor;
            public Color asphaltColor;
            public Color sidewalkColor;
            public Color curbColor;
            public Color trimColor;
            public Color corniceColor;
            public Color awningA;
            public Color awningB;
            public Color neonPrimary;
            public Color neonSecondary;
            public Color lampBulbColor;
            public Color lampLightColor;
            public bool hasIronBalconies;
            public bool hasPitchedRoofAccent;
            public bool hasForgeVentsAndStacks;
            public bool hasSkyscraperBillboards;
            public bool useYellowCabs;
        }

        private static readonly Vector3 ProceduralOrigin = new Vector3(0f, 0f, 400f);

        private static readonly string[] PreviewCityIds =
        {
            "red_mesa",
            "millport",
            "st_jude",
            "timberline",
            "cedar_crest",
            "caldera",
            "new_york"
        };

        private static readonly int[] PreviewCityTiers = { 2, 3, 4, 5, 6, 7, 8 };

        private static readonly Color[] VintageCarColors =
        {
            new Color(0.68f, 0.20f, 0.18f, 1f), // vintage burgundy
            new Color(0.20f, 0.46f, 0.48f, 1f), // retro teal
            new Color(0.84f, 0.76f, 0.56f, 1f), // desert cream
            new Color(0.26f, 0.36f, 0.24f, 1f), // forest olive
            new Color(0.22f, 0.28f, 0.46f, 1f), // midnight navy
            new Color(0.74f, 0.40f, 0.18f, 1f)  // burnt copper
        };

        public static ProceduralCityBuilder Instance { get; private set; }

        public bool IsInProceduralCity { get { return _cityRoot != null; } }
        public string ActiveCityId { get { return _activeCityId; } }
        public GeneratedCityLayout ActiveLayout { get { return _activeLayout; } }

        private GameObject _cityRoot;
        private string _activeCityId = "";
        private GeneratedCityLayout _activeLayout;
        private Vector3 _savedReturnPos;
        private bool _hasSavedReturnPos;
        private int _previewIndex = -1;

        private readonly List<Material> _ownedMaterials = new List<Material>();
        private string _hudInfo = "";
        private float _hudTimer;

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
            if (!name.StartsWith("City_", StringComparison.OrdinalIgnoreCase)) return;
            if (Instance != null) return;
            GameObject go = new GameObject("ProceduralCityBuilder");
            go.AddComponent<ProceduralCityBuilder>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            ClearProceduralCity(false);
        }

        private void Update()
        {
            if (_hudTimer > 0f)
            {
                _hudTimer -= Time.unscaledDeltaTime;
                if (_hudTimer <= 0f) _hudInfo = "";
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F7))
            {
                _previewIndex++;
                if (_previewIndex >= PreviewCityIds.Length)
                {
                    _previewIndex = -1;
                    ClearProceduralCity(true);
                    ShowHud("Returned to Authored City", 3.0f);
                }
                else
                {
                    string cid = PreviewCityIds[_previewIndex];
                    int tier = PreviewCityTiers[_previewIndex];
                    BuildAndTeleport(cid, tier);
                }
            }
#endif
        }

        // ------------------------------------------------------------------ Public Build & Teleport

        public void BuildAndTeleport(string cityId, int unlockLevel)
        {
            Transform player = FindPlayerRoot();
            if (!_hasSavedReturnPos && player != null && !IsInProceduralCity)
            {
                _savedReturnPos = player.position;
                _hasSavedReturnPos = true;
            }

            ClearProceduralCity(false);

            GeneratedCityLayout layout = F1CityGenerator.Generate(cityId, unlockLevel);
            _activeLayout = layout;
            _activeCityId = layout.cityId;

            _cityRoot = new GameObject("ProceduralCity_" + layout.cityId);
            _cityRoot.transform.SetParent(transform, false);
            _cityRoot.transform.position = ProceduralOrigin;

            BuildGeometry(layout, _cityRoot.transform);

            if (player != null)
            {
                TeleportPlayer(player, ProceduralOrigin + new Vector3(layout.spawnX, 1.15f, layout.spawnZ));
            }

            TownBiomeProfile profile = ProfileForCity(layout.cityId);
            string msg = "F1 PROCEDURAL TOWN · " + profile.displayName
                + " (" + layout.sizeSpec.sizeLabel + " · Tier " + layout.unlockLevel + " · "
                + layout.buildings.Count.ToString(CultureInfo.InvariantCulture) + " buildings · Max "
                + layout.sizeSpec.maxStories + " floors)   [F7] Next Town / Return";
            ShowHud(msg, 6.0f);
        }

        public void ClearProceduralCity(bool returnPlayer)
        {
            if (returnPlayer && _hasSavedReturnPos)
            {
                Transform player = FindPlayerRoot();
                if (player != null) TeleportPlayer(player, _savedReturnPos);
                _hasSavedReturnPos = false;
            }
            if (_cityRoot != null)
            {
                Destroy(_cityRoot);
                _cityRoot = null;
            }
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
            _activeCityId = "";
            _activeLayout = null;
        }

        // ------------------------------------------------------------------ 3D Construction

        private void BuildGeometry(GeneratedCityLayout layout, Transform root)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader glow = Shader.Find("Underlord/EmissiveGlow");
            if (glow == null) glow = lit;

            TownBiomeProfile p = ProfileForCity(layout.cityId);

            // Core architectural materials
            Material[] facadeMats = new Material[p.facadeColors.Length];
            for (int i = 0; i < p.facadeColors.Length; i++)
                facadeMats[i] = MakeLit(lit, p.facadeColors[i], 0.08f, 0.34f);

            Material towerMat = MakeLit(lit, p.towerColor, p.biome == TownBiome.NewYork ? 0.62f : 0.45f, p.biome == TownBiome.NewYork ? 0.88f : 0.72f);
            Material fringeMat = MakeLit(lit, p.fringeColor, 0.04f, p.biome == TownBiome.Millport ? 0.65f : 0.18f);
            Material asphaltMat = MakeLit(lit, p.asphaltColor, 0.02f, 0.24f);
            Material sidewalkMat = MakeLit(lit, p.sidewalkColor, 0.02f, 0.22f);
            Material curbMat = MakeLit(lit, p.curbColor, 0.04f, 0.26f);
            Material trimMat = MakeLit(lit, p.trimColor, 0.18f, 0.38f);
            Material corniceMat = MakeLit(lit, p.corniceColor, 0.12f, 0.32f);
            Material awningMatA = MakeLit(lit, p.awningA, 0.02f, 0.22f);
            Material awningMatB = MakeLit(lit, p.awningB, 0.02f, 0.22f);
            Material darkFrameMat = MakeLit(lit, new Color(0.09f, 0.09f, 0.10f, 1f), 0.25f, 0.36f);
            Material doorWoodMat = MakeLit(lit, new Color(0.24f, 0.15f, 0.10f, 1f), 0.08f, 0.32f);
            Material ironMat = MakeLit(lit, new Color(0.11f, 0.12f, 0.13f, 1f), 0.72f, 0.48f);
            Material chromeMat = MakeLit(lit, new Color(0.76f, 0.80f, 0.84f, 1f), 0.84f, 0.86f);
            Material laneYellowMat = MakeLit(lit, new Color(0.90f, 0.70f, 0.18f, 1f), 0.0f, 0.25f);
            Material crosswalkWhiteMat = MakeLit(lit, new Color(0.88f, 0.88f, 0.86f, 1f), 0.0f, 0.22f);

            // Prop materials
            Material dumpsterMat = MakeLit(lit, p.biome == TownBiome.Caldera ? new Color(0.36f, 0.22f, 0.16f, 1f) : new Color(0.18f, 0.30f, 0.22f, 1f), 0.24f, 0.32f);
            Material trashCanMat = MakeLit(lit, new Color(0.20f, 0.22f, 0.24f, 1f), 0.55f, 0.42f);
            Material tireMat = MakeLit(lit, new Color(0.08f, 0.08f, 0.09f, 1f), 0.04f, 0.18f);
            Material windshieldMat = MakeLit(lit, new Color(0.10f, 0.15f, 0.20f, 1f), 0.35f, 0.90f);
            Material taxiYellowMat = MakeLit(lit, new Color(0.96f, 0.76f, 0.12f, 1f), 0.28f, 0.68f);

            Material[] carBodyMats = new Material[VintageCarColors.Length];
            for (int i = 0; i < VintageCarColors.Length; i++)
                carBodyMats[i] = MakeLit(lit, VintageCarColors[i], 0.30f, 0.70f);

            // Biome nature / landmark materials
            Material cactusMat = MakeLit(lit, new Color(0.22f, 0.46f, 0.24f, 1f), 0.02f, 0.24f);
            Material barkMat = MakeLit(lit, new Color(0.30f, 0.20f, 0.13f, 1f), 0.02f, 0.18f);
            Material foliageMat = MakeLit(lit,
                p.biome == TownBiome.Timberline ? new Color(0.12f, 0.34f, 0.18f, 1f)
                : p.biome == TownBiome.StJude ? new Color(0.18f, 0.32f, 0.20f, 1f)
                : new Color(0.22f, 0.44f, 0.22f, 1f), 0.02f, 0.22f);
            Material containerRedMat = MakeLit(lit, new Color(0.66f, 0.18f, 0.16f, 1f), 0.38f, 0.42f);
            Material containerBlueMat = MakeLit(lit, new Color(0.16f, 0.34f, 0.56f, 1f), 0.38f, 0.42f);
            Material siloSteelMat = MakeLit(lit, new Color(0.38f, 0.34f, 0.32f, 1f), 0.68f, 0.46f);
            Material sandstoneMat = MakeLit(lit, new Color(0.76f, 0.56f, 0.36f, 1f), 0.04f, 0.24f);

            // Emissive glow materials
            Material winWarm = MakeGlow(glow, new Color(1f, 0.86f, 0.56f, 1f), new Color(1.85f, 1.40f, 0.62f, 1f));
            Material winCool = MakeGlow(glow, new Color(0.68f, 0.90f, 1f, 1f), new Color(0.95f, 1.55f, 2.0f, 1f));
            Material shopGlow = MakeGlow(glow, new Color(1f, 0.90f, 0.68f, 1f), new Color(2.1f, 1.65f, 0.90f, 1f));
            Material neonPrimary = MakeGlow(glow, p.neonPrimary, p.neonPrimary * 2.3f);
            Material neonSecondary = MakeGlow(glow, p.neonSecondary, p.neonSecondary * 2.2f);
            Material lampBulbMat = MakeGlow(glow, p.lampBulbColor, p.lampBulbColor * 2.1f);
            Material tailLightMat = MakeGlow(glow, new Color(0.96f, 0.14f, 0.12f, 1f), new Color(2.0f, 0.20f, 0.14f, 1f));
            Material forgeGlowMat = MakeGlow(glow, new Color(1f, 0.42f, 0.12f, 1f), new Color(2.6f, 0.85f, 0.18f, 1f));

            float halfD = layout.totalDepth * 0.5f;
            float lotSize = layout.sizeSpec.lotSize;

            // 1. Biome Ground Fringe + Asphalt Road Bed
            GameObject fringe = Box(root, "Biome_Fringe", new Vector3(0f, -0.34f, 0f),
                new Vector3(layout.totalWidth + 96f, 0.42f, layout.totalDepth + 96f), fringeMat, true);
            fringe.layer = 0;

            GameObject ground = Box(root, "Asphalt_Ground", new Vector3(0f, -0.25f, 0f),
                new Vector3(layout.totalWidth + 16f, 0.50f, layout.totalDepth + 16f), asphaltMat, true);
            ground.layer = 0;

            // 2. Boulevard Sidewalks with Concrete Curbs, Crosswalks & Lane Stripes
            Box(root, "Boulevard_SidewalkL", new Vector3(-5.05f, 0.07f, 0f), new Vector3(1.9f, 0.14f, layout.totalDepth), sidewalkMat, false);
            Box(root, "Boulevard_SidewalkR", new Vector3(5.05f, 0.07f, 0f), new Vector3(1.9f, 0.14f, layout.totalDepth), sidewalkMat, false);
            Box(root, "Boulevard_CurbL", new Vector3(-4.04f, 0.09f, 0f), new Vector3(0.24f, 0.18f, layout.totalDepth), curbMat, false);
            Box(root, "Boulevard_CurbR", new Vector3(4.04f, 0.09f, 0f), new Vector3(0.24f, 0.18f, layout.totalDepth), curbMat, false);

            // Spawn plaza decorative apron
            Box(root, "SpawnPlaza_ApronL", new Vector3(-8.2f, 0.05f, 0f), new Vector3(5.2f, 0.10f, lotSize * 0.92f), sidewalkMat, false);
            Box(root, "SpawnPlaza_ApronR", new Vector3(8.2f, 0.05f, 0f), new Vector3(5.2f, 0.10f, lotSize * 0.92f), sidewalkMat, false);

            // Crosswalks at spawn plaza & cross-avenues
            List<float> crosswalkZs = new List<float> { -5.6f, 5.6f };
            for (int gz = -layout.sizeSpec.gridHalfExtent; gz <= layout.sizeSpec.gridHalfExtent; gz++)
            {
                if (gz != 0 && gz % 4 == 0)
                {
                    float cz = gz * lotSize;
                    crosswalkZs.Add(cz - 4.4f);
                    crosswalkZs.Add(cz + 4.4f);
                }
            }
            for (int c = 0; c < crosswalkZs.Count; c++)
            {
                BuildCrosswalk(root, c, crosswalkZs[c], crosswalkWhiteMat);
            }

            // Dashed yellow center stripes (skip crosswalks)
            for (float z = -halfD + 4f; z < halfD - 4f; z += 7.0f)
            {
                if (IsNearAny(z, crosswalkZs, 2.2f)) continue;
                Box(root, "LaneDash_" + z.ToString("0", CultureInfo.InvariantCulture),
                    new Vector3(0f, 0.015f, z), new Vector3(0.18f, 0.02f, 3.0f), laneYellowMat, false);
            }

            // 3. Grand Town Welcome Arch spanning the boulevard ahead of spawn plaza
            BuildWelcomeArch(root, p, 10.8f, trimMat, corniceMat, chromeMat, neonPrimary, neonSecondary, lampBulbMat);

            // 4. F1-Generated Buildings with Schedule I Storefronts & Biome Architecture
            float boulevardThreshold = lotSize * 1.45f;
            int billboardCount = 0;

            for (int i = 0; i < layout.buildings.Count; i++)
            {
                CityBuildingSpec b = layout.buildings[i];
                bool isTower = b.district == CityDistrictKind.DowntownTower;
                Material mat = isTower ? towerMat : facadeMats[b.colorVariant % facadeMats.Length];
                bool facesBoulevard = Mathf.Abs(b.worldX) <= boulevardThreshold;

                // Main building mass
                Box(root, "Bldg_" + i + "_" + b.district,
                    new Vector3(b.worldX, b.height * 0.5f, b.worldZ),
                    new Vector3(b.width, b.height, b.depth), mat, true);

                // Roof parapet cornice trim
                Box(root, "RoofCornice_" + i,
                    new Vector3(b.worldX, b.height + 0.18f, b.worldZ),
                    new Vector3(b.width + 0.34f, 0.36f, b.depth + 0.34f), corniceMat, false);

                // Mid-building cornice belt on multi-story buildings
                if (b.stories >= 3)
                {
                    Box(root, "BeltCornice_" + i,
                        new Vector3(b.worldX, 3.85f, b.worldZ),
                        new Vector3(b.width + 0.22f, 0.22f, b.depth + 0.22f), corniceMat, false);
                }

                // Biome-specific rooftop & upper facade silhouettes
                BuildBiomeRooftopFlair(root, i, b, p, trimMat, corniceMat, ironMat, siloSteelMat, forgeGlowMat, neonPrimary, neonSecondary, ref billboardCount);

                // Glowing upper-story window bands (skip ground floor on boulevard storefronts)
                int startBand = facesBoulevard ? 1 : 0;
                int bands = Mathf.Min(b.stories, 6);
                Material winMat = (isTower && (i % 2 == 0)) ? winCool : winWarm;
                for (int s = startBand; s < bands; s++)
                {
                    float wy = 2.4f + (s * (b.height - 3.2f) / Mathf.Max(1, bands));
                    if (wy > b.height - 0.8f) continue;
                    Box(root, "WinBand_" + i + "_" + s,
                        new Vector3(b.worldX, wy, b.worldZ),
                        new Vector3(b.width + 0.06f, 0.72f, b.depth + 0.06f), winMat, false);
                }

                // Ground-floor Schedule I Storefront on boulevard-facing buildings
                if (facesBoulevard)
                {
                    BuildBoulevardStorefront(root, i, b, p,
                        darkFrameMat, doorWoodMat, shopGlow,
                        awningMatA, awningMatB, corniceMat,
                        (i % 2 == 0) ? neonPrimary : neonSecondary,
                        ironMat);
                }
                else if (b.hasNeon && Mathf.Abs(b.worldX) <= lotSize * 2.4f)
                {
                    float signX = b.worldX > 0f ? (b.worldX - b.width * 0.5f - 0.08f) : (b.worldX + b.width * 0.5f + 0.08f);
                    Box(root, "NeonSign_" + i,
                        new Vector3(signX, 3.2f, b.worldZ),
                        new Vector3(0.08f, 0.52f, b.depth * 0.58f), (i % 2 == 0) ? neonPrimary : neonSecondary, false);
                }
            }

            // 5. Parked Vintage Cars (or NYC Yellow Cabs) along the boulevard curb (non-blocking)
            BuildParkedCars(root, layout, p, crosswalkZs, carBodyMats, taxiYellowMat, windshieldMat, tireMat, chromeMat, winWarm, tailLightMat, neonSecondary);

            // 6. Biome-Specific Street Props (cacti, shipping containers, bayou/pine/cedar/metro trees, industrial silos)
            BuildBiomeStreetProps(root, layout, p, crosswalkZs, cactusMat, barkMat, foliageMat, containerRedMat, containerBlueMat, siloSteelMat, sandstoneMat, ironMat, forgeGlowMat);

            // 7. Dumpsters & Sidewalk Trash Cans
            BuildUrbanClutter(root, layout, crosswalkZs, dumpsterMat, darkFrameMat, trashCanMat, chromeMat);

            // 8. Warm Streetlamps along the boulevard
            BuildStreetlamps(root, layout, p, ironMat, chromeMat, lampBulbMat);

            // 9. Central Plaza Playable Scheme Store Counter & Process Bench
            string cityProduct = ProductForCity(layout.cityId);
            BuildPlazaStation(root, "CityPlaza_Store", new Vector3(-4.6f, 0f, 4.0f),
                p.displayName + " Supply & Fence", cityProduct, layout.cityId, true, trimMat, chromeMat, neonPrimary);
            BuildPlazaStation(root, "CityPlaza_Bench", new Vector3(4.6f, 0f, 4.0f),
                p.displayName + " Process Bench", cityProduct, layout.cityId, false, trimMat, chromeMat, winWarm);
        }

        private static void BuildCrosswalk(Transform root, int idx, float z, Material whiteMat)
        {
            for (int s = -3; s <= 3; s++)
            {
                Box(root, "Crosswalk_" + idx + "_" + s,
                    new Vector3(s * 0.96f, 0.018f, z),
                    new Vector3(0.46f, 0.02f, 2.2f), whiteMat, false);
            }
        }

        private static void BuildWelcomeArch(Transform root, TownBiomeProfile p, float z,
            Material pillarMat, Material trimMat, Material chromeMat,
            Material neonA, Material neonB, Material lampMat)
        {
            GameObject arch = new GameObject("TownWelcomeArch_" + p.biome);
            arch.transform.SetParent(root, false);
            arch.transform.localPosition = new Vector3(0f, 0f, z);

            // Left & right pillars on the boulevard curbs (clear of road)
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * 5.05f;
                Box(arch.transform, "PillarBase_" + side, new Vector3(px, 0.45f, 0f), new Vector3(0.95f, 0.90f, 0.95f), trimMat, false);
                Box(arch.transform, "PillarShaft_" + side, new Vector3(px, 3.25f, 0f), new Vector3(0.62f, 5.10f, 0.62f), pillarMat, false);
                Box(arch.transform, "PillarCap_" + side, new Vector3(px, 5.95f, 0f), new Vector3(0.96f, 0.34f, 0.96f), trimMat, false);
                Box(arch.transform, "PillarNeon_" + side, new Vector3(px - side * 0.34f, 3.25f, 0f), new Vector3(0.08f, 4.2f, 0.14f), neonB, false);
            }

            // Overhead span beam + sign header
            Box(arch.transform, "ArchBeam", new Vector3(0f, 6.15f, 0f), new Vector3(11.2f, 0.48f, 0.72f), trimMat, false);
            Box(arch.transform, "ArchSignBoard", new Vector3(0f, 7.05f, 0f), new Vector3(8.6f, 1.35f, 0.44f), pillarMat, false);
            Box(arch.transform, "ArchSignCap", new Vector3(0f, 7.82f, 0f), new Vector3(9.1f, 0.22f, 0.60f), chromeMat, false);

            // Dual glowing neon accent strips on front & back of the arch sign
            for (int face = -1; face <= 1; face += 2)
            {
                float fz = face * 0.25f;
                Box(arch.transform, "ArchNeonTop_" + face, new Vector3(0f, 7.46f, fz), new Vector3(8.2f, 0.16f, 0.08f), neonA, false);
                Box(arch.transform, "ArchNeonMid_" + face, new Vector3(0f, 7.02f, fz), new Vector3(6.6f, 0.36f, 0.08f), neonB, false);
                Box(arch.transform, "ArchNeonBot_" + face, new Vector3(0f, 6.58f, fz), new Vector3(8.2f, 0.16f, 0.08f), neonA, false);
            }

            // Three warm overhead welcome globes under the beam
            for (int g = -1; g <= 1; g++)
            {
                Sph(arch.transform, "ArchGlobe_" + g, new Vector3(g * 2.8f, 5.75f, 0f), new Vector3(0.32f, 0.26f, 0.32f), lampMat);
            }
        }

        private static void BuildBoulevardStorefront(Transform root, int idx, CityBuildingSpec b, TownBiomeProfile p,
            Material darkFrame, Material doorMat, Material shopGlow,
            Material awningA, Material awningB, Material corniceMat,
            Material neonMat, Material ironMat)
        {
            // Direction pointing from building center toward the boulevard (x == 0)
            float dirX = b.worldX > 0f ? -1f : 1f;
            float faceX = b.worldX + dirX * (b.width * 0.5f);
            float usableDepth = Mathf.Max(3.6f, b.depth - 0.9f);

            // Ground-floor storefront cornice overhang
            Box(root, "StoreCornice_" + idx,
                new Vector3(faceX + dirX * 0.18f, 3.82f, b.worldZ),
                new Vector3(0.38f, 0.24f, b.depth + 0.22f), corniceMat, false);

            // Recessed center doorway + warm transom light
            Box(root, "DoorFrame_" + idx,
                new Vector3(faceX + dirX * 0.04f, 1.32f, b.worldZ),
                new Vector3(0.14f, 2.52f, 1.50f), darkFrame, false);
            Box(root, "DoorPanel_" + idx,
                new Vector3(faceX + dirX * 0.07f, 1.12f, b.worldZ),
                new Vector3(0.08f, 2.10f, 1.12f), doorMat, false);
            Box(root, "DoorTransom_" + idx,
                new Vector3(faceX + dirX * 0.09f, 2.38f, b.worldZ),
                new Vector3(0.06f, 0.26f, 1.10f), shopGlow, false);

            // Recessed lit shop display windows flanking the doorway
            float winOffset = Mathf.Min(2.3f, usableDepth * 0.30f);
            float winWidth = Mathf.Clamp(usableDepth * 0.26f, 1.1f, 2.1f);
            for (int side = -1; side <= 1; side += 2)
            {
                float wz = b.worldZ + side * winOffset;
                Box(root, "ShopWinFrame_" + idx + "_" + side,
                    new Vector3(faceX + dirX * 0.05f, 1.58f, wz),
                    new Vector3(0.16f, 1.84f, winWidth + 0.24f), darkFrame, false);
                Box(root, "ShopWinGlass_" + idx + "_" + side,
                    new Vector3(faceX + dirX * 0.09f, 1.58f, wz),
                    new Vector3(0.08f, 1.52f, winWidth), shopGlow, false);
                Box(root, "ShopWinSill_" + idx + "_" + side,
                    new Vector3(faceX + dirX * 0.14f, 0.62f, wz),
                    new Vector3(0.28f, 0.14f, winWidth + 0.34f), corniceMat, false);
            }

            // Striped cloth awning (5 alternating stripes projecting over the sidewalk, non-blocking)
            const int stripeCount = 5;
            float awningSpan = Mathf.Min(b.depth * 0.86f, 6.8f);
            float stripeZ = awningSpan / stripeCount;
            float startZ = b.worldZ - awningSpan * 0.5f + stripeZ * 0.5f;
            for (int s = 0; s < stripeCount; s++)
            {
                Material sm = (s % 2 == 0) ? awningA : awningB;
                float sz = startZ + s * stripeZ;
                // Sloped awning top + front valance drop
                Box(root, "AwningTop_" + idx + "_" + s,
                    new Vector3(faceX + dirX * 0.62f, 2.98f, sz),
                    new Vector3(1.24f, 0.12f, stripeZ * 0.98f), sm, false);
                Box(root, "AwningDrop_" + idx + "_" + s,
                    new Vector3(faceX + dirX * 1.20f, 2.78f, sz),
                    new Vector3(0.09f, 0.34f, stripeZ * 0.98f), sm, false);
            }

            // Neon sign board above the awning
            if (b.hasNeon)
            {
                float signLen = Mathf.Min(b.depth * 0.60f, 4.4f);
                Box(root, "SignBack_" + idx,
                    new Vector3(faceX + dirX * 0.10f, 3.42f, b.worldZ),
                    new Vector3(0.16f, 0.58f, signLen + 0.24f), darkFrame, false);
                Box(root, "SignNeon_" + idx,
                    new Vector3(faceX + dirX * 0.20f, 3.42f, b.worldZ),
                    new Vector3(0.06f, 0.30f, signLen), neonMat, false);
            }

            // St. Jude Parish signature dark wrought-iron second-floor balconies
            if (p.hasIronBalconies && b.stories >= 2)
            {
                float balSpan = Mathf.Min(b.depth * 0.78f, 5.8f);
                Box(root, "BalconyDeck_" + idx,
                    new Vector3(faceX + dirX * 0.58f, 4.10f, b.worldZ),
                    new Vector3(1.16f, 0.14f, balSpan), ironMat, false);
                Box(root, "BalconyRailTop_" + idx,
                    new Vector3(faceX + dirX * 1.10f, 5.02f, b.worldZ),
                    new Vector3(0.08f, 0.08f, balSpan), ironMat, false);
                for (int post = -2; post <= 2; post++)
                {
                    float pz = b.worldZ + post * (balSpan * 0.22f);
                    Box(root, "BalconyPost_" + idx + "_" + post,
                        new Vector3(faceX + dirX * 1.10f, 4.58f, pz),
                        new Vector3(0.07f, 0.88f, 0.07f), ironMat, false);
                }
            }
        }

        private static void BuildBiomeRooftopFlair(Transform root, int idx, CityBuildingSpec b, TownBiomeProfile p,
            Material trimMat, Material corniceMat, Material ironMat, Material siloSteelMat,
            Material forgeGlowMat, Material neonA, Material neonB, ref int billboardCount)
        {
            if (p.biome == TownBiome.RedMesa)
            {
                // Stepped adobe parapet crown
                Box(root, "AdobeCrown_" + idx,
                    new Vector3(b.worldX, b.height + 0.55f, b.worldZ),
                    new Vector3(b.width * 0.72f, 0.55f, b.depth * 0.72f), corniceMat, false);
                return;
            }

            if (p.hasPitchedRoofAccent && b.stories <= 4)
            {
                // Alpine lodge stepped gabled roof silhouette
                Box(root, "AlpineGable1_" + idx,
                    new Vector3(b.worldX, b.height + 0.65f, b.worldZ),
                    new Vector3(b.width * 0.78f, 0.68f, b.depth * 0.90f), trimMat, false);
                Box(root, "AlpineGable2_" + idx,
                    new Vector3(b.worldX, b.height + 1.25f, b.worldZ),
                    new Vector3(b.width * 0.44f, 0.58f, b.depth * 0.86f), trimMat, false);
                return;
            }

            if (p.hasForgeVentsAndStacks)
            {
                // Caldera industrial smokestacks & glowing orange forge vents
                if (b.stories >= 3)
                {
                    float sx = b.worldX + b.width * 0.22f;
                    float sz = b.worldZ - b.depth * 0.20f;
                    Cyl(root, "Smokestack_" + idx, new Vector3(sx, b.height + 2.1f, sz), new Vector3(0.45f, 2.1f, 0.45f), siloSteelMat);
                    Box(root, "ForgeVent_" + idx,
                        new Vector3(b.worldX, b.height - 1.1f, b.worldZ),
                        new Vector3(b.width + 0.14f, 0.34f, b.depth + 0.14f), forgeGlowMat, false);
                }
                return;
            }

            if (p.hasSkyscraperBillboards)
            {
                // New York towering skyscraper art-deco crown & spire + avenue billboards
                if (b.stories >= 7)
                {
                    Box(root, "SkyscraperCrown_" + idx,
                        new Vector3(b.worldX, b.height + 1.4f, b.worldZ),
                        new Vector3(b.width * 0.56f, 2.6f, b.depth * 0.56f), trimMat, false);
                    Cyl(root, "SkyscraperSpire_" + idx,
                        new Vector3(b.worldX, b.height + 5.2f, b.worldZ),
                        new Vector3(0.14f, 3.2f, 0.14f), ironMat);
                    Sph(root, "SpireBeacon_" + idx,
                        new Vector3(b.worldX, b.height + 8.4f, b.worldZ),
                        new Vector3(0.36f, 0.36f, 0.36f), neonB);
                }

                if (billboardCount < 14 && b.stories >= 5 && Mathf.Abs(b.worldX) <= 26f)
                {
                    float dirX = b.worldX > 0f ? -1f : 1f;
                    float fx = b.worldX + dirX * (b.width * 0.5f + 0.18f);
                    float by = Mathf.Min(b.height - 2.6f, 9.5f + (idx % 3) * 3.8f);
                    Material bbMat = (billboardCount % 2 == 0) ? neonA : neonB;
                    Box(root, "BillboardFrame_" + idx,
                        new Vector3(fx, by, b.worldZ),
                        new Vector3(0.16f, 2.9f, b.depth * 0.78f), ironMat, false);
                    Box(root, "BillboardGlow_" + idx,
                        new Vector3(fx + dirX * 0.10f, by, b.worldZ),
                        new Vector3(0.08f, 2.4f, b.depth * 0.68f), bbMat, false);
                    billboardCount++;
                }
                return;
            }

            // Standard rooftop mechanical penthouse on taller buildings
            if (b.stories >= 4)
            {
                Box(root, "Penthouse_" + idx,
                    new Vector3(b.worldX, b.height + 1.15f, b.worldZ),
                    new Vector3(b.width * 0.45f, 1.9f, b.depth * 0.45f), trimMat, false);
            }
        }

        private static void BuildParkedCars(Transform root, GeneratedCityLayout layout, TownBiomeProfile p,
            List<float> crosswalkZs, Material[] carBodyMats, Material taxiYellowMat, Material windshieldMat,
            Material tireMat, Material chromeMat, Material headlightMat, Material taillightMat, Material cabSignMat)
        {
            float halfD = layout.totalDepth * 0.5f;
            int carIdx = 0;
            int maxCars = Mathf.Clamp(layout.sizeSpec.gridHalfExtent + 2, 6, 12);

            for (float z = -halfD + 13f; z <= halfD - 13f && carIdx < maxCars; z += 14.5f)
            {
                if (Mathf.Abs(z) < 9.5f) continue; // keep spawn plaza & arch clear
                if (IsNearAny(z, crosswalkZs, 4.2f)) continue;

                float side = (carIdx % 2 == 0) ? -1f : 1f;
                float cx = side * 3.05f;
                bool isCab = p.useYellowCabs && (carIdx % 3 != 2);
                Material bodyMat = isCab ? taxiYellowMat : carBodyMats[((carIdx + layout.seed) & 0x7FFFFFFF) % carBodyMats.Length];

                GameObject car = new GameObject("ParkedCar_" + carIdx);
                car.transform.SetParent(root, false);
                car.transform.localPosition = new Vector3(cx, 0f, z);

                // Lower chassis & upper cabin (non-blocking — no colliders)
                Box(car.transform, "Body", new Vector3(0f, 0.58f, 0f), new Vector3(1.66f, 0.62f, 3.85f), bodyMat, false);
                Box(car.transform, "Cabin", new Vector3(0f, 1.08f, -0.12f), new Vector3(1.44f, 0.52f, 1.95f), bodyMat, false);

                // Tinted front & rear windshields + side glass
                Box(car.transform, "Windshield", new Vector3(0f, 1.08f, -0.12f), new Vector3(1.48f, 0.40f, 2.02f), windshieldMat, false);

                // Chrome bumpers
                Box(car.transform, "BumperF", new Vector3(0f, 0.36f, 1.98f), new Vector3(1.68f, 0.16f, 0.14f), chromeMat, false);
                Box(car.transform, "BumperR", new Vector3(0f, 0.36f, -1.98f), new Vector3(1.68f, 0.16f, 0.14f), chromeMat, false);

                // Headlights & taillights
                for (int h = -1; h <= 1; h += 2)
                {
                    Box(car.transform, "Headlight_" + h, new Vector3(h * 0.56f, 0.62f, 1.94f), new Vector3(0.28f, 0.16f, 0.06f), headlightMat, false);
                    Box(car.transform, "Taillight_" + h, new Vector3(h * 0.56f, 0.62f, -1.94f), new Vector3(0.28f, 0.16f, 0.06f), taillightMat, false);
                }

                // 4 wheels
                for (int wx = -1; wx <= 1; wx += 2)
                {
                    for (int wz = -1; wz <= 1; wz += 2)
                    {
                        Box(car.transform, "Wheel_" + wx + "_" + wz,
                            new Vector3(wx * 0.80f, 0.30f, wz * 1.18f),
                            new Vector3(0.22f, 0.56f, 0.56f), tireMat, false);
                    }
                }

                // NYC Taxi roof light
                if (isCab)
                {
                    Box(car.transform, "TaxiSign", new Vector3(0f, 1.44f, -0.05f), new Vector3(0.54f, 0.20f, 0.26f), cabSignMat, false);
                }

                carIdx++;
            }
        }

        private static void BuildBiomeStreetProps(Transform root, GeneratedCityLayout layout, TownBiomeProfile p,
            List<float> crosswalkZs, Material cactusMat, Material barkMat, Material foliageMat,
            Material containerRedMat, Material containerBlueMat, Material siloSteelMat,
            Material sandstoneMat, Material ironMat, Material forgeGlowMat)
        {
            float halfD = layout.totalDepth * 0.5f;
            float halfW = layout.totalWidth * 0.5f;
            int idx = 0;

            for (float z = -halfD + 8f; z <= halfD - 8f && idx < 20; z += 13.5f)
            {
                if (Mathf.Abs(z) < 7.5f || IsNearAny(z, crosswalkZs, 2.8f)) continue;
                float side = (idx % 2 == 0) ? -1f : 1f;
                float sx = side * 5.45f;

                switch (p.biome)
                {
                    case TownBiome.RedMesa:
                        BuildSaguaroCactus(root, idx, new Vector3(sx, 0.14f, z), cactusMat);
                        // Outer desert fringe cactus
                        BuildSaguaroCactus(root, idx + 100, new Vector3(side * (halfW + 10f + (idx % 3) * 4f), 0f, z), cactusMat);
                        break;

                    case TownBiome.Millport:
                        // Harbor dock bollards on sidewalk + stacked shipping containers along flanks
                        Cyl(root, "DockBollard_" + idx, new Vector3(sx, 0.45f, z), new Vector3(0.24f, 0.36f, 0.24f), ironMat);
                        if (idx % 2 == 0)
                        {
                            float cx = side * (halfW + 9.5f);
                            Material m1 = (idx % 4 == 0) ? containerRedMat : containerBlueMat;
                            Material m2 = (idx % 4 == 0) ? containerBlueMat : containerRedMat;
                            Box(root, "ShipContainerA_" + idx, new Vector3(cx, 1.30f, z), new Vector3(2.6f, 2.6f, 6.4f), m1, false);
                            Box(root, "ShipContainerB_" + idx, new Vector3(cx, 3.92f, z + 0.3f), new Vector3(2.6f, 2.6f, 6.4f), m2, false);
                        }
                        break;

                    case TownBiome.StJude:
                        BuildBayouTree(root, idx, new Vector3(sx, 0.14f, z), barkMat, foliageMat);
                        break;

                    case TownBiome.Timberline:
                        BuildPineTree(root, idx, new Vector3(sx, 0.14f, z), barkMat, foliageMat, 1.0f);
                        BuildPineTree(root, idx + 100, new Vector3(side * (halfW + 9f), 0f, z), barkMat, foliageMat, 1.45f);
                        break;

                    case TownBiome.CedarCrest:
                        // Sandstone planter box + cedar tree
                        Box(root, "CedarPlanter_" + idx, new Vector3(sx, 0.36f, z), new Vector3(1.15f, 0.50f, 1.15f), sandstoneMat, false);
                        BuildPineTree(root, idx, new Vector3(sx, 0.55f, z), barkMat, foliageMat, 0.82f);
                        break;

                    case TownBiome.Caldera:
                        // Industrial steel silos on outer ridge + steel hazard bollards
                        Cyl(root, "ForgeBollard_" + idx, new Vector3(sx, 0.50f, z), new Vector3(0.20f, 0.42f, 0.20f), ironMat);
                        if (idx % 2 == 0)
                        {
                            float rx = side * (halfW + 10.5f);
                            Cyl(root, "IndustrialSilo_" + idx, new Vector3(rx, 4.8f, z), new Vector3(2.6f, 4.8f, 2.6f), siloSteelMat);
                            Cyl(root, "SiloGlowBand_" + idx, new Vector3(rx, 7.6f, z), new Vector3(2.74f, 0.26f, 2.74f), forgeGlowMat);
                        }
                        break;

                    case TownBiome.NewYork:
                        // Metropolitan street tree in iron sidewalk grate
                        Box(root, "TreeGrate_" + idx, new Vector3(sx, 0.15f, z), new Vector3(1.1f, 0.05f, 1.1f), ironMat, false);
                        BuildStreetTree(root, idx, new Vector3(sx, 0.16f, z), barkMat, foliageMat);
                        break;
                }
                idx++;
            }

            // Extra signature Millport harbor containers right beside the spawn plaza for immediate silhouette
            if (p.biome == TownBiome.Millport)
            {
                Box(root, "PlazaContainer_L1", new Vector3(-11.2f, 1.30f, -1.2f), new Vector3(2.6f, 2.6f, 6.2f), containerRedMat, false);
                Box(root, "PlazaContainer_L2", new Vector3(-11.2f, 3.92f, -0.8f), new Vector3(2.6f, 2.6f, 6.2f), containerBlueMat, false);
                Box(root, "PlazaContainer_R1", new Vector3(11.2f, 1.30f, -1.2f), new Vector3(2.6f, 2.6f, 6.2f), containerBlueMat, false);
            }
        }

        private static void BuildSaguaroCactus(Transform root, int idx, Vector3 pos, Material cactusMat)
        {
            GameObject go = new GameObject("Saguaro_" + idx);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            Cyl(go.transform, "Trunk", new Vector3(0f, 1.65f, 0f), new Vector3(0.36f, 1.65f, 0.36f), cactusMat);
            Box(go.transform, "ArmL_H", new Vector3(-0.36f, 1.55f, 0f), new Vector3(0.56f, 0.24f, 0.24f), cactusMat, false);
            Cyl(go.transform, "ArmL_V", new Vector3(-0.56f, 2.10f, 0f), new Vector3(0.24f, 0.62f, 0.24f), cactusMat);
            Box(go.transform, "ArmR_H", new Vector3(0.34f, 1.95f, 0f), new Vector3(0.52f, 0.22f, 0.22f), cactusMat, false);
            Cyl(go.transform, "ArmR_V", new Vector3(0.54f, 2.42f, 0f), new Vector3(0.22f, 0.52f, 0.22f), cactusMat);
        }

        private static void BuildPineTree(Transform root, int idx, Vector3 pos, Material barkMat, Material foliageMat, float scale)
        {
            GameObject go = new GameObject("PineTree_" + idx);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * scale;
            Cyl(go.transform, "Trunk", new Vector3(0f, 1.1f, 0f), new Vector3(0.30f, 1.1f, 0.30f), barkMat);
            Box(go.transform, "Tier1", new Vector3(0f, 2.2f, 0f), new Vector3(2.2f, 1.15f, 2.2f), foliageMat, false);
            Box(go.transform, "Tier2", new Vector3(0f, 3.3f, 0f), new Vector3(1.65f, 1.10f, 1.65f), foliageMat, false);
            Box(go.transform, "Tier3", new Vector3(0f, 4.3f, 0f), new Vector3(1.0f, 1.0f, 1.0f), foliageMat, false);
        }

        private static void BuildBayouTree(Transform root, int idx, Vector3 pos, Material barkMat, Material foliageMat)
        {
            GameObject go = new GameObject("BayouTree_" + idx);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            Cyl(go.transform, "Trunk", new Vector3(0f, 1.45f, 0f), new Vector3(0.34f, 1.45f, 0.34f), barkMat);
            Sph(go.transform, "CanopyMain", new Vector3(0f, 3.25f, 0f), new Vector3(2.6f, 1.55f, 2.6f), foliageMat);
            Sph(go.transform, "CanopyDrape", new Vector3(0.55f, 2.75f, 0.35f), new Vector3(1.5f, 1.25f, 1.5f), foliageMat);
        }

        private static void BuildStreetTree(Transform root, int idx, Vector3 pos, Material barkMat, Material foliageMat)
        {
            GameObject go = new GameObject("StreetTree_" + idx);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            Cyl(go.transform, "Trunk", new Vector3(0f, 1.35f, 0f), new Vector3(0.24f, 1.35f, 0.24f), barkMat);
            Sph(go.transform, "Crown", new Vector3(0f, 3.10f, 0f), new Vector3(2.0f, 1.9f, 2.0f), foliageMat);
        }

        private static void BuildUrbanClutter(Transform root, GeneratedCityLayout layout, List<float> crosswalkZs,
            Material dumpsterMat, Material lidMat, Material trashCanMat, Material chromeMat)
        {
            float halfD = layout.totalDepth * 0.5f;
            int idx = 0;
            for (float z = -halfD + 11f; z <= halfD - 11f && idx < 12; z += 17f)
            {
                if (Mathf.Abs(z) < 7.5f || IsNearAny(z, crosswalkZs, 2.6f)) continue;
                float side = (idx % 2 == 0) ? 1f : -1f;

                // Sidewalk trash can near the curb
                Cyl(root, "TrashCan_" + idx, new Vector3(side * 4.35f, 0.52f, z), new Vector3(0.42f, 0.38f, 0.42f), trashCanMat);
                Cyl(root, "TrashCanRim_" + idx, new Vector3(side * 4.35f, 0.90f, z), new Vector3(0.46f, 0.04f, 0.46f), chromeMat);

                // Alleyway dumpster tucked off the sidewalk
                if (idx % 2 == 0)
                {
                    float dx = -side * 6.55f;
                    Box(root, "Dumpster_" + idx, new Vector3(dx, 0.62f, z + 3.8f), new Vector3(1.15f, 1.05f, 1.85f), dumpsterMat, false);
                    Box(root, "DumpsterLid_" + idx, new Vector3(dx, 1.18f, z + 3.8f), new Vector3(1.22f, 0.10f, 1.92f), lidMat, false);
                }
                idx++;
            }
        }

        private static void BuildStreetlamps(Transform root, GeneratedCityLayout layout, TownBiomeProfile p,
            Material ironMat, Material chromeMat, Material lampBulbMat)
        {
            float halfD = layout.totalDepth * 0.5f;
            Material postMat = (p.biome == TownBiome.StJude || p.biome == TownBiome.Caldera) ? ironMat : chromeMat;
            int lampIdx = 0;

            for (float z = -halfD + 10f; z <= halfD - 10f && lampIdx < 16; z += 18f)
            {
                float side = (lampIdx % 2 == 0) ? -1f : 1f;
                float lx = side * 4.35f;
                Cyl(root, "LampPost_" + lampIdx, new Vector3(lx, 2.65f, z), new Vector3(0.11f, 2.65f, 0.11f), postMat);
                Box(root, "LampArm_" + lampIdx, new Vector3(lx - side * 0.45f, 5.20f, z), new Vector3(0.95f, 0.09f, 0.09f), postMat, false);
                Sph(root, "LampBulb_" + lampIdx, new Vector3(lx - side * 0.85f, 5.06f, z), new Vector3(0.34f, 0.26f, 0.34f), lampBulbMat);

                if (lampIdx < 8)
                {
                    GameObject lgo = new GameObject("CityLampLight_" + lampIdx);
                    lgo.transform.SetParent(root, false);
                    lgo.transform.localPosition = new Vector3(lx - side * 0.85f, 4.85f, z);
                    Light l = lgo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = p.lampLightColor;
                    l.intensity = 2.6f;
                    l.range = 15f;
                    l.shadows = LightShadows.None;
                }
                lampIdx++;
            }
        }

        private void BuildPlazaStation(Transform root, string name, Vector3 localPos, string title, string productId, string cityId, bool isStore, Material body, Material top, Material glow)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = localPos;
            go.layer = 8;

            Box(go.transform, "Base", new Vector3(0f, 0.48f, 0f), new Vector3(1.2f, 0.96f, 0.65f), body, false);
            Box(go.transform, "Top", new Vector3(0f, 0.98f, 0f), new Vector3(1.28f, 0.06f, 0.72f), top, false);
            Box(go.transform, "Glow", new Vector3(0f, 1.16f, 0f), new Vector3(0.55f, 0.28f, 0.26f), glow, false);

            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.6f, 0f);
            col.size = new Vector3(1.3f, 1.2f, 0.8f);

            if (isStore)
            {
                SchemeStoreCounterInteractable s = go.AddComponent<SchemeStoreCounterInteractable>();
                s.Configure(title, productId, cityId);
            }
            else
            {
                SchemeProcessBenchInteractable b = go.AddComponent<SchemeProcessBenchInteractable>();
                b.Configure(title, productId);
            }
        }

        // ------------------------------------------------------------------ Town Biome Profiles

        private static TownBiomeProfile ProfileForCity(string cityId)
        {
            string id = (cityId ?? "").ToLowerInvariant();

            if (id.Contains("mesa") || id == "city_b")
            {
                return new TownBiomeProfile
                {
                    biome = TownBiome.RedMesa,
                    displayName = "RED MESA",
                    facadeColors = new[]
                    {
                        new Color(0.76f, 0.42f, 0.28f),
                        new Color(0.84f, 0.54f, 0.36f),
                        new Color(0.66f, 0.34f, 0.22f),
                        new Color(0.86f, 0.66f, 0.44f)
                    },
                    towerColor = new Color(0.70f, 0.38f, 0.24f),
                    fringeColor = new Color(0.78f, 0.58f, 0.38f),
                    asphaltColor = new Color(0.16f, 0.14f, 0.13f),
                    sidewalkColor = new Color(0.54f, 0.44f, 0.35f),
                    curbColor = new Color(0.64f, 0.52f, 0.40f),
                    trimColor = new Color(0.42f, 0.24f, 0.16f),
                    corniceColor = new Color(0.84f, 0.64f, 0.46f),
                    awningA = new Color(0.74f, 0.28f, 0.16f),
                    awningB = new Color(0.92f, 0.84f, 0.70f),
                    neonPrimary = new Color(1.0f, 0.52f, 0.18f, 1f),
                    neonSecondary = new Color(0.20f, 0.84f, 0.78f, 1f),
                    lampBulbColor = new Color(1.0f, 0.82f, 0.46f, 1f),
                    lampLightColor = new Color(1.0f, 0.76f, 0.40f, 1f)
                };
            }

            if (id.Contains("millport"))
            {
                return new TownBiomeProfile
                {
                    biome = TownBiome.Millport,
                    displayName = "MILLPORT",
                    facadeColors = new[]
                    {
                        new Color(0.24f, 0.40f, 0.44f),
                        new Color(0.52f, 0.28f, 0.24f),
                        new Color(0.20f, 0.32f, 0.38f),
                        new Color(0.40f, 0.46f, 0.48f)
                    },
                    towerColor = new Color(0.22f, 0.36f, 0.44f),
                    fringeColor = new Color(0.12f, 0.28f, 0.36f),
                    asphaltColor = new Color(0.11f, 0.12f, 0.14f),
                    sidewalkColor = new Color(0.32f, 0.35f, 0.36f),
                    curbColor = new Color(0.42f, 0.46f, 0.48f),
                    trimColor = new Color(0.16f, 0.22f, 0.26f),
                    corniceColor = new Color(0.56f, 0.60f, 0.62f),
                    awningA = new Color(0.14f, 0.30f, 0.44f),
                    awningB = new Color(0.88f, 0.90f, 0.90f),
                    neonPrimary = new Color(0.20f, 0.90f, 0.98f, 1f),
                    neonSecondary = new Color(0.96f, 0.36f, 0.28f, 1f),
                    lampBulbColor = new Color(0.68f, 0.94f, 1.0f, 1f),
                    lampLightColor = new Color(0.64f, 0.90f, 1.0f, 1f)
                };
            }

            if (id.Contains("jude"))
            {
                return new TownBiomeProfile
                {
                    biome = TownBiome.StJude,
                    displayName = "ST. JUDE PARISH",
                    facadeColors = new[]
                    {
                        new Color(0.60f, 0.46f, 0.44f),
                        new Color(0.40f, 0.50f, 0.44f),
                        new Color(0.48f, 0.36f, 0.54f),
                        new Color(0.70f, 0.58f, 0.40f)
                    },
                    towerColor = new Color(0.42f, 0.32f, 0.48f),
                    fringeColor = new Color(0.18f, 0.24f, 0.18f),
                    asphaltColor = new Color(0.12f, 0.11f, 0.13f),
                    sidewalkColor = new Color(0.38f, 0.34f, 0.32f),
                    curbColor = new Color(0.46f, 0.42f, 0.38f),
                    trimColor = new Color(0.18f, 0.16f, 0.20f),
                    corniceColor = new Color(0.76f, 0.66f, 0.52f),
                    awningA = new Color(0.48f, 0.18f, 0.62f),
                    awningB = new Color(0.90f, 0.72f, 0.20f),
                    neonPrimary = new Color(0.84f, 0.32f, 1.0f, 1f),
                    neonSecondary = new Color(1.0f, 0.80f, 0.22f, 1f),
                    lampBulbColor = new Color(1.0f, 0.84f, 0.48f, 1f),
                    lampLightColor = new Color(1.0f, 0.78f, 0.40f, 1f),
                    hasIronBalconies = true
                };
            }

            if (id.Contains("timber"))
            {
                return new TownBiomeProfile
                {
                    biome = TownBiome.Timberline,
                    displayName = "TIMBERLINE",
                    facadeColors = new[]
                    {
                        new Color(0.34f, 0.22f, 0.15f),
                        new Color(0.28f, 0.32f, 0.35f),
                        new Color(0.44f, 0.30f, 0.20f),
                        new Color(0.22f, 0.28f, 0.24f)
                    },
                    towerColor = new Color(0.24f, 0.28f, 0.32f),
                    fringeColor = new Color(0.20f, 0.28f, 0.22f),
                    asphaltColor = new Color(0.12f, 0.13f, 0.14f),
                    sidewalkColor = new Color(0.34f, 0.36f, 0.38f),
                    curbColor = new Color(0.44f, 0.46f, 0.48f),
                    trimColor = new Color(0.18f, 0.20f, 0.22f),
                    corniceColor = new Color(0.46f, 0.34f, 0.22f),
                    awningA = new Color(0.14f, 0.38f, 0.22f),
                    awningB = new Color(0.88f, 0.84f, 0.74f),
                    neonPrimary = new Color(0.34f, 0.92f, 0.52f, 1f),
                    neonSecondary = new Color(1.0f, 0.74f, 0.28f, 1f),
                    lampBulbColor = new Color(1.0f, 0.86f, 0.54f, 1f),
                    lampLightColor = new Color(1.0f, 0.80f, 0.46f, 1f),
                    hasPitchedRoofAccent = true
                };
            }

            if (id.Contains("cedar"))
            {
                return new TownBiomeProfile
                {
                    biome = TownBiome.CedarCrest,
                    displayName = "CEDAR CREST",
                    facadeColors = new[]
                    {
                        new Color(0.70f, 0.54f, 0.34f),
                        new Color(0.56f, 0.42f, 0.30f),
                        new Color(0.44f, 0.38f, 0.38f),
                        new Color(0.76f, 0.62f, 0.42f)
                    },
                    towerColor = new Color(0.58f, 0.44f, 0.30f),
                    fringeColor = new Color(0.58f, 0.46f, 0.30f),
                    asphaltColor = new Color(0.14f, 0.13f, 0.12f),
                    sidewalkColor = new Color(0.54f, 0.46f, 0.36f),
                    curbColor = new Color(0.66f, 0.56f, 0.42f),
                    trimColor = new Color(0.36f, 0.26f, 0.18f),
                    corniceColor = new Color(0.84f, 0.72f, 0.52f),
                    awningA = new Color(0.80f, 0.48f, 0.16f),
                    awningB = new Color(0.94f, 0.88f, 0.76f),
                    neonPrimary = new Color(1.0f, 0.78f, 0.26f, 1f),
                    neonSecondary = new Color(0.98f, 0.48f, 0.38f, 1f),
                    lampBulbColor = new Color(1.0f, 0.84f, 0.48f, 1f),
                    lampLightColor = new Color(1.0f, 0.78f, 0.42f, 1f)
                };
            }

            if (id.Contains("caldera"))
            {
                return new TownBiomeProfile
                {
                    biome = TownBiome.Caldera,
                    displayName = "CALDERA CITY",
                    facadeColors = new[]
                    {
                        new Color(0.32f, 0.22f, 0.20f),
                        new Color(0.24f, 0.25f, 0.28f),
                        new Color(0.46f, 0.26f, 0.18f),
                        new Color(0.20f, 0.20f, 0.22f)
                    },
                    towerColor = new Color(0.28f, 0.20f, 0.18f),
                    fringeColor = new Color(0.18f, 0.14f, 0.13f),
                    asphaltColor = new Color(0.10f, 0.09f, 0.09f),
                    sidewalkColor = new Color(0.26f, 0.24f, 0.24f),
                    curbColor = new Color(0.38f, 0.26f, 0.20f),
                    trimColor = new Color(0.22f, 0.16f, 0.14f),
                    corniceColor = new Color(0.48f, 0.28f, 0.18f),
                    awningA = new Color(0.84f, 0.32f, 0.12f),
                    awningB = new Color(0.18f, 0.18f, 0.20f),
                    neonPrimary = new Color(1.0f, 0.36f, 0.16f, 1f),
                    neonSecondary = new Color(0.98f, 0.22f, 0.22f, 1f),
                    lampBulbColor = new Color(1.0f, 0.62f, 0.28f, 1f),
                    lampLightColor = new Color(1.0f, 0.54f, 0.22f, 1f),
                    hasForgeVentsAndStacks = true
                };
            }

            // Default / New York Metropolis (Tier 8)
            return new TownBiomeProfile
            {
                biome = TownBiome.NewYork,
                displayName = "NEW YORK",
                facadeColors = new[]
                {
                    new Color(0.20f, 0.26f, 0.34f),
                    new Color(0.28f, 0.30f, 0.34f),
                    new Color(0.16f, 0.22f, 0.30f),
                    new Color(0.38f, 0.36f, 0.34f)
                },
                towerColor = new Color(0.14f, 0.22f, 0.34f),
                fringeColor = new Color(0.12f, 0.14f, 0.18f),
                asphaltColor = new Color(0.10f, 0.10f, 0.12f),
                sidewalkColor = new Color(0.34f, 0.35f, 0.38f),
                curbColor = new Color(0.46f, 0.48f, 0.52f),
                trimColor = new Color(0.16f, 0.18f, 0.22f),
                corniceColor = new Color(0.54f, 0.56f, 0.60f),
                awningA = new Color(0.12f, 0.24f, 0.44f),
                awningB = new Color(0.92f, 0.78f, 0.24f),
                neonPrimary = new Color(0.24f, 0.86f, 1.0f, 1f),
                neonSecondary = new Color(1.0f, 0.84f, 0.22f, 1f),
                lampBulbColor = new Color(0.96f, 0.94f, 0.84f, 1f),
                lampLightColor = new Color(0.96f, 0.90f, 0.76f, 1f),
                hasSkyscraperBillboards = true,
                useYellowCabs = true
            };
        }

        // ------------------------------------------------------------------ Helpers

        private static bool IsNearAny(float z, List<float> positions, float tolerance)
        {
            for (int i = 0; i < positions.Count; i++)
            {
                if (Mathf.Abs(z - positions[i]) <= tolerance) return true;
            }
            return false;
        }

        private static Transform FindPlayerRoot()
        {
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) return pc.transform;
            Camera cam = Camera.main;
            return cam != null ? (cam.transform.parent != null ? cam.transform.parent : cam.transform) : null;
        }

        private static void TeleportPlayer(Transform player, Vector3 worldPos)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.position = worldPos;
            player.rotation = Quaternion.identity;
            if (cc != null) cc.enabled = true;
        }

        private void ShowHud(string msg, float seconds)
        {
            _hudInfo = msg ?? "";
            _hudTimer = seconds;
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(_hudInfo)) return;
            float w = Mathf.Min(860f, Screen.width - 40f);
            Rect r = new Rect((Screen.width - w) * 0.5f, 152f, w, 32f);
            GUI.color = new Color(0.06f, 0.06f, 0.08f, 0.90f);
            GUI.Box(r, "");
            GUI.color = new Color(0.45f, 0.92f, 1f, 1f);
            GUI.Label(new Rect(r.x + 12f, r.y + 6f, r.width - 24f, 22f), _hudInfo);
            GUI.color = Color.white;
        }

        private static string ProductForCity(string cityId)
        {
            string id = (cityId ?? "").ToLowerInvariant();
            if (id.Contains("millport")) return "pods";
            if (id.Contains("jude")) return "caps";
            if (id.Contains("timber")) return "herb";
            if (id.Contains("cedar")) return "packs";
            if (id.Contains("caldera")) return "elixir";
            if (id.Contains("york")) return "blocks";
            return "bourbon";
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

        private static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!keepCollider)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static void Cyl(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        private static void Sph(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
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
        }
    }
}
