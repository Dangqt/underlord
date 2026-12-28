using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Saved per-city simulation state (plan.html section 02). Every city in the catalog gets
    /// one, playable or abstract. ownerFactionId is a faction id or OwnerIds.Player.
    /// rivalAggressionBonus is an additive extension for strike-driven rival aggression bumps.
    /// crate is the city's back-room crate: flat BottleStock stacks of underling-produced bottles
    /// (additive field, still schemaVersion 1; older saves without it normalise to an empty list).
    /// </summary>
    [Serializable]
    public class CityState
    {
        public string cityId = "";
        public string ownerFactionId = "";
        public string underlinkId = "";
        public int heat = 0;
        public int unrest = 0;
        public int rivalAggressionBonus = 0;
        public List<BusinessState> businesses = new List<BusinessState>();
        public List<BottleStock> crate = new List<BottleStock>();
        /// <summary>L5 tax / audit heat 0..100 (separate from police Heat; TaxRules/AuditRules).</summary>
        public int auditHeat = 0;
        /// <summary>L6 regional supply/demand: one modifier per product (1.0 neutral; 0.75..1.30; MarketRules.Tick).</summary>
        public List<ProductDemand> marketDemand = new List<ProductDemand>();
        /// <summary>L7 multi-district city turf: one entry per CityData.districts entry (DistrictRules.Tick).</summary>
        public List<DistrictState> districtTurf = new List<DistrictState>();
        /// <summary>L6 civic pillars (4 per city: sheriff, judge, mayor, union_boss; CivicRules).</summary>
        public List<PillarState> pillars = new List<PillarState>();
        /// <summary>L5 undercover buyer active while tickIndex &lt; undercoverUntilTick (0 = none; UndercoverRules).</summary>
        public long undercoverUntilTick = 0;
        /// <summary>L5 wiretap active while tickIndex &lt; wiretapUntilTick (0 = none; WiretapRules).</summary>
        public long wiretapUntilTick = 0;
        /// <summary>Wave B (v7): product preference weights (ProductPreference; one per catalog product, seeded by RegularRules.EnsurePreferences: featured-scheme products carry preferenceHomeSchemeWeight).</summary>
        public List<ProductPreference> preferences = new List<ProductPreference>();
        /// <summary>Wave F (v11): dirty dollars already laundered through this city's fronts on the day stamped below (LaunderRules.Apply; 0..capacity).</summary>
        public int launderUsedToday = 0;
        /// <summary>Wave F (v11): tick of the last laundering through this city's fronts (0 = never); the usage counter resets when the day changes.</summary>
        public long launderUsedTick = 0;
    }
}
