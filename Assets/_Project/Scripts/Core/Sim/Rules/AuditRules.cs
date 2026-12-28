using System;

namespace Underlord.Core
{
    /// <summary>
    /// Forensic IRS audits (L7, built on the L5 audit heat). Pure, engine-free, deterministic.
    ///
    /// AuditRules.SeizureAmount: floor(dirtyCash * auditForensicSeizeFraction (20%)) — halved when
    /// the city's judge pillar is friendly (favor >= pillarFavorThreshold, factor
    /// auditJudgeFavorReduction 0.5). AuditRules.ForensicAudit seizes that amount from dirty cash,
    /// resets the city's auditHeat to auditForensicResetHeat (30) and logs an IrsAudit event
    /// ("IRS forensic audit in &lt;City&gt;: $X seized, audit heat reset to 30.").
    ///
    /// TaxRules.ProcessRollover drives the thresholds each day rollover (auditNoticeThreshold 50
    /// and auditWarningThreshold 75 log an IrsNotice event when crossed; reaching
    /// auditAuditThreshold 100 calls ForensicAudit).
    /// </summary>
    public static class AuditRules
    {
        /// <summary>Structural cap for auditHeat (SaveMigration.Normalise uses it when no BalanceConfig is at hand).</summary>
        public const int AuditHeatCap = 100;

        /// <summary>Dollars a forensic audit seizes from dirty cash (0 for no dirty cash). Judge favor halves it.</summary>
        public static int SeizureAmount(int dirtyCash, CityState city, BalanceConfig cfg)
        {
            if (dirtyCash <= 0 || cfg == null) return 0;
            double fraction = cfg.auditForensicSeizeFraction;
            if (fraction <= 0.0) return 0;
            if (fraction > 1.0) fraction = 1.0;
            if (CivicRules.FavorActive(city, PillarIds.Judge, cfg))
            {
                double reduction = cfg.auditJudgeFavorReduction;
                if (reduction < 0.0) reduction = 0.0;
                if (reduction > 1.0) reduction = 1.0;
                fraction *= (1.0 - reduction);
            }
            int seize = (int)Math.Floor(dirtyCash * fraction + 1e-9);
            if (seize > dirtyCash) seize = dirtyCash;
            return seize < 0 ? 0 : seize;
        }

        /// <summary>
        /// Runs a forensic audit on one city: seizes SeizureAmount from player dirty cash, resets
        /// city.auditHeat to min(auditForensicResetHeat, auditHeatMax) and logs an IrsAudit event.
        /// Returns the dollars seized.
        /// </summary>
        public static int ForensicAudit(WorldState state, CityState city, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || state.player == null || city == null || cfg == null) return 0;
            int seized = SeizureAmount(state.player.dirtyCash, city, cfg);
            if (seized > 0) state.player.dirtyCash -= seized;
            int reset = cfg.auditForensicResetHeat;
            int max = cfg.auditHeatMax > 0 ? cfg.auditHeatMax : AuditHeatCap;
            if (reset < 0) reset = 0;
            if (reset > max) reset = max;
            city.auditHeat = reset;
            SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.IrsAudit, "irs", OwnerIds.Player,
                "IRS forensic audit in " + CityLabel(catalog, city.cityId) + ": $" + SimLog.N(seized) + " seized, audit heat reset to " + SimLog.N(reset) + ".");
            return seized;
        }

        private static string CityLabel(WorldCatalog catalog, string cityId)
        {
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }
    }
}
