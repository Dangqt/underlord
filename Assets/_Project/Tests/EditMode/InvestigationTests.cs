using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Wave E (schemaVersion 10) — system 8: law enforcement and wanted escalation. Curfew
    /// suspicion, the investigation state machine (clear / investigating / under_arrest / wanted /
    /// wanted_dead_or_alive), contraband scanning of the hotbar + trunks, frisk / resistance /
    /// capture, assault escalation, read helpers and the save / migration contract.
    /// </summary>
    [TestFixture]
    public class InvestigationTests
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
            _cfg.clockLockHour = 0;
            _cfg.wakeHour = 0;
            // Curfew accrual is isolated in the dedicated curfew tests (curfew = hour >= 21 here).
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

        private static int CountLog(GameManager gm, string type)
        {
            int n = 0;
            for (int i = 0; i < gm.State.log.Count; i++) if (gm.State.log[i].type == type) n++;
            return n;
        }

        private static string FindLogSummary(GameManager gm, string type)
        {
            for (int i = gm.State.log.Count - 1; i >= 0; i--) if (gm.State.log[i].type == type) return gm.State.log[i].summary;
            return "";
        }

        private static ItemStack Stack(string itemId, string tier, int count)
        {
            return ItemStacks.Product(itemId, null, "", 1f, tier, count);
        }

        private static string AddTrunk(GameManager gm)
        {
            string trunkId;
            Assert.IsTrue(gm.TryCreateContainer(ContainerKinds.Trunk, Slice.Ashford, "", out trunkId).success);
            return trunkId;
        }

        // ------------------------------------------------------------------ curfew suspicion / decay

        [Test]
        public void CurfewSuspicion_AccruesPerCurfewTick_NotWhenJailed()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.curfewSuspicionPerTick = 2;
            GameManager gm = NewGame(cfg);
            gm.AdvanceTicks(13); // tick 20 (20:00 — not curfew)
            Assert.AreEqual(20, gm.State.tickIndex);
            Assert.AreEqual(0, gm.InvestigationHeat);
            gm.AdvanceTicks(1); // tick 21 (21:00 curfew)
            Assert.AreEqual(2, gm.InvestigationHeat, "+2 per curfew tick");
            gm.AdvanceTicks(1); // tick 22
            Assert.AreEqual(4, gm.InvestigationHeat);
            gm.State.player.jailUntilTick = 30; // jailed: curfew no longer accrues
            gm.AdvanceTicks(1); // tick 23
            Assert.AreEqual(4, gm.InvestigationHeat, "no curfew suspicion while jailed");
            gm.State.player.jailUntilTick = 0;
            gm.AdvanceTicks(1); // tick 24: day rollover (hour 0 is not curfew with clockLockHour 0), decay 5
            Assert.AreEqual(0, gm.InvestigationHeat, "4 - decay 5 floors at 0");
        }

        [Test]
        public void CurfewSuspicion_CapsAt100()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.curfewSuspicionPerTick = 60;
            cfg.arrestSuspicionThreshold = 1000; // keep suspicion observable (no arrest reset)
            GameManager gm = NewGame(cfg);
            gm.AdvanceTicks(14); // tick 21
            Assert.AreEqual(60, gm.InvestigationHeat);
            gm.AdvanceTicks(1); // tick 22
            Assert.AreEqual(100, gm.InvestigationHeat, "capped at 100");
            gm.AdvanceTicks(1); // tick 23
            Assert.AreEqual(100, gm.InvestigationHeat);
        }

        [Test]
        public void Suspicion_DecaysAtRollover_ButNotWhileWantedOrArrested()
        {
            GameManager gm = NewGame();
            gm.State.player.investigationHeat = 50;
            gm.AdvanceTicks(17); // tick 24 rollover: clear -> investigating at tick 8, -5 at rollover
            Assert.AreEqual(Investigating, gm.InvestigationState);
            Assert.AreEqual(45, gm.InvestigationHeat, "decay 5 at the day rollover");

            gm.State.player.investigationState = InvestigationStates.Wanted;
            gm.State.player.wantedUntilTick = 500;
            gm.State.player.investigationHeat = 80;
            gm.AdvanceTicks(24); // tick 48
            Assert.AreEqual(80, gm.InvestigationHeat, "no decay while wanted");

            gm.State.player.investigationState = InvestigationStates.UnderArrest;
            gm.State.player.jailUntilTick = 999;
            gm.AdvanceTicks(24); // tick 72
            Assert.AreEqual(80, gm.InvestigationHeat, "no decay while under arrest");

            gm.State.player.investigationState = InvestigationStates.Clear;
            gm.State.player.jailUntilTick = 0;
            gm.State.player.investigationHeat = 20;
            gm.AdvanceTicks(24); // tick 96
            Assert.AreEqual(15, gm.InvestigationHeat, "clear decays again once free");
        }

        // ------------------------------------------------------------------ state machine

        [Test]
        public void ClearToInvestigating_BySuspicionThreshold()
        {
            GameManager gm = NewGame();
            Assert.AreEqual(24, gm.ReportSuspicion(24));
            gm.AdvanceTicks(1); // tick 8
            Assert.AreEqual(InvestigationStates.Clear, gm.InvestigationState, "24 < investigatingThreshold 25");
            Assert.AreEqual(0, CountLog(gm, WorldEventTypes.Investigating));
            Assert.AreEqual(25, gm.ReportSuspicion(1));
            gm.AdvanceTicks(1); // tick 9
            Assert.AreEqual(InvestigationStates.Investigating, gm.InvestigationState);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.Investigating));
            Assert.IsTrue(FindLogSummary(gm, WorldEventTypes.Investigating).Contains("Investigating"));
        }

        [Test]
        public void ClearToInvestigating_ByCityHeatThreshold()
        {
            GameManager gm = NewGame();
            gm.AddHeat(Slice.Ashford, 40);
            gm.AdvanceTicks(1); // tick 8 (Heat 40 not yet decayed — decay is at the rollover)
            Assert.AreEqual(40, gm.State.FindCity(Slice.Ashford).heat);
            Assert.AreEqual(InvestigationStates.Investigating, gm.InvestigationState, "city Heat >= copsHeatThreshold 40");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.Investigating));
        }

        [Test]
        public void InvestigatingToArrest_AtSuspicionThreshold_BooksJailAndResetsSuspicion()
        {
            GameManager gm = NewGame();
            gm.State.player.investigationState = InvestigationStates.Investigating;
            gm.State.player.investigationHeat = 59;
            gm.AdvanceTicks(1); // tick 8
            Assert.AreEqual(InvestigationStates.Investigating, gm.InvestigationState, "59 < arrestSuspicionThreshold 60");
            Assert.AreEqual(60, gm.ReportSuspicion(1));
            gm.AdvanceTicks(1); // tick 9
            Assert.AreEqual(InvestigationStates.UnderArrest, gm.InvestigationState);
            Assert.AreEqual(9 + 8, gm.JailUntilTick, "friskJailTicks 8 from tick 9");
            Assert.IsTrue(gm.IsJailed);
            Assert.AreEqual(10, gm.InvestigationHeat, "suspicion reset to arrestSuspicionReset 10");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.FriskCaught));
            Assert.IsTrue(FindLogSummary(gm, WorldEventTypes.FriskCaught).Contains("Arrested in Ashford"));
            Assert.IsFalse(gm.Travel(Slice.CityB).success, "jail blocks travel");

            gm.AdvanceTicks(7); // tick 16: still serving the sentence
            Assert.AreEqual(InvestigationStates.UnderArrest, gm.InvestigationState);
            Assert.IsTrue(gm.IsJailed);
            gm.AdvanceTicks(1); // tick 17: released
            Assert.IsFalse(gm.IsJailed);
            Assert.AreEqual(InvestigationStates.Clear, gm.InvestigationState, "cooled off (suspicion 10, Heat 0)");
        }

        [Test]
        public void UnderArrest_Release_ToInvestigating_WhenCityHot()
        {
            GameManager gm = NewGame();
            gm.State.player.investigationState = InvestigationStates.UnderArrest;
            gm.State.player.jailUntilTick = 10;
            gm.AddHeat(Slice.Ashford, 45);
            gm.AdvanceTicks(3); // ticks 8, 9, 10
            Assert.AreEqual(10, gm.State.tickIndex);
            Assert.AreEqual(Investigating, gm.InvestigationState, "released into a hot city -> investigating");
        }

        [Test]
        public void InvestigatingOrUnderArrest_HeatFloor_EscalatesToWanted()
        {
            GameManager gm = NewGame();
            gm.State.player.investigationState = InvestigationStates.Investigating;
            gm.AddHeat(Slice.Ashford, 60);
            gm.AdvanceTicks(1); // tick 8
            Assert.AreEqual(InvestigationStates.Wanted, gm.InvestigationState);
            Assert.AreEqual(8 + 24, gm.WantedUntilTick, "wantedUntilTick = tick + wantedDurationTicks 24");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.WantedEscalated));

            GameManager gm2 = NewGame();
            gm2.State.player.investigationState = InvestigationStates.UnderArrest;
            gm2.State.player.jailUntilTick = 100;
            gm2.AddHeat(Slice.Ashford, 60);
            gm2.AdvanceTicks(1); // tick 8
            Assert.AreEqual(InvestigationStates.Wanted, gm2.InvestigationState, "under arrest + Heat floor -> wanted");
        }

        [Test]
        public void Wanted_ExpiresToClear_WhenHeatLow_WithEvadedEvent()
        {
            GameManager gm = NewGame();
            gm.State.player.investigationState = InvestigationStates.Wanted;
            gm.State.player.wantedUntilTick = 12;
            gm.AdvanceTicks(4); // ticks 8..11
            Assert.AreEqual(InvestigationStates.Wanted, gm.InvestigationState, "warrant still live before wantedUntilTick");
            gm.AdvanceTicks(1); // tick 12
            Assert.AreEqual(InvestigationStates.Clear, gm.InvestigationState);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.Evaded));
            Assert.IsFalse(gm.IsWanted);
        }

        [Test]
        public void Wanted_Stays_WhileCityHeatAtLeastWantedClearHeat()
        {
            GameManager gm = NewGame();
            gm.State.player.investigationState = InvestigationStates.Wanted;
            gm.State.player.wantedUntilTick = 10;
            gm.AddHeat(Slice.Ashford, 45);
            gm.AdvanceTicks(4); // tick 11: expiry passed but Heat 45 >= wantedClearHeat 40
            Assert.AreEqual(InvestigationStates.Wanted, gm.InvestigationState);
            Assert.AreEqual(0, CountLog(gm, WorldEventTypes.Evaded));
            gm.State.FindCity(Slice.Ashford).heat = 39;
            gm.AdvanceTicks(1); // tick 12: now cold enough
            Assert.AreEqual(InvestigationStates.Clear, gm.InvestigationState);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.Evaded));
        }

        [Test]
        public void Wanted_EscalatesToWantedDeadOrAlive_AtLethalHeat()
        {
            GameManager gm = NewGame();
            gm.State.player.investigationState = InvestigationStates.Wanted;
            gm.State.player.wantedUntilTick = 100;
            gm.AddHeat(Slice.Ashford, 80);
            gm.AdvanceTicks(1); // tick 8
            Assert.AreEqual(InvestigationStates.WantedDeadOrAlive, gm.InvestigationState);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.WantedDeadOrAlive));
            Assert.IsTrue(gm.IsWanted);
            Assert.IsTrue(gm.IsWantedDeadOrAlive);
        }

        [Test]
        public void WantedDeadOrAlive_DowngradesToWanted_BelowClearHeat()
        {
            GameManager gm = NewGame();
            gm.State.player.investigationState = InvestigationStates.WantedDeadOrAlive;
            gm.AddHeat(Slice.Ashford, 70); // below wantedDeadOrAliveClearHeat 79
            gm.AdvanceTicks(1); // tick 8
            Assert.AreEqual(InvestigationStates.Wanted, gm.InvestigationState);
            Assert.AreEqual(8 + 24, gm.WantedUntilTick, "downgrade restarts the warrant timer");

            GameManager gm2 = NewGame();
            gm2.State.player.investigationState = InvestigationStates.WantedDeadOrAlive;
            gm2.AddHeat(Slice.Ashford, 80);
            gm2.AdvanceTicks(1);
            Assert.AreEqual(InvestigationStates.WantedDeadOrAlive, gm2.InvestigationState, "Heat 80 keeps the lethal state");
        }

        // ------------------------------------------------------------------ assault escalation

        [Test]
        public void TryAssaultOfficer_NonLethal_ShoveEscalatesToWanted()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryAssaultOfficer(false));
            Assert.AreEqual(InvestigationStates.Wanted, gm.InvestigationState);
            Assert.AreEqual(10, gm.State.FindCity(Slice.Ashford).heat, "Heat + assaultShoveHeat 10");
            Assert.AreEqual(7 + 24, gm.WantedUntilTick);
            Assert.IsFalse(gm.IsJailed, "no jail immediately");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.AssaultOfficer));
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.WantedEscalated));
            Assert.IsTrue(gm.IsWanted);
            Assert.IsFalse(gm.IsWantedDeadOrAlive);
        }

        [Test]
        public void TryAssaultOfficer_Lethal_EscalatesToWantedDeadOrAlive()
        {
            GameManager gm = NewGame();
            gm.AddHeat(Slice.Ashford, 15);
            Assert.IsTrue(gm.TryAssaultOfficer(true));
            Assert.AreEqual(40, gm.State.FindCity(Slice.Ashford).heat, "15 + assaultLethalHeatGain 25");
            Assert.AreEqual(InvestigationStates.WantedDeadOrAlive, gm.InvestigationState);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.AssaultOfficer));
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.WantedDeadOrAlive));
            Assert.IsFalse(gm.IsJailed);
            // Next tick Heat 40 < wantedDeadOrAliveClearHeat 79 -> downgrades to wanted.
            gm.AdvanceTicks(1);
            Assert.AreEqual(InvestigationStates.Wanted, gm.InvestigationState);
        }

        // ------------------------------------------------------------------ contraband scan

        [Test]
        public void ScanContraband_CountsHotbarAndTrunk_AllTiers()
        {
            GameManager gm = NewGame();
            for (int i = 0; i < 3; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            BottleStock jar = new BottleStock(Slice.ProductBourbon, 100, 2);
            jar.packageTier = PackageTiers.Jar;
            Assert.IsTrue(gm.AddBottle(jar).success);
            string trunkId = AddTrunk(gm);
            ContainerState trunk = gm.FindContainer(trunkId);
            Assert.IsTrue(ContainerRules.Add(trunk, Stack(Slice.ProductBourbon, PackageTiers.Loose, 4), 20));
            Assert.IsTrue(ContainerRules.Add(trunk, Stack("herb", PackageTiers.Brick, 1), 20));

            ContrabandScan scan = InvestigationRules.ScanContraband(gm.State);
            Assert.AreEqual(5, scan.hotbarPackUnits, "3 loose + 2 jar pack units");
            Assert.AreEqual(13, scan.hotbarUnits, "3 + 2 x 5 = 13");
            Assert.AreEqual(5, scan.trunkPackUnits, "4 loose pack units + 1 brick pack");
            Assert.AreEqual(24, scan.trunkUnits, "4 + 20 = 24");
            Assert.AreEqual(37, scan.TotalUnits);
            Assert.AreEqual(10, scan.TotalPackUnits);
            Assert.AreEqual(2, scan.distinctProducts.Count);
            Assert.AreEqual(Slice.ProductBourbon, scan.distinctProducts[0]);
            Assert.AreEqual("herb", scan.distinctProducts[1]);
        }

        [Test]
        public void ScanContraband_IgnoresNonTrunkContainersAndEmptyState()
        {
            GameManager gm = NewGame();
            Assert.AreEqual(0, InvestigationRules.ScanContraband(gm.State).TotalUnits, "fresh game is clean");
            string rackId;
            Assert.IsTrue(gm.TryCreateContainer(ContainerKinds.Rack, Slice.Ashford, "", out rackId).success);
            ContainerRules.Add(gm.FindContainer(rackId), Stack(Slice.ProductBourbon, PackageTiers.Loose, 9), 20);
            string pouchId;
            Assert.IsTrue(gm.TryCreateContainer(ContainerKinds.Dealer, Slice.Ashford, "", out pouchId).success);
            ContainerRules.Add(gm.FindContainer(pouchId), Stack(Slice.ProductBourbon, PackageTiers.Loose, 5), 20);
            ContrabandScan scan = InvestigationRules.ScanContraband(gm.State);
            Assert.AreEqual(0, scan.trunkUnits, "racks and dealer pouches are not searched");
            Assert.AreEqual(0, scan.hotbarUnits);
            Assert.AreEqual(0, InvestigationRules.ScanContraband(null).TotalUnits);
        }

        // ------------------------------------------------------------------ frisk / captured / resisted

        [Test]
        public void ResolveFrisk_Clean_Passes_AndStateFollowsHeat()
        {
            GameManager gm = NewGame();
            FriskResult clean = gm.ResolveFrisk(false);
            Assert.IsTrue(clean.success);
            Assert.AreEqual("passed", clean.outcome);
            Assert.AreEqual(0, clean.confiscatedHotbarUnits + clean.confiscatedTrunkUnits);
            Assert.AreEqual(0, clean.fine);
            Assert.AreEqual(0, clean.jailTicks);
            Assert.AreEqual(InvestigationStates.Clear, clean.newState);
            Assert.AreEqual(InvestigationStates.Clear, gm.InvestigationState);
            Assert.AreEqual(7, gm.State.player.lastFriskTick);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.FriskPassed));

            gm.AddHeat(Slice.Ashford, 45);
            FriskResult hot = gm.ResolveFrisk(false);
            Assert.AreEqual("passed", hot.outcome);
            Assert.AreEqual(InvestigationStates.Investigating, hot.newState, "clean frisk in a hot city -> investigating");
            Assert.AreEqual(InvestigationStates.Investigating, gm.InvestigationState);
        }

        [Test]
        public void ResolveFrisk_Caught_ConfiscatesHotbarAndTrunk_FinesAndJails()
        {
            GameManager gm = NewGame();
            for (int i = 0; i < 5; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            BottleStock jar = new BottleStock(Slice.ProductBourbon, 100, 2);
            jar.packageTier = PackageTiers.Jar;
            Assert.IsTrue(gm.AddBottle(jar).success); // hotbar: 7 pack units, 15 units
            string trunkId = AddTrunk(gm);
            ContainerState trunk = gm.FindContainer(trunkId);
            Assert.IsTrue(ContainerRules.Add(trunk, Stack(Slice.ProductBourbon, PackageTiers.Loose, 4), 20));
            Assert.IsTrue(ContainerRules.Add(trunk, Stack("herb", PackageTiers.Brick, 1), 20)); // trunk: 2 pack units, 24 units
            gm.AddDirtyCash(100);

            FriskResult r = gm.ResolveFrisk(false);
            Assert.IsTrue(r.success);
            Assert.AreEqual("caught", r.outcome);
            Assert.AreEqual(7, r.confiscatedHotbarPackUnits);
            Assert.AreEqual(15, r.confiscatedHotbarUnits);
            Assert.AreEqual(5, r.confiscatedTrunkPackUnits, "4 loose + 1 brick pack");
            Assert.AreEqual(24, r.confiscatedTrunkUnits);
            Assert.AreEqual(20, r.fine, "20% of $100 dirty (friskFinePercent 20)");
            Assert.AreEqual(8, r.jailTicks, "friskJailTicks 8");
            Assert.AreEqual(InvestigationStates.UnderArrest, r.newState);
            Assert.AreEqual(10, r.newInvestigationHeat);
            Assert.AreEqual(0, gm.State.player.bottles.Count, "hotbar confiscated");
            Assert.AreEqual(0, trunk.stacks.Count, "trunk confiscated");
            Assert.AreEqual(80, gm.State.player.dirtyCash, "fine deducted");
            Assert.AreEqual(7 + 8, gm.JailUntilTick, "jailUntilTick = tick + 8");
            Assert.IsTrue(gm.IsJailed);
            Assert.IsFalse(gm.IsWanted);
            Assert.AreEqual(InvestigationStates.UnderArrest, gm.InvestigationState);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.FriskCaught));
            Assert.IsTrue(FindLogSummary(gm, WorldEventTypes.FriskCaught).Contains("confiscated 39 units, fined $20, jailed 8 ticks"));
            Assert.IsTrue(gm.Travel(Slice.CityB).error.Contains("jailed"), "jail blocks travel");
        }

        [Test]
        public void ResolveFrisk_Caught_FineCapLimitsTheFine()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.friskFineCap = 30;
            cfg.friskFinePercent = 20;
            GameManager gm = NewGame(cfg);
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            gm.AddDirtyCash(500);
            FriskResult r = gm.ResolveFrisk(false);
            Assert.AreEqual("caught", r.outcome);
            Assert.AreEqual(30, r.fine, "20% of 500 = 100 capped at friskFineCap 30");
            Assert.AreEqual(470, gm.State.player.dirtyCash);
        }

        [Test]
        public void ResolveFrisk_Caught_FinePercentTunable()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.friskFinePercent = 50;
            cfg.friskFineCap = 1000;
            GameManager gm = NewGame(cfg);
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            gm.AddDirtyCash(100);
            FriskResult r = gm.ResolveFrisk(false);
            Assert.AreEqual(50, r.fine, "50% of 100");
            Assert.AreEqual(50, gm.State.player.dirtyCash);
        }

        [Test]
        public void ResolveFrisk_Caught_HalfConfiscation_LeavesRemainder()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.friskConfiscateFraction = 0.5f;
            cfg.friskFinePercent = 0;
            GameManager gm = NewGame(cfg);
            BottleStock loose = new BottleStock(Slice.ProductBourbon, 100, 4);
            gm.State.player.bottles.Add(loose);
            BottleStock jar = new BottleStock(Slice.ProductBourbon, 80, 1);
            jar.packageTier = PackageTiers.Jar;
            gm.State.player.bottles.Add(jar);
            string trunkId = AddTrunk(gm);
            ContainerState trunk = gm.FindContainer(trunkId);
            Assert.IsTrue(ContainerRules.Add(trunk, Stack("herb", PackageTiers.Loose, 5), 20));

            FriskResult r = gm.ResolveFrisk(false);
            Assert.AreEqual("caught", r.outcome);
            Assert.AreEqual(3, r.confiscatedHotbarPackUnits, "ceil(4 x 0.5)=2 loose + 1 jar");
            Assert.AreEqual(7, r.confiscatedHotbarUnits, "2 loose units + 1 jar (5 units)");
            Assert.AreEqual(3, r.confiscatedTrunkPackUnits, "ceil(5 x 0.5) = 3");
            Assert.AreEqual(3, r.confiscatedTrunkUnits);
            Assert.AreEqual(2, loose.count, "2 loose remain");
            Assert.AreEqual(0, jar.count, "the single jar was taken");
            Assert.AreEqual(2, ContainerRules.CountUnits(trunk, null), "2 herb units remain in the trunk");
            Assert.AreEqual(0, r.fine);
        }

        [Test]
        public void ResolveFrisk_Resisted_EscalatesToWanted_WithoutConfiscation()
        {
            GameManager gm = NewGame();
            for (int i = 0; i < 5; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            gm.AddDirtyCash(100);
            FriskResult r = gm.ResolveFrisk(true);
            Assert.AreEqual("resisted_wanted", r.outcome);
            Assert.AreEqual(0, r.confiscatedHotbarPackUnits + r.confiscatedTrunkPackUnits, "nothing confiscated on a resist");
            Assert.AreEqual(0, r.fine);
            Assert.AreEqual(0, r.jailTicks);
            Assert.AreEqual(5, gm.BottleCount, "product kept");
            Assert.AreEqual(100, gm.State.player.dirtyCash, "cash kept");
            Assert.AreEqual(InvestigationStates.Wanted, r.newState);
            Assert.AreEqual(10, r.heatAdded);
            Assert.AreEqual(10, gm.State.FindCity(Slice.Ashford).heat);
            Assert.AreEqual(7 + 24, gm.WantedUntilTick);
            Assert.IsFalse(gm.IsJailed);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.ResistedArrest));
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.WantedEscalated));
        }

        [Test]
        public void ResolveFrisk_Resisted_WhileWantedDeadOrAlive_StaysLethal()
        {
            GameManager gm = NewGame();
            gm.State.player.investigationState = InvestigationStates.WantedDeadOrAlive;
            FriskResult r = gm.ResolveFrisk(true);
            Assert.AreEqual("resisted_wanted", r.outcome);
            Assert.AreEqual(InvestigationStates.WantedDeadOrAlive, r.newState);
            Assert.AreEqual(InvestigationStates.WantedDeadOrAlive, gm.InvestigationState);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.ResistedArrest));
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.WantedDeadOrAlive));
        }

        [Test]
        public void ResolveFrisk_Caught_WhileWantedDeadOrAlive_IsCapture()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.friskFinePercent = 20;
            cfg.friskFineCap = 250;
            GameManager gm = NewGame(cfg);
            gm.State.player.investigationState = InvestigationStates.WantedDeadOrAlive;
            gm.State.player.wantedUntilTick = 999;
            for (int i = 0; i < 2; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            gm.AddDirtyCash(100);
            FriskResult r = gm.ResolveFrisk(false);
            Assert.AreEqual("caught", r.outcome);
            Assert.AreEqual(InvestigationStates.UnderArrest, r.newState);
            Assert.AreEqual(0, gm.WantedUntilTick, "capture clears the warrant timer");
            Assert.AreEqual(7 + 8, gm.JailUntilTick);
            Assert.AreEqual(2, r.confiscatedHotbarPackUnits);
            Assert.AreEqual(20, r.fine);
            Assert.IsFalse(gm.IsWanted);
            Assert.IsFalse(gm.IsWantedDeadOrAlive);
            Assert.IsTrue(gm.IsJailed);
        }

        [Test]
        public void ResolveFrisk_ResistEscalatesDisabled_FallsThroughToScan()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.friskResistEscalates = false;
            GameManager gm = NewGame(cfg);
            FriskResult clean = gm.ResolveFrisk(true);
            Assert.AreEqual("passed", clean.outcome, "resistance ignored when friskResistEscalates is false");
            Assert.AreEqual(InvestigationStates.Clear, gm.InvestigationState);
            Assert.AreEqual(0, gm.State.FindCity(Slice.Ashford).heat);
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            FriskResult caught = gm.ResolveFrisk(true);
            Assert.AreEqual("caught", caught.outcome);
            Assert.AreEqual(InvestigationStates.UnderArrest, gm.InvestigationState);
        }

        [Test]
        public void ResolveFrisk_Passed_KeepsAStandingWarrant()
        {
            GameManager gm = NewGame();
            gm.State.player.investigationState = InvestigationStates.Wanted;
            gm.State.player.wantedUntilTick = 500;
            FriskResult r = gm.ResolveFrisk(false);
            Assert.AreEqual("passed", r.outcome);
            Assert.AreEqual(InvestigationStates.Wanted, r.newState, "a clean frisk does not cancel a warrant");
            Assert.AreEqual(InvestigationStates.Wanted, gm.InvestigationState);
            Assert.AreEqual(0, CountLog(gm, WorldEventTypes.WantedEscalated));
        }

        [Test]
        public void ResolveCapture_CapturesAWantedDeadOrAlivePlayer()
        {
            GameManager gm = NewGame();
            gm.State.player.investigationState = InvestigationStates.WantedDeadOrAlive;
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            FriskResult r = gm.ResolveCapture();
            Assert.AreEqual("caught", r.outcome);
            Assert.AreEqual(InvestigationStates.UnderArrest, gm.InvestigationState);
            Assert.IsTrue(gm.IsJailed);
        }

        // ------------------------------------------------------------------ helpers / save

        [Test]
        public void ReportSuspicion_ClampsTo0_100_AndReturnsTheNewValue()
        {
            GameManager gm = NewGame();
            Assert.AreEqual(20, gm.ReportSuspicion(20));
            Assert.AreEqual(100, gm.ReportSuspicion(500), "clamped at 100");
            Assert.AreEqual(0, gm.ReportSuspicion(-1000), "clamped at 0");
            Assert.AreEqual(25, gm.ReportSuspicion(25));
            gm.AdvanceTicks(1); // tick 8: 25 >= investigatingThreshold
            Assert.AreEqual(InvestigationStates.Investigating, gm.InvestigationState);
        }

        [Test]
        public void ReadHelpers_DescribeEveryState()
        {
            GameManager gm = NewGame();
            Assert.AreEqual("clear", gm.InvestigationState);
            Assert.IsFalse(gm.IsWanted);
            Assert.IsFalse(gm.IsWantedDeadOrAlive);
            Assert.AreEqual(0, gm.WantedUntilTick);

            gm.TryAssaultOfficer(false);
            Assert.AreEqual("wanted", gm.InvestigationState);
            Assert.IsTrue(gm.IsWanted);
            Assert.IsFalse(gm.IsWantedDeadOrAlive);

            gm.State.player.investigationState = InvestigationStates.WantedDeadOrAlive;
            Assert.AreEqual("wanted_dead_or_alive", gm.InvestigationState);
            Assert.IsTrue(gm.IsWanted);
            Assert.IsTrue(gm.IsWantedDeadOrAlive);

            gm.State.player.investigationState = InvestigationStates.UnderArrest;
            Assert.AreEqual("under_arrest", gm.InvestigationState);
            Assert.IsFalse(gm.IsWanted);
            Assert.IsFalse(gm.IsWantedDeadOrAlive);
        }

        [Test]
        public void SaveRoundTrip_PreservesInvestigationState()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.State.player.investigationState = InvestigationStates.Wanted;
            gm.State.player.investigationHeat = 44;
            gm.State.player.wantedUntilTick = 50;
            gm.State.player.lastFriskTick = 9;
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            string trunkId = AddTrunk(gm);
            ContainerRules.Add(gm.FindContainer(trunkId), Stack(Slice.ProductBourbon, PackageTiers.Jar, 1), 20);

            Assert.IsTrue(saves.Save(gm.State), "save");
            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(13, result.fromSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "v10 state with investigation fields round-trips deep-equal");
            Assert.AreEqual(InvestigationStates.Wanted, result.state.player.investigationState);
            Assert.AreEqual(44, result.state.player.investigationHeat);
            Assert.AreEqual(50, result.state.player.wantedUntilTick);
            Assert.AreEqual(9, result.state.player.lastFriskTick);
        }

        [Test]
        public void MigrationV9ToV10_DefaultsInvestigationState()
        {
            WorldState v9 = GameManager.CreateNewState(_cfg, _catalog);
            v9.schemaVersion = 9;
            v9.player.investigationState = "";
            v9.player.investigationHeat = -5;
            v9.player.wantedUntilTick = -2;
            v9.player.lastFriskTick = -3;
            WorldState migrated = SaveMigration.Migrate(v9);
            Assert.AreEqual(13, migrated.schemaVersion, "v9 save migrates on to the current schema 13");
            Assert.AreEqual(InvestigationStates.Clear, migrated.player.investigationState);
            Assert.AreEqual(0, migrated.player.investigationHeat);
            Assert.AreEqual(0, migrated.player.wantedUntilTick);
            Assert.AreEqual(0, migrated.player.lastFriskTick);
        }

        [Test]
        public void Normalise_RepairsInvestigationFields()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.investigationState = "bogus";
            state.player.investigationHeat = 150;
            state.player.wantedUntilTick = -4;
            state.player.lastFriskTick = -9;
            SaveMigration.Normalise(state);
            Assert.AreEqual(InvestigationStates.Clear, state.player.investigationState, "unknown state normalises to clear");
            Assert.AreEqual(100, state.player.investigationHeat, "suspicion clamped to 100");
            Assert.AreEqual(0, state.player.wantedUntilTick);
            Assert.AreEqual(0, state.player.lastFriskTick);

            state.player.investigationState = InvestigationStates.WantedDeadOrAlive;
            state.player.investigationHeat = -7;
            SaveMigration.Normalise(state);
            Assert.AreEqual(InvestigationStates.WantedDeadOrAlive, state.player.investigationState, "known states are kept");
            Assert.AreEqual(0, state.player.investigationHeat, "suspicion clamped to 0");
        }

        private const string Investigating = "investigating";
    }
}
