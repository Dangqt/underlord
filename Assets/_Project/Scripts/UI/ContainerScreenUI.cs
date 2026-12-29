using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 1 storage / container screen (split grid: Player Hotbar left vs Crate / Shelf / Trunk /
    /// Dealer Pouch right, Shift+Click quick-move, stack split). Runtime-built legacy uGUI (no
    /// prefab, no TextMeshPro): put this component on a GameObject under the HUD Canvas (the canvas
    /// needs a GraphicRaycaster and the scene an EventSystem for mouse clicks; UiKit.Panel() etc.
    /// use the shared design tokens from UiKit).
    ///
    /// Layout (1920 x 1080 design space): full-screen #0F0D0C alpha 0.86 backdrop + ui_outline_16
    /// frame + title (STORAGE / TRUNK / SAFE / RACK / PALLET from the kind) + container summary
    /// header + HOTBAR grid (2 columns x 4 rows, 8 slots) + container grid (4 columns, rows from the
    /// real ContainerRules / ContainerState.maxSlots: rack 12, safe 8, trunk 16, dealer 5, pallet 20)
    /// + bottom detail pane (selected stack: product, tier, quality %, count, units, ingredients,
    /// effect) with the action hint and feedback line. Slots are pooled (cells created once, reused
    /// and hidden when a grid shrinks); product icons load from Resources/UI/Icons/ui_icon_<id>
    /// when present, else a 3-letter text glyph is shown.
    ///
    /// Views + operations live in the engine-free ContainerScreenFormat / ContainerScreenActions
    /// (UL.Core only): this component only renders the view-models, feeds mouse / keyboard input in
    /// and refreshes on GameEvents. All mutations go through Core (GameManager.TryAddBottle /
    /// ContainerRules.Add / ContainerRules.Remove / ContainerRules.FreeSlots) — see the Core gaps
    /// listed in ContainerScreenActions (no GameManager hotbar<->container move, no TrySplitStack).
    ///
    /// Public surface (also duck-typed by WorldTicker / UIScreenRules and invoked by reflection
    /// from UL.Gameplay's StashContainerInteractable — UL.Gameplay cannot reference UL.UI):
    ///   IsOpen / IsVisible (WorldTicker.pauseWhileOpen, UIScreenStack IScreen adapter)
    ///   Open(ContainerState container, string kind)  — open on a live container (or a kind-only view)
    ///   OpenFor(GameManager gm, string containerIdOrKind) — by container id, else first container of
    ///       that kind, else a kind-only view (slots from ContainerRules.SlotsFor)
    ///   OpenForContainer(string containerId) — reflection hook for StashContainerInteractable
    ///   Close(), SelectSlot(panel, index), MoveSelection(dx, dy), SwapPanel(), QuickMove(), Split()
    ///
    /// Keys (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER, mapped by
    /// ContainerScreenFormat.KeyAction): W/A/S/D or arrows move the selection, Tab / Q / E switch
    /// panel, F / M / Shift+Enter quick-move the selected stack, X split the selected stack,
    /// Esc closes. Mouse: click selects, Shift+Click quick-moves, right-click splits.
    ///
    /// State: only Core state is mutated (never CityState / WorldState directly here); the screen
    /// re-reads GameManager.Instance on every refresh and refreshes on GameEvents.OnStateReplaced /
    /// OnBottlesChanged / OnWorldEvent. With no active run it shows "No run active.".
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ContainerScreenUI : MonoBehaviour, IScreen
    {
        // ------------------------------------------------------------------ layout (1920 x 1080)
        private const float HotbarCellW = 314f;
        private const float HotbarCellH = 140f;
        private const float HotbarGapX = 16f;
        private const float HotbarGapY = 16f;
        private const int HotbarCols = ContainerScreenFormat.HotbarColumnsCount;
        private const float ContainerCellW = 248f;
        private const float ContainerCellH = 140f;
        private const float ContainerGapX = 16f;
        private const float ContainerGapY = 16f;
        private const int ContainerCols = ContainerScreenFormat.ContainerColumnsCount;
        private const float BackdropAlpha = 0.86f;
        /// <summary>Visible exit pill top-right inside STG_Frame (same action as Esc): "Close".</summary>
        public const string CloseNodeName = "STG_Close";
        public const string CloseLabelNodeName = "STG_Close_Label";

        private static readonly KeyCode[] ScreenKeys = new KeyCode[]
        {
            KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D,
            KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
            KeyCode.Tab, KeyCode.Q, KeyCode.E,
            KeyCode.F, KeyCode.M, KeyCode.X,
            KeyCode.Return, KeyCode.KeypadEnter,
            KeyCode.Escape
        };

        private sealed class SlotCell
        {
            public GameObject root;
            public Image background;
            public Image selection;
            public Image icon;
            public Text glyph;
            public Text title;
            public Text subtitle;
            public Text count;
            public ContainerSlotPointer pointer;
        }

        private readonly ContainerScreenState _state = new ContainerScreenState();
        private readonly List<SlotCell> _hotbarCells = new List<SlotCell>();
        private readonly List<SlotCell> _containerCells = new List<SlotCell>();
        private readonly Dictionary<string, Sprite> _iconCache = new Dictionary<string, Sprite>();

        private ContainerState _container;
        private GameObject _panel;
        private Button _closeButton;
        private RectTransform _hotbarGrid;
        private RectTransform _containerGrid;
        private Text _titleText;
        private Text _headerText;
        private Text _hotbarLabel;
        private Text _containerLabel;
        private Text _detailTitle;
        private Text _detailBody;
        private Text _feedbackText;
        private Text _hintText;
        private bool _uiReady;
        private bool _subscribed;

        /// <summary>True while the storage screen is shown.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Same as IsOpen — public visibility flag for WorldTicker.pauseWhileOpen / UIScreenStack (reflection).</summary>
        public bool IsVisible { get { return IsOpen; } }

        /// <summary>Pure screen state (panel, selected slot, feedback); testable without Unity.</summary>
        public ContainerScreenState State { get { return _state; } }

        /// <summary>The container currently shown (null for a kind-only view or no run).</summary>
        public ContainerState Container { get { return _container; } }

        /// <summary>Container kind of the open screen ("trunk", "rack", ...; "" when closed).</summary>
        public string Kind { get { return _state.Kind; } }

        // ------------------------------------------------------------------ IScreen (LiveOverlay, timeScale 1.0)

        public string ScreenId { get { return "container_screen"; } }
        public UILayer Layer { get { return UILayer.LiveOverlay; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return false; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Live; } }
        public int SortOrder { get { return 0; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            Subscribe();
            UIScreenStack.Register(this);
            UiTransition.Deactivate(_panel);
        }

        private void OnDisable()
        {
            Unsubscribe();
            Close();
            UIScreenStack.Unregister(this);
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            GameEvents.OnStateReplaced += HandleGameChanged;
            GameEvents.OnBottlesChanged += HandleBottlesChanged;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            GameEvents.OnStateReplaced -= HandleGameChanged;
            GameEvents.OnBottlesChanged -= HandleBottlesChanged;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            _subscribed = false;
        }

        private void HandleGameChanged()
        {
            if (!IsOpen) return;
            // Re-resolve the open container in the new state (load / New Game / state replace):
            // never keep mutating a ContainerState that is no longer in GameManager.Containers.
            if (_container != null)
            {
                GameManager gm = GameManager.Instance;
                ContainerState fresh = gm != null && gm.State != null && gm.State.player != null
                    ? gm.FindContainer(_container.id)
                    : null;
                if (fresh != _container) _container = fresh;
            }
            Refresh();
        }

        private void HandleBottlesChanged(int carried, int crate)
        {
            if (IsOpen) Refresh();
        }

        private void HandleWorldEvent(WorldEvent ev)
        {
            if (IsOpen) Refresh();
        }

        // ------------------------------------------------------------------ open / close

        /// <summary>
        /// Opens the storage screen on <paramref name="container"/> (or a kind-only view when null:
        /// slots come from ContainerRules.SlotsFor(kind, Config), quick-move refusals show "No
        /// container."). Kind defaults to container.kind when the container has one.
        /// </summary>
        public void Open(ContainerState container, string kind)
        {
            EnsureUi();
            _container = container;
            string k = container != null && !string.IsNullOrEmpty(container.kind) ? container.kind : (kind ?? "");
            GameManager gm = GameManager.Instance;
            bool runActive = gm != null && gm.State != null && gm.State.player != null && gm.Config != null;
            BalanceConfig cfg = runActive ? gm.Config : null;
            List<BottleStock> bottles = runActive ? gm.State.player.bottles : null;
            int bottleCount = bottles != null ? bottles.Count : 0;
            int hotbarSlots = ContainerScreenActions.HotbarSlotCount(cfg, bottleCount);
            int containerSlots = container != null ? container.maxSlots : 0;
            if (containerSlots <= 0) containerSlots = ContainerRules.SlotsFor(k, cfg);

            _state.Open(k, container != null ? container.id : "", hotbarSlots, containerSlots);
            IsOpen = true;
            if (!runActive) _state.SetFeedback(ContainerScreenFormat.NoRunActive, true);
            UiTransition.Activate(_panel);
            UIScreenStack.Sync(this);
            Refresh();
        }

        /// <summary>
        /// Opens by container id, else the first container of that kind in GameManager.Containers,
        /// else a kind-only view (when ContainerRules.SlotsFor(kind, Config) &gt; 0). False when
        /// nothing matches.
        /// </summary>
        public bool OpenFor(GameManager gm, string containerIdOrKind)
        {
            if (gm == null) gm = GameManager.Instance;
            string target = (containerIdOrKind ?? "").Trim();
            if (target.Length == 0) return false;
            if (gm != null && gm.State != null && gm.State.player != null)
            {
                ContainerState byId = gm.FindContainer(target);
                if (byId != null)
                {
                    Open(byId, byId.kind);
                    return true;
                }
                IReadOnlyList<ContainerState> all = gm.Containers;
                if (all != null)
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        ContainerState c = all[i];
                        if (c != null && c.kind == target)
                        {
                            Open(c, c.kind);
                            return true;
                        }
                    }
                }
            }
            BalanceConfig cfg = gm != null ? gm.Config : null;
            if (cfg != null && ContainerRules.SlotsFor(target, cfg) > 0)
            {
                Open(null, target);
                return true;
            }
            return false;
        }

        /// <summary>Opens on the container with the given id (used by StashContainerInteractable through reflection). False when missing / no run.</summary>
        public bool OpenForContainer(string containerId)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || string.IsNullOrEmpty(containerId)) return false;
            ContainerState container = gm.FindContainer(containerId);
            if (container == null) return false;
            Open(container, container.kind);
            return true;
        }

        /// <summary>Closes the storage screen and hides the panel.</summary>
        public void Close()
        {
            _state.Close();
            IsOpen = false;
            UiTransition.Deactivate(_panel);
            UIScreenStack.Sync(this);
        }

        /// <summary>Toggles open/closed (re-opens on the last container when there is one).</summary>
        private void HandleCloseClicked()
        {
            Close();
        }

        public void Toggle()
        {
            if (IsOpen)
            {
                Close();
                return;
            }
            if (_container != null)
            {
                Open(_container, _container.kind);
                return;
            }
            Open(null, _state.Kind);
        }

        // ------------------------------------------------------------------ selection + actions

        /// <summary>Selects a slot on a panel (clamped) and refreshes the highlight + detail pane.</summary>
        public void SelectSlot(ContainerSlotPanel panel, int index)
        {
            if (!IsOpen) return;
            _state.Select(panel, index);
            Refresh();
        }

        /// <summary>Mouse handler: selects the clicked slot; right button splits, Shift+Click quick-moves.</summary>
        public void HandleSlotClick(ContainerSlotPanel panel, int index, bool shift, bool rightButton)
        {
            if (!IsOpen) return;
            _state.Select(panel, index);
            if (rightButton)
            {
                Split();
                return;
            }
            if (shift)
            {
                QuickMove();
                return;
            }
            Refresh();
        }

        /// <summary>Moves the selection inside the active panel's grid (columns x rows, clamped).</summary>
        public bool MoveSelection(int dx, int dy)
        {
            if (!IsOpen) return false;
            bool moved = _state.MoveSelection(dx, dy);
            Refresh();
            return moved;
        }

        /// <summary>Switches the selection between the hotbar and the container grid.</summary>
        public bool SwapPanel()
        {
            if (!IsOpen) return false;
            bool swapped = _state.SwapPanel();
            Refresh();
            return swapped;
        }

        /// <summary>Quick-moves the selected stack across (hotbar &lt;-&gt; container); partial when it does not all fit.</summary>
        public void QuickMove()
        {
            if (!IsOpen) return;
            GameManager gm = GameManager.Instance;
            string feedback;
            int moved;
            if (_state.Panel == ContainerSlotPanel.Hotbar)
                moved = ContainerScreenActions.QuickMoveHotbarToContainer(gm, _state.Slot, _container, out feedback);
            else
                moved = ContainerScreenActions.QuickMoveContainerToHotbar(gm, _container, _state.Slot, out feedback);
            _state.SetFeedback(feedback, moved <= 0);
            Refresh();
        }

        /// <summary>Splits the selected stack in half (floor half into a new same-key stack right after it).</summary>
        public void Split()
        {
            if (!IsOpen) return;
            GameManager gm = GameManager.Instance;
            string feedback;
            int split;
            if (_state.Panel == ContainerSlotPanel.Hotbar)
                split = ContainerScreenActions.SplitHotbar(gm, _state.Slot, out feedback);
            else
                split = ContainerScreenActions.SplitContainer(gm, _container, _state.Slot, out feedback);
            _state.SetFeedback(feedback, split <= 0);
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
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            for (int i = 0; i < ScreenKeys.Length; i++)
            {
                KeyCode key = ScreenKeys[i];
                if (Input.GetKeyDown(key) && HandleKey(key, shift)) return;
            }
#endif
        }

        private bool HandleKey(KeyCode key, bool shift)
        {
            ContainerScreenKey action = ContainerScreenFormat.KeyAction(key.ToString(), shift);
            switch (action)
            {
                case ContainerScreenKey.Up: MoveSelection(0, -1); return true;
                case ContainerScreenKey.Down: MoveSelection(0, 1); return true;
                case ContainerScreenKey.Left: MoveSelection(-1, 0); return true;
                case ContainerScreenKey.Right: MoveSelection(1, 0); return true;
                case ContainerScreenKey.SwapPanel: SwapPanel(); return true;
                case ContainerScreenKey.QuickMove: QuickMove(); return true;
                case ContainerScreenKey.Split: Split(); return true;
                case ContainerScreenKey.Close: Close(); return true;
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

        /// <summary>Builds the whole storage screen under this transform (backdrop + frame + grids + detail pane).</summary>
        private void BuildRuntimeScreen()
        {
            GameObject panel = UiKit.NewUiObject("STG_Panel", transform);
            _panel = panel;
            UiKit.Stretch(UiKit.RectOf(panel));
            Image bg = panel.AddComponent<Image>();
            Color dim = new Color(UiKit.Bg.r, UiKit.Bg.g, UiKit.Bg.b, BackdropAlpha);
            UiKit.Style(bg, UiKit.Round16(), dim, true);
            UiKit.MakeImage(panel.transform, "STG_Frame", UiKit.Outline16(), UiKit.Line,
                Vector2.zero, new Vector2(1f, 1f), new Vector2(40f, 40f), new Vector2(-40f, -40f), false);

            _titleText = UiKit.MakeText(panel.transform, "STG_Title", ContainerScreenFormat.TitleDefault, 32, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 100f, -64f, 700f, 44f);
            _headerText = UiKit.MakeText(panel.transform, "STG_Header", "", 20, UiKit.Cream, false, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -244f, -66f, 900f, 36f);
            // Visible exit: "Close" pill top-right inside STG_Frame (Esc also closes).
            Image closeChip = UiKit.MakeSizedImage(panel.transform, CloseNodeName, UiKit.Pill(), UiKit.Panel2,
                1f, 1f, 1f, 1f, -60f, -56f, 132f, 44f, true);
            _closeButton = closeChip.gameObject.AddComponent<Button>();
            _closeButton.targetGraphic = closeChip;
            Text closeLabel = UiKit.MakeText(closeChip.transform, CloseLabelNodeName, "Close", 16, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(closeLabel.gameObject), 4f, 2f, 4f, 2f);
            _closeButton.onClick.AddListener(HandleCloseClicked);
            _hotbarLabel = UiKit.MakeText(panel.transform, "STG_HotbarLabel", "HOTBAR", 16, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 100f, -120f, 640f, 24f);
            _containerLabel = UiKit.MakeText(panel.transform, "STG_ContainerLabel", "", 16, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 780f, -120f, 1040f, 24f);

            GameObject hotbarGo = UiKit.NewUiObject("STG_HotbarGrid", panel.transform);
            _hotbarGrid = UiKit.RectOf(hotbarGo);
            UiKit.Place(_hotbarGrid, 0f, 1f, 0f, 1f, 100f, -152f, 644f, 608f);
            UiKit.EnsureMask(_hotbarGrid);

            GameObject containerGo = UiKit.NewUiObject("STG_ContainerGrid", panel.transform);
            _containerGrid = UiKit.RectOf(containerGo);
            UiKit.Place(_containerGrid, 0f, 1f, 0f, 1f, 780f, -152f, 1040f, 764f);
            UiKit.EnsureMask(_containerGrid);

            Image detail = UiKit.MakeSizedImage(panel.transform, "STG_Detail", UiKit.Round16(), UiKit.Panel,
                0f, 1f, 0f, 1f, 100f, -924f, 1720f, 110f, false);
            UiKit.EnsureMask(detail);
            _detailTitle = UiKit.MakeText(detail.transform, "STG_DetailTitle", ContainerScreenFormat.EmptyTitle, 22, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, -10f, 900f, 30f);
            _detailBody = UiKit.MakeText(detail.transform, "STG_DetailBody", "", 16, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, -42f, 1200f, 24f);
            _feedbackText = UiKit.MakeText(detail.transform, "STG_Feedback", "", 16, UiKit.Green, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, -76f, 980f, 24f);
            _hintText = UiKit.MakeText(detail.transform, "STG_Hint", "", 17, UiKit.Muted, false, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -24f, -76f, 680f, 24f);

            SetActiveSafe(panel, false);
        }

        private SlotCell CreateCell(Transform parent, ContainerSlotPanel panel, int index, float w, float h, float gapX, float gapY, int columns)
        {
            int col = index % columns;
            int row = index / columns;
            float x = col * (w + gapX);
            float y = -row * (h + gapY);
            string prefix = panel == ContainerSlotPanel.Hotbar ? "STG_Hotbar_" : "STG_Container_";
            Image bg = UiKit.MakeSizedImage(parent, prefix + (index + 1), UiKit.Round8(), UiKit.Panel,
                0f, 1f, 0f, 1f, x, y, w, h, true);
            SlotCell cell = new SlotCell();
            cell.root = bg.gameObject;
            cell.background = bg;
            UiKit.EnsureMask(bg);
            cell.selection = UiKit.MakeImage(bg.transform, "STG_Sel", UiKit.Outline16(), UiKit.Amber,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
            cell.selection.gameObject.SetActive(false);
            cell.glyph = UiKit.MakeText(bg.transform, "Glyph", "", 22, UiKit.Muted, true, TextAnchor.MiddleCenter,
                0f, 1f, 0f, 1f, 10f, -10f, 52f, 52f);
            cell.icon = UiKit.MakeSizedImage(bg.transform, "Icon", null, UiKit.Cream,
                0f, 1f, 0f, 1f, 10f, -10f, 52f, 52f, false);
            cell.icon.gameObject.SetActive(false);
            cell.title = UiKit.MakeText(bg.transform, "Title", "", 16, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 70f, -10f, w - 150f, 26f);
            cell.count = UiKit.MakeText(bg.transform, "Count", "", 16, UiKit.Amber, true, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -10f, -12f, 80f, 26f);
            cell.subtitle = UiKit.MakeText(bg.transform, "Subtitle", "", 13, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 70f, -38f, w - 84f, 22f);
            cell.pointer = bg.gameObject.AddComponent<ContainerSlotPointer>();
            cell.pointer.owner = this;
            cell.pointer.panel = panel;
            cell.pointer.index = index;
            return cell;
        }

        private List<SlotCell> EnsureCells(List<SlotCell> cells, Transform parent, ContainerSlotPanel panel, int count,
            float w, float h, float gapX, float gapY, int columns)
        {
            while (cells.Count < count)
            {
                cells.Add(CreateCell(parent, panel, cells.Count, w, h, gapX, gapY, columns));
            }
            return cells;
        }

        // ------------------------------------------------------------------ refresh

        /// <summary>Re-reads Core and repaints the header, slot grids, detail pane, hint and feedback row.</summary>
        public void Refresh()
        {
            if (!_uiReady || _panel == null) return;
            if (!IsOpen) return;

            GameManager gm = GameManager.Instance;
            bool runActive = gm != null && gm.State != null && gm.State.player != null && gm.Config != null;
            BalanceConfig cfg = runActive ? gm.Config : null;
            List<BottleStock> bottles = runActive ? gm.State.player.bottles : null;
            int bottleCount = bottles != null ? bottles.Count : 0;
            int activeSlots = ContainerScreenActions.HotbarSlotCount(cfg, bottleCount);
            int containerSlots = _container != null && _container.maxSlots > 0 ? _container.maxSlots : _state.ContainerSlots;
            _state.SetGrid(activeSlots, containerSlots);

            string kind = !string.IsNullOrEmpty(_state.Kind) ? _state.Kind : (_container != null ? _container.kind : "");
            List<ContainerSlotInput> hotInputs = runActive ? ContainerScreenActions.HotbarInputs(gm) : new List<ContainerSlotInput>();
            List<ContainerSlotInput> contInputs = runActive ? ContainerScreenActions.ContainerInputs(gm, _container) : new List<ContainerSlotInput>();
            List<ContainerSlotView> hotViews = ContainerScreenFormat.HotbarColumns(hotInputs, activeSlots);
            List<ContainerSlotView> contViews = ContainerScreenFormat.ContainerColumns(contInputs, containerSlots);

            _titleText.text = ContainerScreenFormat.ScreenTitle(kind);
            int perSlot = ContainerScreenActions.PackPerSlot(cfg);
            int hotUsed = ContainerScreenFormat.UsedPacks(hotInputs);
            int hotCap = activeSlots * perSlot;
            _hotbarLabel.text = ContainerScreenFormat.Header("hotbar", hotUsed, hotCap, activeSlots);
            _containerLabel.text = runActive
                ? ContainerScreenFormat.KindName(kind).ToUpperInvariant() + ContainerScreenFormat.Dot
                    + ContainerScreenFormat.UsedSlots(contInputs).ToString(CultureInfo.InvariantCulture) + " / "
                    + containerSlots.ToString(CultureInfo.InvariantCulture) + " slots"
                : "";
            if (!runActive)
            {
                _headerText.text = ContainerScreenFormat.NoRunActive;
            }
            else
            {
                int usedPacks = ContainerScreenFormat.UsedPacks(contInputs);
                int capacityPacks = containerSlots * perSlot;
                _headerText.text = ContainerScreenFormat.Header(kind, usedPacks, capacityPacks, containerSlots);
            }

            ApplyCells(_hotbarCells, _hotbarGrid, ContainerSlotPanel.Hotbar, hotViews, HotbarCellW, HotbarCellH, HotbarGapX, HotbarGapY, HotbarCols);
            ApplyCells(_containerCells, _containerGrid, ContainerSlotPanel.Container, contViews, ContainerCellW, ContainerCellH, ContainerGapX, ContainerGapY, ContainerCols);

            ContainerSlotView selected = SelectedView(hotViews, contViews);
            _detailTitle.text = ContainerScreenFormat.DetailTitle(selected);
            _detailBody.text = runActive ? ContainerScreenFormat.DetailLine(selected) : ContainerScreenFormat.NoRunActive;
            bool hasSelection = selected != null && !selected.empty && !selected.locked;
            _hintText.text = ContainerScreenFormat.ActionHint(hasSelection, hasSelection && _container != null);
            _feedbackText.text = _state.Feedback;
            _feedbackText.color = _state.FeedbackIsError ? UiKit.Red : UiKit.Green;
        }

        private void ApplyCells(List<SlotCell> cells, RectTransform grid, ContainerSlotPanel panel, List<ContainerSlotView> views,
            float w, float h, float gapX, float gapY, int columns)
        {
            if (grid == null || views == null) return;
            EnsureCells(cells, grid.transform, panel, views.Count, w, h, gapX, gapY, columns);
            bool panelSelected = _state.Panel == panel;
            for (int i = 0; i < cells.Count; i++)
            {
                SlotCell cell = cells[i];
                if (cell == null || cell.root == null) continue;
                if (i >= views.Count)
                {
                    SetActiveSafe(cell.root, false);
                    continue;
                }
                ContainerSlotView view = views[i];
                SetActiveSafe(cell.root, true);
                cell.pointer.owner = this;
                cell.pointer.panel = panel;
                cell.pointer.index = i;
                bool occupied = !view.empty && !view.locked;
                Color back = view.locked ? UiKit.Bg : (occupied ? UiKit.Panel2 : UiKit.Panel);
                if (cell.background != null) cell.background.color = back;
                SetActiveSafe(cell.selection.gameObject, panelSelected && _state.Slot == i);
                cell.title.text = view.locked ? ContainerScreenFormat.LockedTitle
                    : (view.empty ? ContainerScreenFormat.EmptyTitle : view.title);
                cell.title.color = occupied ? UiKit.Cream : UiKit.Muted;
                cell.subtitle.text = occupied ? view.subtitle : "";
                cell.count.text = occupied ? view.countText : "";
                Sprite sprite = occupied ? IconFor(view.iconId) : null;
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
                    cell.glyph.color = occupied ? UiKit.Cream : UiKit.Muted;
                }
            }
        }

        private ContainerSlotView SelectedView(List<ContainerSlotView> hotViews, List<ContainerSlotView> contViews)
        {
            List<ContainerSlotView> list = _state.Panel == ContainerSlotPanel.Hotbar ? hotViews : contViews;
            if (list == null || _state.Slot < 0 || _state.Slot >= list.Count) return null;
            return list[_state.Slot];
        }

        private Sprite IconFor(string iconId)
        {
            if (string.IsNullOrEmpty(iconId)) return null;
            Sprite sprite;
            if (_iconCache.TryGetValue(iconId, out sprite)) return sprite;
            try { sprite = Resources.Load<Sprite>("UI/Icons/ui_icon_" + iconId); }
            catch (Exception) { sprite = null; }
            _iconCache[iconId] = sprite;
            return sprite;
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }

    /// <summary>
    /// Mouse click on one storage slot cell (uGUI EventSystem). Left click selects, Shift+Click
    /// quick-moves, right-click splits. Legacy shift state is read under ENABLE_LEGACY_INPUT_MANAGER
    /// (Active Input Handling = Old or Both); under New-only it behaves as a plain click and the
    /// keyboard F / M / X keys remain on the legacy path.
    /// </summary>
    public sealed class ContainerSlotPointer : MonoBehaviour, IPointerClickHandler
    {
        public ContainerScreenUI owner;
        public ContainerSlotPanel panel;
        public int index;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (owner == null) return;
            bool right = eventData != null && eventData.button == PointerEventData.InputButton.Right;
            bool shift = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
            owner.HandleSlotClick(panel, index, shift, right);
        }
    }
}
