using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 4 — Boot / Splash sequence (hud-spec § 31.1: "BootUI", System layer, never skips
    /// the title). Runtime-built uGUI through UiKit (zero serialized fields, no prefab nodes —
    /// main adds the component to HUD_Canvas; own BOOT_Canvas is created when there is no Canvas
    /// ancestor):
    ///
    ///   BOOT_Root                full-screen RectTransform (inactive while closed)
    ///     BOOT_Panel             full-screen #0F0D0C (UiKit.Bg) opaque, raycast target ON + Button (click = skip)
    ///       BOOT_Card1           wordmark card (1.3 s):
    ///         BOOT_Title         "UNDERLORD" (TitleFormat.Title) 72 Bold cream, centred
    ///         BOOT_Kicker        "A HEARTLAND CRIME STORY" (TitleFormat.Kicker) 24 Bold amber
    ///         BOOT_Loading       "Loading…" 16 muted
    ///       BOOT_Card2           notices card (1.1 s):
    ///         BOOT_NoticeHead    "BEFORE YOU START" 18 Bold amber
    ///         BOOT_NoticeAutosave "Autosave: your run saves at the motel bed and on a new day." 22 cream
    ///         BOOT_NoticeContent  content note (two lines) 20 muted
    ///       BOOT_Hint            "[Enter] Continue" 18 muted (persistent, bottom centre)
    ///
    /// Timing (BootSplashFormat): 2 cards, 1.3 s + 1.1 s = 2.4 s of unscaled time, each card at
    /// least 1.0 s. Enter / KeypadEnter / Space / Esc / mouse click skip the whole sequence
    /// immediately (first press finishes -> title). Update() advances Time.unscaledDeltaTime.
    ///
    /// Handoff (never skips the title, never double-shows it):
    ///   - Start() runs the boot once per session: skipped entirely when BootSplashUI.Enabled is
    ///     false, Application.isBatchMode is true, or the session already booted (_bootedThisSession,
    ///     cleared only by [RuntimeInitializeOnLoadMethod(SubsystemRegistration)] / ResetSession()).
    ///   - Begin(): TitleScreenUI components are disabled for the duration so the title cannot
    ///     read the skip key underneath the overlay; the boot root is brought to the last sibling
    ///     so it draws over sibling panels on the HUD canvas.
    ///   - Complete() / Skip(): hides the panel, restores Time.timeScale = 1 + clears
    ///     UIScreenStack.ExternalTimeScaleOwner, syncs the stack, re-enables the suppressed
    ///     TitleScreenUI components and calls TitleScreenUI.Show() on the first one that is
    ///     still hidden (an already-visible title is left alone — no double show), then raises
    ///     OnFinished once. No TitleScreenUI in the scene -> just closes.
    ///   - IScreen (UIScreenStack): ScreenId "boot_splash", Layer System, SortOrder 90, UI_System,
    ///     blocks world input, pauses time. While shown the component holds Time.timeScale = 0
    ///     (ExternalTimeScaleOwner = true, _ownsTimeScale set only when it acquired the hold: it boots
    ///     alone as the top screen, so it never inherits another owner); Close / OnDisable / OnDestroy
    ///     restore 1 + clear the flag only when it set them. Skip keys are read only while IsTop.
    ///   - Never touches Core state; no forced title show if there is nothing to show.
    ///
    /// UNITY-UNVERIFIED (no Editor here): rendered layout at 1920x1080, sibling order against the
    /// prefab TITLE_Panel, Start() ordering vs TitleScreenUI.Start(), play-mode timing. Logic is
    /// covered by the temp UI harness (T/opencode/theo_phase4_ui_harness) + real-DLL csc.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Boot Splash UI")]
    public sealed class BootSplashUI : MonoBehaviour, IScreen
    {
        // ------------------------------------------------------------------ constants

        public const string ScreenIdValue = "boot_splash";
        public const int SortOrderValue = 90;
        public const int OwnCanvasSortOrder = 100;

        public const string RootName = "BOOT_Root";
        public const string PanelName = "BOOT_Panel";
        public const string Card1Name = "BOOT_Card1";
        public const string Card2Name = "BOOT_Card2";
        public const string TitleName = "BOOT_Title";
        public const string KickerName = "BOOT_Kicker";
        public const string LoadingName = "BOOT_Loading";
        public const string HintName = "BOOT_Hint";
        public const string NoticeHeadName = "BOOT_NoticeHead";
        public const string NoticeAutosaveName = "BOOT_NoticeAutosave";
        public const string NoticeContentName = "BOOT_NoticeContent";
        public const string OwnCanvasName = "BOOT_Canvas";

        /// <summary>Static opt-out (tests / automation / PlayLauncher): false = the boot never runs.</summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>Raised once when the sequence completes or is skipped (after the title handoff).</summary>
        public static Action OnFinished;

        private static bool _bootedThisSession;

        // ------------------------------------------------------------------ runtime state

        private RectTransform _root;
        private Image _panel;
        private GameObject _card1;
        private GameObject _card2;
        private Text _title, _kicker, _loading, _hint, _noticeHead, _noticeAutosave, _noticeContent;
        private readonly List<TitleScreenUI> _suppressedTitles = new List<TitleScreenUI>();
        private bool _built;
        private bool _started;
        private bool _sequenceActive;
        private bool _ownsTimeScale;
        private float _elapsed;
        private int _card = -1;

        /// <summary>The live BootSplashUI (null when none is enabled).</summary>
        public static BootSplashUI Instance { get; private set; }

        /// <summary>True once the boot ran (or was skipped because it was disabled / batch mode) this session.</summary>
        public static bool BootedThisSession { get { return _bootedThisSession; } }

        public bool IsVisible { get; private set; }
        public bool IsOpen { get { return IsVisible; } }
        /// <summary>True while the sequence is on screen (visible and not yet completed/skipped).</summary>
        public bool IsPlaying { get { return IsVisible && _sequenceActive; } }
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }
        public float ElapsedSeconds { get { return _elapsed; } }
        public int CardIndex { get { return _card < 0 ? 0 : _card; } }
        public RectTransform Root { get { return _root; } }
        public Image Panel { get { return _panel; } }
        public GameObject Card1 { get { return _card1; } }
        public GameObject Card2 { get { return _card2; } }
        public Text TitleText { get { return _title; } }
        public Text KickerText { get { return _kicker; } }
        public Text LoadingText { get { return _loading; } }
        public Text HintText { get { return _hint; } }
        public Text NoticeHeadText { get { return _noticeHead; } }
        public Text NoticeAutosaveText { get { return _noticeAutosave; } }
        public Text NoticeContentText { get { return _noticeContent; } }

        // ------------------------------------------------------------------ IScreen (UIScreenStack, layer 3 System)

        public string ScreenId { get { return ScreenIdValue; } }
        public UILayer Layer { get { return UILayer.System; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return true; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_System; } }
        public int SortOrder { get { return SortOrderValue; } }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            Instance = this;
            UIScreenStack.Register(this);
        }

        private void Start()
        {
            if (_started) return;
            _started = true;
            if (_bootedThisSession) return;
            if (!Enabled || Application.isBatchMode)
            {
                _bootedThisSession = true;   // batch / opted out: never boot this session
                return;
            }
            Begin();
        }

        private void Update()
        {
            if (!IsVisible || !_sequenceActive) return;
#if ENABLE_LEGACY_INPUT_MANAGER
            // Ada audit: legacy keys belong to the top screen only (the boot is System sort 90 -> top while it runs).
            // The gate wraps only the key reads: the unscaled timer below still advances if another screen is above.
            if (UIScreenStack.IsTop(this)
                && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                    || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape)
                    || Input.GetMouseButtonDown(0)))
            {
                Skip();
                return;
            }
