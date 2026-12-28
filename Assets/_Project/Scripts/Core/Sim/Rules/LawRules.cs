using System;

namespace Underlord.Core
{
    /// <summary>
    /// Law v1 (L4): a city's wanted level from its Heat, and the jail consequence.
    ///
    /// WantedLevel(state, cityId) — 0..3 stars from the city's Heat (thresholds are BalanceConfig:
    ///   copsHeatThreshold 40 → 1 star, wantedTwoStarHeat 60 → 2 stars, copStopHeatThreshold 80
    ///   → 3 stars). Unknown city / null state → 0.
    ///
    /// Jail — at a day rollover, every city where the player owns at least one site and the Heat
    ///   is at the top of the scale (>= copStopHeatThreshold, 80) books the player:
    ///     PlayerProgress.jailUntilTick = max(jailUntilTick, tick + jailTicks (8))
    ///     city Heat -= jailHeatRelief (10), clamped
    ///     a "jailed" WorldEvent is logged
    ///   While state.tickIndex &lt; jailUntilTick the player is jailed (GameManager.IsJailed):
    ///   travelling is blocked (GameManager.Travel refuses); Sell stays available. The check runs
    ///   against the Heat at the rollover, before LawSim's daily Heat decay. Deterministic.
    /// </summary>
    public static class LawRules
    {
        // BalanceConfig defaults (40 / 60 / 80): the single home for the star thresholds. The
        // one-argument WantedLevel(state, cityId) uses these defaults; callers with a tuned config
        // pass it to WantedLevelForHeat(heat, cfg).
        private static readonly BalanceConfig DefaultThresholds = new BalanceConfig();

        /// <summary>Wanted stars (0..3) for a city's current Heat; 0 for null state / unknown city. Uses the BalanceConfig default thresholds.</summary>
        public static int WantedLevel(WorldState state, string cityId)
        {
            if (state == null || state.cities == null || string.IsNullOrEmpty(cityId)) return 0;
            CityState city = state.FindCity(cityId);
            if (city == null) return 0;
            return WantedLevelForHeat(city.heat, null);
        }

        /// <summary>Wanted stars (0..3) for a Heat value: 1 at copsHeatThreshold (40), 2 at wantedTwoStarHeat (60), 3 at copStopHeatThreshold (80). Null cfg = the defaults.</summary>
        public static int WantedLevelForHeat(int heat, BalanceConfig cfg)
        {
            BalanceConfig c = cfg ?? DefaultThresholds;
            if (heat >= c.copStopHeatThreshold) return 3;
            if (heat >= c.wantedTwoStarHeat) return 2;
            if (heat >= c.copsHeatThreshold) return 1;
            return 0;
        }

        /// <summary>True while the player is serving a jail sentence (tickIndex &lt; jailUntilTick).</summary>
        public static bool IsJailed(WorldState state)
        {
            if (state == null || state.player == null) return false;
            return state.tickIndex < state.player.jailUntilTick;
        }

        /// <summary>Ticks left on the jail sentence (0 when free).</summary>
        public static long JailTicksRemaining(WorldState state)
        {
            if (state == null || state.player == null) return 0;
            long remaining = state.player.jailUntilTick - state.tickIndex;
            return remaining > 0 ? remaining : 0;
        }

        /// <summary>True when the player owns at least one business site in this city (owner == player).</summary>
        public static bool PlayerOwnsAnySite(CityState city)
        {
            if (city == null || city.businesses == null) return false;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b != null && b.owner == OwnerIds.Player) return true;
            }
            return false;
        }

        /// <summary>
        /// Day-rollover jail booking (no-op unless tick is a day rollover). For every city with
        /// Heat >= copStopHeatThreshold where the player owns at least one site: sets
        /// jailUntilTick = max(jailUntilTick, tick + jailTicks), lowers the city's Heat by
        /// jailHeatRelief and logs a "jailed" WorldEvent. Returns the number of cities that jailed
        /// the player this rollover.
        /// </summary>
        public static int ProcessRollover(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || cfg == null || state.player == null || state.cities == null) return 0;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return 0;
            int jailed = 0;
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState city = state.cities[i];
                if (city == null) continue;
                if (city.heat < cfg.copStopHeatThreshold) continue;
                if (!PlayerOwnsAnySite(city)) continue;
                int sentence = CivicRules.JailTicksFor(city, cfg); // L6: friendly judge pillar halves the sentence (8 -> 4)
                long until = tick + Math.Max(0, sentence);
                if (until > state.player.jailUntilTick) state.player.jailUntilTick = until;
                city.heat = Clamp(city.heat - cfg.jailHeatRelief, cfg.heatMin, cfg.heatMax);
                SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.Jailed, "cop", OwnerIds.Player,
                    "Jailed in " + CityLabel(catalog, city.cityId) + " for " + SimLog.N(sentence) + " ticks (Heat -" + SimLog.N(cfg.jailHeatRelief) + ").");
                CaseFileRules.AddEvidence(state, cfg, "ev_10", tick); // L9: the booking sheet
                jailed++;
            }
            return jailed;
        }

        private static int Clamp(int value, int min, int max)
        {
            if (max < min) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static string CityLabel(WorldCatalog catalog, string cityId)
        {
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }
    }
}
