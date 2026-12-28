using System;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>
    /// Run outcome rules (plan.html sections 04 / 08 M3 + M7; T-034) and the end-of-tick city
    /// control finalisation.
    ///
    /// State: PlayerProgress.runOutcome ("InProgress" | "Won" | "Lost" | an L9 ending id,
    /// RunOutcomes) and PlayerProgress.runOutcomeReason. Won and Lost are terminal for the slice:
    /// once Won the outcome never flips to Lost, tribute stops being collected, and — since L10 —
    /// Update() keeps re-evaluating city control after Won so the Heartland Corridor ladder can
    /// still resolve (Lost and the four endings freeze Update() completely; the rest of the
    /// world keeps ticking deterministically so saves stay valid).
    ///
    /// Win  : the FIRST weekly tribute that is actually paid (player.tributesPaid 0 -> 1) at a
    ///        tribute-due tick (Day 7 22:00, tick 166 with defaults) -> Won, reason
    ///        WinReasonTribute. A missed week 1 (one strike) can still be won by paying week 2.
    /// Lost : strikes reach BalanceConfig.strikesBeforeLoss (2) -> Lost, reason LossReasonStrikes
    ///        (set in TributeRules when the strike lands, and re-checked by EvaluateLoss); OR the
    ///        player has owned at least one city (capturedCityIds non-empty) and now owns zero
    ///        (OwnedCityCount == 0) -> Lost, reason LossReasonLastCity. A player who has never
    ///        owned a city is never lost by this rule (the slice's Spur-only path must be winnable).
    /// </summary>
    public static class RunStateRules
    {
        public const string WinReasonTribute = "Tribute paid — the bosses are pleased.";
        public const string LossReasonLastCity = "Lost the last city — the empire is gone.";

        public static string LossReasonStrikes(BalanceConfig cfg)
        {
            int strikes = cfg != null ? cfg.strikesBeforeLoss : 0;
            return "Missed " + strikes.ToString(CultureInfo.InvariantCulture) + " tributes — the bosses cut you loose.";
        }

        /// <summary>Marks the run Won when it is still InProgress. False (no change) when already Won or Lost.</summary>
        public static bool MarkWon(WorldState state, string reason)
        {
            PlayerProgress p = state != null ? state.player : null;
            if (p == null || RunOutcomes.IsOver(p.runOutcome)) return false;
            p.runOutcome = RunOutcomes.Won;
            p.runOutcomeReason = reason ?? "";
            return true;
        }

        /// <summary>Marks the run Lost when it is still InProgress. False (no change) when already Won or Lost.</summary>
        public static bool MarkLost(WorldState state, string reason)
        {
            PlayerProgress p = state != null ? state.player : null;
            if (p == null || RunOutcomes.IsOver(p.runOutcome)) return false;
            p.runOutcome = RunOutcomes.Lost;
            p.runOutcomeReason = reason ?? "";
            return true;
        }

        /// <summary>
        /// Checks the two loss conditions (strikes threshold; zero cities after having owned one)
        /// and marks the run Lost. Returns true when the run ended in this call. Idempotent.
        /// </summary>
        public static bool EvaluateLoss(WorldState state, BalanceConfig cfg)
        {
            if (state == null || cfg == null || state.player == null) return false;
            PlayerProgress p = state.player;
            if (RunOutcomes.IsOver(p.runOutcome)) return false;
            if (cfg.strikesBeforeLoss > 0 && p.strikes >= cfg.strikesBeforeLoss) return MarkLost(state, LossReasonStrikes(cfg));
            bool hasEverOwnedCity = p.capturedCityIds != null && p.capturedCityIds.Count > 0;
            if (hasEverOwnedCity && TributeRules.OwnedCityCount(state) == 0) return MarkLost(state, LossReasonLastCity);
            return false;
        }

        /// <summary>
        /// End-of-tick finalisation (called from WorldSimulator after LawSim, before
        /// StoryletDirector): re-evaluates city control for every city (CityControlRules:
        /// capture / HQ-loss flip-back / rival flips, events, capturedCityIds, first-capture XP),
        /// then evaluates the loss conditions. No-op once the outcome is Lost or an L9 ending
        /// (RunOutcomes.IsLadderClosed); a Won run keeps updating city control (EvaluateLoss
        /// still refuses to mark Lost because Won is IsOver). Returns true when the run ended in
        /// this call. Raises no events (GameManager diffs the outcome and events).
        /// </summary>
        public static bool Update(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || cfg == null || catalog == null || state.player == null) return false;
            if (RunOutcomes.IsLadderClosed(state.player.runOutcome)) return false;
            if (state.cities != null)
            {
                for (int i = 0; i < state.cities.Count; i++)
                {
                    CityControlRules.ProcessCity(state, state.cities[i], catalog, cfg, tick);
                }
            }
            return EvaluateLoss(state, cfg);
        }
    }
}
