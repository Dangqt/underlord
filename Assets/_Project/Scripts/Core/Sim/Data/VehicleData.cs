using System;

namespace Underlord.Core
{
    /// <summary>
    /// System 9 (T-01) — vehicle content definition (usually the starting car). Plain data; the
    /// Unity wrapper is VehicleAsset. Per-vehicle numbers live here; the generic vehicle rules
    /// live in BalanceConfig (vehicle* tunables).
    ///   id, kind      e.g. kind "car" (generic words, content ids live in the seeder)
    ///   displayName   label ("The Sedan")
    ///   plate         registration plate text
    ///   fuelStart     0..100 starting fuel; &lt;= 0 falls back to BalanceConfig.vehicleFuelStart
    ///   speed         nominal stat (stored on the VehicleState; driving ticks come from
    ///                 BalanceConfig.vehicleDriveTickDivisor, not from this)
    /// </summary>
    [Serializable]
    public class VehicleData
    {
        public string id = "";
        public string kind = "car";
        public string displayName = "";
        public string plate = "";
        public int fuelStart = 0;
        public int speed = 0;
    }
}
