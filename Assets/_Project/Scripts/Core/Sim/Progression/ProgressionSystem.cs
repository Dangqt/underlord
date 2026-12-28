using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// XP -> level and level-gated unlocks (plan.html section 04).
    /// Thresholds come from BalanceConfig.levelXpThresholds (index i = XP needed for level i+1;
    /// defaults 0 / 100 / 300 / 600 / 1000 -> levels 1..5). What each level unlocks is content:
    /// a CityData is unlocked when city.unlockLevel &lt;= player level.
    /// </summary>
    public static class ProgressionSystem
    {
        public static int MaxLevel(BalanceConfig cfg)
        {
            return cfg.levelXpThresholds != null && cfg.levelXpThresholds.Count > 0 ? cfg.levelXpThresholds.Count : 1;
        }

        /// <summary>Highest level whose threshold is &lt;= xp (always at least 1, capped at MaxLevel).</summary>
        public static int LevelForXp(int xp, BalanceConfig cfg)
        {
            List<int> thresholds = cfg.levelXpThresholds;
            if (thresholds == null || thresholds.Count == 0) return 1;
            int level = 1;
            for (int i = 0; i < thresholds.Count; i++)
            {
                if (xp >= thresholds[i]) level = i + 1;
                else break;
            }
            return level;
        }

        /// <summary>XP needed to reach `level` (1-based). Returns 0 below level 1, -1 when level is beyond MaxLevel.</summary>
        public static int XpThresholdForLevel(int level, BalanceConfig cfg)
        {
            List<int> thresholds = cfg.levelXpThresholds;
            if (thresholds == null || thresholds.Count == 0) return level <= 1 ? 0 : -1;
            if (level <= 1) return thresholds[0];
            if (level > thresholds.Count) return -1;
            return thresholds[level - 1];
        }

        /// <summary>XP still needed for the next level, or 0 at max level.</summary>
        public static int XpToNextLevel(int xp, BalanceConfig cfg)
        {
            int level = LevelForXp(xp, cfg);
            int next = XpThresholdForLevel(level + 1, cfg);
            if (next < 0) return 0;
            int remaining = next - xp;
            return remaining > 0 ? remaining : 0;
        }

        public static bool IsMaxLevel(int xp, BalanceConfig cfg)
        {
            return LevelForXp(xp, cfg) >= MaxLevel(cfg);
        }

        /// <summary>XP progress inside the current level: xp - currentThreshold.</summary>
        public static int XpIntoLevel(int xp, BalanceConfig cfg)
        {
            int level = LevelForXp(xp, cfg);
            return xp - XpThresholdForLevel(level, cfg);
        }

        /// <summary>
        /// Adds XP to the player and recomputes player.level. Returns the new level; `leveledUp`
        /// is true when the level increased. XP never decreases and never overflows int.
        /// </summary>
        public static int AwardXp(PlayerProgress player, int amount, BalanceConfig cfg, out bool leveledUp)
        {
            leveledUp = false;
            if (player == null || amount <= 0) return player != null ? player.level : 1;
            int oldLevel = player.level;
            long next = (long)player.xp + amount;
            player.xp = next > int.MaxValue ? int.MaxValue : (int)next;
            int newLevel = LevelForXp(player.xp, cfg);
            if (newLevel < oldLevel) newLevel = oldLevel;
            player.level = newLevel;
            leveledUp = newLevel > oldLevel;
            return newLevel;
        }

        /// <summary>Whether a city is playable/travelable at the given player level.</summary>
        public static bool IsCityUnlocked(CityData city, int playerLevel)
        {
            return city != null && city.unlockLevel <= playerLevel;
        }

        /// <summary>All cities unlocked at the given level, in catalog order.</summary>
        public static List<CityData> UnlockedCities(WorldCatalog catalog, int playerLevel)
        {
            List<CityData> result = new List<CityData>();
            if (catalog == null || catalog.cities == null) return result;
            for (int i = 0; i < catalog.cities.Count; i++)
            {
                CityData c = catalog.cities[i];
                if (IsCityUnlocked(c, playerLevel)) result.Add(c);
            }
            return result;
        }
    }
}
