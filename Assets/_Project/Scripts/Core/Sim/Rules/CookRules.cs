using System;

namespace Underlord.Core
{
    /// <summary>
    /// Wave A2 — tactile multi-stage production for the two cook / press verticals (elixir,
    /// block). Same ProductionSlot contract and shared ProductionEngine as CultivationRules:
    ///
    ///   elixir stages: mix -> bake -> shatter -> pack. The shatter and pack stages (stage 2, 3)
    ///     require a lab: the slot's site must have labLevel >= 1 (ProductionLines.StageRequiresLab).
    ///   block stages: soak -> press -> dry -> stamp (manual press room: no lab auto-staging
    ///     because a press room has hasLab false -> labLevel always 0).
    ///
    /// Advance is one active tick; ApplyManualStage(slot, cfg, labLevel, quality01) multiplies
    /// purity by clamp(quality01, productionSlotQualityMin, productionSlotQualityMax) and
    /// completes the stage; Tend handles water/mist/heat/cool/vent; HarvestPreview /
    /// ResetAfterHarvest are the harvest pair. GameManager dispatch: CultivationRules for
    /// ProductionLines.IsCultivation, CookRules for ProductionLines.IsCook.
    /// </summary>
    public static class CookRules
    {
        public static bool Handles(string lineId)
        {
            return ProductionLines.IsCook(lineId);
        }

        public static void Initialise(ProductionSlot slot, string lineId, string productId, bool autoStages, BalanceConfig cfg)
        {
            ProductionEngine.InitialiseSlot(slot, lineId, productId, autoStages, cfg);
        }

        /// <summary>One active tick for an elixir / block slot. True when stage/ready changed.</summary>
        public static bool Advance(ProductionSlot slot, BalanceConfig cfg, int labLevel)
        {
            return ProductionEngine.AdvanceTick(slot, cfg, labLevel);
        }

        /// <summary>Manual station step (elixir stage 2/3 need labLevel >= 1 on the slot's site).</summary>
        public static CoreResult ApplyManualStage(ProductionSlot slot, BalanceConfig cfg, int labLevel, float quality01)
        {
            return ProductionEngine.ApplyManual(slot, cfg, labLevel, quality01);
        }

        public static CoreResult Tend(ProductionSlot slot, BalanceConfig cfg, string kind)
        {
            return ProductionEngine.TendSlot(slot, cfg, kind);
        }

        public static CoreResult HarvestPreview(ProductionSlot slot, BalanceConfig cfg, out float quality, out int units)
        {
            return ProductionEngine.PreviewHarvest(slot, cfg, out quality, out units);
        }

        public static void ResetAfterHarvest(ProductionSlot slot, BalanceConfig cfg)
        {
            ProductionEngine.ResetSlot(slot, cfg);
        }
    }
}
