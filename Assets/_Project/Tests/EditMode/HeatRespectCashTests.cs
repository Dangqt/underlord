using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    [TestFixture]
    public class HeatRespectCashTests
    {
        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _catalog = Slice.BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        [Test]
        public void Respect_ClampsTo0And100()
        {
            GameManager gm = Slice.NewGame();
            Assert.AreEqual(10, gm.State.player.respect);

            Assert.AreEqual(15, gm.AddRespect(5));
            Assert.AreEqual(100, gm.AddRespect(500));
            Assert.AreEqual(100, gm.State.player.respect);
            Assert.AreEqual(0, gm.AddRespect(-500));
            Assert.AreEqual(0, gm.State.player.respect);
            Assert.AreEqual(3, gm.AddRespect(3));
            Assert.AreEqual(-1, gm.AddHeat("no_such_city", 10));
        }

        [Test]
        public void Heat_ClampsTo0And100_PerCity()
        {
            GameManager gm = Slice.NewGame();
            Assert.AreEqual(15, gm.AddHeat(Slice.Ashford, 15));
            Assert.AreEqual(100, gm.AddHeat(Slice.Ashford, 1000));
            Assert.AreEqual(0, gm.AddHeat(Slice.Ashford, -1000));
            Assert.AreEqual(0, gm.GetCity(Slice.CityB).heat);
            Assert.AreEqual(-1, gm.AddHeat("no_such_city", 1));
        }

        [Test]
        public void CleanCash_NeverBelowZero_NoUpperCap()
        {
            GameManager gm = Slice.NewGame();
            Assert.AreEqual(50, gm.State.player.cleanCash);
            Assert.AreEqual(0, gm.AddCleanCash(-500));
            Assert.AreEqual(25, gm.AddCleanCash(25));
            Assert.AreEqual(1000025, gm.AddCleanCash(1000000));
        }

        [Test]
        public void DirtyCash_CappedAt500_WithoutLaunderingFront()
        {
            GameManager gm = Slice.NewGame();
            Assert.AreEqual(500, gm.DirtyCashCap());
            Assert.AreEqual(500, gm.AddDirtyCash(600));
            Assert.AreEqual(400, gm.AddDirtyCash(-100));
            Assert.AreEqual(0, gm.AddDirtyCash(-1000));
            Assert.AreEqual(500, gm.AddDirtyCash(5000));
        }

        [Test]
        public void DirtyCash_CapLifted_WhenSpurOwned()
        {
            GameManager gm = Slice.NewGame();
            CoreResult bought = gm.TryBuyBusiness(Slice.SpurAshford, 0);
            Assert.IsTrue(bought.success, bought.error);
            Assert.AreEqual(-1, gm.DirtyCashCap());
            Assert.AreEqual(900, gm.AddDirtyCash(900)); // above the old $500 cap
            Assert.AreEqual(1900, gm.AddDirtyCash(1000));
        }

        [Test]
        public void Launder_AtDayRollover_Converts250PerDay_WhenSpurOwned()
        {
            GameManager gm = Slice.NewGame();
            gm.TryBuyBusiness(Slice.SpurAshford, 0);
            gm.AddDirtyCash(500);
            int cleanBefore = gm.State.player.cleanCash;
            gm.State.tickIndex = 23; // 23:00 -> next tick is midnight rollover

            gm.AdvanceTick(); // -> tick 24 (Day 2 00:00)

            Assert.AreEqual(24L, gm.State.tickIndex);
            Assert.AreEqual(250, gm.State.player.dirtyCash);
            Assert.AreEqual(cleanBefore + 250, gm.State.player.cleanCash);
            Assert.IsTrue(gm.State.log.Exists(e => e.type == WorldEventTypes.Laundered));
        }

        [Test]
        public void Launder_AtDayRollover_DoesNothing_WithoutSpur()
        {
            GameManager gm = Slice.NewGame();
            gm.AddDirtyCash(400);
            int cleanBefore = gm.State.player.cleanCash;
            gm.State.tickIndex = 23;

            gm.AdvanceTick(); // -> tick 24

            Assert.AreEqual(400, gm.State.player.dirtyCash);
            Assert.AreEqual(cleanBefore, gm.State.player.cleanCash);
            Assert.IsFalse(gm.State.log.Exists(e => e.type == WorldEventTypes.Laundered));
        }

        [Test]
        public void Launder_CapsAtAvailableDirtyCash_AndDailyCapacity()
        {
            GameManager gm = Slice.NewGame();
            gm.TryBuyBusiness(Slice.SpurAshford, 0);
            gm.AddDirtyCash(100); // less than the $250/day capacity
            Assert.AreEqual(100, gm.Launder(250));
            Assert.AreEqual(0, gm.State.player.dirtyCash);
            Assert.AreEqual(150, gm.State.player.cleanCash);

            // Wave F: per-day usage counter — the day's $250 capacity is global across the
            // manual Launder calls, so the second call only gets the $150 left for today.
            gm.AddDirtyCash(400);
            Assert.AreEqual(150, gm.Launder(1000)); // limited by the remaining daily capacity
            Assert.AreEqual(250, gm.State.player.dirtyCash);
            Assert.AreEqual(300, gm.State.player.cleanCash);
            Assert.AreEqual(0, gm.Launder(1000), "daily capacity already used up today");
            Assert.AreEqual(250, gm.State.player.dirtyCash);
        }

        [Test]
        public void Launder_WithSpur_ReturnsDirtyToCleanAtCapacity()
        {
            WorldCatalog catalog = new WorldCatalog();
            BusinessData spur = new BusinessData { id = "rusty_spur", kind = Slice.KindDiveBar, launderPerDay = 250 };
            catalog.businesses.Add(spur);
            catalog.sites.Add(new BusinessSiteData { siteId = Slice.SpurAshford, cityId = Slice.Ashford, kind = Slice.KindDiveBar, incomePerTick = 0, integrityMax = 100 });
            WorldState state = new WorldState();
            state.player.homeCityId = Slice.Ashford;
            state.player.dirtyCash = 500;
            state.player.cleanCash = 50;
            CityState city = new CityState { cityId = Slice.Ashford };
            city.businesses.Add(new BusinessState { siteId = Slice.SpurAshford, kind = Slice.KindDiveBar, owner = OwnerIds.Player, integrity = 100 });
            state.cities.Add(city);

            Assert.AreEqual(250, LaunderRules.DailyCapacity(state, catalog));
            Assert.IsTrue(LaunderRules.HasLaunderingFront(state, catalog));
            Assert.AreEqual(50, LaunderRules.Apply(state, catalog, 50)); // smaller request is honoured
            Assert.AreEqual(450, state.player.dirtyCash);
            Assert.AreEqual(100, state.player.cleanCash);
            Assert.AreEqual(250, LaunderRules.DailyCapacity(state, catalog));
            Assert.AreEqual(200, LaunderRules.RemainingCapacity(state, catalog, null, 0L), "50 of 250 used today");
            Assert.AreEqual(200, LaunderRules.Apply(state, catalog, int.MaxValue)); // capped by the remaining daily capacity
            Assert.AreEqual(250, state.player.dirtyCash);
            Assert.AreEqual(300, state.player.cleanCash);
            Assert.AreEqual(0, LaunderRules.Apply(state, catalog, int.MaxValue), "per-day usage: nothing left today");
            Assert.AreEqual(0, LaunderRules.RemainingCapacity(state, catalog, null, 12L), "same day (tick 12)");
            Assert.AreEqual(250, LaunderRules.Apply(state, catalog, int.MaxValue, new BalanceConfig(), 24L), "next day (tick 24): a fresh daily capacity");
            Assert.AreEqual(0, state.player.dirtyCash);
            Assert.AreEqual(550, state.player.cleanCash);
        }

        [Test]
        public void Heat_DecaysBy3PerDay_AtRollover()
        {
            // L8: a 0-1 star city is in the beat_cops tier, whose Heat decay is +1/day -> 4/day at low Heat.
            GameManager gm = Slice.NewGame();
            gm.AddHeat(Slice.Ashford, 10);
            gm.State.tickIndex = 23;

            gm.AdvanceTick(); // -> tick 24 (Day 2 00:00, rollover): 10 - 3 - 1 (beat_cops)
            Assert.AreEqual(6, gm.GetCity(Slice.Ashford).heat);

            gm.AdvanceTick(); // -> tick 25, not a rollover
            Assert.AreEqual(6, gm.GetCity(Slice.Ashford).heat);

            gm.State.tickIndex = 47;
            gm.AdvanceTick(); // -> tick 48: 6 - 3 - 1
            Assert.AreEqual(2, gm.GetCity(Slice.Ashford).heat);

            gm.AddHeat(Slice.Ashford, -4); // heat 0
            gm.State.tickIndex = 71;
            gm.AdvanceTick(); // -> tick 72; never below 0
            Assert.AreEqual(0, gm.GetCity(Slice.Ashford).heat);
        }

        [Test]
        public void Intimidate_Adds15Heat_ToCurrentCity()
        {
            GameManager gm = Slice.NewGame();
            Assert.AreEqual(15, gm.Intimidate());
            Assert.AreEqual(15, gm.GetCity(Slice.Ashford).heat);
            Assert.AreEqual(0, gm.GetCity(Slice.CityB).heat);

            Assert.AreEqual(15, gm.Intimidate(Slice.Ashford)); // 15 + 15 = 30
            Assert.AreEqual(30, gm.GetCity(Slice.Ashford).heat);
            Assert.AreEqual(15, gm.Intimidate(Slice.CityB));
            Assert.AreEqual(15, gm.GetCity(Slice.CityB).heat);
        }

        [Test]
        public void Intimidate_ClampsAt100_AndSupportsRandomizedRange()
        {
            GameManager gm = Slice.NewGame();
            gm.AddHeat(Slice.Ashford, 95);
            Assert.AreEqual(5, gm.Intimidate()); // 95 + 15 = 110 -> 100
            Assert.AreEqual(100, gm.GetCity(Slice.Ashford).heat);

            BalanceConfig cfg = Slice.NewConfig();
            cfg.randomizeIntimidateHeat = true;
            GameManager randomized = Slice.NewGame(cfg);
            int expected = DeterministicRng.Create(Slice.Ashford, randomized.State.tickIndex, RngSalts.IntimidateHeat).NextRange(15, 20);
            int added = randomized.Intimidate();
            Assert.AreEqual(expected, added);
            Assert.IsTrue(added >= 15 && added <= 20, "heat added " + added);
            // Same (city, tick, salt) -> same roll again at the same tick.
            int addedAgain = randomized.Intimidate();
            Assert.AreEqual(expected, addedAgain);
        }

        [Test]
        public void CopThresholds_Heat40SpawnsTwoNightCops()
        {
            CityState city = new CityState { cityId = Slice.Ashford, heat = 39 };
            Assert.AreEqual(0, LawSim.NightCopCount(city, _cfg));
            city.heat = 40;
            Assert.AreEqual(2, LawSim.NightCopCount(city, _cfg));
            city.heat = 79;
            Assert.AreEqual(2, LawSim.NightCopCount(city, _cfg));
            Assert.IsFalse(LawSim.IsCopStopDue(city, 20, _cfg));
        }

        [Test]
        public void CopStop_AtHeat80AtNight_Fines25PercentDirty_AndRelieves20Heat()
        {
            Assert.AreEqual(25, LawSim.FineFor(101, _cfg));
            Assert.AreEqual(25, LawSim.FineFor(100, _cfg));
            Assert.AreEqual(24, LawSim.FineFor(99, _cfg));
            Assert.AreEqual(0, LawSim.FineFor(0, _cfg));

            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.FindCity(Slice.Ashford).heat = 80;
            state.player.dirtyCash = 101;
            state.tickIndex = 19;

            WorldSimulator.Tick(state, _cfg, 20, _catalog); // Day 1 20:00, night

            Assert.AreEqual(76, state.player.dirtyCash);
            Assert.AreEqual(60, state.FindCity(Slice.Ashford).heat);
            Assert.IsTrue(state.log.Exists(e => e.type == WorldEventTypes.CopStop && e.cityId == Slice.Ashford));

            // City B is below the threshold and untouched.
            Assert.AreEqual(0, state.FindCity(Slice.CityB).heat);
        }

        [Test]
        public void CopStop_DoesNotTrigger_DuringDay_OrBelow80()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.FindCity(Slice.Ashford).heat = 80;
            state.player.dirtyCash = 100;
            state.tickIndex = 11;
            WorldSimulator.Tick(state, _cfg, 12, _catalog); // Day 1 12:00, day
            Assert.AreEqual(100, state.player.dirtyCash);
            Assert.AreEqual(80, state.FindCity(Slice.Ashford).heat);
            Assert.IsFalse(state.log.Exists(e => e.type == WorldEventTypes.CopStop));

            state.FindCity(Slice.Ashford).heat = 79;
            state.tickIndex = 19;
            WorldSimulator.Tick(state, _cfg, 20, _catalog); // night, heat 79
            Assert.AreEqual(100, state.player.dirtyCash);
            Assert.AreEqual(79, state.FindCity(Slice.Ashford).heat);
            Assert.IsFalse(state.log.Exists(e => e.type == WorldEventTypes.CopStop));
        }

        [Test]
        public void CopStop_AtHeat100_WithZeroDirty_StillRelievesHeat()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.FindCity(Slice.Ashford).heat = 100;
            state.player.dirtyCash = 0;
            state.tickIndex = 19;
            WorldSimulator.Tick(state, _cfg, 20, _catalog);
            Assert.AreEqual(0, state.player.dirtyCash);
            Assert.AreEqual(80, state.FindCity(Slice.Ashford).heat);
            Assert.IsTrue(state.log.Exists(e => e.type == WorldEventTypes.CopStop));
        }
    }
}
