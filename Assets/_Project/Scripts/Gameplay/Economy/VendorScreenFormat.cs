using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Underlord.UI
{
    /// <summary>
    /// One row of the vendor screen's live inventory read-out (YOUR INVENTORY): one REAL carried
    /// stack (a BottleStock — product + quality + recipe — or an IngredientStock), never merged
    /// across stacks. Pure view data: id = product id (bottles) or ingredient id (mix-ins) and is
    /// also the icon id (Resources/UI/Icons/ui_icon_&lt;id&gt;.png); count = carried units in the
    /// stack; tag = quality badge ("Q120"; "" for ingredients / legacy entries); detail = bottle
    /// recipe summary ("Energy Drink ×1 · Hot Sauce ×1" or "Plain"; "" when unknown); qualityPercent
    /// = the stack's quality percent (0 for ingredients / legacy entries).
    /// </summary>
    public struct InventoryEntry
    {
        public string id;
        public string iconId;
        public string name;
        public int count;
        public bool isIngredient;
        public string tag;
        public string detail;
        public int qualityPercent;
    }

    /// <summary>Visual state of the vendor capacity line (Ok green / Tight amber / Full red).</summary>
    public enum VendorCapacity
    {
        Ok = 0,
        Tight = 1,
        Full = 2
    }

    /// <summary>
    /// One purchasable offer handed to VendorScreenUI (pure view data: no Core types). Hardware
    /// counters build these from ShopCounterInteractable offers (base bottle + ingredients);
    /// wholesalers / fronts and tests can pass any list.
    /// </summary>
    public struct VendorItemOffer
    {
        public string id;
        public string name;
        public bool isIngredient;
        public bool isFurniture;
        public int unitCost;
        /// <summary>Shake quality of a bottle offer (1.0 = standard; ignored for ingredients/furniture).</summary>
        public float quality;
    }

    /// <summary>View-model for one vendor list row (pure; VendorScreenFormat.BuildView fills it).</summary>
    public struct VendorItemView
    {
        public string id;
        public string name;
        public string iconId;
        public string glyph;
        public bool isIngredient;
        public int unitCost;
        /// <summary>Units already owned (bottles/packs for a bottle offer, ingredient count for an ingredient).</summary>
        public int owned;
        /// <summary>Owned cap (BottleCapacity / ingredientCapPerKind); 0 = unlimited.</summary>
        public int cap;
        public int bulkIndex;
        /// <summary>Bulk amount for bulkIndex: 1, 5 or 10.</summary>
        public int bulkCount;
        /// <summary>unitCost * bulkCount.</summary>
        public int totalCost;
        /// <summary>True when the wallet (dirty + clean, what Core.TrySpend charges) covers totalCost.</summary>
        public bool affordable;
        /// <summary>True when at least bulkCount more units fit under the cap.</summary>
        public bool capacityOk;
        /// <summary>affordable &amp;&amp; capacityOk: the full bulk amount can be bought right now.</summary>
        public bool canBuy;
    }

    /// <summary>
    /// Engine-free copy + math for the Phase 2 Shop / Vendor Counter screen (Hardware Supply,
    /// Wholesaler, Front purchases: item list, stock count, bulk +1 / +5 / +10 selector, total
    /// cost, capacity check). Pure BCL, namespace Underlord.UI, assembly UL.Gameplay (like the
    /// other *Format helpers, so EditMode tests can reference it). No UnityEngine, no Core types.
    ///
    /// Money note: Core charges purchases through GameManager.TrySpend (dirty cash first, then
    /// clean) — there is no clean-only spend API — so "affordable" and the wallet lines use
    /// dirty + clean. SummaryLine keeps the design copy "Bulk ×5 · $125 · clean $1,240" (clean
    /// cash first; " + dirty $N" is appended when dirty cash is non-zero).
    ///
    /// All feedback strings are clamped to MaxFeedbackLength (48) with an ellipsis.
    /// </summary>
    public static class VendorScreenFormat
    {
        public const int BulkStepCount = 3;
        /// <summary>Bulk selector amounts in cycle order: +1, +5, +10.</summary>
        public static readonly int[] BulkCounts = { 1, 5, 10 };
        public const int BulkDefaultIndex = 0;
        public const int MaxFeedbackLength = 48;
        /// <summary>Item grid: 5 columns x 3 rows = 15 cells per page.</summary>
        public const int GridColumns = 5;
        public const int GridRows = 3;
        public const int PageSize = GridColumns * GridRows;
        /// <summary>Legacy name for the number of visible slots; now the 15 grid cells of one page (PageSize).</summary>
        public const int VisibleRows = PageSize;
        /// <summary>Max characters of an item name rendered in a grid cell (word-aware clip with "…").</summary>
        public const int MaxCellTitleLength = 26;
        /// <summary>Max inventory lines shown at once in the VENDOR_Inventory panel (the rest collapse to "+N more").</summary>
        public const int InventoryMaxLines = 8;

        // ------------------------------------------------------------------ copy

        /// <summary>Footer hint for the vendor screen keys (second click on the selected cell also buys).</summary>
        public const string Hint = "[WASD] pick · [Q/Tab] page · [Z/X] bulk · [Enter/Click] buy · [Esc/E] close";
        /// <summary>Inventory panel header.</summary>
        public const string InventoryTitle = "YOUR INVENTORY";
        /// <summary>Inventory panel line when the player carries nothing.</summary>
        public const string InventoryEmptyLine = "Empty — nothing bought yet.";
        /// <summary>Bottle recipe summary for a plain bottle (no ingredients) in a YOUR INVENTORY row.</summary>
        public const string PlainLabel = "Plain";
        /// <summary>Full-buy feedback suffix: bottle went to the hotbar.</summary>
        public const string WhereHotbar = "added to Hotbar";
        /// <summary>Full-buy feedback suffix: ingredient went to the mix-ins.</summary>
        public const string WhereMixIns = "added to Mix-ins";
        /// <summary>Buy action label.</summary>
        public const string BuyAction = "[Enter] Buy";
        /// <summary>Buy button caption.</summary>
        public const string BuyButtonLabel = "Buy";
        public const string NoRunLine = "No run active.";
        public const string NothingForSaleLine = "Nothing for sale.";
        public const string HotbarFullLine = "Hotbar full.";
        public const string IngredientCapLine = "Ingredient cap reached.";
        /// <summary>Kept for copy/tests (Core has no clean-only spend; shortfalls report NotEnoughCashLine).</summary>
        public const string NotEnoughCleanLine = "Not enough clean cash.";
        public const string PurchaseFailedLine = "Purchase failed.";
        public const string GlyphEmpty = "—";

        /// <summary>Partial-buy reasons used by PartialLine ("Bought 3 of 5 — hotbar full.").</summary>
        public const string ReasonHotbarFull = "hotbar full";
        public const string ReasonCap = "cap reached";
        public const string ReasonCash = "not enough cash";
        public const string ReasonStopped = "limit reached";

        private const string Sep = " · ";

        // ------------------------------------------------------------------ titles

        private static string Clean(string text)
        {
            return text == null ? "" : text.Trim();
        }

        private static string I(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Money(int dollars)
        {
            return "$" + dollars.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>Lower-case vendor kind key ("hardware", "wholesaler", "front"); trimmed, default "hardware" when empty.</summary>
        public static string NormalizeKind(string vendorKind)
        {
            string k = Clean(vendorKind).ToLowerInvariant();
            return k.Length == 0 ? "hardware" : k;
        }

        /// <summary>
        /// Screen title: a non-empty serialized vendorTitle wins; else by kind —
        /// "hardware" → "HARDWARE SUPPLY", "wholesaler" → "WHOLESALER", "front" → "FRONT COUNTER",
        /// anything else → "SUPPLIER".
        /// </summary>
        public static string TitleFor(string vendorKind, string vendorTitle)
        {
            string title = Clean(vendorTitle);
            if (title.Length > 0) return title;
            switch (NormalizeKind(vendorKind))
            {
                case "hardware": return "HARDWARE SUPPLY";
                case "wholesaler": return "WHOLESALER";
                case "front": return "FRONT COUNTER";
                case "supplier": return "SUPPLIER";
                default: return "SUPPLIER";
            }
        }

        /// <summary>Subtitle under the title: kind descriptor ("Bottles &amp; drink ingredients", "Wholesale stock", "Front stock", fallback "Supplies").</summary>
        public static string SubtitleFor(string vendorKind)
        {
            switch (NormalizeKind(vendorKind))
            {
                case "hardware": return "Bottles & drink ingredients";
                case "wholesaler": return "Wholesale stock";
                case "front": return "Front stock";
                default: return "Supplies";
            }
        }

        // ------------------------------------------------------------------ bulk selector

        /// <summary>Bulk amount for a bulk index (clamped 0..2): 1, 5 or 10.</summary>
        public static int BulkCount(int bulkIndex)
        {
            int i = bulkIndex < 0 ? 0 : (bulkIndex >= BulkStepCount ? BulkStepCount - 1 : bulkIndex);
            return BulkCounts[i];
        }

        /// <summary>Cycles the bulk index by delta with wrap-around over +1 / +5 / +10.</summary>
        public static int CycleBulk(int bulkIndex, int delta)
        {
            int start = bulkIndex < 0 ? 0 : (bulkIndex >= BulkStepCount ? BulkStepCount - 1 : bulkIndex);
            int m = (start + delta) % BulkStepCount;
            return m < 0 ? m + BulkStepCount : m;
        }

        /// <summary>Selector caption: "+1" / "+5" / "+10".</summary>
        public static string BulkLabel(int bulkIndex)
        {
            return "+" + I(BulkCount(bulkIndex));
        }

        /// <summary>Detail-strip selector line: "Bulk ◀ +5 ▶".</summary>
        public static string BulkLine(int bulkIndex)
        {
            return "Bulk ◀ " + BulkLabel(bulkIndex) + " ▶";
        }

        // ------------------------------------------------------------------ capacity + affordability math

        /// <summary>Units that still fit: cap &lt;= 0 = unlimited (int.MaxValue), else max(0, cap - owned).</summary>
        public static int RoomFor(int owned, int cap)
        {
            if (cap <= 0) return int.MaxValue;
            int room = cap - (owned < 0 ? 0 : owned);
            return room < 0 ? 0 : room;
        }

        /// <summary>Units the wallet can pay for at unitCost: unitCost &lt;= 0 = unlimited, wallet &lt;= 0 = 0, else wallet / unitCost.</summary>
        public static int AffordableUnits(int unitCost, int wallet)
        {
            if (unitCost <= 0) return int.MaxValue;
            if (wallet <= 0) return 0;
            return wallet / unitCost;
        }

        /// <summary>Capacity state for the selected bulk amount: Full when no room, Tight when room &lt; bulk, else Ok.</summary>
        public static VendorCapacity CapacityStatus(int owned, int cap, int bulkCount)
        {
            if (cap <= 0) return VendorCapacity.Ok;
            int room = RoomFor(owned, cap);
            if (room <= 0) return VendorCapacity.Full;
            return room < bulkCount ? VendorCapacity.Tight : VendorCapacity.Ok;
        }

        /// <summary>
        /// Capacity line: "Hotbar 4 / 160 — room for 156" when the full bulk fits, "Only room for
        /// 7 of 10" when it does not, "Hotbar full (160 / 160)" when there is no room, and
        /// "Soda 4 — no cap" for unlimited caps.
        /// </summary>
        public static string CapacityLine(string label, int owned, int cap, int bulkCount)
        {
            string name = Clean(label);
            if (name.Length == 0) name = "Stock";
            int have = owned < 0 ? 0 : owned;
            if (cap <= 0) return name + " " + I(have) + " — no cap";
            int room = RoomFor(have, cap);
            int bulk = bulkCount < 1 ? 1 : bulkCount;
            if (room <= 0) return name + " full (" + I(have) + " / " + I(cap) + ")";
            if (room < bulk) return "Only room for " + I(room) + " of " + I(bulk);
            return name + " " + I(have) + " / " + I(cap) + " — room for " + I(room);
        }

        /// <summary>Label for the capacity line of an offer: "Hotbar" for bottles, the item name for ingredients.</summary>
        public static string CapacityLabel(VendorItemOffer offer)
        {
            if (!offer.isIngredient) return "Hotbar";
            string name = Clean(offer.name);
            return name.Length > 0 ? name : "Stock";
        }

        // ------------------------------------------------------------------ hotbar slot capacity (slot mode)

        /// <summary>
        /// Real room left for a bottle offer in hotbar slot mode (Core: hotbarSlots x itemStackLimit,
        /// same-key stacks merge up to itemStackLimit pack units, a different key opens a new slot):
        ///   freeInExisting = pack units that fit into existing stacks of the same key (product, no
        ///     ingredients, the offer's quality, loose tier) up to perSlot each;
        ///   freeSlots x perSlot = pack units that fit in free hotbar slots;
        /// clamped by capRoom = max(0, BottleCapacity - carried bottles). All args clamp at 0.
        /// </summary>
        public static int SlotRoom(int freeSlots, int perSlot, int freeInExisting, int capRoom)
        {
            if (perSlot <= 0) return 0;
            long room = (freeInExisting < 0 ? 0L : freeInExisting) + (long)(freeSlots < 0 ? 0 : freeSlots) * perSlot;
            long cap = capRoom < 0 ? 0L : capRoom;
            if (room > cap) room = cap;
            return room > int.MaxValue ? int.MaxValue : (int)room;
        }

        /// <summary>Capacity state for real room left: Full when room &lt;= 0, Tight when room &lt; bulk, else Ok.</summary>
        public static VendorCapacity CapacityStatusForRoom(int room, int bulkCount)
        {
            if (room <= 0) return VendorCapacity.Full;
            return room < bulkCount ? VendorCapacity.Tight : VendorCapacity.Ok;
        }

        /// <summary>
        /// Slot-aware bottle capacity line (slot mode):
        ///   "Hotbar 8 / 8 slots — full"                                   (no room at all)
        ///   "Only room for 2 of 5 — Hotbar 8 / 8 slots"                   (room &lt; bulk)
        ///   "Hotbar 8 / 8 slots — room for 2 in existing stacks"          (no free slot, same-key stack has room)
        ///   "Hotbar 3 / 8 slots — room for 100 more (5 free slots)"       (free slots)
        /// slotsUsed / slots display the slot count, room the real pack units left (SlotRoom),
        /// freeSlots the unused hotbar slots.
        /// </summary>
        public static string BottleCapacityLine(int slotsUsed, int slots, int room, int freeSlots, int bulkCount)
        {
            int used = slotsUsed < 0 ? 0 : slotsUsed;
            int total = slots < 0 ? 0 : slots;
            int left = room < 0 ? 0 : room;
            int bulk = bulkCount < 1 ? 1 : bulkCount;
            int free = freeSlots < 0 ? 0 : freeSlots;
            string head = "Hotbar " + I(used) + " / " + I(total) + " slots";
            if (left <= 0) return head + " — full";
            if (left < bulk) return "Only room for " + I(left) + " of " + I(bulk) + " — " + head;
            if (free <= 0) return head + " — room for " + I(left) + " in existing stacks";
            return head + " — room for " + I(left) + " more (" + I(free) + " free " + (free == 1 ? "slot" : "slots") + ")";
        }

        // ------------------------------------------------------------------ cost / summary lines

        /// <summary>"$5 × 5 = $25".</summary>
        public static string CostLine(int unitCost, int bulkCount, int totalCost)
        {
            return Money(Math.Max(0, unitCost)) + " × " + I(Math.Max(1, bulkCount)) + " = " + Money(Math.Max(0, totalCost));
        }

        /// <summary>"Bulk ×5 · $125 · clean $1,240" (the design line; clean cash clamped to at least 0).</summary>
        public static string SummaryLine(int bulkCount, int totalCost, int cleanCash)
        {
            return "Bulk ×" + I(Math.Max(1, bulkCount)) + Sep + Money(Math.Max(0, totalCost)) + Sep + "clean " + Money(Math.Max(0, cleanCash));
        }

        /// <summary>Same as SummaryLine; appends " + dirty $N" when dirty cash is non-zero (the wallet Core actually spends from).</summary>
        public static string SummaryLine(int bulkCount, int totalCost, int cleanCash, int dirtyCash)
        {
            string line = SummaryLine(bulkCount, totalCost, cleanCash);
            if (dirtyCash > 0) line += " + dirty " + Money(dirtyCash);
            return line;
        }

        /// <summary>"Clean $1,240 · Dirty $40".</summary>
        public static string WalletLine(int cleanCash, int dirtyCash)
        {
            return "Clean " + Money(Math.Max(0, cleanCash)) + Sep + "Dirty " + Money(Math.Max(0, dirtyCash));
        }

        // ------------------------------------------------------------------ row view

        /// <summary>Icon id for an item: the item id itself (Resources/UI/Icons/ui_icon_&lt;id&gt;.png).</summary>
        public static string IconIdFor(string itemId)
        {
            return Clean(itemId);
        }

        /// <summary>2-3 letter fallback glyph from an item id ("soda" → "SOD", "" → "—").</summary>
        public static string GlyphFor(string itemId)
        {
            string id = Clean(itemId);
            if (id.Length == 0) return GlyphEmpty;
            int n = id.Length < 3 ? id.Length : 3;
            return id.Substring(0, n).ToUpperInvariant();
        }

        /// <summary>Builds the row view-model from the offer, current owned/cap, the selected bulk index and the wallet (dirty + clean).</summary>
        public static VendorItemView BuildView(VendorItemOffer offer, int owned, int cap, int bulkIndex, int walletCash)
        {
            VendorItemView v = new VendorItemView();
            string id = Clean(offer.id);
            string name = Clean(offer.name);
            v.id = id;
            v.name = name.Length > 0 ? name : id;
            v.iconId = IconIdFor(id);
            v.glyph = GlyphFor(v.name);
            v.isIngredient = offer.isIngredient;
            v.unitCost = offer.unitCost < 0 ? 0 : offer.unitCost;
            v.owned = owned < 0 ? 0 : owned;
            v.cap = cap < 0 ? 0 : cap;
            v.bulkIndex = bulkIndex < 0 ? 0 : (bulkIndex >= BulkStepCount ? BulkStepCount - 1 : bulkIndex);
            v.bulkCount = BulkCount(v.bulkIndex);
            long total = (long)v.unitCost * v.bulkCount;
            v.totalCost = total > int.MaxValue ? int.MaxValue : (int)total;
            v.affordable = (long)(walletCash < 0 ? 0 : walletCash) >= v.totalCost;
            v.capacityOk = RoomFor(v.owned, v.cap) >= v.bulkCount;
            v.canBuy = v.affordable && v.capacityOk;
            return v;
        }

        /// <summary>"stock 3 / 20" (or "stock 3" when the cap is unlimited / 0).</summary>
        public static string OwnedLine(int owned, int cap)
        {
            int have = owned < 0 ? 0 : owned;
            return cap > 0 ? "stock " + I(have) + " / " + I(cap) : "stock " + I(have);
        }

        /// <summary>
        /// List row: "&gt; Soda · $5 · stock 3 / 20" when selected, "Soda · $5 · stock 3 / 20"
        /// otherwise. Name is clipped to 22 chars.
        /// </summary>
        public static string RowLine(VendorItemView view, bool selected)
        {
            string name = Clean(view.name);
            if (name.Length == 0) return "";
            string line = (selected ? "> " : "") + Truncate(name, 22) + Sep + Money(Math.Max(0, view.unitCost))
                + Sep + OwnedLine(view.owned, view.cap);
            return Truncate(line, 64);
        }

        /// <summary>First visible row for a list window of `visibleRows` rows around the selected index (0 when the list fits).</summary>
        public static int FirstVisibleRow(int selected, int count, int visibleRows)
        {
            if (count <= 0 || visibleRows <= 0 || count <= visibleRows) return 0;
            int max = count - visibleRows;
            int start = selected - visibleRows / 2;
            if (start < 0) start = 0;
            if (start > max) start = max;
            return start;
        }

        // ------------------------------------------------------------------ paged grid math (5 x 3 = 15 cells)

        /// <summary>Pages needed for count offers (always at least 1: an empty list is "Page 1 / 1 · 0 items").</summary>
        public static int PageCount(int count)
        {
            if (count <= 0) return 1;
            return (count + PageSize - 1) / PageSize;
        }

        /// <summary>Zero-based page of an offer index (-1 / negative → 0).</summary>
        public static int PageFor(int index)
        {
            if (index < 0) return 0;
            return index / PageSize;
        }

        /// <summary>Clamps an offer index to 0..count-1 (0 when the list is empty).</summary>
        public static int ClampIndex(int index, int count)
        {
            if (count <= 0) return 0;
            if (index < 0) return 0;
            if (index >= count) return count - 1;
            return index;
        }

        /// <summary>Clamps a zero-based page to 0..PageCount(count)-1.</summary>
        public static int ClampPage(int page, int count)
        {
            int pages = PageCount(count);
            if (page < 0) return 0;
            if (page >= pages) return pages - 1;
            return page;
        }

        /// <summary>First offer index shown on a zero-based page (page * PageSize, clamped to the list).</summary>
        public static int PageStart(int page, int count)
        {
            if (count <= 0) return 0;
            return ClampPage(page, count) * PageSize;
        }

        /// <summary>Cell slot (0..PageSize-1) of an offer index on its page (0 for negative / empty input).</summary>
        public static int SlotFor(int index)
        {
            if (index < 0) return 0;
            return index % PageSize;
        }

        /// <summary>
        /// Offer index shown in a cell: page * PageSize + slot, or -1 when the slot is outside
        /// 0..PageSize-1 or the page has no offer there (partial last page / empty list).
        /// </summary>
        public static int CellOfferIndex(int page, int slot, int count)
        {
            if (count <= 0 || slot < 0 || slot >= PageSize) return -1;
            int index = page * PageSize + slot;
            if (index < 0 || index >= count) return -1;
            return index;
        }

        /// <summary>
        /// Grid navigation for the 5-column x 3-row page (GridMove with GridColumns / PageSize).
        /// </summary>
        public static int GridMove(int selected, int dx, int dy, int count)
        {
            return GridMove(selected, dx, dy, count, GridColumns, PageSize);
        }

        /// <summary>
        /// Pure 2D grid move for a paged grid of `columns` columns and `pageSize` cells per page.
        /// Rule (tested):
        ///   Horizontal (dx != 0): the selection moves by dx in row-major order and clamps at the
        ///     ends of the whole list — so Left at the first cell of a row stays linear (crosses to
        ///     the previous row / previous page's last cell), Right at a row end crosses to the
        ///     next row / next page's first cell; no wrap around the whole list.
        ///   Vertical (dy != 0, dx == 0): the selection stays on its page and wraps rows within
        ///     the page ((row + dy) mod rows); on a partial last page a missing cell clamps to the
        ///     page's last offer.
        /// Returns the selected index clamped to 0..count-1 (0 when count &lt;= 0).
        /// </summary>
        public static int GridMove(int selected, int dx, int dy, int count, int columns, int pageSize)
        {
            if (count <= 0) return 0;
            if (columns < 1) columns = 1;
            if (pageSize < columns) pageSize = columns;
            int cur = ClampIndex(selected, count);
            if (dx == 0 && dy == 0) return cur;
            if (dx != 0)
            {
                int next = cur + dx;
                if (next < 0) next = 0;
                if (next >= count) next = count - 1;
                return next;
            }
            int rows = pageSize / columns;
            if (rows < 1) rows = 1;
            int page = cur / pageSize;
            int pageStart = page * pageSize;
            int pageEnd = pageStart + pageSize;
            if (pageEnd > count) pageEnd = count;
            int slot = cur - pageStart;
            int row = slot / columns;
            int col = slot % columns;
            int newRow = ((row + dy) % rows + rows) % rows;
            int index = pageStart + newRow * columns + col;
            if (index >= pageEnd) index = pageEnd - 1;
            if (index < pageStart) index = pageStart;
            return index;
        }

        /// <summary>"Page 1 / 3 · 45 items" (page is 1-based; "1 item" singular; page/pageCount clamped to 1..max(1, pageCount)).</summary>
        public static string PageText(int page, int pageCount, int offerCount)
        {
            int pages = pageCount < 1 ? 1 : pageCount;
            int p = page < 1 ? 1 : (page > pages ? pages : page);
            int n = offerCount < 0 ? 0 : offerCount;
            return "Page " + I(p) + " / " + I(pages) + Sep + I(n) + (n == 1 ? " item" : " items");
        }

        // ------------------------------------------------------------------ grid cell + detail copy

        /// <summary>
        /// Word-aware clip of an item name for a grid cell: at most MaxCellTitleLength (26) chars,
        /// cut at the last word boundary when that keeps at least 8 characters, else a hard clip;
        /// a clipped name ends with "…" (1 char).
        /// </summary>
        public static string TruncateWord(string text, int max)
        {
            string s = Clean(text);
            if (max <= 0) return "";
            if (s.Length <= max) return s;
            if (max == 1) return "…";
            int limit = max - 1;
            int cut = s.LastIndexOf(' ', limit);
            if (cut > 0)
            {
                string head = s.Substring(0, cut).TrimEnd();
                if (head.Length >= 8) return head + "…";
            }
            return Truncate(s, max);
        }

        /// <summary>Grid cell title: the item name clipped to 26 chars (word-aware); "" when nameless.</summary>
        public static string CellTitle(VendorItemView view)
        {
            string name = Clean(view.name);
            if (name.Length == 0) return "";
            return TruncateWord(name, MaxCellTitleLength);
        }

        /// <summary>Grid cell price line: "$5".</summary>
        public static string PriceLine(VendorItemView view)
        {
            return Money(Math.Max(0, view.unitCost));
        }

        /// <summary>
        /// Grid cell corner tag: "3/20" when the item is capped, "×3" for an uncapped item the
        /// player already owns, "" when uncapped and not owned.
        /// </summary>
        public static string OwnedTag(VendorItemView view)
        {
            int have = view.owned < 0 ? 0 : view.owned;
            if (view.cap > 0) return I(have) + "/" + I(view.cap);
            if (have > 0) return "×" + I(have);
            return "";
        }

        /// <summary>Grid cell kind tag: "MIX-IN" for ingredients, "BOTTLE" for bottles.</summary>
        public static string KindTag(bool isIngredient)
        {
            return isIngredient ? "MIX-IN" : "BOTTLE";
        }

        /// <summary>Detail kind line: "Mix-in ingredient" / "Bottle · base stock".</summary>
        public static string KindLine(bool isIngredient)
        {
            return isIngredient ? "Mix-in ingredient" : "Bottle · base stock";
        }

        /// <summary>Detail owned line: "Owned 3 / 20" (capped) or "Owned 3" (uncapped).</summary>
        public static string DetailOwnedLine(VendorItemView view)
        {
            int have = view.owned < 0 ? 0 : view.owned;
            return view.cap > 0 ? "Owned " + I(have) + " / " + I(view.cap) : "Owned " + I(have);
        }

        // ------------------------------------------------------------------ inventory panel copy

        /// <summary>Builds a legacy inventory entry with no quality / recipe (iconId = item id; name falls back to the id; count clamped ≥ 0).</summary>
        public static InventoryEntry MakeInventoryEntry(string id, string name, int count, bool isIngredient)
        {
            InventoryEntry e = new InventoryEntry();
            e.id = Clean(id);
            string n = Clean(name);
            e.name = n.Length > 0 ? n : e.id;
            e.count = count < 0 ? 0 : count;
            e.isIngredient = isIngredient;
            e.iconId = IconIdFor(e.id);
            e.tag = "";
            e.detail = "";
            e.qualityPercent = 0;
            return e;
        }

        /// <summary>
        /// Builds one REAL carried-stack inventory entry (bottles: qualityPercent + recipe detail;
        /// ingredients: pass qualityPercent 0 / detail ""). tag = "Q&lt;qualityPercent&gt;" for a
        /// bottle stack, "" for ingredients; detail trimmed ("Energy Drink ×1 · Hot Sauce ×1" or "Plain").
        /// </summary>
        public static InventoryEntry MakeStackEntry(string id, string name, int count, bool isIngredient, int qualityPercent, string detail)
        {
            InventoryEntry e = MakeInventoryEntry(id, name, count, isIngredient);
            int qp = isIngredient || qualityPercent < 0 ? 0 : qualityPercent;
            e.qualityPercent = qp;
            e.tag = qp > 0 ? "Q" + I(qp) : "";
            e.detail = Clean(detail);
            return e;
        }

        /// <summary>
        /// Normalises the inventory rows the panel shows: drops count ≤ 0 entries and fills a
        /// missing name from the id — and keeps ONE ROW PER CARRIED STACK (no merging: a plain Q100
        /// bottle stack and a mixed Q120 stack of the same product are two rows, as they are two
        /// real hotbar stacks in Core). Missing tags are derived from qualityPercent; first-seen
        /// order kept. Null-safe.
        /// </summary>
        public static List<InventoryEntry> NormalizeInventory(IList<InventoryEntry> entries)
        {
            List<InventoryEntry> result = new List<InventoryEntry>();
            if (entries == null) return result;
            for (int i = 0; i < entries.Count; i++)
            {
                InventoryEntry e = entries[i];
                if (e.count <= 0) continue;
                string id = Clean(e.id);
                string name = Clean(e.name);
                if (name.Length == 0) name = id;
                string tag = Clean(e.tag);
                int qp = e.isIngredient ? 0 : (e.qualityPercent < 0 ? 0 : e.qualityPercent);
                if (tag.Length == 0 && qp > 0) tag = "Q" + I(qp);
                InventoryEntry r = MakeInventoryEntry(id, name, e.count, e.isIngredient);
                r.tag = tag;
                r.detail = Clean(e.detail);
                r.qualityPercent = qp;
                result.Add(r);
            }
            return result;
        }

        /// <summary>
        /// Row text of a carried stack (what VENDOR_InvRow_n_Name shows):
        ///   bottle with quality/recipe: "Small-Batch Bourbon · Q120 · Energy Drink ×1" (detail
        ///     "Plain" when empty);
        ///   ingredient / legacy entry without tag &amp; detail: just the name ("Hot Sauce").
        /// </summary>
        public static string InventoryRowText(InventoryEntry entry)
        {
            string name = Clean(entry.name);
            if (name.Length == 0) name = Clean(entry.id);
            if (name.Length == 0) name = "Item";
            if (entry.isIngredient) return name;
            string tag = Clean(entry.tag);
            string detail = Clean(entry.detail);
            if (tag.Length == 0 && detail.Length == 0) return name;
            if (tag.Length == 0 && entry.qualityPercent > 0) tag = "Q" + I(entry.qualityPercent);
            string recipe = detail.Length > 0 ? detail : PlainLabel;
            return tag.Length > 0 ? name + Sep + tag + Sep + recipe : name + Sep + recipe;
        }

        /// <summary>One inventory line: "Hot Sauce ×10" (ingredient / legacy) or "Small-Batch Bourbon · Q120 · Energy Drink ×1 · ×2" (stack with quality/recipe).</summary>
        public static string InventoryLine(InventoryEntry entry)
        {
            string row = InventoryRowText(entry);
            bool stack = !entry.isIngredient && (Clean(entry.tag).Length > 0 || Clean(entry.detail).Length > 0 || entry.qualityPercent > 0);
            int count = Math.Max(0, entry.count);
            return stack ? row + Sep + "×" + I(count) : row + " ×" + I(count);
        }

        /// <summary>Inventory header count: "2 stacks · 15 items" ("1 stack · 5 items"; "0 stacks · 0 items").</summary>
        public static string InventoryCountLine(IList<InventoryEntry> entries)
        {
            List<InventoryEntry> list = NormalizeInventory(entries);
            int stacks = list.Count;
            long total = 0;
            for (int i = 0; i < list.Count; i++) total += list[i].count;
            return I(stacks) + (stacks == 1 ? " stack" : " stacks") + Sep + I((int)Math.Min(int.MaxValue, total)) + (total == 1 ? " item" : " items");
        }

        /// <summary>Overflow line under the inventory list: "+3 more".</summary>
        public static string InventoryMoreLine(int hidden)
        {
            return "+" + I(hidden < 0 ? 0 : hidden) + " more";
        }

        /// <summary>
        /// Inventory panel text: normalized lines joined with '\n' in at most maxLines rows. When
        /// there are more stacks than rows the last row becomes "+N more" (so 9 stacks at
        /// maxLines 8 → 7 lines + "+2 more"). maxLines &lt;= 0 means no limit. Empty → InventoryEmptyLine.
        /// </summary>
        public static string InventoryText(IList<InventoryEntry> entries, int maxLines)
        {
            List<InventoryEntry> list = NormalizeInventory(entries);
            if (list.Count == 0) return InventoryEmptyLine;
            if (maxLines <= 0) maxLines = int.MaxValue;
            int hidden = list.Count > maxLines ? list.Count - (maxLines - 1) : 0;
            int shown = hidden > 0 ? maxLines - 1 : list.Count;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < shown; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(InventoryLine(list[i]));
            }
            if (hidden > 0)
            {
                if (shown > 0) sb.Append('\n');
                sb.Append(InventoryMoreLine(hidden));
            }
            return sb.ToString();
        }

        /// <summary>Number of normalized inventory stacks hidden behind "+N more" (0 when everything fits / empty / unlimited).</summary>
        public static int InventoryHidden(IList<InventoryEntry> entries, int maxLines)
        {
            List<InventoryEntry> list = NormalizeInventory(entries);
            if (maxLines <= 0 || list.Count <= maxLines) return 0;
            return list.Count - (maxLines - 1);
        }

        // ------------------------------------------------------------------ feedback lines (≤ 48 chars)

        /// <summary>"Bought 5 × Soda — $25." (clamped to MaxFeedbackLength).</summary>
        public static string BoughtLine(int bought, string name, int paid)
        {
            string n = Clean(name);
            string line = "Bought " + I(bought) + " × " + (n.Length > 0 ? n : "item") + " — " + Money(Math.Max(0, paid)) + ".";
            return Truncate(line, MaxFeedbackLength);
        }

        /// <summary>
        /// Full-buy line with where the goods went: "Bought 1 × Soda — $3. · added to Hotbar" —
        /// only when the composed line still fits MaxFeedbackLength (48); otherwise the plain
        /// BoughtLine (the inventory panel on screen already shows the new row).
        /// </summary>
        public static string BoughtLineWithWhere(int bought, string name, int paid, string where)
        {
            string plain = BoughtLine(bought, name, paid);
            string w = Clean(where);
            if (w.Length == 0) return plain;
            if (!plain.EndsWith(".", StringComparison.Ordinal)) return plain;
            string composed = plain + Sep + w;
            return composed.Length <= MaxFeedbackLength ? composed : plain;
        }

        /// <summary>"Bought 3 of 5 — hotbar full." (reasons: ReasonHotbarFull / ReasonCap / ReasonCash / ReasonStopped).</summary>
        public static string PartialLine(int bought, int requested, string reason)
        {
            string why = Clean(reason);
            if (why.Length == 0) why = ReasonStopped;
            string line = "Bought " + I(bought) + " of " + I(requested) + " — " + why + ".";
            return Truncate(line, MaxFeedbackLength);
        }

        /// <summary>"Not enough cash — need $125, have $80." (clamped to MaxFeedbackLength).</summary>
        public static string NotEnoughCashLine(int need, int have)
        {
            string line = "Not enough cash — need " + Money(Math.Max(0, need)) + ", have " + Money(Math.Max(0, have)) + ".";
            return Truncate(line, MaxFeedbackLength);
        }

        /// <summary>Refusal when the shops are shut: "Shops are shut — open 08:00 to 18:00." (same wording as the hardware counter).</summary>
        public static string ClosedLine(int shopsOpenHour, int shopsCloseHour)
        {
            return "Shops are shut — open " + HourClock(shopsOpenHour) + " to " + HourClock(shopsCloseHour) + ".";
        }

        private static string HourClock(int hour)
        {
            int h = ((hour % 24) + 24) % 24;
            return h.ToString("00", CultureInfo.InvariantCulture) + ":00";
        }

        /// <summary>Clips text to `max` characters, ending with "…" when cut ("…" = 1 char).</summary>
        public static string Truncate(string text, int max)
        {
            string s = text ?? "";
            if (max <= 0) return "";
            if (s.Length <= max) return s;
            if (max == 1) return "…";
            return s.Substring(0, max - 1) + "…";
        }
    }
}
