using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Wave A — the hands-on physical labour + logistics loop, Core slice:
    ///   A1 schedule spine (ScheduleRules + GameManager phase helpers + AdvanceTick lock gate);
    ///   A2 inventory (StashState + deposit/withdraw), site waste/care (WasteRules) and trash
    ///      collection (TryCollectTrash / TryCollectTrashSite).
    /// </summary>
    [TestFixture]
    public class HandsLoopTests
    {
        private const string GrowSite = "ashford_grow_x";
        private const string ProducerId = "producer_bud";

        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _cfg.rivalExpansionBaseChancePerMille = 0;
            _cfg.undercoverChancePerMille = 0;
            _catalog = BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private static WorldCatalog BuildCatalog()
        {
            WorldCatalog c = Slice.BuildCatalog();
            c.businesses.Add(new BusinessData { id = "grow_biz", displayName = "Grow Room", kind = "grow", askPrice = 220, scheme = Underlord.Core.Minigames.MoneyScheme.Bud, hasLab = true });
            c.sites.Add(new BusinessSiteData { siteId = GrowSite, cityId = Slice.Ashford, kind = "grow", incomePerTick = 10, integrityMax = 100, isHQ = false, sceneBindingId = GrowSite });
            c.FindCity(Slice.Ashford).businessSites.Add(GrowSite);
            c.underlinks.Add(new UnderlinkData
            {
                id = ProducerId, displayName = "Bud Producer", factionId = "", competence = 70, dialogueTreeId = "",
                bottlesPerDay = 4, bottleQuality = 0.95f, productionProductId = "herb", wagePerDay = 12, productionSiteKind = "grow"
            });
            c.products.Add(new ProductData { id = "herb", displayName = "Heartland Green", baseCost = 8, baseValue = 24, maxIngredients = 2, harvestQuality = true });
            return c;
        }

        private GameManager NewGame()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            gm.NewGame();
            return gm;
        }

        private static long T(int day, int hour)
        {
            return (long)(day - 1) * 24 + hour;
        }

        // ------------------------------------------------------------------ A1: schedule spine

        [Test]
        public void PhaseOf_MapsEveryBoundaryHour()
        {
            // Day 1 hours 00..23 and the next day's first hours (tick 24+).
            Assert.AreEqual(SchedulePhase.Curfew, ScheduleRules.PhaseOf(T(1, 0), _cfg), "00:00 curfew");
            Assert.AreEqual(SchedulePhase.Curfew, ScheduleRules.PhaseOf(T(1, 3), _cfg), "03:00 curfew");
            Assert.AreEqual(SchedulePhase.Locked, ScheduleRules.PhaseOf(T(1, 4), _cfg), "04:00 locked");
            Assert.AreEqual(SchedulePhase.Locked, ScheduleRules.PhaseOf(T(1, 6), _cfg), "06:00 locked");
            Assert.AreEqual(SchedulePhase.Morning, ScheduleRules.PhaseOf(T(1, 7), _cfg), "07:00 morning");
            Assert.AreEqual(SchedulePhase.Day, ScheduleRules.PhaseOf(T(1, 8), _cfg), "08:00 day");
            Assert.AreEqual(SchedulePhase.Day, ScheduleRules.PhaseOf(T(1, 17), _cfg), "17:00 day");
            Assert.AreEqual(SchedulePhase.Dusk, ScheduleRules.PhaseOf(T(1, 18), _cfg), "18:00 dusk");
            Assert.AreEqual(SchedulePhase.Dusk, ScheduleRules.PhaseOf(T(1, 20), _cfg), "20:00 dusk");
            Assert.AreEqual(SchedulePhase.Curfew, ScheduleRules.PhaseOf(T(1, 21), _cfg), "21:00 curfew");
            Assert.AreEqual(SchedulePhase.Curfew, ScheduleRules.PhaseOf(T(1, 23), _cfg), "23:00 curfew");
            Assert.AreEqual(SchedulePhase.Locked, ScheduleRules.PhaseOf(T(2, 4), _cfg), "day 2 04:00 locked");
            Assert.AreEqual(SchedulePhase.Curfew, ScheduleRules.PhaseOf(T(2, 0), _cfg), "day 2 00:00 curfew");
        }

        [Test]
        public void PhaseOf_UsesTheConfigBoundaries_NotLiterals()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.shopsOpenHour = 9;
            cfg.shopsCloseHour = 17;
            cfg.warehouseOpenHour = 17;
            cfg.curfewHour = 20;
            cfg.clockLockHour = 2;
            cfg.wakeHour = 6;
            Assert.AreEqual(SchedulePhase.Locked, ScheduleRules.PhaseOf(2, cfg));
            Assert.AreEqual(SchedulePhase.Locked, ScheduleRules.PhaseOf(5, cfg));
            Assert.AreEqual(SchedulePhase.Morning, ScheduleRules.PhaseOf(6, cfg));
            Assert.AreEqual(SchedulePhase.Morning, ScheduleRules.PhaseOf(8, cfg));
            Assert.AreEqual(SchedulePhase.Day, ScheduleRules.PhaseOf(9, cfg));
            Assert.AreEqual(SchedulePhase.Dusk, ScheduleRules.PhaseOf(17, cfg));
            Assert.AreEqual(SchedulePhase.Curfew, ScheduleRules.PhaseOf(20, cfg));
            Assert.AreEqual(SchedulePhase.Curfew, ScheduleRules.PhaseOf(1, cfg));
        }

        [Test]
        public void SchedulePredicates_AreConsistentWithPhases()
        {
            Assert.IsTrue(ScheduleRules.IsLocked(T(1, 4), _cfg) && ScheduleRules.IsLocked(T(1, 6), _cfg));
            Assert.IsFalse(ScheduleRules.IsLocked(T(1, 3), _cfg) || ScheduleRules.IsLocked(T(1, 7), _cfg));
            Assert.IsTrue(ScheduleRules.IsShopOpen(T(1, 8), _cfg) && ScheduleRules.IsShopOpen(T(1, 17), _cfg));
            Assert.IsFalse(ScheduleRules.IsShopOpen(T(1, 7), _cfg) || ScheduleRules.IsShopOpen(T(1, 18), _cfg));
            Assert.IsTrue(ScheduleRules.IsWarehouseOpen(T(1, 18), _cfg) && ScheduleRules.IsWarehouseOpen(T(1, 20), _cfg));
            Assert.IsFalse(ScheduleRules.IsWarehouseOpen(T(1, 17), _cfg) || ScheduleRules.IsWarehouseOpen(T(1, 21), _cfg));
            Assert.IsTrue(ScheduleRules.IsCurfew(T(1, 21), _cfg) && ScheduleRules.IsCurfew(T(1, 0), _cfg) && ScheduleRules.IsCurfew(T(1, 3), _cfg));
            Assert.IsFalse(ScheduleRules.IsCurfew(T(1, 4), _cfg) || ScheduleRules.IsCurfew(T(1, 20), _cfg));
            for (int hour = 0; hour < 24; hour++)
            {
                long tick = T(1, hour);
                SchedulePhase phase = ScheduleRules.PhaseOf(tick, _cfg);
                Assert.AreEqual(phase == SchedulePhase.Day, ScheduleRules.IsShopOpen(tick, _cfg), hour + " shop-open matches Day");
                Assert.AreEqual(phase == SchedulePhase.Dusk, ScheduleRules.IsWarehouseOpen(tick, _cfg), hour + " warehouse matches Dusk");
                Assert.AreEqual(phase == SchedulePhase.Locked, ScheduleRules.IsLocked(tick, _cfg), hour + " locked matches Locked");
                Assert.AreEqual(phase == SchedulePhase.Curfew, ScheduleRules.IsCurfew(tick, _cfg), hour + " curfew matches Curfew");
            }
        }

        [Test]
        public void NextTickHelpers_FindTheNextBoundaryStrictlyAfterTick()
        {
            Assert.AreEqual(T(1, 7), ScheduleRules.NextWakeTick(T(1, 5), _cfg), "05:00 -> today 07:00");
            Assert.AreEqual(T(2, 7), ScheduleRules.NextWakeTick(T(1, 7), _cfg), "07:00 -> tomorrow 07:00");
            Assert.AreEqual(T(1, 4), ScheduleRules.NextLockTick(T(1, 3), _cfg), "03:00 -> 04:00");
            Assert.AreEqual(T(2, 4), ScheduleRules.NextLockTick(T(1, 4), _cfg), "04:00 -> tomorrow 04:00");
            Assert.AreEqual(T(1, 21), ScheduleRules.NextCurfewTick(T(1, 20), _cfg), "20:00 -> 21:00");
            Assert.AreEqual(T(2, 21), ScheduleRules.NextCurfewTick(T(1, 21), _cfg), "21:00 -> tomorrow 21:00");
            Assert.AreEqual(T(1, 8), ScheduleRules.NextShopOpenTick(T(1, 7), _cfg), "07:00 -> 08:00");
            Assert.AreEqual(T(2, 8), ScheduleRules.NextShopOpenTick(T(1, 8), _cfg), "08:00 -> tomorrow 08:00");
            Assert.AreEqual(T(1, 18), ScheduleRules.NextTickOfHour(T(1, 17), 18, _cfg));
            Assert.AreEqual(T(2, 0), ScheduleRules.NextTickOfHour(T(1, 23), 0, _cfg), "23:00 -> tomorrow 00:00");
        }

        [Test]
        public void GameManager_PhaseHelpers_TrackTheClock()
        {
            GameManager gm = NewGame();
            Assert.AreEqual(7, gm.State.tickIndex);
            Assert.AreEqual(SchedulePhase.Morning, gm.CurrentPhase);
            Assert.IsFalse(gm.IsShopOpenNow);
            Assert.IsFalse(gm.IsWarehouseOpenNow);
            Assert.IsFalse(gm.IsCurfewNow);
            Assert.IsFalse(gm.IsClockLocked);

            Assert.IsTrue(gm.AdvanceTick());
            Assert.AreEqual(8, gm.State.tickIndex);
            Assert.AreEqual(SchedulePhase.Day, gm.CurrentPhase);
            Assert.IsTrue(gm.IsShopOpenNow);

            gm.AdvanceTicks(10); // tick 18 = 18:00
            Assert.AreEqual(18, gm.State.tickIndex);
            Assert.AreEqual(SchedulePhase.Dusk, gm.CurrentPhase);
            Assert.IsTrue(gm.IsWarehouseOpenNow);
            Assert.IsFalse(gm.IsShopOpenNow);

            gm.AdvanceTicks(3); // tick 21 = 21:00
            Assert.AreEqual(21, gm.State.tickIndex);
            Assert.AreEqual(SchedulePhase.Curfew, gm.CurrentPhase);
            Assert.IsTrue(gm.IsCurfewNow);
            Assert.IsFalse(gm.IsWarehouseOpenNow);
        }

        [Test]
        public void AdvanceTick_StopsAt04_RefusesWhileLocked_AndSleepResumesAt07()
        {
            GameManager gm = NewGame();
            gm.AdvanceTicks(20); // tick 27 = 03:00 (last curfew hour)
            Assert.AreEqual(27, gm.State.tickIndex);
            Assert.IsFalse(gm.IsClockLocked);
            Assert.IsTrue(gm.AdvanceTick(), "03:00 -> 04:00 is allowed");
            Assert.AreEqual(28, gm.State.tickIndex, "tick 28 = 04:00");
            Assert.IsTrue(gm.IsClockLocked);
            Assert.AreEqual(SchedulePhase.Locked, gm.CurrentPhase);

            Assert.IsFalse(gm.AdvanceTick(), "the live clock refuses while locked");
            Assert.AreEqual(28, gm.State.tickIndex, "state unchanged while locked");
            Assert.IsFalse(gm.AdvanceTick());
            Assert.AreEqual(28, gm.State.tickIndex);

            int slept = gm.Sleep();
            Assert.AreEqual(3, slept, "04:00 -> 07:00 is 3 ticks");
            Assert.AreEqual(31, gm.State.tickIndex, "tick 31 = Day 2 07:00");
            Assert.AreEqual(SchedulePhase.Morning, gm.CurrentPhase);
            Assert.IsFalse(gm.IsClockLocked);
            Assert.IsTrue(gm.AdvanceTick(), "the clock ticks again after sleeping");
            Assert.AreEqual(32, gm.State.tickIndex);
        }

        [Test]
        public void AdvanceTicks_IsTheBulkAdvance_AndCrossesLockedHours()
        {
            GameManager gm = NewGame();
            Assert.AreEqual(24, gm.AdvanceTicks(24));
            Assert.AreEqual(31, gm.State.tickIndex, "bulk advance keeps its exact count across 04:00-07:00");
            Assert.AreEqual(17, gm.AdvanceTicks(17));
            Assert.AreEqual(48, gm.State.tickIndex);
            Assert.AreEqual(0, gm.AdvanceTicks(0));
            Assert.AreEqual(0, gm.AdvanceTicks(-5));
        }

        [Test]
        public void Sleep_FromCurfew_LandsOnWakeHour_AndReturnsTicksAdvanced()
        {
            GameManager gm = NewGame();
            gm.AdvanceTicks(16); // tick 23 = 23:00
            Assert.AreEqual(23, gm.State.tickIndex);
            Assert.AreEqual(8, gm.Sleep(), "23:00 -> 07:00 = 8 ticks");
            Assert.AreEqual(31, gm.State.tickIndex);
            Assert.AreEqual(SchedulePhase.Morning, gm.CurrentPhase);
        }

        // ------------------------------------------------------------------ A2: stashes

        [Test]
        public void TryCreateStash_AssignsIdsAndKindCapacities()
        {
            GameManager gm = NewGame();
            string roomId, lockerId, trunkId, warehouseId;
            Assert.IsTrue(gm.TryCreateStash(Slice.Ashford, StashKinds.Room, out roomId).success);
            Assert.AreEqual("stash_1", roomId);
            Assert.IsTrue(gm.TryCreateStash(Slice.Ashford, StashKinds.Locker, out lockerId).success);
            Assert.AreEqual("stash_2", lockerId);
            Assert.IsTrue(gm.TryCreateStash(Slice.Ashford, StashKinds.Trunk, out trunkId).success);
            Assert.IsTrue(gm.TryCreateStash(Slice.Ashford, StashKinds.Warehouse, out warehouseId).success);
            Assert.AreEqual(12, gm.FindStash(roomId).capacity);
            Assert.AreEqual(24, gm.FindStash(lockerId).capacity);
            Assert.AreEqual(40, gm.FindStash(trunkId).capacity);
            Assert.AreEqual(200, gm.FindStash(warehouseId).capacity);
            Assert.AreEqual(4, gm.Stashes.Count);
            Assert.AreEqual("room", gm.FindStash(roomId).kind);
            Assert.AreEqual(Slice.Ashford, gm.FindStash(roomId).cityId);
            Assert.AreEqual("", gm.FindStash(roomId).productId);
            Assert.AreEqual(0, gm.FindStash(roomId).count);
        }

        [Test]
        public void TryCreateStash_RejectsUnknownCityKindAndZeroCapacity()
        {
            GameManager gm = NewGame();
            string id;
            Assert.IsFalse(gm.TryCreateStash("nowhere", StashKinds.Room, out id).success);
            Assert.IsTrue(gm.TryCreateStash("nowhere", StashKinds.Room, out id).error.Contains("unknown city"));
            Assert.IsFalse(gm.TryCreateStash(Slice.Ashford, "closet", out id).success);
            Assert.IsTrue(gm.TryCreateStash(Slice.Ashford, "closet", out id).error.Contains("unknown stash kind"));
            _cfg.stashCapacityRoom = 0;
            Assert.IsFalse(gm.TryCreateStash(Slice.Ashford, StashKinds.Room, out id).success);
            Assert.AreEqual(0, gm.Stashes.Count);
        }

        [Test]
        public void StashDepositAndWithdraw_ConserveUnits()
        {
            GameManager gm = NewGame();
            string stashId;
            Assert.IsTrue(gm.TryCreateStash(Slice.Ashford, StashKinds.Room, out stashId).success);
            List<BottleStock> crate = gm.State.FindCity(Slice.Ashford).crate;
            BottleStocks.Add(crate, Slice.ProductBourbon, 100, 10);

            CoreResult dep = gm.TryDepositStash(stashId, Slice.ProductBourbon, 6);
            Assert.IsTrue(dep.success, dep.error);
            Assert.AreEqual(4, StashRules.UnitsOf(crate, Slice.ProductBourbon), "crate keeps 4");
            Assert.AreEqual(6, gm.FindStash(stashId).count, "stash holds 6");
            Assert.AreEqual(Slice.ProductBourbon, gm.FindStash(stashId).productId);
            Assert.AreEqual(10, StashRules.UnitsOf(crate, Slice.ProductBourbon) + gm.FindStash(stashId).count, "units conserved");

            CoreResult tooMany = gm.TryDepositStash(stashId, Slice.ProductBourbon, 5);
            Assert.IsFalse(tooMany.success, "only 4 left in the crate");
            Assert.AreEqual(4, StashRules.UnitsOf(crate, Slice.ProductBourbon), "atomic failure leaves the crate untouched");
            Assert.AreEqual(6, gm.FindStash(stashId).count);

            CoreResult wd = gm.TryWithdrawStash(stashId, Slice.ProductBourbon, 2);
            Assert.IsTrue(wd.success, wd.error);
            Assert.AreEqual(4, gm.FindStash(stashId).count);
            Assert.AreEqual(6, StashRules.UnitsOf(crate, Slice.ProductBourbon), "crate back to 6");
            Assert.AreEqual(10, StashRules.UnitsOf(crate, Slice.ProductBourbon) + gm.FindStash(stashId).count, "units conserved");

            Assert.IsFalse(gm.TryWithdrawStash(stashId, Slice.ProductBourbon, 5).success, "only 4 in the stash");
            Assert.AreEqual(4, gm.FindStash(stashId).count, "atomic failure leaves the stash untouched");
        }

        [Test]
        public void StashDeposit_EnforcesCapacitySingleProductAndValidation()
        {
            GameManager gm = NewGame();
            string stashId;
            Assert.IsTrue(gm.TryCreateStash(Slice.Ashford, StashKinds.Room, out stashId).success); // capacity 12
            List<BottleStock> crate = gm.State.FindCity(Slice.Ashford).crate;
            BottleStocks.Add(crate, Slice.ProductBourbon, 100, 20);
            BottleStocks.Add(crate, "herb", 101, 5);

            Assert.IsFalse(gm.TryDepositStash("stash_missing", Slice.ProductBourbon, 1).success);
            Assert.IsFalse(gm.TryDepositStash(stashId, "nope", 1).success);
            Assert.IsFalse(gm.TryDepositStash(stashId, Slice.ProductBourbon, 0).success);
            Assert.IsFalse(gm.TryDepositStash(stashId, Slice.ProductBourbon, -3).success);

            Assert.IsTrue(gm.TryDepositStash(stashId, Slice.ProductBourbon, 12).success, "exactly capacity");
            Assert.IsFalse(gm.TryDepositStash(stashId, Slice.ProductBourbon, 1).success, "capacity 12 reached");
            CoreResult cap = gm.TryDepositStash(stashId, Slice.ProductBourbon, 1);
            Assert.IsTrue(cap.error.Contains("capacity"), cap.error);

            // Single product per stash: another product is refused even with crate stock.
            CoreResult wrong = gm.TryDepositStash(stashId, "herb", 1);
            Assert.IsFalse(wrong.success);
            Assert.IsTrue(wrong.error.Contains("holds"), wrong.error);
            Assert.AreEqual(5, StashRules.UnitsOf(crate, "herb"), "herb crate untouched");
            Assert.AreEqual(0, gm.TryWithdrawStash(stashId, "herb", 1).success ? 1 : 0, "cannot withdraw a product the stash does not hold");
        }

        [Test]
        public void StashWithdraw_AddsPlainStandardQualityBottlesToTheStashCityCrate()
        {
            GameManager gm = NewGame();
            string stashId;
            gm.TryCreateStash(Slice.Ashford, StashKinds.Trunk, out stashId);
            List<BottleStock> crate = gm.State.FindCity(Slice.Ashford).crate;
            BottleStocks.Add(crate, "herb", 110, 3); // produced quality stack
            Assert.IsTrue(gm.TryDepositStash(stashId, "herb", 3).success);
            Assert.AreEqual(0, StashRules.UnitsOf(crate, "herb"));

            Assert.IsTrue(gm.TryWithdrawStash(stashId, "herb", 2).success);
            Assert.AreEqual(2, StashRules.UnitsOf(crate, "herb"));
            Assert.AreEqual(2, BottleStocks.CountOf(crate, "herb", 100, null), "withdrawn units are plain standard-quality bottles");
            Assert.AreEqual(1, gm.FindStash(stashId).count);
        }

        // ------------------------------------------------------------------ A2: waste & care

        [Test]
        public void WasteRules_CareFor_FormulaAndClamp()
        {
            Assert.AreEqual(100, WasteRules.CareFor(0, _cfg));
            Assert.AreEqual(98, WasteRules.CareFor(1, _cfg));
            Assert.AreEqual(80, WasteRules.CareFor(10, _cfg));
            Assert.AreEqual(0, WasteRules.CareFor(50, _cfg));
            Assert.AreEqual(0, WasteRules.CareFor(75, _cfg), "floored at 0");
            Assert.AreEqual(0, WasteRules.ClampWaste(-4, _cfg));
            Assert.AreEqual(50, WasteRules.ClampWaste(80, _cfg), "waste capped at wasteCapPerSite");
            BalanceConfig custom = _cfg.Clone();
            custom.carePenaltyPerWaste = 3;
            Assert.AreEqual(70, WasteRules.CareFor(10, custom));
            custom.careMax = 80;
            Assert.AreEqual(50, WasteRules.CareFor(10, custom));
        }

        [Test]
        public void WasteRules_AddWasteAndClearWaste_KeepCareInSync()
        {
            BusinessState b = new BusinessState { siteId = "x", kind = "grow", owner = OwnerIds.Player };
            Assert.AreEqual(0, b.waste);
            Assert.AreEqual(100, b.care, "new business state starts clean");
            WasteRules.AddWaste(b, 6, _cfg);
            Assert.AreEqual(6, b.waste);
            Assert.AreEqual(88, b.care);
            WasteRules.AddWaste(b, 0, _cfg);
            WasteRules.AddWaste(b, -5, _cfg);
            Assert.AreEqual(6, b.waste, "non-positive units are ignored");
            WasteRules.AddWaste(b, 100, _cfg);
            Assert.AreEqual(50, b.waste, "capped at 50");
            Assert.AreEqual(0, b.care);
            WasteRules.ClearWaste(b, _cfg);
            Assert.AreEqual(0, b.waste);
            Assert.AreEqual(100, b.care);
        }

        [Test]
        public void Waste_AccruesAtDayRollover_ForOwnedLabSiteWhenUnderlingsProduce()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness(GrowSite, 0).success);
            Assert.IsTrue(gm.TryRecruitWorker(ProducerId).success);
            Assert.IsTrue(gm.TryAssignUnderling(ProducerId, Slice.Ashford).success);

            gm.AdvanceTicks(17); // tick 24: first day rollover
            Assert.AreEqual(24, gm.State.tickIndex);
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            Assert.AreEqual(4, grow.waste, "4 units produced -> 4 bags of waste");
            Assert.AreEqual(92, grow.care, "care = 100 - 4 * 2");
            Assert.AreEqual(4, StashRules.UnitsOf(ash.crate, "herb"), "producer output still lands in the crate");

            gm.AdvanceTicks(24); // tick 48: second rollover
            Assert.AreEqual(8, grow.waste);
            Assert.AreEqual(84, grow.care);
        }

        [Test]
        public void Waste_CapsAtWasteCapPerSite_AndCareFloorsAtZero()
        {
            _cfg.wasteCapPerSite = 5;
            GameManager gm = NewGame();
            gm.TryBuyBusiness(GrowSite, 0);
            gm.TryRecruitWorker(ProducerId);
            gm.TryAssignUnderling(ProducerId, Slice.Ashford);
            gm.AdvanceTicks(17); // day 1: +4
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            Assert.AreEqual(4, grow.waste);
            gm.AdvanceTicks(24); // day 2: +4 capped at 5
            Assert.AreEqual(5, grow.waste, "waste capped at wasteCapPerSite");
            Assert.AreEqual(90, grow.care);
        }

        [Test]
        public void Waste_DoesNotAccrue_WithoutProductionOrOwnership()
        {
            GameManager gm = NewGame();
            gm.TryBuyBusiness(GrowSite, 0);
            gm.AdvanceTicks(17); // rollover with no producer assigned
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            Assert.AreEqual(0, grow.waste, "no production, no waste");
            Assert.AreEqual(100, grow.care);

            GameManager gm2 = NewGame();
            gm2.TryRecruitWorker(ProducerId);
            gm2.TryAssignUnderling(ProducerId, Slice.Ashford); // no grow site owned -> no production gate
            gm2.AdvanceTicks(17);
            Assert.AreEqual(0, StashRules.UnitsOf(gm2.State.FindCity(Slice.Ashford).crate, "herb"), "production gate: no site, no output");
            BusinessState unownedGrow = gm2.State.FindBusiness(GrowSite, out CityState ash2);
            Assert.AreEqual(0, unownedGrow.waste);
        }

        // ------------------------------------------------------------------ A2: trash collection

        [Test]
        public void TrashCollectSite_PaysPerBag_ResetsWasteAndCare_AndLogsEvent()
        {
            GameManager gm = NewGame();
            gm.TryBuyBusiness(GrowSite, 0);
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            WasteRules.AddWaste(grow, 10, _cfg);
            Assert.AreEqual(10, grow.waste);
            Assert.AreEqual(80, grow.care);

            int before = gm.State.player.dirtyCash;
            int paid = gm.TryCollectTrashSite(GrowSite);
            Assert.AreEqual(40, paid, "10 bags x $4");
            Assert.AreEqual(before + 40, gm.State.player.dirtyCash);
            Assert.AreEqual(0, grow.waste);
            Assert.AreEqual(100, grow.care);

            bool logged = false;
            for (int i = 0; i < gm.State.log.Count; i++)
            {
                if (gm.State.log[i].type == WorldEventTypes.TrashCollected && gm.State.log[i].targetId == GrowSite) logged = true;
            }
            Assert.IsTrue(logged, "trash_collected event logged");

            Assert.AreEqual(0, gm.TryCollectTrashSite(GrowSite), "nothing left to collect");
        }

        [Test]
        public void TrashCollectCity_CollectsEveryOwnedSiteOfThatCity()
        {
            GameManager gm = NewGame();
            gm.TryBuyBusiness(GrowSite, 0);
            gm.TryBuyBusiness(Slice.SpurAshford, 0);
            gm.TryBuyBusiness(Slice.DinerAshford, 0);
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            BusinessState spur = gm.State.FindBusiness(Slice.SpurAshford, out CityState ashSpur);
            BusinessState diner = gm.State.FindBusiness(Slice.DinerAshford, out CityState ashDiner);
            WasteRules.AddWaste(grow, 3, _cfg);
            WasteRules.AddWaste(spur, 5, _cfg);
            WasteRules.AddWaste(diner, 0, _cfg);

            int before = gm.State.player.dirtyCash;
            int paid = gm.TryCollectTrash(Slice.Ashford);
            Assert.AreEqual(32, paid, "(3 + 5) bags x $4");
            Assert.AreEqual(before + 32, gm.State.player.dirtyCash);
            Assert.AreEqual(0, grow.waste);
            Assert.AreEqual(0, spur.waste);
            Assert.AreEqual(100, grow.care);
            Assert.AreEqual(100, spur.care);
            Assert.AreEqual(0, gm.TryCollectTrash(Slice.Ashford), "already clean");
            Assert.AreEqual(0, gm.TryCollectTrash("nowhere"));
        }

        [Test]
        public void TrashCollect_IgnoresUnownedAndUnknownSites()
        {
            GameManager gm = NewGame();
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash); // not owned yet
            WasteRules.AddWaste(grow, 7, _cfg);
            Assert.AreEqual(0, gm.TryCollectTrashSite(GrowSite), "unowned site cannot be cleaned for cash");
            Assert.AreEqual(7, grow.waste, "unowned waste untouched");
            Assert.AreEqual(0, gm.TryCollectTrash(Slice.Ashford));
            Assert.AreEqual(0, gm.TryCollectTrashSite("no_such_site"));
        }

        [Test]
        public void TrashCollect_UsesTrashCashPerBagTunable()
        {
            _cfg.trashCashPerBag = 7;
            GameManager gm = NewGame();
            gm.TryBuyBusiness(GrowSite, 0);
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            WasteRules.AddWaste(grow, 4, _cfg);
            Assert.AreEqual(28, gm.TryCollectTrashSite(GrowSite), "4 x $7");
        }

        // ------------------------------------------------------------------ save / normalise

        [Test]
        public void SaveRoundTrip_PreservesStashesWasteAndCare()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.TryBuyBusiness(GrowSite, 0);
            string stashId;
            gm.TryCreateStash(Slice.Ashford, StashKinds.Warehouse, out stashId);
            BottleStocks.Add(gm.State.FindCity(Slice.Ashford).crate, "herb", 100, 9);
            Assert.IsTrue(gm.TryDepositStash(stashId, "herb", 4).success);
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            WasteRules.AddWaste(grow, 6, _cfg);

            Assert.IsTrue(saves.Save(gm.State));
            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(13, result.fromSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "Wave A fields round-trip deep-equal");
            Assert.AreEqual(1, result.state.player.stashes.Count);
            Assert.AreEqual("herb", result.state.player.stashes[0].productId);
            Assert.AreEqual(4, result.state.player.stashes[0].count);
            Assert.AreEqual(200, result.state.player.stashes[0].capacity);
            Assert.AreEqual(6, grow.waste);
            Assert.AreEqual(88, grow.care);
        }

        [Test]
        public void Normalise_RepairsStashAndWasteFields()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.stashes = null;
            state.cities[0].businesses[0].waste = -3;
            state.cities[0].businesses[0].care = 999;
            SaveMigration.Normalise(state);
            Assert.IsNotNull(state.player.stashes);
            Assert.AreEqual(0, state.cities[0].businesses[0].waste);
            Assert.AreEqual(100, state.cities[0].businesses[0].care, "care clamped to 0..100 (and repaired when waste is 0)");

            state.player.stashes = new List<StashState>
            {
                null,
                new StashState { id = "stash_1", kind = "room", cityId = Slice.Ashford, productId = "bourbon", count = 99, capacity = 12 },
                new StashState { id = "", kind = "room", cityId = Slice.Ashford, capacity = 12 }
            };
            SaveMigration.Normalise(state);
            Assert.AreEqual(1, state.player.stashes.Count);
            Assert.AreEqual(12, state.player.stashes[0].count, "count clamped to capacity");
        }

        [Test]
        public void NewState_HasNoStashes_AndCleanSites()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            Assert.IsNotNull(state.player.stashes);
            Assert.AreEqual(0, state.player.stashes.Count);
            for (int c = 0; c < state.cities.Count; c++)
            {
                for (int b = 0; b < state.cities[c].businesses.Count; b++)
                {
                    Assert.AreEqual(0, state.cities[c].businesses[b].waste);
                    Assert.AreEqual(100, state.cities[c].businesses[b].care);
                }
            }
        }
    }
}
