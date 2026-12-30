using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    [TestFixture]
    public class GrandTownPlanTests
    {
        private static GrandTownLayout Make() { return GrandTownPlan.Build("ashford", 1234); }

        [Test]
        public void Deterministic()
        {
            GrandTownLayout a = Make();
            GrandTownLayout b = Make();
            Assert.AreEqual(a.buildings.Count, b.buildings.Count);
            for (int i = 0; i < a.buildings.Count; i++)
            {
                Assert.AreEqual(a.buildings[i].rect.minX, b.buildings[i].rect.minX);
                Assert.AreEqual(a.buildings[i].stories, b.buildings[i].stories);
                Assert.AreEqual(a.buildings[i].colorVariant, b.buildings[i].colorVariant);
            }
            Assert.Greater(a.buildings.Count, 100);
        }

        [Test]
        public void SevenSchemeLots_BigEnough_AndUnique()
        {
            GrandTownLayout L = Make();
            Assert.AreEqual(7, L.schemeLots.Count);
            List<string> ids = new List<string>();
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                SchemeLotSpec s = L.schemeLots[i];
                Assert.IsFalse(ids.Contains(s.id));
                ids.Add(s.id);
                Assert.IsTrue(System.Math.Min(s.rect.Width, s.rect.Depth) >= 14f);
                Assert.IsTrue(System.Math.Max(s.rect.Width, s.rect.Depth) >= 18f);
                Assert.IsTrue(s.unlockLevel >= 1 && s.unlockLevel <= 5);
                Assert.AreSame(s, L.LotById(s.id));
                Assert.GreaterOrEqual(s.districtIndex, 0);
                Assert.GreaterOrEqual(s.unlockLevel, L.districts[s.districtIndex].unlockLevel);
            }
        }

        [Test]
        public void NoOverlaps()
        {
            GrandTownLayout L = Make();
            for (int i = 0; i < L.streets.Count; i++)
                Assert.IsFalse(L.streets[i].rect.Overlaps(L.authoredBlock, -0.01f), L.streets[i].name + " enters authored block");
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                TownRect r = L.schemeLots[i].rect;
                Assert.IsFalse(r.Overlaps(L.authoredBlock, 0f));
                for (int s = 0; s < L.streets.Count; s++) Assert.IsFalse(r.Overlaps(L.streets[s].rect, 0f), L.schemeLots[i].id + " on " + L.streets[s].name);
                for (int p = 0; p < L.places.Count; p++) Assert.IsFalse(r.Overlaps(L.places[p].rect, 0f), L.schemeLots[i].id + " on " + L.places[p].id);
                for (int j = i + 1; j < L.schemeLots.Count; j++) Assert.IsFalse(r.Overlaps(L.schemeLots[j].rect, 0f));
            }
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownRect r = L.buildings[i].rect;
                Assert.IsFalse(r.Overlaps(L.authoredBlock, 0f));
                for (int s = 0; s < L.streets.Count; s++) Assert.IsFalse(r.Overlaps(L.streets[s].rect, 0f));
                for (int p = 0; p < L.places.Count; p++) Assert.IsFalse(r.Overlaps(L.places[p].rect, 0f));
                for (int k = 0; k < L.schemeLots.Count; k++) Assert.IsFalse(r.Overlaps(L.schemeLots[k].rect, 0f));
                for (int j = i + 1; j < L.buildings.Count; j++) Assert.IsFalse(r.Overlaps(L.buildings[j].rect, 0f));
            }
        }

        [Test]
        public void LevelsOneToSix_Covered_AndUnlockGate()
        {
            GrandTownLayout L = Make();
            for (int lvl = 1; lvl <= 6; lvl++)
            {
                bool found = false;
                for (int i = 0; i < L.districts.Count; i++) found |= L.districts[i].unlockLevel == lvl;
                Assert.IsTrue(found, "no district at level " + lvl);
            }
            Assert.GreaterOrEqual(L.districts.Count, 5);
            Assert.AreEqual(0, L.DistrictAtPoint(60f, 30f));
            Assert.IsTrue(L.IsUnlocked(0, 1));
            Assert.IsFalse(L.IsUnlocked(6, 5));
            Assert.IsTrue(L.IsUnlocked(6, 6));
        }

        [Test]
        public void AllSchemeLotsReachableFromMainStAtTheirLevel()
        {
            GrandTownLayout L = Make();
            for (int i = 0; i < L.schemeLots.Count; i++)
                Assert.IsTrue(L.IsLotReachable(L.schemeLots[i], L.schemeLots[i].unlockLevel), L.schemeLots[i].id);
            Assert.IsNotNull(L.StreetByName("Main St West"));
            Assert.IsNotNull(L.StreetByName("Main St East"));
        }
    }
}
