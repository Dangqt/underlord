#if UNITY_EDITOR
// UNITY_EDITOR guard (same as PhoneTabsFormatTests): PauseMenuFormat lives in
// Scripts/Gameplay/Economy/PauseMenuFormat.cs (namespace Underlord.UI, assembly UL.Gameplay, BCL only).
// Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay assembly, so this
// file is compiled out there; Tools/WarRoomVerifier + Unity's EditMode Test Runner compile it in.
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure text tests for PauseMenuFormat (Esc pause menu: six rows, ids, location, feedback).</summary>
    [TestFixture]
    public class PauseMenuFormatTests
    {
        [Test]
        public void KickerCopy()
        {
            Assert.AreEqual("PAUSED", PauseMenuFormat.Kicker);
        }

        [Test]
        public void TitleCopy()
        {
            Assert.AreEqual("Take a breath.", PauseMenuFormat.Title);
        }

        [Test]
        public void HintCopy()
        {
            Assert.AreEqual("[W/S] select · [Enter] confirm · [Esc] resume", PauseMenuFormat.Hint);
        }

        [Test]
        public void Rows_CountAndIndices()
        {
            Assert.AreEqual(6, PauseMenuFormat.RowCount);
            Assert.AreEqual(0, PauseMenuFormat.ResumeIndex);
            Assert.AreEqual(1, PauseMenuFormat.SaveIndex);
            Assert.AreEqual(2, PauseMenuFormat.LoadIndex);
            Assert.AreEqual(3, PauseMenuFormat.SettingsIndex);
            Assert.AreEqual(4, PauseMenuFormat.QuitToTitleIndex);
            Assert.AreEqual(5, PauseMenuFormat.QuitGameIndex);
        }

        [Test]
        public void Rows_Labels()
        {
            Assert.AreEqual("Resume", PauseMenuFormat.RowLabel(0));
            Assert.AreEqual(PauseMenuFormat.ResumeLabel, PauseMenuFormat.RowLabel(0));
            Assert.AreEqual("Save Game", PauseMenuFormat.RowLabel(1));
            Assert.AreEqual(PauseMenuFormat.SaveLabel, PauseMenuFormat.RowLabel(1));
            Assert.AreEqual("Load Game", PauseMenuFormat.RowLabel(2));
            Assert.AreEqual(PauseMenuFormat.LoadLabel, PauseMenuFormat.RowLabel(2));
            Assert.AreEqual("Settings", PauseMenuFormat.RowLabel(3));
            Assert.AreEqual(PauseMenuFormat.SettingsLabel, PauseMenuFormat.RowLabel(3));
            Assert.AreEqual("Return to Main Menu", PauseMenuFormat.RowLabel(4));
            Assert.AreEqual(PauseMenuFormat.QuitToTitleLabel, PauseMenuFormat.RowLabel(4));
            Assert.AreEqual("Quit", PauseMenuFormat.RowLabel(5));
            Assert.AreEqual(PauseMenuFormat.QuitGameLabel, PauseMenuFormat.RowLabel(5));
        }

        [Test]
        public void Rows_Ids()
        {
            Assert.AreEqual("pause_resume", PauseMenuFormat.RowId(0));
            Assert.AreEqual("pause_save", PauseMenuFormat.RowId(1));
            Assert.AreEqual("pause_load", PauseMenuFormat.RowId(2));
            Assert.AreEqual("pause_settings", PauseMenuFormat.RowId(3));
            Assert.AreEqual("pause_main_menu", PauseMenuFormat.RowId(4));
            Assert.AreEqual("pause_quit", PauseMenuFormat.RowId(5));
            Assert.AreEqual(PauseMenuFormat.LoadRowId, PauseMenuFormat.RowId(PauseMenuFormat.LoadIndex));
            Assert.AreEqual(PauseMenuFormat.SettingsRowId, PauseMenuFormat.RowId(PauseMenuFormat.SettingsIndex));
            Assert.AreEqual("", PauseMenuFormat.RowId(-1));
            Assert.AreEqual("", PauseMenuFormat.RowId(6));
        }

        [Test]
        public void Rows_OutOfRangeIsEmpty()
        {
            Assert.AreEqual("", PauseMenuFormat.RowLabel(-1));
            Assert.AreEqual("", PauseMenuFormat.RowLabel(6));
            Assert.AreEqual("", PauseMenuFormat.RowLabel(99));
        }

        [Test]
        public void Rows_UnavailableFeedbackCopy()
        {
            Assert.AreEqual("No saves yet.", PauseMenuFormat.NoSavesLine);
            Assert.AreEqual("Settings unavailable.", PauseMenuFormat.SettingsUnavailableLine);
        }

        [Test]
        public void HourText_TwoDigitHours()
        {
            Assert.AreEqual("00:00", PauseMenuFormat.HourText(0));
            Assert.AreEqual("07:00", PauseMenuFormat.HourText(7));
            Assert.AreEqual("14:00", PauseMenuFormat.HourText(14));
            Assert.AreEqual("23:00", PauseMenuFormat.HourText(23));
        }

        [Test]
        public void HourText_WrapsMod24()
        {
            Assert.AreEqual("00:00", PauseMenuFormat.HourText(24));
            Assert.AreEqual("23:00", PauseMenuFormat.HourText(-1));
            Assert.AreEqual("01:00", PauseMenuFormat.HourText(25));
        }

        [Test]
        public void LocationLine_WithCity()
        {
            Assert.AreEqual("Day 3 · 14:00 · Ashford", PauseMenuFormat.LocationLine(3, 14, "Ashford"));
            Assert.AreEqual("Day 2 · 09:00 · Red Mesa", PauseMenuFormat.LocationLine(2, 9, "Red Mesa"));
        }

        [Test]
        public void LocationLine_WithoutCityAndTrims()
        {
            Assert.AreEqual("Day 1 · 07:00", PauseMenuFormat.LocationLine(1, 7, ""));
            Assert.AreEqual("Day 1 · 07:00", PauseMenuFormat.LocationLine(1, 7, null));
            Assert.AreEqual("Day 1 · 00:00", PauseMenuFormat.LocationLine(0, 0, null));
            Assert.AreEqual("Day 2 · 09:00 · Ashford", PauseMenuFormat.LocationLine(2, 9, "  Ashford  "));
        }

        [Test]
        public void SavedLine_Formats()
        {
            Assert.AreEqual("Saved · Day 3, 14:00", PauseMenuFormat.SavedLine(3, 14));
            Assert.AreEqual("Saved · Day 1, 07:00", PauseMenuFormat.SavedLine(1, 7));
            Assert.AreEqual("Saved · Day 10, 00:00", PauseMenuFormat.SavedLine(10, 0));
        }

        [Test]
        public void SaveFailedLine_FormatsError()
        {
            Assert.AreEqual("Save failed — disk full", PauseMenuFormat.SaveFailedLine("disk full"));
            Assert.AreEqual("Save failed — access denied", PauseMenuFormat.SaveFailedLine("  access denied "));
        }

        [Test]
        public void SaveFailedLine_EmptyFallsBack()
        {
            Assert.AreEqual("Save failed — unknown error", PauseMenuFormat.SaveFailedLine(""));
            Assert.AreEqual("Save failed — unknown error", PauseMenuFormat.SaveFailedLine(null));
            Assert.AreEqual("Save failed — unknown error", PauseMenuFormat.SaveFailedLine("   "));
        }

        [Test]
        public void NextIndex_WrapsForwardAndBack()
        {
            Assert.AreEqual(1, PauseMenuFormat.NextIndex(0, 1, 6));
            Assert.AreEqual(0, PauseMenuFormat.NextIndex(5, 1, 6));
            Assert.AreEqual(5, PauseMenuFormat.NextIndex(0, -1, 6));
            Assert.AreEqual(4, PauseMenuFormat.NextIndex(1, -3, 6));
            Assert.AreEqual(3, PauseMenuFormat.NextIndex(0, 99, 6));
            Assert.AreEqual(3, PauseMenuFormat.NextIndex(0, 99, 4));
            Assert.AreEqual(5, PauseMenuFormat.NextIndex(0, -1, 6));
            Assert.AreEqual(1, PauseMenuFormat.NextIndex(5, 2, 6));
            Assert.AreEqual(0, PauseMenuFormat.NextIndex(0, 0, 6));
        }

        [Test]
        public void QuitGameConfirm_Copy()
        {
            Assert.AreEqual("Quit to desktop?", PauseMenuFormat.QuitGameConfirmTitle);
            Assert.AreEqual("Unsaved progress since your last save will be lost.", PauseMenuFormat.QuitGameConfirmMessage);
            Assert.AreEqual("Quit", PauseMenuFormat.QuitGameConfirmLabel);
            Assert.AreEqual(6, PauseMenuFormat.RowCount, "rows unchanged by the T-56 confirm");
        }

        [Test]
        public void NextIndex_NonPositiveCountIsZero()
        {
            Assert.AreEqual(0, PauseMenuFormat.NextIndex(2, 1, 0));
            Assert.AreEqual(0, PauseMenuFormat.NextIndex(2, 1, -3));
        }

        [Test]
        public void ControlsLegend_Sections_Copy_AndOrder()
        {
            // AAA Wave 5: sectioned two-column legend (5 aligned lines). Stable reading order:
            // Movement -> Interact -> Menus -> Screens -> Extras. Every key is a real world hotkey.
            Assert.AreEqual(5, PauseMenuFormat.LegendSectionCount, "five sections");
            Assert.AreEqual("MOVEMENT", PauseMenuFormat.LegendMovementHeader);
            Assert.AreEqual("[WASD] Move · [Shift] Sprint", PauseMenuFormat.LegendMovementRow);
            Assert.AreEqual("INTERACT", PauseMenuFormat.LegendInteractHeader);
            Assert.AreEqual("[E] Interact · [I] Bag · [Tab] Phone", PauseMenuFormat.LegendInteractRow);
            Assert.AreEqual("MENUS", PauseMenuFormat.LegendMenusHeader);
            Assert.AreEqual("[M] Map · [R] War Room · [J] Charter", PauseMenuFormat.LegendMenusRow);
            Assert.AreEqual("SCREENS", PauseMenuFormat.LegendScreensHeader);
            Assert.AreEqual("[O] Contacts · [K] Clipboard · [V] Reading", PauseMenuFormat.LegendScreensRow);
            Assert.AreEqual("EXTRAS", PauseMenuFormat.LegendExtrasHeader);
            Assert.AreEqual("[Esc] Pause · Still: hold [X] pour, tap [S] shake", PauseMenuFormat.LegendExtrasRow);

            Assert.AreEqual("MOVEMENT\nINTERACT\nMENUS\nSCREENS\nEXTRAS", PauseMenuFormat.LegendHeaders);
            Assert.AreEqual(PauseMenuFormat.LegendHeaders, string.Join("\n", new string[]
            {
                PauseMenuFormat.LegendHeaderAt(0), PauseMenuFormat.LegendHeaderAt(1), PauseMenuFormat.LegendHeaderAt(2),
                PauseMenuFormat.LegendHeaderAt(3), PauseMenuFormat.LegendHeaderAt(4)
            }));
            Assert.AreEqual(PauseMenuFormat.LegendEntries, string.Join("\n", new string[]
            {
                PauseMenuFormat.LegendRowTextAt(0), PauseMenuFormat.LegendRowTextAt(1), PauseMenuFormat.LegendRowTextAt(2),
                PauseMenuFormat.LegendRowTextAt(3), PauseMenuFormat.LegendRowTextAt(4)
            }));
            Assert.AreEqual(5, PauseMenuFormat.LegendHeaders.Split('\n').Length, "five header lines");
            Assert.AreEqual(5, PauseMenuFormat.LegendEntries.Split('\n').Length, "five entry lines");
            Assert.AreEqual(5, PauseMenuFormat.ControlsLegend.Split('\n').Length, "five combined lines");
            Assert.AreEqual(PauseMenuFormat.ControlsLegend, PauseMenuFormat.LegendSections(), "LegendSections() == ControlsLegend");
        }

        [Test]
        public void ControlsLegend_RowStruct_LineAt_AndOutOfRange()
        {
            PauseMenuFormat.LegendRow row = PauseMenuFormat.LegendRowAt(0);
            Assert.AreEqual("MOVEMENT", row.Header);
            Assert.AreEqual("[WASD] Move · [Shift] Sprint", row.Keys);
            row = PauseMenuFormat.LegendRowAt(4);
            Assert.AreEqual("EXTRAS", row.Header);
            Assert.AreEqual(PauseMenuFormat.LegendExtrasRow, row.Keys);
            Assert.AreEqual("MOVEMENT  [WASD] Move · [Shift] Sprint", PauseMenuFormat.LegendLineAt(0));
            Assert.AreEqual("SCREENS  [O] Contacts · [K] Clipboard · [V] Reading", PauseMenuFormat.LegendLineAt(3));
            Assert.AreEqual("EXTRAS  " + PauseMenuFormat.LegendExtrasRow, PauseMenuFormat.LegendLineAt(4));
            Assert.AreEqual(PauseMenuFormat.LegendMovementHeader + "  " + PauseMenuFormat.LegendMovementRow + "\n"
                + PauseMenuFormat.LegendInteractHeader + "  " + PauseMenuFormat.LegendInteractRow + "\n"
                + PauseMenuFormat.LegendMenusHeader + "  " + PauseMenuFormat.LegendMenusRow + "\n"
                + PauseMenuFormat.LegendScreensHeader + "  " + PauseMenuFormat.LegendScreensRow + "\n"
                + PauseMenuFormat.LegendExtrasHeader + "  " + PauseMenuFormat.LegendExtrasRow, PauseMenuFormat.ControlsLegend);

            // Out of range: empty strings, never throws.
            PauseMenuFormat.LegendRow bad = PauseMenuFormat.LegendRowAt(-1);
            Assert.AreEqual("", bad.Header);
            Assert.AreEqual("", bad.Keys);
            bad = PauseMenuFormat.LegendRowAt(5);
            Assert.AreEqual("", bad.Header);
            Assert.AreEqual("", bad.Keys);
            Assert.AreEqual("", PauseMenuFormat.LegendHeaderAt(-1));
            Assert.AreEqual("", PauseMenuFormat.LegendHeaderAt(99));
            Assert.AreEqual("", PauseMenuFormat.LegendRowTextAt(5));
            Assert.AreEqual("", PauseMenuFormat.LegendLineAt(-3));
            Assert.AreEqual("", PauseMenuFormat.LegendLineAt(5));
        }

        [Test]
        public void ControlsLegend_Keys_Readable_AndFit()
        {
            // Every listed key is a real world hotkey in code; Pour is a hold, Shake is a tap.
            string entries = PauseMenuFormat.LegendEntries;
            string legend = PauseMenuFormat.ControlsLegend;
            string[] keys = { "[WASD] Move", "[Shift] Sprint", "[E] Interact", "[I] Bag", "[Tab] Phone", "[M] Map", "[R] War Room",
                              "[J] Charter", "[O] Contacts", "[K] Clipboard", "[V] Reading", "[Esc] Pause", "hold [X] pour", "tap [S] shake" };
            for (int i = 0; i < keys.Length; i++)
            {
                Assert.IsTrue(entries.Contains(keys[i]), "entries list " + keys[i]);
                Assert.IsTrue(legend.Contains(keys[i]), "combined legend lists " + keys[i]);
            }
            Assert.IsTrue(PauseMenuFormat.LegendExtrasRow.StartsWith("[Esc] Pause", System.StringComparison.Ordinal), "[Esc] Pause leads Extras");
            Assert.IsFalse(legend.Contains("hold [S]"), "shake is a tap, not a hold");
            Assert.IsFalse(legend.Contains("[Q") && legend.Contains("Q/Tab"), "no invented Q/Tab key cap");

            // Fit budget: entries <= 52 chars, combined lines <= 64 chars (entries column 420 px,
            // widest row 326.7 px in Arial 16 regular; header column 100 px, widest 92.5 px bold).
            string[] rows = entries.Split('\n');
            string[] lines = legend.Split('\n');
            Assert.AreEqual(5, rows.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                Assert.LessOrEqual(rows[i].Length, PauseMenuFormat.LegendMaxEntryChars, "entry " + i + " within char budget");
                Assert.LessOrEqual(lines[i].Length, PauseMenuFormat.LegendMaxLineChars, "line " + i + " within char budget");
            }
            Assert.AreEqual(64, PauseMenuFormat.LegendMaxLineChars);
            Assert.AreEqual(52, PauseMenuFormat.LegendMaxEntryChars);
            Assert.AreEqual(49, PauseMenuFormat.LegendExtrasRow.Length, "longest row is 49 chars");
            Assert.AreEqual(57, PauseMenuFormat.LegendLineAt(4).Length, "longest combined line is 57 chars");
            Assert.AreEqual("[W/S] select · [Enter] confirm · [Esc] resume", PauseMenuFormat.Hint, "pause hint unchanged");
        }
    }
}
#endif
