using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Ashford compact-layout traffic v5 (visual only, runtime-built, no assets on disk).
    ///   * Self-bootstraps on Ashford scenes (active scene name contains "Ashford", case-insensitive):
    ///     root GameObject "TownTraffic", component on the same GameObject.
    ///   * FOUR closed right-hand-traffic loops on the v5 regular street grid (docs/team/ashford-compact-v5-lod-nav.md
    ///     §A), lane offset = half - 1.5 m per street to the RIGHT of the driving direction (street widths read
    ///     from GrandTownPlan.Build("ashford", 1234): compact v5 roads are 6.0 m (South/North/Founders/Center/
    ///     East -> offset 1.5), 7.0 m (Main St family -> offset 2.0) and 7.5 m (Downtown Ave -> offset 2.25);
    ///     lane corner i = centre[i] + right(incoming leg) * off + right(outgoing leg) * off,
    ///     right(forward) = (forward.z, -forward.x)):
    ///       Loop A (block C3 x R3, 0): Main St east (44,30)->(116,30) | East Avenue south (116,30)->(116,80)
    ///                                  | North Street west (116,80)->(44,80) | Center Street north (44,80)->(44,30)
    ///                                  lane corners (42.5,28.0) (117.5,28.0) (117.5,81.5) (42.5,81.5) = 257.0 m
    ///       Loop B (block C2 x R3, 1): Main St east (-28,30)->(44,30) | Center Street south (44,30)->(44,80)
    ///                                  | North Street west (44,80)->(-28,80) | Founders Avenue north (-28,80)->(-28,30)
    ///                                  lane corners (-29.5,28.0) (45.5,28.0) (45.5,81.5) (-29.5,81.5) = 257.0 m
    ///       Loop C (block C2 x R2, 2): South Street east (-28,-20)->(44,-20) | Center Street south (44,-20)->(44,30)
    ///                                  | Main St west (44,30)->(-28,30) | Founders Avenue north (-28,30)->(-28,-20)
    ///                                  lane corners (-29.5,-21.5) (45.5,-21.5) (45.5,32.0) (-29.5,32.0) = 257.0 m
    ///       Loop D (block C1 x R2, 3): South Street west (-28,-20)->(-100,-20) | Downtown Avenue south (-100,-20)->(-100,30)
    ///                                  | Main St West east (-100,30)->(-28,30) | Founders Avenue north (-28,30)->(-28,-20)
    ///                                  lane corners (-29.5,-18.5) (-97.75,-18.5) (-97.75,28.0) (-29.5,28.0) = 229.5 m
    ///                                  (Downtown Ave 7.5 m -> offset 2.25 -> east lane x = -97.75)
    ///     Compact v5 lane fit (checked offline): every leg is inside the asphalt — the lane centre sits
    ///     (half - 1.5) m from the centreline and the car outer edge (offset + half body width 0.91) = half -
    ///     0.59 m from the centreline, i.e. 0.59 m clear of the kerb on every street width (6.0 -> edge 2.41 of
    ///     half 3.0; 6.5 -> 2.66 of 3.25; 7.0 -> 2.91 of 3.5; 7.5 -> 3.16 of 3.75).
    ///     Clear of the 5 v5 reworkSites: the closest lanes are the Main St lanes (z 28.0 / 32.0) beside row_a
    ///     (-20..38 x 4..26), carwash (53..84 x 9.5..26), kiosks (83..109 x 16.5..25.5) and motel (-21..31 x
    ///     34..56.5): lane centre to rect edge 2.0 m (car edge 1.09 m clear), and Loop B's North Street lane
    ///     (z 81.5) beside shroom (27..34.5 x 83.5..91), also 2.0 m; Center/East lanes are >= 3.59 m clear of
    ///     row_a/kiosks (Center x 42.5 vs row_a maxX 38, East x 114.5 vs kiosks maxX 109) and Loop D's Founders
    ///     Avenue lane (x -29.5) is 9.5 m from row_a. Clear of every locked-district gate barrier: motel_row
    ///     gate (140,30) is 22.6 m from the nearest lane corner (117.5,28.0); cannery gate (-100,-62) is 43.5 m
    ///     south of Loop D's lowest lane z = -18.5; foundry gate (252,30) is 134.5 m east; skyline gate (170,120)
    ///     is 65.1 m north-east of Loop A's corner (117.5,81.5); hillside gate (-102,30) sits on Hillside Road
    ///     at x = -102, 4.7 m from Loop D's corner (-97.75,28.0). Main St East (unlockLevel 2) carries no car,
    ///     and no loop reaches x > 117.75.
    ///   * 3 compact 4-door sedans per loop (12 total), spaced evenly by arc length along the loop
    ///     perimeter, constant deterministic speed per car, starting phase offset per loop.
    ///   * Car model (round 3 "clean look, high poly"): shared high-poly TownMeshKit meshes instead of
    ///     box primitives. One smooth 2-submesh TownMeshKit.CarShell() sedan body (submesh 0 paint,
    ///     submesh 1 dark blue-grey glass #263544, ~4.5 x 1.84 x 1.45 m, origin ground centre, +Z front),
    ///     4 smooth 24-side cylinder wheels + 4 chrome hubcaps, 2 beveled bumpers (BeveledBox 0.12),
    ///     a small beveled grille, 2 warm pale-yellow static-Glow headlights + 2 steady red taillights
    ///     (emissive materials, never animated / pulsed), 2 beveled side mirrors; ONE car (index 2) carries
    ///     a subtle low beveled roof rack + luggage. 20 child parts max per car (18 for the plain cars).
    ///   * LOD: every car root carries ONE LODGroup with ONE level at 0.10 = the detail parts (4 hubcaps,
    ///     2 bumpers, grille, 2 headlights, 2 taillights, 2 mirrors; RoofRack + Luggage on the rack car:
    ///     13 renderers on the 8 plain cars, 15 on the roof-rack car). Body (CarShell) and the 4 Wheel_*
    ///     renderers are in NO LOD level, so the low silhouette is always drawn at distance. Classified by
    ///     child name (IsTrafficCarDetail), never by renderer order.
    ///   * FOUR muted paint colours only - white #E6E4DE, silver #B8BCC0, slate blue #3F5670, dark red
    ///     #7A3B36 - cycling deterministically (idx % 4) over the 12 cars; lit + glow materials cached
    ///     once and destroyed in OnDestroy. No Light components, no animated emissive.
    ///   * Collider: one BoxCollider on the car root (body volume only, 1.82 x 1.44 x 4.42, centre y 0.72,
    ///     non-trigger) + kinematic Rigidbody, so the player bumps into them; child meshes carry no colliders.
    ///     The LODGroup does not affect them; TownNavMeshBaker suppresses rigidbody colliders in its bake.
    ///   * Per-frame work is transform math for 12 cars only: no allocations, no LINQ/strings, no
    ///     Light components, no WorldState reads/writes, no Time.timeScale, no input.
    ///   * READ-OUTS: Instance, CarCount (12), CarPosition(i), CarYaw(i), CarSpeed(i), CarLoop(i),
    ///     IsBuilt, LoopPerimeter(loop).
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class TownTraffic : MonoBehaviour
    {
        public const string RootName = "TownTraffic";
        public const string CarNamePrefix = "TownTraffic_Car_";
        public const string AshfordToken = "Ashford";
        public const string CityId = "ashford";
        public const int PlanSeed = 1234;

        public const int LoopCount = 4;
        public const int CarsPerLoop = 3;
        public const int TotalCars = LoopCount * CarsPerLoop;
        public const int CornersPerLoop = 4;
        public const int LoopA = 0;
        public const int LoopB = 1;
        public const int LoopC = 2;
        public const int LoopD = 3;

        /// <summary>Gap kept between the lane centre and the street kerb (compact v5): lane offset = half - 1.5,
        /// so 6.0 -> 1.5, 6.5 -> 1.75, 7.0 -> 2.0, 7.5 -> 2.25 m to the RIGHT of travel.</summary>
        public const float LaneKerbClearance = 1.5f;

        public const float RoadTopY = 0.03f;
        public const float YawDegPerSec = 6f * 57.29578f; // 6 rad/s angular lerp at corners
        public const float MaxDeltaTime = 0.25f;

        // Car geometry (metres, vehicle local space: forward = +Z, root at road top).
        // Collider volume on the root: full sedan silhouette 4.42 L x 1.82 W x 1.44 H.
        public const float BodyLength = 4.42f, BodyHeight = 1.44f, BodyWidth = 1.82f, BodyCentreY = 0.72f;
        // TownMeshKit.CarShell(): ~4.5 m long, 1.84 m wide, 1.45 m tall, origin ground centre, +Z front.

        // 4 wheels (SmoothCylinder axis along X via Euler(0,0,90)) + chrome hubcaps on the outer faces.
        public const float WheelRadius = 0.31f, WheelDiameter = 0.62f, WheelWidth = 0.22f, WheelX = 0.80f, WheelZ = 1.38f;
        public const float HubDiameter = 0.34f, HubWidth = 0.04f, HubX = 0.905f;
        // Beveled bumpers (outer faces at z +-2.21 -> 4.42 m overall), grille, lights.
        public const float BumperY = 0.42f, BumperHeight = 0.17f, BumperDepth = 0.14f, BumperZ = 2.14f, BumperWidth = 1.82f;
        public const float GrilleY = 0.58f, GrilleWidth = 0.62f, GrilleHeight = 0.11f, GrilleDepth = 0.06f, GrilleZ = 2.23f;
        public const float HeadlightX = 0.43f, HeadlightY = 0.58f, HeadlightWidth = 0.26f, HeadlightHeight = 0.09f, HeadlightDepth = 0.06f;
        public const float TaillightX = 0.43f, TaillightY = 0.63f, TaillightWidth = 0.26f, TaillightHeight = 0.09f, TaillightDepth = 0.06f;
        public const float LightZ = 2.23f;
        public const float MirrorX = 0.93f, MirrorY = 0.92f, MirrorZ = 0.84f, MirrorWidth = 0.13f, MirrorHeight = 0.07f, MirrorDepth = 0.09f;
        public const float RackWidth = 1.10f, RackHeight = 0.05f, RackLength = 0.95f, RackY = 1.47f, RackCentreZ = 0.0f;
        public const float LuggageWidth = 0.74f, LuggageHeight = 0.20f, LuggageLength = 0.70f, LuggageY = 1.595f, LuggageCentreZ = 0.0f;

        /// <summary>Screen-relative height of the car LODGroup's single level: below it the detail parts drop
        /// out and Body + 4 wheels (in no LOD level) remain as the always-drawn silhouette.</summary>
        public const float CarDetailTransition = 0.10f;

        /// <summary>Car that carries the subtle roof rack + luggage (one variant, still full mirrors).</summary>
        public const int RackCarIndex = 2;
        /// <summary>Number of muted paint colours (white, silver, slate blue, dark red).</summary>
        public const int PaintCount = 4;

        public const string LitShaderName = "Universal Render Pipeline/Lit";
        public const string LitFallbackShaderName = "Standard";
        public const string EmissiveShaderName = "Underlord/EmissiveGlow";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        // Muted palette (blueprint section 2): white #E6E4DE, silver #B8BCC0, slate blue #3F5670,
        // dark red #7A3B36. No taxi yellow / teal / charcoal / green.
        private static readonly Color[] PaintColors =
        {
            new Color(0.902f, 0.894f, 0.871f, 1f), // white        #E6E4DE
            new Color(0.722f, 0.737f, 0.753f, 1f), // silver       #B8BCC0
            new Color(0.247f, 0.337f, 0.439f, 1f), // slate blue   #3F5670
            new Color(0.478f, 0.231f, 0.212f, 1f)  // dark red     #7A3B36
        };

        // Per-loop speeds (3 cars each, m/s) and arc-length start offsets.
        private static readonly float[][] LoopSpeeds =
        {
            new[] { 6.0f, 7.0f, 6.4f }, // Loop A (block C3 x R3)
            new[] { 6.6f, 7.0f, 6.3f }, // Loop B (block C2 x R3)
            new[] { 6.2f, 7.4f, 5.8f }, // Loop C (block C2 x R2)
            new[] { 5.8f, 6.5f, 6.1f }  // Loop D (block C1 x R2)
        };
        private static readonly float[] LoopStartArc = { 18f, 60f, 70f, 26f };

        private static readonly Color ChromeColor = new Color(0.80f, 0.82f, 0.84f, 1f);
        // Dark blue-grey tinted glass #263544 (smooth 0.90, metallic 0.25).
        private static readonly Color GlassColor = new Color(0.149f, 0.208f, 0.267f, 1f);
        private static readonly Color TireColor = new Color(0.075f, 0.075f, 0.08f, 1f);
        private static readonly Color TrimColor = new Color(0.11f, 0.11f, 0.12f, 1f); // dark satin trim
        private static readonly Color LuggageColor = new Color(0.56f, 0.42f, 0.28f, 1f); // muted tan leather
        private static readonly Color HeadlightBaseColor = new Color(0.95f, 0.90f, 0.74f, 1f); // warm pale yellow
        private static readonly Color HeadlightEmission = new Color(1.70f, 1.40f, 0.80f, 1f);  // steady, not pulsing
        private static readonly Color TaillightBaseColor = new Color(0.62f, 0.12f, 0.10f, 1f);
        private static readonly Color TaillightEmission = new Color(1.30f, 0.16f, 0.12f, 1f);  // steady, not pulsing

        private sealed class Loop
        {
            public Vector3[] corners;   // lane corner points (y = RoadTopY)
            public float[] segLen;      // length per leg
            public float[] cum;         // cumulative arc lengths, cum[0] = 0, cum[CornersPerLoop] = perimeter
            public float[] segYaw;      // tangent yaw (degrees, 0 = +Z) per leg
            public float perimeter;
        }

        public static TownTraffic Instance { get; private set; }

        private readonly List<Material> _owned = new List<Material>(16);
        private Loop[] _loops;
        private Material[] _paint = new Material[PaintCount];
        private Material _chrome, _glass, _tire, _trim, _luggage, _headlight, _taillight;

        private readonly Transform[] _carRoots = new Transform[TotalCars];
        private readonly int[] _carLoop = new int[TotalCars];
        private readonly float[] _carArc = new float[TotalCars];
        private readonly float[] _carSpeed = new float[TotalCars];
        private readonly float[] _carYaw = new float[TotalCars];
        private readonly Vector3[] _carPos = new Vector3[TotalCars];
        private int _carCount;

        private bool _built;
        private bool _failed;
        private bool _destroyed;

        public bool IsBuilt { get { return _built && !_failed && !_destroyed; } }
        public int CarCount { get { return _carCount; } }

        /// <summary>World position of car i's root (road top height). Vector3.zero for an invalid index.</summary>
        public Vector3 CarPosition(int i)
        {
            if (i < 0 || i >= _carCount) return Vector3.zero;
            return _carPos[i];
        }

        /// <summary>Current yaw in degrees (0 = +Z) of car i. 0 for an invalid index.</summary>
        public float CarYaw(int i)
        {
            if (i < 0 || i >= _carCount) return 0f;
            return _carYaw[i];
        }

        /// <summary>Constant speed in m/s of car i. 0 for an invalid index.</summary>
        public float CarSpeed(int i)
        {
            if (i < 0 || i >= _carCount) return 0f;
            return _carSpeed[i];
        }

        /// <summary>Which loop car i drives on (0 = Loop A C3xR3, 1 = Loop B C2xR3, 2 = Loop C C2xR2, 3 = Loop D C1xR2; -1 for an invalid index).</summary>
        public int CarLoop(int i)
        {
            if (i < 0 || i >= _carCount) return -1;
            return _carLoop[i];
        }

        /// <summary>Arc-length perimeter in metres of loop 0..3 (0 for an invalid index).</summary>
        public float LoopPerimeter(int loopIndex)
        {
            if (!_built || _loops == null || loopIndex < 0 || loopIndex >= _loops.Length || _loops[loopIndex] == null) return 0f;
            return _loops[loopIndex].perimeter;
        }

        // ------------------------------------------------------------------ bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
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
            Scene active = SceneManager.GetActiveScene();
            string sceneName = active.name ?? "";
            if (sceneName.IndexOf(AshfordToken, StringComparison.OrdinalIgnoreCase) < 0) return;
            if (Instance != null && Instance.gameObject != null && Instance.gameObject.scene == active) return;
            if (FindAnyObjectByType<TownTraffic>() != null) return;
            GameObject go = new GameObject(RootName);
            go.AddComponent<TownTraffic>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            BuildOnce();
        }

        /// <summary>
        /// Builds loops, materials and the 12 cars once (idempotent). Also safe to call directly.
        /// </summary>
        public void BuildOnce()
        {
            if (_built || _destroyed) return;
            _built = true;

            Shader litShader = FindShader(LitShaderName);
            if (litShader == null) litShader = FindShader(LitFallbackShaderName);
            if (litShader == null)
            {
                _failed = true;
                return;
            }
            Shader glowShader = FindShader(EmissiveShaderName);
            bool nativeGlow = glowShader != null;
            if (glowShader == null) glowShader = litShader;

            try
            {
                for (int i = 0; i < _paint.Length; i++)
                    _paint[i] = Own(CreateLit(litShader, "TownTraffic_Paint_" + i, PaintColors[i], 0.22f, 0.68f));
                _chrome = Own(CreateLit(litShader, "TownTraffic_Chrome", ChromeColor, 0.80f, 0.82f));
                _glass = Own(CreateLit(litShader, "TownTraffic_Glass", GlassColor, 0.25f, 0.90f));
                _tire = Own(CreateLit(litShader, "TownTraffic_Tire", TireColor, 0.0f, 0.22f));
                _trim = Own(CreateLit(litShader, "TownTraffic_Trim", TrimColor, 0.30f, 0.40f));
                _luggage = Own(CreateLit(litShader, "TownTraffic_Luggage", LuggageColor, 0.0f, 0.30f));
                _headlight = Own(CreateEmissive(glowShader, nativeGlow, "TownTraffic_Headlight", HeadlightBaseColor, HeadlightEmission));
                _taillight = Own(CreateEmissive(glowShader, nativeGlow, "TownTraffic_Taillight", TaillightBaseColor, TaillightEmission));
            }
            catch (Exception)
            {
                _failed = true;
                return;
            }

            GrandTownLayout plan = null;
            try { plan = GrandTownPlan.Build(CityId, PlanSeed); }
            catch (Exception) { plan = null; }

            _loops = new Loop[LoopCount];
            // Loop A (block C3 x R3): Main St E -> East Avenue S -> North Street W -> Center Street N.
            // v5 lane corners (42.5,28.0) (117.5,28.0) (117.5,81.5) (42.5,81.5).
            _loops[LoopA] = BuildLoop(
                new[] { new Vector2(44f, 30f), new Vector2(116f, 30f), new Vector2(116f, 80f), new Vector2(44f, 80f) },
                new[] { "Main St", "East Avenue", "North Street", "Center Street" },
                plan);
            // Loop B (block C2 x R3): Main St E -> Center Street S -> North Street W -> Founders Avenue N.
            // v5 lane corners (-29.5,28.0) (45.5,28.0) (45.5,81.5) (-29.5,81.5).
            _loops[LoopB] = BuildLoop(
                new[] { new Vector2(-28f, 30f), new Vector2(44f, 30f), new Vector2(44f, 80f), new Vector2(-28f, 80f) },
                new[] { "Main St", "Center Street", "North Street", "Founders Avenue" },
                plan);
            // Loop C (block C2 x R2): South Street E -> Center Street S -> Main St W -> Founders Avenue N.
            // v5 lane corners (-29.5,-21.5) (45.5,-21.5) (45.5,32.0) (-29.5,32.0).
            _loops[LoopC] = BuildLoop(
                new[] { new Vector2(-28f, -20f), new Vector2(44f, -20f), new Vector2(44f, 30f), new Vector2(-28f, 30f) },
                new[] { "South Street", "Center Street", "Main St", "Founders Avenue" },
                plan);
            // Loop D (block C1 x R2): South Street W -> Downtown Avenue S -> Main St West E -> Founders Avenue N.
            // v5 lane corners (-29.5,-18.5) (-97.75,-18.5) (-97.75,28.0) (-29.5,28.0) (Downtown Ave 7.5 m -> offset 2.25).
            _loops[LoopD] = BuildLoop(
                new[] { new Vector2(-28f, -20f), new Vector2(-100f, -20f), new Vector2(-100f, 30f), new Vector2(-28f, 30f) },
                new[] { "South Street", "Downtown Avenue", "Main St West", "Founders Avenue" },
                plan);

            for (int loop = 0; loop < LoopCount; loop++)
            {
                Loop L = _loops[loop];
                float[] speeds = LoopSpeeds[loop];
                float startArc = LoopStartArc[loop];
                for (int k = 0; k < CarsPerLoop; k++)
                {
                    int idx = loop * CarsPerLoop + k;
                    if (L == null || L.perimeter <= 0f) continue;
                    _carLoop[idx] = loop;
                    _carSpeed[idx] = speeds[k];
                    float arc = startArc + k * (L.perimeter / CarsPerLoop);
                    _carArc[idx] = Mathf.Repeat(arc, L.perimeter);
                    // Deterministic muted paint cycle: white, silver, slate blue, dark red.
                    Material body = _paint[idx % _paint.Length];
                    Transform root = BuildCar(idx, body, idx == RackCarIndex);
                    if (root == null) continue;
                    _carRoots[idx] = root;
                    _carCount = idx + 1;
                    PlaceCar(idx, 0f);
                }
            }
            Debug.Log("[TownTraffic] built " + _carCount + " cars on " + LoopCount + " traffic loops");
        }

        private Material Own(Material m)
        {
            if (m != null) _owned.Add(m);
            return m;
        }

        // ------------------------------------------------------------------ frame update

        private void Update()
        {
            if (!IsBuilt || _carCount <= 0) return;
            float dt = Time.deltaTime;
            if (dt <= 0f || float.IsNaN(dt)) return;
            if (dt > MaxDeltaTime) dt = MaxDeltaTime;
            for (int i = 0; i < _carCount; i++)
            {
                Loop L = _loops[_carLoop[i]];
                if (L == null) continue;
                float s = _carArc[i] + _carSpeed[i] * dt;
                if (s >= L.perimeter) s %= L.perimeter;
                _carArc[i] = s;
                PlaceCar(i, dt);
            }
        }

        /// <summary>Positions car i from its arc length; yaw eases toward the leg tangent at dt &gt; 0 (snaps at dt = 0).</summary>
        private void PlaceCar(int i, float dt)
        {
            Loop L = _loops[_carLoop[i]];
            if (L == null) return;
            float s = _carArc[i];
            int seg = CornersPerLoop - 1;
            for (int k = 0; k < CornersPerLoop - 1; k++)
            {
                if (s < L.cum[k + 1]) { seg = k; break; }
            }
            float len = L.segLen[seg];
            float t = len > 0f ? (s - L.cum[seg]) / len : 0f;
            Vector3 a = L.corners[seg];
            Vector3 b = L.corners[(seg + 1) % CornersPerLoop];
            Vector3 pos = new Vector3(a.x + (b.x - a.x) * t, RoadTopY, a.z + (b.z - a.z) * t);
            float targetYaw = L.segYaw[seg];
            float yaw = dt <= 0f ? targetYaw : Mathf.MoveTowardsAngle(_carYaw[i], targetYaw, YawDegPerSec * dt);
            _carPos[i] = pos;
            _carYaw[i] = yaw;
            Transform root = _carRoots[i];
            if (root != null)
            {
                root.position = pos;
                root.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }

        private void OnDestroy()
        {
            _destroyed = true;
            _built = false;
            if (Instance == this) Instance = null;
            for (int i = 0; i < _carRoots.Length; i++) _carRoots[i] = null;
            _carCount = 0;
            if (gameObject != null) Destroy(gameObject);
            for (int i = 0; i < _owned.Count; i++)
            {
                Material m = _owned[i];
                if (m != null) Destroy(m);
            }
            _owned.Clear();
            for (int i = 0; i < _paint.Length; i++) _paint[i] = null;
            _chrome = _glass = _tire = _trim = _luggage = _headlight = _taillight = null;
            _loops = null;
        }

        // ------------------------------------------------------------------ loop math

        /// <summary>
        /// Builds a closed 4-leg loop from centreline corners + the street name of each leg.
        /// Lane corner i = centre[i] + right(incoming leg) * off + right(outgoing leg) * off,
        /// where right(forward) = (forward.z, -forward.x) in XZ (right-hand traffic).
        /// </summary>
        private static Loop BuildLoop(Vector2[] centre, string[] streets, GrandTownLayout plan)
        {
            int n = centre.Length;
            float[] off = new float[n];
            Vector2[] right = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                StreetSpec s = plan != null && streets[i] != null ? plan.StreetByName(streets[i]) : null;
                float half = s != null ? s.width * 0.5f : 6f;
                // Compact v5: lane offset = street half-width - 1.5 m (6.0 -> 1.5, 6.5 -> 1.75, 7.0 -> 2.0, 7.5 -> 2.25).
                off[i] = Mathf.Max(0.75f, half - LaneKerbClearance);
                Vector2 d = centre[(i + 1) % n] - centre[i];
                float mag = d.magnitude;
                d = mag > 0.0001f ? d / mag : new Vector2(1f, 0f);
                right[i] = new Vector2(d.y, -d.x);
            }

            Loop L = new Loop();
            L.corners = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                int prev = (i + n - 1) % n;
                Vector2 p = centre[i] + right[prev] * off[prev] + right[i] * off[i];
                L.corners[i] = new Vector3(p.x, RoadTopY, p.y);
            }

            L.segLen = new float[n];
            L.cum = new float[n + 1];
            L.segYaw = new float[n];
            L.cum[0] = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = L.corners[i];
                Vector3 b = L.corners[(i + 1) % n];
                float dx = b.x - a.x, dz = b.z - a.z;
                float len = Mathf.Sqrt(dx * dx + dz * dz);
                L.segLen[i] = len;
                L.cum[i + 1] = L.cum[i] + len;
                L.segYaw[i] = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
            }
            L.perimeter = L.cum[n];
            return L;
        }

        // ------------------------------------------------------------------ car visual

        /// <summary>
        /// Builds one high-poly compact 4-door sedan from shared TownMeshKit meshes:
        /// 1 smooth CarShell body (paint + tinted glass submeshes), 4 smooth 24-side cylinder wheels +
        /// 4 chrome hubcaps, 2 beveled bumpers, beveled grille, 2 warm headlights, 2 red taillights,
        /// 2 beveled side mirrors, plus (roofRack, one car) a subtle beveled roof rack + luggage.
        /// All lights use steady emissive materials (never animated or pulsed).
        /// Root LODGroup: one level at 0.10 listing the detail renderers (13 plain / 15 with roof rack);
        /// Body and the 4 Wheel_* renderers are in no LOD level and stay drawn at any distance.
        /// </summary>
        private Transform BuildCar(int index, Material paint, bool roofRack)
        {
            GameObject go = new GameObject(CarNamePrefix + index);
            Transform root = go.transform;
            root.SetParent(transform, false);
            root.position = new Vector3(0f, RoadTopY, 0f);

            // Solid box collider on the car root only (full sedan silhouette, non-trigger) + kinematic body.
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, BodyCentreY, 0f);
            box.size = new Vector3(BodyWidth, BodyHeight, BodyLength);
            box.isTrigger = false;
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;

            Quaternion none = Quaternion.identity;
            Quaternion axle = Quaternion.Euler(0f, 0f, 90f);
            if (paint == null) paint = _trim;
            Material glass = _glass != null ? _glass : paint;
            Material tire = _tire != null ? _tire : _trim;
            Material chrome = _chrome != null ? _chrome : paint;
            Material trim = _trim != null ? _trim : paint;
            Material headlight = _headlight != null ? _headlight : paint;
            Material taillight = _taillight != null ? _taillight : paint;

            // 1: smooth sedan shell (submesh 0 = paint, submesh 1 = dark tinted glass).
            TownMeshKit.MeshObject("Body", TownMeshKit.CarShell(), new Material[] { paint, glass }, root);

            // 2-9: 4 smooth 24-side wheels (axis along X) + 4 chrome hubcaps on the outer faces.
            Vector3 wheelScale = new Vector3(WheelDiameter, WheelWidth, WheelDiameter);
            Vector3 hubScale = new Vector3(HubDiameter, HubWidth, HubDiameter);
            AddMesh(root, "Wheel_FL", TownMeshKit.SmoothCylinder(24), tire, new Vector3(-WheelX, WheelRadius, WheelZ), wheelScale, axle);
            AddMesh(root, "Wheel_FR", TownMeshKit.SmoothCylinder(24), tire, new Vector3(WheelX, WheelRadius, WheelZ), wheelScale, axle);
            AddMesh(root, "Wheel_RL", TownMeshKit.SmoothCylinder(24), tire, new Vector3(-WheelX, WheelRadius, -WheelZ), wheelScale, axle);
            AddMesh(root, "Wheel_RR", TownMeshKit.SmoothCylinder(24), tire, new Vector3(WheelX, WheelRadius, -WheelZ), wheelScale, axle);
            AddMesh(root, "Hubcap_FL", TownMeshKit.SmoothCylinder(24), chrome, new Vector3(-HubX, WheelRadius, WheelZ), hubScale, axle);
            AddMesh(root, "Hubcap_FR", TownMeshKit.SmoothCylinder(24), chrome, new Vector3(HubX, WheelRadius, WheelZ), hubScale, axle);
            AddMesh(root, "Hubcap_RL", TownMeshKit.SmoothCylinder(24), chrome, new Vector3(-HubX, WheelRadius, -WheelZ), hubScale, axle);
            AddMesh(root, "Hubcap_RR", TownMeshKit.SmoothCylinder(24), chrome, new Vector3(HubX, WheelRadius, -WheelZ), hubScale, axle);

            // 10-11: dark satin beveled front + rear bumpers (outer faces z +-2.21 -> 4.42 m overall length).
            Mesh bevel = TownMeshKit.BeveledBox(0.12f);
            AddMesh(root, "Bumper_F", bevel, trim, new Vector3(0f, BumperY, BumperZ), new Vector3(BumperWidth, BumperHeight, BumperDepth), none);
            AddMesh(root, "Bumper_R", bevel, trim, new Vector3(0f, BumperY, -BumperZ), new Vector3(BumperWidth, BumperHeight, BumperDepth), none);

            // 12: small beveled dark grille between the headlights.
            AddMesh(root, "Grille", bevel, trim, new Vector3(0f, GrilleY, GrilleZ), new Vector3(GrilleWidth, GrilleHeight, GrilleDepth), none);

            // 13-16: 2 warm pale-yellow static-Glow headlights + 2 steady red taillights (no animation).
            AddMesh(root, "Headlight_L", bevel, headlight, new Vector3(-HeadlightX, HeadlightY, LightZ), new Vector3(HeadlightWidth, HeadlightHeight, HeadlightDepth), none);
            AddMesh(root, "Headlight_R", bevel, headlight, new Vector3(HeadlightX, HeadlightY, LightZ), new Vector3(HeadlightWidth, HeadlightHeight, HeadlightDepth), none);
            AddMesh(root, "Taillight_L", bevel, taillight, new Vector3(-TaillightX, TaillightY, -LightZ), new Vector3(TaillightWidth, TaillightHeight, TaillightDepth), none);
            AddMesh(root, "Taillight_R", bevel, taillight, new Vector3(TaillightX, TaillightY, -LightZ), new Vector3(TaillightWidth, TaillightHeight, TaillightDepth), none);

            // 17-18: small beveled side mirrors (dark satin trim).
            AddMesh(root, "Mirror_L", bevel, trim, new Vector3(-MirrorX, MirrorY, MirrorZ), new Vector3(MirrorWidth, MirrorHeight, MirrorDepth), none);
            AddMesh(root, "Mirror_R", bevel, trim, new Vector3(MirrorX, MirrorY, MirrorZ), new Vector3(MirrorWidth, MirrorHeight, MirrorDepth), none);

            // 19-20 (one car only): subtle low beveled roof rack + tan leather luggage.
            if (roofRack)
            {
                AddMesh(root, "RoofRack", bevel, trim, new Vector3(0f, RackY, RackCentreZ), new Vector3(RackWidth, RackHeight, RackLength), none);
                Material luggage = _luggage != null ? _luggage : trim;
                AddMesh(root, "Luggage", bevel, luggage, new Vector3(0f, LuggageY, LuggageCentreZ), new Vector3(LuggageWidth, LuggageHeight, LuggageLength), none);
            }

            // LOD: one LODGroup on the car root, one level (0.10) = the detail parts by child name.
            // Body (CarShell) and the 4 Wheel_* renderers are in NO level, so the low silhouette is always drawn.
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            int detailCount = 0;
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null && IsTrafficCarDetail(renderers[i].gameObject.name)) detailCount++;
            if (detailCount > 0)
            {
                Renderer[] detailRenderers = new Renderer[detailCount];
                int d = 0;
                for (int i = 0; i < renderers.Length; i++)
                    if (renderers[i] != null && IsTrafficCarDetail(renderers[i].gameObject.name)) detailRenderers[d++] = renderers[i];
                // Hubcaps, bumpers, grille, lights and mirrors do not cast sun shadows (body + wheels keep casting).
                for (int i = 0; i < detailRenderers.Length; i++)
                    if (detailRenderers[i] != null) detailRenderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                LODGroup lg = go.GetComponent<LODGroup>();
                if (lg == null) lg = go.AddComponent<LODGroup>();
                if (lg != null)
                {
                    lg.SetLODs(new[] { new LOD(CarDetailTransition, detailRenderers) });
                    lg.RecalculateBounds();
                }
            }

            return root;
        }

        /// <summary>True for the small car detail parts that form the car LODGroup's single level:
        /// 4 Hubcap_*, Bumper_F/R, Grille, Headlight_L/R, Taillight_L/R, Mirror_L/R and (roof-rack car)
        /// RoofRack + Luggage. False for Body and the 4 Wheel_* renderers (never in a LOD level).</summary>
        public static bool IsTrafficCarDetail(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (name == "Body") return false;
            if (name.StartsWith("Wheel_", StringComparison.Ordinal)) return false;
            if (name.StartsWith("Hubcap_", StringComparison.Ordinal)) return true;
            if (name.StartsWith("Bumper_", StringComparison.Ordinal)) return true;
            if (name.StartsWith("Headlight_", StringComparison.Ordinal)) return true;
            if (name.StartsWith("Taillight_", StringComparison.Ordinal)) return true;
            if (name.StartsWith("Mirror_", StringComparison.Ordinal)) return true;
            if (name == "Grille" || name == "RoofRack" || name == "Luggage") return true;
            return false;
        }

        /// <summary>One high-poly mesh child (TownMeshKit.MeshObject: MeshFilter + MeshRenderer only, no collider).</summary>
        private static Transform AddMesh(Transform parent, string name, Mesh mesh, Material material, Vector3 localPos, Vector3 localScale, Quaternion localRotation)
        {
            GameObject go = TownMeshKit.MeshObject(name, mesh, material, parent);
            if (go == null) return null;
            Transform t = go.transform;
            t.localPosition = localPos;
            t.localRotation = localRotation;
            t.localScale = localScale;
            return t;
        }

        // ------------------------------------------------------------------ materials

        private static Shader FindShader(string shaderName)
        {
            try { return Shader.Find(shaderName); }
            catch (Exception) { return null; }
        }

        private static Material CreateLit(Shader shader, string name, Color baseColor, float metallic, float smoothness)
        {
            Material m = new Material(shader);
            m.name = name;
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, baseColor);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, baseColor);
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, metallic);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, smoothness);
            return m;
        }

        private static Material CreateEmissive(Shader shader, bool nativeGlow, string name, Color baseColor, Color emission)
        {
            Material m = new Material(shader);
            m.name = name;
            if (nativeGlow)
            {
                // Underlord/EmissiveGlow: output = _BaseMap * _BaseColor * _EmissionColor (HDR).
                if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, Color.white);
                if (m.HasProperty(ColorId)) m.SetColor(ColorId, Color.white);
                if (m.HasProperty(EmissionColorId)) m.SetColor(EmissionColorId, emission);
            }
            else
            {
                if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, baseColor);
                if (m.HasProperty(ColorId)) m.SetColor(ColorId, baseColor);
                if (m.HasProperty(EmissionColorId)) m.SetColor(EmissionColorId, emission);
                m.EnableKeyword("_EMISSION");
            }
            return m;
        }
    }
}
