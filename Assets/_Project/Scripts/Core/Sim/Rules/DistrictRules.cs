using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// District turf (L7, data for later scene visuals). Pure, engine-free, deterministic.
    ///
    /// CityData.districts lists a city's districts (DistrictData: id, displayName, kind);
    /// BusinessSiteData.districtId places each site in one. CityState.districtTurf holds one
    /// DistrictState { districtId, control 0..100, ownerFactionId } per district, seeded at
    /// NewGame (EnsureDistricts).
    ///
    /// DistrictRules.Tick (called from EconomySim at each day rollover) moves every district's
    /// control by districtControlStepPerDay (5) toward its player-owned site share
    /// (round(100 * ownedSites / totalSitesInDistrict), 0 when the district has no sites). When
    /// control reaches districtControlCaptureThreshold (60) and the player owns at least one site
    /// there, ownerFactionId becomes OwnerIds.Player; otherwise it is the city's current
    /// ownerFactionId (city.ownerFactionId). Deterministic, no RNG. No save field beyond
    /// CityState.districtTurf; no events.
    /// </summary>
    public static class DistrictRules
    {
        /// <summary>Seeds missing DistrictState entries for the city's districts (idempotent). Returns how many were added.</summary>
        public static int EnsureDistricts(CityState city, CityData cityDef, string defaultOwnerFactionId)
        {
            if (city == null || cityDef == null || cityDef.districts == null) return 0;
            if (city.districtTurf == null) city.districtTurf = new List<DistrictState>();
            int added = 0;
            for (int i = 0; i < cityDef.districts.Count; i++)
            {
                DistrictData d = cityDef.districts[i];
                if (d == null || string.IsNullOrEmpty(d.id)) continue;
                bool found = false;
                for (int t = 0; t < city.districtTurf.Count; t++)
                {
                    DistrictState existing = city.districtTurf[t];
                    if (existing != null && existing.districtId == d.id) { found = true; break; }
                }
                if (found) continue;
                city.districtTurf.Add(new DistrictState
                {
                    districtId = d.id,
                    control = 0,
                    ownerFactionId = defaultOwnerFactionId ?? ""
                });
                added++;
            }
            return added;
        }

        /// <summary>Seeds every city's district turf from the catalog (NewGame / LoadGame). Returns entries added.</summary>
        public static int EnsureAll(WorldState state, WorldCatalog catalog)
        {
            if (state == null || catalog == null || state.cities == null) return 0;
            int added = 0;
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState city = state.cities[i];
                if (city == null) continue;
                added += EnsureDistricts(city, catalog.FindCity(city.cityId), city.ownerFactionId);
            }
            return added;
        }

        /// <summary>District state by id, or null.</summary>
        public static DistrictState FindDistrict(CityState city, string districtId)
        {
            if (city == null || city.districtTurf == null || string.IsNullOrEmpty(districtId)) return null;
            for (int i = 0; i < city.districtTurf.Count; i++)
            {
                DistrictState d = city.districtTurf[i];
                if (d != null && d.districtId == districtId) return d;
            }
            return null;
        }

        /// <summary>Sites in the district (from the city's businesses + catalog BusinessSiteData.districtId); outputs owned/total counts.</summary>
        public static void CountSites(CityState city, WorldCatalog catalog, string districtId, out int owned, out int total)
        {
            owned = 0;
            total = 0;
            if (city == null || city.businesses == null || catalog == null || string.IsNullOrEmpty(districtId)) return;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b == null) continue;
                BusinessSiteData site = catalog.FindSite(b.siteId);
                if (site == null || site.districtId != districtId) continue;
                total++;
                if (b.owner == OwnerIds.Player) owned++;
            }
        }

        /// <summary>
        /// Day rollover: moves district control toward the player-owned share and updates the
        /// owner. Returns the number of districts that changed control or owner.
        /// </summary>
        public static int Tick(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || cfg == null || catalog == null || state.cities == null) return 0;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return 0;
            int step = Math.Max(0, cfg.districtControlStepPerDay);
            int threshold = cfg.districtControlCaptureThreshold;
            int changed = 0;
            for (int ci = 0; ci < state.cities.Count; ci++)
            {
                CityState city = state.cities[ci];
                if (city == null) continue;
                CityData cityDef = catalog.FindCity(city.cityId);
                if (cityDef == null || cityDef.districts == null || cityDef.districts.Count == 0) continue;
                EnsureDistricts(city, cityDef, city.ownerFactionId);
                for (int t = 0; t < city.districtTurf.Count; t++)
                {
                    DistrictState d = city.districtTurf[t];
                    if (d == null) continue;
                    int owned, total;
                    CountSites(city, catalog, d.districtId, out owned, out total);
                    int share = total > 0 ? (int)Math.Round(100.0 * owned / total, MidpointRounding.AwayFromZero) : 0;
                    int before = d.control;
                    if (d.control < share) d.control = Math.Min(share, d.control + step);
                    else if (d.control > share) d.control = Math.Max(share, d.control - step);
                    if (d.control < 0) d.control = 0;
                    if (d.control > 100) d.control = 100;
                    string owner = (d.control >= threshold && owned > 0) ? OwnerIds.Player : (city.ownerFactionId ?? "");
                    if (d.control != before || d.ownerFactionId != owner)
                    {
                        d.ownerFactionId = owner;
                        changed++;
                    }
                    else
                    {
                        d.ownerFactionId = owner;
                    }
                }
            }
            return changed;
        }
    }
}
