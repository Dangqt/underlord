using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>Which job the Save/Load screen is doing (the same screen serves both; Phase 4's slot manager shares it).</summary>
    public enum SaveLoadMode
    {
        Load = 0,
        Save = 1
    }

    /// <summary>Visual tone of a slot row (mapped to UiKit colours by SaveLoadUI; selection is always also a "&gt; " text marker).</summary>
    public enum SaveSlotTone
    {
        Empty = 0,
        Corrupt = 1,
        Normal = 2,
        Legacy = 3
    }

    /// <summary>
    /// Pure, engine-free view of one save slot (no Core types): SaveLoadUI fills it from
    /// Underlord.Core.SaveSlotInfo; EditMode tests build it directly.
    /// </summary>
    public struct SaveSlotView
    {
        public string slotId;
        public bool exists;
        public bool corrupt;
        public bool legacy;
        public string error;
        public string characterName;
        public string cityName;
        public string timeText;        // "Day 3 · 07:00" (Core SaveSlotInfo.timeText)
        public int day;
        public int hour;
        public int level;
        public int xp;
        public int respect;
        public int cleanCash;
        public int dirtyCash;
        public int schemaVersion;
        public int sizeBytes;
        public string savedAtText;     // "yyyy-MM-dd HH:mm:ss UTC" or ""
    }

    /// <summary>
    /// Engine-free copy + formatting for the Phase 1 Save/Load screen (six slots in fixed order
    /// autosave, slot1..slot5). No UnityEngine, no Core types, pure BCL, namespace Underlord.UI
    /// (assembly UL.Gameplay — EditMode-testable, like the other *Format helpers).
    ///
    /// Rows: "&gt; Slot 2 · Della · Ashford · Day 3 · 07:00 · $1,240 · 2026-12-28 16:40:00 UTC"
    /// ("" empty → "Slot 3 · — empty —", corrupt → "Slot 4 · — unreadable —", legacy suffix
    /// " · legacy"). Detail pane: header (label · character), world line (city · timeText), cash
    /// line, progress line (respect/level/xp), meta line (schema · bytes · saved), legacy note;
    /// empty → "Empty slot.", corrupt → "Unreadable save." Feedback lines: "Loaded Slot 2 —
    /// Day 3, 07:00." / "Saved to Slot 2." / "No save in Slot 2." / "Slot 2 is unreadable." /
    /// "Autosave is automatic." / "Press X again to delete Slot 2." / "Deleted Slot 2." /
    /// "Delete is only available when loading." / "No run active." / "No save system attached." /
    /// "Load failed — …" / "Save failed — …" / "Delete failed — …".
    /// </summary>
    public static class SaveLoadFormat
    {
        /// <summary>Six rows in fixed order: autosave, slot1..slot5.</summary>
        public const int RowCount = 6;

        /// <summary>Slot ids in display order (matches Core SaveSlotManager.SlotIds).</summary>
        public static readonly string[] SlotIds = { "autosave", "slot1", "slot2", "slot3", "slot4", "slot5" };

        public const string AutosaveSlotId = "autosave";
        public const string LoadTitle = "LOAD GAME";
        public const string SaveTitle = "SAVE GAME";
        public const string LoadHint = "[W/S] select · [Enter] load · [Esc] back";
        public const string SaveHint = "[W/S] select · [Enter] save · [Esc] back";
        /// <summary>Extra hint line shown in Load mode (X / Delete deletes the selected save after a second press).</summary>
        public const string DeleteHint = "[X] delete a slot";
        public const string EmptyMark = "— empty —";
        public const string UnreadableMark = "— unreadable —";
        public const string EmptyDetail = "Empty slot.";
        public const string UnreadableDetail = "Unreadable save.";
        public const string LegacyDetailNote = "Legacy save (read-only fallback).";
        public const string AutosaveLockedLine = "Autosave is automatic.";
        public const string DeleteOnlyLoadLine = "Delete is only available when loading.";
        public const string NoRunLine = "No run active.";
        /// <summary>T-56: title of the confirm popup shown before overwriting an existing save slot.</summary>
        public const string OverwriteTitle = "Overwrite slot?";
        /// <summary>T-56: confirm button label of the overwrite confirm popup.</summary>
        public const string OverwriteConfirmLabel = "Overwrite";
        /// <summary>T-56: suffix of the overwrite confirm message.</summary>
        public const string OverwriteUndoneSuffix = " — this cannot be undone.";
        public const string NoSaveSystemLine = "No save system attached.";

        private const string Sep = " · ";
        private const string Dash = "—";

        // ------------------------------------------------------------------ slots

        /// <summary>Slot id for a row index 0..5 ("autosave", "slot1".."slot5"); "" out of range.</summary>
        public static string RowSlotId(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= SlotIds.Length) return "";
            return SlotIds[rowIndex];
        }

        /// <summary>Row index of a slot id (0..5), or -1 when unknown / legacy "save".</summary>
        public static int RowOfSlot(string slotId)
        {
            if (string.IsNullOrEmpty(slotId)) return -1;
            for (int i = 0; i < SlotIds.Length; i++) if (SlotIds[i] == slotId) return i;
            return -1;
        }

        /// <summary>"Autosave" for the autosave slot, "Slot N" for slot1..slot5, "" for unknown ids.</summary>
        public static string SlotLabel(string slotId)
        {
            string id = Clean(slotId);
            if (id == AutosaveSlotId) return "Autosave";
            if (id.Length == 5 && id.StartsWith("slot", StringComparison.Ordinal) && id[4] >= '1' && id[4] <= '5')
            {
                return "Slot " + id.Substring(4);
            }
            return "";
        }

        /// <summary>Empty slot view for a slot id (exists=false, corrupt=false).</summary>
        public static SaveSlotView EmptyView(string slotId)
        {
            SaveSlotView v = new SaveSlotView();
            v.slotId = slotId ?? "";
            v.error = "";
            v.characterName = "";
            v.cityName = "";
            v.timeText = "";
            v.savedAtText = "";
            return v;
        }

        /// <summary>True for the autosave slot id (not writable manually).</summary>
        public static bool IsAutosave(string slotId)
        {
            return Clean(slotId) == AutosaveSlotId;
        }

        // ------------------------------------------------------------------ titles and hints

        /// <summary>"LOAD GAME" / "SAVE GAME".</summary>
        public static string Title(SaveLoadMode mode)
        {
            return mode == SaveLoadMode.Save ? SaveTitle : LoadTitle;
        }

        /// <summary>"[W/S] select · [Enter] load · [Esc] back" / "[W/S] select · [Enter] save · [Esc] back".</summary>
        public static string Hint(SaveLoadMode mode)
        {
            return mode == SaveLoadMode.Save ? SaveHint : LoadHint;
        }

        /// <summary>Confirm verb for the mode: "load" / "save".</summary>
        public static string ConfirmVerb(SaveLoadMode mode)
        {
            return mode == SaveLoadMode.Save ? "save" : "load";
        }

        /// <summary>Confirm key label for the mode: "[Enter] load" / "[Enter] save".</summary>
        public static string ConfirmHint(SaveLoadMode mode)
        {
            return "[Enter] " + ConfirmVerb(mode);
        }

        // ------------------------------------------------------------------ rows and detail

        /// <summary>Row tone: Corrupt beats Empty beats Legacy; a readable manual slot is Normal.</summary>
        public static SaveSlotTone ToneOf(SaveSlotView slot)
        {
            if (slot.corrupt) return SaveSlotTone.Corrupt;
            if (!slot.exists) return SaveSlotTone.Empty;
            return slot.legacy ? SaveSlotTone.Legacy : SaveSlotTone.Normal;
        }

        /// <summary>True when Enter on this row can act (Load: readable existing slot; Save: any manual slot).</summary>
        public static bool CanConfirm(SaveLoadMode mode, SaveSlotView slot)
        {
            if (mode == SaveLoadMode.Save) return !IsAutosave(slot.slotId);
            return slot.exists && !slot.corrupt;
        }

        /// <summary>True when a save exists to delete (an existing readable or corrupt slot).</summary>
        public static bool CanDelete(SaveSlotView slot)
        {
            return slot.exists || slot.corrupt;
        }

        /// <summary>
        /// T-56: true when saving onto this slot must ask for confirmation first — an existing
        /// readable save or a corrupt/unreadable slot (fresh slots save directly; Autosave is
        /// refused before this check).
        /// </summary>
        public static bool NeedsOverwriteConfirm(SaveSlotView slot)
        {
            return slot.exists || slot.corrupt;
        }

        /// <summary>
        /// T-56: message of the overwrite confirm popup — "Slot 2 holds Day 3 · 07:00 — this
        /// cannot be undone." (corrupt: "Slot 2 holds an unreadable save — this cannot be undone.";
        /// no time text: "Slot 2 holds a save — this cannot be undone.").
        /// </summary>
        public static string OverwriteMessage(SaveSlotView slot)
        {
            string label = LabelOf(slot.slotId);
            if (slot.corrupt) return label + " holds an unreadable save" + OverwriteUndoneSuffix;
            string time = Clean(slot.timeText);
            if (time.Length == 0) return label + " holds a save" + OverwriteUndoneSuffix;
            return label + " holds " + time + OverwriteUndoneSuffix;
        }

        /// <summary>
        /// Row text: "&gt; Slot 2 · Della · Ashford · Day 3 · 07:00 · $1,240 · 2026-12-28 16:40:00 UTC"
        /// (selected "&gt; " prefix, " · legacy" suffix, saved-at omitted when empty; "Slot 3 · — empty —";
        /// "Slot 4 · — unreadable —").
        /// </summary>
        public static string RowText(SaveSlotView slot, bool selected)
        {
            string label = LabelOf(slot.slotId);
            string prefix = selected ? "> " : "";
            if (slot.corrupt) return prefix + label + Sep + UnreadableMark;
            if (!slot.exists) return prefix + label + Sep + EmptyMark;
            string line = prefix + label + Sep + ValueOr(slot.characterName, Dash) + Sep + ValueOr(slot.cityName, Dash)
                + Sep + ValueOr(slot.timeText, Dash) + Sep + PhoneTabsFormat.Money(Math.Max(0, slot.cleanCash));
            string savedAt = Clean(slot.savedAtText);
            if (savedAt.Length > 0) line += Sep + savedAt;
            if (slot.legacy) line += Sep + "legacy";
            return line;
        }

        /// <summary>"Slot 2 · Della" (character "—" when empty).</summary>
        public static string DetailHeader(SaveSlotView slot)
        {
            return LabelOf(slot.slotId) + Sep + ValueOr(slot.characterName, Dash);
        }

        /// <summary>"Ashford · Day 3 · 07:00" (city/time "—" when empty).</summary>
        public static string DetailWorldLine(SaveSlotView slot)
        {
            return ValueOr(slot.cityName, Dash) + Sep + ValueOr(slot.timeText, Dash);
        }

        /// <summary>"Clean $1,240 · Dirty $340".</summary>
        public static string DetailCashLine(int cleanCash, int dirtyCash)
        {
            return "Clean " + PhoneTabsFormat.Money(Math.Max(0, cleanCash)) + Sep + "Dirty " + PhoneTabsFormat.Money(Math.Max(0, dirtyCash));
        }

        /// <summary>"Respect 14 · Level 4 · 980 XP".</summary>
        public static string DetailProgressLine(int respect, int level, int xp)
        {
            return "Respect " + I(Math.Max(0, respect)) + Sep + "Level " + I(Math.Max(0, level)) + Sep + N(Math.Max(0, xp)) + " XP";
        }

        /// <summary>"Schema v11 · 12,345 bytes · saved 2026-12-28 16:40:00 UTC" (saved part dropped when empty).</summary>
        public static string DetailMetaLine(int schemaVersion, int sizeBytes, string savedAtText)
        {
            string line = "Schema v" + I(Math.Max(0, schemaVersion)) + Sep + N(Math.Max(0, sizeBytes)) + " bytes";
            string savedAt = Clean(savedAtText);
            if (savedAt.Length > 0) line += Sep + "saved " + savedAt;
            return line;
        }

        /// <summary>
        /// Detail pane for the selected slot: "Empty slot." / "Unreadable save." (plus the Core error
        /// line when present) or the readable slot's lines (header, world, cash, progress, meta,
        /// optional legacy note) joined with "\n".
        /// </summary>
        public static string DetailText(SaveSlotView slot)
        {
            if (slot.corrupt)
            {
                string error = Clean(slot.error);
                return error.Length > 0 ? UnreadableDetail + "\n" + error : UnreadableDetail;
            }
            if (!slot.exists) return EmptyDetail;
            List<string> lines = new List<string>();
            lines.Add(DetailHeader(slot));
            lines.Add(DetailWorldLine(slot));
            lines.Add(DetailCashLine(slot.cleanCash, slot.dirtyCash));
            lines.Add(DetailProgressLine(slot.respect, slot.level, slot.xp));
            lines.Add(DetailMetaLine(slot.schemaVersion, slot.sizeBytes, slot.savedAtText));
            if (slot.legacy) lines.Add(LegacyDetailNote);
            return string.Join("\n", lines.ToArray());
        }

        // ------------------------------------------------------------------ feedback lines

        /// <summary>"Loaded Slot 2 — Day 3, 07:00." (timeText "Day 3 · 07:00" becomes "Day 3, 07:00"; empty → "Loaded Slot 2.").</summary>
        public static string LoadedLine(string slotLabel, string timeText)
        {
            string label = LabelOf(slotLabel);
            string time = Clean(timeText).Replace(" · ", ", ");
            return time.Length > 0 ? "Loaded " + label + " — " + time + "." : "Loaded " + label + ".";
        }

        /// <summary>"Saved to Slot 2."</summary>
        public static string SavedLine(string slotLabel)
        {
            return "Saved to " + LabelOf(slotLabel) + ".";
        }

        /// <summary>"No save in Slot 2."</summary>
        public static string EmptySlotLine(string slotLabel)
        {
            return "No save in " + LabelOf(slotLabel) + ".";
        }

        /// <summary>"Slot 2 is unreadable."</summary>
        public static string UnreadableLine(string slotLabel)
        {
            return LabelOf(slotLabel) + " is unreadable.";
        }

        /// <summary>"Press X again to delete Slot 2."</summary>
        public static string DeleteConfirmLine(string slotLabel)
        {
            return "Press X again to delete " + LabelOf(slotLabel) + ".";
        }

        /// <summary>"Deleted Slot 2."</summary>
        public static string DeletedLine(string slotLabel)
        {
            return "Deleted " + LabelOf(slotLabel) + ".";
        }

        /// <summary>"Load failed — &lt;error&gt;" ("unknown error" when the error is empty).</summary>
        public static string LoadFailedLine(string error)
        {
            return Failed("Load", error);
        }

        /// <summary>"Save failed — &lt;error&gt;" ("unknown error" when the error is empty).</summary>
        public static string SaveFailedLine(string error)
        {
            return Failed("Save", error);
        }

        /// <summary>"Delete failed — &lt;error&gt;" ("unknown error" when the error is empty).</summary>
        public static string DeleteFailedLine(string error)
        {
            return Failed("Delete", error);
        }

        // ------------------------------------------------------------------ helpers

        private static string Failed(string verb, string error)
        {
            string text = Clean(error);
            return verb + " failed — " + (text.Length > 0 ? text : "unknown error");
        }

        private static string LabelOf(string slotOrLabel)
        {
            string text = Clean(slotOrLabel);
            if (text.Length == 0) return "Slot";
            string label = SlotLabel(text);
            return label.Length > 0 ? label : text;
        }

        private static string ValueOr(string value, string fallback)
        {
            string v = Clean(value);
            return v.Length > 0 ? v : fallback;
        }

        private static string I(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string N(int value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        private static string Clean(string text)
        {
            return text == null ? "" : text.Trim();
        }
    }
}
