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

        [Test]
        public void BarCounterAndStorageUnits_PersistInWorldState_AndNormaliseCleanly()
        {
            BalanceConfig cfg = new BalanceConfig();
            WorldCatalog cat = new WorldCatalog();
            cat.cities.Add(new CityData { id = "ashford", displayName = "Ashford", unlockLevel = 1 });
            GameManager gm = new GameManager(cfg, cat, null);
            gm.NewGame();

            // Stock bottles on bar counter and verify count + FIFO take.
            Assert.IsTrue(gm.AddBarCounterBottle(new BottleStock("bourbon", new List<string> { "oak" }, 100, 3)));
            Assert.IsTrue(gm.AddBarCounterBottle(new BottleStock("bourbon", new List<string>(), 120, 2)));
            Assert.AreEqual(5, gm.BarCounterBottleCount);
            Assert.AreEqual(5, BottleStocks.Total(gm.State.player.barCounterBottles));

            // Create a storage locker stash + place a storage shelf with its own container.
            Assert.IsTrue(gm.TryCreateStash("ashford", StashKinds.Locker, out string stashId).success);
            StashState stash = gm.FindStash(stashId);
            Assert.IsNotNull(stash);
            Assert.IsFalse(string.IsNullOrEmpty(stash.containerId));
            ContainerState stashContainer = gm.FindContainer(stash.containerId);
            Assert.IsNotNull(stashContainer);
            Assert.IsTrue(ContainerRules.Add(stashContainer, new ItemStack { itemId = "bourbon", productId = "bourbon", quality = 1.0f, packageTier = PackageTiers.Loose, count = 4 }, cfg.itemStackLimit));

            Assert.IsTrue(gm.AddFurniture("shelf_rack", 1).success);
            Assert.IsTrue(gm.TryPlaceFurniture(FurnitureCatalog.MotelRoomSiteId, "shelf_rack", 0, 0, 0, 4, 5, out PlacedFurniture shelf).success);
            Assert.IsFalse(string.IsNullOrEmpty(shelf.containerId));
            ContainerState shelfContainer = gm.FindContainer(shelf.containerId);
            Assert.IsNotNull(shelfContainer);
            Assert.IsTrue(ContainerRules.Add(shelfContainer, new ItemStack { itemId = "bourbon", productId = "bourbon", ingredientIds = new List<string> { "oak" }, quality = 1.1f, packageTier = PackageTiers.Loose, count = 6 }, cfg.itemStackLimit));

            // Simulate migration/normalisation on load: all bar counter bottles + storage containers survive intact.
            SaveMigration.Migrate(gm.State);
            Assert.AreEqual(5, gm.BarCounterBottleCount);
            Assert.AreEqual(4, ContainerRules.CountUnits(gm.FindContainer(stash.containerId), "bourbon"));
            Assert.AreEqual(6, ContainerRules.CountUnits(gm.FindContainer(shelf.containerId), "bourbon"));

            Assert.IsTrue(gm.TryTakeBarCounterBottle(out BottleStock taken));
            Assert.IsNotNull(taken);
            Assert.AreEqual("bourbon", taken.productId);
            Assert.AreEqual(4, gm.BarCounterBottleCount);
        }

        [Test]
        public void WeeklyTribute_EscalatesEachWeek_AndContinuesUntilTributesToWin()
        {
            BalanceConfig cfg = new BalanceConfig();
            cfg.baseTribute = 1000;
            cfg.tributeWeeklyEscalation = 0.35f;
            cfg.tributesToWin = 8;

            WorldCatalog cat = new WorldCatalog();
            cat.cities.Add(new CityData { id = "ashford", displayName = "Ashford", unlockLevel = 1 });
            GameManager gm = new GameManager(cfg, cat, null);
            gm.NewGame();

            // Week 1: $1,000
            Assert.AreEqual(1000, TributeRules.Quota(gm.State, cfg, cat));

            // Pay Week 1 -> run stays InProgress (not Won yet!), Week 2 escalates to $1,350
            gm.AddCleanCash(5000);
            long due1 = TributeRules.NextDueTick(gm.State, cfg);
            Assert.AreEqual(TributeOutcome.Paid, TributeRules.ProcessIfDue(gm.State, cfg, due1, cat));
            Assert.AreEqual(1, gm.State.player.tributesPaid);
            Assert.AreEqual(RunOutcomes.InProgress, gm.State.player.runOutcome);
            Assert.AreEqual(1350, TributeRules.Quota(gm.State, cfg, cat));

            // Pay Week 2 -> still InProgress, Week 3 escalates to $1,700
            long due2 = TributeRules.NextDueTick(gm.State, cfg);
            Assert.AreEqual(TributeOutcome.Paid, TributeRules.ProcessIfDue(gm.State, cfg, due2, cat));
            Assert.AreEqual(2, gm.State.player.tributesPaid);
            Assert.AreEqual(RunOutcomes.InProgress, gm.State.player.runOutcome);
            Assert.AreEqual(1700, TributeRules.Quota(gm.State, cfg, cat));
        }

        [Test]
        public void F1CityGenerator_ProducesDeterministic_DifferentSizedCities()
        {
            float a1 = F1CityGenerator.SampleF1(12.5f, -34.2f, 40f, 12345);
            float a2 = F1CityGenerator.SampleF1(12.5f, -34.2f, 40f, 12345);
            Assert.AreEqual(a1, a2, 0.0001f);
            Assert.IsTrue(a1 >= 0f && a1 < 1.5f);

            GeneratedCityLayout small = F1CityGenerator.Generate("millport", 3);
            GeneratedCityLayout medium = F1CityGenerator.Generate("cedar_crest", 6);
            GeneratedCityLayout metro = F1CityGenerator.Generate("new_york", 8);

            Assert.IsTrue(small.buildings.Count > 20);
            Assert.IsTrue(medium.buildings.Count > small.buildings.Count);
            Assert.IsTrue(metro.buildings.Count > medium.buildings.Count);
            Assert.IsTrue(metro.totalWidth > small.totalWidth);
            Assert.IsTrue(metro.sizeSpec.maxStories > small.sizeSpec.maxStories);

            // Determinism check
            GeneratedCityLayout metro2 = F1CityGenerator.Generate("new_york", 8);
            Assert.AreEqual(metro.buildings.Count, metro2.buildings.Count);
            Assert.AreEqual(metro.buildings[0].height, metro2.buildings[0].height, 0.0001f);
        }

        [Test]
        public void F1CityGenerator_GeneratesMultiStreetNetwork_AndAllFiveLevelGatedDistricts()
        {
            string[] cityIds = { "red_mesa", "millport", "cedar_crest", "new_york" };
            int[] tiers = { 2, 3, 6, 8 };

            for (int c = 0; c < cityIds.Length; c++)
            {
                GeneratedCityLayout layout = F1CityGenerator.Generate(cityIds[c], tiers[c]);
                GeneratedCityLayout repeat = F1CityGenerator.Generate(cityIds[c], tiers[c]);

                // Multi-street network: multiple East-West avenues AND multiple North-South cross streets
                int ewCount = 0;
                int nsCount = 0;
                for (int r = 0; r < layout.roads.Count; r++)
                {
                    if (layout.roads[r].isEastWest) ewCount++;
                    else nsCount++;
                }
                Assert.IsTrue(ewCount >= 3, cityIds[c] + " should have at least 3 East-West avenues");
                Assert.IsTrue(nsCount >= 3, cityIds[c] + " should have at least 3 North-South cross streets");
                Assert.AreEqual(layout.roads.Count, repeat.roads.Count);

                // All 5 level-gated districts defined and populated with buildings
                Assert.AreEqual(5, layout.districts.Count);
                HashSet<int> levelsPresent = new HashSet<int>();
                for (int i = 0; i < layout.buildings.Count; i++)
                {
                    CityBuildingSpec b = layout.buildings[i];
                    Assert.IsTrue(b.districtUnlockLevel >= 1 && b.districtUnlockLevel <= 5, "districtUnlockLevel in 1..5");
                    Assert.IsFalse(string.IsNullOrEmpty(b.districtName), "districtName must be set");
                    levelsPresent.Add(b.districtUnlockLevel);

                    // Central Town Square Plaza (|gx|<=1 && |gz|<=1) stays open
                    float distFromPlazaCenter = System.Math.Max(System.Math.Abs(b.worldX), System.Math.Abs(b.worldZ));
                    Assert.IsTrue(distFromPlazaCenter > layout.sizeSpec.lotSize * 1.1f, "plaza center must stay open");
                }

                for (int lv = 1; lv <= 5; lv++)
                {
                    Assert.IsTrue(levelsPresent.Contains(lv), cityIds[c] + " missing buildings for district unlock level " + lv);
                    Assert.AreEqual(lv, layout.districts[lv - 1].unlockLevel);
                    Assert.IsTrue(layout.districts[lv - 1].buildingCount > 0, cityIds[c] + " district " + lv + " buildingCount > 0");
                }

                // Determinism of building district tags
                Assert.AreEqual(layout.buildings.Count, repeat.buildings.Count);
                for (int i = 0; i < layout.buildings.Count; i++)
                {
                    Assert.AreEqual(layout.buildings[i].districtUnlockLevel, repeat.buildings[i].districtUnlockLevel);
                    Assert.AreEqual(layout.buildings[i].districtName, repeat.buildings[i].districtName);
                }
            }
        }
    }
}
