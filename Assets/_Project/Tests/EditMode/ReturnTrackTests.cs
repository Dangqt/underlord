using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Phase 3 (schemaVersion 13) — the Return track behind the Charter &amp; Evidence Board:
    /// 8 Charter strips (charter_1..charter_8), 3 counter-con proofs, 3 Heads, leverage tokens,
    /// the real gameplay triggers, TryForceHead, ReadyForReading and the ruthless ending lock.
    /// </summary>
    [TestFixture]
    public class ReturnTrackTests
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

        private static string LadderCityId(int rank)
        {
            return rank == 0 ? Slice.Ashford : (rank == 1 ? Slice.CityB : "c" + (rank + 1));
        }

        private static WorldEvent FindLogEvent(GameManager gm, string type, long tick)
        {
            for (int i = 0; i < gm.State.log.Count; i++)
            {
                WorldEvent e = gm.State.log[i];
                if (e != null && e.type == type && e.tick == tick) return e;
            }
            return null;
        }

        private static int CountLog(GameManager gm, string type)
        {
            int n = 0;
            for (int i = 0; i < gm.State.log.Count; i++) if (gm.State.log[i] != null && gm.State.log[i].type == type) n++;
            return n;
        }

        private void Refresh(GameManager gm, long tick = 8, List<WorldEvent> events = null)
        {
            ReturnTrackRules.Refresh(gm.State, gm.Config, _catalog, tick, events);
        }

        private void Control(GameManager gm, int rank)
        {
            gm.State.FindCity(LadderCityId(rank)).ownerFactionId = OwnerIds.Player;
        }

        // ------------------------------------------------------------------ clean board

        [Test]
        public void Board_StartsEmpty_With8Strips_3Proofs_3Heads()
        {
            GameManager gm = NewGame();
            ReturnTrackView v = gm.ReturnTrack;
            Assert.AreEqual(8, v.strips.Count);
            Assert.AreEqual(8, v.fragmentsTotal);
            Assert.AreEqual(0, v.fragmentsOwned);
            for (int i = 0; i < 8; i++)
            {
                Assert.AreEqual("charter_" + (i + 1), v.strips[i].id);
                Assert.AreEqual(i + 1, v.strips[i].order);
                Assert.IsFalse(v.strips[i].owned);
            }
            Assert.AreEqual("Ashford \u2014 the first still", v.strips[0].label);
            Assert.AreEqual("City B \u2014 the first dollar", v.strips[1].label);
            Assert.AreEqual("City 7 \u2014 the seal", v.strips[6].label);
            Assert.AreEqual("City 8 \u2014 the chair", v.strips[7].label);
            Assert.AreEqual(Slice.Ashford, v.strips[0].cityId);
            Assert.AreEqual("c8", v.strips[7].cityId);

            Assert.AreEqual(3, v.proofs.Count);
            Assert.AreEqual("proof_box_118", v.proofs[0].id);
            Assert.AreEqual("proof_exhibit_14", v.proofs[1].id);
            Assert.AreEqual("proof_yvette_tape", v.proofs[2].id);
            Assert.AreEqual(0, v.proofsHeld);
            Assert.AreEqual("Box 118 \u2014 cage slips signed R.M.", v.proofs[0].label);

            Assert.AreEqual(3, v.heads.Count);
            Assert.AreEqual("head_1", v.heads[0].id);
            Assert.AreEqual("okane", v.heads[0].houseId);
            Assert.AreEqual("Siobhan O'Kane", v.heads[0].name);
            Assert.AreEqual("the Mother of the Corridor", v.heads[0].title);
            Assert.AreEqual("C\u00e9leste Beaumont \u2014 the Queen of the Strip", v.heads[1].label);
            Assert.AreEqual("head_3", v.heads[2].id);
            Assert.AreEqual("halloran", v.heads[2].houseId);
            for (int i = 0; i < 3; i++)
            {
                Assert.IsFalse(v.heads[i].witnessed);
                Assert.IsFalse(v.heads[i].forced);
                Assert.AreEqual(ReturnHeadStates.Seated, v.heads[i].state);
                Assert.IsFalse(v.heads[i].leverageAvailable);
            }
            Assert.IsFalse(v.ruthless);
            Assert.IsFalse(v.readyForReading);
            Assert.AreEqual(0, v.headsStanding);
            Assert.AreEqual(0, v.headsForced);
        }

        // ------------------------------------------------------------------ strips

        [Test]
        public void Strip_IsFound_WhenThePlayerControlsTheCity()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewGame();
                int changes = 0;
                Action handler = () => changes++;
                GameEvents.OnReturnTrackChanged += handler;
                try
                {
                    Control(gm, 3); // rank 3 = c4 -> charter_4 ("the word")
                    Refresh(gm, 20);

                    ReturnTrackView v = gm.ReturnTrack;
                    Assert.AreEqual(1, v.fragmentsOwned);
                    Assert.AreEqual("charter_4", v.strips[3].id);
                    Assert.IsTrue(v.strips[3].owned);
                    Assert.AreEqual("City 4 \u2014 the word", v.strips[3].label);
                    Assert.AreEqual(1, CountLog(gm, WorldEventTypes.CharterFragmentFound));
                    Assert.IsTrue(FindLogEvent(gm, WorldEventTypes.CharterFragmentFound, 20) != null, "the event is logged at the refresh tick");
                    Assert.IsTrue(v.strips[0].owned == false);
                    Assert.IsFalse(v.readyForReading, "1 of 8 strips is not the reading");
                }
                finally
                {
                    GameEvents.OnReturnTrackChanged -= handler;
                }
                Assert.AreEqual(0, changes, "direct Rule refresh does not raise the bus event (GameManager does)");
            }
        }

        [Test]
        public void Strip_FoundOnce_NoDuplicateEventsOnLaterRefreshes()
        {
            GameManager gm = NewGame();
            Control(gm, 0);
            List<WorldEvent> events = new List<WorldEvent>();
            Assert.IsTrue(ReturnTrackRules.Refresh(gm.State, _cfg, _catalog, 10, events), "first refresh finds the strip");
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(WorldEventTypes.CharterFragmentFound, events[0].type);
            events.Clear();
            Assert.IsFalse(ReturnTrackRules.Refresh(gm.State, _cfg, _catalog, 11, events), "second refresh changes nothing");
            Assert.AreEqual(0, events.Count);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.CharterFragmentFound));
            Assert.AreEqual("charter_1", gm.State.player.returnTrack.fragments[0]);
        }

        [Test]
        public void CapturingACity_ThroughGameManager_FindsTheStrip_AndRaisesTheEvent()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewGame();
                int changes = 0;
                Action handler = () => changes++;
                GameEvents.OnReturnTrackChanged += handler;
                try
                {
                    Assert.IsTrue(gm.TryBuyBusiness(Slice.HqAshford, 0).success);
                    Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
                    Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.Ashford).ownerFactionId, "Ashford captured");
                    ReturnTrackView v = gm.ReturnTrack;
                    Assert.AreEqual(1, v.fragmentsOwned);
                    Assert.IsTrue(v.strips[0].owned, "charter_1 found on capture");
                    Assert.AreEqual(1, CountLog(gm, WorldEventTypes.CharterFragmentFound));
                    Assert.IsTrue(rec.WorldEvents.Exists(e => e != null && e.type == WorldEventTypes.CharterFragmentFound));
                    Assert.IsTrue(changes > 0, "OnReturnTrackChanged raised");
                }
                finally
                {
                    GameEvents.OnReturnTrackChanged -= handler;
                }
            }
        }

        // ------------------------------------------------------------------ proofs

        [Test]
        public void Proof_Box118_IsFound_WhenAShellIsFormed()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.startingCleanCash = 800;
            GameManager gm = NewGame(cfg);
            Assert.IsFalse(gm.ReturnTrack.proofs[0].held);
            Assert.IsTrue(gm.TryFormShell(Slice.Ashford, ShellTiers.CornerStore).success);
            ReturnTrackView v = gm.ReturnTrack;
            Assert.IsTrue(v.proofs[0].held, "proof_box_118 held once a shell exists");
            Assert.IsFalse(v.proofs[1].held);
            Assert.AreEqual(1, v.proofsHeld);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.ProofFound));
        }

        [Test]
        public void Proof_Exhibit14_NeedsThreeCaseFileEvidences_AndYvetteTape_NeedsFiveStorylets()
        {
            GameManager gm = NewGame();
            CaseFileRules.AddEvidence(gm.State, _cfg, "ev_01", 8);
            CaseFileRules.AddEvidence(gm.State, _cfg, "ev_02", 8);
            Refresh(gm);
            Assert.IsFalse(gm.ReturnTrack.proofs[1].held, "2 of 3 evidences is not enough");
            CaseFileRules.AddEvidence(gm.State, _cfg, "ev_03", 9);
            List<WorldEvent> events = new List<WorldEvent>();
            Assert.IsTrue(ReturnTrackRules.Refresh(gm.State, _cfg, _catalog, 9, events));
            Assert.IsTrue(gm.ReturnTrack.proofs[1].held, "3 evidences -> proof_exhibit_14");
            Assert.AreEqual(WorldEventTypes.ProofFound, events[0].type);

            for (int i = 0; i < 4; i++) gm.State.player.storyletHistory.Add(new StoryletRecord { storyletId = "s" + i, lastFiredTick = i });
            Refresh(gm);
            Assert.IsFalse(gm.ReturnTrack.proofs[2].held, "4 storylets is not enough");
            gm.State.player.storyletHistory.Add(new StoryletRecord { storyletId = "s4", lastFiredTick = 5 });
            Refresh(gm);
            Assert.IsTrue(gm.ReturnTrack.proofs[2].held, "5 storylets -> proof_yvette_tape");
            Assert.AreEqual(2, gm.ReturnTrack.proofsHeld, "exhibit_14 + yvette_tape; Box 118 still needs a shell");
            Assert.IsFalse(gm.ReturnTrack.proofs[0].held, "no shell -> no Box 118");
        }

        [Test]
        public void ProofThresholds_ReadTheConfigTunables()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.returnProofEvidenceCount = 1;
            cfg.returnProofStoryletCount = 1;
            GameManager gm = NewGame(cfg);
            CaseFileRules.AddEvidence(gm.State, cfg, "ev_01", 8);
            gm.State.player.storyletHistory.Add(new StoryletRecord { storyletId = "s0", lastFiredTick = 7 });
            Refresh(gm);
            Assert.IsTrue(gm.ReturnTrack.proofs[1].held, "returnProofEvidenceCount 1");
            Assert.IsTrue(gm.ReturnTrack.proofs[2].held, "returnProofStoryletCount 1");
        }

        // ------------------------------------------------------------------ heads

        [Test]
        public void Head1_Stands_WhenAshfordIsHeld_AndRespectMeetsTheTunable()
        {
            GameManager gm = NewGame();
            Control(gm, 0);
            gm.State.player.respect = _cfg.returnHeadRespect - 1;
            Refresh(gm);
            ReturnTrackView v = gm.ReturnTrack;
            Assert.IsFalse(v.heads[0].witnessed);
            Assert.AreEqual(ReturnHeadStates.Hostile, v.heads[0].state, "city held but the witness condition is unmet");
            Assert.AreEqual(ReturnHeadStates.Seated, v.heads[1].state);

            gm.State.player.respect = _cfg.returnHeadRespect;
            List<WorldEvent> events = new List<WorldEvent>();
            Assert.IsTrue(ReturnTrackRules.Refresh(gm.State, _cfg, _catalog, 9, events));
            v = gm.ReturnTrack;
            Assert.IsTrue(v.heads[0].witnessed);
            Assert.AreEqual(ReturnHeadStates.Standing, v.heads[0].state);
            Assert.AreEqual(1, v.headsStanding);
            Assert.AreEqual(WorldEventTypes.HeadSecured, events[0].type);
            Assert.IsTrue(events[0].summary.Contains("Siobhan O'Kane"), events[0].summary);
            Assert.IsFalse(v.heads[1].witnessed);
            Assert.IsFalse(v.heads[2].witnessed);
        }

        [Test]
        public void Head2_NeedsBox118_AndHead3_NeedsExhibit14_WithTheirCitiesHeld()
        {
            GameManager gm = NewGame();
            Control(gm, 1); // city_b (Beaumont)
            Control(gm, 4); // c5 (Halloran)
            Refresh(gm);
            Assert.IsFalse(gm.ReturnTrack.heads[1].witnessed, "Beaumont head needs proof_box_118");
            Assert.IsFalse(gm.ReturnTrack.heads[2].witnessed, "Halloran head needs proof_exhibit_14");
            Assert.AreEqual(ReturnHeadStates.Hostile, gm.ReturnTrack.heads[1].state);
            Assert.AreEqual(ReturnHeadStates.Hostile, gm.ReturnTrack.heads[2].state);

            gm.State.player.returnTrack.proofs.Add(ReturnTrackRules.ProofBox118);
            Refresh(gm);
            Assert.IsTrue(gm.ReturnTrack.heads[1].witnessed);
            Assert.AreEqual(ReturnHeadStates.Standing, gm.ReturnTrack.heads[1].state);
            Assert.IsFalse(gm.ReturnTrack.heads[2].witnessed);

            gm.State.player.returnTrack.proofs.Add(ReturnTrackRules.ProofExhibit14);
            Refresh(gm);
            Assert.IsTrue(gm.ReturnTrack.heads[2].witnessed);
            Assert.AreEqual(2, gm.ReturnTrack.headsStanding);
            Assert.AreEqual(2, CountLog(gm, WorldEventTypes.HeadSecured));
        }

        [Test]
        public void Head1_RespectThreshold_IsATunable()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.returnHeadRespect = 10; // starting respect is 10
            GameManager gm = NewGame(cfg);
            Control(gm, 0);
            Refresh(gm);
            Assert.IsTrue(gm.ReturnTrack.heads[0].witnessed);
        }

        // ------------------------------------------------------------------ leverage tokens / forcing

        [Test]
        public void LeverageTokens_AreMintedOnePerDefeatedNemesis_InHouseOrder()
        {
            _catalog.nemeses.Add(new NemesisData { id = "nem_a", displayName = "Alpha", homeCityId = Slice.Ashford });
            _catalog.nemeses.Add(new NemesisData { id = "nem_b", displayName = "Beta", homeCityId = Slice.CityB });
            _catalog.nemeses.Add(new NemesisData { id = "nem_c", displayName = "Gamma", homeCityId = "c5" });
            _catalog.nemeses.Add(new NemesisData { id = "nem_d", displayName = "Delta", homeCityId = "c6" });
            GameManager gm = NewGame();
            Assert.AreEqual(0, gm.ReturnTrack.leverageTokens.Count);
            gm.State.player.nemeses[0].defeated = true;
            Refresh(gm);
            Assert.AreEqual(1, gm.ReturnTrack.leverageTokens.Count);
            Assert.AreEqual("okane", gm.ReturnTrack.leverageTokens[0]);
            gm.State.player.nemeses[1].defeated = true;
            gm.State.player.nemeses[2].defeated = true;
            gm.State.player.nemeses[3].defeated = true; // a 4th nemesis mints nothing more (one token per house)
            Refresh(gm);
            Assert.AreEqual(3, gm.ReturnTrack.leverageTokens.Count);
            Assert.AreEqual("beaumont", gm.ReturnTrack.leverageTokens[1]);
            Assert.AreEqual("halloran", gm.ReturnTrack.leverageTokens[2]);
            Assert.AreEqual(3, gm.State.player.returnTrack.leverageMinted);
            Assert.IsTrue(gm.ReturnTrack.heads[0].leverageAvailable, "a token on the O'Kane house makes head_1 forceable");
            Assert.IsTrue(gm.ReturnTrack.heads[1].leverageAvailable, "…and one on Beaumont makes head_2 forceable");
            Assert.IsTrue(gm.ReturnTrack.heads[2].leverageAvailable, "…and one on Halloran makes head_3 forceable");
        }

        [Test]
        public void TryForceHead_SpendsTheToken_ForcesTheHead_AndLocksTheCleanEndings()
        {
            _catalog.nemeses.Add(new NemesisData { id = "nem_a", displayName = "Alpha", homeCityId = Slice.Ashford });
            _catalog.nemeses.Add(new NemesisData { id = "nem_b", displayName = "Beta", homeCityId = Slice.CityB });
            _catalog.nemeses.Add(new NemesisData { id = "nem_c", displayName = "Gamma", homeCityId = "c5" });
            GameManager gm = NewGame();
            gm.State.player.nemeses[0].defeated = true;
            Refresh(gm);
            Assert.AreEqual(1, gm.ReturnTrack.leverageTokens.Count);

            CoreResult r = gm.TryForceHead("head_1");
            Assert.IsTrue(r.success, r.error);
            ReturnTrackView v = gm.ReturnTrack;
            Assert.IsTrue(v.heads[0].forced);
            Assert.IsFalse(v.heads[0].witnessed);
            Assert.AreEqual(ReturnHeadStates.Leverage, v.heads[0].state);
            Assert.AreEqual(0, v.leverageTokens.Count, "the token is spent");
            Assert.AreEqual(1, v.headsForced);
            Assert.IsTrue(v.ruthless);

            Assert.IsTrue(ReturnTrackRules.IsEndingLockedByReading(gm.State, RunOutcomes.EndingUntouchable), "Iron Don locked");
            Assert.IsTrue(ReturnTrackRules.IsEndingLockedByReading(gm.State, RunOutcomes.EndingKingpin), "Legitimate Tycoon locked");
            Assert.IsFalse(ReturnTrackRules.IsEndingLockedByReading(gm.State, RunOutcomes.EndingFall), "King of Ashes stays open");
            Assert.IsFalse(ReturnTrackRules.IsEndingLockedByReading(gm.State, RunOutcomes.EndingGhost), "The Ghost stays open");
        }

        [Test]
        public void TryForceHead_Refusals()
        {
            GameManager gm = NewGame();
            CoreResult unknown = gm.TryForceHead("head_9");
            Assert.IsFalse(unknown.success);
            Assert.AreEqual("unknown head: 'head_9'", unknown.error);

            CoreResult noToken = gm.TryForceHead("head_1");
            Assert.IsFalse(noToken.success);
            Assert.AreEqual("no leverage token for the okane house", noToken.error);

            gm.State.player.returnTrack.leverageTokens.Add("okane");
            Assert.IsTrue(gm.TryForceHead("head_1").success);
            CoreResult again = gm.TryForceHead("head_1");
            Assert.IsFalse(again.success);
            Assert.AreEqual("head already forced", again.error);

            gm.State.player.returnTrack.leverageTokens.Add("beaumont");
            gm.State.player.returnTrack.witnessedHeads.Add("head_2");
            CoreResult stands = gm.TryForceHead("head_2");
            Assert.IsFalse(stands.success);
            Assert.AreEqual("head already stands", stands.error);
            Assert.AreEqual(1, gm.State.player.returnTrack.leverageTokens.Count, "refusals spend nothing");
        }

        [Test]
        public void ReadyForReading_NeedsAll8Strips_AndEveryHeadStandingOrForced()
        {
            _catalog.nemeses.Add(new NemesisData { id = "nem_a", displayName = "Alpha", homeCityId = Slice.Ashford });
            _catalog.nemeses.Add(new NemesisData { id = "nem_b", displayName = "Beta", homeCityId = Slice.CityB });
            _catalog.nemeses.Add(new NemesisData { id = "nem_c", displayName = "Gamma", homeCityId = "c5" });
            GameManager gm = NewGame();
            for (int rank = 0; rank < 8; rank++) Control(gm, rank);
            gm.State.player.respect = _cfg.returnHeadRespect;
            gm.State.player.returnTrack.proofs.Add(ReturnTrackRules.ProofBox118);
            gm.State.player.returnTrack.proofs.Add(ReturnTrackRules.ProofExhibit14);
            Refresh(gm);
            ReturnTrackView v = gm.ReturnTrack;
            Assert.AreEqual(8, v.fragmentsOwned);
            Assert.AreEqual(3, v.headsStanding, "all three heads stand on their own threads");
            Assert.IsTrue(v.readyForReading);
            Assert.IsFalse(v.ruthless);

            // 8 strips, heads not settled -> not ready
            GameManager gm2 = NewGame();
            for (int rank = 0; rank < 8; rank++) Control(gm2, rank);
            Refresh(gm2);
            ReturnTrackView v2 = gm2.ReturnTrack;
            Assert.AreEqual(8, v2.fragmentsOwned);
            Assert.AreEqual(0, v2.headsStanding);
            Assert.IsFalse(v2.readyForReading, "strips alone do not open the reading");

            // 8 strips + all three forced with tokens -> ready, ruthless
            gm2.State.player.nemeses[0].defeated = true;
            gm2.State.player.nemeses[1].defeated = true;
            gm2.State.player.nemeses[2].defeated = true;
            Refresh(gm2);
            Assert.IsTrue(gm2.TryForceHead("head_1").success);
            Assert.IsTrue(gm2.TryForceHead("head_2").success);
            Assert.IsTrue(gm2.TryForceHead("head_3").success);
            ReturnTrackView v3 = gm2.ReturnTrack;
            Assert.AreEqual(3, v3.headsForced);
            Assert.IsTrue(v3.ruthless);
            Assert.IsTrue(v3.readyForReading, "forced reading with all strips held");
        }

        [Test]
        public void LegacyEndingEvaluation_IsNotGatedByForcedHeads()
        {
            GameManager gm = NewGame();
            for (int rank = 0; rank < 8; rank++) Control(gm, rank);
            gm.State.player.returnTrack.forcedHeads.Add("head_1");
            gm.State.player.returnTrack.forcedHeads.Add("head_2");
            gm.State.player.returnTrack.forcedHeads.Add("head_3");
            Refresh(gm);
            Assert.IsTrue(gm.ReturnTrack.ruthless);
            Assert.IsTrue(ReturnTrackRules.IsEndingLockedByReading(gm.State, RunOutcomes.EndingUntouchable));
            Assert.AreEqual(RunOutcomes.EndingUntouchable, EndingRules.OutcomeFor(gm.State, _cfg, _catalog),
                "the legacy ending rules are unchanged — the reading lock is advisory for the Reading UI");
        }

        [Test]
        public void Ensure_SyncsCharacterAndFamily()
        {
            _catalog.playableCharacters.Add(new PlayableCharacterData { id = "mac_tulley", displayName = "Mac", familyId = "okane", startCityId = Slice.Ashford });
            GameManager gm = NewGame();
            gm.State.player.characterId = "mac_tulley";
            ReturnTrackRules.Ensure(gm.State, _catalog);
            Assert.AreEqual("mac_tulley", gm.State.player.returnTrack.characterId);
            Assert.AreEqual("okane", gm.State.player.returnTrack.familyId);
            Assert.AreEqual("mac_tulley", gm.ReturnTrack.characterId);
            Assert.AreEqual("okane", gm.ReturnTrack.familyId);

            ReturnTrackRules.Ensure(gm.State, _catalog); // idempotent
            Assert.AreEqual("okane", gm.State.player.returnTrack.familyId);
        }

        [Test]
        public void SaveRoundTrip_PreservesReturnTrack()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.State.player.returnTrack.fragments.Add("charter_1");
            gm.State.player.returnTrack.proofs.Add(ReturnTrackRules.ProofYvetteTape);
            gm.State.player.returnTrack.witnessedHeads.Add("head_1");
            gm.State.player.returnTrack.forcedHeads.Add("head_2");
            gm.State.player.returnTrack.leverageTokens.Add("halloran");
            gm.State.player.returnTrack.leverageMinted = 2;

            Assert.IsTrue(saves.Save(gm.State), saves.LastError);
            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(13, result.fromSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "v13 state with the Return track round-trips deep-equal");
            ReturnTrackState rt = result.state.player.returnTrack;
            Assert.AreEqual("charter_1", rt.fragments[0]);
            Assert.AreEqual(2, rt.leverageMinted);
            Assert.AreEqual("head_2", rt.forcedHeads[0]);
        }

        [Test]
        public void MigrationV12ToV13_DefaultsReturnTrackAndContacts()
        {
            WorldState v12 = GameManager.CreateNewState(_cfg, _catalog);
            v12.schemaVersion = 12;
            v12.player.returnTrack = null;
            v12.contacts = null;
            WorldState migrated = SaveMigration.Migrate(v12);
            Assert.AreEqual(13, migrated.schemaVersion);
            Assert.IsNotNull(migrated.player.returnTrack);
            Assert.IsNotNull(migrated.player.returnTrack.fragments);
            Assert.IsNotNull(migrated.contacts);
            Assert.AreEqual(0, migrated.contacts.Count);
        }
    }
}
