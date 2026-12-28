using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Stage 3 — rival underlinks. Once per tick, per city, a single deterministic roll seeded
    /// from (cityId, tick, RngSalts.FactionExpansion):
    ///   chancePerMille = rivalExpansionBaseChancePerMille * effectiveAggression / rivalStatReference
    ///   effectiveAggression = clamp(underlink.aggression + faction.aggressionBias + city.rivalAggressionBonus, 0, rivalStatMax)
    /// On success one target business whose owner is not the underlink's faction is picked
    /// uniformly from the city's businesses (the RNG stream continues for the pick):
    ///   - neutral target  -> absorbed: owner becomes the faction, integrity restored to max  (rival_expand)
    ///   - other owner     -> raided: integrity -= rng[rivalRaidMinDamage..rivalRaidMaxDamage]    (rival_raid)
    ///                        at integrity &lt;= 0 the site flips to the faction (integrity reset to max,
    ///                        stockpile cleared)                                             (site_flipped)
    /// Before the random rolls, at a day rollover on the fixed raid schedule (every
    /// rivalRaidIntervalDays-th day), RivalRules.ProcessRollover runs the deterministic shakedown
    /// (L4 rival rules v1: -5 integrity on one owned non-HQ site, or a small dirty-cash theft when
    /// the player owns only the HQ) — it also fires when rivalStatReference/expansion are tuned
    /// to 0.
    ///
    /// This stage only moves sites. Who holds the city (HQ + captureControlPercent), player
    /// captures/losses and the run outcome are re-evaluated once per tick in the end-of-tick
    /// finalisation (CityControlRules / RunStateRules.Update, called by WorldSimulator after
    /// LawSim), which logs city_captured / city_lost / city_flipped.
    /// </summary>
    public static class FactionAISim
    {
        public static void Tick(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || cfg == null || catalog == null || state.cities == null) return;

            // L4 rival rules v1: the fixed-schedule shakedown raid (independent of the random rolls below).
            RivalRules.ProcessRollover(state, cfg, catalog, tick);

            if (cfg.rivalStatReference <= 0) return;

            for (int ci = 0; ci < state.cities.Count; ci++)
            {
                CityState city = state.cities[ci];
                if (city == null || string.IsNullOrEmpty(city.underlinkId)) continue;
                UnderlinkData underlink = catalog.FindUnderlink(city.underlinkId);
                if (underlink == null) continue;
                FactionData faction = catalog.FindFaction(underlink.factionId);

                int effectiveAggression = underlink.aggression + (faction != null ? faction.aggressionBias : 0) + city.rivalAggressionBonus;
                if (effectiveAggression < 0) effectiveAggression = 0;
                if (effectiveAggression > cfg.rivalStatMax) effectiveAggression = cfg.rivalStatMax;

                long chancePerMille = (long)cfg.rivalExpansionBaseChancePerMille * effectiveAggression / cfg.rivalStatReference;
                if (chancePerMille <= 0) continue;
                if (chancePerMille > 1000) chancePerMille = 1000;

                DeterministicRng rng = DeterministicRng.Create(city.cityId, tick, RngSalts.FactionExpansion);
                if (rng.NextInt(1000) >= (int)chancePerMille) continue;

                string factionId = !string.IsNullOrEmpty(underlink.factionId) ? underlink.factionId : city.ownerFactionId;
                if (string.IsNullOrEmpty(factionId) || city.businesses == null) continue;

                List<BusinessState> targets = new List<BusinessState>();
                for (int bi = 0; bi < city.businesses.Count; bi++)
                {
                    BusinessState b = city.businesses[bi];
                    if (b != null && b.owner != factionId) targets.Add(b);
                }
                if (targets.Count == 0) continue;

                BusinessState target = targets[rng.NextInt(targets.Count)];
                BusinessSiteData targetSite = catalog.FindSite(target.siteId);
                int integrityMax = targetSite != null && targetSite.integrityMax > 0 ? targetSite.integrityMax : 100;
                string siteLabel = SiteLabel(catalog, target);
                string cityLabel = CityLabel(catalog, city.cityId);
                string actorName = string.IsNullOrEmpty(underlink.displayName) ? underlink.id : underlink.displayName;

                if (target.owner == OwnerIds.Neutral)
                {
                    target.owner = factionId;
                    target.integrity = integrityMax;
                    SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.RivalExpand, underlink.id, target.siteId,
                        actorName + " absorbed " + siteLabel + " in " + cityLabel + ".");
                }
                else
                {
                    int minDamage = cfg.rivalRaidMinDamage > 0 ? cfg.rivalRaidMinDamage : 1;
                    int maxDamage = cfg.rivalRaidMaxDamage >= minDamage ? cfg.rivalRaidMaxDamage : minDamage;
                    int damage = rng.NextRange(minDamage, maxDamage);
                    target.integrity -= damage;
                    if (target.integrity <= 0)
                    {
                        target.owner = factionId;
                        target.integrity = integrityMax;
                        target.stockpile = 0;
                        SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.SiteFlipped, underlink.id, target.siteId,
                            actorName + " seized " + siteLabel + " in " + cityLabel + ".");
                    }
                    else
                    {
                        SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.RivalRaid, underlink.id, target.siteId,
                            actorName + " raided " + siteLabel + " in " + cityLabel + " (integrity " + SimLog.N(target.integrity) + ").");
                    }
                }
            }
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
            CityData c = catalog.FindCity(cityId);
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }
    }
}
