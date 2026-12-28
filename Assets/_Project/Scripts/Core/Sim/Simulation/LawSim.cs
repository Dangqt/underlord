using System;

namespace Underlord.Core
{
    /// <summary>
    /// Stage 5 — law. Rules from plan.html section 05:
    ///   Heat decay     : -heatDecayPerDay (-3) at day rollover, clamped to [heatMin, heatMax].
    ///   Night cops     : Heat >= copsHeatThreshold (40) -> nightCopsAtThreshold (2) night cops
    ///                    (read by AI spawners through NightCopCount; not a tick mutation).
    ///   Night cop stop : on any night tick (19:00-07:00) with Heat >= copStopHeatThreshold (80):
    ///                    fine = floor(25% of dirty cash), Heat -20. Deterministic, no RNG.
    ///   Jail (L4)      : at a day rollover, LawRules.ProcessRollover books the player for 8 ticks
    ///                    when a city's Heat is still >= copStopHeatThreshold (80) and the player
    ///                    owns a site there (Heat -10, "jailed" event) — checked BEFORE the decay.
    /// </summary>
    public static class LawSim
    {
        public static void Tick(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || cfg == null || state.cities == null) return;
            bool night = GameClock.IsNight(tick, cfg);
            bool dayRollover = GameClock.IsDayRolloverTick(tick, cfg);

            // L4 law v1: jail booking against the Heat at the rollover, before the daily decay.
            if (dayRollover) LawRules.ProcessRollover(state, cfg, catalog, tick);

            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState city = state.cities[i];
                if (city == null) continue;

                if (dayRollover)
                {
                    // L5/L6: decay + smooth_pull perk + friendly sheriff pillar; L8: beat_cops tier +bonus.
                    city.heat = Clamp(city.heat - HeatDecayFor(state, city, cfg, catalog), cfg.heatMin, cfg.heatMax);
                }

                if (night && city.heat >= cfg.copStopHeatThreshold)
                {
                    int fine = FineFor(state.player != null ? state.player.dirtyCash : 0, cfg);
                    if (fine > 0 && state.player != null) state.player.dirtyCash -= fine;
                    city.heat = Clamp(city.heat - cfg.copStopHeatRelief, cfg.heatMin, cfg.heatMax);
                    SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.CopStop, "cop", OwnerIds.Player,
                        "Night cop stop in " + CityLabel(catalog, city.cityId) + ": fined $" + SimLog.N(fine) + ", Heat -" + SimLog.N(cfg.copStopHeatRelief) + ".");
                }
            }

            // L8 law tiers: vice_narcotics raids and rico_task_force seizures at the day rollover
            // (against the post-decay Heat).
            if (dayRollover) LawTierRules.ProcessRollover(state, cfg, catalog, tick);

            // Wave E: law-enforcement / wanted escalation state machine (suspicion, arrest, wanted).
            if (state.player != null) InvestigationRules.Tick(state, cfg, catalog, tick, state.player.currentCityId);
        }

        /// <summary>
        /// Daily Heat decay for one city at the day rollover: heatDecayPerDay + smooth_pull perk +
        /// friendly sheriff pillar + the beat_cops law-tier bonus. The one place the decay is
        /// computed: LawSim.Tick subtracts it and the Sleep Summary projects the overnight move
        /// with it (GameManager.BuildSleepSummary).
        /// </summary>
        public static int HeatDecayFor(WorldState state, CityState city, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (city == null || cfg == null) return 0;
            return cfg.heatDecayPerDay + FrontPerkRules.HeatDecayBonus(city, catalog) + CivicRules.HeatDecayBonus(city, cfg)
                + LawTierRules.BeatTierHeatDecayBonus(state, city, cfg);
        }

        /// <summary>Night cop stop fine on dirty cash: floor(dirty * copStopFineDirtyFraction).</summary>
        public static int FineFor(int dirtyCash, BalanceConfig cfg)
        {
            if (dirtyCash <= 0 || cfg == null) return 0;
            double fraction = cfg.copStopFineDirtyFraction;
            if (fraction <= 0.0) return 0;
            if (fraction > 1.0) fraction = 1.0;
            int fine = (int)Math.Floor(dirtyCash * fraction + 1e-9);
            if (fine > dirtyCash) fine = dirtyCash;
            return fine < 0 ? 0 : fine;
        }

        /// <summary>Night cops to spawn in a city at its current Heat: 2 when Heat >= 40, else 0.</summary>
        public static int NightCopCount(CityState city, BalanceConfig cfg)
        {
            if (city == null || cfg == null) return 0;
            return city.heat >= cfg.copsHeatThreshold ? cfg.nightCopsAtThreshold : 0;
        }

        /// <summary>True when a night cop stop is due for this city at this tick (night + Heat >= 80).</summary>
        public static bool IsCopStopDue(CityState city, long tick, BalanceConfig cfg)
        {
            if (city == null || cfg == null) return false;
            return GameClock.IsNight(tick, cfg) && city.heat >= cfg.copStopHeatThreshold;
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
