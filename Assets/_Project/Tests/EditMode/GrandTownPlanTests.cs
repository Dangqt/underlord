using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    // v5 contract tests for the Ashford Grand Town plan (docs/team/ashford-layout-v3.md plus the
    // compact v4 pass in docs/team/ashford-compact-v4.md and the v5 pass in
    // docs/team/ashford-compact-v5-lod-nav.md §A): regular 30-street grid with narrower asphalt
    // widths (7 m Main St family, 6 m South/North St + the 3 core avenues, 7.5 m for the eight
    // wide avenues/boulevards, 6.5 m for the other 14 streets) and unchanged centre lines, 1.6 m
    // lot / corner clearance, Main St gameplay clusters reserved as reworkSites (v5 rects),
    // re-placed places and scheme lots, frontage + back-fill filler rows only (no infill pass),
    // party-wall rows with no 0.1-2.4 m gaps, a handful of large (12 x 12 m) core pocket courts
    // (cap 6), calm archetype runs per frontage, dense v5 counts (560..760 lots).
    [TestFixture]
    public class GrandTownPlanTests
    {
        private static GrandTownLayout Make() { return GrandTownPlan.Build("ashford", 1234); }

        // v5 compact layout constants (docs/team/ashford-compact-v5-lod-nav.md §A): lot front wall
        // 1.6 m from the asphalt edge (0.1 m behind the 1.5 m sidewalk), corner clearance 1.6 m.
        private const float StreetClearance = 1.6f;
        private const float CornerClearance = 1.6f;

        private const int MinBuildings = 560;
        private const int MaxBuildings = 760;
        private const int MinHouses = 140;
        private const int MinPockets = 4;
        private const int MaxPockets = 6;

        private static readonly string[] RemovedStreets =
        {
            "Old Town South", "Old Town North", "Old Town West", "East Street", "Founders Spur Ave",
            "Lane A West", "Lane A East", "Lane B West", "Lane B East"
        };

        private static readonly string[] KeptStreets =
        {
            "Main St West", "Main St", "Main St East", "Hillside Road", "Foundry Road", "Bayfront Boulevard",
            "Waterfront Drive", "Foundry Spine", "Commerce Row", "Motel Strip", "Foundry Crossing",
            "Hillside Crescent", "Skyline Avenue", "Pier Road", "Hillside Way", "Dock Avenue",
            "Downtown Avenue", "Hillside Spine", "Cannery Road", "Motel Row Avenue", "Tower Avenue",
            "Foundry Avenue", "Skyline East Avenue", "Smelter Street", "Exchange Street"
        };

        private static readonly string[] AddedStreets =
        {
            "South Street", "North Street", "Founders Avenue", "Center Street", "East Avenue"
        };

        [Test]
        public void Deterministic()
        {
            GrandTownLayout a = Make();
            GrandTownLayout b = Make();
            Assert.AreEqual(a.buildings.Count, b.buildings.Count);
            Assert.GreaterOrEqual(a.buildings.Count, MinBuildings, "v3 plan lot floor");
            Assert.LessOrEqual(a.buildings.Count, MaxBuildings, "v3 plan lot cap");
            for (int i = 0; i < a.buildings.Count; i++)
            {
                TownBuildingLot x = a.buildings[i], y = b.buildings[i];
                Assert.AreEqual(x.rect.minX, y.rect.minX);
                Assert.AreEqual(x.rect.minZ, y.rect.minZ);
                Assert.AreEqual(x.rect.maxX, y.rect.maxX);
                Assert.AreEqual(x.rect.maxZ, y.rect.maxZ);
                Assert.AreEqual(x.stories, y.stories);
                Assert.AreEqual(x.height, y.height);
                Assert.AreEqual(x.colorVariant, y.colorVariant);
                Assert.AreEqual(x.kind, y.kind);
                Assert.AreEqual(x.houseKey, y.houseKey);
                Assert.AreEqual(x.rowIndex, y.rowIndex);
                Assert.AreEqual(x.themeId, y.themeId);
                Assert.AreEqual(x.districtIndex, y.districtIndex);
                Assert.AreEqual(x.unlockLevel, y.unlockLevel);
                Assert.AreEqual(x.yaw, y.yaw);
                Assert.AreEqual(x.hasNeon, y.hasNeon);
                Assert.AreEqual(x.f1Value, y.f1Value);
                Assert.AreEqual(x.isInfill, y.isInfill, "isInfill deterministic");
            }
            // pocket lots are deterministic too (core block courts)
            Assert.AreEqual(a.pocketLots.Count, b.pocketLots.Count);
            Assert.GreaterOrEqual(a.pocketLots.Count, MinPockets, "at least 4 pocket lots (v5 target 4..6, cap 6)");
            Assert.LessOrEqual(a.pocketLots.Count, MaxPockets, "at most 6 pocket lots (v5 PocketReserveCap 6)");
            for (int i = 0; i < a.pocketLots.Count; i++)
            {
                TownPocketSpec x = a.pocketLots[i], y = b.pocketLots[i];
                Assert.AreEqual(x.kind, y.kind);
                Assert.AreEqual(x.rect.minX, y.rect.minX);
                Assert.AreEqual(x.rect.minZ, y.rect.minZ);
                Assert.AreEqual(x.rect.maxX, y.rect.maxX);
                Assert.AreEqual(x.rect.maxZ, y.rect.maxZ);
            }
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
                Assert.IsNotNull(L.StreetByName(s.streetName), s.id + " names a real street");
            }
        }

        [Test]
        public void NoOverlaps()
        {
            // The old authored block (0..120 x 0..60) is DISSOLVED in the rework: streets cross it and its
            // authored buildings are relocated into the reserved reworkSites. Plan geometry must not overlap
            // itself nor any rework site.
            GrandTownLayout L = Make();
            // Streets may only meet at perpendicular crossings: no two parallel streets overlap.
            for (int i = 0; i < L.streets.Count; i++)
            {
                for (int j = i + 1; j < L.streets.Count; j++)
                {
                    StreetSpec a = L.streets[i], b = L.streets[j];
                    if (a.rect.Overlaps(b.rect, 0f))
                        Assert.AreNotEqual(a.eastWest, b.eastWest, "streets " + a.name + " and " + b.name + " overlap without crossing");
                }
            }
            // Plazas and parks stay off the streets and off each other (the bay water and the pier
            // inside it are the only intentional place/place + place/street overlaps).
            for (int i = 0; i < L.places.Count; i++)
            {
                TownPlaceSpec p = L.places[i];
                if (p.kind == PlaceKind.Plaza || p.kind == PlaceKind.Park)
                {
                    for (int s = 0; s < L.streets.Count; s++)
                        Assert.IsFalse(p.rect.Overlaps(L.streets[s].rect, 0f), p.id + " on street " + L.streets[s].name);
                    for (int j = i + 1; j < L.places.Count; j++)
                        Assert.IsFalse(p.rect.Overlaps(L.places[j].rect, 0f), p.id + " overlaps place " + L.places[j].id);
                    for (int w = 0; w < L.reworkSites.Count; w++)
                        Assert.IsFalse(p.rect.Overlaps(L.reworkSites[w].rect, 0f), p.id + " on rework " + L.reworkSites[w].id);
                }
            }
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
                Assert.IsTrue(r.minX >= L.worldBounds.minX && r.maxX <= L.worldBounds.maxX && r.minZ >= L.worldBounds.minZ && r.maxZ <= L.worldBounds.maxZ,
                    "building " + i + " inside world bounds");
                for (int s = 0; s < L.streets.Count; s++) Assert.IsFalse(r.Overlaps(L.streets[s].rect, StreetClearance - 0.01f), "building " + i + " on street " + L.streets[s].name + " (1.6 m clearance)");
                for (int p = 0; p < L.places.Count; p++) Assert.IsFalse(r.Overlaps(L.places[p].rect, 0f), "building " + i + " on place " + L.places[p].id);
                for (int k = 0; k < L.schemeLots.Count; k++) Assert.IsFalse(r.Overlaps(L.schemeLots[k].rect, 0f), "building " + i + " on scheme lot " + L.schemeLots[k].id);
                for (int w = 0; w < L.reworkSites.Count; w++) Assert.IsFalse(r.Overlaps(L.reworkSites[w].rect, 1f), "building inside rework site " + L.reworkSites[w].id);
                for (int j = i + 1; j < L.buildings.Count; j++) Assert.IsFalse(r.Overlaps(L.buildings[j].rect, 0f), "buildings " + i + " and " + j + " overlap");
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
                for (int k = 0; k < L.schemeLots.Count; k++) Assert.IsFalse(r.Overlaps(L.schemeLots[k].rect, 0f), L.reworkSites[w].id + " overlaps " + L.schemeLots[k].id);
                // (the spec rects let the carwash and kiosk strips touch/overlap by 1 m at x 83..84; both
                // stay clear of the streets, and plan lots keep the 1 m rework margin around both)
            }
            // the five reserved footprints (v5 spec: docs/team/ashford-compact-v5-lod-nav.md §A)
            AssertRect(Site(L, "row_a"), -20f, 4f, 38f, 26f, "row_a");
            AssertRect(Site(L, "carwash"), 53f, 9.5f, 84f, 26f, "carwash");
            AssertRect(Site(L, "kiosks"), 83f, 16.5f, 109f, 25.5f, "kiosks");
            AssertRect(Site(L, "motel"), -21f, 34f, 31f, 56.5f, "motel");
            AssertRect(Site(L, "shroom"), 27f, 83.5f, 34.5f, 91f, "shroom");
            // v5: every rework rect keeps at least 0.5 m clear of every street rect.
            for (int w = 0; w < L.reworkSites.Count; w++)
                for (int s = 0; s < L.streets.Count; s++)
                    Assert.IsFalse(L.reworkSites[w].rect.Overlaps(L.streets[s].rect, 0.49f), L.reworkSites[w].id + " within 0.5 m of " + L.streets[s].name);
            // every rework site sits in Old Town (district 0)
            for (int w = 0; w < L.reworkSites.Count; w++)
                Assert.AreEqual(0, L.DistrictAtPoint(L.reworkSites[w].rect.CenterX, L.reworkSites[w].rect.CenterZ), L.reworkSites[w].id + " in Old Town");
        }

        private static TownRect Site(GrandTownLayout L, string id)
        {
            for (int i = 0; i < L.reworkSites.Count; i++) if (L.reworkSites[i].id == id) return L.reworkSites[i].rect;
            Assert.Fail("missing rework site " + id);
            return new TownRect();
        }

        private static void AssertRect(TownRect r, float minX, float minZ, float maxX, float maxZ, string what)
        {
            Assert.AreEqual(minX, r.minX, 1e-3f, what + " minX");
            Assert.AreEqual(minZ, r.minZ, 1e-3f, what + " minZ");
            Assert.AreEqual(maxX, r.maxX, 1e-3f, what + " maxX");
            Assert.AreEqual(maxZ, r.maxZ, 1e-3f, what + " maxZ");
        }

        private static void AssertStreet(GrandTownLayout L, string name, bool ew, float center, float from, float to, float width, int level)
        {
            StreetSpec s = L.StreetByName(name);
            Assert.IsNotNull(s, "street " + name);
            Assert.AreEqual(ew, s.eastWest, name + " axis");
            Assert.AreEqual(center, s.centerCoord, 1e-3f, name + " center line");
            Assert.AreEqual(from, s.from, 1e-3f, name + " from");
            Assert.AreEqual(to, s.to, 1e-3f, name + " to");
            Assert.AreEqual(width, s.width, 1e-3f, name + " width");
            Assert.AreEqual(level, s.unlockLevel, name + " unlock level");
            Assert.GreaterOrEqual(s.districtIndex, 0, name + " district");
            if (ew) AssertRect(s.rect, from, center - width * 0.5f, to, center + width * 0.5f, name);
            else AssertRect(s.rect, center - width * 0.5f, from, center + width * 0.5f, to, name);
        }

        [Test]
        public void V3StreetGrid_Has30Streets_NewCoreStreetsCross_OldCoreStreetsRemoved()
        {
            GrandTownLayout L = Make();
            StreetSpec mainCentre = L.StreetByName("Main St");
            Assert.IsNotNull(mainCentre);
            Assert.IsTrue(mainCentre.eastWest);
            Assert.AreEqual(30f, mainCentre.centerCoord, 1e-3f);
            Assert.AreEqual(0f, mainCentre.rect.minX, 1e-3f);
            Assert.AreEqual(120f, mainCentre.rect.maxX, 1e-3f);
            Assert.AreEqual(7f, mainCentre.width, 1e-3f);
            AssertRect(mainCentre.rect, 0f, 26.5f, 120f, 33.5f, "Main St");
            Assert.AreEqual(1, mainCentre.unlockLevel);
            Assert.AreEqual(L.StreetByName("Main St West").rect.maxX, mainCentre.rect.minX, 1e-3f, "Main St abuts Main St West at x=0");
            Assert.AreEqual(L.StreetByName("Main St East").rect.minX, mainCentre.rect.maxX, 1e-3f, "Main St abuts Main St East at x=120");
            AssertStreet(L, "Main St West", true, 30f, -100f, 0f, 7f, 1);
            AssertStreet(L, "Main St", true, 30f, 0f, 120f, 7f, 1);
            AssertStreet(L, "Main St East", true, 30f, 120f, 250f, 7f, 2);

            // the 9 old core streets are gone
            for (int i = 0; i < RemovedStreets.Length; i++)
                Assert.IsNull(L.StreetByName(RemovedStreets[i]), "removed street still present: " + RemovedStreets[i]);

            // the 25 kept streets are unchanged
            for (int i = 0; i < KeptStreets.Length; i++)
                Assert.IsNotNull(L.StreetByName(KeptStreets[i]), "kept street missing: " + KeptStreets[i]);

            // the 5 new level-1 streets (v3 spec rows/columns, v5 compact asphalt width 6 m)
            AssertStreet(L, "South Street", true, -20f, -100f, 250f, 6f, 1);
            AssertStreet(L, "North Street", true, 80f, -100f, 250f, 6f, 1);
            AssertStreet(L, "Founders Avenue", false, -28f, -60f, 110f, 6f, 1);
            AssertStreet(L, "Center Street", false, 44f, -60f, 110f, 6f, 1);
            AssertStreet(L, "East Avenue", false, 116f, -60f, 110f, 6f, 1);
            // v5 street rects (centres unchanged: Main St 7 m, core grid 6 m, wide avenues/boulevards 7.5 m)
            AssertRect(L.StreetByName("Main St").rect, 0f, 26.5f, 120f, 33.5f, "Main St");
            AssertRect(L.StreetByName("South Street").rect, -100f, -23f, 250f, -17f, "South Street");
            AssertRect(L.StreetByName("North Street").rect, -100f, 77f, 250f, 83f, "North Street");
            AssertRect(L.StreetByName("Founders Avenue").rect, -31f, -60f, -25f, 110f, "Founders Avenue");
            AssertRect(L.StreetByName("Center Street").rect, 41f, -60f, 47f, 110f, "Center Street");
            AssertRect(L.StreetByName("East Avenue").rect, 113f, -60f, 119f, 110f, "East Avenue");
            AssertRect(L.StreetByName("Downtown Avenue").rect, -103.75f, -60f, -96.25f, 110f, "Downtown Avenue");
            AssertRect(L.StreetByName("Commerce Row").rect, -100f, 106.25f, 120f, 113.75f, "Commerce Row");
            AssertRect(L.StreetByName("Bayfront Boulevard").rect, -260f, -63.75f, 250f, -56.25f, "Bayfront Boulevard");
            // v5: Main St sidewalk backs are z 25.0 / 35.0 (rect 26.5..33.5 ± 1.5 m sidewalks)
            Assert.AreEqual(25.0f, L.StreetByName("Main St").rect.minZ - 1.5f, 1e-3f, "Main St south sidewalk back");
            Assert.AreEqual(35.0f, L.StreetByName("Main St").rect.maxZ + 1.5f, 1e-3f, "Main St north sidewalk back");

            // v5 width table (docs/team/ashford-compact-v5-lod-nav.md §A): 7 m for the Main St
            // family, 6 m for South / North Street and the 3 core avenues, 7.5 m for the eight wide
            // avenues/boulevards, 6.5 m for the other 14 streets; centres, spans, kinds and levels
            // unchanged; 30 streets in total.
            string[] wide75 =
            {
                "Bayfront Boulevard", "Commerce Row", "Motel Strip", "Foundry Crossing", "Hillside Crescent",
                "Hillside Spine", "Dock Avenue", "Downtown Avenue"
            };
            string[] seven = { "Main St West", "Main St", "Main St East" };
            string[] six = { "South Street", "North Street", "Founders Avenue", "Center Street", "East Avenue" };
            string[] sixFive =
            {
                "Hillside Road", "Foundry Road", "Waterfront Drive", "Foundry Spine", "Skyline Avenue",
                "Pier Road", "Hillside Way", "Cannery Road", "Motel Row Avenue", "Tower Avenue",
                "Foundry Avenue", "Skyline East Avenue", "Smelter Street", "Exchange Street"
            };
            for (int i = 0; i < L.streets.Count; i++)
            {
                StreetSpec st = L.streets[i];
                bool isWide = System.Array.IndexOf(wide75, st.name) >= 0;
                bool isSeven = System.Array.IndexOf(seven, st.name) >= 0;
                bool isSix = System.Array.IndexOf(six, st.name) >= 0;
                bool isSixFive = System.Array.IndexOf(sixFive, st.name) >= 0;
                Assert.IsTrue(isWide || isSeven || isSix || isSixFive, "v5 width table covers street " + st.name);
                float want = isWide ? 7.5f : (isSeven ? 7f : (isSix ? 6f : 6.5f));
                Assert.AreEqual(want, st.width, 1e-3f, st.name + " v5 width");
                Assert.IsTrue(st.width >= 6f - 1e-3f, st.name + " keeps a 6 m minimum asphalt width (traffic loops + parked cars)");
            }
            Assert.AreEqual(8, wide75.Length, "eight wide avenues/boulevards become 7.5 m");
            Assert.AreEqual(3, seven.Length, "the Main St family becomes 7 m");
            Assert.AreEqual(5, six.Length, "five core level-1 streets become 6 m");
            Assert.AreEqual(14, sixFive.Length, "the other fourteen streets become 6.5 m");
            for (int i = 0; i < AddedStreets.Length; i++)
                Assert.AreEqual(1, L.StreetByName(AddedStreets[i]).unlockLevel, AddedStreets[i] + " unlocks at level 1");

            Assert.AreEqual(30, L.streets.Count, "street count unchanged by the v5 width pass (34 - 9 removed + 5 added)");

            // every new north-south street crosses South Street, Main St / Main St West and North Street
            string[] nsNew = { "Founders Avenue", "Center Street", "East Avenue" };
            for (int i = 0; i < nsNew.Length; i++)
            {
                TownRect ns = L.StreetByName(nsNew[i]).rect;
                Assert.IsTrue(ns.Overlaps(L.StreetByName("South Street").rect, 0f), nsNew[i] + " crosses South Street");
                Assert.IsTrue(ns.Overlaps(L.StreetByName("North Street").rect, 0f), nsNew[i] + " crosses North Street");
                bool crossesMain = ns.Overlaps(L.StreetByName("Main St").rect, 0f) || ns.Overlaps(L.StreetByName("Main St West").rect, 0f);
                Assert.IsTrue(crossesMain, nsNew[i] + " crosses Main Street");
                Assert.IsTrue(ns.minZ <= L.StreetByName("South Street").rect.minZ && ns.maxZ >= L.StreetByName("North Street").rect.maxZ,
                    nsNew[i] + " spans South Street..North Street");
            }
            // every new east-west street crosses the three new avenues, Downtown Avenue and Motel Row Avenue
            string[] ewNew = { "South Street", "North Street" };
            string[] ewCross = { "Founders Avenue", "Center Street", "East Avenue", "Downtown Avenue", "Motel Row Avenue" };
            for (int i = 0; i < ewNew.Length; i++)
            {
                TownRect ew = L.StreetByName(ewNew[i]).rect;
                for (int j = 0; j < ewCross.Length; j++)
                    Assert.IsTrue(ew.Overlaps(L.StreetByName(ewCross[j]).rect, 0f), ewNew[i] + " crosses " + ewCross[j]);
            }
            // new streets stay inside the level-1 core columns / rows (x -100..250, z -60..110)
            Assert.AreEqual(-100f, L.StreetByName("South Street").rect.minX, 1e-3f);
            Assert.AreEqual(250f, L.StreetByName("North Street").rect.maxX, 1e-3f);
            Assert.AreEqual(-60f, L.StreetByName("Founders Avenue").rect.minZ, 1e-3f);
            Assert.AreEqual(110f, L.StreetByName("East Avenue").rect.maxZ, 1e-3f);

            // plan totals and landmarks (gates unchanged, motel_row gate stays at (140, 30))
            Assert.GreaterOrEqual(L.buildings.Count, MinBuildings);
            Assert.LessOrEqual(L.buildings.Count, MaxBuildings);
            Assert.AreEqual(19, L.landmarks.Count);
            DistrictSpec motel = L.districts[2];
            Assert.AreEqual("motel_row", motel.id);
            Assert.AreEqual(140f, motel.gateX, 1e-3f);
            Assert.AreEqual(30f, motel.gateZ, 1e-3f);
            // v5 gate spans follow the narrower roads (§A: motel_row 7, cannery 7.5, foundry 6.5,
            // hillside 6.5, skyline 6.5; old_town / downtown keep 12: level 1, no gate)
            Assert.AreEqual(12f, L.districts[0].gateSpan, 1e-3f, "old_town gate span");
            Assert.AreEqual(12f, L.districts[1].gateSpan, 1e-3f, "downtown gate span");
            Assert.AreEqual(7f, L.districts[2].gateSpan, 1e-3f, "motel_row gate span");
            Assert.AreEqual(7.5f, L.districts[3].gateSpan, 1e-3f, "cannery gate span");
            Assert.AreEqual(6.5f, L.districts[4].gateSpan, 1e-3f, "foundry gate span");
            Assert.AreEqual(6.5f, L.districts[5].gateSpan, 1e-3f, "hillside gate span");
            Assert.AreEqual(6.5f, L.districts[6].gateSpan, 1e-3f, "skyline gate span");
            Assert.AreEqual("cannery", L.districts[3].id);
            Assert.AreEqual("foundry", L.districts[4].id);
            Assert.AreEqual("hillside", L.districts[5].id);
            Assert.AreEqual("skyline", L.districts[6].id);
            Assert.AreEqual(30f, L.StreetByName("Main St East").centerCoord, 1e-3f);
            int gates = 0;
            for (int i = 0; i < L.landmarks.Count; i++)
            {
                if (L.landmarks[i].category != "gate") continue;
                gates++;
                if (L.landmarks[i].id == "gate_motel_row")
                {
                    Assert.AreEqual(140f, L.landmarks[i].x, 1e-3f);
                    Assert.AreEqual(30f, L.landmarks[i].z, 1e-3f);
                }
            }
            Assert.AreEqual(5, gates, "5 gated districts");
        }

        [Test]
        public void V3Places_And_SchemeLots_MatchTheSpec()
        {
            GrandTownLayout L = Make();
            Assert.AreEqual(7, L.places.Count);
            TownRect founders = PlaceRect(L, "plaza_founders");
            AssertRect(founders, -86f, -12f, -56f, 8f, "plaza_founders");
            AssertRect(PlaceRect(L, "plaza_neon"), 206f, 40f, 240f, 72f, "plaza_neon");
            AssertRect(PlaceRect(L, "plaza_boardwalk"), 90f, -178f, 130f, -160f, "plaza_boardwalk");
            AssertRect(PlaceRect(L, "plaza_skyline"), 100f, 200f, 140f, 240f, "plaza_skyline");
            AssertRect(PlaceRect(L, "park_hillside"), -170f, 60f, -130f, 100f, "park_hillside");
            AssertRect(PlaceRect(L, "water_bay"), -260f, -200f, 380f, -182f, "water_bay");
            AssertRect(PlaceRect(L, "pier_main"), 60f, -190f, 72f, -160f, "pier_main");
            // moved plazas: downtown block C1 x R2 (district 1) and Motel Row east (district 2)
            Assert.AreEqual(1, L.DistrictAtPoint(founders.CenterX, founders.CenterZ), "plaza_founders in Downtown");
            Assert.AreEqual(2, L.DistrictAtPoint(PlaceRect(L, "plaza_neon").CenterX, PlaceRect(L, "plaza_neon").CenterZ), "plaza_neon in Motel Row");

            // scheme lots: lot_pack moved to Main St West (north side, facing south), lot_vapes moved to Main St
            SchemeLotSpec pack = L.LotById("lot_pack");
            Assert.IsNotNull(pack);
            Assert.AreEqual("Main St West", pack.streetName);
            AssertRect(pack.rect, -91f, 35.5f, -69f, 53.5f, "lot_pack");
            Assert.AreEqual(180f, pack.yaw, 1e-3f);
            Assert.AreEqual(1, pack.unlockLevel);
            Assert.AreEqual(1, pack.districtIndex, "lot_pack in Downtown");

            SchemeLotSpec vapes = L.LotById("lot_vapes");
            Assert.IsNotNull(vapes);
            Assert.AreEqual("Main St", vapes.streetName);
            AssertRect(vapes.rect, 70f, 35.5f, 92f, 53.5f, "lot_vapes");
            Assert.AreEqual(180f, vapes.yaw, 1e-3f);
            Assert.AreEqual(2, vapes.unlockLevel);
            Assert.AreEqual(0, vapes.districtIndex, "lot_vapes in Old Town");

            // the other 5 lots follow the v5 street widths: front edge 2.0 m from the asphalt =
            // 1.5 m sidewalk + 0.5 m gap behind the sidewalk back (depth stays 18 m)
            AssertRect(L.LotById("lot_shroomcellar").rect, 20f, -144.75f, 42f, -126.75f, "lot_shroomcellar");
            AssertRect(L.LotById("lot_brickpress").rect, 306.75f, -40f, 324.75f, -18f, "lot_brickpress");
            AssertRect(L.LotById("lot_chopshop").rect, 255.25f, -90f, 273.25f, -68f, "lot_chopshop");
            AssertRect(L.LotById("lot_kitchenelixir").rect, -223.25f, 60f, -205.25f, 82f, "lot_kitchenelixir");
            AssertRect(L.LotById("lot_front").rect, -194.75f, 120f, -176.75f, 142f, "lot_front");
            // every scheme lot fronts its named street 0.5 m behind the 1.5 m sidewalk back and
            // keeps the full 22 x 18 m lot (depth unchanged by v5)
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                SchemeLotSpec lot = L.schemeLots[i];
                StreetSpec st = L.StreetByName(lot.streetName);
                Assert.IsNotNull(st, lot.id + " street");
                TownRect sr = st.rect, lr = lot.rect;
                float gap;
                if (st.eastWest && lot.yaw == 180f) gap = lr.minZ - sr.maxZ;       // faces -Z (street on the low side)
                else if (st.eastWest && lot.yaw == 0f) gap = sr.minZ - lr.maxZ;    // faces +Z (street on the high side)
                else if (!st.eastWest && lot.yaw == 270f) gap = lr.minX - sr.maxX; // faces -X (street on the low side)
                else if (!st.eastWest && lot.yaw == 90f) gap = sr.minX - lr.maxX;  // faces +X (street on the high side)
                else { Assert.Fail(lot.id + " yaw " + lot.yaw + " does not face " + st.name); gap = 0f; }
                Assert.AreEqual(2f, gap, 1e-3f, lot.id + " front is 1.5 m sidewalk + 0.5 m behind the sidewalk back");
                bool facesZ = lot.yaw == 0f || lot.yaw == 180f;
                Assert.AreEqual(22f, facesZ ? lot.rect.Width : lot.rect.Depth, 1e-3f, lot.id + " along-street width unchanged");
                Assert.AreEqual(18f, facesZ ? lot.rect.Depth : lot.rect.Width, 1e-3f, lot.id + " depth unchanged by v5");
            }
            Assert.AreEqual(180f, L.LotById("lot_shroomcellar").yaw, 1e-3f);
            Assert.AreEqual(90f, L.LotById("lot_brickpress").yaw, 1e-3f);
            Assert.AreEqual(270f, L.LotById("lot_chopshop").yaw, 1e-3f);
            Assert.AreEqual(90f, L.LotById("lot_kitchenelixir").yaw, 1e-3f);
            Assert.AreEqual(270f, L.LotById("lot_front").yaw, 1e-3f);
            Assert.AreEqual(3, L.LotById("lot_shroomcellar").unlockLevel);
            Assert.AreEqual(4, L.LotById("lot_brickpress").unlockLevel);
            Assert.AreEqual(4, L.LotById("lot_chopshop").unlockLevel);
            Assert.AreEqual(5, L.LotById("lot_kitchenelixir").unlockLevel);
            Assert.AreEqual(5, L.LotById("lot_front").unlockLevel);
        }

        private static TownRect PlaceRect(GrandTownLayout L, string id)
        {
            for (int i = 0; i < L.places.Count; i++) if (L.places[i].id == id) return L.places[i].rect;
            Assert.Fail("missing place " + id);
            return new TownRect();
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
            // lot_pack fronts Main St West (level 1) and is reachable at level 1; lot_vapes fronts
            // Main St (level 1) and unlocks at level 2 — both via the continuous Main Street.
            SchemeLotSpec pack = L.LotById("lot_pack");
            SchemeLotSpec vapes = L.LotById("lot_vapes");
            Assert.AreEqual("Main St West", pack.streetName);
            Assert.IsTrue(L.IsLotReachable(pack, 1), "lot_pack reachable at level 1");
            Assert.AreEqual("Main St", vapes.streetName);
            Assert.IsTrue(L.IsLotReachable(vapes, 2), "lot_vapes reachable at level 2");
            Assert.IsFalse(L.IsLotReachable(vapes, 1), "lot_vapes locked below level 2");
        }

        // ---- Dense town plan contract (v3: regular frontage + back-fill rows, no infill) ----

        private static bool KindAllowedForTheme(string theme, TownLotKind kind)
        {
            switch (theme)
            {
                case "oldtown": return kind == TownLotKind.RowShop || kind == TownLotKind.Townhouse || kind == TownLotKind.Apartment;
                case "downtown": return kind == TownLotKind.RowShop || kind == TownLotKind.Apartment || kind == TownLotKind.Tower;
                case "motel": return kind == TownLotKind.House || kind == TownLotKind.RowShop;
                case "waterfront": return kind == TownLotKind.Warehouse || kind == TownLotKind.RowShop;
                case "industrial": return kind == TownLotKind.Warehouse;
                case "suburb": return kind == TownLotKind.House || kind == TownLotKind.Townhouse;
                case "financial": return kind == TownLotKind.Tower || kind == TownLotKind.Apartment;
            }
            return false;
        }

        [Test]
        public void DenseTown_Counts_Archetypes_AndHouseKeys()
        {
            GrandTownLayout L = Make();
            int houses = 0, commercial = 0, neonCommercial = 0;
            int[] perDistrict = new int[L.districts.Count];
            int[] perKind = new int[6];
            bool[] houseKeySeen = new bool[65];
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownBuildingLot b = L.buildings[i];
                Assert.IsTrue(b.districtIndex >= 0 && b.districtIndex < L.districts.Count, "district index");
                Assert.IsFalse(b.isInfill, "v3 has no infill sliver lots (lot " + i + ")");
                DistrictSpec d = L.districts[b.districtIndex];
                perDistrict[b.districtIndex]++;
                perKind[(int)b.kind]++;
                Assert.AreEqual(d.themeId, b.themeId, "themeId copy");
                Assert.AreEqual(d.unlockLevel, b.unlockLevel, "unlockLevel copy");
                Assert.IsTrue(KindAllowedForTheme(d.themeId, b.kind), "kind " + b.kind + " not allowed in theme " + d.themeId);
                Assert.IsTrue(b.rowIndex >= 0, "rowIndex");
                Assert.IsTrue(b.colorVariant >= 0 && b.colorVariant <= 5, "colorVariant");
                Assert.IsTrue(b.yaw == 0f || b.yaw == 90f || b.yaw == 180f || b.yaw == 270f, "yaw quadrant");
                Assert.IsTrue(b.f1Value >= 0f && b.f1Value < 4f, "f1Value");

                // Stories per (theme, kind).
                int lo, hi;
                switch (b.kind)
                {
                    case TownLotKind.RowShop: lo = (d.themeId == "motel" || d.themeId == "waterfront") ? 1 : 2; hi = lo == 1 ? 2 : 4; break;
                    case TownLotKind.Townhouse: lo = 2; hi = 3; break;
                    case TownLotKind.Apartment: lo = d.themeId == "financial" ? 6 : 4; hi = lo == 6 ? 10 : 8; break;
                    case TownLotKind.Tower: lo = d.themeId == "financial" ? 10 : 8; hi = d.themeId == "financial" ? 22 : 12; break;
                    case TownLotKind.Warehouse: lo = 1; hi = 3; break;
                    default: lo = 1; hi = 2; break;
                }
                Assert.IsTrue(b.stories >= lo && b.stories <= hi, b.kind + "/" + d.themeId + " stories " + b.stories + " outside " + lo + ".." + hi);

                // Height: houses use the per-key hint, everything else floors*3.2 + 0.8.
                if (b.kind == TownLotKind.House)
                {
                    houses++;
                    Assert.IsTrue(b.houseKey >= 1 && b.houseKey <= 64, "house key range");
                    houseKeySeen[b.houseKey] = true;
                    Assert.AreEqual(5.0f + (b.houseKey % 3) * 0.5f, b.height, 1e-3f, "house height hint");
                    Assert.IsFalse(b.hasNeon, "houses never carry neon");
                }
                else
                {
                    Assert.AreEqual(0, b.houseKey, "non-house lots carry houseKey 0");
                    Assert.AreEqual(b.stories * 3.2f + 0.8f, b.height, 1e-3f, "height = stories*3.2+0.8");
                }
                bool isCommercial = b.kind == TownLotKind.RowShop || b.kind == TownLotKind.Apartment || b.kind == TownLotKind.Tower;
                if (isCommercial) { commercial++; if (b.hasNeon) neonCommercial++; }
                else Assert.IsFalse(b.hasNeon, b.kind + " never carries neon");

                // Lot footprint per kind: depth runs away from the street (perp to yaw), width along the street.
                // Depth now adapts to the free strip (shallow minimum 8..12 m up to the deep maximum),
                // and a lot may widen by up to 8 m to swallow a remainder too narrow for another lot.
                bool facesZ = b.yaw == 0f || b.yaw == 180f;
                float depth = facesZ ? b.rect.Depth : b.rect.Width;
                float width = facesZ ? b.rect.Width : b.rect.Depth;
                float minW, maxW, minD, maxD;
                switch (b.kind)
                {
                    case TownLotKind.RowShop: minW = 7f; maxW = 24f; minD = 9f; maxD = 28f; break;
                    case TownLotKind.Townhouse: minW = 7f; maxW = 18f; minD = 9f; maxD = 24f; break;
                    case TownLotKind.Apartment: minW = 12f; maxW = 28f; minD = 10f; maxD = 32f; break;
                    case TownLotKind.Tower: minW = 18f; maxW = 34f; minD = 12f; maxD = 34f; break;
                    case TownLotKind.Warehouse: minW = 14f; maxW = 34f; minD = 10f; maxD = 32f; break;
                    default: minW = 9f; maxW = 20f; minD = 8f; maxD = 22f; break;
                }
                Assert.IsTrue(width >= minW - 1e-3f && width <= maxW + 1e-2f, b.kind + " width " + width + " outside " + minW + ".." + maxW);
                Assert.IsTrue(depth >= minD - 1e-3f && depth <= maxD + 1e-2f, b.kind + " depth " + depth + " outside " + minD + ".." + maxD);
            }

            Assert.GreaterOrEqual(L.buildings.Count, MinBuildings, "v5 dense plan total (>= 560)");
            Assert.LessOrEqual(L.buildings.Count, MaxBuildings, "v5 plan stays within the 560..760 lot target");
            Assert.GreaterOrEqual(houses, MinHouses, "real-house lots (houseKey 1..64)");
            for (int i = 0; i < L.districts.Count; i++)
                Assert.Greater(perDistrict[i], 0, "district " + L.districts[i].id + " has buildings");
            for (int k = 1; k <= 64; k++)
                Assert.IsTrue(houseKeySeen[k], "house key " + k + " used (cycle 1..64)");
            for (int k = 0; k < 6; k++)
                Assert.Greater(perKind[k], 0, "archetype " + (TownLotKind)k + " present");
            Assert.Greater(commercial, 0);
            Assert.Greater(neonCommercial, 0, "some commercial lots carry neon");
            Assert.Less(neonCommercial, commercial, "not every commercial lot carries neon");
            // Every kind in the theme map shows up where it belongs: skyline towers are tall, oldtown keeps row shops.
            int towers = 0, tallTowers = 0, rowShopsOldTown = 0;
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownBuildingLot b = L.buildings[i];
                if (b.kind == TownLotKind.Tower) { towers++; if (b.stories >= 8) tallTowers++; }
                if (b.kind == TownLotKind.RowShop && b.themeId == "oldtown") rowShopsOldTown++;
            }
            Assert.Greater(towers, 0);
            Assert.AreEqual(towers, tallTowers, "towers are at least 8 storeys");
            Assert.Greater(rowShopsOldTown, 0, "oldtown frontage is mostly row shops");
        }

        // Ray from the lot centre along its facing direction (0 = +Z, 90 = +X, 180 = -Z, 270 = -X).
        // Returns the distance to the first street asphalt rect hit, or -1 when the ray hits none.
        private static float RayToFirstStreet(GrandTownLayout L, TownBuildingLot b, out StreetSpec hit)
        {
            float dx = 0f, dz = 0f;
            if (b.yaw == 0f) dz = 1f; else if (b.yaw == 90f) dx = 1f; else if (b.yaw == 180f) dz = -1f; else dx = -1f;
            float cx = b.rect.CenterX, cz = b.rect.CenterZ;
            float best = float.MaxValue;
            hit = null;
            for (int i = 0; i < L.streets.Count; i++)
            {
                TownRect r = L.streets[i].rect;
                float tmin = float.NegativeInfinity, tmax = float.PositiveInfinity;
                bool miss = false;
                if (dx == 0f) { if (cx < r.minX || cx > r.maxX) miss = true; }
                else
                {
                    float t1 = (r.minX - cx) / dx, t2 = (r.maxX - cx) / dx;
                    if (t1 > t2) { float tt = t1; t1 = t2; t2 = tt; }
                    if (t1 > tmin) tmin = t1;
                    if (t2 < tmax) tmax = t2;
                }
                if (!miss)
                {
                    if (dz == 0f) { if (cz < r.minZ || cz > r.maxZ) miss = true; }
                    else
                    {
                        float t1 = (r.minZ - cz) / dz, t2 = (r.maxZ - cz) / dz;
                        if (t1 > t2) { float tt = t1; t1 = t2; t2 = tt; }
                        if (t1 > tmin) tmin = t1;
                        if (t2 < tmax) tmax = t2;
                    }
                }
                if (miss || tmax < 0f || tmin > tmax) continue;
                float t = tmin < 0f ? 0f : tmin;
                if (t < best) { best = t; hit = L.streets[i]; }
            }
            return hit == null ? -1f : best;
        }

        [Test]
        public void EveryBuilding_FacesAStreet()
        {
            GrandTownLayout L = Make();
            float maxDist = 0f;
            int nearFront = 0;
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownBuildingLot b = L.buildings[i];
                StreetSpec hit;
                float dist = RayToFirstStreet(L, b, out hit);
                Assert.IsTrue(dist >= 0f, "building " + i + " (" + b.kind + " yaw " + b.yaw + ") faces no street at all");
                Assert.IsNotNull(hit);
                bool facesZ = b.yaw == 0f || b.yaw == 180f;
                // The street a row fronts runs across its facing direction: yaw 0/180 -> east-west street.
                Assert.AreEqual(facesZ, hit.eastWest, "building " + i + " faces across " + hit.name + " instead of along its frontage");
                // It is the street the lot fronts or a back-fill row behind such a lot: never far away.
                Assert.IsTrue(dist < 200f, "building " + i + " first street hit is " + dist + " m ahead");
                if (dist > maxDist) maxDist = dist;
                // Frontage lots sit 1.6 m off the asphalt, so their centre is < 16 m from the street edge.
                float edgeGap = dist - ((facesZ ? b.rect.Depth : b.rect.Width) * 0.5f);
                if (edgeGap < 4.5f) nearFront++;
            }
            // The plan is frontage-first: most lots are frontage rows (the rest are up to 3 back-fill rows).
            Assert.Greater(nearFront, L.buildings.Count / 2, "frontage lots dominate the plan");
            Assert.IsTrue(maxDist < 200f, "max first-street distance " + maxDist);
        }

        // ---- Frontage / back-fill rows only (no infill slivers in v3) --------------------------

        [Test]
        public void NoInfillSlivers_EveryLotIsAFrontageOrBackRow()
        {
            GrandTownLayout L = Make();
            int frontage = 0, back = 0;
            int[] backPerDistrict = new int[L.districts.Count];
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownBuildingLot b = L.buildings[i];
                Assert.IsFalse(b.isInfill, "infill lot " + i + " must not exist in v3");
                bool facesZ = b.yaw == 0f || b.yaw == 180f;
                StreetSpec hit;
                float dist = RayToFirstStreet(L, b, out hit);
                Assert.IsTrue(dist >= 0f, "lot " + i + " faces no street");
                float edgeGap = dist - ((facesZ ? b.rect.Depth : b.rect.Width) * 0.5f);
                if (edgeGap < 4.5f) frontage++;
                else
                {
                    back++;
                    backPerDistrict[b.districtIndex]++;
                    // Back-fill rows sit directly behind their frontage row: no wild slivers far from a street.
                    Assert.IsTrue(edgeGap < 110f, "back-fill lot " + i + " sits " + edgeGap + " m from its street");
                    // A back row still faces a street across the block: never an alley-side or rotated lot.
                    Assert.AreEqual(facesZ, hit.eastWest, "back-fill lot " + i + " faces across " + hit.name);
                }
                float lotWidth = facesZ ? b.rect.Width : b.rect.Depth;
                float lotDepth = facesZ ? b.rect.Depth : b.rect.Width;
                Assert.IsTrue(lotWidth >= 7f - 1e-3f && lotDepth >= 8f - 1e-3f,
                    "lot " + i + " is a real lot, not a narrow sliver (" + lotWidth + " x " + lotDepth + ")");
            }
            Assert.Greater(frontage, L.buildings.Count / 2, "frontage rows are the majority of lots");
            Assert.Greater(frontage, 250, "dense frontage rows along the streets");
            Assert.Greater(back, 0, "back-fill rows exist behind frontages");
            int districtsWithBackRows = 0;
            for (int d = 0; d < L.districts.Count; d++) if (backPerDistrict[d] > 0) districtsWithBackRows++;
            Assert.GreaterOrEqual(districtsWithBackRows, 4, "back-fill rows behind frontages in the deeper districts");
        }

        [Test]
        public void CoreGrid_StreetsHaveFrontageOnBothSides()
        {
            GrandTownLayout L = Make();
            // Every new level-1 core street (the three avenues and South / North Street) carries plan
            // lots on both of its sides (the gameplay rework sites, plazas and scheme lots only take
            // part of Main St's frontage, so Main St itself is checked separately below).
            string[] core = { "Founders Avenue", "Center Street", "East Avenue", "South Street", "North Street" };
            for (int c = 0; c < core.Length; c++)
            {
                StreetSpec s = L.StreetByName(core[c]);
                Assert.IsNotNull(s, core[c]);
                int low = 0, high = 0;
                for (int i = 0; i < L.buildings.Count; i++)
                {
                    TownBuildingLot b = L.buildings[i];
                    bool facesZ = b.yaw == 0f || b.yaw == 180f;
                    StreetSpec hit;
                    float dist = RayToFirstStreet(L, b, out hit);
                    if (!ReferenceEquals(hit, s)) continue;
                    float edgeGap = dist - ((facesZ ? b.rect.Depth : b.rect.Width) * 0.5f);
                    if (edgeGap > 4.5f) continue; // back-fill rows do not count as street frontage
                    bool highSide = s.eastWest ? b.rect.CenterZ > s.centerCoord : b.rect.CenterX > s.centerCoord;
                    if (highSide) high++; else low++;
                }
                Assert.Greater(low, 0, core[c] + " has frontage on its low side");
                Assert.Greater(high, 0, core[c] + " has frontage on its high side");
            }
            // Main St East (Motel Row) is lined with plan lots on both sides.
            StreetSpec mainEast = L.StreetByName("Main St East");
            int meLow = 0, meHigh = 0;
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownBuildingLot b = L.buildings[i];
                bool facesZ = b.yaw == 0f || b.yaw == 180f;
                StreetSpec hit;
                float dist = RayToFirstStreet(L, b, out hit);
                if (!ReferenceEquals(hit, mainEast)) continue;
                float edgeGap = dist - ((facesZ ? b.rect.Depth : b.rect.Width) * 0.5f);
                if (edgeGap > 4.5f) continue;
                if (b.rect.CenterZ > mainEast.centerCoord) meHigh++; else meLow++;
            }
            Assert.Greater(meLow, 0, "Main St East has frontage on its south side");
            Assert.Greater(meHigh, 0, "Main St East has frontage on its north side");
            // Main St's old-town frontage is the reserved gameplay row itself (v5 rects):
            // the Spur / Hardware row and the Car Wash reach the Main St south sidewalk back edge
            // (z = 26.0, 0.5 m off the asphalt edge at z = 26.5), the kiosk strip reaches z = 25.5,
            // and the Motel court fronts the north side (minZ = 34.0, 0.5 m off the asphalt edge at
            // z = 33.5). Plan filler never enters those reserved footprints.
            Assert.AreEqual(26f, Site(L, "row_a").maxZ, 1e-3f, "row_a fronts Main St south side");
            Assert.AreEqual(26f, Site(L, "carwash").maxZ, 1e-3f, "carwash fronts Main St south side");
            Assert.AreEqual(25.5f, Site(L, "kiosks").maxZ, 1e-3f, "kiosks front Main St south side");
            Assert.AreEqual(34f, Site(L, "motel").minZ, 1e-3f, "motel fronts Main St north side");
            Assert.AreEqual(0.5f, L.StreetByName("Main St").rect.minZ - Site(L, "row_a").maxZ, 1e-3f, "0.5 m gap row_a to Main St asphalt");
            Assert.AreEqual(0.5f, Site(L, "motel").minZ - L.StreetByName("Main St").rect.maxZ, 1e-3f, "0.5 m gap Main St asphalt to motel");
            // North Street (rect z 77..83) north side: the Shroom Cellar fronts 0.5 m off the asphalt
            Assert.AreEqual(83.5f, Site(L, "shroom").minZ, 1e-3f, "shroom fronts North Street north side");
            Assert.AreEqual(0.5f, Site(L, "shroom").minZ - L.StreetByName("North Street").rect.maxZ, 1e-3f, "0.5 m gap North Street asphalt to shroom");
            // ...and the Main St gameplay row itself is reserved (no plan lot inside a rework site).
            for (int w = 0; w < L.reworkSites.Count; w++)
                for (int i = 0; i < L.buildings.Count; i++)
                    Assert.IsFalse(L.buildings[i].rect.Overlaps(L.reworkSites[w].rect, 1f), "plan lot inside rework " + L.reworkSites[w].id);
        }

        [Test]
        public void PocketLots_Valid_NonOverlapping_AndBounded()
        {
            GrandTownLayout L = Make();
            // Clean-look plan: a handful of large pocket courts (v5: 4..6, PocketReserveCap 6), each
            // at least 12 x 12 m, alternating "parking" / "park" by placement order (deterministic 50/50 split).
            Assert.GreaterOrEqual(L.pocketLots.Count, MinPockets, "at least 4 pocket lots (core block courts)");
            Assert.LessOrEqual(L.pocketLots.Count, MaxPockets, "at most 6 pocket lots (v5 PocketReserveCap 6, core block courts)");
            int parks = 0, parking = 0;
            for (int i = 0; i < L.pocketLots.Count; i++)
            {
                TownPocketSpec p = L.pocketLots[i];
                Assert.IsTrue(p.kind == "park" || p.kind == "parking", "pocket kind " + p.kind);
                if (p.kind == "park") parks++; else parking++;
                TownRect r = p.rect;
                Assert.IsTrue(r.Width >= 12f - 1e-3f && r.Depth >= 12f - 1e-3f, "pocket court is at least 12 x 12 m (" + r.Width + " x " + r.Depth + ")");
                Assert.IsTrue(r.Width <= 26f + 1e-3f && r.Depth <= 26f + 1e-3f, "pocket lot stays within 26 m a side");
                Assert.IsTrue(r.minX >= L.worldBounds.minX && r.maxX <= L.worldBounds.maxX && r.minZ >= L.worldBounds.minZ && r.maxZ <= L.worldBounds.maxZ,
                    "pocket " + i + " inside world bounds");
                int di = L.DistrictAtPoint(r.CenterX, r.CenterZ);
                Assert.IsTrue(di >= 0 && di <= 2, "pocket " + i + " in a core district (old town / downtown / motel row)");
                Assert.AreEqual(di, L.DistrictAtPoint(r.minX, r.minZ), "pocket " + i + " corner district");
                Assert.AreEqual(di, L.DistrictAtPoint(r.maxX, r.maxZ), "pocket " + i + " corner district");
                Assert.AreEqual(di, L.DistrictAtPoint(r.minX, r.maxZ), "pocket " + i + " corner district");
                Assert.AreEqual(di, L.DistrictAtPoint(r.maxX, r.minZ), "pocket " + i + " corner district");
                for (int s = 0; s < L.streets.Count; s++) Assert.IsFalse(r.Overlaps(L.streets[s].rect, 2.5f), "pocket " + i + " on street " + L.streets[s].name);
                for (int q = 0; q < L.places.Count; q++) Assert.IsFalse(r.Overlaps(L.places[q].rect, 1f), "pocket " + i + " on place " + L.places[q].id);
                for (int q = 0; q < L.schemeLots.Count; q++) Assert.IsFalse(r.Overlaps(L.schemeLots[q].rect, 1.5f), "pocket " + i + " on scheme lot " + L.schemeLots[q].id);
                for (int w = 0; w < L.reworkSites.Count; w++) Assert.IsFalse(r.Overlaps(L.reworkSites[w].rect, 1f), "pocket " + i + " in rework site " + L.reworkSites[w].id);
                for (int b = 0; b < L.buildings.Count; b++) Assert.IsFalse(r.Overlaps(L.buildings[b].rect, 0.25f), "pocket " + i + " overlaps building " + b);
                for (int j = i + 1; j < L.pocketLots.Count; j++) Assert.IsFalse(r.Overlaps(L.pocketLots[j].rect, 0.25f), "pockets " + i + " and " + j + " overlap");
            }
            Assert.Greater(parking, 0, "parking courts exist (downtown / commercial)");
            Assert.Greater(parks, 0, "pocket parks exist (residential / mixed blocks)");
            Assert.LessOrEqual(System.Math.Abs(parks - parking), 1, "pocket kinds split 50/50 (deterministic alternation)");
        }

        // Clean-look invariant: no slivers. For every pair of building rects, the gap between them
        // is either attached (<= 0.05 m: shared party wall or corner) or a real passage >= 2.4 m.
        // Nothing may sit in between (no 0.1-2.3 m dead slots between back walls or row ends).
        [Test]
        public void NoSlivers_AnyGapIsAttachedOrAtLeastPassage()
        {
            GrandTownLayout L = Make();
            int attached = 0, passages = 0, slivers = 0;
            System.Text.StringBuilder report = new System.Text.StringBuilder();
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownRect a = L.buildings[i].rect;
                for (int j = i + 1; j < L.buildings.Count; j++)
                {
                    TownRect b = L.buildings[j].rect;
                    float dx = System.Math.Max(0f, System.Math.Max(a.minX - b.maxX, b.minX - a.maxX));
                    float dz = System.Math.Max(0f, System.Math.Max(a.minZ - b.maxZ, b.minZ - a.maxZ));
                    float gap = (dx > 1e-4f && dz > 1e-4f) ? (float)System.Math.Sqrt(dx * dx + dz * dz) : System.Math.Max(dx, dz);
                    if (gap <= 0.05f) { attached++; continue; }
                    if (gap >= 2.4f) { passages++; continue; }
                    slivers++;
                    if (slivers <= 8)
                    {
                        report.Append("\n  sliver gap " + gap.ToString("F3") + " (dx " + dx.ToString("F2") + ", dz " + dz.ToString("F2") + "): "
                            + L.buildings[i].kind + " [" + a.minX.ToString("F2") + "," + a.minZ.ToString("F2") + ".." + a.maxX.ToString("F2") + "," + a.maxZ.ToString("F2") + "] vs "
                            + L.buildings[j].kind + " [" + b.minX.ToString("F2") + "," + b.minZ.ToString("F2") + ".." + b.maxX.ToString("F2") + "," + b.maxZ.ToString("F2") + "]");
                    }
                }
            }
            Assert.AreEqual(0, slivers, "every building pair is attached (<= 0.05 m) or separated by a >= 2.4 m passage; " + slivers + " sliver(s) found:" + report);
            Assert.Greater(attached, 0, "party-wall attached pairs exist");
            Assert.Greater(passages, 0, "real passages exist");
        }

        // Level-1 core street frontages: sample every 10 m on both sides, 1.5 m behind the 1.6 m
        // lot frontage line (i.e. inside a frontage lot, 3.1 m off the asphalt edge). Intersection
        // zones (any street asphalt rect + 2.6 m = the 1.6 m corner clearance band plus 1 m) are
        // skipped because no building may stand there; the sample's own street sits 3.1 m away, so
        // it never skips its own frontage. Every remaining sample must be covered by a building
        // lot, a pocket lot, a place, a rework site or a scheme lot.
        [Test]
        public void Core_Level1Frontages_AreBuiltOrCovered()
        {
            GrandTownLayout L = Make();
            int samples = 0, covered = 0;
            const float sampleInset = 1.5f;
            float skipBand = StreetClearance + 1.0f;      // 2.6 m < 1.6 + 1.5 = 3.1 m (own street never skipped)
            for (int si = 0; si < L.streets.Count; si++)
            {
                StreetSpec s = L.streets[si];
                if (s.unlockLevel != 1) continue;
                for (int side = 0; side < 2; side++)
                {
                    bool high = side == 1;
                    float near = high ? s.centerCoord + s.width * 0.5f + StreetClearance : s.centerCoord - s.width * 0.5f - StreetClearance;
                    for (float along = s.from + 5f; along <= s.to - 5f; along += 10f)
                    {
                        float x = s.eastWest ? along : near + (high ? sampleInset : -sampleInset);
                        float z = s.eastWest ? near + (high ? sampleInset : -sampleInset) : along;
                        bool inIntersection = false;
                        for (int o = 0; o < L.streets.Count && !inIntersection; o++)
                        {
                            TownRect r = L.streets[o].rect;
                            if (x >= r.minX - skipBand && x <= r.maxX + skipBand && z >= r.minZ - skipBand && z <= r.maxZ + skipBand) inIntersection = true;
                        }
                        if (inIntersection) continue;
                        samples++;
                        bool cov = false;
                        for (int i = 0; i < L.buildings.Count && !cov; i++) if (L.buildings[i].rect.Contains(x, z)) cov = true;
                        for (int i = 0; i < L.pocketLots.Count && !cov; i++) if (L.pocketLots[i].rect.Contains(x, z)) cov = true;
                        for (int i = 0; i < L.places.Count && !cov; i++) if (L.places[i].rect.Contains(x, z)) cov = true;
                        for (int i = 0; i < L.reworkSites.Count && !cov; i++) if (L.reworkSites[i].rect.Contains(x, z)) cov = true;
                        for (int i = 0; i < L.schemeLots.Count && !cov; i++) if (L.schemeLots[i].rect.Contains(x, z)) cov = true;
                        if (cov) covered++;
                    }
                }
            }
            Assert.Greater(samples, 200, "level-1 core frontage samples");
            Assert.GreaterOrEqual(covered * 100, samples * 90, "core frontages built or covered (>= 90%): " + covered + "/" + samples);
        }

        // Core street-grid blocks: districts 0..2, x strips between north-south street centre lines,
        // sliced by the east-west streets that span the strip. Every real core block holds at least
        // one building or one pocket lot (only 1 m street-reserve slivers with < 50 m2 free are exempt).
        [Test]
        public void CoreBlocks_HaveBuildingOrPocketLot()
        {
            GrandTownLayout L = Make();
            int blocks = 0;
            for (int di = 0; di <= 2; di++)
            {
                DistrictSpec d = L.districts[di];
                List<float> xs = new List<float> { d.bounds.minX, d.bounds.maxX };
                for (int i = 0; i < L.streets.Count; i++)
                {
                    StreetSpec s = L.streets[i];
                    if (s.eastWest) continue;
                    if (s.centerCoord <= d.bounds.minX || s.centerCoord >= d.bounds.maxX) continue;
                    if (s.rect.maxZ <= d.bounds.minZ || s.rect.minZ >= d.bounds.maxZ) continue;
                    if (!xs.Contains(s.centerCoord)) xs.Add(s.centerCoord);
                }
                xs.Sort();
                for (int xi = 0; xi < xs.Count - 1; xi++)
                {
                    float x0 = xs[xi], x1 = xs[xi + 1];
                    float midX = (x0 + x1) * 0.5f;
                    List<float> zs = new List<float> { d.bounds.minZ, d.bounds.maxZ };
                    for (int i = 0; i < L.streets.Count; i++)
                    {
                        StreetSpec s = L.streets[i];
                        if (!s.eastWest) continue;
                        if (s.centerCoord <= d.bounds.minZ || s.centerCoord >= d.bounds.maxZ) continue;
                        if (midX < s.from || midX > s.to) continue;
                        if (!zs.Contains(s.centerCoord)) zs.Add(s.centerCoord);
                    }
                    zs.Sort();
                    for (int zi = 0; zi < zs.Count - 1; zi++)
                    {
                        float z0 = zs[zi], z1 = zs[zi + 1];
                        blocks++;
                        bool covered = false;
                        for (int i = 0; i < L.buildings.Count && !covered; i++)
                        {
                            float cx = L.buildings[i].rect.CenterX, cz = L.buildings[i].rect.CenterZ;
                            if (cx >= x0 && cx < x1 && cz >= z0 && cz < z1) covered = true;
                        }
                        for (int i = 0; i < L.pocketLots.Count && !covered; i++)
                        {
                            float cx = L.pocketLots[i].rect.CenterX, cz = L.pocketLots[i].rect.CenterZ;
                            if (cx >= x0 && cx < x1 && cz >= z0 && cz < z1) covered = true;
                        }
                        if (covered) continue;
                        int freeArea = 0;
                        for (int iz = 0; iz < (int)(z1 - z0); iz++)
                        {
                            for (int ix = 0; ix < (int)(x1 - x0); ix++)
                            {
                                float px = x0 + ix + 0.5f, pz = z0 + iz + 0.5f;
                                bool blocked = false;
                                for (int s = 0; s < L.streets.Count && !blocked; s++)
                                    if (px >= L.streets[s].rect.minX - StreetClearance && px <= L.streets[s].rect.maxX + StreetClearance
                                        && pz >= L.streets[s].rect.minZ - StreetClearance && pz <= L.streets[s].rect.maxZ + StreetClearance) blocked = true;
                                for (int q = 0; q < L.places.Count && !blocked; q++)
                                    if (px >= L.places[q].rect.minX && px <= L.places[q].rect.maxX && pz >= L.places[q].rect.minZ && pz <= L.places[q].rect.maxZ) blocked = true;
                                for (int q = 0; q < L.schemeLots.Count && !blocked; q++)
                                    if (px >= L.schemeLots[q].rect.minX && px <= L.schemeLots[q].rect.maxX && pz >= L.schemeLots[q].rect.minZ && pz <= L.schemeLots[q].rect.maxZ) blocked = true;
                                for (int q = 0; q < L.reworkSites.Count && !blocked; q++)
                                    if (px >= L.reworkSites[q].rect.minX - 1f && px <= L.reworkSites[q].rect.maxX + 1f
                                        && pz >= L.reworkSites[q].rect.minZ - 1f && pz <= L.reworkSites[q].rect.maxZ + 1f) blocked = true;
                                if (!blocked) freeArea++;
                            }
                        }
                        Assert.Less(freeArea, 50, "core block D" + di + " x[" + x0 + "," + x1 + "] z[" + z0 + "," + z1 + "] is empty (" + freeArea + " m2 free)");
                    }
                }
            }
            Assert.GreaterOrEqual(blocks, 15, "core blocks enumerated");
        }

        private static bool RectWithin(TownRect r, float x, float z, float m)
        {
            return x >= r.minX - m && x <= r.maxX + m && z >= r.minZ - m && z <= r.maxZ + m;
        }

        // v5 density target (§A): core empty <= 6 % of the three core districts' area (old town,
        // downtown, motel row = 59 500 m2, same metric as the v4 5.6 % reading). Sampled on a
        // 0.25 m grid: buildable interior = outside every street + 1.6 m clearance, place + 0.5 m,
        // scheme lot + 1.0 m and rework site + 1.0 m; empty = buildable cells not covered by a
        // building lot or a pocket court.
        [Test]
        public void Core_Interior_Empty_AtMostSixPercent()
        {
            GrandTownLayout L = Make();
            const float step = 0.25f;
            long total = 0, buildable = 0, empty = 0;
            for (int di = 0; di <= 2; di++)
            {
                TownRect b = L.districts[di].bounds;
                for (float x = b.minX + step * 0.5f; x < b.maxX; x += step)
                {
                    for (float z = b.minZ + step * 0.5f; z < b.maxZ; z += step)
                    {
                        total++;
                        bool blocked = false;
                        for (int s = 0; s < L.streets.Count && !blocked; s++)
                            if (RectWithin(L.streets[s].rect, x, z, StreetClearance)) blocked = true;
                        for (int p = 0; p < L.places.Count && !blocked; p++)
                            if (RectWithin(L.places[p].rect, x, z, 0.5f)) blocked = true;
                        for (int k = 0; k < L.schemeLots.Count && !blocked; k++)
                            if (RectWithin(L.schemeLots[k].rect, x, z, 1f)) blocked = true;
                        for (int w = 0; w < L.reworkSites.Count && !blocked; w++)
                            if (RectWithin(L.reworkSites[w].rect, x, z, 1f)) blocked = true;
                        if (blocked) continue;
                        buildable++;
                        bool built = false;
                        for (int i = 0; i < L.buildings.Count && !built; i++)
                            if (L.buildings[i].rect.Contains(x, z)) built = true;
                        for (int i = 0; i < L.pocketLots.Count && !built; i++)
                            if (L.pocketLots[i].rect.Contains(x, z)) built = true;
                        if (!built) empty++;
                    }
                }
            }
            Assert.Greater((int)buildable, 100000, "core interior sampled on a 0.25 m grid");
            Assert.AreEqual(952000, (int)total, "three core districts = 59 500 m2 on the 0.25 m grid");
            double pct = 100.0 * empty / total;
            Assert.IsTrue(pct <= 6.0, "v5 core empty <= 6 % of core area (was " + pct.ToString("F2") + " %, " + empty + " of " + total + " cells)");
        }

        // ---- F1 procedural towns: realistic denser districts -----------------------------------

        [Test]
        public void F1CityGenerator_DenserTowns_AllCities_Deterministic_AndMonotonicWithTier()
        {
            string[] ids = { "red_mesa", "millport", "st_jude", "timberline", "cedar_crest", "caldera", "new_york" };
            int[] tiers = { 2, 3, 4, 5, 6, 7, 8 };
            int[] minBuildings = { 34, 100, 100, 145, 145, 185, 280 };
            int prev = 0;
            for (int c = 0; c < ids.Length; c++)
            {
                GeneratedCityLayout g = F1CityGenerator.Generate(ids[c], tiers[c]);
                GeneratedCityLayout r = F1CityGenerator.Generate(ids[c], tiers[c]);
                Assert.AreEqual(g.buildings.Count, r.buildings.Count, ids[c] + " deterministic count");
                Assert.AreEqual(g.roads.Count, r.roads.Count, ids[c] + " deterministic roads");
                Assert.AreEqual(5, g.districts.Count, ids[c] + " keeps 5 districts");
                Assert.GreaterOrEqual(g.buildings.Count, minBuildings[c], ids[c] + " building density at tier " + tiers[c]);
                Assert.Greater(g.buildings.Count, prev, ids[c] + " count grows with tier (" + g.buildings.Count + " vs " + prev + ")");
                prev = g.buildings.Count;

                float halfW = g.totalWidth * 0.5f + 0.01f, halfD = g.totalDepth * 0.5f + 0.01f;
                int[] levelCounts = new int[6];
                int[] kindCounts = new int[6];
                for (int i = 0; i < g.buildings.Count; i++)
                {
                    CityBuildingSpec b = g.buildings[i];
                    Assert.IsTrue(b.width >= 3.3f && b.depth >= 3.3f, ids[c] + " building footprint sane");
                    Assert.IsTrue(b.stories >= 1 && b.height > 0f, ids[c] + " building height sane");
                    Assert.IsTrue(b.worldX - b.width * 0.5f >= -halfW && b.worldX + b.width * 0.5f <= halfW
                        && b.worldZ - b.depth * 0.5f >= -halfD && b.worldZ + b.depth * 0.5f <= halfD, ids[c] + " building " + i + " inside world bounds");
                    Assert.IsTrue(b.districtUnlockLevel >= 1 && b.districtUnlockLevel <= 5, ids[c] + " building district level");
                    Assert.AreEqual(g.districts[b.districtUnlockLevel - 1].name, b.districtName, ids[c] + " district name matches level");
                    Assert.IsTrue(System.Math.Max(System.Math.Abs(b.worldX), System.Math.Abs(b.worldZ)) > g.sizeSpec.lotSize * 1.1f, ids[c] + " plaza stays open");
                    levelCounts[b.districtUnlockLevel]++;
                    kindCounts[(int)b.district]++;
                    // determinism field by field
                    if (i < r.buildings.Count)
                    {
                        Assert.AreEqual(b.worldX, r.buildings[i].worldX, 1e-4f, ids[c] + " deterministic X");
                        Assert.AreEqual(b.worldZ, r.buildings[i].worldZ, 1e-4f, ids[c] + " deterministic Z");
                        Assert.AreEqual(b.stories, r.buildings[i].stories, ids[c] + " deterministic stories");
                        Assert.AreEqual(b.height, r.buildings[i].height, 1e-4f, ids[c] + " deterministic height");
                    }
                }
                for (int lv = 1; lv <= 5; lv++)
                {
                    Assert.Greater(levelCounts[lv], 0, ids[c] + " district level " + lv + " populated");
                    Assert.AreEqual(levelCounts[lv], g.districts[lv - 1].buildingCount, ids[c] + " district buildingCount matches layout");
                }
                // no two buildings overlap inside a cell row (same-cell neighbours keep a gap or touch cleanly)
                for (int i = 0; i < g.buildings.Count; i++)
                {
                    CityBuildingSpec a = g.buildings[i];
                    for (int j = i + 1; j < g.buildings.Count; j++)
                    {
                        CityBuildingSpec b = g.buildings[j];
                        bool overlapX = System.Math.Abs(a.worldX - b.worldX) < (a.width + b.width) * 0.5f - 0.001f;
                        bool overlapZ = System.Math.Abs(a.worldZ - b.worldZ) < (a.depth + b.depth) * 0.5f - 0.001f;
                        Assert.IsFalse(overlapX && overlapZ, ids[c] + " buildings " + i + " and " + j + " overlap");
                    }
                    for (int ri = 0; ri < g.roads.Count; ri++)
                    {
                        RoadArterySpec rd = g.roads[ri];
                        float rx0 = rd.isEastWest ? -rd.length * 0.5f : rd.centerCoord - rd.width * 0.5f;
                        float rx1 = rd.isEastWest ? rd.length * 0.5f : rd.centerCoord + rd.width * 0.5f;
                        float rz0 = rd.isEastWest ? rd.centerCoord - rd.width * 0.5f : -rd.length * 0.5f;
                        float rz1 = rd.isEastWest ? rd.centerCoord + rd.width * 0.5f : rd.length * 0.5f;
                        Assert.IsFalse(a.worldX - a.width * 0.5f < rx1 && a.worldX + a.width * 0.5f > rx0
                            && a.worldZ - a.depth * 0.5f < rz1 && a.worldZ + a.depth * 0.5f > rz0,
                            ids[c] + " building " + i + " overlaps road " + rd.roadName);
                    }
                }
                // skyline read: tall towers exist, residential/industrial kinds present where expected
                int towers = kindCounts[(int)CityDistrictKind.DowntownTower];
                Assert.Greater(towers, 0, ids[c] + " has towers");
                Assert.Greater(kindCounts[(int)CityDistrictKind.Residential], 0, ids[c] + " has residential buildings");
                Assert.Greater(kindCounts[(int)CityDistrictKind.Industrial], 0, ids[c] + " has industrial buildings");
            }
            Assert.Greater(F1CityGenerator.Generate("new_york", 8).buildings.Count, 280, "New York is a dense metropolis");
        }
    }
}
