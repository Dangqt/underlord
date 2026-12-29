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

        // Order-sensitive mixing reaction pair (MixCalculator order rule O1). When this
        // ingredient is poured DIRECTLY BEFORE reactionPartnerId in the same batch (adjacent in
        // addition order: [..., this, partner, ...]), reactionBonusValue is added to the batch's
        // value total (positive = reaction bonus, negative = clash penalty). Empty partner = no
        // reaction. The reverse order (partner before this) never fires this ingredient's rule.
        public string reactionPartnerId = "";
        public int reactionBonusValue = 0;
    }
}
