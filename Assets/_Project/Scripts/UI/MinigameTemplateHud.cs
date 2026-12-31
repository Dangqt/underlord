using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core.Minigames;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// One runtime HUD presenter for all four minigame templates (T-068): TimingBar, HoldFill,
    /// ClickSort and SpotTheTell. Built entirely in code at runtime (legacy uGUI Text / Image /
    /// Button only, no TMP, no prefab nodes, no inspector wiring) and spawned automatically by
    /// Install() ([RuntimeInitializeOnLoadMethod(AfterSceneLoad)]).
    ///
    /// Bridge with Rocco's Underlord.Gameplay.MinigameDirector (the only Gameplay contact):
    ///   - OnEnable subscribes MinigameDirector.Started (-> Present(game)) and .Finished.
    ///   - Present(game) finds the ScreenSpaceOverlay Canvas (retried for up to 2 s in Update;
    ///     if there is still none it logs one warning and cancels the game), then builds the panel
    ///     "DEF_Panel" as the canvas's LAST child (draws above the whole HUD).
    ///   - Update() forwards input (legacy Input inside `#if ENABLE_LEGACY_INPUT_MANAGER`), calls
    ///     game.Tick(Time.unscaledDeltaTime) while the game runs, renders the snapshot, and once
    ///     game.IsFinished shows the 0.8 s result banner, then calls
    ///     MinigameDirector.SubmitResult(game.Result) and hides the panel.
    ///   - Submit / Cancel protocol chosen here: the PRESENTER makes the engine calls and only
    ///     ever calls MinigameDirector.SubmitResult(result) — it never calls the Director's own Cancel helper (Rocco's ESC path).
    ///     Escape (or CancelActive(), or a missing canvas, or OnDisable while presenting) does
    ///     game.Cancel() then SubmitResult(game.Result) (the cancelled result) and hides the panel
    ///     with no banner. A Finished raised by someone else (e.g. MinigameDirector.Cancel()) just
    ///     drops the panel without submitting a second time.
    ///   - Input: Space / Mouse0 press + release -> PrimaryPress() / PrimaryRelease() for TimingBar
    ///     and HoldFill only (ClickSort.PrimaryPress picks the lit slot and SpotTheTell.PrimaryPress
    ///     approves — forwarding mouse clicks there would decide twice). ClickSort: keys 1..6 or a
    ///     slot button -> Select(i) (only i < ItemCount). SpotTheTell: A / LeftArrow -> Select(0),
    ///     D / RightArrow -> Select(1), and the [A] APPROVE / [D] FLAG buttons. Escape -> cancel.
    ///   - One presentation at a time: a Started / Present while already presenting is ignored.
    ///
    /// Pause-free: no timeScale change, no GameManager / WorldState access or writes. The engine
    /// is ticked only once the panel exists. Tick is never called after game.IsFinished. Keys are
    /// ignored while finished. Destroyed panel objects are cleaned up in HidePresentation /
    /// OnDestroy.
    ///
    /// Compile/run not yet verified in PlayMode by this author.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MinigameTemplateHud : MonoBehaviour
    {
        /// <summary>Name of the auto-spawned scene object.</summary>
        public const string ObjectName = "MinigameTemplateHud";

        /// <summary>How long Present waits for a ScreenSpaceOverlay Canvas before logging + cancelling.</summary>
        public const float CanvasTimeoutSeconds = 2f;

        /// <summary>Panel geometry at the 1920 x 1080 reference (hud-spec section 19.4).</summary>
        public const float PanelWidth = 760f;
        public const float PanelHeight = 184f;
        public const float PanelBottomY = 170f;

        /// <summary>
        /// SpotTheTell tell-line hook: (def, snapshot.Tell) -> line shown on the card. Defaults to
        /// <see cref="DefaultTellLabel"/> ("Nothing unusual" / "Something's off… (tell N)") — a
        /// scheme can swap in its own tell names later without touching this presenter.
        /// </summary>
        public static Func<MinigameDef, int, string> TellLabel = DefaultTellLabel;

        // ---- palette (hud-spec section 19.4) ----
        private static readonly Color PanelColor = new Color(0.03922f, 0.04314f, 0.06275f, 0.86f);   // #0A0B10 a 0.86
        private static readonly Color ResultColor = new Color(0.03922f, 0.04314f, 0.06275f, 0.94f);  // #0A0B10 a 0.94
        private static readonly Color TrackColor = new Color(0.16471f, 0.14118f, 0.12549f, 0.92f);   // #2A2420 a 0.92
        private static readonly Color CardColor = new Color(0.07843f, 0.06667f, 0.05882f, 0.92f);    // #14110F a 0.92
        private static readonly Color Ink = new Color(0.03922f, 0.04314f, 0.06275f, 1f);             // #0A0B10
        private static readonly Color Cream = new Color(0.94510f, 0.92549f, 0.87843f, 1f);           // #F1ECE0
        private static readonly Color Amber = new Color(0.94902f, 0.72157f, 0.29412f, 1f);           // #F2B84B
        private static readonly Color Muted = new Color(0.74510f, 0.78431f, 0.84706f, 1f);           // #BEC8D8
        private static readonly Color Green = new Color(0.29804f, 0.76471f, 0.54118f, 1f);           // #4CC38A
        private static readonly Color Warn = new Color(0.87843f, 0.28235f, 0.24314f, 1f);            // #E0483E
        private static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.85f);

        // ---- anchors ----
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Vector2 TopCentre = new Vector2(0.5f, 1f);
        private static readonly Vector2 TopRight = new Vector2(1f, 1f);
        private static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);

        // ---- statics (reset by ResetStaticsForTests) ----
        private static MinigameTemplateHud s_installed;
        private static bool s_sceneHooked;
        private static Font s_font;
        private static bool s_warnedNoFont;

        // ---- presentation state ----
        private IMinigame _game;
        private MinigameTemplate _template;
        private float _durationSeconds;
        private float _canvasWait;
        private float _flashRemaining;
        private float _resultRemaining;
        private int _lastRound = -1;
        private int _activeSlot = -2;
        private int _slotsBuiltCount = -1;
        private bool _resultMode;
        private bool _overflowShown;
        private bool _submitting;
        private bool _warnedNoCanvas;

        // ---- node references (cleared by HidePresentation) ----
        private RectTransform _panel;
        private RectTransform _slotsRt;
        private RectTransform _trackRt;
        private RectTransform _bandRt;
        private RectTransform _bandOutlineRt;
        private Image _trackImage;
        private Image _bandImage;
        private Image _bandOutlineImage;
        private RectTransform _fillRt;
        private RectTransform _needleRt;
        private RectTransform _timerFillRt;
        private RectTransform _cardRt;
        private RectTransform _resultRoot;
        private Text _titleText;
        private Text _roundText;
        private Text _verbText;
        private Text _timerText;
        private Text _flashText;
        private Text _itemText;
        private Text _tellText;
        private Text _resultHeadline;
        private Text _resultQuality;
        private Button _approveButton;
        private Button _flagButton;
        private readonly List<RectTransform> _slotRoots = new List<RectTransform>();
        private readonly List<Image> _slotImages = new List<Image>();
        private readonly List<Text> _slotLabels = new List<Text>();

        /// <summary>True while a game is owned by this presenter (from Present until finish+submit, cancel or drop).</summary>
        public bool IsPresenting { get; private set; }

        /// <summary>The game currently presented (null when not presenting).</summary>
        public IMinigame ActiveGame { get { return _game; } }

        /// <summary>Root panel "DEF_Panel" built under the overlay canvas (null until built / after hide).</summary>
        public RectTransform Panel { get { return _panel; } }

        // ------------------------------------------------------------------ statics

        /// <summary>
        /// Auto-spawn hook (AfterSceneLoad) and manual entry: creates "MinigameTemplateHud" with
        /// this component when playing and none exists yet. Skipped when Application.isPlaying is false
        /// (EditMode tests add the component themselves).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Install()
        {
            if (!Application.isPlaying) return;
            if (!s_sceneHooked)
            {
                s_sceneHooked = true;
                SceneManager.sceneLoaded -= OnSceneLoaded;
                SceneManager.sceneLoaded += OnSceneLoaded;
            }
            if (s_installed != null) return;
            MinigameTemplateHud existing = null;
            try { existing = FindAnyObjectByType<MinigameTemplateHud>(FindObjectsInactive.Exclude); } catch (Exception) { existing = null; }
            if (existing != null)
            {
                s_installed = existing;
                if (existing.transform.parent == null)
                {
                    try { DontDestroyOnLoad(existing.gameObject); } catch (Exception) { }
                }
                return;
            }
            GameObject go = new GameObject(ObjectName);
            try { DontDestroyOnLoad(go); } catch (Exception) { }
            s_installed = go.AddComponent<MinigameTemplateHud>();
            UIScreenStack.RequestBuiltInsRefresh();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!Application.isPlaying) return;
            if (s_installed == null)
            {
                Install();
                return;
            }
            // If a minigame was somehow open when the scene unloaded, its panel's Canvas was destroyed;
            // cancel cleanly so MinigameDirector is never left stuck active across scene loads.
            if (s_installed.IsPresenting && s_installed._panel == null)
            {
                s_installed.CancelActive();
            }
        }

        /// <summary>Test seam: restores the TellLabel hook + font cache and removes the Install()-spawned object.</summary>
        public static void ResetStaticsForTests()
        {
            TellLabel = DefaultTellLabel;
            s_font = null;
            s_warnedNoFont = false;
            if (s_sceneHooked)
            {
                s_sceneHooked = false;
                SceneManager.sceneLoaded -= OnSceneLoaded;
            }
            if (s_installed != null)
            {
                MinigameTemplateHud hud = s_installed;
                s_installed = null;
                hud.HidePresentation();
                GameObject go = hud.gameObject;
                if (go != null)
                {
                    if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
                }
            }
        }

        /// <summary>Default Tell line hook: "Nothing unusual" / "Something's off… (tell N)".</summary>
        public static string DefaultTellLabel(MinigameDef def, int tell)
        {
            return MinigameTemplateFormat.TellText(tell);
        }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            MinigameDirector.Started -= HandleDirectorStarted;
            MinigameDirector.Finished -= HandleDirectorFinished;
            MinigameDirector.Started += HandleDirectorStarted;
            MinigameDirector.Finished += HandleDirectorFinished;
            AccessibilityState.Changed += ApplySweetSpotPalette;
            ApplySweetSpotPalette();
        }

        private void OnDisable()
        {
            AccessibilityState.Changed -= ApplySweetSpotPalette;
            MinigameDirector.Started -= HandleDirectorStarted;
            MinigameDirector.Finished -= HandleDirectorFinished;
            if (IsPresenting) CancelActive();
            else HidePresentation();
        }

        private void OnDestroy()
        {
            AccessibilityState.Changed -= ApplySweetSpotPalette;
            MinigameDirector.Started -= HandleDirectorStarted;
            MinigameDirector.Finished -= HandleDirectorFinished;
            HidePresentation();
        }

        /// <summary>
        /// Access tab (Phase 4): colours the timing-bar track and sweet-spot band from
        /// SweetSpotPalette.For(AccessibilityState.SweetSpotMode) — band = Sweet, track = Track, plus a
        /// black outline band (DEF_BandOutline) when the palette has one (High contrast: white on black).
        /// Called when the track is built (BuildTrack), on OnEnable and on AccessibilityState.Changed.
        /// </summary>
        private void ApplySweetSpotPalette()
        {
            SweetSpotColors p = SweetSpotPalette.For(AccessibilityState.SweetSpotMode);
            if (_trackImage != null) _trackImage.color = new Color(p.TrackR, p.TrackG, p.TrackB, p.TrackA);
            if (_bandImage != null) _bandImage.color = new Color(p.SweetR, p.SweetG, p.SweetB, p.SweetA);
            if (_bandOutlineImage != null)
            {
                _bandOutlineImage.color = new Color(p.EdgeR, p.EdgeG, p.EdgeB, p.EdgeA);
                bool show = p.HasOutline && _bandOutlineRt != null;
                if (_bandOutlineImage.gameObject.activeSelf != show) _bandOutlineImage.gameObject.SetActive(show);
            }
        }

        private void Update()
        {
            if (!IsPresenting || _game == null) return;
            float dt = SafeDelta(Time.unscaledDeltaTime);

            if (_panel == null)
            {
                TryBuildPanel();
                if (_panel == null)
                {
                    _canvasWait -= dt;
                    if (_canvasWait <= 0f) HandleCanvasTimeout();
                    return;
                }
            }

            if (_resultMode)
            {
                _resultRemaining -= dt;
                if (_resultRemaining <= 0f)
                {
                    _resultRemaining = 0f;
                    CompletePresentation();
                }
                return;
            }

            IMinigame game = _game;
            if (game.IsFinished)
            {
                HandleEngineFinished(game);
                return;
            }
#if ENABLE_LEGACY_INPUT_MANAGER
            HandleInput(game);
            if (!IsPresenting || _game == null) return; // Escape cancelled the game
            if (game.IsFinished)
            {
                HandleEngineFinished(game);
                return;
            }
#endif
            if (game.IsRunning) game.Tick(dt);
            if (game.IsFinished)
            {
                HandleEngineFinished(game);
                return;
            }
            RenderFrame(game.Snapshot, dt);
        }

        // ------------------------------------------------------------------ director events

        private void HandleDirectorStarted(IMinigame game)
        {
            Present(game);
        }

        private void HandleDirectorFinished(MinigameResult result)
        {
            // Our own SubmitResult call lands here too: ignore it. A Finished raised by anyone
            // else (e.g. MinigameDirector.Cancel()) means the game is gone: drop the panel,
            // do NOT submit a second result.
            if (_submitting) return;
            if (!IsPresenting) return;
            HidePresentation();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Starts presenting <paramref name="game"/> (the Started handler calls this). Ignored
        /// when a presentation is already active (one at a time, idempotent) or game is null.
        /// Finds/builds the panel immediately when an overlay canvas exists; otherwise Update
        /// retries for up to CanvasTimeoutSeconds, then warns once and cancels the game.
        /// </summary>
        public void Present(IMinigame game)
        {
            if (game == null) return;
            if (IsPresenting) return;

            _game = game;
            IsPresenting = true;
            _resultMode = false;
            _resultRemaining = 0f;
            _flashRemaining = 0f;
            _lastRound = -1;
            _overflowShown = false;
            _slotsBuiltCount = -1;
            _activeSlot = -2;
            MinigameDef def = game.Def;
            _template = def != null ? def.Template : MinigameTemplate.TimingBar;
            _durationSeconds = def != null ? def.DurationSeconds : 0f;
            _canvasWait = CanvasTimeoutSeconds;

            TryBuildPanel();
        }

        /// <summary>
        /// Cancels the presented game: engine.Cancel() (when not already finished), then
        /// MinigameDirector.SubmitResult(engine.Result) with the cancelled result, then hides the
        /// panel (no result banner). Safe when nothing is presented (just makes sure the panel is gone).
        /// </summary>
        public void CancelActive()
        {
            IMinigame game = _game;
            if (!IsPresenting || game == null)
            {
                HidePresentation();
                return;
            }
            if (!game.IsFinished) game.Cancel();
            MinigameResult result = game.Result;
            HidePresentation();
            SubmitResultSafe(result);
        }

        // ------------------------------------------------------------------ canvas + build

        private void TryBuildPanel()
        {
            if (!IsPresenting || _game == null || _panel != null) return;
            Canvas canvas = FindOverlayCanvas();
            if (canvas == null) return;
            BuildPanel(canvas, _game);
        }

        private static Canvas FindOverlayCanvas()
        {
            Canvas[] canvases = null;
            // T-078: supported UnityEngine.Object lookups only — the legacy find-first and sort-mode
            // overloads are [Obsolete] in Unity 6000.7.1f1 (CS0618); find-any +
            // FindObjectsByType(FindObjectsInactive) are the non-obsolete forms.
            try { canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude); }
            catch (Exception) { canvases = null; }
            if (canvases != null)
            {
                // Prefer the active HUD_Canvas root overlay so DEF_Panel always draws on top of the
                // HUD and inherits its GraphicRaycaster for ClickSort / SpotTheTell buttons.
                for (int i = 0; i < canvases.Length; i++)
                {
                    Canvas c = canvases[i];
                    if (c != null && c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay && c.isRootCanvas
                        && string.Equals(c.name, "HUD_Canvas", StringComparison.OrdinalIgnoreCase))
                        return c;
                }
                Canvas best = null;
                for (int i = 0; i < canvases.Length; i++)
                {
                    Canvas c = canvases[i];
                    if (c != null && c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay && c.isRootCanvas)
                    {
                        if (best == null || c.sortingOrder >= best.sortingOrder) best = c;
                    }
                }
                if (best != null) return best;
                for (int i = 0; i < canvases.Length; i++)
                {
                    Canvas c = canvases[i];
                    if (c != null && c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay) return c;
                }
            }
            Canvas single = null;
            try { single = FindAnyObjectByType<Canvas>(FindObjectsInactive.Exclude); } catch (Exception) { single = null; }
            if (single != null && single.renderMode == RenderMode.ScreenSpaceOverlay) return single;
            return null;
        }

        private void HandleCanvasTimeout()
        {
            if (!_warnedNoCanvas)
            {
                _warnedNoCanvas = true;
                string id = _game != null && _game.Def != null && !string.IsNullOrEmpty(_game.Def.Id) ? _game.Def.Id : "?";
                Debug.LogWarning("MinigameTemplateHud: no ScreenSpaceOverlay Canvas found within "
                    + CanvasTimeoutSeconds.ToString("0.#", CultureInfo.InvariantCulture)
                    + " s; cancelling minigame '" + id + "'.");
            }
            CancelActive();
        }

        private void BuildPanel(Canvas canvas, IMinigame game)
        {
            MinigameDef def = game.Def;
            MinigameTemplate template = def != null ? def.Template : _template;
            _template = template;
            string displayName = def != null && !string.IsNullOrEmpty(def.DisplayName)
                ? def.DisplayName
                : (def != null && !string.IsNullOrEmpty(def.Id) ? def.Id : "MINIGAME");
            string verb = def != null ? def.Verb : "";

            // Panel: bottom-centre, 760 x 184 at (0, 170), LAST child of the canvas so it draws over the HUD.
            RectTransform panel = NewRect("DEF_Panel", canvas.transform);
            panel.SetAsLastSibling();
            panel.anchorMin = new Vector2(0.5f, 0f);
            panel.anchorMax = new Vector2(0.5f, 0f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.anchoredPosition = new Vector2(0f, PanelBottomY);
            panel.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            Image panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.sprite = null;
            panelImage.color = PanelColor;
            panelImage.raycastTarget = false;
            _panel = panel;
            UiKit.EnsureMask(panel.gameObject); // DEF_Panel clips template texts to the panel rect

            // ---- header ----
            _titleText = NewText("DEF_Title", panel, 26, FontStyle.Bold, Cream, TextAnchor.MiddleLeft, true, true);
            Place(_titleText.rectTransform, TopLeft, TopLeft, new Vector2(18f, -8f), new Vector2(430f, 34f));
            SetText(_titleText, displayName);

            _roundText = NewText("DEF_Round", panel, 18, FontStyle.Normal, Muted, TextAnchor.MiddleRight, true, true);
            Place(_roundText.rectTransform, TopRight, TopRight, new Vector2(-18f, -10f), new Vector2(200f, 28f));

            _verbText = NewText("DEF_Verb", panel, 18, FontStyle.Normal, Amber, TextAnchor.MiddleLeft, true, true);
            Place(_verbText.rectTransform, TopLeft, TopLeft, new Vector2(18f, -42f), new Vector2(580f, 24f));
            SetText(_verbText, MinigameTemplateFormat.VerbLine(template, verb));

            _timerText = NewText("DEF_Timer", panel, 18, FontStyle.Normal, Cream, TextAnchor.MiddleRight, true, true);
            Place(_timerText.rectTransform, TopRight, TopRight, new Vector2(-18f, -38f), new Vector2(130f, 22f));

            Image timerTrack = NewImage("DEF_TimerTrack", panel, new Color(0f, 0f, 0f, 0.55f), false);
            RectTransform tt = timerTrack.rectTransform;
            tt.anchorMin = new Vector2(0f, 0f);
            tt.anchorMax = new Vector2(1f, 0f);
            tt.pivot = new Vector2(0.5f, 0.5f);
            tt.offsetMin = new Vector2(18f, 8f);
            tt.offsetMax = new Vector2(-18f, 12f);
            Image timerFill = NewImage("DEF_TimerFill", timerTrack.rectTransform, Amber, false);
            _timerFillRt = timerFill.rectTransform;
            SetTimerFill(1f);

            // ---- template strip ----
            switch (template)
            {
                case MinigameTemplate.HoldFill:
                    BuildTrack(panel, true, false);
                    break;
                case MinigameTemplate.TimingBar:
                    BuildTrack(panel, false, true);
                    break;
                case MinigameTemplate.ClickSort:
                    BuildClickSort(panel);
                    break;
                default:
                    BuildSpotTheTell(panel);
                    break;
            }

            // ---- result banner overlay (last sibling inside the panel, hidden until finished) ----
            Image result = NewImage("DEF_Result", panel, ResultColor, false);
            _resultRoot = result.rectTransform;
            Stretch(_resultRoot, 0f, 0f, 0f, 0f);
            _resultHeadline = NewText("DEF_Result_Headline", _resultRoot, 44, FontStyle.Bold, Cream, TextAnchor.MiddleCenter, false, true);
            Place(_resultHeadline.rectTransform, TopCentre, TopCentre, new Vector2(0f, -28f), new Vector2(700f, 60f));
            _resultQuality = NewText("DEF_Result_Quality", _resultRoot, 22, FontStyle.Normal, Muted, TextAnchor.MiddleCenter, false, true);
            Place(_resultQuality.rectTransform, TopCentre, TopCentre, new Vector2(0f, -96f), new Vector2(700f, 34f));
            SetActiveSafe(_resultRoot.gameObject, false);

            // initial frame: no round flash at build (the engine's current Round is the baseline)
            MinigameSnapshot snap = game.Snapshot;
            _lastRound = snap.Round;
            RenderFrame(snap, 0f);
        }

        private void BuildTrack(RectTransform panel, bool withFill, bool withNeedle)
        {
            Image track = NewImage("DEF_Track", panel, TrackColor, false);
            _trackRt = track.rectTransform;
            _trackImage = track;
            Place(_trackRt, TopCentre, TopCentre, new Vector2(0f, -72f), new Vector2(640f, 26f));

            if (withFill)
            {
                // HoldFill: fill first, band second (the green band draws over the amber fill).
                Image fill = NewImage("DEF_Fill", _trackRt, WithAlpha(Amber, 0.55f), false);
                _fillRt = fill.rectTransform;
                SetHorizontal(_fillRt, 0f);
            }

            Image bandOutline = NewImage("DEF_BandOutline", _trackRt, Color.clear, false);
            _bandOutlineRt = bandOutline.rectTransform;
            _bandOutlineImage = bandOutline;

            Image band = NewImage("DEF_Band", _trackRt, WithAlpha(Green, 0.65f), false);
            _bandRt = band.rectTransform;
            _bandImage = band;

            if (withNeedle)
            {
                Image needle = NewImage("DEF_Needle", _trackRt, Amber, false);
                _needleRt = needle.rectTransform;
                SetNeedle(0f);
            }

            _flashText = NewText("DEF_Flash", panel, 24, FontStyle.Bold, Cream, TextAnchor.MiddleCenter, true, true);
            Place(_flashText.rectTransform, TopCentre, TopCentre, new Vector2(0f, -108f), new Vector2(480f, 36f));
            ApplySweetSpotPalette();
        }

        private void BuildClickSort(RectTransform panel)
        {
            RectTransform slots = NewRect("DEF_Slots", panel);
            _slotsRt = slots;
            slots.anchorMin = new Vector2(0f, 1f);
            slots.anchorMax = new Vector2(1f, 1f);
            slots.pivot = new Vector2(0.5f, 1f);
            slots.anchoredPosition = new Vector2(0f, -64f);
            slots.sizeDelta = new Vector2(0f, MinigameTemplateFormat.SlotSize);

            _flashText = NewText("DEF_Flash", panel, 22, FontStyle.Bold, Cream, TextAnchor.MiddleCenter, true, true);
            Place(_flashText.rectTransform, TopCentre, TopCentre, new Vector2(0f, -144f), new Vector2(480f, 26f));
        }

        private void BuildSpotTheTell(RectTransform panel)
        {
            Image card = NewImage("DEF_Card", panel, CardColor, false);
            _cardRt = card.rectTransform;
            Place(_cardRt, TopCentre, TopCentre, new Vector2(0f, -68f), new Vector2(664f, 40f));

            _itemText = NewText("DEF_Item", _cardRt, 20, FontStyle.Bold, Cream, TextAnchor.MiddleLeft, true, true);
            Place(_itemText.rectTransform, TopLeft, TopLeft, new Vector2(14f, -4f), new Vector2(220f, 32f));

            _tellText = NewText("DEF_Tell", _cardRt, 22, FontStyle.Bold, Cream, TextAnchor.MiddleLeft, true, true);
            Place(_tellText.rectTransform, TopLeft, TopLeft, new Vector2(240f, -4f), new Vector2(410f, 32f));

            Image approve = NewImage("DEF_Approve", panel, Amber, true);
            _approveButton = approve.gameObject.AddComponent<Button>();
            _approveButton.onClick.AddListener(OnApproveClicked);
            Place(approve.rectTransform, TopCentre, TopCentre, new Vector2(-146f, -116f), new Vector2(280f, 48f));
            Text approveLabel = NewText("DEF_Approve_Label", approve.rectTransform, 24, FontStyle.Bold, Ink, TextAnchor.MiddleCenter, false, false);
            Stretch(approveLabel.rectTransform, 0f, 0f, 0f, 0f);
            SetText(approveLabel, MinigameTemplateFormat.ApproveLabel);

            Image flag = NewImage("DEF_Flag", panel, TrackColor, true);
            _flagButton = flag.gameObject.AddComponent<Button>();
            _flagButton.onClick.AddListener(OnFlagClicked);
            Place(flag.rectTransform, TopCentre, TopCentre, new Vector2(146f, -116f), new Vector2(280f, 48f));
            Text flagLabel = NewText("DEF_Flag_Label", flag.rectTransform, 24, FontStyle.Bold, Cream, TextAnchor.MiddleCenter, false, true);
            Stretch(flagLabel.rectTransform, 0f, 0f, 0f, 0f);
            SetText(flagLabel, MinigameTemplateFormat.FlagLabel);
        }

        // ------------------------------------------------------------------ input (legacy Input Manager; Active Input Handling = Both)

#if ENABLE_LEGACY_INPUT_MANAGER
        private void HandleInput(IMinigame game)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CancelActive();
                return;
            }

            MinigameTemplate template = game.Def != null ? game.Def.Template : _template;

            // Space / Mouse0 are primary press/release for the tap + hold templates only.
            // ClickSort.PrimaryPress picks the lit slot and SpotTheTell.PrimaryPress approves, so
            // forwarding Mouse0 there would decide a round before a slot / Flag button click and
            // Space would auto-pick: those two templates are driven by Select alone.
            if (template == MinigameTemplate.TimingBar || template == MinigameTemplate.HoldFill)
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0)) game.PrimaryPress();
                if (Input.GetKeyUp(KeyCode.Space) || Input.GetMouseButtonUp(0)) game.PrimaryRelease();
            }

            if (template == MinigameTemplate.ClickSort)
            {
                int itemCount = game.Snapshot.ItemCount;
                for (int i = 0; i < MinigameTemplateFormat.MaxKeySlots; i++)
                {
                    if (itemCount > i && i < MinigameTemplateFormat.MaxSlots
                        && (Input.GetKeyDown(NumberKey(i)) || Input.GetKeyDown(KeypadKey(i))))
                    {
                        game.Select(i);
                    }
                }
            }
            else if (template == MinigameTemplate.SpotTheTell)
            {
                if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) game.Select(0);
                if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) game.Select(1);
            }
        }

        private static KeyCode NumberKey(int index0)
        {
            switch (index0)
            {
                case 0: return KeyCode.Alpha1;
                case 1: return KeyCode.Alpha2;
                case 2: return KeyCode.Alpha3;
                case 3: return KeyCode.Alpha4;
                case 4: return KeyCode.Alpha5;
                default: return KeyCode.Alpha6;
            }
        }

        private static KeyCode KeypadKey(int index0)
        {
            switch (index0)
            {
                case 0: return KeyCode.Keypad1;
                case 1: return KeyCode.Keypad2;
                case 2: return KeyCode.Keypad3;
                case 3: return KeyCode.Keypad4;
                case 4: return KeyCode.Keypad5;
                default: return KeyCode.Keypad6;
            }
        }
