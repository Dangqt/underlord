using System;

namespace Underlord.Core
{
    /// <summary>
    /// Laundering (plan.html section 05): each player-owned business whose BusinessData has
    /// launderPerDay &gt; 0 converts up to that many dirty dollars into clean dollars per day at
    /// rollover (The Rusty Spur: $250/day). Owning any such front also lifts the dirty cash cap.
    /// Apply() also accumulates PlayerProgress.totalLaundered (T-050; both the rollover call in
    /// EconomySim and the manual GameManager.Launder go through it).
    /// </summary>
    public static class LaunderRules
    {
        /// <summary>Total dirty -> clean capacity per day across all player-owned laundering fronts.</summary>
        public static int DailyCapacity(WorldState state, WorldCatalog catalog)
        {
            return DailyCapacity(state, catalog, null);
        }

        /// <summary>Daily laundering capacity across owned fronts, plus the bookkeeper lieutenant's percentage (L5) when cfg is given.</summary>
        public static int DailyCapacity(WorldState state, WorldCatalog catalog, BalanceConfig cfg)
        {
            if (state == null || state.cities == null || catalog == null) return 0;
            int total = 0;
            for (int i = 0; i < state.cities.Count; i++)
            {
                total += CityCapacity(state, state.cities[i], catalog, cfg);
            }
            return total;
        }

        /// <summary>
        /// Daily capacity of ONE city's owned laundering fronts (sum of launderPerDay) plus the
        /// bookkeeper lieutenant's percentage (applied per city, floored). Wave F: capacity is
        /// tracked per city so each CityState can hold its daily usage stamp.
        /// </summary>
        public static int CityCapacity(WorldState state, CityState city, WorldCatalog catalog, BalanceConfig cfg)
        {
            if (city == null || city.businesses == null || catalog == null) return 0;
            int raw = 0;
            for (int j = 0; j < city.businesses.Count; j++)
            {
                BusinessState b = city.businesses[j];
                if (b == null || b.owner != OwnerIds.Player) continue;
                BusinessData def = catalog.FindBusinessByKind(b.kind);
                if (def != null && def.launderPerDay > 0) raw += def.launderPerDay;
            }
            if (raw <= 0) return 0;
            if (state != null && state.player != null && cfg != null)
            {
                int percent = LieutenantRules.BookkeeperLaunderPercent(state, cfg);
                if (percent > 0) raw += (int)((long)raw * percent / 100);
            }
            // City trait (CityTraitRules.ApplyLaunder, launderPct): the city's fronts hold more or
            // less dirty per day. The single launder-capacity call site (DailyCapacity /
            // RemainingCapacity / Apply all read CityCapacity).
            return CityTraitRules.ApplyLaunder(raw, catalog.FindCity(city.cityId));
        }

        /// <summary>Dirty dollars already laundered through this city's fronts today (0 once the day changes or never used).</summary>
        public static int UsedToday(CityState city, BalanceConfig cfg, long tick)
        {
            if (city == null || city.launderUsedToday <= 0) return 0;
            if (cfg == null) return city.launderUsedToday;
            if (GameClock.DayOf(city.launderUsedTick, cfg) != GameClock.DayOf(tick, cfg)) return 0;
            return city.launderUsedToday;
        }

        /// <summary>Laundering capacity still unused today across every owned front (Wave F per-day usage cap).</summary>
        public static int RemainingCapacity(WorldState state, WorldCatalog catalog, BalanceConfig cfg, long tick)
        {
            if (state == null || state.cities == null || catalog == null) return 0;
            int total = 0;
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState city = state.cities[i];
                int avail = CityCapacity(state, city, catalog, cfg) - UsedToday(city, cfg, tick);
                if (avail > 0) total += avail;
            }
            return total;
        }

        /// <summary>True when the player owns at least one laundering front (lifts the dirty cash cap).</summary>
        public static bool HasLaunderingFront(WorldState state, WorldCatalog catalog)
        {
            if (state == null || state.cities == null || catalog == null) return false;
            for (int i = 0; i < state.cities.Count; i++)
            {
                if (HasLaunderingFrontInCity(state.cities[i], catalog)) return true;
            }
            return false;
        }

        /// <summary>True when the player owns a laundering front in this city (a player-owned site whose BusinessData.launderPerDay &gt; 0 — the Spur).</summary>
        public static bool HasLaunderingFrontInCity(CityState city, WorldCatalog catalog)
        {
            if (city == null || city.businesses == null || catalog == null) return false;
            for (int j = 0; j < city.businesses.Count; j++)
            {
                BusinessState b = city.businesses[j];
                if (b == null || b.owner != OwnerIds.Player) continue;
                BusinessData def = catalog.FindBusinessByKind(b.kind);
                if (def != null && def.launderPerDay > 0) return true;
            }
            return false;
        }

        /// <summary>
        /// Converts min(maxDirtyToLaunder, dirtyCash, DailyCapacity) from dirty to clean and adds
        /// the amount to PlayerProgress.totalLaundered (the lifetime counter behind the Autonomy
        /// Arc's "first_launder" story step; T-050).
        /// Returns the number of clean dollars produced (0 when nothing can be laundered).
        /// </summary>
        public static int Apply(WorldState state, WorldCatalog catalog, int maxDirtyToLaunder)
        {
            return Apply(state, catalog, maxDirtyToLaunder, null);
        }

        /// <summary>Launders up to maxDirtyToLaunder at the daily capacity (with the bookkeeper lieutenant bonus when cfg is given).</summary>
        public static int Apply(WorldState state, WorldCatalog catalog, int maxDirtyToLaunder, BalanceConfig cfg)
        {
            return Apply(state, catalog, maxDirtyToLaunder, cfg, state != null ? state.tickIndex : 0L);
        }

        /// <summary>
        /// Wave F: launders up to maxDirtyToLaunder at the REMAINING daily capacity (each city
        /// tracks launderUsedToday / launderUsedTick, so repeated manual Launder calls in the same
        /// day can no longer exceed the daily capacity; the counter resets when the day changes).
        /// The conversion is drawn from the cities' fronts in city order.
        /// </summary>
        public static int Apply(WorldState state, WorldCatalog catalog, int maxDirtyToLaunder, BalanceConfig cfg, long tick)
        {
            if (state == null || state.player == null || catalog == null) return 0;
            if (maxDirtyToLaunder <= 0 || state.player.dirtyCash <= 0) return 0;
            int capacity = RemainingCapacity(state, catalog, cfg, tick);
            if (capacity <= 0) return 0;
            int convert = Math.Min(maxDirtyToLaunder, capacity);
            convert = Math.Min(convert, state.player.dirtyCash);
            if (convert <= 0) return 0;

            int remaining = convert;
            if (state.cities != null)
            {
                for (int i = 0; i < state.cities.Count && remaining > 0; i++)
                {
                    CityState city = state.cities[i];
                    int avail = CityCapacity(state, city, catalog, cfg) - UsedToday(city, cfg, tick);
                    if (avail <= 0) continue;
                    int take = Math.Min(avail, remaining);
                    city.launderUsedToday = UsedToday(city, cfg, tick) + take;
                    city.launderUsedTick = tick;
                    remaining -= take;
                }
            }
            // No city could be charged (e.g. state without city entries): still convert.
            state.player.dirtyCash -= convert;
            state.player.cleanCash += convert;
            state.player.totalLaundered += convert;
            return convert;
        }
    }
}
