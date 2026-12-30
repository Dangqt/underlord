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
            // The old authored block (0..120 x 0..60) is DISSOLVED in the rework: streets cross it and its
            // authored buildings are relocated into the reserved reworkSites. Plan geometry must not overlap
            // itself nor any rework site.
            GrandTownLayout L = Make();
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                TownRect r = L.schemeLots[i].rect;
                for (int s = 0; s < L.streets.Count; s++) Assert.IsFalse(r.Overlaps(L.streets[s].rect, 0f), L.schemeLots[i].id + " on " + L.streets[s].name);
                for (int p = 0; p < L.places.Count; p++) Assert.IsFalse(r.Overlaps(L.places[p].rect, 0f), L.schemeLots[i].id + " on " + L.places[p].id);
                for (int j = i + 1; j < L.schemeLots.Count; j++) Assert.IsFalse(r.Overlaps(L.schemeLots[j].rect, 0f));
                for (int w = 0; w < L.reworkSites.Count; w++) Assert.IsFalse(r.Overlaps(L.reworkSites[w].rect, 0f), L.schemeLots[i].id + " on rework " + L.reworkSites[w].id);
            }
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownRect r = L.buildings[i].rect;
                for (int s = 0; s < L.streets.Count; s++) Assert.IsFalse(r.Overlaps(L.streets[s].rect, 0f));
                for (int p = 0; p < L.places.Count; p++) Assert.IsFalse(r.Overlaps(L.places[p].rect, 0f));
                for (int k = 0; k < L.schemeLots.Count; k++) Assert.IsFalse(r.Overlaps(L.schemeLots[k].rect, 0f));
                for (int w = 0; w < L.reworkSites.Count; w++) Assert.IsFalse(r.Overlaps(L.reworkSites[w].rect, 1f), "building inside rework site " + L.reworkSites[w].id);
                for (int j = i + 1; j < L.buildings.Count; j++) Assert.IsFalse(r.Overlaps(L.buildings[j].rect, 0f));
            }
        }

        [Test]
        public void ReworkSites_AreReserved_FromStreetsAndPlaces()
        {
            GrandTownLayout L = Make();
            Assert.AreEqual(5, L.reworkSites.Count);
            for (int w = 0; w < L.reworkSites.Count; w++)
            {
                TownRect r = L.reworkSites[w].rect;
                Assert.IsTrue(r.minX >= L.worldBounds.minX && r.maxX <= L.worldBounds.maxX && r.minZ >= L.worldBounds.minZ && r.maxZ <= L.worldBounds.maxZ, L.reworkSites[w].id + " inside world bounds");
                for (int s = 0; s < L.streets.Count; s++) Assert.IsFalse(r.Overlaps(L.streets[s].rect, 0f), L.reworkSites[w].id + " overlaps street " + L.streets[s].name);
                for (int p = 0; p < L.places.Count; p++) Assert.IsFalse(r.Overlaps(L.places[p].rect, 0f), L.reworkSites[w].id + " overlaps place " + L.places[p].id);
                for (int k = w + 1; k < L.reworkSites.Count; k++) Assert.IsFalse(r.Overlaps(L.reworkSites[k].rect, 0f), L.reworkSites[w].id + " overlaps " + L.reworkSites[k].id);
            }
            // the five reserved footprints (spec: docs/team/ashford-rework-spec.md)
            Assert.AreEqual(60f, Site(L, "motel").minX, 1e-3f);
            Assert.AreEqual(-7.5f, Site(L, "motel").minZ, 1e-3f);
            Assert.AreEqual(112f, Site(L, "motel").maxX, 1e-3f);
            Assert.AreEqual(13.5f, Site(L, "motel").maxZ, 1e-3f);
            Assert.AreEqual(8f, Site(L, "row_a").minX, 1e-3f);
            Assert.AreEqual(37f, Site(L, "row_a").minZ, 1e-3f);
            Assert.AreEqual(65f, Site(L, "row_a").maxX, 1e-3f);
            Assert.AreEqual(59.5f, Site(L, "row_a").maxZ, 1e-3f);
            Assert.AreEqual(8f, Site(L, "carwash").minX, 1e-3f);
            Assert.AreEqual(37f, Site(L, "carwash").maxX, 1e-3f);
            Assert.AreEqual(39f, Site(L, "kiosks").minX, 1e-3f);
            Assert.AreEqual(65f, Site(L, "kiosks").maxX, 1e-3f);
            Assert.AreEqual(69f, Site(L, "shroom").minX, 1e-3f);
            Assert.AreEqual(77f, Site(L, "shroom").maxX, 1e-3f);
        }

        private static TownRect Site(GrandTownLayout L, string id)
        {
            for (int i = 0; i < L.reworkSites.Count; i++) if (L.reworkSites[i].id == id) return L.reworkSites[i].rect;
            Assert.Fail("missing rework site " + id);
            return new TownRect();
        }

        [Test]
        public void NewCoreStreets_CrossTheDissolvedOldBlock()
        {
            GrandTownLayout L = Make();
            StreetSpec mainCentre = L.StreetByName("Main St");
            Assert.IsNotNull(mainCentre);
            Assert.IsTrue(mainCentre.eastWest);
            Assert.AreEqual(30f, mainCentre.centerCoord, 1e-3f);
            Assert.AreEqual(0f, mainCentre.rect.minX, 1e-3f);
            Assert.AreEqual(120f, mainCentre.rect.maxX, 1e-3f);
            Assert.AreEqual(12f, mainCentre.width, 1e-3f);
            Assert.AreEqual(L.StreetByName("Main St West").rect.maxX, mainCentre.rect.minX, 1e-3f, "Main St abuts Main St West at x=0");
            Assert.AreEqual(L.StreetByName("Main St East").rect.minX, mainCentre.rect.maxX, 1e-3f, "Main St abuts Main St East at x=120");
            Assert.IsNotNull(L.StreetByName("Old Town South"));
            Assert.IsNotNull(L.StreetByName("Old Town North"));
            Assert.IsNotNull(L.StreetByName("Old Town West"));
            Assert.IsNotNull(L.StreetByName("East Street"));
            Assert.AreEqual(34, L.streets.Count);
            Assert.AreEqual(126, L.buildings.Count);
            Assert.AreEqual(19, L.landmarks.Count);
            // motel_row gate moved out of the East Street crossroads
            DistrictSpec motel = L.districts[2];
            Assert.AreEqual("motel_row", motel.id);
            Assert.AreEqual(140f, motel.gateX, 1e-3f);
            Assert.AreEqual(30f, motel.gateZ, 1e-3f);
            Assert.AreEqual(30f, L.StreetByName("Main St East").centerCoord, 1e-3f);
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
