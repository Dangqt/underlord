using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Core
{
    /// <summary>ScriptableObject wrapper for CityData. sceneName may be empty for simulated-only map nodes.</summary>
    [CreateAssetMenu(fileName = "City", menuName = "Underlord/Data/City", order = 5)]
    public sealed class CityAsset : ScriptableObject
    {
        public string id;
        public string displayName;
        public string sceneName;
        public int unlockLevel = 1;
        public List<string> neighbors = new List<string>();
        public string startingFactionId;
        public List<string> businessSites = new List<string>();
        public Vector2 mapPosition;
        public int threat;
        /// <summary>L7: multi-district cities (3 districts for the scene cities, 2 for the mid-ladder ones; empty otherwise).</summary>
        public List<DistrictData> districts = new List<DistrictData>();
        // City identity traits (CityTraitRules): defaults 0/"" = no modifier.
        public string traitId;
        public string traitName;
        public string traitLine;
        public int salePricePct;
        public int tributePct;
        public int heatGainPct;
        public int xpPct;
        public int launderPct;

        public CityData ToData()
        {
            CityData data = new CityData();
            data.id = id ?? "";
            data.displayName = displayName ?? "";
            data.sceneName = sceneName ?? "";
            data.unlockLevel = unlockLevel;
            data.neighbors = neighbors != null ? new List<string>(neighbors) : new List<string>();
            data.startingFactionId = startingFactionId ?? "";
            data.businessSites = businessSites != null ? new List<string>(businessSites) : new List<string>();
            data.mapPosition = new Vec2(mapPosition.x, mapPosition.y);
            data.threat = threat;
            data.districts = districts != null ? new List<DistrictData>(districts) : new List<DistrictData>();
            data.traitId = traitId ?? "";
            data.traitName = traitName ?? "";
            data.traitLine = traitLine ?? "";
            data.salePricePct = salePricePct;
            data.tributePct = tributePct;
            data.heatGainPct = heatGainPct;
            data.xpPct = xpPct;
            data.launderPct = launderPct;
            return data;
        }
    }
}
