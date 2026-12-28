using System;

namespace Underlord.Core
{
    /// <summary>
    /// Undercover buyers (L5). Pure, engine-free, deterministic (seeded by cityId + tick).
    ///
    /// At every day rollover UndercoverRules.RollAtRollover rolls once per city where the player
    /// owns at least one site: DeterministicRng(cityId, tick, RngSalts.Undercover).NextInt(1000) &lt;
    /// undercoverChancePerMille (50 = 5%). A hit while a wiretap is active in the city
    /// (WiretapRules.IsActive) is revealed and suppressed: an UndercoverBuyer event is logged
    /// ("&lt;City&gt; wiretap flagged an undercover buyer; they backed off.") and no window opens.
    /// Otherwise the buyer goes active for undercoverDurationTicks (24): CityState.undercoverUntilTick
    /// = tick + duration.
    ///
    /// While active (tickIndex &lt; undercoverUntilTick), the next player sale in that city
    /// (GameManager.Sell -> ApplySalePenalty) adds auditUndercoverGain (15) audit heat, clears the
    /// window and returns the heat added so GameManager logs the UndercoverBuyer event
    /// ("Undercover buyer in &lt;City&gt;: sale flipped, audit heat +15."). An active wiretap
    /// suppresses the penalty. A buyer who is never sold to simply expires when the tick passes
    /// undercoverUntilTick.
    /// </summary>
    public static class UndercoverRules
    {
        /// <summary>True while an undercover buyer is active in the city (tick &lt; undercoverUntilTick).</summary>
        public static bool IsActive(CityState city, long tick)
        {
            return city != null && tick < city.undercoverUntilTick;
        }

        /// <summary>Ticks left on the active buyer window (0 when none).</summary>
        public static long TicksRemaining(CityState city, long tick)
        {
            if (city == null) return 0;
            long remaining = city.undercoverUntilTick - tick;
            return remaining > 0 ? remaining : 0;
        }

        /// <summary>
        /// Day rollover: rolls the undercover buyer for every city where the player owns a site.
        /// Returns the number of buyers activated (suppressed hits by a wiretap are not counted).
        /// </summary>
        public static int RollAtRollover(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || cfg == null || state.cities == null || state.player == null) return 0;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return 0;
            int chance = cfg.undercoverChancePerMille;
            if (chance <= 0) return 0;
            if (chance > 1000) chance = 1000;
            int duration = cfg.undercoverDurationTicks > 0 ? cfg.undercoverDurationTicks : 1;
            int activated = 0;
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState city = state.cities[i];
                if (city == null) continue;
                if (!LawRules.PlayerOwnsAnySite(city)) continue;
                if (tick < city.undercoverUntilTick) continue; // one buyer at a time; an old one expires on its own
                DeterministicRng rng = DeterministicRng.Create(city.cityId, tick, RngSalts.Undercover);
                int roll = rng.NextInt(1000);
                if (roll >= chance) continue;
                if (WiretapRules.IsActive(city, tick))
                {
                    SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.UndercoverBuyer, "wiretap", OwnerIds.Player,
                        CityLabel(catalog, city.cityId) + " wiretap flagged an undercover buyer; they backed off.");
                    continue;
                }
                city.undercoverUntilTick = tick + duration;
                activated++;
            }
            return activated;
        }

        /// <summary>
        /// A sale in `city` at `tick`: when a buyer is active and no wiretap suppresses them, adds
        /// auditUndercoverGain audit heat (clamped to auditHeatMax), clears the buyer window and
        /// returns the heat added; otherwise returns 0 and changes nothing.
        /// </summary>
        public static int ApplySalePenalty(WorldState state, CityState city, BalanceConfig cfg, long tick)
        {
            if (state == null || city == null || cfg == null) return 0;
            if (!IsActive(city, tick)) return 0;
            if (WiretapRules.IsActive(city, tick)) return 0;
            int max = cfg.auditHeatMax > 0 ? cfg.auditHeatMax : AuditRules.AuditHeatCap;
            int before = city.auditHeat;
            int after = before + Math.Max(0, cfg.auditUndercoverGain);
            if (after > max) after = max;
            if (after < 0) after = 0;
            city.auditHeat = after;
            city.undercoverUntilTick = 0;
            CaseFileRules.AddEvidence(state, cfg, "ev_02", tick); // L9: an undercover buyer is evidence
            return after - before;
        }

        private static string CityLabel(WorldCatalog catalog, string cityId)
        {
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }
    }
}
