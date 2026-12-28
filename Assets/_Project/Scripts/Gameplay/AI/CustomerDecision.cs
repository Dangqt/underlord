using System;
using Underlord.Core;

namespace Underlord.Gameplay
{
    /// <summary>What a customer does when presented with a bottle at its price.</summary>
    public enum CustomerBuyDecision
    {
        WalkOff = 0,
        Buy = 1
    }

    /// <summary>
    /// Pure customer decisions (plan.html section 05 "Customer: Budget rolled $20-$90 (x1.3 at
    /// night). Price above budget -> walks off; otherwise buys"). No dice live in MonoBehaviours:
    /// the budget roll is Core's deterministic CustomerRules.RollBudget(cityId, tick, cfg, salt),
    /// and an NPC is only handed the resulting integer budget.
    /// </summary>
    public static class CustomerDecision
    {
        /// <summary>True when a bottle at <paramref name="price"/> can be paid from <paramref name="budget"/>. Negative prices are never affordable.</summary>
        public static bool CanAfford(int price, int budget)
        {
            return price >= 0 && budget >= price;
        }

        /// <summary>Buy when the price fits the budget, otherwise walk off.</summary>
        public static CustomerBuyDecision Decide(int price, int budget)
        {
            return CanAfford(price, budget) ? CustomerBuyDecision.Buy : CustomerBuyDecision.WalkOff;
        }

        /// <summary>
        /// Deterministic budget for the first customer (salt 0) of cityId at tick
        /// (WorldState.tickIndex): Core CustomerRules.RollBudget, identical to the salt-0 call.
        /// </summary>
        public static int RollBudget(string cityId, long tick, BalanceConfig cfg)
        {
            return RollBudget(cityId, tick, cfg, 0);
        }

        /// <summary>
        /// Deterministic budget for customer number <paramref name="salt"/> (0, 1, 2, ... the
        /// spawner's monotonic customer sequence) in cityId at tick. Delegates to Core
        /// CustomerRules.RollBudget(cityId, tick, cfg, salt) so customers spawned in the same
        /// city+tick get different budgets; negative salt is treated as 0.
        /// </summary>
        public static int RollBudget(string cityId, long tick, BalanceConfig cfg, int salt)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            return CustomerRules.RollBudget(cityId, tick, cfg, salt < 0 ? 0 : salt);
        }
    }
}
