using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Tests.EditMode
{
    public class PropertyGridTests
    {
        [Test]
        public void PropertyGridRules_FootprintRotation_Bounds_And_Overlap()
        {
            PropertyGridRules.EffectiveFootprint(2, 1, 0, out int w0, out int d0);
            Assert.AreEqual(2, w0);
            Assert.AreEqual(1, d0);

            PropertyGridRules.EffectiveFootprint(2, 1, 1, out int w1, out int d1);
            Assert.AreEqual(1, w1);
            Assert.AreEqual(2, d1);

            Assert.IsTrue(PropertyGridRules.InBounds(0, 0, 2, 1, 4, 5));
            Assert.IsFalse(PropertyGridRules.InBounds(3, 0, 2, 1, 4, 5));
            Assert.IsTrue(PropertyGridRules.Overlaps(1, 1, 2, 2, 2, 2, 1, 1));
            Assert.IsFalse(PropertyGridRules.Overlaps(0, 0, 1, 1, 1, 0, 1, 1));
        }

        [Test]
        public void GameManager_BuyPlacePickup_Furniture_PersistsInState()
        {
            BalanceConfig cfg = new BalanceConfig();
            WorldCatalog cat = new WorldCatalog();
            cat.cities.Add(new CityData { id = "ashford", displayName = "Ashford", unlockLevel = 1 });
            GameManager gm = new GameManager(cfg, cat, null);
            gm.NewGame();

            Assert.IsTrue(gm.IsSiteBuildable(FurnitureCatalog.MotelRoomSiteId));
            Assert.AreEqual(0, gm.GetFurnitureCount("shelf_rack"));

            CoreResult add = gm.AddFurniture("shelf_rack", 2);
            Assert.IsTrue(add.success);
            Assert.AreEqual(2, gm.GetFurnitureCount("shelf_rack"));

            CoreResult place1 = gm.TryPlaceFurniture(FurnitureCatalog.MotelRoomSiteId, "shelf_rack", 1, 2, 0, 4, 5, out PlacedFurniture p1);
            Assert.IsTrue(place1.success, place1.error);
            Assert.IsNotNull(p1);
            Assert.AreEqual(1, gm.GetFurnitureCount("shelf_rack"));
            Assert.IsFalse(string.IsNullOrEmpty(p1.containerId), "storage furniture creates a backing container");

            // Same tile should be rejected as occupied.
            CoreResult overlap = gm.TryPlaceFurniture(FurnitureCatalog.MotelRoomSiteId, "shelf_rack", 1, 2, 0, 4, 5, out PlacedFurniture _);
            Assert.IsFalse(overlap.success);

            // Picking up returns item to inventory.
            CoreResult pickup = gm.TryPickupFurniture(FurnitureCatalog.MotelRoomSiteId, p1.instanceId);
            Assert.IsTrue(pickup.success, pickup.error);
            Assert.AreEqual(2, gm.GetFurnitureCount("shelf_rack"));
            Assert.AreEqual(0, gm.GetPlacedFurnitureList(FurnitureCatalog.MotelRoomSiteId).Count);
        }
    }
}
