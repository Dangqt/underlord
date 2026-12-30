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
            Assert.GreaterOrEqual(a.buildings.Count, 320);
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
            Assert.GreaterOrEqual(L.buildings.Count, 320);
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
                switch (b.kind)
                {
                    case TownLotKind.RowShop: minW = 7f; maxW = 13f; minD = 14f; maxD = 20f; break;
                    case TownLotKind.Townhouse: minW = 7f; maxW = 10f; minD = 12f; maxD = 16f; break;
                    case TownLotKind.Apartment: minW = 12f; maxW = 20f; minD = 16f; maxD = 24f; break;
                    case TownLotKind.Tower: minW = 18f; maxW = 26f; minD = 18f; maxD = 26f; break;
                    case TownLotKind.Warehouse: minW = 18f; maxW = 30f; minD = 16f; maxD = 24f; break;
                    default: minW = 11f; maxW = 13f; minD = 11f; maxD = 14f; break;
                }
                Assert.IsTrue(width >= minW - 1e-3f && width <= maxW + 1e-3f, b.kind + " width " + width + " outside " + minW + ".." + maxW);
                Assert.IsTrue(depth >= minD - 1e-3f && depth <= maxD + 1e-3f, b.kind + " depth " + depth + " outside " + minD + ".." + maxD);
            }

            Assert.GreaterOrEqual(L.buildings.Count, 320, "dense plan total (was 126)");
            Assert.Less(L.buildings.Count, 2000, "plan stays bounded / O(n^2)-light");
            Assert.GreaterOrEqual(houses, 120, "real-house lots (houseKey 1..64)");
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
    }
}
