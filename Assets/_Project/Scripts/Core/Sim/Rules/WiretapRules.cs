using System;

namespace Underlord.Core
{
    /// <summary>
    /// Wiretaps (L5). Pure, engine-free, deterministic.
    ///
    /// GameManager.TryPlaceWiretap(cityId): spends wiretapCost (150) clean cash (fails
    /// "insufficient clean cash: ..."), sets CityState.wiretapUntilTick = tickIndex +
    /// wiretapDurationTicks (72 = 3 days) and logs a wiretap_placed event. A newly placed wiretap
    /// extends an existing window to the new end tick (never shortens it).
    ///
    /// While active (tickIndex &lt; wiretapUntilTick):
    ///   - an undercover buyer roll in that city is revealed and suppressed (UndercoverRules);
    ///   - a sale to an undercover buyer carries no audit-heat penalty;
    ///   - weigh-station inspection chance is reduced by wiretapInspectionReduction (0.10) for
    ///     convoys touching the city (WeighStationRules).
    /// </summary>
    public static class WiretapRules
    {
        /// <summary>True while a wiretap is active in the city (tick &lt; wiretapUntilTick).</summary>
        public static bool IsActive(CityState city, long tick)
        {
            return city != null && tick < city.wiretapUntilTick;
        }

        /// <summary>Ticks left on the wiretap window (0 when none).</summary>
        public static long TicksRemaining(CityState city, long tick)
        {
            if (city == null) return 0;
            long remaining = city.wiretapUntilTick - tick;
            return remaining > 0 ? remaining : 0;
        }

        /// <summary>The end tick a wiretap placed at `tick` would run to (never earlier than an existing window).</summary>
        public static long EndTickAfterPlacing(CityState city, BalanceConfig cfg, long tick)
        {
            int duration = cfg != null && cfg.wiretapDurationTicks > 0 ? cfg.wiretapDurationTicks : 1;
            long end = tick + duration;
            if (city != null && city.wiretapUntilTick > end) end = city.wiretapUntilTick;
            return end;
        }

        /// <summary>Applies a placed wiretap to the city (sets wiretapUntilTick) and returns the new end tick.</summary>
        public static long Place(CityState city, BalanceConfig cfg, long tick)
        {
            if (city == null) return 0;
            long end = EndTickAfterPlacing(city, cfg, tick);
            city.wiretapUntilTick = end;
            return end;
        }
    }
}
