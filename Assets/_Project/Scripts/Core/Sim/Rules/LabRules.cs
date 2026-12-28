using System;

namespace Underlord.Core
{
    /// <summary>
    /// Multi-stage labs (L5). Pure, engine-free, deterministic.
    ///
    /// Lab-capable business kinds are the ones whose BusinessData.hasLab is true (content data —
    /// never a hardcoded kind literal here). A lab-capable site stores BusinessState.labLevel
    /// 0..labMaxLevel (schemaVersion 2, default 0).
    ///
    ///   UpgradeCost(level)   dirty cash to go from `level` to `level + 1`:
    ///                        BalanceConfig.labUpgradeCosts[level] (150 / 350 / 700). -1 at max level.
    ///   QualityBonus(level)  min(level * labQualityBonusPerLevel, labQualityBonusCap) (+0.05/level,
    ///                        cap +0.15).
    ///   LabLevelForProduction  the lab level applied to an underling's output in a city: the
    ///                        highest labLevel among the player-owned sites whose kind equals the
    ///                        producer's productionSiteKind and whose BusinessData.hasLab is true.
    ///                        UnderlingProductionRules adds QualityBonus(level) to the producer's
    ///                        output quality (after the trait chemistryMod), clamped to the
    ///                        product's max quality by MixCalculator.MaxQuality.
    ///   GameManager.TryUpgradeLab(siteId) spends UpgradeCost from dirty cash and logs lab_upgraded.
    /// </summary>
    public static class LabRules
    {
        /// <summary>Structural fallback cap (used by SaveMigration.Normalise when no BalanceConfig is at hand).</summary>
        public const int DefaultMaxLevel = 3;

        /// <summary>Highest lab level a BalanceConfig allows (>= 0).</summary>
        public static int MaxLevel(BalanceConfig cfg)
        {
            if (cfg == null) return DefaultMaxLevel;
            return cfg.labMaxLevel < 0 ? 0 : cfg.labMaxLevel;
        }

        /// <summary>Dirty-cash cost to upgrade a lab from `currentLevel` to `currentLevel + 1`, or -1 when maxed / unavailable.</summary>
        public static int UpgradeCost(int currentLevel, BalanceConfig cfg)
        {
            if (cfg == null || cfg.labUpgradeCosts == null) return -1;
            if (currentLevel < 0 || currentLevel >= MaxLevel(cfg)) return -1;
            if (currentLevel >= cfg.labUpgradeCosts.Count) return -1;
            int cost = cfg.labUpgradeCosts[currentLevel];
            return cost < 0 ? 0 : cost;
        }

        /// <summary>Production quality bonus at a lab level: +0.05 per level, capped at 0.15 by default.</summary>
        public static float QualityBonus(int level, BalanceConfig cfg)
        {
            if (cfg == null || level <= 0) return 0f;
            float perLevel = cfg.labQualityBonusPerLevel < 0f ? 0f : cfg.labQualityBonusPerLevel;
            float cap = cfg.labQualityBonusCap < 0f ? 0f : cfg.labQualityBonusCap;
            float bonus = level * perLevel;
            if (float.IsNaN(bonus) || bonus < 0f) return 0f;
            return bonus > cap ? cap : bonus;
        }

        /// <summary>True when this business kind can host a lab (BusinessData.hasLab).</summary>
        public static bool IsLabCapable(BusinessData def)
        {
            return def != null && def.hasLab;
        }

        /// <summary>
        /// The lab level that applies to an underling's production in `city`: the highest labLevel
        /// among player-owned sites whose kind equals the producer's productionSiteKind and whose
        /// BusinessData.hasLab is true (0 when none).
        /// </summary>
        public static int LabLevelForProduction(WorldState state, CityState city, UnderlinkData def, WorldCatalog catalog, BalanceConfig cfg)
        {
            if (state == null || city == null || def == null || catalog == null) return 0;
            if (string.IsNullOrEmpty(def.productionSiteKind) || city.businesses == null) return 0;
            int max = MaxLevel(cfg);
            int best = 0;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b == null || b.owner != OwnerIds.Player || b.kind != def.productionSiteKind) continue;
                BusinessData businessDef = catalog.FindBusinessByKind(b.kind);
                if (businessDef == null || !businessDef.hasLab) continue;
                int level = b.labLevel;
                if (level > max) level = max;
                if (level > best) best = level;
            }
            return best;
        }

        /// <summary>Clamps a lab level into [0, MaxLevel(cfg)].</summary>
        public static int ClampLevel(int level, BalanceConfig cfg)
        {
            if (level < 0) return 0;
            int max = MaxLevel(cfg);
            return level > max ? max : level;
        }
    }
}
