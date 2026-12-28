using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Underlord.Core.Minigames;

namespace Underlord.Core
{
    /// <summary>
    /// Wave G — pure, engine-free text formatter for the Sleep / End-of-Day Summary
    /// (SleepSummaryUI). No state, no UnityEngine: numbers in, display lines out; every line of
    /// Build() is at most MaxLineLength (64) characters.
    ///
    /// Display lines (Build order):
    ///   Day 3 — Sleep Summary
    ///   Motel Room 14 · <City> · 07:00
    ///   Bourbon ×12 — $180                        (one per product, or "No sales today")
    ///   Sales total: $1,240 (clean $900 · dirty $340)
    ///   Scheme breakdown: Bud $520 · Alcohol $480 · Gambling $240
    ///   Income: +$305 (interest $10, quests $50)
    ///   Expenses: −$120 (wages $90, supplies $30, fines $0, launder $0)
    ///   Laundered: $250 dirty → clean              (only when > 0)
    ///   Net: +$254 clean                           (or Net: +$254 (clean … · dirty …))
    ///   Respect 14 (+2) · Level 4 · 980/1,600 XP
    ///   Heat 31 → 24 (−7 overnight)
    ///   Tribute due Day 7 — $1,000 clean (3 days left)  |  Tribute paid this week
    ///   Autosaved (autosave)                       |  Not autosaved
    ///   [Enter] Wake Up
    /// </summary>
    public static class SleepSummaryFormat
    {
        public const int MaxLineLength = 64;
        public const string TitleSuffix = " \u2014 Sleep Summary";
        public const string RoomName = "Motel Room 14";
        public const string Hint = "[Enter] Wake Up";
        public const string NoSalesLine = "No sales today";
        public const string PaidThisWeekLine = "Tribute paid this week";
        public const string NoTributeLine = "No tribute due";
        public const string NotAutosavedLine = "Not autosaved";
        public const string NoHeatChange = "(no change overnight)";
        private const string Dot = " \u00b7 ";
        private const string Dash = " \u2014 ";
        private const string Minus = "\u2212";
        private const string Times = "\u00d7";
        private const string Arrow = "\u2192";
        private const string Ellipsis = "\u2026";

        // ------------------------------------------------------------------ primitives

