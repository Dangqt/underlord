using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Weigh stations (L7). Pure, engine-free, deterministic. Read by ConvoyRules when a convoy
    /// arrives at its destination.
    ///
    /// RouteData.weighStations lists the stations on the authored route (fromCityId -> toCityId);
    /// each station is one inspection check and adds weighStationRiskPerCheck (0.10) to the
    /// convoy's interception risk (ConvoyRules.RouteRisk).
    ///
    /// On arrival, per station k (0-based) the inspection chance is:
    ///     weighStationInspectionChance (0.25)
    ///       - lieutenantDriverRiskReduction from the convoy's from-city (driver lieutenant)
    ///       - wiretapInspectionReduction (0.10) when a wiretap is active at either endpoint
    ///   clamped to [0, 1].
    /// Roll: DeterministicRng(toCityId, tick, RngSalts.WeighStation + k).NextInt(1000) < chance * 1000
    /// -> the convoy is inspected: a fine of weighStationFine (25) dirty dollars is paid if the
    /// player can cover it (min(fine, dirtyCash), never below 0) and a WeighStationInspection event
    /// is logged ("Convoy inspected at &lt;station&gt;: fine $25." or "...: no cash to pay the $25 fine.").
    /// </summary>
    public static class WeighStationRules
    {
        /// <summary>Station names on the authored route fromCityId -> toCityId (empty list when no route / none).</summary>
        public static List<string> StationsFor(WorldCatalog catalog, string fromCityId, string toCityId)
        {
            if (catalog == null) return new List<string>();
            RouteData route = catalog.FindRoute(fromCityId, toCityId);
            if (route == null || route.weighStations == null) return new List<string>();
            return route.weighStations;
        }

        /// <summary>Effective per-station inspection chance after the driver lieutenant and any active wiretap at either endpoint.</summary>
        public static float InspectionChance(WorldState state, BalanceConfig cfg, string fromCityId, string toCityId, long tick)
        {
            if (cfg == null) return 0f;
            double chance = cfg.weighStationInspectionChance;
            chance -= LieutenantRules.DriverRiskReduction(state, fromCityId, cfg);
            if (state != null)
            {
                CityState fromCity = state.FindCity(fromCityId);
                CityState toCity = state.FindCity(toCityId);
                if (WiretapRules.IsActive(fromCity, tick) || WiretapRules.IsActive(toCity, tick))
                {
                    chance -= cfg.wiretapInspectionReduction;
                }
            }
            if (state != null) chance += LawTierRules.InspectionBonus(state, fromCityId, toCityId, cfg);
            if (chance < 0.0) chance = 0.0;
            if (chance > 1.0) chance = 1.0;
            return (float)chance;
        }

        /// <summary>Applies one inspection to the player's dirty cash: pays min(weighStationFine, dirtyCash); returns the fine paid.</summary>
        public static int PayFine(WorldState state, BalanceConfig cfg)
        {
            if (state == null || state.player == null || cfg == null) return 0;
            int fine = Math.Max(0, cfg.weighStationFine);
            int paid = Math.Min(fine, state.player.dirtyCash);
            if (paid < 0) paid = 0;
            state.player.dirtyCash -= paid;
            return paid;
        }
    }
}
