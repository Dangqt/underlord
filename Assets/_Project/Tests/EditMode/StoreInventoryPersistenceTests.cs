using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;
using Underlord.Core.Tests;

namespace Underlord.Tests.EditMode
{
    /// <summary>
    /// Regression tests for store purchases staying in the player's inventory across the whole
    /// chain: buy -> State.player.bottles / State.player.ingredients (+ OnBottlesChanged /
    /// OnIngredientsChanged) -> SaveSystem round-trip (field-only JSON shape, the same shape
    /// JsonUtility writes) -> SaveMigration from an older schema -> SaveNow / NewGame / quit ->
    /// SaveSlotManager.LatestSlot / LoadGame.
    ///
    /// ROOT CAUSE COVERED: PauseMenuUI.QuitToTitle() saves the played run (SaveNow) and then calls
    /// GameManager.NewGame(); CoreHost.OnApplicationQuit() then calls Manager.SaveNow() on
    /// whatever State is current. That fresh NewGame state (empty inventory, starting cash) used
    /// to overwrite the just-saved run in the default slot, and TitleScreenUI/Continue then
    /// picked that slot (its header lastSimUtc is the quit time, newer than the last sleep
    /// autosave): every bought bottle/ingredient — and the whole run — was lost on the next
    /// launch. GameManager.SaveNow() now refuses to overwrite an existing save with a pristine
    /// NewGame state (GameManager.IsFreshNewGame).
    ///
    /// Engine-free fixture (compiled by Tools/CoreVerifier). The real UnityEngine serializer
    /// (JsonUtilitySerializer + FileSaveStore) is exercised in the UNITY_EDITOR block below,
    /// which Unity's EditMode Test Runner compiles and runs.
    /// </summary>
    [TestFixture]
    public class StoreInventoryPersistenceTests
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

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// The exact Core call sequence ShopCounterInteractable.BuyOffer / VendorScreenUI.BuyGeneric
        /// run per unit: capacity pre-checks, GameManager.TrySpend(cost) (dirty first, then clean),
        /// then AddBottle(productId, quality) or AddIngredient(id, 1); if Core still refuses, the
        /// exact dirty/clean split TrySpend took is refunded. Returns true when one unit was bought.
        /// </summary>
        private static bool BuyOne(GameManager gm, string id, bool isIngredient, float quality, int cost, out string error)
        {
            error = "";
            if (isIngredient)
            {
                int cap = gm.IngredientCapacityPerKind;
                if (cap > 0 && gm.GetIngredientCount(id) >= cap)
                {
                    error = "ingredient cap reached (" + cap + ") for '" + id + "'";
                    return false;
                }
            }
            else if (gm.BottleCount >= gm.BottleCapacity)
            {
                error = "bottle capacity reached (" + gm.BottleCapacity + ")";
                return false;
            }
            int dirtyBefore = gm.State.player.dirtyCash;
            int cleanBefore = gm.State.player.cleanCash;
            if (!gm.TrySpend(cost))
            {
                error = "not enough cash";
                return false;
            }
            CoreResult added = isIngredient ? gm.AddIngredient(id, 1) : gm.AddBottle(id, quality);
            if (added.success) return true;
            int paidDirty = dirtyBefore - gm.State.player.dirtyCash;
            int paidClean = cleanBefore - gm.State.player.cleanCash;
            if (paidDirty > 0) gm.AddDirtyCash(paidDirty);
            if (paidClean > 0) gm.AddCleanCash(paidClean);
            error = added.error ?? "add failed";
            return false;
        }

        /// <summary>Buys up to `count` units through the counter sequence, stopping at the first refusal (ShopCounterInteractable.BuyOffer).</summary>
        private static int BuyMany(GameManager gm, string id, bool isIngredient, float quality, int cost, int count, out string lastError)
        {
            lastError = "";
            int bought = 0;
            for (int i = 0; i < count; i++)
            {
                string error;
                if (!BuyOne(gm, id, isIngredient, quality, cost, out error)) { lastError = error; break; }
                bought++;
            }
            return bought;
        }

        // ------------------------------------------------------------------ (a) serializer round-trip

        [Test]
        public void WorldState_WithBottlesAndIngredients_SaveLoadRoundTrip_PreservesEverything()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer(); // TestJson: field-only JSON, same shape as JsonUtility
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = Slice.NewGame(_cfg, _catalog, saves);
            gm.AddDirtyCash(100);

