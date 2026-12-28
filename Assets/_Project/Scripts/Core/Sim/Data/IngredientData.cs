using System;

namespace Underlord.Core
{
    /// <summary>
    /// Engine-free ingredient data (plan.html section 06). Unity asset references (icon,
    /// bottlePrefab, pourSfx) live on the IngredientAsset asset wrapper; the effect
    /// is referenced by string id (EffectData.id) so content stays id-keyed and serializer-agnostic.
    /// </summary>
    [Serializable]
    public class IngredientData
    {
        public string id = "";
        public string displayName = "";
        public int cost = 0;
        public int valueAdd = 0;
        public int potency = 0;
        public string effectId = "";
        public ColorRGBA liquidColor = new ColorRGBA(1f, 1f, 1f, 1f);
    }
}
