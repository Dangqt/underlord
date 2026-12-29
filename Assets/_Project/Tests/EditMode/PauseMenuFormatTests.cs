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
        public void ControlsLegend_Copy_Keys_AndFit()
        {
            // Two short muted lines under the feedback band (PAUSE_Controls, 17 px, 640 px box).
            // [I] Bag = the Inventory screen ("DUFFEL BAG", InventoryHotkey.toggleKey); the redundant
            // "[Esc] Pause" token was dropped to keep the legend at two lines <= 80 chars (Esc is
            // on the pause Hint line: "[W/S] select · [Enter] confirm · [Esc] resume").
            Assert.AreEqual("[E] Interact · [I] Bag · [Tab] Phone · [M] Map · [R] War Room · [J] Charter", PauseMenuFormat.ControlsLine1);
            Assert.AreEqual("[O] Contacts · [K] Clipboard · [V] Reading · Still: hold [X] pour, tap [S] shake", PauseMenuFormat.ControlsLine2);
            Assert.AreEqual(PauseMenuFormat.ControlsLine1 + "\n" + PauseMenuFormat.ControlsLine2, PauseMenuFormat.ControlsLegend);
            Assert.AreEqual(2, PauseMenuFormat.ControlsLegend.Split('\n').Length, "exactly two legend lines");
            // Every listed key is a real world hotkey in code; Pour is a hold, Shake is a tap (never "hold [S]").
            string[] keys = { "[E] Interact", "[I] Bag", "[Tab] Phone", "[M] Map", "[R] War Room", "[J] Charter", "[O] Contacts",
                              "[K] Clipboard", "[V] Reading", "hold [X] pour", "tap [S] shake" };
            for (int i = 0; i < keys.Length; i++)
            {
                Assert.IsTrue(PauseMenuFormat.ControlsLegend.Contains(keys[i]), "legend lists " + keys[i]);
            }
            Assert.IsFalse(PauseMenuFormat.ControlsLegend.Contains("hold [S]"), "shake is a tap, not a hold");
            // Fit budget: <= 80 chars per line (measured 590.5 px / 564.0 px in Arial 17 regular <= 640 px box).
            Assert.LessOrEqual(PauseMenuFormat.ControlsLine1.Length, PauseMenuFormat.ControlsMaxLineChars);
            Assert.LessOrEqual(PauseMenuFormat.ControlsLine2.Length, PauseMenuFormat.ControlsMaxLineChars);
            Assert.AreEqual(80, PauseMenuFormat.ControlsMaxLineChars);
        }
    }
}
#endif
