using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Underlord.UI
{
    /// <summary>Which half of the storage screen a slot belongs to.</summary>
    public enum ContainerSlotPanel
    {
        Hotbar = 0,
        Container = 1
    }

    /// <summary>Logical key actions of the storage screen (ContainerScreenFormat.KeyAction maps key names to these).</summary>
    public enum ContainerScreenKey
    {
        None = 0,
        Up = 1,
        Down = 2,
        Left = 3,
        Right = 4,
        SwapPanel = 5,
        QuickMove = 6,
        Split = 7,
        Close = 8
    }

    /// <summary>Plain description of one occupied stack, filled by the controller from Core (BottleStock / ItemStack).</summary>
    public sealed class ContainerSlotInput
    {
        /// <summary>Item key (product id); "" = empty.</summary>
        public string itemId = "";
        /// <summary>Display name (product display name from the catalog, else the item id).</summary>
        public string displayName = "";
        /// <summary>PackageTiers value: loose / baggie / jar / brick.</summary>
        public string packageTier = "loose";
        /// <summary>Quality in whole percent (100 = Q100 / 100 %).</summary>
        public int qualityPercent = 100;
        /// <summary>Pack units in the stack (>= 1; 0 = empty).</summary>
        public int count = 0;
        /// <summary>Resolved effect id carried by the stack ("" = none).</summary>
        public string effectId = "";
        /// <summary>Number of ingredients in the mix recipe (0 = plain).</summary>
        public int ingredientCount = 0;

        public bool IsEmpty
        {
            get { return count <= 0 || string.IsNullOrEmpty(itemId); }
        }
    }

    /// <summary>One rendered slot cell (8 hotbar slots left, container slots right).</summary>
    public sealed class ContainerSlotView
    {
        public int index;
        public bool empty = true;
        /// <summary>True for a hotbar slot beyond the configured hotbarSlots (shows "Locked", refuse actions).</summary>
        public bool locked = false;
        public string itemId = "";
        /// <summary>Product id for a future ui_icon_&lt;id&gt; sprite lookup ("" when empty).</summary>
        public string iconId = "";
        /// <summary>2-4 letter text glyph fallback when no icon sprite exists ("" when empty).</summary>
        public string glyph = "";
        public string title = "Empty";
        /// <summary>"Loose · Q100 · ×6" ("" when empty / locked).</summary>
        public string subtitle = "";
        /// <summary>"×6" ("" when empty / locked).</summary>
        public string countText = "";
        /// <summary>"100%" ("" when empty / locked).</summary>
        public string qualityText = "";
        public string tierLabel = "";
        /// <summary>PackageTiers id for cell tinting (loose / baggie / jar / brick; "" when empty).</summary>
        public string tintKey = "";
        public int count = 0;
        public int qualityPercent = 0;
        public int units = 0;
        public string effectId = "";
        public int ingredientCount = 0;
    }

    /// <summary>Grid shape helper result (columns x rows).</summary>
    public struct ContainerGridShape
    {
        public int columns;
        public int rows;
    }

    /// <summary>
    /// Pure, engine-free copy + view-model builders for the Phase 1 storage screen (split grid:
    /// Player Hotbar left vs Crate / Shelf / Trunk / Dealer Pouch right, quick-move, stack split).
    /// No UnityEngine types and no Core types (like MapScreenFormat): the controller reads Core
    /// (PlayerProgress.bottles / ContainerState.stacks / GameManager) and passes plain
    /// <see cref="ContainerSlotInput"/> values in, so every label, slot cell, hint and feedback
    /// line is deterministic and testable in the offline harness.
    ///
    /// Layout: hotbar = 8 slots (2 columns x 4 rows; ContainerScreenFormat.HotbarDisplaySlots), the
    /// container grid = 4 columns x ceil(slots / 4) rows (rack 12 = 3 rows, safe 8 = 2, trunk 16 = 4,
    /// dealer pouch 5 = 2, pallet 20 = 5). Empty slots read "Empty"; hotbar slots past the
    /// configured hotbarSlots read "Locked".
    ///
    /// Strings: feedback lines are clipped to 48 chars, hints to 64, slot subtitles to 24 (a
    /// readable cap for the 2-column hotbar cell).
    /// </summary>
    public static class ContainerScreenFormat
    {
        public const int HotbarDisplaySlots = 8;
        public const int HotbarColumnsCount = 2;
        public const int ContainerColumnsCount = 4;
        public const int FeedbackMaxChars = 48;
        public const int HintMaxChars = 64;
        public const int SubtitleMaxChars = 24;

        public const string TitleDefault = "STORAGE";
        public const string EmptyTitle = "Empty";
        public const string LockedTitle = "Locked";
        public const string GlyphEmpty = "\u2014";
        public const string Dot = " \u00B7 ";
        public const string Separator = " \u2014 ";

        // ------------------------------------------------------------------ copy

        public const string HintNoSelection = "[Click] select \u00B7 [W/A/S/D] move \u00B7 [Tab] panel \u00B7 [Esc] close";
        public const string HintSelected = "[Shift+Click] move \u00B7 [F] move \u00B7 [X] split \u00B7 [Esc] close";
        public const string HintSelectedLocked = "[Click] select \u00B7 [Tab] panel \u00B7 [Esc] close";

        public const string NoRunActive = "No run active.";
        public const string NoContainer = "No container.";
        public const string EmptySlot = "Empty slot.";
        public const string LockedSlot = "Hotbar slot locked.";
        public const string NothingToSplit = "Nothing to split.";
        public const string StackFull = "Stack full.";
        public const string CannotCarry = "Can't carry that.";
        public const string HotbarFullSplit = "Hotbar full \u2014 can't split.";
        public const string ContainerFullSplit = "Container full \u2014 can't split.";
        public const string TargetSameSlot = "That is the same slot.";

        /// <summary>Title-case name for a container kind (generic words): hotbar -> "Hotbar", trunk -> "Trunk", dealer -> "Dealer Pouch", unknown/"" -> "Storage".</summary>
        public static string KindName(string kind)
        {
            switch ((kind ?? "").Trim())
            {
                case "hotbar": return "Hotbar";
                case "crate": return "Crate";
                case "rack": return "Rack";
                case "safe": return "Safe";
                case "trunk": return "Trunk";
                case "dealer": return "Dealer Pouch";
                case "pallet": return "Pallet";
                default: return "Storage";
            }
        }

        /// <summary>Screen title: "STORAGE" (or TRUNK / SAFE / RACK / DEALER POUCH / PALLET from the kind).</summary>
        public static string ScreenTitle(string kind)
        {
            return KindName(kind).ToUpperInvariant();
        }

        /// <summary>Panel header: "Trunk · 6 / 24 packs" (+ " · 16 slots" when capacitySlots &gt; 0).</summary>
        public static string Header(string kind, int used, int total, int capacity)
        {
            int u = used < 0 ? 0 : used;
            int t = total < 0 ? 0 : total;
            string text = KindName(kind) + Dot + u.ToString(CultureInfo.InvariantCulture) + " / " + t.ToString(CultureInfo.InvariantCulture) + " packs";
            if (capacity > 0) text += Dot + capacity.ToString(CultureInfo.InvariantCulture) + " slots";
            return text;
        }

        /// <summary>"Loose" / "Baggie" / "Jar" / "Brick" (unknown / "" -> "Loose").</summary>
        public static string TierLabel(string tier)
        {
            switch ((tier ?? "").Trim())
            {
                case "baggie": return "Baggie";
                case "jar": return "Jar";
                case "brick": return "Brick";
                default: return "Loose";
            }
        }

        /// <summary>Units inside one pack of a tier: loose 1, baggie 1, jar 5, brick 20 (mirrors Core Packages.UnitsPerPack).</summary>
        public static int UnitsPerPack(string tier)
        {
            switch ((tier ?? "").Trim())
            {
                case "brick": return 20;
                case "jar": return 5;
                default: return 1;
            }
        }

        /// <summary>Slot subtitle: "Loose · Q100 · ×6" (tier label + quality Qnn + pack count).</summary>
        public static string SlotSubtitle(string tier, int qualityPercent, int count)
        {
            int q = qualityPercent < 0 ? 0 : qualityPercent;
            int c = count < 0 ? 0 : count;
            return Clip(TierLabel(tier) + Dot + "Q" + q.ToString(CultureInfo.InvariantCulture) + Dot + "\u00D7" + c.ToString(CultureInfo.InvariantCulture), SubtitleMaxChars);
        }

        /// <summary>Count label: "×6" (0 -> "").</summary>
        public static string CountText(int count)
        {
            return count <= 0 ? "" : "\u00D7" + count.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Quality label: "100%" (negative -> "0%").</summary>
        public static string QualityText(int qualityPercent)
        {
            int q = qualityPercent < 0 ? 0 : qualityPercent;
            return q.ToString(CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>2-3 letter fallback glyph from an item id ("herb" -> "HER", "bourbon" -> "BOU", "" -> "—").</summary>
        public static string IconGlyph(string itemId)
        {
            string id = (itemId ?? "").Trim();
            if (id.Length == 0) return GlyphEmpty;
            int n = id.Length < 3 ? id.Length : 3;
            return id.Substring(0, n).ToUpperInvariant();
        }

        // ------------------------------------------------------------------ grid

        /// <summary>Columns x rows for `slotCount` slots in `columns` columns (min 1 x 1).</summary>
        public static ContainerGridShape GridShape(int slotCount, int columns)
        {
            int cols = columns < 1 ? 1 : columns;
            int n = slotCount < 1 ? 1 : slotCount;
            int rows = (n + cols - 1) / cols;
            ContainerGridShape shape = new ContainerGridShape();
            shape.columns = cols;
            shape.rows = rows < 1 ? 1 : rows;
            return shape;
        }

        /// <summary>Hotbar grid shape: 2 columns x 4 rows for the 8 display slots.</summary>
        public static ContainerGridShape HotbarGridShape()
        {
            return GridShape(HotbarDisplaySlots, HotbarColumnsCount);
        }

        /// <summary>Container grid shape: 4 columns x ceil(slots / 4) rows.</summary>
        public static ContainerGridShape ContainerGridShape(int slotCount)
        {
            return GridShape(slotCount, ContainerColumnsCount);
        }

        // ------------------------------------------------------------------ slot views

        private static ContainerSlotView BuildSlot(int index, ContainerSlotInput input)
        {
            ContainerSlotView view = new ContainerSlotView();
            view.index = index;
            if (input == null || input.IsEmpty)
            {
                view.empty = true;
                view.title = EmptyTitle;
                view.glyph = GlyphEmpty;
                return view;
            }
            string id = (input.itemId ?? "").Trim();
            string tier = (input.packageTier ?? "").Trim();
            string display = (input.displayName ?? "").Trim();
            if (display.Length == 0) display = id;
            int quality = input.qualityPercent < 0 ? 0 : input.qualityPercent;
            int count = input.count;
            view.empty = false;
            view.itemId = id;
            view.iconId = id;
            view.glyph = IconGlyph(id);
            view.title = Clip(display, 24);
            view.tierLabel = TierLabel(tier);
            view.qualityPercent = quality;
            view.count = count;
            view.units = count * UnitsPerPack(tier);
            view.subtitle = SlotSubtitle(tier, quality, count);
            view.countText = CountText(count);
            view.qualityText = QualityText(quality);
            view.tintKey = TierLabel(tier).ToLowerInvariant();
            view.effectId = input.effectId ?? "";
            view.ingredientCount = input.ingredientCount < 0 ? 0 : input.ingredientCount;
            return view;
        }

        private static ContainerSlotView BuildLockedSlot(int index)
        {
            ContainerSlotView view = new ContainerSlotView();
            view.index = index;
            view.empty = true;
            view.locked = true;
            view.title = LockedTitle;
            view.glyph = GlyphEmpty;
            return view;
        }

        /// <summary>
        /// Hotbar slot views: always at least the 8 display slots (2 x 4). Slots below
        /// <paramref name="activeSlots"/> take the matching input (or "Empty"); slots at or above
        /// it read "Locked" (activeSlots &lt;= 0 means the legacy slot-less mode: every display slot
        /// is active). When more than 8 slots are active the list grows to activeSlots.
        /// </summary>
        public static List<ContainerSlotView> HotbarColumns(IList<ContainerSlotInput> stacks, int activeSlots = HotbarDisplaySlots)
        {
            int active = activeSlots <= 0 ? HotbarDisplaySlots : activeSlots;
            int total = active > HotbarDisplaySlots ? active : HotbarDisplaySlots;
            List<ContainerSlotView> views = new List<ContainerSlotView>(total);
            for (int i = 0; i < total; i++)
            {
                if (i >= active)
                {
                    views.Add(BuildLockedSlot(i));
                    continue;
                }
                ContainerSlotInput input = stacks != null && i < stacks.Count ? stacks[i] : null;
                views.Add(BuildSlot(i, input));
            }
            return views;
        }

        /// <summary>Container slot views: exactly maxSlots cells (clamped >= 0), inputs beyond maxSlots ignored, missing trailing slots read "Empty".</summary>
        public static List<ContainerSlotView> ContainerColumns(IList<ContainerSlotInput> stacks, int maxSlots)
        {
            int total = maxSlots < 0 ? 0 : maxSlots;
            List<ContainerSlotView> views = new List<ContainerSlotView>(total);
            for (int i = 0; i < total; i++)
            {
                ContainerSlotInput input = stacks != null && i < stacks.Count ? stacks[i] : null;
                views.Add(BuildSlot(i, input));
            }
            return views;
        }

        /// <summary>Used (non-empty) slot count of a list of slot inputs.</summary>
        public static int UsedSlots(IList<ContainerSlotInput> stacks)
        {
            if (stacks == null) return 0;
            int used = 0;
            for (int i = 0; i < stacks.Count; i++)
            {
                if (stacks[i] != null && !stacks[i].IsEmpty) used++;
            }
            return used;
        }

        /// <summary>Sum of pack units across a list of slot inputs.</summary>
        public static int UsedPacks(IList<ContainerSlotInput> stacks)
        {
            if (stacks == null) return 0;
            int total = 0;
            for (int i = 0; i < stacks.Count; i++)
            {
                if (stacks[i] != null && !stacks[i].IsEmpty) total += stacks[i].count;
            }
            return total;
        }

        // ------------------------------------------------------------------ detail pane + hints

        /// <summary>Detail pane title for the selected slot: the item display name, "Empty" for an empty slot or "Locked".</summary>
        public static string DetailTitle(ContainerSlotView view)
        {
            if (view == null) return EmptyTitle;
            if (view.locked) return LockedTitle;
            if (view.empty) return EmptyTitle;
            return view.title ?? "";
        }

        /// <summary>
        /// Detail pane body line: "Loose · 100% · ×6 packs (6 units)" plus " · 2 ingredients" when the
        /// stack carries a recipe and " · effect hoppy" when it carries an effect ("" for empty / locked).
        /// </summary>
        public static string DetailLine(ContainerSlotView view)
        {
            if (view == null || view.empty || view.locked) return "";
            StringBuilder sb = new StringBuilder();
            sb.Append(view.tierLabel);
            sb.Append(Dot);
            sb.Append(view.qualityPercent.ToString(CultureInfo.InvariantCulture));
            sb.Append("%");
            sb.Append(Dot);
            sb.Append("\u00D7");
            sb.Append(view.count.ToString(CultureInfo.InvariantCulture));
            sb.Append(" packs (");
            sb.Append(view.units.ToString(CultureInfo.InvariantCulture));
            sb.Append(" units)");
            if (view.ingredientCount > 0)
            {
                sb.Append(Dot);
                sb.Append(view.ingredientCount.ToString(CultureInfo.InvariantCulture));
                sb.Append(view.ingredientCount == 1 ? " ingredient" : " ingredients");
            }
            if (!string.IsNullOrEmpty(view.effectId))
            {
                sb.Append(Dot);
                sb.Append("effect ");
                sb.Append(view.effectId);
            }
            return sb.ToString();
        }

        /// <summary>Full detail text: title line + body line (no trailing newline for empty slots).</summary>
        public static string DetailText(ContainerSlotView view)
        {
            string title = DetailTitle(view);
            string body = DetailLine(view);
            return body.Length == 0 ? title : title + "\n" + body;
        }

        /// <summary>
        /// Action hint line: nothing selected -> movement + panel + close; a stack selected ->
        /// quick-move + split + close; a locked/empty selection -> select/panel/close.
        /// </summary>
        public static string ActionHint(bool hasSelection, bool canQuickMove)
        {
            if (!hasSelection) return HintNoSelection;
            return canQuickMove ? HintSelected : HintSelectedLocked;
        }

        /// <summary>Split preview line: "Split Loose × 10 → 5 / 5" (floor / remainder halves); "Nothing to split." when count &lt; 2.</summary>
        public static string SplitLine(string tier, int count)
        {
            if (count < 2) return NothingToSplit;
            int first = count / 2;
            int second = count - first;
            return Clip("Split " + TierLabel(tier) + " \u00D7 " + count.ToString(CultureInfo.InvariantCulture)
                + " \u2192 " + first.ToString(CultureInfo.InvariantCulture) + " / " + second.ToString(CultureInfo.InvariantCulture), FeedbackMaxChars);
        }

        // ------------------------------------------------------------------ feedback

        /// <summary>Feedback row text, clipped to 48 chars.</summary>
        public static string ClipFeedback(string text)
        {
            return Clip(text ?? "", FeedbackMaxChars);
        }

        /// <summary>"Moved 5 to Trunk."</summary>
        public static string Moved(int count, string destinationKind)
        {
            return ClipFeedback("Moved " + (count < 0 ? 0 : count).ToString(CultureInfo.InvariantCulture) + " to " + KindName(destinationKind) + ".");
        }

        /// <summary>"Moved 5 to Trunk · 5 left." (partial move: the remainder stays in the source slot).</summary>
        public static string MovedPartial(int count, int left, string destinationKind)
        {
            return ClipFeedback("Moved " + (count < 0 ? 0 : count).ToString(CultureInfo.InvariantCulture) + " to " + KindName(destinationKind)
                + Dot + (left < 0 ? 0 : left).ToString(CultureInfo.InvariantCulture) + " left.");
        }

        /// <summary>"Split into 5 + 5."</summary>
        public static string SplitInto(int first, int second)
        {
            return ClipFeedback("Split into " + (first < 0 ? 0 : first).ToString(CultureInfo.InvariantCulture) + " + "
                + (second < 0 ? 0 : second).ToString(CultureInfo.InvariantCulture) + ".");
        }

        /// <summary>"No room in Trunk."</summary>
        public static string NoRoom(string destinationKind)
        {
            return ClipFeedback("No room in " + KindName(destinationKind) + ".");
        }

        // ------------------------------------------------------------------ keys

        /// <summary>
        /// Maps a key name (as read from Input, e.g. "W", "UpArrow", "Tab", "Q", "E", "F", "M", "X",
        /// "Escape", "Return") + shift flag to a logical action. W/Up = Up, S/Down = Down, A/Left =
        /// Left, D/Right = Right, Tab/Q/E = SwapPanel, X = Split, F/M = QuickMove, Shift+Enter =
        /// QuickMove, Escape = Close; everything else None.
        /// </summary>
        public static ContainerScreenKey KeyAction(string keyName, bool shift)
        {
            string k = (keyName ?? "").Trim();
            if (k.Length == 0) return ContainerScreenKey.None;
            string lower = k.ToLowerInvariant();
            switch (lower)
            {
                case "w":
                case "up":
                case "uparrow":
                    return ContainerScreenKey.Up;
                case "s":
                case "down":
                case "downarrow":
                    return ContainerScreenKey.Down;
                case "a":
                case "left":
                case "leftarrow":
                    return ContainerScreenKey.Left;
                case "d":
                case "right":
                case "rightarrow":
                    return ContainerScreenKey.Right;
                case "tab":
                case "q":
                case "e":
                    return ContainerScreenKey.SwapPanel;
                case "x":
                    return ContainerScreenKey.Split;
                case "f":
                case "m":
                    return ContainerScreenKey.QuickMove;
                case "return":
                case "enter":
                case "keypadenter":
                    return shift ? ContainerScreenKey.QuickMove : ContainerScreenKey.None;
                case "escape":
                case "esc":
                    return ContainerScreenKey.Close;
                default:
                    return ContainerScreenKey.None;
            }
        }

        // ------------------------------------------------------------------ clip

        /// <summary>Clips text to maxChars (maxChars &lt;= 0 -> ""; longer text: maxChars - 1 chars + "…").</summary>
        public static string Clip(string text, int maxChars)
        {
            if (text == null) return "";
            if (maxChars <= 0) return "";
            if (text.Length <= maxChars) return text;
            return text.Substring(0, maxChars - 1) + "\u2026";
        }
    }
}
