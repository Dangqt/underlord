using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Ashford rework town-life traffic (visual only, runtime-built, no assets on disk).
    ///   * Self-bootstraps on Ashford scenes (active scene name contains "Ashford", case-insensitive):
    ///     root GameObject "TownTraffic", component on the same GameObject.
    ///   * FOUR closed right-hand-traffic loops, lane offset 2.4 m to the RIGHT of the driving direction
    ///     (street widths read from GrandTownPlan.Build("ashford", 1234); lane corner i = centre[i] +
    ///     right(incoming leg) * off + right(outgoing leg) * off, right(forward) = (forward.z, -forward.x)):
    ///       Loop A  (north core, 0): Main St east (0,30)->(120,30) | East Street north (120,30)->(120,65)
    ///                                | Old Town North west (120,65)->(0,65) | Old Town West south (0,65)->(0,30)
    ///       Loop A2 (south core, 1): Main St west (120,30)->(0,30) | Old Town West south (0,30)->(0,-14)
    ///                                | Old Town South east (0,-14)->(120,-14) | East Street north (120,-14)->(120,30)
    ///       Loop B  (downtown, 2):   Main St West east (-50,30)->(0,30) | Old Town West south (0,30)->(0,-14)
    ///                                | Old Town South west (0,-14)->(-50,-14) | Founders Spur Ave north (-50,-14)->(-50,30)
    ///       Loop C  (west downtown, 3): Main St West east (-100,30)->(-50,30) | Founders Spur Ave south (-50,30)->(-50,-14)
    ///                                | Old Town South west (-50,-14)->(-100,-14) | Downtown Avenue north (-100,-14)->(-100,30)
    ///     All legs stay inside the street asphalt, 3.6 m+ clear of the 5 reworkSites (closest: Loop A's
    ///     Old Town North lane vs shroom at 3.60 m), and clear of every locked-district gate barrier:
    ///     motel_row gate (140,30) is 17.8 m from the nearest lane corner (122.4, 27.6); cannery gate
    ///     (-100,-62) is 50.4 m south of Loop C's lowest lane z = -11.6; foundry gate (252,30) is 129.6 m
    ///     east; skyline gate (170,120) is 70.9 m north-east of Loop A's corner (122.4, 67.4); hillside
    ///     gate (-102,30) sits on Hillside Road at x = -102, 5.0 m from Loop C's corner (-97.6, 27.6).
    ///     Main St East (unlockLevel 2) carries no car. Perimeters: A 329.2 m, A2 347.2 m, B 168.8 m,
    ///     C 168.8 m.
    ///   * 3 primitive-built classic cars per loop (12 total), spaced evenly by arc length along the loop
    ///     perimeter, constant deterministic speed per car, starting phase offset per loop.
    ///   * Car model: 18 primitives per car - lower body, hood, trunk, inset dark greenhouse glass, roof
    ///     (two-tone roof paint on car 7), 4 wheels, chrome front/rear bumpers, grille bar, 2 round-ish
    ///     emissive headlights, 2 red taillights, side mirrors (cars with a roof rack - car 2 - carry a
    ///     trim roof rack + tan luggage instead of the two mirrors, still 18 parts).
    ///   * Six paint variants (maroon, teal, cream, olive, navy, copper) + 1 two-tone (navy body, cream
    ///     roof); lit materials cached once and destroyed in OnDestroy; emissive headlights (warm) +
    ///     taillights (red) via Underlord/EmissiveGlow (fallback lit).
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
        public const int LoopA2 = 1;
        public const int LoopB = 2;
        public const int LoopC = 3;

        /// <summary>Lane centre offset from the street centreline, metres to the RIGHT of travel.</summary>
        public const float LaneOffset = 2.4f;
        /// <summary>Minimum gap kept between the lane centre and the kerb, metres.</summary>
        public const float LaneKerbClearance = 1.2f;

        public const float RoadTopY = 0.03f;
        public const float YawDegPerSec = 6f * 57.29578f; // 6 rad/s angular lerp at corners
        public const float MaxDeltaTime = 0.25f;

        // Car geometry (metres, vehicle local space: forward = +Z, root at road top).
        // Collider body volume on the root:
        public const float BodyLength = 4.30f, BodyHeight = 0.56f, BodyWidth = 1.78f, BodyCentreY = 0.62f;
        // Visible shell (slightly narrower than the collider so the wheels read from the side):
        public const float ShellWidth = 1.64f;
        public const float HoodWidth = 1.50f, HoodLength = 1.36f, HoodHeight = 0.12f, HoodY = 0.93f, HoodZ = 1.24f;
        public const float TrunkWidth = 1.50f, TrunkLength = 0.96f, TrunkHeight = 0.12f, TrunkY = 0.93f, TrunkZ = -1.58f;
        public const float GlassWidth = 1.40f, GlassLength = 1.70f, GlassHeight = 0.44f, GlassCentreY = 1.20f, GlassCentreZ = -0.24f;
        public const float RoofWidth = 1.52f, RoofLength = 1.84f, RoofHeight = 0.08f, RoofCentreY = 1.455f, RoofCentreZ = -0.25f;
        public const float WheelRadius = 0.32f, WheelWidth = 0.22f, WheelX = 0.80f, WheelZ = 1.35f;
        public const float BumperY = 0.46f, BumperHeight = 0.13f, BumperDepth = 0.14f;
        public const float GrilleY = 0.68f, GrilleWidth = 0.62f, GrilleHeight = 0.16f;
        public const float HeadlightX = 0.60f, HeadlightY = 0.70f;
        public const float TaillightX = 0.62f, TaillightY = 0.72f;
        public const float MirrorX = 0.87f, MirrorY = 1.02f, MirrorZ = 0.50f;
        public const float RackWidth = 1.20f, RackHeight = 0.04f, RackLength = 1.50f, RackY = 1.515f, RackCentreZ = -0.30f;
        public const float LuggageWidth = 0.80f, LuggageHeight = 0.22f, LuggageLength = 1.00f, LuggageY = 1.645f, LuggageCentreZ = -0.35f;

        /// <summary>Car that gets the two-tone paint (navy body, cream roof) instead of the plain per-index paint.</summary>
        public const int TwoToneCarIndex = 7;
        public const int TwoToneBodyPaint = 4;  // navy
        public const int TwoToneRoofPaint = 2;  // cream
        /// <summary>Car that carries the roof rack + luggage (uses its 2 mirror slots, still 18 primitives).</summary>
        public const int RackCarIndex = 2;
        public const int LuggagePaint = 5;      // copper (tan leather)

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
            new Color(0.68f, 0.20f, 0.18f, 1f), // maroon
            new Color(0.20f, 0.46f, 0.48f, 1f), // teal
            new Color(0.84f, 0.76f, 0.56f, 1f), // cream
            new Color(0.26f, 0.36f, 0.24f, 1f), // olive
            new Color(0.22f, 0.28f, 0.46f, 1f), // navy
            new Color(0.74f, 0.40f, 0.18f, 1f)  // copper
        };

        // Per-loop speeds (3 cars each, m/s) and arc-length start offsets.
        private static readonly float[][] LoopSpeeds =
        {
            new[] { 6.0f, 7.0f, 6.4f }, // Loop A  (north core)
            new[] { 6.6f, 7.0f, 6.3f }, // Loop A2 (south core)
            new[] { 6.2f, 7.4f, 5.8f }, // Loop B  (downtown)
            new[] { 5.8f, 6.5f, 6.1f }  // Loop C  (west downtown)
        };
        private static readonly float[] LoopStartArc = { 18f, 60f, 70f, 26f };

        private static readonly Color ChromeColor = new Color(0.84f, 0.87f, 0.90f, 1f);
        private static readonly Color GlassColor = new Color(0.07f, 0.10f, 0.13f, 1f);
        private static readonly Color TireColor = new Color(0.07f, 0.07f, 0.08f, 1f);
        private static readonly Color TrimColor = new Color(0.10f, 0.10f, 0.11f, 1f);
        private static readonly Color HeadlightBaseColor = new Color(1.00f, 0.86f, 0.62f, 1f);
        private static readonly Color HeadlightEmission = new Color(2.60f, 1.90f, 0.95f, 1f);
        private static readonly Color TaillightBaseColor = new Color(0.90f, 0.14f, 0.12f, 1f);
        private static readonly Color TaillightEmission = new Color(2.40f, 0.30f, 0.22f, 1f);

        private sealed class Loop
        {
            public Vector3[] corners;   // lane corner points (y = RoadTopY)
            public float[] segLen;      // length per leg
            public float[] cum;         // cumulative arc lengths, cum[0] = 0, cum[CornersPerLoop] = perimeter
            public float[] segYaw;      // tangent yaw (degrees, 0 = +Z) per leg
            public float perimeter;
        }

        public static TownTraffic Instance { get; private set; }

        private readonly List<Material> _owned = new List<Material>(12);
        private Loop[] _loops;
        private Material[] _paint = new Material[PaintColors.Length];
        private Material _chrome, _glass, _tire, _trim, _headlight, _taillight;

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

        /// <summary>Which loop car i drives on (0 = Loop A north core, 1 = Loop A2 south core, 2 = Loop B downtown, 3 = Loop C west downtown; -1 for an invalid index).</summary>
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
                _chrome = Own(CreateLit(litShader, "TownTraffic_Chrome", ChromeColor, 0.90f, 0.88f));
                _glass = Own(CreateLit(litShader, "TownTraffic_Glass", GlassColor, 0.30f, 0.90f));
                _tire = Own(CreateLit(litShader, "TownTraffic_Tire", TireColor, 0.0f, 0.25f));
                _trim = Own(CreateLit(litShader, "TownTraffic_Trim", TrimColor, 0.50f, 0.40f));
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
            // Loop A  (north core): Main St E -> East Street N -> Old Town North W -> Old Town West S.
            _loops[LoopA] = BuildLoop(
                new[] { new Vector2(0f, 30f), new Vector2(120f, 30f), new Vector2(120f, 65f), new Vector2(0f, 65f) },
                new[] { "Main St", "East Street", "Old Town North", "Old Town West" },
                plan);
            // Loop A2 (south core): Main St W -> Old Town West S -> Old Town South E -> East Street N.
            _loops[LoopA2] = BuildLoop(
                new[] { new Vector2(120f, 30f), new Vector2(0f, 30f), new Vector2(0f, -14f), new Vector2(120f, -14f) },
                new[] { "Main St", "Old Town West", "Old Town South", "East Street" },
                plan);
            // Loop B  (downtown block): Main St West E -> Old Town West S -> Old Town South W -> Founders Spur Ave N.
            _loops[LoopB] = BuildLoop(
                new[] { new Vector2(-50f, 30f), new Vector2(0f, 30f), new Vector2(0f, -14f), new Vector2(-50f, -14f) },
                new[] { "Main St West", "Old Town West", "Old Town South", "Founders Spur Ave" },
                plan);
            // Loop C  (west downtown block): Main St West E -> Founders Spur Ave S -> Old Town South W -> Downtown Avenue N.
            _loops[LoopC] = BuildLoop(
                new[] { new Vector2(-100f, 30f), new Vector2(-50f, 30f), new Vector2(-50f, -14f), new Vector2(-100f, -14f) },
                new[] { "Main St West", "Founders Spur Ave", "Old Town South", "Downtown Avenue" },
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
            _chrome = _glass = _tire = _trim = _headlight = _taillight = null;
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
        /// Builds one classic car: exactly 18 primitives (body, hood, trunk, greenhouse glass, roof,
        /// 4 wheels, 2 bumpers, grille, 2 headlights, 2 taillights and either 2 side mirrors or -
        /// when <paramref name="roofRack"/> - a roof rack + luggage).
        /// </summary>
        private Transform BuildCar(int index, Material bodyPaint, Material roofPaint, bool roofRack)
        {
            GameObject go = new GameObject(CarNamePrefix + index);
            Transform root = go.transform;
            root.SetParent(transform, false);
            root.position = new Vector3(0f, RoadTopY, 0f);

            // Solid body collider on the car root only (body volume, non-trigger) + kinematic body.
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

            // 1-3: lower body shell + hood + trunk (nicer three-box silhouette).
            AddPart(root, "Body", PrimitiveType.Cube, new Vector3(0f, BodyCentreY, 0f), new Vector3(ShellWidth, BodyHeight, BodyLength), none, bodyPaint);
            AddPart(root, "Hood", PrimitiveType.Cube, new Vector3(0f, HoodY, HoodZ), new Vector3(HoodWidth, HoodHeight, HoodLength), none, bodyPaint);
            AddPart(root, "Trunk", PrimitiveType.Cube, new Vector3(0f, TrunkY, TrunkZ), new Vector3(TrunkWidth, TrunkHeight, TrunkLength), none, bodyPaint);

            // 4-5: inset dark greenhouse glass + roof panel (overhangs the glass so the windows read).
            AddPart(root, "Greenhouse", PrimitiveType.Cube, new Vector3(0f, GlassCentreY, GlassCentreZ), new Vector3(GlassWidth, GlassHeight, GlassLength), none, _glass);
            AddPart(root, "Roof", PrimitiveType.Cube, new Vector3(0f, RoofCentreY, RoofCentreZ), new Vector3(RoofWidth, RoofHeight, RoofLength), none, roofPaint);

            // 6-9: 4 wheels (cylinders, axis along X).
            Vector3 wheelScale = new Vector3(WheelRadius * 2f, WheelWidth * 0.5f, WheelRadius * 2f);
            AddPart(root, "Wheel_FL", PrimitiveType.Cylinder, new Vector3(-WheelX, WheelRadius, WheelZ), wheelScale, axle, _tire);
            AddPart(root, "Wheel_FR", PrimitiveType.Cylinder, new Vector3(WheelX, WheelRadius, WheelZ), wheelScale, axle, _tire);
            AddPart(root, "Wheel_RL", PrimitiveType.Cylinder, new Vector3(-WheelX, WheelRadius, -WheelZ), wheelScale, axle, _tire);
            AddPart(root, "Wheel_RR", PrimitiveType.Cylinder, new Vector3(WheelX, WheelRadius, -WheelZ), wheelScale, axle, _tire);

            // 10-11: chrome bumpers front + rear.
            float bumperZ = BodyLength * 0.5f + 0.05f;
            AddPart(root, "Bumper_F", PrimitiveType.Cube, new Vector3(0f, BumperY, bumperZ), new Vector3(BodyWidth + 0.08f, BumperHeight, BumperDepth), none, _chrome);
            AddPart(root, "Bumper_R", PrimitiveType.Cube, new Vector3(0f, BumperY, -bumperZ), new Vector3(BodyWidth + 0.08f, BumperHeight, BumperDepth), none, _chrome);

            // 12: dark grille bar between the headlights.
            float faceZ = BodyLength * 0.5f;
            AddPart(root, "Grille", PrimitiveType.Cube, new Vector3(0f, GrilleY, faceZ + 0.005f), new Vector3(GrilleWidth, GrilleHeight, 0.05f), none, _trim);

            // 13-16: 2 round-ish warm emissive headlights + 2 red taillights.
            AddPart(root, "Headlight_L", PrimitiveType.Sphere, new Vector3(-HeadlightX, HeadlightY, faceZ - 0.02f), new Vector3(0.22f, 0.22f, 0.12f), none, _headlight);
            AddPart(root, "Headlight_R", PrimitiveType.Sphere, new Vector3(HeadlightX, HeadlightY, faceZ - 0.02f), new Vector3(0.22f, 0.22f, 0.12f), none, _headlight);
            AddPart(root, "Taillight_L", PrimitiveType.Cube, new Vector3(-TaillightX, TaillightY, -faceZ - 0.005f), new Vector3(0.24f, 0.12f, 0.05f), none, _taillight);
            AddPart(root, "Taillight_R", PrimitiveType.Cube, new Vector3(TaillightX, TaillightY, -faceZ - 0.005f), new Vector3(0.24f, 0.12f, 0.05f), none, _taillight);

            // 17-18: side mirrors, or (one variant) roof rack + tan luggage.
            if (roofRack)
            {
                AddPart(root, "RoofRack", PrimitiveType.Cube, new Vector3(0f, RackY, RackCentreZ), new Vector3(RackWidth, RackHeight, RackLength), none, _trim);
                Material luggage = _paint[LuggagePaint] != null ? _paint[LuggagePaint] : _trim;
                AddPart(root, "Luggage", PrimitiveType.Cube, new Vector3(0f, LuggageY, LuggageCentreZ), new Vector3(LuggageWidth, LuggageHeight, LuggageLength), none, luggage);
            }
            else
            {
                AddPart(root, "Mirror_L", PrimitiveType.Cube, new Vector3(-MirrorX, MirrorY, MirrorZ), new Vector3(0.10f, 0.07f, 0.05f), none, _trim);
                AddPart(root, "Mirror_R", PrimitiveType.Cube, new Vector3(MirrorX, MirrorY, MirrorZ), new Vector3(0.10f, 0.07f, 0.05f), none, _trim);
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
