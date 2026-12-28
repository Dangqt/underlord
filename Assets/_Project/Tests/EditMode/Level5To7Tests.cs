using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;
using Underlord.Core.Minigames;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Leap 2 (L5 + L6 + L7 Core): Contraband vertical (chop shop + parts), multi-stage labs,
    /// separate tax / audit heat, 10 front perks, undercover buyers + wiretaps, 26 lieutenants
    /// (roster, wages, morale, betrayals, passive archetypes), Legend batches + mutation chemistry,
    /// regional market demand, convoys + weigh stations, civic pillars, multi-district cities,
    /// forensic IRS audits, faction questlines and procedural crises.
    /// </summary>
    [TestFixture]
    public class Level5To7Tests
    {
        private const string ProtectionProducer = "test_protection_producer";

        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = QuietConfig();
            _catalog = FullCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        // ------------------------------------------------------------------ fixture (L3/L4 content + L5-L7 content)

        private static BalanceConfig QuietConfig()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.rivalExpansionBaseChancePerMille = 0;
            return cfg;
        }

        private static void SetPerk(WorldCatalog c, string kind, string perkId, float value)
        {
            BusinessData b = c.FindBusinessByKind(kind);
            Assert.IsNotNull(b, "fixture: no business kind " + kind);
            b.perkId = perkId;
            b.perkValue = value;
        }

        private static List<DistrictData> Districts(params string[] idsAndKinds)
        {
            List<DistrictData> list = new List<DistrictData>();
            for (int i = 0; i + 1 < idsAndKinds.Length; i += 2)
            {
                list.Add(new DistrictData { id = idsAndKinds[i], displayName = idsAndKinds[i], kind = idsAndKinds[i + 1] });
            }
            return list;
        }

        private static void Place(WorldCatalog c, string siteId, string districtId)
        {
            BusinessSiteData s = c.FindSite(siteId);
            Assert.IsNotNull(s, "fixture: no site " + siteId);
            s.districtId = districtId;
        }

        /// <summary>The L3/L4 fixture plus the L5-L7 content (mirrors the seeder).</summary>
        internal static WorldCatalog FullCatalog()
        {
            WorldCatalog c = EmpireAndLawTests.FullCatalog();

            // L6 effects, products, mutation ingredients and rules.
            c.effects.Add(new EffectData { id = "dreamy", displayName = "Dreamy", durationSec = 25f, headScale = 1f, glowEmission = 0.8f, hopHeight = 0.1f });
            c.effects.Add(new EffectData { id = "wired", displayName = "Wired", durationSec = 22f, headScale = 1f, glowEmission = 2.2f, hopHeight = 0.4f });
            c.products.Add(new ProductData { id = "parts", displayName = "Hot Parts", baseCost = 8, baseValue = 46, maxIngredients = 2, harvestQuality = true, scheme = MoneyScheme.Contraband });
            c.products.Add(new ProductData { id = "legend_green", displayName = "Legend Green", baseCost = 20, baseValue = 140, maxIngredients = 4, harvestQuality = true, legendCapable = true });
            c.ingredients.Add(new IngredientData { id = "blue_lotus", displayName = "Blue Lotus", cost = 8, valueAdd = 6, potency = 45, effectId = "dreamy", liquidColor = new ColorRGBA(0.23f, 0.42f, 1f, 1f) });
            c.ingredients.Add(new IngredientData { id = "ghost_pepper", displayName = "Ghost Pepper", cost = 7, valueAdd = 5, potency = 50, effectId = "wired", liquidColor = new ColorRGBA(0.95f, 0.95f, 0.9f, 1f) });
            c.ingredients.Add(new IngredientData { id = "copper_sulfate", displayName = "Copper Sulfate", cost = 4, valueAdd = 2, potency = 30, effectId = "hoppy", liquidColor = new ColorRGBA(0.18f, 0.66f, 0.63f, 1f) });
            c.ingredients.Add(new IngredientData { id = "honey_resin", displayName = "Honey Resin", cost = 6, valueAdd = 4, potency = 40, effectId = "munchies", liquidColor = new ColorRGBA(0.79f, 0.54f, 0.17f, 1f) });
            c.ingredients.Add(new IngredientData { id = "mushroom_cap", displayName = "Mushroom Cap", cost = 5, valueAdd = 3, potency = 35, effectId = "munchies", liquidColor = new ColorRGBA(0.55f, 0.44f, 0.31f, 1f) });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "flaming", ingredientId = "ghost_pepper", resultingEffectId = "wired", crazeWeight = 0.25f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "munchies", ingredientId = "mushroom_cap", resultingEffectId = "dreamy", crazeWeight = 0.25f });
            c.mutationRules.Add(new MutationRuleData { baseEffectId = "hoppy", ingredientId = "blue_lotus", resultingEffectId = "dreamy", crazeWeight = 0.20f });

            // L5/L6 businesses: chop shop + the ten front perks + labs.
            BusinessData chopShop = EmpireAndLawTests.Biz("chop_shop", "Chop Shop", "chop_shop", 480, MoneyScheme.Contraband);
            chopShop.hasLab = true;
            chopShop.perkId = FrontPerkRules.CleanTitles;
            chopShop.perkValue = 1f;
            c.businesses.Add(chopShop);
            SetPerk(c, "dive_bar", FrontPerkRules.HappyHour, 1f);
            SetPerk(c, "motel", FrontPerkRules.NoTell, 0.20f);
            SetPerk(c, "store", FrontPerkRules.BulkSupply, 0.10f);
            SetPerk(c, "grow_op", FrontPerkRules.GreenThumb, 0.05f);
            SetPerk(c, "card_room", FrontPerkRules.HouseEdge, 2f);
            SetPerk(c, "pack_shop", FrontPerkRules.RarePulls, 1f);
            SetPerk(c, "protection", FrontPerkRules.Squeeze, 1f);
            SetPerk(c, "vape_kiosk", FrontPerkRules.SmoothPull, 1f);
            SetPerk(c, "club", FrontPerkRules.VelvetRope, 100f);
            c.FindBusinessByKind("grow_op").hasLab = true;

            // L5 chop-shop sites + a motel in Red Mesa (for the no_tell perk).
            c.sites.Add(EmpireAndLawTests.Site("city_b_motel", Slice.CityB, "motel", 12));
            c.FindCity(Slice.CityB).businessSites.Add("city_b_motel");
            c.sites.Add(EmpireAndLawTests.Site("ashford_chop_shop", Slice.Ashford, "chop_shop", 4));
            c.sites.Add(EmpireAndLawTests.Site("redmesa_chop_shop", Slice.CityB, "chop_shop", 4));
            c.sites.Add(EmpireAndLawTests.Site("millport_chop_shop", "millport", "chop_shop", 4));
            c.FindCity(Slice.Ashford).businessSites.Add("ashford_chop_shop");
            c.FindCity(Slice.CityB).businessSites.Add("redmesa_chop_shop");
            c.FindCity("millport").businessSites.Add("millport_chop_shop");

            // Routes (the L3/L4 fixture had none): ashford <-> city_b, 2 ticks, one weigh station.
            c.routes.Add(new RouteData { fromCityId = Slice.Ashford, toCityId = Slice.CityB, travelTicks = 2, baseInterdictionRisk = 0f, weighStations = new List<string> { "Route 9 Weigh Station" } });
            c.routes.Add(new RouteData { fromCityId = Slice.CityB, toCityId = Slice.Ashford, travelTicks = 2, baseInterdictionRisk = 0f, weighStations = new List<string> { "Route 9 Weigh Station" } });

            // L7 districts for five cities + site placement.
            c.FindCity(Slice.Ashford).districts = Districts("downtown", "commercial", "motel_row", "hospitality", "industrial", "industrial");
            c.FindCity(Slice.CityB).districts = Districts("old_town", "residential", "strip", "casino", "yards", "industrial");
            c.FindCity("millport").districts = Districts("harbor", "waterfront", "docks", "industrial", "upland", "residential");
            c.FindCity("st_jude").districts = Districts("chapel", "civic", "commons", "residential");
            c.FindCity("timberline").districts = Districts("mill", "industrial", "camp", "residential");
            Place(c, "ashford_hq", "motel_row");
            Place(c, "ashford_spur", "downtown");
            Place(c, "ashford_diner", "downtown");
            Place(c, "ashford_vape_kiosk", "downtown");
            Place(c, "ashford_pack_shop", "downtown");
            Place(c, "ashford_grow", "industrial");
            Place(c, "ashford_chop_shop", "industrial");
            Place(c, "city_b_hq", "old_town");
            Place(c, "city_b_store", "old_town");
            Place(c, "city_b_motel", "strip");
            Place(c, "redmesa_card_room", "strip");
            Place(c, "redmesa_club", "strip");
            Place(c, "redmesa_protection", "old_town");
            Place(c, "redmesa_vape_kiosk", "strip");
            Place(c, "redmesa_chop_shop", "yards");
            Place(c, "millport_hq", "upland");
            Place(c, "millport_bar", "harbor");
            Place(c, "millport_store", "harbor");
            Place(c, "millport_motel", "harbor");
            Place(c, "millport_card_room", "upland");
            Place(c, "millport_pack_shop", "harbor");
            Place(c, "millport_protection", "docks");
            Place(c, "millport_chop_shop", "docks");
            Place(c, "st_jude_hq", "chapel");
            Place(c, "st_jude_protection", "commons");
            Place(c, "st_jude_club", "commons");
            Place(c, "timberline_hq", "camp");
            Place(c, "timberline_pack_shop", "mill");
            Place(c, "timberline_vape_kiosk", "mill");

            // L7 crises (8).
            for (int i = 1; i <= 8; i++)
            {
                c.crises.Add(new CrisisData
                {
                    id = "crisis_0" + i,
                    title = "Crisis " + i,
                    description = "Something needs a decision.",
                    choiceAText = "Choice A",
                    choiceBText = "Choice B",
                    choiceA = new CrisisEffect { cleanCash = -10 * i, heat = 5 },
                    choiceB = new CrisisEffect { dirtyCash = -10 * i, auditHeat = 5, morale = -5 }
                });
            }

            // A producer whose front is a Protection scheme (for the union_boss yield test).
            c.underlinks.Add(new UnderlinkData
            {
                id = ProtectionProducer,
                displayName = "Test Protection Producer",
                factionId = "",
                competence = 60,
                dialogueTreeId = "",
                bottlesPerDay = 4,
                bottleQuality = 1.0f,
                productionProductId = "envelopes",
                wagePerDay = 0,
                traitId = "",
                productionSiteKind = "protection"
            });
            return c;
        }

        private GameManager NewGame(BalanceConfig cfg = null, WorldCatalog catalog = null)
        {
            GameManager gm = new GameManager(cfg ?? _cfg, catalog ?? _catalog);
            gm.NewGame();
            return gm;
        }

        private static void AdvanceToRollover(GameManager gm)
        {
            int to = (int)(24L - (gm.State.tickIndex % 24L));
            if (to <= 0) to = 24;
            gm.AdvanceTicks(to);
        }

        private static bool HasLog(WorldState state, string type)
        {
            for (int i = 0; i < state.log.Count; i++)
            {
                if (state.log[i] != null && state.log[i].type == type) return true;
            }
            return false;
        }

        private static bool HasLog(WorldState state, string type, string summaryPart)
        {
            for (int i = 0; i < state.log.Count; i++)
            {
                WorldEvent e = state.log[i];
                if (e != null && e.type == type && e.summary != null && e.summary.Contains(summaryPart)) return true;
            }
            return false;
        }

        private static void SetFriendly(CityState city, string pillarId)
        {
            PillarState p = CivicRules.FindPillar(city, pillarId);
            Assert.IsNotNull(p, "pillar " + pillarId);
            p.favor = 50;
            p.state = CivicRules.StateFriendly;
        }

        // ------------------------------------------------------------------ 1. Contraband vertical

        [Test]
        public void ContrabandScheme_ChopShop_Parts_AreData()
        {
            Assert.AreEqual(7, (int)MoneyScheme.Contraband, "MoneyScheme.Contraband = 7");
            BusinessData chop = _catalog.FindBusinessByScheme(MoneyScheme.Contraband);
            Assert.IsNotNull(chop);
            Assert.AreEqual("chop_shop", chop.kind);
            Assert.AreEqual(480, chop.askPrice);
            Assert.IsTrue(chop.hasLab);
            Assert.AreEqual(FrontPerkRules.CleanTitles, chop.perkId);

            string[] sites = { "ashford_chop_shop", "redmesa_chop_shop", "millport_chop_shop" };
            for (int i = 0; i < sites.Length; i++)
            {
                BusinessSiteData site = _catalog.FindSite(sites[i]);
                Assert.IsNotNull(site, sites[i]);
                Assert.AreEqual("chop_shop", site.kind);
                Assert.AreEqual(4, site.incomePerTick);
                CityData city = _catalog.FindCity(site.cityId);
                Assert.IsTrue(city.businessSites.Contains(sites[i]), sites[i] + " listed on " + city.id);
            }

            ProductData parts = _catalog.FindProduct("parts");
            Assert.IsNotNull(parts);
            Assert.AreEqual("Hot Parts", parts.displayName);
            Assert.AreEqual(46, parts.baseValue);
            Assert.IsTrue(parts.harvestQuality);
            Assert.AreEqual(2, parts.maxIngredients);
            Assert.AreEqual(MoneyScheme.Contraband, parts.scheme);
            MixResult night = MixCalculator.EvaluateAtTick(new MixedBatch("parts", null, 1.0f), _cfg, _catalog, 20);
            Assert.IsTrue(night.valid, night.error);
            Assert.AreEqual(69, night.price, "parts at night: 46 * 1.5 = 69");

            GameManager gm = NewGame();
            CoreResult poor = gm.TryBuyBusiness("ashford_chop_shop");
            Assert.IsFalse(poor.success, "no dirty cash: $480 askPrice fails");
            gm.AddDirtyCash(480);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_chop_shop").success);
            Assert.AreEqual(0, gm.State.player.dirtyCash, "chop shop costs $480 dirty");
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_chop_shop", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("millport_chop_shop", 0).success);
        }

        [Test]
        public void MinigameCatalog_ContrabandIsLive_WithTheHandsDefs()
        {
            // The 4th vertical is live: Contraband=7 carries its own 4 defs (the Chop Bench station
            // chain), on top of the 28 T-067 defs (7 schemes x 4) -> 32 defs, 8 schemes. Wave A2
            // adds the 16 hands_* production defs (12 on Bud, 4 on Contraband) -> 48 defs.
            Assert.AreEqual(2, MinigameCatalog.All.Count > 30 ? 2 : 0); // sanity: the catalog is no longer 28
            Assert.AreEqual(48, MinigameCatalog.Count);
            Assert.AreEqual(48, MinigameCatalog.All.Count);
            Assert.AreEqual(8, MinigameCatalog.ForScheme(MoneyScheme.Contraband).Count, "4 Chop Bench + 4 press hands defs");
            MoneyScheme[] eight = { MoneyScheme.Alcohol, MoneyScheme.Bud, MoneyScheme.Gambling, MoneyScheme.PackOpening, MoneyScheme.Protection, MoneyScheme.Vape, MoneyScheme.Brothel, MoneyScheme.Contraband };
            int[] expected = { 4, 16, 4, 4, 4, 4, 4, 8 }; // Bud: 4 + 12 hands defs; Contraband: 4 + 4 hands defs
            for (int i = 0; i < eight.Length; i++) Assert.AreEqual(expected[i], MinigameCatalog.ForScheme(eight[i]).Count, "scheme " + eight[i]);
            IReadOnlyList<MinigameDef> list = MinigameCatalog.ForScheme(MoneyScheme.Contraband);
            Assert.AreEqual("contraband_vin_scrub", list[0].Id);
            Assert.AreEqual("contraband_torch_weld", list[1].Id);
            Assert.AreEqual("contraband_parts_bin_sort", list[2].Id);
            Assert.AreEqual("contraband_buyers_eye", list[3].Id);
            Assert.AreEqual("VIN Scrub & Re-Shell", list[0].DisplayName);
            Assert.AreEqual(MinigameTemplate.TimingBar, list[0].Template);
            Assert.AreEqual(MinigameTemplate.HoldFill, list[1].Template);
            Assert.AreEqual(MinigameTemplate.ClickSort, list[2].Template);
            Assert.AreEqual(MinigameTemplate.SpotTheTell, list[3].Template);
            Assert.AreEqual("Torch & Weld", list[1].DisplayName);
            Assert.AreEqual("Parts Bin Sort", list[2].DisplayName);
            Assert.AreEqual("Buyer's Eye", list[3].DisplayName);
        }

        // ------------------------------------------------------------------ 2. Multi-stage labs

        [Test]
        public void LabRules_CostSchedule_And_QualityBonus()
        {
            Assert.AreEqual(3, LabRules.MaxLevel(_cfg));
            Assert.AreEqual(150, LabRules.UpgradeCost(0, _cfg));
            Assert.AreEqual(350, LabRules.UpgradeCost(1, _cfg));
            Assert.AreEqual(700, LabRules.UpgradeCost(2, _cfg));
            Assert.AreEqual(-1, LabRules.UpgradeCost(3, _cfg), "max level has no upgrade");
            Assert.AreEqual(-1, LabRules.UpgradeCost(-1, _cfg));
            Assert.AreEqual(0f, LabRules.QualityBonus(0, _cfg), 1e-6f);
            Assert.AreEqual(0.05f, LabRules.QualityBonus(1, _cfg), 1e-6f);
            Assert.AreEqual(0.10f, LabRules.QualityBonus(2, _cfg), 1e-6f);
            Assert.AreEqual(0.15f, LabRules.QualityBonus(3, _cfg), 1e-6f);
            Assert.AreEqual(0.15f, LabRules.QualityBonus(99, _cfg), 1e-6f, "capped at 0.15");
            Assert.IsTrue(_catalog.FindBusinessByKind("grow_op").hasLab);
            Assert.IsTrue(_catalog.FindBusinessByKind("chop_shop").hasLab);
            Assert.IsFalse(_catalog.FindBusinessByKind("dive_bar").hasLab);
        }

        [Test]
        public void Lab_Upgrade_Validations_CostAndEvent()
        {
            GameManager gm = NewGame();
            CoreResult unowned = gm.TryUpgradeLab("ashford_grow");
            Assert.IsFalse(unowned.success);
            Assert.IsTrue(unowned.error.Contains("not owned"), unowned.error);

            gm.AddDirtyCash(400);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_grow").success); // -220 -> 180
            CoreResult ok = gm.TryUpgradeLab("ashford_grow");
            Assert.IsTrue(ok.success, ok.error);
            Assert.AreEqual(1, gm.State.FindBusiness("ashford_grow", out _).labLevel);
            Assert.AreEqual(30, gm.State.player.dirtyCash, "180 - 150");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.LabUpgraded, "level 1"));

            CoreResult notOwned = gm.TryUpgradeLab("ashford_spur");
            Assert.IsFalse(notOwned.success);
            Assert.IsTrue(notOwned.error.Contains("not owned"), notOwned.error);

            gm.AddDirtyCash(300);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
            CoreResult spur = gm.TryUpgradeLab("ashford_spur");
            Assert.IsFalse(spur.success);
            Assert.IsTrue(spur.error.Contains("no lab"), spur.error);

            // Level 2 costs $350: with only $30 dirty it fails cleanly.
            CoreResult poor = gm.TryUpgradeLab("ashford_grow");
            Assert.IsFalse(poor.success);
            Assert.IsTrue(poor.error.Contains("insufficient dirty cash"), poor.error);
            Assert.AreEqual(330, gm.State.player.dirtyCash, "failed upgrades change nothing (30 + 300 added)");
            Assert.AreEqual(1, gm.State.FindBusiness("ashford_grow", out _).labLevel);

            // A well-funded game walks 0 -> 1 -> 2 -> 3 (150 + 350 + 700) and stops at max.
            GameManager rich = NewGame();
            Assert.IsTrue(rich.TryBuyBusiness("ashford_spur", 0).success, "laundering front lifts the dirty cap");
            rich.AddDirtyCash(1500);
            Assert.IsTrue(rich.TryBuyBusiness("ashford_grow").success); // 1280
            Assert.IsTrue(rich.TryUpgradeLab("ashford_grow").success);  // -150 -> 1130, level 1
            Assert.IsTrue(rich.TryUpgradeLab("ashford_grow").success);  // -350 -> 780, level 2
            Assert.IsTrue(rich.TryUpgradeLab("ashford_grow").success);  // -700 -> 80, level 3
            Assert.AreEqual(3, rich.State.FindBusiness("ashford_grow", out _).labLevel);
            Assert.AreEqual(80, rich.State.player.dirtyCash, "1500 - 220 - 150 - 350 - 700");
            CoreResult maxed = rich.TryUpgradeLab("ashford_grow");
            Assert.IsFalse(maxed.success);
            Assert.IsTrue(maxed.error.Contains("max level"), maxed.error);
        }

        [Test]
        public void Lab_AppliesToGrowOpProduction_QualityBonus_Clamped()
        {
            GameManager gm = NewGame();
            gm.AddDirtyCash(400);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_grow").success); // 180
            Assert.IsTrue(gm.TryRecruitWorker("rosa").success);
            Assert.IsTrue(gm.TryAssignUnderling("rosa", "ashford").success);

            // Lab level 1: 0.95 base + 0.15 trait + 0.05 grow_op quality perk + 0.05 lab = 1.20 (max 1.2).
            Assert.IsTrue(gm.TryUpgradeLab("ashford_grow").success); // 30
            Assert.AreEqual(1, LabRules.LabLevelForProduction(gm.State, gm.State.FindCity(Slice.Ashford), _catalog.FindUnderlink("rosa"), _catalog, _cfg));
            AdvanceToRollover(gm);
            Assert.AreEqual(120, gm.GetCrate(Slice.Ashford)[0].qualityPercent, "lab 1 pushes Rosa to the 1.2 cap");

            // A chop-shop def has no producer in this fixture, but the lab site lookup is kind-driven.
            UnderlinkData fakeChop = new UnderlinkData { id = "fake_chop", productionSiteKind = "chop_shop" };
            Assert.IsTrue(gm.TryBuyBusiness("ashford_chop_shop", 0).success);
            gm.State.FindBusiness("ashford_chop_shop", out _).labLevel = 2;
            Assert.AreEqual(2, LabRules.LabLevelForProduction(gm.State, gm.State.FindCity(Slice.Ashford), fakeChop, _catalog, _cfg));
        }

        // ------------------------------------------------------------------ 3. Tax / audit heat

        [Test]
        public void AuditHeat_DailyGain_FromDirtyFrontsAndCash_NoTellPerkScales()
        {
            GameManager gm = NewGame();
            CityState cityB = gm.State.FindCity(Slice.CityB);
            Assert.AreEqual(0, TaxRules.DailyGain(gm.State, cityB, _catalog, _cfg), "no fronts and no cash -> 0");
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_card_room", 0).success);
            Assert.AreEqual(1, TaxRules.DirtyFrontCount(cityB, _catalog));
            Assert.AreEqual(3, TaxRules.DailyGain(gm.State, cityB, _catalog, _cfg), "1 front * 3");
            gm.AddDirtyCash(500);
            Assert.AreEqual(5, TaxRules.DailyGain(gm.State, cityB, _catalog, _cfg), "3 + 500/250");
            Assert.IsTrue(gm.TryBuyBusiness("city_b_motel", 0).success);
            Assert.AreEqual(0.8f, FrontPerkRules.AuditGainMultiplier(cityB, _catalog), 1e-6f, "no_tell 20%");
            Assert.AreEqual(4, TaxRules.DailyGain(gm.State, cityB, _catalog, _cfg), "floor(5 * 0.8) = 4");
            Assert.AreEqual(0, TaxRules.DailyGain(gm.State, gm.State.FindCity(Slice.Ashford), _catalog, _cfg), "no fronts in Ashford -> 0");
        }

        [Test]
        public void AuditHeat_Rollover_Accrues_DecaysWhenClean()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_card_room", 0).success);
            gm.AddDirtyCash(500);
            CityState cityB = gm.State.FindCity(Slice.CityB);
            CityState ash = gm.State.FindCity(Slice.Ashford);
            ash.auditHeat = 10;
            gm.State.FindCity("millport").auditHeat = 1;

            int audits = TaxRules.ProcessRollover(gm.State, _cfg, _catalog, 24);
            Assert.AreEqual(0, audits);
            Assert.AreEqual(5, cityB.auditHeat, "0 + 3 + 500/250");
            Assert.AreEqual(8, ash.auditHeat, "clean city decays 2");
            Assert.AreEqual(0, gm.State.FindCity("millport").auditHeat, "decay clamps at 0");

            cityB.auditHeat = 90;
            TaxRules.ProcessRollover(gm.State, _cfg, _catalog, 48);
            Assert.AreEqual(95, cityB.auditHeat, "90 + 5");

            // Not a rollover tick: no change.
            cityB.auditHeat = 10;
            TaxRules.ProcessRollover(gm.State, _cfg, _catalog, 30);
            Assert.AreEqual(10, cityB.auditHeat, "only day rollovers move audit heat");
        }

        [Test]
        public void Audit_NoticesAt50And75_AndForensicAuditAt100()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_card_room", 0).success);
            CityState cityB = gm.State.FindCity(Slice.CityB);
            cityB.auditHeat = 48;
            TaxRules.ProcessRollover(gm.State, _cfg, _catalog, 24);
            Assert.AreEqual(51, cityB.auditHeat);
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.IrsNotice, "IRS notice"));

            cityB.auditHeat = 74;
            TaxRules.ProcessRollover(gm.State, _cfg, _catalog, 48);
            Assert.AreEqual(77, cityB.auditHeat);
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.IrsNotice, "IRS warning"), "warning at 75");

            // Forensic audit at 100: seize 20% of dirty cash, reset audit heat to 30, irs_audit event.
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success); // laundering front lifts the dirty cap
            gm.AddDirtyCash(1000);
            cityB.auditHeat = 99;
            int audits = TaxRules.ProcessRollover(gm.State, _cfg, _catalog, 72);
            Assert.AreEqual(1, audits);
            Assert.AreEqual(30, cityB.auditHeat, "reset to auditForensicResetHeat");
            int gainBeforeAudit = 3 + 1000 / 250; // 7 -> 106 clamped to 100
            Assert.AreEqual(gainBeforeAudit, 7);
            Assert.AreEqual(800, gm.State.player.dirtyCash, "1000 - floor(20% of 1000)");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.IrsAudit, "$200 seized"));
        }

        [Test]
        public void AuditRules_ForensicAudit_JudgeFavorHalvesSeizure()
        {
            CityState city = new CityState { cityId = Slice.CityB };
            CivicRules.EnsurePillars(city, _cfg);
            Assert.AreEqual(200, AuditRules.SeizureAmount(1000, city, _cfg));
            Assert.AreEqual(0, AuditRules.SeizureAmount(0, city, _cfg));
            SetFriendly(city, PillarIds.Judge);
            Assert.AreEqual(100, AuditRules.SeizureAmount(1000, city, _cfg), "friendly judge halves the seizure");

            WorldState state = new WorldState { player = new PlayerProgress { dirtyCash = 1000, currentCityId = Slice.CityB } };
            city.auditHeat = 100;
            int seized = AuditRules.ForensicAudit(state, city, _cfg, _catalog, 96);
            Assert.AreEqual(100, seized);
            Assert.AreEqual(900, state.player.dirtyCash);
            Assert.AreEqual(30, city.auditHeat);
            Assert.IsTrue(HasLog(state, WorldEventTypes.IrsAudit, "$100 seized"));
        }

        // ------------------------------------------------------------------ 4. Front perks

        [Test]
        public void FrontPerks_IncomeBonuses_HappyHour_HouseEdge_Squeeze()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_diner", 0).success);
            CityState ash = gm.State.FindCity(Slice.Ashford);

            BusinessSiteData spurSite = _catalog.FindSite("ashford_spur");
            BusinessSiteData dinerSite = _catalog.FindSite("ashford_diner");
            BusinessState spurState = gm.State.FindBusiness("ashford_spur", out _);
            BusinessState dinerState = gm.State.FindBusiness("ashford_diner", out _);
            Assert.AreEqual(26, EconomySim.IncomeForTick(spurSite, spurState, ash, gm.State, _cfg, _catalog), "25 + 1 happy_hour");
            Assert.AreEqual(13, EconomySim.IncomeForTick(dinerSite, dinerState, ash, gm.State, _cfg, _catalog), "12 + 1 happy_hour");

            Assert.IsTrue(gm.TryBuyBusiness("redmesa_card_room", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_protection", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_vape_kiosk", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_pack_shop", 0).success);
            CityState cityB = gm.State.FindCity(Slice.CityB);
            BusinessState cardState = gm.State.FindBusiness("redmesa_card_room", out _);
            Assert.AreEqual(6, EconomySim.IncomeForTick(_catalog.FindSite("redmesa_card_room"), cardState, cityB, gm.State, _cfg, _catalog), "4 + 2 house_edge");
            BusinessState protState = gm.State.FindBusiness("redmesa_protection", out _);
            Assert.AreEqual(5, EconomySim.IncomeForTick(_catalog.FindSite("redmesa_protection"), protState, cityB, gm.State, _cfg, _catalog), "4 + 1 squeeze");
            BusinessState vapeState = gm.State.FindBusiness("redmesa_vape_kiosk", out _);
            Assert.AreEqual(2, EconomySim.IncomeForTick(_catalog.FindSite("redmesa_vape_kiosk"), vapeState, cityB, gm.State, _cfg, _catalog), "vape kiosk has no income perk");
        }

        [Test]
        public void FrontPerks_AuditDecayQualityUnitsIntegrityDirtyCapIngredientCost()
        {
            // bulk_supply needs an ingredient expensive enough for a 10% discount to show: add one to the catalog.
            _catalog.ingredients.Add(new IngredientData { id = "premium_sap", displayName = "Premium Sap", cost = 20, valueAdd = 5, potency = 20, effectId = "", liquidColor = new ColorRGBA(0.3f, 0.2f, 0.1f, 1f) });
            _catalog.sites.Add(EmpireAndLawTests.Site("ashford_store", Slice.Ashford, "store", 10));
            _catalog.FindCity(Slice.Ashford).businessSites.Add("ashford_store");

            GameManager gm = NewGame();
            CityState ash = gm.State.FindCity(Slice.Ashford);
            CityState cityB = gm.State.FindCity(Slice.CityB);

            // no_tell / green_thumb / rare_pulls / smooth_pull / clean_titles / velvet_rope / bulk_supply
            Assert.AreEqual(1f, FrontPerkRules.AuditGainMultiplier(cityB, _catalog), 1e-6f, "no motel yet");
            Assert.IsTrue(gm.TryBuyBusiness("city_b_motel", 0).success);
            Assert.AreEqual(0.8f, FrontPerkRules.AuditGainMultiplier(cityB, _catalog), 1e-6f);

            Assert.IsTrue(gm.TryBuyBusiness("ashford_grow", 0).success);
            Assert.AreEqual(0.05f, FrontPerkRules.ProductionQualityBonus(ash, _catalog), 1e-6f);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_pack_shop", 0).success);
            Assert.AreEqual(1, FrontPerkRules.ProductionUnitsBonus(ash, _catalog));
            Assert.IsTrue(gm.TryBuyBusiness("ashford_vape_kiosk", 0).success);
            Assert.AreEqual(1, FrontPerkRules.HeatDecayBonus(ash, _catalog));

            Assert.IsTrue(gm.TryBuyBusiness("redmesa_club", 0).success);
            Assert.AreEqual(100, FrontPerkRules.DirtyCapBonus(gm.State, _catalog));
            Assert.AreEqual(600, gm.DirtyCashCap(), "dirtyCap 500 + velvet_rope 100");
            gm.AddDirtyCash(1000);
            Assert.AreEqual(600, gm.State.player.dirtyCash, "clamped at the perk-extended cap");

            Assert.IsTrue(gm.TryBuyBusiness("ashford_chop_shop", 0).success);
            Assert.AreEqual(1, FrontPerkRules.IntegrityRegen(ash, _catalog));
            BusinessState spur = gm.State.FindBusiness("ashford_spur", out _);
            spur.owner = OwnerIds.Player;
            spur.integrity = 50;
            EconomySim.RegenerateIntegrity(gm.State, _cfg, _catalog);
            Assert.AreEqual(53, spur.integrity, "clean_titles restores +1 integrity per day on top of siteIntegrityRegenPerDay 2 (50 -> 52 -> 53)");
            Assert.AreEqual(100, gm.State.FindBusiness("ashford_chop_shop", out _).integrity, "capped at integrityMax");

            Assert.AreEqual(20, gm.IngredientCost("premium_sap"), "no store owned yet");
            Assert.IsTrue(gm.TryBuyBusiness("ashford_store", 0).success);
            Assert.AreEqual(18, gm.IngredientCost("premium_sap"), "bulk_supply: 20 - floor(20 * 0.10) = 18");
            gm.State.player.dirtyCash = 0;
            gm.AddCleanCash(100);
            CoreResult buy = gm.TryBuyIngredient("premium_sap", 1);
            Assert.IsTrue(buy.success, buy.error);
            Assert.AreEqual(1, gm.GetIngredientCount("premium_sap"));
            Assert.AreEqual(132, gm.State.player.cleanCash, "150 - 18 (dirty 0, so clean pays)");
        }

        // ------------------------------------------------------------------ 5. Undercover buyers + wiretaps

        [Test]
        public void Wiretap_Validation_CostDuration_And_Event()
        {
            GameManager gm = NewGame();
            Assert.IsFalse(gm.TryPlaceWiretap("nope").success, "unknown city fails");
            CoreResult poor = gm.TryPlaceWiretap(Slice.Ashford);
            Assert.IsFalse(poor.success);
            Assert.IsTrue(poor.error.Contains("insufficient clean cash"), poor.error);

            gm.AddCleanCash(200);
            CoreResult ok = gm.TryPlaceWiretap(Slice.Ashford);
            Assert.IsTrue(ok.success, ok.error);
            Assert.AreEqual(100, gm.State.player.cleanCash, "250 - 150 wiretapCost");
            CityState ash = gm.State.FindCity(Slice.Ashford);
            Assert.AreEqual(7L + 72L, ash.wiretapUntilTick, "3 days from tick 7");
            Assert.AreEqual(72L, WiretapRules.TicksRemaining(ash, 7));
            Assert.IsTrue(WiretapRules.IsActive(ash, 7));
            Assert.IsFalse(WiretapRules.IsActive(ash, 79), "expires at wiretapUntilTick");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.WiretapPlaced));
        }

        [Test]
        public void Undercover_ActiveSale_AddsAuditHeat_AndLogsEvent()
        {
            GameManager gm = NewGame();
            CityState ash = gm.State.FindCity(Slice.Ashford);
            ash.undercoverUntilTick = 30;
            Assert.IsTrue(UndercoverRules.IsActive(ash, 7));
            Assert.AreEqual(23L, UndercoverRules.TicksRemaining(ash, 7));

            Assert.IsTrue(gm.AddProductUnits("herb", 1.0f, null, 1).success);
            BottleStock unit;
            Assert.IsTrue(gm.TryTakeBottle(out unit).success);
            SaleResult first = gm.Sell(unit.ToMixedBatch());
            Assert.IsTrue(first.success, first.error);
            Assert.AreEqual(15, ash.auditHeat, "undercover sale adds auditUndercoverGain 15");
            Assert.AreEqual(0L, ash.undercoverUntilTick, "buyer consumed by the sale");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.UndercoverBuyer, "audit heat +15"));

            Assert.IsTrue(gm.AddProductUnits("herb", 1.0f, null, 1).success);
            Assert.IsTrue(gm.TryTakeBottle(out unit).success);
            SaleResult second = gm.Sell(unit.ToMixedBatch());
            Assert.IsTrue(second.success, second.error);
            Assert.AreEqual(15, ash.auditHeat, "no second buyer -> no extra audit heat");
        }

        [Test]
        public void Undercover_Roll_Deterministic_And_WiretapSuppresses()
        {
            BalanceConfig sure = QuietConfig();
            sure.undercoverChancePerMille = 1000; // always hits on a rollover

            GameManager noTap = NewGame(sure);
            Assert.IsTrue(noTap.TryBuyBusiness("ashford_spur", 0).success);
            AdvanceToRollover(noTap); // tick 24
            CityState ashNoTap = noTap.State.FindCity(Slice.Ashford);
            Assert.AreEqual(24L + sure.undercoverDurationTicks, ashNoTap.undercoverUntilTick, "buyer active for 24 ticks");

            GameManager tapped = NewGame(sure);
            Assert.IsTrue(tapped.TryBuyBusiness("ashford_spur", 0).success);
            tapped.AddCleanCash(200);
            Assert.IsTrue(tapped.TryPlaceWiretap(Slice.Ashford).success);
            AdvanceToRollover(tapped); // tick 24
            CityState ashTapped = tapped.State.FindCity(Slice.Ashford);
            Assert.AreEqual(0L, ashTapped.undercoverUntilTick, "wiretap suppressed the buyer");
            Assert.IsTrue(HasLog(tapped.State, WorldEventTypes.UndercoverBuyer, "wiretap flagged"), "the wiretap reveals the buyer");

            // While a wiretap is active, an already-active buyer's sale carries no audit-heat penalty.
            ashTapped.undercoverUntilTick = 100;
            ashTapped.wiretapUntilTick = 100;
            int auditBefore = ashTapped.auditHeat;
            Assert.IsTrue(tapped.AddProductUnits("herb", 1.0f, null, 1).success);
            BottleStock unit;
            Assert.IsTrue(tapped.TryTakeBottle(out unit).success);
            Assert.IsTrue(tapped.Sell(unit.ToMixedBatch()).success);
            Assert.AreEqual(auditBefore, ashTapped.auditHeat, "wiretap suppresses the undercover penalty");

            // Chance 0 never activates.
            BalanceConfig never = QuietConfig();
            never.undercoverChancePerMille = 0;
            GameManager none = NewGame(never);
            Assert.IsTrue(none.TryBuyBusiness("ashford_spur", 0).success);
            AdvanceToRollover(none);
            Assert.AreEqual(0, UndercoverRules.RollAtRollover(none.State, never, _catalog, 48), "chance 0 -> no buyer");
        }

        // ------------------------------------------------------------------ 6/7. Lieutenants

        [Test]
        public void Lieutenants_Roster_IsDeterministic_26_ArchetypesRoundRobin()
        {
            List<LieutenantState> a = LieutenantRules.GenerateRoster(1, _cfg);
            List<LieutenantState> b = LieutenantRules.GenerateRoster(1, _cfg);
            Assert.AreEqual(26, a.Count);
            string[] archetypes = { LieutenantArchetypes.Bookkeeper, LieutenantArchetypes.Enforcer, LieutenantArchetypes.Connector, LieutenantArchetypes.Chemist, LieutenantArchetypes.Driver, LieutenantArchetypes.Muscle };
            int[] wages = { 40, 45, 35, 50, 30, 35 };
            for (int i = 0; i < 26; i++)
            {
                string expectedId = "lt_" + (i + 1 < 10 ? "0" + (i + 1) : (i + 1).ToString());
                Assert.AreEqual(expectedId, a[i].id, "id order");
                Assert.AreEqual(archetypes[i % 6], a[i].archetypeId, "archetype round-robin at " + i);
                Assert.AreEqual(wages[i % 6], a[i].wagePerDay, "wage by archetype at " + i);
                Assert.AreEqual(a[i].name, b[i].name, "deterministic name at " + i);
                Assert.IsTrue(!string.IsNullOrEmpty(a[i].name), "name at " + i);
                Assert.AreEqual(LieutenantStatuses.Unassigned, a[i].status);
                Assert.AreEqual("", a[i].cityId);
                Assert.AreEqual(60, a[i].morale);
                Assert.AreEqual(60, a[i].loyalty);
                Assert.AreEqual(0, a[i].grudge);
            }
            Assert.AreEqual("lt_01", a[0].id);
            Assert.AreEqual(LieutenantArchetypes.Bookkeeper, a[0].archetypeId);
            Assert.AreEqual(LieutenantArchetypes.Enforcer, a[1].archetypeId);
            Assert.AreEqual(LieutenantArchetypes.Connector, a[2].archetypeId);
            Assert.AreEqual(LieutenantArchetypes.Chemist, a[3].archetypeId);
            Assert.AreEqual(LieutenantArchetypes.Driver, a[4].archetypeId);
            Assert.AreEqual(LieutenantArchetypes.Muscle, a[5].archetypeId);
            Assert.AreEqual(LieutenantArchetypes.Bookkeeper, a[24].archetypeId, "lt_25 bookkeeper");
            Assert.AreEqual(LieutenantArchetypes.Enforcer, a[25].archetypeId, "lt_26 enforcer");

            GameManager gm = NewGame();
            Assert.AreEqual(26, gm.State.player.lieutenants.Count, "NewGame seeds the full roster");
            Assert.AreEqual(0, gm.ActiveLieutenantCount());
        }

        [Test]
        public void Lieutenants_Hire_Dismiss_Pay()
        {
            GameManager gm = NewGame();
            Assert.IsFalse(gm.TryHireLieutenant("lt_99", Slice.Ashford).success, "unknown lieutenant");
            Assert.IsFalse(gm.TryHireLieutenant("lt_01", "nope").success, "unknown city");
            CoreResult hire = gm.TryHireLieutenant("lt_01", Slice.Ashford);
            Assert.IsTrue(hire.success, hire.error);
            LieutenantState lt = gm.FindLieutenant("lt_01");
            Assert.AreEqual(LieutenantStatuses.Active, lt.status);
            Assert.AreEqual(Slice.Ashford, lt.cityId);
            Assert.AreEqual(1, gm.ActiveLieutenantCount());
            Assert.AreEqual(40, gm.LieutenantWagesDue());
            Assert.IsFalse(gm.TryHireLieutenant("lt_01", Slice.Ashford).success, "already active");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.LieutenantHired));

            CoreResult pay = gm.TryPayLieutenant("lt_01");
            Assert.IsTrue(pay.success, pay.error);
            Assert.AreEqual(10, gm.State.player.cleanCash, "50 - 40 wage");
            Assert.AreEqual(62, lt.morale, "morale +2");
            Assert.AreEqual(61, lt.loyalty, "loyalty +1");
            Assert.IsFalse(gm.TryPayLieutenant("lt_01").success, "only $10 clean left");

            CoreResult dismiss = gm.TryDismissLieutenant("lt_01");
            Assert.IsTrue(dismiss.success, dismiss.error);
            Assert.AreEqual(LieutenantStatuses.Unassigned, lt.status);
            Assert.AreEqual("", lt.cityId);
            Assert.AreEqual(0, gm.ActiveLieutenantCount());
            Assert.IsFalse(gm.TryDismissLieutenant("lt_01").success, "not active");
        }

        [Test]
        public void Lieutenant_Rollover_UnpaidThenPaid_MoraleLoyaltyGrudge()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryHireLieutenant("lt_01", Slice.Ashford).success); // wage 40
            Assert.IsTrue(gm.TryHireLieutenant("lt_02", Slice.Ashford).success); // wage 45
            Assert.AreEqual(85, gm.LieutenantWagesDue());

            AdvanceToRollover(gm); // tick 24: clean 50 < 85 -> unpaid
            Assert.AreEqual(50, gm.State.player.cleanCash, "unpaid: no cash moves");
            Assert.AreEqual(50, gm.FindLieutenant("lt_01").morale, "60 - 10");
            Assert.AreEqual(55, gm.FindLieutenant("lt_01").loyalty, "60 - 5");
            Assert.AreEqual(10, gm.FindLieutenant("lt_01").grudge, "0 + 10");
            Assert.AreEqual(50, gm.FindLieutenant("lt_02").morale);

            gm.AddCleanCash(200); // 250
            gm.AdvanceTicks(24); // tick 48 rollover: paid
            Assert.AreEqual(165, gm.State.player.cleanCash, "250 - 85");
            Assert.AreEqual(52, gm.FindLieutenant("lt_01").morale, "50 + 2");
            Assert.AreEqual(56, gm.FindLieutenant("lt_01").loyalty, "55 + 1");
            Assert.AreEqual(9, gm.FindLieutenant("lt_01").grudge, "10 - 1");
            Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford));
        }

        private static int BetrayalKindFor(string lieutenantId, long tick)
        {
            DeterministicRng rng = DeterministicRng.Create(lieutenantId, tick, RngSalts.LieutenantBetrayal);
            rng.NextInt(1000);
            return rng.NextInt(3);
        }

        private static string FindIdForKind(int wantedKind, long tick)
        {
            for (int i = 1; i <= 26; i++)
            {
                string id = "lt_" + (i < 10 ? "0" + i : i.ToString());
                if (BetrayalKindFor(id, tick) == wantedKind) return id;
            }
            return "";
        }

        [Test]
        public void Lieutenant_Betrayal_Kinds_AreDeterministic_AndLogged()
        {
            BalanceConfig cfg = QuietConfig();
            cfg.lieutenantBetrayalChancePerMille = 1000;
            cfg.lieutenantQuitChancePerMille = 0;
            const long tick = 24;

            for (int kind = 0; kind < 3; kind++)
            {
                string id = FindIdForKind(kind, tick);
                Assert.IsTrue(id != "", "no lieutenant id rolls kind " + kind + " at tick 24");
                GameManager gm = NewGame(cfg);
                Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
                Assert.IsTrue(gm.TryHireLieutenant(id, Slice.Ashford).success);
                LieutenantState lt = gm.FindLieutenant(id);
                lt.morale = 10; // below 25
                gm.AddDirtyCash(100);
                BottleStocks.Add(gm.State.FindCity(Slice.Ashford).crate, "herb", 100, 2);
                BusinessState spur = gm.State.FindBusiness("ashford_spur", out _);

                // The wage is paid first (clean 50 >= lt wage), then the betrayal roll fires.
                LieutenantRolloverReport report = LieutenantRules.ProcessDailyRollover(gm.State, cfg, _catalog, tick);
                Assert.AreEqual(1, report.betrayedIds.Count, "one betrayal for kind " + kind);
                Assert.AreEqual(id, report.betrayedIds[0]);
                Assert.AreEqual(LieutenantStatuses.Betrayed, lt.status);
                Assert.IsTrue(HasLog(gm.State, WorldEventTypes.LieutenantBetrayed, "betrayed you"), "event for kind " + kind);
                if (kind == 0)
                {
                    Assert.AreEqual(85, gm.State.player.dirtyCash, "steals floor(100 * 0.15) = 15");
                    Assert.AreEqual(2, gm.CrateBottleCount(Slice.Ashford));
                }
                else if (kind == 1)
                {
                    Assert.AreEqual(100, gm.State.player.dirtyCash);
                    Assert.AreEqual(0, gm.CrateBottleCount(Slice.Ashford), "steals up to 2 crate units");
                }
                else
                {
                    Assert.AreEqual(100, gm.State.player.dirtyCash);
                    Assert.AreEqual(2, gm.CrateBottleCount(Slice.Ashford));
                    Assert.AreEqual(90, spur.integrity, "knocks 10 integrity off an owned site");
                }
            }
        }

        [Test]
        public void Lieutenant_Quit_WhenBetrayalChanceZero_AndRehireRules()
        {
            BalanceConfig cfg = QuietConfig();
            cfg.lieutenantBetrayalChancePerMille = 0;
            cfg.lieutenantQuitChancePerMille = 1000;
            GameManager gm = NewGame(cfg);
            Assert.IsTrue(gm.TryHireLieutenant("lt_01", Slice.Ashford).success);
            gm.FindLieutenant("lt_01").morale = 10;
            LieutenantRolloverReport report = LieutenantRules.ProcessDailyRollover(gm.State, cfg, _catalog, 24);
            Assert.AreEqual(0, report.betrayedIds.Count);
            Assert.AreEqual(1, report.quitIds.Count);
            Assert.AreEqual(LieutenantStatuses.Quit, gm.FindLieutenant("lt_01").status);
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.LieutenantQuit, "quit"));

            // A quitter can be rehired (morale reset to at least start morale); a betrayer cannot.
            Assert.IsTrue(gm.TryHireLieutenant("lt_01", Slice.Ashford).success, "rehire a quitter");
            Assert.AreEqual(60, gm.FindLieutenant("lt_01").morale);
            gm.FindLieutenant("lt_01").status = LieutenantStatuses.Betrayed;
            CoreResult rehire = gm.TryHireLieutenant("lt_01", Slice.Ashford);
            Assert.IsFalse(rehire.success);
            Assert.IsTrue(rehire.error.Contains("betrayed"), rehire.error);

            // High morale: no roll even at 1000 per mille.
            GameManager calm = NewGame(cfg);
            Assert.IsTrue(calm.TryHireLieutenant("lt_02", Slice.Ashford).success);
            LieutenantRolloverReport calmReport = LieutenantRules.ProcessDailyRollover(calm.State, cfg, _catalog, 24);
            Assert.AreEqual(0, calmReport.quitIds.Count, "morale 62 is above the 25 threshold");
            Assert.AreEqual(0, calmReport.betrayedIds.Count);
        }

        [Test]
        public void Lieutenant_Passives_ConnectorSale_And_ChemistQuality_And_BookkeeperLaunder()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.AddProductUnits("herb", 1.0f, null, 1).success);
            BottleStock unit;
            Assert.IsTrue(gm.TryTakeBottle(out unit).success);
            SaleResult plain = gm.Sell(unit.ToMixedBatch());
            Assert.IsTrue(plain.success, plain.error);
            Assert.AreEqual(24, plain.price, "24 herb at day phase 1.0, no connector");

            Assert.IsTrue(gm.TryHireLieutenant("lt_03", Slice.Ashford).success); // connector
            Assert.IsTrue(gm.AddProductUnits("herb", 1.0f, null, 1).success);
            Assert.IsTrue(gm.TryTakeBottle(out unit).success);
            SaleResult boosted = gm.Sell(unit.ToMixedBatch());
            Assert.IsTrue(boosted.success, boosted.error);
            Assert.AreEqual(24, boosted.basePrice);
            Assert.AreEqual(25, boosted.price, "24 + 5% connector = 25");

            // Chemist: +0.05 production quality in their city.
            Assert.IsTrue(gm.TryBuyBusiness("ashford_grow", 0).success);
            Assert.IsTrue(gm.TryRecruitWorker("rosa").success);
            Assert.IsTrue(gm.TryAssignUnderling("rosa", Slice.Ashford).success);
            Assert.IsTrue(gm.TryHireLieutenant("lt_04", Slice.Ashford).success); // chemist
            AdvanceToRollover(gm);
            Assert.AreEqual(120, gm.GetCrate(Slice.Ashford)[0].qualityPercent, "0.95 + 0.15 trait + 0.05 perk + 0.05 chemist = 1.20");

            // Bookkeeper: +20% laundering capacity (the Spur's 250 -> 300).
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
            Assert.AreEqual(250, LaunderRules.DailyCapacity(gm.State, _catalog, _cfg), "no bookkeeper yet");
            Assert.IsTrue(gm.TryHireLieutenant("lt_01", Slice.Ashford).success); // bookkeeper
            Assert.AreEqual(300, LaunderRules.DailyCapacity(gm.State, _catalog, _cfg), "250 + 20%");
            Assert.AreEqual(250, LaunderRules.DailyCapacity(gm.State, _catalog), "no cfg -> no bonus");
        }

        [Test]
        public void Lieutenant_Passives_Driver_Enforcer_Muscle()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryHireLieutenant("lt_05", Slice.Ashford).success); // driver (convoy from-city is Ashford)
            Assert.AreEqual(0.10f, LieutenantRules.DriverRiskReduction(gm.State, Slice.Ashford, _cfg), 1e-6f);
            float baseChance = WeighStationRules.InspectionChance(gm.State, _cfg, Slice.Ashford, Slice.CityB, 20);
            Assert.AreEqual(0.15f, baseChance, 1e-5f, "0.25 - driver 0.10");
            Assert.AreEqual(0.25f, WeighStationRules.InspectionChance(NewGame().State, _cfg, Slice.Ashford, Slice.CityB, 20), 1e-5f, "no driver -> 0.25");

            // Enforcer (2) + muscle (1) blunt the scheduled raid: 5 - 3 = 2 integrity.
            Assert.IsTrue(gm.TryBuyBusiness("redmesa_card_room", 0).success);
            BusinessState site = gm.State.FindBusiness("redmesa_card_room", out _);
            Assert.IsTrue(gm.TryHireLieutenant("lt_02", Slice.CityB).success); // enforcer
            Assert.IsTrue(gm.TryHireLieutenant("lt_06", Slice.CityB).success); // muscle
            Assert.AreEqual(2, LieutenantRules.EnforcerRaidReduction(gm.State, Slice.CityB, _cfg));
            Assert.AreEqual(1, LieutenantRules.MuscleRaidReduction(gm.State, Slice.CityB, _cfg));
            Assert.AreEqual(1, RivalRules.ProcessRollover(gm.State, _cfg, _catalog, 48), "day 3 rollover raid");
            Assert.AreEqual(98, site.integrity, "100 - (5 - 2 - 1)");

            GameManager bare = NewGame();
            Assert.IsTrue(bare.TryBuyBusiness("redmesa_card_room", 0).success);
            BusinessState bareSite = bare.State.FindBusiness("redmesa_card_room", out _);
            RivalRules.ProcessRollover(bare.State, _cfg, _catalog, 48);
            Assert.AreEqual(95, bareSite.integrity, "no lieutenants: 100 - 5");
        }

        // ------------------------------------------------------------------ 8/9. Legend batches + mutation chemistry

        [Test]
        public void LegendGreen_Threshold_Flag_And_Pricing()
        {
            ProductData legend = _catalog.FindProduct("legend_green");
            Assert.IsNotNull(legend);
            Assert.IsTrue(legend.legendCapable);
            Assert.AreEqual(140, legend.baseValue);

            MixResult below = MixCalculator.EvaluateAtTick(new MixedBatch("legend_green", null, 1.24f), _cfg, _catalog, 12);
            Assert.IsTrue(below.valid, below.error);
            Assert.IsFalse(below.isLegend, "1.24 stays below legendThreshold 1.25");
            Assert.AreEqual(1f, below.legendMultiplier, 1e-6f);
            Assert.AreEqual(174, below.price, "round(140 * 1.24) = 174");

            MixResult at = MixCalculator.EvaluateAtTick(new MixedBatch("legend_green", null, 1.25f), _cfg, _catalog, 12);
            Assert.IsTrue(at.valid, at.error);
            Assert.IsTrue(at.isLegend, "1.25 is a Legend batch");
            Assert.AreEqual(1.25f, at.legendMultiplier, 1e-6f);
            Assert.AreEqual(219, at.price, "140 * 1.25 * 1.25 = 218.75 -> 219");

            MixResult over = MixCalculator.EvaluateAtTick(new MixedBatch("legend_green", null, 1.51f), _cfg, _catalog, 12);
            Assert.IsFalse(over.valid, "legend quality caps at maxLegendQuality 1.5");

            MixResult herbHigh = MixCalculator.EvaluateAtTick(new MixedBatch("herb", null, 1.3f), _cfg, _catalog, 12);
            Assert.IsFalse(herbHigh.valid, "non-legend harvest product stays capped at 1.2");

            GameManager gm = NewGame();
            CoreResult add = gm.AddProductUnits("legend_green", 1.3f, null, 1);
            Assert.IsTrue(add.success, add.error);
            Assert.AreEqual(1, gm.BottleCountOf("legend_green", 1.3f), "130% stored");
            BottleStock unit;
            Assert.IsTrue(gm.TryTakeBottle(out unit).success);
            Assert.AreEqual(130, unit.qualityPercent);
            SaleResult sale = gm.Sell(unit.ToMixedBatch());
            Assert.IsTrue(sale.success, sale.error);
            Assert.IsTrue(sale.isLegend, "Sell carries the Legend flag");
            Assert.AreEqual(sale.basePrice, sale.price, "market neutral in a fresh game");
            CoreResult tooHigh = gm.AddProductUnits("legend_green", 1.6f, null, 1);
            Assert.IsFalse(tooHigh.success);
            Assert.IsTrue(tooHigh.error.Contains("(0, 1.5]"), tooHigh.error);
        }

        [Test]
        public void LegendGreen_AcceptsFourIngredients_BottleCapRaisedTo4()
        {
            // L6 decision: BalanceConfig.maxIngredientsPerBottle raised 3 -> 4 so legend_green's
            // ProductData.maxIngredients 4 is effective; per-product caps still bind below it.
            Assert.AreEqual(4, _cfg.maxIngredientsPerBottle);
            Assert.AreEqual(4, _catalog.FindProduct("legend_green").maxIngredients);
            string[] four = { "blue_lotus", "ghost_pepper", "copper_sulfate", "honey_resin" };
            MixResult mix = MixCalculator.EvaluateAtTick(new MixedBatch("legend_green", four, 1.25f), _cfg, _catalog, 12);
            Assert.IsTrue(mix.valid, mix.error);
            Assert.AreEqual(4, mix.ingredientCount);
            Assert.IsTrue(mix.isLegend);
            // bourbon's own maxIngredients 3 still caps it at three mix-ins.
            MixResult bourbon4 = MixCalculator.EvaluateAtTick(new MixedBatch(Slice.ProductBourbon, four, 1.0f), _cfg, _catalog, 12);
            Assert.IsFalse(bourbon4.valid, "bourbon is still capped by its ProductData.maxIngredients 3");
            Assert.IsTrue(bourbon4.error.Contains("4 > 3"), bourbon4.error);

            GameManager gm = NewGame();
            CoreResult add = gm.AddProductUnits("legend_green", 1.25f, four, 1);
            Assert.IsTrue(add.success, add.error);
            Assert.AreEqual(1, gm.BottleCountOf("legend_green", 1.25f, four));
        }

        [Test]
        public void MutationChemistry_ResolvesWiredAndDreamy_WithCraze()
        {
            // flaming (chili_honey 55) + ghost_pepper 50 -> wired, craze 0.25
            MixResult wired = MixCalculator.EvaluateAtTick(new MixedBatch("bourbon", new[] { "chili_honey", "ghost_pepper" }, 1.0f), _cfg, _catalog, 12);
            Assert.IsTrue(wired.valid, wired.error);
            Assert.AreEqual("flaming", wired.dominantEffectId);
            Assert.AreEqual("wired", wired.mutationEffectId);
            Assert.AreEqual("wired", wired.resolvedEffectId);
            Assert.AreEqual(0.25f, wired.crazeWeight, 1e-6f);

            // hoppy (pickle_juice 60) + blue_lotus 45 -> dreamy, craze 0.20
            MixResult hoppyDreamy = MixCalculator.EvaluateAtTick(new MixedBatch("bourbon", new[] { "pickle_juice", "blue_lotus" }, 1.0f), _cfg, _catalog, 12);
            Assert.IsTrue(hoppyDreamy.valid, hoppyDreamy.error);
            Assert.AreEqual("hoppy", hoppyDreamy.dominantEffectId);
            Assert.AreEqual("dreamy", hoppyDreamy.mutationEffectId);
            Assert.AreEqual(0.20f, hoppyDreamy.crazeWeight, 1e-6f);

            // munchies (bloom_tonic 70) + mushroom_cap 35 -> dreamy, craze 0.25
            MixResult munchiesDreamy = MixCalculator.EvaluateAtTick(new MixedBatch("bourbon", new[] { "bloom_tonic", "mushroom_cap" }, 1.0f), _cfg, _catalog, 12);
            Assert.IsTrue(munchiesDreamy.valid, munchiesDreamy.error);
            Assert.AreEqual("munchies", munchiesDreamy.dominantEffectId);
            Assert.AreEqual("dreamy", munchiesDreamy.mutationEffectId);
            Assert.AreEqual(0.25f, munchiesDreamy.crazeWeight, 1e-6f);

            // No trigger ingredient -> no mutation, resolved = dominant.
            MixResult plain = MixCalculator.EvaluateAtTick(new MixedBatch("bourbon", new[] { "chili_honey" }, 1.0f), _cfg, _catalog, 12);
            Assert.AreEqual("", plain.mutationEffectId);
            Assert.AreEqual("flaming", plain.resolvedEffectId);
            Assert.AreEqual(0f, plain.crazeWeight, 1e-6f);

            // The list-based overload (no catalog) never mutates.
            MixResult listOnly = MixCalculator.Evaluate(new MixedBatch("bourbon", new[] { "chili_honey", "ghost_pepper" }, 1.0f), _cfg, _catalog.products, _catalog.ingredients, 1.0f);
            Assert.AreEqual("", listOnly.mutationEffectId);
            Assert.AreEqual("flaming", listOnly.resolvedEffectId);

            Assert.IsNotNull(_catalog.FindMutationRule("flaming", "ghost_pepper"));
            Assert.IsNull(_catalog.FindMutationRule("flaming", "blue_lotus"));
            for (int i = 0; i < _catalog.mutationRules.Count; i++)
            {
                MutationRuleData rule = _catalog.mutationRules[i];
                Assert.IsNotNull(_catalog.FindEffect(rule.baseEffectId), "rule base effect exists");
                Assert.IsNotNull(_catalog.FindEffect(rule.resultingEffectId), "rule result effect exists");
                Assert.IsNotNull(_catalog.FindIngredient(rule.ingredientId), "rule ingredient exists");
            }
        }

        [Test]
        public void NewIngredientsAndEffects_AreInTheCatalog()
        {
            string[] ids = { "blue_lotus", "ghost_pepper", "copper_sulfate", "honey_resin", "mushroom_cap" };
            for (int i = 0; i < ids.Length; i++)
            {
                IngredientData ing = _catalog.FindIngredient(ids[i]);
                Assert.IsNotNull(ing, ids[i]);
                Assert.IsTrue(ing.cost > 0 && ing.valueAdd > 0 && ing.potency > 0, ids[i] + " numbers");
                Assert.IsNotNull(_catalog.FindEffect(ing.effectId), ids[i] + " effect exists");
            }
            Assert.IsNotNull(_catalog.FindEffect("dreamy"));
            Assert.IsNotNull(_catalog.FindEffect("wired"));
            // The top-potency ingredient of each base effect is unchanged.
            Assert.AreEqual("hot_sauce", TopPotency("big_head"));
            Assert.AreEqual("energy_drink", TopPotency("neon_glow"));
            Assert.AreEqual("pickle_juice", TopPotency("hoppy"));
            Assert.AreEqual("bloom_tonic", TopPotency("munchies"));
            Assert.AreEqual("chili_honey", TopPotency("flaming"));
        }

        private string TopPotency(string effectId)
        {
            IngredientData best = null;
            for (int i = 0; i < _catalog.ingredients.Count; i++)
            {
                IngredientData ing = _catalog.ingredients[i];
                if (ing.effectId != effectId) continue;
                if (best == null || ing.potency > best.potency) best = ing;
            }
            return best != null ? best.id : "";
        }

        // ------------------------------------------------------------------ 9. Regional market

        [Test]
        public void Market_SeededNeutral_WalksOnlyWithAFront_StaysInBand_Deterministic()
        {
            GameManager fresh = NewGame();
            for (int ci = 0; ci < fresh.State.cities.Count; ci++)
            {
                CityState city = fresh.State.cities[ci];
                Assert.AreEqual(_catalog.products.Count, city.marketDemand.Count, "one demand entry per product in " + city.cityId);
                for (int d = 0; d < city.marketDemand.Count; d++) Assert.AreEqual(1f, city.marketDemand[d].modifier, 1e-6f);
            }
            Assert.AreEqual(1f, fresh.MarketModifier(Slice.CityB, "herb"), 1e-6f);

            // No fronts -> nothing moves.
            Assert.AreEqual(0, MarketRules.Tick(fresh.State, _cfg, _catalog, 24));
            Assert.AreEqual(1f, fresh.MarketModifier(Slice.CityB, "herb"), 1e-6f);

            // A scheme front in city_b moves city_b's market only.
            GameManager a = NewGame();
            GameManager b = NewGame();
            Assert.IsTrue(a.TryBuyBusiness("redmesa_card_room", 0).success);
            Assert.IsTrue(b.TryBuyBusiness("redmesa_card_room", 0).success);
            Assert.AreEqual(1, MarketRules.Tick(a.State, _cfg, _catalog, 24));
            Assert.AreEqual(1, MarketRules.Tick(b.State, _cfg, _catalog, 24));
            Assert.AreEqual(1f, a.MarketModifier(Slice.Ashford, "herb"), 1e-6f, "Ashford has no front -> neutral");
            bool moved = false;
            for (int i = 0; i < _catalog.products.Count; i++)
            {
                string productId = _catalog.products[i].id;
                float ma = a.MarketModifier(Slice.CityB, productId);
                float mb = b.MarketModifier(Slice.CityB, productId);
                Assert.AreEqual(ma, mb, 1e-6f, "deterministic modifier for " + productId);
                Assert.IsTrue(ma >= _cfg.marketMinModifier && ma <= _cfg.marketMaxModifier, productId + " within 0.75..1.30");
                if (System.Math.Abs(ma - 1f) > 1e-4f) moved = true;
            }
            Assert.IsTrue(moved, "at least one product's demand moved after a day");

            // Long run stays in band.
            for (long day = 2; day <= 200; day++)
            {
                MarketRules.Tick(a.State, _cfg, _catalog, day * 24);
                for (int i = 0; i < _catalog.products.Count; i++)
                {
                    float m = a.MarketModifier(Slice.CityB, _catalog.products[i].id);
                    Assert.IsTrue(m >= _cfg.marketMinModifier && m <= _cfg.marketMaxModifier, "day " + day + " " + _catalog.products[i].id + " = " + m);
                }
            }
        }

        [Test]
        public void Market_Modifier_ScalesSalePrice_AndCarriesOnResult()
        {
            GameManager gm = NewGame();
            CityState ash = gm.State.FindCity(Slice.Ashford);
            for (int i = 0; i < ash.marketDemand.Count; i++)
            {
                if (ash.marketDemand[i].productId == "herb") ash.marketDemand[i].modifier = 1.20f;
            }
            Assert.IsTrue(gm.AddProductUnits("herb", 1.0f, null, 1).success);
            BottleStock unit;
            Assert.IsTrue(gm.TryTakeBottle(out unit).success);
            SaleResult sale = gm.Sell(unit.ToMixedBatch());
            Assert.IsTrue(sale.success, sale.error);
            Assert.AreEqual(24, sale.basePrice, "MixCalculator day price 24");
            Assert.AreEqual(1.20f, sale.marketModifier, 1e-6f);
            Assert.AreEqual(29, sale.price, "round(24 * 1.20) = 29");
            Assert.AreEqual(29, gm.State.player.dirtyCash);
            Assert.AreEqual(29, MarketRules.AdjustedPrice(24, 1.20f));
            Assert.AreEqual(24, MarketRules.AdjustedPrice(24, 1f));
            Assert.AreEqual(0, MarketRules.AdjustedPrice(0, 1.2f));
        }

        // ------------------------------------------------------------------ 10/13. Convoys + weigh stations

        [Test]
        public void Convoy_Dispatch_Validation_And_Arrival()
        {
            GameManager gm = NewGame();
            Assert.IsFalse(gm.TryDispatchConvoy("nope", Slice.CityB, "parts", 1).success, "unknown city");
            Assert.IsFalse(gm.TryDispatchConvoy(Slice.Ashford, Slice.Ashford, "parts", 1).success, "same city");
            Assert.IsFalse(gm.TryDispatchConvoy(Slice.Ashford, Slice.CityB, "nope", 1).success, "unknown product");
            Assert.IsFalse(gm.TryDispatchConvoy(Slice.Ashford, Slice.CityB, "parts", 0).success, "units 0");
            Assert.IsFalse(gm.TryDispatchConvoy(Slice.Ashford, Slice.CityB, "parts", 1).success, "empty crate");

            Assert.AreEqual(2, ConvoyRules.RouteDistance(_catalog, Slice.Ashford, "millport"), "ashford -> city_b -> millport");
            Assert.AreEqual(4, ConvoyRules.TravelTicks(_catalog, _cfg, Slice.Ashford, "millport"), "graph distance 2 hops * travelTicks 2");
            Assert.AreEqual(2, ConvoyRules.TravelTicks(_catalog, _cfg, Slice.Ashford, Slice.CityB), "route travelTicks");

            // Remove the weigh station so the arrival roll has zero risk.
            _catalog.FindRoute(Slice.Ashford, Slice.CityB).weighStations.Clear();
            BottleStocks.Add(gm.State.FindCity(Slice.Ashford).crate, "parts", 100, 4);
            CoreResult dispatch = gm.TryDispatchConvoy(Slice.Ashford, Slice.CityB, "parts", 4);
            Assert.IsTrue(dispatch.success, dispatch.error);
            Assert.AreEqual(1, gm.Convoys.Count);
            ConvoyState convoy = gm.Convoys[0];
            Assert.AreEqual("convoy_1", convoy.id);
            Assert.AreEqual("parts", convoy.productId);
            Assert.AreEqual(4, convoy.units);
            Assert.AreEqual(Slice.Ashford, convoy.fromCityId);
            Assert.AreEqual(Slice.CityB, convoy.toCityId);
            Assert.AreEqual(7L, convoy.departTick);
            Assert.AreEqual(9L, convoy.arriveTick, "2 travel ticks");
            Assert.AreEqual(ConvoyStatuses.EnRoute, convoy.status);
            Assert.AreEqual(0, ConvoyRules.UnitsOf(gm.State.FindCity(Slice.Ashford).crate, "parts"), "units left the source crate");

            gm.AdvanceTick(); // tick 8: still en route
            Assert.AreEqual(ConvoyStatuses.EnRoute, convoy.status);
            gm.AdvanceTick(); // tick 9: arrives
            Assert.AreEqual(ConvoyStatuses.Arrived, convoy.status);
            Assert.AreEqual(4, ConvoyRules.UnitsOf(gm.State.FindCity(Slice.CityB).crate, "parts"));
            Assert.AreEqual(100, gm.State.FindCity(Slice.CityB).crate[0].qualityPercent, "standard quality");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.ConvoyArrived));
            gm.AdvanceTicks(5);
            Assert.AreEqual(4, ConvoyRules.UnitsOf(gm.State.FindCity(Slice.CityB).crate, "parts"), "an arrived convoy never re-delivers");
        }

        [Test]
        public void Convoy_Interception_LosesFraction_AndLogsEvent()
        {
            GameManager gm = NewGame();
            RouteData route = _catalog.FindRoute(Slice.Ashford, Slice.CityB);
            route.baseInterdictionRisk = 1.0f;
            route.weighStations.Clear();
            Assert.AreEqual(1f, ConvoyRules.RouteRisk(_catalog, _cfg, Slice.Ashford, Slice.CityB), 1e-6f);
            BottleStocks.Add(gm.State.FindCity(Slice.Ashford).crate, "herb", 100, 5);
            Assert.IsTrue(gm.TryDispatchConvoy(Slice.Ashford, Slice.CityB, "herb", 5).success);
            gm.AdvanceTicks(2);
            ConvoyState convoy = gm.Convoys[0];
            Assert.AreEqual(ConvoyStatuses.Intercepted, convoy.status);
            Assert.AreEqual(3, ConvoyRules.UnitsOf(gm.State.FindCity(Slice.CityB).crate, "herb"), "lost floor(5 * 0.5) = 2, delivered 3");
            Assert.AreEqual(0, ConvoyRules.UnitsOf(gm.State.FindCity(Slice.Ashford).crate, "herb"));
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.ConvoyIntercepted, "lost 2 of 5"));
        }

        [Test]
        public void WeighStation_Inspection_PaysFine_WiretapAndDriverReduceChance()
        {
            BalanceConfig cfg = QuietConfig();
            cfg.weighStationInspectionChance = 1.0f;
            cfg.weighStationRiskPerCheck = 0f; // inspection without the interception roll
            GameManager gm = NewGame(cfg);
            gm.AddDirtyCash(40);
            BottleStocks.Add(gm.State.FindCity(Slice.Ashford).crate, "herb", 100, 2);
            Assert.IsTrue(gm.TryDispatchConvoy(Slice.Ashford, Slice.CityB, "herb", 2).success);
            gm.AdvanceTicks(2);
            ConvoyState convoy = gm.Convoys[0];
            Assert.AreEqual(ConvoyStatuses.Arrived, convoy.status);
            Assert.AreEqual(15, gm.State.player.dirtyCash, "40 - 25 weighStationFine");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.WeighStationInspection, "fine $25"));
            Assert.AreEqual(2, ConvoyRules.UnitsOf(gm.State.FindCity(Slice.CityB).crate, "herb"));

            // Partial cash: the fine is clamped to the available dirty cash.
            GameManager broke = NewGame(cfg);
            broke.AddDirtyCash(10);
            BottleStocks.Add(broke.State.FindCity(Slice.Ashford).crate, "herb", 100, 1);
            Assert.IsTrue(broke.TryDispatchConvoy(Slice.Ashford, Slice.CityB, "herb", 1).success);
            broke.AdvanceTicks(2);
            Assert.AreEqual(0, broke.State.player.dirtyCash, "pays the $10 available");
            Assert.IsTrue(HasLog(broke.State, WorldEventTypes.WeighStationInspection, "fine $10"), "partial fine is logged");

            // No cash at all: the inspection still lands, the fine is unpaid and logged.
            GameManager zero = NewGame(cfg);
            BottleStocks.Add(zero.State.FindCity(Slice.Ashford).crate, "herb", 100, 1);
            Assert.IsTrue(zero.TryDispatchConvoy(Slice.Ashford, Slice.CityB, "herb", 1).success);
            zero.AdvanceTicks(2);
            Assert.AreEqual(0, zero.State.player.dirtyCash);
            Assert.IsTrue(HasLog(zero.State, WorldEventTypes.WeighStationInspection, "no cash to pay"), "unpaid fine is logged");

            // Chance 0 -> no inspection.
            BalanceConfig none = QuietConfig();
            none.weighStationInspectionChance = 0f;
            none.weighStationRiskPerCheck = 0f;
            GameManager clear = NewGame(none);
            clear.AddDirtyCash(40);
            BottleStocks.Add(clear.State.FindCity(Slice.Ashford).crate, "herb", 100, 1);
            Assert.IsTrue(clear.TryDispatchConvoy(Slice.Ashford, Slice.CityB, "herb", 1).success);
            clear.AdvanceTicks(2);
            Assert.AreEqual(40, clear.State.player.dirtyCash, "chance 0: no fine");
            Assert.IsFalse(HasLog(clear.State, WorldEventTypes.WeighStationInspection));

            // Wiretap or driver reduces the weigh-station inspection chance by 0.10 each.
            GameManager tapped = NewGame();
            tapped.AddCleanCash(200);
            Assert.IsTrue(tapped.TryPlaceWiretap(Slice.CityB).success);
            Assert.AreEqual(0.15f, WeighStationRules.InspectionChance(tapped.State, _cfg, Slice.Ashford, Slice.CityB, 20), 1e-5f, "wiretap at the destination -0.10");
            Assert.IsTrue(tapped.TryHireLieutenant("lt_05", Slice.Ashford).success); // driver in the from-city
            Assert.AreEqual(0.05f, WeighStationRules.InspectionChance(tapped.State, _cfg, Slice.Ashford, Slice.CityB, 20), 1e-5f, "wiretap + driver -0.20");
            Assert.AreEqual(1, ConvoyRules.WeighStationCount(_catalog, Slice.Ashford, Slice.CityB));
        }

        // ------------------------------------------------------------------ 11. Civic pillars

        [Test]
        public void CivicPillars_Seeded_FourPerCity_BribeFavorCooldown()
        {
            GameManager gm = NewGame();
            for (int ci = 0; ci < gm.State.cities.Count; ci++)
            {
                CityState city = gm.State.cities[ci];
                Assert.AreEqual(4, city.pillars.Count, city.cityId + " has 4 pillars");
                for (int p = 0; p < PillarIds.All.Length; p++)
                {
                    PillarState pillar = CivicRules.FindPillar(city, PillarIds.All[p]);
                    Assert.IsNotNull(pillar, city.cityId + " " + PillarIds.All[p]);
                    Assert.AreEqual(0, pillar.favor);
                    Assert.AreEqual(CivicRules.StateCold, pillar.state);
                }
            }
            Assert.IsFalse(gm.TryBribePillar("nope", PillarIds.Sheriff).success);
            Assert.IsFalse(gm.TryBribePillar(Slice.Ashford, "dogcatcher").success);
            Assert.IsFalse(gm.TryBribePillar(Slice.Ashford, PillarIds.Sheriff).success, "no dirty cash");

            gm.AddDirtyCash(250);
            CoreResult first = gm.TryBribePillar(Slice.Ashford, PillarIds.Sheriff);
            Assert.IsTrue(first.success, first.error);
            PillarState sheriff = gm.GetPillar(Slice.Ashford, PillarIds.Sheriff);
            Assert.AreEqual(25, sheriff.favor, "0 + 25");
            Assert.AreEqual(CivicRules.StateCold, sheriff.state);
            Assert.AreEqual(7, sheriff.receipts, "tick of the last bribe");
            Assert.AreEqual(150, gm.State.player.dirtyCash, "250 - 100");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.PillarBribed, "sheriff"));

            CoreResult cooling = gm.TryBribePillar(Slice.Ashford, PillarIds.Sheriff);
            Assert.IsFalse(cooling.success);
            Assert.IsTrue(cooling.error.Contains("cooldown"), cooling.error);

            gm.AdvanceTicks(24); // tick 31 = 7 + 24: cooldown over
            Assert.AreEqual(31L, gm.State.tickIndex);
            CoreResult second = gm.TryBribePillar(Slice.Ashford, PillarIds.Sheriff);
            Assert.IsTrue(second.success, second.error);
            Assert.AreEqual(50, sheriff.favor);
            Assert.AreEqual(CivicRules.StateFriendly, sheriff.state, "favor 50 = friendly");
            Assert.AreEqual(50, gm.State.player.dirtyCash, "150 - 100");
        }

        [Test]
        public void CivicFavor_SheriffHeatDecay_JudgeJail_MayorIncome_UnionYield()
        {
            // Sheriff: +2 Heat decay per day.
            GameManager sheriffGm = NewGame();
            Assert.IsTrue(sheriffGm.TryBuyBusiness("ashford_spur", 0).success);
            SetFriendly(sheriffGm.State.FindCity(Slice.Ashford), PillarIds.Sheriff);
            sheriffGm.State.FindCity(Slice.Ashford).heat = 10;
            LawSim.Tick(sheriffGm.State, _cfg, _catalog, 24);
            Assert.AreEqual(4, sheriffGm.State.FindCity(Slice.Ashford).heat, "10 - 3 - 2 sheriff - 1 beat_cops tier");

            // Judge: jail sentence 8 -> 4 ticks.
            GameManager judgeGm = NewGame();
            Assert.IsTrue(judgeGm.TryBuyBusiness("ashford_spur", 0).success);
            SetFriendly(judgeGm.State.FindCity(Slice.Ashford), PillarIds.Judge);
            judgeGm.State.FindCity(Slice.Ashford).heat = 80;
            LawSim.Tick(judgeGm.State, _cfg, _catalog, 24);
            Assert.IsTrue(judgeGm.IsJailed);
            Assert.AreEqual(28L, judgeGm.JailUntilTick, "24 + (8 - 4)");
            Assert.IsTrue(HasLog(judgeGm.State, WorldEventTypes.Jailed, "for 4 ticks"));
            Assert.AreEqual(67, judgeGm.State.FindCity(Slice.Ashford).heat, "80 - 10 jail relief - 3 decay");

            // Mayor: +5% site income.
            GameManager mayorGm = NewGame();
            Assert.IsTrue(mayorGm.TryBuyBusiness("ashford_spur", 0).success);
            CityState ash = mayorGm.State.FindCity(Slice.Ashford);
            BusinessState spur = mayorGm.State.FindBusiness("ashford_spur", out _);
            BusinessSiteData spurSite = _catalog.FindSite("ashford_spur");
            Assert.AreEqual(26, EconomySim.IncomeForTick(spurSite, spur, ash, mayorGm.State, _cfg, _catalog), "25 + 1 happy_hour");
            SetFriendly(ash, PillarIds.Mayor);
            Assert.AreEqual(27, EconomySim.IncomeForTick(spurSite, spur, ash, mayorGm.State, _cfg, _catalog), "26 * 105% = 27.3 -> 27");

            // Union boss: +10% yield (rounded up) for a protection-front producer.
            GameManager unionGm = NewGame();
            Assert.IsTrue(unionGm.TryBuyBusiness("redmesa_protection", 0).success);
            Assert.IsTrue(unionGm.TryRecruitWorker(ProtectionProducer).success);
            Assert.IsTrue(unionGm.TryAssignUnderling(ProtectionProducer, Slice.CityB).success);
            SetFriendly(unionGm.State.FindCity(Slice.CityB), PillarIds.UnionBoss);
            AdvanceToRollover(unionGm); // tick 24
            Assert.AreEqual(5, unionGm.CrateBottleCount(Slice.CityB), "ceil(4 * 1.10) = 5");
            Assert.AreEqual("envelopes", unionGm.GetCrate(Slice.CityB)[0].productId);

            GameManager noUnion = NewGame();
            Assert.IsTrue(noUnion.TryBuyBusiness("redmesa_protection", 0).success);
            Assert.IsTrue(noUnion.TryRecruitWorker(ProtectionProducer).success);
            Assert.IsTrue(noUnion.TryAssignUnderling(ProtectionProducer, Slice.CityB).success);
            AdvanceToRollover(noUnion);
            Assert.AreEqual(4, noUnion.CrateBottleCount(Slice.CityB), "no union favor: 4 units");
        }

        // ------------------------------------------------------------------ 12. Districts

        [Test]
        public void Districts_Seeded_TurfMovesTowardOwnedShare_FlipsAt60()
        {
            GameManager gm = NewGame();
            CityState ash = gm.State.FindCity(Slice.Ashford);
            Assert.AreEqual(3, ash.districtTurf.Count, "ashford: downtown, motel_row, industrial");
            DistrictState downtown = DistrictRules.FindDistrict(ash, "downtown");
            Assert.IsNotNull(downtown);
            Assert.AreEqual(0, downtown.control);
            Assert.AreEqual(Slice.FactionReds, downtown.ownerFactionId, "starts with the city owner");

            int ownedCt, totalCt;
            DistrictRules.CountSites(ash, _catalog, "downtown", out ownedCt, out totalCt);
            Assert.AreEqual(0, ownedCt);
            Assert.AreEqual(4, totalCt, "spur, diner, vape kiosk, pack shop");

            // With no owned sites, control stays 0.
            DistrictRules.Tick(gm.State, _cfg, _catalog, 24);
            Assert.AreEqual(0, downtown.control);

            // Own 2 of 4 downtown sites -> share 50 -> control climbs 5/day and stops at 50 (not player-owned).
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_diner", 0).success);
            DistrictRules.CountSites(ash, _catalog, "downtown", out ownedCt, out totalCt);
            Assert.AreEqual(2, ownedCt);
            for (int day = 2; day <= 12; day++) DistrictRules.Tick(gm.State, _cfg, _catalog, day * 24L);
            Assert.AreEqual(50, downtown.control, "floor to the 50% owned share");
            Assert.AreEqual(Slice.FactionReds, downtown.ownerFactionId, "50 < 60 threshold");

            // Own all four -> share 100 -> control reaches 60 and the player owns the district.
            Assert.IsTrue(gm.TryBuyBusiness("ashford_vape_kiosk", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_pack_shop", 0).success);
            for (int day = 13; day <= 14; day++) DistrictRules.Tick(gm.State, _cfg, _catalog, day * 24L);
            Assert.AreEqual(60, downtown.control, "50 -> 55 -> 60");
            Assert.AreEqual(OwnerIds.Player, downtown.ownerFactionId, "60 >= capture threshold");
        }

        // ------------------------------------------------------------------ 14. Forensic audits covered above; 15. Quests

        [Test]
        public void Quests_Seeded_Evaluate_Claim_UnlocksNext()
        {
            GameManager gm = NewGame();
            Assert.AreEqual(12, gm.Quests.Count, "2 factions x 4 steps + 4 finale steps");
            Assert.AreEqual("q_reds_1", gm.Quests[0].questId);
            Assert.AreEqual("q_reds_2", gm.Quests[1].questId);
            Assert.AreEqual("q_reds_3", gm.Quests[2].questId);
            Assert.AreEqual("q_reds_4", gm.Quests[3].questId);
            Assert.AreEqual("q_blues_1", gm.Quests[4].questId);
            Assert.AreEqual(QuestStates.Active, gm.Quests[0].state);
            Assert.AreEqual(QuestStates.Locked, gm.Quests[1].state);
            Assert.AreEqual(QuestStates.Active, gm.Quests[4].state);
            QuestDef def = QuestRules.FindDef(_catalog, "q_reds_1");
            Assert.IsNotNull(def);
            Assert.AreEqual(QuestRules.KindOwnSites, def.Kind);
            Assert.AreEqual(2, def.Target);

            CoreResult early = gm.TryClaimQuest("q_reds_1");
            Assert.IsFalse(early.success);
            Assert.IsTrue(early.error.Contains("not complete"), early.error);
            Assert.IsFalse(gm.TryClaimQuest("q_unknown").success, "unknown quest");

            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_diner", 0).success);
            QuestEvaluationReport report = QuestRules.Evaluate(gm.State, _cfg, _catalog);
            Assert.IsTrue(report.completedIds.Contains("q_reds_1"), "evaluating completes the own-2-sites quest");
            QuestState q1 = QuestRules.Find(gm.State.player.quests, "q_reds_1");
            Assert.AreEqual(QuestStates.Completed, q1.state);
            Assert.AreEqual(2, q1.progress);

            int respectBefore = gm.State.player.respect;
            CoreResult claim = gm.TryClaimQuest("q_reds_1");
            Assert.IsTrue(claim.success, claim.error);
            Assert.AreEqual(100, gm.State.player.dirtyCash, "reward $100 dirty");
            Assert.AreEqual(respectBefore + 5, gm.State.player.respect, "reward +5 Respect");
            Assert.AreEqual(QuestStates.Claimed, q1.state);
            Assert.AreEqual(QuestStates.Active, QuestRules.Find(gm.State.player.quests, "q_reds_2").state, "next step unlocked");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.QuestCompleted, "Foot in the door"));
            Assert.IsFalse(gm.TryClaimQuest("q_reds_1").success, "cannot claim twice");

            // Step 2: sell 10 units -> completed -> claim pays dirty 150.
            Assert.IsTrue(gm.AddProductUnits("herb", 1.0f, null, 10).success);
            for (int i = 0; i < 10; i++)
            {
                BottleStock unit;
                Assert.IsTrue(gm.TryTakeBottle(out unit).success);
                Assert.IsTrue(gm.Sell(unit.ToMixedBatch()).success);
            }
            Assert.AreEqual(10L, gm.State.player.unitsSold);
            QuestState q2 = QuestRules.Find(gm.State.player.quests, "q_reds_2");
            Assert.AreEqual(QuestStates.Completed, q2.state, "10 units sold completes q_reds_2");
            int dirtyBefore = gm.State.player.dirtyCash;
            Assert.IsTrue(gm.TryClaimQuest("q_reds_2").success);
            Assert.AreEqual(dirtyBefore + 150, gm.State.player.dirtyCash, "reward $150 dirty");
            Assert.AreEqual(QuestStates.Active, QuestRules.Find(gm.State.player.quests, "q_reds_3").state);
        }

        // ------------------------------------------------------------------ 16. Crises

        [Test]
        public void Crises_RollOnDay5_Deterministic_CarryOver_Resolve()
        {
            GameManager gm = NewGame();
            gm.AdvanceTicks(88); // 7 -> 95 (Day 4 23:00)
            Assert.AreEqual(95L, gm.State.tickIndex);
            Assert.AreEqual("", gm.PendingCrisisId, "no crisis before day 5");
            gm.AdvanceTick(); // tick 96 = Day 5 00:00
            Assert.AreEqual(96L, gm.State.tickIndex);
            CrisisData expected = CrisisRules.Pick(_catalog, 96);
            Assert.IsNotNull(expected);
            Assert.IsTrue(expected.id.StartsWith("crisis_0"), expected.id);
            Assert.AreEqual(expected.id, gm.PendingCrisisId, "deterministic pick for day 5");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.Crisis));

            // A pending crisis carries over: another crisis day does not replace it.
            gm.State.player.pendingCrisisId = "crisis_03";
            Assert.IsNull(CrisisRules.Tick(gm.State, _cfg, _catalog, 192), "pending crisis is not replaced");
            Assert.AreEqual("crisis_03", gm.PendingCrisisId);

            // Resolve: effects apply, pending clears, event logs; bad choice fails.
            gm.State.player.pendingCrisisId = expected.id;
            CrisisData def = _catalog.FindCrisis(expected.id);
            int cleanBefore = gm.State.player.cleanCash;
            int heatBefore = gm.State.FindCity(Slice.Ashford).heat;
            CoreResult bad = gm.ResolveCrisis(2);
            Assert.IsFalse(bad.success);
            Assert.IsTrue(bad.error.Contains("choice"), bad.error);
            CoreResult ok = gm.ResolveCrisis(0);
            Assert.IsTrue(ok.success, ok.error);
            Assert.AreEqual("", gm.PendingCrisisId, "cleared after resolving");
            int expectedClean = cleanBefore + def.choiceA.cleanCash;
            if (expectedClean < 0) expectedClean = 0;
            Assert.AreEqual(expectedClean, gm.State.player.cleanCash, "choice A clean cash effect");
            Assert.AreEqual(heatBefore + def.choiceA.heat, gm.State.FindCity(Slice.Ashford).heat, "choice A heat effect");
            Assert.IsTrue(HasLog(gm.State, WorldEventTypes.CrisisResolved, def.title));
            Assert.IsFalse(gm.ResolveCrisis(0).success, "nothing pending any more");

            // No crises in the catalog -> nothing is raised.
            GameManager emptyCatalog = NewGame(_cfg, EmpireAndLawTests.FullCatalog());
            emptyCatalog.AdvanceTicks(89);
            Assert.AreEqual("", emptyCatalog.PendingCrisisId, "a catalog without crises raises none");
        }

        [Test]
        public void CrisisEffect_ApplyEffect_ClampsAllSixStatKinds()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
            Assert.IsTrue(gm.TryHireLieutenant("lt_01", Slice.Ashford).success);
            gm.FindLieutenant("lt_01").morale = 50;
            gm.AddDirtyCash(100);
            BottleStocks.Add(gm.State.FindCity(Slice.Ashford).crate, "herb", 100, 3);
            CityState ash = gm.State.FindCity(Slice.Ashford);
            ash.heat = 10;
            ash.auditHeat = 10;
            BusinessState spur = gm.State.FindBusiness("ashford_spur", out _);

            CrisisRules.ApplyEffect(gm.State, _cfg, _catalog, new CrisisEffect
            {
                cleanCash = -999,
                dirtyCash = -50,
                heat = -20,
                auditHeat = -5,
                morale = -70,
                siteIntegrity = -30,
                unitLoss = 2
            });

            Assert.AreEqual(0, gm.State.player.cleanCash, "clean cash clamps at 0");
            Assert.AreEqual(50, gm.State.player.dirtyCash, "100 - 50");
            Assert.AreEqual(0, ash.heat, "heat clamps at heatMin 0");
            Assert.AreEqual(5, ash.auditHeat, "10 - 5");
            Assert.AreEqual(0, gm.FindLieutenant("lt_01").morale, "morale clamps at 0");
            Assert.AreEqual(70, spur.integrity, "100 - 30");
            Assert.AreEqual(1, gm.CrateBottleCount(Slice.Ashford), "unitLoss removes 2 of 3 crate units");
        }

        // ------------------------------------------------------------------ save / load of the L5-L7 state

        [Test]
        public void SaveRoundTrip_V2_NewFields_DeepEqual()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = NewGame();
            gm.AddDirtyCash(400);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_grow").success); // 180
            Assert.IsTrue(gm.TryUpgradeLab("ashford_grow").success);  // 30, labLevel 1
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success); // laundering front
            gm.AddCleanCash(300);
            Assert.IsTrue(gm.TryPlaceWiretap(Slice.Ashford).success);
            Assert.IsTrue(gm.TryHireLieutenant("lt_01", Slice.Ashford).success);
            gm.AddDirtyCash(100);
            Assert.IsTrue(gm.TryBribePillar(Slice.Ashford, PillarIds.Mayor).success);
            BottleStocks.Add(gm.State.FindCity(Slice.Ashford).crate, "herb", 100, 4);
            Assert.IsTrue(gm.TryDispatchConvoy(Slice.Ashford, Slice.CityB, "herb", 2).success);
            gm.State.FindCity(Slice.Ashford).undercoverUntilTick = 40;
            gm.State.player.pendingCrisisId = "crisis_02";
            Assert.IsTrue(gm.AddProductUnits("herb", 1.0f, null, 1).success);
            BottleStock unit;
            Assert.IsTrue(gm.TryTakeBottle(out unit).success);
            Assert.IsTrue(gm.Sell(unit.ToMixedBatch()).success);
            Assert.IsTrue(gm.State.FindCity(Slice.CityB).auditHeat >= 0);
            gm.State.FindCity(Slice.CityB).auditHeat = 12;
            gm.State.FindCity(Slice.CityB).marketDemand[0].modifier = 1.1f;

            Assert.IsTrue(saves.Save(gm.State), saves.LastError);
            string text = store.Slots[SaveSystem.DefaultSlot];
            string[] keys = { "\"labLevel\":1", "\"auditHeat\":12", "\"marketDemand\":[", "\"districtTurf\":[", "\"pillars\":[", "\"lieutenants\":[", "\"convoys\":[", "\"quests\":[", "\"pendingCrisisId\":\"crisis_02\"", "\"wiretapUntilTick\":79", "\"undercoverUntilTick\":40", "\"unitsSold\":1" };
            for (int i = 0; i < keys.Length; i++) Assert.IsTrue(text.Contains(keys[i]), "save text missing " + keys[i]);

            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(SaveMigration.CurrentVersion, result.fromSchemaVersion);
            Assert.AreEqual(SaveMigration.CurrentVersion, result.toSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "current-schema state round-trips deep-equal");
            Assert.AreEqual(1, result.state.FindBusiness("ashford_grow", out _).labLevel);
            Assert.AreEqual(26, result.state.player.lieutenants.Count);
            Assert.AreEqual(1, result.state.player.convoys.Count);
            Assert.AreEqual(12, result.state.player.quests.Count);
        }

        [Test]
        public void LoadGame_OldV1Save_FillsRosterQuestsPillarsMarketAndDistricts()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur", 0).success);
            Assert.IsTrue(saves.Save(gm.State));

            serializer.PostCloneHook = delegate (WorldState s)
            {
                s.schemaVersion = 1;
                s.player.lieutenants = null;
                s.player.quests = null;
                s.player.convoys = null;
                s.player.pendingCrisisId = null;
                for (int i = 0; i < s.cities.Count; i++)
                {
                    s.cities[i].marketDemand = null;
                    s.cities[i].districtTurf = null;
                    s.cities[i].pillars = null;
                }
            };

            GameManager loaded = new GameManager(_cfg, _catalog, saves);
            SaveLoadResult result = loaded.LoadGame();
            Assert.IsTrue(result.success, result.error);
            Assert.IsTrue(result.migrated, "v1 save migrates forward to the current schema");
            Assert.AreEqual(1, result.fromSchemaVersion);
            Assert.AreEqual(SaveMigration.CurrentVersion, result.toSchemaVersion);
            Assert.AreEqual(SaveMigration.CurrentVersion, loaded.State.schemaVersion);
            Assert.AreEqual(26, loaded.State.player.lieutenants.Count, "roster generated on load");
            Assert.AreEqual(12, loaded.State.player.quests.Count, "questlines seeded on load (8 faction + 4 finale)");
            Assert.AreEqual(1, loaded.State.player.quests[0].state == QuestStates.Active ? 1 : 0);
            CityState ash = loaded.State.FindCity(Slice.Ashford);
            Assert.AreEqual(4, ash.pillars.Count, "pillars ensured");
            Assert.AreEqual(_catalog.products.Count, ash.marketDemand.Count, "market demand 1.0 per product");
            Assert.AreEqual(3, ash.districtTurf.Count, "district turf seeded");
            Assert.AreEqual(OwnerIds.Player, loaded.State.FindBusiness("ashford_spur", out _).owner, "save content preserved");
            Assert.AreEqual(0, loaded.State.player.lieutenants[0].morale - 60);
        }

        // ------------------------------------------------------------------ determinism

        [Test]
        public void Determinism_1000Ticks_FullL57World_Equal()
        {
            string dump1 = RunL57Scenario();
            string dump2 = RunL57Scenario();
            Assert.AreEqual(dump1, dump2, "same state + same 1000 ticks -> identical world");
        }

        private string RunL57Scenario()
        {
            GameManager gm = NewGame();
            gm.AddDirtyCash(500);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_spur").success);
            Assert.IsTrue(gm.TryBuyBusiness("ashford_grow", 0).success);
            gm.AddCleanCash(300);
            Assert.IsTrue(gm.TryPlaceWiretap(Slice.Ashford).success);
            Assert.IsTrue(gm.TryHireLieutenant("lt_01", Slice.Ashford).success);
            Assert.IsTrue(gm.TryHireLieutenant("lt_03", Slice.Ashford).success);
            Assert.IsTrue(gm.TryRecruitWorker("rosa").success);
            Assert.IsTrue(gm.TryAssignUnderling("rosa", Slice.Ashford).success);
            BottleStocks.Add(gm.State.FindCity(Slice.Ashford).crate, "herb", 100, 4);
            Assert.IsTrue(gm.TryDispatchConvoy(Slice.Ashford, Slice.CityB, "herb", 4).success);
            gm.AdvanceTicks(1000);
            return StateSnapshot.Dump(gm.State);
        }
    }
}
