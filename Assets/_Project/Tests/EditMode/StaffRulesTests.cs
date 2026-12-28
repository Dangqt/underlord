using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Wave C — staff automation v1 (schemaVersion 8): StaffMember state, StaffRoles,
    /// StaffRules (botanist / handler tick actions, payroll, dealer sales / robbery / arrest),
    /// GameManager staff verbs and the save / migration contract.
    /// </summary>
    [TestFixture]
    public class StaffRulesTests
    {
        private const string GrowSite = "ashford_grow_fx";
        private const string CardSite = "city_b_card_room_fx";

        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _cfg.rivalExpansionBaseChancePerMille = 0;
            _cfg.undercoverChancePerMille = 0;
            DealerChancesOff(_cfg);
            _cfg.clockLockHour = 0;
            _cfg.wakeHour = 0;
            _catalog = BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private static void DealerChancesOff(BalanceConfig cfg)
        {
            cfg.staffDealerRobbedChancePerMille = 0;
            cfg.staffDealerArrestedChancePerMille = 0;
        }

        private static WorldCatalog BuildCatalog()
        {
            WorldCatalog c = Slice.BuildCatalog();
            c.products.Add(new ProductData { id = "herb", displayName = "Heartland Green", baseCost = 8, baseValue = 24, maxIngredients = 2, harvestQuality = true, lineId = "bud", scheme = Underlord.Core.Minigames.MoneyScheme.Bud });
            c.products.Add(new ProductData { id = "chips", displayName = "House Chips", baseCost = 8, baseValue = 32, maxIngredients = 3, scheme = Underlord.Core.Minigames.MoneyScheme.Gambling });
            c.businesses.Add(new BusinessData { id = "grow_fx", displayName = "Back-Room Grow", kind = "grow_fx", askPrice = 220, scheme = Underlord.Core.Minigames.MoneyScheme.Bud, hasLab = true, lineId = "bud" });
            c.businesses.Add(new BusinessData { id = "card_room_fx", displayName = "Card Room", kind = "card_room_fx", askPrice = 420, scheme = Underlord.Core.Minigames.MoneyScheme.Gambling });
            c.sites.Add(new BusinessSiteData { siteId = GrowSite, cityId = Slice.Ashford, kind = "grow_fx", incomePerTick = 14, integrityMax = 100, isHQ = false, sceneBindingId = GrowSite });
            c.FindCity(Slice.Ashford).businessSites.Add(GrowSite);
            c.sites.Add(new BusinessSiteData { siteId = CardSite, cityId = Slice.CityB, kind = "card_room_fx", incomePerTick = 4, integrityMax = 100, isHQ = false, sceneBindingId = CardSite });
            c.FindCity(Slice.CityB).businessSites.Add(CardSite);
            return c;
        }

        private GameManager NewGame(BalanceConfig cfg = null)
        {
            GameManager gm = new GameManager(cfg ?? _cfg, _catalog);
            gm.NewGame();
            return gm;
        }

        /// <summary>New game owning the Ashford grow site and the Red Mesa card room, clean 550.</summary>
        private GameManager Owned(BalanceConfig cfg = null)
        {
            GameManager gm = NewGame(cfg);
            Assert.IsTrue(gm.TryBuyBusiness(GrowSite, 0).success);
            Assert.IsTrue(gm.TryBuyBusiness(CardSite, 0).success);
            gm.AddCleanCash(500); // 50 -> 550
            return gm;
        }

        private static int CountLog(GameManager gm, string type)
        {
            int n = 0;
            for (int i = 0; i < gm.State.log.Count; i++) if (gm.State.log[i].type == type) n++;
            return n;
        }

        private static string FindLogSummary(GameManager gm, string type)
        {
            for (int i = gm.State.log.Count - 1; i >= 0; i--) if (gm.State.log[i].type == type) return gm.State.log[i].summary;
            return "";
        }

        // ------------------------------------------------------------------ state / roles / fees

        [Test]
        public void StaffRoles_AreThreeKnownRoles()
        {
            Assert.IsTrue(StaffRoles.IsKnown("botanist"));
            Assert.IsTrue(StaffRoles.IsKnown("handler"));
            Assert.IsTrue(StaffRoles.IsKnown("dealer"));
            Assert.IsFalse(StaffRoles.IsKnown("courier"));
            Assert.IsFalse(StaffRoles.IsKnown(""));
            Assert.IsFalse(StaffRoles.IsKnown(null));
        }

        [Test]
        public void FeesAndWages_ComeFromBalanceConfig()
        {
            Assert.AreEqual(150, StaffRules.HiringFee(StaffRoles.Botanist, _cfg));
            Assert.AreEqual(120, StaffRules.HiringFee(StaffRoles.Handler, _cfg));
            Assert.AreEqual(100, StaffRules.HiringFee(StaffRoles.Dealer, _cfg));
            Assert.AreEqual(0, StaffRules.HiringFee("nope", _cfg));
            Assert.AreEqual(10, StaffRules.WageFor(StaffRoles.Botanist, _cfg));
            Assert.AreEqual(8, StaffRules.WageFor(StaffRoles.Handler, _cfg));
            Assert.AreEqual(12, StaffRules.WageFor(StaffRoles.Dealer, _cfg));
            Assert.AreEqual(0, StaffRules.WageFor("nope", _cfg));
        }

        [Test]
        public void Hire_ValidatesRoleCitySiteAndOwnership()
        {
            GameManager gm = NewGame();
            gm.AddCleanCash(500);
            Assert.IsFalse(gm.TryHireStaff("courier", Slice.Ashford, GrowSite).success);
            Assert.IsTrue(gm.TryHireStaff("courier", Slice.Ashford, GrowSite).error.Contains("unknown staff role"));
            Assert.IsFalse(gm.TryHireStaff(StaffRoles.Botanist, "nowhere", GrowSite).success);
            Assert.IsFalse(gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, "").success, "botanist needs a site");
            Assert.IsFalse(gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, "no_site").success);
            Assert.IsFalse(gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite).success, "unowned site");
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite).error.Contains("not owned"));
            gm.TryBuyBusiness(GrowSite, 0);
            gm.TryBuyBusiness(Slice.SpurAshford, 0);
            Assert.IsFalse(gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, Slice.SpurAshford).success, "a dive bar is not a production site");
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, Slice.SpurAshford).error.Contains("not a production site"));
            Assert.IsFalse(gm.TryHireStaff(StaffRoles.Botanist, Slice.CityB, GrowSite).success, "site is not in that city");
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Handler, Slice.Ashford, Slice.SpurAshford).success, "handler accepts any owned site");
            int botanists = 0;
            for (int i = 0; i < gm.Staff.Count; i++) if (gm.Staff[i].role == StaffRoles.Botanist) botanists++;
            Assert.AreEqual(0, botanists);
        }

        [Test]
        public void Hire_ChargesCleanFee_AndFillsTheStaffRecord()
        {
            GameManager gm = Owned();
            int cleanBefore = gm.State.player.cleanCash;
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite).success);
            Assert.AreEqual(cleanBefore - 150, gm.State.player.cleanCash, "botanist fee 150 clean");
            Assert.AreEqual(1, gm.Staff.Count);
            StaffMember m = gm.Staff[0];
            Assert.AreEqual("staff_01", m.id);
            Assert.AreEqual(StaffRoles.Botanist, m.role);
            Assert.AreEqual("Botanist 1", m.displayName);
            Assert.AreEqual(Slice.Ashford, m.cityId);
            Assert.AreEqual(GrowSite, m.siteId);
            Assert.AreEqual(10, m.wagePerDay);
            Assert.IsTrue(m.skill >= _cfg.staffSkillMin && m.skill <= _cfg.staffSkillMax, "skill in 0.80..1.10: " + m.skill);
            Assert.AreEqual(7, m.hiredTick);
            Assert.AreEqual(0, m.unpaidDays);
            Assert.IsTrue(m.active);
            Assert.AreEqual(0, m.lastActionTick);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.StaffHired));

            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite).success);
            Assert.AreEqual("staff_02", gm.Staff[1].id);
            Assert.AreEqual("Botanist 2", gm.Staff[1].displayName, "same-role counter");
            cleanBefore = gm.State.player.cleanCash;
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Handler, Slice.Ashford, GrowSite).success, "handler accepts any owned site");
            Assert.AreEqual(cleanBefore - 120, gm.State.player.cleanCash, "handler fee 120 clean");
            cleanBefore = gm.State.player.cleanCash;
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Dealer, Slice.CityB, "ignored").success);
            Assert.AreEqual(cleanBefore - 100, gm.State.player.cleanCash, "dealer fee 100 clean");
            StaffMember dealer = gm.Staff[3];
            Assert.AreEqual("staff_04", dealer.id);
            Assert.AreEqual("Dealer 1", dealer.displayName);
            Assert.AreEqual("", dealer.siteId, "dealer ignores siteId");
            Assert.AreEqual(12, dealer.wagePerDay);
        }

        [Test]
        public void Hire_InsufficientCleanCash_FailsAtomically()
        {
            GameManager gm = NewGame(); // clean 50
            Assert.IsFalse(gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite).success, "unowned fails first");
            gm.TryBuyBusiness(GrowSite, 0);
            CoreResult poor = gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite);
            Assert.IsFalse(poor.success);
            Assert.IsTrue(poor.error.Contains("insufficient clean cash: need $150, have $50"), poor.error);
            Assert.AreEqual(0, gm.Staff.Count);
            Assert.AreEqual(50, gm.State.player.cleanCash);
            Assert.AreEqual(0, CountLog(gm, WorldEventTypes.StaffHired));
        }

        [Test]
        public void RollSkill_IsDeterministicAndInRange()
        {
            float a = StaffRules.RollSkill(StaffRoles.Botanist, Slice.Ashford, 7, _cfg);
            float b = StaffRules.RollSkill(StaffRoles.Botanist, Slice.Ashford, 7, _cfg);
            Assert.AreEqual(a, b, "same role/city/tick -> same skill");
            Assert.IsTrue(a >= 0.80f && a <= 1.10f, "in range: " + a);
            bool differs = false;
            for (long t = 8; t < 20; t++)
            {
                if (StaffRules.RollSkill(StaffRoles.Botanist, Slice.Ashford, t, _cfg) != a) { differs = true; break; }
            }
            Assert.IsTrue(differs, "skill varies with tick");
            BalanceConfig cfg = _cfg.Clone();
            cfg.staffSkillMin = 1.0f;
            cfg.staffSkillMax = 1.0f;
            Assert.AreEqual(1.0f, StaffRules.RollSkill(StaffRoles.Handler, Slice.Ashford, 7, cfg), 1e-5f, "tunables narrow the range");
        }

        [Test]
        public void Hire_RespectsStaffCap_AndDismissFreesASlot()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.staffCap = 2;
            GameManager gm = Owned(cfg);
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite).success);
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Handler, Slice.Ashford, GrowSite).success);
            CoreResult third = gm.TryHireStaff(StaffRoles.Dealer, Slice.CityB, "");
            Assert.IsFalse(third.success);
            Assert.IsTrue(third.error.Contains("staff cap reached (2)"), third.error);
            Assert.AreEqual(2, gm.Staff.Count);

            Assert.IsTrue(gm.TryDismissStaff("staff_01").success);
            Assert.AreEqual(1, gm.Staff.Count);
            Assert.IsFalse(gm.TryDismissStaff("staff_01").success, "unknown after dismiss");
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Dealer, Slice.CityB, "").success, "a freed slot can be hired again");
        }

        [Test]
        public void AssignStaff_ValidatesAndUpdates()
        {
            GameManager gm = Owned();
            gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite);
            gm.TryHireStaff(StaffRoles.Dealer, Slice.CityB, "");
            Assert.IsFalse(gm.TryAssignStaff("nope", Slice.Ashford, GrowSite).success);
            Assert.IsFalse(gm.TryAssignStaff("staff_01", "nowhere", GrowSite).success);
            Assert.IsFalse(gm.TryAssignStaff("staff_01", Slice.CityB, GrowSite).success, "site not in that city");
            Assert.IsFalse(gm.TryAssignStaff("staff_01", Slice.Ashford, Slice.SpurAshford).success, "botanist needs a production site");
            Assert.IsFalse(gm.TryAssignStaff("staff_01", Slice.Ashford, "").success);
            Assert.IsTrue(gm.TryAssignStaff("staff_01", Slice.Ashford, GrowSite).success);
            Assert.IsTrue(gm.TryAssignStaff("staff_02", Slice.Ashford, "").success, "dealer moves to another city, site wiped");
            Assert.AreEqual(Slice.Ashford, gm.FindStaff("staff_02").cityId);
            Assert.AreEqual("", gm.FindStaff("staff_02").siteId);
            gm.FindStaff("staff_01").active = false;
            Assert.IsFalse(gm.TryAssignStaff("staff_01", Slice.Ashford, GrowSite).success, "a quitter cannot be assigned");
        }

        // ------------------------------------------------------------------ botanist

        [Test]
        public void BotanistQuality_ClampsSkill_AndUsesTheFallback()
        {
            BalanceConfig cfg = _cfg;
            Assert.AreEqual(0.85f, StaffRules.BotanistQuality(new StaffMember { skill = 0.5f }, cfg), 1e-5f, "low skill clamps to 0.85");
            Assert.AreEqual(1.10f, StaffRules.BotanistQuality(new StaffMember { skill = 1.5f }, cfg), 1e-5f, "high skill clamps to 1.10");
            Assert.AreEqual(0.97f, StaffRules.BotanistQuality(new StaffMember { skill = 0.97f }, cfg), 1e-5f);
            Assert.AreEqual(0.95f, StaffRules.BotanistQuality(new StaffMember { skill = 0f }, cfg), 1e-5f, "unset skill -> staffBotanistStageQuality");
            Assert.AreEqual(0.95f, StaffRules.BotanistQuality(new StaffMember { skill = float.NaN }, cfg), 1e-5f);
            cfg.staffStageQualityMin = 0.9f;
            cfg.staffStageQualityMax = 1.0f;
            Assert.AreEqual(0.9f, StaffRules.BotanistQuality(new StaffMember { skill = 0.5f }, cfg), 1e-5f);
            Assert.AreEqual(1.0f, StaffRules.BotanistQuality(new StaffMember { skill = 1.1f }, cfg), 1e-5f);
        }

        [Test]
        public void Botanist_StartsSlot_StagesWithRealRules_HarvestsEndToEnd()
        {
            GameManager gm = Owned();
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite).success);
            StaffMember staff = gm.Staff[0];
            float quality = StaffRules.BotanistQuality(staff, _cfg); // in 0.85..1.10

            int ticks = 0;
            while (StashRules.UnitsOf(gm.State.player.bottles, "herb") == 0 && ticks < 80)
            {
                gm.AdvanceTicks(1);
                ticks++;
                BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
                if (grow.productionSlots.Count > 0)
                {
                    ProductionSlot slot = grow.productionSlots[0];
                    if (!slot.ready && slot.moisture <= 35) gm.TryTendSlot(GrowSite, 0, TendKinds.Water);
                }
            }
            Assert.AreEqual(34, ticks, "1 tick start + 4 stages x 8 ticks + 1 tick harvest");
            Assert.AreEqual(4, StashRules.UnitsOf(gm.State.player.bottles, "herb"), "harvested 4 herb units");
            float purity = (float)Math.Min(_cfg.productionPurityMax, Math.Pow(quality, 4));
            float expectedQuality = Math.Min(1.2f, purity);
            int expectedPercent = (int)Math.Round(expectedQuality * 100.0, MidpointRounding.AwayFromZero);
            Assert.AreEqual(expectedPercent, gm.State.player.bottles[0].qualityPercent, "harvest quality = clamp(skill)^4 capped at product max 1.2");
            BusinessState growAfter = gm.State.FindBusiness(GrowSite, out CityState ashAfter);
            Assert.AreEqual(1, growAfter.waste, "harvest adds 1 bag of waste through the real path");
            Assert.AreEqual(98, growAfter.care, "care recomputed 100 - 2*1");
            Assert.IsTrue(growAfter.productionSlots[0].waste >= 1, "slot waste incremented");
            Assert.AreEqual(0, growAfter.productionSlots[0].stage, "slot restarted its next cycle");
            Assert.IsFalse(growAfter.productionSlots[0].ready);
            Assert.IsTrue(growAfter.productionSlots[0].purity < 1.0001f, "cycle reset purity 1.0");
            Assert.AreEqual(4, CountLog(gm, WorldEventTypes.SlotStage), "one slot_stage per botanist manual stage");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.SlotDone), "slot_done on the harvest");
            Assert.AreEqual(gm.State.tickIndex, staff.lastActionTick);
            Assert.AreEqual(390, gm.State.player.cleanCash, "400 after the fee - 10 wage at the day-24 rollover");
        }

        [Test]
        public void Botanist_DoesNothingOnAnUnknownOrUnownedSite()
        {
            GameManager gm = Owned();
            gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite);
            StaffMember staff = gm.Staff[0];
            // Simulate the site being lost: no ownership -> the botanist does nothing.
            gm.State.FindBusiness(GrowSite, out CityState ash).owner = OwnerIds.Neutral;
            gm.AdvanceTicks(3);
            Assert.AreEqual(0, gm.State.FindBusiness(GrowSite, out CityState ash2).productionSlots.Count);
            Assert.AreEqual(0, staff.lastActionTick);
        }

        // ------------------------------------------------------------------ handler

        [Test]
        public void Handler_StartsSlot_CollectsTrash_AndDepositsToStash()
        {
            GameManager gm = Owned();
            string stashId;
            Assert.IsTrue(gm.TryCreateStash(Slice.Ashford, StashKinds.Room, out stashId).success);
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Handler, Slice.Ashford, GrowSite).success);
            StaffMember handler = gm.Staff[0];

            gm.AdvanceTicks(1); // tick 8: (a) no slot on the line site -> starts a bud slot
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            Assert.AreEqual(1, grow.productionSlots.Count, "handler started the site's slot");
            Assert.AreEqual("herb", grow.productionSlots[0].productId);
            Assert.AreEqual(8, handler.lastActionTick);

            // (b) trash: waste > 0 -> collected for cash, care reset.
            grow.waste = 5;
            grow.care = 90;
            gm.AdvanceTicks(1); // tick 9
            Assert.AreEqual(0, grow.waste, "handler collected the trash");
            Assert.AreEqual(100, grow.care);
            Assert.AreEqual(5 * _cfg.trashCashPerBag, gm.State.player.dirtyCash, "trash cash paid");
            Assert.AreEqual(9, handler.lastActionTick);

            // (c) deposit: crate herb -> the city room stash, staffHandlerMovesPerTick per tick.
            BottleStocks.Add(ash.crate, "herb", 100, 3);
            BottleStocks.Add(ash.crate, "chips", 100, 2);
            gm.AdvanceTicks(1); // tick 10
            Assert.AreEqual(2, StashRules.UnitsOf(ash.crate, "herb"));
            Assert.AreEqual(1, gm.FindStash(stashId).count);
            Assert.AreEqual("herb", gm.FindStash(stashId).productId);
            gm.AdvanceTicks(2); // tick 11, 12: deposit the rest of the herb
            Assert.AreEqual(0, StashRules.UnitsOf(ash.crate, "herb"));
            Assert.AreEqual(3, gm.FindStash(stashId).count);
            Assert.AreEqual(2, StashRules.UnitsOf(ash.crate, "chips"), "the herb-only stash leaves chips alone");
            int lastAction = (int)handler.lastActionTick;
            gm.AdvanceTicks(2); // no work: chips do not fit the herb stash
            Assert.AreEqual(lastAction, handler.lastActionTick, "no action when there is nothing to do");
            Assert.AreEqual(2, StashRules.UnitsOf(ash.crate, "chips"));
        }

        [Test]
        public void Handler_UsesHandlerMovesPerTickTunable()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.staffHandlerMovesPerTick = 2;
            GameManager gm = Owned(cfg);
            string stashId;
            gm.TryCreateStash(Slice.Ashford, StashKinds.Locker, out stashId);
            gm.TryHireStaff(StaffRoles.Handler, Slice.Ashford, GrowSite);
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            grow.productionSlots.Add(new ProductionSlot { productId = "herb", lineId = "bud", stage = 0, progressTicks = 0, moisture = 50, temperature = 50, purity = 1f });
            BottleStocks.Add(ash.crate, "herb", 100, 5);
            gm.AdvanceTicks(1);
            Assert.AreEqual(2, gm.FindStash(stashId).count, "moves 2 units per tick");
            Assert.AreEqual(3, StashRules.UnitsOf(ash.crate, "herb"));
        }

        [Test]
        public void Handler_IgnoresTrunkStashes_AndNeedsAFreeSlot()
        {
            GameManager gm = Owned();
            string trunkId;
            gm.TryCreateStash(Slice.Ashford, StashKinds.Trunk, out trunkId);
            gm.TryHireStaff(StaffRoles.Handler, Slice.Ashford, GrowSite);
            BusinessState grow = gm.State.FindBusiness(GrowSite, out CityState ash);
            grow.productionSlots.Add(new ProductionSlot { productId = "herb", lineId = "bud", stage = 0, progressTicks = 0, moisture = 50, temperature = 50, purity = 1f });
            BottleStocks.Add(ash.crate, "herb", 100, 4);
            gm.AdvanceTicks(1);
            Assert.AreEqual(0, gm.FindStash(trunkId).count, "handler never uses a trunk stash");
            Assert.AreEqual(4, StashRules.UnitsOf(ash.crate, "herb"), "stock stays in the crate");

            string roomId;
            gm.TryCreateStash(Slice.Ashford, StashKinds.Room, out roomId);
            gm.FindStash(roomId).count = 12; // full
            gm.FindStash(roomId).productId = "herb";
            gm.AdvanceTicks(1);
            Assert.AreEqual(4, StashRules.UnitsOf(ash.crate, "herb"), "full stash is skipped");
            gm.FindStash(roomId).count = 11; // one free unit
            gm.AdvanceTicks(1);
            Assert.AreEqual(3, StashRules.UnitsOf(ash.crate, "herb"), "deposits once a slot frees up");
            Assert.AreEqual(12, gm.FindStash(roomId).count);
        }

        // ------------------------------------------------------------------ dealer

        [Test]
        public void Dealer_SellsBestCrateProduct_WithPriceAndPreferenceTip()
        {
            GameManager gm = Owned();
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Dealer, Slice.CityB, "").success);
            CityState city = gm.State.FindCity(Slice.CityB);
            BottleStocks.Add(city.crate, "chips", 100, 8);
            BottleStocks.Add(city.crate, "herb", 100, 6);

            gm.AdvanceTicks(17); // tick 24 rollover (payroll then dealer sale)
            Assert.AreEqual(438, gm.State.player.cleanCash, "550 - 100 fee = 450; - 12 wage at rollover = 438");
            Assert.AreEqual(4, StashRules.UnitsOf(city.crate, "chips"), "dealer sold staffDealerUnitsPerDay 4 chips");
            Assert.AreEqual(6, StashRules.UnitsOf(city.crate, "herb"), "herb (lower price) untouched");
            int unit = StaffRules.DealerUnitPrice(gm, city, _catalog.FindProduct("chips"));
            int plain = DealRules.UnitPrice(gm.State, _cfg, _catalog, city, _catalog.FindProduct("chips"));
            Assert.IsTrue(unit > plain, "preferred product tip (+10% chips in city_b) applies: " + unit + " > " + plain);
            Assert.AreEqual(4 * unit, gm.State.player.dirtyCash, "dealer paid 4 x unit price dirty");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.DealerSold));
            Assert.AreEqual("Dealer sold 4 House Chips — $" + (4 * unit) + " dirty.", FindLogSummary(gm, WorldEventTypes.DealerSold));
            Assert.AreEqual(_cfg.staffDealerHeatPerDay, city.heat, "dealer sale adds staffDealerHeatPerDay heat");
            Assert.AreEqual(24, gm.Staff[0].lastActionTick);
        }

        [Test]
        public void Dealer_SellsCrateProductWithoutAnOwnedFront_AndSellsWhatIsThere()
        {
            GameManager gm = NewGame();
            gm.AddCleanCash(500);
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Dealer, Slice.Ashford, "").success);
            CityState ash = gm.State.FindCity(Slice.Ashford);
            BottleStocks.Add(ash.crate, "herb", 100, 2); // only 2 units, no owned front
            gm.AdvanceTicks(17); // tick 24
            int unit = StaffRules.DealerUnitPrice(gm, ash, _catalog.FindProduct("herb"));
            Assert.AreEqual(0, StashRules.UnitsOf(ash.crate, "herb"), "sold both available units");
            Assert.AreEqual(2 * unit, gm.State.player.dirtyCash, "2 x unit price");
            Assert.AreEqual("Dealer sold 2 Heartland Green — $" + (2 * unit) + " dirty.", FindLogSummary(gm, WorldEventTypes.DealerSold));
        }

        [Test]
        public void Dealer_EmptyCrate_DoesNothing()
        {
            GameManager gm = Owned();
            gm.TryHireStaff(StaffRoles.Dealer, Slice.CityB, "");
            gm.AdvanceTicks(17); // rollover
            Assert.AreEqual(0, CountLog(gm, WorldEventTypes.DealerSold));
            Assert.AreEqual(0, gm.State.player.dirtyCash);
            Assert.AreEqual(0, gm.Staff[0].lastActionTick);
        }

        [Test]
        public void Dealer_Robbed_LosesDirtyCash_AndLogs()
        {
            BalanceConfig cfg = _cfg.Clone();
            DealerChancesOff(cfg);
            cfg.staffDealerRobbedChancePerMille = 1000; // always robbed
            cfg.staffDealerRobDirtyFraction = 1f;
            cfg.staffDealerRobDirtyCap = 500;
            cfg.staffDealerHeatPerDay = 0;
            GameManager gm = Owned(cfg);
            gm.TryHireStaff(StaffRoles.Dealer, Slice.CityB, "");
            CityState city = gm.State.FindCity(Slice.CityB);
            BottleStocks.Add(city.crate, "chips", 100, 8);
            gm.AdvanceTicks(17); // tick 24
            int unit = StaffRules.DealerUnitPrice(gm, city, _catalog.FindProduct("chips"));
            int total = 4 * unit;
            Assert.AreEqual(0, gm.State.player.dirtyCash, "sale paid then robbery took it all (fraction 1.0, cap 500)");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.DealerSold));
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.DealerRobbed));
            Assert.AreEqual("Dealer robbed: Dealer 1 lost $" + total + " dirty on the route.", FindLogSummary(gm, WorldEventTypes.DealerRobbed));
            Assert.AreEqual(0, CountLog(gm, WorldEventTypes.DealerArrested));
        }

        [Test]
        public void Dealer_RobDirtyCap_LimitsTheLoss()
        {
            BalanceConfig cfg = _cfg.Clone();
            DealerChancesOff(cfg);
            cfg.staffDealerRobbedChancePerMille = 1000;
            cfg.staffDealerRobDirtyFraction = 1f;
            cfg.staffDealerRobDirtyCap = 10;
            cfg.staffDealerHeatPerDay = 0;
            GameManager gm = Owned(cfg);
            gm.TryHireStaff(StaffRoles.Dealer, Slice.CityB, "");
            CityState city = gm.State.FindCity(Slice.CityB);
            BottleStocks.Add(city.crate, "chips", 100, 8);
            gm.AdvanceTicks(17);
            int unit = StaffRules.DealerUnitPrice(gm, city, _catalog.FindProduct("chips"));
            Assert.AreEqual(4 * unit - 10, gm.State.player.dirtyCash, "robbery capped at staffDealerRobDirtyCap 10");
            Assert.IsTrue(FindLogSummary(gm, WorldEventTypes.DealerRobbed).Contains("lost $10 dirty"));
        }

        [Test]
        public void Dealer_Arrested_GoesInactiveForDays_AddsHeat_ThenWorksAgain()
        {
            BalanceConfig cfg = _cfg.Clone();
            DealerChancesOff(cfg);
            cfg.staffDealerArrestedChancePerMille = 1000; // always arrested
            cfg.staffDealerHeatPerDay = 0;
            cfg.staffDealerArrestHeat = 5;
            cfg.staffDealerArrestDays = 2;
            GameManager gm = Owned(cfg);
            gm.TryHireStaff(StaffRoles.Dealer, Slice.CityB, "");
            CityState city = gm.State.FindCity(Slice.CityB);
            BottleStocks.Add(city.crate, "chips", 100, 12);
            gm.AdvanceTicks(17); // tick 24
            StaffMember dealer = gm.Staff[0];
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.DealerSold));
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.DealerArrested));
            Assert.AreEqual(24 + 2 * 24, dealer.inactiveUntilTick, "inactive 2 days");
            Assert.AreEqual(5, city.heat, "arrest adds 5 Heat");
            Assert.IsTrue(dealer.active, "arrested is not quit: still on the payroll");

            gm.AdvanceTicks(24); // tick 48: still arrested -> no sale
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.DealerSold), "no dealer sale while arrested");
            Assert.AreEqual(8, StashRules.UnitsOf(city.crate, "chips"));

            gm.AdvanceTicks(24); // tick 72: inactiveUntilTick reached -> sells again (and is arrested again)
            Assert.AreEqual(2, CountLog(gm, WorldEventTypes.DealerSold), "sells again after the arrest window");
            Assert.AreEqual(2, CountLog(gm, WorldEventTypes.DealerArrested));
            Assert.AreEqual(72 + 48, dealer.inactiveUntilTick);
        }

        [Test]
        public void Dealer_RollsAreDeterministic_TwoIdenticalWorldsMatch()
        {
            GameManager a = Owned();
            GameManager b = Owned();
            a.TryHireStaff(StaffRoles.Dealer, Slice.CityB, "");
            b.TryHireStaff(StaffRoles.Dealer, Slice.CityB, "");
            BottleStocks.Add(a.State.FindCity(Slice.CityB).crate, "chips", 100, 16);
            BottleStocks.Add(b.State.FindCity(Slice.CityB).crate, "chips", 100, 16);
            a.AdvanceTicks(17);
            b.AdvanceTicks(17);
            Assert.AreEqual(StateSnapshot.Dump(a.State), StateSnapshot.Dump(b.State), "same world + same staff -> identical rollover (default robbery/arrest chances)");
        }

        // ------------------------------------------------------------------ payroll

        [Test]
        public void Payroll_Paid_FromCleanCash_ResetsUnpaidDays()
        {
            GameManager gm = Owned();
            gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite); // wage 10
            gm.TryHireStaff(StaffRoles.Handler, Slice.Ashford, GrowSite); // wage 8
            gm.Staff[0].unpaidDays = 2;
            int cleanBefore = gm.State.player.cleanCash;
            gm.AdvanceTicks(17); // tick 24 rollover
            Assert.AreEqual(cleanBefore - 18, gm.State.player.cleanCash, "18 wages paid from clean cash");
            Assert.AreEqual(0, gm.Staff[0].unpaidDays, "paid day resets unpaidDays");
            Assert.AreEqual(0, gm.Staff[1].unpaidDays);
            Assert.AreEqual(0, CountLog(gm, WorldEventTypes.StaffUnpaid));
            Assert.AreEqual(0, CountLog(gm, WorldEventTypes.StaffQuit));
        }

        [Test]
        public void Payroll_Short_IncrementsUnpaid_AndQuitsAfterThreshold()
        {
            GameManager gm = Owned();
            gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite); // wage 10
            gm.State.player.cleanCash = 0;
            gm.AdvanceTicks(17); // tick 24
            Assert.AreEqual(1, gm.Staff[0].unpaidDays);
            Assert.IsTrue(gm.Staff[0].active);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.StaffUnpaid));
            Assert.AreEqual(0, gm.State.player.cleanCash, "no partial payment when short");
            gm.AdvanceTicks(24); // tick 48
            Assert.AreEqual(2, gm.Staff[0].unpaidDays);
            Assert.AreEqual(2, CountLog(gm, WorldEventTypes.StaffUnpaid));
            gm.AdvanceTicks(24); // tick 72: third unpaid day -> quits
            Assert.AreEqual(3, gm.Staff[0].unpaidDays);
            Assert.IsFalse(gm.Staff[0].active, "quits after staffQuitAfterUnpaidDays 3");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.StaffQuit));
            Assert.AreEqual("Botanist 1 quit — unpaid for 3 days.", FindLogSummary(gm, WorldEventTypes.StaffQuit));
            gm.AdvanceTicks(24); // tick 96: no active staff -> no further unpaid events
            Assert.AreEqual(3, CountLog(gm, WorldEventTypes.StaffUnpaid), "unpaid events at 24, 48 and 72 only");
            Assert.AreEqual(1, gm.Staff.Count, "quitters stay in the roster with active = false");
        }

        [Test]
        public void Payroll_IsAllOrNothing_WhenCashCoversOnlySomeWages()
        {
            GameManager gm = Owned();
            gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite); // 10
            gm.TryHireStaff(StaffRoles.Handler, Slice.Ashford, GrowSite); // 8 -> total 18
            gm.State.player.cleanCash = 12; // enough for one wage, not both
            gm.AdvanceTicks(17); // tick 24
            Assert.AreEqual(12, gm.State.player.cleanCash, "nothing paid when the total cannot be covered");
            Assert.AreEqual(1, gm.Staff[0].unpaidDays);
            Assert.AreEqual(1, gm.Staff[1].unpaidDays);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.StaffUnpaid));
            Assert.IsTrue(FindLogSummary(gm, WorldEventTypes.StaffUnpaid).Contains("$18 due, $12 clean"));
        }

        [Test]
        public void Payroll_WageFallsBackToRoleWage_WhenWagePerDayIsZero()
        {
            GameManager gm = Owned();
            gm.TryHireStaff(StaffRoles.Dealer, Slice.CityB, "");
            gm.Staff[0].wagePerDay = 0;
            int cleanBefore = gm.State.player.cleanCash;
            gm.AdvanceTicks(17); // tick 24
            Assert.AreEqual(cleanBefore - 12, gm.State.player.cleanCash, "dealer role wage 12 charged");
        }

        // ------------------------------------------------------------------ locked ticks / save

        [Test]
        public void LockedTicks_SkipStaffActions_ButPayrollStillRuns()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.clockLockHour = 4;
            cfg.wakeHour = 7;
            GameManager gm = Owned(cfg);
            gm.AdvanceTicks(20); // tick 27 = 03:00
            Assert.AreEqual(27, gm.State.tickIndex);
            Assert.IsTrue(gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite).success);
            StaffMember staff = gm.Staff[0];
            gm.AdvanceTicks(1); // tick 28 = 04:00 locked -> botanist skipped
            Assert.AreEqual(28, gm.State.tickIndex);
            Assert.AreEqual(0, gm.State.FindBusiness(GrowSite, out CityState ash1).productionSlots.Count, "no staff action while locked");
            Assert.AreEqual(0, staff.lastActionTick);
            gm.AdvanceTicks(3); // 29, 30 locked; 31 = 07:00 unlocked -> botanist starts the slot
            Assert.AreEqual(31, gm.State.tickIndex);
            Assert.AreEqual(1, gm.State.FindBusiness(GrowSite, out CityState ash2).productionSlots.Count);
            Assert.AreEqual(31, staff.lastActionTick);
        }

        [Test]
        public void SaveRoundTrip_PreservesStaff()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.TryBuyBusiness(GrowSite, 0);
            gm.AddCleanCash(500);
            gm.TryHireStaff(StaffRoles.Botanist, Slice.Ashford, GrowSite);
            gm.TryHireStaff(StaffRoles.Dealer, Slice.CityB, "");
            gm.Staff[0].unpaidDays = 1;
            gm.Staff[1].inactiveUntilTick = 55;
            gm.AdvanceTicks(3);

            Assert.IsTrue(saves.Save(gm.State), "save");
            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(11, result.fromSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "v8 state with staff round-trips deep-equal");
            Assert.AreEqual(2, result.state.player.staff.Count);
            Assert.AreEqual("staff_01", result.state.player.staff[0].id);
            Assert.AreEqual(55, result.state.player.staff[1].inactiveUntilTick);
        }

        [Test]
        public void MigrationV7ToV8_AddsEmptyStaffList()
        {
            WorldState v7 = GameManager.CreateNewState(_cfg, _catalog);
            v7.schemaVersion = 7;
            v7.player.staff = null;
            WorldState migrated = SaveMigration.Migrate(v7);
            Assert.AreEqual(SaveMigration.CurrentVersion, migrated.schemaVersion);
            Assert.IsNotNull(migrated.player.staff);
            Assert.AreEqual(0, migrated.player.staff.Count);
        }

        [Test]
        public void Normalise_RepairsStaffFields()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.staff.Add(null);
            state.player.staff.Add(new StaffMember { id = "", role = "handler" });
            state.player.staff.Add(new StaffMember { id = "staff_01", role = "botanist", displayName = null, cityId = null, siteId = null, wagePerDay = -5, skill = float.NaN, hiredTick = -3, unpaidDays = -2, lastActionTick = -1, inactiveUntilTick = -4 });
            state.player.staff.Add(new StaffMember { id = "staff_02", role = "dealer", skill = 5f, wagePerDay = 12 });
            state.player.staff.Add(new StaffMember { id = "staff_03", role = "handler", skill = 0.01f });
            SaveMigration.Normalise(state);
            Assert.AreEqual(3, state.player.staff.Count);
            StaffMember a = state.player.staff[0];
            Assert.AreEqual("staff_01", a.id);
            Assert.AreEqual("", a.displayName);
            Assert.AreEqual("", a.cityId);
            Assert.AreEqual("", a.siteId);
            Assert.AreEqual(0, a.wagePerDay);
            Assert.AreEqual(1f, a.skill, 1e-5f, "NaN skill repaired to 1");
            Assert.AreEqual(0, a.hiredTick);
            Assert.AreEqual(0, a.unpaidDays);
            Assert.AreEqual(0, a.lastActionTick);
            Assert.AreEqual(0, a.inactiveUntilTick);
            Assert.AreEqual(2f, state.player.staff[1].skill, 1e-5f, "skill clamped to 2");
            Assert.AreEqual(0.1f, state.player.staff[2].skill, 1e-5f, "skill floored at 0.1");
        }
    }
}
