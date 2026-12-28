using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// The save file (plan.html section 02). Flat lists and string ids only: no maps/hashes, no
    /// object references between entries, so the engine serializer can (de)serialize it and it
    /// can be swapped later. Money is integer dollars. Owned by GameManager; mutated only through
    /// GameManager or the pure simulator it calls.
    /// </summary>
    [Serializable]
    public class WorldState
    {
        /// <summary>
        /// Structural fallback cap for the WorldEvent log (plan section 02: last 50 events) used
        /// when no BalanceConfig is at hand (migration / normalisation). The live tunable is
        /// BalanceConfig.maxEventLogEntries (default 50), which the simulator and GameManager pass
        /// to AddEvent(evt, maxEntries).
        /// </summary>
        public const int DefaultMaxLogEntries = 50;

        public int schemaVersion = SaveMigration.CurrentVersion;
        public long tickIndex;   // world clock: 1 tick = 1 in-game hour; tick 0 = Day 1, 00:00
        public long lastSimUtc;  // Unix seconds of the last simulated tick, for offline catch-up
        public PlayerProgress player = new PlayerProgress();
        public List<CityState> cities = new List<CityState>();
        /// <summary>System 9 (v12, T-01): the player's vehicles (VehicleState; the starting car + its trunk link; VehicleRules).</summary>
        public List<VehicleState> vehicles = new List<VehicleState>();
        /// <summary>Phase 3 (v13): the contacts web dossier (ContactState; ContactRules.EnsureContacts builds the roster).</summary>
        public List<ContactState> contacts = new List<ContactState>();
        public List<WorldEvent> log = new List<WorldEvent>();

        public CityState FindCity(string cityId)
        {
            if (cities == null || string.IsNullOrEmpty(cityId)) return null;
            for (int i = 0; i < cities.Count; i++)
            {
                CityState c = cities[i];
                if (c != null && c.cityId == cityId) return c;
            }
            return null;
        }

        public BusinessState FindBusiness(string siteId, out CityState city)
        {
            city = null;
            if (cities == null || string.IsNullOrEmpty(siteId)) return null;
            for (int i = 0; i < cities.Count; i++)
            {
                CityState c = cities[i];
                if (c == null || c.businesses == null) continue;
                for (int j = 0; j < c.businesses.Count; j++)
                {
                    BusinessState b = c.businesses[j];
                    if (b != null && b.siteId == siteId)
                    {
                        city = c;
                        return b;
                    }
                }
            }
            return null;
        }

        /// <summary>Appends a world event and trims the log to the newest DefaultMaxLogEntries entries.</summary>
        public void AddEvent(WorldEvent evt)
        {
            AddEvent(evt, DefaultMaxLogEntries);
        }

        /// <summary>Appends a world event and trims the log to the newest maxEntries entries (production passes BalanceConfig.maxEventLogEntries).</summary>
        public void AddEvent(WorldEvent evt, int maxEntries)
        {
            if (evt == null) return;
            if (log == null) log = new List<WorldEvent>();
            log.Add(evt);
            TrimLog(maxEntries);
        }

        /// <summary>Keeps only the newest maxEntries events.</summary>
        public void TrimLog(int maxEntries)
        {
            if (log == null) return;
            if (maxEntries < 0) maxEntries = 0;
            int excess = log.Count - maxEntries;
            if (excess > 0) log.RemoveRange(0, excess);
        }
    }
}
