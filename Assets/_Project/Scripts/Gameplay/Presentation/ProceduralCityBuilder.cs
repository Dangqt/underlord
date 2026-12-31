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
    /// Constructs a calm, clean, high-poly multi-street, multi-district procedural town (round 3
    /// "clean look, simplified colours, no flashing lights, high-poly models" -
    /// docs/team/town-clean-highpoly-blueprint.md):
    ///   - Multi-street asphalt grid (East-West avenues + North-South cross streets)
    ///   - Raised concrete block sidewalks, 4-way zebra crosswalks &amp; ONE steady signal mast per junction
    ///   - Central Town Square Plaza with a smooth stone fountain &amp; benches (2 steady plaza lamps)
    ///   - West Waterfront Harbor Edge with calm water, timber piers, muted containers &amp; cranes
    ///   - 5 distinct level-gated districts with tailored architecture &amp; physical checkpoint gates
    ///   - Playable Supply Store, Process Bench &amp; Money Laundering Station in the plaza and every district
    ///
    /// Round-3 rules honoured here:
    ///   - Muted palette only (blueprint §2): walls from warm brick #A9563F / #9A4E3B, cream #E4D8BE,
    ///     stone #CFC4B0, sage #9DAE94, slate blue #8FA3B0, sand #D8C49E; trim #EDE8DC; roofs charcoal
    ///     #3A3D42 / dark brown #4E3F33; glass #263544; ONE muted accent per city (profile accent);
    ///     shop display glow uniform soft warm #F0C878; every emissive is steady (no pulsing / blinking).
    ///   - Upper-floor windows are uniform dark glass with off-white frames (no random lit checkerboard).
    ///   - F1 town LOD (docs/team/f1-lod-and-sweep.md §L1): every district building is a "BldgGroup_&lt;idx&gt;" child
    ///     group carrying ONE LODGroup (detail parts 0.14, essentials in no level so always drawn); trees
    ///     "StreetTree_&lt;idx&gt;" LOD0 0.10 (trunk + crown lobes) -> LOD1 0.025 (low trunk + one low crown bbox
    ///     proxy) -> culled; parked cars "ParkedCar_&lt;idx&gt;" ONE 0.10 level over the small detail parts (body +
    ///     wheels stay drawn); lamps / hydrants / mailboxes / litter bins / bus stops / street signs / traffic
    ///     gantries / plaza benches get a single 0.05 level over all their renderers; this file's landmark group
    ///     roots (welcome arch, harbor piers + gantry cranes, station shells) keep essentials drawn with details
    ///     and tiny parts culled at 0.14. No Light / Update / Random / material or collider change.
    ///   - Every mesh comes from TownMeshKit (BeveledBox, SmoothCylinder, TaperedCylinder, SmoothSphere,
    ///     CurvedAwning, CarShell) through TownMeshKit.MeshObject - no GameObject.CreatePrimitive.
    ///   - Declutter hard caps: parked cars &lt;= 16, trees &lt;= 26 (street + plaza + yard), bus shelters &lt;= 2,
    ///     street-name signs &lt;= 6, hydrants &lt;= 8, mailboxes &lt;= 4, bins &lt;= 8, plaza lamps 2.
    ///   - Parked cars: CarShell + four muted paints only; trees: tapered smooth trunk + 2-3 smooth crown lobes;
    ///     lamps: smooth pole + beveled arm + steady warm Glow globe; signals: smooth pole + beveled arm/head,
    ///     steady lenses (one green axis / one red axis, amber dark).
    ///
    /// Public API / hooks kept: Instance, IsInProceduralCity, ActiveCityId, ActiveLayout,
    /// PreviewAllDistrictsUnlocked, ProceduralOrigin (0,0,400), BuildAndTeleport(cityId, unlockLevel),
    /// ClearProceduralCity, district gate lock logic, TeleportPlayer, playable station interactions
    /// (SchemeStoreCounterInteractable / SchemeProcessBenchInteractable / MoneyLaunderInteractable), spawnX/Z.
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
            public Color accent;
            public Color fringeColor;
            public Color corniceColor;
            public Color lampColor;
        }

        /// <summary>All runtime materials for one built city (owned list destroyed in ClearProceduralCity).</summary>
        private sealed class TownMats
        {
            public Material[] facades;
            public Material motelStucco, downtownBrick, warehouseSteel, warehouseBrick, suburbiaSidingA, suburbiaSidingB;
            public Material roofShingle, roofBrown, lawnGreen, skyscraperGlass, foundryDark;
            public Material fringe, asphalt, sidewalk, curb, plazaStone, trim, cornice, darkFrame, doorWood, iron, chrome;
            public Material awningA, awningB, glass, warmLight, tailLight, mutedRed;
            public Material laneYellow, crosswalkWhite;
            public Material water, fountainWater, dockTimber, crane, containerRed, containerBlue, containerTeal, containerAmber;
            public Material trashCan, tire, bark, foliageA, foliageB, sandstone, siloSteel;
            public Material[] carBody;
            public Material[][] carMats;
            public Material shopGlow, lampGlow, trafficRedOn, trafficGreenOn;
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

        // Round-3 muted car paints only: white, silver, slate blue, dark red (blueprint §2).
        private static readonly Color[] MutedCarColors =
        {
            Hex(0xE6E4DE), // white
            Hex(0xB8BCC0), // silver
            Hex(0x3F5670), // slate blue
            Hex(0x7A3B36)  // dark red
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

        private TownMats BuildMaterials(GeneratedCityLayout layout, TownBiomeProfile p, Shader lit, Shader glow)
        {
            TownMats m = new TownMats();

            // Walls (blueprint §2): max 2 wall tones per building, surfaces from TownTextureLibrary.
            TownSurface facadeSurf = FacadeSurfaceFor(p.biome);
            float facadeTiling = facadeSurf == TownSurface.Stucco ? 1.5f : (facadeSurf == TownSurface.Stone ? 2.0f : 2.4f);
            m.facades = new Material[p.facadeColors.Length];
            for (int i = 0; i < p.facadeColors.Length; i++)
            {
                m.facades[i] = MakeLit(lit, p.facadeColors[i], 0.08f, 0.34f);
                TownTextureLibrary.Apply(m.facades[i], facadeSurf, facadeTiling);
            }

            // District architectural materials - muted palette only.
            m.motelStucco = MakeLit(lit, Hex(0xE4D8BE), 0.04f, 0.24f);      // cream
            TownTextureLibrary.Apply(m.motelStucco, TownSurface.Stucco, 1.5f);
            m.downtownBrick = MakeLit(lit, Hex(0xA9563F), 0.06f, 0.28f);    // warm brick
            TownTextureLibrary.Apply(m.downtownBrick, TownSurface.Brick, 2.5f);
            m.warehouseSteel = MakeLit(lit, Hex(0x7C8892), 0.45f, 0.36f);   // muted steel
            TownTextureLibrary.Apply(m.warehouseSteel, TownSurface.Corrugated, 3.0f);
            m.warehouseBrick = MakeLit(lit, Hex(0x9A4E3B), 0.14f, 0.28f);   // brick alt
            TownTextureLibrary.Apply(m.warehouseBrick, TownSurface.Brick, 2.5f);
            m.suburbiaSidingA = MakeLit(lit, Hex(0x9DAE94), 0.04f, 0.26f);  // sage
            TownTextureLibrary.Apply(m.suburbiaSidingA, TownSurface.Siding, 2.5f);
            m.suburbiaSidingB = MakeLit(lit, Hex(0xE4D8BE), 0.04f, 0.26f);  // cream
            TownTextureLibrary.Apply(m.suburbiaSidingB, TownSurface.Siding, 2.5f);
            m.roofShingle = MakeLit(lit, Hex(0x3A3D42), 0.05f, 0.25f);      // charcoal roof
            TownTextureLibrary.Apply(m.roofShingle, TownSurface.Shingle, 2.5f);
            m.roofBrown = MakeLit(lit, Hex(0x4E3F33), 0.05f, 0.25f);        // dark brown roof
            TownTextureLibrary.Apply(m.roofBrown, TownSurface.Shingle, 2.5f);
            m.lawnGreen = MakeLit(lit, Hex(0x5E8C4A), 0.02f, 0.18f);        // single calm grass
            TownTextureLibrary.Apply(m.lawnGreen, TownSurface.Grass, 2.5f);
            m.skyscraperGlass = MakeLit(lit, Hex(0x465A6C), 0.25f, 0.55f);  // muted tower glazing
            m.foundryDark = MakeLit(lit, Hex(0x5B5F63), 0.45f, 0.38f);
            TownTextureLibrary.Apply(m.foundryDark, TownSurface.Corrugated, 2.5f);

            // Ground, paving and harbor surfaces.
            m.fringe = MakeLit(lit, p.fringeColor, 0.04f, 0.18f);
            TownTextureLibrary.Apply(m.fringe, FringeSurfaceFor(p.biome), Mathf.Clamp((layout.totalWidth + 120f) / 11f, 8f, 48f));
            m.asphalt = MakeLit(lit, Hex(0x3B3E43), 0.02f, 0.24f);          // asphalt #3B3E43
            TownTextureLibrary.Apply(m.asphalt, TownSurface.Asphalt, Mathf.Clamp((layout.totalWidth + 16f) / 9f, 6f, 40f));
            m.sidewalk = MakeLit(lit, Hex(0xB8B3A7), 0.02f, 0.22f);         // sidewalk #B8B3A7
            TownTextureLibrary.Apply(m.sidewalk, TownSurface.Sidewalk, Mathf.Clamp(layout.sizeSpec.lotSize / 2.75f, 2f, 5f));
            m.curb = MakeLit(lit, Hex(0xA19C91), 0.04f, 0.26f);
            m.plazaStone = MakeLit(lit, Hex(0xCFC9BC), 0.06f, 0.34f);       // concrete/plaza #CFC9BC
            TownTextureLibrary.Apply(m.plazaStone, TownSurface.Concrete, Mathf.Clamp(layout.plazaHalfSize * 1.95f / 4.5f, 2f, 10f));
            m.trim = MakeLit(lit, Hex(0xEDE8DC), 0.02f, 0.28f);             // trim #EDE8DC
            m.cornice = MakeLit(lit, Hex(0xDDD5C3), 0.06f, 0.30f);          // soft off-white cornice
            m.darkFrame = MakeLit(lit, Hex(0x2B2E33), 0.25f, 0.34f);        // charcoal metal
            m.doorWood = MakeLit(lit, Hex(0x5A4334), 0.05f, 0.28f);
            TownTextureLibrary.Apply(m.doorWood, TownSurface.Wood, 1.0f);
            m.iron = MakeLit(lit, Hex(0x2C2F33), 0.35f, 0.45f);
            m.chrome = MakeLit(lit, Hex(0xA7ADB2), 0.55f, 0.55f);
            m.awningA = MakeLit(lit, p.accent, 0.04f, 0.24f);               // ONE muted accent per city
            m.awningB = MakeLit(lit, Hex(0xEDE8DC), 0.04f, 0.24f);          // cream companion
            m.glass = MakeLit(lit, Hex(0x263544), 0.25f, 0.90f);            // dark blue-grey glass #263544
            m.warmLight = MakeLit(lit, Hex(0xE8E0C8), 0.10f, 0.60f);        // unlit warm headlight
            m.tailLight = MakeLit(lit, Hex(0x8C3B33), 0.10f, 0.55f);        // unlit muted red taillight
            m.mutedRed = MakeLit(lit, Hex(0xA6503F), 0.15f, 0.40f);
            m.laneYellow = MakeLit(lit, Hex(0xC9A23A), 0.0f, 0.25f);        // muted yellow centre line
            m.crosswalkWhite = MakeLit(lit, Hex(0xE6E4DE), 0.0f, 0.22f);

            // Harbor waterfront materials (calm, muted).
            m.water = MakeLit(lit, Hex(0x2B4250), 0.20f, 0.90f);
            m.fountainWater = MakeLit(lit, Hex(0x4F7F8C), 0.10f, 0.88f);
            m.dockTimber = MakeLit(lit, Hex(0x6B4A2E), 0.02f, 0.20f);
            TownTextureLibrary.Apply(m.dockTimber, TownSurface.Wood, 2.0f);
            m.crane = MakeLit(lit, Hex(0x8A5A3F), 0.40f, 0.42f);            // muted rust
            m.containerRed = MakeLit(lit, Hex(0xA6503F), 0.30f, 0.40f);
            TownTextureLibrary.Apply(m.containerRed, TownSurface.Corrugated, 2.0f);
            m.containerBlue = MakeLit(lit, Hex(0x2E4A6B), 0.30f, 0.40f);
            TownTextureLibrary.Apply(m.containerBlue, TownSurface.Corrugated, 2.0f);
            m.containerTeal = MakeLit(lit, Hex(0x44586A), 0.30f, 0.40f);
            TownTextureLibrary.Apply(m.containerTeal, TownSurface.Corrugated, 2.0f);
            m.containerAmber = MakeLit(lit, Hex(0x5E7355), 0.30f, 0.40f);
            TownTextureLibrary.Apply(m.containerAmber, TownSurface.Corrugated, 2.0f);

            // Prop & nature materials.
            m.trashCan = MakeLit(lit, Hex(0x2F3A33), 0.25f, 0.40f);
            m.tire = MakeLit(lit, Hex(0x141518), 0.0f, 0.15f);
            m.bark = MakeLit(lit, Hex(0x4A3524), 0.02f, 0.16f);
            TownTextureLibrary.Apply(m.bark, TownSurface.Dirt, 1.5f);
            m.foliageA = MakeLit(lit, Hex(0x4B7A43), 0.02f, 0.22f);         // tree green A
            TownTextureLibrary.Apply(m.foliageA, TownSurface.Grass, 2.0f);
            m.foliageB = MakeLit(lit, Hex(0x5B8A4A), 0.02f, 0.22f);         // tree green B
            TownTextureLibrary.Apply(m.foliageB, TownSurface.Grass, 2.0f);
            m.sandstone = MakeLit(lit, Hex(0xCFC4B0), 0.04f, 0.24f);        // stone
            TownTextureLibrary.Apply(m.sandstone, TownSurface.Stone, 1.5f);
            m.siloSteel = MakeLit(lit, Hex(0x7C8892), 0.50f, 0.42f);
            TownTextureLibrary.Apply(m.siloSteel, TownSurface.Corrugated, 2.0f);

            // Four muted car paints only (white, silver, slate blue, dark red) + shared dark glass.
            m.carBody = new Material[4];
            for (int i = 0; i < 4; i++) m.carBody[i] = MakeLit(lit, MutedCarColors[i], 0.30f, 0.70f);
            m.carMats = new Material[4][];
            for (int i = 0; i < 4; i++) m.carMats[i] = new Material[] { m.carBody[i], m.glass };

            // Steady emissive materials only (never pulsed / blinked). Shop display glow = soft warm #F0C878.
            Color warmBase = Hex(0xF0C878);
            Color warmEmission = new Color(1.70f, 1.45f, 0.95f, 1f);
            m.shopGlow = MakeGlow(glow, warmBase, warmEmission);
            m.lampGlow = MakeGlow(glow, p.lampColor, new Color(1.65f, 1.40f, 0.95f, 1f));
            m.trafficRedOn = MakeGlow(glow, new Color(0.95f, 0.22f, 0.16f, 1f), new Color(1.50f, 1.35f, 1.35f, 1f));
            m.trafficGreenOn = MakeGlow(glow, new Color(0.28f, 0.80f, 0.40f, 1f), new Color(1.40f, 1.50f, 1.40f, 1f));

            _gateLockedGlowMat = MakeGlow(glow, new Color(0.80f, 0.30f, 0.22f, 1f), new Color(1.60f, 1.35f, 1.35f, 1f));
            _gateUnlockedGlowMat = MakeGlow(glow, new Color(0.42f, 0.68f, 0.46f, 1f), new Color(1.35f, 1.50f, 1.35f, 1f));

            return m;
        }

        private void BuildGeometry(GeneratedCityLayout layout, Transform root)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader glow = Shader.Find("Underlord/EmissiveGlow");
            if (glow == null) glow = lit;

            TownBiomeProfile p = ProfileForCity(layout.cityId);
            TownMats m = BuildMaterials(layout, p, lit, glow);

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

            // 1. Biome Ground Fringe (shifted east so west waterfront is open ocean) + Full Asphalt Bed
            GameObject fringe = Box(root, "Biome_Fringe", new Vector3(38f, -0.38f, 0f),
                new Vector3(layout.totalWidth + 76f, 0.42f, layout.totalDepth + 120f), m.fringe, true);
            if (fringe != null) fringe.layer = 0;

            GameObject ground = Box(root, "Asphalt_Ground", new Vector3(0f, -0.25f, 0f),
                new Vector3(layout.totalWidth + 16f, 0.50f, layout.totalDepth + 16f), m.asphalt, true);
            if (ground != null) ground.layer = 0;

            // 2. Raised Concrete Sidewalks around Every City Block Island
            BuildBlockSidewalks(root, layout, nsRoads, ewRoads, m.sidewalk, m.curb);

            // 3. Multi-Street Dashed Yellow Centerlines on EVERY Avenue & Cross-Street
            BuildMultiStreetMarkings(root, layout, nsRoads, ewRoads, m.laneYellow);

            // 4. 4-Way Intersections with Zebra Crosswalks & ONE steady traffic-signal mast per junction
            BuildIntersectionsAndTrafficLights(root, nsRoads, ewRoads, m.crosswalkWhite, m.iron, m.darkFrame, m.trafficRedOn, m.trafficGreenOn);

            // 5. Central Town Square Plaza with smooth stone fountain, benches, 2 lamps & welcome arch
            int treeCount = 0;
            BuildCentralTownSquare(root, layout, p, m, ref treeCount);

            // 6. West Waterfront Harbor Edge (water plane, timber piers, containers, gantry cranes)
            BuildWestWaterfrontHarbor(root, layout, m);

            // 7. Distinct District Architecture for All F1-Generated Buildings (beveled high-poly grammar,
            //    detailBudget bounds windows / roof units across the whole city).
            int detailBudget = 3400;
            for (int i = 0; i < layout.buildings.Count; i++)
            {
                CityBuildingSpec b = layout.buildings[i];
                BuildDistrictBuilding(root, i, b, layout, p, nsRoads, ewRoads, m, ref detailBudget, ref treeCount);
            }

            // 8. Physical Level-Gated District Checkpoints (Districts 2..5)
            BuildDistrictCheckpoints(root, layout, nsRoads, ewRoads, m);

            // 9. Decluttered living street props (cars <= 16, trees <= 26, lamps steady warm)
            BuildMultiStreetParkedCars(root, layout, nsRoads, ewRoads, m);
            BuildMultiStreetTrees(root, layout, nsRoads, ewRoads, m, ref treeCount);
            BuildMultiStreetLamps(root, layout, p, nsRoads, ewRoads, m);

            // 9b. Civic streetscape: hydrants <= 8, mailboxes <= 4, bins <= 8, bus stops <= 2, street signs <= 6
            BuildStreetFurniture(root, layout, nsRoads, ewRoads, m);

            // 10. Playable Hubs (Supply Store + Process Bench + Money Laundering Station) in Central Plaza & Every District
            BuildPlayableDistrictHubs(root, layout, p, m);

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
                    // curb top 0.125 = 5 mm proud of the sidewalk top 0.12 (both were 0.12 -> coplanar z-fighting rim)
                    Box(root, "BlockCurb_" + idx,
                        new Vector3(cx, 0.08f, cz),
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

            // North-South dashed centre lines (muted yellow)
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

            // East-West dashed centre lines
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
            Material redMat, Material greenMat)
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

                    // ONE steady signal mast per junction (halved from two): green on one axis, red on the
                    // other, amber lens dark. Nothing pulses or blinks.
                    bool nsGreen = (idx % 2 == 0);
                    BuildTrafficGantry(root, idx, ix, iz, halfNS, halfEW, 1f, 1f, nsGreen, ironMat, housingMat, redMat, greenMat);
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
            float halfNS, float halfEW, float sx, float sz, bool nsGreen,
            Material ironMat, Material housingMat, Material redMat, Material greenMat)
        {
            float px = ix + sx * (halfNS + 0.75f);
            float pz = iz + sz * (halfEW + 0.75f);
            GameObject go = new GameObject("TrafficGantry_" + id);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(px, 0f, pz);

            // Smooth pole + base, beveled cantilever arm and signal head
            Taper(go.transform, "PoleBase", new Vector3(0f, 0.35f, 0f), 0.34f, 0.70f, 0.72f, ironMat, 16);
            Cyl(go.transform, "Pole", new Vector3(0f, 3.15f, 0f), 0.16f, 5.60f, ironMat, 16);
            float armLen = halfNS + 1.2f;
            Box(go.transform, "ArmX", new Vector3(-sx * armLen * 0.5f, 5.85f, 0f), new Vector3(armLen, 0.16f, 0.16f), ironMat, false);
            float headX = -sx * (armLen * 0.72f);
            Box(go.transform, "SignalBox", new Vector3(headX, 5.25f, 0f), new Vector3(0.42f, 1.18f, 0.36f), housingMat, false);
            // Steady lenses on both faces: lit green OR lit red, amber always dark.
            for (int face = -1; face <= 1; face += 2)
            {
                float fz = face * 0.19f;
                Sph(go.transform, "LensR_" + face, new Vector3(headX, 5.58f, fz), new Vector3(0.22f, 0.22f, 0.08f), nsGreen ? housingMat : redMat, 10, 6);
                Sph(go.transform, "LensY_" + face, new Vector3(headX, 5.25f, fz), new Vector3(0.22f, 0.22f, 0.08f), housingMat, 10, 6);
                Sph(go.transform, "LensG_" + face, new Vector3(headX, 4.92f, fz), new Vector3(0.22f, 0.22f, 0.08f), nsGreen ? greenMat : housingMat, 10, 6);
            }
            ApplyPropLod(go); // single 0.05 level over every gantry renderer
        }

        // ------------------------------------------------------------------ Central Town Square Plaza

        private static void BuildCentralTownSquare(Transform root, GeneratedCityLayout layout, TownBiomeProfile p,
            TownMats m, ref int treeCount)
        {
            float size = layout.plazaHalfSize * 1.95f;

            // Raised decorative Town Square stone apron
            Box(root, "TownSquare_Base", new Vector3(0f, 0.055f, 0f), new Vector3(size, 0.11f, size), m.plazaStone, false);
            // rim top 0.12 = 1 cm proud of the base top 0.11 (both were 0.11 -> coplanar z-fighting ring)
            Box(root, "TownSquare_Trim", new Vector3(0f, 0.075f, 0f), new Vector3(size + 0.5f, 0.09f, size + 0.5f), m.curb, false);

            // Central smooth stone fountain / monument at (0, 0)
            GameObject fountain = new GameObject("TownSquare_Fountain");
            fountain.transform.SetParent(root, false);
            fountain.transform.localPosition = Vector3.zero;

            Cyl(fountain.transform, "OuterBasin", new Vector3(0f, 0.21f, 0f), 5.4f, 0.42f, m.plazaStone, 24);
            Cyl(fountain.transform, "OuterRim", new Vector3(0f, 0.50f, 0f), 5.7f, 0.14f, m.trim, 24);
            Cyl(fountain.transform, "WaterDisc", new Vector3(0f, 0.54f, 0f), 4.8f, 0.06f, m.fountainWater, 24);
            Taper(fountain.transform, "CenterPedestal", new Vector3(0f, 1.20f, 0f), 1.70f, 1.35f, 0.62f, m.plazaStone, 20);
            Cyl(fountain.transform, "UpperBowl", new Vector3(0f, 1.95f, 0f), 2.4f, 0.18f, m.trim, 24);
            Cyl(fountain.transform, "UpperWater", new Vector3(0f, 2.05f, 0f), 2.0f, 0.05f, m.fountainWater, 24);
            Taper(fountain.transform, "SpireObelisk", new Vector3(0f, 2.64f, 0f), 0.55f, 1.15f, 0.45f, m.trim, 8);
            Sph(fountain.transform, "FountainCrownGlow", new Vector3(0f, 3.42f, 0f), new Vector3(0.46f, 0.46f, 0.46f), m.shopGlow, 14, 10);

            // Warm steady fountain light (existed before round 3; kept, toned warm, never animated)
            GameObject fLightGo = new GameObject("FountainLight");
            fLightGo.transform.SetParent(fountain.transform, false);
            fLightGo.transform.localPosition = new Vector3(0f, 3.2f, 0f);
            Light fl = fLightGo.AddComponent<Light>();
            fl.type = LightType.Point;
            fl.color = new Color(1f, 0.84f, 0.62f, 1f);
            fl.intensity = 2.2f;
            fl.range = 16f;
            fl.shadows = LightShadows.None;

            // 4 Park benches facing the fountain (beveled high-poly parts)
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
                Box(bench.transform, "Seat", new Vector3(0f, 0.48f, 0f), new Vector3(2.2f, 0.10f, 0.58f), m.dockTimber, false);
                Box(bench.transform, "Back", new Vector3(0f, 0.82f, -0.24f), new Vector3(2.2f, 0.46f, 0.08f), m.dockTimber, false);
                Box(bench.transform, "LegL", new Vector3(-0.92f, 0.24f, 0f), new Vector3(0.10f, 0.48f, 0.52f), m.iron, false);
                Box(bench.transform, "LegR", new Vector3(0.92f, 0.24f, 0f), new Vector3(0.10f, 0.48f, 0.52f), m.iron, false);
                ApplyPropLod(bench); // tiny prop: single 0.05 level, culled beyond it
            }

            // 4 Corner ornamental planter trees (smooth trees, counted toward the 26-tree city cap)
            float treeOff = layout.plazaHalfSize * 0.72f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 tp = new Vector3(sx * treeOff, 0.11f, sz * treeOff);
                    Box(root, "PlazaPlanter_" + sx + "_" + sz, tp + new Vector3(0f, 0.30f, 0f), new Vector3(1.6f, 0.60f, 1.6f), m.sandstone, false);
                    if (treeCount < 26)
                    {
                        BuildStreetTree(root, (sx + 2) * 10 + (sz + 2), tp + new Vector3(0f, 0.55f, 0f), m);
                        treeCount++;
                    }
                }
            }

            // 2 ornamental perimeter lamps on the plaza apron (steady warm Glow globes, no Light components)
            float lampEdge = size * 0.5f - 1.4f;
            BuildSingleLamp(root, 900, -lampEdge, 0f, 1f, 0f, m.iron, m.lampGlow, p.lampColor, false);
            BuildSingleLamp(root, 901, lampEdge, 0f, -1f, 0f, m.iron, m.lampGlow, p.lampColor, false);

            // Clean Town Welcome Arch at the southern entrance of the plaza
            BuildWelcomeArch(root, p, -layout.plazaHalfSize - 1.2f, m);
        }

        private static void BuildWelcomeArch(Transform root, TownBiomeProfile p, float z, TownMats m)
        {
            GameObject arch = new GameObject("TownWelcomeArch_" + p.biome);
            arch.transform.SetParent(root, false);
            arch.transform.localPosition = new Vector3(0f, 0f, z);

            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * 5.05f;
                Box(arch.transform, "PillarBase_" + side, new Vector3(px, 0.45f, 0f), new Vector3(0.95f, 0.90f, 0.95f), m.trim, false);
                Box(arch.transform, "PillarShaft_" + side, new Vector3(px, 3.25f, 0f), new Vector3(0.62f, 5.10f, 0.62f), m.trim, false);
                Box(arch.transform, "PillarCap_" + side, new Vector3(px, 5.95f, 0f), new Vector3(0.96f, 0.34f, 0.96f), m.trim, false);
                Box(arch.transform, "PillarAccent_" + side, new Vector3(px - side * 0.34f, 3.25f, 0f), new Vector3(0.06f, 4.2f, 0.14f), m.awningA, false);
            }

            Box(arch.transform, "ArchBeam", new Vector3(0f, 6.15f, 0f), new Vector3(11.2f, 0.48f, 0.72f), m.trim, false);
            Box(arch.transform, "ArchSignBoard", new Vector3(0f, 7.05f, 0f), new Vector3(8.6f, 1.35f, 0.44f), m.awningA, false);
            Box(arch.transform, "ArchSignCap", new Vector3(0f, 7.82f, 0f), new Vector3(9.1f, 0.22f, 0.60f), m.trim, false);

            for (int g = -1; g <= 1; g++)
            {
                Sph(arch.transform, "ArchGlobe_" + g, new Vector3(g * 2.8f, 5.75f, 0f), new Vector3(0.34f, 0.34f, 0.34f), m.lampGlow, 14, 10);
            }

            // Landmark LOD: pillars / beam / main sign stay drawn; accent strips + glow globes cull at 0.14.
            ApplyDetailLod(arch, LandmarkDetailLodTransition, ArchEssentialPrefixes, null);
        }

        // ------------------------------------------------------------------ West Waterfront Harbor Edge

        private static void BuildWestWaterfrontHarbor(Transform root, GeneratedCityLayout layout, TownMats m)
        {
            float westEdgeX = -layout.totalWidth * 0.5f - 8f;
            float depth = layout.totalDepth + 120f;

            // Calm deep blue-grey ocean plane extending west
            Box(root, "Harbor_Water",
                new Vector3(westEdgeX - 42f, -0.35f, 0f),
                new Vector3(84f, 0.20f, depth), m.water, false);

            // Concrete seawall & boardwalk promenade along the harbor edge
            Box(root, "Harbor_Seawall",
                new Vector3(westEdgeX + 1.5f, 0.08f, 0f),
                new Vector3(3.2f, 0.85f, layout.totalDepth + 16f), m.curb, true);

            // 3 Timber Dock Piers jutting west over the water (smooth pilings / bollards)
            float pierSpanZ = layout.totalDepth * 0.30f;
            float[] pierZs = { -pierSpanZ, 0f, pierSpanZ };
            for (int i = 0; i < pierZs.Length; i++)
            {
                float pz = pierZs[i];
                GameObject pier = new GameObject("Harbor_Pier_" + i);
                pier.transform.SetParent(root, false);
                pier.transform.localPosition = new Vector3(westEdgeX - 9.5f, 0f, pz);

                Box(pier.transform, "Deck", new Vector3(0f, 0.28f, 0f), new Vector3(19f, 0.24f, 6.2f), m.dockTimber, true);
                for (int pIdx = -3; pIdx <= 3; pIdx++)
                {
                    float px = pIdx * 2.8f;
                    Cyl(pier.transform, "PilingN_" + pIdx, new Vector3(px, -0.25f, 2.7f), 0.32f, 0.85f, m.dockTimber, 12);
                    Cyl(pier.transform, "PilingS_" + pIdx, new Vector3(px, -0.25f, -2.7f), 0.32f, 0.85f, m.dockTimber, 12);
                }
                Cyl(pier.transform, "BollardEndN", new Vector3(-8.4f, 0.68f, 2.3f), 0.28f, 0.36f, m.iron, 12);
                Cyl(pier.transform, "BollardEndS", new Vector3(-8.4f, 0.68f, -2.3f), 0.28f, 0.36f, m.iron, 12);
                ApplyDetailLod(pier, LandmarkDetailLodTransition, PierEssentialPrefixes, null);
            }

            // Muted container stacks along the waterfront quay (coral / navy / slate / sage only)
            Material[] containerMats = { m.containerRed, m.containerBlue, m.containerTeal, m.containerAmber };
            int cIdx = 0;
            for (float z = -layout.totalDepth * 0.42f; z <= layout.totalDepth * 0.42f; z += 18f)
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

            // 2 Dockside Gantry Crane Silhouettes
            float[] craneZs = { -pierSpanZ * 0.55f, pierSpanZ * 0.55f };
            for (int c = 0; c < craneZs.Length; c++)
            {
                GameObject crane = new GameObject("Harbor_GantryCrane_" + c);
                crane.transform.SetParent(root, false);
                crane.transform.localPosition = new Vector3(westEdgeX + 1.2f, 0f, craneZs[c]);

                for (int lx = -1; lx <= 1; lx += 2)
                {
                    for (int lz = -1; lz <= 1; lz += 2)
                    {
                        Box(crane.transform, "Leg_" + lx + "_" + lz,
                            new Vector3(lx * 2.2f, 9.5f, lz * 3.0f),
                            new Vector3(0.55f, 19.0f, 0.55f), m.crane, false);
                    }
                }
                Box(crane.transform, "CrossTie", new Vector3(0f, 11.5f, 0f), new Vector3(4.8f, 0.65f, 6.4f), m.crane, false);
                Box(crane.transform, "MachineryCab", new Vector3(0f, 19.6f, 0f), new Vector3(4.6f, 2.2f, 5.2f), m.crane, false);
                Box(crane.transform, "Boom", new Vector3(-7.5f, 18.2f, 0f), new Vector3(26.0f, 0.95f, 1.4f), m.crane, false);
                Box(crane.transform, "Cable", new Vector3(-14.5f, 13.0f, 0f), new Vector3(0.14f, 9.5f, 0.14f), m.iron, false);
                Box(crane.transform, "Spreader", new Vector3(-14.5f, 8.2f, 0f), new Vector3(2.4f, 0.45f, 4.6f), m.iron, false);
                Sph(crane.transform, "CraneBeacon", new Vector3(0f, 21.1f, 0f), new Vector3(0.5f, 0.5f, 0.5f), m.lampGlow, 12, 8);
                ApplyDetailLod(crane, LandmarkDetailLodTransition, CraneEssentialPrefixes, null);
            }
        }

        // ------------------------------------------------------------------ Distinct Architecture per District

        private static void BuildDistrictBuilding(Transform root, int idx, CityBuildingSpec b,
            GeneratedCityLayout layout, TownBiomeProfile p,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads,
            TownMats m, ref int detailBudget, ref int treeCount)
        {
            Material bodyMat = PickDistrictFacadeMaterial(b, m);
            float w = b.width;
            float d = b.depth;
            float h = b.height;
            int unlock = b.districtUnlockLevel;
            bool industrial = b.district == CityDistrictKind.Industrial;
            bool tower = b.district == CityDistrictKind.DowntownTower;

            // F1 town LOD (docs/team/f1-lod-and-sweep.md §L1): ONE identity child group per building holds every
            // part (main mass, roof, facade grids, storefront, roof kit) and carries ONE LODGroup - essential
            // parts stay in no level (always drawn), detail parts share the single 0.14 level. Because the group
            // is identity, every existing root-local part coordinate keeps its exact place.
            Transform cityRoot = root;
            GameObject groupGo = new GameObject("BldgGroup_" + idx);
            groupGo.transform.SetParent(root, false);
            groupGo.transform.localPosition = Vector3.zero;
            groupGo.transform.localRotation = Quaternion.identity;
            groupGo.transform.localScale = Vector3.one;
            root = groupGo.transform;

            // Main building mass (the only collider of the building body): high-poly beveled box.
            Box(root, "Bldg_" + idx + "_D" + unlock,
                new Vector3(b.worldX, h * 0.5f, b.worldZ),
                new Vector3(w, h, d), bodyMat, true);

            // Roof cornice + parapet cap (skip on pitched-roof suburbia homes)
            if (unlock != 4)
            {
                Box(root, "RoofCornice_" + idx,
                    new Vector3(b.worldX, h + 0.16f, b.worldZ),
                    new Vector3(w + 0.30f, 0.32f, d + 0.30f), m.trim, false);
                Box(root, "RoofParapet_" + idx,
                    new Vector3(b.worldX, h + 0.50f, b.worldZ),
                    new Vector3(w - 0.10f, 0.36f, d - 0.10f), m.roofShingle, false);
            }

            // Belt courses on multi-story buildings
            if (b.stories >= 3 && unlock != 3)
            {
                Box(root, "BeltCornice_" + idx,
                    new Vector3(b.worldX, 3.85f, b.worldZ),
                    new Vector3(w + 0.20f, 0.20f, d + 0.20f), m.trim, false);
                if (b.stories >= 5)
                {
                    float beltY = h * 0.62f;
                    if (beltY > 5.4f && beltY < h - 1.6f)
                    {
                        Box(root, "BeltCourse_" + idx,
                            new Vector3(b.worldX, beltY, b.worldZ),
                            new Vector3(w + 0.16f, 0.14f, d + 0.16f), m.trim, false);
                    }
                }
            }

            // Nearest street direction so storefronts face the road
            float faceDirX, faceDirZ;
            bool facesAlongX;
            bool isStreetFacing = FindNearestRoadFacing(b.worldX, b.worldZ, layout.sizeSpec.lotSize * 1.45f, nsRoads, ewRoads, out faceDirX, out faceDirZ, out facesAlongX);

            bool hasStorefront = false;
            bool glassTower = tower && unlock >= 5 && !industrial;

            // District-specific architectural flair
            switch (unlock)
            {
                case 1: // Old Motel & Roadhouse Quarter
                    if (b.stories >= 2)
                    {
                        // Motel exterior walkway overhang
                        Box(root, "MotelDeck_" + idx,
                            new Vector3(b.worldX, 3.55f, b.worldZ),
                            new Vector3(w + 0.85f, 0.14f, d + 0.85f), m.trim, false);
                    }
                    if (isStreetFacing)
                    {
                        hasStorefront = true;
                        BuildStorefront(root, idx, b, faceDirX, faceDirZ, facesAlongX, m, false);
                    }
                    break;

                case 2: // Downtown Commercial Strip
                    if (isStreetFacing)
                    {
                        hasStorefront = true;
                        BuildStorefront(root, idx, b, faceDirX, faceDirZ, facesAlongX, m, false);
                    }
                    if (b.stories >= 4)
                    {
                        Box(root, "DowntownPenthouse_" + idx,
                            new Vector3(b.worldX, h + 1.05f, b.worldZ),
                            new Vector3(w * 0.48f, 1.8f, d * 0.48f), m.trim, false);
                    }
                    break;

                case 3: // Harbor Docks & Warehouse Row (clean corrugated sheds)
                    Box(root, "WarehouseMonitor_" + idx,
                        new Vector3(b.worldX, h + 0.72f, b.worldZ),
                        new Vector3(w * 0.64f, 1.05f, d * 0.86f), m.warehouseSteel, false);
                    Box(root, "WarehouseClerestory_" + idx,
                        new Vector3(b.worldX, h + 0.78f, b.worldZ),
                        new Vector3(w * 0.66f, 0.34f, d * 0.88f), m.glass, false);
                    if (isStreetFacing)
                    {
                        float lx = b.worldX + faceDirX * (w * 0.5f + 0.05f);
                        float lz = b.worldZ + faceDirZ * (d * 0.5f + 0.05f);
                        float baySpan = facesAlongX ? Mathf.Min(3.4f, d * 0.55f) : Mathf.Min(3.4f, w * 0.55f);
                        Vector3 baySize = facesAlongX ? new Vector3(0.12f, 2.8f, baySpan)
                                                      : new Vector3(baySpan, 2.8f, 0.12f);
                        Box(root, "LoadingBay_" + idx, new Vector3(lx, 1.45f, lz), baySize, m.darkFrame, false);
                        if (facesAlongX)
                        {
                            Box(root, "LoadingBaySlatA_" + idx, new Vector3(lx + faceDirX * 0.10f, 2.0f, lz), new Vector3(0.06f, 0.09f, baySpan * 0.92f), m.siloSteel, false);
                            Box(root, "LoadingDock_" + idx, new Vector3(b.worldX + faceDirX * (w * 0.5f + 0.80f), 0.34f, b.worldZ), new Vector3(1.5f, 0.68f, baySpan + 1.2f), m.cornice, false);
                        }
                        else
                        {
                            Box(root, "LoadingBaySlatA_" + idx, new Vector3(lx, 2.0f, lz + faceDirZ * 0.10f), new Vector3(baySpan * 0.92f, 0.09f, 0.06f), m.siloSteel, false);
                            Box(root, "LoadingDock_" + idx, new Vector3(b.worldX, 0.34f, b.worldZ + faceDirZ * (d * 0.5f + 0.80f)), new Vector3(baySpan + 1.2f, 0.68f, 1.5f), m.cornice, false);
                        }
                    }
                    break;

                case 4: // Suburbia Heights (calm two-step pitched roof, single green lawn)
                    Box(root, "SuburbYard_" + idx,
                        new Vector3(b.worldX, 0.13f, b.worldZ),
                        new Vector3(w + 2.2f, 0.04f, d + 2.2f), m.lawnGreen, false);
                    Box(root, "SuburbRoof1_" + idx,
                        new Vector3(b.worldX, h + 0.45f, b.worldZ),
                        new Vector3(w + 0.55f, 0.62f, d + 0.55f), m.roofBrown, false);
                    Box(root, "SuburbRoof2_" + idx,
                        new Vector3(b.worldX, h + 1.02f, b.worldZ),
                        new Vector3(w * 0.64f, 0.56f, d * 0.84f), m.roofBrown, false);
                    if (isStreetFacing && b.stories >= 2)
                    {
                        hasStorefront = true;
                        BuildStorefront(root, idx, b, faceDirX, faceDirZ, facesAlongX, m, true);
                    }
                    // Yard tree on alternating lots, bounded so street trees keep a share of the 26-tree cap
                    // (4 plaza trees + at most 6 yard trees leave >= 16 street trees in every city).
                    if (idx % 2 == 0 && treeCount < 10)
                    {
                        // Yard tree stays a direct child of the city root (sibling of BldgGroup_<idx>) so its own
                        // tree LODGroup is never nested inside the building LODGroup; same coordinate space.
                        BuildStreetTree(cityRoot, 2000 + idx, new Vector3(b.worldX + w * 0.5f + 1.3f, 0.14f, b.worldZ + d * 0.35f), m);
                        treeCount++;
                    }
                    break;

                default: // 5: Financial Skyline & Industrial Foundry
                    if (industrial)
                    {
                        // Industrial foundry smokestack (smooth tapered high-poly stack)
                        float sx = b.worldX + w * 0.22f;
                        float sz = b.worldZ - d * 0.20f;
                        Taper(root, "FoundryStack_" + idx, new Vector3(sx, h + 3.0f, sz), 1.15f, 6.0f, 0.72f, m.siloSteel, 16);
                    }
                    break;
            }

            // ---- Clean high-poly facade pass: framed dark-glass window grids (front + side + back),
            //      bay windows, 1-2 beveled roof units, tower spandrels / fins / crown dome. No neon. ----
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

            float frontSpan = frontAlongX ? d : w;
            float floorH = h / Mathf.Max(1, b.stories);
            int firstFloor = hasStorefront ? 1 : 0;
            int rows = Mathf.Min(3, b.stories - firstFloor);

            if (facing && !industrial && !glassTower && rows >= 1)
            {
                // Front street facade
                int cols = Mathf.Clamp(Mathf.RoundToInt(frontSpan / 3.2f), 2, 4);
                int cost = rows * (1 + 2 * cols);
                if (detailBudget >= cost + 70)
                {
                    BuildFacadeWindowGrid(root, idx, 0, b, frontDirX, frontDirZ, frontAlongX, rows, cols, firstFloor, floorH, m);
                    detailBudget -= cost;
                }

                // Perpendicular side wall: smaller 2-bay grid
                int sideRows = Mathf.Min(2, rows);
                int sideCost = sideRows * 5;
                if (detailBudget >= sideCost + 40)
                {
                    float sdx = 0f, sdz = 0f;
                    if (frontAlongX) sdz = ((idx & 1) == 0) ? 1f : -1f;
                    else sdx = ((idx & 1) == 0) ? 1f : -1f;
                    BuildFacadeWindowGrid(root, idx, 1, b, sdx, sdz, !frontAlongX, sideRows, 2, firstFloor, floorH, m);
                    detailBudget -= sideCost;
                }

                // Back wall: small clean grid
                int backCols = Mathf.Min(cols, 3);
                int backCost = sideRows * (1 + 2 * backCols);
                if (detailBudget >= backCost + 30)
                {
                    BuildFacadeWindowGrid(root, idx, 2, b, -frontDirX, -frontDirZ, frontAlongX, sideRows, backCols, firstFloor, floorH, m);
                    detailBudget -= backCost;
                }
            }

            if (unlock == 4 && isStreetFacing && detailBudget >= 2)
            {
                // Residential bay window projecting from the street facade (dark glass, no lit pane)
                GameObject bay = new GameObject("BayWindow_" + idx);
                bay.transform.SetParent(root, false);
                float faceDist = facesAlongX ? w * 0.5f : d * 0.5f;
                float span = facesAlongX ? d : w;
                bay.transform.localPosition = new Vector3(b.worldX + faceDirX * faceDist, 0f, b.worldZ + faceDirZ * faceDist);
                float yaw = facesAlongX ? (faceDirX > 0f ? 0f : 180f) : (faceDirZ > 0f ? -90f : 90f);
                bay.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                float bayW = Mathf.Min(2.4f, span * 0.42f);
                Box(bay.transform, "BayBody", new Vector3(0.30f, 1.75f, 0f), new Vector3(0.62f, 1.5f, bayW), bodyMat, false);
                Box(bay.transform, "BayGlass", new Vector3(0.64f, 1.78f, 0f), new Vector3(0.06f, 1.02f, bayW * 0.78f), m.glass, false);
                detailBudget -= 2;
            }

            // Rooftop mechanicals per district (1-2 clean beveled / smooth units) + tower crown
            switch (unlock)
            {
                case 1:
                    Box(root, "RoofAC_" + idx,
                        new Vector3(b.worldX + w * 0.18f, h + 0.68f, b.worldZ - d * 0.12f),
                        new Vector3(1.5f, 0.55f, 1.1f), m.trim, false);
                    if ((idx & 1) == 0)
                        Box(root, "RoofAC2_" + idx,
                            new Vector3(b.worldX - w * 0.16f, h + 0.62f, b.worldZ + d * 0.14f),
                            new Vector3(1.0f, 0.46f, 0.9f), m.siloSteel, false);
                    break;
                case 2:
                    Box(root, "RoofAC_" + idx,
                        new Vector3(b.worldX + w * 0.20f, h + 0.68f, b.worldZ + d * 0.16f),
                        new Vector3(1.6f, 0.55f, 1.2f), m.siloSteel, false);
                    if (idx % 4 == 1)
                        BuildRoofWaterTank(root, idx, new Vector3(b.worldX - w * 0.16f, h + 0.68f, b.worldZ - d * 0.10f), 1.5f, m);
                    break;
                case 3:
                    Cyl(root, "RoofVentA_" + idx,
                        new Vector3(b.worldX - w * 0.22f, h + 1.78f, b.worldZ + d * 0.20f),
                        0.55f, 0.48f, m.siloSteel, 12);
                    if (idx % 2 == 0)
                        Cyl(root, "RoofVentB_" + idx,
                            new Vector3(b.worldX + w * 0.24f, h + 1.68f, b.worldZ - d * 0.22f),
                            0.45f, 0.38f, m.siloSteel, 12);
                    break;
                case 4:
                    if (idx % 3 != 0)
                        Taper(root, "Chimney_" + idx,
                            new Vector3(b.worldX + w * 0.22f, h + 1.55f, b.worldZ + d * 0.16f),
                            0.62f, 2.2f, 0.85f, m.downtownBrick, 12);
                    break;
                default:
                    if (industrial)
                    {
                        Cyl(root, "RoofVentA_" + idx,
                            new Vector3(b.worldX - w * 0.24f, h + 1.72f, b.worldZ + d * 0.18f),
                            0.58f, 0.42f, m.siloSteel, 12);
                        if (idx % 2 == 0)
                            Cyl(root, "RoofVentB_" + idx,
                                new Vector3(b.worldX + w * 0.18f, h + 1.62f, b.worldZ - d * 0.20f),
                                0.48f, 0.34f, m.siloSteel, 12);
                    }
                    else
                    {
                        // Glass tower: beveled setbacks below the crown
                        if (h > 26f)
                        {
                            Box(root, "SkySetback1_" + idx,
                                new Vector3(b.worldX, h * 0.90f, b.worldZ),
                                new Vector3(w * 0.86f, h * 0.20f, d * 0.86f), bodyMat, false);
                            if (h > 36f)
                                Box(root, "SkySetback2_" + idx,
                                    new Vector3(b.worldX, h * 0.96f, b.worldZ),
                                    new Vector3(w * 0.74f, h * 0.14f, d * 0.74f), bodyMat, false);
                        }

                        // Spandrel bands wrapping the shaft + two vertical trim fins on the street facade
                        Box(root, "TowerSpandrelA_" + idx, new Vector3(b.worldX, 4.2f, b.worldZ), new Vector3(w + 0.12f, 0.28f, d + 0.12f), m.darkFrame, false);
                        Box(root, "TowerSpandrelB_" + idx, new Vector3(b.worldX, h * 0.55f, b.worldZ), new Vector3(w + 0.12f, 0.28f, d + 0.12f), m.darkFrame, false);

                        float faceDist = frontAlongX ? w * 0.5f : d * 0.5f;
                        float yaw = frontAlongX ? (frontDirX > 0f ? 0f : 180f) : (frontDirZ > 0f ? -90f : 90f);
                        float finZ = Mathf.Min(frontSpan * 0.25f, 2.5f);
                        float finTop = h - 1.2f, finBottom = 4.6f;
                        if (finTop - finBottom > 2f)
                        {
                            GameObject fins = new GameObject("TowerFins_" + idx);
                            fins.transform.SetParent(root, false);
                            fins.transform.localPosition = new Vector3(b.worldX + frontDirX * faceDist, 0f, b.worldZ + frontDirZ * faceDist);
                            fins.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                            float finH = finTop - finBottom;
                            float finY = (finTop + finBottom) * 0.5f;
                            Box(fins.transform, "FinA", new Vector3(0.08f, finY, -finZ), new Vector3(0.16f, finH, 0.22f), m.trim, false);
                            Box(fins.transform, "FinB", new Vector3(0.08f, finY, finZ), new Vector3(0.16f, finH, 0.22f), m.trim, false);
                        }

                        // Crown: tapered drum + smooth dome + thin antenna (no neon beacon)
                        float crownBase = h + 0.55f;
                        float drumDia = Mathf.Min(w, d) * 0.46f;
                        Taper(root, "SkyCrownDrum_" + idx, new Vector3(b.worldX, crownBase + 0.70f, b.worldZ), drumDia, 1.4f, 0.72f, m.trim, 16);
                        float domeDia = drumDia * 0.92f;
                        Sph(root, "SkyCrownDome_" + idx, new Vector3(b.worldX, crownBase + 1.40f + domeDia * 0.17f, b.worldZ),
                            new Vector3(domeDia, domeDia * 0.62f, domeDia), m.trim, 18, 10);
                        Cyl(root, "SkySpire_" + idx, new Vector3(b.worldX, crownBase + 1.40f + domeDia * 0.50f + 1.2f, b.worldZ),
                            0.14f, 2.4f, m.iron, 8);
                    }
                    break;
            }

            // ONE LODGroup on the building group: detail parts in the single 0.14 level, essentials always drawn.
            ApplyBuildingLod(groupGo);
        }

        /// <summary>Framed window grid hugging one facade plane: off-white trim frames + sills proud of the wall,
        /// uniform dark glass (#263544) in every cell - no random lit checkerboard.</summary>
        private static void BuildFacadeWindowGrid(Transform root, int idx, int slot, CityBuildingSpec b,
            float dirX, float dirZ, bool facesAlongX, int rows, int cols, int firstFloor, float floorH, TownMats m)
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
                // Continuous off-white sill course under this row
                Box(grid.transform, "Sill_" + r, new Vector3(0.07f, cy - winH * 0.5f - 0.09f, 0f),
                    new Vector3(0.16f, 0.11f, usable + 0.2f), m.trim, false);
                for (int c = 0; c < cols; c++)
                {
                    float cz = -usable * 0.5f + colW * (c + 0.5f);
                    Box(grid.transform, "WFrame_" + r + "_" + c, new Vector3(0.05f, cy, cz),
                        new Vector3(0.12f, winH + 0.22f, winW + 0.20f), m.trim, false);
                    Box(grid.transform, "WGlass_" + r + "_" + c, new Vector3(0.09f, cy, cz),
                        new Vector3(0.08f, winH, winW), m.glass, false);
                }
            }
        }

        /// <summary>Rooftop smooth-cylinder water tank with tapered cone cap on beveled legs.</summary>
        private static void BuildRoofWaterTank(Transform root, int idx, Vector3 basePos, float radius, TownMats m)
        {
            float legH = 1.6f;
            Box(root, "TankLegA_" + idx, basePos + new Vector3(0f, legH * 0.5f, 0f), new Vector3(radius * 1.4f, legH, 0.16f), m.iron, false);
            Box(root, "TankLegB_" + idx, basePos + new Vector3(0f, legH * 0.5f, 0f), new Vector3(0.16f, legH, radius * 1.4f), m.iron, false);
            Cyl(root, "Tank_" + idx, basePos + new Vector3(0f, legH + radius * 0.9f, 0f), radius * 1.9f, radius * 1.8f, m.dockTimber, 20);
            Taper(root, "TankCap_" + idx, basePos + new Vector3(0f, legH + radius * 1.8f + radius * 0.35f, 0f), radius * 2.04f, radius * 0.7f, 0.28f, m.roofShingle, 16);
        }

        private static Material PickDistrictFacadeMaterial(CityBuildingSpec b, TownMats m)
        {
            switch (b.districtUnlockLevel)
            {
                case 1: return (b.colorVariant % 2 == 0) ? m.motelStucco : m.facades[b.colorVariant % m.facades.Length];
                case 2: return (b.colorVariant % 2 == 0) ? m.downtownBrick : m.facades[b.colorVariant % m.facades.Length];
                case 3: return (b.colorVariant % 2 == 0) ? m.warehouseSteel : m.warehouseBrick;
                case 4: return (b.colorVariant % 2 == 0) ? m.suburbiaSidingA : m.suburbiaSidingB;
                default: return (b.district == CityDistrictKind.Industrial) ? m.foundryDark : m.skyscraperGlass;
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

        /// <summary>Clean round-3 storefront: off-white surround, warm steady display windows, one curved accent
        /// canvas awning, one clean fascia sign board. Local +X points outward from the facade to the street.</summary>
        private static void BuildStorefront(Transform root, int idx, CityBuildingSpec b,
            float dirX, float dirZ, bool facesAlongX, TownMats m, bool withIronBalcony)
        {
            GameObject sf = new GameObject("Storefront_" + idx);
            sf.transform.SetParent(root, false);
            float faceDist = facesAlongX ? (b.width * 0.5f) : (b.depth * 0.5f);
            float span = facesAlongX ? b.depth : b.width;
            sf.transform.localPosition = new Vector3(b.worldX + dirX * faceDist, 0f, b.worldZ + dirZ * faceDist);
            float yaw = facesAlongX ? (dirX > 0f ? 0f : 180f) : (dirZ > 0f ? -90f : 90f);
            sf.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            float usableSpan = Mathf.Max(3.4f, span - 0.8f);

            // Storefront cornice overhang
            Box(sf.transform, "Cornice", new Vector3(0.16f, 3.80f, 0f), new Vector3(0.34f, 0.22f, span + 0.18f), m.trim, false);

            // ONE clean fascia sign board: muted accent panel + thin cream letterhead bar
            float signLen = Mathf.Min(usableSpan * 0.78f, 5.6f);
            Box(sf.transform, "SignBoard", new Vector3(0.12f, 3.42f, 0f), new Vector3(0.14f, 0.42f, signLen), m.awningA, false);
            Box(sf.transform, "SignBar", new Vector3(0.20f, 3.42f, 0f), new Vector3(0.05f, 0.10f, signLen * 0.68f), m.trim, false);

            // Recessed center doorway + steady warm transom
            Box(sf.transform, "DoorFrame", new Vector3(0.05f, 1.32f, 0f), new Vector3(0.14f, 2.50f, 1.46f), m.trim, false);
            Box(sf.transform, "DoorPanel", new Vector3(0.09f, 1.12f, 0f), new Vector3(0.08f, 2.08f, 1.10f), m.doorWood, false);
            Box(sf.transform, "DoorTransom", new Vector3(0.10f, 2.38f, 0f), new Vector3(0.06f, 0.24f, 1.08f), m.shopGlow, false);

            // Uniform soft-warm display windows flanking the doorway
            float winOffset = Mathf.Min(2.15f, usableSpan * 0.30f);
            float winWidth = Mathf.Clamp(usableSpan * 0.25f, 1.0f, 1.95f);
            for (int side = -1; side <= 1; side += 2)
            {
                float wz = side * winOffset;
                Box(sf.transform, "WinFrame_" + side, new Vector3(0.05f, 1.56f, wz), new Vector3(0.16f, 1.80f, winWidth + 0.22f), m.trim, false);
                Box(sf.transform, "WinGlass_" + side, new Vector3(0.10f, 1.56f, wz), new Vector3(0.08f, 1.48f, winWidth), m.shopGlow, false);
                Box(sf.transform, "WinSill_" + side, new Vector3(0.14f, 0.62f, wz), new Vector3(0.26f, 0.14f, winWidth + 0.30f), m.trim, false);
            }

            // ONE curved canvas awning in the city accent (quarter-ellipse panel, local +Z -> facade +X)
            float awningSpan = Mathf.Min(span * 0.82f, 6.2f);
            GameObject awn = TownMeshKit.MeshObject("Awning",
                TownMeshKit.CurvedAwning(awningSpan, 1.15f, 0.55f, 0.05f, 10), m.awningA, sf.transform);
            if (awn != null)
            {
                awn.transform.localPosition = new Vector3(0.02f, 3.02f, 0f);
                awn.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            }
            Box(sf.transform, "AwningValance", new Vector3(1.12f, 2.36f, 0f), new Vector3(0.05f, 0.22f, awningSpan), m.awningA, false);

            // Wrought-iron second-floor balcony (Suburbia lounges)
            if (withIronBalcony && b.stories >= 2)
            {
                float balSpan = Mathf.Min(span * 0.76f, 5.4f);
                Box(sf.transform, "BalDeck", new Vector3(0.56f, 4.08f, 0f), new Vector3(1.12f, 0.14f, balSpan), m.iron, false);
                Box(sf.transform, "BalRail", new Vector3(1.06f, 4.98f, 0f), new Vector3(0.08f, 0.08f, balSpan), m.iron, false);
                for (int post = -1; post <= 1; post++)
                {
                    Box(sf.transform, "BalPost_" + post, new Vector3(1.06f, 4.54f, post * (balSpan * 0.44f)), new Vector3(0.07f, 0.86f, 0.07f), m.iron, false);
                }
            }
        }

        // ------------------------------------------------------------------ Physical Level-Gated District Checkpoints

        private void BuildDistrictCheckpoints(Transform root, GeneratedCityLayout layout,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads, TownMats m)
        {
            for (int i = 0; i < layout.districts.Count; i++)
            {
                DistrictZoneSpec zone = layout.districts[i];
                if (zone.unlockLevel <= 1) continue;

                // Grand primary archway at the district's main entrance
                BuildSingleCheckpointGate(root, zone.unlockLevel, zone.name,
                    new Vector3(zone.gateX, 0f, zone.gateZ), zone.gateFacesZ, 9.6f, true, m);

                // Secondary barricades on parallel side streets crossing the same boundary line
                if (zone.gateFacesZ)
                {
                    for (int r = 0; r < nsRoads.Count; r++)
                    {
                        if (nsRoads[r].gridIndex == 0) continue;
                        if (zone.unlockLevel == 2 && Mathf.Abs(nsRoads[r].centerCoord) >= layout.sizeSpec.lotSize * 2.5f) continue;
                        BuildSingleCheckpointGate(root, zone.unlockLevel, zone.name,
                            new Vector3(nsRoads[r].centerCoord, 0f, zone.gateZ), true, nsRoads[r].width + 1.0f, false, m);
                    }
                }
                else
                {
                    for (int r = 0; r < ewRoads.Count; r++)
                    {
                        if (ewRoads[r].gridIndex == 0) continue;
                        BuildSingleCheckpointGate(root, zone.unlockLevel, zone.name,
                            new Vector3(zone.gateX, 0f, ewRoads[r].centerCoord), false, ewRoads[r].width + 1.0f, false, m);
                    }
                }
            }
        }

        private void BuildSingleCheckpointGate(Transform root, int unlockLevel, string districtName,
            Vector3 localPos, bool facesZ, float spanWidth, bool isGrandArch, TownMats m)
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

            // Left & right checkpoint pillars: beveled stone base, smooth iron shaft, beveled cap, steady status strip
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * halfSpan;
                Box(gateGo.transform, "PillarBase_" + side, new Vector3(px, 0.55f, 0f), new Vector3(0.95f, 1.1f, 0.95f), m.trim, true);
                Cyl(gateGo.transform, "PillarShaft_" + side, new Vector3(px, archHeight * 0.5f, 0f), 0.55f, archHeight, m.iron, 16);
                Box(gateGo.transform, "PillarCap_" + side, new Vector3(px, archHeight + 0.08f, 0f), new Vector3(0.74f, 0.16f, 0.74f), m.trim, false);

                GameObject lightStrip = Box(gateGo.transform, "StatusStrip_" + side,
                    new Vector3(px, archHeight * 0.52f, -0.33f),
                    new Vector3(0.12f, archHeight * 0.60f, 0.10f), _gateLockedGlowMat, false);
                Renderer sr = lightStrip != null ? lightStrip.GetComponent<Renderer>() : null;
                if (sr != null) gate.statusRenderers.Add(sr);
            }

            // Overhead archway header beam + steady status bar
            Box(gateGo.transform, "HeaderBeam", new Vector3(0f, archHeight, 0f), new Vector3(spanWidth + 1.1f, 0.52f, 0.68f), m.iron, false);
            GameObject headerGlow = Box(gateGo.transform, "HeaderGlow", new Vector3(0f, archHeight + 0.42f, 0f), new Vector3(spanWidth - 0.6f, 0.22f, 0.72f), _gateLockedGlowMat, false);
            Renderer hr = headerGlow != null ? headerGlow.GetComponent<Renderer>() : null;
            if (hr != null) gate.statusRenderers.Add(hr);

            // Flat clean signboard & TextMesh on the grand archway
            if (isGrandArch)
            {
                Box(gateGo.transform, "SignPlate", new Vector3(0f, archHeight + 1.05f, 0f), new Vector3(spanWidth - 0.8f, 1.25f, 0.34f), m.trim, false);
                Box(gateGo.transform, "SignTrim", new Vector3(0f, archHeight + 1.72f, 0f), new Vector3(spanWidth - 0.4f, 0.16f, 0.44f), m.awningA, false);

                GameObject txtGo = new GameObject("GateSignText");
                txtGo.transform.SetParent(gateGo.transform, false);
                txtGo.transform.localPosition = new Vector3(0f, archHeight + 1.08f, -0.22f);
                TextMesh tm = txtGo.AddComponent<TextMesh>();
                tm.alignment = TextAlignment.Center;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.characterSize = 0.12f;
                tm.fontSize = 36;
                tm.color = new Color(0.20f, 0.22f, 0.24f, 1f);
                gate.signText = tm;
            }

            // Movable Physical Barricade: simple muted red / cream road-closed bar + steady laser bars
            GameObject barrier = new GameObject("GateBarrier");
            barrier.transform.SetParent(gateGo.transform, false);
            barrier.transform.localPosition = Vector3.zero;
            gate.barrierRoot = barrier;

            Box(barrier.transform, "HazardBar", new Vector3(0f, 1.05f, 0f), new Vector3(spanWidth - 0.4f, 0.34f, 0.22f), m.mutedRed, false);
            Box(barrier.transform, "BarricadeCream", new Vector3(0f, 1.05f, 0f), new Vector3(spanWidth - 0.6f, 0.12f, 0.26f), m.trim, false);
            for (int b = 0; b < 3; b++)
            {
                GameObject laser = Box(barrier.transform, "LaserBeam_" + b,
                    new Vector3(0f, 1.75f + b * 0.75f, 0f),
                    new Vector3(spanWidth - 0.5f, 0.09f, 0.09f), _gateLockedGlowMat, false);
                Renderer lr = laser != null ? laser.GetComponent<Renderer>() : null;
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
                        ? new Color(0.22f, 0.42f, 0.30f, 1f)
                        : new Color(0.62f, 0.24f, 0.18f, 1f);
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

        private static void BuildMultiStreetParkedCars(Transform root, GeneratedCityLayout layout,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads, TownMats m)
        {
            float halfW = layout.totalWidth * 0.5f;
            float halfD = layout.totalDepth * 0.5f;
            float plazaClear = layout.plazaHalfSize + 3.0f;
            int carIdx = 0;
            const int maxCars = 16; // round-3 hard cap

            float nsStep = Mathf.Max(19f, (2f * halfD - 24f) / 6f);
            for (int r = 0; r < nsRoads.Count && carIdx < maxCars; r++)
            {
                RoadArterySpec road = nsRoads[r];
                float curbOff = road.width * 0.5f - 1.1f;
                for (float z = -halfD + 12f; z <= halfD - 12f && carIdx < maxCars; z += nsStep)
                {
                    if (Mathf.Abs(road.centerCoord) < plazaClear && Mathf.Abs(z) < plazaClear) continue;
                    if (IsNearAnyRoad(z, ewRoads, 9.5f)) continue;
                    float side = (carIdx % 2 == 0) ? -1f : 1f;
                    SpawnCar(root, carIdx, new Vector3(road.centerCoord + side * curbOff, 0f, z), 0f, layout.seed, m);
                    carIdx++;
                }
            }

            float ewStep = Mathf.Max(21f, (2f * halfW - 24f) / 6f);
            for (int r = 0; r < ewRoads.Count && carIdx < maxCars; r++)
            {
                RoadArterySpec road = ewRoads[r];
                float curbOff = road.width * 0.5f - 1.1f;
                for (float x = -halfW + 12f; x <= halfW - 12f && carIdx < maxCars; x += ewStep)
                {
                    if (Mathf.Abs(x) < plazaClear && Mathf.Abs(road.centerCoord) < plazaClear) continue;
                    if (IsNearAnyRoad(x, nsRoads, 9.5f)) continue;
                    float side = (carIdx % 2 == 0) ? -1f : 1f;
                    SpawnCar(root, carIdx, new Vector3(x, 0f, road.centerCoord + side * curbOff), 90f, layout.seed, m);
                    carIdx++;
                }
            }
        }

        /// <summary>High-poly parked sedan: TownMeshKit.CarShell (paint + dark glass), 4 smooth-cylinder tyres +
        /// hubcaps, beveled paint bumpers, dark grille, small warm headlights / muted red taillights. Four muted
        /// paints only - no taxi yellow, no vintage colour array.</summary>
        private static void SpawnCar(Transform root, int carIdx, Vector3 pos, float yawDeg, int seed, TownMats m)
        {
            int ci = ((carIdx + seed) & 0x7FFFFFFF) % m.carBody.Length;
            Material paint = m.carBody[ci];

            GameObject car = new GameObject("ParkedCar_" + carIdx);
            car.transform.SetParent(root, false);
            car.transform.localPosition = pos;
            car.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            TownMeshKit.MeshObject("Body", TownMeshKit.CarShell(), m.carMats[ci], car.transform);

            Quaternion axle = Quaternion.Euler(0f, 0f, 90f);
            for (int wx = -1; wx <= 1; wx += 2)
            {
                for (int wz = -1; wz <= 1; wz += 2)
                {
                    Part(car.transform, "Wheel", TownMeshKit.SmoothCylinder(24), m.tire,
                        new Vector3(wx * 0.80f, 0.31f, wz * 1.38f), new Vector3(0.62f, 0.22f, 0.62f), axle);
                    Part(car.transform, "Hubcap", TownMeshKit.SmoothCylinder(20), m.chrome,
                        new Vector3(wx * 0.905f, 0.31f, wz * 1.38f), new Vector3(0.34f, 0.04f, 0.34f), axle);
                }
            }
            Box(car.transform, "BumperF", new Vector3(0f, 0.46f, 2.23f), new Vector3(1.86f, 0.16f, 0.18f), paint, false);
            Box(car.transform, "BumperR", new Vector3(0f, 0.46f, -2.23f), new Vector3(1.86f, 0.16f, 0.18f), paint, false);
            Box(car.transform, "Grille", new Vector3(0f, 0.665f, 2.235f), new Vector3(0.66f, 0.13f, 0.06f), m.darkFrame, false);
            for (int h = -1; h <= 1; h += 2)
            {
                Box(car.transform, "Headlight_" + h, new Vector3(h * 0.44f, 0.665f, 2.232f), new Vector3(0.26f, 0.11f, 0.06f), m.warmLight, false);
                Box(car.transform, "Taillight_" + h, new Vector3(h * 0.45f, 0.67f, -2.232f), new Vector3(0.28f, 0.10f, 0.06f), m.tailLight, false);
            }

            // F1 car LOD (docs/team/f1-lod-and-sweep.md §L1.3): ONE 0.10 level lists the small detail renderers
            // built here - 4 Hubcaps, BumperF, BumperR, Grille, 2 Headlights, 2 Taillights = 11 renderers (this
            // file builds no mirrors, so it is 11, not the 13 of TownStreetFurniture's sedan). CarShell "Body" and
            // the 4 "Wheel" renderers sit in NO LOD level, so the low silhouette stays drawn at any distance.
            List<Renderer> carDetail = new List<Renderer>(11);
            for (int i = 0; i < car.transform.childCount; i++)
            {
                Transform ch = car.transform.GetChild(i);
                if (ch == null) continue;
                string cn = ch.name;
                bool isDetail = cn == "Hubcap" || cn == "BumperF" || cn == "BumperR" || cn == "Grille"
                    || cn.StartsWith("Headlight_", StringComparison.Ordinal)
                    || cn.StartsWith("Taillight_", StringComparison.Ordinal);
                if (!isDetail) continue;
                Renderer r = ch.GetComponent<Renderer>();
                if (r != null) carDetail.Add(r);
            }
            if (carDetail.Count > 0)
            {
                for (int i = 0; i < carDetail.Count; i++) if (carDetail[i] != null) carDetail[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                LODGroup carLg = car.AddComponent<LODGroup>();
                carLg.SetLODs(new LOD[] { new LOD(CarDetailLodTransition, carDetail.ToArray()) });
                carLg.RecalculateBounds();
            }
        }

        /// <summary>Smooth street trees in planters only (no dumpsters / trash clutter); hard cap 26 trees per city
        /// shared with plaza + suburb yard trees.</summary>
        private static void BuildMultiStreetTrees(Transform root, GeneratedCityLayout layout,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads, TownMats m, ref int treeCount)
        {
            float halfD = layout.totalDepth * 0.5f;
            float plazaClear = layout.plazaHalfSize + 2.5f;
            int idx = 0;
            float step = Mathf.Max(14f, (2f * halfD - 20f) / 6f);

            for (int r = 0; r < nsRoads.Count && treeCount < 26; r++)
            {
                RoadArterySpec road = nsRoads[r];
                float curbX = road.width * 0.5f + 0.75f;
                for (float z = -halfD + 10f; z <= halfD - 10f && treeCount < 26; z += step)
                {
                    if (Mathf.Abs(road.centerCoord) < plazaClear && Mathf.Abs(z) < plazaClear) continue;
                    if (IsNearAnyRoad(z, ewRoads, 8.5f)) continue;

                    float side = (idx % 2 == 0) ? -1f : 1f;
                    float sx = road.centerCoord + side * curbX;
                    Box(root, "Planter_" + idx, new Vector3(sx, 0.30f, z), new Vector3(1.1f, 0.42f, 1.1f), m.sandstone, false);
                    BuildStreetTree(root, idx, new Vector3(sx, 0.48f, z), m);
                    treeCount++;
                    idx++;
                }
            }
        }

        private static void BuildMultiStreetLamps(Transform root, GeneratedCityLayout layout, TownBiomeProfile p,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads, TownMats m)
        {
            int lampIdx = 0;
            int lightBudget = 12;

            // Warm steady streetlamps at intersections first
            for (int n = 0; n < nsRoads.Count; n++)
            {
                for (int e = 0; e < ewRoads.Count; e++)
                {
                    if (nsRoads[n].gridIndex == 0 && ewRoads[e].gridIndex == 0) continue;
                    float lx = nsRoads[n].centerCoord - (nsRoads[n].width * 0.5f + 0.55f);
                    float lz = ewRoads[e].centerCoord + (ewRoads[e].width * 0.5f + 0.55f);
                    BuildSingleLamp(root, lampIdx, lx, lz, 1f, 0f, m.iron, m.lampGlow, p.lampColor, lampIdx < lightBudget);
                    lampIdx++;
                }
            }

            // Plus warm streetlamps along Main Boulevard
            float halfD = layout.totalDepth * 0.5f;
            for (float z = -halfD + 12f; z <= halfD - 12f && lampIdx < 28; z += 22f)
            {
                if (IsNearAnyRoad(z, ewRoads, 8.0f)) continue;
                float side = (lampIdx % 2 == 0) ? -1f : 1f;
                BuildSingleLamp(root, lampIdx, side * 4.55f, z, -side, 0f, m.iron, m.lampGlow, p.lampColor, lampIdx < lightBudget);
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
                        m.iron, m.lampGlow, p.lampColor, false);
                    lampIdx++;
                    placedHere++;
                }
            }
        }

        private static void BuildSingleLamp(Transform root, int idx, float x, float z, float armDirX, float armDirZ,
            Material postMat, Material bulbMat, Color lightColor, bool addPointLight)
        {
            // F1 prop LOD (§L1.4): per-lamp root at (x, 0, z) carrying a single-level 0.05 LODGroup over the
            // base, pole, arm and globe (the optional point Light stays a child and is untouched by LOD).
            GameObject lampGo = new GameObject("LampGroup_" + idx);
            lampGo.transform.SetParent(root, false);
            lampGo.transform.localPosition = new Vector3(x, 0f, z);
            Transform lt = lampGo.transform;

            // Smooth base + smooth pole + beveled arm + steady warm globe
            Taper(lt, "LampBase_" + idx, new Vector3(0f, 0.32f, 0f), 0.30f, 0.64f, 0.62f, postMat, 12);
            Cyl(lt, "LampPost_" + idx, new Vector3(0f, 2.85f, 0f), 0.12f, 5.00f, postMat, 16);
            Box(lt, "LampArm_" + idx,
                new Vector3(armDirX * 0.45f, 5.30f, armDirZ * 0.45f),
                new Vector3(armDirZ != 0f ? 0.09f : 0.95f, 0.09f, armDirZ != 0f ? 0.95f : 0.09f), postMat, false);
            Sph(lt, "LampGlobe_" + idx, new Vector3(armDirX * 0.85f, 5.14f, armDirZ * 0.85f),
                new Vector3(0.34f, 0.30f, 0.34f), bulbMat, 14, 10);

            if (addPointLight)
            {
                GameObject lgo = new GameObject("CityLampLight_" + idx);
                lgo.transform.SetParent(lt, false);
                lgo.transform.localPosition = new Vector3(armDirX * 0.85f, 4.85f, armDirZ * 0.85f);
                Light l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = lightColor;
                l.intensity = 2.4f;
                l.range = 16f;
                l.shadows = LightShadows.None;
            }
            ApplyPropLod(lampGo);
        }

        /// <summary>High-poly street tree: 14-side tapered smooth trunk + 2-3 SmoothSphere(18, 12) crown lobes in
        /// the two muted greens (#4B7A43 / #5B8A4A). Root LODGroup (docs/team/f1-lod-and-sweep.md §L1.2):
        /// LOD0 (0.10) = Trunk + the crown lobes; LOD1 (0.025) = low 8-side trunk TaperedCylinder(8, 0.62f) at the
        /// same 0.34 x h x 0.34 scale + one SmoothSphere(10, 6) scaled to the union bbox of the full crown lobes
        /// (CrownA's foliage material); then culled. LOD1 renderers are children of the tree root and reuse the
        /// existing materials.</summary>
        private static void BuildStreetTree(Transform root, int idx, Vector3 pos, TownMats m)
        {
            GameObject go = new GameObject("StreetTree_" + idx);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;

            const float trunkH = 2.9f;
            Renderer[] hi = new Renderer[4];
            int hn = 0;
            hn = CollectRenderer(hi, hn, Part(go.transform, "Trunk", TownMeshKit.TaperedCylinder(14, 0.62f), m.bark,
                new Vector3(0f, trunkH * 0.5f, 0f), new Vector3(0.34f, trunkH, 0.34f), Quaternion.identity));

            // Hybrid-geometry style (Gemini concept): blatantly faceted, flat-shaded icosphere crown lobes on the
            // smooth tapered trunk (4 cached variants salted by tree index), same positions/scales as before.
            Mesh crown = TownMeshKit.FacetedIcoSphere(1, idx % 4);
            Vector3 bMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 bMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            Material crownAMat;
            int variant = idx % 3;
            if (variant == 0)
            {
                // Broad street tree: 3 crown lobes
                crownAMat = m.foliageA;
                hn = CollectCrownLobe(hi, hn, ref bMin, ref bMax, go.transform, "CrownA", crown, m.foliageA, new Vector3(0f, 3.85f, 0f), new Vector3(3.2f, 2.8f, 3.2f));
                hn = CollectCrownLobe(hi, hn, ref bMin, ref bMax, go.transform, "CrownB", crown, m.foliageB, new Vector3(-0.74f, 3.32f, 0.26f), new Vector3(2.6f, 2.3f, 2.6f));
                hn = CollectCrownLobe(hi, hn, ref bMin, ref bMax, go.transform, "CrownC", crown, m.foliageA, new Vector3(0.68f, 3.48f, -0.30f), new Vector3(2.5f, 2.2f, 2.5f));
            }
            else if (variant == 1)
            {
                // Compact ornamental tree: 2 crown lobes
                crownAMat = m.foliageB;
                hn = CollectCrownLobe(hi, hn, ref bMin, ref bMax, go.transform, "CrownA", crown, m.foliageB, new Vector3(0f, 3.70f, 0f), new Vector3(2.8f, 2.5f, 2.8f));
                hn = CollectCrownLobe(hi, hn, ref bMin, ref bMax, go.transform, "CrownB", crown, m.foliageA, new Vector3(0.12f, 4.54f, -0.10f), new Vector3(2.4f, 2.2f, 2.4f));
            }
            else
            {
                // Tall avenue tree: 3 stacked crown lobes
                crownAMat = m.foliageA;
                hn = CollectCrownLobe(hi, hn, ref bMin, ref bMax, go.transform, "CrownA", crown, m.foliageA, new Vector3(0f, 3.62f, 0f), new Vector3(2.8f, 2.4f, 2.8f));
                hn = CollectCrownLobe(hi, hn, ref bMin, ref bMax, go.transform, "CrownB", crown, m.foliageB, new Vector3(0f, 4.48f, 0f), new Vector3(2.6f, 2.3f, 2.6f));
                hn = CollectCrownLobe(hi, hn, ref bMin, ref bMax, go.transform, "CrownC", crown, m.foliageA, new Vector3(0f, 5.20f, 0f), new Vector3(2.4f, 2.1f, 2.4f));
            }

            // LOD1 (light): low 8-side trunk at the same 0.34 x h x 0.34 scale + one SmoothSphere(10, 6) crown
            // sized to the union bbox of the full crown lobes (same foliage material as CrownA).
            Vector3 lowCenter = (bMin + bMax) * 0.5f;
            Vector3 lowSize = bMax - bMin;
            Renderer[] lo = new Renderer[2];
            int ln = 0;
            ln = CollectRenderer(lo, ln, Part(go.transform, "TrunkLow", TownMeshKit.TaperedCylinder(8, 0.62f), m.bark,
                new Vector3(0f, trunkH * 0.5f, 0f), new Vector3(0.34f, trunkH, 0.34f), Quaternion.identity));
            ln = CollectRenderer(lo, ln, Part(go.transform, "CrownLow", TownMeshKit.FacetedIcoSphere(1, idx % 4), crownAMat,
                lowCenter, lowSize, Quaternion.identity));

            for (int i = 0; i < ln; i++) if (lo[i] != null) lo[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            LODGroup lg = go.AddComponent<LODGroup>();
            lg.SetLODs(new LOD[] { new LOD(TreeLod0Transition, hi), new LOD(TreeLod1Transition, lo) });
            lg.RecalculateBounds();
        }

        // ------------------------------------------------------------------ Civic Streetscape (sidewalk / curb lane props)

        private static void BuildStreetFurniture(Transform root, GeneratedCityLayout layout,
            List<RoadArterySpec> nsRoads, List<RoadArterySpec> ewRoads, TownMats m)
        {
            float halfW = layout.totalWidth * 0.5f;
            float halfD = layout.totalDepth * 0.5f;
            float plazaClear = layout.plazaHalfSize + 3.0f;
            float propY = 0.10f;

            // Hard caps: hydrants <= 8, mailboxes <= 4, bins <= 8 (20 curb-lane props max).
            int hydrants = 0, mailboxes = 0, bins = 0, idx = 0;

            for (int r = 0; r < nsRoads.Count && (hydrants < 8 || mailboxes < 4 || bins < 8); r++)
            {
                RoadArterySpec road = nsRoads[r];
                if (!road.isPrimary) continue;
                float curbX = road.width * 0.5f + 0.62f;
                for (float z = -halfD + 17f; z <= halfD - 17f && (hydrants < 8 || mailboxes < 4 || bins < 8); z += 34f)
                {
                    if (Mathf.Abs(road.centerCoord) < plazaClear && Mathf.Abs(z) < plazaClear) continue;
                    if (IsNearAnyRoad(z, ewRoads, 9.0f)) continue;
                    float side = (idx % 2 == 0) ? 1f : -1f;
                    Vector3 pos = new Vector3(road.centerCoord + side * curbX, propY, z);
                    PlaceCivicProp(root, idx, pos, ref hydrants, ref mailboxes, ref bins, m);
                    idx++;
                }
            }

            for (int r = 0; r < ewRoads.Count && (hydrants < 8 || mailboxes < 4 || bins < 8); r++)
            {
                RoadArterySpec road = ewRoads[r];
                if (!road.isPrimary) continue;
                float curbZ = road.width * 0.5f + 0.62f;
                for (float x = -halfW + 17f; x <= halfW - 17f && (hydrants < 8 || mailboxes < 4 || bins < 8); x += 34f)
                {
                    if (Mathf.Abs(x) < plazaClear && Mathf.Abs(road.centerCoord) < plazaClear) continue;
                    if (IsNearAnyRoad(x, nsRoads, 9.0f)) continue;
                    float side = (idx % 2 == 0) ? 1f : -1f;
                    Vector3 pos = new Vector3(x, propY, road.centerCoord + side * curbZ);
                    PlaceCivicProp(root, idx, pos, ref hydrants, ref mailboxes, ref bins, m);
                    idx++;
                }
            }

            // Bus-stop shelters: at most 2 (one per side of the primary boulevard)
            float stopOut = layout.plazaHalfSize + 12f;
            for (int r = 0; r < nsRoads.Count; r++)
            {
                RoadArterySpec road = nsRoads[r];
                if (!road.isPrimary) continue;
                float off = road.width * 0.5f + 1.35f;
                BuildBusStop(root, 0, road.centerCoord + off, stopOut, 0f, m);
                BuildBusStop(root, 1, road.centerCoord - off, -stopOut, 180f, m);
                break;
            }

            // Street-name signs (TextMesh) on the free corner of primary intersections: at most 6
            int signIdx = 0;
            for (int n = 0; n < nsRoads.Count && signIdx < 6; n++)
            {
                for (int e = 0; e < ewRoads.Count && signIdx < 6; e++)
                {
                    if (!nsRoads[n].isPrimary && !ewRoads[e].isPrimary) continue;
                    if (nsRoads[n].gridIndex == 0 && ewRoads[e].gridIndex == 0) continue;
                    float sx = nsRoads[n].centerCoord + nsRoads[n].width * 0.5f + 0.75f;
                    float sz = ewRoads[e].centerCoord - (ewRoads[e].width * 0.5f + 0.75f);
                    if (Mathf.Abs(sx) < layout.plazaHalfSize + 1.5f && Mathf.Abs(sz) < layout.plazaHalfSize + 1.5f) continue;
                    BuildStreetSign(root, signIdx, sx, sz, nsRoads[n].roadName, ewRoads[e].roadName, m);
                    signIdx++;
                }
            }
        }

        private static void PlaceCivicProp(Transform root, int idx, Vector3 pos, ref int hydrants, ref int mailboxes, ref int bins, TownMats m)
        {
            int want = idx % 3;
            for (int k = 0; k < 3; k++)
            {
                int t = (want + k) % 3;
                if (t == 0 && hydrants < 8) { BuildHydrant(root, idx, pos, m); hydrants++; return; }
                if (t == 1 && mailboxes < 4) { BuildMailbox(root, idx, pos, m); mailboxes++; return; }
                if (t == 2 && bins < 8) { BuildLitterBin(root, idx, pos, m); bins++; return; }
            }
        }

        private static void BuildHydrant(Transform root, int idx, Vector3 pos, TownMats m)
        {
            GameObject go = new GameObject("HydrantGroup_" + idx);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            Transform t = go.transform;
            Taper(t, "Hydrant_" + idx, new Vector3(0f, 0.26f, 0f), 0.30f, 0.52f, 0.70f, m.mutedRed, 12);
            Cyl(t, "HydrantCap_" + idx, new Vector3(0f, 0.55f, 0f), 0.20f, 0.08f, m.chrome, 12);
            Box(t, "HydrantArms_" + idx, new Vector3(0f, 0.36f, 0f), new Vector3(0.48f, 0.10f, 0.14f), m.mutedRed, false);
            ApplyPropLod(go);
        }

        private static void BuildMailbox(Transform root, int idx, Vector3 pos, TownMats m)
        {
            GameObject go = new GameObject("MailboxGroup_" + idx);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            Transform t = go.transform;
            Cyl(t, "MailboxPost_" + idx, new Vector3(0f, 0.45f, 0f), 0.10f, 0.90f, m.iron, 10);
            Box(t, "MailboxBody_" + idx, new Vector3(0f, 1.06f, 0f), new Vector3(0.50f, 0.34f, 0.40f), m.awningA, false);
            Box(t, "MailboxTop_" + idx, new Vector3(0f, 1.27f, 0f), new Vector3(0.54f, 0.09f, 0.44f), m.iron, false);
            ApplyPropLod(go);
        }

        private static void BuildLitterBin(Transform root, int idx, Vector3 pos, TownMats m)
        {
            GameObject go = new GameObject("LitterBinGroup_" + idx);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            Transform t = go.transform;
            Cyl(t, "LitterBin_" + idx, new Vector3(0f, 0.42f, 0f), 0.46f, 0.84f, m.trashCan, 14);
            Cyl(t, "LitterBinRim_" + idx, new Vector3(0f, 0.86f, 0f), 0.50f, 0.05f, m.chrome, 14);
            ApplyPropLod(go);
        }

        private static void BuildBusStop(Transform root, int idx, float x, float z, float yawDeg, TownMats m)
        {
            GameObject go = new GameObject("BusStop_" + idx);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(x, 0.10f, z);
            go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            // local +X is the shelter back (away from the road); the open front faces the curb
            Cyl(go.transform, "StopPole", new Vector3(0f, 1.45f, 1.55f), 0.08f, 2.90f, m.iron, 10);
            Box(go.transform, "StopSign", new Vector3(0f, 2.80f, 1.55f), new Vector3(0.06f, 0.44f, 0.62f), m.awningA, false);
            Box(go.transform, "ShelterRoof", new Vector3(0.10f, 2.42f, 0f), new Vector3(1.50f, 0.10f, 2.8f), m.trim, false);
            Box(go.transform, "ShelterBack", new Vector3(0.70f, 1.30f, 0f), new Vector3(0.07f, 2.05f, 2.6f), m.glass, false);
            Cyl(go.transform, "ShelterPostA", new Vector3(0.70f, 1.22f, -1.26f), 0.10f, 2.44f, m.iron, 10);
            Cyl(go.transform, "ShelterPostB", new Vector3(0.70f, 1.22f, 1.26f), 0.10f, 2.44f, m.iron, 10);
            Box(go.transform, "ShelterBench", new Vector3(0.38f, 0.52f, 0f), new Vector3(0.44f, 0.10f, 2.0f), m.dockTimber, false);
            ApplyPropLod(go);
        }

        private static void BuildStreetSign(Transform root, int idx, float x, float z, string nsName, string ewName, TownMats m)
        {
            GameObject go = new GameObject("StreetSign_" + idx);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(x, 0.10f, z);
            Cyl(go.transform, "Post", new Vector3(0f, 1.55f, 0f), 0.09f, 3.10f, m.iron, 10);
            BuildSignBlade(go.transform, "BladeEW", new Vector3(0.34f, 3.02f, 0f), 0f, 1.5f, ewName, m.trim);
            BuildSignBlade(go.transform, "BladeNS", new Vector3(0f, 2.72f, 0.34f), 90f, 1.5f, nsName, m.trim);
            ApplyPropLod(go); // includes the two TextMesh label renderers (children of the blades)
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

        private void BuildPlayableDistrictHubs(Transform root, GeneratedCityLayout layout, TownBiomeProfile p, TownMats m)
        {
            string cityProduct = ProductForCity(layout.cityId);

            // Central Town Square Plaza Hub (all 3 stations right by the fountain!)
            BuildStoreStation(root, "Plaza_Store", new Vector3(-5.8f, 0.11f, -3.5f),
                p.displayName + " Plaza Supply & Fence", cityProduct, layout.cityId + "_plaza", m.trim, m.siloSteel, m.shopGlow);
            BuildBenchStation(root, "Plaza_Bench", new Vector3(5.8f, 0.11f, -3.5f),
                p.displayName + " Plaza Process Bench", cityProduct, m.trim, m.siloSteel, m.shopGlow);
            BuildLaunderStation(root, "Plaza_Launder", new Vector3(0f, 0.11f, -8.8f),
                p.displayName + " Town Square Wash", layout.cityId + "_plaza_wash", 18, 12, 600, 1, m.trim, m.siloSteel, m.shopGlow);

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
                    z.name + " Supply & Fence", prod, siteId, m.trim, m.siloSteel, m.shopGlow);
                BuildBenchStation(root, "Hub_D" + z.unlockLevel + "_Bench", benchPos,
                    z.name + " Process Bench", prod, m.trim, m.siloSteel, m.shopGlow);
                BuildLaunderStation(root, "Hub_D" + z.unlockLevel + "_Launder", launderPos,
                    z.name + " Cash Wash", siteId + "_wash", 20 - i * 2, 12 - i, washCaps[i % washCaps.Length], 1, m.trim, m.siloSteel, m.shopGlow);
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

            // Landmark LOD (§L1.5): the Base mass stays drawn; the Top slab and Glow display cull at 0.14.
            ApplyDetailLod(go, LandmarkDetailLodTransition, null, StationEssentialExact);
            return go;
        }

        // ------------------------------------------------------------------ Town Biome Profiles (muted palette)

        private static Color Hex(uint rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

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
                // Red Mesa: sandstone mix (sand / stone / brick) + ONE coral accent
                return new TownBiomeProfile
                {
                    biome = TownBiome.RedMesa,
                    displayName = "RED MESA",
                    facadeColors = new[] { Hex(0xD8C49E), Hex(0xCFC4B0), Hex(0xA9563F), Hex(0x9A4E3B) },
                    accent = Hex(0xA6503F),
                    fringeColor = Hex(0xC9B58F),
                    corniceColor = Hex(0x4E3F33),
                    lampColor = new Color(1f, 0.84f, 0.60f, 1f)
                };
            }

            if (id.Contains("millport"))
            {
                // Millport: warm brick + stone + slate blue + ONE slate accent
                return new TownBiomeProfile
                {
                    biome = TownBiome.Millport,
                    displayName = "MILLPORT",
                    facadeColors = new[] { Hex(0xA9563F), Hex(0x9A4E3B), Hex(0xCFC4B0), Hex(0x8FA3B0) },
                    accent = Hex(0x44586A),
                    fringeColor = Hex(0x5E8C4A),
                    corniceColor = Hex(0x3A3D42),
                    lampColor = new Color(1f, 0.84f, 0.60f, 1f)
                };
            }

            if (id.Contains("jude"))
            {
                // St. Jude Parish: cream + sage + stone + ONE oldtown green accent
                return new TownBiomeProfile
                {
                    biome = TownBiome.StJude,
                    displayName = "ST. JUDE PARISH",
                    facadeColors = new[] { Hex(0xE4D8BE), Hex(0x9DAE94), Hex(0xCFC4B0) },
                    accent = Hex(0x2F5D45),
                    fringeColor = Hex(0x5E8C4A),
                    corniceColor = Hex(0x3A3D42),
                    lampColor = new Color(1f, 0.84f, 0.60f, 1f)
                };
            }

            if (id.Contains("timber"))
            {
                // Timberline: cream + sand + brick alt + ONE sage accent
                return new TownBiomeProfile
                {
                    biome = TownBiome.Timberline,
                    displayName = "TIMBERLINE",
                    facadeColors = new[] { Hex(0xE4D8BE), Hex(0xD8C49E), Hex(0x9A4E3B) },
                    accent = Hex(0x5E7355),
                    fringeColor = Hex(0x5E8C4A),
                    corniceColor = Hex(0x4E3F33),
                    lampColor = new Color(1f, 0.84f, 0.60f, 1f)
                };
            }

            if (id.Contains("cedar"))
            {
                // Cedar Crest: stone + cream + sand + sage + ONE oldtown green accent
                return new TownBiomeProfile
                {
                    biome = TownBiome.CedarCrest,
                    displayName = "CEDAR CREST",
                    facadeColors = new[] { Hex(0xCFC4B0), Hex(0xE4D8BE), Hex(0xD8C49E), Hex(0x9DAE94) },
                    accent = Hex(0x2F5D45),
                    fringeColor = Hex(0x5E8C4A),
                    corniceColor = Hex(0x3A3D42),
                    lampColor = new Color(1f, 0.84f, 0.60f, 1f)
                };
            }

            if (id.Contains("caldera"))
            {
                // Caldera City: brick alt + stone + slate blue + ONE coral accent
                return new TownBiomeProfile
                {
                    biome = TownBiome.Caldera,
                    displayName = "CALDERA CITY",
                    facadeColors = new[] { Hex(0x9A4E3B), Hex(0xCFC4B0), Hex(0x8FA3B0) },
                    accent = Hex(0xA6503F),
                    fringeColor = Hex(0x6B625C),
                    corniceColor = Hex(0x3A3D42),
                    lampColor = new Color(1f, 0.82f, 0.56f, 1f)
                };
            }

            // Default / New York Metropolis (Tier 8): stone + brick + slate blue + cream + ONE navy accent
            return new TownBiomeProfile
            {
                biome = TownBiome.NewYork,
                displayName = "NEW YORK",
                facadeColors = new[] { Hex(0xCFC4B0), Hex(0xA9563F), Hex(0x8FA3B0), Hex(0xE4D8BE) },
                accent = Hex(0x2E4A6B),
                fringeColor = Hex(0x5E8C4A),
                corniceColor = Hex(0x3A3D42),
                lampColor = new Color(1f, 0.86f, 0.64f, 1f)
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

        // ------------------------------------------------------------------ F1 town LOD (docs/team/f1-lod-and-sweep.md §L1)

        private const float BuildingDetailLodTransition = 0.14f; // BldgGroup detail parts -> culled (essentials stay)
        private const float LandmarkDetailLodTransition = 0.14f; // landmark group details (arch strips, crane cable...)
        private const float TreeLod0Transition = 0.10f;          // full tree -> low trunk + low crown proxy
        private const float TreeLod1Transition = 0.025f;         // low tree -> culled
        private const float CarDetailLodTransition = 0.10f;      // car detail parts -> only Body + 4 Wheels stay
        private const float PropLodTransition = 0.05f;           // single-level small props -> culled beyond it

        /// <summary>Essential (always drawn) part families inside BldgGroup_&lt;idx&gt;, matched on the start of the
        /// renderer's GameObject name: main mass, roof cornice / parapet / pitched roof slabs, tower glass tiers
        /// + crown drum / dome, motel walkway overhang, storefront main awning + valance, storefront window
        /// frames + display glass.</summary>
        private static readonly string[] F1BuildingEssentialPrefixes =
        {
            "Bldg_",        // main mass Bldg_{idx}_D{unlock}
            "RoofCornice",  // roof cornice
            "RoofParapet",  // roof parapet cap
            "SuburbRoof",   // pitched roof slabs SuburbRoof1_ / SuburbRoof2_
            "SkySetback",   // tower glass tiers SkySetback1_ / SkySetback2_
            "SkyCrownDrum", // tower crown drum
            "SkyCrownDome", // tower crown dome
            "MotelDeck",    // motel exterior walkway overhang
            "Awning",       // storefront main awning (Awning) + its valance (AwningValance)
            "WinFrame_",    // storefront surround frames
            "WinGlass_"     // storefront display glass (steady warm shopGlow)
        };

        /// <summary>Essential exact names: storefront children carry no idx suffix - cornice overhang and the
        /// recessed door (frame, panel, warm transom).</summary>
        private static readonly string[] F1BuildingEssentialExact =
        {
            "Cornice", "DoorFrame", "DoorPanel", "DoorTransom"
        };

        // Landmark group essentials (§L1.5): everything else in those groups goes into the 0.14 detail level.
        private static readonly string[] ArchEssentialPrefixes =
        {
            "PillarBase_", "PillarShaft_", "PillarCap_", "ArchBeam", "ArchSignBoard", "ArchSignCap"
        };
        private static readonly string[] PierEssentialPrefixes = { "Deck" };
        private static readonly string[] CraneEssentialPrefixes = { "Leg_", "CrossTie", "MachineryCab", "Boom" };
        private static readonly string[] StationEssentialExact = { "Base" };

        private static bool IsListedName(string name, string[] prefixes, string[] exact)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (exact != null)
            {
                for (int i = 0; i < exact.Length; i++) if (name == exact[i]) return true;
            }
            if (prefixes != null)
            {
                for (int i = 0; i < prefixes.Length; i++)
                    if (name.StartsWith(prefixes[i], StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>F1 building detail-vs-essential classifier (§L1.1). True = always drawn: main mass, roof
        /// cornice / parapet / pitched roof slabs, tower glass tiers + crown drum / dome, storefront frame +
        /// display glass + door + cornice overhang, main awning + valance, motel overhang. False = detail culled
        /// at 0.14: facade window grids (WFrame_ / WGlass_ / Sill_), belt courses (BeltCornice_ / BeltCourse_),
        /// balconies (BalDeck / BalRail / BalPost_*), roof units / water tank / chimney / vents / foundry stack
        /// (RoofAC* / Tank* / RoofVent* / Chimney_ / FoundryStack_), signs (SignBoard / SignBar), trims,
        /// spandrels, decorative fins
        /// (FinA / FinB), bay window (BayBody / BayGlass), storefront sills (WinSill_*), loading bay parts,
        /// penthouse, yard lawn. Anything not listed as essential defaults to detail.</summary>
        private static bool IsEssentialF1BuildingPart(string name)
        {
            return IsListedName(name, F1BuildingEssentialPrefixes, F1BuildingEssentialExact);
        }

        /// <summary>ONE LODGroup on BldgGroup_&lt;idx&gt;: single level at BuildingDetailLodTransition holding every
        /// non-essential child renderer; essential renderers sit in no level so they stay drawn at all distances.</summary>
        private static void ApplyBuildingLod(GameObject groupGo)
        {
            if (groupGo == null) return;
            Renderer[] all = groupGo.GetComponentsInChildren<Renderer>(true);
            if (all == null || all.Length == 0) return;
            List<Renderer> detail = new List<Renderer>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null) continue;
                if (IsEssentialF1BuildingPart(r.gameObject.name)) continue;
                detail.Add(r);
            }
            if (detail.Count == 0) return;
            // Detail parts (facade grids, belts, decks, roof kit, trims, mullions, signs) do not cast sun shadows.
            for (int i = 0; i < detail.Count; i++) if (detail[i] != null) detail[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            LODGroup lg = groupGo.AddComponent<LODGroup>();
            lg.SetLODs(new LOD[] { new LOD(BuildingDetailLodTransition, detail.ToArray()) });
            lg.RecalculateBounds();
        }

        /// <summary>ONE detail LOD level on a landmark group root (welcome arch, harbor pier, gantry crane,
        /// station shell): non-essential child renderers go into a single level at transition; renderers whose
        /// name is in the essential prefix/exact lists stay in no level (always drawn). No-op when the group has
        /// no detail renderers.</summary>
        private static void ApplyDetailLod(GameObject groupGo, float transition, string[] essentialPrefixes, string[] essentialExact)
        {
            if (groupGo == null) return;
            Renderer[] all = groupGo.GetComponentsInChildren<Renderer>(true);
            if (all == null || all.Length == 0) return;
            List<Renderer> detail = new List<Renderer>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null) continue;
                if (IsListedName(r.gameObject.name, essentialPrefixes, essentialExact)) continue;
                detail.Add(r);
            }
            if (detail.Count == 0) return;
            for (int i = 0; i < detail.Count; i++) if (detail[i] != null) detail[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            LODGroup lg = groupGo.AddComponent<LODGroup>();
            lg.SetLODs(new LOD[] { new LOD(transition, detail.ToArray()) });
            lg.RecalculateBounds();
        }

        /// <summary>Single-level LODGroup for a small prop root (lamp, hydrant, mailbox, litter bin, bus stop,
        /// street sign, traffic gantry, plaza bench): every renderer under the root (mesh parts + legacy TextMesh
        /// labels) goes into level 0 at PropLodTransition, so the whole prop culls beyond that screen height.</summary>
        private static void ApplyPropLod(GameObject propRoot)
        {
            if (propRoot == null) return;
            Renderer[] all = propRoot.GetComponentsInChildren<Renderer>(true);
            if (all == null || all.Length == 0) return;
            for (int i = 0; i < all.Length; i++) if (all[i] != null) all[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            LODGroup lg = propRoot.AddComponent<LODGroup>();
            lg.SetLODs(new LOD[] { new LOD(PropLodTransition, all) });
            lg.RecalculateBounds();
        }

        /// <summary>Collects a part's Renderer into a fixed array (returns the new count; no-op for null parts).</summary>
        private static int CollectRenderer(Renderer[] arr, int count, GameObject go)
        {
            if (go == null || arr == null || count >= arr.Length) return count;
            Renderer r = go.GetComponent<Renderer>();
            if (r == null) return count;
            arr[count] = r;
            return count + 1;
        }

        /// <summary>Grows an axis-aligned bounds (min / max) by a sphere lobe centered at center with a
        /// (dx, dy, dz) diameter size (TownMeshKit.SmoothSphere is unit diameter).</summary>
        private static void GrowLobeBounds(ref Vector3 min, ref Vector3 max, Vector3 center, Vector3 size)
        {
            Vector3 half = size * 0.5f;
            min = Vector3.Min(min, center - half);
            max = Vector3.Max(max, center + half);
        }

        /// <summary>Creates one high-poly crown lobe, grows the crown bounding box by it and collects its renderer.</summary>
        private static int CollectCrownLobe(Renderer[] arr, int count, ref Vector3 min, ref Vector3 max,
            Transform parent, string name, Mesh crown, Material mat, Vector3 center, Vector3 size)
        {
            GrowLobeBounds(ref min, ref max, center, size);
            return CollectRenderer(arr, count, Part(parent, name, crown, mat, center, size, Quaternion.identity));
        }

        // ------------------------------------------------------------------ TownMeshKit helpers (no engine primitives)

        /// <summary>Bevel fraction for a BeveledBox so the chamfer is ~bevelM metres along the longest axis,
        /// quantised to 0.005 (keeps the TownMeshKit beveled-box cache small).</summary>
        private static float BevelFrac(Vector3 size, float bevelM)
        {
            float maxDim = Mathf.Max(Mathf.Abs(size.x), Mathf.Max(Mathf.Abs(size.y), Mathf.Abs(size.z)));
            float b = Mathf.Clamp(2f * bevelM / Mathf.Max(0.05f, maxDim), 0.01f, 0.32f);
            return Mathf.Clamp(Mathf.Round(b * 200f) / 200f, 0.01f, 0.32f);
        }

        private static GameObject Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 scale, Quaternion rot)
        {
            GameObject go = TownMeshKit.MeshObject(name, mesh, mat, parent);
            if (go == null) return null;
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.transform.localRotation = rot;
            return go;
        }

        /// <summary>High-poly beveled box (centered at localPos). BoxCollider is added only when keepCollider.</summary>
        private static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider)
        {
            Mesh mesh = TownMeshKit.BeveledBox(BevelFrac(scale, 0.07f));
            GameObject go = Part(parent, name, mesh, mat, localPos, scale, Quaternion.identity);
            if (go != null && keepCollider) go.AddComponent<BoxCollider>();
            return go;
        }

        /// <summary>Smooth cylinder (TownMeshKit.SmoothCylinder): center at centerPos, diameter / height in metres.</summary>
        private static GameObject Cyl(Transform parent, string name, Vector3 centerPos, float diameter, float height, Material mat, int sides = 16)
        {
            return Part(parent, name, TownMeshKit.SmoothCylinder(sides), mat, centerPos, new Vector3(diameter, height, diameter), Quaternion.identity);
        }

        /// <summary>Smooth sphere (TownMeshKit.SmoothSphere): center at centerPos, size = (dx, dy, dz) diameters.</summary>
        private static GameObject Sph(Transform parent, string name, Vector3 centerPos, Vector3 scale, Material mat, int lon = 18, int lat = 12)
        {
            return Part(parent, name, TownMeshKit.SmoothSphere(lon, lat), mat, centerPos, scale, Quaternion.identity);
        }

        /// <summary>Tapered smooth cylinder (TownMeshKit.TaperedCylinder): base diameter baseDia, top = baseDia * topScale, centered at centerPos.</summary>
        private static GameObject Taper(Transform parent, string name, Vector3 centerPos, float baseDia, float height, float topScale, Material mat, int sides = 16)
        {
            float ts = Mathf.Clamp(Mathf.Round(topScale * 20f) / 20f, 0.05f, 1.5f);
            return Part(parent, name, TownMeshKit.TaperedCylinder(sides, ts), mat, centerPos, new Vector3(baseDia, height, baseDia), Quaternion.identity);
        }
    }
}
