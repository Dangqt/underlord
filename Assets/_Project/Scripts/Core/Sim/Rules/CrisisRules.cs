using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Procedural crisis events (L7). Pure, engine-free, deterministic.
    ///
    /// CrisisRules.Tick (called at the end of every WorldSimulator tick): on a day rollover whose
    /// day number is a multiple of crisisIntervalDays (5 — first at Day 5, tick 96) and while no
    /// crisis is pending (PlayerProgress.pendingCrisisId == ""), picks one crisis from
    /// WorldCatalog.crises with DeterministicRng("crisis", tick, RngSalts.Crisis).NextInt(count),
    /// stores its id in PlayerProgress.pendingCrisisId and logs a crisis event. An unresolved
    /// crisis carries over: no new crisis is rolled while pendingCrisisId is non-empty.
    ///
    /// GameManager.ResolveCrisis(choiceIndex) -> CrisisRules.Resolve applies the chosen
    /// CrisisEffect (0 = choiceA, 1 = choiceB), clears pendingCrisisId, and GameManager logs a
    /// crisis_resolved event:
    ///   cleanCash / dirtyCash  added (clamped to >= 0; dirty also respects the dirty cap when no
    ///                          laundering front is owned)
    ///   heat / auditHeat       added to the player's current city (clamped to the city limits)
    ///   morale                 added to every active lieutenant (0..100)
    ///   siteIntegrity          added to every owned site (0..BusinessSiteData.integrityMax)
    ///   unitLoss               units removed from the current city's crate, front-first across stacks
    /// </summary>
    public static class CrisisRules
    {
        public const int ChoiceCount = 2;

        /// <summary>True when this tick is a day rollover on a crisis day (day % crisisIntervalDays == 0, day >= interval).</summary>
        public static bool IsCrisisTick(long tick, BalanceConfig cfg)
        {
            if (cfg == null) return false;
            int interval = cfg.crisisIntervalDays;
            if (interval <= 0) return false;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return false;
            int day = GameClock.DayOf(tick, cfg);
            return day >= interval && day % interval == 0;
        }

        /// <summary>Deterministic crisis pick for a tick (null when the catalog has no crises).</summary>
        public static CrisisData Pick(WorldCatalog catalog, long tick)
        {
            if (catalog == null || catalog.crises == null || catalog.crises.Count == 0) return null;
            DeterministicRng rng = DeterministicRng.Create("crisis", tick, RngSalts.Crisis);
            int index = rng.NextInt(catalog.crises.Count);
            if (index < 0 || index >= catalog.crises.Count) index = 0;
            return catalog.crises[index];
        }

        /// <summary>
        /// Tick hook: on a crisis day with nothing pending, sets pendingCrisisId and logs the
        /// crisis event. Returns the picked crisis (null when none was raised).
        /// </summary>
        public static CrisisData Tick(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || state.player == null || cfg == null || catalog == null) return null;
            if (!string.IsNullOrEmpty(state.player.pendingCrisisId)) return null;
            if (!IsCrisisTick(tick, cfg)) return null;
            CrisisData crisis = Pick(catalog, tick);
            if (crisis == null || string.IsNullOrEmpty(crisis.id)) return null;
            state.player.pendingCrisisId = crisis.id;
            SimLog.Add(state, cfg, tick, state.player.currentCityId, WorldEventTypes.Crisis, "crisis", crisis.id,
                "Crisis: " + (string.IsNullOrEmpty(crisis.title) ? crisis.id : crisis.title) + ".");
            return crisis;
        }

        /// <summary>The effect for a choice index (0 = A, 1 = B), or null.</summary>
        public static CrisisEffect EffectFor(CrisisData crisis, int choiceIndex)
        {
            if (crisis == null || choiceIndex < 0 || choiceIndex >= ChoiceCount) return null;
            return choiceIndex == 0 ? (crisis.choiceA ?? new CrisisEffect()) : (crisis.choiceB ?? new CrisisEffect());
        }

        /// <summary>Applies one crisis choice's effects to the state. Does not log — the caller (GameManager) logs crisis_resolved.</summary>
        public static CoreResult Resolve(WorldState state, BalanceConfig cfg, WorldCatalog catalog, int choiceIndex, out CrisisData resolved)
        {
            resolved = null;
            if (state == null || state.player == null || cfg == null || catalog == null) return CoreResult.Fail("crisis state unavailable");
            string pending = state.player.pendingCrisisId ?? "";
            if (string.IsNullOrEmpty(pending)) return CoreResult.Fail("no crisis pending");
            CrisisData crisis = catalog.FindCrisis(pending);
            if (crisis == null) return CoreResult.Fail("unknown crisis: '" + pending + "'");
            if (choiceIndex < 0 || choiceIndex >= ChoiceCount) return CoreResult.Fail("choice must be 0 or 1");
            CrisisEffect effect = EffectFor(crisis, choiceIndex) ?? new CrisisEffect();
            ApplyEffect(state, cfg, catalog, effect);
            state.player.pendingCrisisId = "";
            if (state.player.crisesResolved < int.MaxValue) state.player.crisesResolved++;
            resolved = crisis;
            return CoreResult.Ok();
        }

        /// <summary>Applies a CrisisEffect to the state (cash, current city heat/audit/crate, active lieutenant morale, owned site integrity).</summary>
        public static void ApplyEffect(WorldState state, BalanceConfig cfg, WorldCatalog catalog, CrisisEffect effect)
        {
            if (state == null || state.player == null || cfg == null || effect == null) return;
            PlayerProgress p = state.player;

            if (effect.cleanCash != 0)
            {
                long next = (long)p.cleanCash + effect.cleanCash;
                p.cleanCash = next < 0 ? 0 : (next > int.MaxValue ? int.MaxValue : (int)next);
            }
            if (effect.dirtyCash != 0)
            {
                long next = (long)p.dirtyCash + effect.dirtyCash;
                if (next < 0) next = 0;
                bool laundering = catalog != null && LaunderRules.HasLaunderingFront(state, catalog);
                if (!laundering)
                {
                    int cap = cfg.dirtyCap + (catalog != null ? FrontPerkRules.DirtyCapBonus(state, catalog) : 0);
                    if (next > cap) next = cap;
                }
                p.dirtyCash = next > int.MaxValue ? int.MaxValue : (int)next;
            }

            CityState city = state.FindCity(p.currentCityId);
            if (city == null && state.cities != null && state.cities.Count > 0) city = state.cities[0];

            if (city != null)
            {
                if (effect.heat != 0)
                {
                    int crisisHeat = CityTraitRules.ApplyHeatDelta(effect.heat, catalog != null ? catalog.FindCity(city.cityId) : null);
                    city.heat = ClampInt(city.heat + crisisHeat, cfg.heatMin, cfg.heatMax);
                }
                if (effect.auditHeat != 0)
                {
                    int max = cfg.auditHeatMax > 0 ? cfg.auditHeatMax : AuditRules.AuditHeatCap;
                    city.auditHeat = ClampInt(city.auditHeat + effect.auditHeat, 0, max);
                }
                if (effect.unitLoss > 0 && city.crate != null)
                {
                    ConvoyRules.RemoveAnyUnits(city.crate, effect.unitLoss);
                }
            }

            if (effect.morale != 0 && p.lieutenants != null)
            {
                for (int i = 0; i < p.lieutenants.Count; i++)
                {
                    LieutenantState lt = p.lieutenants[i];
                    if (lt == null || lt.status != LieutenantStatuses.Active) continue;
                    lt.morale = ClampInt(lt.morale + effect.morale, 0, 100);
                }
            }

            if (effect.siteIntegrity != 0 && state.cities != null)
            {
                for (int ci = 0; ci < state.cities.Count; ci++)
                {
                    CityState c = state.cities[ci];
                    if (c == null || c.businesses == null) continue;
                    for (int bi = 0; bi < c.businesses.Count; bi++)
                    {
                        BusinessState b = c.businesses[bi];
                        if (b == null || b.owner != OwnerIds.Player) continue;
                        BusinessSiteData site = catalog != null ? catalog.FindSite(b.siteId) : null;
                        int maxIntegrity = site != null && site.integrityMax > 0 ? site.integrityMax : b.integrity;
                        b.integrity = ClampInt(b.integrity + effect.siteIntegrity, 0, Math.Max(maxIntegrity, b.integrity));
                    }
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
