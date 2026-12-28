using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.UI
{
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
        public int unitCost;
        /// <summary>Shake quality of a bottle offer (1.0 = standard; ignored for ingredients).</summary>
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
        public const int VisibleRows = 8;

        // ------------------------------------------------------------------ copy

        /// <summary>Footer hint for the vendor screen keys.</summary>
        public const string Hint = "[W/S] item · [A/D] bulk · [Enter] buy · [Esc] close";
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

        // ------------------------------------------------------------------ feedback lines (≤ 48 chars)

        /// <summary>"Bought 5 × Soda — $25." (clamped to MaxFeedbackLength).</summary>
        public static string BoughtLine(int bought, string name, int paid)
        {
            string n = Clean(name);
            string line = "Bought " + I(bought) + " × " + (n.Length > 0 ? n : "item") + " — " + Money(Math.Max(0, paid)) + ".";
            return Truncate(line, MaxFeedbackLength);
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
