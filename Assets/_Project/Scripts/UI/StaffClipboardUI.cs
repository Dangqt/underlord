using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 2 UI — Property &amp; Handler Clipboard ("Assign employees (Botanists, Handlers, Dealers) to
    /// source racks, stations, and output racks; shows daily wages and bottlenecks."). Self-building
    /// runtime uGUI panel in the PauseMenuUI / SettingsUI / SaveLoadUI style (UiKit tokens + sprites, no
    /// prefab nodes required); put the component on the always-active HUD canvas and add
    /// StaffClipboardHotkey beside it ([K] opens it while no UI screen blocks world input).
    ///
    /// Layout (built once in BuildRuntimePanel, shown on Open) — CLIPBOARD_Panel, dimmer + 1000x680 card:
    ///   header   CLIPBOARD_Title "PROPERTY &amp; HANDLERS" + CLIPBOARD_City ("Ashford · clean $1,240")
    ///   panes    CLIPBOARD_Pane_1 "Staff" / CLIPBOARD_Pane_2 "Properties" tabs + Assign / Dismiss (U) buttons
    ///   left     CLIPBOARD_Staff_1..6 rows: role icon (IconSprites botanist/handler/dealer), head
    ///            "Botanist 1 · Botanist", detail "Grow Tent · Skill 0.95 · $10/day · Working" (+ empty note)
    ///   right    CLIPBOARD_Site_1..4 rows of the current city's owned properties: head, detail
    ///            "Grow Op · Docks · 1 staff · 2/3 slots · 1 ready"; CLIPBOARD_Bottleneck_1..4 amber lines
    ///            ("Grow Op — No staff assigned", ...; green "None — property is staffed." when clear)
    ///   bottom   CLIPBOARD_HireLine, 3 role cards (CLIPBOARD_Hire_1..3: role, fee · wage) + HIRE button,
    ///            CLIPBOARD_Wage ("Daily wages: $45 · 3 staff"), CLIPBOARD_Feedback (green/red, "Saved."
    ///            style), CLIPBOARD_Hint.
    ///
    /// Actions call the real Core verbs only (never writes state): hire GameManager.TryHireStaff(role,
    /// cityId, selectedSiteId OR "" for a Dealer), assign GameManager.TryAssignStaff(staffId, cityId,
    /// selectedSiteId OR "" for a Dealer), dismiss GameManager.TryDismissStaff(staffId). Core refusals are
    /// mapped to feedback by StaffClipboardFormat.MapCoreError. NOTE: the Core has no unassign-without-
    /// dismiss verb (TryAssignStaff rejects an empty siteId), so U / Dismiss dismisses through
    /// TryDismissStaff; an already-unassigned row shows "Unassigned." and is left alone.
    ///
    /// Keys while open (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER): Esc close; Tab switch pane
    /// (Staff <-> Properties); W/S or Up/Down move the selection in the focused pane (wrap); Enter/Space
    /// act (Staff pane: assign the selected staff -> selected property; Properties pane: hire the
    /// selected role -> selected property / the current city for a Dealer); H cycle the hire role; U
    /// dismiss the selected staff. Mouse: click a pane tab, staff/site row, hire card, Assign, Dismiss
    /// (U), HIRE; hovering a row selects it (ClipboardRowHover).
    ///
    /// Screen contract: IScreen — ScreenId "staff_clipboard", Layer Meta (cursor free, UI_Modal, timeScale
    /// 0), SortOrder 15. Registered with UIScreenStack in OnEnable/Open, unregistered OnDisable/OnDestroy.
    /// Time.timeScale is held through _ownsTimeScale + UIScreenStack.ExternalTimeScaleOwner (the
    /// SaveLoadUI contract: an inherited owner is left holding on Close). Because Meta pauses time AND
    /// this screen restores the hold on Close, WorldTicker.pauseWhileOpen needs no entry.
    /// UIScreenRules.Classify maps StaffClipboardUI -> Layer Meta, screenId "staff_clipboard" (the
    /// UI-stack owner added `case "staffclipboardui": layer = UILayer.Meta; screenId = "staff_clipboard";
    /// return true;` in Scripts/Gameplay/Economy/UIScreenRules.cs); the IScreen members below match it.
    ///
    /// Refreshes from Core after every action (Refresh) and on GameEvents.OnStateReplaced /
    /// OnWorldEvent while visible. Null-safe: without a run the snapshot is empty and actions answer
    /// "No run active.".
    /// </summary>
    public sealed class StaffClipboardUI : MonoBehaviour, IScreen
    {
        public const string RuntimePanelName = "CLIPBOARD_Panel";
        public const string FrameName = "CLIPBOARD_Frame";
        public const string StaffClipboardScreenId = "staff_clipboard";
        public const int SortOrderValue = 15;
        public const int StaffRowSlots = 6;
        public const int SiteRowSlots = 4;
        public const int BottleneckSlots = 4;
        public const int HireOptionCount = 3;
        public const int PaneCount = 2;

        private const int FeedbackNone = 0;
        private const int FeedbackOk = 1;
        private const int FeedbackError = 2;
        private const int FeedbackMuted = 3;

        [Header("Behaviour")]
        [Tooltip("When no panel exists, build CLIPBOARD_Panel in code on Open().")]
        [SerializeField] private bool buildRuntimePanelWhenMissing = true;
        [Tooltip("Set Time.timeScale = 0 while open (restored on close / disable / destroy unless an underlying owner still holds it).")]
        [SerializeField] private bool freezeTimeWhileOpen = true;

        /// <summary>Live instance (set in Awake / OnEnable / Open, cleared in OnDisable / OnDestroy).</summary>
        public static StaffClipboardUI Instance { get; private set; }

        /// <summary>Raised at the end of Close() when the clipboard was open.</summary>
        public static Action OnClosed;

        // ---- state ----
        private StaffClipboardTab _pane = StaffClipboardTab.Staff;
        private int _staffIndex;
        private int _staffFirst;
        private int _siteIndex;
        private int _siteFirst;
        private int _hireIndex;
        private string _feedback = "";
        private int _feedbackTone = FeedbackNone;
        private StaffClipboardSnapshot _snapshot = StaffClipboardSnapshot.Empty();
        private bool _ownsTimeScale;
        private bool _inheritedExternalOwner;
        private bool _runtimeBuilt;
        private bool _buttonsBound;

        // ---- built widgets ----
        private GameObject _panelRoot;
        private Image _frameImage;
        private Text _titleText;
        private Text _cityText;
        private Image[] _paneImages;
        private Button[] _paneButtons;
        private Text[] _paneLabels;
        private Button _assignButton;
        private Text _assignLabel;
        private Button _dismissButton;
        private Text _dismissLabel;
        private Text _sitesHeaderText;
        private Image[] _staffImages;
        private Image[] _staffOutlines;
        private Image[] _staffIcons;
        private Button[] _staffButtons;
        private Text[] _staffHeads;
        private Text[] _staffDetails;
        private Text _emptyStaffText;
        private Image[] _siteImages;
        private Image[] _siteOutlines;
        private Image[] _siteIcons;
        private Button[] _siteButtons;
        private Text[] _siteHeads;
        private Text[] _siteDetails;
        private Text _emptySitesText;
        private Text _bottleneckHeaderText;
        private Text[] _bottleneckTexts;
        private Text _hireLineText;
        private Image[] _hireImages;
        private Image[] _hireOutlines;
        private Image[] _hireIcons;
        private Button[] _hireButtons;
        private Text[] _hireTitles;
        private Text[] _hireDetails;
        private Button _hireButton;
        private Text _hireButtonText;
        private Text _wageText;
        private Text _feedbackText;
        private Text _hintText;

        private UnityAction[] _paneActions;
        private UnityAction[] _staffActions;
        private UnityAction[] _siteActions;
        private UnityAction[] _hireActions;
        private UnityAction _assignAction;
        private UnityAction _dismissAction;
        private UnityAction _hireAction;

        // ------------------------------------------------------------------ read-outs (tests / hosts)

        /// <summary>True while the clipboard card is showing.</summary>
        public bool IsVisible { get; private set; }

        /// <summary>IScreen.IsOpen read-out: same as IsVisible.</summary>
        public bool IsOpen { get { return IsVisible; } }

        /// <summary>Focused pane (Staff = left list, Properties = right list).</summary>
        public StaffClipboardTab Pane { get { return _pane; } }
        public int PaneIndex { get { return (int)_pane; } }

        /// <summary>Selected staff index in Snapshot.Staff (0 when empty).</summary>
        public int StaffIndex { get { return _staffIndex; } }

        /// <summary>Index of the first staff row shown in the 6 visible row slots.</summary>
        public int StaffFirstVisible { get { return _staffFirst; } }

        /// <summary>Selected owned-property index in Snapshot.Sites (0 when empty).</summary>
        public int SiteIndex { get { return _siteIndex; } }

        /// <summary>Index of the first property row shown in the 4 visible row slots.</summary>
        public int SiteFirstVisible { get { return _siteFirst; } }

        /// <summary>Selected hire role index (0 Botanist, 1 Handler, 2 Dealer).</summary>
        public int HireRoleIndex { get { return _hireIndex; } }

        /// <summary>"botanist" / "handler" / "dealer" for the selected hire role ("" when the snapshot has none).</summary>
        public string SelectedHireRole
        {
            get
            {
                StaffClipboardSnapshot snap = _snapshot;
                if (snap == null || snap.HireOptions == null || snap.HireOptions.Length == 0) return "";
                int i = _hireIndex < 0 ? 0 : (_hireIndex >= snap.HireOptions.Length ? snap.HireOptions.Length - 1 : _hireIndex);
                return snap.HireOptions[i].Role ?? "";
            }
        }

        /// <summary>Selected staff id ("" when the roster is empty).</summary>
        public string SelectedStaffId
        {
            get
            {
                ClipboardStaffRow row = SelectedStaff();
                return row != null ? row.StaffId : "";
            }
        }

        /// <summary>Selected owned property id ("" when the city has no owned property).</summary>
        public string SelectedSiteId
        {
            get
            {
                ClipboardSiteRow row = SelectedSite();
                return row != null ? row.SiteId : "";
            }
        }

        /// <summary>Last feedback line ("Hired Botanist — $150.", "Not enough clean cash.", ...).</summary>
        public string Feedback { get { return _feedback; } }

        /// <summary>True when the feedback is a red error.</summary>
        public bool FeedbackIsError { get { return _feedback.Length > 0 && _feedbackTone == FeedbackError; } }

        /// <summary>True while this component holds Time.timeScale at 0.</summary>
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }

        /// <summary>True when the runtime panel was built in code.</summary>
        public bool UsesRuntimePanel { get { return _runtimeBuilt; } }

        /// <summary>CLIPBOARD_Panel root (null before the first Open).</summary>
        public GameObject PanelRoot { get { return _panelRoot; } }

        /// <summary>Last built snapshot (never null; StaffClipboardSnapshot.Empty() before the first build).</summary>
        public StaffClipboardSnapshot Snapshot { get { return _snapshot ?? StaffClipboardSnapshot.Empty(); } }
        public ClipboardStaffRow[] StaffRows { get { return Snapshot.Staff ?? new ClipboardStaffRow[0]; } }
        public ClipboardSiteRow[] SiteRows { get { return Snapshot.Sites ?? new ClipboardSiteRow[0]; } }
        public string[] Bottlenecks { get { return Snapshot.Bottlenecks ?? new string[0]; } }
        public string WageLine { get { return Snapshot.WageLine ?? ""; } }

        /// <summary>Hire line of the selected role ("Hire Botanist — $150 fee · $10/day").</summary>
        public string HireLine
        {
            get
            {
                StaffClipboardSnapshot snap = Snapshot;
                if (snap.HireOptions == null || snap.HireOptions.Length == 0) return "";
                int i = _hireIndex < 0 ? 0 : (_hireIndex >= snap.HireOptions.Length ? snap.HireOptions.Length - 1 : _hireIndex);
                return snap.HireOptions[i].Line ?? "";
            }
        }

        public string TitleText { get { return _titleText != null ? _titleText.text : ""; } }
        public string HintText { get { return _hintText != null ? _hintText.text : ""; } }

        // ------------------------------------------------------------------ IScreen (UIScreenStack, layer 2 Meta)

        public string ScreenId { get { return StaffClipboardScreenId; } }
        public UILayer Layer { get { return UILayer.Meta; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return true; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
        /// <summary>Sort order 15 — top of the Meta layer (above the other Meta screens).</summary>
        public int SortOrder { get { return SortOrderValue; } }

        // ------------------------------------------------------------------ static openers

        /// <summary>Opens the clipboard on the live instance when a GameManager run exists; returns the UI or null.</summary>
        public static StaffClipboardUI OpenIfAvailable()
        {
            StaffClipboardUI ui = Instance;
            if (ui == null) return null;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null) return null;
            return ui.Open() ? ui : null;
        }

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
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            if (!IsVisible) SetActiveSafe(_panelRoot, false);
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            UnbindButtons();
            IsVisible = false;
            _feedback = "";
            _feedbackTone = FeedbackNone;
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            SetActiveSafe(_panelRoot, false);
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            UIScreenStack.Apply(false);
            if (Instance == this) Instance = null;
        }

        private void HandleStateReplaced()
        {
            if (IsVisible) Refresh();
        }

        private void HandleWorldEvent(WorldEvent evt)
        {
            if (IsVisible) Refresh();
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!IsVisible) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
            if (Input.GetKeyDown(KeyCode.Tab)) { SwitchPane(); return; }
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { MoveSelection(-1); return; }
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { MoveSelection(1); return; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) { Confirm(); return; }
            if (Input.GetKeyDown(KeyCode.H)) { CycleHireRole(1); return; }
            if (Input.GetKeyDown(KeyCode.U)) { DismissSelected(); return; }
#endif
        }

        // ------------------------------------------------------------------ open / close

        /// <summary>
        /// Opens the clipboard: builds the runtime panel if needed, reads the snapshot from Core,
        /// clamps the selections (pane / staff / property / hire role persist across close-open),
        /// freezes time (owned) and shows the card. Returns false only when no panel could be built.
        /// </summary>
        public bool Open()
        {
            if (Instance == null) Instance = this;
            UIScreenStack.Register(this);
            EnsureUi();
            if (_panelRoot == null) return false;
            _feedback = "";
            _feedbackTone = FeedbackNone;
            RefreshSnapshot();
            ClampSelection();
            IsVisible = true;
            AcquireTimeScale();
            SetActiveSafe(_panelRoot, true);
            ApplyWidgets();
            UIScreenStack.Sync(this);
            return true;
        }

        /// <summary>Hides the card, clears the feedback, releases the timeScale hold (unless inherited) and raises OnClosed once.</summary>
        public void Close()
        {
            bool wasOpen = IsVisible;
            IsVisible = false;
            _feedback = "";
            _feedbackTone = FeedbackNone;
            ReleaseTimeScale();
            if (_panelRoot != null) SetActiveSafe(_panelRoot, false);
            if (!wasOpen) return;
            UIScreenStack.Sync(this);
            Action closed = OnClosed;
            if (closed != null) closed();
        }

        // ------------------------------------------------------------------ selection

        /// <summary>Switches the focused pane (Staff / Properties); clears the feedback.</summary>
        public void SelectPane(StaffClipboardTab pane)
        {
            if (_pane == pane) return;
            _pane = pane;
            _feedback = "";
            _feedbackTone = FeedbackNone;
            if (IsVisible) Refresh();
        }

        /// <summary>Tab: toggles the focused pane between Staff and Properties.</summary>
        public void SwitchPane()
        {
            SelectPane(_pane == StaffClipboardTab.Staff ? StaffClipboardTab.Properties : StaffClipboardTab.Staff);
        }

        /// <summary>W/S / Up/Down: moves the selection inside the focused pane with wrap-around; clears the feedback.</summary>
        public void MoveSelection(int delta)
        {
            if (delta == 0) return;
            if (_pane == StaffClipboardTab.Staff)
            {
                int count = StaffRows.Length;
                if (count <= 0) return;
                int next = Wrap(_staffIndex + delta, count);
                if (next == _staffIndex) return;
                _staffIndex = next;
                _feedback = "";
                _feedbackTone = FeedbackNone;
                if (IsVisible) Refresh();
                return;
            }
            int siteCount = SiteRows.Length;
            if (siteCount <= 0) return;
            int nextSite = Wrap(_siteIndex + delta, siteCount);
            if (nextSite == _siteIndex) return;
            _siteIndex = nextSite;
            _feedback = "";
            _feedbackTone = FeedbackNone;
            if (IsVisible) Refresh();
        }

        /// <summary>Selects a staff row (clamped; 0 when empty). Clears the feedback when the row changes.</summary>
        public void SelectStaff(int index)
        {
            int count = StaffRows.Length;
            int next = count <= 0 ? 0 : (index < 0 ? 0 : (index >= count ? count - 1 : index));
            if (next != _staffIndex)
            {
                _staffIndex = next;
                _feedback = "";
                _feedbackTone = FeedbackNone;
            }
            if (IsVisible) Refresh();
        }

        /// <summary>Selects an owned-property row (clamped; 0 when empty). Clears the feedback when the row changes.</summary>
        public void SelectSite(int index)
        {
            int count = SiteRows.Length;
            int next = count <= 0 ? 0 : (index < 0 ? 0 : (index >= count ? count - 1 : index));
            if (next != _siteIndex)
            {
                _siteIndex = next;
                _feedback = "";
                _feedbackTone = FeedbackNone;
            }
            if (IsVisible) Refresh();
        }

        /// <summary>H: cycles the hire role (wraps); clears the feedback.</summary>
        public void CycleHireRole(int delta)
        {
            int count = Snapshot.HireOptions != null ? Snapshot.HireOptions.Length : 0;
            if (count <= 0 || delta == 0) return;
            int next = Wrap(_hireIndex + delta, count);
            if (next == _hireIndex) return;
            _hireIndex = next;
            _feedback = "";
            _feedbackTone = FeedbackNone;
            if (IsVisible) Refresh();
        }

        /// <summary>Selects a hire role directly (clamped; 0 when empty). Clears the feedback when it changes.</summary>
        public void SelectHireRole(int index)
        {
            int count = Snapshot.HireOptions != null ? Snapshot.HireOptions.Length : 0;
            int next = count <= 0 ? 0 : (index < 0 ? 0 : (index >= count ? count - 1 : index));
            if (next != _hireIndex)
            {
                _hireIndex = next;
                _feedback = "";
                _feedbackTone = FeedbackNone;
            }
            if (IsVisible) Refresh();
        }

        // ------------------------------------------------------------------ actions (real Core verbs only)

        /// <summary>
        /// Enter / Space: Staff pane -> AssignSelected(); Properties pane -> HireSelected().
        /// Returns true when the Core action succeeded.
        /// </summary>
        public bool Confirm()
        {
            if (!IsVisible) return false;
            return _pane == StaffClipboardTab.Staff ? AssignSelected() : HireSelected();
        }

        /// <summary>
        /// Hires the selected hire role through GameManager.TryHireStaff(role, cityId, siteId):
        /// Botanist / Handler go into the selected owned property (no property -> "No owned property in
        /// this city."), Dealer into the current city (siteId ""). On success the new staff row is
        /// selected and the feedback is "Hired Botanist — $150."; a Core refusal is mapped by
        /// StaffClipboardFormat.MapCoreError ("Not enough clean cash.", "Staff cap reached.", ...).
        /// </summary>
        public bool HireSelected()
        {
            if (!IsVisible) return false;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null) { SetFeedback(StaffClipboardFormat.NoRunLine, FeedbackMuted); return false; }
            RefreshSnapshot();
            ClampSelection();
            StaffClipboardSnapshot snap = _snapshot;
            if (snap.HireOptions == null || snap.HireOptions.Length == 0) return false;
            ClipboardHireOption option = snap.HireOptions[_hireIndex];
            bool dealer = option.Role == StaffRoles.Dealer;
            ClipboardSiteRow site = SelectedSite();
            string cityId = snap.CityId;
            string siteId = "";
            if (!dealer)
            {
                if (site == null) { SetFeedback(StaffClipboardFormat.NoOwnedPropertyLine, FeedbackMuted); return false; }
                siteId = site.SiteId;
            }
            CoreResult result;
            try { result = gm.TryHireStaff(option.Role, cityId, siteId); }
            catch (Exception ex) { result = CoreResult.Fail(ex.Message); }
            if (!result.success)
            {
                SetFeedback(StaffClipboardFormat.MapCoreError(result.error), FeedbackError);
                return false;
            }
            int before = snap.Staff != null ? snap.Staff.Length : 0;
            _feedback = StaffClipboardFormat.HiredLine(option.RoleLabel, option.Fee);
            _feedbackTone = FeedbackOk;
            Refresh();
            // Select the newly hired roster row (the Core appends it).
            if (StaffRows.Length > before) { _staffIndex = StaffRows.Length - 1; ClampSelection(); ApplyWidgets(); }
            return true;
        }

        /// <summary>
        /// Assigns the selected staff through GameManager.TryAssignStaff(staffId, cityId, siteId):
        /// Botanist / Handler go to the selected owned property (no property -> "No owned property in
        /// this city."), a Dealer to the current city (siteId ""). On success the feedback is
        /// "Assigned Handler 1 to Grow Tent."; a Core refusal is mapped ("Staff has quit: ...", ...).
        /// </summary>
        public bool AssignSelected()
        {
            if (!IsVisible) return false;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null) { SetFeedback(StaffClipboardFormat.NoRunLine, FeedbackMuted); return false; }
            RefreshSnapshot();
            ClampSelection();
            ClipboardStaffRow staff = SelectedStaff();
            if (staff == null) { SetFeedback(StaffClipboardFormat.NoStaffLine, FeedbackMuted); return false; }
            bool dealer = staff.Role == StaffRoles.Dealer;
            ClipboardSiteRow site = SelectedSite();
            string cityId = _snapshot.CityId;
            string siteId = "";
            if (!dealer)
            {
                if (site == null) { SetFeedback(StaffClipboardFormat.NoOwnedPropertyLine, FeedbackMuted); return false; }
                siteId = site.SiteId;
            }
            CoreResult result;
            try { result = gm.TryAssignStaff(staff.StaffId, cityId, siteId); }
            catch (Exception ex) { result = CoreResult.Fail(ex.Message); }
            if (!result.success)
            {
                SetFeedback(StaffClipboardFormat.MapCoreError(result.error), FeedbackError);
                return false;
            }
            string place = dealer ? _snapshot.CityName : site.Name;
            SetFeedback(StaffClipboardFormat.AssignedLine(StaffDisplay(staff), place), FeedbackOk);
            return true;
        }

        /// <summary>
        /// U / Dismiss: dismisses the selected staff through GameManager.TryDismissStaff(staffId) —
        /// the Core has no unassign-without-dismiss verb (TryAssignStaff refuses an empty siteId), so
        /// this is the roster-removal action. A staff member with no site is already unassigned:
        /// feedback "Unassigned." and nothing is changed.
        /// </summary>
        public bool DismissSelected()
        {
            if (!IsVisible) return false;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null) { SetFeedback(StaffClipboardFormat.NoRunLine, FeedbackMuted); return false; }
            RefreshSnapshot();
            ClampSelection();
            ClipboardStaffRow staff = SelectedStaff();
            if (staff == null) { SetFeedback(StaffClipboardFormat.NoStaffLine, FeedbackMuted); return false; }
            if (staff.SiteId.Length == 0 && staff.Role != StaffRoles.Dealer)
            {
                SetFeedback(StaffClipboardFormat.UnassignedLine, FeedbackMuted);
                return false;
            }
            CoreResult result;
            try { result = gm.TryDismissStaff(staff.StaffId); }
            catch (Exception ex) { result = CoreResult.Fail(ex.Message); }
            if (!result.success)
            {
                SetFeedback(StaffClipboardFormat.MapCoreError(result.error), FeedbackError);
                return false;
            }
            SetFeedback(StaffClipboardFormat.DismissedLine(StaffDisplay(staff)), FeedbackOk);
            return true;
        }

        /// <summary>Rebuilds the snapshot from Core, clamps the selections and repaints (also called by the event handlers).</summary>
        public void Refresh()
        {
            RefreshSnapshot();
            ClampSelection();
            if (_panelRoot != null) ApplyWidgets();
        }

        // ------------------------------------------------------------------ internals

        private void RefreshSnapshot()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null)
            {
                _snapshot = StaffClipboardFormat.Build(null, gm != null ? gm.Catalog : null, gm != null ? gm.Config : null, "");
                return;
            }
            string cityId = gm.State.player != null ? gm.State.player.currentCityId : "";
            _snapshot = StaffClipboardFormat.Build(gm.State, gm.Catalog, gm.Config, cityId);
        }

        private void ClampSelection()
        {
            StaffClipboardSnapshot snap = _snapshot ?? StaffClipboardSnapshot.Empty();
            int staffCount = snap.Staff != null ? snap.Staff.Length : 0;
            if (staffCount <= 0) { _staffIndex = 0; _staffFirst = 0; }
            else
            {
                if (_staffIndex < 0) _staffIndex = 0;
                if (_staffIndex >= staffCount) _staffIndex = staffCount - 1;
                if (_staffIndex < _staffFirst) _staffFirst = _staffIndex;
                if (_staffIndex >= _staffFirst + StaffRowSlots) _staffFirst = _staffIndex - StaffRowSlots + 1;
                if (_staffFirst > staffCount - StaffRowSlots) _staffFirst = staffCount - StaffRowSlots;
                if (_staffFirst < 0) _staffFirst = 0;
            }
            int siteCount = snap.Sites != null ? snap.Sites.Length : 0;
            if (siteCount <= 0) { _siteIndex = 0; _siteFirst = 0; }
            else
            {
                if (_siteIndex < 0) _siteIndex = 0;
                if (_siteIndex >= siteCount) _siteIndex = siteCount - 1;
                if (_siteIndex < _siteFirst) _siteFirst = _siteIndex;
                if (_siteIndex >= _siteFirst + SiteRowSlots) _siteFirst = _siteIndex - SiteRowSlots + 1;
                if (_siteFirst > siteCount - SiteRowSlots) _siteFirst = siteCount - SiteRowSlots;
                if (_siteFirst < 0) _siteFirst = 0;
            }
            int hireCount = snap.HireOptions != null ? snap.HireOptions.Length : 0;
            if (hireCount <= 0) _hireIndex = 0;
            else
            {
                if (_hireIndex < 0) _hireIndex = 0;
                if (_hireIndex >= hireCount) _hireIndex = hireCount - 1;
            }
        }

        private ClipboardStaffRow SelectedStaff()
        {
            StaffClipboardSnapshot snap = Snapshot;
            if (snap.Staff == null || snap.Staff.Length == 0) return null;
            int i = _staffIndex < 0 ? 0 : (_staffIndex >= snap.Staff.Length ? snap.Staff.Length - 1 : _staffIndex);
            return snap.Staff[i];
        }

        private ClipboardSiteRow SelectedSite()
        {
            StaffClipboardSnapshot snap = Snapshot;
            if (snap.Sites == null || snap.Sites.Length == 0) return null;
            int i = _siteIndex < 0 ? 0 : (_siteIndex >= snap.Sites.Length ? snap.Sites.Length - 1 : _siteIndex);
            return snap.Sites[i];
        }

        private static string StaffDisplay(ClipboardStaffRow row)
        {
            if (row == null) return StaffClipboardFormat.RoleFallback;
            if (!string.IsNullOrEmpty(row.DisplayName)) return row.DisplayName;
            return string.IsNullOrEmpty(row.RoleLabel) ? StaffClipboardFormat.RoleFallback : row.RoleLabel;
        }

        private void SetFeedback(string message, int tone)
        {
            _feedback = message ?? "";
            _feedbackTone = _feedback.Length == 0 ? FeedbackNone : tone;
            Refresh();
        }

        private static int Wrap(int value, int count)
        {
            if (count <= 0) return 0;
            int r = value % count;
            return r < 0 ? r + count : r;
        }

        // ------------------------------------------------------------------ timeScale ownership (SaveLoadUI contract)

        private void AcquireTimeScale()
        {
            if (!freezeTimeWhileOpen || _ownsTimeScale) return;
            _inheritedExternalOwner = UIScreenStack.ExternalTimeScaleOwner;
            _ownsTimeScale = true;
            UIScreenStack.ExternalTimeScaleOwner = true;
            Time.timeScale = 0f;
        }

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

        // ------------------------------------------------------------------ runtime panel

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

        /// <summary>Builds CLIPBOARD_Panel in code under this transform (idempotent).</summary>
        public void BuildRuntimePanel()
        {
            BuildRuntimePanel(transform);
        }

        /// <summary>
        /// Builds CLIPBOARD_Panel (dimmer + 1000x680 card) under `parent` in code: all named widgets
        /// CLIPBOARD_Title / _City / _Pane_1..2 / _AssignButton / _DismissButton / _SitesHeader /
        /// _Staff_1..6 (+ _Outline / _Icon / _Head / _Detail) / _Site_1..4 (+ _Outline / _Icon /
        /// _Head / _Detail) / _BottlenecksHeader / _Bottleneck_1..4 / _HireLine / _Hire_1..3 (+
        /// _Outline / _Icon / _Title / _Detail) / _HireButton / _Wage / _Feedback / _Hint. Idempotent.
        /// </summary>
        public void BuildRuntimePanel(Transform parent)
        {
            if (_runtimeBuilt && _panelRoot != null) return;
            Transform root = parent != null ? parent : transform;

            GameObject panel = UiKit.NewUiObject(RuntimePanelName, root);
            _panelRoot = panel;
            UiKit.Stretch(UiKit.RectOf(panel));

            // Full-screen dimmer: raycast target, blocks clicks to the HUD / world underneath.
            UiKit.MakeStretchedImage(panel.transform, "CLIPBOARD_Dimmer", null, UiKit.Dim, true);

            // Card 1000 x 680 centered + ui_outline_16 frame outline.
            _frameImage = UiKit.MakeSizedImage(panel.transform, FrameName, UiKit.Round16(), UiKit.PanelOpaque,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 1000f, 680f, true);
            Transform frame = _frameImage.transform;
            UiKit.MakeSizedImage(frame, "CLIPBOARD_Outline", UiKit.Outline16(), UiKit.Line,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 1000f, 680f, false);

            // Header.
            _titleText = MakeTopLeftText(frame, "CLIPBOARD_Title", StaffClipboardFormat.Title, 26, UiKit.Amber, true, TextAnchor.MiddleLeft,
                28f, -16f, 520f, 34f);
            _cityText = UiKit.MakeText(frame, "CLIPBOARD_City", "", 14, UiKit.Muted, false, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -28f, -22f, 380f, 22f);
            UiKit.MakeSizedImage(frame, "CLIPBOARD_Divider", null, UiKit.Line, 0f, 1f, 0f, 1f, 28f, -54f, 944f, 2f, false);

            // Pane tabs (Staff | Properties) + Assign / Dismiss (U).
            _paneImages = new Image[PaneCount];
            _paneButtons = new Button[PaneCount];
            _paneLabels = new Text[PaneCount];
            float[] paneX = { 28f, 148f };
            float[] paneW = { 112f, 124f };
            for (int p = 0; p < PaneCount; p++)
            {
                string node = "CLIPBOARD_Pane_" + (p + 1);
                Image img = MakeTopLeftImage(frame, node, UiKit.Pill(), UiKit.Panel2, paneX[p], -62f, paneW[p], 30f, true);
                Button btn = img.gameObject.AddComponent<Button>();
                Text label = UiKit.MakeText(img.transform, node + "_Label", PaneLabel(p), 15, UiKit.Muted, true, TextAnchor.MiddleCenter,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                UiKit.Stretch(UiKit.RectOf(label.gameObject), 6f, 2f, 6f, 2f);
                _paneImages[p] = img;
                _paneButtons[p] = btn;
                _paneLabels[p] = label;
            }
            Image assignImg = MakeTopLeftImage(frame, "CLIPBOARD_AssignButton", UiKit.Pill(), UiKit.Panel2, 282f, -62f, 86f, 30f, true);
            _assignButton = assignImg.gameObject.AddComponent<Button>();
            _assignLabel = UiKit.MakeText(assignImg.transform, "CLIPBOARD_AssignButton_Label", StaffClipboardFormat.AssignButtonLabel, 13, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(_assignLabel.gameObject), 4f, 2f, 4f, 2f);
            Image dismissImg = MakeTopLeftImage(frame, "CLIPBOARD_DismissButton", UiKit.Pill(), UiKit.Panel2, 376f, -62f, 108f, 30f, true);
            _dismissButton = dismissImg.gameObject.AddComponent<Button>();
            _dismissLabel = UiKit.MakeText(dismissImg.transform, "CLIPBOARD_DismissButton_Label", StaffClipboardFormat.DismissButtonLabel, 13, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(_dismissLabel.gameObject), 4f, 2f, 4f, 2f);

            // Right column header (properties count).
            _sitesHeaderText = MakeTopLeftText(frame, "CLIPBOARD_SitesHeader", StaffClipboardFormat.PropertiesHeader, 13, UiKit.Muted, true, TextAnchor.MiddleLeft,
                516f, -62f, 456f, 30f);

            // Staff list rows (left, 6 slots).
            _staffImages = new Image[StaffRowSlots];
            _staffOutlines = new Image[StaffRowSlots];
            _staffIcons = new Image[StaffRowSlots];
            _staffButtons = new Button[StaffRowSlots];
            _staffHeads = new Text[StaffRowSlots];
            _staffDetails = new Text[StaffRowSlots];
            for (int i = 0; i < StaffRowSlots; i++)
            {
                string node = "CLIPBOARD_Staff_" + (i + 1);
                float y = -102f - i * 58f;
                Image bg = MakeTopLeftImage(frame, node, UiKit.Round8(), UiKit.Panel2, 28f, y, 456f, 52f, true);
                Button btn = bg.gameObject.AddComponent<Button>();
                Image outline = UiKit.MakeSizedImage(bg.transform, node + "_Outline", UiKit.Outline16(), UiKit.Line,
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 456f, 52f, false);
                Image icon = UiKit.MakeSizedImage(bg.transform, node + "_Icon", null, UiKit.Cream,
                    0f, 0.5f, 0f, 0.5f, 10f, 0f, 24f, 24f, false);
                Text head = UiKit.MakeText(bg.transform, node + "_Head", "", 15, UiKit.Cream, true, TextAnchor.MiddleLeft,
                    0f, 0.5f, 0f, 0.5f, 42f, 10f, 400f, 20f);
                Text detail = UiKit.MakeText(bg.transform, node + "_Detail", "", 13, UiKit.Muted, false, TextAnchor.MiddleLeft,
                    0f, 0.5f, 0f, 0.5f, 42f, -11f, 404f, 18f);
                ClipboardRowHover hover = bg.gameObject.AddComponent<ClipboardRowHover>();
                hover.owner = this;
                hover.sites = false;
                hover.slot = i;
                _staffImages[i] = bg;
                _staffOutlines[i] = outline;
                _staffIcons[i] = icon;
                _staffButtons[i] = btn;
                _staffHeads[i] = head;
                _staffDetails[i] = detail;
            }
            _emptyStaffText = MakeTopLeftText(frame, "CLIPBOARD_EmptyStaff", StaffClipboardFormat.EmptyStaffLine, 15, UiKit.Muted, false, TextAnchor.MiddleCenter,
                28f, -130f, 456f, 60f);

            // Owned property rows (right, 4 slots).
            _siteImages = new Image[SiteRowSlots];
            _siteOutlines = new Image[SiteRowSlots];
            _siteIcons = new Image[SiteRowSlots];
            _siteButtons = new Button[SiteRowSlots];
            _siteHeads = new Text[SiteRowSlots];
            _siteDetails = new Text[SiteRowSlots];
            for (int i = 0; i < SiteRowSlots; i++)
            {
                string node = "CLIPBOARD_Site_" + (i + 1);
                float y = -102f - i * 56f;
                Image bg = MakeTopLeftImage(frame, node, UiKit.Round8(), UiKit.Panel2, 516f, y, 456f, 50f, true);
                Button btn = bg.gameObject.AddComponent<Button>();
                Image outline = UiKit.MakeSizedImage(bg.transform, node + "_Outline", UiKit.Outline16(), UiKit.Line,
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 456f, 50f, false);
                Image icon = UiKit.MakeSizedImage(bg.transform, node + "_Icon", null, UiKit.Muted,
                    0f, 0.5f, 0f, 0.5f, 10f, 0f, 22f, 22f, false);
                Text head = UiKit.MakeText(bg.transform, node + "_Head", "", 15, UiKit.Cream, true, TextAnchor.MiddleLeft,
                    0f, 0.5f, 0f, 0.5f, 40f, 9f, 406f, 20f);
                Text detail = UiKit.MakeText(bg.transform, node + "_Detail", "", 12, UiKit.Muted, false, TextAnchor.MiddleLeft,
                    0f, 0.5f, 0f, 0.5f, 40f, -10f, 406f, 17f);
                ClipboardRowHover hover = bg.gameObject.AddComponent<ClipboardRowHover>();
                hover.owner = this;
                hover.sites = true;
                hover.slot = i;
                _siteImages[i] = bg;
                _siteOutlines[i] = outline;
                _siteIcons[i] = icon;
                _siteButtons[i] = btn;
                _siteHeads[i] = head;
                _siteDetails[i] = detail;
            }
            _emptySitesText = MakeTopLeftText(frame, "CLIPBOARD_EmptySites", StaffClipboardFormat.NoOwnedPropertyLine, 15, UiKit.Muted, false, TextAnchor.MiddleCenter,
                516f, -130f, 456f, 50f);

            // Bottlenecks block (right, under the property rows).
            _bottleneckHeaderText = MakeTopLeftText(frame, "CLIPBOARD_BottlenecksHeader", StaffClipboardFormat.BottlenecksHeaderText, 12, UiKit.Amber, true, TextAnchor.MiddleLeft,
                516f, -330f, 456f, 18f);
            _bottleneckTexts = new Text[BottleneckSlots];
            for (int i = 0; i < BottleneckSlots; i++)
            {
                _bottleneckTexts[i] = MakeTopLeftText(frame, "CLIPBOARD_Bottleneck_" + (i + 1), "", 13, UiKit.Amber, false, TextAnchor.MiddleLeft,
                    516f, -352f - i * 20f, 456f, 18f);
            }

            // Hire strip.
            _hireLineText = MakeTopLeftText(frame, "CLIPBOARD_HireLine", "", 13, UiKit.Muted, false, TextAnchor.MiddleLeft,
                28f, -456f, 600f, 18f);
            _hireImages = new Image[HireOptionCount];
            _hireOutlines = new Image[HireOptionCount];
            _hireIcons = new Image[HireOptionCount];
            _hireButtons = new Button[HireOptionCount];
            _hireTitles = new Text[HireOptionCount];
            _hireDetails = new Text[HireOptionCount];
            for (int i = 0; i < HireOptionCount; i++)
            {
                string node = "CLIPBOARD_Hire_" + (i + 1);
                float x = 28f + i * 280f;
                Image bg = MakeTopLeftImage(frame, node, UiKit.Round8(), UiKit.Panel2, x, -478f, 272f, 56f, true);
                Button btn = bg.gameObject.AddComponent<Button>();
                Image outline = UiKit.MakeSizedImage(bg.transform, node + "_Outline", UiKit.Outline16(), UiKit.Line,
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 272f, 56f, false);
                Image icon = UiKit.MakeSizedImage(bg.transform, node + "_Icon", null, UiKit.Cream,
                    0f, 0.5f, 0f, 0.5f, 10f, 0f, 22f, 22f, false);
                Text title = UiKit.MakeText(bg.transform, node + "_Title", "", 14, UiKit.Cream, true, TextAnchor.MiddleLeft,
                    0f, 0.5f, 0f, 0.5f, 40f, 9f, 224f, 20f);
                Text detail = UiKit.MakeText(bg.transform, node + "_Detail", "", 12, UiKit.Muted, false, TextAnchor.MiddleLeft,
                    0f, 0.5f, 0f, 0.5f, 40f, -10f, 224f, 17f);
                _hireImages[i] = bg;
                _hireOutlines[i] = outline;
                _hireIcons[i] = icon;
                _hireButtons[i] = btn;
                _hireTitles[i] = title;
                _hireDetails[i] = detail;
            }
            Image hireImg = MakeTopLeftImage(frame, "CLIPBOARD_HireButton", UiKit.Pill(), UiKit.Amber, 868f, -478f, 104f, 56f, true);
            _hireButton = hireImg.gameObject.AddComponent<Button>();
            _hireButtonText = UiKit.MakeText(hireImg.transform, "CLIPBOARD_HireButton_Label", StaffClipboardFormat.HireButtonLabel, 16, UiKit.Ink, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(_hireButtonText.gameObject), 6f, 2f, 6f, 2f);

            // Footer: wages + feedback row, hint.
            _wageText = MakeTopLeftText(frame, "CLIPBOARD_Wage", StaffClipboardFormat.WageLine(0, 0), 15, UiKit.Cream, true, TextAnchor.MiddleLeft,
                28f, -546f, 456f, 22f);
            _feedbackText = UiKit.MakeText(frame, "CLIPBOARD_Feedback", "", 15, UiKit.Green, true, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -28f, -546f, 456f, 22f);
            _hintText = UiKit.MakeText(frame, "CLIPBOARD_Hint", StaffClipboardFormat.Hint, 14, UiKit.Muted, false, TextAnchor.MiddleCenter,
                0.5f, 0f, 0.5f, 0f, 0f, 14f, 944f, 22f);

            _runtimeBuilt = true;
            _buttonsBound = false;
            BindButtons();
            SetActiveSafe(_panelRoot, false);
        }

        private static Image MakeTopLeftImage(Transform parent, string name, Sprite sprite, Color color, float x, float y, float w, float h, bool raycast)
        {
            return UiKit.MakeSizedImage(parent, name, sprite, color, 0f, 1f, 0f, 1f, x, y, w, h, raycast);
        }

        private static Text MakeTopLeftText(Transform parent, string name, string content, int fontSize, Color color, bool bold, TextAnchor alignment,
            float x, float y, float w, float h)
        {
            return UiKit.MakeText(parent, name, content, fontSize, color, bold, alignment, 0f, 1f, 0f, 1f, x, y, w, h);
        }

        private static string PaneLabel(int paneIndex)
        {
            return paneIndex == (int)StaffClipboardTab.Properties ? StaffClipboardFormat.PropertiesTabLabel : StaffClipboardFormat.StaffTabLabel;
        }

        // ------------------------------------------------------------------ paint

        private void ApplyWidgets()
        {
            if (_panelRoot == null) return;
            StaffClipboardSnapshot snap = _snapshot ?? StaffClipboardSnapshot.Empty();
            SetText(_titleText, StaffClipboardFormat.Title);
            SetText(_cityText, snap.CityLine);
            SetText(_hintText, StaffClipboardFormat.Hint);
            SetText(_sitesHeaderText, snap.Sites.Length > 0 ? snap.SitesHeader + " · " + snap.Sites.Length : snap.SitesHeader);
            SetText(_bottleneckHeaderText, snap.BottlenecksHeader);
            SetText(_assignLabel, StaffClipboardFormat.AssignButtonLabel);
            SetText(_dismissLabel, StaffClipboardFormat.DismissButtonLabel);
            SetText(_wageText, snap.WageLine);
            SetText(_hireButtonText, StaffClipboardFormat.HireButtonLabel);

            if (_feedbackText != null)
            {
                SetText(_feedbackText, _feedback);
                _feedbackText.color = _feedbackTone == FeedbackOk ? UiKit.Green : (_feedbackTone == FeedbackError ? UiKit.Red : UiKit.Muted);
                SetActiveSafe(_feedbackText.gameObject, _feedback.Length > 0);
            }

            // Pane tabs: focused pane = amber pill + ink text, the other = panel2 + muted.
            if (_paneImages != null)
            {
                for (int p = 0; p < PaneCount; p++)
                {
                    bool active = p == (int)_pane;
                    if (_paneImages[p] != null) UiKit.Style(_paneImages[p], UiKit.Pill(), active ? UiKit.Amber : UiKit.Panel2, true);
                    if (_paneLabels[p] != null)
                    {
                        SetText(_paneLabels[p], PaneLabel(p));
                        _paneLabels[p].color = active ? UiKit.Ink : UiKit.Muted;
                    }
                }
            }

            // Staff rows (windowed).
            ClipboardStaffRow[] staff = snap.Staff ?? new ClipboardStaffRow[0];
            bool staffEmpty = staff.Length == 0;
            if (_emptyStaffText != null)
            {
                SetText(_emptyStaffText, snap.EmptyStaffLine);
                SetActiveSafe(_emptyStaffText.gameObject, staffEmpty);
            }
            for (int i = 0; i < StaffRowSlots; i++)
            {
                int dataIndex = _staffFirst + i;
                bool active = dataIndex >= 0 && dataIndex < staff.Length;
                SetActiveSafe(_staffImages != null && _staffImages[i] != null ? _staffImages[i].gameObject : null, active);
                if (!active) continue;
                ClipboardStaffRow row = staff[dataIndex];
                bool selected = dataIndex == _staffIndex;
                bool focused = _pane == StaffClipboardTab.Staff;
                if (_staffOutlines[i] != null) UiKit.Style(_staffOutlines[i], UiKit.Outline16(), selected ? (focused ? UiKit.Amber : UiKit.Muted) : UiKit.Line, false);
                if (_staffIcons[i] != null) IconSprites.Apply(_staffIcons[i], row.IconId, selected ? UiKit.Amber : UiKit.Cream, 24f);
                if (_staffHeads[i] != null)
                {
                    SetText(_staffHeads[i], row.Head);
                    _staffHeads[i].color = UiKit.Cream;
                }
                if (_staffDetails[i] != null)
                {
                    SetText(_staffDetails[i], row.Detail);
                    _staffDetails[i].color = ToneColor(row.Tone);
                }
            }

            // Owned property rows (windowed).
            ClipboardSiteRow[] sites = snap.Sites ?? new ClipboardSiteRow[0];
            bool sitesEmpty = sites.Length == 0;
            if (_emptySitesText != null)
            {
                SetText(_emptySitesText, snap.EmptySitesLine);
                SetActiveSafe(_emptySitesText.gameObject, sitesEmpty);
            }
            for (int i = 0; i < SiteRowSlots; i++)
            {
                int dataIndex = _siteFirst + i;
                bool active = dataIndex >= 0 && dataIndex < sites.Length;
                SetActiveSafe(_siteImages != null && _siteImages[i] != null ? _siteImages[i].gameObject : null, active);
                if (!active) continue;
                ClipboardSiteRow row = sites[dataIndex];
                bool selected = dataIndex == _siteIndex;
                bool focused = _pane == StaffClipboardTab.Properties;
                if (_siteOutlines[i] != null) UiKit.Style(_siteOutlines[i], UiKit.Outline16(), selected ? (focused ? UiKit.Amber : UiKit.Muted) : UiKit.Line, false);
                if (_siteIcons[i] != null) IconSprites.Apply(_siteIcons[i], "site_owned", selected || row.HasBottleneck ? UiKit.Amber : UiKit.Muted, 22f);
                if (_siteHeads[i] != null)
                {
                    SetText(_siteHeads[i], row.Head);
                    _siteHeads[i].color = UiKit.Cream;
                }
                if (_siteDetails[i] != null)
                {
                    SetText(_siteDetails[i], row.Detail);
                    _siteDetails[i].color = row.HasBottleneck ? UiKit.Amber : UiKit.Muted;
                }
            }

            // Bottleneck lines: amber warnings, or the green "None — property is staffed." line.
            string[] lines = snap.Bottlenecks ?? new string[0];
            bool noBottlenecks = lines.Length == 0;
            for (int i = 0; i < BottleneckSlots; i++)
            {
                string line = "";
                if (noBottlenecks)
                {
                    if (i == 0) line = snap.NoBottlenecksLine;
                }
                else if (lines.Length <= BottleneckSlots)
                {
                    if (i < lines.Length) line = lines[i];
                }
                else if (i < BottleneckSlots - 1)
                {
                    line = lines[i];
                }
                else
                {
                    line = "+" + (lines.Length - (BottleneckSlots - 1)) + " more";
                }
                Text t = _bottleneckTexts != null ? _bottleneckTexts[i] : null;
                if (t == null) continue;
                SetText(t, line);
                t.color = noBottlenecks ? UiKit.Green : UiKit.Amber;
                SetActiveSafe(t.gameObject, line.Length > 0);
            }

            // Hire strip: role cards (selected = amber outline) + the selected hire line.
            ClipboardHireOption[] options = snap.HireOptions ?? new ClipboardHireOption[0];
            int selectedHire = _hireIndex;
            if (selectedHire < 0) selectedHire = 0;
            if (selectedHire >= options.Length) selectedHire = options.Length - 1;
            SetText(_hireLineText, selectedHire >= 0 && selectedHire < options.Length ? options[selectedHire].Line : "");
            for (int i = 0; i < HireOptionCount; i++)
            {
                bool active = i < options.Length;
                SetActiveSafe(_hireImages != null && _hireImages[i] != null ? _hireImages[i].gameObject : null, active);
                if (!active) continue;
                ClipboardHireOption o = options[i];
                bool selected = i == _hireIndex;
                if (_hireOutlines[i] != null) UiKit.Style(_hireOutlines[i], UiKit.Outline16(), selected ? UiKit.Amber : UiKit.Line, false);
                if (_hireIcons[i] != null) IconSprites.Apply(_hireIcons[i], o.IconId, selected ? UiKit.Amber : UiKit.Cream, 22f);
                if (_hireTitles[i] != null)
                {
                    SetText(_hireTitles[i], "Hire " + o.RoleLabel);
                    _hireTitles[i].color = selected ? UiKit.Cream : UiKit.Muted;
                }
                if (_hireDetails[i] != null)
                {
                    SetText(_hireDetails[i], o.Detail);
                    _hireDetails[i].color = selected ? UiKit.Cream : UiKit.Muted;
                }
            }
        }

        private static Color ToneColor(ClipboardTone tone)
        {
            switch (tone)
            {
                case ClipboardTone.Green: return UiKit.Green;
                case ClipboardTone.Amber: return UiKit.Amber;
                case ClipboardTone.Red: return UiKit.Red;
                case ClipboardTone.Muted: return UiKit.Muted;
                default: return UiKit.Cream;
            }
        }

        // ------------------------------------------------------------------ mouse handlers / binding

        private void OnPaneClicked(int paneIndex)
        {
            SelectPane(paneIndex == (int)StaffClipboardTab.Properties ? StaffClipboardTab.Properties : StaffClipboardTab.Staff);
        }

        private void OnAssignClicked()
        {
            if (!IsVisible) return;
            _pane = StaffClipboardTab.Staff;
            AssignSelected();
        }

        private void OnDismissClicked()
        {
            if (!IsVisible) return;
            _pane = StaffClipboardTab.Staff;
            DismissSelected();
        }

        private void OnHireClicked()
        {
            if (!IsVisible) return;
            _pane = StaffClipboardTab.Properties;
            HireSelected();
        }

        private void OnHireCardClicked(int index)
        {
            if (!IsVisible) return;
            SelectHireRole(index);
        }

        private void OnStaffClicked(int slot)
        {
            if (!IsVisible) return;
            int dataIndex = _staffFirst + slot;
            if (dataIndex < 0 || dataIndex >= StaffRows.Length) return;
            _pane = StaffClipboardTab.Staff;
            if (_staffIndex != dataIndex)
            {
                _staffIndex = dataIndex;
                _feedback = "";
                _feedbackTone = FeedbackNone;
            }
            Refresh();
        }

        private void OnSiteClicked(int slot)
        {
            if (!IsVisible) return;
            int dataIndex = _siteFirst + slot;
            if (dataIndex < 0 || dataIndex >= SiteRows.Length) return;
            _pane = StaffClipboardTab.Properties;
            if (_siteIndex != dataIndex)
            {
                _siteIndex = dataIndex;
                _feedback = "";
                _feedbackTone = FeedbackNone;
            }
            Refresh();
        }

        /// <summary>Hover on a visible staff row slot selects that staff row (does not change the focused pane).</summary>
        public void OnStaffHover(int slot)
        {
            if (!IsVisible) return;
            int dataIndex = _staffFirst + slot;
            if (dataIndex < 0 || dataIndex >= StaffRows.Length) return;
            if (_staffIndex == dataIndex) return;
            _staffIndex = dataIndex;
            _feedback = "";
            _feedbackTone = FeedbackNone;
            Refresh();
        }

        /// <summary>Hover on a visible property row slot selects that property (does not change the focused pane).</summary>
        public void OnSiteHover(int slot)
        {
            if (!IsVisible) return;
            int dataIndex = _siteFirst + slot;
            if (dataIndex < 0 || dataIndex >= SiteRows.Length) return;
            if (_siteIndex == dataIndex) return;
            _siteIndex = dataIndex;
            _feedback = "";
            _feedbackTone = FeedbackNone;
            Refresh();
        }

        private void BindButtons()
        {
            if (_buttonsBound) return;
            if (_paneButtons != null)
            {
                if (_paneActions == null || _paneActions.Length != _paneButtons.Length) _paneActions = new UnityAction[_paneButtons.Length];
                for (int p = 0; p < _paneButtons.Length; p++)
                {
                    Button b = _paneButtons[p];
                    if (b == null) continue;
                    if (_paneActions[p] == null) { int index = p; _paneActions[p] = delegate { OnPaneClicked(index); }; }
                    b.onClick.RemoveListener(_paneActions[p]);
                    b.onClick.AddListener(_paneActions[p]);
                }
            }
            if (_assignButton != null)
            {
                if (_assignAction == null) _assignAction = OnAssignClicked;
                _assignButton.onClick.RemoveListener(_assignAction);
                _assignButton.onClick.AddListener(_assignAction);
            }
            if (_dismissButton != null)
            {
                if (_dismissAction == null) _dismissAction = OnDismissClicked;
                _dismissButton.onClick.RemoveListener(_dismissAction);
                _dismissButton.onClick.AddListener(_dismissAction);
            }
            if (_hireButton != null)
            {
                if (_hireAction == null) _hireAction = OnHireClicked;
                _hireButton.onClick.RemoveListener(_hireAction);
                _hireButton.onClick.AddListener(_hireAction);
            }
            if (_hireButtons != null)
            {
                if (_hireActions == null || _hireActions.Length != _hireButtons.Length) _hireActions = new UnityAction[_hireButtons.Length];
                for (int i = 0; i < _hireButtons.Length; i++)
                {
                    Button b = _hireButtons[i];
                    if (b == null) continue;
                    if (_hireActions[i] == null) { int index = i; _hireActions[i] = delegate { OnHireCardClicked(index); }; }
                    b.onClick.RemoveListener(_hireActions[i]);
                    b.onClick.AddListener(_hireActions[i]);
                }
            }
            if (_staffButtons != null)
            {
                if (_staffActions == null || _staffActions.Length != _staffButtons.Length) _staffActions = new UnityAction[_staffButtons.Length];
                for (int i = 0; i < _staffButtons.Length; i++)
                {
                    Button b = _staffButtons[i];
                    if (b == null) continue;
                    if (_staffActions[i] == null) { int slot = i; _staffActions[i] = delegate { OnStaffClicked(slot); }; }
                    b.onClick.RemoveListener(_staffActions[i]);
                    b.onClick.AddListener(_staffActions[i]);
                }
            }
            if (_siteButtons != null)
            {
                if (_siteActions == null || _siteActions.Length != _siteButtons.Length) _siteActions = new UnityAction[_siteButtons.Length];
                for (int i = 0; i < _siteButtons.Length; i++)
                {
                    Button b = _siteButtons[i];
                    if (b == null) continue;
                    if (_siteActions[i] == null) { int slot = i; _siteActions[i] = delegate { OnSiteClicked(slot); }; }
                    b.onClick.RemoveListener(_siteActions[i]);
                    b.onClick.AddListener(_siteActions[i]);
                }
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            RemoveActions(_paneButtons, _paneActions);
            RemoveActions(_staffButtons, _staffActions);
            RemoveActions(_siteButtons, _siteActions);
            RemoveActions(_hireButtons, _hireActions);
            if (_assignButton != null && _assignAction != null) _assignButton.onClick.RemoveListener(_assignAction);
            if (_dismissButton != null && _dismissAction != null) _dismissButton.onClick.RemoveListener(_dismissAction);
            if (_hireButton != null && _hireAction != null) _hireButton.onClick.RemoveListener(_hireAction);
        }

        private static void RemoveActions(Button[] buttons, UnityAction[] actions)
        {
            if (buttons == null || actions == null) return;
            for (int i = 0; i < buttons.Length && i < actions.Length; i++)
            {
                if (buttons[i] != null && actions[i] != null) buttons[i].onClick.RemoveListener(actions[i]);
            }
        }

        private static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value ?? "";
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }

    /// <summary>Pointer hover on a CLIPBOARD_Staff_n / CLIPBOARD_Site_n row selects that row (EventSystem).</summary>
    public sealed class ClipboardRowHover : MonoBehaviour, IPointerEnterHandler
    {
        public StaffClipboardUI owner;
        public bool sites;
        public int slot;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner == null) return;
            if (sites) owner.OnSiteHover(slot);
            else owner.OnStaffHover(slot);
        }
    }

    /// <summary>
    /// [K] opens the Property &amp; Handler Clipboard while no UI screen blocks world input
    /// (UIScreenRules.WorldInputBlocked false), a StaffClipboardUI instance exists on the HUD canvas and
    /// a GameManager run is active. Legacy Input only (compiled out without ENABLE_LEGACY_INPUT_MANAGER).
    /// </summary>
    public sealed class StaffClipboardHotkey : MonoBehaviour
    {
        [Tooltip("Key that opens the clipboard while the world is live and a run is active.")]
        [SerializeField] private KeyCode openKey = KeyCode.K;

        public KeyCode OpenKey { get { return openKey; } }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!Input.GetKeyDown(openKey)) return;
            if (UIScreenRules.WorldInputBlocked) return;
            StaffClipboardUI.OpenIfAvailable();
#endif
        }
    }
}
