using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>
    /// One hotbar cell of the Phase 1 HUD hotbar view-model (pure data; no UnityEngine types).
    /// Produced by <see cref="HotbarFormat.Slots(IList{BottleStock}, Func{string, string}, int, int, float)"/>
    /// / <see cref="HotbarFormat.Slots(GameManager)"/>: exactly SlotCount cells, one per carried
    /// BottleStock stack in PlayerProgress.bottles order (acquisition order), the remaining cells empty.
    ///
    /// Field map (renderer = HotbarHudUI):
    ///   Index           0-based cell index (0..7); the keycap shows Keycap(Index) = Index + 1
    ///   Empty           true = no stack in this cell (renderer dims the cell to EmptyAlpha, shows only the digit)
    ///   ProductId       BottleStock.productId ("" when empty)
    ///   IconId          stable icon-kit lookup key ("product_&lt;productId&gt;"; no icon kit on disk yet —
    ///                   the renderer falls back to the text Label)
    ///   Label           short product name, at most LabelMaxChars (10) characters ("" when empty)
    ///   PackTier        normalised PackageTiers value ("loose" | "baggie" | "jar" | "brick")
    ///   TierShort       "L" | "B" | "J" | "Br" (the tier glyph)
    ///   Count           pack units in the stack (BottleStock.count; 0 when empty)
    ///   CountText       "×5" (or "20/20" when the stack is at the per-slot limit; "" when empty)
    ///   Quality         BottleStock.qualityPercent (80 / 100 / 120 for shake; 0 when empty)
    ///   Fill01          quality bar fill 0..1 = clamp(Quality / maxQualityPercent)
    ///   TintKey         tier colour token (HotbarFormat.ColorOf(TintKey) = #RRGGBB; "" when empty)
    ///   QualityTintKey  quality bar colour token: "green" (>= 100 %) or "amber" (< 100 %); "" when empty
    /// </summary>
    public sealed class HotbarSlot
    {
        public int Index;
        public bool Empty = true;
        public string ProductId = "";
        public string IconId = "";
        public string Label = "";
        public string PackTier = "";
        public string TierShort = "";
        public int Count;
        public string CountText = "";
        public int Quality;
        public float Fill01;
        public string TintKey = "";
        public string QualityTintKey = "";

        /// <summary>True when both cells show the same stack (product, tier, count, quality) — used for the last-changed selection.</summary>
        public bool SameAs(HotbarSlot other)
        {
            if (other == null) return false;
            if (Empty != other.Empty) return false;
            if (Empty) return true;
            return string.Equals(ProductId ?? "", other.ProductId ?? "", StringComparison.Ordinal)
                && string.Equals(PackTier ?? "", other.PackTier ?? "", StringComparison.Ordinal)
                && Count == other.Count && Quality == other.Quality;
        }
    }

    /// <summary>
    /// One carried-ingredient chip of the HUD ingredient pouch view-model (pure data; no UnityEngine).
    /// Produced by <see cref="HotbarFormat.Pouch(IReadOnlyList{IngredientStock}, Func{string, string}, int)"/>.
    ///   IngredientId  IngredientStock.ingredientId (Core ingredient id)
    ///   IconId        icon-kit lookup key = IngredientId (IconSprites.Get(IngredientId) -> ui_icon_&lt;id&gt;.png)
    ///   Name          display name (catalog displayName, else Title(IngredientId))
    ///   Count         IngredientStock.count (&gt; 0)
    ///   CountText     "×N" (U+00D7 + invariant count)
    /// </summary>
    public sealed class PouchChip
    {
        public string IngredientId = "";
        public string IconId = "";
        public string Name = "";
        public int Count;
        public string CountText = "";
    }

    /// <summary>
    /// View-model of the HUD ingredient pouch strip (HUD_Pouch): the carried ingredient stacks in
    /// stack order, at most <see cref="HotbarFormat.PouchMaxChips"/> chips + the overflow count.
    ///   Chips       up to maxChips chips (stack order; null / non-positive / blank-id entries skipped)
    ///   Overflow    number of further distinct carried ingredients that did not fit (HUD_Pouch_More "+N")
    ///   TotalCount  sum of every carried stack count (chips + overflow)
    ///   Visible     true when there is at least one chip (the pouch is hidden otherwise)
    /// </summary>
    public sealed class PouchView
    {
        public List<PouchChip> Chips = new List<PouchChip>();
        public int Overflow;
        public int TotalCount;
        public bool Visible;
    }

    /// <summary>
    /// Phase 1 HUD hotbar — pure, engine-free view-model (namespace Underlord.UI, assembly UL.Gameplay;
    /// BCL only, no UnityEngine). One home for the hotbar / keycap copy and tokens so the runtime
    /// renderer (HotbarHudUI) stays a thin 64 px cell painter and Tools/HandsVerifier can test the
    /// whole view-model against the real Core (BottleStock / BottleStocks / GameManager).
    ///
    /// Input = the canonical carried record: PlayerProgress.bottles (List&lt;BottleStock&gt;: one stack per
    /// product + recipe + quality + package tier, count = pack units, Wave D 8 × 20 hotbar) +
    /// BalanceConfig.hotbarSlots (default 8; &lt;= 0 = legacy slot-less mode -> display 8) +
    /// BalanceConfig.itemStackLimit (default 20) + BalanceConfig.shakeQualityHigh (1.2 -> 120 %).
    /// Never mutates the list, null-safe everywhere.
    ///
    /// Copy / tokens (hexes mirror UiKit palette section 18):
    ///   "cream"  #F5F1E6  "amber" #FFD27A  "muted" #BEC8D8  "red"  #FF9A8C  "green" #9AD6A0
    ///   "ink"    #0F0D0C  "line"  #3A322C  "panel" #1C1815  "deep" #14110F  "bg"    #0F0D0C
    /// tokens: SelectedSlotColor = "amber" (#FFD27A amber outline on the selected / last-changed slot),
    ///   SlotColor = "deep" (#14110F cell well), PanelColor = "panel" (#1C1815 α0.92 panel),
    ///   OutlineColor = "line" (#3A322C subtle outline), KeycapBackColor = "line" (#3A322C 18 px keycap
    ///   pill), KeycapTextColor = "cream", LabelColor = "cream", CountColor = "amber" (#FFD27A count),
    ///   KeycapBadgeColor = "amber" (#FFD27A 34 px prompt keycap badge), KeycapBadgeTextColor = "ink"
    ///   (#0F0D0C bold key), BarTrackColor = "bg", QualityGreenColor = "green" (#9AD6A0), QualityAmberColor
    ///   = "amber" (#FFD27A), CapacityColor = "muted", EmptyAlpha = 0.35 (dim alpha of an empty cell).
    ///
    ///   Title("bourbon")            -> "Bourbon"      (product-id fallback title: '_' / '-' -> space, first letter up)
    ///   ShortLabel("House Chips")  -> "House Chi…"   (flattened, clipped with "…" to 10 characters)
    ///   TierShort("jar")            -> "J"             ("L" / "B" / "J" / "Br")
    ///   TierColorKey("jar")         -> "amber"         (loose cream · baggie green · jar amber · brick red)
    ///   CountText(5, 20)            -> "×5"            (full stack: CountText(20, 20) -> "20/20"; 0 -> "")
    ///   Fill01(80, 120)             -> 0.6666667       (100 -> 0.8333, 120 -> 1; clamped 0..1)
    ///   CapacityLine(5, 8)          -> "5 / 8 slots"
    ///   Keycap(0)                   -> "1"             (Keycap(7) -> "8")
    ///   PromptWithKeycap("Talk to Darla", "E") -> "[E] Talk to Darla"
    /// </summary>
    public static class HotbarFormat
    {
        // ------------------------------------------------------------------ constants

        /// <summary>Display cells of the hotbar (the 8-slot bottom strip).</summary>
        public const int MaxSlots = 8;
        public const int MinSlots = 1;
        /// <summary>Slot count when the config has none (or hotbarSlots &lt;= 0, legacy slot-less mode).</summary>
        public const int DefaultSlots = 8;
        /// <summary>Max characters of the product label inside a 64 px cell.</summary>
        public const int LabelMaxChars = 10;
        /// <summary>Width of the thin quality bar under a cell (px); the fill is Fill01 × QualityBarWidth.</summary>
        public const float QualityBarWidth = 48f;
        /// <summary>Quality percent that fills the bar to 1.0 when no config value is passed (1.2 shake quality).</summary>
        public const float MaxQualityPercent = 120f;
        /// <summary>Alpha of an empty cell (only the keycap digit is shown, dimmed).</summary>
        public const float EmptyAlpha = 0.35f;

        public const string Ellipsis = "\u2026";
        public const string Multiply = "\u00D7";      // × (count prefix: "×5")
        public const string CapacitySuffix = " slots";
        public const string IconPrefix = "product_";

        // ingredient pouch strip (HUD_Pouch, above the hotbar panel)
        /// <summary>Max ingredient chips drawn in the pouch strip; further distinct ingredients collapse into "+N".</summary>
        public const int PouchMaxChips = 6;
        /// <summary>Left caption of the pouch strip.</summary>
        public const string PouchCaption = "MIX-INS";
        /// <summary>Height of the pouch strip (px).</summary>
        public const float PouchHeight = 34f;
        /// <summary>Vertical gap between the top of the hotbar root and the pouch strip (px): pouch y = RootHeight + PouchGap.</summary>
        public const float PouchGap = 6f;
        /// <summary>Prefix of the overflow read-out ("+N").</summary>
        public const string PouchMorePrefix = "+";

        // colour tokens (mirror UiKit hexes; BCL strings so UL.Gameplay does not depend on UL.UI)
        public const string ColorCream = "cream";
        public const string ColorAmber = "amber";
        public const string ColorMuted = "muted";
        public const string ColorRed = "red";
        public const string ColorGreen = "green";
        public const string ColorInk = "ink";
        public const string ColorLine = "line";
        public const string ColorPanel = "panel";
        public const string ColorDeep = "deep";
        public const string ColorBg = "bg";

        // role tokens (hud-spec Phase 1 hotbar / keycap look)
        public const string SelectedSlotColor = ColorAmber;     // #FFD27A selected / last-changed slot outline
        public const string SlotColor = ColorDeep;              // #14110F cell well
        public const string PanelColor = ColorPanel;            // #1C1815 α0.92 hotbar panel
        public const string OutlineColor = ColorLine;           // #3A322C subtle outline
        public const string KeycapBackColor = ColorLine;        // #3A322C 18×18 keycap pill
        public const string KeycapTextColor = ColorCream;       // #F5F1E6 keycap digit
        public const string LabelColor = ColorCream;            // #F5F1E6 product label
        public const string CountColor = ColorAmber;            // #FFD27A count (non-empty)
        public const string TierGlyphLoose = ColorCream;
        public const string TierGlyphBaggie = ColorGreen;
        public const string TierGlyphJar = ColorAmber;
        public const string TierGlyphBrick = ColorRed;
        public const string KeycapBadgeColor = ColorAmber;      // #FFD27A 34×34 prompt keycap badge
        public const string KeycapBadgeTextColor = ColorInk;    // #0F0D0C bold key glyph on amber
        public const string QualityGreenColor = ColorGreen;     // #9AD6A0 bar fill (quality >= 100 %)
        public const string QualityAmberColor = ColorAmber;     // #FFD27A bar fill (quality < 100 %)
        public const string BarTrackColor = ColorBg;            // #0F0D0C bar track
        public const string CapacityColor = ColorMuted;         // #BEC8D8 "5 / 8 slots" caption

        // ------------------------------------------------------------------ tokens -> hex

        /// <summary>Hex (#RRGGBB) for a colour token: cream #F5F1E6 · amber #FFD27A · muted #BEC8D8 · red #FF9A8C · green #9AD6A0 · ink #0F0D0C · line #3A322C · panel #1C1815 · deep #14110F · bg #0F0D0C. Unknown / null -> "".</summary>
        public static string ColorOf(string token)
        {
            switch (token)
            {
                case ColorCream: return "#F5F1E6";
                case ColorAmber: return "#FFD27A";
                case ColorMuted: return "#BEC8D8";
                case ColorRed: return "#FF9A8C";
                case ColorGreen: return "#9AD6A0";
                case ColorInk: return "#0F0D0C";
                case ColorLine: return "#3A322C";
                case ColorPanel: return "#1C1815";
                case ColorDeep: return "#14110F";
                case ColorBg: return "#0F0D0C";
                default: return "";
            }
        }

        // ------------------------------------------------------------------ slot count / capacity

        /// <summary>Display cells for a configured BalanceConfig.hotbarSlots: &lt;= 0 (legacy slot-less mode) -> 8, else clamped 1..8.</summary>
        public static int SlotCount(int hotbarSlots)
        {
            if (hotbarSlots <= 0) return DefaultSlots;
            if (hotbarSlots < MinSlots) return MinSlots;
            if (hotbarSlots > MaxSlots) return MaxSlots;
            return hotbarSlots;
        }

        /// <summary>Number of occupied stacks in the carried list (null / non-positive / null entries ignored). Never mutates.</summary>
        public static int SlotsUsed(IList<BottleStock> bottles)
        {
            if (bottles == null) return 0;
            int n = 0;
            for (int i = 0; i < bottles.Count; i++)
            {
                BottleStock s = bottles[i];
                if (s != null && s.count > 0) n++;
            }
            return n;
        }

        /// <summary>"5 / 8 slots" (used / total; negatives clamp to 0).</summary>
        public static string CapacityLine(int slotsUsed, int slotsTotal)
        {
            int used = slotsUsed < 0 ? 0 : slotsUsed;
            int total = slotsTotal < 0 ? 0 : slotsTotal;
            return used.ToString(CultureInfo.InvariantCulture) + " / " + total.ToString(CultureInfo.InvariantCulture) + CapacitySuffix;
        }

        // ------------------------------------------------------------------ keycaps / prompt

        /// <summary>Keycap digit for a 0-based slot index: 0 -> "1" … 7 -> "8" (clamped to 1..8).</summary>
        public static string Keycap(int index)
        {
            int i = index < 0 ? 0 : (index > MaxSlots - 1 ? MaxSlots - 1 : index);
            return (i + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Prompt line with the keycap badge: PromptWithKeycap("Talk to Darla", "E") -> "[E] Talk to Darla".
        /// Blank / whitespace prompt -> "" (no prompt). Blank key -> the trimmed prompt. A key that is
        /// already bracketed ("[E]") is not bracketed twice. Same rule as HudFormat.Prompt(key, prompt).
        /// </summary>
        public static string PromptWithKeycap(string prompt, string key = "E")
        {
            if (string.IsNullOrWhiteSpace(prompt)) return "";
            string text = prompt.Trim();
            if (string.IsNullOrEmpty(key)) return text;
            string k = key.Trim();
            if (k.Length == 0) return text;
            if (k.Length >= 2 && k[0] == '[' && k[k.Length - 1] == ']') return k + " " + text;
            return "[" + k + "] " + text;
        }

        /// <summary>Prompt text without the keycap prefix (what HUD_Prompt_Text shows while the keycap badge carries the key): trimmed prompt, "" when blank.</summary>
        public static string PromptWithoutKeycap(string prompt)
        {
            if (string.IsNullOrWhiteSpace(prompt)) return "";
            return prompt.Trim();
        }

        // ------------------------------------------------------------------ labels / titles / tiers

        /// <summary>Product-id fallback title: "bourbon" -> "Bourbon", "legend_green" -> "Legend green" ('_' / '-' become spaces, first letter upper-case). Null / blank -> "".</summary>
        public static string Title(string productId)
        {
            if (string.IsNullOrEmpty(productId)) return "";
            StringBuilder sb = new StringBuilder(productId.Length);
            bool pendingSpace = false;
            for (int i = 0; i < productId.Length; i++)
            {
                char c = productId[i];
                if (c == '_' || c == '-' || c == ' ' || c == '\t' || c == '\r' || c == '\n')
                {
                    if (sb.Length > 0) pendingSpace = true;
                    continue;
                }
                if (pendingSpace) { sb.Append(' '); pendingSpace = false; }
                sb.Append(c);
            }
            if (sb.Length == 0) return "";
            string s = sb.ToString();
            if (char.IsLower(s[0])) s = char.ToUpperInvariant(s[0]) + s.Substring(1);
            return s;
        }

        /// <summary>
        /// Short cell label: whitespace flattened, then trimmed to at most <paramref name="maxChars"/>
        /// (default 10) characters — longer text is cut to maxChars - 1 (trailing space trimmed) plus "…".
        /// null / blank / maxChars &lt;= 0 -> ""; maxChars == 1 on longer text -> "…".
        /// </summary>
        public static string ShortLabel(string text, int maxChars = LabelMaxChars)
        {
            if (text == null || maxChars <= 0) return "";
            StringBuilder sb = new StringBuilder(text.Length);
            bool pendingSpace = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r' || c == '\n' || c == '\t' || c == ' ')
                {
                    if (sb.Length > 0) pendingSpace = true;
                    continue;
                }
                if (pendingSpace) { sb.Append(' '); pendingSpace = false; }
                sb.Append(c);
            }
            string flat = sb.ToString();
            if (flat.Length <= maxChars) return flat;
            if (maxChars == 1) return Ellipsis;
            return flat.Substring(0, maxChars - 1).TrimEnd() + Ellipsis;
        }

        /// <summary>Normalised package tier: "loose" | "baggie" | "jar" | "brick" (null / empty / unknown -> "loose").</summary>
        public static string NormaliseTier(string packageTier)
        {
            if (string.IsNullOrEmpty(packageTier) || !PackageTiers.IsKnown(packageTier)) return PackageTiers.Loose;
            return packageTier;
        }

        /// <summary>Tier glyph: loose -> "L", baggie -> "B", jar -> "J", brick -> "Br" (unknown -> "L").</summary>
        public static string TierShort(string packageTier)
        {
            switch (NormaliseTier(packageTier))
            {
                case PackageTiers.Baggie: return "B";
                case PackageTiers.Jar: return "J";
                case PackageTiers.Brick: return "Br";
                default: return "L";
            }
        }

        /// <summary>Tier colour token: loose -> "cream" (#F5F1E6), baggie -> "green" (#9AD6A0), jar -> "amber" (#FFD27A), brick -> "red" (#FF9A8C); unknown -> "cream".</summary>
        public static string TierColorKey(string packageTier)
        {
            switch (NormaliseTier(packageTier))
            {
                case PackageTiers.Baggie: return ColorGreen;
                case PackageTiers.Jar: return ColorAmber;
                case PackageTiers.Brick: return ColorRed;
                default: return ColorCream;
            }
        }

        // ------------------------------------------------------------------ count / quality

        /// <summary>
        /// Count text for a stack of <paramref name="count"/> pack units: count &lt;= 0 -> "";
        /// stack at the per-slot limit (itemStackLimit &gt; 0 and count &gt;= itemStackLimit) -> "20/20";
        /// otherwise "×5" (U+00D7, invariant digits).
        /// </summary>
        public static string CountText(int count, int itemStackLimit = ItemStacks.DefaultStackLimit)
        {
            if (count <= 0) return "";
            if (itemStackLimit > 0 && count >= itemStackLimit)
            {
                return count.ToString(CultureInfo.InvariantCulture) + "/" + itemStackLimit.ToString(CultureInfo.InvariantCulture);
            }
            return Multiply + count.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Quality bar fill 0..1 for a quality percent: clamp01(qualityPercent / maxQualityPercent); max &lt;= 0 / NaN -> MaxQualityPercent (120).</summary>
        public static float Fill01(int qualityPercent, float maxQualityPercent = MaxQualityPercent)
        {
            float max = maxQualityPercent;
            if (float.IsNaN(max) || max <= 0f) max = MaxQualityPercent;
            if (qualityPercent <= 0) return 0f;
            float f = qualityPercent / max;
            return f > 1f ? 1f : f;
        }

        /// <summary>Quality bar colour token: "green" (#9AD6A0) at 100 % or better, "amber" (#FFD27A) below.</summary>
        public static string QualityColorKey(int qualityPercent)
        {
            return qualityPercent >= 100 ? ColorGreen : ColorAmber;
        }

        /// <summary>Icon-kit lookup key for a product: "product_&lt;productId&gt;" ("" for a blank id). No icon kit is on disk yet; the renderer draws the text Label instead.</summary>
        public static string IconId(string productId)
        {
            if (string.IsNullOrEmpty(productId)) return "";
            return IconPrefix + productId;
        }

        // ------------------------------------------------------------------ the slot view-model

        /// <summary>
        /// Builds exactly <see cref="SlotCount"/>(hotbarSlots) slots (config default 8; clamped 1..8)
        /// from the carried bottle stacks: stacks with count &gt; 0 fill cells 0.. in list order (null /
        /// non-positive entries skipped), the rest are empty cells (Index, Empty = true, all text "").
        /// <paramref name="productNameOf"/> resolves the display name for a product id (catalog lookup;
        /// null / blank result falls back to <see cref="Title"/>). Never mutates the list. Null bottles ->
        /// all cells empty.
        /// </summary>
        public static List<HotbarSlot> Slots(IList<BottleStock> bottles, Func<string, string> productNameOf = null,
            int hotbarSlots = DefaultSlots, int itemStackLimit = ItemStacks.DefaultStackLimit, float maxQualityPercent = MaxQualityPercent)
        {
            int cells = SlotCount(hotbarSlots);
            List<HotbarSlot> result = new List<HotbarSlot>(cells);
            int cursor = 0;
            for (int i = 0; i < cells; i++)
            {
                HotbarSlot slot = new HotbarSlot();
                slot.Index = i;
                BottleStock stack = NextStack(bottles, ref cursor);
                if (stack == null)
                {
                    slot.Empty = true;
                    result.Add(slot);
                    continue;
                }
                string productId = stack.productId ?? "";
                string resolved = productNameOf != null ? productNameOf(productId) : null;
                string name = !string.IsNullOrEmpty(resolved) ? resolved : Title(productId);
                string tier = NormaliseTier(stack.packageTier);
                slot.Empty = false;
                slot.ProductId = productId;
                slot.IconId = IconId(productId);
                slot.Label = ShortLabel(name);
                slot.PackTier = tier;
                slot.TierShort = TierShort(tier);
                slot.Count = stack.count;
                slot.CountText = CountText(stack.count, itemStackLimit);
                slot.Quality = stack.qualityPercent;
                slot.Fill01 = Fill01(stack.qualityPercent, maxQualityPercent);
                slot.TintKey = TierColorKey(tier);
                slot.QualityTintKey = QualityColorKey(stack.qualityPercent);
                result.Add(slot);
            }
            return result;
        }

        private static BottleStock NextStack(IList<BottleStock> bottles, ref int cursor)
        {
            if (bottles == null) return null;
            while (cursor < bottles.Count)
            {
                BottleStock s = bottles[cursor];
                cursor++;
                if (s != null && s.count > 0) return s;
            }
            return null;
        }

        // ------------------------------------------------------------------ whole-game view-model (real Core)

        /// <summary>True when the hotbar should be shown: a GameManager with a state and a player exists (false on the title screen / before NewGame).</summary>
        public static bool IsVisible(GameManager gm)
        {
            return gm != null && gm.State != null && gm.State.player != null;
        }

        /// <summary>
        /// Slots for the current game: GameManager.State.player.bottles mapped with the catalog's
        /// product display names, BalanceConfig.hotbarSlots (display count), itemStackLimit (count
        /// text) and shakeQualityHigh × 100 (quality bar full scale). Null gm / no state / no player -> null
        /// (the hotbar collapses; see IsVisible).
        /// </summary>
        public static List<HotbarSlot> Slots(GameManager gm)
        {
            if (!IsVisible(gm)) return null;
            BalanceConfig cfg = gm.Config;
            int hotbarSlots = cfg != null ? cfg.hotbarSlots : DefaultSlots;
            int stackLimit = cfg != null && cfg.itemStackLimit > 0 ? cfg.itemStackLimit : ItemStacks.DefaultStackLimit;
            float maxQuality = cfg != null && cfg.shakeQualityHigh > 0f ? cfg.shakeQualityHigh * 100f : MaxQualityPercent;
            WorldCatalog catalog = gm.Catalog;
            Func<string, string> nameOf = null;
            if (catalog != null)
            {
                nameOf = delegate(string id)
                {
                    ProductData p = catalog.FindProduct(id);
                    return p != null ? p.displayName : null;
                };
            }
            return Slots(gm.State.player.bottles, nameOf, hotbarSlots, stackLimit, maxQuality);
        }

        /// <summary>Capacity caption for the current game ("5 / 8 slots"); a null game -> "0 / 8 slots".</summary>
        public static string CapacityLine(GameManager gm)
        {
            if (!IsVisible(gm)) return CapacityLine(0, DefaultSlots);
            IList<BottleStock> bottles = gm.State.player.bottles;
            int total = SlotCount(gm.Config != null ? gm.Config.hotbarSlots : DefaultSlots);
            return CapacityLine(SlotsUsed(bottles), total);
        }

        /// <summary>
        /// Selection rule for the amber "selected / last-changed" outline: the first cell whose stack
        /// changed between <paramref name="previous"/> and <paramref name="current"/> (product, tier,
        /// count or quality), else keep <paramref name="previousSelected"/> when that cell is still
        /// filled, else the first filled cell, else the clamped previous index (0 when nothing is valid).
        /// Pure; never throws.
        /// </summary>
        public static int NextSelected(IList<HotbarSlot> previous, IList<HotbarSlot> current, int previousSelected)
        {
            if (current == null || current.Count == 0) return 0;
            int count = current.Count;
            int sel = previousSelected < 0 ? 0 : (previousSelected >= count ? count - 1 : previousSelected);
            if (previous != null && previous.Count == count)
            {
                for (int i = 0; i < count; i++)
                {
                    HotbarSlot p = previous[i];
                    HotbarSlot c = current[i];
                    if (p == null || c == null || !c.SameAs(p)) return i;
                }
            }
            if (!current[sel].Empty) return sel;
            for (int i = 0; i < count; i++)
            {
                if (!current[i].Empty) return i;
            }
            return sel;
        }

        // ------------------------------------------------------------------ ingredient pouch (HUD_Pouch)

        /// <summary>Pouch chip count text: "×N" (U+00D7 + invariant count); count &lt;= 0 -> "".</summary>
        public static string PouchCountText(int count)
        {
            if (count <= 0) return "";
            return Multiply + count.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Overflow read-out for the pouch strip: "+N" when overflow &gt; 0, else "".</summary>
        public static string PouchMoreText(int overflow)
        {
            if (overflow <= 0) return "";
            return PouchMorePrefix + overflow.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Ingredient pouch view-model over the carried ingredient stacks (PlayerProgress.ingredients /
        /// GameManager.Ingredients, acquisition order). Null entries, count &lt;= 0 and blank ids are
        /// skipped; order is kept. The first <paramref name="maxChips"/> (default 6; negative -> 0)
        /// valid stacks become chips { IngredientId, IconId = ingredientId, Name = nameOf(id) or
        /// Title(id) when null/blank, Count, CountText = "×N" }; the rest count toward Overflow;
        /// TotalCount sums every valid stack. Visible = at least one chip. Null stocks -> empty view
        /// (Visible false). Never mutates the list; never throws.
        /// </summary>
        public static PouchView Pouch(IReadOnlyList<IngredientStock> stocks, Func<string, string> nameOf = null, int maxChips = PouchMaxChips)
        {
            PouchView view = new PouchView();
            if (stocks == null) return view;
            int max = maxChips < 0 ? 0 : maxChips;
            long total = 0;
            for (int i = 0; i < stocks.Count; i++)
            {
                IngredientStock s = stocks[i];
                if (s == null || s.count <= 0) continue;
                string id = s.ingredientId;
                if (string.IsNullOrWhiteSpace(id)) continue;
                total += s.count;
                if (view.Chips.Count >= max) { view.Overflow++; continue; }
                string resolved = nameOf != null ? nameOf(id) : null;
                string name = !string.IsNullOrWhiteSpace(resolved) ? resolved.Trim() : Title(id);
                PouchChip chip = new PouchChip();
                chip.IngredientId = id;
                chip.IconId = id;
                chip.Name = name;
                chip.Count = s.count;
                chip.CountText = PouchCountText(s.count);
                view.Chips.Add(chip);
            }
            view.TotalCount = total > int.MaxValue ? int.MaxValue : (int)total;
            view.Visible = view.Chips.Count > 0;
            return view;
        }

        /// <summary>
        /// Pouch for the current game: GameManager.Ingredients mapped with the catalog's ingredient
        /// displayName (Catalog.FindIngredient(id).displayName; null/blank -> Title(id)), max 6 chips.
        /// Null gm / no state / no player -> empty view (Visible false). Null-safe.
        /// </summary>
        public static PouchView Pouch(GameManager gm, int maxChips = PouchMaxChips)
        {
            if (!IsVisible(gm)) return new PouchView();
            IReadOnlyList<IngredientStock> stocks = gm.Ingredients;
            WorldCatalog catalog = gm.Catalog;
            Func<string, string> nameOf = null;
            if (catalog != null)
            {
                nameOf = delegate(string id)
                {
                    IngredientData d = catalog.FindIngredient(id);
                    return d != null ? d.displayName : null;
                };
            }
            return Pouch(stocks, nameOf, maxChips);
        }

        // ------------------------------------------------------------------ keycap badge geometry (prompt pill)

        /// <summary>
        /// X (in the prompt pill's anchor space, pivot = badge centre) for the keycap badge placed 8 px
        /// to the LEFT of a prompt pill: promptAnchoredX - promptPivotX × promptWidth - gap - badgeSize / 2.
        /// HUD_Prompt (720 wide, pivot x 0.5, anchored x 0) -> -385.0 (badge spans -402..-368).
        /// </summary>
        public static float KeycapAnchorX(float promptAnchoredX, float promptWidth, float promptPivotX, float badgeSize = 34f, float gap = 8f)
        {
            return promptAnchoredX - promptPivotX * promptWidth - gap - badgeSize * 0.5f;
        }

        /// <summary>
        /// Y (prompt pill's anchor space, badge centre) for the keycap badge centred on the pill's
        /// vertical middle: promptAnchoredY + (0.5 - promptPivotY) × promptHeight.
        /// HUD_Prompt (68 high, pivot y 0, anchored y 48) -> 82.0 (badge spans 65..99, pill 48..116).
        /// </summary>
        public static float KeycapAnchorY(float promptAnchoredY, float promptHeight, float promptPivotY)
        {
            return promptAnchoredY + (0.5f - promptPivotY) * promptHeight;
        }
    }
}
