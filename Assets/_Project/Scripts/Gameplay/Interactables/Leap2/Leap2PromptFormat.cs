using System;
using System.Globalization;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Pure, engine-free prompt / summary copy for the Leap 2 (L5-L7) runtime interactables
    /// (LabBenchInteractable, CivicDeskInteractable, ConvoyBoardInteractable,
    /// MarketBoardInteractable, WiretapInteractable). One home for every string so the
    /// interactables, the harness and the copy table agree; no Unity types and no Core access
    /// here - callers pass the already-resolved numbers (costs, ticks, modifiers).
    ///
    /// Formats (default tunables in brackets):
    ///   money          "$150"                         (integer dollars, negative amounts clamp to $0)
    ///   lab            "Upgrade lab — $150 dirty"     / "Lab — maxed (Lv 3)"
    ///                  "Not your site" / "Not a lab site"
    ///   civic pillar   "Bribe the Sheriff — $100"     / "Bribe the Sheriff — in your pocket"
    ///                  pillar names: Sheriff / Judge / Mayor / Union Boss (unknown id = the id)
    ///   convoy         "Dispatch 4 Herb to Red Mesa — ETA 2h" / "No route to Red Mesa"
    ///   market         "Check market demand"
    ///                  "Herb ▲ +12%" / "Herb ▼ -8%" / "Herb • 0%"
    ///   wiretap        "Place wiretap — $150 clean (3 d)"     / "Wiretap active — 72h left"
    ///
    /// Hours / days: 1 tick = 1 in-game hour (BalanceConfig.ticksPerHour, default 1; hoursPerDay
    /// default 24). A non-zero remainder rounds UP to the next whole hour ("ETA 3h" for 2.5 h);
    /// a duration that is a whole number of days shows days ("3 d"), otherwise hours ("36h").
    /// </summary>
    public static class Leap2PromptFormat
    {
        // Copy constants (also used by the interactables for the fixed forms).
        public const string LabNotYourSite = "Not your site";
        public const string LabNotALab = "Not a lab site";
        public const string MarketPrompt = "Check market demand";

        public const string UpArrow = "▲";
        public const string DownArrow = "▼";
        public const string FlatMark = "•";

        // ------------------------------------------------------------------ numbers + arrows

        /// <summary>"$&lt;amount&gt;" (whole dollars, negative amounts clamp to $0).</summary>
        public static string Money(int amount)
        {
            return "$" + NonNegative(amount).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Whole-percent demand delta from a modifier around 1.0 (0.88 -&gt; -12, 1.12 -&gt; +12, 1.0 -&gt; 0), rounded away from zero.</summary>
        public static int MarketPercent(float modifier)
        {
            if (float.IsNaN(modifier) || float.IsInfinity(modifier)) return 0;
            double percent = ((double)modifier - 1.0) * 100.0;
            double rounded = Math.Round(percent, MidpointRounding.AwayFromZero);
            if (rounded > int.MaxValue) return int.MaxValue;
            if (rounded < int.MinValue) return int.MinValue;
            return (int)rounded;
        }

        /// <summary>"▲" (modifier above 1.0), "▼" (below 1.0) or "•" (neutral at whole-percent precision).</summary>
        public static string Arrow(float modifier)
        {
            int percent = MarketPercent(modifier);
            if (percent > 0) return UpArrow;
            if (percent < 0) return DownArrow;
            return FlatMark;
        }

        /// <summary>One market-board line: "&lt;label&gt; ▲ +12%" / "&lt;label&gt; ▼ -8%" / "&lt;label&gt; • 0%".</summary>
        public static string MarketLine(string productLabel, float modifier)
        {
            string label = string.IsNullOrEmpty(productLabel) ? "?" : productLabel;
            int percent = MarketPercent(modifier);
            if (percent > 0) return label + " " + UpArrow + " +" + percent.ToString(CultureInfo.InvariantCulture) + "%";
            if (percent < 0) return label + " " + DownArrow + " " + percent.ToString(CultureInfo.InvariantCulture) + "%";
            return label + " " + FlatMark + " 0%";
        }

        // ------------------------------------------------------------------ lab

        /// <summary>"Upgrade lab — $&lt;cost&gt; dirty".</summary>
        public static string LabUpgrade(int cost)
        {
            return "Upgrade lab — " + Money(cost) + " dirty";
        }

        /// <summary>"Lab — maxed (Lv &lt;level&gt;)".</summary>
        public static string LabMaxed(int level)
        {
            return "Lab — maxed (Lv " + NonNegative(level).ToString(CultureInfo.InvariantCulture) + ")";
        }

        // ------------------------------------------------------------------ civic desks

        /// <summary>"Bribe the &lt;Pillar&gt; — $&lt;cost&gt;".</summary>
        public static string Bribe(string pillarName, int cost)
        {
            return "Bribe the " + PillarLabel(pillarName) + " — " + Money(cost);
        }

        /// <summary>"Bribe the &lt;Pillar&gt; — in your pocket" (favor at or above the friendly threshold).</summary>
        public static string BribeInPocket(string pillarName)
        {
            return "Bribe the " + PillarLabel(pillarName) + " — in your pocket";
        }

        /// <summary>Prompt name for a Core PillarIds value (sheriff / judge / mayor / union_boss); unknown ids pass through, null/empty -> "Pillar".</summary>
        public static string PillarName(string pillarId)
        {
            switch (pillarId)
            {
                case "sheriff": return "Sheriff";
                case "judge": return "Judge";
                case "mayor": return "Mayor";
                case "union_boss": return "Union Boss";
                default: return string.IsNullOrEmpty(pillarId) ? "Pillar" : pillarId;
            }
        }

        // ------------------------------------------------------------------ convoys

        /// <summary>"Dispatch &lt;units&gt; &lt;product&gt; to &lt;city&gt; — ETA &lt;n&gt;h".</summary>
        public static string Dispatch(int units, string productName, string cityName, int travelTicks, int ticksPerHour)
        {
            return "Dispatch " + NonNegative(units).ToString(CultureInfo.InvariantCulture) + " " + Label(productName)
                + " to " + Label(cityName) + " — ETA " + Eta(travelTicks, ticksPerHour);
        }

        /// <summary>"No route to &lt;city&gt;" (unreachable destination / no travel ticks for the pair).</summary>
        public static string NoRoute(string cityName)
        {
            return "No route to " + Label(cityName);
        }

        /// <summary>"&lt;n&gt;h" travel ETA for a tick count (whole hours, remainder rounds up; 0 or less -&gt; "0h").</summary>
        public static string Eta(int ticks, int ticksPerHour)
        {
            return CeilHours(ticks, ticksPerHour).ToString(CultureInfo.InvariantCulture) + "h";
        }

        // ------------------------------------------------------------------ wiretaps

        /// <summary>"Place wiretap — $&lt;cost&gt; clean (&lt;duration&gt;)" where duration is "3 d" or "36h".</summary>
        public static string PlaceWiretap(int cost, int durationTicks, int ticksPerHour, int hoursPerDay)
        {
            return "Place wiretap — " + Money(cost) + " clean (" + Duration(durationTicks, ticksPerHour, hoursPerDay) + ")";
        }

        /// <summary>"Wiretap active — &lt;n&gt;h left" (remaining ticks rounded up to whole hours).</summary>
        public static string WiretapActive(long ticksLeft, int ticksPerHour)
        {
            return "Wiretap active — " + CeilHours(ticksLeft, ticksPerHour).ToString(CultureInfo.InvariantCulture) + "h left";
        }

        /// <summary>"&lt;n&gt;h" for a remaining tick count (whole hours, remainder rounds up; 0 or less -&gt; "0h").</summary>
        public static string HoursLeft(long ticksLeft, int ticksPerHour)
        {
            return CeilHours(ticksLeft, ticksPerHour).ToString(CultureInfo.InvariantCulture) + "h";
        }

        /// <summary>Duration text: "&lt;n&gt; d" when the ticks are a whole number of days, else "&lt;n&gt;h" (remainder rounds up).</summary>
        public static string Duration(int ticks, int ticksPerHour, int hoursPerDay)
        {
            if (ticks <= 0) return "0h";
            long perHour = ticksPerHour > 0 ? ticksPerHour : 1;
            long perDay = perHour * (hoursPerDay > 0 ? hoursPerDay : 24);
            if (ticks % perDay == 0) return (ticks / perDay).ToString(CultureInfo.InvariantCulture) + " d";
            return CeilHours(ticks, ticksPerHour).ToString(CultureInfo.InvariantCulture) + "h";
        }

        // ------------------------------------------------------------------ optional copy-table templates

        /// <summary>
        /// Fills the optional serialized prompt templates (copy-table wording) from <see cref="Fill"/>:
        /// every {token} in tokensAndValues (pairs of token, value; e.g. "{cost}", "$150") is
        /// replaced. An empty template returns <paramref name="fallback"/> (the built-in copy
        /// above). Unknown tokens are left verbatim; a null value becomes "".
        /// </summary>
        public static string Fill(string template, string fallback, params string[] tokensAndValues)
        {
            if (string.IsNullOrEmpty(template)) return fallback ?? "";
            string result = template;
            if (tokensAndValues != null)
            {
                for (int i = 0; i + 1 < tokensAndValues.Length; i += 2)
                {
                    string token = tokensAndValues[i];
                    if (string.IsNullOrEmpty(token)) continue;
                    result = result.Replace(token, tokensAndValues[i + 1] ?? "");
                }
            }
            return result;
        }

        /// <summary>Whole hours for a tick count (same rounding as Eta / HoursLeft) as a plain number string for {hours} tokens.</summary>
        public static string WholeHours(long ticks, int ticksPerHour)
        {
            return CeilHours(ticks, ticksPerHour).ToString(CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------ helpers

        private static long CeilHours(long ticks, int ticksPerHour)
        {
            if (ticks <= 0) return 0;
            long perHour = ticksPerHour > 0 ? ticksPerHour : 1;
            return (ticks + perHour - 1) / perHour;
        }

        private static string PillarLabel(string pillarName)
        {
            return string.IsNullOrEmpty(pillarName) ? "Pillar" : pillarName;
        }

        private static string Label(string value)
        {
            return string.IsNullOrEmpty(value) ? "?" : value;
        }

        private static int NonNegative(int value)
        {
            return value < 0 ? 0 : value;
        }
    }
}
