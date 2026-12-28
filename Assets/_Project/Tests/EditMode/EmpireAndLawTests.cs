using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;
using Underlord.Core.Minigames;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Leap 1 (L3 + L4 Core): all 7 money-making schemes live as data (5 new scheme families:
    /// product + front business with a MoneyScheme tag + producer underlink + chemistryMod trait),
    /// the 8-node Heartland Corridor city ladder, EmpireRules (14-step empire milestone ladder),
    /// Law v1 (wanted stars + jail) and Rival rules v1 (fixed-schedule raids).
    /// </summary>
    [TestFixture]
    public class EmpireAndLawTests
    {
        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _catalog = FullCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        // ------------------------------------------------------------------ fixture (L2 + L3/L4 content on top of Slice)

        internal static BusinessData Biz(string id, string display, string kind, int askPrice, MoneyScheme scheme)
        {
            return new BusinessData
            {
                id = id,
                displayName = display,
                kind = kind,
                askPrice = askPrice,
                launderPerDay = 0,
                respectReqCharm = 40,
                intimidateDiscount = 100,
                heatOnIntimidate = 15,
                scheme = scheme
            };
        }

        internal static BusinessSiteData Site(string siteId, string cityId, string kind, int incomePerTick, bool isHQ = false)
        {
            return new BusinessSiteData
            {
                siteId = siteId,
                cityId = cityId,
                kind = kind,
                incomePerTick = incomePerTick,
                integrityMax = 100,
                isHQ = isHQ,
                sceneBindingId = siteId
            };
        }

        private static UnderlinkData Producer(string id, string display, int competence, string tree, string product, int wage, string trait, string siteKind)
        {
            return new UnderlinkData
            {
                id = id,
                displayName = display,
                factionId = "",
                competence = competence,
                dialogueTreeId = tree,
                bottlesPerDay = 4,
                bottleQuality = 0.95f,
                productionProductId = product,
                wagePerDay = wage,
                traitId = trait,
                productionSiteKind = siteKind
            };
        }

        internal static CityData City(string id, string display, int unlock, string[] neighbors, string[] sites, float x, float y, int threat)
        {
            return new CityData
            {
                id = id,
                displayName = display,
                sceneName = "",
                unlockLevel = unlock,
                neighbors = new List<string>(neighbors),
                startingFactionId = Slice.FactionBlues,
                businessSites = new List<string>(sites),
                mapPosition = new Vec2(x, y),
                threat = threat
            };
        }

        /// <summary>The slice fixture extended with the L2 botanicals and the L3/L4 scheme content + 8-city ladder (mirrors the seeder).</summary>
        internal static WorldCatalog FullCatalog()
        {
            WorldCatalog c = Slice.BuildCatalog();

            // scheme tags on the slice's existing business types
            c.FindBusinessById("rusty_spur").scheme = MoneyScheme.Alcohol;
            c.FindBusinessById("diner").scheme = MoneyScheme.None;
            c.FindBusinessById("hq").scheme = MoneyScheme.None;

            // L2 botanicals
            c.effects.Add(new EffectData { id = "flaming", displayName = "Flaming", durationSec = 20f, headScale = 1f, glowEmission = 2f, hopHeight = 0f });
            c.effects.Add(new EffectData { id = "munchies", displayName = "Munchies", durationSec = 18f, headScale = 1f, glowEmission = 0f, hopHeight = 0.18f });
            c.products.Add(new ProductData { id = "herb", displayName = "Heartland Green", baseCost = 8, baseValue = 24, maxIngredients = 2, harvestQuality = true });
            c.ingredients.Add(new IngredientData { id = "seed_clone", displayName = "Clone Cuttings", cost = 6, valueAdd = 0, potency = 0, effectId = "", liquidColor = new ColorRGBA(0.37f, 0.55f, 0.23f, 1f) });
            c.ingredients.Add(new IngredientData { id = "bloom_tonic", displayName = "Bloom Tonic", cost = 7, valueAdd = 5, potency = 70, effectId = "munchies", liquidColor = new ColorRGBA(0.78f, 0.42f, 1f, 1f) });
            IngredientData honey = c.FindIngredient("chili_honey");
            honey.cost = 6;
            honey.valueAdd = 5;
            honey.potency = 55;
            honey.effectId = "flaming";
            c.traits.Add(new TraitData { id = "green_thumb", chemistryMod = 0.15f });
            c.businesses.Add(Biz("grow_op", "Back-Room Grow", "grow_op", 220, MoneyScheme.Bud));
            c.sites.Add(Site("ashford_grow", Slice.Ashford, "grow_op", 14));
            c.underlinks.Add(Producer("rosa", "Rosa", 65, "recruit_rosa", "herb", 12, "green_thumb", "grow_op"));
            c.FindUnderlink(Slice.Darlene).wagePerDay = 15;

            // L3/L4: the five new scheme families
            c.products.Add(new ProductData { id = "chips", displayName = "House Chips", baseCost = 8, baseValue = 32, maxIngredients = 2, harvestQuality = true });
            c.products.Add(new ProductData { id = "packs", displayName = "Sealed Packs", baseCost = 8, baseValue = 28, maxIngredients = 2, harvestQuality = true });
            c.products.Add(new ProductData { id = "envelopes", displayName = "Protection Envelopes", baseCost = 8, baseValue = 34, maxIngredients = 2, harvestQuality = true });
            c.products.Add(new ProductData { id = "pods", displayName = "House Pods", baseCost = 8, baseValue = 26, maxIngredients = 2, harvestQuality = true });
            c.products.Add(new ProductData { id = "tabs", displayName = "VIP Lounge Tabs", baseCost = 8, baseValue = 40, maxIngredients = 2, harvestQuality = true });
            c.traits.Add(new TraitData { id = "cool_hand", chemistryMod = 0.10f });
            c.traits.Add(new TraitData { id = "foil_thumb", chemistryMod = 0.10f });
            c.traits.Add(new TraitData { id = "heavy_hand", chemistryMod = 0.10f });
            c.traits.Add(new TraitData { id = "steady_hands", chemistryMod = 0.10f });
            c.traits.Add(new TraitData { id = "silver_tongue", chemistryMod = 0.10f });
            c.businesses.Add(Biz("card_room", "Back-Room Card Room", "card_room", 420, MoneyScheme.Gambling));
            c.businesses.Add(Biz("pack_shop", "Pack & Card Shop", "pack_shop", 360, MoneyScheme.PackOpening));
            c.businesses.Add(Biz("protection", "Protection Racket", "protection", 380, MoneyScheme.Protection));
            c.businesses.Add(Biz("vape_kiosk", "Vape Kiosk", "vape_kiosk", 300, MoneyScheme.Vape));
            c.businesses.Add(Biz("club", "VIP Lounge", "club", 520, MoneyScheme.Brothel));
            // neutral kinds used by the corridor's abstract sites
            c.businesses.Add(Biz("motel_hq", "Motel HQ", "motel_hq", 0, MoneyScheme.None));
            c.businesses.Add(Biz("bar", "Dive Bar", "bar", 450, MoneyScheme.None));
            c.businesses.Add(Biz("store", "Corner Store", "store", 350, MoneyScheme.None));
            c.businesses.Add(Biz("motel", "Motel", "motel", 350, MoneyScheme.None));
            c.underlinks.Add(Producer("mick", "Mick", 65, "recruit_mick", "chips", 14, "cool_hand", "card_room"));
            c.underlinks.Add(Producer("june", "June", 60, "recruit_june", "packs", 12, "foil_thumb", "pack_shop"));
            c.underlinks.Add(Producer("tobias", "Tobias", 60, "recruit_tobias", "envelopes", 16, "heavy_hand", "protection"));
            c.underlinks.Add(Producer("lena", "Lena", 65, "recruit_lena", "pods", 12, "steady_hands", "vape_kiosk"));
            c.underlinks.Add(Producer("vivian", "Vivian", 70, "recruit_vivian", "tabs", 18, "silver_tongue", "club"));

            // Ashford (6 sites in the fixture) + Red Mesa (6)
            c.sites.Add(Site("ashford_vape_kiosk", Slice.Ashford, "vape_kiosk", 2));
            c.sites.Add(Site("ashford_pack_shop", Slice.Ashford, "pack_shop", 2));
            c.FindCity(Slice.Ashford).businessSites.Add("ashford_grow");
            c.FindCity(Slice.Ashford).businessSites.Add("ashford_vape_kiosk");
            c.FindCity(Slice.Ashford).businessSites.Add("ashford_pack_shop");
            c.sites.Add(Site("redmesa_card_room", Slice.CityB, "card_room", 4));
            c.sites.Add(Site("redmesa_club", Slice.CityB, "club", 5));
            c.sites.Add(Site("redmesa_protection", Slice.CityB, "protection", 4));
            c.sites.Add(Site("redmesa_vape_kiosk", Slice.CityB, "vape_kiosk", 2));
            c.FindCity(Slice.CityB).businessSites.Add("redmesa_card_room");
            c.FindCity(Slice.CityB).businessSites.Add("redmesa_club");
            c.FindCity(Slice.CityB).businessSites.Add("redmesa_protection");
            c.FindCity(Slice.CityB).businessSites.Add("redmesa_vape_kiosk");
            c.FindCity(Slice.CityB).neighbors.Add("millport");
            c.FindCity(Slice.CityB).mapPosition = new Vec2(0.58f, 0.40f);

            // Millport (7 sites) + the five simulated-only corridor cities (3 sites each)
            c.cities.Add(City("millport", "Millport", 3, new[] { Slice.CityB, "st_jude" },
                new[] { "millport_hq", "millport_bar", "millport_store", "millport_motel", "millport_card_room", "millport_pack_shop", "millport_protection" },
                0.74f, 0.60f, 3));
            c.cities.Add(City("st_jude", "St. Jude Parish", 4, new[] { "millport", "timberline" },
                new[] { "st_jude_hq", "st_jude_protection", "st_jude_club" }, 0.86f, 0.78f, 2));
            c.cities.Add(City("timberline", "Timberline", 5, new[] { "st_jude", "cedar_crest" },
                new[] { "timberline_hq", "timberline_pack_shop", "timberline_vape_kiosk" }, 0.62f, 0.88f, 4));
            c.cities.Add(City("cedar_crest", "Cedar Crest", 6, new[] { "timberline", "caldera" },
                new[] { "cedar_crest_hq", "cedar_crest_club", "cedar_crest_card_room" }, 0.40f, 0.84f, 3));
            c.cities.Add(City("caldera", "Caldera City", 7, new[] { "cedar_crest", "new_york" },
                new[] { "caldera_hq", "caldera_protection", "caldera_card_room" }, 0.20f, 0.34f, 4));
            c.cities.Add(City("new_york", "New York", 8, new[] { "caldera" },
                new[] { "new_york_hq", "new_york_club", "new_york_pack_shop" }, 0.92f, 0.22f, 5));
            c.sites.Add(Site("millport_hq", "millport", "motel_hq", 0, true));
            c.sites.Add(Site("millport_bar", "millport", "bar", 20));
            c.sites.Add(Site("millport_store", "millport", "store", 10));
            c.sites.Add(Site("millport_motel", "millport", "motel", 12));
            c.sites.Add(Site("millport_card_room", "millport", "card_room", 4));
            c.sites.Add(Site("millport_pack_shop", "millport", "pack_shop", 2));
            c.sites.Add(Site("millport_protection", "millport", "protection", 4));
            c.sites.Add(Site("st_jude_hq", "st_jude", "motel_hq", 0, true));
            c.sites.Add(Site("st_jude_protection", "st_jude", "protection", 4));
            c.sites.Add(Site("st_jude_club", "st_jude", "club", 5));
            c.sites.Add(Site("timberline_hq", "timberline", "motel_hq", 0, true));
            c.sites.Add(Site("timberline_pack_shop", "timberline", "pack_shop", 2));
            c.sites.Add(Site("timberline_vape_kiosk", "timberline", "vape_kiosk", 2));
            c.sites.Add(Site("cedar_crest_hq", "cedar_crest", "motel_hq", 0, true));
            c.sites.Add(Site("cedar_crest_club", "cedar_crest", "club", 5));
            c.sites.Add(Site("cedar_crest_card_room", "cedar_crest", "card_room", 4));
            c.sites.Add(Site("caldera_hq", "caldera", "motel_hq", 0, true));
            c.sites.Add(Site("caldera_protection", "caldera", "protection", 4));
            c.sites.Add(Site("caldera_card_room", "caldera", "card_room", 4));
            c.sites.Add(Site("new_york_hq", "new_york", "motel_hq", 0, true));
            c.sites.Add(Site("new_york_club", "new_york", "club", 5));
            c.sites.Add(Site("new_york_pack_shop", "new_york", "pack_shop", 2));
            return c;
        }

        /// <summary>Config with rival aggression silenced so multi-day tests are not disturbed by random raids.</summary>
        private static BalanceConfig QuietConfig()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.rivalExpansionBaseChancePerMille = 0;
            return cfg;
        }

        private static GameManager NewGame(BalanceConfig cfg = null, WorldCatalog catalog = null)
        {
            GameManager gm = new GameManager(cfg ?? QuietConfig(), catalog ?? FullCatalog());
            gm.NewGame();
            return gm;
        }

        private static int Step(string id)
        {
            int index = EmpireRules.IndexOf(id);
            Assert.IsTrue(index >= 0, "unknown empire step id '" + id + "'");
            return index;
        }

        private static void AdvanceToRollover(GameManager gm)
        {
            int to = (int)(24L - (gm.State.tickIndex % 24L));
            if (to <= 0) to = 24;
            gm.AdvanceTicks(to);
        }

        // ------------------------------------------------------------------ scheme content

        [Test]
        public void FiveSchemeFamilies_HaveFrontProductProducerAndTrait()
        {
            AssertSchemes(); // fixture sanity
            MoneyScheme[] schemes = { MoneyScheme.Gambling, MoneyScheme.PackOpening, MoneyScheme.Protection, MoneyScheme.Vape, MoneyScheme.Brothel };
            string[] kinds = { "card_room", "pack_shop", "protection", "vape_kiosk", "club" };
            string[] businesses = { "Back-Room Card Room", "Pack & Card Shop", "Protection Racket", "Vape Kiosk", "VIP Lounge" };
            int[] asks = { 420, 360, 380, 300, 520 };
            string[] products = { "chips", "packs", "envelopes", "pods", "tabs" };
            string[] productNames = { "House Chips", "Sealed Packs", "Protection Envelopes", "House Pods", "VIP Lounge Tabs" };
            int[] baseValues = { 32, 28, 34, 26, 40 };
            string[] producers = { "mick", "june", "tobias", "lena", "vivian" };
            string[] producerNames = { "Mick", "June", "Tobias", "Lena", "Vivian" };
            int[] wages = { 14, 12, 16, 12, 18 };
            string[] traits = { "cool_hand", "foil_thumb", "heavy_hand", "steady_hands", "silver_tongue" };

            for (int i = 0; i < schemes.Length; i++)
            {
                BusinessData front = _catalog.FindBusinessByScheme(schemes[i]);
                Assert.IsNotNull(front, "no front business for " + schemes[i]);
                Assert.AreEqual(kinds[i], front.kind, "kind for " + schemes[i]);
                Assert.AreEqual(kinds[i], front.id, "id == kind for " + schemes[i]);
                Assert.AreEqual(businesses[i], front.displayName, "business name for " + schemes[i]);
                Assert.AreEqual(asks[i], front.askPrice, "askPrice for " + schemes[i]);
                Assert.AreEqual(0, front.launderPerDay, "scheme fronts never launder");

                ProductData product = _catalog.FindProduct(products[i]);
                Assert.IsNotNull(product, "product " + products[i]);
                Assert.AreEqual(productNames[i], product.displayName);
                Assert.AreEqual(baseValues[i], product.baseValue, "baseValue " + products[i]);
                Assert.AreEqual(8, product.baseCost, "baseCost " + products[i]);
                Assert.AreEqual(2, product.maxIngredients, "maxIngredients " + products[i]);
                Assert.IsTrue(product.harvestQuality, "scheme products are harvest-quality (unit pipeline)");

                UnderlinkData producer = _catalog.FindUnderlink(producers[i]);
                Assert.IsNotNull(producer, "producer " + producers[i]);
                Assert.AreEqual(producerNames[i], producer.displayName);
                Assert.AreEqual("", producer.factionId);
                Assert.AreEqual(kinds[i], producer.productionSiteKind, "production site kind for " + producers[i]);
                Assert.AreEqual(products[i], producer.productionProductId, "production product for " + producers[i]);
                Assert.AreEqual(4, producer.bottlesPerDay);
                Assert.AreEqual(0.95f, producer.bottleQuality, 1e-5f);
                Assert.AreEqual(wages[i], producer.wagePerDay, "wage for " + producers[i]);
                Assert.AreEqual("recruit_" + producers[i], producer.dialogueTreeId);
                Assert.AreEqual(traits[i], producer.traitId);

                TraitData trait = _catalog.FindTrait(traits[i]);
                Assert.IsNotNull(trait, "trait " + traits[i]);
                Assert.AreEqual(0.10f, trait.chemistryMod, 1e-5f, "chemistryMod for " + traits[i]);
                Assert.AreEqual(0, trait.loyaltyDeltaPerDay);
                Assert.AreEqual(1.05f, CrewRules.ProductionQuality(producer, _catalog, _cfg), 1e-4f, "0.95 + 0.10 for " + producers[i]);
                Assert.AreEqual(producer, EmpireRules.SchemeProducer(_catalog, schemes[i]));
                Assert.AreEqual(products[i], EmpireRules.SchemeProductId(_catalog, schemes[i]));
            }
        }

        private static void AssertSchemes()
        {
            Assert.AreEqual(9, System.Enum.GetValues(typeof(MoneyScheme)).Length, "MoneyScheme.None + 8 real schemes (7 minigame schemes + Contraband)");
        }

        [Test]
        public void SevenSchemes_AreTaggedOnBusinessData_AndNeutralBusinessesStayNone()
        {
            MoneyScheme[] schemes = { MoneyScheme.Alcohol, MoneyScheme.Bud, MoneyScheme.Gambling, MoneyScheme.PackOpening, MoneyScheme.Protection, MoneyScheme.Vape, MoneyScheme.Brothel };
            List<string> kinds = new List<string>();
            for (int i = 0; i < schemes.Length; i++)
            {
                BusinessData front = _catalog.FindBusinessByScheme(schemes[i]);
                Assert.IsNotNull(front, "front for " + schemes[i]);
                Assert.IsFalse(kinds.Contains(front.kind), "duplicate front kind " + front.kind);
                kinds.Add(front.kind);
            }
            Assert.AreEqual(7, kinds.Count);
            Assert.AreEqual("dive_bar", _catalog.FindBusinessByScheme(MoneyScheme.Alcohol).kind);
            Assert.AreEqual("grow_op", _catalog.FindBusinessByScheme(MoneyScheme.Bud).kind);
            Assert.AreEqual(7, EmpireRules.CatalogSchemeCount(_catalog));
            Assert.IsNull(_catalog.FindBusinessByScheme(MoneyScheme.None));
            Assert.AreEqual(MoneyScheme.None, _catalog.FindBusinessByKind("diner").scheme);
            Assert.AreEqual(MoneyScheme.None, _catalog.FindBusinessByKind("motel_hq").scheme);
            Assert.AreEqual(MoneyScheme.Protection, _catalog.FindBusinessByKind("protection").scheme);
        }

        [Test]
        public void SchemeProducts_PriceAtHarvestQualityDayAndNight()
        {
            string[] products = { "chips", "packs", "envelopes", "pods", "tabs", "herb" };
            int[] dayPrices = { 34, 29, 36, 27, 42, 25 };   // round(baseValue * 1.05 * 1.0): 32*1.05=33.6, 28*1.05=29.4, 34*1.05=35.7, 26*1.05=27.3, 40*1.05=42, 24*1.05=25.2
            int[] nightPrices = { 50, 44, 54, 41, 63, 38 }; // * 1.5
            for (int i = 0; i < products.Length; i++)
            {
                MixResult day = MixCalculator.EvaluateAtTick(new MixedBatch(products[i], null, 1.05f), _cfg, _catalog, 12);
                Assert.IsTrue(day.valid, products[i] + " day: " + day.error);
                Assert.AreEqual(dayPrices[i], day.price, products[i] + " day price");
                MixResult night = MixCalculator.EvaluateAtTick(new MixedBatch(products[i], null, 1.05f), _cfg, _catalog, 20);
                Assert.IsTrue(night.valid, products[i] + " night: " + night.error);
                Assert.AreEqual(nightPrices[i], night.price, products[i] + " night price");
            }
        }

        [Test]
        public void AddProductUnits_AcceptsNonSnappedQualities_ForAllHarvestProducts()
        {
            // Rocco's scheme stations call AddProductUnits(productId, 0.75..1.15, empty, N): every
            // scheme product must be harvestQuality or the quality is rejected as a shake quality.
            string[] products = { "herb", "chips", "packs", "envelopes", "pods", "tabs" };
            for (int i = 0; i < products.Length; i++)
            {
                GameManager gm = NewGame();
                CoreResult high = gm.AddProductUnits(products[i], 1.10f, new string[0], 1);
                Assert.IsTrue(high.success, products[i] + " @1.10: " + high.error);
                CoreResult low = gm.AddProductUnits(products[i], 0.75f, new string[0], 1);
                Assert.IsTrue(low.success, products[i] + " @0.75: " + low.error);
                CoreResult mid = gm.AddProductUnits(products[i], 0.95f, null, 1);
                Assert.IsTrue(mid.success, products[i] + " @0.95: " + mid.error);
                CoreResult fmt = gm.AddProductUnits(products[i], 1.15f, null, 2);
                Assert.IsTrue(fmt.success, products[i] + " @1.15 x2: " + fmt.error);
                Assert.AreEqual(5, gm.BottleCount, products[i] + " carried");
                Assert.AreEqual(1, gm.BottleCountOf(products[i], 1.10f), products[i] + " @1.10 counted");
                Assert.AreEqual(1, gm.BottleCountOf(products[i], 0.75f), products[i] + " @0.75 counted");
                Assert.AreEqual(1, gm.BottleCountOf(products[i], 0.95f), products[i] + " @0.95 counted");
                Assert.AreEqual(2, gm.BottleCountOf(products[i], 1.15f), products[i] + " @1.15 counted");
                // The sold unit keeps its quality through the counter path.
                gm.ClearBottles();
                Assert.IsTrue(gm.AddProductUnits(products[i], 1.10f, null, 1).success);
                BottleStock taken;
                Assert.IsTrue(gm.TryTakeBottle(out taken).success);
                Assert.AreEqual(BottleStock.QualityPercentOf(1.10f), taken.qualityPercent, products[i] + " stored percent");
                SaleResult sale = gm.Sell(taken.ToMixedBatch());
                Assert.IsTrue(sale.success, products[i] + " sell: " + sale.error);
                Assert.IsTrue(sale.price > 0, products[i] + " sale price");
                Assert.IsTrue(gm.State.player.discoveredRecipeIds.Contains(products[i] + "|"), products[i] + " recipe discovered");
            }

            // Shake-quality products still reject the same non-snapped quality.
            GameManager bourbon = NewGame();
            CoreResult rejected = bourbon.AddProductUnits(Slice.ProductBourbon, 1.10f, null, 1);
            Assert.IsFalse(rejected.success);
            Assert.IsTrue(rejected.error.Contains("shake quality"), rejected.error);
            CoreResult outOfRange = bourbon.AddProductUnits("chips", 1.3f, null, 1);
            Assert.IsFalse(outOfRange.success);
            Assert.IsTrue(outOfRange.error.Contains("outside the allowed range"), outOfRange.error);
        }

        [Test]
        public void TryBuyBusiness_WorksForEveryNewSchemeSiteId()
        {
            // id, kind, askPrice, city
            string[] sites = { "ashford_vape_kiosk", "ashford_pack_shop", "redmesa_card_room", "redmesa_club", "redmesa_protection", "redmesa_vape_kiosk", "millport_card_room", "millport_pack_shop", "millport_protection" };
            string[] kinds = { "vape_kiosk", "pack_shop", "card_room", "club", "protection", "vape_kiosk", "card_room", "pack_shop", "protection" };
            int[] asks = { 300, 360, 420, 520, 380, 300, 420, 360, 380 };
            string[] cities = { Slice.Ashford, Slice.Ashford, Slice.CityB, Slice.CityB, Slice.CityB, Slice.CityB, "millport", "millport", "millport" };
            for (int i = 0; i < sites.Length; i++)
            {
                GameManager gm = NewGame();
                BusinessSiteData siteData = _catalog.FindSite(sites[i]);
                Assert.IsNotNull(siteData, "site data " + sites[i]);
                Assert.AreEqual(kinds[i], siteData.kind, sites[i] + " kind");
                Assert.AreEqual(cities[i], siteData.cityId, sites[i] + " city");
                Assert.AreEqual(100, siteData.integrityMax, sites[i] + " integrityMax");
                Assert.AreEqual(sites[i], siteData.sceneBindingId, sites[i] + " sceneBindingId == siteId");
                BusinessData def = _catalog.FindBusinessByKind(kinds[i]);
                Assert.AreEqual(asks[i], def.askPrice, sites[i] + " askPrice");

                // $520 (the club) is above the $500 dirty cap until a laundering front is owned.
                if (asks[i] > 500)
                {
                    Assert.IsFalse(gm.TryBuyBusiness(sites[i]).success, "club is unaffordable at the $500 dirty cap");
                    Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success, "own the laundering front to lift the cap");
                }
                gm.AddDirtyCash(asks[i] + 30);
                int dirtyBefore = gm.State.player.dirtyCash;
                CoreResult bought = gm.TryBuyBusiness(sites[i]);
                Assert.IsTrue(bought.success, "TryBuyBusiness(" + sites[i] + "): " + bought.error);
                BusinessState state = gm.State.FindBusiness(sites[i], out _);
                Assert.IsNotNull(state);
                Assert.AreEqual(OwnerIds.Player, state.owner, sites[i] + " owner");
                Assert.AreEqual(asks[i], dirtyBefore - gm.State.player.dirtyCash, sites[i] + " price paid from dirty cash");
                Assert.IsFalse(gm.TryBuyBusiness(sites[i]).success, sites[i] + " already owned");
            }
        }

        [Test]
        public void Producers_ProduceFourUnitsAtQuality105_IntoTheAssignedCityCrate()
        {
            string[] producers = { "mick", "june", "tobias", "lena", "vivian" };
            string[] sites = { "redmesa_card_room", "ashford_pack_shop", "redmesa_protection", "ashford_vape_kiosk", "redmesa_club" };
            string[] cities = { Slice.CityB, Slice.Ashford, Slice.CityB, Slice.Ashford, Slice.CityB };
            string[] products = { "chips", "packs", "envelopes", "pods", "tabs" };
            int[] wages = { 14, 12, 16, 12, 18 };
            for (int i = 0; i < producers.Length; i++)
            {
                GameManager gm = NewGame();
                Assert.IsTrue(gm.TryBuyBusiness(sites[i], 0).success, "own " + sites[i]);
                Assert.IsTrue(gm.TryRecruitWorker(producers[i]).success, "recruit " + producers[i]);
                UnderlingAssignment crew = gm.FindAssignment(producers[i]);
                Assert.AreEqual(60, crew.loyalty);
                Assert.AreEqual(wages[i], crew.wagePerDay);
                Assert.IsTrue(gm.TryAssignUnderling(producers[i], cities[i]).success, "assign " + producers[i]);

                AdvanceToRollover(gm);
                Assert.AreEqual(50 - wages[i], gm.State.player.cleanCash, producers[i] + " wage paid");
                Assert.AreEqual(61, gm.GetLoyalty(producers[i]), producers[i] + " loyalty 61 after the paid day");
                Assert.AreEqual(4, gm.CrateBottleCount(cities[i]), producers[i] + " produced 4 units");
                BottleStock stack = gm.GetCrate(cities[i])[0];
                Assert.AreEqual(products[i], stack.productId, producers[i] + " product");
                Assert.AreEqual(105, stack.qualityPercent, producers[i] + " 0.95 + 0.10 = 105%");
                Assert.AreEqual(4, stack.count);
                Assert.AreEqual(0, stack.ingredientIds.Count);
                Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford == cities[i] ? Slice.CityB : Slice.Ashford), "the other city's crate stays empty");
            }
        }

        [Test]
        public void Producers_GateOnTheirSchemeFrontKind_NotAnotherFront()
        {
            // Owning a pack shop does not let Mick (card_room) produce, even in the same city.
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness("ashford_pack_shop", 0).success);
            Assert.IsTrue(gm.TryRecruitWorker("mick").success);
            Assert.IsTrue(gm.TryAssignUnderling("mick", Slice.Ashford).success);
            AdvanceToRollover(gm);
            Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford), "Mick needs a card_room in the city");
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_card_room", 0).success);
            Assert.IsTrue(gm.TryAssignUnderling("mick", Slice.CityB).success);
            AdvanceToRollover(gm);
            Assert.AreEqual(4, gm.CrateBottleCount(Slice.CityB));
            Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford));
        }

        [Test]
        public void SchemeSites_PayPassiveIncome_PerTickAndPerDay()
        {
            // Daily at Heat 0 = incomePerTick x 24 (EconomySim.IncomeForTick with heat 0).
            string[] sites = { "ashford_vape_kiosk", "ashford_pack_shop", "redmesa_card_room", "redmesa_club", "redmesa_protection", "redmesa_vape_kiosk", "millport_card_room", "millport_pack_shop", "millport_protection" };
            int[] perTick = { 2, 2, 4, 5, 4, 2, 4, 2, 4 };
            int[] perDay = { 48, 48, 96, 120, 96, 48, 96, 48, 96 };
            for (int i = 0; i < sites.Length; i++)
            {
                BusinessSiteData site = _catalog.FindSite(sites[i]);
                Assert.AreEqual(perTick[i], site.incomePerTick, sites[i] + " incomePerTick");
                Assert.AreEqual(perDay[i], EconomySim.IncomeForTick(site.incomePerTick, 0, _cfg) * 24, sites[i] + " daily at Heat 0");
                Assert.IsTrue(perDay[i] >= 40 && perDay[i] <= 120, sites[i] + " daily in the $40-$120 scheme band");
            }
            // Live accrual: a player-owned card room earns 4/tick into its stockpile (heat 0, day).
            GameManager gm = NewGame(QuietConfig(), FullCatalog());
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_card_room", 0).success);
            gm.AdvanceTicks(10); // tick 7 -> 17, all day ticks, Heat 0
            BusinessState state = gm.State.FindBusiness("redmesa_card_room", out _);
            Assert.AreEqual(40, state.stockpile, "4/tick x 10 ticks");
            Assert.AreEqual(40, gm.CollectSite("redmesa_card_room"));
        }

        // ------------------------------------------------------------------ EmpireRules

        [Test]
        public void EmpireRules_Steps_HaveLockedIdsLevelsAndCopy()
        {
            Assert.AreEqual(14, EmpireRules.StepCount);
            Assert.AreEqual(13, EmpireRules.MaxStepIndex);
            Assert.AreEqual(14, EmpireRules.Steps.Count);
            string[] ids = { "open_card_room", "first_chips", "travel_redmesa", "take_redmesa", "millport", "take_millport", "three_fronts", "wanted_2", "st_jude", "timberline", "cedar_crest", "caldera", "seven_schemes", "new_york" };
            int[] levels = { 3, 3, 3, 3, 3, 3, 4, 4, 4, 5, 6, 7, 8, 8 };
            for (int i = 0; i < ids.Length; i++)
            {
                EmpireStepDef step = EmpireRules.Steps[i];
                Assert.IsNotNull(step);
                Assert.AreEqual(ids[i], step.Id, "step " + i + " id");
                Assert.AreEqual(levels[i], step.Level, step.Id + " level");
                Assert.IsTrue(step.Title.Length > 0, step.Id + " title");
                Assert.IsTrue(step.Detail.Length > 0, step.Id + " detail");
                Assert.AreEqual(i, EmpireRules.IndexOf(step.Id), step.Id + " IndexOf");
                Assert.AreSame(step, EmpireRules.StepAt(i));
            }
            Assert.AreEqual(-1, EmpireRules.IndexOf("nope"));
            Assert.AreEqual(-1, EmpireRules.IndexOf(null));
            Assert.IsNull(EmpireRules.StepAt(-1));
            Assert.IsNull(EmpireRules.StepAt(EmpireRules.StepCount));
            Assert.IsTrue(EmpireRules.IsFinalTeaser(EmpireRules.MaxStepIndex));
            Assert.IsFalse(EmpireRules.IsFinalTeaser(0));
            Assert.IsTrue(((ICollection<EmpireStepDef>)EmpireRules.Steps).IsReadOnly);
        }

        [Test]
        public void EmpireRules_NewGame_FirstUnmetIsOpenCardRoom()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            Assert.AreEqual(0, EmpireRules.FirstUnmetIndex(state, _cfg, _catalog));
            for (int i = 0; i < EmpireRules.StepCount; i++)
            {
                Assert.IsFalse(EmpireRules.IsSatisfied(i, state, _cfg, _catalog), "fresh state must not satisfy step " + i);
            }
            Assert.IsFalse(EmpireRules.IsSatisfied(-1, state, _cfg, _catalog));
            Assert.IsFalse(EmpireRules.IsSatisfied(EmpireRules.StepCount, state, _cfg, _catalog));
            Assert.IsFalse(EmpireRules.IsSatisfied(0, null, _cfg, _catalog));
            Assert.IsFalse(EmpireRules.IsSatisfied(0, state, null, _catalog));
            Assert.IsFalse(EmpireRules.IsSatisfied(0, state, _cfg, null));
            Assert.AreEqual(3, EmpireRules.FirstUnmetIndex(null, _cfg, _catalog, 3));
            Assert.AreEqual(0, EmpireRules.FirstUnmetIndex(state, _cfg, _catalog, -5));
            Assert.AreEqual(EmpireRules.StepCount, EmpireRules.FirstUnmetIndex(state, _cfg, _catalog, EmpireRules.StepCount));
        }

        [Test]
        public void EmpireRules_OpenCardRoom_ThenFirstChips()
        {
            GameManager gm = NewGame();
            Assert.AreEqual(Step("open_card_room"), EmpireRules.FirstUnmetIndex(gm.State, gm.Config, gm.Catalog));

            // Any other scheme front does not count as a card room.
            Assert.IsTrue(gm.TryBuyBusiness("ashford_pack_shop", 0).success);
            Assert.IsFalse(EmpireRules.IsSatisfied(Step("open_card_room"), gm.State, gm.Config, gm.Catalog));
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_card_room", 0).success);
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("open_card_room"), gm.State, gm.Config, gm.Catalog));
            Assert.AreEqual(Step("first_chips"), EmpireRules.FirstUnmetIndex(gm.State, gm.Config, gm.Catalog));

            // A sale of another product is not the chips sale.
            Assert.IsTrue(gm.AddProductUnits("herb", 1.05f, null, 1).success);
            BottleStock herb;
            Assert.IsTrue(gm.TryTakeBottle(out herb).success);
            Assert.IsTrue(gm.Sell(herb.ToMixedBatch()).success);
            Assert.IsFalse(EmpireRules.IsSatisfied(Step("first_chips"), gm.State, gm.Config, gm.Catalog), "selling herb does not sell chips");

            // Selling one chips unit (day: 32 * 1.05 = 33.6 -> 34) discovers the chips recipe.
            Assert.IsTrue(gm.AddProductUnits("chips", 1.05f, null, 1).success);
            BottleStock chip;
            Assert.IsTrue(gm.TryTakeBottle(out chip).success);
            Assert.AreEqual("chips", chip.productId);
            SaleResult sale = gm.Sell(chip.ToMixedBatch());
            Assert.IsTrue(sale.success, sale.error);
            Assert.AreEqual(34, sale.price, "chips day: 32 * 1.05 = 33.6 -> 34");
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("first_chips"), gm.State, gm.Config, gm.Catalog));

            // Fallback: $500 dirty cash satisfies first_chips with no chips sale at all.
            GameManager cash = NewGame();
            cash.AddDirtyCash(499);
            Assert.IsFalse(EmpireRules.IsSatisfied(Step("first_chips"), cash.State, cash.Config, cash.Catalog), "$499 dirty is not enough");
            cash.AddDirtyCash(1);
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("first_chips"), cash.State, cash.Config, cash.Catalog), "$500 dirty (dirtyCap) satisfies first_chips");
        }

        [Test]
        public void EmpireRules_TravelAndTake_RedMesa_Then_Millport()
        {
            GameManager gm = NewGame();
            Assert.IsFalse(EmpireRules.IsSatisfied(Step("travel_redmesa"), gm.State, gm.Config, gm.Catalog));

            // Red Mesa unlocks at level 2.
            Assert.IsFalse(gm.Travel(Slice.CityB).success, "Red Mesa is locked at level 1");
            gm.AddXp(_cfg.levelXpThresholds[1]); // 100 -> level 2
            CoreResult travel = gm.Travel(Slice.CityB);
            Assert.IsTrue(travel.success, travel.error);
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("travel_redmesa"), gm.State, gm.Config, gm.Catalog));
            Assert.IsFalse(EmpireRules.IsSatisfied(Step("take_redmesa"), gm.State, gm.Config, gm.Catalog));

            // Red Mesa has 6 sites in this fixture: capture = HQ + >= 60% => 4 owned incl. the HQ.
            Assert.IsTrue(gm.TryBuyBusiness("city_b_hq", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_card_room", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_club", 0).success);
            Assert.AreEqual(Slice.FactionBlues, gm.GetCity(Slice.CityB).ownerFactionId, "HQ + 3 of 6 (50%) is not enough");
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_protection", 0).success); // 4 of 6 = 67%
            Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.CityB).ownerFactionId, "HQ + 4 of 6 captures Red Mesa");
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("take_redmesa"), gm.State, gm.Config, gm.Catalog));

            // Millport unlocks at level 3.
            Assert.IsFalse(gm.Travel("millport").success, "Millport is locked at level 2");
            gm.AddXp(_cfg.levelXpThresholds[2] - _cfg.levelXpThresholds[1]); // to 300 -> level 3
            CoreResult toMillport = gm.Travel("millport");
            Assert.IsTrue(toMillport.success, toMillport.error);
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("millport"), gm.State, gm.Config, gm.Catalog));
            Assert.IsFalse(EmpireRules.IsSatisfied(Step("take_millport"), gm.State, gm.Config, gm.Catalog));

            // Millport has 7 sites: capture = HQ + >= 60% => 5 owned incl. the HQ.
            Assert.IsTrue(gm.TryBuyBusiness("millport_hq", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("millport_bar", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("millport_store", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("millport_motel", 0).success);
            Assert.AreEqual(Slice.FactionBlues, gm.GetCity("millport").ownerFactionId, "HQ + 4 of 7 (57%) is not enough");
            Assert.IsTrue(gm.TryBuyBusiness("millport_card_room", 0).success); // 5 of 7 = 71%
            Assert.AreEqual(OwnerIds.Player, gm.GetCity("millport").ownerFactionId, "HQ + 5 of 7 captures Millport");
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("take_millport"), gm.State, gm.Config, gm.Catalog));
        }

        [Test]
        public void EmpireRules_AbstractCities_AreReachSteps_NewYorkIsATeaser()
        {
            GameManager gm = NewGame();
            // Set up the non-city steps first: 7 scheme fronts, wanted 2 stars, first_chips via dirty cash.
            gm.AddDirtyCash(500); // dirtyCap -> first_chips fallback
            gm.AddHeat(Slice.Ashford, 60); // wanted_2 (2 stars)
            string[] fronts = { "ashford_spur", "ashford_grow", "ashford_pack_shop", "ashford_vape_kiosk", "redmesa_card_room", "redmesa_protection", "redmesa_club" };
            for (int i = 0; i < fronts.Length; i++) Assert.IsTrue(gm.TryBuyBusiness(fronts[i], 0).success, fronts[i]);
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("three_fronts"), gm.State, gm.Config, gm.Catalog));
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("seven_schemes"), gm.State, gm.Config, gm.Catalog));
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("wanted_2"), gm.State, gm.Config, gm.Catalog));

            // Level 8 unlocks the whole corridor (thresholds 100/300/600/1000/1600/2400/3500).
            gm.AddXp(_cfg.levelXpThresholds[7]);

            Assert.IsTrue(gm.Travel(Slice.CityB).success);
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("travel_redmesa"), gm.State, gm.Config, gm.Catalog));
            // Capture Red Mesa: HQ + 4 of 6 (card room, protection, club are owned already).
            Assert.IsTrue(gm.TryBuyBusiness("city_b_hq", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_vape_kiosk", 0).success);
            Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.CityB).ownerFactionId);
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("take_redmesa"), gm.State, gm.Config, gm.Catalog));
            // Capture Millport: HQ + 5 of 7 (card room, pack shop, protection + one more).
            Assert.IsTrue(gm.Travel("millport").success);
            Assert.IsTrue(gm.TryBuyBusiness("millport_hq", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("millport_card_room", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("millport_pack_shop", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("millport_protection", 0).success);
            Assert.AreEqual(Slice.FactionBlues, gm.GetCity("millport").ownerFactionId, "HQ + 4 of 7 (57%) is not enough");
            Assert.IsTrue(gm.TryBuyBusiness("millport_bar", 0).success); // 5 of 7 = 71%
            Assert.AreEqual(OwnerIds.Player, gm.GetCity("millport").ownerFactionId);
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("take_millport"), gm.State, gm.Config, gm.Catalog));
            // The reach steps are positional ("you are there now"), so the stateless FirstUnmetIndex
            // is read from the current step index on — as a consumer tracking progress would.
            Assert.AreEqual(Step("st_jude"), EmpireRules.FirstUnmetIndex(gm.State, gm.Config, gm.Catalog, Step("st_jude")), "resting on st_jude");
            Assert.AreEqual(Step("travel_redmesa"), EmpireRules.FirstUnmetIndex(gm.State, gm.Config, gm.Catalog), "without fromIndex, travel_redmesa is false again after leaving Red Mesa");

            // Walk the simulated-only reach steps in ladder order (new_york is the teaser after them).
            string[] ladder = { "st_jude", "timberline", "cedar_crest", "caldera" };
            for (int i = 0; i < ladder.Length; i++)
            {
                CoreResult hop = gm.Travel(ladder[i]);
                Assert.IsTrue(hop.success, "travel to " + ladder[i] + ": " + hop.error);
                Assert.AreEqual("", gm.Catalog.FindCity(ladder[i]).sceneName, ladder[i] + " is simulated-only (sceneName \"\")");
                Assert.IsTrue(EmpireRules.IsSatisfied(Step(ladder[i]), gm.State, gm.Config, gm.Catalog), ladder[i] + " reach step");
                Assert.AreEqual(Step(i == ladder.Length - 1 ? "new_york" : ladder[i + 1]), EmpireRules.FirstUnmetIndex(gm.State, gm.Config, gm.Catalog, Step(ladder[i])), "resting on the next step after " + ladder[i]);
            }
            CoreResult last = gm.Travel("new_york");
            Assert.IsTrue(last.success, "travel to new_york: " + last.error);
            Assert.AreEqual("", gm.Catalog.FindCity("new_york").sceneName, "new_york is simulated-only (sceneName \"\")");
            // new_york is the final teaser: reachable as a city, never a satisfied step.
            Assert.AreEqual("new_york", gm.State.player.currentCityId);
            Assert.IsFalse(EmpireRules.IsSatisfied(Step("new_york"), gm.State, gm.Config, gm.Catalog), "new_york never auto-completes");
            Assert.AreEqual(Step("new_york"), EmpireRules.FirstUnmetIndex(gm.State, gm.Config, gm.Catalog, Step("new_york")), "the ladder rests on new_york");
            Assert.AreEqual(13, EmpireRules.MaxStepIndex);
            gm.AdvanceTicks(24);
            gm.AddXp(500);
            Assert.IsFalse(EmpireRules.IsSatisfied(Step("new_york"), gm.State, gm.Config, gm.Catalog));
        }

        [Test]
        public void EmpireRules_LadderCity_OrdersByUnlockLevel_AndToleratesShortCatalogs()
        {
            string[] expected = { Slice.Ashford, Slice.CityB, "millport", "st_jude", "timberline", "cedar_crest", "caldera", "new_york" };
            Assert.AreEqual(8, EmpireRules.LadderCityCount(_catalog));
            for (int rank = 0; rank < expected.Length; rank++)
            {
                CityData city = EmpireRules.LadderCity(_catalog, rank);
                Assert.IsNotNull(city, "rank " + rank);
                Assert.AreEqual(expected[rank], city.id, "rank " + rank);
                Assert.AreEqual(rank + 1, city.unlockLevel, "unlockLevel for " + city.id);
                Assert.IsTrue(city.mapPosition.x >= 0f && city.mapPosition.x <= 1f && city.mapPosition.y >= 0f && city.mapPosition.y <= 1f, city.id + " mapPosition normalised");
                Assert.IsTrue(city.threat >= 2, city.id + " threat");
            }
            Assert.IsNull(EmpireRules.LadderCity(_catalog, -1));
            Assert.IsNull(EmpireRules.LadderCity(_catalog, 8));
            Assert.IsNull(EmpireRules.LadderCity(null, 0));

            // The 2-city slice fixture: only rank 1 exists; millport+ steps stay unsatisfied.
            WorldCatalog slice = Slice.BuildCatalog();
            Assert.AreEqual(2, EmpireRules.LadderCityCount(slice));
            Assert.AreEqual(Slice.CityB, EmpireRules.LadderCity(slice, 1).id);
            Assert.IsNull(EmpireRules.LadderCity(slice, 2));
            WorldState state = GameManager.CreateNewState(Slice.NewConfig(), slice);
            Assert.IsFalse(EmpireRules.IsSatisfied(Step("millport"), state, Slice.NewConfig(), slice));
            Assert.IsFalse(EmpireRules.IsSatisfied(Step("take_millport"), state, Slice.NewConfig(), slice));
        }

        [Test]
        public void EmpireRules_ThreeFronts_And_SevenSchemes_CountDistinctSchemes()
        {
            GameManager gm = NewGame();
            Assert.AreEqual(7, EmpireRules.CatalogSchemeCount(gm.Catalog));
            Assert.AreEqual(0, EmpireRules.SchemeFrontCount(gm.State, gm.Catalog));

            // Two fronts in the same scheme count once; neutral businesses count zero.
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);          // Alcohol
            Assert.IsTrue(gm.TryBuyBusiness("millport_card_room", 0).success);    // Gambling
            Assert.IsTrue(gm.TryBuyBusiness("ashford_diner", 0).success);         // neutral
            Assert.AreEqual(2, EmpireRules.SchemeFrontCount(gm.State, gm.Catalog));
            Assert.IsFalse(EmpireRules.IsSatisfied(Step("three_fronts"), gm.State, gm.Config, gm.Catalog));
            Assert.IsTrue(EmpireRules.OwnsSchemeFront(gm.State, gm.Catalog, MoneyScheme.Alcohol));
            Assert.IsTrue(EmpireRules.OwnsSchemeFront(gm.State, gm.Catalog, MoneyScheme.Gambling));
            Assert.IsFalse(EmpireRules.OwnsSchemeFront(gm.State, gm.Catalog, MoneyScheme.Bud));
            Assert.IsFalse(EmpireRules.OwnsSchemeFront(gm.State, gm.Catalog, MoneyScheme.None));

            Assert.IsTrue(gm.TryBuyBusiness("redmesa_club", 0).success);          // Brothel
            Assert.AreEqual(3, EmpireRules.SchemeFrontCount(gm.State, gm.Catalog));
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("three_fronts"), gm.State, gm.Config, gm.Catalog));
            Assert.IsFalse(EmpireRules.IsSatisfied(Step("seven_schemes"), gm.State, gm.Config, gm.Catalog));

            string[] rest = { "ashford_grow", "ashford_pack_shop", "ashford_vape_kiosk", "redmesa_protection" };
            for (int i = 0; i < rest.Length; i++) Assert.IsTrue(gm.TryBuyBusiness(rest[i], 0).success, rest[i]);
            Assert.AreEqual(7, EmpireRules.SchemeFrontCount(gm.State, gm.Catalog));
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("seven_schemes"), gm.State, gm.Config, gm.Catalog));
        }

        [Test]
        public void EmpireRules_Wanted2_FollowsCityHeat()
        {
            GameManager gm = NewGame();
            Assert.IsFalse(EmpireRules.IsSatisfied(Step("wanted_2"), gm.State, gm.Config, gm.Catalog));
            gm.AddHeat(Slice.Ashford, 59);
            Assert.IsFalse(EmpireRules.IsSatisfied(Step("wanted_2"), gm.State, gm.Config, gm.Catalog), "59 Heat is 1 star");
            gm.AddHeat(Slice.Ashford, 1);
            Assert.IsTrue(EmpireRules.IsSatisfied(Step("wanted_2"), gm.State, gm.Config, gm.Catalog), "60 Heat is 2 stars");
        }

        // ------------------------------------------------------------------ Law v1 (wanted + jail)

        [Test]
        public void WantedLevel_Thresholds_0To3Stars()
        {
            Assert.AreEqual(0, LawRules.WantedLevelForHeat(0, _cfg));
            Assert.AreEqual(0, LawRules.WantedLevelForHeat(39, _cfg));
            Assert.AreEqual(1, LawRules.WantedLevelForHeat(40, _cfg));
            Assert.AreEqual(1, LawRules.WantedLevelForHeat(59, _cfg));
            Assert.AreEqual(2, LawRules.WantedLevelForHeat(60, _cfg));
            Assert.AreEqual(2, LawRules.WantedLevelForHeat(79, _cfg));
            Assert.AreEqual(3, LawRules.WantedLevelForHeat(80, _cfg));
            Assert.AreEqual(3, LawRules.WantedLevelForHeat(100, _cfg));

            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.FindCity(Slice.Ashford).heat = 60;
            state.FindCity(Slice.CityB).heat = 80;
            Assert.AreEqual(2, LawRules.WantedLevel(state, Slice.Ashford));
            Assert.AreEqual(3, LawRules.WantedLevel(state, Slice.CityB));
            Assert.AreEqual(0, LawRules.WantedLevel(state, "millport"));
            Assert.AreEqual(0, LawRules.WantedLevel(state, "unknown_city"));
            Assert.AreEqual(0, LawRules.WantedLevel(state, ""));
            Assert.AreEqual(0, LawRules.WantedLevel(null, Slice.Ashford));
        }

        [Test]
        public void Jail_AtRollover_Heat80AndOwnsASite_Books8Ticks_HeatMinus10()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewGame();
                Assert.IsFalse(gm.IsJailed);
                Assert.AreEqual(0L, gm.JailUntilTick);
                Assert.IsTrue(gm.TryBuyBusiness("ashford_grow", 0).success);
                gm.AddXp(_cfg.levelXpThresholds[1]); // level 2 so travel to Red Mesa is otherwise allowed

                // Tick 23 = Day 1 23:00: set Heat 80 at the end of the tick so the night cop-stop has not fired yet.
                gm.AdvanceTicks(16); // 7 -> 23
                Assert.AreEqual(23L, gm.State.tickIndex);
                gm.AddHeat(Slice.Ashford, 80);
                rec.WorldEventCount = 0;
                gm.AdvanceTick(); // tick 24 = Day 2 00:00 rollover

                Assert.AreEqual(24L, gm.State.tickIndex);
                Assert.IsTrue(gm.IsJailed, "Heat 80 in a city with a player-owned site jails at the rollover");
                Assert.AreEqual(24L + _cfg.jailTicks, gm.JailUntilTick, "jailUntilTick = tick + 8");
                Assert.AreEqual(80 - 10 - 3, gm.GetCity(Slice.Ashford).heat, "jail Heat -10 then the daily decay -3");
                Assert.AreEqual(8L, LawRules.JailTicksRemaining(gm.State), "8 ticks left at tick 24 (jailUntilTick 32)");
                bool jailedEvent = false;
                for (int i = 0; i < rec.WorldEvents.Count; i++)
                {
                    if (rec.WorldEvents[i] != null && rec.WorldEvents[i].type == WorldEventTypes.Jailed)
                    {
                        jailedEvent = true;
                        Assert.AreEqual(Slice.Ashford, rec.WorldEvents[i].cityId);
                        Assert.AreEqual(24L, rec.WorldEvents[i].tick);
                        Assert.IsTrue(rec.WorldEvents[i].summary.Contains("Jailed"), rec.WorldEvents[i].summary);
                    }
                }
                Assert.IsTrue(jailedEvent, "a jailed WorldEvent is logged");
                Assert.IsTrue(gm.State.log.Exists(e => e != null && e.type == WorldEventTypes.Jailed));

                // While jailed: travelling is blocked, selling still works.
                CoreResult blocked = gm.Travel(Slice.CityB);
                Assert.IsFalse(blocked.success, "Travel must be blocked while jailed");
                Assert.IsTrue(blocked.error.Contains("jailed"), blocked.error);
                Assert.IsTrue(gm.AddProductUnits("herb", 1.05f, null, 1).success);
                BottleStock unit;
                Assert.IsTrue(gm.TryTakeBottle(out unit).success);
                SaleResult sale = gm.Sell(unit.ToMixedBatch());
                Assert.IsTrue(sale.success, "Sell stays available while jailed: " + sale.error);

                // Release at tick 32 (24 + 8).
                gm.AdvanceTicks(7); // tick 31
                Assert.IsTrue(gm.IsJailed, "still jailed at tick 31");
                gm.AdvanceTick(); // tick 32
                Assert.AreEqual(32L, gm.State.tickIndex);
                Assert.IsFalse(gm.IsJailed, "free at jailUntilTick");
                Assert.AreEqual(0L, LawRules.JailTicksRemaining(gm.State));
                CoreResult allowed = gm.Travel(Slice.CityB);
                Assert.IsTrue(allowed.success, "travel allowed once released: " + allowed.error);
            }
        }

        [Test]
        public void Jail_NeedsHeat80AtRollover_AndAnOwnedSiteInThatCity()
        {
            // No owned site in the hot city -> no jail.
            GameManager none = NewGame();
            none.AdvanceTicks(16); // tick 23
            none.AddHeat(Slice.Ashford, 80);
            none.AdvanceTick(); // tick 24
            Assert.IsFalse(none.IsJailed, "no owned site in Ashford -> no jail");
            Assert.AreEqual(0L, none.State.player.jailUntilTick);
            Assert.IsFalse(none.State.log.Exists(e => e != null && e.type == WorldEventTypes.Jailed));

            // Owned site, Heat 79 at the rollover -> no jail.
            GameManager cool = NewGame();
            Assert.IsTrue(cool.TryBuyBusiness("ashford_grow", 0).success);
            cool.AdvanceTicks(16);
            cool.AddHeat(Slice.Ashford, 79);
            cool.AdvanceTick();
            Assert.IsFalse(cool.IsJailed, "Heat 79 is below the jail threshold");

            // The rule only fires on a day rollover.
            WorldState state = GameManager.CreateNewState(QuietConfig(), FullCatalog());
            state.FindBusiness("ashford_grow", out _).owner = OwnerIds.Player;
            state.FindCity(Slice.Ashford).heat = 80;
            Assert.AreEqual(0, LawRules.ProcessRollover(state, QuietConfig(), FullCatalog(), 25), "non-rollover tick is a no-op");
            Assert.IsFalse(LawRules.IsJailed(state));
            Assert.AreEqual(80, state.FindCity(Slice.Ashford).heat);
        }

        [Test]
        public void Jail_PureRollover_BooksEveryHotOwnedCity_ExtendsOnRepeat()
        {
            BalanceConfig cfg = QuietConfig();
            WorldCatalog catalog = FullCatalog();
            WorldState state = GameManager.CreateNewState(cfg, catalog);
            state.FindBusiness("ashford_grow", out _).owner = OwnerIds.Player;
            state.FindBusiness("redmesa_card_room", out _).owner = OwnerIds.Player;
            state.FindCity(Slice.Ashford).heat = 80;
            state.FindCity(Slice.CityB).heat = 90;
            state.FindCity("millport").heat = 80; // hot but no owned site -> untouched
            state.player.dirtyCash = 100;

            Assert.AreEqual(2, LawRules.ProcessRollover(state, cfg, catalog, 48), "two hot owned cities jailed");
            state.tickIndex = 48;
            Assert.AreEqual(48L + cfg.jailTicks, state.player.jailUntilTick);
            Assert.AreEqual(70, state.FindCity(Slice.Ashford).heat);
            Assert.AreEqual(80, state.FindCity(Slice.CityB).heat);
            Assert.AreEqual(80, state.FindCity("millport").heat, "no owned site -> not jailed and Heat untouched");
            Assert.IsTrue(LawRules.IsJailed(state)); // tick 48 < 56
            Assert.AreEqual(8L, LawRules.JailTicksRemaining(state));
            int jailedEvents = 0;
            for (int i = 0; i < state.log.Count; i++) if (state.log[i] != null && state.log[i].type == WorldEventTypes.Jailed) jailedEvents++;
            Assert.AreEqual(2, jailedEvents);

            // A second bust while still jailed extends the sentence to the later release tick.
            state.FindCity(Slice.Ashford).heat = 85;
            state.FindCity(Slice.CityB).heat = 60;
            Assert.AreEqual(1, LawRules.ProcessRollover(state, cfg, catalog, 72));
            Assert.AreEqual(72L + cfg.jailTicks, state.player.jailUntilTick);
            // Not jailed once the tick reaches jailUntilTick.
            state.tickIndex = state.player.jailUntilTick;
            Assert.IsFalse(LawRules.IsJailed(state));
        }

        // ------------------------------------------------------------------ Rival rules v1 (fixed schedule)

        [Test]
        public void RivalRules_RaidsEveryThirdDay_NotOnDays1And2()
        {
            BalanceConfig cfg = QuietConfig();
            WorldCatalog catalog = FullCatalog();
            WorldState state = GameManager.CreateNewState(cfg, catalog);
            state.FindBusiness(Slice.SpurAshford, out _).owner = OwnerIds.Player; // non-HQ, integrity 100

            Assert.AreEqual(0, RivalRules.ProcessRollover(state, cfg, catalog, 24), "Day 2 rollover: no raid (tutorial days 1-2)");
            Assert.AreEqual(100, state.FindBusiness(Slice.SpurAshford, out _).integrity);
            Assert.AreEqual(0, state.log.Count);

            Assert.AreEqual(0, RivalRules.ProcessRollover(state, cfg, catalog, 47), "non-rollover tick: no raid");

            Assert.AreEqual(1, RivalRules.ProcessRollover(state, cfg, catalog, 48), "Day 3 rollover: raid");
            Assert.AreEqual(95, state.FindBusiness(Slice.SpurAshford, out _).integrity, "-5 integrity");
            Assert.AreEqual(1, state.log.Count);
            WorldEvent evt = state.log[0];
            Assert.AreEqual(WorldEventTypes.RivalRaid, evt.type);
            Assert.AreEqual(Slice.Ashford, evt.cityId);
            Assert.AreEqual(Slice.SpurAshford, evt.targetId);
            Assert.AreEqual(48L, evt.tick);
            Assert.IsTrue(evt.summary.Contains("The Reds"), "actor label: " + evt.summary);
            Assert.IsTrue(evt.summary.Contains("integrity 95"), evt.summary);

            Assert.AreEqual(0, RivalRules.ProcessRollover(state, cfg, catalog, 72), "Day 4: no raid");
            Assert.AreEqual(0, RivalRules.ProcessRollover(state, cfg, catalog, 96), "Day 5: no raid");
            Assert.AreEqual(100 - 5, state.FindBusiness(Slice.SpurAshford, out _).integrity);
            Assert.AreEqual(1, RivalRules.ProcessRollover(state, cfg, catalog, 120), "Day 6: raid");
            Assert.AreEqual(90, state.FindBusiness(Slice.SpurAshford, out _).integrity);
            Assert.AreEqual(0, RivalRules.ProcessRollover(state, cfg, catalog, 144), "Day 7: no raid");
            Assert.AreEqual(0, RivalRules.ProcessRollover(state, cfg, catalog, 168), "Day 8: no raid");
            Assert.AreEqual(90, state.FindBusiness(Slice.SpurAshford, out _).integrity);
            Assert.AreEqual(1, RivalRules.ProcessRollover(state, cfg, catalog, 192), "Day 9: raid");
            Assert.AreEqual(85, state.FindBusiness(Slice.SpurAshford, out _).integrity);
            Assert.IsTrue(RivalRules.IsRaidDay(48, cfg));   // Day 3
            Assert.IsTrue(RivalRules.IsRaidDay(192, cfg));  // Day 9
            Assert.IsTrue(RivalRules.IsRaidDay(264, cfg));  // Day 12
            Assert.IsFalse(RivalRules.IsRaidDay(24, cfg));  // Day 2
            Assert.IsFalse(RivalRules.IsRaidDay(25, cfg), "not a rollover tick");
            Assert.IsFalse(RivalRules.IsRaidDay(216, cfg)); // Day 10
        }

        [Test]
        public void RivalRules_PickIsDeterministic_AndHQIsNeverTouched()
        {
            BalanceConfig cfg = QuietConfig();
            WorldCatalog catalog = FullCatalog();
            WorldState a = GameManager.CreateNewState(cfg, catalog);
            a.FindBusiness("ashford_grow", out _).owner = OwnerIds.Player;
            a.FindBusiness(Slice.SpurAshford, out _).owner = OwnerIds.Player;
            a.FindBusiness(Slice.DinerAshford, out _).owner = OwnerIds.Player;
            WorldState b = StateSnapshot.Clone(a);

            Assert.AreEqual(1, RivalRules.ProcessRollover(a, cfg, catalog, 48));
            Assert.AreEqual(1, RivalRules.ProcessRollover(b, cfg, catalog, 48));

            int hitA = -1;
            string[] ids = { "ashford_grow", Slice.SpurAshford, Slice.DinerAshford };
            for (int i = 0; i < ids.Length; i++)
            {
                BusinessState sa = a.FindBusiness(ids[i], out _);
                BusinessState sb = b.FindBusiness(ids[i], out _);
                Assert.AreEqual(sa.integrity, sb.integrity, "same deterministic target for " + ids[i]);
                if (sa.integrity == 95) hitA = i;
                else Assert.AreEqual(100, sa.integrity, ids[i] + " untouched (only one site per city per raid)");
            }
            Assert.IsTrue(hitA >= 0, "exactly one owned non-HQ site lost 5 integrity");

            // Three raid days (Day 3, Day 6, Day 9 = ticks 48, 120, 192) = 15 integrity lost in total.
            Assert.AreEqual(0, RivalRules.ProcessRollover(a, cfg, catalog, 72), "Day 4: no raid");
            Assert.AreEqual(1, RivalRules.ProcessRollover(a, cfg, catalog, 120), "Day 6: raid");
            Assert.AreEqual(1, RivalRules.ProcessRollover(a, cfg, catalog, 192), "Day 9: raid");
            int totalLost = 0;
            for (int i = 0; i < ids.Length; i++) totalLost += 100 - a.FindBusiness(ids[i], out _).integrity;
            Assert.AreEqual(15, totalLost, "3 raid days x -5 integrity");
        }

        [Test]
        public void RivalRules_NoOwnedSites_OrLowThreat_NoRaid()
        {
            BalanceConfig cfg = QuietConfig();
            WorldCatalog catalog = FullCatalog();
            WorldState none = GameManager.CreateNewState(cfg, catalog);
            Assert.AreEqual(0, RivalRules.ProcessRollover(none, cfg, catalog, 48), "no owned sites -> no raid");
            Assert.AreEqual(0, none.log.Count);

            // Ashford's threat (2) is exactly the threshold; a threat-1 city is never raided by the schedule.
            catalog.FindCity(Slice.Ashford).threat = 1;
            WorldState low = GameManager.CreateNewState(cfg, catalog);
            low.FindBusiness(Slice.SpurAshford, out _).owner = OwnerIds.Player;
            Assert.AreEqual(0, RivalRules.ProcessRollover(low, cfg, catalog, 48), "threat below rivalRaidMinThreat -> no raid");
            Assert.AreEqual(100, low.FindBusiness(Slice.SpurAshford, out _).integrity);

            // The schedule fires even with the random rival expansion silenced (rivalStatReference / base chance 0).
            BalanceConfig silent = QuietConfig();
            silent.rivalExpansionBaseChancePerMille = 0;
            silent.rivalStatReference = 0;
            WorldState still = GameManager.CreateNewState(silent, FullCatalog());
            still.FindBusiness(Slice.SpurAshford, out _).owner = OwnerIds.Player;
            Assert.AreEqual(1, RivalRules.ProcessRollover(still, silent, FullCatalog(), 48), "fixed schedule is independent of random rivals");
        }

        [Test]
        public void RivalRules_HQOnly_StealsMin25Or10PercentOfDirtyCash()
        {
            BalanceConfig cfg = QuietConfig();
            Assert.AreEqual(0, RivalRules.ScheduledStealAmount(0, cfg));
            Assert.AreEqual(10, RivalRules.ScheduledStealAmount(100, cfg));
            Assert.AreEqual(24, RivalRules.ScheduledStealAmount(249, cfg), "floor(24.9)");
            Assert.AreEqual(25, RivalRules.ScheduledStealAmount(250, cfg));
            Assert.AreEqual(25, RivalRules.ScheduledStealAmount(400, cfg), "capped at $25");
            Assert.AreEqual(25, RivalRules.ScheduledStealAmount(5000, cfg));
            Assert.AreEqual(0, RivalRules.ScheduledStealAmount(-5, cfg));

            WorldCatalog catalog = FullCatalog();
            WorldState state = GameManager.CreateNewState(cfg, catalog);
            state.FindBusiness(Slice.HqAshford, out _).owner = OwnerIds.Player; // HQ only, no non-HQ site
            state.player.dirtyCash = 100;
            Assert.AreEqual(1, RivalRules.ProcessRollover(state, cfg, catalog, 48));
            Assert.AreEqual(90, state.player.dirtyCash, "$10 stolen (10% of $100)");
            Assert.AreEqual(1, state.log.Count);
            Assert.AreEqual(WorldEventTypes.RivalRaid, state.log[0].type);
            Assert.AreEqual("", state.log[0].targetId, "cash raid has no site target");
            Assert.IsTrue(state.log[0].summary.Contains("$10"), state.log[0].summary);
            Assert.AreEqual(100, state.FindBusiness(Slice.HqAshford, out _).integrity, "the HQ is never damaged by the schedule");

            state.player.dirtyCash = 400;
            Assert.AreEqual(1, RivalRules.ProcessRollover(state, cfg, catalog, 120));
            Assert.AreEqual(375, state.player.dirtyCash, "$25 cap stolen from $400");

            state.player.dirtyCash = 0;
            Assert.AreEqual(0, RivalRules.ProcessRollover(state, cfg, catalog, 192), "nothing to steal at $0 dirty");
        }

        [Test]
        public void RivalRules_SiteAtZeroIntegrity_ClampsAndNeverFlipsOwnership()
        {
            BalanceConfig cfg = QuietConfig();
            WorldCatalog catalog = FullCatalog();
            WorldState state = GameManager.CreateNewState(cfg, catalog);
            BusinessState grow = state.FindBusiness("ashford_grow", out _);
            grow.owner = OwnerIds.Player;
            grow.integrity = 5;
            Assert.AreEqual(1, RivalRules.ProcessRollover(state, cfg, catalog, 48));
            Assert.AreEqual(0, grow.integrity, "integrity clamps at 0");
            Assert.AreEqual(OwnerIds.Player, grow.owner, "RivalRules never flips ownership (FactionAISim raids flip sites)");
            Assert.IsTrue(state.log[0].summary.Contains("integrity 0"), state.log[0].summary);
        }

        [Test]
        public void RivalRules_ThroughGameManager_RaidEventReachesTheBus_OnDay3()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewGame(QuietConfig(), FullCatalog());
                Assert.IsTrue(gm.TryBuyBusiness("ashford_grow", 0).success);
                rec.WorldEventCount = 0;
                rec.WorldEvents.Clear();

                gm.AdvanceTicks(17); // tick 24 = Day 2 rollover: no scheduled raid yet
                Assert.AreEqual(100, gm.State.FindBusiness("ashford_grow", out _).integrity);
                int raidsDay2 = 0;
                for (int i = 0; i < rec.WorldEvents.Count; i++) if (rec.WorldEvents[i] != null && rec.WorldEvents[i].type == WorldEventTypes.RivalRaid) raidsDay2++;
                Assert.AreEqual(0, raidsDay2, "no rival_raid on Day 2");

                gm.AdvanceTicks(24); // tick 48 = Day 3 rollover
                Assert.AreEqual(48L, gm.State.tickIndex);
                Assert.AreEqual(95, gm.State.FindBusiness("ashford_grow", out _).integrity, "Day 3 scheduled raid: -5 integrity");
                int raidsDay3 = 0;
                WorldEvent raid = null;
                for (int i = 0; i < rec.WorldEvents.Count; i++)
                {
                    if (rec.WorldEvents[i] != null && rec.WorldEvents[i].type == WorldEventTypes.RivalRaid && rec.WorldEvents[i].tick == 48)
                    {
                        raidsDay3++;
                        raid = rec.WorldEvents[i];
                    }
                }
                Assert.AreEqual(1, raidsDay3, "one rival_raid WorldEvent on the bus at tick 48");
                Assert.AreEqual("ashford_grow", raid.targetId);
                Assert.AreEqual(Slice.Ashford, raid.cityId);

                // Wave F: player-owned sites restore siteIntegrityRegenPerDay (2) at each day rollover.
                gm.AdvanceTicks(24 * 2); // tick 96 = Day 5 rollover: no raid, +2 on day 4 and +2 on day 5
                Assert.AreEqual(99, gm.State.FindBusiness("ashford_grow", out _).integrity, "Day 5: no raid, 95 + 2 + 2 regen");
                gm.AdvanceTicks(24); // tick 120 = Day 6 rollover: regen to 100, then raid -5
                Assert.AreEqual(95, gm.State.FindBusiness("ashford_grow", out _).integrity, "Day 6: regen caps at 100, second scheduled raid -5");
            }
        }

        [Test]
        public void RivalRules_And_Jail_AreDeterministic_Over1000Ticks()
        {
            string snapA;
            GameManager a = new GameManager(Slice.NewConfig(), FullCatalog());
            a.NewGame();
            a.AddDirtyCash(420);
            a.TryBuyBusiness("redmesa_card_room");
            a.TryBuyBusiness(Slice.SpurAshford, 0);
            a.AddHeat(Slice.Ashford, 70);
            a.AdvanceTicks(1000);
            snapA = StateSnapshot.Dump(a.State);

            GameManager b = new GameManager(Slice.NewConfig(), FullCatalog());
            b.NewGame();
            b.AddDirtyCash(420);
            b.TryBuyBusiness("redmesa_card_room");
            b.TryBuyBusiness(Slice.SpurAshford, 0);
            b.AddHeat(Slice.Ashford, 70);
            b.AdvanceTicks(1000);

            Assert.AreEqual(snapA, StateSnapshot.Dump(b.State), "identical states after 1000 ticks with raids, jail and rivals");
            Assert.AreEqual(1007L, a.State.tickIndex);
            Assert.IsTrue(a.State.log.Exists(e => e != null && e.type == WorldEventTypes.RivalRaid), "a scheduled rival raid happened during the run");
        }
    }
}
