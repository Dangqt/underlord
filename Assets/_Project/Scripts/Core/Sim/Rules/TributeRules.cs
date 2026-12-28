using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.Core
{
    public enum TributeOutcome
    {
        NotDue = 0,
        Paid = 1,
        Missed = 2
    }

    /// <summary>
    /// Weekly tribute rules (plan.html sections 04 and 05).
    /// quota = round(baseTribute * (1 + tributeCityScaling * ownedCities)) with
    /// MidpointRounding.AwayFromZero; default $1,000 * (1 + 0.5 * ownedCities) -> 1000, 1500, 2000, ...
    /// ownedCities = cities whose ownerFactionId is OwnerIds.Player.
    /// Paid from clean cash only at Day 7 22:00 (tick 166; every week after). Miss once -> strike:
    /// Heat +strikeHeat in the home city, rival aggression bump in every city.
    /// Run outcome (T-034): the FIRST paid tribute (tributesPaid 0 -> 1) wins the run
    /// (RunStateRules.MarkWon); when the strike count reaches strikesBeforeLoss the run is lost
    /// (RunStateRules.MarkLost). Once Won or Lost, ProcessIfDue does nothing (no further tribute,
    /// no strikes, no events). TributeOutcome.NotDue is returned for an already-finished run.
    /// </summary>
    public static class TributeRules
    {
        public static int OwnedCityCount(WorldState state)
        {
            if (state == null || state.cities == null) return 0;
            int owned = 0;
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState c = state.cities[i];
                if (c != null && c.ownerFactionId == OwnerIds.Player) owned++;
            }
            return owned;
        }

        public static int Quota(WorldState state, BalanceConfig cfg)
        {
            return QuotaForOwnedCities(OwnedCityCount(state), cfg);
        }

        public static int QuotaForOwnedCities(int ownedCities, BalanceConfig cfg)
        {
            if (ownedCities < 0) ownedCities = 0;
            double raw = cfg.baseTribute * (1.0 + cfg.tributeCityScaling * ownedCities);
            if (raw < 0.0) raw = 0.0;
            return (int)Math.Round(raw, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Processes the tribute if `tick` is a tribute-due tick. Deterministic; no events raised
        /// here (the simulator logs a WorldEvent, GameManager raises GameEvents).
        /// </summary>
        public static TributeOutcome ProcessIfDue(WorldState state, BalanceConfig cfg, long tick)
        {
            if (state == null || cfg == null || state.player == null) return TributeOutcome.NotDue;
            if (!GameClock.IsTributeDueTick(tick, cfg)) return TributeOutcome.NotDue;
            PlayerProgress player = state.player;
            if (RunOutcomes.IsOver(player.runOutcome)) return TributeOutcome.NotDue; // run already won or lost: no more tribute

            int quota = Quota(state, cfg);
            if (player.cleanCash >= quota)
            {
                player.cleanCash -= quota;
                player.tributesPaid++;
                ProgressionSystem.AwardXp(player, cfg.xpTributeHit, cfg, out _);
                state.AddEvent(new WorldEvent(
                    tick,
                    player.homeCityId,
                    WorldEventTypes.TributePaid,
                    OwnerIds.Player,
                    "",
                    "Tribute paid: " + Money(quota) + " clean."), cfg.maxEventLogEntries);
                if (player.tributesPaid == 1) RunStateRules.MarkWon(state, RunStateRules.WinReasonTribute);
                return TributeOutcome.Paid;
            }

            // Missed: strike.
            int shortfall = quota - player.cleanCash;
            player.strikes++;
            CityState home = state.FindCity(player.homeCityId);
            if (home == null && state.cities != null && state.cities.Count > 0) home = state.cities[0];
            if (home != null)
            {
                home.heat = Clamp(home.heat + cfg.strikeHeat, cfg.heatMin, cfg.heatMax);
            }

            if (state.cities != null && cfg.strikeAggressionBump > 0)
            {
                for (int i = 0; i < state.cities.Count; i++)
                {
                    CityState c = state.cities[i];
                    if (c != null) c.rivalAggressionBonus += cfg.strikeAggressionBump;
                }
            }

            state.AddEvent(new WorldEvent(
                tick,
                player.homeCityId,
                WorldEventTypes.TributeMissed,
                OwnerIds.Player,
                "",
                "Tribute missed by " + Money(shortfall) + " (quota " + Money(quota) + "). Strike " + player.strikes + " of " + cfg.strikesBeforeLoss + "; Heat +" + cfg.strikeHeat + "."), cfg.maxEventLogEntries);
            if (cfg.strikesBeforeLoss > 0 && player.strikes >= cfg.strikesBeforeLoss)
            {
                RunStateRules.MarkLost(state, RunStateRules.LossReasonStrikes(cfg));
            }
            return TributeOutcome.Missed;
        }

        public static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static string Money(int dollars)
        {
            return "$" + dollars.ToString(CultureInfo.InvariantCulture);
        }
    }
}
