using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Underlord.UI
{
    /// <summary>
    /// One bottle hotbar card of the Inventory screen (pure view data; InventoryFormat fills it).
    /// slot = 0..SlotCount-1 (the hotbar slot, 4 x 2 grid); isEmpty = an empty dimmed slot
    /// ("Empty" + keycap digit). Filled rows mirror one real carried BottleStock stack:
    /// productId/iconId (product icon), name, qualityLabel ("Q120") + qualityTone
    /// ("green" | "cream" | "muted"), tierLabel ("Loose"), mixInSummary ("Plain" | "2 mix-ins"),
    /// countText ("×3") and metaLine ("×3 · Plain").
    /// </summary>
    public struct InventoryBottleRow
    {
        public int slot;
        public bool isEmpty;
        public string productId;
        public string iconId;
        public string name;
        public string glyph;
        public string qualityLabel;
        public string qualityTone;
        public string tierLabel;
        public string mixInSummary;
        public string countText;
        public string metaLine;
        public int qualityPercent;
        public int count;
        public int ingredientCount;
        public bool isSelected;
    }

    /// <summary>
    /// One carried mix-in row of the Inventory screen (one real IngredientStock).
    /// countText = "×6"; stockText = "6 / 20" (or "×6" when the cap is unlimited / 0);
    /// rowLine = "Energy Drink ×6 / 20".
    /// </summary>
    public struct InventoryIngredientRow
    {
        public string id;
        public string iconId;
        public string name;
        public string glyph;
        public int count;
        public int cap;
        public string countText;
        public string stockText;
        public string rowLine;
    }

    /// <summary>
    /// Engine-free copy + layout maths for the Inventory screen ("DUFFEL BAG", [I]). Pure BCL,
    /// namespace Underlord.UI, assembly UL.Gameplay (like the other *Format helpers, so EditMode
    /// tests reference it without UnityEngine and InventoryUI only renders what this computes).
    ///
    /// Layout tokens: SlotCount 8 hotbar slot cards (GridColumns 4 x GridRows 2), up to
    /// IngredientMaxVisible 10 mix-in rows.
    ///
    /// Copy: Title "DUFFEL BAG", Subtitle "What you carry", BottlesHeader "BOTTLES — HOTBAR",
    /// MixInsHeader "MIX-INS", EmptySlotLabel "Empty", EmptyBottlesLine "No bottles yet — the
    /// Hardware Store sells the base.", EmptyMixInsLine "No mix-ins yet.", Hint
    /// "[WASD] pick · [I/Esc] close".
    ///
    /// Quality badge: QualityLabel(120) = "Q120"; QualityTone: > 100 "green" (above standard),
    /// 100 "cream", < 100 "muted" (empty quality 0 -> "").
    /// </summary>
    public static class InventoryFormat
    {
        public const int SlotCount = 8;
        public const int GridColumns = 4;
        public const int GridRows = 2;
        public const int IngredientMaxVisible = 10;

        // ------------------------------------------------------------------ copy

        public const string Title = "DUFFEL BAG";
        public const string Subtitle = "What you carry";
        public const string BottlesHeader = "BOTTLES — HOTBAR";
        public const string MixInsHeader = "MIX-INS";
        public const string CloseLabel = "Close";
        public const string Hint = "[WASD] pick · [I/Esc] close";
        public const string EmptySlotLabel = "Empty";
        public const string EmptyBottlesLine = "No bottles yet — the Hardware Store sells the base.";
        public const string EmptyMixInsLine = "No mix-ins yet.";
        public const string PlainLabel = "Plain";
        public const string MixInsNoneLine = "Mix-ins: none (plain bottle)";
        public const string EmptyDetailName = "Nothing selected";
        public const string EmptyDetailMeta = "Pick a bottle slot to inspect it.";
        public const string EmptySlotDetailName = "Empty slot";
        public const string EmptySlotDetailMeta = "No bottle in this hotbar slot.";
        public const string DetailHint = "Click a bottle card, or move with WASD.";
        public const string QualityPrefix = "Q";
        public const string CountPrefix = "×";
        public const string MorePrefix = "+";

        private const string Sep = " · ";

        // ------------------------------------------------------------------ helpers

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

        // ------------------------------------------------------------------ quality / tier / glyph

        /// <summary>"Q120" / "Q100" / "Q80" (percent clamped to at least 0).</summary>
        public static string QualityLabel(int qualityPercent)
        {
            return QualityPrefix + I(qualityPercent < 0 ? 0 : qualityPercent);
        }

        /// <summary>
        /// Badge tone for a quality percent: "green" above standard (&gt; 100), "cream" at 100,
        /// "muted" below 100; "" when no quality is recorded (&lt;= 0).
        /// </summary>
        public static string QualityTone(int qualityPercent)
        {
            if (qualityPercent <= 0) return "";
            if (qualityPercent > 100) return "green";
            if (qualityPercent == 100) return "cream";
            return "muted";
        }

        /// <summary>Packaging tier display name: "Loose" / "Baggie" / "Jar" / "Brick" (unknown / empty -> "Loose").</summary>
        public static string TierLabel(string packageTier)
        {
            switch (Clean(packageTier).ToLowerInvariant())
            {
                case "baggie": return "Baggie";
                case "jar": return "Jar";
                case "brick": return "Brick";
                default: return "Loose";
            }
        }

        /// <summary>2-3 letter fallback glyph from a name/item id ("Soda" -> "SOD"; "" -> "—").</summary>
        public static string GlyphFor(string text)
        {
            string s = Clean(text);
            if (s.Length == 0) return "—";
            int n = s.Length < 3 ? s.Length : 3;
            return s.Substring(0, n).ToUpperInvariant();
        }

        /// <summary>Keycap digit of a slot: 1..8 ("1".."8"; "" out of range).</summary>
        public static string Keycap(int slot)
        {
            if (slot < 0 || slot >= SlotCount) return "";
            return I(slot + 1);
        }

        // ------------------------------------------------------------------ bottle rows

        /// <summary>"Plain" when the recipe has no ingredients, else "1 mix-in" / "N mix-ins".</summary>
        public static string MixInSummary(IList<string> ingredientNames)
        {
            int n = 0;
            if (ingredientNames != null)
            {
                for (int i = 0; i < ingredientNames.Count; i++)
                {
                    if (!string.IsNullOrEmpty(Clean(ingredientNames[i]))) n++;
                }
            }
            if (n <= 0) return PlainLabel;
            return n == 1 ? "1 mix-in" : I(n) + " mix-ins";
        }

        /// <summary>
        /// Filled hotbar slot row for one real carried bottle stack. The name falls back to the
        /// product id (then "Bottle"); quality/tier/summary labels are derived; metaLine is
        /// "×N · Plain" / "×N · 2 mix-ins".
        /// </summary>
        public static InventoryBottleRow MakeBottleRow(int slot, string productId, string name, int qualityPercent, string tier, IList<string> ingredientNames, int count, bool selected)
        {
            InventoryBottleRow r = new InventoryBottleRow();
            r.slot = slot < 0 ? 0 : (slot >= SlotCount ? SlotCount - 1 : slot);
            r.isEmpty = false;
            string id = Clean(productId);
            string nm = Clean(name);
            if (nm.Length == 0) nm = id.Length > 0 ? id : "Bottle";
            r.productId = id;
            r.iconId = id;
            r.name = nm;
            r.glyph = GlyphFor(nm);
            r.qualityPercent = qualityPercent < 0 ? 0 : qualityPercent;
            r.qualityLabel = r.qualityPercent > 0 ? QualityLabel(r.qualityPercent) : "";
            r.qualityTone = QualityTone(r.qualityPercent);
            r.tierLabel = TierLabel(tier);
            r.ingredientCount = 0;
            if (ingredientNames != null)
            {
                for (int i = 0; i < ingredientNames.Count; i++)
                {
                    if (!string.IsNullOrEmpty(Clean(ingredientNames[i]))) r.ingredientCount++;
                }
            }
            r.mixInSummary = MixInSummary(ingredientNames);
            r.count = count < 0 ? 0 : count;
            r.countText = r.count > 0 ? CountPrefix + I(r.count) : "";
            r.metaLine = r.countText.Length > 0 ? r.countText + Sep + r.mixInSummary : r.mixInSummary;
            r.isSelected = selected;
            return r;
        }

        /// <summary>Empty (dimmed) hotbar slot row: name "Empty", no icon/quality/count/meta.</summary>
        public static InventoryBottleRow EmptyBottleRow(int slot, bool selected)
        {
            InventoryBottleRow r = new InventoryBottleRow();
            r.slot = slot < 0 ? 0 : (slot >= SlotCount ? SlotCount - 1 : slot);
            r.isEmpty = true;
            r.productId = "";
            r.iconId = "";
            r.name = EmptySlotLabel;
            r.glyph = "";
            r.qualityLabel = "";
            r.qualityTone = "";
            r.tierLabel = "";
            r.mixInSummary = "";
            r.countText = "";
            r.metaLine = "";
            r.qualityPercent = 0;
            r.count = 0;
            r.ingredientCount = 0;
            r.isSelected = selected;
            return r;
        }

        // ------------------------------------------------------------------ ingredient rows

        /// <summary>One carried mix-in row: countText "×6"; stockText "6 / 20" (cap &gt; 0) or "×6"; rowLine "Energy Drink ×6 / 20".</summary>
        public static InventoryIngredientRow MakeIngredientRow(string id, string name, int count, int cap)
        {
            InventoryIngredientRow r = new InventoryIngredientRow();
            string iid = Clean(id);
            string nm = Clean(name);
            if (nm.Length == 0) nm = iid.Length > 0 ? iid : "Mix-in";
            r.id = iid;
            r.iconId = iid;
            r.name = nm;
            r.glyph = GlyphFor(nm);
            r.count = count < 0 ? 0 : count;
            r.cap = cap < 0 ? 0 : cap;
            r.countText = CountPrefix + I(r.count);
            r.stockText = r.cap > 0 ? I(r.count) + " / " + I(r.cap) : r.countText;
            r.rowLine = r.cap > 0 ? r.name + " " + r.countText + " / " + I(r.cap) : r.name + " " + r.countText;
            return r;
        }

        /// <summary>"+N more" row for hidden mix-ins ("+3 more").</summary>
        public static string IngredientMoreLine(int hidden)
        {
            return MorePrefix + I(hidden < 0 ? 0 : hidden) + " more";
        }

        /// <summary>
        /// Carried bottle stacks that do not fit on the SlotCount (8) hotbar cards (0 when they
        /// all fit). Slot-less configs (BalanceConfig.hotbarSlots &lt;= 0: playerBottleCap applies,
        /// so more than 8 distinct stacks can be carried) would otherwise hide real carried
        /// stacks — InventoryUI shows the overflow so no bought bottle is invisible.
        /// </summary>
        public static int HiddenBottles(int stackCount, int visibleSlots = SlotCount)
        {
            if (visibleSlots <= 0 || stackCount <= visibleSlots) return 0;
            return stackCount - visibleSlots;
        }

        /// <summary>Overflow line under the bottle grid: "+N more bottles" ("+1 more bottle").</summary>
        public static string ExtraBottlesLine(int hidden)
        {
            int n = hidden < 0 ? 0 : hidden;
            return MorePrefix + I(n) + (n == 1 ? " more bottle" : " more bottles");
        }

        /// <summary>Mix-ins hidden behind "+N more" when only `maxVisible` rows fit (0 when everything fits).</summary>
        public static int IngredientHidden(int count, int maxVisible)
        {
            if (maxVisible <= 0 || count <= maxVisible) return 0;
            return count - (maxVisible - 1);
        }

        // ------------------------------------------------------------------ header lines

        /// <summary>"2 / 8 hotbar slots · 6 bottles · 12 mix-ins" (singular "1 bottle").</summary>
        public static string CapacityLine(int slotsUsed, int slotCount, int bottleCount, int ingredientCount)
        {
            int used = slotsUsed < 0 ? 0 : slotsUsed;
            int slots = slotCount < 0 ? 0 : slotCount;
            int bottles = bottleCount < 0 ? 0 : bottleCount;
            int mixIns = ingredientCount < 0 ? 0 : ingredientCount;
            return I(used) + " / " + I(slots) + " hotbar slots" + Sep + I(bottles) + (bottles == 1 ? " bottle" : " bottles")
                + Sep + I(mixIns) + " mix-ins";
        }

        /// <summary>"Clean $1,240 · Dirty $40" (negatives clamp to 0).</summary>
        public static string WalletLine(int cleanCash, int dirtyCash)
        {
            return "Clean " + Money(cleanCash < 0 ? 0 : cleanCash) + Sep + "Dirty " + Money(dirtyCash < 0 ? 0 : dirtyCash);
        }

        // ------------------------------------------------------------------ detail strip

        /// <summary>
        /// Detail meta line: "Loose · Q120 · Effect: Neon Glow · Worth $26". Empty parts are
        /// dropped (tier / quality / effect name / worth &lt;= 0); "" when nothing is known.
        /// </summary>
        public static string DetailMetaLine(string tierLabel, int qualityPercent, string effectName, int worth)
        {
            List<string> parts = new List<string>();
            string tier = Clean(tierLabel);
            if (tier.Length > 0) parts.Add(tier);
            if (qualityPercent > 0) parts.Add(QualityLabel(qualityPercent));
            string effect = Clean(effectName);
            if (effect.Length > 0) parts.Add("Effect: " + effect);
            if (worth > 0) parts.Add("Worth " + Money(worth));
            return string.Join(Sep, parts.ToArray());
        }

        /// <summary>
        /// Mix-in line: "Mix-ins: Energy Drink ×1 · Hot Sauce ×1" (each part already carries its
        /// count, e.g. "Energy Drink ×1"); MixInsNoneLine ("Mix-ins: none (plain bottle)") when empty.
        /// </summary>
        public static string DetailMixInsLine(IList<string> parts)
        {
            List<string> clean = new List<string>();
            if (parts != null)
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    string p = Clean(parts[i]);
                    if (p.Length > 0) clean.Add(p);
                }
            }
            if (clean.Count == 0) return MixInsNoneLine;
            return "Mix-ins: " + string.Join(Sep, clean.ToArray());
        }

        /// <summary>"In the bag: ×3" (count clamped to at least 0).</summary>
        public static string DetailCountLine(int count)
        {
            return "In the bag: " + CountPrefix + I(count < 0 ? 0 : count);
        }

        // ------------------------------------------------------------------ selection maths

        /// <summary>Selected slot after a 2D move on the 4 x 2 grid: dx moves ±1 (clamped 0..slotCount-1), dy moves ±GridColumns (clamped). Negative selected starts at slot 0 before moving.</summary>
        public static int MoveSlot(int selected, int dx, int dy, int slotCount = SlotCount)
        {
            if (slotCount <= 0) return -1;
            int max = slotCount - 1;
            int cur = selected < 0 ? 0 : (selected > max ? max : selected);
            int next = cur;
            if (dx != 0) next += dx;
            else if (dy != 0) next += dy * GridColumns;
            if (next < 0) next = 0;
            if (next > max) next = max;
            return next;
        }

        /// <summary>Clamps a selected slot to 0..slotCount-1; -1 when there is nothing to select (slotCount &lt;= 0) or selected was negative.</summary>
        public static int ClampSelection(int selected, int slotCount)
        {
            if (slotCount <= 0 || selected < 0) return -1;
            return selected >= slotCount ? slotCount - 1 : selected;
        }
    }
}
