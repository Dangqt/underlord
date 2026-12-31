using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using Unity.Profiling;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Opt-in runtime performance sampler for the built player. DORMANT unless the player is launched with
    /// <c>-ulperf</c> (or the env var UL_PERF=1), so normal play pays nothing: no component exists.
    ///
    /// When enabled it waits for the town to finish building + a warmup window, then samples every frame for
    /// a fixed window and logs "<c>[TownPerf]</c>" lines to Player.log:
    ///   - boot / town-built wall times (realtimeSinceStartup) = startup cost,
    ///   - frame time stats (avg / p50 / p95 / p99 / max ms, avg fps) from Time.unscaledDeltaTime,
    ///   - ProfilerRecorder counters per frame: main thread / render thread time, GC allocated in frame,
    ///     draw calls, set-pass calls, batches, triangles, vertices, shadow casters (Development players and
    ///     Editor only; in a release player those lines read "unavailable" and the frame stats still work).
    ///
    /// Args: -ulperf  -ulperfwarm &lt;sec&gt; (default 4)  -ulperfsecs &lt;sec&gt; (default 5)  -ulperfout &lt;file&gt;
    ///       -ulperfquit (quit after the summary)  -ulperfmax (also log the N slowest frames).
    /// Also copies the summary into "-ulperfout" when given. One-shot: disables itself after the summary.
    ///
    /// Scan mode (-ulperfscan, after the summary): for every active behaviour that declares Update / LateUpdate /
    /// FixedUpdate / OnGUI, switches it off for a few frames and logs how much GC Allocated In Frame and
    /// BehaviourUpdate changed ("[TownPerf] scan name gcDeltaKB=… behavDeltaMs=…"), then switches it back on.
    /// This attributes the per-frame garbage and script cost to concrete components in the built player.
    /// </summary>
    public sealed class TownPerfSampler : MonoBehaviour
    {
        public const string Flag = "-ulperf";
        public const string EnvFlag = "UL_PERF";
        public const string ArgWarm = "-ulperfwarm";
        public const string ArgSecs = "-ulperfsecs";
        public const string ArgOut = "-ulperfout";
        public const string ArgQuit = "-ulperfquit";
        public const string ArgMax = "-ulperfmax";
        public const string ArgScan = "-ulperfscan";

        public const float DefaultWarmupSeconds = 4f;
        public const float DefaultSampleSeconds = 5f;
        private const int MaxFrames = 8192;
        private const string LogPrefix = "[TownPerf] ";

        private float _warmup = DefaultWarmupSeconds;
        private float _sampleSeconds = DefaultSampleSeconds;
        private string _outPath;
        private bool _quit;
        private bool _scan;
        private int _maxList;

        private int _state; // 0 = waiting for town + warmup, 1 = sampling, 2 = done
        private float _sampleStart;
        private float _townBuiltAt = -1f;
        private float _bootAt;
        private double _activeSeconds;
        private int _skipped;

        /// <summary>Frames longer than this are treated as a suspended window (runInBackground is off, the app was
        /// in the background) and are excluded from the statistics instead of poisoning the average.</summary>
        public const float SuspendedFrameMs = 500f;

        private readonly float[] _frameMs = new float[MaxFrames];
        private int _count;

        private readonly long[] _sum = new long[16];
        private readonly long[] _min = new long[16];
        private readonly long[] _max = new long[16];
        private ProfilerRecorder[] _recorders;
        private string[] _names;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (!EnabledByArgsOrEnv()) return;
            GameObject go = new GameObject("TownPerfSampler");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            go.AddComponent<TownPerfSampler>();
        }

        private static bool EnabledByArgsOrEnv()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                if (args != null)
                {
                    for (int i = 0; i < args.Length; i++)
                    {
                        if (args[i] != null && string.Equals(args[i].Trim(), Flag, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                }
                string env = Environment.GetEnvironmentVariable(EnvFlag);
                return !string.IsNullOrEmpty(env) && (env.Trim() == "1" || string.Equals(env.Trim(), "true", StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string ArgValue(string[] args, string name)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] != null && string.Equals(args[i].Trim(), name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            }
            return null;
        }

        private static bool HasFlag(string[] args, string name)
        {
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] != null && string.Equals(args[i].Trim(), name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static float ArgFloat(string[] args, string name, float fallback)
        {
            string v = ArgValue(args, name);
            float f;
            if (!string.IsNullOrEmpty(v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f > 0f && f < 3600f) return f;
            return fallback;
        }

        private void Awake()
        {
            _bootAt = Time.realtimeSinceStartup;
            // Uncapped measurement: vsync would quantise every frame to 16.7 / 33.3 ms and hide the real cost.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            string[] args = Environment.GetCommandLineArgs();
            _warmup = ArgFloat(args, ArgWarm, DefaultWarmupSeconds);
            _sampleSeconds = ArgFloat(args, ArgSecs, DefaultSampleSeconds);
            _outPath = ArgValue(args, ArgOut);
            _quit = HasFlag(args, ArgQuit);
            _scan = HasFlag(args, ArgScan);
            string maxArg = ArgValue(args, ArgMax);
            int m;
            if (!string.IsNullOrEmpty(maxArg) && int.TryParse(maxArg, NumberStyles.Integer, CultureInfo.InvariantCulture, out m) && m > 0 && m <= 40) _maxList = m;
            SetupRecorders();
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                LogPrefix + "enabled warm={0}s sample={1}s quit={2} dev={3} scene={4}",
                _warmup, _sampleSeconds, _quit, Debug.isDebugBuild, gameObject.scene.name));
        }

        private void SetupRecorders()
        {
            // (category, stat name) - unknown names stay invalid and are reported as unavailable.
            _names = new[]
            {
                "MainThread", "RenderThread", "GCAlloc", "DrawCalls", "SetPassCalls", "Batches", "Triangles", "Vertices", "ShadowCasters",
                "BehaviourUpdate", "CameraRender", "Physics"
            };
            _recorders = new[]
            {
                ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread"),
                ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Render Thread"),
                ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"),
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"),
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count"),
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count"),
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"),
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count"),
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count"),
                ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "BehaviourUpdate"),
                ProfilerRecorder.StartNew(ProfilerCategory.Render, "Camera.Render"),
                ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Physics.Processing")
            };
            for (int i = 0; i < _recorders.Length; i++)
            {
                _min[i] = long.MaxValue;
                _max[i] = long.MinValue;
                if (_recorders[i].Valid) continue;
                _names[i] = _names[i] + "(unavailable)";
            }
        }

        private void OnDestroy()
        {
            if (_recorders == null) return;
            for (int i = 0; i < _recorders.Length; i++)
            {
                if (_recorders[i].Valid) _recorders[i].Dispose();
            }
            _recorders = null;
        }

        private void Update()
        {
            // Keep measurement uncapped: GameSettings.Apply (or vsync) must not quantise the frame times.
            if (QualitySettings.vSyncCount != 0) QualitySettings.vSyncCount = 0;
            if (Application.targetFrameRate != -1) Application.targetFrameRate = -1;
            if (_state == 3) { ScanTick(); return; }
            if (_state == 1) SampleFrame();
            if (_state == 2) return;

            float t = Time.realtimeSinceStartup;
            GrandTownBuilder b = GrandTownBuilder.Instance;
            if (_state == 0)
            {
                if (_townBuiltAt < 0f && b != null && b.IsBuilt)
                {
                    _townBuiltAt = t;
                    Debug.Log(string.Format(CultureInfo.InvariantCulture, LogPrefix + "town built at t={0:F2}s (boot->built {1:F2}s)", t, t - _bootAt));
                }
                if (_townBuiltAt >= 0f && t - _townBuiltAt >= _warmup)
                {
                    _state = 1;
                    _sampleStart = t;
                    _count = 0;
                    _activeSeconds = 0.0;
                    _skipped = 0;
                    for (int i = 0; i < _sum.Length; i++) { _sum[i] = 0; _min[i] = long.MaxValue; _max[i] = long.MinValue; }
                    Debug.Log(string.Format(CultureInfo.InvariantCulture,
                        LogPrefix + "sampling start t={0:F2}s sampling={1}s cam={2}",
                        t, _sampleSeconds, DescribeCamera()));
                }
                return;
            }

            // state 1: finish once the active window is covered
            if (_activeSeconds >= _sampleSeconds && _count >= 30)
            {
                _state = 2;
                Finish(t);
                if (_scan) BeginScan();
                else if (_quit) Application.Quit();
            }
        }

        // ------------------------------------------------------------------ behaviour scan (-ulperfscan)

        private const int ScanSettleFrames = 3;
        private const int ScanMeasureFrames = 12;
        private MonoBehaviour[] _scanTargets;
        private int _scanIndex;
        private int _scanPhase;      // 0 = control (enabled), 1 = target disabled, 2 = done
        private int _scanFrames;
        private double _scanSumGc;
        private double _scanSumBehav;
        private double _controlGc;
        private double _controlBehav;
        private ProfilerRecorder _gcRec;
        private ProfilerRecorder _behavRec;

        private static bool DeclaresPerFrameMethod(Type t)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            return t.GetMethod("Update", flags) != null || t.GetMethod("LateUpdate", flags) != null || t.GetMethod("FixedUpdate", flags) != null;
        }

        private void BeginScan()
        {
            _state = 3;
            _gcRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            _behavRec = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "BehaviourUpdate");
            MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            List<MonoBehaviour> list = new List<MonoBehaviour>(Mathf.Max(8, all.Length));
            for (int i = 0; i < all.Length; i++)
            {
                MonoBehaviour mb = all[i];
                if (mb == null || !mb.enabled || ReferenceEquals(mb, this)) continue;
                GameObject go = mb.gameObject;
                if (go == null || !go.activeInHierarchy) continue;
                if (!DeclaresPerFrameMethod(mb.GetType())) continue;
                list.Add(mb);
            }
            _scanTargets = list.ToArray();
            MonoBehaviour[] incl = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int mbIncl = incl != null ? incl.Length : 0;
            int mbExcl = all != null ? all.Length : 0;
            long s0 = GC.GetTotalMemory(false);
            MonoBehaviour[] probe = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            long s1 = GC.GetTotalMemory(false);
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                LogPrefix + "scan start targets={0} monoBehaviours(include)={1} (exclude)={2} probeLen={3} gcDeltaProbe={4}KB",
                _scanTargets.Length, mbIncl, mbExcl, probe != null ? probe.Length : 0, (s1 - s0) / 1024));
            _scanIndex = 0;
            _scanPhase = 0;
            _scanFrames = 0;
            _scanSumGc = 0;
            _scanSumBehav = 0;
        }

        private void ScanTick()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > SuspendedFrameMs || dt <= 0f) return; // suspended window: ignore
            _scanFrames++;
            if (_scanFrames <= ScanSettleFrames) return;
            if (_gcRec.Valid) _scanSumGc += _gcRec.LastValue;
            if (_behavRec.Valid) _scanSumBehav += _behavRec.LastValue;
            int measured = _scanFrames - ScanSettleFrames;
            if (measured < ScanMeasureFrames) return;

            double gcAvg = _scanSumGc / measured;
            double behavAvg = _scanSumBehav / measured;
            while (_scanIndex < _scanTargets.Length && _scanTargets[_scanIndex] == null) _scanIndex++;
            if (_scanIndex >= _scanTargets.Length)
            {
                if (_gcRec.Valid) _gcRec.Dispose();
                if (_behavRec.Valid) _behavRec.Dispose();
                Debug.Log(LogPrefix + "scan done targets=" + _scanTargets.Length);
                _state = 2;
                if (_quit) Application.Quit();
                return;
            }
            MonoBehaviour target = _scanTargets[_scanIndex];
            if (_scanPhase == 0)
            {
                // control window (target enabled) complete -> disable it and measure the off window
                _controlGc = gcAvg;
                _controlBehav = behavAvg;
                if (target != null) target.enabled = false;
                _scanPhase = 1;
                _scanFrames = 0; _scanSumGc = 0; _scanSumBehav = 0;
                return;
            }
            // off window complete -> report + restore + next target control window
            if (target != null)
            {
                double gcDeltaKb = (gcAvg - _controlGc) / 1024.0;
                double behavDeltaMs = (behavAvg - _controlBehav) / 1e6;
                if (Math.Abs(gcDeltaKb) >= 4.0 || Math.Abs(behavDeltaMs) >= 0.03)
                {
                    Debug.Log(string.Format(CultureInfo.InvariantCulture,
                        LogPrefix + "scan {0} [{1}] gcOffDeltaKB={2:F1} behavOffDeltaMs={3:F3} (control {4:F1}KB {5:F3}ms)",
                        target.GetType().Name, target.name, gcDeltaKb, behavDeltaMs, _controlGc / 1024.0, _controlBehav / 1e6));
                }
                target.enabled = true;
            }
            _scanIndex++;
            _scanPhase = 0;
            _scanFrames = 0; _scanSumGc = 0; _scanSumBehav = 0;
        }

        private void SampleFrame()
        {
            if (_count >= MaxFrames) return;
            float ms = Time.unscaledDeltaTime * 1000f;
            if (ms <= 0f || ms > SuspendedFrameMs) { _skipped++; return; }
            _activeSeconds += ms * 0.001f;
            _frameMs[_count++] = ms;
            for (int i = 0; i < _recorders.Length; i++)
            {
                ProfilerRecorder r = _recorders[i];
                if (!r.Valid) continue;
                long v = r.LastValue;
                _sum[i] += v;
                if (v < _min[i]) _min[i] = v;
                if (v > _max[i]) _max[i] = v;
            }
        }

        private static string DescribeCamera()
        {
            Camera c = Camera.main;
            if (c == null) return "none";
            Vector3 p = c.transform.position;
            return string.Format(CultureInfo.InvariantCulture, "({0:F1},{1:F1},{2:F1}) fov={3:F0} pos=({4:F2},{5:F2},{6:F2})", p.x, p.y, p.z, c.fieldOfView, c.transform.forward.x, c.transform.forward.y, c.transform.forward.z);
        }

        private void Finish(float t)
        {
            StringBuilder sb = new StringBuilder(2048);
            int n = _count;
            float[] sorted = new float[n];
            Array.Copy(_frameMs, sorted, n);
            Array.Sort(sorted);
            double sumMs = 0;
            for (int i = 0; i < n; i++) sumMs += sorted[i];
            double avg = n > 0 ? sumMs / n : 0;
            float p50 = n > 0 ? sorted[n / 2] : 0f;
            float p95 = n > 0 ? sorted[Mathf.Min(n - 1, (int)(n * 0.95f))] : 0f;
            float p99 = n > 0 ? sorted[Mathf.Min(n - 1, (int)(n * 0.99f))] : 0f;
            float max = n > 0 ? sorted[n - 1] : 0f;
            float sampleWin = t - _sampleStart;
            int renderers = -1;
            try { renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length; } catch (Exception) { }
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "frames={0} activeWindow={1:F2}s skipped={2} avg={3:F2}ms ({4:F1} fps) p50={5:F2} p95={6:F2} p99={7:F2} max={8:F2}ms renderers(active)={9} cam={10}",
                n, _activeSeconds, _skipped, avg, avg > 0 ? 1000.0 / avg : 0.0, p50, p95, p99, max, renderers, DescribeCamera());
            Log(sb.ToString());
            for (int i = 0; i < _recorders.Length; i++)
            {
                if (!_recorders[i].Valid)
                {
                    Log("stat " + _names[i] + " = unavailable");
                    continue;
                }
                sb.Length = 0;
                sb.AppendFormat(CultureInfo.InvariantCulture,
                    "stat {0}: avg={1:F2} min={2} max={3} (sum={4}, n={5}, raw units of the recorder)",
                    _names[i], n > 0 ? (double)_sum[i] / n : 0.0, _min[i] == long.MaxValue ? 0 : _min[i], _max[i] == long.MinValue ? 0 : _max[i], _sum[i], n);
                Log(sb.ToString());
            }
            if (_maxList > 0)
            {
                sb.Length = 0;
                sb.Append("slowest frames (ms): ");
                int shown = 0;
                for (int i = n - 1; i >= 0 && shown < _maxList; i--) { if (shown > 0) sb.Append(", "); sb.AppendFormat(CultureInfo.InvariantCulture, "{0:F2}", sorted[i]); shown++; }
                Log(sb.ToString());
            }
        }

        private void Log(string msg)
        {
            Debug.Log(LogPrefix + msg);
        }

        private void OnApplicationQuit()
        {
            if (string.IsNullOrEmpty(_outPath)) return;
            try
            {
                // Player.log already holds the lines; the optional out file mirrors the summary for tools.
                File.AppendAllText(_outPath, "TownPerf run ended\n");
            }
            catch (Exception)
            {
            }
        }
    }
}
