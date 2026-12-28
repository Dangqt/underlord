using System;

namespace Underlord.Core
{
    /// <summary>
    /// What a dialogue option does when picked. In authored JSON the option field `action`
    /// is the wire name string (see DialogueActions), e.g. "None", "RecruitWorker", "BuyBusiness", "End".
    /// </summary>
    public enum DialogueAction
    {
        None = 0,
        RecruitWorker = 1,
        BuyBusiness = 2,
        End = 3
    }

    /// <summary>String <-> DialogueAction mapping that matches the authored JSON wire names exactly.</summary>
    public static class DialogueActions
    {
        public const string NoneName = "None";
        public const string RecruitWorkerName = "RecruitWorker";
        public const string BuyBusinessName = "BuyBusiness";
        public const string EndName = "End";

        public static bool TryParse(string wireName, out DialogueAction action)
        {
            if (string.IsNullOrEmpty(wireName))
            {
                action = DialogueAction.None;
                return false;
            }

            switch (wireName.Trim())
            {
                case NoneName:
                case "0":
                    action = DialogueAction.None;
                    return true;
                case RecruitWorkerName:
                case "1":
                    action = DialogueAction.RecruitWorker;
                    return true;
                case BuyBusinessName:
                case "2":
                    action = DialogueAction.BuyBusiness;
                    return true;
                case EndName:
                case "3":
                    action = DialogueAction.End;
                    return true;
                default:
                    action = DialogueAction.None;
                    return false;
            }
        }

        public static string ToWireName(DialogueAction action)
        {
            switch (action)
            {
                case DialogueAction.RecruitWorker: return RecruitWorkerName;
                case DialogueAction.BuyBusiness: return BuyBusinessName;
                case DialogueAction.End: return EndName;
                default: return NoneName;
            }
        }
    }

    /// <summary>Owners of a business site. Player and neutral are reserved ids; any other owner is a faction id.</summary>
    public static class OwnerIds
    {
        public const string Player = "player";
        public const string Neutral = "neutral";
    }

