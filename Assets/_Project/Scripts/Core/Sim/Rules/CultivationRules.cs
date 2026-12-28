using System;

namespace Underlord.Core
{
    /// <summary>
    /// Wave A2 — tactile multi-stage production for the two cultivation verticals (bud, shroom).
    /// A BusinessState.productionSlots entry (ProductionSlot) is started with Initialise, then
    /// grown one tick at a time by EconomySim (Advance) and pushed through its four stages
    /// (ProductionLines.StageName) by manual station steps (ApplyManualStage, quality 0.85–1.10
    /// scaled onto slot.purity) or, when slot.autoStages is true and the site's labLevel reaches
    /// ProductionLines.AutoStageLabRequired(stage), automatically at productionStageTicks.
    ///
    /// Per active tick (Advance): moisture falls productionMoistureDriftPerTick; purity is
    /// multiplied by productionRotPurityMult while moisture is above productionMoistureRotAbove;
    /// temperature moves one step toward productionAmbientTemperature; progressTicks grows by 1
    /// only while moisture >= productionMoistureStallBelow and temperature >=
    /// productionTemperatureStallBelow. When progressTicks reaches productionStageTicks the stage
    /// is ready; autoStages + labLevel may complete it (CompleteStage: stage+1, or ready = true
    /// after stage 3). Manual stage: ApplyManualStage(slot, cfg, labLevel, quality01).
    /// Care: Tend(slot, cfg, kind) with TendKinds.Water / Mist / Heat / Cool / Vent.
    /// Harvest: HarvestPreview gives quality = clamp(purity, productionPurityMin, productionPurityMax)
    /// and productionHarvestUnits units; after GameManager.TryHarvestSlot adds the units it calls
    /// ResetAfterHarvest (slot.waste += 1, next cycle: stage 0, purity 1, moisture/temperature
    /// defaults, ready false).
    ///
    /// CookRules is the same engine for the elixir / block lines; ProductionEngine holds the shared
    /// implementation. Engine-free, deterministic.
    /// </summary>
    public static class CultivationRules
    {
        public static bool Handles(string lineId)
        {
            return ProductionLines.IsCultivation(lineId);
        }

        public static void Initialise(ProductionSlot slot, string lineId, string productId, bool autoStages, BalanceConfig cfg)
        {
            ProductionEngine.InitialiseSlot(slot, lineId, productId, autoStages, cfg);
        }

        /// <summary>One active tick: drift, rot, progress and (autoStages + labLevel) stage completion. True when stage/ready changed.</summary>
        public static bool Advance(ProductionSlot slot, BalanceConfig cfg, int labLevel)
        {
            return ProductionEngine.AdvanceTick(slot, cfg, labLevel);
        }

        /// <summary>Manual station step: requires progressTicks >= productionStageTicks; multiplies purity by clamp(quality01, productionSlotQualityMin, productionSlotQualityMax) and completes the stage.</summary>
        public static CoreResult ApplyManualStage(ProductionSlot slot, BalanceConfig cfg, int labLevel, float quality01)
        {
            return ProductionEngine.ApplyManual(slot, cfg, labLevel, quality01);
        }

        /// <summary>Care action: TendKinds.Water / Mist (+moisture), Heat (+temperature), Cool / Vent (-temperature), by productionTendStep, clamped 0..100.</summary>
        public static CoreResult Tend(ProductionSlot slot, BalanceConfig cfg, string kind)
        {
            return ProductionEngine.TendSlot(slot, cfg, kind);
        }

        /// <summary>Harvest check: ready required; quality = clamp(purity, productionPurityMin, productionPurityMax), units = productionHarvestUnits.</summary>
        public static CoreResult HarvestPreview(ProductionSlot slot, BalanceConfig cfg, out float quality, out int units)
        {
            return ProductionEngine.PreviewHarvest(slot, cfg, out quality, out units);
        }

        /// <summary>After a successful harvest: slot.waste += 1 and the slot restarts its cycle (stage 0, purity 1, default moisture/temperature, ready false).</summary>
        public static void ResetAfterHarvest(ProductionSlot slot, BalanceConfig cfg)
        {
            ProductionEngine.ResetSlot(slot, cfg);
        }
    }

    /// <summary>Shared implementation for CultivationRules and CookRules (not a public API).</summary>
    internal static class ProductionEngine
    {
        internal static void InitialiseSlot(ProductionSlot slot, string lineId, string productId, bool autoStages, BalanceConfig cfg)
        {
            if (slot == null) return;
            BalanceConfig c = cfg ?? new BalanceConfig();
            slot.productId = productId ?? "";
            slot.lineId = lineId ?? "";
            slot.stage = 0;
            slot.progressTicks = 0;
            slot.ready = false;
            slot.moisture = ClampInt(c.productionMoistureDefault, 0, 100);
            slot.temperature = ClampInt(c.productionTemperatureDefault, 0, 100);
            slot.purity = 1f;
            slot.autoStages = autoStages;
            slot.waste = 0;
        }

