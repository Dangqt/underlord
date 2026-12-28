using System;

namespace Underlord.Core
{
    /// <summary>The four law tiers (L8 ladder ids — contract).</summary>
    public static class LawTiers
    {
        public const string BeatCops = "beat_cops";
        public const string ViceNarcotics = "vice_narcotics";
        public const string StateTroopers = "state_troopers";
        public const string RicoTaskForce = "rico_task_force";

        public static readonly string[] All = { BeatCops, ViceNarcotics, StateTroopers, RicoTaskForce };
    }

    /// <summary>
    /// Law tiers v1 (L8). Pure, engine-free, deterministic.
    ///
    /// LawTierRules.TierFor(state, cityId, cfg) maps a city to its law tier:
    ///   1. case weight >= lawTierRicoCaseWeight (12)          -> rico_task_force
    ///   2. wanted stars >= 3 (Heat >= copStopHeatThreshold)    -> state_troopers
    ///   3. wanted stars == 2 (Heat >= wantedTwoStarHeat)       -> vice_narcotics
    ///   4. wanted stars == 1 and CityData.threat >= lawTierViceThreatThreshold (4) -> vice_narcotics
    ///   5. otherwise                                           -> beat_cops
    /// (stars = LawRules.WantedLevelForHeat(city.heat, cfg); unknown city / null state -> beat_cops).
    ///
    /// Tier effects wired in Core:
    ///   beat_cops      LawSim's daily Heat decay +lawTierBeatHeatDecayBonus (1/day) in the city.
    ///   vice_narcotics LawTierRules.ProcessRollover (day rollover): when the player owns a non-HQ
    ///                  site in the city, one is picked (DeterministicRng(cityId, tick,
    ///                  RngSalts.LawTierRaid)) and loses lawTierViceRaidIntegrityLoss (5) integrity
    ///                  (LawRaid event, "Vice & Narcotics raid in &lt;City&gt;: ...").
    ///   state_troopers ConvoyRules.RouteRisk +lawTierTrooperConvoyRiskBonus (0.10) when the
    ///                  convoy's from-city is state_troopers or rico; WeighStationRules.
    ///                  InspectionChance +lawTierTrooperInspectionBonus (0.10) when either endpoint
    ///                  is state_troopers or rico.
    ///   rico_task_force  LawTierRules.ProcessRollover: on every lawTierRicoIntervalDays-th day
    ///                  rollover (day % 3 == 0) when the player owns a site, seizes floor(dirtyCash *
    ///                  lawTierRicoSeizureFraction (5%)) into the void and files the RICO seizure
    ///                  record (ev_07) — once per rollover (RicoSeizure event, "RICO Task Force
    ///                  seizure in &lt;City&gt;: $X seized.").
    /// </summary>
    public static class LawTierRules
    {
        private static readonly BalanceConfig Defaults = new BalanceConfig();

        private static readonly string[] Labels = { "Beat cops", "Vice & Narcotics", "State Troopers", "RICO Task Force" };

        /// <summary>0..3 for a known tier id, -1 otherwise.</summary>
        public static int RankOf(string tierId)
        {
            if (string.IsNullOrEmpty(tierId)) return -1;
            for (int i = 0; i < LawTiers.All.Length; i++)
            {
                if (LawTiers.All[i] == tierId) return i;
            }
            return -1;
        }

        /// <summary>Human-readable label for a tier id ("Beat cops", "Vice &amp; Narcotics", "State Troopers", "RICO Task Force").</summary>
        public static string LabelFor(string tierId)
        {
            int rank = RankOf(tierId);
            return rank >= 0 ? Labels[rank] : "Beat cops";
        }

        /// <summary>The city's law tier id (LawTiers.*) from case weight, wanted stars and city threat.</summary>
        public static string TierFor(WorldState state, string cityId, BalanceConfig cfg)
        {
            BalanceConfig c = cfg ?? Defaults;
            if (CaseFileRules.TotalWeight(state) >= c.lawTierRicoCaseWeight) return LawTiers.RicoTaskForce;
            CityState city = state != null ? state.FindCity(cityId) : null;
            if (city == null) return LawTiers.BeatCops;
            int stars = LawRules.WantedLevelForHeat(city.heat, c);
            if (stars >= 3) return LawTiers.StateTroopers;
            if (stars >= 2) return LawTiers.ViceNarcotics;
            // The state-level CityState has no threat field: this overload uses Heat + case weight
            // only. Callers with the catalog use the (state, cityId, cfg, catalog) overload, which
            // also escalates a 1-star city with CityData.threat >= lawTierViceThreatThreshold to vice.
            return LawTiers.BeatCops;
        }

        /// <summary>Full mapping including CityData.threat: stars 1 in a city with threat >= lawTierViceThreatThreshold escalates to vice_narcotics.</summary>
        public static string TierFor(WorldState state, string cityId, BalanceConfig cfg, WorldCatalog catalog)
        {
            BalanceConfig c = cfg ?? Defaults;
            if (CaseFileRules.TotalWeight(state) >= c.lawTierRicoCaseWeight) return LawTiers.RicoTaskForce;
            CityState city = state != null ? state.FindCity(cityId) : null;
            CityData cityDef = catalog != null ? catalog.FindCity(cityId) : null;
            int stars = city != null ? LawRules.WantedLevelForHeat(city.heat, c) : 0;
            if (stars >= 3) return LawTiers.StateTroopers;
            if (stars >= 2) return LawTiers.ViceNarcotics;
            if (stars >= 1 && cityDef != null && cityDef.threat >= c.lawTierViceThreatThreshold) return LawTiers.ViceNarcotics;
            return LawTiers.BeatCops;
        }

