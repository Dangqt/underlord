#if UNITY_EDITOR
// UNITY_EDITOR guard: WarRoomFormat lives in the UL.Gameplay assembly (namespace Underlord.UI,
// Scripts/Gameplay/Economy/WarRoomFormat.cs) so this EditMode assembly (UL.Core + UL.Gameplay)
// can test it directly. Tools/CoreVerifier compiles Tests/EditMode/**/*.cs engine-free WITHOUT
// the gameplay/UI assemblies, so this file is compiled out there (Unity's EditMode assembly
// defines UNITY_EDITOR, so the tests run in Unity's Test Runner and in Tools/WarRoomVerifier,
// which defines UNITY_EDITOR too). If CoreVerifier should compile it instead, add
// WarRoomFormatTests.cs to the Exclude list in Tools/CoreVerifier/CoreVerifier.csproj (same as
// TickReportFormatTests.cs) and drop the guard.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure text tests for WarRoomFormat (War Room screens, hud-spec section 21).</summary>
    [TestFixture]
    public class WarRoomFormatTests
    {
        [Test]
        public void Frame_TitleHintTabs()
        {
            Assert.AreEqual("War Room", WarRoomFormat.Title);
            Assert.AreEqual("[1-6] tab · [Up/Down] row · [A/D] act · [Enter] confirm · [Esc] close", WarRoomFormat.Hint);
            Assert.AreEqual(6, WarRoomFormat.TabCount);
            Assert.AreEqual(6, WarRoomFormat.TabLabels.Length);
            Assert.AreEqual("> 1 Lieutenants", WarRoomFormat.TabLabel(0, true));
            Assert.AreEqual("1 Lieutenants", WarRoomFormat.TabLabel(0, false));
            Assert.AreEqual("6 Quests", WarRoomFormat.TabLabel(5, false));
            Assert.AreEqual("", WarRoomFormat.TabLabel(9, false));
            Assert.AreEqual("Lieutenants", WarRoomFormat.TabWord(0));
            Assert.AreEqual("Quests", WarRoomFormat.TabWord(5));
            Assert.AreEqual("", WarRoomFormat.TabWord(-1));
        }

        [Test]
        public void Money_SignedAndPlain()
        {
            Assert.AreEqual("$1,234", WarRoomFormat.Money(1234));
            Assert.AreEqual("-$150", WarRoomFormat.Money(-150));
            Assert.AreEqual("$0", WarRoomFormat.Money(0));
            Assert.AreEqual("+$48", WarRoomFormat.SignedMoney(48));
            Assert.AreEqual("-$12", WarRoomFormat.SignedMoney(-12));
            Assert.AreEqual("+$0", WarRoomFormat.SignedMoney(0));
        }

        [Test]
        public void ErrorLine_CoreCashShortfallsAndGeneric()
        {
            Assert.AreEqual("", WarRoomFormat.ErrorLine(""));
            Assert.AreEqual("", WarRoomFormat.ErrorLine(null));
            Assert.AreEqual("Not enough clean cash — need $20, have $8.", WarRoomFormat.ErrorLine("insufficient clean cash: need $20, have $8"));
            Assert.AreEqual("Not enough dirty cash — need $100, have $30.", WarRoomFormat.ErrorLine("insufficient dirty cash: need $100, have $30"));
            Assert.AreEqual("Cooldown: 5 ticks left.", WarRoomFormat.ErrorLine("cooldown: 5 ticks left"));
            Assert.AreEqual("Already active: 'lt_01'.", WarRoomFormat.ErrorLine("already active: 'lt_01'"));
            Assert.AreEqual("Already active.", WarRoomFormat.ErrorLine("already active."));
        }

        [Test]
        public void Lieutenants_NamesAndRows()
        {
            Assert.AreEqual("Bookkeeper", WarRoomFormat.ArchetypeName("bookkeeper"));
            Assert.AreEqual("Muscle", WarRoomFormat.ArchetypeName("muscle"));
            Assert.AreEqual("mystery", WarRoomFormat.ArchetypeName("mystery"));
            Assert.AreEqual("Della Mae Hobbs · Bookkeeper", WarRoomFormat.LieutenantNameLine("Della Mae Hobbs", "bookkeeper"));
            Assert.AreEqual("Bookkeeper", WarRoomFormat.LieutenantNameLine("", "bookkeeper"));
            Assert.AreEqual("Unassigned", WarRoomFormat.LieutenantCityLine("", ""));
            Assert.AreEqual("Ashford", WarRoomFormat.LieutenantCityLine("Ashford", ""));
            Assert.AreEqual("Ashford · Downtown", WarRoomFormat.LieutenantCityLine("Ashford", "Downtown"));
            Assert.AreEqual("Morale 62 · Loyalty 70 · Grudge 12", WarRoomFormat.LieutenantStatsLine(62, 70, 12));
            Assert.AreEqual("Morale 100 · Loyalty 0 · Grudge 0", WarRoomFormat.LieutenantStatsLine(150, -5, 0));
            Assert.AreEqual("$20/day", WarRoomFormat.LieutenantWageLine(20));
            Assert.AreEqual("No wage", WarRoomFormat.LieutenantWageLine(0));
            Assert.AreEqual("Wage $14 · Morale 62 · Loyalty 70 · Grudge 12", WarRoomFormat.LieutenantSummaryLine(14, 62, 70, 12));
        }

        [Test]
        public void Lieutenants_StateWordsAndBands()
        {
            Assert.AreEqual("Devoted", WarRoomFormat.LieutenantStatusWord("active", 60));
            Assert.AreEqual("Devoted", WarRoomFormat.LieutenantStatusWord("active", 80));
            Assert.AreEqual("Restless", WarRoomFormat.LieutenantStatusWord("active", 59));
            Assert.AreEqual("Restless", WarRoomFormat.LieutenantStatusWord("active", 30));
            Assert.AreEqual("Mutinous", WarRoomFormat.LieutenantStatusWord("active", 29));
            Assert.AreEqual("Mutinous", WarRoomFormat.LieutenantStatusWord("active", 0));
            Assert.AreEqual("Quit", WarRoomFormat.LieutenantStatusWord("quit", 70));
            Assert.AreEqual("Betrayed", WarRoomFormat.LieutenantStatusWord("betrayed", 70));
            Assert.AreEqual("Unassigned", WarRoomFormat.LieutenantStatusWord("unassigned", 70));
            Assert.AreEqual(WarTone.Green, WarRoomFormat.LieutenantStatusTone("active", 70));
            Assert.AreEqual(WarTone.Amber, WarRoomFormat.LieutenantStatusTone("active", 40));
            Assert.AreEqual(WarTone.Red, WarRoomFormat.LieutenantStatusTone("active", 10));
            Assert.AreEqual(WarTone.Red, WarRoomFormat.LieutenantStatusTone("betrayed", 90));
            Assert.AreEqual(WarTone.Muted, WarRoomFormat.LieutenantStatusTone("quit", 90));
            Assert.AreEqual(WarTone.Muted, WarRoomFormat.LieutenantStatusTone("unassigned", 90));
        }

        [Test]
        public void Lieutenants_HeaderPagingAndAlerts()
        {
            Assert.AreEqual("26 lieutenants · 9 unassigned · page 1 / 4", WarRoomFormat.LieutenantHeader(26, 9, 1, 4));
            Assert.AreEqual("1 lieutenant · 0 unassigned · page 1 / 1", WarRoomFormat.LieutenantHeader(1, 0, 1, 1));
            Assert.AreEqual(1, WarRoomFormat.PageCount(0, 8));
            Assert.AreEqual(1, WarRoomFormat.PageCount(8, 8));
            Assert.AreEqual(2, WarRoomFormat.PageCount(9, 8));
            Assert.AreEqual(4, WarRoomFormat.PageCount(26, 8));
            Assert.AreEqual(
                "Betrayal risk: Ollie Strickland is Mutinous (loyalty 18) — pay them or move the stock.",
                WarRoomFormat.BetrayalRiskLine("Ollie Strickland", true, 18));
            Assert.AreEqual("", WarRoomFormat.BetrayalRiskLine("Ollie Strickland", true, 30));
            Assert.AreEqual("", WarRoomFormat.BetrayalRiskLine("Ollie Strickland", false, 5));
            Assert.AreEqual("DEFECTION: Ollie Strickland is talking to Iron Hogs MC.", WarRoomFormat.DefectionLine("Ollie Strickland", "Iron Hogs MC"));
            Assert.AreEqual("DEFECTION: Ollie Strickland is talking to a rival crew.", WarRoomFormat.DefectionLine("Ollie Strickland", ""));
        }

        [Test]
        public void Lieutenants_ActionsFiltersEmpty()
        {
            Assert.AreEqual("Assign to Red Mesa", WarRoomFormat.AssignActionLine("Red Mesa"));
            Assert.AreEqual("Assign", WarRoomFormat.AssignActionLine(""));
            Assert.AreEqual("Pay $20 clean", WarRoomFormat.PayActionLine(20));
            Assert.AreEqual("Pay", WarRoomFormat.PayActionLine(0));
            Assert.AreEqual("Dismiss Della Mae? [Enter] yes · [Esc] no", WarRoomFormat.DismissConfirmLine("Della Mae"));
            Assert.AreEqual("Filter: All", WarRoomFormat.FilterLine(0));
            Assert.AreEqual("Filter: Unassigned", WarRoomFormat.FilterLine(1));
            Assert.AreEqual("Filter: Assigned", WarRoomFormat.FilterLine(2));
            Assert.AreEqual("No lieutenants on the payroll yet — hire a hand and give them a crew.", WarRoomFormat.FilterEmptyLine(0));
            Assert.AreEqual("Nobody is unassigned.", WarRoomFormat.FilterEmptyLine(1));
            Assert.AreEqual("Everyone is on a city.", WarRoomFormat.FilterEmptyLine(2));
            Assert.AreEqual("[P] Pay $20 clean · [X] dismiss", WarRoomFormat.LieutenantActionLine("active", 20, "Red Mesa", false, "Della"));
            Assert.AreEqual("Dismiss Della? [Enter] yes · [Esc] no", WarRoomFormat.LieutenantActionLine("active", 20, "Red Mesa", true, "Della"));
            Assert.AreEqual("[A] Assign to Red Mesa", WarRoomFormat.LieutenantActionLine("unassigned", 20, "Red Mesa", false, "Della"));
        }

        [Test]
        public void Civic_PillarsAndStates()
        {
            Assert.AreEqual("Sheriff", WarRoomFormat.PillarName("sheriff"));
            Assert.AreEqual("District Judge", WarRoomFormat.PillarName("judge"));
            Assert.AreEqual("Mayor", WarRoomFormat.PillarName("mayor"));
            Assert.AreEqual("Union Boss", WarRoomFormat.PillarName("union_boss"));
            Assert.AreEqual("Cold", WarRoomFormat.PillarStateWord(0));
            Assert.AreEqual("Cold", WarRoomFormat.PillarStateWord(24));
            Assert.AreEqual("Listening", WarRoomFormat.PillarStateWord(25));
            Assert.AreEqual("Listening", WarRoomFormat.PillarStateWord(49));
            Assert.AreEqual("In your pocket", WarRoomFormat.PillarStateWord(50));
            Assert.AreEqual("In your pocket", WarRoomFormat.PillarStateWord(100));
            Assert.AreEqual(WarTone.Muted, WarRoomFormat.PillarStateTone(10));
            Assert.AreEqual(WarTone.Amber, WarRoomFormat.PillarStateTone(30));
            Assert.AreEqual(WarTone.Green, WarRoomFormat.PillarStateTone(50));
            Assert.AreEqual("Sheriff · Listening", WarRoomFormat.PillarRowLine("sheriff", 47));
            Assert.AreEqual("Favor 47 / 50", WarRoomFormat.PillarFavorLine(47));
            Assert.AreEqual(0.5f, WarRoomFormat.PillarFavorFraction(50), 1e-6f);
            Assert.AreEqual(1f, WarRoomFormat.PillarFavorFraction(150), 1e-6f);
            Assert.AreEqual("Ashford — civic pillars", WarRoomFormat.PillarHeader("Ashford"));
            Assert.AreEqual("Requires Level 3", WarRoomFormat.RequiresLevelLine(3));
        }

        [Test]
        public void Civic_CopyAndBribeLines()
        {
            Assert.AreEqual("The Sheriff is already in your pocket.", WarRoomFormat.PillarPocketLine("sheriff"));
            Assert.AreEqual("The District Judge is already in your pocket.", WarRoomFormat.PillarPocketLine("judge"));
            Assert.AreEqual("Bribe — $100 dirty · favor +25", WarRoomFormat.PillarBribeLine(100, 25));
            Assert.AreEqual("[1] Bribe — $100 dirty", WarRoomFormat.PillarActionLine(100));
            Assert.AreEqual("No favors on the books in Red Mesa yet — every desk starts Cold.", WarRoomFormat.PillarEmptyLine("Red Mesa"));
            Assert.AreEqual("No favors on the books in this city yet — every desk starts Cold.", WarRoomFormat.PillarEmptyLine(""));
            Assert.AreEqual("[Donate] Campaign fund (flavour)", WarRoomFormat.PillarMenuLine("sheriff", 0));
            Assert.AreEqual("[Favor] Forgive the riverboat marker (flavour)", WarRoomFormat.PillarMenuLine("judge", 1));
            Assert.AreEqual("[Leverage] The union-fixed vote (flavour)", WarRoomFormat.PillarMenuLine("mayor", 2));
            Assert.AreEqual("[Donate] Strike fund (flavour)", WarRoomFormat.PillarMenuLine("union_boss", 0));
            Assert.AreEqual("", WarRoomFormat.PillarMenuLine("sheriff", 3));
            Assert.AreEqual(4, WarRoomFormat.PillarOrder.Length);
            Assert.IsTrue(WarRoomFormat.PillarRoleLine("sheriff").Length > 10);
            Assert.IsTrue(WarRoomFormat.PillarBenefitLine("judge").IndexOf("4 ticks", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(WarRoomFormat.PillarBenefitLine("judge").IndexOf("20% → 10%", System.StringComparison.Ordinal) >= 0);
            Assert.IsFalse(WarRoomFormat.PillarBenefitLine("judge").IndexOf("15%", System.StringComparison.Ordinal) >= 0);
        }

        [Test]
        public void Convoy_RowsAndDispatch()
        {
            Assert.AreEqual("Millport → Ashford", WarRoomFormat.ConvoyRouteLine("Millport", "Ashford"));
            Assert.AreEqual("Sealed Packs ×6", WarRoomFormat.ConvoyCargoLine("Sealed Packs", 6));
            Assert.AreEqual("ETA 3 ticks", WarRoomFormat.ConvoyEtaLine(3));
            Assert.AreEqual("ETA 1 tick", WarRoomFormat.ConvoyEtaLine(1));
            Assert.AreEqual("Arrived", WarRoomFormat.ConvoyEtaLine(0));
            Assert.AreEqual("Low", WarRoomFormat.ConvoyRiskWord(0.1f));
            Assert.AreEqual("Medium", WarRoomFormat.ConvoyRiskWord(0.3f));
            Assert.AreEqual("High", WarRoomFormat.ConvoyRiskWord(0.6f));
            Assert.AreEqual("Risk Medium", WarRoomFormat.ConvoyRiskLine(0.3f));
            Assert.AreEqual("On the road", WarRoomFormat.ConvoyStatusWord("en_route"));
            Assert.AreEqual("Arrived", WarRoomFormat.ConvoyStatusWord("arrived"));
            Assert.AreEqual("Intercepted", WarRoomFormat.ConvoyStatusWord("intercepted"));
            Assert.AreEqual("Millport → Ashford · Sealed Packs ×6 · ETA 3 ticks · Risk Medium · On the road",
                WarRoomFormat.ConvoyRowLine("Millport", "Ashford", "Sealed Packs", 6, 3, 0.3f, "en_route"));
            Assert.AreEqual("Convoys · 2 on the road · 1 at a weigh station", WarRoomFormat.ConvoySummary(2, 1));
            Assert.AreEqual("Dispatch: Millport → Ashford · Sealed Packs ×6 · ETA 4 ticks · Risk Medium",
                WarRoomFormat.DispatchSummaryLine("Millport", "Ashford", "Sealed Packs", 6, 4, 0.3f));
            Assert.AreEqual("From: Millport", WarRoomFormat.DispatchFromLine("Millport"));
            Assert.AreEqual("To: Ashford", WarRoomFormat.DispatchToLine("Ashford"));
            Assert.AreEqual("Product: Sealed Packs", WarRoomFormat.DispatchProductLine("Sealed Packs"));
            Assert.AreEqual("Units: 6", WarRoomFormat.DispatchUnitsLine(6));
        }

        [Test]
        public void Convoy_WeighPrompt()
        {
            Assert.AreEqual("Weigh station — Sealed Packs ×6", WarRoomFormat.WeighTitle("Sealed Packs", 6));
            Assert.AreEqual("State troopers are inspecting trucks on the highway. Choose:", WarRoomFormat.WeighText);
            Assert.AreEqual("[1] Bribe the trooper ($75)", WarRoomFormat.WeighOptionLine(0, 75));
            Assert.AreEqual("[2] Turn back (lose 1 tick)", WarRoomFormat.WeighOptionLine(1, 75));
            Assert.AreEqual("[3] Run it (risk confiscation)", WarRoomFormat.WeighOptionLine(2, 75));
            Assert.AreEqual("", WarRoomFormat.WeighOptionLine(3, 75));
            Assert.AreEqual("The trooper waves the truck through.", WarRoomFormat.WeighResultClear);
            Assert.AreEqual("The convoy turns back — ETA +1 tick.", WarRoomFormat.WeighResultTurnedBack);
            Assert.AreEqual("The convoy is impounded — cargo lost.", WarRoomFormat.WeighResultImpounded);
        }

        [Test]
        public void Market_DemandLines()
        {
            Assert.AreEqual("Market · Ashford", WarRoomFormat.MarketHeader("Ashford"));
            Assert.AreEqual("▲", WarRoomFormat.DemandArrow(1.12f));
            Assert.AreEqual("▼", WarRoomFormat.DemandArrow(0.85f));
            Assert.AreEqual("—", WarRoomFormat.DemandArrow(1.0f));
            Assert.AreEqual("rising", WarRoomFormat.DemandWord(1.12f));
            Assert.AreEqual("falling", WarRoomFormat.DemandWord(0.85f));
            Assert.AreEqual("steady", WarRoomFormat.DemandWord(1.003f));
            Assert.AreEqual("+12%", WarRoomFormat.DemandPercent(1.12f));
            Assert.AreEqual("-15%", WarRoomFormat.DemandPercent(0.85f));
            Assert.AreEqual("", WarRoomFormat.DemandPercent(1.0f));
            Assert.AreEqual("▲ rising +12%", WarRoomFormat.MarketDemandLine(1.12f));
            Assert.AreEqual("▼ falling -15%", WarRoomFormat.MarketDemandLine(0.85f));
            Assert.AreEqual("— steady", WarRoomFormat.MarketDemandLine(1.0f));
            Assert.AreEqual("Herb ▲ rising +12%", WarRoomFormat.MarketRowLine("Herb", 1.12f));
            Assert.AreEqual("Herb ▲ rising +12% · Craze: Munchies · Saturated", WarRoomFormat.MarketRowLine("Herb", 1.12f, "Munchies", true));
            Assert.AreEqual(WarTone.Amber, WarRoomFormat.MarketTone(1.12f));
            Assert.AreEqual(WarTone.Muted, WarRoomFormat.MarketTone(0.9f));
            Assert.AreEqual(WarTone.Cream, WarRoomFormat.MarketTone(1f));
            Assert.AreEqual("Nothing on the board yet — the market is steady.", WarRoomFormat.MarketEmptyLine);
        }

        [Test]
        public void Fronts_PerksAndRows()
        {
            Assert.AreEqual(10, WarRoomFormat.PerkOrder.Length);
            Assert.AreEqual("Happy Hour", WarRoomFormat.PerkName("perk_happy_hour"));
            Assert.AreEqual("Green Thumb", WarRoomFormat.PerkName("perk_green_thumb"));
            Assert.AreEqual("Clean Titles", WarRoomFormat.PerkName("perk_clean_titles"));
            Assert.AreEqual("Happy Hour · +1 income/tick per owned site", WarRoomFormat.PerkHudCopy("perk_happy_hour"));
            Assert.AreEqual("Green Thumb · +0.05 production quality", WarRoomFormat.PerkHudCopy("perk_green_thumb"));
            Assert.AreEqual("Velvet Rope · +$100 dirty cap", WarRoomFormat.PerkHudCopy("perk_velvet_rope"));
            Assert.IsTrue(WarRoomFormat.PerkBenefit("perk_clean_titles").IndexOf("integrity", System.StringComparison.Ordinal) >= 0);
            Assert.AreEqual("Every owned site in that city earns +1 income per tick.", WarRoomFormat.PerkBenefit("perk_happy_hour"));
            Assert.IsTrue(WarRoomFormat.PerkBenefit("perk_no_tell").IndexOf("audit heat", System.StringComparison.Ordinal) >= 0);
            Assert.IsTrue(WarRoomFormat.PerkBenefit("perk_velvet_rope").IndexOf("$100", System.StringComparison.Ordinal) >= 0);
            Assert.AreEqual("Fronts & perks · 6 of 10 active", WarRoomFormat.FrontHeader(6, 10));
            Assert.AreEqual("The Rusty Spur — Active · Happy Hour · +1 income/tick per owned site", WarRoomFormat.FrontRowLine("The Rusty Spur", "perk_happy_hour", true));
            Assert.AreEqual("Card Room — Locked", WarRoomFormat.FrontRowLine("Card Room", "perk_house_edge", false));
            Assert.AreEqual("Locked — own a Card Room", WarRoomFormat.FrontDetailLine("perk_house_edge", false, "Card Room"));
            Assert.AreEqual("Locked — own The Rusty Spur", WarRoomFormat.FrontDetailLine("perk_happy_hour", false, "The Rusty Spur"));
            Assert.AreEqual(WarRoomFormat.PerkBenefit("perk_no_tell"), WarRoomFormat.FrontDetailLine("perk_no_tell", true, "No-Tell Motel"));
            Assert.AreEqual("All 10 perks active.", WarRoomFormat.FrontsAllActiveLine);
            // every perk id has a name + HUD copy
            for (int i = 0; i < WarRoomFormat.PerkOrder.Length; i++)
            {
                string id = WarRoomFormat.PerkOrder[i];
                Assert.IsTrue(WarRoomFormat.PerkName(id).Length > 0, "name for " + id);
                Assert.IsTrue(WarRoomFormat.PerkHudCopy(id).Length > 0, "HUD copy for " + id);
            }
        }

        [Test]
        public void Crisis_TitleStakesAndChoices()
        {
            Assert.AreEqual("CRISIS · The Missing Skid", WarRoomFormat.CrisisTitle("The Missing Skid"));
            Assert.AreEqual("CRISIS · crisis_01", WarRoomFormat.CrisisTitle("", "crisis_01"));
            Assert.AreEqual("[1] / [2] choose", WarRoomFormat.CrisisHint);
            Assert.AreEqual("-$150 clean · no Heat · morale +1",
                WarRoomFormat.CrisisStakesText(-150, 0, 0, 0, 1, 0, 0));
            Assert.AreEqual("+$60 dirty · Heat +6 · audit heat +5",
                WarRoomFormat.CrisisStakesText(0, 60, 6, 5, 0, 0, 0));
            Assert.AreEqual("Heat +5 · morale -4 · units -4",
                WarRoomFormat.CrisisStakesText(0, 0, 5, 0, -4, 0, 4));
            Assert.AreEqual("+$200 clean · no Heat", WarRoomFormat.CrisisStakesText(200, 0, 0, 0, 0, 0, 0));
            Assert.AreEqual("[Pay the bond] -$150 clean · no Heat · morale +1",
                WarRoomFormat.CrisisChoiceLine("[Pay the bond]", -150, 0, 0, 0, 1, 0, 0));
            Assert.AreEqual("[Squeeze the dock] Heat +5 · morale -4 · units -4",
                WarRoomFormat.CrisisChoiceLine("[Squeeze the dock]", 0, 0, 5, 0, -4, 0, 4));
            Assert.AreEqual("no Heat", WarRoomFormat.CrisisStakesText(0, 0, 0, 0, 0, 0, 0));
            Assert.AreEqual("no Heat · site integrity -5", WarRoomFormat.CrisisStakesText(0, 0, 0, 0, 0, -5, 0));
        }

        [Test]
        public void Quests_RowsRewardsAndDetail()
        {
            Assert.AreEqual("Reds", WarRoomFormat.FactionName("reds"));
            Assert.AreEqual("Iron Hogs MC", WarRoomFormat.FactionName("iron_hogs"));
            Assert.AreEqual("Locked", WarRoomFormat.QuestStateWord("locked"));
            Assert.AreEqual("Available", WarRoomFormat.QuestStateWord("available"));
            Assert.AreEqual("Active", WarRoomFormat.QuestStateWord("active"));
            Assert.AreEqual("Done", WarRoomFormat.QuestStateWord("completed"));
            Assert.AreEqual("Done", WarRoomFormat.QuestStateWord("claimed"));
            Assert.AreEqual(WarTone.Muted, WarRoomFormat.QuestStateTone("locked"));
            Assert.AreEqual(WarTone.Amber, WarRoomFormat.QuestStateTone("active"));
            Assert.AreEqual(WarTone.Green, WarRoomFormat.QuestStateTone("completed"));
            Assert.AreEqual("Active · The Missing Barrel", WarRoomFormat.QuestRowLine("active", "The Missing Barrel"));
            Assert.AreEqual("Reward: $100 dirty · +5 Respect", WarRoomFormat.QuestRewardLine(0, 100, 5, 0, 0));
            Assert.AreEqual("Reward: $500 clean · +10 Respect · Heat -10 · audit heat -20", WarRoomFormat.QuestRewardLine(500, 0, 10, 10, 20));
            Assert.AreEqual("No reward", WarRoomFormat.QuestRewardLine(0, 0, 0, 0, 0));
            Assert.AreEqual("", WarRoomFormat.QuestDetailLine("locked", "Own 2 sites.", 0, 2, 0, 100, 5, 0, 0));
            Assert.AreEqual("Own 2 sites. · Progress 1 / 2 · Reward: $100 dirty · +5 Respect",
                WarRoomFormat.QuestDetailLine("active", "Own 2 sites.", 1, 2, 0, 100, 5, 0, 0));
            Assert.AreEqual("Ready to claim · Reward: $100 dirty · +5 Respect",
                WarRoomFormat.QuestDetailLine("completed", "Own 2 sites.", 2, 2, 0, 100, 5, 0, 0));
            Assert.AreEqual("Reward claimed", WarRoomFormat.QuestDetailLine("claimed", "Own 2 sites.", 2, 2, 0, 100, 5, 0, 0));
            Assert.AreEqual("Reds — 2 of 4 done", WarRoomFormat.QuestFactionHeader("Reds", 2, 4));
            Assert.AreEqual("Reds questline complete.", WarRoomFormat.QuestlineCompleteLine("Reds"));
            Assert.AreEqual("No faction work on the books yet — talk to a fixer.", WarRoomFormat.QuestsEmptyLine);
            Assert.AreEqual("[Enter] Claim", WarRoomFormat.QuestClaimActionLine);
        }
    }
}
#endif
