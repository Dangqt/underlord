using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>Result of MixCalculator.Evaluate: either a valid computed bottle or an error string.</summary>
    [Serializable]
    public class MixResult
    {
        public bool valid;
        public string error = "";

        public string productId = "";
        public float quality = 1f;
        public float phaseMultiplier = 1f;
        public int ingredientCount = 0;
        public int baseValue = 0;
        public int valueAddTotal = 0;
        /// <summary>Unrounded price before the final rounding step.</summary>
        public double rawPrice = 0d;
        /// <summary>Final price in whole dollars: round((baseValue + sum valueAdd) * quality * phaseMult), AwayFromZero.</summary>
        public int price = 0;
        /// <summary>Ingredient that determines the effect (highest potency; see MixCalculator tie-break).</summary>
        public string dominantIngredientId = "";
        public string dominantEffectId = "";
        public int dominantPotency = 0;
        public List<string> ingredientIds = new List<string>();
        /// <summary>L6: true when the product is legendCapable and the final quality &gt;= BalanceConfig.legendThreshold (1.25) — a Legend batch (+25% value).</summary>
        public bool isLegend = false;
        /// <summary>L6: value multiplier applied for a Legend batch (BalanceConfig.legendValueMultiplier, else 1).</summary>
        public float legendMultiplier = 1f;
        /// <summary>L6 mutation chemistry: the resulting effect id when a MutationRuleData matched (dominant/base effect + trigger ingredient), else "".</summary>
        public string mutationEffectId = "";
        /// <summary>L6 mutation chemistry: sum of the matched rules' crazeWeight across the chain (0 when no mutation).</summary>
        public float crazeWeight = 0f;
        /// <summary>Wave B (v7) mutation chains: resulting effect id per applied step (depth 1..mutationMaxChainDepth, capped at 2). Empty when no mutation.</summary>
        public List<string> mutationChain = new List<string>();
        /// <summary>Wave B: the trigger ingredient id used by each chain step (same length as mutationChain).</summary>
        public List<string> mutationChainIngredients = new List<string>();
        /// <summary>Wave B: number of mutation steps applied (0 = none, 1 = single rule, 2 = chained rule on the mutated effect).</summary>
        public int mutationDepth = 0;
        /// <summary>The effect a bottle actually carries: mutationEffectId when mutated, else dominantEffectId.</summary>
        public string resolvedEffectId = "";
        /// <summary>Order rule O1 (reaction pairs): total valueAdd delta from adjacent reaction pairs, in addition order. Positive = bonus, negative = clash. 0 when no reaction fired; valueAddTotal stays the plain ingredient sum.</summary>
        public int orderBonusValue = 0;
        /// <summary>Order rules that materially applied, comma-joined in order: "" (none), "reaction" (bonus pair), "reaction_clash" (penalty pair), "dominant_tie" (potency tie resolved by addition order). e.g. "reaction,dominant_tie".</summary>
        public string orderRuleId = "";
        /// <summary>Player-facing explanation of the order layer, e.g. "Reaction: Chili Honey before Hot Sauce (+$6)" or "Tie: Hot Sauce added first sets the dominant effect". Empty when no order rule applied.</summary>
        public string orderNote = "";

        public static MixResult Invalid(string error)
        {
            return new MixResult { valid = false, error = error ?? "invalid batch" };
        }
    }
}
