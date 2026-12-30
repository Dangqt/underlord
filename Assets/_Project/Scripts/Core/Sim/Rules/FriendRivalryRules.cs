using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Relationship stance between the player and a story character in the social &amp; rivalry loop.
    /// </summary>
    public enum SocialStance
    {
        Neutral = 0,
        Allied = 1,
        Rival = 2,
        AtWar = 3
    }

    /// <summary>
    /// Live standing record for a single story character (friend, neutral contact, or rival).
    /// </summary>
    [Serializable]
    public sealed class FriendStanding
    {
        public string characterId;
        public string displayName;
        public string cityId;
        public int trust;
        public SocialStance stance;
        public int dealsTogether;
        public int turfClashes;
    }

    /// <summary>
    /// Pure-BCL rules and session standings for cooperating with or clashing against the 20 story characters.
    /// </summary>
    public static class FriendRivalryRules
    {
        public const int MinTrust = 0;
        public const int MaxTrust = 100;
        public const int DefaultTrust = 50;

        public const int AlliedThreshold = 65;
        public const int RivalThreshold = 25;
        public const int AtWarThreshold = 10;

        /// <summary>
        /// Splits gross co-op deal revenue between player and friend.
        /// Higher trust yields a better share for the player, scaling smoothly from 45/55 at trust 0
        /// up to 75/25 at trust 100. Always preserves playerShare + friendShare == grossRevenue.
        /// </summary>
        public static (int playerShare, int friendShare) ComputeCoopSplit(int grossRevenue, int trust)
        {
            if (grossRevenue <= 0) return (0, 0);

            int clampedTrust = Clamp(trust, MinTrust, MaxTrust);
            double playerPct = 0.45 + 0.30 * (clampedTrust / 100.0);
            int playerShare = (int)Math.Round(grossRevenue * playerPct, MidpointRounding.AwayFromZero);
            if (playerShare < 0) playerShare = 0;
            if (playerShare > grossRevenue) playerShare = grossRevenue;
            int friendShare = grossRevenue - playerShare;
            return (playerShare, friendShare);
        }

        /// <summary>
        /// Returns a 0..1 probability that an ally flips rival when trust is low and city heat is high.
        /// High trust (&gt;= 85) under low heat (&lt;= 25) yields 0.
        /// </summary>
        public static float BetrayalChance01(int trust, int cityHeat)
        {
            int clampedTrust = Clamp(trust, MinTrust, MaxTrust);
            int clampedHeat = Clamp(cityHeat, 0, 100);

            if (clampedTrust >= 85 && clampedHeat <= 25) return 0f;

            float distrust = (100f - clampedTrust) / 100f;
            float heatFactor = clampedHeat / 100f;
            float raw = (distrust * 0.55f + heatFactor * 0.45f)
                        * (0.35f + 0.65f * distrust)
                        * (0.25f + 0.75f * heatFactor);

            if (raw < 0f) return 0f;
            if (raw > 1f) return 1f;
            return raw;
        }

        /// <summary>
        /// Evaluates an alliance proposal using current trust, player respect, and cash sweetener.
        /// </summary>
        public static (bool accepted, int trustDelta, string reason) EvaluateAllianceOffer(
            int trust,
            int playerRespect,
            int offerCash)
        {
            int clampedTrust = Clamp(trust, MinTrust, MaxTrust);
            int respect = playerRespect > 0 ? playerRespect : 0;
            int cash = offerCash > 0 ? offerCash : 0;

            if (clampedTrust <= AtWarThreshold && cash < 1000)
            {
                int smallDelta = cash > 0 ? 4 : 0;
                return (false, smallDelta, "Bad blood runs too deep. Bring at least $1,000 tribute to talk peace.");
            }

            int respectBonus = Math.Min(35, respect / 2);
            int cashBonus = Math.Min(35, cash / 50);
            int score = clampedTrust + respectBonus + cashBonus;

            if (score >= 85)
            {
                int gain = Clamp(12 + (cashBonus / 3) + (respectBonus / 5), 10, 30);
                string reason;
                if (clampedTrust <= RivalThreshold)
                {
                    reason = "You bought their respect back. Alliance sealed.";
                }
                else if (cash >= 500)
                {
                    reason = "Cash talks and your name carries weight. Deal struck.";
                }
                else
                {
                    reason = "They trust your crew. Alliance forged.";
                }
                return (true, gain, reason);
            }

            if (score >= 65)
            {
                int warmDelta = cash >= 250 ? 8 : 4;
                return (false, warmDelta, "Close, but not enough yet. Build more respect or sweeten the offer.");
            }

            int delta = cash >= 500 ? 5 : (cash > 0 ? 2 : -2);
            return (false, delta, "They turned you down cold. Earn more trust or bring real cash.");
        }

        /// <summary>
        /// Maps a 0..100 trust value to the corresponding SocialStance band.
        /// &gt;= 65 Allied, &lt;= 10 AtWar, &lt;= 25 Rival, otherwise Neutral.
        /// </summary>
        public static SocialStance StanceForTrust(int trust)
        {
            int clamped = Clamp(trust, MinTrust, MaxTrust);
            if (clamped >= AlliedThreshold) return SocialStance.Allied;
            if (clamped <= AtWarThreshold) return SocialStance.AtWar;
            if (clamped <= RivalThreshold) return SocialStance.Rival;
            return SocialStance.Neutral;
        }

        /// <summary>
        /// Adjusts trust by delta, clamps to 0..100, and updates stance automatically.
        /// </summary>
        public static SocialStance ShiftTrust(FriendStanding s, int delta)
        {
            if (s == null) return SocialStance.Neutral;
            s.trust = Clamp(s.trust + delta, MinTrust, MaxTrust);
            s.stance = StanceForTrust(s.trust);
            return s.stance;
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        /// <summary>
        /// Session-scoped live standings store keyed by characterId.
        /// Uses a plain List backing store to stay 100% compliant with Core Sim structure invariants
        /// without adding fields to WorldState.
        /// </summary>
        public static class RuntimeStandings
        {
            private static readonly object s_lock = new object();
            private static readonly List<FriendStanding> s_entries = new List<FriendStanding>();

            public static FriendStanding GetOrCreate(
                string characterId,
                string displayName = "",
                string cityId = "",
                int initialTrust = DefaultTrust)
            {
                if (string.IsNullOrEmpty(characterId)) return null;

                lock (s_lock)
                {
                    FriendStanding existing = FindLocked(characterId);
                    if (existing != null)
                    {
                        if (!string.IsNullOrEmpty(displayName) && string.IsNullOrEmpty(existing.displayName))
                        {
                            existing.displayName = displayName;
                        }
                        if (!string.IsNullOrEmpty(cityId) && string.IsNullOrEmpty(existing.cityId))
                        {
                            existing.cityId = cityId;
                        }
                        return existing;
                    }

                    int trust = Clamp(initialTrust, MinTrust, MaxTrust);
                    FriendStanding created = new FriendStanding
                    {
                        characterId = characterId,
                        displayName = string.IsNullOrEmpty(displayName) ? characterId : displayName,
                        cityId = cityId ?? "",
                        trust = trust,
                        stance = StanceForTrust(trust),
                        dealsTogether = 0,
                        turfClashes = 0
                    };
                    s_entries.Add(created);
                    return created;
                }
            }

            public static FriendStanding Find(string characterId)
            {
                if (string.IsNullOrEmpty(characterId)) return null;
                lock (s_lock)
                {
                    return FindLocked(characterId);
                }
            }

            public static List<FriendStanding> AllStandings()
            {
                lock (s_lock)
                {
                    return new List<FriendStanding>(s_entries);
                }
            }

            public static FriendStanding SetStance(
                string characterId,
                SocialStance stance,
                string displayName = "",
                string cityId = "")
            {
                if (string.IsNullOrEmpty(characterId)) return null;

                lock (s_lock)
                {
                    FriendStanding standing = GetOrCreateLocked(characterId, displayName, cityId, DefaultTrust);
                    standing.stance = stance;
                    switch (stance)
                    {
                        case SocialStance.Allied:
                            if (standing.trust < AlliedThreshold) standing.trust = 70;
                            break;
                        case SocialStance.Rival:
                            if (standing.trust > RivalThreshold || standing.trust <= AtWarThreshold) standing.trust = 20;
                            break;
                        case SocialStance.AtWar:
                            if (standing.trust > AtWarThreshold) standing.trust = 5;
                            break;
                        default:
                            if (standing.trust >= AlliedThreshold || standing.trust <= RivalThreshold) standing.trust = DefaultTrust;
                            break;
                    }
                    return standing;
                }
            }

            public static FriendStanding AdjustTrust(
                string characterId,
                int delta,
                string displayName = "",
                string cityId = "")
            {
                if (string.IsNullOrEmpty(characterId)) return null;

                lock (s_lock)
                {
                    FriendStanding standing = GetOrCreateLocked(characterId, displayName, cityId, DefaultTrust);
                    ShiftTrust(standing, delta);
                    return standing;
                }
            }

            public static FriendStanding RecordCoopDeal(
                string characterId,
                int trustBonus = 6,
                string displayName = "",
                string cityId = "")
            {
                if (string.IsNullOrEmpty(characterId)) return null;

                lock (s_lock)
                {
                    FriendStanding standing = GetOrCreateLocked(characterId, displayName, cityId, DefaultTrust);
                    standing.dealsTogether++;
                    ShiftTrust(standing, trustBonus);
                    return standing;
                }
            }

            public static FriendStanding RecordTurfClash(
                string characterId,
                int trustPenalty = -12,
                string displayName = "",
                string cityId = "")
            {
                if (string.IsNullOrEmpty(characterId)) return null;

                lock (s_lock)
                {
                    FriendStanding standing = GetOrCreateLocked(characterId, displayName, cityId, DefaultTrust);
                    standing.turfClashes++;
                    ShiftTrust(standing, trustPenalty);
                    return standing;
                }
            }

            /// <summary>
            /// Seeds standings for all playable characters in the catalog (excluding the player's own characterId).
            /// Existing entries are preserved and not overwritten.
            /// </summary>
            public static void SeedFromCatalog(WorldCatalog catalog, string playerCharacterId = "")
            {
                if (catalog == null || catalog.playableCharacters == null) return;

                lock (s_lock)
                {
                    for (int i = 0; i < catalog.playableCharacters.Count; i++)
                    {
                        PlayableCharacterData ch = catalog.playableCharacters[i];
                        if (ch == null || string.IsNullOrEmpty(ch.id)) continue;
                        if (!string.IsNullOrEmpty(playerCharacterId) &&
                            string.Equals(ch.id, playerCharacterId, StringComparison.Ordinal))
                        {
                            continue;
                        }
                        string name = !string.IsNullOrEmpty(ch.displayName) ? ch.displayName : ch.id;
                        GetOrCreateLocked(ch.id, name, ch.startCityId ?? "", DefaultTrust);
                    }
                }
            }

            public static void Reset()
            {
                lock (s_lock)
                {
                    s_entries.Clear();
                }
            }

            private static FriendStanding FindLocked(string characterId)
            {
                for (int i = 0; i < s_entries.Count; i++)
                {
                    if (string.Equals(s_entries[i].characterId, characterId, StringComparison.Ordinal))
                    {
                        return s_entries[i];
                    }
                }
                return null;
            }

            private static FriendStanding GetOrCreateLocked(
                string characterId,
                string displayName,
                string cityId,
                int initialTrust)
            {
                FriendStanding existing = FindLocked(characterId);
                if (existing != null)
                {
                    if (!string.IsNullOrEmpty(displayName) && string.IsNullOrEmpty(existing.displayName))
                    {
                        existing.displayName = displayName;
                    }
                    if (!string.IsNullOrEmpty(cityId) && string.IsNullOrEmpty(existing.cityId))
                    {
                        existing.cityId = cityId;
                    }
                    return existing;
                }

                int trust = Clamp(initialTrust, MinTrust, MaxTrust);
                FriendStanding created = new FriendStanding
                {
                    characterId = characterId,
                    displayName = string.IsNullOrEmpty(displayName) ? characterId : displayName,
                    cityId = cityId ?? "",
                    trust = trust,
                    stance = StanceForTrust(trust),
                    dealsTogether = 0,
                    turfClashes = 0
                };
                s_entries.Add(created);
                return created;
            }
        }
    }
}
