using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// T-050: the Autonomy Arc in Core — StoryRules (13 ordered StoryStepDef steps, catalog/state
    /// driven predicates, no city/underling id literals), PlayerProgress.storyStepIndex +
    /// totalLaundered, GameManager.StoryStep / StoryStepIndex / StoryStepCount / IsStoryComplete,
    /// monotonic RefreshStory, GameEvents.OnStoryStepChanged(index, stepId).
    /// </summary>
    [TestFixture]
    public class StoryRulesTests
    {
        private static readonly string[] ExpectedIds =
        {
            "setup", "first_sale", "dirty_100", "recruit_darlene", "assign_darlene", "buy_spur",
            "first_launder", "tribute", "take_ashford", "level_2", "travel_other", "take_second_city", "heartland"
        };

        private static readonly int[] ExpectedChapters = { 1, 1, 1, 2, 2, 3, 3, 4, 5, 6, 6, 6, 7 };

        private static readonly string[] ExpectedChapterTitles =
        {
            "THE SUIT", "THE SUIT", "THE SUIT",
            "THE FIRST HAND", "THE FIRST HAND",
            "THE FRONT", "THE FRONT",
            "THE TRIBUTE",
            "THE TURF",
            "THE MAP", "THE MAP", "THE MAP",
            "THE HEARTLAND"
        };

        private static readonly string[] ExpectedTitles =
        {
            "Buy base bourbon and an ingredient at the Hardware Store",
            "Mix a bottle at the alley still and sell it to a customer",
            "Save up $100 dirty cash",
            "Recruit Darlene to your side",
            "Put Darlene to work in the back room",
            "Buy The Rusty Spur from Randy",
            "Let the Spur launder your dirty cash at rollover",
            "Pay the $1,000 clean tribute by Day 7, 22:00",
            "Take Ashford: own the HQ and at least 60% of its businesses",
            "Reach Level 2 to open the road out of Ashford",
            "Travel to another city on the world map (M)",
            "Take a second city and leave a lieutenant in charge",
            "The Heartland waits"
        };

        private static readonly string[] ExpectedDetails =
        {
            "Hardware Store: W/A/S/D pick, Enter buy. Base bourbon $10, then the mix-ins.",
            "Alley still: E loads the base and collects, hold X to pour, tap S to shake; sell at the till.",
            "Sell bottles — dirty cash stops at the cap until you own a front.",
            "Darlene keeps the Rusty Spur's back room. Cut her in, or earn her respect.",
            "Press E at the crate behind the Rusty Spur bar.",
            "Randy tends the bar. Intimidate him, cut him in, or charm him.",
            "Sleep in your motel bed (E) to reach the next morning.",
            "Clean cash only. The bosses back East are watching.",
            "Buy the motel HQ and enough sites to flip the city.",
            "XP comes from sales, first recipes, buyouts and the tribute.",
            "Press M, pick a city with A/D, then Enter to travel.",
            "Same rule: HQ plus 60% of the businesses, then assign your underling there.",
            "Eight cities, five verticals, a machine that runs without you. (North Star — not built yet.)"
        };

        private static readonly string[] ExpectedAutonomy =
        {
            "You are the whole operation",
            "Still hands-on",
            "Still hands-on",
            "One pair of hands: yours",
            "Production runs without you (4 bottles/day)",
            "A front of your own",
            "Laundering runs without you ($250/day)",
            "A boss, not a hand",
            "A city that runs while you sleep",
            "A name beyond one town",
            "Two operations, one suit",
            "Two cities running without you",
            "The machine runs itself"
        };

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

        /// <summary>The slice config with every XP award zeroed, so a scripted walk-up crosses the Level 2 threshold only when the test calls AddXp.</summary>
        private static BalanceConfig ZeroXpConfig()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.xpPerSale = 0;
            cfg.xpFirstSaleNewRecipe = 0;
            cfg.xpBusinessTakeover = 0;
            cfg.xpFirstCityCapture = 0;
            cfg.xpTributeHit = 0;
            return cfg;
        }

        private static WorldState FreshState(BalanceConfig cfg, WorldCatalog catalog)
        {
            return GameManager.CreateNewState(cfg, catalog);
        }

        private static MixedBatch FirstBottleBatch()
        {
            return new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce" }, 1.0f);
        }

        /// <summary>Makes sure the player owns a non-HQ Ashford site again if a rival raid flipped one during the long tick run.</summary>
        private static void EnsureAshfordSitesOwned(GameManager gm, string[] siteIds)
        {
            for (int i = 0; i < siteIds.Length; i++)
            {
                BusinessState b = gm.State.FindBusiness(siteIds[i], out _);
                if (b != null && b.owner != OwnerIds.Player) gm.TryBuyBusiness(siteIds[i], 0);
            }
        }

        // ------------------------------------------------------------------ definitions

        [Test]
        public void StoryRules_Steps_HaveLockedOrderIdsChaptersAndCopy()
        {
            Assert.AreEqual(13, StoryRules.StepCount);
            Assert.AreEqual(12, StoryRules.MaxStepIndex);
            Assert.AreEqual(StoryRules.StepCount, StoryRules.Steps.Count);
            Assert.IsTrue(((ICollection<StoryStepDef>)StoryRules.Steps).IsReadOnly, "StoryRules.Steps must be read-only");
            Assert.AreEqual(ExpectedIds.Length, StoryRules.Steps.Count);

            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < StoryRules.Steps.Count; i++)
            {
                StoryStepDef step = StoryRules.Steps[i];
                Assert.IsNotNull(step);
                Assert.AreEqual(ExpectedIds[i], step.Id, "step " + i + " id");
                Assert.AreEqual(ExpectedChapters[i], step.Chapter, step.Id + " chapter");
                Assert.AreEqual(ExpectedChapterTitles[i], step.ChapterTitle, step.Id + " chapter title");
                Assert.AreEqual(ExpectedTitles[i], step.Title, step.Id + " title");
                Assert.AreEqual(ExpectedDetails[i], step.Detail, step.Id + " detail");
                Assert.AreEqual(ExpectedAutonomy[i], step.AutonomyLabel, step.Id + " autonomy label");
                Assert.IsTrue(seen.Add(step.Id), "duplicate step id " + step.Id);
                Assert.IsTrue(step.Title.Length > 0 && step.Detail.Length > 0 && step.AutonomyLabel.Length > 0, step.Id + " has empty copy");
                // HUD_Story_Title is 326x44 @ 20px (2 lines, ~64 chars); HUD_Story_Detail is 326x56 @ 15px (3 lines, ~100 chars).
                Assert.LessOrEqual(step.Title.Length, 64, step.Id + " title fits the story card");
                Assert.LessOrEqual(step.Detail.Length, 100, step.Id + " detail hint fits the story card");
                Assert.AreSame(step, StoryRules.StepAt(i));
            }
            Assert.IsNull(StoryRules.StepAt(-1));
            Assert.IsNull(StoryRules.StepAt(StoryRules.StepCount));
            Assert.AreEqual("setup", StoryRules.Steps[0].Id);
            Assert.AreEqual("heartland", StoryRules.Steps[StoryRules.MaxStepIndex].Id);
            Assert.IsTrue(StoryRules.IsFinalTeaser(StoryRules.MaxStepIndex));
            Assert.IsFalse(StoryRules.IsFinalTeaser(0));
            Assert.IsFalse(StoryRules.IsFinalTeaser(11));
        }

        // ------------------------------------------------------------------ FirstUnmetIndex

        [Test]
        public void FirstUnmetIndex_NewGameIsSetup_AndOnlyCurrentStepIsTestedInOrder()
        {
            WorldState state = FreshState(_cfg, _catalog);
            Assert.AreEqual(0, StoryRules.FirstUnmetIndex(state, _cfg, _catalog));
            for (int i = 0; i < StoryRules.StepCount; i++)
            {
                Assert.IsFalse(StoryRules.IsSatisfied(i, state, _cfg, _catalog), "fresh state must not satisfy step " + i);
            }

            // $100 dirty cash satisfies step 2's predicate on its own, but step 0 is current:
            // only the current step is tested, so the story does not skip ahead.
            state.player.dirtyCash = 100;
            Assert.IsTrue(StoryRules.IsSatisfied(2, state, _cfg, _catalog));
            Assert.AreEqual(0, StoryRules.FirstUnmetIndex(state, _cfg, _catalog));

            // setup done (no cash, no recipes): the line holds at step 1 (first_sale).
            WorldState state2 = FreshState(_cfg, _catalog);
            state2.player.ingredients.Add(new IngredientStock("hot_sauce", 1));
            state2.player.bottles.Add(new BottleStock(Slice.ProductBourbon, 100, 1));
            Assert.IsTrue(StoryRules.IsSatisfied(0, state2, _cfg, _catalog));
            Assert.AreEqual(1, StoryRules.FirstUnmetIndex(state2, _cfg, _catalog));

            // With $100 dirty cash, first_sale (fallback dirtyCash > 0) and dirty_100 both hold,
            // so from 0 the first unmet step is 3 (recruit_darlene): steps are tested strictly in order.
            state2.player.dirtyCash = 100;
            Assert.AreEqual(3, StoryRules.FirstUnmetIndex(state2, _cfg, _catalog));
            // fromIndex never looks back: from 2 the first unmet step is still 3, from 4 it is 4.
            Assert.AreEqual(3, StoryRules.FirstUnmetIndex(state2, _cfg, _catalog, 2));
            Assert.AreEqual(4, StoryRules.FirstUnmetIndex(state2, _cfg, _catalog, 4));
        }

        [Test]
        public void FirstUnmetIndex_ClampsFromIndex_AndHandlesNulls()
        {
            WorldState state = FreshState(_cfg, _catalog);
            Assert.AreEqual(0, StoryRules.FirstUnmetIndex(state, _cfg, _catalog, -5));
            Assert.AreEqual(StoryRules.StepCount, StoryRules.FirstUnmetIndex(state, _cfg, _catalog, StoryRules.StepCount));
            Assert.AreEqual(StoryRules.StepCount, StoryRules.FirstUnmetIndex(state, _cfg, _catalog, 99));
            Assert.AreEqual(StoryRules.MaxStepIndex, StoryRules.FirstUnmetIndex(state, _cfg, _catalog, StoryRules.MaxStepIndex));
            Assert.AreEqual(3, StoryRules.FirstUnmetIndex(null, _cfg, _catalog, 3));
            Assert.AreEqual(0, StoryRules.FirstUnmetIndex(null, null, null));
            Assert.IsFalse(StoryRules.IsSatisfied(-1, state, _cfg, _catalog));
            Assert.IsFalse(StoryRules.IsSatisfied(StoryRules.StepCount, state, _cfg, _catalog));
            Assert.IsFalse(StoryRules.IsSatisfied(0, null, _cfg, _catalog));
            Assert.IsFalse(StoryRules.IsSatisfied(0, state, null, _catalog));
            Assert.IsFalse(StoryRules.IsSatisfied(0, state, _cfg, null));
            Assert.IsFalse(StoryRules.IsSatisfied(12, state, _cfg, _catalog), "the CH 7 teaser is never satisfied");
        }

        // ------------------------------------------------------------------ predicates

        [Test]
        public void Predicate_Setup_NeedsIngredientAndABottleCarriedOrInACrate()
        {
            WorldState state = FreshState(_cfg, _catalog);
            state.player.ingredients.Add(new IngredientStock("hot_sauce", 1));
            Assert.IsFalse(StoryRules.IsSatisfied(0, state, _cfg, _catalog), "ingredient alone is not enough");

            state.player.ingredients.Clear();
            state.player.bottles.Add(new BottleStock(Slice.ProductBourbon, 100, 1));
            Assert.IsFalse(StoryRules.IsSatisfied(0, state, _cfg, _catalog), "a bottle alone is not enough");

            state.player.ingredients.Add(new IngredientStock("energy_drink", 2));
            Assert.IsTrue(StoryRules.IsSatisfied(0, state, _cfg, _catalog), "ingredient + carried bottle");

            // A bottle in any city's back-room crate counts too.
            state.player.bottles.Clear();
            Assert.IsFalse(StoryRules.IsSatisfied(0, state, _cfg, _catalog));
            state.FindCity(Slice.CityB).crate.Add(new BottleStock(Slice.ProductBourbon, 100, 1));
            Assert.IsTrue(StoryRules.IsSatisfied(0, state, _cfg, _catalog), "ingredient + crate bottle");
        }

        [Test]
        public void Predicate_FirstSale_RecipeDiscovered_OrDirtyCashFallback()
        {
            WorldState state = FreshState(_cfg, _catalog);
            Assert.IsFalse(StoryRules.IsSatisfied(1, state, _cfg, _catalog));

            state.player.discoveredRecipeIds.Add("bourbon|");
            Assert.IsTrue(StoryRules.IsSatisfied(1, state, _cfg, _catalog));

            state.player.discoveredRecipeIds.Clear();
            Assert.IsFalse(StoryRules.IsSatisfied(1, state, _cfg, _catalog));
            state.player.dirtyCash = 1;
            Assert.IsTrue(StoryRules.IsSatisfied(1, state, _cfg, _catalog), "dirty cash fallback for states without recipe bookkeeping");
        }

        [Test]
        public void Predicate_Dirty100_ComparesAgainstDarleneCutInCost()
        {
            WorldState state = FreshState(_cfg, _catalog);
            Assert.AreEqual(100, _cfg.darleneCutInCost);
            state.player.dirtyCash = 99;
            Assert.IsFalse(StoryRules.IsSatisfied(2, state, _cfg, _catalog));
            state.player.dirtyCash = 100;
            Assert.IsTrue(StoryRules.IsSatisfied(2, state, _cfg, _catalog));

            BalanceConfig tuned = _cfg.Clone();
            tuned.darleneCutInCost = 55;
            state.player.dirtyCash = 54;
            Assert.IsFalse(StoryRules.IsSatisfied(2, state, tuned, _catalog), "threshold is read from BalanceConfig");
            state.player.dirtyCash = 55;
            Assert.IsTrue(StoryRules.IsSatisfied(2, state, tuned, _catalog));
        }

        [Test]
        public void Predicate_RecruitAndAssign_FindTheProducingUnderlingFromTheCatalog_NotById()
        {
            WorldState state = FreshState(_cfg, _catalog);
            Assert.IsFalse(StoryRules.IsSatisfied(3, state, _cfg, _catalog));
            Assert.IsFalse(StoryRules.IsSatisfied(4, state, _cfg, _catalog));

            // A recruited underling that does not produce bottles (bottlesPerDay == 0) is not "the first hand".
            state.player.underlings.Add(new UnderlingAssignment(Slice.UnderlinkAce, ""));
            Assert.IsFalse(StoryRules.IsSatisfied(3, state, _cfg, _catalog));

            state.player.underlings.Add(new UnderlingAssignment(Slice.Darlene, ""));
            Assert.IsTrue(StoryRules.IsSatisfied(3, state, _cfg, _catalog), "recruited producing underling");
            Assert.IsFalse(StoryRules.IsSatisfied(4, state, _cfg, _catalog), "recruited but unassigned");

            state.player.underlings[1].cityId = Slice.Ashford;
            Assert.IsTrue(StoryRules.IsSatisfied(4, state, _cfg, _catalog), "assigned producing underling");

            // Rename the producing underling in a cloned catalog: the predicate must follow the
            // catalog's bottlesPerDay entry, not the literal id "darlene".
            WorldCatalog renamed = StateSnapshot.Clone(_catalog);
            UnderlinkData producer = null;
            for (int i = 0; i < renamed.underlinks.Count; i++)
            {
                if (renamed.underlinks[i].bottlesPerDay > 0) producer = renamed.underlinks[i];
            }
            Assert.IsNotNull(producer, "test setup: fixture must have a producing underling");
            producer.id = "worker_x";

            Assert.IsFalse(StoryRules.IsSatisfied(3, state, _cfg, renamed), "recruiting 'darlene' must not count once the producing underling is 'worker_x'");
            Assert.IsFalse(StoryRules.IsSatisfied(4, state, _cfg, renamed));

            state.player.underlings[1].underlingId = "worker_x";
            Assert.IsTrue(StoryRules.IsSatisfied(3, state, _cfg, renamed), "the producing underling id comes from the catalog");
            Assert.IsTrue(StoryRules.IsSatisfied(4, state, _cfg, renamed));
        }

        [Test]
        public void Predicate_BuySpur_NeedsAPlayerOwnedLaunderingFront()
        {
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            Assert.IsFalse(StoryRules.IsSatisfied(5, gm.State, gm.Config, gm.Catalog));

            Assert.IsTrue(gm.TryBuyBusiness(Slice.DinerAshford, 0).success);
            Assert.IsFalse(StoryRules.IsSatisfied(5, gm.State, gm.Config, gm.Catalog), "a diner (launderPerDay 0) is not a laundering front");

            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            Assert.IsTrue(StoryRules.IsSatisfied(5, gm.State, gm.Config, gm.Catalog), "a player-owned laundering front (the Spur) satisfies buy_spur");
        }

        [Test]
        public void Predicate_FirstLaunder_ReadsTotalLaundered_FromTheRolloverRule()
        {
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            Assert.IsFalse(StoryRules.IsSatisfied(6, gm.State, gm.Config, gm.Catalog));

            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            gm.AddDirtyCash(300); // capacity is $250/day
            gm.AdvanceTicks(17);   // tick 24 rollover
            Assert.AreEqual(250L, gm.State.player.totalLaundered, "the rollover launders up to daily capacity ($250) into totalLaundered");
            Assert.AreEqual(50, gm.State.player.dirtyCash);
            Assert.IsTrue(StoryRules.IsSatisfied(6, gm.State, gm.Config, gm.Catalog));

            gm.AdvanceTicks(24);   // tick 48 rollover: the remaining $50
            Assert.AreEqual(300L, gm.State.player.totalLaundered);
            Assert.AreEqual(0, gm.State.player.dirtyCash);
        }

        [Test]
        public void TotalLaundered_IsLifetime_AndManualLaunderAlsoCounts()
        {
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            gm.AddDirtyCash(40);

            int converted = gm.Launder(10);
            Assert.AreEqual(10, converted);
            Assert.AreEqual(10L, gm.State.player.totalLaundered, "GameManager.Launder shares LaunderRules.Apply, so it accumulates totalLaundered too");
            Assert.AreEqual(30, gm.State.player.dirtyCash);

            gm.AdvanceTicks(17); // tick 24 rollover: remaining 30 dirty -> clean
            Assert.AreEqual(40L, gm.State.player.totalLaundered);
            Assert.AreEqual(0, gm.State.player.dirtyCash);
            Assert.AreEqual(50 + 40, gm.State.player.cleanCash);
        }

        [Test]
        public void Predicate_Tribute_IsRunOutcomeWon()
        {
            WorldState state = FreshState(_cfg, _catalog);
            Assert.IsFalse(StoryRules.IsSatisfied(7, state, _cfg, _catalog));
            state.player.runOutcome = RunOutcomes.Lost;
            Assert.IsFalse(StoryRules.IsSatisfied(7, state, _cfg, _catalog), "a lost run is not 'tribute paid'");
            state.player.runOutcome = RunOutcomes.Won;
            Assert.IsTrue(StoryRules.IsSatisfied(7, state, _cfg, _catalog));
        }

        [Test]
        public void Predicate_TakeAshford_CapturedCityIdsContainsHome()
        {
            WorldState state = FreshState(_cfg, _catalog);
            Assert.IsFalse(StoryRules.IsSatisfied(8, state, _cfg, _catalog));

            state.player.capturedCityIds.Add(Slice.CityB);
            Assert.IsFalse(StoryRules.IsSatisfied(8, state, _cfg, _catalog), "another city does not satisfy take_ashford");

            state.player.capturedCityIds.Add(Slice.Ashford);
            Assert.IsTrue(StoryRules.IsSatisfied(8, state, _cfg, _catalog));

            // Follows homeCityId, not a literal city id.
            state.player.capturedCityIds.Clear();
            state.player.homeCityId = Slice.CityB;
            state.player.capturedCityIds.Add(Slice.CityB);
            Assert.IsTrue(StoryRules.IsSatisfied(8, state, _cfg, _catalog), "home city comes from PlayerProgress.homeCityId");
        }

        [Test]
        public void Predicate_Level2_UsesProgressionThresholds()
        {
            WorldState state = FreshState(_cfg, _catalog);
            state.player.xp = 99;
            state.player.level = 1;
            Assert.IsFalse(StoryRules.IsSatisfied(9, state, _cfg, _catalog));
            state.player.xp = 100;
            state.player.level = 1;
            Assert.IsTrue(StoryRules.IsSatisfied(9, state, _cfg, _catalog), "LevelForXp(100) is level 2");
            state.player.xp = 0;
            state.player.level = 2;
            Assert.IsTrue(StoryRules.IsSatisfied(9, state, _cfg, _catalog), "player.level 2 counts even if xp lags");
        }

        [Test]
        public void Predicate_TravelOther_CurrentCityDiffersFromHome_WithTwoCities()
        {
            WorldState state = FreshState(_cfg, _catalog);
            Assert.IsFalse(StoryRules.IsSatisfied(10, state, _cfg, _catalog));
            state.player.currentCityId = Slice.CityB;
            Assert.IsTrue(StoryRules.IsSatisfied(10, state, _cfg, _catalog));

            state.player.currentCityId = state.player.homeCityId;
            Assert.IsFalse(StoryRules.IsSatisfied(10, state, _cfg, _catalog));

            // A single-city state can never satisfy travel_other, even with mismatched ids.
            state.cities.RemoveAt(1);
            state.player.homeCityId = "h";
            state.player.currentCityId = "c";
            Assert.IsFalse(StoryRules.IsSatisfied(10, state, _cfg, _catalog), "needs at least two cities in state");
        }

        [Test]
        public void Predicate_TakeSecondCity_NeedsACapturedNonHomeCityWithAnUnderlingAssigned()
        {
            WorldState state = FreshState(_cfg, _catalog);
            state.player.capturedCityIds.Add(Slice.CityB);
            Assert.IsFalse(StoryRules.IsSatisfied(11, state, _cfg, _catalog), "captured but no underling there");

            state.player.underlings.Add(new UnderlingAssignment(Slice.Darlene, Slice.Ashford));
            Assert.IsFalse(StoryRules.IsSatisfied(11, state, _cfg, _catalog), "underling in the home city does not count");

            state.player.underlings[0].cityId = Slice.CityB;
            Assert.IsTrue(StoryRules.IsSatisfied(11, state, _cfg, _catalog));

            state.player.underlings[0].underlingId = "";
            Assert.IsFalse(StoryRules.IsSatisfied(11, state, _cfg, _catalog), "an empty underling id is not an assignment");

            state.player.underlings[0].underlingId = Slice.Darlene;
            state.player.capturedCityIds.Clear();
            state.player.capturedCityIds.Add(Slice.Ashford);
            Assert.IsFalse(StoryRules.IsSatisfied(11, state, _cfg, _catalog), "the city must be captured (and not the home city)");
        }

        [Test]
        public void Predicate_Heartland_NeverSatisfied()
        {
            WorldState state = FreshState(_cfg, _catalog);
            state.player.storyStepIndex = StoryRules.MaxStepIndex;
            Assert.IsFalse(StoryRules.IsSatisfied(StoryRules.MaxStepIndex, state, _cfg, _catalog));
            Assert.IsFalse(StoryRules.IsSatisfied(StoryRules.MaxStepIndex, state, _cfg, StateSnapshot.Clone(_catalog)));
            Assert.AreEqual(StoryRules.MaxStepIndex, StoryRules.FirstUnmetIndex(state, _cfg, _catalog, StoryRules.MaxStepIndex));
        }

        // ------------------------------------------------------------------ GameManager story state

        [Test]
        public void NewGame_StartsAtStepZero_AndRaisesStoryEventOnce()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            using (EventRecorder rec = new EventRecorder())
            {
                gm.NewGame();
                Assert.AreEqual(0, gm.StoryStepIndex);
                Assert.AreEqual("setup", gm.StoryStep.Id);
                Assert.AreEqual(13, gm.StoryStepCount);
                Assert.IsFalse(gm.IsStoryComplete, "NewGame starts on step 1 (index 0): the arc is not complete");
                Assert.AreEqual(0L, gm.State.player.totalLaundered);
                Assert.AreEqual(1, rec.StoryChangedCount, "NewGame raises OnStoryStepChanged once to seed the tracker");
                Assert.AreEqual(0, rec.LastStoryIndex);
                Assert.AreEqual("setup", rec.LastStoryStepId);
                Assert.AreEqual(1, rec.StateReplacedCount);
            }
        }

        [Test]
        public void StoryEvent_IsNotRaisedWhenTheIndexDoesNotMove()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            using (EventRecorder rec = new EventRecorder())
            {
                gm.NewGame();
                // $100 dirty satisfies dirty_100's own predicate, but setup is the current step:
                // only the current step is tested, so nothing advances (no skipping).
                gm.AddDirtyCash(100);
                Assert.AreEqual(0, gm.StoryStepIndex, "$100 dirty before setup must not complete later steps early");
                gm.AddCleanCash(5000);          // nothing in the setup step cares about clean cash
                gm.AdvanceTicks(24);            // a full day with no front, no bottles, no worker: setup still unmet
                gm.AddRespect(50);
                Assert.AreEqual(0, gm.StoryStepIndex);
                Assert.AreEqual("setup", gm.StoryStep.Id);
                Assert.AreEqual(1, rec.StoryChangedCount, "only the NewGame seed event");
                Assert.AreEqual("setup", rec.LastStoryStepId);
            }
        }

        [Test]
        public void Reentrancy_SubscriberCallingBackIntoGameManager_DoesNotReenterOrLoop()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            int calls = 0;
            System.Action<int, string> handler = null;
            handler = delegate (int index, string id)
            {
                calls++;
                Assert.AreEqual(StoryRules.Steps[index].Id, id);
                // Re-entrant mutation + reads from inside the event must not recurse or corrupt the index.
                gm.AddDirtyCash(0);
                gm.AddCleanCash(1);
                int probe = gm.StoryStepIndex;
                Assert.GreaterOrEqual(probe, index);
                Assert.IsNotNull(gm.StoryStep);
            };
            GameEvents.OnStoryStepChanged += handler;
            try
            {
                gm.NewGame();                 // event (0, "setup")
                gm.AddIngredient("hot_sauce");
                gm.AddBottle(Slice.ProductBourbon, 1.0f); // advances to 1 inside AddBottle -> event (1, "setup")
                Assert.AreEqual(2, calls);
                Assert.AreEqual(1, gm.StoryStepIndex);
            }
            finally
            {
                GameEvents.OnStoryStepChanged -= handler;
            }
        }

        /// <summary>
        /// Scripted walk-up through all 12 completable steps with the real GameManager, one
        /// resting index at a time: 0 → 1 → ... → 12. Uses a config with XP awards zeroed so the
        /// Level 2 step is crossed by an explicit AddXp (with the shipping XP values the capture's
        /// own +100 XP makes level_2 true the moment take_ashford completes and the monotonic loop
        /// collapses the two — see the RealOutcome cascade test).
        /// </summary>
        [Test]
        public void WalkUp_AllTwelveCompletableSteps_AdvanceInOrder_OneEventPerAdvance()
        {
            BalanceConfig cfg = ZeroXpConfig();
            GameManager gm = new GameManager(cfg, _catalog);
            using (EventRecorder rec = new EventRecorder())
            {
                gm.NewGame();
                Assert.AreEqual(0, gm.StoryStepIndex);
                Assert.AreEqual(1, rec.StoryChangedCount);

                // 0 setup: an ingredient + a bottle.
                gm.AddIngredient("hot_sauce");
                Assert.AreEqual(0, gm.StoryStepIndex, "an ingredient alone does not finish setup");
                gm.AddBottle(Slice.ProductBourbon, 1.0f);
                AssertStep(gm, rec, 1, 2);

                // 1 first_sale: the first sale (bourbon + hot_sauce at 1.0, day phase = $23).
                SaleResult firstSale = gm.Sell(FirstBottleBatch());
                Assert.IsTrue(firstSale.success, firstSale.error);
                Assert.AreEqual(23, firstSale.price);
                Assert.AreEqual(23, gm.State.player.dirtyCash);
                Assert.AreEqual(0, gm.State.player.xp, "zero-XP walk-up: sales award no XP");
                AssertStep(gm, rec, 2, 3);

                // 2 dirty_100: keep selling until $100 dirty.
                gm.Sell(FirstBottleBatch()); // 46
                gm.Sell(FirstBottleBatch()); // 69
                gm.Sell(FirstBottleBatch()); // 92
                Assert.AreEqual(92, gm.State.player.dirtyCash);
                Assert.AreEqual(2, gm.StoryStepIndex, "$92 dirty is not $100 yet");
                gm.Sell(FirstBottleBatch()); // 115 -> dirty_100 done
                Assert.AreEqual(115, gm.State.player.dirtyCash);
                AssertStep(gm, rec, 3, 4);

                // 3 recruit_darlene: "Cut Them In" at her dialogue (-$100 dirty, RecruitWorker).
                DialogueTree recruitTree = gm.Catalog.FindDialogueTree(Slice.TreeRecruitDarlene);
                DialogueOption cutIn = recruitTree.nodes[0].options[1];
                Assert.AreEqual(DialogueActions.RecruitWorkerName, cutIn.action);
                DialogueResult recruited = gm.ApplyDialogueOption(cutIn, Slice.Darlene);
                Assert.IsTrue(recruited.success, recruited.error);
                Assert.AreEqual(15, gm.State.player.dirtyCash);
                Assert.IsNotNull(gm.FindAssignment(Slice.Darlene));
                AssertStep(gm, rec, 4, 5);
                // Sticky: dirty cash is now $15 (< $100) but dirty_100 stays behind us.
                Assert.AreEqual(4, gm.StoryStepIndex);

                // 4 assign_darlene: needs a player-owned business in the city first.
                Assert.IsFalse(gm.TryAssignUnderling(Slice.Darlene, Slice.Ashford).success, "no business owned in Ashford yet");
                Assert.AreEqual(4, gm.StoryStepIndex);
                gm.AddDirtyCash(400);
                Assert.IsTrue(gm.TryBuyBusiness(Slice.DinerAshford).success, "buy the diner ($400, dirty)");
                Assert.AreEqual(15, gm.State.player.dirtyCash);
                Assert.AreEqual(4, gm.StoryStepIndex, "buying a diner does not advance assign_darlene or buy_spur");
                Assert.IsTrue(gm.TryAssignUnderling(Slice.Darlene, Slice.Ashford).success);
                AssertStep(gm, rec, 5, 6);

                // 5 buy_spur: $300 dirty.
                gm.AddDirtyCash(300);
                Assert.AreEqual(315, gm.State.player.dirtyCash);
                Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford).success, "buy the Rusty Spur ($300, dirty)");
                Assert.AreEqual(15, gm.State.player.dirtyCash);
                Assert.AreEqual(Slice.FactionReds, gm.GetCity(Slice.Ashford).ownerFactionId, "HQ still with the Reds: no capture yet");
                AssertStep(gm, rec, 6, 7);

                // 6 first_launder: the next day rollover launders up to $250.
                gm.AdvanceTicks(17); // tick 24 = Day 2 00:00
                Assert.AreEqual(0L, gm.State.tickIndex % 24L);
                Assert.AreEqual(15L, gm.State.player.totalLaundered);
                Assert.AreEqual(0, gm.State.player.dirtyCash);
                Assert.AreEqual(65, gm.State.player.cleanCash);
                Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford), "Darlene deposits 4 bottles at the rollover");
                AssertStep(gm, rec, 7, 8);

                // 7 tribute: $1,000 clean due Day 7 22:00 (tick 166).
                gm.AddCleanCash(1000);
                Assert.AreEqual(1065, gm.State.player.cleanCash);
                Assert.AreEqual(7, gm.StoryStepIndex, "holding the clean cash does not pay the tribute");
                gm.AdvanceTicks(142); // 24 -> 166
                Assert.AreEqual(166L, gm.State.tickIndex);
                Assert.AreEqual(RunOutcomes.Won, gm.RunOutcome);
                Assert.AreEqual(65, gm.State.player.cleanCash);
                AssertStep(gm, rec, 8, 9);

                // 8 take_ashford: own the HQ + >= 60% of Ashford's businesses.
                EnsureAshfordSitesOwned(gm, new[] { Slice.DinerAshford, Slice.SpurAshford });
                Assert.AreEqual(8, gm.StoryStepIndex, "owning the non-HQ sites without the HQ does not flip the city");
                Assert.IsTrue(gm.TryBuyBusiness(Slice.HqAshford).success, "the HQ costs $0 (askPrice 0)");
                Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.Ashford).ownerFactionId);
                Assert.IsTrue(gm.State.player.capturedCityIds.Contains(Slice.Ashford));
                AssertStep(gm, rec, 9, 10);

                // 9 level_2: XP 0 until now (zero-XP config); AddXp(100) crosses the level-2 threshold.
                Assert.AreEqual(0, gm.State.player.xp);
                gm.AddXp(100);
                Assert.AreEqual(2, gm.State.player.level);
                AssertStep(gm, rec, 10, 11);

                // 10 travel_other: City B unlocks at Level 2.
                Assert.AreEqual(0, gm.State.player.capturedCityIds.FindAll(delegate (string c) { return c != Slice.Ashford; }).Count);
                CoreResult travelled = gm.Travel(Slice.CityB);
                Assert.IsTrue(travelled.success, travelled.error);
                Assert.AreEqual(Slice.CityB, gm.State.player.currentCityId);
                AssertStep(gm, rec, 11, 12);

                // 11 take_second_city: flip City B (HQ + 60% of its 2 sites) and assign Darlene there.
                gm.AddDirtyCash(300);
                Assert.IsTrue(gm.TryBuyBusiness(Slice.HqCityB).success, "City B HQ ($0)");
                Assert.AreEqual(11, gm.StoryStepIndex, "HQ alone is 50% of City B: not captured yet");
                Assert.IsTrue(gm.TryBuyBusiness(Slice.StoreCityB).success, "City B store ($300, dirty)");
                Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.CityB).ownerFactionId);
                Assert.IsTrue(gm.State.player.capturedCityIds.Contains(Slice.CityB));
                Assert.AreEqual(11, gm.StoryStepIndex, "City B is captured but has no underling yet");
                Assert.AreEqual(12, rec.StoryChangedCount, "no event while the step is still take_second_city");
                Assert.IsFalse(gm.IsStoryComplete, "take_second_city (index 11) is not complete yet");
                Assert.IsTrue(gm.TryAssignUnderling(Slice.Darlene, Slice.CityB).success);
                AssertStep(gm, rec, 12, 13);

                // 12 heartland: the 12 live steps are done, so the arc is complete ON the teaser
                // (IsStoryComplete true at index 12); the teaser step itself never completes and
                // the index never advances past 12 — it rests here forever.
                Assert.AreEqual("heartland", gm.StoryStep.Id);
                Assert.IsTrue(gm.IsStoryComplete, "all 12 live steps are done and the Heartland teaser is showing");
                Assert.IsFalse(StoryRules.IsSatisfied(12, gm.State, gm.Config, gm.Catalog), "the teaser's own predicate is never satisfied");
                gm.AdvanceTicks(24);
                gm.AddXp(500);
                gm.AddDirtyCash(100);
                gm.AddBottle(Slice.ProductBourbon, 1.0f);
                gm.AdvanceTick();
                Assert.AreEqual(12, gm.StoryStepIndex, "index 12 is the ceiling");
                Assert.AreEqual(13, rec.StoryChangedCount, "no story event after the teaser is reached");
                Assert.IsTrue(gm.IsStoryComplete, "stays complete on the resting teaser step");
                Assert.AreEqual("heartland", gm.StoryStep.Id);

                // The full event trail: (0, setup) from NewGame, then one event per advance 1..12.
                Assert.AreEqual(13, rec.StoryStepIndexes.Count);
                for (int i = 0; i < rec.StoryStepIndexes.Count; i++)
                {
                    Assert.AreEqual(i, rec.StoryStepIndexes[i], "event " + i + " index");
                    Assert.AreEqual(StoryRules.Steps[i].Id, rec.StoryStepIds[i], "event " + i + " step id");
                }
            }
        }

        /// <summary>
        /// With the shipping XP awards, taking Ashford's +100 XP (xpFirstCityCapture) makes level_2
        /// true in the same capture, so the monotonic loop advances take_ashford → level_2 → rests
        /// on travel_other in ONE event. Proves the cascade is ordered and the event carries the
        /// resting index.
        /// </summary>
        [Test]
        public void RealOutcome_CaptureCascadesTakeAshfordIntoLevel2_RestsOnTravelOther()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            using (EventRecorder rec = new EventRecorder())
            {
                gm.NewGame();
                gm.AddIngredient("hot_sauce");
                gm.AddBottle(Slice.ProductBourbon, 1.2f);
                AssertStep(gm, rec, 1, 2);
                gm.Sell(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce" }, 1.2f));
                AssertStep(gm, rec, 2, 3);
                while (gm.State.player.dirtyCash < _cfg.darleneCutInCost) gm.Sell(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce" }, 1.0f));
                AssertStep(gm, rec, 3, 4);

                DialogueOption cutIn = gm.Catalog.FindDialogueTree(Slice.TreeRecruitDarlene).nodes[0].options[1];
                Assert.IsTrue(gm.ApplyDialogueOption(cutIn, Slice.Darlene).success);
                AssertStep(gm, rec, 4, 5);
                gm.AddDirtyCash(400);
                Assert.IsTrue(gm.TryBuyBusiness(Slice.DinerAshford).success);
                Assert.IsTrue(gm.TryAssignUnderling(Slice.Darlene, Slice.Ashford).success);
                AssertStep(gm, rec, 5, 6);
                gm.AddDirtyCash(300);
                Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford).success);
                AssertStep(gm, rec, 6, 7);
                gm.AdvanceTicks(17);
                AssertStep(gm, rec, 7, 8);
                Assert.AreEqual(50, gm.State.player.xp, "6 first sale (5 recipe + 1) + 4 x 1 sale + 20 diner + 20 spur");

                gm.AddCleanCash(1000);
                gm.AdvanceTicks(142); // tick 166: tribute paid, +50 XP
                Assert.AreEqual(RunOutcomes.Won, gm.RunOutcome);
                Assert.AreEqual(100, gm.State.player.xp, "6 (first sale) + 4 sales + 20 (diner) + 20 (spur) + 50 (tribute)");
                Assert.AreEqual(2, gm.State.player.level, "the tribute's +50 XP already reached Level 2");
                AssertStep(gm, rec, 8, 9);

                // Make sure the non-HQ Ashford sites are still ours (rival raids are deterministic),
                // then buy the HQ: capture (+100 XP) flips the city, and because take_ashford and
                // level_2 are both satisfied, the loop lands on travel_other in ONE advance.
                EnsureAshfordSitesOwned(gm, new[] { Slice.DinerAshford, Slice.SpurAshford });
                Assert.AreEqual(8, gm.StoryStepIndex);
                Assert.IsTrue(gm.TryBuyBusiness(Slice.HqAshford).success);
                Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.Ashford).ownerFactionId);
                Assert.AreEqual(220, gm.State.player.xp, "+20 buyout +100 first capture from 100");
                Assert.AreEqual(2, gm.State.player.level);
                Assert.IsTrue(StoryRules.IsSatisfied(8, gm.State, gm.Config, gm.Catalog), "take_ashford predicate holds");
                Assert.IsTrue(StoryRules.IsSatisfied(9, gm.State, gm.Config, gm.Catalog), "level_2 predicate holds too");
                Assert.IsFalse(StoryRules.IsSatisfied(10, gm.State, gm.Config, gm.Catalog), "still in the home city");
                AssertStep(gm, rec, 10, 10);
                Assert.AreEqual(10, rec.LastStoryIndex);
                Assert.AreEqual("travel_other", rec.LastStoryStepId);
                // The trail skipped index 9 as a resting step: ... 7 (first_launder), 8 (tribute), 10 (travel_other).
                Assert.AreEqual(8, rec.StoryStepIndexes[rec.StoryStepIndexes.Count - 2]);
                Assert.AreEqual(10, rec.StoryStepIndexes[rec.StoryStepIndexes.Count - 1]);
            }
        }

        [Test]
        public void Sticky_IndexNeverRegresses_WhenAPredicateStopsHolding()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            gm.NewGame();
            gm.AddIngredient("hot_sauce");
            gm.AddBottle(Slice.ProductBourbon, 1.0f); // -> 1
            gm.Sell(FirstBottleBatch());               // -> 2
            gm.AddDirtyCash(200);                      // dirty >= 100 -> 3 (dirty_100)
            Assert.AreEqual(3, gm.StoryStepIndex);
            Assert.IsTrue(StoryRules.IsSatisfied(2, gm.State, gm.Config, gm.Catalog));

            gm.AddDirtyCash(-1000); // spend it all
            Assert.AreEqual(0, gm.State.player.dirtyCash);
            Assert.IsFalse(StoryRules.IsSatisfied(2, gm.State, gm.Config, gm.Catalog), "the predicate no longer holds...");
            Assert.AreEqual(3, gm.StoryStepIndex, "...but the index is sticky and stays at dirty_100");
            Assert.AreEqual("recruit_darlene", gm.StoryStep.Id);

            // The refresh from the saved index never looks back: setup/bottle loss does not regress either.
            gm.ClearBottles();
            gm.ClearIngredients();
            gm.AdvanceTicks(5);
            Assert.AreEqual(3, gm.StoryStepIndex);
        }

        // ------------------------------------------------------------------ persistence

        [Test]
        public void SaveLoad_RoundTripsStoryStep_AndRaisesStoryEventOnLoad()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.AddIngredient("hot_sauce");
            gm.AddBottle(Slice.ProductBourbon, 1.0f);
            gm.Sell(FirstBottleBatch());
            gm.AddDirtyCash(100);
            Assert.AreEqual(3, gm.StoryStepIndex);
            Assert.IsTrue(gm.SaveNow());

            GameManager loaded = new GameManager(_cfg, _catalog, saves);
            using (EventRecorder rec = new EventRecorder())
            {
                SaveLoadResult result = loaded.LoadGame();
                Assert.IsTrue(result.success, result.error);
                Assert.AreEqual(3, loaded.StoryStepIndex);
                Assert.AreEqual("recruit_darlene", loaded.StoryStep.Id);
                Assert.AreEqual(1, rec.StoryChangedCount, "load re-seeds the tracker with one story event");
                Assert.AreEqual(3, rec.LastStoryIndex);
                Assert.AreEqual("recruit_darlene", rec.LastStoryStepId);
                Assert.AreEqual(1, rec.StateReplacedCount);
            }
        }

        [Test]
        public void Load_StaleSavedStoryIndex_AdvancesMonotonically_WithOneEventAndNoSkip()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.AddIngredient("hot_sauce");
            gm.AddBottle(Slice.ProductBourbon, 1.0f);
            gm.Sell(FirstBottleBatch());
            gm.AddDirtyCash(100);
            Assert.AreEqual(3, gm.StoryStepIndex);
            // Simulate an old/edited save: the state has progressed but the saved index is 0.
            gm.State.player.storyStepIndex = 0;
            Assert.IsTrue(saves.Save(gm.State));

            GameManager loaded = new GameManager(_cfg, _catalog, saves);
            using (EventRecorder rec = new EventRecorder())
            {
                SaveLoadResult result = loaded.LoadGame();
                Assert.IsTrue(result.success, result.error);
                Assert.AreEqual(3, loaded.StoryStepIndex, "RefreshStory on load walks the satisfied steps in order and stops at recruit_darlene");
                Assert.AreEqual(1, rec.StoryChangedCount, "one event for the advance (not one per crossed step, and no duplicate re-seed)");
                Assert.AreEqual(3, rec.LastStoryIndex);
                Assert.AreEqual("recruit_darlene", rec.LastStoryStepId);
            }
        }

        [Test]
        public void Load_FinishedTeaser_RaisesSeedEventAtTwelve()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.State.player.storyStepIndex = StoryRules.MaxStepIndex;
            Assert.IsTrue(saves.Save(gm.State));

            GameManager loaded = new GameManager(_cfg, _catalog, saves);
            using (EventRecorder rec = new EventRecorder())
            {
                Assert.IsTrue(loaded.LoadGame().success);
                Assert.AreEqual(12, loaded.StoryStepIndex);
                Assert.AreEqual("heartland", loaded.StoryStep.Id);
                Assert.IsTrue(loaded.IsStoryComplete, "a loaded save resting on the Heartland teaser is complete");
                Assert.AreEqual(1, rec.StoryChangedCount);
                Assert.AreEqual(12, rec.LastStoryIndex);
                Assert.AreEqual("heartland", rec.LastStoryStepId);
            }
        }

        [Test]
        public void IsStoryComplete_IsTrueOnlyWhenTheTeaserIsShowing_AndNewGameResetsIt()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            gm.NewGame();
            Assert.IsFalse(gm.IsStoryComplete, "index 0");

            for (int i = 0; i < StoryRules.MaxStepIndex; i++)
            {
                gm.State.player.storyStepIndex = i;
                Assert.IsFalse(gm.IsStoryComplete, "index " + i + " is before the Heartland teaser (12)");
            }

            gm.State.player.storyStepIndex = StoryRules.MaxStepIndex;
            Assert.IsTrue(gm.IsStoryComplete, "index 12: the 12 live steps are done and the Heartland teaser is showing");
            Assert.AreEqual(12, gm.StoryStepIndex);
            Assert.AreEqual("heartland", gm.StoryStep.Id);

            // A raw value beyond the ceiling still reads as the clamped index 12 (complete).
            gm.State.player.storyStepIndex = StoryRules.StepCount;
            Assert.AreEqual(12, gm.StoryStepIndex);
            Assert.IsTrue(gm.IsStoryComplete);

            // RefreshStory keeps it at 12 (never advances past the teaser, never regresses).
            gm.AddDirtyCash(0);
            gm.AdvanceTicks(3);
            Assert.AreEqual(12, gm.StoryStepIndex);

            // NewGame resets the arc: index 0 and not complete.
            gm.NewGame();
            Assert.AreEqual(0, gm.StoryStepIndex);
            Assert.AreEqual("setup", gm.StoryStep.Id);
            Assert.IsFalse(gm.IsStoryComplete, "NewGame resets IsStoryComplete to false");
        }

        // ------------------------------------------------------------------ catalog agnosticism + determinism

        [Test]
        public void WalkUp_UsesStateAndCatalogIds_NotLiterals()
        {
            // Rename the home city and the producing underling in a cloned catalog/config and run
            // the first five steps: the same predicates must follow the renamed ids.
            WorldCatalog catalog = StateSnapshot.Clone(_catalog);
            const string NewHome = "ka";
            const string NewWorker = "worker_x";
            for (int i = 0; i < catalog.cities.Count; i++)
            {
                if (catalog.cities[i].id == Slice.Ashford) catalog.cities[i].id = NewHome;
                for (int k = 0; k < catalog.cities[i].neighbors.Count; k++)
                {
                    if (catalog.cities[i].neighbors[k] == Slice.Ashford) catalog.cities[i].neighbors[k] = NewHome;
                }
            }
            for (int i = 0; i < catalog.sites.Count; i++)
            {
                if (catalog.sites[i].cityId == Slice.Ashford) catalog.sites[i].cityId = NewHome;
            }
            for (int i = 0; i < catalog.factions.Count; i++)
            {
                if (catalog.factions[i].startingCityId == Slice.Ashford) catalog.factions[i].startingCityId = NewHome;
            }
            bool renamedWorker = false;
            for (int i = 0; i < catalog.underlinks.Count; i++)
            {
                if (catalog.underlinks[i].bottlesPerDay > 0)
                {
                    catalog.underlinks[i].id = NewWorker;
                    renamedWorker = true;
                }
            }
            Assert.IsTrue(renamedWorker, "test setup: fixture must have a producing underling");
            BalanceConfig cfg = Slice.NewConfig();
            cfg.startingCityId = NewHome;

            GameManager gm = new GameManager(cfg, catalog);
            gm.NewGame();
            Assert.AreEqual(NewHome, gm.State.player.homeCityId);
            Assert.AreEqual(NewHome, gm.State.player.currentCityId);

            gm.AddIngredient("hot_sauce");
            gm.AddBottle(Slice.ProductBourbon, 1.0f);
            Assert.AreEqual(1, gm.StoryStepIndex, "setup");
            gm.Sell(FirstBottleBatch());
            Assert.AreEqual(2, gm.StoryStepIndex, "first_sale");
            gm.AddDirtyCash(100);
            Assert.AreEqual(3, gm.StoryStepIndex, "dirty_100");

            Assert.IsFalse(gm.TryRecruitWorker(Slice.Darlene).success, "the old literal id is not an underling in the renamed catalog");
            Assert.AreEqual(3, gm.StoryStepIndex);
            Assert.IsTrue(gm.TryRecruitWorker(NewWorker).success);
            Assert.AreEqual(4, gm.StoryStepIndex, "recruit_darlene follows the catalog's producing underling");
            Assert.AreEqual("assign_darlene", gm.StoryStep.Id);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.DinerAshford, 0).success);
            Assert.IsTrue(gm.TryAssignUnderling(NewWorker, NewHome).success);
            Assert.AreEqual(5, gm.StoryStepIndex, "assign_darlene follows the renamed city id");
            Assert.AreEqual("buy_spur", gm.StoryStep.Id);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            Assert.AreEqual(6, gm.StoryStepIndex, "buy_spur");
            Assert.AreEqual("first_launder", gm.StoryStep.Id);
        }

        [Test]
        public void Determinism_1000Ticks_StoryStateAndEventsIdentical()
        {
            List<int> indexesA = new List<int>();
            List<string> idsA = new List<string>();
            string snapshotA;
            GameManager gm = new GameManager(Slice.NewConfig(), Slice.BuildCatalog());
            using (EventRecorder rec = new EventRecorder())
            {
                gm.NewGame();
                gm.AddIngredient("hot_sauce");
                gm.AddBottle(Slice.ProductBourbon, 1.0f);
                gm.Sell(FirstBottleBatch());
                gm.AddDirtyCash(300);
                gm.TryBuyBusiness(Slice.SpurAshford, 0);
                gm.TryRecruitWorker(Slice.Darlene);
                gm.TryAssignUnderling(Slice.Darlene, Slice.Ashford);
                gm.AdvanceTicks(1000);
                indexesA.AddRange(rec.StoryStepIndexes);
                idsA.AddRange(rec.StoryStepIds);
                snapshotA = StateSnapshot.Dump(gm.State);
            }

            List<int> indexesB = new List<int>();
            List<string> idsB = new List<string>();
            string snapshotB;
            GameManager gm2 = new GameManager(Slice.NewConfig(), Slice.BuildCatalog());
            using (EventRecorder rec = new EventRecorder())
            {
                gm2.NewGame();
                gm2.AddIngredient("hot_sauce");
                gm2.AddBottle(Slice.ProductBourbon, 1.0f);
                gm2.Sell(FirstBottleBatch());
                gm2.AddDirtyCash(300);
                gm2.TryBuyBusiness(Slice.SpurAshford, 0);
                gm2.TryRecruitWorker(Slice.Darlene);
                gm2.TryAssignUnderling(Slice.Darlene, Slice.Ashford);
                gm2.AdvanceTicks(1000);
                indexesB.AddRange(rec.StoryStepIndexes);
                idsB.AddRange(rec.StoryStepIds);
                snapshotB = StateSnapshot.Dump(gm2.State);
            }

            Assert.AreEqual(snapshotA, snapshotB, "identical state after 1000 ticks (incl. storyStepIndex and totalLaundered)");
            Assert.AreEqual(indexesA.Count, indexesB.Count);
            Assert.AreEqual(idsA.Count, idsB.Count);
            for (int i = 0; i < indexesA.Count; i++)
            {
                Assert.AreEqual(indexesA[i], indexesB[i], "story event " + i + " index");
                Assert.AreEqual(idsA[i], idsB[i], "story event " + i + " id");
            }
            Assert.AreEqual(gm.StoryStepIndex, gm2.StoryStepIndex);
            Assert.AreEqual(1000L + 7L, gm.State.tickIndex);
            Assert.IsTrue(gm.State.player.storyStepIndex >= 3, "the story progressed during the run");
            Assert.IsTrue(gm.State.player.totalLaundered > 0L, "the Spur laundered during the run");
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Asserts the resting story step (index + its StoryRules.Steps[index].Id) and the story-event tally.</summary>
        private static void AssertStep(GameManager gm, EventRecorder rec, int expectedIndex, int expectedEventCount)
        {
            string expectedId = StoryRules.Steps[expectedIndex].Id;
            Assert.AreEqual(expectedIndex, gm.StoryStepIndex, "resting StoryStepIndex (expected " + expectedId + ")");
            Assert.AreEqual(expectedId, gm.StoryStep.Id, "resting StoryStep.Id");
            Assert.AreEqual(expectedEventCount, rec.StoryChangedCount, "OnStoryStepChanged count (at " + expectedId + ")");
            Assert.AreEqual(expectedIndex, rec.LastStoryIndex, "last story event index (at " + expectedId + ")");
            Assert.AreEqual(expectedId, rec.LastStoryStepId, "last story event step id (at " + expectedId + ")");
        }
    }
}
