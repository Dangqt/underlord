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
    }
}