#endif

        private void OnApproveClicked()
        {
            SelectChoice(0);
        }

        private void OnFlagClicked()
        {
            SelectChoice(1);
        }

        private void SelectChoice(int choice)
        {
            if (!IsPresenting || _game == null || _game.IsFinished) return;
            _game.Select(choice);
        }

        private void SelectSlot(int index)
        {
            if (!IsPresenting || _game == null || _game.IsFinished) return;
            if (index < 0 || index >= _game.Snapshot.ItemCount) return;
            _game.Select(index);
        }

        // ------------------------------------------------------------------ rendering

        private void RenderFrame(MinigameSnapshot snap, float dt)
        {
            SetText(_roundText, MinigameTemplateFormat.RoundLine(snap.Round, snap.Rounds));
            SetText(_timerText, MinigameTemplateFormat.TimeLine(snap.TimeRemaining));
            SetTimerFill(MinigameTemplateFormat.TimerFraction(snap.TimeRemaining, _durationSeconds));

            switch (_template)
            {
                case MinigameTemplate.TimingBar:
                    SetBand(MinigameTemplateFormat.BandLeft(snap.BandCenter, snap.BandHalfWidth), MinigameTemplateFormat.BandRight(snap.BandCenter, snap.BandHalfWidth));
                    SetNeedle(MinigameTemplateFormat.ProgressClamp(snap.Progress));
                    break;
                case MinigameTemplate.HoldFill:
                    SetHorizontal(_fillRt, MinigameTemplateFormat.ProgressClamp(snap.Progress));
                    SetBand(MinigameTemplateFormat.BandLeft(snap.BandCenter, snap.BandHalfWidth), MinigameTemplateFormat.BandRight(snap.BandCenter, snap.BandHalfWidth));
                    break;
                case MinigameTemplate.ClickSort:
                    EnsureSlots(MinigameTemplateFormat.SlotCount(snap.ItemCount));
                    ApplyActiveSlot(snap.ActiveIndex);
                    break;
                case MinigameTemplate.SpotTheTell:
                    SetText(_itemText, MinigameTemplateFormat.ItemLine(snap.ActiveIndex, snap.ItemCount));
                    ApplyTell(snap.Tell);
                    break;
            }

            UpdateFeedback(snap, dt);
        }

        private void ApplyTell(int tell)
        {
            if (_tellText == null) return;
            Func<MinigameDef, int, string> hook = TellLabel;
            string text = hook != null ? hook(_game != null ? _game.Def : null, tell) : MinigameTemplateFormat.TellText(tell);
            if (text == null) text = "";
            SetText(_tellText, text);
            int level = MinigameTemplateFormat.TellLevel(tell);
            _tellText.color = level <= 0 ? Green : (level == 1 ? Amber : Warn);
        }

        private void UpdateFeedback(MinigameSnapshot snap, float dt)
        {
            if (_flashText == null) return;

            // A round resolved when the engine's Round counter moves (not on the first frame).
            bool roundChanged = _lastRound >= 0 && snap.Round != _lastRound;
            if (roundChanged) _lastRound = snap.Round;
            else if (_lastRound < 0) _lastRound = snap.Round;

            // HoldFill: while the fill has passed the band's right edge the line reads OVERFLOW
            // (red) and holds there; leaving the overflow either resolves the round (release:
            // Round moved) or simply clears the word.
            bool over = _template == MinigameTemplate.HoldFill
                && MinigameTemplateFormat.IsOverfilled(snap.Progress, snap.BandCenter, snap.BandHalfWidth);
            if (over)
            {
                _overflowShown = true;
                _flashRemaining = 0f;
                SetFlash(MinigameTemplateFormat.OverflowLabel, Warn);
                return;
            }

            if (roundChanged)
            {
                _overflowShown = false;
                OnRoundResolved(snap.LastRoundQuality);
            }
            else if (_overflowShown)
            {
                _overflowShown = false;
                _flashRemaining = 0f;
                ClearFlash();
                return;
            }

            if (_flashRemaining > 0f)
            {
                _flashRemaining -= dt;
                if (_flashRemaining <= 0f)
                {
                    _flashRemaining = 0f;
                    ClearFlash();
                }
            }
        }

        private void OnRoundResolved(float quality)
        {
            string text = MinigameTemplateFormat.FeedbackText(_template, quality);
            if (text.Length == 0) return;
            SetFlash(text, ColourForLabel(text));
            _flashRemaining = MinigameTemplateFormat.FlashSeconds;
        }

        private void SetFlash(string text, Color color)
        {
            if (_flashText == null) return;
            if (_flashText.text != text) _flashText.text = text;
            _flashText.color = color;
        }

        private void ClearFlash()
        {
            if (_flashText == null) return;
            if (_flashText.text.Length > 0) _flashText.text = "";
        }

        private void EnsureSlots(int count)
        {
            if (_slotsRt == null) return;
            if (count < 0) count = 0;
            if (count == _slotsBuiltCount) return;

            for (int i = 0; i < _slotRoots.Count; i++)
            {
                RectTransform root = _slotRoots[i];
                if (root == null) continue;
                GameObject go = root.gameObject;
                if (go == null) continue;
                SetActiveSafe(go, false);
                if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
            }
            _slotRoots.Clear();
            _slotImages.Clear();
            _slotLabels.Clear();
            _slotsBuiltCount = count;
            _activeSlot = -2;

            float total = count * MinigameTemplateFormat.SlotSize + (count > 0 ? count - 1 : 0) * MinigameTemplateFormat.SlotGap;
            float step = MinigameTemplateFormat.SlotSize + MinigameTemplateFormat.SlotGap;
            for (int i = 0; i < count; i++)
            {
                Image image = NewImage("DEF_Slot_" + (i + 1), _slotsRt, TrackColor, true);
                RectTransform rt = image.rectTransform;
                float x = -total * 0.5f + MinigameTemplateFormat.SlotSize * 0.5f + i * step;
                Place(rt, Centre, Centre, new Vector2(x, 0f), new Vector2(MinigameTemplateFormat.SlotSize, MinigameTemplateFormat.SlotSize));
                Button button = image.gameObject.AddComponent<Button>();
                int index = i;
                button.onClick.AddListener(delegate { SelectSlot(index); });
                Text label = NewText("DEF_Slot_" + (i + 1) + "_Label", rt, 28, FontStyle.Bold, Cream, TextAnchor.MiddleCenter, false, false);
                Stretch(label.rectTransform, 0f, 0f, 0f, 0f);
                SetText(label, MinigameTemplateFormat.SlotLabel(i));

                _slotRoots.Add(rt);
                _slotImages.Add(image);
                _slotLabels.Add(label);
            }
        }

        private void ApplyActiveSlot(int activeIndex)
        {
            int count = _slotImages.Count;
            if (count == 0) return;
            int active = activeIndex < 0 || activeIndex >= count ? -1 : activeIndex;
            if (active != _activeSlot)
            {
                _activeSlot = active;
                for (int i = 0; i < count; i++)
                {
                    bool on = i == active;
                    if (_slotImages[i] != null) _slotImages[i].color = on ? Amber : TrackColor;
                    if (_slotLabels[i] != null) _slotLabels[i].color = on ? Ink : Cream;
                }
            }
            if (active >= 0 && _slotImages[active] != null)
            {
                Color pulse = Amber;
                pulse.a = 0.62f + 0.38f * MinigameTemplateFormat.Pulse01(Time.unscaledTime);
                _slotImages[active].color = pulse;
            }
        }

        private void SetTimerFill(float fraction)
        {
            if (_timerFillRt == null) return;
            float f = MinigameTemplateFormat.Clamp01(fraction);
            _timerFillRt.anchorMin = new Vector2(0f, 0f);
            _timerFillRt.anchorMax = new Vector2(f, 1f);
            _timerFillRt.offsetMin = Vector2.zero;
            _timerFillRt.offsetMax = Vector2.zero;
        }

        private static void SetHorizontal(RectTransform rt, float right)
        {
            if (rt == null) return;
            float r = MinigameTemplateFormat.Clamp01(right);
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(r, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private void SetBand(float left, float right)
        {
            if (_bandRt == null) return;
            float r = MinigameTemplateFormat.Clamp01(right);
            float l = MinigameTemplateFormat.Clamp01(left);
            if (l > r) l = r;
            _bandRt.anchorMin = new Vector2(l, 0f);
            _bandRt.anchorMax = new Vector2(r, 1f);
            _bandRt.offsetMin = Vector2.zero;
            _bandRt.offsetMax = Vector2.zero;
            if (_bandOutlineRt != null)
            {
                // Outline band (High contrast palette): the same span, 3 px proud of the sweet-spot band.
                _bandOutlineRt.anchorMin = new Vector2(l, 0f);
                _bandOutlineRt.anchorMax = new Vector2(r, 1f);
                _bandOutlineRt.offsetMin = new Vector2(-3f, -3f);
                _bandOutlineRt.offsetMax = new Vector2(3f, 3f);
            }
        }

        private void SetNeedle(float progress)
        {
            if (_needleRt == null) return;
            float p = MinigameTemplateFormat.ProgressClamp(progress);
            _needleRt.anchorMin = new Vector2(p, 0.5f);
            _needleRt.anchorMax = new Vector2(p, 0.5f);
            _needleRt.pivot = new Vector2(0.5f, 0.5f);
            _needleRt.anchoredPosition = new Vector2(0f, 0f);
            _needleRt.sizeDelta = new Vector2(8f, 40f);
        }

        private static Color ColourForLabel(string label)
        {
            if (label == MinigameTemplateFormat.MissLabel || label == MinigameTemplateFormat.OverflowLabel) return Warn;
            if (label == MinigameTemplateFormat.PerfectLabel || label == MinigameTemplateFormat.HitLabel) return Green;
            if (label == MinigameTemplateFormat.GreatLabel) return Amber;
            return Cream;
        }

        // ------------------------------------------------------------------ finish / cancel / hide

        private void HandleEngineFinished(IMinigame game)
        {
            MinigameResult result = game.Result;
            if (result.Cancelled)
            {
                CompletePresentation();
                return;
            }
            EnterResultMode(result);
        }

        private void EnterResultMode(MinigameResult result)
        {
            _resultMode = true;
            _resultRemaining = MinigameTemplateFormat.ResultBannerSeconds;
            _flashRemaining = 0f;
            ClearFlash();

            string headline = MinigameRules.QualityLabel(result.Quality);
            if (string.IsNullOrEmpty(headline)) headline = MinigameTemplateFormat.ResultFallbackHeadline;
            SetText(_resultHeadline, headline);
            if (_resultHeadline != null) _resultHeadline.color = ColourForLabel(headline);
            SetText(_resultQuality, MinigameTemplateFormat.QualityLine(result.Quality));
            SetActiveSafe(_resultRoot != null ? _resultRoot.gameObject : null, true);
        }

        /// <summary>Result banner finished: hide the panel, then submit the engine's result to the director.</summary>
        private void CompletePresentation()
        {
            IMinigame game = _game;
            if (game == null)
            {
                HidePresentation();
                return;
            }
            MinigameResult result = game.Result;
            HidePresentation();
            SubmitResultSafe(result);
        }

        private void SubmitResultSafe(MinigameResult result)
        {
            _submitting = true;
            try
            {
                MinigameDirector.SubmitResult(result);
            }
            finally
            {
                _submitting = false;
            }
        }

        private void HidePresentation()
        {
            if (_panel != null)
            {
                GameObject panelGo = _panel.gameObject;
                if (panelGo != null)
                {
                    SetActiveSafe(panelGo, false);
                    if (Application.isPlaying) Destroy(panelGo); else DestroyImmediate(panelGo);
                }
            }
            _panel = null;
            _slotsRt = null;
            _trackRt = null;
            _bandRt = null;
            _bandOutlineRt = null;
            _trackImage = null;
            _bandImage = null;
            _bandOutlineImage = null;
            _fillRt = null;
            _needleRt = null;
            _timerFillRt = null;
            _cardRt = null;
            _resultRoot = null;
            _titleText = null;
            _roundText = null;
            _verbText = null;
            _timerText = null;
            _flashText = null;
            _itemText = null;
            _tellText = null;
            _resultHeadline = null;
            _resultQuality = null;
            _approveButton = null;
            _flagButton = null;
            _slotRoots.Clear();
            _slotImages.Clear();
            _slotLabels.Clear();
            _slotsBuiltCount = -1;
            _activeSlot = -2;

            _game = null;
            IsPresenting = false;
            _resultMode = false;
            _resultRemaining = 0f;
            _flashRemaining = 0f;
            _lastRound = -1;
            _overflowShown = false;
        }

        // ------------------------------------------------------------------ node helpers

        private static RectTransform NewRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static Text NewText(string name, Transform parent, int fontSize, FontStyle style, Color color, TextAnchor alignment, bool overflowSingleLine, bool shadow)
        {
            RectTransform rt = NewRect(name, parent);
            Text text = rt.gameObject.AddComponent<Text>();
            Font font = ResolveFont();
            if (font != null) text.font = font;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = alignment;
            text.color = color;
            text.supportRichText = false;
            text.resizeTextForBestFit = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            text.text = "";
            if (shadow)
            {
                Shadow sh = rt.gameObject.AddComponent<Shadow>();
                sh.effectColor = ShadowColor;
                sh.effectDistance = new Vector2(0f, -2f);
            }
            return text;
        }

        private static Image NewImage(string name, Transform parent, Color color, bool raycastTarget)
        {
            RectTransform rt = NewRect(name, parent);
            Image image = rt.gameObject.AddComponent<Image>();
            image.sprite = null;
            image.color = color;
            image.raycastTarget = raycastTarget;
            return image;
        }

        private static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 anchoredPosition, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;
        }

        private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void SetText(Text text, string value)
        {
            if (text == null) return;
            if (value == null) value = "";
            if (text.text != value) text.text = value;
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private static float SafeDelta(float dt)
        {
            if (float.IsNaN(dt) || dt < 0f) return 0f;
            return dt;
        }

        private static Font ResolveFont()
        {
            if (s_font != null) return s_font;
            Font f = null;
            try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (Exception) { f = null; }
            if (f == null)
            {
                try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch (Exception) { f = null; }
            }
            if (f == null)
            {
                if (!s_warnedNoFont)
                {
                    s_warnedNoFont = true;
                    Debug.LogWarning("MinigameTemplateHud: no built-in legacy font found (LegacyRuntime.ttf / Arial.ttf); minigame text stays blank.");
                }
                return null;
            }
            s_font = f;
            return f;
        }
    }
}
