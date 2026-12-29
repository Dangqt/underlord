using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>Wave E (v10) — law-enforcement escalation state ids on PlayerProgress.investigationState.</summary>
    public static class InvestigationStates
    {
        public const string Clear = "clear";
        public const string Investigating = "investigating";
        public const string UnderArrest = "under_arrest";
        public const string Wanted = "wanted";
        public const string WantedDeadOrAlive = "wanted_dead_or_alive";

        public static bool IsKnown(string state)
        {
            return state == Clear || state == Investigating || state == UnderArrest || state == Wanted || state == WantedDeadOrAlive;
        }

        /// <summary>Unknown / empty state normalises to Clear.</summary>
        public static string Normalise(string state)
        {
            return IsKnown(state) ? state : Clear;
        }
    }

    /// <summary>Wave E — what a contraband scan found in the hotbar and trunk containers.</summary>
    public sealed class ContrabandScan
    {
        public int hotbarPackUnits = 0;
        public int hotbarUnits = 0;
        public int trunkPackUnits = 0;
        public int trunkUnits = 0;
        public List<string> distinctProducts = new List<string>();

        public int TotalUnits { get { return hotbarUnits + trunkUnits; } }
        public int TotalPackUnits { get { return hotbarPackUnits + trunkPackUnits; } }
    }

    /// <summary>Wave E — result of GameManager.ResolveFrisk / ResolveCapture.</summary>
    public sealed class FriskResult
    {
        public bool success = true;
        public string error = "";
        /// <summary>"passed" | "caught" | "resisted_wanted".</summary>
        public string outcome = "";
        public int confiscatedHotbarPackUnits = 0;
        public int confiscatedHotbarUnits = 0;
        public int confiscatedTrunkPackUnits = 0;
        public int confiscatedTrunkUnits = 0;
        public int fine = 0;
        public int jailTicks = 0;
        public int heatAdded = 0;
        public int newInvestigationHeat = 0;
        public string newState = InvestigationStates.Clear;
    }

    /// <summary>
    /// Wave E (v10) — system 8: law enforcement and wanted escalation. Pure, deterministic.
    ///
    /// State (PlayerProgress): investigationState (InvestigationStates: clear / investigating /
    /// under_arrest / wanted / wanted_dead_or_alive), investigationHeat 0..100 (suspicion,
    /// separate from city Heat), wantedUntilTick, lastFriskTick.
    ///
    /// Tick(state, cfg, catalog, tick, currentCityId) — called from LawSim every tick:
    ///   suspicion : +curfewSuspicionPerTick while ScheduleRules.IsCurfew(tick) and not jailed
    ///               (tick &gt;= jailUntilTick), capped 0..100; -suspicionDecayPerDay at a day
    ///               rollover unless wanted / wanted_dead_or_alive / under_arrest.
    ///   clear:            -&gt; investigating when investigationHeat &gt;= investigatingThreshold OR
    ///                     current city Heat &gt;= copsHeatThreshold (logs investigating).
    ///   investigating:    -&gt; under_arrest when investigationHeat &gt;= arrestSuspicionThreshold
    ///                     (jailUntilTick = max(jail, tick + friskJailTicks), investigationHeat =
    ///                     arrestSuspicionReset, logs frisk_caught "Arrested ...").
    ///   investigating / under_arrest -&gt; wanted when city Heat &gt;= wantedHeatFloor
    ///                     (wantedUntilTick = tick + wantedDurationTicks, logs wanted_escalated).
    ///   under_arrest:     while tick &lt; jailUntilTick stays; once out -&gt; investigating if
    ///                     city Heat &gt;= copsHeatThreshold or heat &gt;= investigatingThreshold,
    ///                     else clear.
    ///   wanted:           -&gt; wanted_dead_or_alive when city Heat &gt;= assaultLethalHeat (logs
    ///                     wanted_dead_or_alive); -&gt; clear (evaded) when tick &gt;= wantedUntilTick
    ///                     AND city Heat &lt; wantedClearHeat.
    ///   wanted_dead_or_alive -&gt; wanted when city Heat &lt; wantedDeadOrAliveClearHeat
    ///                     (wantedUntilTick = tick + wantedDurationTicks); capture (ResolveFrisk
    ///                     caught) -&gt; under_arrest + jail.
    ///
    /// TryAssaultOfficer(lethal) — non-lethal shove: Heat + assaultShoveHeat and state Wanted
    /// (wantedUntilTick refreshed); lethal: Heat + assaultLethalHeatGain (assaultLethalHeatGain)
    /// and state wanted_dead_or_alive. No jail immediately.
    ///
    /// ScanContraband: hotbar = every PlayerProgress.bottles stack (pack units = count, units = count x
    /// UnitsPerPack(tier)); trunk = every ContainerState of kind "trunk" (owner player or empty)
    /// stacks; distinctProducts = productId / itemId strings, first-seen order.
    ///
    /// ResolveFrisk(state, cfg, catalog, tick, cityId, resisted):
    ///   resisted (and friskResistEscalates): no search completes, nothing confiscated; Heat +=
    ///     assaultShoveHeat; state -&gt; wanted (or stays wanted_dead_or_alive); wantedUntilTick =
    ///     tick + wantedDurationTicks; outcome "resisted_wanted".
    ///   contraband units &gt;= friskContrabandUnitsThreshold: confiscate friskConfiscateFraction of
    ///     every hotbar stack (ceil count, fraction &gt;= 1 = all) and every trunk stack; fine =
    ///     min(friskFineCap, floor(dirtyCash x friskFinePercent / 100)); jailUntilTick = max(jail,
    ///     tick + friskJailTicks); state = under_arrest; investigationHeat = arrestSuspicionReset;
    ///     wantedUntilTick = 0; outcome "caught".
    ///   otherwise: outcome "passed"; a standing wanted / wanted_dead_or_alive warrant is kept,
    ///     else state = investigating if city Heat &gt;= copsHeatThreshold or investigationHeat &gt;=
    ///     investigatingThreshold, else clear. lastFriskTick = tick on every outcome.
    /// </summary>
    public static class InvestigationRules
    {
        /// <summary>Adds suspicion (clamped 0..100). Returns the new investigationHeat.</summary>
        public static int ReportSuspicion(WorldState state, BalanceConfig cfg, int amount)
        {
            if (state == null || state.player == null) return 0;
            int next = state.player.investigationHeat + amount;
            if (next < 0) next = 0;
            if (next > 100) next = 100;
            state.player.investigationHeat = next;
            return next;
        }

        /// <summary>Per-tick state machine (called from LawSim after the Heat decay / jail booking).</summary>
        public static void Tick(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick, string currentCityId)
        {
            if (state == null || state.player == null || cfg == null) return;
            PlayerProgress p = state.player;
            string stateId = InvestigationStates.Normalise(p.investigationState);
            CityState city = string.IsNullOrEmpty(currentCityId) ? null : state.FindCity(currentCityId);
            int cityHeat = city != null ? city.heat : 0;
            bool jailed = tick < p.jailUntilTick;
            bool curfew = ScheduleRules.IsCurfew(tick, cfg);

            // 1. Suspicion: curfew exposure (+ per tick while not jailed), decay at the day rollover
            //    unless wanted / wanted_dead_or_alive / under_arrest.
            if (curfew && !jailed && cfg.curfewSuspicionPerTick != 0)
            {
                int next = p.investigationHeat + cfg.curfewSuspicionPerTick;
                if (next < 0) next = 0;
                if (next > 100) next = 100;
                p.investigationHeat = next;
            }
            if (GameClock.IsDayRolloverTick(tick, cfg)
                && stateId != InvestigationStates.Wanted && stateId != InvestigationStates.WantedDeadOrAlive
                && stateId != InvestigationStates.UnderArrest && cfg.suspicionDecayPerDay != 0)
            {
                int next = p.investigationHeat - cfg.suspicionDecayPerDay;
                if (next < 0) next = 0;
                if (next > 100) next = 100;
                p.investigationHeat = next;
            }

            // 2. State transitions.
            switch (stateId)
            {
                case InvestigationStates.Clear:
                    if (p.investigationHeat >= cfg.investigatingThreshold || cityHeat >= cfg.copsHeatThreshold)
                    {
                        stateId = InvestigationStates.Investigating;
                        SimLog.Add(state, cfg, tick, currentCityId ?? "", WorldEventTypes.Investigating, "cop", OwnerIds.Player,
                            "Investigating: a detective is asking around " + CityLabel(catalog, currentCityId) + " (suspicion " + SimLog.N(p.investigationHeat) + ").");
                    }
                    break;
                case InvestigationStates.Investigating:
                    if (cityHeat >= cfg.wantedHeatFloor)
                    {
                        stateId = InvestigationStates.Wanted;
                        p.wantedUntilTick = tick + Math.Max(0, cfg.wantedDurationTicks);
                        SimLog.Add(state, cfg, tick, currentCityId ?? "", WorldEventTypes.WantedEscalated, "cop", OwnerIds.Player,
                            "Wanted: an arrest warrant is out in " + CityLabel(catalog, currentCityId) + " (Heat " + SimLog.N(cityHeat) + ").");
                    }
                    else if (p.investigationHeat >= cfg.arrestSuspicionThreshold)
                    {
                        stateId = InvestigationStates.UnderArrest;
                        int jail = Math.Max(0, cfg.friskJailTicks);
                        long until = tick + jail;
                        if (until > p.jailUntilTick) p.jailUntilTick = until;
                        p.investigationHeat = ClampInt(cfg.arrestSuspicionReset, 0, 100);
                        SimLog.Add(state, cfg, tick, currentCityId ?? "", WorldEventTypes.FriskCaught, "cop", OwnerIds.Player,
                            "Arrested in " + CityLabel(catalog, currentCityId) + ": booked for " + SimLog.N(jail) + " ticks (suspicion " + SimLog.N(cfg.arrestSuspicionThreshold) + ").");
                    }
                    break;
                case InvestigationStates.UnderArrest:
                    if (cityHeat >= cfg.wantedHeatFloor)
                    {
                        stateId = InvestigationStates.Wanted;
                        p.wantedUntilTick = tick + Math.Max(0, cfg.wantedDurationTicks);
                        SimLog.Add(state, cfg, tick, currentCityId ?? "", WorldEventTypes.WantedEscalated, "cop", OwnerIds.Player,
                            "Wanted: an arrest warrant is out in " + CityLabel(catalog, currentCityId) + " (Heat " + SimLog.N(cityHeat) + ").");
                    }
                    else if (!jailed)
                    {
                        stateId = (cityHeat >= cfg.copsHeatThreshold || p.investigationHeat >= cfg.investigatingThreshold)
                            ? InvestigationStates.Investigating
                            : InvestigationStates.Clear;
                    }
                    break;
                case InvestigationStates.Wanted:
                    if (cityHeat >= cfg.assaultLethalHeat)
                    {
                        stateId = InvestigationStates.WantedDeadOrAlive;
                        SimLog.Add(state, cfg, tick, currentCityId ?? "", WorldEventTypes.WantedDeadOrAlive, "cop", OwnerIds.Player,
                            "Wanted Dead or Alive: every cop in the corridor has your photo (" + CityLabel(catalog, currentCityId) + ", Heat " + SimLog.N(cityHeat) + ").");
                    }
                    else if (tick >= p.wantedUntilTick && cityHeat < cfg.wantedClearHeat)
                    {
                        stateId = InvestigationStates.Clear;
                        SimLog.Add(state, cfg, tick, currentCityId ?? "", WorldEventTypes.Evaded, "cop", OwnerIds.Player,
                            "Evaded: the warrant in " + CityLabel(catalog, currentCityId) + " went cold.");
                    }
                    break;
                case InvestigationStates.WantedDeadOrAlive:
                    if (cityHeat < cfg.wantedDeadOrAliveClearHeat)
                    {
                        stateId = InvestigationStates.Wanted;
                        p.wantedUntilTick = tick + Math.Max(0, cfg.wantedDurationTicks);
                    }
                    break;
            }
            p.investigationState = stateId;
        }

        /// <summary>
        /// Assault on an officer: non-lethal -> Heat + assaultShoveHeat, state Wanted (refresh
        /// wantedUntilTick); lethal -> Heat + assaultLethalHeatGain, state WantedDeadOrAlive.
        /// No jail is applied immediately. Returns false only when state/player/cfg are missing.
        /// </summary>
        public static bool TryAssaultOfficer(WorldState state, BalanceConfig cfg, long tick, string currentCityId, bool lethal, out int heatAdded, out string newState, WorldCatalog catalog = null)
        {
            heatAdded = 0;
            newState = state != null && state.player != null ? InvestigationStates.Normalise(state.player.investigationState) : InvestigationStates.Clear;
            if (state == null || state.player == null || cfg == null) return false;
            PlayerProgress p = state.player;
            CityState city = string.IsNullOrEmpty(currentCityId) ? null : state.FindCity(currentCityId);
            int heat = lethal ? cfg.assaultLethalHeatGain : cfg.assaultShoveHeat;
            if (heat < 0) heat = 0;
            heat = CityTraitRules.ApplyHeatDelta(heat, catalog != null ? catalog.FindCity(currentCityId) : null);
            if (city != null && heat != 0)
            {
                int next = city.heat + heat;
                if (next < cfg.heatMin) next = cfg.heatMin;
                if (next > cfg.heatMax) next = cfg.heatMax;
                city.heat = next;
            }
            heatAdded = heat;
            if (lethal)
            {
                p.investigationState = InvestigationStates.WantedDeadOrAlive;
            }
            else if (p.investigationState != InvestigationStates.WantedDeadOrAlive)
            {
                p.investigationState = InvestigationStates.Wanted;
            }
            p.wantedUntilTick = tick + Math.Max(0, cfg.wantedDurationTicks);
            newState = p.investigationState;
            return true;
        }

        /// <summary>Counts carried contraband: every hotbar bottle stack + every trunk container stack (pack units and units).</summary>
        public static ContrabandScan ScanContraband(WorldState state)
        {
            ContrabandScan scan = new ContrabandScan();
            if (state == null || state.player == null) return scan;
            PlayerProgress p = state.player;
            if (p.bottles != null)
            {
                for (int i = 0; i < p.bottles.Count; i++)
                {
                    BottleStock s = p.bottles[i];
                    if (s == null || s.count <= 0) continue;
                    string tier = PackageRules.BottleTier(s);
                    scan.hotbarPackUnits += s.count;
                    scan.hotbarUnits += s.count * Packages.UnitsPerPack(tier);
                    AddDistinct(scan.distinctProducts, s.productId);
                }
            }
            if (p.containers != null)
            {
                for (int c = 0; c < p.containers.Count; c++)
                {
                    ContainerState container = p.containers[c];
                    if (container == null || container.kind != ContainerKinds.Trunk) continue;
                    if (!string.IsNullOrEmpty(container.ownerId) && container.ownerId != OwnerIds.Player) continue;
                    if (container.stacks == null) continue;
                    for (int i = 0; i < container.stacks.Count; i++)
                    {
                        ItemStack s = container.stacks[i];
                        if (s == null || s.count <= 0) continue;
                        string tier = ItemStacks.TierOf(s);
                        scan.trunkPackUnits += s.count;
                        scan.trunkUnits += s.count * Packages.UnitsPerPack(tier);
                        AddDistinct(scan.distinctProducts, !string.IsNullOrEmpty(s.productId) ? s.productId : s.itemId);
                    }
                }
            }
            return scan;
        }

        private static void AddDistinct(List<string> list, string id)
        {
            if (string.IsNullOrEmpty(id) || list.Contains(id)) return;
            list.Add(id);
        }

        /// <summary>
        /// Resolves a frisk / search (see class summary). Mutates the state; GameManager.ResolveFrisk
        /// logs the events and raises the change notifications.
        /// </summary>
        public static FriskResult ResolveFrisk(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick, string currentCityId, bool resisted)
        {
            FriskResult result = new FriskResult();
            if (state == null || state.player == null || cfg == null)
            {
                result.success = false;
                result.error = "state unavailable";
                return result;
            }
            PlayerProgress p = state.player;
            string stateId = InvestigationStates.Normalise(p.investigationState);
            CityState city = string.IsNullOrEmpty(currentCityId) ? null : state.FindCity(currentCityId);
            int cityHeat = city != null ? city.heat : 0;
            p.lastFriskTick = tick;

            if (resisted && cfg.friskResistEscalates)
            {
                bool lethal = stateId == InvestigationStates.WantedDeadOrAlive || cityHeat >= cfg.assaultLethalHeat;
                string target = lethal ? InvestigationStates.WantedDeadOrAlive : InvestigationStates.Wanted;
                p.investigationState = target;
                p.wantedUntilTick = tick + Math.Max(0, cfg.wantedDurationTicks);
                int heat = cfg.assaultShoveHeat < 0 ? 0 : cfg.assaultShoveHeat;
                heat = CityTraitRules.ApplyHeatDelta(heat, catalog != null ? catalog.FindCity(currentCityId) : null);
                if (city != null && heat != 0)
                {
                    int next = city.heat + heat;
                    if (next < cfg.heatMin) next = cfg.heatMin;
                    if (next > cfg.heatMax) next = cfg.heatMax;
                    city.heat = next;
                }
                result.outcome = "resisted_wanted";
                result.heatAdded = heat;
                result.newState = target;
                result.newInvestigationHeat = p.investigationHeat;
                return result;
            }

            ContrabandScan scan = ScanContraband(state);
            if (scan.TotalUnits >= cfg.friskContrabandUnitsThreshold)
            {
                float frac = cfg.friskConfiscateFraction;
                if (frac < 0f) frac = 0f;
                if (frac > 1f) frac = 1f;
                ConfiscateHotbar(state, frac, result);
                ConfiscateTrunks(state, frac, result);

                int fine = 0;
                if (p.dirtyCash > 0 && cfg.friskFinePercent > 0)
                {
                    long raw = (long)p.dirtyCash * cfg.friskFinePercent / 100;
                    int cap = cfg.friskFineCap < 0 ? 0 : cfg.friskFineCap;
                    if (raw > cap) raw = cap;
                    if (raw > p.dirtyCash) raw = p.dirtyCash;
                    fine = raw < 0 ? 0 : (int)raw;
                    p.dirtyCash -= fine;
                }
                int jail = cfg.friskJailTicks < 0 ? 0 : cfg.friskJailTicks;
                long until = tick + jail;
                if (until > p.jailUntilTick) p.jailUntilTick = until;
                p.investigationState = InvestigationStates.UnderArrest;
                p.investigationHeat = ClampInt(cfg.arrestSuspicionReset, 0, 100);
                p.wantedUntilTick = 0;
                result.outcome = "caught";
                result.fine = fine;
                result.jailTicks = jail;
                result.newState = InvestigationStates.UnderArrest;
                result.newInvestigationHeat = p.investigationHeat;
                return result;
            }

            result.outcome = "passed";
            if (stateId == InvestigationStates.Wanted || stateId == InvestigationStates.WantedDeadOrAlive)
            {
                result.newState = stateId; // a warrant stands; a clean frisk does not cancel it
            }
            else
            {
                string next = (cityHeat >= cfg.copsHeatThreshold || p.investigationHeat >= cfg.investigatingThreshold)
                    ? InvestigationStates.Investigating
                    : InvestigationStates.Clear;
                p.investigationState = next;
                result.newState = next;
            }
            result.newInvestigationHeat = p.investigationHeat;
            return result;
        }

        private static int ConfiscateCount(int packCount, float fraction)
        {
            if (packCount <= 0 || fraction <= 0f) return 0;
            if (fraction >= 1f) return packCount;
            int take = (int)Math.Ceiling(packCount * (double)fraction - 1e-9);
            if (take < 1) take = 1;
            return take > packCount ? packCount : take;
        }

        private static void ConfiscateHotbar(WorldState state, float fraction, FriskResult result)
        {
            List<BottleStock> bottles = state.player.bottles;
            if (bottles == null) return;
            for (int i = bottles.Count - 1; i >= 0; i--)
            {
                BottleStock s = bottles[i];
                if (s == null) { bottles.RemoveAt(i); continue; }
                int take = ConfiscateCount(s.count, fraction);
                if (take <= 0) continue;
                int unitsPerPack = Packages.UnitsPerPack(PackageRules.BottleTier(s));
                s.count -= take;
                result.confiscatedHotbarPackUnits += take;
                result.confiscatedHotbarUnits += take * unitsPerPack;
                if (s.count <= 0) bottles.RemoveAt(i);
            }
        }

        private static void ConfiscateTrunks(WorldState state, float fraction, FriskResult result)
        {
            List<ContainerState> containers = state.player.containers;
            if (containers == null) return;
            for (int c = 0; c < containers.Count; c++)
            {
                ContainerState container = containers[c];
                if (container == null || container.kind != ContainerKinds.Trunk) continue;
                if (!string.IsNullOrEmpty(container.ownerId) && container.ownerId != OwnerIds.Player) continue;
                if (container.stacks == null) continue;
                for (int i = container.stacks.Count - 1; i >= 0; i--)
                {
                    ItemStack s = container.stacks[i];
                    if (s == null) { container.stacks.RemoveAt(i); continue; }
                    int take = ConfiscateCount(s.count, fraction);
                    if (take <= 0) continue;
                    int unitsPerPack = Packages.UnitsPerPack(ItemStacks.TierOf(s));
                    s.count -= take;
                    result.confiscatedTrunkPackUnits += take;
                    result.confiscatedTrunkUnits += take * unitsPerPack;
                    if (s.count <= 0) container.stacks.RemoveAt(i);
                }
            }
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static string CityLabel(WorldCatalog catalog, string cityId)
        {
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }
    }
}
