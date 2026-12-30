using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Ashford rework town-life traffic v3 (visual only, runtime-built, no assets on disk).
    ///   * Self-bootstraps on Ashford scenes (active scene name contains "Ashford", case-insensitive):
    ///     root GameObject "TownTraffic", component on the same GameObject.
    ///   * FOUR closed right-hand-traffic loops on the v3 regular street grid, lane offset 2.4 m to the
    ///     RIGHT of the driving direction (street widths read from GrandTownPlan.Build("ashford", 1234);
    ///     lane corner i = centre[i] + right(incoming leg) * off + right(outgoing leg) * off,
    ///     right(forward) = (forward.z, -forward.x)):
    ///       Loop A (block C3 x R3, 0): Main St east (44,30)->(116,30) | East Avenue south (116,30)->(116,80)
    ///                                  | North Street west (116,80)->(44,80) | Center Street north (44,80)->(44,30)
    ///                                  lane corners (41.6,27.6) (118.4,27.6) (118.4,82.4) (41.6,82.4) = 263.2 m
    ///       Loop B (block C2 x R3, 1): Main St east (-28,30)->(44,30) | Center Street south (44,30)->(44,80)
    ///                                  | North Street west (44,80)->(-28,80) | Founders Avenue north (-28,80)->(-28,30)
    ///                                  lane corners (-30.4,27.6) (46.4,27.6) (46.4,82.4) (-30.4,82.4) = 263.2 m
    ///       Loop C (block C2 x R2, 2): South Street east (-28,-20)->(44,-20) | Center Street south (44,-20)->(44,30)
    ///                                  | Main St west (44,30)->(-28,30) | Founders Avenue north (-28,30)->(-28,-20)
    ///                                  lane corners (-30.4,-22.4) (46.4,-22.4) (46.4,32.4) (-30.4,32.4) = 263.2 m
    ///       Loop D (block C1 x R2, 3): South Street west (-28,-20)->(-100,-20) | Downtown Avenue south (-100,-20)->(-100,30)
    ///                                  | Main St West east (-100,30)->(-28,30) | Founders Avenue north (-28,30)->(-28,-20)
    ///                                  lane corners (-30.4,-17.6) (-97.6,-17.6) (-97.6,27.6) (-30.4,27.6) = 224.8 m
    ///     All legs stay inside the street asphalt (lane centre at least 2.6 m from the kerb, car body half
    ///     width 0.89 m) and clear of the 5 reworkSites: closest are Loop A's Main St lane vs row_a/kiosks
    ///     (4.6 m), Loop B's North Street lane vs shroom (3.6 m), Loop C's Main St lane vs motel (4.6 m) and
    ///     Loop D's Founders Avenue lane vs row_a (10.4 m). Clear of every locked-district gate barrier:
    ///     motel_row gate (140,30) is 21.7 m from the nearest lane corner (118.4,27.6); cannery gate
    ///     (-100,-62) is 44.4 m south of Loop D's lowest lane z = -17.6; foundry gate (252,30) is 133.6 m
    ///     east; skyline gate (170,120) is 63.8 m north-east of Loop A's corner (118.4,82.4); hillside
    ///     gate (-102,30) sits on Hillside Road at x = -102, 5.0 m from Loop D's corner (-97.6,27.6).
    ///     Main St East (unlockLevel 2) carries no car, and no loop reaches x > 118.4.
    ///   * 3 primitive-built compact 4-door sedans per loop (12 total), spaced evenly by arc length along
    ///     the loop perimeter, constant deterministic speed per car, starting phase offset per loop.
    ///   * Car model: 24 primitives per car, compact Schedule-I sedan ~4.42 m long x 1.82 m wide x 1.45 m
    ///     tall - lower body, pitched hood, trunk, dark tinted glass cabin core, SLOPED windshield (37 deg)
    ///     + SLOPED rear glass (45.5 deg) in dark tinted glass (0.10, 0.14, 0.20, smoothness 0.90), roof
    ///     (two-tone roof paint on car 7), 4 dark tires + 4 chrome hubcaps, dark front/rear bumpers,
    ///     grille, 2 warm pale-yellow emissive headlights, 2 red taillights; car 2 carries a trim roof
    ///     rack + tan leather luggage instead of the two side mirrors (still 24 parts).
    ///   * Eight paint variants (red, blue, white, silver, dark green, taxi yellow, charcoal, teal) + 1
    ///     two-tone (blue body, white roof); lit materials cached once and destroyed in OnDestroy;
    ///     emissive headlights (warm) + taillights (red) via Underlord/EmissiveGlow (fallback lit).
    ///   * Collider: one BoxCollider on the car root (body volume only, non-trigger) + kinematic
    ///     Rigidbody, so the player bumps into them; child primitives carry no colliders.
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

        /// <summary>Lane centre offset from the street centreline, metres to the RIGHT of travel.</summary>
        public const float LaneOffset = 2.4f;
        /// <summary>Minimum gap kept between the lane centre and the kerb, metres.</summary>
        public const float LaneKerbClearance = 1.2f;

        public const float RoadTopY = 0.03f;
        public const float YawDegPerSec = 6f * 57.29578f; // 6 rad/s angular lerp at corners
        public const float MaxDeltaTime = 0.25f;

        // Car geometry (metres, vehicle local space: forward = +Z, root at road top).
        // Collider volume on the root: full sedan silhouette 4.42 L x 1.82 W x 1.44 H.
        public const float BodyLength = 4.42f, BodyHeight = 1.44f, BodyWidth = 1.82f, BodyCentreY = 0.72f;

        // Lower body shell (y 0.31..0.85), narrower than the track so the tires + hubcaps read from the side.
        public const float ShellWidth = 1.72f, ShellHeight = 0.54f, ShellCentreY = 0.58f, ShellLength = 4.30f;
        // Hood and trunk decks sit on the body top and pitch 2.5 deg down toward the nose / tail.
        public const float HoodWidth = 1.62f, HoodLength = 1.14f, HoodHeight = 0.10f, HoodY = 0.845f, HoodZ = 1.56f, HoodPitch = 2.5f;
        public const float TrunkWidth = 1.62f, TrunkLength = 0.82f, TrunkHeight = 0.10f, TrunkY = 0.845f, TrunkZ = -1.72f, TrunkPitch = -2.5f;
        // Dark glass cabin core (side windows), y 0.84..1.33.
        public const float GlassWidth = 1.44f, GlassHeight = 0.49f, GlassLength = 0.93f, GlassCentreY = 1.085f, GlassCentreZ = -0.135f;
        // Sloped windshield (cowl z 1.00 y 0.86 -> roof z 0.28 y 1.41) and sloped rear glass (deck z -1.11 -> roof z -0.57).
        public const float WindshieldWidth = 1.50f, WindshieldLength = 0.90f, WindshieldThickness = 0.05f, WindshieldY = 1.135f, WindshieldZ = 0.64f, WindshieldPitch = 37.1f;
        public const float RearGlassWidth = 1.46f, RearGlassLength = 0.76f, RearGlassThickness = 0.05f, RearGlassY = 1.135f, RearGlassZ = -0.84f, RearGlassPitch = -45.5f;
        public const float RoofWidth = 1.52f, RoofLength = 1.00f, RoofHeight = 0.07f, RoofCentreY = 1.415f, RoofCentreZ = -0.14f;
        // 4 wheels (axis along X, cylinder rotated 90 deg about Z) + chrome hubcaps on the outer faces.
        public const float WheelRadius = 0.31f, WheelWidth = 0.22f, WheelX = 0.80f, WheelZ = 1.36f;
        public const float HubDiameter = 0.36f, HubWidth = 0.04f, HubX = 0.905f;
        // Bumpers (outer faces at z +-2.21 -> 4.42 m overall), grille, lights.
        public const float BumperY = 0.42f, BumperHeight = 0.17f, BumperDepth = 0.14f, BumperZ = 2.14f, BumperWidth = 1.82f;
        public const float GrilleY = 0.60f, GrilleWidth = 0.74f, GrilleHeight = 0.16f, GrilleDepth = 0.04f, GrilleZ = 2.16f;
        public const float HeadlightX = 0.60f, HeadlightY = 0.62f, HeadlightWidth = 0.34f, HeadlightHeight = 0.13f, HeadlightDepth = 0.06f;
        public const float TaillightX = 0.62f, TaillightY = 0.64f, TaillightWidth = 0.34f, TaillightHeight = 0.12f, TaillightDepth = 0.06f;
        public const float LightZ = 2.16f;
        public const float MirrorX = 0.83f, MirrorY = 0.95f, MirrorZ = 0.86f;
        public const float RackWidth = 1.20f, RackHeight = 0.04f, RackLength = 1.10f, RackY = 1.465f, RackCentreZ = -0.14f;
        public const float LuggageWidth = 0.80f, LuggageHeight = 0.22f, LuggageLength = 0.90f, LuggageY = 1.59f, LuggageCentreZ = -0.16f;

        /// <summary>Car that gets the two-tone paint (blue body, white roof) instead of the plain per-index paint.</summary>
        public const int TwoToneCarIndex = 7;
        public const int TwoToneBodyPaint = 1;  // blue
        public const int TwoToneRoofPaint = 2;  // white
        /// <summary>Car that carries the roof rack + luggage (uses its 2 mirror slots, still 24 primitives).</summary>
        public const int RackCarIndex = 2;

        public const string LitShaderName = "Universal Render Pipeline/Lit";
        public const string LitFallbackShaderName = "Standard";
        public const string EmissiveShaderName = "Underlord/EmissiveGlow";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static readonly Color[] PaintColors =
        {
            new Color(0.66f, 0.13f, 0.12f, 1f), // red
            new Color(0.16f, 0.32f, 0.62f, 1f), // blue
            new Color(0.86f, 0.87f, 0.84f, 1f), // white
            new Color(0.62f, 0.65f, 0.68f, 1f), // silver
            new Color(0.12f, 0.28f, 0.18f, 1f), // dark green
            new Color(0.88f, 0.68f, 0.10f, 1f), // taxi yellow
            new Color(0.16f, 0.17f, 0.19f, 1f), // charcoal
            new Color(0.10f, 0.44f, 0.44f, 1f)  // teal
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

        private static readonly Color ChromeColor = new Color(0.82f, 0.85f, 0.88f, 1f);
        // Dark tinted glass (replaces the old flat light-grey sheet).
        private static readonly Color GlassColor = new Color(0.10f, 0.14f, 0.20f, 1f);
        private static readonly Color TireColor = new Color(0.07f, 0.07f, 0.08f, 1f);
        private static readonly Color TrimColor = new Color(0.10f, 0.10f, 0.11f, 1f);
        private static readonly Color LuggageColor = new Color(0.58f, 0.40f, 0.24f, 1f); // tan leather
        private static readonly Color HeadlightBaseColor = new Color(1.00f, 0.90f, 0.66f, 1f);
        private static readonly Color HeadlightEmission = new Color(2.60f, 2.00f, 1.05f, 1f);
        private static readonly Color TaillightBaseColor = new Color(0.85f, 0.10f, 0.08f, 1f);
        private static readonly Color TaillightEmission = new Color(2.40f, 0.28f, 0.20f, 1f);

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
        private Material[] _paint = new Material[PaintColors.Length];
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
                    _paint[i] = Own(CreateLit(litShader, "TownTraffic_Paint_" + i, PaintColors[i], 0.35f, 0.72f));
                _chrome = Own(CreateLit(litShader, "TownTraffic_Chrome", ChromeColor, 0.85f, 0.85f));
                _glass = Own(CreateLit(litShader, "TownTraffic_Glass", GlassColor, 0.35f, 0.90f));
                _tire = Own(CreateLit(litShader, "TownTraffic_Tire", TireColor, 0.0f, 0.25f));
                _trim = Own(CreateLit(litShader, "TownTraffic_Trim", TrimColor, 0.45f, 0.42f));
                _luggage = Own(CreateLit(litShader, "TownTraffic_Luggage", LuggageColor, 0.0f, 0.35f));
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
            _loops[LoopA] = BuildLoop(
                new[] { new Vector2(44f, 30f), new Vector2(116f, 30f), new Vector2(116f, 80f), new Vector2(44f, 80f) },
                new[] { "Main St", "East Avenue", "North Street", "Center Street" },
                plan);
            // Loop B (block C2 x R3): Main St E -> Center Street S -> North Street W -> Founders Avenue N.
            _loops[LoopB] = BuildLoop(
                new[] { new Vector2(-28f, 30f), new Vector2(44f, 30f), new Vector2(44f, 80f), new Vector2(-28f, 80f) },
                new[] { "Main St", "Center Street", "North Street", "Founders Avenue" },
                plan);
            // Loop C (block C2 x R2): South Street E -> Center Street S -> Main St W -> Founders Avenue N.
            _loops[LoopC] = BuildLoop(
                new[] { new Vector2(-28f, -20f), new Vector2(44f, -20f), new Vector2(44f, 30f), new Vector2(-28f, 30f) },
                new[] { "South Street", "Center Street", "Main St", "Founders Avenue" },
                plan);
            // Loop D (block C1 x R2): South Street W -> Downtown Avenue S -> Main St West E -> Founders Avenue N.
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
                    Material body = _paint[idx % _paint.Length];
                    Material roof = body;
                    if (idx == TwoToneCarIndex)
                    {
                        body = _paint[TwoToneBodyPaint];
                        roof = _paint[TwoToneRoofPaint];
                    }
                    Transform root = BuildCar(idx, body, roof, idx == RackCarIndex);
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
                off[i] = Mathf.Clamp(Mathf.Min(LaneOffset, half - LaneKerbClearance), 1.6f, 3.0f);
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
        /// Builds one compact 4-door sedan: exactly 24 primitives (lower body, pitched hood, trunk, dark
        /// glass cabin core, sloped windshield, sloped rear glass, roof, 4 tires, 4 hubcaps, 2 bumpers,
        /// grille, 2 headlights, 2 taillights and either 2 side mirrors or - when
        /// <paramref name="roofRack"/> - a roof rack + tan leather luggage).
        /// </summary>
        private Transform BuildCar(int index, Material bodyPaint, Material roofPaint, bool roofRack)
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
            if (bodyPaint == null) bodyPaint = _trim;
            if (roofPaint == null) roofPaint = bodyPaint;

            // 1-3: lower body shell + hood + trunk decks (three-box silhouette, decks pitch 2.5 deg).
            AddPart(root, "Body", PrimitiveType.Cube, new Vector3(0f, ShellCentreY, 0f), new Vector3(ShellWidth, ShellHeight, ShellLength), none, bodyPaint);
            AddPart(root, "Hood", PrimitiveType.Cube, new Vector3(0f, HoodY, HoodZ), new Vector3(HoodWidth, HoodHeight, HoodLength), Quaternion.Euler(HoodPitch, 0f, 0f), bodyPaint);
            AddPart(root, "Trunk", PrimitiveType.Cube, new Vector3(0f, TrunkY, TrunkZ), new Vector3(TrunkWidth, TrunkHeight, TrunkLength), Quaternion.Euler(TrunkPitch, 0f, 0f), bodyPaint);

            // 4-6: dark tinted greenhouse - side-window core, SLOPED windshield and SLOPED rear glass.
            AddPart(root, "Glass", PrimitiveType.Cube, new Vector3(0f, GlassCentreY, GlassCentreZ), new Vector3(GlassWidth, GlassHeight, GlassLength), none, _glass);
            AddPart(root, "Windshield", PrimitiveType.Cube, new Vector3(0f, WindshieldY, WindshieldZ), new Vector3(WindshieldWidth, WindshieldThickness, WindshieldLength), Quaternion.Euler(WindshieldPitch, 0f, 0f), _glass);
            AddPart(root, "RearGlass", PrimitiveType.Cube, new Vector3(0f, RearGlassY, RearGlassZ), new Vector3(RearGlassWidth, RearGlassThickness, RearGlassLength), Quaternion.Euler(RearGlassPitch, 0f, 0f), _glass);

            // 7: roof panel (top y = 1.45 = car height; two-tone roof paint on car 7).
            AddPart(root, "Roof", PrimitiveType.Cube, new Vector3(0f, RoofCentreY, RoofCentreZ), new Vector3(RoofWidth, RoofHeight, RoofLength), none, roofPaint);

            // 8-15: 4 tires (cylinders, axis along X) + 4 chrome hubcaps on the outer faces.
            Vector3 wheelScale = new Vector3(WheelRadius * 2f, WheelWidth * 0.5f, WheelRadius * 2f);
            Vector3 hubScale = new Vector3(HubDiameter, HubWidth * 0.5f, HubDiameter);
            AddPart(root, "Wheel_FL", PrimitiveType.Cylinder, new Vector3(-WheelX, WheelRadius, WheelZ), wheelScale, axle, _tire);
            AddPart(root, "Wheel_FR", PrimitiveType.Cylinder, new Vector3(WheelX, WheelRadius, WheelZ), wheelScale, axle, _tire);
            AddPart(root, "Wheel_RL", PrimitiveType.Cylinder, new Vector3(-WheelX, WheelRadius, -WheelZ), wheelScale, axle, _tire);
            AddPart(root, "Wheel_RR", PrimitiveType.Cylinder, new Vector3(WheelX, WheelRadius, -WheelZ), wheelScale, axle, _tire);
            AddPart(root, "Hubcap_FL", PrimitiveType.Cylinder, new Vector3(-HubX, WheelRadius, WheelZ), hubScale, axle, _chrome);
            AddPart(root, "Hubcap_FR", PrimitiveType.Cylinder, new Vector3(HubX, WheelRadius, WheelZ), hubScale, axle, _chrome);
            AddPart(root, "Hubcap_RL", PrimitiveType.Cylinder, new Vector3(-HubX, WheelRadius, -WheelZ), hubScale, axle, _chrome);
            AddPart(root, "Hubcap_RR", PrimitiveType.Cylinder, new Vector3(HubX, WheelRadius, -WheelZ), hubScale, axle, _chrome);

            // 16-17: dark satin front + rear bumpers (outer faces z +-2.21 -> 4.42 m overall length).
            AddPart(root, "Bumper_F", PrimitiveType.Cube, new Vector3(0f, BumperY, BumperZ), new Vector3(BumperWidth, BumperHeight, BumperDepth), none, _trim);
            AddPart(root, "Bumper_R", PrimitiveType.Cube, new Vector3(0f, BumperY, -BumperZ), new Vector3(BumperWidth, BumperHeight, BumperDepth), none, _trim);

            // 18: dark grille between the headlights.
            AddPart(root, "Grille", PrimitiveType.Cube, new Vector3(0f, GrilleY, GrilleZ), new Vector3(GrilleWidth, GrilleHeight, GrilleDepth), none, _trim);

            // 19-22: 2 warm pale-yellow emissive headlights + 2 red taillights.
            AddPart(root, "Headlight_L", PrimitiveType.Cube, new Vector3(-HeadlightX, HeadlightY, LightZ), new Vector3(HeadlightWidth, HeadlightHeight, HeadlightDepth), none, _headlight);
            AddPart(root, "Headlight_R", PrimitiveType.Cube, new Vector3(HeadlightX, HeadlightY, LightZ), new Vector3(HeadlightWidth, HeadlightHeight, HeadlightDepth), none, _headlight);
            AddPart(root, "Taillight_L", PrimitiveType.Cube, new Vector3(-TaillightX, TaillightY, -LightZ), new Vector3(TaillightWidth, TaillightHeight, TaillightDepth), none, _taillight);
            AddPart(root, "Taillight_R", PrimitiveType.Cube, new Vector3(TaillightX, TaillightY, -LightZ), new Vector3(TaillightWidth, TaillightHeight, TaillightDepth), none, _taillight);

            // 23-24: side mirrors, or (one variant) roof rack + tan leather luggage.
            if (roofRack)
            {
                AddPart(root, "RoofRack", PrimitiveType.Cube, new Vector3(0f, RackY, RackCentreZ), new Vector3(RackWidth, RackHeight, RackLength), none, _trim);
                Material luggage = _luggage != null ? _luggage : _trim;
                AddPart(root, "Luggage", PrimitiveType.Cube, new Vector3(0f, LuggageY, LuggageCentreZ), new Vector3(LuggageWidth, LuggageHeight, LuggageLength), none, luggage);
            }
            else
            {
                AddPart(root, "Mirror_L", PrimitiveType.Cube, new Vector3(-MirrorX, MirrorY, MirrorZ), new Vector3(0.16f, 0.08f, 0.10f), none, _trim);
                AddPart(root, "Mirror_R", PrimitiveType.Cube, new Vector3(MirrorX, MirrorY, MirrorZ), new Vector3(0.16f, 0.08f, 0.10f), none, _trim);
            }

            return root;
        }

        /// <summary>One primitive child; any collider CreatePrimitive adds is disabled and destroyed.</summary>
        private static Transform AddPart(Transform parent, string name, PrimitiveType kind, Vector3 localPos, Vector3 localScale, Quaternion localRotation, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(kind);
            if (go == null) return null;
            go.name = name;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                Destroy(collider);
            }
            Transform t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localRotation = localRotation;
            t.localScale = localScale;
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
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
