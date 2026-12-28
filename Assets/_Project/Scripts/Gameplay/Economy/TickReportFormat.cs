using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free text helpers for the WorldTicker's cycle report ("Day 3 — what
    /// happened"): no UnityEngine and no Underlord.Core references, only strings / ints / lists
    /// (BCL only), so it can be unit-tested anywhere.
    ///
    /// Assembly note: this file lives under Scripts/Gameplay/Economy/ and therefore compiles into
    /// UL.Gameplay (the namespace matches DigestFormat/PhoneFormat in UL.UI). UL.Tests.EditMode
    /// references UL.Core and UL.Gameplay but not UL.UI, so this is the place where the EditMode
    /// tests can see it; UL.UI (WorldReportUI) references UL.Gameplay and uses it too.
    ///
    /// Caller contract: WorldReportUI turns WorldCycleReport.events into plain event lines (via
    /// DigestFormat.EventLine) and passes the raw numbers here; nothing here decides gameplay or
    /// holds balance numbers.
    /// </summary>
    public static class TickReportFormat
    {
        public const string TitleSuffix = " \u2014 what happened";
        public const string QuietLine = "A quiet day \u2014 nothing moved.";
        public const string Hint = "[Enter] Continue";
        public const string ContinueLabel = "Continue";
        public const int DefaultMaxEventLines = 8;

        /// <summary>"Day 3 — what happened".</summary>
        public static string Title(int day)
        {
            return "Day " + day.ToString(CultureInfo.InvariantCulture) + TitleSuffix;
        }

        /// <summary>Signed whole dollars: "+$48", "-$12", "+$0" (invariant digits, no thousands separator).</summary>
        public static string SignedMoney(int amount)
        {
            if (amount < 0) return "-$" + (-(long)amount).ToString(CultureInfo.InvariantCulture);
            return "+$" + amount.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>"+$48 clean · +$12 dirty" (both parts always shown, signed).</summary>
        public static string MoneyLine(int cleanDelta, int dirtyDelta)
        {
            return SignedMoney(cleanDelta) + " clean \u00b7 " + SignedMoney(dirtyDelta) + " dirty";
        }

        /// <summary>
        /// Production line: "+4 units produced", "+1 unit produced", "-2 units produced",
        /// "-1 unit produced"; "No units produced" for 0.
        /// </summary>
        public static string UnitsLine(int unitsDelta)
        {
            if (unitsDelta == 0) return "No units produced";
            long abs = Math.Abs((long)unitsDelta);
            string count = abs.ToString(CultureInfo.InvariantCulture);
            string unit = abs == 1 ? " unit" : " units";
            if (unitsDelta > 0) return "+" + count + unit + " produced";
            return "-" + count + unit + " produced";
        }

        /// <summary>"24 hours passed" / "1 hour passed"; "" when ticks &lt;= 0.</summary>
        public static string HoursLine(int ticks)
        {
            if (ticks <= 0) return "";
            if (ticks == 1) return "1 hour passed";
            return ticks.ToString(CultureInfo.InvariantCulture) + " hours passed";
        }

        /// <summary>True when nothing moved: no money delta, no unit delta and no events.</summary>
        public static bool IsQuiet(int cleanDelta, int dirtyDelta, int unitsDelta, int eventCount)
        {
            return cleanDelta == 0 && dirtyDelta == 0 && unitsDelta == 0 && eventCount <= 0;
        }

        /// <summary>"+3 more in the phone feed" ("" when totalEvents &lt;= shownEvents).</summary>
        public static string OverflowLine(int totalEvents, int shownEvents)
        {
            int more = totalEvents - shownEvents;
            if (more <= 0) return "";
            return "+" + more.ToString(CultureInfo.InvariantCulture) + " more in the phone feed";
        }

        /// <summary>
        /// The report body as display lines (newline-joined by the UI):
        ///   title;
        ///   quiet cycle (no money, no units, no non-empty event lines) -> title + QuietLine;
        ///   otherwise -> title, income line (only when clean or dirty moved), production line
        ///   (only when units moved), up to maxEventLines non-empty event lines, and an overflow
        ///   line when more events were passed than shown.
        /// maxEventLines &lt;= 0 shows no event lines (the overflow line still counts them).
        /// </summary>
        public static List<string> Build(int day, int cleanDelta, int dirtyDelta, int unitsDelta, IList<string> eventLines, int maxEventLines = DefaultMaxEventLines)
        {
            List<string> lines = new List<string>();
            lines.Add(Title(day));

            List<string> events = new List<string>();
            if (eventLines != null)
            {
                for (int i = 0; i < eventLines.Count; i++)
                {
                    string line = eventLines[i];
                    if (line == null) continue;
                    string trimmed = line.Trim();
                    if (trimmed.Length > 0) events.Add(trimmed);
                }
            }

            bool money = cleanDelta != 0 || dirtyDelta != 0;
            bool units = unitsDelta != 0;
            if (!money && !units && events.Count == 0)
            {
                lines.Add(QuietLine);
                return lines;
            }

            if (money) lines.Add(MoneyLine(cleanDelta, dirtyDelta));
            if (units) lines.Add(UnitsLine(unitsDelta));

            int max = maxEventLines < 0 ? 0 : maxEventLines;
            int shown = events.Count < max ? events.Count : max;
            for (int i = 0; i < shown; i++) lines.Add(events[i]);
            if (events.Count > shown) lines.Add(OverflowLine(events.Count, shown));
            return lines;
        }
    }
}
