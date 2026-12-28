using UnityEngine;

namespace Underlord.Core
{
    /// <summary>ScriptableObject wrapper for ProductData.</summary>
    [CreateAssetMenu(fileName = "Product", menuName = "Underlord/Data/Product", order = 3)]
    public sealed class ProductAsset : ScriptableObject
    {
        public string id;
        public string displayName;
        public int baseCost = 10;
        public int baseValue = 18;
        public int maxIngredients = 3;
        public bool harvestQuality;
        public GameObject bottlePrefab;
        /// <summary>L5: the money scheme the product belongs to (MoneyScheme.None for uncategorised products).</summary>
        public Underlord.Core.Minigames.MoneyScheme scheme = Underlord.Core.Minigames.MoneyScheme.None;
        /// <summary>L6: legend-capable product (accepts quality up to maxLegendQuality; >= legendThreshold is a Legend batch).</summary>
        public bool legendCapable;
        /// <summary>Wave A2: production line id (bud / shroom / elixir / block), "" for other products.</summary>
        public string lineId;

        public ProductData ToData()
        {
            ProductData data = new ProductData();
            data.id = id ?? "";
            data.displayName = displayName ?? "";
            data.baseCost = baseCost;
            data.baseValue = baseValue;
            data.maxIngredients = maxIngredients;
            data.harvestQuality = harvestQuality;
            data.scheme = scheme;
            data.legendCapable = legendCapable;
            data.lineId = lineId ?? "";
            return data;
        }
    }
}
