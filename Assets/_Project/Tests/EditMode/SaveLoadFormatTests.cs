#if UNITY_EDITOR
// UNITY_EDITOR guard (same as PauseMenuFormatTests): SaveLoadFormat lives in
// Scripts/Gameplay/Economy/SaveLoadFormat.cs (namespace Underlord.UI, assembly UL.Gameplay, BCL only).
// Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay assembly, so this
// file is compiled out there; Tools/WarRoomVerifier + Unity's EditMode Test Runner compile it in.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure tests for SaveLoadFormat (six slots, rows, detail pane, hints, feedback copy).</summary>
    [TestFixture]
    public class SaveLoadFormatTests
    {
        private static SaveSlotView Empty(string slotId)
        {
            return SaveLoadFormat.EmptyView(slotId);
        }

        private static SaveSlotView Readable(string slotId)
        {
            SaveSlotView v = SaveLoadFormat.EmptyView(slotId);
            v.exists = true;
            v.characterName = "Della";
            v.cityName = "Ashford";
            v.timeText = "Day 3 · 07:00";
            v.day = 3;
            v.hour = 7;
            v.level = 4;
            v.xp = 980;
            v.respect = 14;
            v.cleanCash = 1240;
            v.dirtyCash = 340;
            v.schemaVersion = 11;
            v.sizeBytes = 12345;
            v.savedAtText = "2026-12-28 16:40:00 UTC";
            return v;
        }

        [Test]
        public void Slots_OrderAndLabels()
        {
            Assert.AreEqual(6, SaveLoadFormat.RowCount);
            Assert.AreEqual(6, SaveLoadFormat.SlotIds.Length);
            Assert.AreEqual("autosave", SaveLoadFormat.RowSlotId(0));
            Assert.AreEqual("slot1", SaveLoadFormat.RowSlotId(1));
            Assert.AreEqual("slot5", SaveLoadFormat.RowSlotId(5));
            Assert.AreEqual("", SaveLoadFormat.RowSlotId(-1));
            Assert.AreEqual("", SaveLoadFormat.RowSlotId(6));
            Assert.AreEqual(0, SaveLoadFormat.RowOfSlot("autosave"));
            Assert.AreEqual(5, SaveLoadFormat.RowOfSlot("slot5"));
            Assert.AreEqual(-1, SaveLoadFormat.RowOfSlot("save"), "legacy save is not a row");
            Assert.AreEqual(-1, SaveLoadFormat.RowOfSlot(null));
            Assert.AreEqual("Autosave", SaveLoadFormat.SlotLabel("autosave"));
            Assert.AreEqual("Slot 1", SaveLoadFormat.SlotLabel("slot1"));
            Assert.AreEqual("Slot 5", SaveLoadFormat.SlotLabel("slot5"));
            Assert.AreEqual("", SaveLoadFormat.SlotLabel("slot6"));
            Assert.AreEqual("", SaveLoadFormat.SlotLabel("save"));
            Assert.AreEqual("", SaveLoadFormat.SlotLabel(null));
            Assert.IsTrue(SaveLoadFormat.IsAutosave("autosave"));
            Assert.IsFalse(SaveLoadFormat.IsAutosave("slot1"));
        }

        [Test]
        public void TitlesHintsAndConfirmLabels()
        {
            Assert.AreEqual("LOAD GAME", SaveLoadFormat.Title(SaveLoadMode.Load));
            Assert.AreEqual("SAVE GAME", SaveLoadFormat.Title(SaveLoadMode.Save));
            Assert.AreEqual("[W/S] select · [Enter] load · [Esc] back", SaveLoadFormat.Hint(SaveLoadMode.Load));
            Assert.AreEqual("[W/S] select · [Enter] save · [Esc] back", SaveLoadFormat.Hint(SaveLoadMode.Save));
            Assert.AreEqual("[X] delete a slot", SaveLoadFormat.DeleteHint);
            Assert.AreEqual("load", SaveLoadFormat.ConfirmVerb(SaveLoadMode.Load));
            Assert.AreEqual("save", SaveLoadFormat.ConfirmVerb(SaveLoadMode.Save));
            Assert.AreEqual("[Enter] load", SaveLoadFormat.ConfirmHint(SaveLoadMode.Load));
            Assert.AreEqual("[Enter] save", SaveLoadFormat.ConfirmHint(SaveLoadMode.Save));
        }

        [Test]
        public void EmptySlot_RowDetailTone()
        {
            SaveSlotView v = Empty("slot3");
            Assert.AreEqual("Slot 3 · — empty —", SaveLoadFormat.RowText(v, false));
            Assert.AreEqual("> Slot 3 · — empty —", SaveLoadFormat.RowText(v, true));
            Assert.AreEqual("Empty slot.", SaveLoadFormat.DetailText(v));
            Assert.AreEqual(SaveSlotTone.Empty, SaveLoadFormat.ToneOf(v));
            Assert.IsFalse(SaveLoadFormat.CanConfirm(SaveLoadMode.Load, v), "cannot load an empty slot");
            Assert.IsTrue(SaveLoadFormat.CanConfirm(SaveLoadMode.Save, v), "a manual empty slot can be saved into");
            Assert.IsFalse(SaveLoadFormat.CanDelete(v), "nothing to delete in an empty slot");
        }

        [Test]
        public void CorruptSlot_RowDetailTone()
        {
            SaveSlotView v = Empty("slot4");
            v.corrupt = true;
            v.error = "unexpected end of JSON";
            Assert.AreEqual("Slot 4 · — unreadable —", SaveLoadFormat.RowText(v, false));
            Assert.AreEqual("> Slot 4 · — unreadable —", SaveLoadFormat.RowText(v, true));
            Assert.AreEqual("Unreadable save.\nunexpected end of JSON", SaveLoadFormat.DetailText(v));
            v.error = "";
            Assert.AreEqual("Unreadable save.", SaveLoadFormat.DetailText(v));
            Assert.AreEqual(SaveSlotTone.Corrupt, SaveLoadFormat.ToneOf(v));
            Assert.IsFalse(SaveLoadFormat.CanConfirm(SaveLoadMode.Load, v), "cannot load a corrupt slot");
            Assert.IsTrue(SaveLoadFormat.CanConfirm(SaveLoadMode.Save, v), "a corrupt manual slot can be overwritten");
            Assert.IsTrue(SaveLoadFormat.CanDelete(v), "a corrupt slot can be deleted");
        }

        [Test]
        public void ReadableSlot_RowText()
        {
            SaveSlotView v = Readable("slot2");
            Assert.AreEqual("Slot 2 · Della · Ashford · Day 3 · 07:00 · $1,240 · 2026-12-28 16:40:00 UTC", SaveLoadFormat.RowText(v, false));
            Assert.AreEqual("> Slot 2 · Della · Ashford · Day 3 · 07:00 · $1,240 · 2026-12-28 16:40:00 UTC", SaveLoadFormat.RowText(v, true));
            v.savedAtText = "";
            Assert.AreEqual("Slot 2 · Della · Ashford · Day 3 · 07:00 · $1,240", SaveLoadFormat.RowText(v, false));
            v.legacy = true;
            Assert.AreEqual("Slot 2 · Della · Ashford · Day 3 · 07:00 · $1,240 · legacy", SaveLoadFormat.RowText(v, false));
            Assert.AreEqual(SaveSlotTone.Legacy, SaveLoadFormat.ToneOf(v));
        }

        [Test]
        public void ReadableSlot_RowFallbacksAndMoney()
        {
            SaveSlotView v = Empty("slot1");
            v.exists = true;
            Assert.AreEqual("Slot 1 · — · — · — · $0", SaveLoadFormat.RowText(v, false));
            v.cleanCash = -50;
            Assert.IsTrue(SaveLoadFormat.RowText(v, false).Contains("$0"), SaveLoadFormat.RowText(v, false));
            v.cleanCash = 1234567;
            Assert.IsTrue(SaveLoadFormat.RowText(v, false).Contains("$1,234,567"), SaveLoadFormat.RowText(v, false));
            v.characterName = "  Della  ";
            v.cityName = " Ashford ";
            Assert.IsTrue(SaveLoadFormat.RowText(v, false).StartsWith("Slot 1 · Della · Ashford · — · $1,234,567", System.StringComparison.Ordinal));
        }

        [Test]
        public void ReadableSlot_DetailText()
        {
            SaveSlotView v = Readable("slot2");
            string expected = "Slot 2 · Della\nAshford · Day 3 · 07:00\nClean $1,240 · Dirty $340\nRespect 14 · Level 4 · 980 XP\nSchema v11 · 12,345 bytes · saved 2026-12-28 16:40:00 UTC";
            Assert.AreEqual(expected, SaveLoadFormat.DetailText(v));
            v.legacy = true;
            Assert.AreEqual(expected + "\nLegacy save (read-only fallback).", SaveLoadFormat.DetailText(v));
        }

        [Test]
        public void DetailHelpers()
        {
            Assert.AreEqual("Slot 2 · Della", SaveLoadFormat.DetailHeader(Readable("slot2")));
            Assert.AreEqual("slot9 · —", SaveLoadFormat.DetailHeader(Empty("slot9")), "unknown slot id falls back to the raw id");
            Assert.AreEqual("Ashford · Day 3 · 07:00", SaveLoadFormat.DetailWorldLine(Readable("slot2")));
            Assert.AreEqual("— · —", SaveLoadFormat.DetailWorldLine(Empty("slot1")));
            Assert.AreEqual("Clean $1,240 · Dirty $340", SaveLoadFormat.DetailCashLine(1240, 340));
            Assert.AreEqual("Clean $0 · Dirty $0", SaveLoadFormat.DetailCashLine(-4, -9));
            Assert.AreEqual("Respect 14 · Level 4 · 980 XP", SaveLoadFormat.DetailProgressLine(14, 4, 980));
            Assert.AreEqual("Respect 0 · Level 0 · 0 XP", SaveLoadFormat.DetailProgressLine(-1, -2, -3));
            Assert.AreEqual("Respect 3 · Level 2 · 2,880 XP", SaveLoadFormat.DetailProgressLine(3, 2, 2880));
            Assert.AreEqual("Schema v11 · 12,345 bytes · saved 2026-12-28 16:40:00 UTC", SaveLoadFormat.DetailMetaLine(11, 12345, "2026-12-28 16:40:00 UTC"));
            Assert.AreEqual("Schema v11 · 0 bytes", SaveLoadFormat.DetailMetaLine(11, 0, "  "));
            Assert.AreEqual("Schema v0 · 0 bytes", SaveLoadFormat.DetailMetaLine(-1, -5, null));
        }

        [Test]
        public void ToneOf_Precedence()
        {
            SaveSlotView v = Empty("slot1");
            Assert.AreEqual(SaveSlotTone.Empty, SaveLoadFormat.ToneOf(v));
            v.corrupt = true;
            Assert.AreEqual(SaveSlotTone.Corrupt, SaveLoadFormat.ToneOf(v), "corrupt beats empty");
            v.exists = true;
            Assert.AreEqual(SaveSlotTone.Corrupt, SaveLoadFormat.ToneOf(v), "corrupt beats readable");
            v.corrupt = false;
            Assert.AreEqual(SaveSlotTone.Normal, SaveLoadFormat.ToneOf(v));
            v.legacy = true;
            Assert.AreEqual(SaveSlotTone.Legacy, SaveLoadFormat.ToneOf(v), "legacy readable");
        }

        [Test]
        public void CanConfirmAndDelete_Rules()
        {
            SaveSlotView auto = Readable("autosave");
            SaveSlotView manual = Readable("slot2");
            SaveSlotView emptyManual = Empty("slot3");
            Assert.IsTrue(SaveLoadFormat.CanConfirm(SaveLoadMode.Load, auto), "autosave is loadable");
            Assert.IsFalse(SaveLoadFormat.CanConfirm(SaveLoadMode.Save, auto), "autosave is not manually writable");
            Assert.IsTrue(SaveLoadFormat.CanConfirm(SaveLoadMode.Save, manual), "manual slot writable");
            Assert.IsTrue(SaveLoadFormat.CanConfirm(SaveLoadMode.Save, emptyManual), "empty manual slot writable");
            Assert.IsFalse(SaveLoadFormat.CanConfirm(SaveLoadMode.Save, Empty("autosave")), "empty autosave still locked");
            Assert.IsTrue(SaveLoadFormat.CanDelete(auto), "autosave can be deleted in Load mode");
            Assert.IsTrue(SaveLoadFormat.CanDelete(manual));
            Assert.IsFalse(SaveLoadFormat.CanDelete(emptyManual));
        }

        [Test]
        public void Feedback_LoadedAndSaved()
        {
            Assert.AreEqual("Loaded Slot 2 — Day 3, 07:00.", SaveLoadFormat.LoadedLine("Slot 2", "Day 3 · 07:00"));
            Assert.AreEqual("Loaded Autosave — Day 5, 23:00.", SaveLoadFormat.LoadedLine("autosave", "Day 5 · 23:00"));
            Assert.AreEqual("Loaded Slot 2.", SaveLoadFormat.LoadedLine("slot2", ""));
            Assert.AreEqual("Loaded Slot 2.", SaveLoadFormat.LoadedLine("Slot 2", null));
            Assert.AreEqual("Saved to Slot 2.", SaveLoadFormat.SavedLine("Slot 2"));
            Assert.AreEqual("Saved to Autosave.", SaveLoadFormat.SavedLine("autosave"));
            Assert.AreEqual("Saved to Slot 3.", SaveLoadFormat.SavedLine("slot3"));
        }

        [Test]
        public void Feedback_EmptyUnreadableLocked()
        {
            Assert.AreEqual("No save in Slot 2.", SaveLoadFormat.EmptySlotLine("Slot 2"));
            Assert.AreEqual("No save in Autosave.", SaveLoadFormat.EmptySlotLine("autosave"));
            Assert.AreEqual("Slot 2 is unreadable.", SaveLoadFormat.UnreadableLine("Slot 2"));
            Assert.AreEqual("Slot 5 is unreadable.", SaveLoadFormat.UnreadableLine("slot5"));
            Assert.AreEqual("Autosave is automatic.", SaveLoadFormat.AutosaveLockedLine);
            Assert.AreEqual("Delete is only available when loading.", SaveLoadFormat.DeleteOnlyLoadLine);
            Assert.AreEqual("No run active.", SaveLoadFormat.NoRunLine);
            Assert.AreEqual("No save system attached.", SaveLoadFormat.NoSaveSystemLine);
        }

        [Test]
        public void Feedback_Delete()
        {
            Assert.AreEqual("Press X again to delete Slot 2.", SaveLoadFormat.DeleteConfirmLine("Slot 2"));
            Assert.AreEqual("Press X again to delete Autosave.", SaveLoadFormat.DeleteConfirmLine("autosave"));
            Assert.AreEqual("Deleted Slot 2.", SaveLoadFormat.DeletedLine("Slot 2"));
            Assert.AreEqual("Deleted Slot 5.", SaveLoadFormat.DeletedLine("slot5"));
        }

        [Test]
        public void Feedback_FailureLines()
        {
            Assert.AreEqual("Load failed — unreadable", SaveLoadFormat.LoadFailedLine("unreadable"));
            Assert.AreEqual("Load failed — unknown error", SaveLoadFormat.LoadFailedLine(""));
            Assert.AreEqual("Load failed — unknown error", SaveLoadFormat.LoadFailedLine(null));
            Assert.AreEqual("Save failed — disk full", SaveLoadFormat.SaveFailedLine("disk full"));
            Assert.AreEqual("Save failed — unknown error", SaveLoadFormat.SaveFailedLine("   "));
            Assert.AreEqual("Delete failed — access denied", SaveLoadFormat.DeleteFailedLine(" access denied "));
            Assert.AreEqual("Delete failed — unknown error", SaveLoadFormat.DeleteFailedLine(null));
        }

        [Test]
        public void EmptyView_Defaults()
        {
            SaveSlotView v = SaveLoadFormat.EmptyView("slot1");
            Assert.AreEqual("slot1", v.slotId);
            Assert.IsFalse(v.exists);
            Assert.IsFalse(v.corrupt);
            Assert.IsFalse(v.legacy);
            Assert.AreEqual("", v.error);
            Assert.AreEqual("", v.characterName);
            Assert.AreEqual("", v.cityName);
            Assert.AreEqual("", v.timeText);
            Assert.AreEqual("", v.savedAtText);
            Assert.AreEqual(0, v.cleanCash);
            v = SaveLoadFormat.EmptyView(null);
            Assert.AreEqual("", v.slotId);
        }

        [Test]
        public void RowText_UnknownSlotIdFallsBackToRawLabel()
        {
            SaveSlotView v = Empty("slotX");
            v.exists = true;
            Assert.IsTrue(SaveLoadFormat.RowText(v, false).StartsWith("slotX · ", System.StringComparison.Ordinal), SaveLoadFormat.RowText(v, false));
            SaveSlotView legacy = Readable("save");
            legacy.legacy = true;
            Assert.IsTrue(SaveLoadFormat.RowText(legacy, false).StartsWith("save · Della · ", System.StringComparison.Ordinal));
        }

        [Test]
        public void RowText_TrimsWhitespace()
        {
            SaveSlotView v = Readable("slot1");
            v.characterName = "  Della  ";
            v.cityName = " Ashford ";
            v.savedAtText = " 2026-01-02 03:04:05 UTC ";
            Assert.AreEqual("Slot 1 · Della · Ashford · Day 3 · 07:00 · $1,240 · 2026-01-02 03:04:05 UTC", SaveLoadFormat.RowText(v, false));
        }

        [Test]
        public void OverwriteConfirm_CopyAndRule()
        {
            Assert.AreEqual("Overwrite slot?", SaveLoadFormat.OverwriteTitle);
            Assert.AreEqual("Overwrite", SaveLoadFormat.OverwriteConfirmLabel);
            SaveSlotView readable = Readable("slot2");
            readable.timeText = "Day 3 · 07:00";
            Assert.IsTrue(SaveLoadFormat.NeedsOverwriteConfirm(readable), "existing save -> confirm");
            Assert.AreEqual("Slot 2 holds Day 3 · 07:00 — this cannot be undone.", SaveLoadFormat.OverwriteMessage(readable));
            Assert.IsFalse(SaveLoadFormat.NeedsOverwriteConfirm(Empty("slot3")), "fresh slot saves directly");
            SaveSlotView corrupt = Empty("slot4");
            corrupt.corrupt = true;
            Assert.IsTrue(SaveLoadFormat.NeedsOverwriteConfirm(corrupt), "corrupt slot -> confirm");
            Assert.AreEqual("Slot 4 holds an unreadable save — this cannot be undone.", SaveLoadFormat.OverwriteMessage(corrupt));
            SaveSlotView noTime = Readable("slot1");
            noTime.timeText = "";
            Assert.AreEqual("Slot 1 holds a save — this cannot be undone.", SaveLoadFormat.OverwriteMessage(noTime));
            noTime.slotId = "autosave";
            Assert.AreEqual("Autosave holds a save — this cannot be undone.", SaveLoadFormat.OverwriteMessage(noTime), "Autosave label");
        }

        [Test]
        public void DetailText_EmptyAndCorruptNeverNull()
        {
            Assert.AreEqual("Empty slot.", SaveLoadFormat.DetailText(Empty("slot1")));
            SaveSlotView corrupt = Empty("slot2");
            corrupt.corrupt = true;
            Assert.IsTrue(SaveLoadFormat.DetailText(corrupt).StartsWith("Unreadable save.", System.StringComparison.Ordinal));
            Assert.IsNotNull(SaveLoadFormat.DetailText(default(SaveSlotView)));
        }
    }
}
#endif
