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
    ///   * Two closed right-hand-traffic loops around the Old Town core blocks, lane offset 2.4 m to
    ///     the RIGHT of the driving direction (street widths read from GrandTownPlan.Build("ashford", 1234)):
    ///       Loop A (Old Town core block, clockwise seen from above):
    ///         Main St eastbound         (0, 30) -> (120, 30)   lane z = 27.6
    ///         East Street northbound    (120, 30) -> (120, 65) lane x = 122.4
    ///         Old Town North westbound  (120, 65) -> (0, 65)   lane z = 67.4
    ///         Old Town West southbound  (0, 65) -> (0, 30)     lane x = -2.4
    ///       Loop B (Downtown block, clockwise seen from above):
    ///         Main St West eastbound    (-50, 30) -> (0, 30)    lane z = 27.6
    ///         Old Town West southbound  (0, 30) -> (0, -14)     lane x = -2.4
    ///         Old Town South westbound  (0, -14) -> (-50, -14)  lane z = -11.6
    ///         Founders Spur Ave northbound (-50, -14) -> (-50, 30) lane x = -47.6
    ///   * 3 primitive-built classic cars per loop (6 total), spaced evenly by arc length along the
    ///     loop perimeter, constant deterministic speed per car (Loop A 6.0 / 7.0 / 6.4 m/s,
    ///     Loop B 6.2 / 7.4 / 5.8 m/s), starting phase offset per loop.
    ///   * Six paint variants (maroon, teal, cream, olive, navy, copper); lit materials cached once
    ///     and destroyed in OnDestroy; emissive headlights (warm) + taillights (red) via
    ///     Underlord/EmissiveGlow (fallback lit).
    ///   * Collider: one BoxCollider on the car root (body volume only, non-trigger) + kinematic
    ///     Rigidbody, so the player bumps into them; child primitives carry no colliders.
    ///   * Per-frame work is transform math for 6 cars only: no allocations, no LINQ/strings, no
    ///     Light components, no WorldState reads/writes, no Time.timeScale, no input.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class TownTraffic : MonoBehaviour
    {
        public const string RootName = "TownTraffic";
        public const string CarNamePrefix = "TownTraffic_Car_";
        public const string AshfordToken = "Ashford";
        public const string CityId = "ashford";
        public const int PlanSeed = 1234;

        public const int LoopCount = 2;
        public const int CarsPerLoop = 3;
        public const int TotalCars = LoopCount * CarsPerLoop;
        public const int CornersPerLoop = 4;

        /// <summary>Lane centre offset from the street centreline, metres to the RIGHT of travel.</summary>
        public const float LaneOffset = 2.4f;
        /// <summary>Minimum gap kept between the lane centre and the kerb, metres.</summary>
        public const float LaneKerbClearance = 1.2f;

        public const float RoadTopY = 0.03f;
        public const float YawDegPerSec = 6f * 57.29578f; // 6 rad/s angular lerp at corners
        public const float MaxDeltaTime = 0.25f;

        // Car geometry (metres, vehicle local space: forward = +Z, root at road top).
        public const float BodyLength = 4.30f, BodyHeight = 0.62f, BodyWidth = 1.78f, BodyCentreY = 0.62f;
        public const float CabinLength = 2.00f, CabinHeight = 0.50f, CabinWidth = 1.55f, CabinCentreY = 1.15f, CabinCentreZ = -0.25f;
        public const float WheelRadius = 0.32f, WheelWidth = 0.22f, WheelX = 0.80f, WheelZ = 1.35f;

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

        private static readonly float[] LoopASpeeds = { 6.0f, 7.0f, 6.4f };
        private static readonly float[] LoopBSpeeds = { 6.2f, 7.4f, 5.8f };
        private const float LoopAStartArc = 18f;
        private const float LoopBStartArc = 70f;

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

        /// <summary>Which loop car i drives on (0 = Loop A, 1 = Loop B; -1 for an invalid index).</summary>
        public int CarLoop(int i)
        {
            if (i < 0 || i >= _carCount) return -1;
            return _carLoop[i];
        }

        /// <summary>Arc-length perimeter in metres of loop 0 / 1 (0 for an invalid index).</summary>
        public float LoopPerimeter(int loopIndex)
        {
            if (!_built || _loops == null || loopIndex < 0 || loopIndex >= _loops.Length || _loops[loopIndex] == null) return 0f;
            return _loops[loopIndex].perimeter;
        }

        // ------------------------------------------------------------------ bootstrap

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
        /// Builds loops, materials and the 6 cars once (idempotent). Also safe to call directly.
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
            // Loop A (Old Town core block, clockwise from above): Main St E -> East St N -> Old Town North W -> Old Town West S.
            _loops[0] = BuildLoop(
                new[] { new Vector2(0f, 30f), new Vector2(120f, 30f), new Vector2(120f, 65f), new Vector2(0f, 65f) },
                new[] { "Main St", "East Street", "Old Town North", "Old Town West" },
                plan);
            // Loop B (Downtown block, clockwise from above): Main St West E -> Old Town West S -> Old Town South W -> Founders Spur Ave N.
            _loops[1] = BuildLoop(
                new[] { new Vector2(-50f, 30f), new Vector2(0f, 30f), new Vector2(0f, -14f), new Vector2(-50f, -14f) },
                new[] { "Main St West", "Old Town West", "Old Town South", "Founders Spur Ave" },
                plan);

            for (int loop = 0; loop < LoopCount; loop++)
            {
                Loop L = _loops[loop];
                float[] speeds = loop == 0 ? LoopASpeeds : LoopBSpeeds;
                float startArc = loop == 0 ? LoopAStartArc : LoopBStartArc;
                for (int k = 0; k < CarsPerLoop; k++)
                {
                    int idx = loop * CarsPerLoop + k;
                    if (L == null || L.perimeter <= 0f) continue;
                    _carLoop[idx] = loop;
                    _carSpeed[idx] = speeds[k];
                    float arc = startArc + k * (L.perimeter / CarsPerLoop);
                    _carArc[idx] = Mathf.Repeat(arc, L.perimeter);
                    Transform root = BuildCar(idx, _paint[idx % _paint.Length]);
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

        private Transform BuildCar(int index, Material paint)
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
            if (paint == null) paint = _trim;

            // Body + cabin.
            AddPart(root, "Body", PrimitiveType.Cube, new Vector3(0f, BodyCentreY, 0f), new Vector3(BodyWidth, BodyHeight, BodyLength), none, paint);
            AddPart(root, "Cabin", PrimitiveType.Cube, new Vector3(0f, CabinCentreY, CabinCentreZ), new Vector3(CabinWidth, CabinHeight, CabinLength), none, paint);

            // Windshield / rear glass (dark, slanted) + dark side glass strips.
            AddPart(root, "Windshield", PrimitiveType.Cube, new Vector3(0f, CabinCentreY + 0.02f, CabinCentreZ + CabinLength * 0.5f + 0.005f),
                new Vector3(CabinWidth - 0.12f, CabinHeight - 0.06f, 0.05f), Quaternion.Euler(-24f, 0f, 0f), _glass);
            AddPart(root, "RearGlass", PrimitiveType.Cube, new Vector3(0f, CabinCentreY + 0.02f, CabinCentreZ - CabinLength * 0.5f - 0.005f),
                new Vector3(CabinWidth - 0.12f, CabinHeight - 0.06f, 0.05f), Quaternion.Euler(24f, 0f, 0f), _glass);
            AddPart(root, "SideGlass_L", PrimitiveType.Cube, new Vector3(-CabinWidth * 0.5f - 0.005f, CabinCentreY + 0.02f, CabinCentreZ),
                new Vector3(0.04f, CabinHeight - 0.14f, CabinLength - 0.36f), none, _glass);
            AddPart(root, "SideGlass_R", PrimitiveType.Cube, new Vector3(CabinWidth * 0.5f + 0.005f, CabinCentreY + 0.02f, CabinCentreZ),
                new Vector3(0.04f, CabinHeight - 0.14f, CabinLength - 0.36f), none, _glass);

            // 4 wheels (cylinders, axis along X).
            Vector3 wheelScale = new Vector3(WheelRadius * 2f, WheelWidth * 0.5f, WheelRadius * 2f);
            AddPart(root, "Wheel_FL", PrimitiveType.Cylinder, new Vector3(-WheelX, WheelRadius, WheelZ), wheelScale, axle, _tire);
            AddPart(root, "Wheel_FR", PrimitiveType.Cylinder, new Vector3(WheelX, WheelRadius, WheelZ), wheelScale, axle, _tire);
            AddPart(root, "Wheel_RL", PrimitiveType.Cylinder, new Vector3(-WheelX, WheelRadius, -WheelZ), wheelScale, axle, _tire);
            AddPart(root, "Wheel_RR", PrimitiveType.Cylinder, new Vector3(WheelX, WheelRadius, -WheelZ), wheelScale, axle, _tire);

            // Chrome bumpers front + rear.
            float bumperZ = BodyLength * 0.5f + 0.02f;
            AddPart(root, "Bumper_F", PrimitiveType.Cube, new Vector3(0f, 0.42f, bumperZ), new Vector3(BodyWidth + 0.06f, 0.14f, 0.14f), none, _chrome);
            AddPart(root, "Bumper_R", PrimitiveType.Cube, new Vector3(0f, 0.42f, -bumperZ), new Vector3(BodyWidth + 0.06f, 0.14f, 0.14f), none, _chrome);

            // Grille (dark) + headlights (warm emissive) at the front, taillights (red emissive) at the rear.
            float faceZ = BodyLength * 0.5f;
            AddPart(root, "Grille", PrimitiveType.Cube, new Vector3(0f, 0.68f, faceZ + 0.005f), new Vector3(0.74f, 0.20f, 0.04f), none, _trim);
            float lampX = 0.58f;
            AddPart(root, "Headlight_L", PrimitiveType.Sphere, new Vector3(-lampX, 0.68f, faceZ - 0.01f), new Vector3(0.24f, 0.24f, 0.12f), none, _headlight);
            AddPart(root, "Headlight_R", PrimitiveType.Sphere, new Vector3(lampX, 0.68f, faceZ - 0.01f), new Vector3(0.24f, 0.24f, 0.12f), none, _headlight);
            AddPart(root, "Taillight_L", PrimitiveType.Cube, new Vector3(-lampX, 0.68f, -faceZ - 0.005f), new Vector3(0.28f, 0.14f, 0.05f), none, _taillight);
            AddPart(root, "Taillight_R", PrimitiveType.Cube, new Vector3(lampX, 0.68f, -faceZ - 0.005f), new Vector3(0.28f, 0.14f, 0.05f), none, _taillight);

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
