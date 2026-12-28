using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>What one CityControlRules.ProcessCity call did (for GameManager / tests).</summary>
    public struct CityControlOutcome
    {
        public bool changed;
        public bool capturedByPlayer;
        /// <summary>True when this call added the city to PlayerProgress.capturedCityIds (first capture -> xpFirstCityCapture).</summary>
        public bool capturedFirstTime;
        public bool lostByPlayer;
        public string previousOwner;
        public string newOwner;
        /// <summary>The single WorldEvent logged for this call (city_captured / city_lost / city_flipped), or null.</summary>
        public WorldEvent worldEvent;
    }

    /// <summary>
    /// City capture / loss bookkeeping (plan.html section 02, M7):
    ///   Capture : the player holds the city's HQ site and >= BalanceConfig.captureControlPercent
    ///             (60) of its businesses -> city.ownerFactionId = OwnerIds.Player, the city id is
    ///             recorded once in PlayerProgress.capturedCityIds, first capture awards
    ///             xpFirstCityCapture (100) and logs a city_captured WorldEvent ("<City> is yours.").
    ///   HQ loss : a player-owned city whose HQ site has integrity &lt;= 0 flips back to the resident
    ///             rival (the city's underlink faction, else the city's starting faction): the HQ
    ///             is reset to its owner-faction integrity and its dollar stockpile cleared; the
    ///             city is re-evaluated, ownerFactionId reverts and a city_lost event is logged.
    ///             (Rival raids in FactionAISim already flip a site whose integrity hits 0; this
    ///             check also covers forced states and any future damage source.)
    ///   Other   : rival-to-rival control changes (rival absorbs the HQ + 60%) log city_flipped.
    /// Data-driven: the HQ is found through BusinessSiteData.isHQ and the rival through
    /// UnderlinkData.factionId / CityData.startingFactionId — no site or city id literals.
    /// Called once per city at the end of every tick (RunStateRules.Update, from WorldSimulator)
    /// and immediately after a player purchase via GameManager.RefreshCityControl.
    /// </summary>
    public static class CityControlRules
    {
        public static CityControlOutcome ProcessCity(WorldState state, CityState city, WorldCatalog catalog, BalanceConfig cfg, long tick)
        {
            CityControlOutcome outcome = new CityControlOutcome();
            if (state == null || city == null || catalog == null || cfg == null) return outcome;
            PlayerProgress player = state.player;

            // 1. HQ integrity loss: a player-owned city whose HQ was reduced to <= 0 integrity flips back.
            if (city.ownerFactionId == OwnerIds.Player)
            {
                BusinessState hq = FindHq(city, catalog);
                if (hq != null && hq.owner == OwnerIds.Player && hq.integrity <= 0)
                {
                    string rival = ResidentRivalFaction(city, catalog);
                    BusinessSiteData hqSite = catalog.FindSite(hq.siteId);
                    hq.owner = rival;
                    if (hqSite != null && hqSite.integrityMax > 0) hq.integrity = hqSite.integrityMax;
                    hq.stockpile = 0;
                }
            }

            // 2. Territory rule: HQ + >= captureControlPercent for one owner, else revert to the
            //    HQ owner (rival) or the city's starting faction.
            CityControlChange change = CityControl.Apply(state, city, catalog, cfg);
            outcome.previousOwner = change.previousOwner;
            outcome.newOwner = change.newOwner;
            if (!change.changed) return outcome;

            outcome.changed = true;
            outcome.capturedByPlayer = change.capturedByPlayer;
            outcome.lostByPlayer = change.lostByPlayer;

            if (change.capturedByPlayer)
            {
                if (player != null)
                {
                    if (player.capturedCityIds == null) player.capturedCityIds = new List<string>();
                    if (!player.capturedCityIds.Contains(city.cityId))
                    {
                        player.capturedCityIds.Add(city.cityId);
                        outcome.capturedFirstTime = true;
                        ProgressionSystem.AwardXp(player, cfg.xpFirstCityCapture, cfg, out _);
                    }
                }
                outcome.worldEvent = LogEvent(state, cfg, tick, city.cityId, WorldEventTypes.CityCaptured, OwnerIds.Player, city.cityId,
                    CityLabel(catalog, city.cityId) + " is yours.");
            }
            else if (change.lostByPlayer)
            {
                outcome.worldEvent = LogEvent(state, cfg, tick, city.cityId, WorldEventTypes.CityLost, change.newOwner ?? "", city.cityId,
                    CityLabel(catalog, city.cityId) + " has fallen to " + FactionLabel(catalog, change.newOwner) + ".");
            }
            else
            {
                outcome.worldEvent = LogEvent(state, cfg, tick, city.cityId, WorldEventTypes.CityFlipped, change.newOwner ?? "", city.cityId,
                    CityLabel(catalog, city.cityId) + " is now controlled by " + FactionLabel(catalog, change.newOwner) + ".");
            }
            return outcome;
        }

        /// <summary>The city's HQ business (BusinessSiteData.isHQ), or null.</summary>
        public static BusinessState FindHq(CityState city, WorldCatalog catalog)
        {
            if (city == null || city.businesses == null || catalog == null) return null;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b == null) continue;
                BusinessSiteData site = catalog.FindSite(b.siteId);
                if (site != null && site.isHQ) return b;
            }
            return null;
        }

        /// <summary>The rival faction that takes a lost city back: the resident underlink's faction, else the city's starting faction.</summary>
        public static string ResidentRivalFaction(CityState city, WorldCatalog catalog)
        {
            if (city == null || catalog == null) return OwnerIds.Neutral;
            UnderlinkData underlink = catalog.FindUnderlink(city.underlinkId);
            if (underlink != null && !string.IsNullOrEmpty(underlink.factionId) && underlink.factionId != OwnerIds.Player) return underlink.factionId;
            CityData data = catalog.FindCity(city.cityId);
            if (data != null && !string.IsNullOrEmpty(data.startingFactionId) && data.startingFactionId != OwnerIds.Player) return data.startingFactionId;
            return OwnerIds.Neutral;
        }

        private static WorldEvent LogEvent(WorldState state, BalanceConfig cfg, long tick, string cityId, string type, string actorId, string targetId, string summary)
        {
            WorldEvent evt = new WorldEvent(tick, cityId, type, actorId, targetId, summary);
            state.AddEvent(evt, cfg.maxEventLogEntries);
            return evt;
        }

        private static string CityLabel(WorldCatalog catalog, string cityId)
        {
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }

        private static string FactionLabel(WorldCatalog catalog, string factionId)
        {
            if (factionId == OwnerIds.Player) return "you";
            FactionData f = catalog != null ? catalog.FindFaction(factionId) : null;
            return f != null && !string.IsNullOrEmpty(f.displayName) ? f.displayName : (factionId ?? "");
        }
    }
}
