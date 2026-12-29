using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// The tunables Core reads (plan.html section 05). Plain [Serializable] data; the Unity
    /// asset wrapper is Underlord.Core.BalanceConfigAsset (one asset, defaults below).
    /// Money is integer dollars throughout.
    ///
    /// ONE HOME PER NUMBER — every field here is read by production code in Sim/ (StructureTests
    /// scans for it). Numbers whose home is content data are NOT duplicated here:
    ///   - Product prices/costs            -> ProductData (baseCost $10, baseValue $18, maxIngredients 3)
    ///   - The Rusty Spur                  -> BusinessData (askPrice $300, launderPerDay $250,
    ///                                        respectReqCharm 40, intimidateDiscount $100)
    ///   - Authored dialogue outcomes      -> Assets/_Project/Data/Dialogue/*.json (shop of record);
    ///     the slice's intended offer values live in the "Dialogue offer defaults" group below and
    ///     DialogueOfferRules.CheckDrift() compares trees against them (GameDatabaseAsset logs a
    ///     warning on drift; HarnessOnlyTests asserts the shipped JSON matches exactly, so retuning
    ///     one without the other fails the harness).
    ///   - Per-underling production         -> UnderlinkData (bottlesPerDay, bottleQuality,
    ///     productionProductId; Darlene 4 bottles/day at quality 1.0). The generic rules stay here:
    ///     stockpileCapDays sizes the production cap (stockpileCapDays * bottlesPerDay = 12) and
    ///     playerBottleCap caps the player's carried bottles (12).
    /// </summary>
    [Serializable]
    public class BalanceConfig
    {
        // ------------------------------------------------------------------ Clock
        // 1 tick = 1 in-game hour = secondsPerTickReal real seconds. Tick 0 = Day 1, 00:00.
        public int ticksPerHour = 1;
        public int hoursPerDay = 24;
        public int secondsPerTickReal = 10;
        public int dayStartHour = 7;      // 07:00 -> day starts
        public int nightStartHour = 19;   // 19:00 -> night starts (19:00-07:00 is night)
        public int sleepWakeHour = 7;     // bed advances the clock to 07:00
        public int travelTicks = 2;       // each city hop advances 2 ticks (when no RouteData overrides it)
        public int offlineCatchUpCapTicks = 72; // 3 in-game days of catch-up max
        public int weekLengthDays = 7;
        public int tributeDueDay = 7;     // Day 7 ...
        public int tributeDueHour = 22;   // ... at 22:00
        public int startDay = 1;          // new game starts Day 1 ...
        public int startHour = 7;         // ... at 07:00
        public string startingCityId = ""; // "" -> first city in the catalog (CityData order)
        public int captureControlPercent = 60; // a city flips to whoever holds its HQ and >= this % of its sites
        public int maxEventLogEntries = 50;    // newest N WorldEvents kept in WorldState.log
        public int maxTicksPerFrameGuard = 64; // CoreTickDriver: at most this many ticks simulated in one rendered frame

        // ------------------------------------------------------------------ Economy
        public int startingCleanCash = 50;
        public int startingDirtyCash = 0;
        public int dirtyCap = 500;                 // hard cap on dirty cash until a laundering front is owned
        // L6: raised 3 -> 4 so the Legend line (legend_green.maxIngredients 4) can take four mix-ins;
        // every product's own ProductData.maxIngredients still caps it below this (bourbon 3, the
        // harvest scheme products 2).
        public int maxIngredientsPerBottle = 4;
        public float shakeQualityLow = 0.8f;
        public float shakeQualityStandard = 1.0f;
        public float shakeQualityHigh = 1.2f;
        public float shakeQualitySnapTolerance = 0.05f;
        public float dayPhaseMultiplier = 1.0f;
        public float nightPhaseMultiplier = 1.5f;
        public int customerBudgetMin = 20;         // CustomerRules.RollBudget
        public int customerBudgetMax = 90;
        public float nightCustomerBudgetMultiplier = 1.3f;
        public int stockpileCapDays = 3;           // player income fills the stockpile up to a 3-day cap
        public int playerBottleCap = 12;           // max bottles the player carries: 3-day stockpile = stockpileCapDays 3 x Darlene's 4/day
        public int ingredientCapPerKind = 20;      // max items of one ingredient the player can carry (<= 0 = unlimited)
        public float heatMaxIncomePenalty = 0.5f;  // starting guess: at Heat 100 a site earns half

        // ------------------------------------------------------------------ Tribute
        public int baseTribute = 1000;             // $1,000 clean, scales with owned cities and weeks paid
        public float tributeCityScaling = 0.5f;    // quota = baseTribute * (1 + 0.5 * ownedCities + weeklyEscalation * tributesPaid)
        public float tributeWeeklyEscalation = 0f; // per-week escalation multiplier added per paid tribute (live BalanceConfig.asset = 0.35)
        public int tributesToWin = 1;              // weekly payments needed for tribute victory (live BalanceConfig.asset = 8 for long campaign)
        public int strikeHeat = 25;                // missed tribute -> strike: Heat +25
        public int strikeAggressionBump = 5;       // starting guess: rival aggression +5 after a strike
        public int strikesBeforeLoss = 2;          // miss twice -> run is over (M7 wires the lose screen)
        // Wave G2 (T-33): weekly tribute decision window (TributeRules). The bill opens
        // tributeDecisionLeadTicks before the due tick for Pay Clean / Stall / Default.
        // Stall (once per week) costs tributeStallRespectPenalty Respect and adds
        // tributeStallHeatPenalty Heat in the home city, moving the default deadline to
        // dueTick + tributeStallGraceTicks. Missing the deadline is the enforcement default
        // (strike + strikeHeat + rival aggression bump; run Lost at strikesBeforeLoss).
        public int tributeDecisionLeadTicks = 24; // bill opens for the prompt 24 ticks (1 day) before the due tick
        public int tributeStallGraceTicks = 24;   // a stalled week defaults this many ticks after the due tick
        public int tributeStallRespectPenalty = 5; // Respect lost when stalling
        public int tributeStallHeatPenalty = 10;   // Heat added in the home city when stalling

        // ------------------------------------------------------------------ Respect & Heat
        public int startRespect = 10;
        public int respectMin = 0;
        public int respectMax = 100;
        public int startHeat = 0;
        public int heatMin = 0;
        public int heatMax = 100;
        public int heatDecayPerDay = 3;            // Heat -3 per day
        public int heatOnIntimidate = 15;          // plan says +15-20; base value (also the slice intimidate JSON value)
        public int heatOnIntimidateMin = 15;
        public int heatOnIntimidateMax = 20;
        public bool randomizeIntimidateHeat = false; // false -> always heatOnIntimidate; true -> deterministic roll in [min,max]

        // ------------------------------------------------------------------ Law
        public int copsHeatThreshold = 40;         // Heat >= 40 -> 2 night cops
        public int nightCopsAtThreshold = 2;
        public int copStopHeatThreshold = 80;      // Heat >= 80 -> night cop stop
        public float copStopFineDirtyFraction = 0.25f; // fine 25% of dirty cash
        public int copStopHeatRelief = 20;         // ... and Heat -20
        // Law v1 (L4): wanted stars from city Heat (40 / 60 / 80) and the jail consequence.
        public int wantedTwoStarHeat = 60;         // Heat >= copsHeatThreshold (40) -> 1 star; >= this -> 2; >= copStopHeatThreshold (80) -> 3
        public int jailTicks = 8;                  // booked at a day rollover with Heat >= copStopHeatThreshold -> jailed for this many ticks
        public int jailHeatRelief = 10;            // Heat -10 when the jail consequence lands

        // ------------------------------------------------------------------ Unrest
        public int startUnrest = 0;
        public int unrestMin = 0;
        public int unrestMax = 100;
        public int unrestDriftPerDay = 1;          // starting guess: drifts 1/day toward/away from heat
        public int unrestHeatThreshold = 50;       // Heat >= 50 -> unrest rises, below -> unrest falls

        // ------------------------------------------------------------------ Dialogue offer defaults (slice)
        // Design intent mirrored by Assets/_Project/Data/Dialogue/*.json; DialogueOfferRules.CheckDrift
        // compares authored trees against these (warn at load, fail the harness drift test).
        //   recruit_darlene: Charm requires Respect 30; Cut Them In costs $100.
        //   buy_the_spur:    Charm requires Respect 40; Cut Them In costs $300;
        //                    after Intimidate the agreed price is 300 - 100 = $200.
        public int darleneCharmThreshold = 30;
        public int darleneCutInCost = 100;
        public int randyCharmThreshold = 40;
        public int randyCutInCost = 300;
        public int randyIntimidateDiscount = 100;

        // ------------------------------------------------------------------ Rivals
        public int rivalStatMax = 100;             // underlink aggression/greed/competence are 0..100
        public int rivalStatReference = 50;        // chancePerMille = base * effectiveAggression / reference
        public int rivalExpansionBaseChancePerMille = 12; // Wave F balance pass: 1.2% per tick at reference aggression (was 40 = 4%/tick -> 69 site re-buys by day 60)
        public int siteIntegrityRegenPerDay = 2;    // Wave F: every player-owned site restores this much integrity at the day rollover (EconomySim.RegenerateIntegrity)
        public int rivalRaidMinDamage = 10;
        public int rivalRaidMaxDamage = 25;
        // Rival rules v1 (L4): fixed-schedule shakedown raids (RivalRules.ProcessRollover).
        public int rivalRaidIntervalDays = 3;      // every Nth day rollover (day 3, 6, 9 ...; days 1-2 are the tutorial)
        public int rivalRaidMinThreat = 2;         // only cities with CityData.threat >= this are raided
        public int rivalRaidIntegrityLoss = 5;     // a scheduled raid knocks 5 integrity off one owned non-HQ site
        public int rivalRaidCashCap = 25;          // or (owning no non-HQ site) steals min(cap, fraction * dirty cash)
        public float rivalRaidCashFraction = 0.10f;

        // ------------------------------------------------------------------ Crew: loyalty & daily wages v1 (L2)
        // Every hired crew member (PlayerProgress.underlings entry) carries loyalty (0..100), a
        // daily wage and a consecutive-unpaid-day counter. At every day rollover CrewRules pays
        // the total wage bill from clean cash (all or nothing), moves loyalty, and a crew member
        // whose loyalty sits at or below crewQuitLoyalty on two consecutive daily check-ins quits
        // (the entry is removed and can be re-recruited). Below crewLowLoyaltyThreshold output is
        // scaled by crewLowLoyaltyOutputPercent (floored). Per-character wages live on
        // UnderlinkData.wagePerDay (content); crewDefaultWagePerDay is only the fallback for a
        // crew member whose data carries no wage (0 = none).
        public int crewStartLoyalty = 60;            // loyalty of a newly recruited underling
        public int crewLoyaltyMin = 0;
        public int crewLoyaltyMax = 100;
        public int crewPaidLoyaltyGain = 1;          // +1 loyalty on a day the wage is paid in full (+ TraitData.loyaltyDeltaPerDay)
        public int crewUnpaidLoyaltyPenalty = 8;     // -8 loyalty on a day the wage bill cannot be paid
        public int crewLowLoyaltyThreshold = 30;     // loyalty below this -> output scaled
        public int crewLowLoyaltyOutputPercent = 50; // output multiplier while loyalty < threshold (50 = half, floored)
        public int crewQuitLoyalty = 0;              // at or below this loyalty for two consecutive daily check-ins -> quits (CrewRules.QuitCheckIns)
        public int crewDefaultWagePerDay = 0;        // fallback daily wage when UnderlinkData.wagePerDay <= 0 (0 = no fallback)

        // ------------------------------------------------------------------ Multi-stage labs (L5)
        // Lab-capable sites (BusinessData.hasLab: the grow and chop fronts) carry BusinessState.labLevel
        // 0..labMaxLevel. LabRules.UpgradeCost reads labUpgradeCosts[currentLevel] (dirty cash, paid
        // through GameManager.TryUpgradeLab); LabRules.QualityBonus adds +perLevel per level, capped
        // at labQualityBonusCap, to the producer's output quality in that city (clamped to the
        // product's max quality).
        public int labMaxLevel = 3;
        public List<int> labUpgradeCosts = new List<int> { 150, 350, 700 };
        public float labQualityBonusPerLevel = 0.05f;
        public float labQualityBonusCap = 0.15f;

        // ------------------------------------------------------------------ Tax / audit heat (L5 + L7 forensic audit)
        // CityState.auditHeat 0..auditHeatMax, separate from police Heat (LawRules.WantedLevel stays
        // police-only). TaxRules.ProcessRollover, at each day rollover: gain = owned dirty fronts in
        // the city (BusinessData.scheme != None) * auditHeatPerDirtyFront + dirtyCash /
        // auditHeatDirtyDivisor (0 when the city has no dirty front), multiplied by the no_tell
        // perk's audit gain multiplier; when gain == 0 auditHeat decays by auditDecayPerDay.
        // Crossing auditNoticeThreshold / auditWarningThreshold logs an IrsNotice event; reaching
        // auditAuditThreshold runs AuditRules.ForensicAudit (seize auditForensicSeizeFraction of
        // dirty cash — halved by auditJudgeFavorReduction while the judge pillar is friendly — and
        // reset auditHeat to auditForensicResetHeat, IrsAudit event). An undercover sale adds
        // auditUndercoverGain.
        public int auditHeatMax = 100;
        public int auditHeatPerDirtyFront = 3;
        public int auditHeatDirtyDivisor = 250;
        public int auditDecayPerDay = 2;
        public int auditNoticeThreshold = 50;
        public int auditWarningThreshold = 75;
        public int auditAuditThreshold = 100;
        public float auditForensicSeizeFraction = 0.20f;
        public float auditJudgeFavorReduction = 0.5f;
        public int auditForensicResetHeat = 30;
        public int auditUndercoverGain = 15;

        // ------------------------------------------------------------------ Undercover buyers + wiretaps (L5)
        // UndercoverRules.RollAtRollover rolls once per day for each city where the player owns a
        // site (chance per mille); an active buyer lasts undercoverDurationTicks and makes the next
        // player sale in that city add auditUndercoverGain and log an UndercoverBuyer event.
        // WiretapRules / GameManager.TryPlaceWiretap spend wiretapCost clean cash for a
        // wiretapDurationTicks window that reveals and suppresses an undercover buyer and reduces
        // weigh-station inspection chance by wiretapInspectionReduction.
        public int undercoverChancePerMille = 50;
        public int undercoverDurationTicks = 24;
        public int wiretapCost = 150;
        public int wiretapDurationTicks = 72;
        public float wiretapInspectionReduction = 0.10f;

        // ------------------------------------------------------------------ Lieutenants (L5 + L6)
        // PlayerProgress.lieutenants holds the 26-strong roster (LieutenantRules.GenerateRoster,
        // lt_01..lt_26, 6 archetypes round-robin, deterministic from lieutenantRosterSeed). Active
        // lieutenants are paid daily from clean cash (all or nothing). Unpaid days swing morale,
        // loyalty and grudge; morale below lieutenantLowMoraleThreshold triggers a deterministic
        // betrayal / quit roll (chances per mille) — a betrayal steals dirty cash, crate units or
        // site integrity. Archetype passives: bookkeeper +launder capacity %, enforcer / muscle
        // −scheduled raid integrity loss in their city, connector +sale price %, chemist +quality,
        // driver −convoy/interdiction risk.
        public int lieutenantStartMorale = 60;
        public int lieutenantStartLoyalty = 60;
        public int lieutenantMaxActive = 26;
        public int lieutenantWageBookkeeper = 40;
        public int lieutenantWageEnforcer = 45;
        public int lieutenantWageConnector = 35;
        public int lieutenantWageChemist = 50;
        public int lieutenantWageDriver = 30;
        public int lieutenantWageMuscle = 35;
        public int lieutenantPaidMoraleGain = 2;
        public int lieutenantPaidLoyaltyGain = 1;
        public int lieutenantPaidGrudgeRelief = 1;
        public int lieutenantUnpaidMoralePenalty = 10;
        public int lieutenantUnpaidLoyaltyPenalty = 5;
        public int lieutenantUnpaidGrudgeGain = 10;
        public int lieutenantLowMoraleThreshold = 25;
        public int lieutenantBetrayalChancePerMille = 250;
        public int lieutenantQuitChancePerMille = 150;
        public int lieutenantBetrayalDirtyCap = 75;
        public float lieutenantBetrayalDirtyFraction = 0.15f;
        public int lieutenantBetrayalUnits = 2;
        public int lieutenantBetrayalIntegrityLoss = 10;
        public int lieutenantConnectorSaleBonusPercent = 5;
        public int lieutenantEnforcerRaidReduction = 2;
        public int lieutenantMuscleRaidReduction = 1;
        public float lieutenantChemistQualityBonus = 0.05f;
        public float lieutenantDriverRiskReduction = 0.10f;
        public int lieutenantBookkeeperLaunderPercent = 20;
        public int lieutenantRosterSeed = 1;

        // ------------------------------------------------------------------ Legend batches (L6)
        // A legendCapable product (ProductData.legendCapable: the Legend line) accepts qualities up to
        // maxLegendQuality; a batch whose final quality >= legendThreshold is a Legend batch and
        // its value is multiplied by legendValueMultiplier (MixResult.isLegend).
        public float legendThreshold = 1.25f;
        public float legendValueMultiplier = 1.25f;
        public float maxLegendQuality = 1.5f;

        // ------------------------------------------------------------------ Regional market (L6)
        // MarketRules.Tick daily mean-reverting random walk on CityState.marketDemand for cities
        // where the player owns a scheme front: modifier + delta (uniform in ±marketMaxStep) +
        // (1 − modifier) * marketMeanReversion, clamped to [marketMinModifier, marketMaxModifier].
        // GameManager.Sell multiplies the price by the product's modifier in the current city.
        public float marketMaxStep = 0.08f;
        public float marketMinModifier = 0.75f;
        public float marketMaxModifier = 1.30f;
        public float marketMeanReversion = 0.10f;

        // ------------------------------------------------------------------ Convoys + weigh stations (L6 + L7)
        // ConvoyRules: a convoy travels RouteData.travelTicks (or graph hops * travelTicks) and on
        // arrival rolls interception against the route risk (baseInterdictionRisk + one
        // weighStationRiskPerCheck per weigh station), reduced by a driver lieutenant; an
        // intercepted convoy loses convoyInterceptLossFraction of its units (at least 1). Each
        // weigh station on the route rolls an inspection at weighStationInspectionChance (reduced
        // by an active wiretap at either end by wiretapInspectionReduction, and by a driver
        // lieutenant) — an inspection pays weighStationFine dirty dollars when affordable.
        public float convoyInterceptLossFraction = 0.5f;
        public float weighStationRiskPerCheck = 0.10f;
        public float weighStationInspectionChance = 0.25f;
        public int weighStationFine = 25;

        // ------------------------------------------------------------------ Civic pillars (L6)
        // CityState.pillars: four pillars per city (sheriff, judge, mayor, union_boss), favor
        // 0..pillarFavorMax. GameManager.TryBribePillar costs pillarBribeCost dirty cash, adds
        // pillarBribeFavorGain favor and starts a pillarBribeCooldownTicks cooldown (receipts tick).
        // Favor >= pillarFavorThreshold ("friendly") switches on: sheriff +sheriffFavorHeatDecayBonus
        // heat decay per day, judge −judgeFavorJailReduction jail ticks, mayor
        // +mayorFavorIncomePercent site income, union_boss +unionFavorYieldPercent production yield
        // for protection/contraband fronts.
        public int pillarBribeCost = 100;
        public int pillarBribeFavorGain = 25;
        public int pillarBribeCooldownTicks = 24;
        public int pillarFavorThreshold = 50;
        public int pillarFavorMax = 100;
        public int sheriffFavorHeatDecayBonus = 2;
        public int judgeFavorJailReduction = 4;
        public int mayorFavorIncomePercent = 5;
        public int unionFavorYieldPercent = 10;

        // ------------------------------------------------------------------ District turf (L7)
        // DistrictRules.Tick daily moves each district's control by districtControlStepPerDay
        // toward its player-owned site share; at districtControlCaptureThreshold and above (with
        // at least one owned site) the district's ownerFactionId is the player.
        public int districtControlStepPerDay = 5;
        public int districtControlCaptureThreshold = 60;

        // ------------------------------------------------------------------ Procedural crises (L7)
        // CrisisRules.Tick: on every day rollover whose day number is a multiple of
        // crisisIntervalDays (day 5, 10, ...) with no pendingCrisisId, picks one catalog crisis
        // deterministically and stores PlayerProgress.pendingCrisisId until ResolveCrisis.
        public int crisisIntervalDays = 5;

        // ------------------------------------------------------------------ Nemesis (L8)
        // PlayerProgress.nemeses holds the 6-strong nemesis roster (nem_01..nem_06, seeded at
        // NewGame from WorldCatalog.nemeses; NemesisRules.GenerateRoster). Each day rollover
        // NemesisRules.ProcessDailyRollover runs the trait behaviour while the nemesis is active,
        // not defeated and not in a sit-down truce (tick < truceUntilTick):
        //   skimmer       steals nemesisSkimPercent of the player-owned stockpile in their city
        //   grudge_keeper grudge grows by nemesisDailyGrudgeGain * nemesisGrudgeKeeperMultiplier
        //   snitch        city Heat +nemesisSnitchHeatPerDay, auditHeat +nemesisSnitchAuditPerDay
        //                 and a roll (per mille) files a statement evidence node
        //   coup_plotter  coupProgress += nemesisCoupProgressPerDay; at >= nemesisCoupProgressAt a
        //                 coup knocks nemesisCoupIntegrityLoss off owned sites in the city and
        //                 flips one owned non-HQ site to the nemesis (NemesisCoup event)
        //   kingmaker     city rivalAggressionBonus += nemesisKingmakerBonusPerDay (cap cap)
        //   cold_blooded  strike chance -nemesisColdBloodedStrikeReduction per mille
        // Every nemesis gains nemesisDailyGrudgeGain grudge per day. TryStrikeNemesis costs
        // nemesisStrikeDirtyCost dirty + nemesisStrikeHeatCost Heat in their city, adds
        // nemesisStrikeGrudgeGain grudge, rolls nemesisStrikeBaseChancePerMille (- cold_blooded)
        // and on a defeat pays nemesisDefeatDirtyReward / nemesisDefeatRespectReward, sets
        // defeated = true, active = false, and logs NemesisDefeated.
        public int nemesisStartGrudge = 10;
        public int nemesisStartStanding = 0;
        public int nemesisDailyGrudgeGain = 1;
        public int nemesisGrudgeKeeperMultiplier = 2;
        public int nemesisSkimPercent = 5;
        public int nemesisSnitchHeatPerDay = 5;
        public int nemesisSnitchAuditPerDay = 5;
        public int nemesisSnitchEvidenceChancePerMille = 150;
        public int nemesisCoupProgressPerDay = 10;
        public int nemesisCoupProgressAt = 100;
        public int nemesisCoupIntegrityLoss = 20;
        public int nemesisKingmakerBonusPerDay = 1;
        public int nemesisKingmakerBonusCap = 25;
        public int nemesisStrikeBaseChancePerMille = 600;
        public int nemesisColdBloodedStrikeReduction = 250;
        public int nemesisStrikeDirtyCost = 150;
        public int nemesisStrikeHeatCost = 10;
        public int nemesisStrikeGrudgeGain = 15;
        public int nemesisDefeatDirtyReward = 300;
        public int nemesisDefeatRespectReward = 10;

        // ------------------------------------------------------------------ Sit-down negotiation (L8)
        // SitDownRules: turn-based up to sitDownRounds (5); both leverages start at
        // sitDownStartLeverage (50); reaching sitDownLeverageWin (80) ends it (player -> tribute,
        // nemesis -> breakdown). threatening succeeds at sitDownThreatenSuccessPerMille (600).
        // A tribute pays sitDownTributeDirty dirty cash to the player; a truce sets
        // truceUntilTick = tick + sitDownTruceTicks (72) and pauses the nemesis' daily behaviour;
        // offer_truce is accepted while the nemesis is not ahead and the roll passes
        // sitDownTruceAcceptPerMille (500); a breakdown adds sitDownBreakdownGrudge (15) grudge.
        public int sitDownRounds = 5;
        public int sitDownStartLeverage = 50;
        public int sitDownLeverageWin = 80;
        public int sitDownThreatenSuccessPerMille = 600;
        public int sitDownTributeDirty = 250;
        public int sitDownTruceTicks = 72;
        public int sitDownTributeCooldownTicks = 168; // Wave F: a nemesis that paid tribute refuses sit-downs this many ticks (one week; > truce so the $250 faucet is throttled)
        public int sitDownTruceAcceptPerMille = 500;
        public int sitDownBreakdownGrudge = 15;
        public int sitDownStandingStep = 15;
        public int sitDownTruceGrudgeRelief = 10;

        // ------------------------------------------------------------------ Shell companies (L8)
        // PlayerProgress.shells (ShellRules; tiers corner_store / holding_co / trust / foundation
        // at indices 0..3). TryFormShell(cityId, tierId) costs shellSetupCosts[index] clean cash.
        // Each day rollover the shells launder up to their summed shellDailyCapacities[index] of
        // dirty->clean cash (ShellRules.LaunderDaily) and each shell rolls an audit at its
        // shellAuditRiskPerMille[index] (ShellAudited event, seizure = floor(dirty *
        // shellAuditSeizeFraction)). A city with at least one shell has its audit-heat daily gain
        // multiplied by (1 - shellAuditHeatReduction).
        public List<int> shellSetupCosts = new List<int> { 800, 2400, 6000, 15000 };
        public List<int> shellDailyCapacities = new List<int> { 200, 600, 1200, 4000 };
        public List<int> shellAuditRiskPerMille = new List<int> { 10, 20, 30, 50 };
        public float shellAuditSeizeFraction = 0.10f;
        public float shellAuditHeatReduction = 0.25f;

        // ------------------------------------------------------------------ Law tiers (L8)
        // LawTierRules.TierFor(state, cityId): case weight >= lawTierRicoCaseWeight (12) ->
        // rico_task_force; 3 stars -> state_troopers; 2 stars (or 1 star in a city with threat >=
        // lawTierViceThreatThreshold 4) -> vice_narcotics; otherwise beat_cops.
        //   beat_cops      Heat decay +lawTierBeatHeatDecayBonus per day
        //   vice_narcotics day rollover raid: one owned non-HQ site -lawTierViceRaidIntegrityLoss
        //   state_troopers convoy risk +lawTierTrooperConvoyRiskBonus, weigh-station inspection
        //                  chance +lawTierTrooperInspectionBonus
        //   rico_task_force every lawTierRicoIntervalDays-th day rollover with owned sites:
        //                  seize floor(dirty * lawTierRicoSeizureFraction) and file the next
        //                  unfiled evidence node (RicoSeizure event)
        public int lawTierViceThreatThreshold = 4;
        public int lawTierBeatHeatDecayBonus = 1;
        public int lawTierViceRaidIntegrityLoss = 5;
        public float lawTierTrooperConvoyRiskBonus = 0.10f;
        public float lawTierTrooperInspectionBonus = 0.10f;
        public int lawTierRicoIntervalDays = 3;
        public float lawTierRicoSeizureFraction = 0.05f;
        public int lawTierRicoCaseWeight = 12;

        // ------------------------------------------------------------------ Case file + endings (L9)
        // CaseFileRules: evidence nodes ev_01..ev_10 with weights evidenceWeights (sum 20);
        // GameManager.TryDismissEvidence costs evidenceDismissCostClean clean cash
        // (evidenceDismissCostJudgeFriendly when any city's judge pillar is friendly).
        // EndingRules: ending_fall when case weight >= caseWeightFallThreshold (18) with the RICO
        // tier active; ending_untouchable when every city is player-owned below that weight;
        // ending_kingpin at finaleComplete with endingKingpinShells shells or
        // totalLaundered >= endingKingpinLaunderTotal; ending_ghost via TryWalkAway with dirty
        // cash >= endingGhostDirtyCash.
        public List<int> evidenceWeights = new List<int> { 3, 2, 2, 3, 2, 2, 2, 2, 1, 1 };
        public int evidenceDismissCostClean = 150;
        public int evidenceDismissCostJudgeFriendly = 75;
        public int caseWeightFallThreshold = 18;
        public int endingGhostDirtyCash = 5000;
        public int endingKingpinShells = 2;
        public int endingKingpinLaunderTotal = 10000;

        // ------------------------------------------------------------------ XP awards (plan section 04)
        public int xpFirstSaleNewRecipe = 5;
        public int xpPerSale = 1;
        public int xpBusinessTakeover = 20;
        public int xpFirstCityCapture = 100;
        public int xpTributeHit = 50;
        // Wave F balance pass: milestone XP for the late ladder (with rival churn cut from 40 to
        // 14 per mille the old 69 site re-buys no longer feed +20 takeover XP, so shells, sit-down
        // tribute wins and claimed quests now carry the L6-L8 climb).
        public int xpShellFormed = 40;        // GameManager.TryFormShell
        public int xpSitDownTribute = 25;     // GameManager.TrySitDownMove when the sit-down ends in tribute
        public int xpQuestClaimed = 25;       // GameManager.TryClaimQuest

        // Index i = XP threshold for level (i + 1). Level 1 = 0, 2 = 100, 3 = 300, 4 = 600, 5 = 1000
        // (the slice's five), then 6 = 1500, 7 = 1900, 8 = 2300 for the 8-city Heartland Corridor
        // ladder (L3/L4: CityData.unlockLevel goes up to 8). Wave F: 1600/2400/3500 -> 1500/1900/2300
        // (the old top gate landed L8 around day 63; the scripted ladder now finishes inside 60 days).
        // Must be ascending; level unlocks are content-driven through CityData.unlockLevel.
        public List<int> levelXpThresholds = new List<int> { 0, 100, 300, 600, 1000, 1600, 2200, 2700 };

        // ------------------------------------------------------------------ Playable character start boons
        // Narrative update: BoonRules resolves a character's boonId into these generic
        // magnitudes (no boon numbers live in BoonRules; every field below is read there).
        public float boonMinigameWindowMult = 1.15f;     // pour/shake, spot-the-tell, card-stack window width
        public float boonClickSortWindowMult = 1.10f;    // Click/Sort window width (house-edge boon)
        public float boonQualityMult = 1.10f;            // product / harvest quality price factor
        public float boonDaySalesMult = 1.10f;
        public float boonNightSalesMult = 1.10f;
        public float boonAllSalesMult = 1.10f;
        public float boonHomeProductSalesMult = 1.10f;   // the character's home product only
        public float boonNewRecipeValueMult = 1.10f;     // first sale of a new recipe
        public float boonSiteBuyDiscount = 0.10f;        // fraction off a site's ask price
        public float boonBribeDiscount = 0.15f;          // fraction off the pillar bribe cost
        public float boonRespectGainMult = 1.25f;        // positive Respect gains
        public float boonCharmGateMult = 0.90f;          // RequiresRespect gate factor
        public int boonCharmGateRung = 10;               // Respect taken off a RequiresRespect gate (one rung less)
        public float boonHouseIncomeMult = 1.10f;        // owned sites of the character's main scheme
        public float boonConvoyRiskMult = 0.90f;         // convoy route interdiction risk factor
        public int boonTravelTicksDelta = -1;            // added to travel / convoy ticks (min 1)
        public int boonFirstBatchQualitySteps = 1;       // quality tiers gained by a first batch of a recipe
        public int boonStartCash = 100;                  // starting clean cash bonus (Cold Deck)
        public int boonStartRespect = 20;                // Courtroom Read starting Respect
        public int boonStartRespectMajor = 25;           // River Markers starting Respect
        public int boonStartRespectMinor = 10;           // Regulars starting Respect
        public int boonStartHeat = 10;                   // starting Heat added to the start city (Cold Deck)
        public int boonStartBottles = 1;                 // starting plain bottles of the home product (Still Hand)
        public int boonStartCrateBottles = 6;            // starting crate of the home product (Frat Route)
        public int boonStartIngredientCount = 1;         // starting quality ingredient count (Rare Palate)
        public int boonFreeMinigameRetries = 1;          // free failed-minigame retries per day (Long Odds)
        public bool boonFreeLabUpgrade = true;           // first lab upgrade costs $0 (Old Rooms / Chemist's Kit)

        // ------------------------------------------------------------------ Wave A: schedule spine
        // Tick = 1 in-game hour, 24 ticks/day, hour = tick % 24 (GameClock.HourOf). ScheduleRules
        // reads these: Locked clockLockHour..wakeHour-1, Morning wakeHour..shopsOpenHour-1,
        // Day (shops open) shopsOpenHour..shopsCloseHour-1, Dusk (warehouse open)
        // warehouseOpenHour..curfewHour-1, Curfew curfewHour..clockLockHour-1 (wrapping midnight).
        public int shopsOpenHour = 8;       // Day starts: shops open 08:00
        public int shopsCloseHour = 18;     // Day ends: shops close 18:00
        public int warehouseOpenHour = 18;  // Dusk starts: warehouse open 18:00
        public int curfewHour = 21;         // Curfew starts 21:00 (until clockLockHour)
        public int clockLockHour = 4;       // Clock locks 04:00 (AdvanceTick refuses until wakeHour)
        public int wakeHour = 7;            // Morning starts / clock unlocks 07:00

        // ------------------------------------------------------------------ Wave A: stash, trash and site care
        public int stashCapacityRoom = 12;       // product units a room stash holds
        public int stashCapacityLocker = 24;     // product units a locker stash holds
        public int stashCapacityTrunk = 40;      // product units a trunk stash holds
        public int stashCapacityWarehouse = 200; // product units a warehouse stash holds
        public int trashCashPerBag = 4;          // dirty cash per bag of site waste collected
        public int wasteCapPerSite = 50;         // max bags of waste one site accumulates
        public int careMax = 100;                // site care at waste 0
        public int carePenaltyPerWaste = 2;      // care lost per bag: care = clamp(careMax - waste * penalty, 0, careMax)

        // ------------------------------------------------------------------ Wave A2: tactile multi-stage production
        // ProductionSlot + CultivationRules (bud, shroom) + CookRules (elixir, block). Ticks grow
        // progressTicks up to productionStageTicks; manual station steps (ApplyManualStage with a
        // 0.-1 quality clamped to [slotQualityMin, slotQualityMax]) multiply slot.purity and
        // advance the stage; autoStages advances a stage when the site's labLevel reaches
        // ProductionLines.AutoStageLabRequired (stage 0-1: L1, stage 2: L2, stage 3: L3).
        public int productionStageTicks = 8;            // ticks of growth per stage
        public int productionMaxSlotsPerSite = 3;       // slots one production site can hold
        public int productionHarvestUnits = 4;          // product units added per harvest
        public float productionSlotQualityMin = 0.85f;  // manual station multiplier clamp low
        public float productionSlotQualityMax = 1.10f;  // manual station multiplier clamp high
        public float productionPurityMin = 0.5f;        // slot purity clamp low
        public float productionPurityMax = 1.5f;        // slot purity clamp high
        public int productionMoistureDefault = 50;      // moisture at slot start / next cycle
        public int productionTemperatureDefault = 50;   // temperature at slot start / next cycle
        public int productionAmbientTemperature = 20;   // temperature drifts 1/tick toward this
        public int productionMoistureDriftPerTick = 1;  // moisture loses this each active tick
        public int productionTendStep = 12;             // water/mist/heat/cool/vent adjustment
        public int productionMoistureStallBelow = 30;   // growth stalls below this moisture
        public int productionMoistureRotAbove = 90;     // purity x productionRotPurityMult above this moisture
        public float productionRotPurityMult = 0.95f;   // rot penalty per active tick above the moisture cap
        public int productionTemperatureStallBelow = 18; // growth stalls below this temperature

        // ------------------------------------------------------------------ Wave B: mutation chains
        // MixCalculator applies a MutationRuleData to the dominant effect (step 1), then may chain
        // a second rule onto the mutated effect (step 2) when the batch quality reaches
        // mutationChainMinPurity; never more than mutationMaxChainDepth steps. crazeWeight sums.
        public int mutationMaxChainDepth = 2;          // max mutation steps per batch (0/1 = no chaining)
        public float mutationChainMinPurity = 1.10f;   // quality gate for step 2+ (110% = 1.10)

        // ------------------------------------------------------------------ Wave B: phone deals (DealRules)
        // Day rollover: expired offers are removed, then dealOffersPerDay offers are generated per
        // owned scheme city (a city where the player owns a front with BusinessData.scheme != None,
        // product from that scheme's catalog products or the city crate). Accept -> pending deal;
        // complete within dealDeadlineTicks pays qty + dealCourtesyBonusUnits units x unitPrice;
        // a completion during Curfew adds dealCurfewBonusPercent; unitPrice = baseValue x market
        // modifier x respect band (dealPriceBandMin..dealPriceBandMax) x regular bonus.
        public int dealOffersPerDay = 3;               // offers generated per owned scheme city per day
        public int dealOfferLifetimeTicks = 12;        // offer expiresTick = createdTick + this
        public int dealDeadlineTicks = 8;              // pending deadlineTick = acceptedTick + this
        public int dealQtyMin = 1;                     // offer qty range low
        public int dealQtyMax = 4;                     // offer qty range high
        public float dealPriceBandMin = 0.85f;         // respect band low (0 Respect)
        public float dealPriceBandMax = 1.15f;         // respect band high (respectMax)
        public int dealRegularBonusPercent = 10;       // +% unitPrice when a city regular's favourite matches
        public int dealCurfewBonusPercent = 10;        // +% paid when completed during Curfew
        public int dealCourtesyBonusUnits = 1;         // extra units paid when completed on time
        public int dealOfferCap = 24;                  // max open offers kept in PlayerProgress.dealOffers

        // ------------------------------------------------------------------ Wave B: customer preferences & regulars
        // CityState.preferences holds one ProductPreference per catalog product: weight is
        // preferenceDefaultWeight, or preferenceHomeSchemeWeight when the product's scheme matches
        // the city's featured scheme (first non-None scheme among its sites' business kinds).
        // Selling a product with weight > 1 adds preferenceSaleBonusPercent to the price.
        // PlayerProgress.regulars (cap regularCap) are created/raised when a sale (or deal) matches
        // a regular's favourite product or effect: +regularDependencePerSale (+both when product
        // AND effect match); -regularDependenceDecay per day; hooked at regularHookedAt; demanding
        // at regularDemandingAt (a demanding regular's match adds regularDemandingTipPercent to
        // the sale and clears demanding).
        public int regularCap = 64;                    // max RegularState entries
        public int regularDependencePerSale = 4;       // dependence gain: product OR effect match
        public int regularDependencePerSaleBoth = 8;   // dependence gain: product AND effect match
        public int regularDependenceDecay = 1;         // dependence lost per day
        public int regularHookedAt = 60;               // RegularHooked event threshold
        public int regularDemandingAt = 70;            // becomes demanding at/above this dependence
        public int regularDemandingTipPercent = 20;    // +% sale price when serving a demanding regular
        public float preferenceDefaultWeight = 1f;     // ProductPreference weight for non-featured products
        public float preferenceHomeSchemeWeight = 1.25f; // weight for products of the city's featured scheme
        public int preferenceSaleBonusPercent = 10;    // +% sale price for a product with weight > 1

        // ------------------------------------------------------------------ Wave C: staff automation (StaffRules)
        // Three roles on the same verbs the player uses: botanist (production site: starts slots,
        // applies manual stages at BotanistQuality, harvests ready slots), handler (site: starts
        // slots, collects trash, deposits stock into a city stash), dealer (city: sells from the
        // crate each day at DealRules.UnitPrice + preferred tip; may be robbed or arrested).
        // StaffMember.skill is rolled at hire in staffSkillMin..staffSkillMax.
        public int staffCap = 8;                        // max active staff members
        public int staffHiringFeeBotanist = 150;        // clean dollars, one-off at hire
        public int staffHiringFeeHandler = 120;         // clean dollars
        public int staffHiringFeeDealer = 100;          // clean dollars
        public int staffWageBotanist = 10;              // clean dollars per day
        public int staffWageHandler = 8;                // clean dollars per day
        public int staffWageDealer = 12;                // clean dollars per day
        public int staffQuitAfterUnpaidDays = 3;        // consecutive unpaid days before quitting
        public float staffSkillMin = 0.80f;             // hire skill range low
        public float staffSkillMax = 1.10f;             // hire skill range high
        public float staffBotanistStageQuality = 0.95f; // fallback botanist stage quality when skill is unset
        public float staffStageQualityMin = 0.85f;      // botanist stage quality clamp low
        public float staffStageQualityMax = 1.10f;      // botanist stage quality clamp high
        public int staffHandlerMovesPerTick = 1;        // units a handler deposits into a stash per tick
        public int staffDealerUnitsPerDay = 4;          // dealer sale size per day
        public int staffDealerRobbedChancePerMille = 20;  // robbery roll per dealer sale day
        public int staffDealerArrestedChancePerMille = 10; // arrest roll per dealer sale day
        public int staffDealerHeatPerDay = 1;           // Heat added in the dealer city per sale day
        public int staffDealerArrestHeat = 5;           // Heat added in the dealer city on arrest
        public int staffDealerArrestDays = 2;           // days a dealer is inactive after arrest
        public float staffDealerRobDirtyFraction = 0.20f; // robbery takes this fraction of dirty cash ...
        public int staffDealerRobDirtyCap = 100;        // ... capped at this many dirty dollars

        // ------------------------------------------------------------------ Wave D: inventory, containers & packaging
        // Hotbar-only carry: PlayerProgress.bottles is the carried inventory, one BottleStock stack
        // per slot, max hotbarSlots slots, each stack at most itemStackLimit pack units (loose
        // stack = up to 20 units; jar stack = up to 100 units; brick stack = up to 400 units).
        // Stack keys are strict: product + recipe + resolved effect + quality + package tier.
        // World containers (ContainerState) take their slot counts from the containerSlots* values.
        public int hotbarSlots = 8;              // carried slots (<= 0 = legacy slot-less mode: playerBottleCap applies as the total pack cap)
        public int itemStackLimit = 20;          // pack units per slot / stack
        public int containerSlotsRackSmall = 6;  // rack tier 1 slots
        public int containerSlotsRackMedium = 12; // rack tier 2 slots (default rack)
        public int containerSlotsRackLarge = 20; // rack tier 3 slots
        public int containerSlotsSafe = 8;       // safe slots
        public int containerSlotsTrunk = 16;     // vehicle trunk slots
        public int containerSlotsDealer = 5;     // dealer pouch slots
        public int containerSlotsPallet = 20;    // delivery pallet slots
        public int packJarMinLabLevel = 1;       // city labLevel needed before jars can be packed (bricks need a block-line press room)

        // ------------------------------------------------------------------ Wave E: law enforcement & wanted escalation
        // InvestigationRules: suspicion (investigationHeat 0..100, separate from city Heat) grows
        // by curfewSuspicionPerTick on every curfew tick while not jailed and decays
        // suspicionDecayPerDay at the day rollover unless wanted / wanted_dead_or_alive /
        // under_arrest. State thresholds: investigatingThreshold (suspicion) or copsHeatThreshold
        // (city Heat) -> investigating; arrestSuspicionThreshold -> under_arrest (jail
        // friskJailTicks, suspicion reset arrestSuspicionReset); wantedHeatFloor -> wanted
        // (wantedUntilTick = tick + wantedDurationTicks); assaultLethalHeat -> wanted_dead_or_alive.
        // Wanted clears (evaded) at wantedUntilTick when city Heat < wantedClearHeat;
        // wanted_dead_or_alive downgrades when city Heat < wantedDeadOrAliveClearHeat.
        // Frisk: contraband units across hotbar + trunks >= friskContrabandUnitsThreshold ->
        // caught; friskConfiscateFraction of every stack; fine friskFinePercent of dirty cash
        // capped at friskFineCap; resistance escalates (friskResistEscalates) with assaultShoveHeat.
        public int curfewSuspicionPerTick = 2;        // suspicion added per curfew tick while not jailed
        public int suspicionDecayPerDay = 5;          // suspicion lost per day when not wanted / arrested
        public int investigatingThreshold = 25;       // suspicion -> investigating
        public int arrestSuspicionThreshold = 60;     // suspicion -> under_arrest
        public int arrestSuspicionReset = 10;         // suspicion after an arrest / frisk catch
        public int friskContrabandUnitsThreshold = 1; // contraband units that turn a frisk into a catch
        public float friskConfiscateFraction = 1f;    // fraction of each hotbar / trunk stack confiscated
        public int friskFinePercent = 20;             // fine as % of dirty cash on a catch
        public int friskFineCap = 250;                // fine cap in dirty dollars
        public int friskJailTicks = 8;                // jail sentence on a catch / arrest
        public bool friskResistEscalates = true;      // resisting a frisk escalates to wanted instead of a search
        public int assaultShoveHeat = 10;             // Heat added for shoving an officer (non-lethal assault / resist)
        public int assaultLethalHeatGain = 25;        // Heat added for lethal assault
        public int assaultLethalHeat = 80;            // city Heat that turns wanted into wanted_dead_or_alive
        public int wantedHeatFloor = 60;              // city Heat that escalates investigating / arrested -> wanted
        public int wantedClearHeat = 40;              // city Heat below this lets a wanted warrant expire
        public int wantedDeadOrAliveClearHeat = 79;   // city Heat below this downgrades wanted_dead_or_alive to wanted
        public int wantedDurationTicks = 24;          // wantedUntilTick = tick + this

        // ------------------------------------------------------------------ Wave F: bank
        // BankRules / GameManager.TryBankDeposit / TryBankWithdraw. bankBalance holds clean money
        // (dirty never enters the bank); at the day rollover the bank pays
        // InterestPerDay = bankBalance < bankInterestMinBalance ? 0 : min(bankInterestCapPerDay,
        // floor(bankBalance * bankInterestPerMille / 1000)). 5 per mille/day = 0.5%/day (~20%/yr
        // at 30-day months), capped at $250/day (reached at a $50k balance) so a large bank cannot
        // snowball; 0 per mille or 0 cap disables interest.
        public int bankInterestPerMille = 5;          // 0.5% per day on the bank balance
        public int bankInterestMinBalance = 100;      // no interest under this balance
        public int bankInterestCapPerDay = 250;       // anti-snowball cap on the daily interest

        // ------------------------------------------------------------------ System 9 (T-01): vehicles
        // VehicleRules / GameManager.TryRefuel / TryFillUp / TryDrive. Fuel is an integer 0..
        // vehicleTankCapacity. Auto-drive replaces the travel ticks with max(1, travelTicks /
        // vehicleDriveTickDivisor) and burns vehicleFuelPerDriveTick fuel per drive tick. One
        // fill-up adds up to vehicleRefuelUnits fuel for vehicleRefuelCost clean dollars (cost is
        // pro-rated: ceil(units x cost / units)). A dry tank refuses the drive
        // ("Out of fuel — the tank is dry."). CheckpointInterrupt rolls per mille for a hook.
        public int vehicleTankCapacity = 100;          // fuel scale 0..100
        public int vehicleFuelStart = 60;             // starting car fuel when the VehicleData.fuelStart is <= 0
        public int vehicleFuelPerDriveTick = 5;       // fuel burned per auto-drive tick
        public int vehicleDriveTickDivisor = 2;       // auto-drive ticks = max(1, travelTicks / divisor)
        public int vehicleRefuelUnits = 50;           // one fill-up (VehicleData-independent)
        public int vehicleRefuelCost = 40;            // clean dollars per fill-up of vehicleRefuelUnits ("Fill up — $40")
        public int vehicleCheckpointInterruptPerMille = 150; // per-mille chance a drive rolls a checkpoint interrupt

        // ------------------------------------------------------------------ Phase 3 (v13): Return track & contacts
        // ReturnTrackRules.Refresh (Charter & Evidence Board triggers) and ContactRules.Refresh
        // (bond memory 3). See Rules/ReturnTrackRules.cs and Rules/ContactRules.cs.
        public int returnHeadRespect = 60;           // head_1 (O'Kane) stands when her city is held and Respect >= this
        public int returnBondMemoryRespect = 60;     // bond memory 3 (the truth) once the bond's city is held and Respect >= this
        public int returnProofEvidenceCount = 3;     // proof_exhibit_14 once the case file holds this many evidences
        public int returnProofStoryletCount = 5;     // proof_yvette_tape once this many storylets were resolved

        /// <summary>Fresh copy of the defaults (used by tests and by the Unity asset wrapper).</summary>
        public BalanceConfig Clone()
        {
            return new BalanceConfig
            {
                ticksPerHour = ticksPerHour,
                hoursPerDay = hoursPerDay,
                secondsPerTickReal = secondsPerTickReal,
                dayStartHour = dayStartHour,
                nightStartHour = nightStartHour,
                sleepWakeHour = sleepWakeHour,
                travelTicks = travelTicks,
                offlineCatchUpCapTicks = offlineCatchUpCapTicks,
                weekLengthDays = weekLengthDays,
                tributeDueDay = tributeDueDay,
                tributeDueHour = tributeDueHour,
                startDay = startDay,
                startHour = startHour,
                startingCityId = startingCityId,
                captureControlPercent = captureControlPercent,
                maxEventLogEntries = maxEventLogEntries,
                maxTicksPerFrameGuard = maxTicksPerFrameGuard,
                startingCleanCash = startingCleanCash,
                startingDirtyCash = startingDirtyCash,
                dirtyCap = dirtyCap,
                maxIngredientsPerBottle = maxIngredientsPerBottle,
                shakeQualityLow = shakeQualityLow,
                shakeQualityStandard = shakeQualityStandard,
                shakeQualityHigh = shakeQualityHigh,
                shakeQualitySnapTolerance = shakeQualitySnapTolerance,
                dayPhaseMultiplier = dayPhaseMultiplier,
                nightPhaseMultiplier = nightPhaseMultiplier,
                customerBudgetMin = customerBudgetMin,
                customerBudgetMax = customerBudgetMax,
                nightCustomerBudgetMultiplier = nightCustomerBudgetMultiplier,
                stockpileCapDays = stockpileCapDays,
                playerBottleCap = playerBottleCap,
                ingredientCapPerKind = ingredientCapPerKind,
                heatMaxIncomePenalty = heatMaxIncomePenalty,
                baseTribute = baseTribute,
                tributeCityScaling = tributeCityScaling,
                tributeWeeklyEscalation = tributeWeeklyEscalation,
                tributesToWin = tributesToWin,
                strikeHeat = strikeHeat,
                strikeAggressionBump = strikeAggressionBump,
                tributeDecisionLeadTicks = tributeDecisionLeadTicks,
                tributeStallGraceTicks = tributeStallGraceTicks,
                tributeStallRespectPenalty = tributeStallRespectPenalty,
                tributeStallHeatPenalty = tributeStallHeatPenalty,
                strikesBeforeLoss = strikesBeforeLoss,
                startRespect = startRespect,
                respectMin = respectMin,
                respectMax = respectMax,
                startHeat = startHeat,
                heatMin = heatMin,
                heatMax = heatMax,
                heatDecayPerDay = heatDecayPerDay,
                heatOnIntimidate = heatOnIntimidate,
                heatOnIntimidateMin = heatOnIntimidateMin,
                heatOnIntimidateMax = heatOnIntimidateMax,
                randomizeIntimidateHeat = randomizeIntimidateHeat,
                copsHeatThreshold = copsHeatThreshold,
                nightCopsAtThreshold = nightCopsAtThreshold,
                copStopHeatThreshold = copStopHeatThreshold,
                copStopFineDirtyFraction = copStopFineDirtyFraction,
                copStopHeatRelief = copStopHeatRelief,
                wantedTwoStarHeat = wantedTwoStarHeat,
                jailTicks = jailTicks,
                jailHeatRelief = jailHeatRelief,
                startUnrest = startUnrest,
                unrestMin = unrestMin,
                unrestMax = unrestMax,
                unrestDriftPerDay = unrestDriftPerDay,
                unrestHeatThreshold = unrestHeatThreshold,
                darleneCharmThreshold = darleneCharmThreshold,
                darleneCutInCost = darleneCutInCost,
                randyCharmThreshold = randyCharmThreshold,
                randyCutInCost = randyCutInCost,
                randyIntimidateDiscount = randyIntimidateDiscount,
                rivalStatMax = rivalStatMax,
                rivalStatReference = rivalStatReference,
                rivalExpansionBaseChancePerMille = rivalExpansionBaseChancePerMille,
                siteIntegrityRegenPerDay = siteIntegrityRegenPerDay,
                rivalRaidMinDamage = rivalRaidMinDamage,
                rivalRaidMaxDamage = rivalRaidMaxDamage,
                rivalRaidIntervalDays = rivalRaidIntervalDays,
                rivalRaidMinThreat = rivalRaidMinThreat,
                rivalRaidIntegrityLoss = rivalRaidIntegrityLoss,
                rivalRaidCashCap = rivalRaidCashCap,
                rivalRaidCashFraction = rivalRaidCashFraction,
                crewStartLoyalty = crewStartLoyalty,
                crewLoyaltyMin = crewLoyaltyMin,
                crewLoyaltyMax = crewLoyaltyMax,
                crewPaidLoyaltyGain = crewPaidLoyaltyGain,
                crewUnpaidLoyaltyPenalty = crewUnpaidLoyaltyPenalty,
                crewLowLoyaltyThreshold = crewLowLoyaltyThreshold,
                crewLowLoyaltyOutputPercent = crewLowLoyaltyOutputPercent,
                crewQuitLoyalty = crewQuitLoyalty,
                crewDefaultWagePerDay = crewDefaultWagePerDay,
                xpFirstSaleNewRecipe = xpFirstSaleNewRecipe,
                xpPerSale = xpPerSale,
                xpBusinessTakeover = xpBusinessTakeover,
                xpFirstCityCapture = xpFirstCityCapture,
                xpTributeHit = xpTributeHit,
                xpShellFormed = xpShellFormed,
                xpSitDownTribute = xpSitDownTribute,
                xpQuestClaimed = xpQuestClaimed,
                labMaxLevel = labMaxLevel,
                labUpgradeCosts = new List<int>(labUpgradeCosts),
                labQualityBonusPerLevel = labQualityBonusPerLevel,
                labQualityBonusCap = labQualityBonusCap,
                auditHeatMax = auditHeatMax,
                auditHeatPerDirtyFront = auditHeatPerDirtyFront,
                auditHeatDirtyDivisor = auditHeatDirtyDivisor,
                auditDecayPerDay = auditDecayPerDay,
                auditNoticeThreshold = auditNoticeThreshold,
                auditWarningThreshold = auditWarningThreshold,
                auditAuditThreshold = auditAuditThreshold,
                auditForensicSeizeFraction = auditForensicSeizeFraction,
                auditJudgeFavorReduction = auditJudgeFavorReduction,
                auditForensicResetHeat = auditForensicResetHeat,
                auditUndercoverGain = auditUndercoverGain,
                undercoverChancePerMille = undercoverChancePerMille,
                undercoverDurationTicks = undercoverDurationTicks,
                wiretapCost = wiretapCost,
                wiretapDurationTicks = wiretapDurationTicks,
                wiretapInspectionReduction = wiretapInspectionReduction,
                lieutenantStartMorale = lieutenantStartMorale,
                lieutenantStartLoyalty = lieutenantStartLoyalty,
                lieutenantMaxActive = lieutenantMaxActive,
                lieutenantWageBookkeeper = lieutenantWageBookkeeper,
                lieutenantWageEnforcer = lieutenantWageEnforcer,
                lieutenantWageConnector = lieutenantWageConnector,
                lieutenantWageChemist = lieutenantWageChemist,
                lieutenantWageDriver = lieutenantWageDriver,
                lieutenantWageMuscle = lieutenantWageMuscle,
                lieutenantPaidMoraleGain = lieutenantPaidMoraleGain,
                lieutenantPaidLoyaltyGain = lieutenantPaidLoyaltyGain,
                lieutenantPaidGrudgeRelief = lieutenantPaidGrudgeRelief,
                lieutenantUnpaidMoralePenalty = lieutenantUnpaidMoralePenalty,
                lieutenantUnpaidLoyaltyPenalty = lieutenantUnpaidLoyaltyPenalty,
                lieutenantUnpaidGrudgeGain = lieutenantUnpaidGrudgeGain,
                lieutenantLowMoraleThreshold = lieutenantLowMoraleThreshold,
                lieutenantBetrayalChancePerMille = lieutenantBetrayalChancePerMille,
                lieutenantQuitChancePerMille = lieutenantQuitChancePerMille,
                lieutenantBetrayalDirtyCap = lieutenantBetrayalDirtyCap,
                lieutenantBetrayalDirtyFraction = lieutenantBetrayalDirtyFraction,
                lieutenantBetrayalUnits = lieutenantBetrayalUnits,
                lieutenantBetrayalIntegrityLoss = lieutenantBetrayalIntegrityLoss,
                lieutenantConnectorSaleBonusPercent = lieutenantConnectorSaleBonusPercent,
                lieutenantEnforcerRaidReduction = lieutenantEnforcerRaidReduction,
                lieutenantMuscleRaidReduction = lieutenantMuscleRaidReduction,
                lieutenantChemistQualityBonus = lieutenantChemistQualityBonus,
                lieutenantDriverRiskReduction = lieutenantDriverRiskReduction,
                lieutenantBookkeeperLaunderPercent = lieutenantBookkeeperLaunderPercent,
                lieutenantRosterSeed = lieutenantRosterSeed,
                legendThreshold = legendThreshold,
                legendValueMultiplier = legendValueMultiplier,
                maxLegendQuality = maxLegendQuality,
                marketMaxStep = marketMaxStep,
                marketMinModifier = marketMinModifier,
                marketMaxModifier = marketMaxModifier,
                marketMeanReversion = marketMeanReversion,
                convoyInterceptLossFraction = convoyInterceptLossFraction,
                weighStationRiskPerCheck = weighStationRiskPerCheck,
                weighStationInspectionChance = weighStationInspectionChance,
                weighStationFine = weighStationFine,
                pillarBribeCost = pillarBribeCost,
                pillarBribeFavorGain = pillarBribeFavorGain,
                pillarBribeCooldownTicks = pillarBribeCooldownTicks,
                pillarFavorThreshold = pillarFavorThreshold,
                pillarFavorMax = pillarFavorMax,
                sheriffFavorHeatDecayBonus = sheriffFavorHeatDecayBonus,
                judgeFavorJailReduction = judgeFavorJailReduction,
                mayorFavorIncomePercent = mayorFavorIncomePercent,
                unionFavorYieldPercent = unionFavorYieldPercent,
                districtControlStepPerDay = districtControlStepPerDay,
                districtControlCaptureThreshold = districtControlCaptureThreshold,
                crisisIntervalDays = crisisIntervalDays,
                nemesisStartGrudge = nemesisStartGrudge,
                nemesisStartStanding = nemesisStartStanding,
                nemesisDailyGrudgeGain = nemesisDailyGrudgeGain,
                nemesisGrudgeKeeperMultiplier = nemesisGrudgeKeeperMultiplier,
                nemesisSkimPercent = nemesisSkimPercent,
                nemesisSnitchHeatPerDay = nemesisSnitchHeatPerDay,
                nemesisSnitchAuditPerDay = nemesisSnitchAuditPerDay,
                nemesisSnitchEvidenceChancePerMille = nemesisSnitchEvidenceChancePerMille,
                nemesisCoupProgressPerDay = nemesisCoupProgressPerDay,
                nemesisCoupProgressAt = nemesisCoupProgressAt,
                nemesisCoupIntegrityLoss = nemesisCoupIntegrityLoss,
                nemesisKingmakerBonusPerDay = nemesisKingmakerBonusPerDay,
                nemesisKingmakerBonusCap = nemesisKingmakerBonusCap,
                nemesisStrikeBaseChancePerMille = nemesisStrikeBaseChancePerMille,
                nemesisColdBloodedStrikeReduction = nemesisColdBloodedStrikeReduction,
                nemesisStrikeDirtyCost = nemesisStrikeDirtyCost,
                nemesisStrikeHeatCost = nemesisStrikeHeatCost,
                nemesisStrikeGrudgeGain = nemesisStrikeGrudgeGain,
                nemesisDefeatDirtyReward = nemesisDefeatDirtyReward,
                nemesisDefeatRespectReward = nemesisDefeatRespectReward,
                sitDownRounds = sitDownRounds,
                sitDownStartLeverage = sitDownStartLeverage,
                sitDownLeverageWin = sitDownLeverageWin,
                sitDownThreatenSuccessPerMille = sitDownThreatenSuccessPerMille,
                sitDownTributeDirty = sitDownTributeDirty,
                sitDownTruceTicks = sitDownTruceTicks,
                sitDownTributeCooldownTicks = sitDownTributeCooldownTicks,
                sitDownTruceAcceptPerMille = sitDownTruceAcceptPerMille,
                sitDownBreakdownGrudge = sitDownBreakdownGrudge,
                sitDownStandingStep = sitDownStandingStep,
                sitDownTruceGrudgeRelief = sitDownTruceGrudgeRelief,
                shellSetupCosts = new List<int>(shellSetupCosts),
                shellDailyCapacities = new List<int>(shellDailyCapacities),
                shellAuditRiskPerMille = new List<int>(shellAuditRiskPerMille),
                shellAuditSeizeFraction = shellAuditSeizeFraction,
                shellAuditHeatReduction = shellAuditHeatReduction,
                lawTierViceThreatThreshold = lawTierViceThreatThreshold,
                lawTierBeatHeatDecayBonus = lawTierBeatHeatDecayBonus,
                lawTierViceRaidIntegrityLoss = lawTierViceRaidIntegrityLoss,
                lawTierTrooperConvoyRiskBonus = lawTierTrooperConvoyRiskBonus,
                lawTierTrooperInspectionBonus = lawTierTrooperInspectionBonus,
                lawTierRicoIntervalDays = lawTierRicoIntervalDays,
                lawTierRicoSeizureFraction = lawTierRicoSeizureFraction,
                lawTierRicoCaseWeight = lawTierRicoCaseWeight,
                evidenceWeights = new List<int>(evidenceWeights),
                evidenceDismissCostClean = evidenceDismissCostClean,
                evidenceDismissCostJudgeFriendly = evidenceDismissCostJudgeFriendly,
                caseWeightFallThreshold = caseWeightFallThreshold,
                endingGhostDirtyCash = endingGhostDirtyCash,
                endingKingpinShells = endingKingpinShells,
                endingKingpinLaunderTotal = endingKingpinLaunderTotal,
                levelXpThresholds = new List<int>(levelXpThresholds),
                boonMinigameWindowMult = boonMinigameWindowMult,
                boonClickSortWindowMult = boonClickSortWindowMult,
                boonQualityMult = boonQualityMult,
                boonDaySalesMult = boonDaySalesMult,
                boonNightSalesMult = boonNightSalesMult,
                boonAllSalesMult = boonAllSalesMult,
                boonHomeProductSalesMult = boonHomeProductSalesMult,
                boonNewRecipeValueMult = boonNewRecipeValueMult,
                boonSiteBuyDiscount = boonSiteBuyDiscount,
                boonBribeDiscount = boonBribeDiscount,
                boonRespectGainMult = boonRespectGainMult,
                boonCharmGateMult = boonCharmGateMult,
                boonCharmGateRung = boonCharmGateRung,
                boonHouseIncomeMult = boonHouseIncomeMult,
                boonConvoyRiskMult = boonConvoyRiskMult,
                boonTravelTicksDelta = boonTravelTicksDelta,
                boonFirstBatchQualitySteps = boonFirstBatchQualitySteps,
                boonStartCash = boonStartCash,
                boonStartRespect = boonStartRespect,
                boonStartRespectMajor = boonStartRespectMajor,
                boonStartRespectMinor = boonStartRespectMinor,
                boonStartHeat = boonStartHeat,
                boonStartBottles = boonStartBottles,
                boonStartCrateBottles = boonStartCrateBottles,
                boonStartIngredientCount = boonStartIngredientCount,
                boonFreeMinigameRetries = boonFreeMinigameRetries,
                boonFreeLabUpgrade = boonFreeLabUpgrade,
                shopsOpenHour = shopsOpenHour,
                shopsCloseHour = shopsCloseHour,
                warehouseOpenHour = warehouseOpenHour,
                curfewHour = curfewHour,
                clockLockHour = clockLockHour,
                wakeHour = wakeHour,
                stashCapacityRoom = stashCapacityRoom,
                stashCapacityLocker = stashCapacityLocker,
                stashCapacityTrunk = stashCapacityTrunk,
                stashCapacityWarehouse = stashCapacityWarehouse,
                trashCashPerBag = trashCashPerBag,
                wasteCapPerSite = wasteCapPerSite,
                careMax = careMax,
                carePenaltyPerWaste = carePenaltyPerWaste,
                productionStageTicks = productionStageTicks,
                productionMaxSlotsPerSite = productionMaxSlotsPerSite,
                productionHarvestUnits = productionHarvestUnits,
                productionSlotQualityMin = productionSlotQualityMin,
                productionSlotQualityMax = productionSlotQualityMax,
                productionPurityMin = productionPurityMin,
                productionPurityMax = productionPurityMax,
                productionMoistureDefault = productionMoistureDefault,
                productionTemperatureDefault = productionTemperatureDefault,
                productionAmbientTemperature = productionAmbientTemperature,
                productionMoistureDriftPerTick = productionMoistureDriftPerTick,
                productionTendStep = productionTendStep,
                productionMoistureStallBelow = productionMoistureStallBelow,
                productionMoistureRotAbove = productionMoistureRotAbove,
                productionRotPurityMult = productionRotPurityMult,
                productionTemperatureStallBelow = productionTemperatureStallBelow,
                mutationMaxChainDepth = mutationMaxChainDepth,
                mutationChainMinPurity = mutationChainMinPurity,
                dealOffersPerDay = dealOffersPerDay,
                dealOfferLifetimeTicks = dealOfferLifetimeTicks,
                dealDeadlineTicks = dealDeadlineTicks,
                dealQtyMin = dealQtyMin,
                dealQtyMax = dealQtyMax,
                dealPriceBandMin = dealPriceBandMin,
                dealPriceBandMax = dealPriceBandMax,
                dealRegularBonusPercent = dealRegularBonusPercent,
                dealCurfewBonusPercent = dealCurfewBonusPercent,
                dealCourtesyBonusUnits = dealCourtesyBonusUnits,
                dealOfferCap = dealOfferCap,
                regularCap = regularCap,
                regularDependencePerSale = regularDependencePerSale,
                regularDependencePerSaleBoth = regularDependencePerSaleBoth,
                regularDependenceDecay = regularDependenceDecay,
                regularHookedAt = regularHookedAt,
                regularDemandingAt = regularDemandingAt,
                regularDemandingTipPercent = regularDemandingTipPercent,
                preferenceDefaultWeight = preferenceDefaultWeight,
                preferenceHomeSchemeWeight = preferenceHomeSchemeWeight,
                preferenceSaleBonusPercent = preferenceSaleBonusPercent,
                staffCap = staffCap,
                staffHiringFeeBotanist = staffHiringFeeBotanist,
                staffHiringFeeHandler = staffHiringFeeHandler,
                staffHiringFeeDealer = staffHiringFeeDealer,
                staffWageBotanist = staffWageBotanist,
                staffWageHandler = staffWageHandler,
                staffWageDealer = staffWageDealer,
                staffQuitAfterUnpaidDays = staffQuitAfterUnpaidDays,
                staffSkillMin = staffSkillMin,
                staffSkillMax = staffSkillMax,
                staffBotanistStageQuality = staffBotanistStageQuality,
                staffStageQualityMin = staffStageQualityMin,
                staffStageQualityMax = staffStageQualityMax,
                staffHandlerMovesPerTick = staffHandlerMovesPerTick,
                staffDealerUnitsPerDay = staffDealerUnitsPerDay,
                staffDealerRobbedChancePerMille = staffDealerRobbedChancePerMille,
                staffDealerArrestedChancePerMille = staffDealerArrestedChancePerMille,
                staffDealerHeatPerDay = staffDealerHeatPerDay,
                staffDealerArrestHeat = staffDealerArrestHeat,
                staffDealerArrestDays = staffDealerArrestDays,
                staffDealerRobDirtyFraction = staffDealerRobDirtyFraction,
                staffDealerRobDirtyCap = staffDealerRobDirtyCap,
                hotbarSlots = hotbarSlots,
                itemStackLimit = itemStackLimit,
                containerSlotsRackSmall = containerSlotsRackSmall,
                containerSlotsRackMedium = containerSlotsRackMedium,
                containerSlotsRackLarge = containerSlotsRackLarge,
                containerSlotsSafe = containerSlotsSafe,
                containerSlotsTrunk = containerSlotsTrunk,
                containerSlotsDealer = containerSlotsDealer,
                containerSlotsPallet = containerSlotsPallet,
                packJarMinLabLevel = packJarMinLabLevel,
                curfewSuspicionPerTick = curfewSuspicionPerTick,
                suspicionDecayPerDay = suspicionDecayPerDay,
                investigatingThreshold = investigatingThreshold,
                arrestSuspicionThreshold = arrestSuspicionThreshold,
                arrestSuspicionReset = arrestSuspicionReset,
                friskContrabandUnitsThreshold = friskContrabandUnitsThreshold,
                friskConfiscateFraction = friskConfiscateFraction,
                friskFinePercent = friskFinePercent,
                friskFineCap = friskFineCap,
                friskJailTicks = friskJailTicks,
                friskResistEscalates = friskResistEscalates,
                assaultShoveHeat = assaultShoveHeat,
                assaultLethalHeatGain = assaultLethalHeatGain,
                assaultLethalHeat = assaultLethalHeat,
                wantedHeatFloor = wantedHeatFloor,
                wantedClearHeat = wantedClearHeat,
                wantedDeadOrAliveClearHeat = wantedDeadOrAliveClearHeat,
                wantedDurationTicks = wantedDurationTicks,
                bankInterestPerMille = bankInterestPerMille,
                bankInterestMinBalance = bankInterestMinBalance,
                bankInterestCapPerDay = bankInterestCapPerDay,
                vehicleTankCapacity = vehicleTankCapacity,
                vehicleFuelStart = vehicleFuelStart,
                vehicleFuelPerDriveTick = vehicleFuelPerDriveTick,
                vehicleDriveTickDivisor = vehicleDriveTickDivisor,
                vehicleRefuelUnits = vehicleRefuelUnits,
                vehicleRefuelCost = vehicleRefuelCost,
                vehicleCheckpointInterruptPerMille = vehicleCheckpointInterruptPerMille,
                returnHeadRespect = returnHeadRespect,
                returnBondMemoryRespect = returnBondMemoryRespect,
                returnProofEvidenceCount = returnProofEvidenceCount,
                returnProofStoryletCount = returnProofStoryletCount
            };
        }
    }
}
