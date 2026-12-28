using System;

namespace Underlord.Core
{
    /// <summary>
    /// Pure tick <-> calendar helpers.
    /// INDEXING CONVENTION: tick 0 = Day 1, 00:00. One tick = one in-game hour.
    ///   day  = tick / ticksPerDay + 1        (ticksPerDay = hoursPerDay * ticksPerHour = 24)
    ///   hour = (tick / ticksPerHour) % hoursPerDay
    /// Day 7, 22:00 is therefore tick (7 - 1) * 24 + 22 = 166.
    /// With the default config a new game starts at tick 7 (Day 1, 07:00).
    /// </summary>
    public static class GameClock
    {
        public static long TicksPerDay(BalanceConfig cfg)
        {
            long tpd = (long)cfg.hoursPerDay * cfg.ticksPerHour;
            return tpd > 0 ? tpd : 1;
        }

        public static long TicksPerWeek(BalanceConfig cfg)
        {
            return TicksPerDay(cfg) * Math.Max(1, cfg.weekLengthDays);
        }

        public static long ClampTick(long tick)
        {
            return tick < 0 ? 0 : tick;
        }

        /// <summary>1-based day number (tick 0..23 -> Day 1).</summary>
        public static int DayOf(long tick, BalanceConfig cfg)
        {
            return (int)(ClampTick(tick) / TicksPerDay(cfg)) + 1;
        }

        /// <summary>0..23 hour of day.</summary>
        public static int HourOf(long tick, BalanceConfig cfg)
        {
            long tph = Math.Max(1, cfg.ticksPerHour);
            long hours = ClampTick(tick) / tph;
            return (int)(hours % Math.Max(1, cfg.hoursPerDay));
        }

        /// <summary>Tick at which the given day and hour begin. Day is 1-based; hour is clamped to [0, hoursPerDay).</summary>
        public static long TickFor(int day, int hour, BalanceConfig cfg)
        {
            int d = day < 1 ? 1 : day;
            int h = hour < 0 ? 0 : (hour >= cfg.hoursPerDay ? cfg.hoursPerDay - 1 : hour);
            return (long)(d - 1) * TicksPerDay(cfg) + (long)h * Math.Max(1, cfg.ticksPerHour);
        }

        /// <summary>Night is 19:00-07:00 (nightStartHour inclusive, dayStartHour exclusive).</summary>
        public static bool IsNight(long tick, BalanceConfig cfg)
        {
            int hour = HourOf(tick, cfg);
            return hour >= cfg.nightStartHour || hour < cfg.dayStartHour;
        }

        public static bool IsDay(long tick, BalanceConfig cfg)
        {
            return !IsNight(tick, cfg);
        }

        public static float PhaseMultiplier(long tick, BalanceConfig cfg)
        {
            return IsNight(tick, cfg) ? cfg.nightPhaseMultiplier : cfg.dayPhaseMultiplier;
        }

        /// <summary>Tick a new game starts at (default: Day 1, 07:00 = tick 7).</summary>
        public static long StartTick(BalanceConfig cfg)
        {
            return TickFor(cfg.startDay, cfg.startHour, cfg);
        }

        /// <summary>First tribute tick: Day 7, 22:00 = tick 166 with defaults.</summary>
        public static long TributeDueTick(BalanceConfig cfg)
        {
            return TickFor(cfg.tributeDueDay, cfg.tributeDueHour, cfg);
        }

        /// <summary>Tribute tick for a 0-based week index (0 = first due tick, +1 week each).</summary>
        public static long TributeDueTick(int weekIndex, BalanceConfig cfg)
        {
            return TributeDueTick(cfg) + (long)Math.Max(0, weekIndex) * TicksPerWeek(cfg);
        }

        public static bool IsTributeDueTick(long tick, BalanceConfig cfg)
        {
            long first = TributeDueTick(cfg);
            if (tick < first) return false;
            long week = TicksPerWeek(cfg);
            return week > 0 && (tick - first) % week == 0;
        }

        /// <summary>
        /// True on the tick that begins a new day (00:00): tick 24, 48, ... -> Day 2, 3, ...
        /// Daily rollover rules (Heat decay, laundering, unrest drift) run on these ticks.
        /// </summary>
        public static bool IsDayRolloverTick(long tick, BalanceConfig cfg)
        {
            long tpd = TicksPerDay(cfg);
            return tick > 0 && tick % tpd == 0;
        }

        /// <summary>
        /// Bed: the next 07:00 strictly after the current tick. Before 07:00 today -> today 07:00;
        /// at or after 07:00 -> tomorrow 07:00.
        /// </summary>
        public static long SleepTargetTick(long currentTick, BalanceConfig cfg)
        {
            long tpd = TicksPerDay(cfg);
            long t = ClampTick(currentTick);
            long dayStart = (t / tpd) * tpd;
            long wakeToday = dayStart + (long)cfg.sleepWakeHour * Math.Max(1, cfg.ticksPerHour);
            return t < wakeToday ? wakeToday : wakeToday + tpd;
        }

        /// <summary>
        /// Real seconds per tick actually used by any clock pump: BalanceConfig.secondsPerTickReal
        /// clamped to at least 1 second (a non-positive tunable can never stall or spin real-time ticking).
        /// </summary>
        public static float SecondsPerTickReal(BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            return cfg.secondsPerTickReal < 1 ? 1f : cfg.secondsPerTickReal;
        }

        /// <summary>
        /// Offline catch-up: real seconds elapsed since lastSimUtc -> whole ticks (floor), capped
        /// at offlineCatchUpCapTicks (72). Returns 0 when lastSimUtc is unset (&lt;= 0), when now is
        /// not after lastSimUtc (clock tampering / future lastSimUtc) or when less than one tick elapsed.
        /// </summary>
        public static int OfflineElapsedTicks(long lastSimUtc, long nowUnixSeconds, BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            if (lastSimUtc <= 0 || nowUnixSeconds <= lastSimUtc) return 0;
            double secondsPerTick = SecondsPerTickReal(cfg);
            long elapsedSeconds = nowUnixSeconds - lastSimUtc;
            long ticks = (long)(elapsedSeconds / secondsPerTick); // partial ticks are discarded
            if (ticks <= 0) return 0;
            int cap = cfg.offlineCatchUpCapTicks < 0 ? 0 : cfg.offlineCatchUpCapTicks;
            if (ticks > cap) ticks = cap;
            return (int)ticks;
        }
    }
}
