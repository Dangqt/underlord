using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 2 Shop / Vendor Counter screen (Hardware Supply, Wholesaler, Front purchases):
    /// runtime-built legacy uGUI (UiKit tokens/sprites, no prefab, no TextMeshPro) showing the
    /// offers as a paged 5 x 3 item grid with icons, item detail, bulk selector, wallet, a live
    /// carried-inventory panel and a footer hint. All copy and math live in the engine-free
    /// VendorScreenFormat (UL.Gameplay); this component only renders the view-model, feeds keys /
    /// mouse in and calls Core on Buy.
    ///
    /// Screen contract (unchanged): IScreen, ScreenId "vendor_counter", Layer LiveOverlay (cursor
    /// free, timeScale stays 1.0 — the world keeps running and shops close at 18:00, UI_Live map),
    /// BlocksWorldInput true, PausesTime false, SortOrder 0. Registered with UIScreenStack in
    /// OnEnable/Open, unregistered in OnDisable/OnDestroy. NOTE for the host: LiveOverlay means
    /// the world keeps running while shopping — do NOT add this to WorldTicker.pauseWhileOpen
    /// unless you want the clock frozen (IsVisible is exposed either way).
    ///
    /// Layout (1920 x 1080 design space; 960 x 540 = x0.5 through the CanvasScaler; runtime-built
    /// under this transform, assumed HUD_Canvas):
    ///   VENDOR_Panel (full-screen root, moved last-sibling on every Open so it paints over the
    ///     HUD hotbar / pouch / all HUD widgets)
    ///     VENDOR_Dimmer  full-screen #0F0D0C a0.985 (raycast target; opaque backdrop — 3D world
    ///                    labels never bleed through the card)
    ///     VENDOR_Frame   centred 1560 x 900 card, ui_round_16 #14110F opaque (a1.0), raycast ON
    ///       VENDOR_Outline  ui_outline_16 #3A322C a0.6
    ///       VENDOR_Accent   4 px amber strip along the top edge
    ///       VENDOR_Title (34 Bold amber) / VENDOR_Subtitle (18 muted) / VENDOR_WalletChip
    ///         (ui_pill panel-2) > VENDOR_Wallet ("Clean $1,240 · Dirty $40")
    ///       VENDOR_Grid (left, x 28, y -112, 816 x 520) with 15 cells VENDOR_Cell_1..15 (Button,
    ///         152 x 164, 14 px gaps, ui_round_8 panel-2, raycast ON): _Select (amber ui_outline_16
    ///         when selected), _Hover (cream a0.45 ui_outline_16 on hover — visual only), _Icon
    ///         (Image 56 x 56, IconSprites.Get(iconId), amber when selected / cream otherwise),
    ///         _Glyph (fallback text), _Owned (top-right "3/20" / "×3"), _Name (2-line wrap,
    ///         16 Bold, Truncate, VendorScreenFormat.CellTitle ≤ 26 chars), _Price ("$5" amber
    ///         bold), _Kind ("BOTTLE" / "MIX-IN" 11 Bold muted).
    ///       Pagination under the grid (y -644): VENDOR_PagePrev (◀) / VENDOR_PageText
    ///         ("Page 1 / 3 · 45 items") / VENDOR_PageNext (▶); non-wrapping, ends disabled.
    ///       VENDOR_Detail (right column, x 868, y -112, 664 x 340, ui_round_8 panel):
    ///         VENDOR_Detail_Icon 72 x 72 (+ VENDOR_Detail_Glyph fallback), VENDOR_Detail_Name,
    ///         VENDOR_Detail_Kind ("Bottle · base stock" / "Mix-in ingredient"), VENDOR_Detail_Owned
    ///         ("Owned 3 / 20"), three bulk chips VENDOR_Bulk_0/1/2 ("+1" "+5" "+10", amber when
    ///         selected, each with _Label), VENDOR_Cost ("$5 × 5 = $25"), VENDOR_Summary
    ///         ("Bulk ×5 · $25 · clean $1,240"), VENDOR_Capacity (green / amber / red by
    ///         VendorCapacity; bottle offers in hotbar slot mode show the slot-aware line
    ///         VendorScreenFormat.BottleCapacityLine: "Hotbar 3 / 8 slots — room for 100 more (5
    ///         free slots)" / "Hotbar 8 / 8 slots — room for 2 in existing stacks" / "Hotbar 8 / 8
    ///         slots — full" / "Only room for 2 of 5 — Hotbar 8 / 8 slots"), VENDOR_Feedback
    ///         (green success / red refusal, 2-line wrap, ≤ 48 chars), VENDOR_Buy amber pill
    ///         (+ VENDOR_Buy_Label).
    ///       VENDOR_Inventory (right column, x 868, y -468, 664 x 340, ui_round_8 panel):
    ///         VENDOR_Inventory_Title "YOUR INVENTORY", VENDOR_Inventory_Count ("3 stacks · 9
    ///         items" — real carried stacks, never merged), 8 rows VENDOR_InvRow_1..8 (_Icon
    ///         26 x 26 / _Glyph fallback / _Name / _Count "×5"), VENDOR_Inventory_Empty ("Empty —
    ///         nothing bought yet."). One row per REAL stack: bottles from
    ///         gm.State.player.bottles (each BottleStock → "Small-Batch Bourbon · Q120 · Energy
    ///         Drink ×1", plain → "· Q100 · Plain"; icon ui_icon_<productId>), then ingredients
    ///         from gm.State.player.ingredients ("Energy Drink" ×6). More than 8 stacks → last
    ///         row "+N more" (VendorScreenFormat.InventoryText / InventoryRowText).
    ///       VENDOR_Hint (bottom-centre, 17 px, 14 px above the card bottom).
    ///
    /// Grid vs legacy row read-outs: VisibleRows = PageSize = 15 cells; FirstVisible = first
    /// offer on the current page (PageIndex * 15); VisibleRowText/Glyph/HasIcon/Selected(slot)
    /// address cell slot 0..14 on the current page; SelectedRowLine stays the selected offer's
    /// list line; CellOfferIndex(slot) = page * 15 + slot (or -1 when empty).
    ///
    /// Interaction (no scroll/hover feedback loop): hover only paints the _Hover outline
    /// (VendorCellHover → SetHovered/ClearHovered; never changes _selected, never re-pages).
    /// Clicking a cell selects exactly the offer shown in it (CellOfferIndex(slot)); clicking the
    /// ALREADY-SELECTED cell again buys it (BuySelected — same as Enter / the Buy pill). Keys — see
    /// HandleKey (legacy Input in Update, guarded IsVisible && UIScreenStack.IsTop(this) &&
    /// !ClosedThisFrame): W/A/S/D + arrows move in the 2D grid (VendorScreenFormat.GridMove:
    /// Left/Right are linear across the list and cross page edges, Up/Down wrap rows within the
    /// page); Q / E / PageUp / PageDown previous / next page; Z / X cycle bulk − / +;
    /// Enter / KeypadEnter / Space buy; Esc close. MoveSelection(delta) stays a 1-D linear move
    /// across the whole list with wrap (page follows the selection). Mouse wheel over the card
    /// pages (VendorWheelHandler). HoveredIndex = offer index under the pointer (-1 = none).
    ///
    /// Buy: checks the shop hours (GameManager.IsShopOpenNow), then buys as many units of the
    /// selected offer as the selected bulk allows and the real capacity and wallet (dirty +
    /// clean — Core's TrySpend is dirty-first) permit: bought = min(bulk, room, wallet /
    /// unitCost). room for a bottle offer in hotbar slot mode = BottleCapacityOf: free space in
    /// existing same-key stacks (product, no ingredients, the offer's snapped quality, loose
    /// tier) + free hotbar slots x itemStackLimit, clamped by BottleCapacity - carried (the same
    /// rule Core.TryAddToHotbar / BottleStocks.AdditionalSlotsNeeded enforces); legacy slot-less
    /// mode and ingredients use RoomFor(owned, cap). Counter-opened screens go
    /// through ShopCounterInteractable.BuyOffer(gm, offerIndex, count) (real Core TrySpend +
    /// AddBottle / AddIngredient per unit); generic offers use the same Core calls here. Never
    /// writes Core state directly. Feedback: "Bought 5 × Soda — $25." (green), partial "Bought 3
    /// of 5 — hotbar full." / "— cap reached." / "— not enough cash.", refusals "Hotbar full." /
    /// "Ingredient cap reached." / "Not enough cash — need $N, have $M." / "Shops are shut — open
    /// 08:00 to 18:00." (red). After a buy the same offer stays selected on the same page and
    /// the grid cells, detail, wallet and inventory panel repaint from Core.
    ///
    /// Open: Open(gm, vendorKind, vendorTitle, offers) or OpenForCounter(ShopCounterInteractable)
    /// (the hardware counter opens this through a duck-typed reflection call when
    /// openScreenOnInteract is true and a VendorScreenUI exists in the scene). Instance / OpenLoad
    /// style statics: Instance (live component), OnClosed (static Action raised after Close()).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VendorScreenUI : MonoBehaviour, IScreen
    {
        public const string RuntimePanelName = "VENDOR_Panel";
        public const string VendorScreenId = "vendor_counter";
        /// <summary>Full-screen backdrop alpha (#0F0D0C) — opaque enough that world labels never show through the card.</summary>
        public const float BackdropAlpha = 0.985f;
        /// <summary>Card fill: #14110F at full opacity (no see-through).</summary>
        public static readonly Color FrameColor = new Color(0x14 / 255f, 0x11 / 255f, 0x0F / 255f, 1f);
        /// <summary>Backdrop fill: #0F0D0C at BackdropAlpha.</summary>
        public static readonly Color BackdropColor = new Color(0x0F / 255f, 0x0D / 255f, 0x0C / 255f, BackdropAlpha);

        private const float CardW = 1560f;
        private const float CardH = 900f;
        private const float Pad = 28f;
        private const float AccentHeight = 4f;

        // Grid: 5 x 3 cells 152 x 164, 14 px gaps -> 816 x 520
        private const float CellW = 152f;
        private const float CellH = 164f;
        private const float CellGap = 14f;
        private const float GridX = Pad;
        private const float GridY = -112f;
        private const float GridW = VendorScreenFormat.GridColumns * CellW + (VendorScreenFormat.GridColumns - 1) * CellGap;
        private const float GridH = VendorScreenFormat.GridRows * CellH + (VendorScreenFormat.GridRows - 1) * CellGap;
        private const float CellIconSize = 56f;

        // Pagination under the grid
        private const float PageY = GridY - GridH - 12f;   // -644
        private const float PageBtnW = 48f;
        private const float PageBtnH = 44f;

        // Right column: detail above, inventory below (x 868, width 664)
        private const float ColX = GridX + GridW + 24f;    // 868
        private const float ColW = CardW - ColX - Pad;     // 664
        private const float DetailY = -112f;
        private const float DetailH = 340f;
        private const float InvY = DetailY - DetailH - 16f; // -468
        private const float InvH = 340f;
        private const float InvRowPitch = 36f;
        private const float InvRowH = 30f;
        private const float InvRowTop = -42f;
        private const float DetailIconSize = 72f;

        /// <summary>Live component (set in OnEnable/Open; cleared in OnDisable when still this).</summary>
        public static VendorScreenUI Instance { get; private set; }

        /// <summary>Raised after Close() when the screen was visible.</summary>
        public static Action OnClosed;

        private sealed class CellWidgets
        {
            public GameObject root;
            public Button button;
            public Image background;
            public Image selection;
            public Image hoverOutline;
            public Image icon;
            public Text glyph;
            public Text name;
            public Text price;
            public Text owned;
            public Text kind;
            public VendorCellHover hover;
        }

        private sealed class InventoryRowWidgets
        {
            public GameObject root;
            public Image icon;
            public Text glyph;
            public Text name;
            public Text count;
        }

        private readonly CellWidgets[] _cells = new CellWidgets[VendorScreenFormat.PageSize];
        private readonly InventoryRowWidgets[] _invRows = new InventoryRowWidgets[VendorScreenFormat.InventoryMaxLines];
        private readonly List<InventoryEntry> _inventory = new List<InventoryEntry>();
        private VendorItemOffer[] _offers = new VendorItemOffer[0];
        private ShopCounterInteractable _counter;
        private GameManager _gameOverride;
        private string _vendorKind = "";
        private string _vendorTitle = "";
        private int _selected;
        private int _bulkIndex = VendorScreenFormat.BulkDefaultIndex;
        private int _openedFrame = -1;
        private int _page;
        private int _hoverIndex = -1;
        private string _feedback = "";
        private bool _feedbackError;
        private bool _uiReady;
        private GameObject _panel;
        private Image _dimmer;
        private Image _frame;
        private Image _frameOutline;
        private Image _accent;
        private Text _titleText;
        private Text _subtitleText;
        private Text _walletText;
        private Text _hintText;
        private Button _pagePrev;
        private Button _pageNext;
        private Image _pagePrevImage;
        private Image _pageNextImage;
        private Text _pagePrevLabel;
        private Text _pageNextLabel;
        private Text _pageText;
        private readonly Button[] _bulkChips = new Button[VendorScreenFormat.BulkStepCount];
        private readonly Image[] _bulkChipImages = new Image[VendorScreenFormat.BulkStepCount];
        private readonly Text[] _bulkChipLabels = new Text[VendorScreenFormat.BulkStepCount];
        private Image _detailPanel;
        private Image _detailIcon;
        private Text _detailGlyph;
        private Text _detailName;
        private Text _detailKind;
        private Text _detailOwned;
        private Text _costText;
        private Text _summaryText;
        private Text _capacityText;
        private Text _feedbackText;
        private Image _inventoryPanel;
        private Text _inventoryTitleText;
        private Text _inventoryCountText;
        private Text _inventoryEmptyText;
        private Button _buyButton;
        private Button _closeButton;
        private UnityAction _closeAction;
        private UnityAction _pagePrevAction;
        private UnityAction _pageNextAction;
        private UnityAction _buyAction;
        private UnityAction[] _cellActions;
        private UnityAction[] _bulkActions;
        private bool _buttonsBound;
        private bool _eventsSubscribed;

        // ------------------------------------------------------------------ read-outs

        /// <summary>True while the vendor screen is shown.</summary>
        public bool IsVisible { get; private set; }

        /// <summary>IScreen.IsOpen / WorldTicker.pauseWhileOpen read-out: same as IsVisible.</summary>
        public bool IsOpen { get { return IsVisible; } }

        /// <summary>Vendor kind key ("hardware", "wholesaler", "front", ...).</summary>
        public string VendorKind { get { return _vendorKind; } }

        /// <summary>Number of offers in the list.</summary>
        public int OfferCount { get { return _offers != null ? _offers.Length : 0; } }

        /// <summary>Selected offer index (0..OfferCount-1; 0 when empty).</summary>
        public int SelectedIndex { get { return _selected; } }

        /// <summary>Selected bulk index 0..2 (+1 / +5 / +10).</summary>
        public int BulkIndex { get { return _bulkIndex; } }

        /// <summary>Selected bulk amount (1 / 5 / 10).</summary>
        public int BulkCount { get { return VendorScreenFormat.BulkCount(_bulkIndex); } }

        /// <summary>Zero-based grid page shown (PageFor(SelectedIndex); always valid, 0 when empty).</summary>
        public int PageIndex { get { return _page; } }

        /// <summary>Total grid pages (PageCount(OfferCount); at least 1).</summary>
        public int PageCount { get { return VendorScreenFormat.PageCount(OfferCount); } }

        /// <summary>Cells per page (15 = 5 x 3).</summary>
        public int PageSize { get { return VendorScreenFormat.PageSize; } }

        /// <summary>First visible slot on the current page = PageIndex * PageSize (0 when empty).</summary>
        public int FirstVisible { get { return VendorScreenFormat.PageStart(_page, OfferCount); } }

        /// <summary>Number of visible grid cells per page (15).</summary>
        public int VisibleRows { get { return VendorScreenFormat.PageSize; } }

        /// <summary>Offer index shown in cell slot 0..PageSize-1 on the current page, or -1 when the cell is empty.</summary>
        public int CellOfferIndex(int slot)
        {
            return VendorScreenFormat.CellOfferIndex(_page, slot, OfferCount);
        }

        /// <summary>Cell slot (0..14) of the selected offer on the current page (-1 when empty).</summary>
        public int SelectedCellSlot()
        {
            if (OfferCount <= 0) return -1;
            return _selected - _page * VendorScreenFormat.PageSize;
        }

        /// <summary>Offer index under the mouse pointer (-1 when none); visual only, never the selection.</summary>
        public int HoveredIndex { get { return _hoverIndex; } }

        /// <summary>Pagination line currently painted ("Page 1 / 3 · 45 items").</summary>
        public string PageLabel { get { return _pageText != null ? _pageText.text : ""; } }

        /// <summary>Inventory panel text read-out ("Small-Batch Bourbon ×5\nHot Sauce ×10" / "Empty — nothing bought yet.").</summary>
        public string InventoryText { get { return VendorScreenFormat.InventoryText(_inventory, VendorScreenFormat.InventoryMaxLines); } }

        /// <summary>List row line of the selected offer at the current bulk and Core state ("" when empty).</summary>
        public string SelectedRowLine
        {
            get
            {
                if (_offers == null || _offers.Length == 0) return "";
                int index = ClampIndex(_selected);
                VendorItemView view = BuildViewAt(index);
                return VendorScreenFormat.RowLine(view, true);
            }
        }

        /// <summary>Visible cell text for slot 0..PageSize-1 ("" when that cell is empty).</summary>
        public string VisibleRowText(int slot)
        {
            if (slot < 0 || slot >= VendorScreenFormat.PageSize) return "";
            int index = VendorScreenFormat.CellOfferIndex(_page, slot, OfferCount);
            if (index < 0) return "";
            return VendorScreenFormat.RowLine(BuildViewAt(index), index == _selected);
        }

        /// <summary>Glyph text held by cell slot 0..PageSize-1 ("" when the slot is empty; retained as fallback data when the icon sprite is shown).</summary>
        public string VisibleRowGlyph(int slot)
        {
            if (slot < 0 || slot >= _cells.Length || _cells[slot] == null || _cells[slot].glyph == null) return "";
            return _cells[slot].glyph.text;
        }

        /// <summary>True when cell slot 0..PageSize-1 is showing the icon sprite (glyph hidden).</summary>
        public bool VisibleRowHasIcon(int slot)
        {
            if (slot < 0 || slot >= _cells.Length || _cells[slot] == null) return false;
            return _cells[slot].icon != null && _cells[slot].icon.gameObject.activeSelf && _cells[slot].icon.sprite != null;
        }

        /// <summary>True when cell slot 0..PageSize-1 carries the amber selection outline.</summary>
        public bool VisibleRowSelected(int slot)
        {
            if (slot < 0 || slot >= _cells.Length || _cells[slot] == null) return false;
            return _cells[slot].selection != null && _cells[slot].selection.gameObject.activeSelf;
        }

        /// <summary>True when cell slot 0..PageSize-1 carries the hover outline (never affects selection).</summary>
        public bool VisibleRowHovered(int slot)
        {
            if (slot < 0 || slot >= _cells.Length || _cells[slot] == null) return false;
            return _cells[slot].hoverOutline != null && _cells[slot].hoverOutline.gameObject.activeSelf;
        }

        /// <summary>Last feedback line ("Bought 5 × Soda — $25." / "Hotbar full." / ...); "" when clean.</summary>
        public string Feedback { get { return _feedback; } }

        /// <summary>True when the feedback line is a refusal (red); false for success (green).</summary>
        public bool FeedbackIsError { get { return _feedbackError && _feedback.Length > 0; } }

        /// <summary>Title currently painted ("HARDWARE SUPPLY" / serialized vendorTitle).</summary>
        public string TitleText { get { return _titleText != null ? _titleText.text : ""; } }

        /// <summary>Subtitle currently painted ("Bottles &amp; drink ingredients").</summary>
        public string SubtitleText { get { return _subtitleText != null ? _subtitleText.text : ""; } }

        /// <summary>Cost line currently painted ("$5 × 5 = $25").</summary>
        public string CostText { get { return _costText != null ? _costText.text : ""; } }

        /// <summary>Summary line currently painted ("Bulk ×5 · $25 · clean $1,240").</summary>
        public string SummaryText { get { return _summaryText != null ? _summaryText.text : ""; } }

        /// <summary>Capacity line currently painted ("Hotbar 4 / 160 — room for 156" / "Only room for 7 of 10").</summary>
        public string CapacityText { get { return _capacityText != null ? _capacityText.text : ""; } }

        /// <summary>Wallet line currently painted ("Clean $1,240 · Dirty $40").</summary>
        public string WalletText { get { return _walletText != null ? _walletText.text : ""; } }

        /// <summary>Hint line currently painted.</summary>
        public string HintText { get { return _hintText != null ? _hintText.text : ""; } }

        /// <summary>True when the runtime panel was built in code.</summary>
        public bool UsesRuntimePanel { get { return _uiReady; } }

        /// <summary>VENDOR_Panel root (null before the first Open).</summary>
        public GameObject PanelRoot { get { return _panel; } }

        /// <summary>True when this screen was opened from a ShopCounterInteractable (buys route through its BuyOffer).</summary>
        public bool CounterAttached { get { return _counter != null; } }

        // ------------------------------------------------------------------ IScreen (UIScreenStack, layer 1 LiveOverlay)

        public string ScreenId { get { return VendorScreenId; } }
        public UILayer Layer { get { return UILayer.LiveOverlay; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return false; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Live; } }
        public int SortOrder { get { return 0; } }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            Instance = this;
            SubscribeInventoryEvents();
            UIScreenStack.Register(this);
            if (!IsVisible && _panel != null) UiTransition.Deactivate(_panel);
        }

        private void OnDisable()
        {
            IsVisible = false;
            _counter = null;
            _hoverIndex = -1;
            UnsubscribeInventoryEvents();
            UnbindButtons();
            UIScreenStack.Unregister(this);
            if (_panel != null) UiTransition.Deactivate(_panel);
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            UnsubscribeInventoryEvents();
            UIScreenStack.Unregister(this);
            UIScreenStack.Apply(false);
        }

        // ---- carried-inventory events: the store is LiveOverlay (the world keeps ticking while
        // it is open), so a purchase, a mix-in consumed elsewhere or a state swap (load) must
        // repaint the live YOUR INVENTORY panel + "Owned" counts without a click. Subscribed only
        // while the component is enabled; Refresh() repaints only while the screen is visible.

        private void SubscribeInventoryEvents()
        {
            if (_eventsSubscribed) return;
            _eventsSubscribed = true;
            GameEvents.OnBottlesChanged += HandleBottlesChanged;
            GameEvents.OnIngredientsChanged += HandleIngredientsChanged;
            GameEvents.OnFurnitureChanged += HandleFurnitureChanged;
            GameEvents.OnStateReplaced += HandleStateReplaced;
        }

        private void UnsubscribeInventoryEvents()
        {
            if (!_eventsSubscribed) return;
            _eventsSubscribed = false;
            GameEvents.OnBottlesChanged -= HandleBottlesChanged;
            GameEvents.OnIngredientsChanged -= HandleIngredientsChanged;
            GameEvents.OnFurnitureChanged -= HandleFurnitureChanged;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
        }

        private void HandleFurnitureChanged(string furnitureId, int newCount)
        {
            if (IsVisible) Refresh();
        }

        private void HandleBottlesChanged(int carriedBottles, int crateBottles)
        {
            if (IsVisible) Refresh();
        }

        private void HandleIngredientsChanged(string ingredientId, int newCount)
        {
            if (IsVisible) Refresh();
        }

        private void HandleStateReplaced()
        {
            if (!IsVisible) return;
            _feedback = "";
            _feedbackError = false;
            Refresh();
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!IsVisible) return;
            if (Time.frameCount <= _openedFrame) return; // the interact key press that opened the store must not also page / close it
            if (!UIScreenStack.IsTop(this) || UIScreenStack.ClosedThisFrame) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { HandleKey(KeyCode.Escape); return; }
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { HandleKey(KeyCode.W); return; }
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { HandleKey(KeyCode.S); return; }
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) { HandleKey(KeyCode.A); return; }
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) { HandleKey(KeyCode.D); return; }
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.PageUp)) { HandleKey(KeyCode.Q); return; }
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.PageDown)) { HandleKey(KeyCode.Tab); return; }
            if (Input.GetKeyDown(KeyCode.E)) { HandleKey(KeyCode.E); return; }
            if (Input.GetKeyDown(KeyCode.Z)) { HandleKey(KeyCode.Z); return; }
            if (Input.GetKeyDown(KeyCode.X)) { HandleKey(KeyCode.X); return; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) { HandleKey(KeyCode.Return); return; }
