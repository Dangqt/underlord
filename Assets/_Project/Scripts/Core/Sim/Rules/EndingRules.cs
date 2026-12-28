using System;

namespace Underlord.Core
{
    /// <summary>The four L9 endings (contract ids; terminal RunOutcomes values).</summary>
    public static class Endings
    {
        public const string Untouchable = RunOutcomes.EndingUntouchable;
        public const string Kingpin = RunOutcomes.EndingKingpin;
        public const string Fall = RunOutcomes.EndingFall;
        public const string Ghost = RunOutcomes.EndingGhost;

        public static readonly string[] All = { Untouchable, Kingpin, Fall, Ghost };

        public static bool IsEnding(string id)
        {
            return RunOutcomes.IsEnding(id);
        }

        public static string LabelFor(string endingId)
        {
            switch (endingId)
            {
                case Untouchable: return "Untouchable";
                case Kingpin: return "Kingpin";
                case Fall: return "Fall";
                case Ghost: return "Ghost";
                default: return "";
            }
        }
    }

    /// <summary>
    /// L9 endings. Pure, engine-free, deterministic. An ending sets PlayerProgress.runOutcome to
    /// the ending id (RunOutcomes.IsOver -> terminal, like Won / Lost), sets runOutcomeReason to
    /// the display line and logs an EndingReached event. Precedence (EndingRules.OutcomeFor):
    ///   1. ending_fall         case weight >= caseWeightFallThreshold (18) with the RICO tier
    ///                          active (LawTierRules.TierFor in the current/any city ==
    ///                          rico_task_force; weight >= 18 implies >= lawTierRicoCaseWeight 12).
    ///   2. ending_kingpin      PlayerProgress.finaleComplete and (shells count >=
    ///                          endingKingpinShells (2) or totalLaundered >=
    ///                          endingKingpinLaunderTotal (10000)).
    ///   3. ending_untouchable  the player controls every city (every CityState.ownerFactionId ==
    ///                          OwnerIds.Player) and case weight < caseWeightFallThreshold.
    ///   4. ending_ghost        NOT automatic: only through GameManager.TryWalkAway() when dirty
    ///                          cash >= endingGhostDirtyCash (5000).
    /// EndingRules.Evaluate is called at the end of every WorldSimulator tick (and after
    /// TryClaimQuest). It runs while the outcome is InProgress OR Won — the slice's first paid
    /// tribute ("Won") is not the end of the Heartland Corridor, so a Won run can still resolve
    /// into one of the endings (the ending then replaces Won as the terminal outcome) — and
    /// no-ops once the outcome is Lost or already an ending (RunOutcomes.IsLadderClosed), so the
    /// first ending / Lost sticks. GameManager.TryWalkAway applies ending_ghost directly (allowed
    /// from InProgress or Won) and raises the run-ended event itself.
    /// </summary>
    public static class EndingRules
    {
        public const string ReasonFall = "The case file convicts you - the feds take the empire.";
        public const string ReasonKingpin = "The finale is yours - the syndicate answers to you.";
        public const string ReasonUntouchable = "Every city, no case - nobody can touch you.";
        public const string ReasonGhost = "You walk away with the cash.";

        /// <summary>
        /// Phase 3 (v13) — per-character epilogue for an ending (characterId x endingId, 20 x 4).
        /// Falls back to the fixed generic epilogue for a legacy run ("" / unknown character id);
        /// "" for an unknown ending id. See CharacterEpilogues.
        /// </summary>
        public static string Epilogue(string endingId, string characterId)
        {
            return CharacterEpilogues.Epilogue(endingId, characterId);
        }

        /// <summary>Per-character epilogue; a null/empty characterId falls back to the state's playable character.</summary>
        public static string Epilogue(string endingId, string characterId, WorldState state)
        {
            string id = characterId;
            if (string.IsNullOrEmpty(id) && state != null && state.player != null) id = state.player.characterId;
            return CharacterEpilogues.Epilogue(endingId, id);
        }

        /// <summary>The fixed generic epilogue for an ending (shown for legacy runs); "" for an unknown id.</summary>
        public static string GenericEpilogue(string endingId)
        {
            return CharacterEpilogues.Generic(endingId);
        }

        public static string ReasonFor(string endingId)
        {
            switch (endingId)
            {
                case Endings.Fall: return ReasonFall;
                case Endings.Kingpin: return ReasonKingpin;
                case Endings.Untouchable: return ReasonUntouchable;
                case Endings.Ghost: return ReasonGhost;
                default: return "";
            }
        }

