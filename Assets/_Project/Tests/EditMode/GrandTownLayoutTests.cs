using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Engine-free checks for the Grand Town contract (GrandTownPlan) and its runtime consumers:
    ///   - pure plan checks: counts, goal bounds, scheme-lot orientation vs. the SchemeBuildingsGrandA
    ///     adapter math, district gates (on an unlockLevel &gt; 1 district, spanning their road, barrier
    ///     orientation for all four gate yaws), landmarks, places and the sidewalk strip cut algorithm;
    ///   - source guards (File.ReadAllText) on GrandTownBuilder.cs / SchemeBuildingsGrandA.cs for the
    ///     constants and invariants that only exist in the Unity-side MonoBehaviour code.
    /// Runs in Tools/CoreVerifier (no UnityEngine reference) and in Unity EditMode.
    /// </summary>
    [TestFixture]
    public class GrandTownLayoutTests
    {
        private const string BuilderPath = "Assets/_Project/Scripts/Gameplay/Presentation/GrandTownBuilder.cs";
        private const string SchemeAPath = "Assets/_Project/Scripts/Gameplay/Presentation/SchemeBuildingsGrandA.cs";
        private const float SidewalkWidth = 2f;
        private const float LotGroundY = 0.02f;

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
            Assert.AreEqual(29, L.streets.Count);
            Assert.AreEqual(7, L.districts.Count);
            Assert.AreEqual(7, L.schemeLots.Count);
            Assert.AreEqual(137, L.buildings.Count);
            Assert.AreEqual(7, L.places.Count);
            Assert.AreEqual(19, L.landmarks.Count);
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
            // distribution across every yaw quadrant (front-face math must handle all four)
            int[] yawCounts = new int[4];
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownBuildingLot b = L.buildings[i];
                int q = (int)Math.Round(b.yaw / 90f);
                Assert.IsTrue(q >= 0 && q <= 3 && Math.Abs(b.yaw - q * 90f) < 0.01f, "building yaw quadrant");
                yawCounts[q % 4]++;
                Assert.IsTrue(b.districtIndex >= 0 && b.districtIndex < L.districts.Count);
            }
            for (int q = 0; q < 4; q++) Assert.Greater(yawCounts[q], 0, "buildings with yaw " + (q * 90));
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
                Assert.IsTrue(d.gateSpan >= on.width, d.id + " gateSpan " + d.gateSpan + " >= road width " + on.width);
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
                // explicit real cases: Motel Row (123, 30) yaw 90 on Main St East, Cannery (-100, -62) yaw 180
                // on Dock Ave, Skyline (170, 120) yaw 0 on Tower Ave. Downtown (west) is open at level 1 (no gate).
                if (d.id == "motel_row")
                {
                    Assert.AreEqual(123f, d.gateX, 1f); Assert.AreEqual(30f, d.gateZ, 1f);
                    Assert.AreEqual(90f, d.gateYaw, 1f); Assert.IsTrue(d.gateOnEastWestRoad);
                    Assert.AreEqual(0f, longX, 1e-4f); Assert.AreEqual(-1f, longZ, 1e-4f);
                    Assert.AreEqual("Main St East", on.name);
                }
                if (d.id == "cannery")
                {
                    Assert.AreEqual(-100f, d.gateX, 1f); Assert.AreEqual(-62f, d.gateZ, 1f);
                    Assert.AreEqual(180f, d.gateYaw, 1f); Assert.IsFalse(d.gateOnEastWestRoad);
                    Assert.AreEqual(-1f, longX, 1e-4f); Assert.AreEqual(0f, longZ, 1e-4f); // long axis along X -> blocks Z travel
                    Assert.AreEqual("Dock Avenue", on.name);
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
        public void SidewalkStrips_NeverOverlap_CrossRoads_OrEnterAuthoredBlock()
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
                Assert.IsFalse(Overlap(a.x0, a.x1, a.z0, a.z1, L.authoredBlock.minX, L.authoredBlock.maxX, L.authoredBlock.minZ, L.authoredBlock.maxZ, 0f),
                    "slab " + a.street + " intrudes on authored block");
            }
            // Seams with the authored block (AshfordGreyboxBuilder: Sidewalk_South z 22..24, Sidewalk_North z 36..38, x 0..120)
            bool westSouth = false, westNorth = false, eastSouth = false, eastNorth = false;
            bool westCutMid = false;
            for (int i = 0; i < slabs.Count; i++)
            {
                Strip a = slabs[i];
                if (a.street == "Main St West" && Math.Abs(a.z0 - 22f) < 1e-3f && Math.Abs(a.z1 - 24f) < 1e-3f && Math.Abs(a.x1 - 0f) < 1e-3f) westSouth = true;
                if (a.street == "Main St West" && Math.Abs(a.z0 - 36f) < 1e-3f && Math.Abs(a.z1 - 38f) < 1e-3f && Math.Abs(a.x1 - 0f) < 1e-3f) westNorth = true;
                if (a.street == "Main St West" && Math.Abs(a.z0 - 22f) < 1e-3f && Math.Abs(a.x0 + 91f) < 1e-3f && Math.Abs(a.x1 + 57f) < 1e-3f) westCutMid = true; // cut [-109,-91] (Downtown Ave) and [-57,-43] (Founders Spur Ave)
                if (a.street == "Main St East" && Math.Abs(a.z0 - 22f) < 1e-3f && Math.Abs(a.z1 - 24f) < 1e-3f && Math.Abs(a.x0 - 120f) < 1e-3f) eastSouth = true;
                if (a.street == "Main St East" && Math.Abs(a.z0 - 36f) < 1e-3f && Math.Abs(a.z1 - 38f) < 1e-3f && Math.Abs(a.x0 - 120f) < 1e-3f) eastNorth = true;
            }
            Assert.IsTrue(westSouth, "Main St West south sidewalk runs to x = 0 (authored Sidewalk_South seam)");
            Assert.IsTrue(westNorth, "Main St West north sidewalk runs to x = 0 (authored Sidewalk_North seam)");
            Assert.IsTrue(eastSouth, "Main St East south sidewalk starts at x = 120");
            Assert.IsTrue(eastNorth, "Main St East north sidewalk starts at x = 120");
            Assert.IsTrue(westCutMid, "Main St West south sidewalk cut by Downtown Ave zone [-109,-91] and Founders Spur Ave zone [-57,-43]");
            // No street asphalt inside the authored block either.
            for (int s = 0; s < L.streets.Count; s++)
            {
                StreetSpec st = L.streets[s];
                Assert.IsFalse(Overlap(st.rect.minX, st.rect.maxX, st.rect.minZ, st.rect.maxZ, L.authoredBlock.minX, L.authoredBlock.maxX, L.authoredBlock.minZ, L.authoredBlock.maxZ, 0f),
                    "road " + st.name + " intrudes on authored block");
            }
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
                Assert.IsFalse(p.rect.Overlaps(L.authoredBlock, 0f), p.id + " outside authored block");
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
        public void BuilderSource_OpensMainStreet_AndNeverBuildsInsideAuthoredBlock()
        {
            string b = ReadSource(BuilderPath);
            string[] boundaryNames = { "Boundary_West_RoadBarrier", "Boundary_East_RoadBarrier", "Boundary_North", "Boundary_South",
                "Boundary_West_LotA", "Boundary_West_LotB", "Boundary_East_LotA", "Boundary_East_LotB" };
            for (int i = 0; i < boundaryNames.Length; i++)
                Assert.IsTrue(Has(b, "\"" + boundaryNames[i] + "\""), boundaryNames[i] + " removed");
            Assert.AreEqual(1, CountOf(b, "GameObject.Find("), "one lookup call iterating AuthoredBoundaryObjects");
            Assert.IsTrue(Has(b, "for (int i = 0; i < AuthoredBoundaryObjects.Length; i++)"), "all eight authored boundary walls removed");
            Assert.IsTrue(Has(b, "public const float AuthoredGroundMinX = -4f;"));
            Assert.IsTrue(Has(b, "public const float AuthoredGroundMaxX = 124f;"));
            Assert.IsTrue(Has(b, "public const float AuthoredGroundMinZ = -4f;"));
            Assert.IsTrue(Has(b, "public const float AuthoredGroundMaxZ = 64f;"));
            Assert.IsTrue(Has(b, "Grand_ground_south") && Has(b, "Grand_ground_north") && Has(b, "Grand_ground_west") && Has(b, "Grand_ground_east"),
                "ground is a 4-piece frame around the authored ground slab, not one slab under the block");
            Assert.IsFalse(Has(b, "\"Grand_ground\""), "old single ground slab under the authored block is gone");
            Assert.IsTrue(Has(b, "if (w <= 0f || d <= 0f) return;"), "empty frame pieces skipped");
        }

        [Test]
        public void BuilderSource_Facades_WindowStrips_AndNeon_UseYawFacingMath()
        {
            string b = ReadSource(BuilderPath);
            Assert.IsTrue(Has(b, "string theme = _layout.districts[b.districtIndex].themeId;"), "palette picked by district themeId");
            Assert.IsTrue(Has(b, "if (!_facades.TryGetValue(theme, out palette)"), "theme facade lookup");
            Assert.IsTrue(Has(b, "bool sideways = Mathf.Abs(Mathf.DeltaAngle(b.yaw, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(b.yaw, 270f)) < 1f;"), "sideways yaw test");
            Assert.IsTrue(Has(b, "float frontW = sideways ? r.Depth : r.Width;"), "front width uses the rotated axis");
            Assert.IsTrue(Has(b, "float halfDepth = (sideways ? r.Width : r.Depth) * 0.5f;"), "front offset uses the right half-extent");
            Assert.IsTrue(Has(b, "Quaternion rot = Quaternion.Euler(0f, b.yaw, 0f);"), "facade rotation from b.yaw");
            Assert.IsTrue(Has(b, "new Vector3(0f, sy, halfDepth + 0.04f)"), "window strip on the front face");
            Assert.IsTrue(Has(b, "new Vector3(frontW * 0.32f, Mathf.Min(h - 1.2f, 4.4f), halfDepth + 0.09f)"), "neon sign on the front face");
            Assert.IsTrue(Has(b, "w.transform.localRotation = rot;") && Has(b, "n.transform.localRotation = rot;"), "strips rotated by yaw");
            Assert.IsTrue(Has(b, "new Vector3(r.Width, h - GroundTopY, r.Depth), facade, true);"), "137 building bodies with colliders, grounded");
            Assert.IsTrue(Has(b, "if (b.hasNeon)"), "neon only where the plan asks for it");
            // every district theme in the plan has a facade palette in the builder
            GrandTownLayout L = Make();
            for (int i = 0; i < L.districts.Count; i++)
            {
                string theme = L.districts[i].themeId;
                Assert.IsTrue(Has(b, "AddFacade(\"" + theme + "\""), "AddFacade palette for theme " + theme);
            }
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
