using System;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Esc pause menu (UI upgrade). Self-building runtime panel like CharacterSelectUI: no prefab
    /// nodes are required (Mika can bind optional PAUSE_* nodes through the serialized fields or
    /// Wire(...)). Lives on the always-active HUD_Canvas root next to the other modal panels.
    ///
    /// Open: KeyCode.Escape (legacy Input, inside #if ENABLE_LEGACY_INPUT_MANAGER) only when a game
    /// is active (GameManager.Instance + State) AND no other blocking / key UI is open:
    ///   MinigameDirector.IsActive; any DialogueRunner with IsOpen; AwayDigestUI.IsShowing;
    ///   WorldReportUI / WarRoomUI / CrisisModalUI / SitDownUI / EndingUI / CharacterSelectUI /
    ///   TitleScreenUI / WorldMapController IsVisible (TitleScreenUI.IsVisible == IsShown);
    ///   RunOutcomeUI.IsShowing; PhoneController.IsOpen.
    /// Phone first: when a PhoneController is open, Esc closes the phone and does NOT open the
    /// pause menu (PhoneController itself has no Esc binding). WorldMapController handles its own
    /// Esc; the pause menu stays out of its way. No pause on the title screen.
    ///
    /// Same-frame Esc guard: modals that close on Esc (WarRoom, SitDown, report, digest, dialogue,
    /// character select) hide themselves in their own Update. PauseMenuUI remembers whether a
    /// blocker was open last frame (_blockedLastFrame) and refuses to open on the Esc press that
    /// dismissed one; the next Esc opens pause normally. Blocker instances are resolved once per
    /// PauseMenuUI and re-resolved only when gone (cached lookups, no per-frame FindObjectsByType
    /// for the modal singletons; DialogueRunner is scanned each check because NPCs come and go).
    ///
    /// While open: IsVisible = true, Time.timeScale = 0 (freezes the player and WorldTicker's
    /// scaled deltaTime) and the WorldTicker pause list honors IsVisible once the host appends
    /// this component to WorldTicker.pauseWhileOpen. Close() / OnDisable / OnDestroy always
    /// restore Time.timeScale = 1 (never left at 0).
    ///
    /// Panel: full-screen dimmer #000000 a0.55 (raycast target: blocks clicks to the HUD/world)
    /// + 760x760 card #14110F a0.96 (ui_round_16) + ui_outline_16 outline; kicker "PAUSED" amber,
    /// title "Take a breath." cream, subtitle "Day N · HH:00 · City" muted; SEVEN pill rows 520x52
    /// (ui_round_8) at 56 px steps: Resume, Save Game, Load Game, Settings, Return to Main Menu,
    /// Quit, Controls — selected row amber fill + dark ink text, others panel-2 + cream; feedback
    /// line (green saved / red error / muted unavailable); hint "[W/S] select · [Enter] confirm ·
    /// [Esc] resume"; controls legend between feedback and hint: two aligned columns —
    /// PAUSE_Controls_Headers (16 Bold amber: MOVEMENT / INTERACT / MENUS / SCREENS / EXTRAS)
    /// beside PAUSE_Controls (16 muted key rows), five lines, PauseMenuFormat.LegendHeaders /
    /// LegendEntries. Legacy keys while open: W/S or Up/Down move (wrap), Enter / KeypadEnter /
    /// Space / E confirm, Esc resume. Mouse: hover selects a row (PauseRowHover), click selects +
    /// confirms (Button.onClick).
    ///
    /// Controls page (row 6 "Controls"): a dedicated sub-page on the SAME card — PAUSE_ControlsPage
    /// (stretched over PAUSE_Frame) holding PAUSE_ControlsPage_Title ("CONTROLS"), PAUSE_ControlsPage_Body
    /// (one rich-text body: amber bold section headers + cream key rows, Wrap + Truncate, RectMask2D)
    /// and PAUSE_ControlsPage_Back ("[Esc] / Back" pill + Button). While the page is open the seven
    /// row pills, the main title/subtitle, feedback, hint and legend are hidden (the PAUSED kicker
    /// stays); Time.timeScale stays 0 and IsVisible/ScreenId are unchanged. Esc returns to the pause
    /// menu (it does NOT resume/close); Enter / KeypadEnter / Space / E confirm the Back button (same
    /// effect); W/S do nothing. The Back button click calls CloseControlsPage(). Reached by
    /// confirming row 6 (Confirm case PauseMenuFormat.ControlsIndex -> OpenControlsPage()). Built
    /// lazily + idempotently by EnsureControlsPage() (called from BuildRuntimePanel and from
    /// OpenControlsPage, so a wired prefab with a frameImage also gets the page). Read-outs:
    /// IsControlsPage, ControlsPageText, OpenControlsPage(), CloseControlsPage().
    ///
    /// UIScreenStack: PauseMenuUI implements IScreen (ScreenId "pause_menu", Layer System,
    /// IsOpen == IsVisible, InputMap UI_System) and registers itself in OnEnable / unregisters in
    /// OnDisable. Open()/Close() call UIScreenStack.Sync(this) so cursor + stack state follow
    /// immediately. Time.timeScale ownership stays with this component while open (_ownsTimeScale):
    /// Open() sets UIScreenStack.ExternalTimeScaleOwner = true before the stack is synced, and
    /// ReleaseTimeScale() clears it after restoring Time.timeScale = 1, so the stack never
    /// double-applies or fights the pause.
    ///
    /// Actions (rows 0..6):
    ///   Resume               Close().
    ///   Save Game            GameManager.Instance.SaveNow() (stays open): feedback "Saved · Day N,
    ///                        HH:00" or "Save failed — &lt;SaveSystem.LastError&gt;" (clears on move).
    ///   Load Game            LoadHandler hook when wired (returns true when it opened the load /
    ///                        save-slot screen); unwired -> muted feedback "No saves yet.".
    ///   Settings             SettingsHandler hook when wired; unwired -> muted feedback
    ///                        "Settings unavailable.".
    ///   Return to Main Menu  best-effort SaveNow(), Close() (timeScale 1), then the same path
    ///                        EndingUI.ReturnToTitle uses: GameManager.NewGame() (resets the run,
    ///                        raises StateReplaced) and the scene TitleScreenUI.Show(). No scene reload.
    ///   Quit                 QuitHandler when set (test seam), else EditorApplication.isPlaying =
    ///                        false in the Editor, Application.Quit() in a build.
    ///   Controls             OpenControlsPage() — shows the dedicated Controls page (stays open).
    ///
    /// Prefab path: wire 7 rows (PAUSE_Row_1..7). A wired panel with fewer rows logs one warning
    /// and renders only the rows it has (the runtime-built panel always has 7).
    ///
    /// Public: IsVisible, IsOpen, Open(), Close(), Select(int), Confirm(), SelectedIndex, Feedback,
    /// FeedbackIsError, FeedbackIsMuted, IsControlsPage, ControlsPageText, OpenControlsPage(),
    /// CloseControlsPage(), plus CanOpen(), MoveSelection(int), SaveGame(),
    /// ActLoadGame(), ActSettings(), QuitToTitle(), QuitGame(), Wire(...), static LoadHandler /
    /// SettingsHandler / QuitHandler / AfterQuitToTitleHook.
    /// </summary>
    public sealed class PauseMenuUI : MonoBehaviour, IScreen
    {
        public const string RuntimePanelName = "PAUSE_Panel";
        public const string PauseScreenId = "pause_menu";

        /// <summary>Live pause menu instance (set in OnEnable, cleared in OnDisable when still this).</summary>
        public static PauseMenuUI Instance { get; private set; }

        /// <summary>Number of pause rows (7, from PauseMenuFormat.RowCount).</summary>
        public static int RowCount { get { return PauseMenuFormat.RowCount; } }

        [Header("Panel nodes (optional — leave empty to build the panel in code)")]
        [Tooltip("PAUSE_Panel (full-screen root: dimmer + card). Empty = built at runtime on Open().")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Image frameImage;          // PAUSE_Frame (760x760 card, ui_round_16)
        [SerializeField] private Text kickerText;           // PAUSE_Kicker ("PAUSED")
        [SerializeField] private Text titleText;            // PAUSE_Title ("Take a breath.")
        [SerializeField] private Text subtitleText;         // PAUSE_Subtitle ("Day N · HH:00 · City")
        [SerializeField] private Button[] rowButtons = new Button[0];   // PAUSE_Row_1..6
        [SerializeField] private Image[] rowImages = new Image[0];      // the row pill Image (optional; else the Button's Image)
        [SerializeField] private Text[] rowLabels = new Text[0];        // PAUSE_Row_n_Label
        [SerializeField] private Text feedbackText;         // PAUSE_Feedback
        [SerializeField] private Text hintText;             // PAUSE_Hint
        // PAUSE_Controls + PAUSE_Controls_Headers: sectioned two-column world-hotkey legend
        // (PauseMenuFormat.LegendEntries / LegendHeaders). Runtime panel only (built in
        // BuildRuntimePanel); a wired prefab panel without it simply skips the legend (null-safe).
        private Text controlsText;
        private Text controlsHeadersText;
        // PAUSE_ControlsPage: dedicated Controls page on the same card (row 6). Runtime panel only
        // (built lazily by EnsureControlsPage); a wired prefab without a frameImage skips it.
        private GameObject controlsPageRoot;
        private Text controlsPageTitleText;
        private Text controlsPageBodyText;
        private Button controlsPageBackButton;
        private Text controlsPageBackLabel;
        private UnityAction _controlsBackAction;
        private bool _controlsPageOpen;

        [Header("Behaviour")]
        [Tooltip("When no serialized nodes are assigned, build PAUSE_Panel in code on Open().")]
        [SerializeField] private bool buildRuntimePanelWhenMissing = true;
        [Tooltip("Set Time.timeScale = 0 while open and restore 1 on close / disable / destroy.")]
        [SerializeField] private bool freezeTimeWhileOpen = true;

        /// <summary>Test seam: when set, Quit Game invokes this instead of Application.Quit(). Reset to null after use.</summary>
        public static Action QuitHandler;

        /// <summary>Test seam: invoked after Return to Main Menu saved, closed, reset the run and re-showed the title.</summary>
        public static Action AfterQuitToTitleHook;

        /// <summary>
        /// Optional hook for the Load Game row: opens the Load / save-slot screen and returns true
        /// when it took over. Null (or false / throwing) -> muted feedback "No saves yet.".
        /// </summary>
        public static Func<bool> LoadHandler;

        /// <summary>
        /// Optional hook for the Settings row: opens the Settings modal and returns true when it
        /// took over. Null (or false / throwing) -> muted feedback "Settings unavailable.".
        /// </summary>
        public static Func<bool> SettingsHandler;

        private WorldReportUI _cachedReport;
        private WarRoomUI _cachedWarRoom;
        private CrisisModalUI _cachedCrisis;
        private SitDownUI _cachedSitDown;
        private EndingUI _cachedEnding;
        private CharacterSelectUI _cachedSelect;
        private TitleScreenUI _cachedTitle;
        private RunOutcomeUI _cachedOutcome;
        private AwayDigestUI _cachedDigest;
        private PhoneController _cachedPhone;
        private WorldMapController _cachedMap;
        private SleepSummaryUI _cachedSleepSummary;
        private bool _inheritedExternalOwner;
        private SettingsUI _cachedSettings;
        private SaveLoadUI _cachedSaveLoad;
        private BustedUI _cachedBusted;
        private TributePromptUI _cachedTribute;
        private StaffClipboardUI _cachedStaffClipboard;
        private VendorScreenUI _cachedVendor;
        private RecipeBenchUI _cachedRecipeBench;
        private ContainerScreenUI _cachedContainer;
        private ReadingUI _cachedReading;
        private bool _blockedLastFrame;
        private UnityAction[] _rowActions;
        private bool _buttonsBound;
        private bool _runtimeBuilt;
        private bool _ownsTimeScale;
        private int _selected;
        private string _feedback = "";
        private bool _feedbackOk = true;
        private bool _feedbackMuted = false;
        private bool _warnedRowCount;

        /// <summary>True while the pause card is on screen (read by WorldTicker.pauseWhileOpen and UIScreenStack).</summary>
        public bool IsVisible { get; private set; }

        /// <summary>IScreen.IsOpen: same as IsVisible.</summary>
        public bool IsOpen { get { return IsVisible; } }

        /// <summary>Selected row 0..6 (0 Resume, 1 Save Game, 2 Load Game, 3 Settings, 4 Return to Main Menu, 5 Quit, 6 Controls).</summary>
        public int SelectedIndex { get { return _selected; } }

        /// <summary>True while the dedicated Controls page is showing on the pause card (row 6). Esc / Back returns to the rows.</summary>
        public bool IsControlsPage { get { return _controlsPageOpen; } }

        /// <summary>Plain-text body of the Controls page (PauseMenuFormat.ControlsPageText(): 5 grouped sections, header + key rows).</summary>
        public string ControlsPageText { get { return PauseMenuFormat.ControlsPageText(); } }

        /// <summary>Last feedback line ("Saved · Day N, HH:00" / "Save failed — …" / "No saves yet." / "Settings unavailable."); "" when clean.</summary>
        public string Feedback { get { return _feedback; } }

        /// <summary>True when the feedback line is an error (red).</summary>
        public bool FeedbackIsError { get { return _feedback.Length > 0 && !_feedbackOk && !_feedbackMuted; } }

        /// <summary>True when the feedback line is a muted unavailable note ("No saves yet." / "Settings unavailable.").</summary>
        public bool FeedbackIsMuted { get { return _feedback.Length > 0 && _feedbackMuted; } }

        /// <summary>True while this component is holding Time.timeScale at 0 (cleared on Close / OnDisable / OnDestroy).</summary>
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }

        // ------------------------------------------------------------------ IScreen (UIScreenStack, layer 3 System)

        /// <summary>IScreen.ScreenId: "pause_menu".</summary>
        public string ScreenId { get { return PauseScreenId; } }
        /// <summary>IScreen.Layer: System (3) — cursor free, timeScale 0, map UI_System.</summary>
        public UILayer Layer { get { return UILayer.System; } }
        /// <summary>IScreen.BlocksWorldInput: the pause menu always owns input while open.</summary>
        public bool BlocksWorldInput { get { return true; } }
        /// <summary>IScreen.PausesTime: the pause menu freezes the world (timeScale 0 via its own _ownsTimeScale).</summary>
        public bool PausesTime { get { return true; } }
        /// <summary>IScreen.InputMap: UI_System.</summary>
        public UIInputMap InputMap { get { return UIInputMap.UI_System; } }
        /// <summary>IScreen.SortOrder: 0 (only one pause menu; open sequence breaks ties).</summary>
        public int SortOrder { get { return 0; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            Instance = this;
            BindButtons();
            UIScreenStack.Register(this);
            if (!IsVisible) UiTransition.Deactivate(panelRoot);
        }

        private void OnDisable()
        {
            UnbindButtons();
            IsVisible = false;
            _controlsPageOpen = false;
            _feedback = "";
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            UiTransition.Deactivate(panelRoot);
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            UIScreenStack.Apply(false);
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (IsVisible)
            {
                // Ada audit: a System screen above the pause (Settings / Save-Load / Confirm ...) owns
                // the keys, and no key is handled on the frame any screen closed (one Esc = one close).
                if (!UIScreenStack.IsTop(this) || UIScreenStack.ClosedThisFrame) return;
                // Controls page: Esc (and Enter/Space/E = the Back button) returns to the pause rows.
                // It never resumes/closes the pause menu and never moves the row selection.
                if (_controlsPageOpen)
                {
                    if (Input.GetKeyDown(KeyCode.Escape)) { CloseControlsPage(); return; }
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E))
                        CloseControlsPage();
                    return;
                }
                if (Input.GetKeyDown(KeyCode.Escape)) { Close(); _blockedLastFrame = false; return; }
                if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { MoveSelection(-1); return; }
                if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { MoveSelection(1); return; }
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E))
                    Confirm();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                string topId = UIScreenStack.TopScreenId ?? "";
                bool phoneOnTop = topId == PhoneController.ScreenIdValue || topId == PhoneTabsUI.ScreenIdValue;
                if (phoneOnTop)
                {
                    // Phone first: Esc closes the phone (it has no Esc key of its own) and never opens the pause menu.
                    PhoneController phone = OpenPhone();
                    if (phone != null && phone.IsOpen) phone.Close();
                }
                else if (UIScreenStack.IsTop(this))
                {
                    PhoneController phone = OpenPhone();
                    if (phone != null)
                    {
                        phone.Close();
                    }
                    else if (!_blockedLastFrame)
                    {
                        // _blockedLastFrame: a modal that was open last frame may have consumed this Esc in its
                        // own Update (WarRoom, report, digest, dialogue, character select, ...) earlier this frame;
                        // never open pause on the same key press that just dismissed it.
                        HandleEscape();
                    }
                }
            }
            _blockedLastFrame = !CanOpen();
