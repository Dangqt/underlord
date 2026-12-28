using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>
    /// Wave C (v8) — staff automation v1: three roles on the same verbs the player uses.
    /// Pure helpers plus the tick / day-rollover pass; GameManager owns the state and exposes
    /// Staff / TryHireStaff / TryAssignStaff / TryDismissStaff (hiring fees are CLEAN cash).
    ///
    /// ProcessTick(GameManager gm, long tick) — called from GameManager.AdvanceTickInternal right
    /// after WorldSimulator.Tick; skipped while ScheduleRules.IsLocked(tick, cfg). For each active
    /// staff (not arrested: inactiveUntilTick &lt;= tick):
    ///   Botanist (siteId): (1) harvest the first ready slot via gm.TryHarvestSlot;
    ///     (2) apply a manual stage with quality BotanistQuality(staff, cfg) — clamp(skill, or
    ///     staffBotanistStageQuality when unset, staffStageQualityMin..staffStageQualityMax) — to
    ///     the first slot whose progressTicks reached productionStageTicks (CultivationRules /
    ///     CookRules through gm.TryManualStage); (3) when the site has no slot and its
    ///     BusinessData.lineId is set, gm.TryStartSlot.
    ///   Handler (siteId): (a) gm.TryStartSlot when a line site has no slot; (b) gm.TryCollectTrashSite
    ///     when the site has waste; (c) gm.TryDepositStash up to staffHandlerMovesPerTick units of
    ///     the site's line product (else any crate product with stock) into the first room / locker
    ///     / warehouse stash in that city with free space. One action per tick.
    ///
    /// ProcessDailyRollover(GameManager gm, long tick) — after the simulator's day rollover:
    ///   Payroll: total active wages (wagePerDay, else wage for the role) paid all-or-nothing from
    ///     clean cash. Paid -> every active unpaidDays = 0. Short -> every active unpaidDays++,
    ///     one staff_unpaid event; anyone reaching staffQuitAfterUnpaidDays quits: active = false,
    ///     staff_quit event.
    ///   Dealers (active, not arrested): sells up to staffDealerUnitsPerDay units of the best
    ///     available crate product in their city — highest (DealRules.UnitPrice + preferred tip
    ///     RegularRules.SalePreferenceBonusPercent) among products with crate stock, catalog order
    ///     tie-break; removes the units, adds dirty cash (price x units), +staffDealerHeatPerDay
    ///     Heat in the city, dealer_sold event ("Dealer sold 4 House Chips — $104 dirty."). Then
    ///     deterministic rolls: dealer_robbed (loses min(staffDealerRobDirtyCap, floor(dirty x
    ///     staffDealerRobDirtyFraction)) dirty, event) and dealer_arrested (inactiveUntilTick =
    ///     tick + staffDealerArrestDays x 24, +staffDealerArrestHeat Heat, event).
    /// Rolls are seeded DeterministicRng.Create(staff.id, tick, RngSalts.DealerRobbed / DealerArrested).
    /// </summary>
    public static class StaffRules
    {
        /// <summary>Hiring fee in clean dollars for a role (BalanceConfig.staffHiringFee*).</summary>
        public static int HiringFee(string role, BalanceConfig cfg)
        {
            if (cfg == null) return 0;
            if (role == StaffRoles.Botanist) return Math.Max(0, cfg.staffHiringFeeBotanist);
            if (role == StaffRoles.Handler) return Math.Max(0, cfg.staffHiringFeeHandler);
            if (role == StaffRoles.Dealer) return Math.Max(0, cfg.staffHiringFeeDealer);
            return 0;
        }

        /// <summary>Daily clean wage for a role (BalanceConfig.staffWage*).</summary>
        public static int WageFor(string role, BalanceConfig cfg)
        {
            if (cfg == null) return 0;
            if (role == StaffRoles.Botanist) return Math.Max(0, cfg.staffWageBotanist);
            if (role == StaffRoles.Handler) return Math.Max(0, cfg.staffWageHandler);
            if (role == StaffRoles.Dealer) return Math.Max(0, cfg.staffWageDealer);
            return 0;
        }

        /// <summary>Botanist station quality: clamp(skill &gt; 0 ? skill : staffBotanistStageQuality, staffStageQualityMin, staffStageQualityMax).</summary>
        public static float BotanistQuality(StaffMember staff, BalanceConfig cfg)
        {
            if (cfg == null) return 1f;
            float min = cfg.staffStageQualityMin;
            float max = cfg.staffStageQualityMax;
            if (max < min) max = min;
            float raw = staff != null && staff.skill > 0f && !float.IsNaN(staff.skill) && !float.IsInfinity(staff.skill) ? staff.skill : cfg.staffBotanistStageQuality;
            if (raw < min) return min;
            if (raw > max) return max;
            return raw;
        }

        /// <summary>Deterministic hire skill in [staffSkillMin, staffSkillMax] rounded to 0.01, seeded (role, cityId, tick, RngSalts.StaffHire).</summary>
        public static float RollSkill(string role, string cityId, long tick, BalanceConfig cfg)
        {
            float min = cfg != null ? cfg.staffSkillMin : 0.80f;
            float max = cfg != null ? cfg.staffSkillMax : 1.10f;
            if (max < min) max = min;
            int steps = (int)Math.Round((max - min) * 100.0);
            DeterministicRng rng = DeterministicRng.Create((role ?? "") + "#" + (cityId ?? ""), tick, RngSalts.StaffHire);
            int pick = steps <= 0 ? 0 : rng.NextRange(0, steps);
            float value = min + pick / 100f;
            return (float)Math.Round(value, 2, MidpointRounding.AwayFromZero);
        }

        // ------------------------------------------------------------------ per-tick automation

        /// <summary>One tick for every active staff (botanist / handler actions); no-op while the clock is locked.</summary>
        public static void ProcessTick(GameManager gm, long tick)
        {
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null) return;
            if (ScheduleRules.IsLocked(tick, gm.Config)) return;
            List<StaffMember> staff = gm.State.player.staff;
            if (staff == null) return;
            for (int i = 0; i < staff.Count; i++)
            {
                StaffMember member = staff[i];
                if (member == null || !member.active) continue;
                if (member.inactiveUntilTick > tick) continue;
                if (member.role == StaffRoles.Botanist) BotanistTick(gm, member, tick);
                else if (member.role == StaffRoles.Handler) HandlerTick(gm, member, tick);
            }
        }

        private static void BotanistTick(GameManager gm, StaffMember staff, long tick)
        {
            BusinessState business = gm.State.FindBusiness(staff.siteId, out CityState city);
            if (business == null || business.owner != OwnerIds.Player) return;
            BusinessData def = gm.Catalog.FindBusinessByKind(business.kind);
            if (def == null || string.IsNullOrEmpty(def.lineId)) return;
            if (business.productionSlots == null) business.productionSlots = new List<ProductionSlot>();
            List<ProductionSlot> slots = business.productionSlots;

            // 1. Harvest a ready slot through the normal GameManager path (units, waste, cycle reset).
            for (int i = 0; i < slots.Count; i++)
            {
                ProductionSlot slot = slots[i];
                if (slot == null || !slot.ready) continue;
                if (gm.TryHarvestSlot(staff.siteId, i).success)
                {
                    staff.lastActionTick = tick;
                    return;
                }
            }

            // 2. Apply a manual stage to the first slot whose stage has grown to the threshold.
            int stageTicks = gm.Config.productionStageTicks < 1 ? 1 : gm.Config.productionStageTicks;
            float quality = BotanistQuality(staff, gm.Config);
            for (int i = 0; i < slots.Count; i++)
            {
                ProductionSlot slot = slots[i];
                if (slot == null || slot.ready) continue;
                if (slot.progressTicks < stageTicks) continue;
                if (gm.TryManualStage(staff.siteId, i, quality).success)
                {
                    staff.lastActionTick = tick;
                    return;
                }
            }

            // 3. No slot yet -> start the site's line slot.
            if (slots.Count == 0)
            {
                if (gm.TryStartSlot(staff.siteId, def.lineId).success) staff.lastActionTick = tick;
            }
        }

        private static void HandlerTick(GameManager gm, StaffMember staff, long tick)
        {
            BusinessState business = gm.State.FindBusiness(staff.siteId, out CityState city);
            if (business == null || business.owner != OwnerIds.Player) return;
            BusinessData def = gm.Catalog.FindBusinessByKind(business.kind);

            // (a) A line site with no slot gets one started.
            if (business.productionSlots != null && business.productionSlots.Count == 0 && def != null && !string.IsNullOrEmpty(def.lineId))
            {
                if (gm.TryStartSlot(staff.siteId, def.lineId).success)
                {
                    staff.lastActionTick = tick;
                    return;
                }
            }

            // (b) Trash on the site is collected for dirty cash (care reset).
            if (business.waste > 0)
            {
                int before = business.waste;
                gm.TryCollectTrashSite(staff.siteId);
                if (business.waste < before)
                {
                    staff.lastActionTick = tick;
                    return;
                }
            }

            // (c) Deposit up to staffHandlerMovesPerTick units of the site's line product (else any
            //     crate product with stock) into a room / locker / warehouse stash in the city.
            if (city == null || city.crate == null) return;
            int moves = gm.Config.staffHandlerMovesPerTick < 1 ? 1 : gm.Config.staffHandlerMovesPerTick;
            string productId = PickHandlerProduct(gm, city, def);
            if (string.IsNullOrEmpty(productId)) return;
            if (StashRules.UnitsOf(city.crate, productId) < moves) return;
            StashState stash = PickStash(gm, city.cityId, productId, moves);
            if (stash == null) return;
            if (gm.TryDepositStash(stash.id, productId, moves).success) staff.lastActionTick = tick;
        }

        private static string PickHandlerProduct(GameManager gm, CityState city, BusinessData siteDef)
        {
            // Prefer the site's line product when it has stock in the crate.
            if (siteDef != null && !string.IsNullOrEmpty(siteDef.lineId))
            {
                for (int i = 0; i < gm.Catalog.products.Count; i++)
                {
                    ProductData p = gm.Catalog.products[i];
                    if (p != null && p.lineId == siteDef.lineId && StashRules.UnitsOf(city.crate, p.id) > 0) return p.id;
                }
            }
            // Otherwise the first catalog product with crate stock.
            for (int i = 0; i < gm.Catalog.products.Count; i++)
            {
                ProductData p = gm.Catalog.products[i];
                if (p != null && StashRules.UnitsOf(city.crate, p.id) > 0) return p.id;
            }
            return "";
        }

        private static StashState PickStash(GameManager gm, string cityId, string productId, int moves)
        {
            if (gm.State.player.stashes == null) return null;
            for (int i = 0; i < gm.State.player.stashes.Count; i++)
            {
                StashState stash = gm.State.player.stashes[i];
                if (stash == null || stash.cityId != cityId) continue;
                if (stash.kind != StashKinds.Room && stash.kind != StashKinds.Locker && stash.kind != StashKinds.Warehouse) continue;
                if (!string.IsNullOrEmpty(stash.productId) && stash.productId != productId) continue;
                if (stash.capacity - stash.count < moves) continue;
                return stash;
            }
            return null;
        }

        // ------------------------------------------------------------------ daily rollover

        /// <summary>Day rollover: payroll (all-or-nothing from clean cash, quits after staffQuitAfterUnpaidDays) then dealer sales / robbery / arrest.</summary>
        public static void ProcessDailyRollover(GameManager gm, long tick)
        {
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null) return;
            BalanceConfig cfg = gm.Config;
            List<StaffMember> staff = gm.State.player.staff;
            if (staff == null || staff.Count == 0) return;

            int totalWages = 0;
            for (int i = 0; i < staff.Count; i++)
            {
                StaffMember m = staff[i];
                if (m == null || !m.active) continue;
                int wage = m.wagePerDay > 0 ? m.wagePerDay : WageFor(m.role, cfg);
                totalWages += Math.Max(0, wage);
            }
            if (totalWages > 0)
            {
                if (gm.State.player.cleanCash >= totalWages)
                {
                    gm.AddCleanCash(-totalWages);
                    for (int i = 0; i < staff.Count; i++)
                    {
                        if (staff[i] != null && staff[i].active) staff[i].unpaidDays = 0;
                    }
                }
                else
                {
                    int threshold = cfg.staffQuitAfterUnpaidDays < 1 ? 1 : cfg.staffQuitAfterUnpaidDays;
                    string unpaidCity = gm.State.player.currentCityId;
                    for (int i = 0; i < staff.Count; i++)
                    {
                        StaffMember m = staff[i];
                        if (m == null || !m.active) continue;
                        m.unpaidDays++;
                        if (string.IsNullOrEmpty(unpaidCity)) unpaidCity = m.cityId;
                    }
                    SimLog.Add(gm.State, cfg, tick, unpaidCity, WorldEventTypes.StaffUnpaid, "staff", "",
                        "Staff wages short: $" + SimLog.N(totalWages) + " due, $" + SimLog.N(gm.State.player.cleanCash) + " clean.");
                    for (int i = 0; i < staff.Count; i++)
                    {
                        StaffMember m = staff[i];
                        if (m == null || !m.active) continue;
                        if (m.unpaidDays >= threshold)
                        {
                            m.active = false;
                            SimLog.Add(gm.State, cfg, tick, m.cityId, WorldEventTypes.StaffQuit, "staff", m.id,
                                (string.IsNullOrEmpty(m.displayName) ? m.id : m.displayName) + " quit — unpaid for " + SimLog.N(m.unpaidDays) + " days.");
                        }
                    }
                }
            }

            for (int i = 0; i < staff.Count; i++)
            {
                StaffMember m = staff[i];
                if (m == null || !m.active) continue;
                if (m.role != StaffRoles.Dealer) continue;
                if (m.inactiveUntilTick > tick) continue;
                DealerDay(gm, m, tick);
            }
        }

        private static void DealerDay(GameManager gm, StaffMember staff, long tick)
        {
            BalanceConfig cfg = gm.Config;
            WorldState state = gm.State;
            CityState city = state.FindCity(staff.cityId);
            if (city == null) return;
            int maxUnits = cfg.staffDealerUnitsPerDay < 0 ? 0 : cfg.staffDealerUnitsPerDay;
            if (maxUnits <= 0) return;

            // Wave D: a dealer assigned a pouch (StaffMember.containerId, kind "dealer") sells from
            // the pouch first; otherwise (or when the pouch is empty) from the city crate. Pack
            // units in the pouch are worth UnitsPerPack each and a partial pack is broken down.
            ContainerState pouch = gm.FindContainer(staff.containerId);
            if (pouch != null && pouch.kind != ContainerKinds.Dealer) pouch = null;
            bool crateHasStock = city.crate != null && city.crate.Count > 0;
            bool pouchHasStock = pouch != null && ContainerRules.CountUnits(pouch, null) > 0;
            if (!crateHasStock && !pouchHasStock) return;

            // Best available product: highest (unit price + preferred tip) among candidate products with stock.
            ProductData best = null;
            int bestPrice = 0;
            List<ProductData> candidates = DealRules.CandidateProducts(state, gm.Catalog, city);
            for (int i = 0; i < candidates.Count; i++)
            {
                ProductData p = candidates[i];
                if (p == null) continue;
                int pouchUnits = pouch != null ? ContainerRules.CountUnits(pouch, p.id) : 0;
                int crateUnits = crateHasStock ? StashRules.UnitsOf(city.crate, p.id) : 0;
                if (pouchUnits <= 0 && crateUnits <= 0) continue;
                int price = DealerUnitPrice(gm, city, p);
                if (best == null || price > bestPrice)
                {
                    best = p;
                    bestPrice = price;
                }
            }
            if (best == null) return;
            int units;
            int fromPouch = pouch != null ? ContainerRules.CountUnits(pouch, best.id) : 0;
            if (fromPouch > 0)
            {
                int want = Math.Min(maxUnits, fromPouch);
                int taken;
                ContainerRules.ConsumeUnits(pouch, best.id, want, cfg.itemStackLimit > 0 ? cfg.itemStackLimit : ItemStacks.DefaultStackLimit, out taken);
                units = taken;
            }
            else
            {
                units = Math.Min(maxUnits, StashRules.UnitsOf(city.crate, best.id));
                if (units > 0) StashRules.RemoveUnits(city.crate, best.id, units);
            }
            if (units <= 0) return;
            int total = units * bestPrice;
            gm.AddDirtyCash(total);
            gm.Ledger.RecordSale(best.id, best.displayName, best.scheme, units, total, 0);
            staff.lastActionTick = tick;
            string label = string.IsNullOrEmpty(best.displayName) ? best.id : best.displayName;
            SimLog.Add(state, cfg, tick, staff.cityId, WorldEventTypes.DealerSold, "dealer", staff.id,
                "Dealer sold " + SimLog.N(units) + " " + label + " — $" + SimLog.N(total) + " dirty.");
            if (cfg.staffDealerHeatPerDay != 0) gm.AddHeat(staff.cityId, cfg.staffDealerHeatPerDay);

            // Robbery roll (deterministic per staff and tick).
            int robPerMille = cfg.staffDealerRobbedChancePerMille;
            if (robPerMille > 0)
            {
                DeterministicRng rng = DeterministicRng.Create(staff.id ?? "", tick, RngSalts.DealerRobbed);
                if (rng.NextInt(1000) < robPerMille)
                {
                    int dirty = state.player.dirtyCash;
                    int stolen = (int)Math.Floor(dirty * (double)Math.Max(0f, cfg.staffDealerRobDirtyFraction) + 1e-9);
                    int cap = cfg.staffDealerRobDirtyCap < 0 ? 0 : cfg.staffDealerRobDirtyCap;
                    if (stolen > cap) stolen = cap;
                    if (stolen > dirty) stolen = dirty;
                    if (stolen < 0) stolen = 0;
                    if (stolen > 0) gm.AddDirtyCash(-stolen);
                    SimLog.Add(state, cfg, tick, staff.cityId, WorldEventTypes.DealerRobbed, "dealer", staff.id,
                        "Dealer robbed: " + (string.IsNullOrEmpty(staff.displayName) ? staff.id : staff.displayName) + " lost $" + SimLog.N(stolen) + " dirty on the route.");
                }
            }

            // Arrest roll.
            int arrestPerMille = cfg.staffDealerArrestedChancePerMille;
            if (arrestPerMille > 0)
            {
                DeterministicRng rng = DeterministicRng.Create(staff.id ?? "", tick, RngSalts.DealerArrested);
                if (rng.NextInt(1000) < arrestPerMille)
                {
                    int days = cfg.staffDealerArrestDays < 0 ? 0 : cfg.staffDealerArrestDays;
                    staff.inactiveUntilTick = tick + (long)days * 24L;
                    if (cfg.staffDealerArrestHeat != 0) gm.AddHeat(staff.cityId, cfg.staffDealerArrestHeat);
                    SimLog.Add(state, cfg, tick, staff.cityId, WorldEventTypes.DealerArrested, "dealer", staff.id,
                        "Dealer arrested: " + (string.IsNullOrEmpty(staff.displayName) ? staff.id : staff.displayName) + " was picked up — out for " + SimLog.N(days) + " days.");
                }
            }
        }

        /// <summary>Dealer unit price: DealRules.UnitPrice + the city's preferred-product tip (RegularRules.SalePreferenceBonusPercent).</summary>
        public static int DealerUnitPrice(GameManager gm, CityState city, ProductData product)
        {
            if (gm == null || city == null || product == null) return 0;
            int price = DealRules.UnitPrice(gm.State, gm.Config, gm.Catalog, city, product);
            int prefPct = RegularRules.SalePreferenceBonusPercent(city, gm.Config, product.id);
            if (prefPct > 0) price += (int)((long)price * prefPct / 100);
            return price;
        }
    }
}