        internal static bool AdvanceTick(ProductionSlot slot, BalanceConfig cfg, int labLevel)
        {
            if (slot == null || cfg == null || slot.ready) return false;
            if (float.IsNaN(slot.purity) || float.IsInfinity(slot.purity)) slot.purity = 1f;

            int drift = cfg.productionMoistureDriftPerTick < 0 ? 0 : cfg.productionMoistureDriftPerTick;
            slot.moisture = ClampInt(slot.moisture - drift, 0, 100);
            if (slot.moisture > cfg.productionMoistureRotAbove)
            {
                float rot = cfg.productionRotPurityMult;
                if (rot > 0f && rot < 1f)
                {
                    slot.purity = ClampFloat(slot.purity * rot, cfg.productionPurityMin, cfg.productionPurityMax);
                }
            }

            int ambient = ClampInt(cfg.productionAmbientTemperature, 0, 100);
            if (slot.temperature > ambient) slot.temperature = Math.Max(ambient, slot.temperature - 1);
            else if (slot.temperature < ambient) slot.temperature = Math.Min(ambient, slot.temperature + 1);

            int stageTicks = cfg.productionStageTicks < 1 ? 1 : cfg.productionStageTicks;
            if (slot.progressTicks < stageTicks)
            {
                bool canGrow = slot.moisture >= cfg.productionMoistureStallBelow && slot.temperature >= cfg.productionTemperatureStallBelow;
                if (canGrow) slot.progressTicks++;
            }

            if (slot.progressTicks >= stageTicks && slot.autoStages)
            {
                int need = ProductionLines.AutoStageLabRequired(slot.stage);
                int lineNeed = ProductionLines.StageRequiresLab(slot.lineId, slot.stage);
                if (lineNeed > need) need = lineNeed;
                if (labLevel >= need)
                {
                    CompleteStage(slot, cfg);
                    return true;
                }
            }
            return false;
        }

        internal static CoreResult ApplyManual(ProductionSlot slot, BalanceConfig cfg, int labLevel, float quality01)
        {
            if (slot == null || cfg == null) return CoreResult.Fail("slot unavailable");
            if (slot.ready) return CoreResult.Fail("slot is ready — harvest it");
            int stageTicks = cfg.productionStageTicks < 1 ? 1 : cfg.productionStageTicks;
            if (slot.progressTicks < stageTicks)
            {
                return CoreResult.Fail("stage not ready yet (" + slot.progressTicks.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/" + stageTicks.ToString(System.Globalization.CultureInfo.InvariantCulture) + " ticks)");
            }
            int need = ProductionLines.StageRequiresLab(slot.lineId, slot.stage);
            if (need > 0 && labLevel < need)
            {
                return CoreResult.Fail("stage '" + ProductionLines.StageName(slot.lineId, slot.stage) + "' requires a lab (labLevel " + need.ToString(System.Globalization.CultureInfo.InvariantCulture) + "+)");
            }
            if (float.IsNaN(quality01) || float.IsInfinity(quality01)) return CoreResult.Fail("invalid quality");
            float min = cfg.productionSlotQualityMin;
            float max = cfg.productionSlotQualityMax;
            if (max < min) { float t = min; min = max; max = t; }
            float mult = quality01 < min ? min : (quality01 > max ? max : quality01);
            if (float.IsNaN(slot.purity) || float.IsInfinity(slot.purity)) slot.purity = 1f;
            slot.purity = ClampFloat(slot.purity * mult, cfg.productionPurityMin, cfg.productionPurityMax);
            CompleteStage(slot, cfg);
            return CoreResult.Ok();
        }

        internal static CoreResult TendSlot(ProductionSlot slot, BalanceConfig cfg, string kind)
        {
            if (slot == null || cfg == null) return CoreResult.Fail("slot unavailable");
            if (!TendKinds.IsKnown(kind)) return CoreResult.Fail("unknown tend kind: '" + (kind ?? "") + "'");
            int step = cfg.productionTendStep < 0 ? 0 : cfg.productionTendStep;
            int mSign = TendKinds.MoistureSign(kind);
            int tSign = TendKinds.TemperatureSign(kind);
            if (mSign != 0) slot.moisture = ClampInt(slot.moisture + mSign * step, 0, 100);
            if (tSign != 0) slot.temperature = ClampInt(slot.temperature + tSign * step, 0, 100);
            return CoreResult.Ok();
        }

        internal static CoreResult PreviewHarvest(ProductionSlot slot, BalanceConfig cfg, out float quality, out int units)
        {
            quality = 1f;
            units = 0;
            if (slot == null || cfg == null) return CoreResult.Fail("slot unavailable");
            if (!slot.ready) return CoreResult.Fail("slot is not ready — finish the last stage first");
            float min = cfg.productionPurityMin;
            float max = cfg.productionPurityMax;
            if (max < min) max = min;
            float purity = float.IsNaN(slot.purity) || float.IsInfinity(slot.purity) ? 1f : slot.purity;
            quality = purity < min ? min : (purity > max ? max : purity);
            units = cfg.productionHarvestUnits < 1 ? 1 : cfg.productionHarvestUnits;
            return CoreResult.Ok();
        }

        internal static void ResetSlot(ProductionSlot slot, BalanceConfig cfg)
        {
            if (slot == null) return;
            if (slot.waste < int.MaxValue) slot.waste += 1;
            slot.stage = 0;
            slot.progressTicks = 0;
            slot.ready = false;
            BalanceConfig c = cfg ?? new BalanceConfig();
            slot.moisture = ClampInt(c.productionMoistureDefault, 0, 100);
            slot.temperature = ClampInt(c.productionTemperatureDefault, 0, 100);
            slot.purity = 1f;
        }

        private static void CompleteStage(ProductionSlot slot, BalanceConfig cfg)
        {
            if (slot.stage >= ProductionLines.StageCount - 1)
            {
                slot.ready = true;
                return;
            }
            slot.stage += 1;
            slot.progressTicks = 0;
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static float ClampFloat(float value, float min, float max)
        {
            if (max < min) max = min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