#endif
        }

        /// <summary>
        /// Esc while closed: close the open phone first (phone owns the key while it is up), else
        /// open the pause menu when CanOpen() allows it.
        /// </summary>
        private void HandleEscape()
        {
            if (!UIScreenStack.IsTop(this)) return;
            PhoneController phone = OpenPhone();
            if (phone != null)
            {
                phone.Close();
                return;
            }
            Open();
        }

        // ------------------------------------------------------------------ blocking check

        /// <summary>
        /// True when a game is active and no other blocking / key UI is open (see the class
        /// summary for the full list). Pause never opens over another modal, minigame, dialogue,
        /// report, digest, title screen, run outcome, phone or map screen.
        /// </summary>
        public bool CanOpen()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null) return false;
            // Ada audit: pause never opens over / under another registered screen. IsTop(this) is false
            // whenever any registered screen is open (all panels Sync on Open/Close); the explicit
            // checks below also cover panels that do not register / sync themselves.
            if (!UIScreenStack.IsTop(this)) return false;
            if (ConfirmModalUI.IsOpenAnywhere) return false;
            if (MinigameDirector.IsActive) return false;

            // Dialogue runners come and go with NPCs, so they are looked up every time (one scan).
            DialogueRunner[] runners = FindObjectsByType<DialogueRunner>(FindObjectsInactive.Include);
            for (int i = 0; i < runners.Length; i++)
                if (runners[i] != null && runners[i].isActiveAndEnabled && runners[i].IsOpen) return false;

            // Modal panels are scene singletons on the HUD canvas: resolved once per PauseMenuUI and
            // re-resolved only when the cached instance is gone (Unity's destroyed-object null).
            AwayDigestUI digest = Resolve(ref _cachedDigest);
            if (digest != null && digest.IsShowing) return false;
            WorldReportUI report = Resolve(ref _cachedReport);
            if (report != null && report.IsVisible) return false;
            WarRoomUI warRoom = Resolve(ref _cachedWarRoom);
            if (warRoom != null && warRoom.IsVisible) return false;
            CrisisModalUI crisis = Resolve(ref _cachedCrisis);
            if (crisis != null && crisis.IsVisible) return false;
            SitDownUI sitDown = Resolve(ref _cachedSitDown);
            if (sitDown != null && sitDown.IsVisible) return false;
            EndingUI ending = Resolve(ref _cachedEnding);
            if (ending != null && ending.IsVisible) return false;
            CharacterSelectUI select = Resolve(ref _cachedSelect);
            if (select != null && select.IsVisible) return false;
            TitleScreenUI title = Resolve(ref _cachedTitle);
            if (title != null && title.IsVisible) return false;
            RunOutcomeUI outcome = Resolve(ref _cachedOutcome);
            if (outcome != null && outcome.IsShowing) return false;
            PhoneController phone = Resolve(ref _cachedPhone);
            if (phone != null && phone.IsOpen) return false;
            WorldMapController map = Resolve(ref _cachedMap);
            if (map != null && map.IsOpen) return false;
            // Wave G / Phase 1: the Sleep Summary (Meta, IScreen "sleep_summary") owns Esc while it is up —
            // pause never opens over it and its closing Esc does not also open pause (same-frame guard).
            SleepSummaryUI sleepSummary = Resolve(ref _cachedSleepSummary);
            if (sleepSummary != null && sleepSummary.IsVisible) return false;
            // Phase 2 / Ada audit: every other System / Meta / overlay panel blocks the pause.
            SaveLoadUI saveLoad = Resolve(ref _cachedSaveLoad);
            if (saveLoad != null && saveLoad.IsVisible) return false;
            SettingsUI settings = Resolve(ref _cachedSettings);
            if (settings != null && settings.IsVisible) return false;
            BustedUI busted = Resolve(ref _cachedBusted);
            if (busted != null && busted.IsVisible) return false;
            TributePromptUI tribute = Resolve(ref _cachedTribute);
            if (tribute != null && tribute.IsVisible) return false;
            StaffClipboardUI clipboard = Resolve(ref _cachedStaffClipboard);
            if (clipboard != null && clipboard.IsVisible) return false;
            VendorScreenUI vendor = Resolve(ref _cachedVendor);
            if (vendor != null && vendor.IsVisible) return false;
            RecipeBenchUI recipeBench = Resolve(ref _cachedRecipeBench);
            if (recipeBench != null && recipeBench.IsVisible) return false;
            ContainerScreenUI container = Resolve(ref _cachedContainer);
            if (container != null && container.IsVisible) return false;
            if (ConfirmModalUI.IsOpenAnywhere) return false;
            ReadingUI reading = Resolve(ref _cachedReading);
            if (reading != null && reading.IsVisible) return false;

            return true;
        }

        private static T Resolve<T>(ref T cached) where T : MonoBehaviour
        {
            if (cached != null) return cached;
            T[] all = FindObjectsByType<T>(FindObjectsInactive.Include);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                cached = all[i];
                return cached;
            }
            return null;
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Opens the pause menu when a game is active and no other blocking UI is open: builds
        /// the runtime panel if needed, freezes Time.timeScale, shows the card and refreshes it.
        /// Returns false (and changes nothing) when blocked or when no panel could be built.
        /// </summary>
        public bool Open()
        {
            if (IsVisible)
            {
                Refresh();
                return true;
            }
            if (!CanOpen()) return false;
            EnsureUi();
            if (panelRoot == null) return false;
            _selected = PauseMenuFormat.ResumeIndex;
            _controlsPageOpen = false;
            _feedback = "";
            _feedbackOk = true;
            _feedbackMuted = false;
            IsVisible = true;
            if (freezeTimeWhileOpen)
            {
                // Ada audit: remember whether another owner already held the freeze (SaveLoadUI pattern).
                _inheritedExternalOwner = UIScreenStack.ExternalTimeScaleOwner;
                _ownsTimeScale = true;
                UIScreenStack.ExternalTimeScaleOwner = true;   // this component holds Time.timeScale (stack must not fight it)
                Time.timeScale = 0f;
            }
            UiTransition.Activate(panelRoot);
            Refresh();
            UIScreenStack.Sync(this);
            return true;
        }

        /// <summary>Resumes: hides the card, clears the feedback, restores Time.timeScale = 1 and syncs UIScreenStack.</summary>
        public void Close()
        {
            IsVisible = false;
            _controlsPageOpen = false;
            _feedback = "";
            _feedbackMuted = false;
            ReleaseTimeScale();
            UiTransition.Deactivate(panelRoot);
            UIScreenStack.Sync(this);
        }

        /// <summary>Selects row `index`, clamped to 0..RowCount-1. Moving clears the feedback line.</summary>
        public void Select(int index)
        {
            int max = RowCount - 1;
            int next = index < 0 ? 0 : (index > max ? max : index);
            if (next != _selected)
            {
                _selected = next;
                _feedback = "";
                _feedbackMuted = false;
            }
            if (IsVisible) Refresh();
        }

        /// <summary>Moves the selection by delta with wrap-around (W/S, Up/Down, mouse hover).</summary>
        public void MoveSelection(int delta)
        {
            int next = PauseMenuFormat.NextIndex(_selected, delta, RowCount);
            if (next != _selected)
            {
                _selected = next;
                _feedback = "";
                _feedbackMuted = false;
            }
            if (IsVisible) Refresh();
        }

        /// <summary>
        /// Enter / click on the selected row: 0 Resume (Close), 1 Save Game, 2 Load Game, 3 Settings,
        /// 4 Return to Main Menu, 5 Quit, 6 Controls (OpenControlsPage). While the Controls page is
        /// open, Confirm acts as Back (CloseControlsPage). Returns false when the menu is not open.
        /// </summary>
        public bool Confirm()
        {
            if (!IsVisible) return false;
            if (_controlsPageOpen)
            {
                CloseControlsPage();
                return true;
            }
            switch (_selected)
            {
                case PauseMenuFormat.ResumeIndex:
                    Close();
                    return true;
                case PauseMenuFormat.SaveIndex:
                    SaveGame();
                    return true;
                case PauseMenuFormat.LoadIndex:
                    ActLoadGame();
                    return true;
                case PauseMenuFormat.SettingsIndex:
                    ActSettings();
                    return true;
                case PauseMenuFormat.QuitToTitleIndex:
                    QuitToTitle();
                    return true;
                case PauseMenuFormat.QuitGameIndex:
                    return ActQuitGame();
                case PauseMenuFormat.ControlsIndex:
                    return OpenControlsPage();
                default:
                    return false;
            }
        }

        /// <summary>
        /// Controls page (row 6): hides the seven row pills, main title/subtitle, feedback, hint and
        /// legend and shows PAUSE_ControlsPage on the same card (title "CONTROLS", grouped keybind
        /// body, "[Esc] / Back" button). Time.timeScale stays 0; IsVisible / ScreenId are unchanged.
        /// Returns false when the pause menu is closed or no card could host the page.
        /// </summary>
        public bool OpenControlsPage()
        {
            if (!IsVisible) return false;
            EnsureControlsPage();
            if (controlsPageRoot == null) return false;
            _controlsPageOpen = true;
            _feedback = "";
            _feedbackMuted = false;
            Refresh();
            return true;
        }

        /// <summary>
        /// Returns from the Controls page to the pause rows (Esc / Back button). Never resumes or
        /// closes the pause menu; the previously selected row (Controls) stays selected.
        /// </summary>
        public void CloseControlsPage()
        {
            if (!_controlsPageOpen) return;
            _controlsPageOpen = false;
            if (IsVisible) Refresh();
        }

        /// <summary>
        /// Load Game row: calls LoadHandler when wired (true = the hook opened the Load / save-slot
        /// screen; the pause menu stays as is and the hook decides what happens next). When the
        /// hook is null, returns false or throws: muted feedback "No saves yet." and returns false.
        /// </summary>
        public bool ActLoadGame()
        {
            return RunRowHook(LoadHandler, PauseMenuFormat.NoSavesLine);
        }

        /// <summary>
        /// Settings row: calls SettingsHandler when wired (true = the hook opened the Settings
        /// modal). When the hook is null, returns false or throws: muted feedback
        /// "Settings unavailable." and returns false.
        /// </summary>
        public bool ActSettings()
        {
            return RunRowHook(SettingsHandler, PauseMenuFormat.SettingsUnavailableLine);
        }

        private bool RunRowHook(Func<bool> hook, string unavailableLine)
        {
            bool handled = false;
            if (hook != null)
            {
                try { handled = hook(); }
                catch (Exception) { handled = false; }
            }
            if (!handled)
            {
                _feedback = unavailableLine ?? "";
                _feedbackOk = false;
                _feedbackMuted = true;
                if (IsVisible) Refresh();
                return false;
            }
            _feedback = "";
            _feedbackOk = true;
            _feedbackMuted = false;
            if (IsVisible) Refresh();
            return true;
        }

        /// <summary>
        /// Save Game: GameManager.Instance.SaveNow(). Stays open. Feedback is "Saved · Day N,
        /// HH:00" on success, "Save failed — &lt;SaveSystem.LastError&gt;" otherwise. Returns the
        /// Core result.
        /// </summary>
        public bool SaveGame()
        {
            GameManager gm = GameManager.Instance;
            bool ok = false;
            string error = "";
            if (gm == null || gm.State == null) error = "no active game";
            else if (gm.SaveSystem == null) error = "no save system";
            else
            {
                try { ok = gm.SaveNow(); }
                catch (Exception ex) { ok = false; error = ex.Message; }
                if (!ok && error.Length == 0) error = gm.SaveSystem.LastError ?? "";
            }

            _feedbackOk = ok;
            _feedbackMuted = false;
            if (ok)
            {
                int day = 1, hour = 0;
                if (gm.Config != null)
                {
                    day = GameClock.DayOf(gm.State.tickIndex, gm.Config);
                    hour = GameClock.HourOf(gm.State.tickIndex, gm.Config);
                }
                _feedback = PauseMenuFormat.SavedLine(day, hour);
            }
            else
            {
                _feedback = PauseMenuFormat.SaveFailedLine(error);
            }
            if (IsVisible) Refresh();
            return ok;
        }

        /// <summary>
        /// Quit to Title: best-effort SaveNow(), Close() (timeScale back to 1), then the same path
        /// EndingUI.ReturnToTitle uses — GameManager.NewGame() resets the run and the scene's
        /// TitleScreenUI is shown again. No scene reload is invented.
        /// </summary>
        public void QuitToTitle()
        {
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State != null && gm.SaveSystem != null)
            {
                try { gm.SaveNow(); }
                catch (Exception) { }
            }
            Close();
            if (gm != null) gm.NewGame();
            TitleScreenUI[] titles = FindObjectsByType<TitleScreenUI>(FindObjectsInactive.Include);
            for (int i = 0; i < titles.Length; i++)
            {
                if (titles[i] == null) continue;
                titles[i].Show();
                break;
            }
            Action hook = AfterQuitToTitleHook;
            if (hook != null) hook();
        }

        /// <summary>
        /// T-56: Quit Game row — asks ConfirmModalUI first ("Quit to desktop?", danger: true,
        /// default Cancel, onConfirm = QuitGame). Returns true while the confirm is open; returns
        /// false when the menu is closed or another confirm is already up (QuitGame is not called).
        /// </summary>
        public bool ActQuitGame()
        {
            if (!IsVisible) return false;
            return ConfirmModalUI.Ask(PauseMenuFormat.QuitGameConfirmTitle, PauseMenuFormat.QuitGameConfirmMessage,
                PauseMenuFormat.QuitGameConfirmLabel, QuitGame, true);
        }

        /// <summary>Quit Game (the confirmed action): QuitHandler (test seam) when set, else EditorApplication.isPlaying = false / Application.Quit().</summary>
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

        // ------------------------------------------------------------------ wiring (prefab builder / tests)

        /// <summary>Programmatic wiring for the optional PAUSE_* prefab nodes (same slots as the serialized fields).</summary>
        public void Wire(GameObject panel, Image frame, Text kicker, Text title, Text subtitle,
            Button[] buttons, Image[] images, Text[] labels, Text feedback, Text hint)
        {
            panelRoot = panel;
            frameImage = frame;
            kickerText = kicker;
            titleText = title;
            subtitleText = subtitle;
            rowButtons = buttons ?? new Button[0];
            rowImages = images ?? new Image[0];
            rowLabels = labels ?? new Text[0];
            feedbackText = feedback;
            hintText = hint;
            _rowActions = null;
            _buttonsBound = false;
            BindButtons();
            if (!IsVisible) UiTransition.Deactivate(panelRoot);
        }

        /// <summary>True once the runtime panel was built by BuildRuntimePanel (tests / builder read-out).</summary>
        public bool UsesRuntimePanel { get { return _runtimeBuilt; } }

        // ------------------------------------------------------------------ runtime-built panel

        /// <summary>
        /// Builds PAUSE_Panel in code under `parent` (default this.transform): full-screen dimmer
        /// + 760x760 card (+ ui_outline_16 outline) + PAUSE_Kicker / PAUSE_Title / PAUSE_Subtitle
        /// + PAUSE_Row_1..6 (Button + Image + PAUSE_Row_n_Label) + PAUSE_Feedback + PAUSE_Controls_Headers +
        /// PAUSE_Controls + PAUSE_Hint.
        /// Fills the serialized fields so Refresh()/BindButtons work exactly as with a prefab.
        /// Idempotent.
        /// </summary>
        public void BuildRuntimePanel(Transform parent)
        {
            if (_runtimeBuilt && panelRoot != null) return;
            Transform root = parent != null ? parent : transform;

            GameObject panel = UiKit.NewUiObject(RuntimePanelName, root);
            panelRoot = panel;
            UiKit.Stretch(UiKit.RectOf(panel));

            // Full-screen dimmer: raycast target, blocks pointer input to the world and the HUD underneath.
            UiKit.MakeStretchedImage(panel.transform, "PAUSE_Dimmer", null, UiKit.Dim, true);

            // Card 760 x 760 centered (7 rows + the five-line sectioned controls legend), with the rounded outline overlay.
            frameImage = UiKit.MakeSizedImage(panel.transform, "PAUSE_Frame", UiKit.Round16(), UiKit.PanelOpaque,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 760f, 760f, true);
            Transform frame = frameImage.transform;
            UiKit.MakeSizedImage(frame, "PAUSE_Outline", UiKit.Outline16(), UiKit.Line,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 760f, 760f, false);

            kickerText = UiKit.MakeText(frame, "PAUSE_Kicker", PauseMenuFormat.Kicker, 18, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0.5f, 1f, 0.5f, 1f, 0f, -36f, 660f, 26f);
            titleText = UiKit.MakeText(frame, "PAUSE_Title", PauseMenuFormat.Title, 40, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0.5f, 1f, 0.5f, 1f, 0f, -62f, 660f, 54f);
            subtitleText = UiKit.MakeText(frame, "PAUSE_Subtitle", "", 19, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0.5f, 1f, 0.5f, 1f, 0f, -116f, 660f, 26f);

            rowButtons = new Button[RowCount];
            rowImages = new Image[RowCount];
            rowLabels = new Text[RowCount];
            for (int i = 0; i < RowCount; i++)
            {
                string node = "PAUSE_Row_" + (i + 1);
                // 7 rows at 56 px steps from -148: row 7 spans -484..-536, 4 px above the feedback
                // band (-540..-566); legend stays at -584..-692 and PAUSE_Hint at bottom y 22.
                float y = -148f - i * 56f;
                Image rowImg = UiKit.MakeSizedImage(frame, node, UiKit.Round8(), UiKit.Panel2, 0.5f, 1f, 0.5f, 1f, 0f, y, 520f, 52f, true);
                Button btn = rowImg.gameObject.AddComponent<Button>();
                Text label = UiKit.MakeText(rowImg.transform, node + "_Label", PauseMenuFormat.RowLabel(i), 21, UiKit.Cream, true, TextAnchor.MiddleCenter,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                UiKit.Stretch(UiKit.RectOf(label.gameObject), 16f, 4f, 16f, 4f);
                ApplyNoOverflow(label);   // single line, Truncate (fits the 520x52 pill incl. "Controls")
                PauseRowHover hover = rowImg.gameObject.AddComponent<PauseRowHover>();
                hover.owner = this;
                hover.index = i;
                rowImages[i] = rowImg;
                rowButtons[i] = btn;
                rowLabels[i] = label;
            }

            feedbackText = UiKit.MakeText(frame, "PAUSE_Feedback", "", 18, UiKit.Green, true, TextAnchor.MiddleCenter,
                0.5f, 1f, 0.5f, 1f, 0f, -540f, 660f, 26f);
            // Controls legend: two aligned columns, 5 lines at 16 px lineSpacing 1.1 (~101 px) inside a
            // 108 px tall band at top-origin y -584..-692 — below the feedback band (-540..-566) and
            // clearing PAUSE_Hint (top-origin -712..-738 in the 760 card) by 20 px. Header column:
            // left -218, 100 px wide (widest "MOVEMENT" 92.5 px). Entries column: left -104, 420 px
            // wide (widest row 326.7 px), 14 px gutter. Horizontal Overflow (no wrap); both left-aligned
            // with the same font size so the five lines stay row-aligned.
            controlsHeadersText = UiKit.MakeText(frame, "PAUSE_Controls_Headers", PauseMenuFormat.LegendHeaders, 16, UiKit.Amber, true, TextAnchor.UpperLeft,
                0.5f, 1f, 0f, 1f, -218f, -584f, 100f, 108f);
            controlsHeadersText.lineSpacing = 1.1f;
            controlsText = UiKit.MakeText(frame, "PAUSE_Controls", PauseMenuFormat.LegendEntries, 16, UiKit.Muted, false, TextAnchor.UpperLeft,
                0.5f, 1f, 0f, 1f, -104f, -584f, 420f, 108f);
            controlsText.lineSpacing = 1.1f;
            hintText = UiKit.MakeText(frame, "PAUSE_Hint", PauseMenuFormat.Hint, 17, UiKit.Muted, false, TextAnchor.MiddleCenter,
                0.5f, 0f, 0.5f, 0f, 0f, 22f, 660f, 26f);
            EnsureControlsPage();

            _runtimeBuilt = true;
            _rowActions = null;
            _buttonsBound = false;
            BindButtons();
            UiTransition.Deactivate(panelRoot);
        }

        // ------------------------------------------------------------------ controls page (row 6)

        /// <summary>
        /// Builds the dedicated Controls page under the card (PAUSE_Frame) once: PAUSE_ControlsPage
        /// (stretched root) -> PAUSE_ControlsPage_Title ("CONTROLS") + PAUSE_ControlsPage_Body
        /// (rich-text grouped sections, Wrap + Truncate, RectMask2D) + PAUSE_ControlsPage_Back
        /// (ui_pill Button, "[Esc] / Back"). No new sprites; idempotent; needs a frameImage.
        /// </summary>
        private void EnsureControlsPage()
        {
            if (controlsPageRoot != null) return;
            if (frameImage == null) return;
            Transform frame = frameImage.transform;

            controlsPageRoot = UiKit.NewUiObject("PAUSE_ControlsPage", frame);
            UiKit.Stretch(UiKit.RectOf(controlsPageRoot));

            controlsPageTitleText = UiKit.MakeText(controlsPageRoot.transform, "PAUSE_ControlsPage_Title", PauseMenuFormat.ControlsPageTitle, 40, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0.5f, 1f, 0.5f, 1f, 0f, -62f, 660f, 54f);
            ApplyNoOverflow(controlsPageTitleText);

            // Body: top-centre, 640x520 from -140 to -660; the Back pill starts at -690 (760-22-48),
            // so the body clears it by 30 px. Text = PauseMenuFormat.ControlsPageRichText().
            controlsPageBodyText = UiKit.MakeText(controlsPageRoot.transform, "PAUSE_ControlsPage_Body", PauseMenuFormat.ControlsPageRichText(), 17, UiKit.Cream, false, TextAnchor.UpperLeft,
                0.5f, 1f, 0.5f, 1f, 0f, -140f, 640f, 520f, true);
            controlsPageBodyText.lineSpacing = 1.05f;
            ApplyNoOverflow(controlsPageBodyText);
            if (controlsPageBodyText.gameObject.GetComponent<RectMask2D>() == null)
                controlsPageBodyText.gameObject.AddComponent<RectMask2D>();

            Image backImg = UiKit.MakeSizedImage(controlsPageRoot.transform, "PAUSE_ControlsPage_Back", UiKit.Pill(), UiKit.Panel2,
                0.5f, 0f, 0.5f, 0f, 0f, 22f, 240f, 48f, true);
            controlsPageBackButton = backImg.gameObject.AddComponent<Button>();
            controlsPageBackLabel = UiKit.MakeText(backImg.transform, "PAUSE_ControlsPage_Back_Label", PauseMenuFormat.ControlsPageBackLabel, 19, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(controlsPageBackLabel.gameObject));
            ApplyNoOverflow(controlsPageBackLabel);
            controlsPageRoot.SetActive(false);
            BindBackButton();
        }

        /// <summary>
        /// Explicit overflow on the Texts built here: HorizontalWrapMode.Wrap (never Overflow) +
        /// VerticalWrapMode.Truncate (never Overflow), so a line that does not fit its rect is
        /// clipped inside the card/row instead of spilling out.
        /// </summary>
        private static void ApplyNoOverflow(Text text)
        {
            if (text == null) return;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private void BindBackButton()
        {
            if (controlsPageBackButton == null) return;
            if (_controlsBackAction == null) _controlsBackAction = delegate { CloseControlsPage(); };
            controlsPageBackButton.onClick.RemoveListener(_controlsBackAction);
            controlsPageBackButton.onClick.AddListener(_controlsBackAction);
        }

        /// <summary>Shows the Controls page and hides the main-card nodes (or the reverse) inside the same card.</summary>
        private void ApplyPageState()
        {
            bool page = _controlsPageOpen && controlsPageRoot != null;
            SetActiveSafe(controlsPageRoot, page);
            if (page)
            {
                SetText(controlsPageTitleText, PauseMenuFormat.ControlsPageTitle);
                SetText(controlsPageBodyText, PauseMenuFormat.ControlsPageRichText());
                SetText(controlsPageBackLabel, PauseMenuFormat.ControlsPageBackLabel);
            }
            for (int i = 0; i < RowCount; i++)
            {
                Button b = RowButton(i);
                if (b != null) SetActiveSafe(b.gameObject, !page);
                else
                {
                    Image img = RowImage(i);
                    if (img != null) SetActiveSafe(img.gameObject, !page);
                }
            }
            SetActiveSafe(titleText != null ? titleText.gameObject : null, !page);
            SetActiveSafe(subtitleText != null ? subtitleText.gameObject : null, !page);
            SetActiveSafe(feedbackText != null ? feedbackText.gameObject : null, !page && _feedback.Length > 0);
            SetActiveSafe(hintText != null ? hintText.gameObject : null, !page);
            SetActiveSafe(controlsHeadersText != null ? controlsHeadersText.gameObject : null, !page);
            SetActiveSafe(controlsText != null ? controlsText.gameObject : null, !page);
        }

        // ------------------------------------------------------------------ internals

        private void EnsureUi()
        {
            if (panelRoot != null)
            {
                if (rowButtons != null && rowButtons.Length > 0 && rowButtons.Length < RowCount && !_warnedRowCount)
                {
                    _warnedRowCount = true;
                    Debug.LogWarning("PauseMenuUI: wired panel has " + rowButtons.Length + " row(s) but the pause menu has "
                        + RowCount + " (PAUSE_Row_1..7). Missing rows are skipped; rebuild the prefab or leave the panel unwired for the runtime 7-row panel.");
                }
                BindButtons();
                return;
            }
            if (!buildRuntimePanelWhenMissing) return;
            if (!_runtimeBuilt) BuildRuntimePanel(transform);
        }

        private void Refresh()
        {
            if (panelRoot == null) return;
            if (frameImage != null) UiKit.Style(frameImage, UiKit.Round16(), UiKit.PanelOpaque, true);
            SetText(kickerText, PauseMenuFormat.Kicker);
            SetText(titleText, PauseMenuFormat.Title);
            SetText(subtitleText, LocationLine());
            SetText(hintText, PauseMenuFormat.Hint);
            SetText(controlsHeadersText, PauseMenuFormat.LegendHeaders);
            SetText(controlsText, PauseMenuFormat.LegendEntries);
            SetText(feedbackText, _feedback);
            if (feedbackText != null)
            {
                feedbackText.color = _feedbackMuted ? UiKit.Muted : (_feedbackOk ? UiKit.Green : UiKit.Red);
                SetActiveSafe(feedbackText.gameObject, _feedback.Length > 0);
            }
            for (int i = 0; i < RowCount; i++)
            {
                bool selected = i == _selected;
                Text label = RowLabel(i);
                if (label != null)
                {
                    SetText(label, PauseMenuFormat.RowLabel(i));
                    label.color = selected ? UiKit.Ink : UiKit.Cream;
                }
                Image img = RowImage(i);
                if (img != null) UiKit.Style(img, UiKit.Round8(), selected ? UiKit.Amber : UiKit.Panel2, true);
            }
            ApplyPageState();
        }

        private string LocationLine()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Config == null) return "";
            int day = GameClock.DayOf(gm.State.tickIndex, gm.Config);
            int hour = GameClock.HourOf(gm.State.tickIndex, gm.Config);
            string city = gm.State.player != null ? gm.CityName(gm.State.player.currentCityId) : "";
            return PauseMenuFormat.LocationLine(day, hour, city);
        }

        private PhoneController OpenPhone()
        {
            PhoneController phone = Resolve(ref _cachedPhone);
            return phone != null && phone.IsOpen ? phone : null;
        }

        private void ReleaseTimeScale()
        {
            if (!_ownsTimeScale) return;
            _ownsTimeScale = false;
            bool inherited = _inheritedExternalOwner;
            _inheritedExternalOwner = false;
            if (inherited && UIScreenStack.ExternalTimeScaleOwner && UIScreenStack.AnyOtherPausingScreen(this))
            {
                // Another owner below (SaveLoadUI / SettingsUI / ...) already held the freeze: leave the flag + timeScale to it.
                return;
            }
            // Own hold, or the inherited owner closed first: clear the flag and hand timeScale back.
            // Close()'s Sync(this) re-applies 0 when another Meta/System screen is still open.
            UIScreenStack.ExternalTimeScaleOwner = false;
            Time.timeScale = 1f;
        }

        private Button RowButton(int i)
        {
            return rowButtons != null && i >= 0 && i < rowButtons.Length ? rowButtons[i] : null;
        }

        private Image RowImage(int i)
        {
            if (rowImages != null && i >= 0 && i < rowImages.Length && rowImages[i] != null) return rowImages[i];
            Button b = RowButton(i);
            return b != null ? b.GetComponent<Image>() : null;
        }

        private Text RowLabel(int i)
        {
            return rowLabels != null && i >= 0 && i < rowLabels.Length ? rowLabels[i] : null;
        }

        private void OnRowClicked(int index)
        {
            Select(index);
            Confirm();
        }

        private void BindButtons()
        {
            if (_buttonsBound) return;
            if (rowButtons != null)
            {
                if (_rowActions == null || _rowActions.Length != rowButtons.Length) _rowActions = new UnityAction[rowButtons.Length];
                for (int i = 0; i < rowButtons.Length; i++)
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
            BindBackButton();
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (controlsPageBackButton != null && _controlsBackAction != null)
                controlsPageBackButton.onClick.RemoveListener(_controlsBackAction);
            if (rowButtons == null || _rowActions == null) return;
            for (int i = 0; i < rowButtons.Length && i < _rowActions.Length; i++)
            {
                if (rowButtons[i] != null && _rowActions[i] != null) rowButtons[i].onClick.RemoveListener(_rowActions[i]);
            }
        }

        private static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }

    /// <summary>
    /// Pointer hover on a PAUSE_Row_n pill selects that row (EventSystem). Added by
    /// PauseMenuUI.BuildRuntimePanel; wired prefab rows can add it or rely on clicks only.
    /// </summary>
    public sealed class PauseRowHover : MonoBehaviour, IPointerEnterHandler
    {
        public PauseMenuUI owner;
        public int index;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner != null) owner.Select(index);
        }
    }
}
