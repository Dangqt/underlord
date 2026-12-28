using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Phase 3 (schemaVersion 13) — The Reading council verbs: GameManager.CanHoldReading and
    /// GameManager.TryChooseEnding(endingId) over the Return track (readyForReading, forced
    /// heads locking Iron Don / Legitimate Tycoon), the four ending ids, the recorded epilogue
    /// and the existing run-ended path. The legacy automatic ending evaluation is unchanged.
    /// </summary>
    [TestFixture]
    public class ReadingTests
    {
        private const string IronDon = RunOutcomes.EndingUntouchable;   // "ending_untouchable"
        private const string Tycoon = RunOutcomes.EndingKingpin;        // "ending_kingpin"
        private const string Ashes = RunOutcomes.EndingFall;            // "ending_fall"
        private const string Ghost = RunOutcomes.EndingGhost;           // "ending_ghost"

        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _cfg.rivalExpansionBaseChancePerMille = 0;
            _cfg.undercoverChancePerMille = 0;
            _cfg.curfewSuspicionPerTick = 0;
            _catalog = Slice.BuildCatalog();
            // Full 8-city corridor ladder: ashford(1), city_b(2) + six more (unlock 3..8).
            for (int i = 3; i <= 8; i++)
            {
                _catalog.cities.Add(new CityData
                {
                    id = "c" + i,
                    displayName = "City " + i,
                    unlockLevel = i,
                    neighbors = new List<string>(),
                    startingFactionId = Slice.FactionReds,
                    businessSites = new List<string>()
                });
            }
            // Three nemeses: defeating them mints the three leverage tokens (okane, beaumont, halloran).
            _catalog.nemeses.Add(new NemesisData { id = "nem_a", displayName = "Alpha", homeCityId = Slice.Ashford });
            _catalog.nemeses.Add(new NemesisData { id = "nem_b", displayName = "Beta", homeCityId = Slice.CityB });
            _catalog.nemeses.Add(new NemesisData { id = "nem_c", displayName = "Gamma", homeCityId = "c5" });
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private GameManager NewGame()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            gm.NewGame();
            return gm;
        }

        private static string LadderCityId(int rank)
        {
            return rank == 0 ? Slice.Ashford : (rank == 1 ? Slice.CityB : "c" + (rank + 1));
        }

        private static void ControlAllCities(GameManager gm)
        {
            for (int rank = 0; rank < 8; rank++) gm.State.FindCity(LadderCityId(rank)).ownerFactionId = OwnerIds.Player;
        }

        private void Refresh(GameManager gm, long tick = 10)
        {
            ReturnTrackRules.Refresh(gm.State, _cfg, _catalog, tick, null);
        }

        /// <summary>8 strips + 3 heads standing on their own threads (Respect 60 + both proofs).</summary>
        private GameManager MakeReady()
        {
            GameManager gm = NewGame();
            ControlAllCities(gm);
            gm.State.player.respect = _cfg.returnHeadRespect;
            gm.State.player.returnTrack.proofs.Add(ReturnTrackRules.ProofBox118);
            gm.State.player.returnTrack.proofs.Add(ReturnTrackRules.ProofExhibit14);
            Refresh(gm);
            Assert.IsTrue(gm.ReturnTrack.readyForReading, "test setup: board ready");
            Assert.AreEqual(3, gm.ReturnTrack.headsStanding, "test setup: all three heads stand");
            Assert.AreEqual(0, gm.ReturnTrack.headsForced);
            return gm;
        }

        /// <summary>8 strips + 3 heads forced with leverage tokens (Respect 0, no proofs).</summary>
        private GameManager MakeReadyForced()
        {
            GameManager gm = NewGame();
            ControlAllCities(gm);
            gm.State.player.respect = 0;
            for (int i = 0; i < gm.State.player.nemeses.Count && i < 3; i++) gm.State.player.nemeses[i].defeated = true;
            Refresh(gm);
            Assert.AreEqual(3, gm.ReturnTrack.leverageTokens.Count, "test setup: 3 leverage tokens");
            Assert.IsTrue(gm.TryForceHead("head_1").success);
            Assert.IsTrue(gm.TryForceHead("head_2").success);
            Assert.IsTrue(gm.TryForceHead("head_3").success);
            Assert.IsTrue(gm.ReturnTrack.readyForReading, "test setup: forced reading ready");
            Assert.IsTrue(gm.ReturnTrack.ruthless);
            return gm;
        }

        private static bool HasLog(GameManager gm, string type, long tick, string targetId)
        {
            for (int i = 0; i < gm.State.log.Count; i++)
            {
                WorldEvent e = gm.State.log[i];
                if (e != null && e.type == type && e.tick == tick && e.targetId == targetId) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ readiness

        [Test]
        public void FreshGame_CannotHoldReading_AndChoosingIsRefusedWithCounts()
        {
            GameManager gm = NewGame();
            Assert.IsFalse(gm.CanHoldReading);
            CoreResult r = gm.TryChooseEnding(Ghost);
            Assert.IsFalse(r.success);
            Assert.AreEqual("the Reading is not ready (0/8 strips, 0/3 heads)", r.error);
            Assert.AreEqual(RunOutcomes.InProgress, gm.RunOutcome);
        }

        [Test]
        public void PartiallyReady_RefusalReportsStripsAndSettledHeads()
        {
            GameManager gm = NewGame();
            gm.State.FindCity(Slice.Ashford).ownerFactionId = OwnerIds.Player;
            gm.State.FindCity(Slice.CityB).ownerFactionId = OwnerIds.Player;
            gm.State.player.respect = _cfg.returnHeadRespect; // head_1 stands (Ashford held + Respect)
            Refresh(gm);
            Assert.IsFalse(gm.CanHoldReading);
            CoreResult r = gm.TryChooseEnding(IronDon);
            Assert.IsFalse(r.success);
            Assert.AreEqual("the Reading is not ready (2/8 strips, 1/3 heads)", r.error);
        }

        [Test]
        public void ReadyBoard_CanHoldReading()
        {
            GameManager gm = MakeReady();
            Assert.IsTrue(gm.CanHoldReading);
        }

        // ------------------------------------------------------------------ validation

        [Test]
        public void UnknownEndingId_IsRefused_EvenWhenReady()
        {
            GameManager gm = MakeReady();
            CoreResult unknown = gm.TryChooseEnding("iron_don");
            Assert.IsFalse(unknown.success);
            Assert.AreEqual("unknown ending: 'iron_don'", unknown.error);
            CoreResult empty = gm.TryChooseEnding("");
            Assert.IsFalse(empty.success);
            Assert.AreEqual("unknown ending: ''", empty.error);
            CoreResult none = gm.TryChooseEnding(null);
            Assert.IsFalse(none.success);
            Assert.AreEqual("unknown ending: ''", none.error);
            Assert.AreEqual(RunOutcomes.InProgress, gm.RunOutcome, "a refused choice changes nothing");
            Assert.AreEqual("", gm.LastEpilogue);
        }

        // ------------------------------------------------------------------ the four endings

        [Test]
        public void ReadyBoard_AllFourEndings_AreApplied_WithEpilogueAndRunEnd()
        {
            string[] endings = { IronDon, Tycoon, Ashes, Ghost };
            for (int i = 0; i < endings.Length; i++)
            {
                GameManager gm = MakeReady();
                gm.State.player.characterId = "mac_tulley";
                string endingId = endings[i];
                int returnTrackEvents = 0;
                Action onTrack = () => returnTrackEvents++;
                int runEnded = 0;
                string endedOutcome = "";
                string endedReason = "";
                Action<string, string> onEnded = (o, why) => { runEnded++; endedOutcome = o; endedReason = why; };
                GameEvents.OnReturnTrackChanged += onTrack;
                GameEvents.OnRunEnded += onEnded;
                try
                {
                    long tick = gm.State.tickIndex;
                    CoreResult r = gm.TryChooseEnding(endingId);

                    Assert.IsTrue(r.success, endingId + ": " + r.error);
                    Assert.AreEqual(endingId, gm.RunOutcome, endingId + " applied");
                    Assert.AreEqual(EndingRules.ReasonFor(endingId), gm.RunOutcomeReason);
                    Assert.IsTrue(gm.IsRunOver);
                    Assert.IsTrue(RunOutcomes.IsEnding(gm.State.player.runOutcome));
                    Assert.IsTrue(HasLog(gm, WorldEventTypes.EndingReached, tick, endingId), "ending_reached logged for " + endingId);

                    string expected = CharacterEpilogues.Epilogue(endingId, "mac_tulley");
                    Assert.IsFalse(string.IsNullOrEmpty(gm.LastEpilogue), "LastEpilogue recorded");
                    Assert.AreEqual(expected, gm.LastEpilogue);
                    Assert.AreEqual(expected, gm.EndingEpilogue);
                    Assert.AreNotEqual(CharacterEpilogues.Generic(endingId), gm.LastEpilogue, "a per-character epilogue, not the generic one");

                    Assert.AreEqual(1, runEnded, "OnRunEnded raised once");
                    Assert.AreEqual(endingId, endedOutcome);
                    Assert.AreEqual(EndingRules.ReasonFor(endingId), endedReason);
                    Assert.IsTrue(returnTrackEvents > 0, "OnReturnTrackChanged raised");
                    Assert.IsFalse(gm.CanHoldReading, "the Reading is over");
                }
                finally
                {
                    GameEvents.OnReturnTrackChanged -= onTrack;
                    GameEvents.OnRunEnded -= onEnded;
                }
            }
        }

        [Test]
        public void LegacyRun_GetsTheGenericEpilogue()
        {
            GameManager gm = MakeReady();
            Assert.AreEqual("", gm.State.player.characterId, "legacy NewGame: no character");
            Assert.IsTrue(gm.TryChooseEnding(Ashes).success);
            Assert.AreEqual(CharacterEpilogues.Generic(Ashes), gm.LastEpilogue);
            Assert.AreEqual(CharacterEpilogues.Generic(Ashes), gm.EndingEpilogue);
        }

        [Test]
        public void SecondChoice_IsRefused_TheRunIsAlreadyOver()
        {
            GameManager gm = MakeReady();
            gm.State.player.characterId = "mac_tulley";
            Assert.IsTrue(gm.TryChooseEnding(Ghost).success);
            CoreResult again = gm.TryChooseEnding(IronDon);
            Assert.IsFalse(again.success);
            Assert.AreEqual("the run is already over", again.error);
            Assert.AreEqual(Ghost, gm.RunOutcome, "the first ending sticks");
            Assert.AreEqual(CharacterEpilogues.Epilogue(Ghost, "mac_tulley"), gm.LastEpilogue);
        }

        [Test]
        public void LostRun_CannotHoldReading_AndChoosingIsRefused()
        {
            GameManager gm = MakeReady();
            gm.State.player.runOutcome = RunOutcomes.Lost;
            Assert.IsFalse(gm.CanHoldReading);
            CoreResult r = gm.TryChooseEnding(Ashes);
            Assert.IsFalse(r.success);
            Assert.AreEqual("the run is already over", r.error);
        }

        [Test]
        public void SliceWonRun_IsNotClosed_SoTheReadingCanStillBeHeld()
        {
            GameManager gm = MakeReady();
            gm.State.player.runOutcome = RunOutcomes.Won;
            gm.State.player.runOutcomeReason = RunStateRules.WinReasonTribute;
            Assert.IsTrue(RunOutcomes.IsOver(RunOutcomes.Won), "Won is terminal for the slice");
            Assert.IsFalse(RunOutcomes.IsLadderClosed(RunOutcomes.Won), "…but the ladder stays open (EndingRules)");
            Assert.IsTrue(gm.CanHoldReading, "the Reading replaces the slice win");

            CoreResult r = gm.TryChooseEnding(Tycoon);
            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(Tycoon, gm.RunOutcome);
            Assert.IsTrue(gm.IsRunOver);
        }

        // ------------------------------------------------------------------ forced heads / locked endings

        [Test]
        public void ForcedHead_LocksIronDonAndLegitimateTycoon_NamingTheHouse()
        {
            // One forced head (O'Kane): heads 2 and 3 stand on their proofs, head 1 is forced with a token.
            GameManager gm = NewGame();
            ControlAllCities(gm);
            gm.State.player.respect = 0; // head_1's witness (Respect) is unmet
            gm.State.player.returnTrack.proofs.Add(ReturnTrackRules.ProofBox118);
            gm.State.player.returnTrack.proofs.Add(ReturnTrackRules.ProofExhibit14);
            gm.State.player.nemeses[0].defeated = true; // one token: okane
            Refresh(gm);
            Assert.AreEqual(2, gm.ReturnTrack.headsStanding, "test setup: heads 2 and 3 stand");
            Assert.IsTrue(gm.TryForceHead("head_1").success);
            Assert.IsTrue(gm.CanHoldReading, "a forced reading is still a reading");
            Assert.IsTrue(gm.ReturnTrack.ruthless);
            string expected = "the O'Kane head holds out \u2014 that ending is locked";

            CoreResult ironDon = gm.TryChooseEnding(IronDon);
            Assert.IsFalse(ironDon.success);
            Assert.AreEqual(expected, ironDon.error);
            CoreResult tycoon = gm.TryChooseEnding(Tycoon);
            Assert.IsFalse(tycoon.success);
            Assert.AreEqual(expected, tycoon.error);
            Assert.AreEqual(RunOutcomes.InProgress, gm.RunOutcome, "locked refusals change nothing");

            CoreResult ashes = gm.TryChooseEnding(Ashes);
            Assert.IsTrue(ashes.success, "King of Ashes stays open: " + ashes.error);
            Assert.AreEqual(Ashes, gm.RunOutcome);
            Assert.AreEqual(CharacterEpilogues.Generic(Ashes), gm.LastEpilogue);

            GameManager gm2 = NewGame();
            ControlAllCities(gm2);
            gm2.State.player.respect = 0;
            gm2.State.player.returnTrack.proofs.Add(ReturnTrackRules.ProofBox118);
            gm2.State.player.returnTrack.proofs.Add(ReturnTrackRules.ProofExhibit14);
            gm2.State.player.nemeses[0].defeated = true;
            Refresh(gm2);
            Assert.IsTrue(gm2.TryForceHead("head_1").success);
            CoreResult ghost = gm2.TryChooseEnding(Ghost);
            Assert.IsTrue(ghost.success, "The Ghost stays open: " + ghost.error);
            Assert.AreEqual(Ghost, gm2.RunOutcome);
        }

        [Test]
        public void AllThreeHeadsForced_RefusalNamesAllThree_AndOnlyRuthlessEndingsRemain()
        {
            GameManager gm = MakeReadyForced(); // head_1, head_2, head_3 forced with tokens
            string expected = "the O'Kane, Beaumont and Halloran heads hold out \u2014 that ending is locked";
            CoreResult ironDon = gm.TryChooseEnding(IronDon);
            Assert.IsFalse(ironDon.success);
            Assert.AreEqual(expected, ironDon.error);
            CoreResult tycoon = gm.TryChooseEnding(Tycoon);
            Assert.IsFalse(tycoon.success);
            Assert.AreEqual(expected, tycoon.error);
            CoreResult ashes = gm.TryChooseEnding(Ashes);
            Assert.IsTrue(ashes.success, "King of Ashes stays open: " + ashes.error);
            Assert.AreEqual(Ashes, gm.RunOutcome);
        }

        [Test]
        public void SeveralForcedHeads_AreAllNamedInTheRefusal()
        {
            GameManager gm = NewGame();
            ControlAllCities(gm);
            gm.State.player.respect = 0;
            for (int i = 0; i < 3; i++) gm.State.player.nemeses[i].defeated = true;
            Refresh(gm);
            Assert.IsTrue(gm.TryForceHead("head_1").success);
            Assert.IsTrue(gm.TryForceHead("head_2").success);
            // 8 strips + heads 1,2 forced + head 3 seated -> not ready yet
            CoreResult notReady = gm.TryChooseEnding(IronDon);
            Assert.IsFalse(notReady.success);
            Assert.AreEqual("the Reading is not ready (8/8 strips, 2/3 heads)", notReady.error);

            Assert.IsTrue(gm.TryForceHead("head_3").success);
            CoreResult allForced = gm.TryChooseEnding(IronDon);
            Assert.IsFalse(allForced.success);
            Assert.AreEqual("the O'Kane, Beaumont and Halloran heads hold out \u2014 that ending is locked", allForced.error);

            CoreResult tycoon = gm.TryChooseEnding(Tycoon);
            Assert.IsFalse(tycoon.success);
            Assert.AreEqual(allForced.error, tycoon.error);
        }

        [Test]
        public void TwoForcedHeads_RefusalUsesAnd()
        {
            GameManager gm = NewGame();
            ControlAllCities(gm);
            gm.State.player.respect = 0;
            gm.State.player.returnTrack.proofs.Add(ReturnTrackRules.ProofExhibit14); // head_3 stands on Exhibit 14
            for (int i = 0; i < 2; i++) gm.State.player.nemeses[i].defeated = true; // 2 tokens: okane, beaumont
            Refresh(gm);
            Assert.IsTrue(gm.ReturnTrack.heads[2].witnessed, "test setup: head_3 stands on Exhibit 14");
            Assert.AreEqual(2, gm.ReturnTrack.leverageTokens.Count);
            Assert.IsTrue(gm.TryForceHead("head_1").success);
            Assert.IsTrue(gm.TryForceHead("head_2").success);
            Assert.IsTrue(gm.CanHoldReading, "8 strips + 2 forced heads + 1 standing head = ready");
            CoreResult r = gm.TryChooseEnding(IronDon);
            Assert.IsFalse(r.success);
            Assert.AreEqual("the O'Kane and Beaumont heads hold out \u2014 that ending is locked", r.error);
            CoreResult ghost = gm.TryChooseEnding(Ghost);
            Assert.IsTrue(ghost.success, "The Ghost stays open with two forced heads: " + ghost.error);
            Assert.AreEqual(Ghost, gm.RunOutcome);
        }

        [Test]
        public void ReadyBoardWithStandingHeads_AllowsAllFourEndings()
        {
            string[] endings = { IronDon, Tycoon, Ashes, Ghost };
            for (int i = 0; i < endings.Length; i++)
            {
                GameManager gm = MakeReady();
                CoreResult r = gm.TryChooseEnding(endings[i]);
                Assert.IsTrue(r.success, endings[i] + " must be allowed with all heads standing: " + r.error);
                Assert.AreEqual(endings[i], gm.RunOutcome);
            }
        }

        // ------------------------------------------------------------------ event bus / legacy path

        [Test]
        public void ChoosingAnEnding_RaisesTheEndingWorldEvent_OnEnded_AndTrackChanged()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = MakeReady();
                gm.State.player.characterId = "wren_halloran";
                int trackChanges = 0;
                Action onTrack = () => trackChanges++;
                GameEvents.OnReturnTrackChanged += onTrack;
                try
                {
                    rec.RunEndedCount = 0;
                    rec.WorldEvents.Clear();
                    long tick = gm.State.tickIndex;
                    Assert.IsTrue(gm.TryChooseEnding(IronDon).success);

                    Assert.AreEqual(1, rec.RunEndedCount);
                    Assert.AreEqual(IronDon, rec.LastOutcome);
                    Assert.AreEqual(EndingRules.ReasonFor(IronDon), rec.LastReason);
                    Assert.IsTrue(rec.WorldEvents.Exists(e => e != null && e.type == WorldEventTypes.EndingReached && e.tick == tick && e.targetId == IronDon));
                    Assert.IsTrue(trackChanges > 0);
                    WorldEvent logged = null;
                    for (int i = gm.State.log.Count - 1; i >= 0; i--)
                    {
                        if (gm.State.log[i] != null && gm.State.log[i].type == WorldEventTypes.EndingReached) { logged = gm.State.log[i]; break; }
                    }
                    Assert.IsNotNull(logged);
                    Assert.AreEqual("ending", logged.actorId);
                    Assert.AreEqual(IronDon, logged.targetId);
                    Assert.IsTrue(logged.summary.Contains("Ending reached:"), logged.summary);
                    Assert.IsTrue(logged.summary.Contains(Endings.LabelFor(IronDon)), logged.summary);
                }
                finally
                {
                    GameEvents.OnReturnTrackChanged -= onTrack;
                }
            }
        }

        [Test]
        public void LegacyAutomaticEndingPath_IsUnchanged()
        {
            GameManager gm = MakeReady(); // board ready, but the council is not called
            Assert.AreEqual(RunOutcomes.InProgress, gm.RunOutcome);
            Assert.AreEqual(IronDon, EndingRules.OutcomeFor(gm.State, _cfg, _catalog),
                "the legacy auto ending still triggers when every city is controlled and the case is clean");
            Assert.AreEqual(IronDon, EndingRules.Evaluate(gm.State, _cfg, _catalog, 11));
            Assert.AreEqual(IronDon, gm.RunOutcome);

            GameManager gm2 = MakeReady();
            Assert.IsTrue(gm2.TryChooseEnding(Ashes).success);
            Assert.AreEqual("", EndingRules.Evaluate(gm2.State, _cfg, _catalog, 12), "a chosen ending is terminal for the legacy evaluation");
            Assert.AreEqual(Ashes, gm2.RunOutcome);
        }
    }
}
