using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    [TestFixture]
    public class ContractsTests
    {
        private static void AssertExactFields(Type type, params string[] expected)
        {
            List<string> actual = new List<string>();
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++) actual.Add(fields[i].Name);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.IsTrue(actual.Contains(expected[i]), type.Name + " is missing field '" + expected[i] + "'");
            }
            Assert.AreEqual(expected.Length, actual.Count, type.Name + " field count mismatch; actual: " + string.Join(", ", actual.ToArray()));
        }

        private static FieldInfo Field(Type type, string name)
        {
            FieldInfo f = type.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            Assert.IsNotNull(f, type.Name + "." + name + " not found");
            return f;
        }

        private static void AssertSerializable(Type type)
        {
            Assert.IsNotNull(type.GetCustomAttribute<SerializableAttribute>(), type.Name + " must be [Serializable]");
        }

        [Test]
        public void BalanceConfig_HasPlanSection05Defaults()
        {
            BalanceConfig c = new BalanceConfig();

            // Clock (section 03)
            Assert.AreEqual(1, c.ticksPerHour);
            Assert.AreEqual(24, c.hoursPerDay);
            Assert.AreEqual(10, c.secondsPerTickReal);
            Assert.AreEqual(7, c.dayStartHour);
            Assert.AreEqual(19, c.nightStartHour);
            Assert.AreEqual(7, c.sleepWakeHour);
            Assert.AreEqual(2, c.travelTicks);
            Assert.AreEqual(72, c.offlineCatchUpCapTicks);
            Assert.AreEqual(7, c.weekLengthDays);
            Assert.AreEqual(7, c.tributeDueDay);
            Assert.AreEqual(22, c.tributeDueHour);
            Assert.AreEqual(1, c.startDay);
            Assert.AreEqual(7, c.startHour);
            Assert.AreEqual("", c.startingCityId); // no city id literal in Core; "" -> first catalog city
            Assert.AreEqual(60, c.captureControlPercent);
            Assert.AreEqual(50, c.maxEventLogEntries);
            Assert.AreEqual(64, c.maxTicksPerFrameGuard);

            // Economy
            Assert.AreEqual(50, c.startingCleanCash);
            Assert.AreEqual(0, c.startingDirtyCash);
            Assert.AreEqual(500, c.dirtyCap);
            Assert.AreEqual(4, c.maxIngredientsPerBottle); // L6: 4 so the Legend line can take four mix-ins (per-product caps still apply)
            Assert.AreEqual(0.8f, c.shakeQualityLow);
            Assert.AreEqual(1.0f, c.shakeQualityStandard);
            Assert.AreEqual(1.2f, c.shakeQualityHigh);
            Assert.AreEqual(1.0f, c.dayPhaseMultiplier);
            Assert.AreEqual(1.5f, c.nightPhaseMultiplier);
            Assert.AreEqual(20, c.customerBudgetMin);
            Assert.AreEqual(90, c.customerBudgetMax);
            Assert.AreEqual(1.3f, c.nightCustomerBudgetMultiplier);
            Assert.AreEqual(3, c.stockpileCapDays);
            Assert.AreEqual(12, c.playerBottleCap); // 3-day stockpile: stockpileCapDays 3 x Darlene's 4 bottles/day
            Assert.AreEqual(20, c.ingredientCapPerKind); // per-kind ingredient inventory cap

            // Tribute
            Assert.AreEqual(1000, c.baseTribute);
            Assert.AreEqual(0.5f, c.tributeCityScaling);
            Assert.AreEqual(25, c.strikeHeat);
            Assert.AreEqual(2, c.strikesBeforeLoss);

            // Respect & Heat
            Assert.AreEqual(10, c.startRespect);
            Assert.AreEqual(0, c.startHeat);
            Assert.AreEqual(0, c.respectMin);
            Assert.AreEqual(100, c.respectMax);
            Assert.AreEqual(0, c.heatMin);
            Assert.AreEqual(100, c.heatMax);
            Assert.AreEqual(3, c.heatDecayPerDay);
            Assert.AreEqual(15, c.heatOnIntimidate);
            Assert.AreEqual(15, c.heatOnIntimidateMin);
            Assert.AreEqual(20, c.heatOnIntimidateMax);
            Assert.IsFalse(c.randomizeIntimidateHeat);

            // Law
            Assert.AreEqual(40, c.copsHeatThreshold);
            Assert.AreEqual(2, c.nightCopsAtThreshold);
            Assert.AreEqual(80, c.copStopHeatThreshold);
            Assert.AreEqual(0.25f, c.copStopFineDirtyFraction);
            Assert.AreEqual(20, c.copStopHeatRelief);

            // Dialogue offer defaults (slice) — the authored JSON is the shop of record; these are
            // the design-intent values DialogueOfferRules / the harness drift test compare against.
            Assert.AreEqual(30, c.darleneCharmThreshold);
            Assert.AreEqual(100, c.darleneCutInCost);
            Assert.AreEqual(40, c.randyCharmThreshold);
            Assert.AreEqual(300, c.randyCutInCost);
            Assert.AreEqual(100, c.randyIntimidateDiscount);
            Assert.AreEqual(200, c.randyCutInCost - c.randyIntimidateDiscount);

            // One home per number: values that belong to content data are NOT duplicated here.
            // Product prices live in ProductData; The Rusty Spur lives in BusinessData; dialogue
            // outcomes live in the authored JSON files.
            Assert.IsNull(typeof(BalanceConfig).GetField("baseBourbonCost"));
            Assert.IsNull(typeof(BalanceConfig).GetField("baseBourbonBaseValue"));
            Assert.IsNull(typeof(BalanceConfig).GetField("spurAskPrice"));
            Assert.IsNull(typeof(BalanceConfig).GetField("spurLaunderPerDay"));
            Assert.IsNull(typeof(BalanceConfig).GetField("spurRespectReqCharm"));
            Assert.IsNull(typeof(BalanceConfig).GetField("spurIntimidateDiscount"));
            Assert.IsNull(typeof(BalanceConfig).GetField("darleneBottlesPerDay"));
            Assert.IsNull(typeof(BalanceConfig).GetField("darleneQuality"));

            // XP
            Assert.AreEqual(5, c.xpFirstSaleNewRecipe);
            Assert.AreEqual(1, c.xpPerSale);
            Assert.AreEqual(20, c.xpBusinessTakeover);
            Assert.AreEqual(100, c.xpFirstCityCapture);
            Assert.AreEqual(50, c.xpTributeHit);
            // L5-L7 contracts: labs, audit heat, lieutenants, legend batches, market, convoys, pillars, districts, crises.
            Assert.AreEqual(3, c.labMaxLevel);
            Assert.AreEqual(3, c.labUpgradeCosts.Count);
            Assert.AreEqual(150, c.labUpgradeCosts[0]);
            Assert.AreEqual(350, c.labUpgradeCosts[1]);
            Assert.AreEqual(700, c.labUpgradeCosts[2]);
            Assert.AreEqual(0.05f, c.labQualityBonusPerLevel, 1e-6f);
            Assert.AreEqual(0.15f, c.labQualityBonusCap, 1e-6f);
            Assert.AreEqual(100, c.auditHeatMax);
            Assert.AreEqual(50, c.auditNoticeThreshold);
            Assert.AreEqual(75, c.auditWarningThreshold);
            Assert.AreEqual(100, c.auditAuditThreshold);
            Assert.AreEqual(0.20f, c.auditForensicSeizeFraction, 1e-6f);
            Assert.AreEqual(50, c.undercoverChancePerMille);
            Assert.AreEqual(150, c.wiretapCost);
            Assert.AreEqual(72, c.wiretapDurationTicks);
            Assert.AreEqual(1, c.lieutenantRosterSeed);
            Assert.AreEqual(40, c.lieutenantWageBookkeeper);
            Assert.AreEqual(45, c.lieutenantWageEnforcer);
            Assert.AreEqual(35, c.lieutenantWageConnector);
            Assert.AreEqual(50, c.lieutenantWageChemist);
            Assert.AreEqual(30, c.lieutenantWageDriver);
            Assert.AreEqual(35, c.lieutenantWageMuscle);
            Assert.AreEqual(1.25f, c.legendThreshold, 1e-6f);
            Assert.AreEqual(1.25f, c.legendValueMultiplier, 1e-6f);
            Assert.AreEqual(1.5f, c.maxLegendQuality, 1e-6f);
            Assert.AreEqual(0.08f, c.marketMaxStep, 1e-6f);
            Assert.AreEqual(0.75f, c.marketMinModifier, 1e-6f);
            Assert.AreEqual(1.30f, c.marketMaxModifier, 1e-6f);
            Assert.AreEqual(100, c.pillarBribeCost);
            Assert.AreEqual(25, c.pillarBribeFavorGain);
            Assert.AreEqual(50, c.pillarFavorThreshold);
            Assert.AreEqual(5, c.crisisIntervalDays);
            Assert.AreEqual(7, (int)Underlord.Core.Minigames.MoneyScheme.Contraband);

            // L3/L4: the slice's five thresholds (0/100/300/600/1000) plus 6/7/8 for the 8-city ladder.
            Assert.AreEqual(8, c.levelXpThresholds.Count);
            Assert.AreEqual(0, c.levelXpThresholds[0]);
            Assert.AreEqual(100, c.levelXpThresholds[1]);
            Assert.AreEqual(300, c.levelXpThresholds[2]);
            Assert.AreEqual(600, c.levelXpThresholds[3]);
            Assert.AreEqual(1000, c.levelXpThresholds[4]);
            Assert.AreEqual(1600, c.levelXpThresholds[5]);
            Assert.AreEqual(2200, c.levelXpThresholds[6]);
            Assert.AreEqual(2700, c.levelXpThresholds[7]);

            // Law v1 + rival rules v1 (L4)
            Assert.AreEqual(60, c.wantedTwoStarHeat);
            Assert.AreEqual(8, c.jailTicks);
            Assert.AreEqual(10, c.jailHeatRelief);
            Assert.AreEqual(3, c.rivalRaidIntervalDays);
            Assert.AreEqual(2, c.rivalRaidMinThreat);
            Assert.AreEqual(5, c.rivalRaidIntegrityLoss);
            Assert.AreEqual(25, c.rivalRaidCashCap);
            Assert.AreEqual(0.10f, c.rivalRaidCashFraction, 1e-6f);

            // Crew: loyalty & daily wages v1 (L2)
            Assert.AreEqual(60, c.crewStartLoyalty);
            Assert.AreEqual(0, c.crewLoyaltyMin);
            Assert.AreEqual(100, c.crewLoyaltyMax);
            Assert.AreEqual(1, c.crewPaidLoyaltyGain);
            Assert.AreEqual(8, c.crewUnpaidLoyaltyPenalty);
            Assert.AreEqual(30, c.crewLowLoyaltyThreshold);
            Assert.AreEqual(50, c.crewLowLoyaltyOutputPercent);
            Assert.AreEqual(0, c.crewQuitLoyalty);
            Assert.AreEqual(0, c.crewDefaultWagePerDay);
            Assert.AreEqual(0, CrewRules.ValidateConfig(c).Count, "default crew config must validate");
            BalanceConfig retunedCrew = c.Clone();
            Assert.AreEqual(c.crewStartLoyalty, retunedCrew.crewStartLoyalty);
            Assert.AreEqual(c.crewUnpaidLoyaltyPenalty, retunedCrew.crewUnpaidLoyaltyPenalty);
            Assert.AreEqual(c.crewLowLoyaltyThreshold, retunedCrew.crewLowLoyaltyThreshold);
            Assert.AreEqual(c.crewLowLoyaltyOutputPercent, retunedCrew.crewLowLoyaltyOutputPercent);
            Assert.AreEqual(c.crewQuitLoyalty, retunedCrew.crewQuitLoyalty);
            Assert.AreEqual(c.crewDefaultWagePerDay, retunedCrew.crewDefaultWagePerDay);
            Assert.AreEqual(c.crewPaidLoyaltyGain, retunedCrew.crewPaidLoyaltyGain);
            Assert.AreEqual(c.crewLoyaltyMin, retunedCrew.crewLoyaltyMin);
            Assert.AreEqual(c.crewLoyaltyMax, retunedCrew.crewLoyaltyMax);

            // Clone is deep for the list.
            BalanceConfig clone = c.Clone();
            Assert.AreEqual(c.levelXpThresholds.Count, clone.levelXpThresholds.Count);
            Assert.AreEqual(c.jailTicks, clone.jailTicks);
            Assert.AreEqual(c.wantedTwoStarHeat, clone.wantedTwoStarHeat);
            Assert.AreEqual(c.jailHeatRelief, clone.jailHeatRelief);
            Assert.AreEqual(c.rivalRaidIntervalDays, clone.rivalRaidIntervalDays);
            Assert.AreEqual(c.rivalRaidMinThreat, clone.rivalRaidMinThreat);
            Assert.AreEqual(c.rivalRaidIntegrityLoss, clone.rivalRaidIntegrityLoss);
            Assert.AreEqual(c.rivalRaidCashCap, clone.rivalRaidCashCap);
            Assert.AreEqual(c.rivalRaidCashFraction, clone.rivalRaidCashFraction, 1e-6f);
            BalanceConfig cloneL57 = c.Clone();
            Assert.AreEqual(c.labMaxLevel, cloneL57.labMaxLevel);
            Assert.AreEqual(0.08f, cloneL57.marketMaxStep, 1e-6f);
            Assert.AreEqual(c.crisisIntervalDays, cloneL57.crisisIntervalDays);
            Assert.AreEqual(c.wiretapCost, cloneL57.wiretapCost);
            cloneL57.labUpgradeCosts.Add(9999);
            Assert.AreEqual(3, c.labUpgradeCosts.Count, "Clone is deep for labUpgradeCosts");
            clone.levelXpThresholds.Add(9999);
            Assert.AreEqual(8, c.levelXpThresholds.Count);
        }

        [Test]
        public void StateTypes_HavePlanFieldNames()
        {
            AssertExactFields(typeof(WorldState), "schemaVersion", "tickIndex", "lastSimUtc", "player", "cities", "vehicles", "contacts", "log");
            AssertExactFields(typeof(CityState), "cityId", "ownerFactionId", "underlinkId", "heat", "unrest", "rivalAggressionBonus", "businesses", "crate", "auditHeat", "marketDemand", "districtTurf", "pillars", "undercoverUntilTick", "wiretapUntilTick", "preferences", "launderUsedToday", "launderUsedTick");
            AssertExactFields(typeof(BusinessState), "siteId", "kind", "owner", "integrity", "stockpile", "labLevel", "waste", "care", "productionSlots", "placedFurniture");
            AssertExactFields(typeof(WorldEvent), "tick", "cityId", "type", "actorId", "targetId", "summary");
            AssertExactFields(typeof(PlayerProgress), "level", "xp", "respect", "cleanCash", "dirtyCash", "homeCityId", "currentCityId", "underlings", "strikes", "tributesPaid", "discoveredRecipeIds", "capturedCityIds", "bottles", "ingredients", "runOutcome", "runOutcomeReason", "storyStepIndex", "totalLaundered", "jailUntilTick", "lieutenants", "convoys", "quests", "pendingCrisisId", "unitsSold", "totalDirtyEarned", "nemeses", "sitDown", "shells", "caseFile", "pendingStoryletId", "storyletHistory", "crisesResolved", "finaleComplete", "characterId", "unlockedCityIds", "rivalClaimants", "stashes", "dealOffers", "pendingDeals", "regulars", "staff", "containers", "investigationState", "investigationHeat", "wantedUntilTick", "lastFriskTick", "bankBalance", "bankInterestPaid", "tributeSettledTick", "tributeStallDueTick", "returnTrack", "furnitureItems", "motelFurniture", "barCounterBottles");
            AssertExactFields(typeof(IngredientStock), "ingredientId", "count");
            AssertExactFields(typeof(UnderlingAssignment), "underlingId", "cityId", "loyalty", "wagePerDay", "daysUnpaid");
            AssertExactFields(typeof(BottleStock), "productId", "ingredientIds", "qualityPercent", "count", "packageTier");
            AssertExactFields(typeof(MixedBatch), "productId", "ingredientIds", "quality");

            Assert.AreEqual(typeof(int), Field(typeof(WorldState), "schemaVersion").FieldType);
            Assert.AreEqual(typeof(long), Field(typeof(WorldState), "tickIndex").FieldType);
            Assert.AreEqual(typeof(long), Field(typeof(WorldState), "lastSimUtc").FieldType);
            Assert.AreEqual(typeof(long), Field(typeof(WorldEvent), "tick").FieldType);
            Assert.AreEqual(typeof(List<CityState>), Field(typeof(WorldState), "cities").FieldType);
            Assert.AreEqual(typeof(List<WorldEvent>), Field(typeof(WorldState), "log").FieldType);
            Assert.AreEqual(typeof(List<BusinessState>), Field(typeof(CityState), "businesses").FieldType);
            Assert.AreEqual(typeof(List<UnderlingAssignment>), Field(typeof(PlayerProgress), "underlings").FieldType);
            Assert.AreEqual(typeof(List<BottleStock>), Field(typeof(PlayerProgress), "bottles").FieldType);
            Assert.AreEqual(typeof(List<IngredientStock>), Field(typeof(PlayerProgress), "ingredients").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(IngredientStock), "ingredientId").FieldType);
            Assert.AreEqual(typeof(int), Field(typeof(IngredientStock), "count").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(PlayerProgress), "runOutcome").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(PlayerProgress), "runOutcomeReason").FieldType);
            Assert.AreEqual(typeof(int), Field(typeof(PlayerProgress), "storyStepIndex").FieldType);
            Assert.AreEqual(typeof(long), Field(typeof(PlayerProgress), "totalLaundered").FieldType);
            Assert.AreEqual(typeof(long), Field(typeof(PlayerProgress), "jailUntilTick").FieldType);
            Assert.AreEqual(0L, new PlayerProgress().jailUntilTick);
            Assert.AreEqual(typeof(List<BottleStock>), Field(typeof(CityState), "crate").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(BottleStock), "productId").FieldType);
            Assert.AreEqual(typeof(List<string>), Field(typeof(BottleStock), "ingredientIds").FieldType);
            Assert.AreEqual(typeof(int), Field(typeof(BottleStock), "qualityPercent").FieldType);
            Assert.AreEqual(typeof(int), Field(typeof(BottleStock), "count").FieldType);
            Assert.AreEqual(typeof(float), Field(typeof(MixedBatch), "quality").FieldType);
            Assert.AreEqual(typeof(int), Field(typeof(UnderlingAssignment), "loyalty").FieldType);
            Assert.AreEqual(typeof(int), Field(typeof(UnderlingAssignment), "wagePerDay").FieldType);
            Assert.AreEqual(typeof(int), Field(typeof(UnderlingAssignment), "daysUnpaid").FieldType);
            Assert.AreEqual(60, new UnderlingAssignment().loyalty);
            Assert.AreEqual(0, new UnderlingAssignment().wagePerDay);
            Assert.AreEqual(0, new UnderlingAssignment().daysUnpaid);

            AssertSerializable(typeof(WorldState));
            AssertSerializable(typeof(CityState));
            AssertSerializable(typeof(BusinessState));
            AssertSerializable(typeof(WorldEvent));
            AssertSerializable(typeof(PlayerProgress));
            AssertSerializable(typeof(UnderlingAssignment));
            AssertSerializable(typeof(BottleStock));
            AssertSerializable(typeof(IngredientStock));
            AssertSerializable(typeof(MixedBatch));
            Assert.AreEqual(50, WorldState.DefaultMaxLogEntries);
        }

        [Test]
        public void ContentDataTypes_HavePlanFieldNames()
        {
            AssertExactFields(typeof(IngredientData), "id", "displayName", "cost", "valueAdd", "potency", "effectId", "liquidColor", "reactionPartnerId", "reactionBonusValue");
            AssertExactFields(typeof(EffectData), "id", "displayName", "durationSec", "headScale", "glowEmission", "hopHeight");
            AssertExactFields(typeof(ProductData), "id", "displayName", "baseCost", "baseValue", "maxIngredients", "harvestQuality", "scheme", "legendCapable", "lineId");
            AssertExactFields(typeof(BusinessData), "id", "displayName", "kind", "askPrice", "launderPerDay", "respectReqCharm", "intimidateDiscount", "heatOnIntimidate", "scheme", "perkId", "perkValue", "hasLab", "lineId");
            AssertExactFields(typeof(CityData), "id", "displayName", "sceneName", "unlockLevel", "neighbors", "startingFactionId", "businessSites", "mapPosition", "threat", "districts", "traitId", "traitName", "traitLine", "salePricePct", "tributePct", "heatGainPct", "xpPct", "launderPct");
            AssertExactFields(typeof(FactionData), "id", "displayName", "color", "startingCityId", "rivalUnderlinkId", "aggressionBias");
            AssertExactFields(typeof(UnderlinkData), "id", "displayName", "factionId", "aggression", "greed", "competence", "dialogueTreeId", "bottlesPerDay", "bottleQuality", "productionProductId", "wagePerDay", "traitId", "productionSiteKind");
            AssertExactFields(typeof(PlayableCharacterData), "id", "displayName", "shortName", "roleTag", "age", "pronoun", "familyId", "familyDisplay", "mainScheme", "homeProductId", "startCityId", "tier", "standingBand", "standingLine", "skill", "boonId", "boonName", "boonText", "bondName", "bondCityId", "bondId", "bondIsPlayable", "bondDisplayName", "bondModelKey", "bondGlance", "secret", "bio", "voiceLine", "modelKey");
            AssertExactFields(typeof(BondCharacterData), "id", "displayName", "cityId", "glance", "modelKey", "ownedBy");
            AssertExactFields(typeof(RivalClaimant), "characterId", "cityId");
            AssertExactFields(typeof(StashState), "id", "kind", "cityId", "productId", "count", "capacity", "containerId");
            AssertExactFields(typeof(VehicleState), "id", "kind", "displayName", "cityId", "parkedSpotId", "trunkStashId", "fuel", "speed", "plate", "trips");
            AssertExactFields(typeof(ReturnTrackState), "characterId", "familyId", "fragments", "proofs", "witnessedHeads", "forcedHeads", "leverageTokens", "leverageMinted");
            AssertExactFields(typeof(ContactState), "contactId", "npcId", "name", "kind", "familyTag", "cityId", "status", "debt", "favor", "bondMemory", "lastTick");
            AssertExactFields(typeof(ItemStack), "itemId", "productId", "ingredientIds", "effectId", "quality", "packageTier", "count");
            AssertExactFields(typeof(ContainerState), "id", "kind", "cityId", "siteId", "ownerId", "maxSlots", "stacks");
            AssertExactFields(typeof(ProductionSlot), "productId", "lineId", "stage", "progressTicks", "ready", "moisture", "temperature", "purity", "autoStages", "waste");
            AssertExactFields(typeof(DealOffer), "id", "cityId", "districtId", "productId", "qty", "unitPrice", "createdTick", "expiresTick", "kind");
            AssertExactFields(typeof(PendingDeal), "id", "offerId", "cityId", "productId", "qty", "unitPrice", "acceptedTick", "deadlineTick", "status");
            AssertExactFields(typeof(RegularState), "id", "cityId", "displayName", "favouriteProductId", "favouriteEffectId", "dependence", "lastServedTick", "demanding");
            AssertExactFields(typeof(ProductPreference), "productId", "weight");
            AssertExactFields(typeof(StaffMember), "id", "role", "displayName", "cityId", "siteId", "wagePerDay", "skill", "hiredTick", "unpaidDays", "active", "lastActionTick", "inactiveUntilTick", "containerId");
            Assert.AreEqual("", new PlayerProgress().dealOffers.Count == 0 ? "" : "x");
            Assert.AreEqual(0, new PlayerProgress().pendingDeals.Count);
            Assert.AreEqual(0, new PlayerProgress().regulars.Count);
            Assert.AreEqual(0, new CityState().preferences.Count);
            Assert.AreEqual(typeof(Underlord.Core.Minigames.MoneyScheme), Field(typeof(PlayableCharacterData), "mainScheme").FieldType);
            Assert.AreEqual("", new PlayerProgress().characterId);
            Assert.AreEqual(0, new PlayerProgress().unlockedCityIds.Count);
            Assert.AreEqual(0, new PlayerProgress().rivalClaimants.Count);
            Assert.AreEqual(typeof(bool), Field(typeof(ProductData), "harvestQuality").FieldType);
            Assert.AreEqual(typeof(Underlord.Core.Minigames.MoneyScheme), Field(typeof(BusinessData), "scheme").FieldType);
            Assert.AreEqual(Underlord.Core.Minigames.MoneyScheme.None, new BusinessData().scheme, "neutral by default");
            Assert.AreEqual(-1, (int)Underlord.Core.Minigames.MoneyScheme.None);
            Assert.AreEqual(0, (int)Underlord.Core.Minigames.MoneyScheme.Alcohol);
            Assert.AreEqual(6, (int)Underlord.Core.Minigames.MoneyScheme.Brothel);
            Assert.IsFalse(new ProductData().harvestQuality);
            Assert.AreEqual(typeof(int), Field(typeof(UnderlinkData), "wagePerDay").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(UnderlinkData), "traitId").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(UnderlinkData), "productionSiteKind").FieldType);
            Assert.AreEqual(0, new UnderlinkData().wagePerDay);
            Assert.AreEqual("", new UnderlinkData().traitId);
            Assert.AreEqual("", new UnderlinkData().productionSiteKind);
            AssertExactFields(typeof(BusinessSiteData), "siteId", "cityId", "kind", "incomePerTick", "integrityMax", "isHQ", "sceneBindingId", "districtId");
            Assert.AreEqual("", new BusinessData().perkId);
            Assert.AreEqual(0f, new BusinessData().perkValue);
            Assert.IsFalse(new BusinessData().hasLab);
            Assert.AreEqual(Underlord.Core.Minigames.MoneyScheme.None, new ProductData().scheme);
            Assert.IsFalse(new ProductData().legendCapable);
            Assert.AreEqual("", new BusinessSiteData().districtId);
            Assert.AreEqual("", new ProductData().lineId);
            Assert.AreEqual("", new BusinessData().lineId);
            AssertExactFields(typeof(Vec2), "x", "y");
            AssertExactFields(typeof(ColorRGBA), "r", "g", "b", "a");

            AssertSerializable(typeof(IngredientData));
            AssertSerializable(typeof(EffectData));
            AssertSerializable(typeof(ProductData));
            AssertSerializable(typeof(BusinessData));
            AssertSerializable(typeof(CityData));
            AssertSerializable(typeof(FactionData));
            AssertSerializable(typeof(UnderlinkData));
            AssertSerializable(typeof(BusinessSiteData));
            AssertSerializable(typeof(PlayableCharacterData));
            AssertSerializable(typeof(BondCharacterData));
            AssertSerializable(typeof(RivalClaimant));
            AssertSerializable(typeof(StashState));
            AssertSerializable(typeof(ProductionSlot));
            AssertSerializable(typeof(DealOffer));
            AssertSerializable(typeof(PendingDeal));
            AssertSerializable(typeof(RegularState));
            AssertSerializable(typeof(ProductPreference));
            AssertSerializable(typeof(StaffMember));
            AssertSerializable(typeof(ItemStack));
            AssertSerializable(typeof(ContainerState));
        }

        [Test]
        public void EmpireStepDef_HasLadderFields_AndEmpireRulesHasFourteenSteps()
        {
            AssertExactFields(typeof(EmpireStepDef), "Id", "Level", "Title", "Detail");
            Assert.AreEqual(typeof(string), Field(typeof(EmpireStepDef), "Id").FieldType);
            Assert.AreEqual(typeof(int), Field(typeof(EmpireStepDef), "Level").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(EmpireStepDef), "Title").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(EmpireStepDef), "Detail").FieldType);
            Assert.AreEqual(14, EmpireRules.StepCount);
            Assert.AreEqual(13, EmpireRules.MaxStepIndex);
            Assert.AreEqual(14, EmpireRules.Steps.Count);
            MethodInfo firstUnmet = typeof(EmpireRules).GetMethod("FirstUnmetIndex", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(firstUnmet, "EmpireRules.FirstUnmetIndex missing");
            ParameterInfo[] p = firstUnmet.GetParameters();
            Assert.AreEqual(4, p.Length);
            Assert.AreEqual(typeof(WorldState), p[0].ParameterType);
            Assert.AreEqual(typeof(BalanceConfig), p[1].ParameterType);
            Assert.AreEqual(typeof(WorldCatalog), p[2].ParameterType);
            Assert.AreEqual(typeof(int), p[3].ParameterType);
            Assert.IsTrue(p[3].HasDefaultValue);
            Assert.AreEqual(typeof(int), firstUnmet.ReturnType);
        }

        [Test]
        public void DialogueTree_FieldNamesMatchAuthoredJson()
        {
            // Nadia's JSON keys: treeId, nodes[{id, speaker, text, options[{text, requiresRespect,
            // cashDelta, respectDelta, heatDelta, action, nextId}]}]
            AssertExactFields(typeof(DialogueTree), "treeId", "nodes");
            AssertExactFields(typeof(DialogueNode), "id", "speaker", "text", "options");
            AssertExactFields(typeof(DialogueOption), "text", "requiresRespect", "cashDelta", "respectDelta", "heatDelta", "action", "nextId");

            Assert.AreEqual(typeof(string), Field(typeof(DialogueTree), "treeId").FieldType);
            Assert.AreEqual(typeof(List<DialogueNode>), Field(typeof(DialogueTree), "nodes").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(DialogueNode), "id").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(DialogueNode), "speaker").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(DialogueNode), "text").FieldType);
            Assert.AreEqual(typeof(List<DialogueOption>), Field(typeof(DialogueNode), "options").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(DialogueOption), "text").FieldType);
            Assert.AreEqual(typeof(int), Field(typeof(DialogueOption), "requiresRespect").FieldType);
            Assert.AreEqual(typeof(int), Field(typeof(DialogueOption), "cashDelta").FieldType);
            Assert.AreEqual(typeof(int), Field(typeof(DialogueOption), "respectDelta").FieldType);
            Assert.AreEqual(typeof(int), Field(typeof(DialogueOption), "heatDelta").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(DialogueOption), "action").FieldType); // wire name string
            Assert.AreEqual(typeof(string), Field(typeof(DialogueOption), "nextId").FieldType);
            AssertSerializable(typeof(DialogueTree));

            Assert.AreEqual(0, (int)DialogueAction.None);
            Assert.AreEqual(1, (int)DialogueAction.RecruitWorker);
            Assert.AreEqual(2, (int)DialogueAction.BuyBusiness);
            Assert.AreEqual(3, (int)DialogueAction.End);
            Assert.AreEqual("None", DialogueActions.ToWireName(DialogueAction.None));
            Assert.AreEqual("RecruitWorker", DialogueActions.ToWireName(DialogueAction.RecruitWorker));
            Assert.AreEqual("BuyBusiness", DialogueActions.ToWireName(DialogueAction.BuyBusiness));
            Assert.AreEqual("End", DialogueActions.ToWireName(DialogueAction.End));
            DialogueAction parsed;
            Assert.IsTrue(DialogueActions.TryParse("BuyBusiness", out parsed));
            Assert.AreEqual(DialogueAction.BuyBusiness, parsed);
            Assert.IsTrue(DialogueActions.TryParse("RecruitWorker", out parsed));
            Assert.AreEqual(DialogueAction.RecruitWorker, parsed);
            Assert.IsFalse(DialogueActions.TryParse("Dance", out parsed));
            Assert.IsFalse(DialogueActions.TryParse(null, out parsed));
        }

        [Test]
        public void Level10Contracts_HaveEmptySchemaFields()
        {
            AssertExactFields(typeof(MutationRuleData), "baseEffectId", "ingredientId", "resultingEffectId", "crazeWeight");
            AssertExactFields(typeof(TraitData), "id", "loyaltyDeltaPerDay", "skimPercent", "combatMod", "chemistryMod", "snitchMultiplier");
            AssertExactFields(typeof(StoryletData), "id", "preconditions", "cooldownTicks", "priority", "dialogueTreeId", "worldEffects");
            AssertExactFields(typeof(RouteData), "fromCityId", "toCityId", "travelTicks", "baseInterdictionRisk", "ambushFactionId", "weighStations");

            AssertSerializable(typeof(MutationRuleData));
            AssertSerializable(typeof(TraitData));
            AssertSerializable(typeof(StoryletData));
            AssertSerializable(typeof(RouteData));
        }

        [Test]
        public void IInteractable_IsEngineFreeCoreInterface()
        {
            Type t = typeof(IInteractable);
            Assert.IsTrue(t.IsInterface);
            Assert.AreEqual("Underlord.Core", t.Namespace);
            Assert.AreEqual(typeof(WorldState).Assembly, t.Assembly);
            MethodInfo prompt = t.GetMethod("GetPromptText", Type.EmptyTypes);
            MethodInfo interact = t.GetMethod("Interact", Type.EmptyTypes);
            Assert.IsNotNull(prompt);
            Assert.IsNotNull(interact);
            Assert.AreEqual(typeof(string), prompt.ReturnType);
            Assert.AreEqual(typeof(void), interact.ReturnType);
        }

        [Test]
        public void GameEvents_ExposeInteractionPromptEventAndRaiseMethod()
        {
            System.Reflection.EventInfo evt = typeof(GameEvents).GetEvent("OnInteractionPromptChanged", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(evt, "GameEvents.OnInteractionPromptChanged event missing");
            Assert.AreEqual(typeof(Action<string>), evt.EventHandlerType);
            MethodInfo raise = typeof(GameEvents).GetMethod("RaiseInteractionPrompt", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
            Assert.IsNotNull(raise, "GameEvents.RaiseInteractionPrompt(string) missing");
            Assert.AreEqual(typeof(void), raise.ReturnType);
            MethodInfo reset = typeof(GameEvents).GetMethod("Reset", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            Assert.IsNotNull(reset);

            System.Reflection.EventInfo bottlesEvt = typeof(GameEvents).GetEvent("OnBottlesChanged", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(bottlesEvt, "GameEvents.OnBottlesChanged event missing");
            Assert.AreEqual(typeof(Action<int, int>), bottlesEvt.EventHandlerType);
            MethodInfo raiseBottles = typeof(GameEvents).GetMethod("RaiseBottlesChanged", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(int), typeof(int) }, null);
            Assert.IsNotNull(raiseBottles, "GameEvents.RaiseBottlesChanged(int, int) missing");

            System.Reflection.EventInfo runEndedEvt = typeof(GameEvents).GetEvent("OnRunEnded", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(runEndedEvt, "GameEvents.OnRunEnded event missing");
            Assert.AreEqual(typeof(Action<string, string>), runEndedEvt.EventHandlerType);
            MethodInfo raiseRunEnded = typeof(GameEvents).GetMethod("RaiseRunEnded", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string), typeof(string) }, null);
            Assert.IsNotNull(raiseRunEnded, "GameEvents.RaiseRunEnded(string, string) missing");

            Assert.AreEqual("InProgress", RunOutcomes.InProgress);
            Assert.AreEqual("Won", RunOutcomes.Won);
            Assert.AreEqual("Lost", RunOutcomes.Lost);
            Assert.IsFalse(RunOutcomes.IsOver(RunOutcomes.InProgress));
            Assert.IsTrue(RunOutcomes.IsOver(RunOutcomes.Won));
            Assert.IsTrue(RunOutcomes.IsOver(RunOutcomes.Lost));
            Assert.AreEqual(RunOutcomes.InProgress, RunOutcomes.Normalise(null));
            Assert.AreEqual(RunOutcomes.InProgress, RunOutcomes.Normalise(""));
            Assert.AreEqual(RunOutcomes.InProgress, RunOutcomes.Normalise("whatever"));
            Assert.AreEqual(RunOutcomes.Won, RunOutcomes.Normalise(RunOutcomes.Won));
            Assert.AreEqual(RunOutcomes.Lost, RunOutcomes.Normalise(RunOutcomes.Lost));

            System.Reflection.EventInfo ingredientsEvt = typeof(GameEvents).GetEvent("OnIngredientsChanged", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(ingredientsEvt, "GameEvents.OnIngredientsChanged event missing");
            Assert.AreEqual(typeof(Action<string, int>), ingredientsEvt.EventHandlerType);
            MethodInfo raiseIngredients = typeof(GameEvents).GetMethod("RaiseIngredientsChanged", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string), typeof(int) }, null);
            Assert.IsNotNull(raiseIngredients, "GameEvents.RaiseIngredientsChanged(string, int) missing");

            System.Reflection.EventInfo storyEvt = typeof(GameEvents).GetEvent("OnStoryStepChanged", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(storyEvt, "GameEvents.OnStoryStepChanged event missing");
            Assert.AreEqual(typeof(Action<int, string>), storyEvt.EventHandlerType);
            MethodInfo raiseStory = typeof(GameEvents).GetMethod("RaiseStoryStepChanged", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(int), typeof(string) }, null);
            Assert.IsNotNull(raiseStory, "GameEvents.RaiseStoryStepChanged(int, string) missing");
            Assert.AreEqual(typeof(void), raiseStory.ReturnType);

            System.Reflection.EventInfo crewEvt = typeof(GameEvents).GetEvent("OnCrewChanged", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(crewEvt, "GameEvents.OnCrewChanged event missing");
            Assert.AreEqual(typeof(Action<string, int, int>), crewEvt.EventHandlerType);
            MethodInfo raiseCrew = typeof(GameEvents).GetMethod("RaiseCrewChanged", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string), typeof(int), typeof(int) }, null);
            Assert.IsNotNull(raiseCrew, "GameEvents.RaiseCrewChanged(string, int, int) missing");
            Assert.AreEqual(typeof(void), raiseCrew.ReturnType);

            Assert.AreEqual("worker_quit", WorldEventTypes.WorkerQuit);
            Assert.AreEqual("jailed", WorldEventTypes.Jailed);
            Assert.AreEqual(4, RngSalts.RivalScheduleRaid);
            MethodInfo findByScheme = typeof(WorldCatalog).GetMethod("FindBusinessByScheme", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(Underlord.Core.Minigames.MoneyScheme) }, null);
            Assert.IsNotNull(findByScheme, "WorldCatalog.FindBusinessByScheme(MoneyScheme) missing");
            Assert.AreEqual(typeof(BusinessData), findByScheme.ReturnType);
            MethodInfo findTrait = typeof(WorldCatalog).GetMethod("FindTrait", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(string) }, null);
            Assert.IsNotNull(findTrait, "WorldCatalog.FindTrait(string) missing");
            Assert.AreEqual(typeof(TraitData), findTrait.ReturnType);
        }

        [Test]
        public void StoryStepDef_HasPlanFieldNames_AndRulesExposeThirteenSteps()
        {
            AssertExactFields(typeof(StoryStepDef), "Id", "Chapter", "ChapterTitle", "Title", "Detail", "AutonomyLabel");
            Assert.AreEqual(typeof(string), Field(typeof(StoryStepDef), "Id").FieldType);
            Assert.AreEqual(typeof(int), Field(typeof(StoryStepDef), "Chapter").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(StoryStepDef), "ChapterTitle").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(StoryStepDef), "Title").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(StoryStepDef), "Detail").FieldType);
            Assert.AreEqual(typeof(string), Field(typeof(StoryStepDef), "AutonomyLabel").FieldType);

            Assert.AreEqual(13, StoryRules.StepCount);
            Assert.AreEqual(12, StoryRules.MaxStepIndex);
            Assert.IsNotNull(StoryRules.Steps);
            Assert.AreEqual(StoryRules.StepCount, StoryRules.Steps.Count);
            Assert.AreEqual(typeof(IReadOnlyList<StoryStepDef>), typeof(StoryRules).GetField("Steps", BindingFlags.Public | BindingFlags.Static).FieldType);

            MethodInfo firstUnmet = typeof(StoryRules).GetMethod("FirstUnmetIndex", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(firstUnmet, "StoryRules.FirstUnmetIndex missing");
            ParameterInfo[] parameters = firstUnmet.GetParameters();
            Assert.AreEqual(4, parameters.Length);
            Assert.AreEqual(typeof(WorldState), parameters[0].ParameterType);
            Assert.AreEqual(typeof(BalanceConfig), parameters[1].ParameterType);
            Assert.AreEqual(typeof(WorldCatalog), parameters[2].ParameterType);
            Assert.AreEqual(typeof(int), parameters[3].ParameterType);
            Assert.IsTrue(parameters[3].HasDefaultValue);
            Assert.AreEqual(0, parameters[3].DefaultValue);
            Assert.AreEqual(typeof(int), firstUnmet.ReturnType);
        }

        [Test]
        public void WorldCatalog_IdLookups_WorkAndAreNullSafe()
        {
            WorldCatalog catalog = Slice.BuildCatalog();
            Assert.IsNotNull(catalog.FindCity(Slice.Ashford));
            Assert.IsNotNull(catalog.FindCity(Slice.CityB));
            Assert.IsNull(catalog.FindCity("nope"));
            Assert.IsNull(catalog.FindCity(null));
            Assert.IsNotNull(catalog.FindFaction(Slice.FactionReds));
            Assert.IsNotNull(catalog.FindUnderlink(Slice.UnderlinkAce));
            Assert.IsNotNull(catalog.FindUnderlinkByDialogueTreeId(Slice.TreeRecruitDarlene));
            Assert.AreEqual(Slice.Darlene, catalog.FindUnderlinkByDialogueTreeId(Slice.TreeRecruitDarlene).id);
            Assert.IsNotNull(catalog.FindSite(Slice.SpurAshford));
            Assert.IsNotNull(catalog.FindProduct(Slice.ProductBourbon));
            Assert.IsNotNull(catalog.FindIngredient("hot_sauce"));
            Assert.IsNotNull(catalog.FindEffect(Slice.EffectBigHead));
            Assert.IsNotNull(catalog.FindDialogueTree(Slice.TreeBuyTheSpur));
            Assert.IsNotNull(catalog.FindBusinessByKind(Slice.KindDiveBar));
            Assert.IsNull(catalog.FindBusinessByKind("nope"));
            Assert.IsNull(new WorldCatalog().FindCity("ashford")); // empty catalog returns null, never throws
        }
    }
}
