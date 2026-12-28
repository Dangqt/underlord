using System;

namespace Underlord.Core
{
    /// <summary>
    /// Engine-free business site data (plan.html section 06): one physical site in one city.
    /// incomePerTick is dollars per tick accrued into BusinessState.stockpile for player-owned
    /// sites (capped at incomePerTick * ticksPerDay * BalanceConfig.stockpileCapDays).
    /// </summary>
    [Serializable]
    public class BusinessSiteData
    {
        public string siteId = "";
        public string cityId = "";
        public string kind = "";
        public int incomePerTick = 0;
        public int integrityMax = 100;
        public bool isHQ = false;
        public string sceneBindingId = "";
        /// <summary>L7 multi-district city: the DistrictData.id this site sits in ("" when the city has no districts).</summary>
        public string districtId = "";
    }
}
