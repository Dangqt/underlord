#if UNITY_EDITOR
// UNITY_EDITOR guard (same as MapScreenFormatTests / RecipeBenchTests): VehicleFormat /
// VehicleActions live in Scripts/Gameplay/Economy (namespace Underlord.UI, assembly UL.Gameplay,
// engine-free). Tools/CoreVerifier compiles Tests/EditMode/** without the gameplay assembly, so
// this file is compiled out there; Unity's EditMode Test Runner (UL.Tests.EditMode references
// UL.Gameplay) and the real-DLL EditMode csc check compile it in.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Pure EditMode fixture for the System 9 vehicles runtime: VehicleFormat copy / tone /
    /// destination rows / refuel labels / Core-error mapping and VehicleActions over the real Core
    /// (Slice catalog + one sedan + routes): TryDrive (locked, reachable, out of fuel, jail) and
    /// TryFillUp (partial room, full, no cash).
    /// </summary>
    [TestFixture]
    public class VehicleFormatTests
    {
        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _cfg.rivalExpansionBaseChancePerMille = 0;
            _cfg.undercoverChancePerMille = 0;
            _cfg.curfewSuspicionPerTick = 0;
            _cfg.startingCleanCash = 200;
            _catalog = Slice.BuildCatalog();
            _catalog.vehicles.Add(new VehicleData { id = "sedan", kind = "car", displayName = "The Sedan", plate = "TEST-01", fuelStart = 60, speed = 60 });
            _catalog.routes.Add(new RouteData { fromCityId = Slice.Ashford, toCityId = Slice.CityB, travelTicks = 6 });
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private GameManager NewGame()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            gm.NewGame();
            return gm;
        }

        private static VehicleDestinationSource Src(string id, string name, int unlock, int travelTicks, bool here, bool unlocked)
        {
            return new VehicleDestinationSource
            {
                cityId = id,
                displayName = name,
                unlockLevel = unlock,
                travelTicks = travelTicks,
                here = here,
                unlocked = unlocked
            };
        }

        // ------------------------------------------------------------------ pure copy

        [Test]
        public void Copy_Gauge_Tone_Chip_Prompt_Hint_Keys()
        {
            Assert.AreEqual("The Sedan \u00B7 60 / 100", VehicleFormat.GaugeLine("The Sedan", 60, 100));
            Assert.AreEqual("THE SEDAN \u00B7 HRL-0413", VehicleFormat.Kicker("The Sedan", "HRL-0413"));
            Assert.AreEqual("SEDAN 60", VehicleFormat.HudChip("The Sedan", 60));
            Assert.AreEqual("SEDAN 60/100", VehicleFormat.HudChipFull("The Sedan", 60, 100));
            Assert.AreEqual("The Sedan \u2014 60 / 100 fuel \u00B7 drive or refuel", VehicleFormat.PromptLine("The Sedan", 60, 100));
            Assert.AreEqual("The Sedan: 60/100", VehicleFormat.FillPrompt("{name}: {fuel}/{cap}", "fallback", "The Sedan", 60, 100));
            Assert.AreEqual("[W/S] destination \u00B7 [Enter] Drive \u00B7 [R] Refuel \u00B7 [Esc] close", VehicleFormat.Hint);
            Assert.LessOrEqual(VehicleFormat.Hint.Length, VehicleFormat.HintMaxChars);

            Assert.AreEqual(VehicleFuelTone.Normal, VehicleFormat.FuelTone(26, 100));
            Assert.AreEqual(VehicleFuelTone.Low, VehicleFormat.FuelTone(25, 100), "25 % is amber");
            Assert.AreEqual(VehicleFuelTone.Low, VehicleFormat.FuelTone(11, 100));
            Assert.AreEqual(VehicleFuelTone.Critical, VehicleFormat.FuelTone(10, 100), "10 % is red");
            Assert.AreEqual(VehicleFuelTone.Critical, VehicleFormat.FuelTone(0, 100), "empty is red");
            Assert.AreEqual("low", VehicleFormat.ToneKey(VehicleFuelTone.Low));
            Assert.AreEqual(0.6f, VehicleFormat.FuelFill01(60, 100), 0.0001f);

            Assert.AreEqual("Drove to Millport \u2014 3 h, fuel 60 \u2192 45.", VehicleFormat.DriveSuccessLine("Millport", 3, 60, 45));
            Assert.AreEqual("Refuelled 50 \u2014 $40.", VehicleFormat.Refuelled(50, 40));
            Assert.AreEqual("Out of fuel \u2014 the tank is dry.", VehicleFormat.DriveErrorLine("Out of fuel \u2014 the tank is dry."));
            Assert.AreEqual("Locked \u2014 unlocks at level 2", VehicleFormat.DriveErrorLine("city 'city_b' is locked until level 2"));
            Assert.AreEqual("You're in jail \u2014 travel is off.", VehicleFormat.DriveErrorLine("jailed until tick 99"));
            Assert.AreEqual("Tank is full.", VehicleFormat.RefuelErrorLine("tank is already full"));
            Assert.AreEqual("Not enough clean cash.", VehicleFormat.RefuelErrorLine("insufficient clean cash: need $40, have $0"));
            Assert.LessOrEqual(VehicleFormat.Clip("Drove to a very long destination name that will not fit", 48).Length, 48);

            Assert.AreEqual(VehiclePanelKey.Up, VehicleFormat.KeyAction("W", false));
            Assert.AreEqual(VehiclePanelKey.Down, VehicleFormat.KeyAction("DownArrow", false));
            Assert.AreEqual(VehiclePanelKey.Drive, VehicleFormat.KeyAction("Return", false));
            Assert.AreEqual(VehiclePanelKey.Refuel, VehicleFormat.KeyAction("R", false));
            Assert.AreEqual(VehiclePanelKey.Close, VehicleFormat.KeyAction("Escape", false));
            Assert.AreEqual(VehiclePanelKey.None, VehicleFormat.KeyAction("Z", false));
            Assert.AreEqual(VehiclePanelKey.None, VehicleFormat.KeyAction(null, false));
        }

        // ------------------------------------------------------------------ rows

        [Test]
        public void Destinations_Here_Locked_Fuel_Jail_And_DetailLines()
        {
            VehicleTuning t = VehicleActions.TuningOf(_cfg);
            List<VehicleDestinationSource> cities = new List<VehicleDestinationSource>
            {
                Src("a", "Ashford", 1, 0, true, true),
                Src("b", "Red Mesa", 2, 2, false, true),
                Src("c", "Millport", 3, 6, false, false),
                Src("d", "Cedar Crest", 6, 12, false, false)
            };
            List<VehicleDestinationRow> rows = VehicleFormat.BuildDestinations(cities, t, 60, false);
            Assert.AreEqual(4, rows.Count);
            Assert.AreEqual("Ashford \u00B7 here", rows[0].title);
            Assert.AreEqual("Already here.", rows[0].state);
            Assert.IsFalse(rows[0].reachable);

            Assert.AreEqual("Red Mesa \u00B7 1 h \u00B7 5 fuel", rows[1].title, "travelTicks 2 / divisor 2 = 1 tick, 5 fuel");
            Assert.IsTrue(rows[1].reachable);
            Assert.AreEqual("", rows[1].state);
            Assert.AreEqual("Drive to Red Mesa \u2014 1 h, 5 fuel", VehicleFormat.DetailLine(rows[1]));

            Assert.AreEqual("Millport \u00B7 3 h \u00B7 15 fuel", rows[2].title);
            Assert.AreEqual("Locked \u2014 unlocks at level 3", rows[2].state);
            Assert.AreEqual("Locked \u2014 unlocks at level 3", VehicleFormat.DetailLine(rows[2]));
            Assert.AreEqual("Cedar Crest \u00B7 6 h \u00B7 30 fuel", rows[3].title);
            Assert.AreEqual(1, VehicleFormat.DefaultSelection(rows), "first reachable is index 1");

            List<VehicleDestinationRow> dry = VehicleFormat.BuildDestinations(cities, t, 4, false);
            Assert.AreEqual("Out of fuel \u2014 the tank is dry.", dry[1].state);
            Assert.IsFalse(dry[1].reachable);

            List<VehicleDestinationRow> jailed = VehicleFormat.BuildDestinations(cities, t, 60, true);
            Assert.AreEqual("Already here.", jailed[0].state);
            Assert.AreEqual("You're in jail \u2014 travel is off.", jailed[1].state);
            Assert.AreEqual("You're in jail \u2014 travel is off.", jailed[2].state);
            Assert.IsFalse(jailed[1].reachable);

            Assert.AreEqual(2, VehicleFormat.WrapSelection(1, 4, 1));
            Assert.AreEqual(0, VehicleFormat.WrapSelection(3, 4, 1));
            Assert.AreEqual(3, VehicleFormat.WrapSelection(0, 4, -1));
            Assert.AreEqual(-1, VehicleFormat.WrapSelection(0, 0, 1));
            Assert.AreEqual(0, VehicleFormat.BuildDestinations(null, t, 60, false).Count);
        }

        [Test]
        public void Math_MatchesCoreVehicleRules()
        {
            VehicleTuning t = VehicleActions.TuningOf(_cfg);
            int[] travels = { 0, 1, 2, 3, 5, 6, 7, 12 };
            foreach (int travel in travels)
            {
                int ticks = VehicleRules.DriveTicks(travel, _cfg);
                Assert.AreEqual(ticks, VehicleFormat.DriveTicks(travel, t.driveTickDivisor), "DriveTicks " + travel);
                Assert.AreEqual(VehicleRules.FuelForDrive(ticks, _cfg), VehicleFormat.FuelForDrive(ticks, t.fuelPerDriveTick), "FuelForDrive " + travel);
            }
            Assert.AreEqual(VehicleRules.RefuelCost(50, _cfg), VehicleFormat.RefuelCost(50, t.refuelUnits, t.refuelCost));
            Assert.AreEqual(VehicleRules.RefuelCost(33, _cfg), VehicleFormat.RefuelCost(33, t.refuelUnits, t.refuelCost));
            Assert.AreEqual(VehicleRules.TankCapacity(_cfg), VehicleFormat.TankCapacity(t));
            Assert.AreEqual("Refuel 50 \u2014 $40", VehicleFormat.RefuelLabelFrom(20, 100, 50, 40, 100));
            Assert.AreEqual("Refuel 40 \u2014 $32", VehicleFormat.RefuelLabelFrom(60, 100, 40, 32, 100));
            Assert.AreEqual("Tank is full.", VehicleFormat.RefuelLabelFrom(100, 100, 0, 0, 100));
            Assert.AreEqual("Not enough clean cash.", VehicleFormat.RefuelLabelFrom(20, 100, 50, 40, 10));
        }

        // ------------------------------------------------------------------ real Core flow

        [Test]
        public void Actions_RealCore_Drive_Locked_Then_Reachable_Drive_Back_OutOfFuel()
        {
            GameManager gm = NewGame();
            Assert.AreEqual("sedan", gm.CurrentVehicle.id);
            Assert.AreEqual(60, gm.CurrentVehicle.fuel);

            VehicleTuning tuning;
            List<VehicleDestinationRow> rows = VehicleActions.Destinations(gm, "", out tuning);
            Assert.AreEqual(2, rows.Count, "Slice catalog has two cities");
            Assert.IsFalse(rows[1].reachable, "city_b locked at level 1");
            Assert.AreEqual("Locked \u2014 unlocks at level 2", rows[1].state);
            Assert.AreEqual(1, VehicleFormat.DefaultSelection(rows), "default = first non-here");

            VehiclePanelSession s = new VehiclePanelSession();
            s.Open("");
            s.Select(1, rows.Count);
            VehicleDriveOutcome locked = VehicleActions.Drive(gm, "", s.SelectedIndex, s);
            Assert.IsFalse(locked.success);
            Assert.AreEqual("Locked \u2014 unlocks at level 2", locked.feedback);
            Assert.IsTrue(s.FeedbackIsError);
            Assert.AreEqual(Slice.Ashford, gm.State.player.currentCityId);

            gm.State.player.level = 2;
            rows = VehicleActions.Destinations(gm, "", out tuning);
            Assert.IsTrue(rows[1].reachable, "city_b unlocked at level 2");
            Assert.AreEqual(3, rows[1].driveTicks, "route travelTicks 6 / 2 = 3 ticks");
            Assert.AreEqual(15, rows[1].fuelCost, "3 ticks x 5 = 15 fuel");
            long tickBefore = gm.State.tickIndex;
            s.Select(1, rows.Count);
            VehicleDriveOutcome drove = VehicleActions.Drive(gm, "", s.SelectedIndex, s);
            Assert.IsTrue(drove.success, drove.feedback);
            Assert.AreEqual("Drove to City B \u2014 3 h, fuel 60 \u2192 45.", drove.feedback);
            Assert.AreEqual(Slice.CityB, gm.State.player.currentCityId);
            Assert.AreEqual(Slice.CityB, gm.CurrentVehicle.cityId);
            Assert.AreEqual(45, gm.CurrentVehicle.fuel);
            Assert.AreEqual(tickBefore + 3, gm.State.tickIndex);
            Assert.AreEqual(1, gm.CurrentVehicle.trips);
            rows = VehicleActions.Destinations(gm, "", out tuning);
            Assert.IsTrue(rows[1].here, "destination city is now here");
            Assert.AreEqual("Already here.", rows[1].state);
            Assert.AreEqual(0, s.SelectedIndex, "selection reset to default (Ashford)");

            // back home: no reverse route -> cfg travelTicks 2 -> 1 tick, 5 fuel
            VehicleDriveOutcome back = VehicleActions.Drive(gm, "", s.SelectedIndex, s);
            Assert.IsTrue(back.success, back.feedback);
            Assert.AreEqual("Drove to Ashford \u2014 1 h, fuel 45 \u2192 40.", back.feedback);
            Assert.AreEqual(Slice.Ashford, gm.State.player.currentCityId);
            Assert.AreEqual(40, gm.CurrentVehicle.fuel);

            // out of fuel
            gm.CurrentVehicle.fuel = 3;
            rows = VehicleActions.Destinations(gm, "", out tuning);
            Assert.AreEqual("Out of fuel \u2014 the tank is dry.", rows[1].state);
            s.Select(1, rows.Count);
            VehicleDriveOutcome dry = VehicleActions.Drive(gm, "", s.SelectedIndex, s);
            Assert.IsFalse(dry.success);
            Assert.AreEqual("Out of fuel \u2014 the tank is dry.", dry.feedback);
            Assert.AreEqual(3, gm.CurrentVehicle.fuel);

            // jail
            gm.CurrentVehicle.fuel = 60;
            gm.State.player.jailUntilTick = gm.State.tickIndex + 10;
            rows = VehicleActions.Destinations(gm, "", out tuning);
            Assert.AreEqual("You're in jail \u2014 travel is off.", rows[1].state);
            s.Select(1, rows.Count);
            VehicleDriveOutcome jailed = VehicleActions.Drive(gm, "", s.SelectedIndex, s);
            Assert.IsFalse(jailed.success);
            Assert.AreEqual("You're in jail \u2014 travel is off.", jailed.feedback);
        }

        [Test]
        public void Actions_RealCore_Refuel_And_Hud_Prompt_Reads()
        {
            GameManager gm = NewGame();
            Assert.IsTrue(VehicleActions.HudVisible(gm));
            Assert.AreEqual("SEDAN 60", VehicleActions.HudChip(gm));
            Assert.AreEqual("The Sedan \u2014 60 / 100 fuel \u00b7 drive or refuel", VehicleActions.PromptFor(gm, "", ""));

            VehiclePanelSession s = new VehiclePanelSession();
            s.Open("");
            Assert.AreEqual("Refuel 40 \u2014 $32", VehicleActions.RefuelLabel(gm, gm.CurrentVehicle));
            Assert.IsTrue(VehicleActions.Refuel(gm, "", s), s.Feedback);
            Assert.AreEqual("Refuelled 40 \u2014 $32.", s.Feedback);
            Assert.AreEqual(100, gm.CurrentVehicle.fuel);
            Assert.AreEqual(168, gm.State.player.cleanCash);
            Assert.AreEqual("Tank is full.", VehicleActions.RefuelLabel(gm, gm.CurrentVehicle));
            Assert.IsFalse(VehicleActions.Refuel(gm, "", s));
            Assert.AreEqual("Tank is full.", s.Feedback);

            gm.CurrentVehicle.fuel = 20;
            gm.State.player.cleanCash = 10;
            Assert.AreEqual("Not enough clean cash.", VehicleActions.RefuelLabel(gm, gm.CurrentVehicle));
            Assert.IsFalse(VehicleActions.Refuel(gm, "", s));
            Assert.AreEqual("Not enough clean cash.", s.Feedback);
            Assert.AreEqual(20, gm.CurrentVehicle.fuel);

            // car left in another city: HUD hidden, prompt empty
            gm.CurrentVehicle.cityId = Slice.CityB;
            Assert.IsFalse(VehicleActions.HudVisible(gm));
            Assert.AreEqual("", VehicleActions.HudChip(gm));
            Assert.AreEqual("", VehicleActions.PromptFor(gm, "", ""));

            Assert.IsFalse(VehicleActions.Refuel(null, "", s));
            Assert.AreEqual("No run active.", s.Feedback);
            Assert.AreEqual("", VehicleActions.PromptFor(null, "", ""));
        }
    }
}
#endif
