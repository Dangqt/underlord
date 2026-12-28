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
    /// + 760x620 card #14110F a0.96 (ui_round_16) + ui_outline_16 outline; kicker "PAUSED" amber,
    /// title "Take a breath." cream, subtitle "Day N · HH:00 · City" muted; 4 pill rows 520x62
    /// (ui_round_8): Resume, Save Game, Quit to Title, Quit Game — selected row amber fill + dark
    /// ink text, others panel-2 + cream; feedback line (green saved / red error); hint
    /// "[W/S] Select · [Enter] Confirm · [Esc] Resume". Legacy keys while open: W/S or Up/Down
    /// move (wrap), Enter / KeypadEnter / Space / E confirm, Esc resume. Mouse: hover selects a
    /// row (PauseRowHover), click selects + confirms (Button.onClick).
    ///
    /// Actions:
    ///   Resume        Close().
    ///   Save Game     GameManager.Instance.SaveNow() (stays open): feedback "Saved · Day N, HH:00"
    ///                 or "Save failed — &lt;SaveSystem.LastError&gt;" (feedback clears on selection move).
    ///   Quit to Title best-effort SaveNow(), Close() (timeScale 1), then the same path EndingUI.
    ///                 ReturnToTitle uses: GameManager.NewGame() (resets the run, raises
    ///                 StateReplaced) and the scene TitleScreenUI.Show(). No scene reload.
    ///   Quit Game     QuitHandler when set (test seam), else EditorApplication.isPlaying = false
    ///                 in the Editor, Application.Quit() in a build.
    ///
    /// Public: IsVisible, Open(), Close(), Select(int), Confirm(), SelectedIndex, Feedback,
    /// plus CanOpen(), MoveSelection(int), SaveGame(), QuitToTitle(), QuitGame(), Wire(...).
    /// </summary>
    public sealed class PauseMenuUI : MonoBehaviour
    {
        public const string RuntimePanelName = "PAUSE_Panel";
        public const int RowCount = PauseMenuFormat.RowCount;   // Resume, Save Game, Quit to Title, Quit Game

        [Header("Panel nodes (optional — leave empty to build the panel in code)")]
        [Tooltip("PAUSE_Panel (full-screen root: dimmer + card). Empty = built at runtime on Open().")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Image frameImage;          // PAUSE_Frame (760x620 card, ui_round_16)
        [SerializeField] private Text kickerText;           // PAUSE_Kicker ("PAUSED")
        [SerializeField] private Text titleText;            // PAUSE_Title ("Take a breath.")
        [SerializeField] private Text subtitleText;         // PAUSE_Subtitle ("Day N · HH:00 · City")
        [SerializeField] private Button[] rowButtons = new Button[0];   // PAUSE_Row_1..4
        [SerializeField] private Image[] rowImages = new Image[0];      // the row pill Image (optional; else the Button's Image)
        [SerializeField] private Text[] rowLabels = new Text[0];        // PAUSE_Row_n_Label
        [SerializeField] private Text feedbackText;         // PAUSE_Feedback
        [SerializeField] private Text hintText;             // PAUSE_Hint

        [Header("Behaviour")]
        [Tooltip("When no serialized nodes are assigned, build PAUSE_Panel in code on Open().")]
        [SerializeField] private bool buildRuntimePanelWhenMissing = true;
        [Tooltip("Set Time.timeScale = 0 while open and restore 1 on close / disable / destroy.")]
        [SerializeField] private bool freezeTimeWhileOpen = true;

        /// <summary>Test seam: when set, Quit Game invokes this instead of Application.Quit(). Reset to null after use.</summary>
        public static Action QuitHandler;

        /// <summary>Test seam: invoked after Quit to Title saved, closed, reset the run and re-showed the title.</summary>
        public static Action AfterQuitToTitleHook;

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
        private bool _blockedLastFrame;
        private UnityAction[] _rowActions;
        private bool _buttonsBound;
        private bool _runtimeBuilt;
        private bool _ownsTimeScale;
        private int _selected;
        private string _feedback = "";
        private bool _feedbackOk = true;

        /// <summary>True while the pause card is on screen (read by WorldTicker.pauseWhileOpen).</summary>
        public bool IsVisible { get; private set; }

        /// <summary>Selected row 0..3 (0 Resume, 1 Save Game, 2 Quit to Title, 3 Quit Game).</summary>
        public int SelectedIndex { get { return _selected; } }

        /// <summary>Last Save feedback ("Saved · Day N, HH:00" / "Save failed — …"); "" when clean.</summary>
        public string Feedback { get { return _feedback; } }

        /// <summary>True when the feedback line is an error (red).</summary>
        public bool FeedbackIsError { get { return _feedback.Length > 0 && !_feedbackOk; } }

        /// <summary>True while this component is holding Time.timeScale at 0 (cleared on Close / OnDisable / OnDestroy).</summary>
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            BindButtons();
            if (!IsVisible) SetActiveSafe(panelRoot, false);
        }

        private void OnDisable()
        {
            UnbindButtons();
            IsVisible = false;
            _feedback = "";
            ReleaseTimeScale();
            SetActiveSafe(panelRoot, false);
        }

        private void OnDestroy()
        {
            ReleaseTimeScale();
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (IsVisible)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) { Close(); _blockedLastFrame = false; return; }
                if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { MoveSelection(-1); return; }
                if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { MoveSelection(1); return; }
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E))
                    Confirm();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                PhoneController phone = OpenPhone();
                if (phone != null)
                {
                    // Phone first: Esc closes the phone and never opens the pause menu in the same press.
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
            _blockedLastFrame = !CanOpen();
#endif
        }

        /// <summary>
        /// Esc while closed: close the open phone first (phone owns the key while it is up), else
        /// open the pause menu when CanOpen() allows it.
        /// </summary>
        private void HandleEscape()
        {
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
            _feedback = "";
            _feedbackOk = true;
            IsVisible = true;
            if (freezeTimeWhileOpen)
            {
                _ownsTimeScale = true;
                Time.timeScale = 0f;
            }
            SetActiveSafe(panelRoot, true);
            Refresh();
            return true;
        }

        /// <summary>Resumes: hides the card, clears the feedback and restores Time.timeScale = 1.</summary>
        public void Close()
        {
            IsVisible = false;
            _feedback = "";
            ReleaseTimeScale();
            SetActiveSafe(panelRoot, false);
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
            }
            if (IsVisible) Refresh();
        }

        /// <summary>
        /// Enter / click on the selected row: 0 Resume (Close), 1 Save Game, 2 Quit to Title,
        /// 3 Quit Game. Returns false when the menu is not open.
        /// </summary>
        public bool Confirm()
        {
            if (!IsVisible) return false;
            switch (_selected)
            {
                case PauseMenuFormat.ResumeIndex:
                    Close();
                    return true;
                case PauseMenuFormat.SaveIndex:
                    SaveGame();
                    return true;
                case PauseMenuFormat.QuitToTitleIndex:
                    QuitToTitle();
                    return true;
                case PauseMenuFormat.QuitGameIndex:
                    QuitGame();
                    return true;
                default:
                    return false;
            }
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

        /// <summary>Quit Game: QuitHandler (test seam) when set, else EditorApplication.isPlaying = false / Application.Quit().</summary>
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
            if (!IsVisible) SetActiveSafe(panelRoot, false);
        }

        /// <summary>True once the runtime panel was built by BuildRuntimePanel (tests / builder read-out).</summary>
        public bool UsesRuntimePanel { get { return _runtimeBuilt; } }

        // ------------------------------------------------------------------ runtime-built panel

        /// <summary>
        /// Builds PAUSE_Panel in code under `parent` (default this.transform): full-screen dimmer
        /// + 760x620 card (+ ui_outline_16 outline) + PAUSE_Kicker / PAUSE_Title / PAUSE_Subtitle
        /// + PAUSE_Row_1..4 (Button + Image + PAUSE_Row_n_Label) + PAUSE_Feedback + PAUSE_Hint.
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

            // Card 760 x 620 centered, with the rounded outline overlay.
            frameImage = UiKit.MakeSizedImage(panel.transform, "PAUSE_Frame", UiKit.Round16(), UiKit.PanelOpaque,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 760f, 620f, true);
            Transform frame = frameImage.transform;
            UiKit.MakeSizedImage(frame, "PAUSE_Outline", UiKit.Outline16(), UiKit.Line,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 760f, 620f, false);

            kickerText = UiKit.MakeText(frame, "PAUSE_Kicker", PauseMenuFormat.Kicker, 20, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0.5f, 1f, 0.5f, 1f, 0f, -46f, 660f, 28f);
            titleText = UiKit.MakeText(frame, "PAUSE_Title", PauseMenuFormat.Title, 44, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0.5f, 1f, 0.5f, 1f, 0f, -78f, 660f, 58f);
            subtitleText = UiKit.MakeText(frame, "PAUSE_Subtitle", "", 20, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0.5f, 1f, 0.5f, 1f, 0f, -142f, 660f, 28f);

            rowButtons = new Button[RowCount];
            rowImages = new Image[RowCount];
            rowLabels = new Text[RowCount];
            for (int i = 0; i < RowCount; i++)
            {
                string node = "PAUSE_Row_" + (i + 1);
                float y = -196f - i * 74f;
                Image rowImg = UiKit.MakeSizedImage(frame, node, UiKit.Round8(), UiKit.Panel2, 0.5f, 1f, 0.5f, 1f, 0f, y, 520f, 62f, true);
                Button btn = rowImg.gameObject.AddComponent<Button>();
                Text label = UiKit.MakeText(rowImg.transform, node + "_Label", PauseMenuFormat.RowLabel(i), 22, UiKit.Cream, true, TextAnchor.MiddleCenter,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                UiKit.Stretch(UiKit.RectOf(label.gameObject), 16f, 4f, 16f, 4f);
                PauseRowHover hover = rowImg.gameObject.AddComponent<PauseRowHover>();
                hover.owner = this;
                hover.index = i;
                rowImages[i] = rowImg;
                rowButtons[i] = btn;
                rowLabels[i] = label;
            }

            feedbackText = UiKit.MakeText(frame, "PAUSE_Feedback", "", 19, UiKit.Green, true, TextAnchor.MiddleCenter,
                0.5f, 1f, 0.5f, 1f, 0f, -506f, 660f, 28f);
            hintText = UiKit.MakeText(frame, "PAUSE_Hint", PauseMenuFormat.Hint, 16, UiKit.Muted, false, TextAnchor.MiddleCenter,
                0.5f, 0f, 0.5f, 0f, 0f, 26f, 660f, 24f);

            _runtimeBuilt = true;
            _rowActions = null;
            _buttonsBound = false;
            BindButtons();
            SetActiveSafe(panelRoot, false);
        }

        // ------------------------------------------------------------------ internals

        private void EnsureUi()
        {
            if (panelRoot != null)
            {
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
            SetText(feedbackText, _feedback);
            if (feedbackText != null)
            {
                feedbackText.color = _feedbackOk ? UiKit.Green : UiKit.Red;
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
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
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
