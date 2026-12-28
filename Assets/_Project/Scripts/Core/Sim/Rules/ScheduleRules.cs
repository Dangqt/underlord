using System;

namespace Underlord.Core
{
    /// <summary>
    /// Wave A — day schedule spine. Tick = 1 in-game hour, 24 ticks per day, hour = tick % 24
    /// (GameClock.HourOf). Pure, engine-free; all boundaries come from BalanceConfig:
    ///
    ///   Locked   04:00–06:59  clockLockHour .. wakeHour-1   (the live clock is asleep: GameManager
    ///                         .AdvanceTick() refuses; Sleep() wakes at wakeHour)
    ///   Morning  07:00–07:59  wakeHour .. shopsOpenHour-1
    ///   Day      08:00–17:59  shopsOpenHour .. shopsCloseHour-1   (shops open: IsShopOpen)
    ///   Dusk     18:00–20:59  warehouseOpenHour .. curfewHour-1   (warehouse open: IsWarehouseOpen)
    ///   Curfew   21:00–03:59  curfewHour .. clockLockHour-1 and 00:00..clockLockHour-1
    ///
    /// With the default BalanceConfig: shopsOpenHour 8, shopsCloseHour 18, warehouseOpenHour 18,
    /// curfewHour 21, clockLockHour 4, wakeHour 7.
    /// Gameplay spawners / the ticker read GameManager.CurrentPhase, IsClockLocked, IsCurfewNow,
    /// IsShopOpenNow, IsWarehouseOpenNow (which delegate here).
    /// </summary>
    public enum SchedulePhase
    {
        Morning = 0,
        Day = 1,
        Dusk = 2,
        Curfew = 3,
        Locked = 4
    }

    public static class ScheduleRules
    {
        /// <summary>Phase of the given tick: Locked, Morning, Day, Dusk or Curfew (see class summary).</summary>
        public static SchedulePhase PhaseOf(long tick, BalanceConfig cfg)
        {
            if (cfg == null) cfg = new BalanceConfig();
            int hour = GameClock.HourOf(tick, cfg);
            if (hour >= cfg.clockLockHour && hour < cfg.wakeHour) return SchedulePhase.Locked;
            if (hour >= cfg.wakeHour && hour < cfg.shopsOpenHour) return SchedulePhase.Morning;
            if (hour >= cfg.shopsOpenHour && hour < cfg.shopsCloseHour) return SchedulePhase.Day;
            if (hour >= cfg.warehouseOpenHour && hour < cfg.curfewHour) return SchedulePhase.Dusk;
            return SchedulePhase.Curfew;
        }

        /// <summary>Shops are open in the Day phase: shopsOpenHour .. shopsCloseHour-1 (08:00–17:59 default).</summary>
        public static bool IsShopOpen(long tick, BalanceConfig cfg)
        {
            if (cfg == null) cfg = new BalanceConfig();
            int hour = GameClock.HourOf(tick, cfg);
            return hour >= cfg.shopsOpenHour && hour < cfg.shopsCloseHour;
        }

        /// <summary>The warehouse is open in the Dusk phase: warehouseOpenHour .. curfewHour-1 (18:00–20:59 default).</summary>
        public static bool IsWarehouseOpen(long tick, BalanceConfig cfg)
        {
            if (cfg == null) cfg = new BalanceConfig();
            int hour = GameClock.HourOf(tick, cfg);
            return hour >= cfg.warehouseOpenHour && hour < cfg.curfewHour;
        }

        /// <summary>Curfew: curfewHour .. clockLockHour-1 (21:00–03:59 default: late evening and the small hours).</summary>
        public static bool IsCurfew(long tick, BalanceConfig cfg)
        {
            if (cfg == null) cfg = new BalanceConfig();
            int hour = GameClock.HourOf(tick, cfg);
            return hour >= cfg.curfewHour || hour < cfg.clockLockHour;
        }

        /// <summary>Clock-locked night: clockLockHour .. wakeHour-1 (04:00–06:59 default).</summary>
        public static bool IsLocked(long tick, BalanceConfig cfg)
        {
            if (cfg == null) cfg = new BalanceConfig();
            int hour = GameClock.HourOf(tick, cfg);
            return hour >= cfg.clockLockHour && hour < cfg.wakeHour;
        }

        /// <summary>The next tick strictly after `tick` whose hour-of-day equals `hour` (0..23). Ticks honoured.</summary>
        public static long NextTickOfHour(long tick, int hour, BalanceConfig cfg)
        {
            if (cfg == null) cfg = new BalanceConfig();
            long tph = Math.Max(1, cfg.ticksPerHour);
            long hoursPerDay = Math.Max(1, cfg.hoursPerDay);
            long current = tick < 0 ? 0 : tick;
            int currentHour = GameClock.HourOf(current, cfg);
            int wanted = ((hour % (int)hoursPerDay) + (int)hoursPerDay) % (int)hoursPerDay;
            int diffHours = wanted - currentHour;
            if (diffHours <= 0) diffHours += (int)hoursPerDay;
            // Align to the start of the current hour first (tick may sit mid-hour when ticksPerHour > 1).
            long hourStart = (current / tph) * tph;
            long target = hourStart + (long)diffHours * tph;
            if (target <= current) target += hoursPerDay * tph;
            return target;
        }

        /// <summary>The next tick strictly after `tick` at wakeHour (the morning the clock unlocks; Sleep's target hour).</summary>
        public static long NextWakeTick(long tick, BalanceConfig cfg)
        {
            return NextTickOfHour(tick, cfg != null ? cfg.wakeHour : 7, cfg);
        }

        /// <summary>The next tick strictly after `tick` at clockLockHour (when the live clock locks).</summary>
        public static long NextLockTick(long tick, BalanceConfig cfg)
        {
            return NextTickOfHour(tick, cfg != null ? cfg.clockLockHour : 4, cfg);
        }

        /// <summary>The next tick strictly after `tick` at curfewHour (when curfew starts).</summary>
        public static long NextCurfewTick(long tick, BalanceConfig cfg)
        {
            return NextTickOfHour(tick, cfg != null ? cfg.curfewHour : 21, cfg);
        }

        /// <summary>The next tick strictly after `tick` at shopsOpenHour (when shops open).</summary>
        public static long NextShopOpenTick(long tick, BalanceConfig cfg)
        {
            return NextTickOfHour(tick, cfg != null ? cfg.shopsOpenHour : 8, cfg);
        }
    }
}
