using System;

namespace Underlord.Core
{
    /// <summary>Result of re-evaluating who controls a city.</summary>
    public struct CityControlChange
    {
        public bool changed;
        public string previousOwner;
        public string newOwner;
        public bool capturedByPlayer;
        public bool lostByPlayer;
    }

    /// <summary>
    /// City ownership rule (plan.html section 02): a city is controlled by the owner that holds
    /// its HQ site and at least BalanceConfig.captureControlPercent (60, section 02) of its
    /// businesses — same rule for the player and for a rival faction. If the player falls below
    /// that, the city reverts to the HQ's owner (a rival faction) or the city's starting faction.
    /// Deterministic, integer percentage math.
    /// </summary>
    public static class CityControl
    {
        /// <summary>Re-evaluates city.ownerFactionId and reports what changed.</summary>
        public static CityControlChange Apply(WorldState state, CityState city, WorldCatalog catalog, BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            CityControlChange change = new CityControlChange();
            if (city == null) return change;
            change.previousOwner = city.ownerFactionId ?? "";
            change.newOwner = change.previousOwner;
            if (city.businesses == null || city.businesses.Count == 0) return change;

            int total = 0;
            string hqOwner = null;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b == null) continue;
                total++;
                BusinessSiteData site = catalog != null ? catalog.FindSite(b.siteId) : null;
                if (site != null && site.isHQ) hqOwner = b.owner;
            }
            if (total == 0) return change;

            string controller = null;
            if (!string.IsNullOrEmpty(hqOwner) && hqOwner != OwnerIds.Neutral)
            {
                int owned = CountOwner(city, hqOwner);
                if (owned * 100 >= total * cfg.captureControlPercent) controller = hqOwner;
            }

            string next = city.ownerFactionId;
            if (controller != null)
            {
                next = controller;
            }
            else if (city.ownerFactionId == OwnerIds.Player)
            {
                CityData data = catalog != null ? catalog.FindCity(city.cityId) : null;
                if (!string.IsNullOrEmpty(hqOwner) && hqOwner != OwnerIds.Player && hqOwner != OwnerIds.Neutral)
                {
                    next = hqOwner;
                }
                else if (data != null && !string.IsNullOrEmpty(data.startingFactionId))
                {
                    next = data.startingFactionId;
                }
            }

            if (next != city.ownerFactionId)
            {
                city.ownerFactionId = next;
                change.changed = true;
                change.newOwner = next;
                change.capturedByPlayer = next == OwnerIds.Player;
                change.lostByPlayer = change.previousOwner == OwnerIds.Player;
            }
            return change;
        }

        /// <summary>True when `owner` holds the HQ and at least cfg.captureControlPercent of the city's businesses.</summary>
        public static bool Controls(CityState city, string owner, WorldCatalog catalog, BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            if (city == null || city.businesses == null || string.IsNullOrEmpty(owner) || owner == OwnerIds.Neutral) return false;
            int total = 0;
            bool ownsHq = false;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b == null) continue;
                total++;
                BusinessSiteData site = catalog != null ? catalog.FindSite(b.siteId) : null;
                if (site != null && site.isHQ && b.owner == owner) ownsHq = true;
            }
            if (total == 0 || !ownsHq) return false;
            return CountOwner(city, owner) * 100 >= total * cfg.captureControlPercent;
        }

        public static int CountOwner(CityState city, string owner)
        {
            if (city == null || city.businesses == null) return 0;
            int count = 0;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b != null && b.owner == owner) count++;
            }
            return count;
        }
    }
}
