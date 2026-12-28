using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// T-034: run outcome (Win/Lose) and the end-of-tick city capture / loss rules.
    /// Win  = first weekly tribute paid (tick 166, Day 7 22:00) — terminal for the slice.
    /// Lost = strikes reach strikesBeforeLoss (2), or the player loses the last city after having
    ///        captured at least one (never lost at start with zero cities).
    /// </summary>
    [TestFixture]
    public class RunOutcomeTests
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

        private static WorldEvent FindEvent(WorldState state, string type)
        {
            for (int i = 0; i < state.log.Count; i++)
            {
                if (state.log[i] != null && state.log[i].type == type) return state.log[i];
            }
            return null;
        }

        /// <summary>Pure state: Ashford is owned by the player with all three sites, already recorded as captured (+100 XP).</summary>
        private WorldState PlayerOwnsAshfordState(BalanceConfig cfg)
        {
            WorldState state = GameManager.CreateNewState(cfg, _catalog);
            CityState ashford = state.FindCity(Slice.Ashford);
            ashford.ownerFactionId = OwnerIds.Player;
            for (int i = 0; i < ashford.businesses.Count; i++) ashford.businesses[i].owner = OwnerIds.Player;
            state.player.capturedCityIds.Add(Slice.Ashford);
            state.player.xp = cfg.xpFirstCityCapture;
            state.player.level = ProgressionSystem.LevelForXp(state.player.xp, cfg);
            return state;
        }

        // ------------------------------------------------------------------ win

        [Test]
        public void Win_FirstTributePaid_AtTick166_RaisesRunEnded()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                gm.AddCleanCash(950); // 50 + 950 = $1,000 clean
                Assert.AreEqual(1000, gm.State.player.cleanCash);
                gm.AdvanceTicks(158); // 7 -> 165 (one tick before the Day 7 22:00 tribute)
                Assert.AreEqual(165L, gm.State.tickIndex);
                Assert.IsFalse(gm.IsRunOver);
                Assert.AreEqual(0, rec.RunEndedCount);
                Assert.AreEqual(RunOutcomes.InProgress, gm.RunOutcome);
                Assert.AreEqual("", gm.RunOutcomeReason);

                gm.AdvanceTick(); // -> tick 166: tribute paid

                Assert.AreEqual(166L, gm.State.tickIndex);
                Assert.AreEqual(1, gm.State.player.tributesPaid);
                Assert.AreEqual(0, gm.State.player.cleanCash);
                Assert.AreEqual(50, gm.State.player.xp); // xpTributeHit
                Assert.AreEqual(RunOutcomes.Won, gm.RunOutcome);
                Assert.AreEqual(RunStateRules.WinReasonTribute, gm.RunOutcomeReason);
                Assert.IsTrue(gm.RunOutcomeReason.Contains("Tribute paid"), gm.RunOutcomeReason);
                Assert.IsTrue(gm.IsRunOver);
                Assert.AreEqual(RunOutcomes.Won, gm.State.player.runOutcome);
                Assert.AreEqual(1, rec.RunEndedCount);
                Assert.AreEqual(RunOutcomes.Won, rec.LastOutcome);
                Assert.AreEqual(RunStateRules.WinReasonTribute, rec.LastReason);
            }
        }

        [Test]
        public void Win_IsTerminal_NoFurtherTributeIsCollected()
        {
            GameManager gm = Slice.NewGame();
            gm.AddCleanCash(950);
            gm.AdvanceTicks(159); // -> tick 166: Won
            Assert.AreEqual(RunOutcomes.Won, gm.RunOutcome);

            gm.AddCleanCash(2000);
            gm.AdvanceTicks(168); // -> tick 334: next tribute-due tick

            Assert.AreEqual(334L, gm.State.tickIndex);
            Assert.AreEqual(1, gm.State.player.tributesPaid); // no second tribute
            Assert.AreEqual(2000, gm.State.player.cleanCash); // untouched
            Assert.AreEqual(0, gm.State.player.strikes);
            Assert.AreEqual(RunOutcomes.Won, gm.RunOutcome);
            Assert.IsFalse(gm.State.log.Exists(e => e != null && e.tick == 334 && (e.type == WorldEventTypes.TributePaid || e.type == WorldEventTypes.TributeMissed)));
        }

        [Test]
        public void Win_OnSecondWeek_AfterOneMissedTribute()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            TributeOutcome first = TributeRules.ProcessIfDue(state, _cfg, 166); // clean 50 < 1000 -> strike 1
            Assert.AreEqual(TributeOutcome.Missed, first);
            Assert.AreEqual(1, state.player.strikes);
            Assert.AreEqual(RunOutcomes.InProgress, state.player.runOutcome); // one strike is not over

            state.player.cleanCash = 2000;
            TributeOutcome second = TributeRules.ProcessIfDue(state, _cfg, 334);

            Assert.AreEqual(TributeOutcome.Paid, second);
            Assert.AreEqual(1, state.player.tributesPaid);
            Assert.AreEqual(1, state.player.strikes);
            Assert.AreEqual(1000, state.player.cleanCash);
            Assert.AreEqual(RunOutcomes.Won, state.player.runOutcome);
            Assert.AreEqual(RunStateRules.WinReasonTribute, state.player.runOutcomeReason);
        }

        // ------------------------------------------------------------------ lose: strikes

        [Test]
        public void Lose_SecondMissedTribute_AtTick334_RaisesRunEnded_AndStopsTribute()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame(); // $50 clean -> cannot pay $1,000
                gm.AdvanceTicks(159); // 7 -> 166
                Assert.AreEqual(166L, gm.State.tickIndex);
                Assert.AreEqual(1, gm.State.player.strikes);
                Assert.AreEqual(RunOutcomes.InProgress, gm.RunOutcome);
                Assert.IsFalse(gm.IsRunOver);
                Assert.AreEqual(0, rec.RunEndedCount);

                gm.AdvanceTicks(168); // 166 -> 334: second missed tribute

                Assert.AreEqual(334L, gm.State.tickIndex);
                Assert.AreEqual(2, gm.State.player.strikes);
                Assert.AreEqual(0, gm.State.player.tributesPaid);
                Assert.AreEqual(RunOutcomes.Lost, gm.RunOutcome);
                Assert.AreEqual(RunStateRules.LossReasonStrikes(_cfg), gm.RunOutcomeReason);
                Assert.IsTrue(gm.RunOutcomeReason.Contains("Missed 2 tributes"), gm.RunOutcomeReason);
                Assert.IsTrue(gm.IsRunOver);
                Assert.AreEqual(1, rec.RunEndedCount);
                Assert.AreEqual(RunOutcomes.Lost, rec.LastOutcome);
                Assert.AreEqual(gm.RunOutcomeReason, rec.LastReason);

                // Terminal: the next due tick (502) is skipped — no third strike, no payment, no event.
                gm.AddCleanCash(5000);
                gm.AdvanceTicks(168); // 334 -> 502
                Assert.AreEqual(502L, gm.State.tickIndex);
                Assert.AreEqual(2, gm.State.player.strikes);
                Assert.AreEqual(0, gm.State.player.tributesPaid);
                Assert.AreEqual(5050, gm.State.player.cleanCash); // 50 + 5000, untouched (no tribute, no cop fine)
                Assert.AreEqual(1, rec.RunEndedCount);
                Assert.AreEqual(RunOutcomes.Lost, gm.RunOutcome);
                Assert.IsFalse(gm.State.log.Exists(e => e != null && e.tick == 502 && (e.type == WorldEventTypes.TributePaid || e.type == WorldEventTypes.TributeMissed)));
            }
        }

        [Test]
        public void NoLoss_AtStart_WithZeroCitiesOwned_AndNeverOwned()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            Assert.AreEqual(0, TributeRules.OwnedCityCount(state));
            Assert.AreEqual(0, state.player.capturedCityIds.Count);
            Assert.IsFalse(RunStateRules.EvaluateLoss(state, _cfg)); // never owned a city -> not a loss
            Assert.AreEqual(RunOutcomes.InProgress, state.player.runOutcome);

            state.player.strikes = 1;
            Assert.IsFalse(RunStateRules.EvaluateLoss(state, _cfg)); // one strike -> still in progress
            state.player.strikes = 0;

            // Run through the first missed tribute (tick 166) with no owned cities: strike 1 only.
            for (int i = 1; i <= 160; i++) WorldSimulator.Tick(state, _cfg, 7 + i, _catalog); // .. -> tick 167
            Assert.AreEqual(1, state.player.strikes);
            Assert.AreEqual(0, TributeRules.OwnedCityCount(state));
            Assert.AreEqual(0, state.player.capturedCityIds.Count);
            Assert.AreEqual(RunOutcomes.InProgress, state.player.runOutcome);
        }

        // ------------------------------------------------------------------ city capture (end of tick)

        [Test]
        public void Capture_AtEndOfTick_HqPlus60Percent_RecordsCityXpAndEvent()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            CityState ashford = state.FindCity(Slice.Ashford);
            for (int i = 0; i < ashford.businesses.Count; i++) ashford.businesses[i].owner = OwnerIds.Player; // HQ + Spur + Diner = 3/3
            Assert.AreEqual(Slice.FactionReds, ashford.ownerFactionId); // not yet flipped before the tick
            Assert.AreEqual(0, state.player.capturedCityIds.Count);

            WorldSimulator.Tick(state, _cfg, 8, _catalog); // end-of-tick finalisation captures Ashford

            Assert.AreEqual(OwnerIds.Player, ashford.ownerFactionId);
            Assert.AreEqual(1, state.player.capturedCityIds.Count);
            Assert.AreEqual(Slice.Ashford, state.player.capturedCityIds[0]);
            Assert.AreEqual(100, state.player.xp); // xpFirstCityCapture
            Assert.AreEqual(2, state.player.level);
            WorldEvent evt = FindEvent(state, WorldEventTypes.CityCaptured);
            Assert.IsNotNull(evt);
            Assert.AreEqual(8L, evt.tick);
            Assert.AreEqual(Slice.Ashford, evt.cityId);
            Assert.AreEqual(OwnerIds.Player, evt.actorId);
            Assert.AreEqual("Ashford is yours.", evt.summary);
            Assert.AreEqual(RunOutcomes.InProgress, state.player.runOutcome);

            // Counted once: another tick adds no xp, no duplicate id, no second event.
            WorldSimulator.Tick(state, _cfg, 9, _catalog);
            Assert.AreEqual(1, state.player.capturedCityIds.Count);
            Assert.AreEqual(100, state.player.xp);
            int capturedEvents = 0;
            for (int i = 0; i < state.log.Count; i++)
            {
                if (state.log[i] != null && state.log[i].type == WorldEventTypes.CityCaptured) capturedEvents++;
            }
            Assert.AreEqual(1, capturedEvents);
            Assert.AreEqual(OwnerIds.Player, ashford.ownerFactionId);
        }

        [Test]
        public void Capture_RequiresHqAnd60Percent()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            CityState ashford = state.FindCity(Slice.Ashford);
            for (int i = 0; i < ashford.businesses.Count; i++)
            {
                if (ashford.businesses[i].siteId != Slice.HqAshford) ashford.businesses[i].owner = OwnerIds.Player; // 2 of 3, no HQ
            }

            WorldSimulator.Tick(state, _cfg, 8, _catalog);

            Assert.AreEqual(Slice.FactionReds, ashford.ownerFactionId);
            Assert.AreEqual(0, state.player.capturedCityIds.Count);
            Assert.AreEqual(0, state.player.xp);
            Assert.IsNull(FindEvent(state, WorldEventTypes.CityCaptured));
        }

        [Test]
        public void Capture_ViaGameManager_BuyingSites_RecordsCityOnceWithEventAndXp()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                rec.WorldEventCount = 0;
                rec.WorldEvents.Clear();

                Assert.IsTrue(gm.TryBuyBusiness(Slice.HqAshford, 0).success);
                Assert.AreEqual(Slice.FactionReds, gm.GetCity(Slice.Ashford).ownerFactionId); // HQ alone (1 of 3) is not enough
                Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
                Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.Ashford).ownerFactionId); // HQ + 2 of 3 (66%) -> captured
                Assert.IsTrue(gm.TryBuyBusiness(Slice.DinerAshford, 0).success);

                Assert.AreEqual(1, gm.State.player.capturedCityIds.Count);
                Assert.AreEqual(Slice.Ashford, gm.State.player.capturedCityIds[0]);
                Assert.AreEqual(160, gm.State.player.xp); // 3 * 20 takeover + 100 first capture
                Assert.IsTrue(rec.WorldEvents.Exists(e => e.type == WorldEventTypes.CityCaptured && e.summary == "Ashford is yours." && e.cityId == Slice.Ashford));
                Assert.AreEqual(RunOutcomes.InProgress, gm.RunOutcome);
            }
        }

        // ------------------------------------------------------------------ city loss (HQ falls)

        [Test]
        public void CityLost_HqIntegrityZero_FlipsBackToResidentRival_ThenLost()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.rivalExpansionBaseChancePerMille = 0; // isolate the finalisation from rival rolls
            WorldState state = PlayerOwnsAshfordState(cfg);
            CityState ashford = state.FindCity(Slice.Ashford);
            BusinessState hq = state.FindBusiness(Slice.HqAshford, out _);
            hq.integrity = 0;   // HQ reduced to zero integrity, not yet flipped
            hq.stockpile = 77;  // uncollected dollars at the HQ

            WorldSimulator.Tick(state, cfg, 8, _catalog);

            Assert.AreEqual(Slice.FactionReds, ashford.ownerFactionId); // flips back to the resident rival (reds)
            Assert.AreEqual(Slice.FactionReds, hq.owner);
            Assert.AreEqual(100, hq.integrity); // restored to the site's integrityMax
            Assert.AreEqual(0, hq.stockpile);
            Assert.IsTrue(state.player.capturedCityIds.Contains(Slice.Ashford)); // capture history kept
            Assert.AreEqual(0, TributeRules.OwnedCityCount(state));
            Assert.AreEqual(RunOutcomes.Lost, state.player.runOutcome);
            Assert.AreEqual(RunStateRules.LossReasonLastCity, state.player.runOutcomeReason);

            WorldEvent lost = FindEvent(state, WorldEventTypes.CityLost);
            Assert.IsNotNull(lost);
            Assert.AreEqual(8L, lost.tick);
            Assert.AreEqual(Slice.Ashford, lost.cityId);
            Assert.AreEqual(Slice.FactionReds, lost.actorId);
            Assert.AreEqual(Slice.Ashford, lost.targetId);
            Assert.AreEqual("Ashford has fallen to The Reds.", lost.summary);
        }

        [Test]
        public void CityLost_ByRaid_OnHq_FlipsCityAndEndsRun()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.rivalExpansionBaseChancePerMille = 1000;
            cfg.rivalStatReference = 1; // rival roll always fires
            WorldState state = GameManager.CreateNewState(cfg, _catalog);
            CityState ashford = state.FindCity(Slice.Ashford);
            ashford.ownerFactionId = OwnerIds.Player; // player holds the city...
            for (int i = 0; i < ashford.businesses.Count; i++) ashford.businesses[i].owner = Slice.FactionReds;
            BusinessState hq = state.FindBusiness(Slice.HqAshford, out _);
            hq.owner = OwnerIds.Player; // ...through the HQ only
            hq.integrity = 10;          // one raid (10..25 damage) takes it to <= 0
            state.player.capturedCityIds.Add(Slice.Ashford);

            WorldSimulator.Tick(state, cfg, 8, _catalog);

            // FactionAISim: the HQ is the only site not owned by the Reds -> raided to 0 -> site flipped.
            Assert.AreEqual(Slice.FactionReds, hq.owner);
            Assert.IsTrue(state.log.Exists(e => e != null && e.type == WorldEventTypes.SiteFlipped && e.tick == 8 && e.targetId == Slice.HqAshford));
            // End-of-tick finalisation: the city follows its HQ, the loss is logged and the run ends.
            Assert.AreEqual(Slice.FactionReds, ashford.ownerFactionId);
            WorldEvent lost = FindEvent(state, WorldEventTypes.CityLost);
            Assert.IsNotNull(lost);
            Assert.AreEqual(8L, lost.tick);
            Assert.IsTrue(lost.summary.Contains("Ashford has fallen"), lost.summary);
            Assert.AreEqual(RunOutcomes.Lost, state.player.runOutcome);
            Assert.AreEqual(RunStateRules.LossReasonLastCity, state.player.runOutcomeReason);
            Assert.IsTrue(state.player.capturedCityIds.Contains(Slice.Ashford));
        }

        [Test]
        public void CityLost_ViaRefreshCityControl_AfterCapture_RaisesRunEnded()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                Assert.IsTrue(gm.TryBuyBusiness(Slice.HqAshford, 0).success);
                Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
                Assert.IsTrue(gm.TryBuyBusiness(Slice.DinerAshford, 0).success);
                Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.Ashford).ownerFactionId);
                Assert.AreEqual(160, gm.State.player.xp);
                Assert.AreEqual(1, gm.State.player.capturedCityIds.Count);
                Assert.IsFalse(gm.IsRunOver);
                Assert.IsTrue(gm.State.log.Exists(e => e != null && e.type == WorldEventTypes.CityCaptured && e.summary == "Ashford is yours."));

                // Rival pressure takes the HQ back (owner field moves to the Reds), then the city is re-evaluated.
                gm.State.FindBusiness(Slice.HqAshford, out _).owner = Slice.FactionReds;
                rec.WorldEventCount = 0;
                rec.WorldEvents.Clear();
                rec.RunEndedCount = 0;

                CoreResult r = gm.RefreshCityControl(Slice.Ashford);

                Assert.IsTrue(r.success, r.error);
                Assert.AreEqual(Slice.FactionReds, gm.GetCity(Slice.Ashford).ownerFactionId);
                Assert.IsTrue(gm.State.player.capturedCityIds.Contains(Slice.Ashford));
                Assert.AreEqual(RunOutcomes.Lost, gm.RunOutcome);
                Assert.AreEqual(RunStateRules.LossReasonLastCity, gm.RunOutcomeReason);
                Assert.IsTrue(gm.IsRunOver);
                Assert.AreEqual(1, rec.RunEndedCount);
                Assert.AreEqual(RunOutcomes.Lost, rec.LastOutcome);
                Assert.IsTrue(rec.WorldEvents.Exists(e => e.type == WorldEventTypes.CityLost));
            }
        }

        [Test]
        public void LosingOneOfTwoCities_DoesNotEndRun()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.rivalExpansionBaseChancePerMille = 0;
            WorldState state = PlayerOwnsAshfordState(cfg);
            // Also own City B (HQ + store = 2 of 2 + HQ).
            CityState cityB = state.FindCity(Slice.CityB);
            cityB.ownerFactionId = OwnerIds.Player;
            for (int i = 0; i < cityB.businesses.Count; i++) cityB.businesses[i].owner = OwnerIds.Player;
            state.player.capturedCityIds.Add(Slice.CityB);

            // Ashford's HQ falls to 0 integrity -> Ashford flips back, City B remains.
            state.FindBusiness(Slice.HqAshford, out _).integrity = 0;
            WorldSimulator.Tick(state, cfg, 8, _catalog);

            Assert.AreEqual(Slice.FactionReds, state.FindCity(Slice.Ashford).ownerFactionId);
            Assert.AreEqual(OwnerIds.Player, cityB.ownerFactionId);
            Assert.AreEqual(1, TributeRules.OwnedCityCount(state));
            Assert.IsNotNull(FindEvent(state, WorldEventTypes.CityLost));
            Assert.AreEqual(RunOutcomes.InProgress, state.player.runOutcome);
            Assert.AreEqual("", state.player.runOutcomeReason);
        }

        [Test]
        public void RivalFlip_LogsCityFlipped_WithoutTouchingPlayerOutcome()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.rivalExpansionBaseChancePerMille = 0;
            WorldState state = GameManager.CreateNewState(cfg, _catalog);
            CityState ashford = state.FindCity(Slice.Ashford);
            // Forces the Blues to hold HQ + 3/3 while the state still says the Reds own the city.
            for (int i = 0; i < ashford.businesses.Count; i++) ashford.businesses[i].owner = Slice.FactionBlues;

            WorldSimulator.Tick(state, cfg, 8, _catalog);

            Assert.AreEqual(Slice.FactionBlues, ashford.ownerFactionId);
            WorldEvent flipped = FindEvent(state, WorldEventTypes.CityFlipped);
            Assert.IsNotNull(flipped);
            Assert.AreEqual(8L, flipped.tick);
            Assert.AreEqual(Slice.FactionBlues, flipped.actorId);
            Assert.AreEqual("Ashford is now controlled by The Blues.", flipped.summary);
            Assert.AreEqual(0, state.player.capturedCityIds.Count);
            Assert.AreEqual(0, state.player.xp);
            Assert.AreEqual(RunOutcomes.InProgress, state.player.runOutcome);
        }

        // ------------------------------------------------------------------ idempotence & load

        [Test]
        public void Outcome_IsTerminal_MarkAndUpdateAreIdempotent()
        {
            WorldState won = GameManager.CreateNewState(_cfg, _catalog);
            Assert.IsTrue(RunStateRules.MarkWon(won, RunStateRules.WinReasonTribute));
            Assert.IsFalse(RunStateRules.MarkWon(won, "again"));
            Assert.IsFalse(RunStateRules.MarkLost(won, RunStateRules.LossReasonLastCity));
            Assert.AreEqual(RunOutcomes.Won, won.player.runOutcome);
            Assert.AreEqual(RunStateRules.WinReasonTribute, won.player.runOutcomeReason);

            WorldState lost = GameManager.CreateNewState(_cfg, _catalog);
            lost.player.strikes = _cfg.strikesBeforeLoss;
            Assert.IsTrue(RunStateRules.EvaluateLoss(lost, _cfg));
            Assert.AreEqual(RunOutcomes.Lost, lost.player.runOutcome);
            Assert.IsFalse(RunStateRules.EvaluateLoss(lost, _cfg));
            Assert.IsFalse(RunStateRules.MarkWon(lost, RunStateRules.WinReasonTribute));
            Assert.AreEqual(RunOutcomes.Lost, lost.player.runOutcome);

            // Update() is a no-op once the run is over: no capture, no outcome change, no new events.
            CityState ashford = lost.FindCity(Slice.Ashford);
            for (int i = 0; i < ashford.businesses.Count; i++) ashford.businesses[i].owner = OwnerIds.Player;
            int logCount = lost.log.Count;
            Assert.IsFalse(RunStateRules.Update(lost, _cfg, _catalog, 24));
            Assert.AreEqual(Slice.FactionReds, ashford.ownerFactionId);
            Assert.AreEqual(0, lost.player.capturedCityIds.Count);
            Assert.AreEqual(logCount, lost.log.Count);
            Assert.AreEqual(RunOutcomes.Lost, lost.player.runOutcome);
        }

        [Test]
        public void LoadGame_OfFinishedRun_RaisesRunEndedOnce()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.AddCleanCash(950);
            gm.AdvanceTicks(159); // -> tick 166: Won
            Assert.AreEqual(RunOutcomes.Won, gm.RunOutcome);
            Assert.IsTrue(gm.SaveNow(), saves.LastError);

            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm2 = new GameManager(_cfg, _catalog, saves);
                SaveLoadResult loaded = gm2.LoadGame();

                Assert.IsTrue(loaded.success, loaded.error);
                Assert.AreEqual(RunOutcomes.Won, gm2.RunOutcome);
                Assert.AreEqual(RunStateRules.WinReasonTribute, gm2.RunOutcomeReason);
                Assert.IsTrue(gm2.IsRunOver);
                Assert.AreEqual(1, rec.RunEndedCount);
                Assert.AreEqual(RunOutcomes.Won, rec.LastOutcome);
                Assert.AreEqual(RunStateRules.WinReasonTribute, rec.LastReason);

                // The world stays savable/tickable after the run ended; the outcome does not flip.
                gm2.AdvanceTick();
                Assert.AreEqual(RunOutcomes.Won, gm2.RunOutcome);
                Assert.IsTrue(gm2.SaveNow(), saves.LastError);
            }
        }
    }
}
