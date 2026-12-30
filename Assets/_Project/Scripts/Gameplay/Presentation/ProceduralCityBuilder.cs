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
    /// Constructs a Schedule I-style multi-street, multi-district procedural city with:
    ///   - Multi-street asphalt grid (East-West avenues + North-South cross streets)
    ///   - Raised concrete block sidewalks, 4-way zebra crosswalks &amp; overhead traffic-light gantries
    ///   - Central Town Square Plaza with illuminated stone fountain &amp; benches
    ///   - West Waterfront Harbor Edge with shimmering water, timber piers, shipping containers &amp; cranes
    ///   - 5 distinct level-gated districts with tailored architecture &amp; physical glowing checkpoint gates
    ///   - Playable Supply Store, Process Bench &amp; Money Laundering Station in the plaza and every district
    ///
    /// Press [F7] anytime during play to jump into / cycle procedural cities (Tier 2..8).
    /// Press [F8] inside a procedural city to toggle "Preview All Districts Unlocked".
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
            public bool useYellowCabs;
        }

        private sealed class DistrictGateVisual
        {
            public int unlockLevel;
            public string districtName;
            public Vector3 worldPos;
            public GameObject barrierRoot;
            public BoxCollider barrierCollider;
            public readonly List<Renderer> statusRenderers = new List<Renderer>();
            public TextMesh signText;
            public bool isUnlocked;
        }

        public static readonly Vector3 ProceduralOrigin = new Vector3(0f, 0f, 400f);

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
        public bool PreviewAllDistrictsUnlocked { get { return _previewAllDistrictsUnlocked; } }

        private GameObject _cityRoot;
        private string _activeCityId = "";
        private GeneratedCityLayout _activeLayout;
        private Vector3 _savedReturnPos;
        private bool _hasSavedReturnPos;
        private int _previewIndex = -1;
        private bool _previewAllDistrictsUnlocked;
        private int _lastAppliedEffectiveLevel = -1;

        private readonly List<Material> _ownedMaterials = new List<Material>();
        private readonly List<DistrictGateVisual> _gates = new List<DistrictGateVisual>();
        private Material _gateLockedGlowMat;
        private Material _gateUnlockedGlowMat;

        private string _hudInfo = "";
        private float _hudTimer;
        private string _lockedGatePrompt = "";
        private bool _atmosphereApplied;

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

            if (Input.GetKeyDown(KeyCode.F8) && IsInProceduralCity)
            {
                _previewAllDistrictsUnlocked = !_previewAllDistrictsUnlocked;
                _lastAppliedEffectiveLevel = -1;
                RefreshDistrictGates(true);
                ShowHud(_previewAllDistrictsUnlocked
                    ? "PREVIEW MODE ON: All 5 Districts Unlocked!   [F8] Restore Level Locks"
                    : "PREVIEW MODE OFF: District checkpoints locked to Player Level " + GetPlayerLevel(),
                    4.5f);
            }