        private static string Magnitude(long value)
        {
            long abs = value < 0 ? -value : value;
            return abs.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>Whole dollars with thousands separators: "1,240" / "-40".</summary>
        public static string Number(int value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>"$1,240" (unsigned magnitude).</summary>
        public static string Money(int value)
        {
            return "$" + Magnitude(value);
        }

        /// <summary>Signed dollars: "+$48", "−$12", "+$0" (U+2212 minus).</summary>
        public static string SignedMoney(int value)
        {
            return (value < 0 ? Minus : "+") + "$" + Magnitude(value);
        }

        /// <summary>Signed integer: "+2", "−3", "+0".</summary>
        public static string SignedInt(int value)
        {
            return (value < 0 ? Minus : "+") + Magnitude(value);
        }

        /// <summary>24-hour clock text: "07:00".</summary>
        public static string HourText(int hour)
        {
            if (hour < 0) hour = 0;
            if (hour > 23) hour = 23;
            return hour.ToString("00", CultureInfo.InvariantCulture) + ":00";
        }

        /// <summary>Shortest display label for a money scheme ("Pack Opening", "Bud", ...; unknown -> "Other").</summary>
        public static string SchemeLabel(MoneyScheme scheme)
        {
            switch (scheme)
            {
                case MoneyScheme.Alcohol: return "Alcohol";
                case MoneyScheme.Bud: return "Bud";
                case MoneyScheme.Gambling: return "Gambling";
                case MoneyScheme.PackOpening: return "Pack Opening";
                case MoneyScheme.Protection: return "Protection";
                case MoneyScheme.Vape: return "Vape";
                case MoneyScheme.Brothel: return "Brothel";
                case MoneyScheme.Contraband: return "Contraband";
                default: return "Other";
            }
        }

        /// <summary>Clamps a line to MaxLineLength characters, ending with an ellipsis when cut.</summary>
        public static string Clamp(string line)
        {
            if (line == null) return "";
            if (line.Length <= MaxLineLength) return line;
            string cut = line.Substring(0, MaxLineLength - 1).TrimEnd();
            return cut + Ellipsis;
        }

        // ------------------------------------------------------------------ lines

        /// <summary>"Day 3 — Sleep Summary".</summary>
        public static string Title(int day)
        {
            return "Day " + day.ToString(CultureInfo.InvariantCulture) + TitleSuffix;
        }

        /// <summary>"Motel Room 14 · <City> · 07:00" ("Motel Room 14 · 07:00" when the city is unknown).</summary>
        public static string RoomLine(string cityName, int hour)
        {
            string city = (cityName ?? "").Trim();
            if (city.Length == 0) return RoomName + Dot + HourText(hour);
            return RoomName + Dot + city + Dot + HourText(hour);
        }

        /// <summary>"Bourbon ×12 — $180".</summary>
        public static string SaleLine(string productName, int units, int revenue)
        {
            string name = string.IsNullOrEmpty(productName) ? "?" : productName;
            return name + " " + Times + Math.Max(0, units).ToString(CultureInfo.InvariantCulture) + Dash + Money(revenue);
        }

        /// <summary>"Sales total: $1,240 (clean $900 · dirty $340)".</summary>
        public static string SalesTotalLine(int total, int clean, int dirty)
        {
            return "Sales total: " + Money(total) + " (clean " + Money(clean) + Dot + "dirty " + Money(dirty) + ")";
        }

        /// <summary>
        /// "Scheme breakdown: Bud $520 · Alcohol $480 · Gambling $240" — parts that do not fit in
        /// MaxLineLength are dropped and the line ends with "…". Empty input returns "".
        /// </summary>
        public static string SchemeBreakdownLine(List<SleepSchemeLine> lines)
        {
            if (lines == null || lines.Count == 0) return "";
            List<string> parts = new List<string>();
            for (int i = 0; i < lines.Count; i++)
            {
                SleepSchemeLine l = lines[i];
                if (l == null || l.revenue <= 0) continue;
                string label = string.IsNullOrEmpty(l.schemeName) ? "Other" : l.schemeName;
                parts.Add(label + " " + Money(l.revenue));
            }
            if (parts.Count == 0) return "";
            return JoinFitted("Scheme breakdown: ", parts, " \u00b7 ", MaxLineLength);
        }

        /// <summary>"Income: +$305 (interest $10, quests $50)" — only non-zero components are listed; "+$0" with none.</summary>
        public static string IncomeLine(SleepSummary s)
        {
            if (s == null) return "Income: +$0";
            string head = "Income: " + SignedMoney(s.incomeOther);
            List<string> parts = new List<string>();
            if (s.incomeInterest > 0) parts.Add("interest " + Money(s.incomeInterest));
            if (s.incomeQuests > 0) parts.Add("quests " + Money(s.incomeQuests));
            if (s.incomeStorylets > 0) parts.Add("storylets " + Money(s.incomeStorylets));
            if (s.incomeSitDowns > 0) parts.Add("sit-down " + Money(s.incomeSitDowns));
            if (s.incomeCollected > 0) parts.Add("business " + Money(s.incomeCollected));
            if (s.incomeUnlabelled > 0) parts.Add("other " + Money(s.incomeUnlabelled));
            if (parts.Count == 0) return head;
            string brackets = JoinFitted("", parts, ", ", MaxLineLength - head.Length - 2);
            return Clamp(head + " (" + brackets + ")");
        }

        /// <summary>
        /// "Expenses: −$120 (wages $90, supplies $30, fines $0, launder $0)" — the four named
        /// buckets are always listed; "other" is appended when non-zero. "$0" when nothing was spent.
        /// </summary>
        public static string ExpensesLine(SleepSummary s)
        {
            if (s == null) return "Expenses: $0";
            string head = s.expenseTotal > 0 ? "Expenses: " + Minus + "$" + Magnitude(s.expenseTotal) : "Expenses: $0";
            int budget = MaxLineLength - head.Length - 2;
            List<string> parts = new List<string>();
            parts.Add("wages " + Money(s.spendWages));
            parts.Add("supplies " + Money(s.spendSupplies));
            parts.Add("fines " + Money(s.spendFines));
            parts.Add("launder " + Money(s.spendLaunderFee));
            if (s.spendOther > 0) parts.Add("other " + Money(s.spendOther));
            string full = string.Join(", ", parts.ToArray());
            if (full.Length <= budget) return Clamp(head + " (" + full + ")");
            // Too long: drop the zero-valued "launder" slot first so every non-zero bucket stays visible.
            if (s.spendLaunderFee <= 0)
            {
                parts.RemoveAt(3);
                string withoutLaunder = string.Join(", ", parts.ToArray());
                if (withoutLaunder.Length <= budget) return Clamp(head + " (" + withoutLaunder + ")");
            }
            return Clamp(head + " (" + JoinFitted("", parts, ", ", budget) + ")");
        }

        /// <summary>"Laundered: $250 dirty → clean".</summary>
        public static string LaunderedLine(int laundered)
        {
            return "Laundered: " + Money(laundered) + " dirty " + Arrow + " clean";
        }

        /// <summary>
        /// "Net: +$254 clean" when only clean cash moved; otherwise
        /// "Net: +$254 (clean +$180 · dirty +$74)" (plus " · bank +$N" when the bank moved).
        /// </summary>
        public static string NetLine(SleepSummary s)
        {
            if (s == null) return "Net: +$0 clean";
            string head = "Net: " + SignedMoney(s.netChange);
            if (s.dirtyChange == 0 && s.bankChange == 0) return head + " clean";
            string body = "clean " + SignedMoney(s.cleanChange) + Dot + "dirty " + SignedMoney(s.dirtyChange);
            if (s.bankChange != 0) body += Dot + "bank " + SignedMoney(s.bankChange);
            return Clamp(head + " (" + body + ")");
        }

        /// <summary>"Respect 14 (+2) · Level 4 · 980/1,600 XP" ("2,880 XP (max)" at the level cap).</summary>
        public static string RespectLine(SleepSummary s)
        {
            if (s == null) return "Respect 0 (+0) · Level 1 · 0 XP";
            string xpPart = s.xpForNextLevel > 0
                ? Number(s.xp) + "/" + Number(s.xpForNextLevel) + " XP"
                : Number(s.xp) + " XP (max)";
            return Clamp("Respect " + s.respect.ToString(CultureInfo.InvariantCulture) + " (" + SignedInt(s.respectChange) + ")" + Dot
                + "Level " + s.level.ToString(CultureInfo.InvariantCulture) + Dot + xpPart);
        }

        /// <summary>"Heat 31 → 24 (−7 overnight)" / "Heat 24 → 24 (no change overnight)".</summary>
        public static string HeatLine(int before, int after)
        {
            string head = "Heat " + before.ToString(CultureInfo.InvariantCulture) + " " + Arrow + " " + after.ToString(CultureInfo.InvariantCulture) + " ";
            int delta = before - after;
            if (delta == 0) return Clamp(head + NoHeatChange);
            if (delta > 0) return Clamp(head + "(" + Minus + delta.ToString(CultureInfo.InvariantCulture) + " overnight)");
            return Clamp(head + "(+" + (-delta).ToString(CultureInfo.InvariantCulture) + " overnight)");
        }

        /// <summary>
        /// "Tribute due Day 7 — $1,000 clean (3 days left)" / "(1 day left)" / "(today)";
        /// "Tribute paid this week" when settled; "No tribute due" when the run is over unpaid.
        /// </summary>
        public static string TributeLine(bool due, bool paidThisWeek, int dueDay, int quota, int daysLeft)
        {
            if (paidThisWeek) return PaidThisWeekLine;
            if (!due) return NoTributeLine;
            string left;
            if (daysLeft <= 0) left = "today";
            else if (daysLeft == 1) left = "1 day left";
            else left = daysLeft.ToString(CultureInfo.InvariantCulture) + " days left";
            return "Tribute due Day " + dueDay.ToString(CultureInfo.InvariantCulture) + Dash + Money(quota) + " clean (" + left + ")";
        }

        /// <summary>"Autosaved (autosave)" / "Not autosaved".</summary>
        public static string AutosaveLine(bool autosaved, string slot)
        {
            if (!autosaved) return NotAutosavedLine;
            return "Autosaved (" + (string.IsNullOrEmpty(slot) ? "autosave" : slot) + ")";
        }

        // ------------------------------------------------------------------ whole body

        /// <summary>The summary as display lines, each clamped to MaxLineLength characters.</summary>
        public static List<string> Build(SleepSummary s)
        {
            List<string> lines = new List<string>();
            if (s == null) return lines;
            Add(lines, Title(s.day));
            Add(lines, RoomLine(s.cityName, s.hour));

            if (s.salesLines == null || s.salesLines.Count == 0)
            {
                Add(lines, NoSalesLine);
            }
            else
            {
                for (int i = 0; i < s.salesLines.Count; i++)
                {
                    SleepSaleLine sale = s.salesLines[i];
                    if (sale == null) continue;
                    Add(lines, SaleLine(sale.productName, sale.units, sale.revenue));
                }
                Add(lines, SalesTotalLine(s.salesTotal, s.salesClean, s.salesDirty));
                string schemes = SchemeBreakdownLine(s.schemeLines);
                if (schemes.Length > 0) Add(lines, schemes);
            }

            Add(lines, IncomeLine(s));
            Add(lines, ExpensesLine(s));
            if (s.laundered > 0) Add(lines, LaunderedLine(s.laundered));
            Add(lines, NetLine(s));
            Add(lines, RespectLine(s));
            Add(lines, HeatLine(s.heatBefore, s.heatAfter));
            string tribute = string.IsNullOrEmpty(s.tributeLine)
                ? TributeLine(s.tributeDue, s.tributePaidThisWeek, s.tributeDueDay, s.tributeQuota, s.tributeDaysLeft)
                : s.tributeLine;
            if (tribute.Length > 0) Add(lines, tribute);
            Add(lines, AutosaveLine(s.autosaved, s.autosaveSlot));
            Add(lines, Hint);
            return lines;
        }

        /// <summary>The summary as one newline-joined string (UI Text body).</summary>
        public static string Body(SleepSummary s)
        {
            List<string> lines = Build(s);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < lines.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(lines[i]);
            }
            return sb.ToString();
        }

        private static void Add(List<string> lines, string line)
        {
            if (line == null) return;
            lines.Add(Clamp(line));
        }

        /// <summary>Joins parts with a separator under a prefix, dropping the overflow into a trailing ellipsis.</summary>
        private static string JoinFitted(string prefix, List<string> parts, string separator, int budget)
        {
            string result = prefix ?? "";
            int shown = 0;
            int nonNull = 0;
            for (int i = 0; i < parts.Count; i++) if (parts[i] != null) nonNull++;
            for (int i = 0; i < parts.Count; i++)
            {
                string part = parts[i];
                if (part == null) continue;
                string sep = shown == 0 ? "" : separator;
                string candidate = result + sep + part;
                bool lastShown = shown == nonNull - 1;
                int reserve = lastShown ? 0 : 2; // room for the trailing ellipsis when more parts must be dropped
                if (candidate.Length + reserve <= budget || shown == 0 && candidate.Length <= budget)
                {
                    result = candidate;
                    shown++;
                }
                else
                {
                    break;
                }
            }
            if (shown < nonNull)
            {
                string more = " " + Ellipsis;
                if (result.Length + more.Length <= budget) result += more;
                else result = Clamp(result);
            }
            return result;
        }
    }
}
