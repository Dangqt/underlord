using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Wave F (schemaVersion 11) — the economy balance pass: the per-day laundering usage
    /// counter, base site integrity regen, the sit-down tribute cooldown, shell cost / capacity
    /// tunables and the new milestone XP sources (shells, sit-down tributes, quests) that feed
    /// the retuned L6-L8 XP ladder.
    /// </summary>
    [TestFixture]
    public class BalanceTuningTests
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
            _cfg.curfewSuspicionPerTick = 0;
            _catalog = Slice.BuildCatalog();
            // One nemesis (id nem_02) so sit-down rules can run on the slice fixture.
            _catalog.nemeses.Add(new NemesisData { id = "nem_02", displayName = "Test Nemesis", homeCityId = Slice.Ashford });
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

        private static void AssertList(List<int> list, params int[] expected)
        {
            Assert.IsNotNull(list);
            Assert.AreEqual(expected.Length, list.Count);
            for (int i = 0; i < expected.Length; i++) Assert.AreEqual(expected[i], list[i], "index " + i);
        }

        // ------------------------------------------------------------------ tunables

        [Test]
        public void Defaults_WaveFBalanceTunables()
        {
            BalanceConfig d = Slice.NewConfig(); // untouched defaults
            Assert.AreEqual(12, d.rivalExpansionBaseChancePerMille, "rival churn throttled from 40 to 12 per mille");
            Assert.AreEqual(2, d.siteIntegrityRegenPerDay);
            Assert.AreEqual(168, d.sitDownTributeCooldownTicks);
            Assert.AreEqual(72, d.sitDownTruceTicks, "truce unchanged");
            AssertList(d.shellSetupCosts, 800, 2400, 6000, 15000);
            AssertList(d.shellDailyCapacities, 200, 600, 1200, 4000);
            AssertList(d.shellAuditRiskPerMille, 10, 20, 30, 50);
            AssertList(d.levelXpThresholds, 0, 100, 300, 600, 1000, 1600, 2200, 2700);
            Assert.AreEqual(40, d.xpShellFormed);
            Assert.AreEqual(25, d.xpSitDownTribute);
            Assert.AreEqual(25, d.xpQuestClaimed);

            BalanceConfig clone = d.Clone();
            Assert.AreEqual(2, clone.siteIntegrityRegenPerDay);
            Assert.AreEqual(168, clone.sitDownTributeCooldownTicks);
            Assert.AreEqual(40, clone.xpShellFormed);
            Assert.AreEqual(25, clone.xpSitDownTribute);
            Assert.AreEqual(25, clone.xpQuestClaimed);
            clone.shellSetupCosts.Add(1);
            Assert.AreEqual(4, d.shellSetupCosts.Count, "Clone copies the shell lists");
            clone.levelXpThresholds.Add(1);
            Assert.AreEqual(8, d.levelXpThresholds.Count, "Clone copies levelXpThresholds");
        }

        [Test]
        public void XpThresholds_AreAscending_AndReachMaxLevel8()
        {
            for (int i = 1; i < _cfg.levelXpThresholds.Count; i++)
            {
                Assert.IsTrue(_cfg.levelXpThresholds[i] > _cfg.levelXpThresholds[i - 1], "threshold " + i + " must ascend");
            }
            Assert.AreEqual(8, ProgressionSystem.MaxLevel(_cfg));
            Assert.AreEqual(8, ProgressionSystem.LevelForXp(_cfg.levelXpThresholds[7], _cfg));
            Assert.AreEqual(7, ProgressionSystem.LevelForXp(_cfg.levelXpThresholds[7] - 1, _cfg));
        }

        // ------------------------------------------------------------------ site integrity regen

        [Test]
        public void SiteIntegrityRegen_Heals2PerDay_UpToMax_PlayerSitesOnly()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            BusinessState spur = gm.State.FindBusiness(Slice.SpurAshford, out _);
            spur.integrity = 10;
            BusinessState hq = gm.State.FindBusiness(Slice.HqAshford, out _); // rival-owned
            hq.integrity = 10;

            EconomySim.RegenerateIntegrity(gm.State, _cfg, _catalog);
            Assert.AreEqual(12, spur.integrity, "+2 per call");
            Assert.AreEqual(10, hq.integrity, "rival sites do not regenerate");

            for (int i = 0; i < 100; i++) EconomySim.RegenerateIntegrity(gm.State, _cfg, _catalog);
            Assert.AreEqual(100, spur.integrity, "capped at the site's integrityMax");
        }

        [Test]
        public void SiteIntegrityRegen_RunsAtDayRollover_AddsToCleanTitlesPerk()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            BusinessState spur = gm.State.FindBusiness(Slice.SpurAshford, out _);
            spur.integrity = 50;
            gm.AdvanceTicks(17); // tick 24 rollover
            Assert.AreEqual(52, spur.integrity, "rollover regen +2");
        }

        // ------------------------------------------------------------------ launder per-day usage

        private static WorldCatalog TwoFrontCatalog(out WorldState state)
        {
            WorldCatalog catalog = new WorldCatalog();
            catalog.businesses.Add(new BusinessData { id = "rusty_spur", kind = "dive_bar", launderPerDay = 250 });
            catalog.businesses.Add(new BusinessData { id = "laundry_b", kind = "diner", launderPerDay = 100 });
            catalog.sites.Add(new BusinessSiteData { siteId = "spur_a", cityId = "a", kind = "dive_bar", integrityMax = 100 });
            catalog.sites.Add(new BusinessSiteData { siteId = "front_b", cityId = "b", kind = "diner", integrityMax = 100 });
            catalog.cities.Add(new CityData { id = "a", displayName = "A" });
            catalog.cities.Add(new CityData { id = "b", displayName = "B" });
            state = new WorldState();
            state.player.homeCityId = "a";
            state.player.currentCityId = "a";
            state.player.cleanCash = 0;
            state.player.dirtyCash = 1000;
            CityState a = new CityState { cityId = "a" };
            a.businesses.Add(new BusinessState { siteId = "spur_a", kind = "dive_bar", owner = OwnerIds.Player, integrity = 100 });
            CityState b = new CityState { cityId = "b" };
            b.businesses.Add(new BusinessState { siteId = "front_b", kind = "diner", owner = OwnerIds.Player, integrity = 100 });
            state.cities.Add(a);
            state.cities.Add(b);
            state.tickIndex = 7;
            return catalog;
        }

        [Test]
        public void Launder_PerDayUsage_DrawsFromCitiesInOrder_AndResetsNextDay()
        {
            WorldState state;
            WorldCatalog catalog = TwoFrontCatalog(out state);
            BalanceConfig cfg = new BalanceConfig(); // no bookkeeper lieutenant in this bare state

            Assert.AreEqual(350, LaunderRules.DailyCapacity(state, catalog, cfg), "250 + 100 across two cities");
            Assert.AreEqual(350, LaunderRules.RemainingCapacity(state, catalog, cfg, 7L));

            Assert.AreEqual(350, LaunderRules.Apply(state, catalog, 1000, cfg, 7L), "first call: 250 from A, then 100 from B");
            Assert.AreEqual(250, state.cities[0].launderUsedToday);
            Assert.AreEqual(100, state.cities[1].launderUsedToday);
            Assert.AreEqual(7L, state.cities[0].launderUsedTick);
            Assert.AreEqual(7L, state.cities[1].launderUsedTick);
            Assert.AreEqual(0, LaunderRules.RemainingCapacity(state, catalog, cfg, 20L), "same day (tick 20): nothing left");
            Assert.AreEqual(0, LaunderRules.Apply(state, catalog, 1000, cfg, 20L), "a second call the same day converts nothing");
            Assert.AreEqual(650, state.player.dirtyCash, "dirty cash untouched by the capped second call");

            Assert.AreEqual(350, LaunderRules.RemainingCapacity(state, catalog, cfg, 24L), "next day (tick 24): full capacity again");
            Assert.AreEqual(350, LaunderRules.Apply(state, catalog, 1000, cfg, 24L));
            Assert.AreEqual(700, state.player.cleanCash);
            Assert.AreEqual(300, state.player.dirtyCash);
        }

        [Test]
        public void Launder_ManualPlusRollover_CannotExceedTheDaysCapacity()
        {
            BalanceConfig cfg = _cfg.Clone();
            GameManager gm = NewGame(cfg);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            gm.AddDirtyCash(5000);

            Assert.AreEqual(250, gm.Launder(250), "day 1 manual laundering uses the whole $250/day capacity");
            Assert.AreEqual(0, gm.Launder(250), "second manual call the same day converts nothing");
            Assert.AreEqual(0, LaunderRules.RemainingCapacity(gm.State, _catalog, cfg, gm.State.tickIndex), "no capacity left today");
            Assert.AreEqual(4750, gm.State.player.dirtyCash);
            Assert.AreEqual(300, gm.State.player.cleanCash, "50 + 250");

            gm.AdvanceTicks(17); // tick 24 rollover = a new day: $250 rollover laundering
            Assert.AreEqual(4500, gm.State.player.dirtyCash, "rollover launders the new day's capacity");
            Assert.AreEqual(550, gm.State.player.cleanCash, "50 + 250 manual + 250 rollover");
        }

        // ------------------------------------------------------------------ sit-down tribute cooldown

        [Test]
        public void SitDown_Tribute_SetsCooldown_AndBlocksTheNextSitDown()
        {
            BalanceConfig cfg = _cfg.Clone();
            GameManager gm = NewGame(cfg);
            Assert.IsTrue(gm.TryBeginSitDown("nem_02").success);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.RevealLeverage).success);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.DemandTribute).success);
            Assert.AreEqual("tribute", gm.SitDown.lastOutcome);
            NemesisState n = null;
            for (int i = 0; i < gm.State.player.nemeses.Count; i++) if (gm.State.player.nemeses[i].id == "nem_02") n = gm.State.player.nemeses[i];
            Assert.IsNotNull(n);
            long tributeTick = 7L;
            Assert.AreEqual(tributeTick + cfg.sitDownTruceTicks, n.truceUntilTick, "truce still 72 ticks");
            Assert.AreEqual(tributeTick + cfg.sitDownTributeCooldownTicks, n.tributeCooldownUntilTick, "tribute cooldown = tick + 168");
            Assert.IsTrue(NemesisRules.InTributeCooldown(n, tributeTick));
            Assert.IsFalse(NemesisRules.InTributeCooldown(n, tributeTick + cfg.sitDownTributeCooldownTicks));

            // Past the truce (tick 79) but inside the cooldown: refused.
            gm.State.tickIndex = tributeTick + cfg.sitDownTruceTicks;
            CoreResult early = gm.TryBeginSitDown("nem_02");
            Assert.IsFalse(early.success);
            Assert.AreEqual("tribute cooldown until tick " + (tributeTick + cfg.sitDownTributeCooldownTicks), early.error);

            // At the cooldown tick the nemesis sits down again.
            gm.State.tickIndex = tributeTick + cfg.sitDownTributeCooldownTicks;
            Assert.IsTrue(gm.TryBeginSitDown("nem_02").success, "sit-down allowed once the cooldown expires");
        }

        [Test]
        public void SitDown_Truce_DoesNotSetTributeCooldown()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.sitDownTruceAcceptPerMille = 1000;
            GameManager gm = NewGame(cfg);
            Assert.IsTrue(gm.TryBeginSitDown("nem_02").success);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.OfferTruce).success);
            Assert.AreEqual("truce", gm.SitDown.lastOutcome);
            NemesisState n = null;
            for (int i = 0; i < gm.State.player.nemeses.Count; i++) if (gm.State.player.nemeses[i].id == "nem_02") n = gm.State.player.nemeses[i];
            Assert.AreEqual(0L, n.tributeCooldownUntilTick, "a truce (no tribute) leaves no cooldown");
        }

        [Test]
        public void SaveRoundTrip_PreservesLaunderUsageAndTributeCooldown()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            gm.AddDirtyCash(100);
            Assert.AreEqual(100, gm.Launder(100));
            Assert.IsTrue(gm.TryBeginSitDown("nem_02").success);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.RevealLeverage).success);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.DemandTribute).success);

            Assert.IsTrue(saves.Save(gm.State), "save");
            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(11, result.fromSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "launder usage + tribute cooldown round-trip deep-equal");
            Assert.AreEqual(100, result.state.FindCity(Slice.Ashford).launderUsedToday);
            Assert.AreEqual(7L, result.state.FindCity(Slice.Ashford).launderUsedTick);
            Assert.AreEqual(7L + _cfg.sitDownTributeCooldownTicks, result.state.player.nemeses[0].tributeCooldownUntilTick);
        }

        [Test]
        public void Normalise_RepairsWaveFFields()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.cities[0].launderUsedToday = -10;
            state.cities[0].launderUsedTick = -4;
            state.player.nemeses[0].tributeCooldownUntilTick = -9;
            SaveMigration.Normalise(state);
            Assert.AreEqual(0, state.cities[0].launderUsedToday);
            Assert.AreEqual(0L, state.cities[0].launderUsedTick);
            Assert.AreEqual(0L, state.player.nemeses[0].tributeCooldownUntilTick);

            state.cities[0].launderUsedToday = 120;
            state.cities[0].launderUsedTick = 30;
            state.player.nemeses[0].tributeCooldownUntilTick = 175;
            SaveMigration.Normalise(state);
            Assert.AreEqual(120, state.cities[0].launderUsedToday, "valid values kept");
            Assert.AreEqual(30L, state.cities[0].launderUsedTick);
            Assert.AreEqual(175L, state.player.nemeses[0].tributeCooldownUntilTick);
        }

        // ------------------------------------------------------------------ XP sources

        [Test]
        public void FormShell_AwardsXpShellFormed()
        {
            GameManager gm = NewGame();
            gm.AddCleanCash(750); // clean 800
            int xpBefore = gm.State.player.xp;
            Assert.AreEqual(0, xpBefore);
            Assert.IsTrue(gm.TryFormShell(Slice.Ashford, ShellTiers.CornerStore).success);
            Assert.AreEqual(_cfg.xpShellFormed, gm.State.player.xp);
            Assert.IsFalse(gm.TryFormShell(Slice.Ashford, ShellTiers.CornerStore).success, "clean 0: second shell refused, no XP");
            Assert.AreEqual(_cfg.xpShellFormed, gm.State.player.xp);
        }

        [Test]
        public void SitDownTribute_AwardsXpSitDownTribute_ButBreakdownDoesNot()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBeginSitDown("nem_02").success);
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.RevealLeverage).success);
            Assert.AreEqual(0, gm.State.player.xp, "no XP before the sit-down ends");
            Assert.IsTrue(gm.TrySitDownMove(SitDownMoves.DemandTribute).success);
            Assert.AreEqual(_cfg.xpSitDownTribute, gm.State.player.xp, "tribute win grants the milestone XP");

            BalanceConfig fail = _cfg.Clone();
            fail.sitDownThreatenSuccessPerMille = 0;
            GameManager gm2 = NewGame(fail);
            Assert.IsTrue(gm2.TryBeginSitDown("nem_02").success);
            Assert.IsTrue(gm2.TrySitDownMove(SitDownMoves.Threaten).success);
            Assert.IsTrue(gm2.TrySitDownMove(SitDownMoves.Threaten).success); // breakdown
            Assert.AreEqual("breakdown", gm2.SitDown.lastOutcome);
            Assert.AreEqual(0, gm2.State.player.xp, "a breakdown grants no XP");
        }

        [Test]
        public void ClaimQuest_AwardsXpQuestClaimed()
        {
            GameManager gm = NewGame();
            // q_<faction>_1 ("Foot in the door") completes once the player owns 2 sites.
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.DinerAshford, 0).success);
            int xpBefore = gm.State.player.xp;

            CoreResult r1 = gm.TryClaimQuest("q_reds_1");
            Assert.IsTrue(r1.success, r1.error);
            Assert.AreEqual(_cfg.xpQuestClaimed, gm.State.player.xp - xpBefore, "a claimed quest pays xpQuestClaimed");

            CoreResult r2 = gm.TryClaimQuest("q_blues_1");
            Assert.IsTrue(r2.success, r2.error);
            Assert.AreEqual(2 * _cfg.xpQuestClaimed, gm.State.player.xp - xpBefore, "each claimed quest pays again");

            CoreResult again = gm.TryClaimQuest("q_reds_1");
            Assert.IsFalse(again.success, "already claimed: no double XP");
            Assert.AreEqual(2 * _cfg.xpQuestClaimed, gm.State.player.xp - xpBefore);
        }
    }
}
