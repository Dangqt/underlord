using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 2 Mixing / Recipe Bench screen (user spec: input slots Base Product + 1..3 Mix-ins,
    /// preview of predicted effects / mutations, batch name field, Start Mix trigger).
    /// Runtime-built legacy uGUI via UiKit (no prefab, no TextMeshPro): put this component under
    /// the HUD Canvas (the canvas needs a GraphicRaycaster and the scene an EventSystem for
    /// mouse clicks and the InputField keyboard focus).
    ///
    /// IScreen (UIScreenStack): Layer LiveOverlay (1) — cursor free, timeScale stays 1.0,
    /// input map UI_Live — ScreenId "recipe_bench", BlocksWorldInput true, PausesTime false.
    /// Registered in OnEnable / unregistered in OnDisable and synced on Open / Close (like
    /// PauseMenuUI). IsVisible mirrors IsOpen for WorldTicker.pauseWhileOpen (reflection).
    ///
    /// Layout (1920 x 1080 design space): dim #0F0D0C alpha 0.86 backdrop (`RECIPE_BENCH_Panel`)
    /// + ui_outline_16 frame, title MIXING BENCH, base-product subtitle, left column: 4 input
    /// cells 96 x 96 (ui_round_8 + icons or text glyph, amber selection outline, empty "+") with
    /// role + item label and A/D/X pills, the pour-order hint line ("Pour order matters — some
    /// pairs react (+$) or clash (−$)"), batch-name InputField (placeholder Batch name hint);
    /// right pane: EFFECT PREVIEW (up to 8 rows with effect icon + label, at Q100), mutation chain
    /// line, Q110+ gate line, POUR ORDER line (Core's orderNote prefixed "Pour order: …" — amber
    /// for a reaction bonus, red for a clash, muted for a tie-only rule — hidden when the batch has
    /// no order rule), PRICE line ("Price $34 (incl. +$6 order bonus)" / "Price $22 (incl. -$4
    /// order clash)" / "Price $28"), STASH CHECK (uses line + ingredients-in-stock line +
    /// refusal/warn line); footer: feedback line (green / red; the success line carries the order
    /// tag "· order +$6 · $34." / "· clash -$3 · $22." when an order rule fired), Start Mix pill,
    /// keycap hint.
    ///
    /// Start Mix (Confirm) runs RecipeBenchActions.StartMix: the real Core mix at Q100 (the
    /// bench's direct mix through MixCalculator.Evaluate + GameManager.TryConsumeIngredient +
    /// GameManager.AddBottle; see RecipeBenchActions for the documented Core gaps). The tactile
    /// MixStation pour/shake minigame remains the other entry to mixing; the bench does not
    /// drive it.
    ///
    /// Keys (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER; mapped by
    /// RecipeBenchFormat.KeyAction): W/S select slots 0..3, A/D cycle the active slot (base
    /// product in slot 0, ingredient in slots 1..3 — "" -> products/ingredients -> ""), X remove
    /// the active mix-in, N edit the batch name (or click the name field; Enter commits, Esc
    /// cancels typing without closing), Enter (when not typing) Start Mix, Esc close. Mouse:
    /// click a cell to select it, right-click a mix-in cell to remove it, A/D/X pills, Start
    /// pill, name field.
    ///
    /// Open entry points: `OpenForLab(GameManager gm)` (HUD button / API), `OpenForBench(
    /// LabBenchInteractable bench)` (invoked by reflection from LabBenchInteractable.Interact()
    /// when `openScreenOnInteract` is on and a RecipeBenchUI exists in the scene — UL.Gameplay
    /// cannot reference UL.UI), or `Open()`. Static `Instance` = the active screen component;
    /// static `OnClosed` is raised after the screen closes from an open state.
    ///
    /// Null-safe: with no active run the screen opens, shows "No run active." in the feedback
    /// row and refuses every action with the same line. Never writes WorldState/CityState
    /// directly — Core state changes only through the public GameManager verbs in
    /// RecipeBenchActions.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RecipeBenchUI : MonoBehaviour, IScreen
    {
        public const string RuntimeScreenId = "recipe_bench";
        /// <summary>Visible exit pill top-right inside the frame (same action as Esc): "Close".</summary>
        public const string CloseNodeName = "BENCH_Close";
        public const string CloseLabelNodeName = "BENCH_Close_Label";

        // ------------------------------------------------------------------ layout constants

        private const float SlotCellSize = 96f;
        private const float SlotRowStep = 116f;
        private const float RightRowStep = 34f;
        private const float RightRowsTop = -50f;

        private static readonly KeyCode[] ScreenKeys = new KeyCode[]
        {
            KeyCode.W, KeyCode.S, KeyCode.A, KeyCode.D,
            KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
            KeyCode.X, KeyCode.Delete, KeyCode.Backspace,
            KeyCode.N, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Escape
        };

        private sealed class SlotCell
        {
            public GameObject root;
            public Image background;
            public Image selection;
            public Image icon;
            public Text glyph;
            public Text shortLabel;
            public Text roleText;
            public Text labelText;
        }

        private sealed class PreviewRow
        {
            public GameObject root;
            public Image icon;
            public Text glyph;
            public Text label;
        }

        // ------------------------------------------------------------------ statics

        /// <summary>The live bench screen in the scene (null when none is enabled).</summary>
        public static RecipeBenchUI Instance { get; private set; }

        /// <summary>Raised after the screen closes from an open state (Esc, Close(), OnDisable while open raises nothing).</summary>
        public static Action OnClosed;

        // ------------------------------------------------------------------ state

        private readonly RecipeBenchSession _session = new RecipeBenchSession();
        private readonly List<SlotCell> _slotCells = new List<SlotCell>();
        private readonly List<PreviewRow> _previewRows = new List<PreviewRow>();
        private readonly Dictionary<string, Sprite> _iconCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        private string _benchSiteId = "";
        private GameObject _panel;
        private Button _closeButton;
        private RectTransform _leftRoot;
        private RectTransform _rightRoot;
        private Text _titleText;
        private Text _subtitleText;
        private Text _previewHeading;
        private Text _previewNote;
        private Text _previewEmpty;
        private Text _chainHeading;
        private Text _chainLine;
        private Text _gateLine;
        private Text _orderHintText;
        private Text _orderLine;
        private Text _priceLine;
        private Text _stockHeading;
        private Text _usesLine;
        private Text _stockLine;
        private Text _warnText;
        private Text _nameHeading;
        private InputField _nameField;
        private Text _nameText;
        private Text _namePlaceholder;
        private Image _startImage;
        private Button _startButton;
        private Text _startLabel;
        private Image _prevImage;
        private Button _prevButton;
        private Image _nextImage;
        private Button _nextButton;
        private Image _removeImage;
        private Button _removeButton;
        private Text _feedbackText;
        private Text _hintText;
        private bool _uiReady;
        private bool _subscribed;
        private bool _suppressName;

        /// <summary>True while the bench screen is shown.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Same as IsOpen — public visibility flag for WorldTicker.pauseWhileOpen / UIScreenStack (reflection).</summary>
        public bool IsVisible { get { return IsOpen; } }

        /// <summary>Engine-free session state (slots, selection, batch name, typing flag, feedback).</summary>
        public RecipeBenchSession Session { get { return _session; } }

        /// <summary>Site id of the LabBenchInteractable that opened the screen ("" when opened via OpenForLab/Open).</summary>
        public string BenchSiteId { get { return _benchSiteId; } }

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
            GameEvents.OnStateReplaced += HandleStateChanged;
            GameEvents.OnBottlesChanged += HandleBottlesChanged;
            GameEvents.OnIngredientsChanged += HandleIngredientsChanged;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            GameEvents.OnStateReplaced -= HandleStateChanged;
            GameEvents.OnBottlesChanged -= HandleBottlesChanged;
            GameEvents.OnIngredientsChanged -= HandleIngredientsChanged;
            _subscribed = false;
        }

        private void HandleStateChanged()
        {
            if (IsOpen) Refresh();
        }

        private void HandleBottlesChanged(int carried, int crate)
        {
            if (IsOpen) Refresh();
        }

        private void HandleIngredientsChanged(string ingredientId, int newCount)
        {
            if (IsOpen) Refresh();
        }

        // ------------------------------------------------------------------ open / close

        /// <summary>Opens the bench screen (no arguments entry point).</summary>
        public void Open()
        {
            OpenForLab(GameManager.Instance);
        }

        /// <summary>
        /// Opens the bench for a run: resets the session (no base, no mix-ins, slot 0 selected,
        /// empty batch name), shows the panel and refreshes from Core. With no active run the
        /// screen still opens with "No run active." feedback. Returns true (the screen is open).
        /// </summary>
        public bool OpenForLab(GameManager gm)
        {
            EnsureUi();
            _benchSiteId = "";
            _session.Open();
            GameManager live = GameManager.Instance;
            bool runActive = live != null && live.State != null && live.State.player != null && live.Config != null && live.Catalog != null;
            if (!runActive) _session.SetFeedback(RecipeBenchFormat.NoRunActive, true);
            IsOpen = true;
            UiTransition.Activate(_panel);
            UIScreenStack.Sync(this);
            Refresh();
            return true;
        }

        /// <summary>Opens the bench from a LabBenchInteractable (called by reflection from UL.Gameplay); remembers its site id.</summary>
        public bool OpenForBench(LabBenchInteractable bench)
        {
            bool opened = OpenForLab(GameManager.Instance);
            _benchSiteId = bench != null ? (bench.SiteId ?? "") : "";
            return opened;
        }

        /// <summary>Closes the bench (cancels typing, hides the panel, syncs the UI stack, raises OnClosed).</summary>
        public void Close()
        {
            if (!IsOpen) return;
            CloseInternal(true);
        }

        private void CloseInternal(bool raiseClosed)
        {
            EndNameEditInternal(false);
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

        // ------------------------------------------------------------------ selection / slots

        /// <summary>Selects an input cell 0..3 (clamped) and refreshes.</summary>
        public void SelectSlot(int slot)
        {
            if (!IsOpen) return;
            _session.SelectSlot(slot);
            Refresh();
        }

        /// <summary>Moves the selection by dy within 0..3 (clamped). Returns true when it changed.</summary>
        public bool MoveSelection(int dy)
        {
            if (!IsOpen) return false;
            bool moved = _session.MoveSlot(dy);
            Refresh();
            return moved;
        }

        /// <summary>
        /// Cycles the active slot (slot 0 = base product through "" + catalog products, slots
        /// 1..3 = mix-in through "" + catalog ingredients). Clears the stale feedback on change.
        /// </summary>
        public bool Cycle(int direction)
        {
            if (!IsOpen) return false;
            GameManager gm = GameManager.Instance;
            RecipeBenchCatalog snapshot = RecipeBenchActions.Snapshot(gm != null ? gm.Catalog : null);
            bool changed = _session.Cycle(direction, snapshot);
            if (changed) _session.ClearFeedback();
            Refresh();
            return changed;
        }

        /// <summary>Removes the active mix-in (slot 0 refuses with "Slot 0 is the base product."). Returns true when cleared.</summary>
        public bool RemoveActive()
        {
            if (!IsOpen) return false;
            if (_session.SelectedSlot == RecipeBenchFormat.BaseSlotIndex)
            {
                _session.SetFeedback(RecipeBenchFormat.BaseStays, true);
                Refresh();
                return false;
            }
            bool removed = _session.RemoveActive();
            if (removed) _session.ClearFeedback();
            else _session.SetFeedback(RecipeBenchFormat.NothingToRemove, false);
            Refresh();
            return removed;
        }

        /// <summary>Right-click handler: selects the cell, then removes it when it is a mix-in.</summary>
        public void RemoveSlotAt(int slot)
        {
            if (!IsOpen) return;
            _session.SelectSlot(slot);
            if (slot == RecipeBenchFormat.BaseSlotIndex)
            {
                Refresh();
                return;
            }
            if (_session.MixInAt(slot).Length > 0) _session.SetMixIn(slot, "");
            Refresh();
        }

        /// <summary>Sets the base product id directly ("" clears); clears stale feedback on change.</summary>
        public bool SetBase(string productId)
        {
            if (!IsOpen) return false;
            bool changed = _session.SetBase(productId);
            if (changed) _session.ClearFeedback();
            Refresh();
            return changed;
        }

        /// <summary>Sets the mix-in of slot 1..3 directly ("" clears); clears stale feedback on change.</summary>
        public bool SetMixIn(int slot, string ingredientId)
        {
            if (!IsOpen) return false;
            string before = _session.MixInAt(slot);
            bool ok = _session.SetMixIn(slot, ingredientId);
            if (ok && before != _session.MixInAt(slot)) _session.ClearFeedback();
            Refresh();
            return ok;
        }

        /// <summary>Mouse click on a cell: left click selects it (right click is RemoveSlotAt).</summary>
        public void HandleSlotClick(int slot, bool rightButton)
        {
            if (!IsOpen) return;
            if (rightButton) RemoveSlotAt(slot);
            else SelectSlot(slot);
        }

        // ------------------------------------------------------------------ batch name typing

        /// <summary>Starts editing the batch name (N key / clicking the field): focuses the InputField.</summary>
        public void BeginTyping()
        {
            if (!IsOpen) return;
            _session.BeginTyping();
            if (_nameField != null)
            {
                _suppressName = true;
                _nameField.text = _session.BatchName;
                _suppressName = false;
                _nameField.ActivateInputField();
                _nameField.Select();
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_nameField.gameObject);
            }
            Refresh();
        }

        /// <summary>
        /// Commits a batch name (Enter / field end-edit / API): when typing, ends typing with the
        /// sanitized text; when not typing, still accepts the sanitized name. Keeps the screen open.
        /// </summary>
        public void CommitTyping(string text)
        {
            if (!IsOpen) return;
            if (_session.IsTyping) _session.EndTyping(true, text ?? "");
            else _session.CommitBatchName(text ?? "");
            EndNameEditInternal(true);
            Refresh();
        }

        /// <summary>Cancels typing (Esc): restores the batch name from before editing, keeps the screen open.</summary>
        public void CancelTyping()
        {
            if (!IsOpen) return;
            _session.EndTyping(false, "");
            EndNameEditInternal(false);
            Refresh();
        }

        private void EndNameEditInternal(bool commit)
        {
            if (_session.IsTyping) _session.EndTyping(commit, _nameField != null ? _nameField.text : _session.BatchName);
            if (_nameField != null)
            {
                _suppressName = true;
                if (_nameField.text != _session.BatchName) _nameField.text = _session.BatchName;
                _suppressName = false;
                _nameField.DeactivateInputField();
            }
            if (EventSystem.current != null && _nameField != null && EventSystem.current.currentSelectedGameObject == _nameField.gameObject)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void HandleNameChanged(string value)
        {
            if (_suppressName) return;
            _session.SetBatchNameTyping(value ?? "");
            if (_nameField != null && _nameField.text != _session.BatchName)
            {
                _suppressName = true;
                _nameField.text = _session.BatchName;
                _suppressName = false;
            }
        }

        private void HandleNameEndEdit(string value)
        {
            if (_suppressName) return;
            if (_session.IsTyping) CommitTyping(value);
        }

        // ------------------------------------------------------------------ Start Mix

        /// <summary>
        /// Start Mix (Enter when not typing / Start pill). While typing, Enter only commits the
        /// batch name. Otherwise runs RecipeBenchActions.StartMix: on success the feedback line
        /// is the green "Mixed …" copy; on refusal it is the red refusal copy and the screen stays
        /// open. The chosen recipe stays in the slots so batches can be repeated.
        /// </summary>
        public void Confirm()
        {
            if (!IsOpen) return;
            if (_session.IsTyping)
            {
                CommitTyping(_nameField != null ? _nameField.text : _session.BatchName);
                return;
            }
            GameManager gm = GameManager.Instance;
            string feedback;
            MixResult mix = RecipeBenchActions.StartMix(gm, _session, out feedback);
            _session.SetFeedback(feedback, mix == null);
            Refresh();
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

            // Clicking the InputField focuses it through the EventSystem: start "typing" mode.
            if (!_session.IsTyping && _nameField != null && EventSystem.current != null
                && EventSystem.current.currentSelectedGameObject == _nameField.gameObject)
            {
                _session.BeginTyping();
                _suppressName = true;
                _nameField.text = _session.BatchName;
                _suppressName = false;
                Refresh();
            }

            if (_session.IsTyping)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    CancelTyping();
                    return;
                }
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    CommitTyping(_nameField != null ? _nameField.text : _session.BatchName);
                    return;
                }
                return; // the InputField consumes character keys itself
            }

            for (int i = 0; i < ScreenKeys.Length; i++)
            {
                KeyCode key = ScreenKeys[i];
                if (Input.GetKeyDown(key) && HandleKey(key)) return;
            }
