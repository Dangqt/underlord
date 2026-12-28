using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// System 9 (T-01, schemaVersion 12) — vehicles: the starting car from the catalog's first
    /// VehicleData, its trunk stash (StashKinds.Trunk + mirrored ContainerState), fuel / refuel
    /// math, auto-drive ticks (travelTicks ÷ 2, min 1), out-of-fuel refusal, checkpoint-interrupt
    /// hook, save round-trip and the v11 → v12 migration.
    /// </summary>
    [TestFixture]
    public class VehicleTests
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
            _catalog = Slice.BuildCatalog();
            _catalog.vehicles.Add(new VehicleData { id = "sedan", kind = "car", displayName = "The Sedan", plate = "TEST-01", fuelStart = 60, speed = 60 });
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private GameManager NewGame(BalanceConfig cfg = null, WorldCatalog catalog = null)
        {
            GameManager gm = new GameManager(cfg ?? _cfg, catalog ?? _catalog);
            gm.NewGame();
            return gm;
        }

        private static int CountLog(GameManager gm, string type)
        {
            int n = 0;
            for (int i = 0; i < gm.State.log.Count; i++) if (gm.State.log[i] != null && gm.State.log[i].type == type) n++;
            return n;
        }

        // ------------------------------------------------------------------ starting car

        [Test]
        public void StartingCar_IsCreatedInTheHomeCity_WithFuelAndTrunkStash()
        {
            GameManager gm = NewGame();
            Assert.AreEqual(1, gm.Vehicles.Count);
            VehicleState car = gm.CurrentVehicle;
            Assert.IsNotNull(car);
            Assert.AreEqual("sedan", car.id);
            Assert.AreEqual("car", car.kind);
            Assert.AreEqual("The Sedan", car.displayName);
            Assert.AreEqual("TEST-01", car.plate);
            Assert.AreEqual(Slice.Ashford, car.cityId, "parked in the home city");
            Assert.AreEqual("", car.parkedSpotId);
            Assert.AreEqual(60, car.fuel);
            Assert.AreEqual(60, car.speed);
            Assert.AreEqual(0, car.trips);
            Assert.AreSame(car, gm.FindVehicle("sedan"));
            Assert.IsNull(gm.FindVehicle("nope"));

            StashState trunk = gm.VehicleTrunkStash();
            Assert.IsNotNull(trunk, "the car owns a trunk stash");
            Assert.AreEqual(car.trunkStashId, trunk.id);
            Assert.AreEqual(StashKinds.Trunk, trunk.kind);
            Assert.AreEqual(Slice.Ashford, trunk.cityId);
            Assert.AreEqual(_cfg.stashCapacityTrunk, trunk.capacity, "trunk capacity 40");
            ContainerState mirror = gm.FindContainer(trunk.containerId);
            Assert.IsNotNull(mirror, "wave D mirror container exists for the trunk stash");
            Assert.AreEqual(ContainerKinds.Trunk, mirror.kind);
            Assert.AreEqual(2, mirror.maxSlots, "ceil(40 / itemStackLimit 20)");
            Assert.AreSame(trunk, gm.VehicleTrunkStash("sedan"));
        }

        [Test]
        public void StartingCar_FuelStart_FallsBackToTheTunable()
        {
            _catalog.vehicles[0].fuelStart = 0;
            GameManager gm = NewGame();
            Assert.AreEqual(60, gm.CurrentVehicle.fuel, "VehicleData.fuelStart <= 0 -> vehicleFuelStart 60");

            BalanceConfig cfg = _cfg.Clone();
            cfg.vehicleFuelStart = 35;
            GameManager gm2 = NewGame(cfg);
            Assert.AreEqual(35, gm2.CurrentVehicle.fuel, "the vehicleFuelStart tunable applies");
        }

        [Test]
        public void NoVehicleDefinition_MeansNoCar_AndTheVerbsRefuseCleanly()
        {
            WorldCatalog empty = Slice.BuildCatalog();
            GameManager gm = NewGame(null, empty);
            Assert.AreEqual(0, gm.Vehicles.Count);
            Assert.IsNull(gm.CurrentVehicle);
            Assert.IsNull(gm.VehicleTrunkStash());

            DriveResult drive = gm.TryDrive(Slice.CityB);
            Assert.IsFalse(drive.success);
            Assert.AreEqual("no vehicle", drive.error);
            CoreResult fill = gm.TryFillUp();
            Assert.IsFalse(fill.success);
            Assert.AreEqual("no vehicle", fill.error);
            CoreResult refuel = gm.TryRefuel("sedan", 10);
            Assert.IsFalse(refuel.success);
            Assert.AreEqual("unknown vehicle: 'sedan'", refuel.error);
        }

        [Test]
        public void TrunkStash_DepositAndWithdraw_ThroughTheStashVerbs()
        {
            GameManager gm = NewGame();
            StashState trunk = gm.VehicleTrunkStash();
            CityState ashford = gm.GetCity(Slice.Ashford);
            BottleStocks.Add(ashford.crate, Slice.ProductBourbon, 100, 5);

            CoreResult inResult = gm.TryDepositStash(trunk.id, Slice.ProductBourbon, 3);
            Assert.IsTrue(inResult.success, inResult.error);
            Assert.AreEqual(3, trunk.count);
            Assert.AreEqual(2, StashRules.UnitsOf(ashford.crate, Slice.ProductBourbon), "crate 5 - 3");
            ContainerState mirror = gm.FindContainer(trunk.containerId);
            Assert.AreEqual(3, ContainerRules.CountUnits(mirror, Slice.ProductBourbon), "mirror container stays in sync");

            CoreResult outResult = gm.TryWithdrawStash(trunk.id, Slice.ProductBourbon, 2);
            Assert.IsTrue(outResult.success, outResult.error);
            Assert.AreEqual(1, trunk.count);
            Assert.AreEqual(4, StashRules.UnitsOf(ashford.crate, Slice.ProductBourbon), "crate 2 + 2");
            Assert.AreEqual(1, ContainerRules.CountUnits(mirror, Slice.ProductBourbon));
        }

        [Test]
        public void UndrivenCar_FollowsTheHomeCity_ButADrivenCarStays()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            VehicleState car = VehicleRules.OwnedVehicle(state);
            Assert.IsNotNull(car);
            state.player.homeCityId = Slice.CityB; // e.g. after character select moves the start city
            VehicleRules.EnsureStartingVehicle(state, _cfg, _catalog);
            Assert.AreEqual(Slice.CityB, car.cityId, "an undriven car follows the home city");
            Assert.AreEqual(Slice.CityB, state.player.stashes[0].cityId, "its trunk stash follows too");

            car.trips = 2;
            state.player.homeCityId = Slice.Ashford;
            car.cityId = Slice.CityB;
            VehicleRules.EnsureStartingVehicle(state, _cfg, _catalog);
            Assert.AreEqual(Slice.CityB, car.cityId, "a driven car keeps its own city");
        }

        // ------------------------------------------------------------------ refuel

        [Test]
        public void Refuel_ChargesCleanCash_AddsFuel_ClampsToTankRoom()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                BalanceConfig cfg = _cfg.Clone();
                cfg.startingCleanCash = 100;
                GameManager gm = NewGame(cfg);
                VehicleState car = gm.CurrentVehicle; // fuel 60, tank 100 -> room 40

                CoreResult r = gm.TryRefuel("sedan", 50);

                Assert.IsTrue(r.success, r.error);
                Assert.AreEqual(100, car.fuel, "50 requested but only room for 40");
                Assert.AreEqual(68, gm.State.player.cleanCash, "ceil(40 x 40 / 50) = 32 clean");
                Assert.AreEqual(1, CountLog(gm, WorldEventTypes.VehicleRefueled));
                Assert.IsTrue(rec.WorldEvents.Exists(e => e != null && e.type == WorldEventTypes.VehicleRefueled));

                CoreResult full = gm.TryRefuel("sedan", 10);
                Assert.IsFalse(full.success);
                Assert.AreEqual("tank is already full", full.error);
                Assert.AreEqual(68, gm.State.player.cleanCash);
            }
        }

        [Test]
        public void Refuel_Refusals_UnknownVehicle_BadAmount_InsufficientCleanCash()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.startingCleanCash = 10;
            GameManager gm = NewGame(cfg);
            VehicleState car = gm.CurrentVehicle;

            CoreResult unknown = gm.TryRefuel("nope", 10);
            Assert.IsFalse(unknown.success);
            Assert.AreEqual("unknown vehicle: 'nope'", unknown.error);

            CoreResult zero = gm.TryRefuel("sedan", 0);
            Assert.IsFalse(zero.success);
            Assert.AreEqual("amount must be >= 1", zero.error);

            CoreResult poor = gm.TryRefuel("sedan", 50);
            Assert.IsFalse(poor.success);
            Assert.AreEqual("insufficient clean cash: need $32, have $10", poor.error, "room 40 -> ceil(40 x 40 / 50) = $32");
            Assert.AreEqual(60, car.fuel, "fuel unchanged on refusal");
            Assert.AreEqual(10, gm.State.player.cleanCash, "cash unchanged on refusal");
            Assert.AreEqual(0, CountLog(gm, WorldEventTypes.VehicleRefueled));

            gm.AddDirtyCash(500);
            CoreResult stillPoor = gm.TryRefuel("sedan", 50);
            Assert.IsFalse(stillPoor.success, "dirty cash does not pay for fuel");
            Assert.AreEqual(60, car.fuel);
        }

        [Test]
        public void FillUp_AddsFiftyUnitsForFortyClean()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.startingCleanCash = 100;
            GameManager gm = NewGame(cfg);
            VehicleState car = gm.CurrentVehicle;
            car.fuel = 40; // room for exactly one fill-up (50 units)

            CoreResult r = gm.TryFillUp();

            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(90, car.fuel, "40 + 50");
            Assert.AreEqual(60, gm.State.player.cleanCash, "100 - 40 ('Fill up — $40')");
            Assert.AreEqual(40, VehicleRules.RefuelCost(VehicleRules.RefuelFillAmount(_cfg), _cfg));
        }

        [Test]
        public void RefuelCost_IsProRated_WithCeiling()
        {
            Assert.AreEqual(0, VehicleRules.RefuelCost(0, _cfg));
            Assert.AreEqual(40, VehicleRules.RefuelCost(50, _cfg), "50 units -> $40");
            Assert.AreEqual(20, VehicleRules.RefuelCost(25, _cfg), "25 units -> $20");
            Assert.AreEqual(8, VehicleRules.RefuelCost(10, _cfg));
            Assert.AreEqual(1, VehicleRules.RefuelCost(1, _cfg), "ceil(0.8) = 1");
            Assert.AreEqual(50, VehicleRules.RefuelFillAmount(_cfg));
            Assert.AreEqual(100, VehicleRules.TankCapacity(_cfg));
            Assert.AreEqual(0, VehicleRules.ClampFuel(-5, _cfg));
            Assert.AreEqual(100, VehicleRules.ClampFuel(250, _cfg));
            Assert.AreEqual(37, VehicleRules.ClampFuel(37, _cfg));
        }

        // ------------------------------------------------------------------ drive

        [Test]
        public void DriveTicks_AndFuel_ComeFromTheTunables()
        {
            Assert.AreEqual(1, VehicleRules.DriveTicks(2, _cfg), "2 travel ticks / 2 = 1");
            Assert.AreEqual(1, VehicleRules.DriveTicks(1, _cfg), "min 1");
            Assert.AreEqual(2, VehicleRules.DriveTicks(4, _cfg));
            Assert.AreEqual(2, VehicleRules.DriveTicks(5, _cfg), "5 / 2 = 2 (floor)");
            Assert.AreEqual(5, VehicleRules.FuelForDrive(1, _cfg));
            Assert.AreEqual(10, VehicleRules.FuelForDrive(2, _cfg));

            BalanceConfig fast = _cfg.Clone();
            fast.vehicleDriveTickDivisor = 1;
            fast.vehicleFuelPerDriveTick = 7;
            Assert.AreEqual(2, VehicleRules.DriveTicks(2, fast));
            Assert.AreEqual(14, VehicleRules.FuelForDrive(2, fast));
        }

        [Test]
        public void Drive_ConsumesFuel_AdvancesAutoDriveTicks_MovesCar_AndLogsEvent()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewGame();
                gm.State.player.unlockedCityIds.Add(Slice.CityB); // level-independent unlock (character select path)
                VehicleState car = gm.CurrentVehicle;

                DriveResult r = gm.TryDrive(Slice.CityB);

                Assert.IsTrue(r.success, r.error);
                Assert.AreEqual("sedan", r.vehicleId);
                Assert.AreEqual(Slice.Ashford, r.fromCityId);
                Assert.AreEqual(Slice.CityB, r.toCityId);
                Assert.AreEqual(2, r.travelTicks, "walking travel ticks (travelTicks 2)");
                Assert.AreEqual(1, r.ticksAdvanced, "auto-drive: 2 / 2 = 1 tick");
                Assert.AreEqual(5, r.fuelUsed);
                Assert.AreEqual(55, r.fuelLeft);
                Assert.AreEqual(55, car.fuel);
                Assert.AreEqual(8L, gm.State.tickIndex, "tick 7 -> 8");
                Assert.AreEqual(Slice.CityB, gm.State.player.currentCityId);
                Assert.AreEqual(Slice.CityB, car.cityId, "the car is parked where you arrived");
                Assert.AreEqual(1, car.trips);
                Assert.AreEqual(1, CountLog(gm, WorldEventTypes.VehicleDriven));
                Assert.IsTrue(rec.WorldEvents.Exists(e => e != null && e.type == WorldEventTypes.VehicleDriven && e.tick == 8));
            }
        }

        [Test]
        public void Drive_UsesTheRouteTravelTicks_DividedByTwo()
        {
            _catalog.routes.Add(new RouteData { fromCityId = Slice.Ashford, toCityId = Slice.CityB, travelTicks = 5 });
            GameManager gm = NewGame();
            gm.State.player.unlockedCityIds.Add(Slice.CityB);
            DriveResult r = gm.TryDrive(Slice.CityB);
            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(5, r.travelTicks);
            Assert.AreEqual(2, r.ticksAdvanced, "5 / 2 = 2");
            Assert.AreEqual(10, r.fuelUsed);
            Assert.AreEqual(7L + 2, gm.State.tickIndex);
        }

        [Test]
        public void Drive_OutOfFuel_RefusesWithTheCopy_LogsEvent_AndChangesNothing()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewGame();
                gm.State.player.unlockedCityIds.Add(Slice.CityB);
                VehicleState car = gm.CurrentVehicle;
                car.fuel = 4; // needs 5

                DriveResult r = gm.TryDrive(Slice.CityB);

                Assert.IsFalse(r.success);
                Assert.AreEqual("Out of fuel \u2014 the tank is dry.", r.error);
                Assert.AreEqual(4, car.fuel, "fuel untouched");
                Assert.AreEqual(4, r.fuelLeft);
                Assert.AreEqual(7L, gm.State.tickIndex, "clock did not advance");
                Assert.AreEqual(Slice.Ashford, gm.State.player.currentCityId);
                Assert.AreEqual(Slice.Ashford, car.cityId);
                Assert.AreEqual(0, car.trips);
                Assert.AreEqual(0, CountLog(gm, WorldEventTypes.VehicleDriven));
                Assert.AreEqual(1, CountLog(gm, WorldEventTypes.VehicleOutOfFuel));
                Assert.IsTrue(rec.WorldEvents.Exists(e => e != null && e.type == WorldEventTypes.VehicleOutOfFuel));
            }
        }

        [Test]
        public void Drive_Refusals_VehicleElsewhere_Locked_Jailed_SameCity_UnknownCity()
        {
            GameManager gm = NewGame();
            VehicleState car = gm.CurrentVehicle;

            DriveResult locked = gm.TryDrive(Slice.CityB);
            Assert.IsFalse(locked.success);
            Assert.AreEqual("city 'city_b' is locked until level 2", locked.error);

            gm.State.player.unlockedCityIds.Add(Slice.CityB);
            DriveResult here = gm.TryDrive(Slice.Ashford);
            Assert.IsFalse(here.success);
            Assert.AreEqual("already in 'ashford'", here.error);

            DriveResult unknown = gm.TryDrive("nowhere");
            Assert.IsFalse(unknown.success);
            Assert.AreEqual("unknown city: 'nowhere'", unknown.error);

            gm.State.player.jailUntilTick = 100;
            DriveResult jailed = gm.TryDrive(Slice.CityB);
            Assert.IsFalse(jailed.success);
            Assert.AreEqual("jailed until tick 100", jailed.error);
            gm.State.player.jailUntilTick = 0;

            car.cityId = Slice.CityB; // the car is parked in the other city
            DriveResult away = gm.TryDrive(Slice.CityB);
            Assert.IsFalse(away.success);
            Assert.AreEqual("your vehicle is not in this city", away.error);
            Assert.AreEqual(7L, gm.State.tickIndex);
            Assert.AreEqual(60, car.fuel);
        }

        [Test]
        public void CheckpointInterrupt_IsADeterministicHook()
        {
            BalanceConfig always = _cfg.Clone();
            always.vehicleCheckpointInterruptPerMille = 1000;
            Assert.IsTrue(VehicleRules.CheckpointInterrupt("sedan", "city_b", 7, always));
            Assert.IsTrue(VehicleRules.CheckpointInterrupt("sedan", "city_b", 7, always), "same inputs -> same answer");

            BalanceConfig never = _cfg.Clone();
            never.vehicleCheckpointInterruptPerMille = 0;
            Assert.IsFalse(VehicleRules.CheckpointInterrupt("sedan", "city_b", 7, never));

            // default 150 per mille: the roll is stable for a (vehicle, city, tick) triple
            bool first = VehicleRules.CheckpointInterrupt("sedan", "city_b", 7, _cfg);
            for (int i = 0; i < 5; i++) Assert.AreEqual(first, VehicleRules.CheckpointInterrupt("sedan", "city_b", 7, _cfg));

            GameManager gm = NewGame(never);
            gm.State.player.unlockedCityIds.Add(Slice.CityB);
            DriveResult r = gm.TryDrive(Slice.CityB);
            Assert.IsTrue(r.success, r.error);
            Assert.IsFalse(r.checkpointInterrupt, "per-mille 0 disables the interrupt");

            GameManager gm2 = NewGame(always);
            gm2.State.player.unlockedCityIds.Add(Slice.CityB);
            DriveResult r2 = gm2.TryDrive(Slice.CityB);
            Assert.IsTrue(r2.success, r2.error);
            Assert.IsTrue(r2.checkpointInterrupt, "per-mille 1000 always rolls the checkpoint interrupt");
        }

        [Test]
        public void PlainTravel_StillWorksWithoutACar()
        {
            GameManager gm = NewGame();
            gm.State.player.unlockedCityIds.Add(Slice.CityB);
            gm.State.vehicles.Clear();
            Assert.IsNull(gm.CurrentVehicle);
            int before = 7;
            CoreResult r = gm.Travel(Slice.CityB);
            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(before + 2, (int)gm.State.tickIndex, "Travel keeps its 2-tick advance");
            Assert.AreEqual(Slice.CityB, gm.State.player.currentCityId);
        }

        // ------------------------------------------------------------------ save / migration / normalise

        [Test]
        public void SaveRoundTrip_PreservesVehiclesAndTrunkStock()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.State.player.unlockedCityIds.Add(Slice.CityB);
            StashState trunk = gm.VehicleTrunkStash();
            BottleStocks.Add(gm.GetCity(Slice.Ashford).crate, Slice.ProductBourbon, 100, 4);
            Assert.IsTrue(gm.TryDepositStash(trunk.id, Slice.ProductBourbon, 4).success);
            Assert.IsTrue(gm.TryDrive(Slice.CityB).success);
            Assert.IsTrue(gm.TryRefuel("sedan", 20).success);

            Assert.IsTrue(saves.Save(gm.State), saves.LastError);
            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(13, result.fromSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "v12 state with vehicles round-trips deep-equal");
            VehicleState car = VehicleRules.OwnedVehicle(result.state);
            Assert.IsNotNull(car);
            Assert.AreEqual(Slice.CityB, car.cityId);
            Assert.AreEqual(1, car.trips);
            Assert.AreEqual(75, car.fuel, "60 - 5 drive + 20 refuel = 75");
            StashState loadedTrunk = result.state.player.stashes[0];
            Assert.AreEqual(car.trunkStashId, loadedTrunk.id);
            Assert.AreEqual(4, loadedTrunk.count, "trunk stock survives the save");
        }

        [Test]
        public void MigrationV11ToV12_AddsEmptyVehiclesAndTributeDefaults()
        {
            WorldState v11 = GameManager.CreateNewState(_cfg, _catalog);
            v11.schemaVersion = 11;
            v11.vehicles = null;
            v11.player.tributeSettledTick = -5;
            v11.player.tributeStallDueTick = -2;

            WorldState migrated = SaveMigration.Migrate(v11);

            Assert.AreEqual(13, migrated.schemaVersion);
            Assert.IsNotNull(migrated.vehicles);
            Assert.AreEqual(0, migrated.vehicles.Count, "migration leaves an empty vehicle list (LoadGame hands out the car)");
            Assert.AreEqual(0L, migrated.player.tributeSettledTick);
            Assert.AreEqual(0L, migrated.player.tributeStallDueTick);
        }

        [Test]
        public void LoadGame_V11Save_GetsTheStartingCarAndItsTrunk()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);

            WorldState old = GameManager.CreateNewState(_cfg, _catalog);
            old.schemaVersion = 11;
            old.vehicles = new List<VehicleState>();
            old.player.stashes = new List<StashState>();
            old.player.containers = new List<ContainerState>();
            store.Slots["v11"] = serializer.Serialize(old); // a raw v11 JSON save

            GameManager gm = new GameManager(_cfg, _catalog, saves);
            SaveLoadResult result = gm.LoadGame("v11");

            Assert.IsTrue(result.success, result.error);
            Assert.IsTrue(result.migrated, "v11 -> v12 migration ran");
            Assert.AreEqual(13, result.toSchemaVersion);
            Assert.AreEqual(1, gm.State.vehicles.Count, "LoadGame hands out the catalog's starting car");
            VehicleState car = gm.CurrentVehicle;
            Assert.IsNotNull(car);
            Assert.AreEqual(Slice.Ashford, car.cityId);
            Assert.AreEqual(60, car.fuel);
            StashState trunk = gm.VehicleTrunkStash();
            Assert.IsNotNull(trunk);
            Assert.AreEqual(StashKinds.Trunk, trunk.kind);
            Assert.IsNotNull(gm.FindContainer(trunk.containerId), "the trunk mirror container exists after migration + LoadGame");
        }

        [Test]
        public void Normalise_RepairsVehicleFields()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.vehicles.Add(new VehicleState { id = "", fuel = 50 });
            state.vehicles.Add(null);
            VehicleState weird = new VehicleState { id = "van", fuel = -20, trips = -3, kind = null, cityId = null, plate = null, displayName = null, parkedSpotId = null, trunkStashId = null };
            state.vehicles.Add(weird);
            VehicleState over = new VehicleState { id = "truck", fuel = 500, trips = 2, cityId = "x" };
            state.vehicles.Add(over);

            SaveMigration.Normalise(state);

            Assert.AreEqual(3, state.vehicles.Count, "empty-id and null vehicles dropped");
            Assert.AreEqual("sedan", state.vehicles[0].id);
            Assert.AreSame(weird, state.vehicles[1]);
            Assert.AreEqual(0, weird.fuel, "negative fuel clamped to 0");
            Assert.AreEqual(0, weird.trips, "negative trips clamped to 0");
            Assert.AreEqual("car", weird.kind, "null kind defaults to car");
            Assert.AreEqual("", weird.cityId);
            Assert.AreEqual("", weird.plate);
            Assert.AreEqual("", weird.displayName);
            Assert.AreEqual("", weird.parkedSpotId);
            Assert.AreEqual("", weird.trunkStashId);
            Assert.AreSame(over, state.vehicles[2]);
            Assert.AreEqual(100, over.fuel, "fuel clamped to the 0..100 scale");
            Assert.AreEqual(2, over.trips);

            state.vehicles = null;
            SaveMigration.Normalise(state);
            Assert.IsNotNull(state.vehicles);
        }
    }
}
