using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 1/4 Settings menu (UI four-phase plan: tabbed modal — Video / Audio / Controls / Access). Self-building
    /// runtime uGUI panel in the PauseMenuUI / CharacterSelectUI style: no prefab nodes required; put the
    /// component on the always-active HUD_Canvas root (next to PauseMenuUI) or anywhere on a Canvas and call
    /// Open() — PauseMenuUI.SettingsHandler = () => SettingsUI.Instance.Open() (handoff: main/Rocco).
    ///
    /// Panel (built once in code by BuildRuntimePanel, shown on Open): full-screen dimmer (raycast target)
    /// + 960x640 card (ui_round_16) with ui_outline_16 frame, title "SETTINGS", a 4-tab strip (Video / Audio /
    /// Controls / Access; active tab = amber pill + ink text), up to 4 rows (SETTINGS_Row_1..4: ui_round_8 background,
    /// ui_outline_16 selection highlight, label, value text + ◀ ▶ stepper buttons for Choice/Slider rows, or an
    /// On/Off pill for Toggle rows), feedback line ("Saved.") and the footer hint. All copy comes from
    /// SettingsFormat / GameSettingsRules (Scripts/Gameplay/Economy/SettingsFormat.cs), all values from
    /// GameSettings (PlayerPrefs + Apply).
    ///
    /// Tabs and rows (SettingsFormat): Video — Resolution, Fullscreen, FPS Cap, PS1 Crunch; Audio — Master,
    /// SFX, Music, Ambience; Controls — Mouse Sensitivity, Invert Y, FOV; Access (Phase 4) — Subtitle Size
    /// (Small 80% / Normal 100% / Large 125% / XL 150%), HUD Scale (80%..120%), Camera Bob (On/Off),
    /// Sweet-Spot Mode (Standard / High contrast / Blue-yellow).
    ///
    /// Keys while open (legacy Input, inside #if ENABLE_LEGACY_INPUT_MANAGER): Esc closes (CloseToPauseHandler
    /// lets the pause menu reopen); Tab / E next tab, Q previous tab, 1 / 2 / 3 / 4 select Video / Audio / Controls / Access;
    /// W / S (or Up / Down) move the row (wrap); A / D (or Left / Right) adjust the selected row (-1 / +1);
    /// Enter / Space toggles a Toggle row (Confirm). Mouse: hover a row selects it (SettingsRowHover), click a
    /// tab to switch (Button), click ◀ / ▶ to step, click a Toggle pill (or a Toggle row) to flip; clicking a
    /// Choice/Slider row selects it.
    ///
    /// Behaviour: Open() calls GameSettings.Load() (PlayerPrefs -> clamped values -> Apply), resets to the
    /// Video tab / row 0, freezes Time.timeScale = 0 (owned via _ownsTimeScale; restored to 1 on Close /
    /// OnDisable / OnDestroy) and shows the panel. Every change (Adjust / Toggle / ResetToDefaults) applies
    /// live and saves: GameSettings.Apply() + GameSettings.Save(), then feedback "Saved.". Close() hides the
    /// panel, releases timeScale, raises OnClosed and invokes CloseToPauseHandler (when set) so a pause-menu
    /// host can return to Pause. No WorldState / GameManager access.
    ///
    /// UIScreenStack: SettingsUI implements IScreen (ScreenId "settings" — UIScreenRules classifies SettingsUI
    /// as Layer 3 System, SortOrder 10 above PauseMenuUI's 0). Register in OnEnable, Unregister in OnDisable /
    /// OnDestroy; Open()/Close() call UIScreenStack.Sync(this) and hold Time.timeScale through _ownsTimeScale
    /// with UIScreenStack.ExternalTimeScaleOwner set while holding (same contract as PauseMenuUI).
    /// Inherited timeScale owner (SaveLoadUI / ConfirmModalUI contract): Open() remembers whether
    /// ExternalTimeScaleOwner was already true (PauseMenuUI / SaveLoadUI / another Meta/System screen open
    /// underneath) in _inheritedExternalOwner; ReleaseTimeScale() then clears the flag + restores
    /// Time.timeScale = 1 only when Settings introduced the freeze — an inherited owner keeps the flag set
    /// and timeScale at 0 so the screen underneath stays paused. Input guard: Update ignores every legacy
    /// key while another screen is on top (UIScreenStack.IsTop(this) false, e.g. a ConfirmModalUI or
    /// SaveLoadUI over Settings) — the top screen receives the keys alone.
    ///
    /// Public: IsVisible, IsOpen, Tab, TabIndex, RowIndex, RowCount, Rows, Feedback, HoldsTimeScale,
    /// UsesRuntimePanel, PanelRoot; Open(), Close(), Select(tab, row), SelectTab(tab), MoveRow(delta),
    /// SwitchTab(delta), Adjust(delta), Confirm(), Toggle(), ResetToDefaults(), HoverRow(row),
    /// BuildRuntimePanel(parent), Instance, OnClosed, CloseToPauseHandler (+ IScreen members).
    /// </summary>
    public sealed class SettingsUI : MonoBehaviour, IScreen
    {
        public const string RuntimePanelName = "SETTINGS_Panel";
        /// <summary>Visible exit pill top-right of the card (same action as Esc): "Close".</summary>
        public const string CloseNodeName = "SETTINGS_Close";
        public const string CloseLabelNodeName = "SETTINGS_Close_Label";
        public const string SettingsScreenId = "settings";   // UIScreenRules sheet id (Layer 3 System)
        public const string FrameName = "SETTINGS_Frame";
        public const int MaxRows = 4;
        public const int TabButtonCount = 4;

        [Header("Behaviour")]
        [Tooltip("When no panel exists, build SETTINGS_Panel in code on Open().")]
        [SerializeField] private bool buildRuntimePanelWhenMissing = true;
        [Tooltip("Set Time.timeScale = 0 while open and restore 1 on close / disable / destroy.")]
        [SerializeField] private bool freezeTimeWhileOpen = true;

        /// <summary>Most recently opened / enabled SettingsUI (null after it is destroyed). Set lazily by Open().</summary>
        public static SettingsUI Instance { get; private set; }

        /// <summary>Raised at the end of Close() (after the panel is hidden and timeScale restored).</summary>
        public static Action OnClosed;

        /// <summary>
        /// Optional "return to pause" hook: invoked at the end of Close(); return true when the pause menu
        /// took over (e.g. PauseMenuUI.Open()). Null when the settings screen was opened from the title screen.
        /// </summary>
        public static Func<bool> CloseToPauseHandler;

        // ---- state ----
        private SettingsTab _tab = SettingsTab.Video;
        private int _row;
        private string _feedback = "";
        private SettingsRow[] _rows = new SettingsRow[0];
        private bool _ownsTimeScale;
        private bool _inheritedExternalOwner;
        private bool _runtimeBuilt;
        private bool _buttonsBound;

        // ---- built widgets ----
        private GameObject _panelRoot;
        private Image _frameImage;
        private Text _titleText;
        private Image[] _tabImages;
        private Button[] _tabButtons;
        private Text[] _tabLabels;
        private Image[] _rowImages;
        private Image[] _rowOutlines;
        private Button[] _rowButtons;
        private Text[] _rowLabels;
        private Text[] _rowValues;
        private Button[] _rowLeft;
        private Button[] _rowRight;
        private Image[] _toggleImages;
        private Button[] _toggleButtons;
        private Text[] _toggleTexts;
        private Text _feedbackText;
        private Text _hintText;

        private UnityAction[] _tabActions;
        private UnityAction[] _rowActions;
        private UnityAction[] _leftActions;
        private UnityAction[] _rightActions;
        private UnityAction[] _toggleActions;
        private Button _closeButton;
        private UnityAction _closeAction;

        // ---- read-only state (tests / hosts) ----
        /// <summary>True while the settings card is on screen (also honored by WorldTicker.pauseWhileOpen if appended).</summary>
        public bool IsVisible { get; private set; }
        public bool IsOpen { get { return IsVisible; } }
        public SettingsTab Tab { get { return _tab; } }
        public int TabIndex { get { return (int)_tab; } }
        public int RowIndex { get { return _row; } }
        public int RowCount { get { return _rows != null ? _rows.Length : 0; } }
        /// <summary>Rows of the current tab (SettingsFormat.RowsFor for the last refresh).</summary>
        public SettingsRow[] Rows { get { return _rows ?? new SettingsRow[0]; } }
        public string Feedback { get { return _feedback; } }
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }
        public bool UsesRuntimePanel { get { return _runtimeBuilt; } }
        public GameObject PanelRoot { get { return _panelRoot; } }

        // ------------------------------------------------------------------ lifecycle

        // ------------------------------------------------------------------ IScreen (UIScreenStack, layer 3 System)

        /// <summary>IScreen.ScreenId: "settings".</summary>
        public string ScreenId { get { return SettingsScreenId; } }
        /// <summary>IScreen.Layer: System (3) — cursor free, timeScale 0, map UI_System.</summary>
        public UILayer Layer { get { return UILayer.System; } }
        /// <summary>IScreen.BlocksWorldInput: the settings modal owns input while open.</summary>
        public bool BlocksWorldInput { get { return true; } }
        /// <summary>IScreen.PausesTime: the settings modal freezes the world (timeScale 0 via its own _ownsTimeScale).</summary>
        public bool PausesTime { get { return true; } }
        /// <summary>IScreen.InputMap: UI_System.</summary>
        public UIInputMap InputMap { get { return UIInputMap.UI_System; } }
        /// <summary>IScreen.SortOrder: 10 — sits above the Pause menu (0) inside the System layer when both are open.</summary>
        public int SortOrder { get { return 10; } }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            Instance = this;
            BindButtons();
            UIScreenStack.Register(this);
            if (!IsVisible) UiTransition.Deactivate(_panelRoot);
        }

        private void OnDisable()
        {
            UnbindButtons();
            IsVisible = false;
            _feedback = "";
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            UiTransition.Deactivate(_panelRoot);
        }

        private void OnDestroy()
        {
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            UIScreenStack.Apply(false);
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!IsVisible) return;
            if (UIScreenStack.ClosedThisFrame) return;   // a screen closed this frame owns the key (e.g. Esc closed a modal above)
            if (!IsTopScreen()) return;   // a ConfirmModalUI / SaveLoadUI / other screen above gets the keys alone
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.E)) { SwitchTab(1); return; }
            if (Input.GetKeyDown(KeyCode.Q)) { SwitchTab(-1); return; }
            if (Input.GetKeyDown(KeyCode.Alpha1)) { SelectTab(SettingsTab.Video); return; }
            if (Input.GetKeyDown(KeyCode.Alpha2)) { SelectTab(SettingsTab.Audio); return; }
            if (Input.GetKeyDown(KeyCode.Alpha3)) { SelectTab(SettingsTab.Controls); return; }
            if (Input.GetKeyDown(KeyCode.Alpha4)) { SelectTab(SettingsTab.Access); return; }
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { MoveRow(-1); return; }
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { MoveRow(1); return; }
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) { Adjust(-1); return; }
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) { Adjust(1); return; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) { Confirm(); return; }
#endif
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Opens the settings menu: builds the runtime panel if needed, loads the persisted settings
        /// (GameSettings.Load()), selects the Video tab / row 0, freezes time (owned) and shows the card.
        /// Returns false only when no panel could be built.
        /// </summary>
        public bool Open()
        {
            if (Instance == null) Instance = this;
            EnsureUi();
            if (_panelRoot == null) return false;
            GameSettings.Load();
            _tab = SettingsTab.Video;
            _row = 0;
            _feedback = "";
            _rows = SettingsFormat.RowsFor(_tab, GameSettings.Snapshot);
            IsVisible = true;
            if (freezeTimeWhileOpen && !_ownsTimeScale)
            {
                // Inherited-owner contract (SaveLoadUI / ConfirmModalUI): remember whether another screen
                // (e.g. PauseMenuUI) already holds ExternalTimeScaleOwner before we take the freeze.
                _inheritedExternalOwner = UIScreenStack.ExternalTimeScaleOwner;
                _ownsTimeScale = true;
                UIScreenStack.ExternalTimeScaleOwner = true;   // this component holds Time.timeScale (stack must not fight it)
                Time.timeScale = 0f;
            }
            UiTransition.Activate(_panelRoot);
            Refresh();
            UIScreenStack.Sync(this);
            return true;
        }

        /// <summary>Hides the card, clears the feedback, restores Time.timeScale = 1, raises OnClosed and CloseToPauseHandler.</summary>
        public void Close()
        {
            bool wasOpen = IsVisible;
            IsVisible = false;
            _feedback = "";
            ReleaseTimeScale();
            UiTransition.Deactivate(_panelRoot);
            if (!wasOpen) return;
            UIScreenStack.Sync(this);
            Action closed = OnClosed;
            if (closed != null) closed();
            Func<bool> toPause = CloseToPauseHandler;
            if (toPause != null) toPause();
        }

        /// <summary>Selects a tab (clamped to Video..Controls) and a row inside it (clamped); clears the feedback line.</summary>
        public void Select(SettingsTab tab, int row)
        {
            int t = (int)tab;
            if (t < 0 || t >= SettingsFormat.TabCount) tab = SettingsTab.Video;
            _tab = tab;
            _rows = SettingsFormat.RowsFor(_tab, GameSettings.Snapshot);
            int count = _rows.Length;
            _row = count <= 0 ? 0 : (row < 0 ? 0 : (row >= count ? count - 1 : row));
            _feedback = "";
            if (IsVisible) Refresh();
        }

        /// <summary>Switches to a tab and selects its first row.</summary>
        public void SelectTab(SettingsTab tab)
        {
            Select(tab, 0);
        }

        /// <summary>Moves the selected row by delta inside the current tab (wraps: W/S, Up/Down). Clears the feedback line.</summary>
        public void MoveRow(int delta)
        {
            int count = _rows != null ? _rows.Length : 0;
            if (count <= 0) return;
            int next = SettingsFormat.NextRow(_tab, _row, delta);
            if (next == _row) return;
            _row = next;
            _feedback = "";
            if (IsVisible) Refresh();
        }

        /// <summary>Switches tabs by delta (wraps: Tab / Q / E) and selects row 0 of the new tab.</summary>
        public void SwitchTab(int delta)
        {
            SettingsTab next = SettingsFormat.NextTab(_tab, delta);
            Select(next, 0);
        }

        /// <summary>Hover / mouse select of a row on the current tab (no-op out of range); clears the feedback line.</summary>
        public void HoverRow(int row)
        {
            int count = _rows != null ? _rows.Length : 0;
            if (row < 0 || row >= count) return;
            if (row == _row) return;
            _row = row;
            _feedback = "";
            if (IsVisible) Refresh();
        }

        /// <summary>
        /// Adjusts the selected row by delta (-1 / +1): Choice cycles (wraps), Toggle flips on any non-zero
        /// delta, Slider steps and clamps. Applies + saves immediately (GameSettings.Apply + Save) and shows
        /// the "Saved." feedback. Returns true when the stored snapshot changed (false when not open, delta 0,
        /// or a slider already at its limit).
        /// </summary>
        public bool Adjust(int delta)
        {
            if (!IsVisible || delta == 0) return false;
            if (_rows == null || _row < 0 || _row >= _rows.Length) return false;
            SettingsSnapshot before = GameSettings.Snapshot;
            SettingsSnapshot next = SettingsFormat.AdjustRow(before, _tab, _row, delta);
            GameSettings.Snapshot = next;
            bool changed = !SameSnapshot(GameSettingsRules.Sanitize(before), next);
            Commit();
            return changed;
        }

        /// <summary>Enter / Space: on a Toggle row flips it (Toggle()); on Choice/Slider rows does nothing and returns false.</summary>
        public bool Confirm()
        {
            if (!IsVisible || _rows == null || _row < 0 || _row >= _rows.Length) return false;
            SettingsRow row = _rows[_row];
            if (row != null && row.Kind == SettingsControlKind.Toggle) return Toggle();
            return false;
        }

        /// <summary>Flips the selected Toggle row: applies + saves immediately and shows "Saved.". Returns false on non-Toggle rows.</summary>
        public bool Toggle()
        {
            if (!IsVisible || _rows == null || _row < 0 || _row >= _rows.Length) return false;
            SettingsRow row = _rows[_row];
            if (row == null || row.Kind != SettingsControlKind.Toggle) return false;
            GameSettings.Snapshot = SettingsFormat.Adjust(GameSettings.Snapshot, row.Key, 1);
            Commit();
            return true;
        }

        /// <summary>Writes the defaults (GameSettings.ResetDefaults -> Apply), saves them, keeps the current tab/row and shows "Saved.".</summary>
        public bool ResetToDefaults()
        {
            if (!IsVisible) return false;
            GameSettings.ResetDefaults();
            GameSettings.Save();
            _feedback = SettingsFormat.SavedFeedback;
            Refresh();
            return true;
        }

        // ------------------------------------------------------------------ wiring / build

        /// <summary>
        /// True when Settings may treat itself as the top-most owner of legacy input: UIScreenStack.IsTop(this)
        /// (nothing open, or Settings is the TopScreen — no ConfirmModalUI / SaveLoadUI / other screen above it).
        /// </summary>
        private bool IsTopScreen()
        {
            return UIScreenStack.IsTop(this);
        }

        /// <summary>
        /// Releases the Time.timeScale hold. Clears ExternalTimeScaleOwner and restores Time.timeScale = 1 only
        /// when Settings introduced the freeze; an inherited owner (a screen open underneath held the flag
        /// before Open) keeps the flag set and leaves timeScale at 0. (SaveLoadUI / ConfirmModalUI contract.)
        /// </summary>
        private void ReleaseTimeScale()
        {
            if (!_ownsTimeScale) return;
            _ownsTimeScale = false;
            bool inherited = _inheritedExternalOwner;
            _inheritedExternalOwner = false;
            if (inherited && UIScreenStack.ExternalTimeScaleOwner && UIScreenStack.AnyOtherPausingScreen(this))
            {
                // The owner this hold was inherited from (PauseMenuUI / SaveLoadUI / another Meta/System
                // screen) is still open: leave the shared flag + Time.timeScale to it (it restores 1 itself).
                return;
            }
            // Own hold, or the inherited owner already closed first (its release cleared the flag or left it
            // to a stack-driven pause): clear the flag and hand timeScale back to 1; a Sync(this) that follows
            // lets UIScreenStack.Apply re-assert 0 if another stack-driven pausing screen is still open.
            UIScreenStack.ExternalTimeScaleOwner = false;
            Time.timeScale = 1f;
        }

        private static bool SameSnapshot(SettingsSnapshot a, SettingsSnapshot b)
        {
            return a.ResolutionWidth == b.ResolutionWidth && a.ResolutionHeight == b.ResolutionHeight
                && a.Fullscreen == b.Fullscreen && a.FpsCap == b.FpsCap && a.Ps1Crunch == b.Ps1Crunch
                && a.MasterVolume == b.MasterVolume && a.SfxVolume == b.SfxVolume && a.MusicVolume == b.MusicVolume
                && a.AmbienceVolume == b.AmbienceVolume && a.MouseSensitivity == b.MouseSensitivity
                && a.InvertY == b.InvertY && a.Fov == b.Fov
                && a.SubtitleScale == b.SubtitleScale && a.HudScale == b.HudScale
                && a.CameraBob == b.CameraBob && a.SubtitlesOn == b.SubtitlesOn
                && a.SweetSpotMode == b.SweetSpotMode;
        }

        private void Commit()
        {
            GameSettings.Apply();
            GameSettings.Save();
            _feedback = SettingsFormat.SavedFeedback;
            Refresh();
        }

        private void EnsureUi()
        {
            if (_panelRoot != null)
            {
                BindButtons();
                return;
            }
            if (!buildRuntimePanelWhenMissing) return;
            if (!_runtimeBuilt) BuildRuntimePanel(transform);
        }

        /// <summary>
        /// Builds SETTINGS_Panel in code under `parent` (default this.transform): dimmer + 960x640 card
        /// (SETTINGS_Frame, ui_round_16) + SETTINGS_Outline, SETTINGS_Title, SETTINGS_Tab_1..4
        /// (+ _Label), SETTINGS_Row_1..4 (+ _Outline / _Label / _Value / _Left / _Right / _Toggle /
        /// _ToggleLabel), SETTINGS_Feedback and SETTINGS_Hint. Idempotent.
        /// </summary>
        public void BuildRuntimePanel(Transform parent)
        {
            if (_runtimeBuilt && _panelRoot != null) return;
            Transform root = parent != null ? parent : transform;

            GameObject panel = UiKit.NewUiObject(RuntimePanelName, root);
            _panelRoot = panel;
            UiKit.Stretch(UiKit.RectOf(panel));

            // Full-screen dimmer: raycast target, blocks clicks to the HUD / world underneath.
            UiKit.MakeStretchedImage(panel.transform, "SETTINGS_Dimmer", null, UiKit.Dim, true);

            // Card 960 x 640 centered + ui_outline_16 frame outline.
            _frameImage = UiKit.MakeSizedImage(panel.transform, FrameName, UiKit.Round16(), UiKit.PanelOpaque,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 960f, 640f, true);
            UiKit.EnsureMask(_frameImage);
            Transform frame = _frameImage.transform;
            UiKit.MakeSizedImage(frame, "SETTINGS_Outline", UiKit.Outline16(), UiKit.Line,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 960f, 640f, false);

            _titleText = UiKit.MakeText(frame, "SETTINGS_Title", SettingsFormat.Title, 40, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0.5f, 1f, 0.5f, 1f, 0f, -40f, 864f, 48f);
            // Visible exit: "Close" pill top-right of the card (Esc also closes).
            Image closeChip = UiKit.MakeSizedImage(frame, CloseNodeName, UiKit.Pill(), UiKit.Panel2,
                1f, 1f, 1f, 1f, -24f, -18f, 132f, 44f, true);
            _closeButton = closeChip.gameObject.AddComponent<Button>();
            _closeButton.targetGraphic = closeChip;
            Text closeLabel = UiKit.MakeText(closeChip.transform, CloseLabelNodeName, "Close", 16, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(closeLabel.gameObject), 4f, 2f, 4f, 2f);

            // Tab strip: 3 pills (Video / Audio / Controls), active tab amber + ink text.
            _tabImages = new Image[TabButtonCount];
            _tabButtons = new Button[TabButtonCount];
            _tabLabels = new Text[TabButtonCount];
            for (int t = 0; t < TabButtonCount; t++)
            {
                string node = "SETTINGS_Tab_" + (t + 1);
                float x = -330f + t * 220f;   // 4 tabs of 196 px across the 864 px content width (-428..+428)
                Image tabImg = UiKit.MakeSizedImage(frame, node, UiKit.Pill(), UiKit.Panel2, 0.5f, 1f, 0.5f, 1f, x, -116f, 196f, 44f, true);
                Button tabBtn = tabImg.gameObject.AddComponent<Button>();
                Text tabLabel = UiKit.MakeText(tabImg.transform, node + "_Label", SettingsFormat.TabName(t), 20, UiKit.Muted, true, TextAnchor.MiddleCenter,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                UiKit.Stretch(UiKit.RectOf(tabLabel.gameObject), 8f, 2f, 8f, 2f);
                _tabImages[t] = tabImg;
                _tabButtons[t] = tabBtn;
                _tabLabels[t] = tabLabel;
            }

            // Hairline under the tab strip.
            UiKit.MakeSizedImage(frame, "SETTINGS_Divider", null, UiKit.Line, 0.5f, 1f, 0.5f, 1f, 0f, -150f, 864f, 2f, false);

            // Row list: 4 reusable rows.
            _rowImages = new Image[MaxRows];
            _rowOutlines = new Image[MaxRows];
            _rowButtons = new Button[MaxRows];
            _rowLabels = new Text[MaxRows];
            _rowValues = new Text[MaxRows];
            _rowLeft = new Button[MaxRows];
            _rowRight = new Button[MaxRows];
            _toggleImages = new Image[MaxRows];
            _toggleButtons = new Button[MaxRows];
            _toggleTexts = new Text[MaxRows];
            for (int i = 0; i < MaxRows; i++)
            {
                string node = "SETTINGS_Row_" + (i + 1);
                float y = -196f - i * 74f;
                Image rowImg = UiKit.MakeSizedImage(frame, node, UiKit.Round8(), UiKit.Panel2, 0.5f, 1f, 0.5f, 1f, 0f, y, 864f, 64f, true);
                Button rowBtn = rowImg.gameObject.AddComponent<Button>();
                Image outline = UiKit.MakeSizedImage(rowImg.transform, node + "_Outline", UiKit.Outline16(), UiKit.Line,
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 864f, 64f, false);
                Text label = UiKit.MakeText(rowImg.transform, node + "_Label", "", 22, UiKit.Cream, true, TextAnchor.MiddleLeft,
                    0f, 0.5f, 0f, 0.5f, 24f, 0f, 420f, 40f);
                Text value = UiKit.MakeText(rowImg.transform, node + "_Value", "", 22, UiKit.Cream, true, TextAnchor.MiddleRight,
                    1f, 0.5f, 1f, 0.5f, -108f, 0f, 300f, 40f);

                Image leftImg = UiKit.MakeSizedImage(rowImg.transform, node + "_Left", UiKit.Round8(), UiKit.Panel,
                    1f, 0.5f, 1f, 0.5f, -58f, 0f, 40f, 40f, true);
                Button leftBtn = leftImg.gameObject.AddComponent<Button>();
                Text leftGlyph = UiKit.MakeText(leftImg.transform, node + "_LeftGlyph", "◀", 18, UiKit.Cream, true, TextAnchor.MiddleCenter,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                UiKit.Stretch(UiKit.RectOf(leftGlyph.gameObject), 0f, 0f, 0f, 0f);

                Image rightImg = UiKit.MakeSizedImage(rowImg.transform, node + "_Right", UiKit.Round8(), UiKit.Panel,
                    1f, 0.5f, 1f, 0.5f, -8f, 0f, 40f, 40f, true);
                Button rightBtn = rightImg.gameObject.AddComponent<Button>();
                Text rightGlyph = UiKit.MakeText(rightImg.transform, node + "_RightGlyph", "▶", 18, UiKit.Cream, true, TextAnchor.MiddleCenter,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                UiKit.Stretch(UiKit.RectOf(rightGlyph.gameObject), 0f, 0f, 0f, 0f);

                Image toggleImg = UiKit.MakeSizedImage(rowImg.transform, node + "_Toggle", UiKit.Round8(), UiKit.Panel2,
                    1f, 0.5f, 1f, 0.5f, -12f, 0f, 108f, 40f, true);
                Button toggleBtn = toggleImg.gameObject.AddComponent<Button>();
                Text toggleLabel = UiKit.MakeText(toggleImg.transform, node + "_ToggleLabel", "Off", 20, UiKit.Cream, true, TextAnchor.MiddleCenter,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                UiKit.Stretch(UiKit.RectOf(toggleLabel.gameObject), 4f, 2f, 4f, 2f);

                SettingsRowHover hover = rowImg.gameObject.AddComponent<SettingsRowHover>();
                hover.owner = this;
                hover.row = i;

                _rowImages[i] = rowImg;
                _rowOutlines[i] = outline;
                _rowButtons[i] = rowBtn;
                _rowLabels[i] = label;
                _rowValues[i] = value;
                _rowLeft[i] = leftBtn;
                _rowRight[i] = rightBtn;
                _toggleImages[i] = toggleImg;
                _toggleButtons[i] = toggleBtn;
                _toggleTexts[i] = toggleLabel;
            }

            _feedbackText = UiKit.MakeText(frame, "SETTINGS_Feedback", "", 19, UiKit.Green, true, TextAnchor.MiddleCenter,
                0.5f, 1f, 0.5f, 1f, 0f, -504f, 864f, 26f);
            _hintText = UiKit.MakeText(frame, "SETTINGS_Hint", SettingsFormat.Hint, 17, UiKit.Muted, false, TextAnchor.MiddleCenter,
                0.5f, 0f, 0.5f, 0f, 0f, 24f, 864f, 26f);

            _runtimeBuilt = true;
            _buttonsBound = false;
            BindButtons();
            UiTransition.Deactivate(_panelRoot);
        }

        // ------------------------------------------------------------------ refresh

        private void Refresh()
        {
            if (_panelRoot == null) return;
            _rows = SettingsFormat.RowsFor(_tab, GameSettings.Snapshot);
            if (_frameImage != null) UiKit.Style(_frameImage, UiKit.Round16(), UiKit.PanelOpaque, true);
            SetText(_titleText, SettingsFormat.Title);
            SetText(_hintText, SettingsFormat.Hint);
            SetText(_feedbackText, _feedback);
            if (_feedbackText != null)
            {
                _feedbackText.color = UiKit.Green;
                SetActiveSafe(_feedbackText.gameObject, _feedback.Length > 0);
            }

            // Tabs: active = amber pill + ink text, others panel2 + muted.
            if (_tabImages != null)
            {
                for (int t = 0; t < _tabImages.Length; t++)
                {
                    bool active = t == (int)_tab;
                    if (_tabImages[t] != null) UiKit.Style(_tabImages[t], UiKit.Pill(), active ? UiKit.Amber : UiKit.Panel2, true);
                    if (_tabLabels[t] != null)
                    {
                        SetText(_tabLabels[t], SettingsFormat.TabName(t));
                        _tabLabels[t].color = active ? UiKit.Ink : UiKit.Muted;
                    }
                }
            }

            // Rows of the current tab; unused rows are hidden.
            for (int i = 0; i < MaxRows; i++)
            {
                bool active = _rows != null && i < _rows.Length;
                SetActiveSafe(_rowImages != null ? _rowImages[i].gameObject : null, active);
                if (!active) continue;
                SettingsRow row = _rows[i];
                bool selected = i == _row;
                if (_rowOutlines[i] != null) UiKit.Style(_rowOutlines[i], UiKit.Outline16(), selected ? UiKit.Amber : UiKit.Line, false);
                if (_rowLabels[i] != null)
                {
                    SetText(_rowLabels[i], row.Label);
                    _rowLabels[i].color = selected ? UiKit.Cream : UiKit.Muted;
                }
                bool isToggle = row.Kind == SettingsControlKind.Toggle;
                SetActiveSafe(_rowValues[i] != null ? _rowValues[i].gameObject : null, !isToggle);
                SetActiveSafe(_rowLeft[i] != null ? _rowLeft[i].gameObject : null, !isToggle);
                SetActiveSafe(_rowRight[i] != null ? _rowRight[i].gameObject : null, !isToggle);
                SetActiveSafe(_toggleImages[i] != null ? _toggleImages[i].gameObject : null, isToggle);
                if (!isToggle)
                {
                    if (_rowValues[i] != null)
                    {
                        SetText(_rowValues[i], row.ValueText);
                        _rowValues[i].color = selected ? UiKit.Amber : UiKit.Cream;
                    }
                }
                else
                {
                    bool on = row.ValueText == "On";
                    if (_toggleImages[i] != null) UiKit.Style(_toggleImages[i], UiKit.Round8(), on ? UiKit.Amber : UiKit.Panel2, true);
                    if (_toggleTexts[i] != null)
                    {
                        SetText(_toggleTexts[i], row.ValueText);
                        _toggleTexts[i].color = on ? UiKit.Ink : UiKit.Cream;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ mouse handlers / binding

        private void OnTabClicked(int tabIndex)
        {
            if ((int)_tab == tabIndex) return;
            SelectTab((SettingsTab)tabIndex);
        }

        private void OnRowClicked(int rowIndex)
        {
            int count = _rows != null ? _rows.Length : 0;
            if (rowIndex < 0 || rowIndex >= count) return;
            if (_row != rowIndex)
            {
                _row = rowIndex;
                _feedback = "";
            }
            if (IsVisible) Confirm();   // toggles a Toggle row; other rows stay selected
            if (IsVisible) Refresh();
        }

        private void OnArrowClicked(int rowIndex, int delta)
        {
            int count = _rows != null ? _rows.Length : 0;
            if (!IsVisible || rowIndex < 0 || rowIndex >= count) return;
            _row = rowIndex;
            Adjust(delta);
        }

        private void OnToggleClicked(int rowIndex)
        {
            int count = _rows != null ? _rows.Length : 0;
            if (!IsVisible || rowIndex < 0 || rowIndex >= count) return;
            _row = rowIndex;
            Toggle();
        }

        private void BindButtons()
        {
            if (_buttonsBound) return;
            if (_tabButtons != null)
            {
                if (_tabActions == null || _tabActions.Length != _tabButtons.Length) _tabActions = new UnityAction[_tabButtons.Length];
                for (int t = 0; t < _tabButtons.Length; t++)
                {
                    Button b = _tabButtons[t];
                    if (b == null) continue;
                    if (_tabActions[t] == null)
                    {
                        int index = t;
                        _tabActions[t] = delegate { OnTabClicked(index); };
                    }
                    b.onClick.RemoveListener(_tabActions[t]);
                    b.onClick.AddListener(_tabActions[t]);
                }
            }
            if (_rowButtons != null)
            {
                if (_rowActions == null || _rowActions.Length != _rowButtons.Length) _rowActions = new UnityAction[_rowButtons.Length];
                if (_leftActions == null || _leftActions.Length != _rowButtons.Length) _leftActions = new UnityAction[_rowButtons.Length];
                if (_rightActions == null || _rightActions.Length != _rowButtons.Length) _rightActions = new UnityAction[_rowButtons.Length];
                if (_toggleActions == null || _toggleActions.Length != _rowButtons.Length) _toggleActions = new UnityAction[_rowButtons.Length];
                for (int i = 0; i < _rowButtons.Length; i++)
                {
                    if (_rowButtons[i] != null)
                    {
                        if (_rowActions[i] == null) { int index = i; _rowActions[i] = delegate { OnRowClicked(index); }; }
                        _rowButtons[i].onClick.RemoveListener(_rowActions[i]);
                        _rowButtons[i].onClick.AddListener(_rowActions[i]);
                    }
                    if (_rowLeft[i] != null)
                    {
                        if (_leftActions[i] == null) { int index = i; _leftActions[i] = delegate { OnArrowClicked(index, -1); }; }
                        _rowLeft[i].onClick.RemoveListener(_leftActions[i]);
                        _rowLeft[i].onClick.AddListener(_leftActions[i]);
                    }
                    if (_rowRight[i] != null)
                    {
                        if (_rightActions[i] == null) { int index = i; _rightActions[i] = delegate { OnArrowClicked(index, 1); }; }
                        _rowRight[i].onClick.RemoveListener(_rightActions[i]);
                        _rowRight[i].onClick.AddListener(_rightActions[i]);
                    }
                    if (_toggleButtons[i] != null)
                    {
                        if (_toggleActions[i] == null) { int index = i; _toggleActions[i] = delegate { OnToggleClicked(index); }; }
                        _toggleButtons[i].onClick.RemoveListener(_toggleActions[i]);
                        _toggleButtons[i].onClick.AddListener(_toggleActions[i]);
                    }
                }
            }
            if (_closeButton != null)
            {
                if (_closeAction == null) _closeAction = delegate { Close(); };
                _closeButton.onClick.RemoveListener(_closeAction);
                _closeButton.onClick.AddListener(_closeAction);
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (_closeButton != null && _closeAction != null) _closeButton.onClick.RemoveListener(_closeAction);
            if (_tabButtons != null && _tabActions != null)
            {
                for (int t = 0; t < _tabButtons.Length && t < _tabActions.Length; t++)
                    if (_tabButtons[t] != null && _tabActions[t] != null) _tabButtons[t].onClick.RemoveListener(_tabActions[t]);
            }
            if (_rowButtons != null && _rowActions != null)
            {
                for (int i = 0; i < _rowButtons.Length && i < _rowActions.Length; i++)
                {
                    if (_rowButtons[i] != null && _rowActions[i] != null) _rowButtons[i].onClick.RemoveListener(_rowActions[i]);
                    if (_rowLeft[i] != null && _leftActions[i] != null) _rowLeft[i].onClick.RemoveListener(_leftActions[i]);
                    if (_rowRight[i] != null && _rightActions[i] != null) _rowRight[i].onClick.RemoveListener(_rightActions[i]);
                    if (_toggleButtons[i] != null && _toggleActions[i] != null) _toggleButtons[i].onClick.RemoveListener(_toggleActions[i]);
                }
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

    /// <summary>Pointer hover on a SETTINGS_Row_n pill selects that row (EventSystem, same pattern as PauseRowHover).</summary>
    public sealed class SettingsRowHover : MonoBehaviour, IPointerEnterHandler
    {
        public SettingsUI owner;
        public int row;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner != null) owner.HoverRow(row);
        }
    }
}
