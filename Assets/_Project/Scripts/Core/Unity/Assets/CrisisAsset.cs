using UnityEngine;

namespace Underlord.Core
{
    /// <summary>L7 procedural crisis asset (one of 8 in GameDatabase.crises). Wraps the engine-free CrisisData contract.</summary>
    [CreateAssetMenu(fileName = "Crisis", menuName = "Underlord/Data/Crisis", order = 24)]
    public sealed class CrisisAsset : ScriptableObject
    {
        public CrisisData data = new CrisisData();

        public CrisisData ToData()
        {
            CrisisData copy = new CrisisData();
            if (data == null) return copy;
            copy.id = data.id ?? "";
            copy.title = data.title ?? "";
            copy.description = data.description ?? "";
            copy.choiceAText = data.choiceAText ?? "";
            copy.choiceBText = data.choiceBText ?? "";
            copy.choiceA = CopyEffect(data.choiceA);
            copy.choiceB = CopyEffect(data.choiceB);
            return copy;
        }

        private static CrisisEffect CopyEffect(CrisisEffect e)
        {
            CrisisEffect copy = new CrisisEffect();
            if (e == null) return copy;
            copy.cleanCash = e.cleanCash;
            copy.dirtyCash = e.dirtyCash;
            copy.heat = e.heat;
            copy.auditHeat = e.auditHeat;
            copy.morale = e.morale;
            copy.siteIntegrity = e.siteIntegrity;
            copy.unitLoss = e.unitLoss;
            return copy;
        }
    }
}
