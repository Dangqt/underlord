using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    [TestFixture]
    public class MixCalculatorTests
    {
        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _cfg = Slice.NewConfig();
            _catalog = Slice.BuildCatalog();
        }

        private static MixedBatch Batch(float quality, params string[] ingredients)
        {
            return new MixedBatch(Slice.ProductBourbon, ingredients, quality);
        }

        private MixResult Eval(MixedBatch batch, float phase)
        {
            return MixCalculator.Evaluate(batch, _cfg, _catalog, phase);
        }

        [Test]
        public void BaseBottle_Day_StandardQuality_IsBaseValue()
        {
            MixResult r = Eval(Batch(1.0f), 1.0f);
            Assert.IsTrue(r.valid, r.error);
            Assert.AreEqual(18, r.price);
            Assert.AreEqual(18, r.baseValue);
            Assert.AreEqual(0, r.valueAddTotal);
            Assert.AreEqual(0, r.ingredientCount);
            Assert.AreEqual("", r.dominantEffectId);
            Assert.AreEqual("", r.dominantIngredientId);
        }

        [Test]
        public void NullBatch_IsRejected()
        {
            MixResult r = MixCalculator.Evaluate(null, _cfg, _catalog, 1.0f);
            Assert.IsFalse(r.valid);
            Assert.IsNotNull(r.error);
        }

        [Test]
        public void IngredientValueAdd_IsSummed()
        {
            // 18 + hot_sauce 5 + pickle_juice 3 + cough_syrup 6 = 32
            MixResult r = Eval(Batch(1.0f, "hot_sauce", "pickle_juice", "cough_syrup"), 1.0f);
            Assert.IsTrue(r.valid, r.error);
            Assert.AreEqual(14, r.valueAddTotal);
            Assert.AreEqual(32, r.price);
            Assert.AreEqual(3, r.ingredientCount);
        }

        [Test]
        public void AllThreeShakeQualities_Scale_AndRound()
        {
            // value 23 (18 + 5 hot_sauce)
            // 0.8 -> 18.4 -> 18 ; 1.0 -> 23 ; 1.2 -> 27.6 -> 28
            Assert.AreEqual(18, Eval(Batch(0.8f, "hot_sauce"), 1.0f).price);
            Assert.AreEqual(23, Eval(Batch(1.0f, "hot_sauce"), 1.0f).price);
            Assert.AreEqual(28, Eval(Batch(1.2f, "hot_sauce"), 1.0f).price);
            Assert.AreEqual(0.8f, Eval(Batch(0.8f), 1.0f).quality);
            Assert.AreEqual(1.0f, Eval(Batch(1.0f), 1.0f).quality);
            Assert.AreEqual(1.2f, Eval(Batch(1.2f), 1.0f).quality);
        }

        [Test]
        public void NightPhase_MultipliesBy1Point5()
        {
            // 23 * 1.0 * 1.5 = 34.5 -> 35 (AwayFromZero)
            Assert.AreEqual(35, Eval(Batch(1.0f, "hot_sauce"), 1.5f).price);
            // 26 * 0.8 * 1.5 = 31.2 -> 31
            Assert.AreEqual(31, Eval(Batch(0.8f, "hot_sauce", "pickle_juice"), 1.5f).price);
            // 26 * 1.2 * 1.5 = 46.8 -> 47
            Assert.AreEqual(47, Eval(Batch(1.2f, "hot_sauce", "pickle_juice"), 1.5f).price);
        }

        [Test]
        public void Rounding_IsMidpointAwayFromZero()
        {
            // 18 + 7 chili_honey = 25 ; 25 * 1.0 * 1.5 = 37.5 -> 38 (not 37 banker's rounding)
            Assert.AreEqual(38, Eval(Batch(1.0f, "chili_honey"), 1.5f).price);
            // 18 + 6 cough_syrup = 24 ; 24 * 1.0 * 1.5 = 36 exact
            Assert.AreEqual(36, Eval(Batch(1.0f, "cough_syrup"), 1.5f).price);
            // 17 * 1.5 = 25.5 -> 26
            List<ProductData> products = new List<ProductData> { new ProductData { id = "odd", baseValue = 17, maxIngredients = 3 } };
            MixResult r = MixCalculator.Evaluate(new MixedBatch("odd", new string[0], 1.0f), _cfg, products, _catalog.ingredients, 1.5f);
            Assert.IsTrue(r.valid, r.error);
            Assert.AreEqual(25.5, r.rawPrice, 1e-9);
            Assert.AreEqual(26, r.price);
        }

        [Test]
        public void PhaseMultiplier_FromTick_DayAndNight()
        {
            // Day 07:00..18:59 -> 1.0 (ticks 7..18), night 19:00..06:59 -> 1.5 (ticks 19..23, 0..6)
            Assert.AreEqual(1.0f, GameClock.PhaseMultiplier(7, _cfg));
            Assert.AreEqual(1.0f, GameClock.PhaseMultiplier(12, _cfg));
            Assert.AreEqual(1.0f, GameClock.PhaseMultiplier(18, _cfg));
            Assert.AreEqual(1.5f, GameClock.PhaseMultiplier(19, _cfg));
            Assert.AreEqual(1.5f, GameClock.PhaseMultiplier(23, _cfg));
            Assert.AreEqual(1.5f, GameClock.PhaseMultiplier(0, _cfg));
            Assert.AreEqual(1.5f, GameClock.PhaseMultiplier(6, _cfg));
            Assert.AreEqual(1.0f, GameClock.PhaseMultiplier(31, _cfg)); // next day 07:00

            MixedBatch batch = Batch(1.0f, "hot_sauce");
            Assert.AreEqual(23, MixCalculator.EvaluateAtTick(batch, _cfg, _catalog, 12).price);
            Assert.AreEqual(35, MixCalculator.EvaluateAtTick(batch, _cfg, _catalog, 20).price);
        }

        [Test]
        public void MoreThanThreeIngredients_IsRejected()
        {
            MixResult ok = Eval(Batch(1.0f, "hot_sauce", "pickle_juice", "cough_syrup"), 1.0f);
            Assert.IsTrue(ok.valid, ok.error);

            MixResult bad = Eval(Batch(1.0f, "hot_sauce", "pickle_juice", "cough_syrup", "energy_drink"), 1.0f);
            Assert.IsFalse(bad.valid);
            Assert.IsTrue(bad.error.Contains("too many"), bad.error);
        }

        [Test]
        public void ProductMaxIngredients_IsRespected()
        {
            List<ProductData> products = new List<ProductData> { new ProductData { id = "small", baseValue = 10, maxIngredients = 2 } };
            MixResult r = MixCalculator.Evaluate(new MixedBatch("small", new[] { "hot_sauce", "pickle_juice", "cough_syrup" }, 1.0f), _cfg, products, _catalog.ingredients, 1.0f);
            Assert.IsFalse(r.valid);
            Assert.IsTrue(r.error.Contains("too many"), r.error);
        }

        [Test]
        public void UnknownOrNullIds_AreRejected()
        {
            MixResult unknownIngredient = Eval(Batch(1.0f, "hot_sauce", "unobtainium"), 1.0f);
            Assert.IsFalse(unknownIngredient.valid);
            Assert.IsTrue(unknownIngredient.error.Contains("unknown ingredient"), unknownIngredient.error);

            MixedBatch nullIdBatch = new MixedBatch();
            nullIdBatch.productId = Slice.ProductBourbon;
            nullIdBatch.quality = 1.0f;
            nullIdBatch.ingredientIds = new List<string> { null };
            MixResult nullIngredient = Eval(nullIdBatch, 1.0f);
            Assert.IsFalse(nullIngredient.valid);
            Assert.IsTrue(nullIngredient.error.Contains("unknown ingredient"), nullIngredient.error);

            MixedBatch emptyIdBatch = new MixedBatch();
            emptyIdBatch.productId = Slice.ProductBourbon;
            emptyIdBatch.quality = 1.0f;
            emptyIdBatch.ingredientIds = new List<string> { "" };
            Assert.IsFalse(Eval(emptyIdBatch, 1.0f).valid);

            MixedBatch unknownProduct = new MixedBatch("not_a_product", new string[0], 1.0f);
            MixResult badProduct = Eval(unknownProduct, 1.0f);
            Assert.IsFalse(badProduct.valid);
            Assert.IsTrue(badProduct.error.Contains("unknown product"), badProduct.error);
        }

        [Test]
        public void DominantEffect_IsHighestPotency()
        {
            // hot_sauce potency 80 (big_head), energy_drink 60 (neon_glow), cough_syrup 40 (hoppy)
            MixResult r = Eval(Batch(1.0f, "cough_syrup", "energy_drink", "hot_sauce"), 1.0f);
            Assert.IsTrue(r.valid, r.error);
            Assert.AreEqual("hot_sauce", r.dominantIngredientId);
            Assert.AreEqual(Slice.EffectBigHead, r.dominantEffectId);
            Assert.AreEqual(80, r.dominantPotency);

            MixResult neon = Eval(Batch(1.0f, "energy_drink", "cough_syrup"), 1.0f);
            Assert.AreEqual("energy_drink", neon.dominantIngredientId);
            Assert.AreEqual(Slice.EffectNeonGlow, neon.dominantEffectId);
        }

        [Test]
        public void DominantEffect_TieBreak_FirstAddedWins()
        {
            // hot_sauce (80, big_head) vs pickle_juice (80, hoppy): equal potency -> the ingredient
            // added FIRST stays dominant (order rule O2; no effectId/id comparison any more).
            MixResult a = Eval(Batch(1.0f, "hot_sauce", "pickle_juice"), 1.0f);
            MixResult b = Eval(Batch(1.0f, "pickle_juice", "hot_sauce"), 1.0f);
            Assert.AreEqual("hot_sauce", a.dominantIngredientId);
            Assert.AreEqual(Slice.EffectBigHead, a.dominantEffectId);
            Assert.AreEqual("pickle_juice", b.dominantIngredientId);
            Assert.AreEqual(Slice.EffectHoppy, b.dominantEffectId);
            Assert.AreEqual("dominant_tie", a.orderRuleId);
            Assert.AreEqual("dominant_tie", b.orderRuleId);
            Assert.IsTrue(a.orderNote.Contains("Hot Sauce added first"), a.orderNote);
            Assert.IsTrue(b.orderNote.Contains("Pickle Juice added first"), b.orderNote);
            // Neither order fires a reaction pair, so the value side is identical.
            Assert.AreEqual(0, a.orderBonusValue);
            Assert.AreEqual(0, b.orderBonusValue);
            Assert.AreEqual(a.price, b.price);

            // chili_honey (80, big_head) vs hot_sauce (80, big_head): same effect, first added wins
            // the dominant ingredient too; and only chili_honey BEFORE hot_sauce fires the
            // Slow Burn reaction (+6 in the Slice fixture).
            MixResult c = Eval(Batch(1.0f, "hot_sauce", "chili_honey"), 1.0f);
            MixResult d = Eval(Batch(1.0f, "chili_honey", "hot_sauce"), 1.0f);
            Assert.AreEqual("hot_sauce", c.dominantIngredientId);
            Assert.AreEqual("chili_honey", d.dominantIngredientId);
            Assert.AreEqual(Slice.EffectBigHead, c.dominantEffectId);
            Assert.AreEqual(Slice.EffectBigHead, d.dominantEffectId);
            Assert.AreEqual(0, c.orderBonusValue);
            Assert.AreEqual(6, d.orderBonusValue);
            Assert.AreEqual(30, c.price); // 18 + 5 + 7 = 30
            Assert.AreEqual(36, d.price); // 18 + 5 + 7 + 6 = 36
            Assert.AreEqual("reaction,dominant_tie", d.orderRuleId);
            Assert.AreEqual("Reaction: Chili Honey before Hot Sauce (+$6); Tie: Chili Honey added first sets the dominant effect", d.orderNote);
        }

        [Test]
        public void ShakeQuality_IsSnappedOrRejected()
        {
            MixResult low = Eval(Batch(0.81f), 1.0f);
            Assert.IsTrue(low.valid, low.error);
            Assert.AreEqual(0.8f, low.quality);
            Assert.AreEqual(14, low.price); // 18 * 0.8 = 14.4 -> 14

            MixResult standard = Eval(Batch(1.04f), 1.0f);
            Assert.IsTrue(standard.valid, standard.error);
            Assert.AreEqual(1.0f, standard.quality);

            MixResult high = Eval(Batch(1.24f), 1.0f);
            Assert.IsTrue(high.valid, high.error);
            Assert.AreEqual(1.2f, high.quality);

            MixResult bad = Eval(Batch(0.9f), 1.0f);
            Assert.IsFalse(bad.valid);
            Assert.IsTrue(bad.error.Contains("shake quality"), bad.error);

            Assert.IsFalse(Eval(Batch(0.86f), 1.0f).valid);
            Assert.IsFalse(Eval(Batch(float.NaN), 1.0f).valid);
        }

        [Test]
        public void IsShakeQuality_AcceptsOnlyCanonicalValues()
        {
            Assert.IsTrue(MixCalculator.IsShakeQuality(0.8f, _cfg));
            Assert.IsTrue(MixCalculator.IsShakeQuality(1.0f, _cfg));
            Assert.IsTrue(MixCalculator.IsShakeQuality(1.2f, _cfg));
            Assert.IsFalse(MixCalculator.IsShakeQuality(0.99f, _cfg));
            Assert.IsFalse(MixCalculator.IsShakeQuality(1.5f, _cfg));
        }

        [Test]
        public void QualityPercent_Helpers_ForBottleStock()
        {
            int percent;
            Assert.IsTrue(MixCalculator.TryQualityPercent(0.8f, _cfg, out percent));
            Assert.AreEqual(80, percent);
            Assert.IsTrue(MixCalculator.TryQualityPercent(1.0f, _cfg, out percent));
            Assert.AreEqual(100, percent);
            Assert.IsTrue(MixCalculator.TryQualityPercent(1.2f, _cfg, out percent));
            Assert.AreEqual(120, percent);
            Assert.IsTrue(MixCalculator.TryQualityPercent(1.04f, _cfg, out percent)); // snaps to 1.0
            Assert.AreEqual(100, percent);
            Assert.IsFalse(MixCalculator.TryQualityPercent(0.9f, _cfg, out percent));

            Assert.AreEqual(0.8f, MixCalculator.QualityFromPercent(80));
            Assert.AreEqual(1.0f, MixCalculator.QualityFromPercent(100));
            Assert.AreEqual(1.2f, MixCalculator.QualityFromPercent(120));
            Assert.AreEqual(100, MixCalculator.StandardQualityPercent(_cfg));

            Assert.IsTrue(MixCalculator.IsQualityPercent(80, _cfg));
            Assert.IsTrue(MixCalculator.IsQualityPercent(100, _cfg));
            Assert.IsTrue(MixCalculator.IsQualityPercent(120, _cfg));
            Assert.IsFalse(MixCalculator.IsQualityPercent(85, _cfg));
            Assert.IsFalse(MixCalculator.IsQualityPercent(0, _cfg));
        }

        [Test]
        public void RecipeKey_PreservesAdditionOrder_AndIgnoresQuality()
        {
            // Order-sensitive mixing: [pickle_juice, hot_sauce] and [hot_sauce, pickle_juice] are
            // different recipes (a reordered recipe earns its own first-sale XP).
            string a = MixCalculator.RecipeKey(Batch(0.8f, "pickle_juice", "hot_sauce"));
            string b = MixCalculator.RecipeKey(Batch(1.2f, "hot_sauce", "pickle_juice"));
            Assert.AreEqual("bourbon|pickle_juice,hot_sauce", a);
            Assert.AreEqual("bourbon|hot_sauce,pickle_juice", b);
            Assert.AreNotEqual(a, b);

            // Quality is still not part of the key: same order, other quality -> same key.
            string sameOrderOtherQuality = MixCalculator.RecipeKey(Batch(1.0f, "pickle_juice", "hot_sauce"));
            Assert.AreEqual(a, sameOrderOtherQuality);

            string plainA = MixCalculator.RecipeKey(Batch(1.0f));
            string plainB = MixCalculator.RecipeKey(Batch(0.8f));
            Assert.AreEqual("bourbon|", plainA);
            Assert.AreEqual(plainA, plainB);
        }

        [Test]
        public void InvalidPhase_IsRejected()
        {
            Assert.IsFalse(Eval(Batch(1.0f), 0f).valid);
            Assert.IsFalse(Eval(Batch(1.0f), -1.5f).valid);
            Assert.IsFalse(Eval(Batch(1.0f), float.NaN).valid);
        }
    }
}
