#if UNITY_EDITOR
// UNITY_EDITOR guard (same as PauseMenuFormatTests): AwayDigestFormat lives in
// Scripts/Gameplay/Economy/AwayDigestFormat.cs (namespace Underlord.UI, UL.Gameplay assembly, BCL + Core only).
// Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay assembly, so this
// file is compiled out there; Tools/WarRoomVerifier + Unity's EditMode Test Runner compile it in.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure copy tests for AwayDigestFormat (away digest header/caption + pending-crisis decision block).</summary>
    [TestFixture]
    public class AwayDigestFormatTests
    {
        private static WorldEvent Evt(string type)
        {
            return new WorldEvent(10, "ashford", type, "", "", "summary");
        }

        private static List<WorldEvent> List(params string[] types)
        {
            List<WorldEvent> l = new List<WorldEvent>();
            for (int i = 0; i < types.Length; i++) l.Add(Evt(types[i]));
            return l;
        }

        private static CrisisData Crisis(string id, string title, string desc, string a, string b,
            int cleanA = 0, int dirtyA = 0, int heatA = 0, int cleanB = 0, int dirtyB = 0, int heatB = 0)
        {
            CrisisData c = new CrisisData();
            c.id = id;
            c.title = title;
            c.description = desc;
            c.choiceAText = a;
            c.choiceBText = b;
            c.choiceA = new CrisisEffect { cleanCash = cleanA, dirtyCash = dirtyA, heat = heatA };
            c.choiceB = new CrisisEffect { cleanCash = cleanB, dirtyCash = dirtyB, heat = heatB };
            return c;
        }

        [Test]
        public void NodeNames_Exact()
        {
            Assert.AreEqual("AWAY_Header", AwayDigestFormat.HeaderNodeName);
            Assert.AreEqual("AWAY_Caption", AwayDigestFormat.CaptionNodeName);
            Assert.AreEqual("AWAY_Decision", AwayDigestFormat.DecisionNodeName);
            Assert.AreEqual("AWAY_Decision_Outline", AwayDigestFormat.DecisionOutlineNodeName);
            Assert.AreEqual("AWAY_Decision_Kicker", AwayDigestFormat.DecisionKickerNodeName);
            Assert.AreEqual("AWAY_Decision_Title", AwayDigestFormat.DecisionTitleNodeName);
            Assert.AreEqual("AWAY_Decision_Prompt", AwayDigestFormat.DecisionPromptNodeName);
            Assert.AreEqual("AWAY_Choice_A", AwayDigestFormat.ChoiceANodeName);
            Assert.AreEqual("AWAY_Choice_A_Label", AwayDigestFormat.ChoiceALabelNodeName);
            Assert.AreEqual("AWAY_Choice_B", AwayDigestFormat.ChoiceBNodeName);
            Assert.AreEqual("AWAY_Choice_B_Label", AwayDigestFormat.ChoiceBLabelNodeName);
            Assert.AreEqual("AWAY_Outcome", AwayDigestFormat.OutcomeNodeName);
        }

        [Test]
        public void MoodOf_Quiet_OnNullEmptyAndBlank()
        {
            Assert.AreEqual(DigestMood.Quiet, AwayDigestFormat.MoodOf(null));
            Assert.AreEqual(DigestMood.Quiet, AwayDigestFormat.MoodOf(new List<WorldEvent>()));
            Assert.AreEqual(DigestMood.Quiet, AwayDigestFormat.MoodOf(new List<WorldEvent> { null, new WorldEvent(1, "ashford", "", "", "", "x") }));
        }

        [Test]
        public void MoodOf_MoneyTypes()
        {
            Assert.AreEqual(DigestMood.Money, AwayDigestFormat.MoodOf(List(WorldEventTypes.Laundered)));
            Assert.AreEqual(DigestMood.Money, AwayDigestFormat.MoodOf(List(WorldEventTypes.DealerSold)));
            Assert.AreEqual(DigestMood.Money, AwayDigestFormat.MoodOf(List(WorldEventTypes.BankInterest)));
            Assert.AreEqual(DigestMood.Money, AwayDigestFormat.MoodOf(List(WorldEventTypes.DealCompleted)));
            Assert.AreEqual(DigestMood.Money, AwayDigestFormat.MoodOf(List(WorldEventTypes.SlotDone)));
        }

        [Test]
        public void MoodOf_RivalTributeTroubleJail()
        {
            Assert.AreEqual(DigestMood.Rival, AwayDigestFormat.MoodOf(List(WorldEventTypes.RivalExpand)));
            Assert.AreEqual(DigestMood.Rival, AwayDigestFormat.MoodOf(List(WorldEventTypes.RivalRaid)));
            Assert.AreEqual(DigestMood.Tribute, AwayDigestFormat.MoodOf(List(WorldEventTypes.TributeStalled)));
            Assert.AreEqual(DigestMood.Tribute, AwayDigestFormat.MoodOf(List(WorldEventTypes.TributeMissed)));
            Assert.AreEqual(DigestMood.Tribute, AwayDigestFormat.MoodOf(List(WorldEventTypes.TributeDefaulted)));
            Assert.AreEqual(DigestMood.Trouble, AwayDigestFormat.MoodOf(List(WorldEventTypes.CopStop)));
            Assert.AreEqual(DigestMood.Trouble, AwayDigestFormat.MoodOf(List(WorldEventTypes.LawRaid)));
            Assert.AreEqual(DigestMood.Trouble, AwayDigestFormat.MoodOf(List(WorldEventTypes.IrsNotice)));
            Assert.AreEqual(DigestMood.Jail, AwayDigestFormat.MoodOf(List(WorldEventTypes.Jailed)));
        }

        [Test]
        public void MoodOf_PriorityOrder()
        {
            // Jail beats everything.
            Assert.AreEqual(DigestMood.Jail, AwayDigestFormat.MoodOf(List(WorldEventTypes.Laundered, WorldEventTypes.CopStop, WorldEventTypes.Jailed)));
            // Trouble beats tribute / rival / money.
            Assert.AreEqual(DigestMood.Trouble, AwayDigestFormat.MoodOf(List(WorldEventTypes.Laundered, WorldEventTypes.RivalExpand, WorldEventTypes.TributeStalled, WorldEventTypes.IrsAudit)));
            // Tribute beats rival / money.
            Assert.AreEqual(DigestMood.Tribute, AwayDigestFormat.MoodOf(List(WorldEventTypes.RivalExpand, WorldEventTypes.Laundered, WorldEventTypes.TributeMissed)));
            // Rival beats money.
            Assert.AreEqual(DigestMood.Rival, AwayDigestFormat.MoodOf(List(WorldEventTypes.Laundered, WorldEventTypes.RivalRaid)));
            // Money beats an unknown type.
            Assert.AreEqual(DigestMood.Money, AwayDigestFormat.MoodOf(List("mystery_event", WorldEventTypes.DealerSold)));
            // Only unknown types -> Other.
            Assert.AreEqual(DigestMood.Other, AwayDigestFormat.MoodOf(List("mystery_event")));
        }

        [Test]
        public void HeaderLine_Quiet_UsesCityOrHeartland()
        {
            Assert.AreEqual("A quiet night in Ashford.", AwayDigestFormat.HeaderLine(DigestMood.Quiet, "Ashford"));
            Assert.AreEqual("A quiet night in Ashford.", AwayDigestFormat.HeaderLine(DigestMood.Quiet, "  Ashford  "));
            Assert.AreEqual("A quiet night in the Heartland.", AwayDigestFormat.HeaderLine(DigestMood.Quiet, ""));
            Assert.AreEqual("A quiet night in the Heartland.", AwayDigestFormat.HeaderLine(DigestMood.Quiet, null));
            Assert.AreEqual("A quiet night in the Heartland.", AwayDigestFormat.QuietDefault);
        }

        [Test]
        public void HeaderLine_EachMood_Exact()
        {
            Assert.AreEqual("The till kept ringing while you were gone.", AwayDigestFormat.HeaderLine(DigestMood.Money, "Ashford"));
            Assert.AreEqual("A rival made a move while you were gone.", AwayDigestFormat.HeaderLine(DigestMood.Rival, "Ashford"));
            Assert.AreEqual("Trouble left a calling card while you were out.", AwayDigestFormat.HeaderLine(DigestMood.Trouble, "Ashford"));
            Assert.AreEqual("You woke up in a cell \u2014 the city didn't wait.", AwayDigestFormat.HeaderLine(DigestMood.Jail, "Ashford"));
            Assert.AreEqual("The bosses back East tapped their watches.", AwayDigestFormat.HeaderLine(DigestMood.Tribute, "Ashford"));
            Assert.AreEqual("The city kept moving while you were gone.", AwayDigestFormat.HeaderLine(DigestMood.Other, "Ashford"));
            // Every line is single-line and fits the 900 px AWAY_Header box (+- 64 chars).
            for (int m = 0; m <= (int)DigestMood.Other; m++)
            {
                string line = AwayDigestFormat.HeaderLine((DigestMood)m, "Ashford");
                Assert.IsFalse(string.IsNullOrEmpty(line), "mood " + m + " line");
                Assert.IsFalse(line.IndexOf('\n') >= 0, "mood " + m + " single line");
                Assert.LessOrEqual(line.Length, 64, "mood " + m + " fits");
            }
        }

        [Test]
        public void HeaderFor_PendingCrisis_QuietBecomesTroubleWaited()
        {
            Assert.AreEqual("Trouble waited for you in Ashford.", AwayDigestFormat.HeaderFor(null, true, "Ashford"));
            Assert.AreEqual("Trouble waited for you in Ashford.", AwayDigestFormat.HeaderFor(new List<WorldEvent>(), true, "Ashford"));
            Assert.AreEqual("Trouble waited for you.", AwayDigestFormat.HeaderFor(null, true, ""));
            Assert.AreEqual("Trouble waited for you.", AwayDigestFormat.HeaderFor(null, true, null));
            // With real events the mood line wins; pending does not override Money/Trouble.
            Assert.AreEqual(AwayDigestFormat.MoneyLine, AwayDigestFormat.HeaderFor(List(WorldEventTypes.DealerSold), true, "Ashford"));
            Assert.AreEqual(AwayDigestFormat.TroubleLine, AwayDigestFormat.HeaderFor(List(WorldEventTypes.Crisis), false, "Ashford"));
        }

        [Test]
        public void CaptionFor_PendingOrNot()
        {
            Assert.AreEqual("The city kept moving. One thing needs you now.", AwayDigestFormat.CaptionFor(true));
            Assert.AreEqual("Nothing needs you \u2014 yet.", AwayDigestFormat.CaptionFor(false));
            Assert.AreEqual("The city kept moving. One thing needs you now.", AwayDigestFormat.CaptionPending);
            Assert.AreEqual("Nothing needs you \u2014 yet.", AwayDigestFormat.CaptionNone);
            Assert.AreEqual(DigestMood.Trouble, AwayDigestFormat.MoodOf(List(WorldEventTypes.Crisis)));
        }

        [Test]
        public void DecisionTitle_And_Prompt_Fallbacks()
        {
            CrisisData c = Crisis("crisis_01", "Shakedown crew", "A crew of freelancers wants a cut of the corner.", "Pay them off", "Refuse");
            Assert.AreEqual("Shakedown crew", AwayDigestFormat.DecisionTitle(c));
            Assert.AreEqual("A crew of freelancers wants a cut of the corner.", AwayDigestFormat.DecisionPrompt(c));
            Assert.AreEqual("crisis_07", AwayDigestFormat.DecisionTitle(Crisis("crisis_07", "  ", "d", "a", "b")));
            Assert.AreEqual("Crisis", AwayDigestFormat.DecisionTitle(Crisis("", "", "", "a", "b")));
            Assert.AreEqual("Crisis", AwayDigestFormat.DecisionTitle(null));
            Assert.AreEqual("The city wants an answer.", AwayDigestFormat.DecisionPrompt(Crisis("c", "t", "", "a", "b")));
            Assert.AreEqual("The city wants an answer.", AwayDigestFormat.DecisionPrompt(null));
            string longTitle = new string('T', 80);
            Assert.AreEqual(48, AwayDigestFormat.DecisionTitle(Crisis("c", longTitle, "d", "a", "b")).Length);
            Assert.IsTrue(AwayDigestFormat.DecisionTitle(Crisis("c", longTitle, "d", "a", "b")).EndsWith("\u2026"));
            string longPrompt = new string('p', 200);
            Assert.AreEqual(96, AwayDigestFormat.DecisionPrompt(Crisis("c", "t", longPrompt, "a", "b")).Length);
        }

        [Test]
        public void ChoiceLabel_NumberPrefix_And_Fallback()
        {
            Assert.AreEqual("[1] Pay them off", AwayDigestFormat.ChoiceLabel(0, "Pay them off"));
            Assert.AreEqual("[2] Refuse", AwayDigestFormat.ChoiceLabel(1, "Refuse"));
            Assert.AreEqual("[1] Choice A", AwayDigestFormat.ChoiceLabel(0, ""));
            Assert.AreEqual("[2] Choice B", AwayDigestFormat.ChoiceLabel(1, "  "));
            Assert.AreEqual("[1] Choice B", AwayDigestFormat.ChoiceLabel(7, "Choice B"));
            string longLabel = new string('x', 80);
            string clipped = AwayDigestFormat.ChoiceLabel(0, longLabel);
            Assert.AreEqual("[1] " + new string('x', 47) + "\u2026", clipped);
            Assert.AreEqual(4 + AwayDigestFormat.ChoiceMaxChars, clipped.Length);
        }

        [Test]
        public void StakesText_MatchesWarRoomFormat_Table()
        {
            // Parity with the Crisis modal's stakes copy (WarRoomFormat.CrisisStakesText) on several vectors.
            int[][] cases =
            {
                new[] { 0, 0, 0, 0, 0, 0, 0 },
                new[] { 0, -150, 0, 0, 0, 0, 0 },
                new[] { 0, 0, 15, 0, 0, 0, 0 },
                new[] { 40, -25, -5, 0, 0, 0, 0 },
                new[] { 0, 0, 0, 3, -2, 5, 4 },
                new[] { 12, 0, 0, 0, 2, 0, 0 }
            };
            for (int i = 0; i < cases.Length; i++)
            {
                int[] v = cases[i];
                string mine = AwayDigestFormat.StakesText(v[0], v[1], v[2], v[3], v[4], v[5], v[6]);
                string war = WarRoomFormat.CrisisStakesText(v[0], v[1], v[2], v[3], v[4], v[5], v[6]);
                Assert.AreEqual(war, mine, "case " + i);
            }
            Assert.AreEqual("-$150 dirty \u00B7 no Heat", AwayDigestFormat.StakesText(0, -150, 0, 0, 0, 0, 0));
            Assert.AreEqual("+$40 clean \u00B7 -$25 dirty \u00B7 Heat -5", AwayDigestFormat.StakesText(40, -25, -5, 0, 0, 0, 0));
            Assert.AreEqual("no Heat \u00B7 audit heat +3 \u00B7 morale -2 \u00B7 site integrity +5 \u00B7 units -4", AwayDigestFormat.StakesText(0, 0, 0, 3, -2, 5, 4));
        }

        [Test]
        public void OutcomeLine_FromCrisis_UsesChoiceLabelAndStakes()
        {
            CrisisData c = Crisis("crisis_01", "Shakedown crew", "A crew of freelancers wants a cut of the corner.", "Pay them off", "Refuse",
                0, 0, 0, 0, 0, 15);
            c.choiceA.dirtyCash = -150;
            Assert.AreEqual("Settled: Pay them off \u2014 -$150 dirty \u00B7 no Heat.", AwayDigestFormat.OutcomeLine(c, 0));
            Assert.AreEqual("Settled: Refuse \u2014 Heat +15.", AwayDigestFormat.OutcomeLine(c, 1));
            Assert.AreEqual("", AwayDigestFormat.OutcomeLine(null, 0));
            // A choice with empty text falls back to Choice A / Choice B.
            CrisisData blank = Crisis("crisis_02", "Warehouse fire", "d", "", "Cut corners", 25, 0, 0);
            Assert.AreEqual("Settled: Choice A \u2014 +$25 clean \u00B7 no Heat.", AwayDigestFormat.OutcomeLine(blank, 0));
            // Out-of-range index uses the B effect in Core (EffectFor -> null -> zeros) and the A label path.
            Assert.IsTrue(AwayDigestFormat.OutcomeLine(blank, 5).StartsWith("Settled: "));
        }

        [Test]
        public void OutcomeLine_FromRawNumbers_Exact()
        {
            Assert.AreEqual("Settled: Rebuild quietly \u2014 -$80 clean \u00B7 no Heat.", AwayDigestFormat.OutcomeLine("Rebuild quietly", -80, 0, 0, 0, 0, 0, 0));
            Assert.AreEqual("Settled: Choice A \u2014 no Heat.", AwayDigestFormat.OutcomeLine("", 0, 0, 0, 0, 0, 0, 0));
            Assert.AreEqual("Settled: Bribe \u2014 +$10 clean \u00B7 no Heat \u00B7 audit heat -2 \u00B7 morale +1.", AwayDigestFormat.OutcomeLine("Bribe", 10, 0, 0, -2, 1, 0, 0));
            string longChoice = new string('c', 70);
            Assert.LessOrEqual(AwayDigestFormat.OutcomeLine(longChoice, 0, 0, 1, 0, 0, 0, 0).Length, 96);
        }

        [Test]
        public void SignedHelpers_And_Clip()
        {
            Assert.AreEqual("+$1,234", AwayDigestFormat.SignedMoney(1234));
            Assert.AreEqual("-$150", AwayDigestFormat.SignedMoney(-150));
            Assert.AreEqual("+$0", AwayDigestFormat.SignedMoney(0));
            Assert.AreEqual("+15", AwayDigestFormat.SignedNumber(15));
            Assert.AreEqual("-3", AwayDigestFormat.SignedNumber(-3));
            Assert.AreEqual("+0", AwayDigestFormat.SignedNumber(0));
            Assert.AreEqual("", AwayDigestFormat.Clip(null, 10));
            Assert.AreEqual("", AwayDigestFormat.Clip("abc", 0));
            Assert.AreEqual("abc", AwayDigestFormat.Clip("abc", 3));
            Assert.AreEqual("ab\u2026", AwayDigestFormat.Clip("abcd", 3));
        }

        [Test]
        public void ProductCopy_Bounds()
        {
            Assert.AreEqual("A DECISION WAITS", AwayDigestFormat.DecisionKicker);
            Assert.AreEqual("Settled: ", AwayDigestFormat.OutcomePrefix);
            Assert.IsTrue(AwayDigestFormat.CaptionPending.Length <= 52, "caption fits 900 px at 17 px");
            Assert.IsTrue(AwayDigestFormat.CaptionNone.Length <= 52);
            Assert.IsTrue(AwayDigestFormat.DecisionKicker.Length <= 32);
            Assert.IsTrue(AwayDigestFormat.MoodOf(new List<WorldEvent> { Evt(WorldEventTypes.Crisis) }) == DigestMood.Trouble, "an unresolved crisis event reads as trouble");
        }
    }
}
#endif
