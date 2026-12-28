using System;

namespace Underlord.Core
{
    /// <summary>
    /// Tax / audit heat v1 (L5) + forensic audit thresholds (L7). Pure, engine-free, deterministic.
    ///
    /// CityState.auditHeat is 0..auditHeatMax (100), separate from police Heat (LawRules.WantedLevel
    /// stays police-only). Called once per day rollover from EconomySim (TaxRules.ProcessRollover):
    ///
    ///   gain  = 0 when the player owns no scheme-tagged ("dirty") front in the city;
    ///           otherwise owned dirty fronts * auditHeatPerDirtyFront (3)
    ///                   + player.dirtyCash / auditHeatDirtyDivisor (250, integer division),
    ///           multiplied by FrontPerkRules.AuditGainMultiplier (no_tell perk: x0.8), floored.
    ///   apply gain > 0  : auditHeat = clamp(auditHeat + gain, 0, auditHeatMax);
    ///         gain == 0 : auditHeat = max(0, auditHeat - auditDecayPerDay) (2, "clean" decay).
    ///   events: crossing auditNoticeThreshold (50) or auditWarningThreshold (75) logs an IrsNotice
    ///           event ("IRS notice ..." / "IRS warning ..."); reaching auditAuditThreshold (100)
    ///           runs AuditRules.ForensicAudit (seize 20% of dirty cash, reset auditHeat to 30,
    ///           IrsAudit event).
    ///
    /// Deterministic, no RNG. Returns the number of forensic audits performed.
    /// </summary>
    public static class TaxRules
    {
        /// <summary>True when the business kind counts as a dirty front for audit purposes (BusinessData.scheme != MoneyScheme.None).</summary>
        public static bool IsDirtyFront(BusinessState business, WorldCatalog catalog)
        {
            if (business == null || catalog == null) return false;
            BusinessData def = catalog.FindBusinessByKind(business.kind);
            return def != null && def.scheme != Underlord.Core.Minigames.MoneyScheme.None;
        }

        /// <summary>How many player-owned dirty fronts (scheme-tagged businesses) sit in the city.</summary>
        public static int DirtyFrontCount(CityState city, WorldCatalog catalog)
        {
            if (city == null || city.businesses == null || catalog == null) return 0;
            int count = 0;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b != null && b.owner == OwnerIds.Player && IsDirtyFront(b, catalog)) count++;
            }
            return count;
        }

        /// <summary>Raw daily audit-heat gain before clamping: dirty fronts * per-front + dirty cash / divisor (0 with no dirty front).</summary>
        public static int DailyGain(WorldState state, CityState city, WorldCatalog catalog, BalanceConfig cfg)
        {
            if (state == null || state.player == null || city == null || cfg == null) return 0;
            int fronts = DirtyFrontCount(city, catalog);
            if (fronts <= 0) return 0;
            long gain = (long)fronts * Math.Max(0, cfg.auditHeatPerDirtyFront);
            if (cfg.auditHeatDirtyDivisor > 0 && state.player.dirtyCash > 0)
            {
                gain += state.player.dirtyCash / cfg.auditHeatDirtyDivisor;
            }
            float multiplier = FrontPerkRules.AuditGainMultiplier(city, catalog);
            if (state != null && city != null && cfg != null && ShellRules.HasShellInCity(state, city.cityId))
            {
                float reduction = cfg.shellAuditHeatReduction;
                if (reduction < 0f) reduction = 0f;
                if (reduction > 1f) reduction = 1f;
                multiplier *= (1f - reduction);
            }
            if (multiplier < 0f) multiplier = 0f;
            int total = (int)Math.Floor(gain * (double)multiplier + 1e-9);
            return total < 0 ? 0 : total;
        }

        /// <summary>
        /// One day rollover: moves every city's auditHeat (gain or clean decay) and fires the
        /// threshold events / forensic audits. Returns the number of forensic audits performed.
        /// </summary>
        public static int ProcessRollover(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || cfg == null || state.player == null || state.cities == null) return 0;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return 0;
            int max = cfg.auditHeatMax > 0 ? cfg.auditHeatMax : AuditRules.AuditHeatCap;
            int audits = 0;
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState city = state.cities[i];
                if (city == null) continue;
                int before = city.auditHeat;
                int gain = DailyGain(state, city, catalog, cfg);
                int after;
                if (gain > 0)
                {
                    after = before + gain;
                    if (after > max) after = max;
                }
                else
                {
                    after = before - Math.Max(0, cfg.auditDecayPerDay);
                    if (after < 0) after = 0;
                }
                city.auditHeat = after;
                if (after > before)
                {
                    if (before < cfg.auditNoticeThreshold && after >= cfg.auditNoticeThreshold)
                    {
                        SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.IrsNotice, "irs", OwnerIds.Player,
                            "IRS notice in " + CityLabel(catalog, city.cityId) + ": audit heat " + SimLog.N(after) + " - the books are getting warm.");
                    }
                    if (before < cfg.auditWarningThreshold && after >= cfg.auditWarningThreshold)
                    {
                        SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.IrsNotice, "irs", OwnerIds.Player,
                            "IRS warning in " + CityLabel(catalog, city.cityId) + ": audit heat " + SimLog.N(after) + " - a forensic audit is close.");
                    }
                }
                if (city.auditHeat >= cfg.auditAuditThreshold)
                {
                    AuditRules.ForensicAudit(state, city, cfg, catalog, tick);
                    audits++;
                }
            }
            return audits;
        }

        private static string CityLabel(WorldCatalog catalog, string cityId)
        {
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }
    }
}
