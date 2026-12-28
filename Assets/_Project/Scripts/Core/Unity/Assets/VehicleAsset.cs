using UnityEngine;

namespace Underlord.Core
{
    /// <summary>System 9 (T-01): ScriptableObject wrapper for VehicleData (the starting car).</summary>
    [CreateAssetMenu(fileName = "Vehicle", menuName = "Underlord/Data/System 9/Vehicle", order = 40)]
    public sealed class VehicleAsset : ScriptableObject
    {
        public string id;
        public string kind = "car";
        public string displayName;
        public string plate;
        public int fuelStart;
        public int speed;

        public VehicleData ToData()
        {
            VehicleData data = new VehicleData();
            data.id = id ?? "";
            data.kind = string.IsNullOrEmpty(kind) ? "car" : kind;
            data.displayName = displayName ?? "";
            data.plate = plate ?? "";
            data.fuelStart = fuelStart;
            data.speed = speed;
            return data;
        }
    }
}