        /// <summary>True when every city in the state is player-owned (and there is at least one).</summary>
        public static bool ControlsEveryCity(WorldState state)
        {
            if (state == null || state.cities == null || state.cities.Count == 0) return false;
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState city = state.cities[i];
                if (city == null || city.ownerFactionId != OwnerIds.Player) return false;
            }
            return true;
        }

        /// <summary>The ending the state currently qualifies for (fall > kingpin > untouchable), or "" when none.</summary>
        public static string OutcomeFor(WorldState state, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (state == null || state.player == null || cfg == null) return "";
            int weight = CaseFileRules.TotalWeight(state);
            if (weight >= cfg.caseWeightFallThreshold && weight >= cfg.lawTierRicoCaseWeight)
            {
                string cityId = state.player.currentCityId ?? "";
                if (LawTierRules.TierFor(state, cityId, cfg, catalog) == LawTiers.RicoTaskForce) return Endings.Fall;
            }
            if (state.player.finaleComplete)
            {
                int shells = ShellRules.Count(state);
                if (shells >= cfg.endingKingpinShells || state.player.totalLaundered >= cfg.endingKingpinLaunderTotal) return Endings.Kingpin;
            }
            if (weight < cfg.caseWeightFallThreshold && ControlsEveryCity(state)) return Endings.Untouchable;
            return "";
        }

        /// <summary>
        /// Tick evaluation: when the run is still InProgress and OutcomeFor returns an ending,
        /// sets runOutcome / runOutcomeReason and logs EndingReached. Returns the ending id or "".
        /// </summary>
        public static string Evaluate(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || state.player == null || cfg == null) return "";
            if (RunOutcomes.IsLadderClosed(state.player.runOutcome)) return "";
            string ending = OutcomeFor(state, cfg, catalog);
            if (string.IsNullOrEmpty(ending)) return "";
            state.player.runOutcome = ending;
            state.player.runOutcomeReason = ReasonFor(ending);
            SimLog.Add(state, cfg, tick, state.player.currentCityId, WorldEventTypes.EndingReached, "ending", ending,
                "Ending reached: " + Endings.LabelFor(ending) + " - " + ReasonFor(ending));
            return ending;
        }

        /// <summary>
        /// Phase 3 Reading — applies a CHOSEN ending (one of Endings.All) directly: the Reading
        /// council path (GameManager.TryChooseEnding validates the Return track: readyForReading +
        /// not locked by a forced head). Allowed while the ladder is still open (InProgress or the
        /// slice's Won — RunOutcomes.IsLadderClosed is false); sets runOutcome / runOutcomeReason
        /// and logs ending_reached ("Ending reached: &lt;Label&gt; - &lt;Reason&gt;"). Returns false
        /// for an unknown ending id or a closed run (Lost / already an ending). Pure; the caller
        /// raises the bus events.
        /// </summary>
        public static bool ApplyChosen(WorldState state, BalanceConfig cfg, string endingId, long tick)
        {
            if (state == null || state.player == null || cfg == null) return false;
            if (!RunOutcomes.IsEnding(endingId)) return false;
            if (RunOutcomes.IsLadderClosed(state.player.runOutcome)) return false;
            state.player.runOutcome = endingId;
            state.player.runOutcomeReason = ReasonFor(endingId);
            SimLog.Add(state, cfg, tick, state.player.currentCityId, WorldEventTypes.EndingReached, "ending", endingId,
                "Ending reached: " + Endings.LabelFor(endingId) + " - " + ReasonFor(endingId));
            return true;
        }

        /// <summary>
        /// Walk away with the cash: applies ending_ghost when dirty cash >= endingGhostDirtyCash and
        /// the run is still InProgress. Does not log (GameManager.TryWalkAway logs + raises).
        /// </summary>
        public static bool WalkAway(WorldState state, BalanceConfig cfg)
        {
            if (state == null || state.player == null || cfg == null) return false;
            if (RunOutcomes.IsLadderClosed(state.player.runOutcome)) return false;
            if (state.player.dirtyCash < cfg.endingGhostDirtyCash) return false;
            state.player.runOutcome = Endings.Ghost;
            state.player.runOutcomeReason = ReasonGhost;
            return true;
        }
    }
}
