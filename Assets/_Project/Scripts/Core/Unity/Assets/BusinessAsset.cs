using UnityEngine;
using Underlord.Core.Minigames;

namespace Underlord.Core
{
    /// <summary>ScriptableObject wrapper for BusinessData (a business type / scheme front). scheme = the MoneyScheme the front runs (MoneyScheme.None for neutral businesses).</summary>
    [CreateAssetMenu(fileName = "Business", menuName = "Underlord/Data/Business", order = 4)]
    public sealed class BusinessAsset : ScriptableObject
    {
        public string id;
        public string displayName;
        public string kind;
        public int askPrice;
        public int launderPerDay;
        public int respectReqCharm;
        public int intimidateDiscount;
        public int heatOnIntimidate;
        public MoneyScheme scheme = MoneyScheme.None;
        /// <summary>L5 front perk (FrontPerkRules ids, "" = none) and its magnitude.</summary>
        public string perkId;
        public float perkValue;
        /// <summary>L5 multi-stage lab: true for grow_op and chop_shop.</summary>
        public bool hasLab;
        /// <summary>Wave A2: production line id (bud / shroom / elixir / block), "" for non-production businesses.</summary>
        public string lineId;

        public BusinessData ToData()
        {
            BusinessData data = new BusinessData();
            data.id = id ?? "";
            data.displayName = displayName ?? "";
            data.kind = kind ?? "";
            data.askPrice = askPrice;
            data.launderPerDay = launderPerDay;
            data.respectReqCharm = respectReqCharm;
            data.intimidateDiscount = intimidateDiscount;
            data.heatOnIntimidate = heatOnIntimidate;
            data.scheme = scheme;
            data.perkId = perkId ?? "";
            data.perkValue = perkValue;
            data.hasLab = hasLab;
            data.lineId = lineId ?? "";
            return data;
        }
    }
}