#endif

            if (IsInProceduralCity)
            {
                RefreshDistrictGates(false);
                UpdateLockedGateProximityPrompt();
            }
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

            // Town identity atmosphere (fog / ambient) for this city's theme
            TownLandmarksFactory.AtmosphereHint hint = TownLandmarksFactory.AtmosphereFor(layout.cityId);
            if (IsSaneAtmosphere(hint))
            {
                RenderSettings.fog = true;
                RenderSettings.fogColor = hint.fogColor;
                RenderSettings.fogDensity = hint.fogDensity;
                RenderSettings.ambientSkyColor = hint.ambientSky;
                _atmosphereApplied = true;
            }
            _lastAppliedEffectiveLevel = -1;
            RefreshDistrictGates(true);

            if (player != null)
            {
                TeleportPlayer(player, ProceduralOrigin + new Vector3(layout.spawnX, 1.15f, layout.spawnZ));
            }

            TownBiomeProfile profile = ProfileForCity(layout.cityId);
            string msg = "F1 PROCEDURAL CITY · " + profile.displayName
                + " (" + layout.sizeSpec.sizeLabel + " · " + layout.roads.Count + " streets · 5 districts · "
                + layout.buildings.Count.ToString(CultureInfo.InvariantCulture) + " buildings)   [F7] Next City · [F8] Preview All Districts";
            ShowHud(msg, 6.5f);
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
            _gates.Clear();
            _gateLockedGlowMat = null;
            _gateUnlockedGlowMat = null;
            _lockedGatePrompt = "";
            _lastAppliedEffectiveLevel = -1;

            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
            _activeCityId = "";
            _activeLayout = null;
            if (_atmosphereApplied)
            {
                RenderSettings.fog = false;
                _atmosphereApplied = false;
            }
        }

        private static bool IsSaneAtmosphere(TownLandmarksFactory.AtmosphereHint hint)
        {
            if (float.IsNaN(hint.fogDensity) || float.IsInfinity(hint.fogDensity)) return false;
            if (hint.fogDensity <= 0f || hint.fogDensity > 0.1f) return false;
            if (!IsSaneColor(hint.fogColor) || !IsSaneColor(hint.ambientSky)) return false;
            return hint.fogColor.a > 0f && hint.ambientSky.a > 0f;
        }

        private static bool IsSaneColor(Color c)
        {
            if (float.IsNaN(c.r) || float.IsNaN(c.g) || float.IsNaN(c.b) || float.IsNaN(c.a)) return false;
            if (float.IsInfinity(c.r) || float.IsInfinity(c.g) || float.IsInfinity(c.b) || float.IsInfinity(c.a)) return false;
            return c.r >= 0f && c.g >= 0f && c.b >= 0f && c.r <= 1f && c.g <= 1f && c.b <= 1f;
        }

        // ------------------------------------------------------------------ 3D Construction

        private void BuildGeometry(GeneratedCityLayout layout, Transform root)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader glow = Shader.Find("Underlord/EmissiveGlow");
            if (glow == null) glow = lit;

            TownBiomeProfile p = ProfileForCity(layout.cityId);

            // Core architectural materials (procedural surface textures via the shared TownTextureLibrary;
            // the textures are static library assets, NOT owned, so they are never added to _ownedMaterials)
            TownSurface facadeSurf = FacadeSurfaceFor(p.biome);
            float facadeTiling = facadeSurf == TownSurface.Stucco ? 1.5f : (facadeSurf == TownSurface.Stone ? 2.0f : 2.4f);
            Material[] facadeMats = new Material[p.facadeColors.Length];
            for (int i = 0; i < p.facadeColors.Length; i++)
            {
                facadeMats[i] = MakeLit(lit, p.facadeColors[i], 0.08f, 0.34f);
                TownTextureLibrary.Apply(facadeMats[i], facadeSurf, facadeTiling);
            }

            // District-tailored architectural materials
            Material motelStuccoMat = MakeLit(lit, new Color(0.82f, 0.68f, 0.50f, 1f), 0.04f, 0.24f);
            TownTextureLibrary.Apply(motelStuccoMat, TownSurface.Stucco, 1.5f);
            Material downtownBrickMat = MakeLit(lit, new Color(0.56f, 0.26f, 0.20f, 1f), 0.06f, 0.28f);
            TownTextureLibrary.Apply(downtownBrickMat, TownSurface.Brick, 2.5f);
            Material warehouseSteelMat = MakeLit(lit, new Color(0.32f, 0.38f, 0.42f, 1f), 0.56f, 0.42f);
            TownTextureLibrary.Apply(warehouseSteelMat, TownSurface.Corrugated, 3.0f);
            Material warehouseBrickMat = MakeLit(lit, new Color(0.42f, 0.25f, 0.21f, 1f), 0.14f, 0.28f);
            TownTextureLibrary.Apply(warehouseBrickMat, TownSurface.Brick, 2.5f);
            Material suburbiaSidingA = MakeLit(lit, new Color(0.76f, 0.78f, 0.72f, 1f), 0.04f, 0.26f);
            TownTextureLibrary.Apply(suburbiaSidingA, TownSurface.Siding, 2.5f);
            Material suburbiaSidingB = MakeLit(lit, new Color(0.68f, 0.58f, 0.48f, 1f), 0.04f, 0.26f);
            TownTextureLibrary.Apply(suburbiaSidingB, TownSurface.Siding, 2.5f);
            Material roofShingleMat = MakeLit(lit, new Color(0.24f, 0.18f, 0.16f, 1f), 0.06f, 0.24f);
            TownTextureLibrary.Apply(roofShingleMat, TownSurface.Shingle, 2.5f);
            Material lawnGreenMat = MakeLit(lit, new Color(0.20f, 0.42f, 0.20f, 1f), 0.02f, 0.18f);
            TownTextureLibrary.Apply(lawnGreenMat, TownSurface.Grass, 2.5f);
            Material skyscraperGlassMat = MakeLit(lit, new Color(0.14f, 0.24f, 0.36f, 1f), 0.72f, 0.90f);
            TownTextureLibrary.Apply(skyscraperGlassMat, TownSurface.Concrete, 2.0f);
            Material foundryDarkMat = MakeLit(lit, new Color(0.22f, 0.19f, 0.18f, 1f), 0.58f, 0.38f);
            TownTextureLibrary.Apply(foundryDarkMat, TownSurface.Corrugated, 2.5f);

            // Ground, paving and harbor surfaces (tiling scales with city size so patterns stay readable)
            Material fringeMat = MakeLit(lit, p.fringeColor, 0.04f, 0.18f);
            TownTextureLibrary.Apply(fringeMat, FringeSurfaceFor(p.biome), Mathf.Clamp((layout.totalWidth + 120f) / 11f, 8f, 48f));
            Material asphaltMat = MakeLit(lit, p.asphaltColor, 0.02f, 0.24f);
            TownTextureLibrary.Apply(asphaltMat, TownSurface.Asphalt, Mathf.Clamp((layout.totalWidth + 16f) / 9f, 6f, 40f));
            Material sidewalkMat = MakeLit(lit, p.sidewalkColor, 0.02f, 0.22f);
            TownTextureLibrary.Apply(sidewalkMat, TownSurface.Sidewalk, Mathf.Clamp(layout.sizeSpec.lotSize / 2.75f, 2f, 5f));
            Material curbMat = MakeLit(lit, p.curbColor, 0.04f, 0.26f);
            Material plazaStoneMat = MakeLit(lit, new Color(0.56f, 0.54f, 0.50f, 1f), 0.06f, 0.34f);
            TownTextureLibrary.Apply(plazaStoneMat, TownSurface.Concrete, Mathf.Clamp(layout.plazaHalfSize * 1.95f / 4.5f, 2f, 10f));
            Material trimMat = MakeLit(lit, p.trimColor, 0.18f, 0.38f);
            Material corniceMat = MakeLit(lit, p.corniceColor, 0.12f, 0.32f);
            Material awningMatA = MakeLit(lit, p.awningA, 0.02f, 0.22f);
            Material awningMatB = MakeLit(lit, p.awningB, 0.02f, 0.22f);
            Material darkFrameMat = MakeLit(lit, new Color(0.09f, 0.09f, 0.10f, 1f), 0.25f, 0.36f);
            Material doorWoodMat = MakeLit(lit, new Color(0.28f, 0.18f, 0.11f, 1f), 0.08f, 0.32f);
            TownTextureLibrary.Apply(doorWoodMat, TownSurface.Wood, 1.0f);
            Material ironMat = MakeLit(lit, new Color(0.11f, 0.12f, 0.13f, 1f), 0.72f, 0.48f);
            Material chromeMat = MakeLit(lit, new Color(0.76f, 0.80f, 0.84f, 1f), 0.84f, 0.86f);
            Material laneYellowMat = MakeLit(lit, new Color(0.92f, 0.72f, 0.16f, 1f), 0.0f, 0.25f);
            Material crosswalkWhiteMat = MakeLit(lit, new Color(0.90f, 0.90f, 0.88f, 1f), 0.0f, 0.22f);
            Material hazardYellowMat = MakeLit(lit, new Color(0.94f, 0.68f, 0.10f, 1f), 0.12f, 0.32f);

            // Harbor waterfront materials
            Material waterMat = MakeLit(lit, new Color(0.05f, 0.20f, 0.36f, 1f), 0.25f, 0.92f);
            Material fountainWaterMat = MakeLit(lit, new Color(0.16f, 0.56f, 0.78f, 1f), 0.15f, 0.90f);
            Material dockTimberMat = MakeLit(lit, new Color(0.36f, 0.25f, 0.16f, 1f), 0.02f, 0.20f);
            TownTextureLibrary.Apply(dockTimberMat, TownSurface.Wood, 2.0f);
            Material craneOrangeMat = MakeLit(lit, new Color(0.80f, 0.32f, 0.12f, 1f), 0.45f, 0.44f);
            Material containerRedMat = MakeLit(lit, new Color(0.68f, 0.18f, 0.16f, 1f), 0.38f, 0.42f);
            TownTextureLibrary.Apply(containerRedMat, TownSurface.Corrugated, 2.0f);
            Material containerBlueMat = MakeLit(lit, new Color(0.16f, 0.36f, 0.58f, 1f), 0.38f, 0.42f);
            TownTextureLibrary.Apply(containerBlueMat, TownSurface.Corrugated, 2.0f);
            Material containerTealMat = MakeLit(lit, new Color(0.14f, 0.46f, 0.44f, 1f), 0.38f, 0.42f);
            TownTextureLibrary.Apply(containerTealMat, TownSurface.Corrugated, 2.0f);
            Material containerAmberMat = MakeLit(lit, new Color(0.78f, 0.54f, 0.16f, 1f), 0.38f, 0.42f);
            TownTextureLibrary.Apply(containerAmberMat, TownSurface.Corrugated, 2.0f);

            // Prop & nature materials
            Material dumpsterMat = MakeLit(lit, new Color(0.18f, 0.32f, 0.22f, 1f), 0.24f, 0.32f);
            Material trashCanMat = MakeLit(lit, new Color(0.20f, 0.22f, 0.24f, 1f), 0.55f, 0.42f);
            Material tireMat = MakeLit(lit, new Color(0.08f, 0.08f, 0.09f, 1f), 0.04f, 0.18f);
            Material windshieldMat = MakeLit(lit, new Color(0.10f, 0.15f, 0.20f, 1f), 0.35f, 0.90f);
            Material taxiYellowMat = MakeLit(lit, new Color(0.96f, 0.76f, 0.12f, 1f), 0.28f, 0.68f);
            Material barkMat = MakeLit(lit, new Color(0.30f, 0.20f, 0.13f, 1f), 0.02f, 0.18f);
            Material foliageMat = MakeLit(lit, new Color(0.18f, 0.42f, 0.20f, 1f), 0.02f, 0.22f);
            Material sandstoneMat = MakeLit(lit, new Color(0.74f, 0.60f, 0.42f, 1f), 0.04f, 0.24f);
            TownTextureLibrary.Apply(sandstoneMat, TownSurface.Stone, 1.5f);
            Material siloSteelMat = MakeLit(lit, new Color(0.38f, 0.34f, 0.32f, 1f), 0.68f, 0.46f);
            TownTextureLibrary.Apply(siloSteelMat, TownSurface.Corrugated, 2.0f);

            Material[] carBodyMats = new Material[VintageCarColors.Length];
            for (int i = 0; i < VintageCarColors.Length; i++)
                carBodyMats[i] = MakeLit(lit, VintageCarColors[i], 0.30f, 0.70f);

            // Emissive glow materials
            Material winWarm = MakeGlow(glow, new Color(1f, 0.86f, 0.56f, 1f), new Color(1.85f, 1.40f, 0.62f, 1f));
            Material winCool = MakeGlow(glow, new Color(0.68f, 0.90f, 1f, 1f), new Color(0.95f, 1.55f, 2.0f, 1f));
            Material shopGlow = MakeGlow(glow, new Color(1f, 0.90f, 0.68f, 1f), new Color(2.1f, 1.65f, 0.90f, 1f));
            Material neonPrimary = MakeGlow(glow, p.neonPrimary, p.neonPrimary * 2.3f);
            Material neonSecondary = MakeGlow(glow, p.neonSecondary, p.neonSecondary * 2.2f);
            Material lampBulbMat = MakeGlow(glow, p.lampBulbColor, p.lampBulbColor * 2.1f);
            Material tailLightMat = MakeGlow(glow, new Color(0.96f, 0.14f, 0.12f, 1f), new Color(2.0f, 0.20f, 0.14f, 1f));
            Material forgeGlowMat = MakeGlow(glow, new Color(1f, 0.42f, 0.12f, 1f), new Color(2.6f, 0.85f, 0.18f, 1f));
            Material trafficRedMat = MakeGlow(glow, new Color(1f, 0.16f, 0.12f, 1f), new Color(2.5f, 0.22f, 0.16f, 1f));
            Material trafficAmberMat = MakeGlow(glow, new Color(1f, 0.72f, 0.12f, 1f), new Color(2.4f, 1.55f, 0.18f, 1f));
            Material trafficGreenMat = MakeGlow(glow, new Color(0.16f, 0.96f, 0.36f, 1f), new Color(0.24f, 2.4f, 0.65f, 1f));
            Material fountainGlowMat = MakeGlow(glow, new Color(0.45f, 0.92f, 1f, 1f), new Color(0.75f, 1.85f, 2.4f, 1f));
            Material launderGlowMat = MakeGlow(glow, new Color(0.25f, 0.95f, 0.48f, 1f), new Color(0.35f, 2.2f, 0.75f, 1f));

            _gateLockedGlowMat = MakeGlow(glow, new Color(1f, 0.18f, 0.14f, 1f), new Color(2.8f, 0.28f, 0.16f, 1f));
            _gateUnlockedGlowMat = MakeGlow(glow, new Color(0.24f, 0.98f, 0.44f, 1f), new Color(0.40f, 2.3f, 0.78f, 1f));

            // Collect sorted arterial roads
            List<RoadArterySpec> nsRoads = new List<RoadArterySpec>();
            List<RoadArterySpec> ewRoads = new List<RoadArterySpec>();
            for (int r = 0; r < layout.roads.Count; r++)
            {
                if (layout.roads[r].isEastWest) ewRoads.Add(layout.roads[r]);
                else nsRoads.Add(layout.roads[r]);
            }
            nsRoads.Sort((a, b) => a.centerCoord.CompareTo(b.centerCoord));
            ewRoads.Sort((a, b) => a.centerCoord.CompareTo(b.centerCoord));

            float halfW = layout.totalWidth * 0.5f;
            float halfD = layout.totalDepth * 0.5f;
            float lotSize = layout.sizeSpec.lotSize;

            // 1. Biome Ground Fringe (shifted east so west waterfront is open ocean) + Full Asphalt Bed
            GameObject fringe = Box(root, "Biome_Fringe", new Vector3(38f, -0.38f, 0f),
                new Vector3(layout.totalWidth + 76f, 0.42f, layout.totalDepth + 120f), fringeMat, true);
            fringe.layer = 0;

            GameObject ground = Box(root, "Asphalt_Ground", new Vector3(0f, -0.25f, 0f),
                new Vector3(layout.totalWidth + 16f, 0.50f, layout.totalDepth + 16f), asphaltMat, true);
            ground.layer = 0;

            // 2. Raised Concrete Sidewalks around Every City Block Island
            BuildBlockSidewalks(root, layout, nsRoads, ewRoads, sidewalkMat, curbMat);

            // 3. Multi-Street Dashed Yellow Centerlines on EVERY Avenue & Cross-Street
            BuildMultiStreetMarkings(root, layout, nsRoads, ewRoads, laneYellowMat);

            // 4. 4-Way Intersections with Zebra Crosswalks & Overhead Traffic-Light Gantries
            BuildIntersectionsAndTrafficLights(root, nsRoads, ewRoads, crosswalkWhiteMat, ironMat, darkFrameMat, trafficRedMat, trafficAmberMat, trafficGreenMat);

            // 5. Central Town Square Plaza with Illuminated Stone Fountain, Benches & Welcome Arch
            BuildCentralTownSquare(root, layout, p, plazaStoneMat, curbMat, trimMat, corniceMat, chromeMat,
                fountainWaterMat, fountainGlowMat, doorWoodMat, ironMat, barkMat, foliageMat, sandstoneMat,
                neonPrimary, neonSecondary, lampBulbMat);

            // 6. West Waterfront Harbor Edge (water plane, timber piers, containers, gantry cranes)
            BuildWestWaterfrontHarbor(root, layout, waterMat, dockTimberMat, curbMat, ironMat, craneOrangeMat,
                containerRedMat, containerBlueMat, containerTealMat, containerAmberMat, trafficRedMat);

            // 7. Distinct District Architecture for All F1-Generated Buildings
            //    detailBudget bounds the optional realism details (window grids, roof props, blade signs) so the
            //    total primitive count stays within ~2x of the pre-realism pass for every city size.
            int billboardCount = 0;
            int detailBudget = 3200;
            for (int i = 0; i < layout.buildings.Count; i++)
            {
                CityBuildingSpec b = layout.buildings[i];
                BuildDistrictBuilding(root, i, b, layout, p, nsRoads, ewRoads,
                    facadeMats, motelStuccoMat, downtownBrickMat, warehouseSteelMat, warehouseBrickMat,
                    suburbiaSidingA, suburbiaSidingB, roofShingleMat, lawnGreenMat, skyscraperGlassMat, foundryDarkMat,
                    trimMat, corniceMat, darkFrameMat, doorWoodMat, ironMat, siloSteelMat,
                    awningMatA, awningMatB, winWarm, winCool, shopGlow, neonPrimary, neonSecondary, forgeGlowMat,
                    barkMat, foliageMat, ref billboardCount, ref detailBudget);
            }

            // 8. Physical Level-Gated District Checkpoints (Districts 2..5)
            BuildDistrictCheckpoints(root, layout, nsRoads, ewRoads, trimMat, ironMat, chromeMat, hazardYellowMat);

            // 9. Living Street Props across Multiple Streets (Parked Cars/Cabs, Trees, Clutter, Streetlamps)
            BuildMultiStreetParkedCars(root, layout, p, nsRoads, ewRoads, carBodyMats, taxiYellowMat, windshieldMat, tireMat, chromeMat, winWarm, tailLightMat, neonSecondary);
            BuildMultiStreetTreesAndClutter(root, layout, nsRoads, ewRoads, barkMat, foliageMat, sandstoneMat, dumpsterMat, darkFrameMat, trashCanMat, chromeMat);
            BuildMultiStreetLamps(root, layout, p, nsRoads, ewRoads, ironMat, chromeMat, lampBulbMat);

            // 9b. Civic streetscape: hydrants, mailboxes, bins, bus stops, street-name signs (sidewalk / curb lane only)
            BuildStreetFurniture(root, layout, nsRoads, ewRoads, ironMat, chromeMat, darkFrameMat, trimMat, hazardYellowMat, neonPrimary);

            // 10. Playable Hubs (Supply Store + Process Bench + Money Laundering Station) in Central Plaza & Every District
            BuildPlayableDistrictHubs(root, layout, p, trimMat, chromeMat, neonPrimary, winWarm, launderGlowMat);

            // 11. Town identity pass: themed terrain ring, skyline, per-district landmarks & street dressing
            TownLandmarksFactory.Build(root, layout, layout.cityId, _ownedMaterials);
        }

        // ------------------------------------------------------------------ Multi-Street Sidewalks, Lanes & Traffic Lights

        private static void BuildBlockSidewalks(Transform root, GeneratedCityLayout layout,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads,
            Material sidewalkMat, Material curbMat)
        {
            float halfW = layout.totalWidth * 0.5f;
            float halfD = layout.totalDepth * 0.5f;

            List<float[]> xIntervals = BuildBlockIntervals(-halfW, halfW, nsRoads);
            List<float[]> zIntervals = BuildBlockIntervals(-halfD, halfD, ewRoads);

            int idx = 0;
            for (int ix = 0; ix < xIntervals.Count; ix++)
            {
                float x0 = xIntervals[ix][0];
                float x1 = xIntervals[ix][1];
                float bw = x1 - x0;
                if (bw < 2.2f) continue;
                float cx = (x0 + x1) * 0.5f;

                for (int iz = 0; iz < zIntervals.Count; iz++)
                {
                    float z0 = zIntervals[iz][0];
                    float z1 = zIntervals[iz][1];
                    float bd = z1 - z0;
                    if (bd < 2.2f) continue;
                    float cz = (z0 + z1) * 0.5f;

                    // Raised concrete block slab + curb edge
                    Box(root, "BlockSidewalk_" + idx,
                        new Vector3(cx, 0.06f, cz),
                        new Vector3(bw, 0.12f, bd), sidewalkMat, false);
                    Box(root, "BlockCurb_" + idx,
                        new Vector3(cx, 0.075f, cz),
                        new Vector3(bw + 0.18f, 0.09f, bd + 0.18f), curbMat, false);
                    idx++;
                }
            }
        }

        private static List<float[]> BuildBlockIntervals(float minCoord, float maxCoord, List<RoadArterySpec> sortedRoads)
        {
            List<float[]> intervals = new List<float[]>();
            float cursor = minCoord;
            for (int i = 0; i < sortedRoads.Count; i++)
            {
                RoadArterySpec r = sortedRoads[i];
                float roadMin = r.centerCoord - r.width * 0.5f;
                float roadMax = r.centerCoord + r.width * 0.5f;
                if (roadMin - cursor > 1.5f)
                {
                    intervals.Add(new[] { cursor, roadMin });
                }
                cursor = Math.Max(cursor, roadMax);
            }
            if (maxCoord - cursor > 1.5f)
            {
                intervals.Add(new[] { cursor, maxCoord });
            }
            return intervals;
        }

        private static void BuildMultiStreetMarkings(Transform root, GeneratedCityLayout layout,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads, Material laneYellowMat)
        {
            float halfW = layout.totalWidth * 0.5f;
            float halfD = layout.totalDepth * 0.5f;
            float plazaClear = layout.plazaHalfSize + 1.5f;

            // North-South dashed yellow centerlines
            for (int r = 0; r < nsRoads.Count; r++)
            {
                float rx = nsRoads[r].centerCoord;
                for (float z = -halfD + 3.5f; z < halfD - 3.5f; z += 6.5f)
                {
                    if (Mathf.Abs(rx) < plazaClear && Mathf.Abs(z) < plazaClear) continue;
                    if (IsNearAnyRoad(z, ewRoads, 7.6f)) continue;
                    Box(root, "LaneNS_" + r + "_" + z.ToString("0", CultureInfo.InvariantCulture),
                        new Vector3(rx, 0.015f, z), new Vector3(0.18f, 0.02f, 2.8f), laneYellowMat, false);
                }
            }

            // East-West dashed yellow centerlines
            for (int r = 0; r < ewRoads.Count; r++)
            {
                float rz = ewRoads[r].centerCoord;
                for (float x = -halfW + 3.5f; x < halfW - 3.5f; x += 6.5f)
                {
                    if (Mathf.Abs(x) < plazaClear && Mathf.Abs(rz) < plazaClear) continue;
                    if (IsNearAnyRoad(x, nsRoads, 7.6f)) continue;
                    Box(root, "LaneEW_" + r + "_" + x.ToString("0", CultureInfo.InvariantCulture),
                        new Vector3(x, 0.015f, rz), new Vector3(2.8f, 0.02f, 0.18f), laneYellowMat, false);
                }
            }
        }

        private static void BuildIntersectionsAndTrafficLights(Transform root,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads,
            Material whiteMat, Material ironMat, Material housingMat,
            Material redMat, Material amberMat, Material greenMat)
        {
            int idx = 0;
            for (int n = 0; n < nsRoads.Count; n++)
            {
                RoadArterySpec ns = nsRoads[n];
                for (int e = 0; e < ewRoads.Count; e++)
                {
                    RoadArterySpec ew = ewRoads[e];

                    // Central Town Square (0,0) has the plaza monument instead of a traffic intersection
                    if (ns.gridIndex == 0 && ew.gridIndex == 0) continue;

                    float ix = ns.centerCoord;
                    float iz = ew.centerCoord;
                    float halfNS = ns.width * 0.5f;
                    float halfEW = ew.width * 0.5f;

                    // 4 White Zebra Crosswalks (North, South, East, West)
                    BuildZebraCrosswalk(root, idx * 4 + 0, ix, iz + halfEW + 1.5f, ns.width - 1.0f, true, whiteMat);
                    BuildZebraCrosswalk(root, idx * 4 + 1, ix, iz - halfEW - 1.5f, ns.width - 1.0f, true, whiteMat);
                    BuildZebraCrosswalk(root, idx * 4 + 2, ix + halfNS + 1.5f, iz, ew.width - 1.0f, false, whiteMat);
                    BuildZebraCrosswalk(root, idx * 4 + 3, ix - halfNS - 1.5f, iz, ew.width - 1.0f, false, whiteMat);

                    // Overhead Traffic-Light Gantries on two diagonal corners
                    bool nsGreen = (idx % 2 == 0);
                    BuildTrafficGantry(root, idx, ix, iz, halfNS, halfEW, 1f, 1f, nsGreen, ironMat, housingMat, redMat, amberMat, greenMat);
                    BuildTrafficGantry(root, idx + 500, ix, iz, halfNS, halfEW, -1f, -1f, !nsGreen, ironMat, housingMat, redMat, amberMat, greenMat);
                    idx++;
                }
            }
        }

        private static void BuildZebraCrosswalk(Transform root, int id, float cx, float cz, float span, bool acrossX, Material whiteMat)
        {
            int stripes = Mathf.Clamp(Mathf.RoundToInt(span / 1.05f), 4, 7);
            float step = span / stripes;
            float start = -span * 0.5f + step * 0.5f;
            for (int s = 0; s < stripes; s++)
            {
                float off = start + s * step;
                Vector3 pos = acrossX ? new Vector3(cx + off, 0.018f, cz) : new Vector3(cx, 0.018f, cz + off);
                Vector3 scale = acrossX ? new Vector3(0.46f, 0.02f, 2.0f) : new Vector3(2.0f, 0.02f, 0.46f);
                Box(root, "XWalk_" + id + "_" + s, pos, scale, whiteMat, false);
            }
        }

        private static void BuildTrafficGantry(Transform root, int id, float ix, float iz,
            float halfNS, float halfEW, float sx, float sz, bool primaryGreen,
            Material ironMat, Material housingMat, Material redMat, Material amberMat, Material greenMat)
        {
            float px = ix + sx * (halfNS + 0.75f);
            float pz = iz + sz * (halfEW + 0.75f);
            GameObject go = new GameObject("TrafficGantry_" + id);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(px, 0f, pz);

            // Vertical steel pole
            Cyl(go.transform, "Pole", new Vector3(0f, 3.1f, 0f), new Vector3(0.16f, 3.1f, 0.16f), ironMat);
            // Horizontal cantilever arm reaching over the N-S lane
            float armLen = halfNS + 1.2f;
            Box(go.transform, "ArmX", new Vector3(-sx * armLen * 0.5f, 5.85f, 0f), new Vector3(armLen, 0.16f, 0.16f), ironMat, false);
            // Signal head hanging from arm
            float headX = -sx * (armLen * 0.72f);
            Box(go.transform, "SignalBox", new Vector3(headX, 5.25f, 0f), new Vector3(0.42f, 1.18f, 0.36f), housingMat, false);
            // Glowing Red / Amber / Green lenses on both faces
            for (int face = -1; face <= 1; face += 2)
            {
                float fz = face * 0.19f;
                Sph(go.transform, "LensR_" + face, new Vector3(headX, 5.58f, fz), new Vector3(0.22f, 0.22f, 0.08f), primaryGreen ? housingMat : redMat);
                Sph(go.transform, "LensY_" + face, new Vector3(headX, 5.25f, fz), new Vector3(0.22f, 0.22f, 0.08f), amberMat);
                Sph(go.transform, "LensG_" + face, new Vector3(headX, 4.92f, fz), new Vector3(0.22f, 0.22f, 0.08f), primaryGreen ? greenMat : housingMat);
            }
        }

        // ------------------------------------------------------------------ Central Town Square Plaza

        private static void BuildCentralTownSquare(Transform root, GeneratedCityLayout layout, TownBiomeProfile p,
            Material plazaStoneMat, Material curbMat, Material trimMat, Material corniceMat, Material chromeMat,
            Material waterMat, Material fountainGlowMat, Material woodMat, Material ironMat,
            Material barkMat, Material foliageMat, Material sandstoneMat,
            Material neonA, Material neonB, Material lampMat)
        {
            float size = layout.plazaHalfSize * 1.95f;

            // Raised decorative Town Square stone apron
            Box(root, "TownSquare_Base", new Vector3(0f, 0.055f, 0f), new Vector3(size, 0.11f, size), plazaStoneMat, false);
            Box(root, "TownSquare_Trim", new Vector3(0f, 0.07f, 0f), new Vector3(size + 0.5f, 0.08f, size + 0.5f), curbMat, false);

            // Central Illuminated Stone Fountain / Monument at (0, 0)
            GameObject fountain = new GameObject("TownSquare_Fountain");
            fountain.transform.SetParent(root, false);
            fountain.transform.localPosition = Vector3.zero;

            Cyl(fountain.transform, "OuterBasin", new Vector3(0f, 0.42f, 0f), new Vector3(5.4f, 0.36f, 5.4f), plazaStoneMat);
            Cyl(fountain.transform, "OuterRim", new Vector3(0f, 0.78f, 0f), new Vector3(5.7f, 0.10f, 5.7f), corniceMat);
            Cyl(fountain.transform, "WaterDisc", new Vector3(0f, 0.72f, 0f), new Vector3(4.8f, 0.06f, 4.8f), waterMat);
            Cyl(fountain.transform, "CenterPedestal", new Vector3(0f, 1.55f, 0f), new Vector3(1.5f, 1.15f, 1.5f), plazaStoneMat);
            Cyl(fountain.transform, "UpperBowl", new Vector3(0f, 2.45f, 0f), new Vector3(2.4f, 0.18f, 2.4f), corniceMat);
            Cyl(fountain.transform, "UpperWater", new Vector3(0f, 2.56f, 0f), new Vector3(2.0f, 0.06f, 2.0f), fountainGlowMat);
            Cyl(fountain.transform, "SpireObelisk", new Vector3(0f, 3.65f, 0f), new Vector3(0.55f, 1.15f, 0.55f), trimMat);
            Sph(fountain.transform, "FountainCrownGlow", new Vector3(0f, 4.95f, 0f), new Vector3(0.75f, 0.75f, 0.75f), fountainGlowMat);

            GameObject fLightGo = new GameObject("FountainLight");
            fLightGo.transform.SetParent(fountain.transform, false);
            fLightGo.transform.localPosition = new Vector3(0f, 3.8f, 0f);
            Light fl = fLightGo.AddComponent<Light>();
            fl.type = LightType.Point;
            fl.color = new Color(0.55f, 0.88f, 1f, 1f);
            fl.intensity = 3.2f;
            fl.range = 18f;
            fl.shadows = LightShadows.None;

            // 4 Park Benches facing the fountain
            float benchDist = 5.8f;
            Vector3[] benchPos =
            {
                new Vector3(0f, 0.11f, -benchDist),
                new Vector3(0f, 0.11f, benchDist),
                new Vector3(-benchDist, 0.11f, 0f),
                new Vector3(benchDist, 0.11f, 0f)
            };
            float[] benchRot = { 0f, 180f, 90f, -90f };
            for (int b = 0; b < 4; b++)
            {
                GameObject bench = new GameObject("PlazaBench_" + b);
                bench.transform.SetParent(root, false);
                bench.transform.localPosition = benchPos[b];
                bench.transform.localRotation = Quaternion.Euler(0f, benchRot[b], 0f);
                Box(bench.transform, "Seat", new Vector3(0f, 0.48f, 0f), new Vector3(2.2f, 0.10f, 0.58f), woodMat, false);
                Box(bench.transform, "Back", new Vector3(0f, 0.82f, -0.24f), new Vector3(2.2f, 0.46f, 0.08f), woodMat, false);
                Box(bench.transform, "LegL", new Vector3(-0.92f, 0.24f, 0f), new Vector3(0.10f, 0.48f, 0.52f), ironMat, false);
                Box(bench.transform, "LegR", new Vector3(0.92f, 0.24f, 0f), new Vector3(0.10f, 0.48f, 0.52f), ironMat, false);
            }

            // 4 Corner Ornamental Planter Trees
            float treeOff = layout.plazaHalfSize * 0.72f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 tp = new Vector3(sx * treeOff, 0.11f, sz * treeOff);
                    Box(root, "PlazaPlanter_" + sx + "_" + sz, tp + new Vector3(0f, 0.30f, 0f), new Vector3(1.8f, 0.60f, 1.8f), sandstoneMat, false);
                    BuildStreetTree(root, (sx + 2) * 10 + (sz + 2), tp + new Vector3(0f, 0.55f, 0f), barkMat, foliageMat);
                }
            }

            // 4 Ornamental perimeter lamps on the plaza apron (emissive bulbs only, no Light components)
            float lampEdge = size * 0.5f - 1.4f;
            BuildSingleLamp(root, 900, -lampEdge, 0.11f, 1f, 0f, ironMat, lampMat, p.lampLightColor, false);
            BuildSingleLamp(root, 901, lampEdge, 0.11f, -1f, 0f, ironMat, lampMat, p.lampLightColor, false);
            BuildSingleLamp(root, 902, 0f, 0.11f, 0f, 1f, ironMat, lampMat, p.lampLightColor, false);
            BuildSingleLamp(root, 903, 0f, 0.11f, 0f, -1f, ironMat, lampMat, p.lampLightColor, false);

            // Grand Town Welcome Arch at the southern entrance of the plaza
            BuildWelcomeArch(root, p, -layout.plazaHalfSize - 1.2f, trimMat, corniceMat, chromeMat, neonA, neonB, lampMat);
        }

        private static void BuildWelcomeArch(Transform root, TownBiomeProfile p, float z,
            Material pillarMat, Material trimMat, Material chromeMat,
            Material neonA, Material neonB, Material lampMat)
        {
            GameObject arch = new GameObject("TownWelcomeArch_" + p.biome);
            arch.transform.SetParent(root, false);
            arch.transform.localPosition = new Vector3(0f, 0f, z);

            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * 5.05f;
                Box(arch.transform, "PillarBase_" + side, new Vector3(px, 0.45f, 0f), new Vector3(0.95f, 0.90f, 0.95f), trimMat, false);
                Box(arch.transform, "PillarShaft_" + side, new Vector3(px, 3.25f, 0f), new Vector3(0.62f, 5.10f, 0.62f), pillarMat, false);
                Box(arch.transform, "PillarCap_" + side, new Vector3(px, 5.95f, 0f), new Vector3(0.96f, 0.34f, 0.96f), trimMat, false);
                Box(arch.transform, "PillarNeon_" + side, new Vector3(px - side * 0.34f, 3.25f, 0f), new Vector3(0.08f, 4.2f, 0.14f), neonB, false);
            }

            Box(arch.transform, "ArchBeam", new Vector3(0f, 6.15f, 0f), new Vector3(11.2f, 0.48f, 0.72f), trimMat, false);
            Box(arch.transform, "ArchSignBoard", new Vector3(0f, 7.05f, 0f), new Vector3(8.6f, 1.35f, 0.44f), pillarMat, false);
            Box(arch.transform, "ArchSignCap", new Vector3(0f, 7.82f, 0f), new Vector3(9.1f, 0.22f, 0.60f), chromeMat, false);

            for (int face = -1; face <= 1; face += 2)
            {
                float fz = face * 0.25f;
                Box(arch.transform, "ArchNeonTop_" + face, new Vector3(0f, 7.46f, fz), new Vector3(8.2f, 0.16f, 0.08f), neonA, false);
                Box(arch.transform, "ArchNeonMid_" + face, new Vector3(0f, 7.02f, fz), new Vector3(6.6f, 0.36f, 0.08f), neonB, false);
                Box(arch.transform, "ArchNeonBot_" + face, new Vector3(0f, 6.58f, fz), new Vector3(8.2f, 0.16f, 0.08f), neonA, false);
            }

            for (int g = -1; g <= 1; g++)
            {
                Sph(arch.transform, "ArchGlobe_" + g, new Vector3(g * 2.8f, 5.75f, 0f), new Vector3(0.32f, 0.26f, 0.32f), lampMat);
            }
        }

        // ------------------------------------------------------------------ West Waterfront Harbor Edge

        private static void BuildWestWaterfrontHarbor(Transform root, GeneratedCityLayout layout,
            Material waterMat, Material timberMat, Material quayMat, Material ironMat, Material craneMat,
            Material redMat, Material blueMat, Material tealMat, Material amberMat, Material beaconMat)
        {
            float westEdgeX = -layout.totalWidth * 0.5f - 8f;
            float depth = layout.totalDepth + 120f;

            // Shimmering deep-blue ocean plane extending west
            Box(root, "Harbor_Water",
                new Vector3(westEdgeX - 42f, -0.35f, 0f),
                new Vector3(84f, 0.20f, depth), waterMat, false);

            // Concrete seawall & boardwalk promenade along the harbor edge
            Box(root, "Harbor_Seawall",
                new Vector3(westEdgeX + 1.5f, 0.08f, 0f),
                new Vector3(3.2f, 0.85f, layout.totalDepth + 16f), quayMat, true);

            // 3 Timber Dock Piers jutting west over the water
            float pierSpanZ = layout.totalDepth * 0.30f;
            float[] pierZs = { -pierSpanZ, 0f, pierSpanZ };
            for (int i = 0; i < pierZs.Length; i++)
            {
                float pz = pierZs[i];
                GameObject pier = new GameObject("Harbor_Pier_" + i);
                pier.transform.SetParent(root, false);
                pier.transform.localPosition = new Vector3(westEdgeX - 9.5f, 0f, pz);

                Box(pier.transform, "Deck", new Vector3(0f, 0.28f, 0f), new Vector3(19f, 0.24f, 6.2f), timberMat, true);
                for (int pIdx = -3; pIdx <= 3; pIdx++)
                {
                    float px = pIdx * 2.8f;
                    Cyl(pier.transform, "PilingN_" + pIdx, new Vector3(px, -0.25f, 2.7f), new Vector3(0.32f, 0.85f, 0.32f), timberMat);
                    Cyl(pier.transform, "PilingS_" + pIdx, new Vector3(px, -0.25f, -2.7f), new Vector3(0.32f, 0.85f, 0.32f), timberMat);
                }
                // Iron mooring bollards on pier
                Cyl(pier.transform, "BollardEndN", new Vector3(-8.4f, 0.68f, 2.3f), new Vector3(0.28f, 0.36f, 0.28f), ironMat);
                Cyl(pier.transform, "BollardEndS", new Vector3(-8.4f, 0.68f, -2.3f), new Vector3(0.28f, 0.36f, 0.28f), ironMat);
            }

            // Stacked Colorful Shipping Containers along the waterfront quay
            Material[] containerMats = { redMat, blueMat, tealMat, amberMat };
            int cIdx = 0;
            for (float z = -layout.totalDepth * 0.42f; z <= layout.totalDepth * 0.42f; z += 14f)
            {
                if (Mathf.Abs(z) < 7.5f) continue; // keep Central Ave vista open to the main pier
                Material m1 = containerMats[cIdx % containerMats.Length];
                Material m2 = containerMats[(cIdx + 1) % containerMats.Length];
                float cx = westEdgeX + 4.4f;
                Box(root, "DockContainerA_" + cIdx, new Vector3(cx, 1.30f, z), new Vector3(2.6f, 2.6f, 6.4f), m1, true);
                if (cIdx % 2 == 0)
                {
                    Box(root, "DockContainerB_" + cIdx, new Vector3(cx, 3.92f, z + 0.25f), new Vector3(2.6f, 2.6f, 6.4f), m2, false);
                }
                cIdx++;
            }

            // 2 Towering Dockside Gantry Crane Silhouettes
            float[] craneZs = { -pierSpanZ * 0.55f, pierSpanZ * 0.55f };
            for (int c = 0; c < craneZs.Length; c++)
            {
                GameObject crane = new GameObject("Harbor_GantryCrane_" + c);
                crane.transform.SetParent(root, false);
                crane.transform.localPosition = new Vector3(westEdgeX + 1.2f, 0f, craneZs[c]);

                // 4 tall legs
                for (int lx = -1; lx <= 1; lx += 2)
                {
                    for (int lz = -1; lz <= 1; lz += 2)
                    {
                        Box(crane.transform, "Leg_" + lx + "_" + lz,
                            new Vector3(lx * 2.2f, 9.5f, lz * 3.0f),
                            new Vector3(0.55f, 19.0f, 0.55f), craneMat, false);
                    }
                }
                // Cross-bracing & top machinery house
                Box(crane.transform, "CrossTie", new Vector3(0f, 11.5f, 0f), new Vector3(4.8f, 0.65f, 6.4f), craneMat, false);
                Box(crane.transform, "MachineryCab", new Vector3(0f, 19.6f, 0f), new Vector3(4.6f, 2.2f, 5.2f), craneMat, false);
                // Long horizontal boom extending over the water
                Box(crane.transform, "Boom", new Vector3(-7.5f, 18.2f, 0f), new Vector3(26.0f, 0.95f, 1.4f), craneMat, false);
                // Hanging cable & spreader hook
                Box(crane.transform, "Cable", new Vector3(-14.5f, 13.0f, 0f), new Vector3(0.14f, 9.5f, 0.14f), ironMat, false);
                Box(crane.transform, "Spreader", new Vector3(-14.5f, 8.2f, 0f), new Vector3(2.4f, 0.45f, 4.6f), ironMat, false);
                // Aviation warning beacon
                Sph(crane.transform, "CraneBeacon", new Vector3(0f, 21.1f, 0f), new Vector3(0.55f, 0.55f, 0.55f), beaconMat);
            }
        }

        // ------------------------------------------------------------------ Distinct Architecture per District

        private static void BuildDistrictBuilding(Transform root, int idx, CityBuildingSpec b,
            GeneratedCityLayout layout, TownBiomeProfile p,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads,
            Material[] facadeMats, Material motelStuccoMat, Material downtownBrickMat,
            Material warehouseSteelMat, Material warehouseBrickMat,
            Material suburbiaSidingA, Material suburbiaSidingB, Material roofShingleMat, Material lawnGreenMat,
            Material skyscraperGlassMat, Material foundryDarkMat,
            Material trimMat, Material corniceMat, Material darkFrameMat, Material doorWoodMat,
            Material ironMat, Material siloSteelMat, Material awningA, Material awningB,
            Material winWarm, Material winCool, Material shopGlow, Material neonA, Material neonB,
            Material forgeGlowMat, Material barkMat, Material foliageMat, ref int billboardCount, ref int detailBudget)
        {
            Material bodyMat = PickDistrictFacadeMaterial(b, facadeMats, motelStuccoMat, downtownBrickMat,
                warehouseSteelMat, warehouseBrickMat, suburbiaSidingA, suburbiaSidingB, skyscraperGlassMat, foundryDarkMat);

            float w = b.width;
            float d = b.depth;
            float h = b.height;
            int unlock = b.districtUnlockLevel;
            bool industrial = b.district == CityDistrictKind.Industrial;
            bool tower = b.district == CityDistrictKind.DowntownTower;

            // Main building mass (the only collider of the building)
            Box(root, "Bldg_" + idx + "_D" + unlock,
                new Vector3(b.worldX, h * 0.5f, b.worldZ),
                new Vector3(w, h, d), bodyMat, true);

            // Roof cornice + stepped parapet (skip on pitched-roof suburbia homes)
            if (unlock != 4)
            {
                Box(root, "RoofCornice_" + idx,
                    new Vector3(b.worldX, h + 0.16f, b.worldZ),
                    new Vector3(w + 0.30f, 0.32f, d + 0.30f), corniceMat, false);
                Box(root, "RoofParapet_" + idx,
                    new Vector3(b.worldX, h + 0.50f, b.worldZ),
                    new Vector3(w - 0.10f, 0.36f, d - 0.10f), corniceMat, false);
            }

            // Brick/stone belt courses on multi-story buildings
            if (b.stories >= 3 && unlock != 3)
            {
                Box(root, "BeltCornice_" + idx,
                    new Vector3(b.worldX, 3.85f, b.worldZ),
                    new Vector3(w + 0.20f, 0.20f, d + 0.20f), corniceMat, false);
                if (b.stories >= 5)
                {
                    float beltY = h * 0.62f;
                    if (beltY > 5.4f && beltY < h - 1.6f)
                    {
                        Box(root, "BeltCourse_" + idx,
                            new Vector3(b.worldX, beltY, b.worldZ),
                            new Vector3(w + 0.16f, 0.14f, d + 0.16f), trimMat, false);
                    }
                }
            }

            // Determine nearest street direction so storefronts face the road
            float faceDirX, faceDirZ;
            bool facesAlongX;
            bool isStreetFacing = FindNearestRoadFacing(b.worldX, b.worldZ, layout.sizeSpec.lotSize * 1.45f, nsRoads, ewRoads, out faceDirX, out faceDirZ, out facesAlongX);

            // Upper-story glowing window bands
            int startBand = (isStreetFacing && (unlock == 1 || unlock == 2)) ? 1 : 0;
            int bands = Mathf.Min(b.stories, unlock == 5 ? 9 : 5);
            Material winMat = (unlock == 5 && tower) ? winCool : winWarm;
            if (unlock != 3) // warehouses have clerestory windows instead
            {
                for (int s = startBand; s < bands; s++)
                {
                    float wy = 2.2f + (s * (h - 2.8f) / Mathf.Max(1, bands));
                    if (wy > h - 0.8f) continue;
                    Box(root, "WinBand_" + idx + "_" + s,
                        new Vector3(b.worldX, wy, b.worldZ),
                        new Vector3(w + 0.06f, 0.68f, d + 0.06f), winMat, false);
                }
            }

            bool hasStorefront = false;

            // District-specific architectural flair
            switch (unlock)
            {
                case 1: // Old Motel & Roadhouse Quarter
                    if (b.stories >= 2)
                    {
                        // Motel exterior walkway overhang
                        Box(root, "MotelDeck_" + idx,
                            new Vector3(b.worldX, 3.55f, b.worldZ),
                            new Vector3(w + 0.85f, 0.14f, d + 0.85f), trimMat, false);
                    }
                    if (isStreetFacing)
                    {
                        hasStorefront = true;
                        BuildStorefront(root, idx, b, faceDirX, faceDirZ, facesAlongX,
                            darkFrameMat, doorWoodMat, shopGlow, awningA, awningB, corniceMat,
                            (idx % 2 == 0) ? neonA : neonB, false, ironMat);
                    }
                    break;

                case 2: // Downtown Commercial Strip
                    if (isStreetFacing)
                    {
                        hasStorefront = true;
                        BuildStorefront(root, idx, b, faceDirX, faceDirZ, facesAlongX,
                            darkFrameMat, doorWoodMat, shopGlow, awningA, awningB, corniceMat,
                            (idx % 2 == 0) ? neonA : neonB, false, ironMat);
                    }
                    if (b.stories >= 4)
                    {
                        Box(root, "DowntownPenthouse_" + idx,
                            new Vector3(b.worldX, h + 1.05f, b.worldZ),
                            new Vector3(w * 0.48f, 1.8f, d * 0.48f), trimMat, false);
                    }
                    break;

                case 3: // Harbor Docks & Warehouse Row
                    // Sawtooth / monitor roof skylight ridge
                    Box(root, "WarehouseMonitor_" + idx,
                        new Vector3(b.worldX, h + 0.72f, b.worldZ),
                        new Vector3(w * 0.64f, 1.05f, d * 0.86f), warehouseSteelMat, false);
                    Box(root, "WarehouseClerestory_" + idx,
                        new Vector3(b.worldX, h + 0.72f, b.worldZ),
                        new Vector3(w * 0.66f, 0.42f, d * 0.88f), winWarm, false);
                    // Metallic roll-up loading bay door + slats + concrete loading dock apron
                    if (isStreetFacing)
                    {
                        float lx = b.worldX + faceDirX * (w * 0.5f + 0.05f);
                        float lz = b.worldZ + faceDirZ * (d * 0.5f + 0.05f);
                        float baySpan = facesAlongX ? Mathf.Min(3.4f, d * 0.55f) : Mathf.Min(3.4f, w * 0.55f);
                        Vector3 baySize = facesAlongX ? new Vector3(0.12f, 2.8f, baySpan)
                                                      : new Vector3(baySpan, 2.8f, 0.12f);
                        Box(root, "LoadingBay_" + idx, new Vector3(lx, 1.45f, lz), baySize, darkFrameMat, false);
                        float slatOff = 0.10f;
                        if (facesAlongX)
                        {
                            Box(root, "LoadingBaySlatA_" + idx, new Vector3(lx + faceDirX * slatOff, 2.0f, lz), new Vector3(0.06f, 0.09f, baySpan * 0.92f), siloSteelMat, false);
                            Box(root, "LoadingBaySlatB_" + idx, new Vector3(lx + faceDirX * slatOff, 1.2f, lz), new Vector3(0.06f, 0.09f, baySpan * 0.92f), siloSteelMat, false);
                            Box(root, "LoadingDock_" + idx, new Vector3(b.worldX + faceDirX * (w * 0.5f + 0.80f), 0.34f, b.worldZ), new Vector3(1.5f, 0.68f, baySpan + 1.2f), corniceMat, false);
                        }
                        else
                        {
                            Box(root, "LoadingBaySlatA_" + idx, new Vector3(lx, 2.0f, lz + faceDirZ * slatOff), new Vector3(baySpan * 0.92f, 0.09f, 0.06f), siloSteelMat, false);
                            Box(root, "LoadingBaySlatB_" + idx, new Vector3(lx, 1.2f, lz + faceDirZ * slatOff), new Vector3(baySpan * 0.92f, 0.09f, 0.06f), siloSteelMat, false);
                            Box(root, "LoadingDock_" + idx, new Vector3(b.worldX, 0.34f, b.worldZ + faceDirZ * (d * 0.5f + 0.80f)), new Vector3(baySpan + 1.2f, 0.68f, 1.5f), corniceMat, false);
                        }
                    }
                    break;

                case 4: // Neon Bayou & Suburbia Heights
                    // Green front/side yard patch
                    Box(root, "SuburbYard_" + idx,
                        new Vector3(b.worldX, 0.13f, b.worldZ),
                        new Vector3(w + 2.2f, 0.04f, d + 2.2f), lawnGreenMat, false);
                    // Multi-tier pitched gabled roof
                    Box(root, "SuburbRoof1_" + idx,
                        new Vector3(b.worldX, h + 0.55f, b.worldZ),
                        new Vector3(w + 0.55f, 0.62f, d + 0.55f), roofShingleMat, false);
                    Box(root, "SuburbRoof2_" + idx,
                        new Vector3(b.worldX, h + 1.15f, b.worldZ),
                        new Vector3(w * 0.68f, 0.60f, d * 0.86f), roofShingleMat, false);
                    Box(root, "SuburbRoof3_" + idx,
                        new Vector3(b.worldX, h + 1.70f, b.worldZ),
                        new Vector3(w * 0.34f, 0.52f, d * 0.82f), roofShingleMat, false);
                    // Wrought-iron lounge balcony on 2-story street-facing buildings
                    if (isStreetFacing && b.stories >= 2)
                    {
                        hasStorefront = true;
                        BuildStorefront(root, idx, b, faceDirX, faceDirZ, facesAlongX,
                            darkFrameMat, doorWoodMat, shopGlow, awningA, awningB, corniceMat,
                            neonB, true, ironMat);
                    }
                    // Yard tree on alternating suburban lots
                    if (idx % 2 == 0)
                    {
                        BuildStreetTree(root, 2000 + idx, new Vector3(b.worldX + w * 0.5f + 0.9f, 0.14f, b.worldZ + d * 0.35f), barkMat, foliageMat);
                    }
                    break;

                default: // 5: Financial Skyline & Industrial Foundry
                    if (industrial)
                    {
                        // Industrial foundry smokestacks & glowing orange vents
                        float sx = b.worldX + w * 0.22f;
                        float sz = b.worldZ - d * 0.20f;
                        Cyl(root, "FoundryStack_" + idx, new Vector3(sx, h + 3.2f, sz), new Vector3(0.55f, 3.2f, 0.55f), siloSteelMat);
                        Box(root, "FoundryGlow_" + idx,
                            new Vector3(b.worldX, h - 1.2f, b.worldZ),
                            new Vector3(w + 0.14f, 0.38f, d + 0.14f), forgeGlowMat, false);
                    }
                    else
                    {
                        // Towering glass skyscraper crown, spire & rooftop billboards
                        Box(root, "SkyCrown_" + idx,
                            new Vector3(b.worldX, h + 1.6f, b.worldZ),
                            new Vector3(w * 0.60f, 3.0f, d * 0.60f), trimMat, false);
                        Cyl(root, "SkySpire_" + idx,
                            new Vector3(b.worldX, h + 5.8f, b.worldZ),
                            new Vector3(0.16f, 3.6f, 0.16f), ironMat);
                        Sph(root, "SkyBeacon_" + idx,
                            new Vector3(b.worldX, h + 9.4f, b.worldZ),
                            new Vector3(0.42f, 0.42f, 0.42f), neonB);

                        if (billboardCount < 16)
                        {
                            Material bbMat = (billboardCount % 2 == 0) ? neonA : neonB;
                            // Glowing rooftop billboard facing south toward the city center
                            float by = h + 2.4f;
                            float bz = b.worldZ - d * 0.5f - 0.12f;
                            Box(root, "RoofBillboardFrame_" + idx,
                                new Vector3(b.worldX, by, bz),
                                new Vector3(w * 0.84f, 3.2f, 0.22f), ironMat, false);
                            Box(root, "RoofBillboardGlow_" + idx,
                                new Vector3(b.worldX, by, bz - 0.14f),
                                new Vector3(w * 0.74f, 2.6f, 0.08f), bbMat, false);
                            billboardCount++;
                        }
                    }
                    break;
            }

            // ---- Realism pass (bounded by detailBudget): framed window grids, bay windows, roof props,
            //      stepped tower setbacks and projecting neon blade signs. No new colliders/components. ----
            bool facing = isStreetFacing;
            float frontDirX = faceDirX;
            float frontDirZ = faceDirZ;
            bool frontAlongX = facesAlongX;
            if (!facing)
            {
                // default: dress the south wall when no street is in reach
                frontDirX = 0f;
                frontDirZ = -1f;
                frontAlongX = false;
                facing = true;
            }

            if (facing && !industrial)
            {
                float frontSpan = frontAlongX ? d : w;
                int cols = Mathf.Clamp(Mathf.RoundToInt(frontSpan / 3.2f), 2, 4);
                int firstFloor = hasStorefront ? 1 : 0;
                int rows = Mathf.Min(3, b.stories - firstFloor);
                float floorH = h / Mathf.Max(1, b.stories);
                if (rows >= 1)
                {
                    int cost = rows * (1 + 2 * cols);
                    if (detailBudget >= cost + 70)
                    {
                        BuildFacadeWindowGrid(root, idx, 0, b, frontDirX, frontDirZ, frontAlongX, rows, cols, firstFloor, floorH,
                            darkFrameMat, skyscraperGlassMat, corniceMat, winMat, winCool);
                        detailBudget -= cost;

                        // Perpendicular side wall gets a smaller 2-bay grid
                        int sideRows = Mathf.Min(2, rows);
                        int sideCost = sideRows * 5;
                        if (detailBudget >= sideCost + 30)
                        {
                            float sdx = 0f, sdz = 0f;
                            if (frontAlongX) sdz = ((idx & 1) == 0) ? 1f : -1f;
                            else sdx = ((idx & 1) == 0) ? 1f : -1f;
                            BuildFacadeWindowGrid(root, idx, 1, b, sdx, sdz, !frontAlongX, sideRows, 2, firstFloor, floorH,
                                darkFrameMat, skyscraperGlassMat, corniceMat, winMat, winCool);
                            detailBudget -= sideCost;
                        }
                    }
                }
            }

            if (unlock == 4 && isStreetFacing && detailBudget >= 2)
            {
                // Residential bay window projecting from the street facade
                GameObject bay = new GameObject("BayWindow_" + idx);
                bay.transform.SetParent(root, false);
                float faceDist = facesAlongX ? w * 0.5f : d * 0.5f;
                float span = facesAlongX ? d : w;
                bay.transform.localPosition = new Vector3(b.worldX + faceDirX * faceDist, 0f, b.worldZ + faceDirZ * faceDist);
                float yaw = facesAlongX ? (faceDirX > 0f ? 0f : 180f) : (faceDirZ > 0f ? -90f : 90f);
                bay.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                float bayW = Mathf.Min(2.4f, span * 0.42f);
                Box(bay.transform, "BayBody", new Vector3(0.30f, 1.75f, 0f), new Vector3(0.62f, 1.5f, bayW), bodyMat, false);
                Box(bay.transform, "BayGlass", new Vector3(0.64f, 1.78f, 0f), new Vector3(0.06f, 1.02f, bayW * 0.78f), winWarm, false);
                detailBudget -= 2;
            }

            // Rooftop mechanicals per district (AC units, vents, water tanks, chimneys) + tower setbacks
            switch (unlock)
            {
                case 1:
                    Box(root, "RoofAC_" + idx,
                        new Vector3(b.worldX + w * 0.18f, h + 0.68f, b.worldZ - d * 0.12f),
                        new Vector3(1.5f, 0.55f, 1.1f), trimMat, false);
                    if ((idx & 1) == 0)
                        Box(root, "RoofAC2_" + idx,
                            new Vector3(b.worldX - w * 0.16f, h + 0.62f, b.worldZ + d * 0.14f),
                            new Vector3(1.0f, 0.46f, 0.9f), siloSteelMat, false);
                    break;
                case 2:
                    Box(root, "RoofAC_" + idx,
                        new Vector3(b.worldX + w * 0.20f, h + 0.68f, b.worldZ + d * 0.16f),
                        new Vector3(1.6f, 0.55f, 1.2f), siloSteelMat, false);
                    if (idx % 4 == 1)
                    {
                        BuildRoofWaterTank(root, idx, new Vector3(b.worldX - w * 0.16f, h + 0.68f, b.worldZ - d * 0.10f),
                            1.5f, trimMat, siloSteelMat, ironMat);
                    }
                    break;
                case 3:
                    Cyl(root, "RoofVentA_" + idx,
                        new Vector3(b.worldX - w * 0.22f, h + 1.78f, b.worldZ + d * 0.20f),
                        new Vector3(0.55f, 0.48f, 0.55f), siloSteelMat);
                    Cyl(root, "RoofVentB_" + idx,
                        new Vector3(b.worldX + w * 0.24f, h + 1.68f, b.worldZ - d * 0.22f),
                        new Vector3(0.45f, 0.38f, 0.45f), siloSteelMat);
                    break;
                case 4:
                    if (idx % 3 != 0)
                        Box(root, "Chimney_" + idx,
                            new Vector3(b.worldX + w * 0.22f, h + 1.55f, b.worldZ + d * 0.16f),
                            new Vector3(0.62f, 2.2f, 0.62f), downtownBrickMat, false);
                    break;
                default:
                    if (industrial)
                    {
                        Cyl(root, "RoofVentA_" + idx,
                            new Vector3(b.worldX - w * 0.24f, h + 1.72f, b.worldZ + d * 0.18f),
                            new Vector3(0.58f, 0.42f, 0.58f), siloSteelMat);
                        Cyl(root, "RoofVentB_" + idx,
                            new Vector3(b.worldX + w * 0.18f, h + 1.62f, b.worldZ - d * 0.20f),
                            new Vector3(0.48f, 0.34f, 0.48f), siloSteelMat);
                    }
                    else if (h > 26f)
                    {
                        // Stepped art-deco tower setbacks below the crown
                        Box(root, "SkySetback1_" + idx,
                            new Vector3(b.worldX, h * 0.90f, b.worldZ),
                            new Vector3(w * 0.86f, h * 0.20f, d * 0.86f), bodyMat, false);
                        if (h > 36f)
                            Box(root, "SkySetback2_" + idx,
                                new Vector3(b.worldX, h * 0.96f, b.worldZ),
                                new Vector3(w * 0.74f, h * 0.14f, d * 0.74f), bodyMat, false);
                    }
                    else
                    {
                        Box(root, "RoofAC_" + idx,
                            new Vector3(b.worldX + w * 0.18f, h + 0.68f, b.worldZ - d * 0.14f),
                            new Vector3(1.4f, 0.55f, 1.1f), siloSteelMat, false);
                    }
                    break;
            }

            // Projecting neon blade sign for neon-flagged buildings (bracket + backing + glowing blade)
            if (b.hasNeon && detailBudget >= 3)
            {
                float faceDist = frontAlongX ? w * 0.5f : d * 0.5f;
                float span = frontAlongX ? d : w;
                float yaw = frontAlongX ? (frontDirX > 0f ? 0f : 180f) : (frontDirZ > 0f ? -90f : 90f);
                GameObject blade = new GameObject("BladeSign_" + idx);
                blade.transform.SetParent(root, false);
                blade.transform.localPosition = new Vector3(b.worldX + frontDirX * faceDist, 0f, b.worldZ + frontDirZ * faceDist);
                blade.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                float edgeZ = (span * 0.5f - 0.45f) * (((idx & 2) == 0) ? -1f : 1f);
                float topY = Mathf.Min(h - 0.55f, 6.4f);
                float signH = Mathf.Min(2.4f, Mathf.Max(1.2f, topY - 3.7f));
                if (signH > topY - 0.7f) signH = Mathf.Max(0.8f, topY - 0.7f);
                float signCy = topY - signH * 0.5f;
                Material nb = ((idx & 1) == 0) ? neonA : neonB;
                Box(blade.transform, "BladeArm", new Vector3(0.34f, topY, edgeZ), new Vector3(0.74f, 0.10f, 0.10f), ironMat, false);
                Box(blade.transform, "BladeBack", new Vector3(0.72f, signCy, edgeZ), new Vector3(0.14f, signH, 0.62f), darkFrameMat, false);
                Box(blade.transform, "BladeNeon", new Vector3(0.80f, signCy, edgeZ), new Vector3(0.06f, signH * 0.86f, 0.40f), nb, false);
                detailBudget -= 3;
            }
        }

        /// <summary>Framed, sill-led window grid (lit + dark glass mix) hugging one facade plane. Boxes only.</summary>
        private static void BuildFacadeWindowGrid(Transform root, int idx, int slot, CityBuildingSpec b,
            float dirX, float dirZ, bool facesAlongX, int rows, int cols, int firstFloor, float floorH,
            Material frameMat, Material darkGlass, Material sillMat, Material litMat, Material litAlt)
        {
            GameObject grid = new GameObject("WindowGrid_" + idx + "_" + slot);
            grid.transform.SetParent(root, false);
            float faceDist = facesAlongX ? b.width * 0.5f : b.depth * 0.5f;
            float span = facesAlongX ? b.depth : b.width;
            grid.transform.localPosition = new Vector3(b.worldX + dirX * faceDist, 0f, b.worldZ + dirZ * faceDist);
            float yaw = facesAlongX ? (dirX > 0f ? 0f : 180f) : (dirZ > 0f ? -90f : 90f);
            grid.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            float usable = Mathf.Max(1.6f, span - 1.2f);
            float colW = usable / cols;
            float winW = Mathf.Clamp(colW * 0.56f, 0.6f, 1.5f);
            float winH = Mathf.Clamp(floorH * 0.48f, 0.85f, 1.9f);
            float clampTop = b.height - 0.55f;

            for (int r = 0; r < rows; r++)
            {
                int floorIndex = firstFloor + r;
                float cy = (floorIndex + 0.5f) * floorH;
                if (cy + winH * 0.5f > clampTop) cy = clampTop - winH * 0.5f;
                if (cy - winH * 0.5f < 0.5f) continue;
                // Continuous stone sill / string course under this row
                Box(grid.transform, "Sill_" + r, new Vector3(0.07f, cy - winH * 0.5f - 0.09f, 0f),
                    new Vector3(0.16f, 0.11f, usable + 0.2f), sillMat, false);
                for (int c = 0; c < cols; c++)
                {
                    float cz = -usable * 0.5f + colW * (c + 0.5f);
                    bool lit = Hash01(idx * 131 + slot * 977 + r * 17 + c, 7) > 0.42f;
                    Material glass = lit ? ((((idx + r + c) % 5) == 0) ? litAlt : litMat) : darkGlass;
                    Box(grid.transform, "WFrame_" + r + "_" + c, new Vector3(0.05f, cy, cz),
                        new Vector3(0.12f, winH + 0.22f, winW + 0.20f), frameMat, false);
                    Box(grid.transform, "WGlass_" + r + "_" + c, new Vector3(0.09f, cy, cz),
                        new Vector3(0.08f, winH, winW), glass, false);
                }
            }
        }

        /// <summary>Rooftop wooden/steel water tank on cross-braced legs (4 prims).</summary>
        private static void BuildRoofWaterTank(Transform root, int idx, Vector3 basePos, float radius,
            Material legMat, Material tankMat, Material capMat)
        {
            float legH = 1.6f;
            Box(root, "TankLegA_" + idx, basePos + new Vector3(0f, legH * 0.5f, 0f), new Vector3(radius * 1.4f, legH, 0.14f), legMat, false);
            Box(root, "TankLegB_" + idx, basePos + new Vector3(0f, legH * 0.5f, 0f), new Vector3(0.14f, legH, radius * 1.4f), legMat, false);
            Cyl(root, "Tank_" + idx, basePos + new Vector3(0f, legH + radius * 0.9f, 0f), new Vector3(radius * 1.9f, radius * 0.9f, radius * 1.9f), tankMat);
            Cyl(root, "TankCap_" + idx, basePos + new Vector3(0f, legH + radius * 1.92f, 0f), new Vector3(radius * 2.04f, radius * 0.14f, radius * 2.04f), capMat);
        }

        private static float Hash01(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393) ^ (uint)(b * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        private static Material PickDistrictFacadeMaterial(CityBuildingSpec b,
            Material[] facadeMats, Material motelStuccoMat, Material downtownBrickMat,
            Material warehouseSteelMat, Material warehouseBrickMat,
            Material suburbiaSidingA, Material suburbiaSidingB,
            Material skyscraperGlassMat, Material foundryDarkMat)
        {
            switch (b.districtUnlockLevel)
            {
                case 1: return (b.colorVariant % 2 == 0) ? motelStuccoMat : facadeMats[b.colorVariant % facadeMats.Length];
                case 2: return (b.colorVariant % 2 == 0) ? downtownBrickMat : facadeMats[b.colorVariant % facadeMats.Length];
                case 3: return (b.colorVariant % 2 == 0) ? warehouseSteelMat : warehouseBrickMat;
                case 4: return (b.colorVariant % 2 == 0) ? suburbiaSidingA : suburbiaSidingB;
                default: return (b.district == CityDistrictKind.Industrial) ? foundryDarkMat : skyscraperGlassMat;
            }
        }

        private static bool FindNearestRoadFacing(float wx, float wz, float threshold,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads,
            out float dirX, out float dirZ, out bool facesAlongX)
        {
            float bestDist = threshold;
            dirX = 0f;
            dirZ = 0f;
            facesAlongX = true;
            bool found = false;

            for (int i = 0; i < nsRoads.Count; i++)
            {
                float d = Mathf.Abs(nsRoads[i].centerCoord - wx);
                if (d < bestDist)
                {
                    bestDist = d;
                    dirX = (nsRoads[i].centerCoord > wx) ? 1f : -1f;
                    dirZ = 0f;
                    facesAlongX = true;
                    found = true;
                }
            }
            for (int i = 0; i < ewRoads.Count; i++)
            {
                float d = Mathf.Abs(ewRoads[i].centerCoord - wz);
                if (d < bestDist)
                {
                    bestDist = d;
                    dirX = 0f;
                    dirZ = (ewRoads[i].centerCoord > wz) ? 1f : -1f;
                    facesAlongX = false;
                    found = true;
                }
            }
            return found;
        }

        private static void BuildStorefront(Transform root, int idx, CityBuildingSpec b,
            float dirX, float dirZ, bool facesAlongX,
            Material darkFrame, Material doorMat, Material shopGlow,
            Material awningA, Material awningB, Material corniceMat,
            Material neonMat, bool withIronBalcony, Material ironMat)
        {
            GameObject sf = new GameObject("Storefront_" + idx);
            sf.transform.SetParent(root, false);
            float faceDist = facesAlongX ? (b.width * 0.5f) : (b.depth * 0.5f);
            float span = facesAlongX ? b.depth : b.width;
            sf.transform.localPosition = new Vector3(b.worldX + dirX * faceDist, 0f, b.worldZ + dirZ * faceDist);

            // Local +X points outward from the building facade toward the street
            float yaw = facesAlongX ? (dirX > 0f ? 0f : 180f) : (dirZ > 0f ? -90f : 90f);
            sf.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            float usableSpan = Mathf.Max(3.4f, span - 0.8f);

            // Storefront cornice overhang
            Box(sf.transform, "Cornice", new Vector3(0.18f, 3.80f, 0f), new Vector3(0.36f, 0.22f, span + 0.18f), corniceMat, false);

            // Fascia sign band between the awning and the cornice
            Box(sf.transform, "Fascia", new Vector3(0.14f, 3.15f, 0f), new Vector3(0.14f, 0.26f, Mathf.Min(span * 0.9f, 7.2f)), corniceMat, false);

            // Recessed center doorway + warm transom light
            Box(sf.transform, "DoorFrame", new Vector3(0.04f, 1.32f, 0f), new Vector3(0.14f, 2.50f, 1.46f), darkFrame, false);
            Box(sf.transform, "DoorPanel", new Vector3(0.07f, 1.12f, 0f), new Vector3(0.08f, 2.08f, 1.10f), doorMat, false);
            Box(sf.transform, "DoorTransom", new Vector3(0.09f, 2.38f, 0f), new Vector3(0.06f, 0.24f, 1.08f), shopGlow, false);

            // Lit shop display windows flanking doorway
            float winOffset = Mathf.Min(2.15f, usableSpan * 0.30f);
            float winWidth = Mathf.Clamp(usableSpan * 0.25f, 1.0f, 1.95f);
            for (int side = -1; side <= 1; side += 2)
            {
                float wz = side * winOffset;
                Box(sf.transform, "WinFrame_" + side, new Vector3(0.05f, 1.56f, wz), new Vector3(0.16f, 1.80f, winWidth + 0.22f), darkFrame, false);
                Box(sf.transform, "WinGlass_" + side, new Vector3(0.09f, 1.56f, wz), new Vector3(0.08f, 1.48f, winWidth), shopGlow, false);
                Box(sf.transform, "WinSill_" + side, new Vector3(0.14f, 0.62f, wz), new Vector3(0.26f, 0.14f, winWidth + 0.30f), corniceMat, false);
            }

            // Striped cloth awning (5 alternating stripes)
            const int stripeCount = 5;
            float awningSpan = Mathf.Min(span * 0.84f, 6.4f);
            float stripeZ = awningSpan / stripeCount;
            float startZ = -awningSpan * 0.5f + stripeZ * 0.5f;
            for (int s = 0; s < stripeCount; s++)
            {
                Material sm = (s % 2 == 0) ? awningA : awningB;
                float sz = startZ + s * stripeZ;
                Box(sf.transform, "AwningTop_" + s, new Vector3(0.60f, 2.96f, sz), new Vector3(1.20f, 0.11f, stripeZ * 0.98f), sm, false);
                Box(sf.transform, "AwningDrop_" + s, new Vector3(1.16f, 2.76f, sz), new Vector3(0.08f, 0.32f, stripeZ * 0.98f), sm, false);
            }

            // Neon sign board above awning
            if (b.hasNeon)
            {
                float signLen = Mathf.Min(span * 0.58f, 4.2f);
                Box(sf.transform, "SignBack", new Vector3(0.10f, 3.40f, 0f), new Vector3(0.16f, 0.54f, signLen + 0.22f), darkFrame, false);
                Box(sf.transform, "SignNeon", new Vector3(0.20f, 3.40f, 0f), new Vector3(0.06f, 0.28f, signLen), neonMat, false);
            }

            // Wrought-iron second-floor balcony (Suburbia / Bayou lounges)
            if (withIronBalcony && b.stories >= 2)
            {
                float balSpan = Mathf.Min(span * 0.76f, 5.4f);
                Box(sf.transform, "BalDeck", new Vector3(0.56f, 4.08f, 0f), new Vector3(1.12f, 0.14f, balSpan), ironMat, false);
                Box(sf.transform, "BalRail", new Vector3(1.06f, 4.98f, 0f), new Vector3(0.08f, 0.08f, balSpan), ironMat, false);
                for (int post = -2; post <= 2; post++)
                {
                    Box(sf.transform, "BalPost_" + post, new Vector3(1.06f, 4.54f, post * (balSpan * 0.22f)), new Vector3(0.07f, 0.86f, 0.07f), ironMat, false);
                }
            }
        }

        // ------------------------------------------------------------------ Physical Level-Gated District Checkpoints

        private void BuildDistrictCheckpoints(Transform root, GeneratedCityLayout layout,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads,
            Material trimMat, Material ironMat, Material chromeMat, Material hazardMat)
        {
            for (int i = 0; i < layout.districts.Count; i++)
            {
                DistrictZoneSpec zone = layout.districts[i];
                if (zone.unlockLevel <= 1) continue;

                // Grand primary archway at the district's main entrance
                BuildSingleCheckpointGate(root, zone.unlockLevel, zone.name,
                    new Vector3(zone.gateX, 0f, zone.gateZ), zone.gateFacesZ, 9.6f, true,
                    trimMat, ironMat, chromeMat, hazardMat);

                // Secondary barricades on parallel side streets crossing the same boundary line
                if (zone.gateFacesZ)
                {
                    for (int r = 0; r < nsRoads.Count; r++)
                    {
                        if (nsRoads[r].gridIndex == 0) continue;
                        if (zone.unlockLevel == 2 && Mathf.Abs(nsRoads[r].centerCoord) >= layout.sizeSpec.lotSize * 2.5f) continue;
                        BuildSingleCheckpointGate(root, zone.unlockLevel, zone.name,
                            new Vector3(nsRoads[r].centerCoord, 0f, zone.gateZ), true, nsRoads[r].width + 1.0f, false,
                            trimMat, ironMat, chromeMat, hazardMat);
                    }
                }
                else
                {
                    for (int r = 0; r < ewRoads.Count; r++)
                    {
                        if (ewRoads[r].gridIndex == 0) continue;
                        BuildSingleCheckpointGate(root, zone.unlockLevel, zone.name,
                            new Vector3(zone.gateX, 0f, ewRoads[r].centerCoord), false, ewRoads[r].width + 1.0f, false,
                            trimMat, ironMat, chromeMat, hazardMat);
                    }
                }
            }
        }

        private void BuildSingleCheckpointGate(Transform root, int unlockLevel, string districtName,
            Vector3 localPos, bool facesZ, float spanWidth, bool isGrandArch,
            Material trimMat, Material ironMat, Material chromeMat, Material hazardMat)
        {
            GameObject gateGo = new GameObject("DistrictGate_Lv" + unlockLevel + (isGrandArch ? "_Main" : "_Side"));
            gateGo.transform.SetParent(root, false);
            gateGo.transform.localPosition = localPos;
            if (!facesZ) gateGo.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            DistrictGateVisual gate = new DistrictGateVisual
            {
                unlockLevel = unlockLevel,
                districtName = districtName,
                worldPos = root.TransformPoint(localPos)
            };

            float halfSpan = spanWidth * 0.5f;
            float archHeight = isGrandArch ? 6.2f : 4.6f;

            // Left & right checkpoint pillars
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * halfSpan;
                Box(gateGo.transform, "PillarBase_" + side, new Vector3(px, 0.55f, 0f), new Vector3(0.95f, 1.1f, 0.95f), trimMat, true);
                Box(gateGo.transform, "PillarShaft_" + side, new Vector3(px, archHeight * 0.5f, 0f), new Vector3(0.55f, archHeight, 0.55f), ironMat, false);

                GameObject lightStrip = Box(gateGo.transform, "StatusStrip_" + side,
                    new Vector3(px - side * 0.30f, archHeight * 0.52f, 0f),
                    new Vector3(0.10f, archHeight * 0.72f, 0.18f), _gateLockedGlowMat, false);
                Renderer sr = lightStrip.GetComponent<Renderer>();
                if (sr != null) gate.statusRenderers.Add(sr);
            }

            // Overhead archway header beam + glowing status bar
            Box(gateGo.transform, "HeaderBeam", new Vector3(0f, archHeight, 0f), new Vector3(spanWidth + 1.1f, 0.52f, 0.68f), ironMat, false);
            GameObject headerGlow = Box(gateGo.transform, "HeaderGlow", new Vector3(0f, archHeight + 0.42f, 0f), new Vector3(spanWidth - 0.6f, 0.24f, 0.76f), _gateLockedGlowMat, false);
            Renderer hr = headerGlow.GetComponent<Renderer>();
            if (hr != null) gate.statusRenderers.Add(hr);

            // 3D Signboard & TextMesh on the grand archway
            if (isGrandArch)
            {
                Box(gateGo.transform, "SignPlate", new Vector3(0f, archHeight + 1.05f, 0f), new Vector3(spanWidth - 0.8f, 1.25f, 0.34f), trimMat, false);
                Box(gateGo.transform, "SignTrim", new Vector3(0f, archHeight + 1.72f, 0f), new Vector3(spanWidth - 0.4f, 0.16f, 0.44f), chromeMat, false);

                GameObject txtGo = new GameObject("GateSignText");
                txtGo.transform.SetParent(gateGo.transform, false);
                txtGo.transform.localPosition = new Vector3(0f, archHeight + 1.08f, -0.22f);
                TextMesh tm = txtGo.AddComponent<TextMesh>();
                tm.alignment = TextAlignment.Center;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.characterSize = 0.12f;
                tm.fontSize = 36;
                tm.color = new Color(1f, 0.92f, 0.70f, 1f);
                gate.signText = tm;
            }

            // Movable Physical Barricade + Red Laser Beams (blocks road while locked)
            GameObject barrier = new GameObject("GateBarrier");
            barrier.transform.SetParent(gateGo.transform, false);
            barrier.transform.localPosition = Vector3.zero;
            gate.barrierRoot = barrier;

            Box(barrier.transform, "HazardBar", new Vector3(0f, 1.05f, 0f), new Vector3(spanWidth - 0.4f, 0.32f, 0.24f), hazardMat, false);
            for (int b = 0; b < 3; b++)
            {
                GameObject laser = Box(barrier.transform, "LaserBeam_" + b,
                    new Vector3(0f, 1.75f + b * 0.75f, 0f),
                    new Vector3(spanWidth - 0.5f, 0.11f, 0.11f), _gateLockedGlowMat, false);
                Renderer lr = laser.GetComponent<Renderer>();
                if (lr != null) gate.statusRenderers.Add(lr);
            }

            BoxCollider col = barrier.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.8f, 0f);
            col.size = new Vector3(spanWidth, 3.6f, 0.8f);
            gate.barrierCollider = col;

            _gates.Add(gate);
        }

        private void RefreshDistrictGates(bool force)
        {
            int effectiveLevel = _previewAllDistrictsUnlocked ? 99 : GetPlayerLevel();
            if (!force && effectiveLevel == _lastAppliedEffectiveLevel) return;
            _lastAppliedEffectiveLevel = effectiveLevel;

            for (int i = 0; i < _gates.Count; i++)
            {
                DistrictGateVisual g = _gates[i];
                bool unlocked = effectiveLevel >= g.unlockLevel;
                g.isUnlocked = unlocked;

                if (g.barrierRoot != null)
                {
                    g.barrierRoot.SetActive(!unlocked);
                }
                if (g.barrierCollider != null)
                {
                    g.barrierCollider.enabled = !unlocked;
                }

                Material statusMat = unlocked ? _gateUnlockedGlowMat : _gateLockedGlowMat;
                for (int r = 0; r < g.statusRenderers.Count; r++)
                {
                    if (g.statusRenderers[r] != null && statusMat != null)
                    {
                        g.statusRenderers[r].sharedMaterial = statusMat;
                    }
                }

                if (g.signText != null)
                {
                    g.signText.text = unlocked
                        ? (g.districtName + "\nOPEN")
                        : ("LOCKED · LV " + g.unlockLevel + "\n" + g.districtName);
                    g.signText.color = unlocked
                        ? new Color(0.55f, 1f, 0.68f, 1f)
                        : new Color(1f, 0.42f, 0.34f, 1f);
                }
            }
        }

        private void UpdateLockedGateProximityPrompt()
        {
            _lockedGatePrompt = "";
            Transform player = FindPlayerRoot();
            if (player == null) return;

            Vector3 pPos = player.position;
            float closestDist = 15.5f;
            for (int i = 0; i < _gates.Count; i++)
            {
                DistrictGateVisual g = _gates[i];
                if (g.isUnlocked) continue;
                float d = Vector3.Distance(pPos, g.worldPos);
                if (d < closestDist)
                {
                    closestDist = d;
                    _lockedGatePrompt = "LOCKED DISTRICT: " + g.districtName
                        + " — Reach Level " + g.unlockLevel + " to unlock!   [F8] Preview All Districts";
                }
            }
        }

        private static int GetPlayerLevel()
        {
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State != null && gm.State.player != null)
            {
                return Mathf.Max(1, gm.State.player.level);
            }
            return 1;
        }

        // ------------------------------------------------------------------ Living Street Props (Multi-Street)

        private static void BuildMultiStreetParkedCars(Transform root, GeneratedCityLayout layout, TownBiomeProfile p,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads,
            Material[] carBodyMats, Material taxiYellowMat, Material windshieldMat,
            Material tireMat, Material chromeMat, Material headlightMat, Material taillightMat, Material cabSignMat)
        {
            float halfW = layout.totalWidth * 0.5f;
            float halfD = layout.totalDepth * 0.5f;
            float plazaClear = layout.plazaHalfSize + 3.0f;
            int carIdx = 0;
            int maxCars = Mathf.Clamp(layout.sizeSpec.gridHalfExtent * 3 + 2, 16, 32);

            // Cars along North-South streets
            for (int r = 0; r < nsRoads.Count && carIdx < maxCars; r++)
            {
                RoadArterySpec road = nsRoads[r];
                float curbOff = road.width * 0.5f - 1.1f;
                for (float z = -halfD + 12f; z <= halfD - 12f && carIdx < maxCars; z += 19f)
                {
                    if (Mathf.Abs(road.centerCoord) < plazaClear && Mathf.Abs(z) < plazaClear) continue;
                    if (IsNearAnyRoad(z, ewRoads, 9.5f)) continue;
                    float side = (carIdx % 2 == 0) ? -1f : 1f;
                    SpawnCar(root, carIdx, new Vector3(road.centerCoord + side * curbOff, 0f, z), 0f,
                        layout.seed, p.useYellowCabs, carBodyMats, taxiYellowMat, windshieldMat, tireMat, chromeMat, headlightMat, taillightMat, cabSignMat);
                    carIdx++;
                }
            }

            // Cars along East-West avenues
            for (int r = 0; r < ewRoads.Count && carIdx < maxCars; r++)
            {
                RoadArterySpec road = ewRoads[r];
                float curbOff = road.width * 0.5f - 1.1f;
                for (float x = -halfW + 12f; x <= halfW - 12f && carIdx < maxCars; x += 21f)
                {
                    if (Mathf.Abs(x) < plazaClear && Mathf.Abs(road.centerCoord) < plazaClear) continue;
                    if (IsNearAnyRoad(x, nsRoads, 9.5f)) continue;
                    float side = (carIdx % 2 == 0) ? -1f : 1f;
                    SpawnCar(root, carIdx, new Vector3(x, 0f, road.centerCoord + side * curbOff), 90f,
                        layout.seed, p.useYellowCabs, carBodyMats, taxiYellowMat, windshieldMat, tireMat, chromeMat, headlightMat, taillightMat, cabSignMat);
                    carIdx++;
                }
            }
        }

        private static void SpawnCar(Transform root, int carIdx, Vector3 pos, float yawDeg, int seed, bool useYellowCabs,
            Material[] carBodyMats, Material taxiYellowMat, Material windshieldMat,
            Material tireMat, Material chromeMat, Material headlightMat, Material taillightMat, Material cabSignMat)
        {
            bool isCab = (useYellowCabs || (carIdx % 5 == 0)) && (carIdx % 3 != 2);
            Material bodyMat = isCab ? taxiYellowMat : carBodyMats[((carIdx + seed) & 0x7FFFFFFF) % carBodyMats.Length];

            GameObject car = new GameObject("ParkedCar_" + carIdx);
            car.transform.SetParent(root, false);
            car.transform.localPosition = pos;
            car.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            Box(car.transform, "Body", new Vector3(0f, 0.58f, 0f), new Vector3(1.64f, 0.60f, 3.80f), bodyMat, false);
            Box(car.transform, "Cabin", new Vector3(0f, 1.06f, -0.12f), new Vector3(1.42f, 0.50f, 1.92f), bodyMat, false);
            Box(car.transform, "Windshield", new Vector3(0f, 1.06f, -0.12f), new Vector3(1.46f, 0.38f, 1.98f), windshieldMat, false);
            Box(car.transform, "BumperF", new Vector3(0f, 0.36f, 1.95f), new Vector3(1.66f, 0.16f, 0.14f), chromeMat, false);
            Box(car.transform, "BumperR", new Vector3(0f, 0.36f, -1.95f), new Vector3(1.66f, 0.16f, 0.14f), chromeMat, false);

            for (int h = -1; h <= 1; h += 2)
            {
                Box(car.transform, "Headlight_" + h, new Vector3(h * 0.54f, 0.62f, 1.92f), new Vector3(0.26f, 0.15f, 0.06f), headlightMat, false);
                Box(car.transform, "Taillight_" + h, new Vector3(h * 0.54f, 0.62f, -1.92f), new Vector3(0.26f, 0.15f, 0.06f), taillightMat, false);
            }
            for (int wx = -1; wx <= 1; wx += 2)
            {
                for (int wz = -1; wz <= 1; wz += 2)
                {
                    Box(car.transform, "Wheel_" + wx + "_" + wz, new Vector3(wx * 0.78f, 0.30f, wz * 1.15f), new Vector3(0.22f, 0.54f, 0.54f), tireMat, false);
                }
            }
            if (isCab)
            {
                Box(car.transform, "TaxiSign", new Vector3(0f, 1.40f, -0.05f), new Vector3(0.52f, 0.18f, 0.24f), cabSignMat, false);
            }
        }

        private static void BuildMultiStreetTreesAndClutter(Transform root, GeneratedCityLayout layout,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads,
            Material barkMat, Material foliageMat, Material sandstoneMat,
            Material dumpsterMat, Material lidMat, Material trashCanMat, Material chromeMat)
        {
            float halfD = layout.totalDepth * 0.5f;
            float plazaClear = layout.plazaHalfSize + 2.5f;
            int idx = 0;

            for (int r = 0; r < nsRoads.Count; r++)
            {
                RoadArterySpec road = nsRoads[r];
                float curbX = road.width * 0.5f + 0.75f;
                for (float z = -halfD + 10f; z <= halfD - 10f && idx < 44; z += 14f)
                {
                    if (Mathf.Abs(road.centerCoord) < plazaClear && Mathf.Abs(z) < plazaClear) continue;
                    if (IsNearAnyRoad(z, ewRoads, 8.5f)) continue;

                    float side = (idx % 2 == 0) ? -1f : 1f;
                    float sx = road.centerCoord + side * curbX;

                    // Street tree in planter
                    Box(root, "Planter_" + idx, new Vector3(sx, 0.30f, z), new Vector3(1.1f, 0.42f, 1.1f), sandstoneMat, false);
                    BuildStreetTree(root, idx, new Vector3(sx, 0.48f, z), barkMat, foliageMat);

                    // Trash can on opposite curb
                    float ox = road.centerCoord - side * (road.width * 0.5f + 0.45f);
                    Cyl(root, "TrashCan_" + idx, new Vector3(ox, 0.52f, z), new Vector3(0.40f, 0.38f, 0.40f), trashCanMat);
                    Cyl(root, "TrashRim_" + idx, new Vector3(ox, 0.90f, z), new Vector3(0.44f, 0.04f, 0.44f), chromeMat);

                    // Alley dumpster every 3rd stop
                    if (idx % 3 == 0)
                    {
                        float dx = road.centerCoord - side * (road.width * 0.5f + 1.85f);
                        Box(root, "Dumpster_" + idx, new Vector3(dx, 0.62f, z + 3.2f), new Vector3(1.12f, 1.02f, 1.80f), dumpsterMat, false);
                        Box(root, "DumpsterLid_" + idx, new Vector3(dx, 1.16f, z + 3.2f), new Vector3(1.18f, 0.10f, 1.86f), lidMat, false);
                    }
                    idx++;
                }
            }
        }

        private static void BuildMultiStreetLamps(Transform root, GeneratedCityLayout layout, TownBiomeProfile p,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads,
            Material ironMat, Material chromeMat, Material lampBulbMat)
        {
            Material postMat = ironMat;
            int lampIdx = 0;
            int lightBudget = 12;

            // Place warm streetlamps at intersections first
            for (int n = 0; n < nsRoads.Count; n++)
            {
                for (int e = 0; e < ewRoads.Count; e++)
                {
                    if (nsRoads[n].gridIndex == 0 && ewRoads[e].gridIndex == 0) continue;
                    float lx = nsRoads[n].centerCoord - (nsRoads[n].width * 0.5f + 0.55f);
                    float lz = ewRoads[e].centerCoord + (ewRoads[e].width * 0.5f + 0.55f);
                    BuildSingleLamp(root, lampIdx, lx, lz, 1f, 0f, postMat, lampBulbMat, p.lampLightColor, lampIdx < lightBudget);
                    lampIdx++;
                }
            }

            // Plus warm streetlamps along Main Boulevard
            float halfD = layout.totalDepth * 0.5f;
            for (float z = -halfD + 12f; z <= halfD - 12f && lampIdx < 28; z += 22f)
            {
                if (IsNearAnyRoad(z, ewRoads, 8.0f)) continue;
                float side = (lampIdx % 2 == 0) ? -1f : 1f;
                BuildSingleLamp(root, lampIdx, side * 4.55f, z, -side, 0f, postMat, lampBulbMat, p.lampLightColor, lampIdx < lightBudget);
                lampIdx++;
            }

            // Plus emissive-only lamps along the primary East-West avenue (no extra Light components)
            float halfW = layout.totalWidth * 0.5f;
            for (int r = 0; r < ewRoads.Count; r++)
            {
                RoadArterySpec road = ewRoads[r];
                if (!road.isPrimary) continue;
                int placedHere = 0;
                for (float x = -halfW + 10f; x <= halfW - 10f && placedHere < 8; x += 22f)
                {
                    if (IsNearAnyRoad(x, nsRoads, 8.0f)) continue;
                    if (Mathf.Abs(x) < layout.plazaHalfSize + 4f && Mathf.Abs(road.centerCoord) < layout.plazaHalfSize + 4f) continue;
                    float side = (placedHere % 2 == 0) ? 1f : -1f;
                    BuildSingleLamp(root, lampIdx, x, road.centerCoord + side * (road.width * 0.5f + 0.55f), 0f, -side,
                        postMat, lampBulbMat, p.lampLightColor, false);
                    lampIdx++;
                    placedHere++;
                }
            }
        }

        private static void BuildSingleLamp(Transform root, int idx, float x, float z, float armDirX, float armDirZ,
            Material postMat, Material bulbMat, Color lightColor, bool addPointLight)
        {
            Cyl(root, "LampPost_" + idx, new Vector3(x, 2.65f, z), new Vector3(0.11f, 2.65f, 0.11f), postMat);
            Box(root, "LampArm_" + idx,
                new Vector3(x + armDirX * 0.45f, 5.20f, z + armDirZ * 0.45f),
                new Vector3(armDirZ != 0f ? 0.09f : 0.95f, 0.09f, armDirZ != 0f ? 0.95f : 0.09f), postMat, false);
            Sph(root, "LampBulb_" + idx, new Vector3(x + armDirX * 0.85f, 5.06f, z + armDirZ * 0.85f), new Vector3(0.34f, 0.26f, 0.34f), bulbMat);

            if (addPointLight)
            {
                GameObject lgo = new GameObject("CityLampLight_" + idx);
                lgo.transform.SetParent(root, false);
                lgo.transform.localPosition = new Vector3(x + armDirX * 0.85f, 4.80f, z + armDirZ * 0.85f);
                Light l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = lightColor;
                l.intensity = 2.4f;
                l.range = 16f;
                l.shadows = LightShadows.None;
            }
        }

        private static void BuildStreetTree(Transform root, int idx, Vector3 pos, Material barkMat, Material foliageMat)
        {
            GameObject go = new GameObject("StreetTree_" + idx);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            Cyl(go.transform, "Trunk", new Vector3(0f, 1.30f, 0f), new Vector3(0.24f, 1.30f, 0.24f), barkMat);
            Sph(go.transform, "Crown", new Vector3(0f, 3.00f, 0f), new Vector3(2.1f, 1.95f, 2.1f), foliageMat);
        }

        // ------------------------------------------------------------------ Civic Streetscape (sidewalk / curb lane props)

        private static void BuildStreetFurniture(Transform root, GeneratedCityLayout layout,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads,
            Material ironMat, Material chromeMat, Material darkFrameMat, Material trimMat,
            Material hydrantMat, Material accentMat)
        {
            float halfW = layout.totalWidth * 0.5f;
            float halfD = layout.totalDepth * 0.5f;
            float plazaClear = layout.plazaHalfSize + 3.0f;
            float propY = 0.10f;

            // Curb-lane props (hydrants, mailboxes, litter bins) along the primary N-S boulevard
            int idx = 0;
            for (int r = 0; r < nsRoads.Count; r++)
            {
                RoadArterySpec road = nsRoads[r];
                if (!road.isPrimary) continue;
                float curbX = road.width * 0.5f + 0.62f;
                for (float z = -halfD + 17f; z <= halfD - 17f && idx < 10; z += 28f)
                {
                    if (Mathf.Abs(road.centerCoord) < plazaClear && Mathf.Abs(z) < plazaClear) continue;
                    if (IsNearAnyRoad(z, ewRoads, 9.0f)) continue;
                    float side = (idx % 2 == 0) ? 1f : -1f;
                    Vector3 pos = new Vector3(road.centerCoord + side * curbX, propY, z);
                    if ((idx % 3) == 0) BuildHydrant(root, idx, pos, hydrantMat, chromeMat);
                    else if ((idx % 3) == 1) BuildMailbox(root, idx, pos, ironMat, accentMat);
                    else BuildLitterBin(root, idx, pos, darkFrameMat, chromeMat);
                    idx++;
                }
            }

            // Curb-lane props along the primary E-W avenue
            for (int r = 0; r < ewRoads.Count; r++)
            {
                RoadArterySpec road = ewRoads[r];
                if (!road.isPrimary) continue;
                float curbZ = road.width * 0.5f + 0.62f;
                for (float x = -halfW + 17f; x <= halfW - 17f && idx < 20; x += 28f)
                {
                    if (Mathf.Abs(x) < plazaClear && Mathf.Abs(road.centerCoord) < plazaClear) continue;
                    if (IsNearAnyRoad(x, nsRoads, 9.0f)) continue;
                    float side = (idx % 2 == 0) ? 1f : -1f;
                    Vector3 pos = new Vector3(x, propY, road.centerCoord + side * curbZ);
                    if ((idx % 3) == 0) BuildHydrant(root, idx, pos, hydrantMat, chromeMat);
                    else if ((idx % 3) == 1) BuildMailbox(root, idx, pos, ironMat, accentMat);
                    else BuildLitterBin(root, idx, pos, darkFrameMat, chromeMat);
                    idx++;
                }
            }

            // Bus-stop shelters on the sidewalk just outside the plaza rim (2 per primary avenue)
            float stopOut = layout.plazaHalfSize + 12f;
            for (int r = 0; r < nsRoads.Count; r++)
            {
                RoadArterySpec road = nsRoads[r];
                if (!road.isPrimary) continue;
                float off = road.width * 0.5f + 1.35f;
                BuildBusStop(root, 0, road.centerCoord + off, stopOut, 0f, ironMat, trimMat, darkFrameMat, accentMat);
                BuildBusStop(root, 1, road.centerCoord - off, -stopOut, 180f, ironMat, trimMat, darkFrameMat, accentMat);
            }
            for (int r = 0; r < ewRoads.Count; r++)
            {
                RoadArterySpec road = ewRoads[r];
                if (!road.isPrimary) continue;
                float off = road.width * 0.5f + 1.35f;
                BuildBusStop(root, 2, stopOut, road.centerCoord + off, -90f, ironMat, trimMat, darkFrameMat, accentMat);
                BuildBusStop(root, 3, -stopOut, road.centerCoord - off, 90f, ironMat, trimMat, darkFrameMat, accentMat);
            }

            // Street-name signs (TextMesh) on the free corner of primary intersections
            int signIdx = 0;
            for (int n = 0; n < nsRoads.Count && signIdx < 12; n++)
            {
                for (int e = 0; e < ewRoads.Count && signIdx < 12; e++)
                {
                    if (!nsRoads[n].isPrimary && !ewRoads[e].isPrimary) continue;
                    if (nsRoads[n].gridIndex == 0 && ewRoads[e].gridIndex == 0) continue;
                    float sx = nsRoads[n].centerCoord + nsRoads[n].width * 0.5f + 0.75f;
                    float sz = ewRoads[e].centerCoord - (ewRoads[e].width * 0.5f + 0.75f);
                    if (Mathf.Abs(sx) < layout.plazaHalfSize + 1.5f && Mathf.Abs(sz) < layout.plazaHalfSize + 1.5f) continue;
                    BuildStreetSign(root, signIdx, sx, sz, nsRoads[n].roadName, ewRoads[e].roadName, ironMat, trimMat);
                    signIdx++;
                }
            }
        }

        private static void BuildHydrant(Transform root, int idx, Vector3 pos, Material bodyMat, Material capMat)
        {
            Cyl(root, "Hydrant_" + idx, new Vector3(pos.x, pos.y + 0.24f, pos.z), new Vector3(0.30f, 0.24f, 0.30f), bodyMat);
            Cyl(root, "HydrantCap_" + idx, new Vector3(pos.x, pos.y + 0.51f, pos.z), new Vector3(0.22f, 0.07f, 0.22f), capMat);
            Box(root, "HydrantArms_" + idx, new Vector3(pos.x, pos.y + 0.36f, pos.z), new Vector3(0.52f, 0.10f, 0.14f), bodyMat, false);
        }

        private static void BuildMailbox(Transform root, int idx, Vector3 pos, Material postMat, Material boxMat)
        {
            Box(root, "MailboxPost_" + idx, new Vector3(pos.x, pos.y + 0.45f, pos.z), new Vector3(0.10f, 0.90f, 0.10f), postMat, false);
            Box(root, "MailboxBody_" + idx, new Vector3(pos.x, pos.y + 1.06f, pos.z), new Vector3(0.50f, 0.34f, 0.40f), boxMat, false);
            Box(root, "MailboxTop_" + idx, new Vector3(pos.x, pos.y + 1.27f, pos.z), new Vector3(0.54f, 0.09f, 0.44f), postMat, false);
        }

        private static void BuildLitterBin(Transform root, int idx, Vector3 pos, Material bodyMat, Material rimMat)
        {
            Cyl(root, "LitterBin_" + idx, new Vector3(pos.x, pos.y + 0.42f, pos.z), new Vector3(0.46f, 0.42f, 0.46f), bodyMat);
            Cyl(root, "LitterBinRim_" + idx, new Vector3(pos.x, pos.y + 0.86f, pos.z), new Vector3(0.50f, 0.04f, 0.50f), rimMat);
        }

        private static void BuildBusStop(Transform root, int idx, float x, float z, float yawDeg,
            Material postMat, Material roofMat, Material frameMat, Material signMat)
        {
            GameObject go = new GameObject("BusStop_" + idx);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(x, 0.10f, z);
            go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            // local +X is the shelter back (away from the road); the open front faces the curb
            Box(go.transform, "StopPole", new Vector3(0f, 1.45f, 1.55f), new Vector3(0.09f, 2.9f, 0.09f), postMat, false);
            Box(go.transform, "StopSign", new Vector3(0f, 2.80f, 1.55f), new Vector3(0.06f, 0.44f, 0.62f), signMat, false);
            Box(go.transform, "ShelterRoof", new Vector3(0.10f, 2.42f, 0f), new Vector3(1.50f, 0.10f, 2.8f), roofMat, false);
            Box(go.transform, "ShelterBack", new Vector3(0.70f, 1.30f, 0f), new Vector3(0.08f, 2.05f, 2.6f), frameMat, false);
            Box(go.transform, "ShelterPostA", new Vector3(0.70f, 1.22f, -1.26f), new Vector3(0.10f, 2.44f, 0.10f), postMat, false);
            Box(go.transform, "ShelterPostB", new Vector3(0.70f, 1.22f, 1.26f), new Vector3(0.10f, 2.44f, 0.10f), postMat, false);
            Box(go.transform, "ShelterBench", new Vector3(0.38f, 0.52f, 0f), new Vector3(0.44f, 0.10f, 2.0f), roofMat, false);
        }

        private static void BuildStreetSign(Transform root, int idx, float x, float z, string nsName, string ewName,
            Material postMat, Material plateMat)
        {
            GameObject go = new GameObject("StreetSign_" + idx);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(x, 0.10f, z);
            Cyl(go.transform, "Post", new Vector3(0f, 1.55f, 0f), new Vector3(0.09f, 1.55f, 0.09f), postMat);
            BuildSignBlade(go.transform, "BladeEW", new Vector3(0.34f, 3.02f, 0f), 0f, 1.5f, ewName, plateMat);
            BuildSignBlade(go.transform, "BladeNS", new Vector3(0f, 2.72f, 0.34f), 90f, 1.5f, nsName, plateMat);
        }

        private static void BuildSignBlade(Transform parent, string name, Vector3 lp, float yaw, float len, string text, Material plateMat)
        {
            GameObject blade = new GameObject(name);
            blade.transform.SetParent(parent, false);
            blade.transform.localPosition = lp;
            blade.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Box(blade.transform, "Plate", Vector3.zero, new Vector3(len, 0.26f, 0.05f), plateMat, false);
            if (string.IsNullOrEmpty(text)) return;
            GameObject t = new GameObject(name + "_Text");
            t.transform.SetParent(blade.transform, false);
            t.transform.localPosition = new Vector3(0f, 0f, -0.04f);
            TextMesh tm = t.AddComponent<TextMesh>();
            tm.text = text;
            tm.alignment = TextAlignment.Center;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.characterSize = 0.04f;
            tm.fontSize = 40;
            tm.color = new Color(0.12f, 0.14f, 0.18f, 1f);
        }

        // ------------------------------------------------------------------ Playable Hubs in Plaza & Every District

        private void BuildPlayableDistrictHubs(Transform root, GeneratedCityLayout layout, TownBiomeProfile p,
            Material bodyMat, Material topMat, Material storeGlow, Material benchGlow, Material launderGlow)
        {
            string cityProduct = ProductForCity(layout.cityId);

            // Central Town Square Plaza Hub (all 3 stations right by the fountain!)
            BuildStoreStation(root, "Plaza_Store", new Vector3(-5.8f, 0.11f, -3.5f),
                p.displayName + " Plaza Supply & Fence", cityProduct, layout.cityId + "_plaza", bodyMat, topMat, storeGlow);
            BuildBenchStation(root, "Plaza_Bench", new Vector3(5.8f, 0.11f, -3.5f),
                p.displayName + " Plaza Process Bench", cityProduct, bodyMat, topMat, benchGlow);
            BuildLaunderStation(root, "Plaza_Launder", new Vector3(0f, 0.11f, -8.8f),
                p.displayName + " Town Square Wash", layout.cityId + "_plaza_wash", 18, 12, 600, 1, bodyMat, topMat, launderGlow);

            // Dedicated playable hub (Store + Bench + Launder) in each of the 5 districts
            string[] districtProducts = { cityProduct, "pods", "packs", "herb", "blocks" };
            int[] washCaps = { 500, 900, 1400, 2000, 3500 };

            for (int i = 0; i < layout.districts.Count; i++)
            {
                DistrictZoneSpec z = layout.districts[i];
                string prod = districtProducts[i % districtProducts.Length];
                string siteId = layout.cityId + "_" + z.id;
                bool onNSRoad = (z.unlockLevel == 1 || z.unlockLevel == 2 || z.unlockLevel == 5);

                Vector3 storePos, benchPos, launderPos;
                if (onNSRoad)
                {
                    storePos = new Vector3(-5.2f, 0.12f, z.centerZ - 2.2f);
                    benchPos = new Vector3(5.2f, 0.12f, z.centerZ - 2.2f);
                    launderPos = new Vector3(-5.2f, 0.12f, z.centerZ + 2.2f);
                }
                else
                {
                    storePos = new Vector3(z.centerX - 2.2f, 0.12f, 5.2f);
                    benchPos = new Vector3(z.centerX + 2.2f, 0.12f, 5.2f);
                    launderPos = new Vector3(z.centerX, 0.12f, -5.2f);
                }

                BuildStoreStation(root, "Hub_D" + z.unlockLevel + "_Store", storePos,
                    z.name + " Supply & Fence", prod, siteId, bodyMat, topMat, storeGlow);
                BuildBenchStation(root, "Hub_D" + z.unlockLevel + "_Bench", benchPos,
                    z.name + " Process Bench", prod, bodyMat, topMat, benchGlow);
                BuildLaunderStation(root, "Hub_D" + z.unlockLevel + "_Launder", launderPos,
                    z.name + " Cash Wash", siteId + "_wash", 20 - i * 2, 12 - i, washCaps[i % washCaps.Length], 1, bodyMat, topMat, launderGlow);
            }
        }

        private void BuildStoreStation(Transform root, string name, Vector3 localPos, string title, string productId, string siteId,
            Material body, Material top, Material glow)
        {
            GameObject go = BuildStationShell(root, name, localPos, body, top, glow);
            SchemeStoreCounterInteractable s = go.AddComponent<SchemeStoreCounterInteractable>();
            s.Configure(title, productId, siteId);
        }

        private void BuildBenchStation(Transform root, string name, Vector3 localPos, string title, string productId,
            Material body, Material top, Material glow)
        {
            GameObject go = BuildStationShell(root, name, localPos, body, top, glow);
            SchemeProcessBenchInteractable b = go.AddComponent<SchemeProcessBenchInteractable>();
            b.Configure(title, productId);
        }

        private void BuildLaunderStation(Transform root, string name, Vector3 localPos, string title, string siteId,
            int baseFee, int ownedFee, int maxPerWash, int heatPerWash, Material body, Material top, Material glow)
        {
            GameObject go = BuildStationShell(root, name, localPos, body, top, glow);
            MoneyLaunderInteractable m = go.AddComponent<MoneyLaunderInteractable>();
            m.Configure(title, siteId, baseFee, ownedFee, maxPerWash, heatPerWash);
        }

        private static GameObject BuildStationShell(Transform root, string name, Vector3 localPos, Material body, Material top, Material glow)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = localPos;
            go.layer = 8;

            Box(go.transform, "Base", new Vector3(0f, 0.48f, 0f), new Vector3(1.25f, 0.96f, 0.68f), body, false);
            Box(go.transform, "Top", new Vector3(0f, 0.98f, 0f), new Vector3(1.34f, 0.06f, 0.74f), top, false);
            Box(go.transform, "Glow", new Vector3(0f, 1.18f, 0f), new Vector3(0.58f, 0.30f, 0.28f), glow, false);

            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.6f, 0f);
            col.size = new Vector3(1.35f, 1.25f, 0.85f);
            return go;
        }

        // ------------------------------------------------------------------ Town Biome Profiles

        private static TownSurface FacadeSurfaceFor(TownBiome biome)
        {
            switch (biome)
            {
                case TownBiome.RedMesa: return TownSurface.Stucco;
                case TownBiome.Millport: return TownSurface.Brick;
                case TownBiome.StJude: return TownSurface.Siding;
                case TownBiome.Timberline: return TownSurface.Wood;
                case TownBiome.CedarCrest: return TownSurface.Stone;
                case TownBiome.Caldera: return TownSurface.Brick;
                default: return TownSurface.Brick;
            }
        }

        private static TownSurface FringeSurfaceFor(TownBiome biome)
        {
            return (biome == TownBiome.RedMesa || biome == TownBiome.Caldera) ? TownSurface.Dirt : TownSurface.Grass;
        }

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
                    fringeColor = new Color(0.20f, 0.30f, 0.26f),
                    asphaltColor = new Color(0.11f, 0.12f, 0.14f),
                    sidewalkColor = new Color(0.34f, 0.36f, 0.38f),
                    curbColor = new Color(0.44f, 0.46f, 0.48f),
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
                    fringeColor = new Color(0.18f, 0.26f, 0.18f),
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
                    lampLightColor = new Color(1.0f, 0.78f, 0.40f, 1f)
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
                    lampLightColor = new Color(1.0f, 0.80f, 0.46f, 1f)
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
                    lampLightColor = new Color(1.0f, 0.54f, 0.22f, 1f)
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
                fringeColor = new Color(0.14f, 0.16f, 0.20f),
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
                useYellowCabs = true
            };
        }

        // ------------------------------------------------------------------ Helpers & HUD

        private static bool IsNearAnyRoad(float coord, List<RoadArterySpec> roads, float tolerance)
        {
            for (int i = 0; i < roads.Count; i++)
            {
                if (Mathf.Abs(coord - roads[i].centerCoord) <= tolerance) return true;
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
            if (!string.IsNullOrEmpty(_hudInfo))
            {
                float w = Mathf.Min(920f, Screen.width - 40f);
                Rect r = new Rect((Screen.width - w) * 0.5f, 148f, w, 32f);
                GUI.color = new Color(0.06f, 0.06f, 0.08f, 0.90f);
                GUI.Box(r, "");
                GUI.color = new Color(0.45f, 0.92f, 1f, 1f);
                GUI.Label(new Rect(r.x + 12f, r.y + 6f, r.width - 24f, 22f), _hudInfo);
                GUI.color = Color.white;
            }

            if (!string.IsNullOrEmpty(_lockedGatePrompt))
            {
                float w = Mathf.Min(780f, Screen.width - 40f);
                Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.24f, w, 38f);
                GUI.color = new Color(0.18f, 0.04f, 0.04f, 0.92f);
                GUI.Box(r, "");
                GUI.color = new Color(1f, 0.42f, 0.30f, 1f);
                GUI.Label(new Rect(r.x + 14f, r.y + 9f, r.width - 28f, 24f), _lockedGatePrompt);
                GUI.color = Color.white;
            }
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
