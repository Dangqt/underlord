using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Order-sensitive mixing ("pour order") in Core — MixCalculator order layer O1-O3:
    ///   O1 reaction pairs: A poured directly before its reactionPartnerId B adds
    ///      reactionBonusValue to the batch value (positive = reaction, negative = clash);
    ///      reverse order or a third ingredient between A and B loses the reaction.
    ///   O2 dominant tie-break: highest potency wins; on a tie the FIRST-ADDED ingredient stays
    ///      dominant.
    ///   O3 mutation chain trigger: the chain walks the batch in addition order, so the
    ///      first-added trigger wins when two ingredients compete for the same chain step.
    /// The "real" catalog below copies the seeded ingredient rows (CoreDataSeeder) for every
    /// authored reaction pair and the real mutation rules used by the chain assertions, so the
    /// A-before-B vs B-before-A tests exercise real catalog pairs (Chili Honey / Hot Sauce,
    /// Blue Lotus / Cloud Berry, Mint Shiver / Ember Root, ...). Persistence tests use the Slice
    /// fixture (chili_honey -> hot_sauce +6).
    /// </summary>
    [TestFixture]
    public class OrderSensitivityTests
    {
        private BalanceConfig _cfg;
        private WorldCatalog _real;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _real = BuildRealCatalog();
            _catalog = Slice.BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        // ------------------------------------------------------------------ real seeded catalog fixture

        private static void AddEffect(WorldCatalog c, string id, string name)
        {
            c.effects.Add(new EffectData { id = id, displayName = name });
        }

        private static void AddIng(WorldCatalog c, string id, string name, int cost, int valueAdd, int potency, string effectId, string partner, int bonus)
        {
            c.ingredients.Add(new IngredientData
            {
                id = id,
                displayName = name,
                cost = cost,
                valueAdd = valueAdd,
                potency = potency,
                effectId = effectId,
                liquidColor = new ColorRGBA(0.5f, 0.5f, 0.5f, 1f),
                reactionPartnerId = partner ?? "",
                reactionBonusValue = bonus
            });
        }

        private static void AddRule(WorldCatalog c, string baseEffectId, string ingredientId, string resultingEffectId, float crazeWeight)
        {
            c.mutationRules.Add(new MutationRuleData { baseEffectId = baseEffectId, ingredientId = ingredientId, resultingEffectId = resultingEffectId, crazeWeight = crazeWeight });
        }

        /// <summary>Seeded values (CoreDataSeeder + order reaction pairs) needed by these tests.</summary>
        private static WorldCatalog BuildRealCatalog()
        {
            WorldCatalog c = new WorldCatalog();
            c.products.Add(new ProductData { id = "bourbon", displayName = "Small-Batch Bourbon", baseCost = 10, baseValue = 18, maxIngredients = 3 });

            string[] effects =
            {
                "big_head", "flaming", "dreamy", "foggy", "frosty", "neon_glow", "paranoid", "munchies", "hoppy",
                "heavy_lidded", "euphoric", "sugared", "fiery", "wired", "anti_gravity", "shrinking", "explosive"
            };
            for (int i = 0; i < effects.Length; i++) AddEffect(c, effects[i], effects[i]);

            // Real seeded ingredient rows (id, displayName, cost, valueAdd, potency, effectId) + reactions.
            AddIng(c, "hot_sauce", "Hot Sauce", 4, 5, 80, "big_head", "", 0);
            AddIng(c, "chili_honey", "Chili Honey", 6, 5, 55, "flaming", "hot_sauce", 6);        // Slow Burn
            AddIng(c, "blue_lotus", "Blue Lotus", 8, 6, 45, "dreamy", "cloud_berry", 5);         // Lotus Fog
            AddIng(c, "cloud_berry", "Cloud Berry", 6, 4, 45, "foggy", "", 0);
            AddIng(c, "mint_shiver", "Mint Shiver", 4, 3, 50, "frosty", "blue_lotus", 5);        // Frosted Lotus
            AddIng(c, "energy_drink", "Energy Drink", 3, 4, 70, "neon_glow", "jitter_bean", 5);  // Jitter Rush
            AddIng(c, "jitter_bean", "Jitter Bean", 4, 4, 65, "paranoid", "", 0);
            AddIng(c, "gasoline", "Gasoline", 3, 3, 48, "paranoid", "ember_root", 5);            // Wildfire
            AddIng(c, "ember_root", "Ember Root", 5, 4, 50, "fiery", "chili_honey", 4);          // Ember Honey
            AddIng(c, "honey_resin", "Honey Resin", 6, 4, 40, "munchies", "bloom_tonic", 4);     // Resin Bloom
            AddIng(c, "bloom_tonic", "Bloom Tonic", 7, 5, 70, "munchies", "", 0);
            AddIng(c, "copper_sulfate", "Copper Sulfate", 4, 2, 30, "hoppy", "flu_medicine", -3); // Metallic Curdle (clash)
            AddIng(c, "flu_medicine", "Flu Medicine", 4, 4, 42, "heavy_lidded", "", 0);
            AddIng(c, "glow_cap", "Glow Cap", 9, 6, 68, "euphoric", "soda", -4);                 // Fizz Kills the Glow (clash)
            AddIng(c, "soda", "Soda Pop", 2, 2, 35, "sugared", "", 0);
            AddIng(c, "cough_syrup", "Cough Syrup", 5, 6, 45, "hoppy", "", 0);
            AddIng(c, "pickle_juice", "Pickle Juice", 3, 3, 60, "hoppy", "", 0);
            AddIng(c, "donuts", "Day-Old Donuts", 3, 4, 38, "fuzzy", "", 0);
            AddIng(c, "ghost_pepper", "Ghost Pepper", 7, 5, 50, "wired", "", 0);
            AddIng(c, "mushroom_cap", "Mushroom Cap", 5, 3, 35, "munchies", "", 0);

            AddEffect(c, "fuzzy", "Fuzzy");

            // Real seeded mutation rules used by the chain-order assertions.
            AddRule(c, "big_head", "mint_shiver", "frosty", 0.20f);
            AddRule(c, "big_head", "ember_root", "fiery", 0.20f);
            AddRule(c, "big_head", "hush_moss", "mellow", 0.15f);
            AddRule(c, "hoppy", "soda", "anti_gravity", 0.25f);
            AddRule(c, "hoppy", "blue_lotus", "dreamy", 0.20f);
            AddRule(c, "anti_gravity", "donuts", "explosive", 0.30f);
            AddEffect(c, "mellow", "Mellow");
            return c;
        }

        private static MixedBatch Batch(float quality, params string[] ids)
        {
            return new MixedBatch("bourbon", ids, quality);
        }

        private MixResult Real(float quality, float phase, params string[] ids)
        {
            return MixCalculator.Evaluate(Batch(quality, ids), _cfg, _real, phase);
        }

        // ------------------------------------------------------------------ O1: reaction pairs (real catalog pairs)

        [Test]
        public void RealPair_ChiliHoneyBeforeHotSauce_BeatsReverseOrder()
        {
            // Real values: hot_sauce 5 / pot 80 big_head; chili_honey 5 / pot 55 flaming.
            MixResult slowBurn = Real(1.0f, 1.0f, "chili_honey", "hot_sauce");
            Assert.IsTrue(slowBurn.valid, slowBurn.error);
            Assert.AreEqual(10, slowBurn.valueAddTotal, "valueAddTotal stays the plain ingredient sum");
            Assert.AreEqual(6, slowBurn.orderBonusValue);
            Assert.AreEqual("reaction", slowBurn.orderRuleId);
            Assert.AreEqual("Reaction: Chili Honey before Hot Sauce (+$6)", slowBurn.orderNote);
            Assert.AreEqual(34, slowBurn.price); // 18 + 10 + 6 = 34
            Assert.AreEqual(34d, slowBurn.rawPrice, 1e-9);
            Assert.AreEqual("hot_sauce", slowBurn.dominantIngredientId);
            Assert.AreEqual("big_head", slowBurn.resolvedEffectId);
            Assert.AreEqual(1.0f, slowBurn.quality);

            MixResult reversed = Real(1.0f, 1.0f, "hot_sauce", "chili_honey");
            Assert.IsTrue(reversed.valid, reversed.error);
            Assert.AreEqual(10, reversed.valueAddTotal);
            Assert.AreEqual(0, reversed.orderBonusValue, "Hot Sauce before Chili Honey does not fire the Slow Burn rule");
            Assert.AreEqual("", reversed.orderRuleId);
            Assert.AreEqual("", reversed.orderNote);
            Assert.AreEqual(28, reversed.price); // 18 + 10
            Assert.AreEqual("hot_sauce", reversed.dominantIngredientId);

            Assert.AreNotEqual(slowBurn.price, reversed.price, "same multiset, different pour order -> different price");
            Assert.AreEqual(slowBurn.quality, reversed.quality, "order never changes the shake quality");
        }

        [Test]
        public void RealPair_BlueLotusBeforeCloudBerry_ChangesBothValueAndEffect()
        {
            // Real values: blue_lotus 6 / pot 45 dreamy; cloud_berry 4 / pot 45 foggy — equal potency (tie).
            MixResult lotusFirst = Real(1.0f, 1.0f, "blue_lotus", "cloud_berry");
            Assert.IsTrue(lotusFirst.valid, lotusFirst.error);
            Assert.AreEqual(5, lotusFirst.orderBonusValue);
            Assert.AreEqual(33, lotusFirst.price); // 18 + 6 + 4 + 5
            Assert.AreEqual("blue_lotus", lotusFirst.dominantIngredientId, "tie -> first added wins (O2)");
            Assert.AreEqual("dreamy", lotusFirst.dominantEffectId);
            Assert.AreEqual("dreamy", lotusFirst.resolvedEffectId);
            Assert.AreEqual("reaction,dominant_tie", lotusFirst.orderRuleId);
            Assert.IsTrue(lotusFirst.orderNote.Contains("Reaction: Blue Lotus before Cloud Berry (+$5)"), lotusFirst.orderNote);
            Assert.IsTrue(lotusFirst.orderNote.Contains("Tie: Blue Lotus added first sets the dominant effect"), lotusFirst.orderNote);

            MixResult berryFirst = Real(1.0f, 1.0f, "cloud_berry", "blue_lotus");
            Assert.IsTrue(berryFirst.valid, berryFirst.error);
            Assert.AreEqual(0, berryFirst.orderBonusValue);
            Assert.AreEqual(28, berryFirst.price); // 18 + 4 + 6
            Assert.AreEqual("cloud_berry", berryFirst.dominantIngredientId);
            Assert.AreEqual("foggy", berryFirst.dominantEffectId);
            Assert.AreEqual("foggy", berryFirst.resolvedEffectId);
            Assert.AreEqual("dominant_tie", berryFirst.orderRuleId);
            Assert.AreEqual("Tie: Cloud Berry added first sets the dominant effect", berryFirst.orderNote);

            Assert.AreNotEqual(lotusFirst.price, berryFirst.price);
            Assert.AreNotEqual(lotusFirst.resolvedEffectId, berryFirst.resolvedEffectId, "effect differs by pour order too");
        }

        [Test]
        public void Reaction_NeedsDirectAdjacency_ThirdIngredientBetweenBreaksIt()
        {
            // soda (2, pot 35 sugared) is not part of any reaction with these two.
            MixResult adjacent = Real(1.0f, 1.0f, "chili_honey", "hot_sauce", "soda");
            Assert.AreEqual(6, adjacent.orderBonusValue);
            Assert.AreEqual(36, adjacent.price); // 18 + 5 + 5 + 2 + 6

            MixResult between = Real(1.0f, 1.0f, "chili_honey", "soda", "hot_sauce");
            Assert.AreEqual(0, between.orderBonusValue, "a third ingredient between A and B breaks adjacency");
            Assert.AreEqual("", between.orderRuleId);
            Assert.AreEqual(30, between.price); // 18 + 5 + 2 + 5

            MixResult before = Real(1.0f, 1.0f, "soda", "chili_honey", "hot_sauce");
            Assert.AreEqual(6, before.orderBonusValue, "placing the third ingredient BEFORE the pair keeps the reaction");
            Assert.AreEqual(36, before.price);
        }

        [Test]
        public void Reaction_MultipleAdjacentPairsInOneBatch_Sum()
        {
            // mint_shiver (3, 50 frosty) before blue_lotus (6, 45 dreamy) before cloud_berry (4, 45 foggy):
            // Frosted Lotus +5 and Lotus Fog +5 both fire (O1), and mint_shiver (50) outranks on potency.
            MixResult combo = Real(1.0f, 1.0f, "mint_shiver", "blue_lotus", "cloud_berry");
            Assert.IsTrue(combo.valid, combo.error);
            Assert.AreEqual(13, combo.valueAddTotal);
            Assert.AreEqual(10, combo.orderBonusValue);
            Assert.AreEqual(41, combo.price); // 18 + 13 + 10
            Assert.AreEqual("reaction", combo.orderRuleId);
            Assert.IsTrue(combo.orderNote.Contains("Reaction: Mint Shiver before Blue Lotus (+$5)"), combo.orderNote);
            Assert.IsTrue(combo.orderNote.Contains("Reaction: Blue Lotus before Cloud Berry (+$5)"), combo.orderNote);
            Assert.AreEqual("mint_shiver", combo.dominantIngredientId);
            Assert.AreEqual("frosty", combo.resolvedEffectId);

            MixResult reversed = Real(1.0f, 1.0f, "cloud_berry", "blue_lotus", "mint_shiver");
            Assert.AreEqual(0, reversed.orderBonusValue);
            Assert.AreEqual(31, reversed.price); // 18 + 4 + 6 + 3
            Assert.AreEqual("frosty", reversed.resolvedEffectId, "same dominant (50 > 45), different value");
            Assert.AreNotEqual(combo.price, reversed.price);
        }

        [Test]
        public void ClashPairs_PenaliseValue_AndReportClash()
        {
            // copper_sulfate (2, 30 hoppy) before flu_medicine (4, 42 heavy_lidded): Metallic Curdle -3.
            MixResult curdle = Real(1.0f, 1.0f, "copper_sulfate", "flu_medicine");
            Assert.IsTrue(curdle.valid, curdle.error);
            Assert.AreEqual(6, curdle.valueAddTotal);
            Assert.AreEqual(-3, curdle.orderBonusValue);
            Assert.AreEqual("reaction_clash", curdle.orderRuleId);
            Assert.AreEqual("Clash: Copper Sulfate before Flu Medicine (-$3)", curdle.orderNote);
            Assert.AreEqual(21, curdle.price); // 18 + 6 - 3
            Assert.AreEqual("flu_medicine", curdle.dominantIngredientId);
            Assert.AreEqual("heavy_lidded", curdle.resolvedEffectId);

            MixResult clean = Real(1.0f, 1.0f, "flu_medicine", "copper_sulfate");
            Assert.AreEqual(0, clean.orderBonusValue);
            Assert.AreEqual("", clean.orderRuleId);
            Assert.AreEqual(24, clean.price); // 18 + 6
            Assert.AreEqual("heavy_lidded", clean.resolvedEffectId);

            // glow_cap (6, 68 euphoric) before soda (2, 35 sugared): Fizz Kills the Glow -4.
            MixResult fizz = Real(1.0f, 1.0f, "glow_cap", "soda");
            Assert.AreEqual(-4, fizz.orderBonusValue);
            Assert.AreEqual("reaction_clash", fizz.orderRuleId);
            Assert.AreEqual("Clash: Glow Cap before Soda Pop (-$4)", fizz.orderNote);
            Assert.AreEqual(22, fizz.price); // 18 + 6 + 2 - 4
            Assert.AreEqual("glow_cap", fizz.dominantIngredientId);
            MixResult sodaFirst = Real(1.0f, 1.0f, "soda", "glow_cap");
            Assert.AreEqual(26, sodaFirst.price); // 18 + 2 + 6
            Assert.AreEqual(0, sodaFirst.orderBonusValue);
        }

        [Test]
        public void OrderBonus_FlowsThroughQualityAndPhaseMultiplier()
        {
            // (18 + 10 + 6) * 1.2 = 40.8 -> 41 (AwayFromZero); reverse (18 + 10) * 1.2 = 33.6 -> 34
            Assert.AreEqual(41, Real(1.2f, 1.0f, "chili_honey", "hot_sauce").price);
            Assert.AreEqual(34, Real(1.2f, 1.0f, "hot_sauce", "chili_honey").price);
            // 0.8: 34 * 0.8 = 27.2 -> 27 ; reverse 28 * 0.8 = 22.4 -> 22
            Assert.AreEqual(27, Real(0.8f, 1.0f, "chili_honey", "hot_sauce").price);
            Assert.AreEqual(22, Real(0.8f, 1.0f, "hot_sauce", "chili_honey").price);
            // night x1.5: 34 * 1.5 = 51 ; reverse 28 * 1.5 = 42
            Assert.AreEqual(51, Real(1.0f, 1.5f, "chili_honey", "hot_sauce").price);
            Assert.AreEqual(42, Real(1.0f, 1.5f, "hot_sauce", "chili_honey").price);
            Assert.AreEqual(1.2f, Real(1.2f, 1.5f, "chili_honey", "hot_sauce").quality);
        }

        [Test]
        public void Quality_IsNeverChangedByOrder()
        {
            string[][] perms =
            {
                new[] { "chili_honey", "hot_sauce", "soda" },
                new[] { "hot_sauce", "chili_honey", "soda" },
                new[] { "hot_sauce", "soda", "chili_honey" },
                new[] { "soda", "hot_sauce", "chili_honey" },
                new[] { "chili_honey", "soda", "hot_sauce" },
                new[] { "soda", "chili_honey", "hot_sauce" }
            };
            for (int i = 0; i < perms.Length; i++)
            {
                MixResult r = Real(1.2f, 1.0f, perms[i]);
                Assert.IsTrue(r.valid, r.error);
                Assert.AreEqual(1.2f, r.quality, "quality is the shake result, independent of pour order");
                Assert.AreEqual(120, BottleStock.QualityPercentOf(r.quality));
            }
        }

        // ------------------------------------------------------------------ unchanged base math

        [Test]
        public void SingleIngredientAndNoRuleBatches_BaseFormulaUnchanged()
        {
            // Single ingredient: valueAddTotal 5, no order rule.
            MixResult low = Real(0.8f, 1.0f, "hot_sauce");
            MixResult std = Real(1.0f, 1.0f, "hot_sauce");
            MixResult high = Real(1.2f, 1.0f, "hot_sauce");
            Assert.AreEqual(18, low.price);  // 23 * 0.8 = 18.4 -> 18
            Assert.AreEqual(23, std.price);
            Assert.AreEqual(28, high.price); // 23 * 1.2 = 27.6 -> 28
            Assert.AreEqual(0.8f, low.quality);
            Assert.AreEqual(1.0f, std.quality);
            Assert.AreEqual(1.2f, high.quality);
            for (int i = 0; i < 3; i++)
            {
                MixResult r = i == 0 ? low : (i == 1 ? std : high);
                Assert.AreEqual(0, r.orderBonusValue);
                Assert.AreEqual("", r.orderRuleId);
                Assert.AreEqual("", r.orderNote);
            }

            // Multi-ingredient batch with no adjacent reaction pair: plain sum, no order rules.
            MixResult trio = Real(1.0f, 1.0f, "hot_sauce", "pickle_juice", "cough_syrup");
            Assert.IsTrue(trio.valid, trio.error);
            Assert.AreEqual(14, trio.valueAddTotal);
            Assert.AreEqual(0, trio.orderBonusValue);
            Assert.AreEqual("", trio.orderRuleId);
            Assert.AreEqual("", trio.orderNote);
            Assert.AreEqual(32, trio.price); // 18 + 14
            Assert.AreEqual(32d, trio.rawPrice, 1e-9);

            // Night phase, no rule: 25 * 1.5 = 37.5 -> 38 (AwayFromZero).
            MixResult night = Real(1.0f, 1.5f, "pickle_juice", "donuts");
            Assert.AreEqual(0, night.orderBonusValue);
            Assert.AreEqual("", night.orderRuleId);
            Assert.AreEqual(38, night.price);

            // Plain bottle (no ingredients): base value at standard quality.
            MixResult plain = Real(1.0f, 1.0f);
            Assert.IsTrue(plain.valid, plain.error);
            Assert.AreEqual(18, plain.price);
            Assert.AreEqual(0, plain.orderBonusValue);
            Assert.AreEqual("", plain.orderRuleId);
            Assert.AreEqual("", plain.orderNote);
        }

        // ------------------------------------------------------------------ O2: dominant tie by addition order

        [Test]
        public void TieBreak_FirstAddedWins_ForEqualPotencyRealIngredients()
        {
            // mint_shiver (50 frosty) vs ember_root (50 fiery): no reaction between them.
            MixResult mintFirst = Real(1.0f, 1.0f, "mint_shiver", "ember_root");
            MixResult emberFirst = Real(1.0f, 1.0f, "ember_root", "mint_shiver");
            Assert.IsTrue(mintFirst.valid, mintFirst.error);
            Assert.IsTrue(emberFirst.valid, emberFirst.error);
            Assert.AreEqual("mint_shiver", mintFirst.dominantIngredientId);
            Assert.AreEqual("frosty", mintFirst.dominantEffectId);
            Assert.AreEqual("ember_root", emberFirst.dominantIngredientId);
            Assert.AreEqual("fiery", emberFirst.dominantEffectId);
            Assert.AreEqual(50, mintFirst.dominantPotency);
            Assert.AreEqual(50, emberFirst.dominantPotency);
            Assert.AreEqual("dominant_tie", mintFirst.orderRuleId);
            Assert.AreEqual("dominant_tie", emberFirst.orderRuleId);
            Assert.AreEqual("Tie: Mint Shiver added first sets the dominant effect", mintFirst.orderNote);
            Assert.AreEqual("Tie: Ember Root added first sets the dominant effect", emberFirst.orderNote);
            Assert.AreEqual(0, mintFirst.orderBonusValue);
            Assert.AreEqual(0, emberFirst.orderBonusValue);
            Assert.AreEqual(mintFirst.price, emberFirst.price, "same value without a reaction pair");
            Assert.AreEqual(25, mintFirst.price); // 18 + 3 + 4

            // Duplicate ingredient ids are the same ingredient: no tie note, plain math.
            MixResult dup = Real(1.0f, 1.0f, "soda", "soda");
            Assert.IsTrue(dup.valid, dup.error);
            Assert.AreEqual("soda", dup.dominantIngredientId);
            Assert.AreEqual(0, dup.orderBonusValue);
            Assert.AreEqual("", dup.orderRuleId);
            Assert.AreEqual("", dup.orderNote);
            Assert.AreEqual(22, dup.price); // 18 + 2 + 2
        }

        // ------------------------------------------------------------------ O3: mutation chain by addition order

        [Test]
        public void MutationChain_TriggerResolvesByAdditionOrder_RealRules()
        {
            // hot_sauce (80, big_head) dominates; both mint_shiver and ember_root trigger
            // big_head mutations (-> frosty 0.20 and -> fiery 0.20). First-added trigger wins.
            MixResult mintTrigger = Real(1.0f, 1.0f, "hot_sauce", "mint_shiver", "ember_root");
            Assert.IsTrue(mintTrigger.valid, mintTrigger.error);
            Assert.AreEqual("big_head", mintTrigger.dominantEffectId);
            Assert.AreEqual(1, mintTrigger.mutationDepth);
            Assert.AreEqual("mint_shiver", mintTrigger.mutationChainIngredients[0]);
            Assert.AreEqual("frosty", mintTrigger.mutationChain[0]);
            Assert.AreEqual("frosty", mintTrigger.mutationEffectId);
            Assert.AreEqual("frosty", mintTrigger.resolvedEffectId);
            Assert.AreEqual(0.20f, mintTrigger.crazeWeight, 1e-6f);

            MixResult emberTrigger = Real(1.0f, 1.0f, "hot_sauce", "ember_root", "mint_shiver");
            Assert.IsTrue(emberTrigger.valid, emberTrigger.error);
            Assert.AreEqual("big_head", emberTrigger.dominantEffectId);
            Assert.AreEqual(1, emberTrigger.mutationDepth);
            Assert.AreEqual("ember_root", emberTrigger.mutationChainIngredients[0]);
            Assert.AreEqual("fiery", emberTrigger.mutationChain[0]);
            Assert.AreEqual("fiery", emberTrigger.mutationEffectId);
            Assert.AreEqual("fiery", emberTrigger.resolvedEffectId);

            Assert.AreNotEqual(mintTrigger.resolvedEffectId, emberTrigger.resolvedEffectId, "same multiset, different pour order -> different effect");
            Assert.AreEqual(mintTrigger.price, emberTrigger.price, "no reaction pair in this batch: value is identical");
            Assert.AreEqual(30, mintTrigger.price); // 18 + 5 + 3 + 4
        }

        [Test]
        public void MutationChain_Depth2_StillReachesExplosive_InOrder()
        {
            // hoppy (pickle_juice 60) + soda -> anti_gravity, then anti_gravity + donuts -> explosive at Q120.
            MixResult chain = Real(1.2f, 1.0f, "pickle_juice", "soda", "donuts");
            Assert.IsTrue(chain.valid, chain.error);
            Assert.AreEqual("hoppy", chain.dominantEffectId);
            Assert.AreEqual(2, chain.mutationDepth);
            Assert.AreEqual("soda", chain.mutationChainIngredients[0]);
            Assert.AreEqual("donuts", chain.mutationChainIngredients[1]);
            Assert.AreEqual("explosive", chain.resolvedEffectId);
        }

        // ------------------------------------------------------------------ persistence / merge identity

        [Test]
        public void OrderPreserved_ThroughBottleAddMergeTake_AndCountLookup()
        {
            GameManager gm = Slice.NewGame(_cfg, _catalog);
            // Slice fixture: chili_honey -> hot_sauce +6 (valueAdd 7 / 5 / base 18 -> 36 vs 30).
            MixedBatch pourOrder = new MixedBatch(Slice.ProductBourbon, new[] { "chili_honey", "hot_sauce" }, 1.0f);
            MixedBatch reverseOrder = new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce", "chili_honey" }, 1.0f);

            Assert.IsTrue(gm.AddBottle(pourOrder).success);
            Assert.IsTrue(gm.AddBottle(reverseOrder).success);
            Assert.AreEqual(2, gm.Bottles.Count, "different pour order = different stack identity");
            Assert.AreEqual("chili_honey", gm.Bottles[0].ingredientIds[0]);
            Assert.AreEqual("hot_sauce", gm.Bottles[0].ingredientIds[1]);
            Assert.AreEqual("hot_sauce", gm.Bottles[1].ingredientIds[0]);
            Assert.AreEqual("chili_honey", gm.Bottles[1].ingredientIds[1]);

            // Same order merges into the existing stack; reversed order stays separate.
            Assert.IsTrue(gm.AddBottle(pourOrder).success);
            Assert.AreEqual(2, gm.Bottles.Count);
            Assert.AreEqual(2, gm.Bottles[0].count);
            Assert.AreEqual(1, gm.Bottles[1].count);
            Assert.AreEqual(2, gm.BottleCountOf(Slice.ProductBourbon, 1.0f, new[] { "chili_honey", "hot_sauce" }));
            Assert.AreEqual(1, gm.BottleCountOf(Slice.ProductBourbon, 1.0f, new[] { "hot_sauce", "chili_honey" }));

            // Take one bottle: the recipe (and its pour order) travels with it and re-evaluates the same.
            BottleStock taken;
            Assert.IsTrue(gm.TryTakeBottle(out taken).success);
            Assert.AreEqual("chili_honey", taken.ingredientIds[0]);
            Assert.AreEqual("hot_sauce", taken.ingredientIds[1]);
            MixedBatch roundTrip = taken.ToMixedBatch();
            MixResult original = MixCalculator.Evaluate(pourOrder, gm.Config, gm.Catalog, 1.0f);
            MixResult stored = MixCalculator.Evaluate(roundTrip, gm.Config, gm.Catalog, 1.0f);
            Assert.AreEqual(6, original.orderBonusValue);
            Assert.AreEqual(original.price, stored.price);
            Assert.AreEqual(original.orderBonusValue, stored.orderBonusValue);
            Assert.AreEqual(original.orderNote, stored.orderNote);
            Assert.AreEqual(36, stored.price); // 18 + 7 + 5 + 6

            // Reversed bottle (front stack is still the chili-first one) resolves without the reaction: 30.
            MixResult reversed = MixCalculator.Evaluate(gm.Bottles[1].ToMixedBatch(), gm.Config, gm.Catalog, 1.0f);
            Assert.AreEqual(0, reversed.orderBonusValue);
            Assert.AreEqual(30, reversed.price);
            Assert.AreNotEqual(stored.price, reversed.price);
        }

        [Test]
        public void OrderPreserved_ThroughSaveLoadAndNormalise()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = Slice.NewGame(_cfg, Slice.BuildCatalog());
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "chili_honey", "hot_sauce" }, 1.0f)).success);
            Assert.IsTrue(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, new[] { "hot_sauce", "chili_honey" }, 1.0f)).success);

            Assert.IsTrue(saves.Save(gm.State), saves.LastError);
            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.AreEqual(13, result.toSchemaVersion, "save schema version stays 13");
            WorldState loaded = result.state;
            Assert.AreEqual(2, loaded.player.bottles.Count);
            Assert.AreEqual("chili_honey", loaded.player.bottles[0].ingredientIds[0]);
            Assert.AreEqual("hot_sauce", loaded.player.bottles[0].ingredientIds[1]);
            Assert.AreEqual("hot_sauce", loaded.player.bottles[1].ingredientIds[0]);
            Assert.AreEqual("chili_honey", loaded.player.bottles[1].ingredientIds[1]);

            WorldCatalog cat = gm.Catalog;
            MixResult first = MixCalculator.Evaluate(loaded.player.bottles[0].ToMixedBatch(), _cfg, cat, 1.0f);
            MixResult second = MixCalculator.Evaluate(loaded.player.bottles[1].ToMixedBatch(), _cfg, cat, 1.0f);
            Assert.AreEqual(36, first.price);
            Assert.AreEqual(6, first.orderBonusValue);
            Assert.AreEqual(30, second.price);
            Assert.AreEqual(0, second.orderBonusValue);

            // Normalise keeps stored order and only merges stacks whose ordered recipe matches.
            loaded.player.bottles.Add(new BottleStock(Slice.ProductBourbon, new[] { "chili_honey", "", "hot_sauce" }, 100, 1));
            loaded.player.bottles.Add(null);
            SaveMigration.Normalise(loaded);
            Assert.AreEqual(2, loaded.player.bottles.Count, "empty id dropped and same-order stack merged; reversed order kept apart");
            Assert.AreEqual(2, loaded.player.bottles[0].count);
            Assert.AreEqual("chili_honey", loaded.player.bottles[0].ingredientIds[0]);
            Assert.AreEqual("hot_sauce", loaded.player.bottles[0].ingredientIds[1]);
            Assert.AreEqual(1, loaded.player.bottles[1].count);
            Assert.AreEqual("hot_sauce", loaded.player.bottles[1].ingredientIds[0]);
            Assert.AreEqual("chili_honey", loaded.player.bottles[1].ingredientIds[1]);

            // Crate list normalises the same way.
            CityState city = loaded.FindCity(Slice.Ashford);
            city.crate.Add(new BottleStock(Slice.ProductBourbon, new[] { "chili_honey", null, "hot_sauce" }, 100, 1));
            SaveMigration.Normalise(loaded);
            Assert.AreEqual(1, city.crate.Count);
            Assert.AreEqual("chili_honey", city.crate[0].ingredientIds[0]);
            Assert.AreEqual("hot_sauce", city.crate[0].ingredientIds[1]);
        }

        [Test]
        public void OldCanonicalOrderedLists_StayValid_AndEvaluateAsThatOrder()
        {
            // A save written before the order layer stores its recipe lists in the old canonical
            // (ordinal sorted) order. There is no schema bump: the list loads as-is and evaluates
            // as that order — here hot_sauce before chili_honey, which does NOT fire the Slow Burn
            // reaction, so the bottle is priced with the plain sum (old behaviour preserved).
            GameManager gm = Slice.NewGame(_cfg, Slice.BuildCatalog());
            WorldState state = gm.State;
            state.player.bottles.Add(new BottleStock(Slice.ProductBourbon, new List<string> { "hot_sauce", "chili_honey" }, 100, 2));

            SaveMigration.Normalise(state);

            Assert.AreEqual(1, state.player.bottles.Count);
            List<string> ids = state.player.bottles[0].ingredientIds;
            Assert.AreEqual(2, ids.Count);
            Assert.AreEqual("hot_sauce", ids[0], "old canonical order is not rewritten by Normalise");
            Assert.AreEqual("chili_honey", ids[1]);
            MixResult r = MixCalculator.EvaluateAtTick(state.player.bottles[0].ToMixedBatch(), _cfg, gm.Catalog, 12);
            Assert.IsTrue(r.valid, r.error);
            Assert.AreEqual(0, r.orderBonusValue);
            Assert.AreEqual(30, r.price); // 18 + 5 + 7, no reaction in this stored order
        }

        // ------------------------------------------------------------------ determinism

        [Test]
        public void Evaluate_IsDeterministic_TwiceAndAcrossIdenticalWorlds()
        {
            MixedBatch batch = new MixedBatch("bourbon", new[] { "blue_lotus", "cloud_berry" }, 1.2f);
            MixResult a = MixCalculator.Evaluate(batch, _cfg, _real, 1.5f);
            MixResult b = MixCalculator.Evaluate(batch, _cfg, _real, 1.5f);
            Assert.AreEqual(a.valid, b.valid);
            Assert.AreEqual(a.price, b.price);
            Assert.AreEqual(a.rawPrice, b.rawPrice, 1e-12);
            Assert.AreEqual(a.quality, b.quality);
            Assert.AreEqual(a.orderBonusValue, b.orderBonusValue);
            Assert.AreEqual(a.orderRuleId, b.orderRuleId);
            Assert.AreEqual(a.orderNote, b.orderNote);
            Assert.AreEqual(a.dominantIngredientId, b.dominantIngredientId);
            Assert.AreEqual(a.resolvedEffectId, b.resolvedEffectId);

            // Two identical worlds with the same pour-ordered bottles stay identical through ticks.
            GameManager gm1 = Slice.NewGame(_cfg, Slice.BuildCatalog());
            GameManager gm2 = Slice.NewGame(_cfg, Slice.BuildCatalog());
            MixedBatch pour = new MixedBatch(Slice.ProductBourbon, new[] { "chili_honey", "hot_sauce" }, 1.0f);
            Assert.IsTrue(gm1.AddBottle(pour).success);
            Assert.IsTrue(gm2.AddBottle(pour).success);
            gm1.AdvanceTicks(24);
            gm2.AdvanceTicks(24);
            Assert.AreEqual(StateSnapshot.Dump(gm1.State), StateSnapshot.Dump(gm2.State), "identical worlds stay identical");
            Assert.AreEqual("chili_honey", gm1.State.player.bottles[0].ingredientIds[0]);
            Assert.AreEqual("hot_sauce", gm1.State.player.bottles[0].ingredientIds[1]);
            MixResult sold = MixCalculator.EvaluateAtTick(gm1.State.player.bottles[0].ToMixedBatch(), gm1.Config, gm1.Catalog, 12);
            Assert.AreEqual(36, sold.price);
            Assert.AreEqual(6, sold.orderBonusValue);
        }
    }
}
