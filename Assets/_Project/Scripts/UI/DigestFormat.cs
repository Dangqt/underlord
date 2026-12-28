using System;
using System.Collections.Generic;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free text helpers for the "While you were away…" digest (no UnityEngine
    /// types). Event lines reuse PhoneFormat.EventLine (day/clock from GameClock via
    /// BalanceConfig); nothing here decides gameplay or holds balance numbers.
    /// </summary>
    public static class DigestFormat
    {
        public const string Title = "While you were away\u2026";
        public const string Hint = "[Enter] Continue";
        public const string ContinueLabel = "Continue";
        public const string EmptyEventsLine = "Nothing happened while you were away.";
        public const int MaxEvents = 8;

        /// <summary>True when the digest has something to say (offline ticks elapsed or events logged).</summary>
        public static bool ShouldShow(int ticks, int eventCount)
        {
            return ticks > 0 || eventCount > 0;
        }

        /// <summary>"1 tick passed" / "N ticks passed"; "" when ticks &lt;= 0 (line hidden).</summary>
        public static string TicksLine(int ticks)
        {
            if (ticks <= 0) return "";
            if (ticks == 1) return "1 tick passed";
            return ticks.ToString(System.Globalization.CultureInfo.InvariantCulture) + " ticks passed";
        }

        /// <summary>"[Day 3 · 14:00] Summary" (PhoneFormat.EventLine: legacy rows unchanged, Leap 2 event rows tagged and clipped to 64); null event -> "".</summary>
        public static string EventLine(WorldEvent evt, BalanceConfig cfg)
        {
            return PhoneFormat.EventLine(evt, cfg);
        }

        /// <summary>
        /// Feed lines for the digest, newest first: iterates the event list from the end and keeps
        /// up to min(maxRows, MaxEvents) non-empty lines. Events in a catch-up list arrive oldest
        /// first (State.log order), so the last list entry is the newest.
        /// </summary>
        public static List<string> BuildFeed(IReadOnlyList<WorldEvent> events, BalanceConfig cfg, int maxRows)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            List<string> lines = new List<string>();
            int cap = maxRows < 0 ? 0 : maxRows;
            if (cap > MaxEvents) cap = MaxEvents;
            if (events == null) return lines;

            for (int i = events.Count - 1; i >= 0 && lines.Count < cap; i--)
            {
                string line = EventLine(events[i], cfg);
                if (!string.IsNullOrEmpty(line)) lines.Add(line);
            }
            return lines;
        }
    }
}
