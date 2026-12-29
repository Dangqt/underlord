using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// System 9 vehicles — the vehicle panel (drive / refuel), runtime-built legacy uGUI via UiKit
    /// (no prefab, no TextMeshPro): put this component under the HUD Canvas (the canvas needs a
    /// GraphicRaycaster and the scene an EventSystem for the row / pill clicks). IScreen Layer
    /// LiveOverlay (1): cursor free, timeScale stays 1.0, input map UI_Live, ScreenId "vehicle".
    /// Registers with UIScreenStack in OnEnable / unregisters in OnDisable and syncs on Open/Close
    /// (same pattern as PauseMenuUI / RecipeBenchUI). IsVisible mirrors IsOpen for WorldTicker's
    /// pauseWhileOpen if main ever adds it (Live layer: the clock keeps running; the normal wiring
    /// is to NOT pause on the vehicle panel).
    ///
    /// Card `VEHICLE_Panel` 820 x 612 centred: kicker THE SEDAN · HRL-0413, gauge title
    /// "The Sedan · 60 / 100" + fuel bar (ui_round_8 track, fill width = FuelFill01 x 764, tone:
    /// green Normal / amber &lt;= 25 % / red &lt;= 10 %), DESTINATIONS list (WorldCatalog.cities:
    /// title "Millport · 3 h · 15 fuel", right-aligned refusal state, amber selection outline on
    /// the selected row), detail line (Drive to ... / refusal reason), [Enter] Drive pill (amber
    /// when the selected row is reachable), [R] Refuel pill ("[R] Refuel 50 — $40" / "[R] Tank
    /// is full." / "[R] Not enough clean cash."), feedback line (green / red) and the keycap hint.
    ///
    /// Actions call the real Core flow through the engine-free VehicleActions: Confirm -> Drive ->
    /// GameManager.TryDrive(cityId) (Core moves the player + car, advances the auto-drive ticks,
    /// burns fuel, logs vehicle_driven and saves); Refuel -> VehicleActions.Refuel ->
    /// GameManager.TryFillUp(vehicleId) (adds up to vehicleRefuelUnits, charges pro-rated clean
    /// cash, logs vehicle_refueled). On refusal the mapped copy is shown in red and the panel
    /// stays open. On a successful drive the scene follow-up runs through CityTravelService:
    /// Core TryDrive has already moved State.player.currentCityId and the car, so the panel calls
    /// CityTravelService.FollowDrive(toCityId, out error) (auto-found in the scene) — the scene
    /// load without a second GameManager.Travel. When that starts a load (IsTravelling) the panel
    /// shows "Driving…" and closes (OnClosed raised); when the destination is simulated-only /
    /// has no scene / no CityTravelService exists the panel stays open, refreshes for the new
    /// city and shows "Drove to … — …". The player spawn / vehicle prop position in the newly
    /// loaded city is the city scene's own concern (Thermometer: entry spawn), not Core's.
    ///
    /// Keys (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER; VehicleFormat.KeyAction):
    /// W/S (or Up/Down) destination, Enter Drive, R Refuel, Esc close. Mouse: click a row to
    /// select, click the Drive / Refuel pills. Mouse clicks need a GraphicRaycaster + EventSystem.
    ///
    /// Entry points: `VehiclePanelUI.OpenForVehicle(gm, vehicleId = null)` (static: finds the
    /// panel in the scene and opens it), `OpenForVehicleInteractable(VehicleInteractable)`
    /// (called by reflection from VehicleInteractable.Interact() — UL.Gameplay cannot reference
    /// UL.UI), or `Open(vehicleId = null)`. Static `Instance` + `OnClosed`; `LastFeedback` keeps
    /// the last feedback line even after the panel closed (e.g. "Driving…").
    ///
    /// Null-safe: with no active run the panel opens with "No run active." and refuses actions.
    /// Never writes WorldState/CityState directly; never touches Time.timeScale.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VehiclePanelUI : MonoBehaviour, IScreen
    {
        public const string RuntimeScreenId = "vehicle";
        public const int MaxRows = 8;
        public const float PanelWidth = 820f;
        public const float PanelHeight = 612f;
        public const float FuelBarX = 28f;
        public const float FuelBarY = -88f;
        public const float FuelBarWidth = 764f;
        public const float FuelBarHeight = 12f;
        public const float RowX = 28f;
        public const float RowWidth = 764f;
        public const float RowHeight = 38f;
        public const float RowTop = -130f;
        public const float RowStep = 42f;

        // node names (main / Mika / tests can Find() them under the panel)
        public const string PanelNodeName = VehicleFormat.PanelName;
        public const string FrameNodeName = "VEHICLE_Frame";
        public const string KickerNodeName = "VEHICLE_Kicker";
        public const string TitleNodeName = "VEHICLE_Title";
        public const string FuelBarNodeName = "VEHICLE_FuelBar";
        public const string FuelFillNodeName = "VEHICLE_FuelFill";
        public const string DestHeadingNodeName = "VEHICLE_DestHeading";
        public const string RowPrefix = "VEHICLE_Row_";
        public const string RowSelPrefix = "VEHICLE_RowSel_";
        public const string RowTitlePrefix = "VEHICLE_RowTitle_";
        public const string RowStatePrefix = "VEHICLE_RowState_";
        public const string DetailNodeName = "VEHICLE_Detail";
        public const string DrivePillNodeName = "VEHICLE_DrivePill";
        public const string DriveLabelNodeName = "VEHICLE_DrivePill_Label";
        public const string RefuelPillNodeName = "VEHICLE_RefuelPill";
        public const string RefuelLabelNodeName = "VEHICLE_RefuelPill_Label";
        public const string FeedbackNodeName = "VEHICLE_Feedback";
        public const string HintNodeName = "VEHICLE_Hint";
        /// <summary>Visible exit pill top-right of the panel (same action as Esc): "Close".</summary>
        public const string CloseNodeName = "VEHICLE_Close";
        public const string CloseLabelNodeName = "VEHICLE_Close_Label";

        private static readonly KeyCode[] ScreenKeys = new KeyCode[]
        {
            KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow,
            KeyCode.Return, KeyCode.KeypadEnter, KeyCode.R, KeyCode.Escape
        };

        private sealed class RowCell
        {
            public GameObject root;
            public Image background;
            public Image selection;
            public Text title;
            public Text state;
            public VehicleRowPointer pointer;
        }

        // ------------------------------------------------------------------ statics

        /// <summary>The live vehicle panel in the scene (null when none is enabled).</summary>
        public static VehiclePanelUI Instance { get; private set; }

        /// <summary>Raised after the panel closes from an open state (Esc, Close(), or a drive that started a scene load).</summary>
        public static Action OnClosed;

        // ------------------------------------------------------------------ state

        private readonly VehiclePanelSession _session = new VehiclePanelSession();
        private readonly List<RowCell> _rowCells = new List<RowCell>();
        private List<VehicleDestinationRow> _rows = new List<VehicleDestinationRow>();
        private GameObject _panel;
        private Button _closeButton;
        private Text _kickerText;
        private Text _titleText;
        private Image _fuelTrack;
        private Image _fuelFill;
        private Text _destHeading;
        private Text _detailText;
        private Image _driveImage;
        private Button _driveButton;
        private Text _driveLabel;
        private Image _refuelImage;
        private Button _refuelButton;
        private Text _refuelLabel;
        private Text _feedbackText;
        private Text _hintText;
        private CityTravelService _travelService;
        private bool _uiReady;
        private bool _subscribed;

        /// <summary>True while the vehicle panel is shown.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Same as IsOpen — public visibility flag for WorldTicker.pauseWhileOpen / UIScreenStack (reflection).</summary>
        public bool IsVisible { get { return IsOpen; } }

        /// <summary>Engine-free session state (vehicle id, selected row, feedback).</summary>
        public VehiclePanelSession Session { get { return _session; } }

        /// <summary>The destination rows last built for the current city / vehicle.</summary>
        public IReadOnlyList<VehicleDestinationRow> Rows { get { return _rows; } }

        /// <summary>Selected destination index (-1 when there are no rows).</summary>
        public int SelectedIndex { get { return _rows.Count == 0 ? -1 : _session.SelectedIndex; } }

        /// <summary>Last feedback line produced by this panel (kept after Close — e.g. "Driving…").</summary>
        public string LastFeedback { get; private set; } = "";

        /// <summary>Error from the last CityTravelService.FollowDrive follow-up ("" when none / accepted).</summary>
        public string LastTravelError { get; private set; } = "";

        /// <summary>True when the last successful drive started a scene load and closed the panel.</summary>
        public bool SceneLoadStarted { get; private set; }

        // ------------------------------------------------------------------ IScreen (LiveOverlay, timeScale 1.0)

        public string ScreenId { get { return RuntimeScreenId; } }
        public UILayer Layer { get { return UILayer.LiveOverlay; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return false; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Live; } }
        public int SortOrder { get { return 0; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            Instance = this;
            Subscribe();
            UIScreenStack.Register(this);
            if (!IsOpen) UiTransition.Deactivate(_panel);
        }

        private void OnDisable()
        {
            Unsubscribe();
            if (IsOpen) CloseInternal(false);
            UIScreenStack.Unregister(this);
            if (Instance == this) Instance = null;
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            GameEvents.OnCashChanged += HandleCashChanged;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            GameEvents.OnCashChanged -= HandleCashChanged;
            _subscribed = false;
        }

        private void HandleStateReplaced()
        {
            if (IsOpen) Refresh();
        }

        private void HandleWorldEvent(WorldEvent worldEvent)
        {
            if (IsOpen) Refresh();
        }

        private void HandleCashChanged(int cleanCash, int dirtyCash)
        {
            if (IsOpen) Refresh();
        }

        // ------------------------------------------------------------------ open / close

        /// <summary>Opens the panel in the scene (static entry point): finds Instance / any VehiclePanelUI and opens it on gm. Returns the panel (null when the scene has none).</summary>
        public static VehiclePanelUI OpenForVehicle(GameManager gm, string vehicleId = null)
        {
            VehiclePanelUI panel = Instance;
            if (panel == null) panel = FindAnyObjectByType<VehiclePanelUI>(FindObjectsInactive.Include);
            if (panel == null) return null;
            panel.OpenInternal(vehicleId);
            return panel;
        }

        /// <summary>Instance open: uses GameManager.Instance.</summary>
        public bool Open(string vehicleId = null)
        {
            return OpenInternal(vehicleId);
        }

        /// <summary>
        /// Reflection hook called by VehicleInteractable.Interact() (UL.Gameplay cannot reference
        /// UL.UI): opens the panel for the interactable's configured vehicle id ("" = the current
        /// car). Always returns true (the panel opens even without a run: "No run active.").
        /// </summary>
        public bool OpenForVehicleInteractable(VehicleInteractable interactable)
        {
            string id = interactable != null ? (interactable.ConfiguredVehicleId ?? "") : "";
            OpenInternal(id);
            return true;
        }

        private bool OpenInternal(string vehicleId)
        {
            EnsureUi();
            SceneLoadStarted = false;
            LastTravelError = "";
            _session.Open(vehicleId);
            GameManager gm = GameManager.Instance;
            bool runActive = VehicleActions.RunActive(gm);
            if (!runActive)
            {
                _session.SetFeedback(VehicleFormat.NoRunActive, true);
                LastFeedback = VehicleFormat.NoRunActive;
            }
            else
            {
                VehicleTuning tuning;
                List<VehicleDestinationRow> rows = VehicleActions.Destinations(gm, _session.VehicleId, out tuning);
                int sel = VehicleFormat.DefaultSelection(rows);
                _session.Select(sel < 0 ? 0 : sel, rows.Count);
            }
            IsOpen = true;
            UiTransition.Activate(_panel);
            UIScreenStack.Sync(this);
            Refresh();
            return true;
        }

        /// <summary>Closes the panel (hides it, syncs the UI stack, raises OnClosed).</summary>
        public void Close()
        {
            if (!IsOpen) return;
            CloseInternal(true);
        }

        private void CloseInternal(bool raiseClosed)
        {
            _session.Close();
            IsOpen = false;
            UiTransition.Deactivate(_panel);
            UIScreenStack.Sync(this);
            if (raiseClosed)
            {
                Action handler = OnClosed;
                if (handler != null) handler();
            }
        }

        // ------------------------------------------------------------------ selection

        /// <summary>Moves the destination selection by delta (wraps over the rows). Returns true when it changed.</summary>
        public bool MoveSelection(int delta)
        {
            if (!IsOpen) return false;
            bool changed = _session.Move(delta, _rows != null ? _rows.Count : 0);
            Refresh();
            return changed;
        }

        /// <summary>Selects a destination row (clamped to the rows).</summary>
        public void SelectRow(int index)
        {
            if (!IsOpen) return;
            _session.Select(index, _rows != null ? _rows.Count : 0);
            Refresh();
        }

        /// <summary>Mouse click on a destination row: selects it.</summary>
        public void HandleRowClick(int index)
        {
            if (!IsOpen) return;
            SelectRow(index);
        }

        // ------------------------------------------------------------------ actions

        /// <summary>
        /// Drive (Enter / Drive pill): calls VehicleActions.Drive -> GameManager.TryDrive for the
        /// selected destination. On refusal: red feedback, the panel stays open. On success: the
        /// car + player city moved in Core; the scene follow-up runs through CityTravelService.
        /// FollowDrive (auto-found). If a scene load starts the panel shows "Driving…" and closes;
        /// otherwise it refreshes for the new city and shows the "Drove to …" line.
        /// </summary>
        public void Confirm()
        {
            if (!IsOpen) return;
            GameManager gm = GameManager.Instance;
            VehicleDriveOutcome outcome = VehicleActions.Drive(gm, _session.VehicleId, _session.SelectedIndex, _session);
            LastFeedback = outcome != null ? (outcome.feedback ?? "") : "";
            if (outcome == null || !outcome.success)
            {
                Refresh();
                return;
            }

            bool sceneLoadStarted = false;
            CityTravelService travel = ResolveTravelService();
            if (travel != null)
            {
                string travelError;
                bool accepted;
                try { accepted = travel.FollowDrive(outcome.cityId, out travelError); }
                catch (Exception) { accepted = false; travelError = "travel follow-up failed"; }
                LastTravelError = accepted ? "" : (travelError ?? "");
                sceneLoadStarted = accepted && travel.IsTravelling;
            }
            SceneLoadStarted = sceneLoadStarted;
            if (sceneLoadStarted)
            {
                _session.SetFeedback(VehicleFormat.DrivingLine, false);
                LastFeedback = VehicleFormat.DrivingLine;
                Refresh();
                Close();
                return;
            }
            Refresh();
        }

        /// <summary>
        /// Refuel (R / Refuel pill): calls VehicleActions.Refuel -> GameManager.TryFillUp for the
        /// vehicle (adds up to vehicleRefuelUnits, clamps to tank room, charges clean cash).
        /// Feedback: "Refuelled 50 — $40." or the mapped refusal; panel stays open.
        /// </summary>
        public void Refuel()
        {
            if (!IsOpen) return;
            VehicleActions.Refuel(GameManager.Instance, _session.VehicleId, _session);
            LastFeedback = _session.Feedback;
            Refresh();
        }

        private CityTravelService ResolveTravelService()
        {
            if (_travelService != null) return _travelService;
            _travelService = FindAnyObjectByType<CityTravelService>(FindObjectsInactive.Include);
            return _travelService;
        }

        // ------------------------------------------------------------------ update (keys)

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!IsOpen) return;
            // Legacy-key ownership: ignore keys while another screen ranks above this one
            // (e.g. a System/Meta confirmation over this panel); pointer clicks are already
            // blocked by the top panel's raycast target.
            if (!UIScreenStack.IsTop(this)) return;
            for (int i = 0; i < ScreenKeys.Length; i++)
            {
                KeyCode key = ScreenKeys[i];
                if (Input.GetKeyDown(key) && HandleKey(key)) return;
            }
#endif
        }

        private bool HandleKey(KeyCode key)
        {
            VehiclePanelKey action = VehicleFormat.KeyAction(key.ToString(), false);
            switch (action)
            {
                case VehiclePanelKey.Up: MoveSelection(-1); return true;
                case VehiclePanelKey.Down: MoveSelection(1); return true;
                case VehiclePanelKey.Drive: Confirm(); return true;
                case VehiclePanelKey.Refuel: Refuel(); return true;
                case VehiclePanelKey.Close: Close(); return true;
                default: return false;
            }
        }

        // ------------------------------------------------------------------ ui build

        private void EnsureUi()
        {
            if (_uiReady && _panel != null) return;
            BuildRuntime();
            _uiReady = true;
        }

        private void BuildRuntime()
        {
            Image bg = UiKit.MakeSizedImage(transform, PanelNodeName, UiKit.Round16(), UiKit.Panel,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, PanelWidth, PanelHeight, true);
            _panel = bg.gameObject;
            UiKit.EnsureMask(bg);
            UiKit.MakeImage(_panel.transform, FrameNodeName, UiKit.Outline16(), UiKit.Line,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);

            _kickerText = UiKit.MakeText(_panel.transform, KickerNodeName, "", 13, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -20f, 600f, 20f);
            _titleText = UiKit.MakeText(_panel.transform, TitleNodeName, "", 28, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -42f, 620f, 38f);
            // Visible exit: "Close" pill top-right of the panel (Esc also closes).
            Image closeChip = UiKit.MakeSizedImage(_panel.transform, CloseNodeName, UiKit.Pill(), UiKit.Panel2,
                1f, 1f, 1f, 1f, -24f, -14f, 132f, 44f, true);
            _closeButton = closeChip.gameObject.AddComponent<Button>();
            _closeButton.targetGraphic = closeChip;
            Text closeLabel = UiKit.MakeText(closeChip.transform, CloseLabelNodeName, "Close", 16, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(closeLabel.gameObject), 4f, 2f, 4f, 2f);
            _closeButton.onClick.AddListener(HandleCloseClicked);

            _fuelTrack = UiKit.MakeSizedImage(_panel.transform, FuelBarNodeName, UiKit.Round8(), new Color(UiKit.Bg.r, UiKit.Bg.g, UiKit.Bg.b, 0.85f),
                0f, 1f, 0f, 1f, FuelBarX, FuelBarY, FuelBarWidth, FuelBarHeight, false);
            _fuelFill = UiKit.MakeSizedImage(_panel.transform, FuelFillNodeName, UiKit.Round8(), UiKit.Green,
                0f, 1f, 0f, 1f, FuelBarX, FuelBarY, FuelBarWidth, FuelBarHeight, false);

            _destHeading = UiKit.MakeText(_panel.transform, DestHeadingNodeName, VehicleFormat.DestinationsHeading, 12, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -108f, 400f, 18f);
            for (int i = 0; i < MaxRows; i++)
            {
                _rowCells.Add(CreateRowCell(_panel.transform, i));
            }

            _detailText = UiKit.MakeText(_panel.transform, DetailNodeName, "", 17, UiKit.Cream, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -474f, 764f, 24f);

            Text driveLabel;
            _driveImage = MakePillButton(_panel.transform, DrivePillNodeName, VehicleFormat.DrivePillLabel, 28f, -504f, 270f, 40f, UiKit.Amber, UiKit.Ink, 17, out _driveButton, out driveLabel);
            _driveLabel = driveLabel;
            _driveButton.onClick.AddListener(HandleDriveClicked);

            Text refuelLabel;
            _refuelImage = MakePillButton(_panel.transform, RefuelPillNodeName, VehicleFormat.RefuelPrefix, 310f, -504f, 360f, 40f, UiKit.Panel2, UiKit.Cream, 17, out _refuelButton, out refuelLabel);
            _refuelLabel = refuelLabel;
            _refuelButton.onClick.AddListener(HandleRefuelClicked);

            _feedbackText = UiKit.MakeText(_panel.transform, FeedbackNodeName, "", 16, UiKit.Green, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -552f, 764f, 24f);
            _hintText = UiKit.MakeText(_panel.transform, HintNodeName, VehicleFormat.Hint, 17, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -580f, 764f, 24f);

            UiTransition.Deactivate(_panel);
        }

        private RowCell CreateRowCell(Transform parent, int index)
        {
            int n = index + 1;
            float y = RowTop - index * RowStep;
            Image rowBg = UiKit.MakeSizedImage(parent, RowPrefix + n, UiKit.Round8(), UiKit.Panel,
                0f, 1f, 0f, 1f, RowX, y, RowWidth, RowHeight, true);
            RowCell cell = new RowCell();
            cell.root = rowBg.gameObject;
            cell.background = rowBg;
            cell.selection = UiKit.MakeImage(rowBg.transform, RowSelPrefix + n, UiKit.Outline16(), UiKit.Amber,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
            cell.selection.gameObject.SetActive(false);
            cell.title = UiKit.MakeText(rowBg.transform, RowTitlePrefix + n, "", 17, UiKit.Cream, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 14f, -5f, 420f, 28f);
            cell.state = UiKit.MakeText(rowBg.transform, RowStatePrefix + n, "", 13, UiKit.Red, true, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -14f, -8f, 320f, 22f);
            cell.pointer = rowBg.gameObject.AddComponent<VehicleRowPointer>();
            cell.pointer.owner = this;
            cell.pointer.index = index;
            SetActiveSafe(cell.root, false);
            return cell;
        }

        private Image MakePillButton(Transform parent, string name, string label, float x, float y, float w, float h, Color bg, Color fg, int fontSize, out Button button, out Text labelText)
        {
            Image img = UiKit.MakeSizedImage(parent, name, UiKit.Pill(), bg, 0f, 1f, 0f, 1f, x, y, w, h, true);
            button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            labelText = UiKit.MakeText(img.transform, name + "_Label", label, fontSize, fg, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, w, h);
            UiKit.Stretch(UiKit.RectOf(labelText.gameObject));
            return img;
        }

        private void HandleCloseClicked()
        {
            Close();
        }

        private void HandleDriveClicked()
        {
            Confirm();
        }

        private void HandleRefuelClicked()
        {
            Refuel();
        }

        // ------------------------------------------------------------------ refresh

        /// <summary>Re-reads Core (vehicle, catalog cities, travel ticks, clean cash) and repaints the card, rows, pills, feedback and hint.</summary>
        public void Refresh()
        {
            if (!_uiReady || _panel == null || !IsOpen) return;
            GameManager gm = GameManager.Instance;
            bool runActive = VehicleActions.RunActive(gm);
            VehicleState vehicle = runActive ? VehicleActions.ResolveVehicle(gm, _session.VehicleId) : null;
            VehicleTuning tuning;
            _rows = runActive ? VehicleActions.Destinations(gm, vehicle, out tuning) : new List<VehicleDestinationRow>();
            if (_rows.Count == 0) _session.Select(0, 0);
            else _session.Select(_session.SelectedIndex, _rows.Count);

            int cap = VehicleRules.TankCapacity(gm != null ? gm.Config : null);
            bool hasVehicle = vehicle != null;
            int fuel = hasVehicle ? vehicle.fuel : 0;

            // header + fuel bar
            _kickerText.text = hasVehicle ? VehicleFormat.Kicker(vehicle.displayName, vehicle.plate) : "";
            _titleText.text = hasVehicle
                ? VehicleFormat.GaugeLine(vehicle.displayName, fuel, cap)
                : (runActive ? VehicleFormat.NoVehicle : VehicleFormat.NoRunActive);
            _titleText.color = hasVehicle ? UiKit.Cream : UiKit.Muted;
            float fill01 = hasVehicle ? VehicleFormat.FuelFill01(fuel, cap) : 0f;
            float fillWidth = FuelBarWidth * fill01;
            if (fillWidth > 0f && fillWidth < 1f) fillWidth = 1f;
            SetActiveSafe(_fuelFill.gameObject, hasVehicle && fillWidth >= 1f);
            if (hasVehicle && fillWidth >= 1f)
            {
                UiKit.Place(UiKit.RectOf(_fuelFill.gameObject), 0f, 1f, 0f, 1f, FuelBarX, FuelBarY, fillWidth, FuelBarHeight);
                _fuelFill.color = ToneColor(VehicleFormat.FuelTone(fuel, cap));
            }

            // destination rows
            int rowCount = _rows.Count;
            for (int i = 0; i < _rowCells.Count; i++)
            {
                RowCell cell = _rowCells[i];
                if (i >= rowCount)
                {
                    SetActiveSafe(cell.root, false);
                    continue;
                }
                VehicleDestinationRow row = _rows[i];
                SetActiveSafe(cell.root, true);
                bool selected = _session.SelectedIndex == i;
                cell.background.color = selected ? UiKit.Panel2 : UiKit.Panel;
                SetActiveSafe(cell.selection.gameObject, selected);
                cell.pointer.owner = this;
                cell.pointer.index = i;
                cell.title.text = row.title;
                cell.title.color = selected ? UiKit.Cream : (row.reachable ? UiKit.Cream : UiKit.Muted);
                cell.state.text = row.state;
                cell.state.color = row.reachable ? UiKit.Muted : (row.here ? UiKit.Muted : UiKit.Red);
            }

            // detail line for the selected destination
            bool canDrive = false;
            string detail = "";
            if (!runActive)
            {
                detail = VehicleFormat.NoRunActive;
            }
            else if (!hasVehicle)
            {
                detail = VehicleFormat.NoVehicle;
            }
            else if (rowCount > 0 && _session.SelectedIndex >= 0 && _session.SelectedIndex < rowCount)
            {
                VehicleDestinationRow sel = _rows[_session.SelectedIndex];
                detail = VehicleFormat.DetailLine(sel);
                canDrive = VehicleFormat.CanDrive(sel);
            }
            _detailText.text = detail;
            _detailText.color = canDrive ? UiKit.Cream : UiKit.Muted;

            // drive pill
            Color driveBg = canDrive ? UiKit.Amber : UiKit.Panel2;
            Color driveFg = canDrive ? UiKit.Ink : UiKit.Muted;
            UiKit.Style(_driveImage, UiKit.Pill(), driveBg, true);
            if (_driveButton != null) _driveButton.targetGraphic = _driveImage;
            _driveLabel.color = driveFg;

            // refuel pill
            string refuelBase = !runActive
                ? VehicleFormat.NoRunActive
                : (hasVehicle ? VehicleActions.RefuelLabel(gm, vehicle) : VehicleFormat.NoVehicle);
            bool refuelReady = hasVehicle && refuelBase.StartsWith("Refuel ", StringComparison.Ordinal);
            _refuelLabel.text = VehicleFormat.RefuelPillLabel(refuelBase);
            UiKit.Style(_refuelImage, UiKit.Pill(), refuelReady ? UiKit.Panel2 : UiKit.Panel, true);
            if (_refuelButton != null) _refuelButton.targetGraphic = _refuelImage;
            _refuelLabel.color = refuelReady ? UiKit.Cream : UiKit.Muted;

            // feedback + hint
            _feedbackText.text = _session.Feedback;
            _feedbackText.color = _session.FeedbackIsError ? UiKit.Red : UiKit.Green;
            _hintText.text = VehicleFormat.Hint;
        }

        private static Color ToneColor(VehicleFuelTone tone)
        {
            switch (tone)
            {
                case VehicleFuelTone.Critical: return UiKit.Red;
                case VehicleFuelTone.Low: return UiKit.Amber;
                default: return UiKit.Green;
            }
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }

    /// <summary>Mouse click on one destination row (uGUI EventSystem): selects that row.</summary>
    public sealed class VehicleRowPointer : MonoBehaviour, IPointerClickHandler
    {
        public VehiclePanelUI owner;
        public int index;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (owner != null) owner.HandleRowClick(index);
        }
    }
}
