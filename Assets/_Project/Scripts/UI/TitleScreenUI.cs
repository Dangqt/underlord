using System;
using Underlord.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Title screen main menu (T-063 -> UI upgrade -> main-menu visual overhaul, 2026-12-30):
    /// full-screen overlay whose runtime stage ("TITLE_Stage", built in code under TITLE_Panel) is
    /// the "long way home" front door of docs/design/title-character-select-overhaul.md section 4:
    ///   - TITLE_BackdropRig live 3D camera over the City_Ashford dusk street + TITLE_BackdropFx
    ///     (letterbox, left readability gradient, vignette, dust motes); when the rig is
    ///     unavailable (not an Ashford scene) the existing TITLE_Background sprite stays behind,
    ///     or a dark #0A0B10 fill when it has no sprite;
    ///   - wordmark block top-left: TITLE_Wordmark_Title "UNDERLORD" (104 Bold cream),
    ///     TITLE_Wordmark_Rule (280 x 4 amber), TITLE_Wordmark_Kicker, TITLE_Wordmark_Sub
    ///     "THE RETURN", TITLE_Wordmark_Tagline (20 muted, wrapped, max 420 wide);
    ///   - resume card top-right (TITLE_Resume_Card, UiKit.PanelOpaque + Outline16 + amber left
    ///     strip): shown ONLY when a readable save exists (GameManager.Instance.Slots.LatestSlot /
    ///     InspectSlot) — LAST PLAYED / DAY N · LEVEL M / Character · Family / City · $ clean /
    ///     "▶ CONTINUE — Enter"; clicking the card runs the same Continue action as the row;
    ///   - five-row TEXT menu left (TITLE_Menu -> TITLE_Row_1..5, 52 px pitch, no pills):
    ///       0 CONTINUE  (disabled muted + "No saves yet." when no save exists)
    ///       1 NEW GAME  (existing character-select path: characterSelect.Open(), or Dismiss when unwired)
    ///       2 LOAD      (LoadHandler or muted "No saves yet." / "Load unavailable.")
    ///       3 SETTINGS  (SettingsHandler or muted "Settings unavailable.")
    ///       4 QUIT      (QuitGame: QuitHandler seam / Editor / Application.Quit())
    ///     idle 28 Bold cream/muted; selected = 46 px amber fill strip fading right + 6 px amber
    ///     bar + 3 px amber tick + 8 px slide + 32 Bold cream label + right chevron "›"; disabled
    ///     rows are muted 0.45 with a 15 px reason on the right. Every row is still a Button with
    ///     TitleRowHover (hover selects, click selects + confirms).
    ///   - footer above the bottom letterbox: TITLE_Footer_Rule hairline, TITLE_Hint (left),
    ///     TITLE_Credit (right); TITLE_Feedback sits under the menu (red / muted).
    ///   - transitions: TITLE_Stage CanvasGroup fades 0 -> 1 over 0.35 s unscaled with a 6 px
    ///     slide-in of the wordmark + menu (skipped under reduced motion, AccessibilityState.CameraBob).
    /// Legacy uGUI Text/Image/Button only, no TextMeshPro. Copy comes from TitleFormat.
    ///
    /// Show/hide: OnEnable hides the panel; Start shows it when showOnStart is true and panelRoot
    /// is assigned. Missing panelRoot: one warning at Start, panel hidden, nothing throws. The
    /// title never dismisses on any key or a background click: it is a menu. Legacy keys while
    /// shown (inside `#if ENABLE_LEGACY_INPUT_MANAGER`): W/S or Up/Down move (wrap), C opens
    /// credits, Enter / KeypadEnter / Space / E confirm, Esc quits. The prefab's legacy nodes
    /// (TITLE_Background / TITLE_Title / TITLE_Kicker / TITLE_Bar / TITLE_Caption / TITLE_Menu /
    /// TITLE_Start / TITLE_Quit / TITLE_Shade / TITLE_ShadeBottom + the serialized refs) are
    /// deactivated when the runtime stage is built; a 5-row prefab wired through WireMenu(menu)
    /// keeps its own rows (no stage rebuild).
    ///
    /// Hooks (static, same style as PauseMenuUI; UiHooksBinder wires them at runtime):
    ///   ContinueHandler : () => bool — loads the latest save (+ dismisses the title). Tried first;
    ///                     false falls through to the direct GameManager path.
    ///   LoadHandler     : () => SaveLoadUI.OpenLoad() != null
    ///   SettingsHandler : () => SettingsUI.Open() (resolved via Instance or FindFirstObjectByType)
    ///   CreditsHandler  : () => CreditsUI.OpenIfAvailable() != null ([C] while the title is top-most;
    ///                     fallback CreditsUI.OpenIfAvailable() when unwired)
    /// Direct Continue (no hook): GameManager.Instance.Slots.LatestSlot() -> gm.LoadGame(slot) ->
    /// Dismiss(); failure shows "Load failed — &lt;error&gt;" in red and stays on the title.
    ///
    /// The world keeps running behind the title (no pause / timeScale change). The screen is
    /// classified by UIScreenRules as LiveOverlay "title" (cursor free, timeScale 1.0).
    /// </summary>
    public sealed class TitleScreenUI : MonoBehaviour, IPointerClickHandler
    {
        // ------------------------------------------------------------------ runtime node names / layout

        public const string RuntimeStageName = "TITLE_Stage";
        public const string StageDimName = "TITLE_Stage_Dim";
        public const string WordmarkRootName = "TITLE_Wordmark";
        public const string WordmarkTitleName = "TITLE_Wordmark_Title";
        public const string WordmarkRuleName = "TITLE_Wordmark_Rule";
        public const string WordmarkKickerName = "TITLE_Wordmark_Kicker";
        public const string WordmarkSubName = "TITLE_Wordmark_Sub";
        public const string WordmarkTaglineName = "TITLE_Wordmark_Tagline";
        public const string ResumeCardName = "TITLE_Resume_Card";
        public const string ResumeOutlineName = "TITLE_Resume_Outline";
        public const string ResumeAccentName = "TITLE_Resume_Accent";
        public const string ResumeKickerName = "TITLE_Resume_Kicker";
        public const string ResumeDayLevelName = "TITLE_Resume_DayLevel";
        public const string ResumeCharacterName = "TITLE_Resume_Character";
        public const string ResumeWalletName = "TITLE_Resume_Wallet";
        public const string ResumeCtaName = "TITLE_Resume_Cta";
        public const string MenuNodeName = "TITLE_Menu";
        public const string FooterRuleName = "TITLE_Footer_Rule";
        public const string HintNodeName = "TITLE_Hint";
        public const string CreditNodeName = "TITLE_Credit";
        public const string BackgroundChildName = "TITLE_Background";
        public const string SelectedChevron = "›";

        public const float StageFadeSeconds = 0.35f;
        public const float StageSlidePixels = 6f;

        public const float WordmarkX = 96f;
        public const float WordmarkY = 84f;
        public const float WordmarkWidth = 960f;
        public const float WordmarkHeight = 296f;

        public const float ResumeRight = 96f;
        public const float ResumeTop = 112f;
        public const float ResumeWidth = 568f;
        public const float ResumeHeight = 188f;

        public const float RowX = 96f;
        public const float RowTop = 530f;
        public const float RowWidth = 504f;
        public const float RowHeight = 46f;
        public const float RowPitch = 52f;
        public const float RowIdleFontSize = 28f;
        public const float RowSelectedFontSize = 32f;
        public const float RowTextIdleX = 24f;
        public const float RowTextSelectedX = 32f;
        public const float RowBarWidth = 6f;
        public const float SelectedStripAlpha = 0.16f;
        public const float DisabledAlpha = 0.45f;
        public const float ShadeHPeakAlpha = 200f / 255f;

        [Header("Panel")]
        [Tooltip("TITLE_Panel (last child of HUD_Canvas). Hidden in OnEnable; shown in Start when showOnStart is true.")]
        [SerializeField] private GameObject panelRoot;

        [Header("Art and copy (optional; strings come from TitleFormat)")]
        [Tooltip("TITLE_Background. Key art sprite; with no sprite it is painted blankBackdropColor.")]
        [SerializeField] private Image background;
        [Tooltip("TITLE_Title (\"UNDERLORD\"). Legacy prefab node; deactivated when the runtime stage is built.")]
        [SerializeField] private Text titleText;
        [SerializeField] private Text kickerText;      // TITLE_Kicker
        [SerializeField] private Text taglineText;     // TITLE_Tagline
        [SerializeField] private Text hintText;        // TITLE_Hint (legacy prefab node)
        [SerializeField] private Text creditText;      // TITLE_Credit (legacy prefab node)

        [Header("Menu (optional 5-row wiring; runtime rows are built when fewer than 5 are bound)")]
        [Tooltip("TITLE_Menu root the runtime rows are parented under (points at the runtime TITLE_Menu after BuildRuntimeMenu).")]
        [SerializeField] private RectTransform menuRoot;
        [Tooltip("Optional 5-row prefab bindings (TITLE_Row_1..5) — buttons, row hit images, labels, feedback.")]
        [SerializeField] private Button[] rowButtons = new Button[0];
        [SerializeField] private Image[] rowImages = new Image[0];
        [SerializeField] private Text[] rowLabels = new Text[0];
        [SerializeField] private Text feedbackText;    // TITLE_Feedback (optional)

        [Header("Legacy 2-row prefab (TITLE_Start / TITLE_Quit) — kept for the existing prefab")]
        [Tooltip("TITLE_Start (legacy New Game button). Deactivated when the runtime menu replaces the 2-row menu.")]
        [SerializeField] private Button startButton;
        [SerializeField] private Text startLabel;      // TITLE_Start_Label
        [Tooltip("TITLE_Quit (legacy Quit button). Deactivated when the runtime menu replaces the 2-row menu.")]
        [SerializeField] private Button quitButton;
        [SerializeField] private Text quitLabel;       // TITLE_Quit_Label

        [Header("Behaviour")]
        [SerializeField] private bool showOnStart = true;
        // (The old dismissOnAnyKey flag was retired with the 5-row menu: the title no longer dismisses on any key/click.)

        [Header("Character select (optional)")]
        [Tooltip("CharacterSelectUI opened by New Game. When assigned, New Game hides the title (no Dismissed event) and opens the select screen; when empty, New Game behaves as before (Dismiss).")]
        [SerializeField] private CharacterSelectUI characterSelect;

        [Header("Blank-background fallback")]
        [Tooltip("Colour applied to TITLE_Background when it has no sprite, so the text title stays legible.")]
        [SerializeField] private Color blankBackdropColor = new Color(0.03922f, 0.04314f, 0.06275f, 1f); // #0A0B10

        /// <summary>Test seam: when set, QuitGame() invokes this instead of Application.Quit(). Reset to null after use.</summary>
        public static Action QuitHandler;

        /// <summary>Optional Continue hook: returns true when it loaded the latest save and dismissed the title. False falls through to the direct GameManager path.</summary>
        public static Func<bool> ContinueHandler;

        /// <summary>Optional Load hook (SaveLoadUI Load mode): returns true when it opened the load screen. Null -> muted "No saves yet." / "Load unavailable.".</summary>
        public static Func<bool> LoadHandler;

        /// <summary>Optional Settings hook (SettingsUI): returns true when it opened the settings modal. Null -> muted "Settings unavailable.".</summary>
        public static Func<bool> SettingsHandler;

        /// <summary>
        /// Credits hook ([C] on the title; T-52 credits addendum): () =&gt; bool. UiHooksBinder wires
        /// it to () =&gt; CreditsUI.OpenIfAvailable() != null. When null, OpenCredits() falls back to
        /// CreditsUI.OpenIfAvailable() directly (no feedback line; the key is simply a no-op when no
        /// CreditsUI exists).
        /// </summary>
        public static Func<bool> CreditsHandler;

        private UnityAction _startAction;
        private UnityAction _quitAction;
        private UnityAction _resumeAction;
        private UnityAction[] _rowActions;
        private bool _buttonsBound;
        private bool _warnedMissingRefs;
        private bool _menuReady;
        private bool _runtimeMenu;
        private int _selected = TitleFormat.ContinueIndex;
        private bool _hasSave;
        private string _feedback = "";
        private bool _feedbackOk = true;
        private bool _feedbackMuted = false;

        // runtime stage (built lazily under panelRoot)
        private bool _stageBuilt;
        private RectTransform _stage;
        private CanvasGroup _stageGroup;
        private Image _stageDim;
        private RectTransform _wordmarkRoot;
        private Vector2 _wordmarkBase;
        private RectTransform _menuRect;
        private Vector2 _menuBase;
        private Text _rtTitle;
        private Text _rtKicker;
        private Text _rtSub;
        private Text _rtTagline;
        private Text _rtHint;
        private Text _rtCredit;

        // resume card
        private RectTransform _resumeCard;
        private Button _resumeButton;
        private Text _resumeKicker;
        private Text _resumeDayLevel;
        private Text _resumeCharacter;
        private Text _resumeWallet;
        private Text _resumeCta;

        // row visuals (parallel to rowButtons / rowLabels)
        private Image[] _rowStrips;
        private Image[] _rowBars;
        private Image[] _rowTicks;
        private Text[] _rowChevrons;
        private Text[] _rowReasons;
        private RectTransform[] _rowLabelRects;

        // live backdrop (TITLE_BackdropRig)
        private TitleBackdropRig _rig;
        private GameObject _rigGo;
        private bool _rigLive;

        // fade / slide-in
        private bool _fadeActive;
        private float _fadeElapsed;

        /// <summary>True while the title panel is visible.</summary>
        public bool IsShown { get; private set; }

        /// <summary>Same as IsShown — the public visibility flag other modals and UIScreenStack read.</summary>
        public bool IsVisible { get { return IsShown; } }

        /// <summary>Raised once each time a shown title screen is dismissed (never on a hidden/seed state).</summary>
        public event Action Dismissed;

        /// <summary>Selected row 0..4 (0 Continue, 1 New Game, 2 Load, 3 Settings, 4 Quit).</summary>
        public int SelectedIndex { get { return _selected; } }

        /// <summary>Last feedback line ("No saves yet." / "Settings unavailable." / "Load failed — …"); "" when clean.</summary>
        public string Feedback { get { return _feedback; } }

        /// <summary>True when the feedback is a muted unavailable note.</summary>
        public bool FeedbackIsMuted { get { return _feedback.Length > 0 && _feedbackMuted; } }

        /// <summary>True when the feedback is an error (red).</summary>
        public bool FeedbackIsError { get { return _feedback.Length > 0 && !_feedbackOk && !_feedbackMuted; } }

        /// <summary>True when Continue has a save to load (Continue / New Game availability re-read on Show()/Refresh()).</summary>
        public bool HasContinue { get { return _hasSave; } }

        /// <summary>True when the 5-row menu was built at runtime (no 5-row prefab wiring).</summary>
        public bool UsesRuntimeMenu { get { return _runtimeMenu; } }

        /// <summary>True while the live 3D title backdrop (TitleBackdropRig) is driving the background.</summary>
        public bool UsesLiveBackdrop { get { return _rigLive; } }

        /// <summary>Row count of the title menu (5).</summary>
        public static int RowCount { get { return TitleFormat.RowCount; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            BindButtons();
            ApplyStaticText();
            IsShown = false;
            _fadeActive = false;
            UiTransition.Deactivate(panelRoot);
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            EnsureMenu();
            BindButtons();
            ApplyStaticText();
            if (!showOnStart || !HasRequiredRefs())
            {
                IsShown = false;
                UiTransition.Deactivate(panelRoot);
                return;
            }
            Show();
        }

        private void OnDisable()
        {
            UnbindButtons();
            IsShown = false;
            _fadeActive = false;
            HideLiveBackdrop();
            UiTransition.Deactivate(panelRoot);
        }

        private void OnDestroy()
        {
            HideLiveBackdrop();
        }

        private void Update()
        {
            if (!IsShown)
            {
                _fadeActive = false;
                return;
            }
            if (_fadeActive) TickFade();
#if ENABLE_LEGACY_INPUT_MANAGER
            // The title is a Layer-2 (Meta) menu: it owns the keys while it is the top screen; a System/Meta screen opened
            // above it (Credits, Settings, Confirm, Pause, Character Select ...) or a screen that closed this frame takes them.
            if (UIScreenStack.ClosedThisFrame) return;
            if (UIScreenStack.CurrentLayer >= UILayer.System) return;
            if (UIScreenStack.CurrentLayer >= UILayer.Meta && UIScreenStack.TopScreenId != "title") return;
            // Legacy Input (Active Input Handling = Both). Under New-only the rows still work via
            // mouse clicks / the public API.
            if (Input.GetKeyDown(KeyCode.Escape)) { QuitGame(); return; }
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { MoveSelection(-1); return; }
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { MoveSelection(1); return; }
            if (Input.GetKeyDown(KeyCode.C)) { OpenCredits(); return; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E))
            {
                Confirm();
            }
#endif
        }

        /// <summary>
        /// [C] Credits (T-52 credits addendum): CreditsHandler when wired (returns its result,
        /// exceptions -> false), else CreditsUI.OpenIfAvailable() != null. Leaves the 5-row title
        /// menu untouched (the title stays shown underneath the Meta credits screen; Esc there
        /// closes Credits and returns to the title). True when the credits opened.
        /// </summary>
        public bool OpenCredits()
        {
            if (!IsShown) return false;
            Func<bool> hook = CreditsHandler;
            if (hook != null)
            {
                try { return hook(); }
                catch (Exception) { return false; }
            }
            try { return CreditsUI.OpenIfAvailable() != null; }
            catch (Exception) { return false; }
        }

        // ------------------------------------------------------------------ pointer

        /// <summary>IPointerClickHandler: kept for EventSystem compatibility; background clicks no longer start the game (the title is a menu).</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Shows the title menu: builds the runtime stage/menu if needed, refreshes Continue availability + the resume card and fills texts. No-op, staying hidden, when panelRoot is missing.</summary>
        public void Show()
        {
            if (!HasRequiredRefs())
            {
                IsShown = false;
                UiTransition.Deactivate(panelRoot);
                return;
            }
            EnsureMenu();
            BindButtons();
            _selected = TitleFormat.ContinueIndex;
            _feedback = "";
            _feedbackMuted = false;
            _feedbackOk = true;
            Refresh();
            if (_stageBuilt)
            {
                EnsureLiveBackdrop();
            }
            else
            {
                ApplyLegacyBackdrop();
            }
            IsShown = true;
            UiTransition.Activate(panelRoot);
            BeginFadeIn();
        }

        /// <summary>
        /// Hides the title overlay, stops + disposes the live backdrop and raises Dismissed once.
        /// Idempotent: calling it while hidden does nothing and raises no event. No state, pause,
        /// timeScale or scene change.
        /// </summary>
        public void Dismiss()
        {
            bool wasShown = IsShown;
            IsShown = false;
            _fadeActive = false;
            HideLiveBackdrop();
            UiTransition.Deactivate(panelRoot);
            if (!wasShown) return;
            Action handler = Dismissed;
            if (handler != null) handler();
        }

        /// <summary>
        /// Quits the application: QuitHandler when set (tests), UnityEditor.EditorApplication.isPlaying
        /// = false in the Editor, Application.Quit() in a build. Does not touch game state.
        /// </summary>
        public void QuitGame()
        {
            Action hook = QuitHandler;
            if (hook != null)
            {
                hook();
                return;
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Re-reads Continue availability and repaints every row, the resume card and the feedback line from the current state.</summary>
        public void Refresh()
        {
            EnsureMenu();
            _hasSave = ResolveHasSave();
            ApplyStaticText();
            ApplyResumeCard();
            bool loadAvailable = LoadHandler != null;
            bool settingsAvailable = SettingsHandler != null;
            for (int i = 0; i < TitleFormat.RowCount; i++)
            {
                bool selected = i == _selected;
                string reason = TitleFormat.MenuDisabledReason(i, _hasSave, loadAvailable, settingsAvailable);
                bool disabled = reason.Length > 0;

                Text label = RowLabelNode(i);
                if (label != null)
                {
                    SetText(label, TitleFormat.RowLabel(i));
                    int size = selected ? (int)RowSelectedFontSize : (int)RowIdleFontSize;
                    if (label.fontSize != size) label.fontSize = size;
                    Color tc = RowTextColor(i, selected, disabled);
                    if (label.color != tc) label.color = tc;
                    RectTransform lrt = RowLabelRectNode(i);
                    if (lrt != null)
                    {
                        float x = selected ? RowTextSelectedX : RowTextIdleX;
                        if (!Mathf.Approximately(lrt.anchoredPosition.x, x)) lrt.anchoredPosition = new Vector2(x, 0f);
                    }
                }

                Image strip = RowImageIn(_rowStrips, i);
                if (strip != null)
                {
                    SetActiveSafe(strip.gameObject, selected);
                    Color sc = StripColor(disabled);
                    if (strip.color != sc) strip.color = sc;
                }
                Image bar = RowImageIn(_rowBars, i);
                if (bar != null)
                {
                    SetActiveSafe(bar.gameObject, selected);
                    Color bc = disabled ? RowDisabledColor : UiKit.Amber;
                    if (bar.color != bc) bar.color = bc;
                }
                Image tick = RowImageIn(_rowTicks, i);
                if (tick != null) SetActiveSafe(tick.gameObject, selected && !disabled);
                Text chevron = RowTextIn(_rowChevrons, i);
                if (chevron != null) SetActiveSafe(chevron.gameObject, selected && !disabled);
                Text reasonText = RowTextIn(_rowReasons, i);
                if (reasonText != null)
                {
                    SetText(reasonText, reason);
                    SetActiveSafe(reasonText.gameObject, reason.Length > 0);
                }
            }
            if (feedbackText != null)
            {
                SetText(feedbackText, _feedback);
                feedbackText.color = _feedbackMuted ? UiKit.Muted : (_feedbackOk ? UiKit.Green : UiKit.Red);
                SetActiveSafe(feedbackText.gameObject, _feedback.Length > 0);
            }
        }

        /// <summary>Selects row `index` (clamped 0..4); clears the feedback line when the row changes.</summary>
        public void Select(int index)
        {
            int max = TitleFormat.RowCount - 1;
            int next = index < 0 ? 0 : (index > max ? max : index);
            if (next == _selected) return;
            _selected = next;
            _feedback = "";
            _feedbackMuted = false;
            Refresh();
        }

        /// <summary>Moves the selection by delta with wrap-around (W/S, Up/Down, mouse hover).</summary>
        public void MoveSelection(int delta)
        {
            int next = TitleFormat.NextIndex(_selected, delta, TitleFormat.RowCount);
            if (next == _selected) return;
            _selected = next;
            _feedback = "";
            _feedbackMuted = false;
            Refresh();
        }

        /// <summary>Enter / click on the selected row. Returns true when the action ran (loaded, opened, closed or quit).</summary>
        public bool Confirm()
        {
            if (!IsShown) return false;
            switch (_selected)
            {
                case TitleFormat.ContinueIndex: return ActContinue();
                case TitleFormat.NewGameIndex: return ActNewGame();
                case TitleFormat.LoadIndex: return ActLoad();
                case TitleFormat.SettingsIndex: return ActSettings();
                case TitleFormat.QuitIndex: return ActQuit();
                default: return false;
            }
        }

        /// <summary>
        /// Continue: muted "No saves yet." when no save exists. Otherwise ContinueHandler is tried
        /// first (true = loaded + title dismissed); when it is absent or returns false the direct
        /// path runs: GameManager.Instance.Slots.LatestSlot() -> gm.LoadGame(slot) -> Dismiss().
        /// A failed load shows "Load failed — &lt;error&gt;" in red and leaves the title up.
        /// </summary>
        public bool ActContinue()
        {
            Refresh();
            if (!_hasSave)
            {
                SetFeedback(TitleFormat.NoSavesLine, false, true);
                return false;
            }
            Func<bool> hook = ContinueHandler;
            if (hook != null)
            {
                bool handled = false;
                try { handled = hook(); }
                catch (Exception) { handled = false; }
                if (handled)
                {
                    ClearFeedback();
                    return true;
                }
            }
            GameManager gm = GameManager.Instance;
            if (gm == null)
            {
                SetFeedback(TitleFormat.NoSavesLine, false, true);
                return false;
            }
            string slot = "";
            if (gm.Slots != null) slot = gm.Slots.LatestSlot();
            else if (gm.SaveSystem != null && gm.SaveSystem.HasSave()) slot = SaveSystem.DefaultSlot;
            if (string.IsNullOrEmpty(slot))
            {
                SetFeedback(TitleFormat.NoSavesLine, false, true);
                return false;
            }
            SaveLoadResult result = gm.LoadGame(slot);
            if (result == null || !result.success || result.state == null)
            {
                SetFeedback(TitleFormat.LoadFailedLine(result != null ? result.error : ""), false, false);
                return false;
            }
            ClearFeedback();
            Dismiss();
            return true;
        }

        /// <summary>New Game: opens the CharacterSelectUI when assigned (hiding the title without Dismissed), else Dismiss().</summary>
        public bool ActNewGame()
        {
            if (characterSelect != null)
            {
                // New Game opens the character select first: hide the title without raising
                // Dismissed (the run has not started yet); CharacterSelectUI.ConfirmSelected
                // calls GameManager.NewGame(characterId).
                IsShown = false;
                _fadeActive = false;
                HideLiveBackdrop();
                UiTransition.Deactivate(panelRoot);
                characterSelect.Open();
                return true;
            }
            Dismiss();
            return true;
        }

        /// <summary>Load: LoadHandler when wired; otherwise muted "No saves yet." (no save) or "Load unavailable." (no hook).</summary>
        public bool ActLoad()
        {
            Refresh();
            if (!_hasSave)
            {
                SetFeedback(TitleFormat.NoSavesLine, false, true);
                return false;
            }
            return RunHook(LoadHandler, TitleFormat.LoadUnavailableLine);
        }

        /// <summary>Settings: SettingsHandler when wired; otherwise muted "Settings unavailable.".</summary>
        public bool ActSettings()
        {
            return RunHook(SettingsHandler, TitleFormat.SettingsUnavailableLine);
        }

        /// <summary>Quit: QuitGame() (QuitHandler seam / Editor / Application.Quit()).</summary>
        public bool ActQuit()
        {
            QuitGame();
            return true;
        }

        // ------------------------------------------------------------------ wiring (prefab builder / tests)

        /// <summary>Optional wiring seam: assign the CharacterSelectUI New Game opens (same slot as the serialized field).</summary>
        public void WireCharacterSelect(CharacterSelectUI select)
        {
            characterSelect = select;
        }

        /// <summary>The CharacterSelectUI New Game opens (null = New Game dismisses the title, v1 behaviour).</summary>
        public CharacterSelectUI CharacterSelect { get { return characterSelect; } }

        /// <summary>
        /// Programmatic wiring for a 5-row prefab title menu: TITLE_Menu root, row buttons/images/
        /// labels (TITLE_Row_1..5) and the feedback text. Marks the menu as wired (no runtime rows).
        /// </summary>
        public void WireMenu(RectTransform menu, Button[] buttons, Image[] images, Text[] labels, Text feedback)
        {
            menuRoot = menu;
            rowButtons = buttons ?? new Button[0];
            rowImages = images ?? new Image[0];
            rowLabels = labels ?? new Text[0];
            feedbackText = feedback;
            _rowActions = null;
            _buttonsBound = false;
            _menuReady = rowButtons.Length >= TitleFormat.RowCount;
            _runtimeMenu = false;
            BindButtons();
        }

        // ------------------------------------------------------------------ menu build

        private void EnsureMenu()
        {
            if (_menuReady) return;
            if (HasWiredRows())
            {
                _menuReady = true;
                return;
            }
            BuildRuntimeMenu();
            _menuReady = true;
        }

        private bool HasWiredRows()
        {
            return rowButtons != null && rowButtons.Length >= TitleFormat.RowCount
                && rowLabels != null && rowLabels.Length >= TitleFormat.RowCount;
        }

        /// <summary>
        /// Builds the restyled runtime title (TITLE_Stage under panelRoot: wordmark, resume card,
        /// 5-row text menu with TITLE_Row_1..5, TITLE_Feedback, footer) and deactivates the legacy
        /// prefab visuals. Rows keep the TitleFormat names/labels: TITLE_Row_n (Button + hit image
        /// + TitleRowHover) with _Strip, _Bar, _Tick, _Label, _Chevron and _Reason children.
        /// </summary>
        public void BuildRuntimeMenu()
        {
            if (HasWiredRows()) return;
            // The legacy 2-row prefab buttons are replaced by the 5-row menu.
            if (startButton != null && startButton.gameObject != null) SetActiveSafe(startButton.gameObject, false);
            if (quitButton != null && quitButton.gameObject != null) SetActiveSafe(quitButton.gameObject, false);

            EnsureRuntimeStage();
            if (_stage == null) return;

            rowButtons = new Button[TitleFormat.RowCount];
            rowImages = new Image[TitleFormat.RowCount];
            rowLabels = new Text[TitleFormat.RowCount];
            _rowStrips = new Image[TitleFormat.RowCount];
            _rowBars = new Image[TitleFormat.RowCount];
            _rowTicks = new Image[TitleFormat.RowCount];
            _rowChevrons = new Text[TitleFormat.RowCount];
            _rowReasons = new Text[TitleFormat.RowCount];
            _rowLabelRects = new RectTransform[TitleFormat.RowCount];
            for (int i = 0; i < TitleFormat.RowCount; i++) BuildRow(_menuRect, i);

            feedbackText = UiKit.MakeText(_stage, TitleFormat.FeedbackNodeName, "", 17, UiKit.Red,
                false, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f,
                RowX, -(RowTop + TitleFormat.RowCount * RowPitch + 8f), 640f, 28f, true);

            _runtimeMenu = true;
            _rowActions = null;
            _buttonsBound = false;
            BindButtons();
        }

        private void EnsureRuntimeStage()
        {
            if (_stageBuilt || panelRoot == null) return;
            Transform root = panelRoot.transform;

            GameObject stageGo = UiKit.NewUiObject(RuntimeStageName, root);
            _stage = UiKit.RectOf(stageGo);
            UiKit.Stretch(_stage, 0f, 0f, 0f, 0f);
            _stageGroup = stageGo.AddComponent<CanvasGroup>();
            _stageGroup.alpha = 1f;
            _stageGroup.interactable = true;
            _stageGroup.blocksRaycasts = true;

            // Dark #0A0B10 fill — active only when neither the live backdrop nor a key-art sprite exists.
            _stageDim = UiKit.MakeStretchedImage(_stage, StageDimName, null, blankBackdropColor, false);

            // Wordmark block top-left (x 96, y 84).
            GameObject wordmarkGo = UiKit.NewUiObject(WordmarkRootName, _stage);
            _wordmarkRoot = UiKit.RectOf(wordmarkGo);
            UiKit.Place(_wordmarkRoot, 0f, 1f, 0f, 1f, WordmarkX, -WordmarkY, WordmarkWidth, WordmarkHeight);
            _wordmarkBase = _wordmarkRoot.anchoredPosition;
            UiKit.EnsureMask(wordmarkGo);

            _rtTitle = UiKit.MakeText(_wordmarkRoot, WordmarkTitleName, TitleFormat.Title, 104, UiKit.Cream, true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 0f, 0f, WordmarkWidth, 120f, false, true);
            UiKit.MakeSizedImage(_wordmarkRoot, WordmarkRuleName, null, UiKit.Amber, 0f, 1f, 0f, 1f, 4f, -124f, 280f, 4f, false);
            _rtKicker = UiKit.MakeText(_wordmarkRoot, WordmarkKickerName, TitleFormat.Kicker, 18, UiKit.Amber, true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 0f, -144f, 640f, 24f);
            _rtSub = UiKit.MakeText(_wordmarkRoot, WordmarkSubName, TitleFormat.Subtitle, 30, UiKit.Cream, true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 0f, -176f, 640f, 38f);
            _rtTagline = UiKit.MakeText(_wordmarkRoot, WordmarkTaglineName, TitleFormat.Tagline, 20, UiKit.Muted, false,
                TextAnchor.UpperLeft, 0f, 1f, 0f, 1f, 0f, -222f, 420f, 64f, true);

            // Resume card top-right (x 1256..1824, y 112..300) — shown only when a readable save exists.
            Image card = UiKit.MakeSizedImage(_stage, ResumeCardName, UiKit.Round16(), UiKit.PanelOpaque,
                1f, 1f, 1f, 1f, -ResumeRight, -ResumeTop, ResumeWidth, ResumeHeight, true);
            _resumeCard = UiKit.RectOf(card.gameObject);
            UiKit.EnsureMask(card);
            _resumeCard.gameObject.SetActive(false);
            UiKit.MakeStretchedImage(card.transform, ResumeOutlineName, UiKit.Outline16(), UiKit.Line, false);
            UiKit.MakeImage(card.transform, ResumeAccentName, null, UiKit.Amber,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 10f), new Vector2(4f, -10f), false);
            _resumeKicker = UiKit.MakeText(card.transform, ResumeKickerName, TitleFormat.ResumeKicker, 14, UiKit.Amber, true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 24f, -16f, 240f, 20f);
            _resumeDayLevel = UiKit.MakeText(card.transform, ResumeDayLevelName, "", 36, UiKit.Cream, true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 24f, -40f, 520f, 46f, false, true);
            _resumeCharacter = UiKit.MakeText(card.transform, ResumeCharacterName, "", 20, UiKit.Cream, true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 24f, -90f, 520f, 26f);
            _resumeWallet = UiKit.MakeText(card.transform, ResumeWalletName, "", 17, UiKit.Muted, false,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 24f, -118f, 520f, 24f);
            _resumeCta = UiKit.MakeText(card.transform, ResumeCtaName, TitleFormat.ResumeContinueLabel, 16, UiKit.Amber, true,
                TextAnchor.MiddleRight, 1f, 0f, 1f, 0f, -24f, 18f, 320f, 24f);
            _resumeButton = card.gameObject.AddComponent<Button>();
            _resumeButton.transition = Selectable.Transition.None;
            _resumeButton.targetGraphic = card;

            // Text-row menu left (x 96..600, y ~530..800), 52 px pitch.
            GameObject menuGo = UiKit.NewUiObject(MenuNodeName, _stage);
            _menuRect = UiKit.RectOf(menuGo);
            UiKit.Place(_menuRect, 0f, 1f, 0f, 1f, RowX, -RowTop, RowWidth, TitleFormat.RowCount * RowPitch);
            _menuBase = _menuRect.anchoredPosition;
            UiKit.EnsureMask(menuGo);
            menuRoot = _menuRect;

            // Footer above the bottom letterbox (96 px): 1 px hairline 166 px up, hint / credit 132 px up.
            UiKit.MakeImage(_stage, FooterRuleName, null, WithAlpha(UiKit.Cream, 0.15f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(96f, 166f), new Vector2(-96f, 167f), false);
            _rtHint = UiKit.MakeText(_stage, HintNodeName, TitleFormat.Hint, 14, UiKit.Muted, false,
                TextAnchor.MiddleLeft, 0f, 0f, 0f, 0f, 96f, 132f, 900f, 22f);
            _rtCredit = UiKit.MakeText(_stage, CreditNodeName, TitleFormat.Credit, 14, UiKit.Muted, false,
                TextAnchor.MiddleRight, 1f, 0f, 1f, 0f, -96f, 132f, 520f, 22f);

            HideLegacyVisuals();
            _stageBuilt = true;
        }

        private void BuildRow(RectTransform menu, int i)
        {
            if (menu == null) return;
            string node = TitleFormat.RowNodeName(i);
            GameObject rowGo = UiKit.NewUiObject(node, menu);
            RectTransform rt = UiKit.RectOf(rowGo);
            UiKit.Place(rt, 0f, 1f, 0f, 1f, 0f, -i * RowPitch, RowWidth, RowHeight);

            Image hit = rowGo.AddComponent<Image>();
            hit.sprite = null;
            hit.color = new Color(1f, 1f, 1f, 0f);
            hit.raycastTarget = true;

            Image strip = UiKit.MakeImage(rt, node + "_Strip", UiKit.ShadeH(), StripColor(false),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
            strip.gameObject.SetActive(false);
            Image bar = UiKit.MakeImage(rt, node + "_Bar", null, UiKit.Amber,
                new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(RowBarWidth, 0f), false);
            bar.gameObject.SetActive(false);
            Image tick = UiKit.MakeSizedImage(rt, node + "_Tick", null, UiKit.Amber,
                0f, 0.5f, 0f, 0.5f, 20f, 0f, 3f, 20f, false);
            tick.gameObject.SetActive(false);
            Text label = UiKit.MakeText(rt, TitleFormat.RowLabelNodeName(i), TitleFormat.RowLabel(i), (int)RowIdleFontSize, UiKit.Cream, true,
                TextAnchor.MiddleLeft, 0f, 0.5f, 0f, 0.5f, RowTextIdleX, 0f, 380f, RowHeight);
            Text chevron = UiKit.MakeText(rt, node + "_Chevron", SelectedChevron, 30, UiKit.Amber, true,
                TextAnchor.MiddleRight, 1f, 0.5f, 1f, 0.5f, -8f, 0f, 28f, RowHeight);
            chevron.gameObject.SetActive(false);
            Text reason = UiKit.MakeText(rt, node + "_Reason", "", 15, RowReasonColor, false,
                TextAnchor.MiddleRight, 1f, 0.5f, 1f, 0.5f, -6f, 0f, 300f, 24f);
            reason.gameObject.SetActive(false);

            Button btn = rowGo.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = hit;
            TitleRowHover hover = rowGo.AddComponent<TitleRowHover>();
            hover.owner = this;
            hover.index = i;

            rowButtons[i] = btn;
            rowImages[i] = hit;
            rowLabels[i] = label;
            _rowStrips[i] = strip;
            _rowBars[i] = bar;
            _rowTicks[i] = tick;
            _rowChevrons[i] = chevron;
            _rowReasons[i] = reason;
            _rowLabelRects[i] = UiKit.RectOf(label.gameObject);
        }

        // ------------------------------------------------------------------ legacy prefab visuals / backdrop

        /// <summary>Deactivates the prefab's legacy title visuals and keeps only TITLE_Background / TITLE_Stage / TITLE_BackdropFx among the panel's direct children.</summary>
        private void HideLegacyVisuals()
        {
            DeactivateComp(titleText);
            DeactivateComp(kickerText);
            DeactivateComp(taglineText);
            DeactivateComp(hintText);
            DeactivateComp(creditText);
            DeactivateComp(startButton);
            DeactivateComp(startLabel);
            DeactivateComp(quitButton);
            DeactivateComp(quitLabel);
            if (panelRoot == null) return;
            Transform root = panelRoot.transform;
            int count = root.childCount;
            for (int i = 0; i < count; i++)
            {
                Transform c = root.GetChild(i);
                if (c == null) continue;
                string n = c.name;
                if (n == RuntimeStageName || n == TitleBackdropRig.FxRootName || n == BackgroundChildName) continue;
                if (IsLegacyPanelChild(n)) SetActiveSafe(c.gameObject, false);
            }
        }

        private static bool IsLegacyPanelChild(string n)
        {
            return n == "TITLE_Shade" || n == "TITLE_ShadeBottom" || n == "TITLE_Kicker" || n == "TITLE_Title" || n == "TITLE_Bar"
                || n == "TITLE_Caption" || n == "TITLE_Menu" || n == "TITLE_Start" || n == "TITLE_Quit" || n == "TITLE_Credit";
        }

        /// <summary>Old prefab behaviour (no runtime stage, e.g. a 5-row wired prefab): key art at full opacity, shades off.</summary>
        private void ApplyLegacyBackdrop()
        {
            if (background != null) background.color = background.sprite != null ? Color.white : blankBackdropColor;
            if (panelRoot != null)
            {
                Transform shadeL = panelRoot.transform.Find("TITLE_Shade");
                if (shadeL != null) shadeL.gameObject.SetActive(false);
                Transform shadeB = panelRoot.transform.Find("TITLE_ShadeBottom");
                if (shadeB != null) shadeB.gameObject.SetActive(false);
            }
        }

        private void EnsureLiveBackdrop()
        {
            bool live = false;
            try
            {
                if (_stageBuilt && panelRoot != null)
                {
                    if (_rig == null)
                    {
                        _rigGo = new GameObject("TITLE_BackdropRig");
                        _rig = _rigGo.AddComponent<TitleBackdropRig>();
                    }
                    live = _rig.Ensure(panelRoot.transform);
                }
            }
            catch (Exception)
            {
                live = false;
            }
            _rigLive = live;
            if (live && _rig != null) _rig.SetShown(true);
            ApplyBackdropMode();
        }

        private void HideLiveBackdrop()
        {
            if (_rig != null)
            {
                _rig.SetShown(false);
                _rig.Dispose();
            }
            if (_rigGo != null) DestroySafe(_rigGo);
            _rig = null;
            _rigGo = null;
            _rigLive = false;
        }

        /// <summary>Picks what renders behind TITLE_Stage: live camera (legacy background hidden), else the key-art sprite, else the dark #0A0B10 fill.</summary>
        private void ApplyBackdropMode()
        {
            if (!_stageBuilt) return;
            HideLegacyVisuals();
            Image bg = ResolveBackgroundImage();
            bool hasSprite = bg != null && bg.sprite != null;
            if (_rigLive)
            {
                if (bg != null) SetActiveSafe(bg.gameObject, false);
                if (_stageDim != null) SetActiveSafe(_stageDim.gameObject, false);
                return;
            }
            if (bg != null)
            {
                SetActiveSafe(bg.gameObject, true);
                bg.color = hasSprite ? Color.white : blankBackdropColor;
            }
            if (_stageDim != null) SetActiveSafe(_stageDim.gameObject, !hasSprite);
        }

        private Image ResolveBackgroundImage()
        {
            if (background != null) return background;
            if (panelRoot == null) return null;
            Transform found = panelRoot.transform.Find(BackgroundChildName);
            return found != null ? found.GetComponent<Image>() : null;
        }

        // ------------------------------------------------------------------ resume card

        private void ApplyResumeCard()
        {
            if (_resumeCard == null) return;
            SaveSlotInfo info;
            string family;
            if (!TryReadResume(out info, out family))
            {
                SetActiveSafe(_resumeCard.gameObject, false);
                return;
            }
            string characterName = string.IsNullOrEmpty(info.characterName) ? info.characterId : info.characterName;
            string city = string.IsNullOrEmpty(info.cityName) ? info.cityId : info.cityName;
            SetText(_resumeKicker, TitleFormat.ResumeKicker);
            SetText(_resumeDayLevel, TitleFormat.ResumeLine(info.day, info.level));
            SetText(_resumeCharacter, TitleFormat.ResumeCharacterLine(characterName, family));
            SetText(_resumeWallet, TitleFormat.ResumeCityCashLine(city, info.cleanCash));
            SetText(_resumeCta, TitleFormat.ResumeContinueLabel);
            SetActiveSafe(_resumeCard.gameObject, true);
        }

        /// <summary>Latest readable save via GameManager.Instance.Slots.LatestSlot() / InspectSlot(); null-safe, never throws.</summary>
        private static bool TryReadResume(out SaveSlotInfo info, out string family)
        {
            info = null;
            family = "";
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.Slots == null) return false;
                string slot = gm.Slots.LatestSlot();
                if (string.IsNullOrEmpty(slot)) return false;
                info = gm.Slots.InspectSlot(slot);
                if (info == null || !info.exists)
                {
                    info = null;
                    return false;
                }
                if (gm.Catalog != null && !string.IsNullOrEmpty(info.characterId))
                {
                    PlayableCharacterData ch = gm.Catalog.FindPlayableCharacter(info.characterId);
                    if (ch != null) family = ch.familyDisplay ?? "";
                }
                return true;
            }
            catch (Exception)
            {
                info = null;
                family = "";
                return false;
            }
        }

        // ------------------------------------------------------------------ fade / slide-in

        private void BeginFadeIn()
        {
            if (_stage == null) return;
            if (_stageGroup == null) _stageGroup = _stage.GetComponent<CanvasGroup>();
            bool reduced = UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob);
            _fadeActive = !reduced;
            _fadeElapsed = 0f;
            if (_stageGroup != null) _stageGroup.alpha = _fadeActive ? 0f : 1f;
            float slide = _fadeActive ? StageSlidePixels : 0f;
            if (_wordmarkRoot != null) _wordmarkRoot.anchoredPosition = new Vector2(_wordmarkBase.x, _wordmarkBase.y - slide);
            if (_menuRect != null) _menuRect.anchoredPosition = new Vector2(_menuBase.x, _menuBase.y - slide);
        }

        private void TickFade()
        {
            _fadeElapsed += Time.unscaledDeltaTime;
            float t = StageFadeSeconds <= 0f ? 1f : Mathf.Clamp01(_fadeElapsed / StageFadeSeconds);
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            if (_stageGroup != null) _stageGroup.alpha = eased;
            float slide = (1f - eased) * StageSlidePixels;
            if (_wordmarkRoot != null) _wordmarkRoot.anchoredPosition = new Vector2(_wordmarkBase.x, _wordmarkBase.y - slide);
            if (_menuRect != null) _menuRect.anchoredPosition = new Vector2(_menuBase.x, _menuBase.y - slide);
            if (t >= 1f)
            {
                _fadeActive = false;
                if (_stageGroup != null) _stageGroup.alpha = 1f;
                if (_wordmarkRoot != null) _wordmarkRoot.anchoredPosition = _wordmarkBase;
                if (_menuRect != null) _menuRect.anchoredPosition = _menuBase;
            }
        }

        // ------------------------------------------------------------------ buttons

        private void OnRowClicked(int index)
        {
            Select(index);
            Confirm();
        }

        private void OnStartClicked()
        {
            ActNewGame();
        }

        private void OnQuitClicked()
        {
            ActQuit();
        }

        private void OnResumeClicked()
        {
            if (!IsShown) return;
            if (_selected != TitleFormat.ContinueIndex) Select(TitleFormat.ContinueIndex);
            Confirm();
        }

        private void BindButtons()
        {
            if (_buttonsBound) return;
            if (startButton != null)
            {
                if (_startAction == null) _startAction = OnStartClicked;
                startButton.onClick.RemoveListener(_startAction);
                startButton.onClick.AddListener(_startAction);
            }
            if (quitButton != null)
            {
                if (_quitAction == null) _quitAction = OnQuitClicked;
                quitButton.onClick.RemoveListener(_quitAction);
                quitButton.onClick.AddListener(_quitAction);
            }
            if (_resumeButton != null)
            {
                if (_resumeAction == null) _resumeAction = OnResumeClicked;
                _resumeButton.onClick.RemoveListener(_resumeAction);
                _resumeButton.onClick.AddListener(_resumeAction);
            }
            if (rowButtons != null && rowButtons.Length > 0)
            {
                if (_rowActions == null || _rowActions.Length != rowButtons.Length) _rowActions = new UnityAction[rowButtons.Length];
                for (int i = 0; i < rowButtons.Length && i < TitleFormat.RowCount; i++)
                {
                    Button b = rowButtons[i];
                    if (b == null) continue;
                    if (_rowActions[i] == null)
                    {
                        int index = i;
                        _rowActions[i] = delegate { OnRowClicked(index); };
                    }
                    b.onClick.RemoveListener(_rowActions[i]);
                    b.onClick.AddListener(_rowActions[i]);
                }
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (startButton != null && _startAction != null) startButton.onClick.RemoveListener(_startAction);
            if (quitButton != null && _quitAction != null) quitButton.onClick.RemoveListener(_quitAction);
            if (_resumeButton != null && _resumeAction != null) _resumeButton.onClick.RemoveListener(_resumeAction);
            if (rowButtons != null && _rowActions != null)
            {
                for (int i = 0; i < rowButtons.Length && i < _rowActions.Length; i++)
                {
                    if (rowButtons[i] != null && _rowActions[i] != null) rowButtons[i].onClick.RemoveListener(_rowActions[i]);
                }
            }
        }

        // ------------------------------------------------------------------ internals

        private bool RunHook(Func<bool> hook, string unavailableLine)
        {
            bool handled = false;
            if (hook != null)
            {
                try { handled = hook(); }
                catch (Exception) { handled = false; }
            }
            if (!handled)
            {
                SetFeedback(unavailableLine, false, true);
                return false;
            }
            ClearFeedback();
            return true;
        }

        private void SetFeedback(string message, bool ok, bool muted)
        {
            _feedback = message ?? "";
            _feedbackOk = ok;
            _feedbackMuted = muted;
            if (IsShown) Refresh();
        }

        private void ClearFeedback()
        {
            _feedback = "";
            _feedbackOk = true;
            _feedbackMuted = false;
            if (IsShown) Refresh();
        }

        private bool HasRequiredRefs()
        {
            return panelRoot != null;
        }

        private static bool ResolveHasSave()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return false;
            if (gm.Slots != null) return gm.Slots.HasAnySave;
            return gm.SaveSystem != null && gm.SaveSystem.HasSave();
        }

        private void ApplyStaticText()
        {
            ApplyBackdropFallback();
            SetText(titleText, TitleFormat.Title);
            SetText(kickerText, TitleFormat.Kicker);
            SetText(taglineText, TitleFormat.TaglineLines);
            SetText(hintText, TitleFormat.Hint);
            SetText(creditText, TitleFormat.Credit);
            SetText(startLabel, TitleFormat.NewGameLabel);
            SetText(quitLabel, TitleFormat.QuitLabel);
            SetText(_rtTitle, TitleFormat.Title);
            SetText(_rtKicker, TitleFormat.Kicker);
            SetText(_rtSub, TitleFormat.Subtitle);
            SetText(_rtTagline, TitleFormat.Tagline);
            SetText(_rtHint, TitleFormat.Hint);
            SetText(_rtCredit, TitleFormat.Credit);
        }

        private void ApplyBackdropFallback()
        {
            // The prefab builder assigns the key art as a sprite; a blank background (sprite == null)
            // would otherwise be an opaque white quad, so paint it the dark backing colour instead.
            Image bg = ResolveBackgroundImage();
            if (bg != null && bg.sprite == null) bg.color = blankBackdropColor;
        }

        private Text RowLabelNode(int i)
        {
            return rowLabels != null && i >= 0 && i < rowLabels.Length ? rowLabels[i] : null;
        }

        private RectTransform RowLabelRectNode(int i)
        {
            return _rowLabelRects != null && i >= 0 && i < _rowLabelRects.Length ? _rowLabelRects[i] : null;
        }

        private static Image RowImageIn(Image[] arr, int i)
        {
            return arr != null && i >= 0 && i < arr.Length ? arr[i] : null;
        }

        private static Text RowTextIn(Text[] arr, int i)
        {
            return arr != null && i >= 0 && i < arr.Length ? arr[i] : null;
        }

        // ------------------------------------------------------------------ row colours

        private static readonly Color RowDisabledColor = new Color(UiKit.Muted.r, UiKit.Muted.g, UiKit.Muted.b, DisabledAlpha);
        private static readonly Color RowReasonColor = new Color(UiKit.Muted.r, UiKit.Muted.g, UiKit.Muted.b, 0.75f);

        private static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        private static Color StripColor(bool disabled)
        {
            float targetAlpha = disabled ? SelectedStripAlpha * 0.5f : SelectedStripAlpha;
            Sprite shade = UiKit.ShadeH();
            float tint = shade != null ? Mathf.Clamp01(targetAlpha / ShadeHPeakAlpha) : targetAlpha;
            Color c = UiKit.Amber;
            c.a = tint;
            return c;
        }

        private static Color RowTextColor(int index, bool selected, bool disabled)
        {
            if (disabled) return RowDisabledColor;
            if (selected) return UiKit.Cream;
            if (index == TitleFormat.ContinueIndex || index == TitleFormat.NewGameIndex) return UiKit.Cream;
            if (index == TitleFormat.QuitIndex) return WithAlpha(UiKit.Muted, 0.70f);
            return WithAlpha(UiKit.Cream, 0.85f);
        }

        private static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        private static void DeactivateComp(Component c)
        {
            if (c == null) return;
            GameObject go = c.gameObject;
            if (go != null) SetActiveSafe(go, false);
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        private void WarnMissingRefsOnce()
        {
            if (_warnedMissingRefs) return;
            _warnedMissingRefs = true;

            string missing = "";
            if (panelRoot == null) missing += " panelRoot";

            if (missing.Length > 0)
            {
                Debug.LogWarning("TitleScreenUI: unassigned required serialized field(s):" + missing + ". The title screen is hidden.");
            }
        }
    }

    /// <summary>Pointer hover on a TITLE_Row_n row selects that row (EventSystem). Added by TitleScreenUI.BuildRuntimeMenu.</summary>
    public sealed class TitleRowHover : MonoBehaviour, IPointerEnterHandler
    {
        public TitleScreenUI owner;
        public int index;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner != null) owner.Select(index);
        }
    }
}
