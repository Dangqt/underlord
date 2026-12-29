using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Bottle inventory (PlayerProgress.bottles), back-room crates (CityState.crate) and Darlene's
    /// underling production (UnderlingProductionRules via EconomySim at day rollover).
    /// </summary>
    [TestFixture]
    public class BottleInventoryTests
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

        /// <summary>Recruits Darlene, buys all three Ashford sites (captures Ashford) and assigns Darlene to it. Tick stays 7.</summary>
        private static GameManager DarleneOnTheSpur(BalanceConfig cfg = null, WorldCatalog catalog = null)
        {
            GameManager gm = Slice.NewGame(cfg, catalog);
            Assert.IsTrue(gm.TryRecruitWorker(Slice.Darlene).success, "recruit Darlene");
            Assert.IsTrue(gm.TryBuyBusiness(Slice.HqAshford, 0).success, "buy HQ");
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success, "buy Spur");
            Assert.IsTrue(gm.TryBuyBusiness(Slice.DinerAshford, 0).success, "buy Diner");
            Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.Ashford).ownerFactionId, "Ashford must be player-owned");
            CoreResult assigned = gm.TryAssignUnderling(Slice.Darlene, Slice.Ashford);
            Assert.IsTrue(assigned.success, assigned.error);
            return gm;
        }

        /// <summary>
        /// Pure state already set up for production (no GameManager): Ashford is still Reds-owned,
        /// the player owns only the Spur there (launderPerDay 250), and Darlene is assigned to Ashford.
        /// </summary>
        private WorldState ProductionState()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            CityState ashford = state.FindCity(Slice.Ashford);
            Assert.AreEqual(Slice.FactionReds, ashford.ownerFactionId);
            state.FindBusiness(Slice.SpurAshford, out _).owner = OwnerIds.Player;
            state.player.underlings.Add(new UnderlingAssignment(Slice.Darlene, Slice.Ashford));
            return state;
        }

        // ------------------------------------------------------------------ bottle inventory API

        [Test]
        public void AddBottle_ValidatesMergesAndSnapsQuality()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                rec.BottlesCount = 0;

                Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
                Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
                Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 0.8f).success);
                Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.2f).success);

                Assert.AreEqual(4, gm.BottleCount);
                Assert.AreEqual(3, gm.Bottles.Count); // 100 x2, 80 x1, 120 x1 (counts, never one entry per bottle)
                Assert.AreEqual(Slice.ProductBourbon, gm.Bottles[0].productId);
                Assert.AreEqual(100, gm.Bottles[0].qualityPercent);
                Assert.AreEqual(2, gm.Bottles[0].count);
                Assert.AreEqual(80, gm.Bottles[1].qualityPercent);
                Assert.AreEqual(1, gm.Bottles[1].count);
                Assert.AreEqual(120, gm.Bottles[2].qualityPercent);
                Assert.AreEqual(1, gm.Bottles[2].count);
                Assert.AreEqual(1.0f, gm.Bottles[0].Quality);

                Assert.AreEqual(2, gm.BottleCountOf(Slice.ProductBourbon, 1.0f));
                Assert.AreEqual(1, gm.BottleCountOf(Slice.ProductBourbon, 0.8f));
                Assert.AreEqual(1, gm.BottleCountOf(Slice.ProductBourbon, 1.2f));
                Assert.AreEqual(0, gm.BottleCountOf("nope", 1.0f));
                Assert.AreEqual(0, gm.BottleCountOf(Slice.ProductBourbon, 0.9f)); // invalid quality -> 0
                Assert.AreEqual(4, rec.BottlesCount);
                Assert.AreEqual(4, rec.LastCarriedBottles);
                Assert.AreEqual(0, rec.LastCrateBottles);

                string before = StateSnapshot.Dump(gm.State);
                CoreResult unknown = gm.AddBottle("nope", 1.0f);
                Assert.IsFalse(unknown.success);
                Assert.IsTrue(unknown.error.Contains("unknown product"), unknown.error);
                CoreResult badQuality = gm.AddBottle(Slice.ProductBourbon, 0.9f);
                Assert.IsFalse(badQuality.success);
                Assert.IsTrue(badQuality.error.Contains("shake quality"), badQuality.error);
                Assert.AreEqual(before, StateSnapshot.Dump(gm.State)); // failed adds change nothing

                // 1.04 snaps to 1.0 and merges into the existing 100 stack.
                Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.04f).success);
                Assert.AreEqual(3, gm.BottleCountOf(Slice.ProductBourbon, 1.0f));
                Assert.AreEqual(3, gm.Bottles.Count);
                Assert.AreEqual(5, gm.BottleCount);
                Assert.AreEqual(100, gm.State.player.bottles[0].qualityPercent);
            }
        }

        [Test]
        public void AddBottle_HotbarSlots_StackLimit20_AndNewKeyOpensANewSlot()
        {
            // Wave D: the hotbar is 8 slots (hotbarSlots) x 20 pack units per slot (itemStackLimit).
            GameManager gm = Slice.NewGame();
            Assert.AreEqual(160, gm.BottleCapacity, "hotbarSlots 8 x itemStackLimit 20 pack units");
            for (int i = 0; i < 20; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            Assert.AreEqual(20, gm.BottleCount);
            Assert.AreEqual(1, gm.Bottles.Count, "20 identical loose bottles fill exactly one slot");
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            Assert.AreEqual(21, gm.BottleCount);
            Assert.AreEqual(2, gm.Bottles.Count, "the 21st opens a second slot for the same key");
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 0.8f).success);
            Assert.AreEqual(3, gm.Bottles.Count, "a different quality never merges -> its own slot");
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.2f).success);
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce" }, 1.0f)).success);
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "pickle_juice" }, 1.0f)).success);
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce", "pickle_juice" }, 1.0f)).success);
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "cough_syrup" }, 0.8f)).success);
            Assert.AreEqual(8, gm.Bottles.Count, "all 8 hotbar slots used");
            for (int i = 0; i < 8; i++) for (int k = 0; k < 20; k++) { }
            // A new key needs a 9th slot -> refused atomically.
            int countBefore = gm.BottleCount;
            CoreResult full = gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "energy_drink" }, 1.0f));
            Assert.IsFalse(full.success);
            Assert.IsTrue(full.error.Contains("hotbar slots full (8)"), full.error);
            Assert.AreEqual(8, gm.Bottles.Count);
            Assert.AreEqual(countBefore, gm.BottleCount);
            // Adding to an existing key still merges into its slot while it has room.
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            Assert.AreEqual(8, gm.Bottles.Count, "existing key fills its stack, no new slot");
        }

        [Test]
        public void AddBottle_HotbarPackCapacity_Is160_ThenRefusesOverflow()
        {
            GameManager gm = Slice.NewGame();
            for (int i = 0; i < 160; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            Assert.AreEqual(160, gm.BottleCount);
            Assert.AreEqual(8, gm.Bottles.Count, "8 slots x 20 loose pack units each");
            CoreResult overflow = gm.AddBottle(Slice.ProductBourbon, 1.0f);
            Assert.IsFalse(overflow.success);
            Assert.IsTrue(overflow.error.Contains("bottle capacity reached (160)"), overflow.error);
            Assert.AreEqual(160, gm.BottleCount);
        }

        [Test]
        public void TryAddBottle_UsesExplicitMaxCount_OrDefaultWhenNegative()
        {
            GameManager gm = Slice.NewGame();
            Assert.IsTrue(gm.TryAddBottle(Slice.ProductBourbon, 1.0f, 2).success);
            Assert.IsTrue(gm.TryAddBottle(Slice.ProductBourbon, 1.0f, 2).success);
            CoreResult third = gm.TryAddBottle(Slice.ProductBourbon, 1.0f, 2);
            Assert.IsFalse(third.success);
            Assert.IsTrue(third.error.Contains("bottle capacity reached (2)"), third.error);
            Assert.AreEqual(2, gm.BottleCount);

            CoreResult zero = gm.TryAddBottle(Slice.ProductBourbon, 1.0f, 0);
            Assert.IsFalse(zero.success);
            Assert.IsTrue(zero.error.Contains("bottle capacity reached (0)"), zero.error);

            Assert.IsTrue(gm.TryAddBottle(Slice.ProductBourbon, 1.0f, -1).success); // negative -> BottleCapacity (160)
            Assert.AreEqual(3, gm.BottleCount);
        }

        [Test]
        public void AddBottle_NonPositiveConfigCap_MeansUnlimited()
        {
            BalanceConfig cfg = Slice.NewConfig();
            // Legacy slot-less mode: hotbarSlots <= 0 falls back to playerBottleCap; both non-positive = unlimited.
            cfg.hotbarSlots = 0;
            cfg.playerBottleCap = 0;
            GameManager gm = Slice.NewGame(cfg);
            Assert.AreEqual(int.MaxValue, gm.BottleCapacity);
            for (int i = 0; i < 13; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
            Assert.AreEqual(13, gm.BottleCount);
        }

        [Test]
        public void TryTakeBottle_TakesFrontFirst_AndFailsWhenEmpty()
        {
            GameManager gm = Slice.NewGame();
            gm.AddBottle(Slice.ProductBourbon, 1.0f);
            gm.AddBottle(Slice.ProductBourbon, 1.0f);
            gm.AddBottle(Slice.ProductBourbon, 0.8f);

            BottleStock taken;
            Assert.IsTrue(gm.TryTakeBottle(out taken).success); // front stack (100) first
            Assert.AreEqual(1, taken.count);
            Assert.AreEqual(Slice.ProductBourbon, taken.productId);
            Assert.AreEqual(100, taken.qualityPercent);
            Assert.AreEqual(2, gm.BottleCount);
            Assert.AreEqual(1, gm.Bottles.Count == 2 ? gm.Bottles[0].count : -1);

            Assert.IsTrue(gm.TryTakeBottle(out taken).success);
            Assert.AreEqual(100, taken.qualityPercent);
            Assert.AreEqual(1, gm.BottleCount);
            Assert.AreEqual(1, gm.Bottles.Count); // the emptied 100 stack was removed
            Assert.AreEqual(80, gm.Bottles[0].qualityPercent);

            Assert.IsTrue(gm.TryTakeBottle(out taken).success);
            Assert.AreEqual(80, taken.qualityPercent);
            Assert.AreEqual(0, gm.BottleCount);
            Assert.AreEqual(0, gm.Bottles.Count);

            CoreResult empty = gm.TryTakeBottle(out taken);
            Assert.IsFalse(empty.success);
            Assert.IsTrue(empty.error.Contains("no bottles"), empty.error);
            Assert.IsNull(taken);
        }

        [Test]
        public void ClearBottles_EmptiesInventory_AndRaisesOnlyWhenSomethingWasRemoved()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                rec.BottlesCount = 0;
                gm.ClearBottles(); // already empty -> no event
                Assert.AreEqual(0, rec.BottlesCount);

                gm.AddBottle(Slice.ProductBourbon, 1.0f);
                gm.AddBottle(Slice.ProductBourbon, 0.8f);
                gm.AddBottle(Slice.ProductBourbon, 1.2f);
                rec.BottlesCount = 0;

                gm.ClearBottles();
                Assert.AreEqual(0, gm.BottleCount);
                Assert.AreEqual(0, gm.Bottles.Count);
                Assert.AreEqual(1, rec.BottlesCount);
                Assert.AreEqual(0, rec.LastCarriedBottles);

                gm.ClearBottles();
                Assert.AreEqual(1, rec.BottlesCount);
            }
        }

        // ------------------------------------------------------------------ bottle provenance (MixedBatch <-> BottleStock)

        [Test]
        public void BottleStock_ToMixedBatch_RoundTripsRecipeEffectAndPrice()
        {
            GameManager gm = Slice.NewGame();
            MixedBatch mixed = new MixedBatch(Slice.ProductBourbon, new[] { "pickle_juice", "hot_sauce" }, 1.2f);
            CoreResult added = gm.AddBottle(mixed);
            Assert.IsTrue(added.success, added.error);
            Assert.AreEqual(1, gm.BottleCount);

            BottleStock stock = gm.Bottles[0];
            Assert.AreEqual(Slice.ProductBourbon, stock.productId);
            Assert.AreEqual(2, stock.ingredientIds.Count);
            Assert.AreEqual("pickle_juice", stock.ingredientIds[0]);  // addition order preserved (not sorted)
            Assert.AreEqual("hot_sauce", stock.ingredientIds[1]);
            Assert.AreEqual(120, stock.qualityPercent);
            Assert.AreEqual(1.2f, stock.Quality);

            BottleStock taken;
            Assert.IsTrue(gm.TryTakeBottle(out taken).success);
            MixedBatch roundTrip = taken.ToMixedBatch();
            Assert.AreEqual(Slice.ProductBourbon, roundTrip.productId);
            Assert.AreEqual(1.2f, roundTrip.quality);
            Assert.AreEqual(2, roundTrip.ingredientIds.Count);
            Assert.AreEqual("pickle_juice", roundTrip.ingredientIds[0]);
            Assert.AreEqual("hot_sauce", roundTrip.ingredientIds[1]);

            // Same computed bottle as the original batch at the same tick: price, effect, recipe key.
            MixResult original = MixCalculator.EvaluateAtTick(mixed, _cfg, _catalog, gm.State.tickIndex);
            MixResult fromBottle = MixCalculator.EvaluateAtTick(roundTrip, _cfg, _catalog, gm.State.tickIndex);
            Assert.IsTrue(original.valid, original.error);
            Assert.AreEqual(original.price, fromBottle.price);
            Assert.AreEqual(31, fromBottle.price); // (18 + 5 + 3) * 1.2 = 31.2 -> 31 (no reaction pair)
            // Slice fixture: pickle_juice and hot_sauce are both potency 80 -> first-added
            // (pickle_juice) wins the tie (order rule O2), so the bottle stays Hoppy after the round-trip.
            Assert.AreEqual(Slice.EffectHoppy, fromBottle.dominantEffectId);
            Assert.AreEqual(original.dominantIngredientId, fromBottle.dominantIngredientId);
            Assert.AreEqual("pickle_juice", fromBottle.dominantIngredientId);
            Assert.AreEqual(MixCalculator.RecipeKey(mixed), MixCalculator.RecipeKey(roundTrip));

            // ... and sells through the normal Sell path with the same price and effect.
            Assert.IsTrue(gm.AddBottle(roundTrip).success);
            SaleResult sale = gm.Sell(gm.Bottles[0].ToMixedBatch());
            Assert.IsTrue(sale.success, sale.error);
            Assert.AreEqual(original.price, sale.price);
            Assert.AreEqual(Slice.EffectHoppy, sale.dominantEffectId);
            Assert.AreEqual("pickle_juice", sale.dominantIngredientId);
        }

        [Test]
        public void AddBottle_StacksByRecipe_NotJustProductAndQuality()
        {
            GameManager gm = Slice.NewGame();
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce", "pickle_juice" }, 1.0f)).success);
            // Order-sensitive mixing: the reversed ingredient order is a DIFFERENT recipe -> its own stack.
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "pickle_juice", "hot_sauce" }, 1.0f)).success);
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce", "pickle_juice" }, 1.0f)).success);   // same recipe + order -> merges into stack 0
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce" }, 1.0f)).success);               // other recipe -> new stack
            Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);                                                      // plain bottle -> new stack
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce", "pickle_juice" }, 0.8f)).success); // other quality -> new stack

            Assert.AreEqual(6, gm.BottleCount);
            Assert.AreEqual(5, gm.Bottles.Count);
            Assert.AreEqual(2, gm.Bottles[0].count);
            Assert.AreEqual("hot_sauce", gm.Bottles[0].ingredientIds[0]);
            Assert.AreEqual("pickle_juice", gm.Bottles[0].ingredientIds[1]);
            Assert.AreEqual(1, gm.Bottles[1].count, "reversed order is its own stack");
            Assert.AreEqual("pickle_juice", gm.Bottles[1].ingredientIds[0]);
            Assert.AreEqual("hot_sauce", gm.Bottles[1].ingredientIds[1]);
            Assert.AreEqual(0, gm.Bottles[3].ingredientIds.Count);

            Assert.AreEqual(2, gm.BottleCountOf(Slice.ProductBourbon, 1.0f, new[] { "hot_sauce", "pickle_juice" }), "exact order match");
            Assert.AreEqual(1, gm.BottleCountOf(Slice.ProductBourbon, 1.0f, new[] { "pickle_juice", "hot_sauce" }), "reversed order is another recipe");
            Assert.AreEqual(1, gm.BottleCountOf(Slice.ProductBourbon, 1.0f, new[] { "hot_sauce" }));
            Assert.AreEqual(1, gm.BottleCountOf(Slice.ProductBourbon, 1.0f, new string[0])); // plain
            Assert.AreEqual(0, gm.BottleCountOf(Slice.ProductBourbon, 0.8f, new[] { "hot_sauce" })); // that recipe is only at 1.0
            Assert.AreEqual(5, gm.BottleCountOf(Slice.ProductBourbon, 1.0f)); // every recipe at 1.0 (2 + 1 + 1 + 1)
            Assert.AreEqual(1, gm.BottleCountOf(Slice.ProductBourbon, 0.8f));

            // Front of the inventory goes first and carries its recipe.
            BottleStock taken;
            Assert.IsTrue(gm.TryTakeBottle(out taken).success);
            Assert.AreEqual(Slice.ProductBourbon, taken.productId);
            Assert.AreEqual(100, taken.qualityPercent);
            Assert.AreEqual(2, taken.ingredientIds.Count);
            Assert.AreEqual("hot_sauce", taken.ingredientIds[0]);
            Assert.AreEqual("pickle_juice", taken.ingredientIds[1]);
        }

        [Test]
        public void AddBottle_MixedBatch_ValidatesThroughMixCalculator()
        {
            GameManager gm = Slice.NewGame();
            string before = StateSnapshot.Dump(gm.State);

            CoreResult badIngredient = gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "unobtainium" }, 1.0f));
            Assert.IsFalse(badIngredient.success);
            Assert.IsTrue(badIngredient.error.Contains("unknown ingredient"), badIngredient.error);

            CoreResult tooMany = gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce", "pickle_juice", "cough_syrup", "energy_drink" }, 1.0f));
            Assert.IsFalse(tooMany.success);
            Assert.IsTrue(tooMany.error.Contains("too many ingredients"), tooMany.error);

            CoreResult badQuality = gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce" }, 0.9f));
            Assert.IsFalse(badQuality.success);
            Assert.IsTrue(badQuality.error.Contains("shake quality"), badQuality.error);

            CoreResult badProduct = gm.AddBottle(new MixedBatch("nope", new string[0], 1.0f));
            Assert.IsFalse(badProduct.success);
            Assert.IsTrue(badProduct.error.Contains("unknown product"), badProduct.error);

            CoreResult nullBatch = gm.AddBottle((MixedBatch)null);
            Assert.IsFalse(nullBatch.success);
            Assert.AreEqual(before, StateSnapshot.Dump(gm.State)); // failed adds change nothing

            MixedBatch valid = new MixedBatch(Slice.ProductBourbon, new[] { "chili_honey" }, 1.0f);
            CoreResult zeroRoom = gm.TryAddBottle(valid, 0);
            Assert.IsFalse(zeroRoom.success);
            Assert.IsTrue(zeroRoom.error.Contains("bottle capacity reached (0)"), zeroRoom.error);
            Assert.AreEqual(0, gm.BottleCount);

            Assert.IsTrue(gm.TryAddBottle(valid, 2).success);
            Assert.IsTrue(gm.TryAddBottle(valid, 2).success);
            Assert.AreEqual(2, gm.BottleCount);
            Assert.IsFalse(gm.TryAddBottle(valid, 2).success); // maxCount 2 reached
            Assert.AreEqual(1, gm.Bottles.Count);
        }

        [Test]
        public void BottleStock_FromMixedBatch_And_TryFromMixedBatch()
        {
            MixedBatch batch = new MixedBatch(Slice.ProductBourbon, new[] { "pickle_juice", "hot_sauce" }, 0.8f);

            BottleStock stock = BottleStock.FromMixedBatch(batch);
            Assert.IsNotNull(stock);
            Assert.AreEqual(1, stock.count);
            Assert.AreEqual(80, stock.qualityPercent);
            Assert.AreEqual("pickle_juice", stock.ingredientIds[0]); // addition order preserved (no sort)
            Assert.AreEqual("hot_sauce", stock.ingredientIds[1]);
            Assert.IsNull(BottleStock.FromMixedBatch(null));
            Assert.IsNull(BottleStock.FromMixedBatch(new MixedBatch()));
            Assert.AreEqual(80, BottleStock.QualityPercentOf(0.8f));
            Assert.AreEqual(100, BottleStock.QualityPercentOf(1.0f));
            Assert.AreEqual(120, BottleStock.QualityPercentOf(1.2f));

            BottleStock validated;
            Assert.IsTrue(BottleStock.TryFromMixedBatch(batch, _cfg, out validated));
            Assert.AreEqual(80, validated.qualityPercent);
            Assert.AreEqual(2, validated.ingredientIds.Count);
            Assert.AreEqual("pickle_juice", validated.ingredientIds[0], "validated conversion keeps addition order");
            Assert.AreEqual("hot_sauce", validated.ingredientIds[1]);
            Assert.IsFalse(BottleStock.TryFromMixedBatch(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce" }, 0.9f), _cfg, out validated)); // bad quality
            Assert.IsFalse(BottleStock.TryFromMixedBatch(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce", null }, 1.0f), _cfg, out validated)); // null ingredient id
            Assert.IsFalse(BottleStock.TryFromMixedBatch(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce", "pickle_juice", "cough_syrup", "energy_drink", "chili_honey" }, 1.0f), _cfg, out validated)); // 5 > max 4 (L6 raised the config cap to 4 for the Legend line)
            Assert.IsFalse(BottleStock.TryFromMixedBatch(null, _cfg, out validated));
            Assert.IsTrue(BottleStock.TryFromMixedBatch(new MixedBatch(Slice.ProductBourbon, null, 1.0f), _cfg, out validated)); // plain bottle
            Assert.AreEqual(0, validated.ingredientIds.Count);
            Assert.AreEqual(100, validated.qualityPercent);

            // BottleStock -> MixedBatch -> BottleStock is lossless for product, recipe and quality.
            BottleStock again;
            Assert.IsTrue(BottleStock.TryFromMixedBatch(validated.ToMixedBatch(), _cfg, out again));
            Assert.AreEqual(validated.productId, again.productId);
            Assert.AreEqual(validated.qualityPercent, again.qualityPercent);
            Assert.AreEqual(0, again.ingredientIds.Count);
        }

        [Test]
        public void TryAddBottle_BottleStock_ValidatesAndIsAtomic()
        {
            GameManager gm = Slice.NewGame();
            string before = StateSnapshot.Dump(gm.State);

            Assert.IsFalse(gm.AddBottle((BottleStock)null).success);
            Assert.IsFalse(gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, 100, 0), 12).success);  // count 0
            Assert.IsFalse(gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, 100, -2), 12).success); // negative count
            Assert.IsFalse(gm.TryAddBottle(new BottleStock("nope", 100, 1), 12).success);                // unknown product

            CoreResult badQuality = gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, 85, 1), 12);
            Assert.IsFalse(badQuality.success);
            Assert.IsTrue(badQuality.error.Contains("bottle quality"), badQuality.error);

            CoreResult badIngredient = gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, new[] { "unobtainium" }, 100, 1), 12);
            Assert.IsFalse(badIngredient.success);
            Assert.IsTrue(badIngredient.error.Contains("unknown ingredient"), badIngredient.error);

            CoreResult tooMany = gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, new[] { "hot_sauce", "pickle_juice", "cough_syrup", "energy_drink" }, 100, 1), 12);
            Assert.IsFalse(tooMany.success);
            Assert.IsTrue(tooMany.error.Contains("too many ingredients"), tooMany.error);

            Assert.AreEqual(before, StateSnapshot.Dump(gm.State)); // every failure above was atomic

            Assert.IsTrue(gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, new[] { "hot_sauce" }, 100, 3), 12).success);
            Assert.AreEqual(3, gm.BottleCount);
            Assert.AreEqual(1, gm.Bottles.Count); // 3 bottles merged into one stack
            Assert.AreEqual(3, gm.BottleCountOf(Slice.ProductBourbon, 1.0f, new[] { "hot_sauce" }));

            // A stack that does not fit is rejected whole (no partial add).
            CoreResult full = gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, new[] { "pickle_juice" }, 100, 10), 12); // 3 + 10 > 12
            Assert.IsFalse(full.success);
            Assert.IsTrue(full.error.Contains("bottle capacity reached (12)"), full.error);
            Assert.AreEqual(3, gm.BottleCount);
            Assert.AreEqual(0, gm.BottleCountOf(Slice.ProductBourbon, 1.0f, new[] { "pickle_juice" }));
        }

        // ------------------------------------------------------------------ Darlene production

        [Test]
        public void Production_UnrecruitedThenUnassigned_ProducesNothing_AssignedStarts()
        {
            GameManager gm = Slice.NewGame();
            gm.AdvanceTicks(17); // 7 -> 24 (first rollover), nobody recruited
            Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford));
            Assert.AreEqual(0, gm.CrateBottleCount(Slice.CityB));

            // Recruited + Ashford captured, but not assigned: still nothing.
            Assert.IsTrue(gm.TryRecruitWorker(Slice.Darlene).success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.HqAshford, 0).success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.DinerAshford, 0).success);
            gm.AdvanceTicks(24); // 24 -> 48 (rollover)
            Assert.AreEqual("", gm.FindAssignment(Slice.Darlene).cityId);
            Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford));

            // Assigned to the owned city with the Spur: production starts at the next rollover.
            Assert.IsTrue(gm.TryAssignUnderling(Slice.Darlene, Slice.Ashford).success);
            gm.AdvanceTicks(24); // 48 -> 72 (rollover)
            Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford));
            Assert.AreEqual(0, gm.CrateBottleCount(Slice.CityB));
            Assert.AreEqual(0, gm.BottleCount); // still in the crate until collected
        }

        [Test]
        public void Production_FourPerDay_StandardQuality_IntoAssignedCityCrate()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = DarleneOnTheSpur();
                rec.BottlesCount = 0;

                gm.AdvanceTicks(17); // 7 -> 24 (rollover)
                Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford));
                Assert.AreEqual(0, gm.CrateBottleCount(Slice.CityB));
                Assert.AreEqual(1, gm.GetCrate(Slice.Ashford).Count);
                BottleStock stack = gm.GetCrate(Slice.Ashford)[0];
                Assert.AreEqual(Slice.ProductBourbon, stack.productId);
                Assert.AreEqual(100, stack.qualityPercent); // standard quality 1.0
                Assert.AreEqual(0, stack.ingredientIds.Count); // Darlene's bottles are plain base bottles (no ingredients)
                Assert.AreEqual(4, stack.count);
                Assert.AreEqual(1, rec.BottlesCount);
                Assert.AreEqual(0, rec.LastCarriedBottles);
                Assert.AreEqual(4, rec.LastCrateBottles);

                gm.AdvanceTicks(24); // 24 -> 48
                Assert.AreEqual(8, gm.CrateBottleCount(Slice.Ashford));
                Assert.AreEqual(1, gm.GetCrate(Slice.Ashford).Count); // one merged stack

                // Non-rollover ticks never produce.
                gm.AdvanceTicks(23); // 48 -> 71
                Assert.AreEqual(8, gm.CrateBottleCount(Slice.Ashford));
            }
        }

        [Test]
        public void Production_CapsAtStockpileCapDays_TimesFour_12Bottles()
        {
            GameManager gm = DarleneOnTheSpur();
            gm.AdvanceTicks(17);                 // tick 24: 4
            gm.AdvanceTicks(24);                 // tick 48: 8
            gm.AdvanceTicks(24);                 // tick 72: 12
            Assert.AreEqual(12, gm.CrateBottleCount(Slice.Ashford));
            gm.AdvanceTicks(24);                 // tick 96: still 12 (capped)
            Assert.AreEqual(12, gm.CrateBottleCount(Slice.Ashford));
            gm.AdvanceTicks(24 * 3);             // three more days: still 12
            Assert.AreEqual(12, gm.CrateBottleCount(Slice.Ashford));
            Assert.AreEqual(1, gm.GetCrate(Slice.Ashford).Count);
            Assert.AreEqual(12, gm.GetCrate(Slice.Ashford)[0].count);
        }

        [Test]
        public void Production_UsesUnderlinkRates_AndScalesCapWithBottlesPerDay()
        {
            WorldCatalog catalog = Slice.BuildCatalog();
            UnderlinkData darlene = catalog.FindUnderlink(Slice.Darlene);
            darlene.bottlesPerDay = 6;
            darlene.bottleQuality = 1.2f;
            GameManager gm = DarleneOnTheSpur(null, catalog);

            gm.AdvanceTicks(17); // tick 24
            Assert.AreEqual(6, gm.CrateBottleCount(Slice.Ashford));
            Assert.AreEqual(120, gm.GetCrate(Slice.Ashford)[0].qualityPercent);
            gm.AdvanceTicks(24);
            gm.AdvanceTicks(24);
            Assert.AreEqual(18, gm.CrateBottleCount(Slice.Ashford)); // cap = stockpileCapDays 3 * 6
            gm.AdvanceTicks(24);
            Assert.AreEqual(18, gm.CrateBottleCount(Slice.Ashford));
        }

        [Test]
        public void Production_InvalidAuthoredQuality_FallsBackToStandard()
        {
            WorldCatalog catalog = Slice.BuildCatalog();
            catalog.FindUnderlink(Slice.Darlene).bottleQuality = 0.5f; // not within tolerance of 0.8 / 1.0 / 1.2
            GameManager gm = DarleneOnTheSpur(null, catalog);
            gm.AdvanceTicks(17);
            Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford));
            Assert.AreEqual(100, gm.GetCrate(Slice.Ashford)[0].qualityPercent);
        }

        [Test]
        public void Production_RivalOwnedCity_SpurBoughtAndDarleneAssigned_ProducesFourPerDay()
        {
            // M3 slice ruling: bottles flow as soon as Darlene is recruited and the Rusty Spur is
            // bought — no need to own Ashford (capture) first.
            GameManager gm = Slice.NewGame();
            Assert.IsTrue(gm.TryRecruitWorker(Slice.Darlene).success);
            gm.AddDirtyCash(300);
            CoreResult bought = gm.TryBuyBusiness(Slice.SpurAshford); // $300 dirty, Ashford stays Reds-owned
            Assert.IsTrue(bought.success, bought.error);
            Assert.AreEqual(Slice.FactionReds, gm.GetCity(Slice.Ashford).ownerFactionId); // not player-owned
            CoreResult assigned = gm.TryAssignUnderling(Slice.Darlene, Slice.Ashford);
            Assert.IsTrue(assigned.success, assigned.error);
            Assert.AreEqual(0, gm.OwnedCityCount());
            Assert.IsTrue(gm.State.FindBusiness(Slice.SpurAshford, out _).owner == OwnerIds.Player);

            gm.AdvanceTicks(17); // tick 24 rollover
            Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford));
            Assert.AreEqual(Slice.ProductBourbon, gm.GetCrate(Slice.Ashford)[0].productId);
            Assert.AreEqual(100, gm.GetCrate(Slice.Ashford)[0].qualityPercent);
            Assert.AreEqual(0, gm.GetCrate(Slice.Ashford)[0].ingredientIds.Count);
            Assert.AreEqual(Slice.FactionReds, gm.GetCity(Slice.Ashford).ownerFactionId); // still rival-owned

            gm.AdvanceTicks(24); // tick 48: 8
            Assert.AreEqual(8, gm.CrateBottleCount(Slice.Ashford));
            gm.AdvanceTicks(24); // tick 72: 12 (cap = stockpileCapDays 3 * 4)
            Assert.AreEqual(12, gm.CrateBottleCount(Slice.Ashford));
            gm.AdvanceTicks(24); // tick 96: still 12
            Assert.AreEqual(12, gm.CrateBottleCount(Slice.Ashford));

            // The crate can be collected and sold while Ashford is still rival-owned.
            Assert.AreEqual(12, gm.CollectCrate(Slice.Ashford));
            Assert.AreEqual(12, gm.BottleCount);
            BottleStock bottle;
            Assert.IsTrue(gm.TryTakeBottle(out bottle).success);
            SaleResult sale = gm.Sell(bottle.ToMixedBatch());
            Assert.IsTrue(sale.success, sale.error);
            Assert.AreEqual(27, sale.price); // tick 96 = 00:00 (night): base value 18 * 1.0 * 1.5 = 27
        }

        [Test]
        public void Production_RequiresOwnedSpur_NoSpurInCityProducesNothing()
        {
            // Ashford with only HQ + Diner: the player can own the city, but has no laundering front there.
            WorldCatalog catalog = Slice.BuildCatalog();
            catalog.FindCity(Slice.Ashford).businessSites = new List<string> { Slice.HqAshford, Slice.DinerAshford };
            GameManager gm = Slice.NewGame(null, catalog);
            Assert.IsTrue(gm.TryRecruitWorker(Slice.Darlene).success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.HqAshford, 0).success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.DinerAshford, 0).success);
            Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.Ashford).ownerFactionId); // HQ + 2 of 2
            Assert.IsTrue(gm.TryAssignUnderling(Slice.Darlene, Slice.Ashford).success);
            Assert.AreEqual(500, gm.DirtyCashCap()); // no laundering front -> cap not lifted

            gm.AdvanceTicks(17); // tick 24 rollover
            Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford));
            gm.AdvanceTicks(24); // tick 48 rollover
            Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford));
        }

        [Test]
        public void Production_Rule_RequiresPlayerOwnedSpur_AndRolloverTick()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.underlings.Add(new UnderlingAssignment(Slice.Darlene, Slice.Ashford));

            // Assigned, rival-owned city, no Spur owned by the player: nothing at rollover.
            Assert.AreEqual(Slice.FactionReds, state.FindCity(Slice.Ashford).ownerFactionId);
            Assert.AreEqual(0, UnderlingProductionRules.ProduceAtRollover(state, _cfg, _catalog, 24));
            Assert.AreEqual(0, BottleStocks.Total(state.FindCity(Slice.Ashford).crate));

            // Player buys the Spur (Ashford stays Reds-owned) -> next rollover produces.
            state.FindBusiness(Slice.SpurAshford, out _).owner = OwnerIds.Player;
            Assert.AreEqual(0, UnderlingProductionRules.ProduceAtRollover(state, _cfg, _catalog, 25)); // not a rollover tick
            Assert.AreEqual(0, BottleStocks.Total(state.FindCity(Slice.Ashford).crate));

            Assert.AreEqual(4, UnderlingProductionRules.ProduceAtRollover(state, _cfg, _catalog, 48));
            Assert.AreEqual(4, BottleStocks.Total(state.FindCity(Slice.Ashford).crate));
            Assert.AreEqual(Slice.FactionReds, state.FindCity(Slice.Ashford).ownerFactionId); // city ownership untouched

            // Unassigned Darlene (even with the Spur) produces nothing at the next rollover.
            state.player.underlings[0].cityId = "";
            Assert.AreEqual(0, UnderlingProductionRules.ProduceAtRollover(state, _cfg, _catalog, 72));
            Assert.AreEqual(4, BottleStocks.Total(state.FindCity(Slice.Ashford).crate));

            // Assigned to city_b, where the player owns no laundering front: nothing.
            state.player.underlings[0].cityId = Slice.CityB;
            Assert.AreEqual(0, UnderlingProductionRules.ProduceAtRollover(state, _cfg, _catalog, 96));
            Assert.AreEqual(0, BottleStocks.Total(state.FindCity(Slice.CityB).crate));
        }

        [Test]
        public void Production_LogsNoWorldEvent_WhenNothingElseHappens()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.rivalExpansionBaseChancePerMille = 0; // silence rivals so only production could log
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = DarleneOnTheSpur(cfg);
                gm.State.log.Clear();
                rec.WorldEventCount = 0;
                rec.BottlesCount = 0;

                gm.AdvanceTicks(17); // tick 24 rollover

                Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford));
                // Wave B: routine production still logs nothing, but the day rollover now generates
                // phone deal offers (deal_offered, DealRules) for the owned scheme city.
                int dealOffers = 0;
                for (int i = 0; i < gm.State.log.Count; i++)
                {
                    Assert.AreEqual(WorldEventTypes.DealOffered, gm.State.log[i].type, "only deal offers may log at this rollover: " + gm.State.log[i].type);
                    dealOffers++;
                }
                Assert.AreEqual(cfg.dealOffersPerDay, dealOffers, "day rollover generated the day's deal offers");
                Assert.AreEqual(cfg.dealOffersPerDay, rec.WorldEventCount, "only the deal offers are raised as world events");
                Assert.AreEqual(1, rec.BottlesCount);    // but OnBottlesChanged fires
                Assert.AreEqual(4, rec.LastCrateBottles);
            }
        }

        [Test]
        public void Production_IsDeterministic_TwoIdenticalWorlds200Ticks()
        {
            WorldState a = ProductionState();
            WorldState b = ProductionState();
            for (int i = 1; i <= 200; i++)
            {
                WorldSimulator.Tick(a, _cfg, 7 + i, _catalog);
                WorldSimulator.Tick(b, _cfg, 7 + i, _catalog);
            }
            Assert.AreEqual(StateSnapshot.Dump(a), StateSnapshot.Dump(b));
            Assert.AreEqual(12, BottleStocks.Total(a.FindCity(Slice.Ashford).crate)); // capped at 3 days * 4
            Assert.AreEqual(0, BottleStocks.Total(a.FindCity(Slice.CityB).crate));
        }

        [Test]
        public void FullRollover_LaundersAndProducesInTheSameTick()
        {
            GameManager gm = DarleneOnTheSpur();
            gm.AddDirtyCash(250);
            gm.State.tickIndex = 23;

            gm.AdvanceTick(); // -> tick 24: rollover (launder + production)

            Assert.AreEqual(24L, gm.State.tickIndex);
            Assert.AreEqual(0, gm.State.player.dirtyCash);        // launder: 250 dirty -> clean
            Assert.AreEqual(300, gm.State.player.cleanCash);      // 50 + 250
            Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford)); // Darlene: 4 bottles/day
            Assert.IsTrue(gm.State.log.Exists(e => e.type == WorldEventTypes.Laundered));
        }

        // ------------------------------------------------------------------ crate collection

        [Test]
        public void CollectCrate_MovesBottlesToPlayerUpToCapacity()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = DarleneOnTheSpur();
                rec.BottlesCount = 0;
                gm.AdvanceTicks(17); // tick 24: crate 4
                gm.AdvanceTicks(24); // tick 48: crate 8
                Assert.AreEqual(8, gm.CrateBottleCount(Slice.Ashford));
                rec.BottlesCount = 0; // production ticks raised OnBottlesChanged twice; only CollectCrate is under test below

                Assert.AreEqual(8, gm.CollectCrate(Slice.Ashford));
                Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford));
                Assert.AreEqual(8, gm.BottleCount);
                Assert.AreEqual(8, gm.BottleCountOf(Slice.ProductBourbon, 1.0f));
                Assert.AreEqual(1, gm.Bottles.Count);
                Assert.AreEqual(1, rec.BottlesCount);
                Assert.AreEqual(8, rec.LastCarriedBottles);
                Assert.AreEqual(0, rec.LastCrateBottles);

                gm.AdvanceTicks(24); // tick 72: crate 4
                gm.AdvanceTicks(24); // tick 96: crate 8
                Assert.AreEqual(8, gm.CrateBottleCount(Slice.Ashford));

                // Wave D: the same-key loose stack has room up to 20 pack units per slot -> all 8 move.
                Assert.AreEqual(8, gm.CollectCrate(Slice.Ashford));
                Assert.AreEqual(16, gm.BottleCount);
                Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford));
                Assert.AreEqual(1, gm.Bottles.Count, "16 loose bottles merged into one slot");

                BottleStock taken;
                Assert.IsTrue(gm.TryTakeBottle(out taken).success); // carried 15
                Assert.AreEqual(0, gm.CollectCrate(Slice.Ashford), "crate empty");
                Assert.AreEqual(15, gm.BottleCount);
                Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford));

                // Fill the remaining hotbar room: 160 pack units total in 8 slots, then refuse.
                for (int i = 0; i < 145; i++) Assert.IsTrue(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
                Assert.AreEqual(160, gm.BottleCount);
                Assert.AreEqual(8, gm.Bottles.Count, "8 slots x 20 loose units");
                Assert.IsFalse(gm.AddBottle(Slice.ProductBourbon, 1.0f).success);
                Assert.AreEqual(160, gm.BottleCount);

                Assert.AreEqual(0, gm.CollectCrate("nowhere"));
                Assert.IsNull(gm.GetCrate("nowhere"));
                Assert.AreEqual(0, gm.CrateBottleCount("nowhere"));
            }
        }

        [Test]
        public void CollectCrate_TakesFrontOfCrateFirst_MergesIntoLists()
        {
            // Wave D slot model: 2 slots x 3 pack units. The crate holds 4 x 100 and 4 x 80.
            // Collecting fills slot 1 (3 x 100), puts the 4th 100 into slot 2, then the 80 key
            // would need a third slot -> collection stops at 4 bottles.
            BalanceConfig cfg = Slice.NewConfig();
            cfg.hotbarSlots = 2;
            cfg.itemStackLimit = 3;
            WorldCatalog catalog = Slice.BuildCatalog();
            GameManager gm = DarleneOnTheSpur(cfg, catalog);

            gm.AdvanceTicks(17); // tick 24: crate [100 x4]
            catalog.FindUnderlink(Slice.Darlene).bottleQuality = 0.8f; // next day's bottles are "low" quality
            gm.AdvanceTicks(24); // tick 48: crate [100 x4, 80 x4]

            Assert.AreEqual(8, gm.CrateBottleCount(Slice.Ashford));
            Assert.AreEqual(2, gm.GetCrate(Slice.Ashford).Count);
            Assert.AreEqual(100, gm.GetCrate(Slice.Ashford)[0].qualityPercent);
            Assert.AreEqual(80, gm.GetCrate(Slice.Ashford)[1].qualityPercent);

            Assert.AreEqual(4, gm.CollectCrate(Slice.Ashford), "3 x 100 in slot 1 + 1 x 100 in slot 2; the 80 key needs a 3rd slot");
            Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford), "4 x 80 stay in the crate");
            Assert.AreEqual(1, gm.GetCrate(Slice.Ashford).Count);
            Assert.AreEqual(80, gm.GetCrate(Slice.Ashford)[0].qualityPercent);
            Assert.AreEqual(4, gm.GetCrate(Slice.Ashford)[0].count);

            Assert.AreEqual(4, gm.BottleCountOf(Slice.ProductBourbon, 1.0f));
            Assert.AreEqual(0, gm.BottleCountOf(Slice.ProductBourbon, 0.8f));
            Assert.AreEqual(2, gm.Bottles.Count);
            Assert.AreEqual(100, gm.Bottles[0].qualityPercent);
            Assert.AreEqual(100, gm.Bottles[1].qualityPercent);
            Assert.AreEqual(3, gm.Bottles[0].count);
            Assert.AreEqual(1, gm.Bottles[1].count);
        }

        [Test]
        public void BottleStocks_Normalise_RepairsStacks()
        {
            List<BottleStock> list = new List<BottleStock>
            {
                null,                                                                   // dropped
                new BottleStock("bourbon", 100, 2),                                     // plain, stays at index 0
                new BottleStock(null, 80, 1),                                           // productId fixed to ""
                new BottleStock("bourbon", 100, 3),                                     // plain duplicate of index 0 -> merged (2 + 3 = 5), removed
                new BottleStock("bourbon", new[] { "pickle_juice", "hot_sauce" }, 100, 1), // mixed, order kept: [pickle_juice, hot_sauce]
                new BottleStock("bourbon", new[] { "pickle_juice", "hot_sauce", null }, 100, 2), // same order (+ a null id) -> merged (1 + 2 = 3)
                new BottleStock("bourbon", new[] { "hot_sauce", "pickle_juice" }, 100, 4), // reversed order = a DIFFERENT recipe -> own stack, not merged
                new BottleStock("bourbon", new[] { "hot_sauce", "", "pickle_juice" }, 100, 1), // same reversed order (+ an empty id) -> merges into the reversed stack (4 + 1 = 5)
                new BottleStock("bourbon", 120, 0),                                     // zero count -> dropped
                new BottleStock("bourbon", 100, -4)                                     // negative count -> dropped
            };

            BottleStocks.Normalise(list);

            Assert.AreEqual(4, list.Count);
            Assert.AreEqual("bourbon", list[0].productId);
            Assert.AreEqual(100, list[0].qualityPercent);
            Assert.AreEqual(5, list[0].count);
            Assert.AreEqual(0, list[0].ingredientIds.Count); // plain stack was not merged with the mixed one
            Assert.AreEqual("", list[1].productId);
            Assert.AreEqual(80, list[1].qualityPercent);
            Assert.AreEqual(1, list[1].count);
            Assert.AreEqual("bourbon", list[2].productId);
            Assert.AreEqual(3, list[2].count);
            Assert.AreEqual(2, list[2].ingredientIds.Count);
            Assert.AreEqual("pickle_juice", list[2].ingredientIds[0]); // stored addition order preserved
            Assert.AreEqual("hot_sauce", list[2].ingredientIds[1]);
            Assert.AreEqual(5, list[3].count, "reversed order stays a separate stack");
            Assert.AreEqual("hot_sauce", list[3].ingredientIds[0]); // null/empty dropped, order kept
            Assert.AreEqual("pickle_juice", list[3].ingredientIds[1]);
        }
    }
}
