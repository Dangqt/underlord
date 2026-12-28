using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>The four shell tiers (L8 ids — contract, index 0..3 in BalanceConfig shell lists).</summary>
    public static class ShellTiers
    {
        public const string CornerStore = "corner_store";
        public const string HoldingCo = "holding_co";
        public const string Trust = "trust";
        public const string Foundation = "foundation";

        public static readonly string[] All = { CornerStore, HoldingCo, Trust, Foundation };
    }

    /// <summary>
    /// Shell-company laundering (L8). Pure, engine-free, deterministic.
    ///
    /// PlayerProgress.shells holds ShellState { tierId, cityId, formedTick, audited }. The four
    /// tiers index BalanceConfig lists: setup cost (clean cash) shellSetupCosts { 500, 1500, 4000,
    /// 10000 }, daily laundering capacity shellDailyCapacities { 200, 600, 2000, 8000 }, daily
    /// audit risk shellAuditRiskPerMille { 10, 20, 30, 50 } (1% / 2% / 3% / 5%).
    ///
    ///   GameManager.TryFormShell(cityId, tierId)  charges SetupCost (clean cash), appends the
    ///       shell (formedTick = tickIndex), logs ShellFormed.
    ///   LaunderDaily (EconomySim day rollover, after the front laundering): converts
    ///       min(total capacity, dirtyCash) dirty -> clean, adds to totalLaundered, logs
    ///       ShellLaundered "Shell companies laundered $X dirty into clean cash.".
    ///   ProcessAudits (EconomySim day rollover): per shell deterministically
    ///       DeterministicRng(cityId + "|" + tierId, tick, RngSalts.ShellAudit).NextInt(1000) &lt;
    ///       audit risk -> shell.audited++, seize floor(dirtyCash * shellAuditSeizeFraction 0.10),
    ///       log ShellAudited ("&lt;Tier&gt; shell in &lt;City&gt; audited: $X seized.") and file the
    ///       ledger evidence node ev_05.
    ///   TaxRules.DailyGain: a city with at least one shell has its gain multiplied by
    ///       (1 - shellAuditHeatReduction 0.25).
    /// </summary>
    public static class ShellRules
    {
        private static readonly string[] Labels = { "Corner Store shell", "Holding Co shell", "Trust", "Foundation" };

        /// <summary>0..3 for a shell tier id, -1 when unknown.</summary>
        public static int TierIndex(string tierId)
        {
            if (string.IsNullOrEmpty(tierId)) return -1;
            for (int i = 0; i < ShellTiers.All.Length; i++)
            {
                if (ShellTiers.All[i] == tierId) return i;
            }
            return -1;
        }

        public static string LabelOf(string tierId)
        {
            int index = TierIndex(tierId);
            return index >= 0 ? Labels[index] : "shell";
        }

        private static int ListValue(List<int> list, int index)
        {
            if (list == null || index < 0 || index >= list.Count) return 0;
            return list[index];
        }

        /// <summary>Setup cost in clean cash for a tier (0 for an unknown tier).</summary>
        public static int SetupCost(string tierId, BalanceConfig cfg)
        {
            if (cfg == null) return 0;
            return Math.Max(0, ListValue(cfg.shellSetupCosts, TierIndex(tierId)));
        }

        /// <summary>Daily dirty -> clean capacity of one shell of this tier (0 for an unknown tier).</summary>
        public static int DailyCapacity(string tierId, BalanceConfig cfg)
        {
            if (cfg == null) return 0;
            return Math.Max(0, ListValue(cfg.shellDailyCapacities, TierIndex(tierId)));
        }

        /// <summary>Daily audit risk in per mille (10/20/30/50 = 1%/2%/3%/5%) for a tier (0 for an unknown tier).</summary>
        public static int AuditRiskPerMille(string tierId, BalanceConfig cfg)
        {
            if (cfg == null) return 0;
            return Math.Max(0, ListValue(cfg.shellAuditRiskPerMille, TierIndex(tierId)));
        }

        /// <summary>Number of shells the player has formed.</summary>
        public static int Count(WorldState state)
        {
            return state != null && state.player != null && state.player.shells != null ? state.player.shells.Count : 0;
        }

        /// <summary>True when the player has at least one shell in the city.</summary>
        public static bool HasShellInCity(WorldState state, string cityId)
        {
            if (state == null || state.player == null || state.player.shells == null || string.IsNullOrEmpty(cityId)) return false;
            for (int i = 0; i < state.player.shells.Count; i++)
            {
                ShellState s = state.player.shells[i];
                if (s != null && s.cityId == cityId) return true;
            }
            return false;
        }

        /// <summary>Summed daily laundering capacity of every shell the player owns.</summary>
        public static int TotalDailyCapacity(WorldState state, BalanceConfig cfg)
        {
            if (state == null || state.player == null || state.player.shells == null || cfg == null) return 0;
            long total = 0;
            for (int i = 0; i < state.player.shells.Count; i++)
            {
                ShellState s = state.player.shells[i];
                if (s != null) total += DailyCapacity(s.tierId, cfg);
            }
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        /// <summary>
        /// Day rollover: converts up to the shells' total daily capacity from dirty to clean cash
        /// (never above dirtyCash), adds to totalLaundered and logs ShellLaundered. Returns clean
        /// dollars produced.
        /// </summary>
        public static int LaunderDaily(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || state.player == null || cfg == null) return 0;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return 0;
            if (state.player.dirtyCash <= 0) return 0;
            int capacity = TotalDailyCapacity(state, cfg);
            if (capacity <= 0) return 0;
            int convert = Math.Min(capacity, state.player.dirtyCash);
            if (convert <= 0) return 0;
            state.player.dirtyCash -= convert;
            state.player.cleanCash += convert;
            state.player.totalLaundered += convert;
            SimLog.Add(state, cfg, tick, state.player.homeCityId, WorldEventTypes.ShellLaundered, "shell", OwnerIds.Player,
                "Shell companies laundered $" + SimLog.N(convert) + " dirty into clean cash.");
            return convert;
        }

        /// <summary>
        /// Day rollover: rolls an audit for every shell (deterministic per shell + tick). An
        /// audited shell increments its audited count, seizes floor(dirtyCash *
        /// shellAuditSeizeFraction), logs ShellAudited and files the ledger evidence node ev_05.
        /// Returns the number of shells audited.
        /// </summary>
        public static int ProcessAudits(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || state.player == null || cfg == null || state.player.shells == null) return 0;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return 0;
            int audits = 0;
            for (int i = 0; i < state.player.shells.Count; i++)
            {
                ShellState shell = state.player.shells[i];
                if (shell == null) continue;
                int risk = AuditRiskPerMille(shell.tierId, cfg);
                if (risk <= 0) continue;
                DeterministicRng rng = DeterministicRng.Create((shell.cityId ?? "") + "|" + (shell.tierId ?? ""), tick, RngSalts.ShellAudit);
                if (rng.NextInt(1000) >= risk) continue;
                shell.audited++;
                int seized = 0;
                if (state.player.dirtyCash > 0)
                {
                    double fraction = cfg.shellAuditSeizeFraction;
                    if (fraction < 0.0) fraction = 0.0;
                    if (fraction > 1.0) fraction = 1.0;
                    seized = (int)Math.Floor(state.player.dirtyCash * fraction + 1e-9);
                    if (seized > state.player.dirtyCash) seized = state.player.dirtyCash;
                    if (seized < 0) seized = 0;
                    state.player.dirtyCash -= seized;
                }
                SimLog.Add(state, cfg, tick, shell.cityId, WorldEventTypes.ShellAudited, "irs", OwnerIds.Player,
                    LabelOf(shell.tierId) + " in " + CityLabel(catalog, shell.cityId) + " audited: $" + SimLog.N(seized) + " seized.");
                CaseFileRules.AddEvidence(state, cfg, "ev_05", tick);
                audits++;
            }
            return audits;
        }

        private static string CityLabel(WorldCatalog catalog, string cityId)
        {
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }
    }
}
