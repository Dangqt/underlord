using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Wave A2 — tactile multi-stage production Core: ProductionSlot state, ProductionLines
    /// (bud / shroom / elixir / block, 4 stages each), CultivationRules + CookRules, the
    /// GameManager slot verbs (TryStartSlot / TryManualStage / TryTendSlot / TrySetSlotAuto /
    /// TryHarvestSlot), the EconomySim tick + locked-hour skip, the 16 hands_* minigame defs and
    /// the v6 save fields.
    /// </summary>
    [TestFixture]
    public class ProductionLinesTests
    {
        private const string GrowSite = "ashford_grow";
        private const string ShroomSite = "ashford_shroom_cellar";
        private const string ElixirSite = "ashford_kitchen_lab";
        private const string PressSite = "ashford_press_room";

        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _cfg.rivalExpansionBaseChancePerMille = 0;
            _cfg.undercoverChancePerMille = 0;
            // Disable the Wave A clock lock for tick-math tests; the locked-hours test uses its
            // own config with the default 04:00-07:00 lock.
            _cfg.clockLockHour = 0;
            _cfg.wakeHour = 0;
            _catalog = BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private static WorldCatalog BuildCatalog()
        {
            WorldCatalog c = Slice.BuildCatalog();
            c.products.Add(new ProductData { id = "herb", displayName = "Heartland Green", baseCost = 8, baseValue = 24, maxIngredients = 2, harvestQuality = true, lineId = "bud" });
            c.products.Add(new ProductData { id = "caps", displayName = "Cellar Caps", baseCost = 10, baseValue = 34, maxIngredients = 2, harvestQuality = true, lineId = "shroom" });
            c.products.Add(new ProductData { id = "elixir", displayName = "House Elixir", baseCost = 14, baseValue = 52, maxIngredients = 2, harvestQuality = true, lineId = "elixir" });
            c.products.Add(new ProductData { id = "blocks", displayName = "Pressed Blocks", baseCost = 16, baseValue = 60, maxIngredients = 3, harvestQuality = true, lineId = "block" });

            c.businesses.Add(new BusinessData { id = "grow_op", displayName = "Back-Room Grow", kind = "grow", askPrice = 220, scheme = Underlord.Core.Minigames.MoneyScheme.Bud, hasLab = true, lineId = "bud" });
            c.businesses.Add(new BusinessData { id = "caps_cellar", displayName = "Cellar", kind = "caps_cellar", askPrice = 320, scheme = Underlord.Core.Minigames.MoneyScheme.Bud, hasLab = false, lineId = "shroom" });
            c.businesses.Add(new BusinessData { id = "elixir_lab", displayName = "House Elixir Lab", kind = "elixir_lab", askPrice = 520, scheme = Underlord.Core.Minigames.MoneyScheme.Bud, hasLab = true, lineId = "elixir" });
            c.businesses.Add(new BusinessData { id = "press_room", displayName = "Press Room", kind = "press_room", askPrice = 460, scheme = Underlord.Core.Minigames.MoneyScheme.Contraband, hasLab = false, lineId = "block" });

            AddSite(c, GrowSite, "grow", 14);
            AddSite(c, ShroomSite, "caps_cellar", 8);
            AddSite(c, ElixirSite, "elixir_lab", 10);
            AddSite(c, PressSite, "press_room", 12);
            return c;
        }

        private static void AddSite(WorldCatalog c, string siteId, string kind, int incomePerTick)
        {
            c.sites.Add(new BusinessSiteData { siteId = siteId, cityId = Slice.Ashford, kind = kind, incomePerTick = incomePerTick, integrityMax = 100, isHQ = false, sceneBindingId = siteId });
            c.FindCity(Slice.Ashford).businessSites.Add(siteId);
        }

        private GameManager NewGame()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            gm.NewGame();
            return gm;
        }

        /// <summary>New game that owns the four production sites (bought at explicit price 0).</summary>
        private GameManager OwnedGame()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness(GrowSite, 0).success);
            Assert.IsTrue(gm.TryBuyBusiness(ShroomSite, 0).success);
            Assert.IsTrue(gm.TryBuyBusiness(ElixirSite, 0).success);
            Assert.IsTrue(gm.TryBuyBusiness(PressSite, 0).success);
            return gm;
        }

        private static ProductionSlot Slot(GameManager gm, string siteId, int index)
        {
            BusinessState b = gm.State.FindBusiness(siteId, out CityState city);
            return b.productionSlots[index];
        }

        /// <summary>Ticks the slot's stage to productionStageTicks, watering it when moisture drops so growth never stalls.</summary>
        private static void Grow(GameManager gm, string siteId, int index)
        {
            ProductionSlot slot = Slot(gm, siteId, index);
            int guard = 0;
            while (slot.progressTicks < 8 && guard++ < 16)
            {
                if (slot.moisture <= 32) gm.TryTendSlot(siteId, index, TendKinds.Water);
                gm.AdvanceTicks(1);
            }
            Assert.AreEqual(8, slot.progressTicks, "stage grew to 8 ticks");
        }

        /// <summary>One tick at a time, watering the slot whenever moisture drops to 32 or below (keeps growth unstalled).</summary>
        private static void TickKeepingMoisture(GameManager gm, string siteId, int index, int ticks)
        {
            ProductionSlot slot = Slot(gm, siteId, index);
            for (int i = 0; i < ticks; i++)
            {
                gm.AdvanceTicks(1);
                if (slot.moisture <= 32) gm.TryTendSlot(siteId, index, TendKinds.Water);
            }
        }

        // ------------------------------------------------------------------ production lines data

        [Test]
        public void ProductionLines_AreFour_WithCanonStagesAndMinigameIds()
        {
            Assert.AreEqual(4, ProductionLines.StageCount);
            string[] lines = { "bud", "shroom", "elixir", "block" };
            string[][] stages =
            {
                new[] { "plant", "veg", "flower", "harvest" },
                new[] { "substrate", "colonize", "pin", "flush" },
                new[] { "mix", "bake", "shatter", "pack" },
                new[] { "soak", "press", "dry", "stamp" }
            };
            string[] stations = { "Grow Tent", "Shroom Chamber", "Elixir Bench", "Block Press" };
            for (int l = 0; l < lines.Length; l++)
            {
                Assert.IsTrue(ProductionLines.IsKnown(lines[l]), lines[l]);
                Assert.AreEqual(stations[l], ProductionLines.StationName(lines[l]));
                for (int s = 0; s < 4; s++)
                {
                    Assert.AreEqual(stages[l][s], ProductionLines.StageName(lines[l], s), lines[l] + " stage " + s);
                    string mg = ProductionLines.MinigameIdFor(lines[l], s);
                    Assert.IsTrue(mg.StartsWith("hands_"), lines[l] + " stage " + s + " minigame id: " + mg);
                    Assert.IsNotNull(Underlord.Core.Minigames.MinigameCatalog.Get(mg), "catalog has " + mg);
                }
                Assert.AreEqual(4, ProductionLines.StageNames(lines[l]).Length);
            }
            Assert.IsTrue(ProductionLines.IsCultivation("bud") && ProductionLines.IsCultivation("shroom"));
            Assert.IsTrue(ProductionLines.IsCook("elixir") && ProductionLines.IsCook("block"));
            Assert.IsFalse(ProductionLines.IsCook("bud") || ProductionLines.IsCultivation("elixir"));
        }

        [Test]
        public void ProductionLines_UnknownLineAndStage_ReturnEmpty()
        {
            Assert.IsFalse(ProductionLines.IsKnown("nope"));
            Assert.IsFalse(ProductionLines.IsKnown(""));
            Assert.IsFalse(ProductionLines.IsKnown(null));
            Assert.AreEqual("", ProductionLines.StageName("nope", 0));
            Assert.AreEqual("", ProductionLines.StageName("bud", 4));
            Assert.AreEqual("", ProductionLines.StageName("bud", -1));
            Assert.AreEqual("", ProductionLines.MinigameIdFor("nope", 0));
            Assert.AreEqual("", ProductionLines.MinigameIdFor("bud", 9));
            Assert.AreEqual("", ProductionLines.StationName("nope"));
            Assert.IsNull(ProductionLines.StageNames("nope"));
        }

        [Test]
        public void Catalog_ProductsAndBusinessesCarryTheirLineIds()
        {
            Assert.AreEqual("bud", _catalog.FindProduct("herb").lineId);
            Assert.AreEqual("shroom", _catalog.FindProduct("caps").lineId);
            Assert.AreEqual("elixir", _catalog.FindProduct("elixir").lineId);
            Assert.AreEqual("block", _catalog.FindProduct("blocks").lineId);
            Assert.AreEqual("", _catalog.FindProduct(Slice.ProductBourbon).lineId);
            Assert.AreEqual("bud", _catalog.FindBusinessByKind("grow").lineId);
            Assert.AreEqual("shroom", _catalog.FindBusinessByKind("caps_cellar").lineId);
            Assert.AreEqual("elixir", _catalog.FindBusinessByKind("elixir_lab").lineId);
            Assert.AreEqual("block", _catalog.FindBusinessByKind("press_room").lineId);
            Assert.AreEqual("", _catalog.FindBusinessByKind(Slice.KindDiveBar).lineId);
            Assert.AreEqual("", new ProductData().lineId);
            Assert.AreEqual("", new BusinessData().lineId);
        }

        [Test]
        public void LabRequirements_StageMapping_AreExplicit()
        {
            Assert.AreEqual(0, ProductionLines.StageRequiresLab("bud", 3));
            Assert.AreEqual(0, ProductionLines.StageRequiresLab("block", 3));
            Assert.AreEqual(0, ProductionLines.StageRequiresLab("elixir", 1));
            Assert.AreEqual(1, ProductionLines.StageRequiresLab("elixir", 2));
            Assert.AreEqual(1, ProductionLines.StageRequiresLab("elixir", 3));
            Assert.AreEqual(1, ProductionLines.AutoStageLabRequired(0));
            Assert.AreEqual(1, ProductionLines.AutoStageLabRequired(1));
            Assert.AreEqual(2, ProductionLines.AutoStageLabRequired(2));
            Assert.AreEqual(3, ProductionLines.AutoStageLabRequired(3));
        }

        // ------------------------------------------------------------------ start slot

        [Test]
        public void StartSlot_ValidatesOwnershipLineAndProduct()
        {
            GameManager gm = NewGame();
            Assert.IsFalse(gm.TryStartSlot(GrowSite, "bud").success, "unowned site");
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").error.Contains("not owned"));
            Assert.IsFalse(gm.TryStartSlot("nowhere", "bud").success);
            gm.TryBuyBusiness(GrowSite, 0);
            Assert.IsFalse(gm.TryStartSlot("nowhere", "bud").success);
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "nope").error.Contains("unknown production line"));
            CoreResult wrongLine = gm.TryStartSlot(GrowSite, "shroom");
            Assert.IsFalse(wrongLine.success);
            Assert.IsTrue(wrongLine.error.Contains("does not run"), wrongLine.error);
            CoreResult wrongProduct = gm.TryStartSlot(GrowSite, "bud", "caps");
            Assert.IsFalse(wrongProduct.success);
            Assert.IsTrue(wrongProduct.error.Contains("not on line"), wrongProduct.error);
            Assert.IsFalse(gm.TryStartSlot(GrowSite, "bud", "nope").success);
            Assert.AreEqual(0, gm.ProductionSlots(GrowSite).Count, "failed starts add no slot");
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            Assert.AreEqual(1, gm.ProductionSlots(GrowSite).Count);
        }

        [Test]
        public void StartSlot_DefaultProductPerLine_AndInitialDefaults()
        {
            GameManager gm = OwnedGame();
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            Assert.IsTrue(gm.TryStartSlot(ShroomSite, "shroom").success);
            Assert.IsTrue(gm.TryStartSlot(ElixirSite, "elixir").success);
            Assert.IsTrue(gm.TryStartSlot(PressSite, "block").success);
            Assert.AreEqual("herb", Slot(gm, GrowSite, 0).productId);
            Assert.AreEqual("caps", Slot(gm, ShroomSite, 0).productId);
            Assert.AreEqual("elixir", Slot(gm, ElixirSite, 0).productId);
            Assert.AreEqual("blocks", Slot(gm, PressSite, 0).productId);
            ProductionSlot slot = Slot(gm, GrowSite, 0);
            Assert.AreEqual("bud", slot.lineId);
            Assert.AreEqual(0, slot.stage);
            Assert.AreEqual(0, slot.progressTicks);
            Assert.IsFalse(slot.ready);
            Assert.AreEqual(_cfg.productionMoistureDefault, slot.moisture);
            Assert.AreEqual(_cfg.productionTemperatureDefault, slot.temperature);
            Assert.AreEqual(1f, slot.purity, 1e-5f);
            Assert.IsFalse(slot.autoStages, "no lab yet -> manual stages");
            Assert.AreEqual(0, slot.waste);
        }

        [Test]
        public void StartSlot_AutoStagesComesFromLabLevel_AndTrySetSlotAuto()
        {
            GameManager gm = OwnedGame();
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            Assert.IsFalse(Slot(gm, GrowSite, 0).autoStages);
            Assert.IsFalse(gm.TrySetSlotAuto(GrowSite, 0, true).success, "no lab -> cannot enable auto stages");
            Assert.IsTrue(gm.TrySetSlotAuto(GrowSite, 0, true).error.Contains("lab"), "error names the lab");
            grow.labLevel = 1;
            Assert.IsTrue(gm.TrySetSlotAuto(GrowSite, 0, true).success);
            Assert.IsTrue(Slot(gm, GrowSite, 0).autoStages);
            Assert.IsTrue(gm.TrySetSlotAuto(GrowSite, 0, false).success);
            Assert.IsFalse(Slot(gm, GrowSite, 0).autoStages);

            BusinessState elixir = gm.State.FindBusiness(ElixirSite, out CityState ash2);
            elixir.labLevel = 1;
            Assert.IsTrue(gm.TryStartSlot(ElixirSite, "elixir").success);
            Assert.IsTrue(Slot(gm, ElixirSite, 0).autoStages, "labLevel >= 1 starts with autoStages");
        }

        [Test]
        public void StartSlot_EnforcesTheSlotCapPerSite()
        {
            GameManager gm = OwnedGame();
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            CoreResult fourth = gm.TryStartSlot(GrowSite, "bud");
            Assert.IsFalse(fourth.success);
            Assert.IsTrue(fourth.error.Contains("slot limit reached (3)"), fourth.error);
            Assert.AreEqual(3, gm.ProductionSlots(GrowSite).Count);
            var fresh = gm.ProductionSlots("nowhere");
            Assert.IsNotNull(fresh);
            Assert.AreEqual(0, fresh.Count);
        }

        // ------------------------------------------------------------------ manual cycles (all four verticals)

        [Test]
        public void BudSlot_ManualCycle_StagesByTicksAndManualSteps_ThenHarvest()
        {
            GameManager gm = OwnedGame();
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            ProductionSlot slot = Slot(gm, GrowSite, 0);
            long startTick = gm.State.tickIndex;

            string[] stages = { "plant", "veg", "flower", "harvest" };
            for (int st = 0; st < 4; st++)
            {
                Assert.AreEqual(st, slot.stage, "stage index before stage " + st);
                Assert.AreEqual(stages[st], ProductionLines.StageName(slot.lineId, slot.stage));
                Assert.IsFalse(slot.ready);
                if (slot.moisture <= 40) Assert.IsTrue(gm.TryTendSlot(GrowSite, 0, TendKinds.Water).success, "water before the stage dries out");
                gm.AdvanceTicks(7);
                Assert.AreEqual(7, slot.progressTicks, "7 ticks < stage ticks");
                CoreResult early = gm.TryManualStage(GrowSite, 0, 1.0f);
                Assert.IsFalse(early.success, "stage not ready before 8 ticks");
                Assert.IsTrue(early.error.Contains("7/8"), early.error);
                gm.AdvanceTicks(1);
                Assert.AreEqual(8, slot.progressTicks, "8 ticks -> stage ready");
                CoreResult step = gm.TryManualStage(GrowSite, 0, 1.0f);
                Assert.IsTrue(step.success, step.error);
                if (st < 3)
                {
                    Assert.AreEqual(st + 1, slot.stage, "manual step advances the stage");
                    Assert.AreEqual(0, slot.progressTicks, "progress resets on stage advance");
                }
                else
                {
                    Assert.IsTrue(slot.ready, "stage 3 manual step makes the slot ready");
                }
                Assert.AreEqual(1.0f, slot.purity, 1e-4f, "quality 1.0 leaves purity unchanged");
            }
            Assert.AreEqual(startTick + 32, gm.State.tickIndex, "4 stages x 8 ticks");

            // Manual stage steps logged slot_stage x 4.
            int stageEvents = 0;
            for (int i = 0; i < gm.State.log.Count; i++) if (gm.State.log[i].type == WorldEventTypes.SlotStage) stageEvents++;
            Assert.AreEqual(4, stageEvents, "slot_stage logged per manual step");

            // Harvest: 4 herb units at 100% into the carried inventory, waste +1, cycle reset.
            Assert.IsTrue(gm.TryHarvestSlot(GrowSite, 0).success);
            Assert.AreEqual(4, BottleStocks.CountOf(gm.State.player.bottles, "herb", 100, null), "4 harvested units at 100%");
            Assert.AreEqual(1, slot.waste, "slot.waste +1 per harvest");
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            Assert.AreEqual(1, grow.waste, "business waste +1 per harvest");
            Assert.AreEqual(98, grow.care, "care recomputed: 100 - 2*1");
            Assert.AreEqual(0, slot.stage);
            Assert.AreEqual(0, slot.progressTicks);
            Assert.IsFalse(slot.ready, "next cycle started");
            Assert.AreEqual(1f, slot.purity, 1e-5f);
            Assert.AreEqual(_cfg.productionMoistureDefault, slot.moisture);
            Assert.AreEqual(_cfg.productionTemperatureDefault, slot.temperature);
            bool done = false;
            for (int i = 0; i < gm.State.log.Count; i++) if (gm.State.log[i].type == WorldEventTypes.SlotDone) done = true;
            Assert.IsTrue(done, "slot_done logged on harvest");
        }

        [Test]
        public void ShroomSlot_ManualCycle_ProducesCaps()
        {
            GameManager gm = OwnedGame();
            Assert.IsTrue(gm.TryStartSlot(ShroomSite, "shroom").success);
            ProductionSlot slot = Slot(gm, ShroomSite, 0);
            for (int st = 0; st < 4; st++)
            {
                Grow(gm, ShroomSite, 0);
                Assert.IsTrue(gm.TryManualStage(ShroomSite, 0, 0.95f).success);
            }
            Assert.IsTrue(slot.ready);
            Assert.AreEqual(0.95f * 0.95f * 0.95f * 0.95f, slot.purity, 1e-4f, "purity multiplies the clamped multiplier every manual stage");
            Assert.IsTrue(gm.TryHarvestSlot(ShroomSite, 0).success);
            Assert.AreEqual(4, StashRules.UnitsOf(gm.State.player.bottles, "caps"), "4 caps units");
            Assert.AreEqual(4, BottleStocks.CountOf(gm.State.player.bottles, "caps", 81, null), "harvested at 81% (0.95^4 rounded)");
        }

        [Test]
        public void ElixirSlot_RequiresLabLevel1ForStages2And3()
        {
            GameManager gm = OwnedGame();
            BusinessState lab = gm.State.FindBusiness(ElixirSite, out CityState ash);
            Assert.IsTrue(gm.TryStartSlot(ElixirSite, "elixir").success);
            ProductionSlot slot = Slot(gm, ElixirSite, 0);
            Assert.IsFalse(slot.autoStages, "labLevel 0 -> manual");

            for (int st = 0; st < 2; st++)
            {
                Grow(gm, ElixirSite, 0);
                Assert.IsTrue(gm.TryManualStage(ElixirSite, 0, 1.0f).success, "stage " + st + " has no lab requirement");
            }
            Assert.AreEqual(2, slot.stage);
            Grow(gm, ElixirSite, 0);
            CoreResult blocked = gm.TryManualStage(ElixirSite, 0, 1.0f);
            Assert.IsFalse(blocked.success, "stage 2 (shatter) requires a lab");
            Assert.IsTrue(blocked.error.Contains("requires a lab"), blocked.error);
            Assert.AreEqual(2, slot.stage, "failed manual step leaves the stage unchanged");

            lab.labLevel = 1;
            Assert.IsTrue(gm.TryManualStage(ElixirSite, 0, 1.0f).success, "labLevel 1 unlocks shatter");
            Assert.AreEqual(3, slot.stage);
            Grow(gm, ElixirSite, 0);
            Assert.IsTrue(gm.TryManualStage(ElixirSite, 0, 1.0f).success, "labLevel 1 unlocks pack");
            Assert.IsTrue(slot.ready);
            Assert.IsTrue(gm.TryHarvestSlot(ElixirSite, 0).success);
            Assert.AreEqual(4, BottleStocks.CountOf(gm.State.player.bottles, "elixir", 100, null));
        }

        [Test]
        public void BlockSlot_ManualCycle_ProducesBlocks()
        {
            GameManager gm = OwnedGame();
            Assert.IsTrue(gm.TryStartSlot(PressSite, "block").success);
            ProductionSlot slot = Slot(gm, PressSite, 0);
            string[] stages = { "soak", "press", "dry", "stamp" };
            for (int st = 0; st < 4; st++)
            {
                Assert.AreEqual(stages[st], ProductionLines.StageName(slot.lineId, slot.stage));
                Grow(gm, PressSite, 0);
                Assert.IsTrue(gm.TryManualStage(PressSite, 0, 1.0f).success);
            }
            Assert.IsTrue(slot.ready);
            Assert.IsTrue(gm.TryHarvestSlot(PressSite, 0).success);
            Assert.AreEqual(4, BottleStocks.CountOf(gm.State.player.bottles, "blocks", 100, null), "4 blocks at 100%");
        }

        // ------------------------------------------------------------------ quality, purity, care

        [Test]
        public void Quality_Multiplier_ClampsTo085_110()
        {
            GameManager gm = OwnedGame();
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            ProductionSlot slot = Slot(gm, GrowSite, 0);
            Grow(gm, GrowSite, 0);
            Assert.IsTrue(gm.TryManualStage(GrowSite, 0, 0.20f).success, "low quality clamps up to 0.85");
            Assert.AreEqual(0.85f, slot.purity, 1e-4f);
            Grow(gm, GrowSite, 0);
            Assert.IsTrue(gm.TryManualStage(GrowSite, 0, 5.0f).success, "high quality clamps down to 1.10");
            Assert.AreEqual(0.85f * 1.10f, slot.purity, 1e-4f);
            Grow(gm, GrowSite, 0);
            Assert.IsTrue(gm.TryManualStage(GrowSite, 0, 1.0f).success, "1.0 is neutral");
            Assert.AreEqual(0.85f * 1.10f, slot.purity, 1e-4f);
            Grow(gm, GrowSite, 0);
            CoreResult nan = gm.TryManualStage(GrowSite, 0, float.NaN);
            Assert.IsFalse(nan.success);
            Assert.IsTrue(nan.error.Contains("invalid quality"), nan.error);
            Assert.IsTrue(gm.TryManualStage(GrowSite, 0, 1.0f).success);
            Assert.IsTrue(slot.ready);
        }

        [Test]
        public void Purity_ClampsTo05_15_AndHarvestQualityClampsToProductMax()
        {
            GameManager gm = OwnedGame();
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            ProductionSlot slot = Slot(gm, GrowSite, 0);
            Grow(gm, GrowSite, 0);
            slot.purity = 1.45f;
            Assert.IsTrue(gm.TryManualStage(GrowSite, 0, 1.10f).success);
            Assert.AreEqual(1.5f, slot.purity, 1e-4f, "purity clamped at 1.5");

            // Force the slot ready with purity 1.5 -> harvest quality is capped at the product max (1.2).
            slot.ready = true;
            float quality; int units;
            Assert.IsTrue(CultivationRules.HarvestPreview(slot, _cfg, out quality, out units).success);
            Assert.AreEqual(1.5f, quality, 1e-4f, "preview reports clamped purity");
            Assert.AreEqual(4, units);
            Assert.IsTrue(gm.TryHarvestSlot(GrowSite, 0).success);
            Assert.AreEqual(4, BottleStocks.CountOf(gm.State.player.bottles, "herb", 120, null), "harvest quality capped at MaxQuality 1.2 (120%)");

            // Low purity: 0.5 accepted on harvest.
            gm.State.player.bottles.Clear();
            slot.ready = true;
            slot.purity = 0.5f;
            Assert.IsTrue(gm.TryHarvestSlot(GrowSite, 0).success);
            Assert.AreEqual(4, BottleStocks.CountOf(gm.State.player.bottles, "herb", 50, null), "harvest at 50%");
        }

        [Test]
        public void Moisture_DriftsDown_StallsBelow30_RotsAbove90()
        {
            ProductionSlot slot = new ProductionSlot();
            CultivationRules.Initialise(slot, "bud", "herb", false, _cfg);
            slot.moisture = 31;
            Assert.IsFalse(CultivationRules.Advance(slot, _cfg, 0));
            Assert.AreEqual(30, slot.moisture, "moisture -1 per tick");
            Assert.AreEqual(1, slot.progressTicks, "moisture 30 is still growable (>= stall threshold)");

            ProductionSlot dry = new ProductionSlot();
            CultivationRules.Initialise(dry, "bud", "herb", false, _cfg);
            dry.moisture = 30;
            CultivationRules.Advance(dry, _cfg, 0);
            Assert.AreEqual(29, dry.moisture);
            Assert.AreEqual(0, dry.progressTicks, "moisture below 30 stalls growth");

            ProductionSlot rot = new ProductionSlot();
            CultivationRules.Initialise(rot, "bud", "herb", false, _cfg);
            rot.moisture = 95;
            rot.purity = 1.0f;
            CultivationRules.Advance(rot, _cfg, 0);
            Assert.AreEqual(94, rot.moisture);
            Assert.AreEqual(0.95f, rot.purity, 1e-4f, "moisture above 90 rots purity x0.95");
            rot.moisture = 91;
            rot.purity = 1.0f;
            CultivationRules.Advance(rot, _cfg, 0);
            Assert.AreEqual(90, rot.moisture);
            Assert.AreEqual(1.0f, rot.purity, 1e-4f, "at 90 no rot");
        }

        [Test]
        public void Temperature_DriftsTowardAmbient_AndStallsBelow18()
        {
            ProductionSlot slot = new ProductionSlot();
            CultivationRules.Initialise(slot, "bud", "herb", false, _cfg);
            slot.temperature = 50;
            slot.moisture = 100;
            CultivationRules.Advance(slot, _cfg, 0);
            Assert.AreEqual(49, slot.temperature, "temperature -1/tick above ambient");
            Assert.AreEqual(1, slot.progressTicks);

            ProductionSlot cold = new ProductionSlot();
            CultivationRules.Initialise(cold, "bud", "herb", false, _cfg);
            cold.moisture = 100;
            cold.temperature = 5;
            CultivationRules.Advance(cold, _cfg, 0);
            Assert.AreEqual(6, cold.temperature, "temperature +1/tick below ambient");
            Assert.AreEqual(0, cold.progressTicks, "temperature below 18 stalls growth");

            ProductionSlot settle = new ProductionSlot();
            CultivationRules.Initialise(settle, "bud", "herb", false, _cfg);
            settle.moisture = 100;
            for (int i = 0; i < 40; i++) { settle.moisture = 100; CultivationRules.Advance(settle, _cfg, 0); }
            Assert.AreEqual(_cfg.productionAmbientTemperature, settle.temperature, "temperature settles on the ambient value");
        }

        [Test]
        public void Tend_AdjustsMoistureAndTemperature_Clamped_UnknownKindFails()
        {
            GameManager gm = OwnedGame();
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            ProductionSlot slot = Slot(gm, GrowSite, 0);
            int moisture0 = slot.moisture;
            int temp0 = slot.temperature;

            Assert.IsTrue(gm.TryTendSlot(GrowSite, 0, TendKinds.Water).success);
            Assert.AreEqual(Math.Min(100, moisture0 + _cfg.productionTendStep), slot.moisture, "water +step");
            Assert.IsTrue(gm.TryTendSlot(GrowSite, 0, TendKinds.Mist).success);
            Assert.AreEqual(Math.Min(100, moisture0 + 2 * _cfg.productionTendStep), slot.moisture, "mist +step");
            Assert.IsTrue(gm.TryTendSlot(GrowSite, 0, TendKinds.Heat).success);
            Assert.AreEqual(Math.Min(100, temp0 + _cfg.productionTendStep), slot.temperature, "heat +step");
            Assert.IsTrue(gm.TryTendSlot(GrowSite, 0, TendKinds.Cool).success);
            Assert.AreEqual(temp0, slot.temperature, "cool -step");
            Assert.IsTrue(gm.TryTendSlot(GrowSite, 0, TendKinds.Vent).success);
            Assert.AreEqual(temp0 - _cfg.productionTendStep, slot.temperature, "vent -step");

            slot.moisture = 95;
            gm.TryTendSlot(GrowSite, 0, TendKinds.Water);
            Assert.AreEqual(100, slot.moisture, "moisture clamped at 100");
            slot.temperature = 3;
            gm.TryTendSlot(GrowSite, 0, TendKinds.Cool);
            Assert.AreEqual(0, slot.temperature, "temperature clamped at 0");

            CoreResult bad = gm.TryTendSlot(GrowSite, 0, "sunshine");
            Assert.IsFalse(bad.success);
            Assert.IsTrue(bad.error.Contains("unknown tend kind"), bad.error);
        }

        // ------------------------------------------------------------------ lab-gated auto staging

        [Test]
        public void AutoStages_LabLevelGatesEachStage()
        {
            GameManager gm = OwnedGame();
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            grow.labLevel = 1;
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            ProductionSlot slot = Slot(gm, GrowSite, 0);
            Assert.IsTrue(slot.autoStages);

            // Lab 1: stages 0 and 1 auto-complete; stage 2 waits for lab 2.
            TickKeepingMoisture(gm, GrowSite, 0, 8);
            Assert.AreEqual(1, slot.stage, "stage 0 auto at labLevel 1");
            Assert.AreEqual(0, slot.progressTicks);
            TickKeepingMoisture(gm, GrowSite, 0, 8);
            Assert.AreEqual(2, slot.stage, "stage 1 auto at labLevel 1");
            TickKeepingMoisture(gm, GrowSite, 0, 8);
            Assert.AreEqual(2, slot.stage, "stage 2 does not auto at labLevel 1");
            Assert.AreEqual(8, slot.progressTicks, "progress waits at the stage cap");
            Assert.IsTrue(gm.TryManualStage(GrowSite, 0, 1.0f).success, "manual step still allowed");
            Assert.AreEqual(3, slot.stage);

            // Lab 3: stage 3 auto-completes -> ready.
            grow.labLevel = 3;
            TickKeepingMoisture(gm, GrowSite, 0, 8);
            Assert.IsTrue(slot.ready, "stage 3 auto at labLevel 3");
            Assert.IsTrue(gm.TryHarvestSlot(GrowSite, 0).success);

            // Lab 2 stops at stage 3: a fresh slot on a labLevel 2 site.
            grow.labLevel = 2;
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            ProductionSlot second = Slot(gm, GrowSite, 1);
            Assert.IsTrue(second.autoStages);
            TickKeepingMoisture(gm, GrowSite, 1, 24);
            Assert.AreEqual(3, second.stage, "stage 2 auto at labLevel 2");
            Assert.AreEqual(0, second.progressTicks);
            TickKeepingMoisture(gm, GrowSite, 1, 8);
            Assert.AreEqual(3, second.stage, "stage 3 waits for labLevel 3");
            Assert.AreEqual(8, second.progressTicks);
        }

        [Test]
        public void Elixir_AutoStages_Lab1AutoFirstTwoStages_Stage2NeedsLab2()
        {
            GameManager gm = OwnedGame();
            BusinessState lab = gm.State.FindBusiness(ElixirSite, out CityState ash);
            lab.labLevel = 1;
            Assert.IsTrue(gm.TryStartSlot(ElixirSite, "elixir").success);
            ProductionSlot slot = Slot(gm, ElixirSite, 0);
            Assert.IsTrue(slot.autoStages);
            TickKeepingMoisture(gm, ElixirSite, 0, 8);
            Assert.AreEqual(1, slot.stage, "stage 0 auto at lab 1");
            TickKeepingMoisture(gm, ElixirSite, 0, 8);
            Assert.AreEqual(2, slot.stage, "stage 1 auto at lab 1");
            TickKeepingMoisture(gm, ElixirSite, 0, 8);
            Assert.AreEqual(2, slot.stage, "stage 2 auto needs labLevel 2");
            Assert.AreEqual(8, slot.progressTicks);
            lab.labLevel = 2;
            gm.AdvanceTicks(1);
            Assert.AreEqual(3, slot.stage, "one tick after labLevel 2 the waiting stage 2 completes");
        }

        [Test]
        public void AutoCycle_FullBudSlot_ReachesReadyWithTending()
        {
            GameManager gm = OwnedGame();
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            grow.labLevel = 3;
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            ProductionSlot slot = Slot(gm, GrowSite, 0);
            int ticks = 0;
            while (!slot.ready && ticks < 60)
            {
                gm.AdvanceTicks(1);
                ticks++;
                if (slot.moisture <= 32) gm.TryTendSlot(GrowSite, 0, TendKinds.Water);
                Assert.IsTrue(slot.progressTicks <= 8);
            }
            Assert.IsTrue(slot.ready, "auto slot ready within 60 ticks with watering");
            Assert.AreEqual(32, ticks, "4 stages x 8 ticks with no stalls");
            Assert.AreEqual(1.0f, slot.purity, 1e-4f, "auto stages do not change purity");
            Assert.IsTrue(gm.TryHarvestSlot(GrowSite, 0).success);
            Assert.AreEqual(4, BottleStocks.CountOf(gm.State.player.bottles, "herb", 100, null));
        }

        [Test]
        public void LockedHours_DoNotAdvanceSlots()
        {
            BalanceConfig locked = _cfg.Clone();
            locked.clockLockHour = 4;
            locked.wakeHour = 7;
            GameManager gm = new GameManager(locked, _catalog);
            gm.NewGame();
            gm.TryBuyBusiness(GrowSite, 0);
            gm.AdvanceTicks(20); // tick 27 = 03:00
            Assert.AreEqual(27, gm.State.tickIndex);
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            ProductionSlot slot = Slot(gm, GrowSite, 0);
            gm.AdvanceTicks(4); // ticks 28 (04:00), 29, 30 are locked -> skipped; tick 31 counts
            Assert.AreEqual(31, gm.State.tickIndex);
            Assert.AreEqual(1, slot.progressTicks, "only the 07:00 tick advanced the slot");
            gm.AdvanceTicks(1);
            Assert.AreEqual(2, slot.progressTicks);
        }

        // ------------------------------------------------------------------ invalid actions & atomicity

        [Test]
        public void SlotVerbs_RejectUnknownSitesAndSlots()
        {
            GameManager gm = OwnedGame();
            Assert.IsFalse(gm.TryManualStage("nowhere", 0, 1f).success);
            Assert.IsFalse(gm.TryManualStage(GrowSite, 0, 1f).success, "no slots yet");
            Assert.IsFalse(gm.TryTendSlot(GrowSite, 0, TendKinds.Water).success);
            Assert.IsFalse(gm.TryHarvestSlot(GrowSite, 0).success);
            Assert.IsFalse(gm.TrySetSlotAuto(GrowSite, 0, true).success);
            Assert.IsTrue(gm.TryStartSlot(GrowSite, "bud").success);
            Assert.IsFalse(gm.TryManualStage(GrowSite, 1, 1f).success, "slot index out of range");
            Assert.IsFalse(gm.TryManualStage(GrowSite, -1, 1f).success);
            Assert.IsFalse(gm.TryHarvestSlot(GrowSite, 0).success, "not ready");
            Assert.IsTrue(gm.TryHarvestSlot(GrowSite, 0).error.Contains("not ready"));
            Slot(gm, GrowSite, 0).lineId = "nope";
            Assert.IsFalse(gm.TryTendSlot(GrowSite, 0, TendKinds.Water).success, "unknown line on slot");
        }

        [Test]
        public void ManualStage_OnReadySlot_Fails()
        {
            GameManager gm = OwnedGame();
            gm.TryStartSlot(GrowSite, "bud");
            Slot(gm, GrowSite, 0).ready = true;
            CoreResult r = gm.TryManualStage(GrowSite, 0, 1f);
            Assert.IsFalse(r.success);
            Assert.IsTrue(r.error.Contains("harvest"), r.error);
        }

        [Test]
        public void Harvest_IsAtomic_WhenBottleInventoryIsFull()
        {
            GameManager gm = OwnedGame();
            gm.TryStartSlot(GrowSite, "bud");
            ProductionSlot slot = Slot(gm, GrowSite, 0);
            slot.ready = true;
            // Wave D: fill all 8 hotbar slots with distinct stacks (different qualities).
            for (int i = 0; i < _cfg.hotbarSlots; i++) gm.State.player.bottles.Add(new BottleStock(Slice.ProductBourbon, 40 + i, 1));
            CoreResult full = gm.TryHarvestSlot(GrowSite, 0);
            Assert.IsFalse(full.success);
            Assert.IsTrue(full.error.Contains("hotbar slots full (") || full.error.Contains("bottle capacity"), full.error);
            Assert.IsTrue(slot.ready, "slot stays ready");
            Assert.AreEqual(0, slot.waste);
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            Assert.AreEqual(0, grow.waste);

            gm.State.player.bottles.Clear();
            Assert.IsTrue(gm.TryHarvestSlot(GrowSite, 0).success);
            Assert.AreEqual(4, StashRules.UnitsOf(gm.State.player.bottles, "herb"));
        }

        [Test]
        public void Harvest_AccumulatesWasteOnSiteAndSlot()
        {
            GameManager gm = OwnedGame();
            gm.TryStartSlot(GrowSite, "bud");
            ProductionSlot slot = Slot(gm, GrowSite, 0);
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            for (int cycle = 1; cycle <= 2; cycle++)
            {
                slot.ready = true;
                Assert.IsTrue(gm.TryHarvestSlot(GrowSite, 0).success);
                Assert.AreEqual(cycle, slot.waste, "slot.waste +1 per harvest");
                Assert.AreEqual(cycle, grow.waste, "business waste +1 per harvest");
                Assert.AreEqual(100 - 2 * cycle, grow.care, "care = 100 - 2 * waste");
            }
            Assert.AreEqual(8, gm.TryCollectTrash(Slice.Ashford), "2 bags collected for $8 (other owned sites have no waste)");
            Assert.AreEqual(8, gm.State.player.dirtyCash);
            Assert.AreEqual(0, grow.waste);
            Assert.AreEqual(100, grow.care);
        }

        // ------------------------------------------------------------------ save / migration

        [Test]
        public void SaveRoundTrip_PreservesSlotsDeepEqual()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.TryBuyBusiness(GrowSite, 0);
            gm.TryBuyBusiness(ElixirSite, 0);
            gm.TryStartSlot(GrowSite, "bud");
            gm.TryStartSlot(ElixirSite, "elixir", "elixir");
            Grow(gm, GrowSite, 0);
            gm.TryManualStage(GrowSite, 0, 1.08f);
            gm.TryTendSlot(GrowSite, 0, TendKinds.Water);
            gm.AdvanceTicks(3);

            Assert.IsTrue(saves.Save(gm.State));
            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(11, result.fromSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "v6 state with production slots round-trips deep-equal");
            ProductionSlot back = result.state.FindBusiness(GrowSite, out CityState city).productionSlots[0];
            Assert.AreEqual(1, back.stage);
            Assert.AreEqual(3, back.progressTicks);
            Assert.AreEqual(1.08f, back.purity, 1e-4f);
            Assert.AreEqual(2, result.state.FindBusiness(ElixirSite, out CityState city2).productionSlots.Count == 1 ? 2 : 0);
        }

        [Test]
        public void MigrationV5ToV6_AddsEmptyProductionSlots()
        {
            WorldState v5 = GameManager.CreateNewState(_cfg, _catalog);
            v5.schemaVersion = 5;
            for (int c = 0; c < v5.cities.Count; c++)
                for (int b = 0; b < v5.cities[c].businesses.Count; b++)
                    v5.cities[c].businesses[b].productionSlots = null;
            WorldState migrated = SaveMigration.Migrate(v5);
            Assert.AreEqual(SaveMigration.CurrentVersion, migrated.schemaVersion);
            Assert.IsNotNull(migrated.cities[0].businesses[0].productionSlots);
            Assert.AreEqual(0, migrated.cities[0].businesses[0].productionSlots.Count);
        }

        [Test]
        public void Normalise_RepairsProductionSlots()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            List<ProductionSlot> slots = state.cities[0].businesses[0].productionSlots;
            slots.Add(null);
            slots.Add(new ProductionSlot { productId = null, lineId = null, stage = 99, progressTicks = -4, moisture = 300, temperature = -5, purity = float.NaN, waste = -2 });
            slots.Add(new ProductionSlot { productId = "herb", lineId = "bud", stage = -1, progressTicks = 5, moisture = 50, temperature = 50, purity = 9f, waste = 3 });
            slots.Add(new ProductionSlot { productId = "caps", lineId = "shroom", stage = 1, progressTicks = 2, moisture = 20, temperature = 20, purity = 0.1f, waste = 0 });
            SaveMigration.Normalise(state);
            Assert.AreEqual(3, slots.Count);
            ProductionSlot repaired = slots[0];
            Assert.AreEqual("", repaired.productId);
            Assert.AreEqual("", repaired.lineId);
            Assert.AreEqual(3, repaired.stage, "stage clamped to 3");
            Assert.AreEqual(0, repaired.progressTicks);
            Assert.AreEqual(100, repaired.moisture);
            Assert.AreEqual(0, repaired.temperature);
            Assert.AreEqual(1f, repaired.purity, 1e-5f, "NaN purity repaired to 1");
            Assert.AreEqual(0, repaired.waste);
            Assert.AreEqual(0, slots[1].stage, "stage -1 clamps to 0");
            Assert.AreEqual(ProductionLines.MaxPurity, slots[1].purity, 1e-5f, "purity clamped to 1.5");
            Assert.AreEqual(ProductionLines.MinPurity, slots[2].purity, 1e-5f, "purity clamped to 0.5");
        }
    }
}
