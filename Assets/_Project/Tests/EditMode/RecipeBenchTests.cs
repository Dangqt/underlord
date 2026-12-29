#if UNITY_EDITOR
// UNITY_EDITOR guard (same as MapScreenFormatTests / PhoneTabsFormatTests): RecipeBenchFormat /
// RecipeBenchActions live in Scripts/Gameplay/Economy (namespace Underlord.UI, assembly UL.Gameplay,
// engine-free). Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay
// assembly, so this file is compiled out there; Unity's EditMode Test Runner (UL.Tests.EditMode
// references UL.Gameplay) and the real-DLL EditMode csc check compile it in. The full seeded
// catalog (12 products / 44 ingredients / 28 effects / 31 mutation rules) coverage lives in
// Tools/HandsVerifier/TestsRecipeBench.cs — this fixture is the pure synthetic EditMode twin.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Pure EditMode fixture for the Phase 2 Mixing / Recipe Bench: synthetic catalog (two products,
    /// five bench ingredients, a depth-2 mutation chain with the 1.10 purity gate), the pure
    /// RecipeBenchFormat view-models / copy and the engine-free RecipeBenchActions over the real
    /// Core (MixCalculator + GameManager TryConsumeIngredient / AddBottle / TryAddIngredient).
    /// </summary>
    [TestFixture]
    public class RecipeBenchTests
    {
        private const string Elixir = "bench_elixir";
        private const string FizzLeaf = "fizz_leaf";
        private const string Soda = "soda";
        private const string DonutCrumb = "donut_crumb";
        private const string DreamHerb = "dream_herb";
        private const string FluShot = "flu_shot";

        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _cfg.hotbarSlots = 8;
            _cfg.itemStackLimit = 20;
            _cfg.maxIngredientsPerBottle = 4;
            _catalog = BuildBenchCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private static WorldCatalog BuildBenchCatalog()
        {
            WorldCatalog c = Slice.BuildCatalog();
            c.products.Add(new ProductData { id = Elixir, displayName = "Bench Elixir", baseCost = 12, baseValue = 50, maxIngredients = 2, harvestQuality = true });

            c.effects.Add(new EffectData { id = "sugared", displayName = "Sugared" });
            c.effects.Add(new EffectData { id = "hoppy", displayName = "Hoppy" });
            c.effects.Add(new EffectData { id = "munchies", displayName = "Munchies" });
            c.effects.Add(new EffectData { id = "anti_gravity", displayName = "Anti-Gravity" });
            c.effects.Add(new EffectData { id = "explosive", displayName = "Explosive" });
            c.effects.Add(new EffectData { id = "dreamy", displayName = "Dreamy" });
            c.effects.Add(new EffectData { id = "heavy_lidded", displayName = "Heavy-Lidded" });
            c.effects.Add(new EffectData { id = "shrinking", displayName = "Shrinking" });

            c.ingredients.Add(new IngredientData { id = FizzLeaf, displayName = "Fizz Leaf", cost = 4, valueAdd = 4, potency = 70, effectId = "hoppy" });
            c.ingredients.Add(new IngredientData { id = Soda, displayName = "Soda Pop", cost = 2, valueAdd = 2, potency = 35, effectId = "sugared" });
            c.ingredients.Add(new IngredientData { id = DonutCrumb, displayName = "Donut Crumb", cost = 3, valueAdd = 3, potency = 30, effectId = "munchies" });
            c.ingredients.Add(new IngredientData { id = DreamHerb, displayName = "Dream Herb", cost = 6, valueAdd = 5, potency = 60, effectId = "dreamy" });
            c.ingredients.Add(new IngredientData { id = FluShot, displayName = "Flu Shot", cost = 5, valueAdd = 3, potency = 42, effectId = "heavy_lidded" });

            c.mutationRules.Add(new MutationRuleData { baseEffectId = "hoppy", ingredientId = Soda, resultingEffectId = "anti_gravity", crazeWeight = 0.25f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "anti_gravity", ingredientId = DonutCrumb, resultingEffectId = "explosive", crazeWeight = 0.3f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "dreamy", ingredientId = FluShot, resultingEffectId = "shrinking", crazeWeight = 0.2f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "shrinking", ingredientId = Soda, resultingEffectId = "anti_gravity", crazeWeight = 0.2f });
            return c;
        }

        private GameManager NewGame()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            gm.NewGame();
            return gm;
        }

        private static WorldEvent LastLog(GameManager gm)
        {
            return gm.State.log.Count > 0 ? gm.State.log[gm.State.log.Count - 1] : null;
        }

        // ------------------------------------------------------------------ snapshot + view-models

        [Test]
        public void Snapshot_IsBuiltFromCatalog_AndSlotsRenderEmptyAndFilled()
        {
            RecipeBenchCatalog snap = RecipeBenchActions.Snapshot(_catalog);
            Assert.AreEqual(_catalog.products.Count, snap.products.Count, "all products in the snapshot");
            Assert.AreEqual(_catalog.ingredients.Count, snap.ingredients.Count, "all ingredients in the snapshot");
            RecipeChoice elixir = snap.FindProduct(Elixir);
            Assert.IsNotNull(elixir);
            Assert.AreEqual("Bench Elixir", elixir.displayName);
            Assert.AreEqual("BEN", elixir.glyph);
            Assert.AreEqual("Soda Pop", snap.FindIngredient(Soda).displayName);
            Assert.AreEqual("sugared", snap.FindIngredient(Soda).effectId);
            Assert.AreEqual("Anti-Gravity", snap.EffectLabel("anti_gravity"));
            Assert.AreEqual("", snap.EffectLabel(""));

            List<RecipeSlotView> views = RecipeBenchFormat.BuildSlots(snap, Elixir, new List<string> { Soda, "", "" });
            Assert.AreEqual(4, views.Count);
            Assert.IsFalse(views[0].empty);
            Assert.IsTrue(views[0].isBase);
            Assert.AreEqual("BASE PRODUCT", views[0].roleLabel);
            Assert.AreEqual("Bench Elixir", views[0].label);
            Assert.AreEqual(Elixir, views[0].iconId);
            Assert.AreEqual("", views[0].ingredientId);
            Assert.IsFalse(views[1].empty);
            Assert.AreEqual("MIX-IN 1", views[1].roleLabel);
            Assert.AreEqual(Soda, views[1].ingredientId);
            Assert.AreEqual("Soda Pop", views[1].label);
            Assert.IsTrue(views[2].empty);
            Assert.AreEqual("+ Add mix-in", views[2].label);
            Assert.AreEqual("+", views[2].glyph);

            List<RecipeSlotView> empty = RecipeBenchFormat.BuildSlots(snap, "", null);
            Assert.IsTrue(empty[0].empty);
            Assert.AreEqual("Pick a base product", empty[0].label);
            Assert.AreEqual("BASE", empty[0].shortLabel);
        }

        [Test]
        public void Copy_Hint_Keys_And_Lengths()
        {
            Assert.AreEqual("MIXING BENCH", RecipeBenchFormat.ScreenTitle);
            Assert.AreEqual("[W/S] slot \u00B7 [A/D] cycle \u00B7 [X] remove \u00B7 [N] name \u00B7 [Enter] Start Mix \u00B7 [Esc] close", RecipeBenchFormat.Hint);
            Assert.LessOrEqual(RecipeBenchFormat.Hint.Length, RecipeBenchFormat.HintMaxChars);
            Assert.LessOrEqual(RecipeBenchFormat.TypingHint.Length, 48);
            Assert.AreEqual("Pick a base product.", RecipeBenchFormat.PickBase);
            Assert.AreEqual("Add at least 1 mix-in.", RecipeBenchFormat.AddMixIn);
            Assert.AreEqual("Hotbar full \u2014 no room for the batch.", RecipeBenchFormat.HotbarFull);
            Assert.AreEqual("No mutation \u2014 single effect", RecipeBenchFormat.NoMutationLine);
            Assert.AreEqual("Q110+ adds Anti-Gravity", RecipeBenchFormat.GateLine(110, "Anti-Gravity"));
            Assert.AreEqual("Effect preview at Q100 \u2014 step 2 needs Q110", RecipeBenchFormat.PreviewNote(100, true, 110));
            Assert.LessOrEqual(RecipeBenchFormat.MixedFeedback("Bench Elixir", "", "Hoppy \u2192 Anti-Gravity", 100).Length, 48);

            Assert.AreEqual(RecipeBenchKey.Up, RecipeBenchFormat.KeyAction("W", false));
            Assert.AreEqual(RecipeBenchKey.Down, RecipeBenchFormat.KeyAction("DownArrow", false));
            Assert.AreEqual(RecipeBenchKey.Left, RecipeBenchFormat.KeyAction("A", false));
            Assert.AreEqual(RecipeBenchKey.Right, RecipeBenchFormat.KeyAction("D", false));
            Assert.AreEqual(RecipeBenchKey.Remove, RecipeBenchFormat.KeyAction("X", false));
            Assert.AreEqual(RecipeBenchKey.Name, RecipeBenchFormat.KeyAction("N", false));
            Assert.AreEqual(RecipeBenchKey.Start, RecipeBenchFormat.KeyAction("Return", false));
            Assert.AreEqual(RecipeBenchKey.Close, RecipeBenchFormat.KeyAction("Escape", false));
            Assert.AreEqual(RecipeBenchKey.None, RecipeBenchFormat.KeyAction("Z", false));
            Assert.AreEqual(RecipeBenchKey.None, RecipeBenchFormat.KeyAction(null, false));
        }

        // ------------------------------------------------------------------ prediction: chain + purity gate

        [Test]
        public void Predict_Depth2Chain_AtQ100_StopsAtGate_AndCoreAgreesAtQ120()
        {
            // Bourbon + Dream Herb (60, dreamy) + Flu Shot (42) + Soda (35):
            //   step 1 dreamy + flu_shot -> shrinking; step 2 shrinking + soda -> anti_gravity needs Q110
            List<string> ids = new List<string> { DreamHerb, FluShot, Soda };
            RecipeBenchPrediction p = RecipeBenchActions.Predict(_catalog, _cfg, Slice.ProductBourbon, ids);
            Assert.IsTrue(p.valid, p.error);
            Assert.AreEqual("dreamy", p.dominantEffectId);
            Assert.AreEqual("Dreamy", p.dominantEffectLabel);
            Assert.AreEqual(1, p.chainEffectIds.Count, "Q100 applies only the first mutation step");
            Assert.AreEqual("shrinking", p.chainEffectIds[0]);
            Assert.AreEqual("shrinking", p.resolvedEffectId);
            Assert.IsTrue(p.HasGate, "the second step is gated by mutationChainMinPurity 1.10");
            Assert.AreEqual("anti_gravity", p.gateEffectId);
            Assert.AreEqual("Anti-Gravity", p.gateEffectLabel);
            Assert.AreEqual(110, p.gatePercent);
            Assert.AreEqual(100, p.qualityPercent);

            RecipeBenchCatalog snap = RecipeBenchActions.Snapshot(_catalog);
            Assert.AreEqual("Mutation chain: Dreamy \u2192 Shrinking", RecipeBenchFormat.MutationsLine(snap, p.dominantEffectId, p.chainEffectIds));
            Assert.AreEqual("Effect preview at Q100 \u2014 step 2 needs Q110", RecipeBenchFormat.PreviewNote(p.qualityPercent, p.HasGate, p.gatePercent));
            Assert.AreEqual("Q110+ adds Anti-Gravity", RecipeBenchFormat.GateLine(p.gatePercent, p.gateEffectLabel));
            List<RecipePreviewLine> lines = RecipeBenchFormat.PreviewLines(snap, p.PreviewEffectIds());
            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual("Dreamy", lines[0].label);
            Assert.AreEqual(RecipeBenchFormat.ToneDominant, lines[0].tone);
            Assert.AreEqual("Shrinking", lines[1].label);
            Assert.AreEqual(RecipeBenchFormat.ToneMutation, lines[1].tone);

            MixResult coreStd = MixCalculator.Evaluate(new MixedBatch(Slice.ProductBourbon, ids, _cfg.shakeQualityStandard), _cfg, _catalog, 1f);
            Assert.IsTrue(coreStd.valid, coreStd.error);
            Assert.AreEqual(coreStd.dominantEffectId, p.dominantEffectId, "dominant matches Core at Q100");
            Assert.AreEqual(coreStd.mutationChain.Count, p.chainEffectIds.Count, "chain length matches Core at Q100");
            Assert.AreEqual(coreStd.mutationChain[0], p.chainEffectIds[0]);
            MixResult coreHigh = MixCalculator.Evaluate(new MixedBatch(Slice.ProductBourbon, ids, _cfg.shakeQualityHigh), _cfg, _catalog, 1f);
            Assert.AreEqual(2, coreHigh.mutationChain.Count, "Core reaches depth 2 at Q120");
            Assert.AreEqual(p.gateEffectId, coreHigh.mutationChain[1], "gate effect is Core's Q120 step 2");
        }

        [Test]
        public void Predict_SecondChain_NoMutation_NoEffect_And_CapErrors()
        {
            RecipeBenchCatalog snap = RecipeBenchActions.Snapshot(_catalog);
            // Bourbon + Fizz Leaf (hoppy) + Soda + Donut Crumb: hoppy+soda -> anti_gravity, then + donut_crumb -> explosive (Q110+)
            RecipeBenchPrediction p = RecipeBenchActions.Predict(_catalog, _cfg, Slice.ProductBourbon, new List<string> { FizzLeaf, Soda, DonutCrumb });
            Assert.IsTrue(p.valid, p.error);
            Assert.AreEqual("hoppy", p.dominantEffectId);
            Assert.AreEqual(1, p.chainEffectIds.Count);
            Assert.AreEqual("anti_gravity", p.chainEffectIds[0]);
            Assert.AreEqual("explosive", p.gateEffectId);
            Assert.AreEqual("Explosive", p.gateEffectLabel);
            Assert.AreEqual(3, p.maxMixIns, "bourbon max mix-ins 3");

            // No mutation: Bench Elixir + Soda only -> sugared
            RecipeBenchPrediction plain = RecipeBenchActions.Predict(_catalog, _cfg, Elixir, new List<string> { Soda });
            Assert.IsTrue(plain.valid);
            Assert.AreEqual("sugared", plain.dominantEffectId);
            Assert.AreEqual(0, plain.chainEffectIds.Count);
            Assert.IsFalse(plain.HasGate);
            Assert.AreEqual("No mutation \u2014 single effect", RecipeBenchFormat.MutationsLine(snap, plain.dominantEffectId, plain.chainEffectIds));
            Assert.AreEqual(2, plain.maxMixIns, "bench elixir max mix-ins 2");
            Assert.AreEqual(52, plain.price, "50 base + 2 valueAdd at Q100 day");

            // Too many mix-ins for the product -> Core error -> friendly refusal
            RecipeBenchPrediction tooMany = RecipeBenchActions.Predict(_catalog, _cfg, Elixir, new List<string> { FizzLeaf, Soda, DonutCrumb });
            Assert.IsFalse(tooMany.valid);
            StringAssert.StartsWith("too many ingredients: 3 > 2", tooMany.error);
            GameManager gm = NewGame();
            Assert.AreEqual("Too many mix-ins \u2014 max 2.", RecipeBenchActions.Validate(gm, Elixir, new List<string> { FizzLeaf, Soda, DonutCrumb }, snap, tooMany));

            // Empty / missing pieces
            Assert.AreEqual("Pick a base product.", RecipeBenchActions.Validate(gm, "", new List<string> { Soda }, snap, RecipeBenchActions.Predict(_catalog, _cfg, "", new List<string> { Soda })));
            Assert.AreEqual("Add at least 1 mix-in.", RecipeBenchActions.Validate(gm, Elixir, new List<string>(), snap, RecipeBenchActions.Predict(_catalog, _cfg, Elixir, new List<string>())));
            Assert.AreEqual("No Soda Pop in stock.", RecipeBenchActions.Validate(gm, Elixir, new List<string> { Soda }, snap, plain));
        }

        // ------------------------------------------------------------------ session + real Core StartMix

        [Test]
        public void Session_CyclesSlots_RemovesMixIns_AndEditsBatchName()
        {
            RecipeBenchCatalog snap = RecipeBenchActions.Snapshot(_catalog);
            RecipeBenchSession s = new RecipeBenchSession();
            s.Open();
            Assert.IsTrue(s.IsOpen);
            Assert.AreEqual(0, s.SelectedSlot);
            Assert.IsTrue(s.Cycle(1, snap));
            Assert.AreEqual(snap.ProductIds()[0], s.BaseProductId, "first product in catalog order");
            Assert.IsTrue(s.MoveSlot(1));
            Assert.AreEqual(1, s.SelectedSlot);
            Assert.IsTrue(s.Cycle(1, snap));
            Assert.AreEqual(snap.IngredientIds()[0], s.MixInAt(1), "first ingredient in catalog order");
            string firstIngredient = s.MixInAt(1);
            s.SetMixIn(2, Soda);
            Assert.AreEqual(2, s.CountMixIns(), "two mix-ins selected");
            Assert.AreEqual(Soda, s.ChosenIngredients()[1], "chosen mix-ins in slot order");
            Assert.IsTrue(s.RemoveActive(), "slot 1 is still selected (SetMixIn does not move the selection)");
            Assert.AreEqual("", s.MixInAt(1), "slot 1 cleared");
            Assert.AreEqual(1, s.CountMixIns(), "slot 2 (soda) remains");
            Assert.AreEqual(Soda, s.ChosenIngredients()[0], "remaining mix-in is soda");
            Assert.IsTrue(firstIngredient != Soda, "fixture: first catalog ingredient differs from soda");
            s.SelectSlot(1);
            Assert.IsFalse(s.RemoveActive(), "slot 1 already empty");
            s.SelectSlot(0);
            Assert.IsFalse(s.RemoveActive(), "slot 0 is the base product");
            Assert.IsFalse(s.SetMixIn(0, Soda), "slot 0 rejects mix-ins");
            Assert.IsTrue(s.Cycle(0, snap) == false, "direction 0 no-op");

            s.CommitBatchName("  Bench   Special ");
            Assert.AreEqual("Bench Special", s.BatchName);
            s.BeginTyping();
            Assert.IsTrue(s.IsTyping);
            Assert.AreEqual("Bench Special", s.EndTyping(false, "discard"), "cancel restores the name");
            Assert.IsFalse(s.IsTyping);
            s.BeginTyping();
            Assert.AreEqual("New Name", s.EndTyping(true, "  New Name "), "commit sanitizes");
            s.SetFeedback("No Soda Pop in stock.", true);
            Assert.IsTrue(s.FeedbackIsError);
            s.Close();
            Assert.IsFalse(s.IsOpen);
            Assert.AreEqual("", s.BaseProductId);
            Assert.AreEqual("", s.Feedback);
        }

        [Test]
        public void StartMix_RealCore_ConsumesStock_AddsBottle_AndRefusesAtomically()
        {
            GameManager gm = NewGame();
            RecipeBenchCatalog snap = RecipeBenchActions.Snapshot(_catalog);
            Assert.IsTrue(gm.AddIngredient(Soda, 2).success);
            Assert.IsTrue(gm.AddIngredient(FizzLeaf, 1).success);

            // Bench Elixir + Fizz Leaf + Soda -> hoppy + soda -> anti_gravity at Q100
            RecipeBenchSession s = new RecipeBenchSession();
            s.Open();
            s.SetBase(Elixir);
            s.SetMixIn(1, FizzLeaf);
            s.SetMixIn(2, Soda);
            RecipeBenchPrediction p = RecipeBenchActions.Predict(_catalog, _cfg, s);
            Assert.IsTrue(p.valid, p.error);
            Assert.AreEqual("anti_gravity", p.resolvedEffectId);
            Assert.AreEqual("", RecipeBenchActions.Validate(gm, s, snap, p));
            Assert.AreEqual(2, RecipeBenchActions.TotalNeed(s.ChosenIngredients()));
            Assert.AreEqual(2, RecipeBenchActions.AvailableFor(gm, s.ChosenIngredients()));

            string fb;
            MixResult mix = RecipeBenchActions.StartMix(gm, s, out fb);
            Assert.IsNotNull(mix, "StartMix succeeded: " + fb);
            Assert.IsTrue(mix.valid);
            Assert.AreEqual("anti_gravity", mix.resolvedEffectId);
            Assert.LessOrEqual(fb.Length, 48, "feedback <= 48");
            StringAssert.StartsWith("Mixed 1 \u00D7 Bench Elixir \u2014 Hoppy \u2192 Anti-Gravity", fb);
            Assert.AreEqual(0, gm.GetIngredientCount(FizzLeaf), "fizz leaf consumed");
            Assert.AreEqual(1, gm.GetIngredientCount(Soda), "one soda consumed of two");
            Assert.AreEqual(1, gm.BottleCount, "one bottle carried");
            BottleStock bottle = gm.State.player.bottles[0];
            Assert.AreEqual(Elixir, bottle.productId);
            Assert.AreEqual(100, bottle.qualityPercent);
            Assert.AreEqual(1, bottle.count);
            CollectionAssert.AreEquivalent(new[] { FizzLeaf, Soda }, bottle.ingredientIds, "bottle keeps the recipe ingredients");
            MixResult stored = MixCalculator.EvaluateAtTick(bottle.ToMixedBatch(), _cfg, _catalog, gm.State.tickIndex);
            Assert.AreEqual("anti_gravity", stored.resolvedEffectId, "stored bottle resolves to Anti-Gravity");

            // out of stock -> refusal, nothing consumed, no bottle added
            s.SetMixIn(1, Soda); // now Soda + Soda needs 2, only 1 left
            RecipeBenchPrediction dup = RecipeBenchActions.Predict(_catalog, _cfg, s);
            Assert.IsTrue(dup.valid, dup.error);
            int bottlesBefore = gm.BottleCount;
            MixResult refused = RecipeBenchActions.StartMix(gm, s, out fb);
            Assert.IsNull(refused);
            Assert.AreEqual("Need 2 \u00D7 Soda Pop \u2014 1 in stock.", fb);
            Assert.AreEqual(1, gm.GetIngredientCount(Soda), "stock untouched on refusal");
            Assert.AreEqual(bottlesBefore, gm.BottleCount, "no bottle on refusal");

            // named batch with a plain recipe: "Mixed 'Bench Special' — Sugared (Q100)."
            gm.TryAddIngredient(Soda, 1);
            RecipeBenchSession named = new RecipeBenchSession();
            named.Open();
            named.SetBase(Elixir);
            named.SetMixIn(1, Soda);
            named.CommitBatchName("Bench Special");
            MixResult ok = RecipeBenchActions.StartMix(gm, named, out fb);
            Assert.IsNotNull(ok, "named mix ok: " + fb);
            Assert.AreEqual("Mixed 'Bench Special' \u2014 Sugared (Q100).", fb);
            Assert.AreEqual(2, gm.BottleCount, "second bottle carried");
        }

        [Test]
        public void StartMix_HotbarFull_IsRefused_WithoutConsumingIngredients()
        {
            GameManager gm = NewGame();
            // 8 distinct stacks of 20 = BottleCapacity (160): 3 bourbon qualities + 2 bourbon recipes + 3 elixir recipes
            Assert.IsTrue(gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, null, 80, 20), -1).success);
            Assert.IsTrue(gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, null, 100, 20), -1).success);
            Assert.IsTrue(gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, null, 120, 20), -1).success);
            Assert.IsTrue(gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, new[] { Soda }, 100, 20), -1).success);
            Assert.IsTrue(gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, new[] { FizzLeaf }, 100, 20), -1).success);
            Assert.IsTrue(gm.TryAddBottle(new BottleStock(Elixir, null, 100, 20), -1).success);
            Assert.IsTrue(gm.TryAddBottle(new BottleStock(Elixir, new[] { Soda }, 100, 20), -1).success);
            Assert.IsTrue(gm.TryAddBottle(new BottleStock(Elixir, new[] { DonutCrumb }, 100, 20), -1).success);
            Assert.AreEqual(8, gm.State.player.bottles.Count, "fixture: 8 hotbar slots");
            Assert.AreEqual(gm.BottleCapacity, gm.BottleCount, "fixture: hotbar at capacity");

            Assert.IsTrue(gm.AddIngredient(Soda, 1).success);
            RecipeBenchSession s = new RecipeBenchSession();
            s.Open();
            s.SetBase(Elixir);
            s.SetMixIn(1, Soda);
            RecipeBenchPrediction p = RecipeBenchActions.Predict(_catalog, _cfg, s);
            Assert.IsTrue(p.valid, p.error);
            Assert.AreEqual(RecipeBenchFormat.HotbarFull, RecipeBenchActions.Validate(gm, s, RecipeBenchActions.Snapshot(_catalog), p));
            string fb;
            MixResult refused = RecipeBenchActions.StartMix(gm, s, out fb);
            Assert.IsNull(refused);
            Assert.AreEqual("Hotbar full \u2014 no room for the batch.", fb);
            Assert.AreEqual(1, gm.GetIngredientCount(Soda), "soda not consumed when the hotbar is full");
            Assert.AreEqual(8, gm.State.player.bottles.Count, "hotbar unchanged");
        }

        // ------------------------------------------------------------------ pour order (order-sensitive mixing)

        [Test]
        public void Order_PourOrder_Predict_OrderView_Tone_And_StartMix_Feedback()
        {
            // Fresh synthetic reaction ingredients so the order rules are independent of the seeded catalog:
            //   amber_resin -> cold_syrup  +$7 reaction
            //   rust_dust   -> cold_syrup  -$2 clash
            //   twin_a / twin_b            same potency 50 -> dominant tie (first added wins)
            _catalog.ingredients.Add(new IngredientData { id = "amber_resin", displayName = "Amber Resin", cost = 4, valueAdd = 3, potency = 60, effectId = "hoppy", reactionPartnerId = "cold_syrup", reactionBonusValue = 7 });
            _catalog.ingredients.Add(new IngredientData { id = "cold_syrup", displayName = "Cold Syrup", cost = 3, valueAdd = 2, potency = 40, effectId = "sugared" });
            _catalog.ingredients.Add(new IngredientData { id = "rust_dust", displayName = "Rust Dust", cost = 3, valueAdd = 2, potency = 30, effectId = "munchies", reactionPartnerId = "cold_syrup", reactionBonusValue = -2 });
            _catalog.ingredients.Add(new IngredientData { id = "twin_a", displayName = "Twin A", cost = 2, valueAdd = 1, potency = 50, effectId = "hoppy" });
            _catalog.ingredients.Add(new IngredientData { id = "twin_b", displayName = "Twin B", cost = 2, valueAdd = 1, potency = 50, effectId = "sugared" });

            // ---- format: note line, tone, bonus line, price breakdown, feedback overload
            Assert.AreEqual(72, RecipeBenchFormat.OrderLineMaxChars);
            Assert.AreEqual("Pour order matters \u2014 some pairs react (+$) or clash (\u2212$)", RecipeBenchFormat.OrderHint);
            Assert.LessOrEqual(RecipeBenchFormat.OrderHint.Length, 64);

            RecipeOrderView reaction = RecipeBenchFormat.OrderView("Reaction: Amber Resin before Cold Syrup (+$7)", "reaction", 7, 62);
            Assert.IsTrue(reaction.hasOrder && reaction.hasNote && reaction.hasBonus);
            Assert.AreEqual(RecipeBenchFormat.OrderToneReaction, reaction.tone);
            Assert.AreEqual("Pour order: Reaction: Amber Resin before Cold Syrup (+$7)", reaction.line);
            Assert.AreEqual("Order bonus +$7", reaction.bonusLine);
            Assert.AreEqual("Price $62 (incl. +$7 order bonus)", reaction.priceLine);
            Assert.AreEqual(62, reaction.price);
            Assert.AreEqual(55, reaction.priceWithoutOrder);

            RecipeOrderView clash = RecipeBenchFormat.OrderView("Clash: Rust Dust before Cold Syrup (-$2)", "reaction_clash", -2, 52);
            Assert.AreEqual(RecipeBenchFormat.OrderToneClash, clash.tone);
            Assert.AreEqual("Pour order: Clash: Rust Dust before Cold Syrup (-$2)", clash.line);
            Assert.AreEqual("Order clash -$2", clash.bonusLine);
            Assert.AreEqual("Price $52 (incl. -$2 order clash)", clash.priceLine);
            Assert.AreEqual(54, clash.priceWithoutOrder);

            RecipeOrderView tie = RecipeBenchFormat.OrderView("Tie: Twin A added first sets the dominant effect", "dominant_tie", 0, 52);
            Assert.AreEqual(RecipeBenchFormat.OrderToneTie, tie.tone);
            Assert.IsTrue(tie.hasNote);
            Assert.IsFalse(tie.hasBonus);
            Assert.AreEqual("", tie.bonusLine);
            Assert.AreEqual("Price $52", tie.priceLine);
            Assert.AreEqual("Pour order: Tie: Twin A added first sets the dominant effect", tie.line);

            RecipeOrderView none = RecipeBenchFormat.OrderView("", "", 0, 52);
            Assert.IsFalse(none.hasOrder);
            Assert.AreEqual("", none.line);
            Assert.AreEqual("", none.bonusLine);
            Assert.AreEqual("Price $52", none.priceLine);
            Assert.AreEqual("", RecipeBenchFormat.OrderView(null, null, 0, 0).priceLine);
            Assert.AreEqual(RecipeBenchFormat.OrderToneReaction, RecipeBenchFormat.OrderTone("reaction,dominant_tie", 7, "Reaction: X (+$7); Tie: Y"));

            Assert.AreEqual("Mixed 1 \u00D7 Bench Elixir \u00B7 order +$7 \u00B7 $62.", RecipeBenchFormat.MixedFeedback("Bench Elixir", "", "Hoppy", 100, "reaction", 7, 62));
            Assert.AreEqual("Mixed 1 \u00D7 Bench Elixir \u00B7 clash -$2 \u00B7 $52.", RecipeBenchFormat.MixedFeedback("Bench Elixir", "", "Munchies", 100, "reaction_clash", -2, 52));
            Assert.AreEqual("Mixed 1 \u00D7 Bench Elixir \u00B7 order tie \u00B7 $52.", RecipeBenchFormat.MixedFeedback("Bench Elixir", "", "Hoppy", 100, "dominant_tie", 0, 52));
            Assert.AreEqual(RecipeBenchFormat.MixedFeedback("Bench Elixir", "", "Hoppy", 100),
                RecipeBenchFormat.MixedFeedback("Bench Elixir", "", "Hoppy", 100, "", 0, 52), "no order rule -> the untouched 4-arg line");

            // ---- prediction (Core): forward reaction / reversed / clash / tie
            RecipeBenchPrediction up = RecipeBenchActions.Predict(_catalog, _cfg, Elixir, new List<string> { "amber_resin", "cold_syrup" });
            Assert.IsTrue(up.valid, up.error);
            Assert.AreEqual(62, up.price, "50 base + 3 + 2 + 7 order bonus");
            Assert.AreEqual(5, up.valueAddTotal, "valueAddTotal stays the plain sum");
            Assert.AreEqual(7, up.orderBonusValue);
            Assert.AreEqual("reaction", up.orderRuleId);
            Assert.AreEqual("Reaction: Amber Resin before Cold Syrup (+$7)", up.orderNote);
            RecipeOrderView upView = RecipeBenchActions.OrderView(up);
            Assert.AreEqual("Price $62 (incl. +$7 order bonus)", upView.priceLine);
            Assert.AreEqual(RecipeBenchFormat.OrderToneReaction, upView.tone);

            RecipeBenchPrediction down = RecipeBenchActions.Predict(_catalog, _cfg, Elixir, new List<string> { "cold_syrup", "amber_resin" });
            Assert.IsTrue(down.valid, down.error);
            Assert.AreEqual(55, down.price, "reversed order: no reaction");
            Assert.AreEqual(0, down.orderBonusValue);
            Assert.AreEqual("", down.orderRuleId);
            Assert.AreEqual("", down.orderNote);
            RecipeOrderView downView = RecipeBenchActions.OrderView(down);
            Assert.IsFalse(downView.hasOrder);
            Assert.AreEqual("Price $55", downView.priceLine);

            RecipeBenchPrediction clashP = RecipeBenchActions.Predict(_catalog, _cfg, Elixir, new List<string> { "rust_dust", "cold_syrup" });
            Assert.IsTrue(clashP.valid, clashP.error);
            Assert.AreEqual(52, clashP.price);
            Assert.AreEqual(-2, clashP.orderBonusValue);
            Assert.AreEqual("reaction_clash", clashP.orderRuleId);
            Assert.AreEqual("Clash: Rust Dust before Cold Syrup (-$2)", clashP.orderNote);
            RecipeOrderView clashView = RecipeBenchActions.OrderView(clashP);
            Assert.AreEqual(RecipeBenchFormat.OrderToneClash, clashView.tone);
            Assert.AreEqual("Price $52 (incl. -$2 order clash)", clashView.priceLine);
            RecipeBenchPrediction clashRev = RecipeBenchActions.Predict(_catalog, _cfg, Elixir, new List<string> { "cold_syrup", "rust_dust" });
            Assert.AreEqual(54, clashRev.price, "reversed clash: no penalty");

            RecipeBenchPrediction tieA = RecipeBenchActions.Predict(_catalog, _cfg, Elixir, new List<string> { "twin_a", "twin_b" });
            Assert.IsTrue(tieA.valid, tieA.error);
            Assert.AreEqual("hoppy", tieA.dominantEffectId, "tie: first added Twin A sets hoppy");
            Assert.AreEqual("dominant_tie", tieA.orderRuleId);
            Assert.AreEqual("Tie: Twin A added first sets the dominant effect", tieA.orderNote);
            Assert.AreEqual(0, tieA.orderBonusValue);
            Assert.AreEqual(52, tieA.price);
            Assert.AreEqual(RecipeBenchFormat.OrderToneTie, RecipeBenchActions.OrderView(tieA).tone);
            RecipeBenchPrediction tieB = RecipeBenchActions.Predict(_catalog, _cfg, Elixir, new List<string> { "twin_b", "twin_a" });
            Assert.AreEqual("sugared", tieB.dominantEffectId, "tie: first added Twin B sets sugared");
            Assert.AreEqual("Tie: Twin B added first sets the dominant effect", tieB.orderNote);

            // ---- StartMix: feedback carries the order tag; bottle keeps pour order
            GameManager gm = NewGame();
            Assert.IsTrue(gm.AddIngredient("amber_resin", 1).success);
            Assert.IsTrue(gm.AddIngredient("cold_syrup", 1).success);
            RecipeBenchSession s = new RecipeBenchSession();
            s.Open();
            s.SetBase(Elixir);
            s.SetMixIn(1, "amber_resin");
            s.SetMixIn(2, "cold_syrup");
            string fb;
            MixResult mix = RecipeBenchActions.StartMix(gm, s, out fb);
            Assert.IsNotNull(mix, "StartMix ok: " + fb);
            Assert.AreEqual(7, mix.orderBonusValue);
            Assert.AreEqual("Mixed 1 \u00D7 Bench Elixir \u00B7 order +$7 \u00B7 $62.", fb);
            Assert.LessOrEqual(fb.Length, 48);
            BottleStock bottle = gm.State.player.bottles[0];
            CollectionAssert.AreEqual(new[] { "amber_resin", "cold_syrup" }, bottle.ingredientIds, "bottle keeps the pour order");

            Assert.IsTrue(gm.AddIngredient("rust_dust", 1).success);
            Assert.IsTrue(gm.AddIngredient("cold_syrup", 1).success);
            RecipeBenchSession c = new RecipeBenchSession();
            c.Open();
            c.SetBase(Elixir);
            c.SetMixIn(1, "rust_dust");
            c.SetMixIn(2, "cold_syrup");
            MixResult cm = RecipeBenchActions.StartMix(gm, c, out fb);
            Assert.IsNotNull(cm, "clash mix ok: " + fb);
            Assert.AreEqual(-2, cm.orderBonusValue);
            Assert.AreEqual("Mixed 1 \u00D7 Bench Elixir \u00B7 clash -$2 \u00B7 $52.", fb);

            Assert.IsTrue(gm.AddIngredient("twin_a", 1).success);
            Assert.IsTrue(gm.AddIngredient("twin_b", 1).success);
            RecipeBenchSession t = new RecipeBenchSession();
            t.Open();
            t.SetBase(Elixir);
            t.SetMixIn(1, "twin_a");
            t.SetMixIn(2, "twin_b");
            MixResult tm = RecipeBenchActions.StartMix(gm, t, out fb);
            Assert.IsNotNull(tm, "tie mix ok: " + fb);
            Assert.AreEqual(0, tm.orderBonusValue);
            Assert.AreEqual("dominant_tie", tm.orderRuleId);
            Assert.AreEqual("Mixed 1 \u00D7 Bench Elixir \u00B7 order tie \u00B7 $52.", fb);

            Assert.IsTrue(gm.AddIngredient("cold_syrup", 1).success);
            Assert.IsTrue(gm.AddIngredient("amber_resin", 1).success);
            RecipeBenchSession r = new RecipeBenchSession();
            r.Open();
            r.SetBase(Elixir);
            r.SetMixIn(1, "cold_syrup");
            r.SetMixIn(2, "amber_resin");
            MixResult rm = RecipeBenchActions.StartMix(gm, r, out fb);
            Assert.IsNotNull(rm, "reversed mix ok: " + fb);
            Assert.AreEqual(0, rm.orderBonusValue);
            StringAssert.StartsWith("Mixed 1 \u00D7 Bench Elixir \u2014 ", fb);
            Assert.IsFalse(fb.Contains("order +$"), "no order tag on a reversed (no-rule) batch");
        }

        [Test]
        public void NullSafety_AllEntryPoints()
        {
            string fb;
            Assert.IsNull(RecipeBenchActions.StartMix(null, Elixir, new List<string> { Soda }, "", out fb));
            Assert.AreEqual("No run active.", fb);
            Assert.AreEqual("No run active.", RecipeBenchActions.Validate(null, Elixir, new List<string> { Soda }, null, null));
            Assert.IsFalse(RecipeBenchActions.Predict(null, null, Elixir, null).valid);
            Assert.AreEqual(0, RecipeBenchActions.Snapshot(null).products.Count);
            Assert.AreEqual(4, RecipeBenchFormat.BuildSlots(null, null, null).Count);
            Assert.AreEqual(0, RecipeBenchFormat.PreviewLines(null, null).Count);
            Assert.AreEqual("", RecipeBenchFormat.ClipFeedback(null));
        }
    }
}
#endif
