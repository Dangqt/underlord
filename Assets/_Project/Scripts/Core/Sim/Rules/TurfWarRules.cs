using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Escalation tier for district turf tension (0..100).
    /// </summary>
    public enum TurfWarTier
    {
        Cold = 0,
        Skirmish = 1,
        BlockWar = 2,
        SyndicateWar = 3
    }

    /// <summary>
    /// Live runtime status for one of a city's 5 turf districts.
    /// Pure BCL and JSON-safe (no UnityEngine, no Dictionary).
    /// </summary>
    [Serializable]
    public sealed class TurfDistrictStatus
    {
        public string cityId = "";
        public int districtIndex;       // 1..5
        public string districtName = "";
        public string ownerId = "";     // "player" or rival character id
        public string ownerName = "";
        public int controlPct;          // 0..100
        public int tension;             // 0..100
        public bool warActive;
        public int wagerCash;
        public int enemiesRemaining;
        public int totalEnemies;
        public string challengerId = "";
        public string challengerName = "";
    }

    /// <summary>
    /// Pure-BCL high-stakes Turf War engine and session tracker.
    /// Tracks 5 districts per city (matching F1CityGenerator's 5 city districts) without
    /// modifying WorldState schema fields.
    /// </summary>
    public static class TurfWarRules
    {
        public const string PlayerOwnerId = "player";
        public const string PlayerOwnerName = "You";
        public const int DistrictCount = 5;

        private sealed class CityDistrictBucket
        {
            public string cityId;
            public List<TurfDistrictStatus> districts;
        }

        private static readonly List<CityDistrictBucket> _buckets = new List<CityDistrictBucket>();
        private static TurfDistrictStatus _activeWar;

        /// <summary>Currently active turf war across any city, or null if none is active.</summary>
        public static TurfDistrictStatus ActiveWar
        {
            get { return _activeWar; }
        }

        /// <summary>
        /// Maps district tension (0..100) to its TurfWarTier:
        /// 0..29 Cold, 30..59 Skirmish, 60..84 BlockWar, 85..100 SyndicateWar.
        /// </summary>
        public static TurfWarTier TierForTension(int tension)
        {
            int clamped = Clamp(tension, 0, 100);
            if (clamped >= 85) return TurfWarTier.SyndicateWar;
            if (clamped >= 60) return TurfWarTier.BlockWar;
            if (clamped >= 30) return TurfWarTier.Skirmish;
            return TurfWarTier.Cold;
        }

        /// <summary>
        /// Computes high-stakes wager ($350..$2,500), enemy wave count (3..8),
        /// and respect reward (+8..+30) for a district (1..5) and war tier.
        /// </summary>
        public static (int wagerCash, int enemyCount, int respectReward) ComputeStakes(int districtIndex, TurfWarTier tier)
        {
            int d = Clamp(districtIndex, 1, DistrictCount);
            int tierIdx = Clamp((int)tier, 0, 3);

            int baseWager;
            int baseEnemies;
            int baseRespect;

            switch ((TurfWarTier)tierIdx)
            {
                case TurfWarTier.Skirmish:
                    baseWager = 650;
                    baseEnemies = 4;
                    baseRespect = 13;
                    break;
                case TurfWarTier.BlockWar:
                    baseWager = 1150;
                    baseEnemies = 5;
                    baseRespect = 18;
                    break;
                case TurfWarTier.SyndicateWar:
                    baseWager = 1700;
                    baseEnemies = 6;
                    baseRespect = 22;
                    break;
                default:
                    baseWager = 350;
                    baseEnemies = 3;
                    baseRespect = 8;
                    break;
            }

            int wagerCash = Clamp(baseWager + (d - 1) * 200, 350, 2500);
            int enemyCount = Clamp(baseEnemies + (d - 1) / 2, 3, 8);
            int respectReward = Clamp(baseRespect + (d - 1) * 2, 8, 30);

            return (wagerCash, enemyCount, respectReward);
        }

        /// <summary>
        /// Resolves a player turf war victory: flips district ownership to "player",
        /// sets controlPct = 100, tension = 15, warActive = false, and returns
        /// (cashReward, respectReward, xpReward).
        /// </summary>
        public static (int cashReward, int respectReward, int xpReward) ResolveVictory(TurfDistrictStatus d, int playerRespect)
        {
            if (d == null) return (0, 0, 0);

            TurfWarTier tier = TierForTension(d.tension);
            var stakes = ComputeStakes(d.districtIndex, tier);
            int wager = d.wagerCash > 0 ? d.wagerCash : stakes.wagerCash;
            int clampedRespect = Clamp(playerRespect, 0, 100);
            int respectBonusCash = (clampedRespect / 10) * 25;

            int cashReward = wager * 2 + respectBonusCash;
            int respectReward = stakes.respectReward;
            int xpReward = 35 + Clamp(d.districtIndex, 1, DistrictCount) * 15 + (int)tier * 20;

            d.ownerId = PlayerOwnerId;
            d.ownerName = PlayerOwnerName;
            d.controlPct = 100;
            d.tension = 15;
            d.warActive = false;
            d.enemiesRemaining = 0;
            d.wagerCash = 0;
            d.challengerId = "";
            d.challengerName = "";

            if (_activeWar == d)
            {
                _activeWar = null;
            }

            return (cashReward, respectReward, xpReward);
        }

        /// <summary>
        /// Resolves a player turf war defeat: rival claims the district (ownerId = rivalId,
        /// controlPct = 35, warActive = false) and returns (cashLost, heatAdded).
        /// </summary>
        public static (int cashLost, int heatAdded) ResolveDefeat(TurfDistrictStatus d, string rivalId, string rivalName)
        {
            if (d == null) return (0, 0);

            TurfWarTier tier = TierForTension(d.tension);
            var stakes = ComputeStakes(d.districtIndex, tier);
            int cashLost = d.wagerCash > 0 ? d.wagerCash : stakes.wagerCash;
            int heatAdded = 10 + (int)tier * 5;

            d.ownerId = string.IsNullOrEmpty(rivalId) ? "rival" : rivalId;
            d.ownerName = string.IsNullOrEmpty(rivalName) ? "Rival Crew" : rivalName;
            d.controlPct = 35;
            d.tension = Clamp(d.tension + 15, 0, 100);
            d.warActive = false;
            d.enemiesRemaining = 0;
            d.wagerCash = 0;
            d.challengerId = "";
            d.challengerName = "";

            if (_activeWar == d)
            {
                _activeWar = null;
            }

            return (cashLost, heatAdded);
        }

        /// <summary>
        /// Returns the 5 turf districts for a city, seeding them deterministically on first access.
        /// District names match F1CityGenerator's 5 city districts.
        /// </summary>
        public static List<TurfDistrictStatus> GetOrSeedDistricts(string cityId)
        {
            string key = NormalizeCityId(cityId);
            for (int i = 0; i < _buckets.Count; i++)
            {
                if (string.Equals(_buckets[i].cityId, key, StringComparison.OrdinalIgnoreCase))
                {
                    return _buckets[i].districts;
                }
            }

            List<TurfDistrictStatus> seeded = new List<TurfDistrictStatus>(DistrictCount)
            {
                new TurfDistrictStatus
                {
                    cityId = key,
                    districtIndex = 1,
                    districtName = F1CityGenerator.District1Name,
                    ownerId = PlayerOwnerId,
                    ownerName = PlayerOwnerName,
                    controlPct = 75,
                    tension = 20
                },
                new TurfDistrictStatus
                {
                    cityId = key,
                    districtIndex = 2,
                    districtName = F1CityGenerator.District2Name,
                    ownerId = "strip_bosses",
                    ownerName = "Strip Bosses",
                    controlPct = 40,
                    tension = 42
                },
                new TurfDistrictStatus
                {
                    cityId = key,
                    districtIndex = 3,
                    districtName = F1CityGenerator.District3Name,
                    ownerId = "dock_crew",
                    ownerName = "Dockside Crew",
                    controlPct = 30,
                    tension = 55
                },
                new TurfDistrictStatus
                {
                    cityId = key,
                    districtIndex = 4,
                    districtName = F1CityGenerator.District4Name,
                    ownerId = "bayou_ring",
                    ownerName = "Bayou Ring",
                    controlPct = 20,
                    tension = 68
                },
                new TurfDistrictStatus
                {
                    cityId = key,
                    districtIndex = 5,
                    districtName = F1CityGenerator.District5Name,
                    ownerId = "foundry_outfit",
                    ownerName = "Foundry Outfit",
                    controlPct = 10,
                    tension = 86
                }
            };

            _buckets.Add(new CityDistrictBucket
            {
                cityId = key,
                districts = seeded
            });

            return seeded;
        }

        /// <summary>Finds a district (1..5) in the given city, seeding the city if needed.</summary>
        public static TurfDistrictStatus FindDistrict(string cityId, int districtIndex)
        {
            int idx = Clamp(districtIndex, 1, DistrictCount);
            List<TurfDistrictStatus> list = GetOrSeedDistricts(cityId);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].districtIndex == idx) return list[i];
            }
            return list.Count > 0 ? list[0] : null;
        }

        /// <summary>
        /// Starts a high-stakes turf war in the given city and district (1..5) against a rival.
        /// Sets ActiveWar and populates wagerCash, totalEnemies, and enemiesRemaining.
        /// </summary>
        public static TurfDistrictStatus StartWar(string cityId, int districtIndex, string rivalId, string rivalName)
        {
            TurfDistrictStatus target = FindDistrict(cityId, districtIndex);
            if (target == null) return null;

            if (_activeWar != null && _activeWar != target)
            {
                _activeWar.warActive = false;
                _activeWar.enemiesRemaining = 0;
                _activeWar.wagerCash = 0;
            }

            if (target.tension < 30)
            {
                target.tension = 35;
            }

            TurfWarTier tier = TierForTension(target.tension);
            var stakes = ComputeStakes(target.districtIndex, tier);

            string safeRivalId = string.IsNullOrEmpty(rivalId) ? "rival" : rivalId;
            string safeRivalName = string.IsNullOrEmpty(rivalName) ? "Rival Crew" : rivalName;

            if (!string.Equals(target.ownerId, PlayerOwnerId, StringComparison.OrdinalIgnoreCase))
            {
                target.ownerId = safeRivalId;
                target.ownerName = safeRivalName;
            }

            target.challengerId = safeRivalId;
            target.challengerName = safeRivalName;
            target.warActive = true;
            target.wagerCash = stakes.wagerCash;
            target.totalEnemies = stakes.enemyCount;
            target.enemiesRemaining = stakes.enemyCount;

            _activeWar = target;
            return target;
        }

        /// <summary>
        /// Records one rival combatant defeated in the given district war.
        /// Returns true when the war is active and all enemies have been cleared.
        /// </summary>
        public static bool RecordEnemyDefeated(TurfDistrictStatus d)
        {
            if (d == null || !d.warActive) return false;
            if (d.enemiesRemaining > 0) d.enemiesRemaining--;
            return d.enemiesRemaining <= 0;
        }

        /// <summary>Adjusts district tension clamped to 0..100 and returns the new value.</summary>
        public static int AdjustTension(TurfDistrictStatus d, int delta)
        {
            if (d == null) return 0;
            d.tension = Clamp(d.tension + delta, 0, 100);
            return d.tension;
        }

        /// <summary>Counts how many of the 5 districts in a city are owned by the player.</summary>
        public static int CountPlayerDistricts(string cityId)
        {
            List<TurfDistrictStatus> list = GetOrSeedDistricts(cityId);
            int count = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].ownerId, PlayerOwnerId, StringComparison.OrdinalIgnoreCase))
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>Clears all session turf war state (call on NewGame / LoadGame / test teardown).</summary>
        public static void Reset()
        {
            _buckets.Clear();
            _activeWar = null;
        }

        private static string NormalizeCityId(string cityId)
        {
            return string.IsNullOrWhiteSpace(cityId) ? "default" : cityId.Trim();
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
