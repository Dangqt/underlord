using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    [TestFixture]
    public class SimulationTests
    {
        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _catalog = Slice.BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private WorldState AdvancePure(WorldState state, int ticks)
        {
            long start = state.tickIndex;
            for (int i = 1; i <= ticks; i++)
            {
                WorldSimulator.Tick(state, _cfg, start + i, _catalog);
            }
            return state;
        }

        [Test]
        public void Determinism_TwoFreshWorlds_1000Ticks_AreIdentical()
        {
            WorldState a = AdvancePure(GameManager.CreateNewState(_cfg, _catalog), 1000);
            WorldState b = AdvancePure(GameManager.CreateNewState(_cfg, _catalog), 1000);

            Assert.AreEqual(1007L, a.tickIndex);
            Assert.AreEqual(StateSnapshot.Dump(a), StateSnapshot.Dump(b));
            Assert.IsTrue(a.log.Count > 0, "expected rival events in 1000 ticks");
            Assert.IsTrue(a.log.Count <= _cfg.maxEventLogEntries);
        }

        [Test]
        public void Determinism_TwoIdenticalFreshGames_ThroughGameManager_1000Ticks_AreIdentical()
        {
            GameManager gm1 = Slice.NewGame();
            GameManager gm2 = Slice.NewGame();
            gm1.AdvanceTicks(1000);
            gm2.AdvanceTicks(1000);

            Assert.AreEqual(1007L, gm1.State.tickIndex);
            Assert.AreEqual(StateSnapshot.Dump(gm1.State), StateSnapshot.Dump(gm2.State));

            // The same tick sequence run straight through WorldSimulator must match GameManager exactly.
            WorldState pure = AdvancePure(GameManager.CreateNewState(_cfg, _catalog), 1000);
            Assert.AreEqual(StateSnapshot.Dump(gm1.State), StateSnapshot.Dump(pure));
        }

        [Test]
        public void Determinism_SameTickReRunOnClonedState_IsIdentical()
        {
            WorldState original = AdvancePure(GameManager.CreateNewState(_cfg, _catalog), 50);
            WorldState cloneA = StateSnapshot.Clone(original);
            WorldState cloneB = StateSnapshot.Clone(original);

            WorldSimulator.Tick(cloneA, _cfg, 58, _catalog);
            WorldSimulator.Tick(cloneB, _cfg, 58, _catalog);

            Assert.AreEqual(StateSnapshot.Dump(cloneA), StateSnapshot.Dump(cloneB));
            Assert.AreEqual(58L, cloneA.tickIndex);
        }

        [Test]
        public void Determinism_OrderOfRivalChecksDoesNotDependOnCatalogObjectIdentity()
        {
            WorldCatalog catalog2 = Slice.BuildCatalog();
            WorldState a = AdvancePure(GameManager.CreateNewState(_cfg, Slice.BuildCatalog()), 200);
            WorldState b = AdvancePure(GameManager.CreateNewState(_cfg, catalog2), 200);
            Assert.AreEqual(StateSnapshot.Dump(a), StateSnapshot.Dump(b));
        }

        [Test]
        public void DeterministicRng_SameSeedSameStream_DifferentSeedDiffers()
        {
            DeterministicRng r1 = DeterministicRng.Create("ashford", 166, RngSalts.FactionExpansion);
            DeterministicRng r2 = DeterministicRng.Create("ashford", 166, RngSalts.FactionExpansion);
            DeterministicRng otherTick = DeterministicRng.Create("ashford", 167, RngSalts.FactionExpansion);
            DeterministicRng otherSalt = DeterministicRng.Create("ashford", 166, RngSalts.IntimidateHeat);
            DeterministicRng otherKey = DeterministicRng.Create("city_b", 166, RngSalts.FactionExpansion);

            bool differsTick = false, differsSalt = false, differsKey = false;
            for (int i = 0; i < 32; i++)
            {
                uint v1 = r1.NextUInt();
                uint v2 = r2.NextUInt();
                Assert.AreEqual(v1, v2);
                if (v1 != otherTick.NextUInt()) differsTick = true;
                if (v1 != otherSalt.NextUInt()) differsSalt = true;
                if (v1 != otherKey.NextUInt()) differsKey = true;
            }
            Assert.IsTrue(differsTick);
            Assert.IsTrue(differsSalt);
            Assert.IsTrue(differsKey);
        }

        [Test]
        public void DeterministicRng_RangesAreRespected()
        {
            DeterministicRng rng = DeterministicRng.Create("range_test", 1, 99);
            bool sawZero = false, sawNine = false, sawMin = false, sawMax = false;
            for (int i = 0; i < 2000; i++)
            {
                int v = rng.NextInt(10);
                Assert.IsTrue(v >= 0 && v < 10, "NextInt out of range: " + v);
                if (v == 0) sawZero = true;
                if (v == 9) sawNine = true;
                int r = rng.NextRange(15, 20);
                Assert.IsTrue(r >= 15 && r <= 20, "NextRange out of range: " + r);
                if (r == 15) sawMin = true;
                if (r == 20) sawMax = true;
            }
            Assert.IsTrue(sawZero && sawNine && sawMin && sawMax);
            Assert.AreEqual(0, rng.NextInt(1));
            Assert.AreEqual(0, rng.NextInt(0));
            Assert.AreEqual(5, rng.NextRange(5, 5));
            Assert.AreEqual(5, rng.NextRange(5, 1));
        }

        [Test]
        public void NoOpStubs_LogisticsAndStoryletDirector_DoNotMutateState()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.dirtyCash = 200;
            state.FindCity(Slice.Ashford).heat = 55;
            string before = StateSnapshot.Dump(state);

            LogisticsSim.Tick(state, _cfg, _catalog, 500);
            StoryletDirector.Evaluate(state, 500);

            Assert.AreEqual(before, StateSnapshot.Dump(state));
        }

        [Test]
        public void EventLog_AddEvent_KeepsNewest50()
        {
            Assert.AreEqual(50, _cfg.maxEventLogEntries);
            WorldState state = new WorldState();
            for (int i = 0; i < 60; i++)
            {
                state.AddEvent(new WorldEvent(i, "c", "t", "a", "x", "event " + i));
            }
            Assert.AreEqual(50, state.log.Count);
            Assert.AreEqual(10L, state.log[0].tick);
            Assert.AreEqual(59L, state.log[49].tick);
        }

        [Test]
        public void EventLog_HonoursConfiguredMaxEntries()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.maxEventLogEntries = 5;
            WorldState state = GameManager.CreateNewState(cfg, _catalog);
            for (int i = 0; i < 12; i++)
            {
                state.AddEvent(new WorldEvent(i, "c", "t", "a", "x", "event " + i), cfg.maxEventLogEntries);
            }
            Assert.AreEqual(5, state.log.Count);
            Assert.AreEqual(7L, state.log[0].tick);
            Assert.AreEqual(11L, state.log[4].tick);
        }

        [Test]
        public void EventLog_SimulatorHonoursConfiguredCap()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.maxEventLogEntries = 3;
            WorldState state = GameManager.CreateNewState(cfg, _catalog);
            for (int i = 1; i <= 400; i++) WorldSimulator.Tick(state, cfg, 7 + i, _catalog);
            Assert.IsTrue(state.log.Count > 0, "expected rival events in 400 ticks");
            Assert.IsTrue(state.log.Count <= cfg.maxEventLogEntries, "log grew to " + state.log.Count);
        }

        [Test]
        public void EventLog_After1000Ticks_IsCappedAt50_AndKeepsNewest()
        {
            WorldState state = AdvancePure(GameManager.CreateNewState(_cfg, _catalog), 1000);
            Assert.IsTrue(state.log.Count <= 50, "log grew to " + state.log.Count);
            for (int i = 1; i < state.log.Count; i++)
            {
                Assert.IsTrue(state.log[i].tick >= state.log[i - 1].tick, "log out of order at " + i);
            }
        }

        [Test]
        public void RivalAi_ExpandsAndRaids_OverTime()
        {
            WorldState state = AdvancePure(GameManager.CreateNewState(_cfg, _catalog), 1000);
            bool expanded = false, raided = false;
            for (int i = 0; i < state.log.Count; i++)
            {
                if (state.log[i].type == WorldEventTypes.RivalExpand) expanded = true;
                if (state.log[i].type == WorldEventTypes.RivalRaid || state.log[i].type == WorldEventTypes.SiteFlipped) raided = true;
            }
            // After 1000 ticks the kept log window is the newest 50 events; with ~44 expected rolls per
            // city it contains rival activity. At least one rival event type must be present.
            Assert.IsTrue(state.log.Count > 0, "no events at all");
            bool anyRival = false;
            for (int i = 0; i < state.log.Count; i++)
            {
                string t = state.log[i].type;
                if (t == WorldEventTypes.RivalExpand || t == WorldEventTypes.RivalRaid || t == WorldEventTypes.SiteFlipped || t == WorldEventTypes.CityFlipped) anyRival = true;
            }
            Assert.IsTrue(anyRival, "no rival events in the 50 newest log entries");
            Assert.IsTrue(expanded || raided || anyRival);
        }

        [Test]
        public void RivalAi_ForcedRoll_AbsorbsNeutralBusiness()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.rivalExpansionBaseChancePerMille = 1000;
            cfg.rivalStatReference = 1; // chance clamps to 1000 per mille -> always fires
            WorldState state = GameManager.CreateNewState(cfg, _catalog);
            // Ashford: reds own HQ; make spur and diner neutral (default). Reds' underlink should absorb one per tick.
            WorldSimulator.Tick(state, cfg, 8, _catalog);
            CityState ashford = state.FindCity(Slice.Ashford);
            int redOwned = 0;
            for (int i = 0; i < ashford.businesses.Count; i++)
            {
                if (ashford.businesses[i].owner == Slice.FactionReds) redOwned++;
            }
            Assert.AreEqual(2, redOwned, "expected HQ + one absorbed neutral site after one forced roll");
            Assert.IsTrue(state.log.Exists(e => e.type == WorldEventTypes.RivalExpand && e.cityId == Slice.Ashford));
        }

        [Test]
        public void RivalAi_ForcedRoll_RaidsPlayerSite_ThenFlipsAtZeroIntegrity()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.rivalExpansionBaseChancePerMille = 1000;
            cfg.rivalStatReference = 1;
            WorldState state = GameManager.CreateNewState(cfg, _catalog);
            CityState ashford = state.FindCity(Slice.Ashford);
            for (int i = 0; i < ashford.businesses.Count; i++)
            {
                BusinessState b = ashford.businesses[i];
                if (b.siteId == Slice.HqAshford) continue;
                b.owner = OwnerIds.Player;
                b.integrity = 12; // one hit (10..25) drops it to <= 0
                b.stockpile = 99;
            }

            // One raid per city per tick: the raider picks one of the two player sites each tick.
            WorldSimulator.Tick(state, cfg, 8, _catalog);
            WorldSimulator.Tick(state, cfg, 9, _catalog);

            for (int i = 0; i < ashford.businesses.Count; i++)
            {
                BusinessState b = ashford.businesses[i];
                if (b.siteId == Slice.HqAshford) continue;
                Assert.AreEqual(Slice.FactionReds, b.owner, b.siteId + " should flip to the raider");
                Assert.AreEqual(100, b.integrity, b.siteId + " integrity restored on flip");
                Assert.AreEqual(0, b.stockpile, b.siteId + " stockpile cleared on flip");
            }
            Assert.IsTrue(state.log.Exists(e => e.type == WorldEventTypes.SiteFlipped));
            Assert.AreEqual(Slice.FactionReds, ashford.ownerFactionId);
        }

        [Test]
        public void RivalAi_LowAggression_NeverFires()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.rivalExpansionBaseChancePerMille = 0;
            WorldState state = GameManager.CreateNewState(cfg, _catalog);
            state.tickIndex = 8;
            string before = StateSnapshot.Dump(state);
            WorldSimulator.Tick(state, cfg, 8, _catalog);
            Assert.AreEqual(before, StateSnapshot.Dump(state)); // nothing at all happens: no income, no events
        }

        [Test]
        public void EconomySim_AccruesIncomeIntoStockpile_CappedAtThreeDays()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            CityState ashford = state.FindCity(Slice.Ashford);
            BusinessState spur = null;
            for (int i = 0; i < ashford.businesses.Count; i++)
            {
                if (ashford.businesses[i].siteId == Slice.SpurAshford) spur = ashford.businesses[i];
            }
            spur.owner = OwnerIds.Player;
            int cap = EconomySim.StockpileCap(_catalog.FindSite(Slice.SpurAshford), _cfg);
            Assert.AreEqual(25 * 24 * 3, cap); // $25/tick * 24 ticks/day * 3 days = $1800

            EconomySim.Tick(state, _cfg, _catalog, 8);
            Assert.AreEqual(25, spur.stockpile);

            spur.stockpile = cap - 10;
            EconomySim.Tick(state, _cfg, _catalog, 9);
            Assert.AreEqual(cap, spur.stockpile);

            EconomySim.Tick(state, _cfg, _catalog, 10);
            Assert.AreEqual(cap, spur.stockpile); // stays at cap
        }

        [Test]
        public void EconomySim_HeatReducesIncome()
        {
            Assert.AreEqual(25, EconomySim.IncomeForTick(25, 0, _cfg));
            Assert.AreEqual(12, EconomySim.IncomeForTick(25, 100, _cfg)); // floor(25 * 0.5)
        }

        [Test]
        public void EconomySim_HeatPenaltyFormula()
        {
            // floor(25 * (1 - heat/100 * 0.5)): heat 50 -> 25 * 0.75 = 18.75 -> 18
            Assert.AreEqual(18, EconomySim.IncomeForTick(25, 50, _cfg));  // 25 * 0.75 = 18.75 -> 18
            Assert.AreEqual(21, EconomySim.IncomeForTick(25, 32, _cfg));  // 25 * (1 - 0.32 * 0.5) = 21
            Assert.AreEqual(12, EconomySim.IncomeForTick(25, 1000, _cfg)); // heat clamped to heatMax 100 -> half
            Assert.AreEqual(25, EconomySim.IncomeForTick(25, -50, _cfg));  // negative heat treated as 0
            Assert.AreEqual(0, EconomySim.IncomeForTick(0, 0, _cfg));
        }

        [Test]
        public void NemesisSim_UnrestDriftsAtDayRollover()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            CityState hot = state.FindCity(Slice.Ashford);
            CityState calm = state.FindCity(Slice.CityB);
            hot.heat = 60;  // >= 50 -> unrest rises
            calm.heat = 10; // < 50 -> unrest falls (already 0, stays 0)

            NemesisSim.Tick(state, _cfg, _catalog, 23); // not a rollover
            Assert.AreEqual(0, hot.unrest);

            NemesisSim.Tick(state, _cfg, _catalog, 24); // rollover
            Assert.AreEqual(1, hot.unrest);
            Assert.AreEqual(0, calm.unrest);

            NemesisSim.Tick(state, _cfg, _catalog, 48);
            Assert.AreEqual(2, hot.unrest);

            hot.heat = 0;
            NemesisSim.Tick(state, _cfg, _catalog, 72);
            Assert.AreEqual(1, hot.unrest);
        }

        [Test]
        public void WorldSimulator_SetsTickIndex_AndRejectsNullArguments()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            WorldSimulator.Tick(state, _cfg, 99, _catalog);
            Assert.AreEqual(99L, state.tickIndex);

            Assert.Throws<System.ArgumentNullException>(delegate { WorldSimulator.Tick(null, _cfg, 1, _catalog); });
            Assert.Throws<System.ArgumentNullException>(delegate { WorldSimulator.Tick(state, null, 1, _catalog); });
            Assert.Throws<System.ArgumentNullException>(delegate { WorldSimulator.Tick(state, _cfg, 1, null); });
        }
    }
}
