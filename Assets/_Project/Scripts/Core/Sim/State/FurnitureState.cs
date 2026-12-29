using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>Functional role of a placeable interior furniture / scheme tool item.</summary>
    public enum FurnitureFunctionKind
    {
        Storage = 0,
        Brewer = 1,
        GrowPot = 2,
        SchemeTool = 3
    }

    /// <summary>
    /// Immutable catalog definition for one boxed furniture or scheme-tool item that can be
    /// bought at the Hardware Store, carried in PlayerProgress.furnitureItems, and snapped onto
    /// a 1 m interior property grid (BusinessState.placedFurniture / PlayerProgress.motelFurniture).
    /// </summary>
    public sealed class FurnitureItemDef
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly string Category;
        public readonly int Cost;
        public readonly int FootprintW;
        public readonly int FootprintD;
        public readonly string ModelResource;
        public readonly FurnitureFunctionKind FunctionKind;
        public readonly int ContainerSlots;
        public readonly string ProductionProductId;

        public FurnitureItemDef(
            string id,
            string displayName,
            string category,
            int cost,
            int footprintW,
            int footprintD,
            string modelResource,
            FurnitureFunctionKind functionKind,
            int containerSlots,
            string productionProductId)
        {
            Id = id ?? "";
            DisplayName = displayName ?? "";
            Category = category ?? "Furniture";
            Cost = cost < 0 ? 0 : cost;
            FootprintW = footprintW < 1 ? 1 : footprintW;
            FootprintD = footprintD < 1 ? 1 : footprintD;
            ModelResource = modelResource ?? "";
            FunctionKind = functionKind;
            ContainerSlots = containerSlots < 0 ? 0 : containerSlots;
            ProductionProductId = productionProductId ?? "";
        }
    }

    /// <summary>Static catalog of placeable furniture, storage compartments, and scheme tools.</summary>
    public static class FurnitureCatalog
    {
        public const string MotelRoomSiteId = "__motel_room__";

        private static readonly FurnitureItemDef[] Items =
        {
            new FurnitureItemDef(
                "shelf_rack", "Storage Shelf", "Storage", 40, 1, 1,
                "Props/GrowRoom/Prop_Drying_Rack", FurnitureFunctionKind.Storage, 4, ""),
            new FurnitureItemDef(
                "storage_locker", "Storage Locker", "Storage", 75, 1, 1,
                "Props/Hands/Prop_Hands_StashLocker", FurnitureFunctionKind.Storage, 8, ""),
            new FurnitureItemDef(
                "bottle_crate", "Bottle Crate Rack", "Storage", 35, 1, 1,
                "Props/Bar/Prop_Bottle_Crate", FurnitureFunctionKind.Storage, 4, ""),
            new FurnitureItemDef(
                "grow_pot", "Bud Grow Pot", "Grow Tool", 60, 1, 1,
                "Props/GrowRoom/Prop_Planter_Tray_Bush", FurnitureFunctionKind.GrowPot, 0, ""),
            new FurnitureItemDef(
                "grow_tent", "Full Grow Tent", "Grow Tool", 180, 2, 2,
                "Props/Hands/Prop_Hands_GrowTent", FurnitureFunctionKind.GrowPot, 0, ""),
            new FurnitureItemDef(
                "brewer_vat", "Copper Brewer Vat", "Scheme Tool", 140, 1, 1,
                "Props/Hands/Prop_Hands_SoakVat", FurnitureFunctionKind.Brewer, 0, ""),
            new FurnitureItemDef(
                "chem_station", "Chemistry Station", "Scheme Tool", 220, 2, 1,
                "Props/Hands/Prop_Hands_ChemStation", FurnitureFunctionKind.SchemeTool, 0, ""),
            new FurnitureItemDef(
                "brick_press", "Brick Press", "Scheme Tool", 160, 1, 1,
                "Props/Hands/Prop_Hands_Press", FurnitureFunctionKind.SchemeTool, 0, "")
        };

        public static readonly IReadOnlyList<FurnitureItemDef> All = Array.AsReadOnly(Items);

        public static FurnitureItemDef Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Items.Length; i++)
            {
                if (string.Equals(Items[i].Id, id, StringComparison.Ordinal)) return Items[i];
            }
            return null;
        }
    }

    /// <summary>One carried stack of boxed furniture/tools in PlayerProgress.furnitureItems.</summary>
    [Serializable]
    public class FurnitureStock
    {
        public string furnitureId = "";
        public int count = 0;

        public FurnitureStock() { }

        public FurnitureStock(string furnitureId, int count)
        {
            this.furnitureId = furnitureId ?? "";
            this.count = count;
        }
    }

    /// <summary>One placed furniture/tool instance snapped onto a property's interior grid.</summary>
    [Serializable]
    public class PlacedFurniture
    {
        public string instanceId = "";
        public string furnitureId = "";
        public int gridX = 0;
        public int gridZ = 0;
        /// <summary>0..3 quarter-turns (0 = 0°, 1 = 90°, 2 = 180°, 3 = 270°).</summary>
        public int rotationSteps = 0;
        /// <summary>Optional bound ContainerState.id for Storage furniture (shelves, lockers, crates).</summary>
        public string containerId = "";
    }
}
