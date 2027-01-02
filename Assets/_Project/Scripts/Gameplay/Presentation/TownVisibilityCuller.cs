using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Coarse software occlusion + fog-distance culling for the static reworked town ("GrandTown_Ashford").
    ///
    /// The town is built at runtime so Unity has no baked Umbra occlusion data: every renderer inside the camera
    /// frustum is submitted even when it is hidden behind the front row of buildings (a street-level view drew ~26k
    /// draw calls / frame for 45k renderers in the whole town). This component implements conservative object-level
    /// occlusion culling for the procedural building / street-prop units:
    ///
    ///   1. At startup (after GrandTownBuilder.IsBuilt + 2 frames) every child of GrandTown_Geometry/Grand_Buildings
    ///      (638 kit buildings + 202 houses) and every direct child of the street-furniture groups (Trees, ParkedCars,
    ///      Signals, Furniture, Greenery, StreetProps) becomes one culling Entry with its union AABB. Building entries
    ///      (plus the relocated authored cluster zones) are also occluders.
    ///   2. Each evaluation (only when the main camera moved / rotated / changed FOV / fog density changed):
    ///      - a coarse 48 x 27 tile depth buffer is rasterised from the occluder AABBs: a tile gets depth = the
    ///        occluder's FARTHEST corner depth, and only when the WHOLE tile lies inside the occluder's projected 2D
    ///        convex hull (so occluders are always conservative: geometry is never assumed closer than it is);
    ///      - an entry is occluded when its NEAREST corner depth is greater than every tile depth it projects onto
    ///        (+ margin 1.5 m + 2 % depth) and it is farther than NearSafety (22 m);
    ///      - an entry is distance-culled when its nearest depth exceeds the fog wash-out distance
    ///        sqrt(-ln(0.12)) / fogDensity (clamped 90..520 m; 420 m when fog is off) - at that distance the fog
    ///        leaves at most 12 % transmittance, so the pop is invisible.
    ///   3. Visibility is applied with Renderer.forceRenderingOff (never SetActive): colliders, NavMesh agents and
    ///      LODGroups are untouched (forceRenderingOff overrides the LODGroup's renderer switching). Only changes are
    ///      written, so a static camera costs nothing after the first evaluation.
    ///
    /// Deterministic, allocation-free after Build; no Random, no Light. Evaluation runs on the main thread and is
    /// budgeted (~0.2-0.6 ms) - it only re-runs when the camera actually moved. Skipped while an F1 procedural city or
    /// the headless/photo mode camera is active (only the main tagged camera is culled). Self-bootstraps in Ashford
    /// scenes only (same pattern as BaseTownRework); idempotent (BuildNow / EvaluateNow are public for probes).
    /// </summary>
    [DefaultExecutionOrder(650)]
    public sealed class TownVisibilityCuller : MonoBehaviour
    {
        public const string RootName = "TownVisibilityCuller";
        public const string SceneToken = "Ashford";
        public const string TownRootPath = "GrandTown_Ashford/GrandTown_Geometry";
        public const string BuildingsGroup = "Grand_Buildings";
        public const string StreetFurnitureGroup = "Grand_StreetFurniture";
        public static readonly string[] StreetGroups = { "Trees", "ParkedCars", "Signals", "Furniture", "Greenery", "StreetProps" };
        public static readonly string[] ClusterZones =
        {
            "Ashford_Geometry/Zone_RustySpur", "Ashford_Geometry/Zone_HardwareStore", "Ashford_Geometry/Zone_AlleyStill",
            "Ashford_Geometry/Zone_Motel", "Ashford_Geometry/Zone_CarWash"
        };

        public const int TilesX = 48, TilesY = 27;
        /// <summary>Objects closer than this are never occlusion-culled (metres).</summary>
        public const float NearSafety = 22f;
        /// <summary>Only occluders whose nearest corner is closer than this are rasterised into the tile depth buffer.</summary>
        public const float MaxOccluderDistance = 160f;
        /// <summary>Occlusion depth test margin: occludee near depth must exceed occluder far depth by margin + 2 %.</summary>
        public const float DepthMargin = 1.5f;
        public const float DepthMarginFraction = 0.02f;
        /// <summary>-ln(0.12): distance at which the fog leaves 12 % transmittance (vista cull).</summary>
        public const float VistaFogK = 2.12f;
        public const float MinVistaDistance = 90f, MaxVistaDistance = 520f, NoFogVistaDistance = 420f;
        /// <summary>Camera must have moved / rotated / changed FOV or fog before a new evaluation (avoids per-frame work).</summary>
        public const float MoveThreshold = 0.30f;
        public const float RotateThresholdDeg = 1.0f;
        public const float SettleFrames = 2;

        /// <summary>Master switch (diagnostics). Default true.</summary>
        public static bool Enabled = true;

        /// <summary>Persistent runtime instance in the active Ashford scene (null in edit mode / other scenes).</summary>
        public static TownVisibilityCuller Instance { get; private set; }

        // ---- read-outs ----
        public int EntryCount { get; private set; }
        public int OccluderCount { get; private set; }
        public int LastHidden { get; private set; }
        public int LastOccluded { get; private set; }
        public int LastDistanceCulled { get; private set; }
        public int LastEvaluations { get; private set; }
        public float LastEvalMs { get; private set; }
        public float LastVistaDistance { get; private set; }
        public bool Built { get { return _built; } }

        private struct Entry
        {
            public Transform root;
            public Renderer[] renderers;
            public Bounds bounds;
            public bool occluder;
            public bool occludee;
            public bool hidden;
        }

        private sealed class TransformComparer : IComparer<Transform>
        {
            public static readonly TransformComparer Instance = new TransformComparer();
            public int Compare(Transform a, Transform b)
            {
                if (ReferenceEquals(a, b)) return 0;
                return a.position.x < b.position.x ? -1 : 1;
            }
        }

        private readonly List<Entry> _entries = new List<Entry>(1300);
        private readonly List<Transform> _tmpChildren = new List<Transform>(64);
        private bool _built;
        private Coroutine _routine;

        private Camera _camera;
        private float _nextCameraLookup;
        private readonly Plane[] _planes = new Plane[6];

        // last evaluated camera state
        private Vector3 _lastPos;
        private Vector3 _lastFwd;
        private float _lastFov;
        private float _lastFogDensity;
        private bool _lastFogOn;
        private bool _hasEval;
        private bool _wasInProceduralCity;

        // scratch buffers (allocated once in BuildNow)
        private float[] _tileDepth;
        private float[] _cx, _cy, _cz, _cu, _cv;      // 8 projected corners
        private float[] _hx, _hy;                     // hull (<= 8)
        private float[] _eax, _eay, _edx, _edy;       // hull edge start + direction (inside = left of every edge)
        private int[] _order = new int[8];
        private int[] _stack = new int[16];

        // ------------------------------------------------------------------ bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (!Enabled || DisabledByCommandLine()) return;
            EnsureInScene();
        }

        /// <summary>A/B diagnostic opt-out: "-ulnocull" on the player command line or UL_VISCULL=0 in the environment
        /// runs the same build with culling disabled (TownPerfSampler -ulperf comparison).</summary>
        public static bool DisabledByCommandLine()
        {
            try
            {
                string env = Environment.GetEnvironmentVariable("UL_VISCULL");
                if (!string.IsNullOrEmpty(env) && (env.Trim() == "0" || string.Equals(env.Trim(), "false", StringComparison.OrdinalIgnoreCase))) return true;
                string[] args = Environment.GetCommandLineArgs();
                if (args != null)
                {
                    for (int i = 0; i < args.Length; i++)
                    {
                        if (args[i] != null && string.Equals(args[i].Trim(), "-ulnocull", StringComparison.OrdinalIgnoreCase)) return true;
                    }
                }
            }
            catch (Exception)
            {
            }
            return false;
        }

        private static void EnsureInScene()
        {
            if (Instance != null) return;
            string name = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name ?? "";
            if (name.IndexOf(SceneToken, StringComparison.OrdinalIgnoreCase) < 0) return;
            new GameObject(RootName).AddComponent<TownVisibilityCuller>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _tileDepth = new float[TilesX * TilesY];
            _cx = new float[8]; _cy = new float[8]; _cz = new float[8]; _cu = new float[8]; _cv = new float[8];
            _hx = new float[10]; _hy = new float[10];
            _eax = new float[10]; _eay = new float[10]; _edx = new float[10]; _edy = new float[10];
        }

        private void OnDestroy()
        {
            if (_routine != null) StopCoroutine(_routine);
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (!Enabled) return;
            _routine = StartCoroutine(WaitAndBuild());
        }

        private IEnumerator WaitAndBuild()
        {
            // Wait until GrandTownBuilder finished its synchronous Build (children exist), then let the late
            // Start() builders (Leap2PromptProps etc.) finish before caching bounds.
            while (GrandTownBuilder.Instance == null || !GrandTownBuilder.Instance.IsBuilt)
            {
                yield return null;
            }
            for (int i = 0; i < SettleFrames; i++) yield return null;
            BuildNow();
            _routine = null;
        }

        private void LateUpdate()
        {
            if (!_built || !Enabled) return;
            ProceduralCityBuilder proc = ProceduralCityBuilder.Instance;
            bool inProc = proc != null && proc.IsInProceduralCity;
            if (inProc)
            {
                if (!_wasInProceduralCity) SetAllVisible();
                _wasInProceduralCity = true;
                return;
            }
            _wasInProceduralCity = false;
            Camera cam = ResolveCamera();
            if (cam == null) return;
            if (NeedsEvaluate(cam)) Evaluate(cam);
        }

        private Camera ResolveCamera()
        {
            Camera c = Camera.main;
            if (c != null) { _camera = c; return c; }
            float now = Time.unscaledTime;
            if (_camera != null && _camera.isActiveAndEnabled) return _camera;
            if (now < _nextCameraLookup) return null;
            _nextCameraLookup = now + 1f;
            Camera[] all = Camera.allCameras;
            _camera = null;
            float best = float.NegativeInfinity;
            for (int i = 0; i < all.Length; i++)
            {
                Camera k = all[i];
                if (k == null || !k.isActiveAndEnabled) continue;
                if (k.depth > best) { best = k.depth; _camera = k; }
            }
            return _camera;
        }

        private bool NeedsEvaluate(Camera cam)
        {
            if (!_hasEval) return true;
            Transform t = cam.transform;
            Vector3 p = t.position;
            Vector3 f = t.forward;
            if ((p - _lastPos).sqrMagnitude > MoveThreshold * MoveThreshold) return true;
            float dot = Vector3.Dot(f, _lastFwd);
            if (dot < Mathf.Cos(RotateThresholdDeg * Mathf.Deg2Rad)) return true;
            if (Mathf.Abs(cam.fieldOfView - _lastFov) > 0.05f && !cam.orthographic) return true;
            if (RenderSettings.fog != _lastFogOn || (RenderSettings.fog && Mathf.Abs(RenderSettings.fogDensity - _lastFogDensity) > 1e-5f)) return true;
            return false;
        }

        // ------------------------------------------------------------------ build entries

        /// <summary>Collects the culling entries from the built town (idempotent). Public for probes / tests.</summary>
        public void BuildNow()
        {
            if (_built) return;
            if (_tileDepth == null)
            {
                _tileDepth = new float[TilesX * TilesY];
                _cx = new float[8]; _cy = new float[8]; _cz = new float[8]; _cu = new float[8]; _cv = new float[8];
                _hx = new float[10]; _hy = new float[10];
                _eax = new float[10]; _eay = new float[10]; _edx = new float[10]; _edy = new float[10];
            }
            _entries.Clear();
            Transform geometry = FindTownGeometry();
            if (geometry != null)
            {
                Transform buildings = geometry.Find(BuildingsGroup);
                if (buildings != null) AddGroupEntries(buildings, true, true);
                Transform street = geometry.Find(StreetFurnitureGroup);
                for (int i = 0; i < StreetGroups.Length; i++)
                {
                    Transform g = street != null ? street.Find(StreetGroups[i]) : null;
                    if (g == null) g = geometry.Find(StreetGroups[i]);
                    if (g != null) AddGroupEntries(g, false, true);
                }
            }
            for (int i = 0; i < ClusterZones.Length; i++)
            {
                Transform z = null;
                try { GameObject go = GameObject.Find(ClusterZones[i]); z = go != null ? go.transform : null; } catch (Exception) { z = null; }
                if (z != null) AddSingleEntry(z, true, false);
            }
            int occluders = 0;
            for (int i = 0; i < _entries.Count; i++) if (_entries[i].occluder) occluders++;
            EntryCount = _entries.Count;
            OccluderCount = occluders;
            _built = true;
            Debug.Log("[TownVisCull] entries=" + EntryCount + " occluders=" + OccluderCount + " tiles=" + TilesX + "x" + TilesY +
                " nearSafety=" + NearSafety.ToString("F0") + "m maxOccluderDist=" + MaxOccluderDistance.ToString("F0") + "m");
        }

        /// <summary>Finds the built town geometry root ("GrandTown_Geometry"): under the live GrandTownBuilder, its
        /// canonical path, or any transform with that name (probe builder objects use a different root name).</summary>
        private static Transform FindTownGeometry()
        {
            GrandTownBuilder builder = GrandTownBuilder.Instance;
            if (builder == null)
            {
                try { builder = FindAnyObjectByType<GrandTownBuilder>(); } catch (Exception) { builder = null; }
            }
            if (builder != null)
            {
                Transform g = builder.transform.Find("GrandTown_Geometry");
                if (g != null) return g;
            }
            try
            {
                GameObject town = GameObject.Find(TownRootPath);
                if (town != null) return town.transform;
                Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Include);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].name == "GrandTown_Geometry") return all[i];
                }
            }
            catch (Exception)
            {
            }
            return null;
        }

        private void AddSingleEntry(Transform t, bool occluder, bool occludee)
        {
            if (t == null) return;
            Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs == null || rs.Length == 0) return;
            Bounds b = UnionBounds(rs);
            if (b.size.sqrMagnitude < 1e-6f) return;
            Entry e = new Entry();
            e.root = t;
            e.renderers = rs;
            e.bounds = b;
            e.occluder = occluder;
            e.occludee = occludee;
            e.hidden = false;
            _entries.Add(e);
        }

        private void AddGroupEntries(Transform group, bool occluder, bool occludee)
        {
            _tmpChildren.Clear();
            for (int i = 0; i < group.childCount; i++)
            {
                Transform ch = group.GetChild(i);
                if (ch != null) _tmpChildren.Add(ch);
            }
            _tmpChildren.Sort(TransformComparer.Instance); // deterministic entry order
            for (int i = 0; i < _tmpChildren.Count; i++)
            {
                Transform ch = _tmpChildren[i];
                Renderer[] rs = ch.GetComponentsInChildren<Renderer>(true);
                if (rs == null || rs.Length == 0) continue;
                Bounds b = UnionBounds(rs);
                if (b.size.sqrMagnitude < 1e-6f) continue;
                Entry e = new Entry();
                e.root = ch;
                e.renderers = rs;
                e.bounds = b;
                e.occluder = occluder;
                e.occludee = occludee;
                e.hidden = false;
                _entries.Add(e);
            }
            _tmpChildren.Clear();
        }

        private static Bounds UnionBounds(Renderer[] rs)
        {
            Bounds b = new Bounds();
            bool have = false;
            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                if (r == null) continue;
                Bounds rb;
                try { rb = r.bounds; } catch (Exception) { continue; }
                if (rb.size.sqrMagnitude <= 0f) continue;
                if (!have) { b = rb; have = true; }
                else b.Encapsulate(rb);
            }
            return b;
        }

        // ------------------------------------------------------------------ evaluation

        private static float ComputeVistaDistance()
        {
            if (!RenderSettings.fog || RenderSettings.fogMode != FogMode.ExponentialSquared) return NoFogVistaDistance;
            float d = RenderSettings.fogDensity;
            if (d <= 0.0002f) return MaxVistaDistance;
            return Mathf.Clamp(Mathf.Sqrt(VistaFogK) / d, MinVistaDistance, MaxVistaDistance);
        }

        /// <summary>Builds (if needed) and evaluates the culling for the given camera; returns the hidden entry count.</summary>
        public int EvaluateNow(Camera cam)
        {
            BuildNow();
            if (cam == null) return LastHidden;
            Evaluate(cam);
            return LastHidden;
        }

        private void Evaluate(Camera cam)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            Plane[] planes = _planes;
            try { GeometryUtility.CalculateFrustumPlanes(cam, planes); }
            catch (Exception) { return; }
            Matrix4x4 w2c = cam.worldToCameraMatrix;
            Matrix4x4 vp = cam.projectionMatrix * w2c;
            float vista = ComputeVistaDistance();
            int tileCount = TilesX * TilesY;
            for (int i = 0; i < tileCount; i++) _tileDepth[i] = float.NegativeInfinity;

            int n = _entries.Count;
            // ---- pass 1: rasterise occluders into the tile depth buffer ----
            for (int i = 0; i < n; i++)
            {
                if (!_entries[i].occluder) continue;
                Bounds b = _entries[i].bounds;
                if (!InFrustum(planes, b)) continue;
                ProjectCorners(b, w2c, vp, out bool behind, out float dMin, out float dMax);
                if (behind || dMin > MaxOccluderDistance || dMin <= 0.05f) continue;
                RasteriseOccluder(dMax);
            }

            // ---- pass 2: test occludees ----
            int hidden = 0, occluded = 0, distCulled = 0;
            for (int i = 0; i < n; i++)
            {
                Entry e = _entries[i];
                bool wantHide = false;
                if (e.occludee)
                {
                    Bounds b = e.bounds;
                    if (InFrustum(planes, b))
                    {
                        ProjectCorners(b, w2c, vp, out bool behind, out float dMin, out float dMax);
                        if (!behind && dMin > 0.05f)
                        {
                            if (dMin > vista)
                            {
                                wantHide = true;
                                distCulled++;
                            }
                            else if (dMin >= NearSafety && IsOccluded(dMin))
                            {
                                wantHide = true;
                                occluded++;
                            }
                        }
                    }
                }
                if (wantHide != e.hidden)
                {
                    Renderer[] rs = e.renderers;
                    for (int r = 0; r < rs.Length; r++)
                    {
                        Renderer ren = rs[r];
                        if (ren != null) ren.forceRenderingOff = wantHide;
                    }
                    e.hidden = wantHide;
                    _entries[i] = e;
                }
                if (wantHide) hidden++;
            }

            LastHidden = hidden;
            LastOccluded = occluded;
            LastDistanceCulled = distCulled;
            LastVistaDistance = vista;
            LastEvaluations++;
            Transform ct = cam.transform;
            _lastPos = ct.position;
            _lastFwd = ct.forward;
            _lastFov = cam.fieldOfView;
            _lastFogOn = RenderSettings.fog;
            _lastFogDensity = RenderSettings.fogDensity;
            _hasEval = true;
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            LastEvalMs = (float)ms;
            if (!_loggedFirst)
            {
                _loggedFirst = true;
                Debug.Log("[TownVisCull] first eval: entries=" + n + " hidden=" + hidden + " occluded=" + occluded + " farCulled=" + distCulled +
                    " vista=" + vista.ToString("F0") + "m evalMs=" + ms.ToString("F2"));
            }
        }

        private bool _loggedFirst;

        private static bool InFrustum(Plane[] planes, Bounds b)
        {
            Vector3 c = b.center;
            Vector3 e = b.extents;
            for (int i = 0; i < 6; i++)
            {
                Plane p = planes[i];
                float r = Mathf.Abs(p.normal.x) * e.x + Mathf.Abs(p.normal.y) * e.y + Mathf.Abs(p.normal.z) * e.z;
                if (p.normal.x * c.x + p.normal.y * c.y + p.normal.z * c.z + p.distance < -r) return false;
            }
            return true;
        }

        /// <summary>Projects the 8 AABB corners to viewport (u,v) + view depth; any corner behind the near plane sets behind=true.</summary>
        private void ProjectCorners(Bounds b, Matrix4x4 w2c, Matrix4x4 vp, out bool behind, out float dMin, out float dMax)
        {
            Vector3 mn = b.min, mx = b.max;
            float dmin = float.MaxValue, dmax = float.MinValue;
            behind = false;
            int idx = 0;
            for (int iz = 0; iz < 2; iz++)
            {
                float z = iz == 0 ? mn.z : mx.z;
                for (int iy = 0; iy < 2; iy++)
                {
                    float y = iy == 0 ? mn.y : mx.y;
                    for (int ix = 0; ix < 2; ix++)
                    {
                        float x = ix == 0 ? mn.x : mx.x;
                        Vector3 vc = w2c.MultiplyPoint3x4(new Vector3(x, y, z));
                        float d = -vc.z;
                        Vector4 h = vp * new Vector4(x, y, z, 1f);
                        float iw = Mathf.Abs(h.w) > 1e-6f ? 1f / h.w : 0f;
                        _cu[idx] = (h.x * iw) * 0.5f + 0.5f;
                        _cv[idx] = (h.y * iw) * 0.5f + 0.5f;
                        _cz[idx] = d;
                        if (d <= 0.05f) behind = true;
                        if (d < dmin) dmin = d;
                        if (d > dmax) dmax = d;
                        idx++;
                    }
                }
            }
            dMin = dmin;
            dMax = dmax;
        }

        // ---- 2D convex hull of the 8 projected corners (monotone chain) into _hx/_hy, returns vertex count ----
        private int _hullN;

        private void BuildHull()
        {
            for (int i = 0; i < 8; i++) _order[i] = i;
            // insertion sort by u then v (8 points)
            for (int i = 1; i < 8; i++)
            {
                int id = _order[i];
                float u = _cu[id], v = _cv[id];
                int j = i - 1;
                while (j >= 0)
                {
                    int o = _order[j];
                    if (_cu[o] < u || (_cu[o] == u && _cv[o] <= v)) break;
                    _order[j + 1] = o;
                    j--;
                }
                _order[j + 1] = id;
            }
            int k = 0;
            // lower hull
            for (int i = 0; i < 8; i++)
            {
                int id = _order[i];
                while (k >= 2 && Cross(_hx[k - 2], _hy[k - 2], _hx[k - 1], _hy[k - 1], _cu[id], _cv[id]) <= 0f) k--;
                _hx[k] = _cu[id]; _hy[k] = _cv[id]; k++;
            }
            // upper hull
            int lower = k + 1;
            for (int i = 6; i >= 0; i--)
            {
                int id = _order[i];
                while (k >= lower && Cross(_hx[k - 2], _hy[k - 2], _hx[k - 1], _hy[k - 1], _cu[id], _cv[id]) <= 0f) k--;
                _hx[k] = _cu[id]; _hy[k] = _cv[id]; k++;
            }
            _hullN = k - 1; // last point duplicates the first
            if (_hullN < 3) _hullN = 0;
        }

        private static float Cross(float ax, float ay, float bx, float by, float cx, float cy)
        {
            return (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
        }

        private void PrepareHullEdges()
        {
            int n = _hullN;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                _eax[i] = _hx[i]; _eay[i] = _hy[i];
                _edx[i] = _hx[j] - _hx[i]; _edy[i] = _hy[j] - _hy[i];
            }
        }

        private bool PointInHull(float u, float v)
        {
            int n = _hullN;
            if (n < 3) return false;
            for (int i = 0; i < n; i++)
            {
                float pu = u - _eax[i], pv = v - _eay[i];
                if (_edx[i] * pv - _edy[i] * pu < 0f) return false;
            }
            return true;
        }

        /// <summary>Marks every tile fully inside the current hull with the occluder's far depth (max).</summary>
        private void RasteriseOccluder(float dFar)
        {
            BuildHull();
            if (_hullN < 3) return;
            PrepareHullEdges();
            float uMin = float.MaxValue, uMax = float.MinValue, vMin = float.MaxValue, vMax = float.MinValue;
            for (int i = 0; i < _hullN; i++)
            {
                if (_hx[i] < uMin) uMin = _hx[i];
                if (_hx[i] > uMax) uMax = _hx[i];
                if (_hy[i] < vMin) vMin = _hy[i];
                if (_hy[i] > vMax) vMax = _hy[i];
            }
            if (uMax <= 0f || uMin >= 1f || vMax <= 0f || vMin >= 1f) return;
            int tx0 = Mathf.Clamp(Mathf.FloorToInt(uMin * TilesX), 0, TilesX - 1);
            int tx1 = Mathf.Clamp(Mathf.FloorToInt(uMax * TilesX), 0, TilesX - 1);
            int ty0 = Mathf.Clamp(Mathf.FloorToInt(vMin * TilesY), 0, TilesY - 1);
            int ty1 = Mathf.Clamp(Mathf.FloorToInt(vMax * TilesY), 0, TilesY - 1);
            const float inset = 0.0008f;
            float du = 1f / TilesX, dv = 1f / TilesY;
            for (int ty = ty0; ty <= ty1; ty++)
            {
                float v0 = ty * dv + inset, v1 = (ty + 1) * dv - inset;
                if (v1 <= v0) continue;
                int row = ty * TilesX;
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    float u0 = tx * du + inset, u1 = (tx + 1) * du - inset;
                    if (u1 <= u0) continue;
                    if (!PointInHull(u0, v0) || !PointInHull(u1, v0) || !PointInHull(u1, v1) || !PointInHull(u0, v1)) continue;
                    if (dFar > _tileDepth[row + tx]) _tileDepth[row + tx] = dFar;
                }
            }
        }

        /// <summary>True when every tile the current 8-corner projection touches is blocked by an occluder + margin.</summary>
        private bool IsOccluded(float dMin)
        {
            float uMin = float.MaxValue, uMax = float.MinValue, vMin = float.MaxValue, vMax = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                if (_cu[i] < uMin) uMin = _cu[i];
                if (_cu[i] > uMax) uMax = _cu[i];
                if (_cv[i] < vMin) vMin = _cv[i];
                if (_cv[i] > vMax) vMax = _cv[i];
            }
            if (uMax <= 0f || uMin >= 1f || vMax <= 0f || vMin >= 1f) return false;
            int tx0 = Mathf.Clamp(Mathf.FloorToInt(uMin * TilesX), 0, TilesX - 1);
            int tx1 = Mathf.Clamp(Mathf.FloorToInt(uMax * TilesX), 0, TilesX - 1);
            int ty0 = Mathf.Clamp(Mathf.FloorToInt(vMin * TilesY), 0, TilesY - 1);
            int ty1 = Mathf.Clamp(Mathf.FloorToInt(vMax * TilesY), 0, TilesY - 1);
            float need = DepthMargin + DepthMarginFraction * dMin;
            for (int ty = ty0; ty <= ty1; ty++)
            {
                int row = ty * TilesX;
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    float td = _tileDepth[row + tx];
                    if (float.IsNegativeInfinity(td)) return false;
                    if (dMin <= td + need) return false;
                }
            }
            return true;
        }

        /// <summary>Shows every entry again (used when leaving to an F1 procedural city or for diagnostics).</summary>
        public void SetAllVisible()
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry e = _entries[i];
                if (!e.hidden) continue;
                Renderer[] rs = e.renderers;
                for (int r = 0; r < rs.Length; r++)
                {
                    Renderer ren = rs[r];
                    if (ren != null) ren.forceRenderingOff = false;
                }
                e.hidden = false;
                _entries[i] = e;
            }
            LastHidden = 0;
            LastOccluded = 0;
            LastDistanceCulled = 0;
            _hasEval = false;
        }
    }
}
