using System;

namespace Underlord.Core
{
    /// <summary>
    /// System 9 (T-01, schemaVersion 12) — one saved vehicle (WorldState.vehicles). The starting
    /// car is created from the catalog's first VehicleData (VehicleRules.EnsureStartingVehicle).
    ///   id, kind, displayName   from the definition
    ///   cityId                  where the vehicle is parked now (follows GameManager.TryDrive)
    ///   parkedSpotId            optional spot label inside the city ("" = the default spot)
    ///   trunkStashId            id of the PlayerProgress.stashes entry (StashKinds.Trunk) that is
    ///                           this car's trunk (VehicleRules.EnsureStartingVehicle creates it)
    ///   fuel                    0..100 (BalanceConfig.vehicleTankCapacity is the ceiling)
    ///   speed, plate            from the definition
    ///   trips                   completed drives (odometer count)
    /// </summary>
    [Serializable]
    public class VehicleState
    {
        public string id = "";
        public string kind = "car";
        public string displayName = "";
        public string cityId = "";
        public string parkedSpotId = "";
        public string trunkStashId = "";
        public int fuel = 0;
        public int speed = 0;
        public string plate = "";
        public int trips = 0;
    }
}