    /// <summary>WorldEvent.type values written by the simulator and GameManager.</summary>
    public static class WorldEventTypes
    {
        public const string RivalExpand = "rival_expand";
        /// <summary>Wave A: site trash collected (GameManager.TryCollectTrash / TryCollectTrashSite).</summary>
        public const string TrashCollected = "trash_collected";
        /// <summary>Wave A2: a manual production station step completed a stage (GameManager.TryManualStage).</summary>
        public const string SlotStage = "slot_stage";
        /// <summary>Wave A2: a production slot was harvested (GameManager.TryHarvestSlot).</summary>
        public const string SlotDone = "slot_done";
        /// <summary>Wave B: a phone deal offer was generated (DealRules day rollover).</summary>
        public const string DealOffered = "deal_offered";
        /// <summary>Wave B: a deal offer was accepted into a pending deal (GameManager.TryAcceptDeal).</summary>
        public const string DealAccepted = "deal_accepted";
        /// <summary>Wave B: a pending deal was completed and paid (GameManager.TryCompleteDeal).</summary>
        public const string DealCompleted = "deal_completed";
        /// <summary>Wave B: a deal offer or pending deal expired (rollover clear / deadline passed).</summary>
        public const string DealExpired = "deal_expired";
        /// <summary>Wave B: a regular crossed regularHookedAt dependence.</summary>
        public const string RegularHooked = "regular_hooked";
        /// <summary>Wave B: a regular became demanding (dependence reached regularDemandingAt).</summary>
        public const string RegularDemanding = "regular_demanding";
        /// <summary>Wave C: a staff member was hired (GameManager.TryHireStaff).</summary>
        public const string StaffHired = "staff_hired";
        /// <summary>Wave C: staff wages were short at the rollover (one event; unpaidDays incremented).</summary>
        public const string StaffUnpaid = "staff_unpaid";
        /// <summary>Wave C: a staff member quit after staffQuitAfterUnpaidDays unpaid days.</summary>
        public const string StaffQuit = "staff_quit";
        /// <summary>Wave C: a dealer sold product from the city crate.</summary>
        public const string DealerSold = "dealer_sold";
        /// <summary>Wave C: a dealer was robbed (lost dirty cash).</summary>
        public const string DealerRobbed = "dealer_robbed";
        /// <summary>Wave C: a dealer was arrested (inactive staffDealerArrestDays days, +Heat).</summary>
        public const string DealerArrested = "dealer_arrested";
        /// <summary>Wave D: loose product was packed into baggie / jar / brick tier (GameManager.TryPack / TryPackCrate).</summary>
        public const string Packed = "packed";
        /// <summary>Wave D: one pack was unpacked into a smaller tier (GameManager.TryUnpack).</summary>
        public const string Unpacked = "unpacked";
        /// <summary>Wave D: a world container was created (GameManager.TryCreateContainer).</summary>
        public const string ContainerCreated = "container_created";
        /// <summary>Wave D: pack units moved between containers (GameManager.TryMoveItem).</summary>
        public const string ItemMoved = "item_moved";
        /// <summary>Wave E: the investigation state became investigating (suspicion / Heat).</summary>
        public const string Investigating = "investigating";
        /// <summary>Wave E: a frisk found nothing (GameManager.ResolveFrisk).</summary>
        public const string FriskPassed = "frisk_passed";
        /// <summary>Wave E: a frisk caught contraband (confiscation, fine, jail) or an arrest threshold was reached.</summary>
        public const string FriskCaught = "frisk_caught";
        /// <summary>Wave E: state escalated to wanted (Heat floor or resistance).</summary>
        public const string WantedEscalated = "wanted_escalated";
        /// <summary>Wave E: the player resisted arrest (frisk resisted).</summary>
        public const string ResistedArrest = "resisted_arrest";
        /// <summary>Wave E: the player assaulted an officer (GameManager.TryAssaultOfficer).</summary>
        public const string AssaultOfficer = "assault_officer";
        /// <summary>Wave E: state escalated to wanted_dead_or_alive (lethal).</summary>
        public const string WantedDeadOrAlive = "wanted_dead_or_alive";
        /// <summary>Wave E: a wanted warrant expired (state back to clear).</summary>
        public const string Evaded = "evaded";
        /// <summary>Wave F: clean cash moved into the bank (GameManager.TryBankDeposit).</summary>
        public const string BankDeposit = "bank_deposit";
        /// <summary>Wave F: clean cash moved out of the bank (GameManager.TryBankWithdraw).</summary>
        public const string BankWithdraw = "bank_withdraw";
        /// <summary>Wave F: daily bank interest paid at the day rollover (BankRules.ProcessRollover).</summary>
        public const string BankInterest = "bank_interest";
        public const string RivalRaid = "rival_raid";
        public const string SiteFlipped = "site_flipped";
        public const string CityFlipped = "city_flipped";
        public const string TributePaid = "tribute_paid";
        public const string TributeMissed = "tribute_missed";
        /// <summary>Wave G2 (T-33): the weekly bill was stalled (Respect/Heat hit, default deadline pushed by the grace window).</summary>
        public const string TributeStalled = "tribute_stalled";
        /// <summary>Wave G2 (T-33): the weekly bill defaulted — the enforcement event (strike + Heat; logged with tribute_missed).</summary>
        public const string TributeDefaulted = "tribute_defaulted";
        /// <summary>System 9 (T-01): the player drove their vehicle to another city (GameManager.TryDrive).</summary>
        public const string VehicleDriven = "vehicle_driven";
        /// <summary>System 9 (T-01): the vehicle was refuelled (GameManager.TryRefuel / TryFillUp).</summary>
        public const string VehicleRefueled = "vehicle_refueled";
        /// <summary>System 9 (T-01): a drive was refused because the tank is dry — "Out of fuel — the tank is dry.".</summary>
        public const string VehicleOutOfFuel = "vehicle_out_of_fuel";
        /// <summary>Phase 3 (v13): a Charter strip was collected on the Return track (ReturnTrackRules.Refresh).</summary>
        public const string CharterFragmentFound = "charter_fragment_found";
        /// <summary>Phase 3 (v13): a counter-con proof was collected (proof_box_118 / proof_exhibit_14 / proof_yvette_tape).</summary>
        public const string ProofFound = "proof_found";
        /// <summary>Phase 3 (v13): a Head of the houses was witnessed standing (ReturnTrackRules.Refresh).</summary>
        public const string HeadSecured = "head_secured";
        /// <summary>Phase 3 (v13): a contact entered the web dossier as met (ContactRules.Refresh).</summary>
        public const string ContactMet = "contact_met";
        /// <summary>Phase 3 (v13): a contact flipped to the player's side (ContactRules.Refresh).</summary>
        public const string ContactFlipped = "contact_flipped";
        public const string CopStop = "cop_stop";
        public const string Laundered = "laundered";
        public const string BusinessBought = "business_bought";
        public const string WorkerRecruited = "worker_recruited";
        public const string WorkerQuit = "worker_quit";
        public const string Jailed = "jailed";
        public const string LabUpgraded = "lab_upgraded";
        public const string IrsNotice = "irs_notice";
        public const string IrsAudit = "irs_audit";
        public const string UndercoverBuyer = "undercover_buyer";
        public const string WiretapPlaced = "wiretap_placed";
        public const string LieutenantBetrayed = "lieutenant_betrayed";
        public const string LieutenantHired = "lieutenant_hired";
        public const string LieutenantDismissed = "lieutenant_dismissed";
        public const string LieutenantQuit = "lieutenant_quit";
        public const string ConvoyIntercepted = "convoy_intercepted";
        public const string ConvoyArrived = "convoy_arrived";
        public const string WeighStationInspection = "weigh_station_inspection";
        public const string PillarBribed = "pillar_bribed";
        public const string QuestCompleted = "quest_completed";
        public const string Crisis = "crisis";
        public const string CrisisResolved = "crisis_resolved";
        public const string CityCaptured = "city_captured";
        public const string CityLost = "city_lost";
        // L8-L10
        public const string NemesisSkim = "nemesis_skim";
        public const string NemesisSnitch = "nemesis_snitch";
        public const string NemesisCoup = "nemesis_coup";
        public const string NemesisStrike = "nemesis_strike";
        public const string NemesisDefeated = "nemesis_defeated";
        public const string SitDownBegun = "sitdown_begun";
        public const string SitDownMove = "sitdown_move";
        public const string SitDownResult = "sitdown_result";
        public const string ShellFormed = "shell_formed";
        public const string ShellAudited = "shell_audited";
        public const string ShellLaundered = "shell_laundered";
        public const string LawRaid = "law_raid";
        public const string RicoSeizure = "rico_seizure";
        public const string EvidenceFiled = "evidence_filed";
        public const string EvidenceDismissed = "evidence_dismissed";
        public const string EndingReached = "ending_reached";
        public const string StoryletOffered = "storylet_offered";
        public const string StoryletResolved = "storylet_resolved";
    }