#endif
            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed >= BootSplashFormat.TotalSeconds)
            {
                Complete();
                return;
            }
            ApplyCard(false);
        }

        private void OnDisable()
        {
            bool wasActive = _sequenceActive;
            _sequenceActive = false;
            IsVisible = false;
            RestoreTitles();
            if (_root != null && _root.gameObject.activeSelf) _root.gameObject.SetActive(false);
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            UIScreenStack.Apply(false);
            if (ReferenceEquals(Instance, this)) Instance = null;
            if (wasActive) _bootedThisSession = true;
        }

        private void OnDestroy()
        {
            RestoreTitles();
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            if (ReferenceEquals(Instance, this)) Instance = null;
            if (_root != null)
            {
                if (Application.isPlaying) Destroy(_root.gameObject);
                else DestroyImmediate(_root.gameObject);
                _root = null;
                _panel = null;
                _card1 = null;
                _card2 = null;
            }
            UIScreenStack.Apply(false);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnSubsystemRegistration()
        {
            _bootedThisSession = false;
            Enabled = true;
            OnFinished = null;
            Instance = null;
        }

        /// <summary>Test / automation seam: forget that the session booted so a fresh component can boot again.</summary>
        public static void ResetSession()
        {
            _bootedThisSession = false;
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Starts the boot sequence now (marks the session booted, suppresses the title, freezes
        /// Time.timeScale, shows card 0). False when already visible or when the panel cannot be
        /// built. Start() calls this once per session unless disabled / batch mode.
        /// </summary>
        public bool Begin()
        {
            if (IsVisible) return false;
            _bootedThisSession = true;
            _started = true;
            EnsureBuilt();
            if (_root == null) return false;
            _elapsed = 0f;
            _card = -1;
            _sequenceActive = true;
            IsVisible = true;
            SuppressTitles();
            if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
            if (_root.parent != null) _root.SetAsLastSibling();
            if (!_ownsTimeScale)
            {
                _ownsTimeScale = true;
                UIScreenStack.ExternalTimeScaleOwner = true;   // this component holds Time.timeScale (the stack must not fight it)
                Time.timeScale = 0f;
            }
            ApplyCard(true);
            UIScreenStack.Sync(this);
            return true;
        }

        /// <summary>First press (Enter / Space / Esc / click) or a direct call: finish immediately -> title.</summary>
        public void Skip()
        {
            if (!_sequenceActive) return;
            Complete();
        }

        /// <summary>Same as Skip (the panel hides and the title comes up); no-op when not playing.</summary>
        public void Close()
        {
            if (!_sequenceActive) return;
            Complete();
        }

        // ------------------------------------------------------------------ internals

        private void Complete()
        {
            if (!_sequenceActive) return;
            _sequenceActive = false;
            IsVisible = false;
            if (_root != null && _root.gameObject.activeSelf) _root.gameObject.SetActive(false);
            ReleaseTimeScale();
            UIScreenStack.Sync(this);
            HandoffToTitle();
            Action handler = OnFinished;
            if (handler != null) handler();
        }

        private void ReleaseTimeScale()
        {
            if (!_ownsTimeScale) return;
            _ownsTimeScale = false;
            Time.timeScale = 1f;
            UIScreenStack.ExternalTimeScaleOwner = false;
        }

        private void SuppressTitles()
        {
            _suppressedTitles.Clear();
            TitleScreenUI[] titles = FindTitles();
            if (titles == null) return;
            for (int i = 0; i < titles.Length; i++)
            {
                TitleScreenUI t = titles[i];
                if (t == null) continue;
                if (t.enabled)
                {
                    t.enabled = false;     // stops TitleScreenUI.Start()/Update() reading the skip key underneath
                    _suppressedTitles.Add(t);
                }
            }
        }

        private void RestoreTitles()
        {
            if (_suppressedTitles.Count == 0) return;
            for (int i = 0; i < _suppressedTitles.Count; i++)
            {
                TitleScreenUI t = _suppressedTitles[i];
                if (t != null) t.enabled = true;
            }
            _suppressedTitles.Clear();
        }

        private void HandoffToTitle()
        {
            RestoreTitles();
            TitleScreenUI[] titles = FindTitles();
            if (titles == null) return;
            for (int i = 0; i < titles.Length; i++)
            {
                TitleScreenUI t = titles[i];
                if (t == null || !t.enabled) continue;
                if (t.IsVisible) return;      // already up underneath: never double-show
                t.Show();
                return;
            }
        }

        private static TitleScreenUI[] FindTitles()
        {
            try { return FindObjectsByType<TitleScreenUI>(FindObjectsInactive.Include); }
            catch (Exception) { return null; }
        }

        private void ApplyCard(bool force)
        {
            int card = BootSplashFormat.CardAt(_elapsed);
            if (!force && card == _card) return;
            _card = card;
            bool c1 = card == BootSplashFormat.CardWordmark;
            if (_card1 != null && _card1.activeSelf != c1) _card1.SetActive(c1);
            if (_card2 != null && _card2.activeSelf != !c1) _card2.SetActive(!c1);
        }

        // ------------------------------------------------------------------ build (runtime uGUI, UiKit)

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Transform parent = transform;
            if (GetComponentInParent<Canvas>() == null)
            {
                // No Canvas ancestor: own ScreenSpaceOverlay canvas (sort 100, 1920x1080, match 0.5).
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

            _panel = UiKit.MakeStretchedImage(_root, PanelName, null, UiKit.Bg, true);
            Button skip = _panel.gameObject.AddComponent<Button>();
            skip.targetGraphic = _panel;                       // the whole boot panel is a click-to-skip target
            skip.onClick.AddListener(HandlePanelClicked);

            // ---- card 1: wordmark ----
            RectTransform c1 = UiKit.RectOf(UiKit.NewUiObject(Card1Name, _root));
            UiKit.Stretch(c1);
            _card1 = c1.gameObject;
            _title = UiKit.MakeText(c1, TitleName, BootSplashFormat.Title, 72, UiKit.Cream, true,
                TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 40f, 1200f, 96f);
            _kicker = UiKit.MakeText(c1, KickerName, BootSplashFormat.Kicker, 24, UiKit.Amber, true,
                TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, -36f, 1200f, 36f);
            _loading = UiKit.MakeText(c1, LoadingName, BootSplashFormat.LoadingLine, 16, UiKit.Muted, false,
                TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, -150f, 600f, 24f);

            // ---- card 2: notices ----
            RectTransform c2 = UiKit.RectOf(UiKit.NewUiObject(Card2Name, _root));
            UiKit.Stretch(c2);
            _card2 = c2.gameObject;
            _noticeHead = UiKit.MakeText(c2, NoticeHeadName, BootSplashFormat.NoticeHead, 18, UiKit.Amber, true,
                TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 96f, 1200f, 28f);
            _noticeAutosave = UiKit.MakeText(c2, NoticeAutosaveName, BootSplashFormat.NoticeAutosave, 22, UiKit.Cream, false,
                TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 30f, 1400f, 34f);
            _noticeContent = UiKit.MakeText(c2, NoticeContentName, BootSplashFormat.NoticeContent, 20, UiKit.Muted, false,
                TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, -40f, 1400f, 68f, true);

            _hint = UiKit.MakeText(_root, HintName, BootSplashFormat.Hint, 18, UiKit.Muted, false,
                TextAnchor.MiddleCenter, 0.5f, 0f, 0.5f, 0f, 0f, 40f, 600f, 26f);

            if (_card2 != null) _card2.SetActive(false);
            _root.gameObject.SetActive(false);
        }

        private void HandlePanelClicked()
        {
            Skip();
        }
    }
}
