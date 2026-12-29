#if UNITY_EDITOR
// UNITY_EDITOR guard (same as PhoneTabsFormatTests): PauseMenuFormat lives in
// Scripts/Gameplay/Economy/PauseMenuFormat.cs (namespace Underlord.UI, assembly UL.Gameplay, BCL only).
// Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay assembly, so this
// file is compiled out there; Tools/WarRoomVerifier + Unity's EditMode Test Runner compile it in.
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure text tests for PauseMenuFormat (Esc pause menu: seven rows, ids, location, feedback, controls legend + controls page).</summary>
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
            // Controls row added: RowCount 6 -> 7; rows 0..5 keep their old indices, Controls is 6.
            Assert.AreEqual(7, PauseMenuFormat.RowCount);
            Assert.AreEqual(0, PauseMenuFormat.ResumeIndex);
            Assert.AreEqual(1, PauseMenuFormat.SaveIndex);
            Assert.AreEqual(2, PauseMenuFormat.LoadIndex);
            Assert.AreEqual(3, PauseMenuFormat.SettingsIndex);
            Assert.AreEqual(4, PauseMenuFormat.QuitToTitleIndex);
            Assert.AreEqual(5, PauseMenuFormat.QuitGameIndex);
            Assert.AreEqual(6, PauseMenuFormat.ControlsIndex);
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
            // Row 6: Controls (after Quit); the first six labels are unchanged.
            Assert.AreEqual("Controls", PauseMenuFormat.RowLabel(6));
            Assert.AreEqual(PauseMenuFormat.ControlsLabel, PauseMenuFormat.RowLabel(6));
            Assert.AreEqual("Resume", PauseMenuFormat.RowLabel(PauseMenuFormat.ResumeIndex));
            Assert.AreEqual("Save Game", PauseMenuFormat.RowLabel(PauseMenuFormat.SaveIndex));
            Assert.AreEqual("Load Game", PauseMenuFormat.RowLabel(PauseMenuFormat.LoadIndex));
            Assert.AreEqual("Settings", PauseMenuFormat.RowLabel(PauseMenuFormat.SettingsIndex));
            Assert.AreEqual("Return to Main Menu", PauseMenuFormat.RowLabel(PauseMenuFormat.QuitToTitleIndex));
            Assert.AreEqual("Quit", PauseMenuFormat.RowLabel(PauseMenuFormat.QuitGameIndex));
            Assert.AreEqual(7, PauseMenuFormat.RowCount);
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
            Assert.AreEqual("pause_controls", PauseMenuFormat.RowId(6));
            Assert.AreEqual(PauseMenuFormat.ControlsRowId, PauseMenuFormat.RowId(PauseMenuFormat.ControlsIndex));
            Assert.AreEqual(PauseMenuFormat.LoadRowId, PauseMenuFormat.RowId(PauseMenuFormat.LoadIndex));
            Assert.AreEqual(PauseMenuFormat.SettingsRowId, PauseMenuFormat.RowId(PauseMenuFormat.SettingsIndex));
            Assert.AreEqual("", PauseMenuFormat.RowId(-1));
            Assert.AreEqual("", PauseMenuFormat.RowId(7));
            Assert.AreEqual("", PauseMenuFormat.RowId(99));
        }

        [Test]
        public void Rows_OutOfRangeIsEmpty()
        {
            Assert.AreEqual("", PauseMenuFormat.RowLabel(-1));
            Assert.AreEqual("", PauseMenuFormat.RowLabel(6 + 1), "row 7 is out of range now that RowCount is 7");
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
            // Wrap with the 7-row pause menu (Quit 5 -> Controls 6 -> Resume 0 and back).
            Assert.AreEqual(6, PauseMenuFormat.NextIndex(5, 1, PauseMenuFormat.RowCount));
            Assert.AreEqual(0, PauseMenuFormat.NextIndex(6, 1, PauseMenuFormat.RowCount));
            Assert.AreEqual(6, PauseMenuFormat.NextIndex(0, -1, PauseMenuFormat.RowCount));
            Assert.AreEqual(5, PauseMenuFormat.NextIndex(6, -1, PauseMenuFormat.RowCount));
            Assert.AreEqual(6, PauseMenuFormat.NextIndex(0, 13, PauseMenuFormat.RowCount));
            Assert.AreEqual(6, PauseMenuFormat.NextIndex(6, 7, PauseMenuFormat.RowCount));
            Assert.AreEqual(0, PauseMenuFormat.NextIndex(6, 8, PauseMenuFormat.RowCount));
        }

        [Test]
        public void QuitGameConfirm_Copy()
        {
            Assert.AreEqual("Quit to desktop?", PauseMenuFormat.QuitGameConfirmTitle);
            Assert.AreEqual("Unsaved progress since your last save will be lost.", PauseMenuFormat.QuitGameConfirmMessage);
            Assert.AreEqual("Quit", PauseMenuFormat.QuitGameConfirmLabel);
            // Updated 6 -> 7 with the Controls row (the T-56 confirm copy itself is unchanged).
            Assert.AreEqual(7, PauseMenuFormat.RowCount, "RowCount 7 after adding Controls");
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

        // ------------------------------------------------------------------ Controls page (row 6)

        [Test]
        public void ControlsRow_LabelIndexId_AndExistingRowsUnchanged()
        {
            Assert.AreEqual("Controls", PauseMenuFormat.ControlsLabel);
            Assert.AreEqual(6, PauseMenuFormat.ControlsIndex);
            Assert.AreEqual("pause_controls", PauseMenuFormat.ControlsRowId);
            Assert.AreEqual(PauseMenuFormat.ControlsLabel, PauseMenuFormat.RowLabel(PauseMenuFormat.ControlsIndex));
            Assert.AreEqual(PauseMenuFormat.ControlsRowId, PauseMenuFormat.RowId(PauseMenuFormat.ControlsIndex));
            Assert.AreEqual(7, PauseMenuFormat.RowCount);

            // Resume..Quit keep indices 0..5 and the original labels; Controls is the last row.
            string[] expected = { "Resume", "Save Game", "Load Game", "Settings", "Return to Main Menu", "Quit", "Controls" };
            string[] expectedIds = { "pause_resume", "pause_save", "pause_load", "pause_settings", "pause_main_menu", "pause_quit", "pause_controls" };
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i], PauseMenuFormat.RowLabel(i), "label " + i);
                Assert.AreEqual(expectedIds[i], PauseMenuFormat.RowId(i), "id " + i);
            }
            // "Controls" fits the 520x52 pill on one line with room to spare.
            Assert.LessOrEqual(PauseMenuFormat.ControlsLabel.Length, 12, "short single-line row label");
        }

        [Test]
        public void ControlsPage_TitleAndBackCopy()
        {
            Assert.AreEqual("CONTROLS", PauseMenuFormat.ControlsPageTitle);
            Assert.IsFalse(string.IsNullOrEmpty(PauseMenuFormat.ControlsPageTitle));
            Assert.AreEqual("[Esc] / Back", PauseMenuFormat.ControlsPageBackLabel);
            Assert.IsTrue(PauseMenuFormat.ControlsPageBackLabel.Contains("Esc"), "back label names the Esc key");
            Assert.IsTrue(PauseMenuFormat.ControlsPageBackLabel.Contains("Back"), "back label says Back");
            Assert.AreEqual("#FFD27A", PauseMenuFormat.ControlsPageHeaderColorHex, "header tint mirrors UiKit.AmberHex");
        }

        [Test]
        public void ControlsPage_FiveGroupedSections_HeadersAndKeyRows()
        {
            Assert.AreEqual(5, PauseMenuFormat.ControlsPageSectionCount);
            string[] headers =
            {
                "MOVEMENT", "INTERACTION", "INVENTORY & MIXING", "MAP & PHONE", "SYSTEM / PAUSE"
            };
            string[] constants =
            {
                PauseMenuFormat.ControlsPageMovementHeader, PauseMenuFormat.ControlsPageInteractionHeader,
                PauseMenuFormat.ControlsPageInventoryHeader, PauseMenuFormat.ControlsPageMapHeader,
                PauseMenuFormat.ControlsPageSystemHeader
            };
            for (int i = 0; i < headers.Length; i++)
            {
                Assert.AreEqual(headers[i], constants[i], "header const " + i);
                Assert.AreEqual(headers[i], PauseMenuFormat.ControlsPageHeaderAt(i), "header " + i);
                PauseMenuFormat.ControlsSection section = PauseMenuFormat.ControlsPageSectionAt(i);
                Assert.AreEqual(headers[i], section.Header, "section header " + i);
                Assert.IsNotNull(section.Rows, "section rows not null " + i);
                Assert.Greater(section.Rows.Length, 0, "section " + headers[i] + " is not empty");
                for (int r = 0; r < section.Rows.Length; r++)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(section.Rows[r]), "row " + r + " of " + headers[i] + " not empty");
                    Assert.IsTrue(section.Rows[r].Contains("["), "row " + r + " of " + headers[i] + " names a key");
                    Assert.LessOrEqual(section.Rows[r].Length, PauseMenuFormat.ControlsPageMaxLineChars, "row fits line budget");
                }
                Assert.LessOrEqual(headers[i].Length, PauseMenuFormat.ControlsPageMaxHeaderChars, "header within budget");
                Assert.AreEqual(PauseMenuFormat.ControlsPageRowsAt(i), section.Rows, "ControlsPageRowsAt == section rows");
            }
            // First section reuses the pause legend's Movement row verbatim.
            Assert.AreEqual(PauseMenuFormat.LegendMovementRow, PauseMenuFormat.ControlsPageRowsAt(0)[0], "Movement row reused from the legend");
        }

        [Test]
        public void ControlsPage_PlainBody_ContainsEveryHeaderAndRowInOrder()
        {
            string body = PauseMenuFormat.ControlsPageText();
            Assert.IsFalse(string.IsNullOrEmpty(body), "controls page body not empty");
            int last = -1;
            for (int i = 0; i < PauseMenuFormat.ControlsPageSectionCount; i++)
            {
                string header = PauseMenuFormat.ControlsPageHeaderAt(i);
                int at = body.IndexOf(header, System.StringComparison.Ordinal);
                Assert.Greater(at, last, "header " + header + " present and in order");
                last = at;
                string[] rows = PauseMenuFormat.ControlsPageRowsAt(i);
                for (int r = 0; r < rows.Length; r++)
                {
                    Assert.IsTrue(body.Contains(rows[r]), "body lists row: " + rows[r]);
                }
                string sectionText = PauseMenuFormat.ControlsPageSectionTextAt(i);
                Assert.IsTrue(sectionText.StartsWith(header + "\n", System.StringComparison.Ordinal), "section text starts with its header line");
                Assert.IsTrue(body.Contains(sectionText), "body contains section " + i);
            }
            // Sections separated by a blank line; 5 sections -> 4 blank separators, 5 headers + 12 key rows = 21 lines.
            Assert.AreEqual(21, body.Split('\n').Length, "5 headers + 12 key rows + 4 blank lines");
            Assert.AreEqual(4, CountOf(body, "\n\n"), "one blank line between sections");
            Assert.AreEqual(body, PauseMenuFormat.ControlsPageText(), "stable + allocation-pure text");
        }

        [Test]
        public void ControlsPage_RichText_WrapsOnlyHeaders()
        {
            string plain = PauseMenuFormat.ControlsPageText();
            string rich = PauseMenuFormat.ControlsPageRichText();
            Assert.IsFalse(string.IsNullOrEmpty(rich), "rich body not empty");
            string open = "<color=" + PauseMenuFormat.ControlsPageHeaderColorHex + "><b>";
            for (int i = 0; i < PauseMenuFormat.ControlsPageSectionCount; i++)
            {
                string header = PauseMenuFormat.ControlsPageHeaderAt(i);
                Assert.IsTrue(rich.Contains(open + header + "</b></color>"), "header wrapped amber+bold: " + header);
                string[] rows = PauseMenuFormat.ControlsPageRowsAt(i);
                for (int r = 0; r < rows.Length; r++)
                    Assert.IsTrue(rich.Contains(rows[r]), "rich body keeps row " + rows[r]);
            }
            // Stripping the tags gives the plain body back (headers stay uppercase words, not colour-only).
            string stripped = rich.Replace(open, "").Replace("</b></color>", "");
            Assert.AreEqual(plain, stripped, "rich text minus tags == plain body");
            Assert.AreEqual(5, CountOf(rich, open), "exactly the five headers are tinted");
        }

        [Test]
        public void ControlsPage_Keys_RealHotkeysCoverLegend()
        {
            string body = PauseMenuFormat.ControlsPageText();
            string[] keys =
            {
                "[WASD] Move", "[Shift] Sprint", "[E] Interact", "[I] Bag", "[Tab] Phone", "[M] Map", "[R] War Room",
                "[J] Charter", "[O] Contacts", "[K] Clipboard", "[V] Reading", "[Esc] Pause", "hold [X] pour", "tap [S] shake"
            };
            for (int i = 0; i < keys.Length; i++)
            {
                Assert.IsTrue(body.Contains(keys[i]), "controls page lists " + keys[i]);
                Assert.IsTrue(PauseMenuFormat.ControlsLegend.Contains(keys[i]), "legend still lists " + keys[i]);
            }
            Assert.IsTrue(body.Contains("[1-4] Dialogue choice"), "dialogue choice keys");
            Assert.IsTrue(body.Contains("[1-7] jump"), "phone tab number jump");
            Assert.IsTrue(body.Contains("[Enter] travel") && body.Contains("[C] city"), "map travel + city view");
            Assert.IsTrue(body.Contains("[Esc] Back from this page"), "back row on the page");
            Assert.IsFalse(body.Contains("hold [S]"), "shake is still a tap, not a hold");
            Assert.AreEqual(64, PauseMenuFormat.ControlsPageMaxLineChars, "controls page line budget");
        }

        [Test]
        public void ControlsPage_OutOfRange_IsEmpty_NeverThrows()
        {
            Assert.AreEqual("", PauseMenuFormat.ControlsPageHeaderAt(-1));
            Assert.AreEqual("", PauseMenuFormat.ControlsPageHeaderAt(5));
            Assert.AreEqual("", PauseMenuFormat.ControlsPageHeaderAt(99));
            Assert.AreEqual("", PauseMenuFormat.ControlsPageSectionTextAt(-1));
            Assert.AreEqual("", PauseMenuFormat.ControlsPageSectionTextAt(5));
            Assert.IsNotNull(PauseMenuFormat.ControlsPageRowsAt(-1));
            Assert.AreEqual(0, PauseMenuFormat.ControlsPageRowsAt(-1).Length);
            Assert.AreEqual(0, PauseMenuFormat.ControlsPageRowsAt(5).Length);
            PauseMenuFormat.ControlsSection bad = PauseMenuFormat.ControlsPageSectionAt(99);
            Assert.AreEqual("", bad.Header);
            Assert.IsNotNull(bad.Rows);
            Assert.AreEqual(0, bad.Rows.Length);
            PauseMenuFormat.ControlsSection empty = new PauseMenuFormat.ControlsSection(null, null);
            Assert.AreEqual("", empty.Header);
            Assert.IsNotNull(empty.Rows);
        }

        private static int CountOf(string text, string token)
        {
            int count = 0, at = 0;
            while ((at = text.IndexOf(token, at, System.StringComparison.Ordinal)) >= 0)
            {
                count++;
                at += token.Length;
            }
            return count;
        }
    }
}
#endif
