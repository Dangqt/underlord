using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;
using Underlord.Core.Minigames;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Wave B Core (schemaVersion 7): everyday mix ingredients, 3 mutation effects, depth-2
    /// mutation chains with the purity gate, phone deals (DealRules / DealOffer / PendingDeal),
    /// customer preferences and regulars (RegularState), their GameManager verbs and the save /
    /// migration contract.
    /// </summary>
    [TestFixture]
    public class WaveBCoreTests
    {
        private const string CardSite = "city_b_card_room_fx";
        private const string GrowSite = "ashford_grow_fx";

        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _cfg.rivalExpansionBaseChancePerMille = 0;
            _cfg.undercoverChancePerMille = 0;
            // Disable the clock lock for tick math; curfew still reads curfewHour (21:00) since
            // IsCurfew is hour >= curfewHour || hour < clockLockHour (clockLockHour 0 = no small-hours part).
            _cfg.clockLockHour = 0;
            _cfg.wakeHour = 0;
            _catalog = BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        // ------------------------------------------------------------------ fixture

        private static void AddEffect(WorldCatalog c, string id, string name, float duration, float glow, float hop, float headScale)
        {
            c.effects.Add(new EffectData { id = id, displayName = name, durationSec = duration, headScale = headScale, glowEmission = glow, hopHeight = hop });
        }

        private static void AddIngredient(WorldCatalog c, string id, string displayName, int cost, int valueAdd, int potency, string effectId, string color)
        {
            c.ingredients.Add(new IngredientData { id = id, displayName = displayName, cost = cost, valueAdd = valueAdd, potency = potency, effectId = effectId, liquidColor = new ColorRGBA(0.5f, 0.5f, 0.5f, 1f) });
        }

        private static WorldCatalog BuildCatalog()
        {
            WorldCatalog c = Slice.BuildCatalog();
            AddEffect(c, "sugared", "Sugared", 14f, 0.6f, 0.2f, 1f);
            AddEffect(c, "fuzzy", "Fuzzy", 18f, 0.5f, 0.15f, 1f);
            AddEffect(c, "heavy_lidded", "Heavy-Lidded", 26f, 0f, 0f, 1f);
            AddEffect(c, "paranoid", "Paranoid", 22f, 1.2f, 0.35f, 1f);
            AddEffect(c, "anti_gravity", "Anti-Gravity", 24f, 0.4f, 0.9f, 1f);
            AddEffect(c, "shrinking", "Shrinking", 26f, 0.2f, 0f, 0.55f);
            AddEffect(c, "explosive", "Explosive", 18f, 2.8f, 1.2f, 1f);

            AddIngredient(c, "soda", "Soda Pop", 2, 2, 35, "sugared", "#37B6E9");
            AddIngredient(c, "donuts", "Day-Old Donuts", 3, 4, 38, "fuzzy", "#D9A066");
            AddIngredient(c, "flu_medicine", "Flu Medicine", 4, 4, 42, "heavy_lidded", "#7E57C2");
            AddIngredient(c, "gasoline", "Gasoline", 3, 3, 48, "paranoid", "#C9A227");
            // Base-effect carriers for the fixture chains (below the Slice top potencies where needed).
            AddIngredient(c, "flame_base", "Flame Base", 5, 5, 55, "flaming", "#E03A1E");
            AddIngredient(c, "munch_base", "Munch Base", 6, 5, 70, "munchies", "#C86BFF");
            AddIngredient(c, "dream_base", "Dream Base", 6, 5, 45, "dreamy", "#3B6BFF");
            // Slice pickle_juice is hoppy potency 80 -> hoppy base carrier.

            c.products.Add(new ProductData { id = "chips", displayName = "House Chips", baseCost = 8, baseValue = 32, maxIngredients = 3, scheme = MoneyScheme.Gambling });
            c.products.Add(new ProductData { id = "herb", displayName = "Heartland Green", baseCost = 8, baseValue = 24, maxIngredients = 2, harvestQuality = true, scheme = MoneyScheme.Bud });

            // Owned scheme front in city_b (Gambling -> chips) and a Bud front in ashford (herb).
            c.businesses.Add(new BusinessData { id = "card_room_fx", displayName = "Card Room", kind = "card_room_fx", askPrice = 420, scheme = MoneyScheme.Gambling });
            c.businesses.Add(new BusinessData { id = "grow_fx", displayName = "Back-Room Grow", kind = "grow_fx", askPrice = 220, scheme = MoneyScheme.Bud });
            c.sites.Add(new BusinessSiteData { siteId = CardSite, cityId = Slice.CityB, kind = "card_room_fx", incomePerTick = 4, integrityMax = 100, isHQ = false, sceneBindingId = CardSite });
            c.FindCity(Slice.CityB).businessSites.Add(CardSite);
            c.sites.Add(new BusinessSiteData { siteId = GrowSite, cityId = Slice.Ashford, kind = "grow_fx", incomePerTick = 14, integrityMax = 100, isHQ = false, sceneBindingId = GrowSite });
            c.FindCity(Slice.Ashford).businessSites.Add(GrowSite);

            // The 6 seeded Wave B mutation rules + one probe rule (explosive + soda -> shrinking)
            // used only to prove the depth-2 cap stops a third step.
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "hoppy", ingredientId = "soda", resultingEffectId = "anti_gravity", crazeWeight = 0.25f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "munchies", ingredientId = "donuts", resultingEffectId = "shrinking", crazeWeight = 0.25f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "flaming", ingredientId = "gasoline", resultingEffectId = "explosive", crazeWeight = 0.30f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "dreamy", ingredientId = "flu_medicine", resultingEffectId = "shrinking", crazeWeight = 0.20f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "anti_gravity", ingredientId = "donuts", resultingEffectId = "explosive", crazeWeight = 0.30f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "shrinking", ingredientId = "soda", resultingEffectId = "anti_gravity", crazeWeight = 0.20f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "explosive", ingredientId = "soda", resultingEffectId = "shrinking", crazeWeight = 0.10f });
            return c;
        }

        private GameManager NewGame()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            gm.NewGame();
            return gm;
        }

        private static MixResult Mix(WorldCatalog catalog, BalanceConfig cfg, float quality, params string[] ingredients)
        {
            return MixCalculator.Evaluate(new MixedBatch(Slice.ProductBourbon, new List<string>(ingredients), quality), cfg, catalog, 1f);
        }

        private static SaleResult SellBatch(GameManager gm, string productId, float quality, params string[] ingredients)
        {
            SaleResult r = gm.Sell(new MixedBatch(productId, new List<string>(ingredients), quality));
            Assert.IsTrue(r.success, r.error);
            return r;
        }

        private static void SetMarket(GameManager gm, string cityId, string productId, float modifier)
        {
            CityState city = gm.State.FindCity(cityId);
            for (int i = 0; i < city.marketDemand.Count; i++)
            {
                if (city.marketDemand[i].productId == productId) { city.marketDemand[i].modifier = modifier; return; }
            }
            city.marketDemand.Add(new ProductDemand { productId = productId, modifier = modifier });
        }

        private static int CountLog(GameManager gm, string type)
        {
            int n = 0;
            for (int i = 0; i < gm.State.log.Count; i++) if (gm.State.log[i].type == type) n++;
            return n;
        }

        private static void EmptyCarried(GameManager gm)
        {
            gm.State.player.bottles.Clear();
        }

        // ------------------------------------------------------------------ 1-2. ingredients & effects

        [Test]
        public void EverydayIngredients_ExistWithCampusSafeNamesAndEffects()
        {
            string[] ids = { "soda", "donuts", "flu_medicine", "gasoline" };
            string[] names = { "Soda Pop", "Day-Old Donuts", "Flu Medicine", "Gasoline" };
            string[] effects = { "sugared", "fuzzy", "heavy_lidded", "paranoid" };
            for (int i = 0; i < ids.Length; i++)
            {
                IngredientData ing = _catalog.FindIngredient(ids[i]);
                Assert.IsNotNull(ing, ids[i]);
                Assert.AreEqual(names[i], ing.displayName, ids[i] + " display name");
                Assert.AreEqual(effects[i], ing.effectId, ids[i] + " effect");
                Assert.IsNotNull(_catalog.FindEffect(ing.effectId), ids[i] + " effect exists");
                Assert.IsTrue(ing.cost > 0 && ing.valueAdd > 0 && ing.potency > 0, ids[i] + " numbers");
            }
            // energy_drink already exists once (no duplicate added).
            int energy = 0;
            for (int i = 0; i < _catalog.ingredients.Count; i++) if (_catalog.ingredients[i].id == "energy_drink") energy++;
            Assert.AreEqual(1, energy);
            Assert.AreEqual("Energy Drink", _catalog.FindIngredient("energy_drink").displayName);
        }

        [Test]
        public void NewEffects_HaveCanonIdsDisplayNamesAndMotionFields()
        {
            EffectData gravity = _catalog.FindEffect("anti_gravity");
            EffectData shrinking = _catalog.FindEffect("shrinking");
            EffectData explosive = _catalog.FindEffect("explosive");
            Assert.AreEqual("Anti-Gravity", gravity.displayName);
            Assert.AreEqual("Shrinking", shrinking.displayName);
            Assert.AreEqual("Explosive", explosive.displayName);
            Assert.IsTrue(gravity.hopHeight >= 0.9f, "anti-gravity floats (hopHeight 0.9)");
            Assert.IsTrue(shrinking.headScale <= 0.55f, "shrinking scales down (headScale 0.55)");
            Assert.IsTrue(explosive.hopHeight >= 1.2f && explosive.glowEmission > 2f, "explosive hops and pulses");
        }

        // ------------------------------------------------------------------ 3. mutation chains

        [Test]
        public void MutationRule_HoppyPlusSoda_ResolvesAntiGravity_Depth1()
        {
            MixResult mix = Mix(_catalog, _cfg, 1.0f, "pickle_juice", "soda");
            Assert.IsTrue(mix.valid, mix.error);
            Assert.AreEqual("hoppy", mix.dominantEffectId);
            Assert.AreEqual("anti_gravity", mix.mutationEffectId);
            Assert.AreEqual("anti_gravity", mix.resolvedEffectId);
            Assert.AreEqual(1, mix.mutationDepth);
            Assert.AreEqual(1, mix.mutationChain.Count);
            Assert.AreEqual("anti_gravity", mix.mutationChain[0]);
            Assert.AreEqual("soda", mix.mutationChainIngredients[0]);
            Assert.AreEqual(0.25f, mix.crazeWeight, 1e-5f);
        }

        [Test]
        public void MutationRule_MunchiesPlusDonuts_ResolvesShrinking_Depth1()
        {
            MixResult mix = Mix(_catalog, _cfg, 1.0f, "munch_base", "donuts");
            Assert.IsTrue(mix.valid, mix.error);
            Assert.AreEqual("munchies", mix.dominantEffectId);
            Assert.AreEqual("shrinking", mix.mutationEffectId);
            Assert.AreEqual(1, mix.mutationDepth);
            Assert.AreEqual(0.25f, mix.crazeWeight, 1e-5f);
        }

        [Test]
        public void MutationRule_FlamingPlusGasoline_ResolvesExplosive_Depth1()
        {
            MixResult mix = Mix(_catalog, _cfg, 1.0f, "flame_base", "gasoline");
            Assert.IsTrue(mix.valid, mix.error);
            Assert.AreEqual("flaming", mix.dominantEffectId);
            Assert.AreEqual("explosive", mix.mutationEffectId);
            Assert.AreEqual(1, mix.mutationDepth);
            Assert.AreEqual("gasoline", mix.mutationChainIngredients[0]);
            Assert.AreEqual(0.30f, mix.crazeWeight, 1e-5f);
        }

        [Test]
        public void MutationRule_DreamyPlusFluMedicine_ResolvesShrinking_Depth1()
        {
            MixResult mix = Mix(_catalog, _cfg, 1.0f, "dream_base", "flu_medicine");
            Assert.IsTrue(mix.valid, mix.error);
            Assert.AreEqual("dreamy", mix.dominantEffectId);
            Assert.AreEqual("shrinking", mix.mutationEffectId);
            Assert.AreEqual(1, mix.mutationDepth);
            Assert.AreEqual(0.20f, mix.crazeWeight, 1e-5f);
        }

        [Test]
        public void Chain_Depth2_HoppySodaThenAntiGravityDonuts_ResolvesExplosive()
        {
            MixResult mix = Mix(_catalog, _cfg, 1.2f, "pickle_juice", "soda", "donuts");
            Assert.IsTrue(mix.valid, mix.error);
            Assert.AreEqual(2, mix.mutationDepth, "depth 2 chain at 120% quality");
            Assert.AreEqual("explosive", mix.mutationEffectId);
            Assert.AreEqual("explosive", mix.resolvedEffectId);
            Assert.AreEqual(2, mix.mutationChain.Count);
            Assert.AreEqual("anti_gravity", mix.mutationChain[0]);
            Assert.AreEqual("explosive", mix.mutationChain[1]);
            Assert.AreEqual("soda", mix.mutationChainIngredients[0]);
            Assert.AreEqual("donuts", mix.mutationChainIngredients[1]);
            Assert.AreEqual(0.55f, mix.crazeWeight, 1e-5f, "crazeWeight accumulates 0.25 + 0.30");
        }

        [Test]
        public void Chain_Depth2_MunchiesDonutsThenShrinkingSoda_ResolvesAntiGravity()
        {
            MixResult mix = Mix(_catalog, _cfg, 1.2f, "munch_base", "donuts", "soda");
            Assert.IsTrue(mix.valid, mix.error);
            Assert.AreEqual(2, mix.mutationDepth);
            Assert.AreEqual("anti_gravity", mix.mutationEffectId);
            Assert.AreEqual("shrinking", mix.mutationChain[0]);
            Assert.AreEqual("anti_gravity", mix.mutationChain[1]);
            Assert.AreEqual("donuts", mix.mutationChainIngredients[0]);
            Assert.AreEqual("soda", mix.mutationChainIngredients[1]);
            Assert.AreEqual(0.45f, mix.crazeWeight, 1e-5f, "0.25 + 0.20");
        }

        [Test]
        public void Chain_Depth2_DreamyFluThenShrinkingSoda_ResolvesAntiGravity()
        {
            MixResult mix = Mix(_catalog, _cfg, 1.2f, "dream_base", "flu_medicine", "soda");
            Assert.IsTrue(mix.valid, mix.error);
            Assert.AreEqual(2, mix.mutationDepth);
            Assert.AreEqual("anti_gravity", mix.mutationEffectId);
            Assert.AreEqual("shrinking", mix.mutationChain[0]);
            Assert.AreEqual("anti_gravity", mix.mutationChain[1]);
            Assert.AreEqual(0.40f, mix.crazeWeight, 1e-5f, "0.20 + 0.20");
        }

        [Test]
        public void Chain_PurityGate_BlocksDepth2Below110Percent()
        {
            // Same batch at 100% quality: depth 1 only (anti_gravity), the second rule does not fire.
            MixResult gated = Mix(_catalog, _cfg, 1.0f, "pickle_juice", "soda", "donuts");
            Assert.IsTrue(gated.valid, gated.error);
            Assert.AreEqual(1, gated.mutationDepth, "purity 1.0 < mutationChainMinPurity 1.10 blocks depth 2");
            Assert.AreEqual("anti_gravity", gated.mutationEffectId);
            Assert.AreEqual(1, gated.mutationChain.Count);
            Assert.AreEqual(0.25f, gated.crazeWeight, 1e-5f);

            // At 120% (shake quality high) the chain reaches depth 2.
            MixResult full = Mix(_catalog, _cfg, 1.2f, "pickle_juice", "soda", "donuts");
            Assert.AreEqual(2, full.mutationDepth);

            // The gate is the tunable: raising it above 1.2 blocks even the 120% batch.
            BalanceConfig strict = _cfg.Clone();
            strict.mutationChainMinPurity = 1.25f;
            MixResult strictMix = Mix(_catalog, strict, 1.2f, "pickle_juice", "soda", "donuts");
            Assert.AreEqual(1, strictMix.mutationDepth, "1.2 < gate 1.25 blocks the chain");
            Assert.AreEqual("anti_gravity", strictMix.mutationEffectId);
        }

        [Test]
        public void Chain_DepthCap_StopsAtTwoSteps_EvenWhenAThirdRuleMatches()
        {
            // The fixture has the probe rule explosive + soda -> shrinking; the batch would chain
            // a third step if left uncapped. Default mutationMaxChainDepth 2 stops at explosive.
            MixResult mix = Mix(_catalog, _cfg, 1.2f, "pickle_juice", "soda", "donuts");
            Assert.AreEqual(2, mix.mutationDepth, "never more than 2 steps");
            Assert.AreEqual("explosive", mix.mutationEffectId, "the depth-3 probe rule does not apply");
            Assert.AreEqual(2, mix.mutationChain.Count);

            // The tunable can lower the cap to 1.
            BalanceConfig single = _cfg.Clone();
            single.mutationMaxChainDepth = 1;
            MixResult one = Mix(_catalog, single, 1.2f, "pickle_juice", "soda", "donuts");
            Assert.AreEqual(1, one.mutationDepth);
            Assert.AreEqual("anti_gravity", one.mutationEffectId);
        }

        [Test]
        public void Chain_Deterministic_SameOrderSameResult()
        {
            MixResult a = Mix(_catalog, _cfg, 1.2f, "pickle_juice", "soda", "donuts");
            MixResult b = Mix(_catalog, _cfg, 1.2f, "pickle_juice", "soda", "donuts");
            Assert.AreEqual(a.mutationEffectId, b.mutationEffectId);
            Assert.AreEqual(a.mutationDepth, b.mutationDepth);
            Assert.AreEqual(string.Join(",", a.mutationChain.ToArray()), string.Join(",", b.mutationChain.ToArray()));
            Assert.AreEqual(a.crazeWeight, b.crazeWeight, 1e-9f);

            // Reordering this particular batch still gives the same chain: the chain walks the
            // batch in addition order (rule O3) and here the same single trigger matches for each
            // step in both orders. (Order DOES change the chain when two triggers compete — see
            // Chain_TriggerResolvesByAdditionOrder.)
            MixResult reordered = Mix(_catalog, _cfg, 1.2f, "donuts", "pickle_juice", "soda");
            Assert.AreEqual("explosive", reordered.mutationEffectId);
            Assert.AreEqual(2, reordered.mutationDepth);
            Assert.AreEqual(a.mutationEffectId, reordered.mutationEffectId);
        }

        [Test]
        public void Chain_TriggerResolvesByAdditionOrder()
        {
            // Two ingredients can trigger the same base effect (hoppy): soda -> anti_gravity and a
            // probe hoppy + donuts -> shrinking. The first-added trigger wins (order rule O3).
            _catalog.mutationRules.Add(new MutationRuleData { baseEffectId = "hoppy", ingredientId = "donuts", resultingEffectId = "shrinking", crazeWeight = 0.15f });
            MixResult sodaFirst = Mix(_catalog, _cfg, 1.2f, "pickle_juice", "soda", "donuts");
            Assert.AreEqual("soda", sodaFirst.mutationChainIngredients[0], "soda added before donuts wins the hoppy trigger");
            Assert.AreEqual("anti_gravity", sodaFirst.mutationChain[0]);
            Assert.AreEqual("explosive", sodaFirst.resolvedEffectId);

            MixResult donutsFirst = Mix(_catalog, _cfg, 1.2f, "pickle_juice", "donuts", "soda");
            Assert.AreEqual("donuts", donutsFirst.mutationChainIngredients[0], "donuts added before soda wins the hoppy trigger");
            Assert.AreEqual("shrinking", donutsFirst.mutationChain[0]);
            Assert.AreEqual("anti_gravity", donutsFirst.resolvedEffectId, "shrinking + soda -> anti_gravity");
            Assert.AreNotEqual(sodaFirst.resolvedEffectId, donutsFirst.resolvedEffectId, "same multiset, different pour order -> different effect");
        }

        [Test]
        public void Chain_NoMatchingRule_LeavesDepthZero()
        {
            // hot_sauce first: potency 80 (big_head) dominates pickle_juice (80) by addition order (O2).
            MixResult mix = Mix(_catalog, _cfg, 1.2f, "hot_sauce", "pickle_juice");
            Assert.IsTrue(mix.valid, mix.error);
            Assert.AreEqual("big_head", mix.dominantEffectId);
            Assert.AreEqual("", mix.mutationEffectId);
            Assert.AreEqual("big_head", mix.resolvedEffectId);
            Assert.AreEqual(0, mix.mutationDepth);
            Assert.AreEqual(0, mix.mutationChain.Count);
            Assert.AreEqual(0f, mix.crazeWeight, 1e-6f);
        }

        // ------------------------------------------------------------------ 4. deals

        [Test]
        public void Deals_NoOffers_WhenNothingOwnedAndCrateEmpty()
        {
            GameManager gm = NewGame();
            gm.AdvanceTicks(17); // tick 24 = day rollover
            Assert.AreEqual(24, gm.State.tickIndex);
            Assert.AreEqual(0, gm.DealOffers.Count, "no owned scheme city and empty crate -> no offers");
            Assert.AreEqual(0, CountLog(gm, WorldEventTypes.DealOffered));
        }

        [Test]
        public void Deals_Rollover_GeneratesOffersForOwnedSchemeCity()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness(CardSite, 0).success);
            gm.AdvanceTicks(17); // tick 24 rollover
            Assert.AreEqual(3, gm.DealOffers.Count, "dealOffersPerDay 3 in the one owned scheme city");
            for (int i = 0; i < gm.DealOffers.Count; i++)
            {
                DealOffer o = gm.DealOffers[i];
                Assert.AreEqual("offer_" + (i + 1), o.id);
                Assert.AreEqual(Slice.CityB, o.cityId);
                Assert.AreEqual("chips", o.productId);
                Assert.AreEqual("", o.districtId, "Slice cities have no districts");
                Assert.IsTrue(o.qty >= 1 && o.qty <= 4, "qty 1..4");
                Assert.IsTrue(o.unitPrice >= 1, "price >= 1");
                Assert.AreEqual(24, o.createdTick);
                Assert.AreEqual(24 + _cfg.dealOfferLifetimeTicks, o.expiresTick);
                Assert.AreEqual(DealKinds.Phone, o.kind);
            }
            Assert.AreEqual(3, CountLog(gm, WorldEventTypes.DealOffered));
        }

        [Test]
        public void Deals_Rollover_GeneratesOffersForCityCrateProducts()
        {
            GameManager gm = NewGame();
            BottleStocks.Add(gm.State.FindCity(Slice.Ashford).crate, Slice.ProductBourbon, 100, 5);
            gm.AdvanceTicks(17); // tick 24 rollover
            Assert.AreEqual(3, gm.DealOffers.Count, "crate product makes Ashford an offer city");
            for (int i = 0; i < gm.DealOffers.Count; i++)
            {
                Assert.AreEqual(Slice.Ashford, gm.DealOffers[i].cityId);
                Assert.AreEqual(Slice.ProductBourbon, gm.DealOffers[i].productId);
            }
        }

        [Test]
        public void Deals_UnitPrice_RespectBandMarketAndRegularBonus()
        {
            GameManager gm = NewGame();
            CityState cityB = gm.State.FindCity(Slice.CityB);
            ProductData chips = _catalog.FindProduct("chips");
            SetMarket(gm, Slice.CityB, "chips", 1f);
            gm.State.player.respect = 10;
            Assert.AreEqual(28, DealRules.UnitPrice(gm.State, _cfg, _catalog, cityB, chips), "32 x 0.88 = 28.16 -> 28");
            gm.State.player.respect = 60;
            Assert.AreEqual(33, DealRules.UnitPrice(gm.State, _cfg, _catalog, cityB, chips), "32 x 1.03 = 32.96 -> 33");
            gm.State.player.respect = 100;
            Assert.AreEqual(37, DealRules.UnitPrice(gm.State, _cfg, _catalog, cityB, chips), "32 x 1.15 = 36.8 -> 37");

            gm.State.player.respect = 10;
            SetMarket(gm, Slice.CityB, "chips", 1.3f);
            Assert.AreEqual(37, DealRules.UnitPrice(gm.State, _cfg, _catalog, cityB, chips), "32 x 1.3 x 0.88 = 36.6 -> 37");

            SetMarket(gm, Slice.CityB, "chips", 1f);
            gm.State.player.regulars.Add(new RegularState { id = "regular_1", cityId = Slice.CityB, displayName = "Regular 1", favouriteProductId = "chips", dependence = 10 });
            Assert.AreEqual(31, DealRules.UnitPrice(gm.State, _cfg, _catalog, cityB, chips), "regular favourite: 32 x 0.88 x 1.10 = 31.0 -> 31");
        }

        [Test]
        public void Deals_Accept_MovesOfferToPendingDeal()
        {
            GameManager gm = NewGame();
            gm.TryBuyBusiness(CardSite, 0);
            gm.AdvanceTicks(17); // tick 24
            DealOffer offer = gm.DealOffers[0];
            CoreResult ok = gm.TryAcceptDeal(offer.id);
            Assert.IsTrue(ok.success, ok.error);
            Assert.AreEqual(2, gm.DealOffers.Count, "offer removed");
            Assert.AreEqual(1, gm.PendingDeals.Count);
            PendingDeal deal = gm.PendingDeals[0];
            Assert.AreEqual("deal_1", deal.id);
            Assert.AreEqual(offer.id, deal.offerId);
            Assert.AreEqual(offer.cityId, deal.cityId);
            Assert.AreEqual(offer.productId, deal.productId);
            Assert.AreEqual(offer.qty, deal.qty);
            Assert.AreEqual(offer.unitPrice, deal.unitPrice);
            Assert.AreEqual(24, deal.acceptedTick);
            Assert.AreEqual(24 + _cfg.dealDeadlineTicks, deal.deadlineTick);
            Assert.AreEqual(DealStatuses.Open, deal.status);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.DealAccepted));
            Assert.IsFalse(gm.TryAcceptDeal("nope").success, "unknown offer");
        }

        [Test]
        public void Deals_Accept_ExpiredOfferFailsAndIsRemoved()
        {
            GameManager gm = NewGame();
            gm.TryBuyBusiness(CardSite, 0);
            gm.AdvanceTicks(17); // tick 24
            gm.DealOffers[0].expiresTick = 24; // expired at the current tick
            string id = gm.DealOffers[0].id;
            CoreResult r = gm.TryAcceptDeal(id);
            Assert.IsFalse(r.success);
            Assert.IsTrue(r.error.Contains("expired"), r.error);
            Assert.AreEqual(2, gm.DealOffers.Count, "expired offer removed");
            Assert.AreEqual(0, gm.PendingDeals.Count);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.DealExpired));
        }

        [Test]
        public void Deals_Decline_RemovesTheOffer()
        {
            GameManager gm = NewGame();
            gm.TryBuyBusiness(CardSite, 0);
            gm.AdvanceTicks(17);
            string id = gm.DealOffers[0].id;
            Assert.IsTrue(gm.TryDeclineDeal(id).success);
            Assert.AreEqual(2, gm.DealOffers.Count);
            Assert.AreEqual(0, gm.PendingDeals.Count);
            Assert.IsFalse(gm.TryDeclineDeal(id).success, "already declined");
        }

        [Test]
        public void Deals_Complete_OnTime_PaysCourtesyUnitAndConsumesCarriedUnits()
        {
            GameManager gm = NewGame();
            gm.TryBuyBusiness(CardSite, 0);
            gm.AdvanceTicks(17); // tick 24 (not curfew)
            DealOffer offer = gm.DealOffers[0];
            Assert.IsTrue(gm.TryAcceptDeal(offer.id).success);
            PendingDeal deal = gm.PendingDeals[0];
            BottleStocks.Add(gm.State.player.bottles, "chips", 100, deal.qty + 2);

            DealCompleteResult res = gm.TryCompleteDeal(deal.id);
            Assert.IsTrue(res.success, res.error);
            Assert.AreEqual(deal.qty + 1, res.paidUnits, "qty + 1 courtesy unit on time");
            Assert.AreEqual(1, res.courtesyUnits);
            Assert.AreEqual(0, res.curfewBonus);
            Assert.IsTrue(res.onTime);
            int expected = (deal.qty + 1) * deal.unitPrice;
            Assert.AreEqual(expected, res.paid, "paid = (qty + 1) x unitPrice");
            Assert.AreEqual(expected, gm.State.player.dirtyCash);
            Assert.AreEqual(2, StashRules.UnitsOf(gm.State.player.bottles, "chips"), "qty units consumed from carried stock");
            Assert.AreEqual(DealStatuses.Done, deal.status);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.DealCompleted));
            Assert.IsFalse(gm.TryCompleteDeal(deal.id).success, "a done deal cannot complete twice");
        }

        [Test]
        public void Deals_Complete_NotEnoughCarried_FailsAtomically()
        {
            GameManager gm = NewGame();
            gm.TryBuyBusiness(CardSite, 0);
            gm.AdvanceTicks(17);
            DealOffer offer = gm.DealOffers[0];
            gm.TryAcceptDeal(offer.id);
            PendingDeal deal = gm.PendingDeals[0];
            EmptyCarried(gm);
            BottleStocks.Add(gm.State.player.bottles, "chips", 100, deal.qty - 1);
            int dirtyBefore = gm.State.player.dirtyCash;

            DealCompleteResult res = gm.TryCompleteDeal(deal.id);
            Assert.IsFalse(res.success);
            Assert.IsTrue(res.error.Contains("not enough"), res.error);
            Assert.AreEqual(deal.qty - 1, StashRules.UnitsOf(gm.State.player.bottles, "chips"), "stock untouched");
            Assert.AreEqual(dirtyBefore, gm.State.player.dirtyCash, "no money moved");
            Assert.AreEqual(DealStatuses.Open, deal.status, "deal stays open");
        }

        [Test]
        public void Deals_Complete_AfterDeadline_FailsAndExpires()
        {
            GameManager gm = NewGame();
            gm.TryBuyBusiness(CardSite, 0);
            gm.AdvanceTicks(17);
            DealOffer offer = gm.DealOffers[0];
            gm.TryAcceptDeal(offer.id);
            PendingDeal deal = gm.PendingDeals[0];
            BottleStocks.Add(gm.State.player.bottles, "chips", 100, deal.qty + 1);
            gm.AdvanceTicks(_cfg.dealDeadlineTicks + 1); // past deadlineTick

            DealCompleteResult res = gm.TryCompleteDeal(deal.id);
            Assert.IsFalse(res.success);
            Assert.IsTrue(res.error.Contains("deadline passed"), res.error);
            Assert.AreEqual(DealStatuses.Expired, deal.status);
            Assert.AreEqual(0, gm.State.player.dirtyCash, "no payment on a late deal");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.DealExpired));
        }

        [Test]
        public void Deals_Complete_DuringCurfew_AddsTenPercent()
        {
            GameManager gm = NewGame();
            gm.TryBuyBusiness(CardSite, 0);
            gm.AdvanceTicks(17); // tick 24
            DealOffer offer = gm.DealOffers[0];
            gm.TryAcceptDeal(offer.id);
            PendingDeal deal = gm.PendingDeals[0];
            BottleStocks.Add(gm.State.player.bottles, "chips", 100, deal.qty + 1);
            // Move the clock to 22:00 (curfew; deadline is still tick 32).
            gm.State.tickIndex = 22;
            Assert.IsTrue(ScheduleRules.IsCurfew(gm.State.tickIndex, _cfg));

            DealCompleteResult res = gm.TryCompleteDeal(deal.id);
            Assert.IsTrue(res.success, res.error);
            long basePay = (long)(deal.qty + 1) * deal.unitPrice;
            int expectedBonus = (int)Math.Round(basePay * 0.10, MidpointRounding.AwayFromZero);
            Assert.AreEqual(expectedBonus, res.curfewBonus, "curfew +10%");
            Assert.AreEqual(basePay + expectedBonus, res.paid);
            Assert.AreEqual(basePay + expectedBonus, gm.State.player.dirtyCash);
        }

        [Test]
        public void Deals_Rollover_ExpiresOffersAndPendingDeals_ThenGeneratesNewOffers()
        {
            _cfg.dealOfferLifetimeTicks = 2;
            _cfg.dealDeadlineTicks = 2;
            GameManager gm = NewGame();
            gm.TryBuyBusiness(CardSite, 0);
            gm.AdvanceTicks(17); // tick 24: 3 offers created, expire at 26
            Assert.AreEqual(3, gm.DealOffers.Count);
            Assert.IsTrue(gm.TryAcceptDeal(gm.DealOffers[0].id).success); // pending deadline 26
            PendingDeal deal = gm.PendingDeals[0];
            BottleStocks.Add(gm.State.player.bottles, "chips", 100, deal.qty + 1);

            gm.AdvanceTicks(24); // tick 48 rollover
            Assert.AreEqual(DealStatuses.Expired, deal.status, "open pending deal past its deadline is expired at rollover");
            Assert.AreEqual(3, gm.DealOffers.Count, "old offers expired, 3 new ones generated at tick 48");
            for (int i = 0; i < gm.DealOffers.Count; i++) Assert.AreEqual(48, gm.DealOffers[i].createdTick);
            Assert.AreEqual(3, CountLog(gm, WorldEventTypes.DealExpired), "2 expired offers + 1 expired pending deal logged");
        }

        [Test]
        public void Deals_OfferCap_LimitsOpenOffers()
        {
            _cfg.dealOfferCap = 2;
            _cfg.dealOffersPerDay = 5;
            _cfg.dealOfferLifetimeTicks = 48;
            GameManager gm = NewGame();
            gm.TryBuyBusiness(CardSite, 0);
            gm.AdvanceTicks(17); // tick 24
            Assert.AreEqual(2, gm.DealOffers.Count, "capped at dealOfferCap 2");
            Assert.IsTrue(gm.DealOffers[0].createdTick == 24 && gm.DealOffers[1].createdTick == 24);
            gm.AdvanceTicks(24); // tick 48: cap still full, offers live until 72
            Assert.AreEqual(2, gm.DealOffers.Count);
            Assert.AreEqual(24, gm.DealOffers[0].createdTick, "no new offers while the cap is full");
        }

        [Test]
        public void Deals_Deterministic_TwoIdenticalWorldsGenerateIdenticalOffers()
        {
            GameManager a = NewGame();
            GameManager b = NewGame();
            a.TryBuyBusiness(CardSite, 0);
            b.TryBuyBusiness(CardSite, 0);
            a.AdvanceTicks(17);
            b.AdvanceTicks(17);
            Assert.AreEqual(a.DealOffers.Count, b.DealOffers.Count);
            for (int i = 0; i < a.DealOffers.Count; i++)
            {
                Assert.AreEqual(a.DealOffers[i].id, b.DealOffers[i].id);
                Assert.AreEqual(a.DealOffers[i].productId, b.DealOffers[i].productId);
                Assert.AreEqual(a.DealOffers[i].qty, b.DealOffers[i].qty);
                Assert.AreEqual(a.DealOffers[i].unitPrice, b.DealOffers[i].unitPrice);
                Assert.AreEqual(a.DealOffers[i].expiresTick, b.DealOffers[i].expiresTick);
            }
        }

        // ------------------------------------------------------------------ 5. preferences

        [Test]
        public void Preferences_SeededPerProduct_FeaturedSchemeIsHeavier()
        {
            GameManager gm = NewGame();
            CityState cityB = gm.State.FindCity(Slice.CityB);
            CityState ash = gm.State.FindCity(Slice.Ashford);
            Assert.AreEqual(_catalog.products.Count, cityB.preferences.Count, "one preference per catalog product");
            Assert.AreEqual(_cfg.preferenceHomeSchemeWeight, RegularRules.PreferenceWeight(cityB, "chips"), 1e-5f, "Gambling front makes chips the featured product in city_b");
            Assert.AreEqual(_cfg.preferenceDefaultWeight, RegularRules.PreferenceWeight(cityB, Slice.ProductBourbon), 1e-5f);
            Assert.AreEqual(_cfg.preferenceDefaultWeight, RegularRules.PreferenceWeight(ash, "chips"), 1e-5f, "ashford has no scheme front yet");
            Assert.AreEqual(10, RegularRules.SalePreferenceBonusPercent(cityB, _cfg, "chips"));
            Assert.AreEqual(0, RegularRules.SalePreferenceBonusPercent(cityB, _cfg, Slice.ProductBourbon));
        }

        [Test]
        public void Preferences_SaleBonus_AddsTenPercentInFeaturedCity()
        {
            GameManager gm = NewGame();
            gm.State.player.currentCityId = Slice.CityB;
            SetMarket(gm, Slice.CityB, "chips", 1f);
            EmptyCarried(gm);
            // No owned Gambling front yet in the state -> city_b preferences were seeded at NewGame
            // with no featured scheme, so set the weight explicitly as the front would.
            CityState cityB = gm.State.FindCity(Slice.CityB);
            for (int i = 0; i < cityB.preferences.Count; i++) if (cityB.preferences[i].productId == "chips") cityB.preferences[i].weight = 1.25f;
            SaleResult preferred = SellBatch(gm, "chips", 1.0f);
            Assert.AreEqual(35, preferred.price, "32 + 10% (3) = 35");

            for (int i = 0; i < cityB.preferences.Count; i++) if (cityB.preferences[i].productId == "chips") cityB.preferences[i].weight = 1.0f;
            SaleResult neutral = SellBatch(gm, "chips", 1.0f);
            Assert.AreEqual(32, neutral.price, "weight 1.0 = no preference tip");
        }

        [Test]
        public void Preferences_BonusPercentTunable()
        {
            _cfg.preferenceSaleBonusPercent = 20;
            GameManager gm = new GameManager(_cfg, _catalog);
            gm.NewGame();
            gm.TryBuyBusiness(CardSite, 0); // now city_b's featured scheme is Gambling
            gm.State.player.currentCityId = Slice.CityB;
            SetMarket(gm, Slice.CityB, "chips", 1f);
            EmptyCarried(gm);
            CityState cityB = gm.State.FindCity(Slice.CityB);
            for (int i = 0; i < cityB.preferences.Count; i++) if (cityB.preferences[i].productId == "chips") cityB.preferences[i].weight = _cfg.preferenceHomeSchemeWeight;
            SaleResult sale = SellBatch(gm, "chips", 1.0f);
            Assert.AreEqual(38, sale.price, "32 + 20% (6) = 38");
        }

        // ------------------------------------------------------------------ 5. regulars

        [Test]
        public void Regulars_SaleCreatesRegular_WithProductAndEffect()
        {
            GameManager gm = NewGame();
            SaleResult sale = SellBatch(gm, Slice.ProductBourbon, 1.0f);
            Assert.AreEqual(18, sale.price, "no regular yet -> no tip");
            Assert.AreEqual(1, gm.Regulars.Count);
            RegularState r = gm.Regulars[0];
            Assert.AreEqual("regular_1", r.id);
            Assert.AreEqual(Slice.Ashford, r.cityId);
            Assert.AreEqual("Regular 1", r.displayName);
            Assert.AreEqual(Slice.ProductBourbon, r.favouriteProductId);
            Assert.AreEqual("", r.favouriteEffectId, "plain bottle has no effect ingredient");
            Assert.AreEqual(_cfg.regularDependencePerSale, r.dependence);
            Assert.AreEqual(gm.State.tickIndex, r.lastServedTick);
            Assert.IsFalse(r.demanding);
        }

        [Test]
        public void Regulars_DependenceRises_ProductOnly_EffectOnly_AndBoth()
        {
            GameManager gm = NewGame();
            gm.State.player.regulars.Add(new RegularState { id = "regular_1", cityId = Slice.Ashford, displayName = "Regular 1", favouriteProductId = "bourbon", favouriteEffectId = "big_head", dependence = 0 });
            SellBatch(gm, "chips", 1.0f, "hot_sauce"); // effect big_head only -> +4
            Assert.AreEqual(4, gm.Regulars[0].dependence, "effect-only match +4");
            Assert.AreEqual(1, gm.Regulars.Count, "matched the existing regular (no new one)");
            SellBatch(gm, "bourbon", 1.0f, "hot_sauce"); // product + effect -> +8
            Assert.AreEqual(12, gm.Regulars[0].dependence, "product AND effect +8");
            SellBatch(gm, "bourbon", 1.0f); // product only -> +4
            Assert.AreEqual(16, gm.Regulars[0].dependence, "product-only match +4");
        }

        [Test]
        public void Regulars_CrossHookAndDemanding_Events_AndDemandingTip()
        {
            GameManager gm = NewGame();
            gm.State.player.regulars.Add(new RegularState { id = "regular_1", cityId = Slice.Ashford, displayName = "Regular 1", favouriteProductId = "bourbon", favouriteEffectId = "", dependence = 56 });
            SaleResult first = SellBatch(gm, "bourbon", 1.0f);
            Assert.AreEqual(18, first.price, "not demanding yet");
            Assert.AreEqual(60, gm.Regulars[0].dependence);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.RegularHooked), "RegularHooked at 60");
            Assert.IsFalse(gm.Regulars[0].demanding);
            Assert.IsNull(gm.DemandingRegular(Slice.Ashford));

            gm.Regulars[0].dependence = 66;
            SellBatch(gm, "bourbon", 1.0f);
            Assert.AreEqual(70, gm.Regulars[0].dependence);
            Assert.IsTrue(gm.Regulars[0].demanding, "demanding at 70");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.RegularDemanding));
            Assert.AreSame(gm.Regulars[0], gm.DemandingRegular(Slice.Ashford));
            Assert.AreSame(gm.Regulars[0], gm.DemandingRegular(""), "empty cityId = current city");
            Assert.IsNull(gm.DemandingRegular(Slice.CityB));

            // Serving the demanding regular: +20% tip on the price and demanding is cleared.
            SaleResult served = SellBatch(gm, "bourbon", 1.0f);
            Assert.AreEqual(21, served.price, "18 + 20% (3, integer) = 21");
            Assert.IsFalse(gm.Regulars[0].demanding, "demanding cleared by serving");
            Assert.AreEqual(74, gm.Regulars[0].dependence, "sale still adds dependence");
            Assert.IsNull(gm.DemandingRegular(Slice.Ashford));
        }

        [Test]
        public void Regulars_NonMatchingSale_DoesNotTipOrClearDemanding()
        {
            GameManager gm = NewGame();
            gm.State.player.regulars.Add(new RegularState { id = "regular_1", cityId = Slice.Ashford, displayName = "Regular 1", favouriteProductId = "herb", favouriteEffectId = "", dependence = 90, demanding = true });
            SaleResult sale = SellBatch(gm, Slice.ProductBourbon, 1.0f);
            Assert.AreEqual(18, sale.price, "no demanding tip for a non-matching product");
            Assert.IsTrue(gm.Regulars[0].demanding, "still demanding");
            Assert.AreEqual(90, gm.Regulars[0].dependence, "no dependence change");
        }

        [Test]
        public void Regulars_DependenceDecaysPerDay()
        {
            GameManager gm = NewGame();
            gm.State.player.regulars.Add(new RegularState { id = "regular_1", cityId = Slice.Ashford, displayName = "Regular 1", favouriteProductId = "bourbon", dependence = 10 });
            gm.AdvanceTicks(17); // tick 24 rollover
            Assert.AreEqual(9, gm.Regulars[0].dependence, "decay 1/day");
            gm.AdvanceTicks(24); // tick 48 rollover
            Assert.AreEqual(8, gm.Regulars[0].dependence);
            gm.Regulars[0].dependence = 0;
            gm.AdvanceTicks(24);
            Assert.AreEqual(0, gm.Regulars[0].dependence, "floored at 0");
        }

        [Test]
        public void Regulars_RespectTheCap()
        {
            _cfg.regularCap = 1;
            GameManager gm = new GameManager(_cfg, _catalog);
            gm.NewGame();
            gm.State.player.regulars.Add(new RegularState { id = "regular_1", cityId = Slice.Ashford, displayName = "Regular 1", favouriteProductId = "other_product", dependence = 0 });
            SellBatch(gm, Slice.ProductBourbon, 1.0f);
            Assert.AreEqual(1, gm.Regulars.Count, "cap 1 reached: no new regular created");
            Assert.AreEqual(0, gm.Regulars[0].dependence, "unrelated regular untouched");
        }

        [Test]
        public void Regulars_DealCompletionFeedsTheCityRegulars()
        {
            GameManager gm = NewGame();
            gm.TryBuyBusiness(CardSite, 0);
            gm.AdvanceTicks(17);
            DealOffer offer = gm.DealOffers[0];
            gm.TryAcceptDeal(offer.id);
            PendingDeal deal = gm.PendingDeals[0];
            BottleStocks.Add(gm.State.player.bottles, "chips", 100, deal.qty + 1);
            Assert.IsTrue(gm.TryCompleteDeal(deal.id).success);
            Assert.AreEqual(1, gm.Regulars.Count, "deal completion created a regular");
            Assert.AreEqual(Slice.CityB, gm.Regulars[0].cityId);
            Assert.AreEqual("chips", gm.Regulars[0].favouriteProductId);
            Assert.AreEqual(_cfg.regularDependencePerSale, gm.Regulars[0].dependence);
        }

        // ------------------------------------------------------------------ save / migration

        [Test]
        public void SaveRoundTrip_PreservesDealsRegularsAndPreferences()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.TryBuyBusiness(CardSite, 0);
            gm.AdvanceTicks(17); // offers generated in city_b
            gm.TryAcceptDeal(gm.DealOffers[0].id);
            gm.State.player.currentCityId = Slice.CityB;
            gm.State.player.regulars.Add(new RegularState { id = "regular_1", cityId = Slice.CityB, displayName = "Regular 1", favouriteProductId = "chips", favouriteEffectId = "", dependence = 12, demanding = false });
            gm.State.player.regulars[0].lastServedTick = 24;

            Assert.IsTrue(saves.Save(gm.State), "save");
            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(13, result.fromSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "v7 state round-trips deep-equal");
            Assert.AreEqual(2, result.state.player.dealOffers.Count);
            Assert.AreEqual(1, result.state.player.pendingDeals.Count);
            Assert.AreEqual(1, result.state.player.regulars.Count);
            Assert.AreEqual(_cfg.preferenceHomeSchemeWeight, RegularRules.PreferenceWeight(result.state.FindCity(Slice.CityB), "chips"), 1e-5f, "preferences persisted");
        }

        [Test]
        public void MigrationV6ToV7_AddsWaveBDefaults()
        {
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
        public void Normalise_RepairsDealRegularPreferenceFields()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.dealOffers.Add(null);
            state.player.dealOffers.Add(new DealOffer { id = "", productId = "chips", qty = 0, unitPrice = -5 });
            state.player.dealOffers.Add(new DealOffer { id = "offer_1", cityId = null, districtId = null, productId = "chips", qty = -2, unitPrice = -1, createdTick = -1, expiresTick = -1 });
            state.player.pendingDeals.Add(null);
            state.player.pendingDeals.Add(new PendingDeal { id = "", productId = "chips" });
            state.player.pendingDeals.Add(new PendingDeal { id = "deal_1", offerId = null, cityId = null, productId = "chips", qty = -1, unitPrice = -1, status = "" });
            state.player.regulars.Add(null);
            state.player.regulars.Add(new RegularState { id = "", cityId = "x" });
            state.player.regulars.Add(new RegularState { id = "regular_1", cityId = Slice.Ashford, displayName = null, favouriteEffectId = null, dependence = 150, lastServedTick = -3 });
            state.cities[0].preferences.Clear();
            state.cities[0].preferences.Add(null);
            state.cities[0].preferences.Add(new ProductPreference { productId = "", weight = 2f });
            state.cities[0].preferences.Add(new ProductPreference { productId = "chips", weight = float.NaN });
            state.cities[0].preferences.Add(new ProductPreference { productId = "herb", weight = -1f });

            SaveMigration.Normalise(state);

            Assert.AreEqual(1, state.player.dealOffers.Count);
            Assert.AreEqual("offer_1", state.player.dealOffers[0].id);
            Assert.AreEqual(1, state.player.dealOffers[0].qty, "qty floor 1");
            Assert.AreEqual(0, state.player.dealOffers[0].unitPrice);
            Assert.AreEqual("", state.player.dealOffers[0].cityId);
            Assert.AreEqual(1, state.player.pendingDeals.Count);
            Assert.AreEqual(DealStatuses.Open, state.player.pendingDeals[0].status, "empty status defaults to open");
            Assert.AreEqual(1, state.player.pendingDeals[0].qty);
            Assert.AreEqual(1, state.player.regulars.Count);
            Assert.AreEqual(100, state.player.regulars[0].dependence, "dependence clamped to 100");
            Assert.AreEqual(0, state.player.regulars[0].lastServedTick);
            Assert.AreEqual("", state.player.regulars[0].favouriteEffectId);
            Assert.AreEqual(2, state.cities[0].preferences.Count, "blank/null preferences dropped");
            Assert.AreEqual(1f, state.cities[0].preferences[0].weight, 1e-5f, "NaN weight repaired to 1");
            Assert.AreEqual(1f, state.cities[0].preferences[1].weight, 1e-5f, "non-positive weight repaired to 1");
        }
    }
}
