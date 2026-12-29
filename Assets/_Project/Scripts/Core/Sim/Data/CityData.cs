using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Engine-free city data (plan.html section 06). sceneName is empty for simulated-only map nodes.
    /// mapPosition is a plain Vec2; CityAsset holds the Unity Vector2.
    /// </summary>
    [Serializable]
    public class CityData
    {
        public string id = "";
        public string displayName = "";
        public string sceneName = "";
        public int unlockLevel = 1;
        public List<string> neighbors = new List<string>();
        public string startingFactionId = "";
        public List<string> businessSites = new List<string>();
        public Vec2 mapPosition = new Vec2(0f, 0f);
        public int threat = 0;
        /// <summary>L7 multi-district cities: the districts sites sit in (empty for single-district cities).</summary>
        public List<DistrictData> districts = new List<DistrictData>();
        // City identity traits (CityTraitRules; all defaults 0/"" = no modifier). Content lives in
        // the seeder (docs/design/city-traits.md); the rule reads these fields only.
        /// <summary>Trait id ("" = no trait), e.g. "boomtown".</summary>
        public string traitId = "";
        /// <summary>Short trait name for the UI, e.g. "Boomtown".</summary>
        public string traitName = "";
        /// <summary>One-line player copy for the city (flavour).</summary>
        public string traitLine = "";
        /// <summary>Dirty sale payout percent (+15 = +15% on the final sale price).</summary>
        public int salePricePct = 0;
        /// <summary>Weekly tribute quota percent when this is the player's current city at the due tick.</summary>
        public int tributePct = 0;
        /// <summary>Heat GAIN percent (positive = hotter, negative = quieter); decay/relief never scaled.</summary>
        public int heatGainPct = 0;
        /// <summary>Sale + tribute XP percent.</summary>
        public int xpPct = 0;
        /// <summary>Laundering front daily capacity percent for the fronts in this city.</summary>
        public int launderPct = 0;
    }
}
