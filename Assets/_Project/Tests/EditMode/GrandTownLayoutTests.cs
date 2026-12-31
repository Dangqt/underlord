using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Engine-free checks for the Grand Town contract (GrandTownPlan) and its runtime consumers:
    ///   - pure plan checks (layout v5 compact town, docs/team/ashford-compact-v5-lod-nav.md sec. A): counts, goal
    ///     bounds, the regular level-1 grid (30 streets: 7 m Main St family, 6 m South / North / Founders / Center /
    ///     East, 7.5 m boulevards and 6.5 m avenues, 1.5 m sidewalks), the five reserved reworkSites on the Main St /
    ///     North St frontages (v5 rects), scheme-lot orientation vs. the SchemeBuildingsGrandA adapter math,
    ///     district gates (5 gated districts; spans 7 / 7.5 / 6.5 matching the road widths), landmarks, places and
    ///     the sidewalk strip cut algorithm (1.5 m bands, seams at the v5 grid);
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
        private const float SidewalkWidth = 1.5f;   // v5 compact layout (GrandTownBuilder.SidewalkWidth unchanged)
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
            Assert.AreEqual(30, L.streets.Count, "v5 grid: 30 streets (same street set as v4, narrower asphalt)");
            Assert.AreEqual(7, L.districts.Count);
            Assert.AreEqual(7, L.schemeLots.Count);
            Assert.AreEqual(7, L.places.Count);
            Assert.AreEqual(5, L.reworkSites.Count);
            // 1 main_street + 5 gates (districts with unlockLevel > 1) + 7 scheme lots + 6 non-water places
            int gatedDistricts = 0, nonWaterPlaces = 0;
            for (int d = 0; d < L.districts.Count; d++) if (L.districts[d].unlockLevel > 1) gatedDistricts++;
            for (int p = 0; p < L.places.Count; p++) if (L.places[p].kind != PlaceKind.Water) nonWaterPlaces++;
            Assert.AreEqual(5, gatedDistricts, "5 gated districts");
            Assert.AreEqual(6, nonWaterPlaces, "6 non-water places");
            Assert.AreEqual(1 + gatedDistricts + L.schemeLots.Count + nonWaterPlaces, L.landmarks.Count,
                "landmark count = main_street + gates + scheme lots + non-water places");
            Assert.AreEqual(19, L.landmarks.Count);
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

            // Dense-plan contract (v5 compact town, docs/team/ashford-compact-v5-lod-nav.md sec. A): 560-760
            // building lots, >= 140 real houses, pockets capped at 6, every district populated, valid
            // kind/houseKey/rowIndex/themeId/yaw on every lot.
            Assert.GreaterOrEqual(L.buildings.Count, 560, "dense plan building lots (v5 lower bound 560)");
            Assert.LessOrEqual(L.buildings.Count, 760, "dense plan building lots (v5 upper bound 760)");
            Assert.LessOrEqual(L.pocketLots.Count, 6, "v5 pocket reserve cap 6 (12 x 12 m min)");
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
            Assert.GreaterOrEqual(houses, 140, "real-house lots (kind == House), v5 >= 140");
            Assert.AreEqual(houses, kindCounts[(int)TownLotKind.House], "house count consistent");
            for (int d = 0; d < L.districts.Count; d++)
                Assert.Greater(districtBuildings[d], 0, "district " + L.districts[d].id + " has at least one building");
            for (int q = 0; q < 4; q++) Assert.Greater(yawCounts[q], 0, "buildings with yaw " + (q * 90));
        }

        [Test]
        public void NewCoreStreets_V5_Rects_And_Widths()
        {
            // v5 compact town (docs/team/ashford-compact-v5-lod-nav.md sec. A): street centerlines are unchanged,
            // widths drop to 6 / 6.5 / 7 / 7.5 m: Main St family 7 m (rect z 26.5..33.5), South Street 6 m
            // (z -23..-17), North Street 6 m (z 77..83), Founders Avenue 6 m (x -31..-25), Center Street 6 m
            // (x 41..47), East Avenue 6 m (x 113..119).
            GrandTownLayout L = Make();
            StreetSpec mw = L.StreetByName("Main St West");
            StreetSpec m = L.StreetByName("Main St");
            StreetSpec me = L.StreetByName("Main St East");
            StreetSpec ss = L.StreetByName("South Street");
            StreetSpec ns = L.StreetByName("North Street");
            StreetSpec fa = L.StreetByName("Founders Avenue");
            StreetSpec cs = L.StreetByName("Center Street");
            StreetSpec ea = L.StreetByName("East Avenue");
            Assert.IsNotNull(mw); Assert.IsNotNull(m); Assert.IsNotNull(me);
            Assert.IsNotNull(ss); Assert.IsNotNull(ns); Assert.IsNotNull(fa); Assert.IsNotNull(cs); Assert.IsNotNull(ea);

            Assert.AreEqual(7f, mw.width, Eps, "Main St West width 7"); Assert.IsTrue(mw.eastWest); Assert.AreEqual(30f, mw.centerCoord, Eps);
            AssertRect(mw.rect, -100f, 26.5f, 0f, 33.5f, "Main St West rect");
            Assert.AreEqual(7f, m.width, Eps, "Main St width 7"); Assert.IsTrue(m.eastWest); Assert.AreEqual(30f, m.centerCoord, Eps);
            AssertRect(m.rect, 0f, 26.5f, 120f, 33.5f, "Main St rect");
            Assert.AreEqual(7f, me.width, Eps, "Main St East width 7"); Assert.IsTrue(me.eastWest); Assert.AreEqual(30f, me.centerCoord, Eps);
            AssertRect(me.rect, 120f, 26.5f, 250f, 33.5f, "Main St East rect");
            Assert.AreEqual(6f, ss.width, Eps, "South Street width 6"); Assert.IsTrue(ss.eastWest); Assert.AreEqual(-20f, ss.centerCoord, Eps);
            AssertRect(ss.rect, -100f, -23f, 250f, -17f, "South Street rect");
            Assert.AreEqual(6f, ns.width, Eps, "North Street width 6"); Assert.IsTrue(ns.eastWest); Assert.AreEqual(80f, ns.centerCoord, Eps);
            AssertRect(ns.rect, -100f, 77f, 250f, 83f, "North Street rect");
            Assert.AreEqual(6f, fa.width, Eps, "Founders Avenue width 6"); Assert.IsFalse(fa.eastWest); Assert.AreEqual(-28f, fa.centerCoord, Eps);
            AssertRect(fa.rect, -31f, -60f, -25f, 110f, "Founders Avenue rect");
            Assert.AreEqual(6f, cs.width, Eps, "Center Street width 6"); Assert.IsFalse(cs.eastWest); Assert.AreEqual(44f, cs.centerCoord, Eps);
            AssertRect(cs.rect, 41f, -60f, 47f, 110f, "Center Street rect");
            Assert.AreEqual(6f, ea.width, Eps, "East Avenue width 6"); Assert.IsFalse(ea.eastWest); Assert.AreEqual(116f, ea.centerCoord, Eps);
            AssertRect(ea.rect, 113f, -60f, 119f, 110f, "East Avenue rect");

            // 72 m N-S avenue spacing (Founders -28, Center 44, East 116) and 50 m E-W spacing
            // (South -20, Main 30, North 80) are unchanged from v3/v4; the Main St family shares z = 30.
            Assert.AreEqual(72f, cs.centerCoord - fa.centerCoord, Eps, "Founders -> Center 72 m");
            Assert.AreEqual(72f, ea.centerCoord - cs.centerCoord, Eps, "Center -> East 72 m");
            Assert.AreEqual(50f, m.centerCoord - ss.centerCoord, Eps, "South -> Main 50 m");
            Assert.AreEqual(50f, ns.centerCoord - m.centerCoord, Eps, "Main -> North 50 m");
            Assert.AreEqual(m.centerCoord, mw.centerCoord, Eps, "Main St West shares the Main St centre line");
            Assert.AreEqual(m.centerCoord, me.centerCoord, Eps, "Main St East shares the Main St centre line");

            // every street in the v5 plan is 6, 6.5, 7 or 7.5 m wide and its asphalt rect matches that width
            for (int i = 0; i < L.streets.Count; i++)
            {
                StreetSpec st = L.streets[i];
                bool okW = Math.Abs(st.width - 6f) < Eps || Math.Abs(st.width - 6.5f) < Eps
                    || Math.Abs(st.width - 7f) < Eps || Math.Abs(st.width - 7.5f) < Eps;
                Assert.IsTrue(okW, "street " + st.name + " width " + st.width + " is 6, 6.5, 7 or 7.5 m");
                Assert.IsTrue(Math.Abs(st.rect.Width - st.width) < Eps || Math.Abs(st.rect.Depth - st.width) < Eps, "street " + st.name + " rect matches its width");
            }
            // width tiers (v5 sec. A table): the 8 wide avenues/boulevards are 7.5 m (+/-3.75 about centre),
            // the 14 ordinary avenues/streets 6.5 m (+/-3.25 about centre)
            string[] wide = { "Bayfront Boulevard", "Commerce Row", "Motel Strip", "Foundry Crossing", "Hillside Crescent", "Hillside Spine", "Dock Avenue", "Downtown Avenue" };
            for (int i = 0; i < wide.Length; i++) Assert.AreEqual(7.5f, L.StreetByName(wide[i]).width, Eps, wide[i] + " width 7.5");
            string[] narrow = { "Hillside Road", "Foundry Road", "Waterfront Drive", "Foundry Spine", "Skyline Avenue", "Pier Road", "Hillside Way", "Cannery Road", "Motel Row Avenue", "Tower Avenue", "Foundry Avenue", "Skyline East Avenue", "Smelter Street", "Exchange Street" };
            for (int i = 0; i < narrow.Length; i++) Assert.AreEqual(6.5f, L.StreetByName(narrow[i]).width, Eps, narrow[i] + " width 6.5");
            AssertRect(L.StreetByName("Downtown Avenue").rect, -103.75f, -60f, -96.25f, 110f, "Downtown Avenue rect");
            AssertRect(L.StreetByName("Commerce Row").rect, -100f, 106.25f, 120f, 113.75f, "Commerce Row rect");
            AssertRect(L.StreetByName("Dock Avenue").rect, -103.75f, -200f, -96.25f, -60f, "Dock Avenue rect");
            AssertRect(L.StreetByName("Hillside Spine").rect, -103.75f, 110f, -96.25f, 260f, "Hillside Spine rect");
            AssertRect(L.StreetByName("Bayfront Boulevard").rect, -260f, -63.75f, 250f, -56.25f, "Bayfront Boulevard rect");
            AssertRect(L.StreetByName("Foundry Avenue").rect, 246.75f, -200f, 253.25f, 110f, "Foundry Avenue rect");
            AssertRect(L.StreetByName("Foundry Road").rect, 250f, 26.75f, 380f, 33.25f, "Foundry Road rect");
            AssertRect(L.StreetByName("Skyline Avenue").rect, -100f, 186.75f, 380f, 193.25f, "Skyline Avenue rect");
            int n7 = 0, n6 = 0, n75 = 0, n65 = 0;
            for (int i = 0; i < L.streets.Count; i++)
            {
                float w = L.streets[i].width;
                if (Math.Abs(w - 7f) < Eps) n7++;
                else if (Math.Abs(w - 6f) < Eps) n6++;
                else if (Math.Abs(w - 7.5f) < Eps) n75++;
                else if (Math.Abs(w - 6.5f) < Eps) n65++;
            }
            Assert.AreEqual(3, n7, "3 Main St family streets at 7 m");
            Assert.AreEqual(5, n6, "5 core streets at 6 m (South, North, Founders, Center, East)");
            Assert.AreEqual(8, n75, "8 wide avenues/boulevards at 7.5 m");
            Assert.AreEqual(14, n65, "14 avenues/streets at 6.5 m");
            Assert.AreEqual(30, n7 + n6 + n75 + n65, "every street has one of the four v5 widths");
        }

        [Test]
        public void SchemeLotAdapter_MatchesRealPlan_ForPackVapesChopShop()
        {
            GrandTownLayout L = Make();
            // lot_pack rect (-91,35.5)-(-69,53.5) yaw 180 lvl 1 on Main St West (Downtown is open from the start;
            // Downtown block C1 x R3, north side of Main St West, facing south toward the street). v5: the lot
            // sits 0.5 m behind the 1.5 m Main St West sidewalk back edge (asphalt north edge z 33.5, sidewalk
            // 33.5..35.0, lot starts at z 35.5).
            SchemeLotSpec pack = L.LotById("lot_pack");
            Assert.IsNotNull(pack);
            Assert.AreEqual(SchemeLotKind.Pack, pack.kind);
            Assert.AreEqual("Main St West", pack.streetName);
            Assert.AreEqual(-91f, pack.rect.minX, 1e-3f);
            Assert.AreEqual(35.5f, pack.rect.minZ, 1e-3f);
            Assert.AreEqual(-69f, pack.rect.maxX, 1e-3f);
            Assert.AreEqual(53.5f, pack.rect.maxZ, 1e-3f);
            Assert.AreEqual(180f, pack.yaw, 1e-3f);
            Assert.AreEqual(1, pack.unlockLevel);
            float cx, cz, w, d, yaw, y; int lvl;
            AdapterFrame(pack, out cx, out cz, out w, out d, out yaw, out y, out lvl);
            Assert.AreEqual(-80f, cx, 1e-3f);
            Assert.AreEqual(44.5f, cz, 1e-3f);
            Assert.AreEqual(22f, w, 1e-3f);   // along the east-west street (x -91..-69)
            Assert.AreEqual(18f, d, 1e-3f);   // depth to the street (z 35.5..53.5)
            Assert.AreEqual(180f, yaw, 1e-4f);
            Assert.AreEqual(0.02f, y, 1e-5f);
            Assert.AreEqual(1, lvl);
            float fx, fz;
            Forward(yaw, out fx, out fz);
            Assert.AreEqual(0f, fx, 1e-4f); Assert.AreEqual(-1f, fz, 1e-4f, "yaw 180 faces -Z (south, toward Main St West)");
            // v5: Main St West asphalt north edge z 33.5, sidewalk band 33.5..35.0, lot starts at 35.5 (0.5 m gap)
            StreetSpec packStreet = L.StreetByName("Main St West");
            Assert.AreEqual(33.5f, packStreet.rect.maxZ, 1e-3f, "Main St West north asphalt edge z 33.5");
            Assert.AreEqual(35.0f, packStreet.rect.maxZ + SidewalkWidth, 1e-3f, "Main St West north sidewalk back z 35.0");
            Assert.AreEqual(35.5f, pack.rect.minZ, 1e-3f, "lot_pack starts 0.5 m behind the sidewalk back");

            // lot_vapes rect (70,35.5)-(92,53.5) yaw 180 lvl 2 on Main St (Old Town block C3 x R3, clear of
            // Center St 41..47 and East Ave 113..119; Motel Row unlocks at level 2). v5: 0.5 m behind the Main St
            // north sidewalk back edge z 35.0 (asphalt north edge z 33.5).
            SchemeLotSpec vapes = L.LotById("lot_vapes");
            Assert.IsNotNull(vapes);
            Assert.AreEqual(SchemeLotKind.Vapes, vapes.kind);
            Assert.AreEqual("Main St", vapes.streetName);
            Assert.AreEqual(70f, vapes.rect.minX, 1e-3f);
            Assert.AreEqual(35.5f, vapes.rect.minZ, 1e-3f);
            Assert.AreEqual(92f, vapes.rect.maxX, 1e-3f);
            Assert.AreEqual(53.5f, vapes.rect.maxZ, 1e-3f);
            Assert.AreEqual(180f, vapes.yaw, 1e-3f);
            Assert.AreEqual(2, vapes.unlockLevel);
            AdapterFrame(vapes, out cx, out cz, out w, out d, out yaw, out y, out lvl);
            Assert.AreEqual(81f, cx, 1e-3f);
            Assert.AreEqual(44.5f, cz, 1e-3f);
            Assert.AreEqual(22f, w, 1e-3f);
            Assert.AreEqual(18f, d, 1e-3f);
            Assert.AreEqual(180f, yaw, 1e-4f);
            Assert.AreEqual(2, lvl);
            StreetSpec main = L.StreetByName("Main St");
            Assert.AreEqual(33.5f, main.rect.maxZ, 1e-3f, "Main St north asphalt edge z 33.5");
            Assert.AreEqual(35.0f, main.rect.maxZ + SidewalkWidth, 1e-3f, "Main St north sidewalk back z 35.0");
            Assert.AreEqual(35.5f, vapes.rect.minZ, 1e-3f, "lot_vapes starts 0.5 m behind the sidewalk back");
            Assert.IsTrue(vapes.rect.minX > L.StreetByName("Center Street").rect.maxX && vapes.rect.maxX < L.StreetByName("East Avenue").rect.minX,
                "lot_vapes sits between Center Street (41..47) and East Avenue (113..119)");

            // lot_chopshop (255.25,-90)-(273.25,-68) yaw 270 lvl 4 on Foundry Avenue: 0.5 m behind the 1.5 m
            // Foundry Avenue east sidewalk back (6.5 m asphalt 246.75..253.25, sidewalk 253.25..254.75, lot at 255.25).
            SchemeLotSpec chop = L.LotById("lot_chopshop");
            Assert.IsNotNull(chop);
            Assert.AreEqual(SchemeLotKind.ChopShop, chop.kind);
            Assert.AreEqual("Foundry Avenue", chop.streetName);
            Assert.AreEqual(255.25f, chop.rect.minX, 1e-3f);
            Assert.AreEqual(-90f, chop.rect.minZ, 1e-3f);
            Assert.AreEqual(273.25f, chop.rect.maxX, 1e-3f);
            Assert.AreEqual(-68f, chop.rect.maxZ, 1e-3f);
            Assert.AreEqual(270f, chop.yaw, 1e-3f);
            Assert.AreEqual(4, chop.unlockLevel);
            AdapterFrame(chop, out cx, out cz, out w, out d, out yaw, out y, out lvl);
            Assert.AreEqual(264.25f, cx, 1e-3f);
            Assert.AreEqual(-79f, cz, 1e-3f);
            Assert.AreEqual(22f, w, 1e-3f);
            Assert.AreEqual(18f, d, 1e-3f);
            Assert.AreEqual(270f, yaw, 1e-4f);
            Assert.AreEqual(4, lvl);
            StreetSpec chopStreet = L.StreetByName("Foundry Avenue");
            Assert.AreEqual(253.25f, chopStreet.rect.maxX, 1e-3f, "Foundry Avenue east asphalt edge x 253.25");
            Assert.AreEqual(254.75f, chopStreet.rect.maxX + SidewalkWidth, 1e-3f, "Foundry Avenue east sidewalk back x 254.75");
            Assert.AreEqual(255.25f, chop.rect.minX, 1e-3f, "lot_chopshop starts 0.5 m behind the sidewalk back");

            // every scheme lot sits 0.5 m behind its street's 1.5 m sidewalk back (v5 rule, all 7 lots)
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                SchemeLotSpec lot = L.schemeLots[i];
                StreetSpec st = L.StreetByName(lot.streetName);
                Assert.IsNotNull(st, lot.id + " street " + lot.streetName);
                bool highSide = lot.yaw == 180f || lot.yaw == 270f;   // 180 faces -Z on a north lot, 270 faces -X on an east lot
                if (st.eastWest)
                {
                    float sidewalkBack = highSide ? st.rect.maxZ + SidewalkWidth : st.rect.minZ - SidewalkWidth;
                    float lotEdge = highSide ? lot.rect.minZ : lot.rect.maxZ;
                    Assert.AreEqual(0.5f, Math.Abs(lotEdge - sidewalkBack), 1e-3f, lot.id + " 0.5 m behind the " + st.name + " sidewalk back");
                }
                else
                {
                    float sidewalkBack = highSide ? st.rect.maxX + SidewalkWidth : st.rect.minX - SidewalkWidth;
                    float lotEdge = highSide ? lot.rect.minX : lot.rect.maxX;
                    Assert.AreEqual(0.5f, Math.Abs(lotEdge - sidewalkBack), 1e-3f, lot.id + " 0.5 m behind the " + st.name + " sidewalk back");
                }
            }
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
                // and the front point must not cross the street's asphalt edge (the 2 m scheme-lot setback holds)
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

                // explicit real cases (v5: gate positions unchanged, spans follow the new 7 / 7.5 / 6.5 m roads):
                // Motel Row (140, 30) yaw 90 on Main St East (clear of the Main St East seam at x=120 / East
                // Avenue asphalt 113..119); Cannery
                // (-100, -62) yaw 180 on Dock Avenue; Foundry (252, 30)
                // yaw 90 on Foundry Road; Hillside (-102, 30) yaw 270 on Hillside Road; Skyline (170, 120)
                // yaw 0 on Tower Avenue. Old Town + Downtown are open at level 1 (no gate).
                if (d.id == "motel_row")
                {
                    Assert.AreEqual(140f, d.gateX, 1f); Assert.AreEqual(30f, d.gateZ, 1f);
                    Assert.AreEqual(90f, d.gateYaw, 1f); Assert.IsTrue(d.gateOnEastWestRoad);
                    Assert.AreEqual(7f, d.gateSpan, 1e-3f, "barrier spans Main St East (v5 width 7)");
                    Assert.AreEqual(7f, on.width, 1e-3f, "Main St East is 7 m wide");
                    Assert.AreEqual(0f, longX, 1e-4f); Assert.AreEqual(-1f, longZ, 1e-4f);
                    Assert.AreEqual("Main St East", on.name);
                    Assert.IsTrue(d.gateX > L.StreetByName("East Avenue").rect.maxX, "motel_row gate sits east of East Avenue (x 113..119)");
                    Assert.IsTrue(d.gateX >= on.rect.minX && d.gateX <= on.rect.maxX, "gate inside Main St East x 120..250");
                }
                if (d.id == "cannery")
                {
                    Assert.AreEqual(-100f, d.gateX, 1f); Assert.AreEqual(-62f, d.gateZ, 1f);
                    Assert.AreEqual(180f, d.gateYaw, 1f); Assert.IsFalse(d.gateOnEastWestRoad);
                    Assert.AreEqual(7.5f, d.gateSpan, 1e-3f, "barrier spans Dock Avenue (v5 width 7.5)");
                    Assert.AreEqual(7.5f, on.width, 1e-3f, "Dock Avenue is 7.5 m wide");
                    Assert.AreEqual(-1f, longX, 1e-4f); Assert.AreEqual(0f, longZ, 1e-4f); // long axis along X -> blocks Z travel
                    Assert.AreEqual("Dock Avenue", on.name);
                }
                if (d.id == "foundry")
                {
                    Assert.AreEqual(252f, d.gateX, 1f); Assert.AreEqual(30f, d.gateZ, 1f);
                    Assert.AreEqual(90f, d.gateYaw, 1f); Assert.IsTrue(d.gateOnEastWestRoad);
                    Assert.AreEqual(6.5f, d.gateSpan, 1e-3f, "barrier spans Foundry Road (v5 width 6.5)");
                    Assert.AreEqual(6.5f, on.width, 1e-3f, "Foundry Road is 6.5 m wide");
                    Assert.AreEqual(0f, longX, 1e-4f); Assert.AreEqual(-1f, longZ, 1e-4f);
                    Assert.AreEqual("Foundry Road", on.name);
                }
                if (d.id == "hillside")
                {
                    Assert.AreEqual(-102f, d.gateX, 1f); Assert.AreEqual(30f, d.gateZ, 1f);
                    Assert.AreEqual(270f, d.gateYaw, 1f); Assert.IsTrue(d.gateOnEastWestRoad);
                    Assert.AreEqual(6.5f, d.gateSpan, 1e-3f, "barrier spans Hillside Road (v5 width 6.5)");
                    Assert.AreEqual(6.5f, on.width, 1e-3f, "Hillside Road is 6.5 m wide");
                    Assert.AreEqual(0f, longX, 1e-4f); Assert.AreEqual(1f, longZ, 1e-4f);
                    Assert.AreEqual("Hillside Road", on.name);
                }
                if (d.id == "skyline")
                {
                    Assert.AreEqual(170f, d.gateX, 1f); Assert.AreEqual(120f, d.gateZ, 1f);
                    Assert.AreEqual(0f, d.gateYaw, 1f); Assert.IsFalse(d.gateOnEastWestRoad);
                    Assert.AreEqual(6.5f, d.gateSpan, 1e-3f, "barrier spans Tower Avenue (v5 width 6.5)");
                    Assert.AreEqual(6.5f, on.width, 1e-3f, "Tower Avenue is 6.5 m wide");
                    Assert.AreEqual(1f, longX, 1e-4f); Assert.AreEqual(0f, longZ, 1e-4f);
                    Assert.AreEqual("Tower Avenue", on.name);
                }
                // v5 builder corridor = gateSpan + 2 * SidewalkWidth = gateSpan + 3 m (1.5 m sidewalks unchanged)
                float corridor = d.gateSpan + 2f * SidewalkWidth;
                Assert.AreEqual(d.gateSpan + 3f, corridor, Eps, d.id + " gate corridor = span + 3");
                // barrier boards + arch stay inside the corridor (posts at corridor/2 + 0.45, board = corridor - 0.9)
                Assert.IsTrue(on.width >= 6f && on.width <= 7.5f, d.id + " gate road width in the v5 range 6..7.5 m");
                checkedGates++;
            }
            Assert.AreEqual(5, checkedGates);
            // the five v5 gate spans: motel_row 7, cannery 7.5, foundry 6.5, hillside 6.5, skyline 6.5
            for (int i = 0; i < L.districts.Count; i++)
            {
                DistrictSpec d = L.districts[i];
                if (d.id == "motel_row") Assert.AreEqual(7f, d.gateSpan, 1e-3f, "motel_row gateSpan 7");
                if (d.id == "cannery") Assert.AreEqual(7.5f, d.gateSpan, 1e-3f, "cannery gateSpan 7.5");
                if (d.id == "foundry") Assert.AreEqual(6.5f, d.gateSpan, 1e-3f, "foundry gateSpan 6.5");
                if (d.id == "hillside") Assert.AreEqual(6.5f, d.gateSpan, 1e-3f, "hillside gateSpan 6.5");
                if (d.id == "skyline") Assert.AreEqual(6.5f, d.gateSpan, 1e-3f, "skyline gateSpan 6.5");
            }
            Assert.AreEqual(7f, L.StreetByName("Main St East").width, Eps);
            Assert.AreEqual(7.5f, L.StreetByName("Dock Avenue").width, Eps);
            Assert.AreEqual(6.5f, L.StreetByName("Foundry Road").width, Eps);
            Assert.AreEqual(6.5f, L.StreetByName("Hillside Road").width, Eps);
            Assert.AreEqual(6.5f, L.StreetByName("Tower Avenue").width, Eps);
            Assert.IsTrue(L.IsUnlocked(1, 1), "Downtown is unlocked at level 1");
            Assert.AreEqual(1, L.districts[1].unlockLevel);
            Assert.AreEqual(2, L.districts[2].unlockLevel);
        }

        [Test]
        public void SidewalkStrips_NeverOverlap_OrCrossRoads_AndSeamAtTheNewCore()
        {
            // v5 compact town (docs/team/ashford-compact-v5-lod-nav.md sec. A): 1.5 m sidewalk strips on roads of
            // 6 / 6.5 / 7 / 7.5 m. Crossing zones (asphalt + both 1.5 m sidewalk bands) are recomputed from the
            // plan rects:
            //   Main St family  asphalt z 26.5..33.5  -> bands 25.0..26.5 / 33.5..35.0, zone z 25..35
            //   South Street    asphalt z -23..-17    -> bands -24.5..-23 / -17..-15.5,  zone z -24.5..-15.5
            //   North Street    asphalt z 77..83      -> bands 75.5..77 / 83..84.5,      zone z 75.5..84.5
            //   Founders Ave    asphalt x -31..-25    -> bands -32.5..-31 / -25..-23.5,  zone x -32.5..-23.5
            //   Center Street   asphalt x 41..47      -> bands 39.5..41 / 47..48.5,      zone x 39.5..48.5
            //   East Avenue     asphalt x 113..119    -> bands 111.5..113 / 119..120.5,  zone x 111.5..120.5
            //   Downtown Ave    asphalt x -103.75..-96.25 -> zone x -105.25..-94.75
            //   Motel Row Ave   asphalt x 166.75..173.25  -> zone x 165.25..174.75
            //   Foundry Avenue  asphalt x 246.75..253.25  -> zone x 245.25..254.75
            GrandTownLayout L = Make();
            List<Strip> slabs = BuildSlabs(L);
            Assert.Greater(slabs.Count, 100, "sidewalk slabs generated");
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                Assert.IsTrue(a.x1 > a.x0 && a.z1 > a.z0, "slab has area");
                Assert.IsTrue(a.x1 - a.x0 >= 0.5f && a.z1 - a.z0 >= 0.5f, "slab not degenerate");
                Assert.IsTrue(Math.Abs(a.x1 - a.x0 - SidewalkWidth) < Eps || Math.Abs(a.z1 - a.z0 - SidewalkWidth) < Eps,
                    "every sidewalk strip is exactly SidewalkWidth (1.5 m) wide: " + a.street + " [" + a.x0 + "," + a.x1 + "]x[" + a.z0 + "," + a.z1 + "]");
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

            // ---- Main St centre segment (x 0..120, asphalt z 26.5..33.5): sidewalks z 25..26.5 (south) /
            // 33.5..35 (north) run x 0..39.5 and 48.5..111.5, cut by the Center Street zone [39.5,48.5] and the
            // East Avenue zone [111.5,120.5].
            Assert.IsTrue(HasSlab(slabs, "Main St", 0f, 39.5f, 25f, 26.5f), "Main St south sidewalk 0..39.5");
            Assert.IsTrue(HasSlab(slabs, "Main St", 48.5f, 111.5f, 25f, 26.5f), "Main St south sidewalk 48.5..111.5");
            Assert.IsTrue(HasSlab(slabs, "Main St", 0f, 39.5f, 33.5f, 35f), "Main St north sidewalk 0..39.5");
            Assert.IsTrue(HasSlab(slabs, "Main St", 48.5f, 111.5f, 33.5f, 35f), "Main St north sidewalk 48.5..111.5");
            int mainSlabs = 0;
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                if (a.street != "Main St") continue;
                mainSlabs++;
                Assert.IsTrue(a.x0 >= -Eps && a.x1 <= 111.5f + Eps, "Main St sidewalk inside x 0..111.5");
                Assert.IsFalse(a.x0 < 39.5f - Eps && a.x1 > 39.5f + Eps, "Main St cut at Center Street zone [39.5,48.5]");
                Assert.IsFalse(a.x0 < 48.5f - Eps && a.x1 > 48.5f + Eps, "Main St cut at Center Street zone [39.5,48.5] (east edge)");
                Assert.IsFalse(a.x0 < 111.5f - Eps && a.x1 > 111.5f + Eps, "Main St cut at East Avenue zone [111.5,120.5]");
                Assert.IsTrue(a.z0 >= 25f - Eps && a.z1 <= 35f + Eps, "Main St sidewalk in bands z 25..26.5 / 33.5..35");
            }
            Assert.AreEqual(4, mainSlabs, "Main St has exactly 4 sidewalk strips (2 spans x south + north)");

            // ---- Main St West: cut at Downtown Avenue zone [-105.25,-94.75] (asphalt -103.75..-96.25 + 1.5 m
            // bands) and Founders Avenue zone [-32.5,-23.5] (asphalt -31..-25 + 1.5 m bands) -> spans
            // [-94.75,-32.5] and [-23.5,0] (no cut at x=0: Main St continues east). Bands z 25..26.5 / 33.5..35.
            Assert.IsTrue(HasSlab(slabs, "Main St West", -94.75f, -32.5f, 25f, 26.5f), "Main St West south [-94.75,-32.5]");
            Assert.IsTrue(HasSlab(slabs, "Main St West", -23.5f, 0f, 25f, 26.5f), "Main St West south [-23.5,0]");
            Assert.IsTrue(HasSlab(slabs, "Main St West", -94.75f, -32.5f, 33.5f, 35f), "Main St West north [-94.75,-32.5]");
            Assert.IsTrue(HasSlab(slabs, "Main St West", -23.5f, 0f, 33.5f, 35f), "Main St West north [-23.5,0]");
            int westSlabs = 0;
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                if (a.street != "Main St West") continue;
                westSlabs++;
                Assert.IsTrue(a.x0 >= -94.75f - Eps && a.x1 <= 0f + Eps, "Main St West sidewalk inside [-94.75,0]");
                Assert.IsFalse(a.x0 < -32.5f - Eps && a.x1 > -32.5f + Eps, "Main St West cut at Founders Avenue zone [-32.5,-23.5]");
                Assert.IsFalse(a.x0 < -23.5f - Eps && a.x1 > -23.5f + Eps, "Main St West cut at Founders Avenue zone [-32.5,-23.5] (east edge)");
            }
            Assert.AreEqual(4, westSlabs, "Main St West has 4 sidewalk strips (2 spans x 2 sides)");

            // ---- Main St East: starts at x=120.5 (East Avenue zone [111.5,120.5]), cut at Motel Row Avenue zone
            // [165.25,174.75] (asphalt 166.75..173.25 + 1.5 m bands) and Foundry Avenue zone [245.25,254.75]
            // (asphalt 246.75..253.25 + 1.5 m bands) -> spans [120.5,165.25] and [174.75,245.25].
            Assert.IsTrue(HasSlab(slabs, "Main St East", 120.5f, 165.25f, 25f, 26.5f), "Main St East south [120.5,165.25]");
            Assert.IsTrue(HasSlab(slabs, "Main St East", 174.75f, 245.25f, 25f, 26.5f), "Main St East south [174.75,245.25]");
            Assert.IsTrue(HasSlab(slabs, "Main St East", 120.5f, 165.25f, 33.5f, 35f), "Main St East north [120.5,165.25]");
            Assert.IsTrue(HasSlab(slabs, "Main St East", 174.75f, 245.25f, 33.5f, 35f), "Main St East north [174.75,245.25]");
            int eastSlabs = 0;
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                if (a.street != "Main St East") continue;
                eastSlabs++;
                Assert.IsTrue(a.x0 >= 120.5f - Eps, "Main St East sidewalk starts after East Avenue zone [111.5,120.5]");
                Assert.IsTrue(a.x1 <= 245.25f + Eps, "Main St East sidewalk ends before Foundry Avenue zone [245.25,254.75]");
                Assert.IsFalse(a.x0 < 165.25f - Eps && a.x1 > 165.25f + Eps, "Main St East cut at Motel Row Avenue zone [165.25,174.75]");
                Assert.IsFalse(a.x0 < 174.75f - Eps && a.x1 > 174.75f + Eps, "Main St East cut at Motel Row Avenue zone [165.25,174.75] (east edge)");
            }
            Assert.AreEqual(4, eastSlabs, "Main St East has 4 sidewalk strips (2 spans x 2 sides)");

            // ---- South Street (z -20, v5 asphalt z -23..-17, bands z [-24.5,-23] and [-17,-15.5]) and North
            // Street (z 80, v5 asphalt z 77..83, bands z [75.5,77] and [83,84.5]): both span x -100..250 and are
            // cut at every crossing NS avenue zone -> spans [-94.75,-32.5], [-23.5,39.5], [48.5,111.5],
            // [120.5,165.25], [174.75,245.25].
            float[] ewCoreSpans = { -94.75f, -32.5f, -23.5f, 39.5f, 48.5f, 111.5f, 120.5f, 165.25f, 174.75f, 245.25f };
            for (int k = 0; k < ewCoreSpans.Length; k += 2)
            {
                float x0 = ewCoreSpans[k], x1 = ewCoreSpans[k + 1];
                Assert.IsTrue(HasSlab(slabs, "South Street", x0, x1, -24.5f, -23f), "South Street south band [" + x0 + "," + x1 + "]");
                Assert.IsTrue(HasSlab(slabs, "South Street", x0, x1, -17f, -15.5f), "South Street north band [" + x0 + "," + x1 + "]");
                Assert.IsTrue(HasSlab(slabs, "North Street", x0, x1, 75.5f, 77f), "North Street south band [" + x0 + "," + x1 + "]");
                Assert.IsTrue(HasSlab(slabs, "North Street", x0, x1, 83f, 84.5f), "North Street north band [" + x0 + "," + x1 + "]");
            }
            int southSlabs = 0, northSlabs = 0;
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                if (a.street == "South Street")
                {
                    southSlabs++;
                    Assert.IsTrue(a.x0 >= -94.75f - Eps && a.x1 <= 245.25f + Eps, "South Street slab inside its cut envelope");
                    Assert.IsFalse(a.x0 < -32.5f - Eps && a.x1 > -32.5f + Eps, "South Street cut at Founders Avenue zone [-32.5,-23.5]");
                    Assert.IsFalse(a.x0 < 39.5f - Eps && a.x1 > 39.5f + Eps, "South Street cut at Center Street zone [39.5,48.5]");
                    Assert.IsFalse(a.x0 < 111.5f - Eps && a.x1 > 111.5f + Eps, "South Street cut at East Avenue zone [111.5,120.5]");
                }
                if (a.street == "North Street")
                {
                    northSlabs++;
                    Assert.IsTrue(a.x0 >= -94.75f - Eps && a.x1 <= 245.25f + Eps, "North Street slab inside its cut envelope");
                    Assert.IsFalse(a.x0 < -32.5f - Eps && a.x1 > -32.5f + Eps, "North Street cut at Founders Avenue zone [-32.5,-23.5]");
                    Assert.IsFalse(a.x0 < 39.5f - Eps && a.x1 > 39.5f + Eps, "North Street cut at Center Street zone [39.5,48.5]");
                    Assert.IsFalse(a.x0 < 111.5f - Eps && a.x1 > 111.5f + Eps, "North Street cut at East Avenue zone [111.5,120.5]");
                }
            }
            Assert.AreEqual(10, southSlabs, "South Street has 10 sidewalk strips (5 spans x 2 sides)");
            Assert.AreEqual(10, northSlabs, "North Street has 10 sidewalk strips (5 spans x 2 sides)");

            // ---- Founders Avenue (x -28, v5 asphalt -31..-25, bands x [-32.5,-31] / [-25,-23.5]), Center Street
            // (x 44, asphalt 41..47, bands [39.5,41] / [47,48.5]) and East Avenue (x 116, asphalt 113..119, bands
            // [111.5,113] / [119,120.5]) all span z -60..110 and are cut at Bayfront Blvd zone [-65.25,-54.75]
            // (asphalt -63.75..-56.25 + 1.5 m bands), South Street zone [-24.5,-15.5], Main St zone [25,35],
            // North Street zone [75.5,84.5] and Commerce Row zone [104.75,115.25] (asphalt 106.25..113.75 + 1.5 m
            // bands) -> z spans [-54.75,-24.5], [-15.5,25], [35,75.5], [84.5,104.75].
            float[] nsSpans = { -54.75f, -24.5f, -15.5f, 25f, 35f, 75.5f, 84.5f, 104.75f };
            string[] nsNames = { "Founders Avenue", "Center Street", "East Avenue" };
            float[] nsBandLo = { -32.5f, -25f, 39.5f, 47f, 111.5f, 119f };
            for (int n = 0; n < nsNames.Length; n++)
            {
                for (int b = 0; b < 2; b++)
                {
                    float b0 = nsBandLo[n * 2 + b], b1 = b0 + SidewalkWidth;
                    for (int k = 0; k < nsSpans.Length; k += 2)
                        Assert.IsTrue(HasSlab(slabs, nsNames[n], b0, b1, nsSpans[k], nsSpans[k + 1]), nsNames[n] + " band x [" + b0 + "," + b1 + "] z [" + nsSpans[k] + "," + nsSpans[k + 1] + "]");
                }
            }
            int[] nsSlabCounts = new int[3];
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                int which = Array.IndexOf(nsNames, a.street);
                if (which < 0) continue;
                nsSlabCounts[which]++;
                Assert.IsTrue(a.z0 >= -54.75f - Eps && a.z1 <= 104.75f + Eps, a.street + " slab inside z [-54.75,104.75]");
                Assert.IsFalse(a.z0 < -24.5f - Eps && a.z1 > -24.5f + Eps, a.street + " cut at the South Street zone z [-24.5,-15.5] (south edge)");
                Assert.IsFalse(a.z0 < -15.5f - Eps && a.z1 > -15.5f + Eps, a.street + " cut at the South Street zone z [-24.5,-15.5] (north edge)");
                Assert.IsFalse(a.z0 < 25f - Eps && a.z1 > 25f + Eps, a.street + " cut at the Main St zone z [25,35]");
                Assert.IsFalse(a.z0 < 35f - Eps && a.z1 > 35f + Eps, a.street + " cut at the Main St zone z [25,35] (north edge)");
                Assert.IsFalse(a.z0 < 75.5f - Eps && a.z1 > 75.5f + Eps, a.street + " cut at the North Street zone z [75.5,84.5]");
                Assert.IsFalse(a.z0 < 84.5f - Eps && a.z1 > 84.5f + Eps, a.street + " cut at the North Street zone z [75.5,84.5] (south edge)");
            }
            for (int n = 0; n < 3; n++) Assert.AreEqual(8, nsSlabCounts[n], nsNames[n] + " has 8 sidewalk strips (4 spans x 2 sides)");

            // the 9 removed v2 core streets leave no sidewalk slabs behind
            string[] removedStreets = { "Old Town South", "Old Town North", "Old Town West", "East Street", "Founders Spur Ave",
                "Lane A West", "Lane A East", "Lane B West", "Lane B East" };
            for (int i = 0; i < slabs.Count; i++)
                Assert.IsFalse(Array.IndexOf(removedStreets, slabs[i].street) >= 0, "no slabs for removed street " + slabs[i].street);

            // ---- Rework sites (v5 rects): the curb bands in front of the authored buildings are expected and
            // desired (the strips clip the street-front edge of a site by at most SidewalkWidth = 1.5 m), and
            // nothing wider than a sidewalk band enters a reserved footprint. With the 1.5 m sidewalks and the
            // 6-7.5 m roads exactly 7 (strip, site) pairs clip a v5 site; the Center Street west band x 39.5..41
            // clears row_a's east edge x 38 by 1.5 m and the Founders Avenue east band x -25..-23.5 / Center
            // Street west band clear the motel rect (x -21..31).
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
            Assert.AreEqual(7, curbs, "exactly the 7 street-front curb strips clip the v5 rework sites");
            // Main St south sidewalk (z 25..26.5) in front of row_a (east of x=0), carwash and kiosks; Main St West south in front of row_a
            Assert.IsTrue(OverlapDepth(0f, 39.5f, 25f, 26.5f, Site(L, "row_a").rect.minX, Site(L, "row_a").rect.maxX, Site(L, "row_a").rect.minZ, Site(L, "row_a").rect.maxZ) > 0f, "Main St south curb at row_a");
            Assert.IsTrue(OverlapDepth(-23.5f, 0f, 25f, 26.5f, Site(L, "row_a").rect.minX, Site(L, "row_a").rect.maxX, Site(L, "row_a").rect.minZ, Site(L, "row_a").rect.maxZ) > 0f, "Main St West south curb at row_a (west of x=0)");
            Assert.IsTrue(OverlapDepth(48.5f, 111.5f, 25f, 26.5f, Site(L, "carwash").rect.minX, Site(L, "carwash").rect.maxX, Site(L, "carwash").rect.minZ, Site(L, "carwash").rect.maxZ) > 0f, "Main St south curb at carwash");
            Assert.IsTrue(OverlapDepth(48.5f, 111.5f, 25f, 26.5f, Site(L, "kiosks").rect.minX, Site(L, "kiosks").rect.maxX, Site(L, "kiosks").rect.minZ, Site(L, "kiosks").rect.maxZ) > 0f, "Main St south curb at kiosks");
            // only the front 0.5-1.0 m of each site is clipped (kiosks front 24.4 -> 0.5 m; others 1.0 m)
            Assert.AreEqual(1.0f, OverlapDepth(0f, 39.5f, 25f, 26.5f, Site(L, "row_a").rect.minX, Site(L, "row_a").rect.maxX, Site(L, "row_a").rect.minZ, Site(L, "row_a").rect.maxZ), 1e-3f, "row_a curb clip 1.0 m");
            Assert.AreEqual(0.5f, OverlapDepth(48.5f, 111.5f, 25f, 26.5f, Site(L, "kiosks").rect.minX, Site(L, "kiosks").rect.maxX, Site(L, "kiosks").rect.minZ, Site(L, "kiosks").rect.maxZ), 1e-3f, "kiosks curb clip 0.5 m");
            // Main St north sidewalk (z 33.5..35) in front of motel (Main St + Main St West stretches)
            Assert.IsTrue(OverlapDepth(0f, 39.5f, 33.5f, 35f, Site(L, "motel").rect.minX, Site(L, "motel").rect.maxX, Site(L, "motel").rect.minZ, Site(L, "motel").rect.maxZ) > 0f, "Main St north curb at motel");
            Assert.IsTrue(OverlapDepth(-23.5f, 0f, 33.5f, 35f, Site(L, "motel").rect.minX, Site(L, "motel").rect.maxX, Site(L, "motel").rect.minZ, Site(L, "motel").rect.maxZ) > 0f, "Main St West north curb at motel (west of x=0)");
            // North Street north sidewalk (z 83..84.5) clips the shroom site
            Assert.IsTrue(OverlapDepth(-23.5f, 39.5f, 83f, 84.5f, Site(L, "shroom").rect.minX, Site(L, "shroom").rect.maxX, Site(L, "shroom").rect.minZ, Site(L, "shroom").rect.maxZ) > 0f, "North Street north curb at shroom");
            // the Center Street west band (x 39.5..41) clears row_a's east edge (rect maxX 38, 1.5 m gap) and the
            // Founders Avenue east band (x -25..-23.5) / Center Street west band (39.5..41) clear the motel rect
            Assert.IsFalse(OverlapDepth(39.5f, 41f, -15.5f, 25f, Site(L, "row_a").rect.minX, Site(L, "row_a").rect.maxX, Site(L, "row_a").rect.minZ, Site(L, "row_a").rect.maxZ) > 0f, "Center Street west curb clears row_a east edge");
            Assert.IsFalse(OverlapDepth(-25f, -23.5f, 35f, 75.5f, Site(L, "motel").rect.minX, Site(L, "motel").rect.maxX, Site(L, "motel").rect.minZ, Site(L, "motel").rect.maxZ) > 0f, "Founders Avenue east curb clears motel west edge");
            Assert.IsFalse(OverlapDepth(119f, 120.5f, 35f, 75.5f, Site(L, "kiosks").rect.minX, Site(L, "kiosks").rect.maxX, Site(L, "kiosks").rect.minZ, Site(L, "kiosks").rect.maxZ) > 0f, "East Avenue east curb clears kiosks");
        }

        // v5 tiling fix (2026-12-31): east-west road slabs are cut at every crossing north-south asphalt rect
        // (the NS slab owns the intersection square) and the four sidewalk-band corner squares of each
        // intersection get one sidewalk pad, so no two slabs/pads at the same top height overlap (no z-fighting)
        // and no corner square is left as a bare-ground hole.
        [Test]
        public void RoadSlabs_AndCornerPads_TileWithoutOverlap()
        {
            GrandTownLayout L = Make();
            List<StreetSpec> streets = L.streets;
            List<Strip> roads = new List<Strip>();
            for (int i = 0; i < streets.Count; i++)
            {
                StreetSpec s = streets[i];
                if (!s.eastWest)
                {
                    roads.Add(new Strip { x0 = s.rect.minX, x1 = s.rect.maxX, z0 = s.rect.minZ, z1 = s.rect.maxZ, street = s.name });
                    continue;
                }
                List<float[]> spans = new List<float[]> { new float[] { s.rect.minX, s.rect.maxX } };
                for (int j = 0; j < streets.Count; j++)
                {
                    StreetSpec o = streets[j];
                    if (ReferenceEquals(o, s) || o.eastWest) continue;
                    if (o.rect.minZ >= s.rect.maxZ || o.rect.maxZ <= s.rect.minZ) continue;
                    List<float[]> res = new List<float[]>();
                    for (int k = 0; k < spans.Count; k++)
                    {
                        float a = spans[k][0], b = spans[k][1];
                        if (o.rect.maxX <= a || o.rect.minX >= b) { res.Add(new float[] { a, b }); continue; }
                        if (o.rect.minX > a + 0.01f) res.Add(new float[] { a, o.rect.minX });
                        if (o.rect.maxX < b - 0.01f) res.Add(new float[] { o.rect.maxX, b });
                    }
                    spans = res;
                    if (spans.Count == 0) break;
                }
                for (int k = 0; k < spans.Count; k++)
                {
                    if (spans[k][1] - spans[k][0] < 0.05f) continue;
                    roads.Add(new Strip { x0 = spans[k][0], x1 = spans[k][1], z0 = s.rect.minZ, z1 = s.rect.maxZ, street = s.name });
                }
            }
            for (int i = 0; i < roads.Count; i++)
                for (int j = i + 1; j < roads.Count; j++)
                    Assert.IsFalse(Overlap(roads[i].x0, roads[i].x1, roads[i].z0, roads[i].z1, roads[j].x0, roads[j].x1, roads[j].z0, roads[j].z1, 1e-3f),
                        "road slabs never overlap: " + roads[i].street + " x " + roads[j].street);

            List<Strip> slabs = BuildSlabs(L);
            int pads = 0, corners = 0;
            for (int i = 0; i < streets.Count; i++)
            {
                StreetSpec s = streets[i];
                if (!s.eastWest) continue;
                for (int j = 0; j < streets.Count; j++)
                {
                    StreetSpec o = streets[j];
                    if (o.eastWest) continue;
                    if (o.rect.minZ >= s.rect.maxZ || o.rect.maxZ <= s.rect.minZ) continue;
                    if (o.rect.minX >= s.rect.maxX || o.rect.maxX <= s.rect.minX) continue;
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        float x0 = sx < 0 ? o.rect.minX - SidewalkWidth : o.rect.maxX;
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            float z0 = sz < 0 ? s.rect.minZ - SidewalkWidth : s.rect.maxZ;
                            corners++;
                            bool hitsRoad = false;
                            for (int k = 0; k < streets.Count; k++)
                            {
                                TownRect sr = streets[k].rect;
                                if (x0 < sr.maxX - 0.001f && x0 + SidewalkWidth > sr.minX + 0.001f && z0 < sr.maxZ - 0.001f && z0 + SidewalkWidth > sr.minZ + 0.001f) { hitsRoad = true; break; }
                            }
                            if (hitsRoad) continue;
                            bool coveredByStrip = false;
                            for (int k = 0; k < slabs.Count; k++)
                            {
                                Strip w = slabs[k];
                                Assert.IsFalse(Overlap(x0, x0 + SidewalkWidth, z0, z0 + SidewalkWidth, w.x0, w.x1, w.z0, w.z1, 1e-3f), "corner pad must not overlap a sidewalk strip");
                                if (Overlap(x0, x0 + SidewalkWidth, z0, z0 + SidewalkWidth, w.x0, w.x1, w.z0, w.z1, 0f)) coveredByStrip = true;
                            }
                            for (int k = 0; k < roads.Count; k++)
                            {
                                Strip r = roads[k];
                                Assert.IsFalse(Overlap(x0, x0 + SidewalkWidth, z0, z0 + SidewalkWidth, r.x0, r.x1, r.z0, r.z1, 1e-3f), "corner pad must not overlap a road slab: " + r.street);
                            }
                            if (!coveredByStrip) pads++;
                        }
                    }
                }
            }
            Assert.IsTrue(corners >= 200, "intersections found: " + corners + " corner squares");
            Assert.AreEqual(corners - 4, pads, "one pad per uncovered corner square (4 corners skipped where a wider same-axis street reaches the band)");
            string src = ReadSource(BuilderPath);
            Assert.IsTrue(Has(src, "BuildRoadSlabs(s, streets);"), "EW roads cut at crossing NS asphalt rects");
            Assert.IsTrue(Has(src, "private void BuildRoadSlabs(StreetSpec s, List<StreetSpec> streets)"), "road slab cut helper");
            Assert.IsTrue(Has(src, "BuildCornerPaving(streets);"), "corner paving built after the sidewalk strips");
            Assert.IsTrue(Has(src, "private void BuildCornerPaving(List<StreetSpec> streets)"), "corner paving helper");
            Assert.IsTrue(Has(src, "\"WalkCorner_\" + n"), "corner pads named WalkCorner_<n>");
        }

        [Test]
        public void ReworkSites_V5_Rects_And_MainStreetFrontage()
        {
            // v5 compact town (docs/team/ashford-compact-v5-lod-nav.md sec. A): the five reserved rework rects
            // moved with the Main St v5 clusters (row_a/carwash/kiosks +3.0 z south of Main St, motel -3.0 z
            // north of Main St, shroom +34.3). Each rect keeps >= 0.5 m clear of every street rect, and the
            // reserved rects run 1 m past the cluster fronts so the 1.5 m sidewalk curb clips them.
            GrandTownLayout L = Make();
            TownReworkSite rowA = Site(L, "row_a");
            TownReworkSite carwash = Site(L, "carwash");
            TownReworkSite kiosks = Site(L, "kiosks");
            TownReworkSite motel = Site(L, "motel");
            TownReworkSite shroom = Site(L, "shroom");
            AssertRect(rowA.rect, -20f, 4f, 38f, 26f, "row_a (v5)");
            AssertRect(carwash.rect, 53f, 9.5f, 84f, 26f, "carwash (v5)");
            AssertRect(kiosks.rect, 83f, 16.5f, 109f, 25.5f, "kiosks (v5)");
            AssertRect(motel.rect, -21f, 34f, 31f, 56.5f, "motel (v5)");
            AssertRect(shroom.rect, 27f, 83.5f, 34.5f, 91f, "shroom (v5)");

            for (int w = 0; w < L.reworkSites.Count; w++)
            {
                TownRect r = L.reworkSites[w].rect;
                for (int i = 0; i < L.streets.Count; i++)
                {
                    StreetSpec st = L.streets[i];
                    Assert.IsFalse(r.Overlaps(st.rect, 0.5f - Eps), "rework site " + L.reworkSites[w].id + " clears street " + st.name + " by >= 0.5 m");
                }
            }

            // Frontage lines = cluster fronts, 1 m inside the reserved rect on the street side:
            // row_a front z 25.0 = Main St south sidewalk back 26.5 - 1.5;
            // motel court front z 35.0 = Main St north sidewalk back 33.5 + 1.5;
            // shroom front z 84.5 = North St north sidewalk back 83 + 1.5;
            // carwash front z 25.0; kiosks front z 24.4 (0.6 m behind the sidewalk back edge).
            StreetSpec main = L.StreetByName("Main St");
            StreetSpec mainW = L.StreetByName("Main St West");
            StreetSpec north = L.StreetByName("North Street");
            AssertRect(main.rect, 0f, 26.5f, 120f, 33.5f, "Main St rect");
            AssertRect(mainW.rect, -100f, 26.5f, 0f, 33.5f, "Main St West rect");
            AssertRect(north.rect, -100f, 77f, 250f, 83f, "North Street rect");
            float mainSouthSidewalkBack = main.rect.minZ - SidewalkWidth;   // 26.5 - 1.5 = 25.0
            float mainNorthSidewalkBack = main.rect.maxZ + SidewalkWidth;   // 33.5 + 1.5 = 35.0
            float northNorthSidewalkBack = north.rect.maxZ + SidewalkWidth; // 83 + 1.5 = 84.5
            Assert.AreEqual(25.0f, mainSouthSidewalkBack, Eps, "Main St south sidewalk back z 25.0");
            Assert.AreEqual(mainSouthSidewalkBack, mainW.rect.minZ - SidewalkWidth, Eps, "Main St West south sidewalk back matches Main St");
            Assert.AreEqual(mainNorthSidewalkBack, mainW.rect.maxZ + SidewalkWidth, Eps, "Main St West north sidewalk back matches Main St");
            Assert.AreEqual(35.0f, mainNorthSidewalkBack, Eps, "Main St north sidewalk back z 35.0");
            Assert.AreEqual(84.5f, northNorthSidewalkBack, Eps, "North Street north sidewalk back z 84.5");

            Assert.AreEqual(mainSouthSidewalkBack, rowA.rect.maxZ - 1f, Eps, "row_a front z 25.0 = Main St south sidewalk back 26.5 - 1.5");
            Assert.AreEqual(mainSouthSidewalkBack, carwash.rect.maxZ - 1f, Eps, "carwash front z 25.0 = Main St south sidewalk back");
            Assert.AreEqual(24.4f, kiosks.rect.maxZ - 1.1f, Eps, "kiosks front z 24.4");
            Assert.AreEqual(mainSouthSidewalkBack - 0.6f, kiosks.rect.maxZ - 1.1f, Eps, "kiosk front sits 0.6 m behind the Main St south sidewalk back edge");
            Assert.AreEqual(mainNorthSidewalkBack, motel.rect.minZ + 1f, Eps, "motel court front z 35.0 = Main St north sidewalk back 33.5 + 1.5");
            Assert.AreEqual(northNorthSidewalkBack, shroom.rect.minZ + 1f, Eps, "shroom front z 84.5 = North St north sidewalk back 83 + 1.5");

            // v5 cluster frames stay inside their reserved rects and clear the adjacent sidewalk backs:
            // row_a cluster x -19..37, z 5.0..25.0; carwash 55..83, z 11.0..25.0; kiosks 84.2..108, z 18.0..24.4;
            // motel court z 35.0..44.4 (x -19..21); shroom 28..33.2, z 84.5..89.7.
            Assert.IsTrue(rowA.rect.minX <= -19f && rowA.rect.maxX >= 37f && rowA.rect.minZ <= 5f && rowA.rect.maxZ >= 25f, "row_a rect contains the cluster");
            Assert.IsTrue(carwash.rect.minX <= 55f && carwash.rect.maxX >= 83f && carwash.rect.minZ <= 11f && carwash.rect.maxZ >= 25f, "carwash rect contains the cluster");
            Assert.IsTrue(kiosks.rect.minX <= 84.2f && kiosks.rect.maxX >= 108f && kiosks.rect.minZ <= 18f && kiosks.rect.maxZ >= 24.4f, "kiosks rect contains the cluster");
            Assert.IsTrue(motel.rect.minX <= -19f && motel.rect.maxX >= 21f && motel.rect.minZ <= 35f && motel.rect.maxZ >= 44.4f, "motel rect contains the court");
            Assert.IsTrue(shroom.rect.minX <= 28f && shroom.rect.maxX >= 33.2f && shroom.rect.minZ <= 84.5f && shroom.rect.maxZ >= 89.7f, "shroom rect contains the cluster");
            // the sidewalk back edges never reach into the cluster footprints (fronts sit on the sidewalk back or behind it)
            Assert.IsTrue(rowA.rect.maxZ - 1f >= mainSouthSidewalkBack - Eps, "row_a front at/behind the Main St south sidewalk back");
            Assert.IsTrue(motel.rect.minZ + 1f >= mainNorthSidewalkBack - Eps, "motel front at/behind the Main St north sidewalk back");
            Assert.IsTrue(shroom.rect.minZ + 1f >= northNorthSidewalkBack - Eps, "shroom front at/behind the North St north sidewalk back");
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
            // v3: the two moved plazas clear the new grid (founders = Downtown block C1 x R2, neon = east Motel Row)
            TownPlaceSpec foundersPlaza = null, neonPlaza = null;
            for (int i = 0; i < L.places.Count; i++)
            {
                if (L.places[i].id == "plaza_founders") foundersPlaza = L.places[i];
                if (L.places[i].id == "plaza_neon") neonPlaza = L.places[i];
            }
            Assert.IsNotNull(foundersPlaza, "plaza_founders exists");
            Assert.IsNotNull(neonPlaza, "plaza_neon exists");
            AssertRect(foundersPlaza.rect, -86f, -12f, -56f, 8f, "plaza_founders (v3)");
            AssertRect(neonPlaza.rect, 206f, 40f, 240f, 72f, "plaza_neon (v3)");
            Assert.AreEqual(1, foundersPlaza.districtIndex, "plaza_founders sits in Downtown");
            Assert.AreEqual(2, neonPlaza.districtIndex, "plaza_neon sits in Motel Row");
            // no non-water place sits on street asphalt
            for (int i = 0; i < L.places.Count; i++)
            {
                TownPlaceSpec p = L.places[i];
                if (p.kind == PlaceKind.Water) continue;
                for (int s = 0; s < L.streets.Count; s++)
                    Assert.IsFalse(p.rect.Overlaps(L.streets[s].rect, 0f), p.id + " overlaps street asphalt " + L.streets[s].name);
            }
        }

        [Test]
        public void EveryLandmark_IsInsideWorldBounds_AndReferencedByPlan()
        {
            GrandTownLayout L = Make();
            int gatedDistricts = 0, nonWaterPlaces = 0;
            for (int i = 0; i < L.districts.Count; i++) if (L.districts[i].unlockLevel > 1) gatedDistricts++;
            for (int i = 0; i < L.places.Count; i++) if (L.places[i].kind != PlaceKind.Water) nonWaterPlaces++;
            Assert.AreEqual(1 + gatedDistricts + L.schemeLots.Count + nonWaterPlaces, L.landmarks.Count,
                "landmarks = main_street + gates + scheme lots + non-water places");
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
            Assert.IsTrue(Has(b, "public const float SidewalkWidth = 1.5f;"), "SidewalkWidth = 1.5 (v5 compact sidewalks)");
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
            // InOtherStreetZone is generic over every street, so the new South Street / North Street /
            // Founders Avenue / Center Street / East Avenue crossings are handled without a special case.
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
            // high-poly meshes from the shared lead-owned TownMeshKit only: no Unity cube/cylinder/sphere primitives
            Assert.IsFalse(Has(k, "CreatePrimitive"), "no GameObject.CreatePrimitive in the kit");
            Assert.IsTrue(Has(k, "TownMeshKit.MeshObject("), "parts come from TownMeshKit.MeshObject");
            Assert.IsTrue(Has(k, "TownMeshKit.BeveledBox("), "beveled box meshes (walls, plinths, cornices, trim, sign boards, roof units)");
            Assert.IsTrue(Has(k, "TownMeshKit.CurvedAwning("), "curved canvas awning mesh");
            Assert.IsTrue(Has(k, "TownMeshKit.ArchPanel("), "arched panel mesh (townhouse doorway)");
            Assert.IsTrue(Has(k, "TownMeshKit.SmoothCylinder("), "smooth cylinder mesh (water tank, chimney-free columns, antenna)");
            Assert.IsTrue(Has(k, "TownMeshKit.TaperedCylinder("), "tapered cylinder mesh (tank cone, crown drum, chimney, vents)");
            Assert.IsTrue(Has(k, "TownMeshKit.SmoothSphere("), "smooth sphere mesh (tower crown dome)");
            // components: exactly TWO AddComponent sites - a BoxCollider inside SolidBody (called on the 5 solid
            // wall bodies only) and the v5 detail LODGroup inside ApplyDetailLod (spec sec. B). No other components.
            Assert.AreEqual(2, CountOf(k, "AddComponent<"), "two AddComponent sites in the kit: BoxCollider + LODGroup");
            Assert.AreEqual(1, CountOf(k, "AddComponent<BoxCollider>()"), "one component site is the BoxCollider");
            Assert.AreEqual(1, CountOf(k, "AddComponent<LODGroup>()"), "the other component site is the detail LODGroup");
            string lodBlock = Between(k, "// ------------------------------------------------------------------ detail LOD (v5)", "// ------------------------------------------------------------------ context");
            Assert.IsFalse(Has(lodBlock, "AddComponent<BoxCollider>") || Has(lodBlock, "BoxCollider"), "the detail LOD helper adds no collider");
            Assert.IsFalse(Has(lodBlock, "Light"), "the detail LOD helper adds no Light");
            Assert.AreEqual(5, CountOf(k, "SolidBody(g, \""), "5 solid wall bodies: RowShop, Townhouse, Apartment, Tower podium, Warehouse");
            Assert.IsTrue(Has(k, "SolidBody(g, \"Body\", new Vector3(0f, (top + y0) * 0.5f, 0f), new Vector3(w, top - y0, d), wall);"), "wall-body collider (RowShop / Townhouse / Apartment / Warehouse)");
            Assert.IsTrue(Has(k, "SolidBody(g, \"Podium\", new Vector3(0f, (podiumH + y0) * 0.5f, 0f), new Vector3(w, podiumH - y0, d), wall);"), "Tower podium collider");
            Assert.IsTrue(Has(k, "bc.size = Vector3.one;") && Has(k, "bc.center = Vector3.zero;"), "collider sized by the scaled body (same world bounds as before)");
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
            // clean per-archetype grammar: ONE awning, ONE sign board, uniform windows, a couple of roof units at most
            Assert.IsTrue(Has(k, "Curved(g, \"Awning\", new Vector3(0f, awnY, zf + 0.03f), aw, awnDepth, awnDrop, p.Accent);"), "RowShop has ONE curved awning in the district accent");
            Assert.AreEqual(1, CountOf(k, "Curved(g, \"Awning\","), "one shop awning call site (per RowShop)");
            Assert.IsTrue(Has(k, "Bevel(g, \"Fascia\", new Vector3(0f, fasciaY, zf + 0.07f), new Vector3(w - 0.06f, 0.86f, 0.16f), p.Dark);"), "RowShop clean fascia: beveled dark panel");
            Assert.IsTrue(Has(k, "Bevel(g, \"SignBar\", new Vector3(0f, fasciaY, zf + 0.17f), new Vector3(signW, 0.34f, 0.06f), p.Trim);"), "RowShop clean fascia: cream letterhead bar");
            Assert.IsTrue(Has(k, "Bevel(g, \"ShopDisplay\", new Vector3(dispCx, glassY, zf + 0.085f), new Vector3(dispW, glassH, 0.06f), p.LitShop);"), "RowShop ONE uniform warm-lit display strip");
            Assert.IsTrue(Has(k, "Arch(g, \"DoorArch\", new Vector3(doorX, 0.58f + 1.43f, zf + 0.035f), new Vector3(1.62f, 2.86f, 0.12f), p.Trim);"), "Townhouse arched doorway surround (ArchPanel)");
            Assert.IsTrue(Has(k, "Arch(g, \"Door\", new Vector3(doorX, 0.58f + 1.25f, zf + 0.085f), new Vector3(1.22f, 2.50f, 0.10f), p.Wood);"), "Townhouse arched door leaf (ArchPanel)");
            Assert.IsTrue(Has(k, "Bevel(g, \"BayGlass\","), "Townhouse optional simple beveled bay window");
            Assert.IsTrue(Has(k, "Bevel(g, \"StoopStep\","), "Townhouse stoop step");
            Assert.IsTrue(Has(k, "Cyl(g, \"WaterTank\", new Vector3(tx, top + 1.80f, tz), new Vector3(1.9f, 2.1f, 1.9f), p.Wood, 24);"), "Apartment roof water tank (smooth cylinder)");
            Assert.IsTrue(Has(k, "Taper(g, \"TankRoof\", new Vector3(tx, top + 3.18f, tz), new Vector3(2.06f, 0.66f, 2.06f), p.Dark, 0.10f, 20);"), "Apartment water tank cone (tapered cylinder)");
            Assert.IsTrue(Has(k, "Bevel(g, \"SetbackLedge_\""), "Tower setbacks");
            Assert.IsTrue(Has(k, "Bevel(g, \"SpandrelBand_\""), "Tower clean dark mullion grid (spandrel bands)");
            Assert.IsTrue(Has(k, "Ball(g, \"CrownDome\","), "Tower smooth dome crown");
            Assert.IsTrue(Has(k, "Cyl(g, \"Antenna\","), "Tower one thin antenna");
            Assert.IsTrue(Has(k, "Bevel(g, \"BaseBand\", new Vector3(0f, y0 + 0.40f, zf + 0.03f), new Vector3(w + 0.04f, 0.80f, 0.12f), baseBand);"), "Warehouse brick/stone base band");
            Assert.IsTrue(Has(k, "Bevel(g, \"RollDoor_\" + k"), "Warehouse roll-up doors (dark slats)");
            Assert.IsTrue(Has(k, "Bevel(g, \"RoofUnit_\" + a"), "RowShop 1-2 beveled roof units");
            // clutter removed: no neon, no lit checkerboard, no shutters / planters / downpipes / hazard stripes / roof hatches
            string[] banned = { "hasNeon", "Neon", "LitWarm", "LitCool", "PaneMat", "AwningTop", "Shutter", "Planter", "Downpipe", "HazardStripe", "Beacon", "RoofHatch", "WinSash", "Quoin", "Bulkhead", "ShopTransom", "ShopRail" };
            for (int i = 0; i < banned.Length; i++) Assert.IsFalse(Has(k, banned[i]), "clutter token removed from the kit: " + banned[i]);
        }

        [Test]
        public void BuilderSource_Gates_SkipLevelOne_AndWatchOpensAtPlayerLevel()
        {
            string b = ReadSource(BuilderPath);
            Assert.IsTrue(Has(b, "if (d.unlockLevel <= 1) continue;"), "gate loop skips the level-1 home district");
            Assert.IsTrue(Has(b, "bool locked = d.unlockLevel > lvNow;"), "barrier + watch only for locked gates");
            Assert.IsTrue(Has(b, "new Vector3(d.gateX, 0f, d.gateZ);"), "gate placed at district gateX/gateZ");
            Assert.IsTrue(Has(b, "Quaternion.Euler(0f, d.gateYaw, 0f);"), "gate rotated by district gateYaw");
            Assert.IsTrue(Has(b, "float corridor = span + 2f * SidewalkWidth;"), "barrier spans road + both sidewalk bands (v5: corridor = span + 2 * 1.5)");
            Assert.IsTrue(Has(b, "public const float SidewalkWidth = 1.5f;"), "v5 sidewalk bands are 1.5 m wide");
            Assert.IsTrue(Has(b, "new Vector3(corridor, GateBarrierHeight, 0.45f)"), "blocker box spans road + both sidewalk bands x GateBarrierHeight x 0.45");
            Assert.IsTrue(Has(b, "col.AddComponent<BoxCollider>();"), "blocker is a collider-only object (no Renderer: sight stays open)");
            Assert.IsFalse(Has(b, "_gateLocked"), "glowing red wall material is gone");
            Assert.IsFalse(Has(b, "Box(g, \"GateBarrier\""), "no single opaque full-height barrier box across the road");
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
            // cache key includes surface + tiling so wall tones share one texture but keep separate _BaseColor
            Assert.IsTrue(Has(k, "if (surface.HasValue) key += \"_T\" + (int)surface.Value + \"_\" + tq;"), "cache key carries surface + tiling");
            // round 3 simplified muted palette (docs/team/town-clean-highpoly-blueprint.md §2): hex constants
            Assert.IsTrue(Has(k, "Color cBrick = Hex(0xA9563F);"), "warm brick wall #A9563F");
            Assert.IsTrue(Has(k, "Color cBrickAlt = Hex(0x9A4E3B);"), "brick alt wall #9A4E3B");
            Assert.IsTrue(Has(k, "Color cCream = Hex(0xE4D8BE);"), "cream wall #E4D8BE");
            Assert.IsTrue(Has(k, "Color cStone = Hex(0xCFC4B0);"), "stone wall #CFC4B0");
            Assert.IsTrue(Has(k, "Color cSage = Hex(0x9DAE94);"), "sage wall #9DAE94");
            Assert.IsTrue(Has(k, "Color cSlateBlue = Hex(0x8FA3B0);"), "slate blue wall #8FA3B0");
            Assert.IsTrue(Has(k, "Color cSand = Hex(0xD8C49E);"), "sand wall #D8C49E");
            Assert.IsTrue(Has(k, "Color cTrim = Hex(0xEDE8DC);"), "off-white trim #EDE8DC");
            Assert.IsTrue(Has(k, "Color cRoof = Hex(0x5A5C60);"), "gravel-grey roof #5A5C60 (visual upgrade)");
            Assert.IsTrue(Has(k, "Color cRoofBrown = Hex(0x6E655A);"), "warm tar-tan roof #6E655A (visual upgrade)");
            Assert.IsTrue(Has(k, "Color cGlass = Hex(0x58758A);"), "reflective sky glass #58758A (visual upgrade)");
            Assert.IsTrue(Has(k, "Color cTowerGlass = Hex(0x5E7689);"), "tower curtain wall mid slate blue #5E7689 (readable in shade)");
            Assert.IsTrue(Has(k, "Color cAccent = Hex(0x2F6A63);"), "oldtown oxidized teal accent #2F6A63 (hybrid-geometry pass)");
            Assert.IsTrue(Has(k, "Color cNavy = Hex(0x2E4A6B);"), "downtown / financial navy accent #2E4A6B");
            Assert.IsTrue(Has(k, "Color cCoral = Hex(0xA6503F);"), "motel coral accent #A6503F");
            Assert.IsTrue(Has(k, "p.LitShop = Glow(Hex(0xF0C878), new Color(1.22f, 0.98f, 0.60f), owned);"), "ONE uniform soft warm shop display glow #F0C878");
            Assert.IsTrue(Has(k, "// ONE shop display glow: soft warm #F0C878, uniform on every shop / lobby pane, steady (no animation)."), "shop glow documented steady + uniform");
            // tower glass / dark glass stay smooth; roofs / plinth / timber / corrugated surfaces are wired
            Assert.IsTrue(Has(k, "p.Glass = Lit(cGlass, glassMetal, glassSmooth, owned);"), "dark glass stays smooth (no texture)");
            Assert.IsTrue(Has(k, "p.TowerGlass = Lit(cTowerGlass, 0.20f, 0.55f, owned);"), "tower curtain-wall glass: metallic 0.20, smoothness 0.55 (mid-tone glazing, not black)");
            Assert.IsTrue(Has(k, "p.Roof = Lit(cRoof, 0.05f, 0.10f, owned, TownSurface.Shingle"), "roofs = shingle (smoothness 0.10)");
            Assert.IsTrue(Has(k, "p.RoofBrown = Lit(cRoofBrown, 0.05f, 0.10f, owned, TownSurface.Shingle"), "tar-tan roofs = shingle (smoothness 0.10)");
            Assert.IsTrue(Has(k, "p.Plinth = Lit(cPl, 0.02f, 0.20f, owned, TownSurface.Concrete"), "plinth = concrete");
            Assert.IsTrue(Has(k, "p.Wood = Lit(cWood, 0.02f, 0.22f, owned, TownSurface.Wood"), "timber = wood");
            Assert.IsTrue(Has(k, "p.Corr = Lit(cMetalL, 0.45f, 0.36f, owned, TownSurface.Corrugated, 3.5f);"), "corrugated shed material");
            Assert.IsTrue(Has(k, "p.RoofMetal = Lit(Hex(0x8A8782), 0.40f, 0.34f, owned, TownSurface.Corrugated, 3f);"), "corrugated flat roof material");
            // clean facade grammar upgrades per archetype (round 3)
            string[] tokens =
            {
                "SolidBody(g, \"Body\"", "Bevel(g, \"Plinth\"", "Bevel(g, \"ShopFrame\"", "Bevel(g, \"ShopDisplay\"", "\"ShopMullion_\" + k", "Bevel(g, \"ShopSill\"",
                "Curved(g, \"Awning\"", "Bevel(g, \"AwningValance\"", "Bevel(g, \"Fascia\"", "Bevel(g, \"SignBar\"", "Bevel(g, \"DoorFrame\"", "Bevel(g, \"DoorGlass\"", "Bevel(g, \"DoorStep\"",
                "\"SillBand_\" + f", "\"WinFrame_\" + f + \"_\" + k", "\"Win_\" + f + \"_\" + k", "Bevel(g, \"RoofUnit_\"", "Bevel(g, \"Cornice\"", "Bevel(g, \"RoofCap\"", "Bevel(g, \"ParapetCap\"",
                "Arch(g, \"DoorArch\"", "Arch(g, \"Door\"", "Arch(g, \"DoorFanlight\"", "Bevel(g, \"StoopTop\"", "Bevel(g, \"StoopStep\"", "Bevel(g, \"BayBase\"", "Bevel(g, \"BayGlass\"",
                "\"GableFill\" + ", "Bevel(g, \"RoofFront\"", "Bevel(g, \"RoofBack\"", "Bevel(g, \"RoofRidge\"", "Taper(g, \"Chimney\"", "Bevel(g, \"ChimneyCap\"",
                "Bevel(g, \"LobbyGlass\"", "Bevel(g, \"EntryCanopy\"", "Bevel(g, \"CanopyEdge\"", "Bevel(g, \"Belt\"", "Bevel(g, \"TankStand\"",
                "Cyl(g, \"WaterTank\"", "Taper(g, \"TankRoof\"", "Bevel(g, \"MechBox\"", "Bevel(g, \"MechLouver\"",
                "Bevel(g, \"LobbyGlow\"", "Bevel(g, \"LobbyCanopy\"", "Cyl(g, \"CanopyPost\" + s", "Bevel(g, \"LobbySign\"", "\"PodiumBayAwning_\" + s", "\"Shaft_\" + t", "Bevel(g, \"SetbackLedge_\"",
                "Bevel(g, \"TierLedge_\"", "\"SpandrelBand_\" + t + \"_\" + b", "\"MullionFin_\" + t + \"_\" + k", "Bevel(g, \"CrownBase\"",
                "Taper(g, \"CrownDrum\"", "Ball(g, \"CrownDome\"", "Cyl(g, \"Antenna\"",
                "Material wall = p.Corr;", "Bevel(g, \"BaseBand\"", "\"RollDoorFrame_\" + k", "\"RollDoor_\" + k", "\"RollDoorRib_\" + k + \"_\" + r",
                "Bevel(g, \"Dock\"", "Bevel(g, \"DockStep\"", "Bevel(g, \"Eave\"", "Bevel(g, \"RoofDeck\"", "\"Vent_\" + v", "\"VentCap_\" + v"
            };
            for (int i = 0; i < tokens.Length; i++) Assert.IsTrue(Has(k, tokens[i]), "clean facade grammar token " + tokens[i]);
            // component contract: one BoxCollider site (SolidBody) + one LODGroup site (ApplyDetailLod), 5 wall bodies
            Assert.AreEqual(5, CountOf(k, "SolidBody(g, \""), "still 5 solid wall-box colliders");
            Assert.AreEqual(2, CountOf(k, "AddComponent<"), "only two AddComponent sites: SolidBody BoxCollider + ApplyDetailLod LODGroup");
            Assert.AreEqual(1, CountOf(k, "AddComponent<BoxCollider>()"), "one BoxCollider AddComponent site");
            Assert.AreEqual(1, CountOf(k, "AddComponent<LODGroup>()"), "one LODGroup AddComponent site");
            Assert.IsFalse(Has(k, "AddComponent<Light>"), "still no lights in the kit");
        }

        [Test]
        public void BuilderSource_UsesTownTextureLibrary_AndRendersPocketLots()
        {
            string b = ReadSource(BuilderPath);
            Assert.IsTrue(Has(b, "TownTextureLibrary.Apply(_ground, TownSurface.Grass, 12f);"), "ground = grass (not dirt)");
            Assert.IsTrue(Has(b, "_ground = Lit(lit, new Color(0.27f, 0.37f, 0.18f), 0.02f, 0.12f);"), "ground base colour = Heartland olive grass (visual upgrade)");
            Assert.IsFalse(Has(b, "TownSurface.Dirt"), "no dirt surface anywhere in the builder");
            Assert.IsTrue(Has(b, "_asphalt = Lit(lit, new Color(0.30f, 0.30f, 0.305f), 0.03f, 0.26f);"), "asphalt = warm charcoal #4D4D4E (visual upgrade)");
            Assert.IsTrue(Has(b, "_sidewalk = Lit(lit, new Color(0.64f, 0.61f, 0.55f), 0.03f, 0.14f);"), "sidewalk = warm limestone #A39C8C (visual upgrade)");
            Assert.IsTrue(Has(b, "BuildPlaces();\n            BuildPockets();\n            BuildBuildings();\n            BuildBlockFill();\n            BuildGates();"), "pockets, buildings, block fill, then gates");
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
            // v3 layout: the plan no longer runs the infill / pocket-lot passes (pocketLots may be empty); the
            // builder still renders every pocket the plan exposes. Assert every pocket in the live plan is valid.
            GrandTownLayout L = Make();
            int parking = 0, parks = 0;
            for (int i = 0; i < L.pocketLots.Count; i++)
            {
                TownRect r = L.pocketLots[i].rect;
                Assert.IsTrue(r.Width >= 4f && r.Depth >= 4f, "pocket " + i + " big enough for the builder's 4 m minimum (" + r.Width + " x " + r.Depth + ")");
                Assert.IsTrue(r.minX >= L.worldBounds.minX && r.maxX <= L.worldBounds.maxX
                    && r.minZ >= L.worldBounds.minZ && r.maxZ <= L.worldBounds.maxZ, "pocket " + i + " inside world bounds");
                if (L.pocketLots[i].kind == "parking") parking++;
                else if (L.pocketLots[i].kind == "park") parks++;
                else Assert.Fail("pocket " + i + " unknown kind '" + L.pocketLots[i].kind + "'");
                for (int s = 0; s < L.streets.Count; s++)
                    Assert.IsFalse(r.Overlaps(L.streets[s].rect, 0f), "pocket " + i + " overlaps street asphalt " + L.streets[s].name);
                for (int bi = 0; bi < L.buildings.Count; bi++)
                    Assert.IsFalse(r.Overlaps(L.buildings[bi].rect, 0f), "pocket " + i + " overlaps building " + bi);
            }
            Assert.AreEqual(L.pocketLots.Count, parking + parks, "every pocket kind is parking or park");
            Assert.LessOrEqual(L.pocketLots.Count, 6, "pocket lots stay within the v5 PocketReserveCap (6)");
        }

        [Test]
        public void SchemeBuildingsGrandA_FrontFacesStreet_ForRealLots()
        {
            // World-space check of the three Grand A buildings: frame origin at the lot centre, front wall
            // (local z = zf) toward the lot's street and the whole footprint inside the 22 x 18 m lot.
            // v3: lot_pack (Main St West) and lot_vapes (Main St) sit on north-side east-west lots with
            // yaw 180 -> local +Z = world -Z, so the front faces south toward Main St;
            // lot_chopshop (Foundry Avenue) keeps yaw 270 -> local +Z = world -X toward the NS avenue.
            GrandTownLayout L = Make();
            string[] ewKeys = { "lot_pack", "lot_vapes" };
            for (int k = 0; k < ewKeys.Length; k++)
            {
                SchemeLotSpec lot = L.LotById(ewKeys[k]);
                Assert.IsNotNull(lot, ewKeys[k]);
                float cx, cz, w, d, yaw, y; int lvl;
                AdapterFrame(lot, out cx, out cz, out w, out d, out yaw, out y, out lvl);
                Assert.AreEqual(180f, yaw, 1e-3f, ewKeys[k] + " faces -Z (toward its east-west Main Street)");
                float D = Math.Min(d - 1.5f, 16.5f);
                float zb = -d * 0.5f + 0.75f, zf = zb + D;
                float frontWorldZ = cz - zf;       // local +Z = world -Z for yaw 180
                float backWorldZ = cz - zb;
                StreetSpec street = L.StreetByName(lot.streetName);
                Assert.IsNotNull(street);
                Assert.IsTrue(street.eastWest, ewKeys[k] + " street runs east-west");
                Assert.IsTrue(frontWorldZ < backWorldZ, ewKeys[k] + " front is on the -Z side");
                Assert.IsTrue(frontWorldZ > lot.rect.minZ, ewKeys[k] + " front wall inside the lot (setback apron remains)");
                Assert.IsTrue(street.centerCoord < frontWorldZ, ewKeys[k] + " street lies south of (in front of) the building");
                Assert.IsTrue(frontWorldZ > lot.rect.minZ && frontWorldZ < cz, ewKeys[k] + " front wall sits inside the lot, on the -Z side");
                Assert.IsTrue(Math.Abs(frontWorldZ - street.centerCoord) < Math.Abs(backWorldZ - street.centerCoord), ewKeys[k] + " front wall nearer the street");
                Assert.IsTrue(frontWorldZ - street.centerCoord < street.width * 0.5f + SidewalkWidth + 3f, ewKeys[k] + " front within half road + 1.5 m sidewalk + 3 m of the street centre");
                Assert.IsTrue(zf <= d * 0.5f && -zb <= d * 0.5f, ewKeys[k] + " footprint inside lot depth");
                Assert.IsTrue(D <= 16.5f + 1e-4f && D <= d - 1.5f + 1e-4f, ewKeys[k] + " D within 16.5 cap");
                // v5: 7 m Main St (rect z 26.5..33.5), north sidewalk band 33.5..35.0; the lot starts at z 35.5
                // (0.5 m forecourt gap behind the sidewalk) and its front wall at z 36.25 stays inside the lot.
                Assert.AreEqual(33.5f, street.rect.maxZ, 1e-3f, ewKeys[k] + " Main St north asphalt edge z 33.5");
                Assert.AreEqual(35.0f, street.rect.maxZ + SidewalkWidth, 1e-3f, ewKeys[k] + " north sidewalk band 33.5..35.0");
                Assert.AreEqual(35.5f, lot.rect.minZ, 1e-3f, ewKeys[k] + " lot starts at z 35.5 (0.5 m behind the 1.5 m sidewalk)");
                Assert.AreEqual(36.25f, frontWorldZ, 1e-3f, ewKeys[k] + " front wall z 36.25 inside the lot");
                Assert.IsTrue(lot.rect.minZ >= street.rect.maxZ + SidewalkWidth, ewKeys[k] + " lot starts behind the 1.5 m sidewalk");
                Assert.IsTrue(frontWorldZ > street.rect.maxZ + SidewalkWidth, ewKeys[k] + " front wall stays behind the 1.5 m sidewalk");
                Assert.IsTrue(frontWorldZ > lot.rect.minZ, ewKeys[k] + " front wall stays inside the lot");
            }

            SchemeLotSpec chop = L.LotById("lot_chopshop");
            Assert.IsNotNull(chop, "lot_chopshop");
            float ccx, ccz, cw, cd, cyaw, cy; int clvl;
            AdapterFrame(chop, out ccx, out ccz, out cw, out cd, out cyaw, out cy, out clvl);
            Assert.AreEqual(270f, cyaw, 1e-3f, "lot_chopshop faces -X (toward Foundry Avenue)");
            float cD = Math.Min(cd - 1.5f, 16.5f);
            float czb = -cd * 0.5f + 0.75f, czf = czb + cD;
            float cFrontX = ccx - czf, cBackX = ccx - czb;
            StreetSpec chopStreet = L.StreetByName(chop.streetName);
            Assert.IsNotNull(chopStreet);
            Assert.IsFalse(chopStreet.eastWest, "lot_chopshop street runs north-south");
            Assert.IsTrue(cFrontX < cBackX, "lot_chopshop front is on the -X side");
            Assert.IsTrue(cFrontX > chop.rect.minX, "lot_chopshop front wall inside the lot (setback apron remains)");
            Assert.IsTrue(cFrontX > chopStreet.centerCoord, "lot_chopshop street lies in front of the building");
            Assert.IsTrue(Math.Abs(cFrontX - chopStreet.centerCoord) < Math.Abs(cBackX - chopStreet.centerCoord), "lot_chopshop front wall nearer the street");
            Assert.IsTrue(cFrontX - chopStreet.centerCoord < chopStreet.width * 0.5f + SidewalkWidth + 3f, "lot_chopshop front within half road + 1.5 m sidewalk + 3 m of the street centre");
            Assert.IsTrue(czf <= cd * 0.5f && -czb <= cd * 0.5f, "lot_chopshop footprint inside lot depth");
            Assert.IsTrue(cD <= 16.5f + 1e-4f && cD <= cd - 1.5f + 1e-4f, "lot_chopshop D within 16.5 cap");
            // v5: 6.5 m Foundry Avenue (rect x 246.75..253.25), east sidewalk band 253.25..254.75; the lot starts
            // at x 255.25 (0.5 m behind the sidewalk) and the front wall at x 256.0 stays inside the lot.
            Assert.AreEqual(253.25f, chopStreet.rect.maxX, 1e-3f, "Foundry Avenue east asphalt edge x 253.25");
            Assert.AreEqual(254.75f, chopStreet.rect.maxX + SidewalkWidth, 1e-3f, "Foundry Avenue east sidewalk back x 254.75");
            Assert.AreEqual(255.25f, chop.rect.minX, 1e-3f, "lot_chopshop starts at x 255.25");
            Assert.AreEqual(256f, cFrontX, 1e-3f, "lot_chopshop front wall x 256.0 inside the lot");
            Assert.IsTrue(chop.rect.minX >= chopStreet.rect.maxX + SidewalkWidth, "lot_chopshop starts behind the 1.5 m sidewalk");
            Assert.IsTrue(cFrontX > chopStreet.rect.maxX + SidewalkWidth, "lot_chopshop front wall stays behind the 1.5 m sidewalk");
        }

        // ------------------------------------------------------------------ round 2: Schedule-I town quality (seat Q1)

        [Test]
        public void BuilderSource_BlockFill_DoubleYellow_And_BarricadeGate()
        {
            string b = ReadSource(BuilderPath);
            // ground = grass (see BuilderSource_UsesTownTextureLibrary_AndRendersPocketLots) and a double-yellow centre line
            Assert.AreEqual(1, CountOf(b, "Box(_root, \"Grand_ground\","), "still one full-world ground slab");
            Assert.IsFalse(Has(b, "TownSurface.Dirt"), "no dirt ground material");
            Assert.IsTrue(Has(b, "TownTextureLibrary.Apply(_ground, TownSurface.Grass, 12f);"), "ground uses the grass surface");
            Assert.IsTrue(Has(b, "const float dashLen = 2.6f, gap = 4.6f, thick = 0.09f, offset = 0.11f;"), "double-yellow dash geometry (2.6 m dash / 4.6 m gap, 0.09 wide at +/-0.11 m)");
            Assert.IsTrue(Has(b, "_lineYellow = Lit(lit, new Color(0.66f, 0.49f, 0.17f), 0.0f, 0.22f);"), "muted amber centre line material (visual upgrade)");
            Assert.IsTrue(Has(b, "c + side * offset"), "two yellow strips either side of the centre line");
            Assert.IsTrue(Has(b, "if (InCrossingZone(s, mid - dashLen * 0.5f, mid + dashLen * 0.5f, c, _layout.streets)) continue;"), "dashes skip crossing street zones");
            Assert.IsTrue(Has(b, "private static bool InCrossingZone(StreetSpec self, float along0, float along1, float perp, List<StreetSpec> streets)"), "crossing zone helper");
            Assert.IsTrue(Has(b, "Box(_propsRoot, \"Dash_\" + CleanName(s.name) + \"_\" + n + (side < 0 ? \"_L\" : \"_R\"), pos, size, _lineYellow, false);"), "yellow double dashes use the yellow material");
            Assert.IsFalse(Has(b, "Box(_propsRoot, \"Dash_\" + CleanName(s.name) + \"_\" + n, pos, size, _trim, false);"), "single white centre dashes are gone");
            // block fill pass: parking courts + pocket lawns only (no service yards)
            Assert.IsTrue(Has(b, "BuildBuildings();\n            BuildBlockFill();\n            BuildGates();"), "BuildBlockFill runs after the buildings and before the gates");
            Assert.IsTrue(Has(b, "private void BuildBlockFill()"), "block fill pass exists");
            Assert.IsTrue(Has(b, "_courtRoot = Group(\"Grand_BlockFill\");"), "courts live under Grand_BlockFill");
            Assert.IsTrue(Has(b, "for (int i = 0; i < _layout.buildings.Count; i++) blocked.Add(_layout.buildings[i].rect);"), "buildings subtracted");
            Assert.IsTrue(Has(b, "for (int i = 0; i < _layout.places.Count; i++) blocked.Add(_layout.places[i].rect);"), "places subtracted");
            Assert.IsTrue(Has(b, "for (int i = 0; i < _layout.reworkSites.Count; i++) blocked.Add(_layout.reworkSites[i].rect);"), "rework sites subtracted");
            Assert.IsTrue(Has(b, "for (int i = 0; i < _layout.schemeLots.Count; i++) blocked.Add(_layout.schemeLots[i].rect);"), "scheme lots subtracted");
            Assert.IsTrue(Has(b, "for (int i = 0; i < _layout.pocketLots.Count; i++) if (_layout.pocketLots[i] != null) blocked.Add(_layout.pocketLots[i].rect);"), "pocketLots rects are skipped (BuildPockets renders them)");
            Assert.IsTrue(Has(b, "blocked.Add(new TownRect(s.rect.minX - SidewalkWidth, s.rect.minZ - SidewalkWidth, s.rect.maxX + SidewalkWidth, s.rect.maxZ + SidewalkWidth));"), "street zones subtracted");
            Assert.IsTrue(Has(b, "if (di < 0 || _layout.districts[di].unlockLevel > 1) continue; // level-1 districts only"), "courts only in level-1 districts");
            Assert.IsTrue(Has(b, "const int courtCap = 20;"), "court cap lowered to 20 (round 3 clean look)");
            Assert.IsTrue(Has(b, "if (h >= 3 && ww >= 3 && ww <= 4 * h && h <= 4 * ww)"), "6 x 6 m minimum and at most 4:1 aspect");
            Assert.IsTrue(Has(b, "if (roll < 55) BuildCourtParking(r, idx);"), "~55 % parking courts");
            Assert.IsTrue(Has(b, "else BuildCourtLawn(r, idx);"), "~45 % pocket lawns");
            Assert.IsFalse(Has(b, "BuildCourtYard"), "service yard court kind removed entirely");
            Assert.IsFalse(Has(b, "CourtDumpster") || Has(b, "CourtPallet") || Has(b, "_dumpGreen") || Has(b, "_dumpBlue"), "no dumpsters, pallets or dumpster materials");
            string[] courtTokens =
            {
                "private void BuildCourtParking(TownRect r, int idx)", "Slab(_courtRoot, \"CourtParking_\" + id, r.CenterX, r.CenterZ, r.Width, r.Depth, RoadTopY, _asphalt, true);",
                "\"CourtStall_\" + id", "\"CourtPost_\" + id", "\"CourtRail_\" + id",
                "private void BuildCourtLawn(TownRect r, int idx)", "Slab(_courtRoot, \"CourtLawn_\" + id, r.CenterX, r.CenterZ, r.Width, r.Depth, top, LitGreen(), true);",
                "\"CourtPathEW_\" + id", "\"CourtPathNS_\" + id", "int trees = r.Width >= 12f && r.Depth >= 10f ? 4 : (r.Width >= 9f && r.Depth >= 8f ? 3 : 2);", "\"CourtBenchSeat_\" + id"
            };
            for (int i = 0; i < courtTokens.Length; i++) Assert.IsTrue(Has(b, courtTokens[i]), "block fill token " + courtTokens[i]);
            Assert.IsFalse(Has(b, "\"CourtDumpster_\" + id") || Has(b, "\"CourtPallet_\" + id") || Has(b, "\"CourtYardRail_\" + id"), "removed yard tokens stay removed");
            // the fill pass is generic from the layout: no street names / city ids hardcoded
            string fill = Between(b, "private void BuildBlockFill()", "// ------------------------------------------------------------------ district gates");
            Assert.IsFalse(Has(fill, "Main St") || Has(fill, "Founders") || Has(fill, "Center Street") || Has(fill, "East Avenue") || Has(fill, "ashford") || Has(fill, "Ashford"), "block fill is generic from the layout");
            Assert.IsFalse(Has(fill, "Random"), "deterministic hash, no Random");
            // gates: clean iron arch (no beacons) + simple muted red/cream road-closed barricade (no stripes)
            string gates = Between(b, "private void BuildGates()", "private static int PlayerLevel()");
            Assert.IsTrue(Has(gates, "Transform bg = Group(g, \"GateBarrier\").transform;"), "barrier root under the gate");
            Assert.IsTrue(Has(gates, "barrier = bg.gameObject;"), "GateWatch disables the GateBarrier root (barricade + collider together)");
            Assert.IsTrue(Has(gates, "GameObject col = new GameObject(\"BarrierCollider\");"), "collider-only blocker object");
            Assert.IsTrue(Has(gates, "BoxCollider bc = col.AddComponent<BoxCollider>();"), "see-through blocker collider");
            Assert.IsTrue(Has(gates, "new Vector3(corridor, GateBarrierHeight, 0.45f)"), "blocker spans the full corridor");
            Assert.IsTrue(Has(gates, "for (int k = 0; k < 3; k++)"), "exactly 3 beveled barricade posts");
            Assert.IsTrue(Has(gates, "\"BarrierPost_\" + k, new Vector3(bx, 0.62f, 0f), new Vector3(0.16f, 1.24f, 0.16f), _iron, false);"), "barricade post geometry");
            Assert.IsTrue(Has(gates, "Box(bg, \"BarrierBoardTop\", new Vector3(0f, 0.94f, 0.12f), new Vector3(boardW, 0.26f, 0.07f), _barrierRed, false);"), "plain muted red top board");
            Assert.IsTrue(Has(gates, "Box(bg, \"BarrierBoardLow\", new Vector3(0f, 0.50f, 0.12f), new Vector3(boardW, 0.26f, 0.07f), _barrierCream, false);"), "plain cream lower board");
            Assert.IsFalse(Has(gates, "\"BarrierBoard_\" + row") || Has(gates, "_lineWhite"), "no alternating red/white striped board clutter");
            Assert.IsFalse(Has(gates, "BeaconLamp") || Has(gates, "BarrierBeacon") || Has(gates, "Beacon"), "no amber beacons on the pillars or the barrier");
            Assert.IsTrue(Has(gates, "Sph(g, \"PillarFinial\" + sd, new Vector3(side * pillarX, GateArchHeight + 0.46f, 0f),"), "clean smooth sphere pillar finials instead of beacons");
            Assert.IsTrue(Has(gates, "Box(g, \"Pillar\" + sd, new Vector3(side * pillarX, GroundTopY + pillarH * 0.5f, 0f),"), "beveled iron pillar shaft");
            Assert.IsTrue(Has(gates, "locked ? new Color(0.97f, 0.95f, 0.90f, 1f) : new Color(0.45f, 0.95f, 0.55f, 1f)"), "white district-name label while locked, green once open");
            Assert.IsTrue(Has(b, "_beaconAmber") == false, "amber beacon glow material removed");
            Assert.IsTrue(Has(b, "_gatePost = Lit(lit, new Color(0.18f, 0.23f, 0.20f), 0.45f, 0.42f);"), "dark-green iron pillar material #2E3A33");
            Assert.IsTrue(Has(b, "_barrierRed = Lit(lit, new Color(0.65f, 0.31f, 0.25f), 0.05f, 0.30f);"), "muted red barricade material #A6503F");
            Assert.IsTrue(Has(b, "_barrierCream = Lit(lit, new Color(0.93f, 0.91f, 0.86f), 0.05f, 0.28f);"), "cream barricade material #EDE8DC");
            Assert.IsFalse(Has(gates, "Light"), "no Light in the gate builder");
            Assert.IsFalse(Has(b, "AddComponent<Light>"), "no realtime Light in the builder");
            // every material still goes through Lit/Glow (2 owned.Add sites)
            Assert.AreEqual(2, CountOf(b, "_owned.Add(m);"), "Lit + Glow are the only material registration sites");
        }

        [Test]
        public void TownBuildingKit_Source_ScheduleI_Storefront_Grammar()
        {
            string k = ReadSource(KitPath);
            // clean Schedule-I grammar: each district has its own muted wall set (one wall tone per building) + ONE accent
            Assert.IsTrue(Has(k, "Color[] walls = { cBrick, cBrickAlt, cSandstone, cOchre }; // oldtown: brick #A9563F / #9A4E3B, sandstone #D6C6AA, ochre #C49A5C"), "oldtown walls: brick + sandstone + ochre");
            Assert.IsTrue(Has(k, "case \"downtown\": walls = new[] { cSandstone, cCream, cBrickAlt, cSlateMuted }; cAccent = cNavy; cFrame = cFrameSlate; break;"), "downtown walls sandstone/cream/brick/slate + navy accent + slate frames");
            Assert.IsTrue(Has(k, "case \"motel\": walls = new[] { cCream, cSand, cDustySage, cSlateBlue }; cAccent = cCoral; cFrame = cFrameSlate; break;"), "motel walls cream/sand/dusty sage/slate blue + coral accent + slate frames");
            Assert.IsTrue(Has(k, "case \"waterfront\": walls = new[] { cSlateBlue, cStone, cDustySage, cCedar }; cAccent = cSlateAccent; cFrame = cFrameSlate; break;"), "waterfront walls slate/stone/dusty sage/cedar + slate accent + slate frames");
            Assert.IsTrue(Has(k, "case \"industrial\": walls = new[] { cBrickAlt, cSlateBlue, cSandstone, cOchre }; cAccent = cGreenAccent; break;"), "industrial walls brick/slate/sandstone/ochre + green accent");
            Assert.IsTrue(Has(k, "case \"suburb\": walls = new[] { cSage, cCream, cSand, cOchreTint }; cAccent = cSageAccent; break;"), "suburb walls sage/cream/sand/ochre tint + sage accent");
            Assert.IsTrue(Has(k, "case \"financial\": walls = new[] { cStone, cSlateBlue, cCream, cSandstone }; cAccent = cNavy; cFrame = cFrameSlate; break;"), "financial walls stone/slate/cream/sandstone + navy accent + slate frames");
            Assert.IsTrue(Has(k, "Material wall = Wall(p, tone);"), "deterministic wall tone per lot (no per-window randomness)");
            // upper windows are ALL plain dark glass (no random lit checkerboard)
            Assert.IsTrue(Has(k, "Bevel(g, \"WinFrame_\" + f + \"_\" + k, new Vector3(wx, wcy, zf + 0.035f), new Vector3(ww + 0.18f, wh + 0.18f, 0.07f), p.Frame);"), "RowShop bronze/slate window frames");
            Assert.IsTrue(Has(k, "Bevel(g, \"Win_\" + f + \"_\" + k, new Vector3(wx, wcy, zf + 0.07f), new Vector3(ww, wh, 0.08f), FrontGlass(c, f * 8 + k, p));"), "RowShop upper windows = reflective glass + deterministic lit-room subset");
            Assert.IsTrue(Has(k, "Bevel(g, \"Win_\" + f + \"_\" + k, new Vector3(wx, baseY + 0.78f + whU * 0.5f, zf + 0.07f), new Vector3(wwU, whU, 0.08f), FrontGlass(c, f * 8 + k, p));"), "Townhouse upper windows = reflective glass + deterministic lit-room subset");
            Assert.IsTrue(Has(k, "Bevel(g, \"Win_\" + f + \"_\" + k, new Vector3(wx, wy, zf + 0.07f), new Vector3(wwA, wh, 0.08f), FrontGlass(c, f * 8 + k, p));"), "Apartment upper windows = reflective glass + deterministic lit-room subset");
            Assert.AreEqual(3, CountOf(k, ", p.LitShop);"), "warm lit glass only on the shop display strip, apartment lobby strip and tower lobby strip");
            Assert.AreEqual(3, CountOf(k, "Glow("), "one Glow factory + two Glow materials (soft warm shop display #F0C878 + warm lit room #FFD28E)");
            // ONE curved accent awning + plain valance (no striped awning palette)
            Assert.IsTrue(Has(k, "Curved(g, \"Awning\", new Vector3(0f, awnY, zf + 0.03f), aw, awnDepth, awnDrop, p.Accent);"), "curved accent awning");
            Assert.IsTrue(Has(k, "Bevel(g, \"AwningValance\", new Vector3(0f, awnY - awnDrop - 0.09f, zf + 0.03f + awnDepth - 0.02f), new Vector3(aw, 0.22f, 0.06f), p.Accent);"), "plain accent valance (single colour, no stripes)");
            Assert.IsFalse(Has(k, "p.Awnings"), "no multi-colour awning palette");
            Assert.IsFalse(Has(k, "AwningCream"), "no striped awning cream material");
            // one fascia sign board per shop (beveled dark panel + cream bar), no lit sign panel / neon strip / blade sign
            Assert.IsTrue(Has(k, "Bevel(g, \"Fascia\", new Vector3(0f, fasciaY, zf + 0.07f), new Vector3(w - 0.06f, 0.86f, 0.16f), p.Dark);"), "beveled dark fascia panel");
            Assert.IsTrue(Has(k, "Bevel(g, \"SignBar\", new Vector3(0f, fasciaY, zf + 0.17f), new Vector3(signW, 0.34f, 0.06f), p.Trim);"), "cream letterhead bar");
            Assert.IsFalse(Has(k, "SignPanel") || Has(k, "SignNeon") || Has(k, "Blade"), "no lit sign panel, neon strip or blade sign");
            // tower: slate-blue curtain-wall glass shaft + clean dark mullion grid + tapered drum / smooth dome crown + thin antenna
            Assert.IsTrue(Has(k, "Material glassTower = p.TowerGlass;"), "tower shaft uses the mid slate-blue curtain-wall glass #5E7689");
            Assert.IsTrue(Has(k, "Bevel(g, \"Shaft_\" + t, new Vector3(0f, (tierBase + tierTop) * 0.5f, 0f), new Vector3(tw, th, td), glassTower, 0.10f);"), "tower curtain-wall shaft tier");
            Assert.IsTrue(Has(k, "Bevel(g, \"SpandrelBand_\" + t + \"_\" + b, new Vector3(0f, by, 0f), new Vector3(tw + 0.10f, 0.52f, td + 0.10f), p.Dark, 0.06f);"), "regular dark spandrel bands");
            Assert.IsTrue(Has(k, "Bevel(g, \"MullionFin_\" + t + \"_\" + k, new Vector3(mx, (tierBase + tierTop) * 0.5f, td * 0.5f + 0.06f), new Vector3(0.18f, th - 0.20f, 0.16f), p.Dark);"), "two vertical dark mullion fins per tier");
            Assert.IsTrue(Has(k, "Taper(g, \"CrownDrum\", new Vector3(0f, shaftTop + 1.54f, 0f), new Vector3(crownD * 0.60f, 1.40f, crownD * 0.60f), p.Metal, 0.74f, 20);"), "tapered smooth crown drum");
            Assert.IsTrue(Has(k, "Ball(g, \"CrownDome\", new Vector3(0f, domeY, 0f), new Vector3(crownD * 0.44f, domeH, crownD * 0.44f), p.MetalLight, 20, 12);"), "smooth sphere crown dome");
            Assert.IsFalse(Has(k, "Beacon"), "tower crown beacon removed (no flashing lights)");
            // contract: 5 wall-box colliders via SolidBody, 2 owned.Add, 1 texture apply site, two component sites
            // (BoxCollider + detail LODGroup)
            Assert.AreEqual(5, CountOf(k, "SolidBody(g, \""), "still 5 solid wall-box colliders");
            Assert.AreEqual(2, CountOf(k, "owned.Add(mat);"), "Lit + Glow are the only material registration sites");
            Assert.AreEqual(1, CountOf(k, "TownTextureLibrary.Apply("), "exactly one texture apply site (Lit factory)");
            Assert.AreEqual(1, CountOf(k, "TownTextureLibrary.Apply(mat, surface.Value, tiling);"), "Lit factory applies the shared texture once");
            Assert.AreEqual(2, CountOf(k, "AddComponent<"), "only two AddComponent sites: SolidBody BoxCollider + detail LODGroup");
            Assert.IsFalse(Has(k, "AddComponent<Light>"), "still no lights in the kit");
            Assert.IsFalse(Has(k, "ashford") || Has(k, "Ashford"), "kit stays city-neutral");
        }
        // ------------------------------------------------------------------ round 3: clean look, simplified colours, high-poly models

        [Test]
        public void TownCleanHighPoly_HighPolyMeshes_MutedPalette_NoFlashingLights()
        {
            string k = ReadSource(KitPath);
            string b = ReadSource(BuilderPath);
            // 1. high-poly meshes everywhere: no Unity cube / cylinder / sphere primitives in the kit or the builder
            Assert.IsFalse(Has(k, "CreatePrimitive"), "kit builds no GameObject.CreatePrimitive parts");
            Assert.IsFalse(Has(b, "CreatePrimitive"), "builder builds no GameObject.CreatePrimitive parts");
            Assert.IsTrue(Has(b, "TownMeshKit.BeveledBox("), "builder boxes use TownMeshKit.BeveledBox");
            Assert.IsTrue(Has(b, "TownMeshKit.SmoothCylinder(16)"), "builder cylinders use TownMeshKit.SmoothCylinder(16)");
            Assert.IsTrue(Has(b, "TownMeshKit.SmoothSphere(20, 12)"), "builder spheres use TownMeshKit.SmoothSphere(20, 12)");
            Assert.IsTrue(Has(b, "TownMeshKit.TaperedCylinder(16, 0.72f)"), "lamp base uses TownMeshKit.TaperedCylinder (high-poly)");
            Assert.IsTrue(Has(b, "TownMeshKit.TaperedCylinder(12, 0.62f)"), "tree trunk uses TownMeshKit.TaperedCylinder (high-poly)");
            string lamp = Between(b, "private void BuildLamp(", "private void BuildStreetSign(");
            Assert.IsTrue(Has(lamp, "TownMeshKit.SmoothCylinder(16), _lampPost, g);"), "lamp pole is a 16-sided smooth cylinder");
            Assert.IsTrue(Has(lamp, "TownMeshKit.TaperedCylinder(16, 0.72f), _lampPost, g);"), "lamp base is a tapered smooth cylinder");
            Assert.IsTrue(Has(lamp, "Box(g, \"Arm\""), "lamp arm is a beveled box");
            Assert.IsTrue(Has(lamp, "Box(g, \"Bulb\", arm, new Vector3(0.42f, 0.16f, 0.42f), _lampGlow, false);"), "lamp head is a beveled warm glow part");
            Assert.IsTrue(Has(b, "const float spacing = 30f;"), "street lamps spaced ~30 m");
            string tree = Between(b, "private void Tree(", "// ------------------------------------------------------------------ pocket lots");
            Assert.IsTrue(Has(tree, "TownMeshKit.TaperedCylinder(12, 0.62f)"), "tree trunk = tapered smooth cylinder");
            Assert.IsTrue(Has(tree, "TownMeshKit.MeshObject(\"TreeCrown_\" + tag, TownMeshKit.FacetedIcoSphere(1, idx % 4)"), "tree crown = faceted low-poly icosphere (clustered-icosphere look)");
            Assert.IsTrue(Has(tree, "(idx & 1) == 0 ? _foliageMat : _foliageMat2"), "two muted crown greens");
            // 2. simplified muted palette in the builder (hex in comments) + noisy materials removed
            Assert.IsTrue(Has(b, "// grass Heartland olive #455E2E"), "ground grass Heartland olive");
            Assert.IsTrue(Has(b, "// asphalt warm charcoal #4D4D4E"), "asphalt warm charcoal");
            Assert.IsTrue(Has(b, "// sidewalk warm limestone #A39C8C"), "sidewalk warm limestone");
            Assert.IsTrue(Has(b, "// concrete / plaza warm limestone #D1C7B3"), "concrete / plaza warm limestone");
            Assert.IsTrue(Has(b, "// muted amber #A87D2B"), "centre line muted amber");
            Assert.IsTrue(Has(b, "// dark-green iron #2E3A33"), "gate iron #2E3A33");
            Assert.IsTrue(Has(b, "// muted red #A6503F"), "barricade red #A6503F");
            Assert.IsTrue(Has(b, "// cream #EDE8DC"), "barricade cream #EDE8DC");
            Assert.IsTrue(Has(b, "_plaza = Lit(lit, new Color(0.82f, 0.78f, 0.70f), 0.05f, 0.30f);"), "plaza warm limestone (visual upgrade)");
            string[] gone = { "_neonCool", "_beaconAmber", "_dumpGreen", "_dumpBlue", "NeonStrip", "BarrierBeacon", "BeaconLamp", "CourtDumpster", "CourtPallet", "BuildCourtYard" };
            for (int i = 0; i < gone.Length; i++) Assert.IsFalse(Has(b, gone[i]), "noisy material / part removed from the builder: " + gone[i]);
            // 3. no flashing lights: no animated emissive, one steady lamp glow, TextDepth labels intact, no Lights
            Assert.IsFalse(Has(b, "AddComponent<Light>"), "no realtime Light components");
            Assert.IsFalse(Has(b, "AddComponent<Light>") || Has(b, "AddComponent<UnityEngine.Light>"), "no Unity Light components");
            Assert.IsFalse(Has(b, "Mathf.Sin") || Has(b, "Mathf.PingPong") || Has(b, "Mathf.PerlinNoise") || Has(k, "Mathf.Sin"), "no oscillating / pulsing emissive math");
            Assert.AreEqual(1, CountOf(b, "Glow(glow,"), "exactly one Glow material in the builder (steady warm lamp head)");
            Assert.AreEqual(2, CountOf(b, "_owned.Add(m);"), "still Lit + Glow only registration sites");
            Assert.IsTrue(Has(b, "_lampGlow = Glow(glow, new Color(1f, 0.75f, 0.45f), new Color(1.9f, 1.35f, 0.62f));"), "steady sodium-amber lamp head emission (visual upgrade)");
            Assert.IsTrue(Has(b, "_textMat = TextDepthMat(_font, _owned);"), "TextDepth label material built once");
            Assert.AreEqual(2, CountOf(b, "mr.sharedMaterial = _textMat != null ? _textMat : _font.material;"), "street signs + gate labels use the TextDepth material");
            // 4. clean gates: no beacons anywhere, clean sign plate, simple 3-post / 2-board barricade
            string gates = Between(b, "private void BuildGates()", "private static int PlayerLevel()");
            Assert.IsFalse(Has(gates, "Beacon"), "no beacons on gates or barricade");
            Assert.IsTrue(Has(gates, "Box(g, \"SignPlate\", new Vector3(0f, GateArchHeight + 0.66f, 0f), new Vector3(Mathf.Min(corridor + 1.2f, 9f), 1.0f, 0.22f), _signMat, false);"), "clean beveled sign plate");
            Assert.AreEqual(1, CountOf(gates, "for (int k = 0; k < 3; k++)"), "one 3-post barricade loop");
            Assert.IsTrue(Has(gates, "float boardW = corridor - 0.9f;"), "two plain boards across the corridor");
            Assert.IsFalse(Has(gates, "int segs =") || Has(gates, "segW"), "no striped board segments");
            // 5. block fill: courts capped at 20, parking + lawn only, lawn trees 2-4
            Assert.IsTrue(Has(b, "const int courtCap = 20;"), "total courts capped at ~20");
            Assert.IsFalse(Has(b, "BuildCourtYard") || Has(b, "CourtYard"), "no service yards in the block fill");
            Assert.IsTrue(Has(b, "int trees = r.Width >= 12f && r.Depth >= 10f ? 4 : (r.Width >= 9f && r.Depth >= 8f ? 3 : 2);"), "pocket lawn has 2-4 smooth trees");
            Assert.IsTrue(Has(b, "Slab(_courtRoot, \"CourtBenchSeat_\" + id") == false && Has(b, "\"CourtBenchSeat_\" + id"), "pocket lawn keeps one bench");
        }

        // ------------------------------------------------------------------ round 3 follow-up: all four faces dressed, readable tower glass

        [Test]
        public void TownCleanHighPoly_SideAndBackFaces_Dressed_TowerGlassReadable()
        {
            string k = ReadSource(KitPath);
            // side / back wall helpers: white frame 0.035 proud of the wall, dark glass 0.07 proud (same build-up as the front)
            Assert.IsTrue(Has(k, "private static void SideWin(Transform g, string name, float sx, float halfW, float z, float y, float ww, float wh, Palette p)"), "SideWin helper exists");
            Assert.IsTrue(Has(k, "Bevel(g, name + \"Frame\", new Vector3(sx * (halfW + 0.035f), y, z), new Vector3(0.07f, wh + 0.18f, ww + 0.18f), p.Frame);"), "side frame: bronze/slate p.Frame, 0.07 proud");
            Assert.IsTrue(Has(k, "Bevel(g, name + \"Glass\", new Vector3(sx * (halfW + 0.07f), y, z), new Vector3(0.08f, wh, ww), p.Glass);"), "side glass: dark p.Glass, 0.04 proud of the frame");
            Assert.IsTrue(Has(k, "private static void BackWin(Transform g, string name, float halfD, float x, float y, float ww, float wh, Palette p)"), "BackWin helper exists");
            Assert.IsTrue(Has(k, "Bevel(g, name + \"Frame\", new Vector3(x, y, -(halfD + 0.035f)), new Vector3(ww + 0.18f, wh + 0.18f, 0.07f), p.Frame);"), "back frame: bronze/slate p.Frame, 0.07 proud");
            Assert.IsTrue(Has(k, "Bevel(g, name + \"Glass\", new Vector3(x, y, -(halfD + 0.07f)), new Vector3(ww, wh, 0.08f), p.Glass);"), "back glass: dark p.Glass, 0.04 proud of the frame");
            Assert.IsTrue(Has(k, "private static void WrapBand(Transform g, string name, float w, float d, float y, float h, Material mat)"), "WrapBand helper exists");
            Assert.IsTrue(Has(k, "Bevel(g, name, new Vector3(0f, y, 0f), new Vector3(w + 0.04f, h, d + 0.04f), mat);"), "perimeter band = w+0.04 x h x d+0.04 trim wrapped around all four sides");
            // the side / back helpers never add lit glass, doors, awnings or signs
            string helpers = Between(k, "private static void WrapBand(", "// ------------------------------------------------------------------ RowShop");
            Assert.IsFalse(Has(helpers, "LitShop"), "no lit glass on side / back windows");
            Assert.IsFalse(Has(helpers, "Door"), "no doors in the side / back window helpers");
            Assert.IsFalse(Has(helpers, "Awning") || Has(helpers, "Curved("), "no awnings in the side / back window helpers");
            Assert.IsFalse(Has(k, "SideDoor") || Has(k, "BackDoor") || Has(k, "SideAwning") || Has(k, "BackAwning"), "no side / back doors or awnings anywhere");
            // RowShop: upper grid on both sides + back for every upper storey (aligned with the front floor bands) + ground windows
            Assert.IsTrue(Has(k, "WrapBand(g, \"PlinthWrap\", w, d, y0 + 0.18f, 0.36f, p.Plinth);"), "RowShop plinth wraps around");
            Assert.IsTrue(Has(k, "WrapBand(g, \"SillWrap_\" + f, w, d, sillY2, 0.12f, p.Trim);"), "RowShop white sill band wraps per upper floor at the front sill height");
            Assert.IsTrue(Has(k, "SideWin(g, \"SideWin_\" + (sd < 0 ? \"L\" : \"R\") + \"_\" + f + \"_\" + k, sd, w * 0.5f, -sideSpan * 0.5f + sideStep * (k + 0.5f), wcy, wwS, wh, p);"), "RowShop side upper windows (both +/-X, every upper storey, same row as the front)");
            Assert.IsTrue(Has(k, "BackWin(g, \"BackWin_\" + f + \"_\" + k, d * 0.5f, -backSpan * 0.5f + backStep * (k + 0.5f), wcy, wwB, wh, p);"), "RowShop back upper windows (-Z, every upper storey)");
            Assert.IsTrue(Has(k, "SideWin(g, \"SideGround_\" + (sd < 0 ? \"L\" : \"R\"), sd, w * 0.5f, 0f, glassY, sideGW, glassH, p);"), "RowShop ground side window at the front display sill height");
            Assert.IsTrue(Has(k, "BackWin(g, \"BackGround_\" + k, d * 0.5f, -backSpan * 0.5f + backStep * (k + 0.5f), glassY, wwGB, glassH, p);"), "RowShop ground back windows at the front display sill height");
            Assert.IsTrue(Has(k, "int backCols = w >= 6.4f ? 2 : 1;"), "RowShop back wall 2 columns");
            // Townhouse: upper + ground windows on both sides and the back, no arch / stoop there
            Assert.IsTrue(Has(k, "WrapBand(g, \"PlinthWrap\", w, d, y0 + 0.42f, 0.84f, p.Plinth);"), "Townhouse plinth wraps around");
            Assert.IsTrue(Has(k, "WrapBand(g, \"StringWrap\", w, d, gh - 0.12f, 0.16f, p.Trim);"), "Townhouse string course wraps around");
            Assert.IsTrue(Has(k, "WrapBand(g, \"SillWrap_\" + f, w, d, gh + f * upper + 0.72f, 0.12f, p.Trim);"), "Townhouse sill band wraps per upper floor");
            Assert.IsTrue(Has(k, "SideWin(g, \"SideGround_\" + tag + \"_\" + k, sd, w * 0.5f, sz, 1.65f, wwSg, 1.88f, p);"), "Townhouse ground side windows");
            Assert.IsTrue(Has(k, "SideWin(g, \"SideWin_\" + tag + \"_\" + f + \"_\" + k, sd, w * 0.5f, sz, gh + f * upper + 0.78f + whU * 0.5f, wwU, whU, p);"), "Townhouse upper side windows (same rows as the front)");
            Assert.IsTrue(Has(k, "BackWin(g, \"BackGround_\" + k, d * 0.5f, bwx, 1.65f, wwGb, 1.88f, p);"), "Townhouse ground back windows");
            Assert.IsTrue(Has(k, "BackWin(g, \"BackWin_\" + f + \"_\" + k, d * 0.5f, bwx, gh + f * upper + 0.78f + whU * 0.5f, wwUb, whU, p);"), "Townhouse upper back windows");
            Assert.AreEqual(2, CountOf(k, "int sideCols = d >= 8.4f ? 2 : 1;"), "1-2 side columns by depth (RowShop + Townhouse)");
            Assert.IsTrue(Has(k, "int backCols = w >= 8.6f ? 2 : 1;"), "Townhouse back wall 1-2 columns by width");
            // Apartment: plinth + floor sill bands wrap all four sides; 2 side columns + 2-3 back columns per upper storey; small ground windows
            Assert.IsTrue(Has(k, "WrapBand(g, \"PlinthWrap\", w, d, y0 + 0.45f, 0.90f, p.Plinth);"), "Apartment plinth wraps around");
            Assert.IsTrue(Has(k, "WrapBand(g, \"SillWrap_\" + f, w, d, baseY + 0.86f, 0.13f, p.Trim);"), "Apartment white sill band wraps all 4 sides per upper floor");
            Assert.IsTrue(Has(k, "SideWin(g, \"SideWin_\" + (sd < 0 ? \"L\" : \"R\") + \"_\" + f + \"_\" + k, sd, w * 0.5f, -sideSpan * 0.5f + sideStep * (k + 0.5f), wy, wwS, wh, p);"), "Apartment 2 side columns every upper storey (same row as the front)");
            Assert.IsTrue(Has(k, "BackWin(g, \"BackWin_\" + f + \"_\" + k, d * 0.5f, -backSpan * 0.5f + backStep * (k + 0.5f), wy, wwB, wh, p);"), "Apartment back columns (cols = 2-3 by width) every upper storey");
            Assert.IsTrue(Has(k, "float backStep = backSpan / cols;"), "Apartment back wall columns follow the front column count (2-3)");
            Assert.IsTrue(Has(k, "const float sideSmallW = 1.10f, sideSmallH = 1.46f;"), "Apartment small ground window size");
            Assert.IsTrue(Has(k, "SideWin(g, \"SideGround_\" + (sd < 0 ? \"L\" : \"R\"), sd, w * 0.5f, zf - 1.75f, y0 + 1.75f, sideSmallW, sideSmallH, p);"), "Apartment 1 small ground window per side near the front corner");
            Assert.IsTrue(Has(k, "BackWin(g, \"BackGround_\" + k, d * 0.5f, k * backGX, y0 + 1.75f, sideSmallW, sideSmallH, p);"), "Apartment 2 small ground windows on the back");
            // Tower podium: wrapped base, dark framed bays + plain accent strips on both sides and the back
            Assert.IsTrue(Has(k, "private static void SidePodiumBay(Transform g, string name, float sx, float halfW, float z, Palette p)"), "SidePodiumBay helper");
            Assert.IsTrue(Has(k, "private static void BackPodiumBay(Transform g, string name, float halfD, float x, Palette p)"), "BackPodiumBay helper");
            Assert.IsTrue(Has(k, "Bevel(g, name + \"Frame\", new Vector3(sx * (halfW + 0.03f), 2.0f, z), new Vector3(0.07f, 2.50f, 3.02f), p.Dark);"), "side podium bay frame: dark, same size as the front bay");
            Assert.IsTrue(Has(k, "Bevel(g, name, new Vector3(sx * (halfW + 0.065f), 2.0f, z), new Vector3(0.08f, 2.30f, 2.80f), p.Glass);"), "side podium bay glass: dark p.Glass, same offset as the front bay");
            Assert.IsTrue(Has(k, "Bevel(g, name + \"Frame\", new Vector3(x, 2.0f, -(halfD + 0.03f)), new Vector3(3.02f, 2.50f, 0.07f), p.Dark);"), "back podium bay frame");
            Assert.IsTrue(Has(k, "Bevel(g, name, new Vector3(x, 2.0f, -(halfD + 0.065f)), new Vector3(2.80f, 2.30f, 0.08f), p.Glass);"), "back podium bay glass");
            Assert.IsTrue(Has(k, "WrapBand(g, \"PodiumBaseWrap\", w, d, y0 + 0.35f, 0.70f, p.Plinth);"), "tower podium base band wraps all four faces");
            Assert.IsTrue(Has(k, "SidePodiumBay(g, \"PodiumSideBay\" + ptag + \"_\" + k, ps, w * 0.5f, k * (d * 0.5f - 3.6f), p);"), "1-2 podium bays per side");
            Assert.IsTrue(Has(k, "Bevel(g, \"PodiumStrip\" + ptag, new Vector3(ps * (w * 0.5f + 0.045f), podiumH - 0.72f, 0f), new Vector3(0.09f, 0.30f, Mathf.Min(d * 0.42f, 6.4f)), p.Accent);"), "plain accent strip on each podium side");
            Assert.IsTrue(Has(k, "BackPodiumBay(g, \"PodiumBackBay_\" + k, d * 0.5f, k * w * 0.25f, p);"), "podium bays on the back wall");
            Assert.IsTrue(Has(k, "Bevel(g, \"PodiumStripBack\", new Vector3(0f, podiumH - 0.72f, -(d * 0.5f + 0.045f)), new Vector3(Mathf.Min(w * 0.30f, 6.0f), 0.30f, 0.09f), p.Accent);"), "plain accent strip on the podium back");
            // Tower shaft: the same two vertical dark fins on the back and both side faces of every tier (spandrels already wrap)
            Assert.IsTrue(Has(k, "Bevel(g, \"MullionFinBack_\" + t + \"_\" + k, new Vector3(mOffW, midY, -(td * 0.5f + 0.06f)), new Vector3(0.18f, th - 0.20f, 0.16f), p.Dark);"), "two vertical dark fins on each tier's back face");
            Assert.IsTrue(Has(k, "Bevel(g, \"MullionFinXp_\" + t + \"_\" + k, new Vector3(tw * 0.5f + 0.06f, midY, mOffD), new Vector3(0.16f, th - 0.20f, 0.18f), p.Dark);"), "two vertical dark fins on each tier's +X face");
            Assert.IsTrue(Has(k, "Bevel(g, \"MullionFinXn_\" + t + \"_\" + k, new Vector3(-(tw * 0.5f + 0.06f), midY, mOffD), new Vector3(0.16f, th - 0.20f, 0.18f), p.Dark);"), "two vertical dark fins on each tier's -X face");
            // Warehouse: sides stay clean, one small high dark-glass window per side
            Assert.IsTrue(Has(k, "SideWin(g, \"SideHighWin_\" + (sd < 0 ? \"L\" : \"R\"), sd, w * 0.5f, zf * 0.35f, top - 0.98f, 0.92f, 0.56f, p);"), "one small high dark-glass window per warehouse side");
            string wh = Between(k, "private static void BuildWarehouse(Ctx c)", "        }\n    }\n}");
            Assert.AreEqual(1, CountOf(wh, "SideWin("), "warehouse: one side-window call site (both sides) only");
            Assert.IsFalse(Has(wh, "BackWin("), "warehouse back stays clean corrugated");
            // tower glass: mid slate-blue, metallic 0.20, smoothness 0.55, spandrels / fins stay dark charcoal
            Assert.IsTrue(Has(k, "Color cTowerGlass = Hex(0x5E7689);"), "tower glass lightened to mid slate blue #5E7689");
            Assert.IsTrue(Has(k, "p.TowerGlass = Lit(cTowerGlass, 0.20f, 0.55f, owned);"), "tower glass metallic 0.20 / smoothness 0.55");
            Assert.IsFalse(Has(k, "0x3A4C5E"), "old near-black tower navy #3A4C5E gone");
            Assert.IsTrue(Has(k, "Color cDark = Hex(0x2B2E33);"), "spandrels / fins stay dark charcoal #2B2E33");
            // contract: 5 wall-box colliders, 2 owned.Add, 1 texture apply site, 2 component sites (BoxCollider + LODGroup), dark glass only
            Assert.AreEqual(5, CountOf(k, "SolidBody(g, \""), "still 5 solid wall-box colliders");
            Assert.AreEqual(2, CountOf(k, "owned.Add(mat);"), "Lit + Glow are the only material registration sites");
            Assert.AreEqual(1, CountOf(k, "TownTextureLibrary.Apply(mat, surface.Value, tiling);"), "Lit factory applies the shared texture once");
            Assert.AreEqual(2, CountOf(k, "AddComponent<"), "only two AddComponent sites: SolidBody BoxCollider + detail LODGroup");
            Assert.AreEqual(3, CountOf(k, ", p.LitShop);"), "warm lit glass stays on the 3 front shop / lobby strips only");
            Assert.IsFalse(Has(k, "AddComponent<Light>"), "still no lights in the kit");
            Assert.IsFalse(Has(k, "CreatePrimitive"), "still no CreatePrimitive in the kit");
        }

        // ------------------------------------------------------------------ v5: detail LOD guard (spec sec. B)

        [Test]
        public void TownBuildingKit_Source_AddsDetailLODGroup()
        {
            string k = ReadSource(KitPath);
            // v5 detail LOD (docs/team/ashford-compact-v5-lod-nav.md sec. B): every non-house building root gets
            // ONE LODGroup level new LOD(0.14f, detailRenderers) listing only the detail parts; the always-visible
            // essentials are listed in NO LOD level, so Unity keeps drawing them at every distance.
            Assert.IsTrue(Has(k, "public const float DetailLodTransition = 0.14f;"), "detail LOD transition 0.14");
            Assert.IsTrue(Has(k, "AddComponent<LODGroup>()"), "LODGroup added on the kit root");
            Assert.IsTrue(Has(k, "new LOD(DetailLodTransition, detailRenderers.ToArray())"), "ONE level new LOD(0.14f, detailRenderers)");
            Assert.AreEqual(1, CountOf(k, "new LOD("), "exactly one LOD level per building");
            Assert.AreEqual(1, CountOf(k, "SetLODs("), "one SetLODs call");
            Assert.IsTrue(Has(k, "lg.SetLODs(new LOD[] { new LOD(DetailLodTransition, detailRenderers.ToArray()) });"), "lg.SetLODs with the single detail level");
            Assert.IsTrue(Has(k, "lg.RecalculateBounds();"), "RecalculateBounds after SetLODs");
            Assert.IsTrue(Has(k, "GetComponentsInChildren<Renderer>(true)"), "scans every child renderer");
            Assert.IsTrue(Has(k, "if (detailRenderers.Count == 0) return;"), "never adds an empty LODGroup");
            Assert.IsTrue(Has(k, "private static void ApplyDetailLod(GameObject root)"), "ApplyDetailLod helper");
            Assert.IsTrue(Has(k, "ApplyDetailLod(frame);"), "every non-house building root gets the LOD after its archetype is built");
            // detail-vs-essential classifier helper: a child renderer is listed in the detail LOD only when the
            // classifier says it is NOT essential; anything not classified essential is detail.
            Assert.IsTrue(Has(k, "public static bool IsEssentialPart(string partName)"), "detail-vs-essential classifier helper IsEssentialPart");
            Assert.IsTrue(Has(k, "if (IsEssentialPart(r.gameObject.name)) continue;"), "detailRenderers = every child renderer that is not essential");
            string cls = Between(k, "private static readonly string[] EssentialPrefixes", "private static void ApplyDetailLod(GameObject root)");
            Assert.IsTrue(Has(cls, "public static bool IsEssentialPart(string partName)"), "classifier sits between the essential tables and the LOD helper");
            string[] essential = { "\"Shaft_\"", "\"Cornice\"", "\"Roof\"", "\"Parapet\"", "\"Win\"", "\"Door\"", "\"Awning\"", "\"RollDoor_\"", "\"SpandrelBand\"",
                "\"Crown\"", "\"Plinth\"", "\"Podium\"", "\"Stoop\"", "\"Tank\"", "\"Body\"", "\"ShopFrame\"", "\"ShopDisplay\"", "\"LobbyGlow\"",
                "\"LobbyGlass\"", "\"BayGlass\"", "\"BaseBand\"", "\"BrickBase\"", "\"MechBox\"", "\"WaterTank\"" };
            for (int i = 0; i < essential.Length; i++) Assert.IsTrue(Has(cls, essential[i]), "essential classifier token " + essential[i]);
            string[] detail = { "\"RoofUnit\"", "\"PodiumBay\"", "\"PodiumStrip\"", "\"PodiumSideBay\"", "\"PodiumBackBay\"", "\"PlinthCap\"",
                "\"DoorStep\"", "\"DoorMullion\"", "\"ShopMullion\"", "\"ShopSill\"", "\"MechLouver\"" };
            for (int i = 0; i < detail.Length; i++) Assert.IsTrue(Has(cls, detail[i]), "detail classifier token " + detail[i]);
            Assert.IsTrue(Has(cls, "return false;"), "anything not classified essential is detail (hidden at distance)");
            // no MaterialPropertyBlock / probe overrides: keeps the kit compatible with GPU Resident Drawer at Level 10
            Assert.IsFalse(Has(k, "MaterialPropertyBlock"), "no MaterialPropertyBlock in the kit");
            Assert.IsFalse(Has(k, "LightProbeProxyVolume"), "no probe overrides in the kit");
            // AddComponent contract (spec sec. B): only AddComponent<BoxCollider> (SolidBody) and AddComponent<LODGroup> (ApplyDetailLod)
            Assert.AreEqual(2, CountOf(k, "AddComponent<"), "exactly two AddComponent sites: BoxCollider + LODGroup");
            Assert.AreEqual(1, CountOf(k, "AddComponent<BoxCollider>()"), "one BoxCollider site (SolidBody)");
            Assert.AreEqual(1, CountOf(k, "AddComponent<LODGroup>()"), "one LODGroup site (ApplyDetailLod)");
            Assert.AreEqual(5, CountOf(k, "SolidBody(g, \""), "still 5 wall-box colliders");
            Assert.IsFalse(Has(k, "AddComponent<Light>"), "no realtime Light");
            Assert.IsFalse(Has(k, "CreatePrimitive"), "no CreatePrimitive");
            Assert.IsFalse(Has(k, "ashford") || Has(k, "Ashford"), "kit stays city-neutral");
        }
    }
}
