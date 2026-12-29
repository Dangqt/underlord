using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Stage 1 — production, laundering, crew wages, tribute.
    /// Every tick: each player-owned site accrues income into BusinessState.stockpile, up to the
    /// stockpile cap (incomePerTick * ticksPerDay * stockpileCapDays), reduced by that city's Heat.
    /// At day rollover (00:00): player-owned laundering fronts convert up to their daily capacity
    /// from dirty to clean cash (The Rusty Spur: $250/day); then the crew rollover runs
    /// (CrewRules.ProcessDailyRollover: wages paid from clean cash, loyalty moves, quitters are
    /// removed); then underling production runs (UnderlingProductionRules: productionProductId
    /// units per day into the assigned city's back-room crate, scaled by loyalty and boosted by
    /// the producer's trait chemistryMod).
    /// At a tribute-due tick (Day 7 22:00, weekly): TributeRules collects the quota or records a strike.
    /// </summary>
    public static class EconomySim
    {
        public static void Tick(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || cfg == null) return;

            bool dayRollover = GameClock.IsDayRolloverTick(tick, cfg);

            // 0. Wave A2: tactile production slots advance one tick (CultivationRules for bud /
            //    shroom, CookRules for elixir / block). Skipped while the clock is locked
            //    (04:00-06:59): nothing grows during the locked night.
            if (catalog != null && state.player != null && state.cities != null && !ScheduleRules.IsLocked(tick, cfg))
            {
                for (int ci = 0; ci < state.cities.Count; ci++)
                {
                    CityState sc = state.cities[ci];
                    if (sc == null || sc.businesses == null) continue;
                    for (int bi = 0; bi < sc.businesses.Count; bi++)
                    {
                        BusinessState sb = sc.businesses[bi];
                        if (sb == null || sb.owner != OwnerIds.Player || sb.productionSlots == null) continue;
                        int slotLabLevel = sb.labLevel < 0 ? 0 : sb.labLevel;
                        for (int si = 0; si < sb.productionSlots.Count; si++)
                        {
                            ProductionSlot slot = sb.productionSlots[si];
                            if (slot == null) continue;
                            if (ProductionLines.IsCultivation(slot.lineId)) CultivationRules.Advance(slot, cfg, slotLabLevel);
                            else if (ProductionLines.IsCook(slot.lineId)) CookRules.Advance(slot, cfg, slotLabLevel);
                        }
                    }
                }
            }

            // 1. Income accrual into stockpile for player-owned businesses.
            if (catalog != null && state.cities != null)
            {
                for (int ci = 0; ci < state.cities.Count; ci++)
                {
                    CityState city = state.cities[ci];
                    if (city == null || city.businesses == null) continue;
                    for (int bi = 0; bi < city.businesses.Count; bi++)
                    {
                        BusinessState b = city.businesses[bi];
                        if (b == null || b.owner != OwnerIds.Player) continue;
                        BusinessSiteData site = catalog.FindSite(b.siteId);
                        if (site == null || site.incomePerTick <= 0) continue;
                        int cap = StockpileCap(site, cfg);
                        if (b.stockpile >= cap) continue;
                        int income = IncomeForTick(site, b, city, state, cfg, catalog);
                        if (income <= 0) continue;
                        long next = (long)b.stockpile + income;
                        b.stockpile = next > cap ? cap : (int)next;
                    }
                }
            }

            // 2. Laundering at day rollover (once per day, global capacity across owned fronts,
            //    + the bookkeeper lieutenant's percentage).
            if (dayRollover && catalog != null && state.player != null)
            {
                int converted = LaunderRules.Apply(state, catalog, int.MaxValue, cfg, tick);
                if (converted > 0)
                {
                    SimLog.Add(state, cfg, tick, state.player.homeCityId, WorldEventTypes.Laundered, OwnerIds.Player, "", "Laundered $" + SimLog.N(converted) + " dirty into clean cash.");
                }
            }

            // 2b. Wave F bank interest at day rollover: pays InterestPerDay into the balance
            //     (cleaned / accumulates bankInterestPaid, logs bank_interest when > 0).
            if (dayRollover && state.player != null)
            {
                BankRules.ProcessRollover(state, cfg, tick);
            }

            // 3. Crew wages & loyalty at day rollover (L2): pay the wage bill from clean cash,
            //    move loyalty, and remove anyone who quit (before production, so quitters do not
            //    produce and today's loyalty drives today's output).
            if (dayRollover && catalog != null && state.player != null)
            {
                CrewRules.ProcessDailyRollover(state, cfg, catalog, tick);
            }

            // 4. Underling production at day rollover (productionProductId units into the city crate).
            //    Wave A: each player-owned lab-capable site (grow room / chop shop) in a city that
            //    produced units that day gains that many bags of waste (capped; care recomputed).
            if (dayRollover && catalog != null)
            {
                List<int> crateUnitsBefore = new List<int>();
                if (state.cities != null)
                {
                    for (int ci = 0; ci < state.cities.Count; ci++)
                    {
                        CityState c = state.cities[ci];
                        crateUnitsBefore.Add(c != null ? BottleStocks.Total(c.crate) : 0);
                    }
                }
                UnderlingProductionRules.ProduceAtRollover(state, cfg, catalog, tick);
                if (state.cities != null)
                {
                    for (int ci = 0; ci < state.cities.Count && ci < crateUnitsBefore.Count; ci++)
                    {
                        CityState c = state.cities[ci];
                        if (c == null || c.businesses == null) continue;
                        int produced = BottleStocks.Total(c.crate) - crateUnitsBefore[ci];
                        if (produced <= 0) continue;
                        for (int bi = 0; bi < c.businesses.Count; bi++)
                        {
                            BusinessState b = c.businesses[bi];
                            if (b == null || b.owner != OwnerIds.Player) continue;
                            BusinessData def = catalog.FindBusinessByKind(b.kind);
                            if (def == null || !def.hasLab) continue;
                            WasteRules.AddWaste(b, produced, cfg);
                        }
                    }
                }
            }

            // 5. Day-rollover systems (L5-L7): lieutenants, audit heat, undercover buyers, the
            //    regional market, district turf and clean_titles perk integrity regen.
            if (dayRollover && catalog != null && state.player != null)
            {
                LieutenantRules.ProcessDailyRollover(state, cfg, catalog, tick);
                TaxRules.ProcessRollover(state, cfg, catalog, tick);
                if (state.player != null)
                {
                    UndercoverRules.RollAtRollover(state, cfg, catalog, tick);
                    MarketRules.Tick(state, cfg, catalog, tick);
                    DistrictRules.Tick(state, cfg, catalog, tick);
                    // Wave B: regular dependence decay + phone deal expiry / new offers.
                    RegularRules.ProcessDailyRollover(state, cfg, tick);
                    DealRules.ProcessRollover(state, cfg, catalog, tick);
                    // L8/L9: shell laundering + audits, nemesis daily behaviour, evidence rollover sources.
                    ShellRules.LaunderDaily(state, cfg, catalog, tick);
                    ShellRules.ProcessAudits(state, cfg, catalog, tick);
                    NemesisRules.ProcessDailyRollover(state, cfg, catalog, tick);
                    CaseFileRules.RolloverSources(state, cfg, catalog, tick);
                }
                RegenerateIntegrity(state, cfg, catalog);
            }

            // 6. Weekly tribute.
            TributeRules.ProcessIfDue(state, cfg, tick, catalog);
        }

        /// <summary>
        /// Day rollover integrity repair: every player-owned site restores
        /// BalanceConfig.siteIntegrityRegenPerDay integrity (Wave F, 2/day) plus the clean_titles
        /// front perk (chop shop, +perkValue per day to every owned site in that city), up to its
        /// integrityMax.
        /// </summary>
        public static void RegenerateIntegrity(WorldState state, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (state == null || state.cities == null || catalog == null) return;
            int baseRegen = cfg != null && cfg.siteIntegrityRegenPerDay > 0 ? cfg.siteIntegrityRegenPerDay : 0;
            for (int ci = 0; ci < state.cities.Count; ci++)
            {
                CityState city = state.cities[ci];
                if (city == null || city.businesses == null) continue;
                int regen = FrontPerkRules.IntegrityRegen(city, catalog) + baseRegen;
                if (regen <= 0) continue;
                for (int bi = 0; bi < city.businesses.Count; bi++)
                {
                    BusinessState b = city.businesses[bi];
                    if (b == null || b.owner != OwnerIds.Player) continue;
                    BusinessSiteData site = catalog.FindSite(b.siteId);
                    int max = site != null && site.integrityMax > 0 ? site.integrityMax : b.integrity;
                    if (b.integrity < max) b.integrity = Math.Min(max, b.integrity + regen);
                }
            }
        }

        /// <summary>Nominal 3-day stockpile cap for one site in dollars.</summary>
        public static int StockpileCap(BusinessSiteData site, BalanceConfig cfg)
        {
            if (site == null || site.incomePerTick <= 0 || cfg == null) return 0;
            long cap = (long)site.incomePerTick * GameClock.TicksPerDay(cfg) * Math.Max(0, cfg.stockpileCapDays);
            if (cap > int.MaxValue) return int.MaxValue;
            return (int)cap;
        }

        /// <summary>
        /// Income per tick for one player-owned site including the L5/L6 modifiers: Heat-penalised
        /// base income (IncomeForTick(base, heat, cfg)) + front perks (FrontPerkRules.IncomeBonus:
        /// happy_hour / house_edge / squeeze) then the mayor pillar's percent bonus
        /// (CivicRules.IncomeBonusPercent, floored).
        /// </summary>
        public static int IncomeForTick(BusinessSiteData site, BusinessState business, CityState city, WorldState state, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (site == null || city == null || cfg == null) return 0;
            int income = IncomeForTick(site.incomePerTick, city.heat, cfg);
            if (income <= 0) return 0;
            income += FrontPerkRules.IncomeBonus(business, city, catalog);
            int mayor = CivicRules.IncomeBonusPercent(city, cfg);
            if (mayor > 0)
            {
                income = (int)((long)income * (100 + mayor) / 100);
            }
            // Narrative update: a character's site-income boon (Cage Sense: own main-scheme sites +10%).
            float boonMult = BoonRules.SiteIncomeMultiplier(
                state != null ? state.player : null,
                cfg,
                catalog,
                catalog != null && business != null ? catalog.FindBusinessByKind(business.kind) : null);
            if (boonMult > 1f)
            {
                income = (int)Math.Floor(income * (double)boonMult + 1e-9);
            }
            return income;
        }

        /// <summary>
        /// Income per tick after Heat: floor(base * max(0, 1 - (heat / heatMax) * heatMaxIncomePenalty)).
        /// At Heat 0 full income; at Heat 100 with default penalty 0.5 the site earns half.
        /// </summary>
        public static int IncomeForTick(int baseIncomePerTick, int heat, BalanceConfig cfg)
        {
            if (baseIncomePerTick <= 0 || cfg == null) return 0;
            int heatMax = cfg.heatMax > 0 ? cfg.heatMax : 1;
            double clampedHeat = heat < 0 ? 0 : (heat > heatMax ? heatMax : heat);
            double multiplier = 1.0 - (clampedHeat / heatMax) * cfg.heatMaxIncomePenalty;
            if (multiplier < 0.0) multiplier = 0.0;
            return (int)Math.Floor(baseIncomePerTick * multiplier + 1e-9);
        }
    }
}
