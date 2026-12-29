using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    [TestFixture]
    public class SaveTests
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
        public void SchemaVersion_IsCurrentVersion()
        {
            Assert.AreEqual(13, SaveMigration.CurrentVersion);
            Assert.AreEqual(13, new WorldState().schemaVersion);
            Assert.AreEqual(13, GameManager.CreateNewState(_cfg, _catalog).schemaVersion);
        }

        [Test]
        public void SaveLoad_RoundTrip_IsDeepEqual()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);

            GameManager gm = Slice.NewGame(_cfg, _catalog);
            gm.TryBuyBusiness(Slice.SpurAshford, 0);
            gm.AdvanceTicks(3);
            gm.AddDirtyCash(120);
            gm.AddRespect(4);
            gm.TryRecruitWorker(Slice.Darlene);
            gm.AddHeat(Slice.Ashford, 12);

            Assert.IsFalse(saves.HasSave());
            Assert.IsTrue(saves.Save(gm.State));
            Assert.IsTrue(saves.HasSave());
            Assert.AreEqual(1, saves.SaveCount);
            Assert.IsTrue(store.Slots.ContainsKey(SaveSystem.DefaultSlot));

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(13, result.fromSchemaVersion);
            Assert.AreEqual(13, result.toSchemaVersion);
            Assert.IsNotNull(result.state);
            Assert.AreNotSame(gm.State, result.state);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state));
        }

        [Test]
        public void SaveLoad_RoundTrip_WithBottlesAndCrates_IsDeepEqual()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);

            // Darlene on the Spur: recruit, capture Ashford, assign; produce for 3 rollovers, collect, then produce once more.
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            Assert.IsTrue(gm.TryRecruitWorker(Slice.Darlene).success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.HqAshford, 0).success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.DinerAshford, 0).success);
            Assert.IsTrue(gm.TryAssignUnderling(Slice.Darlene, Slice.Ashford).success);
            gm.AdvanceTicks(17 + 24 + 24); // tick 72: crate holds 12
            Assert.AreEqual(12, gm.CrateBottleCount(Slice.Ashford));
            Assert.AreEqual(12, gm.CollectCrate(Slice.Ashford)); // carried 12 x 100
            BottleStock taken;
            Assert.IsTrue(gm.TryTakeBottle(out taken).success);  // carried 11 x 100 (plain: Darlene's base bottles)
            // A player-mixed bottle with a recipe: stored with its ingredient ids in ADDITION order
            // (order-sensitive mixing: [pickle_juice, hot_sauce] is kept as poured, not sorted).
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "pickle_juice", "hot_sauce" }, 0.8f)).success);
            gm.AdvanceTicks(24); // tick 96: crate 4 again; carried stays 12
            Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford));
            Assert.AreEqual(12, gm.BottleCount);
            Assert.AreEqual(2, gm.Bottles.Count);

            Assert.IsTrue(saves.Save(gm.State));
            string text = store.Slots[SaveSystem.DefaultSlot];
            Assert.IsTrue(text.Contains("\"bottles\":["), "bottles field missing from save text");
            Assert.IsTrue(text.Contains("\"crate\":["), "crate field missing from save text");
            Assert.IsTrue(text.Contains("\"qualityPercent\":"), "qualityPercent missing from save text");
            Assert.IsTrue(text.Contains("\"ingredientIds\":[\"pickle_juice\",\"hot_sauce\"]"), "recipe ingredientIds missing from save text (addition order preserved)");

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated); // additive schemaVersion-1 field: no version bump
            Assert.AreEqual(13, result.toSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state));
            Assert.AreEqual(2, result.state.player.bottles.Count);
            Assert.AreEqual(11, result.state.player.bottles[0].count);
            Assert.AreEqual(100, result.state.player.bottles[0].qualityPercent);
            Assert.AreEqual(0, result.state.player.bottles[0].ingredientIds.Count);
            Assert.AreEqual(80, result.state.player.bottles[1].qualityPercent);
            Assert.AreEqual(2, result.state.player.bottles[1].ingredientIds.Count);
            Assert.AreEqual("pickle_juice", result.state.player.bottles[1].ingredientIds[0]); // addition order survives save/load
            Assert.AreEqual("hot_sauce", result.state.player.bottles[1].ingredientIds[1]);
            Assert.AreEqual(4, result.state.FindCity(Slice.Ashford).crate[0].count);
            Assert.AreEqual(100, result.state.FindCity(Slice.Ashford).crate[0].qualityPercent);
            Assert.AreEqual(0, result.state.FindCity(Slice.Ashford).crate[0].ingredientIds.Count);
        }

        [Test]
        public void SaveLoad_RoundTrip_WithWonOutcome_IsDeepEqual()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            gm.AddCleanCash(950);
            gm.AdvanceTicks(159); // -> tick 166: tribute paid -> Won
            Assert.AreEqual(RunOutcomes.Won, gm.State.player.runOutcome);

            Assert.IsTrue(saves.Save(gm.State), saves.LastError);
            string text = store.Slots[SaveSystem.DefaultSlot];
            Assert.IsTrue(text.Contains("\"runOutcome\":\"Won\""), "runOutcome missing from save text");
            Assert.IsTrue(text.Contains("\"runOutcomeReason\":\"" + RunStateRules.WinReasonTribute + "\""), "runOutcomeReason missing from save text");

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated); // additive schemaVersion-1 fields: no version bump
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state));
            Assert.AreEqual(RunOutcomes.Won, result.state.player.runOutcome);
            Assert.AreEqual(RunStateRules.WinReasonTribute, result.state.player.runOutcomeReason);
        }

        [Test]
        public void SaveLoad_RoundTrip_WithIngredients_IsDeepEqual()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            Assert.IsTrue(gm.AddIngredient("hot_sauce", 4).success);
            Assert.IsTrue(gm.AddIngredient("pickle_juice", 2).success);
            Assert.IsTrue(gm.AddIngredient("energy_drink", 1).success);

            Assert.IsTrue(saves.Save(gm.State), saves.LastError);
            string text = store.Slots[SaveSystem.DefaultSlot];
            Assert.IsTrue(text.Contains("\"ingredients\":[{\"ingredientId\":\"hot_sauce\",\"count\":4}"), "ingredients list missing from save text");

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated); // additive schemaVersion-1 field: no version bump
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state));
            Assert.AreEqual(3, result.state.player.ingredients.Count);
            Assert.AreEqual("hot_sauce", result.state.player.ingredients[0].ingredientId);
            Assert.AreEqual(4, result.state.player.ingredients[0].count);
            Assert.AreEqual(2, result.state.player.ingredients[1].count);
            Assert.AreEqual(1, result.state.player.ingredients[2].count);
        }

        [Test]
        public void Load_LegacySaveWithoutIngredientField_NormalisesToEmptyList()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            Assert.IsTrue(saves.Save(gm.State), saves.LastError);
            string text = store.Slots[SaveSystem.DefaultSlot];
            Assert.IsTrue(text.Contains(",\"ingredients\":[]"), "test setup: expected empty ingredients list in text");
            string legacy = text.Replace(",\"ingredients\":[]", "");
            Assert.IsFalse(legacy.Contains("\"ingredients\""), "test setup: ingredients key not removed");
            store.Slots[SaveSystem.DefaultSlot] = legacy;

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.IsNotNull(result.state.player.ingredients);
            Assert.AreEqual(0, result.state.player.ingredients.Count);
        }

        [Test]
        public void Normalise_RepairsIngredientList()
        {
            WorldState state = new WorldState();
            state.player = new PlayerProgress();
            state.player.ingredients = new List<IngredientStock>
            {
                null,
                new IngredientStock("hot_sauce", 2),
                new IngredientStock("hot_sauce", 3),
                new IngredientStock("pickle_juice", 0),
                new IngredientStock("", 9),
                new IngredientStock("chili_honey", -1)
            };

            SaveMigration.Normalise(state);

            Assert.AreEqual(1, state.player.ingredients.Count);
            Assert.AreEqual("hot_sauce", state.player.ingredients[0].ingredientId);
            Assert.AreEqual(5, state.player.ingredients[0].count);
        }

        [Test]
        public void Load_LegacySaveWithoutOutcomeFields_NormalisesToInProgress()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            Assert.IsTrue(saves.Save(gm.State), saves.LastError);
            string text = store.Slots[SaveSystem.DefaultSlot];
            Assert.IsTrue(text.Contains(",\"runOutcome\":\"InProgress\",\"runOutcomeReason\":\"\""), "test setup: expected outcome keys in text");
            string legacy = text.Replace(",\"runOutcome\":\"InProgress\",\"runOutcomeReason\":\"\"", "");
            Assert.IsFalse(legacy.Contains("runOutcome"), "test setup: outcome keys not removed");
            store.Slots[SaveSystem.DefaultSlot] = legacy;

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(RunOutcomes.InProgress, result.state.player.runOutcome);
            Assert.AreEqual("", result.state.player.runOutcomeReason);
            Assert.IsFalse(RunOutcomes.IsOver(result.state.player.runOutcome));
        }

        [Test]
        public void Normalise_RepairsOutcomeFields()
        {
            WorldState state = new WorldState();
            state.player = new PlayerProgress { runOutcome = null, runOutcomeReason = null };
            SaveMigration.Normalise(state);
            Assert.AreEqual(RunOutcomes.InProgress, state.player.runOutcome);
            Assert.AreEqual("", state.player.runOutcomeReason);

            state.player.runOutcome = "Bogus";
            state.player.runOutcomeReason = "leftover";
            SaveMigration.Normalise(state);
            Assert.AreEqual(RunOutcomes.InProgress, state.player.runOutcome);
            Assert.AreEqual("", state.player.runOutcomeReason); // InProgress never carries a reason

            state.player.runOutcome = RunOutcomes.Lost;
            state.player.runOutcomeReason = null;
            SaveMigration.Normalise(state);
            Assert.AreEqual(RunOutcomes.Lost, state.player.runOutcome);
            Assert.AreEqual("", state.player.runOutcomeReason);

            state.player.runOutcome = RunOutcomes.Won;
            state.player.runOutcomeReason = RunStateRules.WinReasonTribute;
            SaveMigration.Normalise(state);
            Assert.AreEqual(RunOutcomes.Won, state.player.runOutcome);
            Assert.AreEqual(RunStateRules.WinReasonTribute, state.player.runOutcomeReason);
        }

        [Test]
        public void Load_LegacySaveWithoutBottleFields_NormalisesToEmptyLists()
        {
            // Older schemaVersion-1 saves predate the additive "bottles" / "crate" fields: remove the
            // keys from the real JSON text and prove the load path fills them with empty lists.
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            Assert.IsTrue(saves.Save(gm.State));
            string text = store.Slots[SaveSystem.DefaultSlot];
            Assert.IsTrue(text.Contains(",\"bottles\":[]"), "test setup: expected empty bottles list in text");
            string legacy = text.Replace(",\"bottles\":[]", "").Replace(",\"crate\":[]", "");
            Assert.IsFalse(legacy.Contains("\"bottles\""), "test setup: bottles key not removed");
            Assert.IsFalse(legacy.Contains("\"crate\""), "test setup: crate key not removed");
            store.Slots[SaveSystem.DefaultSlot] = legacy;

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(13, result.state.schemaVersion);
            Assert.IsNotNull(result.state.player.bottles);
            Assert.AreEqual(0, result.state.player.bottles.Count);
            for (int i = 0; i < result.state.cities.Count; i++)
            {
                Assert.IsNotNull(result.state.cities[i].crate);
                Assert.AreEqual(0, result.state.cities[i].crate.Count);
            }
        }

        [Test]
        public void Normalise_FillsBottleLists_AndRepairsStacks()
        {
            WorldState state = new WorldState();
            state.player = new PlayerProgress();
            state.player.bottles = null;
            CityState city = new CityState { cityId = Slice.Ashford, crate = null };
            state.cities = new List<CityState> { city };

            SaveMigration.Normalise(state);
            Assert.IsNotNull(state.player.bottles);
            Assert.IsNotNull(city.crate);
            Assert.AreEqual(0, state.player.bottles.Count);
            Assert.AreEqual(0, city.crate.Count);

            state.player.bottles = new List<BottleStock>
            {
                null,
                new BottleStock(null, 100, 2),
                new BottleStock(null, 100, 3)
            };
            city.crate = new List<BottleStock> { new BottleStock(Slice.ProductBourbon, 80, -5) };
            SaveMigration.Normalise(state);
            Assert.AreEqual(1, state.player.bottles.Count);
            Assert.AreEqual("", state.player.bottles[0].productId);
            Assert.AreEqual(5, state.player.bottles[0].count);
            Assert.AreEqual(0, city.crate.Count);
        }

        [Test]
        public void Load_MissingSlot_FailsGracefully()
        {
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), new MemorySaveStore());
            Assert.IsFalse(saves.HasSave());
            SaveLoadResult result = saves.Load();
            Assert.IsFalse(result.success);
            Assert.IsNull(result.state);
            Assert.IsTrue(result.error.Contains("no save"), result.error);
            Assert.AreEqual(0, saves.LoadCount);
        }

        [Test]
        public void Load_CorruptData_FailsGracefully()
        {
            MemorySaveStore store = new MemorySaveStore();
            store.Slots[SaveSystem.DefaultSlot] = "not json";
            FakeStateSerializer serializer = new FakeStateSerializer(); // no last state -> returns null
            SaveSystem saves = new SaveSystem(serializer, store);
            SaveLoadResult result = saves.Load();
            Assert.IsFalse(result.success);
            Assert.IsNull(result.state);
            Assert.IsTrue(result.error.Contains("deserialised"), result.error);

            store.Slots[SaveSystem.DefaultSlot] = "";
            SaveLoadResult empty = saves.Load();
            Assert.IsFalse(empty.success);
            Assert.IsTrue(empty.error.Contains("empty"), empty.error);
        }

        [Test]
        public void Save_WhenStoreThrows_ReturnsFalseWithLastError()
        {
            MemorySaveStore store = new MemorySaveStore();
            store.ThrowOnWrite = true;
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            Assert.IsFalse(saves.Save(state));
            Assert.AreEqual(0, saves.SaveCount);
            Assert.IsTrue(saves.LastError.Contains("disk full"), saves.LastError);
        }

        [Test]
        public void Autosave_WritesDefaultSlot()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            Assert.IsTrue(saves.Autosave(GameManager.CreateNewState(_cfg, _catalog)));
            Assert.IsTrue(store.Slots.ContainsKey(SaveSystem.DefaultSlot));
        }

        [Test]
        public void SaveToNamedSlot_DoesNotTouchDefaultSlot()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            Assert.IsTrue(saves.Save(GameManager.CreateNewState(_cfg, _catalog), "slot_b"));
            Assert.IsFalse(saves.HasSave());
            Assert.IsTrue(saves.HasSave("slot_b"));
            SaveLoadResult result = saves.Load("slot_b");
            Assert.IsTrue(result.success, result.error);
            Assert.IsTrue(saves.DeleteSave("slot_b"));
            Assert.IsFalse(saves.HasSave("slot_b"));
        }

        [Test]
        public void Migration_CurrentVersion_IsNoOp()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.tickIndex = 321;
            state.player.cleanCash = 1234;
            WorldState before = StateSnapshot.Clone(state);

            WorldState migrated = SaveMigration.Migrate(state);

            Assert.AreSame(state, migrated);
            Assert.AreEqual(13, migrated.schemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(before), StateSnapshot.Dump(migrated));
        }

        [Test]
        public void Migration_V2ToV3_AddsL810Defaults()
        {
            // A schemaVersion-2 save has no L8-L10 fields: nemeses, sitDown, shells, caseFile,
            // pendingStoryletId, storyletHistory, crisesResolved, finaleComplete.
            WorldState v2 = GameManager.CreateNewState(_cfg, _catalog);
            v2.schemaVersion = 2;
            v2.player.nemeses = null;
            v2.player.sitDown = null;
            v2.player.shells = null;
            v2.player.caseFile = null;
            v2.player.pendingStoryletId = null;
            v2.player.storyletHistory = null;
            v2.player.crisesResolved = -3;
            v2.player.finaleComplete = false;

            WorldState migrated = SaveMigration.Migrate(v2);

            Assert.AreEqual(13, migrated.schemaVersion);
            Assert.IsNotNull(migrated.player.nemeses);
            Assert.IsNotNull(migrated.player.sitDown);
            Assert.IsNotNull(migrated.player.shells);
            Assert.IsNotNull(migrated.player.caseFile);
            Assert.IsNotNull(migrated.player.storyletHistory);
            Assert.AreEqual("", migrated.player.pendingStoryletId);
            Assert.AreEqual(0, migrated.player.crisesResolved);
            Assert.IsFalse(migrated.player.finaleComplete);
        }

        [Test]
        public void Migration_V3ToV4_AddsCharacterDefaults()
        {
            // A schemaVersion-3 save predates character select: no characterId / unlockedCityIds /
            // rivalClaimants. Migrating to v4 defaults them (characterId "" = legacy run, no boon;
            // empty lists) and keeps the rest of the state intact.
            WorldState v3 = GameManager.CreateNewState(_cfg, _catalog);
            v3.schemaVersion = 3;
            v3.player.characterId = null;
            v3.player.unlockedCityIds = null;
            v3.player.rivalClaimants = null;
            v3.player.cleanCash = 777;
            v3.player.respect = 33;

            WorldState migrated = SaveMigration.Migrate(v3);

            Assert.AreEqual(SaveMigration.CurrentVersion, migrated.schemaVersion);
            Assert.AreEqual("", migrated.player.characterId);
            Assert.IsNotNull(migrated.player.unlockedCityIds);
            Assert.AreEqual(0, migrated.player.unlockedCityIds.Count);
            Assert.IsNotNull(migrated.player.rivalClaimants);
            Assert.AreEqual(0, migrated.player.rivalClaimants.Count);
            Assert.AreEqual(777, migrated.player.cleanCash);
            Assert.AreEqual(33, migrated.player.respect);
        }

        [Test]
        public void Migration_V4ToV5_AddsWaveADefaults()
        {
            // A schemaVersion-4 save predates Wave A: no stashes, no waste/care on businesses.
            // Migrating to v5 defaults them (empty stash list, waste 0, care back to 100).
            WorldState v4 = GameManager.CreateNewState(_cfg, _catalog);
            v4.schemaVersion = 4;
            v4.player.stashes = null;
            for (int c = 0; c < v4.cities.Count; c++)
            {
                for (int b = 0; b < v4.cities[c].businesses.Count; b++)
                {
                    v4.cities[c].businesses[b].waste = 0;
                    v4.cities[c].businesses[b].care = 0; // missing key -> 0 in an old save
                }
            }

            WorldState migrated = SaveMigration.Migrate(v4);

            Assert.AreEqual(SaveMigration.CurrentVersion, migrated.schemaVersion);
            Assert.IsNotNull(migrated.player.stashes);
            Assert.AreEqual(0, migrated.player.stashes.Count);
            Assert.AreEqual(0, migrated.cities[0].businesses[0].waste);
            Assert.AreEqual(100, migrated.cities[0].businesses[0].care, "an old save with no waste repairs care to the max");
        }

        [Test]
        public void Migration_V5ToV6_AddsProductionSlots()
        {
            // A schemaVersion-5 save predates Wave A2: no BusinessState.productionSlots.
            WorldState v5 = GameManager.CreateNewState(_cfg, _catalog);
            v5.schemaVersion = 5;
            for (int c = 0; c < v5.cities.Count; c++)
            {
                for (int b = 0; b < v5.cities[c].businesses.Count; b++)
                {
                    v5.cities[c].businesses[b].productionSlots = null;
                }
            }

            WorldState migrated = SaveMigration.Migrate(v5);

            Assert.AreEqual(SaveMigration.CurrentVersion, migrated.schemaVersion);
            for (int c = 0; c < migrated.cities.Count; c++)
            {
                for (int b = 0; b < migrated.cities[c].businesses.Count; b++)
                {
                    Assert.IsNotNull(migrated.cities[c].businesses[b].productionSlots);
                    Assert.AreEqual(0, migrated.cities[c].businesses[b].productionSlots.Count);
                }
            }
        }

        [Test]
        public void Migration_V6ToV7_AddsWaveBDefaults()
        {
            // A schemaVersion-6 save predates Wave B: no dealOffers / pendingDeals / regulars /
            // city preferences. Migrating to v7 defaults them to empty lists.
            WorldState v6 = GameManager.CreateNewState(_cfg, _catalog);
            v6.schemaVersion = 6;
            v6.player.dealOffers = null;
            v6.player.pendingDeals = null;
            v6.player.regulars = null;
            for (int c = 0; c < v6.cities.Count; c++) v6.cities[c].preferences = null;

            WorldState migrated = SaveMigration.Migrate(v6);

            Assert.AreEqual(SaveMigration.CurrentVersion, migrated.schemaVersion);
            Assert.IsNotNull(migrated.player.dealOffers);
            Assert.AreEqual(0, migrated.player.dealOffers.Count);
            Assert.IsNotNull(migrated.player.pendingDeals);
            Assert.AreEqual(0, migrated.player.pendingDeals.Count);
            Assert.IsNotNull(migrated.player.regulars);
            Assert.AreEqual(0, migrated.player.regulars.Count);
            Assert.IsNotNull(migrated.cities[0].preferences);
            Assert.AreEqual(0, migrated.cities[0].preferences.Count);
        }

        [Test]
        public void Migration_V7ToV8_AddsStaffRoster()
        {
            // A schemaVersion-7 save predates Wave C: no PlayerProgress.staff.
            WorldState v7 = GameManager.CreateNewState(_cfg, _catalog);
            v7.schemaVersion = 7;
            v7.player.staff = null;

            WorldState migrated = SaveMigration.Migrate(v7);

            Assert.AreEqual(SaveMigration.CurrentVersion, migrated.schemaVersion);
            Assert.IsNotNull(migrated.player.staff);
            Assert.AreEqual(0, migrated.player.staff.Count);
        }

        [Test]
        public void Migration_V8ToV9_AddsContainersAndLooseTierDefaults()
        {
            // A schemaVersion-8 save predates Wave D: no PlayerProgress.containers, bottles have no
            // packageTier (default loose) and stash / staff have no containerId.
            WorldState v8 = GameManager.CreateNewState(_cfg, _catalog);
            v8.schemaVersion = 8;
            v8.player.containers = null;
            v8.player.bottles.Add(new BottleStock(Slice.ProductBourbon, 100, 2));
            v8.player.stashes.Add(new StashState { id = "stash_1", kind = StashKinds.Room, cityId = Slice.Ashford, capacity = 12 });

            WorldState migrated = SaveMigration.Migrate(v8);

            Assert.AreEqual(SaveMigration.CurrentVersion, migrated.schemaVersion);
            Assert.IsNotNull(migrated.player.containers);
            Assert.AreEqual(0, migrated.player.containers.Count);
            Assert.AreEqual(PackageTiers.Loose, migrated.player.bottles[0].packageTier, "old bottles default to loose");
            Assert.AreEqual("", migrated.player.stashes[0].containerId, "old stashes have no mirror container");
        }

        [Test]
        public void Migration_V12ToV13_AddsReturnTrackAndContactsDefaults()
        {
            // A schemaVersion-12 save predates the Phase 3 Return track + contacts dossier.
            WorldState v12 = GameManager.CreateNewState(_cfg, _catalog);
            v12.schemaVersion = 12;
            v12.player.returnTrack = null;
            v12.contacts = null;

            WorldState migrated = SaveMigration.Migrate(v12);

            Assert.AreEqual(13, migrated.schemaVersion);
            Assert.IsNotNull(migrated.player.returnTrack);
            Assert.IsNotNull(migrated.player.returnTrack.fragments);
            Assert.IsNotNull(migrated.player.returnTrack.proofs);
            Assert.IsNotNull(migrated.player.returnTrack.witnessedHeads);
            Assert.IsNotNull(migrated.player.returnTrack.forcedHeads);
            Assert.IsNotNull(migrated.player.returnTrack.leverageTokens);
            Assert.IsNotNull(migrated.contacts);
            Assert.AreEqual(0, migrated.contacts.Count);
        }

        [Test]
        public void Migration_V11ToV12_AddsTributeDefaultsAndEmptyVehicleList()
        {
            // A schemaVersion-11 save predates vehicles + the tribute decision fields.
            WorldState v11 = GameManager.CreateNewState(_cfg, _catalog);
            v11.schemaVersion = 11;
            v11.vehicles = null;
            v11.player.tributeSettledTick = -5;
            v11.player.tributeStallDueTick = -2;

            WorldState migrated = SaveMigration.Migrate(v11);

            Assert.AreEqual(13, migrated.schemaVersion);
            Assert.IsNotNull(migrated.vehicles);
            Assert.AreEqual(0, migrated.vehicles.Count);
            Assert.AreEqual(0L, migrated.player.tributeSettledTick);
            Assert.AreEqual(0L, migrated.player.tributeStallDueTick);
        }

        [Test]
        public void Migration_V10ToV11_AddsBankDefaults()
        {
            // A schemaVersion-10 save predates Wave F: bank fields deserialise to 0.
            WorldState v10 = GameManager.CreateNewState(_cfg, _catalog);
            v10.schemaVersion = 10;
            v10.player.bankBalance = -5;
            v10.player.bankInterestPaid = -3;

            WorldState migrated = SaveMigration.Migrate(v10);

            Assert.AreEqual(13, migrated.schemaVersion);
            Assert.AreEqual(0, migrated.player.bankBalance);
            Assert.AreEqual(0, migrated.player.bankInterestPaid);
        }

        [Test]
        public void Migration_V9ToV10_AddsInvestigationDefaults()
        {
            // A schemaVersion-9 save predates Wave E: investigation fields deserialise to "" / 0.
            WorldState v9 = GameManager.CreateNewState(_cfg, _catalog);
            v9.schemaVersion = 9;
            v9.player.investigationState = "";
            v9.player.investigationHeat = -5;
            v9.player.wantedUntilTick = -2;
            v9.player.lastFriskTick = -3;

            WorldState migrated = SaveMigration.Migrate(v9);

            Assert.AreEqual(13, migrated.schemaVersion);
            Assert.AreEqual(InvestigationStates.Clear, migrated.player.investigationState);
            Assert.AreEqual(0, migrated.player.investigationHeat);
            Assert.AreEqual(0, migrated.player.wantedUntilTick);
            Assert.AreEqual(0, migrated.player.lastFriskTick);
        }

        [Test]
        public void Migration_V1ToV2_AddsL57Defaults()
        {
            // A schemaVersion-1 save: no auditHeat / marketDemand / districtTurf / pillars / L5-L7
            // player fields. Migrating steps it forward to 2 and fills the structural defaults.
            WorldState v1 = GameManager.CreateNewState(_cfg, _catalog);
            v1.schemaVersion = 1;
            v1.player.lieutenants = null;
            v1.player.convoys = null;
            v1.player.quests = null;
            v1.player.pendingCrisisId = null;
            v1.player.unitsSold = -5;
            v1.player.totalDirtyEarned = -1;
            v1.cities[0].auditHeat = 0;
            v1.cities[0].marketDemand = null;
            v1.cities[0].districtTurf = null;
            v1.cities[0].pillars = null;
            v1.cities[0].businesses[0].labLevel = 0;

            WorldState migrated = SaveMigration.Migrate(v1);

            Assert.AreEqual(13, migrated.schemaVersion);
            Assert.IsNotNull(migrated.player.lieutenants);
            Assert.IsNotNull(migrated.player.convoys);
            Assert.IsNotNull(migrated.player.quests);
            Assert.AreEqual("", migrated.player.pendingCrisisId);
            Assert.AreEqual(0L, migrated.player.unitsSold);
            Assert.AreEqual(0L, migrated.player.totalDirtyEarned);
            Assert.IsNotNull(migrated.cities[0].marketDemand);
            Assert.IsNotNull(migrated.cities[0].districtTurf);
            Assert.AreEqual(4, migrated.cities[0].pillars.Count, "migration seeds the four civic pillars");
            Assert.AreEqual(0, migrated.cities[0].businesses[0].labLevel);
        }

        [Test]
        public void Migration_V0ToV1_FixesLegacyShape()
        {
            // Simulate a pre-versioning save: schemaVersion 0, level 0, null lists, 60 log events.
            WorldState legacy = new WorldState();
            legacy.schemaVersion = 0;
            legacy.tickIndex = 40;
            legacy.player = new PlayerProgress { level = 0, xp = 0, respect = 10, cleanCash = 75, dirtyCash = 20, homeCityId = Slice.Ashford };
            legacy.player.underlings = null;
            legacy.player.discoveredRecipeIds = null;
            legacy.player.capturedCityIds = null;
            legacy.cities = null;
            legacy.log = new List<WorldEvent>();
            for (int i = 0; i < 60; i++) legacy.log.Add(new WorldEvent(i, Slice.Ashford, "test", "", "", "event " + i));

            WorldState migrated = SaveMigration.Migrate(legacy);

            Assert.AreEqual(13, migrated.schemaVersion);
            Assert.AreEqual(1, migrated.player.level);
            Assert.IsNotNull(migrated.player.underlings);
            Assert.IsNotNull(migrated.player.discoveredRecipeIds);
            Assert.IsNotNull(migrated.player.capturedCityIds);
            Assert.IsNotNull(migrated.cities);
            Assert.AreEqual(50, migrated.log.Count);
            Assert.AreEqual("event 10", migrated.log[0].summary); // newest 50 kept
            Assert.AreEqual("event 59", migrated.log[49].summary);
            Assert.AreEqual(75, migrated.player.cleanCash);
        }

        [Test]
        public void SaveSystem_Load_AppliesMigrationFromOlderVersion()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);

            GameManager gm = Slice.NewGame(_cfg, _catalog);
            gm.AdvanceTicks(2);
            Assert.IsTrue(saves.Save(gm.State));

            serializer.PostCloneHook = delegate (WorldState s)
            {
                s.schemaVersion = 0;
                s.player.level = 0;
                s.log = null;
            };

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsTrue(result.migrated);
            Assert.AreEqual(0, result.fromSchemaVersion);
            Assert.AreEqual(13, result.toSchemaVersion);
            Assert.AreEqual(13, result.state.schemaVersion);
            Assert.AreEqual(1, result.state.player.level);
            Assert.IsNotNull(result.state.log);
        }

        [Test]
        public void SaveSystem_Load_RejectsFutureSchemaVersion()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            Assert.IsTrue(saves.Save(gm.State));

            serializer.PostCloneHook = delegate (WorldState s) { s.schemaVersion = 99; };
            SaveLoadResult result = saves.Load();
            Assert.IsFalse(result.success);
            Assert.IsNull(result.state);
            Assert.IsTrue(result.error.Contains("newer"), result.error);
            Assert.AreEqual(0, saves.LoadCount);

            NotSupportedException ex = Assert.Throws<NotSupportedException>(delegate
            {
                WorldState future = new WorldState { schemaVersion = SaveMigration.CurrentVersion + 1 };
                SaveMigration.Migrate(future);
            });
            Assert.IsTrue(ex.Message.Contains("newer"), ex.Message);
        }

        [Test]
        public void Normalise_RepairsNullsAndNegatives()
        {
            WorldState state = new WorldState();
            state.player = null;
            state.cities = null;
            state.log = null;
            state.tickIndex = -5;
            state.lastSimUtc = -1;

            SaveMigration.Normalise(state);

            Assert.IsNotNull(state.player);
            Assert.IsNotNull(state.cities);
            Assert.IsNotNull(state.log);
            Assert.AreEqual(0L, state.tickIndex);
            Assert.AreEqual(0L, state.lastSimUtc);
            Assert.IsNotNull(state.player.underlings);
            Assert.IsNotNull(state.player.discoveredRecipeIds);

            WorldState state2 = new WorldState();
            state2.player = new PlayerProgress { cleanCash = -10, dirtyCash = -10, xp = -10, respect = -10, level = 0, strikes = -1 };
            state2.cities = new List<CityState> { null, new CityState { cityId = null, businesses = new List<BusinessState> { null, new BusinessState { siteId = null, stockpile = -3, integrity = -4 } } } };
            state2.log = new List<WorldEvent> { null, new WorldEvent { type = null } };
            SaveMigration.Normalise(state2);

            Assert.AreEqual(0, state2.player.cleanCash);
            Assert.AreEqual(0, state2.player.dirtyCash);
            Assert.AreEqual(0, state2.player.xp);
            Assert.AreEqual(0, state2.player.respect);
            Assert.AreEqual(1, state2.player.level);
            Assert.AreEqual(0, state2.player.strikes);
            Assert.IsNotNull(state2.cities[0]);
            Assert.IsNotNull(state2.cities[1].businesses[0]);
            Assert.AreEqual(0, state2.cities[1].businesses[1].stockpile);
            Assert.AreEqual(0, state2.cities[1].businesses[1].integrity);
            Assert.AreEqual(1, state2.log.Count);
            Assert.AreEqual("", state2.log[0].type);
        }

        [Test]
        public void SaveLoad_RoundTrip_WithStoryProgress_IsDeepEqual()
        {
            // T-050: storyStepIndex + totalLaundered are additive schemaVersion-1 fields and round-trip.
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);

            GameManager gm = Slice.NewGame(_cfg, _catalog);
            gm.TryBuyBusiness(Slice.SpurAshford, 0);
            gm.AddDirtyCash(120);
            gm.AdvanceTicks(17); // tick 24 rollover: the Spur launders 120 -> totalLaundered 120
            Assert.AreEqual(120L, gm.State.player.totalLaundered);
            gm.State.player.storyStepIndex = 6; // e.g. reached first_launder

            Assert.IsTrue(saves.Save(gm.State));
            string text = store.Slots[SaveSystem.DefaultSlot];
            Assert.IsTrue(text.Contains("\"storyStepIndex\":6"), "storyStepIndex missing from save text");
            Assert.IsTrue(text.Contains("\"totalLaundered\":120"), "totalLaundered missing from save text");

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated); // additive schemaVersion-1 fields: no version bump
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state));
            Assert.AreEqual(6, result.state.player.storyStepIndex);
            Assert.AreEqual(120L, result.state.player.totalLaundered);
        }

        [Test]
        public void Load_LegacySaveWithoutStoryFields_DefaultsToStepZeroAndZeroLaundered()
        {
            // Older schemaVersion-1 saves predate the additive story fields: remove the keys from
            // the real JSON text and prove the load path leaves them at 0 / 0L (defaults).
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            Assert.IsTrue(saves.Save(gm.State));
            string text = store.Slots[SaveSystem.DefaultSlot];
            Assert.IsTrue(text.Contains(",\"storyStepIndex\":0,\"totalLaundered\":0"), "test setup: expected story keys in text");
            string legacy = text.Replace(",\"storyStepIndex\":0,\"totalLaundered\":0", "");
            Assert.IsFalse(legacy.Contains("storyStepIndex"), "test setup: storyStepIndex key not removed");
            Assert.IsFalse(legacy.Contains("totalLaundered"), "test setup: totalLaundered key not removed");
            store.Slots[SaveSystem.DefaultSlot] = legacy;

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(13, result.state.schemaVersion);
            Assert.AreEqual(0, result.state.player.storyStepIndex);
            Assert.AreEqual(0L, result.state.player.totalLaundered);
        }

        [Test]
        public void Normalise_ClampsStoryStepIndex_AndRepairsTotalLaundered()
        {
            WorldState state = new WorldState { player = new PlayerProgress { storyStepIndex = -3, totalLaundered = -10 } };
            SaveMigration.Normalise(state);
            Assert.AreEqual(0, state.player.storyStepIndex);
            Assert.AreEqual(0L, state.player.totalLaundered);

            state.player.storyStepIndex = 99;
            state.player.totalLaundered = 250L;
            SaveMigration.Normalise(state);
            Assert.AreEqual(StoryRules.MaxStepIndex, state.player.storyStepIndex);
            Assert.AreEqual(12, state.player.storyStepIndex);
            Assert.AreEqual(250L, state.player.totalLaundered);

            state.player.storyStepIndex = 12;
            SaveMigration.Normalise(state);
            Assert.AreEqual(12, state.player.storyStepIndex); // the CH 7 teaser index is the ceiling
        }

        [Test]
        public void SaveLoad_RoundTrip_WithCrewFields_IsDeepEqual()
        {
            // L2: loyalty / wagePerDay / daysUnpaid are additive schemaVersion-1 fields and round-trip.
            _catalog.FindUnderlink(Slice.Darlene).wagePerDay = 15;
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);

            GameManager gm = Slice.NewGame(_cfg, _catalog);
            Assert.IsTrue(gm.TryRecruitWorker(Slice.Darlene).success);
            UnderlingAssignment hired = gm.FindAssignment(Slice.Darlene);
            Assert.AreEqual(60, hired.loyalty);
            Assert.AreEqual(15, hired.wagePerDay);
            Assert.AreEqual(0, hired.daysUnpaid);
            gm.AdvanceTicks(17); // tick 24 rollover: the $15 wage is paid from clean 50 -> 35, loyalty 61
            Assert.AreEqual(35, gm.State.player.cleanCash);
            Assert.AreEqual(61, hired.loyalty);
            gm.AddCleanCash(-35);
            gm.AdvanceTicks(24); // tick 48 rollover: unpaid -> loyalty 53, daysUnpaid 1
            Assert.AreEqual(53, hired.loyalty);
            Assert.AreEqual(1, hired.daysUnpaid);

            Assert.IsTrue(saves.Save(gm.State));
            string text = store.Slots[SaveSystem.DefaultSlot];
            Assert.IsTrue(text.Contains("\"loyalty\":53"), "loyalty missing from save text");
            Assert.IsTrue(text.Contains("\"wagePerDay\":15"), "wagePerDay missing from save text");
            Assert.IsTrue(text.Contains("\"daysUnpaid\":1"), "daysUnpaid missing from save text");

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated); // additive schemaVersion-1 fields: no version bump
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state));
            UnderlingAssignment loaded = result.state.player.underlings[0];
            Assert.AreEqual(53, loaded.loyalty);
            Assert.AreEqual(15, loaded.wagePerDay);
            Assert.AreEqual(1, loaded.daysUnpaid);
        }

        [Test]
        public void Load_LegacySaveWithoutCrewFields_DefaultsLoyalty60_Unpaid0_WageFromData()
        {
            _catalog.FindUnderlink(Slice.Darlene).wagePerDay = 15;
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            Assert.IsTrue(gm.TryRecruitWorker(Slice.Darlene).success);
            Assert.IsTrue(saves.Save(gm.State));
            string text = store.Slots[SaveSystem.DefaultSlot];
            Assert.IsTrue(text.Contains("\"loyalty\":60,\"wagePerDay\":15,\"daysUnpaid\":0"), "test setup: expected crew keys in text");
            string legacy = text.Replace(",\"loyalty\":60,\"wagePerDay\":15,\"daysUnpaid\":0", "");
            Assert.IsFalse(legacy.Contains("\"wagePerDay\":15"), "test setup: crew wagePerDay key not removed");
            Assert.IsFalse(legacy.Contains("\"daysUnpaid\""), "test setup: daysUnpaid key not removed");
            store.Slots[SaveSystem.DefaultSlot] = legacy;

            // Raw load: the deserialiser defaults are loyalty 60, wage 0, daysUnpaid 0 (Normalise keeps them).
            SaveLoadResult raw = saves.Load();
            Assert.IsTrue(raw.success, raw.error);
            Assert.IsFalse(raw.migrated);
            UnderlingAssignment loaded = raw.state.player.underlings[0];
            Assert.AreEqual(60, loaded.loyalty);
            Assert.AreEqual(0, loaded.wagePerDay);
            Assert.AreEqual(0, loaded.daysUnpaid);

            // GameManager.LoadGame fills the missing wage from UnderlinkData.wagePerDay (15).
            GameManager loadedGm = new GameManager(_cfg, _catalog, saves);
            SaveLoadResult viaGm = loadedGm.LoadGame();
            Assert.IsTrue(viaGm.success, viaGm.error);
            UnderlingAssignment crew = loadedGm.FindAssignment(Slice.Darlene);
            Assert.IsNotNull(crew);
            Assert.AreEqual(60, crew.loyalty);
            Assert.AreEqual(15, crew.wagePerDay, "missing crew wage is filled from the catalog data on load");
            Assert.AreEqual(0, crew.daysUnpaid);
            Assert.AreEqual(15, loadedGm.CrewWagesDue());
        }

        [Test]
        public void Normalise_RepairsCrewFields()
        {
            WorldState state = new WorldState();
            state.player = new PlayerProgress();
            state.player.underlings.Add(new UnderlingAssignment(Slice.Darlene, Slice.Ashford));
            state.player.underlings[0].loyalty = -5;
            state.player.underlings[0].wagePerDay = -2;
            state.player.underlings[0].daysUnpaid = -3;
            state.player.underlings.Add(null);

            SaveMigration.Normalise(state);

            Assert.AreEqual(2, state.player.underlings.Count);
            UnderlingAssignment a = state.player.underlings[0];
            Assert.AreEqual(0, a.loyalty);
            Assert.AreEqual(0, a.wagePerDay);
            Assert.AreEqual(0, a.daysUnpaid);
            Assert.IsNotNull(state.player.underlings[1]);
            Assert.AreEqual(60, state.player.underlings[1].loyalty, "a null entry normalises to a default crew record (loyalty 60)");

            a.loyalty = 999;
            a.wagePerDay = 20;
            a.daysUnpaid = 4;
            SaveMigration.Normalise(state);
            Assert.AreEqual(100, a.loyalty);
            Assert.AreEqual(20, a.wagePerDay);
            Assert.AreEqual(4, a.daysUnpaid);
        }

        [Test]
        public void EnsureCrewDefaults_AllZeroLegacyRecord_StartsAtDefaultLoyaltyAndDataWage()
        {
            // A pre-L2 save deserialised with no crew data at all (loyalty 0, wage 0, daysUnpaid 0).
            _catalog.FindUnderlink(Slice.Darlene).wagePerDay = 15;
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.underlings.Add(new UnderlingAssignment(Slice.Darlene, Slice.Ashford));
            state.player.underlings[0].loyalty = 0;
            state.player.underlings[0].wagePerDay = 0;
            state.player.underlings[0].daysUnpaid = 0;

            int repaired = CrewRules.EnsureDefaults(state, _cfg, _catalog);
            Assert.AreEqual(2, repaired, "wage + loyalty repaired");
            Assert.AreEqual(15, state.player.underlings[0].wagePerDay);
            Assert.AreEqual(60, state.player.underlings[0].loyalty);

            Assert.AreEqual(0, CrewRules.EnsureDefaults(state, _cfg, _catalog), "second pass is a no-op");

            // A legitimate zero-loyalty worker who has been unpaid is left alone.
            state.player.underlings[0].loyalty = 0;
            state.player.underlings[0].daysUnpaid = 1;
            state.player.underlings[0].wagePerDay = 0;
            CrewRules.EnsureDefaults(state, _cfg, _catalog);
            Assert.AreEqual(0, state.player.underlings[0].loyalty, "unpaid zero-loyalty crew is not reset");
            Assert.AreEqual(15, state.player.underlings[0].wagePerDay);
        }

        [Test]
        public void SaveLoad_RoundTrip_WithJailUntilTick_IsDeepEqual()
        {
            // L4 law v1: jailUntilTick is an additive schemaVersion-1 field and round-trips.
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);

            GameManager gm = Slice.NewGame(_cfg, _catalog);
            gm.State.player.jailUntilTick = 32;
            Assert.IsTrue(saves.Save(gm.State));
            string text = store.Slots[SaveSystem.DefaultSlot];
            Assert.IsTrue(text.Contains("\"jailUntilTick\":32"), "jailUntilTick missing from save text");

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated); // additive schemaVersion-1 field: no version bump
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state));
            Assert.AreEqual(32L, result.state.player.jailUntilTick);
        }

        [Test]
        public void Load_LegacySaveWithoutJailField_DefaultsToZero()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            Assert.IsTrue(saves.Save(gm.State));
            string text = store.Slots[SaveSystem.DefaultSlot];
            Assert.IsTrue(text.Contains(",\"jailUntilTick\":0"), "test setup: expected jailUntilTick key in text");
            string legacy = text.Replace(",\"jailUntilTick\":0", "");
            Assert.IsFalse(legacy.Contains("jailUntilTick"), "test setup: jailUntilTick key not removed");
            store.Slots[SaveSystem.DefaultSlot] = legacy;

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(0L, result.state.player.jailUntilTick, "an old save loads free");
            Assert.IsFalse(LawRules.IsJailed(result.state));
        }

        [Test]
        public void Normalise_RepairsJailUntilTick()
        {
            WorldState state = new WorldState { player = new PlayerProgress { jailUntilTick = -9 } };
            SaveMigration.Normalise(state);
            Assert.AreEqual(0L, state.player.jailUntilTick, "negative jailUntilTick normalises to 0");
            state.player.jailUntilTick = 40;
            SaveMigration.Normalise(state);
            Assert.AreEqual(40L, state.player.jailUntilTick, "a live sentence is kept");
        }

        [Test]
        public void SaveSystem_Constructor_RejectsNullArguments()
        {
            Assert.Throws<ArgumentNullException>(delegate { new SaveSystem(null, new MemorySaveStore()); });
            Assert.Throws<ArgumentNullException>(delegate { new SaveSystem(new FakeStateSerializer(), null); });
        }
    }
}
