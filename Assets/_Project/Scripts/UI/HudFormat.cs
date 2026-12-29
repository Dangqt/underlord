using System;
using System.Globalization;
using System.Text;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free text formatting for the HUD (no UnityEngine types) so every readout is
    /// deterministic and can be covered by EditMode tests later. Invariant culture only.
    ///
    /// Conventions:
    ///   Money(1234)                  -> "$1,234"   (whole dollars, no cents, negative -> "-$1,234")
    ///   LabeledMoney("Clean", 1234)  -> "Clean $1,234"
    ///   Stat("Respect", 10)          -> "Respect 10"
    ///   StatMissing("Heat")          -> "Heat —"
    ///   Prompt("E", "Use the still") -> "[E] Use the still"  (empty prompt -> "" = hidden)
    ///   DayClock(31, cfg)            -> "Day 2 · 07:00"      (tick 0 = Day 1, 00:00; whole-hour overload, always :00 at ticksPerHour 1)
    ///   DayClock(31, 0.5f, cfg)      -> "Day 2 · 07:30"      (tick + sub-hour fraction for the live clock)
    ///   PhaseLabel(31, cfg)          -> "Day" | "Night"      (GameClock.IsNight)
    ///   PhaseHint(tick, cfg)         -> "Day · shops open" / "Curfew · shops shut" / "Morning · shops open at 08:00"
    ///                                   / "Dusk · warehouse open" / "Locked · go to bed"  (ScheduleRules phase, hands-loop §1.2)
    ///   DayClockWithPhase(tick, cfg) -> "Day 2 · 14:00 — Day · shops open" (DayClock + " — " + PhaseHint)
    ///   DayClockWithPhase(tick, 0.5f, cfg) -> "Day 2 · 14:30 — Day · shops open" (live minute)
    ///   Clip("long line", 64)        -> trimmed single line, clipped with "…" to at most 64 chars
    /// Labels, key hints and the dash live in the strings passed in; nothing about game balance
    /// (prices, caps, thresholds) is formatted or decided here.
    /// </summary>
    public static class HudFormat
    {
        public const string Separator = " \u00B7 "; // " · "
        public const string Dash = "\u2014";        // " — "
        public const string Ellipsis = "\u2026";    // "…"
        public const string PhaseSeparator = " \u2014 "; // " — " (between the day clock and the schedule hint)

        /// <summary>Maximum characters of a world-event display row body (tag + text), per hud-spec §22 ("rows stay ≤ 64 chars").</summary>
        public const int EventTextMaxChars = 64;

        private const int MinutesPerHour = 60;

        /// <summary>Whole dollars with a leading "$" and invariant thousands separators: "$1,234".</summary>
        public static string Money(int dollars)
        {
            long value = dollars; // long avoids overflow when negating int.MinValue
            if (value < 0)
            {
                return "-$" + (-value).ToString("N0", CultureInfo.InvariantCulture);
            }
            return "$" + value.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>"Clean $1,234". An empty label yields just "$1,234".</summary>
        public static string LabeledMoney(string label, int dollars)
        {
            return JoinLabel(label, Money(dollars));
        }

        /// <summary>"Respect 10". An empty label yields just "10".</summary>
        public static string Stat(string label, int value)
        {
            return JoinLabel(label, value.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>"Heat —" when the value is not available (for example an unknown city id).</summary>
        public static string StatMissing(string label)
        {
            return JoinLabel(label, Dash);
        }

        /// <summary>
        /// Interaction prompt line. Empty or whitespace prompt means "no prompt" -> "".
        /// The key hint is wrapped in brackets unless it is already bracketed or empty.
        /// </summary>
        public static string Prompt(string keyHint, string prompt)
        {
            if (string.IsNullOrWhiteSpace(prompt)) return "";
            string text = prompt.Trim();
            if (string.IsNullOrEmpty(keyHint)) return text;
            string key = keyHint.Trim();
            if (key.Length == 0) return text;
            if (key.StartsWith("[", StringComparison.Ordinal) && key.EndsWith("]", StringComparison.Ordinal))
            {
                return key + " " + text;
            }
            return "[" + key + "] " + text;
        }

        /// <summary>
        /// Single-line display clip for feed / report event rows: CR, LF, TAB and runs of spaces
        /// collapse to one space and the text is trimmed; anything longer than
        /// <paramref name="maxChars"/> is then cut to maxChars - 1 characters (trailing space
        /// trimmed) plus "…" (U+2026), so the result is at most maxChars characters. null or
        /// maxChars &lt;= 0 -&gt; ""; text that already fits comes back flattened and otherwise
        /// unchanged; maxChars == 1 on longer text -&gt; "…". The result never contains CR / LF / TAB.
        /// </summary>
        public static string Clip(string text, int maxChars)
        {
            if (text == null || maxChars <= 0) return "";
            string flat = FlattenLine(text);
            if (flat.Length <= maxChars) return flat;
            if (maxChars == 1) return Ellipsis;
            return flat.Substring(0, maxChars - 1).TrimEnd() + Ellipsis;
        }

        private static string FlattenLine(string text)
        {
            StringBuilder sb = new StringBuilder(text.Length);
            bool pendingSpace = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r' || c == '\n' || c == '\t' || c == ' ')
                {
                    if (sb.Length > 0) pendingSpace = true;
                    continue;
                }
                if (pendingSpace)
                {
                    sb.Append(' ');
                    pendingSpace = false;
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Day number + clock, e.g. "Day 3 · 14:00". tick 0 = Day 1, 00:00.</summary>
        public static string DayClock(long tick, BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            int day = GameClock.DayOf(tick, cfg);
            int hour = GameClock.HourOf(tick, cfg);
            int minute = MinuteOf(tick, cfg);
            return "Day " + day.ToString(CultureInfo.InvariantCulture)
                + Separator + hour.ToString("00", CultureInfo.InvariantCulture)
                + ":" + minute.ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Live day clock with a sub-hour fraction: "Day 3 · 14:37". tick gives the day + hour (GameClock.HourOf),
        /// hourFraction (0..1 through the hour, e.g. WorldTicker.SubTickProgress01) gives the minute
        /// floor(hourFraction * 60) clamped 0..59 (NaN / negative -> ":00"). The whole-hour overload
        /// DayClock(tick, cfg) is unchanged (always ":00" at ticksPerHour 1).
        /// </summary>
        public static string DayClock(long tick, float hourFraction, BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            int day = GameClock.DayOf(tick, cfg);
            int hour = GameClock.HourOf(tick, cfg);
            int minute = MinuteOfHour(hourFraction);
            return "Day " + day.ToString(CultureInfo.InvariantCulture)
                + Separator + hour.ToString("00", CultureInfo.InvariantCulture)
                + ":" + minute.ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Minute within the hour (0..59) for a sub-hour fraction: floor(hourFraction * 60), clamped 0..59.
        /// NaN, infinite or negative fractions yield 0; 0.5 -> 30; 0.9833 -> 58; 1.0 -> 59. Never allocates.
        /// </summary>
        public static int MinuteOfHour(float hourFraction)
        {
            if (float.IsNaN(hourFraction) || float.IsInfinity(hourFraction) || hourFraction <= 0f) return 0;
            if (hourFraction >= 1f) return MinutesPerHour - 1;
            int minute = (int)Math.Floor(hourFraction * MinutesPerHour);
            if (minute < 0) return 0;
            if (minute >= MinutesPerHour) return MinutesPerHour - 1;
            return minute;
        }

        /// <summary>
        /// Schedule hint suffix for a tick (hands-loop.md §1.2, ScheduleRules.PhaseOf):
        /// Morning -> "Morning · shops open at 08:00" (shopsOpenHour from BalanceConfig),
        /// Day -> "Day · shops open", Dusk -> "Dusk · warehouse open",
        /// Curfew -> "Curfew · shops shut", Locked -> "Locked · go to bed" (the brief's HUD copy;
        /// hands-loop §1.2's table writes "— LOCKED" - the brief's wording wins for the day-clock line).
        /// null cfg throws ArgumentNullException.
        /// </summary>
        public static string PhaseHint(long tick, BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            switch (ScheduleRules.PhaseOf(tick, cfg))
            {
                case SchedulePhase.Morning: return "Morning" + Separator + "shops open at " + HourClock(cfg.shopsOpenHour);
                case SchedulePhase.Day: return "Day" + Separator + "shops open";
                case SchedulePhase.Dusk: return "Dusk" + Separator + "warehouse open";
                case SchedulePhase.Locked: return "Locked" + Separator + "go to bed";
                default: return "Curfew" + Separator + "shops shut";
            }
        }

        /// <summary>"Day 3 · 14:00 — Day · shops open" (DayClock + " — " + PhaseHint; hands-loop §5 copy row 1).</summary>
        public static string DayClockWithPhase(long tick, BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            return DayClock(tick, cfg) + PhaseSeparator + PhaseHint(tick, cfg);
        }

        /// <summary>"Day 3 · 14:37 — Day · shops open" (live-minute DayClock + " — " + PhaseHint).</summary>
        public static string DayClockWithPhase(long tick, float hourFraction, BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            return DayClock(tick, hourFraction, cfg) + PhaseSeparator + PhaseHint(tick, cfg);
        }

        /// <summary>24-hour clock text for an hour-of-day: 8 -> "08:00", 18 -> "18:00", 0 -> "00:00" (wraps mod 24).</summary>
        public static string HourClock(int hour)
        {
            int h = ((hour % 24) + 24) % 24;
            return h.ToString("00", CultureInfo.InvariantCulture) + ":00";
        }

        /// <summary>"Day" or "Night" as a word (never colour alone). 19:00-07:00 is night.</summary>
        public static string PhaseLabel(long tick, BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            return GameClock.IsNight(tick, cfg) ? "Night" : "Day";
        }

        private static string JoinLabel(string label, string value)
        {
            if (string.IsNullOrEmpty(label)) return value;
            return label + " " + value;
        }

        /// <summary>
        /// Minute within the hour. Every tick is a whole hour at the default ticksPerHour = 1,
        /// so the minute is always 00; when BalanceConfig.ticksPerHour is increased the hour is
        /// subdivided evenly (ticksPerHour = 2 -> :00 / :30).
        /// </summary>
        private static int MinuteOf(long tick, BalanceConfig cfg)
        {
            int tph = cfg.ticksPerHour;
            if (tph <= 1) return 0;
            long t = GameClock.ClampTick(tick);
            long remainder = t % tph;
            int minutesPerTick = MinutesPerHour / tph;
            return (int)(remainder * minutesPerTick);
        }
    }
}
