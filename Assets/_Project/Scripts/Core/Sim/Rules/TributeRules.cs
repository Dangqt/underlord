using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.Core
{
    public enum TributeOutcome
    {
        NotDue = 0,
        Paid = 1,
        Missed = 2,
        /// <summary>Wave G2 (T-33): the week's bill was stalled — resolution deferred to dueTick + tributeStallGraceTicks.</summary>
        Stalled = 3
    }

    /// <summary>
    /// Wave G2 (T-33) — read-only snapshot of the weekly tribute for the Tribute Prompt:
    /// is the bill open awaiting the player's decision (Pay Clean / Stall / Default), the quota,
    /// the due tick and default deadline, and the time left.
    ///   dueNow      the decision window is open (from dueTick - tributeDecisionLeadTicks until
    ///               the deadline, i.e. dueTick, or dueTick + tributeStallGraceTicks after a stall)
    ///   phase       "idle" | "due" | "stalled" | "over"
    ///   paidThisWeek run over (Won/ending) after a paid tribute — tribute collection has stopped
    /// </summary>
    public sealed class TributeStatus
    {
        public bool dueNow = false;
        public bool runOver = false;
        public bool paidThisWeek = false;
        public int quota = 0;
        public int cleanCash = 0;
        public bool canAffordClean = false;
        public long dueTick = 0;
        public long deadlineTick = 0;
        public long ticksLeft = 0;
        public int daysLeft = 0;
        public bool stalled = false;
        public bool canStall = false;
        public long settledTick = 0;
        public string phase = "idle";
    }

    /// <summary>
    /// Weekly tribute rules (plan.html sections 04 and 05) + Wave G2 (T-33) Pay Clean / Stall / Default.
    /// quota = round(baseTribute * (1 + tributeCityScaling * ownedCities)) with
    /// MidpointRounding.AwayFromZero; default $1,000 * (1 + 0.5 * ownedCities) -> 1000, 1500, 2000, ...
    /// ownedCities = cities whose ownerFactionId == OwnerIds.Player.
    ///
    /// Weekly bill: due at Day 7 22:00 (tick 166; every week after). The bill's decision window
    /// opens tributeDecisionLeadTicks (24) before the due tick. During the window:
    ///   Pay Clean (GameManager.TryPayTributeClean / TributeRules.PayClean): clean cash >= quota
    ///       -> cleanCash -= quota, tributesPaid++, +xpTributeHit XP, tribute_paid, settled
    ///       (tributeSettledTick = dueTick; the due tick then skips it), first payment -> Won.
    ///       Refusal when short: "not enough clean cash (need $N)" — dirty/bank never pay.
    ///   Stall (GameManager.TryStallTribute / TributeRules.Stall): pay nothing now; Respect
    ///       -tributeStallRespectPenalty, home city Heat +tributeStallHeatPenalty, the default
    ///       deadline moves to dueTick + tributeStallGraceTicks, once per week (tribute_stalled).
    ///       The bill stays open during the grace window (Pay Clean and Default still work).
    ///   Default (GameManager.TryDefaultTribute / TributeRules.Default, or the deadline arriving
    ///       unpaid): enforcement — strike, home city Heat +strikeHeat, rival aggression bump,
    ///       tribute_missed + tribute_defaulted, run Lost at strikesBeforeLoss (the old
    ///       ProcessIfDue missed path, unchanged).
    /// ProcessIfDue(state, cfg, tick): called every tick by EconomySim. Acts on the due tick
    /// (unless already settled or stalled) and on the grace deadline of a stalled week:
    /// pays from clean cash when affordable (auto-pay, unchanged behaviour), otherwise applies
    /// Default. Returns NotDue off those ticks, Stalled while a stalled week is deferred.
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
            return Quota(state, cfg, null);
        }

        /// <summary>
        /// Weekly quota with the current city's trait (CityTraitRules.ApplyTribute, tributePct)
        /// when a catalog is given: the bill is collected where the player stands at the due
        /// tick / when it is paid. Without a catalog the trait-free base quota is returned.
        /// </summary>
        public static int Quota(WorldState state, BalanceConfig cfg, WorldCatalog catalog)
        {
            int owned = OwnedCityCount(state);
            int paid = (state != null && state.player != null && state.player.tributesPaid > 0) ? state.player.tributesPaid : 0;
            int baseQuota = QuotaForOwnedCities(owned, paid, cfg);
            if (state == null || state.player == null || catalog == null) return baseQuota;
            return CityTraitRules.ApplyTribute(baseQuota, CurrentCityData(state, catalog));
        }

        public static int QuotaForOwnedCities(int ownedCities, BalanceConfig cfg)
        {
            return QuotaForOwnedCities(ownedCities, 0, cfg);
        }

        public static int QuotaForOwnedCities(int ownedCities, int tributesPaid, BalanceConfig cfg)
        {
            if (ownedCities < 0) ownedCities = 0;
            if (tributesPaid < 0) tributesPaid = 0;
            double weeklyEsc = cfg != null && cfg.tributeWeeklyEscalation > 0f ? cfg.tributeWeeklyEscalation : 0.0;
            double raw = cfg.baseTribute * (1.0 + cfg.tributeCityScaling * ownedCities + weeklyEsc * tributesPaid);
            if (raw < 0.0) raw = 0.0;
            return (int)Math.Round(raw, MidpointRounding.AwayFromZero);
        }

        // ------------------------------------------------------------------ decision window helpers

        /// <summary>The next unsettled tribute due tick: the first Day 7 22:00-like tick after tributeSettledTick.</summary>
        public static long NextDueTick(WorldState state, BalanceConfig cfg)
        {
            if (cfg == null) return 0;
            long first = GameClock.TributeDueTick(cfg);
            long week = GameClock.TicksPerWeek(cfg);
            if (week <= 0) week = 1;
            long settled = state != null && state.player != null ? state.player.tributeSettledTick : 0;
            long due = first;
            if (due <= settled) due += ((settled - due) / week + 1) * week;
            return due;
        }

        /// <summary>True when the week of dueTick was stalled (one stall per week).</summary>
        public static bool IsStalled(WorldState state, long dueTick)
        {
            return state != null && state.player != null && dueTick > 0 && state.player.tributeStallDueTick == dueTick;
        }

        /// <summary>Default deadline of the week: dueTick, or dueTick + tributeStallGraceTicks after a stall.</summary>
        public static long DeadlineTick(WorldState state, BalanceConfig cfg, long dueTick)
        {
            if (IsStalled(state, dueTick) && cfg != null) return dueTick + Math.Max(0, cfg.tributeStallGraceTicks);
            return dueTick;
        }

        /// <summary>
        /// True while the bill for the next unsettled week is open: from dueTick -
        /// tributeDecisionLeadTicks (clamped to less than a week) until the deadline (dueTick, or
        /// the stall grace deadline) — and the run is still InProgress.
        /// </summary>
        public static bool IsWindowOpen(WorldState state, BalanceConfig cfg, long tick, out long dueTick, out long deadlineTick)
        {
            dueTick = 0;
            deadlineTick = 0;
            if (state == null || state.player == null || cfg == null) return false;
            if (RunOutcomes.IsOver(state.player.runOutcome)) return false;
            dueTick = NextDueTick(state, cfg);
            deadlineTick = DeadlineTick(state, cfg, dueTick);
            long week = GameClock.TicksPerWeek(cfg);
            long lead = Math.Max(0, cfg.tributeDecisionLeadTicks);
            if (week > 0 && lead > week - 1) lead = week - 1;
            if (lead < 0) lead = 0;
            long openTick = dueTick - lead;
            return tick >= openTick && tick < deadlineTick;
        }

        /// <summary>Read-only snapshot for the Tribute Prompt (see TributeStatus).</summary>
        public static TributeStatus Status(WorldState state, BalanceConfig cfg, long tick, WorldCatalog catalog = null)
        {
            TributeStatus s = new TributeStatus();
            if (state == null || state.player == null || cfg == null) return s;
            PlayerProgress p = state.player;
            s.quota = Quota(state, cfg, catalog);
            s.cleanCash = p.cleanCash;
            s.canAffordClean = p.cleanCash >= s.quota;
            s.runOver = RunOutcomes.IsOver(p.runOutcome);
            s.settledTick = p.tributeSettledTick;
            s.dueTick = NextDueTick(state, cfg);
            s.stalled = IsStalled(state, s.dueTick);
            s.deadlineTick = DeadlineTick(state, cfg, s.dueTick);
            s.paidThisWeek = s.runOver && p.tributesPaid > 0;
            if (s.runOver)
            {
                s.phase = "over";
                s.dueNow = false;
                s.canStall = false;
                return s;
            }
            long due, deadline;
            s.dueNow = IsWindowOpen(state, cfg, tick, out due, out deadline);
            s.canStall = s.dueNow && !s.stalled;
            s.phase = s.dueNow ? (s.stalled ? "stalled" : "due") : "idle";
            if (s.dueNow)
            {
                s.ticksLeft = s.deadlineTick > tick ? s.deadlineTick - tick : 0;
                int days = GameClock.DayOf(s.deadlineTick, cfg) - GameClock.DayOf(tick, cfg);
                s.daysLeft = days > 0 ? days : 0;
            }
            return s;
        }

        // ------------------------------------------------------------------ player verbs (T-33)

        /// <summary>
        /// Pay Clean: while the bill is open, pays the quota from clean cash only. Refusals:
        /// "no tribute due" (window closed / run over), "not enough clean cash (need $N)".
        /// On success: settled (the due tick skips it), +xpTributeHit XP, tribute_paid event,
        /// first payment marks the run Won.
        /// </summary>
        public static CoreResult PayClean(WorldState state, BalanceConfig cfg, long tick, List<WorldEvent> events = null, WorldCatalog catalog = null)
        {
            if (state == null || state.player == null || cfg == null) return CoreResult.Fail("state unavailable");
            if (RunOutcomes.IsOver(state.player.runOutcome)) return CoreResult.Fail("no tribute due");
            long dueTick, deadlineTick;
            if (!IsWindowOpen(state, cfg, tick, out dueTick, out deadlineTick)) return CoreResult.Fail("no tribute due");
            return PayCore(state, cfg, tick, dueTick, events, catalog);
        }

        /// <summary>
        /// Stall: once per week while the bill is open (before the due tick). Pays nothing now;
        /// Respect -tributeStallRespectPenalty, home-city Heat +tributeStallHeatPenalty, the
        /// default deadline moves to dueTick + tributeStallGraceTicks. Refusals:
        /// "no tribute due", "already stalled this week".
        /// </summary>
        public static CoreResult Stall(WorldState state, BalanceConfig cfg, long tick, List<WorldEvent> events = null, WorldCatalog catalog = null)
        {
            if (state == null || state.player == null || cfg == null) return CoreResult.Fail("state unavailable");
            if (RunOutcomes.IsOver(state.player.runOutcome)) return CoreResult.Fail("no tribute due");
            long dueTick, deadlineTick;
            if (!IsWindowOpen(state, cfg, tick, out dueTick, out deadlineTick)) return CoreResult.Fail("no tribute due");
            PlayerProgress p = state.player;
            if (p.tributeStallDueTick == dueTick) return CoreResult.Fail("already stalled this week");
            p.tributeStallDueTick = dueTick;
            int respectPenalty = Math.Max(0, cfg.tributeStallRespectPenalty);
            CityState home = HomeCity(state);
            int heatPenalty = CityTraitRules.ApplyHeatDelta(Math.Max(0, cfg.tributeStallHeatPenalty), HomeCityData(state, catalog, home));
            p.respect = Clamp(p.respect - respectPenalty, cfg.respectMin, cfg.respectMax);
            string homeId = home != null ? home.cityId : (p.homeCityId ?? "");
            if (home != null) home.heat = Clamp(home.heat + heatPenalty, cfg.heatMin, cfg.heatMax);
            long newDeadline = dueTick + Math.Max(0, cfg.tributeStallGraceTicks);
            LogEvent(state, cfg, tick, homeId, WorldEventTypes.TributeStalled,
                "Tribute stalled: Respect -" + respectPenalty.ToString(CultureInfo.InvariantCulture) + ", Heat +" + heatPenalty.ToString(CultureInfo.InvariantCulture)
                + " in " + homeId + "; default deadline tick " + newDeadline.ToString(CultureInfo.InvariantCulture) + ".", events);
            return CoreResult.Ok();
        }

        /// <summary>
        /// Default: declines the open bill now — the enforcement path (strike, home Heat
        /// +strikeHeat, rival aggression bump, tribute_missed + tribute_defaulted, Lost at
        /// strikesBeforeLoss). Refusal: "no tribute due".
        /// </summary>
        public static CoreResult Default(WorldState state, BalanceConfig cfg, long tick, List<WorldEvent> events = null, WorldCatalog catalog = null)
        {
            if (state == null || state.player == null || cfg == null) return CoreResult.Fail("state unavailable");
            if (RunOutcomes.IsOver(state.player.runOutcome)) return CoreResult.Fail("no tribute due");
            long dueTick, deadlineTick;
            if (!IsWindowOpen(state, cfg, tick, out dueTick, out deadlineTick)) return CoreResult.Fail("no tribute due");
            ApplyDefault(state, cfg, tick, dueTick, events, catalog);
            return CoreResult.Ok();
        }

        // ------------------------------------------------------------------ the weekly tick processor

        /// <summary>
        /// Processes the weekly bill when `tick` is its due tick or the grace deadline of a
        /// stalled week. Deterministic; no events raised here (the simulator logs a WorldEvent,
        /// GameManager raises GameEvents). Skips weeks settled early (tributeSettledTick) and
        /// defers stalled weeks (Stalled) until dueTick + tributeStallGraceTicks.
        /// </summary>
        public static TributeOutcome ProcessIfDue(WorldState state, BalanceConfig cfg, long tick, WorldCatalog catalog = null)
        {
            if (state == null || state.player == null || cfg == null) return TributeOutcome.NotDue;
            PlayerProgress player = state.player;
            if (RunOutcomes.IsOver(player.runOutcome)) return TributeOutcome.NotDue; // run already won or lost: no more tribute
            long dueTick;
            if (GameClock.IsTributeDueTick(tick, cfg))
            {
                dueTick = tick;
                if (player.tributeSettledTick >= dueTick) return TributeOutcome.NotDue; // paid / defaulted through a verb
                if (player.tributeStallDueTick == dueTick && cfg.tributeStallGraceTicks > 0) return TributeOutcome.Stalled;
            }
            else if (player.tributeStallDueTick > 0
                && tick == player.tributeStallDueTick + Math.Max(0, cfg.tributeStallGraceTicks)
                && player.tributeSettledTick < player.tributeStallDueTick)
            {
                dueTick = player.tributeStallDueTick;
            }
            else
            {
                return TributeOutcome.NotDue;
            }

            int quota = Quota(state, cfg, catalog);
            if (player.cleanCash >= quota)
            {
                CoreResult paid = PayCore(state, cfg, tick, dueTick, null, catalog);
                return paid.success ? TributeOutcome.Paid : TributeOutcome.NotDue;
            }
            ApplyDefault(state, cfg, tick, dueTick, null, catalog);
            return TributeOutcome.Missed;
        }

        // ------------------------------------------------------------------ internals

        private static CoreResult PayCore(WorldState state, BalanceConfig cfg, long tick, long dueTick, List<WorldEvent> events, WorldCatalog catalog)
        {
            PlayerProgress player = state.player;
            int quota = Quota(state, cfg, catalog);
            if (player.cleanCash < quota)
            {
                return CoreResult.Fail("not enough clean cash (need $" + quota.ToString(CultureInfo.InvariantCulture) + ")");
            }
            player.cleanCash -= quota;
            player.tributesPaid++;
            if (dueTick > player.tributeSettledTick) player.tributeSettledTick = dueTick;
            int xp = CityTraitRules.ApplyXp(cfg.xpTributeHit, CurrentCityData(state, catalog));
            ProgressionSystem.AwardXp(player, xp, cfg, out _);
            LogEvent(state, cfg, tick, player.homeCityId, WorldEventTypes.TributePaid,
                "Tribute paid: " + Money(quota) + " clean.", events);
            int target = cfg.tributesToWin > 0 ? cfg.tributesToWin : 1;
            if (player.tributesPaid >= target) RunStateRules.MarkWon(state, RunStateRules.WinReasonTribute);
            return CoreResult.Ok();
        }

        private static void ApplyDefault(WorldState state, BalanceConfig cfg, long tick, long dueTick, List<WorldEvent> events, WorldCatalog catalog)
        {
            PlayerProgress player = state.player;
            int quota = Quota(state, cfg, catalog);
            int shortfall = quota - player.cleanCash;
            player.strikes++;
            if (dueTick > player.tributeSettledTick) player.tributeSettledTick = dueTick;
            CityState home = HomeCity(state);
            int heatGain = CityTraitRules.ApplyHeatDelta(cfg.strikeHeat, HomeCityData(state, catalog, home));
            if (home != null)
            {
                home.heat = Clamp(home.heat + heatGain, cfg.heatMin, cfg.heatMax);
            }

            if (state.cities != null && cfg.strikeAggressionBump > 0)
            {
                for (int i = 0; i < state.cities.Count; i++)
                {
                    CityState c = state.cities[i];
                    if (c != null) c.rivalAggressionBonus += cfg.strikeAggressionBump;
                }
            }

            LogEvent(state, cfg, tick, player.homeCityId, WorldEventTypes.TributeMissed,
                "Tribute missed by " + Money(shortfall) + " (quota " + Money(quota) + "). Strike " + player.strikes + " of " + cfg.strikesBeforeLoss + "; Heat +" + heatGain + ".", events);
            string homeId = home != null ? home.cityId : (player.homeCityId ?? "");
            LogEvent(state, cfg, tick, homeId, WorldEventTypes.TributeDefaulted,
                "Tribute defaulted: enforcement — strike " + player.strikes.ToString(CultureInfo.InvariantCulture) + " of "
                + cfg.strikesBeforeLoss.ToString(CultureInfo.InvariantCulture) + ", Heat +" + heatGain.ToString(CultureInfo.InvariantCulture)
                + " in " + homeId + ".", events);
            if (cfg.strikesBeforeLoss > 0 && player.strikes >= cfg.strikesBeforeLoss)
            {
                RunStateRules.MarkLost(state, RunStateRules.LossReasonStrikes(cfg));
            }
        }

        private static CityData CurrentCityData(WorldState state, WorldCatalog catalog)
        {
            if (state == null || state.player == null || catalog == null) return null;
            return catalog.FindCity(state.player.currentCityId);
        }

        private static CityData HomeCityData(WorldState state, WorldCatalog catalog, CityState home)
        {
            if (catalog == null) return null;
            if (home != null && !string.IsNullOrEmpty(home.cityId)) return catalog.FindCity(home.cityId);
            return state != null && state.player != null ? catalog.FindCity(state.player.homeCityId) : null;
        }

        private static CityState HomeCity(WorldState state)
        {
            PlayerProgress player = state.player;
            CityState home = state.FindCity(player.homeCityId);
            if (home == null && state.cities != null && state.cities.Count > 0) home = state.cities[0];
            return home;
        }

        private static void LogEvent(WorldState state, BalanceConfig cfg, long tick, string cityId, string type, string summary, List<WorldEvent> events)
        {
            WorldEvent evt = new WorldEvent(tick, cityId, type, OwnerIds.Player, "", summary);
            state.AddEvent(evt, cfg.maxEventLogEntries);
            if (events != null) events.Add(evt);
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
