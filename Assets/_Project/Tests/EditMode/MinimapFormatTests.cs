#if UNITY_EDITOR
// UNITY_EDITOR guard (same as VendorScreenFormatTests): MinimapFormat lives in
// Scripts/Gameplay/Economy/MinimapFormat.cs (namespace Underlord.UI, assembly UL.Gameplay, BCL only).
// Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay assembly, so this
// file is compiled out there; Tools/WarRoomVerifier + Unity's EditMode Test Runner compile it in.
// Engine-free on purpose (no UnityEngine): the icon-PNG check finds the project folder by walking up
// from the current directory / AppContext.BaseDirectory, so it runs in both.
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure tests for MinimapFormat / Minimaps (HUD minimap layout, projection, markers, legend, copy).</summary>
    [TestFixture]
    public class MinimapFormatTests
    {
        private static readonly string[] ExpectedKinds = { "road", "sidewalk", "building", "lot", "grass" };

        private static IEnumerable<MinimapLayout> BothLayouts()
        {
            yield return Minimaps.Ashford;
            yield return Minimaps.CityB;
        }

        [Test]
        public void Layouts_AshfordAndRedMesa_Exist()
        {
            Assert.AreEqual("ashford", Minimaps.Ashford.CityId);
            Assert.AreEqual("Ashford", Minimaps.Ashford.CityLabel);
            Assert.AreEqual("city_b", Minimaps.CityB.CityId);
            Assert.AreEqual("Red Mesa", Minimaps.CityB.CityLabel);
            foreach (MinimapLayout l in BothLayouts())
            {
                Assert.AreEqual(0f, l.WorldMinX, 0.001f, l.CityId + " minX");
                Assert.AreEqual(120f, l.WorldMaxX, 0.001f, l.CityId + " maxX");
                Assert.AreEqual(0f, l.WorldMinZ, 0.001f, l.CityId + " minZ");
                Assert.AreEqual(60f, l.WorldMaxZ, 0.001f, l.CityId + " maxZ");
                Assert.AreEqual(9, l.Landmarks.Count, l.CityId + " 9 marked places");
                Assert.AreEqual(8, l.StoreCount, l.CityId + " 8 stores / purchasable sites (HQ excluded)");
                Assert.IsTrue(l.Blocks.Count >= 12, l.CityId + " block plan");
            }
            Assert.IsTrue(Minimaps.Ashford.Blocks.Count > Minimaps.CityB.Blocks.Count, "Ashford has the house-district rows");

            // LayoutFor: ashford + red mesa city id; unknown / null -> Ashford fallback (documented)
            Assert.AreSame(Minimaps.Ashford, Minimaps.LayoutFor("ashford"));
            Assert.AreSame(Minimaps.CityB, Minimaps.LayoutFor("city_b"));
            Assert.AreSame(Minimaps.CityB, Minimaps.LayoutFor(" CITY_B "));
            Assert.AreSame(Minimaps.CityB, Minimaps.LayoutFor("cityb"));
            Assert.AreSame(Minimaps.Ashford, Minimaps.LayoutFor("ashford"));
            Assert.AreSame(Minimaps.Ashford, Minimaps.LayoutFor("caldera"));
            Assert.AreSame(Minimaps.Ashford, Minimaps.LayoutFor(""));
            Assert.AreSame(Minimaps.Ashford, Minimaps.LayoutFor(null));
            Assert.AreSame(Minimaps.Ashford, MinimapFormat.LayoutFor("ashford"));

            // scene mapping: only the two playable street scenes
            Assert.AreSame(Minimaps.Ashford, Minimaps.LayoutForScene("City_Ashford"));
            Assert.AreSame(Minimaps.CityB, Minimaps.LayoutForScene("City_B"));
            Assert.IsNull(Minimaps.LayoutForScene("City_Millport"));
            Assert.IsNull(Minimaps.LayoutForScene(""));
            Assert.IsNull(Minimaps.LayoutForScene(null));

            // Resolve: the scene is the ground truth when its name is known; other scene -> hide; no scene -> city id
            Assert.AreSame(Minimaps.Ashford, MinimapFormat.Resolve("ashford", "City_Ashford"));
            Assert.AreSame(Minimaps.CityB, MinimapFormat.Resolve("city_b", "City_B"));
            Assert.AreSame(Minimaps.CityB, MinimapFormat.Resolve("ashford", "City_B"), "scene wins over stale city id");
            Assert.AreSame(Minimaps.Ashford, MinimapFormat.Resolve("city_b", "City_Ashford"), "scene wins over stale city id");
            Assert.IsNull(MinimapFormat.Resolve("city_b", "City_Millport"), "other scene -> hide");
            Assert.IsNull(MinimapFormat.Resolve("ashford", "Some_Test_Scene"), "other scene -> hide");
            Assert.AreSame(Minimaps.CityB, MinimapFormat.Resolve("city_b", ""), "no scene name -> city id");
            Assert.AreSame(Minimaps.Ashford, MinimapFormat.Resolve("unknown", null), "no scene name -> unknown falls back to Ashford");
        }

        [Test]
        public void Landmarks_IdsLabelsIcons_NonEmptyAndUnique()
        {
            foreach (MinimapLayout l in BothLayouts())
            {
                HashSet<string> ids = new HashSet<string>();
                HashSet<string> labels = new HashSet<string>();
                for (int i = 0; i < l.Landmarks.Count; i++)
                {
                    MinimapLandmark m = l.Landmarks[i];
                    Assert.IsNotNull(m);
                    Assert.IsFalse(string.IsNullOrEmpty(m.Id), l.CityId + " landmark " + i + " id");
                    Assert.IsFalse(string.IsNullOrEmpty(m.Label), m.Id + " label");
                    Assert.IsFalse(string.IsNullOrEmpty(m.FullName), m.Id + " fullName");
                    Assert.IsFalse(string.IsNullOrEmpty(m.Kind), m.Id + " kind");
                    Assert.IsFalse(string.IsNullOrEmpty(m.IconId), m.Id + " iconId");
                    Assert.IsTrue(ids.Add(m.Id), "duplicate id " + m.Id);
                    Assert.IsTrue(labels.Add(m.Label), "duplicate label " + m.Label);
                    Assert.IsTrue(m.Label.Length <= MinimapFormat.LegendMaxLabelChars, m.Id + " label fits a legend chip");
                    Assert.AreEqual(m.Label.Trim(), m.Label, m.Id + " label trimmed");
                    Assert.IsTrue(m.IsStore || m.Kind == "motel_hq", m.Id + " non-store is the Motel HQ");
                }
                Assert.AreSame(l.Landmarks[0], l.Find(l.Landmarks[0].Id), "Find by id");
                Assert.IsNull(l.Find("nope"));
                Assert.IsNull(l.Find(null));
            }
        }

        [Test]
        public void Landmarks_SitInsideWorldBounds()
        {
            foreach (MinimapLayout l in BothLayouts())
            {
                for (int i = 0; i < l.Landmarks.Count; i++)
                {
                    MinimapLandmark m = l.Landmarks[i];
                    Assert.IsTrue(m.WorldX > l.WorldMinX && m.WorldX < l.WorldMaxX, m.Id + " x " + m.WorldX + " inside world X");
                    Assert.IsTrue(m.WorldZ > l.WorldMinZ && m.WorldZ < l.WorldMaxZ, m.Id + " z " + m.WorldZ + " inside world Z");
                }
            }
        }

        [Test]
        public void Landmarks_RealSiteData()
        {
            // SceneWiringBuilder.BuildSites positions + Core/world-label display names + existing icon ids.
            MinimapLayout a = Minimaps.Ashford;
            AssertLandmark(a, "ashford_motel_hq", "Motel HQ", "Motel HQ", "home", 41.6f, 52.0f, false);
            AssertLandmark(a, "ashford_spur", "Rusty Spur", "The Rusty Spur", "bourbon", 21.0f, 16.3f, true);
            AssertLandmark(a, "ashford_diner", "Diner", "Diner", "donuts", 60.0f, 30.0f, true);
            AssertLandmark(a, "ashford_hardware", "Hardware", "Corner Store", "crate", 46.0f, 10.55f, true);
            AssertLandmark(a, "ashford_carwash", "Car Wash", "Car Wash", "gasoline", 76.0f, 23.4f, true);
            AssertLandmark(a, "ashford_grow", "Grow Op", "Back-Room Grow", "grow_tent", 46.3f, 55.3f, true);
            AssertLandmark(a, "ashford_pack_shop", "Pack Shop", "Pack & Card Shop", "packs", 60.0f, 17.6f, true);
            AssertLandmark(a, "ashford_vape_kiosk", "Vape Kiosk", "Vape Kiosk", "pods", 93.2f, 19.2f, true);
            AssertLandmark(a, "ashford_chop_shop", "Chop Shop", "Chop Shop", "parts", 97.0f, 19.0f, true);

            MinimapLayout b = Minimaps.CityB;
            AssertLandmark(b, "cityb_hq", "Motel HQ", "Motel HQ", "home", 72.5f, 52.0f, false);
            AssertLandmark(b, "cityb_bar", "Blue Lantern", "The Blue Lantern", "bourbon", 80.0f, 16.0f, true);
            AssertLandmark(b, "cityb_store", "Hardware", "Corner Store", "crate", 50.0f, 12.1f, true);
            AssertLandmark(b, "cityb_motel", "Motel", "Motel", "room_stash", 90.0f, 48.8f, true);
            AssertLandmark(b, "redmesa_card_room", "Card Room", "Back-Room Card Room", "chips", 63.5f, 19.0f, true);
            AssertLandmark(b, "redmesa_club", "Club", "VIP Lounge", "elixir", 97.4f, 19.2f, true);
            AssertLandmark(b, "redmesa_protection", "Protection", "Protection Racket", "envelopes", 63.5f, 10.6f, true);
            AssertLandmark(b, "redmesa_vape_kiosk", "Vape Kiosk", "Vape Kiosk", "pods", 93.6f, 19.2f, true);
            AssertLandmark(b, "redmesa_chop_shop", "Chop Shop", "Chop Shop", "parts", 63.5f, 14.6f, true);
            // the Ashford business-site ids are not reused in City_B
            for (int i = 0; i < b.Landmarks.Count; i++)
            {
                Assert.AreNotSame(a.Find(b.Landmarks[i].Id), b.Landmarks[i]);
                Assert.IsNull(a.Find(b.Landmarks[i].Id), "City_B id " + b.Landmarks[i].Id + " is not an Ashford id");
            }
        }

        private static void AssertLandmark(MinimapLayout l, string id, string label, string fullName, string icon, float x, float z, bool isStore)
        {
            MinimapLandmark m = l.Find(id);
            Assert.IsNotNull(m, l.CityId + " missing landmark " + id);
            Assert.AreEqual(label, m.Label, id + " label");
            Assert.AreEqual(fullName, m.FullName, id + " fullName");
            Assert.AreEqual(icon, m.IconId, id + " icon");
            Assert.AreEqual(x, m.WorldX, 0.001f, id + " worldX");
            Assert.AreEqual(z, m.WorldZ, 0.001f, id + " worldZ");
            Assert.AreEqual(isStore, m.IsStore, id + " isStore");
        }

        [Test]
        public void Blocks_ValidAndInsideWorldBounds()
        {
            foreach (MinimapLayout l in BothLayouts())
            {
                bool road = false, sidewalk = false, building = false, lot = false;
                for (int i = 0; i < l.Blocks.Count; i++)
                {
                    MinimapBlock b = l.Blocks[i];
                    Assert.IsTrue(Array.IndexOf(ExpectedKinds, b.Kind) >= 0, l.CityId + " block " + i + " kind " + b.Kind);
                    Assert.IsTrue(b.X1 > b.X0 && b.Z1 > b.Z0, l.CityId + " block " + i + " positive size");
                    Assert.IsTrue(b.X0 >= l.WorldMinX && b.X1 <= l.WorldMaxX, l.CityId + " block " + i + " within X bounds");
                    Assert.IsTrue(b.Z0 >= l.WorldMinZ && b.Z1 <= l.WorldMaxZ, l.CityId + " block " + i + " within Z bounds");
                    if (b.Kind == "road") road = true;
                    if (b.Kind == "sidewalk") sidewalk = true;
                    if (b.Kind == "building") building = true;
                    if (b.Kind == "lot") lot = true;
                }
                Assert.IsTrue(road && sidewalk && building && lot, l.CityId + " has roads, sidewalks, buildings and lots");
                // Main Street is 0..120 x 24..36 in both greybox builders, and it is the first road block
                MinimapBlock main = l.Blocks.Find(b => b.Kind == "road" && b.X0 == 0f && b.X1 == 120f);
                Assert.IsNotNull(main, l.CityId + " Main Street road block");
                Assert.AreEqual(24f, main.Z0, 0.001f);
                Assert.AreEqual(36f, main.Z1, 0.001f);
                // blocks are painted bottom-up: every lot/road/sidewalk precedes every building
                int lastGround = -1, firstBuilding = int.MaxValue;
                for (int i = 0; i < l.Blocks.Count; i++)
                {
                    if (l.Blocks[i].Kind == "building") { if (i < firstBuilding) firstBuilding = i; }
                    else if (i > lastGround) lastGround = i;
                }
                Assert.IsTrue(lastGround < firstBuilding, l.CityId + " ground blocks painted before buildings");
            }
            // Ashford landmarks' key geometry
            Assert.IsNotNull(Minimaps.Ashford.Blocks.Find(b => b.Kind == "building" && b.X0 == 6f && b.X1 == 30f && b.Z0 == 2f && b.Z1 == 22f), "Rusty Spur footprint 6..30 x 2..22");
            Assert.IsNotNull(Minimaps.Ashford.Blocks.Find(b => b.Kind == "building" && b.X0 == 34f && b.X1 == 58f && b.Z0 == 4f && b.Z1 == 22f), "Hardware footprint 34..58 x 4..22");
            Assert.IsNotNull(Minimaps.Ashford.Blocks.Find(b => b.Kind == "building" && b.X0 == 62f && b.X1 == 90f && b.Z0 == 8f && b.Z1 == 22f), "Car wash footprint 62..90 x 8..22");
            Assert.IsNotNull(Minimaps.CityB.Blocks.Find(b => b.Kind == "building" && b.X0 == 38f && b.X1 == 62f && b.Z0 == 4f && b.Z1 == 22f), "City_B Hardware footprint 38..62 x 4..22");
            Assert.IsNotNull(Minimaps.CityB.Blocks.Find(b => b.Kind == "building" && b.X0 == 66f && b.X1 == 90f && b.Z0 == 2f && b.Z1 == 22f), "City_B Blue Lantern footprint 66..90 x 2..22");
        }

        private static string FindIconsDir()
        {
            List<string> starts = new List<string> { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < starts.Count; s++)
            {
                DirectoryInfo dir = null;
                try { dir = new DirectoryInfo(starts[s]); } catch (Exception) { dir = null; }
                for (int up = 0; up < 10 && dir != null; up++, dir = dir.Parent)
                {
                    string a = Path.Combine(dir.FullName, "Assets", "_Project", "Resources", "UI", "Icons");
                    if (Directory.Exists(a)) return a;
                    string b = Path.Combine(dir.FullName, "game", "Assets", "_Project", "Resources", "UI", "Icons");
                    if (Directory.Exists(b)) return b;
                }
            }
            return null;
        }

        [Test]
        public void Icons_AllExistOnDisk()
        {
            string icons = FindIconsDir();
            Assert.IsNotNull(icons, "Resources/UI/Icons folder found from the test working directory");
            int pngCount = Directory.GetFiles(icons, "ui_icon_*.png").Length;
            Assert.IsTrue(pngCount >= 50, "expected the full icon set, found " + pngCount);
            foreach (MinimapLayout l in BothLayouts())
            {
                for (int i = 0; i < l.Landmarks.Count; i++)
                {
                    MinimapLandmark m = l.Landmarks[i];
                    string file = Path.Combine(icons, IconSpritesFile(m.IconId));
                    Assert.IsTrue(File.Exists(file), m.Id + " icon missing on disk: ui_icon_" + m.IconId + ".png");
                }
            }
        }

        private static string IconSpritesFile(string iconId)
        {
            // mirrors IconSprites.FilePrefix ("ui_icon_") without depending on UL.UI
            return "ui_icon_" + iconId + ".png";
        }

        [Test]
        public void Project_CornersCentreAspectAndClamp()
        {
            MinimapLayout a = Minimaps.Ashford;
            const float w = 198f, h = 118f, pad = 12f;
            // inner 174 x 94, world 120 x 60 -> scale 1.45, used 174 x 87, centred: oy = 12 + 3.5 = 15.5
            MinimapPoint tl = a.Project(0f, 0f, w, h, pad);
            Assert.AreEqual(12f, tl.X, 0.01f, "min X -> left pad");
            Assert.AreEqual(15.5f, tl.Y, 0.01f, "min Z -> top of the centred 87 px band");
            MinimapPoint br = a.Project(120f, 60f, w, h, pad);
            Assert.AreEqual(186f, br.X, 0.01f, "max X -> right pad");
            Assert.AreEqual(102.5f, br.Y, 0.01f, "max Z -> bottom");
            MinimapPoint c = a.Project(60f, 30f, w, h, pad);
            Assert.AreEqual(99f, c.X, 0.01f, "centre X");
            Assert.AreEqual(59f, c.Y, 0.01f, "centre Y");
            // +Z is DOWN (south): a larger Z projects lower on the map
            Assert.IsTrue(a.Project(60f, 40f, w, h, pad).Y > c.Y, "+Z projects downward");
            Assert.IsTrue(a.Project(70f, 30f, w, h, pad).X > c.X, "+X projects to the right");
            // uniform aspect: 120 m in X -> 174 px and 60 m in Z -> 87 px (same 1.45 px/m scale, 2:1 world kept)
            Assert.AreEqual(174f, a.Project(120f, 30f, w, h, pad).X - tl.X, 0.05f, "X span px");
            Assert.AreEqual(87f, a.Project(0f, 60f, w, h, pad).Y - tl.Y, 0.05f, "Z span px");
            Assert.AreEqual(87f, a.Project(60f, 30f, w, h, pad).X - tl.X, 0.05f, "60 m in X -> 87 px");
            Assert.AreEqual(43.5f, a.Project(0f, 30f, w, h, pad).Y - tl.Y, 0.05f, "30 m in Z -> 43.5 px");
            // clamped outside the world
            MinimapPoint neg = a.Project(-50f, -50f, w, h, pad);
            Assert.AreEqual(tl.X, neg.X, 0.01f); Assert.AreEqual(tl.Y, neg.Y, 0.01f);
            MinimapPoint far = a.Project(500f, 400f, w, h, pad);
            Assert.AreEqual(br.X, far.X, 0.01f); Assert.AreEqual(br.Y, far.Y, 0.01f);
            // static helper == instance; Dot returns the point; null layout -> top-left pad corner
            MinimapPoint viaStatic = MinimapFormat.Project(a, 46f, 10.55f, w, h, pad);
            MinimapPoint viaInstance = a.Project(46f, 10.55f, w, h, pad);
            Assert.AreEqual(viaInstance.X, viaStatic.X, 0.0001f);
            Assert.AreEqual(viaInstance.Y, viaStatic.Y, 0.0001f);
            Assert.AreEqual(3f, MinimapFormat.Dot(3f, 4f).X, 0f);
            Assert.AreEqual(4f, MinimapFormat.Dot(3f, 4f).Y, 0f);
            MinimapPoint nullL = MinimapFormat.Project(null, 10f, 10f, w, h, pad);
            Assert.AreEqual(pad, nullL.X, 0f);
            // City_B uses the same 120 x 60 world box (same figure)
            Assert.AreEqual(12f, Minimaps.CityB.Project(0f, 0f, w, h, pad).X, 0.01f);
            Assert.AreEqual(186f, Minimaps.CityB.Project(120f, 60f, w, h, pad).X, 0.01f);
        }

        [Test]
        public void ProjectBlock_RectInOrder()
        {
            MinimapLayout a = Minimaps.Ashford;
            MinimapBlock spur = a.Blocks.Find(b => b.Kind == "building" && b.X0 == 6f && b.Z1 == 22f && b.Z0 == 2f);
            Assert.IsNotNull(spur);
            float x0, y0, x1, y1;
            a.ProjectBlock(spur, 198f, 118f, 12f, out x0, out y0, out x1, out y1);
            Assert.IsTrue(x1 - x0 > 30f, "spur block ~35 px wide");
            Assert.IsTrue(y1 - y0 > 25f, "spur block ~29 px deep");
            Assert.IsTrue(x0 >= 12f && x1 <= 186f && y0 >= 12f && y1 <= 106f, "block inside the padded map");
            Assert.IsTrue(x1 > x0 && y1 > y0, "projected rect normalised");
            // a block corner == the projection of its corner
            MinimapPoint p = a.Project(spur.X0, spur.Z0, 198f, 118f, 12f);
            Assert.AreEqual(p.X, x0, 0.001f);
            Assert.AreEqual(p.Y, y0, 0.001f);
            float zx0, zy0, zx1, zy1;
            a.ProjectBlock(null, 198f, 118f, 12f, out zx0, out zy0, out zx1, out zy1);
            Assert.AreEqual(0f, zx0 + zy0 + zx1 + zy1, 0f, "null block -> zeros");
        }

        [Test]
        public void PlayerPoint_ClampsInsidePadBox()
        {
            MinimapLayout a = Minimaps.Ashford;
            const float w = 198f, h = 118f;
            MinimapPoint inside = MinimapFormat.PlayerPoint(a, 46f, 10.55f, w, h);
            MinimapPoint proj = a.Project(46f, 10.55f, w, h, MinimapFormat.MapPad);
            Assert.AreEqual(proj.X, inside.X, 0.001f, "in-bounds player maps to the same projected point");
            Assert.AreEqual(proj.Y, inside.Y, 0.001f);
            MinimapPoint lo = MinimapFormat.PlayerPoint(a, -20f, -20f, w, h);
            // the shared projection clamps to MapPad (12, the stricter bound) and PlayerPoint clamps to PlayerPad (10)
            Assert.AreEqual(MinimapFormat.MapPad, lo.X, 0.001f, "clamped to the map pad (left)");
            Assert.AreEqual(15.5f, lo.Y, 0.001f, "clamped to the top of the projected world band");
            Assert.IsTrue(lo.X >= MinimapFormat.PlayerPad && lo.Y >= MinimapFormat.PlayerPad, "inside the player pad box");
            MinimapPoint hi = MinimapFormat.PlayerPoint(a, 999f, 999f, w, h);
            Assert.AreEqual(w - MinimapFormat.MapPad, hi.X, 0.001f, "clamped to the map pad (right)");
            Assert.IsTrue(hi.Y <= h - MinimapFormat.MapPad + 0.001f, "clamped inside (bottom)");
            Assert.IsTrue(hi.X <= w && hi.Y <= h, "player dot never leaves the map");
            MinimapPoint nul = MinimapFormat.PlayerPoint(null, 10f, 10f, w, h);
            Assert.AreEqual(99f, nul.X, 0.001f, "null layout -> map centre");
            Assert.AreEqual(59f, nul.Y, 0.001f);
        }

        [Test]
        public void HeadingDegrees_CardinalsAndWrap()
        {
            Assert.AreEqual(180f, MinimapFormat.HeadingDegrees(0f), 0.001f, "yaw 0 (+Z south) -> tick points down");
            Assert.AreEqual(270f, MinimapFormat.HeadingDegrees(90f), 0.001f, "yaw 90 (+X east) -> tick points right");
            Assert.AreEqual(0f, MinimapFormat.HeadingDegrees(180f), 0.001f, "yaw 180 (-Z north) -> tick points up");
            Assert.AreEqual(90f, MinimapFormat.HeadingDegrees(270f), 0.001f, "yaw 270 (-X west) -> tick points left");
            Assert.AreEqual(180f, MinimapFormat.HeadingDegrees(360f), 0.001f, "wrap 360");
            Assert.AreEqual(90f, MinimapFormat.HeadingDegrees(-90f), 0.001f, "negative yaw wraps");
            Assert.AreEqual(270f, MinimapFormat.HeadingDegrees(450f), 0.001f, "wrap > 360");
            Assert.AreEqual(202.5f, MinimapFormat.HeadingDegrees(22.5f), 0.001f);
            MinimapPoint down = MinimapFormat.FacingVector(0f);
            Assert.AreEqual(0f, down.X, 0.001f); Assert.AreEqual(1f, down.Y, 0.001f);
            MinimapPoint east = MinimapFormat.FacingVector(90f);
            Assert.AreEqual(1f, east.X, 0.001f); Assert.AreEqual(0f, east.Y, 0.001f);
            MinimapPoint north = MinimapFormat.FacingVector(180f);
            Assert.AreEqual(0f, north.X, 0.001f); Assert.AreEqual(-1f, north.Y, 0.001f);
        }

        [Test]
        public void PlaceMarkers_InsideMapSeparatedAndDeterministic()
        {
            const float w = 198f, h = 118f;
            foreach (MinimapLayout l in BothLayouts())
            {
                List<MinimapPoint> pts = MinimapFormat.PlaceMarkers(l, w, h);
                Assert.AreEqual(l.Landmarks.Count, pts.Count, l.CityId + " one marker per landmark");
                for (int i = 0; i < pts.Count; i++)
                {
                    Assert.IsTrue(pts[i].X >= MinimapFormat.MapPad - 0.01f && pts[i].X <= w - MinimapFormat.MapPad + 0.01f, l.CityId + " marker " + i + " X inside pad box");
                    Assert.IsTrue(pts[i].Y >= MinimapFormat.MapPad - 0.01f && pts[i].Y <= h - MinimapFormat.MapPad + 0.01f, l.CityId + " marker " + i + " Y inside pad box");
                    float x0, y0, x1, y1;
                    l.ProjectBlock(new MinimapBlock("lot", 0f, 0f, 120f, 60f), w, h, MinimapFormat.MapPad, out x0, out y0, out x1, out y1);
                    Assert.IsTrue(pts[i].X >= x0 && pts[i].X <= x1 && pts[i].Y >= y0 && pts[i].Y <= y1, l.CityId + " marker " + i + " inside the projected world");
                }
                for (int i = 0; i < pts.Count; i++)
                    for (int j = i + 1; j < pts.Count; j++)
                        Assert.IsTrue(MinimapFormat.Distance(pts[i], pts[j]) >= MinimapFormat.MarkerMinSeparation - 0.05f,
                            l.CityId + " markers " + i + "/" + j + " separated: " + MinimapFormat.Distance(pts[i], pts[j]).ToString("0.00"));
                List<MinimapPoint> again = MinimapFormat.PlaceMarkers(l, w, h);
                for (int i = 0; i < pts.Count; i++)
                {
                    Assert.AreEqual(pts[i].X, again[i].X, 0.0001f, "deterministic X");
                    Assert.AreEqual(pts[i].Y, again[i].Y, 0.0001f, "deterministic Y");
                }
                // a marker whose true spot collides with nobody stays exactly at its projected point
                for (int i = 0; i < l.Landmarks.Count; i++)
                {
                    MinimapLandmark lm = l.Landmarks[i];
                    if (lm.Id != "ashford_spur" && lm.Id != "cityb_store") continue;
                    MinimapPoint proj = l.Project(lm.WorldX, lm.WorldZ, w, h, MinimapFormat.MapPad);
                    Assert.AreEqual(proj.X, pts[i].X, 0.001f, lm.Id + " not nudged");
                    Assert.AreEqual(proj.Y, pts[i].Y, 0.001f, lm.Id + " not nudged");
                }
            }
            Assert.AreEqual(0, MinimapFormat.PlaceMarkers(null, w, h).Count);
        }

        [Test]
        public void LegendChips_FitsTwoRowsAndOverflows()
        {
            MinimapLegendPlan a = MinimapFormat.LegendChips(Minimaps.Ashford, 2);
            Assert.IsTrue(a.RowsUsed <= 2, "Ashford legend uses at most 2 rows");
            Assert.AreEqual(6, a.Chips.Count, "Ashford legend chips");
            Assert.AreEqual(3, a.Overflow, "Ashford overflow +3");
            Assert.AreEqual("+3", a.OverflowText);
            for (int i = 0; i < a.Chips.Count; i++)
            {
                MinimapLegendChip c = a.Chips[i];
                Assert.IsTrue(c.Row >= 0 && c.Row < 2, "chip row");
                Assert.IsTrue(c.X >= 0f && c.X + c.Width <= MinimapFormat.LegendWidth - MinimapFormat.LegendOverflowWidth + 0.01f, "chip " + c.Label + " inside the reserved row budget");
                Assert.IsTrue(c.X + c.Width <= a.OverflowX - 0.5f, "chip " + c.Label + " clear of the +N text");
                Assert.AreEqual(Minimaps.Ashford.Landmarks[i].Id, c.Id, "layout order kept");
                Assert.AreEqual(Minimaps.Ashford.Landmarks[i].IconId, c.IconId, "legend icon matches the marker icon");
                Assert.AreEqual(Minimaps.Ashford.Landmarks[i].IsStore, c.IsStore);
                if (i > 0 && a.Chips[i - 1].Row == c.Row)
                    Assert.IsTrue(c.X >= a.Chips[i - 1].X + a.Chips[i - 1].Width, "no chip overlap on a row");
            }
            Assert.AreEqual(a.RowsUsed - 1, a.OverflowRow, "+N sits on the last used row");

            MinimapLegendPlan b = MinimapFormat.LegendChips(Minimaps.CityB, 2);
            Assert.AreEqual(5, b.Chips.Count, "City_B legend chips");
            Assert.AreEqual(4, b.Overflow, "City_B overflow +4");
            Assert.AreEqual("Blue Lantern", b.Chips[1].Label, "longest City_B label kept whole");

            // abundant rows -> everything fits, no overflow
            MinimapLegendPlan all = MinimapFormat.LegendChips(Minimaps.Ashford, 6);
            Assert.AreEqual(9, all.Chips.Count);
            Assert.AreEqual(0, all.Overflow);
            Assert.AreEqual("", all.OverflowText);
            // single row shows fewer
            MinimapLegendPlan one = MinimapFormat.LegendChips(Minimaps.Ashford, 1);
            Assert.IsTrue(one.Chips.Count >= 2 && one.Chips.Count <= 4, "one row of chips");
            Assert.AreEqual(9, one.Chips.Count + one.Overflow, "chips + overflow == landmarks");
            for (int i = 0; i < one.Chips.Count; i++) Assert.AreEqual(0, one.Chips[i].Row);
            // empty inputs
            Assert.AreEqual(0, MinimapFormat.LegendChips(null, 2).Chips.Count);
            Assert.AreEqual(0, MinimapFormat.LegendChips(Minimaps.Ashford, 0).Chips.Count);
            Assert.AreEqual(0, MinimapFormat.LegendChips(new MinimapLayout(), 2).Chips.Count);
            // label clip
            Assert.AreEqual("Hardware", MinimapFormat.ClipLabel("  Hardware "));
            string longLabel = "A very long landmark name that never fits";
            string clipped = MinimapFormat.ClipLabel(longLabel);
            Assert.AreEqual(MinimapFormat.LegendMaxLabelChars, clipped.Length);
            Assert.IsTrue(clipped.EndsWith("\u2026"), "clipped with an ellipsis");
        }

        [Test]
        public void TextHelpers_CityCountAndGlyph()
        {
            Assert.AreEqual("ASHFORD", MinimapFormat.CityLabelText(Minimaps.Ashford));
            Assert.AreEqual("RED MESA", MinimapFormat.CityLabelText(Minimaps.CityB));
            Assert.AreEqual("", MinimapFormat.CityLabelText(null));
            Assert.AreEqual("9 places \u00B7 8 stores", MinimapFormat.CountLine(Minimaps.Ashford));
            Assert.AreEqual("9 places \u00B7 8 stores", MinimapFormat.CountLine(Minimaps.CityB));
            Assert.AreEqual("1 place \u00B7 1 store", MinimapFormat.CountLine(1, 1));
            Assert.AreEqual("2 places \u00B7 1 store", MinimapFormat.CountLine(2, 1));
            Assert.AreEqual("1 place", MinimapFormat.CountLine(1, 0));
            Assert.AreEqual("No places", MinimapFormat.CountLine(0, 0));
            Assert.AreEqual("", MinimapFormat.CountLine((MinimapLayout)null));
            Assert.AreEqual("+3", MinimapFormat.OverflowText(3));
            Assert.AreEqual("", MinimapFormat.OverflowText(0));
            Assert.AreEqual("", MinimapFormat.OverflowText(-1));
            Assert.AreEqual("H", MinimapFormat.FallbackGlyph("Hardware"));
            Assert.AreEqual("B", MinimapFormat.FallbackGlyph(" blue lantern"));
            Assert.AreEqual("?", MinimapFormat.FallbackGlyph(""));
            Assert.AreEqual("?", MinimapFormat.FallbackGlyph(null));
        }

        [Test]
        public void PaletteTokens_AndBlockStyles()
        {
            Assert.AreEqual("road", MinimapFormat.KindRoad);
            Assert.AreEqual("sidewalk", MinimapFormat.KindSidewalk);
            Assert.AreEqual("building", MinimapFormat.KindBuilding);
            Assert.AreEqual("lot", MinimapFormat.KindLot);
            Assert.AreEqual("grass", MinimapFormat.KindGrass);
            Assert.AreEqual("#2A2622", MinimapFormat.BlockColor("road"));
            Assert.AreEqual("#3A322C", MinimapFormat.BlockColor("sidewalk"));
            Assert.AreEqual("#4A3F35", MinimapFormat.BlockColor("building"));
            Assert.AreEqual("#1C1815", MinimapFormat.BlockColor("lot"));
            Assert.AreEqual("#1C1815", MinimapFormat.BlockColor("unknown"));
            Assert.AreEqual(0.6f, MinimapFormat.BlockAlpha("sidewalk"), 0.001f);
            Assert.AreEqual(0.95f, MinimapFormat.BlockAlpha("building"), 0.001f);
            Assert.AreEqual(1f, MinimapFormat.BlockAlpha("road"), 0.001f);
            Assert.AreEqual(1f, MinimapFormat.BlockAlpha("lot"), 0.001f);
            Assert.AreEqual("#FFD27A", MinimapFormat.ColorStore);
            Assert.AreEqual("#BEC8D8", MinimapFormat.ColorOther);
            Assert.AreEqual("#0F0D0C", MinimapFormat.ColorMapBack);
            Assert.AreEqual("#14110F", MinimapFormat.ColorPanel);
            Assert.AreEqual("#3A322C", MinimapFormat.ColorOutline);
            Assert.AreEqual(12f, MinimapFormat.MapPad, 0f);
            Assert.AreEqual(20f, MinimapFormat.MarkerSize, 0f);
            Assert.AreEqual(20f, MinimapFormat.MarkerMinSeparation, 0f);
            Assert.AreEqual(2, MinimapFormat.LegendRowsDefault);
            Assert.AreEqual(198f, MinimapFormat.LegendWidth, 0f);
            Assert.AreEqual(5.3f * 5f, MinimapFormat.EstimateTextWidth("Diner"), 0.001f);
            Assert.AreEqual(0f, MinimapFormat.EstimateTextWidth(null), 0f);
        }
    }
}
#endif
