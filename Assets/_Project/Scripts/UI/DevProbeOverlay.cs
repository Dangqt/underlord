using System;
using System.IO;
using System.Reflection;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 4 — F9 Dev / Lighting Probe overlay (hud-spec § 31.5; debug / development only).
    /// NOT an IScreen: it never pauses time, never touches Cursor, never blocks input — every
    /// graphic it builds has raycastTarget = false and there is no Button. Zero serialized fields.
    /// Runtime uGUI through UiKit under an own overlay canvas when there is no Canvas ancestor:
    ///
    ///   DEV_Root                  full-screen RectTransform (inactive while hidden; NOT raycast-blocking)
    ///     DEV_Panel               top-right card (440 x 136, anchored 1,1, -16, -16), ui_round_8 #14110F a0.92
    ///       DEV_Header            "DEV · t=0.30 · 08:00 · $1,240" 17 Bold amber (DevProbeFormat.Header)
    ///       DEV_Rig               "DayNight t = 0.30 (dusk) — clock" / "… — forced" 15 cream
    ///       DEV_Keys              "[F9] hide · [0/R] clock · [1] 0.00 [2] 0.30 [3] 0.55" 13 muted
    ///       DEV_KeysCash          "[C] +$1,000 clean (test) · [P] screenshot" 13 muted
    ///       DEV_Status            last action / feedback 13 green (e.g. "+$1,000 clean (test) — clean $1,240")
    ///
    /// Availability (F9 does nothing unless available):
    ///   Debug.isDebugBuild || Application.isEditor || DevProbeOverlay.Enabled ||
    ///   command line "-uldev" / environment UL_DEV=1.  In a release player build all of those are
    ///   off by default (Enabled = false), so F9 is inert unless main / the user opts in with
    ///   `-uldev` or sets Enabled = true.
    ///
    /// Keys (legacy Input, #if ENABLE_LEGACY_INPUT_MANAGER):
    ///   F9          show / hide the panel (the only key read while hidden)
    ///   1           force t = 0.00 (midnight)   [keypad 1 alias]
    ///   2           force t = DayNightLightingRig.ReferenceTime (0.30 dusk)
    ///   3           force t = 0.55 (noon)
    ///   0 / R       resume the game clock: followGameClock = true + snap the rigs to the current game hour
    ///   C / 4       add test cash: GameManager.AddCleanCash(1000) — the real public Core verb
    ///               (clamps >= 0, raises GameEvents.CashChanged, refreshes story); no private writes
    ///   P / 5       one-frame screenshot: ScreenCapture.CaptureScreenshot(
    ///               Application.persistentDataPath + "/Underlord/probe_runtime_<n>.png"); status shows
    ///               the file name, Debug.Log gets the full path. This is a SINGLE frame of whatever
    ///               the camera shows (the overlay included) — NOT the Editor six-angle probe sheet.
    ///
    /// Forcing a time calls DayNightLightingRig.ApplyAll(t) on the existing rigs and clears their
    /// private [SerializeField] followGameClock flag through reflection for the duration (the rig
    /// exposes no public setter; its Update would otherwise overwrite the forced look on the next
    /// hour change). It never rebuilds the rig and never touches the rig's default values.
    /// Resuming sets followGameClock = true and calls ApplyAll(currentHour / hoursPerDay).
    ///
    /// UNITY-UNVERIFIED (no Editor here): rendered placement at 1920x1080, real ScreenCapture
    /// output, real keyboard events; logic is covered by the temp UI harness
    /// (T/opencode/theo_phase4_ui_harness) + Tools/HandsVerifier (pure DevProbeFormat) + real-DLL csc.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Dev Probe Overlay (F9)")]
    public sealed class DevProbeOverlay : MonoBehaviour
    {
        // ------------------------------------------------------------------ constants

        public const string DevArg = "-uldev";
        public const string DevEnvVar = "UL_DEV";
        public const string OwnCanvasName = "DEV_Canvas";
        public const int OwnCanvasSortOrder = 300;

        public const string RootName = "DEV_Root";
        public const string PanelName = "DEV_Panel";
        public const string HeaderName = "DEV_Header";
        public const string RigName = "DEV_Rig";
        public const string KeysName = "DEV_Keys";
        public const string KeysCashName = "DEV_KeysCash";
        public const string StatusName = "DEV_Status";

        public const float PanelWidth = 440f;
        public const float PanelHeight = 136f;

        private static readonly Color PanelTint = new Color(0x14 / 255f, 0x11 / 255f, 0x0F / 255f, 0.92f);

        /// <summary>Opt-in seat for builds where Debug.isDebugBuild / Application.isEditor are false (default false).</summary>
        public static bool Enabled { get; set; } = false;

        // ------------------------------------------------------------------ runtime state

        private RectTransform _root;
        private Image _panel;
        private Text _header, _rigLine, _keys, _keysCash, _statusLine;
        private bool _built;
        private bool _visible;
        private bool _forced;
        private string _status = DevProbeFormat.StatusReady;
        private int _shotIndex;
        private int _cashAdds;
        private float _lastAppliedTime;
        private string _lastScreenshotPath = "";

        /// <summary>The live overlay (null when none is enabled).</summary>
        public static DevProbeOverlay Instance { get; private set; }

        /// <summary>True in editor / development builds, when Enabled is set, or with -uldev / UL_DEV=1.</summary>
        public static bool IsAvailable
        {
            get
            {
                if (Enabled) return true;
                if (Debug.isDebugBuild || Application.isEditor) return true;
                return HasDevFlag();
            }
        }

        public bool IsVisible { get { return _visible; } }
        public bool IsAvailableNow { get { return IsAvailable; } }
        public bool ForcedLighting { get { return _forced; } }
        public string Status { get { return _status ?? ""; } }
        public int CashAddCount { get { return _cashAdds; } }
        public int ShotCount { get { return _shotIndex; } }
        public float LastAppliedTime { get { return _lastAppliedTime; } }
        public string LastScreenshotPath { get { return _lastScreenshotPath ?? ""; } }
        public RectTransform Root { get { return _root; } }
        public Image Panel { get { return _panel; } }
        public Text HeaderText { get { return _header; } }
        public Text RigText { get { return _rigLine; } }
        public Text KeysText { get { return _keys; } }
        public Text KeysCashText { get { return _keysCash; } }
        public Text StatusText { get { return _statusLine; } }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(Instance, this)) Instance = null;
            if (_root != null)
            {
                if (Application.isPlaying) Destroy(_root.gameObject);
                else DestroyImmediate(_root.gameObject);
                _root = null;
                _panel = null;
            }
        }

        private void OnDisable()
        {
            _visible = false;
            if (_root != null && _root.gameObject.activeSelf) _root.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!IsAvailable) return;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F9))
            {
                Toggle();
                return;
            }
            if (!_visible) return;
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) { ForceTime(DevProbeFormat.MidnightTime); return; }
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) { ForceTime(DayNightLightingRig.ReferenceTime); return; }
            if (Input.GetKeyDown(KeyCode.Alpha3)) { ForceTime(DevProbeFormat.NoonTime); return; }
            if (Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.R)) { ResumeClock(); return; }
            if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.Alpha4)) { AddTestCash(); return; }
            if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Alpha5)) { CaptureScreenshot(); return; }
