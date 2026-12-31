using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Runtime builder for the expanded Ashford Grand Town (GrandTownPlan). The old authored 120x60 block
    /// is dissolved: the plan's level-1 core (Main St z=30, South Street z=-20, North Street z=80, Founders
    /// Avenue x=-28, Center Street x=44, East Avenue x=116, Commerce Row z=110; v5 widths 6..7.5 m) crosses it
    /// and the authored buildings are relocated into the reserved reworkSites by BaseTownRework. The authored ground (Ground_Dust) is hidden by
    /// BaseTownRework, so the town is built over the whole district-gated city (Downtown, Motel Row,
    /// Cannery Row, Industrial Foundry, Hillside Suburbs, Financial Skyline).
    ///
    /// Built entirely at runtime from the deterministic GrandTownPlan.Build("ashford", TownSeed) contract:
    ///   - the eight authored boundary walls at the old block edge are removed so Main Street and the
    ///     Old Town district are open;
    ///   - ONE full-world ground slab covering worldBounds + 14 m margin with its top at GroundTopY (-0.02),
    ///     grass ground (TownSurface.Grass, never bare dirt), mid-grey asphalt streets with top exactly
    ///     RoadTopY (0.03), light concrete sidewalks with top exactly SidewalkTopY (0.10) whose strips are
    ///     cut at every crossing street's full zone, and a double-yellow centre line skipping crossings;
    ///   - one building per dense-plan TownBuildingLot under "Bldg_<i>_<theme>" (positioned at the lot centre):
    ///     non-house lots (RowShop, Townhouse, Apartment, Tower, Warehouse) are delegated to TownBuildingKit.Build
    ///     (procedural archetypes, front facing b.yaw, solid body collider, shared cached materials registered in
    ///     _owned); House lots are delegated to TownHouseKit.Build (real Resources/Buildings/Houses FBX + yard,
    ///     placeholder box fallback); TownStreetFurniture adds trees, signals, crosswalks, benches, parked cars;
    ///   - the seven TownPlaces (Founders Square, Neon Plaza, Cannery Boardwalk, Skyline Plaza, Hillside
    ///     Park, Cannery Bay water, Main Pier) plus the plan's pocket lots (GrandTownLayout.pocketLots, kind
    ///     "parking"/"park"): "parking" -> asphalt court with white stall lines + low timber fence posts,
    ///     "park" -> grass patch with a concrete cross path, 3-6 trees and 1-2 benches under Grand_Pockets;
    ///     every surface material carries the shared TownTextureLibrary textures (ground = Grass, roads = Asphalt,
    ///     sidewalks = Sidewalk, plazas = Concrete, park/pocket-park grass = Grass, pier/fences = Wood, water
    ///     stays smooth);
    ///   - block fill (round 3 "clean look"): every leftover open court inside the level-1 street grid (free of
    ///     buildings, places, rework sites, scheme lots, pocket lots and street zones) becomes a parking court or
    ///     a pocket lawn under Grand_BlockFill (deterministic kind by seed + court index, capped at 20 courts);
    ///     no service yards, dumpsters or pallets;
    ///   - five level-gated district arches (every district with unlockLevel > 1): clean beveled dark-green iron
    ///     pillars (smooth sphere finials), simple beam, clean sign plate + TextMesh label (TextDepth material);
    ///     NO amber beacons; a locked gate carries a simple muted red-over-cream road-closed barricade (3 beveled
    ///     posts + 2 plain boards) and a collider-only blocker box spanning the road + sidewalk corridor, both
    ///     under the "GateBarrier" root that opens at player.level >= unlockLevel;
    ///   - street lamps along every street (skipping crossing corners; dark-green smooth high-poly pole + tapered
    ///     base + beveled arm + steady sodium-amber glow head) and TextMesh street-name signs on posts: a painted
    ///     dark-green blade (#28543B) with a cream border box behind the cream text (1 cm proud).
    /// All boxes / cylinders / spheres come from the shared high-poly TownMeshKit meshes (beveled boxes, smooth
    /// cylinders, smooth spheres) - no Unity primitive objects anywhere. Visual-upgrade material palette
    /// (docs/team/visual-upgrade-2026-12-31.md Seat V2): grass Heartland olive #455E2E, warm charcoal asphalt
    /// #4D4D4E, warm limestone sidewalk #A39C8C, warm concrete plaza #D1C7B3, off-white line #B3ADA3, muted amber
    /// centre line #A87D2B, dark forest green lamp posts #1F2B24, street-sign blade #28543B, gate iron #2E3A33,
    /// barricade #A6503F + cream #EDE8DC. No neon / beacon / dumpster materials.
    ///
    /// SchemeBuildingsGrandA reads the same GrandTownPlan seed and builds its landmark buildings on the
    /// reserved scheme lots (lot_pack, lot_vapes, lot_chopshop ...). The grand town is view-only dressing
    /// plus colliders: it never writes WorldState, takes no input and never touches Time.timeScale.
    /// No Light components are created: every light source is an emissive material.
    /// </summary>
    public sealed class GrandTownBuilder : MonoBehaviour
    {
        /// <summary>Seed shared with SchemeBuildingsGrandA (both call GrandTownPlan.Build("ashford", TownSeed)).</summary>
        public const int TownSeed = SchemeBuildingsGrandA.TownSeed;
        public const string RootName = "GrandTown_Ashford";
        public const float GroundTopY = -0.02f;
        public const float RoadTopY = 0.03f;         // matches authored Road_Asphalt top (AshfordGreyboxBuilder)
        public const float SidewalkTopY = 0.10f;     // matches authored SlabTop
        public const float SidewalkWidth = 1.5f;     // v5 compact layout: 1.5 m sidewalk bands; Main St 7 m, core grid 6 m, boulevards 7.5 m, outer 6.5 m
        public const float GateBarrierHeight = 2.6f;
        public const float GateArchHeight = 5.4f;
        public const float PlazaTopY = 0.04f;
        public const float ParkTopY = 0.06f;
        public const float WaterTopY = 0.01f;
        public const float PierTopY = 0.16f;

        public static GrandTownBuilder Instance { get; private set; }

        public GrandTownLayout Layout { get { return _layout; } }
        public int StreetCount { get { return _layout != null ? _layout.streets.Count : 0; } }
        public int BuildingCount { get { return _layout != null ? _layout.buildings.Count : 0; } }
        public int GateCount { get { return _gateTotal; } }
        public int PocketCount { get { return _pocketCount; } }
        public int CourtCount { get { return _courtCount; } }
        public bool IsBuilt { get { return _root != null; } }

        private sealed class GateWatch : MonoBehaviour
        {
            public int Level;
            public GameObject Barrier;
            public TextMesh Label;
            public string Title = "";
            public Color OpenColor = new Color(0.40f, 0.95f, 0.50f, 1f);
            private float _next;
            private bool _open;

            private void Update()
            {
                if (_open) return;
                float now = Time.unscaledTime;
                if (now < _next) return;
                _next = now + 0.4f;
                if (PlayerLevel() < Level) return;
                _open = true;
                if (Barrier != null) Barrier.SetActive(false);
                if (Label != null)
                {
                    Label.text = Title + " · OPEN";
                    Label.color = OpenColor;
                }
                enabled = false;
            }
        }

        // ------------------------------------------------------------------ bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInActiveScene();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { EnsureInActiveScene(); }

        private static void EnsureInActiveScene()
        {
            string name = SceneManager.GetActiveScene().name ?? "";
            if (name.IndexOf("Ashford", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (FindAnyObjectByType<GrandTownBuilder>() != null) return;
            new GameObject(RootName).AddComponent<GrandTownBuilder>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            if (_built) return;
            _built = true;
            try { Build(); }
            catch (Exception e) { Debug.LogWarning("[GrandTownBuilder] build failed: " + e.Message); }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            for (int i = 0; i < _owned.Count; i++) if (_owned[i] != null) Destroy(_owned[i]);
            _owned.Clear();
            _gates.Clear();
            if (_root != null) Destroy(_root.gameObject);
            _root = null;
        }

        // ------------------------------------------------------------------ state

        private bool _built;
        private GrandTownLayout _layout;
        private Transform _root;
        private Font _font;
        private int _gateTotal;
        private int _pocketCount;
        private int _courtCount;
        private readonly List<Material> _owned = new List<Material>();
        private readonly List<GateWatch> _gates = new List<GateWatch>();

        private Material _asphalt, _sidewalk, _ground, _water, _plaza, _plank, _trim, _iron, _lampPost, _lampGlow, _signMat, _lineWhite, _lineYellow, _textMat;
        private Material _gatePost, _barrierRed, _barrierCream, _bladeMat, _poleGrime;
        // Facade palettes per district theme: only used as the House placeholder box colour now (non-house lots
        // take their theme palette from TownBuildingKit).
        private readonly Dictionary<string, Material[]> _facades = new Dictionary<string, Material[]>();

        // ------------------------------------------------------------------ build

        private void Build()
        {
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            _layout = GrandTownPlan.Build("ashford", TownSeed);
            long tPlan = sw.ElapsedMilliseconds;
            _root = new GameObject("GrandTown_Geometry").transform;
            _root.SetParent(transform, false);
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildMaterials();
            _textMat = TextDepthMat(_font, _owned);
            long tMat = sw.ElapsedMilliseconds;

            OpenMainStreetBarriers();
            BuildGround();
            BuildStreets();
            long tStreets = sw.ElapsedMilliseconds;
            BuildPlaces();
            BuildPockets();
            BuildBuildings();
            BuildBlockFill();
            BuildGates();
            long tCore = sw.ElapsedMilliseconds;
            BuildClusterScreens();
            long tScreens = sw.ElapsedMilliseconds;
            // Street life dressing: trees, traffic signals + crosswalks, benches, hydrants, trash cans, mailboxes,
            // street-name poles, parked cars, fence runs (all on sidewalks / kerb lanes, clear of buildings/gates).
            TownStreetFurniture.Build(_root, _layout, _owned, TownSeed);
            long tFurn = sw.ElapsedMilliseconds;
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[GrandTownBuilder] built seed {0}: {1} streets, {2} buildings, {3} places, {4} pockets, {5} courts, {6} gates ({7} locked at player level {8})",
                TownSeed, StreetCount, BuildingCount, _layout.places.Count, _pocketCount, _courtCount, GateCount, _gates.Count, PlayerLevel()));
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[GrandTownBuilder] build ms: total={0} plan={1} materials={2} streets+ground={3} places+pockets+buildings+blockfill+gates={4} screens={5} furniture={6}",
                tFurn, tPlan, tMat - tPlan, tStreets - tMat, tCore - tStreets, tScreens - tCore, tFurn - tScreens));
        }

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader glow = Shader.Find("Underlord/EmissiveGlow");
            if (glow == null) glow = lit;
            _cachedLit = lit;

            // Shared procedural surface textures (lead-owned TownTextureLibrary): _BaseColor stays the tint.
            // Visual upgrade pass (docs/team/visual-upgrade-2026-12-31.md Seat V2): Heartland olive grass #455E2E,
            // warm charcoal asphalt #4D4D4E, warm limestone sidewalk #A39C8C, warm concrete plaza #D1C7B3, muted
            // amber line #A87D2B, off-white line #B3ADA3, sodium-amber lamp glow; hybrid geometry + dusk palette
            // (seat S2): oxidized teal-dark main-street lamp + street-sign poles #21473F, oxidized teal street-sign
            // blade #245C59 + darker teal pole-base grime #17302E; gate iron #2E3A33, muted red barricade #A6503F
            // + cream #EDE8DC unchanged. Textured boxes map 0..1 UV per
            // face, so the tiling is a compromise between the short street slabs and the long ones: grass 12 over
            // the full-world slab, Asphalt 8, Sidewalk 6. No neon / beacon / dumpster materials exist any more.
            _ground = Lit(lit, new Color(0.27f, 0.37f, 0.18f), 0.02f, 0.12f);            // grass Heartland olive #455E2E
            TownTextureLibrary.Apply(_ground, TownSurface.Grass, 12f);
            _asphalt = Lit(lit, new Color(0.30f, 0.30f, 0.305f), 0.03f, 0.26f);        // asphalt warm charcoal #4D4D4E
            TownTextureLibrary.Apply(_asphalt, TownSurface.Asphalt, 8f);
            _sidewalk = Lit(lit, new Color(0.64f, 0.61f, 0.55f), 0.03f, 0.14f);        // sidewalk warm limestone #A39C8C
            TownTextureLibrary.Apply(_sidewalk, TownSurface.Sidewalk, 6f);
            _water = Lit(lit, new Color(0.06f, 0.22f, 0.36f), 0.30f, 0.92f);
            _plaza = Lit(lit, new Color(0.82f, 0.78f, 0.70f), 0.05f, 0.30f);           // concrete / plaza warm limestone #D1C7B3
            TownTextureLibrary.Apply(_plaza, TownSurface.Concrete, 4f);
            _plank = Lit(lit, new Color(0.38f, 0.26f, 0.16f), 0.02f, 0.20f);
            TownTextureLibrary.Apply(_plank, TownSurface.Wood, 2f);
            _trim = Lit(lit, new Color(0.76f, 0.68f, 0.54f), 0.14f, 0.32f);           // warm trim #C2AD8A
            _iron = Lit(lit, new Color(0.11f, 0.12f, 0.13f), 0.70f, 0.46f);
            _lampPost = Lit(lit, new Color(0.13f, 0.28f, 0.27f), 0.30f, 0.42f);       // oxidized teal-dark poles #21473F
            _lampGlow = Glow(glow, new Color(1f, 0.75f, 0.45f), new Color(1.9f, 1.35f, 0.62f)); // steady sodium-amber static head #FFBE73
            _signMat = Lit(lit, new Color(0.14f, 0.17f, 0.19f), 0.2f, 0.3f);
            _lineWhite = Lit(lit, new Color(0.70f, 0.68f, 0.64f), 0.0f, 0.20f);        // off-white #B3ADA3
            _lineYellow = Lit(lit, new Color(0.66f, 0.49f, 0.17f), 0.0f, 0.22f);       // muted amber #A87D2B
            _gatePost = Lit(lit, new Color(0.18f, 0.23f, 0.20f), 0.45f, 0.42f);         // dark-green iron #2E3A33
            _barrierRed = Lit(lit, new Color(0.65f, 0.31f, 0.25f), 0.05f, 0.30f);       // muted red #A6503F
            _barrierCream = Lit(lit, new Color(0.93f, 0.91f, 0.86f), 0.05f, 0.28f);     // cream #EDE8DC
            _bladeMat = Lit(lit, new Color(0.14f, 0.36f, 0.35f), 0.10f, 0.34f);        // oxidized teal street-sign blade #245C59
            _poleGrime = Lit(lit, new Color(0.09f, 0.19f, 0.18f), 0.20f, 0.30f);        // darker teal grime band at the sign-pole base #17302E

            AddFacade("oldtown", new Color(0.50f, 0.24f, 0.18f), new Color(0.58f, 0.42f, 0.28f), new Color(0.64f, 0.56f, 0.44f),
                new Color(0.42f, 0.28f, 0.22f), new Color(0.72f, 0.62f, 0.48f), new Color(0.46f, 0.34f, 0.24f));
            AddFacade("downtown", new Color(0.52f, 0.28f, 0.22f), new Color(0.62f, 0.56f, 0.48f), new Color(0.40f, 0.38f, 0.40f),
                new Color(0.70f, 0.60f, 0.46f), new Color(0.34f, 0.30f, 0.32f), new Color(0.56f, 0.40f, 0.28f));
            AddFacade("motel", new Color(0.82f, 0.68f, 0.50f), new Color(0.62f, 0.72f, 0.70f), new Color(0.80f, 0.56f, 0.50f),
                new Color(0.74f, 0.72f, 0.60f), new Color(0.56f, 0.62f, 0.72f), new Color(0.86f, 0.76f, 0.62f));
            AddFacade("waterfront", new Color(0.30f, 0.38f, 0.42f), new Color(0.42f, 0.30f, 0.24f), new Color(0.26f, 0.34f, 0.38f),
                new Color(0.50f, 0.46f, 0.40f), new Color(0.36f, 0.44f, 0.46f), new Color(0.44f, 0.34f, 0.28f));
            AddFacade("industrial", new Color(0.40f, 0.24f, 0.20f), new Color(0.34f, 0.38f, 0.42f), new Color(0.44f, 0.30f, 0.22f),
                new Color(0.28f, 0.30f, 0.32f), new Color(0.50f, 0.36f, 0.26f), new Color(0.30f, 0.30f, 0.32f));
            AddFacade("suburb", new Color(0.78f, 0.80f, 0.74f), new Color(0.70f, 0.60f, 0.50f), new Color(0.80f, 0.76f, 0.64f),
                new Color(0.64f, 0.70f, 0.76f), new Color(0.74f, 0.66f, 0.56f), new Color(0.68f, 0.74f, 0.66f));
            AddFacade("financial", new Color(0.14f, 0.24f, 0.36f), new Color(0.20f, 0.30f, 0.42f), new Color(0.30f, 0.34f, 0.40f),
                new Color(0.12f, 0.20f, 0.30f), new Color(0.38f, 0.44f, 0.50f), new Color(0.18f, 0.28f, 0.40f));
        }

        private void AddFacade(string theme, params Color[] colors)
        {
            Material[] mats = new Material[colors.Length];
            bool glass = theme == "financial";
            TownSurface surface = TownBuildingKit.SurfaceForTheme(theme);
            float tiling = TownBuildingKit.TilingForSurface(surface);
            for (int i = 0; i < colors.Length; i++)
            {
                mats[i] = Lit(ShaderOf(), colors[i], glass ? 0.55f : 0.06f, glass ? 0.86f : 0.30f);
                if (!glass) TownTextureLibrary.Apply(mats[i], surface, tiling);
            }
            _facades[theme] = mats;
        }

        /// <summary>Depth-tested label material (Underlord/TextDepth, ZTest LEqual) for every TextMesh this builder
        /// creates: the stock font material draws through geometry. Null when the shader is missing.</summary>
        private static Material TextDepthMat(Font font, List<Material> owned)
        {
            if (font == null) return null;
            Shader sh = null;
            try { sh = Shader.Find("Underlord/TextDepth"); } catch (Exception) { sh = null; }
            if (sh == null) return null;
            Material m = new Material(sh);
            if (font.material != null)
            {
                m.mainTexture = font.material.mainTexture;
                if (m.HasProperty("_TextureRgb")) m.SetFloat("_TextureRgb", 0f);
                if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            }
            if (owned != null) owned.Add(m);
            return m;
        }

        private Shader _cachedLit;
        private Shader ShaderOf()
        {
            if (_cachedLit == null)
            {
                _cachedLit = Shader.Find("Universal Render Pipeline/Lit");
                if (_cachedLit == null) _cachedLit = Shader.Find("Standard");
            }
            return _cachedLit;
        }

        private Material Lit(Shader shader, Color color, float metallic, float smoothness)
        {
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            _owned.Add(m);
            return m;
        }

        private Material Glow(Shader shader, Color baseCol, Color emCol)
        {
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emCol);
            _owned.Add(m);
            return m;
        }

        // ------------------------------------------------------------------ Main Street opens into the new town

        private static readonly string[] AuthoredBoundaryObjects =
        {
            "Boundary_West_RoadBarrier", "Boundary_East_RoadBarrier",
            "Boundary_North", "Boundary_South",
            "Boundary_West_LotA", "Boundary_West_LotB",
            "Boundary_East_LotA", "Boundary_East_LotB"
        };

        private void OpenMainStreetBarriers()
        {
            // The authored block was sealed by eight concrete boundary walls (2 x 1 m road barriers at the
            // Main Street ends + 2.4 m walls along all four sides). The base town is now the expanded Grand
            // Town: Main Street continues west into Downtown and east into Motel Row, and the back of the
            // block opens onto the Old Town ring, so all eight boundary objects (and their colliders) are
            // removed. Nothing else from the authored block is touched.
            for (int i = 0; i < AuthoredBoundaryObjects.Length; i++)
            {
                GameObject wall = GameObject.Find(AuthoredBoundaryObjects[i]);
                if (wall != null) Destroy(wall);
            }
        }

        // ------------------------------------------------------------------ ground / streets

        private void BuildGround()
        {
            TownRect wb = _layout.worldBounds;
            const float margin = 14f;
            float x0 = wb.minX - margin, x1 = wb.maxX + margin;
            float z0 = wb.minZ - margin, z1 = wb.maxZ + margin;
            const float h = 0.5f;
            float cy = GroundTopY - h * 0.5f;
            // ONE full-world ground slab: worldBounds grown by 14 m, top exactly GroundTopY. The old
            // authored ground (Ground_Dust) is hidden by BaseTownRework and the dissolved old block is now
            // ordinary town (Main St, South/North Street, Founders/Center/East Avenue, rework sites), so the ground spans it all.
            Box(_root, "Grand_ground", new Vector3((x0 + x1) * 0.5f, cy, (z0 + z1) * 0.5f),
                new Vector3(x1 - x0, h, z1 - z0), _ground, true);
        }

        private Transform _streetsRoot, _propsRoot, _buildingsRoot, _placesRoot, _gatesRoot;

        private void BuildStreets()
        {
            _streetsRoot = Group("Grand_Streets");
            _propsRoot = Group("Grand_StreetProps");
            List<StreetSpec> streets = _layout.streets;
            // Asphalt (top exactly RoadTopY) + dashes + lamps + name signs. No two road slabs overlap:
            // east-west slabs are cut at every crossing north-south slab's asphalt rect (the NS slab owns the
            // intersection square), so junctions never z-fight two coplanar asphalt surfaces.
            for (int i = 0; i < streets.Count; i++)
            {
                StreetSpec s = streets[i];
                BuildRoadSlabs(s, streets);
                if (s.kind != StreetKind.Alley) BuildDashes(s);
                BuildLamps(s);
                BuildStreetSign(s);
            }
            // Raised sidewalks (top exactly SidewalkTopY), cut at every crossing street's full zone
            // (that street's asphalt + both of its sidewalk bands) so no slab crosses a road or overlaps another slab.
            for (int i = 0; i < streets.Count; i++) BuildSidewalkStrips(streets[i], streets);
            // The full-zone cuts leave the W x W square between the two sidewalk bands at each corner bare;
            // one sidewalk pad per corner closes it (no overlap with any strip, see BuildCornerPaving).
            BuildCornerPaving(streets);
        }

        /// <summary>Asphalt slab(s) for one street, top exactly RoadTopY, never overlapping another road slab:
        /// east-west streets are cut at every crossing north-south street's asphalt rect (that street's full
        /// slab owns the intersection square); north-south streets keep their full rect.</summary>
        private void BuildRoadSlabs(StreetSpec s, List<StreetSpec> streets)
        {
            string roadName = "Road_" + CleanName(s.name);
            if (!s.eastWest)
            {
                Slab(_streetsRoot, roadName, s.rect.CenterX, s.rect.CenterZ, s.rect.Width, s.rect.Depth, RoadTopY, _asphalt, true);
                return;
            }
            List<float[]> spans = new List<float[]> { new float[] { s.rect.minX, s.rect.maxX } };
            for (int j = 0; j < streets.Count; j++)
            {
                StreetSpec o = streets[j];
                if (ReferenceEquals(o, s) || o.eastWest) continue;
                if (o.rect.minZ >= s.rect.maxZ || o.rect.maxZ <= s.rect.minZ) continue; // does not cross this street
                spans = Subtract(spans, o.rect.minX, o.rect.maxX);
                if (spans.Count == 0) break;
            }
            int k = 0;
            for (int i = 0; i < spans.Count; i++)
            {
                float p0 = spans[i][0], p1 = spans[i][1];
                if (p1 - p0 < 0.05f) continue;
                string nm = k == 0 ? roadName : roadName + "_" + k;
                Slab(_streetsRoot, nm, (p0 + p1) * 0.5f, s.rect.CenterZ, p1 - p0, s.rect.Depth, RoadTopY, _asphalt, true);
                k++;
            }
        }

        /// <summary>One SidewalkWidth x SidewalkWidth sidewalk pad (top SidewalkTopY) in each of the four corners
        /// of every intersection. The sidewalk strips are cut at the crossing street's full zone, so the square
        /// between the two bands (crossing street's side band x this street's side band) is uncovered; the pad
        /// fills exactly that square, so it overlaps none of the strips and no bare-ground hole is left at corners.</summary>
        private void BuildCornerPaving(List<StreetSpec> streets)
        {
            int n = 0;
            for (int i = 0; i < streets.Count; i++)
            {
                StreetSpec s = streets[i];
                if (!s.eastWest) continue;
                for (int j = 0; j < streets.Count; j++)
                {
                    StreetSpec o = streets[j];
                    if (o.eastWest) continue;
                    if (o.rect.minZ >= s.rect.maxZ || o.rect.maxZ <= s.rect.minZ) continue;
                    if (o.rect.minX >= s.rect.maxX || o.rect.maxX <= s.rect.minX) continue;
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        float x0 = sx < 0 ? o.rect.minX - SidewalkWidth : o.rect.maxX;
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            float z0 = sz < 0 ? s.rect.minZ - SidewalkWidth : s.rect.maxZ;
                            // Where two same-axis streets of different widths meet at a crossing (wider asphalt beside a
                            // narrower street's band) the corner square would stick into the other road's asphalt: skip
                            // that pad instead of overlapping a road slab.
                            bool hitsRoad = false;
                            for (int k = 0; k < streets.Count && !hitsRoad; k++)
                            {
                                TownRect sr = streets[k].rect;
                                if (x0 < sr.maxX - 0.001f && x0 + SidewalkWidth > sr.minX + 0.001f
                                    && z0 < sr.maxZ - 0.001f && z0 + SidewalkWidth > sr.minZ + 0.001f) hitsRoad = true;
                            }
                            if (hitsRoad) continue;
                            Slab(_streetsRoot, "WalkCorner_" + n, x0 + SidewalkWidth * 0.5f, z0 + SidewalkWidth * 0.5f,
                                SidewalkWidth, SidewalkWidth, SidewalkTopY, _sidewalk, true);
                            n++;
                        }
                    }
                }
            }
        }

        /// <summary>Box resting on the grand ground top (GroundTopY) with its top surface at exactly topY.</summary>
        private static void Slab(Transform parent, string name, float cx, float cz, float w, float d, float topY, Material mat, bool keepCollider)
        {
            float h = topY - GroundTopY;
            Box(parent, name, new Vector3(cx, GroundTopY + h * 0.5f, cz), new Vector3(w, h, d), mat, keepCollider);
        }

        private void BuildSidewalkStrips(StreetSpec s, List<StreetSpec> streets)
        {
            // Zone of s including its own sidewalk bands (used to test whether a perpendicular street crosses).
            float sx0 = s.eastWest ? s.rect.minX : s.rect.minX - SidewalkWidth;
            float sx1 = s.eastWest ? s.rect.maxX : s.rect.maxX + SidewalkWidth;
            float sz0 = s.eastWest ? s.rect.minZ - SidewalkWidth : s.rect.minZ;
            float sz1 = s.eastWest ? s.rect.maxZ + SidewalkWidth : s.rect.maxZ;
            // Along the running axis the strips span the street length; across it there are two bands
            // (low side: [min - W, min], high side: [max, max + W]).
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            List<float[]> spans = new List<float[]> { new float[] { a0, a1 } };
            for (int j = 0; j < streets.Count; j++)
            {
                StreetSpec o = streets[j];
                if (ReferenceEquals(o, s)) continue;
                if (o.eastWest == s.eastWest) continue; // parallel streets never cross
                // Cut interval along s's running axis = the crossing street's full zone on that axis:
                //   s runs along X (eastWest) -> crossing o runs along Z at x = o.centerCoord: [o.minX - W, o.maxX + W]
                //   s runs along Z             -> crossing o runs along X at z = o.centerCoord: [o.minZ - W, o.maxZ + W]
                float oa0, oa1;
                if (s.eastWest) { oa0 = o.rect.minX - SidewalkWidth; oa1 = o.rect.maxX + SidewalkWidth; }
                else { oa0 = o.rect.minZ - SidewalkWidth; oa1 = o.rect.maxZ + SidewalkWidth; }
                // Only cut where the crossing street's zone on the other axis actually overlaps s's zone.
                bool crosses;
                if (s.eastWest)
                {
                    float oLo = o.rect.minZ - SidewalkWidth, oHi = o.rect.maxZ + SidewalkWidth;
                    crosses = oLo < sz1 + 0.01f && oHi > sz0 - 0.01f;
                }
                else
                {
                    float oLo = o.rect.minX - SidewalkWidth, oHi = o.rect.maxX + SidewalkWidth;
                    crosses = oLo < sx1 + 0.01f && oHi > sx0 - 0.01f;
                }
                if (crosses) spans = Subtract(spans, oa0, oa1);
                if (spans.Count == 0) break;
            }
            for (int k = 0; k < spans.Count; k++)
            {
                float p0 = spans[k][0], p1 = spans[k][1];
                if (p1 - p0 < 0.5f) continue;
                for (int side = 0; side < 2; side++)
                {
                    float bandLo = side == 0 ? (s.eastWest ? s.rect.minZ - SidewalkWidth : s.rect.minX - SidewalkWidth)
                                             : (s.eastWest ? s.rect.maxZ : s.rect.maxX);
                    float bandHi = bandLo + SidewalkWidth;
                    float x0, x1, z0, z1;
                    if (s.eastWest) { x0 = p0; x1 = p1; z0 = bandLo; z1 = bandHi; }
                    else { x0 = bandLo; x1 = bandHi; z0 = p0; z1 = p1; }
                    string nm = "Walk_" + CleanName(s.name) + "_" + k + "_" + side;
                    Slab(_streetsRoot, nm, (x0 + x1) * 0.5f, (z0 + z1) * 0.5f, x1 - x0, z1 - z0, SidewalkTopY, _sidewalk, true);
                }
            }
        }

        private static List<float[]> Subtract(List<float[]> spans, float cutA, float cutB)
        {
            List<float[]> res = new List<float[]>();
            for (int i = 0; i < spans.Count; i++)
            {
                float a = spans[i][0], b = spans[i][1];
                if (cutB <= a || cutA >= b) { res.Add(new float[] { a, b }); continue; }
                if (cutA > a + 0.01f) res.Add(new float[] { a, cutA });
                if (cutB < b - 0.01f) res.Add(new float[] { cutB, b });
            }
            return res;
        }

        // True when (x, z) falls inside another street's zone (asphalt + its sidewalk bands + pad). Used so
        // lamps and street signs are never placed on a corner where the sidewalk strips were cut.
        private static bool InOtherStreetZone(StreetSpec self, float x, float z, float pad, List<StreetSpec> streets)
        {
            for (int i = 0; i < streets.Count; i++)
            {
                StreetSpec o = streets[i];
                if (ReferenceEquals(o, self)) continue;
                float w = SidewalkWidth + pad;
                if (x > o.rect.minX - w && x < o.rect.maxX + w && z > o.rect.minZ - w && z < o.rect.maxZ + w) return true;
            }
            return false;
        }

        private void BuildDashes(StreetSpec s)
        {
            // Double-yellow centre line: two yellow strips either side of the centre line, dashed, skipping every
            // crossing street's full zone (asphalt + both sidewalk bands) so no line runs through an intersection.
            const float dashLen = 2.6f, gap = 4.6f, thick = 0.09f, offset = 0.11f;
            float y = RoadTopY + 0.002f; // 4 cm tall strip: top exactly 22 mm proud of the asphalt, 18 mm embedded (never floats / never z-fights at distance)
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            float c = s.centerCoord;
            int n = 0;
            for (float p = a0 + gap; p + dashLen <= a1 - gap; p += dashLen + gap)
            {
                float mid = p + dashLen * 0.5f;
                if (InCrossingZone(s, mid - dashLen * 0.5f, mid + dashLen * 0.5f, c, _layout.streets)) continue;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 pos = s.eastWest ? new Vector3(mid, y, c + side * offset) : new Vector3(c + side * offset, y, mid);
                    Vector3 size = s.eastWest ? new Vector3(dashLen, 0.04f, thick) : new Vector3(thick, 0.04f, dashLen);
                    Box(_propsRoot, "Dash_" + CleanName(s.name) + "_" + n + (side < 0 ? "_L" : "_R"), pos, size, _lineYellow, false);
                }
                n++;
            }
        }

        // True when the along-axis span [along0, along1] of self crosses another (perpendicular) street's zone
        // (asphalt + sidewalk bands) at perpendicular coordinate perp.
        private static bool InCrossingZone(StreetSpec self, float along0, float along1, float perp, List<StreetSpec> streets)
        {
            for (int i = 0; i < streets.Count; i++)
            {
                StreetSpec o = streets[i];
                if (ReferenceEquals(o, self) || o.eastWest == self.eastWest) continue;
                float lo, hi, pLo, pHi;
                if (self.eastWest)
                {
                    lo = o.rect.minX - SidewalkWidth; hi = o.rect.maxX + SidewalkWidth;
                    pLo = o.rect.minZ - SidewalkWidth; pHi = o.rect.maxZ + SidewalkWidth;
                }
                else
                {
                    lo = o.rect.minZ - SidewalkWidth; hi = o.rect.maxZ + SidewalkWidth;
                    pLo = o.rect.minX - SidewalkWidth; pHi = o.rect.maxX + SidewalkWidth;
                }
                if (perp < pLo || perp > pHi) continue;
                if (along1 > lo && along0 < hi) return true;
            }
            return false;
        }

        private void BuildLamps(StreetSpec s)
        {
            if (s.kind == StreetKind.Alley) return;
            const float spacing = 30f;
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            int n = 0;
            for (float p = a0 + 12f; p + 6f <= a1; p += spacing)
            {
                int side = (n & 1) == 0 ? 1 : -1;
                float off = side * (s.width * 0.5f + 0.9f);
                float x = s.eastWest ? p : s.centerCoord + off;
                float z = s.eastWest ? s.centerCoord + off : p;
                if (InOtherStreetZone(s, x, z, 0.6f, _layout.streets)) continue; // crossing corner: no sidewalk there
                BuildLamp(new Vector3(x, SidewalkTopY, z), n, s.eastWest, side);
                n++;
            }
        }

        private void BuildLamp(Vector3 basePos, int idx, bool ew, int side)
        {
            Transform g = Group(_propsRoot, "Lamp_" + CleanName(ew ? "ew" : "ns") + "_" + basePos.x.ToString("0", CultureInfo.InvariantCulture) + "_" + basePos.z.ToString("0", CultureInfo.InvariantCulture) + "_" + idx).transform;
            g.position = basePos;
            // High-poly lamp: tapered smooth base + 16-sided smooth pole + beveled arm + steady warm glow head.
            GameObject ped = TownMeshKit.MeshObject("LampBase", TownMeshKit.TaperedCylinder(16, 0.72f), _lampPost, g);
            if (ped != null) { ped.transform.localPosition = new Vector3(0f, 0.28f, 0f); ped.transform.localScale = new Vector3(0.36f, 0.56f, 0.36f); }
            GameObject pole = TownMeshKit.MeshObject("Pole", TownMeshKit.SmoothCylinder(16), _lampPost, g);
            if (pole != null) { pole.transform.localPosition = new Vector3(0f, 2.30f, 0f); pole.transform.localScale = new Vector3(0.13f, 4.6f, 0.13f); }
            // arm reaches toward the road: +Z/-Z for EW streets, +X/-X for NS streets (side = lamp side)
            float reach = 1.0f * -side;
            Vector3 arm = ew ? new Vector3(0f, 4.55f, reach) : new Vector3(reach, 4.55f, 0f);
            Vector3 armSize = ew ? new Vector3(0.10f, 0.10f, 1.0f) : new Vector3(1.0f, 0.10f, 0.10f);
            Box(g, "Arm", new Vector3(arm.x * 0.5f, arm.y, arm.z * 0.5f), armSize, _lampPost, false);
            Box(g, "Bulb", arm, new Vector3(0.42f, 0.16f, 0.42f), _lampGlow, false);
        }

        private void BuildStreetSign(StreetSpec s)
        {
            // Street-name plate on a thin post at the sidewalk back edge, readable along the street.
            if (_font == null || string.IsNullOrEmpty(s.name)) return;
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            float off = s.width * 0.5f + 1.0f;
            float px = 0f, pz = 0f;
            bool found = false;
            for (float q = a0 + 8f; q <= a1 - 6f; q += 4f)
            {
                float x = s.eastWest ? q : s.centerCoord + off;
                float z = s.eastWest ? s.centerCoord + off : q;
                if (InOtherStreetZone(s, x, z, 0.8f, _layout.streets)) continue;
                px = x; pz = z; found = true; break;
            }
            if (!found) return;
            Transform g = Group(_propsRoot, "StreetSign_" + CleanName(s.name)).transform;
            g.position = new Vector3(px, SidewalkTopY, pz);
            Box(g, "Pole", new Vector3(0f, 1.55f, 0f), new Vector3(0.08f, 3.1f, 0.08f), _lampPost, false);
            // Short, slightly wider darker-teal grime band hugging the pole base (0.22 m tall, 0.115 m square).
            Box(g, "PoleGrime", new Vector3(0f, 0.11f, 0f), new Vector3(0.115f, 0.22f, 0.115f), _poleGrime, false);
            // Painted street-name blade behind the floating text: oxidized teal box (~0.36 m per character + 0.30 m
            // padding long, 0.52 m tall, 0.06 m thick) with a slightly larger cream border box behind it (0.05 m
            // thick, so the green face stays 5 mm proud and the cream reads as a frame around the blade).
            float bladeLen = 0.36f * s.name.Length + 0.30f;
            const float bladeY = 3.0f;
            if (s.eastWest)
            {
                Box(g, "BladeBorder", new Vector3(0f, bladeY, 0f), new Vector3(bladeLen + 0.08f, 0.60f, 0.05f), _lineWhite, false);
                Box(g, "Blade", new Vector3(0f, bladeY, 0f), new Vector3(bladeLen, 0.52f, 0.06f), _bladeMat, false);
            }
            else
            {
                Box(g, "BladeBorder", new Vector3(0f, bladeY, 0f), new Vector3(0.05f, 0.60f, bladeLen + 0.08f), _lineWhite, false);
                Box(g, "Blade", new Vector3(0f, bladeY, 0f), new Vector3(0.06f, 0.52f, bladeLen), _bladeMat, false);
            }
            GameObject go = new GameObject("StreetName");
            go.transform.SetParent(g, false);
            // Text mesh sits 1 cm proud of the blade face on the side it reads from (local -Z after the yaw below).
            go.transform.localPosition = new Vector3(0f, bladeY, -0.04f);
            // TextMesh reads from its local -Z side: EW street -> plane faces +/-X (yaw 90, read heading east);
            // NS street -> plane faces +/-Z (yaw 0, read heading north).
            go.transform.localRotation = Quaternion.Euler(0f, s.eastWest ? 90f : 0f, 0f);
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = s.name.ToUpperInvariant();
            tm.font = _font;
            tm.fontSize = 48;
            tm.characterSize = 0.09f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.88f, 0.86f, 0.76f, 0.96f);   // cream #E0DBC2
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = _textMat != null ? _textMat : _font.material;
        }

        // ------------------------------------------------------------------ places

        private void BuildPlaces()
        {
            _placesRoot = Group("Grand_Places");
            for (int i = 0; i < _layout.places.Count; i++)
            {
                TownPlaceSpec p = _layout.places[i];
                TownRect r = p.rect;
                switch (p.kind)
                {
                    case PlaceKind.Plaza:
                        Slab(_placesRoot, "Plaza_" + p.id, r.CenterX, r.CenterZ, r.Width, r.Depth, PlazaTopY, _plaza, true);
                        Box(_placesRoot, "PlazaRim_" + p.id, new Vector3(r.CenterX, PlazaTopY + 0.02f, r.minZ + 0.4f), new Vector3(r.Width, 0.14f, 0.5f), _trim, false);
                        Box(_placesRoot, "PlazaRimN_" + p.id, new Vector3(r.CenterX, PlazaTopY + 0.02f, r.maxZ - 0.4f), new Vector3(r.Width, 0.14f, 0.5f), _trim, false);
                        Cyl(_placesRoot, "Fountain_" + p.id, new Vector3(r.CenterX, 0.30f, r.CenterZ), new Vector3(2.6f, 0.30f, 2.6f), _trim);
                        Cyl(_placesRoot, "FountainWater_" + p.id, new Vector3(r.CenterX, 0.56f, r.CenterZ), new Vector3(2.1f, 0.05f, 2.1f), _water);
                        Cyl(_placesRoot, "FountainJet_" + p.id, new Vector3(r.CenterX, 0.95f, r.CenterZ), new Vector3(0.22f, 0.45f, 0.22f), _water);
                        break;
                    case PlaceKind.Park:
                        Slab(_placesRoot, "Park_" + p.id, r.CenterX, r.CenterZ, r.Width, r.Depth, ParkTopY, LitGreen(), true);
                        for (int t = 0; t < 9; t++)
                        {
                            float tx = r.minX + 5f + (t % 3) * ((r.Width - 10f) * 0.5f);
                            float tz = r.minZ + 5f + (t / 3) * ((r.Depth - 10f) * 0.5f);
                            Tree(new Vector3(tx, ParkTopY, tz), t);
                        }
                        break;
                    case PlaceKind.Water:
                        // Top at WaterTopY (0.01): below RoadTopY so the streets that run into the bay pass over it.
                        Slab(_placesRoot, "Water_" + p.id, r.CenterX, r.CenterZ, r.Width, r.Depth, WaterTopY, _water, false);
                        break;
                    case PlaceKind.Pier:
                        Slab(_placesRoot, "Pier_" + p.id, r.CenterX, r.CenterZ, r.Width, r.Depth, PierTopY, _plank, true);
                        for (int k = 0; k < 4; k++)
                        {
                            float pz = r.minZ + 4f + k * ((r.Depth - 8f) / 3f);
                            Cyl(_placesRoot, "PierPostL_" + p.id + "_" + k, new Vector3(r.minX + 0.5f, 0.25f, pz), new Vector3(0.3f, 0.5f, 0.3f), _plank);
                            Cyl(_placesRoot, "PierPostR_" + p.id + "_" + k, new Vector3(r.maxX - 0.5f, 0.25f, pz), new Vector3(0.3f, 0.5f, 0.3f), _plank);
                        }
                        break;
                }
            }
        }

        private Material _green;
        private Material LitGreen()
        {
            if (_green == null)
            {
                _green = Lit(ShaderOf(), new Color(0.22f, 0.36f, 0.17f), 0.02f, 0.18f);   // park grass Heartland olive
                TownTextureLibrary.Apply(_green, TownSurface.Grass, 8f);
            }
            return _green;
        }

        private Material _barkMat, _foliageMat, _foliageMat2;
        private void Tree(Vector3 pos, int idx, Transform parent = null)
        {
            // Hybrid tree: smooth tapered trunk + faceted low-poly icosphere crown (4 cached variants, flat-shaded),
            // two muted greens alternating by index.
            if (_barkMat == null)
            {
                _barkMat = Lit(ShaderOf(), new Color(0.18f, 0.14f, 0.10f), 0.02f, 0.18f);   // bark #2E241A
                TownTextureLibrary.Apply(_barkMat, TownSurface.Wood, 2f);
            }
            if (_foliageMat == null) _foliageMat = Lit(ShaderOf(), new Color(0.26f, 0.40f, 0.17f), 0.02f, 0.16f);   // sunlit olive #42662B
            if (_foliageMat2 == null) _foliageMat2 = Lit(ShaderOf(), new Color(0.33f, 0.48f, 0.21f), 0.02f, 0.16f); // sunlit sage #547A36
            Transform par = parent != null ? parent : _propsRoot;
            float h = 2.4f + (idx % 3) * 0.5f;
            string tag = idx + "_" + pos.x.ToString("0", CultureInfo.InvariantCulture) + "_" + pos.z.ToString("0", CultureInfo.InvariantCulture);
            GameObject trunk = TownMeshKit.MeshObject("TreeTrunk_" + tag, TownMeshKit.TaperedCylinder(12, 0.62f), _barkMat, par);
            if (trunk != null) { trunk.transform.localPosition = pos + new Vector3(0f, h * 0.5f, 0f); trunk.transform.localScale = new Vector3(0.34f, h, 0.34f); }
            GameObject crown = TownMeshKit.MeshObject("TreeCrown_" + tag, TownMeshKit.FacetedIcoSphere(1, idx % 4), (idx & 1) == 0 ? _foliageMat : _foliageMat2, par);
            if (crown != null) { crown.transform.localPosition = pos + new Vector3(0f, h + 0.78f, 0f); crown.transform.localScale = new Vector3(2.6f, 2.2f, 2.6f); }
        }

        // ------------------------------------------------------------------ pocket lots (optional plan field)

        private Transform _pocketRoot;

        private void BuildPockets()
        {
            _pocketRoot = Group("Grand_Pockets");
            _pocketCount = 0;
            List<TownPocketSpec> pockets = _layout.pocketLots;
            if (pockets == null) return;
            for (int i = 0; i < pockets.Count; i++)
            {
                TownPocketSpec pk = pockets[i];
                if (pk == null) continue;
                TownRect r = pk.rect;
                if (r.Width < 4f || r.Depth < 4f) continue;
                string kind = pk.kind ?? "";
                // "parking" is tested first: it contains "park".
                if (kind.IndexOf("parking", StringComparison.OrdinalIgnoreCase) >= 0) { BuildParkingPocket(i, r); _pocketCount++; }
                else if (kind.IndexOf("park", StringComparison.OrdinalIgnoreCase) >= 0) { BuildParkPocket(i, r); _pocketCount++; }
            }
        }

        /// <summary>Parking court: asphalt slab (top exactly RoadTopY) + white stall lines along both long sides + low timber fence posts.</summary>
        private void BuildParkingPocket(int idx, TownRect r)
        {
            string id = idx.ToString(CultureInfo.InvariantCulture);
            Slab(_pocketRoot, "PocketParking_" + id, r.CenterX, r.CenterZ, r.Width, r.Depth, RoadTopY, _asphalt, true);
            bool ew = r.Width >= r.Depth;
            float longLen = ew ? r.Width : r.Depth;
            float shortLen = ew ? r.Depth : r.Width;
            const float stall = 2.8f, maxStallDepth = 2.3f;
            // stalls on both long sides with a centre aisle: on narrow courts the stalls shorten so the aisle stays usable
            float aisle = Mathf.Min(5.5f, Mathf.Max(2.6f, shortLen - 2f * maxStallDepth));
            float stallDepth = Mathf.Min(maxStallDepth, Mathf.Max(1.5f, (shortLen - aisle) * 0.5f));
            int count = Mathf.Clamp(Mathf.FloorToInt((longLen - 1.0f) / stall), 1, 7);
            float first = -count * stall * 0.5f;
            float y = RoadTopY + 0.002f; // 4 cm tall strip: 22 mm proud of the asphalt (same as the centre dashes)
            float off = shortLen * 0.5f - stallDepth * 0.5f - 0.25f;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k <= count; k++)
                {
                    float a = first + k * stall;
                    Vector3 pos = ew ? new Vector3(r.CenterX + a, y, r.CenterZ + side * off) : new Vector3(r.CenterX + side * off, y, r.CenterZ + a);
                    Vector3 size = ew ? new Vector3(0.12f, 0.04f, stallDepth) : new Vector3(stallDepth, 0.04f, 0.12f);
                    Box(_pocketRoot, "StallLine_" + id + "_" + side + "_" + k, pos, size, _lineWhite, false);
                }
            }
            // low timber fence: posts along both long edges + one rail per side
            int posts = Mathf.Clamp(Mathf.RoundToInt(longLen / 4.5f), 2, 7);
            float edge = shortLen * 0.5f - 0.14f;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < posts; k++)
                {
                    float a = -longLen * 0.5f + 0.25f + (longLen - 0.5f) * k / Mathf.Max(1, posts - 1);
                    Vector3 pos = ew ? new Vector3(r.CenterX + a, RoadTopY + 0.475f, r.CenterZ + side * edge) : new Vector3(r.CenterX + side * edge, RoadTopY + 0.475f, r.CenterZ + a);
                    Box(_pocketRoot, "PocketPost_" + id + "_" + side + "_" + k, pos, new Vector3(0.11f, 0.95f, 0.11f), _plank, false);
                }
                Vector3 railPos = ew ? new Vector3(r.CenterX, RoadTopY + 0.58f, r.CenterZ + side * edge) : new Vector3(r.CenterX + side * edge, RoadTopY + 0.58f, r.CenterZ);
                Vector3 railSize = ew ? new Vector3(longLen - 0.5f, 0.08f, 0.07f) : new Vector3(0.07f, 0.08f, longLen - 0.5f);
                Box(_pocketRoot, "PocketRail_" + id + "_" + side, railPos, railSize, _plank, false);
            }
        }

        /// <summary>Pocket park: grass slab (top 0.05) + concrete cross path + 3-6 trees + 1-2 benches.</summary>
        private void BuildParkPocket(int idx, TownRect r)
        {
            string id = idx.ToString(CultureInfo.InvariantCulture);
            const float top = 0.05f;
            Slab(_pocketRoot, "PocketPark_" + id, r.CenterX, r.CenterZ, r.Width, r.Depth, top, LitGreen(), true);
            // cross path: two concrete strips meeting at the centre, 1.5 cm proud of the grass
            Box(_pocketRoot, "PocketPathEW_" + id, new Vector3(r.CenterX, top + 0.005f, r.CenterZ), new Vector3(r.Width - 0.6f, 0.03f, 1.5f), _sidewalk, false);
            Box(_pocketRoot, "PocketPathNS_" + id, new Vector3(r.CenterX, top + 0.005f, r.CenterZ), new Vector3(1.5f, 0.03f, r.Depth - 0.6f), _sidewalk, false);
            int trees = 3 + (idx % 4);
            for (int t = 0; t < trees; t++)
            {
                int qx = (t & 1) == 0 ? -1 : 1;
                int qz = (t & 2) == 0 ? -1 : 1;
                float fx = 0.24f + 0.12f * ((t / 2) % 2);
                float fz = 0.24f + 0.12f * ((t / 4) % 2);
                float tx = r.CenterX + qx * r.Width * fx;
                float tz = r.CenterZ + qz * r.Depth * fz;
                Tree(new Vector3(tx, top, tz), 100 + idx * 8 + t, _pocketRoot);
            }
            int benches = 1 + (idx & 1);
            for (int b = 0; b < benches; b++)
            {
                float bx = b == 0 ? r.CenterX - r.Width * 0.24f : r.CenterX + r.Width * 0.24f;
                float bz = r.CenterZ + (b == 0 ? 1.35f : -1.35f);
                Box(_pocketRoot, "PocketBenchSeat_" + id + "_" + b, new Vector3(bx, top + 0.44f, bz), new Vector3(1.8f, 0.10f, 0.52f), _plank, false);
                Box(_pocketRoot, "PocketBenchBack_" + id + "_" + b, new Vector3(bx, top + 0.78f, bz + 0.24f), new Vector3(1.8f, 0.50f, 0.08f), _plank, false);
                for (int l = -1; l <= 1; l += 2)
                    Box(_pocketRoot, "PocketBenchLeg_" + id + "_" + b + "_" + l, new Vector3(bx + l * 0.74f, top + 0.22f, bz), new Vector3(0.10f, 0.44f, 0.46f), _iron, false);
            }
        }

        // ------------------------------------------------------------------ buildings (dense plan: kit archetypes)

        private void BuildBuildings()
        {
            _buildingsRoot = Group("Grand_Buildings");
            for (int i = 0; i < _layout.buildings.Count; i++)
            {
                TownBuildingLot b = _layout.buildings[i];
                TownRect r = b.rect;
                string theme = _layout.districts[b.districtIndex].themeId;
                // Per-building root at the lot centre, unrotated: the building kit adds its own "Kit" child frame
                // rotated by b.yaw so its local +Z faces the street.
                Transform g = Group(_buildingsRoot, "Bldg_" + i + "_" + theme).transform;
                g.position = new Vector3(r.CenterX, 0f, r.CenterZ);
                if (b.kind == TownLotKind.House)
                {
                    // HOUSE_KIT_HOOK (wired): real house lots (b.houseKey 1..64 -> Resources/Buildings/Houses/House_<key:00>).
                    // The house kit places the FBX (grounded, rotated by b.yaw) + yard dressing under this same
                    // positioned root g; when the model is missing it returns false and a grounded placeholder box
                    // keeps the lot solid.
                    if (!TownHouseKit.Build(g, b, _owned, i))
                    {
                        Material[] palette;
                        if (!_facades.TryGetValue(theme, out palette) || palette.Length == 0) palette = _facades["oldtown"];
                        Material facade = palette[Mathf.Abs(b.colorVariant) % palette.Length];
                        float h = Mathf.Max(3.2f, b.height);
                        Box(g, "HousePlaceholder", new Vector3(0f, (h + GroundTopY) * 0.5f, 0f),
                            new Vector3(r.Width, h - GroundTopY, r.Depth), facade, true);
                    }
                    continue;
                }
                TownBuildingKit.Build(g, b, theme, _owned, i);
            }
        }

        // ------------------------------------------------------------------ block fill (courts inside level-1 blocks)

        private Transform _courtRoot;

        // One street centre line for the block grid: c = centre coordinate, neg/pos = inner building edges
        // either side (asphalt edge + sidewalk band), lo/hi = extent along the running axis (merged over
        // collinear street segments such as the three Main St pieces).
        private struct BlockLine
        {
            public float c, neg, pos, lo, hi;
        }

        private static void AddLine(List<BlockLine> lines, StreetSpec s, bool ew)
        {
            float c = s.centerCoord;
            for (int i = 0; i < lines.Count; i++)
            {
                if (Mathf.Abs(lines[i].c - c) > 0.5f) continue;
                BlockLine l = lines[i];
                l.neg = Mathf.Min(l.neg, ew ? s.rect.minZ - SidewalkWidth : s.rect.minX - SidewalkWidth);
                l.pos = Mathf.Max(l.pos, ew ? s.rect.maxZ + SidewalkWidth : s.rect.maxX + SidewalkWidth);
                l.lo = Mathf.Min(l.lo, ew ? s.rect.minX : s.rect.minZ);
                l.hi = Mathf.Max(l.hi, ew ? s.rect.maxX : s.rect.maxZ);
                lines[i] = l;
                return;
            }
            BlockLine nl = new BlockLine();
            nl.c = c;
            nl.neg = ew ? s.rect.minZ - SidewalkWidth : s.rect.minX - SidewalkWidth;
            nl.pos = ew ? s.rect.maxZ + SidewalkWidth : s.rect.maxX + SidewalkWidth;
            nl.lo = ew ? s.rect.minX : s.rect.minZ;
            nl.hi = ew ? s.rect.maxX : s.rect.maxZ;
            lines.Add(nl);
        }

        /// <summary>
        /// Fills the leftover open courts inside the level-1 street grid so no bare ground shows between blocks
        /// (docs/team/town-quality-blueprint.md). Generic from the layout only: street centre lines give the
        /// block cells; every building, place, rework site, scheme lot, pocket lot and street zone is subtracted
        /// with a walkable margin; the free area is rasterised at 2 m and the largest free rectangles (>= 6 x 6 m,
        /// capped at 20 courts) become a parking court or a pocket lawn by hash(seed, court index). No service
        /// yards, dumpsters or pallets (round 3 clean look).
        /// </summary>
        private void BuildBlockFill()
        {
            _courtRoot = Group("Grand_BlockFill");
            _courtCount = 0;
            List<BlockLine> ns = new List<BlockLine>();
            List<BlockLine> ew = new List<BlockLine>();
            for (int i = 0; i < _layout.streets.Count; i++)
            {
                StreetSpec s = _layout.streets[i];
                if (s == null || s.kind == StreetKind.Alley) continue;
                AddLine(s.eastWest ? ew : ns, s, s.eastWest);
            }
            ns.Sort((a, b) => a.c.CompareTo(b.c));
            ew.Sort((a, b) => a.c.CompareTo(b.c));

            // Everything the courts must keep clear of.
            List<TownRect> blocked = new List<TownRect>();
            for (int i = 0; i < _layout.buildings.Count; i++) blocked.Add(_layout.buildings[i].rect);
            for (int i = 0; i < _layout.places.Count; i++) blocked.Add(_layout.places[i].rect);
            for (int i = 0; i < _layout.reworkSites.Count; i++) blocked.Add(_layout.reworkSites[i].rect);
            for (int i = 0; i < _layout.schemeLots.Count; i++) blocked.Add(_layout.schemeLots[i].rect);
            // pocket lots are rendered by BuildPockets: never build a court on top of one
            for (int i = 0; i < _layout.pocketLots.Count; i++) if (_layout.pocketLots[i] != null) blocked.Add(_layout.pocketLots[i].rect);
            for (int i = 0; i < _layout.streets.Count; i++)
            {
                StreetSpec s = _layout.streets[i];
                if (s == null) continue;
                blocked.Add(new TownRect(s.rect.minX - SidewalkWidth, s.rect.minZ - SidewalkWidth, s.rect.maxX + SidewalkWidth, s.rect.maxZ + SidewalkWidth));
            }
            const float margin = 1.0f;
            const float step = 2f;
            const int courtCap = 20;
            List<TownRect> ex = new List<TownRect>();
            for (int i = 0; i < blocked.Count; i++)
            {
                TownRect r = blocked[i];
                ex.Add(new TownRect(r.minX - margin, r.minZ - margin, r.maxX + margin, r.maxZ + margin));
            }

            for (int a = 0; a + 1 < ns.Count && _courtCount < courtCap; a++)
            {
                for (int b = 0; b + 1 < ew.Count && _courtCount < courtCap; b++)
                {
                    BlockLine w = ns[a], e = ns[a + 1], s = ew[b], n = ew[b + 1];
                    float x0 = w.pos, x1 = e.neg, z0 = s.pos, z1 = n.neg;
                    if (x1 - x0 < 8f || z1 - z0 < 8f) continue;
                    // the four bounding streets must actually run along this cell
                    if (s.lo > w.c || s.hi < e.c || n.lo > w.c || n.hi < e.c) continue;
                    if (w.lo > s.c || w.hi < n.c || e.lo > s.c || e.hi < n.c) continue;
                    int di = _layout.DistrictAtPoint((x0 + x1) * 0.5f, (z0 + z1) * 0.5f);
                    if (di < 0 || _layout.districts[di].unlockLevel > 1) continue; // level-1 districts only
                    FillBlockCell(x0, z0, x1, z1, ex, step, courtCap);
                }
            }
        }

        private void FillBlockCell(float x0, float z0, float x1, float z1, List<TownRect> ex, float step, int cap)
        {
            int nx = Mathf.FloorToInt((x1 - x0) / step);
            int nz = Mathf.FloorToInt((z1 - z0) / step);
            if (nx < 3 || nz < 3) return;
            bool[] free = new bool[nx * nz];
            for (int i = 0; i < nx; i++)
            {
                float cx0 = x0 + i * step, cx1 = cx0 + step;
                for (int j = 0; j < nz; j++)
                {
                    float cz0 = z0 + j * step, cz1 = cz0 + step;
                    bool ok = true;
                    for (int k = 0; k < ex.Count; k++)
                    {
                        TownRect r = ex[k];
                        if (cx0 < r.maxX && cx1 > r.minX && cz0 < r.maxZ && cz1 > r.minZ) { ok = false; break; }
                    }
                    free[i * nz + j] = ok;
                }
            }
            // Greedy: carve the largest all-free rectangle (>= 3 x 3 cells = 6 x 6 m, aspect at most 4:1) into a
            // court, mark its cells used, repeat until nothing large enough is left or the court cap is reached.
            int[] heights = new int[nx + 1];
            int[] stack = new int[nx + 1];
            while (_courtCount < cap)
            {
                for (int i = 0; i <= nx; i++) heights[i] = 0;
                int bi = -1, bj = -1, bw = 0, bh = 0, best = 0;
                for (int j = 0; j < nz; j++)
                {
                    for (int i = 0; i < nx; i++) heights[i] = free[i * nz + j] ? heights[i] + 1 : 0;
                    int sp = 0;
                    for (int i = 0; i <= nx; i++)
                    {
                        int hi = i == nx ? 0 : heights[i];
                        while (sp > 0 && heights[stack[sp - 1]] >= hi)
                        {
                            int h = heights[stack[--sp]];
                            int ww = sp == 0 ? i : i - stack[sp - 1] - 1;
                            if (h >= 3 && ww >= 3 && ww <= 4 * h && h <= 4 * ww)
                            {
                                int area = h * ww;
                                if (area > best)
                                {
                                    best = area; bw = ww; bh = h;
                                    bi = sp == 0 ? 0 : stack[sp - 1] + 1;
                                    bj = j - h + 1;
                                }
                            }
                        }
                        if (i < nx) stack[sp++] = i;
                    }
                }
                if (best < 9) break;
                for (int i = bi; i < bi + bw; i++)
                    for (int j = bj; j < bj + bh; j++) free[i * nz + j] = false;
                TownRect court = new TownRect(x0 + bi * step, z0 + bj * step, x0 + (bi + bw) * step, z0 + (bj + bh) * step);
                BuildCourt(court, _courtCount);
                _courtCount++;
            }
        }

        /// <summary>Deterministic court kind by hash(seed, court index): ~55 % parking court, ~45 % pocket lawn.</summary>
        private void BuildCourt(TownRect r, int idx)
        {
            unchecked
            {
                uint h = (uint)(TownSeed * 73856093) ^ (uint)(idx * 19349663);
                h ^= h >> 13; h *= 1274126177u; h ^= h >> 16;
                int roll = (int)(h % 100u);
                if (roll < 55) BuildCourtParking(r, idx);
                else BuildCourtLawn(r, idx);
            }
        }

        /// <summary>Parking court: asphalt slab (top exactly RoadTopY) + white stall lines along both long sides + low timber post/rail fence.</summary>
        private void BuildCourtParking(TownRect r, int idx)
        {
            string id = "C" + idx.ToString(CultureInfo.InvariantCulture);
            Slab(_courtRoot, "CourtParking_" + id, r.CenterX, r.CenterZ, r.Width, r.Depth, RoadTopY, _asphalt, true);
            bool ew = r.Width >= r.Depth;
            float longLen = ew ? r.Width : r.Depth;
            float shortLen = ew ? r.Depth : r.Width;
            const float stall = 2.8f, maxStallDepth = 2.3f;
            float aisle = Mathf.Min(5.5f, Mathf.Max(2.6f, shortLen - 2f * maxStallDepth));
            float stallDepth = Mathf.Min(maxStallDepth, Mathf.Max(1.5f, (shortLen - aisle) * 0.5f));
            int count = Mathf.Clamp(Mathf.FloorToInt((longLen - 1.0f) / stall), 1, 6);
            float first = -count * stall * 0.5f;
            float y = RoadTopY + 0.002f; // 4 cm tall strip: 22 mm proud of the asphalt (same as the centre line)
            float off = shortLen * 0.5f - stallDepth * 0.5f - 0.25f;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k <= count; k++)
                {
                    float a = first + k * stall;
                    Vector3 pos = ew ? new Vector3(r.CenterX + a, y, r.CenterZ + side * off) : new Vector3(r.CenterX + side * off, y, r.CenterZ + a);
                    Vector3 size = ew ? new Vector3(0.12f, 0.04f, stallDepth) : new Vector3(stallDepth, 0.04f, 0.12f);
                    Box(_courtRoot, "CourtStall_" + id + "_" + side + "_" + k, pos, size, _lineWhite, false);
                }
            }
            int posts = Mathf.Clamp(Mathf.RoundToInt(longLen / 4.5f), 2, 7);
            float edge = shortLen * 0.5f - 0.14f;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < posts; k++)
                {
                    float a = -longLen * 0.5f + 0.25f + (longLen - 0.5f) * k / Mathf.Max(1, posts - 1);
                    Vector3 pos = ew ? new Vector3(r.CenterX + a, RoadTopY + 0.475f, r.CenterZ + side * edge) : new Vector3(r.CenterX + side * edge, RoadTopY + 0.475f, r.CenterZ + a);
                    Box(_courtRoot, "CourtPost_" + id + "_" + side + "_" + k, pos, new Vector3(0.11f, 0.95f, 0.11f), _plank, false);
                }
                Vector3 railPos = ew ? new Vector3(r.CenterX, RoadTopY + 0.58f, r.CenterZ + side * edge) : new Vector3(r.CenterX + side * edge, RoadTopY + 0.58f, r.CenterZ);
                Vector3 railSize = ew ? new Vector3(longLen - 0.5f, 0.08f, 0.07f) : new Vector3(0.07f, 0.08f, longLen - 0.5f);
                Box(_courtRoot, "CourtRail_" + id + "_" + side, railPos, railSize, _plank, false);
            }
        }

        /// <summary>Pocket lawn: grass slab (top 0.05) + concrete cross path + 2-4 smooth high-poly trees + one bench.</summary>
        private void BuildCourtLawn(TownRect r, int idx)
        {
            string id = "C" + idx.ToString(CultureInfo.InvariantCulture);
            const float top = 0.05f;
            Slab(_courtRoot, "CourtLawn_" + id, r.CenterX, r.CenterZ, r.Width, r.Depth, top, LitGreen(), true);
            Box(_courtRoot, "CourtPathEW_" + id, new Vector3(r.CenterX, top + 0.005f, r.CenterZ), new Vector3(r.Width - 0.4f, 0.03f, 1.5f), _sidewalk, false);
            Box(_courtRoot, "CourtPathNS_" + id, new Vector3(r.CenterX, top + 0.005f, r.CenterZ), new Vector3(1.5f, 0.03f, r.Depth - 0.4f), _sidewalk, false);
            float hw = r.Width * 0.5f, hd = r.Depth * 0.5f;
            float tx = Mathf.Min(hw - 1.45f, hw * 0.62f);
            float tz = Mathf.Min(hd - 1.45f, hd * 0.62f);
            int trees = r.Width >= 12f && r.Depth >= 10f ? 4 : (r.Width >= 9f && r.Depth >= 8f ? 3 : 2);
            for (int t = 0; t < trees; t++)
            {
                // trees in the north-west / north-east / south-west quadrants; the 4th (large courts only)
                // sits in the south-east quadrant beyond the bench
                int qx = (t == 1 || t == 3) ? 1 : -1;
                int qz = (t == 2 || t == 3) ? 1 : -1;
                float ox = qx * (t == 3 ? hw * 0.66f : tx);
                float oz = qz * (t == 3 ? hd * 0.62f : tz);
                Tree(new Vector3(r.CenterX + ox, top, r.CenterZ + oz), 300 + idx * 8 + t, _courtRoot);
            }
            // one bench beside the cross path in the south-east quadrant (a clear 0.5 m gap keeps it off the path)
            float bx = r.CenterX + Mathf.Min(hw - 1.10f, Mathf.Max(1.85f, hw * 0.5f));
            float bz = r.CenterZ + Mathf.Min(1.20f, hd - 0.95f);
            Box(_courtRoot, "CourtBenchSeat_" + id, new Vector3(bx, top + 0.44f, bz), new Vector3(1.8f, 0.10f, 0.52f), _plank, false);
            Box(_courtRoot, "CourtBenchBack_" + id, new Vector3(bx, top + 0.78f, bz + 0.24f), new Vector3(1.8f, 0.50f, 0.08f), _plank, false);
            for (int l = -1; l <= 1; l += 2)
                Box(_courtRoot, "CourtBenchLeg_" + id + "_" + l, new Vector3(bx + l * 0.74f, top + 0.22f, bz), new Vector3(0.10f, 0.44f, 0.46f), _iron, false);
        }

        // ------------------------------------------------------------------ district gates

        private void BuildGates()
        {
            _gatesRoot = Group("Grand_DistrictGates");
            int lvNow = PlayerLevel();
            _gateTotal = 0;
            for (int i = 0; i < _layout.districts.Count; i++)
            {
                DistrictSpec d = _layout.districts[i];
                if (d.unlockLevel <= 1) continue; // Old Town (level 1) has no gate: it is the starting block
                bool locked = d.unlockLevel > lvNow;
                _gateTotal++;
                Transform g = Group(_gatesRoot, "Gate_" + d.id + "_Lv" + d.unlockLevel).transform;
                g.position = new Vector3(d.gateX, 0f, d.gateZ);
                // d.gateYaw faces INTO the district, i.e. along the road; local X is therefore ACROSS the
                // road for all four cases (yaw 90/270 on east-west roads -> local X = world Z; yaw 0/180 on
                // north-south roads -> local X = world X), so the arch and the barricade always span the road.
                g.rotation = Quaternion.Euler(0f, d.gateYaw, 0f);
                float span = Mathf.Max(6f, d.gateSpan);              // road asphalt width the arch spans
                float corridor = span + 2f * SidewalkWidth;          // road + both sidewalk bands (nothing walks around)
                float pillarX = corridor * 0.5f + 0.45f;
                float pillarH = GateArchHeight - GroundTopY;

                // Clean iron gate: beveled dark-green pillars (pedestal, shaft with collider, cap, smooth sphere
                // finial). NO amber beacons, no lamps - the gate is pure static geometry + the TextMesh label.
                for (int side = -1; side <= 1; side += 2)
                {
                    string sd = side < 0 ? "L" : "R";
                    Box(g, "PillarBase" + sd, new Vector3(side * pillarX, GroundTopY + 0.32f, 0f),
                        new Vector3(0.96f, 0.68f, 0.96f), _trim, false);
                    Box(g, "Pillar" + sd, new Vector3(side * pillarX, GroundTopY + pillarH * 0.5f, 0f),
                        new Vector3(0.68f, pillarH, 0.68f), _gatePost, true);
                    Box(g, "PillarCap" + sd, new Vector3(side * pillarX, GateArchHeight + 0.12f, 0f),
                        new Vector3(0.86f, 0.22f, 0.86f), _trim, false);
                    Sph(g, "PillarFinial" + sd, new Vector3(side * pillarX, GateArchHeight + 0.46f, 0f),
                        new Vector3(0.42f, 0.42f, 0.42f), _gatePost);
                }
                Box(g, "Beam", new Vector3(0f, GateArchHeight - 0.14f, 0f), new Vector3(corridor + 1.8f, 0.62f, 0.72f), _gatePost, false);
                Box(g, "BeamTrim", new Vector3(0f, GateArchHeight - 0.50f, 0f), new Vector3(corridor + 1.92f, 0.10f, 0.84f), _trim, false);
                Box(g, "SignPlate", new Vector3(0f, GateArchHeight + 0.66f, 0f), new Vector3(Mathf.Min(corridor + 1.2f, 9f), 1.0f, 0.22f), _signMat, false);

                // Locked gates: simple muted road-closed barricade - 3 beveled posts + 2 plain boards (muted red over
                // cream, no stripes, no beacons) under one "GateBarrier" root, plus a collider-only blocker box
                // spanning corridor x GateBarrierHeight x 0.45. The blocker has no Renderer: nothing opaque crosses
                // the road, so sight stays open. Disabling the root (GateWatch on unlock) hides barricade + collider.
                GameObject barrier = null;
                if (locked)
                {
                    Transform bg = Group(g, "GateBarrier").transform;
                    barrier = bg.gameObject;
                    GameObject col = new GameObject("BarrierCollider");
                    col.transform.SetParent(bg, false);
                    col.transform.localPosition = new Vector3(0f, GateBarrierHeight * 0.5f, 0f);
                    col.transform.localScale = new Vector3(corridor, GateBarrierHeight, 0.45f);
                    BoxCollider bc = col.AddComponent<BoxCollider>();
                    bc.size = Vector3.one;
                    float halfC = corridor * 0.5f - 0.55f;
                    for (int k = 0; k < 3; k++)
                    {
                        float bx = -halfC + halfC * k;
                        Box(bg, "BarrierPost_" + k, new Vector3(bx, 0.62f, 0f), new Vector3(0.16f, 1.24f, 0.16f), _iron, false);
                        Box(bg, "BarrierPostBase_" + k, new Vector3(bx, 0.09f, 0f), new Vector3(0.56f, 0.18f, 0.50f), _iron, false);
                    }
                    float boardW = corridor - 0.9f;
                    Box(bg, "BarrierBoardTop", new Vector3(0f, 0.94f, 0.12f), new Vector3(boardW, 0.26f, 0.07f), _barrierRed, false);
                    Box(bg, "BarrierBoardLow", new Vector3(0f, 0.50f, 0.12f), new Vector3(boardW, 0.26f, 0.07f), _barrierCream, false);
                }

                TextMesh label = null;
                if (_font != null)
                {
                    GameObject txt = new GameObject("GateSignText");
                    txt.transform.SetParent(g, false);
                    txt.transform.localPosition = new Vector3(0f, GateArchHeight + 0.66f, -0.13f);
                    txt.transform.localRotation = Quaternion.identity;
                    label = txt.AddComponent<TextMesh>();
                    label.font = _font;
                    label.fontSize = 64;
                    label.characterSize = 0.075f;
                    label.anchor = TextAnchor.MiddleCenter;
                    label.alignment = TextAlignment.Center;
                    label.color = locked ? new Color(0.97f, 0.95f, 0.90f, 1f) : new Color(0.45f, 0.95f, 0.55f, 1f);
                    label.text = d.name.ToUpperInvariant() + (locked ? " · LOCKED LV " + d.unlockLevel : " · OPEN");
                    MeshRenderer mr = txt.GetComponent<MeshRenderer>();
                    if (mr != null) mr.sharedMaterial = _textMat != null ? _textMat : _font.material;
                }

                if (locked)
                {
                    GateWatch watch = g.gameObject.AddComponent<GateWatch>();
                    watch.Level = d.unlockLevel;
                    watch.Barrier = barrier;
                    watch.Label = label;
                    watch.Title = d.name.ToUpperInvariant();
                    _gates.Add(watch);
                }
            }
        }

        private static int PlayerLevel()
        {
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State != null && gm.State.player != null) return Mathf.Max(1, gm.State.player.level);
            return 1;
        }

        // ------------------------------------------------------------------ legacy cluster end-wall screens

        /// <summary>Clean facade screens over the exposed end walls of the relocated authored clusters
        /// (Rusty Spur west gable on Founders Ave / Main St West, Hardware Store east gable on Center St, Motel
        /// rooms west gable on Main St north): muted palette, beveled frames, dark glass, cream text boards
        /// (TextDepth material). They cover the dark authored Ashford_Wall_Secondary / Ashford_Wall_Primary
        /// gable slabs so the first views along Main St read clean like the rest of the town.</summary>
        private void BuildClusterScreens()
        {
            Transform root = Group("Grand_ClusterScreens");
            Material brick = Lit(ShaderOf(), new Color(0.66f, 0.34f, 0.25f), 0.02f, 0.20f);   // #A9563F warm brick
            TownTextureLibrary.Apply(brick, TownSurface.Brick, 6f);
            Material stone = Lit(ShaderOf(), new Color(0.81f, 0.77f, 0.69f), 0.02f, 0.22f);   // #CFC4B0 stone
            TownTextureLibrary.Apply(stone, TownSurface.Stucco, 5f);
            Material cream = Lit(ShaderOf(), new Color(0.89f, 0.85f, 0.75f), 0.02f, 0.22f);   // #E4D8BE cream stucco
            TownTextureLibrary.Apply(cream, TownSurface.Stucco, 5f);
            Material glass = Lit(ShaderOf(), new Color(0.15f, 0.21f, 0.27f), 0.25f, 0.90f);  // #263544 dark glass
            Material trim = _trim, dark = _signMat, wood = _plank;
            Color creamText = new Color(0.94f, 0.91f, 0.84f, 1f);

            // 1) Rusty Spur west gable wall (authored wall x -19.0, z 2.3..21.8, y 0.1..4.3, roof 4.3..4.6).
            float sOuter = -19.20f;
            Box(root, "SpurScreenBody", new Vector3(sOuter + 0.09f, 2.18f, 12.05f), new Vector3(0.18f, 4.16f, 19.5f), brick, false);
            Box(root, "SpurScreenPlinth", new Vector3(sOuter - 0.015f, 0.56f, 12.05f), new Vector3(0.16f, 0.92f, 19.58f), trim, false);
            Box(root, "SpurScreenCornice", new Vector3(sOuter - 0.03f, 4.34f, 12.05f), new Vector3(0.30f, 0.28f, 19.88f), trim, false);
            float[] spurWinZ = { 6.0f, 10.2f, 14.4f };
            for (int i = 0; i < spurWinZ.Length; i++) ScreenWindow(root, "SpurScreenWin_" + i, sOuter, -1f, spurWinZ[i], 1.9f, 1.75f, 2.15f, trim, glass);
            ScreenDoor(root, "SpurScreenDoor", sOuter, -1f, 18.5f, 1.25f, 2.45f, 0.10f, trim, wood, glass);
            Box(root, "SpurScreenSign", new Vector3(sOuter - 0.055f, 3.56f, 12.05f), new Vector3(0.11f, 0.62f, 7.4f), dark, false);
            ScreenLabel(root, "SpurScreenText", "THE RUSTY SPUR", new Vector3(sOuter - 0.125f, 3.56f, 12.05f), new Vector3(0f, 90f, 0f), 0.085f, creamText);

            // 2) Hardware Store east gable wall (authored wall x 33.0, z 4.3..21.8, y 0.1..5.1, roof 5.1..5.4) facing Center St.
            float hOuter = 33.18f;
            Box(root, "HardwareScreenBody", new Vector3(hOuter - 0.09f, 2.58f, 13.05f), new Vector3(0.18f, 4.96f, 17.3f), stone, false);
            Box(root, "HardwareScreenPlinth", new Vector3(hOuter + 0.015f, 0.58f, 13.05f), new Vector3(0.16f, 0.96f, 17.38f), trim, false);
            Box(root, "HardwareScreenCornice", new Vector3(hOuter + 0.03f, 5.12f, 13.05f), new Vector3(0.30f, 0.30f, 17.68f), trim, false);
            float[] hwWinZ = { 8.0f, 12.4f, 16.8f };
            for (int i = 0; i < hwWinZ.Length; i++) ScreenWindow(root, "HardwareScreenWin_" + i, hOuter, 1f, hwWinZ[i], 1.9f, 1.8f, 2.95f, trim, glass);
            Box(root, "HardwareScreenSign", new Vector3(hOuter + 0.055f, 4.32f, 13.05f), new Vector3(0.11f, 0.62f, 7.2f), dark, false);
            ScreenLabel(root, "HardwareScreenText", "HARDWARE", new Vector3(hOuter + 0.125f, 4.32f, 13.05f), new Vector3(0f, -90f, 0f), 0.09f, creamText);

            // 3) Motel rooms west end wall (x -19.0, z 49.6..56.2, y 0.1..3.3, roof 3.3..3.6) facing Main St north side.
            float mOuter = -19.18f;
            Box(root, "MotelScreenBody", new Vector3(mOuter + 0.09f, 1.60f, 52.9f), new Vector3(0.18f, 3.06f, 6.56f), cream, false);
            Box(root, "MotelScreenPlinth", new Vector3(mOuter - 0.015f, 0.42f, 52.9f), new Vector3(0.16f, 0.66f, 6.6f), trim, false);
            Box(root, "MotelScreenCornice", new Vector3(mOuter - 0.03f, 3.22f, 52.9f), new Vector3(0.28f, 0.22f, 6.8f), trim, false);
            ScreenWindow(root, "MotelScreenWin_0", mOuter, -1f, 52.9f, 1.5f, 1.35f, 1.95f, trim, glass);
            Box(root, "MotelScreenSign", new Vector3(mOuter - 0.055f, 2.86f, 52.9f), new Vector3(0.10f, 0.42f, 3.1f), dark, false);
            ScreenLabel(root, "MotelScreenText", "MOTEL", new Vector3(mOuter - 0.12f, 2.86f, 52.9f), new Vector3(0f, 90f, 0f), 0.08f, creamText);
        }

        /// <summary>Framed dark-glass window proud of an end-wall screen. dir = -1 faces -X (west), +1 faces +X (east);
        /// z = centre along the wall, w/h in metres, yc = window centre height.</summary>
        private static void ScreenWindow(Transform root, string name, float outer, float dir, float z, float w, float h, float yc, Material trim, Material glass)
        {
            Box(root, name + "_Frame", new Vector3(outer + dir * 0.035f, yc, z), new Vector3(0.07f, h + 0.18f, w + 0.18f), trim, false);
            Box(root, name + "_Glass", new Vector3(outer + dir * 0.07f, yc, z), new Vector3(0.08f, h, w), glass, false);
            Box(root, name + "_Sill", new Vector3(outer + dir * 0.06f, yc - h * 0.5f - 0.10f, z), new Vector3(0.18f, 0.10f, w + 0.26f), trim, false);
        }

        /// <summary>Framed timber side door with a dark-glass light and a stone step, proud of an end-wall screen.</summary>
        private static void ScreenDoor(Transform root, string name, float outer, float dir, float z, float w, float h, float y0, Material trim, Material wood, Material glass)
        {
            Box(root, name + "_Frame", new Vector3(outer + dir * 0.04f, y0 + 0.09f + (h + 0.12f) * 0.5f, z), new Vector3(0.08f, h + 0.12f, w + 0.20f), trim, false);
            Box(root, name + "_Leaf", new Vector3(outer + dir * 0.075f, y0 + 0.09f + h * 0.5f, z), new Vector3(0.07f, h, w), wood, false);
            Box(root, name + "_Light", new Vector3(outer + dir * 0.115f, y0 + 0.09f + h * 0.66f, z), new Vector3(0.04f, h * 0.40f, w * 0.62f), glass, false);
            Box(root, name + "_Step", new Vector3(outer + dir * 0.26f, 0.09f, z), new Vector3(0.52f, 0.16f, w + 0.36f), trim, false);
        }

        /// <summary>World-space label on a cluster screen using the depth-tested TextDepth material (never draws through walls).</summary>
        private void ScreenLabel(Transform root, string name, string text, Vector3 pos, Vector3 euler, float charSize, Color col)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(euler);
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = _font;
            tm.fontSize = 64;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = col;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (_textMat != null) mr.sharedMaterial = _textMat;
                else mr.sharedMaterial = _font.material;
            }
        }

        // ------------------------------------------------------------------ primitives

        private Transform Group(string name)
        {
            Transform g = new GameObject(name).transform;
            g.SetParent(_root, false);
            return g;
        }

        private Transform Group(Transform parent, string name)
        {
            Transform g = new GameObject(name).transform;
            g.SetParent(parent, false);
            return g;
        }

        private static string CleanName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "x";
            char[] buf = new char[s.Length];
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsLetterOrDigit(c)) buf[n++] = c;
                else if (n > 0 && buf[n - 1] != '_') buf[n++] = '_';
            }
            return new string(buf, 0, n).TrimEnd('_');
        }

        /// <summary>BeveledBox bevel fraction for a world-space size: ~bevelM chamfer along the longest axis,
        /// quantised to 0.005 steps (a handful of cached bevel meshes). Big slabs use the 0.01 minimum.</summary>
        private static float BevelFor(Vector3 scale, float bevelM)
        {
            float m = Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            float b = Mathf.Clamp(2f * bevelM / Mathf.Max(0.05f, m), 0.01f, 0.32f);
            return Mathf.Clamp(Mathf.Round(b * 200f) / 200f, 0.01f, 0.32f);
        }

        /// <summary>High-poly beveled box part (TownMeshKit.BeveledBox + MeshObject, no primitives). Keeps a
        /// BoxCollider on the scaled object when keepCollider is set (ground, roads, sidewalks, plazas, slabs, pillars).</summary>
        private static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider)
        {
            GameObject go = TownMeshKit.MeshObject(name, TownMeshKit.BeveledBox(BevelFor(scale, 0.08f)), mat, parent);
            if (go == null) return null;
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (keepCollider)
            {
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.size = Vector3.one;
                bc.center = Vector3.zero;
            }
            return go;
        }

        /// <summary>High-poly smooth cylinder (TownMeshKit.SmoothCylinder(16)). Unity-primitive scale convention is
        /// kept for the existing call sites: scale.y is the half-height (height = 2 * scale.y), X/Z are diameters.</summary>
        private static void Cyl(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = TownMeshKit.MeshObject(name, TownMeshKit.SmoothCylinder(16), mat, parent);
            if (go == null) return;
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(scale.x, scale.y * 2f, scale.z);
        }

        /// <summary>High-poly smooth sphere (TownMeshKit.SmoothSphere(20, 12)), unit-diameter scale = diameters.</summary>
        private static void Sph(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = TownMeshKit.MeshObject(name, TownMeshKit.SmoothSphere(20, 12), mat, parent);
            if (go == null) return;
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
        }
    }
}