            string error;
            Assert.AreEqual(3, BuyMany(gm, Slice.ProductBourbon, false, 1.0f, 10, 3, out error), "bought 3 plain base bottles: " + error);
            Assert.AreEqual(2, BuyMany(gm, "energy_drink", true, 0f, 3, 2, out error), "bought 2 energy_drink: " + error);
            Assert.AreEqual(1, BuyMany(gm, "hot_sauce", true, 0f, 2, 1, out error), "bought 1 hot_sauce: " + error);
            // a mixed bottle (recipe kept in pour order + Q80) must round-trip too
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce", "pickle_juice" }, 0.8f)).success, "mixed bottle added");
            Assert.AreEqual(4, gm.BottleCount, "4 bottles carried before save");
            Assert.AreEqual(3, gm.IngredientTotal, "3 mix-ins carried before save");
            Assert.AreEqual("energy_drink", gm.State.player.ingredients[0].ingredientId, "fixture order: energy_drink first");
            Assert.AreEqual(2, gm.State.player.ingredients[0].count, "fixture: 2 energy_drink");

            Assert.IsTrue(saves.Save(gm.State), "save: " + saves.LastError);
            string text = store.Slots[SaveSystem.DefaultSlot];
            Assert.IsTrue(text.Contains("\"bottles\":["), "save text carries player.bottles");
            Assert.IsTrue(text.Contains("\"ingredients\":["), "save text carries player.ingredients");
            Assert.IsTrue(text.Contains("\"ingredientId\":\"energy_drink\""), "save text carries the bought ingredient id");
            Assert.IsTrue(text.Contains("\"productId\":\"bourbon\""), "save text carries the bought bottle product id");
            Assert.IsTrue(text.Contains("\"qualityPercent\":80"), "save text carries the bottle quality percent");

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, "load: " + result.error);
            Assert.IsNotNull(result.state);
            WorldState back = result.state;

            Assert.AreEqual(4, BottleStocks.Total(back.player.bottles), "bottle units survived save/load");
            Assert.AreEqual(2, back.player.bottles.Count, "two stacks survived (plain Q100 + mixed Q80)");
            Assert.AreEqual(Slice.ProductBourbon, back.player.bottles[0].productId, "plain stack product id");
            Assert.AreEqual(100, back.player.bottles[0].qualityPercent, "plain stack quality");
            Assert.AreEqual(3, back.player.bottles[0].count, "plain stack count");
            Assert.AreEqual(0, back.player.bottles[0].ingredientIds.Count, "plain stack has no recipe");
            Assert.AreEqual(80, back.player.bottles[1].qualityPercent, "mixed stack quality");
            Assert.AreEqual(1, back.player.bottles[1].count, "mixed stack count");
            Assert.AreEqual(2, back.player.bottles[1].ingredientIds.Count, "mixed stack recipe kept");
            Assert.AreEqual("hot_sauce", back.player.bottles[1].ingredientIds[0], "recipe pour order kept (1)");
            Assert.AreEqual("pickle_juice", back.player.bottles[1].ingredientIds[1], "recipe pour order kept (2)");

            Assert.AreEqual(3, IngredientStocks.Total(back.player.ingredients), "ingredient units survived save/load");
            Assert.AreEqual(2, back.player.ingredients.Count, "two ingredient stacks survived");
            Assert.AreEqual("energy_drink", back.player.ingredients[0].ingredientId, "ingredient id (1)");
            Assert.AreEqual(2, back.player.ingredients[0].count, "ingredient count (1)");
            Assert.AreEqual("hot_sauce", back.player.ingredients[1].ingredientId, "ingredient id (2)");
            Assert.AreEqual(1, back.player.ingredients[1].count, "ingredient count (2)");
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(back), "deep-equal state after save/load");
        }

        // ------------------------------------------------------------------ (b) migration from an older schema

        [Test]
        public void SaveMigration_PreInventorySchema_WithBoughtInventory_PreservesBottlesAndIngredients()
        {
            int[] oldVersions = { 0, 1, 2, 5, 9, 12 };
            for (int i = 0; i < oldVersions.Length; i++)
            {
                int version = oldVersions[i];
                WorldState state = GameManager.CreateNewState(_cfg, _catalog);
                Assert.IsTrue(state.player.bottles != null && state.player.ingredients != null, "fresh lists");
                BottleStocks.Add(state.player.bottles, Slice.ProductBourbon, 100, 3);
                BottleStocks.Add(state.player.bottles, Slice.ProductBourbon, 80, 1);
                state.player.bottles[1].ingredientIds.Add("energy_drink");
                IngredientStocks.Add(state.player.ingredients, "energy_drink", 4);
                IngredientStocks.Add(state.player.ingredients, "hot_sauce", 1);
                state.schemaVersion = version;

                WorldState migrated = SaveMigration.Migrate(state);

                Assert.AreEqual(SaveMigration.CurrentVersion, migrated.schemaVersion, "v" + version + " migrated to current");
                Assert.AreEqual(4, BottleStocks.Total(migrated.player.bottles), "v" + version + ": bottle units kept");
                Assert.AreEqual(2, migrated.player.bottles.Count, "v" + version + ": bottle stacks kept");
                Assert.AreEqual(100, migrated.player.bottles[0].qualityPercent, "v" + version + ": quality kept");
                Assert.AreEqual(80, migrated.player.bottles[1].qualityPercent, "v" + version + ": mixed quality kept");
                Assert.AreEqual(1, migrated.player.bottles[1].ingredientIds.Count, "v" + version + ": recipe kept");
                Assert.AreEqual("energy_drink", migrated.player.bottles[1].ingredientIds[0], "v" + version + ": recipe id kept");
                Assert.AreEqual(5, IngredientStocks.Total(migrated.player.ingredients), "v" + version + ": ingredient units kept");
                Assert.AreEqual(4, IngredientStocks.CountOf(migrated.player.ingredients, "energy_drink"), "v" + version + ": energy_drink kept");
                Assert.AreEqual(1, IngredientStocks.CountOf(migrated.player.ingredients, "hot_sauce"), "v" + version + ": hot_sauce kept");
            }
        }

        [Test]
        public void SaveSystem_Load_OlderSchemaJson_WithInventory_KeepsBottlesAndIngredients()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = Slice.NewGame(_cfg, _catalog, saves);
            gm.AddDirtyCash(100);
            string error;
            Assert.AreEqual(2, BuyMany(gm, Slice.ProductBourbon, false, 1.0f, 10, 2, out error), "bought 2 bottles");
            Assert.AreEqual(1, BuyMany(gm, "chili_honey", true, 0f, 5, 1, out error), "bought 1 chili_honey");

            // Write the state as an older-schema save (v1 = pre-L5, before every later migration).
            gm.State.schemaVersion = 1;
            store.Slots[SaveSystem.DefaultSlot] = TestJson.Write(gm.State);

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, "legacy load: " + result.error);
            Assert.AreEqual(1, result.fromSchemaVersion, "loaded as schemaVersion 1");
            Assert.AreEqual(SaveMigration.CurrentVersion, result.toSchemaVersion, "migrated to current");
            Assert.IsTrue(result.migrated, "migration ran");
            Assert.AreEqual(2, BottleStocks.Total(result.state.player.bottles), "bottles kept through v1 migration");
            Assert.AreEqual(1, IngredientStocks.CountOf(result.state.player.ingredients, "chili_honey"), "ingredient kept through v1 migration");
        }

        [Test]
        public void BoughtInventory_SurvivesSleepAndTravel_AndIsInTheSavedSlot()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = Slice.NewGame(_cfg, _catalog, saves);
            gm.AddDirtyCash(100);

            string error;
            Assert.AreEqual(2, BuyMany(gm, Slice.ProductBourbon, false, 1.0f, 10, 2, out error), "bought 2 bottles: " + error);
            Assert.AreEqual(2, BuyMany(gm, "energy_drink", true, 0f, 3, 2, out error), "bought 2 energy_drink: " + error);
            Assert.AreEqual(1, BuyMany(gm, "pickle_juice", true, 0f, 1, 1, out error), "bought 1 pickle_juice: " + error);

            // Sleep: advances to 07:00 next day, writes the legacy slot + the autosave slot.
            int slept = gm.Sleep();
            Assert.IsTrue(slept > 0, "Sleep advanced ticks");
            Assert.AreEqual(2, gm.BottleCount, "bottles survived Sleep");
            Assert.AreEqual(2, gm.GetIngredientCount("energy_drink"), "energy_drink survived Sleep");
            Assert.AreEqual(1, gm.GetIngredientCount("pickle_juice"), "pickle_juice survived Sleep");
            SaveLoadResult afterSleep = saves.Load();
            Assert.IsTrue(afterSleep.success, "post-sleep save loads: " + afterSleep.error);
            Assert.AreEqual(2, BottleStocks.Total(afterSleep.state.player.bottles), "saved slot holds the bottles after Sleep");
            Assert.AreEqual(3, IngredientStocks.Total(afterSleep.state.player.ingredients), "saved slot holds the mix-ins after Sleep");
            SaveLoadResult auto = saves.Load(SaveSlotManager.AutosaveSlot);
            Assert.IsTrue(auto.success, "autosave slot loads: " + auto.error);
            Assert.AreEqual(2, BottleStocks.Total(auto.state.player.bottles), "autosave holds the bottles");
            Assert.AreEqual(3, IngredientStocks.Total(auto.state.player.ingredients), "autosave holds the mix-ins");

            // Travel: unlock-level 2 for City B, travel advances ticks + saves.
            gm.AddXp(ProgressionSystem.XpThresholdForLevel(2, _cfg));
            Assert.IsTrue(gm.State.player.level >= 2, "level 2 reached for travel");
            CoreResult travelled = gm.Travel(Slice.CityB);
            Assert.IsTrue(travelled.success, "travel: " + travelled.error);
            Assert.AreEqual(Slice.CityB, gm.State.player.currentCityId, "now in City B");
            Assert.AreEqual(2, gm.BottleCount, "bottles survived Travel");
            Assert.AreEqual(2, gm.GetIngredientCount("energy_drink"), "energy_drink survived Travel");
            Assert.AreEqual(1, gm.GetIngredientCount("pickle_juice"), "pickle_juice survived Travel");
            SaveLoadResult afterTravel = saves.Load();
            Assert.IsTrue(afterTravel.success, "post-travel save loads: " + afterTravel.error);
            Assert.AreEqual(Slice.CityB, afterTravel.state.player.currentCityId, "saved slot is in City B");
            Assert.AreEqual(2, BottleStocks.Total(afterTravel.state.player.bottles), "saved slot holds the bottles after Travel");
            Assert.AreEqual(3, IngredientStocks.Total(afterTravel.state.player.ingredients), "saved slot holds the mix-ins after Travel");

            // And loading the save into a fresh manager keeps everything (save+load).
            GameManager reloaded = new GameManager(_cfg, _catalog, new SaveSystem(serializer, store), null);
            SaveLoadResult load = reloaded.LoadGame();
            Assert.IsTrue(load.success, "load on a fresh manager: " + load.error);
            Assert.AreEqual(2, reloaded.BottleCount, "reloaded manager carries the bottles");
            Assert.AreEqual(2, reloaded.GetIngredientCount("energy_drink"), "reloaded manager carries energy_drink");
            Assert.AreEqual(1, reloaded.GetIngredientCount("pickle_juice"), "reloaded manager carries pickle_juice");
            Assert.IsFalse(reloaded.IsFreshNewGame, "loaded run is never pristine");
        }

        // ------------------------------------------------------------------ root cause: quit / NewGame must not clobber the save

        [Test]
        public void QuitToTitle_ThenApplicationQuit_KeepsBoughtInventory_OnNextLaunchAndContinue()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            long now = 1000000L;
            GameManager gm = new GameManager(_cfg, _catalog, saves, delegate { return now; });
            gm.NewGame();
            Assert.IsTrue(gm.IsFreshNewGame, "a brand-new run is pristine");

            // Play: buy a base bottle + an ingredient, sleep (autosave), wake, buy more.
            now += 40;
            gm.AdvanceTick();                                     // 08:00, shops open
            gm.AddDirtyCash(100);
            string error;
            Assert.AreEqual(1, BuyMany(gm, Slice.ProductBourbon, false, 1.0f, 10, 1, out error), "bought 1 bottle before sleep: " + error);
            Assert.AreEqual(2, BuyMany(gm, "energy_drink", true, 0f, 3, 2, out error), "bought 2 energy_drink before sleep: " + error);
            Assert.IsFalse(gm.IsFreshNewGame, "progress cleared the pristine flag");
            gm.Sleep();                                           // autosave (slot "autosave") at now
            now += 3600;
            gm.AdvanceTick();                                     // lastSimUtc advances
            Assert.AreEqual(1, BuyMany(gm, Slice.ProductBourbon, false, 1.0f, 10, 1, out error), "bought 1 bottle after sleep: " + error);
            Assert.AreEqual(1, BuyMany(gm, "hot_sauce", true, 0f, 2, 1, out error), "bought 1 hot_sauce after sleep: " + error);
            Assert.AreEqual(2, gm.BottleCount, "2 bottles carried");
            Assert.AreEqual(3, gm.IngredientTotal, "3 mix-ins carried");

            // PauseMenuUI.QuitToTitle(): best-effort SaveNow(), then NewGame() resets the in-memory run.
            Assert.IsTrue(gm.SaveNow(), "QuitToTitle saves the played run");
            int savesAfterQuitToTitle = saves.SaveCount;
            string savedText = store.Slots[Underlord.Core.SaveSystem.DefaultSlot];
            gm.NewGame();
            Assert.IsTrue(gm.IsFreshNewGame, "QuitToTitle left a pristine NewGame state");

            // CoreHost.OnApplicationQuit(): SaveNow() on whatever State is current.
            Assert.IsTrue(gm.SaveNow(), "application quit SaveNow reports success");
            Assert.AreEqual(savesAfterQuitToTitle, saves.SaveCount, "the pristine NewGame did NOT overwrite the save (no extra write)");
            Assert.AreEqual(savedText, store.Slots[Underlord.Core.SaveSystem.DefaultSlot], "default slot bytes untouched by the quit save");

            // Next launch: CoreHost.Start() loads the default slot; Title Continue picks LatestSlot().
            SaveLoadResult boot = gm.LoadGame();
            Assert.IsTrue(boot.success, "boot load: " + boot.error);
            Assert.AreEqual(2, BottleStocks.Total(boot.state.player.bottles), "boot load kept the bought bottles");
            Assert.AreEqual(3, IngredientStocks.Total(boot.state.player.ingredients), "boot load kept the bought mix-ins");
            Assert.AreEqual(2, IngredientStocks.CountOf(boot.state.player.ingredients, "energy_drink"), "boot load kept energy_drink");
            Assert.AreEqual(1, IngredientStocks.CountOf(boot.state.player.ingredients, "hot_sauce"), "boot load kept hot_sauce");

            string latest = gm.Slots.LatestSlot();
            Assert.AreEqual(Underlord.Core.SaveSystem.DefaultSlot, latest, "Continue picks the saved run (not the stale autosave)");
            SaveLoadResult cont = gm.LoadGame(latest);
            Assert.IsTrue(cont.success, "continue load: " + cont.error);
            Assert.AreEqual(2, BottleStocks.Total(cont.state.player.bottles), "Continue kept the bought bottles");
            Assert.AreEqual(3, IngredientStocks.Total(cont.state.player.ingredients), "Continue kept the bought mix-ins");
            Assert.IsFalse(gm.IsFreshNewGame, "a loaded state is never pristine");
        }

        [Test]
        public void SaveNow_PristineNewGame_WritesWhenNoSaveExists_AndSkipsOnlyWhenOneDoes()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = new GameManager(_cfg, _catalog, saves, delegate { return 5000L; });
            gm.NewGame();
            Assert.IsTrue(gm.IsFreshNewGame, "fresh after NewGame");

            Assert.IsTrue(gm.SaveNow(), "first-ever fresh run: nothing to protect, save written");
            Assert.AreEqual(1, saves.SaveCount, "write happened");
            Assert.IsTrue(store.Slots.ContainsKey(Underlord.Core.SaveSystem.DefaultSlot), "default slot written");
            string firstText = store.Slots[Underlord.Core.SaveSystem.DefaultSlot];

            // A pristine NewGame on top of an existing save must not clobber it.
            gm.NewGame();
            Assert.IsTrue(gm.IsFreshNewGame, "fresh again after NewGame");
            Assert.IsTrue(gm.SaveNow(), "pristine NewGame save reports success");
            Assert.AreEqual(1, saves.SaveCount, "no overwrite write");
            Assert.AreEqual(firstText, store.Slots[Underlord.Core.SaveSystem.DefaultSlot], "existing save bytes untouched");

            // Once anything progresses, SaveNow writes again.
            gm.AddIngredient("energy_drink", 1);
            Assert.IsFalse(gm.IsFreshNewGame, "buying cleared the pristine flag");
            Assert.IsTrue(gm.SaveNow(), "progress save written");
            Assert.AreEqual(2, saves.SaveCount, "second write happened");
            SaveLoadResult loaded = saves.Load();
            Assert.IsTrue(loaded.success, "reload: " + loaded.error);
            Assert.AreEqual(1, IngredientStocks.CountOf(loaded.state.player.ingredients, "energy_drink"), "progress persisted");
        }

        [Test]
        public void IsFreshNewGame_BecomesFalse_OnTick_Buy_Ingredient_Move_AndLoad()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = Slice.NewGame(_cfg, _catalog, saves);
            Assert.IsTrue(gm.IsFreshNewGame, "fresh after NewGame");

            gm.AddIngredient("energy_drink", 1);
            Assert.IsFalse(gm.IsFreshNewGame, "a bought mix-in is progress");

            gm = Slice.NewGame(_cfg, _catalog, saves);
            gm.AddBottle(Slice.ProductBourbon, 1.0f);
            Assert.IsFalse(gm.IsFreshNewGame, "a bought bottle is progress");

            gm = Slice.NewGame(_cfg, _catalog, saves);
            gm.AdvanceTicks(1);
            Assert.IsFalse(gm.IsFreshNewGame, "time passing is progress");

            gm = Slice.NewGame(_cfg, _catalog, saves);
            Assert.IsTrue(gm.SaveNow(), "save fresh (no existing save)");
            gm.LoadGame();
            Assert.IsFalse(gm.IsFreshNewGame, "a loaded state is never pristine");
        }

        // ------------------------------------------------------------------ (c) purchase path (ShopCounterInteractable.BuyOffer / BuyGeneric equivalent)

        [Test]
        public void StoreBuyPath_GrowsBottlesAndIngredients_RaisesEvents_CashDirtyFirst()
        {
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            gm.AddDirtyCash(100);
            gm.AddCleanCash(40);
            int dirtyBefore = gm.State.player.dirtyCash;
            int cleanBefore = gm.State.player.cleanCash;

            List<int> bottleEvents = new List<int>();
            List<string> ingredientEvents = new List<string>();
            List<int> ingredientCounts = new List<int>();
            GameEvents.OnBottlesChanged += delegate(int carried, int crate) { bottleEvents.Add(carried); };
            GameEvents.OnIngredientsChanged += delegate(string id, int count) { ingredientEvents.Add(id); ingredientCounts.Add(count); };

            string error;
            int bottlesBought = BuyMany(gm, Slice.ProductBourbon, false, 1.0f, 10, 2, out error);
            Assert.AreEqual(2, bottlesBought, "bought 2 base bottles: " + error);
            int mixInsBought = BuyMany(gm, "energy_drink", true, 0f, 3, 3, out error);
            Assert.AreEqual(3, mixInsBought, "bought 3 energy_drink: " + error);

            // Dirty cash first, clean untouched (10*2 + 3*3 = $29 paid from dirty).
            Assert.AreEqual(dirtyBefore - 29, gm.State.player.dirtyCash, "dirty cash paid first");
            Assert.AreEqual(cleanBefore, gm.State.player.cleanCash, "clean cash untouched while dirty covers it");

            // State grew and the carrying source is State.player.bottles / .ingredients.
            Assert.AreEqual(2, gm.BottleCount, "BottleCount grew");
            Assert.AreEqual(2, gm.State.player.bottles[0].count, "State.player.bottles holds the bought bottles");
            Assert.AreEqual(Slice.ProductBourbon, gm.State.player.bottles[0].productId, "bought product id stored");
            Assert.AreEqual(3, gm.GetIngredientCount("energy_drink"), "GetIngredientCount grew");
            Assert.AreEqual(1, gm.State.player.ingredients.Count, "one ingredient stack");
            Assert.AreEqual(3, gm.State.player.ingredients[0].count, "State.player.ingredients holds the bought mix-ins");

            // Events fired so the HUD / bag repaint immediately without reopening.
            Assert.AreEqual(2, bottleEvents.Count, "OnBottlesChanged per bottle purchase");
            Assert.AreEqual(1, bottleEvents[0], "event 1 carried=1");
            Assert.AreEqual(2, bottleEvents[1], "event 2 carried=2");
            Assert.AreEqual(gm.BottleCount, bottleEvents[bottleEvents.Count - 1], "last OnBottlesChanged total matches state");
            Assert.AreEqual(3, ingredientEvents.Count, "OnIngredientsChanged per mix-in purchase");
            Assert.AreEqual("energy_drink", ingredientEvents[0], "ingredient event id");
            Assert.AreEqual(1, ingredientCounts[0], "ingredient event newCount 1");
            Assert.AreEqual(2, ingredientCounts[1], "ingredient event newCount 2");
            Assert.AreEqual(3, ingredientCounts[2], "ingredient event newCount 3");
        }

        [Test]
        public void StoreBuyPath_Refusal_RefundsExactSplit_AndLeavesInventoryUnchanged()
        {
            // Fill all 8 hotbar slots: plain Q80/Q100/Q120 + 5 single-mix-in recipes.
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 0.8f).success, "plain Q80");
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success, "plain Q100");
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.2f).success, "plain Q120");
            string[] mixIns = { "energy_drink", "hot_sauce", "cough_syrup", "pickle_juice", "chili_honey" };
            for (int i = 0; i < mixIns.Length; i++)
            {
                Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { mixIns[i] }, 1.0f)).success, "recipe " + mixIns[i]);
            }
            Assert.AreEqual(8, gm.State.player.bottles.Count, "fixture: hotbar full (8 stacks)");
            int bottlesBefore = gm.BottleCount;

            // Dirty $4 + clean $100, bottle costs $10: TrySpend takes dirty $4 + clean $6; AddBottle
            // refuses "hotbar slots full (8)" (a recipe key that would need a 9th stack); the counter
            // refunds the exact split.
            gm.AddDirtyCash(4);
            gm.AddCleanCash(100);
            int xpBefore = gm.State.player.xp;

            string error;
            int bought = BuyMany(gm, Slice.ProductBourbon, false, 1.0f, 10, 1, out error);
            // plain Q100 merge has room, so the first attempt SUCCEEDS into the existing stack; force
            // a NEW-key refusal with a 2-ingredient recipe (needs a 9th stack).
            Assert.AreEqual(1, bought, "same-key buy fits into the existing stack: " + error);
            Assert.AreEqual(bottlesBefore + 1, gm.BottleCount, "same-key buy added one bottle");
            gm.AddDirtyCash(4);                                   // top dirty back up to $4 for the split check
            int dirtyBefore = gm.State.player.dirtyCash;
            int cleanBefore = gm.State.player.cleanCash;

            int paid = 10;
            // Core refusal path exactly as the counter does it: pay, Core refuses, refund split.
            Assert.IsTrue(gm.TrySpend(paid), "counter pays first");
            CoreResult refused = gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "energy_drink", "hot_sauce" }, 1.0f));
            Assert.IsFalse(refused.success, "Core refuses a 9th hotbar stack");
            Assert.AreEqual("hotbar slots full (8)", refused.error, "Core's refusal message");
            int paidDirty = dirtyBefore - gm.State.player.dirtyCash;
            int paidClean = cleanBefore - gm.State.player.cleanCash;
            Assert.AreEqual(paid, paidDirty + paidClean, "exact split charged before refund");
            Assert.AreEqual(4, paidDirty, "dirty-first: the $4 dirty went first");
            Assert.AreEqual(6, paidClean, "remaining $6 came from clean");
            if (paidDirty > 0) gm.AddDirtyCash(paidDirty);
            if (paidClean > 0) gm.AddCleanCash(paidClean);

            Assert.AreEqual(dirtyBefore, gm.State.player.dirtyCash, "dirty refunded exactly");
            Assert.AreEqual(cleanBefore, gm.State.player.cleanCash, "clean refunded exactly");
            Assert.AreEqual(bottlesBefore + 1, gm.BottleCount, "inventory unchanged by the refused purchase");
            Assert.AreEqual(8, gm.State.player.bottles.Count, "still 8 stacks");
            Assert.AreEqual(xpBefore, gm.State.player.xp, "no xp change");

            // Ingredient cap refusal: never charges once the per-kind cap is reached.
            gm.AddDirtyCash(1000);
            int cap = gm.IngredientCapacityPerKind;
            int dirtyCapTest = gm.State.player.dirtyCash;
            int buyUpToCap = BuyMany(gm, "cough_syrup", true, 0f, 4, cap + 5, out error);
            Assert.AreEqual(cap, buyUpToCap, "stopped at the ingredient cap");
            Assert.AreEqual(cap, gm.GetIngredientCount("cough_syrup"), "cap enforced");
            Assert.IsTrue(error.IndexOf("cap reached", StringComparison.Ordinal) >= 0, "refusal names the cap: " + error);
            int spendExpected = cap * 4;
            Assert.AreEqual(dirtyCapTest - spendExpected, gm.State.player.dirtyCash, "only the units that fit were charged");
            int afterCapCash = gm.State.player.dirtyCash;
            Assert.IsFalse(BuyOne(gm, "cough_syrup", true, 0f, 4, out error), "over-cap unit refused");
            Assert.AreEqual(afterCapCash, gm.State.player.dirtyCash, "no cash taken on the cap refusal");
            Assert.AreEqual(cap, gm.GetIngredientCount("cough_syrup"), "stock unchanged on the cap refusal");
        }

        // ------------------------------------------------------------------ real UnityEngine serializer (Unity EditMode only)

