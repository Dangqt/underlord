using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Underlord.Core
{
    /// <summary>
    /// City identity traits (data-driven city personality). Each CityData may carry a trait:
    ///   traitId, traitName, traitLine (flavour copy) + integer percent modifiers:
    ///   salePricePct   dirty sale payout %        (GameManager.Sell, on the final price)
    ///   tributePct     weekly tribute quota %     (TributeRules.Quota with catalog — current city)
    ///   heatGainPct    + Heat gains %, - quieter  (heat ADDITIONS only; decay/relief untouched)
    ///   xpPct          sale + tribute XP %        (GameManager.Sell, TributeRules.PayCore)
    ///   launderPct     front laundering capacity % (LaunderRules.CityCapacity)
    /// All defaults are 0/"" -> no modifier, so existing content and tests are unchanged.
    ///
    /// Percent math is integer-only and deterministic: RoundHalfAwayFromZero(value * pct / 100).
    /// The helpers are pure (BCL only) and every call site applies the trait exactly once, at
    /// the single authoritative Core spot for that lever (see the list above).
    /// </summary>
    public static class CityTraitRules
    {
        /// <summary>Rounds (value * pct / 100) half away from zero with integer math; value or pct 0 -> 0.</summary>
        public static int PercentOf(int value, int percent)
        {
            if (value == 0 || percent == 0) return 0;
            long num = (long)value * percent;
            if (num >= 0) return (int)((num + 50) / 100);
            return (int)(-((-num + 50) / 100));
        }

        /// <summary>True when the city carries a trait (non-empty traitId).</summary>
        public static bool HasTrait(CityData city)
        {
            return city != null && !string.IsNullOrEmpty(city.traitId);
        }

        /// <summary>Sale payout after the city's salePricePct (rounded; never negative).</summary>
        public static int ApplySalePrice(int basePrice, CityData city)
        {
            if (city == null || city.salePricePct == 0 || basePrice == 0) return basePrice;
            int next = basePrice + PercentOf(basePrice, city.salePricePct);
            return next < 0 ? 0 : next;
        }

        /// <summary>Weekly tribute quota after the city's tributePct (rounded; never negative).</summary>
        public static int ApplyTribute(int baseQuota, CityData city)
        {
            if (city == null || city.tributePct == 0 || baseQuota == 0) return baseQuota;
            int next = baseQuota + PercentOf(baseQuota, city.tributePct);
            return next < 0 ? 0 : next;
        }

        /// <summary>
        /// Heat delta after the city's heatGainPct. Only Heat GAINS (delta > 0) are scaled —
        /// decay, relief and negative deltas pass through untouched (never scaled).
        /// </summary>
        public static int ApplyHeatDelta(int delta, CityData city)
        {
            if (city == null || city.heatGainPct == 0 || delta <= 0) return delta;
            int next = delta + PercentOf(delta, city.heatGainPct);
            return next < 0 ? 0 : next;
        }

        /// <summary>XP award after the city's xpPct (only positive awards are scaled).</summary>
        public static int ApplyXp(int xp, CityData city)
        {
            if (city == null || city.xpPct == 0 || xp <= 0) return xp;
            int next = xp + PercentOf(xp, city.xpPct);
            return next < 0 ? 0 : next;
        }

        /// <summary>Laundering capacity after the city's launderPct (rounded; 0 stays 0).</summary>
        public static int ApplyLaunder(int capacity, CityData city)
        {
            if (city == null || city.launderPct == 0 || capacity <= 0) return capacity;
            int next = capacity + PercentOf(capacity, city.launderPct);
            return next < 0 ? 0 : next;
        }

        /// <summary>One-line flavour copy (CityData.traitLine); "" when the city has no trait.</summary>
        public static string FlavorFor(CityData city)
        {
            if (!HasTrait(city)) return "";
            return city.traitLine ?? "";
        }

        /// <summary>
        /// UI-ready mechanical line: "Boomtown — sale prices +15% · heat +15%" (fixed order:
        /// sale, tribute, heat, XP, launder; signed percents; "" when the city has no trait or no
        /// modifiers and no name).
        /// </summary>
        public static string LineFor(CityData city)
        {
            if (!HasTrait(city)) return "";
            List<string> parts = new List<string>();
            if (city.salePricePct != 0) parts.Add("sale prices " + SignedPercent(city.salePricePct));
            if (city.tributePct != 0) parts.Add("tribute " + SignedPercent(city.tributePct));
            if (city.heatGainPct != 0) parts.Add("heat " + SignedPercent(city.heatGainPct));
            if (city.xpPct != 0) parts.Add("XP " + SignedPercent(city.xpPct));
            if (city.launderPct != 0) parts.Add("launder " + SignedPercent(city.launderPct));
            string name = string.IsNullOrEmpty(city.traitName) ? city.traitId : city.traitName;
            if (parts.Count == 0) return name;
            StringBuilder sb = new StringBuilder();
            sb.Append(name).Append(" \u2014 ");
            for (int i = 0; i < parts.Count; i++)
            {
                if (i > 0) sb.Append(" \u00b7 ");
                sb.Append(parts[i]);
            }
            return sb.ToString();
        }

        /// <summary>"+15%" / "-5%" / "0%".</summary>
        public static string SignedPercent(int percent)
        {
            if (percent > 0) return "+" + percent.ToString(CultureInfo.InvariantCulture) + "%";
            return percent.ToString(CultureInfo.InvariantCulture) + "%";
        }
    }
}
