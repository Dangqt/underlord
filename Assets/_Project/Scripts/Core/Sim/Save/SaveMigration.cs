using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Pure save schema migration + normalisation. Engine-free and unit-tested; the Unity adapter
    /// (engine serializer / file store) only moves strings to and from disk.
    ///
    /// Add a new case to the switch for every schemaVersion bump:
    ///   case 1: MigrateV1ToV2(state); break;
    /// Older saves are stepped forward until they reach CurrentVersion. A save from the future
    /// (schemaVersion &gt; CurrentVersion) is rejected with NotSupportedException.
    ///
    /// v3 (L8-L10): adds PlayerProgress.nemeses ([] — filled from WorldCatalog.nemeses by
    /// NemesisRules.EnsureRoster in GameManager.LoadGame), sitDown (new SitDownState),
    /// shells ([]), caseFile ([]), pendingStoryletId (""), storyletHistory ([]),
    /// crisesResolved (0), finaleComplete (false).
    ///
    /// v2 (L5-L7): adds BusinessState.labLevel (0), CityState.auditHeat (0), marketDemand ([]),
    /// districtTurf ([]), pillars (4 per city, seeded by CivicRules.EnsurePillars),
    /// undercoverUntilTick / wiretapUntilTick (0), PlayerProgress.lieutenants ([] — filled from
    /// LieutenantRules.GenerateRoster by GameManager.LoadGame), convoys ([]), quests ([] — filled
    /// by QuestRules.EnsureQuests in LoadGame), pendingCrisisId (""), unitsSold (0),
    /// totalDirtyEarned (0).
    /// </summary>
    public static class SaveMigration
    {
        public const int CurrentVersion = 13;

        /// <summary>Migrates the state in place to the current schema version and normalises it.</summary>
        public static WorldState Migrate(WorldState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (state.schemaVersion > CurrentVersion)
            {
                throw new NotSupportedException(
                    "Save schemaVersion " + state.schemaVersion.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                    " is newer than supported version " + CurrentVersion.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".");
            }

            switch (state.schemaVersion)
            {
                case 0:
                    MigrateV0ToV1(state);
                    MigrateV1ToV2(state);
                    MigrateV2ToV3(state);
                    MigrateV3ToV4(state);
                    MigrateV4ToV5(state);
                    MigrateV5ToV6(state);
                    MigrateV6ToV7(state);
                    MigrateV7ToV8(state);
                    MigrateV8ToV9(state);
                    MigrateV9ToV10(state);
                    MigrateV10ToV11(state);
                    MigrateV11ToV12(state);
                    MigrateV12ToV13(state);
                    break;
                case 1:
                    MigrateV1ToV2(state);
                    MigrateV2ToV3(state);
                    MigrateV3ToV4(state);
                    MigrateV4ToV5(state);
                    MigrateV5ToV6(state);
                    MigrateV6ToV7(state);
                    MigrateV7ToV8(state);
                    MigrateV8ToV9(state);
                    MigrateV9ToV10(state);
                    MigrateV10ToV11(state);
                    MigrateV11ToV12(state);
                    MigrateV12ToV13(state);
                    break;
                case 2:
                    MigrateV2ToV3(state);
                    MigrateV3ToV4(state);
                    MigrateV4ToV5(state);
                    MigrateV5ToV6(state);
                    MigrateV6ToV7(state);
                    MigrateV7ToV8(state);
                    MigrateV8ToV9(state);
                    MigrateV9ToV10(state);
                    MigrateV10ToV11(state);
                    MigrateV11ToV12(state);
                    MigrateV12ToV13(state);
                    break;
                case 3:
                    MigrateV3ToV4(state);
                    MigrateV4ToV5(state);
                    MigrateV5ToV6(state);
                    MigrateV6ToV7(state);
                    MigrateV7ToV8(state);
                    MigrateV8ToV9(state);
                    MigrateV9ToV10(state);
                    MigrateV10ToV11(state);
                    MigrateV11ToV12(state);
                    MigrateV12ToV13(state);
                    break;
                case 4:
                    MigrateV4ToV5(state);
                    MigrateV5ToV6(state);
                    MigrateV6ToV7(state);
                    MigrateV7ToV8(state);
                    MigrateV8ToV9(state);
                    MigrateV9ToV10(state);
                    MigrateV10ToV11(state);
                    MigrateV11ToV12(state);
                    MigrateV12ToV13(state);
                    break;
                case 5:
                    MigrateV5ToV6(state);
                    MigrateV6ToV7(state);
                    MigrateV7ToV8(state);
                    MigrateV8ToV9(state);
                    MigrateV9ToV10(state);
                    MigrateV10ToV11(state);
                    MigrateV11ToV12(state);
                    MigrateV12ToV13(state);
                    break;
                case 6:
                    MigrateV6ToV7(state);
                    MigrateV7ToV8(state);
                    MigrateV8ToV9(state);
                    MigrateV9ToV10(state);
                    MigrateV10ToV11(state);
                    MigrateV11ToV12(state);
                    MigrateV12ToV13(state);
                    break;
                case 7:
                    MigrateV7ToV8(state);
                    MigrateV8ToV9(state);
                    MigrateV9ToV10(state);
                    MigrateV10ToV11(state);
                    MigrateV11ToV12(state);
                    MigrateV12ToV13(state);
                    break;
                case 8:
                    MigrateV8ToV9(state);
                    MigrateV9ToV10(state);
                    MigrateV10ToV11(state);
                    MigrateV11ToV12(state);
                    MigrateV12ToV13(state);
                    break;
                case 9:
                    MigrateV9ToV10(state);
                    MigrateV10ToV11(state);
                    MigrateV11ToV12(state);
                    MigrateV12ToV13(state);
                    break;
                case 10:
                    MigrateV10ToV11(state);
                    MigrateV11ToV12(state);
                    MigrateV12ToV13(state);
                    break;
                case 11:
                    MigrateV11ToV12(state);
                    MigrateV12ToV13(state);
                    break;
                case 12:
                    MigrateV12ToV13(state);
                    break;
                case 13:
                    // Current version: nothing to migrate.
                    break;
                default:
                    throw new NotSupportedException(
                        "Save schemaVersion " + state.schemaVersion.ToString(System.Globalization.CultureInfo.InvariantCulture) + " is not supported.");
            }

            Normalise(state);
            return state;
        }

        /// <summary>
        /// v0 = pre-versioning prototype saves (no schemaVersion field, so the serializer leaves it 0):
        /// missing list/object fields, level possibly 0. Bring it up to v1.
        /// </summary>
        private static void MigrateV0ToV1(WorldState state)
        {
            if (state.player == null) state.player = new PlayerProgress();
            if (state.player.level < 1) state.player.level = 1;
            if (state.player.xp < 0) state.player.xp = 0;
            if (state.log == null) state.log = new List<WorldEvent>();
            // v0 had no tribute bookkeeping; counters default to 0.
            state.schemaVersion = 1;
        }

        /// <summary>
        /// v1 = pre-L5 saves: the L5-L7 fields deserialise to their defaults (0 / "" / null lists //
        /// empty lists built by Normalise). Bring it up to v2 by creating the lists so Normalise
        /// can fill them (market demand 1.0 per catalog product is ensured by the rules/GameManager;
        /// the lieutenant roster and quests are filled by GameManager.LoadGame).
        /// </summary>
        private static void MigrateV1ToV2(WorldState state)
        {
            if (state.player == null) state.player = new PlayerProgress();
            if (state.player.lieutenants == null) state.player.lieutenants = new List<LieutenantState>();
            if (state.player.convoys == null) state.player.convoys = new List<ConvoyState>();
            if (state.player.quests == null) state.player.quests = new List<QuestState>();
            state.player.pendingCrisisId = state.player.pendingCrisisId ?? "";
            if (state.cities != null)
            {
                for (int i = 0; i < state.cities.Count; i++)
                {
                    CityState c = state.cities[i];
                    if (c == null) continue;
                    if (c.marketDemand == null) c.marketDemand = new List<ProductDemand>();
                    if (c.districtTurf == null) c.districtTurf = new List<DistrictState>();
                    if (c.pillars == null) c.pillars = new List<PillarState>();
                }
            }
            state.schemaVersion = 2;
        }

        /// <summary>
        /// v2 = pre-L8 saves: creates the L8-L10 lists/objects (nemeses, sitDown, shells, caseFile,
        /// storyletHistory) and defaults. The nemesis roster itself is filled from the catalog by
        /// GameManager.LoadGame (NemesisRules.EnsureRoster). Brings the save to v3.
        /// </summary>
        private static void MigrateV2ToV3(WorldState state)
        {
            if (state.player == null) state.player = new PlayerProgress();
            PlayerProgress p = state.player;
            if (p.nemeses == null) p.nemeses = new List<NemesisState>();
            if (p.sitDown == null) p.sitDown = new SitDownState();
            if (p.shells == null) p.shells = new List<ShellState>();
            if (p.caseFile == null) p.caseFile = new List<CaseEvidence>();
            if (p.storyletHistory == null) p.storyletHistory = new List<StoryletRecord>();
            p.pendingStoryletId = p.pendingStoryletId ?? "";
            if (p.crisesResolved < 0) p.crisesResolved = 0;
            state.schemaVersion = 3;
        }

        /// <summary>
        /// v3 = pre-character-select saves: creates the v4 character fields — characterId "" (no
        /// character: a legacy run, no start boon), empty unlockedCityIds and empty
        /// rivalClaimants. Brings the save to v4.
        /// </summary>
        private static void MigrateV3ToV4(WorldState state)
        {
            if (state.player == null) state.player = new PlayerProgress();
            PlayerProgress p = state.player;
            p.characterId = p.characterId ?? "";
            if (p.unlockedCityIds == null) p.unlockedCityIds = new List<string>();
            if (p.rivalClaimants == null) p.rivalClaimants = new List<RivalClaimant>();
            state.schemaVersion = 4;
        }

        /// <summary>
        /// v4 = pre-Wave A saves: creates the Wave A fields — PlayerProgress.stashes (empty list)
        /// and repairs BusinessState.waste / care (old saves have no keys: waste 0, care back to
        /// the care maximum when it deserialised to 0 with no waste). Brings the save to v5.
        /// </summary>
        private static void MigrateV4ToV5(WorldState state)
        {
            if (state.player == null) state.player = new PlayerProgress();
            if (state.player.stashes == null) state.player.stashes = new List<StashState>();
            if (state.cities != null)
            {
                for (int i = 0; i < state.cities.Count; i++)
                {
                    CityState c = state.cities[i];
                    if (c == null || c.businesses == null) continue;
                    for (int b = 0; b < c.businesses.Count; b++)
                    {
                        BusinessState bs = c.businesses[b];
                        if (bs == null) continue;
                        if (bs.waste < 0) bs.waste = 0;
                        if (bs.care <= 0 && bs.waste == 0) bs.care = WasteRules.DefaultCareMax;
                    }
                }
            }
            state.schemaVersion = 5;
        }

        /// <summary>
        /// v5 = pre-Wave A2 saves: creates BusinessState.productionSlots (empty list per
        /// business; slot fields are normalised). Brings the save to v6.
        /// </summary>
        private static void MigrateV5ToV6(WorldState state)
        {
            if (state.player == null) state.player = new PlayerProgress();
            if (state.cities != null)
            {
                for (int i = 0; i < state.cities.Count; i++)
                {
                    CityState c = state.cities[i];
                    if (c == null || c.businesses == null) continue;
                    for (int b = 0; b < c.businesses.Count; b++)
                    {
                        BusinessState bs = c.businesses[b];
                        if (bs == null) continue;
                        if (bs.productionSlots == null) bs.productionSlots = new List<ProductionSlot>();
                    }
                }
            }
            state.schemaVersion = 6;
        }

        /// <summary>
        /// v6 = pre-Wave B saves: creates PlayerProgress.dealOffers / pendingDeals / regulars and
        /// CityState.preferences (empty lists; preferences are seeded by RegularRules on load).
        /// Brings the save to v7.
        /// </summary>
        private static void MigrateV6ToV7(WorldState state)
        {
            if (state.player == null) state.player = new PlayerProgress();
            PlayerProgress p = state.player;
            if (p.dealOffers == null) p.dealOffers = new List<DealOffer>();
            if (p.pendingDeals == null) p.pendingDeals = new List<PendingDeal>();
            if (p.regulars == null) p.regulars = new List<RegularState>();
            if (state.cities != null)
            {
                for (int i = 0; i < state.cities.Count; i++)
                {
                    CityState c = state.cities[i];
                    if (c == null) continue;
                    if (c.preferences == null) c.preferences = new List<ProductPreference>();
                }
            }
            state.schemaVersion = 7;
        }

        /// <summary>
        /// v7 = pre-Wave C saves: creates PlayerProgress.staff (empty list; staff members are
        /// normalised). Brings the save to v8.
        /// </summary>
        private static void MigrateV7ToV8(WorldState state)
        {
            if (state.player == null) state.player = new PlayerProgress();
            if (state.player.staff == null) state.player.staff = new List<StaffMember>();
            state.schemaVersion = 8;
        }

        /// <summary>
        /// v8 = pre-Wave D saves: creates PlayerProgress.containers (empty list), defaults
        /// StashState.containerId / StaffMember.containerId to "" and BottleStock.packageTier to
        /// "loose" (BottleStocks.Normalise in Normalise). Brings the save to v9.
        /// </summary>
        private static void MigrateV8ToV9(WorldState state)
        {
            if (state.player == null) state.player = new PlayerProgress();
            PlayerProgress p = state.player;
            if (p.containers == null) p.containers = new List<ContainerState>();
            if (p.stashes != null)
            {
                for (int i = 0; i < p.stashes.Count; i++)
                {
                    if (p.stashes[i] != null) p.stashes[i].containerId = p.stashes[i].containerId ?? "";
                }
            }
            if (p.staff != null)
            {
                for (int i = 0; i < p.staff.Count; i++)
                {
                    if (p.staff[i] != null) p.staff[i].containerId = p.staff[i].containerId ?? "";
                }
            }
            state.schemaVersion = 9;
        }

        /// <summary>
        /// v9 = pre-Wave E saves: investigation fields default to clear / 0 / 0 / 0.
        /// Brings the save to v10.
        /// </summary>
        private static void MigrateV9ToV10(WorldState state)
        {
            if (state.player == null) state.player = new PlayerProgress();
            PlayerProgress p = state.player;
            p.investigationState = InvestigationStates.Clear;
            p.investigationHeat = 0;
            p.wantedUntilTick = 0;
            p.lastFriskTick = 0;
            state.schemaVersion = 10;
        }

        /// <summary>
        /// v10 = pre-Wave F saves: bank fields default to 0 (no balance, nothing paid).
        /// Brings the save to v11.
        /// </summary>
        private static void MigrateV10ToV11(WorldState state)
        {
            if (state.player == null) state.player = new PlayerProgress();
            PlayerProgress p = state.player;
            p.bankBalance = 0;
            p.bankInterestPaid = 0;
            state.schemaVersion = 11;
        }

        /// <summary>
        /// v11 = pre-vehicles saves: tribute decision fields default to 0 and the vehicle list
        /// starts empty (GameManager.NewGame / LoadGame call VehicleRules.EnsureStartingVehicle to
        /// hand out the catalog's starting car). Brings the save to v12.
        /// </summary>
        private static void MigrateV11ToV12(WorldState state)
        {
            if (state.player == null) state.player = new PlayerProgress();
            state.player.tributeSettledTick = 0;
            state.player.tributeStallDueTick = 0;
            state.vehicles = new List<VehicleState>();
            state.schemaVersion = 12;
        }

        /// <summary>
        /// v12 = pre-Phase 3 saves: adds an empty Return track and an empty contacts list
        /// (GameManager.LoadGame calls ContactRules.EnsureContacts / ReturnTrackRules.Ensure to
        /// build the roster and sync characterId / familyId). Brings the save to v13.
        /// </summary>
        private static void MigrateV12ToV13(WorldState state)
        {
            if (state.player == null) state.player = new PlayerProgress();
            if (state.player.returnTrack == null) state.player.returnTrack = new ReturnTrackState();
            if (state.contacts == null) state.contacts = new List<ContactState>();
            state.schemaVersion = 13;
        }

        /// <summary>
        /// Structural repairs safe on any version: non-null objects/lists/strings, non-negative
        /// counters, log trimmed to WorldState.DefaultMaxLogEntries. Does not rebalance or clamp gameplay
        /// ranges (the simulator and GameManager do that with BalanceConfig).
        /// </summary>
        public static void Normalise(WorldState state)
        {
            if (state == null) return;
            if (state.player == null) state.player = new PlayerProgress();
            PlayerProgress p = state.player;
            if (p.cleanCash < 0) p.cleanCash = 0;
            if (p.dirtyCash < 0) p.dirtyCash = 0;
            if (p.xp < 0) p.xp = 0;
            if (p.respect < 0) p.respect = 0;
            if (p.level < 1) p.level = 1;
            if (p.strikes < 0) p.strikes = 0;
            if (p.tributesPaid < 0) p.tributesPaid = 0;
            p.homeCityId = p.homeCityId ?? "";
            p.currentCityId = p.currentCityId ?? "";
            if (p.underlings == null) p.underlings = new List<UnderlingAssignment>();
            for (int i = 0; i < p.underlings.Count; i++)
            {
                UnderlingAssignment u = p.underlings[i];
                if (u == null)
                {
                    p.underlings[i] = new UnderlingAssignment();
                    continue;
                }
                u.underlingId = u.underlingId ?? "";
                u.cityId = u.cityId ?? "";
                // Additive schemaVersion-1 crew fields (L2): missing keys keep the defaults
                // (loyalty 60, wage 0, daysUnpaid 0 — GameManager.LoadGame fills the wage from
                // UnderlinkData.wagePerDay via CrewRules.EnsureDefaults); repair bad ranges.
                if (u.loyalty < 0) u.loyalty = 0;
                if (u.loyalty > 100) u.loyalty = 100;
                if (u.wagePerDay < 0) u.wagePerDay = 0;
                if (u.daysUnpaid < 0) u.daysUnpaid = 0;
            }
            if (p.discoveredRecipeIds == null) p.discoveredRecipeIds = new List<string>();
            if (p.capturedCityIds == null) p.capturedCityIds = new List<string>();
            // Additive schemaVersion-1 field: saves written before bottle inventory existed have no
            // "bottles" key, so the deserialiser leaves the list null -> start empty.
            // Bottle recipe ingredientIds keep their stored addition order (order-sensitive mixing:
            // saves written before the order layer hold the former canonical sorted order and
            // evaluate as that order; no schema bump — version stays 13).
            if (p.bottles == null) p.bottles = new List<BottleStock>();
            BottleStocks.Normalise(p.bottles);
            // Additive: bottles stocked on the bar counter (persisted across saves).
            if (p.barCounterBottles == null) p.barCounterBottles = new List<BottleStock>();
            BottleStocks.Normalise(p.barCounterBottles);
            // Additive: carried boxed furniture and Motel Room placed furniture.
            if (p.furnitureItems == null) p.furnitureItems = new List<FurnitureStock>();
            if (p.motelFurniture == null) p.motelFurniture = new List<PlacedFurniture>();
            // Additive schemaVersion-1 field: ingredient inventory (T-035); missing -> empty.
            if (p.ingredients == null) p.ingredients = new List<IngredientStock>();
            IngredientStocks.Normalise(p.ingredients);
            // Additive schemaVersion-1 run outcome fields: missing/unknown -> InProgress; an
            // InProgress run never carries a reason.
            p.runOutcome = RunOutcomes.Normalise(p.runOutcome);
            p.runOutcomeReason = p.runOutcomeReason ?? "";
            if (p.runOutcome == RunOutcomes.InProgress) p.runOutcomeReason = "";
            // Additive schemaVersion-1 story fields (T-050): missing keys deserialise to 0. The
            // story index is sticky and bounded to the 13 steps (0..MaxStepIndex 12 — the CH 7
            // teaser is the last reachable step); totalLaundered is a non-negative lifetime counter.
            if (p.storyStepIndex < 0) p.storyStepIndex = 0;
            if (p.storyStepIndex > StoryRules.MaxStepIndex) p.storyStepIndex = StoryRules.MaxStepIndex;
            if (p.totalLaundered < 0) p.totalLaundered = 0;
            // Additive jail field (L4 law v1): missing -> 0 (free); negative -> 0.
            if (p.jailUntilTick < 0) p.jailUntilTick = 0;
            // v2 (L5-L7): lieutenants, convoys, quests, pending crisis, lifetime quest counters.
            if (p.lieutenants == null) p.lieutenants = new List<LieutenantState>();
            for (int i = p.lieutenants.Count - 1; i >= 0; i--)
            {
                LieutenantState lt = p.lieutenants[i];
                if (lt == null) { p.lieutenants.RemoveAt(i); continue; }
                lt.id = lt.id ?? "";
                lt.name = lt.name ?? "";
                lt.archetypeId = lt.archetypeId ?? "";
                lt.cityId = lt.cityId ?? "";
                lt.status = string.IsNullOrEmpty(lt.status) ? LieutenantStatuses.Unassigned : lt.status;
                lt.traitId = lt.traitId ?? "";
                lt.morale = ClampInt(lt.morale, 0, 100);
                lt.loyalty = ClampInt(lt.loyalty, 0, 100);
                lt.grudge = ClampInt(lt.grudge, 0, 100);
                if (lt.wagePerDay < 0) lt.wagePerDay = 0;
            }
            if (p.convoys == null) p.convoys = new List<ConvoyState>();
            for (int i = p.convoys.Count - 1; i >= 0; i--)
            {
                ConvoyState cv = p.convoys[i];
                if (cv == null) { p.convoys.RemoveAt(i); continue; }
                cv.id = cv.id ?? "";
                cv.productId = cv.productId ?? "";
                cv.fromCityId = cv.fromCityId ?? "";
                cv.toCityId = cv.toCityId ?? "";
                cv.status = string.IsNullOrEmpty(cv.status) ? ConvoyStatuses.EnRoute : cv.status;
                if (cv.units < 0) cv.units = 0;
                if (cv.departTick < 0) cv.departTick = 0;
                if (cv.arriveTick < 0) cv.arriveTick = 0;
            }
            if (p.quests == null) p.quests = new List<QuestState>();
            for (int i = p.quests.Count - 1; i >= 0; i--)
            {
                QuestState q = p.quests[i];
                if (q == null) { p.quests.RemoveAt(i); continue; }
                q.questId = q.questId ?? "";
                q.state = string.IsNullOrEmpty(q.state) ? QuestStates.Locked : q.state;
                if (q.progress < 0) q.progress = 0;
                if (q.target < 0) q.target = 0;
            }
            p.pendingCrisisId = p.pendingCrisisId ?? "";
            if (p.unitsSold < 0) p.unitsSold = 0;
            if (p.totalDirtyEarned < 0) p.totalDirtyEarned = 0;
            // v3 (L8-L10): nemeses, sit-down, shells, case file, storylets, finale.
            if (p.nemeses == null) p.nemeses = new List<NemesisState>();
            for (int i = p.nemeses.Count - 1; i >= 0; i--)
            {
                NemesisState n = p.nemeses[i];
                if (n == null) { p.nemeses.RemoveAt(i); continue; }
                n.id = n.id ?? "";
                n.archetypeId = n.archetypeId ?? "";
                n.displayName = n.displayName ?? "";
                n.cityId = n.cityId ?? "";
                n.traitId = n.traitId ?? "";
                n.grudge = ClampInt(n.grudge, 0, 100);
                n.standing = ClampInt(n.standing, -100, 100);
                n.coupProgress = ClampInt(n.coupProgress, 0, 100);
                if (n.truceUntilTick < 0) n.truceUntilTick = 0;
            }
            if (p.sitDown == null) p.sitDown = new SitDownState();
            p.sitDown.nemesisId = p.sitDown.nemesisId ?? "";
            p.sitDown.lastOutcome = p.sitDown.lastOutcome ?? "";
            p.sitDown.round = ClampInt(p.sitDown.round, 0, 5);
            p.sitDown.playerLeverage = ClampInt(p.sitDown.playerLeverage, 0, 100);
            p.sitDown.nemesisLeverage = ClampInt(p.sitDown.nemesisLeverage, 0, 100);
            if (p.shells == null) p.shells = new List<ShellState>();
            for (int i = p.shells.Count - 1; i >= 0; i--)
            {
                ShellState sh = p.shells[i];
                if (sh == null) { p.shells.RemoveAt(i); continue; }
                sh.tierId = sh.tierId ?? "";
                sh.cityId = sh.cityId ?? "";
                if (sh.formedTick < 0) sh.formedTick = 0;
                if (sh.audited < 0) sh.audited = 0;
            }
            if (p.caseFile == null) p.caseFile = new List<CaseEvidence>();
            for (int i = p.caseFile.Count - 1; i >= 0; i--)
            {
                CaseEvidence ev = p.caseFile[i];
                if (ev == null) { p.caseFile.RemoveAt(i); continue; }
                ev.id = ev.id ?? "";
                if (ev.weight < 0) ev.weight = 0;
                if (ev.tickAcquired < 0) ev.tickAcquired = 0;
            }
            if (p.storyletHistory == null) p.storyletHistory = new List<StoryletRecord>();
            for (int i = p.storyletHistory.Count - 1; i >= 0; i--)
            {
                StoryletRecord rec = p.storyletHistory[i];
                if (rec == null) { p.storyletHistory.RemoveAt(i); continue; }
                rec.storyletId = rec.storyletId ?? "";
                if (rec.lastFiredTick < 0) rec.lastFiredTick = 0;
            }
            p.pendingStoryletId = p.pendingStoryletId ?? "";
            if (p.crisesResolved < 0) p.crisesResolved = 0;
            // v4 (narrative update — character select): characterId, unlockedCityIds, rivalClaimants.
            p.characterId = p.characterId ?? "";
            if (p.unlockedCityIds == null) p.unlockedCityIds = new List<string>();
            for (int i = p.unlockedCityIds.Count - 1; i >= 0; i--)
            {
                if (string.IsNullOrEmpty(p.unlockedCityIds[i])) p.unlockedCityIds.RemoveAt(i);
            }
            if (p.rivalClaimants == null) p.rivalClaimants = new List<RivalClaimant>();
            for (int i = p.rivalClaimants.Count - 1; i >= 0; i--)
            {
                RivalClaimant rival = p.rivalClaimants[i];
                if (rival == null) { p.rivalClaimants.RemoveAt(i); continue; }
                rival.characterId = rival.characterId ?? "";
                rival.cityId = rival.cityId ?? "";
                if (string.IsNullOrEmpty(rival.characterId)) p.rivalClaimants.RemoveAt(i);
            }
            // v8 (Wave C): staff roster.
            if (p.staff == null) p.staff = new List<StaffMember>();
            for (int i = p.staff.Count - 1; i >= 0; i--)
            {
                StaffMember member = p.staff[i];
                if (member == null) { p.staff.RemoveAt(i); continue; }
                member.id = member.id ?? "";
                member.role = member.role ?? "";
                member.displayName = member.displayName ?? "";
                member.cityId = member.cityId ?? "";
                member.siteId = member.siteId ?? "";
                if (string.IsNullOrEmpty(member.id) || string.IsNullOrEmpty(member.role)) { p.staff.RemoveAt(i); continue; }
                if (member.wagePerDay < 0) member.wagePerDay = 0;
                if (float.IsNaN(member.skill) || float.IsInfinity(member.skill) || member.skill <= 0f) member.skill = 1f;
                if (member.skill < 0.1f) member.skill = 0.1f;
                if (member.skill > 2f) member.skill = 2f;
                if (member.hiredTick < 0) member.hiredTick = 0;
                if (member.unpaidDays < 0) member.unpaidDays = 0;
                if (member.lastActionTick < 0) member.lastActionTick = 0;
                if (member.inactiveUntilTick < 0) member.inactiveUntilTick = 0;
                member.containerId = member.containerId ?? "";
            }
            // v13 (Phase 3): Return track + contacts.
            if (p.returnTrack == null) p.returnTrack = new ReturnTrackState();
            ReturnTrackState rt = p.returnTrack;
            rt.characterId = rt.characterId ?? "";
            rt.familyId = rt.familyId ?? "";
            NormaliseIdList(rt.fragments = rt.fragments ?? new List<string>());
            NormaliseIdList(rt.proofs = rt.proofs ?? new List<string>());
            NormaliseIdList(rt.witnessedHeads = rt.witnessedHeads ?? new List<string>());
            NormaliseIdList(rt.forcedHeads = rt.forcedHeads ?? new List<string>());
            NormaliseIdList(rt.leverageTokens = rt.leverageTokens ?? new List<string>());
            if (rt.leverageMinted < 0) rt.leverageMinted = 0;
            if (state.contacts == null) state.contacts = new List<ContactState>();
            for (int i = state.contacts.Count - 1; i >= 0; i--)
            {
                ContactState contact = state.contacts[i];
                if (contact == null) { state.contacts.RemoveAt(i); continue; }
                contact.contactId = contact.contactId ?? "";
                contact.npcId = contact.npcId ?? "";
                if (string.IsNullOrEmpty(contact.contactId)) contact.contactId = contact.npcId;
                if (string.IsNullOrEmpty(contact.npcId)) contact.npcId = contact.contactId;
                if (string.IsNullOrEmpty(contact.contactId)) { state.contacts.RemoveAt(i); continue; }
                contact.name = contact.name ?? "";
                contact.kind = contact.kind ?? "";
                contact.familyTag = contact.familyTag ?? "";
                contact.cityId = contact.cityId ?? "";
                contact.status = ContactStatuses.IsKnown(contact.status) ? contact.status : ContactStatuses.Unknown;
                if (contact.bondMemory < 0) contact.bondMemory = 0;
                if (contact.bondMemory > ContactRules.MaxBondMemory) contact.bondMemory = ContactRules.MaxBondMemory;
                if (contact.lastTick < 0) contact.lastTick = 0;
            }
            // v12 (T-33 / T-01): tribute decision bookkeeping + vehicles.
            if (p.tributeSettledTick < 0) p.tributeSettledTick = 0;
            if (p.tributeStallDueTick < 0) p.tributeStallDueTick = 0;
            if (state.vehicles == null) state.vehicles = new List<VehicleState>();
            for (int i = state.vehicles.Count - 1; i >= 0; i--)
            {
                VehicleState v = state.vehicles[i];
                if (v == null) { state.vehicles.RemoveAt(i); continue; }
                v.id = v.id ?? "";
                v.kind = string.IsNullOrEmpty(v.kind) ? "car" : v.kind;
                v.displayName = v.displayName ?? "";
                v.cityId = v.cityId ?? "";
                v.parkedSpotId = v.parkedSpotId ?? "";
                v.trunkStashId = v.trunkStashId ?? "";
                v.plate = v.plate ?? "";
                if (string.IsNullOrEmpty(v.id)) { state.vehicles.RemoveAt(i); continue; }
                if (v.fuel < 0) v.fuel = 0;
                if (v.fuel > VehicleRules.FuelScale) v.fuel = VehicleRules.FuelScale;
                if (v.trips < 0) v.trips = 0;
            }
            // v11 (Wave F): bank balance / interest paid.
            if (p.bankBalance < 0) p.bankBalance = 0;
            if (p.bankInterestPaid < 0) p.bankInterestPaid = 0;
            // v10 (Wave E): law-enforcement / wanted state.
            p.investigationState = InvestigationStates.Normalise(p.investigationState);
            // v11 (Wave F): tribute cooldowns on the nemeses.
            if (p.nemeses != null)
            {
                for (int i = 0; i < p.nemeses.Count; i++)
                {
                    NemesisState nem = p.nemeses[i];
                    if (nem != null && nem.tributeCooldownUntilTick < 0) nem.tributeCooldownUntilTick = 0;
                }
            }
            p.investigationHeat = ClampInt(p.investigationHeat, 0, 100);
            if (p.wantedUntilTick < 0) p.wantedUntilTick = 0;
            if (p.lastFriskTick < 0) p.lastFriskTick = 0;
            // v9 (Wave D): world containers.
            if (p.containers == null) p.containers = new List<ContainerState>();
            for (int i = p.containers.Count - 1; i >= 0; i--)
            {
                ContainerState container = p.containers[i];
                if (container == null) { p.containers.RemoveAt(i); continue; }
                ContainerRules.Normalise(container);
                if (string.IsNullOrEmpty(container.id)) p.containers.RemoveAt(i);
            }
            // v7 (Wave B): deal offers, pending deals, regulars.
            if (p.dealOffers == null) p.dealOffers = new List<DealOffer>();
            for (int i = p.dealOffers.Count - 1; i >= 0; i--)
            {
                DealOffer offer = p.dealOffers[i];
                if (offer == null) { p.dealOffers.RemoveAt(i); continue; }
                offer.id = offer.id ?? "";
                offer.cityId = offer.cityId ?? "";
                offer.districtId = offer.districtId ?? "";
                offer.productId = offer.productId ?? "";
                offer.kind = offer.kind ?? "";
                if (string.IsNullOrEmpty(offer.id) || string.IsNullOrEmpty(offer.productId)) { p.dealOffers.RemoveAt(i); continue; }
                if (offer.qty < 1) offer.qty = 1;
                if (offer.unitPrice < 0) offer.unitPrice = 0;
                if (offer.createdTick < 0) offer.createdTick = 0;
                if (offer.expiresTick < 0) offer.expiresTick = 0;
            }
            if (p.pendingDeals == null) p.pendingDeals = new List<PendingDeal>();
            for (int i = p.pendingDeals.Count - 1; i >= 0; i--)
            {
                PendingDeal deal = p.pendingDeals[i];
                if (deal == null) { p.pendingDeals.RemoveAt(i); continue; }
                deal.id = deal.id ?? "";
                deal.offerId = deal.offerId ?? "";
                deal.cityId = deal.cityId ?? "";
                deal.productId = deal.productId ?? "";
                deal.status = string.IsNullOrEmpty(deal.status) ? DealStatuses.Open : deal.status;
                if (string.IsNullOrEmpty(deal.id) || string.IsNullOrEmpty(deal.productId)) { p.pendingDeals.RemoveAt(i); continue; }
                if (deal.qty < 1) deal.qty = 1;
                if (deal.unitPrice < 0) deal.unitPrice = 0;
                if (deal.acceptedTick < 0) deal.acceptedTick = 0;
                if (deal.deadlineTick < 0) deal.deadlineTick = 0;
            }
            if (p.regulars == null) p.regulars = new List<RegularState>();
            for (int i = p.regulars.Count - 1; i >= 0; i--)
            {
                RegularState regular = p.regulars[i];
                if (regular == null) { p.regulars.RemoveAt(i); continue; }
                regular.id = regular.id ?? "";
                regular.cityId = regular.cityId ?? "";
                regular.displayName = regular.displayName ?? "";
                regular.favouriteProductId = regular.favouriteProductId ?? "";
                regular.favouriteEffectId = regular.favouriteEffectId ?? "";
                regular.dependence = ClampInt(regular.dependence, 0, 100);
                if (regular.lastServedTick < 0) regular.lastServedTick = 0;
                if (string.IsNullOrEmpty(regular.id)) p.regulars.RemoveAt(i);
            }
            // v5 (Wave A): stashes (StashState list).
            if (p.stashes == null) p.stashes = new List<StashState>();
            for (int i = p.stashes.Count - 1; i >= 0; i--)
            {
                StashState stash = p.stashes[i];
                if (stash == null) { p.stashes.RemoveAt(i); continue; }
                stash.id = stash.id ?? "";
                stash.kind = stash.kind ?? "";
                stash.cityId = stash.cityId ?? "";
                stash.productId = stash.productId ?? "";
                if (stash.count < 0) stash.count = 0;
                if (stash.capacity < 0) stash.capacity = 0;
                if (stash.count > stash.capacity) stash.count = stash.capacity;
                stash.containerId = stash.containerId ?? "";
                if (string.IsNullOrEmpty(stash.id)) p.stashes.RemoveAt(i);
            }

            if (state.tickIndex < 0) state.tickIndex = 0;
            if (state.lastSimUtc < 0) state.lastSimUtc = 0;

            if (state.cities == null) state.cities = new List<CityState>();
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState c = state.cities[i];
                if (c == null)
                {
                    state.cities[i] = new CityState();
                    continue;
                }
                c.cityId = c.cityId ?? "";
                c.ownerFactionId = c.ownerFactionId ?? "";
                c.underlinkId = c.underlinkId ?? "";
                if (c.heat < 0) c.heat = 0;
                if (c.unrest < 0) c.unrest = 0;
                if (c.rivalAggressionBonus < 0) c.rivalAggressionBonus = 0;
                // v2 (L5-L7): audit heat, market demand, district turf, civic pillars, covert windows.
                c.auditHeat = ClampInt(c.auditHeat, 0, AuditRules.AuditHeatCap);
                // v11 (Wave F): laundering usage stamp.
                if (c.launderUsedToday < 0) c.launderUsedToday = 0;
                if (c.launderUsedTick < 0) c.launderUsedTick = 0;
                if (c.marketDemand == null) c.marketDemand = new List<ProductDemand>();
                for (int m = c.marketDemand.Count - 1; m >= 0; m--)
                {
                    ProductDemand d = c.marketDemand[m];
                    if (d == null) { c.marketDemand.RemoveAt(m); continue; }
                    d.productId = d.productId ?? "";
                    if (float.IsNaN(d.modifier) || float.IsInfinity(d.modifier) || d.modifier <= 0f) d.modifier = 1f;
                }
                if (c.districtTurf == null) c.districtTurf = new List<DistrictState>();
                for (int t = c.districtTurf.Count - 1; t >= 0; t--)
                {
                    DistrictState d = c.districtTurf[t];
                    if (d == null) { c.districtTurf.RemoveAt(t); continue; }
                    d.districtId = d.districtId ?? "";
                    d.ownerFactionId = d.ownerFactionId ?? "";
                    d.control = ClampInt(d.control, 0, 100);
                }
                if (c.pillars == null) c.pillars = new List<PillarState>();
                for (int t = c.pillars.Count - 1; t >= 0; t--)
                {
                    if (c.pillars[t] == null) c.pillars.RemoveAt(t);
                    else CivicRules.NormalisePillar(c.pillars[t]);
                }
                CivicRules.EnsurePillars(c, null);
                if (c.undercoverUntilTick < 0) c.undercoverUntilTick = 0;
                if (c.wiretapUntilTick < 0) c.wiretapUntilTick = 0;
                // v7 (Wave B): product preference weights (preferences are seeded on load when empty).
                if (c.preferences == null) c.preferences = new List<ProductPreference>();
                for (int pr = c.preferences.Count - 1; pr >= 0; pr--)
                {
                    ProductPreference pref = c.preferences[pr];
                    if (pref == null) { c.preferences.RemoveAt(pr); continue; }
                    pref.productId = pref.productId ?? "";
                    if (string.IsNullOrEmpty(pref.productId)) { c.preferences.RemoveAt(pr); continue; }
                    if (float.IsNaN(pref.weight) || float.IsInfinity(pref.weight) || pref.weight <= 0f) pref.weight = 1f;
                }
                if (c.businesses == null) c.businesses = new List<BusinessState>();
                for (int j = 0; j < c.businesses.Count; j++)
                {
                    BusinessState b = c.businesses[j];
                    if (b == null)
                    {
                        c.businesses[j] = new BusinessState();
                        continue;
                    }
                    b.siteId = b.siteId ?? "";
                    b.kind = b.kind ?? "";
                    b.owner = b.owner ?? "";
                    if (b.integrity < 0) b.integrity = 0;
                    if (b.stockpile < 0) b.stockpile = 0;
                    b.labLevel = ClampInt(b.labLevel, 0, LabRules.DefaultMaxLevel);
                    // v5 (Wave A): waste bags + care (old saves with no waste repair care to the max).
                    b.waste = ClampInt(b.waste, 0, WasteRules.DefaultWasteCap);
                    b.care = ClampInt(b.care, 0, WasteRules.DefaultCareMax);
                    if (b.care <= 0 && b.waste == 0) b.care = WasteRules.DefaultCareMax;
                    if (b.placedFurniture == null) b.placedFurniture = new List<PlacedFurniture>();
                    // v6 (Wave A2): production slots.
                    if (b.productionSlots == null) b.productionSlots = new List<ProductionSlot>();
                    for (int sl = b.productionSlots.Count - 1; sl >= 0; sl--)
                    {
                        ProductionSlot slot = b.productionSlots[sl];
                        if (slot == null) { b.productionSlots.RemoveAt(sl); continue; }
                        slot.productId = slot.productId ?? "";
                        slot.lineId = slot.lineId ?? "";
                        slot.stage = ClampInt(slot.stage, 0, ProductionLines.StageCount - 1);
                        if (slot.progressTicks < 0) slot.progressTicks = 0;
                        slot.moisture = ClampInt(slot.moisture, 0, 100);
                        slot.temperature = ClampInt(slot.temperature, 0, 100);
                        if (float.IsNaN(slot.purity) || float.IsInfinity(slot.purity)) slot.purity = 1f;
                        if (slot.purity < ProductionLines.MinPurity) slot.purity = ProductionLines.MinPurity;
                        if (slot.purity > ProductionLines.MaxPurity) slot.purity = ProductionLines.MaxPurity;
                        if (slot.waste < 0) slot.waste = 0;
                    }
                }
                // Additive schemaVersion-1 field (see PlayerProgress.bottles).
                if (c.crate == null) c.crate = new List<BottleStock>();
                BottleStocks.Normalise(c.crate);
            }

            if (state.log == null) state.log = new List<WorldEvent>();
            for (int i = state.log.Count - 1; i >= 0; i--)
            {
                WorldEvent e = state.log[i];
                if (e == null)
                {
                    state.log.RemoveAt(i);
                    continue;
                }
                e.cityId = e.cityId ?? "";
                e.type = e.type ?? "";
                e.actorId = e.actorId ?? "";
                e.targetId = e.targetId ?? "";
                e.summary = e.summary ?? "";
            }
            state.TrimLog(WorldState.DefaultMaxLogEntries);

            if (state.schemaVersion < CurrentVersion) state.schemaVersion = CurrentVersion;
        }

        /// <summary>Drops null/empty entries and duplicates from a flat id list (in place).</summary>
        private static void NormaliseIdList(List<string> list)
        {
            if (list == null) return;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                string v = list[i];
                if (string.IsNullOrEmpty(v)) { list.RemoveAt(i); continue; }
                for (int j = 0; j < i; j++)
                {
                    if (list[j] == v) { list.RemoveAt(i); break; }
                }
            }
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (max < min) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
