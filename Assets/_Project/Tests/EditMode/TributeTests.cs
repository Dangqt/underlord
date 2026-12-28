using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    [TestFixture]
    public class TributeTests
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

        [Test]
        public void Quota_ScalesWithOwnedCities()
        {
            // 1000 * (1 + 0.5 * owned)
            Assert.AreEqual(1000, TributeRules.QuotaForOwnedCities(0, _cfg));
            Assert.AreEqual(1500, TributeRules.QuotaForOwnedCities(1, _cfg));
            Assert.AreEqual(2000, TributeRules.QuotaForOwnedCities(2, _cfg));
            Assert.AreEqual(2500, TributeRules.QuotaForOwnedCities(3, _cfg));
            Assert.AreEqual(3000, TributeRules.QuotaForOwnedCities(4, _cfg));
            Assert.AreEqual(3500, TributeRules.QuotaForOwnedCities(5, _cfg));
        }

        [Test]
        public void Quota_CountsOnlyPlayerOwnedCities()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            // New game: ashford is owned by reds, city_b by blues -> 0 player cities.
            Assert.AreEqual(0, TributeRules.OwnedCityCount(state));
            Assert.AreEqual(1000, TributeRules.Quota(state, _cfg));

            state.FindCity(Slice.CityB).ownerFactionId = OwnerIds.Player;
            Assert.AreEqual(1, TributeRules.OwnedCityCount(state));
            Assert.AreEqual(1500, TributeRules.Quota(state, _cfg));

            state.FindCity(Slice.Ashford).ownerFactionId = OwnerIds.Player;
            Assert.AreEqual(2, TributeRules.OwnedCityCount(state));
            Assert.AreEqual(2000, TributeRules.Quota(state, _cfg));
        }

        [Test]
        public void NotDue_AtOtherTicks_LeavesStateUntouched()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.cleanCash = 5000;
            state.tickIndex = 164;

            WorldSimulator.Tick(state, _cfg, 165, _catalog);
            Assert.AreEqual(0, state.player.tributesPaid);
            Assert.AreEqual(0, state.player.strikes);
            Assert.AreEqual(TributeOutcome.NotDue, TributeRules.ProcessIfDue(state, _cfg, 165));

            // Rival events may be logged, but cash and tribute counters must not change.
            Assert.AreEqual(5000, state.player.cleanCash);
            for (int i = 0; i < state.log.Count; i++)
            {
                Assert.AreNotEqual(WorldEventTypes.TributePaid, state.log[i].type);
                Assert.AreNotEqual(WorldEventTypes.TributeMissed, state.log[i].type);
            }
        }

        [Test]
        public void TributePaid_AtTick166_TakesQuotaFromCleanCash_AndAwards50Xp()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.cleanCash = 1600;
            state.player.dirtyCash = 400; // dirty cash must not be used
            state.tickIndex = 165;

            WorldSimulator.Tick(state, _cfg, 166, _catalog);

            Assert.AreEqual(1, state.player.tributesPaid);
            Assert.AreEqual(0, state.player.strikes);
            Assert.AreEqual(600, state.player.cleanCash);
            Assert.AreEqual(400, state.player.dirtyCash);
            Assert.AreEqual(50, state.player.xp);
            Assert.AreEqual(1, state.player.level);

            WorldEvent paid = FindEvent(state, WorldEventTypes.TributePaid);
            Assert.IsNotNull(paid, "tribute_paid event missing from log");
            Assert.AreEqual(166L, paid.tick);
            Assert.IsTrue(paid.summary.Contains("1000"), paid.summary);
        }

        [Test]
        public void TributePaid_UsesScaledQuota_ForOwnedCities()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.FindCity(Slice.Ashford).ownerFactionId = OwnerIds.Player;
            state.FindCity(Slice.CityB).ownerFactionId = OwnerIds.Player;
            state.player.cleanCash = 2500;
            state.tickIndex = 165;

            TributeOutcome outcome = TributeRules.ProcessIfDue(state, _cfg, 166);

            Assert.AreEqual(TributeOutcome.Paid, outcome);
            Assert.AreEqual(500, state.player.cleanCash); // 2500 - 1000 * (1 + 0.5 * 2)
        }

        [Test]
        public void TributeMissed_GivesStrike_HeatPlus25_AndRivalAggressionBump()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.cleanCash = 999; // one dollar short
            state.tickIndex = 165;

            WorldSimulator.Tick(state, _cfg, 166, _catalog);

            Assert.AreEqual(1, state.player.strikes);
            Assert.AreEqual(0, state.player.tributesPaid);
            Assert.AreEqual(999, state.player.cleanCash);
            Assert.AreEqual(0, state.player.xp);

            CityState ashford = state.FindCity(Slice.Ashford);
            CityState cityB = state.FindCity(Slice.CityB);
            Assert.AreEqual(25, ashford.heat); // Strike Heat +25 (22:00 is night but below the 80 cop-stop threshold)
            Assert.AreEqual(0, cityB.heat);
            Assert.AreEqual(5, ashford.rivalAggressionBonus);
            Assert.AreEqual(5, cityB.rivalAggressionBonus);

            WorldEvent missed = FindEvent(state, WorldEventTypes.TributeMissed);
            Assert.IsNotNull(missed, "tribute_missed event missing from log");
            Assert.AreEqual(166L, missed.tick);
            Assert.IsTrue(missed.summary.Contains("by $1"), missed.summary); // shortfall $1
        }

        private static WorldEvent FindEvent(WorldState state, string type)
        {
            for (int i = 0; i < state.log.Count; i++)
            {
                if (state.log[i] != null && state.log[i].type == type) return state.log[i];
            }
            return null;
        }

        [Test]
        public void TributeMissed_Twice_ReachesLossThreshold()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.cleanCash = 0;
            TributeRules.ProcessIfDue(state, _cfg, 166);
            TributeRules.ProcessIfDue(state, _cfg, 334); // next week (Day 14 22:00)
            Assert.AreEqual(2, state.player.strikes);
            Assert.IsTrue(state.player.strikes >= _cfg.strikesBeforeLoss);
        }

        [Test]
        public void GameManager_TributeTick_RaisesTributeDueEvent_AndWorldEvent()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                gm.State.player.cleanCash = 1000;
                gm.State.tickIndex = 165;
                rec.TributeDueCount = 0;
                rec.WorldEventCount = 0;
                rec.WorldEvents.Clear();

                gm.AdvanceTick(); // -> tick 166

                Assert.AreEqual(166L, gm.State.tickIndex);
                Assert.AreEqual(1, rec.TributeDueCount);
                Assert.AreEqual(1000, rec.LastTributeQuota);
                Assert.AreEqual(0, gm.State.player.cleanCash);
                Assert.AreEqual(1, gm.State.player.tributesPaid);
                Assert.IsTrue(rec.WorldEvents.Exists(e => e.type == WorldEventTypes.TributePaid));
                Assert.IsTrue(rec.WorldEvents.Exists(e => e.type == WorldEventTypes.TributePaid && e.tick == 166));
            }
        }

        [Test]
        public void GameManager_MissedTribute_RaisesHeatChanged_AndTributeDue()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                gm.State.tickIndex = 165;
                rec.TributeDueCount = 0;
                rec.HeatCount = 0;
                rec.HeatCityIds.Clear();
                rec.WorldEvents.Clear();

                gm.AdvanceTick(); // -> tick 166

                Assert.AreEqual(1, rec.TributeDueCount);
                Assert.AreEqual(1, gm.State.player.strikes);
                Assert.IsTrue(rec.HeatCityIds.Contains(Slice.Ashford));
                Assert.AreEqual(25, gm.State.FindCity(Slice.Ashford).heat);
                Assert.IsTrue(rec.WorldEvents.Exists(e => e.type == WorldEventTypes.TributeMissed));
            }
        }

        [Test]
        public void NextWeek_TributeDueTick_IsOneWeekLater()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.cleanCash = 5000;
            state.tickIndex = 333;
            WorldSimulator.Tick(state, _cfg, 334, _catalog);
            Assert.AreEqual(1, state.player.tributesPaid);
            Assert.AreEqual(4000, state.player.cleanCash);
        }
    }
}
