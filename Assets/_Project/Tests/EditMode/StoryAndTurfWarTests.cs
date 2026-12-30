using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Tests.EditMode
{
    [TestFixture]
    public class StoryAndTurfWarTests
    {
        private static readonly string[] CorridorCities =
        {
            "ashford",
            "city_b",
            "millport",
            "st_jude",
            "timberline",
            "cedar_crest",
            "caldera",
            "new_york"
        };

        private static readonly HashSet<string> ValidArchetypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "Coat",
            "Jacket",
            "Suit",
            "Hoodie",
            "Vest"
        };

        [SetUp]
        public void SetUp()
        {
            FriendRivalryRules.RuntimeStandings.Reset();
            TurfWarRules.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            FriendRivalryRules.RuntimeStandings.Reset();
            TurfWarRules.Reset();
        }

        [Test]
        public void StoryCharacterRegistry_HasAll20UniqueCharacters_AndCoversCities()
        {
            IReadOnlyList<StoryNpcProfile> all = StoryCharacterRegistry.All;
            Assert.IsNotNull(all, "StoryCharacterRegistry.All must not be null");
            Assert.AreEqual(20, all.Count, "Registry must contain all 20 story characters");

            HashSet<string> seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> coveredCities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < all.Count; i++)
            {
                StoryNpcProfile npc = all[i];
                Assert.IsNotNull(npc, "Character at index " + i + " must not be null");
                Assert.IsFalse(string.IsNullOrWhiteSpace(npc.id), "Character id must be non-empty at index " + i);
                Assert.IsTrue(seenIds.Add(npc.id), "Duplicate character id: " + npc.id);

                Assert.IsFalse(string.IsNullOrWhiteSpace(npc.displayName), "displayName missing for " + npc.id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(npc.homeCityId), "homeCityId missing for " + npc.id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(npc.roleTitle), "roleTitle missing for " + npc.id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(npc.factionColorHex), "factionColorHex missing for " + npc.id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(npc.accentColorHex), "accentColorHex missing for " + npc.id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(npc.archetype), "archetype missing for " + npc.id);
                Assert.IsTrue(ValidArchetypes.Contains(npc.archetype), "Unexpected archetype '" + npc.archetype + "' for " + npc.id);

                Assert.GreaterOrEqual(npc.districtIndex, 1, "districtIndex out of range for " + npc.id);
                Assert.LessOrEqual(npc.districtIndex, TurfWarRules.DistrictCount, "districtIndex out of range for " + npc.id);

                Assert.IsFalse(string.IsNullOrWhiteSpace(npc.greetingLine), "greetingLine missing for " + npc.id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(npc.allyLine), "allyLine missing for " + npc.id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(npc.rivalLine), "rivalLine missing for " + npc.id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(npc.warTauntLine), "warTauntLine missing for " + npc.id);

                // Find() must locate every character case-insensitively.
                StoryNpcProfile foundExact = StoryCharacterRegistry.Find(npc.id);
                StoryNpcProfile foundUpper = StoryCharacterRegistry.Find(npc.id.ToUpperInvariant());
                Assert.AreSame(npc, foundExact, "Find(id) must return matching profile for " + npc.id);
                Assert.AreSame(npc, foundUpper, "Find(ID) must be case-insensitive for " + npc.id);

                coveredCities.Add(npc.homeCityId);
            }

            Assert.IsNull(StoryCharacterRegistry.Find(null), "Find(null) must return null");
            Assert.IsNull(StoryCharacterRegistry.Find(""), "Find(empty) must return null");
            Assert.IsNull(StoryCharacterRegistry.Find("nonexistent_npc_id"), "Find(unknown) must return null");

            // Every corridor city must be covered by home characters and return >= 2 distinct characters via ForCity.
            for (int c = 0; c < CorridorCities.Length; c++)
            {
                string cityId = CorridorCities[c];
                Assert.IsTrue(coveredCities.Contains(cityId), "No story character has homeCityId '" + cityId + "'");

                IReadOnlyList<StoryNpcProfile> cityRoster = StoryCharacterRegistry.ForCity(cityId);
                Assert.IsNotNull(cityRoster, "ForCity returned null for " + cityId);
                Assert.GreaterOrEqual(cityRoster.Count, 2, "ForCity must return at least 2 characters for " + cityId);

                HashSet<string> cityIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int j = 0; j < cityRoster.Count; j++)
                {
                    Assert.IsNotNull(cityRoster[j], "ForCity entry null for " + cityId);
                    Assert.IsTrue(cityIds.Add(cityRoster[j].id), "Duplicate character in ForCity('" + cityId + "')");
                    Assert.AreEqual(cityId, cityRoster[j].homeCityId, "Corridor city roster should return home characters for " + cityId);
                }
            }

            // Unknown / procedural city ids must deterministically return 3 distinct characters.
            IReadOnlyList<StoryNpcProfile> customA = StoryCharacterRegistry.ForCity("custom_frontier_town");
            IReadOnlyList<StoryNpcProfile> customB = StoryCharacterRegistry.ForCity("custom_frontier_town");
            Assert.AreEqual(3, customA.Count, "Unknown city should fall back to 3 distinct story characters");
            Assert.AreEqual(customA.Count, customB.Count, "Fallback ForCity must be deterministic");
            HashSet<string> customIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int k = 0; k < customA.Count; k++)
            {
                Assert.IsTrue(customIds.Add(customA[k].id), "Fallback ForCity must not return duplicates");
                Assert.AreEqual(customA[k].id, customB[k].id, "Fallback ForCity order must be deterministic");
            }
        }

        [Test]
        public void FriendRivalryRules_AllianceSplit_Betrayal_AndTrustTransitions()
        {
            // 1. ComputeCoopSplit: zero/negative revenue, conservation of revenue, and trust scaling (45/55 -> 75/25).
            var zeroSplit = FriendRivalryRules.ComputeCoopSplit(0, 50);
            Assert.AreEqual(0, zeroSplit.playerShare);
            Assert.AreEqual(0, zeroSplit.friendShare);

            var negSplit = FriendRivalryRules.ComputeCoopSplit(-250, 80);
            Assert.AreEqual(0, negSplit.playerShare);
            Assert.AreEqual(0, negSplit.friendShare);

            var lowTrustSplit = FriendRivalryRules.ComputeCoopSplit(1000, 0);
            var midTrustSplit = FriendRivalryRules.ComputeCoopSplit(1000, 50);
            var highTrustSplit = FriendRivalryRules.ComputeCoopSplit(1000, 100);

            Assert.AreEqual(450, lowTrustSplit.playerShare, "Trust 0 should yield 45% player share");
            Assert.AreEqual(550, lowTrustSplit.friendShare, "Trust 0 should yield 55% friend share");
            Assert.AreEqual(600, midTrustSplit.playerShare, "Trust 50 should yield 60% player share");
            Assert.AreEqual(400, midTrustSplit.friendShare, "Trust 50 should yield 40% friend share");
            Assert.AreEqual(750, highTrustSplit.playerShare, "Trust 100 should yield 75% player share");
            Assert.AreEqual(250, highTrustSplit.friendShare, "Trust 100 should yield 25% friend share");

            int prevPlayerShare = -1;
            for (int t = 0; t <= 100; t += 10)
            {
                var split = FriendRivalryRules.ComputeCoopSplit(1337, t);
                Assert.AreEqual(1337, split.playerShare + split.friendShare, "Split must conserve gross revenue at trust " + t);
                Assert.GreaterOrEqual(split.playerShare, prevPlayerShare, "Player share must not decrease as trust increases");
                prevPlayerShare = split.playerShare;
            }

            // 2. BetrayalChance01: bounded [0, 1], safe when high trust + low heat, higher under low trust + high heat.
            float safeChance = FriendRivalryRules.BetrayalChance01(90, 20);
            float midChance = FriendRivalryRules.BetrayalChance01(50, 50);
            float dangerChance = FriendRivalryRules.BetrayalChance01(5, 95);
            float extremeChance = FriendRivalryRules.BetrayalChance01(-50, 200);

            Assert.AreEqual(0f, safeChance, 0.0001f, "High trust (>=85) under low heat (<=25) should have 0 betrayal risk");
            Assert.IsTrue(midChance > safeChance, "Moderate trust/heat should raise betrayal chance above 0");
            Assert.IsTrue(dangerChance > midChance, "Low trust + high heat should carry greater betrayal risk than moderate");
            Assert.IsTrue(dangerChance <= 1f && dangerChance >= 0f, "BetrayalChance01 must stay in [0, 1]");
            Assert.IsTrue(extremeChance <= 1f && extremeChance >= 0f, "Out-of-range inputs must clamp BetrayalChance01 to [0, 1]");

            // 3. EvaluateAllianceOffer: peace gate at war, acceptance on strong offer, rejection on weak offer.
            var warNoCash = FriendRivalryRules.EvaluateAllianceOffer(5, 80, 500);
            Assert.IsFalse(warNoCash.accepted, "AtWar contact should reject alliance offer below $1,000 tribute");
            Assert.IsFalse(string.IsNullOrWhiteSpace(warNoCash.reason), "Rejection reason must be non-empty");

            var weakOffer = FriendRivalryRules.EvaluateAllianceOffer(30, 10, 0);
            Assert.IsFalse(weakOffer.accepted, "Low trust + low respect + $0 offer should be rejected");
            Assert.Less(weakOffer.trustDelta, 0, "Cold rejection with $0 offer should reduce trust");
            Assert.IsFalse(string.IsNullOrWhiteSpace(weakOffer.reason), "Weak offer reason must be non-empty");

            var strongOffer = FriendRivalryRules.EvaluateAllianceOffer(55, 50, 600);
            Assert.IsTrue(strongOffer.accepted, "Solid trust + respect + cash offer should be accepted");
            Assert.GreaterOrEqual(strongOffer.trustDelta, 10, "Accepted alliance should grant meaningful trust gain");
            Assert.IsFalse(string.IsNullOrWhiteSpace(strongOffer.reason), "Accepted reason must be non-empty");

            var peaceDeal = FriendRivalryRules.EvaluateAllianceOffer(20, 70, 1500);
            Assert.IsTrue(peaceDeal.accepted, "Rival with high respect and large cash sweetener should accept alliance");
            Assert.Greater(peaceDeal.trustDelta, 0, "Accepted peace deal should yield positive trust delta");

            // 4. ShiftTrust transitions: Neutral -> Allied -> Rival -> AtWar, plus clamping and RuntimeStandings.
            FriendStanding standing = FriendRivalryRules.RuntimeStandings.GetOrCreate("mac_tulley", "Mac Tulley", "ashford", 50);
            Assert.IsNotNull(standing);
            Assert.AreEqual(50, standing.trust);
            Assert.AreEqual(SocialStance.Neutral, standing.stance, "Initial trust 50 must start Neutral");

            // Neutral -> Allied (>= 65)
            SocialStance afterAlly = FriendRivalryRules.ShiftTrust(standing, 20);
            Assert.AreEqual(70, standing.trust);
            Assert.AreEqual(SocialStance.Allied, afterAlly);
            Assert.AreEqual(SocialStance.Allied, standing.stance);

            // Clamp at 100
            FriendRivalryRules.ShiftTrust(standing, 100);
            Assert.AreEqual(100, standing.trust, "Trust must clamp at MaxTrust (100)");
            Assert.AreEqual(SocialStance.Allied, standing.stance);

            // Allied -> Neutral (26..64)
            SocialStance backToNeutral = FriendRivalryRules.ShiftTrust(standing, -55);
            Assert.AreEqual(45, standing.trust);
            Assert.AreEqual(SocialStance.Neutral, backToNeutral);

            // Neutral -> Rival (11..25)
            SocialStance toRival = FriendRivalryRules.ShiftTrust(standing, -25);
            Assert.AreEqual(20, standing.trust);
            Assert.AreEqual(SocialStance.Rival, toRival);
            Assert.AreEqual(SocialStance.Rival, standing.stance);

            // Rival -> AtWar (<= 10)
            SocialStance toWar = FriendRivalryRules.ShiftTrust(standing, -15);
            Assert.AreEqual(5, standing.trust);
            Assert.AreEqual(SocialStance.AtWar, toWar);
            Assert.AreEqual(SocialStance.AtWar, standing.stance);

            // Clamp at 0
            FriendRivalryRules.ShiftTrust(standing, -50);
            Assert.AreEqual(0, standing.trust, "Trust must clamp at MinTrust (0)");
            Assert.AreEqual(SocialStance.AtWar, standing.stance);

            // RuntimeStandings deal/clash counters & lookup
            FriendRivalryRules.RuntimeStandings.RecordCoopDeal("mac_tulley", 15);
            FriendRivalryRules.RuntimeStandings.RecordTurfClash("mac_tulley", -5);
            FriendStanding fetched = FriendRivalryRules.RuntimeStandings.Find("mac_tulley");
            Assert.AreSame(standing, fetched);
            Assert.AreEqual(1, fetched.dealsTogether);
            Assert.AreEqual(1, fetched.turfClashes);
            Assert.AreEqual(10, fetched.trust);
            Assert.AreEqual(SocialStance.AtWar, fetched.stance);
        }

        [Test]
        public void TurfWarRules_StakesEscalation_VictoryAndDefeat_AreDeterministic()
        {
            // 1. TierForTension boundaries and clamping.
            Assert.AreEqual(TurfWarTier.Cold, TurfWarRules.TierForTension(-10));
            Assert.AreEqual(TurfWarTier.Cold, TurfWarRules.TierForTension(0));
            Assert.AreEqual(TurfWarTier.Cold, TurfWarRules.TierForTension(29));
            Assert.AreEqual(TurfWarTier.Skirmish, TurfWarRules.TierForTension(30));
            Assert.AreEqual(TurfWarTier.Skirmish, TurfWarRules.TierForTension(59));
            Assert.AreEqual(TurfWarTier.BlockWar, TurfWarRules.TierForTension(60));
            Assert.AreEqual(TurfWarTier.BlockWar, TurfWarRules.TierForTension(84));
            Assert.AreEqual(TurfWarTier.SyndicateWar, TurfWarRules.TierForTension(85));
            Assert.AreEqual(TurfWarTier.SyndicateWar, TurfWarRules.TierForTension(100));
            Assert.AreEqual(TurfWarTier.SyndicateWar, TurfWarRules.TierForTension(150));

            // 2. ComputeStakes determinism, bounds ($350..$2500, 3..8 enemies, +8..+30 respect), and monotonic escalation.
            TurfWarTier[] tiers =
            {
                TurfWarTier.Cold,
                TurfWarTier.Skirmish,
                TurfWarTier.BlockWar,
                TurfWarTier.SyndicateWar
            };

            for (int d = 1; d <= TurfWarRules.DistrictCount; d++)
            {
                int prevWager = 0;
                int prevEnemies = 0;
                int prevRespect = 0;

                for (int t = 0; t < tiers.Length; t++)
                {
                    var stakesA = TurfWarRules.ComputeStakes(d, tiers[t]);
                    var stakesB = TurfWarRules.ComputeStakes(d, tiers[t]);

                    Assert.AreEqual(stakesA.wagerCash, stakesB.wagerCash, "ComputeStakes wager must be deterministic");
                    Assert.AreEqual(stakesA.enemyCount, stakesB.enemyCount, "ComputeStakes enemyCount must be deterministic");
                    Assert.AreEqual(stakesA.respectReward, stakesB.respectReward, "ComputeStakes respectReward must be deterministic");

                    Assert.GreaterOrEqual(stakesA.wagerCash, 350, "Wager below minimum");
                    Assert.LessOrEqual(stakesA.wagerCash, 2500, "Wager above maximum");
                    Assert.GreaterOrEqual(stakesA.enemyCount, 3, "Enemy count below minimum");
                    Assert.LessOrEqual(stakesA.enemyCount, 8, "Enemy count above maximum");
                    Assert.GreaterOrEqual(stakesA.respectReward, 8, "Respect reward below minimum");
                    Assert.LessOrEqual(stakesA.respectReward, 30, "Respect reward above maximum");

                    Assert.Greater(stakesA.wagerCash, prevWager, "Wager should escalate with tier");
                    Assert.GreaterOrEqual(stakesA.enemyCount, prevEnemies, "Enemies should not drop as tier rises");
                    Assert.Greater(stakesA.respectReward, prevRespect, "Respect reward should escalate with tier");

                    prevWager = stakesA.wagerCash;
                    prevEnemies = stakesA.enemyCount;
                    prevRespect = stakesA.respectReward;
                }
            }

            // Higher districts also escalate stakes at the same tier.
            var d1Block = TurfWarRules.ComputeStakes(1, TurfWarTier.BlockWar);
            var d5Block = TurfWarRules.ComputeStakes(5, TurfWarTier.BlockWar);
            Assert.Greater(d5Block.wagerCash, d1Block.wagerCash, "District 5 wager should exceed District 1");
            Assert.Greater(d5Block.enemyCount, d1Block.enemyCount, "District 5 enemy count should exceed District 1");
            Assert.Greater(d5Block.respectReward, d1Block.respectReward, "District 5 respect reward should exceed District 1");

            // 3. District seeding & StartWar -> RecordEnemyDefeated -> ResolveVictory.
            List<TurfDistrictStatus> districts = TurfWarRules.GetOrSeedDistricts("ashford");
            Assert.AreEqual(5, districts.Count, "City must seed 5 districts");
            Assert.AreEqual(1, TurfWarRules.CountPlayerDistricts("ashford"), "Player starts owning District 1 only");
            Assert.IsNull(TurfWarRules.ActiveWar, "No active war before StartWar");

            TurfDistrictStatus war = TurfWarRules.StartWar("ashford", 3, "ines_montoya", "Ines Montoya");
            Assert.IsNotNull(war);
            Assert.AreSame(war, TurfWarRules.ActiveWar, "StartWar must set ActiveWar");
            Assert.IsTrue(war.warActive, "District warActive must be true");
            Assert.AreEqual("ines_montoya", war.challengerId);
            Assert.GreaterOrEqual(war.wagerCash, 350);
            Assert.GreaterOrEqual(war.totalEnemies, 3);
            Assert.LessOrEqual(war.totalEnemies, 8);
            Assert.AreEqual(war.totalEnemies, war.enemiesRemaining);

            int wagerBeforeVictory = war.wagerCash;
            for (int e = 0; e < war.totalEnemies - 1; e++)
            {
                bool clearedEarly = TurfWarRules.RecordEnemyDefeated(war);
                Assert.IsFalse(clearedEarly, "War must not report cleared while enemies remain");
            }
            bool clearedFinal = TurfWarRules.RecordEnemyDefeated(war);
            Assert.IsTrue(clearedFinal, "War must report cleared when last enemy falls");
            Assert.AreEqual(0, war.enemiesRemaining);

            var victoryA = TurfWarRules.ResolveVictory(war, 40);
            Assert.AreEqual(TurfWarRules.PlayerOwnerId, war.ownerId, "ResolveVictory must flip ownerId to 'player'");
            Assert.AreEqual(100, war.controlPct, "ResolveVictory must set controlPct to 100");
            Assert.AreEqual(15, war.tension, "ResolveVictory must calm tension to 15");
            Assert.IsFalse(war.warActive, "ResolveVictory must clear warActive");
            Assert.IsNull(TurfWarRules.ActiveWar, "ResolveVictory must clear ActiveWar");
            Assert.GreaterOrEqual(victoryA.cashReward, wagerBeforeVictory * 2, "Victory cash reward must pay at least 2x wager");
            Assert.GreaterOrEqual(victoryA.respectReward, 8, "Victory must award positive respect");
            Assert.Greater(victoryA.xpReward, 0, "Victory must award positive XP");
            Assert.AreEqual(2, TurfWarRules.CountPlayerDistricts("ashford"), "Player should now own 2 districts");

            // Determinism check: re-running the exact same scenario yields identical victory rewards.
            TurfWarRules.Reset();
            TurfDistrictStatus warReplay = TurfWarRules.StartWar("ashford", 3, "ines_montoya", "Ines Montoya");
            var victoryB = TurfWarRules.ResolveVictory(warReplay, 40);
            Assert.AreEqual(victoryA.cashReward, victoryB.cashReward, "Victory cashReward must be deterministic");
            Assert.AreEqual(victoryA.respectReward, victoryB.respectReward, "Victory respectReward must be deterministic");
            Assert.AreEqual(victoryA.xpReward, victoryB.xpReward, "Victory xpReward must be deterministic");

            // 4. StartWar -> ResolveDefeat: rival takes/keeps district, returns cashLost & heatAdded, clears ActiveWar.
            TurfDistrictStatus defenseWar = TurfWarRules.StartWar("ashford", 1, "bridie_okane", "Bridie O'Kane");
            Assert.IsNotNull(defenseWar);
            Assert.AreSame(defenseWar, TurfWarRules.ActiveWar);
            Assert.GreaterOrEqual(defenseWar.tension, 30, "StartWar must raise cold district tension to skirmish level");
            int tensionBeforeDefeat = defenseWar.tension;
            int wagerBeforeDefeat = defenseWar.wagerCash;

            var defeatA = TurfWarRules.ResolveDefeat(defenseWar, "bridie_okane", "Bridie O'Kane");
            Assert.AreEqual("bridie_okane", defenseWar.ownerId, "ResolveDefeat must assign district to rival");
            Assert.AreEqual("Bridie O'Kane", defenseWar.ownerName, "ResolveDefeat must set rival ownerName");
            Assert.AreEqual(35, defenseWar.controlPct, "ResolveDefeat must set controlPct to 35");
            Assert.Greater(defenseWar.tension, tensionBeforeDefeat, "ResolveDefeat must increase tension");
            Assert.IsFalse(defenseWar.warActive, "ResolveDefeat must clear warActive");
            Assert.IsNull(TurfWarRules.ActiveWar, "ResolveDefeat must clear ActiveWar");
            Assert.AreEqual(wagerBeforeDefeat, defeatA.cashLost, "ResolveDefeat must report lost wager cash");
            Assert.Greater(defeatA.heatAdded, 0, "ResolveDefeat must add heat");

            // Determinism check for ResolveDefeat.
            TurfWarRules.Reset();
            TurfDistrictStatus defenseReplay = TurfWarRules.StartWar("ashford", 1, "bridie_okane", "Bridie O'Kane");
            var defeatB = TurfWarRules.ResolveDefeat(defenseReplay, "bridie_okane", "Bridie O'Kane");
            Assert.AreEqual(defeatA.cashLost, defeatB.cashLost, "Defeat cashLost must be deterministic");
            Assert.AreEqual(defeatA.heatAdded, defeatB.heatAdded, "Defeat heatAdded must be deterministic");
        }
    }
}
