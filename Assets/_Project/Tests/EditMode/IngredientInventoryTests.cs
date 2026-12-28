using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// T-035: Core ingredient inventory — PlayerProgress.ingredients (flat IngredientStock stacks),
    /// GameManager.AddIngredient / TryAddIngredient / TryConsumeIngredient / GetIngredientCount /
    /// IngredientTotal / ClearIngredients, BalanceConfig.ingredientCapPerKind, OnIngredientsChanged.
    /// </summary>
    [TestFixture]
    public class IngredientInventoryTests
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
        public void AddIngredient_ValidatesMergesAndRaisesEvent()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                Assert.AreEqual(0, gm.IngredientTotal);
                Assert.AreEqual(0, gm.Ingredients.Count);
                Assert.AreEqual(20, gm.IngredientCapacityPerKind);
                rec.IngredientEvents = 0;

                CoreResult a = gm.AddIngredient("hot_sauce");
                Assert.IsTrue(a.success, a.error);
                Assert.AreEqual(1, gm.GetIngredientCount("hot_sauce"));
                Assert.IsTrue(gm.AddIngredient("hot_sauce", 2).success);
                Assert.AreEqual(3, gm.GetIngredientCount("hot_sauce"));
                Assert.AreEqual(1, gm.Ingredients.Count); // merged stack, not one entry per item
                Assert.AreEqual("hot_sauce", gm.Ingredients[0].ingredientId);
                Assert.AreEqual(3, gm.Ingredients[0].count);

                Assert.IsTrue(gm.TryAddIngredient("pickle_juice", 4).success);
                Assert.AreEqual(2, gm.Ingredients.Count);
                Assert.AreEqual(7, gm.IngredientTotal);
                Assert.AreEqual(4, gm.GetIngredientCount("pickle_juice"));
                Assert.AreEqual(0, gm.GetIngredientCount("energy_drink"));
                Assert.AreEqual(0, gm.GetIngredientCount("nope"));
                Assert.AreEqual(0, gm.GetIngredientCount(null));
                Assert.AreEqual(3, rec.IngredientEvents); // one per successful add
                Assert.AreEqual("pickle_juice", rec.LastIngredientId);
                Assert.AreEqual(4, rec.LastIngredientCount);

                string before = StateSnapshot.Dump(gm.State);
                CoreResult unknown = gm.AddIngredient("unobtainium");
                Assert.IsFalse(unknown.success);
                Assert.IsTrue(unknown.error.Contains("unknown ingredient"), unknown.error);
                CoreResult nullId = gm.AddIngredient(null, 1);
                Assert.IsFalse(nullId.success);
                Assert.IsTrue(nullId.error.Contains("unknown ingredient"), nullId.error);
                CoreResult zero = gm.AddIngredient("hot_sauce", 0);
                Assert.IsFalse(zero.success);
                Assert.IsTrue(zero.error.Contains("count must be >= 1"), zero.error);
                CoreResult negative = gm.AddIngredient("hot_sauce", -3);
                Assert.IsFalse(negative.success);
                Assert.AreEqual(before, StateSnapshot.Dump(gm.State)); // failures are atomic
                Assert.AreEqual(3, rec.IngredientEvents);             // and raise no event
            }
        }

        [Test]
        public void AddIngredient_CapPerKind_IsConfigDriven()
        {
            GameManager gm = Slice.NewGame();
            Assert.IsTrue(gm.AddIngredient("hot_sauce", 15).success);
            Assert.IsTrue(gm.AddIngredient("hot_sauce", 5).success);
            Assert.AreEqual(20, gm.GetIngredientCount("hot_sauce"));

            string before = StateSnapshot.Dump(gm.State);
            CoreResult over = gm.AddIngredient("hot_sauce", 1);
            Assert.IsFalse(over.success);
            Assert.IsTrue(over.error.Contains("ingredient cap reached (20)"), over.error);
            CoreResult bulkOver = gm.AddIngredient("hot_sauce", 5);
            Assert.IsFalse(bulkOver.success);
            Assert.AreEqual(before, StateSnapshot.Dump(gm.State)); // atomic: nothing added
            Assert.AreEqual(20, gm.GetIngredientCount("hot_sauce"));

            // The cap is per kind: another ingredient still fits.
            Assert.IsTrue(gm.AddIngredient("pickle_juice", 20).success);
            Assert.AreEqual(40, gm.IngredientTotal);

            BalanceConfig smallCfg = Slice.NewConfig();
            smallCfg.ingredientCapPerKind = 3;
            GameManager small = Slice.NewGame(smallCfg);
            Assert.AreEqual(3, small.IngredientCapacityPerKind);
            Assert.IsTrue(small.AddIngredient("cough_syrup", 3).success);
            CoreResult smallOver = small.AddIngredient("cough_syrup");
            Assert.IsFalse(smallOver.success);
            Assert.IsTrue(smallOver.error.Contains("ingredient cap reached (3)"), smallOver.error);
            Assert.AreEqual(3, small.GetIngredientCount("cough_syrup"));

            BalanceConfig uncappedCfg = Slice.NewConfig();
            uncappedCfg.ingredientCapPerKind = 0; // <= 0 = unlimited
            GameManager uncapped = Slice.NewGame(uncappedCfg);
            Assert.IsTrue(uncapped.AddIngredient("chili_honey", 25).success);
            Assert.AreEqual(25, uncapped.GetIngredientCount("chili_honey"));
        }

        [Test]
        public void TryConsumeIngredient_IsAtomic_AndRemovesEmptiedStack()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                gm.AddIngredient("hot_sauce", 3);
                gm.AddIngredient("pickle_juice", 1);
                rec.IngredientEvents = 0;

                Assert.IsTrue(gm.TryConsumeIngredient("hot_sauce", 2));
                Assert.AreEqual(1, gm.GetIngredientCount("hot_sauce"));
                Assert.AreEqual(2, gm.IngredientTotal);
                Assert.AreEqual(1, rec.IngredientEvents);
                Assert.AreEqual("hot_sauce", rec.LastIngredientId);
                Assert.AreEqual(1, rec.LastIngredientCount);

                string before = StateSnapshot.Dump(gm.State);
                Assert.IsFalse(gm.TryConsumeIngredient("hot_sauce", 2));      // only 1 in stock -> atomic fail
                Assert.IsFalse(gm.TryConsumeIngredient("energy_drink", 1));   // none in stock
                Assert.IsFalse(gm.TryConsumeIngredient("hot_sauce", 0));
                Assert.IsFalse(gm.TryConsumeIngredient("hot_sauce", -1));
                Assert.IsFalse(gm.TryConsumeIngredient(null, 1));
                Assert.IsFalse(gm.TryConsumeIngredient("unobtainium", 1));
                Assert.AreEqual(before, StateSnapshot.Dump(gm.State)); // nothing changed
                Assert.AreEqual(1, rec.IngredientEvents);              // no events on failure

                Assert.IsTrue(gm.TryConsumeIngredient("hot_sauce"));   // default count 1 -> stack emptied and removed
                Assert.AreEqual(0, gm.GetIngredientCount("hot_sauce"));
                Assert.AreEqual(1, gm.Ingredients.Count);              // only pickle_juice left
                Assert.AreEqual("pickle_juice", gm.Ingredients[0].ingredientId);
                Assert.AreEqual(2, rec.IngredientEvents);
                Assert.AreEqual("hot_sauce", rec.LastIngredientId);
                Assert.AreEqual(0, rec.LastIngredientCount);

                Assert.IsTrue(gm.TryConsumeIngredient("pickle_juice", 1));
                Assert.AreEqual(0, gm.Ingredients.Count);
                Assert.AreEqual(0, gm.IngredientTotal);
                Assert.IsFalse(gm.TryConsumeIngredient("pickle_juice", 1));
            }
        }

        [Test]
        public void ClearIngredients_EmptiesAndRaisesBulkEvent()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                rec.IngredientEvents = 0;
                gm.ClearIngredients(); // already empty -> no event
                Assert.AreEqual(0, rec.IngredientEvents);

                gm.AddIngredient("hot_sauce", 2);
                gm.AddIngredient("chili_honey", 1);
                rec.IngredientEvents = 0;

                gm.ClearIngredients();

                Assert.AreEqual(0, gm.IngredientTotal);
                Assert.AreEqual(0, gm.Ingredients.Count);
                Assert.AreEqual(1, rec.IngredientEvents);
                Assert.AreEqual("", rec.LastIngredientId); // bulk change
                Assert.AreEqual(0, rec.LastIngredientCount);

                gm.ClearIngredients();
                Assert.AreEqual(1, rec.IngredientEvents);
            }
        }

        [Test]
        public void IngredientAdds_AreDeterministic()
        {
            GameManager a = Slice.NewGame();
            GameManager b = Slice.NewGame();
            a.AddIngredient("hot_sauce", 2);
            a.AddIngredient("pickle_juice", 3);
            a.TryConsumeIngredient("hot_sauce", 1);
            b.AddIngredient("hot_sauce", 2);
            b.AddIngredient("pickle_juice", 3);
            b.TryConsumeIngredient("hot_sauce", 1);
            Assert.AreEqual(StateSnapshot.Dump(a.State), StateSnapshot.Dump(b.State));
            Assert.AreEqual(4, a.IngredientTotal);
            Assert.AreEqual(4, b.IngredientTotal);
        }

        [Test]
        public void IngredientStocks_Normalise_RepairsList_AndSaveMigrationFillsMissingList()
        {
            List<IngredientStock> list = new List<IngredientStock>
            {
                null,                                   // dropped
                new IngredientStock("hot_sauce", 2),    // stays at index 0
                new IngredientStock(null, 4),           // blank id -> dropped
                new IngredientStock("", 5),             // blank id -> dropped
                new IngredientStock("hot_sauce", 3),    // duplicate -> merged (2 + 3 = 5), removed
                new IngredientStock("pickle_juice", 0), // zero -> dropped
                new IngredientStock("chili_honey", -2), // negative -> dropped
                new IngredientStock("energy_drink", 1)  // kept
            };

            IngredientStocks.Normalise(list);

            Assert.AreEqual(2, list.Count);
            Assert.AreEqual("hot_sauce", list[0].ingredientId);
            Assert.AreEqual(5, list[0].count);
            Assert.AreEqual("energy_drink", list[1].ingredientId);
            Assert.AreEqual(1, list[1].count);
            Assert.AreEqual(6, IngredientStocks.Total(list));
            Assert.AreEqual(5, IngredientStocks.CountOf(list, "hot_sauce"));
            Assert.AreEqual(0, IngredientStocks.CountOf(list, "pickle_juice"));
            Assert.AreEqual(0, IngredientStocks.Total(null));
            Assert.IsFalse(IngredientStocks.TryConsume(null, "hot_sauce", 1));

            WorldState state = new WorldState();
            state.player = new PlayerProgress { ingredients = null };
            SaveMigration.Normalise(state);
            Assert.IsNotNull(state.player.ingredients);
            Assert.AreEqual(0, state.player.ingredients.Count);
        }
    }
}
