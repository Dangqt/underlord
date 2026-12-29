using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 4 — Loading Screen (hud-spec § 31.1: "LoadingUI", System layer, id "loading",
    /// timeScale 0). Runtime-built uGUI through UiKit on a persistent overlay canvas:
    ///
    ///   LOADING_Canvas           ScreenSpaceOverlay canvas (sort 490, 1920x1080, match 0.5),
    ///                            DontDestroyOnLoad — survives a single-mode city scene load
    ///     LOADING_Root           full-screen RectTransform (inactive while hidden)
    ///       LOADING_Backdrop     full-screen #0F0D0C (UiKit.Bg), raycast target ON
    ///       LOADING_Panel        900 x 420 centred card, ui_round_16 #14110F a0.96 + LOADING_Outline (amber outline)
    ///         LOADING_Dusk       ui_shade_v amber a0.14 dusk card strip behind the header (no new art)
    ///         LOADING_Title      "LOADING ASHFORD" 34 Bold cream (LoadingScreenFormat.Title)
    ///         LOADING_Sub        "The corridor is still for sale." 20 muted
    ///         LOADING_ProgressTrack ui_round_8 760 x 18, line colour
    ///           LOADING_ProgressFill ui_round_8 amber, anchored left, width = 760 * progress
    ///         LOADING_ProgressText "Loading… 40%" 18 muted (LoadingScreenFormat.ProgressText)
    ///         LOADING_Tip        rotating tip 18 cream (15 tips from LoadingScreenFormat.Tips(cfg))
    ///         LOADING_Hint       "Sit tight — the city is coming into view." 16 muted
    ///
    /// Public API (zero serialized fields; main adds the component to HUD_Canvas):
    ///   Show(string cityName, int tipIndex = -1) : bool   open the overlay for a city (tip -1 = deterministic
    ///                                                     start from city + tick; tips rotate every 2.5 s unscaled)
    ///   Hide()                                            close it (restores Time.timeScale = 1 + clears owner)
    ///   SetProgress(float 0..1)                           drive the bar / "Loading… N%" text by hand
    ///   ShowForLoad(string cityName, AsyncOperation op)   open and drive from op.progress, auto-hide on op.isDone
    ///                                                     (LoadingLoadDriver on the persistent canvas — survives the load)
    ///   Bind(CityTravelService) / Unbind() / AutoBind()   subscribe TravelStarted -> Show(city display name) +
    ///                                                     travel driver (expected scene key, pseudo-progress to 0.9,
    ///                                                     hides on SceneManager.sceneLoaded / TravelCompleted /
    ///                                                     a 20 s watchdog); TravelCompleted -> Hide
    ///   NextTip()                                         advance the tip
    ///   Instance, IsVisible / IsOpen, HoldsTimeScale, IsSharedVisible (static), Progress, CityName, TipIndex,
    ///   Tips, node getters (TitleText, SubText, ProgressText, TipText, HintText, ProgressFill, ProgressTrack, ...)
    ///
    /// Integration (no edits to Rocco's CityTravelService): Start() auto-binds to the scene's
    /// CityTravelService when AutoBindTravelService is true (default) — the existing public
    /// TravelStarted / TravelCompleted events drive the overlay; for a real scene load the travel
    /// driver waits for SceneManager.sceneLoaded of the expected scene key on the persistent
    /// canvas, so it still finishes after the old scene (and this component) is gone. Main can
    /// also call ShowForLoad itself where an AsyncOperation is at hand.
    ///
    /// IScreen (UIScreenStack): ScreenId "loading", Layer System, SortOrder 80, UI_System,
    /// blocks world input, pauses time. While shown this component owns Time.timeScale = 0
    /// (UIScreenStack.ExternalTimeScaleOwner = true); Hide / OnDisable / OnDestroy restore 1 and
    /// clear the owner. Never writes Core state.
    ///
    /// UNITY-UNVERIFIED (no Editor here): rendered layout at 1920x1080, canvas draw order vs the
    /// HUD canvas, real SceneManager.sceneLoaded timing, DontDestroyOnLoad across a real single
    /// scene load. Logic is covered by Tools/HandsVerifier (pure format) + the temp UI harness
    /// (T/opencode/theo_phase4_ui_harness) + real-DLL csc.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Loading Screen UI")]
    public sealed class LoadingScreenUI : MonoBehaviour, IScreen
    {
        // ------------------------------------------------------------------ constants

        public const string ScreenIdValue = "loading";
        public const int SortOrderValue = 80;
        public const int CanvasSortOrder = 490;

        public const string CanvasName = "LOADING_Canvas";
        public const string RootName = "LOADING_Root";
        public const string BackdropName = "LOADING_Backdrop";
        public const string PanelName = "LOADING_Panel";
        public const string OutlineName = "LOADING_Outline";
        public const string DuskName = "LOADING_Dusk";
        public const string TitleName = "LOADING_Title";
        public const string SubName = "LOADING_Sub";
        public const string TrackName = "LOADING_ProgressTrack";
        public const string FillName = "LOADING_ProgressFill";
        public const string ProgressName = "LOADING_ProgressText";
        public const string TipName = "LOADING_Tip";
        public const string HintName = "LOADING_Hint";

        public const float PanelWidth = 900f;
        public const float PanelHeight = 420f;
        public const float BarWidth = 760f;
        public const float BarHeight = 18f;
        /// <summary>Travel-bound (no AsyncOperation) pseudo-progress reaches 0.9 after this many unscaled seconds.</summary>
        public const float PseudoProgressSeconds = 2.4f;
        /// <summary>A travel-bound that never reports completion hides itself after this many unscaled seconds.</summary>
        public const float TravelWatchdogSeconds = 20f;

        private static readonly Color DuskTint = new Color(1f, 0xD2 / 255f, 0x7A / 255f, 0.14f);

        /// <summary>When true (default) Start() binds to the scene's CityTravelService (travel events drive the overlay).</summary>
        public static bool AutoBindTravelService { get; set; } = true;

        // ------------------------------------------------------------------ shared persistent overlay

        private static LoadingPanel _panel;
        private static LoadingLoadDriver _driver;

        // ------------------------------------------------------------------ instance state

        private string _cityName = "";
        private string[] _tips = new string[0];
        private int _tipIndex;
        private float _tipTimer;
        private bool _visible;
        private bool _ownsTimeScale;
        private CityTravelService _travel;

        /// <summary>The live LoadingScreenUI (null when none is enabled).</summary>
        public static LoadingScreenUI Instance { get; private set; }

        /// <summary>True while the shared overlay canvas is on screen (even if the component that showed it was unloaded).</summary>
        public static bool IsSharedVisible { get { return _panel != null && _panel.IsVisible; } }

        public bool IsVisible { get { return _visible; } }
        public bool IsOpen { get { return _visible; } }
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }
        public string CityName { get { return _cityName ?? ""; } }
        public int TipIndex { get { return _tipIndex; } }
        public int TipCount { get { return _tips != null ? _tips.Length : 0; } }
        public float Progress { get { return _panel != null ? _panel.Progress : 0f; } }
        public bool BoundToTravel { get { return _travel != null; } }
        public bool DriverActive { get { return _driver != null; } }

        public GameObject CanvasObject { get { return _panel != null ? _panel.canvasGo : null; } }
        public Canvas Canvas { get { return _panel != null ? _panel.canvas : null; } }
        public RectTransform Root { get { return _panel != null ? _panel.root : null; } }
        public RectTransform Panel { get { return _panel != null ? _panel.panel : null; } }
        public Image OutlineImage { get { return _panel != null ? _panel.outline : null; } }
        public Image DuskImage { get { return _panel != null ? _panel.dusk : null; } }
        public Text TitleText { get { return _panel != null ? _panel.title : null; } }
        public Text SubText { get { return _panel != null ? _panel.sub : null; } }
        public Text ProgressText { get { return _panel != null ? _panel.progressText : null; } }
        public Text TipText { get { return _panel != null ? _panel.tip : null; } }
        public Text HintText { get { return _panel != null ? _panel.hint : null; } }
        public Image ProgressTrack { get { return _panel != null ? _panel.track : null; } }
        public Image ProgressFill { get { return _panel != null ? _panel.fill : null; } }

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
            if (AutoBindTravelService && _travel == null) AutoBind();
        }

        private void Update()
        {
            if (!_visible) return;
            _tipTimer += Time.unscaledDeltaTime;
            if (_tipTimer >= LoadingScreenFormat.DefaultTipSeconds) NextTip();
        }

        private void OnDisable()
        {
            Unbind();
            _visible = false;
            if (_driver == null && _panel != null) _panel.SetVisible(false);
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            UIScreenStack.Apply(false);
            if (ReferenceEquals(Instance, this)) Instance = null;
        }

        private void OnDestroy()
        {
            Unbind();
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            if (ReferenceEquals(Instance, this)) Instance = null;
            if (_driver == null) HideShared();
            UIScreenStack.Apply(false);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnSubsystemRegistration()
        {
            _panel = null;
            _driver = null;
            Instance = null;
            AutoBindTravelService = true;
        }

        /// <summary>Test / automation seam: drops the shared persistent panel + driver statics.</summary>
        public static void ResetShared()
        {
            if (_driver != null)
            {
                try { _driver.Cancel(); Destroy(_driver); } catch (Exception) { }
            }
            _driver = null;
            if (_panel != null && _panel.canvasGo != null)
            {
                try { Destroy(_panel.canvasGo); } catch (Exception) { }
            }
            _panel = null;
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Opens the loading overlay for <paramref name="cityName"/>: title "LOADING &lt;CITY&gt;",
        /// sub, hint, the tip list from the live BalanceConfig, progress reset to 0, time frozen.
        /// <paramref name="tipIndex"/> -1 picks a deterministic starting tip (city + tick).
        /// </summary>
        public bool Show(string cityName, int tipIndex = -1)
        {
            return ShowCore(cityName, tipIndex, 0f);
        }

        /// <summary>Closes the overlay, stops any active load driver, restores Time.timeScale = 1 and syncs the stack.</summary>
        public void Hide()
        {
            LoadingLoadDriver d = _driver;
            if (d != null) d.FinishNow();          // -> NotifyDriverFinished -> _driver cleared, OnDriverFinished, panel hidden
            _visible = false;
            if (_driver == null && _panel != null) _panel.SetVisible(false);
            ReleaseTimeScale();
            UIScreenStack.Sync(this);
        }

        /// <summary>Sets the progress bar + "Loading… N%" text (clamped 0..1; NaN -> 0).</summary>
        public void SetProgress(float progress01)
        {
            if (_panel != null) _panel.SetProgress(progress01);
        }

        /// <summary>Advances to the next tip (+1, wrapping) and resets the rotation timer.</summary>
        public void NextTip()
        {
            if (_tips == null || _tips.Length == 0) return;
            _tipIndex = LoadingScreenFormat.NextTipIndex(_tipIndex, _tips.Length);
            _tipTimer = 0f;
            if (_panel != null) _panel.SetTip(LoadingScreenFormat.TipLine(_tips[_tipIndex]));
        }

        /// <summary>
        /// Opens the overlay and drives its bar from <paramref name="op"/>.progress (clamped 0..1),
        /// writing 100% and hiding when op.isDone. The driver lives on the DontDestroyOnLoad
        /// LOADING_Canvas, so it finishes even if this scene (and this component) is unloaded by
        /// the load. False for a null op / build failure.
        /// </summary>
        public bool ShowForLoad(string cityName, UnityEngine.AsyncOperation op)
        {
            if (op == null) return false;
            if (!ShowCore(cityName, -1, 0f)) return false;
            LoadingLoadDriver d = AttachDriver();
            if (d == null) return false;
            d.BeginOp(op, _panel);
            if (op.isDone) _panel.SetProgress(1f);
            return true;
        }

        /// <summary>Subscribes to a CityTravelService (TravelStarted -> Show + travel driver, TravelCompleted -> Hide).</summary>
        public void Bind(CityTravelService travel)
        {
            if (travel == null) return;
            if (ReferenceEquals(_travel, travel)) return;
            Unbind();
            _travel = travel;
            _travel.TravelStarted += HandleTravelStarted;
            _travel.TravelCompleted += HandleTravelCompleted;
        }

        /// <summary>Unsubscribes from the bound CityTravelService (no-op when none).</summary>
        public void Unbind()
        {
            if (_travel == null) return;
            try
            {
                _travel.TravelStarted -= HandleTravelStarted;
                _travel.TravelCompleted -= HandleTravelCompleted;
            }
            catch (Exception)
            {
            }
            _travel = null;
        }

        /// <summary>Binds to the first CityTravelService in the loaded scenes (false when already bound / none found).</summary>
        public bool AutoBind()
        {
            if (_travel != null) return false;
            CityTravelService[] all = null;
            try { all = FindObjectsByType<CityTravelService>(FindObjectsInactive.Include); }
            catch (Exception) { all = null; }
            if (all == null) return false;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null)
                {
                    Bind(all[i]);
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ internals

        private bool ShowCore(string cityName, int tipIndex, float initialProgress)
        {
            if (_driver != null)
            {
                LoadingLoadDriver old = _driver;
                _driver = null;
                old.Cancel();
                try { Destroy(old); } catch (Exception) { }
            }
            LoadingPanel panel = EnsurePanel();
            if (panel == null) return false;

            _cityName = cityName ?? "";
            _tips = LoadingScreenFormat.Tips(Config());
            if (_tips == null || _tips.Length == 0) _tips = LoadingScreenFormat.Tips(null);
            int count = _tips.Length;
            _tipIndex = tipIndex >= 0 ? tipIndex % count : LoadingScreenFormat.StartTipIndex(_cityName, count, Tick());
            if (_tipIndex < 0) _tipIndex += count;
            _tipTimer = 0f;
            _visible = true;

            panel.SetCity(LoadingScreenFormat.Title(_cityName));
            if (panel.sub != null) panel.sub.text = LoadingScreenFormat.Sub;
            if (panel.hint != null) panel.hint.text = LoadingScreenFormat.Hint;
            panel.SetTip(LoadingScreenFormat.TipLine(_tips[_tipIndex]));
            panel.SetProgress(LoadingScreenFormat.Clamp01(initialProgress));
            panel.SetVisible(true);
            if (!_ownsTimeScale)
            {
                _ownsTimeScale = true;
                UIScreenStack.ExternalTimeScaleOwner = true;   // this component holds Time.timeScale (the stack must not fight it)
                Time.timeScale = 0f;
            }
            UIScreenStack.Sync(this);
            return true;
        }

        private static LoadingPanel EnsurePanel()
        {
            if (_panel != null && _panel.canvasGo != null && _panel.root != null) return _panel;
            _panel = LoadingPanel.Build();
            return _panel;
        }

        private static LoadingLoadDriver AttachDriver()
        {
            if (_driver != null)
            {
                LoadingLoadDriver old = _driver;
                _driver = null;
                old.Cancel();
                try { Destroy(old); } catch (Exception) { }
            }
            if (_panel == null || _panel.canvasGo == null) return null;
            LoadingLoadDriver d = _panel.canvasGo.AddComponent<LoadingLoadDriver>();
            _driver = d;
            return d;
        }

        internal static bool IsActiveDriver(LoadingLoadDriver driver)
        {
            return driver != null && ReferenceEquals(_driver, driver);
        }

        internal static void NotifyDriverFinished(LoadingLoadDriver driver)
        {
            if (driver != null && ReferenceEquals(_driver, driver)) _driver = null;
            LoadingScreenUI inst = Instance;
            if (inst != null) inst.OnDriverFinished();
            else HideShared();
        }

        private void OnDriverFinished()
        {
            _visible = false;
            ReleaseTimeScale();
            UIScreenStack.Sync(this);
        }

        private void HandleTravelStarted(string cityId, string sceneName)
        {
            string label = CityLabel(cityId);
            if (!ShowCore(label, -1, 0f)) return;
            if (string.IsNullOrEmpty(sceneName)) return;   // simulated travel: TravelCompleted follows immediately
            LoadingLoadDriver d = AttachDriver();
            if (d == null) return;
            d.BeginTravel(SafeSceneKey(sceneName), _panel, TravelWatchdogSeconds);
        }

        private void HandleTravelCompleted(string cityId, string sceneName)
        {
            LoadingLoadDriver d = _driver;
            if (d != null)
            {
                d.FinishNow();
                return;
            }
            if (_visible) Hide();
        }

        private void ReleaseTimeScale()
        {
            if (!_ownsTimeScale) return;
            _ownsTimeScale = false;
            Time.timeScale = 1f;
            UIScreenStack.ExternalTimeScaleOwner = false;
        }

        private static void HideShared()
        {
            if (_panel != null) _panel.SetVisible(false);
        }

        private static string CityLabel(string cityId)
        {
            string id = (cityId ?? "").Trim();
            if (id.Length == 0) return "";
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.Catalog != null)
            {
                CityData city = gm.Catalog.FindCity(id);
                if (city != null && !string.IsNullOrEmpty(city.displayName)) return city.displayName;
            }
            return id;
        }

        private static string SafeSceneKey(string sceneName)
        {
            try { return CityTravelService.SceneKey(sceneName); }
            catch (Exception) { return sceneName ?? ""; }
        }

        private static BalanceConfig Config()
        {
            GameManager gm = GameManager.Instance;
            return gm != null ? gm.Config : null;
        }

        private static long Tick()
        {
            GameManager gm = GameManager.Instance;
            return gm != null && gm.State != null ? gm.State.tickIndex : 0L;
        }
    }

    /// <summary>
    /// The persistent loading overlay nodes (built once per session on LOADING_Canvas, a
    /// DontDestroyOnLoad ScreenSpaceOverlay canvas) — shared by LoadingScreenUI and the load driver.
    /// </summary>
    internal sealed class LoadingPanel
    {
        public GameObject canvasGo;
        public Canvas canvas;
        public RectTransform root;
        public RectTransform panel;
        public Image backdrop;
        public Image panelImage;
        public Image outline;
        public Image dusk;
        public Image track;
        public Image fill;
        public Text title;
        public Text sub;
        public Text progressText;
        public Text tip;
        public Text hint;
        private float _progress;

        public float Progress { get { return _progress; } }
        public bool IsVisible { get { return root != null && root.gameObject.activeSelf; } }

        public static LoadingPanel Build()
        {
            LoadingPanel p = new LoadingPanel();
            GameObject canvasGo = new GameObject(LoadingScreenUI.CanvasName,
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            try { UnityEngine.Object.DontDestroyOnLoad(canvasGo); } catch (Exception) { }
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = LoadingScreenUI.CanvasSortOrder;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            p.canvasGo = canvasGo;
            p.canvas = canvas;

            p.root = UiKit.RectOf(UiKit.NewUiObject(LoadingScreenUI.RootName, canvasGo.transform));
            UiKit.Stretch(p.root);
            p.backdrop = UiKit.MakeStretchedImage(p.root, LoadingScreenUI.BackdropName, null, UiKit.Bg, true);

            p.panel = UiKit.RectOf(UiKit.NewUiObject(LoadingScreenUI.PanelName, p.root));
            UiKit.Place(p.panel, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, LoadingScreenUI.PanelWidth, LoadingScreenUI.PanelHeight);
            p.panelImage = p.panel.gameObject.AddComponent<Image>();
            UiKit.Style(p.panelImage, UiKit.Round16(), UiKit.PanelOpaque);
            p.outline = UiKit.MakeStretchedImage(p.panel, LoadingScreenUI.OutlineName, UiKit.Outline16(), UiKit.Amber);
            UiKit.EnsureMask(p.panel);

            p.dusk = UiKit.MakeSizedImage(p.panel, LoadingScreenUI.DuskName, UiKit.ShadeV(),
                new Color(1f, 0xD2 / 255f, 0x7A / 255f, 0.14f), 0.5f, 1f, 0.5f, 1f, 0f, -24f, 820f, 150f);

            p.title = UiKit.MakeText(p.panel, LoadingScreenUI.TitleName, "", 34, UiKit.Cream, true,
                TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 90f, 820f, 44f);
            p.sub = UiKit.MakeText(p.panel, LoadingScreenUI.SubName, LoadingScreenFormat.Sub, 20, UiKit.Muted, false,
                TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 44f, 820f, 28f);

            p.track = UiKit.MakeSizedImage(p.panel, LoadingScreenUI.TrackName, UiKit.Round8(), UiKit.Line,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, -30f, LoadingScreenUI.BarWidth, LoadingScreenUI.BarHeight);
            RectTransform fillRt = UiKit.RectOf(UiKit.NewUiObject(LoadingScreenUI.FillName, p.track.transform));
            UiKit.Place(fillRt, 0f, 0.5f, 0f, 0.5f, 0f, 0f, 0f, LoadingScreenUI.BarHeight);
            p.fill = fillRt.gameObject.AddComponent<Image>();
            UiKit.Style(p.fill, UiKit.Round8(), UiKit.Amber);

            p.progressText = UiKit.MakeText(p.panel, LoadingScreenUI.ProgressName, LoadingScreenFormat.ProgressText(0f), 18, UiKit.Muted, false,
                TextAnchor.MiddleLeft, 0.5f, 0.5f, 0.5f, 0.5f, 0f, -60f, LoadingScreenUI.BarWidth, 24f);
            p.tip = UiKit.MakeText(p.panel, LoadingScreenUI.TipName, "", 18, UiKit.Cream, false,
                TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, -116f, 820f, 52f, true);
            p.hint = UiKit.MakeText(p.panel, LoadingScreenUI.HintName, LoadingScreenFormat.Hint, 17, UiKit.Muted, false,
                TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, -176f, 820f, 26f);

            p.root.gameObject.SetActive(false);
            return p;
        }

        public void SetVisible(bool on)
        {
            if (root != null && root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
        }

        public void SetCity(string titleText)
        {
            if (title != null) title.text = titleText ?? "";
        }

        public void SetTip(string tipText)
        {
            if (tip != null) tip.text = tipText ?? "";
        }

        public void SetProgress(float progress01)
        {
            _progress = LoadingScreenFormat.Clamp01(progress01);
            if (fill != null)
            {
                RectTransform rt = UiKit.RectOf(fill.gameObject);
                UiKit.Place(rt, 0f, 0.5f, 0f, 0.5f, 0f, 0f, LoadingScreenUI.BarWidth * _progress, LoadingScreenUI.BarHeight);
            }
            if (progressText != null) progressText.text = LoadingScreenFormat.ProgressText(_progress);
        }
    }
}
