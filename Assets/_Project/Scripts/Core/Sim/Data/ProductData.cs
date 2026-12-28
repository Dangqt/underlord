using System;

namespace Underlord.Core
{
    /// <summary>
    /// Engine-free product data (plan.html section 06). bottlePrefab lives on ProductAsset.
    ///
    /// harvestQuality (L2 additive field, default false): how the product's quality is stored
    /// and priced.
    ///   false — mixed bottle: quality is a "shake quality", snapped to the configured set
    ///           (0.8 / 1.0 / 1.2 by default; see MixCalculator.TrySnapQuality);
    ///   true  — harvest product (e.g. a grown crop sold as units): quality is whatever the
    ///           producer yields — bottleQuality + trait chemistryMod, any value in
    ///           (0, shakeQualityHigh] — and is priced with the same
    ///           (baseValue + valueAdd) * quality * phase formula.
    /// Price math lives in MixCalculator; no product value is hardcoded in rules.
    /// </summary>
    [Serializable]
    public class ProductData
    {
        public string id = "";
        public string displayName = "";
        public int baseCost = 10;
        public int baseValue = 18;
        public int maxIngredients = 3;
        public bool harvestQuality = false;
        /// <summary>L5: the product belongs to a money scheme (MoneyScheme; None for uncategorised products such as the Legend line). Front perks match on it (BusinessData.scheme == ProductData.scheme).</summary>
        public Underlord.Core.Minigames.MoneyScheme scheme = Underlord.Core.Minigames.MoneyScheme.None;
        /// <summary>L6: a Legend-capable product accepts qualities up to BalanceConfig.maxLegendQuality (1.5) instead of shakeQualityHigh (1.2); a batch with quality >= legendThreshold is a Legend batch (+25% value).</summary>
        public bool legendCapable = false;
        /// <summary>Wave A2 (v6): the tactile production line this product is harvested by (ProductionLines.Bud / Shroom / Elixir / Block), "" for products not on a line. Data-driven so rules never name a product id.</summary>
        public string lineId = "";
    }
}
