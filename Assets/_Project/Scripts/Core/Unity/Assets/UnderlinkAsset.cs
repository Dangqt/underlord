using UnityEngine;

namespace Underlord.Core
{
    /// <summary>
    /// ScriptableObject wrapper for UnderlinkData (rival lieutenants and recruitable crew).
    /// Production fields: a producer sets bottlesPerDay, bottleQuality and productionProductId
    /// (any catalog product); rival lieutenants leave 0 / "".
    /// Crew fields (L2): wagePerDay (daily clean-cash wage seeded onto the assignment at recruit
    /// time; 0 = none), traitId (TraitData.id, e.g. the chemistryMod trait), productionSiteKind
    /// (BusinessData.kind the producer needs in the assigned city; "" = a laundering front).
    /// </summary>
    [CreateAssetMenu(fileName = "Underlink", menuName = "Underlord/Data/Underlink", order = 7)]
    public sealed class UnderlinkAsset : ScriptableObject
    {
        public string id;
        public string displayName;
        public string factionId;
        public int aggression;
        public int greed;
        public int competence;
        public string dialogueTreeId;
        public int bottlesPerDay;
        public float bottleQuality = 1.0f;
        public string productionProductId;
        public int wagePerDay;
        public string traitId;
        public string productionSiteKind;

        public UnderlinkData ToData()
        {
            UnderlinkData data = new UnderlinkData();
            data.id = id ?? "";
            data.displayName = displayName ?? "";
            data.factionId = factionId ?? "";
            data.aggression = aggression;
            data.greed = greed;
            data.competence = competence;
            data.dialogueTreeId = dialogueTreeId ?? "";
            data.bottlesPerDay = bottlesPerDay;
            data.bottleQuality = bottleQuality;
            data.productionProductId = productionProductId ?? "";
            data.wagePerDay = wagePerDay;
            data.traitId = traitId ?? "";
            data.productionSiteKind = productionSiteKind ?? "";
            return data;
        }
    }
}
