using UnityEngine;

namespace Underlord.Core
{
    /// <summary>ScriptableObject wrapper for IngredientData. Unity asset refs stay here; rules use ToData().</summary>
    [CreateAssetMenu(fileName = "Ingredient", menuName = "Underlord/Data/Ingredient", order = 1)]
    public sealed class IngredientAsset : ScriptableObject
    {
        public string id;
        public string displayName;
        public Sprite icon;
        public int cost;
        public int valueAdd;
        public int potency;
        public string effectId;
        public Color liquidColor = Color.white;
        public GameObject bottlePrefab;
        public AudioClip pourSfx;
        /// <summary>Order-sensitive mixing (pour order): partner added directly after this ingredient triggers a reaction (+/- reactionBonusValue).</summary>
        public string reactionPartnerId;
        public int reactionBonusValue;

        public IngredientData ToData()
        {
            IngredientData data = new IngredientData();
            data.id = id ?? "";
            data.displayName = displayName ?? "";
            data.cost = cost;
            data.valueAdd = valueAdd;
            data.potency = potency;
            data.effectId = effectId ?? "";
            data.liquidColor = new ColorRGBA(liquidColor.r, liquidColor.g, liquidColor.b, liquidColor.a);
            data.reactionPartnerId = reactionPartnerId ?? "";
            data.reactionBonusValue = reactionBonusValue;
            return data;
        }
    }
}
