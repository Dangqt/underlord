using UnityEngine;

namespace Underlord.Core
{
    /// <summary>ScriptableObject wrapper for BusinessSiteData. sceneBindingId links a site to its scene BusinessSite component.</summary>
    [CreateAssetMenu(fileName = "BusinessSite", menuName = "Underlord/Data/Business Site", order = 8)]
    public sealed class BusinessSiteAsset : ScriptableObject
    {
        public string siteId;
        public string cityId;
        public string kind;
        public int incomePerTick;
        public int integrityMax = 100;
        public bool isHQ;
        public string sceneBindingId;
        /// <summary>L7: DistrictData.id the site sits in ("" when the city has no districts).</summary>
        public string districtId;

        public BusinessSiteData ToData()
        {
            BusinessSiteData data = new BusinessSiteData();
            data.siteId = siteId ?? "";
            data.cityId = cityId ?? "";
            data.kind = kind ?? "";
            data.incomePerTick = incomePerTick;
            data.integrityMax = integrityMax;
            data.isHQ = isHQ;
            data.sceneBindingId = sceneBindingId ?? "";
            data.districtId = districtId ?? "";
            return data;
        }
    }
}
