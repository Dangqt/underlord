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
            Assert.GreaterOrEqual(a.buildings.Count, 520);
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
            // pocket lots are deterministic too
            Assert.AreEqual(a.pocketLots.Count, b.pocketLots.Count);
            Assert.Greater(a.pocketLots.Count, 0, "pocket lots populated");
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
                Assert.IsTrue(r.minX >= L.worldBounds.minX && r.maxX <= L.worldBounds.maxX && r.minZ >= L.worldBounds.minZ && r.maxZ <= L.worldBounds.maxZ,
                    "building " + i + " inside world bounds");
                for (int s = 0; s < L.streets.Count; s++) Assert.IsFalse(r.Overlaps(L.streets[s].rect, 3f), "building " + i + " on street " + L.streets[s].name + " (3 m clearance)");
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
            // dense plan: relational count instead of the old hardcoded 126 filler lots
            Assert.GreaterOrEqual(L.buildings.Count, 520);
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

        // ---- Dense town plan contract (spec: docs/team/ashford-rework-visual-spec.md section 1) ----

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
                bool facesZ = b.yaw == 0f || b.yaw == 180f;
                float depth = facesZ ? b.rect.Depth : b.rect.Width;
                float width = facesZ ? b.rect.Width : b.rect.Depth;
                float minW, maxW, minD, maxD;
                if (b.isInfill)
                {
                    // Narrow infill footprints (small row/garage/workshop/house infill).
                    switch (b.kind)
                    {
                        case TownLotKind.RowShop: minW = 6f; maxW = 9f; minD = 10f; maxD = 14f; break;
                        case TownLotKind.Townhouse: minW = 6f; maxW = 9f; minD = 10f; maxD = 14f; break;
                        case TownLotKind.Apartment: minW = 12f; maxW = 16f; minD = 14f; maxD = 18f; break;
                        case TownLotKind.Tower: minW = 18f; maxW = 22f; minD = 18f; maxD = 22f; break;
                        case TownLotKind.Warehouse: minW = 8f; maxW = 14f; minD = 8f; maxD = 12f; break;
                        default: minW = 9f; maxW = 11f; minD = 9f; maxD = 12f; break;
                    }
                }
                else
                {
                    switch (b.kind)
                    {
                        case TownLotKind.RowShop: minW = 7f; maxW = 13f; minD = 14f; maxD = 20f; break;
                        case TownLotKind.Townhouse: minW = 7f; maxW = 10f; minD = 12f; maxD = 16f; break;
                        case TownLotKind.Apartment: minW = 12f; maxW = 20f; minD = 16f; maxD = 24f; break;
                        case TownLotKind.Tower: minW = 18f; maxW = 26f; minD = 18f; maxD = 26f; break;
                        case TownLotKind.Warehouse: minW = 18f; maxW = 30f; minD = 16f; maxD = 24f; break;
                        default: minW = 11f; maxW = 13f; minD = 11f; maxD = 14f; break;
                    }
                }
                Assert.IsTrue(width >= minW - 1e-3f && width <= maxW + 1e-3f, b.kind + " width " + width + " outside " + minW + ".." + maxW);
                Assert.IsTrue(depth >= minD - 1e-3f && depth <= maxD + 1e-3f, b.kind + " depth " + depth + " outside " + minD + ".." + maxD);
            }

            Assert.GreaterOrEqual(L.buildings.Count, 520, "infilled dense plan total (was 406 before infill, 126 originally)");
            Assert.Less(L.buildings.Count, 2000, "plan stays bounded / O(n^2)-light");
            Assert.GreaterOrEqual(houses, 150, "real-house lots (houseKey 1..64)");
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
                // Frontage lots sit 3.1 m off the asphalt, so their centre is < 16 m from the street edge.
                float edgeGap = dist - ((facesZ ? b.rect.Depth : b.rect.Width) * 0.5f);
                if (edgeGap < 4.5f) nearFront++;
            }
            // The plan is frontage-first: most lots are frontage rows (the rest are back-fill rows).
            Assert.Greater(nearFront, L.buildings.Count / 2, "frontage lots dominate the plan");
            Assert.IsTrue(maxDist < 200f, "max first-street distance " + maxDist);
        }

        // ---- Infill pass + pocket lots contract ------------------------------------------------

        [Test]
        public void InfillLots_AreNarrowRealisticGapFillers()
        {
            GrandTownLayout L = Make();
            int infill = 0, infillHouses = 0, infillWarehouses = 0, infillRow = 0;
            int[] infillPerDistrict = new int[L.districts.Count];
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownBuildingLot b = L.buildings[i];
                if (!b.isInfill) continue;
                infill++;
                infillPerDistrict[b.districtIndex]++;
                bool facesZ = b.yaw == 0f || b.yaw == 180f;
                float width = facesZ ? b.rect.Width : b.rect.Depth;
                float depth = facesZ ? b.rect.Depth : b.rect.Width;
                // Width is the street frontage: narrow row/townhouse, small house, garage/workshop.
                Assert.IsTrue(width >= 6f - 1e-3f, "infill width >= 6 m");
                Assert.IsTrue(width <= 22f + 1e-3f, "infill width <= 22 m");
                Assert.IsTrue(depth >= 4.8f - 1e-3f, "infill depth >= 4.8 m");
                if (b.kind == TownLotKind.House) { infillHouses++; Assert.IsTrue(width >= 9f - 1e-3f && width <= 11f + 1e-3f, "house infill width 9..11"); Assert.IsTrue(depth >= 9f - 1e-3f && depth <= 12f + 1e-3f, "house infill depth 9..12"); Assert.IsTrue(b.themeId == "motel" || b.themeId == "suburb", "house infill only in motel/suburb"); }
                if (b.kind == TownLotKind.Warehouse) { infillWarehouses++; Assert.IsTrue(width >= 8f - 1e-3f && width <= 14f + 1e-3f, "workshop infill width 8..14"); Assert.IsTrue(depth >= 8f - 1e-3f && depth <= 12f + 1e-3f, "workshop infill depth 8..12"); Assert.IsTrue(b.themeId == "industrial" || b.themeId == "waterfront", "workshop infill only in industrial/waterfront"); }
                if (b.kind == TownLotKind.RowShop || b.kind == TownLotKind.Townhouse) { infillRow++; }
            }
            Assert.GreaterOrEqual(infill, 100, "infill pass adds a substantial number of lots");
            Assert.Greater(infillHouses, 0, "house infill present in motel/suburb");
            Assert.Greater(infillWarehouses, 0, "small workshop infill present in industrial/waterfront");
            Assert.Greater(infillRow, 0, "narrow row shop / townhouse infill present");
            for (int d = 0; d < L.districts.Count; d++)
                Assert.Greater(infillPerDistrict[d], 0, "infill in every district: " + L.districts[d].id);
        }

        [Test]
        public void PocketLots_Valid_NonOverlapping_AndBounded()
        {
            GrandTownLayout L = Make();
            Assert.Greater(L.pocketLots.Count, 0, "pocket lots populated");
            Assert.LessOrEqual(L.pocketLots.Count, 25, "at most 25 pocket lots");
            int parks = 0, parking = 0;
            for (int i = 0; i < L.pocketLots.Count; i++)
            {
                TownPocketSpec p = L.pocketLots[i];
                Assert.IsTrue(p.kind == "park" || p.kind == "parking", "pocket kind " + p.kind);
                if (p.kind == "park") parks++; else parking++;
                TownRect r = p.rect;
                Assert.IsTrue(r.Width >= 4.8f - 1e-3f && r.Depth >= 4.8f - 1e-3f, "pocket lot is at least ~5 m each way");
                Assert.IsTrue(r.Width <= 10.5f + 1e-3f && r.Depth <= 9f + 1e-3f, "pocket lot stays small");
                Assert.IsTrue(r.minX >= L.worldBounds.minX && r.maxX <= L.worldBounds.maxX && r.minZ >= L.worldBounds.minZ && r.maxZ <= L.worldBounds.maxZ,
                    "pocket " + i + " inside world bounds");
                int di = L.DistrictAtPoint(r.CenterX, r.CenterZ);
                Assert.IsTrue(di >= 0, "pocket " + i + " in a district");
                Assert.AreEqual(di, L.DistrictAtPoint(r.minX, r.minZ), "pocket " + i + " corner district");
                Assert.AreEqual(di, L.DistrictAtPoint(r.maxX, r.maxZ), "pocket " + i + " corner district");
                for (int s = 0; s < L.streets.Count; s++) Assert.IsFalse(r.Overlaps(L.streets[s].rect, 2.5f), "pocket " + i + " on street " + L.streets[s].name);
                for (int q = 0; q < L.places.Count; q++) Assert.IsFalse(r.Overlaps(L.places[q].rect, 1f), "pocket " + i + " on place " + L.places[q].id);
                for (int q = 0; q < L.schemeLots.Count; q++) Assert.IsFalse(r.Overlaps(L.schemeLots[q].rect, 1.5f), "pocket " + i + " on scheme lot " + L.schemeLots[q].id);
                for (int w = 0; w < L.reworkSites.Count; w++) Assert.IsFalse(r.Overlaps(L.reworkSites[w].rect, 1f), "pocket " + i + " in rework site " + L.reworkSites[w].id);
                for (int b = 0; b < L.buildings.Count; b++) Assert.IsFalse(r.Overlaps(L.buildings[b].rect, 0.25f), "pocket " + i + " overlaps building " + b);
                for (int j = i + 1; j < L.pocketLots.Count; j++) Assert.IsFalse(r.Overlaps(L.pocketLots[j].rect, 0.25f), "pockets " + i + " and " + j + " overlap");
            }
            Assert.Greater(parks, 0, "pocket parks present");
            Assert.Greater(parking, 0, "parking courts present");
        }

        [Test]
        public void InfillLots_KeepClearOfNeighbours()
        {
            GrandTownLayout L = Make();
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownBuildingLot b = L.buildings[i];
                if (!b.isInfill) continue;
                for (int j = 0; j < L.buildings.Count; j++)
                {
                    if (j == i) continue;
                    Assert.IsFalse(b.rect.Overlaps(L.buildings[j].rect, 0.25f), "infill lot " + i + " closer than 0.25 m to building " + j);
                }
                for (int p = 0; p < L.pocketLots.Count; p++)
                    Assert.IsFalse(b.rect.Overlaps(L.pocketLots[p].rect, 0.25f), "infill lot " + i + " closer than 0.25 m to pocket " + p);
            }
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
                                    if (px >= L.streets[s].rect.minX - 3f && px <= L.streets[s].rect.maxX + 3f
                                        && pz >= L.streets[s].rect.minZ - 3f && pz <= L.streets[s].rect.maxZ + 3f) blocked = true;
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
