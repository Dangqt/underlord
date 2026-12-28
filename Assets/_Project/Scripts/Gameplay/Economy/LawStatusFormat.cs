using System;
using System.Globalization;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>Visual tone of the HUD law-status chip: muted (clear + elevated Heat), amber (chasing), red (lethal / jailed).</summary>
    public enum LawChipTone
    {
        Muted = 0,
        Amber = 1,
        Red = 2
    }

    /// <summary>
    /// T-04 — engine-free copy + thresholds for the HUD law-status chip (wanted / jail / wake
    /// line). Pure BCL, namespace Underlord.UI, assembly UL.Gameplay (like the other *Format
    /// helpers). Reads only Core data passed in (InvestigationStates ids, BalanceConfig for tick
    /// length / hour clock); never writes state. The long-form state sentences live in
    /// LawPromptFormat (Frankie's) — this chip uses its own short uppercase labels that fit the
    /// 420 × 40 pill:
    ///
    ///   clear (heat &lt; 25)              "CLEAR · Heat 12"   (hidden on the HUD: Visible false)
    ///   clear (heat &gt;= 25)             "Heat 34"           (muted, visible)
    ///   investigating                   "INVESTIGATING · Heat 34"   (amber)
    ///   wanted                          "WANTED · until 04:00"      (amber; "WANTED" when no expiry)
    ///   wanted_dead_or_alive            "WANTED DEAD OR ALIVE · 6 h left" (red; bare label when expired)
    ///   under_arrest (jailed)           "ARRESTED · wake at 07:00 (4 h)" (red; "ARRESTED" once out)
    ///
    /// Visible(state, heat): true for investigating / wanted / wanted_dead_or_alive / under_arrest
    /// at any heat; for clear (and unknown / empty ids, normalised to clear) only when
    /// heat &gt;= ClearHeatThreshold (25). Visible(state, heat, jailedUntilTick, tick) is also true
    /// while a jail sentence is running (jailedUntilTick &gt; tick), and ChipText/ToneFor treat a
    /// running sentence as arrested even if the state id has not flipped yet.
    ///
    /// Times: ticks are Core ticks (BalanceConfig.ticksPerHour = 1 → one in-game hour per tick;
    /// at 4, three ticks read "45 min"). HourClock shows the 0..23 hour of a tick as "HH:00"
    /// ("until 04:00" = the hour of wantedUntilTick, same clock GameClock.HourOf uses).
    /// WakeLine(tick, jailUntilTick, cfg) → "You wake at 07:00 — 4 h left" ("" when not jailed).
    /// ChipText is clipped to MaxChipLength (40), WakeLine to MaxWakeLength (40) with "…".
    /// Everything is null-safe (null cfg → ticksPerHour 1 / 24 h day; negative ticks / heat clamp).
    /// </summary>
    public static class LawStatusFormat
    {
        public const int ClearHeatThreshold = 25;
        public const int MaxHeat = 100;
        public const int MaxChipLength = 40;
        public const int MaxWakeLength = 40;

        public const string ClearWord = "CLEAR";
        public const string InvestigatingWord = "INVESTIGATING";
        public const string WantedWord = "WANTED";
        public const string WantedDeadOrAliveWord = "WANTED DEAD OR ALIVE";
        public const string ArrestedWord = "ARRESTED";
        public const string HeatWord = "Heat ";
        public const string UntilPrefix = "until ";
        public const string LeftSuffix = " left";
        public const string WakeAtPrefix = "wake at ";
        public const string YouWakePrefix = "You wake at ";
        public const string WakeLineSeparator = " — ";

        public const string IconWanted = "wanted";
        public const string IconWantedDeadOrAlive = "wanted_dead_or_alive";
        public const string IconJail = "jail";
        public const string IconHeat = "heat";

        private const string Sep = " · ";
        private const string Ellipsis = "\u2026";

        // ------------------------------------------------------------------ state helpers

        /// <summary>Normalised state id: known InvestigationStates ids pass through, anything else (null / "" / unknown) is "clear".</summary>
        public static string NormalizeState(string stateName)
        {
            return InvestigationStates.Normalise((stateName ?? "").Trim().ToLowerInvariant());
        }

        /// <summary>Suspicion clamped to 0..100.</summary>
        public static int ClampHeat(int heat)
        {
            if (heat < 0) return 0;
            if (heat > MaxHeat) return MaxHeat;
            return heat;
        }

        /// <summary>Effective state used for copy/tone: a running jail sentence (jailedUntilTick &gt; tick) reads as under_arrest.</summary>
        public static string EffectiveState(string stateName, long jailedUntilTick, long tick)
        {
            string state = NormalizeState(stateName);
            if (jailedUntilTick > tick && state != InvestigationStates.Wanted && state != InvestigationStates.WantedDeadOrAlive)
                return InvestigationStates.UnderArrest;
            return state;
        }

        // ------------------------------------------------------------------ visibility / tone

        /// <summary>
        /// True when the chip should show: investigating / wanted / wanted_dead_or_alive /
        /// under_arrest always; clear (and unknown / empty, normalised to clear) only when
        /// heat &gt;= ClearHeatThreshold (25).
        /// </summary>
        public static bool Visible(string stateName, int heat)
        {
            switch (NormalizeState(stateName))
            {
                case InvestigationStates.Investigating:
                case InvestigationStates.Wanted:
                case InvestigationStates.WantedDeadOrAlive:
                case InvestigationStates.UnderArrest:
                    return true;
                default:
                    return ClampHeat(heat) >= ClearHeatThreshold;
            }
        }

        /// <summary>Visible(state, heat) or a running jail sentence (jailedUntilTick &gt; tick).</summary>
        public static bool Visible(string stateName, int heat, long jailedUntilTick, long tick)
        {
            return jailedUntilTick > tick || Visible(stateName, heat);
        }

        /// <summary>Tone for a state id: clear → muted; investigating / wanted → amber; wanted_dead_or_alive / under_arrest → red.</summary>
        public static LawChipTone ToneFor(string stateName)
        {
            switch (NormalizeState(stateName))
            {
                case InvestigationStates.Investigating:
                case InvestigationStates.Wanted:
                    return LawChipTone.Amber;
                case InvestigationStates.WantedDeadOrAlive:
                case InvestigationStates.UnderArrest:
                    return LawChipTone.Red;
                default:
                    return LawChipTone.Muted;
            }
        }

        /// <summary>Tone for a state + jail window: a running sentence (or under_arrest) is red.</summary>
        public static LawChipTone ToneFor(string stateName, long jailedUntilTick, long tick)
        {
            return ToneFor(EffectiveState(stateName, jailedUntilTick, tick));
        }

        // ------------------------------------------------------------------ chip copy

        /// <summary>
        /// Chip line (&lt;= MaxChipLength 40):
        ///   "CLEAR · Heat 12" / "Heat 34" (clear at/above 25) / "INVESTIGATING · Heat 34" /
        ///   "WANTED · until 04:00" / "WANTED DEAD OR ALIVE · 6 h left" /
        ///   "ARRESTED · wake at 07:00 (4 h)".
        /// </summary>
        public static string ChipText(string stateName, int heat, long wantedUntilTick, long jailedUntilTick, long tick, BalanceConfig cfg)
        {
            string state = EffectiveState(stateName, jailedUntilTick, tick);
            int h = ClampHeat(heat);
            string line;
            switch (state)
            {
                case InvestigationStates.Investigating:
                    line = InvestigatingWord + Sep + HeatWord + I(h);
                    break;
                case InvestigationStates.Wanted:
                    line = wantedUntilTick > tick
                        ? WantedWord + Sep + UntilPrefix + HourClock(wantedUntilTick, cfg)
                        : WantedWord;
                    break;
                case InvestigationStates.WantedDeadOrAlive:
                    line = wantedUntilTick > tick
                        ? WantedDeadOrAliveWord + Sep + TimeLeftText(wantedUntilTick - tick, cfg) + LeftSuffix
                        : WantedDeadOrAliveWord;
                    break;
                case InvestigationStates.UnderArrest:
                    line = jailedUntilTick > tick
                        ? ArrestedWord + Sep + WakeAtPrefix + HourClock(jailedUntilTick, cfg) + " (" + TimeLeftText(jailedUntilTick - tick, cfg) + ")"
                        : ArrestedWord;
                    break;
                default:
                    line = h >= ClearHeatThreshold ? HeatWord + I(h) : ClearWord + Sep + HeatWord + I(h);
                    break;
            }
            return Clip(line, MaxChipLength);
        }

        /// <summary>"" when not jailed; else "You wake at 07:00 — 4 h left" (clipped to MaxWakeLength 40).</summary>
        public static string WakeLine(long tick, long jailUntilTick, BalanceConfig cfg)
        {
            if (jailUntilTick <= tick) return "";
            string line = YouWakePrefix + HourClock(jailUntilTick, cfg) + WakeLineSeparator + TimeLeftText(jailUntilTick - tick, cfg) + LeftSuffix;
            return Clip(line, MaxWakeLength);
        }

        /// <summary>
        /// Compact duration for a tick count: "0 h" for &lt;= 0, "3 h" for whole hours, and minutes
        /// when the tick length is shorter than an hour ("45 min" at ticksPerHour 4, "1 h 15 min"
        /// when not a whole hour). Null cfg → 1 tick per hour.
        /// </summary>
        public static string TimeLeftText(long ticksLeft, BalanceConfig cfg)
        {
            long ticks = ticksLeft < 0 ? 0 : ticksLeft;
            int tph = cfg != null && cfg.ticksPerHour > 0 ? cfg.ticksPerHour : 1;
            long minutes = ticks * 60L / tph;
            if (minutes <= 0) return "0 h";
            if (minutes < 60) return I(minutes) + " min";
            long hours = minutes / 60L;
            long rem = minutes % 60L;
            if (rem == 0) return I(hours) + " h";
            return I(hours) + " h " + I(rem) + " min";
        }

        /// <summary>0..23 hour of a tick as "HH:00" (GameClock.HourOf; null cfg → 24 h day, 1 tick/hour).</summary>
        public static string HourClock(long tick, BalanceConfig cfg)
        {
            long tph = cfg != null && cfg.ticksPerHour > 0 ? cfg.ticksPerHour : 1;
            long hpd = cfg != null && cfg.hoursPerDay > 0 ? cfg.hoursPerDay : 24;
            long hours = (tick < 0 ? 0 : tick) / tph;
            long hour = hours % hpd;
            if (hour < 0) hour += hpd;
            return ((int)hour).ToString("00", CultureInfo.InvariantCulture) + ":00";
        }

        /// <summary>Icon id for a state: wanted → "wanted", wanted_dead_or_alive → "wanted_dead_or_alive", under_arrest → "jail", else "heat".</summary>
        public static string IconIdFor(string stateName)
        {
            switch (NormalizeState(stateName))
            {
                case InvestigationStates.Wanted: return IconWanted;
                case InvestigationStates.WantedDeadOrAlive: return IconWantedDeadOrAlive;
                case InvestigationStates.UnderArrest: return IconJail;
                default: return IconHeat;
            }
        }

        // ------------------------------------------------------------------ helpers

        private static string I(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Clips text to `max` characters, ending with "…" when cut (max 1 → "…", max &lt;= 0 → "").</summary>
        public static string Clip(string text, int max)
        {
            string s = text ?? "";
            if (max <= 0) return "";
            if (s.Length <= max) return s;
            if (max == 1) return Ellipsis;
            return s.Substring(0, max - 1) + Ellipsis;
        }
    }
}
