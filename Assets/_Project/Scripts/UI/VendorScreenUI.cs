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
    /// runtime-built legacy uGUI (UiKit tokens/sprites, no prefab, no TextMeshPro) with the item
    /// list, per-item stock count (owned / cap), bulk +1 / +5 / +10 selector, unit × bulk = total
    /// cost, capacity check line and clean/dirty wallet. All copy and math live in the
    /// engine-free VendorScreenFormat (UL.Gameplay); this component only renders the view-model,
    /// feeds keys / mouse in and calls Core on Buy.
    ///
    /// Screen contract: IScreen, ScreenId "vendor_counter", Layer LiveOverlay (cursor free,
    /// timeScale stays 1.0 — the world keeps running and shops close at 18:00, UI_Live map),
    /// SortOrder 0. Registered with UIScreenStack in OnEnable/Open, unregistered in
    /// OnDisable/OnDestroy. NOTE for the host: LiveOverlay means the world keeps running while
    /// shopping — do NOT add this to WorldTicker.pauseWhileOpen unless you want the clock frozen
    /// (IsVisible is exposed either way).
    ///
    /// Layout (1920 x 1080 design space): full-screen #000000 a0.55 dimmer (raycast target) +
    /// centred 1000x720 card (ui_round_16 #14110F a0.96 + ui_outline_16 frame): VENDOR_Title,
    /// VENDOR_Subtitle, 8 visible list rows VENDOR_Row_1..8 (Button + ui_round_8 pill;
    /// VENDOR_Row_n_Select amber ui_outline_16 on the selected row; VENDOR_Row_n_Icon ui_icon_<id>
    /// sprite via IconSprites with a VENDOR_Row_n_Glyph text fallback; VENDOR_Row_n_Label =
    /// "&gt; Soda · $5 · stock 3 / 20"), detail strip VENDOR_Detail: bulk selector VENDOR_BulkLeft
    /// "◀" / VENDOR_BulkText "+5" / VENDOR_BulkRight "▶", VENDOR_Cost "$5 × 5 = $25",
    /// VENDOR_Summary "Bulk ×5 · $25 · clean $1,240", VENDOR_Capacity (CapacityLine, green / amber
    /// / red by VendorCapacity), VENDOR_Wallet "Clean $1,240 · Dirty $40", VENDOR_Feedback
    /// (green success / red refusal) and the VENDOR_Buy amber pill; VENDOR_Hint. The list scrolls
    /// in a window of 8 rows around the selection (FirstVisibleRow).
    ///
    /// Keys (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER): W/S or Up/Down move the item
    /// (wrap), A/D or Left/Right cycle the bulk +1/+5/+10, Enter / KeypadEnter / Space / E buy,
    /// Esc close. Mouse: hover selects a row (VendorRowHover), click a row selects it, ◀ / ▶
    /// buttons cycle the bulk, Buy button buys.
    ///
    /// Buy: checks the shop hours (GameManager.IsShopOpenNow), then buys as many units of the
    /// selected offer as the selected bulk allows and the capacity (BottleCapacity for bottles,
    /// ingredientCapPerKind for ingredients) and wallet (dirty + clean — Core's TrySpend is
    /// dirty-first) permit: bought = min(bulk, room, wallet / unitCost). Counter-opened screens go
    /// through ShopCounterInteractable.BuyOffer(gm, offerIndex, count) (real Core TrySpend +
    /// AddBottle / AddIngredient per unit); generic offers use the same Core calls here. Never
    /// writes Core state directly. Feedback: "Bought 5 × Soda — $25." (green), partial "Bought 3
    /// of 5 — hotbar full." / "— cap reached." / "— not enough cash.", refusals "Hotbar full." /
    /// "Ingredient cap reached." / "Not enough cash — need $N, have $M." / "Shops are shut — open
    /// 08:00 to 18:00." (red). Rows and detail re-read Core after every buy.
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
        public const float BackdropAlpha = 0.55f;

        private const float CardW = 1000f;
        private const float CardH = 720f;
        private const float RowX = 28f;
        private const float RowW = 944f;
        private const float RowH = 46f;
        private const float RowPitch = 52f;
        private const float RowTop = -96f;
        private const float IconSize = 30f;

        /// <summary>Live component (set in OnEnable/Open; cleared in OnDisable when still this).</summary>
        public static VendorScreenUI Instance { get; private set; }

        /// <summary>Raised after Close() when the screen was visible.</summary>
        public static Action OnClosed;

        private sealed class RowWidgets
        {
            public GameObject root;
            public Button button;
            public Image pill;
            public Image selection;
            public Image icon;
            public Text glyph;
            public Text label;
            public VendorRowHover hover;
        }

        private readonly RowWidgets[] _rows = new RowWidgets[VendorScreenFormat.VisibleRows];
        private VendorItemOffer[] _offers = new VendorItemOffer[0];
        private ShopCounterInteractable _counter;
        private GameManager _gameOverride;
        private string _vendorKind = "";
        private string _vendorTitle = "";
        private int _selected;
        private int _bulkIndex = VendorScreenFormat.BulkDefaultIndex;
        private int _scroll;
        private string _feedback = "";
        private bool _feedbackError;
        private bool _uiReady;
        private GameObject _panel;
        private Text _titleText;
        private Text _subtitleText;
        private Text _bulkText;
        private Text _costText;
        private Text _summaryText;
        private Text _capacityText;
        private Text _walletText;
        private Text _feedbackText;
        private Text _hintText;
        private Button _bulkLeft;
        private Button _bulkRight;
        private Button _buyButton;
        private UnityAction _bulkLeftAction;
        private UnityAction _bulkRightAction;
        private UnityAction _buyAction;
        private UnityAction[] _rowActions;
        private bool _buttonsBound;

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

        /// <summary>First visible list row (window of VisibleRows around the selection).</summary>
        public int FirstVisible { get { return _scroll; } }

        /// <summary>Number of list rows shown at once (8).</summary>
        public int VisibleRows { get { return VendorScreenFormat.VisibleRows; } }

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

        /// <summary>Visible row text for slot 0..VisibleRows-1 ("" when that slot is empty).</summary>
        public string VisibleRowText(int slot)
        {
            if (slot < 0 || slot >= VendorScreenFormat.VisibleRows) return "";
            int index = _scroll + slot;
            if (_offers == null || index < 0 || index >= _offers.Length) return "";
            return VendorScreenFormat.RowLine(BuildViewAt(index), index == _selected);
        }

        /// <summary>Glyph text currently shown for visible row slot 0..VisibleRows-1 ("" when the slot is empty or the icon sprite is shown).</summary>
        public string VisibleRowGlyph(int slot)
        {
            if (slot < 0 || slot >= _rows.Length || _rows[slot] == null || _rows[slot].glyph == null) return "";
            return _rows[slot].glyph.text;
        }

        /// <summary>True when visible row slot 0..VisibleRows-1 is showing the icon sprite (glyph hidden).</summary>
        public bool VisibleRowHasIcon(int slot)
        {
            if (slot < 0 || slot >= _rows.Length || _rows[slot] == null) return false;
            return _rows[slot].icon != null && _rows[slot].icon.gameObject.activeSelf && _rows[slot].icon.sprite != null;
        }

        /// <summary>True when visible row slot 0..VisibleRows-1 carries the amber selection outline.</summary>
        public bool VisibleRowSelected(int slot)
        {
            if (slot < 0 || slot >= _rows.Length || _rows[slot] == null) return false;
            return _rows[slot].selection != null && _rows[slot].selection.gameObject.activeSelf;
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
            UIScreenStack.Register(this);
            if (!IsVisible && _panel != null) SetActiveSafe(_panel, false);
        }

        private void OnDisable()
        {
            IsVisible = false;
            _counter = null;
            UnbindButtons();
            UIScreenStack.Unregister(this);
            if (_panel != null) SetActiveSafe(_panel, false);
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            UIScreenStack.Unregister(this);
            UIScreenStack.Apply(false);
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!IsVisible) return;
            if (!UIScreenStack.IsTop(this) || UIScreenStack.ClosedThisFrame) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { MoveSelection(-1); return; }
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { MoveSelection(1); return; }
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) { CycleBulk(-1); return; }
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) { CycleBulk(1); return; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E)) { BuySelected(); return; }
#endif
        }

        // ------------------------------------------------------------------ open / close

        /// <summary>
        /// Opens the vendor screen on a list of offers. vendorTitle overrides the kind title when
        /// non-empty (TitleFor). Works without a GameManager (rows render, buying reports "No run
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
            _scroll = 0;
            _feedback = "";
            _feedbackError = false;
            IsVisible = true;
            SetActiveSafe(_panel, true);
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
            VendorItemOffer[] offers = new VendorItemOffer[count];
            for (int i = 0; i < count; i++)
            {
                ShopCounterInteractable.VendorOffer o = counter.GetOffer(i);
                VendorItemOffer v = new VendorItemOffer();
                v.id = o.id;
                v.name = o.name;
                v.isIngredient = o.isIngredient;
                v.unitCost = o.cost;
                v.quality = o.quality;
                offers[i] = v;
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
            if (_panel != null) SetActiveSafe(_panel, false);
            UIScreenStack.Sync(this);
            if (!wasVisible) return;
            Action closed = OnClosed;
            if (closed != null) closed();
        }

        // ------------------------------------------------------------------ selection / bulk

        /// <summary>Selects offer `index` (clamped); clears the feedback when it changes.</summary>
        public void Select(int index)
        {
            if (_offers == null || _offers.Length == 0) { _selected = 0; return; }
            int next = index < 0 ? 0 : (index >= _offers.Length ? _offers.Length - 1 : index);
            if (next != _selected)
            {
                _selected = next;
                ClearFeedback();
            }
            if (IsVisible) Refresh();
        }

        /// <summary>Moves the selection by delta with wrap-around (W/S, Up/Down, hover).</summary>
        public void MoveSelection(int delta)
        {
            if (_offers == null || _offers.Length == 0) return;
            int count = _offers.Length;
            int next = ((_selected + delta) % count + count) % count;
            if (next == _selected) return;
            _selected = next;
            ClearFeedback();
            if (IsVisible) Refresh();
        }

        /// <summary>Cycles the bulk selector (+1 / +5 / +10) by delta with wrap-around (A/D, Left/Right, ◀ ▶).</summary>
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
        /// Enter / Buy: buys up to the selected bulk amount of the selected offer through Core
        /// (capacity + wallet permitting). Returns true when at least one unit was bought. On a
        /// full buy the feedback is green "Bought N × Name — $Total."; a partial buy reports
        /// "Bought X of N — hotbar full." / "cap reached." / "not enough cash."; refusals are red
        /// ("Hotbar full.", "Ingredient cap reached.", "Not enough cash — need $N, have $M.",
        /// "Shops are shut — open 08:00 to 18:00.").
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
            bool bottle = !offer.isIngredient;
            int owned = bottle ? gm.BottleCount : gm.GetIngredientCount(offer.id);
            int cap = bottle ? gm.BottleCapacity : gm.IngredientCapacityPerKind;
            int wallet = gm.State.player.cleanCash + gm.State.player.dirtyCash;
            int room = VendorScreenFormat.RoomFor(owned, cap);
            int affordable = VendorScreenFormat.AffordableUnits(offer.unitCost, wallet);
            int attempt = Math.Min(bulk, Math.Min(room, affordable));
            int needTotal = offer.unitCost > 0 ? offer.unitCost * Math.Max(1, bulk) : 0;
            if (attempt <= 0)
            {
                if (cap > 0 && room <= 0) return Fail(bottle ? VendorScreenFormat.HotbarFullLine : VendorScreenFormat.IngredientCapLine);
                return Fail(VendorScreenFormat.NotEnoughCashLine(needTotal, wallet));
            }

            int bought;
            string error;
            if (_counter != null)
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
                if (error.IndexOf("capacity", StringComparison.OrdinalIgnoreCase) >= 0) message = VendorScreenFormat.HotbarFullLine;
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
                SetFeedback(VendorScreenFormat.BoughtLine(bought, offer.name, paid), false);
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
                CoreResult added = offer.isIngredient ? gm.AddIngredient(offer.id, 1) : gm.AddBottle(offer.id, quality);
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

        /// <summary>Re-reads Core and repaints the title, list window, detail strip, capacity line, wallet and feedback.</summary>
        public void Refresh()
        {
            if (!_uiReady || _panel == null) return;
            GameManager gm = EffectiveGame();
            bool hasGame = gm != null && gm.State != null && gm.State.player != null && gm.Config != null;
            int count = _offers != null ? _offers.Length : 0;
            _selected = count <= 0 ? 0 : ClampIndex(_selected);
            _scroll = VendorScreenFormat.FirstVisibleRow(_selected, count, VendorScreenFormat.VisibleRows);

            if (_titleText != null) _titleText.text = VendorScreenFormat.TitleFor(_vendorKind, _vendorTitle);
            if (_subtitleText != null) _subtitleText.text = VendorScreenFormat.SubtitleFor(_vendorKind);
            if (_hintText != null) _hintText.text = VendorScreenFormat.Hint;

            // list window
            for (int slot = 0; slot < _rows.Length; slot++)
            {
                RowWidgets row = _rows[slot];
                if (row == null || row.root == null) continue;
                int index = _scroll + slot;
                if (index < 0 || index >= count)
                {
                    SetActiveSafe(row.root, false);
                    continue;
                }
                SetActiveSafe(row.root, true);
                bool selected = index == _selected;
                VendorItemView view = BuildViewAt(index);
                if (row.pill != null) UiKit.Style(row.pill, UiKit.Round8(), selected ? UiKit.Panel : UiKit.Panel2, true);
                if (row.selection != null) SetActiveSafe(row.selection.gameObject, selected);
                if (row.label != null)
                {
                    row.label.text = VendorScreenFormat.RowLine(view, selected);
                    row.label.color = selected ? UiKit.Amber : UiKit.Cream;
                }
                Sprite sprite = IconSprites.Get(view.iconId);
                if (sprite != null)
                {
                    if (row.icon != null)
                    {
                        row.icon.sprite = sprite;
                        row.icon.type = Image.Type.Simple;
                        row.icon.color = selected ? UiKit.Amber : UiKit.Cream;
                        SetActiveSafe(row.icon.gameObject, true);
                    }
                    if (row.glyph != null) SetActiveSafe(row.glyph.gameObject, false);
                }
                else
                {
                    if (row.icon != null) SetActiveSafe(row.icon.gameObject, false);
                    if (row.glyph != null)
                    {
                        row.glyph.text = view.glyph;
                        row.glyph.color = selected ? UiKit.Amber : UiKit.Muted;
                        SetActiveSafe(row.glyph.gameObject, true);
                    }
                }
            }

            // detail strip
            if (_bulkText != null) _bulkText.text = VendorScreenFormat.BulkLabel(_bulkIndex);
            if (count <= 0)
            {
                if (_costText != null) _costText.text = "";
                if (_summaryText != null) _summaryText.text = VendorScreenFormat.NothingForSaleLine;
                if (_capacityText != null) { _capacityText.text = ""; }
                if (_walletText != null) _walletText.text = hasGame ? WalletLineOf(gm) : VendorScreenFormat.NoRunLine;
            }
            else
            {
                VendorItemOffer offer = _offers[_selected];
                bool bottle = !offer.isIngredient;
                int owned = hasGame ? (bottle ? gm.BottleCount : gm.GetIngredientCount(offer.id)) : 0;
                int cap = hasGame ? (bottle ? gm.BottleCapacity : gm.IngredientCapacityPerKind) : 0;
                int clean = hasGame ? Math.Max(0, gm.State.player.cleanCash) : 0;
                int dirty = hasGame ? Math.Max(0, gm.State.player.dirtyCash) : 0;
                int wallet = clean + dirty;
                VendorItemView view = VendorScreenFormat.BuildView(offer, owned, cap, _bulkIndex, wallet);
                if (_costText != null) _costText.text = VendorScreenFormat.CostLine(view.unitCost, view.bulkCount, view.totalCost);
                if (_summaryText != null) _summaryText.text = hasGame ? VendorScreenFormat.SummaryLine(view.bulkCount, view.totalCost, clean, dirty) : "";
                if (_capacityText != null)
                {
                    _capacityText.text = VendorScreenFormat.CapacityLine(VendorScreenFormat.CapacityLabel(offer), owned, cap, view.bulkCount);
                    _capacityText.color = CapacityColor(VendorScreenFormat.CapacityStatus(owned, cap, view.bulkCount));
                }
                if (_walletText != null) _walletText.text = hasGame ? VendorScreenFormat.WalletLine(clean, dirty) : VendorScreenFormat.NoRunLine;
            }

            if (_feedbackText != null)
            {
                _feedbackText.text = _feedback;
                _feedbackText.color = _feedbackError ? UiKit.Red : UiKit.Green;
                SetActiveSafe(_feedbackText.gameObject, _feedback.Length > 0);
            }
        }

        private VendorItemView BuildViewAt(int index)
        {
            VendorItemOffer offer = _offers[index];
            GameManager gm = EffectiveGame();
            bool hasGame = gm != null && gm.State != null && gm.State.player != null && gm.Config != null;
            bool bottle = !offer.isIngredient;
            int owned = hasGame ? (bottle ? gm.BottleCount : gm.GetIngredientCount(offer.id)) : 0;
            int cap = hasGame ? (bottle ? gm.BottleCapacity : gm.IngredientCapacityPerKind) : 0;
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
            int count = _offers != null ? _offers.Length : 0;
            if (count <= 0) return 0;
            if (index < 0) return 0;
            if (index >= count) return count - 1;
            return index;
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

        private void OnRowClicked(int index)
        {
            if (!IsVisible) return;
            Select(index);
        }

        // ------------------------------------------------------------------ UI build

        private void EnsureUi()
        {
            if (_uiReady && _panel != null) { BindButtons(); return; }
            BuildRuntimePanel();
        }

        /// <summary>
        /// Builds the vendor screen in code under this transform (idempotent): VENDOR_Panel
        /// (full-screen dimmer + 1000x720 card) with VENDOR_Title/Subtitle, VENDOR_Row_1..8 (+
        /// _Label, _Select, _Icon, _Glyph), VENDOR_Detail (VENDOR_BulkLeft/BulkText/BulkRight,
        /// VENDOR_Cost, VENDOR_Summary, VENDOR_Capacity, VENDOR_Wallet, VENDOR_Feedback,
        /// VENDOR_Buy + _Label) and VENDOR_Hint.
        /// </summary>
        public void BuildRuntimePanel()
        {
            if (_uiReady && _panel != null) return;
            GameObject panel = UiKit.NewUiObject(RuntimePanelName, transform);
            _panel = panel;
            UiKit.Stretch(UiKit.RectOf(panel));
            UiKit.MakeStretchedImage(panel.transform, "VENDOR_Dimmer", null, new Color(0f, 0f, 0f, BackdropAlpha), true);

            Image frame = UiKit.MakeSizedImage(panel.transform, "VENDOR_Frame", UiKit.Round16(), UiKit.PanelOpaque,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardW, CardH, true);
            Transform ft = frame.transform;
            UiKit.MakeSizedImage(ft, "VENDOR_Outline", UiKit.Outline16(), UiKit.Line,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardW, CardH, false);

            _titleText = UiKit.MakeText(ft, "VENDOR_Title", "", 30, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -20f, 720f, 40f);
            _subtitleText = UiKit.MakeText(ft, "VENDOR_Subtitle", "", 17, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 30f, -58f, 720f, 24f);

            for (int i = 0; i < VendorScreenFormat.VisibleRows; i++)
            {
                string node = "VENDOR_Row_" + (i + 1);
                float y = RowTop - i * RowPitch;
                Image pill = UiKit.MakeSizedImage(ft, node, UiKit.Round8(), UiKit.Panel2,
                    0f, 1f, 0f, 1f, RowX, y, RowW, RowH, true);
                Button btn = pill.gameObject.AddComponent<Button>();
                Image selection = UiKit.MakeImage(pill.transform, node + "_Select", UiKit.Outline16(), UiKit.Amber,
                    Vector2.zero, new Vector2(1f, 1f), Vector2.zero, Vector2.zero, false);
                selection.gameObject.SetActive(false);
                Image icon = UiKit.MakeSizedImage(pill.transform, node + "_Icon", null, UiKit.Cream,
                    0f, 0.5f, 0f, 0.5f, 10f, 0f, IconSize, IconSize, false);
                icon.gameObject.SetActive(false);
                Text glyph = UiKit.MakeText(pill.transform, node + "_Glyph", "", 15, UiKit.Muted, true, TextAnchor.MiddleCenter,
                    0f, 0.5f, 0f, 0.5f, 10f, 0f, IconSize, IconSize);
                Text label = UiKit.MakeText(pill.transform, node + "_Label", "", 18, UiKit.Cream, false, TextAnchor.MiddleLeft,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                UiKit.Stretch(UiKit.RectOf(label.gameObject), 50f, 2f, 12f, 2f);
                VendorRowHover hover = pill.gameObject.AddComponent<VendorRowHover>();
                hover.owner = this;
                hover.index = i;
                RowWidgets row = new RowWidgets();
                row.root = pill.gameObject;
                row.button = btn;
                row.pill = pill;
                row.selection = selection;
                row.icon = icon;
                row.glyph = glyph;
                row.label = label;
                row.hover = hover;
                _rows[i] = row;
            }

            Image detail = UiKit.MakeSizedImage(ft, "VENDOR_Detail", UiKit.Round16(), UiKit.Panel,
                0f, 1f, 0f, 1f, RowX, -516f, RowW, 120f, false);
            Transform dt = detail.transform;

            // bulk selector: ◀ +5 ▶
            _bulkLeft = MakeSmallButton(dt, "VENDOR_BulkLeft", "◀", 14f, -10f, 40f, 40f);
            _bulkText = UiKit.MakeText(dt, "VENDOR_BulkText", "+1", 22, UiKit.Amber, true, TextAnchor.MiddleCenter,
                0f, 1f, 0f, 1f, 58f, -10f, 76f, 40f);
            _bulkRight = MakeSmallButton(dt, "VENDOR_BulkRight", "▶", 138f, -10f, 40f, 40f);
            _costText = UiKit.MakeText(dt, "VENDOR_Cost", "", 19, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 196f, -10f, 260f, 40f);
            _summaryText = UiKit.MakeText(dt, "VENDOR_Summary", "", 16, UiKit.Muted, false, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -16f, -10f, 470f, 40f);

            _capacityText = UiKit.MakeText(dt, "VENDOR_Capacity", "", 18, UiKit.Green, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 16f, -58f, 560f, 26f);
            _walletText = UiKit.MakeText(dt, "VENDOR_Wallet", "", 15, UiKit.Muted, false, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -16f, -58f, 320f, 26f);
            _feedbackText = UiKit.MakeText(dt, "VENDOR_Feedback", "", 17, UiKit.Green, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 16f, -87f, 620f, 26f);

            // Right-anchored inside the detail card: anchor (1,1), pivot (1,1).
            Image buy = UiKit.MakeSizedImage(dt, "VENDOR_Buy", UiKit.Pill(), UiKit.Amber,
                1f, 1f, 1f, 1f, -16f, -78f, 190f, 38f, true);
            _buyButton = buy.gameObject.AddComponent<Button>();
            Text buyLabel = UiKit.MakeText(buy.transform, "VENDOR_Buy_Label", VendorScreenFormat.BuyButtonLabel, 18, UiKit.Ink, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(buyLabel.gameObject), 8f, 2f, 8f, 2f);

            _hintText = UiKit.MakeText(ft, "VENDOR_Hint", VendorScreenFormat.Hint, 15, UiKit.Muted, false, TextAnchor.MiddleCenter,
                0.5f, 0f, 0.5f, 0f, 0f, 12f, 900f, 22f);

            _uiReady = true;
            _rowActions = null;
            _buttonsBound = false;
            BindButtons();
            SetActiveSafe(_panel, false);
        }

        private static Button MakeSmallButton(Transform parent, string name, string caption, float x, float y, float w, float h)
        {
            Image img = UiKit.MakeSizedImage(parent, name, UiKit.Pill(), UiKit.Panel2, 0f, 1f, 0f, 1f, x, y, w, h, true);
            Button btn = img.gameObject.AddComponent<Button>();
            Text label = UiKit.MakeText(img.transform, name + "_Label", caption, 18, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(label.gameObject), 2f, 2f, 2f, 2f);
            return btn;
        }

        private void BindButtons()
        {
            if (_buttonsBound) return;
            if (_bulkLeft != null)
            {
                if (_bulkLeftAction == null) _bulkLeftAction = delegate { CycleBulk(-1); };
                _bulkLeft.onClick.RemoveListener(_bulkLeftAction);
                _bulkLeft.onClick.AddListener(_bulkLeftAction);
            }
            if (_bulkRight != null)
            {
                if (_bulkRightAction == null) _bulkRightAction = delegate { CycleBulk(1); };
                _bulkRight.onClick.RemoveListener(_bulkRightAction);
                _bulkRight.onClick.AddListener(_bulkRightAction);
            }
            if (_buyButton != null)
            {
                if (_buyAction == null) _buyAction = delegate { BuySelected(); };
                _buyButton.onClick.RemoveListener(_buyAction);
                _buyButton.onClick.AddListener(_buyAction);
            }
            if (_rowActions == null || _rowActions.Length != _rows.Length) _rowActions = new UnityAction[_rows.Length];
            for (int i = 0; i < _rows.Length; i++)
            {
                RowWidgets row = _rows[i];
                if (row == null || row.button == null) continue;
                if (_rowActions[i] == null)
                {
                    int index = i;
                    _rowActions[i] = delegate { OnRowClicked(index); };
                }
                row.button.onClick.RemoveListener(_rowActions[i]);
                row.button.onClick.AddListener(_rowActions[i]);
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (_bulkLeft != null && _bulkLeftAction != null) _bulkLeft.onClick.RemoveListener(_bulkLeftAction);
            if (_bulkRight != null && _bulkRightAction != null) _bulkRight.onClick.RemoveListener(_bulkRightAction);
            if (_buyButton != null && _buyAction != null) _buyButton.onClick.RemoveListener(_buyAction);
            if (_rowActions != null)
            {
                for (int i = 0; i < _rows.Length && i < _rowActions.Length; i++)
                {
                    if (_rows[i] != null && _rows[i].button != null && _rowActions[i] != null) _rows[i].button.onClick.RemoveListener(_rowActions[i]);
                }
            }
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }

    /// <summary>Pointer hover on a VENDOR_Row_n row selects that offer (EventSystem).</summary>
    public sealed class VendorRowHover : MonoBehaviour, IPointerEnterHandler
    {
        public VendorScreenUI owner;
        public int index;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner == null) return;
            int offerIndex = owner.FirstVisible + index;
            if (offerIndex >= 0 && offerIndex < owner.OfferCount) owner.Select(offerIndex);
        }
    }
}
