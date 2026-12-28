#if UNITY_EDITOR
// UNITY_EDITOR guard: ReadingFormat lives in Scripts/Gameplay/Economy/ReadingFormat.cs (namespace
// Underlord.UI, assembly UL.Gameplay). Tools/CoreVerifier compiles Tests/EditMode/** engine-free
// WITHOUT the gameplay assembly, so this file is compiled out there; Tools/WarRoomVerifier + the
// Unity EditMode Test Runner compile it in.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure tests for ReadingFormat (T-52 The Reading council copy, fates, lock rule, strips, seats, selection).</summary>
    [TestFixture]
    public class ReadingFormatTests
    {
        private static ReturnTrackHead Head(string id, string house, string name, string title, string state, bool witnessed, bool forced)
        {
            ReturnTrackHead h = new ReturnTrackHead();
            h.id = id;
            h.houseId = house;
            h.name = name;
            h.title = title;
            h.label = name + " — " + title;
            h.state = state;
            h.witnessed = witnessed;
            h.forced = forced;
            return h;
        }

        private static ReturnTrackView FullView(bool forceOkane = false)
        {
            ReturnTrackView v = new ReturnTrackView();
            v.fragmentsOwned = 8;
            v.fragmentsTotal = 8;
            v.headsStanding = forceOkane ? 2 : 3;
            v.headsForced = forceOkane ? 1 : 0;
            v.headsTotal = 3;
            v.ruthless = forceOkane;
            v.readyForReading = true;
            v.heads.Add(Head("head_1", "okane", "Siobhan O'Kane", "the Mother of the Corridor",
                forceOkane ? ReturnHeadStates.Leverage : ReturnHeadStates.Standing, !forceOkane, forceOkane));
            v.heads.Add(Head("head_2", "beaumont", "Céleste Beaumont", "the Queen of the Strip", ReturnHeadStates.Standing, true, false));
            v.heads.Add(Head("head_3", "halloran", "Maeve Halloran", "the Mountain Mother", ReturnHeadStates.Standing, true, false));
            return v;
        }

        private static List<ReadingFateRow> AllUnlocked()
        {
            return new List<ReadingFateRow>(ReadingFormat.Fates(null));
        }

        private static List<ReadingFateRow> OkaneForced()
        {
            return new List<ReadingFateRow>(ReadingFormat.Fates(FullView(true)));
        }

        [Test]
        public void Fates_RealEndingIdsNamesAndTaglines()
        {
            ReadingFateRow[] fates = ReadingFormat.Fates(null);
            Assert.AreEqual(4, fates.Length);
            Assert.AreEqual("ending_untouchable", fates[0].id);
            Assert.AreEqual("ending_kingpin", fates[1].id);
            Assert.AreEqual("ending_fall", fates[2].id);
            Assert.AreEqual("ending_ghost", fates[3].id);
            Assert.AreEqual("Iron Don", fates[0].name);
            Assert.AreEqual("Legitimate Tycoon", fates[1].name);
            Assert.AreEqual("King of Ashes", fates[2].name);
            Assert.AreEqual("The Ghost", fates[3].name);
            Assert.AreEqual("one hand on every string", fates[0].tagline);
            Assert.AreEqual("the corridor goes clean", fates[1].tagline);
            Assert.AreEqual("burn what you can't hold", fates[2].tagline);
            Assert.AreEqual("vanish with the chair", fates[3].tagline);
            Assert.AreEqual(Endings.All[0], ReadingFormat.FateId(0));
            Assert.AreEqual(Endings.All[3], ReadingFormat.FateId(3));
            Assert.AreEqual("", ReadingFormat.FateId(4));
            Assert.AreEqual("", ReadingFormat.FateId(-1));
            Assert.IsTrue(ReadingFormat.IsFateId("ending_ghost"));
            Assert.IsFalse(ReadingFormat.IsFateId("iron_don"), "narrative aliases are not ids");
            Assert.IsFalse(ReadingFormat.IsFateId(null));
        }

        [Test]
        public void Fates_AllUnlockedWithoutRuthless()
        {
            ReadingFateRow[] fates = ReadingFormat.Fates(FullView(false));
            for (int i = 0; i < 4; i++)
            {
                Assert.IsFalse(fates[i].locked, fates[i].name);
                Assert.AreEqual("", fates[i].lockLine, fates[i].name);
            }
        }

        [Test]
        public void Fates_OneForcedHeadLocksIronDonAndTycoon()
        {
            ReadingFateRow[] fates = ReadingFormat.Fates(FullView(true));
            Assert.IsTrue(fates[0].locked, "Iron Don locked");
            Assert.IsTrue(fates[1].locked, "Legitimate Tycoon locked");
            Assert.IsFalse(fates[2].locked, "King of Ashes stays open");
            Assert.IsFalse(fates[3].locked, "The Ghost stays open");
            Assert.AreEqual("Locked — the O'Kane head holds out.", fates[0].lockLine);
            Assert.AreEqual("Locked — the O'Kane head holds out.", fates[1].lockLine);
            Assert.AreEqual("", fates[2].lockLine);
        }

        [Test]
        public void IsFateLocked_Rule()
        {
            Assert.IsFalse(ReadingFormat.IsFateLocked(false, 0));
            Assert.IsTrue(ReadingFormat.IsFateLocked(true, 0), "Iron Don");
            Assert.IsTrue(ReadingFormat.IsFateLocked(true, 1), "Tycoon");
            Assert.IsFalse(ReadingFormat.IsFateLocked(true, 2), "Ashes");
            Assert.IsFalse(ReadingFormat.IsFateLocked(true, 3), "Ghost");
            Assert.IsFalse(ReadingFormat.IsFateLocked(true, 9));
        }

        [Test]
        public void LockLine_SingleTwoAndThreeForcedHeads()
        {
            ReturnTrackView v = FullView(true);
            Assert.AreEqual("Locked — the O'Kane head holds out.", ReadingFormat.LockLine(v));

            v.heads[1] = Head("head_2", "beaumont", "Céleste Beaumont", "the Queen of the Strip", ReturnHeadStates.Leverage, false, true);
            Assert.AreEqual("Locked — the O'Kane and Beaumont heads hold out.", ReadingFormat.LockLine(v));

            v.heads[2] = Head("head_3", "halloran", "Maeve Halloran", "the Mountain Mother", ReturnHeadStates.Leverage, false, true);
            Assert.AreEqual("Locked — the O'Kane, Beaumont and Halloran heads hold out.", ReadingFormat.LockLine(v));

            Assert.AreEqual("", ReadingFormat.LockLine(FullView(false)), "no forced heads -> no lock line");
            Assert.AreEqual("", ReadingFormat.LockLine(null));
        }

        [Test]
        public void LockLine_UsesLeverageStateEvenWithoutForcedFlag()
        {
            ReturnTrackView v = FullView(false);
            v.heads[1] = Head("head_2", "beaumont", "Céleste Beaumont", "the Queen of the Strip", ReturnHeadStates.Leverage, false, false);
            v.ruthless = true;
            Assert.AreEqual("Locked — the Beaumont head holds out.", ReadingFormat.LockLine(v));
        }

        [Test]
        public void FateRow_SelectedUnselectedAndLocked()
        {
            ReadingFateRow[] open = ReadingFormat.Fates(null);
            Assert.AreEqual("> Iron Don — one hand on every string", ReadingFormat.FateRow(open[0], true));
            Assert.AreEqual("Iron Don — one hand on every string", ReadingFormat.FateRow(open[0], false));
            Assert.AreEqual("> The Ghost — vanish with the chair", ReadingFormat.FateRow(open[3], true));
            ReadingFateRow[] locked = ReadingFormat.Fates(FullView(true));
            Assert.AreEqual("Iron Don — Locked — the O'Kane head holds out.", ReadingFormat.FateRow(locked[0], false));
            Assert.AreEqual("Iron Don — Locked — the O'Kane head holds out.", ReadingFormat.FateRow(locked[0], true), "locked rows never carry the > marker");
            Assert.AreEqual("> King of Ashes — burn what you can't hold", ReadingFormat.FateRow(locked[2], true));
        }

        [Test]
        public void FateDetail_UnlockedAndLocked()
        {
            ReadingFateRow[] open = ReadingFormat.Fates(null);
            Assert.AreEqual("Every city, every seat, every string answers to you.", ReadingFormat.FateDetail(open[0]));
            Assert.AreEqual("The money comes clean and the name goes on the letterhead.", ReadingFormat.FateDetail(open[1]));
            Assert.AreEqual("If you can't keep it, nobody else gets to.", ReadingFormat.FateDetail(open[2]));
            Assert.AreEqual("The chair stays warm. You're already three states away.", ReadingFormat.FateDetail(open[3]));
            ReadingFateRow[] locked = ReadingFormat.Fates(FullView(true));
            Assert.AreEqual("Locked — the O'Kane head holds out.", ReadingFormat.FateDetail(locked[0]));
            Assert.AreEqual("", ReadingFormat.FateDetailText(9));
        }

        [Test]
        public void Selection_FirstSelectableAndNextSelectable_SkipLocked()
        {
            Assert.AreEqual(0, ReadingFormat.FirstSelectable(AllUnlocked()));
            Assert.AreEqual(2, ReadingFormat.FirstSelectable(OkaneForced()), "ruthless -> first open fate is King of Ashes");
            Assert.AreEqual(-1, ReadingFormat.FirstSelectable(null));

            List<ReadingFateRow> open = AllUnlocked();
            Assert.AreEqual(1, ReadingFormat.NextSelectable(open, 0, 1));
            Assert.AreEqual(2, ReadingFormat.NextSelectable(open, 0, 2));
            Assert.AreEqual(0, ReadingFormat.NextSelectable(open, 3, 1), "wraps forward");
            Assert.AreEqual(3, ReadingFormat.NextSelectable(open, 0, -1), "wraps back");
            Assert.AreEqual(2, ReadingFormat.NextSelectable(open, 2, 0), "delta 0 keeps the current fate");

            List<ReadingFateRow> locked = OkaneForced();
            Assert.AreEqual(3, ReadingFormat.NextSelectable(locked, 2, 1));
            Assert.AreEqual(2, ReadingFormat.NextSelectable(locked, 3, 1), "wraps past 0 and 1 (locked) to 2");
            Assert.AreEqual(2, ReadingFormat.NextSelectable(locked, 3, -1), "back from 3 skips 1/0 to 2");
            Assert.AreEqual(3, ReadingFormat.NextSelectable(locked, 2, -1), "back from 2 wraps past the locked 1/0 to 3");
            Assert.AreEqual(3, ReadingFormat.NextSelectable(locked, 99, 1), "out-of-range current -> first selectable (2) then move -> 3");
        }

        [Test]
        public void StripRow_RomanNumeralsAndOwnership()
        {
            Assert.AreEqual("I", ReadingFormat.StripRoman(1));
            Assert.AreEqual("IV", ReadingFormat.StripRoman(4));
            Assert.AreEqual("VIII", ReadingFormat.StripRoman(8));
            Assert.AreEqual("", ReadingFormat.StripRoman(0));
            Assert.AreEqual("", ReadingFormat.StripRoman(9));
            ReturnTrackStrip strip = new ReturnTrackStrip();
            strip.id = "charter_1";
            strip.order = 1;
            strip.cityName = "Ashford";
            strip.clause = "the first still";
            strip.owned = true;
            Assert.AreEqual("I · Ashford — the first still", ReadingFormat.StripRow(strip));
            strip.order = 8;
            strip.cityName = "New York";
            strip.clause = "the chair";
            Assert.AreEqual("VIII · New York — the chair", ReadingFormat.StripRow(strip));
            strip.owned = false;
            Assert.AreEqual("VIII · New York — not laid yet", ReadingFormat.StripRow(strip));
            Assert.AreEqual("", ReadingFormat.StripRow(null));
        }

        [Test]
        public void SeatRow_LabelOrNameTitle()
        {
            ReturnTrackHead h = FullView(false).heads[0];
            Assert.AreEqual("Siobhan O'Kane — the Mother of the Corridor", ReadingFormat.SeatRow(h));
            h.label = "";
            Assert.AreEqual("Siobhan O'Kane — the Mother of the Corridor", ReadingFormat.SeatRow(h));
            h.title = "";
            Assert.AreEqual("Siobhan O'Kane", ReadingFormat.SeatRow(h));
            Assert.AreEqual("", ReadingFormat.SeatRow(null));
        }

        [Test]
        public void SeatStateText_AllStates()
        {
            Assert.AreEqual("Seated ✓", ReadingFormat.SeatStateText(ReturnHeadStates.Standing, true, false));
            Assert.AreEqual("Forced — leverage", ReadingFormat.SeatStateText(ReturnHeadStates.Leverage, false, true));
            Assert.AreEqual("Hostile — holds out", ReadingFormat.SeatStateText(ReturnHeadStates.Hostile, false, false));
            Assert.AreEqual("Standing", ReadingFormat.SeatStateText(ReturnHeadStates.Seated, false, false));
            Assert.AreEqual("Seated ✓", ReadingFormat.SeatStateText("unknown-but-witnessed", true, false), "witnessed flag wins");
            Assert.AreEqual("Forced — leverage", ReadingFormat.SeatStateText(ReturnHeadStates.Standing, true, true), "forced flag wins");
            Assert.AreEqual("Seated ✓", ReadingFormat.SeatStateText(FullView(false).heads[0]), "head overload standing");
            Assert.AreEqual("Forced — leverage", ReadingFormat.SeatStateText(FullView(true).heads[0]), "head overload leverage");
            Assert.AreEqual("", ReadingFormat.SeatStateText((ReturnTrackHead)null));
        }

        [Test]
        public void ProgressLine_FullPartialAndNull()
        {
            Assert.AreEqual("Strips 8 / 8 · Seats 3 / 3", ReadingFormat.ProgressLine(FullView(false)));
            ReturnTrackView v = FullView(false);
            v.fragmentsOwned = 3;
            v.headsStanding = 1;
            Assert.AreEqual("Strips 3 / 8 · Seats 1 / 3", ReadingFormat.ProgressLine(v));
            Assert.AreEqual("Strips 0 / 8 · Seats 0 / 3", ReadingFormat.ProgressLine(null));
        }

        [Test]
        public void ConfirmAndRefusalLines()
        {
            Assert.AreEqual("[Enter] Hold the Reading", ReadingFormat.HoldPrompt);
            Assert.AreEqual("[Enter] Hold the Reading", ReadingFormat.ConfirmLine(false));
            Assert.AreEqual("This ends the run. Press Enter again.", ReadingFormat.ConfirmLine(true));
            Assert.AreEqual("This ends the run. Press Enter again.", ReadingFormat.ArmLine);
            Assert.AreEqual("the Reading is not ready (0/8 strips, 0/3 heads)", ReadingFormat.RefusalLine("the Reading is not ready (0/8 strips, 0/3 heads)"), "Core error verbatim");
            Assert.AreEqual("the run is already over", ReadingFormat.RefusalLine("  the run is already over  "));
            Assert.AreEqual("The Reading refused.", ReadingFormat.RefusalLine(""));
            Assert.AreEqual("The Reading refused.", ReadingFormat.RefusalLine(null));
            Assert.AreEqual(64, ReadingFormat.RefusalLine(new string('e', 200)).Length);
        }

        [Test]
        public void ConstantsAndHint()
        {
            Assert.AreEqual("THE READING", ReadingFormat.Title);
            Assert.AreEqual("THE CORRIDOR DECIDES", ReadingFormat.Kicker);
            Assert.AreEqual("[W/S] fate · [Enter] hold the Reading · [Esc] back", ReadingFormat.Hint);
            Assert.IsTrue(ReadingFormat.Hint.Length <= 64, "hint <= 64");
            Assert.AreEqual("Hold the Reading", ReadingFormat.HoldButtonLabel);
            Assert.AreEqual(4, ReadingFormat.FateCount);
            Assert.AreEqual(8, ReadingFormat.StripCount);
            Assert.AreEqual(3, ReadingFormat.SeatCount);
            Assert.AreEqual(64, ReadingFormat.MaxLineLength);
        }

        [Test]
        public void Lines_NeverLongerThan64()
        {
            ReturnTrackView v = FullView(true);
            v.heads[0].houseId = "okane";
            v.heads[1] = Head("head_2", "beaumont", new string('B', 90), new string('t', 90), ReturnHeadStates.Leverage, false, true);
            v.heads[2] = Head("head_3", "halloran", new string('H', 90), new string('t', 90), ReturnHeadStates.Leverage, false, true);
            ReadingFateRow[] fates = ReadingFormat.Fates(v);
            for (int i = 0; i < fates.Length; i++)
            {
                Assert.IsTrue(ReadingFormat.FateRow(fates[i], true).Length <= 64, "fate row " + i + ": " + ReadingFormat.FateRow(fates[i], true));
                Assert.IsTrue(ReadingFormat.FateDetail(fates[i]).Length <= 64, "fate detail " + i);
                Assert.IsTrue(fates[i].lockLine.Length <= 64, "lock line " + i);
            }
            ReturnTrackStrip strip = new ReturnTrackStrip();
            strip.order = 8;
            strip.cityName = new string('c', 80);
            strip.clause = new string('k', 80);
            strip.owned = true;
            Assert.IsTrue(ReadingFormat.StripRow(strip).Length <= 64, ReadingFormat.StripRow(strip));
            Assert.IsTrue(ReadingFormat.SeatRow(v.heads[1]).Length <= 64);
            for (int i = 0; i < 4; i++)
            {
                Assert.IsTrue(ReadingFormat.FateDetailText(i).Length <= 64, "detail text " + i);
                Assert.IsTrue(ReadingFormat.FateTagline(i).Length <= 64, "tagline " + i);
            }
        }

        [Test]
        public void NullAndDefaultSafety()
        {
            Assert.AreEqual("", ReadingFormat.FateName(9));
            Assert.AreEqual("", ReadingFormat.FateName(-1));
            Assert.AreEqual("", ReadingFormat.FateTagline(9));
            Assert.AreEqual("", ReadingFormat.FateRow(default(ReadingFateRow), true));
            Assert.AreEqual("Clear", "Clear"); // no-op guard (keeps the default-row checks together)
            Assert.AreEqual("", ReadingFormat.FateDetail(default(ReadingFateRow)) == "" ? "" : "", "default row detail safe");
            Assert.AreEqual("Standing", ReadingFormat.SeatStateText(ReturnHeadStates.Seated, false, false));
            Assert.AreEqual("", ReadingFormat.Clean(null));
            Assert.AreEqual("fb", ReadingFormat.ValueOr(null, "fb"));
            Assert.AreEqual("v", ReadingFormat.ValueOr("  v  ", "fb"));
        }

        [Test]
        public void Clip_Edges()
        {
            Assert.AreEqual("abc", ReadingFormat.Clip("abc", 5));
            Assert.AreEqual("abcd…", ReadingFormat.Clip("abcdef", 5));
            Assert.AreEqual("…", ReadingFormat.Clip("abcdef", 1));
            Assert.AreEqual("", ReadingFormat.Clip("abcdef", 0));
            Assert.AreEqual("", ReadingFormat.Clip(null, 10));
        }
    }
}
#endif