#endif
            Refresh();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>F9: show/hide the panel. No-op when the overlay is not available.</summary>
        public void Toggle()
        {
            if (!IsAvailable) return;
            if (_visible) Hide();
            else Show();
        }

        /// <summary>Builds (first time) and shows the panel. False when not available.</summary>
        public bool Show()
        {
            if (!IsAvailable) return false;
            EnsureBuilt();
            if (_root == null) return false;
            _visible = true;
            if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
            Refresh();
            return true;
        }

        /// <summary>Hides the panel (does not touch timeScale or cursor).</summary>
        public void Hide()
        {
            _visible = false;
            if (_root != null && _root.gameObject.activeSelf) _root.gameObject.SetActive(false);
        }

        /// <summary>
        /// Forces the scene lighting to normalised time <paramref name="t"/> (0..1): clears each
        /// DayNightLightingRig's followGameClock flag and calls DayNightLightingRig.ApplyAll(t).
        /// </summary>
        public void ForceTime(float t)
        {
            float time = DevProbeFormat.ClampTime(t);
            _forced = true;
            DayNightLightingRig[] rigs = FindRigs();
            SetFollowGameClock(rigs, false);
            DayNightLightingRig.ApplyAll(time);
            _lastAppliedTime = time;
            _status = DevProbeFormat.TimeFeedback(time);
            Refresh();
        }

        /// <summary>0 / R: gives the rigs back to the game clock and snaps them to the current game hour.</summary>
        public void ResumeClock()
        {
            _forced = false;
            DayNightLightingRig[] rigs = FindRigs();
            SetFollowGameClock(rigs, true);
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State != null && gm.Config != null && gm.Config.hoursPerDay > 0)
            {
                int hour = GameClock.HourOf(gm.State.tickIndex, gm.Config);
                float t = hour / (float)gm.Config.hoursPerDay;
                DayNightLightingRig.ApplyAll(t);
                _lastAppliedTime = t;
            }
            _status = DevProbeFormat.ResumeFeedback;
            Refresh();
        }

        /// <summary>C / 4: adds +$1,000 clean for testing through the real public Core verb GameManager.AddCleanCash.</summary>
        public int AddTestCash()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null)
            {
                _status = DevProbeFormat.NoGameLine;
                Refresh();
                return 0;
            }
            int after = gm.AddCleanCash(DevProbeFormat.TestCash);
            _cashAdds++;
            _status = DevProbeFormat.CashFeedback(DevProbeFormat.TestCash, after);
            Refresh();
            return after;
        }

        /// <summary>
        /// P / 5: single-frame screenshot to persistentDataPath/Underlord/probe_runtime_&lt;n&gt;.png via
        /// ScreenCapture.CaptureScreenshot; the status line shows the file name and Debug.Log the full path.
        /// </summary>
        public bool CaptureScreenshot()
        {
            _shotIndex++;
            string fileName = DevProbeFormat.ScreenshotName(_shotIndex);
            string folder = "";
            string path = fileName;
            try
            {
                string root = Application.persistentDataPath ?? "";
                if (root.Length > 0)
                {
                    folder = Path.Combine(Path.Combine(root, DevProbeFormat.ShotFolderName), "");
                    if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
                    path = Path.Combine(folder, fileName);
                }
            }
            catch (Exception)
            {
                path = fileName;
            }
            string safePath = path.Replace('\\', '/');
            try
            {
                ScreenCapture.CaptureScreenshot(safePath);
            }
            catch (Exception)
            {
                _status = DevProbeFormat.ScreenshotFailedLine;
                Refresh();
                return false;
            }
            _lastScreenshotPath = safePath;
            _status = DevProbeFormat.ScreenshotFeedback(fileName);
            Debug.Log("DevProbeOverlay: screenshot -> " + safePath);
            Refresh();
            return true;
        }

        /// <summary>Re-reads the rig / clock / cash into the header, rig line and status line.</summary>
        public void Refresh()
        {
            if (_header == null) return;
            GameManager gm = GameManager.Instance;
            float t = CurrentRigTime();
            int hour = 0;
            int cash = 0;
            if (gm != null && gm.State != null)
            {
                if (gm.Config != null) hour = GameClock.HourOf(gm.State.tickIndex, gm.Config);
                if (gm.State.player != null) cash = gm.State.player.cleanCash;
            }
            _header.text = DevProbeFormat.Header(t, hour, cash);
            if (_rigLine != null) _rigLine.text = DevProbeFormat.RigLine(t, _forced);
            if (_keys != null) _keys.text = DevProbeFormat.KeysLighting;
            if (_keysCash != null) _keysCash.text = DevProbeFormat.KeysActions;
            if (_statusLine != null) _statusLine.text = _status ?? "";
        }

        // ------------------------------------------------------------------ helpers

        private static bool HasDevFlag()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                if (args != null)
                {
                    for (int i = 0; i < args.Length; i++)
                    {
                        if (args[i] != null && string.Equals(args[i].Trim(), DevArg, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                }
                string env = Environment.GetEnvironmentVariable(DevEnvVar);
                if (!string.IsNullOrEmpty(env))
                {
                    string e = env.Trim();
                    if (e == "1" || string.Equals(e, "true", StringComparison.OrdinalIgnoreCase) || string.Equals(e, "yes", StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            catch (Exception)
            {
            }
            return false;
        }

        private static DayNightLightingRig[] FindRigs()
        {
            try { return FindObjectsByType<DayNightLightingRig>(FindObjectsInactive.Include); }
            catch (Exception) { return null; }
        }

        private static void SetFollowGameClock(DayNightLightingRig[] rigs, bool follow)
        {
            if (rigs == null || rigs.Length == 0) return;
            FieldInfo field = null;
            try { field = typeof(DayNightLightingRig).GetField("followGameClock", BindingFlags.Instance | BindingFlags.NonPublic); }
            catch (Exception) { field = null; }
            if (field == null) return;   // rig changed: forced time still applies until its own hour change
            for (int i = 0; i < rigs.Length; i++)
            {
                if (rigs[i] == null) continue;
                try { field.SetValue(rigs[i], follow); }
                catch (Exception) { }
            }
        }

        private static float CurrentRigTime()
        {
            DayNightLightingRig[] rigs = FindRigs();
            if (rigs != null)
            {
                for (int i = 0; i < rigs.Length; i++)
                {
                    if (rigs[i] != null) return rigs[i].TimeOfDay01;
                }
            }
            return DayNightLightingRig.ReferenceTime;
        }

        // ------------------------------------------------------------------ build (runtime uGUI, UiKit)

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Transform parent = transform;
            if (GetComponentInParent<Canvas>() == null)
            {
                GameObject canvasGo = new GameObject(OwnCanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvasGo.transform.SetParent(parent, false);
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = OwnCanvasSortOrder;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                parent = canvasGo.transform;
            }

            _root = UiKit.RectOf(UiKit.NewUiObject(RootName, parent));
            UiKit.Stretch(_root);

            _panel = UiKit.MakeSizedImage(_root, PanelName, UiKit.Round8(), PanelTint, 1f, 1f, 1f, 1f, -16f, -16f, PanelWidth, PanelHeight, false);
            _header = UiKit.MakeText(_panel.transform, HeaderName, "", 17, UiKit.Amber, true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 12f, -8f, PanelWidth - 24f, 24f);
            _rigLine = UiKit.MakeText(_panel.transform, RigName, "", 15, UiKit.Cream, false,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 12f, -32f, PanelWidth - 24f, 20f);
            _keys = UiKit.MakeText(_panel.transform, KeysName, DevProbeFormat.KeysLighting, 15, UiKit.Muted, false,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 12f, -54f, PanelWidth - 24f, 20f);
            _keysCash = UiKit.MakeText(_panel.transform, KeysCashName, DevProbeFormat.KeysActions, 15, UiKit.Muted, false,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 12f, -76f, PanelWidth - 24f, 20f);
            _statusLine = UiKit.MakeText(_panel.transform, StatusName, _status, 13, UiKit.Green, false,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 12f, -94f, PanelWidth - 24f, 18f);

            _root.gameObject.SetActive(false);
        }
    }
}