        /// <summary>True when the tier is state_troopers or rico_task_force (the tiers that escalate convoys and weigh stations).</summary>
        public static bool IsTrooperOrHigher(string tierId)
        {
            int rank = RankOf(tierId);
            return rank >= 2;
        }

        /// <summary>Extra Heat decay for a city: lawTierBeatHeatDecayBonus while its tier is beat_cops, else 0.</summary>
        public static int BeatTierHeatDecayBonus(WorldState state, CityState city, BalanceConfig cfg)
        {
            if (state == null || city == null || cfg == null) return 0;
            if (TierFor(state, city.cityId, cfg) != LawTiers.BeatCops) return 0;
            return Math.Max(0, cfg.lawTierBeatHeatDecayBonus);
        }

        /// <summary>Convoy route risk bonus for a from-city whose tier is state_troopers or rico_task_force.</summary>
        public static float ConvoyRiskBonus(WorldState state, string fromCityId, BalanceConfig cfg)
        {
            if (state == null || cfg == null) return 0f;
            return IsTrooperOrHigher(TierFor(state, fromCityId, cfg)) ? Math.Max(0f, cfg.lawTierTrooperConvoyRiskBonus) : 0f;
        }

        /// <summary>Weigh-station inspection chance bonus when either endpoint city is state_troopers or rico_task_force.</summary>
        public static float InspectionBonus(WorldState state, string fromCityId, string toCityId, BalanceConfig cfg)
        {
            if (state == null || cfg == null) return 0f;
            bool trooper = IsTrooperOrHigher(TierFor(state, fromCityId, cfg)) || IsTrooperOrHigher(TierFor(state, toCityId, cfg));
            return trooper ? Math.Max(0f, cfg.lawTierTrooperInspectionBonus) : 0f;
        }

        /// <summary>
        /// Day-rollover tier actions (vice raids + RICO seizures). Called from LawSim after the Heat
        /// decay (so the tier reflects the decayed Heat). Returns the number of events logged.
        /// </summary>
        public static int ProcessRollover(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || cfg == null || state.cities == null || state.player == null) return 0;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return 0;
            int events = 0;
            bool ricoDone = false;
            int day = GameClock.DayOf(tick, cfg);
            for (int ci = 0; ci < state.cities.Count; ci++)
            {
                CityState city = state.cities[ci];
                if (city == null) continue;
                string tier = TierFor(state, city.cityId, cfg, catalog);
                if (tier == LawTiers.ViceNarcotics && city.businesses != null)
                {
                    if (!LawRules.PlayerOwnsAnySite(city)) continue;
                    BusinessState[] targets = OwnedNonHq(city, catalog);
                    if (targets.Length == 0) continue;
                    DeterministicRng rng = DeterministicRng.Create(city.cityId, tick, RngSalts.LawTierRaid);
                    BusinessState target = targets[rng.NextInt(targets.Length)];
                    target.integrity -= Math.Max(0, cfg.lawTierViceRaidIntegrityLoss);
                    if (target.integrity < 0) target.integrity = 0;
                    SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.LawRaid, LawTiers.ViceNarcotics, target.siteId,
                        LabelFor(LawTiers.ViceNarcotics) + " raid in " + CityLabel(catalog, city.cityId) + ": " + SiteLabel(catalog, target) + " integrity " + SimLog.N(target.integrity) + ".");
                    events++;
                }
                else if (tier == LawTiers.RicoTaskForce && !ricoDone && cfg.lawTierRicoIntervalDays > 0 && day % cfg.lawTierRicoIntervalDays == 0 && LawRules.PlayerOwnsAnySite(city))
                {
                    ricoDone = true;
                    int seize = 0;
                    if (state.player.dirtyCash > 0)
                    {
                        double fraction = cfg.lawTierRicoSeizureFraction;
                        if (fraction < 0.0) fraction = 0.0;
                        if (fraction > 1.0) fraction = 1.0;
                        seize = (int)Math.Floor(state.player.dirtyCash * fraction + 1e-9);
                        if (seize < 0) seize = 0;
                        if (seize > state.player.dirtyCash) seize = state.player.dirtyCash;
                        state.player.dirtyCash -= seize;
                    }
                    CaseFileRules.AddEvidence(state, cfg, "ev_07", tick);
                    SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.RicoSeizure, LawTiers.RicoTaskForce, "",
                        LabelFor(LawTiers.RicoTaskForce) + " seizure in " + CityLabel(catalog, city.cityId) + ": $" + SimLog.N(seize) + " seized.");
                    events++;
                }
            }
            return events;
        }

        private static BusinessState[] OwnedNonHq(CityState city, WorldCatalog catalog)
        {
            int count = 0;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b == null || b.owner != OwnerIds.Player) continue;
                BusinessSiteData site = catalog != null ? catalog.FindSite(b.siteId) : null;
                if (site != null && site.isHQ) continue;
                count++;
            }
            BusinessState[] result = new BusinessState[count];
            int at = 0;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b == null || b.owner != OwnerIds.Player) continue;
                BusinessSiteData site = catalog != null ? catalog.FindSite(b.siteId) : null;
                if (site != null && site.isHQ) continue;
                result[at++] = b;
            }
            return result;
        }

        private static string SiteLabel(WorldCatalog catalog, BusinessState business)
        {
            BusinessData def = catalog != null ? catalog.FindBusinessByKind(business.kind) : null;
            if (def != null && !string.IsNullOrEmpty(def.displayName)) return def.displayName;
            return business.siteId ?? "";
        }

        private static string CityLabel(WorldCatalog catalog, string cityId)
        {
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }
    }
}