#endif
        }

        private bool HandleKey(KeyCode key)
        {
            RecipeBenchKey action = RecipeBenchFormat.KeyAction(key.ToString(), false);
            switch (action)
            {
                case RecipeBenchKey.Up: MoveSelection(-1); return true;
                case RecipeBenchKey.Down: MoveSelection(1); return true;
                case RecipeBenchKey.Left: Cycle(-1); return true;
                case RecipeBenchKey.Right: Cycle(1); return true;
                case RecipeBenchKey.Remove: RemoveActive(); return true;
                case RecipeBenchKey.Name: BeginTyping(); return true;
                case RecipeBenchKey.Start: Confirm(); return true;
                case RecipeBenchKey.Close: Close(); return true;
                default: return false;
            }
        }

        // ------------------------------------------------------------------ ui build

        private void EnsureUi()
        {
            if (_uiReady && _panel != null) return;
            BuildRuntimeScreen();
            _uiReady = true;
        }

        private void BuildRuntimeScreen()
        {
            GameObject panel = UiKit.NewUiObject(RecipeBenchFormat.PanelName, transform);
            _panel = panel;
            UiKit.Stretch(UiKit.RectOf(panel));
            Image bg = panel.AddComponent<Image>();
            Color dim = new Color(UiKit.Bg.r, UiKit.Bg.g, UiKit.Bg.b, 0.86f);
            UiKit.Style(bg, UiKit.Round16(), dim, true);
            UiKit.MakeImage(panel.transform, "RECIPE_BENCH_Frame", UiKit.Outline16(), UiKit.Line,
                Vector2.zero, new Vector2(1f, 1f), new Vector2(40f, 40f), new Vector2(-40f, -40f), false);

            _titleText = UiKit.MakeText(panel.transform, "RB_Title", RecipeBenchFormat.ScreenTitle, 32, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 100f, -60f, 900f, 44f);
            // Visible exit: "Close" pill top-right inside the frame (Esc also closes).
            Image closeChip = UiKit.MakeSizedImage(panel.transform, CloseNodeName, UiKit.Pill(), UiKit.Panel2,
                1f, 1f, 1f, 1f, -100f, -52f, 132f, 44f, true);
            _closeButton = closeChip.gameObject.AddComponent<Button>();
            _closeButton.targetGraphic = closeChip;
            Text closeLabel = UiKit.MakeText(closeChip.transform, CloseLabelNodeName, "Close", 16, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(closeLabel.gameObject), 4f, 2f, 4f, 2f);
            _closeButton.onClick.AddListener(HandleCloseClicked);
            _subtitleText = UiKit.MakeText(panel.transform, "RB_Subtitle", RecipeBenchFormat.PickBase, 20, UiKit.Cream, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 100f, -104f, 900f, 28f);

            Text inputsHeading = UiKit.MakeText(panel.transform, "RB_InputsHeading", RecipeBenchFormat.InputsHeading, 16, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 100f, -158f, 600f, 24f);
            inputsHeading.name = "RB_InputsHeading";

            GameObject leftGo = UiKit.NewUiObject("RB_Left", panel.transform);
            _leftRoot = UiKit.RectOf(leftGo);
            UiKit.Place(_leftRoot, 0f, 1f, 0f, 1f, 100f, -190f, 760f, 520f);
            for (int i = 0; i < RecipeBenchFormat.SlotCount; i++)
            {
                _slotCells.Add(CreateSlotCell(_leftRoot, i));
            }

            Text prevLabel;
            Text nextLabel;
            Text removeLabel;
            _prevImage = MakePillButton(_leftRoot, "RB_ArrowLeft", RecipeBenchFormat.PrevLabel, 0f, -460f, 150f, 40f, UiKit.Panel2, UiKit.Cream, 16, out _prevButton, out prevLabel);
            _nextImage = MakePillButton(_leftRoot, "RB_ArrowRight", RecipeBenchFormat.NextLabel, 164f, -460f, 150f, 40f, UiKit.Panel2, UiKit.Cream, 16, out _nextButton, out nextLabel);
            _removeImage = MakePillButton(_leftRoot, "RB_Remove", RecipeBenchFormat.RemoveLabel, 328f, -460f, 170f, 40f, UiKit.Panel2, UiKit.Cream, 16, out _removeButton, out removeLabel);
            _prevButton.onClick.AddListener(HandlePrevClicked);
            _nextButton.onClick.AddListener(HandleNextClicked);
            _removeButton.onClick.AddListener(HandleRemoveClicked);
            // Pour-order discovery hint under the input slots ("Pour order matters — some pairs react (+) or clash (−)").
            _orderHintText = UiKit.MakeText(_leftRoot, "RB_OrderHint", RecipeBenchFormat.OrderHint, 15, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 0f, -506f, 760f, 22f);

            _nameHeading = UiKit.MakeText(panel.transform, "RB_NameHeading", RecipeBenchFormat.NameHeading, 16, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 100f, -724f, 620f, 24f);
            BuildNameField(panel.transform);

            Image rightPane = UiKit.MakeSizedImage(panel.transform, "RB_RightPane", UiKit.Round16(), UiKit.Panel,
                0f, 1f, 0f, 1f, 900f, -150f, 920f, 700f, false);
            _rightRoot = UiKit.RectOf(rightPane.gameObject);
            UiKit.EnsureMask(rightPane);
            BuildRightPane(rightPane.transform);

            _feedbackText = UiKit.MakeText(panel.transform, "RB_Feedback", "", 18, UiKit.Green, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 100f, -916f, 780f, 28f);
            _startImage = MakePillButton(panel.transform, "RB_Start", RecipeBenchFormat.StartLabel, 0f, 0f, 360f, 52f, UiKit.Amber, UiKit.Ink, 20, out _startButton, out _startLabel);
            UiKit.Place(UiKit.RectOf(_startImage.gameObject), 1f, 1f, 1f, 1f, -100f, -896f, 360f, 52f);
            _startButton.onClick.AddListener(HandleStartClicked);
            _hintText = UiKit.MakeText(panel.transform, "RB_Hint", RecipeBenchFormat.Hint, 17, UiKit.Muted, false, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -100f, -962f, 900f, 26f);

            SetActiveSafe(panel, false);
        }

        private SlotCell CreateSlotCell(Transform parent, int index)
        {
            int n = index + 1;
            float y = -index * SlotRowStep;
            Image cellBg = UiKit.MakeSizedImage(parent, "RB_Slot_" + n, UiKit.Round8(), UiKit.Panel,
                0f, 1f, 0f, 1f, 0f, y, SlotCellSize, SlotCellSize, true);
            SlotCell cell = new SlotCell();
            cell.root = cellBg.gameObject;
            cell.background = cellBg;
            UiKit.EnsureMask(cellBg);
            cell.selection = UiKit.MakeImage(cellBg.transform, "RB_SlotSel_" + n, UiKit.Outline16(), UiKit.Amber,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
            cell.selection.gameObject.SetActive(false);
            cell.icon = UiKit.MakeSizedImage(cellBg.transform, "RB_SlotIcon_" + n, null, UiKit.Cream,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 6f, 44f, 44f, false);
            cell.icon.gameObject.SetActive(false);
            cell.glyph = UiKit.MakeText(cellBg.transform, "RB_SlotGlyph_" + n, "+", 30, UiKit.Muted, true, TextAnchor.MiddleCenter,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 6f, 80f, 44f);
            cell.shortLabel = UiKit.MakeText(cellBg.transform, "RB_SlotShort_" + n, "", 11, UiKit.Muted, false, TextAnchor.MiddleCenter,
                0.5f, 0f, 0.5f, 0f, 0f, 4f, 90f, 16f);
            cell.roleText = UiKit.MakeText(parent, "RB_SlotRole_" + n, RecipeBenchFormat.RoleLabel(index), 13, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 116f, y - 14f, 420f, 18f);
            cell.labelText = UiKit.MakeText(parent, "RB_SlotLabel_" + n, "", 20, UiKit.Cream, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 116f, y - 38f, 600f, 30f);
            RecipeSlotPointer pointer = cellBg.gameObject.AddComponent<RecipeSlotPointer>();
            pointer.owner = this;
            pointer.index = index;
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

        private void BuildNameField(Transform parent)
        {
            Image fieldBg = UiKit.MakeSizedImage(parent, "RB_NameField", UiKit.Round8(), UiKit.Panel2,
                0f, 1f, 0f, 1f, 100f, -748f, 620f, 46f, true);
            _nameText = UiKit.MakeText(fieldBg.transform, "RB_NameText", "", 18, UiKit.Cream, false, TextAnchor.MiddleLeft,
                0f, 0f, 0f, 0f, 0f, 0f, 620f, 46f);
            UiKit.Stretch(UiKit.RectOf(_nameText.gameObject), 14f, 0f, 14f, 0f);
            _namePlaceholder = UiKit.MakeText(fieldBg.transform, "RB_NamePlaceholder", RecipeBenchFormat.BatchNameHint, 17, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 0f, 0f, 0f, 0f, 0f, 620f, 46f);
            UiKit.Stretch(UiKit.RectOf(_namePlaceholder.gameObject), 14f, 0f, 14f, 0f);
            _nameField = fieldBg.gameObject.AddComponent<InputField>();
            _nameField.textComponent = _nameText;
            _nameField.placeholder = _namePlaceholder;
            _nameField.targetGraphic = fieldBg;
            _nameField.characterLimit = RecipeBenchFormat.NameMaxChars;
            _nameField.lineType = InputField.LineType.SingleLine;
            _nameField.text = "";
            _nameField.onValueChanged.AddListener(HandleNameChanged);
            _nameField.onEndEdit.AddListener(HandleNameEndEdit);
        }

        private void BuildRightPane(Transform pane)
        {
            _previewHeading = UiKit.MakeText(pane, "RB_PreviewHeading", RecipeBenchFormat.PreviewHeading, 16, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, -18f, 400f, 24f);
            _previewNote = UiKit.MakeText(pane, "RB_PreviewNote", "", 14, UiKit.Muted, false, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -24f, -20f, 480f, 22f);
            _previewEmpty = UiKit.MakeText(pane, "RB_PreviewEmpty", RecipeBenchFormat.PreviewEmpty, 16, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, RightRowsTop, 860f, 26f);
            for (int i = 0; i < RecipeBenchFormat.MaxPreviewLines; i++)
            {
                GameObject row = UiKit.NewUiObject("RB_PreviewRow_" + (i + 1), pane);
                RectTransform rt = UiKit.RectOf(row);
                UiKit.Place(rt, 0f, 1f, 0f, 1f, 24f, RightRowsTop - i * RightRowStep, 860f, 30f);
                PreviewRow r = new PreviewRow();
                r.root = row;
                r.icon = UiKit.MakeSizedImage(row.transform, "Icon", null, UiKit.Cream, 0f, 1f, 0f, 1f, 0f, -2f, 24f, 24f, false);
                r.icon.gameObject.SetActive(false);
                r.glyph = UiKit.MakeText(row.transform, "Glyph", "", 11, UiKit.Amber, true, TextAnchor.MiddleCenter,
                    0f, 1f, 0f, 1f, 0f, -2f, 24f, 24f);
                r.label = UiKit.MakeText(row.transform, "Label", "", 18, UiKit.Cream, false, TextAnchor.MiddleLeft,
                    0f, 1f, 0f, 1f, 32f, -2f, 820f, 28f);
                SetActiveSafe(row, false);
                _previewRows.Add(r);
            }
            float chainY = RightRowsTop - RecipeBenchFormat.MaxPreviewLines * RightRowStep;
            _chainHeading = UiKit.MakeText(pane, "RB_ChainHeading", RecipeBenchFormat.ChainHeading, 14, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, chainY - 8f, 420f, 20f);
            _chainLine = UiKit.MakeText(pane, "RB_ChainLine", RecipeBenchFormat.NoMutationLine, 18, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, chainY - 30f, 860f, 26f);
            _gateLine = UiKit.MakeText(pane, "RB_GateLine", "", 15, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, chainY - 58f, 860f, 22f);
            // Pour-order note ("Pour order: Reaction: Chili Honey before Hot Sauce (+$6)") + price line incl. the order delta.
            _orderLine = UiKit.MakeText(pane, "RB_OrderLine", "", 16, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, chainY - 84f, 860f, 24f);
            SetActiveSafe(_orderLine.gameObject, false);
            _priceLine = UiKit.MakeText(pane, "RB_PriceLine", "", 17, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, chainY - 112f, 860f, 24f);
            float stockY = chainY - 160f;
            _stockHeading = UiKit.MakeText(pane, "RB_StockHeading", RecipeBenchFormat.StockHeading, 14, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, stockY, 420f, 20f);
            _usesLine = UiKit.MakeText(pane, "RB_UsesLine", RecipeBenchFormat.UsesNothing, 17, UiKit.Cream, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, stockY - 24f, 860f, 24f);
            _stockLine = UiKit.MakeText(pane, "RB_StockLine", RecipeBenchFormat.StockLine(0, 0), 17, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, stockY - 52f, 860f, 24f);
            _warnText = UiKit.MakeText(pane, "RB_Warn", "", 16, UiKit.Red, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, stockY - 90f, 860f, 24f);
        }

        // ------------------------------------------------------------------ button handlers

        private void HandleCloseClicked()
        {
            Close();
        }

        private void HandlePrevClicked()
        {
            Cycle(-1);
        }

        private void HandleNextClicked()
        {
            Cycle(1);
        }

        private void HandleRemoveClicked()
        {
            RemoveActive();
        }

        private void HandleStartClicked()
        {
            Confirm();
        }

        // ------------------------------------------------------------------ refresh

        /// <summary>Re-reads Core and repaints title, slots, preview, chain, stock, warn, name field, feedback and hint.</summary>
        public void Refresh()
        {
            if (!_uiReady || _panel == null || !IsOpen) return;
            GameManager gm = GameManager.Instance;
            bool runActive = gm != null && gm.State != null && gm.State.player != null && gm.Config != null && gm.Catalog != null;
            RecipeBenchCatalog snapshot = RecipeBenchActions.Snapshot(gm != null ? gm.Catalog : null);
            List<string> slotIds = new List<string>(RecipeBenchFormat.MaxMixIns);
            for (int i = 1; i <= RecipeBenchFormat.MaxMixIns; i++) slotIds.Add(_session.MixInAt(i));
            List<string> chosen = _session.ChosenIngredients();
            RecipeBenchPrediction prediction = RecipeBenchActions.Predict(gm != null ? gm.Catalog : null, gm != null ? gm.Config : null,
                _session.BaseProductId, chosen);
            string validation = RecipeBenchActions.Validate(gm, _session, snapshot, prediction);
            bool ready = validation.Length == 0;

            _titleText.text = RecipeBenchFormat.ScreenTitle;
            _subtitleText.text = RecipeBenchFormat.Subtitle(snapshot, _session.BaseProductId);
            _subtitleText.color = runActive && !string.IsNullOrEmpty(_session.BaseProductId) ? UiKit.Cream : UiKit.Muted;

            // input slots
            List<RecipeSlotView> views = RecipeBenchFormat.BuildSlots(snapshot, _session.BaseProductId, slotIds);
            for (int i = 0; i < _slotCells.Count && i < views.Count; i++)
            {
                SlotCell cell = _slotCells[i];
                RecipeSlotView view = views[i];
                bool selected = _session.SelectedSlot == i;
                bool occupied = !view.empty;
                cell.background.color = selected ? UiKit.Panel2 : (occupied ? UiKit.Panel : UiKit.Bg);
                SetActiveSafe(cell.selection.gameObject, selected);
                Sprite sprite = occupied ? ResolveIcon(view.iconId) : null;
                if (sprite != null)
                {
                    cell.icon.sprite = sprite;
                    cell.icon.color = UiKit.Cream;
                    SetActiveSafe(cell.icon.gameObject, true);
                    SetActiveSafe(cell.glyph.gameObject, false);
                }
                else
                {
                    SetActiveSafe(cell.icon.gameObject, false);
                    SetActiveSafe(cell.glyph.gameObject, true);
                    cell.glyph.text = view.glyph;
                    cell.glyph.color = occupied ? UiKit.Cream : (selected ? UiKit.Amber : UiKit.Muted);
                }
                cell.shortLabel.text = occupied ? view.shortLabel : "";
                cell.roleText.text = view.roleLabel;
                cell.roleText.color = selected ? UiKit.Amber : UiKit.Muted;
                cell.labelText.text = view.label;
                cell.labelText.color = occupied ? UiKit.Cream : UiKit.Muted;
            }

            // batch name field
            _nameHeading.color = _session.IsTyping ? UiKit.Amber : UiKit.Muted;
            if (_nameField != null && !_session.IsTyping && _nameField.text != _session.BatchName)
            {
                _suppressName = true;
                _nameField.text = _session.BatchName;
                _suppressName = false;
            }

            // effect preview
            List<string> effectIds = prediction.valid ? prediction.PreviewEffectIds() : new List<string>();
            List<RecipePreviewLine> lines = RecipeBenchFormat.PreviewLines(snapshot, effectIds);
            for (int i = 0; i < _previewRows.Count; i++)
            {
                PreviewRow row = _previewRows[i];
                if (i >= lines.Count)
                {
                    SetActiveSafe(row.root, false);
                    continue;
                }
                RecipePreviewLine line = lines[i];
                SetActiveSafe(row.root, true);
                Sprite icon = ResolveIcon(line.iconId);
                if (icon != null)
                {
                    row.icon.sprite = icon;
                    row.icon.color = line.tone == RecipeBenchFormat.ToneDominant ? UiKit.Cream : UiKit.Amber;
                    SetActiveSafe(row.icon.gameObject, true);
                    SetActiveSafe(row.glyph.gameObject, false);
                }
                else
                {
                    SetActiveSafe(row.icon.gameObject, false);
                    SetActiveSafe(row.glyph.gameObject, true);
                    row.glyph.text = line.glyph;
                    row.glyph.color = line.tone == RecipeBenchFormat.ToneDominant ? UiKit.Cream : UiKit.Amber;
                }
                row.label.text = line.label;
                row.label.color = line.tone == RecipeBenchFormat.ToneDominant ? UiKit.Cream : UiKit.Amber;
            }
            if (lines.Count == 0)
            {
                _previewEmpty.text = !runActive
                    ? RecipeBenchFormat.NoRunActive
                    : (!prediction.valid && validation.Length > 0 ? validation
                        : (effectIds.Count == 0 ? RecipeBenchFormat.NoEffectLine : RecipeBenchFormat.PreviewEmpty));
            }
            SetActiveSafe(_previewEmpty.gameObject, lines.Count == 0);
            int standardPercent = gm != null && gm.Config != null
                ? MixCalculator.StandardQualityPercent(gm.Config)
                : 100;
            _previewNote.text = prediction.valid
                ? RecipeBenchFormat.PreviewNote(prediction.qualityPercent, prediction.HasGate, prediction.gatePercent)
                : RecipeBenchFormat.PreviewNote(standardPercent, false, prediction.gatePercent);

            // mutation chain + purity-gate step
            string chainText = RecipeBenchFormat.MutationsLine(snapshot,
                prediction.valid ? prediction.dominantEffectId : "",
                prediction.valid ? prediction.chainEffectIds : null);
            _chainLine.text = chainText;
            _chainLine.color = prediction.valid && prediction.HasChain ? UiKit.Amber : UiKit.Muted;
            SetActiveSafe(_gateLine.gameObject, prediction.HasGate);
            _gateLine.text = prediction.HasGate ? RecipeBenchFormat.GateLine(prediction.gatePercent, prediction.gateEffectLabel) : "";

            // pour order (Core order-sensitive mixing): note line + price incl. the order delta
            RecipeOrderView order = RecipeBenchActions.OrderView(prediction);
            SetActiveSafe(_orderLine.gameObject, order.hasNote);
            _orderLine.text = order.line ?? "";
            _orderLine.color = order.tone == RecipeBenchFormat.OrderToneClash
                ? UiKit.Red
                : (order.tone == RecipeBenchFormat.OrderToneReaction ? UiKit.Amber : UiKit.Muted);
            bool showPrice = prediction.valid && !string.IsNullOrEmpty(order.priceLine);
            SetActiveSafe(_priceLine.gameObject, showPrice);
            _priceLine.text = showPrice ? order.priceLine : "";
            _priceLine.color = order.bonus > 0 ? UiKit.Amber : (order.bonus < 0 ? UiKit.Red : UiKit.Cream);
            _orderHintText.color = order.hasNote
                ? (order.tone == RecipeBenchFormat.OrderToneClash ? UiKit.Red : (order.tone == RecipeBenchFormat.OrderToneReaction ? UiKit.Amber : UiKit.Muted))
                : UiKit.Muted;

            // stash check
            _usesLine.text = RecipeBenchFormat.UsesLine(snapshot, chosen);
            int need = RecipeBenchActions.TotalNeed(chosen);
            int have = runActive ? RecipeBenchActions.AvailableFor(gm, chosen) : 0;
            _stockLine.text = RecipeBenchFormat.StockLine(have, need);
            _stockLine.color = need <= 0 ? UiKit.Muted : (have >= need ? UiKit.Green : UiKit.Red);

            // validation / warn line (hidden while no run: the feedback row already says No run active.)
            _warnText.text = runActive ? validation : "";

            // feedback
            _feedbackText.text = _session.Feedback;
            _feedbackText.color = _session.FeedbackIsError ? UiKit.Red : UiKit.Green;

            // hint + start pill state
            _hintText.text = _session.IsTyping ? RecipeBenchFormat.TypingHint : RecipeBenchFormat.Hint;
            Color startBg = ready ? UiKit.Amber : UiKit.Panel2;
            Color startFg = ready ? UiKit.Ink : UiKit.Muted;
            UiKit.Style(_startImage, UiKit.Pill(), startBg, true);
            if (_startButton != null) _startButton.targetGraphic = _startImage;
            if (_startLabel != null) _startLabel.color = startFg;
        }

        private Sprite ResolveIcon(string iconId)
        {
            if (string.IsNullOrEmpty(iconId)) return null;
            Sprite cached;
            if (_iconCache.TryGetValue(iconId, out cached)) return cached;
            Sprite found = null;
            string[] candidates = RecipeBenchFormat.IconCandidates(iconId);
            for (int i = 0; i < candidates.Length; i++)
            {
                Sprite sprite = IconSprites.Get(candidates[i]);
                if (sprite != null) { found = sprite; break; }
            }
            // Only positive results are cached here: IconSprites.Get already remembers misses, so
            // a sprite that loads later (icon set reload / test seam) is picked up on the next refresh.
            if (found != null) _iconCache[iconId] = found;
            return found;
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }

    /// <summary>
    /// Mouse click on one input cell (uGUI EventSystem): left click selects the cell (slot 0..3),
    /// right click removes the mix-in in that slot (slot 0 keeps the base product).
    /// </summary>
    public sealed class RecipeSlotPointer : MonoBehaviour, IPointerClickHandler
    {
        public RecipeBenchUI owner;
        public int index;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (owner == null) return;
            bool right = eventData != null && eventData.button == PointerEventData.InputButton.Right;
            owner.HandleSlotClick(index, right);
        }
    }
}
