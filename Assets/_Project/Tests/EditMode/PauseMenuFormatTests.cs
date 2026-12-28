#if UNITY_EDITOR
// UNITY_EDITOR guard (same as PhoneTabsFormatTests): PauseMenuFormat lives in
// Scripts/Gameplay/Economy/PauseMenuFormat.cs (namespace Underlord.UI, assembly UL.Gameplay, BCL only).
// Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay assembly, so this
// file is compiled out there; Tools/WarRoomVerifier + Unity's EditMode Test Runner compile it in.
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure text tests for PauseMenuFormat (Esc pause menu: rows, location, save feedback).</summary>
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
            Assert.AreEqual("[W/S] Select · [Enter] Confirm · [Esc] Resume", PauseMenuFormat.Hint);
        }

        [Test]
        public void Rows_CountAndIndices()
        {
            Assert.AreEqual(4, PauseMenuFormat.RowCount);
            Assert.AreEqual(0, PauseMenuFormat.ResumeIndex);
            Assert.AreEqual(1, PauseMenuFormat.SaveIndex);
            Assert.AreEqual(2, PauseMenuFormat.QuitToTitleIndex);
            Assert.AreEqual(3, PauseMenuFormat.QuitGameIndex);
        }

        [Test]
        public void Rows_Labels()
        {
            Assert.AreEqual("Resume", PauseMenuFormat.RowLabel(0));
            Assert.AreEqual(PauseMenuFormat.ResumeLabel, PauseMenuFormat.RowLabel(0));
            Assert.AreEqual("Save Game", PauseMenuFormat.RowLabel(1));
            Assert.AreEqual(PauseMenuFormat.SaveLabel, PauseMenuFormat.RowLabel(1));
            Assert.AreEqual("Quit to Title", PauseMenuFormat.RowLabel(2));
            Assert.AreEqual(PauseMenuFormat.QuitToTitleLabel, PauseMenuFormat.RowLabel(2));
            Assert.AreEqual("Quit Game", PauseMenuFormat.RowLabel(3));
            Assert.AreEqual(PauseMenuFormat.QuitGameLabel, PauseMenuFormat.RowLabel(3));
        }

        [Test]
        public void Rows_OutOfRangeIsEmpty()
        {
            Assert.AreEqual("", PauseMenuFormat.RowLabel(-1));
            Assert.AreEqual("", PauseMenuFormat.RowLabel(4));
            Assert.AreEqual("", PauseMenuFormat.RowLabel(99));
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
            Assert.AreEqual(1, PauseMenuFormat.NextIndex(0, 1, 4));
            Assert.AreEqual(0, PauseMenuFormat.NextIndex(3, 1, 4));
            Assert.AreEqual(3, PauseMenuFormat.NextIndex(0, -1, 4));
            Assert.AreEqual(2, PauseMenuFormat.NextIndex(1, -3, 4));
            Assert.AreEqual(3, PauseMenuFormat.NextIndex(0, 99, 4));
            Assert.AreEqual(0, PauseMenuFormat.NextIndex(0, 0, 4));
        }

        [Test]
        public void NextIndex_NonPositiveCountIsZero()
        {
            Assert.AreEqual(0, PauseMenuFormat.NextIndex(2, 1, 0));
            Assert.AreEqual(0, PauseMenuFormat.NextIndex(2, 1, -3));
        }
    }
}
#endif
