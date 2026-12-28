#if UNITY_EDITOR
// UNITY_EDITOR guard (same as WarRoomFormatTests.cs): SyndicateFormat lives in the UL.Gameplay
// assembly (namespace Underlord.UI, Scripts/Gameplay/Economy/SyndicateFormat.cs) so this EditMode
// assembly (UL.Core + UL.Gameplay) can test it directly. Tools/CoreVerifier compiles
// Tests/EditMode/** engine-free WITHOUT the gameplay assembly, so this file is compiled out there;
// Unity's EditMode assembly defines UNITY_EDITOR, and Tools/WarRoomVerifier defines it too, so the
// same fixture runs in Unity's Test Runner and in the offline WarRoomVerifier.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure text tests for SyndicateFormat (L8-L10 screens, hud-spec section 23, copy reconciled to the landed Core).</summary>
    [TestFixture]
    public class SyndicateFormatTests
    {
        [Test]
        public void Tabs_ExtendedStripLabelsAndHint()
        {
            Assert.AreEqual(11, SyndicateFormat.TabCount);
            Assert.AreEqual(6, SyndicateFormat.ExtendedTabStart);
            Assert.AreEqual(6, SyndicateFormat.TabNemesis);
            Assert.AreEqual(7, SyndicateFormat.TabShells);
            Assert.AreEqual(8, SyndicateFormat.TabCaseFile);
            Assert.AreEqual(9, SyndicateFormat.TabStories);
            Assert.AreEqual(10, SyndicateFormat.TabMods);
            Assert.AreEqual("[1-9] tab · [0] Stories · [M] Mods · [Q/E] cycle · [Up/Down] row · [A/D] act · [Enter] confirm · [Esc] close", SyndicateFormat.ExtendedHint);
            Assert.AreEqual(5, SyndicateFormat.TabLabels.Length);
            Assert.AreEqual("> 7 Nemesis", SyndicateFormat.TabLabel(6, true));
            Assert.AreEqual("8 Shells", SyndicateFormat.TabLabel(7, false));
            Assert.AreEqual("9 Case File", SyndicateFormat.TabLabel(8, false));
            Assert.AreEqual("0 Stories", SyndicateFormat.TabLabel(9, false));
            Assert.AreEqual("> M Mods", SyndicateFormat.TabLabel(10, true));
            Assert.AreEqual("", SyndicateFormat.TabLabel(5, false));
            Assert.AreEqual("", SyndicateFormat.TabLabel(11, false));
            Assert.AreEqual("", SyndicateFormat.TabLabel(-1, true));
            Assert.AreEqual("Nemesis", SyndicateFormat.TabWord(6));
            Assert.AreEqual("Mods", SyndicateFormat.TabWord(10));
            Assert.AreEqual("", SyndicateFormat.TabWord(5));
            Assert.AreEqual("", SyndicateFormat.TabWord(11));
        }

        [Test]
        public void Nemesis_NamesArchetypesTraits()
        {
            Assert.AreEqual("Kingpin", SyndicateFormat.ArchetypeName("kingpin"));
            Assert.AreEqual("Fixer", SyndicateFormat.ArchetypeName("fixer"));
            Assert.AreEqual("Butcher", SyndicateFormat.ArchetypeName("butcher"));
            Assert.AreEqual("Ghost", SyndicateFormat.ArchetypeName("ghost"));
            Assert.AreEqual("Warden", SyndicateFormat.ArchetypeName("warden"));
            Assert.AreEqual("Heiress", SyndicateFormat.ArchetypeName("heiress"));
            Assert.AreEqual("", SyndicateFormat.ArchetypeName("bogus"));
            Assert.AreEqual("", SyndicateFormat.ArchetypeName(null));
            Assert.AreEqual("Skimmer", SyndicateFormat.TraitName("skimmer"));
            Assert.AreEqual("Grudge Keeper", SyndicateFormat.TraitName("grudge_keeper"));
            Assert.AreEqual("Snitch", SyndicateFormat.TraitName("snitch"));
            Assert.AreEqual("Coup Plotter", SyndicateFormat.TraitName("coup_plotter"));
            Assert.AreEqual("Kingmaker", SyndicateFormat.TraitName("kingmaker"));
            Assert.AreEqual("Cold Blooded", SyndicateFormat.TraitName("cold_blooded"));
            Assert.AreEqual("Don Marchetti · Kingpin", SyndicateFormat.NemesisNameLine("Don Marchetti", "kingpin"));
            Assert.AreEqual("Sylvia Vane · Fixer", SyndicateFormat.NemesisNameLine("Sylvia Vane", "fixer"));
            Assert.AreEqual("Fixer", SyndicateFormat.NemesisNameLine("", "fixer"));
            Assert.AreEqual("", SyndicateFormat.NemesisNameLine(null, null));
            Assert.AreEqual("Ashford · Skimmer · Grudge 10", SyndicateFormat.NemesisMetaLine("Ashford", "skimmer", 10));
            Assert.AreEqual("Red Mesa · Cold Blooded · Grudge 0", SyndicateFormat.NemesisMetaLine("Red Mesa", "cold_blooded", 0));
        }

        [Test]
        public void Nemesis_StateWordsAndTones()
        {
            Assert.AreEqual("Watching", SyndicateFormat.NemesisWord(false, false, 10, 0));
            Assert.AreEqual("Grudge", SyndicateFormat.NemesisWord(false, false, 25, 0));
            Assert.AreEqual("Grudge", SyndicateFormat.NemesisWord(false, false, 40, 0));
            Assert.AreEqual("Plotting", SyndicateFormat.NemesisWord(false, false, 10, 50));
            Assert.AreEqual("Truce", SyndicateFormat.NemesisWord(false, true, 90, 90));
            Assert.AreEqual("Defeated", SyndicateFormat.NemesisWord(true, false, 90, 90));
            Assert.AreEqual(WarTone.Neutral, SyndicateFormat.NemesisTone(false, false, 10, 0));
            Assert.AreEqual(WarTone.Amber, SyndicateFormat.NemesisTone(false, false, 40, 0));
            Assert.AreEqual(WarTone.Red, SyndicateFormat.NemesisTone(false, false, 10, 50));
            Assert.AreEqual(WarTone.Muted, SyndicateFormat.NemesisTone(false, true, 10, 0));
            Assert.AreEqual(WarTone.Green, SyndicateFormat.NemesisTone(true, false, 10, 0));
        }

        [Test]
        public void Nemesis_RiskStrikeAndHeaderLines()
        {
            Assert.AreEqual("Skim 5%/day · Coup 0% · Snitch low", SyndicateFormat.NemesisRiskLine("skimmer", 5, 0, false));
            Assert.AreEqual("Skim none · Coup 40% · Snitch high", SyndicateFormat.NemesisRiskLine("snitch", 5, 40, false));
            Assert.AreEqual("Skim none · Coup 0% · Snitch low", SyndicateFormat.NemesisRiskLine("cold_blooded", 5, 0, false));
            Assert.AreEqual("60%", SyndicateFormat.ChanceWord(600));
            Assert.AreEqual("35%", SyndicateFormat.ChanceWord(350));
            Assert.AreEqual("12.5%", SyndicateFormat.ChanceWord(125));
            Assert.AreEqual("0%", SyndicateFormat.ChanceWord(0));
            Assert.AreEqual("Strike: $150 dirty + 10 Heat · 60% chance · grudge +15", SyndicateFormat.NemesisStrikePreview(150, 10, 600, 15));
            Assert.AreEqual("Strike Don Marchetti? $150 dirty + 10 Heat · 60% chance · grudge +15 · [Enter] yes · [Esc] no",
                SyndicateFormat.NemesisStrikeConfirmLine("Don Marchetti", 150, 10, 600, 15));
            Assert.AreEqual("[S] Sit-Down · [K] Strike Don Marchetti — $150 dirty + 10 Heat · 60% chance",
                SyndicateFormat.NemesisActionLine("Don Marchetti", false, 150, 10, 600, 15));
            Assert.AreEqual(SyndicateFormat.NemesisStrikeConfirmLine("Don Marchetti", 150, 10, 600, 15),
                SyndicateFormat.NemesisActionLine("Don Marchetti", true, 150, 10, 600, 15));
            Assert.AreEqual("Nemeses · 6 bosses · 1 Sit-Down waiting", SyndicateFormat.NemesisHeader(6, 1));
            Assert.AreEqual("Nemeses · 0 bosses · 0 Sit-Down waiting", SyndicateFormat.NemesisHeader(0, 0));
            Assert.AreEqual("Truce for 60 more ticks", SyndicateFormat.NemesisTruceLine(100, 40));
            Assert.AreEqual("", SyndicateFormat.NemesisTruceLine(100, 100));
            Assert.AreEqual("", SyndicateFormat.NemesisTruceLine(100, 140));
            Assert.AreEqual("No rivals on the board yet — take a second city and they will notice.", SyndicateFormat.NemesisEmptyLine);
            Assert.AreEqual("Defeating Don Marchetti pays $300 dirty and +10 Respect.", SyndicateFormat.NemesisDefeatLine("Don Marchetti", 300, 10));
        }

        [Test]
        public void Nemesis_RowDossierAndTraitEffectsMatchCore()
        {
            Assert.AreEqual(6, SyndicateFormat.NemesisMaxRows);
            Assert.AreEqual("Don Marchetti · Kingpin | Ashford · Skimmer · Grudge 10 | Watching | Skim 5%/day · Coup 0% · Snitch low",
                SyndicateFormat.NemesisRowLine("Don Marchetti", "kingpin", "Ashford", "skimmer", 10, 0, 5, "Watching"));
            Assert.AreEqual("Big Earl · Butcher | Millport · Coup Plotter · Grudge 25 | Plotting | Skim none · Coup 50% · Snitch low",
                SyndicateFormat.NemesisRowLine("Big Earl", "butcher", "Millport", "coup_plotter", 25, 50, 5, "Plotting"));
            string sni = SyndicateFormat.TraitEffect("snitch");
            Assert.IsTrue(sni.IndexOf("+5 Heat", System.StringComparison.Ordinal) >= 0, sni);
            Assert.IsTrue(sni.IndexOf("+5 audit heat", System.StringComparison.Ordinal) >= 0, sni);
            Assert.IsTrue(sni.IndexOf("15 %/day", System.StringComparison.Ordinal) >= 0, sni);
            Assert.IsTrue(sni.IndexOf("ev_04", System.StringComparison.Ordinal) >= 0, sni);
            Assert.IsTrue(SyndicateFormat.TraitEffect("cold_blooded").IndexOf("25 %", System.StringComparison.Ordinal) >= 0, "cold_blooded strike penalty");
            Assert.IsTrue(SyndicateFormat.TraitEffect("cold_blooded").IndexOf("250 per mille", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.TraitEffect("skimmer").IndexOf("5 %", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.TraitEffect("grudge_keeper").IndexOf("twice", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.TraitEffect("coup_plotter").IndexOf("+10", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.TraitEffect("coup_plotter").IndexOf("20 integrity", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.TraitEffect("kingmaker").IndexOf("cap +25", System.StringComparison.Ordinal) >= 0);
            Assert.AreEqual("", SyndicateFormat.TraitEffect("bogus"));
            string dossier = SyndicateFormat.NemesisDossierLine("A state-capital man.", "cold_blooded");
            Assert.IsTrue(dossier.StartsWith("A state-capital man. Trait: Cold Blooded — ", System.StringComparison.Ordinal), dossier);
            Assert.AreEqual("Trait: Snitch — " + SyndicateFormat.TraitEffect("snitch"), SyndicateFormat.NemesisDossierLine("", "snitch"));
        }

        [Test]
        public void SitDown_MovesLabelsHints()
        {
            Assert.AreEqual(6, SyndicateFormat.SitDownMoveCount);
            Assert.AreEqual(6, SyndicateFormat.SitDownMoveIds.Length);
            Assert.AreEqual("demand_tribute", SyndicateFormat.SitDownMoveIds[0]);
            Assert.AreEqual("offer_truce", SyndicateFormat.SitDownMoveIds[1]);
            Assert.AreEqual("threaten", SyndicateFormat.SitDownMoveIds[2]);
            Assert.AreEqual("reveal_leverage", SyndicateFormat.SitDownMoveIds[3]);
            Assert.AreEqual("concede_territory", SyndicateFormat.SitDownMoveIds[4]);
            Assert.AreEqual("walk_out", SyndicateFormat.SitDownMoveIds[5]);
            Assert.AreEqual("Demand tribute", SyndicateFormat.SitDownMoveLabel("demand_tribute"));
            Assert.AreEqual("Offer truce", SyndicateFormat.SitDownMoveLabel("offer_truce"));
            Assert.AreEqual("Threaten", SyndicateFormat.SitDownMoveLabel("threaten"));
            Assert.AreEqual("Reveal leverage", SyndicateFormat.SitDownMoveLabel("reveal_leverage"));
            Assert.AreEqual("Concede territory", SyndicateFormat.SitDownMoveLabel("concede_territory"));
            Assert.AreEqual("Walk out", SyndicateFormat.SitDownMoveLabel("walk_out"));
            Assert.AreEqual("", SyndicateFormat.SitDownMoveLabel("bogus"));
            Assert.AreEqual("You hold more leverage than they do.", SyndicateFormat.SitDownMoveHint("demand_tribute"));
            Assert.IsTrue(SyndicateFormat.SitDownMoveHint("walk_out").Length > 5);
            Assert.IsTrue(SyndicateFormat.SitDownMoveWhat("reveal_leverage").IndexOf("card", System.StringComparison.Ordinal) >= 0);
            Assert.AreEqual("> Demand tribute — You hold more leverage than they do.", SyndicateFormat.SitDownMoveLine("demand_tribute", true));
            Assert.AreEqual("Walk out — The only winning move is the door.", SyndicateFormat.SitDownMoveLine("walk_out", false));
            Assert.AreEqual("", SyndicateFormat.SitDownMoveLine("bogus", true));
        }

        [Test]
        public void SitDown_HeaderLeverageAndOpening()
        {
            Assert.AreEqual("SIT-DOWN", SyndicateFormat.SitDownKicker);
            Assert.AreEqual("[1-6] move · [Enter] confirm · [Esc] walk out", SyndicateFormat.SitDownHint);
            Assert.AreEqual("[Enter] Close", SyndicateFormat.SitDownResultHint);
            Assert.AreEqual("Deadlock — neither of you blinks", SyndicateFormat.SitDownDeadlockLine);
            Assert.AreEqual("The boss isn't coming. The coffee's on you.", SyndicateFormat.SitDownNoOpponentLine);
            Assert.AreEqual("In the capital we don't shout, we sign. Let's see which of us brought a pen.", SyndicateFormat.SitDownOpeningLine("kingpin"));
            Assert.AreEqual("I ran the numbers before you sat down. You're already behind.", SyndicateFormat.SitDownOpeningLine("fixer"));
            Assert.AreEqual("You want to talk. I want to eat. Order something and talk fast.", SyndicateFormat.SitDownOpeningLine("butcher"));
            Assert.AreEqual("I was never here. Tell me what I'm not hearing.", SyndicateFormat.SitDownOpeningLine("ghost"));
            Assert.AreEqual("My crew's paid, my docks are quiet, and you're the only problem I have left.", SyndicateFormat.SitDownOpeningLine("warden"));
            Assert.AreEqual("Daddy built this from nothing. I intend to keep it that way.", SyndicateFormat.SitDownOpeningLine("heiress"));
            Assert.AreEqual("Don Marchetti · Ashford", SyndicateFormat.SitDownTitle("Don Marchetti", "Ashford"));
            Assert.AreEqual("Ashford", SyndicateFormat.SitDownTitle("", "Ashford"));
            Assert.AreEqual("Round 1 — your move", SyndicateFormat.SitDownRoundLine(1, true, "Don Marchetti"));
            Assert.AreEqual("Their move — Don Marchetti", SyndicateFormat.SitDownRoundLine(2, false, "Don Marchetti"));
            Assert.AreEqual("Round 3 of 5", SyndicateFormat.SitDownRoundOf(3, 5));
            Assert.AreEqual("Round 5 of 5", SyndicateFormat.SitDownRoundOf(9, 5));
            Assert.AreEqual("Your leverage 50 · Their leverage 50", SyndicateFormat.SitDownLeverageLine(50, 50));
            Assert.AreEqual("Your leverage 80 · Their leverage 45", SyndicateFormat.SitDownLeverageLine(80, 45));
            Assert.AreEqual("\u25A0\u25A0\u25A0\u25A1\u25A1", SyndicateFormat.LeveragePips(50));
            Assert.AreEqual("\u25A1\u25A1\u25A1\u25A1\u25A1", SyndicateFormat.LeveragePips(0));
            Assert.AreEqual("\u25A0\u25A0\u25A0\u25A0\u25A0", SyndicateFormat.LeveragePips(100));
            Assert.AreEqual("Your leverage \u25A0\u25A0\u25A0\u25A1\u25A1 50", SyndicateFormat.SitDownYourLeverageLine(50));
            Assert.AreEqual("Their leverage \u25A0\u25A0\u25A0\u25A0\u25A1 75", SyndicateFormat.SitDownTheirLeverageLine(75));
        }

        [Test]
        public void SitDown_LogRowsAndOutcomeLines()
        {
            Assert.AreEqual("R1 you — Reveal leverage · leverage 75 vs 45", SyndicateFormat.SitDownLogRow(1, "reveal_leverage", 75, 45));
            Assert.AreEqual("R2 you — Demand tribute · leverage 100 vs 50", SyndicateFormat.SitDownLogRow(2, "demand_tribute", 100, 50));
            Assert.AreEqual("Tribute", SyndicateFormat.SitDownOutcomeWord("tribute"));
            Assert.AreEqual("Truce", SyndicateFormat.SitDownOutcomeWord("truce"));
            Assert.AreEqual("Breakdown", SyndicateFormat.SitDownOutcomeWord("breakdown"));
            Assert.AreEqual("Walked out", SyndicateFormat.SitDownOutcomeWord("walk_out"));
            Assert.AreEqual("", SyndicateFormat.SitDownOutcomeWord("begun"));
            Assert.AreEqual("Don Marchetti slides the napkin back — terms accepted.", SyndicateFormat.SitDownOutcomeLine("tribute", "Don Marchetti"));
            Assert.AreEqual("Don Marchetti nods once across the table — truce signed.", SyndicateFormat.SitDownOutcomeLine("truce", "Don Marchetti"));
            Assert.AreEqual("Nobody moves for a long ten seconds. You leave the coffee getting cold.", SyndicateFormat.SitDownOutcomeLine("breakdown", "Don Marchetti"));
            Assert.AreEqual("The booth goes quiet. Don Marchetti stands, drops a bill on the table, and leaves.", SyndicateFormat.SitDownOutcomeLine("walk_out", "Don Marchetti"));
            Assert.AreEqual("", SyndicateFormat.SitDownOutcomeLine("begun", "Don Marchetti"));
            Assert.AreEqual("", SyndicateFormat.SitDownOutcomeLine("reveal_leverage", "Don Marchetti"));
            Assert.AreEqual("Tribute $250 dirty · truce 72 ticks · grudge down.", SyndicateFormat.SitDownOutcomeDetail("tribute", 250, 72, 15));
            Assert.AreEqual("Truce for 72 ticks · grudge down · standing up.", SyndicateFormat.SitDownOutcomeDetail("truce", 250, 72, 15));
            Assert.AreEqual("Grudge +15 · evidence ev_09 filed on the case file.", SyndicateFormat.SitDownOutcomeDetail("breakdown", 250, 72, 15));
            Assert.AreEqual("Nothing signed — the sit-down is over.", SyndicateFormat.SitDownOutcomeDetail("walk_out", 250, 72, 15));
            Assert.AreEqual("", SyndicateFormat.SitDownOutcomeDetail("begun", 250, 72, 15));
        }

        [Test]
        public void Shells_TiersRowsHeaderAndAction()
        {
            Assert.AreEqual(4, SyndicateFormat.ShellTierCount);
            Assert.AreEqual("corner_store", SyndicateFormat.ShellTierIds[0]);
            Assert.AreEqual("holding_co", SyndicateFormat.ShellTierIds[1]);
            Assert.AreEqual("trust", SyndicateFormat.ShellTierIds[2]);
            Assert.AreEqual("foundation", SyndicateFormat.ShellTierIds[3]);
            Assert.AreEqual("Corner Store", SyndicateFormat.ShellTierName("corner_store"));
            Assert.AreEqual("Holding Co.", SyndicateFormat.ShellTierName("holding_co"));
            Assert.AreEqual("Family Trust", SyndicateFormat.ShellTierName("trust"));
            Assert.AreEqual("Charitable Foundation", SyndicateFormat.ShellTierName("foundation"));
            Assert.AreEqual("", SyndicateFormat.ShellTierName("bogus"));
            Assert.AreEqual("Low", SyndicateFormat.ShellRiskWord(10));
            Assert.AreEqual("Medium", SyndicateFormat.ShellRiskWord(20));
            Assert.AreEqual("Medium-high", SyndicateFormat.ShellRiskWord(30));
            Assert.AreEqual("High", SyndicateFormat.ShellRiskWord(50));
            Assert.AreEqual("Holding Co. · Open · $600 / day · Medium audit risk · $1,500 clean",
                SyndicateFormat.ShellRowLine(true, "holding_co", 600, 20, 1500));
            Assert.AreEqual("Corner Store · Not formed · $200 / day · Low audit risk · $500 clean",
                SyndicateFormat.ShellRowLine(false, "corner_store", 200, 10, 500));
            Assert.AreEqual("Shell companies · 2 of 4 formed · $800 / day capacity", SyndicateFormat.ShellHeader(2, 4, 800));
            Assert.AreEqual("Shell companies · 0 of 4 formed · $0 / day capacity", SyndicateFormat.ShellHeader(0, 4, 0));
            Assert.AreEqual("$600 / day — property management with three phones.", SyndicateFormat.ShellCapacityLine("holding_co", 600));
            Assert.AreEqual("Medium audit risk — the first audit is a letter; the second is a visitor.", SyndicateFormat.ShellRiskLine(20, "holding_co"));
            Assert.AreEqual("Never audited", SyndicateFormat.ShellAuditedLine(0));
            Assert.AreEqual("Audited 1 time", SyndicateFormat.ShellAuditedLine(1));
            Assert.AreEqual("Audited 3 times", SyndicateFormat.ShellAuditedLine(3));
            Assert.IsTrue(SyndicateFormat.ShellDetailLine(true, "holding_co", 600, 20, 2).IndexOf("Audited 2 times", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.ShellDetailLine(false, "holding_co", 600, 20, 0).IndexOf("Never audited", System.StringComparison.Ordinal) < 0);
            Assert.AreEqual("Form Shell Holding Co. in Ashford? [Enter] yes · [Esc] no", SyndicateFormat.ShellFormPromptLine("holding_co", "Ashford"));
            Assert.AreEqual("Form Holding Co. in Ashford — $1,500 clean · [Enter]", SyndicateFormat.ShellActionLine(false, "holding_co", "Ashford", 1500, false));
            Assert.AreEqual("Form Shell Holding Co. in Ashford? [Enter] yes · [Esc] no", SyndicateFormat.ShellActionLine(false, "holding_co", "Ashford", 1500, true));
            Assert.AreEqual("Holding Co. is open in Red Mesa.", SyndicateFormat.ShellActionLine(true, "holding_co", "Red Mesa", 1500, false));
            Assert.AreEqual("City: Ashford", SyndicateFormat.ShellCityLine("Ashford"));
            Assert.AreEqual("", SyndicateFormat.ShellCityLine(""));
            Assert.AreEqual("No shells yet — clean money can wait.", SyndicateFormat.ShellEmptyLine);
            Assert.AreEqual("All four shells formed — the books look like a family reunion.", SyndicateFormat.ShellAllFormedLine);
        }

        [Test]
        public void Case_EvidenceKeyedToLandedCoreOrder()
        {
            Assert.AreEqual(10, SyndicateFormat.CaseNodeCount);
            string[] expectedIds = { "ev_01", "ev_02", "ev_03", "ev_04", "ev_05", "ev_06", "ev_07", "ev_08", "ev_09", "ev_10" };
            for (int i = 0; i < expectedIds.Length; i++) Assert.AreEqual(expectedIds[i], SyndicateFormat.CaseEvidenceIds[i]);
            Assert.AreEqual("Wiretap Transcripts", SyndicateFormat.CaseEvidenceTitle("ev_01"));
            Assert.AreEqual("Undercover Buys", SyndicateFormat.CaseEvidenceTitle("ev_02"));
            Assert.AreEqual("Convoy Manifests", SyndicateFormat.CaseEvidenceTitle("ev_03"));
            Assert.AreEqual("Informant Statement", SyndicateFormat.CaseEvidenceTitle("ev_04"));
            Assert.AreEqual("Shell-Company Ledgers", SyndicateFormat.CaseEvidenceTitle("ev_05"));
            Assert.AreEqual("Bribe Receipts", SyndicateFormat.CaseEvidenceTitle("ev_06"));
            Assert.AreEqual("RICO Seizure Record", SyndicateFormat.CaseEvidenceTitle("ev_07"));
            Assert.AreEqual("Coup Witness Statement", SyndicateFormat.CaseEvidenceTitle("ev_08"));
            Assert.AreEqual("Sit-Down Witness", SyndicateFormat.CaseEvidenceTitle("ev_09"));
            Assert.AreEqual("Booking Sheet", SyndicateFormat.CaseEvidenceTitle("ev_10"));
            Assert.AreEqual("", SyndicateFormat.CaseEvidenceTitle("ev_11"));
            Assert.AreEqual("", SyndicateFormat.CaseEvidenceTitle(null));
            Assert.IsTrue(SyndicateFormat.CaseEvidenceSource("ev_01").IndexOf("Wiretap", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.CaseEvidenceSource("ev_02").IndexOf("undercover buyer", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.CaseEvidenceSource("ev_03").IndexOf("convoy", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.CaseEvidenceSource("ev_04").IndexOf("snitch", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.CaseEvidenceSource("ev_05").IndexOf("shell", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.CaseEvidenceSource("ev_06").IndexOf("pillar", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.CaseEvidenceSource("ev_07").IndexOf("RICO", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.CaseEvidenceSource("ev_08").IndexOf("coup", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.CaseEvidenceSource("ev_09").IndexOf("Sit-Down", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.CaseEvidenceSource("ev_10").IndexOf("Jail", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.CaseEvidenceDefence("ev_02").IndexOf("stash house", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.CaseEvidenceDefence("ev_07").IndexOf("Contest the seizure", System.StringComparison.Ordinal) >= 0);
            Assert.AreEqual("sweep the tap", SyndicateFormat.CaseActionLabel("ev_01"));
            Assert.AreEqual("burn the stash house", SyndicateFormat.CaseActionLabel("ev_02"));
            Assert.AreEqual("lose the carbon copy", SyndicateFormat.CaseActionLabel("ev_10"));
            int[] weights = { 3, 2, 2, 3, 2, 2, 2, 2, 1, 1 };
            int sum = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                Assert.AreEqual(weights[i], SyndicateFormat.CaseDefaultWeight(expectedIds[i]), "weight " + expectedIds[i]);
                sum += weights[i];
            }
            Assert.AreEqual(20, sum);
        }

        [Test]
        public void Case_RowsPercentDismissAndNotes()
        {
            Assert.AreEqual(25, SyndicateFormat.CasePercent(5, 20));
            Assert.AreEqual(60, SyndicateFormat.CasePercent(12, 20));
            Assert.AreEqual(90, SyndicateFormat.CasePercent(18, 20));
            Assert.AreEqual(0, SyndicateFormat.CasePercent(0, 20));
            Assert.AreEqual(100, SyndicateFormat.CasePercent(25, 20));
            Assert.AreEqual("RICO case file · 25%", SyndicateFormat.CaseHeader(5, 20));
            Assert.AreEqual("RICO case file · 90%", SyndicateFormat.CaseHeader(18, 20));
            Assert.AreEqual("Task-force raids at 18 / 20", SyndicateFormat.CaseNote(5, 20));
            Assert.AreEqual("Task-force raids at 18 / 20", SyndicateFormat.CaseNote(17, 20));
            Assert.AreEqual("Case file at 18 — the feds are on the way.", SyndicateFormat.CaseNote(18, 20));
            Assert.AreEqual("Case file at 18 — the feds are on the way.", SyndicateFormat.CaseNote(20, 20));
            Assert.AreEqual("Task-force raids at 18 / 20", SyndicateFormat.CaseNoteIdle);
            Assert.AreEqual("Case file at 18 — the feds are on the way.", SyndicateFormat.CaseNoteFull);
            Assert.IsTrue(SyndicateFormat.CaseNoteIdle.IndexOf("100%", System.StringComparison.Ordinal) < 0);
            Assert.IsTrue(SyndicateFormat.CaseNoteFull.IndexOf("100%", System.StringComparison.Ordinal) < 0);
            Assert.AreEqual("RICO task force unlocks at case weight 12.", SyndicateFormat.CaseRicoNote(8, 12, 18, 20));
            Assert.AreEqual("RICO task force active — case weight 14.", SyndicateFormat.CaseRicoNote(14, 12, 18, 20));
            Assert.AreEqual("RICO case at 90% — federal agents can convict.", SyndicateFormat.CaseRicoNote(18, 12, 18, 20));
            Assert.AreEqual("Wiretap Transcripts · Weight 3 · Known", SyndicateFormat.CaseRowLine("ev_01", 3, true));
            Assert.AreEqual("Undercover Buys · Weight 2 · Not on file", SyndicateFormat.CaseRowLine("ev_02", 2, false));
            Assert.AreEqual("", SyndicateFormat.CaseRowLine("ev_99", 1, true));
            Assert.AreEqual("Wiretap planted and not swept · filed tick 120", SyndicateFormat.CaseObtainedLine("ev_01", true, 120));
            Assert.AreEqual("Wiretap planted and not swept · Not yet on file", SyndicateFormat.CaseObtainedLine("ev_01", false, 0));
            Assert.AreEqual("[D] Dismiss — sweep the tap · $150 clean", SyndicateFormat.CaseActionLine("ev_01", 150));
            Assert.AreEqual("[D] Dismiss — sweep the tap · $75 clean", SyndicateFormat.CaseActionLine("ev_01", 75));
            Assert.AreEqual("Dismiss Wiretap Transcripts? $150 clean · [Enter] yes · [Esc] no", SyndicateFormat.CaseDismissConfirmLine("ev_01", 150));
            Assert.IsTrue(SyndicateFormat.CaseDetailLine("ev_01").IndexOf("Four hours of your voice", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.CaseDetailLine("ev_01").IndexOf("Sweep the tap", System.StringComparison.Ordinal) >= 0);
            Assert.AreEqual(WarTone.Muted, SyndicateFormat.CaseTone(false, 3));
            Assert.AreEqual(WarTone.Red, SyndicateFormat.CaseTone(true, 3));
            Assert.AreEqual(WarTone.Amber, SyndicateFormat.CaseTone(true, 2));
            Assert.AreEqual("Case file is empty — keep your head down and it stays that way.", SyndicateFormat.CaseEmptyLine);
        }

        [Test]
        public void LawTierLabelsAndLines()
        {
            Assert.AreEqual("Beat cops", SyndicateFormat.LawTierName("beat_cops"));
            Assert.AreEqual("Vice & Narcotics", SyndicateFormat.LawTierName("vice_narcotics"));
            Assert.AreEqual("State Troopers", SyndicateFormat.LawTierName("state_troopers"));
            Assert.AreEqual("RICO Task Force", SyndicateFormat.LawTierName("rico_task_force"));
            Assert.AreEqual("", SyndicateFormat.LawTierName("bogus"));
            Assert.AreEqual("Law tier: State Troopers", SyndicateFormat.LawTierLine("state_troopers"));
            Assert.AreEqual("", SyndicateFormat.LawTierLine(""));
            Assert.IsTrue(SyndicateFormat.LawTierNote("beat_cops").IndexOf("Heat", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.LawTierNote("vice_narcotics").IndexOf("raid", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.LawTierNote("state_troopers").IndexOf("convoy", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.LawTierNote("rico_task_force").IndexOf("seizure", System.StringComparison.Ordinal) >= 0);
            Assert.AreEqual("Law tier: RICO Task Force", SyndicateFormat.CaseLawLine("RICO Task Force"));
            Assert.AreEqual("", SyndicateFormat.CaseLawLine(""));
        }

        [Test]
        public void Endings_CopyGatesAndStrip()
        {
            Assert.AreEqual(4, SyndicateFormat.EndingIds.Length);
            Assert.AreEqual("Iron Don", SyndicateFormat.EndingShortTitle("ending_untouchable"));
            Assert.AreEqual("Legitimate Tycoon", SyndicateFormat.EndingShortTitle("ending_kingpin"));
            Assert.AreEqual("King of Ashes", SyndicateFormat.EndingShortTitle("ending_fall"));
            Assert.AreEqual("The Ghost", SyndicateFormat.EndingShortTitle("ending_ghost"));
            Assert.AreEqual("", SyndicateFormat.EndingShortTitle("ending_bogus"));
            Assert.AreEqual("The Iron Don", SyndicateFormat.EndingTitle("ending_untouchable"));
            Assert.AreEqual("The Legitimate Tycoon", SyndicateFormat.EndingTitle("ending_kingpin"));
            Assert.AreEqual("King of Ashes", SyndicateFormat.EndingTitle("ending_fall"));
            Assert.AreEqual("The Ghost", SyndicateFormat.EndingTitle("ending_ghost"));
            Assert.AreEqual("ENDING · BEAT THE CASE", SyndicateFormat.EndingKicker("ending_untouchable"));
            Assert.AreEqual("ENDING · CLEAN GETAWAY", SyndicateFormat.EndingKicker("ending_kingpin"));
            Assert.AreEqual("ENDING · RICO CONVICTION", SyndicateFormat.EndingKicker("ending_fall"));
            Assert.AreEqual("ENDING · GHOST", SyndicateFormat.EndingKicker("ending_ghost"));
            Assert.AreEqual("BEAT THE CASE · THE HEARTLAND BOSS", SyndicateFormat.EndingTagline("ending_untouchable"));
            Assert.AreEqual("CLEAN MONEY · CLEAN HANDS · CLEAN GETAWAY", SyndicateFormat.EndingTagline("ending_kingpin"));
            Assert.AreEqual("RICO CONVICTION · THE EMPIRE BURNS", SyndicateFormat.EndingTagline("ending_fall"));
            Assert.AreEqual("WALK AWAY · NEW NAME · NO FORWARDING ADDRESS", SyndicateFormat.EndingTagline("ending_ghost"));
            Assert.IsTrue(SyndicateFormat.EndingEpilogue("ending_fall").IndexOf("18 of 20", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.EndingEpilogue("ending_fall").IndexOf("100 %", System.StringComparison.Ordinal) < 0);
            Assert.IsTrue(SyndicateFormat.EndingEpilogue("ending_untouchable").IndexOf("courthouse", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.EndingEpilogue("ending_ghost").IndexOf("passport", System.StringComparison.Ordinal) >= 0);
            Assert.AreEqual("", SyndicateFormat.EndingEpilogue("ending_bogus"));
            Assert.AreEqual("Control every city with the case file under 18 / 20", SyndicateFormat.EndingGateText("ending_untouchable", 18, 20, 2, 10000, 5000));
            Assert.AreEqual("Finish the finale with 2 shells formed or $10,000 laundered", SyndicateFormat.EndingGateText("ending_kingpin", 18, 20, 2, 10000, 5000));
            Assert.AreEqual("Case file at 18 / 20 with the RICO Task Force active", SyndicateFormat.EndingGateText("ending_fall", 18, 20, 2, 10000, 5000));
            Assert.AreEqual("Walk away with $5,000 dirty", SyndicateFormat.EndingGateText("ending_ghost", 18, 20, 2, 10000, 5000));
            Assert.AreEqual("\u2713", SyndicateFormat.EndingGateWord("ending_fall", false, true));
            Assert.AreEqual("available", SyndicateFormat.EndingGateWord("ending_fall", true, false));
            Assert.AreEqual("locked", SyndicateFormat.EndingGateWord("ending_fall", false, false));
            Assert.AreEqual("Endings: Iron Don locked · Legitimate Tycoon available · King of Ashes locked · The Ghost locked",
                SyndicateFormat.EndingsLine(false, true, false, false, ""));
            Assert.AreEqual("Endings: Iron Don locked · Legitimate Tycoon locked · King of Ashes locked · The Ghost \u2713",
                SyndicateFormat.EndingsLine(false, false, false, false, "ending_ghost"));
            Assert.AreEqual("Day 214 · 8 cities · $412,000 dirty earned · case file 60%", SyndicateFormat.EndingStatsLine(214, 8, 412000, 12, 20));
            Assert.AreEqual("Day 1 · 1 city · $0 dirty earned · case file 0%", SyndicateFormat.EndingStatsLine(1, 1, 0, 0, 20));
            Assert.AreEqual("Day 1 · 0 cities · $0 dirty earned · case file 0%", SyndicateFormat.EndingStatsLine(0, 0, -5, 0, 0));
            Assert.AreEqual("[Enter] Return to title", SyndicateFormat.EndingHint);
            Assert.AreEqual("Return to the title", SyndicateFormat.EndingReturnLabel);
        }

        [Test]
        public void Stories_RowsStateAndCoreRewards()
        {
            Assert.AreEqual(6, SyndicateFormat.SideRowsPerPage);
            Assert.AreEqual(12, SyndicateFormat.SideTemplateCount);
            Assert.AreEqual("side_01", SyndicateFormat.SideStoryIds()[0]);
            Assert.AreEqual("side_12", SyndicateFormat.SideStoryIds()[11]);
            Assert.AreEqual("The Chili Cook-Off", SyndicateFormat.SideStoryTitle("side_01"));
            Assert.AreEqual("The Mayor's IOU", SyndicateFormat.SideStoryTitle("side_05"));
            Assert.AreEqual("The Farewell Tribute", SyndicateFormat.SideStoryTitle("side_12"));
            Assert.AreEqual("side_99", SyndicateFormat.SideStoryTitle("side_99"));
            Assert.IsTrue(SyndicateFormat.SideStoryHook("side_01").IndexOf("county fair", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.SideChoiceLabel("side_01", 0).IndexOf("fairgrounds", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.SideChoiceLabel("side_01", 1).IndexOf("rival's jar", System.StringComparison.Ordinal) >= 0);
            Assert.AreEqual("", SyndicateFormat.SideChoiceLabel("side_01", 2));
            Assert.AreEqual("", SyndicateFormat.SideChoiceLabel("side_99", 0));
            // reward previews follow the seeded Core seeder worldEffects (choice 0 / alt choice 1)
            Assert.AreEqual("Take: +$80 dirty · Alt: +2 Respect", SyndicateFormat.SideStoryReward("side_01"));
            Assert.AreEqual("Take: +$150 clean · Alt: +$60 dirty", SyndicateFormat.SideStoryReward("side_02"));
            Assert.IsTrue(SyndicateFormat.SideStoryReward("side_05").IndexOf("ev_09", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(SyndicateFormat.SideStoryReward("side_10").IndexOf("Heat -10", System.StringComparison.Ordinal) >= 0);
            Assert.AreEqual("Take: +$200 dirty · +5 Respect · Alt: +$100 clean", SyndicateFormat.SideStoryReward("side_12"));
            Assert.AreEqual("", SyndicateFormat.SideStoryReward("side_99"));
            Assert.AreEqual("Active", SyndicateFormat.SideStateWord(true, true, true));
            Assert.AreEqual("Available", SyndicateFormat.SideStateWord(false, true, true));
            Assert.AreEqual("Done", SyndicateFormat.SideStateWord(false, false, true));
            Assert.AreEqual("Locked", SyndicateFormat.SideStateWord(false, false, false));
            Assert.AreEqual(WarTone.Amber, SyndicateFormat.SideStateTone("Active"));
            Assert.AreEqual(WarTone.Green, SyndicateFormat.SideStateTone("Available"));
            Assert.AreEqual(WarTone.Muted, SyndicateFormat.SideStateTone("Done"));
            Assert.AreEqual("Active · The Mayor's IOU", SyndicateFormat.SideRowLine("Active", "The Mayor's IOU"));
            Assert.AreEqual("The Mayor's IOU", SyndicateFormat.SideRowLine("", "The Mayor's IOU"));
            Assert.IsTrue(SyndicateFormat.SideDetailLine("side_01").IndexOf("Reward: Take:", System.StringComparison.Ordinal) >= 0);
            Assert.AreEqual("Stories · 1 active · 12 templates", SyndicateFormat.SideHeader(1, 12));
            Assert.IsTrue(SyndicateFormat.SideActiveCard("side_05").StartsWith("Active · The Mayor's IOU — ", System.StringComparison.Ordinal));
            Assert.IsTrue(SyndicateFormat.SideActiveCard("side_05").IndexOf("Reward: ", System.StringComparison.Ordinal) >= 0);
            Assert.AreEqual("", SyndicateFormat.SideActiveCard(""));
            Assert.AreEqual("[Enter] Resolve The Mayor's IOU · [1] Take the deal · [2] Pass", SyndicateFormat.SideActionLine("The Mayor's IOU", true, false));
            Assert.AreEqual("Resolve The Mayor's IOU? [1] Take the deal · [2] Pass · [Esc] no", SyndicateFormat.SideActionLine("The Mayor's IOU", true, true));
            Assert.AreEqual("", SyndicateFormat.SideActionLine("The Mayor's IOU", false, false));
            Assert.AreEqual(2, SyndicateFormat.SidePageCount(12));
            Assert.AreEqual(1, SyndicateFormat.SidePageCount(0));
            Assert.AreEqual("No side work on the notice board — the director will find you when things line up.", SyndicateFormat.SideEmptyLine);
        }

        [Test]
        public void Mods_HeaderRowsAndFolder()
        {
            Assert.AreEqual(8, SyndicateFormat.ModMaxRows);
            Assert.AreEqual("Mods · 0 files loaded · 0 errors", SyndicateFormat.ModsHeader(null));
            Assert.AreEqual("Mods · 0 files loaded · 0 errors", SyndicateFormat.ModsHeader(new List<SyndicateFormat.ModSummary>()));
            List<SyndicateFormat.ModSummary> mods = new List<SyndicateFormat.ModSummary>();
            mods.Add(SyndicateFormat.ModSummary.LoadedFile("heartland_extra.json", "products 2 · cities 1 · storylets 4"));
            mods.Add(SyndicateFormat.ModSummary.LoadedFile("cheap_parts.json", "ingredients 3"));
            mods.Add(SyndicateFormat.ModSummary.RejectedFile("broken.json", "line 4: unknown key \"ingredients\""));
            Assert.AreEqual("Mods · 2 files loaded · 1 errors", SyndicateFormat.ModsHeader(mods));
            Assert.AreEqual("heartland_extra.json · Loaded", SyndicateFormat.ModRowLine(mods[0]));
            Assert.AreEqual("Overrides: products 2 · cities 1 · storylets 4", SyndicateFormat.ModDetailLine(mods[0]));
            Assert.AreEqual("Overrides: ingredients 3", SyndicateFormat.ModDetailLine(mods[1]));
            Assert.AreEqual("broken.json · Rejected", SyndicateFormat.ModRowLine(mods[2]));
            Assert.AreEqual("Rejected — line 4: unknown key \"ingredients\"", SyndicateFormat.ModDetailLine(mods[2]));
            Assert.AreEqual("No overrides", SyndicateFormat.ModDetailLine(SyndicateFormat.ModSummary.LoadedFile("empty.json", "")));
            Assert.AreEqual("Rejected — unknown error", SyndicateFormat.ModDetailLine(SyndicateFormat.ModSummary.RejectedFile("bad.json", "")));
            Assert.AreEqual(WarTone.Green, SyndicateFormat.ModTone(mods[0]));
            Assert.AreEqual(WarTone.Red, SyndicateFormat.ModTone(mods[2]));
            Assert.AreEqual(WarTone.Muted, SyndicateFormat.ModTone(null));
            Assert.AreEqual("Mods folder: /Users/x/Library/Mods/", SyndicateFormat.ModsFolderLine("/Users/x/Library/Mods/"));
            Assert.AreEqual("Mods folder: persistentDataPath/Mods/", SyndicateFormat.ModsFolderLine(""));
            Assert.AreEqual("Mods folder: persistentDataPath/Mods/", SyndicateFormat.ModsFolderLine(null));
            Assert.AreEqual("No mods loaded — drop *.json overrides into the Mods folder.", SyndicateFormat.ModEmptyLine);
            Assert.AreEqual("", SyndicateFormat.ModRowLine(null));
            Assert.AreEqual("", SyndicateFormat.ModDetailLine(null));
        }

        [Test]
        public void NullAndBogusInputsAreSafe()
        {
            Assert.AreEqual(" | Grudge 0 |  | Skim none · Coup 0% · Snitch low", SyndicateFormat.NemesisRowLine(null, null, null, null, 0, 0, 0, null));
            Assert.IsTrue(SyndicateFormat.NemesisRowLine(null, null, null, null, -5, 500, -1, null).Length > 0);
            Assert.IsTrue(SyndicateFormat.NemesisStrikeConfirmLine(null, 0, 0, 0, 0).StartsWith("Strike ? $0 dirty", System.StringComparison.Ordinal));
            Assert.AreEqual("", SyndicateFormat.SitDownMoveLine(null, false));
            Assert.AreEqual("", SyndicateFormat.SitDownMoveHint(null));
            Assert.AreEqual("", SyndicateFormat.SitDownOutcomeLine(null, null));
            Assert.AreEqual("", SyndicateFormat.ShellTierName(null));
            Assert.AreEqual("$0 / day", SyndicateFormat.ShellCapacityLine(null, 0));
            Assert.AreEqual("", SyndicateFormat.CaseActionLine(null, 150));
            Assert.AreEqual("[D] Dismiss — sweep the tap · $0 clean", SyndicateFormat.CaseActionLine("ev_01", 0));
            Assert.AreEqual("", SyndicateFormat.CaseEvidenceDescription(null));
            Assert.AreEqual("", SyndicateFormat.EndingTitle(null));
            Assert.AreEqual("", SyndicateFormat.EndingKicker("nope"));
            Assert.AreEqual("", SyndicateFormat.EndingGateText(null, 18, 20, 2, 10000, 5000));
            Assert.AreEqual("", SyndicateFormat.SideStoryHook(null));
            Assert.AreEqual("", SyndicateFormat.SideDetailLine(null));
            Assert.AreEqual("Endings: Iron Don locked · Legitimate Tycoon locked · King of Ashes locked · The Ghost locked",
                SyndicateFormat.EndingsLine(false, false, false, false, null));
            Assert.AreEqual("Day 1 · 0 cities · $0 dirty earned · case file 0%", SyndicateFormat.EndingStatsLine(-3, -1, -9, 0, 20));
        }
    }
}
#endif
