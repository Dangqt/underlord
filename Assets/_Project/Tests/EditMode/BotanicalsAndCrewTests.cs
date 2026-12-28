using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// L2-01 "Botanicals + crew v1": the botanicals product line (harvest-quality product,
    /// harvest products' quality range + pricing, grow-op front), the second producer (catalog
    /// driven: productionProductId / productionSiteKind / TraitData chemistryMod), crew loyalty
    /// &amp; daily wages (CrewRules + the EconomySim rollover + GameEvents.OnCrewChanged),
    /// harvesting/selling units with the same counters, save round-trip and determinism.
    /// </summary>
    [TestFixture]
    public class BotanicalsAndCrewTests
    {
        private const string HerbId = "herb";
        private const string RosaId = "rosa";
        private const string GrowOpKind = "grow_op";
        private const string GrowSiteId = "ashford_grow";
        private const string GreenThumbId = "green_thumb";
        private const string FlamingId = "flaming";
        private const string MunchiesId = "munchies";
        private const string SeedCloneId = "seed_clone";
        private const string BloomTonicId = "bloom_tonic";

        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _catalog = L2Catalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        // ------------------------------------------------------------------ fixture

        /// <summary>
        /// The slice fixture plus the L2 botanicals content (mirrors the seeder values): harvest
        /// product + 3 ingredients + 2 effects, the grow-op business/site, the botanist (trait,
        /// wage, production site kind) and a wage on the first crew member.
        /// </summary>
        private static WorldCatalog L2Catalog()
        {
            WorldCatalog c = Slice.BuildCatalog();
            c.effects.Add(new EffectData { id = FlamingId, displayName = "Flaming", durationSec = 20f, headScale = 1f, glowEmission = 2f, hopHeight = 0f });
            c.effects.Add(new EffectData { id = MunchiesId, displayName = "Munchies", durationSec = 18f, headScale = 1f, glowEmission = 0f, hopHeight = 0.18f });
            c.products.Add(new ProductData { id = HerbId, displayName = "Heartland Green", baseCost = 8, baseValue = 24, maxIngredients = 2, harvestQuality = true });
            c.ingredients.Add(new IngredientData { id = SeedCloneId, displayName = "Clone Cuttings", cost = 6, valueAdd = 0, potency = 0, effectId = "", liquidColor = new ColorRGBA(0.37f, 0.55f, 0.23f, 1f) });
            c.ingredients.Add(new IngredientData { id = BloomTonicId, displayName = "Bloom Tonic", cost = 7, valueAdd = 5, potency = 70, effectId = MunchiesId, liquidColor = new ColorRGBA(0.78f, 0.42f, 1f, 1f) });
            IngredientData honey = c.FindIngredient("chili_honey");
            honey.cost = 6;
            honey.valueAdd = 5;
            honey.potency = 55;
            honey.effectId = FlamingId;
            c.traits.Add(new TraitData { id = GreenThumbId, loyaltyDeltaPerDay = 0, chemistryMod = 0.15f });
            c.businesses.Add(new BusinessData { id = GrowOpKind, displayName = "Back-Room Grow", kind = GrowOpKind, askPrice = 220, launderPerDay = 0, respectReqCharm = 40, intimidateDiscount = 100, heatOnIntimidate = 15 });
            c.sites.Add(new BusinessSiteData { siteId = GrowSiteId, cityId = Slice.Ashford, kind = GrowOpKind, incomePerTick = 14, integrityMax = 100, isHQ = false, sceneBindingId = GrowSiteId });
            c.FindCity(Slice.Ashford).businessSites.Add(GrowSiteId);
            c.underlinks.Add(new UnderlinkData
            {
                id = RosaId,
                displayName = "Rosa",
                factionId = "",
                aggression = 0,
                greed = 0,
                competence = 65,
                dialogueTreeId = "recruit_rosa",
                bottlesPerDay = 4,
                bottleQuality = 0.95f,
                productionProductId = HerbId,
                wagePerDay = 12,
                traitId = GreenThumbId,
                productionSiteKind = GrowOpKind
            });
            c.FindUnderlink(Slice.Darlene).wagePerDay = 15;
            return c;
        }

        /// <summary>L2 config with rival aggression silenced so multi-day crew/rollover tests are not disturbed by raids.</summary>
        private static BalanceConfig QuietConfig()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.rivalExpansionBaseChancePerMille = 0;
            return cfg;
        }

        private static GameManager NewL2Game(BalanceConfig cfg = null, WorldCatalog catalog = null)
        {
            GameManager gm = new GameManager(cfg ?? Slice.NewConfig(), catalog ?? L2Catalog());
            gm.NewGame();
            return gm;
        }

        private static void AdvanceToNextRollover(GameManager gm)
        {
            long tick = gm.State.tickIndex;
            int to = (int)(24L - (tick % 24L));
            if (to <= 0) to = 24;
            gm.AdvanceTicks(to);
            Assert.AreEqual(0L, gm.State.tickIndex % 24L, "should land on a day rollover");
        }

        /// <summary>Buys the grow-op front ($220 dirty), recruits the botanist and assigns her to Ashford.</summary>
        private static void HireBotanist(GameManager gm)
        {
            gm.AddDirtyCash(220);
            CoreResult bought = gm.TryBuyBusiness(GrowSiteId);
            Assert.IsTrue(bought.success, "buy grow op: " + bought.error);
            CoreResult recruited = gm.TryRecruitWorker(RosaId);
            Assert.IsTrue(recruited.success, "recruit botanist: " + recruited.error);
            CoreResult assigned = gm.TryAssignUnderling(RosaId, Slice.Ashford);
            Assert.IsTrue(assigned.success, "assign botanist: " + assigned.error);
        }

        // ------------------------------------------------------------------ content + pricing

        [Test]
        public void Content_HerbProduct_IsA24BaseHarvestQualityProduct()
        {
            ProductData herb = _catalog.FindProduct(HerbId);
            Assert.IsNotNull(herb);
            Assert.AreEqual("Heartland Green", herb.displayName);
            Assert.AreEqual(24, herb.baseValue);
            Assert.AreEqual(8, herb.baseCost);
            Assert.AreEqual(2, herb.maxIngredients);
            Assert.IsTrue(herb.harvestQuality, "the herb product carries harvest quality (quality 0..shakeQualityHigh)");
            ProductData bourbon = _catalog.FindProduct(Slice.ProductBourbon);
            Assert.IsFalse(bourbon.harvestQuality, "bourbon keeps shake-quality snapping");
            Assert.AreEqual(18, bourbon.baseValue);
        }

        [Test]
        public void Content_IngredientsAndEffects_MatchTheBotanicalsLine()
        {
            IngredientData seed = _catalog.FindIngredient(SeedCloneId);
            Assert.IsNotNull(seed);
            Assert.AreEqual("Clone Cuttings", seed.displayName);
            Assert.AreEqual(6, seed.cost);
            Assert.AreEqual(0, seed.valueAdd);
            Assert.AreEqual(0, seed.potency);
            Assert.AreEqual("", seed.effectId);

            IngredientData tonic = _catalog.FindIngredient(BloomTonicId);
            Assert.IsNotNull(tonic);
            Assert.AreEqual("Bloom Tonic", tonic.displayName);
            Assert.AreEqual(7, tonic.cost);
            Assert.AreEqual(5, tonic.valueAdd);
            Assert.IsTrue(tonic.potency > 0);
            Assert.AreEqual(MunchiesId, tonic.effectId);

            IngredientData honey = _catalog.FindIngredient("chili_honey");
            Assert.AreEqual("Chili Honey", honey.displayName);
            Assert.AreEqual(6, honey.cost);
            Assert.AreEqual(5, honey.valueAdd);
            Assert.AreEqual(FlamingId, honey.effectId);

            EffectData flaming = _catalog.FindEffect(FlamingId);
            Assert.IsNotNull(flaming);
            Assert.AreEqual("Flaming", flaming.displayName);
            Assert.AreEqual(20f, flaming.durationSec, 1e-4f);
            Assert.AreEqual(2f, flaming.glowEmission, 1e-4f);
            Assert.AreEqual(0f, flaming.hopHeight, 1e-4f);

            EffectData munchies = _catalog.FindEffect(MunchiesId);
            Assert.IsNotNull(munchies);
            Assert.AreEqual("Munchies", munchies.displayName);
            Assert.AreEqual(18f, munchies.durationSec, 1e-4f);
            Assert.AreEqual(0.18f, munchies.hopHeight, 1e-4f);
        }

        [Test]
        public void Content_BotanistAndTrait_AreCatalogDriven()
        {
            UnderlinkData rosa = _catalog.FindUnderlink(RosaId);
            Assert.IsNotNull(rosa);
            Assert.AreEqual("Rosa", rosa.displayName);
            Assert.AreEqual("", rosa.factionId);
            Assert.AreEqual("recruit_rosa", rosa.dialogueTreeId);
            Assert.AreEqual(HerbId, rosa.productionProductId);
            Assert.AreEqual(4, rosa.bottlesPerDay);
            Assert.AreEqual(0.95f, rosa.bottleQuality, 1e-5f);
            Assert.AreEqual(12, rosa.wagePerDay);
            Assert.AreEqual(GreenThumbId, rosa.traitId);
            Assert.AreEqual(GrowOpKind, rosa.productionSiteKind);

            TraitData trait = _catalog.FindTrait(GreenThumbId);
            Assert.IsNotNull(trait, "WorldCatalog.FindTrait must find the trait asset data");
            Assert.AreEqual(0.15f, trait.chemistryMod, 1e-5f);
            Assert.AreEqual(0, trait.loyaltyDeltaPerDay);
            Assert.IsNull(_catalog.FindTrait("no_such_trait"));
            Assert.IsNull(_catalog.FindTrait(""));
            Assert.IsNull(_catalog.FindTrait(null));

            Assert.AreEqual(15, _catalog.FindUnderlink(Slice.Darlene).wagePerDay);
            Assert.AreEqual("", _catalog.FindUnderlink(Slice.Darlene).productionSiteKind);

            BusinessData grow = _catalog.FindBusinessByKind(GrowOpKind);
            Assert.IsNotNull(grow);
            Assert.AreEqual("Back-Room Grow", grow.displayName);
            Assert.AreEqual(220, grow.askPrice);
            Assert.AreEqual(0, grow.launderPerDay);
            BusinessSiteData site = _catalog.FindSite(GrowSiteId);
            Assert.IsNotNull(site);
            Assert.AreEqual(Slice.Ashford, site.cityId);
            Assert.AreEqual(GrowOpKind, site.kind);
            Assert.AreEqual(GrowSiteId, site.sceneBindingId);
            Assert.IsTrue(_catalog.FindCity(Slice.Ashford).businessSites.Contains(GrowSiteId), "the grow site belongs to Ashford");
        }

        [Test]
        public void Pricing_HarvestQuality_UsesTheSameFormulaAtDayAndNight()
        {
            BalanceConfig cfg = Slice.NewConfig();
            // tick 7 = Day 1 07:00 (day, x1.0); tick 19 = Day 1 19:00 (night, x1.5).
            MixResult day = MixCalculator.EvaluateAtTick(new MixedBatch(HerbId, null, 1.10f), cfg, _catalog, 7);
            Assert.IsTrue(day.valid, day.error);
            Assert.AreEqual(1.10f, day.quality, 1e-5f, "harvest quality is kept as produced (no shake snap)");
            Assert.AreEqual(24, day.baseValue);
            Assert.AreEqual(0, day.valueAddTotal);
            Assert.AreEqual(26, day.price, "24 * 1.10 * 1.0 = 26.4 -> 26");
            Assert.AreEqual(26.4, day.rawPrice, 1e-3);

            MixResult night = MixCalculator.EvaluateAtTick(new MixedBatch(HerbId, null, 1.10f), cfg, _catalog, 19);
            Assert.IsTrue(night.valid, night.error);
            Assert.AreEqual(40, night.price, "24 * 1.10 * 1.5 = 39.6 -> 40");

            MixResult at120 = MixCalculator.EvaluateAtTick(new MixedBatch(HerbId, null, 1.2f), cfg, _catalog, 7);
            Assert.IsTrue(at120.valid);
            Assert.AreEqual(29, at120.price, "24 * 1.2 = 28.8 -> 29");
        }

        [Test]
        public void Pricing_HarvestQuality_RejectsOutOfRange_AndShakeProductsStillRejectIt()
        {
            BalanceConfig cfg = Slice.NewConfig();
            MixResult zero = MixCalculator.EvaluateAtTick(new MixedBatch(HerbId, null, 0f), cfg, _catalog, 7);
            Assert.IsFalse(zero.valid);
            Assert.IsTrue(zero.error.Contains("outside the allowed range"), zero.error);
            MixResult above = MixCalculator.EvaluateAtTick(new MixedBatch(HerbId, null, 1.5f), cfg, _catalog, 7);
            Assert.IsFalse(above.valid);
            MixResult nan = MixCalculator.EvaluateAtTick(new MixedBatch(HerbId, null, float.NaN), cfg, _catalog, 7);
            Assert.IsFalse(nan.valid);

            MixResult bourbon = MixCalculator.EvaluateAtTick(new MixedBatch(Slice.ProductBourbon, null, 1.10f), cfg, _catalog, 7);
            Assert.IsFalse(bourbon.valid, "a shake-quality product still rejects 1.10");
            Assert.IsTrue(bourbon.error.Contains("shake quality"), bourbon.error);
        }

        [Test]
        public void Pricing_HerbIngredients_ValueAddPotencyAndDominantEffect()
        {
            BalanceConfig cfg = Slice.NewConfig();
            MixResult cloneOnly = MixCalculator.EvaluateAtTick(new MixedBatch(HerbId, new[] { SeedCloneId }, 1.0f), cfg, _catalog, 7);
            Assert.IsTrue(cloneOnly.valid, cloneOnly.error);
            Assert.AreEqual(24, cloneOnly.price, "seed_clone adds no value");
            Assert.AreEqual("", cloneOnly.dominantEffectId, "the grow starter has no effect");

            MixResult tonic = MixCalculator.EvaluateAtTick(new MixedBatch(HerbId, new[] { BloomTonicId }, 1.0f), cfg, _catalog, 7);
            Assert.IsTrue(tonic.valid, tonic.error);
            Assert.AreEqual(29, tonic.price, "(24 + 5) * 1.0");
            Assert.AreEqual(MunchiesId, tonic.dominantEffectId);

            MixResult both = MixCalculator.EvaluateAtTick(new MixedBatch(HerbId, new[] { BloomTonicId, "chili_honey" }, 1.0f), cfg, _catalog, 7);
            Assert.IsTrue(both.valid, both.error);
            Assert.AreEqual(34, both.price, "(24 + 5 + 5) * 1.0");
            Assert.AreEqual(MunchiesId, both.dominantEffectId, "bloom_tonic (70) outranks chili_honey (55)");
            Assert.AreEqual(2, both.ingredientCount);

            MixResult tooMany = MixCalculator.EvaluateAtTick(new MixedBatch(HerbId, new[] { BloomTonicId, "chili_honey", SeedCloneId }, 1.0f), cfg, _catalog, 7);
            Assert.IsFalse(tooMany.valid, "herb maxIngredients is 2");
            Assert.IsTrue(tooMany.error.Contains("too many ingredients"), tooMany.error);
        }

        [Test]
        public void QualityHelpers_AreProductAware()
        {
            BalanceConfig cfg = Slice.NewConfig();
            ProductData herb = _catalog.FindProduct(HerbId);
            ProductData bourbon = _catalog.FindProduct(Slice.ProductBourbon);
            Assert.IsFalse(MixCalculator.UsesShakeQuality(herb));
            Assert.IsTrue(MixCalculator.UsesShakeQuality(bourbon));
            Assert.IsTrue(MixCalculator.UsesShakeQuality(null));

            int percent;
            Assert.IsTrue(MixCalculator.TryQualityPercent(1.10f, herb, cfg, out percent));
            Assert.AreEqual(110, percent);
            Assert.IsTrue(MixCalculator.TryQualityPercent(0.95f, herb, cfg, out percent));
            Assert.AreEqual(95, percent);
            Assert.IsTrue(MixCalculator.TryQualityPercent(1.2f, herb, cfg, out percent));
            Assert.AreEqual(120, percent);
            Assert.IsFalse(MixCalculator.TryQualityPercent(1.25f, herb, cfg, out percent));
            Assert.IsFalse(MixCalculator.TryQualityPercent(0f, herb, cfg, out percent));
            Assert.IsFalse(MixCalculator.TryQualityPercent(float.NaN, herb, cfg, out percent));
            Assert.IsFalse(MixCalculator.TryQualityPercent(1.10f, bourbon, cfg, out percent), "shake products keep the snap rule");

            Assert.IsTrue(MixCalculator.IsQualityPercent(110, herb, cfg));
            Assert.IsTrue(MixCalculator.IsQualityPercent(1, herb, cfg));
            Assert.IsTrue(MixCalculator.IsQualityPercent(120, herb, cfg));
            Assert.IsFalse(MixCalculator.IsQualityPercent(0, herb, cfg));
            Assert.IsFalse(MixCalculator.IsQualityPercent(121, herb, cfg));
            Assert.IsFalse(MixCalculator.IsQualityPercent(110, bourbon, cfg));

            float q;
            Assert.IsTrue(MixCalculator.TryQuality(1.10f, herb, cfg, out q));
            Assert.AreEqual(1.10f, q, 1e-5f);
            Assert.IsTrue(MixCalculator.TryQuality(0.8f, herb, cfg, out q), "a shake-quality value is also a valid harvest quality");
        }

        // ------------------------------------------------------------------ grow-op front

        [Test]
        public void BuyGrowOp_Costs220Dirty_AndFailsAtomicallyWhenShort()
        {
            GameManager gm = NewL2Game();
            BusinessState site = gm.State.FindBusiness(GrowSiteId, out _);
            Assert.IsNotNull(site);
            Assert.AreEqual(GrowOpKind, site.kind);

            CoreResult poor = gm.TryBuyBusiness(GrowSiteId);
            Assert.IsFalse(poor.success);
            Assert.IsTrue(poor.error.Contains("insufficient dirty cash"), poor.error);
            Assert.IsTrue(poor.error.Contains("220"), poor.error);
            Assert.AreEqual(OwnerIds.Neutral, gm.State.FindBusiness(GrowSiteId, out _).owner, "failed buy changes nothing");

            gm.AddDirtyCash(300);
            CoreResult bought = gm.TryBuyBusiness(GrowSiteId);
            Assert.IsTrue(bought.success, bought.error);
            Assert.AreEqual(OwnerIds.Player, gm.State.FindBusiness(GrowSiteId, out _).owner);
            Assert.AreEqual(80, gm.State.player.dirtyCash, "askPrice 220 from dirty cash");
            Assert.IsFalse(gm.TryBuyBusiness(GrowSiteId).success, "already owned");
            Assert.AreEqual(100, gm.State.FindBusiness(GrowSiteId, out _).integrity, "integrity restored to max");
        }

        [Test]
        public void GrowOp_CountsTowardCityControl_LikeOtherSites()
        {
            // L2 Ashford has 4 sites: HQ, Spur, Diner, Grow. Capture = HQ + >= 60% (3 of 4).
            GameManager gm = NewL2Game();
            gm.AddDirtyCash(220);
            Assert.IsTrue(gm.TryBuyBusiness(GrowSiteId).success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.HqAshford, 0).success);
            Assert.AreEqual(4, gm.State.FindCity(Slice.Ashford).businesses.Count, "L2 Ashford has 4 sites: HQ, Spur, Diner, Grow");
            Assert.AreEqual(Slice.FactionReds, gm.GetCity(Slice.Ashford).ownerFactionId, "HQ + grow = 2 of 4 (50%) -> no capture");

            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.Ashford).ownerFactionId, "HQ + 3 of 4 sites (75%) flips Ashford");
            Assert.IsTrue(gm.State.player.capturedCityIds.Contains(Slice.Ashford));
        }

        [Test]
        public void GrowOp_AccruesIncomeIntoStockpileLikeOtherSites()
        {
            GameManager gm = NewL2Game();
            gm.AddDirtyCash(220);
            Assert.IsTrue(gm.TryBuyBusiness(GrowSiteId).success);
            BusinessState site = gm.State.FindBusiness(GrowSiteId, out _);
            Assert.AreEqual(0, site.stockpile);
            gm.AdvanceTicks(10); // day, Heat 0: floor(14) per tick
            Assert.AreEqual(140, site.stockpile, "incomePerTick 14 x 10 ticks");
            int collected = gm.CollectSite(GrowSiteId);
            Assert.AreEqual(140, collected);
            Assert.AreEqual(140, gm.State.player.dirtyCash);
            Assert.AreEqual(0, site.stockpile);
        }

        // ------------------------------------------------------------------ crew: hiring fields

        [Test]
        public void RecruitBotanist_SeedsLoyalty60_Wage12_AndTraitModifier()
        {
            GameManager gm = NewL2Game();
            Assert.AreEqual(0, gm.Crew.Count);
            Assert.AreEqual(0, gm.CrewWagesDue());

            CoreResult hired = gm.TryRecruitWorker(RosaId);
            Assert.IsTrue(hired.success, hired.error);
            UnderlingAssignment crew = gm.FindAssignment(RosaId);
            Assert.IsNotNull(crew);
            Assert.AreEqual("", crew.cityId);
            Assert.AreEqual(60, crew.loyalty);
            Assert.AreEqual(12, crew.wagePerDay);
            Assert.AreEqual(0, crew.daysUnpaid);
            Assert.AreEqual(1, gm.Crew.Count);
            Assert.AreEqual(60, gm.GetLoyalty(RosaId));
            Assert.AreEqual(12, gm.GetWagePerDay(RosaId));
            Assert.AreEqual(0, gm.GetDaysUnpaid(RosaId));
            Assert.AreEqual(12, gm.CrewWagesDue());
            Assert.IsFalse(gm.TryRecruitWorker(RosaId).success, "already recruited");

            Assert.AreEqual(-1, gm.GetLoyalty("nobody"));
            Assert.AreEqual(0, gm.GetWagePerDay("nobody"));
            Assert.AreEqual(0, gm.GetDaysUnpaid("nobody"));

            UnderlinkData rosa = _catalog.FindUnderlink(RosaId);
            TraitData trait = CrewRules.TraitOf(rosa, _catalog);
            Assert.IsNotNull(trait);
            Assert.AreEqual(GreenThumbId, trait.id);
            Assert.AreEqual(0.95f + 0.15f, CrewRules.ProductionQuality(rosa, _catalog, _cfg), 1e-4f, "bottleQuality + chemistryMod");
            UnderlinkData darlene = _catalog.FindUnderlink(Slice.Darlene);
            Assert.IsNull(CrewRules.TraitOf(darlene, _catalog), "Darlene has no trait");
            Assert.AreEqual(1.0f, CrewRules.ProductionQuality(darlene, _catalog, _cfg), 1e-5f);
        }

        [Test]
        public void RecruitDarlene_SeedsWage15_Loyalty60()
        {
            GameManager gm = NewL2Game();
            Assert.IsTrue(gm.TryRecruitWorker(Slice.Darlene).success);
            UnderlingAssignment darlene = gm.FindAssignment(Slice.Darlene);
            Assert.AreEqual(15, darlene.wagePerDay);
            Assert.AreEqual(60, darlene.loyalty);
            Assert.AreEqual(15, gm.GetWagePerDay(Slice.Darlene));
        }

        // ------------------------------------------------------------------ production: botanist + trait

        [Test]
        public void Botanist_Rollover_ProducesFourHerbUnits_AtQuality110()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewL2Game(QuietConfig());
                HireBotanist(gm);
                Assert.AreEqual(OwnerIds.Player, gm.State.FindBusiness(GrowSiteId, out _).owner);
                rec.BottlesCount = 0;

                AdvanceToNextRollover(gm); // tick 24
                Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford));
                Assert.AreEqual(0, gm.BottleCount, "still in the crate until collected");
                IReadOnlyList<BottleStock> crate = gm.GetCrate(Slice.Ashford);
                Assert.AreEqual(1, crate.Count);
                Assert.AreEqual(HerbId, crate[0].productId);
                Assert.AreEqual(110, crate[0].qualityPercent, "0.95 + 0.15 chemistryMod = 1.10 -> 110%");
                Assert.AreEqual(4, crate[0].count);
                Assert.AreEqual(0, crate[0].ingredientIds.Count);
                Assert.AreEqual(1, rec.BottlesCount);
                Assert.AreEqual(4, rec.LastCrateBottles);
                // Wage paid from clean cash on the same rollover, loyalty +1.
                Assert.AreEqual(38, gm.State.player.cleanCash, "50 - 12 wage");
                Assert.AreEqual(61, gm.GetLoyalty(RosaId));
                Assert.AreEqual(0, gm.GetDaysUnpaid(RosaId));

                AdvanceToNextRollover(gm); // tick 48
                Assert.AreEqual(8, gm.CrateBottleCount(Slice.Ashford));
                Assert.AreEqual(1, crate.Count, "one merged stack");
                Assert.AreEqual(0, gm.CrateBottleCount(Slice.CityB));

                AdvanceToNextRollover(gm); // tick 72
                Assert.AreEqual(12, gm.CrateBottleCount(Slice.Ashford), "cap = stockpileCapDays 3 x 4/day");
                AdvanceToNextRollover(gm); // tick 96
                Assert.AreEqual(12, gm.CrateBottleCount(Slice.Ashford), "crate cap holds");
            }
        }

        [Test]
        public void Production_Gate_IsTheProducersSiteKind_NotTheSpur()
        {
            GameManager gm = NewL2Game(QuietConfig());
            // Assign Rosa while the player only owns the Spur (laundering front, not a grow op).
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            Assert.IsTrue(gm.TryRecruitWorker(RosaId).success);
            Assert.IsTrue(gm.TryAssignUnderling(RosaId, Slice.Ashford).success);
            AdvanceToNextRollover(gm);
            Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford), "no grow-op site in Ashford -> no production, even with the Spur");

            // Buy the grow op -> the next rollover produces.
            gm.AddDirtyCash(220);
            Assert.IsTrue(gm.TryBuyBusiness(GrowSiteId).success);
            AdvanceToNextRollover(gm);
            Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford));
            Assert.AreEqual(HerbId, gm.GetCrate(Slice.Ashford)[0].productId);

            // Assigned to a city where the player owns no grow site -> nothing there.
            gm.AddDirtyCash(300);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.StoreCityB, 0).success);
            Assert.IsTrue(gm.TryAssignUnderling(RosaId, Slice.CityB).success);
            AdvanceToNextRollover(gm);
            Assert.AreEqual(0, gm.CrateBottleCount(Slice.CityB), "no grow-op site in City B");
            Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford), "no longer assigned to Ashford: no new units there");
        }

        [Test]
        public void Production_FirstCrewKeepsTheLaunderingFrontRule_AndProducesBourbonAt1_0()
        {
            GameManager gm = NewL2Game(QuietConfig());
            gm.AddDirtyCash(300);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford).success);
            Assert.IsTrue(gm.TryRecruitWorker(Slice.Darlene).success);
            Assert.IsTrue(gm.TryAssignUnderling(Slice.Darlene, Slice.Ashford).success);
            AdvanceToNextRollover(gm);
            Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford));
            BottleStock stack = gm.GetCrate(Slice.Ashford)[0];
            Assert.AreEqual(Slice.ProductBourbon, stack.productId, "Darlene keeps producing the base bottle product");
            Assert.AreEqual(100, stack.qualityPercent, "no trait -> standard quality 1.0 -> 100%");
            Assert.AreEqual(35, gm.State.player.cleanCash, "50 - 15 Darlene wage");

            // No Spur in the assigned city (only the grow op): Darlene produces nothing there.
            GameManager other = NewL2Game(QuietConfig());
            other.AddDirtyCash(220);
            Assert.IsTrue(other.TryBuyBusiness(GrowSiteId).success);
            Assert.IsTrue(other.TryRecruitWorker(Slice.Darlene).success);
            Assert.IsTrue(other.TryAssignUnderling(Slice.Darlene, Slice.Ashford).success);
            AdvanceToNextRollover(other);
            Assert.AreEqual(0, other.CrateBottleCount(Slice.Ashford), "Darlene's rule needs the laundering front");
        }

        [Test]
        public void Trait_ChemistryMod_ChangesQuality_AndClampsAtShakeHigh()
        {
            // No trait: quality is the raw bottleQuality (0.95 -> 95%).
            WorldCatalog noTrait = L2Catalog();
            noTrait.FindUnderlink(RosaId).traitId = "";
            GameManager gm = NewL2Game(QuietConfig(), noTrait);
            HireBotanist(gm);
            AdvanceToNextRollover(gm);
            Assert.AreEqual(95, gm.GetCrate(Slice.Ashford)[0].qualityPercent);

            // Huge trait bonus: 0.95 + 0.30 = 1.25 -> clamped to shakeQualityHigh 1.2 -> 120%.
            WorldCatalog bigTrait = L2Catalog();
            bigTrait.FindTrait(GreenThumbId).chemistryMod = 0.30f;
            GameManager clamped = NewL2Game(QuietConfig(), bigTrait);
            HireBotanist(clamped);
            AdvanceToNextRollover(clamped);
            Assert.AreEqual(120, clamped.GetCrate(Slice.Ashford)[0].qualityPercent);

            // Small bonus: 0.95 + 0.05 = 1.00 -> 100%.
            WorldCatalog smallTrait = L2Catalog();
            smallTrait.FindTrait(GreenThumbId).chemistryMod = 0.05f;
            GameManager exact = NewL2Game(QuietConfig(), smallTrait);
            HireBotanist(exact);
            AdvanceToNextRollover(exact);
            Assert.AreEqual(100, exact.GetCrate(Slice.Ashford)[0].qualityPercent);
        }

        [Test]
        public void Trait_LoyaltyDeltaPerDay_AddsToThePaidGain()
        {
            WorldCatalog catalog = L2Catalog();
            catalog.FindTrait(GreenThumbId).loyaltyDeltaPerDay = 2;
            GameManager gm = NewL2Game(QuietConfig(), catalog);
            HireBotanist(gm);
            AdvanceToNextRollover(gm); // paid: +1 paid gain + 2 trait = 63
            Assert.AreEqual(63, gm.GetLoyalty(RosaId));
            AdvanceToNextRollover(gm); // paid again: 66
            Assert.AreEqual(66, gm.GetLoyalty(RosaId));
        }

        // ------------------------------------------------------------------ harvest: collect + sell

        [Test]
        public void Harvest_CollectCrate_ThenSellUnits_AtBaseValueTimesQualityTimesPhase()
        {
            GameManager gm = NewL2Game(QuietConfig());
            HireBotanist(gm);
            AdvanceToNextRollover(gm); // tick 24 = Day 2 00:00 -> night (phase 1.5)
            Assert.AreEqual(0L, gm.State.tickIndex % 24L);

            Assert.AreEqual(4, gm.CollectCrate(Slice.Ashford), "harvest into the carried inventory");
            Assert.AreEqual(4, gm.BottleCount);
            Assert.AreEqual(4, gm.BottleCountOf(HerbId, 1.10f));
            Assert.AreEqual(4, gm.BottleCountOf(HerbId, 1.10f, new string[0]));
            Assert.AreEqual(0, gm.BottleCountOf(HerbId, 1.0f), "quality is part of the stack identity");
            Assert.AreEqual(0, gm.BottleCountOf(Slice.ProductBourbon, 1.10f), "other products are untouched");

            BottleStock unit;
            Assert.IsTrue(gm.TryTakeBottle(out unit).success);
            Assert.AreEqual(HerbId, unit.productId);
            Assert.AreEqual(110, unit.qualityPercent);
            Assert.AreEqual(0, unit.ingredientIds.Count);
            Assert.AreEqual(3, gm.BottleCount);

            SaleResult nightSale = gm.Sell(unit.ToMixedBatch());
            Assert.IsTrue(nightSale.success, nightSale.error);
            Assert.AreEqual(40, nightSale.price, "night: 24 * 1.10 * 1.5 = 39.6 -> 40");
            Assert.AreEqual(1.10f, nightSale.quality, 1e-5f);
            Assert.AreEqual(40, gm.State.player.dirtyCash);
            Assert.IsTrue(nightSale.firstSaleOfRecipe, "first unit of the harvest product is a new recipe");
            Assert.AreEqual(6, nightSale.xpAwarded, "1 sale + 5 first recipe");

            // Tick 31 = Day 2 07:00 -> day (phase 1.0).
            gm.AdvanceTicks(7);
            Assert.AreEqual(31L, gm.State.tickIndex);
            Assert.IsTrue(gm.TryTakeBottle(out unit).success);
            SaleResult daySale = gm.Sell(unit.ToMixedBatch());
            Assert.IsTrue(daySale.success, daySale.error);
            Assert.AreEqual(26, daySale.price, "day: 24 * 1.10 = 26.4 -> 26");
            Assert.IsFalse(daySale.firstSaleOfRecipe, "same product, same recipe key (herb with no ingredients)");
            Assert.AreEqual(1, daySale.xpAwarded);
            Assert.AreEqual(66, gm.State.player.dirtyCash);
            Assert.AreEqual(27, gm.State.player.xp, "20 grow-op takeover + 6 first herb sale + 1 second sale");
        }

        [Test]
        public void AddProductUnits_IsProductGeneric_ValidatesAndMergesLikeAddBottle()
        {
            GameManager gm = NewL2Game();
            Assert.IsTrue(gm.AddProductUnits(HerbId, 1.10f, null, 4).success);
            Assert.AreEqual(4, gm.BottleCount);
            Assert.AreEqual(4, gm.BottleCountOf(HerbId, 1.10f));
            Assert.IsTrue(gm.AddProductUnits(HerbId, 0.95f, null, 2).success);
            Assert.AreEqual(6, gm.BottleCount);
            Assert.AreEqual(2, gm.Bottles.Count, "different quality = separate stack");
            Assert.AreEqual(2, gm.BottleCountOf(HerbId, 0.95f));
            Assert.IsTrue(gm.AddProductUnits(HerbId, 1.0f, new[] { BloomTonicId }, 1).success);
            Assert.AreEqual(1, gm.BottleCountOf(HerbId, 1.0f, new[] { BloomTonicId }));
            Assert.AreEqual(7, gm.BottleCount);
            Assert.IsTrue(gm.AddProductUnits(HerbId, 1.10f, null, 2).success);
            Assert.AreEqual(6, gm.BottleCountOf(HerbId, 1.10f), "merged into the existing 110% stack");
            Assert.AreEqual(3, gm.Bottles.Count);

            // A valid shake-quality product still works through the same API.
            Assert.IsTrue(gm.AddProductUnits(Slice.ProductBourbon, 1.0f, new[] { "hot_sauce" }, 1).success);
            Assert.AreEqual(1, gm.BottleCountOf(Slice.ProductBourbon, 1.0f, new[] { "hot_sauce" }));

            string before = StateSnapshot.Dump(gm.State);
            Assert.AreEqual("bottle count must be >= 1", gm.AddProductUnits(HerbId, 1.10f, null, 0).error);
            Assert.AreEqual("bottle count must be >= 1", gm.AddProductUnits(HerbId, 1.10f, null, -3).error);
            Assert.IsTrue(gm.AddProductUnits("nope", 1.0f, null, 1).error.Contains("unknown product"));
            Assert.IsTrue(gm.AddProductUnits(HerbId, 0f, null, 1).error.Contains("outside the allowed range"));
            Assert.IsTrue(gm.AddProductUnits(HerbId, 1.3f, null, 1).error.Contains("outside the allowed range"));
            Assert.IsTrue(gm.AddProductUnits(HerbId, float.NaN, null, 1).error.Contains("outside the allowed range"));
            Assert.IsTrue(gm.AddProductUnits(HerbId, 1.0f, new[] { BloomTonicId, "chili_honey", SeedCloneId }, 1).error.Contains("too many ingredients: 3 > 2"));
            Assert.IsTrue(gm.AddProductUnits(HerbId, 1.0f, new[] { "unobtainium" }, 1).error.Contains("unknown ingredient"));
            Assert.IsTrue(gm.AddProductUnits(Slice.ProductBourbon, 0.9f, null, 1).error.Contains("shake quality"));
            Assert.AreEqual(before, StateSnapshot.Dump(gm.State), "every failed AddProductUnits is atomic");

            CoreResult full = gm.TryAddProductUnits(HerbId, 1.10f, null, 3, 12); // 10 carried + 3 > explicit cap 12
            Assert.IsFalse(full.success);
            Assert.IsTrue(full.error.Contains("bottle capacity reached (12)"), full.error);
            Assert.AreEqual(10, gm.BottleCount);
            Assert.IsTrue(gm.TryAddProductUnits(HerbId, 1.10f, null, 2, 12).success, "exactly fills the cap");
            Assert.AreEqual(12, gm.BottleCount);
        }

        [Test]
        public void AddBottle_InventoryApi_IsHarvestQualityAware()
        {
            GameManager gm = NewL2Game();
            Assert.IsTrue(gm.AddBottle(HerbId, 1.10f).success, "plain AddBottle accepts a harvest quality for a harvest product");
            Assert.AreEqual(1, gm.BottleCountOf(HerbId, 1.10f));
            Assert.IsTrue(gm.TryAddBottle(new BottleStock(HerbId, 110, 2), 12).success);
            Assert.AreEqual(3, gm.BottleCountOf(HerbId, 1.10f));

            CoreResult tooHigh = gm.TryAddBottle(new BottleStock(HerbId, 121, 1), 12);
            Assert.IsFalse(tooHigh.success);
            Assert.IsTrue(tooHigh.error.Contains("outside the allowed range (1..120)"), tooHigh.error);
            Assert.IsFalse(gm.TryAddBottle(new BottleStock(HerbId, 0, 1), 12).success);
            CoreResult bourbonHarvest = gm.TryAddBottle(new BottleStock(Slice.ProductBourbon, 110, 1), 12);
            Assert.IsFalse(bourbonHarvest.success, "shake products still reject non-shake percents");
            Assert.IsTrue(bourbonHarvest.error.Contains("not one of the allowed values"), bourbonHarvest.error);

            Assert.IsTrue(gm.AddBottle(new MixedBatch(HerbId, null, 0.95f)).success, "harvest batch at another quality");
            Assert.AreEqual(1, gm.BottleCountOf(HerbId, 0.95f));
            Assert.IsFalse(gm.AddBottle(new MixedBatch(HerbId, null, 1.30f)).success);
            Assert.IsFalse(gm.AddBottle(new MixedBatch(Slice.ProductBourbon, null, 1.10f)).success);
            Assert.AreEqual(0, gm.BottleCountOf(HerbId, 1.30f));
            Assert.AreEqual(0, gm.BottleCountOf(Slice.ProductBourbon, 0.9f)); // existing invalid-quality behaviour kept

            BottleStock taken;
            Assert.IsTrue(gm.TryTakeBottle(out taken).success);
            Assert.AreEqual(HerbId, taken.productId);
            Assert.AreEqual(110, taken.qualityPercent);
            MixResult priced = MixCalculator.EvaluateAtTick(taken.ToMixedBatch(), gm.Config, gm.Catalog, gm.State.tickIndex);
            Assert.IsTrue(priced.valid, priced.error);
            Assert.AreEqual(26, priced.price, "tick 7 is day: 24 * 1.10");
        }

        // ------------------------------------------------------------------ crew: wages & loyalty

        [Test]
        public void Wages_PaidAtRollover_CleanCashDeducted_LoyaltyUp()
        {
            GameManager gm = NewL2Game(QuietConfig());
            Assert.IsTrue(gm.TryRecruitWorker(Slice.Darlene).success); // wage 15
            Assert.IsTrue(gm.TryRecruitWorker(RosaId).success);        // wage 12
            Assert.AreEqual(27, gm.CrewWagesDue());
            Assert.AreEqual(50, gm.State.player.cleanCash);

            AdvanceToNextRollover(gm);
            Assert.AreEqual(23, gm.State.player.cleanCash, "50 - (15 + 12)");
            Assert.AreEqual(61, gm.GetLoyalty(Slice.Darlene));
            Assert.AreEqual(61, gm.GetLoyalty(RosaId));
            Assert.AreEqual(0, gm.GetDaysUnpaid(Slice.Darlene));
            Assert.AreEqual(0, gm.GetDaysUnpaid(RosaId));

            // Next day the clean cash (23) cannot cover 27: nobody is paid, both lose 8 loyalty.
            AdvanceToNextRollover(gm);
            Assert.AreEqual(23, gm.State.player.cleanCash, "all-or-nothing: no partial wages taken");
            Assert.AreEqual(53, gm.GetLoyalty(Slice.Darlene));
            Assert.AreEqual(53, gm.GetLoyalty(RosaId));
            Assert.AreEqual(1, gm.GetDaysUnpaid(Slice.Darlene));
            Assert.AreEqual(1, gm.GetDaysUnpaid(RosaId));
        }

        [Test]
        public void Wages_Unpaid_LoyaltyDrops8_NoPartialPayment()
        {
            GameManager gm = NewL2Game(QuietConfig());
            Assert.IsTrue(gm.TryRecruitWorker(RosaId).success);
            gm.AddCleanCash(-39); // clean 11 < due 12
            Assert.AreEqual(11, gm.State.player.cleanCash);

            AdvanceToNextRollover(gm);
            Assert.AreEqual(11, gm.State.player.cleanCash, "short by $1 -> unpaid, nothing deducted");
            Assert.AreEqual(52, gm.GetLoyalty(RosaId), "60 - 8");
            Assert.AreEqual(1, gm.GetDaysUnpaid(RosaId));

            AdvanceToNextRollover(gm);
            Assert.AreEqual(44, gm.GetLoyalty(RosaId));
            Assert.AreEqual(2, gm.GetDaysUnpaid(RosaId));

            // A paid day resets daysUnpaid and raises loyalty by 1.
            gm.AddCleanCash(100);
            AdvanceToNextRollover(gm);
            Assert.AreEqual(45, gm.GetLoyalty(RosaId));
            Assert.AreEqual(0, gm.GetDaysUnpaid(RosaId));
            Assert.AreEqual(99, gm.State.player.cleanCash, "111 - 12");
        }

        [Test]
        public void Wages_DefaultWageFallback_WhenDataHasNoWage()
        {
            WorldCatalog catalog = L2Catalog();
            catalog.FindUnderlink(RosaId).wagePerDay = 0;
            BalanceConfig cfg = QuietConfig();
            cfg.crewDefaultWagePerDay = 10;
            GameManager gm = NewL2Game(cfg, catalog);
            Assert.IsTrue(gm.TryRecruitWorker(RosaId).success);
            Assert.AreEqual(10, gm.FindAssignment(RosaId).wagePerDay, "fallback wired into the hire");
            Assert.AreEqual(10, gm.CrewWagesDue());
            AdvanceToNextRollover(gm);
            Assert.AreEqual(40, gm.State.player.cleanCash);

            // No data wage and no fallback: a wage-free helper (the slice fixture default).
            WorldCatalog free = L2Catalog();
            free.FindUnderlink(RosaId).wagePerDay = 0;
            GameManager gmFree = NewL2Game(QuietConfig(), free);
            Assert.IsTrue(gmFree.TryRecruitWorker(RosaId).success);
            Assert.AreEqual(0, gmFree.FindAssignment(RosaId).wagePerDay);
            Assert.AreEqual(0, gmFree.CrewWagesDue());
            AdvanceToNextRollover(gmFree);
            Assert.AreEqual(50, gmFree.State.player.cleanCash, "no wage -> no deduction");
            Assert.AreEqual(61, gmFree.GetLoyalty(RosaId), "a paid (zero) day still counts as paid");
        }

        [Test]
        public void OutputUnits_HalvesBelowLoyalty30_Floored()
        {
            BalanceConfig cfg = Slice.NewConfig();
            UnderlingAssignment a = new UnderlingAssignment(RosaId, Slice.Ashford);
            a.loyalty = 30;
            Assert.AreEqual(4, CrewRules.OutputUnits(a, 4, cfg), "loyalty 30 is not below the threshold (30)");
            a.loyalty = 29;
            Assert.AreEqual(2, CrewRules.OutputUnits(a, 4, cfg), "floor(4 * 50 / 100) = 2");
            a.loyalty = 10;
            Assert.AreEqual(2, CrewRules.OutputUnits(a, 4, cfg));
            a.loyalty = 0;
            Assert.AreEqual(2, CrewRules.OutputUnits(a, 4, cfg), "still employed at 0 until the second check-in");
            Assert.AreEqual(2, CrewRules.OutputUnits(a, 5, cfg), "floor(5 * 50 / 100) = 2");
            BalanceConfig quarter = cfg.Clone();
            quarter.crewLowLoyaltyOutputPercent = 25;
            Assert.AreEqual(1, CrewRules.OutputUnits(a, 4, quarter), "floor(4 * 25 / 100) = 1");
            Assert.AreEqual(0, CrewRules.OutputUnits(a, 0, cfg));
            Assert.AreEqual(4, CrewRules.OutputUnits(null, 4, cfg), "no assignment -> full rate");
        }

        [Test]
        public void LowLoyalty_HalvesTheRolloverOutput()
        {
            GameManager gm = NewL2Game(QuietConfig());
            HireBotanist(gm);
            gm.FindAssignment(RosaId).loyalty = 20;
            AdvanceToNextRollover(gm); // paid: 20 + 1 = 21 (< 30) -> floor(4 * 0.5) = 2 units
            Assert.AreEqual(21, gm.GetLoyalty(RosaId));
            Assert.AreEqual(2, gm.CrateBottleCount(Slice.Ashford), "low loyalty halves the daily output");

            AdvanceToNextRollover(gm); // 22 -> 2 more
            Assert.AreEqual(4, gm.CrateBottleCount(Slice.Ashford));

            // Just below the threshold after pay: 29 -> 30 -> full output again.
            GameManager gm2 = NewL2Game(QuietConfig());
            HireBotanist(gm2);
            gm2.FindAssignment(RosaId).loyalty = 29;
            AdvanceToNextRollover(gm2);
            Assert.AreEqual(30, gm2.GetLoyalty(RosaId));
            Assert.AreEqual(4, gm2.CrateBottleCount(Slice.Ashford), "loyalty 30 is at the threshold: full output");
        }

        [Test]
        public void Quits_AfterTwoConsecutiveDaysAtZeroLoyalty_ThenCanBeReRecruited()
        {
            BalanceConfig cfg = QuietConfig();
            GameManager gm = NewL2Game(cfg);
            HireBotanist(gm);
            AdvanceToNextRollover(gm); // paid: clean 38, loyalty 61
            Assert.AreEqual(38, gm.State.player.cleanCash);
            Assert.AreEqual(61, gm.GetLoyalty(RosaId));

            gm.AddCleanCash(-38); // clean 0: every further wage bill is unpaid
            Assert.AreEqual(0, gm.State.player.cleanCash);

            int[] expectedLoyalty = { 53, 45, 37, 29, 21, 13, 5, 0 };
            for (int i = 0; i < expectedLoyalty.Length; i++)
            {
                gm.AdvanceTicks(24);
                Assert.AreEqual(0L, gm.State.tickIndex % 24L);
                Assert.AreEqual(expectedLoyalty[i], gm.GetLoyalty(RosaId), "unpaid day " + (i + 1));
                Assert.IsNotNull(gm.FindAssignment(RosaId), "still hired after unpaid day " + (i + 1) + " (loyalty " + expectedLoyalty[i] + ")");
                Assert.AreEqual(i + 1, gm.GetDaysUnpaid(RosaId));
            }
            Assert.AreEqual(0, gm.GetLoyalty(RosaId), "first day at zero loyalty: still hired");

            // Empty the crate so the quit-day production (or lack of it) is observable.
            int collected = gm.CollectCrate(Slice.Ashford);
            Assert.AreEqual(12, collected, "the capped crate holds 12 units");
            Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford));

            gm.AdvanceTicks(24); // second consecutive day at zero loyalty -> quits
            Assert.IsNull(gm.FindAssignment(RosaId), "a crew member at <= 0 loyalty for two consecutive days quits");
            Assert.AreEqual(-1, gm.GetLoyalty(RosaId), "not hired -> GetLoyalty returns -1");
            Assert.AreEqual(0, gm.Crew.Count, "the entry is removed (un-recruited as well as un-assigned)");
            Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford), "quitters produce nothing on the day they quit");

            WorldEvent quitEvent = null;
            for (int i = 0; i < gm.State.log.Count; i++)
            {
                if (gm.State.log[i] != null && gm.State.log[i].type == WorldEventTypes.WorkerQuit) quitEvent = gm.State.log[i];
            }
            Assert.IsNotNull(quitEvent, "a worker_quit WorldEvent is logged");
            Assert.AreEqual(RosaId, quitEvent.actorId);
            Assert.AreEqual(RosaId, quitEvent.targetId);

            // Removed from underlings -> can be recruited again from scratch.
            CoreResult again = gm.TryRecruitWorker(RosaId);
            Assert.IsTrue(again.success, "re-recruiting after a quit works: " + again.error);
            UnderlingAssignment fresh = gm.FindAssignment(RosaId);
            Assert.AreEqual(60, fresh.loyalty, "re-recruited at the start loyalty");
            Assert.AreEqual(12, fresh.wagePerDay);
            Assert.AreEqual(0, fresh.daysUnpaid);
            Assert.AreEqual("", fresh.cityId);
        }

        [Test]
        public void PaidDayAtZeroLoyalty_BreaksTheQuitStreak()
        {
            BalanceConfig cfg = QuietConfig();
            GameManager gm = NewL2Game(cfg);
            HireBotanist(gm);
            gm.FindAssignment(RosaId).loyalty = 8;
            gm.AddCleanCash(-50); // clean 0 -> unpaid
            AdvanceToNextRollover(gm); // 8 - 8 = 0, daysUnpaid 1: first day at zero -> stays
            Assert.AreEqual(0, gm.GetLoyalty(RosaId));
            Assert.IsNotNull(gm.FindAssignment(RosaId));

            gm.AddCleanCash(50); // now the wage can be paid
            AdvanceToNextRollover(gm); // 0 + 1 = 1 > 0 -> streak broken
            Assert.AreEqual(1, gm.GetLoyalty(RosaId));
            Assert.AreEqual(0, gm.GetDaysUnpaid(RosaId));
            Assert.IsNotNull(gm.FindAssignment(RosaId), "a paid day saves the crew member");

            AdvanceToNextRollover(gm);
            Assert.AreEqual(2, gm.GetLoyalty(RosaId));
            Assert.IsNotNull(gm.FindAssignment(RosaId));
        }

        [Test]
        public void CrewRollover_NonRolloverTick_IsNoOp_AndReportFields()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.underlings.Add(new UnderlingAssignment(RosaId, Slice.Ashford)); // loyalty 60, wage 0 -> resolved from data (12)
            CrewRolloverReport early = CrewRules.ProcessDailyRollover(state, _cfg, _catalog, 25);
            Assert.AreEqual(0, early.wagesDue);
            Assert.AreEqual(0, early.wagesPaid);
            Assert.AreEqual(0, early.quitCount);
            Assert.AreEqual(50, state.player.cleanCash);
            Assert.AreEqual(60, state.player.underlings[0].loyalty);

            CrewRolloverReport report = CrewRules.ProcessDailyRollover(state, _cfg, _catalog, 24);
            Assert.AreEqual(12, report.wagesDue, "wage resolved from UnderlinkData.wagePerDay");
            Assert.AreEqual(12, report.wagesPaid);
            Assert.IsTrue(report.allPaid);
            Assert.AreEqual(0, report.quitCount);
            Assert.IsNotNull(report.quitUnderlingIds);
            Assert.AreEqual(38, state.player.cleanCash);
            Assert.AreEqual(61, state.player.underlings[0].loyalty);
            Assert.AreEqual(0, state.player.underlings[0].wagePerDay, "the rollover leaves the stored wage alone; WageOf resolves the data wage");

            // Pure rule functions agree with the rollover.
            Assert.AreEqual(12, CrewRules.WageOf(state.player.underlings[0], _catalog.FindUnderlink(RosaId), _cfg));
            Assert.AreEqual(12, CrewRules.ResolveStartingWage(_catalog.FindUnderlink(RosaId), _cfg));
            Assert.AreEqual(12, CrewRules.TotalWagesDue(state.player, _catalog, _cfg));
        }

        // ------------------------------------------------------------------ events + reads

        [Test]
        public void CrewEvents_RaisedOnRecruitAssignTickChangeAndQuit()
        {
            GameManager gm = new GameManager(QuietConfig(), L2Catalog());
            using (EventRecorder rec = new EventRecorder())
            {
                gm.NewGame();
                Assert.AreEqual(1, rec.CrewChangedCount, "NewGame raises a bulk crew event");
                Assert.AreEqual("", rec.LastCrewId);

                gm.AddDirtyCash(220);
                Assert.IsTrue(gm.TryBuyBusiness(GrowSiteId).success);
                gm.TryRecruitWorker(RosaId);
                Assert.AreEqual(2, rec.CrewChangedCount);
                Assert.AreEqual(RosaId, rec.LastCrewId);
                Assert.AreEqual(60, rec.LastCrewLoyalty);
                Assert.AreEqual(0, rec.LastCrewDaysUnpaid);

                gm.TryAssignUnderling(RosaId, Slice.Ashford);
                Assert.AreEqual(3, rec.CrewChangedCount);
                Assert.AreEqual(RosaId, rec.LastCrewId);

                AdvanceToNextRollover(gm); // paid: loyalty 61
                Assert.AreEqual(4, rec.CrewChangedCount);
                Assert.AreEqual(RosaId, rec.CrewEventIds[3]);
                Assert.AreEqual(61, rec.LastCrewLoyalty);
                Assert.AreEqual(0, rec.LastCrewDaysUnpaid);

                gm.AddCleanCash(-38);
                gm.AdvanceTicks(24); // unpaid: loyalty 53, daysUnpaid 1
                Assert.AreEqual(5, rec.CrewChangedCount);
                Assert.AreEqual(RosaId, rec.LastCrewId);
                Assert.AreEqual(53, rec.LastCrewLoyalty);
                Assert.AreEqual(1, rec.LastCrewDaysUnpaid);

                // Unassign raises a per-member crew event too.
                Assert.IsTrue(gm.TryAssignUnderling(RosaId, "").success);
                Assert.AreEqual(6, rec.CrewChangedCount);
                Assert.AreEqual(RosaId, rec.LastCrewId);

                // Run out the unpaid days until the crew member quits -> bulk roster event.
                for (int day = 0; day < 8; day++) gm.AdvanceTicks(24);
                Assert.AreEqual(0, gm.Crew.Count, "quit after two consecutive days at zero loyalty");
                Assert.AreEqual("", rec.LastCrewId, "a quit raises the bulk crew event");
                Assert.AreEqual(0, rec.LastCrewLoyalty);
                Assert.AreEqual(0, rec.LastCrewDaysUnpaid);
                int bulkEvents = 0;
                for (int i = 0; i < rec.CrewEventIds.Count; i++)
                {
                    if (rec.CrewEventIds[i] == "") bulkEvents++;
                }
                Assert.AreEqual(2, bulkEvents, "bulk events: NewGame + the quit");
            }
        }

        [Test]
        public void CrewRollover_EmitsWorkerQuitWorldEvent_ThroughGameManagerTick()
        {
            GameManager gm = new GameManager(QuietConfig(), L2Catalog());
            using (EventRecorder rec = new EventRecorder())
            {
                gm.NewGame();
                gm.AddDirtyCash(220);
                gm.TryBuyBusiness(GrowSiteId);
                gm.TryRecruitWorker(RosaId);
                gm.AddCleanCash(-50);
                rec.WorldEventCount = 0;
                int guard = 0;
                while (gm.Crew.Count > 0 && guard++ < 400) gm.AdvanceTicks(24);
                Assert.AreEqual(0, gm.Crew.Count, "the botanist quit within 400 days");
                WorldEvent quit = null;
                for (int i = 0; i < rec.WorldEvents.Count; i++)
                {
                    if (rec.WorldEvents[i] != null && rec.WorldEvents[i].type == WorldEventTypes.WorkerQuit) quit = rec.WorldEvents[i];
                }
                Assert.IsNotNull(quit, "worker_quit reached the event bus");
                Assert.AreEqual(RosaId, quit.actorId);
                Assert.IsTrue(quit.summary.Contains("Rosa"), quit.summary);
            }
        }

        // ------------------------------------------------------------------ validation + determinism

        [Test]
        public void ValidateConfig_FlagsBadCrewTunables()
        {
            Assert.AreEqual(0, CrewRules.ValidateConfig(new BalanceConfig()).Count);
            Assert.AreEqual(1, CrewRules.ValidateConfig(null).Count);

            BalanceConfig cfg = new BalanceConfig();
            cfg.crewStartLoyalty = 200;
            Assert.IsTrue(CrewRules.ValidateConfig(cfg).Count > 0, "start loyalty outside [min, max]");
            cfg = new BalanceConfig();
            cfg.crewLoyaltyMax = cfg.crewLoyaltyMin;
            Assert.IsTrue(CrewRules.ValidateConfig(cfg).Count > 0, "empty loyalty range");
            cfg = new BalanceConfig();
            cfg.crewUnpaidLoyaltyPenalty = 0;
            Assert.IsTrue(CrewRules.ValidateConfig(cfg).Count > 0, "zero unpaid penalty");
            cfg = new BalanceConfig();
            cfg.crewPaidLoyaltyGain = -1;
            Assert.IsTrue(CrewRules.ValidateConfig(cfg).Count > 0, "negative paid gain");
            cfg = new BalanceConfig();
            cfg.crewLowLoyaltyThreshold = 150;
            Assert.IsTrue(CrewRules.ValidateConfig(cfg).Count > 0, "threshold outside loyalty range");
            cfg = new BalanceConfig();
            cfg.crewLowLoyaltyOutputPercent = 150;
            Assert.IsTrue(CrewRules.ValidateConfig(cfg).Count > 0, "output percent > 100");
            cfg = new BalanceConfig();
            cfg.crewQuitLoyalty = -5;
            Assert.IsTrue(CrewRules.ValidateConfig(cfg).Count > 0, "quit loyalty below min");
            cfg = new BalanceConfig();
            cfg.crewDefaultWagePerDay = -1;
            Assert.IsTrue(CrewRules.ValidateConfig(cfg).Count > 0, "negative default wage");
            cfg = new BalanceConfig();
            cfg.crewLoyaltyMin = -1;
            Assert.IsTrue(CrewRules.ValidateConfig(cfg).Count > 0, "negative loyalty min");
        }

        [Test]
        public void Determinism_1000Ticks_BotanicalsAndCrew_Identical()
        {
            string snapshotA;
            int crateA;
            int crewA;
            GameManager a = new GameManager(Slice.NewConfig(), L2Catalog());
            a.NewGame();
            a.AddDirtyCash(220);
            a.TryBuyBusiness(GrowSiteId);
            a.TryRecruitWorker(RosaId);
            a.TryAssignUnderling(RosaId, Slice.Ashford);
            a.AddCleanCash(-50); // wages unpaid from here -> loyalty slides -> quits
            a.AdvanceTicks(1000);
            snapshotA = StateSnapshot.Dump(a.State);
            crateA = a.CrateBottleCount(Slice.Ashford);
            crewA = a.Crew.Count;

            GameManager b = new GameManager(Slice.NewConfig(), L2Catalog());
            b.NewGame();
            b.AddDirtyCash(220);
            b.TryBuyBusiness(GrowSiteId);
            b.TryRecruitWorker(RosaId);
            b.TryAssignUnderling(RosaId, Slice.Ashford);
            b.AddCleanCash(-50);
            b.AdvanceTicks(1000);

            Assert.AreEqual(snapshotA, StateSnapshot.Dump(b.State), "identical worlds after 1000 ticks");
            Assert.AreEqual(1007L, a.State.tickIndex);
            Assert.AreEqual(0, crewA, "the unpaid botanist quit during the run");
            Assert.AreEqual(crateA, b.CrateBottleCount(Slice.Ashford));
            Assert.AreEqual(12, crateA, "early production filled the 12-unit crate cap, then stopped after the quit");
            Assert.AreEqual(HerbId, a.State.FindCity(Slice.Ashford).crate[0].productId);
            Assert.AreEqual(110, a.State.FindCity(Slice.Ashford).crate[0].qualityPercent);
        }
    }
}
