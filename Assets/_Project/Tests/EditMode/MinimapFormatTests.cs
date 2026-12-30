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

        private static void AssertNearRect(MinimapLandmark m, float minX, float minZ, float maxX, float maxZ, float margin, string note)
        {
            Assert.IsNotNull(m, note + " missing landmark");
            Assert.IsTrue(m.WorldX >= minX - margin && m.WorldX <= maxX + margin, note + " X " + m.WorldX + " within " + minX + ".." + maxX + " (+-" + margin + ")");
            Assert.IsTrue(m.WorldZ >= minZ - margin && m.WorldZ <= maxZ + margin, note + " Z " + m.WorldZ + " within " + minZ + ".." + maxZ + " (+-" + margin + ")");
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
            Assert.AreEqual(0f, MinimapFormat.HeadingDegrees(0f), 0.001f, "yaw 0 (+Z north) -> tick points up");
            Assert.AreEqual(270f, MinimapFormat.HeadingDegrees(90f), 0.001f, "yaw 90 (+X east) -> tick points right (clockwise)");
            Assert.AreEqual(180f, MinimapFormat.HeadingDegrees(180f), 0.001f, "yaw 180 (-Z south) -> tick points down");
            Assert.AreEqual(90f, MinimapFormat.HeadingDegrees(270f), 0.001f, "yaw 270 (-X west) -> tick points left");
            Assert.AreEqual(0f, MinimapFormat.HeadingDegrees(360f), 0.001f, "wrap 360");
            Assert.AreEqual(90f, MinimapFormat.HeadingDegrees(-90f), 0.001f, "negative yaw wraps");
            Assert.AreEqual(270f, MinimapFormat.HeadingDegrees(450f), 0.001f, "wrap > 360");
            Assert.AreEqual(337.5f, MinimapFormat.HeadingDegrees(22.5f), 0.001f);
            MinimapPoint north = MinimapFormat.FacingVector(0f);
            Assert.AreEqual(0f, north.X, 0.001f); Assert.AreEqual(-1f, north.Y, 0.001f);
            MinimapPoint east = MinimapFormat.FacingVector(90f);
            Assert.AreEqual(1f, east.X, 0.001f); Assert.AreEqual(0f, east.Y, 0.001f);
            MinimapPoint south = MinimapFormat.FacingVector(180f);
            Assert.AreEqual(0f, south.X, 0.001f); Assert.AreEqual(1f, south.Y, 0.001f);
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

        // ------------------------------------------------------------------ Wave 4: heading arrow + landmark readability

        [Test]
        public void HeadingSmoothing_WrapShortestArcAndSnap()
        {
            // wrap to [0, 360)
            Assert.AreEqual(0f, MinimapFormat.WrapDegrees(0f), 0.0001f);
            Assert.AreEqual(0f, MinimapFormat.WrapDegrees(360f), 0.0001f, "360 wraps to 0");
            Assert.AreEqual(270f, MinimapFormat.WrapDegrees(-90f), 0.0001f, "negative wraps");
            Assert.AreEqual(90f, MinimapFormat.WrapDegrees(450f), 0.0001f, "> 360 wraps");
            Assert.AreEqual(0f, MinimapFormat.WrapDegrees(720f), 0.0001f);
            Assert.AreEqual(0f, MinimapFormat.WrapDegrees(float.NaN), 0.0001f, "NaN -> 0");
            Assert.AreEqual(0f, MinimapFormat.WrapDegrees(float.PositiveInfinity), 0.0001f, "inf -> 0");

            // shortest signed turn
            Assert.AreEqual(90f, MinimapFormat.DeltaAngleDegrees(0f, 90f), 0.0001f);
            Assert.AreEqual(-90f, MinimapFormat.DeltaAngleDegrees(90f, 0f), 0.0001f);
            Assert.AreEqual(20f, MinimapFormat.DeltaAngleDegrees(350f, 10f), 0.0001f, "shortest arc across north");
            Assert.AreEqual(-20f, MinimapFormat.DeltaAngleDegrees(10f, 350f), 0.0001f, "shortest arc backwards");
            Assert.AreEqual(180f, MinimapFormat.DeltaAngleDegrees(0f, 180f), 0.0001f, "exact opposite -> +180");
            Assert.AreEqual(0f, MinimapFormat.DeltaAngleDegrees(0f, 0f), 0.0001f);
            Assert.AreEqual(0f, MinimapFormat.DeltaAngleDegrees(float.NaN, 90f), 0.0001f, "NaN guard");
            Assert.AreEqual(0f, MinimapFormat.DeltaAngleDegrees(90f, float.PositiveInfinity), 0.0001f, "inf guard");

            // tunables
            Assert.AreEqual(12f, MinimapFormat.HeadingSmoothingHz, 0.0001f, "heading damping 12 Hz");
            Assert.AreEqual(0.05f, MinimapFormat.HeadingSnapEpsilonDegrees, 0.0001f, "snap epsilon 0.05 deg");
            Assert.AreEqual(12f, MinimapHudUI_HeadingSmoothingHz(), 0.0001f, "HUD uses the same 12 Hz constant");

            // 0 / 90 / 180 / 270 yaw -> screen rotation; snap returns them at once
            float[] yaws = { 0f, 90f, 180f, 270f };
            float[] heads = { 0f, 270f, 180f, 90f };
            for (int i = 0; i < yaws.Length; i++)
            {
                float target = MinimapFormat.HeadingDegrees(yaws[i]);
                Assert.AreEqual(heads[i], target, 0.001f, "yaw " + yaws[i] + " heading");
                Assert.AreEqual(heads[i], MinimapFormat.SmoothHeading(0f, target, 0.016f, 12f, true), 0.001f, "snap -> target for heading " + target);
                Assert.AreEqual(heads[i], MinimapFormat.SmoothHeading(float.NaN, target, 0.016f, 12f), 0.001f, "NaN current -> target");
                Assert.AreEqual(heads[i], MinimapFormat.SmoothHeading(0f, target, 0.016f, 0f), 0.001f, "rate 0 -> target");
                Assert.AreEqual(heads[i], MinimapFormat.SmoothHeading(0f, target, 0.016f, float.NaN), 0.001f, "NaN rate -> target");
            }

            // one damped step at 60 fps, 12 Hz: t = 1 - exp(-0.2) = 0.181269
            float t = 1f - (float)Math.Exp(-12f / 60f);
            Assert.AreEqual(90f * t, MinimapFormat.SmoothHeading(0f, 90f, 1f / 60f), 0.001f, "0 -> 90 one 60 fps step");
            Assert.AreEqual(MinimapFormat.WrapDegrees(-90f * t), MinimapFormat.SmoothHeading(0f, 270f, 1f / 60f), 0.001f, "0 -> 270 shortest arc is -90 (through 343.x)");
            // shortest arc over the wrap: 350 -> 10 goes forward through 360, 10 -> 350 goes back through 0
            float fwd = MinimapFormat.SmoothHeading(350f, 10f, 1f / 60f);
            Assert.AreEqual(350f + 20f * t, fwd, 0.001f, "350 -> 10 shortest arc forward");
            float back = MinimapFormat.SmoothHeading(10f, 350f, 1f / 60f);
            Assert.AreEqual(10f - 20f * t, back, 0.001f, "10 -> 350 shortest arc backwards");
            // opposite: +180 turn is clockwise -> 0 -> 180 moves up from 0
            Assert.AreEqual(180f * t, MinimapFormat.SmoothHeading(0f, 180f, 1f / 60f), 0.001f, "opposite turn clockwise");
            // 270 -> 0 = shortest -90 (not +270)
            float turn = MinimapFormat.SmoothHeading(270f, 0f, 1f / 60f);
            Assert.AreEqual(270f + 90f * t, turn, 0.001f, "270 -> 0 takes the +90 short way (through 286.x)");

            // convergence: monotonic, exact rest (snap epsilon), never leaves [0, 360), frame-rate independent target
            float cur = 0f, prevErr = 90f;
            int frames = 0;
            while (cur != 90f && frames < 600)
            {
                cur = MinimapFormat.SmoothHeading(cur, 90f, 1f / 60f);
                Assert.IsTrue(cur >= 0f && cur < 360f, "stays wrapped");
                Assert.IsTrue(cur <= 90f + 0.0001f, "never overshoots");
                float err = 90f - cur;
                Assert.IsTrue(err <= prevErr + 0.0001f, "monotonic approach");
                prevErr = err;
                frames++;
            }
            Assert.AreEqual(90f, cur, 0f, "settles exactly on target");
            Assert.IsTrue(frames >= 30 && frames <= 80, "12 Hz settles in ~0.63 s at 60 fps (38 frames), was " + frames);
            float dt10 = MinimapFormat.SmoothHeading(0f, 90f, 0.1f);
            Assert.AreEqual(90f * (1f - (float)Math.Exp(-1.2f)), dt10, 0.001f, "same curve at 10 fps step");
            Assert.AreEqual(90f, MinimapFormat.SmoothHeading(0f, 90f, 1000f), 0.001f, "huge dt -> target");
            Assert.AreEqual(90f, MinimapFormat.SmoothHeading(89.99f, 90f, 1f / 60f), 0.001f, "within epsilon snaps");

            // guards
            Assert.AreEqual(45f, MinimapFormat.SmoothHeading(45f, 60f, 0f), 0.0001f, "dt 0 -> no movement");
            Assert.AreEqual(45f, MinimapFormat.SmoothHeading(45f, 60f, -1f), 0.0001f, "negative dt -> no movement");
            Assert.AreEqual(45f, MinimapFormat.SmoothHeading(45f, 60f, float.NaN), 0.0001f, "NaN dt -> no movement");
            Assert.AreEqual(45f, MinimapFormat.SmoothHeading(45f, float.NaN, 0.016f), 0.0001f, "NaN target -> current");
            Assert.AreEqual(45f, MinimapFormat.SmoothHeading(405f, 45f, 0.016f), 0.0001f, "current wrapped, already at target");
            // reduced-motion snap is the same call with snap = true: every cardinal immediately
            Assert.AreEqual(0f, MinimapFormat.SmoothHeading(359f, 0f, 0.016f, 12f, true), 0.001f, "reduced motion snaps");
        }

        [Test]
        public void LandmarkPriority_TiersHaloPipAndColours()
        {
            // tiers / constants
            Assert.AreEqual(3, MinimapFormat.LandmarkPriorityHero, "hero 3");
            Assert.AreEqual(2, MinimapFormat.LandmarkPriorityStore, "store 2");
            Assert.AreEqual(1, MinimapFormat.LandmarkPriorityGeneric, "generic 1");
            Assert.AreEqual(3, MinimapFormat.LandmarkPriority("motel_hq"), "HQ hero");
            Assert.AreEqual(3, MinimapFormat.LandmarkPriority("bar"), "bar hero");
            Assert.AreEqual(3, MinimapFormat.LandmarkPriority(" BAR "), "trimmed + case-insensitive");
            string[] storeKinds = { "diner", "store", "motel", "carwash", "grow", "shop", "garage", "cards", "club", "racket" };
            for (int i = 0; i < storeKinds.Length; i++)
                Assert.AreEqual(2, MinimapFormat.LandmarkPriority(storeKinds[i]), storeKinds[i] + " is a store tier");
            Assert.AreEqual(1, MinimapFormat.LandmarkPriority("pumpjack"), "unknown kind generic");
            Assert.AreEqual(1, MinimapFormat.LandmarkPriority(""));
            Assert.AreEqual(1, MinimapFormat.LandmarkPriority((string)null));

            // landmark overload: unknown kind + IsStore promoted; null generic
            Assert.AreEqual(3, MinimapFormat.LandmarkPriority(new MinimapLandmark("x", "HQ", "HQ", "motel_hq", "home", 1f, 1f, false)), "HQ not a store but hero");
            Assert.AreEqual(2, MinimapFormat.LandmarkPriority(new MinimapLandmark("x", "New", "New", "unknown_kind", "crate", 1f, 1f, true)), "unknown store promoted");
            Assert.AreEqual(1, MinimapFormat.LandmarkPriority(new MinimapLandmark("x", "Odd", "Odd", "unknown_kind", "crate", 1f, 1f, false)), "unknown non-store generic");
            Assert.AreEqual(1, MinimapFormat.LandmarkPriority((MinimapLandmark)null), "null landmark generic");

            // the two real layouts: 2 hero landmarks each (Motel HQ + the bar), every other place a store tier
            foreach (MinimapLayout l in BothLayouts())
            {
                int hero = 0, store = 0, generic = 0;
                for (int i = 0; i < l.Landmarks.Count; i++)
                {
                    MinimapLandmark m = l.Landmarks[i];
                    int p = MinimapFormat.LandmarkPriority(m);
                    if (p == 3) hero++; else if (p == 2) store++; else generic++;
                    Assert.AreEqual(m.IsStore || m.Kind == "motel_hq", p >= 2, m.Id + " key sites are store tier or better");
                }
                Assert.AreEqual(2, hero, l.CityId + " 2 hero landmarks (Motel HQ + bar)");
                Assert.AreEqual(7, store, l.CityId + " 7 store-tier sites");
                Assert.AreEqual(0, generic, l.CityId + " no generic markers");
                Assert.AreEqual(3, MinimapFormat.LandmarkPriority(l.Find(l.CityId == "ashford" ? "ashford_motel_hq" : "cityb_hq")), l.CityId + " HQ hero");
                Assert.AreEqual(3, MinimapFormat.LandmarkPriority(l.Find(l.CityId == "ashford" ? "ashford_spur" : "cityb_bar")), l.CityId + " bar hero");
                Assert.AreEqual(2, MinimapFormat.LandmarkPriority(l.Find(l.CityId == "ashford" ? "ashford_diner" : "cityb_store")), l.CityId + " store tier");
            }

            // halo / ring / pip style ordering
            Assert.AreEqual(36f, MinimapFormat.MarkerHaloSize(3), 0.001f, "hero halo 36");
            Assert.AreEqual(32f, MinimapFormat.MarkerHaloSize(2), 0.001f, "store halo 32");
            Assert.AreEqual(0f, MinimapFormat.MarkerHaloSize(1), 0.001f, "generic no halo");
            Assert.AreEqual(0.46f, MinimapFormat.MarkerHaloAlpha(3), 0.001f, "hero halo alpha 0.46");
            Assert.AreEqual(0.30f, MinimapFormat.MarkerHaloAlpha(2), 0.001f, "store halo alpha 0.30");
            Assert.AreEqual(0f, MinimapFormat.MarkerHaloAlpha(1), 0.001f);
            Assert.IsTrue(MinimapFormat.MarkerHaloHeroSize > MinimapFormat.MarkerHaloStoreSize, "hero halo bigger than store halo");
            Assert.IsTrue(MinimapFormat.MarkerHaloStoreSize > MinimapFormat.MarkerSize, "store halo extends past the 26 px chip");
            Assert.IsTrue(MinimapFormat.MarkerHaloStoreSize <= MinimapFormat.MarkerHaloHeroSize, "halo bounds");
            Assert.IsTrue(MinimapFormat.MarkerHaloHeroAlpha > MinimapFormat.MarkerHaloStoreAlpha && MinimapFormat.MarkerHaloHeroAlpha < 0.6f, "hero halo brighter but still subtle");
            Assert.AreEqual(0.95f, MinimapFormat.MarkerRingAlpha(3), 0.001f);
            Assert.AreEqual(0.95f, MinimapFormat.MarkerRingAlpha(2), 0.001f, "stores keep the 0.95 ring");
            Assert.AreEqual(0.72f, MinimapFormat.MarkerRingAlpha(1), 0.001f, "generic ring 0.72");
            Assert.IsTrue(MinimapFormat.MarkerHasPip(3), "hero gets the diamond pip");
            Assert.IsFalse(MinimapFormat.MarkerHasPip(2), "stores have no pip");
            Assert.IsFalse(MinimapFormat.MarkerHasPip(1));

            // pip geometry: 8 px bright diamond on a 12 px dark diamond at (+8, +8), rotated 45 deg
            Assert.AreEqual(8f, MinimapFormat.MarkerHeroPipSize, 0.001f);
            Assert.AreEqual(12f, MinimapFormat.MarkerHeroPipBackSize, 0.001f);
            Assert.AreEqual(8f, MinimapFormat.MarkerHeroPipOffset, 0.001f);
            Assert.AreEqual(45f, MinimapFormat.MarkerPipRotation, 0.001f);
            Assert.IsTrue(MinimapFormat.MarkerHeroPipBackSize < MinimapFormat.MarkerSize, "pip fits inside the 26 px chip");
            Assert.IsTrue(MinimapFormat.MarkerHeroPipSize < MinimapFormat.MarkerHeroPipBackSize, "dark backing larger than the bright pip");
            // badge corner centre (8, 8) + half diagonal of the rotated 12 px square stays inside the 36 px halo? (radius 18)
            float corner = (float)Math.Sqrt(8.0 * 8.0 + 8.0 * 8.0) + MinimapFormat.MarkerHeroPipBackSize * 0.5f;   // 11.314 + 6 = 17.314 < 18
            Assert.IsTrue(corner < MinimapFormat.MarkerHaloHeroSize * 0.5f, "pip stays inside the hero halo radius, was " + corner);

            // colours: #FFF3D0 pip on #14110F backing (bright, high contrast) / cream label on #14110F plate
            Assert.AreEqual("#FFF3D0", MinimapFormat.ColorHeroPip);
            Assert.AreEqual("#14110F", MinimapFormat.ColorHeroPipBack);
            Assert.AreEqual("#F5F1E6", MinimapFormat.ColorHeroLabel);
            Assert.AreEqual("#14110F", MinimapFormat.ColorHeroLabelBack);
            Assert.AreEqual(0.82f, MinimapFormat.HeroLabelBackAlpha, 0.001f);
            Assert.IsTrue(Luminance(MinimapFormat.ColorHeroPip) > 0.9f, "pip bright");
            Assert.IsTrue(Luminance(MinimapFormat.ColorHeroPipBack) < 0.08f, "pip backing dark");
            Assert.IsTrue(Luminance(MinimapFormat.ColorHeroPip) - Luminance(MinimapFormat.ColorHeroPipBack) > 0.85f, "pip contrast");
            Assert.IsTrue(Luminance(MinimapFormat.ColorHeroLabel) - Luminance(MinimapFormat.ColorHeroLabelBack) > 0.85f, "label plate contrast");
            Assert.AreEqual(9, MinimapFormat.HeroLabelFontSize, "hero label 9 Bold");
        }

        [Test]
        public void LandmarkLabelAlpha_ClearanceRampAndGuards()
        {
            // constants
            Assert.AreEqual(13f, MinimapFormat.HeroLabelHeight, 0.001f, "label plate 13 px high");
            Assert.AreEqual(20f, MinimapFormat.HeroLabelGap, 0.001f, "label gap 20 px from the chip centre");
            Assert.AreEqual(3f, MinimapFormat.HeroLabelEdgePad, 0.001f);
            Assert.AreEqual(2f, MinimapFormat.HeroLabelMinClearance, 0.001f);
            Assert.AreEqual(6f, MinimapFormat.HeroLabelFadeWidth, 0.001f);
            Assert.AreEqual(0.55f, MinimapFormat.HeroLabelMinAlpha, 0.001f);
            Assert.AreEqual(12, MinimapFormat.HeroLabelMaxChars);
            Assert.IsTrue(MinimapFormat.HeroLabelGap > MinimapFormat.MarkerHaloHeroSize * 0.5f, "label clears the hero halo");
            Assert.IsTrue(MinimapFormat.HeroLabelHeight <= 14f, "tiny label plate");

            // alpha(clearance): 0 below 2 px, smoothstep ramp 0.55 -> 1 over 2..8 px, flat 1 above
            Assert.AreEqual(0f, MinimapFormat.LandmarkLabelAlpha(1.99f), 0.0001f, "below min clearance -> 0");
            Assert.AreEqual(0f, MinimapFormat.LandmarkLabelAlpha(0f), 0.0001f, "touching -> 0");
            Assert.AreEqual(0f, MinimapFormat.LandmarkLabelAlpha(-5f), 0.0001f, "overlap -> 0");
            Assert.AreEqual(0f, MinimapFormat.LandmarkLabelAlpha(float.NaN), 0.0001f, "NaN -> 0");
            Assert.AreEqual(0f, MinimapFormat.LandmarkLabelAlpha(float.PositiveInfinity), 0.0001f, "inf -> 0");
            Assert.AreEqual(0f, MinimapFormat.LandmarkLabelAlpha(float.NegativeInfinity), 0.0001f, "-inf -> 0");
            Assert.AreEqual(0.55f, MinimapFormat.LandmarkLabelAlpha(2f), 0.0001f, "alpha at min clearance 0.55");
            Assert.AreEqual(0.55f + 0.45f * 0.5f, MinimapFormat.LandmarkLabelAlpha(5f), 0.0005f, "midpoint (t=0.5 smoothstep) 0.775");
            Assert.AreEqual(1f, MinimapFormat.LandmarkLabelAlpha(8f), 0.0001f, "full alpha at 8 px");
            Assert.AreEqual(1f, MinimapFormat.LandmarkLabelAlpha(100f), 0.0001f, "flat 1 above");
            float prev = -1f;
            for (float c = 1.5f; c <= 9f; c += 0.25f)
            {
                float a = MinimapFormat.LandmarkLabelAlpha(c);
                Assert.IsTrue(a >= 0f && a <= 1f, "alpha in [0,1] at " + c);
                Assert.IsTrue(a >= prev - 0.0001f, "alpha monotonic at " + c);
                prev = a;
            }
            // label clip + width helpers
            Assert.AreEqual("Motel HQ", MinimapFormat.ClipHeroLabel("  Motel HQ "), "trimmed");
            Assert.AreEqual("Blue Lantern", MinimapFormat.ClipHeroLabel("Blue Lantern"), "11 chars kept whole");
            Assert.AreEqual("Sixteen cha\u2026", MinimapFormat.ClipHeroLabel("Sixteen chars long"), "clipped at 12 with ellipsis");
            Assert.AreEqual(MinimapFormat.HeroLabelMaxChars, MinimapFormat.ClipHeroLabel("A very long hero landmark name").Length);
            Assert.AreEqual("", MinimapFormat.ClipHeroLabel(null));
            Assert.AreEqual(8 * MinimapFormat.HeroLabelCharWidth + 2f * MinimapFormat.HeroLabelPadX, MinimapFormat.HeroLabelWidth("Motel HQ"), 0.001f, "Motel HQ plate width 51.2");
            Assert.AreEqual(2f * MinimapFormat.HeroLabelPadX, MinimapFormat.HeroLabelWidth(""), 0.001f);
            Assert.AreEqual(2f * MinimapFormat.HeroLabelPadX, MinimapFormat.HeroLabelWidth(null), 0.001f);
        }

        [Test]
        public void HeroLabels_PlacedWhereRoomAllows()
        {
            foreach (MinimapLayout l in BothLayouts())
            {
                List<MinimapPoint> pts = MinimapFormat.PlaceMarkers(l, MapW, MapH);
                List<MinimapHeroLabel> labels = MinimapFormat.HeroLabels(l, pts, MapW, MapH);
                List<MinimapHeroLabel> viaConvenience = MinimapFormat.HeroLabels(l, MapW, MapH);
                Assert.AreEqual(labels.Count, viaConvenience.Count, l.CityId + " both overloads agree");
                int heroCount = 0;
                for (int i = 0; i < l.Landmarks.Count; i++) if (MinimapFormat.MarkerHasPip(MinimapFormat.LandmarkPriority(l.Landmarks[i]))) heroCount++;
                Assert.IsTrue(labels.Count >= 1 && labels.Count <= heroCount, l.CityId + " 1.." + heroCount + " hero labels, was " + labels.Count);
                int lastIndex = -1;
                for (int k = 0; k < labels.Count; k++)
                {
                    MinimapHeroLabel hl = labels[k];
                    Assert.IsNotNull(hl);
                    Assert.AreEqual(MinimapFormat.ClipHeroLabel(l.Find(hl.Id).Label), hl.Text, hl.Id + " text = landmark short label");
                    Assert.AreEqual(hl.Text.Length * MinimapFormat.HeroLabelCharWidth + 2f * MinimapFormat.HeroLabelPadX, hl.W, 0.001f, hl.Id + " plate width");
                    Assert.AreEqual(MinimapFormat.HeroLabelHeight, hl.H, 0.001f, hl.Id + " plate height");
                    Assert.IsTrue(hl.Alpha >= MinimapFormat.HeroLabelMinAlpha - 0.0001f && hl.Alpha <= 1f, hl.Id + " alpha in [0.55, 1]");
                    float x0 = hl.X - hl.W * 0.5f, x1 = hl.X + hl.W * 0.5f, y0 = hl.Y - hl.H * 0.5f, y1 = hl.Y + hl.H * 0.5f;
                    Assert.IsTrue(x0 >= MinimapFormat.HeroLabelEdgePad - 0.01f && x1 <= MapW - MinimapFormat.HeroLabelEdgePad + 0.01f, hl.Id + " inside map X (edge pad)");
                    Assert.IsTrue(y0 >= MinimapFormat.HeroLabelEdgePad - 0.01f && y1 <= MapH - MinimapFormat.HeroLabelEdgePad + 0.01f, hl.Id + " inside map Y (edge pad)");
                    int own = -1;
                    for (int i = 0; i < l.Landmarks.Count; i++) if (l.Landmarks[i].Id == hl.Id) own = i;
                    Assert.IsTrue(own > lastIndex, hl.Id + " labels follow layout order");
                    lastIndex = own;
                    // clear of every OTHER marker chip/halo
                    for (int i = 0; i < l.Landmarks.Count; i++)
                    {
                        if (i == own) continue;
                        float halo = MinimapFormat.MarkerHaloSize(MinimapFormat.LandmarkPriority(l.Landmarks[i]));
                        float radius = (halo > 0f ? halo : MinimapFormat.MarkerSize) * 0.5f;
                        float d = RectToPoint(x0, y0, x1, y1, pts[i]) - radius;
                        Assert.IsTrue(d >= MinimapFormat.HeroLabelMinClearance - 0.02f, hl.Id + " clear of " + l.Landmarks[i].Id + " (" + d.ToString("0.00") + " px)");
                    }
                    // clear of earlier labels
                    for (int j = 0; j < k; j++)
                    {
                        MinimapHeroLabel o = labels[j];
                        float d = RectToRect(x0, y0, x1, y1, o.X - o.W * 0.5f, o.Y - o.H * 0.5f, o.X + o.W * 0.5f, o.Y + o.H * 0.5f);
                        Assert.IsTrue(d >= MinimapFormat.HeroLabelMinClearance - 0.02f, hl.Id + " clear of label " + o.Id);
                    }
                    // alpha agrees with the clearance it was placed at (>= min alpha, full only when roomy)
                    Assert.IsTrue(hl.Alpha >= MinimapFormat.LandmarkLabelAlpha(MinimapFormat.HeroLabelMinClearance) - 0.0001f, hl.Id + " alpha floor");
                }
                // deterministic
                List<MinimapHeroLabel> again = MinimapFormat.HeroLabels(l, pts, MapW, MapH);
                Assert.AreEqual(labels.Count, again.Count, "deterministic count");
                for (int k = 0; k < labels.Count; k++)
                {
                    Assert.AreEqual(labels[k].Id, again[k].Id);
                    Assert.AreEqual(labels[k].X, again[k].X, 0.0001f);
                    Assert.AreEqual(labels[k].Y, again[k].Y, 0.0001f);
                    Assert.AreEqual(labels[k].Alpha, again[k].Alpha, 0.0001f);
                }
            }

            // real placements: Ashford labels Motel HQ (left of the chip) + Rusty Spur (below the chip);
            // Red Mesa labels Motel HQ only — Blue Lantern is hemmed in by Card Room / Protection / Club / Vape / Chop Shop.
            MinimapLayout a = Minimaps.Ashford;
            List<MinimapPoint> apts = MinimapFormat.PlaceMarkers(a, MapW, MapH);
            List<MinimapHeroLabel> al = MinimapFormat.HeroLabels(a, apts, MapW, MapH);
            Assert.AreEqual(2, al.Count, "Ashford 2 hero labels");
            Assert.AreEqual("ashford_motel_hq", al[0].Id, "Ashford label 1 = Motel HQ");
            Assert.AreEqual("Motel HQ", al[0].Text);
            int hq = a.Landmarks.FindIndex(m => m.Id == "ashford_motel_hq");
            Assert.AreEqual(apts[hq].X - MinimapFormat.HeroLabelGap - al[0].W * 0.5f, al[0].X, 0.02f, "Motel HQ label sits left of the chip (most room)");
            Assert.AreEqual(apts[hq].Y, al[0].Y, 0.02f, "Motel HQ label on the chip row");
            Assert.AreEqual(1f, al[0].Alpha, 0.001f, "Motel HQ label full alpha (roomy)");
            Assert.AreEqual("ashford_spur", al[1].Id, "Ashford label 2 = Rusty Spur");
            Assert.AreEqual("Rusty Spur", al[1].Text);
            int spur = a.Landmarks.FindIndex(m => m.Id == "ashford_spur");
            Assert.AreEqual(apts[spur].X, al[1].X, 0.02f, "Rusty Spur label centred under the chip");
            Assert.AreEqual(apts[spur].Y + MinimapFormat.HeroLabelGap + al[1].H * 0.5f, al[1].Y, 0.02f, "Rusty Spur label below the chip");
            Assert.AreEqual(1f, al[1].Alpha, 0.001f);
            Assert.IsNull(al.Find(h => h.Id == "ashford_diner"), "stores get no hero label");

            MinimapLayout b = Minimaps.CityB;
            List<MinimapPoint> bpts = MinimapFormat.PlaceMarkers(b, MapW, MapH);
            List<MinimapHeroLabel> bl = MinimapFormat.HeroLabels(b, bpts, MapW, MapH);
            Assert.AreEqual(1, bl.Count, "Red Mesa 1 hero label (Motel HQ; Blue Lantern has no room)");
            Assert.AreEqual("cityb_hq", bl[0].Id);
            Assert.AreEqual("Motel HQ", bl[0].Text);
            int bhq = b.Landmarks.FindIndex(m => m.Id == "cityb_hq");
            Assert.AreEqual(bpts[bhq].X - MinimapFormat.HeroLabelGap - bl[0].W * 0.5f, bl[0].X, 0.02f, "City_B Motel HQ label left of the chip");
            Assert.AreEqual(bpts[bhq].Y, bl[0].Y, 0.02f);
            Assert.IsNull(bl.Find(h => h.Id == "cityb_bar"), "Blue Lantern dropped when crowded");

            // synthetic: tiny map -> hero fits nowhere -> dropped (no alpha-0 ghosts)
            MinimapLayout tiny = new MinimapLayout { WorldMinX = 0f, WorldMaxX = 10f, WorldMinZ = 0f, WorldMaxZ = 10f };
            tiny.Landmarks.Add(new MinimapLandmark("hq", "Motel HQ", "Motel HQ", "motel_hq", "home", 5f, 5f, false, MinimapFormat.CatMotel));
            List<MinimapHeroLabel> none = MinimapFormat.HeroLabels(tiny, 60f, 40f);
            Assert.AreEqual(0, none.Count, "tiny map: label dropped");

            // synthetic: long label clipped to 12 chars, honoured on a roomy map
            MinimapLayout synth = new MinimapLayout { WorldMinX = 0f, WorldMaxX = 120f, WorldMinZ = 0f, WorldMaxZ = 60f };
            synth.Landmarks.Add(new MinimapLandmark("long", "The Very Long Venue Name", "The Very Long Venue Name", "bar", "bourbon", 60f, 30f, true, MinimapFormat.CatBar));
            List<MinimapHeroLabel> sl = MinimapFormat.HeroLabels(synth, MapW, MapH);
            Assert.AreEqual(1, sl.Count, "single hero on an open map gets a label");
            Assert.AreEqual(MinimapFormat.HeroLabelMaxChars, sl[0].Text.Length, "clipped to 12 chars");
            Assert.IsTrue(sl[0].Text.EndsWith("\u2026"), "clipped with an ellipsis");
            Assert.AreEqual(sl[0].Text.Length * MinimapFormat.HeroLabelCharWidth + 2f * MinimapFormat.HeroLabelPadX, sl[0].W, 0.001f);
            Assert.AreEqual(1f, sl[0].Alpha, 0.001f, "open map -> full alpha");
            Assert.IsTrue(Math.Abs(sl[0].X - MapW * 0.5f) <= 0.02f || Math.Abs(sl[0].Y - MapH * 0.5f) <= 0.02f, "label hugs its chip (one axis on the chip centre)");

            // synthetic: crowded hero (surrounded by 4 stores close by) hits a tight clearance -> lower alpha or dropped, never overlaps
            MinimapLayout crowded = new MinimapLayout { WorldMinX = 0f, WorldMaxX = 120f, WorldMinZ = 0f, WorldMaxZ = 60f };
            crowded.Landmarks.Add(new MinimapLandmark("hq", "Motel HQ", "Motel HQ", "motel_hq", "home", 60f, 30f, false, MinimapFormat.CatMotel));
            crowded.Landmarks.Add(new MinimapLandmark("s1", "Store A", "Store A", "store", "crate", 60f + 11f, 30f, true, MinimapFormat.CatRetail));
            crowded.Landmarks.Add(new MinimapLandmark("s2", "Store B", "Store B", "store", "crate", 60f - 11f, 30f, true, MinimapFormat.CatRetail));
            crowded.Landmarks.Add(new MinimapLandmark("s3", "Store C", "Store C", "store", "crate", 60f, 30f + 11f, true, MinimapFormat.CatRetail));
            crowded.Landmarks.Add(new MinimapLandmark("s4", "Store D", "Store D", "store", "crate", 60f, 30f - 11f, true, MinimapFormat.CatRetail));
            List<MinimapPoint> cpts = MinimapFormat.PlaceMarkers(crowded, MapW, MapH);
            List<MinimapHeroLabel> cl = MinimapFormat.HeroLabels(crowded, cpts, MapW, MapH);
            for (int k = 0; k < cl.Count; k++)
            {
                MinimapHeroLabel hl = cl[k];
                Assert.IsTrue(hl.Alpha >= MinimapFormat.HeroLabelMinAlpha - 0.0001f && hl.Alpha <= 1f, "crowded label alpha in range");
                float x0 = hl.X - hl.W * 0.5f, x1 = hl.X + hl.W * 0.5f, y0 = hl.Y - hl.H * 0.5f, y1 = hl.Y + hl.H * 0.5f;
                for (int i = 1; i < crowded.Landmarks.Count; i++)
                    Assert.IsTrue(RectToPoint(x0, y0, x1, y1, cpts[i]) - 16f >= MinimapFormat.HeroLabelMinClearance - 0.02f, "crowded label clear of store " + i);
            }

            // null / empty guards
            Assert.AreEqual(0, MinimapFormat.HeroLabels(null, MapW, MapH).Count);
            Assert.AreEqual(0, MinimapFormat.HeroLabels(null, null, MapW, MapH).Count);
            Assert.AreEqual(0, MinimapFormat.HeroLabels(new MinimapLayout(), MapW, MapH).Count);
            // placed == null falls back to raw projections
            Assert.AreEqual(1, MinimapFormat.HeroLabels(synth, null, MapW, MapH).Count, "null placed list falls back to projection");
            // placed shorter than landmarks does not throw
            List<MinimapPoint> partial = new List<MinimapPoint> { new MinimapPoint(176f, 95f) };
            Assert.AreEqual(1, MinimapFormat.HeroLabels(synth, partial, MapW, MapH).Count, "short placed list tolerated");
        }

        private static float RectToPoint(float x0, float y0, float x1, float y1, MinimapPoint p)
        {
            float dx = p.X < x0 ? x0 - p.X : (p.X > x1 ? p.X - x1 : 0f);
            float dy = p.Y < y0 ? y0 - p.Y : (p.Y > y1 ? p.Y - y1 : 0f);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        private static float RectToRect(float ax0, float ay0, float ax1, float ay1, float bx0, float by0, float bx1, float by1)
        {
            float dx = bx1 < ax0 ? ax0 - bx1 : (bx0 > ax1 ? bx0 - ax1 : 0f);
            float dy = by1 < ay0 ? ay0 - by1 : (by0 > ay1 ? by0 - ay1 : 0f);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        private static float MinimapHudUI_HeadingSmoothingHz()
        {
            // read the HUD constant as text (MinimapHudUI is not part of the pure engine-free compile)
            string path = FindProjectFile("Assets/_Project/Scripts/UI/MinimapHudUI.cs");
            Assert.IsNotNull(path, "MinimapHudUI.cs on disk");
            string code = File.ReadAllText(path);
            Assert.IsTrue(code.Contains("public const float HeadingSmoothingHz = MinimapFormat.HeadingSmoothingHz;"), "MinimapHudUI.HeadingSmoothingHz = MinimapFormat.HeadingSmoothingHz");
            return MinimapFormat.HeadingSmoothingHz;
        }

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

        private static string MethodBody(string code, string signature, string nextSignature)
        {
            int a = code.IndexOf(signature, StringComparison.Ordinal);
            Assert.IsTrue(a >= 0, "source contains " + signature);
            int b = code.IndexOf(nextSignature, a + signature.Length, StringComparison.Ordinal);
            Assert.IsTrue(b > a, "source contains " + nextSignature + " after " + signature);
            return code.Substring(a, b - a);
        }

        [Test]
        public void SourceGuards_MinimapHudUI_ArrowHaloAndGeometry()
        {
            string path = FindProjectFile("Assets/_Project/Scripts/UI/MinimapHudUI.cs");
            Assert.IsNotNull(path, "MinimapHudUI.cs found from the test working directory");
            string code = File.ReadAllText(path);

            // geometry untouched: 368 x 314 panel, 352 x 190 map at (8, -46), legend strip 56 high, 2 rows
            Assert.IsTrue(code.Contains("public const float PanelWidth = 368f;"), "PanelWidth 368");
            Assert.IsTrue(code.Contains("public const float PanelHeight = 314f;"), "PanelHeight 314");
            Assert.IsTrue(code.Contains("public const float MapWidth = 352f;"), "MapWidth 352");
            Assert.IsTrue(code.Contains("public const float MapHeight = 190f;"), "MapHeight 190");
            Assert.IsTrue(code.Contains("public const float MapX = 8f;"), "MapX 8");
            Assert.IsTrue(code.Contains("public const float MapTopY = 46f;"), "MapTopY 46");
            Assert.IsTrue(code.Contains("public const float LegendTopY = 244f;"), "LegendTopY 244");
            Assert.IsTrue(code.Contains("public const float LegendHeight = 56f;"), "LegendHeight 56");
            Assert.IsTrue(code.Contains("public const int LegendRows = MinimapFormat.LegendRowsDefault;"), "LegendRows default");
            Assert.IsTrue(code.Contains("public const float PanelTopY = -252f;"), "PanelTopY -252");
            Assert.IsTrue(code.Contains("public const float MarginRight = 24f;"), "MarginRight 24");
            Assert.IsTrue(code.Contains("public const float MarkerSize = MinimapFormat.MarkerSize;"), "MarkerSize 26 from MinimapFormat");
            Assert.IsTrue(code.Contains("public const int CompassFontSize = 10;"), "compass font 10");
            Assert.IsTrue(code.Contains("public const string CompassLabel = \"N\";"), "compass label N");

            // existing node names untouched (no Find() regressions)
            string[] keep =
            {
                "RootName = \"HUD_Minimap\"", "PanelName = \"HUD_Minimap_Panel\"", "OutlineName = \"HUD_Minimap_Outline\"",
                "AccentName = \"HUD_Minimap_Accent\"", "TitleName = \"HUD_Minimap_Title\"", "CountName = \"HUD_Minimap_Count\"",
                "MapName = \"HUD_Minimap_Map\"", "MapOutlineName = \"HUD_Minimap_Map_Outline\"",
                "BlockPrefix = \"HUD_Minimap_Block_\"", "EdgeSuffix = \"_Edge\"", "RoadDashPrefix = \"HUD_Minimap_RoadDash_\"",
                "RoadLabelPrefix = \"HUD_Minimap_RoadLabel_\"", "MarkerPrefix = \"HUD_Minimap_Marker_\"", "RingSuffix = \"_Ring\"",
                "BackSuffix = \"_Back\"", "IconSuffix = \"_Icon\"", "GlyphSuffix = \"_Glyph\"", "PlayerName = \"HUD_Minimap_Player\"",
                "PlayerHaloName = \"HUD_Minimap_Player_Halo\"", "PlayerGlowName = \"HUD_Minimap_Player_Glow\"",
                "PlayerDotName = \"HUD_Minimap_Player_Dot\"", "PlayerTickName = \"HUD_Minimap_Player_Tick\"",
                "CompassName = \"HUD_Minimap_Compass\"", "LegendName = \"HUD_Minimap_Legend\"",
                "LegendChipPrefix = \"HUD_Minimap_Legend_Chip_\"", "LabelSuffix = \"_Label\"",
                "LegendMoreName = \"HUD_Minimap_Legend_More\"", "OwnCanvasName = \"HUD_Minimap_Canvas\""
            };
            for (int i = 0; i < keep.Length; i++) Assert.IsTrue(code.Contains(keep[i]), "node constant kept: " + keep[i]);
            // new node names
            Assert.IsTrue(code.Contains("PlayerArrowName = \"HUD_Minimap_Player_Arrow\""), "arrow node name");
            Assert.IsTrue(code.Contains("HeroLabelPrefix = \"HUD_Minimap_HeroLabel_\""), "hero label prefix");
            Assert.IsTrue(code.Contains("HaloSuffix = \"_Halo\""), "halo suffix");
            Assert.IsTrue(code.Contains("PipSuffix = \"_Pip\""), "pip suffix");
            Assert.IsTrue(code.Contains("PipBackSuffix = \"_PipBack\""), "pip back suffix");

            // heading arrow: cached 16 px triangle sprite built once, static, never per frame
            Assert.IsTrue(code.Contains("public const float PlayerArrowWidth = 11f;"), "arrow width 11");
            Assert.IsTrue(code.Contains("public const float PlayerArrowLength = 13f;"), "arrow length 13");
            Assert.IsTrue(code.Contains("public const int ArrowTextureSize = 16;"), "arrow texture 16 x 16");
            Assert.IsTrue(code.Contains("private static Sprite ArrowSprite()"), "ArrowSprite builder");
            Assert.IsTrue(code.Contains("if (_arrowSprite != null) return _arrowSprite;"), "arrow sprite cached");
            Assert.IsTrue(CountOf(code, "new Texture2D(") == 1, "exactly one Texture2D allocation (the cached arrow triangle)");
            Assert.IsTrue(code.Contains("new Texture2D(n, n, TextureFormat.RGBA32, false)"), "16 x 16 RGBA32 arrow texture");
            Assert.IsTrue(code.Contains("tex.SetPixels32(pixels);"), "triangle pixels written once");
            Assert.IsTrue(code.Contains("tex.Apply(false, true);"), "texture uploaded once, not kept readable");
            Assert.IsTrue(code.Contains("Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect)"), "sprite from the cached texture");
            Assert.IsTrue(code.Contains("Sprite arrowSprite = ArrowSprite();"), "BuildPlayerMarker resolves the cached sprite");
            Assert.IsTrue(code.Contains("PlayerArrowWidth, PlayerArrowLength, false)"), "arrow Image raycastTarget false");
            Assert.IsTrue(CountOf(code, "ArrowSprite()") >= 2, "ArrowSprite built outside the per-frame path");
            Assert.IsTrue(code.Contains("_arrowSprite = sprite;"), "static sprite cached");

            // heading follows the pure helper, snaps under reduced motion (CameraBob off) and on first frame
            Assert.IsTrue(code.Contains("float target = MinimapFormat.HeadingDegrees(yaw);"), "target from pure HeadingDegrees");
            Assert.IsTrue(code.Contains("bool snap = !_headingInitialized || !AccessibilityState.CameraBob;"), "snap on first frame / reduced motion");
            Assert.IsTrue(code.Contains("MinimapFormat.SmoothHeading(_playerHeading, target, Time.unscaledDeltaTime, HeadingSmoothingHz, snap)"), "12 Hz damped follow via SmoothHeading");
            Assert.IsTrue(code.Contains("if (_playerArrow != null && _playerArrow.rectTransform != null) _playerArrow.rectTransform.localRotation = rot;"), "arrow rotates with the tick");
            Assert.IsTrue(code.Contains("if (_playerTick != null && _playerTick.rectTransform != null) _playerTick.rectTransform.localRotation = rot;"), "tick rotates");
            Assert.IsTrue(code.Contains("Math.Abs(_playerHeadingApplied - heading) > 0.0005f"), "rotation writes are change-guarded (steady state 0 writes)");

            // UpdatePlayerMarker + LateUpdate bodies: no allocations, no new, no string formatting
            string update = MethodBody(code, "private void UpdatePlayerMarker()", "private MarkerNodes FindMarker(");
            Assert.AreEqual(CountOf(update, "new "), CountOf(update, "new Vector2("), "UpdatePlayerMarker only constructs the Vector2 struct (no heap allocations)");
            Assert.IsFalse(update.Contains("ToString("), "no string building in UpdatePlayerMarker");
            Assert.IsFalse(update.Contains("Texture2D"), "no texture work per frame");
            Assert.IsFalse(update.Contains("ArrowSprite("), "arrow sprite never rebuilt per frame");
            Assert.IsTrue(CountOf(update, "localRotation = rot;") == 2, "exactly the tick + arrow rotations per update");
            string late = MethodBody(code, "private void LateUpdate()", "// ------------------------------------------------------------------ public API");
            Assert.IsFalse(late.Contains("new "), "no allocations in LateUpdate");
            Assert.IsFalse(late.Contains("FindObjectOfType"), "no FindObjectOfType anywhere");
            Assert.IsFalse(code.Contains("FindObjectOfType"), "no FindObjectOfType in MinimapHudUI");

            // landmark polish wired from the pure layer
            Assert.IsTrue(code.Contains("int priority = MinimapFormat.LandmarkPriority(lm);"), "marker tier from MinimapFormat");
            Assert.IsTrue(code.Contains("MinimapFormat.MarkerRingAlpha(priority)"), "ring alpha by tier");
            Assert.IsTrue(code.Contains("float haloSize = MinimapFormat.MarkerHaloSize(priority);"), "halo size by tier");
            Assert.IsTrue(code.Contains("WithAlpha(tint, MinimapFormat.MarkerHaloAlpha(priority))"), "halo colour = category tint at tier alpha");
            Assert.IsTrue(code.Contains("node + HaloSuffix, UiKit.Disc()"), "halo is a ui_disc behind the ring");
            Assert.IsTrue(code.Contains("if (MinimapFormat.MarkerHasPip(priority))"), "hero pip gate");
            Assert.IsTrue(code.Contains("HexColor(MinimapFormat.ColorHeroPip, 1f)"), "pip colour token");
            Assert.IsTrue(code.Contains("HexColor(MinimapFormat.ColorHeroPipBack, 0.95f)"), "pip backing token");
            Assert.IsTrue(code.Contains("Quaternion.Euler(0f, 0f, MarkerPipRotation)"), "pip rotated 45 deg");
            Assert.IsTrue(code.Contains("List<MinimapPoint> pts = MinimapFormat.PlaceMarkers(layout, MapWidth, MapHeight, MinimapFormat.MapPad, MinimapFormat.MarkerMinSeparation);"), "marker points computed once per build");
            Assert.IsTrue(code.Contains("BuildHeroLabels(layout, pts);"), "hero labels built after markers");
            Assert.IsTrue(code.Contains("MinimapFormat.HeroLabels(layout, pts, MapWidth, MapHeight, MinimapFormat.MapPad)"), "hero labels from pure HeroLabels");
            Assert.IsTrue(code.Contains("HexColor(MinimapFormat.ColorHeroLabelBack, MinimapFormat.HeroLabelBackAlpha)"), "hero label plate token");
            Assert.IsTrue(code.Contains("HexColor(MinimapFormat.ColorHeroLabel, hl.Alpha)"), "hero label text token + alpha");
            // halo first (behind ring), pip last (on top): child creation order inside BuildMarkers
            string markers = MethodBody(code, "private void BuildMarkers(MinimapLayout layout, List<MinimapPoint> pts)", "private void BuildHeroLabels(");
            int iHalo = markers.IndexOf("node + HaloSuffix", StringComparison.Ordinal);
            int iRing = markers.IndexOf("node + RingSuffix", StringComparison.Ordinal);
            int iPip = markers.IndexOf("node + PipSuffix", StringComparison.Ordinal);
            Assert.IsTrue(iHalo > 0 && iRing > iHalo && iPip > iRing, "halo created before ring, pip after ring (paint order)");
            Assert.IsFalse(markers.Contains("raycastTarget = true"), "marker images never raycast targets");
            Assert.IsFalse(markers.Contains(", true)"), "marker images pass raycastTarget false");
            // compass is static, non-rotating (north-up map)
            string compass = MethodBody(code, "private void BuildCompass()", "private void BuildMarkers(");
            Assert.IsFalse(compass.Contains("localRotation"), "compass N never rotates (north-up map)");
            Assert.IsFalse(compass.Contains("Euler"), "compass N never rotates");
            Assert.IsTrue(compass.Contains("CompassLabel"), "compass draws the N label");
        }

        [Test]
        public void SourceGuards_MinimapHudUI_ArrowRelease()
        {
            string path = FindProjectFile("Assets/_Project/Scripts/UI/MinimapHudUI.cs");
            Assert.IsNotNull(path, "MinimapHudUI.cs found from the test working directory");
            string code = File.ReadAllText(path);

            // ownership: exactly one static sprite + one static texture (the cached arrow), plus a live-instance count
            Assert.AreEqual(1, CountOf(code, "private static Sprite _arrowSprite;"), "static _arrowSprite field");
            Assert.AreEqual(1, CountOf(code, "private static Texture2D _arrowTexture;"), "static _arrowTexture field");
            Assert.AreEqual(1, CountOf(code, "private static int _activeInstances;"), "static _activeInstances counter");
            Assert.IsTrue(code.Contains("private bool _countedActive;"), "per-instance counted flag (balanced even if Awake never ran)");
            Assert.IsTrue(code.Contains("public static int ActiveInstanceCount { get { return _activeInstances; } }"), "ActiveInstanceCount read-out");
            Assert.IsTrue(code.Contains("public static bool ArrowSpriteCached { get { return _arrowSprite != null; } }"), "ArrowSpriteCached read-out");
            Assert.IsTrue(code.Contains("public static void ReleaseStaticResources()"), "public ReleaseStaticResources()");
            Assert.IsTrue(code.Contains("private static void DestroyStaticObject(UnityEngine.Object obj)"), "DestroyStaticObject helper");
            // only the arrow pair is cached; nothing else static per-domain in this file
            Assert.AreEqual(1, CountOf(code, "private static Texture2D _"), "one static Texture2D field in MinimapHudUI");
            Assert.AreEqual(1, CountOf(code, "private static Sprite _"), "one static Sprite field in MinimapHudUI");
            Assert.AreEqual(1, CountOf(code, "private static Texture"), "only one static Texture field (the arrow texture) in MinimapHudUI");
            Assert.AreEqual(2, CountOf(code, "private static Sprite"), "only the _arrowSprite field + ArrowSprite() builder are static Sprite in MinimapHudUI");
            // every assignment to the statics is either the single cache fill or the null in Release
            Assert.AreEqual(2, CountOf(code, "_arrowSprite = "), "_arrowSprite assigned only in ArrowSprite + nulled in Release");
            Assert.AreEqual(2, CountOf(code, "_arrowTexture = "), "_arrowTexture assigned only in ArrowSprite + nulled in Release");

            // Awake increments the live-instance count before building (so the first ArrowSprite() sees an owner)
            string awake = MethodBody(code, "private void Awake()", "private void OnEnable()");
            int iFlag = awake.IndexOf("_countedActive = true;", StringComparison.Ordinal);
            int iInc = awake.IndexOf("_activeInstances++;", StringComparison.Ordinal);
            int iBuild = awake.IndexOf("EnsureBuilt();", StringComparison.Ordinal);
            Assert.IsTrue(iFlag >= 0 && iInc > iFlag && iBuild > iInc, "Awake counts the instance before EnsureBuilt()");
            // OnEnable/OnDisable never touch the count or the cache (disable/enable keeps the shared sprite)
            string onEnable = MethodBody(code, "private void OnEnable()", "private void OnDisable()");
            string onDisable = MethodBody(code, "private void OnDisable()", "private void OnDestroy()");
            Assert.IsFalse(onEnable.Contains("_activeInstances") && onEnable.Contains("++"), "OnEnable does not double-count");
            Assert.IsFalse(onDisable.Contains("ReleaseStaticResources"), "OnDisable does not release the cache");
            Assert.IsFalse(onDisable.Contains("_activeInstances"), "OnDisable does not touch the count");

            // OnDestroy decrements once (guarded by _countedActive) and releases only when the last instance is gone
            string onDestroy = MethodBody(code, "private void OnDestroy()", "private void LateUpdate()");
            Assert.IsTrue(onDestroy.Contains("if (_countedActive)"), "OnDestroy guards the decrement with _countedActive");
            Assert.IsTrue(onDestroy.Contains("_countedActive = false;"), "OnDestroy clears the counted flag (double OnDestroy safe)");
            Assert.IsTrue(onDestroy.Contains("if (_activeInstances > 0) _activeInstances--;"), "OnDestroy never drives the count negative");
            int iRelease = onDestroy.IndexOf("if (_activeInstances == 0) ReleaseStaticResources();", StringComparison.Ordinal);
            int iDec = onDestroy.IndexOf("_activeInstances--;", StringComparison.Ordinal);
            Assert.IsTrue(iDec >= 0 && iRelease > iDec, "release happens after the decrement, only at 0 live instances");
            Assert.AreEqual(1, CountOf(onDestroy, "ReleaseStaticResources();"), "one release call in OnDestroy");

            // Release: take local refs, null the statics FIRST (idempotent / no double destroy), then destroy sprite + texture
            string release = MethodBody(code, "public static void ReleaseStaticResources()", "private static void DestroyStaticObject(");
            Assert.IsTrue(release.Contains("Sprite sprite = _arrowSprite;"), "local sprite ref captured");
            Assert.IsTrue(release.Contains("Texture2D texture = _arrowTexture;"), "local texture ref captured");
            int iNullSprite = release.IndexOf("_arrowSprite = null;", StringComparison.Ordinal);
            int iNullTex = release.IndexOf("_arrowTexture = null;", StringComparison.Ordinal);
            int iKillSprite = release.IndexOf("if (sprite != null) DestroyStaticObject(sprite);", StringComparison.Ordinal);
            int iKillTex = release.IndexOf("if (texture != null) DestroyStaticObject(texture);", StringComparison.Ordinal);
            Assert.IsTrue(iNullSprite >= 0 && iNullTex >= 0, "static refs nulled in Release");
            Assert.IsTrue(iKillSprite > iNullSprite && iKillSprite > iNullTex, "sprite ref nulled before Destroy (second call is a no-op)");
            Assert.IsTrue(iKillTex > iNullTex && iKillTex > iNullSprite, "texture ref nulled before Destroy");
            Assert.AreEqual(1, CountOf(release, "DestroyStaticObject(sprite)"), "sprite destroyed once in Release");
            Assert.AreEqual(1, CountOf(release, "DestroyStaticObject(texture)"), "texture destroyed once in Release");
            // DestroyStaticObject: null guard + play / edit mode split
            string destroyer = MethodBody(code, "private static void DestroyStaticObject(UnityEngine.Object obj)", "/// <summary>Programmatic setup");
            Assert.IsTrue(destroyer.Contains("if (obj == null) return;"), "null guard");
            Assert.IsTrue(destroyer.Contains("if (Application.isPlaying) UnityEngine.Object.Destroy(obj);"), "play mode Destroy");
            Assert.IsTrue(destroyer.Contains("else UnityEngine.Object.DestroyImmediate(obj);"), "edit mode DestroyImmediate");

            // ArrowSprite owns the texture: stored on success, destroyed again on Sprite.Create failure / exception
            string arrow = MethodBody(code, "private static Sprite ArrowSprite()", "private void BuildLegend(");
            Assert.IsTrue(arrow.Contains("Texture2D tex = null;") && arrow.Contains("Sprite sprite = null;"), "locals declared outside try for cleanup");
            int iStoreTex = arrow.IndexOf("_arrowTexture = tex;", StringComparison.Ordinal);
            int iStoreSprite = arrow.IndexOf("_arrowSprite = sprite;", StringComparison.Ordinal);
            Assert.IsTrue(iStoreTex > 0 && iStoreSprite > iStoreTex, "texture + sprite cached together after successful creation");
            Assert.IsTrue(arrow.Contains("if (sprite == null)\n                {\n                    DestroyStaticObject(tex);\n                    return null;\n                }"), "failed Sprite.Create destroys the new texture");
            Assert.IsTrue(arrow.Contains("if (sprite != null) DestroyStaticObject(sprite);"), "catch cleans up a half-built sprite");
            Assert.IsTrue(arrow.Contains("if (tex != null) DestroyStaticObject(tex);"), "catch cleans up a half-built texture");
            int iCreate = arrow.IndexOf("Sprite.Create(tex", StringComparison.Ordinal);
            int iStoreTex2 = arrow.IndexOf("_arrowTexture = tex;", StringComparison.Ordinal);
            Assert.IsTrue(iCreate > 0 && iStoreTex2 > iCreate, "texture only cached after Sprite.Create succeeds");
        }

        // ------------------------------------------------------------------ player-centred view, Grand Town, procedural towns

        [Test]
        public void GrandAshford_FromGrandTownPlan()
        {
            GrandTownLayout plan = GrandTownPlan.Build("ashford", 1234);
            MinimapLayout g = Minimaps.GrandAshford;
            Assert.AreSame(g, Minimaps.GrandAshford, "lazy shared instance");
            Assert.AreEqual("ashford", g.CityId);
            Assert.AreEqual("Ashford", g.CityLabel);
            Assert.AreEqual(plan.worldBounds.minX, g.WorldMinX, 0.001f, "world min X = plan worldBounds");
            Assert.AreEqual(plan.worldBounds.maxX, g.WorldMaxX, 0.001f, "world max X = plan worldBounds");
            Assert.AreEqual(plan.worldBounds.minZ, g.WorldMinZ, 0.001f, "world min Z = plan worldBounds");
            Assert.AreEqual(plan.worldBounds.maxZ, g.WorldMaxZ, 0.001f, "world max Z = plan worldBounds");
            Assert.AreEqual(-260f, g.WorldMinX, 0.001f);
            Assert.AreEqual(380f, g.WorldMaxX, 0.001f);
            Assert.AreEqual(-200f, g.WorldMinZ, 0.001f);
            Assert.AreEqual(260f, g.WorldMaxZ, 0.001f);

            // first block = grass covering the whole world bounds
            MinimapBlock ground = g.Blocks[0];
            Assert.AreEqual(MinimapFormat.KindGrass, ground.Kind, "first block is ground");
            Assert.AreEqual(g.WorldMinX, ground.X0, 0.001f);
            Assert.AreEqual(g.WorldMaxX, ground.X1, 0.001f);
            Assert.AreEqual(g.WorldMinZ, ground.Z0, 0.001f);
            Assert.AreEqual(g.WorldMaxZ, ground.Z1, 0.001f);

            // block mix + every block inside world bounds, positive, valid kind, labels only on roads
            string[] kinds = { "grass", "water", "lot", "road", "sidewalk", "alley", "kiosk", "building" };
            int water = 0, road = 0, alley = 0, sidewalk = 0, kiosk = 0, building = 0, lot = 0;
            for (int i = 0; i < g.Blocks.Count; i++)
            {
                MinimapBlock b = g.Blocks[i];
                Assert.IsTrue(Array.IndexOf(kinds, b.Kind) >= 0, "Grand Town block " + i + " kind " + b.Kind);
                Assert.IsTrue(b.X1 > b.X0 && b.Z1 > b.Z0, "Grand Town block " + i + " positive size");
                Assert.IsTrue(b.X0 >= g.WorldMinX - 0.001f && b.X1 <= g.WorldMaxX + 0.001f, "Grand Town block " + i + " inside X bounds");
                Assert.IsTrue(b.Z0 >= g.WorldMinZ - 0.001f && b.Z1 <= g.WorldMaxZ + 0.001f, "Grand Town block " + i + " inside Z bounds");
                if (b.Kind == "water") water++;
                else if (b.Kind == "road") road++;
                else if (b.Kind == "alley") alley++;
                else if (b.Kind == "sidewalk") sidewalk++;
                else if (b.Kind == "kiosk") kiosk++;
                else if (b.Kind == "building") building++;
                else if (b.Kind == "lot") lot++;
                if (b.Kind == "road")
                {
                    Assert.IsFalse(string.IsNullOrEmpty(b.Label), "Grand Town road " + i + " carries a short label");
                    Assert.IsTrue(b.Label.Length <= 12, "road label '" + b.Label + "' <= 12 chars");
                    Assert.AreEqual(b.Label, b.Label.ToUpperInvariant(), "road label uppercase: " + b.Label);
                }
                else
                {
                    Assert.AreEqual("", b.Label, "Grand Town non-road block " + i + " has no label");
                }
            }
            Assert.AreEqual(1, water, "the bay is one water block");
            // 30 StreetSpecs (no alley-kind streets in the v5 grid) + the relocated alley-still block (KindAlley, 5..9 x 9.0..25.0)
            Assert.IsTrue(road + alley == plan.streets.Count + 1, "one road/alley block per StreetSpec + relocated alley still (" + (road + alley) + " vs " + (plan.streets.Count + 1) + ")");
            Assert.AreEqual(plan.streets.Count, road, "one KindRoad block per StreetSpec (v5 has no alley-kind streets)");
            Assert.AreEqual(1, alley, "the relocated alley still is the only KindAlley block");
            Assert.IsTrue(sidewalk >= plan.streets.Count * 2, "1.5 m sidewalk strips each side of every street (two per street)");
            // v5 compress: 1.5 m sidewalk strips (Main St road z 26.5..33.5 -> strips z 25..26.5 and 33.5..35); v4 strips gone
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "sidewalk" && Math.Abs(b.X0) < 0.001f && Math.Abs(b.X1 - 120f) < 0.001f && Math.Abs(b.Z0 - 25f) < 0.001f && Math.Abs(b.Z1 - 26.5f) < 0.001f), "v5 Main St south sidewalk strip (0..120 x 25..26.5, 1.5 m)");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "sidewalk" && Math.Abs(b.X0) < 0.001f && Math.Abs(b.X1 - 120f) < 0.001f && Math.Abs(b.Z0 - 33.5f) < 0.001f && Math.Abs(b.Z1 - 35f) < 0.001f), "v5 Main St north sidewalk strip (0..120 x 33.5..35, 1.5 m)");
            Assert.IsFalse(g.Blocks.Exists(b => b.Kind == "sidewalk" && Math.Abs(b.X0) < 0.001f && Math.Abs(b.X1 - 120f) < 0.001f && Math.Abs(b.Z0 - 24.5f) < 0.001f && Math.Abs(b.Z1 - 26f) < 0.001f), "v4 Main St south sidewalk strip (z 24.5..26) gone");
            Assert.IsFalse(g.Blocks.Exists(b => b.Kind == "sidewalk" && Math.Abs(b.X0) < 0.001f && Math.Abs(b.X1 - 120f) < 0.001f && Math.Abs(b.Z0 - 34f) < 0.001f && Math.Abs(b.Z1 - 35.5f) < 0.001f), "v4 Main St north sidewalk strip (z 34..35.5) gone");
            Assert.IsFalse(g.Blocks.Exists(b => b.Kind == "sidewalk" && Math.Abs(b.X0) < 0.001f && Math.Abs(b.X1 - 120f) < 0.001f && Math.Abs(b.Z0 - 22f) < 0.001f && Math.Abs(b.Z1 - 24f) < 0.001f), "old 2 m Main St south sidewalk strip (z 22..24) gone");
            Assert.IsFalse(g.Blocks.Exists(b => b.Kind == "sidewalk" && Math.Abs(b.X0) < 0.001f && Math.Abs(b.X1 - 120f) < 0.001f && Math.Abs(b.Z0 - 36f) < 0.001f && Math.Abs(b.Z1 - 38f) < 0.001f), "old 2 m Main St north sidewalk strip (z 36..38) gone");
            // 7 scheme lots + 7 relocated kiosk blocks (diner-gap PackShop, vape, chop, kitchen, press, warehouse, shroom)
            Assert.AreEqual(14, kiosk, "7 scheme lots + 7 relocated kiosk blocks");
            // plan buildings + 5 relocated authored buildings (Spur, Hardware, Motel rooms, Grow room, Car Wash)
            Assert.AreEqual(plan.buildings.Count + 5, building, "one building block per TownBuildingLot + 5 relocated authored buildings");
            Assert.IsTrue(plan.buildings.Count >= 100, "dense plan: " + plan.buildings.Count + " plan buildings");
            // v5 rework footprints (docs/team/ashford-compact-v5-lod-nav.md §A): row_a -25,+3.0; carwash -7,+3.0;
            // kiosks -7,+3.0; motel+grow -23,-3.0; shroom -4.4,+34.3
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "building" && Math.Abs(b.X0 + 19f) < 0.001f && Math.Abs(b.X1 - 5f) < 0.001f && Math.Abs(b.Z0 - 5f) < 0.001f && Math.Abs(b.Z1 - 25f) < 0.001f), "v5 Rusty Spur footprint (-19..5 x 5.0..25.0) on the map");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "building" && Math.Abs(b.X0 - 9f) < 0.001f && Math.Abs(b.X1 - 33f) < 0.001f && Math.Abs(b.Z0 - 9f) < 0.001f && Math.Abs(b.Z1 - 25f) < 0.001f), "v5 Hardware footprint (9..33 x 9.0..25.0) on the map");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "building" && Math.Abs(b.X0 + 19f) < 0.001f && Math.Abs(b.X1 - 21f) < 0.001f && Math.Abs(b.Z0 - 47f) < 0.001f && Math.Abs(b.Z1 - 53f) < 0.001f), "v5 Motel rooms footprint (-19..21 x 47.0..53.0) on the map");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "building" && Math.Abs(b.X0 - 21.7f) < 0.001f && Math.Abs(b.X1 - 24.9f) < 0.001f && Math.Abs(b.Z0 - 50f) < 0.001f && Math.Abs(b.Z1 - 54.6f) < 0.001f), "v5 Grow room footprint (21.7..24.9 x 50.0..54.6) on the map");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "building" && Math.Abs(b.X0 - 55f) < 0.001f && Math.Abs(b.X1 - 83f) < 0.001f && Math.Abs(b.Z0 - 11f) < 0.001f && Math.Abs(b.Z1 - 25f) < 0.001f), "v5 Car Wash footprint (55..83 x 11.0..25.0) on the map");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "alley" && Math.Abs(b.X0 - 5f) < 0.001f && Math.Abs(b.X1 - 9f) < 0.001f && Math.Abs(b.Z0 - 9f) < 0.001f && Math.Abs(b.Z1 - 25f) < 0.001f), "v5 alley still footprint (5..9 x 9.0..25.0)");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "lot" && Math.Abs(b.X0 + 19f) < 0.001f && Math.Abs(b.X1 - 21f) < 0.001f && Math.Abs(b.Z0 - 35f) < 0.001f && Math.Abs(b.Z1 - 44.4f) < 0.001f), "v5 motel court footprint (-19..21 x 35.0..44.4)");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "sidewalk" && Math.Abs(b.X0 + 19f) < 0.001f && Math.Abs(b.X1 - 21f) < 0.001f && Math.Abs(b.Z0 - 44.4f) < 0.001f && Math.Abs(b.Z1 - 47f) < 0.001f), "v5 motel walkway footprint (-19..21 x 44.4..47.0)");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "kiosk" && Math.Abs(b.X0 - 33f) < 0.001f && Math.Abs(b.X1 - 37f) < 0.001f && Math.Abs(b.Z0 - 18.2f) < 0.001f && Math.Abs(b.Z1 - 24.2f) < 0.001f), "v5 diner-gap PackShop kiosk (33..37 x 18.2..24.2)");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "kiosk" && Math.Abs(b.X0 - 84.2f) < 0.001f && Math.Abs(b.X1 - 88.2f) < 0.001f && Math.Abs(b.Z0 - 18.4f) < 0.001f && Math.Abs(b.Z1 - 24.4f) < 0.001f), "v5 vape kiosk (84.2..88.2 x 18.4..24.4)");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "kiosk" && Math.Abs(b.X0 - 88.4f) < 0.001f && Math.Abs(b.X1 - 92.8f) < 0.001f && Math.Abs(b.Z0 - 18f) < 0.001f && Math.Abs(b.Z1 - 24.4f) < 0.001f), "v5 chop kiosk (88.4..92.8 x 18.0..24.4)");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "kiosk" && Math.Abs(b.X0 - 93.2f) < 0.001f && Math.Abs(b.X1 - 97.8f) < 0.001f && Math.Abs(b.Z0 - 18f) < 0.001f && Math.Abs(b.Z1 - 24.4f) < 0.001f), "v5 kitchen kiosk (93.2..97.8 x 18.0..24.4)");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "kiosk" && Math.Abs(b.X0 - 98.2f) < 0.001f && Math.Abs(b.X1 - 103f) < 0.001f && Math.Abs(b.Z0 - 18f) < 0.001f && Math.Abs(b.Z1 - 24.4f) < 0.001f), "v5 press kiosk (98.2..103 x 18.0..24.4)");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "kiosk" && Math.Abs(b.X0 - 103.4f) < 0.001f && Math.Abs(b.X1 - 108f) < 0.001f && Math.Abs(b.Z0 - 18f) < 0.001f && Math.Abs(b.Z1 - 24.4f) < 0.001f), "v5 warehouse kiosk (103.4..108 x 18.0..24.4)");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "kiosk" && Math.Abs(b.X0 - 28f) < 0.001f && Math.Abs(b.X1 - 33.2f) < 0.001f && Math.Abs(b.Z0 - 84.5f) < 0.001f && Math.Abs(b.Z1 - 89.7f) < 0.001f), "v5 shroom kiosk (28..33.2 x 84.5..89.7)");
            Assert.IsTrue(lot >= 1, "pier -> lot block");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "road" && b.Label == "MAIN ST W" && Math.Abs(b.Z0 - 26.5f) < 0.001f && Math.Abs(b.Z1 - 33.5f) < 0.001f), "Main St West road block (z 26.5..33.5, w 7.0)");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "kiosk"), "scheme lots are kiosks");
            // pocket lots (GrandTownLayout.pocketLots -> KindLot for parking courts, KindGrass for pocket parks):
            // relational to the live plan (no hardcoded count): every pocket with >= 4 m on both sides has a block
            int pockets = 0, pocketBlocksBeforeBuildings = 0;
            int firstBuildingIdx = g.Blocks.FindIndex(x => x.Kind == "building");
            for (int i = 0; i < plan.pocketLots.Count; i++)
            {
                TownPocketSpec pk = plan.pocketLots[i];
                if (pk == null) continue;
                TownRect pr = pk.rect;
                if (pr.maxX - pr.minX < 4f || pr.maxZ - pr.minZ < 4f) continue;
                pockets++;
                string wantKind = pk.kind == "park" ? MinimapFormat.KindGrass : MinimapFormat.KindLot;
                int hit = g.Blocks.FindIndex(x => x.Kind == wantKind && Math.Abs(x.X0 - pr.minX) < 0.001f && Math.Abs(x.X1 - pr.maxX) < 0.001f
                    && Math.Abs(x.Z0 - pr.minZ) < 0.001f && Math.Abs(x.Z1 - pr.maxZ) < 0.001f);
                Assert.IsTrue(hit >= 0, "plan pocket lot " + i + " (" + pk.kind + " " + pr.minX + ".." + pr.maxX + " x " + pr.minZ + ".." + pr.maxZ + ") drawn as " + wantKind + " on the map");
                Assert.IsTrue(firstBuildingIdx < 0 || hit < firstBuildingIdx, "pocket lot " + i + " painted before the buildings");
                pocketBlocksBeforeBuildings++;
            }
            Assert.AreEqual(pockets, pocketBlocksBeforeBuildings, "one map block per live plan pocket lot");
            Assert.IsTrue(pockets >= 1, "the v5 plan supplies pocket lots (" + pockets + ")");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == MinimapFormat.KindGrass && b.Z0 > g.WorldMinZ && b.Z1 < g.WorldMaxZ && b.X0 > g.WorldMinX && b.X1 < g.WorldMaxX)
                || !plan.pocketLots.Exists(pk => pk != null && pk.kind == "park"), "a pocket park (if any) is a grass block inside the world");

            // paint order: ground first, water before roads, buildings after every non-building
            int lastNonBuilding = -1, firstBuilding = int.MaxValue;
            int waterIdx = -1, firstRoadIdx = int.MaxValue;
            for (int i = 0; i < g.Blocks.Count; i++)
            {
                string k = g.Blocks[i].Kind;
                if (k == "building") { if (i < firstBuilding) firstBuilding = i; } else if (i > lastNonBuilding) lastNonBuilding = i;
                if (k == "water") waterIdx = i;
                if (k == "road" && i < firstRoadIdx) firstRoadIdx = i;
            }
            Assert.IsTrue(waterIdx > 0 && waterIdx < firstRoadIdx, "water painted after ground and before the streets");
            Assert.IsTrue(lastNonBuilding < firstBuilding, "buildings painted last");

            // plan shape (compact v5 grid): 30 streets (25 kept + 5 new level-1 grid streets), 7 lots, 7 places, 5 rework sites
            Assert.AreEqual(30, plan.streets.Count, "30 plan streets (25 kept + 5 new level-1 grid streets)");
            Assert.AreEqual(7, plan.schemeLots.Count, "7 scheme lots");
            Assert.AreEqual(7, plan.places.Count, "7 places (6 + water bay)");
            Assert.AreEqual(5, plan.reworkSites.Count, "5 reserved rework sites");
            // v5 streets (docs/team/ashford-compact-v5-lod-nav.md §A): Main St family 7 m, South/North/Founders/Center/East
            // 6 m, Commerce Row / Downtown Ave 7.5 m (centres unchanged)
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "road" && b.Label == "MAIN ST" && b.X0 == 0f && b.X1 == 120f && b.Z0 == 26.5f && b.Z1 == 33.5f), "Main St (z=30, x 0..120, w 7: z 26.5..33.5) road block");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "road" && b.Label == "S ST" && b.X0 == -100f && b.X1 == 250f && b.Z0 == -23f && b.Z1 == -17f), "South Street (z=-20, x -100..250, w 6: z -23..-17) road block labelled S ST");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "road" && b.Label == "N ST" && b.X0 == -100f && b.X1 == 250f && b.Z0 == 77f && b.Z1 == 83f), "North Street (z=80, x -100..250, w 6: z 77..83) road block labelled N ST");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "road" && b.Label == "FOUNDERS AVE" && Math.Abs(b.X0 + 31f) < 0.001f && Math.Abs(b.X1 + 25f) < 0.001f && b.Z0 == -60f && b.Z1 == 110f), "Founders Avenue (x=-28, z -60..110, w 6: x -31..-25) road block");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "road" && b.Label == "CENTER ST" && b.X0 == 41f && b.X1 == 47f && b.Z0 == -60f && b.Z1 == 110f), "Center Street (x=44, z -60..110, w 6: x 41..47) road block");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "road" && b.Label == "E AVE" && b.X0 == 113f && b.X1 == 119f && b.Z0 == -60f && b.Z1 == 110f), "East Avenue (x=116, z -60..110, w 6: x 113..119) road block labelled E AVE");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "road" && b.Label == "DOWNTOWN AVE" && Math.Abs(b.X0 + 103.75f) < 0.001f && Math.Abs(b.X1 + 96.25f) < 0.001f && b.Z0 == -60f && b.Z1 == 110f), "Downtown Avenue (x=-100, z -60..110, w 7.5: x -103.75..-96.25) road block");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "road" && b.Label == "MAIN ST E" && b.X0 == 120f && b.X1 == 250f && b.Z0 == 26.5f && b.Z1 == 33.5f), "Main St East (z=30, x 120..250, w 7: z 26.5..33.5) road block");
            // v5 foundry/cannery 6.5 m streets + bayfront 7.5 m boulevard (spot checks of the other two width classes)
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "road" && b.Label == "FOUNDRY AVE" && Math.Abs(b.X0 - 246.75f) < 0.001f && Math.Abs(b.X1 - 253.25f) < 0.001f && b.Z0 == -200f && b.Z1 == 110f), "Foundry Avenue (x=250, w 6.5: x 246.75..253.25) road block");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "road" && b.Label == "BAYFRONT" && Math.Abs(b.Z0 + 63.75f) < 0.001f && Math.Abs(b.Z1 + 56.25f) < 0.001f && b.X0 == -260f && b.X1 == 250f), "Bayfront Boulevard (z=-60, w 7.5: z -63.75..-56.25) road block");
            // the 9 removed v2 core streets (Old Town South/North/West, East Street, Founders Spur Ave, 4 lanes) are gone
            string[] removedLabels = { "OLD TOWN S", "OLD TOWN N", "OLD TOWN W", "E ST", "FOUNDERS", "LANE A W", "LANE A E", "LANE B W", "LANE B E" };
            for (int i = 0; i < removedLabels.Length; i++)
                Assert.IsFalse(g.Blocks.Exists(b => b.Kind == "road" && b.Label == removedLabels[i]), "removed v2 street label absent: " + removedLabels[i]);
            Assert.IsFalse(g.Blocks.Exists(b => b.Kind == "road" && Math.Abs(b.Z0 + 19f) < 0.001f && Math.Abs(b.Z1 + 9f) < 0.001f), "old Old Town South band (z -19..-9) absent");
            Assert.IsFalse(g.Blocks.Exists(b => b.Kind == "road" && Math.Abs(b.Z0 - 60f) < 0.001f && Math.Abs(b.Z1 - 70f) < 0.001f), "old Old Town North band (z 60..70) absent");
            Assert.IsFalse(g.Blocks.Exists(b => b.Kind == "road" && Math.Abs(b.X0 + 6f) < 0.001f && Math.Abs(b.X1 - 6f) < 0.001f), "old Old Town West band (x -6..6) absent");
            Assert.IsFalse(g.Blocks.Exists(b => b.Kind == "road" && Math.Abs(b.X0 - 114f) < 0.001f && Math.Abs(b.X1 - 126f) < 0.001f), "old East Street band (x 114..126) absent");
            Assert.IsFalse(g.Blocks.Exists(b => b.Kind == "road" && Math.Abs(b.X0 + 55f) < 0.001f && Math.Abs(b.X1 + 45f) < 0.001f), "old Founders Spur Ave band (x -55..-45) absent");

            // landmarks: 9 relocated Ashford first (same ids/labels/icons/categories, rework positions), then 7 scheme lots, then 6 non-water places
            Assert.IsTrue(g.Landmarks.Count >= 9 + 7 + 6, "9 + 7 + 6 landmarks");
            Assert.AreEqual(22, g.Landmarks.Count, "9 Ashford + 7 scheme lots + 6 places");
            float[,] relocated =
            {
                { 18.6f, 49.0f },   // ashford_motel_hq   motel   -23, -3.0
                { -4.0f, 19.3f },   // ashford_spur       row_a   -25, +3.0
                { 35.0f, 24.46f },  // ashford_diner      row_a   -25, +3.0 (diner gap)
                { 21.0f, 13.55f },  // ashford_hardware   row_a   -25, +3.0
                { 69.0f, 26.4f },   // ashford_carwash    carwash -7, +3.0
                { 23.3f, 52.3f },   // ashford_grow       motel   -23, -3.0
                { 35.0f, 20.6f },   // ashford_pack_shop  row_a   -25, +3.0
                { 86.2f, 22.2f },   // ashford_vape_kiosk kiosks  -7, +3.0
                { 90.0f, 22.0f }    // ashford_chop_shop  kiosks  -7, +3.0
            };
            for (int i = 0; i < 9; i++)
            {
                MinimapLandmark a = Minimaps.Ashford.Landmarks[i];
                MinimapLandmark m = g.Landmarks[i];
                Assert.AreEqual(a.Id, m.Id, "Ashford landmark " + i + " id first");
                Assert.AreEqual(a.Label, m.Label, a.Id + " label");
                Assert.AreEqual(a.FullName, m.FullName, a.Id + " fullName");
                Assert.AreEqual(a.Kind, m.Kind, a.Id + " kind");
                Assert.AreEqual(a.IconId, m.IconId, a.Id + " icon");
                Assert.AreEqual(a.Category, m.Category, a.Id + " category");
                Assert.AreEqual(a.IsStore, m.IsStore, a.Id + " isStore");
                Assert.AreEqual(relocated[i, 0], m.WorldX, 0.001f, a.Id + " relocated worldX");
                Assert.AreEqual(relocated[i, 1], m.WorldZ, 0.001f, a.Id + " relocated worldZ");
                Assert.AreNotSame(a, m, "Grand Town owns its landmark instances");
            }
            // legacy Ashford keeps the old Main St layout coordinates (only Grand Ashford is relocated)
            Assert.AreEqual(41.6f, Minimaps.Ashford.Find("ashford_motel_hq").WorldX, 0.001f, "legacy motel HQ X untouched");
            Assert.AreEqual(52.0f, Minimaps.Ashford.Find("ashford_motel_hq").WorldZ, 0.001f, "legacy motel HQ Z untouched");
            Assert.AreEqual(60.0f, Minimaps.Ashford.Find("ashford_diner").WorldX, 0.001f, "legacy diner on the old Main St X");
            Assert.AreEqual(30.0f, Minimaps.Ashford.Find("ashford_diner").WorldZ, 0.001f, "legacy diner on the old Main St Z");
            // each relocated landmark sits inside (carwash: adjacent, on the Main St sidewalk) its new rework footprint
            TownReworkSite rsM = plan.reworkSites.Find(x => x.id == "motel");
            TownReworkSite rsR = plan.reworkSites.Find(x => x.id == "row_a");
            TownReworkSite rsC = plan.reworkSites.Find(x => x.id == "carwash");
            TownReworkSite rsK = plan.reworkSites.Find(x => x.id == "kiosks");
            TownReworkSite rsS = plan.reworkSites.Find(x => x.id == "shroom");
            Assert.IsNotNull(rsM, "rework site motel"); Assert.IsTrue(rsM.rect.minX == -21f && rsM.rect.minZ == 34f && rsM.rect.maxX == 31f && rsM.rect.maxZ == 56.5f, "v5 motel rect (-21,34)-(31,56.5)");
            Assert.IsNotNull(rsR, "rework site row_a"); Assert.IsTrue(rsR.rect.minX == -20f && rsR.rect.minZ == 4f && rsR.rect.maxX == 38f && rsR.rect.maxZ == 26f, "v5 row_a rect (-20,4)-(38,26)");
            Assert.IsNotNull(rsC, "rework site carwash"); Assert.IsTrue(rsC.rect.minX == 53f && rsC.rect.minZ == 9.5f && rsC.rect.maxX == 84f && rsC.rect.maxZ == 26f, "v5 carwash rect (53,9.5)-(84,26)");
            Assert.IsNotNull(rsK, "rework site kiosks"); Assert.IsTrue(rsK.rect.minX == 83f && rsK.rect.minZ == 16.5f && rsK.rect.maxX == 109f && rsK.rect.maxZ == 25.5f, "v5 kiosks rect (83,16.5)-(109,25.5)");
            Assert.IsNotNull(rsS, "rework site shroom"); Assert.IsTrue(rsS.rect.minX == 27f && rsS.rect.minZ == 83.5f && rsS.rect.maxX == 34.5f && rsS.rect.maxZ == 91f, "v5 shroom rect (27,83.5)-(34.5,91)");
            AssertNearRect(g.Find("ashford_motel_hq"), -21f, 34f, 31f, 56.5f, 0f, "motel HQ inside rework site motel");
            AssertNearRect(g.Find("ashford_grow"), -21f, 34f, 31f, 56.5f, 0f, "grow op inside rework site motel");
            AssertNearRect(g.Find("ashford_spur"), -20f, 4f, 38f, 26f, 0f, "Rusty Spur inside rework site row_a");
            AssertNearRect(g.Find("ashford_hardware"), -20f, 4f, 38f, 26f, 0f, "Hardware inside rework site row_a");
            AssertNearRect(g.Find("ashford_pack_shop"), -20f, 4f, 38f, 26f, 0f, "Pack Shop inside rework site row_a");
            AssertNearRect(g.Find("ashford_diner"), -20f, 4f, 38f, 26f, 0f, "Diner at the diner gap inside rework site row_a");
            AssertNearRect(g.Find("ashford_carwash"), 53f, 9.5f, 84f, 26f, 1.5f, "Car Wash adjacent to rework site carwash (front z=25.0, landmark on the Main St sidewalk)");
            AssertNearRect(g.Find("ashford_vape_kiosk"), 83f, 16.5f, 109f, 25.5f, 0f, "Vape Kiosk inside rework site kiosks");
            AssertNearRect(g.Find("ashford_chop_shop"), 83f, 16.5f, 109f, 25.5f, 0f, "Chop Shop inside rework site kiosks");
            // the diner is on row_a south of the Main St asphalt (z 26.5..33.5), not on the road itself
            Assert.IsTrue(g.Find("ashford_diner").WorldZ < 26.5f, "diner stays south of the Main St asphalt");
            // v5 scheme lot rects (front 0.5 m behind the sidewalk back): lot_pack / lot_vapes z 35.5..53.5,
            // lot_chopshop x 255.25..273.25 (Foundry Ave 6.5 -> east sidewalk back 254.75)
            SchemeLotSpec packRect = plan.LotById("lot_pack");
            Assert.IsTrue(packRect.rect.minX == -91f && packRect.rect.minZ == 35.5f && packRect.rect.maxX == -69f && packRect.rect.maxZ == 53.5f, "v5 lot_pack rect (-91..-69, 35.5..53.5)");
            SchemeLotSpec vapesRect = plan.LotById("lot_vapes");
            Assert.IsTrue(vapesRect.rect.minX == 70f && vapesRect.rect.minZ == 35.5f && vapesRect.rect.maxX == 92f && vapesRect.rect.maxZ == 53.5f, "v5 lot_vapes rect (70..92, 35.5..53.5)");
            SchemeLotSpec chopRect = plan.LotById("lot_chopshop");
            Assert.IsTrue(chopRect.rect.minX == 255.25f && chopRect.rect.minZ == -90f && chopRect.rect.maxX == 273.25f && chopRect.rect.maxZ == -68f, "v5 lot_chopshop rect (255.25..273.25, -90..-68)");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "kiosk" && Math.Abs(b.X0 + 91f) < 0.001f && Math.Abs(b.X1 + 69f) < 0.001f && Math.Abs(b.Z0 - 35.5f) < 0.001f && Math.Abs(b.Z1 - 53.5f) < 0.001f), "v5 lot_pack kiosk block follows the scheme lot rect");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "kiosk" && Math.Abs(b.X0 - 70f) < 0.001f && Math.Abs(b.X1 - 92f) < 0.001f && Math.Abs(b.Z0 - 35.5f) < 0.001f && Math.Abs(b.Z1 - 53.5f) < 0.001f), "v5 lot_vapes kiosk block follows the scheme lot rect");
            Assert.IsTrue(g.Blocks.Exists(b => b.Kind == "kiosk" && Math.Abs(b.X0 - 255.25f) < 0.001f && Math.Abs(b.X1 - 273.25f) < 0.001f && Math.Abs(b.Z0 + 90f) < 0.001f && Math.Abs(b.Z1 + 68f) < 0.001f), "v5 lot_chopshop kiosk block follows the scheme lot rect");
            string[] lotIds = { "lot_pack", "lot_vapes", "lot_chopshop", "lot_shroomcellar", "lot_kitchenelixir", "lot_brickpress", "lot_front" };
            string[] lotLabels = { "Pack Shop", "Vapes", "Chop Shop", "Shroom Cellar", "Elixir Lab", "Brick Press", "Front" };
            string[] lotIcons = { "packs", "pods", "parts", "caps", "elixir", "blocks", "envelopes" };
            for (int i = 0; i < lotIds.Length; i++)
            {
                MinimapLandmark m = g.Find(lotIds[i]);
                Assert.IsNotNull(m, "scheme lot landmark " + lotIds[i]);
                Assert.AreEqual(lotLabels[i], m.Label, lotIds[i] + " label");
                Assert.AreEqual("shop", m.Kind, lotIds[i] + " kind");
                Assert.AreEqual(lotIcons[i], m.IconId, lotIds[i] + " icon");
                Assert.IsTrue(m.IsStore, lotIds[i] + " is a store");
                Assert.AreEqual(MinimapFormat.CatRetail, m.Category, lotIds[i] + " category");
                SchemeLotSpec lotSpec = plan.LotById(lotIds[i]);
                Assert.IsNotNull(lotSpec, "plan lot " + lotIds[i]);
                Assert.AreEqual(lotSpec.rect.CenterX, m.WorldX, 0.001f, lotIds[i] + " worldX = lot rect centre");
                Assert.AreEqual(lotSpec.rect.CenterZ, m.WorldZ, 0.001f, lotIds[i] + " worldZ = lot rect centre");
            }
            SchemeLotSpec packLot = plan.LotById("lot_pack");
            MinimapLandmark packLm = g.Find("lot_pack");
            Assert.AreEqual(packLot.rect.CenterX, packLm.WorldX, 0.001f, "lot_pack landmark at the lot centre X");
            Assert.AreEqual(packLot.rect.CenterZ, packLm.WorldZ, 0.001f, "lot_pack landmark at the lot centre Z");
            string[] placeIds = { "plaza_founders", "plaza_neon", "plaza_boardwalk", "plaza_skyline", "park_hillside", "pier_main" };
            string[] placeLabels = { "Founders Sq", "Neon Plaza", "Boardwalk", "Skyline Plaza", "Hillside Park", "Main Pier" };
            for (int i = 0; i < placeIds.Length; i++)
            {
                MinimapLandmark m = g.Find(placeIds[i]);
                Assert.IsNotNull(m, "place landmark " + placeIds[i]);
                Assert.AreEqual(placeLabels[i], m.Label, placeIds[i] + " label");
                Assert.AreEqual("store", m.Kind, placeIds[i] + " kind");
                Assert.AreEqual("crate", m.IconId, placeIds[i] + " icon");
                Assert.AreEqual(MinimapFormat.CatRetail, m.Category, placeIds[i] + " category");
            }
            Assert.IsNull(g.Find("water_bay"), "the bay is water, not a landmark");

            // every landmark inside world bounds, non-empty, unique ids, fits a legend chip; icons exist on disk
            string icons = FindIconsDir();
            HashSet<string> ids = new HashSet<string>();
            for (int i = 0; i < g.Landmarks.Count; i++)
            {
                MinimapLandmark m = g.Landmarks[i];
                Assert.IsFalse(string.IsNullOrEmpty(m.Id), "Grand Town landmark " + i + " id");
                Assert.IsFalse(string.IsNullOrEmpty(m.Label), m.Id + " label");
                Assert.IsFalse(string.IsNullOrEmpty(m.FullName), m.Id + " fullName");
                Assert.IsFalse(string.IsNullOrEmpty(m.Kind), m.Id + " kind");
                Assert.IsFalse(string.IsNullOrEmpty(m.IconId), m.Id + " iconId");
                Assert.IsTrue(m.Label.Length <= MinimapFormat.LegendMaxLabelChars, m.Id + " label <= 20 chars");
                Assert.IsTrue(ids.Add(m.Id), "duplicate Grand Town landmark id " + m.Id);
                Assert.IsTrue(m.WorldX > g.WorldMinX && m.WorldX < g.WorldMaxX, m.Id + " X inside world bounds");
                Assert.IsTrue(m.WorldZ > g.WorldMinZ && m.WorldZ < g.WorldMaxZ, m.Id + " Z inside world bounds");
                if (icons != null) Assert.IsTrue(File.Exists(Path.Combine(icons, IconSpritesFile(m.IconId))), m.Id + " icon on disk: " + m.IconId);
            }
            // legacy layouts untouched
            Assert.AreEqual(22, Minimaps.Ashford.Blocks.Count, "legacy Ashford still 22 blocks");
            Assert.AreEqual(9, Minimaps.Ashford.Landmarks.Count, "legacy Ashford still 9 landmarks");
            Assert.AreEqual(120f, Minimaps.Ashford.WorldMaxX, 0.001f, "legacy Ashford still 120 x 60");
        }

        [Test]
        public void ViewMath_PlayerCentredProjection()
        {
            Assert.AreEqual(2.2f, MinimapFormat.ViewPxPerMetre, 0.0001f, "2.2 px/m (~160 x 86 m in 352 x 190)");
            MinimapLayout a = Minimaps.Ashford;

            // ViewPoint: unclamped view px — X right (east = +X), Y down with north (+Z) at the top:
            // Y = (WorldMaxZ - worldZ) * pxPerMetre (true top-down view, never mirrored)
            MinimapPoint p0 = MinimapFormat.ViewPoint(a, 0f, 0f);
            Assert.AreEqual(0f, p0.X, 0.001f);
            Assert.AreEqual(60f * 2.2f, p0.Y, 0.001f, "world min Z (south) is at the bottom of the map");
            MinimapPoint p10 = MinimapFormat.ViewPoint(a, 10f, 4f);
            Assert.AreEqual(22f, p10.X, 0.001f, "10 m -> 22 px");
            Assert.AreEqual((60f - 4f) * 2.2f, p10.Y, 0.001f, "4 m from the south edge -> 56 m from the top");
            MinimapPoint pneg = MinimapFormat.ViewPoint(a, -5f, -2f);
            Assert.AreEqual(-11f, pneg.X, 0.001f, "unclamped left of the world");
            Assert.AreEqual(62f * 2.2f, pneg.Y, 0.001f, "unclamped below the world (south of the min Z)");
            MinimapPoint pfar = MinimapFormat.ViewPoint(a, 200f, 100f);
            Assert.AreEqual(440f, pfar.X, 0.001f, "unclamped right of the world");
            Assert.AreEqual(-40f * 2.2f, pfar.Y, 0.001f, "unclamped above the world (north of the max Z)");
            MinimapPoint pnull = MinimapFormat.ViewPoint(null, 10f, 10f);
            Assert.AreEqual(0f, pnull.X, 0.001f);
            Assert.AreEqual(0f, pnull.Y, 0.001f, "null layout -> (0,0)");
            Assert.AreEqual(5f, MinimapFormat.ViewPoint(a, 2f, 3f, 2.5f).X, 0.001f, "custom scale honoured");

            // ViewBlock: min/max of the two ViewPoint corners, unclamped
            MinimapBlock spur = a.Blocks.Find(b => b.Kind == "building" && b.X0 == 6f && b.Z0 == 2f);
            Assert.IsNotNull(spur);
            float x0, y0, x1, y1;
            MinimapFormat.ViewBlock(a, spur, 2.2f, out x0, out y0, out x1, out y1);
            Assert.AreEqual(6f * 2.2f, x0, 0.001f);
            Assert.AreEqual((60f - 22f) * 2.2f, y0, 0.001f, "north edge z=22 -> (60-22) px from the top");
            Assert.AreEqual(30f * 2.2f, x1, 0.001f);
            Assert.AreEqual((60f - 2f) * 2.2f, y1, 0.001f, "south edge z=2 -> (60-2) px from the top");
            MinimapFormat.ViewBlock(a, null, 2.2f, out x0, out y0, out x1, out y1);
            Assert.AreEqual(0f, x0 + y0 + x1 + y1, 0f, "null block -> zeros");
            // Grand Town content far east of the old town is (unclamped) way outside the 352 x 190 map box
            MinimapBlock east = Minimaps.GrandAshford.Blocks.Find(b => b.Kind == "building" && b.X0 > 300f);
            Assert.IsNotNull(east, "a building in the far-east Foundry district");
            MinimapFormat.ViewBlock(Minimaps.GrandAshford, east, 2.2f, out x0, out y0, out x1, out y1);
            Assert.IsTrue(x0 > MapW, "view px is not clamped to the map box (the RectMask2D clips)");

            // ViewOffset: player's world point lands at the map centre (map-local centre = (MapW/2, -MapH/2))
            float[] px = { 0f, 17.5f, 60f, 119.9f, -20f, 200f, 410f };
            float[] pz = { 0f, 4f, 30f, 60f, 80f, -10f, 250f };
            for (int i = 0; i < px.Length; i++)
            {
                MinimapLayout l = i == 6 ? Minimaps.GrandAshford : a;
                MinimapPoint p = MinimapFormat.ViewPoint(l, px[i], pz[i]);
                MinimapPoint off = MinimapFormat.ViewOffset(l, px[i], pz[i], MapW, MapH);
                Assert.AreEqual(MapW * 0.5f, off.X + p.X, 0.001f, "off.X + p.X == map centre X at " + px[i]);
                Assert.AreEqual(MapH * 0.5f, p.Y - off.Y, 0.001f, "p.Y - off.Y == map centre Y at " + pz[i]);
            }
            MinimapPoint c = MinimapFormat.ViewOffset(a, 60f, 30f, MapW, MapH);
            Assert.AreEqual(44f, c.X, 0.001f, "Ashford centre (60,30) -> p (132,66) -> off X 176-132 = 44");
            Assert.AreEqual(-29f, c.Y, 0.001f, "off Y = -(95-66) = -29");
            MinimapPoint mn = MinimapFormat.ViewOffset(a, 0f, 0f, MapW, MapH);
            Assert.AreEqual(176f, mn.X, 0.001f);
            Assert.AreEqual(37f, mn.Y, 0.001f, "player at world min Z (south edge) -> p.Y 132 -> off Y -(95-132) = 37");
            MinimapPoint outOf = MinimapFormat.ViewOffset(a, -100f, 200f, MapW, MapH);
            Assert.AreEqual(MapW * 0.5f - (-100f * 2.2f), outOf.X, 0.001f, "unclamped offset X");
            Assert.AreEqual(-(MapH * 0.5f - (a.WorldMaxZ - 200f) * 2.2f), outOf.Y, 0.001f, "unclamped offset Y (north of max Z)");
            MinimapPoint s5 = MinimapFormat.ViewOffset(a, 10f, 10f, MapW, MapH, 5f);
            Assert.AreEqual(MapW * 0.5f - 50f, s5.X, 0.001f, "custom scale offset X");
            Assert.AreEqual(-(MapH * 0.5f - (a.WorldMaxZ - 10f) * 5f), s5.Y, 0.001f, "custom scale offset Y (north-up)");
            // turning right in the world (yaw +90) turns the arrow clockwise (heading -90) -> never mirrored
            Assert.AreEqual(270f, (MinimapFormat.HeadingDegrees(90f) - MinimapFormat.HeadingDegrees(0f) + 360f) % 360f, 0.001f, "right turn rotates the arrow clockwise");
            Assert.AreEqual(90f, (MinimapFormat.HeadingDegrees(270f) - MinimapFormat.HeadingDegrees(0f) + 360f) % 360f, 0.001f, "left turn rotates the arrow counter-clockwise");
            MinimapPoint nulOff = MinimapFormat.ViewOffset(null, 10f, 10f, MapW, MapH);
            Assert.AreEqual(176f, nulOff.X, 0.001f, "null layout -> p (0,0) -> off (mapW/2, -mapH/2)");
            Assert.AreEqual(-95f, nulOff.Y, 0.001f);
        }

        [Test]
        public void ViewPlaceMarkersSpread_DeOverlaps_Deterministic_Bounded()
        {
            MinimapLayout g = Minimaps.GrandAshford;
            List<MinimapPoint> raw = MinimapFormat.ViewPlaceMarkers(g);
            List<MinimapPoint> spread = MinimapFormat.ViewPlaceMarkersSpread(g);
            Assert.AreEqual(g.Landmarks.Count, spread.Count, "same count as landmarks / raw ViewPlaceMarkers (layout order)");
            Assert.AreEqual(raw.Count, spread.Count, "same count as raw ViewPlaceMarkers");

            // deterministic: two calls agree exactly
            List<MinimapPoint> again = MinimapFormat.ViewPlaceMarkersSpread(g);
            Assert.AreEqual(spread.Count, again.Count);
            for (int i = 0; i < spread.Count; i++)
            {
                Assert.AreEqual(spread[i].X, again[i].X, 0.0001f, "deterministic X " + i);
                Assert.AreEqual(spread[i].Y, again[i].Y, 0.0001f, "deterministic Y " + i);
            }

            // every pair >= minSeparation - 0.05 px; shift from the raw ViewPoint bounded by the 8-ring radius
            float sep = MinimapFormat.MarkerMinSeparation;
            float bound = sep * 8f * 0.75f + 14f;   // ring 8 radius = sep*8*0.75 + (8-1)*2 = 176 px at 27
            float maxShift = 0f;
            int moved = 0;
            for (int i = 0; i < spread.Count; i++)
            {
                float d = MinimapFormat.Distance(spread[i], raw[i]);
                if (d > maxShift) maxShift = d;
                if (d > 0.0001f) moved++;
                Assert.IsTrue(d <= bound + 0.01f, g.Landmarks[i].Id + " shift " + d + " <= " + bound);
                for (int j = 0; j < i; j++)
                    Assert.IsTrue(MinimapFormat.Distance(spread[i], spread[j]) >= sep - 0.05f,
                        g.Landmarks[i].Id + " vs " + g.Landmarks[j].Id + " >= MarkerMinSeparation");
            }
            Assert.IsTrue(moved >= 2, "the tight v3 clusters are actually spread (" + moved + " moved)");
            // raw ViewPlaceMarkers untouched: still exact ViewPoint positions, so the displaced clusters overlap
            Assert.AreEqual(MinimapFormat.ViewPoint(g, g.Landmarks[0].WorldX, g.Landmarks[0].WorldZ).X, raw[0].X, 0.0001f, "raw ViewPlaceMarkers[0] = ViewPoint");
            Assert.AreEqual(MinimapFormat.Distance(raw[0], MinimapFormat.ViewPoint(g, g.Landmarks[0].WorldX, g.Landmarks[0].WorldZ)), 0f, 0.0001f);
            int gi = g.Landmarks.FindIndex(m => m.Id == "ashford_motel_hq");
            int gg = g.Landmarks.FindIndex(m => m.Id == "ashford_grow");
            Assert.IsTrue(MinimapFormat.Distance(raw[gi], raw[gg]) < sep, "raw view puts motel_hq / grow closer than a chip");
            Assert.IsTrue(MinimapFormat.Distance(spread[gi], spread[gg]) >= sep - 0.05f, "spread view separates motel_hq / grow");

            // isolated landmarks keep their exact raw ViewPoint; nothing clamps to any map box
            MinimapLayout a = Minimaps.Ashford;
            List<MinimapPoint> rawA = MinimapFormat.ViewPlaceMarkers(a);
            List<MinimapPoint> spreadA = MinimapFormat.ViewPlaceMarkersSpread(a);
            Assert.AreEqual(rawA.Count, spreadA.Count);
            int spur = a.Landmarks.FindIndex(m => m.Id == "ashford_spur");
            Assert.AreEqual(rawA[spur].X, spreadA[spur].X, 0.0001f, "isolated Rusty Spur unmoved X");
            Assert.AreEqual(rawA[spur].Y, spreadA[spur].Y, 0.0001f, "isolated Rusty Spur unmoved Y");
            for (int i = 0; i < spreadA.Count; i++)
                Assert.IsTrue(spreadA[i].X >= 0f && spreadA[i].Y >= 0f, "Ashford view px non-negative " + a.Landmarks[i].Id);
            // unbounded: a cluster far outside the 352 x 190 map box is still spread (no clamp near the map edges)
            MinimapLayout far = new MinimapLayout { WorldMinX = 0f, WorldMaxX = 600f, WorldMinZ = 0f, WorldMaxZ = 400f };
            far.Landmarks.Add(new MinimapLandmark("far_a", "A", "A", "store", "crate", 500f, 300f, true, MinimapFormat.CatRetail));
            far.Landmarks.Add(new MinimapLandmark("far_b", "B", "B", "store", "crate", 500.5f, 300f, true, MinimapFormat.CatRetail));
            List<MinimapPoint> farSpread = MinimapFormat.ViewPlaceMarkersSpread(far);
            Assert.AreEqual(MinimapFormat.ViewPoint(far, 500f, 300f).X, farSpread[0].X, 0.0001f, "first far landmark stays put");
            Assert.IsTrue(farSpread[1].X > 352f && farSpread[1].Y > 190f, "far cluster spread outside the map box (no clamp)");
            Assert.IsTrue(MinimapFormat.Distance(farSpread[0], farSpread[1]) >= sep - 0.05f, "far pair separated");

            // sep <= 0 -> raw positions; null layout -> empty
            List<MinimapPoint> noSpread = MinimapFormat.ViewPlaceMarkersSpread(g, MinimapFormat.ViewPxPerMetre, 0f);
            for (int i = 0; i < noSpread.Count; i++)
                Assert.AreEqual(raw[i].X, noSpread[i].X, 0.0001f, "sep 0 keeps raw X " + i);
            for (int i = 0; i < noSpread.Count; i++)
                Assert.AreEqual(raw[i].Y, noSpread[i].Y, 0.0001f, "sep 0 keeps raw Y " + i);
            Assert.AreEqual(0, MinimapFormat.ViewPlaceMarkersSpread(null).Count, "null layout -> empty");
            // custom scale: isolated landmark uses pxPerMetre
            List<MinimapPoint> half = MinimapFormat.ViewPlaceMarkersSpread(a, 1.1f, 27f);
            Assert.AreEqual(rawA[spur].X * 0.5f, half[spur].X, 0.01f, "custom pxPerMetre scales the view point");
            // monotonic: a smaller separation never produces a larger shift for the isolated spur
            Assert.AreEqual(rawA[spur].X, MinimapFormat.ViewPlaceMarkersSpread(a, MinimapFormat.ViewPxPerMetre, 10f)[spur].X, 0.0001f, "isolated stays unmoved at any separation");
        }

        [Test]
        public void ViewMarkers_Dashes_AndWaterStyle()
        {
            MinimapLayout[] all = { Minimaps.Ashford, Minimaps.CityB, Minimaps.GrandAshford };
            for (int k = 0; k < all.Length; k++)
            {
                MinimapLayout l = all[k];
                List<MinimapPoint> pts = MinimapFormat.ViewPlaceMarkers(l);
                Assert.AreEqual(l.Landmarks.Count, pts.Count, l.CityId + " one view marker per landmark");
                for (int i = 0; i < pts.Count; i++)
                {
                    MinimapLandmark lm = l.Landmarks[i];
                    MinimapPoint p = MinimapFormat.ViewPoint(l, lm.WorldX, lm.WorldZ);
                    Assert.AreEqual(p.X, pts[i].X, 0.0001f, lm.Id + " view marker X = ViewPoint");
                    Assert.AreEqual(p.Y, pts[i].Y, 0.0001f, lm.Id + " view marker Y = ViewPoint");
                }
            }
            // no de-overlap: two close Ashford stores keep their true world separation in view px
            MinimapLayout a = Minimaps.Ashford;
            List<MinimapPoint> apts = MinimapFormat.ViewPlaceMarkers(a);
            int vi = a.Landmarks.FindIndex(m => m.Id == "ashford_vape_kiosk");
            int ci = a.Landmarks.FindIndex(m => m.Id == "ashford_chop_shop");
            Assert.AreEqual((97.0f - 93.2f) * 2.2f, apts[ci].X - apts[vi].X, 0.001f, "vape kiosk / chop shop keep their true 3.8 m gap (no nudging)");
            Assert.AreEqual((19.2f - 19.0f) * 2.2f, apts[ci].Y - apts[vi].Y, 0.001f, "north-up map: a larger Z (chop z=19.0 < vape z=19.2) sits lower (bigger Y)");
            Assert.AreEqual(0, MinimapFormat.ViewPlaceMarkers(null).Count, "null layout -> empty");

            // ViewRoadDashes: same 9 / 7 / 2 px dash rhythm, in unclamped view px
            MinimapBlock main = a.Blocks.Find(b => b.Kind == "road" && b.Label == "MAIN ST");
            Assert.IsNotNull(main);
            float x0, y0, x1, y1;
            MinimapFormat.ViewBlock(a, main, 2.2f, out x0, out y0, out x1, out y1);
            Assert.AreEqual(120f * 2.2f, x1 - x0, 0.01f, "Main Street 120 m = 264 view px");
            Assert.AreEqual(12f * 2.2f, y1 - y0, 0.01f, "Main Street 12 m = 26.4 view px");
            List<MinimapRect> dashes = MinimapFormat.ViewRoadDashes(a, main);
            Assert.AreEqual(16, dashes.Count, "264 px -> 16 dashes (9 + 7 = 16 px pitch)");
            for (int i = 0; i < dashes.Count; i++)
            {
                MinimapRect d = dashes[i];
                Assert.AreEqual(9f, d.W, 0.001f, "dash 9 px long");
                Assert.AreEqual(2f, d.H, 0.001f, "dash 2 px thick");
                Assert.IsTrue(d.X >= x0 && d.X + d.W <= x1, "dash inside the block view rect X");
                Assert.IsTrue(d.Y > y0 && d.Y + d.H < y1, "dash in the road's middle band");
                Assert.AreEqual((y0 + y1) * 0.5f, d.Y + d.H * 0.5f, 0.01f, "dash centred on the road");
                if (i > 0) Assert.AreEqual(16f, d.X - dashes[i - 1].X, 0.01f, "dash pitch 9 + 7 = 16 px");
            }
            // vertical road -> vertical dashes; short road -> none; non-road / null -> none
            MinimapLayout synth = new MinimapLayout { WorldMinX = 0f, WorldMaxX = 100f, WorldMinZ = 0f, WorldMaxZ = 100f };
            MinimapBlock vroad = new MinimapBlock("road", 40f, 0f, 46f, 60f, "UP");
            MinimapBlock shortRoad = new MinimapBlock("road", 0f, 0f, 10f, 3f, "SHORT");
            synth.Blocks.Add(vroad);
            synth.Blocks.Add(shortRoad);
            List<MinimapRect> vert = MinimapFormat.ViewRoadDashes(synth, vroad);
            Assert.IsTrue(vert.Count >= 6, "vertical road gets vertical dashes");
            for (int i = 0; i < vert.Count; i++)
            {
                Assert.AreEqual(2f, vert[i].W, 0.001f, "vertical dash 2 px wide");
                Assert.AreEqual(9f, vert[i].H, 0.001f, "vertical dash 9 px tall");
                Assert.AreEqual(43f * 2.2f, vert[i].X + vert[i].W * 0.5f, 0.01f, "vertical dash centred on the road X");
            }
            Assert.AreEqual(0, MinimapFormat.ViewRoadDashes(synth, shortRoad).Count, "short road (< DashMinSpan view px) gets no dashes");
            MinimapBlock spur = a.Blocks.Find(b => b.Kind == "building" && b.X0 == 6f);
            Assert.AreEqual(0, MinimapFormat.ViewRoadDashes(a, spur).Count, "buildings get no centre line");
            Assert.AreEqual(0, MinimapFormat.ViewRoadDashes(a, null).Count);
            Assert.AreEqual(0, MinimapFormat.ViewRoadDashes(null, main).Count);
            // cap 64 dashes per block
            MinimapLayout big = new MinimapLayout { WorldMinX = 0f, WorldMaxX = 4000f, WorldMinZ = 0f, WorldMaxZ = 100f };
            MinimapBlock huge = new MinimapBlock("road", 0f, 0f, 3000f, 10f, "HUGE");
            big.Blocks.Add(huge);
            Assert.AreEqual(64, MinimapFormat.ViewRoadDashes(big, huge).Count, "dashes capped at 64 per road");

            // water kind: colour + no outline
            Assert.AreEqual("water", MinimapFormat.KindWater);
            Assert.AreEqual("#1E3A4F", MinimapFormat.ColorWater);
            Assert.AreEqual("#1E3A4F", MinimapFormat.BlockColor(MinimapFormat.KindWater), "water block colour");
            Assert.AreEqual("", MinimapFormat.BlockOutline(MinimapFormat.KindWater), "water has no outline");
            Assert.AreEqual(1f, MinimapFormat.BlockAlpha(MinimapFormat.KindWater), 0f, "water fill opaque");
            Assert.IsTrue(Minimaps.GrandAshford.Blocks.Exists(b => b.Kind == MinimapFormat.KindWater && b.X1 - b.X0 == 640f), "the 640 m bay is a KindWater block");
        }

        [Test]
        public void ResolveView_AshfordBecomesGrandTown_ResolveUntouched()
        {
            Assert.AreSame(Minimaps.GrandAshford, MinimapFormat.ResolveView("ashford", "City_Ashford"), "City_Ashford -> Grand Town");
            Assert.AreSame(Minimaps.GrandAshford, MinimapFormat.ResolveView("ashford", ""), "no scene + ashford -> Grand Town");
            Assert.AreSame(Minimaps.GrandAshford, MinimapFormat.ResolveView("unknown", null), "unknown city -> Ashford -> Grand Town");
            Assert.AreSame(Minimaps.CityB, MinimapFormat.ResolveView("city_b", "City_B"), "City_B stays CityB");
            Assert.AreSame(Minimaps.CityB, MinimapFormat.ResolveView("city_b", ""), "city_b id stays CityB");
            Assert.AreSame(Minimaps.CityB, MinimapFormat.ResolveView("ashford", "City_B"), "scene City_B wins over a stale city id");
            Assert.AreSame(Minimaps.GrandAshford, MinimapFormat.ResolveView("city_b", "City_Ashford"), "scene City_Ashford wins -> Grand Town");
            Assert.IsNull(MinimapFormat.ResolveView("city_b", "City_Millport"), "other scene -> null");
            Assert.IsNull(MinimapFormat.ResolveView("ashford", "Some_Test_Scene"), "unknown scene -> null");
            // Resolve itself untouched (legacy whole-map layout)
            Assert.AreSame(Minimaps.Ashford, MinimapFormat.Resolve("ashford", "City_Ashford"), "Resolve still returns the 120 x 60 Ashford");
            Assert.AreSame(Minimaps.Ashford, MinimapFormat.Resolve("ashford", ""), "Resolve city id");
            Assert.AreSame(Minimaps.CityB, MinimapFormat.Resolve("city_b", "City_B"));
            Assert.IsNull(MinimapFormat.Resolve("ashford", "Some_Test_Scene"));
            Assert.AreNotSame(Minimaps.Ashford, Minimaps.GrandAshford, "Grand Town is its own layout");
        }

        [Test]
        public void BuildProceduralLayout_F1Cities()
        {
            Assert.IsNull(MinimapFormat.BuildProceduralLayout(null, 0f, 0f), "null layout -> null");
            string[] ids = { "millport", "new_york" };
            int[] tiers = { 3, 8 };
            float originX = 0f, originZ = 400f;
            for (int t = 0; t < ids.Length; t++)
            {
                GeneratedCityLayout gen = F1CityGenerator.Generate(ids[t], tiers[t]);
                MinimapLayout l = MinimapFormat.BuildProceduralLayout(gen, originX, originZ);
                Assert.IsNotNull(l, ids[t] + " layout built");
                Assert.AreEqual(ids[t], l.CityId, "city id");
                Assert.AreEqual(MinimapFormat.ProceduralCityLabel(ids[t]), l.CityLabel, "pretty city label");
                float halfW = gen.totalWidth * 0.5f + 12f;
                float halfD = gen.totalDepth * 0.5f + 12f;
                Assert.AreEqual(originX - halfW, l.WorldMinX, 0.001f, "world min X = originX - (totalWidth/2 + 12)");
                Assert.AreEqual(originX + halfW, l.WorldMaxX, 0.001f, "world max X = originX + (totalWidth/2 + 12)");
                Assert.AreEqual(originZ - halfD, l.WorldMinZ, 0.001f, "world min Z = originZ - (totalDepth/2 + 12)");
                Assert.AreEqual(originZ + halfD, l.WorldMaxZ, 0.001f, "world max Z = originZ + (totalDepth/2 + 12)");

                MinimapBlock ground = l.Blocks[0];
                Assert.AreEqual(MinimapFormat.KindGrass, ground.Kind, "first block is ground");
                Assert.AreEqual(l.WorldMinX, ground.X0, 0.001f);
                Assert.AreEqual(l.WorldMaxX, ground.X1, 0.001f);
                Assert.AreEqual(l.WorldMinZ, ground.Z0, 0.001f);
                Assert.AreEqual(l.WorldMaxZ, ground.Z1, 0.001f, "grass covers the whole world bounds");

                int roads = 0, buildings = 0, plazas = 0;
                for (int i = 0; i < l.Blocks.Count; i++)
                {
                    MinimapBlock b = l.Blocks[i];
                    Assert.IsTrue(b.Kind == "grass" || b.Kind == "road" || b.Kind == "building" || b.Kind == "sidewalk", ids[t] + " block kind " + b.Kind);
                    Assert.IsTrue(b.X1 > b.X0 && b.Z1 > b.Z0, ids[t] + " block " + i + " positive size");
                    Assert.IsTrue(b.X0 >= l.WorldMinX - 0.001f && b.X1 <= l.WorldMaxX + 0.001f, ids[t] + " block " + i + " inside X bounds");
                    Assert.IsTrue(b.Z0 >= l.WorldMinZ - 0.001f && b.Z1 <= l.WorldMaxZ + 0.001f, ids[t] + " block " + i + " inside Z bounds");
                    if (b.Kind == "road")
                    {
                        roads++;
                        Assert.IsFalse(string.IsNullOrEmpty(b.Label), ids[t] + " road " + i + " label");
                        Assert.IsTrue(b.Label.Length <= 12, "road label '" + b.Label + "' <= 12 chars");
                        Assert.AreEqual(b.Label, b.Label.ToUpperInvariant(), "road label uppercase");
                    }
                    else
                    {
                        if (b.Kind == "building") buildings++;
                        if (b.Kind == "sidewalk") plazas++;
                        Assert.AreEqual("", b.Label, ids[t] + " non-road block has no label");
                    }
                }
                Assert.AreEqual(gen.roads.Count, roads, ids[t] + " one road block per RoadArterySpec");
                Assert.AreEqual(gen.buildings.Count, buildings, ids[t] + " one building block per CityBuildingSpec");
                Assert.AreEqual(1, plazas, ids[t] + " one central plaza (KindSidewalk)");
                MinimapBlock plaza = l.Blocks.Find(b => b.Kind == MinimapFormat.KindSidewalk);
                Assert.AreEqual(originX - gen.plazaHalfSize, plaza.X0, 0.01f, "plaza X0 = origin - plazaHalfSize");
                Assert.AreEqual(originZ + gen.plazaHalfSize, plaza.Z1, 0.01f, "plaza Z1 = origin + plazaHalfSize");

                // world coords = origin + local for roads and buildings
                RoadArterySpec r0 = gen.roads[0];
                float hw = r0.width * 0.5f, hl = r0.length * 0.5f;
                float ex0 = r0.isEastWest ? originX - hl : originX + r0.centerCoord - hw;
                float ex1 = r0.isEastWest ? originX + hl : originX + r0.centerCoord + hw;
                float ez0 = r0.isEastWest ? originZ + r0.centerCoord - hw : originZ - hl;
                float ez1 = r0.isEastWest ? originZ + r0.centerCoord + hw : originZ + hl;
                Assert.IsTrue(l.Blocks.Exists(b => b.Kind == "road" && Math.Abs(b.X0 - ex0) < 0.01f && Math.Abs(b.X1 - ex1) < 0.01f
                    && Math.Abs(b.Z0 - ez0) < 0.01f && Math.Abs(b.Z1 - ez1) < 0.01f), ids[t] + " first artery rect = origin + local");
                RoadArterySpec ew = gen.roads.Find(r => r.isEastWest);
                Assert.IsNotNull(ew, ids[t] + " has an east-west artery");
                float ewHw = ew.width * 0.5f, ewHl = ew.length * 0.5f;
                Assert.IsTrue(l.Blocks.Exists(b => b.Kind == "road" && Math.Abs(b.X0 - (originX - ewHl)) < 0.01f && Math.Abs(b.X1 - (originX + ewHl)) < 0.01f
                    && Math.Abs(b.Z0 - (originZ + ew.centerCoord - ewHw)) < 0.01f && Math.Abs(b.Z1 - (originZ + ew.centerCoord + ewHw)) < 0.01f),
                    ids[t] + " east-west artery rect = origin + local (runs along X)");
                CityBuildingSpec bs = gen.buildings[gen.buildings.Count / 2];
                float bcx = originX + bs.worldX, bcz = originZ + bs.worldZ;
                Assert.IsTrue(l.Blocks.Exists(b => b.Kind == "building" && Math.Abs(b.X0 - (bcx - bs.width * 0.5f)) < 0.01f
                    && Math.Abs(b.X1 - (bcx + bs.width * 0.5f)) < 0.01f && Math.Abs(b.Z0 - (bcz - bs.depth * 0.5f)) < 0.01f
                    && Math.Abs(b.Z1 - (bcz + bs.depth * 0.5f)) < 0.01f), ids[t] + " building block = origin + worldX/worldZ +- half size");

                // landmarks: one per district + the supply hub
                Assert.AreEqual(gen.districts.Count + 1, l.Landmarks.Count, ids[t] + " one landmark per district + supply");
                for (int d = 0; d < gen.districts.Count; d++)
                {
                    DistrictZoneSpec zone = gen.districts[d];
                    MinimapLandmark lm = l.Find("f1_" + zone.id);
                    Assert.IsNotNull(lm, ids[t] + " district landmark f1_" + zone.id);
                    Assert.AreEqual(MinimapFormat.ShortDistrictLabel(zone.id, zone.name), lm.Label, zone.id + " short district label");
                    Assert.IsTrue(lm.Label.Length > 0 && lm.Label.Length <= MinimapFormat.LegendMaxLabelChars, zone.id + " label fits a legend chip");
                    Assert.AreEqual("store", lm.Kind, zone.id + " kind");
                    Assert.AreEqual("crate", lm.IconId, zone.id + " icon");
                    Assert.IsTrue(lm.IsStore, zone.id + " isStore");
                    Assert.AreEqual(MinimapFormat.CatRetail, lm.Category, zone.id + " category");
                    Assert.AreEqual(originX + zone.centerX, lm.WorldX, 0.01f, zone.id + " landmark X = origin + centerX");
                    Assert.AreEqual(originZ + zone.centerZ, lm.WorldZ, 0.01f, zone.id + " landmark Z = origin + centerZ");
                }
                MinimapLandmark supply = l.Find("f1_supply");
                Assert.IsNotNull(supply, ids[t] + " supply hub landmark");
                Assert.AreEqual("Supply Store", supply.Label);
                Assert.AreEqual("store", supply.Kind);
                Assert.AreEqual("crate", supply.IconId);
                Assert.IsTrue(supply.IsStore);
                Assert.AreEqual(MinimapFormat.CatRetail, supply.Category);
                Assert.AreEqual(originX, supply.WorldX, 0.001f, "supply hub at the plaza centre X");
                Assert.AreEqual(originZ, supply.WorldZ, 0.001f, "supply hub at the plaza centre Z");

                // every landmark inside bounds, unique ids, label non-empty; icons on disk
                string icons = FindIconsDir();
                HashSet<string> lmIds = new HashSet<string>();
                for (int i = 0; i < l.Landmarks.Count; i++)
                {
                    MinimapLandmark m = l.Landmarks[i];
                    Assert.IsTrue(lmIds.Add(m.Id), ids[t] + " duplicate landmark id " + m.Id);
                    Assert.IsFalse(string.IsNullOrEmpty(m.Label), m.Id + " label");
                    Assert.IsTrue(m.WorldX > l.WorldMinX && m.WorldX < l.WorldMaxX, m.Id + " X inside world bounds");
                    Assert.IsTrue(m.WorldZ > l.WorldMinZ && m.WorldZ < l.WorldMaxZ, m.Id + " Z inside world bounds");
                    if (icons != null) Assert.IsTrue(File.Exists(Path.Combine(icons, IconSpritesFile(m.IconId))), m.Id + " icon on disk: " + m.IconId);
                }
            }
            // two specs really differ (different sizes), both build
            GeneratedCityLayout mill = F1CityGenerator.Generate("millport", 3);
            GeneratedCityLayout ny = F1CityGenerator.Generate("new_york", 8);
            Assert.AreNotEqual(mill.totalWidth, ny.totalWidth, "different city sizes");
            Assert.AreNotEqual(mill.buildings.Count, ny.buildings.Count, "different building counts");
            MinimapLayout millMap = MinimapFormat.BuildProceduralLayout(mill, 0f, 400f);
            MinimapLayout nyMap = MinimapFormat.BuildProceduralLayout(ny, 0f, 400f);
            Assert.IsTrue(nyMap.Blocks.Count > millMap.Blocks.Count, "New York has more blocks than Millport");
            Assert.AreEqual("Millport", millMap.CityLabel);
            Assert.AreEqual("New York", nyMap.CityLabel);

            // pretty city names + fallback
            Assert.AreEqual("Millport", MinimapFormat.ProceduralCityLabel("millport"));
            Assert.AreEqual("St. Jude Parish", MinimapFormat.ProceduralCityLabel("st_jude"));
            Assert.AreEqual("Timberline", MinimapFormat.ProceduralCityLabel("timberline"));
            Assert.AreEqual("Cedar Crest", MinimapFormat.ProceduralCityLabel("cedar_crest"));
            Assert.AreEqual("Caldera City", MinimapFormat.ProceduralCityLabel("caldera"));
            Assert.AreEqual("New York", MinimapFormat.ProceduralCityLabel("new_york"));
            Assert.AreEqual("Red Mesa", MinimapFormat.ProceduralCityLabel("red_mesa"));
            Assert.AreEqual("Test Town", MinimapFormat.ProceduralCityLabel("test_town"), "unknown id -> Title-case");
            Assert.AreEqual("Procedural City", MinimapFormat.ProceduralCityLabel(null));
        }

        [Test]
        public void SourceGuards_MinimapHudUI_PlayerCentredView()
        {
            string path = FindProjectFile("Assets/_Project/Scripts/UI/MinimapHudUI.cs");
            Assert.IsNotNull(path, "MinimapHudUI.cs found from the test working directory");
            string code = File.ReadAllText(path);

            // world container + view scale + clipping
            Assert.IsTrue(code.Contains("public const string WorldName = \"HUD_Minimap_World\";"), "world container name");
            Assert.IsTrue(code.Contains("public const float ViewPxPerMetre = MinimapFormat.ViewPxPerMetre;"), "HUD uses the shared view scale");
            string ensureBuilt = MethodBody(code, "private void EnsureBuilt()", "private void BuildContent(");
            int iMap = ensureBuilt.IndexOf("_map = UiKit.MakeSizedImage(_root, MapName", StringComparison.Ordinal);
            int iMask = ensureBuilt.IndexOf("UiKit.EnsureMask(_map.gameObject);", StringComparison.Ordinal);
            Assert.IsTrue(iMap >= 0 && iMask > iMap, "RectMask2D added to HUD_Minimap_Map once in EnsureBuilt, after _map is created");

            // view build order: _world -> blocks/dashes/labels/markers -> player -> outline -> compass -> legend
            string build = MethodBody(code, "private void BuildContent(MinimapLayout layout)", "private void BuildBlocks(MinimapLayout layout)");
            int iWorld = build.IndexOf("_world = UiKit.RectOf(UiKit.NewUiObject(WorldName, _map.transform));", StringComparison.Ordinal);
            int iPlace = build.IndexOf("UiKit.Place(_world, 0f, 1f, 0f, 1f, 0f, 0f, 0f, 0f);", StringComparison.Ordinal);
            int iMarkerParent = build.IndexOf("_markerParent = _world;", StringComparison.Ordinal);
            int iViewPts = build.IndexOf("MinimapFormat.ViewPlaceMarkersSpread(layout, MinimapFormat.ViewPxPerMetre)", StringComparison.Ordinal);
            int iAnchor = build.IndexOf("BuildMarkerAnchors(layout, pts);", StringComparison.Ordinal);
            int iMarkersCall = build.IndexOf("BuildMarkers(layout, pts);", StringComparison.Ordinal);
            int iPlayer = build.IndexOf("BuildPlayerMarker();", StringComparison.Ordinal);
            int iOutline = build.IndexOf("_mapOutline = UiKit.MakeStretchedImage(_map.transform", StringComparison.Ordinal);
            Assert.IsTrue(iWorld >= 0 && iPlace > iWorld, "_world created as a top-left anchored child of HUD_Minimap_Map");
            Assert.IsTrue(iMarkerParent > iPlace && iMarkerParent < iViewPts, "_markerParent set to _world before BuildMarkers");
            Assert.IsTrue(iViewPts >= 0, "view markers come from MinimapFormat.ViewPlaceMarkersSpread (de-overlapped)");
            Assert.IsTrue(iAnchor > iViewPts && iMarkersCall > iAnchor, "true-position anchors built after the spread list and before the marker chips");
            Assert.IsTrue(iPlayer > iViewPts, "player marker appended after the world content");
            Assert.IsTrue(iOutline > iPlayer, "map outline added after the player marker (as before)");
            Assert.IsTrue(build.Contains("BuildHeroLabels(") == false || build.IndexOf("BuildHeroLabels(layout, pts);", StringComparison.Ordinal) > iOutline,
                "hero labels only in the legacy else branch");
            int iElse = build.IndexOf("else", StringComparison.Ordinal);
            Assert.IsTrue(iElse > 0 && build.IndexOf("List<MinimapPoint> pts = MinimapFormat.PlaceMarkers(layout, MapWidth, MapHeight, MinimapFormat.MapPad, MinimapFormat.MarkerMinSeparation);", StringComparison.Ordinal) > iElse,
                "legacy whole-map placement kept in the else branch");

            // blocks / dashes / labels / markers in unclamped view px
            string blocks = MethodBody(code, "private void BuildBlocks(MinimapLayout layout)", "private void BuildRoadDashes(MinimapLayout layout)");
            Assert.AreEqual(2, CountOf(blocks, "MinimapFormat.ViewBlock(layout, b, MinimapFormat.ViewPxPerMetre, out x0, out y0, out x1, out y1)"), "edge + fill rects from ViewBlock");
            Assert.IsFalse(blocks.Contains("ProjectBlock("), "blocks no longer use the whole-map projection");
            Assert.IsFalse(blocks.Contains("ClampRectToMap"), "view blocks are not clamped to the map box (the mask clips)");
            string dashes = MethodBody(code, "private void BuildRoadDashes(MinimapLayout layout)", "private void BuildRoadLabels(MinimapLayout layout)");
            Assert.IsTrue(dashes.Contains("MinimapFormat.ViewRoadDashes(layout, b, MinimapFormat.ViewPxPerMetre)"), "road dashes from ViewRoadDashes");
            string labels = MethodBody(code, "private void BuildRoadLabels(MinimapLayout layout)", "private void BuildCompass()");
            Assert.IsTrue(labels.Contains("MinimapFormat.ViewBlock(layout, b, MinimapFormat.ViewPxPerMetre, out x0, out y0, out x1, out y1)"), "road labels placed in view px");
            Assert.IsTrue(labels.Contains("MinimapFormat.RoadLabelCharWidth") && labels.Contains("MinimapFormat.RoadLabelPadding"), "road label fit uses the shared char width / padding");
            string markers = MethodBody(code, "private void BuildMarkers(MinimapLayout layout, List<MinimapPoint> pts)", "private void BuildHeroLabels(");
            Assert.IsTrue(markers.Contains("UiKit.NewUiObject(node, markerParent)"), "markers parented under _world via _markerParent");
            string anchors = MethodBody(code, "private void BuildMarkerAnchors(MinimapLayout layout, List<MinimapPoint> pts)", "private void BuildCompass()");
            Assert.IsTrue(anchors.Contains("MinimapFormat.ViewPoint(layout, lm.WorldX, lm.WorldZ, MinimapFormat.ViewPxPerMetre)"), "anchor dot sits at the TRUE ViewPoint");
            Assert.IsTrue(anchors.Contains("MinimapFormat.Distance(pts[i], raw) <= MarkerAnchorMinShift"), "anchor only for chips displaced > 2 px");
            Assert.IsTrue(anchors.Contains("MarkerAnchorPrefix + lm.Id"), "anchor node HUD_Minimap_MarkerAnchor_<id>");
            Assert.IsTrue(anchors.Contains("UiKit.MakeSizedImage(markerParent, MarkerAnchorPrefix + lm.Id, UiKit.Disc(), tint,"), "anchor is a ui_disc parented to _world under the chips");
            Assert.IsTrue(anchors.Contains("HexColor(MinimapFormat.CategoryColor(category), MarkerAnchorAlpha)"), "anchor dot in the category colour at alpha 0.9");
            Assert.IsFalse(anchors.Contains("Project("), "anchor uses view px, not the whole-map projection");
            Assert.IsTrue(code.Contains("public const string MarkerAnchorPrefix = " + (char)34 + "HUD_Minimap_MarkerAnchor_" + (char)34 + ";"), "anchor node prefix constant");
            Assert.IsTrue(code.Contains("public const float MarkerAnchorSize = 6f;"), "anchor dot 6 px");
            Assert.IsTrue(code.Contains("public const float MarkerAnchorAlpha = 0.9f;"), "anchor alpha 0.9");
            Assert.IsTrue(code.Contains("public const float MarkerAnchorMinShift = 2f;"), "anchor threshold 2 px");

            // player marker fixed at the map centre, world container scrolled by ViewOffset
            string update = MethodBody(code, "private void UpdatePlayerMarker()", "private MarkerNodes FindMarker(");
            Assert.IsTrue(update.Contains("MinimapPoint off = MinimapFormat.ViewOffset(_layout, pos.x, pos.z, MapWidth, MapHeight, MinimapFormat.ViewPxPerMetre);"), "world offset from ViewOffset");
            Assert.IsTrue(update.Contains("_world.anchoredPosition = worldWant;"), "world container scrolled under the player");
            Assert.IsTrue(update.Contains("_viewOffsetApplied != worldWant"), "world scroll is change-guarded");
            Assert.IsTrue(update.Contains("_playerPoint.X = MapWidth * 0.5f;"), "player point = map centre X");
            Assert.IsTrue(update.Contains("_playerPoint.Y = MapHeight * 0.5f;"), "player point = map centre Y");
            Assert.IsTrue(update.Contains("Vector2 want = new Vector2(MapWidth * 0.5f, -MapHeight * 0.5f);"), "player arrow fixed at the map centre");
            Assert.IsFalse(update.Contains("MinimapFormat.PlayerPoint("), "player no longer clamped to the map edge");

            // resets
            string clearMap = MethodBody(code, "private void ClearMapChildren()", "private void ClearLegendChildren()");
            Assert.IsTrue(clearMap.Contains("_world = null;"), "ClearMapChildren nulls _world");
            Assert.IsTrue(clearMap.Contains("_markerParent = null;"), "ClearMapChildren nulls _markerParent");
            Assert.IsTrue(clearMap.Contains("_viewOffsetValid = false;"), "ClearMapChildren resets the cached offset flag");

            // layout resolution: procedural F1 towns + ResolveView; City_B scene still wins
            Assert.IsTrue(code.Contains("MinimapFormat.ResolveView(gm.State.player.currentCityId, sceneName)"), "ResolveView for authored towns");
            Assert.IsTrue(code.Contains("Underlord.Gameplay.ProceduralCityBuilder proc = Underlord.Gameplay.ProceduralCityBuilder.Instance;"), "ProceduralCityBuilder.Instance lookup (no FindObjectOfType)");
            Assert.IsTrue(code.Contains("proc != null && proc.IsInProceduralCity && proc.ActiveLayout != null && sceneName != Minimaps.SceneRedMesa"), "procedural city layout unless the City_B scene wins");
            Assert.IsTrue(code.Contains("Underlord.Gameplay.ProceduralCityBuilder.ProceduralOrigin.x") && code.Contains("Underlord.Gameplay.ProceduralCityBuilder.ProceduralOrigin.z"), "procedural world origin");
            Assert.IsTrue(code.Contains("_proceduralLayout = MinimapFormat.BuildProceduralLayout(gen, ox, oz);"), "procedural layout built through MinimapFormat.BuildProceduralLayout");
            Assert.IsTrue(code.Contains("private MinimapLayout _proceduralLayout;"), "procedural layout cached");
        }

        private static int CountOf(string text, string needle)
        {
            int n = 0, i = 0;
            while ((i = text.IndexOf(needle, i, StringComparison.Ordinal)) >= 0) { n++; i += needle.Length; }
            return n;
        }
    }
}
#endif