#endif
        }

        /// <summary>
        /// Key map (called from Update's legacy Input reads; public so tests can drive it):
        /// Esc / E close · W/Up, S/Down, A/Left, D/Right = 2D grid move · Q/PageUp previous page,
        /// Tab/PageDown next page · Z bulk −, X bulk + · Enter/KeypadEnter/Space buy. Returns true
        /// when the key was handled (false when hidden or unknown).
        /// </summary>
        public bool HandleKey(KeyCode key)
        {
            if (!IsVisible) return false;
            switch (key)
            {
                case KeyCode.Escape:
                case KeyCode.E: Close(); return true;
                case KeyCode.W:
                case KeyCode.UpArrow: GridMoveSelection(0, -1); return true;
                case KeyCode.S:
                case KeyCode.DownArrow: GridMoveSelection(0, 1); return true;
                case KeyCode.A:
                case KeyCode.LeftArrow: GridMoveSelection(-1, 0); return true;
                case KeyCode.D:
                case KeyCode.RightArrow: GridMoveSelection(1, 0); return true;
                case KeyCode.Q:
                case KeyCode.PageUp: PageStep(-1); return true;
                case KeyCode.Tab:
                case KeyCode.PageDown: PageStep(1); return true;
                case KeyCode.Z: CycleBulk(-1); return true;
                case KeyCode.X: CycleBulk(1); return true;
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                case KeyCode.Space: BuySelected(); return true;
                default: return false;
            }
        }

        /// <summary>Mouse wheel over the card: up (positive) = previous page, down = next page.</summary>
        public void WheelStep(float scrollY)
        {
            if (!IsVisible) return;
            if (scrollY > 0f) PageStep(-1);
            else if (scrollY < 0f) PageStep(1);
        }

        // ------------------------------------------------------------------ open / close

        /// <summary>
        /// Opens the vendor screen on a list of offers. vendorTitle overrides the kind title when
        /// non-empty (TitleFor). Works without a GameManager (cells render, buying reports "No run
        /// active."). Returns false only when no panel could be built.
        /// </summary>
        public bool Open(GameManager gm, string vendorKind, string vendorTitle, VendorItemOffer[] offers)
        {
            Instance = this;
            UIScreenStack.Register(this);
            EnsureUi();
            if (_panel == null) return false;
            _gameOverride = gm;
            _vendorKind = vendorKind ?? "";
            _vendorTitle = vendorTitle ?? "";
            _offers = offers ?? new VendorItemOffer[0];
            _counter = null;
            _selected = 0;
            _bulkIndex = VendorScreenFormat.BulkDefaultIndex;
            _page = 0;
            _hoverIndex = -1;
            _feedback = "";
            _feedbackError = false;
            IsVisible = true;
            _openedFrame = Time.frameCount;
            UiTransition.Activate(_panel);
            BringToFront();
            Refresh();
            UIScreenStack.Sync(this);
            return true;
        }

        /// <summary>
        /// Opens on a ShopCounterInteractable's offers (the same base bottle + ingredient rotation
        /// the legacy counter uses, with the same catalog prices). Refuses (false) when the counter
        /// is null, there is no active game, the shops are shut, or the counter has no offers —
        /// the counter then falls back to its legacy one-press rotation. Buys route through
        /// counter.BuyOffer.
        /// </summary>
        public bool OpenForCounter(ShopCounterInteractable counter)
        {
            if (counter == null) return false;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null || gm.Config == null) return false;
            if (!gm.IsShopOpenNow) return false;
            int count = counter.OfferCount;
            if (count <= 0) return false;
            IReadOnlyList<FurnitureItemDef> furn = FurnitureCatalog.All;
            VendorItemOffer[] offers = new VendorItemOffer[count + furn.Count];
            for (int i = 0; i < count; i++)
            {
                ShopCounterInteractable.VendorOffer o = counter.GetOffer(i);
                VendorItemOffer v = new VendorItemOffer();
                v.id = o.id;
                v.name = o.name;
                v.isIngredient = o.isIngredient;
                v.isFurniture = o.isFurniture;
                v.unitCost = o.cost;
                v.quality = o.quality;
                offers[i] = v;
            }
            for (int j = 0; j < furn.Count; j++)
            {
                FurnitureItemDef f = furn[j];
                VendorItemOffer v = new VendorItemOffer();
                v.id = f.Id;
                v.name = f.DisplayName;
                v.isIngredient = false;
                v.isFurniture = true;
                v.unitCost = f.Cost;
                v.quality = 1f;
                offers[count + j] = v;
            }
            bool opened = Open(gm, counter.VendorKind, "", offers);
            if (opened) _counter = counter;
            return opened;
        }

        /// <summary>Closes the vendor screen (clears feedback and the counter link, raises OnClosed once).</summary>
        public void Close()
        {
            bool wasVisible = IsVisible;
            IsVisible = false;
            _feedback = "";
            _feedbackError = false;
            _counter = null;
            _hoverIndex = -1;
            if (_panel != null) UiTransition.Deactivate(_panel);
            UIScreenStack.Sync(this);
            if (!wasVisible) return;
            Action closed = OnClosed;
            if (closed != null) closed();
        }

        // ------------------------------------------------------------------ selection / grid / pages / bulk

        /// <summary>Selects offer `index` (clamped); clears the feedback when it changes; the page follows the selection.</summary>
        public void Select(int index)
        {
            if (_offers == null || _offers.Length == 0) { _selected = 0; _page = 0; return; }
            int next = VendorScreenFormat.ClampIndex(index, _offers.Length);
            if (next != _selected)
            {
                _selected = next;
                _page = VendorScreenFormat.ClampPage(VendorScreenFormat.PageFor(_selected), _offers.Length);
                _hoverIndex = -1;
                ClearFeedback();
            }
            if (IsVisible) Refresh();
        }

        /// <summary>Moves the selection by delta in 1-D linear order with wrap-around across the whole list (the page follows).</summary>
        public void MoveSelection(int delta)
        {
            if (_offers == null || _offers.Length == 0) return;
            int count = _offers.Length;
            int next = ((_selected + delta) % count + count) % count;
            if (next == _selected) return;
            int oldPage = _page;
            _selected = next;
            _page = VendorScreenFormat.ClampPage(VendorScreenFormat.PageFor(_selected), count);
            if (_page != oldPage) _hoverIndex = -1;
            ClearFeedback();
            if (IsVisible) Refresh();
        }

        /// <summary>
        /// 2-D grid move on the paged 5 x 3 grid (VendorScreenFormat.GridMove: dx linear with
        /// clamp across the whole list / page edges, dy wraps rows within the page).
        /// </summary>
        public void GridMoveSelection(int dx, int dy)
        {
            int count = OfferCount;
            if (count <= 0) return;
            int next = VendorScreenFormat.GridMove(_selected, dx, dy, count);
            if (next == _selected) return;
            int oldPage = _page;
            _selected = next;
            _page = VendorScreenFormat.ClampPage(VendorScreenFormat.PageFor(_selected), count);
            if (_page != oldPage) _hoverIndex = -1;
            ClearFeedback();
            if (IsVisible) Refresh();
        }

        /// <summary>Pages forward (delta &gt; 0) or back (delta &lt; 0) with non-wrapping ends; selection resets to the page's first offer.</summary>
        public void PageStep(int delta)
        {
            if (delta == 0) return;
            GoToPage(_page + delta);
        }

        /// <summary>
        /// Jumps to a zero-based page (clamped, non-wrapping): no-op at the same page; the
        /// selection moves to the first offer of that page and the feedback clears.
        /// </summary>
        public void GoToPage(int page)
        {
            int count = OfferCount;
            if (count <= 0) return;
            int target = VendorScreenFormat.ClampPage(page, count);
            if (target == _page) return;
            _page = target;
            _selected = VendorScreenFormat.ClampIndex(target * VendorScreenFormat.PageSize, count);
            _hoverIndex = -1;
            ClearFeedback();
            if (IsVisible) Refresh();
        }

        /// <summary>Hover = visual only: records the offer under the pointer and repaints the cell outlines (never touches the selection or the page).</summary>
        public void SetHovered(int offerIndex)
        {
            int count = OfferCount;
            int next = offerIndex >= 0 && offerIndex < count ? offerIndex : -1;
            if (next == _hoverIndex) return;
            _hoverIndex = next;
            RepaintCellOutlines();
        }

        /// <summary>Clears the hover when offerIndex is the hovered offer (pointer exit).</summary>
        public void ClearHovered(int offerIndex)
        {
            if (_hoverIndex != offerIndex) return;
            _hoverIndex = -1;
            RepaintCellOutlines();
        }

        /// <summary>
        /// Click on cell slot 0..PageSize-1: the first click selects exactly the offer shown in
        /// that cell; clicking the ALREADY-SELECTED cell again buys it (BuySelected — same as
        /// Enter or the Buy pill). Empty cells are ignored.
        /// </summary>
        public void ClickCell(int slot)
        {
            if (!IsVisible) return;
            int index = CellOfferIndex(slot);
            if (index < 0) return;
            if (index == _selected)
            {
                BuySelected();
                return;
            }
            Select(index);
        }

        /// <summary>Cycles the bulk selector (+1 / +5 / +10) by delta with wrap-around (Z/X, ◀ ▶ chips).</summary>
        public void CycleBulk(int delta)
        {
            int next = VendorScreenFormat.CycleBulk(_bulkIndex, delta);
            if (next == _bulkIndex) return;
            _bulkIndex = next;
            ClearFeedback();
            if (IsVisible) Refresh();
        }

        /// <summary>Sets the bulk index (clamped 0..2); clears the feedback when it changes.</summary>
        public void SelectBulk(int bulkIndex)
        {
            int next = bulkIndex < 0 ? 0 : (bulkIndex >= VendorScreenFormat.BulkStepCount ? VendorScreenFormat.BulkStepCount - 1 : bulkIndex);
            if (next == _bulkIndex) return;
            _bulkIndex = next;
            ClearFeedback();
            if (IsVisible) Refresh();
        }

        // ------------------------------------------------------------------ buy

        /// <summary>
        /// Enter / Buy (or clicking the already-selected cell again): buys up to the selected bulk amount of the selected offer through Core
        /// (capacity + wallet permitting). Returns true when at least one unit was bought. On a
        /// full buy the feedback is green "Bought N × Name — $Total."; a partial buy reports
        /// "Bought X of N — hotbar full." / "cap reached." / "not enough cash."; refusals are red
        /// ("Hotbar full.", "Ingredient cap reached.", "Not enough cash — need $N, have $M.",
        /// "Shops are shut — open 08:00 to 18:00."). The same offer stays selected on the same
        /// page after a buy; the grid, detail, wallet and inventory panel repaint from Core.
        /// </summary>
        public bool BuySelected()
        {
            if (!IsVisible) return false;
            GameManager gm = EffectiveGame();
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null)
                return Fail(VendorScreenFormat.NoRunLine);
            if (_offers == null || _offers.Length == 0)
                return Fail(VendorScreenFormat.NothingForSaleLine);
            if (!gm.IsShopOpenNow)
                return Fail(VendorScreenFormat.ClosedLine(gm.Config.shopsOpenHour, gm.Config.shopsCloseHour));

            _selected = ClampIndex(_selected);
            VendorItemOffer offer = _offers[_selected];
            int bulk = VendorScreenFormat.BulkCount(_bulkIndex);
            bool furniture = offer.isFurniture;
            bool bottle = !offer.isIngredient && !furniture;
            int owned = furniture ? gm.GetFurnitureCount(offer.id) : (bottle ? gm.BottleCount : gm.GetIngredientCount(offer.id));
            int cap = furniture ? 0 : (bottle ? gm.BottleCapacity : gm.IngredientCapacityPerKind);
            int wallet = gm.State.player.cleanCash + gm.State.player.dirtyCash;
            // Bottles in hotbar slot mode: room = same-key stack space + free slots x itemStackLimit
            // (clamped by BottleCapacity) — the same rule Core.TryAddToHotbar enforces.
            bool slotMode = bottle && gm.Config.hotbarSlots > 0;
            int room = furniture ? bulk : (slotMode ? BottleCapacityOf(gm, offer).room : VendorScreenFormat.RoomFor(owned, cap));
            int affordable = VendorScreenFormat.AffordableUnits(offer.unitCost, wallet);
            int attempt = Math.Min(bulk, Math.Min(room, affordable));
            int needTotal = offer.unitCost > 0 ? offer.unitCost * Math.Max(1, bulk) : 0;
            if (attempt <= 0)
            {
                if (room <= 0 && (slotMode || cap > 0)) return Fail(bottle ? VendorScreenFormat.HotbarFullLine : VendorScreenFormat.IngredientCapLine);
                return Fail(VendorScreenFormat.NotEnoughCashLine(needTotal, wallet));
            }

            int bought;
            string error;
            if (_counter != null && !offer.isFurniture)
            {
                bought = _counter.BuyOffer(gm, _selected, attempt);
                error = _counter.LastError ?? "";
            }
            else
            {
                bought = BuyGeneric(gm, offer, attempt, out error);
            }

            if (bought <= 0)
            {
                string message = VendorScreenFormat.PurchaseFailedLine;
                if (error.IndexOf("capacity", StringComparison.OrdinalIgnoreCase) >= 0 || error.IndexOf("slot", StringComparison.OrdinalIgnoreCase) >= 0) message = VendorScreenFormat.HotbarFullLine;
                else if (error.IndexOf("cap reached", StringComparison.OrdinalIgnoreCase) >= 0) message = VendorScreenFormat.IngredientCapLine;
                else if (error.IndexOf("cash", StringComparison.OrdinalIgnoreCase) >= 0 || error.IndexOf("insufficient", StringComparison.OrdinalIgnoreCase) >= 0)
                    message = VendorScreenFormat.NotEnoughCashLine(offer.unitCost, wallet);
                else if (!string.IsNullOrEmpty(error)) message = VendorScreenFormat.Truncate(error, VendorScreenFormat.MaxFeedbackLength);
                return Fail(message);
            }

            int paid = offer.unitCost > 0 ? offer.unitCost * bought : 0;
            if (bought < bulk)
            {
                string reason = room < bulk
                    ? (bottle ? VendorScreenFormat.ReasonHotbarFull : VendorScreenFormat.ReasonCap)
                    : (affordable < bulk ? VendorScreenFormat.ReasonCash : VendorScreenFormat.ReasonStopped);
                SetFeedback(VendorScreenFormat.PartialLine(bought, bulk, reason), false);
            }
            else
            {
                string where = furniture ? "build [B]" : (bottle ? VendorScreenFormat.WhereHotbar : VendorScreenFormat.WhereMixIns);
                SetFeedback(VendorScreenFormat.BoughtLineWithWhere(bought, offer.name, paid, where), false);
            }
            Refresh();
            return true;
        }

        private int BuyGeneric(GameManager gm, VendorItemOffer offer, int attempt, out string error)
        {
            error = "";
            int bought = 0;
            float quality = offer.quality <= 0f ? 1.0f : offer.quality;
            for (int i = 0; i < attempt; i++)
            {
                int dirtyBefore = gm.State.player.dirtyCash;
                int cleanBefore = gm.State.player.cleanCash;
                if (!gm.TrySpend(offer.unitCost))
                {
                    error = "not enough cash";
                    break;
                }
                CoreResult added = offer.isFurniture
                    ? gm.AddFurniture(offer.id, 1)
                    : (offer.isIngredient ? gm.AddIngredient(offer.id, 1) : gm.AddBottle(offer.id, quality));
                if (!added.success)
                {
                    int paidDirty = dirtyBefore - gm.State.player.dirtyCash;
                    int paidClean = cleanBefore - gm.State.player.cleanCash;
                    if (paidDirty > 0) gm.AddDirtyCash(paidDirty);
                    if (paidClean > 0) gm.AddCleanCash(paidClean);
                    error = added.error ?? "add failed";
                    break;
                }
                bought++;
            }
            return bought;
        }

        // ------------------------------------------------------------------ refresh

        /// <summary>Re-reads Core and repaints the header, grid page, pagination, detail column, inventory panel, wallet and feedback.</summary>
        public void Refresh()
        {
            if (!_uiReady || _panel == null) return;
            GameManager gm = EffectiveGame();
            bool hasGame = gm != null && gm.State != null && gm.State.player != null && gm.Config != null;
            int count = OfferCount;
            _selected = count <= 0 ? 0 : VendorScreenFormat.ClampIndex(_selected, count);
            _page = count <= 0 ? 0 : VendorScreenFormat.ClampPage(VendorScreenFormat.PageFor(_selected), count);
            if (count > 0)
            {
                int start = _page * VendorScreenFormat.PageSize;
                if (_selected < start || _selected >= start + VendorScreenFormat.PageSize) _selected = start;
            }
            if (_hoverIndex >= 0 && (_hoverIndex >= count || VendorScreenFormat.PageFor(_hoverIndex) != _page)) _hoverIndex = -1;

            if (_titleText != null) _titleText.text = VendorScreenFormat.TitleFor(_vendorKind, _vendorTitle);
            if (_subtitleText != null) _subtitleText.text = VendorScreenFormat.SubtitleFor(_vendorKind);
            if (_hintText != null) _hintText.text = VendorScreenFormat.Hint;

            // ---- grid cells (slot 0..14 -> offer page*15 + slot)
            for (int slot = 0; slot < _cells.Length; slot++)
            {
                CellWidgets cell = _cells[slot];
                if (cell == null || cell.root == null) continue;
                int index = VendorScreenFormat.CellOfferIndex(_page, slot, count);
                if (index < 0)
                {
                    SetActiveSafe(cell.root, false);
                    continue;
                }
                SetActiveSafe(cell.root, true);
                bool selected = index == _selected;
                VendorItemView view = BuildViewAt(index);
                if (cell.background != null) UiKit.Style(cell.background, UiKit.Round8(), UiKit.Panel2, true);
                if (cell.name != null)
                {
                    cell.name.text = VendorScreenFormat.CellTitle(view);
                    cell.name.color = selected ? UiKit.Amber : UiKit.Cream;
                }
                if (cell.price != null) cell.price.text = VendorScreenFormat.PriceLine(view);
                if (cell.owned != null)
                {
                    string tag = VendorScreenFormat.OwnedTag(view);
                    cell.owned.text = tag;
                    SetActiveSafe(cell.owned.gameObject, tag.Length > 0);
                }
                if (cell.kind != null) cell.kind.text = VendorScreenFormat.KindTag(view.isIngredient);
                if (cell.glyph != null) cell.glyph.text = view.glyph;
                Sprite sprite = IconSprites.Get(view.iconId);
                if (sprite != null)
                {
                    if (cell.icon != null)
                    {
                        cell.icon.sprite = sprite;
                        cell.icon.type = Image.Type.Simple;
                        cell.icon.color = selected ? UiKit.Amber : UiKit.Cream;
                        SetActiveSafe(cell.icon.gameObject, true);
                    }
                    if (cell.glyph != null) SetActiveSafe(cell.glyph.gameObject, false);
                }
                else
                {
                    if (cell.icon != null) SetActiveSafe(cell.icon.gameObject, false);
                    if (cell.glyph != null)
                    {
                        cell.glyph.color = selected ? UiKit.Amber : UiKit.Muted;
                        SetActiveSafe(cell.glyph.gameObject, true);
                    }
                }
            }
            RepaintCellOutlines();

            // ---- pagination
            int pages = VendorScreenFormat.PageCount(count);
            if (_pageText != null) _pageText.text = VendorScreenFormat.PageText(_page + 1, pages, count);
            StylePageButton(_pagePrev, _pagePrevImage, _pagePrevLabel, _page > 0);
            StylePageButton(_pageNext, _pageNextImage, _pageNextLabel, _page < pages - 1);

            // ---- detail column
            if (count <= 0)
            {
                if (_detailName != null) _detailName.text = "";
                if (_detailKind != null) _detailKind.text = "";
                if (_detailOwned != null) _detailOwned.text = "";
                if (_detailGlyph != null) { _detailGlyph.text = ""; SetActiveSafe(_detailGlyph.gameObject, false); }
                if (_detailIcon != null) SetActiveSafe(_detailIcon.gameObject, false);
                for (int i = 0; i < _bulkChips.Length; i++) StyleBulkChip(i, i == _bulkIndex);
                if (_costText != null) _costText.text = "";
                if (_summaryText != null) _summaryText.text = VendorScreenFormat.NothingForSaleLine;
                if (_capacityText != null) _capacityText.text = "";
                if (_walletText != null) _walletText.text = hasGame ? WalletLineOf(gm) : VendorScreenFormat.NoRunLine;
            }
            else
            {
                VendorItemOffer offer = _offers[_selected];
                bool furniture = offer.isFurniture;
                bool bottle = !offer.isIngredient && !furniture;
                int owned = hasGame ? (furniture ? gm.GetFurnitureCount(offer.id) : (bottle ? gm.BottleCount : gm.GetIngredientCount(offer.id))) : 0;
                int cap = hasGame ? (furniture ? 0 : (bottle ? gm.BottleCapacity : gm.IngredientCapacityPerKind)) : 0;
                int clean = hasGame ? Math.Max(0, gm.State.player.cleanCash) : 0;
                int dirty = hasGame ? Math.Max(0, gm.State.player.dirtyCash) : 0;
                int wallet = clean + dirty;
                VendorItemView view = VendorScreenFormat.BuildView(offer, owned, cap, _bulkIndex, wallet);
                if (_detailName != null) _detailName.text = VendorScreenFormat.Truncate(view.name, 40);
                if (_detailKind != null) _detailKind.text = VendorScreenFormat.KindLine(view.isIngredient);
                if (_detailOwned != null) _detailOwned.text = VendorScreenFormat.DetailOwnedLine(view);
                Sprite detailSprite = IconSprites.Get(view.iconId);
                if (detailSprite != null)
                {
                    if (_detailIcon != null)
                    {
                        _detailIcon.sprite = detailSprite;
                        _detailIcon.type = Image.Type.Simple;
                        _detailIcon.color = UiKit.Cream;
                        SetActiveSafe(_detailIcon.gameObject, true);
                    }
                    if (_detailGlyph != null) SetActiveSafe(_detailGlyph.gameObject, false);
                }
                else
                {
                    if (_detailIcon != null) SetActiveSafe(_detailIcon.gameObject, false);
                    if (_detailGlyph != null)
                    {
                        _detailGlyph.text = view.glyph;
                        SetActiveSafe(_detailGlyph.gameObject, true);
                    }
                }
                for (int i = 0; i < _bulkChips.Length; i++) StyleBulkChip(i, i == _bulkIndex);
                if (_costText != null) _costText.text = VendorScreenFormat.CostLine(view.unitCost, view.bulkCount, view.totalCost);
                if (_summaryText != null) _summaryText.text = hasGame ? VendorScreenFormat.SummaryLine(view.bulkCount, view.totalCost, clean, dirty) : "";
                if (_capacityText != null)
                {
                    if (hasGame && bottle && gm.Config.hotbarSlots > 0)
                    {
                        BottleCapacityInfo binfo = BottleCapacityOf(gm, offer);
                        _capacityText.text = VendorScreenFormat.BottleCapacityLine(binfo.slotsUsed, binfo.slots, binfo.room, binfo.freeSlots, view.bulkCount);
                        _capacityText.color = CapacityColor(VendorScreenFormat.CapacityStatusForRoom(binfo.room, view.bulkCount));
                    }
                    else
                    {
                        _capacityText.text = VendorScreenFormat.CapacityLine(VendorScreenFormat.CapacityLabel(offer), owned, cap, view.bulkCount);
                        _capacityText.color = CapacityColor(VendorScreenFormat.CapacityStatus(owned, cap, view.bulkCount));
                    }
                }
                if (_walletText != null) _walletText.text = hasGame ? VendorScreenFormat.WalletLine(clean, dirty) : VendorScreenFormat.NoRunLine;
            }

            // ---- inventory panel (live carried bottles + ingredients)
            BuildInventoryEntries(gm, hasGame, _inventory);
            PaintInventory();

            // ---- feedback
            if (_feedbackText != null)
            {
                _feedbackText.text = _feedback;
                _feedbackText.color = _feedbackError ? UiKit.Red : UiKit.Green;
                SetActiveSafe(_feedbackText.gameObject, _feedback.Length > 0);
            }
        }

        private void RepaintCellOutlines()
        {
            int count = OfferCount;
            for (int slot = 0; slot < _cells.Length; slot++)
            {
                CellWidgets cell = _cells[slot];
                if (cell == null) continue;
                int index = VendorScreenFormat.CellOfferIndex(_page, slot, count);
                if (index < 0) continue;
                bool selected = index == _selected;
                bool hovered = index == _hoverIndex;
                if (cell.selection != null) SetActiveSafe(cell.selection.gameObject, selected);
                if (cell.hoverOutline != null) SetActiveSafe(cell.hoverOutline.gameObject, hovered && !selected);
            }
        }

        private void StylePageButton(Button button, Image image, Text label, bool enabled)
        {
            if (button != null) button.interactable = enabled;
            if (image != null) UiKit.Style(image, UiKit.Pill(), enabled ? UiKit.Panel2 : DisabledFill(), true);
            if (label != null) label.color = enabled ? UiKit.Cream : UiKit.Muted;
        }

        private static Color DisabledFill()
        {
            Color c = UiKit.Panel2;
            c.a = 0.45f;
            return c;
        }

        private void StyleBulkChip(int index, bool selected)
        {
            if (index < 0 || index >= _bulkChips.Length) return;
            Image image = _bulkChipImages[index];
            if (image != null) UiKit.Style(image, UiKit.Pill(), selected ? UiKit.Amber : UiKit.Panel2, true);
            Text label = _bulkChipLabels[index];
            if (label != null) label.color = selected ? UiKit.Ink : UiKit.Cream;
        }

        private void BuildInventoryEntries(GameManager gm, bool hasGame, List<InventoryEntry> outList)
        {
            outList.Clear();
            if (!hasGame || gm == null || gm.State == null || gm.State.player == null) return;
            List<InventoryEntry> raw = new List<InventoryEntry>();
            List<BottleStock> bottles = gm.State.player.bottles;
            if (bottles != null)
            {
                // One row per REAL carried stack: product · Q### · recipe (energy drink ×1) · ×N.
                for (int i = 0; i < bottles.Count; i++)
                {
                    BottleStock b = bottles[i];
                    if (b == null || b.count <= 0) continue;
                    string id = b.productId ?? "";
                    raw.Add(VendorScreenFormat.MakeStackEntry(id, ProductName(gm, id), b.count, false, b.qualityPercent, BottleRecipeDetail(gm, b)));
                }
            }
            List<IngredientStock> ingredients = gm.State.player.ingredients;
            if (ingredients != null)
            {
                for (int i = 0; i < ingredients.Count; i++)
                {
                    IngredientStock s = ingredients[i];
                    if (s == null || s.count <= 0) continue;
                    string id = s.ingredientId ?? "";
                    raw.Add(VendorScreenFormat.MakeStackEntry(id, IngredientName(gm, id), s.count, true, 0, ""));
                }
            }
            List<FurnitureStock> furniture = gm.State.player.furnitureItems;
            if (furniture != null)
            {
                for (int i = 0; i < furniture.Count; i++)
                {
                    FurnitureStock f = furniture[i];
                    if (f == null || f.count <= 0) continue;
                    FurnitureItemDef def = FurnitureCatalog.Find(f.furnitureId);
                    string fname = def != null ? def.DisplayName : f.furnitureId;
                    raw.Add(VendorScreenFormat.MakeStackEntry(f.furnitureId, fname + " [B]", f.count, true, 0, ""));
                }
            }
            List<InventoryEntry> rows = VendorScreenFormat.NormalizeInventory(raw);
            for (int i = 0; i < rows.Count; i++) outList.Add(rows[i]);
        }

        /// <summary>Recipe summary of one bottle stack: "Energy Drink ×1 · Hot Sauce ×1" or "Plain".</summary>
        private string BottleRecipeDetail(GameManager gm, BottleStock b)
        {
            if (b == null || b.ingredientIds == null || b.ingredientIds.Count == 0) return VendorScreenFormat.PlainLabel;
            List<string> parts = new List<string>();
            for (int i = 0; i < b.ingredientIds.Count; i++)
            {
                string id = b.ingredientIds[i] ?? "";
                string name = IngredientName(gm, id);
                if (name.Length == 0) name = id.Length > 0 ? id : "Mix-in";
                parts.Add(name + " ×1");
            }
            return parts.Count == 0 ? VendorScreenFormat.PlainLabel : string.Join(" · ", parts.ToArray());
        }

        private struct BottleCapacityInfo
        {
            public int slotsUsed;
            public int slots;
            public int perSlot;
            public int freeSlots;
            public int freeExisting;
            public int room;
            public int carried;
            public int capacity;
        }

        /// <summary>
        /// Real hotbar room for one bottle offer (slot mode): same-key stacks of the offer's
        /// product + snapped quality (+ loose tier, no ingredients = what AddBottle / BuyOffer adds)
        /// count their free space up to itemStackLimit, free hotbar slots count itemStackLimit
        /// each, clamped by BottleCapacity - carried. Mirrors Core TryAddToHotbar /
        /// BottleStocks.AdditionalSlotsNeeded so the capacity line never promises a buy that fails
        /// with "hotbar slots full".
        /// </summary>
        private BottleCapacityInfo BottleCapacityOf(GameManager gm, VendorItemOffer offer)
        {
            BottleCapacityInfo info = new BottleCapacityInfo();
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null) return info;
            int slots = gm.Config.hotbarSlots;
            int perSlot = gm.Config.itemStackLimit > 0 ? gm.Config.itemStackLimit : ItemStacks.DefaultStackLimit;
            float quality = offer.quality <= 0f ? 1.0f : offer.quality;
            ProductData product = gm.Catalog != null ? gm.Catalog.FindProduct(offer.id) : null;
            int qp;
            if (product == null || !MixCalculator.TryQualityPercent(quality, product, gm.Config, out qp))
                qp = BottleStock.QualityPercentOf(quality);
            List<BottleStock> bottles = gm.State.player.bottles;
            int used = 0, freeExisting = 0, carried = 0;
            if (bottles != null)
            {
                for (int i = 0; i < bottles.Count; i++)
                {
                    BottleStock b = bottles[i];
                    if (b == null || b.count <= 0) continue;
                    used++;
                    carried += b.count;
                    if (!string.Equals(b.productId, offer.id, StringComparison.Ordinal)) continue;
                    if (b.qualityPercent != qp) continue;
                    if (b.ingredientIds != null && b.ingredientIds.Count > 0) continue;
                    if (PackageRules.BottleTier(b) != PackageTiers.Loose) continue;
                    int space = perSlot - b.count;
                    if (space > 0) freeExisting += space;
                }
            }
            int freeSlots = slots - used;
            if (freeSlots < 0) freeSlots = 0;
            int capRoom = gm.BottleCapacity - carried;
            if (capRoom < 0) capRoom = 0;
            info.slotsUsed = used;
            info.slots = slots;
            info.perSlot = perSlot;
            info.freeSlots = freeSlots;
            info.freeExisting = freeExisting;
            info.carried = carried;
            info.capacity = gm.BottleCapacity;
            info.room = VendorScreenFormat.SlotRoom(freeSlots, perSlot, freeExisting, capRoom);
            return info;
        }

        private string ProductName(GameManager gm, string id)
        {
            if (gm != null && gm.Catalog != null && !string.IsNullOrEmpty(id))
            {
                ProductData p = gm.Catalog.FindProduct(id);
                if (p != null && !string.IsNullOrEmpty(p.displayName)) return p.displayName;
            }
            return OfferNameFor(id);
        }

        private string IngredientName(GameManager gm, string id)
        {
            if (gm != null && gm.Catalog != null && !string.IsNullOrEmpty(id))
            {
                IngredientData d = gm.Catalog.FindIngredient(id);
                if (d != null && !string.IsNullOrEmpty(d.displayName)) return d.displayName;
            }
            return OfferNameFor(id);
        }

        private string OfferNameFor(string id)
        {
            if (string.IsNullOrEmpty(id) || _offers == null) return "";
            for (int i = 0; i < _offers.Length; i++)
            {
                if (string.Equals(_offers[i].id, id, StringComparison.Ordinal) && !string.IsNullOrEmpty(_offers[i].name)) return _offers[i].name;
            }
            return "";
        }

        private void PaintInventory()
        {
            if (_inventoryTitleText != null) _inventoryTitleText.text = VendorScreenFormat.InventoryTitle;
            if (_inventoryCountText != null) _inventoryCountText.text = VendorScreenFormat.InventoryCountLine(_inventory);
            int lines = _inventory.Count;
            bool empty = lines == 0;
            if (_inventoryEmptyText != null)
            {
                _inventoryEmptyText.text = empty ? VendorScreenFormat.InventoryEmptyLine : "";
                SetActiveSafe(_inventoryEmptyText.gameObject, empty);
            }
            int maxRows = _invRows.Length;
            bool overflow = lines > maxRows;
            int shownEntries = overflow ? maxRows - 1 : lines;
            for (int i = 0; i < maxRows; i++)
            {
                InventoryRowWidgets row = _invRows[i];
                if (row == null || row.root == null) continue;
                if (i < shownEntries)
                {
                    InventoryEntry e = _inventory[i];
                    SetActiveSafe(row.root, true);
                    PaintInventoryIcon(row, e.iconId, VendorScreenFormat.GlyphFor(string.IsNullOrEmpty(e.name) ? e.id : e.name));
                    if (row.name != null) row.name.text = VendorScreenFormat.Truncate(VendorScreenFormat.InventoryRowText(e), 50);
                    if (row.count != null) row.count.text = "×" + e.count.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                else if (overflow && i == shownEntries)
                {
                    SetActiveSafe(row.root, true);
                    if (row.icon != null) SetActiveSafe(row.icon.gameObject, false);
                    if (row.glyph != null) SetActiveSafe(row.glyph.gameObject, false);
                    if (row.name != null) row.name.text = VendorScreenFormat.InventoryMoreLine(lines - shownEntries);
                    if (row.count != null) row.count.text = "";
                }
                else
                {
                    SetActiveSafe(row.root, false);
                }
            }
        }

        private static void PaintInventoryIcon(InventoryRowWidgets row, string iconId, string glyphText)
        {
            Sprite sprite = IconSprites.Get(iconId);
            if (sprite != null)
            {
                if (row.icon != null)
                {
                    row.icon.sprite = sprite;
                    row.icon.type = Image.Type.Simple;
                    row.icon.color = UiKit.Cream;
                    SetActiveSafe(row.icon.gameObject, true);
                }
                if (row.glyph != null) SetActiveSafe(row.glyph.gameObject, false);
            }
            else
            {
                if (row.icon != null) SetActiveSafe(row.icon.gameObject, false);
                if (row.glyph != null)
                {
                    row.glyph.text = glyphText ?? "";
                    SetActiveSafe(row.glyph.gameObject, true);
                }
            }
        }

        private VendorItemView BuildViewAt(int index)
        {
            VendorItemOffer offer = _offers[index];
            GameManager gm = EffectiveGame();
            bool hasGame = gm != null && gm.State != null && gm.State.player != null && gm.Config != null;
            bool furniture = offer.isFurniture;
            bool bottle = !offer.isIngredient && !furniture;
            int owned = hasGame ? (furniture ? gm.GetFurnitureCount(offer.id) : (bottle ? gm.BottleCount : gm.GetIngredientCount(offer.id))) : 0;
            int cap = hasGame ? (furniture ? 0 : (bottle ? gm.BottleCapacity : gm.IngredientCapacityPerKind)) : 0;
            int wallet = hasGame ? gm.State.player.cleanCash + gm.State.player.dirtyCash : 0;
            return VendorScreenFormat.BuildView(offer, owned, cap, _bulkIndex, wallet);
        }

        private static string WalletLineOf(GameManager gm)
        {
            return VendorScreenFormat.WalletLine(gm.State.player.cleanCash, gm.State.player.dirtyCash);
        }

        private static Color CapacityColor(VendorCapacity status)
        {
            switch (status)
            {
                case VendorCapacity.Full: return UiKit.Red;
                case VendorCapacity.Tight: return UiKit.Amber;
                default: return UiKit.Green;
            }
        }

        // ------------------------------------------------------------------ internals

        private GameManager EffectiveGame()
        {
            return _gameOverride != null ? _gameOverride : GameManager.Instance;
        }

        private int ClampIndex(int index)
        {
            return VendorScreenFormat.ClampIndex(index, OfferCount);
        }

        private void SetFeedback(string message, bool error)
        {
            _feedback = message ?? "";
            _feedbackError = error;
        }

        private void ClearFeedback()
        {
            _feedback = "";
            _feedbackError = false;
        }

        private bool Fail(string message)
        {
            SetFeedback(message, true);
            Refresh();
            return false;
        }

        private void BringToFront()
        {
            if (_panel == null || _panel.transform == null) return;
            _panel.transform.SetAsLastSibling();
        }

        // ------------------------------------------------------------------ UI build

        private void EnsureUi()
        {
            if (_uiReady && _panel != null) { BindButtons(); return; }
            BuildRuntimePanel();
        }

        /// <summary>
        /// Builds the vendor screen in code under this transform (idempotent): VENDOR_Panel
        /// (full-screen opaque #0F0D0C dimmer + centred opaque 1560x900 VENDOR_Frame) with
        /// VENDOR_Outline / VENDOR_Accent, VENDOR_Title / VENDOR_Subtitle / VENDOR_WalletChip >
        /// VENDOR_Wallet, VENDOR_Grid > VENDOR_Cell_1..15 (+ _Select, _Hover, _Icon, _Glyph,
        /// _Owned, _Name, _Price, _Kind), header exit pill VENDOR_Close (+_Label), pagination VENDOR_PagePrev / VENDOR_PageText /
        /// VENDOR_PageNext, VENDOR_Detail > VENDOR_Detail_Icon / _Glyph / _Name / _Kind / _Owned,
        /// VENDOR_Bulk_0/1/2 (+ _Label), VENDOR_Cost, VENDOR_Summary, VENDOR_Capacity,
        /// VENDOR_Feedback, VENDOR_Buy (+ _Label), VENDOR_Inventory > VENDOR_Inventory_Title /
        /// _Count / VENDOR_InvRow_1..8 (_Icon, _Glyph, _Name, _Count) / VENDOR_Inventory_Empty,
        /// and VENDOR_Hint.
        /// </summary>
        public void BuildRuntimePanel()
        {
            if (_uiReady && _panel != null) return;
            GameObject panel = UiKit.NewUiObject(RuntimePanelName, transform);
            _panel = panel;
            UiKit.Stretch(UiKit.RectOf(panel));

            // Opaque backdrop (#0F0D0C a0.985, raycast ON) + opaque 1560x900 card: nothing behind shows through.
            _dimmer = UiKit.MakeStretchedImage(panel.transform, "VENDOR_Dimmer", null, BackdropColor, true);
            _frame = UiKit.MakeSizedImage(panel.transform, "VENDOR_Frame", UiKit.Round16(), FrameColor,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardW, CardH, true);
            Transform ft = _frame.transform;
            _frameOutline = UiKit.MakeSizedImage(ft, "VENDOR_Outline", UiKit.Outline16(), new Color(UiKit.Line.r, UiKit.Line.g, UiKit.Line.b, 0.6f),
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardW, CardH, false);
            _accent = UiKit.MakeImage(ft, "VENDOR_Accent", null, UiKit.Amber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -AccentHeight), new Vector2(0f, 0f), false);
            VendorWheelHandler wheel = _frame.gameObject.AddComponent<VendorWheelHandler>();
            wheel.owner = this;

            // ---- header
            _titleText = UiKit.MakeText(ft, "VENDOR_Title", "", 34, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, Pad, -16f, 820f, 46f);
            _subtitleText = UiKit.MakeText(ft, "VENDOR_Subtitle", "", 18, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, Pad + 2f, -62f, 820f, 26f);
            Image walletChip = UiKit.MakeSizedImage(ft, "VENDOR_WalletChip", UiKit.Pill(), UiKit.Panel2,
                1f, 1f, 1f, 1f, -(Pad + 144f), -22f, 360f, 44f, false);
            _walletText = UiKit.MakeText(walletChip.transform, "VENDOR_Wallet", "", 16, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(_walletText.gameObject), 14f, 2f, 14f, 2f);
            // Visible exit: "Close" pill top-right (Esc / E also close - the store is entered with E).
            Image closeChip = UiKit.MakeSizedImage(ft, "VENDOR_Close", UiKit.Pill(), UiKit.Panel2,
                1f, 1f, 1f, 1f, -Pad, -22f, 132f, 44f, true);
            _closeButton = closeChip.gameObject.AddComponent<Button>();
            Text closeLabel = UiKit.MakeText(closeChip.transform, "VENDOR_Close_Label", "Close", 16, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(closeLabel.gameObject), 4f, 2f, 4f, 2f);

            // ---- item grid: VENDOR_Grid > VENDOR_Cell_1..15 (5 x 3, 152 x 164, 14 px gaps)
            GameObject grid = UiKit.NewUiObject("VENDOR_Grid", ft);
            UiKit.Place(UiKit.RectOf(grid), 0f, 1f, 0f, 1f, GridX, GridY, GridW, GridH);
            for (int i = 0; i < VendorScreenFormat.PageSize; i++)
            {
                int col = i % VendorScreenFormat.GridColumns;
                int row = i / VendorScreenFormat.GridColumns;
                string node = "VENDOR_Cell_" + (i + 1);
                float x = col * (CellW + CellGap);
                float y = -row * (CellH + CellGap);
                Image bg = UiKit.MakeSizedImage(grid.transform, node, UiKit.Round8(), UiKit.Panel2,
                    0f, 1f, 0f, 1f, x, y, CellW, CellH, true);
                Button btn = bg.gameObject.AddComponent<Button>();
                Image selection = UiKit.MakeImage(bg.transform, node + "_Select", UiKit.Outline16(), UiKit.Amber,
                    Vector2.zero, new Vector2(1f, 1f), Vector2.zero, Vector2.zero, false);
                selection.gameObject.SetActive(false);
                Image hoverOutline = UiKit.MakeImage(bg.transform, node + "_Hover", UiKit.Outline16(), new Color(UiKit.Cream.r, UiKit.Cream.g, UiKit.Cream.b, 0.45f),
                    Vector2.zero, new Vector2(1f, 1f), Vector2.zero, Vector2.zero, false);
                hoverOutline.gameObject.SetActive(false);

                // Cell vertical bands (152 x 164): _Owned -4..-18, _Icon/_Glyph -20..-76 (56 px),
                // _Name -79..-118 (2 lines, Truncate), _Price -120..-142, _Kind -144..-160 — no overlap.
                Text owned = UiKit.MakeText(bg.transform, node + "_Owned", "", 12, UiKit.Muted, false, TextAnchor.MiddleRight,
                    1f, 1f, 1f, 1f, -8f, -4f, 76f, 14f);

                Image icon = UiKit.MakeSizedImage(bg.transform, node + "_Icon", null, UiKit.Cream,
                    0.5f, 1f, 0.5f, 1f, 0f, -20f, CellIconSize, CellIconSize, false);
                icon.gameObject.SetActive(false);
                Text glyph = UiKit.MakeText(bg.transform, node + "_Glyph", "", 20, UiKit.Muted, true, TextAnchor.MiddleCenter,
                    0.5f, 1f, 0.5f, 1f, 0f, -20f, CellIconSize, CellIconSize);

                Text nameText = UiKit.MakeText(bg.transform, node + "_Name", "", 16, UiKit.Cream, true, TextAnchor.UpperCenter,
                    0.5f, 1f, 0.5f, 1f, 0f, -79f, 136f, 39f, true);
                nameText.verticalOverflow = VerticalWrapMode.Truncate;
                Text price = UiKit.MakeText(bg.transform, node + "_Price", "", 16, UiKit.Amber, true, TextAnchor.MiddleCenter,
                    0.5f, 0f, 0.5f, 0f, 0f, 22f, 136f, 22f);
                Text kind = UiKit.MakeText(bg.transform, node + "_Kind", "", 11, UiKit.Muted, true, TextAnchor.MiddleCenter,
                    0.5f, 0f, 0.5f, 0f, 0f, 4f, 136f, 16f);

                VendorCellHover hover = bg.gameObject.AddComponent<VendorCellHover>();
                hover.owner = this;
                hover.slot = i;

                CellWidgets cell = new CellWidgets();
                cell.root = bg.gameObject;
                cell.button = btn;
                cell.background = bg;
                cell.selection = selection;
                cell.hoverOutline = hoverOutline;
                cell.icon = icon;
                cell.glyph = glyph;
                cell.name = nameText;
                cell.price = price;
                cell.owned = owned;
                cell.kind = kind;
                cell.hover = hover;
                _cells[i] = cell;
            }

            // ---- pagination under the grid (non-wrapping; ends disabled)
            _pagePrevImage = UiKit.MakeSizedImage(ft, "VENDOR_PagePrev", UiKit.Pill(), UiKit.Panel2,
                0f, 1f, 0f, 1f, GridX, PageY, PageBtnW, PageBtnH, true);
            _pagePrev = _pagePrevImage.gameObject.AddComponent<Button>();
            _pagePrevLabel = UiKit.MakeText(_pagePrevImage.transform, "VENDOR_PagePrev_Label", "◀", 18, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(_pagePrevLabel.gameObject), 2f, 2f, 2f, 2f);

            _pageText = UiKit.MakeText(ft, "VENDOR_PageText", "", 16, UiKit.Muted, false, TextAnchor.MiddleCenter,
                0f, 1f, 0f, 1f, GridX + PageBtnW + 4f, PageY, GridW - 2f * PageBtnW - 8f, PageBtnH);

            _pageNextImage = UiKit.MakeSizedImage(ft, "VENDOR_PageNext", UiKit.Pill(), UiKit.Panel2,
                0f, 1f, 0f, 1f, GridX + GridW - PageBtnW, PageY, PageBtnW, PageBtnH, true);
            _pageNext = _pageNextImage.gameObject.AddComponent<Button>();
            _pageNextLabel = UiKit.MakeText(_pageNextImage.transform, "VENDOR_PageNext_Label", "▶", 18, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(_pageNextLabel.gameObject), 2f, 2f, 2f, 2f);

            // ---- detail column (right): VENDOR_Detail 664 x 340
            _detailPanel = UiKit.MakeSizedImage(ft, "VENDOR_Detail", UiKit.Round8(), UiKit.Panel,
                0f, 1f, 0f, 1f, ColX, DetailY, ColW, DetailH, false);
            Transform dt = _detailPanel.transform;

            _detailIcon = UiKit.MakeSizedImage(dt, "VENDOR_Detail_Icon", null, UiKit.Cream,
                0f, 1f, 0f, 1f, 20f, -18f, DetailIconSize, DetailIconSize, false);
            _detailIcon.gameObject.SetActive(false);
            _detailGlyph = UiKit.MakeText(dt, "VENDOR_Detail_Glyph", "", 24, UiKit.Muted, true, TextAnchor.MiddleCenter,
                0f, 1f, 0f, 1f, 20f, -18f, DetailIconSize, DetailIconSize);
            _detailName = UiKit.MakeText(dt, "VENDOR_Detail_Name", "", 24, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 108f, -14f, 536f, 32f);
            _detailKind = UiKit.MakeText(dt, "VENDOR_Detail_Kind", "", 16, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 108f, -50f, 536f, 22f);
            _detailOwned = UiKit.MakeText(dt, "VENDOR_Detail_Owned", "", 16, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 108f, -74f, 536f, 22f);

            for (int i = 0; i < VendorScreenFormat.BulkStepCount; i++)
            {
                string node = "VENDOR_Bulk_" + i;
                Image chip = UiKit.MakeSizedImage(dt, node, UiKit.Pill(), UiKit.Panel2,
                    0f, 1f, 0f, 1f, 20f + i * 106f, -116f, 96f, 40f, true);
                Button btn = chip.gameObject.AddComponent<Button>();
                Text label = UiKit.MakeText(chip.transform, node + "_Label", VendorScreenFormat.BulkLabel(i), 18, UiKit.Cream, true, TextAnchor.MiddleCenter,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                UiKit.Stretch(UiKit.RectOf(label.gameObject), 4f, 2f, 4f, 2f);
                _bulkChips[i] = btn;
                _bulkChipImages[i] = chip;
                _bulkChipLabels[i] = label;
            }

            _costText = UiKit.MakeText(dt, "VENDOR_Cost", "", 19, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 20f, -166f, 300f, 28f);
            _summaryText = UiKit.MakeText(dt, "VENDOR_Summary", "", 15, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 20f, -198f, 624f, 24f);
            _capacityText = UiKit.MakeText(dt, "VENDOR_Capacity", "", 17, UiKit.Green, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 20f, -228f, 624f, 24f);
            _feedbackText = UiKit.MakeText(dt, "VENDOR_Feedback", "", 17, UiKit.Green, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 20f, -262f, 416f, 44f, true);
            _feedbackText.verticalOverflow = VerticalWrapMode.Truncate;

            Image buy = UiKit.MakeSizedImage(dt, "VENDOR_Buy", UiKit.Pill(), UiKit.Amber,
                1f, 1f, 1f, 1f, -20f, -258f, 190f, 50f, true);
            _buyButton = buy.gameObject.AddComponent<Button>();
            Text buyLabel = UiKit.MakeText(buy.transform, "VENDOR_Buy_Label", VendorScreenFormat.BuyButtonLabel, 20, UiKit.Ink, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(buyLabel.gameObject), 8f, 2f, 8f, 2f);

            // ---- inventory column (right, under the detail card): VENDOR_Inventory 664 x 340
            _inventoryPanel = UiKit.MakeSizedImage(ft, "VENDOR_Inventory", UiKit.Round8(), UiKit.Panel,
                0f, 1f, 0f, 1f, ColX, InvY, ColW, InvH, false);
            Transform it = _inventoryPanel.transform;
            _inventoryTitleText = UiKit.MakeText(it, "VENDOR_Inventory_Title", VendorScreenFormat.InventoryTitle, 14, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 18f, -10f, 280f, 22f);
            _inventoryCountText = UiKit.MakeText(it, "VENDOR_Inventory_Count", "", 13, UiKit.Muted, false, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -18f, -10f, 300f, 22f);
            UiKit.MakeSizedImage(it, "VENDOR_Inventory_Divider", null, new Color(UiKit.Line.r, UiKit.Line.g, UiKit.Line.b, 0.6f),
                0f, 1f, 0f, 1f, 18f, -36f, ColW - 36f, 1f, false);

            for (int i = 0; i < VendorScreenFormat.InventoryMaxLines; i++)
            {
                string node = "VENDOR_InvRow_" + (i + 1);
                GameObject rowGo = UiKit.NewUiObject(node, it);
                UiKit.Place(UiKit.RectOf(rowGo), 0f, 1f, 0f, 1f, 14f, InvRowTop - i * InvRowPitch, ColW - 28f, InvRowH);
                Image icon = UiKit.MakeSizedImage(rowGo.transform, node + "_Icon", null, UiKit.Cream,
                    0f, 0.5f, 0f, 0.5f, 4f, 0f, 26f, 26f, false);
                icon.gameObject.SetActive(false);
                Text glyph = UiKit.MakeText(rowGo.transform, node + "_Glyph", "", 12, UiKit.Muted, true, TextAnchor.MiddleCenter,
                    0f, 0.5f, 0f, 0.5f, 4f, 0f, 26f, 26f);
                Text rowName = UiKit.MakeText(rowGo.transform, node + "_Name", "", 16, UiKit.Cream, false, TextAnchor.MiddleLeft,
                    0f, 0.5f, 0f, 0.5f, 40f, 0f, 440f, 26f);
                Text rowCount = UiKit.MakeText(rowGo.transform, node + "_Count", "", 16, UiKit.Amber, true, TextAnchor.MiddleRight,
                    1f, 0.5f, 1f, 0.5f, -6f, 0f, 130f, 26f);
                InventoryRowWidgets row = new InventoryRowWidgets();
                row.root = rowGo;
                row.icon = icon;
                row.glyph = glyph;
                row.name = rowName;
                row.count = rowCount;
                _invRows[i] = row;
            }

            _inventoryEmptyText = UiKit.MakeText(it, "VENDOR_Inventory_Empty", VendorScreenFormat.InventoryEmptyLine, 16, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 18f, -48f, ColW - 36f, 26f);

            // ---- footer hint (bottom-centre, clear of the card edges)
            _hintText = UiKit.MakeText(ft, "VENDOR_Hint", VendorScreenFormat.Hint, 17, UiKit.Muted, false, TextAnchor.MiddleCenter,
                0.5f, 0f, 0.5f, 0f, 0f, 14f, 1200f, 26f);

            _uiReady = true;
            _cellActions = null;
            _bulkActions = null;
            _buttonsBound = false;
            BindButtons();
            UiTransition.Deactivate(_panel);
        }

        private void BindButtons()
        {
            if (_buttonsBound) return;
            if (_pagePrev != null)
            {
                if (_pagePrevAction == null) _pagePrevAction = delegate { PageStep(-1); };
                _pagePrev.onClick.RemoveListener(_pagePrevAction);
                _pagePrev.onClick.AddListener(_pagePrevAction);
            }
            if (_pageNext != null)
            {
                if (_pageNextAction == null) _pageNextAction = delegate { PageStep(1); };
                _pageNext.onClick.RemoveListener(_pageNextAction);
                _pageNext.onClick.AddListener(_pageNextAction);
            }
            if (_buyButton != null)
            {
                if (_buyAction == null) _buyAction = delegate { BuySelected(); };
                _buyButton.onClick.RemoveListener(_buyAction);
                _buyButton.onClick.AddListener(_buyAction);
            }
            if (_closeButton != null)
            {
                if (_closeAction == null) _closeAction = delegate { Close(); };
                _closeButton.onClick.RemoveListener(_closeAction);
                _closeButton.onClick.AddListener(_closeAction);
            }
            if (_bulkActions == null || _bulkActions.Length != _bulkChips.Length) _bulkActions = new UnityAction[_bulkChips.Length];
            for (int i = 0; i < _bulkChips.Length; i++)
            {
                Button chip = _bulkChips[i];
                if (chip == null) continue;
                if (_bulkActions[i] == null)
                {
                    int index = i;
                    _bulkActions[i] = delegate { SelectBulk(index); };
                }
                chip.onClick.RemoveListener(_bulkActions[i]);
                chip.onClick.AddListener(_bulkActions[i]);
            }
            if (_cellActions == null || _cellActions.Length != _cells.Length) _cellActions = new UnityAction[_cells.Length];
            for (int i = 0; i < _cells.Length; i++)
            {
                CellWidgets cell = _cells[i];
                if (cell == null || cell.button == null) continue;
                if (_cellActions[i] == null)
                {
                    int slot = i;
                    _cellActions[i] = delegate { ClickCell(slot); };
                }
                cell.button.onClick.RemoveListener(_cellActions[i]);
                cell.button.onClick.AddListener(_cellActions[i]);
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (_pagePrev != null && _pagePrevAction != null) _pagePrev.onClick.RemoveListener(_pagePrevAction);
            if (_pageNext != null && _pageNextAction != null) _pageNext.onClick.RemoveListener(_pageNextAction);
            if (_buyButton != null && _buyAction != null) _buyButton.onClick.RemoveListener(_buyAction);
            if (_closeButton != null && _closeAction != null) _closeButton.onClick.RemoveListener(_closeAction);
            if (_bulkActions != null)
            {
                for (int i = 0; i < _bulkChips.Length && i < _bulkActions.Length; i++)
                {
                    if (_bulkChips[i] != null && _bulkActions[i] != null) _bulkChips[i].onClick.RemoveListener(_bulkActions[i]);
                }
            }
            if (_cellActions != null)
            {
                for (int i = 0; i < _cells.Length && i < _cellActions.Length; i++)
                {
                    if (_cells[i] != null && _cells[i].button != null && _cellActions[i] != null) _cells[i].button.onClick.RemoveListener(_cellActions[i]);
                }
            }
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }

    /// <summary>Pointer hover on a VENDOR_Cell_n cell: visual highlight only (never changes the selection or the page).</summary>
    public sealed class VendorCellHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public VendorScreenUI owner;
        public int slot;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner == null) return;
            owner.SetHovered(owner.CellOfferIndex(slot));
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (owner == null) return;
            owner.ClearHovered(owner.CellOfferIndex(slot));
        }
    }

    /// <summary>Mouse wheel over the vendor card pages the grid (up = previous page, down = next page).</summary>
    public sealed class VendorWheelHandler : MonoBehaviour, IScrollHandler
    {
        public VendorScreenUI owner;

        public void OnScroll(PointerEventData eventData)
        {
            if (owner == null || eventData == null) return;
            owner.WheelStep(eventData.scrollDelta.y);
        }
    }
}