#if UNITY_EDITOR
        [Test]
        public void RealJsonUtilitySerializer_AndFileSaveStore_RoundTrip_KeepsBottlesAndIngredients()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "underlord_store_inv_" + Guid.NewGuid().ToString("N"));
            try
            {
                SaveSystem saves = new SaveSystem(new JsonUtilitySerializer(), new FileSaveStore(dir));
                GameManager gm = Slice.NewGame(_cfg, _catalog, saves);
                gm.AddDirtyCash(100);
                string error;
                Assert.AreEqual(2, BuyMany(gm, Slice.ProductBourbon, false, 1.0f, 10, 2, out error), "bought 2 bottles: " + error);
                Assert.AreEqual(1, BuyMany(gm, "energy_drink", true, 0f, 3, 1, out error), "bought 1 energy_drink: " + error);
                Assert.AreEqual(1, BuyMany(gm, "hot_sauce", true, 0f, 2, 1, out error), "bought 1 hot_sauce: " + error);
                Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce", "energy_drink" }, 0.8f)).success, "mixed bottle added");

                Assert.IsTrue(saves.Save(gm.State), "real JsonUtility save: " + saves.LastError);
                string text = saves.Store.Read(Underlord.Core.SaveSystem.DefaultSlot);
                Assert.IsTrue(text.Contains("\"bottles\""), "JsonUtility wrote bottles");
                Assert.IsTrue(text.Contains("\"ingredients\""), "JsonUtility wrote ingredients");

                SaveLoadResult result = saves.Load();
                Assert.IsTrue(result.success, "real JsonUtility load: " + result.error);
                Assert.IsNotNull(result.state);
                WorldState back = result.state;
                Assert.AreEqual(3, BottleStocks.Total(back.player.bottles), "bottle units survived the real serializer");
                Assert.AreEqual(2, back.player.bottles.Count, "two bottle stacks survived");
                Assert.AreEqual(80, back.player.bottles[1].qualityPercent, "quality survived the real serializer");
                Assert.AreEqual("hot_sauce", back.player.bottles[1].ingredientIds[0], "recipe order (1) survived");
                Assert.AreEqual("energy_drink", back.player.bottles[1].ingredientIds[1], "recipe order (2) survived");
                Assert.AreEqual(2, IngredientStocks.Total(back.player.ingredients), "ingredient units survived the real serializer");
                Assert.AreEqual(1, IngredientStocks.CountOf(back.player.ingredients, "energy_drink"), "energy_drink survived");
                Assert.AreEqual(1, IngredientStocks.CountOf(back.player.ingredients, "hot_sauce"), "hot_sauce survived");
            }
            finally
            {
                try { if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true); } catch (Exception) { }
            }
        }
#endif
    }
}
