using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>
    /// System 9 (T-01, schemaVersion 12) — vehicles. Pure, deterministic, engine-free rules behind
    /// GameManager's vehicle verbs (Vehicles / CurrentVehicle / TryRefuel / TryFillUp / TryDrive /
    /// VehicleTrunkStash).
    ///
    /// Starting car: EnsureStartingVehicle(state, cfg, catalog) creates one VehicleState from the
    /// catalog's first VehicleData in the player's home city (fuel = data.fuelStart or
    /// cfg.vehicleFuelStart) with a StashKinds.Trunk stash (capacity stashCapacityTrunk) and its
    /// mirrored ContainerState (kind "trunk") — the trunk belongs to the car (trunkStashId). It
    /// is idempotent (an existing vehicle keeps its state; an undriven car follows the home city,
    /// e.g. after character select moves the start city).
    ///
    /// Fuel 0..vehicleTankCapacity (100). Auto-drive: DriveTicks(travelTicks, cfg) = max(1,
    /// travelTicks / vehicleDriveTickDivisor) (÷2, min 1); FuelForDrive = driveTicks x
    /// vehicleFuelPerDriveTick. Refuel: units added up to the tank room; cost =
    /// ceil(units x vehicleRefuelCost / vehicleRefuelUnits) clean dollars ($40 per 50 units).
    /// Empty tank -> the drive is refused with "Out of fuel — the tank is dry." (GameManager).
    /// CheckpointInterrupt(vehicleId, toCityId, tick, cfg): deterministic roll
    /// (DeterministicRng(vehicleId + "|" + toCityId, tick, RngSalts.VehicleCheckpoint).NextInt(1000)
    /// &lt; vehicleCheckpointInterruptPerMille) — the hook the runtime (VehicleAutoDrive) uses to
    /// interrupt a drive with a vehicle search.
    /// </summary>
    public static class VehicleRules
    {
        /// <summary>Fuel is an integer 0..100 scale; the tank capacity tunable defaults to 100.</summary>
        public const int FuelScale = 100;

        public static int TankCapacity(BalanceConfig cfg)
        {
            if (cfg != null && cfg.vehicleTankCapacity > 0) return cfg.vehicleTankCapacity;
            return FuelScale;
        }

        public static int ClampFuel(int fuel, BalanceConfig cfg)
        {
            int cap = TankCapacity(cfg);
            if (fuel < 0) return 0;
            if (fuel > cap) return cap;
            return fuel;
        }

        /// <summary>Auto-drive ticks for a trip: max(1, travelTicks / vehicleDriveTickDivisor).</summary>
        public static int DriveTicks(int travelTicks, BalanceConfig cfg)
        {
            if (travelTicks <= 0) travelTicks = 1;
            int div = cfg != null && cfg.vehicleDriveTickDivisor > 0 ? cfg.vehicleDriveTickDivisor : 1;
            int ticks = travelTicks / div;
            return ticks < 1 ? 1 : ticks;
        }

        /// <summary>Fuel burned by a drive of driveTicks ticks.</summary>
        public static int FuelForDrive(int driveTicks, BalanceConfig cfg)
        {
            if (driveTicks <= 0) return 0;
            int per = cfg != null && cfg.vehicleFuelPerDriveTick > 0 ? cfg.vehicleFuelPerDriveTick : 0;
            long need = (long)driveTicks * per;
            return need > int.MaxValue ? int.MaxValue : (int)need;
        }

        /// <summary>Clean dollars for adding `units` fuel: ceil(units x vehicleRefuelCost / vehicleRefuelUnits).</summary>
        public static int RefuelCost(int units, BalanceConfig cfg)
        {
            if (units <= 0 || cfg == null) return 0;
            int fill = cfg.vehicleRefuelUnits > 0 ? cfg.vehicleRefuelUnits : 0;
            int cost = cfg.vehicleRefuelCost > 0 ? cfg.vehicleRefuelCost : 0;
            if (fill <= 0 || cost <= 0) return 0;
            long raw = ((long)units * cost + fill - 1) / fill;
            return raw > int.MaxValue ? int.MaxValue : (int)raw;
        }

        /// <summary>The one-fill-up fuel amount (vehicleRefuelUnits, 50 -> "Fill up — $40").</summary>
        public static int RefuelFillAmount(BalanceConfig cfg)
        {
            if (cfg != null && cfg.vehicleRefuelUnits > 0) return cfg.vehicleRefuelUnits;
            return FuelScale;
        }

        /// <summary>The player's vehicle by id, or null.</summary>
        public static VehicleState Find(WorldState state, string vehicleId)
        {
            if (state == null || state.vehicles == null || string.IsNullOrEmpty(vehicleId)) return null;
            for (int i = 0; i < state.vehicles.Count; i++)
            {
                VehicleState v = state.vehicles[i];
                if (v != null && v.id == vehicleId) return v;
            }
            return null;
        }

        /// <summary>The player's car: the first vehicle in WorldState.vehicles (null when there is none).</summary>
        public static VehicleState OwnedVehicle(WorldState state)
        {
            if (state == null || state.vehicles == null) return null;
            for (int i = 0; i < state.vehicles.Count; i++)
            {
                if (state.vehicles[i] != null) return state.vehicles[i];
            }
            return null;
        }

        /// <summary>
        /// Deterministic checkpoint-interrupt hook for a drive to toCityId at `tick`: true when the
        /// roll falls under vehicleCheckpointInterruptPerMille. The runtime can stop the drive and
        /// run the vehicle search when this is true.
        /// </summary>
        public static bool CheckpointInterrupt(string vehicleId, string toCityId, long tick, BalanceConfig cfg)
        {
            if (cfg == null) return false;
            int perMille = cfg.vehicleCheckpointInterruptPerMille;
            if (perMille <= 0) return false;
            if (perMille > 1000) perMille = 1000;
            DeterministicRng rng = DeterministicRng.Create((vehicleId ?? "") + "|" + (toCityId ?? ""), tick, RngSalts.VehicleCheckpoint);
            return rng.NextInt(1000) < perMille;
        }

        /// <summary>
        /// Ensures the player has their starting car (from the catalog's first VehicleData) in the
        /// home city, with its trunk stash. Idempotent: returns the existing first vehicle (an
        /// undriven car — trips == 0 — is moved to the home city if it differs). Returns null when
        /// the catalog defines no vehicle.
        /// </summary>
        public static VehicleState EnsureStartingVehicle(WorldState state, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (state == null || cfg == null || catalog == null || state.player == null) return null;
            if (state.vehicles == null) state.vehicles = new List<VehicleState>();
            string home = !string.IsNullOrEmpty(state.player.homeCityId) ? state.player.homeCityId : "";
            if (state.vehicles.Count > 0)
            {
                VehicleState existing = OwnedVehicle(state);
                if (existing != null && existing.trips == 0 && home.Length > 0 && existing.cityId != home)
                {
                    existing.cityId = home;
                    StashState trunk = FindStashById(state.player.stashes, existing.trunkStashId);
                    if (trunk != null) trunk.cityId = home;
                    ContainerState mirror = FindContainerById(state.player.containers, trunk != null ? trunk.containerId : "");
                    if (mirror != null) mirror.cityId = home;
                }
                return existing;
            }
            VehicleData def = null;
            if (catalog.vehicles != null)
            {
                for (int i = 0; i < catalog.vehicles.Count; i++)
                {
                    if (catalog.vehicles[i] != null) { def = catalog.vehicles[i]; break; }
                }
            }
            if (def == null) return null;
            if (home.Length == 0 && catalog.cities != null && catalog.cities.Count > 0 && catalog.cities[0] != null) home = catalog.cities[0].id ?? "";

            VehicleState v = new VehicleState();
            v.id = string.IsNullOrEmpty(def.id) ? "vehicle_1" : def.id;
            v.kind = string.IsNullOrEmpty(def.kind) ? "car" : def.kind;
            v.displayName = string.IsNullOrEmpty(def.displayName) ? v.id : def.displayName;
            v.plate = def.plate ?? "";
            v.cityId = home;
            v.parkedSpotId = "";
            v.speed = def.speed;
            int startFuel = def.fuelStart > 0 ? def.fuelStart : cfg.vehicleFuelStart;
            v.fuel = ClampFuel(startFuel, cfg);
            v.trips = 0;
            v.trunkStashId = CreateTrunkStash(state, cfg, home);
            state.vehicles.Add(v);
            return v;
        }

        private static string CreateTrunkStash(WorldState state, BalanceConfig cfg, string cityId)
        {
            PlayerProgress p = state.player;
            if (p.stashes == null) p.stashes = new List<StashState>();
            if (p.containers == null) p.containers = new List<ContainerState>();
            int capacity = StashKinds.CapacityFor(StashKinds.Trunk, cfg);
            if (capacity <= 0) return "";

            int n = p.stashes.Count + 1;
            string stashId = "stash_" + n.ToString(CultureInfo.InvariantCulture);
            while (FindStashById(p.stashes, stashId) != null)
            {
                n++;
                stashId = "stash_" + n.ToString(CultureInfo.InvariantCulture);
            }
            StashState stash = new StashState();
            stash.id = stashId;
            stash.kind = StashKinds.Trunk;
            stash.cityId = cityId ?? "";
            stash.productId = "";
            stash.count = 0;
            stash.capacity = capacity;

            int perSlot = cfg.itemStackLimit > 0 ? cfg.itemStackLimit : ItemStacks.DefaultStackLimit;
            int slots = (capacity + perSlot - 1) / perSlot;
            if (slots < 1) slots = 1;
            int cn = p.containers.Count + 1;
            string containerId = "container_" + cn.ToString("00", CultureInfo.InvariantCulture);
            while (FindContainerById(p.containers, containerId) != null)
            {
                cn++;
                containerId = "container_" + cn.ToString("00", CultureInfo.InvariantCulture);
            }
            ContainerState mirror = new ContainerState();
            mirror.id = containerId;
            mirror.kind = ContainerKinds.Trunk;
            mirror.cityId = cityId ?? "";
            mirror.siteId = "";
            mirror.ownerId = OwnerIds.Player;
            mirror.maxSlots = slots;
            p.containers.Add(mirror);
            stash.containerId = containerId;
            p.stashes.Add(stash);
            return stashId;
        }

        private static StashState FindStashById(List<StashState> stashes, string stashId)
        {
            if (stashes == null || string.IsNullOrEmpty(stashId)) return null;
            for (int i = 0; i < stashes.Count; i++)
            {
                StashState s = stashes[i];
                if (s != null && s.id == stashId) return s;
            }
            return null;
        }

        private static ContainerState FindContainerById(List<ContainerState> containers, string containerId)
        {
            if (containers == null || string.IsNullOrEmpty(containerId)) return null;
            for (int i = 0; i < containers.Count; i++)
            {
                ContainerState c = containers[i];
                if (c != null && c.id == containerId) return c;
            }
            return null;
        }
    }
}
