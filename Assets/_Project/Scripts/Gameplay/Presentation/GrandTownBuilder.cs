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
    /// is dissolved: the plan's level-1 core (Main St between Old Town West x=0 and East Street x=120,
    /// Old Town South z=-14, Old Town North z=65) crosses it and the authored buildings are relocated into
    /// the reserved reworkSites by BaseTownRework. The authored ground (Ground_Dust) is hidden by
    /// BaseTownRework, so the town is built over the whole district-gated city (Downtown, Motel Row,
    /// Cannery Row, Industrial Foundry, Hillside Suburbs, Financial Skyline).
    ///
    /// Built entirely at runtime from the deterministic GrandTownPlan.Build("ashford", TownSeed) contract:
    ///   - the eight authored boundary walls at the old block edge are removed so Main Street and the
    ///     Old Town ring are open;
    ///   - ONE full-world ground slab covering worldBounds + 14 m margin with its top at GroundTopY (-0.02),
    ///     asphalt streets with top exactly RoadTopY (0.03), raised sidewalks with top exactly SidewalkTopY
    ///     (0.10) whose strips are cut at every crossing street's full zone, and dashed centre lines;
    ///   - one building per dense-plan TownBuildingLot under "Bldg_<i>_<theme>" (positioned at the lot centre):
    ///     non-house lots (RowShop, Townhouse, Apartment, Tower, Warehouse) are delegated to TownBuildingKit.Build
    ///     (procedural archetypes, front facing b.yaw, solid body collider, shared cached materials registered in
    ///     _owned); House lots are delegated to TownHouseKit.Build (real Resources/Buildings/Houses FBX + yard,
    ///     placeholder box fallback); TownStreetFurniture adds trees, signals, crosswalks, benches, parked cars;
    ///   - the seven TownPlaces (Founders Square, Neon Plaza, Cannery Boardwalk, Skyline Plaza, Hillside
    ///     Park, Cannery Bay water, Main Pier) plus the plan's pocket lots (GrandTownLayout.pocketLots, kind
    ///     "parking"/"park"): "parking" -> asphalt court with white stall lines + low timber fence posts,
    ///     "park" -> grass patch with a concrete cross path, 3-6 trees and 1-2 benches under Grand_Pockets;
    ///     every surface material carries the shared TownTextureLibrary textures (ground = Dirt, roads = Asphalt,
    ///     sidewalks = Sidewalk, plazas = Concrete, park/pocket-park grass = Grass, pier/fences = Wood, water
    ///     stays smooth);
    ///   - five level-gated district checkpoint arches (every district with unlockLevel > 1) whose barrier
    ///     collider spans the full road + sidewalk corridor and opens at player.level >= unlockLevel;
    ///   - street lamps along every street (skipping crossing corners) and TextMesh street-name signs on posts.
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
        public const float SidewalkWidth = 2f;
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
        private readonly List<Material> _owned = new List<Material>();
        private readonly List<GateWatch> _gates = new List<GateWatch>();

        private Material _asphalt, _sidewalk, _ground, _water, _plaza, _plank, _trim, _iron, _lampPost, _lampGlow, _neonCool, _gateLocked, _signMat, _lineWhite;
        // Facade palettes per district theme: only used as the House placeholder box colour now (non-house lots
        // take their theme palette from TownBuildingKit).
        private readonly Dictionary<string, Material[]> _facades = new Dictionary<string, Material[]>();

        // ------------------------------------------------------------------ build

        private void Build()
        {
            _layout = GrandTownPlan.Build("ashford", TownSeed);
            _root = new GameObject("GrandTown_Geometry").transform;
            _root.SetParent(transform, false);
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildMaterials();

            OpenMainStreetBarriers();
            BuildGround();
            BuildStreets();
            BuildPlaces();
            BuildPockets();
            BuildBuildings();
            BuildGates();
            // Street life dressing: trees, traffic signals + crosswalks, benches, hydrants, trash cans, mailboxes,
            // street-name poles, parked cars, fence runs (all on sidewalks / kerb lanes, clear of buildings/gates).
            TownStreetFurniture.Build(_root, _layout, _owned, TownSeed);
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[GrandTownBuilder] built seed {0}: {1} streets, {2} buildings, {3} places, {4} pockets, {5} gates ({6} locked at player level {7})",
                TownSeed, StreetCount, BuildingCount, _layout.places.Count, _pocketCount, GateCount, _gates.Count, PlayerLevel()));
        }

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader glow = Shader.Find("Underlord/EmissiveGlow");
            if (glow == null) glow = lit;
            _cachedLit = lit;

            // Shared procedural surface textures (lead-owned TownTextureLibrary): _BaseColor stays the tint.
            // Primitive boxes map 0..1 UV per face, so the per-material tiling is a compromise between the
            // short street slabs and the long ones: ground Dirt 12 over the full-world slab, Asphalt 8, Sidewalk 6.
            _ground = Lit(lit, new Color(0.40f, 0.35f, 0.27f), 0.02f, 0.12f);
            TownTextureLibrary.Apply(_ground, TownSurface.Dirt, 12f);
            _asphalt = Lit(lit, new Color(0.16f, 0.16f, 0.17f), 0.03f, 0.28f);
            TownTextureLibrary.Apply(_asphalt, TownSurface.Asphalt, 8f);
            _sidewalk = Lit(lit, new Color(0.46f, 0.44f, 0.40f), 0.03f, 0.22f);
            TownTextureLibrary.Apply(_sidewalk, TownSurface.Sidewalk, 6f);
            _water = Lit(lit, new Color(0.06f, 0.22f, 0.36f), 0.30f, 0.92f);
            _plaza = Lit(lit, new Color(0.54f, 0.50f, 0.44f), 0.05f, 0.30f);
            TownTextureLibrary.Apply(_plaza, TownSurface.Concrete, 4f);
            _plank = Lit(lit, new Color(0.38f, 0.26f, 0.16f), 0.02f, 0.20f);
            TownTextureLibrary.Apply(_plank, TownSurface.Wood, 2f);
            _trim = Lit(lit, new Color(0.74f, 0.68f, 0.56f), 0.14f, 0.32f);
            _iron = Lit(lit, new Color(0.11f, 0.12f, 0.13f), 0.70f, 0.46f);
            _lampPost = Lit(lit, new Color(0.10f, 0.11f, 0.12f), 0.65f, 0.44f);
            _lampGlow = Glow(glow, new Color(1f, 0.86f, 0.58f), new Color(2.1f, 1.65f, 0.80f));
            _neonCool = Glow(glow, new Color(0.25f, 0.9f, 1f), new Color(0.4f, 2.1f, 2.4f));
            _gateLocked = Glow(glow, new Color(1f, 0.20f, 0.14f), new Color(2.8f, 0.30f, 0.18f));
            _signMat = Lit(lit, new Color(0.13f, 0.12f, 0.11f), 0.2f, 0.3f);
            _lineWhite = Lit(lit, new Color(0.86f, 0.85f, 0.80f), 0.0f, 0.20f);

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
            // ordinary town (Main St, Old Town West/East Street, rework sites), so the ground spans it all.
            Box(_root, "Grand_ground", new Vector3((x0 + x1) * 0.5f, cy, (z0 + z1) * 0.5f),
                new Vector3(x1 - x0, h, z1 - z0), _ground, true);
        }

        private Transform _streetsRoot, _propsRoot, _buildingsRoot, _placesRoot, _gatesRoot;

        private void BuildStreets()
        {
            _streetsRoot = Group("Grand_Streets");
            _propsRoot = Group("Grand_StreetProps");
            List<StreetSpec> streets = _layout.streets;
            // Asphalt (top exactly RoadTopY) + dashes + lamps + name signs.
            for (int i = 0; i < streets.Count; i++)
            {
                StreetSpec s = streets[i];
                Slab(_streetsRoot, "Road_" + CleanName(s.name), s.rect.CenterX, s.rect.CenterZ, s.rect.Width, s.rect.Depth, RoadTopY, _asphalt, true);
                if (s.kind != StreetKind.Alley) BuildDashes(s);
                BuildLamps(s);
                BuildStreetSign(s);
            }
            // Raised sidewalks (top exactly SidewalkTopY), cut at every crossing street's full zone
            // (that street's asphalt + both of its sidewalk bands) so no slab crosses a road or overlaps another slab.
            for (int i = 0; i < streets.Count; i++) BuildSidewalkStrips(streets[i], streets);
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
            const float dashLen = 2.4f, gap = 5.6f, thick = 0.16f;
            float y = RoadTopY + 0.004f; // 2 cm tall strip: 8 mm proud of the asphalt, 12 mm embedded (never floats / z-fights)
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            float c = s.centerCoord;
            int n = 0;
            for (float p = a0 + gap; p + dashLen <= a1 - gap; p += dashLen + gap)
            {
                float mid = p + dashLen * 0.5f;
                Vector3 pos = s.eastWest ? new Vector3(mid, y, c) : new Vector3(c, y, mid);
                Vector3 size = s.eastWest ? new Vector3(dashLen, 0.02f, thick) : new Vector3(thick, 0.02f, dashLen);
                Box(_propsRoot, "Dash_" + CleanName(s.name) + "_" + n, pos, size, _trim, false);
                n++;
            }
        }

        private void BuildLamps(StreetSpec s)
        {
            if (s.kind == StreetKind.Alley) return;
            const float spacing = 34f;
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
            Box(g, "Pole", new Vector3(0f, 2.3f, 0f), new Vector3(0.14f, 4.6f, 0.14f), _lampPost, false);
            Box(g, "Base", new Vector3(0f, 0.22f, 0f), new Vector3(0.3f, 0.44f, 0.3f), _lampPost, false);
            // arm reaches toward the road: +Z/-Z for EW streets, +X/-X for NS streets (side = lamp side)
            float reach = 1.0f * -side;
            Vector3 arm = ew ? new Vector3(0f, 4.55f, reach) : new Vector3(reach, 4.55f, 0f);
            Vector3 armSize = ew ? new Vector3(0.1f, 0.1f, 1.0f) : new Vector3(1.0f, 0.1f, 0.1f);
            Box(g, "Arm", new Vector3(arm.x * 0.5f, arm.y, arm.z * 0.5f), armSize, _lampPost, false);
            Box(g, "Bulb", arm, new Vector3(0.34f, 0.16f, 0.34f), _lampGlow, false);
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
            GameObject go = new GameObject("StreetName");
            go.transform.SetParent(g, false);
            go.transform.localPosition = new Vector3(0f, 3.0f, 0f);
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
            tm.color = new Color(0.95f, 0.90f, 0.72f, 0.92f);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = _font.material;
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
                        Cyl(_placesRoot, "FountainJet_" + p.id, new Vector3(r.CenterX, 0.95f, r.CenterZ), new Vector3(0.22f, 0.45f, 0.22f), _neonCool);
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
                _green = Lit(ShaderOf(), new Color(0.20f, 0.40f, 0.20f), 0.02f, 0.18f);
                TownTextureLibrary.Apply(_green, TownSurface.Grass, 8f);
            }
            return _green;
        }

        private Material _barkMat, _foliageMat;
        private void Tree(Vector3 pos, int idx, Transform parent = null)
        {
            if (_barkMat == null)
            {
                _barkMat = Lit(ShaderOf(), new Color(0.30f, 0.20f, 0.13f), 0.02f, 0.18f);
                TownTextureLibrary.Apply(_barkMat, TownSurface.Wood, 2f);
            }
            if (_foliageMat == null) _foliageMat = Lit(ShaderOf(), new Color(0.18f, 0.42f, 0.20f), 0.02f, 0.22f);
            Transform par = parent != null ? parent : _propsRoot;
            float h = 2.4f + (idx % 3) * 0.5f;
            string tag = idx + "_" + pos.x.ToString("0", CultureInfo.InvariantCulture) + "_" + pos.z.ToString("0", CultureInfo.InvariantCulture);
            Cyl(par, "TreeTrunk_" + tag, pos + new Vector3(0f, h * 0.5f, 0f), new Vector3(0.24f, h * 0.5f, 0.24f), _barkMat);
            Sph(par, "TreeCrown_" + tag, pos + new Vector3(0f, h + 0.9f, 0f), new Vector3(2.6f, 2.2f, 2.6f), _foliageMat);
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
            float y = RoadTopY + 0.004f; // 8 mm proud of the asphalt (same as the centre dashes)
            float off = shortLen * 0.5f - stallDepth * 0.5f - 0.25f;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k <= count; k++)
                {
                    float a = first + k * stall;
                    Vector3 pos = ew ? new Vector3(r.CenterX + a, y, r.CenterZ + side * off) : new Vector3(r.CenterX + side * off, y, r.CenterZ + a);
                    Vector3 size = ew ? new Vector3(0.12f, 0.02f, stallDepth) : new Vector3(stallDepth, 0.02f, 0.12f);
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
                // north-south roads -> local X = world X), so the barrier's long axis always blocks the road.
                g.rotation = Quaternion.Euler(0f, d.gateYaw, 0f);
                float span = Mathf.Max(6f, d.gateSpan);              // road asphalt width the arch spans
                float corridor = span + 2f * SidewalkWidth;          // road + both sidewalk bands (nothing walks around)
                float pillarX = corridor * 0.5f + 0.45f;
                float pillarH = GateArchHeight - GroundTopY;
                for (int side = -1; side <= 1; side += 2)
                {
                    Box(g, "Pillar" + (side < 0 ? "L" : "R"), new Vector3(side * pillarX, GroundTopY + pillarH * 0.5f, 0f),
                        new Vector3(0.7f, pillarH, 0.7f), _iron, true);
                    Box(g, "PillarCap" + (side < 0 ? "L" : "R"), new Vector3(side * pillarX, GateArchHeight + 0.2f, 0f),
                        new Vector3(0.9f, 0.4f, 0.9f), _trim, false);
                }
                Box(g, "Beam", new Vector3(0f, GateArchHeight - 0.1f, 0f), new Vector3(corridor + 1.8f, 0.7f, 0.8f), _iron, false);
                Box(g, "SignPlate", new Vector3(0f, GateArchHeight + 0.75f, 0f), new Vector3(Mathf.Min(corridor + 1.2f, 9f), 1.1f, 0.25f), _signMat, false);

                // Barrier: full corridor width along local X, thin along local Z, solid collider only while locked.
                GameObject barrier = null;
                if (locked)
                {
                    barrier = Box(g, "GateBarrier", new Vector3(0f, GateBarrierHeight * 0.5f, 0f),
                        new Vector3(corridor, GateBarrierHeight, 0.45f), _gateLocked, true);
                }

                TextMesh label = null;
                if (_font != null)
                {
                    GameObject txt = new GameObject("GateSignText");
                    txt.transform.SetParent(g, false);
                    txt.transform.localPosition = new Vector3(0f, GateArchHeight + 0.75f, -0.16f);
                    txt.transform.localRotation = Quaternion.identity;
                    label = txt.AddComponent<TextMesh>();
                    label.font = _font;
                    label.fontSize = 64;
                    label.characterSize = 0.075f;
                    label.anchor = TextAnchor.MiddleCenter;
                    label.alignment = TextAlignment.Center;
                    label.color = locked ? new Color(1f, 0.40f, 0.34f, 1f) : new Color(0.45f, 0.95f, 0.55f, 1f);
                    label.text = d.name.ToUpperInvariant() + (locked ? " · LOCKED LV " + d.unlockLevel : " · OPEN");
                    MeshRenderer mr = txt.GetComponent<MeshRenderer>();
                    if (mr != null) mr.sharedMaterial = _font.material;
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

        /// <summary>Play mode Destroy / edit mode DestroyImmediate (lets editor probes call Build()).</summary>
        private static void DestroyOrImmediate(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!keepCollider)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null) DestroyOrImmediate(c);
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
            if (c != null) DestroyOrImmediate(c);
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
            if (c != null) DestroyOrImmediate(c);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }
    }
}
