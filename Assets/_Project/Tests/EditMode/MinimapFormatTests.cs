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
    /// <summary>Pure tests for MinimapFormat / Minimaps (HUD minimap layout, readable palette, road dashes + labels, projection, markers, legend, copy).</summary>
    [TestFixture]
    public class MinimapFormatTests
    {
        private const float MapW = 352f;   // MinimapHudUI.MapWidth
        private const float MapH = 190f;   // MinimapHudUI.MapHeight
        private const float Pad = MinimapFormat.MapPad;   // 14

        private static readonly string[] ExpectedKinds = { "grass", "lot", "road", "sidewalk", "alley", "kiosk", "building" };

        private static IEnumerable<MinimapLayout> BothLayouts()
        {
            yield return Minimaps.Ashford;
            yield return Minimaps.CityB;
        }

        private static float Luminance(string hex)
        {
            int r = Convert.ToInt32(hex.Substring(1, 2), 16);
            int g = Convert.ToInt32(hex.Substring(3, 2), 16);
            int b = Convert.ToInt32(hex.Substring(5, 2), 16);
            return (0.2126f * r + 0.7152f * g + 0.0722f * b) / 255f;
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
                Assert.AreEqual(MinimapFormat.KindGrass, l.Blocks[0].Kind, l.CityId + " first block is the ground fill");
                Assert.AreEqual(0f, l.Blocks[0].X0, 0.001f);
                Assert.AreEqual(120f, l.Blocks[0].X1, 0.001f);
                // readable road labels on the main street (+ lanes in Ashford)
                Assert.IsTrue(l.Blocks.Exists(b => b.Kind == MinimapFormat.KindRoad && b.Label == "MAIN ST"), l.CityId + " MAIN ST road label");
            }
            Assert.IsTrue(Minimaps.Ashford.Blocks.Exists(b => b.Kind == MinimapFormat.KindRoad && b.Label == "LANE A"), "Ashford LANE A label");
            Assert.IsTrue(Minimaps.Ashford.Blocks.Exists(b => b.Kind == MinimapFormat.KindRoad && b.Label == "LANE B"), "Ashford LANE B label");
            Assert.IsTrue(Minimaps.Ashford.Blocks.Count > Minimaps.CityB.Blocks.Count, "Ashford has the house-district rows");
            Assert.AreEqual(22, Minimaps.Ashford.Blocks.Count, "Ashford 22 blocks (21 + ground fill)");
            Assert.AreEqual(13, Minimaps.CityB.Blocks.Count, "Red Mesa 13 blocks (12 + ground fill)");

            // LayoutFor: ashford + red mesa city id; unknown / null -> Ashford fallback (documented)
            Assert.AreSame(Minimaps.Ashford, Minimaps.LayoutFor("ashford"));
            Assert.AreSame(Minimaps.CityB, Minimaps.LayoutFor("city_b"));
            Assert.AreSame(Minimaps.CityB, Minimaps.LayoutFor(" CITY_B "));
            Assert.AreSame(Minimaps.CityB, Minimaps.LayoutFor("cityb"));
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
            string[] cats = { MinimapFormat.CatBar, MinimapFormat.CatFood, MinimapFormat.CatRetail, MinimapFormat.CatMotel };
            foreach (MinimapLayout l in BothLayouts())
            {
                HashSet<string> ids = new HashSet<string>();
                HashSet<string> labels = new HashSet<string>();
                HashSet<string> usedCats = new HashSet<string>();
                for (int i = 0; i < l.Landmarks.Count; i++)
                {
                    MinimapLandmark m = l.Landmarks[i];
                    Assert.IsNotNull(m);
                    Assert.IsFalse(string.IsNullOrEmpty(m.Id), l.CityId + " landmark " + i + " id");
                    Assert.IsFalse(string.IsNullOrEmpty(m.Label), m.Id + " label");
                    Assert.IsFalse(string.IsNullOrEmpty(m.FullName), m.Id + " fullName");
                    Assert.IsFalse(string.IsNullOrEmpty(m.Kind), m.Id + " kind");
                    Assert.IsFalse(string.IsNullOrEmpty(m.IconId), m.Id + " iconId");
                    Assert.IsTrue(Array.IndexOf(cats, m.Category) >= 0, m.Id + " category '" + m.Category + "' is one of bar/food/retail/motel");
                    usedCats.Add(m.Category);
                    Assert.IsTrue(ids.Add(m.Id), "duplicate id " + m.Id);
                    Assert.IsTrue(labels.Add(m.Label), "duplicate label " + m.Label);
                    Assert.IsTrue(m.Label.Length <= MinimapFormat.LegendMaxLabelChars, m.Id + " label fits a legend chip");
                    Assert.AreEqual(m.Label.Trim(), m.Label, m.Id + " label trimmed");
                    Assert.IsTrue(m.IsStore || m.Kind == "motel_hq", m.Id + " non-store is the Motel HQ");
                }
                // colour-coded categories in use (retail + motel always; bar; food in Ashford)
                Assert.IsTrue(usedCats.Contains(MinimapFormat.CatRetail) && usedCats.Contains(MinimapFormat.CatMotel) && usedCats.Contains(MinimapFormat.CatBar), l.CityId + " has retail, motel and bar markers");
                Assert.AreSame(l.Landmarks[0], l.Find(l.Landmarks[0].Id), "Find by id");
                Assert.IsNull(l.Find("nope"));
                Assert.IsNull(l.Find(null));
            }
            HashSet<string> ashCats = new HashSet<string>();
            foreach (MinimapLandmark m in Minimaps.Ashford.Landmarks) ashCats.Add(m.Category);
            Assert.IsTrue(ashCats.Contains(MinimapFormat.CatFood), "Ashford has a food category (Diner)");
            // derived categories when the ctor gets none
            Assert.AreEqual(MinimapFormat.CatBar, new MinimapLandmark("x", "X", "X", "bar", "bourbon", 1f, 1f, true).Category, "kind bar -> CatBar");
            Assert.AreEqual(MinimapFormat.CatFood, new MinimapLandmark("x", "X", "X", "diner", "donuts", 1f, 1f, true).Category, "kind diner -> CatFood");
            Assert.AreEqual(MinimapFormat.CatMotel, new MinimapLandmark("x", "X", "X", "motel", "home", 1f, 1f, true).Category, "kind motel -> CatMotel");
            Assert.AreEqual(MinimapFormat.CatMotel, new MinimapLandmark("x", "X", "X", "motel_hq", "home", 1f, 1f, false).Category, "kind motel_hq -> CatMotel");
            Assert.AreEqual(MinimapFormat.CatRetail, new MinimapLandmark("x", "X", "X", "store", "crate", 1f, 1f, true).Category, "kind store -> CatRetail");
            Assert.AreEqual(MinimapFormat.CatRetail, MinimapFormat.CategoryFor("garage"), "unknown kind -> CatRetail");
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
            // SceneWiringBuilder.BuildSites positions + Core/world-label display names + existing icon ids + categories.
            MinimapLayout a = Minimaps.Ashford;
            AssertLandmark(a, "ashford_motel_hq", "Motel HQ", "Motel HQ", "home", 41.6f, 52.0f, false, MinimapFormat.CatMotel);
            AssertLandmark(a, "ashford_spur", "Rusty Spur", "The Rusty Spur", "bourbon", 21.0f, 16.3f, true, MinimapFormat.CatBar);
            AssertLandmark(a, "ashford_diner", "Diner", "Diner", "donuts", 60.0f, 30.0f, true, MinimapFormat.CatFood);
            AssertLandmark(a, "ashford_hardware", "Hardware", "Corner Store", "crate", 46.0f, 10.55f, true, MinimapFormat.CatRetail);
            AssertLandmark(a, "ashford_carwash", "Car Wash", "Car Wash", "gasoline", 76.0f, 23.4f, true, MinimapFormat.CatRetail);
            AssertLandmark(a, "ashford_grow", "Grow Op", "Back-Room Grow", "grow_tent", 46.3f, 55.3f, true, MinimapFormat.CatRetail);
            AssertLandmark(a, "ashford_pack_shop", "Pack Shop", "Pack & Card Shop", "packs", 60.0f, 17.6f, true, MinimapFormat.CatRetail);
            AssertLandmark(a, "ashford_vape_kiosk", "Vape Kiosk", "Vape Kiosk", "pods", 93.2f, 19.2f, true, MinimapFormat.CatRetail);
            AssertLandmark(a, "ashford_chop_shop", "Chop Shop", "Chop Shop", "parts", 97.0f, 19.0f, true, MinimapFormat.CatRetail);

            MinimapLayout b = Minimaps.CityB;
            AssertLandmark(b, "cityb_hq", "Motel HQ", "Motel HQ", "home", 72.5f, 52.0f, false, MinimapFormat.CatMotel);
            AssertLandmark(b, "cityb_bar", "Blue Lantern", "The Blue Lantern", "bourbon", 80.0f, 16.0f, true, MinimapFormat.CatBar);
            AssertLandmark(b, "cityb_store", "Hardware", "Corner Store", "crate", 50.0f, 12.1f, true, MinimapFormat.CatRetail);
            AssertLandmark(b, "cityb_motel", "Motel", "Motel", "room_stash", 90.0f, 48.8f, true, MinimapFormat.CatMotel);
            AssertLandmark(b, "redmesa_card_room", "Card Room", "Back-Room Card Room", "chips", 63.5f, 19.0f, true, MinimapFormat.CatRetail);
            AssertLandmark(b, "redmesa_club", "Club", "VIP Lounge", "elixir", 97.4f, 19.2f, true, MinimapFormat.CatRetail);
            AssertLandmark(b, "redmesa_protection", "Protection", "Protection Racket", "envelopes", 63.5f, 10.6f, true, MinimapFormat.CatRetail);
            AssertLandmark(b, "redmesa_vape_kiosk", "Vape Kiosk", "Vape Kiosk", "pods", 93.6f, 19.2f, true, MinimapFormat.CatRetail);
            AssertLandmark(b, "redmesa_chop_shop", "Chop Shop", "Chop Shop", "parts", 63.5f, 14.6f, true, MinimapFormat.CatRetail);
            // the Ashford business-site ids are not reused in City_B
            for (int i = 0; i < b.Landmarks.Count; i++)
            {
                Assert.AreNotSame(a.Find(b.Landmarks[i].Id), b.Landmarks[i]);
                Assert.IsNull(a.Find(b.Landmarks[i].Id), "City_B id " + b.Landmarks[i].Id + " is not an Ashford id");
            }
        }

        private static void AssertLandmark(MinimapLayout l, string id, string label, string fullName, string icon, float x, float z, bool isStore, string category)
        {
            MinimapLandmark m = l.Find(id);
            Assert.IsNotNull(m, l.CityId + " missing landmark " + id);
            Assert.AreEqual(label, m.Label, id + " label");
            Assert.AreEqual(fullName, m.FullName, id + " fullName");
            Assert.AreEqual(icon, m.IconId, id + " icon");
            Assert.AreEqual(x, m.WorldX, 0.001f, id + " worldX");
            Assert.AreEqual(z, m.WorldZ, 0.001f, id + " worldZ");
            Assert.AreEqual(isStore, m.IsStore, id + " isStore");
            Assert.AreEqual(category, m.Category, id + " category");
        }

        [Test]
        public void Blocks_ValidAndInsideWorldBounds()
        {
            foreach (MinimapLayout l in BothLayouts())
            {
                bool grass = false, lot = false, road = false, sidewalk = false, alley = false, kiosk = false, building = false;
                for (int i = 0; i < l.Blocks.Count; i++)
                {
                    MinimapBlock b = l.Blocks[i];
                    Assert.IsTrue(Array.IndexOf(ExpectedKinds, b.Kind) >= 0, l.CityId + " block " + i + " kind " + b.Kind);
                    Assert.IsTrue(b.X1 > b.X0 && b.Z1 > b.Z0, l.CityId + " block " + i + " positive size");
                    Assert.IsTrue(b.X0 >= l.WorldMinX && b.X1 <= l.WorldMaxX, l.CityId + " block " + i + " within X bounds");
                    Assert.IsTrue(b.Z0 >= l.WorldMinZ && b.Z1 <= l.WorldMaxZ, l.CityId + " block " + i + " within Z bounds");
                    if (b.Kind == "grass") grass = true;
                    if (b.Kind == "lot") lot = true;
                    if (b.Kind == "road") road = true;
                    if (b.Kind == "sidewalk") sidewalk = true;
                    if (b.Kind == "alley") alley = true;
                    if (b.Kind == "kiosk") kiosk = true;
                    if (b.Kind == "building") building = true;
                    if (b.Kind == "road") Assert.IsFalse(string.IsNullOrEmpty(b.Label), l.CityId + " road block " + i + " carries a short label");
                    else Assert.AreEqual("", b.Label, l.CityId + " non-road block " + i + " has no label");
                    if (b.Label.Length > 0) Assert.IsTrue(b.Label.Length <= 8, "road label '" + b.Label + "' stays short");
                }
                Assert.IsTrue(grass && lot && road && sidewalk && alley && building, l.CityId + " has ground, lots, roads, sidewalks, alleys and buildings");
                // Main Street is 0..120 x 24..36 in both greybox builders, labelled MAIN ST
                MinimapBlock main = l.Blocks.Find(b => b.Kind == "road" && b.X0 == 0f && b.X1 == 120f);
                Assert.IsNotNull(main, l.CityId + " Main Street road block");
                Assert.AreEqual(24f, main.Z0, 0.001f);
                Assert.AreEqual(36f, main.Z1, 0.001f);
                Assert.AreEqual("MAIN ST", main.Label, l.CityId + " Main Street label");
                // paint order: the ground fill is first; kiosks come before buildings; every non-building before every building
                int firstBuilding = int.MaxValue, lastNonBuilding = -1, firstKiosk = int.MaxValue, lastNonKiosk = -1;
                for (int i = 0; i < l.Blocks.Count; i++)
                {
                    string k = l.Blocks[i].Kind;
                    if (k == "building") { if (i < firstBuilding) firstBuilding = i; } else if (i > lastNonBuilding) lastNonBuilding = i;
                    if (k == "kiosk") { if (i < firstKiosk) firstKiosk = i; if (i > lastNonKiosk) lastNonKiosk = i; }
                }
                Assert.IsTrue(lastNonBuilding < firstBuilding, l.CityId + " non-building blocks painted before buildings");
                if (kiosk) Assert.IsTrue(lastNonKiosk < firstKiosk + 100 && firstKiosk < firstBuilding, l.CityId + " kiosks before buildings");
                Assert.IsTrue(l.Blocks.FindIndex(b => b.Kind == "grass") == 0, l.CityId + " ground fill painted first");
            }
            Assert.IsTrue(Minimaps.Ashford.Blocks.FindAll(b => b.Kind == "kiosk").Count == 3, "Ashford 3 kiosks (pack / vape / chop)");
            Assert.IsNotNull(Minimaps.Ashford.Blocks.Find(b => b.Kind == "alley" && b.X0 == 30f && b.X1 == 34f), "Ashford alley 30..34");
            Assert.IsNotNull(Minimaps.CityB.Blocks.Find(b => b.Kind == "alley" && b.X0 == 34f && b.X1 == 38f), "City_B alley 34..38");
            // Ashford landmarks' key geometry
            Assert.IsNotNull(Minimaps.Ashford.Blocks.Find(b => b.Kind == "building" && b.X0 == 6f && b.X1 == 30f && b.Z0 == 2f && b.Z1 == 22f), "Rusty Spur footprint 6..30 x 2..22");
            Assert.IsNotNull(Minimaps.Ashford.Blocks.Find(b => b.Kind == "building" && b.X0 == 34f && b.X1 == 58f && b.Z0 == 4f && b.Z1 == 22f), "Hardware footprint 34..58 x 4..22");
            Assert.IsNotNull(Minimaps.Ashford.Blocks.Find(b => b.Kind == "building" && b.X0 == 62f && b.X1 == 90f && b.Z0 == 8f && b.Z1 == 22f), "Car wash footprint 62..90 x 8..22");
            Assert.IsNotNull(Minimaps.CityB.Blocks.Find(b => b.Kind == "building" && b.X0 == 38f && b.X1 == 62f && b.Z0 == 4f && b.Z1 == 22f), "City_B Hardware footprint 38..62 x 4..22");
            Assert.IsNotNull(Minimaps.CityB.Blocks.Find(b => b.Kind == "building" && b.X0 == 66f && b.X1 == 90f && b.Z0 == 2f && b.Z1 == 22f), "City_B Blue Lantern footprint 66..90 x 2..22");
        }

        [Test]
        public void Palette_ReadableDistinct()
        {
            // The town must read at a glance on the dark map body: road clearly lighter than sidewalk,
            // sidewalk lighter than lot / grass, buildings warm and brighter than roads, kiosks brightest.
            float grass = Luminance(MinimapFormat.ColorGrass);
            float lot = Luminance(MinimapFormat.ColorLot);
            float alley = Luminance(MinimapFormat.ColorAlley);
            float sidewalk = Luminance(MinimapFormat.ColorSidewalk);
            float road = Luminance(MinimapFormat.ColorRoad);
            float building = Luminance(MinimapFormat.ColorBuilding);
            float kiosk = Luminance(MinimapFormat.ColorKiosk);
            Assert.IsTrue((grass) < (lot), "grass darker than lots");
            Assert.IsTrue((lot) < (alley), "lots darker than alleys");
            Assert.IsTrue((alley) < (sidewalk), "alleys darker than sidewalks");
            Assert.IsTrue((sidewalk) < (road), "sidewalks darker than roads");
            Assert.IsTrue((road) < (building), "roads darker than buildings");
            Assert.IsTrue((building) < (kiosk), "buildings darker than kiosks");
            Assert.IsTrue((road) > (0.33f), "road is a clearly lighter warm grey (luminance > 0.33)");
            Assert.IsTrue((grass) < (0.22f), "ground stays dark (luminance < 0.22)");
            Assert.IsTrue((road - sidewalk) > (0.08f), "road / sidewalk contrast is visible (>= 0.08 luminance)");
            Assert.IsTrue((sidewalk - grass) > (0.05f), "sidewalk / ground contrast is visible");
            // every block colour is unique
            HashSet<string> hexes = new HashSet<string>();
            foreach (string k in ExpectedKinds)
            {
                string hex = MinimapFormat.BlockColor(k);
                Assert.AreEqual(7, hex.Length, k + " hex length");
                Assert.AreEqual('#', hex[0], k + " hex starts with #");
                Assert.IsTrue(hexes.Add(hex), "block colour unique: " + k + " " + hex);
                Assert.AreEqual(1f, MinimapFormat.BlockAlpha(k), 0f, k + " fill opaque");
            }
            Assert.AreEqual("#2A2E22", MinimapFormat.ColorGrass, "grass #2A2E22");
            Assert.AreEqual("#3A332B", MinimapFormat.ColorLot, "lot #3A332B");
            Assert.AreEqual("#3F3B34", MinimapFormat.ColorAlley, "alley #3F3B34");
            Assert.AreEqual("#4A423A", MinimapFormat.ColorSidewalk, "sidewalk #4A423A");
            Assert.AreEqual("#6A625A", MinimapFormat.ColorRoad, "road #6A625A");
            Assert.AreEqual("#A98457", MinimapFormat.ColorKiosk, "kiosk #A98457");
            Assert.AreEqual("#8A6F52", MinimapFormat.ColorBuilding, "building #8A6F52");
            Assert.AreEqual("#44342A", MinimapFormat.BlockOutline("building"), "building outline #44342A");
            Assert.AreEqual("#4A3828", MinimapFormat.BlockOutline("kiosk"), "kiosk outline #4A3828");
            Assert.AreEqual("", MinimapFormat.BlockOutline("road"), "roads have no outline");
            Assert.AreEqual("", MinimapFormat.BlockOutline("sidewalk"));
            Assert.AreEqual("", MinimapFormat.BlockOutline("lot"));
            Assert.AreEqual("", MinimapFormat.BlockOutline("grass"));
            Assert.AreEqual("", MinimapFormat.BlockOutline("alley"));
            Assert.IsTrue(Luminance(MinimapFormat.BlockOutline("building")) < road, "building edge darker than the road");
            Assert.IsTrue(Luminance(MinimapFormat.BlockOutline("building")) < building, "building edge darker than the building");
            // categories: four distinct readable colours
            Assert.AreEqual("#FFD27A", MinimapFormat.CategoryColor(MinimapFormat.CatBar), "bar amber");
            Assert.AreEqual("#FF9E6B", MinimapFormat.CategoryColor(MinimapFormat.CatFood), "food coral");
            Assert.AreEqual("#F5F1E6", MinimapFormat.CategoryColor(MinimapFormat.CatRetail), "retail cream");
            Assert.AreEqual("#8FC8F5", MinimapFormat.CategoryColor(MinimapFormat.CatMotel), "motel sky");
            HashSet<string> cats = new HashSet<string> { MinimapFormat.CategoryColor(MinimapFormat.CatBar), MinimapFormat.CategoryColor(MinimapFormat.CatFood), MinimapFormat.CategoryColor(MinimapFormat.CatRetail), MinimapFormat.CategoryColor(MinimapFormat.CatMotel) };
            Assert.AreEqual(4, cats.Count, "category colours are distinct");
            Assert.AreEqual(MinimapFormat.ColorOther, MinimapFormat.CategoryColor("nope"), "unknown category -> muted fallback");
            // road dash colour / alpha and ink labels
            Assert.AreEqual("#F5F1E6", MinimapFormat.ColorRoadDash, "road dashes cream");
            Assert.AreEqual("#1B1713", MinimapFormat.ColorRoadLabel, "road labels ink");
            Assert.IsTrue(MinimapFormat.RoadDashAlpha > 0.2f && MinimapFormat.RoadDashAlpha < 0.5f, "dash alpha subtle (0.32)");
            Assert.IsTrue(Luminance(MinimapFormat.ColorRoadLabel) < road, "ink label darker than the road");
            Assert.AreEqual("#FFD27A", MinimapFormat.ColorPlayer, "player amber");
            Assert.AreEqual("#0F0D0C", MinimapFormat.ColorMapBack, "map body");
            Assert.AreEqual("#14110F", MinimapFormat.ColorPanel, "panel");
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
            // HUD map 352 x 190, pad 14 -> inner 324 x 162 = exact 2:1 -> scale 2.70 px/m, no slack
            MinimapPoint tl = a.Project(0f, 0f, MapW, MapH, Pad);
            Assert.AreEqual(14f, tl.X, 0.01f, "min X -> left pad");
            Assert.AreEqual(14f, tl.Y, 0.01f, "min Z -> top pad");
            MinimapPoint br = a.Project(120f, 60f, MapW, MapH, Pad);
            Assert.AreEqual(338f, br.X, 0.01f, "max X -> right pad (352 - 14)");
            Assert.AreEqual(176f, br.Y, 0.01f, "max Z -> bottom pad (190 - 14)");
            MinimapPoint c = a.Project(60f, 30f, MapW, MapH, Pad);
            Assert.AreEqual(176f, c.X, 0.01f, "centre X = map centre");
            Assert.AreEqual(95f, c.Y, 0.01f, "centre Y = map centre");
            // +Z is DOWN (south): a larger Z projects lower on the map
            Assert.IsTrue(a.Project(60f, 40f, MapW, MapH, Pad).Y > c.Y, "+Z projects downward");
            Assert.IsTrue(a.Project(70f, 30f, MapW, MapH, Pad).X > c.X, "+X projects to the right");
            // uniform aspect at 2.70 px/m: 120 m -> 324 px, 60 m -> 162 px, 60 m in X -> 162 px
            Assert.AreEqual(324f, br.X - tl.X, 0.02f, "X span 324 px");
            Assert.AreEqual(162f, br.Y - tl.Y, 0.02f, "Z span 162 px");
            Assert.AreEqual(162f, a.Project(60f, 30f, MapW, MapH, Pad).X - tl.X, 0.02f, "60 m in X -> 162 px (2.70 px/m)");
            Assert.AreEqual(81f, a.Project(0f, 30f, MapW, MapH, Pad).Y - tl.Y, 0.02f, "30 m in Z -> 81 px");
            Assert.AreEqual(2.70f, (br.X - tl.X) / 120f, 0.001f, "scale 2.70 px/m");
            // clamped outside the world
            MinimapPoint neg = a.Project(-50f, -50f, MapW, MapH, Pad);
            Assert.AreEqual(tl.X, neg.X, 0.01f); Assert.AreEqual(tl.Y, neg.Y, 0.01f);
            MinimapPoint far = a.Project(500f, 400f, MapW, MapH, Pad);
            Assert.AreEqual(br.X, far.X, 0.01f); Assert.AreEqual(br.Y, far.Y, 0.01f);
            // static helper == instance; Dot returns the point; null layout -> top-left pad corner
            MinimapPoint viaStatic = MinimapFormat.Project(a, 46f, 10.55f, MapW, MapH, Pad);
            MinimapPoint viaInstance = a.Project(46f, 10.55f, MapW, MapH, Pad);
            Assert.AreEqual(viaInstance.X, viaStatic.X, 0.0001f);
            Assert.AreEqual(viaInstance.Y, viaStatic.Y, 0.0001f);
            Assert.AreEqual(3f, MinimapFormat.Dot(3f, 4f).X, 0f);
            Assert.AreEqual(4f, MinimapFormat.Dot(3f, 4f).Y, 0f);
            MinimapPoint nullL = MinimapFormat.Project(null, 10f, 10f, MapW, MapH, Pad);
            Assert.AreEqual(Pad, nullL.X, 0f);
            // City_B uses the same 120 x 60 world box
            Assert.AreEqual(14f, Minimaps.CityB.Project(0f, 0f, MapW, MapH, Pad).X, 0.01f);
            Assert.AreEqual(338f, Minimaps.CityB.Project(120f, 60f, MapW, MapH, Pad).X, 0.01f);
            // the menu-panel map is inset: every projected world point sits in the MapPad box
            Assert.IsTrue(tl.X >= Pad && br.X <= MapW - Pad && tl.Y >= Pad && br.Y <= MapH - Pad, "world content fills the pad box exactly");
        }

        [Test]
        public void ProjectBlock_RectInOrder()
        {
            MinimapLayout a = Minimaps.Ashford;
            MinimapBlock spur = a.Blocks.Find(b => b.Kind == "building" && b.X0 == 6f && b.Z1 == 22f && b.Z0 == 2f);
            Assert.IsNotNull(spur);
            float x0, y0, x1, y1;
            a.ProjectBlock(spur, MapW, MapH, Pad, out x0, out y0, out x1, out y1);
            Assert.AreEqual(24f * 2.70f, x1 - x0, 0.05f, "spur block 24 m -> 64.8 px wide");
            Assert.AreEqual(20f * 2.70f, y1 - y0, 0.05f, "spur block 20 m -> 54 px deep");
            Assert.IsTrue(x0 >= Pad - 0.01f && x1 <= MapW - Pad + 0.01f && y0 >= Pad - 0.01f && y1 <= MapH - Pad + 0.01f, "block inside the padded map");
            Assert.IsTrue(x1 > x0 && y1 > y0, "projected rect normalised");
            // a block corner == the projection of its corner
            MinimapPoint p = a.Project(spur.X0, spur.Z0, MapW, MapH, Pad);
            Assert.AreEqual(p.X, x0, 0.001f);
            Assert.AreEqual(p.Y, y0, 0.001f);
            float zx0, zy0, zx1, zy1;
            a.ProjectBlock(null, MapW, MapH, Pad, out zx0, out zy0, out zx1, out zy1);
            Assert.AreEqual(0f, zx0 + zy0 + zx1 + zy1, 0f, "null block -> zeros");
        }

        [Test]
        public void PlayerPoint_ClampsInsidePadBox()
        {
            MinimapLayout a = Minimaps.Ashford;
            MinimapPoint inside = MinimapFormat.PlayerPoint(a, 46f, 10.55f, MapW, MapH);
            MinimapPoint proj = a.Project(46f, 10.55f, MapW, MapH, MinimapFormat.MapPad);
            Assert.AreEqual(proj.X, inside.X, 0.001f, "in-bounds player maps to the same projected point");
            Assert.AreEqual(proj.Y, inside.Y, 0.001f);
            MinimapPoint lo = MinimapFormat.PlayerPoint(a, -20f, -20f, MapW, MapH);
            Assert.AreEqual(MinimapFormat.MapPad, lo.X, 0.001f, "clamped to the map pad (left)");
            Assert.AreEqual(14f, lo.Y, 0.001f, "clamped to the top pad");
            Assert.IsTrue(lo.X >= MinimapFormat.PlayerPad && lo.Y >= MinimapFormat.PlayerPad, "inside the player pad box");
            MinimapPoint hi = MinimapFormat.PlayerPoint(a, 999f, 999f, MapW, MapH);
            Assert.AreEqual(MapW - MinimapFormat.MapPad, hi.X, 0.001f, "clamped to the map pad (right)");
            Assert.IsTrue(hi.Y <= MapH - MinimapFormat.MapPad + 0.001f, "clamped inside (bottom)");
            Assert.IsTrue(hi.X <= MapW && hi.Y <= MapH, "player dot never leaves the map");
            // the 13 px heading tick stays inside: PlayerPad <= MapPad and the tick length is 13
            Assert.IsTrue(MinimapFormat.PlayerPad <= MinimapFormat.MapPad + 0.001f, "PlayerPad within MapPad");
            Assert.IsTrue(MinimapFormat.PlayerPad >= 13f, "PlayerPad holds the 13 px tick");
            Assert.IsTrue(MinimapFormat.MarkerSize * 0.5f <= MinimapFormat.MapPad + 0.001f, "a 26 px marker chip centred at the pad stays inside");
            MinimapPoint nul = MinimapFormat.PlayerPoint(null, 10f, 10f, MapW, MapH);
            Assert.AreEqual(176f, nul.X, 0.001f, "null layout -> map centre");
            Assert.AreEqual(95f, nul.Y, 0.001f);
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
            foreach (MinimapLayout l in BothLayouts())
            {
                List<MinimapPoint> pts = MinimapFormat.PlaceMarkers(l, MapW, MapH);
                Assert.AreEqual(l.Landmarks.Count, pts.Count, l.CityId + " one marker per landmark");
                for (int i = 0; i < pts.Count; i++)
                {
                    Assert.IsTrue(pts[i].X >= Pad - 0.01f && pts[i].X <= MapW - Pad + 0.01f, l.CityId + " marker " + i + " X inside pad box");
                    Assert.IsTrue(pts[i].Y >= Pad - 0.01f && pts[i].Y <= MapH - Pad + 0.01f, l.CityId + " marker " + i + " Y inside pad box");
                    // a 26 px chip centred there stays inside the map body
                    Assert.IsTrue(pts[i].X - 13f >= -0.01f && pts[i].X + 13f <= MapW + 0.01f, l.CityId + " marker " + i + " chip inside map X");
                    Assert.IsTrue(pts[i].Y - 13f >= -0.01f && pts[i].Y + 13f <= MapH + 0.01f, l.CityId + " marker " + i + " chip inside map Y");
                }
                for (int i = 0; i < pts.Count; i++)
                    for (int j = i + 1; j < pts.Count; j++)
                        Assert.IsTrue(MinimapFormat.Distance(pts[i], pts[j]) >= MinimapFormat.MarkerMinSeparation - 0.05f,
                            l.CityId + " markers " + i + "/" + j + " separated: " + MinimapFormat.Distance(pts[i], pts[j]).ToString("0.00"));
                Assert.AreEqual(27f, MinimapFormat.MarkerMinSeparation, 0.001f, "min marker separation 27 px on the bigger map");
                List<MinimapPoint> again = MinimapFormat.PlaceMarkers(l, MapW, MapH);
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
                    MinimapPoint proj = l.Project(lm.WorldX, lm.WorldZ, MapW, MapH, Pad);
                    Assert.AreEqual(proj.X, pts[i].X, 0.001f, lm.Id + " not nudged");
                    Assert.AreEqual(proj.Y, pts[i].Y, 0.001f, lm.Id + " not nudged");
                }
                // the close stores (vape kiosk / chop shop, club / vape kiosk) are nudged apart, not stacked
                for (int i = 0; i < l.Landmarks.Count; i++)
                    for (int j = i + 1; j < l.Landmarks.Count; j++)
                    {
                        MinimapPoint a = l.Project(l.Landmarks[i].WorldX, l.Landmarks[i].WorldZ, MapW, MapH, Pad);
                        MinimapPoint b = l.Project(l.Landmarks[j].WorldX, l.Landmarks[j].WorldZ, MapW, MapH, Pad);
                        if (MinimapFormat.Distance(a, b) < MinimapFormat.MarkerMinSeparation)
                            Assert.IsTrue(MinimapFormat.Distance(pts[i], pts[j]) >= MinimapFormat.MarkerMinSeparation - 0.05f,
                                l.CityId + " close pair " + l.Landmarks[i].Id + "/" + l.Landmarks[j].Id + " nudged apart");
                    }
            }
            Assert.AreEqual(0, MinimapFormat.PlaceMarkers(null, MapW, MapH).Count);
        }

        [Test]
        public void LegendChips_FitsTwoRowsAndOverflows()
        {
            MinimapLegendPlan a = MinimapFormat.LegendChips(Minimaps.Ashford, 2);
            Assert.IsTrue(a.RowsUsed <= 2, "Ashford legend uses at most 2 rows");
            Assert.AreEqual(6, a.Chips.Count, "Ashford legend chips (3 + 3)");
            Assert.AreEqual(3, a.Overflow, "Ashford overflow +3");
            Assert.AreEqual("+3", a.OverflowText);
            float budget = MinimapFormat.LegendWidth - MinimapFormat.LegendOverflowWidth;   // 326
            for (int i = 0; i < a.Chips.Count; i++)
            {
                MinimapLegendChip c = a.Chips[i];
                Assert.IsTrue(c.Row >= 0 && c.Row < 2, "chip row");
                Assert.IsTrue(c.X >= 0f && c.X + c.Width <= budget + 0.01f, "chip " + c.Label + " inside the reserved row budget (326)");
                Assert.IsTrue(c.X + c.Width <= a.OverflowX - 0.5f, "chip " + c.Label + " clear of the +N text");
                Assert.AreEqual(Minimaps.Ashford.Landmarks[i].Id, c.Id, "layout order kept");
                Assert.AreEqual(Minimaps.Ashford.Landmarks[i].IconId, c.IconId, "legend icon matches the marker icon");
                Assert.AreEqual(Minimaps.Ashford.Landmarks[i].IsStore, c.IsStore);
                Assert.AreEqual(Minimaps.Ashford.Landmarks[i].Category, c.Category, "legend chip carries the marker category");
                Assert.AreEqual(MinimapFormat.CategoryColor(Minimaps.Ashford.Landmarks[i].Category), c.ColorHex, "legend chip colour = category colour");
                if (i > 0 && a.Chips[i - 1].Row == c.Row)
                    Assert.IsTrue(c.X >= a.Chips[i - 1].X + a.Chips[i - 1].Width, "no chip overlap on a row");
            }
            Assert.AreEqual(a.RowsUsed - 1, a.OverflowRow, "+N sits on the last used row");
            Assert.AreEqual(326f, a.OverflowX, 0.01f, "+N at the right end (352 - 26)");
            Assert.AreEqual(30f, MinimapFormat.LegendRowPitch, 0.001f, "legend row pitch 30");
            Assert.AreEqual(24f, MinimapFormat.LegendChipHeight, 0.001f, "legend chip height 24");
            Assert.AreEqual(18f, MinimapFormat.LegendIconSize, 0.001f, "legend icon 18");
            Assert.AreEqual(12, MinimapFormat.LegendFontSize, "legend font 12");

            MinimapLegendPlan b = MinimapFormat.LegendChips(Minimaps.CityB, 2);
            Assert.AreEqual(7, b.Chips.Count, "City_B legend chips (3 + 4)");
            Assert.AreEqual(2, b.Overflow, "City_B overflow +2");
            Assert.AreEqual("+2", b.OverflowText);
            Assert.AreEqual("Blue Lantern", b.Chips[1].Label, "longest City_B label kept whole");
            Assert.AreEqual(MinimapFormat.CatBar, b.Chips[1].Category, "Blue Lantern is a bar chip (amber)");
            Assert.AreEqual(MinimapFormat.CatMotel, b.Chips[0].Category, "Motel HQ is a motel chip (sky)");
            for (int i = 0; i < b.Chips.Count; i++)
            {
                MinimapLegendChip c = b.Chips[i];
                Assert.IsTrue(c.X >= 0f && c.X + c.Width <= budget + 0.01f, "City_B chip " + c.Label + " inside the row budget");
                if (c.Row == 1) Assert.IsTrue(c.X + c.Width <= 326f - 0.5f, "row-1 City_B chip clear of +2");
            }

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
        public void RoadDashes_And_LabelFit()
        {
            MinimapLayout a = Minimaps.Ashford;
            MinimapBlock main = a.Blocks.Find(b => b.Kind == "road" && b.X0 == 0f && b.X1 == 120f);
            MinimapBlock laneA = a.Blocks.Find(b => b.Kind == "road" && b.Label == "LANE A");
            MinimapBlock laneB = a.Blocks.Find(b => b.Kind == "road" && b.Label == "LANE B");
            Assert.IsNotNull(main); Assert.IsNotNull(laneA); Assert.IsNotNull(laneB);

            float x0, y0, x1, y1;
            a.ProjectBlock(main, MapW, MapH, Pad, out x0, out y0, out x1, out y1);
            Assert.AreEqual(324f, x1 - x0, 0.05f, "Main Street 324 px long");
            Assert.AreEqual(12f * 2.70f, y1 - y0, 0.05f, "Main Street 32.4 px wide");
            List<MinimapRect> dashes = MinimapFormat.RoadDashes(a, main, MapW, MapH, Pad);
            Assert.AreEqual(20, dashes.Count, "Main Street centre-line dashes (9 px dash + 7 px gap)");
            for (int i = 0; i < dashes.Count; i++)
            {
                MinimapRect d = dashes[i];
                Assert.AreEqual(9f, d.W, 0.001f, "dash 9 px long (horizontal road)");
                Assert.AreEqual(2f, d.H, 0.001f, "dash 2 px thick");
                Assert.IsTrue(d.X >= x0 && d.X + d.W <= x1, "dash inside the road X span");
                Assert.IsTrue(d.Y > y0 && d.Y + d.H < y1, "dash in the road's middle band");
                Assert.AreEqual((y0 + y1) * 0.5f, d.Y + d.H * 0.5f, 0.01f, "dash centred on the road");
                if (i > 0) Assert.AreEqual(16f, d.X - dashes[i - 1].X, 0.01f, "dash pitch 9 + 7 = 16 px");
            }
            Assert.AreEqual(10, MinimapFormat.RoadDashes(a, laneA, MapW, MapH, Pad).Count, "LANE A 164.7 px -> 10 dashes");
            Assert.AreEqual(4, MinimapFormat.RoadDashes(a, laneB, MapW, MapH, Pad).Count, "LANE B 78.3 px -> 4 dashes");
            Assert.AreEqual(20, MinimapFormat.RoadDashes(Minimaps.CityB, Minimaps.CityB.Blocks.Find(b => b.Kind == "road"), MapW, MapH, Pad).Count, "Red Mesa Main Street 20 dashes");

            // non-road / null / short blocks: no dashes
            MinimapBlock spur = a.Blocks.Find(b => b.Kind == "building" && b.X0 == 6f);
            Assert.AreEqual(0, MinimapFormat.RoadDashes(a, spur, MapW, MapH, Pad).Count, "buildings get no centre line");
            Assert.AreEqual(0, MinimapFormat.RoadDashes(a, null, MapW, MapH, Pad).Count);
            Assert.AreEqual(0, MinimapFormat.RoadDashes(null, main, MapW, MapH, Pad).Count);
            MinimapLayout synth = new MinimapLayout { WorldMinX = 0f, WorldMaxX = 120f, WorldMinZ = 0f, WorldMaxZ = 60f };
            MinimapBlock shortRoad = new MinimapBlock("road", 0f, 0f, 10f, 3f, "SHORT");   // 27 x 8.1 px < 40 px
            MinimapBlock verticalRoad = new MinimapBlock("road", 0f, 0f, 2f, 40f, "UP");     // 5.4 x 108 px -> vertical dashes
            synth.Blocks.Add(shortRoad); synth.Blocks.Add(verticalRoad);
            Assert.AreEqual(0, MinimapFormat.RoadDashes(synth, shortRoad, MapW, MapH, Pad).Count, "short road gets no dashes");
            List<MinimapRect> vert = MinimapFormat.RoadDashes(synth, verticalRoad, MapW, MapH, Pad);
            Assert.IsTrue(vert.Count >= 5, "vertical road gets vertical dashes");
            for (int i = 0; i < vert.Count; i++)
            {
                Assert.AreEqual(2f, vert[i].W, 0.001f, "vertical dash 2 px wide");
                Assert.AreEqual(9f, vert[i].H, 0.001f, "vertical dash 9 px tall");
            }

            // label fit: MAIN ST / LANE A / LANE B fit; a short road or a non-road does not
            Assert.IsTrue(MinimapFormat.RoadLabelFits(a, main, MapW, MapH, Pad), "MAIN ST fits the 324 px main street");
            Assert.IsTrue(MinimapFormat.RoadLabelFits(a, laneA, MapW, MapH, Pad), "LANE A fits the 164.7 px lane");
            Assert.IsTrue(MinimapFormat.RoadLabelFits(a, laneB, MapW, MapH, Pad), "LANE B fits the 78.3 px lane");
            Assert.IsFalse(MinimapFormat.RoadLabelFits(synth, shortRoad, MapW, MapH, Pad), "a 27 px road is too short for its label");
            Assert.IsFalse(MinimapFormat.RoadLabelFits(a, spur, MapW, MapH, Pad), "buildings never get a road label");
            Assert.IsFalse(MinimapFormat.RoadLabelFits(a, new MinimapBlock("road", 0f, 24f, 120f, 36f), MapW, MapH, Pad), "road without a label -> false");
            Assert.IsFalse(MinimapFormat.RoadLabelFits(null, main, MapW, MapH, Pad), "null layout -> false");
            Assert.AreEqual(9, MinimapFormat.RoadLabelFontSize, "road label font 9");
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
            // geometry tokens for the bigger map
            Assert.AreEqual(14f, MinimapFormat.MapPad, 0f, "MapPad 14");
            Assert.AreEqual(26f, MinimapFormat.MarkerSize, 0f, "MarkerSize 26");
            Assert.AreEqual(20f, MinimapFormat.MarkerBackSize, 0f, "MarkerBackSize 20");
            Assert.AreEqual(15f, MinimapFormat.MarkerIconSize, 0f, "MarkerIconSize 15");
            Assert.AreEqual(12, MinimapFormat.MarkerGlyphFontSize, "MarkerGlyphFontSize 12");
            Assert.AreEqual(27f, MinimapFormat.MarkerMinSeparation, 0f, "MarkerMinSeparation 27");
            Assert.AreEqual(13f, MinimapFormat.PlayerPad, 0f, "PlayerPad 13");
            Assert.AreEqual(2f, MinimapFormat.BlockOutlineWidth, 0f, "BlockOutlineWidth 2");
            // legend tokens
            Assert.AreEqual(352f, MinimapFormat.LegendWidth, 0f, "LegendWidth 352");
            Assert.AreEqual(24f, MinimapFormat.LegendChipHeight, 0f, "LegendChipHeight 24");
            Assert.AreEqual(30f, MinimapFormat.LegendRowPitch, 0f, "LegendRowPitch 30");
            Assert.AreEqual(18f, MinimapFormat.LegendIconSize, 0f, "LegendIconSize 18");
            Assert.AreEqual(4f, MinimapFormat.LegendIconGap, 0f, "LegendIconGap 4");
            Assert.AreEqual(12f, MinimapFormat.LegendChipGap, 0f, "LegendChipGap 12");
            Assert.AreEqual(12, MinimapFormat.LegendFontSize, "LegendFontSize 12");
            Assert.AreEqual(6.8f, MinimapFormat.LegendCharWidth, 0.001f, "LegendCharWidth 6.8");
            Assert.AreEqual(26f, MinimapFormat.LegendOverflowWidth, 0f, "LegendOverflowWidth 26");
            Assert.AreEqual(2, MinimapFormat.LegendRowsDefault, "2 legend rows");
            Assert.AreEqual(20, MinimapFormat.LegendMaxLabelChars, "20 char labels max");
            // dash tokens
            Assert.AreEqual(2f, MinimapFormat.DashThickness, 0f, "DashThickness 2");
            Assert.AreEqual(9f, MinimapFormat.DashLength, 0f, "DashLength 9");
            Assert.AreEqual(7f, MinimapFormat.DashGap, 0f, "DashGap 7");
            Assert.AreEqual(40f, MinimapFormat.DashMinSpan, 0f, "DashMinSpan 40");
            Assert.AreEqual(0.32f, MinimapFormat.RoadDashAlpha, 0.0001f, "RoadDashAlpha 0.32");
            // kinds / defaults
            Assert.AreEqual("road", MinimapFormat.KindRoad);
            Assert.AreEqual("sidewalk", MinimapFormat.KindSidewalk);
            Assert.AreEqual("building", MinimapFormat.KindBuilding);
            Assert.AreEqual("lot", MinimapFormat.KindLot);
            Assert.AreEqual("grass", MinimapFormat.KindGrass);
            Assert.AreEqual("alley", MinimapFormat.KindAlley);
            Assert.AreEqual("kiosk", MinimapFormat.KindKiosk);
            Assert.AreEqual(MinimapFormat.ColorLot, MinimapFormat.BlockColor("unknown-kind"), "unknown kind -> lot colour");
            Assert.AreEqual(0f, MinimapFormat.EstimateTextWidth(null), 0f);
            Assert.AreEqual(5f * 6.8f, MinimapFormat.EstimateTextWidth("Diner"), 0.001f);
            Assert.AreEqual(5f * 5.3f, MinimapFormat.EstimateTextWidth("Diner", 5.3f), 0.001f);
            // defaults of a bare block / landmark
            MinimapBlock b = new MinimapBlock("road", 10f, 0f, 0f, 2f, "X");
            Assert.AreEqual(0f, b.X0, 0f, "block normalises min/max X");
            Assert.AreEqual(10f, b.X1, 0f);
            Assert.AreEqual("X", b.Label, "block label stored");
            Assert.AreEqual("", new MinimapBlock().Label, "default label empty");
        }
    }
}
#endif
