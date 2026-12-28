using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;
using Underlord.Core.Minigames;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Wave G — the in-memory daily ledger (sales by product, income / expense buckets, wages and
    /// laundering at the rollover, reconciliation) and the Sleep / End-of-Day Summary: snapshot
    /// produced by GameManager.PrepareSleepSummary() / stored by Sleep() in LastSleepSummary, the
    /// weekly tribute countdown, the overnight Heat projection (LawSim.HeatDecayFor) and the pure
    /// SleepSummaryFormat text.
    /// </summary>
    [TestFixture]
    public class SleepSummaryTests
    {
        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _cfg.rivalExpansionBaseChancePerMille = 0;
            _cfg.undercoverChancePerMille = 0;
            _cfg.staffDealerRobbedChancePerMille = 0;
            _cfg.staffDealerArrestedChancePerMille = 0;
            _cfg.curfewSuspicionPerTick = 0;
            _catalog = Slice.BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private GameManager NewGame(BalanceConfig cfg = null)
        {
            GameManager gm = new GameManager(cfg ?? _cfg, _catalog);
            gm.NewGame();
            return gm;
        }

        private static string Join(List<string> lines)
        {
            return string.Join("\n", lines.ToArray());
        }

        // ------------------------------------------------------------------ ledger: sales

        [Test]
        public void Sell_RecordsPerProductSales_AndTheSummaryFormatsThem()
        {
            _catalog.FindProduct(Slice.ProductBourbon).scheme = MoneyScheme.Alcohol;
            _catalog.products.Add(new ProductData { id = "bud_test", displayName = "Bud Test", baseCost = 10, baseValue = 30, maxIngredients = 2, scheme = MoneyScheme.Bud });
            GameManager gm = NewGame();
            for (int i = 0; i < 3; i++) Assert.IsTrue(gm.Sell(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce" }, 1.0f)).success); // 23 each
            Assert.IsTrue(gm.Sell(new MixedBatch("bud_test", new string[0], 1.0f)).success); // 30

            Assert.AreEqual(2, gm.Ledger.sales.Count, "two product lines in the ledger");
            Assert.AreEqual(4, gm.Ledger.salesUnits);
            Assert.AreEqual(69 + 30, gm.Ledger.salesDirty);
            Assert.AreEqual(0, gm.Ledger.salesClean);

            SleepSummary s = gm.PrepareSleepSummary();
            Assert.AreEqual(2, s.salesLines.Count);
            Assert.AreEqual("Small-Batch Bourbon", s.salesLines[0].productName, "sorted by revenue desc");
            Assert.AreEqual(3, s.salesLines[0].units);
            Assert.AreEqual(69, s.salesLines[0].revenue);
            Assert.AreEqual("Alcohol", s.salesLines[0].schemeName);
            Assert.AreEqual("Bud Test", s.salesLines[1].productName);
            Assert.AreEqual(1, s.salesLines[1].units);
            Assert.AreEqual(30, s.salesLines[1].revenue);
            Assert.AreEqual("Bud", s.salesLines[1].schemeName);
            Assert.AreEqual(99, s.salesTotal);
            Assert.AreEqual(0, s.salesClean);
            Assert.AreEqual(99, s.salesDirty);
            Assert.AreEqual(4, s.salesUnits);

            Assert.AreEqual(2, s.schemeLines.Count);
            Assert.AreEqual("Alcohol", s.schemeLines[0].schemeName);
            Assert.AreEqual(69, s.schemeLines[0].revenue);
            Assert.AreEqual("Bud", s.schemeLines[1].schemeName);
            Assert.AreEqual(30, s.schemeLines[1].revenue);

            Assert.AreEqual(0, s.incomeOther);
            Assert.AreEqual(99, s.incomeTotal);
            Assert.AreEqual(0, s.expenseTotal);
            Assert.AreEqual(99, s.netChange);
            Assert.AreEqual(0, s.cleanChange);
            Assert.AreEqual(99, s.dirtyChange);
            Assert.AreEqual(0, s.bankChange);
            Assert.AreEqual(s.netChange, s.cleanChange + s.dirtyChange + s.bankChange, "net = clean + dirty + bank change");

            string body = Join(SleepSummaryFormat.Build(s));
            Assert.IsTrue(body.Contains("Small-Batch Bourbon \u00d73 \u2014 $69"), body);
            Assert.IsTrue(body.Contains("Bud Test \u00d71 \u2014 $30"), body);
            Assert.IsTrue(body.Contains("Sales total: $99 (clean $0 \u00b7 dirty $99)"), body);
            Assert.IsTrue(body.Contains("Scheme breakdown: Alcohol $69 \u00b7 Bud $30"), body);
            Assert.IsTrue(body.Contains("Net: +$99 (clean +$0 \u00b7 dirty +$99)"), body);
        }

        [Test]
        public void CompleteDeal_RecordsItsUnitsAndPayment_AsSales()
        {
            GameManager gm = NewGame();
            for (int i = 0; i < 2; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            gm.State.player.pendingDeals.Add(new PendingDeal
            {
                id = "deal_t", offerId = "offer_t", cityId = Slice.Ashford, productId = Slice.ProductBourbon,
                qty = 2, unitPrice = 50, acceptedTick = 7, deadlineTick = 50, status = DealStatuses.Open
            });
            DealCompleteResult r = gm.TryCompleteDeal("deal_t");
            Assert.IsTrue(r.success, r.error);
            Assert.IsTrue(r.paid >= 100, "qty 2 x unitPrice 50 plus any courtesy bonus");

            SleepSummary s = gm.PrepareSleepSummary();
            Assert.AreEqual(1, s.salesLines.Count);
            Assert.AreEqual("Small-Batch Bourbon", s.salesLines[0].productName);
            Assert.AreEqual(2, s.salesLines[0].units, "the 2 units delivered");
            Assert.AreEqual(r.paid, s.salesLines[0].revenue);
            Assert.AreEqual(r.paid, s.salesTotal);
            Assert.AreEqual(r.paid, s.salesDirty);
            Assert.AreEqual(r.paid, s.dirtyChange);
        }

        // ------------------------------------------------------------------ ledger: income buckets

        [Test]
        public void QuestClaim_IsCapturedAsQuestIncome()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.DinerAshford, 0).success);
            int respectBefore = gm.State.player.respect;
            Assert.IsTrue(gm.TryClaimQuest("q_reds_1").success); // +$100 dirty, +5 respect

            SleepSummary s = gm.PrepareSleepSummary();
            Assert.AreEqual(100, s.incomeQuests);
            Assert.AreEqual(100, s.incomeOther);
            Assert.AreEqual(100, s.incomeTotal);
            Assert.AreEqual(100, s.dirtyChange);
            Assert.AreEqual(5, s.respectChange);
            Assert.AreEqual(respectBefore + 5, s.respect);
            Assert.AreEqual(s.netChange, s.cleanChange + s.dirtyChange + s.bankChange);

            string body = Join(SleepSummaryFormat.Build(s));
            Assert.IsTrue(body.Contains("Income: +$100 (quests $100)"), body);
            Assert.IsTrue(body.Contains("Respect 15 (+5)"), body);
        }

        [Test]
        public void SitDownTribute_IsCapturedAsSitDownIncome()
        {
            _catalog.nemeses.Add(new NemesisData { id = "nem_02", displayName = "Test Nemesis", homeCityId = Slice.Ashford });
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBeginSitDown("nem_02").success);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.RevealLeverage).success);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.DemandTribute).success);

            SleepSummary s = gm.PrepareSleepSummary();
            Assert.AreEqual(_cfg.sitDownTributeDirty, s.incomeSitDowns);
            Assert.AreEqual(_cfg.sitDownTributeDirty, s.incomeOther);
            Assert.AreEqual(0, s.salesTotal);
            Assert.AreEqual(_cfg.sitDownTributeDirty, s.dirtyChange);
            string body = Join(SleepSummaryFormat.Build(s));
            Assert.IsTrue(body.Contains("(sit-down $250)"), body);
        }

        [Test]
        public void IngredientPurchase_IsCapturedAsSupplies()
        {
            GameManager gm = NewGame();
            int cost = gm.IngredientCost("hot_sauce");
            Assert.IsTrue(gm.TryBuyIngredient("hot_sauce", 2).success);
            Assert.AreEqual(2 * cost, gm.Ledger.spendSupplies);
            SleepSummary s = gm.PrepareSleepSummary();
            Assert.AreEqual(2 * cost, s.spendSupplies);
            Assert.AreEqual(2 * cost, s.expenseTotal);
            Assert.AreEqual(-2 * cost, s.netChange);
            Assert.AreEqual(s.netChange, s.cleanChange + s.dirtyChange + s.bankChange);
            Assert.AreEqual(1, s.expenseLines.Count);
            Assert.AreEqual("supplies", s.expenseLines[0].kind);
            Assert.AreEqual(2 * cost, s.expenseLines[0].amount);
            string body = Join(SleepSummaryFormat.Build(s));
            Assert.IsTrue(body.Contains("supplies $" + (2 * cost) + ","), body);
            Assert.AreEqual(-2 * cost, s.netChange);
            Assert.AreEqual("Net: \u2212$" + (2 * cost) + " clean", SleepSummaryFormat.NetLine(s));
        }

        [Test]
        public void FriskFine_IsCapturedAsFines()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            gm.AddDirtyCash(100);
            FriskResult r = gm.ResolveFrisk(false);
            Assert.AreEqual("caught", r.outcome);
            Assert.AreEqual(20, r.fine);
            SleepSummary s = gm.PrepareSleepSummary();
            Assert.AreEqual(20, s.spendFines);
            Assert.AreEqual(0, s.spendOther, "no other expenses");
            Assert.AreEqual(s.netChange, s.cleanChange + s.dirtyChange + s.bankChange);
            Assert.IsTrue(Join(SleepSummaryFormat.Build(s)).Contains("fines $20"));
        }

        // ------------------------------------------------------------------ rollover flows

        [Test]
        public void Rollover_CapturesWages_LaunderedTransfer_AndInterest()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.startingCleanCash = 10000;
            GameManager gm = NewGame(cfg);
            Assert.IsTrue(gm.TryRecruitWorker(Slice.Darlene).success);
            gm.FindAssignment(Slice.Darlene).wagePerDay = 15; // the slice fixture underlink carries no authored wage
            int wage = gm.CrewWagesDue();
            Assert.AreEqual(15, wage, "crew payroll due at the rollover");
            Assert.IsTrue(gm.TryBankDeposit(9950).success); // clean 50, bank 9950
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success); // $250/day launder front
            for (int i = 0; i < 15; i++) Assert.IsTrue(gm.Sell(new MixedBatch(Slice.ProductBourbon, new string[0], 1.0f)).success);
            int dirtyAfterSales = gm.State.player.dirtyCash;
            int interest = gm.BankInterestPerDay;
            Assert.AreEqual(49, interest, "9950 x 0.5% = 49 (floor)");
            Assert.IsTrue(dirtyAfterSales >= 250, "enough dirty cash to hit the launder capacity");

            gm.Sleep(); // crosses the 00:00 rollover
            SleepSummary s = gm.LastSleepSummary;
            Assert.IsNotNull(s);
            Assert.AreEqual(1, s.day, "the summary covers Day 1");
            Assert.AreEqual(2, s.wakeDay);
            Assert.AreEqual(7, s.hour);
            Assert.AreEqual(250, s.laundered, "the launder front converted its $250 daily capacity");
            Assert.AreEqual(wage, s.spendWages, "crew payroll at the rollover");
            Assert.AreEqual(interest, s.incomeInterest, "bank interest paid into the bank");
            Assert.AreEqual(270, dirtyAfterSales, "15 plain bottles at $18");
            Assert.AreEqual(dirtyAfterSales, s.salesTotal, "sales total = the 15 bottles sold");
            Assert.AreEqual(0, s.spendOther);
            Assert.AreEqual(0, s.spendSupplies);
            Assert.AreEqual(s.salesTotal + interest, s.incomeTotal);
            Assert.AreEqual(wage, s.expenseTotal);
            Assert.AreEqual(s.incomeTotal - s.expenseTotal, s.netChange);
            Assert.AreEqual(s.netChange, s.cleanChange + s.dirtyChange + s.bankChange, "reconciled: net = clean + dirty + bank change");
            Assert.AreEqual(50 + 250 - wage, s.cleanAfter);
            Assert.AreEqual(dirtyAfterSales - 250, s.dirty);
            Assert.AreEqual(9950 + interest, s.bankAfter);
            Assert.AreEqual(9950 + interest, s.bankChange, "bankStart 0 -> 9999");
            Assert.IsFalse(s.autosaved, "no SaveSystem attached");
            Assert.AreEqual(1, s.expenseLines.Count);
            Assert.AreEqual("wages", s.expenseLines[0].kind);
            Assert.AreEqual(wage, s.expenseLines[0].amount);

            string body = Join(SleepSummaryFormat.Build(s));
            Assert.IsTrue(body.Contains("Income: +$49 (interest $49)"), "the Income line lists income other than sales: " + body);
            Assert.IsTrue(body.Contains("Expenses: \u2212$" + wage + " (wages $" + wage + ", supplies $0, fines $0, launder $0)"), body);
            Assert.IsTrue(body.Contains("Laundered: $250 dirty \u2192 clean"), body);
            // the ledger starts a new day at wake
            Assert.AreEqual(2, gm.Ledger.dayIndex);
            Assert.AreEqual(0, gm.Ledger.salesUnits);
            Assert.AreEqual(31L, gm.Ledger.tickStart, "fresh ledger starts at the wake tick");
        }

        [Test]
        public void Ledger_ResetsAtRollover_AndTheSummaryMergesTheClosedDayWithTheOvernightFlows()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.Sell(new MixedBatch(Slice.ProductBourbon, new string[0], 1.0f)).success); // 18 dirty on Day 1
            Assert.AreEqual(1, gm.Ledger.dayIndex);
            Assert.AreEqual(1, gm.Ledger.salesUnits);

            gm.AdvanceTicks(17); // tick 24: day rollover into Day 2 (no sleep yet)
            Assert.AreEqual(24L, gm.State.tickIndex);
            Assert.AreEqual(2, gm.Ledger.dayIndex, "the live ledger reset at the rollover");
            Assert.AreEqual(0, gm.Ledger.salesUnits);

            SleepSummary s = gm.PrepareSleepSummary();
            Assert.AreEqual(1, s.day, "the summary day is the day that ended");
            Assert.AreEqual(1, s.salesLines.Count, "the closed Day 1 ledger is merged back in");
            Assert.AreEqual(18, s.salesTotal);
            Assert.AreEqual(18, s.dirtyChange);
            Assert.AreEqual(s.netChange, s.cleanChange + s.dirtyChange + s.bankChange);
        }

        [Test]
        public void UnknownSpend_IsBookedToOther_ByReconciliation()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.startingCleanCash = 800;
            GameManager gm = NewGame(cfg);
            Assert.IsTrue(gm.TryFormShell(Slice.Ashford, ShellTiers.CornerStore).success); // $800 clean, not a named bucket
            SleepSummary s = gm.PrepareSleepSummary();
            Assert.AreEqual(800, s.spendOther);
            Assert.AreEqual(800, s.expenseTotal);
            Assert.AreEqual(-800, s.netChange);
            Assert.AreEqual(-800, s.cleanChange);
            Assert.AreEqual(s.netChange, s.cleanChange + s.dirtyChange + s.bankChange, "reconciliation keeps net on the cash delta");
            Assert.AreEqual("other", s.expenseLines[0].kind);
            string body = Join(SleepSummaryFormat.Build(s));
            Assert.IsTrue(body.Contains("other $800"), body);
        }

        // ------------------------------------------------------------------ heat

        [Test]
        public void PrepareSleepSummary_ProjectsTheOvernightHeatDecay_UsingLawSimHeatDecayFor()
        {
            GameManager gm = NewGame();
            gm.AddHeat(Slice.Ashford, 10);
            CityState city = gm.GetCity(Slice.Ashford);
            int decay = LawSim.HeatDecayFor(gm.State, city, _cfg, _catalog);
            Assert.AreEqual(4, decay, "heatDecayPerDay 3 + beat_cops tier 1 at low Heat");

            SleepSummary preview = gm.PrepareSleepSummary();
            Assert.AreEqual(10, preview.heatBefore);
            Assert.AreEqual(6, preview.heatAfter, "projected: 10 - decay 4");
            Assert.AreEqual(4, preview.heatDecay);
            Assert.IsTrue(Join(SleepSummaryFormat.Build(preview)).Contains("Heat 10 \u2192 6 (\u22124 overnight)"));
        }

        [Test]
        public void SleepSummary_HeatLine_MatchesTheActualRolloverDecay()
        {
            GameManager gm = NewGame();
            gm.AddHeat(Slice.Ashford, 10);
            gm.Sleep(); // wakes Day 2 07:00, rollover at tick 24 already applied the decay
            Assert.AreEqual(6, gm.GetCity(Slice.Ashford).heat, "actual Heat after the rollover");
            SleepSummary s = gm.LastSleepSummary;
            Assert.AreEqual(10, s.heatBefore);
            Assert.AreEqual(gm.GetCity(Slice.Ashford).heat, s.heatAfter, "summary Heat after == real city Heat");
            Assert.AreEqual(4, s.heatDecay);
            Assert.IsTrue(Join(SleepSummaryFormat.Build(s)).Contains("Heat 10 \u2192 6 (\u22124 overnight)"));
        }

        // ------------------------------------------------------------------ tribute countdown

        [Test]
        public void Tribute_Countdown_ShowsDaysLeft_BeforeTheWeeklyBill()
        {
            GameManager gm = NewGame(); // Day 1 07:00
            SleepSummary s = gm.PrepareSleepSummary();
            Assert.IsTrue(s.tributeDue);
            Assert.IsFalse(s.tributePaidThisWeek);
            Assert.AreEqual(7, s.tributeDueDay);
            Assert.AreEqual(1000, s.tributeQuota);
            Assert.AreEqual(6, s.tributeDaysLeft, "Day 7 - Day 1");
            Assert.AreEqual("Tribute due Day 7 \u2014 $1,000 clean (6 days left)", s.tributeLine);
            Assert.IsTrue(Join(SleepSummaryFormat.Build(s)).Contains(s.tributeLine));

            gm.State.tickIndex = 127; // Day 6 07:00
            SleepSummary oneDay = gm.PrepareSleepSummary();
            Assert.AreEqual(1, oneDay.tributeDaysLeft);
            Assert.AreEqual("Tribute due Day 7 \u2014 $1,000 clean (1 day left)", oneDay.tributeLine);

            gm.State.tickIndex = 151; // Day 7 07:00
            SleepSummary today = gm.PrepareSleepSummary();
            Assert.AreEqual(0, today.tributeDaysLeft);
            Assert.AreEqual("Tribute due Day 7 \u2014 $1,000 clean (today)", today.tributeLine);
        }

        [Test]
        public void Tribute_QuotaScalesWithOwnedCities()
        {
            GameManager gm = NewGame();
            CityState city = gm.GetCity(Slice.Ashford);
            city.ownerFactionId = OwnerIds.Player;
            SleepSummary s = gm.PrepareSleepSummary();
            Assert.AreEqual(1500, s.tributeQuota, "1000 x (1 + 0.5 x 1 owned city)");
            Assert.IsTrue(s.tributeLine.Contains("$1,500 clean"), s.tributeLine);
        }

        [Test]
        public void Tribute_PaidAtTheDueTick_ShowsPaidThisWeek()
        {
            GameManager gm = NewGame();
            gm.State.player.cleanCash = 2000;
            gm.State.tickIndex = 165; // Day 7 21:00
            gm.AdvanceTick(); // tick 166 = Day 7 22:00, tribute due and paid
            Assert.AreEqual(1, gm.State.player.tributesPaid);
            Assert.AreEqual(RunOutcomes.Won, gm.State.player.runOutcome);

            SleepSummary s = gm.PrepareSleepSummary();
            Assert.IsFalse(s.tributeDue);
            Assert.IsTrue(s.tributePaidThisWeek);
            Assert.AreEqual("Tribute paid this week", s.tributeLine);
            Assert.AreEqual("Tribute paid this week", SleepSummaryFormat.TributeLine(false, true, 0, 1000, 0));
        }

        [Test]
        public void Tribute_MissedDueTick_PointsAtNextWeeksBill()
        {
            GameManager gm = NewGame();
            gm.State.player.cleanCash = 0;
            gm.State.tickIndex = 165;
            gm.AdvanceTick(); // tick 166 missed -> strike, still InProgress
            Assert.AreEqual(1, gm.State.player.strikes);
            Assert.AreEqual(RunOutcomes.InProgress, gm.State.player.runOutcome);

            SleepTributeInfo info = SleepSummaryRules.Tribute(gm.State, _cfg, 166);
            Assert.IsTrue(info.due);
            Assert.IsFalse(info.paidThisWeek);
            Assert.AreEqual(14, info.dueDay, "next due: Day 7 + 1 week");
            Assert.AreEqual(7, info.daysLeft);
            Assert.AreEqual("Tribute due Day 14 \u2014 $1,000 clean (7 days left)",
                SleepSummaryFormat.TributeLine(info.due, info.paidThisWeek, info.dueDay, info.quota, info.daysLeft));
        }

        // ------------------------------------------------------------------ summary header / names

        [Test]
        public void Summary_CarriesCharacterCityAndWakeTime()
        {
            _catalog.playableCharacters.Add(new PlayableCharacterData { id = "tester", displayName = "Tess Tester", startCityId = Slice.Ashford, mainScheme = MoneyScheme.Alcohol });
            GameManager gm = NewGame();
            gm.State.player.characterId = "tester";
            gm.Sleep();
            SleepSummary s = gm.LastSleepSummary;
            Assert.AreEqual("tester", s.characterId);
            Assert.AreEqual("Tess Tester", s.characterName);
            Assert.AreEqual(Slice.Ashford, s.cityId);
            Assert.AreEqual("Ashford", s.cityName);
            Assert.AreEqual(7, s.hour);
            Assert.AreEqual(1, s.day);
            Assert.AreEqual(2, s.wakeDay);
            Assert.AreEqual(1, s.level);
            Assert.AreEqual(ProgressionSystem.XpThresholdForLevel(2, _cfg), s.xpForNextLevel);
            string body = Join(SleepSummaryFormat.Build(s));
            Assert.IsTrue(body.Contains("Motel Room 14 \u00b7 Ashford \u00b7 07:00"), body);
        }

        [Test]
        public void ZeroSalesDay_FormatsNoSales_AndZeroLines()
        {
            GameManager gm = NewGame();
            gm.Sleep();
            SleepSummary s = gm.LastSleepSummary;
            List<string> lines = SleepSummaryFormat.Build(s);
            string body = Join(lines);
            Assert.AreEqual("Day 1 \u2014 Sleep Summary", lines[0]);
            Assert.IsTrue(body.Contains("No sales today"), body);
            Assert.IsFalse(body.Contains("Sales total:"), "no total line on a zero-sales day");
            Assert.IsFalse(body.Contains("Scheme breakdown:"), "no scheme line on a zero-sales day");
            Assert.IsTrue(body.Contains("Income: +$0"), body);
            Assert.IsTrue(body.Contains("Expenses: $0 (wages $0, supplies $0, fines $0, launder $0)"), body);
            Assert.IsTrue(body.Contains("Net: +$0 clean"), body);
            Assert.IsTrue(body.Contains("Not autosaved"), body);
            Assert.AreEqual("[Enter] Wake Up", lines[lines.Count - 1]);
            for (int i = 0; i < lines.Count; i++)
            {
                Assert.IsTrue(lines[i].Length > 0, "no empty lines");
                Assert.IsTrue(lines[i].Length <= SleepSummaryFormat.MaxLineLength, "line " + i + " too long (" + lines[i].Length + "): " + lines[i]);
            }
        }

        // ------------------------------------------------------------------ pure formatter

        [Test]
        public void Format_SingleLines_MatchTheSpecCopy()
        {
            Assert.AreEqual("Day 3 \u2014 Sleep Summary", SleepSummaryFormat.Title(3));
            Assert.AreEqual("Motel Room 14 \u00b7 Ashford \u00b7 07:00", SleepSummaryFormat.RoomLine("Ashford", 7));
            Assert.AreEqual("Motel Room 14 \u00b7 07:00", SleepSummaryFormat.RoomLine("", 7));
            Assert.AreEqual("Bourbon \u00d712 \u2014 $180", SleepSummaryFormat.SaleLine("Bourbon", 12, 180));
            Assert.AreEqual("Sales total: $1,240 (clean $900 \u00b7 dirty $340)", SleepSummaryFormat.SalesTotalLine(1240, 900, 340));

            List<SleepSchemeLine> schemes = new List<SleepSchemeLine>();
            schemes.Add(new SleepSchemeLine { scheme = MoneyScheme.Bud, schemeName = "Bud", revenue = 520 });
            schemes.Add(new SleepSchemeLine { scheme = MoneyScheme.Alcohol, schemeName = "Alcohol", revenue = 480 });
            schemes.Add(new SleepSchemeLine { scheme = MoneyScheme.Gambling, schemeName = "Gambling", revenue = 240 });
            Assert.AreEqual("Scheme breakdown: Bud $520 \u00b7 Alcohol $480 \u00b7 Gambling $240", SleepSummaryFormat.SchemeBreakdownLine(schemes));

            Assert.AreEqual("Laundered: $250 dirty \u2192 clean", SleepSummaryFormat.LaunderedLine(250));
            Assert.AreEqual("Heat 31 \u2192 24 (\u22127 overnight)", SleepSummaryFormat.HeatLine(31, 24));
            Assert.AreEqual("Heat 24 \u2192 24 (no change overnight)", SleepSummaryFormat.HeatLine(24, 24));
            Assert.AreEqual("Heat 24 \u2192 30 (+6 overnight)", SleepSummaryFormat.HeatLine(24, 30));
            Assert.AreEqual("Autosaved (autosave)", SleepSummaryFormat.AutosaveLine(true, "autosave"));
            Assert.AreEqual("Not autosaved", SleepSummaryFormat.AutosaveLine(false, ""));
            Assert.AreEqual("[Enter] Wake Up", SleepSummaryFormat.Hint);
            Assert.AreEqual("$1,240", SleepSummaryFormat.Money(1240));
            Assert.AreEqual("+$48", SleepSummaryFormat.SignedMoney(48));
            Assert.AreEqual("\u2212$12", SleepSummaryFormat.SignedMoney(-12));
            Assert.AreEqual("+$0", SleepSummaryFormat.SignedMoney(0));
            Assert.AreEqual("+2", SleepSummaryFormat.SignedInt(2));
            Assert.AreEqual("\u22123", SleepSummaryFormat.SignedInt(-3));
        }

        [Test]
        public void Format_MoneyAndRespectLines()
        {
            SleepSummary s = new SleepSummary();
            s.incomeOther = 305;
            s.incomeInterest = 10;
            s.incomeQuests = 50;
            s.incomeSitDowns = 245;
            Assert.AreEqual("Income: +$305 (interest $10, quests $50, sit-down $245)", SleepSummaryFormat.IncomeLine(s));

            s = new SleepSummary();
            s.spendWages = 90;
            s.spendSupplies = 30;
            s.spendOther = 10;
            s.expenseTotal = 130;
            Assert.AreEqual("Expenses: \u2212$130 (wages $90, supplies $30, fines $0, other $10)", SleepSummaryFormat.ExpensesLine(s),
                "when the five-part line would exceed 64 chars the zero launder slot is dropped first");

            s = new SleepSummary();
            s.netChange = 254;
            s.cleanChange = 254;
            Assert.AreEqual("Net: +$254 clean", SleepSummaryFormat.NetLine(s));
            s.dirtyChange = 74;
            s.cleanChange = 180;
            Assert.AreEqual("Net: +$254 (clean +$180 \u00b7 dirty +$74)", SleepSummaryFormat.NetLine(s));
            s.bankChange = 50;
            s.cleanChange = 130;
            Assert.AreEqual("Net: +$254 (clean +$130 \u00b7 dirty +$74 \u00b7 bank +$50)", SleepSummaryFormat.NetLine(s));

            s = new SleepSummary { respect = 14, respectChange = 2, level = 4, xp = 980, xpForNextLevel = 1600 };
            Assert.AreEqual("Respect 14 (+2) \u00b7 Level 4 \u00b7 980/1,600 XP", SleepSummaryFormat.RespectLine(s));
            s.level = 8;
            s.xp = 2880;
            s.xpForNextLevel = 0;
            s.respectChange = 0;
            Assert.AreEqual("Respect 14 (+0) \u00b7 Level 8 \u00b7 2,880 XP (max)", SleepSummaryFormat.RespectLine(s));
        }

        [Test]
        public void Format_TributeLine_Variants_AndSchemeLabels()
        {
            Assert.AreEqual("Tribute due Day 7 \u2014 $1,000 clean (3 days left)", SleepSummaryFormat.TributeLine(true, false, 7, 1000, 3));
            Assert.AreEqual("Tribute due Day 7 \u2014 $1,000 clean (1 day left)", SleepSummaryFormat.TributeLine(true, false, 7, 1000, 1));
            Assert.AreEqual("Tribute due Day 7 \u2014 $1,000 clean (today)", SleepSummaryFormat.TributeLine(true, false, 7, 1000, 0));
            Assert.AreEqual("Tribute paid this week", SleepSummaryFormat.TributeLine(false, true, 7, 1000, 0));
            Assert.AreEqual("No tribute due", SleepSummaryFormat.TributeLine(false, false, 0, 1000, 0));

            Assert.AreEqual("Alcohol", SleepSummaryFormat.SchemeLabel(MoneyScheme.Alcohol));
            Assert.AreEqual("Bud", SleepSummaryFormat.SchemeLabel(MoneyScheme.Bud));
            Assert.AreEqual("Gambling", SleepSummaryFormat.SchemeLabel(MoneyScheme.Gambling));
            Assert.AreEqual("Pack Opening", SleepSummaryFormat.SchemeLabel(MoneyScheme.PackOpening));
            Assert.AreEqual("Protection", SleepSummaryFormat.SchemeLabel(MoneyScheme.Protection));
            Assert.AreEqual("Vape", SleepSummaryFormat.SchemeLabel(MoneyScheme.Vape));
            Assert.AreEqual("Brothel", SleepSummaryFormat.SchemeLabel(MoneyScheme.Brothel));
            Assert.AreEqual("Contraband", SleepSummaryFormat.SchemeLabel(MoneyScheme.Contraband));
            Assert.AreEqual("Other", SleepSummaryFormat.SchemeLabel(MoneyScheme.None));
        }

        [Test]
        public void Format_Build_FullSummary_OrderAndEveryLineWithin64Chars()
        {
            SleepSummary s = new SleepSummary();
            s.day = 3;
            s.wakeDay = 4;
            s.hour = 7;
            s.cityName = "Ashford";
            s.salesLines.Add(new SleepSaleLine { productName = "Small-Batch Bourbon", units = 12, revenue = 216 });
            s.salesLines.Add(new SleepSaleLine { productName = "Bud Test", units = 5, revenue = 150 });
            s.salesTotal = 366;
            s.salesDirty = 366;
            s.salesUnits = 17;
            s.schemeLines.Add(new SleepSchemeLine { scheme = MoneyScheme.Alcohol, schemeName = "Alcohol", revenue = 216 });
            s.schemeLines.Add(new SleepSchemeLine { scheme = MoneyScheme.Bud, schemeName = "Bud", revenue = 150 });
            s.incomeInterest = 12;
            s.incomeQuests = 100;
            s.incomeOther = 112;
            s.incomeTotal = 478;
            s.spendWages = 90;
            s.spendSupplies = 30;
            s.expenseTotal = 120;
            s.laundered = 250;
            s.netChange = 358;
            s.cleanChange = 130;
            s.dirtyChange = 216;
            s.cleanBefore = 500;
            s.cleanAfter = 630;
            s.dirty = 216;
            s.respect = 14;
            s.respectChange = 2;
            s.level = 4;
            s.xp = 980;
            s.xpForNextLevel = 1600;
            s.heatBefore = 31;
            s.heatAfter = 24;
            s.heatDecay = 7;
            s.tributeLine = SleepSummaryFormat.TributeLine(true, false, 7, 1000, 3);
            s.autosaved = true;
            s.autosaveSlot = "autosave";

            List<string> lines = SleepSummaryFormat.Build(s);
            Assert.AreEqual("Day 3 \u2014 Sleep Summary", lines[0]);
            Assert.AreEqual("Motel Room 14 \u00b7 Ashford \u00b7 07:00", lines[1]);
            Assert.AreEqual("Small-Batch Bourbon \u00d712 \u2014 $216", lines[2]);
            Assert.AreEqual("Bud Test \u00d75 \u2014 $150", lines[3]);
            Assert.AreEqual("Sales total: $366 (clean $0 \u00b7 dirty $366)", lines[4]);
            Assert.AreEqual("Scheme breakdown: Alcohol $216 \u00b7 Bud $150", lines[5]);
            string body = Join(lines);
            Assert.IsTrue(body.Contains("Income: +$112 (interest $12, quests $100)"), body);
            Assert.IsTrue(body.Contains("Expenses: \u2212$120 (wages $90, supplies $30, fines $0, launder $0)"), body);
            Assert.IsTrue(body.Contains("Laundered: $250 dirty \u2192 clean"), body);
            Assert.IsTrue(body.Contains("Net: +$358 (clean +$130 \u00b7 dirty +$216)"), body);
            Assert.IsTrue(body.Contains("Respect 14 (+2) \u00b7 Level 4 \u00b7 980/1,600 XP"), body);
            Assert.IsTrue(body.Contains("Heat 31 \u2192 24 (\u22127 overnight)"), body);
            Assert.IsTrue(body.Contains("Tribute due Day 7 \u2014 $1,000 clean (3 days left)"), body);
            Assert.IsTrue(body.Contains("Autosaved (autosave)"), body);
            Assert.AreEqual("[Enter] Wake Up", lines[lines.Count - 1]);
            Assert.IsTrue(SleepSummaryFormat.Body(s).Contains("\n"));
            for (int i = 0; i < lines.Count; i++)
            {
                Assert.IsTrue(lines[i].Length <= SleepSummaryFormat.MaxLineLength, "line " + i + " over 64 chars (" + lines[i].Length + "): " + lines[i]);
            }
        }

        [Test]
        public void Format_LongValues_AreClampedTo64Chars()
        {
            SleepSummary s = new SleepSummary();
            s.salesLines.Add(new SleepSaleLine { productName = "An Extremely Long Product Name That Just Keeps Going And Going", units = 1200, revenue = 123456 });
            s.salesTotal = 123456;
            s.salesDirty = 123456;
            for (int i = 0; i < 8; i++)
            {
                s.schemeLines.Add(new SleepSchemeLine { scheme = (MoneyScheme)i, schemeName = SleepSummaryFormat.SchemeLabel((MoneyScheme)i), revenue = 10000 + i * 1000 });
            }
            s.incomeInterest = 12345;
            s.incomeQuests = 23456;
            s.incomeStorylets = 34567;
            s.incomeSitDowns = 45678;
            s.incomeCollected = 56789;
            s.incomeUnlabelled = 67890;
            s.incomeOther = s.incomeInterest + s.incomeQuests + s.incomeStorylets + s.incomeSitDowns + s.incomeCollected + s.incomeUnlabelled;
            s.spendWages = 12345;
            s.spendSupplies = 23456;
            s.spendFines = 34567;
            s.spendLaunderFee = 45678;
            s.spendOther = 56789;
            s.expenseTotal = s.spendWages + s.spendSupplies + s.spendFines + s.spendLaunderFee + s.spendOther;
            s.netChange = 123456;
            s.cleanChange = 100000;
            s.dirtyChange = 20000;
            s.bankChange = 3456;
            s.respect = 100;
            s.respectChange = 100;
            s.level = 8;
            s.xp = 999999;
            s.xpForNextLevel = 0;
            s.heatBefore = 100;
            s.heatAfter = 0;
            s.tributeLine = SleepSummaryFormat.TributeLine(true, false, 7, 1000000, 3);
            s.autosaved = true;
            s.autosaveSlot = "autosave";

            List<string> lines = SleepSummaryFormat.Build(s);
            for (int i = 0; i < lines.Count; i++)
            {
                Assert.IsTrue(lines[i].Length <= SleepSummaryFormat.MaxLineLength, "line " + i + " over 64 chars (" + lines[i].Length + "): " + lines[i]);
            }
            string schemes = SleepSummaryFormat.SchemeBreakdownLine(s.schemeLines);
            Assert.IsTrue(schemes.Length <= SleepSummaryFormat.MaxLineLength, "scheme line clamped");
            Assert.IsTrue(schemes.EndsWith("\u2026"), "clamped scheme breakdown ends with an ellipsis: " + schemes);
            Assert.IsTrue(SleepSummaryFormat.Clamp("x").Length == 1);
            string exact = new string('a', 64);
            Assert.AreEqual(exact, SleepSummaryFormat.Clamp(exact), "a 64-char line is not cut");
            Assert.AreEqual(64, SleepSummaryFormat.Clamp(new string('a', 80)).Length);
        }

        [Test]
        public void Format_EmptyAndNull_AreSafe()
        {
            Assert.AreEqual(0, SleepSummaryFormat.Build(null).Count);
            Assert.AreEqual("", SleepSummaryFormat.SchemeBreakdownLine(null));
            Assert.AreEqual("Income: +$0", SleepSummaryFormat.IncomeLine(null));
            Assert.AreEqual("Expenses: $0", SleepSummaryFormat.ExpensesLine(null));
            Assert.AreEqual("Net: +$0 clean", SleepSummaryFormat.NetLine(null));
        }
    }
}
