using UnityEngine;

namespace Underlord.Core
{
    /// <summary>Level 10 hook: empty-schema MutationRuleData asset (plan.html sections 9.8, 9.9). No v2 logic reads it.</summary>
    [CreateAssetMenu(fileName = "MutationRule", menuName = "Underlord/Data/Level 10/Mutation Rule", order = 20)]
    public sealed class MutationRuleAsset : ScriptableObject
    {
        public string baseEffectId;
        public string ingredientId;
        public string resultingEffectId;
        public float crazeWeight;

        public MutationRuleData ToData()
        {
            MutationRuleData data = new MutationRuleData();
            data.baseEffectId = baseEffectId ?? "";
            data.ingredientId = ingredientId ?? "";
            data.resultingEffectId = resultingEffectId ?? "";
            data.crazeWeight = crazeWeight;
            return data;
        }
    }
}
