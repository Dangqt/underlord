using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Engine-free checks for the Grand Town contract (GrandTownPlan) and its runtime consumers:
    ///   - pure plan checks: counts, goal bounds, the dissolved old block (the authored 120x60 block is now
    ///     crossed by Main St / Old Town West / East Street / Old Town South / Old Town North), the five
    ///     reserved reworkSites (docs/team/ashford-rework-spec.md), scheme-lot orientation vs. the
    ///     SchemeBuildingsGrandA adapter math, district gates (5 gated districts; motel_row gate at (140,30)
    ///     on Main St East), landmarks, places and the sidewalk strip cut algorithm (seams at the new core);
    ///   - source guards (File.ReadAllText) on GrandTownBuilder.cs / SchemeBuildingsGrandA.cs for the
    ///     constants and invariants that only exist in the Unity-side MonoBehaviour code.
    /// Runs in Tools/CoreVerifier (no UnityEngine reference) and in Unity EditMode.
    /// </summary>
    [TestFixture]
    public class GrandTownLayoutTests
    {
        private const string BuilderPath = "Assets/_Project/Scripts/Gameplay/Presentation/GrandTownBuilder.cs";
        private const string KitPath = "Assets/_Project/Scripts/Gameplay/Presentation/TownBuildingKit.cs";
        private const string SchemeAPath = "Assets/_Project/Scripts/Gameplay/Presentation/SchemeBuildingsGrandA.cs";
        private const float SidewalkWidth = 2f;
        private const float LotGroundY = 0.02f;
        private const float Eps = 1e-3f;

        private static GrandTownLayout Make() { return GrandTownPlan.Build("ashford", 1234); }

        // ------------------------------------------------------------------ helpers

        private static string FindProjectFile(string relative)
        {
            List<string> starts = new List<string> { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < starts.Count; s++)
            {
                DirectoryInfo dir = null;
                try { dir = new DirectoryInfo(starts[s]); } catch (Exception) { dir = null; }
                for (int up = 0; up < 10 && dir != null; up++, dir = dir.Parent)
                {
                    string a = Path.Combine(dir.FullName, relative);
                    if (File.Exists(a)) return a;
                    string b = Path.Combine(dir.FullName, "game", relative);
                    if (File.Exists(b)) return b;
                }
            }
            return null;
        }

        private static string ReadSource(string relative)
        {
            string path = FindProjectFile(relative);
            Assert.IsNotNull(path, relative + " on disk");
            string code = File.ReadAllText(path);
            Assert.IsNotNull(code);
            Assert.Greater(code.Length, 100, relative + " not empty");
            return code;
        }

        private static bool Has(string code, string token)
        {
            return code.IndexOf(token, StringComparison.Ordinal) >= 0;
        }

        private static int CountOf(string code, string token)
        {
            int n = 0, i = 0;
            while (true)
            {
                int k = code.IndexOf(token, i, StringComparison.Ordinal);
                if (k < 0) break;
                n++;
                i = k + token.Length;
            }
            return n;
        }

        private static string Between(string code, string from, string to)
        {
            int a = code.IndexOf(from, StringComparison.Ordinal);
            Assert.IsTrue(a >= 0, "source contains " + from);
            int b = code.IndexOf(to, a + from.Length, StringComparison.Ordinal);
            Assert.IsTrue(b > a, "source contains " + to + " after " + from);
            return code.Substring(a, b - a);
        }

        // Forward vector of a yaw in the plan convention: 0 = +Z, 90 = +X, 180 = -Z, 270 = -X.
        private static void Forward(float yaw, out float fx, out float fz)
        {
            int q = ((int)Math.Round(yaw / 90f) % 4 + 4) % 4;
            fx = q == 1 ? 1f : (q == 3 ? -1f : 0f);
            fz = q == 0 ? 1f : (q == 2 ? -1f : 0f);
        }

        // Exact port of SchemeBuildingsGrandA.TryResolveLot's frame math.
        private static void AdapterFrame(SchemeLotSpec lot, out float cx, out float cz, out float w, out float d, out float yaw, out float y, out int level)
        {
            bool sideways = Math.Abs(lot.yaw - 90f) < 1f || Math.Abs(lot.yaw - 270f) < 1f;
            cx = lot.rect.CenterX;
            cz = lot.rect.CenterZ;
            w = sideways ? lot.rect.Depth : lot.rect.Width;
            d = sideways ? lot.rect.Width : lot.rect.Depth;
            yaw = lot.yaw;
            y = LotGroundY;
            level = lot.unlockLevel;
        }

        private struct Strip { public float x0, x1, z0, z1; public string street; }

        private static bool Overlap(float ax0, float ax1, float az0, float az1, float bx0, float bx1, float bz0, float bz1, float eps)
        {
            return ax0 < bx1 - eps && ax1 > bx0 + eps && az0 < bz1 - eps && az1 > bz0 + eps;
        }

        // Penetration depth of two axis-aligned rects (0 when they do not overlap).
        private static float OverlapDepth(float ax0, float ax1, float az0, float az1, float bx0, float bx1, float bz0, float bz1)
        {
            float dx = Math.Min(ax1, bx1) - Math.Max(ax0, bx0);
            float dz = Math.Min(az1, bz1) - Math.Max(az0, bz0);
            if (dx <= 0f || dz <= 0f) return 0f;
            return Math.Min(dx, dz);
        }

        private static TownReworkSite Site(GrandTownLayout L, string id)
        {
            for (int i = 0; i < L.reworkSites.Count; i++) if (L.reworkSites[i].id == id) return L.reworkSites[i];
            Assert.Fail("missing rework site " + id);
            return null;
        }

        private static void AssertRect(TownRect r, float minX, float minZ, float maxX, float maxZ, string what)
        {
            Assert.AreEqual(minX, r.minX, Eps, what + " minX");
            Assert.AreEqual(minZ, r.minZ, Eps, what + " minZ");
            Assert.AreEqual(maxX, r.maxX, Eps, what + " maxX");
            Assert.AreEqual(maxZ, r.maxZ, Eps, what + " maxZ");
        }

        private static bool HasSlab(List<Strip> slabs, string street, float x0, float x1, float z0, float z1)
        {
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                if (a.street == street && Math.Abs(a.x0 - x0) < Eps && Math.Abs(a.x1 - x1) < Eps
                    && Math.Abs(a.z0 - z0) < Eps && Math.Abs(a.z1 - z1) < Eps) return true;
            }
            return false;
        }

        // Exact port of GrandTownBuilder.BuildSidewalkStrips + Subtract.
        private static List<Strip> BuildSlabs(GrandTownLayout L)
        {
            List<Strip> slabs = new List<Strip>();
            List<StreetSpec> streets = L.streets;
            for (int i = 0; i < streets.Count; i++)
            {
                StreetSpec s = streets[i];
                float sx0 = s.eastWest ? s.rect.minX : s.rect.minX - SidewalkWidth;
                float sx1 = s.eastWest ? s.rect.maxX : s.rect.maxX + SidewalkWidth;
                float sz0 = s.eastWest ? s.rect.minZ - SidewalkWidth : s.rect.minZ;
                float sz1 = s.eastWest ? s.rect.maxZ + SidewalkWidth : s.rect.maxZ;
                float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
                float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
                List<float[]> spans = new List<float[]> { new float[] { a0, a1 } };
                for (int j = 0; j < streets.Count; j++)
                {
                    StreetSpec o = streets[j];
                    if (ReferenceEquals(o, s)) continue;
                    if (o.eastWest == s.eastWest) continue;
                    float oa0, oa1;
                    if (s.eastWest) { oa0 = o.rect.minX - SidewalkWidth; oa1 = o.rect.maxX + SidewalkWidth; }
                    else { oa0 = o.rect.minZ - SidewalkWidth; oa1 = o.rect.maxZ + SidewalkWidth; }
                    bool crosses;
                    if (s.eastWest)
                    {
                        float oLo = o.rect.minZ - SidewalkWidth, oHi = o.rect.maxZ + SidewalkWidth;
                        crosses = oLo < sz1 + 0.01f && oHi > sz0 - 0.01f;
                    }
                    else
                    {
                        float oLo = o.rect.minX - SidewalkWidth, oHi = o.rect.maxX + SidewalkWidth;
                        crosses = oLo < sx1 + 0.01f && oHi > sx0 - 0.01f;
                    }
                    if (crosses)
                    {
                        List<float[]> res = new List<float[]>();
                        for (int k = 0; k < spans.Count; k++)
                        {
                            float a = spans[k][0], b = spans[k][1];
                            if (oa1 <= a || oa0 >= b) { res.Add(new float[] { a, b }); continue; }
                            if (oa0 > a + 0.01f) res.Add(new float[] { a, oa0 });
                            if (oa1 < b - 0.01f) res.Add(new float[] { oa1, b });
                        }
                        spans = res;
                    }
                    if (spans.Count == 0) break;
                }
                for (int k = 0; k < spans.Count; k++)
                {
                    float p0 = spans[k][0], p1 = spans[k][1];
                    if (p1 - p0 < 0.5f) continue;
                    for (int side = 0; side < 2; side++)
                    {
                        float bandLo = side == 0 ? (s.eastWest ? s.rect.minZ - SidewalkWidth : s.rect.minX - SidewalkWidth)
                                                 : (s.eastWest ? s.rect.maxZ : s.rect.maxX);
                        float bandHi = bandLo + SidewalkWidth;
                        Strip st = new Strip();
                        if (s.eastWest) { st.x0 = p0; st.x1 = p1; st.z0 = bandLo; st.z1 = bandHi; }
                        else { st.x0 = bandLo; st.x1 = bandHi; st.z0 = p0; st.z1 = p1; }
                        st.street = s.name;
                        slabs.Add(st);
                    }
                }
            }
            return slabs;
        }

        // ------------------------------------------------------------------ pure plan checks

        [Test]
        public void Layout_HasContractCounts_AndBounds()
        {
            GrandTownLayout L = Make();
            Assert.AreEqual("ashford", L.cityId);
            Assert.AreEqual(1234, L.seed);
            Assert.AreEqual(34, L.streets.Count);
            Assert.AreEqual(7, L.districts.Count);
            Assert.AreEqual(7, L.schemeLots.Count);
            Assert.AreEqual(7, L.places.Count);
            Assert.AreEqual(19, L.landmarks.Count);
            Assert.AreEqual(5, L.reworkSites.Count);
            // authoredBlock stays a data field (0,0)-(120,60) even though the old block is dissolved
            Assert.AreEqual(0f, L.authoredBlock.minX, 1e-4f);
            Assert.AreEqual(0f, L.authoredBlock.minZ, 1e-4f);
            Assert.AreEqual(120f, L.authoredBlock.maxX, 1e-4f);
            Assert.AreEqual(60f, L.authoredBlock.maxZ, 1e-4f);
            Assert.AreEqual(24f, L.mainStreetBand.minZ, 1e-4f);
            Assert.AreEqual(36f, L.mainStreetBand.maxZ, 1e-4f);
            Assert.AreEqual(-260f, L.worldBounds.minX, 1e-4f);
            Assert.AreEqual(-200f, L.worldBounds.minZ, 1e-4f);
            Assert.AreEqual(380f, L.worldBounds.maxX, 1e-4f);
            Assert.AreEqual(260f, L.worldBounds.maxZ, 1e-4f);

            // Dense-plan contract (relational: the old hardcoded 126-lot grid is gone): >= 320 lots, >= 120 real
            // houses, every district populated, valid kind/houseKey/rowIndex/themeId/yaw on every lot.
            Assert.GreaterOrEqual(L.buildings.Count, 320, "dense plan building lots");
            int houses = 0;
            int[] districtBuildings = new int[L.districts.Count];
            int[] kindCounts = new int[6];
            int[] yawCounts = new int[4];
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownBuildingLot b = L.buildings[i];
                Assert.IsTrue(b.districtIndex >= 0 && b.districtIndex < L.districts.Count, "building " + i + " district index");
                districtBuildings[b.districtIndex]++;
                int kind = (int)b.kind;
                Assert.IsTrue(kind >= 0 && kind <= 5, "building " + i + " kind " + b.kind + " is a valid TownLotKind");
                kindCounts[kind]++;
                if (b.kind == TownLotKind.House)
                {
                    houses++;
                    Assert.IsTrue(b.houseKey >= 1 && b.houseKey <= 64, "house lot " + i + " houseKey " + b.houseKey + " in 1..64");
                }
                else
                {
                    Assert.AreEqual(0, b.houseKey, "non-house lot " + i + " (" + b.kind + ") has houseKey 0");
                }
                Assert.AreEqual(L.districts[b.districtIndex].themeId, b.themeId, "building " + i + " themeId matches its district");
                Assert.IsTrue(b.rowIndex >= 0, "building " + i + " rowIndex >= 0");
                Assert.IsTrue(b.colorVariant >= 0 && b.colorVariant <= 5, "building " + i + " colorVariant 0..5");
                Assert.Greater(b.stories, 0, "building " + i + " stories");
                Assert.IsTrue(b.height > 0f, "building " + i + " height");
                // distribution across every yaw quadrant (front-face math must handle all four)
                int q = (int)Math.Round(b.yaw / 90f);
                Assert.IsTrue(q >= 0 && q <= 3 && Math.Abs(b.yaw - q * 90f) < 0.01f, "building " + i + " yaw " + b.yaw + " in 0/90/180/270");
                yawCounts[q % 4]++;
            }
            Assert.GreaterOrEqual(houses, 120, "real-house lots (kind == House)");
            Assert.AreEqual(houses, kindCounts[(int)TownLotKind.House], "house count consistent");
            for (int d = 0; d < L.districts.Count; d++)
                Assert.Greater(districtBuildings[d], 0, "district " + L.districts[d].id + " has at least one building");
            for (int q = 0; q < 4; q++) Assert.Greater(yawCounts[q], 0, "buildings with yaw " + (q * 90));
        }

        [Test]
        public void ReworkSites_AreReserved_FromStreetsBuildingsLotsPlaces_AndMatchTheSpec()
        {
            GrandTownLayout L = Make();
            Assert.AreEqual(5, L.reworkSites.Count);
            string[] ids = { "motel", "row_a", "carwash", "kiosks", "shroom" };
            float[] rects =
            {
                60f, -7.5f, 112f, 13.5f,   // motel: relocated Motel + Grow room
                8f, 37f, 65f, 59.5f,       // row_a: Rusty Spur + alley still + Hardware + diner gap
                8f, 6f, 37f, 23f,          // carwash
                39f, 14f, 65f, 23f,        // kiosks: Vape, Chop, Kitchen Lab, Press, warehouse/hands
                69f, 71f, 77f, 78f         // shroom: Shroom Cellar
            };
            for (int w = 0; w < ids.Length; w++)
            {
                TownReworkSite site = Site(L, ids[w]);
                Assert.IsNotNull(site, "rework site " + ids[w]);
                AssertRect(site.rect, rects[w * 4], rects[w * 4 + 1], rects[w * 4 + 2], rects[w * 4 + 3], "rework site " + ids[w]);
            }
            for (int w = 0; w < L.reworkSites.Count; w++)
            {
                TownReworkSite site = L.reworkSites[w];
                TownRect r = site.rect;
                // inside world bounds
                Assert.IsTrue(r.minX >= L.worldBounds.minX && r.maxX <= L.worldBounds.maxX
                    && r.minZ >= L.worldBounds.minZ && r.maxZ <= L.worldBounds.maxZ, site.id + " inside world bounds");
                // inside one district: all four corners resolve to the same district as the centre (Old Town)
                int di = L.DistrictAtPoint(r.CenterX, r.CenterZ);
                Assert.AreEqual(0, di, site.id + " sits in Old Town");
                Assert.AreEqual(di, L.DistrictAtPoint(r.minX, r.minZ), site.id + " corner in its district");
                Assert.AreEqual(di, L.DistrictAtPoint(r.maxX, r.minZ), site.id + " corner in its district");
                Assert.AreEqual(di, L.DistrictAtPoint(r.minX, r.maxZ), site.id + " corner in its district");
                Assert.AreEqual(di, L.DistrictAtPoint(r.maxX, r.maxZ), site.id + " corner in its district");
                // no plan street asphalt, building, place or scheme lot inside a rework site
                for (int s = 0; s < L.streets.Count; s++)
                    Assert.IsFalse(r.Overlaps(L.streets[s].rect, 0f), site.id + " overlaps street " + L.streets[s].name);
                for (int b = 0; b < L.buildings.Count; b++)
                    Assert.IsFalse(r.Overlaps(L.buildings[b].rect, 0f), site.id + " overlaps building " + b + " (" + L.buildings[b].rect.minX + "," + L.buildings[b].rect.minZ + ")");
                for (int p = 0; p < L.places.Count; p++)
                    Assert.IsFalse(r.Overlaps(L.places[p].rect, 0f), site.id + " overlaps place " + L.places[p].id);
                for (int k = 0; k < L.schemeLots.Count; k++)
                    Assert.IsFalse(r.Overlaps(L.schemeLots[k].rect, 0f), site.id + " overlaps " + L.schemeLots[k].id);
                for (int k = w + 1; k < L.reworkSites.Count; k++)
                    Assert.IsFalse(r.Overlaps(L.reworkSites[k].rect, 0f), site.id + " overlaps " + L.reworkSites[k].id);
            }
            // the new core streets run BETWEEN the sites (Motel row_a strip / kiosk strip south of Main St)
            TownRect row = Site(L, "row_a").rect;
            Assert.IsTrue(Site(L, "carwash").rect.maxZ <= row.minZ, "carwash row south of row_a");
            Assert.IsTrue(Site(L, "kiosks").rect.minX >= Site(L, "carwash").rect.maxX, "kiosk strip east of the car wash");
        }

        [Test]
        public void NewCoreStreets_CrossTheDissolvedOldBlock_AndSeam()
        {
            GrandTownLayout L = Make();
            Assert.AreEqual(34, L.streets.Count);

            StreetSpec west = L.StreetByName("Main St West");
            StreetSpec main = L.StreetByName("Main St");
            StreetSpec east = L.StreetByName("Main St East");
            Assert.IsNotNull(west); Assert.IsNotNull(main); Assert.IsNotNull(east);
            // Main St centre segment (0,24)-(120,36) sits exactly in the old block and seams both neighbours
            AssertRect(main.rect, 0f, 24f, 120f, 36f, "Main St");
            Assert.AreEqual(30f, main.centerCoord, Eps);
            Assert.AreEqual(12f, main.width, Eps);
            Assert.IsTrue(main.eastWest);
            Assert.AreEqual(1, main.unlockLevel);
            AssertRect(west.rect, -100f, 24f, 0f, 36f, "Main St West");
            AssertRect(east.rect, 120f, 24f, 250f, 36f, "Main St East");
            Assert.AreEqual(2, east.unlockLevel, "Main St East stays gated at Motel Row (level 2)");
            Assert.AreEqual(west.rect.maxX, main.rect.minX, Eps, "Main St abuts Main St West at x=0");
            Assert.AreEqual(main.rect.maxX, east.rect.minX, Eps, "Main St abuts Main St East at x=120");
            Assert.AreEqual(west.centerCoord, main.centerCoord, Eps, "one continuous Main Street centre line");
            Assert.AreEqual(east.centerCoord, main.centerCoord, Eps);
            Assert.AreEqual(west.rect.minZ, main.rect.minZ, Eps, "same asphalt band across the seams");
            Assert.AreEqual(main.rect.maxZ, east.rect.maxZ, Eps);
            AssertRect(main.rect, L.mainStreetBand.minX, L.mainStreetBand.minZ, L.mainStreetBand.maxX, L.mainStreetBand.maxZ, "Main St == mainStreetBand");

            // the four new Old Town streets (all level 1)
            StreetSpec south = L.StreetByName("Old Town South");
            StreetSpec north = L.StreetByName("Old Town North");
            StreetSpec oldWest = L.StreetByName("Old Town West");
            StreetSpec eastSt = L.StreetByName("East Street");
            Assert.IsNotNull(south); Assert.IsNotNull(north); Assert.IsNotNull(oldWest); Assert.IsNotNull(eastSt);
            AssertRect(south.rect, -100f, -19f, 170f, -9f, "Old Town South");
            Assert.AreEqual(10f, south.width, Eps); Assert.IsTrue(south.eastWest); Assert.AreEqual(1, south.unlockLevel);
            Assert.AreEqual(-14f, south.centerCoord, Eps);
            AssertRect(north.rect, -50f, 60f, 170f, 70f, "Old Town North");
            Assert.AreEqual(10f, north.width, Eps); Assert.IsTrue(north.eastWest); Assert.AreEqual(1, north.unlockLevel);
            Assert.AreEqual(65f, north.centerCoord, Eps);
            AssertRect(oldWest.rect, -6f, -60f, 6f, 110f, "Old Town West");
            Assert.AreEqual(12f, oldWest.width, Eps); Assert.IsFalse(oldWest.eastWest); Assert.AreEqual(1, oldWest.unlockLevel);
            Assert.AreEqual(0f, oldWest.centerCoord, Eps);
            AssertRect(eastSt.rect, 114f, -60f, 126f, 110f, "East Street");
            Assert.AreEqual(12f, eastSt.width, Eps); Assert.IsFalse(eastSt.eastWest); Assert.AreEqual(1, eastSt.unlockLevel);
            Assert.AreEqual(120f, eastSt.centerCoord, Eps);

            // Old Town West (x=0) and East Street (x=120) cross the dissolved block north-south, Main St
            // crosses it east-west, and Old Town South / North cross both NS streets.
            Assert.IsTrue(oldWest.rect.Overlaps(L.authoredBlock, 0f), "Old Town West crosses the dissolved old block");
            Assert.IsTrue(eastSt.rect.Overlaps(L.authoredBlock, 0f), "East Street crosses the dissolved old block");
            Assert.IsTrue(main.rect.Overlaps(oldWest.rect, 0f) && main.rect.Overlaps(eastSt.rect, 0f), "Main St crosses Old Town West and East Street");
            Assert.IsTrue(oldWest.rect.Overlaps(south.rect, 0f) && eastSt.rect.Overlaps(south.rect, 0f), "Old Town South crosses both NS streets");
            Assert.IsTrue(oldWest.rect.Overlaps(north.rect, 0f) && eastSt.rect.Overlaps(north.rect, 0f), "Old Town North crosses both NS streets");
            Assert.IsTrue(west.rect.Overlaps(oldWest.rect, 0f) && east.rect.Overlaps(eastSt.rect, 0f), "Main St West/East cross Old Town West/East Street");
            // Old Town West runs between Old Town South and Old Town North; East Street too
            Assert.IsTrue(oldWest.rect.minZ <= south.rect.minZ && oldWest.rect.maxZ >= north.rect.maxZ, "Old Town West spans the Old Town block");
            Assert.IsTrue(eastSt.rect.minZ <= south.rect.minZ && eastSt.rect.maxZ >= north.rect.maxZ, "East Street spans the Old Town block");
        }

        [Test]
        public void SchemeLotAdapter_MatchesRealPlan_ForPackVapesChopShop()
        {
            GrandTownLayout L = Make();
            // lot_pack rect (-43,70)-(-25,92) yaw 270 lvl 1 (Downtown is open from the start)
            SchemeLotSpec pack = L.LotById("lot_pack");
            Assert.IsNotNull(pack);
            Assert.AreEqual(SchemeLotKind.Pack, pack.kind);
            Assert.AreEqual(-43f, pack.rect.minX, 1e-3f);
            Assert.AreEqual(70f, pack.rect.minZ, 1e-3f);
            Assert.AreEqual(-25f, pack.rect.maxX, 1e-3f);
            Assert.AreEqual(92f, pack.rect.maxZ, 1e-3f);
            Assert.AreEqual(270f, pack.yaw, 1e-3f);
            Assert.AreEqual(1, pack.unlockLevel);
            float cx, cz, w, d, yaw, y; int lvl;
            AdapterFrame(pack, out cx, out cz, out w, out d, out yaw, out y, out lvl);
            Assert.AreEqual(-34f, cx, 1e-3f);
            Assert.AreEqual(81f, cz, 1e-3f);
            Assert.AreEqual(22f, w, 1e-3f);   // sideways: rect depth (z 70..92)
            Assert.AreEqual(18f, d, 1e-3f);   // sideways: rect width (x -43..-25)
            Assert.AreEqual(270f, yaw, 1e-4f);
            Assert.AreEqual(0.02f, y, 1e-5f);
            Assert.AreEqual(1, lvl);

            // lot_vapes (178,70)-(196,92) yaw 270 lvl 2 (Motel Row unlocks at level 2)
            SchemeLotSpec vapes = L.LotById("lot_vapes");
            Assert.IsNotNull(vapes);
            Assert.AreEqual(SchemeLotKind.Vapes, vapes.kind);
            Assert.AreEqual(178f, vapes.rect.minX, 1e-3f);
            Assert.AreEqual(70f, vapes.rect.minZ, 1e-3f);
            Assert.AreEqual(196f, vapes.rect.maxX, 1e-3f);
            Assert.AreEqual(92f, vapes.rect.maxZ, 1e-3f);
            Assert.AreEqual(270f, vapes.yaw, 1e-3f);
            Assert.AreEqual(2, vapes.unlockLevel);
            AdapterFrame(vapes, out cx, out cz, out w, out d, out yaw, out y, out lvl);
            Assert.AreEqual(187f, cx, 1e-3f);
            Assert.AreEqual(81f, cz, 1e-3f);
            Assert.AreEqual(22f, w, 1e-3f);
            Assert.AreEqual(18f, d, 1e-3f);
            Assert.AreEqual(270f, yaw, 1e-4f);
            Assert.AreEqual(2, lvl);

            // lot_chopshop (259,-90)-(277,-68) yaw 270 lvl 4
            SchemeLotSpec chop = L.LotById("lot_chopshop");
            Assert.IsNotNull(chop);
            Assert.AreEqual(SchemeLotKind.ChopShop, chop.kind);
            Assert.AreEqual(259f, chop.rect.minX, 1e-3f);
            Assert.AreEqual(-90f, chop.rect.minZ, 1e-3f);
            Assert.AreEqual(277f, chop.rect.maxX, 1e-3f);
            Assert.AreEqual(-68f, chop.rect.maxZ, 1e-3f);
            Assert.AreEqual(270f, chop.yaw, 1e-3f);
            Assert.AreEqual(4, chop.unlockLevel);
            AdapterFrame(chop, out cx, out cz, out w, out d, out yaw, out y, out lvl);
            Assert.AreEqual(268f, cx, 1e-3f);
            Assert.AreEqual(-79f, cz, 1e-3f);
            Assert.AreEqual(22f, w, 1e-3f);
            Assert.AreEqual(18f, d, 1e-3f);
            Assert.AreEqual(270f, yaw, 1e-4f);
            Assert.AreEqual(4, lvl);
        }

        [Test]
        public void SchemeLotAdapter_AllLots_ComputeFrame_AndFrontFacesStreet()
        {
            GrandTownLayout L = Make();
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                SchemeLotSpec lot = L.schemeLots[i];
                float cx, cz, w, d, yaw, y; int lvl;
                AdapterFrame(lot, out cx, out cz, out w, out d, out yaw, out y, out lvl);
                Assert.AreEqual(lot.rect.CenterX, cx, 1e-4f, lot.id);
                Assert.AreEqual(lot.rect.CenterZ, cz, 1e-4f, lot.id);
                Assert.AreEqual(0.02f, y, 1e-5f, lot.id);
                Assert.AreEqual(lot.unlockLevel, lvl, lot.id);
                // every scheme lot is a 22 x 18 m lot: local width 22 (along the street), depth 18 (to the street)
                Assert.AreEqual(22f, w, 1e-3f, lot.id + " local width");
                Assert.AreEqual(18f, d, 1e-3f, lot.id + " local depth");
                // local frame stays inside the world-axis-aligned lot rect
                bool sideways = Math.Abs(yaw - 90f) < 1f || Math.Abs(yaw - 270f) < 1f;
                Assert.AreEqual(sideways, lot.rect.Depth > lot.rect.Width, lot.id + " sideways swap");
                Assert.AreEqual(lot.rect.Width, sideways ? d : w, 1e-3f, lot.id + " world X extent");
                Assert.AreEqual(lot.rect.Depth, sideways ? w : d, 1e-3f, lot.id + " world Z extent");
                // local +Z (front) must point at the lot's street
                float fx, fz;
                Forward(yaw, out fx, out fz);
                StreetSpec street = L.StreetByName(lot.streetName);
                Assert.IsNotNull(street, lot.id + " street " + lot.streetName);
                float frontX = cx + fx * d * 0.5f, frontZ = cz + fz * d * 0.5f;
                float backX = cx - fx * d * 0.5f, backZ = cz - fz * d * 0.5f;
                if (street.eastWest)
                {
                    // street runs along X at z = centerCoord: front must be closer to it than the back
                    Assert.IsTrue(Math.Abs(frontZ - street.centerCoord) < Math.Abs(backZ - street.centerCoord), lot.id + " front faces street");
                    Assert.AreEqual(0f, fx, 1e-4f, lot.id + " yaw must be 0/180 on an east-west street");
                }
                else
                {
                    Assert.IsTrue(Math.Abs(frontX - street.centerCoord) < Math.Abs(backX - street.centerCoord), lot.id + " front faces street");
                    Assert.AreEqual(0f, fz, 1e-4f, lot.id + " yaw must be 90/270 on a north-south street");
                }
                // and the front point must not cross the street's asphalt edge (2 m setback holds)
                if (street.eastWest)
                    Assert.IsTrue(street.centerCoord < lot.rect.CenterZ ? lot.rect.minZ <= frontZ : frontZ <= lot.rect.maxZ, lot.id + " front inside lot");
                else
                    Assert.IsTrue(street.centerCoord < lot.rect.CenterX ? lot.rect.minX <= frontX : frontX <= lot.rect.maxX, lot.id + " front inside lot");
            }
        }

        [Test]
        public void SchemeBuildingDepthCap_FitsInsideEveryLot()
        {
            GrandTownLayout L = Make();
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                SchemeLotSpec lot = L.schemeLots[i];
                float cx, cz, w, d, yaw, y; int lvl;
                AdapterFrame(lot, out cx, out cz, out w, out d, out yaw, out y, out lvl);
                // SchemeBuildingsGrandA: W = Min(f.w - 1, 14), D = Min(f.d - 1.5, 16.5); chop shop uses Min(f.d - 3, 16.5) with a <14 fallback.
                float W = Math.Min(w - 1f, 14f);
                float D = Math.Min(d - 1.5f, 16.5f);
                Assert.IsTrue(D > 0f && D <= 16.5f, lot.id + " D <= cap");
                Assert.IsTrue(D <= d - 1.5f + 1e-4f, lot.id + " D leaves 0.75 m front and back");
                Assert.IsTrue(W <= w - 1f + 1e-4f, lot.id + " W leaves 0.5 m each side");
                float zb = -d * 0.5f + 0.75f;
                float zf = zb + D;
                Assert.IsTrue(zf <= d * 0.5f - 0.75f + 1e-4f, lot.id + " front wall stays 0.75 m behind the lot edge");
                Assert.IsTrue(-zb <= d * 0.5f && zf >= -d * 0.5f, lot.id + " footprint inside lot");
                Assert.IsTrue(W * 0.5f <= w * 0.5f - 0.5f + 1e-4f, lot.id + " side walls inside lot");
                // the three Grand A buildings (pack / vapes / chop) all get the full 16.5 m depth cap
                if (lot.kind == SchemeLotKind.Pack || lot.kind == SchemeLotKind.Vapes)
                {
                    Assert.AreEqual(16.5f, D, 1e-4f, lot.id + " D (cap)");
                }
                if (lot.kind == SchemeLotKind.ChopShop)
                {
                    // chop shop trades 3 m for a front apron, falls back to d - 1.5 only when that drops below 14 m
                    float chopD = Math.Min(d - 3f, 16.5f);
                    if (chopD < 14f) chopD = Math.Min(d - 1.5f, 16.5f);
                    Assert.AreEqual(15f, chopD, 1e-4f, lot.id + " chop D");
                    Assert.IsTrue(chopD >= 14f && chopD <= 16.5f, lot.id + " chop D in [14, 16.5]");
                }
            }
        }

        [Test]
        public void EveryGate_SitsOnAnUnlockLevelAboveOneDistrict()
        {
            GrandTownLayout L = Make();
            int gated = 0;
            for (int i = 0; i < L.districts.Count; i++)
            {
                DistrictSpec d = L.districts[i];
                if (d.unlockLevel <= 1)
                {
                    Assert.IsTrue(i == 0 || i == 1, "only the two open starting districts (Old Town + Downtown) are level 1");
                    Assert.IsTrue(d.id == "old_town" || d.id == "downtown", "level-1 districts are old_town and downtown");
                    continue;
                }
                gated++;
                Assert.IsTrue(L.DistrictAtPoint(d.gateX, d.gateZ) == i, d.id + " gate sits inside its own district bounds");
                Assert.Greater(d.unlockLevel, 1, d.id);
                Assert.IsTrue(d.gateSpan >= 6f, d.id + " span");
            }
            Assert.AreEqual(5, gated, "5 level-gated districts (Motel Row 2, Cannery 3, Foundry 4, Hillside 5, Skyline 6)");
            // landmarks carry exactly one gate marker per gated district
            int gateMarks = 0;
            for (int i = 0; i < L.landmarks.Count; i++) if (L.landmarks[i].category == "gate") gateMarks++;
            Assert.AreEqual(5, gateMarks);
        }

        [Test]
        public void EveryGate_SpansItsRoad_AndBarrierBlocksTheRoadAxis()
        {
            GrandTownLayout L = Make();
            int checkedGates = 0;
            for (int i = 0; i < L.districts.Count; i++)
            {
                DistrictSpec d = L.districts[i];
                if (d.unlockLevel <= 1) continue;
                // Find the street the gate stands on: same axis, same centre line, gate coordinate inside its span.
                StreetSpec on = null;
                for (int j = 0; j < L.streets.Count; j++)
                {
                    StreetSpec s = L.streets[j];
                    if (s.eastWest != d.gateOnEastWestRoad) continue;
                    if (on != null && s.width > on.width) continue; // prefer the wider road at a shared center line
                    if (s.eastWest)
                    {
                        if (Math.Abs(s.centerCoord - d.gateZ) < 0.01f && d.gateX >= s.rect.minX && d.gateX <= s.rect.maxX) on = s;
                    }
                    else
                    {
                        if (Math.Abs(s.centerCoord - d.gateX) < 0.01f && d.gateZ >= s.rect.minZ && d.gateZ <= s.rect.maxZ) on = s;
                    }
                }
                Assert.IsNotNull(on, d.id + " gate stands on a street of the declared axis");
                Assert.IsTrue(on.eastWest == d.gateOnEastWestRoad);
                Assert.AreEqual(on.width, d.gateSpan, Eps, d.id + " gateSpan spans the road width " + on.name);
                Assert.IsTrue(d.gateSpan <= on.width + 2f, d.id + " gateSpan close to road width");

                // gateYaw faces along the road: east-west road -> yaw 90/270, north-south road -> yaw 0/180
                float fx, fz;
                Forward(d.gateYaw, out fx, out fz);
                if (d.gateOnEastWestRoad)
                {
                    Assert.AreEqual(1f, Math.Abs(fx), 1e-4f, d.id + " EW gate must face along X");
                    Assert.AreEqual(0f, fz, 1e-4f, d.id);
                }
                else
                {
                    Assert.AreEqual(0f, fx, 1e-4f, d.id + " NS gate must face along Z");
                    Assert.AreEqual(1f, Math.Abs(fz), 1e-4f, d.id);
                }
                // The builder's barrier is long along local X (= local right), thin along local Z.
                // Unity yaw rotation of right (1,0,0): (cos yaw, 0, -sin yaw) in world (x, z).
                double rad = d.gateYaw * Math.PI / 180.0;
                float longX = (float)Math.Cos(rad), longZ = (float)(-Math.Sin(rad));
                float thinX = fx, thinZ = fz;
                // barrier long axis must be PERPENDICULAR to the road direction (blocks movement along the road)
                float dotRoad = d.gateOnEastWestRoad ? Math.Abs(longX) : Math.Abs(longZ);
                Assert.IsTrue(dotRoad < 1e-3f, d.id + " barrier long axis is across the road");
                float dotLongThin = longX * thinX + longZ * thinZ;
                Assert.IsTrue(Math.Abs(dotLongThin) < 1e-3f, d.id + " barrier long and thin axes are orthogonal");

                // explicit real cases: Motel Row (140, 30) yaw 90 on Main St East (moved out of the East
                // Street crossroads at x=120); Cannery (-100, -62) yaw 180 on Dock Avenue; Foundry (252, 30)
                // yaw 90 on Foundry Road; Hillside (-102, 30) yaw 270 on Hillside Road; Skyline (170, 120)
                // yaw 0 on Tower Avenue. Old Town + Downtown are open at level 1 (no gate).
                if (d.id == "motel_row")
                {
                    Assert.AreEqual(140f, d.gateX, 1f); Assert.AreEqual(30f, d.gateZ, 1f);
                    Assert.AreEqual(90f, d.gateYaw, 1f); Assert.IsTrue(d.gateOnEastWestRoad);
                    Assert.AreEqual(12f, d.gateSpan, 1e-3f, "barrier spans Main St East (width 12)");
                    Assert.AreEqual(0f, longX, 1e-4f); Assert.AreEqual(-1f, longZ, 1e-4f);
                    Assert.AreEqual("Main St East", on.name);
                    Assert.IsTrue(d.gateX > L.StreetByName("East Street").rect.maxX, "motel_row gate sits east of East Street (x 114..126)");
                    Assert.IsTrue(d.gateX >= on.rect.minX && d.gateX <= on.rect.maxX, "gate inside Main St East x 120..250");
                }
                if (d.id == "cannery")
                {
                    Assert.AreEqual(-100f, d.gateX, 1f); Assert.AreEqual(-62f, d.gateZ, 1f);
                    Assert.AreEqual(180f, d.gateYaw, 1f); Assert.IsFalse(d.gateOnEastWestRoad);
                    Assert.AreEqual(-1f, longX, 1e-4f); Assert.AreEqual(0f, longZ, 1e-4f); // long axis along X -> blocks Z travel
                    Assert.AreEqual("Dock Avenue", on.name);
                }
                if (d.id == "foundry")
                {
                    Assert.AreEqual(252f, d.gateX, 1f); Assert.AreEqual(30f, d.gateZ, 1f);
                    Assert.AreEqual(90f, d.gateYaw, 1f); Assert.IsTrue(d.gateOnEastWestRoad);
                    Assert.AreEqual(0f, longX, 1e-4f); Assert.AreEqual(-1f, longZ, 1e-4f);
                    Assert.AreEqual("Foundry Road", on.name);
                }
                if (d.id == "hillside")
                {
                    Assert.AreEqual(-102f, d.gateX, 1f); Assert.AreEqual(30f, d.gateZ, 1f);
                    Assert.AreEqual(270f, d.gateYaw, 1f); Assert.IsTrue(d.gateOnEastWestRoad);
                    Assert.AreEqual(0f, longX, 1e-4f); Assert.AreEqual(1f, longZ, 1e-4f);
                    Assert.AreEqual("Hillside Road", on.name);
                }
                if (d.id == "skyline")
                {
                    Assert.AreEqual(170f, d.gateX, 1f); Assert.AreEqual(120f, d.gateZ, 1f);
                    Assert.AreEqual(0f, d.gateYaw, 1f); Assert.IsFalse(d.gateOnEastWestRoad);
                    Assert.AreEqual(1f, longX, 1e-4f); Assert.AreEqual(0f, longZ, 1e-4f);
                    Assert.AreEqual("Tower Avenue", on.name);
                }
                checkedGates++;
            }
            Assert.AreEqual(5, checkedGates);
            Assert.IsTrue(L.IsUnlocked(1, 1), "Downtown is unlocked at level 1");
            Assert.AreEqual(1, L.districts[1].unlockLevel);
            Assert.AreEqual(2, L.districts[2].unlockLevel);
        }

        [Test]
        public void SidewalkStrips_NeverOverlap_OrCrossRoads_AndSeamAtTheNewCore()
        {
            GrandTownLayout L = Make();
            List<Strip> slabs = BuildSlabs(L);
            Assert.Greater(slabs.Count, 100, "sidewalk slabs generated");
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                Assert.IsTrue(a.x1 > a.x0 && a.z1 > a.z0, "slab has area");
                Assert.IsTrue(a.x1 - a.x0 >= 0.5f && a.z1 - a.z0 >= 0.5f, "slab not degenerate");
                for (int j = i + 1; j < slabs.Count; j++)
                {
                    Strip b = slabs[j];
                    Assert.IsFalse(Overlap(a.x0, a.x1, a.z0, a.z1, b.x0, b.x1, b.z0, b.z1, 0.001f),
                        "slab overlap " + a.street + " [" + a.x0 + "," + a.x1 + "]x[" + a.z0 + "," + a.z1 + "] vs " + b.street);
                }
                for (int s = 0; s < L.streets.Count; s++)
                {
                    StreetSpec st = L.streets[s];
                    if (st.name == a.street) continue;
                    Assert.IsFalse(Overlap(a.x0, a.x1, a.z0, a.z1, st.rect.minX, st.rect.maxX, st.rect.minZ, st.rect.maxZ, 0.001f),
                        "slab " + a.street + " crosses road " + st.name);
                }
                // Every crossing street's whole zone (asphalt + both sidewalk bands) is cut out of this
                // street's strips, so no slab sits in another street's sidewalk band either.
                for (int s = 0; s < L.streets.Count; s++)
                {
                    StreetSpec st = L.streets[s];
                    if (st.name == a.street || st.eastWest == L.StreetByName(a.street).eastWest) continue;
                    float zx0 = st.eastWest ? st.rect.minX : st.rect.minX - SidewalkWidth;
                    float zx1 = st.eastWest ? st.rect.maxX : st.rect.maxX + SidewalkWidth;
                    float zz0 = st.eastWest ? st.rect.minZ - SidewalkWidth : st.rect.minZ;
                    float zz1 = st.eastWest ? st.rect.maxZ + SidewalkWidth : st.rect.maxZ;
                    Assert.IsFalse(Overlap(a.x0, a.x1, a.z0, a.z1, zx0, zx1, zz0, zz1, 0.001f),
                        "slab " + a.street + " sits in crossing zone of " + st.name);
                }
            }

            // ---- Main St centre segment (0..120): sidewalks run x 8..112, cut by Old Town West zone
            // [-8,8] on the west and East Street zone [112,128] on the east; they lie inside the dissolved
            // old block (z 0..60) and abut Old Town West / East Street sidewalk bands at x = 8 / 112.
            Assert.IsTrue(HasSlab(slabs, "Main St", 8f, 112f, 22f, 24f), "Main St south sidewalk runs x 8..112");
            Assert.IsTrue(HasSlab(slabs, "Main St", 8f, 112f, 36f, 38f), "Main St north sidewalk runs x 8..112");
            int mainSlabs = 0;
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                if (a.street != "Main St") continue;
                mainSlabs++;
                Assert.IsTrue(a.x0 >= 8f - Eps && a.x1 <= 112f + Eps, "Main St slab cut by Old Town West [-8,8] and East Street [112,128]");
                Assert.IsTrue(a.z0 >= L.authoredBlock.minZ && a.z1 <= L.authoredBlock.maxZ, "Main St sidewalk inside the dissolved old block");
            }
            Assert.AreEqual(2, mainSlabs, "Main St has exactly two sidewalk strips (south + north)");
            // the slabs directly abut Old Town West's east band [6,8] and East Street's west band [112,114]
            Assert.IsTrue(HasSlab(slabs, "Old Town West", 6f, 8f, 15f, 22f), "Old Town West east band meets Main St south sidewalk at z=22");
            Assert.IsTrue(HasSlab(slabs, "Old Town West", 6f, 8f, 38f, 45f), "Old Town West east band meets Main St north sidewalk at z=38");
            Assert.IsTrue(HasSlab(slabs, "East Street", 112f, 114f, 15f, 22f), "East Street west band meets Main St south sidewalk at z=22");
            Assert.IsTrue(HasSlab(slabs, "East Street", 112f, 114f, 38f, 45f), "East Street west band meets Main St north sidewalk at z=38");

            // ---- Main St West: south + north strips cut at Downtown Ave zone [-109,-91], Founders Spur
            // Ave zone [-57,-43] and Old Town West zone [-8,8] -> spans [-91,-57] and [-43,-8].
            Assert.IsTrue(HasSlab(slabs, "Main St West", -91f, -57f, 22f, 24f), "Main St West south [-91,-57]");
            Assert.IsTrue(HasSlab(slabs, "Main St West", -43f, -8f, 22f, 24f), "Main St West south [-43,-8]");
            Assert.IsTrue(HasSlab(slabs, "Main St West", -91f, -57f, 36f, 38f), "Main St West north [-91,-57]");
            Assert.IsTrue(HasSlab(slabs, "Main St West", -43f, -8f, 36f, 38f), "Main St West north [-43,-8]");
            int westSlabs = 0;
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                if (a.street != "Main St West") continue;
                westSlabs++;
                Assert.IsTrue(a.x1 <= -8f + Eps, "Main St West sidewalk stops at Old Town West's zone [-8,8]");
                Assert.IsFalse(a.x0 < -91f - Eps && a.x1 > -91f + Eps, "Main St West cut at Downtown Ave zone [-109,-91]");
                Assert.IsFalse(a.x0 < -57f - Eps && a.x1 > -57f + Eps, "Main St West cut at Founders Spur Ave zone [-57,-43]");
            }
            Assert.AreEqual(4, westSlabs, "Main St West has 4 sidewalk strips (2 spans x 2 sides)");

            // ---- Main St East: starts at x=128 (East Street zone [112,128]), cut at Motel Row Ave zone
            // [162,178] and Foundry Ave zone [241,259] -> spans [128,162] and [178,241].
            Assert.IsTrue(HasSlab(slabs, "Main St East", 128f, 162f, 22f, 24f), "Main St East south [128,162]");
            Assert.IsTrue(HasSlab(slabs, "Main St East", 178f, 241f, 22f, 24f), "Main St East south [178,241]");
            Assert.IsTrue(HasSlab(slabs, "Main St East", 128f, 162f, 36f, 38f), "Main St East north [128,162]");
            Assert.IsTrue(HasSlab(slabs, "Main St East", 178f, 241f, 36f, 38f), "Main St East north [178,241]");
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                if (a.street != "Main St East") continue;
                Assert.IsTrue(a.x0 >= 128f - Eps, "Main St East sidewalk starts after East Street's zone [112,128]");
            }

            // ---- Old Town South (z -14, bands [-21,-19] and [-9,-7]): spans cut at Downtown Ave [-109,-91],
            // Founders Spur Ave [-57,-43], Old Town West [-8,8], East Street [112,128] and Motel Row Ave
            // [162,178] -> [-91,-57], [-43,-8], [8,112], [128,162].
            float[] southSpans = { -91f, -57f, -43f, -8f, 8f, 112f, 128f, 162f };
            for (int k = 0; k < southSpans.Length; k += 2)
            {
                Assert.IsTrue(HasSlab(slabs, "Old Town South", southSpans[k], southSpans[k + 1], -21f, -19f), "Old Town South south band [" + southSpans[k] + "," + southSpans[k + 1] + "]");
                Assert.IsTrue(HasSlab(slabs, "Old Town South", southSpans[k], southSpans[k + 1], -9f, -7f), "Old Town South north band [" + southSpans[k] + "," + southSpans[k + 1] + "]");
            }
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                if (a.street != "Old Town South") continue;
                Assert.IsTrue(a.x0 >= -91f - Eps && a.x1 <= 162f + Eps, "Old Town South slab inside its cut envelope");
                Assert.IsFalse(a.x0 < 112f - Eps && a.x1 > 112f + Eps, "Old Town South cut at East Street zone [112,128]");
                Assert.IsFalse(a.x0 < 8f - Eps && a.x1 > 8f + Eps, "Old Town South cut at Old Town West zone [-8,8]");
            }

            // ---- Old Town North (z 65, bands [58,60] and [70,72]): spans cut at Old Town West [-8,8],
            // East Street [112,128] and Motel Row Ave [162,178] -> [-43,-8], [8,112], [128,162].
            float[] northSpans = { -43f, -8f, 8f, 112f, 128f, 162f };
            for (int k = 0; k < northSpans.Length; k += 2)
            {
                Assert.IsTrue(HasSlab(slabs, "Old Town North", northSpans[k], northSpans[k + 1], 58f, 60f), "Old Town North south band [" + northSpans[k] + "," + northSpans[k + 1] + "]");
                Assert.IsTrue(HasSlab(slabs, "Old Town North", northSpans[k], northSpans[k + 1], 70f, 72f), "Old Town North north band [" + northSpans[k] + "," + northSpans[k + 1] + "]");
            }

            // ---- Old Town West (x 0) and East Street (x 120): both NS streets have bands [-8,-6]/[6,8]
            // and [112,114]/[126,128], cut at Bayfront Boulevard [-69,-51], Old Town South [-21,-7], Lane A
            // West [5,15], Main St / Main St West [22,38], Lane B West [45,55], Old Town North [58,72] and
            // Commerce Row [101,119] -> z spans [-51,-21], [-7,5], [15,22], [38,45], [55,58], [72,101].
            float[] nsSpans = { -51f, -21f, -7f, 5f, 15f, 22f, 38f, 45f, 55f, 58f, 72f, 101f };
            for (int k = 0; k < nsSpans.Length; k += 2)
            {
                Assert.IsTrue(HasSlab(slabs, "Old Town West", -8f, -6f, nsSpans[k], nsSpans[k + 1]), "Old Town West west band z [" + nsSpans[k] + "," + nsSpans[k + 1] + "]");
                Assert.IsTrue(HasSlab(slabs, "Old Town West", 6f, 8f, nsSpans[k], nsSpans[k + 1]), "Old Town West east band z [" + nsSpans[k] + "," + nsSpans[k + 1] + "]");
                Assert.IsTrue(HasSlab(slabs, "East Street", 112f, 114f, nsSpans[k], nsSpans[k + 1]), "East Street west band z [" + nsSpans[k] + "," + nsSpans[k + 1] + "]");
                Assert.IsTrue(HasSlab(slabs, "East Street", 126f, 128f, nsSpans[k], nsSpans[k + 1]), "East Street east band z [" + nsSpans[k] + "," + nsSpans[k + 1] + "]");
            }
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                if (a.street != "Old Town West" && a.street != "East Street") continue;
                Assert.IsFalse(a.z0 < 38f - Eps && a.z1 > 22f + Eps, a.street + " cut at the Main St zone z [22,38]");
                Assert.IsFalse(a.z0 < -7f - Eps && a.z1 > -21f + Eps, a.street + " cut at the Old Town South zone z [-21,-7]");
                Assert.IsFalse(a.z0 < 72f - Eps && a.z1 > 58f + Eps, a.street + " cut at the Old Town North zone z [58,72]");
            }

            // ---- Rework sites: the curb bands in front of the relocated authored buildings are expected
            // and desired (the strips may clip the street-front edge of a site by at most SidewalkWidth),
            // and nothing wider than a sidewalk band enters a reserved footprint.
            int curbs = 0;
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                for (int w = 0; w < L.reworkSites.Count; w++)
                {
                    TownRect r = L.reworkSites[w].rect;
                    float depth = OverlapDepth(a.x0, a.x1, a.z0, a.z1, r.minX, r.maxX, r.minZ, r.maxZ);
                    Assert.IsTrue(depth <= SidewalkWidth + Eps, "slab " + a.street + " enters rework site " + L.reworkSites[w].id + " deeper than the curb band (" + depth + " m)");
                    if (depth > 0f) curbs++;
                }
            }
            Assert.AreEqual(6, curbs, "exactly the 6 street-front curb strips clip the rework sites");
            // Old Town North south sidewalk (z 58..60) is the curb in front of row_a (fronts at z=58)
            Assert.IsTrue(HasSlab(slabs, "Old Town North", 8f, 112f, 58f, 60f));
            Assert.IsTrue(OverlapDepth(8f, 112f, 58f, 60f, Site(L, "row_a").rect.minX, Site(L, "row_a").rect.maxX, Site(L, "row_a").rect.minZ, Site(L, "row_a").rect.maxZ) > 0f,
                "Old Town North south sidewalk overlaps row_a z 58..59.5 (shop front curb)");
            // Main St south sidewalk clips the car wash and kiosk strips; north sidewalk clips row_a
            Assert.IsTrue(OverlapDepth(8f, 112f, 22f, 24f, Site(L, "carwash").rect.minX, Site(L, "carwash").rect.maxX, Site(L, "carwash").rect.minZ, Site(L, "carwash").rect.maxZ) > 0f, "Main St south curb at carwash");
            Assert.IsTrue(OverlapDepth(8f, 112f, 22f, 24f, Site(L, "kiosks").rect.minX, Site(L, "kiosks").rect.maxX, Site(L, "kiosks").rect.minZ, Site(L, "kiosks").rect.maxZ) > 0f, "Main St south curb at kiosks");
            Assert.IsTrue(OverlapDepth(8f, 112f, 36f, 38f, Site(L, "row_a").rect.minX, Site(L, "row_a").rect.maxX, Site(L, "row_a").rect.minZ, Site(L, "row_a").rect.maxZ) > 0f, "Main St north curb at row_a");
            // Old Town South north sidewalk clips motel; Old Town North north sidewalk clips shroom
            Assert.IsTrue(OverlapDepth(8f, 112f, -9f, -7f, Site(L, "motel").rect.minX, Site(L, "motel").rect.maxX, Site(L, "motel").rect.minZ, Site(L, "motel").rect.maxZ) > 0f, "Old Town South north curb at motel");
            Assert.IsTrue(OverlapDepth(8f, 112f, 70f, 72f, Site(L, "shroom").rect.minX, Site(L, "shroom").rect.maxX, Site(L, "shroom").rect.minZ, Site(L, "shroom").rect.maxZ) > 0f, "Old Town North north curb at shroom");
        }

        [Test]
        public void Places_WaterBay_Pier_FourPlazas_Park()
        {
            GrandTownLayout L = Make();
            int plazas = 0, parks = 0, waters = 0, piers = 0;
            TownPlaceSpec water = null, pier = null;
            for (int i = 0; i < L.places.Count; i++)
            {
                TownPlaceSpec p = L.places[i];
                if (p.kind == PlaceKind.Plaza) plazas++;
                else if (p.kind == PlaceKind.Park) parks++;
                else if (p.kind == PlaceKind.Water) { waters++; water = p; }
                else if (p.kind == PlaceKind.Pier) { piers++; pier = p; }
                Assert.IsTrue(p.districtIndex >= 0, p.id + " inside a district");
                for (int w = 0; w < L.reworkSites.Count; w++)
                    Assert.IsFalse(p.rect.Overlaps(L.reworkSites[w].rect, 0f), p.id + " outside rework site " + L.reworkSites[w].id);
            }
            Assert.AreEqual(4, plazas);
            Assert.AreEqual(1, parks);
            Assert.AreEqual(1, waters);
            Assert.AreEqual(1, piers);
            Assert.IsNotNull(water);
            Assert.AreEqual("water_bay", water.id);
            Assert.AreEqual(-200f, water.rect.minZ, 1e-3f);
            Assert.AreEqual(-182f, water.rect.maxZ, 1e-3f);
            Assert.AreEqual(-260f, water.rect.minX, 1e-3f);
            Assert.AreEqual(380f, water.rect.maxX, 1e-3f);
            Assert.IsNotNull(pier);
            Assert.AreEqual("pier_main", pier.id);
            Assert.IsTrue(pier.rect.Overlaps(water.rect, 0f), "pier reaches into the bay");
            Assert.IsTrue(pier.rect.maxZ > water.rect.maxZ, "pier extends to the shore side");
        }

        [Test]
        public void EveryLandmark_IsInsideWorldBounds_AndReferencedByPlan()
        {
            GrandTownLayout L = Make();
            Assert.AreEqual(19, L.landmarks.Count);
            for (int i = 0; i < L.landmarks.Count; i++)
            {
                TownLandmark m = L.landmarks[i];
                Assert.IsTrue(m.x >= L.worldBounds.minX && m.x <= L.worldBounds.maxX, m.id + " x in world bounds");
                Assert.IsTrue(m.z >= L.worldBounds.minZ && m.z <= L.worldBounds.maxZ, m.id + " z in world bounds");
                Assert.IsTrue(!string.IsNullOrEmpty(m.id) && !string.IsNullOrEmpty(m.label), "landmark has id/label");
            }
            // each gated district (unlockLevel > 1) has a gate landmark at its gate position; the open
            // starting districts (Old Town, Downtown) have none
            for (int i = 1; i < L.districts.Count; i++)
            {
                DistrictSpec d = L.districts[i];
                bool found = false;
                for (int k = 0; k < L.landmarks.Count; k++)
                {
                    TownLandmark m = L.landmarks[k];
                    if (m.id == "gate_" + d.id)
                    {
                        found = true;
                        Assert.AreEqual(d.gateX, m.x, 1e-3f);
                        Assert.AreEqual(d.gateZ, m.z, 1e-3f);
                        Assert.AreEqual("gate", m.category);
                    }
                }
                Assert.AreEqual(d.unlockLevel > 1, found, "gate landmark only for gated district " + d.id);
            }
        }

        // ------------------------------------------------------------------ source guards (Unity-side files)

        [Test]
        public void BuilderSource_StreetHeights_MatchAuthoredBlock()
        {
            string b = ReadSource(BuilderPath);
            Assert.IsTrue(Has(b, "public const float RoadTopY = 0.03f;"), "RoadTopY = 0.03 matches authored Road_Asphalt top");
            Assert.IsTrue(Has(b, "public const float SidewalkTopY = 0.10f;"), "SidewalkTopY = 0.10 matches authored SlabTop");
            Assert.IsTrue(Has(b, "public const float GroundTopY = -0.02f;"), "GroundTopY below authored ground");
            Assert.IsTrue(Has(b, "public const float SidewalkWidth = 2f;"), "SidewalkWidth = 2");
            Assert.IsTrue(Has(b, "Road_\" + CleanName(s.name)"), "roads named Road_<Street>");
            Assert.IsTrue(Has(b, ", RoadTopY, _asphalt, true);"), "asphalt slab top uses RoadTopY");
            Assert.IsTrue(Has(b, ", SidewalkTopY, _sidewalk, true);"), "sidewalk slab top uses SidewalkTopY");
            Assert.IsTrue(Has(b, "float h = topY - GroundTopY;") && Has(b, "new Vector3(cx, GroundTopY + h * 0.5f, cz)"), "slabs rest on the grand ground (no floating base)");
            Assert.IsTrue(Has(b, "spans = Subtract(spans, oa0, oa1);"), "sidewalk cut uses Subtract");
            Assert.IsTrue(Has(b, "InOtherStreetZone("), "lamps/signs skip crossing corners");
        }

        [Test]
        public void BuilderSource_OpensMainStreet_AndBuildsOneFullWorldGround()
        {
            string b = ReadSource(BuilderPath);
            string[] boundaryNames = { "Boundary_West_RoadBarrier", "Boundary_East_RoadBarrier", "Boundary_North", "Boundary_South",
                "Boundary_West_LotA", "Boundary_West_LotB", "Boundary_East_LotA", "Boundary_East_LotB" };
            for (int i = 0; i < boundaryNames.Length; i++)
                Assert.IsTrue(Has(b, "\"" + boundaryNames[i] + "\""), boundaryNames[i] + " removed");
            Assert.AreEqual(1, CountOf(b, "GameObject.Find("), "one lookup call iterating AuthoredBoundaryObjects");
            Assert.IsTrue(Has(b, "for (int i = 0; i < AuthoredBoundaryObjects.Length; i++)"), "all eight authored boundary walls removed");
            // ONE full-world ground slab covering worldBounds + 14 m margin, top exactly GroundTopY, collider kept
            Assert.IsTrue(Has(b, "TownRect wb = _layout.worldBounds;"), "ground sized from plan worldBounds");
            Assert.IsTrue(Has(b, "const float margin = 14f;"), "14 m ground margin");
            Assert.IsTrue(Has(b, "float x0 = wb.minX - margin, x1 = wb.maxX + margin;"), "ground spans worldBounds X + margin");
            Assert.IsTrue(Has(b, "float z0 = wb.minZ - margin, z1 = wb.maxZ + margin;"), "ground spans worldBounds Z + margin");
            Assert.IsTrue(Has(b, "float cy = GroundTopY - h * 0.5f;"), "ground top exactly GroundTopY");
            Assert.AreEqual(1, CountOf(b, "Box(_root, \"Grand_ground\","), "exactly one Grand_ground slab");
            Assert.IsTrue(Has(b, "Box(_root, \"Grand_ground\", new Vector3((x0 + x1) * 0.5f, cy, (z0 + z1) * 0.5f),"), "full-world slab centred on the world bounds");
            Assert.IsTrue(Has(b, "new Vector3(x1 - x0, h, z1 - z0), _ground, true);"), "full-world slab keeps its collider");
            // the old 4-piece frame around the authored ground rect (-4..124, -4..64) is gone
            Assert.IsFalse(Has(b, "AuthoredGroundMinX"), "no AuthoredGroundMinX constant leftover");
            Assert.IsFalse(Has(b, "AuthoredGroundMaxX"), "no AuthoredGroundMaxX constant leftover");
            Assert.IsFalse(Has(b, "AuthoredGroundMinZ"), "no AuthoredGroundMinZ constant leftover");
            Assert.IsFalse(Has(b, "AuthoredGroundMaxZ"), "no AuthoredGroundMaxZ constant leftover");
            Assert.IsFalse(Has(b, "Grand_ground_south") || Has(b, "Grand_ground_north") || Has(b, "Grand_ground_west") || Has(b, "Grand_ground_east"),
                "4-piece ground frame removed");
            Assert.IsFalse(Has(b, "GroundBox("), "GroundBox helper removed");
            Assert.IsFalse(Has(b, "authoredBlock"), "the builder never special-cases the dissolved authored block");
        }

        [Test]
        public void BuilderSource_IteratesTheWholePlan_NoHardcodedOldCore()
        {
            string b = ReadSource(BuilderPath);
            // the builder contains no literal street names / old counts of the dissolved block
            Assert.IsFalse(Has(b, "\"Main St\""), "no hardcoded Main St string");
            Assert.IsFalse(Has(b, "\"Main St East\""), "no hardcoded Main St East string");
            Assert.IsFalse(Has(b, "\"Old Town South\"") || Has(b, "\"Old Town North\"") || Has(b, "\"Old Town West\"") || Has(b, "\"East Street\""), "no hardcoded Old Town street names");
            Assert.IsFalse(Has(b, "137"), "old 137-building comment/count gone");
            // every list is driven by the layout
            Assert.IsTrue(Has(b, "for (int i = 0; i < streets.Count; i++)"), "asphalt/dash/lamp/sign loop over all plan streets");
            Assert.IsTrue(Has(b, "for (int i = 0; i < streets.Count; i++) BuildSidewalkStrips(streets[i], streets);"), "sidewalk strips built for every plan street");
            Assert.IsTrue(Has(b, "for (int i = 0; i < _layout.districts.Count; i++)"), "gates loop over all districts");
            Assert.IsTrue(Has(b, "for (int i = 0; i < _layout.buildings.Count; i++)"), "buildings loop over all plan buildings");
            Assert.IsTrue(Has(b, "for (int i = 0; i < _layout.places.Count; i++)"), "places loop over all plan places");
            Assert.IsTrue(Has(b, "List<StreetSpec> streets = _layout.streets;"), "street list comes from the plan");
            Assert.IsTrue(Has(b, "_layout = GrandTownPlan.Build(\"ashford\", TownSeed);"), "layout built from the shared seed");
            // InOtherStreetZone is generic over every street, so the new Old Town West / East Street /
            // Old Town South / Old Town North crossings are handled without a special case.
            string zone = Between(b, "private static bool InOtherStreetZone", "private void BuildDashes");
            Assert.IsTrue(Has(zone, "for (int i = 0; i < streets.Count; i++)"), "zone test scans every street");
            Assert.IsTrue(Has(zone, "if (ReferenceEquals(o, self)) continue;"), "skips itself");
            Assert.IsTrue(Has(zone, "float w = SidewalkWidth + pad;"), "zone = asphalt + sidewalk bands + pad");
            Assert.IsTrue(Has(zone, "x > o.rect.minX - w && x < o.rect.maxX + w && z > o.rect.minZ - w && z < o.rect.maxZ + w"), "generic rect-zone test for both axes");
            Assert.IsTrue(Has(b, "if (InOtherStreetZone(s, x, z, 0.6f, _layout.streets)) continue;"), "lamps skip every other street's zone (asphalt + sidewalk bands + 0.6 pad)");
            Assert.IsTrue(Has(b, "if (InOtherStreetZone(s, x, z, 0.8f, _layout.streets)) continue;"), "street signs skip every other street's zone (0.8 pad)");
            // sidewalk cut: the crossing street's FULL zone (asphalt + both sidewalk bands) is subtracted
            Assert.IsTrue(Has(b, "if (s.eastWest) { oa0 = o.rect.minX - SidewalkWidth; oa1 = o.rect.maxX + SidewalkWidth; }"), "EW street cut by crossing NS zone incl. sidewalk bands");
            Assert.IsTrue(Has(b, "else { oa0 = o.rect.minZ - SidewalkWidth; oa1 = o.rect.maxZ + SidewalkWidth; }"), "NS street cut by crossing EW zone incl. sidewalk bands");
            Assert.IsTrue(Has(b, "if (o.eastWest == s.eastWest) continue; // parallel streets never cross"), "only perpendicular crossings cut");
        }

        [Test]
        public void BuilderSource_Buildings_DelegateToTownBuildingKit_WithHouseHook()
        {
            string b = ReadSource(BuilderPath);
            string bb = Between(b, "private void BuildBuildings()", "// ------------------------------------------------------------------ district gates");
            Assert.IsTrue(Has(bb, "string theme = _layout.districts[b.districtIndex].themeId;"), "theme from the district");
            Assert.IsTrue(Has(bb, "Transform g = Group(_buildingsRoot, \"Bldg_\" + i + \"_\" + theme).transform;"), "per-building root named Bldg_<i>_<theme>");
            Assert.IsTrue(Has(bb, "g.position = new Vector3(r.CenterX, 0f, r.CenterZ);"), "root placed at the lot centre");
            Assert.IsTrue(Has(bb, "TownBuildingKit.Build(g, b, theme, _owned, i);"), "non-house lots delegate to TownBuildingKit.Build");
            Assert.AreEqual(1, CountOf(bb, "TownBuildingKit.Build("), "one TownBuildingKit call site");
            Assert.IsTrue(Has(bb, "if (b.kind == TownLotKind.House)"), "house lots branch to the placeholder");
            Assert.IsTrue(Has(bb, "// HOUSE_KIT_HOOK"), "house kit hook marker");
            Assert.IsTrue(Has(bb, "TownHouseKit.Build(g, b, _owned, i)"), "single documented TownHouseKit call site");
            Assert.IsTrue(Has(bb, "HousePlaceholder"), "grounded placeholder box for house lots");
            Assert.IsTrue(Has(bb, "continue;"), "house lots never reach TownBuildingKit");
            // the old plain cube / window strip / neon code for non-house buildings is gone
            Assert.IsFalse(Has(bb, "\"Windows_\""), "old window strips removed");
            Assert.IsFalse(Has(bb, "\"Neon\""), "old neon box removed");
            Assert.IsFalse(Has(bb, "\"Body\""), "old plain cube body removed");
            Assert.IsFalse(Has(bb, "\"Roof\""), "old roof slab removed");
            Assert.IsFalse(Has(bb, "\"Cornice\""), "old cornice removed");
            Assert.IsFalse(Has(bb, "halfDepth"), "old yaw facade math removed from the builder (owned by the kit)");
            Assert.IsFalse(Has(bb, "_winWarm") || Has(bb, "_winCool") || Has(bb, "_neonWarm"), "old facade/window/neon materials removed");
            // every district theme in the plan still has a facade palette (house placeholder box colour)
            GrandTownLayout L = Make();
            for (int i = 0; i < L.districts.Count; i++)
            {
                string theme = L.districts[i].themeId;
                Assert.IsTrue(Has(b, "AddFacade(\"" + theme + "\""), "AddFacade palette for theme " + theme);
            }
        }

        [Test]
        public void TownBuildingKit_Source_Contract_Archetypes_And_NoLights()
        {
            string k = ReadSource(KitPath);
            Assert.IsTrue(Has(k, "namespace Underlord.Gameplay"), "kit lives in Underlord.Gameplay");
            Assert.IsTrue(Has(k, "public static class TownBuildingKit"), "static class TownBuildingKit");
            Assert.IsTrue(Has(k, "public static void Build(Transform parent, TownBuildingLot lot, string themeId, List<Material> owned, int seed)"), "Build(Transform, TownBuildingLot, string, List<Material>, int) signature");
            // materials: URP Lit (+ Standard fallback) and EmissiveGlow (+ Lit fallback), every material registered once in owned
            Assert.IsTrue(Has(k, "Shader.Find(\"Universal Render Pipeline/Lit\")"), "URP Lit shader");
            Assert.IsTrue(Has(k, "Shader.Find(\"Standard\")"), "Standard fallback");
            Assert.IsTrue(Has(k, "Shader.Find(\"Underlord/EmissiveGlow\")"), "EmissiveGlow shader");
            Assert.IsTrue(Has(k, "s_glow = s_lit;"), "EmissiveGlow falls back to Lit");
            Assert.IsTrue(Has(k, "owned.Add(mat);"), "created materials registered in owned");
            Assert.AreEqual(2, CountOf(k, "owned.Add(mat);"), "exactly the Lit + Glow factories register materials");
            // primitives only, colliders only on the solid bodies (keepCollider opt-in), no components at all
            Assert.IsTrue(Has(k, "GameObject.CreatePrimitive(type)"), "primitives only");
            Assert.IsFalse(Has(k, "AddComponent<"), "no components (no Light, no scripts)");
            Assert.IsFalse(Has(k, "AddComponent<Light>"), "no realtime Light");
            Assert.IsFalse(Has(k, "AddComponent<UnityEngine.Light>"), "no realtime Light");
            Assert.IsFalse(Has(k, "Lightmapping"), "no bake calls");
            Assert.IsFalse(Has(k, "ashford") || Has(k, "Ashford"), "kit is city-neutral (no city id literals)");
            // all five non-house archetypes + fallback dispatch
            string[] kinds = { "RowShop", "Townhouse", "Apartment", "Tower", "Warehouse" };
            for (int i = 0; i < kinds.Length; i++)
            {
                Assert.IsTrue(Has(k, "case TownLotKind." + kinds[i] + ": Build" + kinds[i] + "(c); break;"), "dispatch for " + kinds[i]);
                Assert.IsTrue(Has(k, "private static void Build" + kinds[i] + "(Ctx c)"), "archetype builder Build" + kinds[i]);
            }
            // front faces lot.yaw; sideways yaw swaps frontage/depth exactly like the old BuildBuildings math
            Assert.IsTrue(Has(k, "bool sideways = Mathf.Abs(Mathf.DeltaAngle(lot.yaw, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(lot.yaw, 270f)) < 1f;"), "sideways yaw test");
            Assert.IsTrue(Has(k, "float frontW = Mathf.Max(3f, sideways ? r.Depth : r.Width);"), "front width = rect depth for yaw 90/270");
            Assert.IsTrue(Has(k, "float depth = Mathf.Max(3f, sideways ? r.Width : r.Depth);"), "depth = rect width for yaw 90/270");
            Assert.IsTrue(Has(k, "g.localRotation = Quaternion.Euler(0f, lot.yaw, 0f);"), "kit frame rotated by lot.yaw");
            // solid body colliders
            Assert.AreEqual(5, CountOf(k, ", wall, true);"), "solid wall-box colliders: RowShop, Townhouse, Apartment, Tower podium, Warehouse body");
            Assert.IsTrue(Has(k, "new Vector3(w, podiumH - y0, d), wall, true);"), "Tower podium collider");
            Assert.IsTrue(Has(k, "new Vector3(w, top - y0, d), wall, true);"), "Warehouse body collider");
            Assert.IsTrue(Has(k, "new Vector3(tw, th, td), glass, true);"), "Tower shaft tier colliders");
            // every district theme in the plan has a palette branch (oldtown is the default branch)
            GrandTownLayout L = Make();
            int defaults = 0;
            for (int i = 0; i < L.districts.Count; i++)
            {
                string theme = L.districts[i].themeId;
                if (theme == "oldtown") { defaults++; continue; }
                Assert.IsTrue(Has(k, "case \"" + theme + "\":"), "palette branch for theme " + theme);
            }
            Assert.AreEqual(1, defaults, "oldtown is the default palette");
            // theme-specific archetype features exist in the source
            Assert.IsTrue(Has(k, "if (c.lot.hasNeon)"), "neon only where the plan asks for it");
            Assert.IsTrue(Has(k, "SawRiser_"), "warehouse sawtooth roof");
            Assert.IsTrue(Has(k, "RollDoor_"), "warehouse roll-up doors");
            Assert.IsTrue(Has(k, "BayGlass_1"), "townhouse bay window option");
            Assert.IsTrue(Has(k, "StoopStep2"), "townhouse stoop steps");
            Assert.IsTrue(Has(k, "Tank"), "apartment roof tank");
            Assert.IsTrue(Has(k, "SetbackLedge_"), "tower setbacks");
            Assert.IsTrue(Has(k, "Beacon"), "tower crown beacon");
            Assert.IsTrue(Has(k, "AwningTop"), "row shop awning");
            Assert.IsTrue(Has(k, "SignBoard"), "row shop sign board");
        }

        [Test]
        public void BuilderSource_Gates_SkipLevelOne_AndWatchOpensAtPlayerLevel()
        {
            string b = ReadSource(BuilderPath);
            Assert.IsTrue(Has(b, "if (d.unlockLevel <= 1) continue;"), "gate loop skips the level-1 home district");
            Assert.IsTrue(Has(b, "bool locked = d.unlockLevel > lvNow;"), "barrier + watch only for locked gates");
            Assert.IsTrue(Has(b, "new Vector3(d.gateX, 0f, d.gateZ);"), "gate placed at district gateX/gateZ");
            Assert.IsTrue(Has(b, "Quaternion.Euler(0f, d.gateYaw, 0f);"), "gate rotated by district gateYaw");
            Assert.IsTrue(Has(b, "float corridor = span + 2f * SidewalkWidth;"), "barrier spans road + both sidewalk bands");
            Assert.IsTrue(Has(b, "new Vector3(corridor, GateBarrierHeight, 0.45f), _gateLocked, true);"), "barrier long along local X, collider kept");
            Assert.IsTrue(Has(b, "if (locked)") && Has(b, "GameObject barrier = null;"), "already-unlocked gates get no barrier collider");
            Assert.IsTrue(Has(b, "if (gm != null && gm.State != null && gm.State.player != null) return Mathf.Max(1, gm.State.player.level);"), "reads GameManager player level");
            Assert.IsTrue(Has(b, "if (PlayerLevel() < Level) return;"), "GateWatch opens at player.level >= unlockLevel");
            Assert.IsTrue(Has(b, "Barrier.SetActive(false);"), "opening disables the barrier collider");
            Assert.IsTrue(Has(b, "enabled = false;"), "GateWatch stops polling once open");
            // GateWatch.Update: polls every 0.4 s, no allocations, no Light usage
            string watch = Between(b, "private sealed class GateWatch", "// ------------------------------------------------------------------ bootstrap");
            string update = Between(watch, "private void Update()", "enabled = false;");
            Assert.IsFalse(Has(update, "new "), "no allocation in GateWatch.Update");
            Assert.IsFalse(Has(update, "string.Format"), "no formatting in GateWatch.Update");
            Assert.IsFalse(Has(update, "GetComponent"), "no lookups per tick in GateWatch.Update");
            Assert.IsTrue(Has(watch, "_next = now + 0.4f;"), "throttled to 0.4 s");
            Assert.IsFalse(Has(watch, "Light"), "GateWatch has no Light");
        }

        [Test]
        public void BuilderSource_HasNoRealtimeLights_AndNoForbiddenPatterns()
        {
            string b = ReadSource(BuilderPath);
            Assert.IsFalse(Has(b, "AddComponent<Light>"), "no realtime Light components in GrandTownBuilder");
            Assert.IsFalse(Has(b, "AddComponent<UnityEngine.Light>"));
            Assert.IsFalse(Has(b, "Lightmapping"), "no bake calls at runtime");
            Assert.IsFalse(Has(b, "FindObjectOfType"), "no legacy FindObjectOfType");
            Assert.IsFalse(Has(b, "ADAPTER_PLACEHOLDER"), "no adapter placeholder");
            Assert.IsFalse(Has(b, "SkipLegacyPackVapeChop"), "legacy kiosks stay in service");
            Assert.IsTrue(Has(b, "FindAnyObjectByType<GrandTownBuilder>()"), "bootstrap uses FindAnyObjectByType");
            Assert.IsTrue(Has(b, "Shader.Find(\"Underlord/EmissiveGlow\")"), "glow via emissive material shader only");
            Assert.IsTrue(Has(b, "public const float GateArchHeight = 5.4f;"));
            Assert.IsTrue(Has(b, "public const float GateBarrierHeight = 2.6f;"));
        }

        [Test]
        public void BuilderSource_OnDestroy_AndPublicReadouts()
        {
            string b = ReadSource(BuilderPath);
            string onDestroy = Between(b, "private void OnDestroy()", "// ------------------------------------------------------------------ state");
            Assert.IsTrue(Has(onDestroy, "if (_owned[i] != null) Destroy(_owned[i]);"), "OnDestroy destroys owned materials");
            Assert.IsTrue(Has(onDestroy, "_owned.Clear();"), "owned list cleared");
            Assert.IsTrue(Has(onDestroy, "if (_root != null) Destroy(_root.gameObject);"), "OnDestroy destroys the built root");
            Assert.IsTrue(Has(onDestroy, "_root = null;"));
            Assert.IsTrue(Has(onDestroy, "if (Instance == this) Instance = null;"));
            Assert.IsTrue(Has(b, "public static GrandTownBuilder Instance { get; private set; }"));
            Assert.IsTrue(Has(b, "public GrandTownLayout Layout { get { return _layout; } }"));
            Assert.IsTrue(Has(b, "public int StreetCount { get { return _layout != null ? _layout.streets.Count : 0; } }"));
            Assert.IsTrue(Has(b, "public int BuildingCount { get { return _layout != null ? _layout.buildings.Count : 0; } }"));
            Assert.IsTrue(Has(b, "public int GateCount { get { return _gateTotal; } }"));
            Assert.IsTrue(Has(b, "public bool IsBuilt { get { return _root != null; } }"));
            Assert.IsTrue(Has(b, "public const string RootName = \"GrandTown_Ashford\";"));
            Assert.IsTrue(Has(b, "public const int TownSeed = SchemeBuildingsGrandA.TownSeed;"), "builder shares TownSeed with SchemeBuildingsGrandA");
            Assert.IsTrue(Has(b, "_owned.Add(m);"), "every Lit/Glow material is tracked for cleanup");
            Assert.IsTrue(Has(b, "_gateTotal++"), "GateCount counts every gated district");
        }

        [Test]
        public void SchemeBuildingsGrandA_Source_AdapterAndSeed()
        {
            string s = ReadSource(SchemeAPath);
            Assert.IsTrue(Has(s, "public const int TownSeed = 1234;"), "SchemeBuildingsGrandA.TownSeed = 1234");
            Assert.IsTrue(Has(s, "public const float LotGroundY = 0.02f;"), "LotGroundY = 0.02f");
            Assert.IsTrue(Has(s, "GrandTownPlan.Build(\"ashford\", TownSeed)"), "adapter reads the same plan");
            Assert.IsTrue(Has(s, "case \"packs\": return SchemeLotKind.Pack;"));
            Assert.IsTrue(Has(s, "case \"vapes\": return SchemeLotKind.Vapes;"));
            Assert.IsTrue(Has(s, "case \"chop\": return SchemeLotKind.ChopShop;"));
            Assert.IsTrue(Has(s, "SchemeLotSpec lot = layout.LotByKind(KindFor(k));"), "key -> SchemeLotKind -> plan lot");
            Assert.IsTrue(Has(s, "bool sideways = Mathf.Abs(Mathf.DeltaAngle(lot.yaw, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(lot.yaw, 270f)) < 1f;"), "sideways yaw test");
            Assert.IsTrue(Has(s, "f.w = sideways ? lot.rect.Depth : lot.rect.Width;"), "sideways yaw swaps w/d (w = rect depth)");
            Assert.IsTrue(Has(s, "f.d = sideways ? lot.rect.Width : lot.rect.Depth;"), "sideways yaw swaps w/d (d = rect width)");
            Assert.IsTrue(Has(s, "f.cx = lot.rect.CenterX;") && Has(s, "f.cz = lot.rect.CenterZ;"), "frame origin = lot centre");
            Assert.IsTrue(Has(s, "f.yaw = lot.yaw;"), "frame yaw = lot yaw (+Z = street-facing front)");
            Assert.IsTrue(Has(s, "f.y = LotGroundY;"), "frame y = LotGroundY");
            Assert.IsTrue(Has(s, "f.level = lot.unlockLevel;"), "frame level = lot unlockLevel");
            Assert.IsTrue(Has(s, "if (TryResolveLot(\"packs\", out f)) BuildPackShop(f);"));
            Assert.IsTrue(Has(s, "if (TryResolveLot(\"vapes\", out f)) BuildVapeLounge(f);"));
            Assert.IsTrue(Has(s, "if (TryResolveLot(\"chop\", out f)) BuildChopShop(f);"));
            Assert.AreEqual(2, CountOf(s, "float D = Mathf.Min(f.d - 1.5f, 16.5f);"), "pack + vape depth cap 16.5");
            Assert.AreEqual(1, CountOf(s, "if (D < 14f) D = Mathf.Min(f.d - 1.5f, 16.5f);"), "chop shop fallback depth cap");
            Assert.AreEqual(1, CountOf(s, "Mathf.Min(f.d - 3.0f, 16.5f)"), "chop shop depth cap 16.5 with bay apron");
            Assert.IsTrue(Has(s, "Mathf.Min(f.w - 1.0f, 14f)") && Has(s, "Mathf.Min(f.w - 1.0f, 13.5f)"), "width caps");
            Assert.IsTrue(Has(s, "Quaternion.Euler(0f, f.yaw, 0f)"), "building rotated by frame yaw");
            Assert.IsTrue(Has(s, "new Vector3(f.w, 0.07f, f.d), _concreteLight, false);"), "lot pad grounded to GrandTownBuilder.GroundTopY (-0.02)");
            Assert.IsTrue(Has(s, "gm.State.player.level"), "gameplay gates read player.level");
            Assert.IsTrue(Has(s, "if (lv < Level) return;"), "gameplay gates open at player.level >= unlockLevel");
            Assert.IsFalse(Has(s, "SkipLegacyPackVapeChop"), "legacy kiosks stay for level-1 access");
            Assert.IsFalse(Has(s, "ADAPTER_PLACEHOLDER"), "no adapter placeholder");
            Assert.IsFalse(Has(s, "FindObjectOfType"), "no legacy FindObjectOfType");
            Assert.IsFalse(Has(s, "LegacyPackVapeChopDisabled"), "no legacy skip flag");
            // shared seed: the builder must read its TownSeed from SchemeBuildingsGrandA, which is the literal 1234
            string b = ReadSource(BuilderPath);
            Assert.IsTrue(Has(b, "public const int TownSeed = SchemeBuildingsGrandA.TownSeed;"));
            GrandTownLayout L = Make();
            Assert.AreEqual(1234, L.seed);
        }

        // ------------------------------------------------------------------ realism pass: surfaces + pockets (seat II)

        [Test]
        public void TownBuildingKit_Source_UsesTownTextureLibrary_WithSurfaceAwareCache()
        {
            string k = ReadSource(KitPath);
            string lib = ReadSource("Assets/_Project/Scripts/Gameplay/Presentation/TownTextureLibrary.cs");
            Assert.IsTrue(Has(lib, "public enum TownSurface"), "shared TownSurface enum exists");
            Assert.IsTrue(Has(lib, "public static void Apply(Material material, TownSurface surface, float tiling = 1f)"), "shared Apply(material, surface, tiling)");
            // textures are applied inside the Lit factory only, after the material is created: the cache stays single-source
            Assert.IsTrue(Has(k, "TownTextureLibrary.Apply(mat, surface.Value, tiling);"), "Lit factory applies the shared texture");
            Assert.AreEqual(1, CountOf(k, "TownTextureLibrary.Apply("), "exactly one texture apply site (Lit factory)");
            Assert.AreEqual(2, CountOf(k, "owned.Add(mat);"), "owned.Add stays in the Lit + Glow factories only");
            Assert.IsTrue(Has(k, "public static TownSurface SurfaceForTheme(string themeId)"), "pure theme -> surface helper");
            Assert.IsTrue(Has(k, "public static float TilingForSurface(TownSurface surface)"), "pure surface -> tiling helper");
            string[] surfaces = { "TownSurface.Brick", "TownSurface.Stone", "TownSurface.Stucco", "TownSurface.Siding", "TownSurface.Shingle", "TownSurface.Corrugated", "TownSurface.Concrete", "TownSurface.Wood" };
            for (int i = 0; i < surfaces.Length; i++) Assert.IsTrue(Has(k, surfaces[i]), "kit uses " + surfaces[i]);
            // surface per theme
            Assert.IsTrue(Has(k, "case \"downtown\": return TownSurface.Stone;"), "downtown -> stone");
            Assert.IsTrue(Has(k, "case \"motel\": return TownSurface.Stucco;"), "motel -> stucco");
            Assert.IsTrue(Has(k, "case \"waterfront\": return TownSurface.Corrugated;"), "waterfront -> corrugated");
            Assert.IsTrue(Has(k, "case \"suburb\": return TownSurface.Siding;"), "suburb -> siding");
            Assert.IsTrue(Has(k, "case \"financial\": return TownSurface.Concrete;"), "financial -> concrete");
            Assert.IsTrue(Has(k, "default: return TownSurface.Brick;"), "oldtown / industrial -> brick default");
            // cache key includes surface + tiling so tint variants share one texture but keep separate _BaseColor
            Assert.IsTrue(Has(k, "if (surface.HasValue) key += \"_T\" + (int)surface.Value + \"_\" + tq;"), "cache key carries surface + tiling");
            // tower glass stays smooth; roofs / plinth / timber / corrugated surfaces are wired
            Assert.IsTrue(Has(k, "p.Glass = Lit(cGlass, glassMetal, glassSmooth, owned);"), "tower glass stays smooth (no texture)");
            Assert.IsTrue(Has(k, "p.Roof = Lit(cRoof, 0.05f, 0.25f, owned, TownSurface.Shingle"), "roofs = shingle");
            Assert.IsTrue(Has(k, "p.Plinth = Lit(cPl, 0.02f, 0.20f, owned, TownSurface.Concrete"), "plinth = concrete");
            Assert.IsTrue(Has(k, "p.Wood = Lit(cWood, 0.02f, 0.22f, owned, TownSurface.Wood"), "timber = wood");
            Assert.IsTrue(Has(k, "p.Corr = Lit(cMetalL, 0.45f, 0.36f, owned, TownSurface.Corrugated, 3.5f);"), "corrugated shed material");
            Assert.IsTrue(Has(k, "p.RoofMetal = Lit(new Color(0.44f, 0.43f, 0.40f), 0.40f, 0.34f, owned, TownSurface.Corrugated, 3f);"), "corrugated sawtooth roof material");
            // facade grammar upgrades per archetype
            string[] tokens =
            {
                "FasciaFrame", "SignPanel", "WinFrame_", "WinSash_", "HangSign", "RoofHatch",
                "StoopNewel", "DoorTransom", "HouseNumber", "GroundFrame_", "Planter_", "PlanterGreen_", "ChimneyB",
                "PlinthCap", "AddressLintel", "AddressPlate", "BeltTop", "ParapetCapBack",
                "LobbySignGlow", "PodiumBayFrame_", "PodiumBayAwning_", "TierLedge_", "MechPenthouse", "MechLouver",
                "Material wall = brick ? p.Walls[0] : p.Corr;", "BrickBase", "RollDoorJambL_", "RollDoorJambR_", "DockStep", "ClerestoryBand", "Downpipe"
            };
            for (int i = 0; i < tokens.Length; i++) Assert.IsTrue(Has(k, tokens[i]), "facade grammar token " + tokens[i]);
            Assert.IsTrue(Has(k, "p.RoofMetal, false, Quaternion.Euler(-angSaw, 0f, 0f));"), "sawtooth roof uses the corrugated roof material");
            // collider contract unchanged: still only the solid bodies
            Assert.AreEqual(5, CountOf(k, ", wall, true);"), "still 5 solid wall-box colliders");
            Assert.IsFalse(Has(k, "AddComponent<"), "still no components / lights in the kit");
        }

        [Test]
        public void BuilderSource_UsesTownTextureLibrary_AndRendersPocketLots()
        {
            string b = ReadSource(BuilderPath);
            Assert.IsTrue(Has(b, "TownTextureLibrary.Apply(_ground, TownSurface.Dirt, 12f);"), "ground = packed dirt");
            Assert.IsTrue(Has(b, "TownTextureLibrary.Apply(_asphalt, TownSurface.Asphalt, 8f);"), "roads = asphalt");
            Assert.IsTrue(Has(b, "TownTextureLibrary.Apply(_sidewalk, TownSurface.Sidewalk, 6f);"), "sidewalks = sidewalk slabs");
            Assert.IsTrue(Has(b, "TownTextureLibrary.Apply(_plaza, TownSurface.Concrete, 4f);"), "plazas = concrete");
            Assert.IsTrue(Has(b, "TownTextureLibrary.Apply(_plank, TownSurface.Wood, 2f);"), "pier / timber = wood");
            Assert.IsTrue(Has(b, "TownTextureLibrary.Apply(_green, TownSurface.Grass, 8f);"), "park grass = grass");
            Assert.IsFalse(Has(b, "TownTextureLibrary.Apply(_water"), "water stays smooth reflective");
            Assert.IsTrue(Has(b, "TownTextureLibrary.Apply(mats[i], surface, tiling);"), "house placeholder facades share the kit surface per theme");
            // every material is still created once via Lit/Glow and tracked in _owned
            Assert.IsTrue(Has(b, "_owned.Add(m);"), "material tracking unchanged");
            Assert.AreEqual(2, CountOf(b, "_owned.Add(m);"), "Lit + Glow are the only material registration sites");
            // pocket lots: plan field GrandTownLayout.pocketLots (List<TownPocketSpec>), rendered under Grand_Pockets
            Assert.IsTrue(Has(b, "BuildPlaces();\n            BuildPockets();\n            BuildBuildings();"), "pockets are built with the town");
            Assert.IsTrue(Has(b, "private void BuildPockets()"), "pocket builder method");
            Assert.IsTrue(Has(b, "_pocketRoot = Group(\"Grand_Pockets\");"), "pocket root group");
            Assert.IsTrue(Has(b, "List<TownPocketSpec> pockets = _layout.pocketLots;"), "reads the plan pocketLots list");
            Assert.IsFalse(Has(b, "GetField("), "no reflection needed for pockets");
            Assert.IsTrue(Has(b, "if (kind.IndexOf(\"parking\", StringComparison.OrdinalIgnoreCase) >= 0)"), "parking kind test (before park)");
            Assert.IsTrue(Has(b, "else if (kind.IndexOf(\"park\", StringComparison.OrdinalIgnoreCase) >= 0)"), "park kind test");
            // parking = asphalt slab (top RoadTopY) + white stall lines + low timber fence
            Assert.IsTrue(Has(b, "Slab(_pocketRoot, \"PocketParking_\" + id, r.CenterX, r.CenterZ, r.Width, r.Depth, RoadTopY, _asphalt, true);"), "parking slab = textured asphalt at RoadTopY");
            Assert.IsTrue(Has(b, "\"StallLine_\" + id"), "white stall lines");
            Assert.IsTrue(Has(b, "_lineWhite, false);"), "stall lines use the white line material");
            Assert.IsTrue(Has(b, "\"PocketPost_\" + id"), "low fence posts");
            Assert.IsTrue(Has(b, "\"PocketRail_\" + id"), "fence rails");
            // park = grass slab (top 0.05) + concrete cross path + 3-6 trees + 1-2 benches
            Assert.IsTrue(Has(b, "const float top = 0.05f;"), "pocket park top 0.05");
            Assert.IsTrue(Has(b, "Slab(_pocketRoot, \"PocketPark_\" + id, r.CenterX, r.CenterZ, r.Width, r.Depth, top, LitGreen(), true);"), "park slab = textured grass");
            Assert.IsTrue(Has(b, "\"PocketPathEW_\" + id") && Has(b, "\"PocketPathNS_\" + id"), "concrete cross path");
            Assert.IsTrue(Has(b, "int trees = 3 + (idx % 4);"), "3-6 trees");
            Assert.IsTrue(Has(b, "int benches = 1 + (idx & 1);"), "1-2 benches");
            // still exactly one Grand_ground slab and no realtime lights added
            Assert.AreEqual(1, CountOf(b, "Box(_root, \"Grand_ground\","), "still one full-world Grand_ground slab");
            Assert.IsFalse(Has(b, "AddComponent<Light>"), "no realtime Light in the builder");
            // the plan exposes pocketLots with string kind "parking"/"park" + rect: the builder's kind tests match it
            string plan = ReadSource("Assets/_Project/Scripts/Core/Sim/World/GrandTownPlan.cs");
            Assert.IsTrue(Has(plan, "public readonly List<TownPocketSpec> pocketLots"), "plan exposes pocketLots");
            Assert.IsTrue(Has(b, "kind.IndexOf(\"parking\", StringComparison.OrdinalIgnoreCase) >= 0"), "parking kind matches the plan's \"parking\"");
            Assert.IsTrue(Has(b, "kind.IndexOf(\"park\", StringComparison.OrdinalIgnoreCase) >= 0"), "park kind matches the plan's \"park\"");
            GrandTownLayout L = Make();
            int parking = 0, parks = 0;
            for (int i = 0; i < L.pocketLots.Count; i++)
            {
                TownRect r = L.pocketLots[i].rect;
                Assert.IsTrue(r.Width >= 4f && r.Depth >= 4f, "pocket " + i + " big enough for the builder's 4 m minimum (" + r.Width + " x " + r.Depth + ")");
                if (L.pocketLots[i].kind == "parking") parking++;
                else if (L.pocketLots[i].kind == "park") parks++;
                else Assert.Fail("pocket " + i + " unknown kind '" + L.pocketLots[i].kind + "'");
            }
            Assert.Greater(L.pocketLots.Count, 0, "plan places pocket lots");
        }

        [Test]
        public void SchemeBuildingsGrandA_FrontFacesStreet_ForRealLots()
        {
            // World-space check of the three Grand A buildings: frame origin at the lot centre, +Z rotated by
            // yaw 270 -> world -X, i.e. the front wall (local z = zf) sits toward Founders Spur Ave /
            // Motel Row Avenue / Foundry Avenue and the whole footprint stays inside the 18 x 22 m lot.
            GrandTownLayout L = Make();
            string[] keys = { "lot_pack", "lot_vapes", "lot_chopshop" };
            for (int k = 0; k < keys.Length; k++)
            {
                SchemeLotSpec lot = L.LotById(keys[k]);
                Assert.IsNotNull(lot, keys[k]);
                float cx, cz, w, d, yaw, y; int lvl;
                AdapterFrame(lot, out cx, out cz, out w, out d, out yaw, out y, out lvl);
                Assert.AreEqual(270f, yaw, 1e-3f, keys[k] + " faces -X (toward its north-south avenue)");
                float D = Math.Min(d - 1.5f, 16.5f);
                float zb = -d * 0.5f + 0.75f, zf = zb + D;
                float frontWorldX = cx - zf;       // local +Z = world -X for yaw 270
                float backWorldX = cx - zb;
                StreetSpec street = L.StreetByName(lot.streetName);
                Assert.IsNotNull(street);
                Assert.IsFalse(street.eastWest, keys[k] + " street runs north-south");
                Assert.IsTrue(frontWorldX < backWorldX, keys[k] + " front is on the -X side");
                Assert.IsTrue(frontWorldX > lot.rect.minX, keys[k] + " front wall inside the lot (setback apron remains)");
                Assert.IsTrue(frontWorldX > street.centerCoord, keys[k] + " street lies in front of the building");
                Assert.IsTrue(frontWorldX > lot.rect.minX && frontWorldX < cx, keys[k] + " front wall sits inside the lot, on the -X side");
                Assert.IsTrue(Math.Abs(frontWorldX - street.centerCoord) < Math.Abs(backWorldX - street.centerCoord), keys[k] + " front wall nearer the street");
                Assert.IsTrue(frontWorldX - street.centerCoord < street.width * 0.5f + 2f + 3f, keys[k] + " front within setback + sidewalk + half road of the street centre");
                Assert.IsTrue(zf <= d * 0.5f && -zb <= d * 0.5f, keys[k] + " footprint inside lot depth");
                Assert.IsTrue(D <= 16.5f + 1e-4f && D <= d - 1.5f + 1e-4f, keys[k] + " D within 16.5 cap");
            }
        }
    }
}
