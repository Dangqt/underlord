using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Core
{
    /// <summary>Level 10 hook: empty-schema RouteData asset (plan.html sections 9.8, 9.9). GameManager.Travel reads travelTicks when a route exists; otherwise BalanceConfig.travelTicks applies.</summary>
    [CreateAssetMenu(fileName = "Route", menuName = "Underlord/Data/Level 10/Route", order = 23)]
    public sealed class RouteAsset : ScriptableObject
    {
        public string fromCityId;
        public string toCityId;
        public int travelTicks;
        public float baseInterdictionRisk;
        public string ambushFactionId;
        /// <summary>L7: weigh stations on the route (each one inspection check per convoy).</summary>
        public List<string> weighStations = new List<string>();

        public RouteData ToData()
        {
            RouteData data = new RouteData();
            data.fromCityId = fromCityId ?? "";
            data.toCityId = toCityId ?? "";
            data.travelTicks = travelTicks;
            data.baseInterdictionRisk = baseInterdictionRisk;
            data.ambushFactionId = ambushFactionId ?? "";
            data.weighStations = weighStations != null ? new List<string>(weighStations) : new List<string>();
            return data;
        }
    }
}
