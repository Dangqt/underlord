using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Wave A2 (v6) — one tactile multi-stage production slot on a player-owned production site
    /// (saved in BusinessState.productionSlots, flat list, string ids only). Four verticals
    /// (ProductionLines): bud, shroom, elixir, block.
    ///
    ///   productId      ProductData.id the slot harvests (the product's lineId matches lineId)
    ///   lineId         ProductionLines.Bud / Shroom / Elixir / Block
    ///   stage          0..3 — the pipeline stage currently growing (ProductionLines.StageName)
    ///   progressTicks  0..productionStageTicks — ticks grown in the current stage
    ///   ready          true once stage 3 has completed (manual step, or auto at labLevel 3);
    ///                  harvest is allowed only when ready
    ///   moisture       0..100 (drifts down productionMoistureDriftPerTick each active tick;
    ///                  growth stalls below productionMoistureStallBelow, purity rots above
    ///                  productionMoistureRotAbove)
    ///   temperature    0..100 (drifts 1/tick toward productionAmbientTemperature; growth stalls
    ///                  below productionTemperatureStallBelow)
    ///   purity         0.5..1.5 (starts 1.0; each manual stage multiplies it by the clamped
    ///                  station quality 0.85..1.10; rot multiplies by productionRotPurityMult;
    ///                  the harvest quality is min(purity, product MaxQuality))
    ///   autoStages     true = stages the site's labLevel unlocks advance automatically once
    ///                  progressTicks reaches productionStageTicks; false = the slot waits for a
    ///                  manual station step at every stage
    ///   waste          bags of waste this slot has produced (slot.waste += 1 per harvest; the
    ///                  harvest also adds 1 bag to BusinessState.waste via WasteRules)
    /// </summary>
    [Serializable]
    public class ProductionSlot
    {
        public string productId = "";
        public string lineId = "";
        public int stage = 0;
        public int progressTicks = 0;
        public bool ready = false;
        public int moisture = 50;
        public int temperature = 50;
        public float purity = 1.0f;
        public bool autoStages = false;
        public int waste = 0;
    }

    /// <summary>
    /// Wave A2 — the four production verticals (campus-safe skins only: bud = Heartland Green,
    /// shroom = Cellar Caps, elixir = House Elixir, block = Pressed Blocks). Generic word ids and
    /// stage names; the product ids live on ProductData.lineId and the site kinds on
    /// BusinessData.lineId (seeded content, never literals in rules).
    /// </summary>
    public static class ProductionLines
    {
        public const string Bud = "bud";
        public const string Shroom = "shroom";
        public const string Elixir = "elixir";
        public const string Block = "block";

        /// <summary>Stages per slot: 0..3 (StageCount - 1), then the slot is ready to harvest.</summary>
        public const int StageCount = 4;

        /// <summary>Structural purity clamp fallbacks used by SaveMigration.Normalise (BalanceConfig carries the live values).</summary>
        public const float MinPurity = 0.5f;
        public const float MaxPurity = 1.5f;

        private static readonly string[] BudStages = { "plant", "veg", "flower", "harvest" };
        private static readonly string[] ShroomStages = { "substrate", "colonize", "pin", "flush" };
        private static readonly string[] ElixirStages = { "mix", "bake", "shatter", "pack" };
        private static readonly string[] BlockStages = { "soak", "press", "dry", "stamp" };

        private static readonly string[] BudMinigames = { "hands_tent_plant", "hands_tent_water", "hands_tent_trim", "hands_tent_cure" };
        private static readonly string[] ShroomMinigames = { "hands_shroom_substrate", "hands_shroom_mist", "hands_shroom_pin", "hands_shroom_flush" };
        private static readonly string[] ElixirMinigames = { "hands_chem_mix", "hands_oven_bake", "hands_shatter_scrape", "hands_crystal_pack" };
        private static readonly string[] BlockMinigames = { "hands_vat_soak", "hands_press_brick", "hands_block_dry", "hands_block_stamp" };

        public static bool IsKnown(string lineId)
        {
            return lineId == Bud || lineId == Shroom || lineId == Elixir || lineId == Block;
        }

        /// <summary>True for the two cultivation lines handled by CultivationRules (bud, shroom).</summary>
        public static bool IsCultivation(string lineId)
        {
            return lineId == Bud || lineId == Shroom;
        }

        /// <summary>True for the two cook/press lines handled by CookRules (elixir, block).</summary>
        public static bool IsCook(string lineId)
        {
            return lineId == Elixir || lineId == Block;
        }

        /// <summary>Stage names 0..3 for a line ("plant","veg","flower","harvest" …); null for an unknown line.</summary>
        public static string[] StageNames(string lineId)
        {
            if (lineId == Bud) return (string[])BudStages.Clone();
            if (lineId == Shroom) return (string[])ShroomStages.Clone();
            if (lineId == Elixir) return (string[])ElixirStages.Clone();
            if (lineId == Block) return (string[])BlockStages.Clone();
            return null;
        }

        /// <summary>Stage name for stage 0..3, or "" for an unknown line / stage.</summary>
        public static string StageName(string lineId, int stage)
        {
            if (stage < 0 || stage >= StageCount) return "";
            if (lineId == Bud) return BudStages[stage];
            if (lineId == Shroom) return ShroomStages[stage];
            if (lineId == Elixir) return ElixirStages[stage];
            if (lineId == Block) return BlockStages[stage];
            return "";
        }

        /// <summary>The hands_* minigame def id for a station step (stage 0..3), or "" for an unknown line / stage.</summary>
        public static string MinigameIdFor(string lineId, int stage)
        {
            if (stage < 0 || stage >= StageCount) return "";
            if (lineId == Bud) return BudMinigames[stage];
            if (lineId == Shroom) return ShroomMinigames[stage];
            if (lineId == Elixir) return ElixirMinigames[stage];
            if (lineId == Block) return BlockMinigames[stage];
            return "";
        }

        /// <summary>Readable station name (copy for labels/HUD): Grow Tent, Shroom Chamber, Elixir Bench, Block Press.</summary>
        public static string StationName(string lineId)
        {
            if (lineId == Bud) return "Grow Tent";
            if (lineId == Shroom) return "Shroom Chamber";
            if (lineId == Elixir) return "Elixir Bench";
            if (lineId == Block) return "Block Press";
            return "";
        }

        /// <summary>
        /// Lab level required before a slot's autoStages may complete the given stage (0..3):
        /// stage 0 and 1 -> labLevel 1; stage 2 -> labLevel 2; stage 3 (the harvest stage) ->
        /// labLevel 3. Sites without a lab (labLevel 0) never auto-advance.
        /// </summary>
        public static int AutoStageLabRequired(int stage)
        {
            if (stage <= 1) return 1;
            if (stage == 2) return 2;
            return 3;
        }

        /// <summary>
        /// Lab level a manual stage requires at all: the elixir pipeline needs a lab (labLevel 1+)
        /// for its shatter and pack stages (stage 2 and 3); every other line / stage returns 0.
        /// </summary>
        public static int StageRequiresLab(string lineId, int stage)
        {
            if (lineId == Elixir && stage >= 2) return 1;
            return 0;
        }

        /// <summary>
        /// Nearest structural reset defaults (BalanceConfig carries the live values; these are the
        /// fallbacks used by SaveMigration.Normalise when no config is at hand).
        /// </summary>
        public const int DefaultMoisture = 50;
        public const int DefaultTemperature = 50;
    }

    /// <summary>
    /// Wave A2 — manual care actions accepted by CultivationRules / CookRules and
    /// GameManager.TryTendSlot: water / mist raise moisture, heat raises temperature,
    /// cool / vent lower temperature (by BalanceConfig.productionTendStep, clamped 0..100).
    /// </summary>
    public static class TendKinds
    {
        public const string Water = "water";
        public const string Mist = "mist";
        public const string Heat = "heat";
        public const string Cool = "cool";
        public const string Vent = "vent";

        public static bool IsKnown(string kind)
        {
            return kind == Water || kind == Mist || kind == Heat || kind == Cool || kind == Vent;
        }

        /// <summary>+1 moisture (water, mist), +1 temperature (heat), -1 temperature (cool, vent), 0 unknown.</summary>
        public static int MoistureSign(string kind)
        {
            return kind == Water || kind == Mist ? 1 : 0;
        }

        public static int TemperatureSign(string kind)
        {
            if (kind == Heat) return 1;
            if (kind == Cool || kind == Vent) return -1;
            return 0;
        }
    }
}
