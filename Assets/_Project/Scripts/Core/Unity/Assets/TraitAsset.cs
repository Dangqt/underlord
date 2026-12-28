using UnityEngine;

namespace Underlord.Core
{
    /// <summary>Level 10 hook: TraitData asset (plan.html sections 9.8, 9.9). L2 crew v1 reads chemistryMod and loyaltyDeltaPerDay through CrewRules; the other fields remain empty-schema hooks.</summary>
    [CreateAssetMenu(fileName = "Trait", menuName = "Underlord/Data/Level 10/Trait", order = 21)]
    public sealed class TraitAsset : ScriptableObject
    {
        public string id;
        public int loyaltyDeltaPerDay;
        public float skimPercent;
        public float combatMod;
        public float chemistryMod;
        public float snitchMultiplier;

        public TraitData ToData()
        {
            TraitData data = new TraitData();
            data.id = id ?? "";
            data.loyaltyDeltaPerDay = loyaltyDeltaPerDay;
            data.skimPercent = skimPercent;
            data.combatMod = combatMod;
            data.chemistryMod = chemistryMod;
            data.snitchMultiplier = snitchMultiplier;
            return data;
        }
    }
}
