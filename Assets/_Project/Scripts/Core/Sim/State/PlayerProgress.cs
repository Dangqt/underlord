using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Saved player state. Money is whole dollars: cleanCash (banked, tribute-paid) and
    /// dirtyCash (street cash, capped until a laundering front is owned).
    /// Additive extension fields beyond plan section 02 (all flat lists/strings, serializer-safe):
    /// currentCityId (where the player is now), strikes / tributesPaid (tribute bookkeeping),
    /// discoveredRecipeIds ("first sale of a new recipe" XP), capturedCityIds (cities the player has
    /// ever captured — first-capture XP and the "owned zero cities after owning one" loss rule),
    /// bottles (the player's carried bottle inventory: flat BottleStock stacks with counts),
    /// ingredients (the player's ingredient inventory: flat IngredientStock { ingredientId, count }
    /// stacks, bought at the Hardware counter and consumed by mixing),
    /// runOutcome (RunOutcomes: "InProgress" | "Won" | "Lost") and runOutcomeReason (display text),
    /// storyStepIndex (T-050: the Autonomy Arc step the player has reached — index into
    /// StoryRules.Steps, sticky/monotonic, 0..StoryRules.MaxStepIndex) and totalLaundered (T-050:
    /// lifetime dirty dollars converted to clean by the laundering rule, incremented by
    /// LaunderRules.Apply; 0 = never laundered).
    /// jailUntilTick (L4 law v1): while tickIndex &lt; jailUntilTick the player is jailed
    /// (GameManager.IsJailed; travelling is blocked) — LawRules sets it at a day rollover when a
    /// city's Heat is at the top of the scale and the player owns a site there; 0 = free.
    /// v4 (narrative update): characterId (chosen playable character id, "" = legacy run),
    /// unlockedCityIds (start city pre-unlocked regardless of level) and rivalClaimants (the
    /// other 19 playable characters as rival claimants; RivalClaimant { characterId, cityId }).
    /// All are additive fields — older saves without them normalise to empty lists / "" / 0 / 0L.
    /// </summary>
    [Serializable]
    public class PlayerProgress
    {
        public int level = 1;
        public int xp = 0;
        public int respect = 0;
        public int cleanCash = 0;
        public int dirtyCash = 0;
        public string homeCityId = "";
        public string currentCityId = "";
        public List<UnderlingAssignment> underlings = new List<UnderlingAssignment>();
        public int strikes = 0;
        public int tributesPaid = 0;
        public List<string> discoveredRecipeIds = new List<string>();
        public List<string> capturedCityIds = new List<string>();
        public List<BottleStock> bottles = new List<BottleStock>();
        public List<IngredientStock> ingredients = new List<IngredientStock>();
        public string runOutcome = RunOutcomes.InProgress;
        public string runOutcomeReason = "";
        public int storyStepIndex = 0;
        public long totalLaundered = 0;
        public long jailUntilTick = 0;
        /// <summary>L5/L6 lieutenants: the persistent roster (26 generated at NewGame; unassigned / active / quit / betrayed).</summary>
        public List<LieutenantState> lieutenants = new List<LieutenantState>();
        /// <summary>L6 basic convoys between cities (ConvoyRules).</summary>
        public List<ConvoyState> convoys = new List<ConvoyState>();
        /// <summary>L7 faction questline states (q_&lt;faction&gt;_1..4; QuestRules).</summary>
        public List<QuestState> quests = new List<QuestState>();
        /// <summary>L7 procedural crisis waiting for ResolveCrisis ("" = none; CrisisRules).</summary>
        public string pendingCrisisId = "";
        /// <summary>L7 quest counters: units sold (Sell calls) and lifetime dirty dollars earned from sales.</summary>
        public long unitsSold = 0;
        public long totalDirtyEarned = 0;
        /// <summary>L8: the 6 nemeses (nem_01..nem_06, seeded at NewGame; NemesisRules).</summary>
        public List<NemesisState> nemeses = new List<NemesisState>();
        /// <summary>L8: the current sit-down negotiation (SitDownState; active == false when none).</summary>
        public SitDownState sitDown = new SitDownState();
        /// <summary>L8: shell companies for laundering (ShellState; ShellRules).</summary>
        public List<ShellState> shells = new List<ShellState>();
        /// <summary>L9: the RICO case file evidence (ev_01..ev_10; CaseFileRules).</summary>
        public List<CaseEvidence> caseFile = new List<CaseEvidence>();
        /// <summary>L9: the storylet waiting for TryResolveStorylet ("" = none; StoryletDirector).</summary>
        public string pendingStoryletId = "";
        /// <summary>L9: per-storylet cooldown bookkeeping (StoryletRecord; StoryletDirector).</summary>
        public List<StoryletRecord> storyletHistory = new List<StoryletRecord>();
        /// <summary>L9: how many crises have been resolved (ResolveCrisis; storylet precondition crisis_resolved>=N).</summary>
        public int crisesResolved = 0;
        /// <summary>L10: true once the finale quest q_finale_4 has been claimed (EndingRules / ending_kingpin).</summary>
        public bool finaleComplete = false;
        /// <summary>
        /// v4 (narrative update — character select): the chosen playable character id
        /// (PlayableCharacterData.id; "" = legacy run started with the parameterless NewGame()).
        /// BoonRules resolves the character's start boon from this id + the catalog.
        /// </summary>
        public string characterId = "";
        /// <summary>
        /// v4: cities unlocked regardless of CityData.unlockLevel (CharacterSelectRules seeds the
        /// character's start city here so a T5/T6 start is travelable at level 1). Travel and
        /// CharacterSelectRules.IsCityUnlocked accept a city when it is in this list OR its
        /// unlockLevel &lt;= player.level.
        /// </summary>
        public List<string> unlockedCityIds = new List<string>();
        /// <summary>
        /// v4: the other 19 playable characters recorded as rival claimants in their start cities
        /// (RivalClaimant { characterId, cityId }; filled by CharacterSelectRules.Apply). A
        /// legacy run (characterId "") leaves this empty.
        /// </summary>
        public List<RivalClaimant> rivalClaimants = new List<RivalClaimant>();
        /// <summary>
        /// v5 (Wave A): stash containers (StashState: room / locker / trunk / warehouse, one product
        /// type + count + capacity per stash). Created by GameManager.TryCreateStash; product units
        /// move between a city's crate and a stash through TryDepositStash / TryWithdrawStash.
        /// </summary>
        public List<StashState> stashes = new List<StashState>();
        /// <summary>Wave B (v7): open phone deal offers (DealOffer; DealRules day rollover, GameManager.TryAcceptDeal / TryDeclineDeal).</summary>
        public List<DealOffer> dealOffers = new List<DealOffer>();
        /// <summary>Wave B (v7): accepted deals (PendingDeal; status DealStatuses.Open / Done / Expired; GameManager.TryCompleteDeal).</summary>
        public List<PendingDeal> pendingDeals = new List<PendingDeal>();
        /// <summary>Wave B (v7): repeat customers (RegularState; cap BalanceConfig.regularCap 64; RegularRules).</summary>
        public List<RegularState> regulars = new List<RegularState>();
        /// <summary>Wave C (v8): hired staff (StaffMember; botanist / handler / dealer; cap BalanceConfig.staffCap 8; StaffRules).</summary>
        public List<StaffMember> staff = new List<StaffMember>();
        /// <summary>Wave D (v9): world-bound containers (ContainerState: rack / safe / trunk / dealer pouch / pallet; ContainerRules, GameManager.TryCreateContainer).</summary>
        public List<ContainerState> containers = new List<ContainerState>();
        /// <summary>Wave E (v10): law-enforcement state (InvestigationStates.Clear / Investigating / UnderArrest / Wanted / WantedDeadOrAlive; InvestigationRules, GameManager.InvestigationState).</summary>
        public string investigationState = InvestigationStates.Clear;
        /// <summary>Wave E (v10): suspicion 0..100 (separate from city Heat; curfew accrual, decay, thresholds; InvestigationRules).</summary>
        public int investigationHeat = 0;
        /// <summary>Wave E (v10): tick the wanted warrant expires (wanted clears when tick &gt;= this and city Heat &lt; wantedClearHeat).</summary>
        public long wantedUntilTick = 0;
        /// <summary>Wave E (v10): tick of the last frisk / search (ResolveFrisk).</summary>
        public long lastFriskTick = 0;
        /// <summary>Wave F (v11): clean money held at the bank (BankRules, GameManager.TryBankDeposit / TryBankWithdraw / BankBalance).</summary>
        public int bankBalance = 0;
        /// <summary>Wave F (v11): lifetime clean interest the bank has paid (BankRules.ProcessRollover).</summary>
        public int bankInterestPaid = 0;
        /// <summary>Wave G2 (v12, T-33): due tick of the last weekly tribute bill that was settled (paid early or defaulted); TributeRules.NextDueTick skips settled weeks.</summary>
        public long tributeSettledTick = 0;
        /// <summary>Wave G2 (v12, T-33): due tick of the week for which the one Stall was used (TributeRules.Stall); 0 = never stalled.</summary>
        public long tributeStallDueTick = 0;
        /// <summary>Phase 3 (v13): the Return track behind the Charter &amp; Evidence Board (ReturnTrackState; ReturnTrackRules).</summary>
        public ReturnTrackState returnTrack = new ReturnTrackState();
        /// <summary>Carried boxed furniture and scheme tools bought at the Hardware Store (FurnitureStock).</summary>
        public List<FurnitureStock> furnitureItems = new List<FurnitureStock>();
        /// <summary>Furniture &amp; scheme tools placed on the player's own Motel Room interior grid.</summary>
        public List<PlacedFurniture> motelFurniture = new List<PlacedFurniture>();
        /// <summary>Bottles stocked on the bar counter (The Rusty Spur) waiting for customers to buy.</summary>
        public List<BottleStock> barCounterBottles = new List<BottleStock>();
    }

    /// <summary>
    /// One hired crew member (recruited underling) and the city they are assigned to ("" = idle).
    ///
    /// Crew fields (L2 additive, schemaVersion 1 — older saves missing them default to
    /// loyalty 60 (or BalanceConfig.crewStartLoyalty), daysUnpaid 0 and wage 0, with the wage
    /// filled from UnderlinkData.wagePerDay when the save is loaded):
    ///   loyalty     0..100; starts at BalanceConfig.crewStartLoyalty (60); +crewPaidLoyaltyGain
    ///               (plus TraitData.loyaltyDeltaPerDay) on a paid day, -crewUnpaidLoyaltyPenalty
    ///               on an unpaid day; below crewLowLoyaltyThreshold (30) output is scaled by
    ///               crewLowLoyaltyOutputPercent (50%); at or below crewQuitLoyalty (0) for two
    ///               consecutive daily check-ins the crew member quits (entry removed).
    ///   wagePerDay  daily wage in clean dollars seeded from UnderlinkData.wagePerDay at recruit
    ///               time (0 = no wage; CrewRules.WageOf falls back to the data / config default).
    ///   daysUnpaid  consecutive unpaid days (reset to 0 whenever the wage bill is paid).
    /// </summary>
    [Serializable]
    public class UnderlingAssignment
    {
        public string underlingId = "";
        public string cityId = "";
        public int loyalty = 60;
        public int wagePerDay = 0;
        public int daysUnpaid = 0;

        public UnderlingAssignment()
        {
        }

        public UnderlingAssignment(string underlingId, string cityId)
        {
            this.underlingId = underlingId ?? "";
            this.cityId = cityId ?? "";
        }
    }
}
