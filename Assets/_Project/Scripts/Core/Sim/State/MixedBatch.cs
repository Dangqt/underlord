using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// One mixed bottle: plain runtime class, one bottle per batch, no stacking (plan section 06).
    /// quality is the shake quality, one of BalanceConfig shakeQualityLow/Standard/High
    /// (0.8 / 1.0 / 1.2 by default). MixCalculator.Evaluate turns it into a price and an effect.
    /// </summary>
    [Serializable]
    public class MixedBatch
    {
        public string productId = "";
        public List<string> ingredientIds = new List<string>();
        public float quality = 1.0f;

        public MixedBatch()
        {
        }

        public MixedBatch(string productId, IEnumerable<string> ingredientIds, float quality)
        {
            this.productId = productId ?? "";
            this.ingredientIds = ingredientIds != null ? new List<string>(ingredientIds) : new List<string>();
            this.quality = quality;
        }
    }
}
