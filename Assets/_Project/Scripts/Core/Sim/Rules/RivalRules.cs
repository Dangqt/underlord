using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Rival rules v1 (L4): the fixed-schedule shakedown raid — a predictable, deterministic
    /// consequence that does not depend on the random FactionAISim rolls.
    ///
    /// Schedule: at every day rollover whose day number is a multiple of
    /// BalanceConfig.rivalRaidIntervalDays (3) — Day 3, 6, 9, ...; the first two days are the
    /// tutorial and never raid. Every city where the player owns at least one site and whose
    /// CityData.threat is >= rivalRaidMinThreat (2) is hit once per raid day:
    ///   - player owns a non-HQ site there: one of those sites is picked deterministically
    ///     (DeterministicRng keyed by cityId + tick + RngSalts.RivalScheduleRaid) and loses
    ///     rivalRaidIntegrityLoss (5) integrity, clamped at 0 (RivalRules never flips ownership);
    ///   - otherwise (HQ only): dirty cash loses min(rivalRaidCashCap (25),
    ///     floor(rivalRaidCashFraction (10%) * dirtyCash)); at 0 dirty cash nothing happens;
    ///   - a "rival_raid" WorldEvent is logged for each hit (site) or theft (cash), so the phone
    ///     feed / AwayDigest shows it.
    /// Called at the start of FactionAISim.Tick (before its rivalStatReference guard), so the
    /// schedule still fires when the random rival expansion is tuned to 0. Deterministic.
    /// </summary>
    public static class RivalRules
    {
        /// <summary>True when this tick is a day rollover on a scheduled raid day (day % rivalRaidIntervalDays == 0; Day 3 is the first).</summary>
        public static bool IsRaidDay(long tick, BalanceConfig cfg)
        {
            if (cfg == null) return false;
            int interval = cfg.rivalRaidIntervalDays;
            if (interval <= 0) return false;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return false;
            int day = GameClock.DayOf(tick, cfg);
            return day >= interval && day % interval == 0;
        }

        /// <summary>Dirty dollars a scheduled shakedown steals when the player holds only HQ sites in the raided city: min(rivalRaidCashCap, floor(rivalRaidCashFraction * dirtyCash)).</summary>
        public static int ScheduledStealAmount(int dirtyCash, BalanceConfig cfg)
        {
            if (dirtyCash <= 0 || cfg == null) return 0;
            double fraction = cfg.rivalRaidCashFraction;
            if (fraction <= 0.0) return 0;
            if (fraction > 1.0) fraction = 1.0;
            int steal = (int)Math.Floor(dirtyCash * fraction + 1e-9);
            if (cfg.rivalRaidCashCap > 0 && steal > cfg.rivalRaidCashCap) steal = cfg.rivalRaidCashCap;
            if (steal > dirtyCash) steal = dirtyCash;
            return steal < 0 ? 0 : steal;
        }

        /// <summary>
        /// Runs the scheduled raids for a day rollover (no-op on any other tick). Returns the
        /// number of raids that landed (one per eligible city that took integrity or cash).
        /// </summary>
        public static int ProcessRollover(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || cfg == null || catalog == null || state.player == null || state.cities == null) return 0;
            if (!IsRaidDay(tick, cfg)) return 0;

            int raids = 0;
            int baseLoss = Math.Max(0, cfg.rivalRaidIntegrityLoss);
            for (int ci = 0; ci < state.cities.Count; ci++)
            {
                CityState city = state.cities[ci];
                if (city == null) continue;
                CityData cityDef = catalog.FindCity(city.cityId);
                if (cityDef == null || cityDef.threat < cfg.rivalRaidMinThreat) continue;
                if (!LawRules.PlayerOwnsAnySite(city)) continue;

                List<BusinessState> targets = new List<BusinessState>();
                if (city.businesses != null)
                {
                    for (int bi = 0; bi < city.businesses.Count; bi++)
                    {
                        BusinessState b = city.businesses[bi];
                        if (b == null || b.owner != OwnerIds.Player) continue;
                        BusinessSiteData site = catalog.FindSite(b.siteId);
                        if (site != null && site.isHQ) continue;
                        targets.Add(b);
                    }
                }

                string actor = RivalActor(city, catalog);
                string cityLabel = CityLabel(catalog, city.cityId);
                if (targets.Count > 0)
                {
                    // L5: enforcer + muscle lieutenants posted to the city blunt the scheduled raid.
                    int loss = baseLoss - LieutenantRules.EnforcerRaidReduction(state, city.cityId, cfg) - LieutenantRules.MuscleRaidReduction(state, city.cityId, cfg);
                    if (loss < 0) loss = 0;
                    DeterministicRng rng = DeterministicRng.Create(city.cityId, tick, RngSalts.RivalScheduleRaid);
                    BusinessState target = targets[rng.NextInt(targets.Count)];
                    target.integrity -= loss;
                    if (target.integrity < 0) target.integrity = 0;
                    SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.RivalRaid, actor, target.siteId,
                        actor + " raided " + SiteLabel(catalog, target) + " in " + cityLabel + " (integrity " + SimLog.N(target.integrity) + ").");
                    raids++;
                }
                else
                {
                    int steal = ScheduledStealAmount(state.player.dirtyCash, cfg);
                    if (steal <= 0) continue;
                    state.player.dirtyCash -= steal;
                    SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.RivalRaid, actor, "",
                        actor + " shook down your operation in " + cityLabel + " ($" + SimLog.N(steal) + " dirty gone).");
                    raids++;
                }
            }
            return raids;
        }

        private static string RivalActor(CityState city, WorldCatalog catalog)
        {
            string factionId = CityControlRules.ResidentRivalFaction(city, catalog);
            if (string.IsNullOrEmpty(factionId) || factionId == OwnerIds.Player || factionId == OwnerIds.Neutral) return "Rival crew";
            FactionData faction = catalog.FindFaction(factionId);
            return faction != null && !string.IsNullOrEmpty(faction.displayName) ? faction.displayName : factionId;
        }

        private static string SiteLabel(WorldCatalog catalog, BusinessState business)
        {
            if (business == null) return "";
            BusinessData def = catalog.FindBusinessByKind(business.kind);
            if (def != null && !string.IsNullOrEmpty(def.displayName)) return def.displayName;
            BusinessSiteData site = catalog.FindSite(business.siteId);
            if (site != null && !string.IsNullOrEmpty(site.sceneBindingId)) return site.sceneBindingId;
            return business.siteId ?? "";
        }

        private static string CityLabel(WorldCatalog catalog, string cityId)
        {
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }
    }
}
