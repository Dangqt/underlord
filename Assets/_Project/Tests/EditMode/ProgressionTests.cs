using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    [TestFixture]
    public class ProgressionTests
    {
        private BalanceConfig _cfg;

        [SetUp]
        public void SetUp()
        {
            _cfg = Slice.NewConfig();
        }

        [Test]
        public void XpThresholds_MapToLevels1To8()
        {
            Assert.AreEqual(0, ProgressionSystem.XpThresholdForLevel(1, _cfg));
            Assert.AreEqual(100, ProgressionSystem.XpThresholdForLevel(2, _cfg));
            Assert.AreEqual(300, ProgressionSystem.XpThresholdForLevel(3, _cfg));
            Assert.AreEqual(600, ProgressionSystem.XpThresholdForLevel(4, _cfg));
            Assert.AreEqual(1000, ProgressionSystem.XpThresholdForLevel(5, _cfg));
            Assert.AreEqual(1600, ProgressionSystem.XpThresholdForLevel(6, _cfg));
            Assert.AreEqual(2200, ProgressionSystem.XpThresholdForLevel(7, _cfg));
            Assert.AreEqual(2700, ProgressionSystem.XpThresholdForLevel(8, _cfg));
            Assert.AreEqual(-1, ProgressionSystem.XpThresholdForLevel(9, _cfg));
            Assert.AreEqual(8, ProgressionSystem.MaxLevel(_cfg));

            Assert.AreEqual(1, ProgressionSystem.LevelForXp(0, _cfg));
            Assert.AreEqual(1, ProgressionSystem.LevelForXp(99, _cfg));
            Assert.AreEqual(2, ProgressionSystem.LevelForXp(100, _cfg));
            Assert.AreEqual(2, ProgressionSystem.LevelForXp(299, _cfg));
            Assert.AreEqual(3, ProgressionSystem.LevelForXp(300, _cfg));
            Assert.AreEqual(3, ProgressionSystem.LevelForXp(599, _cfg));
            Assert.AreEqual(4, ProgressionSystem.LevelForXp(600, _cfg));
            Assert.AreEqual(4, ProgressionSystem.LevelForXp(999, _cfg));
            Assert.AreEqual(5, ProgressionSystem.LevelForXp(1000, _cfg));
            Assert.AreEqual(5, ProgressionSystem.LevelForXp(1599, _cfg));
            Assert.AreEqual(6, ProgressionSystem.LevelForXp(1600, _cfg));
            Assert.AreEqual(7, ProgressionSystem.LevelForXp(2200, _cfg));
            Assert.AreEqual(8, ProgressionSystem.LevelForXp(2700, _cfg));
            Assert.AreEqual(8, ProgressionSystem.LevelForXp(99999, _cfg));
        }

        [Test]
        public void XpToNextLevel_AndProgressInsideLevel()
        {
            Assert.AreEqual(100, ProgressionSystem.XpToNextLevel(0, _cfg));
            Assert.AreEqual(1, ProgressionSystem.XpToNextLevel(99, _cfg));
            Assert.AreEqual(200, ProgressionSystem.XpToNextLevel(100, _cfg));
            Assert.AreEqual(50, ProgressionSystem.XpToNextLevel(950, _cfg));
            Assert.AreEqual(600, ProgressionSystem.XpToNextLevel(1000, _cfg));
            Assert.AreEqual(0, ProgressionSystem.XpToNextLevel(2700, _cfg));
            Assert.IsTrue(ProgressionSystem.IsMaxLevel(2700, _cfg));
            Assert.IsFalse(ProgressionSystem.IsMaxLevel(2699, _cfg));
            Assert.IsFalse(ProgressionSystem.IsMaxLevel(1000, _cfg));
            Assert.AreEqual(25, ProgressionSystem.XpIntoLevel(125, _cfg));
        }

        [Test]
        public void XpAwards_MatchPlan()
        {
            Assert.AreEqual(5, _cfg.xpFirstSaleNewRecipe);
            Assert.AreEqual(1, _cfg.xpPerSale);
            Assert.AreEqual(20, _cfg.xpBusinessTakeover);
            Assert.AreEqual(100, _cfg.xpFirstCityCapture);
            Assert.AreEqual(50, _cfg.xpTributeHit);
        }

        [Test]
        public void AwardXp_AddsXpAndRecomputesLevel()
        {
            PlayerProgress p = new PlayerProgress { level = 1, xp = 0 };
            bool leveledUp;
            int level = ProgressionSystem.AwardXp(p, 99, _cfg, out leveledUp);
            Assert.AreEqual(1, level);
            Assert.AreEqual(99, p.xp);
            Assert.IsFalse(leveledUp);

            level = ProgressionSystem.AwardXp(p, 1, _cfg, out leveledUp);
            Assert.AreEqual(2, level);
            Assert.AreEqual(100, p.xp);
            Assert.AreEqual(2, p.level);
            Assert.IsTrue(leveledUp);

            level = ProgressionSystem.AwardXp(p, 900, _cfg, out leveledUp);
            Assert.AreEqual(5, level);
            Assert.IsTrue(leveledUp);

            level = ProgressionSystem.AwardXp(p, 500, _cfg, out leveledUp);
            Assert.AreEqual(5, level);
            Assert.IsFalse(leveledUp);

            level = ProgressionSystem.AwardXp(p, 100, _cfg, out leveledUp); // 1600 -> level 6
            Assert.AreEqual(6, level);
            Assert.IsTrue(leveledUp);
        }

        [Test]
        public void CityUnlock_IsDrivenByCityDataUnlockLevel()
        {
            WorldCatalog catalog = Slice.BuildCatalog();
            CityData ashford = catalog.FindCity(Slice.Ashford);
            CityData cityB = catalog.FindCity(Slice.CityB);

            Assert.IsTrue(ProgressionSystem.IsCityUnlocked(ashford, 1));
            Assert.IsFalse(ProgressionSystem.IsCityUnlocked(cityB, 1));
            Assert.IsTrue(ProgressionSystem.IsCityUnlocked(cityB, 2));

            List<CityData> atLevel1 = ProgressionSystem.UnlockedCities(catalog, 1);
            Assert.AreEqual(1, atLevel1.Count);
            Assert.AreEqual(Slice.Ashford, atLevel1[0].id);

            List<CityData> atLevel2 = ProgressionSystem.UnlockedCities(catalog, 2);
            Assert.AreEqual(2, atLevel2.Count);
        }

        [Test]
        public void NoHardcodedCityInProgression_CustomUnlockLevelsWork()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.levelXpThresholds = new List<int> { 0, 10 };
            Assert.AreEqual(2, ProgressionSystem.MaxLevel(cfg));
            Assert.AreEqual(1, ProgressionSystem.LevelForXp(9, cfg));
            Assert.AreEqual(2, ProgressionSystem.LevelForXp(10, cfg));
            Assert.AreEqual(2, ProgressionSystem.LevelForXp(5000, cfg));

            WorldCatalog catalog = new WorldCatalog();
            catalog.cities.Add(new CityData { id = "alpha", unlockLevel = 1 });
            catalog.cities.Add(new CityData { id = "beta", unlockLevel = 3 });
            Assert.AreEqual(1, ProgressionSystem.UnlockedCities(catalog, 2).Count);
            Assert.AreEqual(2, ProgressionSystem.UnlockedCities(catalog, 3).Count);
        }

        [Test]
        public void GameManager_AddXp_RaisesXpAndLevelUpEvents()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                rec.StateReplacedCount = 0;
                rec.XpCount = 0;
                rec.LevelUpCount = 0;

                gm.AddXp(100);
                Assert.AreEqual(100, gm.State.player.xp);
                Assert.AreEqual(2, gm.State.player.level);
                Assert.AreEqual(1, rec.XpCount);
                Assert.AreEqual(1, rec.LevelUpCount);
                Assert.AreEqual(2, rec.LastLevel);

                gm.AddXp(0);
                Assert.AreEqual(1, rec.XpCount); // no change, no event
            }
        }
    }
}
