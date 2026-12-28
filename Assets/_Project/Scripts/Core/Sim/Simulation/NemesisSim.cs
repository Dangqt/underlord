using System;

namespace Underlord.Core
{
    /// <summary>
    /// Stage 4 — nemesis / population mood. v2 body: unrest drift at day rollover. Unrest moves
    /// unrestDriftPerDay toward a state driven by Heat: at or above unrestHeatThreshold it rises,
    /// below it, it falls, clamped to [unrestMin, unrestMax]. Loyalty drift, skimming and grudges
    /// are the Level 10 upgrades (plan.html sections 9.4, 9.8).
    /// </summary>
    public static class NemesisSim
    {
        public static void Tick(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || cfg == null || state.cities == null) return;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return;
            int drift = cfg.unrestDriftPerDay;
            if (drift <= 0) return;
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState city = state.cities[i];
                if (city == null) continue;
                int step = city.heat >= cfg.unrestHeatThreshold ? drift : -drift;
                city.unrest = Clamp(city.unrest + step, cfg.unrestMin, cfg.unrestMax);
            }
        }

        private static int Clamp(int value, int min, int max)
        {
            if (max < min) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