    /// <summary>
    /// Run outcome values stored in PlayerProgress.runOutcome (string, additive, schemaVersion 1).
    /// InProgress until the run ends; Won when the first weekly tribute is paid; Lost on the second
    /// missed tribute (strikesBeforeLoss) or when the player loses the last city they had captured.
    /// Won and Lost are terminal for the slice: both are "run over" and never flip again.
    /// </summary>
    public static class RunOutcomes
    {
        public const string InProgress = "InProgress";
        public const string Won = "Won";
        public const string Lost = "Lost";
        // L9 endings (EndingRules): terminal states of the endgame, same contract as Won / Lost.
        public const string EndingUntouchable = "ending_untouchable";
        public const string EndingKingpin = "ending_kingpin";
        public const string EndingFall = "ending_fall";
        public const string EndingGhost = "ending_ghost";

        /// <summary>True for the four L9 ending ids (Endings).</summary>
        public static bool IsEnding(string outcome)
        {
            return outcome == EndingUntouchable || outcome == EndingKingpin || outcome == EndingFall || outcome == EndingGhost;
        }

        /// <summary>True for every terminal outcome: Won, Lost or one of the four endings.</summary>
        public static bool IsOver(string outcome)
        {
            return outcome == Won || outcome == Lost || IsEnding(outcome);
        }

        /// <summary>
        /// L10: true when an outcome closes the endgame ladder for good — Lost or one of the four
        /// endings. A Won run (the slice's first paid tribute) is NOT closed here: the Heartland
        /// Corridor keeps running after the slice win so city control, storylets, the finale
        /// quests and the L9 endings can still resolve (tribute itself still stops once Won,
        /// TributeRules.ProcessIfDue; Won can never flip to Lost because MarkLost refuses once
        /// IsOver). Used by RunStateRules.Update, StoryletDirector.Evaluate, EndingRules and
        /// GameManager.TryWalkAway.
        /// </summary>
        public static bool IsLadderClosed(string outcome)
        {
            return outcome == Lost || IsEnding(outcome);
        }

        /// <summary>Maps null / empty / unknown values to InProgress; Won, Lost and the endings pass through.</summary>
        public static string Normalise(string outcome)
        {
            if (outcome == Won) return Won;
            if (outcome == Lost) return Lost;
            if (IsEnding(outcome)) return outcome;
            return InProgress;
        }
    }

    /// <summary>
    /// Domain-separation salts for the deterministic RNG: every random draw is seeded from
    /// (key, tick, salt) so that unrelated systems never share or perturb a stream.
    /// </summary>
    public static class RngSalts
    {
        public const int FactionExpansion = 1;
        public const int IntimidateHeat = 2;
        public const int CustomerBudget = 3;
        public const int RivalScheduleRaid = 4;
        public const int MarketDemand = 5;
        public const int Undercover = 6;
        public const int LieutenantBetrayal = 7;
        public const int ConvoyInterdiction = 8;
        public const int WeighStation = 9;
        public const int Crisis = 10;
        public const int LieutenantRoster = 11;
        public const int NemesisSnitch = 12;
        public const int NemesisCoup = 13;
        public const int NemesisStrike = 14;
        public const int SitDown = 15;
        public const int ShellAudit = 16;
        public const int LawTierRaid = 17;
        public const int Deal = 18;
        public const int Regular = 19;
        public const int StaffHire = 20;
        public const int DealerRobbed = 21;
        public const int DealerArrested = 22;
        /// <summary>System 9 (T-01): checkpoint-interrupt roll on a vehicle drive (VehicleRules.CheckpointInterrupt).</summary>
        public const int VehicleCheckpoint = 23;
    }
}
