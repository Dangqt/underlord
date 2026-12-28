using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>
    /// Basic convoys + physical smuggling risk (L6 + L7). Pure, engine-free, deterministic.
    ///
    /// A convoy (PlayerProgress.convoys; ConvoyState) moves `units` of one product from one city's
    /// back-room crate (CityState.crate — the same storage the sites/producers use) to another
    /// city's crate.
    ///
    /// Dispatch  GameManager.TryDispatchConvoy(fromCityId, toCityId, productId, units) ->
    ///           ConvoyRules.Dispatch: both cities exist, from != to, product exists, units >= 1,
    ///           destination reachable through CityData.neighbors (BFS hops, -1 unreachable), the
    ///           source city's crate holds at least `units` of the product (removed front-first
    ///           across stacks). Id "convoy_&lt;n&gt;" (n = convoys.Count + 1). Travel ticks =
    ///           RouteData.travelTicks when a route for the pair has travelTicks > 0, else
    ///           hops * BalanceConfig.travelTicks. arriveTick = tick + travelTicks; status en_route.
    ///
    /// Tick      LogisticsSim.Tick -> ConvoyRules.Tick: for each en_route convoy with tick >=
    ///           arriveTick:
    ///             risk = RouteRisk(from, to) - LtDriverRiskReduction(from city), clamped 0..1
    ///                    RouteRisk = direct route's baseInterdictionRisk + weighStations.Count * weighStationRiskPerCheck.
    ///             roll = DeterministicRng(toCityId, tick, RngSalts.ConvoyInterdiction).NextInt(10000)
    ///             intercepted when roll < risk * 10000:
    ///                 lost = max(1, floor(units * convoyInterceptLossFraction)) (1 when units > 0),
    ///                 remaining units are still delivered to the destination crate, status
    ///                 "intercepted", ConvoyIntercepted event.
    ///             otherwise: each weigh station on the direct route rolls WeighStationRules
    ///                 (inspection -> dirty fine + WeighStationInspection event), all units are
    ///                 delivered to the destination crate, status "arrived", ConvoyArrived event.
    ///           Delivered units are stored as the product's standard quality percent (100).
    ///           Arrived / intercepted convoys stay in the list as history.
    /// </summary>
    public static class ConvoyRules
    {
        /// <summary>Shortest hop count between two cities through CityData.neighbors (0 = same city), or -1 when unreachable.</summary>
        public static int RouteDistance(WorldCatalog catalog, string fromCityId, string toCityId)
        {
            if (catalog == null || string.IsNullOrEmpty(fromCityId) || string.IsNullOrEmpty(toCityId)) return -1;
            if (fromCityId == toCityId) return 0;
            if (catalog.FindCity(fromCityId) == null || catalog.FindCity(toCityId) == null) return -1;
            List<string> visited = new List<string>();
            List<string> frontier = new List<string>();
            frontier.Add(fromCityId);
            visited.Add(fromCityId);
            int distance = 0;
            while (frontier.Count > 0)
            {
                distance++;
                List<string> next = new List<string>();
                for (int i = 0; i < frontier.Count; i++)
                {
                    CityData city = catalog.FindCity(frontier[i]);
                    if (city == null || city.neighbors == null) continue;
                    for (int n = 0; n < city.neighbors.Count; n++)
                    {
                        string neighbor = city.neighbors[n];
                        if (string.IsNullOrEmpty(neighbor) || visited.Contains(neighbor)) continue;
                        if (neighbor == toCityId) return distance;
                        visited.Add(neighbor);
                        next.Add(neighbor);
                    }
                }
                frontier = next;
            }
            return -1;
        }

        /// <summary>Travel ticks for a dispatch: RouteData.travelTicks when authored (> 0), else hops * BalanceConfig.travelTicks (0 when unreachable).</summary>
        public static int TravelTicks(WorldCatalog catalog, BalanceConfig cfg, string fromCityId, string toCityId)
        {
            if (catalog == null || cfg == null) return 0;
            RouteData route = catalog.FindRoute(fromCityId, toCityId);
            if (route != null && route.travelTicks > 0) return route.travelTicks;
            int hops = RouteDistance(catalog, fromCityId, toCityId);
            if (hops <= 0) return 0;
            return hops * Math.Max(0, cfg.travelTicks);
        }

        /// <summary>Weigh-station count on the authored direct route (0 when no route).</summary>
        public static int WeighStationCount(WorldCatalog catalog, string fromCityId, string toCityId)
        {
            return WeighStationRules.StationsFor(catalog, fromCityId, toCityId).Count;
        }

        /// <summary>Base interdiction risk: direct route baseInterdictionRisk + weigh stations * weighStationRiskPerCheck (clamped 0..1).</summary>
        public static float RouteRisk(WorldCatalog catalog, BalanceConfig cfg, string fromCityId, string toCityId)
        {
            if (catalog == null || cfg == null) return 0f;
            double risk = 0.0;
            RouteData route = catalog.FindRoute(fromCityId, toCityId);
            if (route != null && route.baseInterdictionRisk > 0f) risk += route.baseInterdictionRisk;
            risk += WeighStationCount(catalog, fromCityId, toCityId) * Math.Max(0f, cfg.weighStationRiskPerCheck);
            if (risk < 0.0) risk = 0.0;
            if (risk > 1.0) risk = 1.0;
            return (float)risk;
        }

        /// <summary>Route risk for a live state: RouteRisk(catalog, cfg, from, to) + the state_troopers/rico tier bonus from the from-city (LawTierRules).</summary>
        public static float RouteRisk(WorldState state, WorldCatalog catalog, BalanceConfig cfg, string fromCityId, string toCityId)
        {
            float risk = RouteRisk(catalog, cfg, fromCityId, toCityId) + LawTierRules.ConvoyRiskBonus(state, fromCityId, cfg);
            // Narrative update: the Pass Runner boon scales interdiction risk (0.9x).
            if (state != null && state.player != null) risk *= BoonRules.ConvoyRiskMultiplier(state.player, cfg, catalog);
            if (risk < 0f) risk = 0f;
            if (risk > 1f) risk = 1f;
            return risk;
        }

        /// <summary>Counts units of a product across all stacks of a crate.</summary>
        public static int UnitsOf(List<BottleStock> stocks, string productId)
        {
            if (stocks == null || string.IsNullOrEmpty(productId)) return 0;
            int total = 0;
            for (int i = 0; i < stocks.Count; i++)
            {
                BottleStock s = stocks[i];
                if (s != null && s.productId == productId && s.count > 0) total += s.count;
            }
            return total;
        }

        /// <summary>Removes up to `units` of a product from a crate, front-first across stacks; returns the number removed.</summary>
        public static int RemoveUnits(List<BottleStock> stocks, string productId, int units)
        {
            if (stocks == null || string.IsNullOrEmpty(productId) || units <= 0) return 0;
            int removed = 0;
            for (int i = 0; i < stocks.Count && removed < units; i++)
            {
                BottleStock s = stocks[i];
                if (s == null || s.productId != productId || s.count <= 0) continue;
                int take = Math.Min(s.count, units - removed);
                s.count -= take;
                removed += take;
                if (s.count <= 0)
                {
                    stocks.RemoveAt(i);
                    i--;
                }
            }
            return removed;
        }

        /// <summary>Removes up to `units` units of any product from a crate, front-first across stacks; returns the number removed.</summary>
        public static int RemoveAnyUnits(List<BottleStock> stocks, int units)
        {
            if (stocks == null || units <= 0) return 0;
            int removed = 0;
            for (int i = 0; i < stocks.Count && removed < units; i++)
            {
                BottleStock s = stocks[i];
                if (s == null || s.count <= 0) continue;
                int take = Math.Min(s.count, units - removed);
                s.count -= take;
                removed += take;
                if (s.count <= 0)
                {
                    stocks.RemoveAt(i);
                    i--;
                }
            }
            return removed;
        }

        /// <summary>
        /// Creates a convoy from fromCityId's crate to toCityId's crate. Validation/removal only —
        /// GameManager.TryDispatchConvoy wraps this and raises events.
        /// </summary>
        public static CoreResult Dispatch(WorldState state, BalanceConfig cfg, WorldCatalog catalog, string fromCityId, string toCityId, string productId, int units, long tick, out ConvoyState convoy)
        {
            convoy = null;
            if (state == null || state.player == null || cfg == null || catalog == null) return CoreResult.Fail("convoy state unavailable");
            CityState fromCity = state.FindCity(fromCityId);
            if (fromCity == null) return CoreResult.Fail("unknown city: '" + (fromCityId ?? "") + "'");
            CityState toCity = state.FindCity(toCityId);
            if (toCity == null) return CoreResult.Fail("unknown city: '" + (toCityId ?? "") + "'");
            if (fromCityId == toCityId) return CoreResult.Fail("convoy needs two different cities");
            if (catalog.FindProduct(productId) == null) return CoreResult.Fail("unknown product: '" + (productId ?? "") + "'");
            if (units <= 0) return CoreResult.Fail("units must be >= 1");
            int ticks = TravelTicks(catalog, cfg, fromCityId, toCityId);
            ticks = BoonRules.AdjustTravelTicks(ticks, state.player, cfg, catalog);
            if (ticks <= 0) return CoreResult.Fail("no route from '" + fromCityId + "' to '" + toCityId + "'");
            if (fromCity.crate == null) fromCity.crate = new List<BottleStock>();
            int available = UnitsOf(fromCity.crate, productId);
            if (available < units)
            {
                return CoreResult.Fail("not enough '" + productId + "' in '" + fromCityId + "' crate: need " + units.ToString(CultureInfo.InvariantCulture) + ", have " + available.ToString(CultureInfo.InvariantCulture));
            }
            if (state.player.convoys == null) state.player.convoys = new List<ConvoyState>();
            RemoveUnits(fromCity.crate, productId, units);
            ConvoyState created = new ConvoyState();
            created.id = "convoy_" + (state.player.convoys.Count + 1).ToString(CultureInfo.InvariantCulture);
            created.productId = productId;
            created.units = units;
            created.fromCityId = fromCityId;
            created.toCityId = toCityId;
            created.departTick = tick;
            created.arriveTick = tick + ticks;
            created.status = ConvoyStatuses.EnRoute;
            state.player.convoys.Add(created);
            convoy = created;
            return CoreResult.Ok();
        }

        /// <summary>
        /// Tick processing (called from LogisticsSim.Tick): resolves every en_route convoy whose
        /// arriveTick has come. Returns the number of convoys resolved this tick.
        /// </summary>
        public static int Tick(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || cfg == null || catalog == null || state.player == null || state.player.convoys == null) return 0;
            int resolved = 0;
            for (int i = 0; i < state.player.convoys.Count; i++)
            {
                ConvoyState convoy = state.player.convoys[i];
                if (convoy == null || convoy.status != ConvoyStatuses.EnRoute) continue;
                if (tick < convoy.arriveTick) continue;
                ResolveArrival(state, cfg, catalog, convoy, tick);
                resolved++;
            }
            return resolved;
        }

        private static void ResolveArrival(WorldState state, BalanceConfig cfg, WorldCatalog catalog, ConvoyState convoy, long tick)
        {
            float risk = RouteRisk(state, catalog, cfg, convoy.fromCityId, convoy.toCityId);
            risk -= LieutenantRules.DriverRiskReduction(state, convoy.fromCityId, cfg);
            if (risk < 0f) risk = 0f;
            if (risk > 1f) risk = 1f;

            DeterministicRng rng = DeterministicRng.Create(convoy.toCityId, tick, RngSalts.ConvoyInterdiction);
            int roll = rng.NextInt(10000);
            int riskRoll = (int)Math.Floor(risk * 10000.0 + 1e-9);
            bool intercepted = roll < riskRoll;

            int delivered = convoy.units;
            if (intercepted)
            {
                double fraction = cfg.convoyInterceptLossFraction;
                if (fraction < 0.0) fraction = 0.0;
                if (fraction > 1.0) fraction = 1.0;
                int lost = (int)Math.Floor(convoy.units * fraction + 1e-9);
                if (convoy.units > 0 && lost < 1) lost = 1;
                if (lost > convoy.units) lost = convoy.units;
                delivered = convoy.units - lost;
                convoy.status = ConvoyStatuses.Intercepted;
                SimLog.Add(state, cfg, tick, convoy.toCityId, WorldEventTypes.ConvoyIntercepted, "highway", convoy.id,
                    "Convoy to " + CityLabel(catalog, convoy.toCityId) + " intercepted: lost " + SimLog.N(lost) + " of " + SimLog.N(convoy.units) + " units.");
                CaseFileRules.AddEvidence(state, cfg, "ev_03", tick); // L9: the convoy manifest
            }
            else
            {
                List<string> stations = WeighStationRules.StationsFor(catalog, convoy.fromCityId, convoy.toCityId);
                if (stations.Count > 0)
                {
                    float chance = WeighStationRules.InspectionChance(state, cfg, convoy.fromCityId, convoy.toCityId, tick);
                    int chanceRoll = (int)Math.Floor(chance * 1000.0 + 1e-9);
                    for (int k = 0; k < stations.Count; k++)
                    {
                        DeterministicRng stationRng = DeterministicRng.Create(convoy.toCityId, tick, RngSalts.WeighStation + k);
                        if (stationRng.NextInt(1000) >= chanceRoll) continue;
                        int paid = WeighStationRules.PayFine(state, cfg);
                        string station = string.IsNullOrEmpty(stations[k]) ? "weigh station" : stations[k];
                        SimLog.Add(state, cfg, tick, convoy.toCityId, WorldEventTypes.WeighStationInspection, "highway", convoy.id,
                            "Convoy inspected at " + station + ": " + (paid > 0 ? "fine $" + SimLog.N(paid) + "." : "no cash to pay the $" + SimLog.N(cfg.weighStationFine) + " fine."));
                    }
                }
                convoy.status = ConvoyStatuses.Arrived;
                SimLog.Add(state, cfg, tick, convoy.toCityId, WorldEventTypes.ConvoyArrived, "convoy", convoy.id,
                    "Convoy of " + SimLog.N(convoy.units) + " " + ProductLabel(catalog, convoy.productId) + " arrived in " + CityLabel(catalog, convoy.toCityId) + ".");
            }

            if (delivered > 0)
            {
                CityState toCity = state.FindCity(convoy.toCityId);
                if (toCity != null)
                {
                    if (toCity.crate == null) toCity.crate = new List<BottleStock>();
                    int percent = MixCalculator.StandardQualityPercent(cfg);
                    BottleStocks.Add(toCity.crate, convoy.productId, percent, delivered);
                }
            }
        }

        private static string CityLabel(WorldCatalog catalog, string cityId)
        {
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }

        private static string ProductLabel(WorldCatalog catalog, string productId)
        {
            ProductData p = catalog != null ? catalog.FindProduct(productId) : null;
            return p != null && !string.IsNullOrEmpty(p.displayName) ? p.displayName : (productId ?? "");
        }
    }
}
