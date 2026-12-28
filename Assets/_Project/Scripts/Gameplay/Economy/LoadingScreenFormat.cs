using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 4 — pure copy / rules for the city Loading Screen (LoadingScreenUI, UL.UI, screen
    /// id "loading", System layer). Engine-free (BCL + BalanceConfig only) so every string and
    /// number is testable under dotnet: Tools/HandsVerifier (TestsPhase4Ui.cs) and
    /// Tests/EditMode/LoadingScreenFormatTests.cs.
    ///
    /// Copy (hud-spec § 31.1):
    ///   Title        "LOADING ASHFORD"  (cityName uppercased; "LOADING" when empty; ≤ 64 chars)
    ///   Sub          "The corridor is still for sale."
    ///   Hint         "Sit tight — the city is coming into view."
    ///   Progress     "Loading… 0%" .. "Loading… 100%"  (ProgressText; NaN -> 0%, clamped)
    ///   Tip          one of Tips(BalanceConfig) — 15 tips, each ≤ 64 chars, generated from the
    ///                live tunables so the numbers match the rules (defaults: shops 08:00-18:00,
    ///                curfew 21:00-04:00, clock lock 04:00, bed wake 07:00, warehouse 18:00-21:00,
    ///                bank 0.5%/day capped at $250/day, $100 minimum, lab-gated jars, convoys +
    ///                weigh stations, travel 2 ticks, tribute $1,000 Day 7 22:00, stall −5/−10/+24 h,
    ///                default Heat +25 / strike, bed autosave, 5->jar / 20->brick).
    ///
    /// Progress source: an AsyncOperation reports 0..1 (Unity holds it at 0.9 until the scene
    /// activates); MapAsyncProgress clamps it and the driver writes 1.0 on isDone.
    /// </summary>
    public static class LoadingScreenFormat
    {
        public const int MaxLineLength = 64;
        public const string TitlePrefix = "LOADING";
        public const string LoadingWord = "Loading…";
        public const string Sub = "The corridor is still for sale.";
        public const string Hint = "Sit tight — the city is coming into view.";
        public const int MinTipCount = 12;
        public const float DefaultTipSeconds = 2.5f;
        public const string TipPrefix = "TIP";

        // ------------------------------------------------------------------ title / progress

        /// <summary>"LOADING ASHFORD" for "Ashford"; "LOADING" for null / empty / whitespace; clamped to 64 chars.</summary>
        public static string Title(string cityName)
        {
            string name = (cityName ?? "").Trim();
            if (name.Length == 0) return TitlePrefix;
            string upper = name.ToUpperInvariant();
            int room = MaxLineLength - (TitlePrefix.Length + 1);
            if (room > 0 && upper.Length > room) upper = upper.Substring(0, room).TrimEnd();
            if (upper.Length == 0) return TitlePrefix;
            return ClampLine(TitlePrefix + " " + upper);
        }

        /// <summary>Clamps a progress value to 0..1 (NaN / negative -> 0, > 1 -> 1).</summary>
        public static float Clamp01(float progress01)
        {
            if (float.IsNaN(progress01) || progress01 <= 0f) return 0f;
            if (progress01 >= 1f) return 1f;
            return progress01;
        }

        /// <summary>AsyncOperation.progress -> 0..1 (NaN / negative -> 0; Unity holds at 0.9 until done).</summary>
        public static float MapAsyncProgress(float raw)
        {
            return Clamp01(raw);
        }

        /// <summary>Whole percent 0..100 (NaN / negative -> 0, clamped, half away from zero).</summary>
        public static int Percentage(float progress01)
        {
            return (int)Math.Round(Clamp01(progress01) * 100f, MidpointRounding.AwayFromZero);
        }

        /// <summary>"Loading… 40%" (0 -> "Loading… 0%", 1 -> "Loading… 100%"; clamped; NaN -> 0%).</summary>
        public static string ProgressText(float progress01)
        {
            return LoadingWord + " " + Percentage(progress01).ToString(CultureInfo.InvariantCulture) + "%";
        }

        // ------------------------------------------------------------------ tips (15, each <= 64 chars)

        /// <summary>
        /// The rotating loading tips, generated from <paramref name="config"/> (null -> new
        /// BalanceConfig() defaults) so the numbers in the tips are the numbers the rules use.
        /// 15 lines; every line is non-empty and ≤ 64 characters (clamped with an ellipsis only
        /// for extreme custom configs).
        /// </summary>
        public static string[] Tips(BalanceConfig config)
        {
            BalanceConfig c = config ?? new BalanceConfig();
            List<string> t = new List<string>(16);
            string curfew = HourText(c.curfewHour);
            string lockHour = HourText(c.clockLockHour);
            string wake = HourText(c.sleepWakeHour);

            // 1 schedule — shops and curfew
            t.Add(ClampLine("Shops open " + HourText(c.shopsOpenHour) + " to " + HourText(c.shopsCloseHour) + ". The street closes at " + curfew + "."));
            // 2 curfew suspicion
            t.Add(ClampLine("Curfew " + curfew + "\u2013" + lockHour + " — suspicion rises every hour after dark."));
            // 3 clock lock + bed wake
            t.Add(ClampLine("The clock locks at " + lockHour + ". Sleep in a bed to wake at " + wake + "."));
            // 4 warehouse in the dusk window
            t.Add(ClampLine("The warehouse is open " + HourText(c.warehouseOpenHour) + " to " + curfew + ", during Dusk."));
            // 5 bank interest + daily cap
            t.Add(ClampLine("The bank pays " + PercentText(c.bankInterestPerMille) + "% a day on deposits, capped at " + Money(c.bankInterestCapPerDay) + " a day."));
            // 6 minimum balance for interest
            t.Add(ClampLine("No bank interest under " + Money(c.bankInterestMinBalance) + " — keep at least that much in."));
            // 7 dirty cash / laundering
            t.Add(ClampLine("Dirty cash never touches the bank. A laundering front cleans it."));
            // 8 packaging gates (jar = city lab level, brick = block press)
            t.Add(ClampLine("Jars need a city lab (level " + c.packJarMinLabLevel.ToString(CultureInfo.InvariantCulture) + "+). Bricks need the block press."));
            // 9 convoys + weigh stations
            t.Add(ClampLine("Convoys haul crates between cities — weigh stations add risk."));
            // 10 travel cost
            t.Add(ClampLine("A city hop costs about " + c.travelTicks.ToString(CultureInfo.InvariantCulture) + " hours on the road. Pack smart."));
            // 11 the weekly tribute
            t.Add(ClampLine("The weekly tribute is " + Money(c.baseTribute) + " clean, due Day " + c.tributeDueDay.ToString(CultureInfo.InvariantCulture) + " at " + HourText(c.tributeDueHour) + "."));
            // 12 stall terms
            t.Add(ClampLine("Stall the tribute once a week: Respect \u2212" + c.tributeStallRespectPenalty.ToString(CultureInfo.InvariantCulture) + ", home Heat +" + c.tributeStallHeatPenalty.ToString(CultureInfo.InvariantCulture) + ", +" + c.tributeStallGraceTicks.ToString(CultureInfo.InvariantCulture) + " h."));
            // 13 default terms
            t.Add(ClampLine("Defaulting costs Heat +" + c.strikeHeat.ToString(CultureInfo.InvariantCulture) + " and a strike. " + CountWord(c.strikesBeforeLoss) + " strikes end it."));
            // 14 bed autosave
            t.Add(ClampLine("Your bed is the save point: sleeping autosaves your run."));
            // 15 packing ratios
            t.Add(ClampLine("Pack 5 loose into a jar, 20 into a brick — with the right site."));
            return t.ToArray();
        }

        /// <summary>Deterministic first tip index for a city + tick (same city + tick -> same tip).</summary>
        public static int StartTipIndex(string cityKey, int tipCount, long tick)
        {
            if (tipCount <= 0) return 0;
            string key = cityKey ?? "";
            int h = 17;
            for (int i = 0; i < key.Length; i++) h = unchecked(h * 31 + key[i]) & 0x7fffffff;
            h &= 0x7fffffff;
            long offset = ((tick % tipCount) + tipCount) % tipCount;
            return (int)(((h % tipCount) + offset) % tipCount);
        }

        /// <summary>Next tip index (+1, wrapping).</summary>
        public static int NextTipIndex(int current, int tipCount)
        {
            if (tipCount <= 0) return 0;
            int next = (current + 1) % tipCount;
            return next < 0 ? next + tipCount : next;
        }

        /// <summary>The rendered tip line (trimmed, null-safe, clamped to 64 chars).</summary>
        public static string TipLine(string tip)
        {
            if (string.IsNullOrEmpty(tip)) return "";
            return ClampLine(tip.Trim());
        }

        // ------------------------------------------------------------------ small helpers

        /// <summary>Non-empty, ≤ 64 characters (s.substring(0, 63) + "…" when longer).</summary>
        public static string ClampLine(string line)
        {
            if (line == null) return "";
            if (line.Length <= MaxLineLength) return line;
            return line.Substring(0, MaxLineLength - 1) + "…";
        }

        /// <summary>"08:00" for hour 8 (wraps 24; negatives wrap).</summary>
        public static string HourText(int hour)
        {
            int h = ((hour % 24) + 24) % 24;
            return h.ToString("00", CultureInfo.InvariantCulture) + ":00";
        }

        /// <summary>"$1,240" / "-$50" (invariant grouping).</summary>
        public static string Money(int amount)
        {
            long a = amount;
            string sign = a < 0 ? "-" : "";
            if (a < 0) a = -a;
            return sign + "$" + a.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>Per-mille -> percent text with no trailing zeros: 5 -> "0.5", 10 -> "1", 12 -> "1.2".</summary>
        public static string PercentText(int perMille)
        {
            double pct = perMille / 10.0;
            if (pct < 0) pct = 0;
            return pct.ToString("0.#", CultureInfo.InvariantCulture);
        }

        /// <summary>Small number word for tip copy ("Two strikes end it.").</summary>
        public static string CountWord(int n)
        {
            switch (n)
            {
                case 0: return "No";
                case 1: return "One";
                case 2: return "Two";
                case 3: return "Three";
                case 4: return "Four";
                case 5: return "Five";
                default: return n.ToString(CultureInfo.InvariantCulture);
            }
        }
    }
}
