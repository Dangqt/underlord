#if UNITY_EDITOR
// UNITY_EDITOR guard (same as PauseMenuFormatTests): TitleFormat lives in
// Scripts/Gameplay/Economy/TitleFormat.cs (namespace Underlord.UI, UL.Gameplay assembly; BCL only —
// moved from Scripts/UI/ in Phase 1 so UL.Tests.EditMode, which references UL.Core + UL.Gameplay only,
// can reference it). Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay
// assembly, so this file is compiled out there; Tools/WarRoomVerifier + Unity's EditMode Test Runner
// compile it in.
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure tests for TitleFormat (title main menu: 5 rows, tones, availability, hints).</summary>
    [TestFixture]
    public class TitleFormatTests
    {
        [Test]
        public void WordmarkCopy()
        {
            Assert.AreEqual("UNDERLORD", TitleFormat.Title);
            Assert.AreEqual("A HEARTLAND CRIME STORY", TitleFormat.Kicker);
            Assert.AreEqual("THE RETURN", TitleFormat.Subtitle);
            Assert.AreEqual("Twenty years gone. The corridor is still for sale.", TitleFormat.Tagline);
            Assert.AreEqual("THE RETURN\nTwenty years gone. The corridor is still for sale.", TitleFormat.TaglineLines);
        }

        [Test]
        public void Rows_CountAndIndices()
        {
            Assert.AreEqual(5, TitleFormat.RowCount);
            Assert.AreEqual(0, TitleFormat.ContinueIndex);
            Assert.AreEqual(1, TitleFormat.NewGameIndex);
            Assert.AreEqual(2, TitleFormat.LoadIndex);
            Assert.AreEqual(3, TitleFormat.SettingsIndex);
            Assert.AreEqual(4, TitleFormat.QuitIndex);
        }

        [Test]
        public void Rows_Labels()
        {
            Assert.AreEqual("CONTINUE", TitleFormat.RowLabel(0));
            Assert.AreEqual("NEW GAME", TitleFormat.RowLabel(1));
            Assert.AreEqual("LOAD", TitleFormat.RowLabel(2));
            Assert.AreEqual("SETTINGS", TitleFormat.RowLabel(3));
            Assert.AreEqual("QUIT", TitleFormat.RowLabel(4));
            Assert.AreEqual(TitleFormat.ContinueLabel, TitleFormat.RowLabel(0));
            Assert.AreEqual(TitleFormat.NewGameLabel, TitleFormat.RowLabel(1));
            Assert.AreEqual(TitleFormat.LoadLabel, TitleFormat.RowLabel(2));
            Assert.AreEqual(TitleFormat.SettingsLabel, TitleFormat.RowLabel(3));
            Assert.AreEqual(TitleFormat.QuitLabel, TitleFormat.RowLabel(4));
        }

        [Test]
        public void Rows_LegacyAliasesMatchRows()
        {
            Assert.AreEqual(TitleFormat.RowLabel(TitleFormat.ContinueIndex), TitleFormat.Continue);
            Assert.AreEqual(TitleFormat.RowLabel(TitleFormat.NewGameIndex), TitleFormat.NewGame);
            Assert.AreEqual(TitleFormat.NewGame, TitleFormat.EnterAshford);
            Assert.AreEqual(TitleFormat.RowLabel(TitleFormat.LoadIndex), TitleFormat.Load);
            Assert.AreEqual(TitleFormat.RowLabel(TitleFormat.SettingsIndex), TitleFormat.Settings);
            Assert.AreEqual(TitleFormat.RowLabel(TitleFormat.QuitIndex), TitleFormat.Quit);
        }

        [Test]
        public void Rows_Ids()
        {
            Assert.AreEqual("title_continue", TitleFormat.RowId(0));
            Assert.AreEqual("title_new_game", TitleFormat.RowId(1));
            Assert.AreEqual("title_load", TitleFormat.RowId(2));
            Assert.AreEqual("title_settings", TitleFormat.RowId(3));
            Assert.AreEqual("title_quit", TitleFormat.RowId(4));
            Assert.AreEqual(TitleFormat.LoadRowId, TitleFormat.RowId(TitleFormat.LoadIndex));
            Assert.AreEqual(TitleFormat.SettingsRowId, TitleFormat.RowId(TitleFormat.SettingsIndex));
            Assert.AreEqual("", TitleFormat.RowId(-1));
            Assert.AreEqual("", TitleFormat.RowId(5));
        }

        [Test]
        public void Rows_NodeNames()
        {
            Assert.AreEqual("TITLE_Row_1", TitleFormat.RowNodeName(0));
            Assert.AreEqual("TITLE_Row_5", TitleFormat.RowNodeName(4));
            Assert.AreEqual("TITLE_Row_1_Label", TitleFormat.RowLabelNodeName(0));
            Assert.AreEqual("TITLE_Row_5_Label", TitleFormat.RowLabelNodeName(4));
            Assert.AreEqual("", TitleFormat.RowNodeName(-1));
            Assert.AreEqual("", TitleFormat.RowNodeName(5));
            Assert.AreEqual("", TitleFormat.RowLabelNodeName(5));
            Assert.AreEqual("TITLE_Feedback", TitleFormat.FeedbackNodeName);
        }

        [Test]
        public void Rows_SelectionMarker()
        {
            Assert.AreEqual("CONTINUE", TitleFormat.RowLine(0, false));
            Assert.AreEqual("> CONTINUE", TitleFormat.RowLine(0, true));
            Assert.AreEqual("> QUIT", TitleFormat.RowLine(4, true));
            Assert.AreEqual("", TitleFormat.RowLine(5, true));
            Assert.AreEqual("", TitleFormat.RowLine(-1, false));
        }

        [Test]
        public void Rows_Enabled()
        {
            Assert.IsFalse(TitleFormat.RowEnabled(TitleFormat.ContinueIndex, false), "Continue disabled without a save");
            Assert.IsTrue(TitleFormat.RowEnabled(TitleFormat.ContinueIndex, true), "Continue enabled with a save");
            Assert.IsTrue(TitleFormat.RowEnabled(TitleFormat.NewGameIndex, false));
            Assert.IsTrue(TitleFormat.RowEnabled(TitleFormat.LoadIndex, false));
            Assert.IsTrue(TitleFormat.RowEnabled(TitleFormat.SettingsIndex, false));
            Assert.IsTrue(TitleFormat.RowEnabled(TitleFormat.QuitIndex, false));
            Assert.IsFalse(TitleFormat.RowEnabled(-1, true));
            Assert.IsFalse(TitleFormat.RowEnabled(5, true));
        }

        [Test]
        public void Rows_Tones()
        {
            Assert.AreEqual(TitleRowTone.Primary, TitleFormat.ToneOf(TitleFormat.ContinueIndex, false, true), "Continue primary with a save");
            Assert.AreEqual(TitleRowTone.Primary, TitleFormat.ToneOf(TitleFormat.NewGameIndex, false, true), "New Game primary");
            Assert.AreEqual(TitleRowTone.Normal, TitleFormat.ToneOf(TitleFormat.LoadIndex, false, true));
            Assert.AreEqual(TitleRowTone.Normal, TitleFormat.ToneOf(TitleFormat.SettingsIndex, false, true));
            Assert.AreEqual(TitleRowTone.Normal, TitleFormat.ToneOf(TitleFormat.QuitIndex, false, true));
            Assert.AreEqual(TitleRowTone.Selected, TitleFormat.ToneOf(TitleFormat.NewGameIndex, true, true), "selected beats primary");
            Assert.AreEqual(TitleRowTone.Selected, TitleFormat.ToneOf(TitleFormat.QuitIndex, true, true));
            Assert.AreEqual(TitleRowTone.Disabled, TitleFormat.ToneOf(TitleFormat.ContinueIndex, false, false), "Continue disabled without a save");
            Assert.AreEqual(TitleRowTone.Disabled, TitleFormat.ToneOf(TitleFormat.ContinueIndex, true, false), "disabled beats selected");
            Assert.AreEqual(TitleRowTone.Normal, TitleFormat.ToneOf(-1, false, true));
            Assert.AreEqual(TitleRowTone.Normal, TitleFormat.ToneOf(9, false, true));
        }

        [Test]
        public void Hints_AndCredit()
        {
            Assert.AreEqual("[W/S] select · [Enter] confirm · [C] Credits · [Esc] Quit", TitleFormat.Hint);
            Assert.AreEqual("[C] Credits", TitleFormat.CreditsKeyLabel);
            Assert.IsTrue(TitleFormat.Hint.Contains(TitleFormat.CreditsKeyLabel), "hint names the [C] Credits key");
            Assert.AreEqual(TitleFormat.Hint, TitleFormat.HintButtonsOnly);
            Assert.AreEqual(TitleFormat.Hint, TitleFormat.HintFor(true));
            Assert.AreEqual(TitleFormat.Hint, TitleFormat.HintFor(false));
            Assert.AreEqual("UNDERLORD · v3.3 · a Heartland story", TitleFormat.Credit);
        }

        [Test]
        public void AvailabilityAndFeedbackCopy()
        {
            Assert.AreEqual("", TitleFormat.AvailabilityLine(true));
            Assert.AreEqual("No saves yet.", TitleFormat.AvailabilityLine(false));
            Assert.AreEqual("No saves yet.", TitleFormat.NoSavesLine);
            Assert.AreEqual("Settings unavailable.", TitleFormat.SettingsUnavailableLine);
            Assert.AreEqual("Load unavailable.", TitleFormat.LoadUnavailableLine);
        }

        [Test]
        public void LegacyHasSaveLabel()
        {
            Assert.AreEqual("CONTINUE", TitleFormat.HasSaveLabel(true));
            Assert.AreEqual("NEW GAME", TitleFormat.HasSaveLabel(false));
            Assert.AreEqual(TitleFormat.RowLabel(TitleFormat.ContinueIndex), TitleFormat.HasSaveLabel(true));
            Assert.AreEqual(TitleFormat.RowLabel(TitleFormat.NewGameIndex), TitleFormat.HasSaveLabel(false));
        }

        [Test]
        public void LoadFailedLine_Formats()
        {
            Assert.AreEqual("Load failed — unreadable", TitleFormat.LoadFailedLine("unreadable"));
            Assert.AreEqual("Load failed — unknown error", TitleFormat.LoadFailedLine(""));
            Assert.AreEqual("Load failed — unknown error", TitleFormat.LoadFailedLine(null));
            Assert.AreEqual("Load failed — access denied", TitleFormat.LoadFailedLine("  access denied "));
        }

        [Test]
        public void NextIndex_WrapsOverFiveRows()
        {
            Assert.AreEqual(1, TitleFormat.NextIndex(0, 1, TitleFormat.RowCount));
            Assert.AreEqual(0, TitleFormat.NextIndex(4, 1, TitleFormat.RowCount));
            Assert.AreEqual(4, TitleFormat.NextIndex(0, -1, TitleFormat.RowCount));
            Assert.AreEqual(2, TitleFormat.NextIndex(4, 3, TitleFormat.RowCount));
            Assert.AreEqual(0, TitleFormat.NextIndex(2, 0, 0));
            Assert.AreEqual(0, TitleFormat.NextIndex(2, 1, -3));
        }

        [Test]
        public void Rows_OutOfRangeAreSafe()
        {
            Assert.AreEqual("", TitleFormat.RowLabel(-1));
            Assert.AreEqual("", TitleFormat.RowLabel(5));
            Assert.AreEqual("", TitleFormat.RowLabel(99));
            Assert.AreEqual("", TitleFormat.RowId(-5));
            Assert.AreEqual("", TitleFormat.RowId(99));
            Assert.AreEqual("", TitleFormat.RowNodeName(99));
            Assert.AreEqual("", TitleFormat.RowLabelNodeName(-1));
        }
    }
}
#endif
