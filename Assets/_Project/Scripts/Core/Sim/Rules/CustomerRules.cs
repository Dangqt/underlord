using System;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>
    /// Customer budget roll (plan.html section 05): $20-$90 (BalanceConfig.customerBudgetMin/Max),
    /// multiplied by nightCustomerBudgetMultiplier (1.3) at night, rounded AwayFromZero.
    ///
    /// Deterministic per (cityId, tick, salt): the spawner passes a customer sequence number as
    /// `salt` (0, 1, 2, ... for the customers spawned in the same city and tick) so several
    /// customers in one tick get different budgets; salt 0 is the first customer and the default
    /// of the 3-argument call. Same (cityId, tick, salt) always gives the same budget, online and
    /// in any replay/test. Seed key = cityId + "#" + salt with RngSalts.CustomerBudget.
    /// </summary>
    public static class CustomerRules
    {
        /// <summary>Budget for the first customer (salt 0) of `cityId` at `tick`.</summary>
        public static int RollBudget(string cityId, long tick, BalanceConfig cfg)
        {
            return RollBudget(cityId, tick, cfg, 0);
        }

        /// <summary>Budget in whole dollars for customer number `salt` (0-based sequence in this city and tick).</summary>
        public static int RollBudget(string cityId, long tick, BalanceConfig cfg, int salt)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            int min = cfg.customerBudgetMin;
            int max = cfg.customerBudgetMax;
            if (max < min) max = min;
            string key = (cityId ?? "") + "#" + salt.ToString(CultureInfo.InvariantCulture);
            DeterministicRng rng = DeterministicRng.Create(key, tick, RngSalts.CustomerBudget);
            int budget = rng.NextRange(min, max);
            if (GameClock.IsNight(tick, cfg))
            {
                // The tunable is a float; round it to 2 decimals first so 1.3f behaves as 1.3
                // (25 * 1.3 = 32.5 -> 33) instead of drifting on the float representation.
                double multiplier = Math.Round((double)cfg.nightCustomerBudgetMultiplier, 2);
                double raw = budget * multiplier;
                budget = (int)Math.Round(raw, MidpointRounding.AwayFromZero);
            }
            return budget;
        }
    }
}
