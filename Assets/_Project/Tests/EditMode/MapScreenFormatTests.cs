#if UNITY_EDITOR
// UNITY_EDITOR guard (same as PhoneTabsFormatTests): MapScreenFormat lives in
// Scripts/Gameplay/Economy/MapScreenFormat.cs (namespace Underlord.UI, assembly UL.Gameplay, BCL only).
// Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay assembly, so this
// file is compiled out there; Tools/WarRoomVerifier + Unity's EditMode Test Runner compile it in.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure tests for MapScreenFormat (corridor map nodes, details panel, corridor geometry, city view).</summary>
    [TestFixture]
    public class MapScreenFormatTests
    {
        [Test]
        public void Copy_Constants()
        {
            Assert.AreEqual("HEARTLAND CORRIDOR", MapScreenFormat.Title);
            Assert.AreEqual("You are here", MapScreenFormat.CurrentLabel);
            Assert.AreEqual("Unlocked", MapScreenFormat.UnlockedLabel);
            Assert.AreEqual("Locked — unlocks at level ", MapScreenFormat.LockedPrefix);
            Assert.AreEqual("[A/D] select · [Enter] travel · [C] city · [Esc] back", MapScreenFormat.MapHint);
            Assert.AreEqual("[W/S] scroll · [C] map · [Esc] back", MapScreenFormat.CityHint);
            Assert.AreEqual("[Enter] Travel", MapScreenFormat.TravelAction);
            Assert.AreEqual("Travelling…", MapScreenFormat.TravelingLine);
            Assert.AreEqual("Jailed — cannot travel", MapScreenFormat.JailedLine);
            Assert.AreEqual("—", MapScreenFormat.NoneMark);
            Assert.AreEqual("Owned", MapScreenFormat.SiteOwned);
            Assert.AreEqual("For sale", MapScreenFormat.SiteForSale);
            Assert.AreEqual("Other", MapScreenFormat.SiteOther);
        }

        [Test]
        public void Tone_CurrentWinsOverUnlocked()
        {
            Assert.AreEqual(MapNodeTone.Current, MapScreenFormat.NodeToneOf(true, true));
            Assert.AreEqual(MapNodeTone.Current, MapScreenFormat.NodeToneOf(true, false));
            Assert.AreEqual(MapNodeTone.Unlocked, MapScreenFormat.NodeToneOf(false, true));
            Assert.AreEqual(MapNodeTone.Locked, MapScreenFormat.NodeToneOf(false, false));
        }

        [Test]
        public void TierTag_ClampsToAtLeastOne()
        {
            Assert.AreEqual("T1", MapScreenFormat.TierTag(1));
            Assert.AreEqual("T3", MapScreenFormat.TierTag(3));
            Assert.AreEqual("T8", MapScreenFormat.TierTag(8));
            Assert.AreEqual("T1", MapScreenFormat.TierTag(0));
            Assert.AreEqual("T1", MapScreenFormat.TierTag(-5));
        }

        [Test]
        public void SiteCountTag_Clamps()
        {
            Assert.AreEqual("0/0", MapScreenFormat.SiteCountTag(0, 0));
            Assert.AreEqual("1/5", MapScreenFormat.SiteCountTag(1, 5));
            Assert.AreEqual("5/5", MapScreenFormat.SiteCountTag(5, 5));
            Assert.AreEqual("5/5", MapScreenFormat.SiteCountTag(9, 5));
            Assert.AreEqual("0/5", MapScreenFormat.SiteCountTag(-2, 5));
            Assert.AreEqual("0/0", MapScreenFormat.SiteCountTag(2, -5));
        }

        [Test]
        public void NodeLabel_SelectedAndPlain()
        {
            Assert.AreEqual("Ashford · T1 · 1/5", MapScreenFormat.NodeLabel("Ashford", 1, 1, 5, false));
            Assert.AreEqual("> Ashford · T1 · 1/5", MapScreenFormat.NodeLabel("Ashford", 1, 1, 5, true));
            Assert.AreEqual("Red Mesa · T2 · 0/3", MapScreenFormat.NodeLabel("  Red Mesa  ", 2, 0, 3, false));
            Assert.AreEqual("", MapScreenFormat.NodeLabel("", 1, 0, 1, true));
            Assert.AreEqual("", MapScreenFormat.NodeLabel(null, 1, 0, 1, false));
        }

        [Test]
        public void LockAndStateLabels()
        {
            Assert.AreEqual("Locked — unlocks at level 4", MapScreenFormat.LockLine(4));
            Assert.AreEqual("Locked — unlocks at level 1", MapScreenFormat.LockLine(0));
            Assert.AreEqual("You are here", MapScreenFormat.StateLabel(true, true, 1));
            Assert.AreEqual("You are here", MapScreenFormat.StateLabel(true, false, 3));
            Assert.AreEqual("Unlocked", MapScreenFormat.StateLabel(false, true, 2));
            Assert.AreEqual("Locked — unlocks at level 5", MapScreenFormat.StateLabel(false, false, 5));
        }

        [Test]
        public void DetailTitleAndSitesLine()
        {
            Assert.AreEqual("Ashford · T1", MapScreenFormat.DetailTitle("Ashford", 1));
            Assert.AreEqual("Millport · T3", MapScreenFormat.DetailTitle(" Millport ", 3));
            Assert.AreEqual(" · T2", MapScreenFormat.DetailTitle("", 2));
            Assert.AreEqual("Sites: 1/5 owned", MapScreenFormat.SitesLine(1, 5));
            Assert.AreEqual("Sites: 0/0 owned", MapScreenFormat.SitesLine(-3, 0));
        }

        [Test]
        public void WantedAndHeatLines()
        {
            Assert.AreEqual("", MapScreenFormat.WantedLabel(false, false));
            Assert.AreEqual("Wanted", MapScreenFormat.WantedLabel(true, false));
            Assert.AreEqual("Wanted: dead or alive", MapScreenFormat.WantedLabel(true, true));
            Assert.AreEqual("Wanted: dead or alive", MapScreenFormat.WantedLabel(false, true));
            Assert.AreEqual("Heat 20", MapScreenFormat.HeatLine(20, ""));
            Assert.AreEqual("Heat 20 · Wanted", MapScreenFormat.HeatLine(20, "Wanted"));
            Assert.AreEqual("Heat 0 · Wanted: dead or alive", MapScreenFormat.HeatLine(-5, "Wanted: dead or alive"));
        }

        [Test]
        public void DistrictsLine_EmptyAndList()
        {
            Assert.AreEqual("Districts: —", MapScreenFormat.DistrictsLine(null));
            Assert.AreEqual("Districts: —", MapScreenFormat.DistrictsLine(new List<string>()));
            Assert.AreEqual("Districts: —", MapScreenFormat.DistrictsLine(new List<string> { "", "  " }));
            Assert.AreEqual("Districts: Downtown", MapScreenFormat.DistrictsLine(new List<string> { "Downtown" }));
            Assert.AreEqual("Districts: Downtown · The Strip", MapScreenFormat.DistrictsLine(new List<string> { "Downtown", "The Strip" }));
        }

        [Test]
        public void TravelActionLine_States()
        {
            Assert.AreEqual("[Enter] Travel", MapScreenFormat.TravelActionLine(true, false, false, false));
            Assert.AreEqual("Travelling…", MapScreenFormat.TravelActionLine(true, false, false, true));
            Assert.AreEqual("", MapScreenFormat.TravelActionLine(false, false, false, false));
            Assert.AreEqual("", MapScreenFormat.TravelActionLine(true, true, false, false));
            Assert.AreEqual("", MapScreenFormat.TravelActionLine(true, false, true, false));
        }

        [Test]
        public void RefusalLine_Precedence()
        {
            Assert.AreEqual("jailed until tick 90", MapScreenFormat.RefusalLine(false, true, "jailed until tick 90"));
            Assert.AreEqual("Jailed — cannot travel", MapScreenFormat.RefusalLine(false, true, ""));
            Assert.AreEqual("Locked — unlocks at level 4", MapScreenFormat.RefusalLine(false, false, "Locked — unlocks at level 4"));
            Assert.AreEqual("", MapScreenFormat.RefusalLine(true, true, ""));
            Assert.AreEqual("", MapScreenFormat.RefusalLine(false, false, "  "));
            Assert.AreEqual("", MapScreenFormat.RefusalLine(false, false, null));
        }

        [Test]
        public void DetailText_JoinsNonEmptyLines()
        {
            string text = MapScreenFormat.DetailText("Ashford · T1", "You are here", "Sites: 1/5 owned", "Heat 20 · Wanted",
                "Districts: Downtown", "", "");
            Assert.AreEqual("Ashford · T1\nYou are here\nSites: 1/5 owned\nHeat 20 · Wanted\nDistricts: Downtown", text);
            string withAction = MapScreenFormat.DetailText("Red Mesa · T2", "Unlocked", "Sites: 0/3 owned", "Heat 0", "Districts: —",
                "[Enter] Travel", "");
            Assert.AreEqual("Red Mesa · T2\nUnlocked\nSites: 0/3 owned\nHeat 0\nDistricts: —\n[Enter] Travel", withAction);
            string withRefusal = MapScreenFormat.DetailText("Millport · T3", "Locked — unlocks at level 3", "Sites: 0/2 owned", "Heat 5",
                "Districts: —", "", "Locked — unlocks at level 3");
            Assert.AreEqual("Millport · T3\nLocked — unlocks at level 3\nSites: 0/2 owned\nHeat 5\nDistricts: —\nLocked — unlocks at level 3", withRefusal);
            Assert.AreEqual("", MapScreenFormat.DetailText(null, "", " ", null, null, null, null));

            // 8-arg overload: the city trait row sits after heat and before districts
            string withTrait = MapScreenFormat.DetailText("Red Mesa · T2", "Unlocked", "Sites: 0/3 owned", "Heat 0",
                "Character: Boomtown — sale prices +15% · heat +15%", "Districts: —", "[Enter] Travel", "");
            Assert.AreEqual("Red Mesa · T2\nUnlocked\nSites: 0/3 owned\nHeat 0\nCharacter: Boomtown — sale prices +15% · heat +15%\nDistricts: —\n[Enter] Travel", withTrait);
            // an empty trait row is dropped like any other empty line (same as the 7-arg overload)
            string emptyTrait = MapScreenFormat.DetailText("Ashford · T1", "You are here", "Sites: 1/5 owned", "Heat 20 · Wanted",
                "", "Districts: Downtown", "", "");
            Assert.AreEqual("Ashford · T1\nYou are here\nSites: 1/5 owned\nHeat 20 · Wanted\nDistricts: Downtown", emptyTrait);
            // trait row with refusal + action keeps order: trait before districts before action before refusal
            string full = MapScreenFormat.DetailText("Millport · T3", "Locked — unlocks at level 3", "Sites: 0/2 owned", "Heat 5",
                "Character: Harbor Town — sale prices -5% · launder +25%", "Districts: —", "[Enter] Travel", "Locked — unlocks at level 3");
            Assert.AreEqual("Millport · T3\nLocked — unlocks at level 3\nSites: 0/2 owned\nHeat 5\nCharacter: Harbor Town — sale prices -5% · launder +25%\nDistricts: —\n[Enter] Travel\nLocked — unlocks at level 3", full);
        }

        [Test]
        public void TraitLine_FormatsCityIdentity()
        {
            Assert.AreEqual("Character: ", MapScreenFormat.TraitPrefix);
            Assert.AreEqual("No trait recorded.", MapScreenFormat.NoTraitLine);
            // the real CityTraitRules.LineFor shape (name + " — " + modifiers) is not repeated
            Assert.AreEqual("Character: Boomtown — sale prices +15% · heat +15%",
                MapScreenFormat.TraitLine("Boomtown", "Boomtown — sale prices +15% · heat +15%"));
            Assert.AreEqual("Character: Home Turf — heat -10% · XP +10%",
                MapScreenFormat.TraitLine("Home Turf", "Home Turf — heat -10% · XP +10%"));
            // name only (trait with no modifiers yet), line only, name + bare line, both empty
            Assert.AreEqual("Character: Quiet Parish", MapScreenFormat.TraitLine("Quiet Parish", ""));
            Assert.AreEqual("Character: Boomtown — sale prices +15%", MapScreenFormat.TraitLine("", "Boomtown — sale prices +15%"));
            Assert.AreEqual("Character: Foundry — sale prices +20%", MapScreenFormat.TraitLine(" Foundry ", "sale prices +20%"));
            Assert.AreEqual("Character: Boomtown — sale prices +15%", MapScreenFormat.TraitLine("Boomtown", "  Boomtown — sale prices +15%  "));
            Assert.AreEqual("Character: Big Apple", MapScreenFormat.TraitLine("Big Apple", null));
            Assert.AreEqual("No trait recorded.", MapScreenFormat.TraitLine("", ""));
            Assert.AreEqual("No trait recorded.", MapScreenFormat.TraitLine("   ", null));
            Assert.AreEqual("No trait recorded.", MapScreenFormat.TraitLine(null, null));
            // different name + line are joined with " — " (not doubled)
            Assert.AreEqual("Character: Boomtown — heat +15%", MapScreenFormat.TraitLine("Boomtown", "heat +15%"));
        }

        [Test]
        public void NodePosition_MapsAndClamps()
        {
            MapScreenPoint centre = MapScreenFormat.NodePosition(0.5f, 0.5f, 1000f, 600f, 50f);
            Assert.AreEqual(0f, centre.x, 0.001f);
            Assert.AreEqual(0f, centre.y, 0.001f);
            MapScreenPoint corner = MapScreenFormat.NodePosition(0f, 1f, 1000f, 600f, 0f);
            Assert.AreEqual(-500f, corner.x, 0.001f);
            Assert.AreEqual(300f, corner.y, 0.001f);
            MapScreenPoint padded = MapScreenFormat.NodePosition(1f, 0f, 1000f, 600f, 50f);
            Assert.AreEqual(450f, padded.x, 0.001f);
            Assert.AreEqual(-250f, padded.y, 0.001f);
            MapScreenPoint nan = MapScreenFormat.NodePosition(float.NaN, float.NaN, 1000f, 600f, 50f);
            Assert.AreEqual(0f, nan.x, 0.001f);
            Assert.AreEqual(0f, nan.y, 0.001f);
            MapScreenPoint clamped = MapScreenFormat.NodePosition(9f, -9f, 1000f, 600f, 0f);
            Assert.AreEqual(500f, clamped.x, 0.001f);
            Assert.AreEqual(-300f, clamped.y, 0.001f);
            MapScreenPoint noRoom = MapScreenFormat.NodePosition(0f, 1f, 100f, 100f, 500f);
            Assert.AreEqual(0f, noRoom.x, 0.001f);
            Assert.AreEqual(0f, noRoom.y, 0.001f);
            MapScreenPoint bogus = MapScreenFormat.NodePosition(0f, 1f, -10f, float.NaN, 10f);
            Assert.AreEqual(0f, bogus.x, 0.001f);
            Assert.AreEqual(0f, bogus.y, 0.001f);
        }

        [Test]
        public void CorridorSegments_DedupesAndComputesGeometry()
        {
            List<CorridorNode> nodes = new List<CorridorNode>
            {
                new CorridorNode { id = "a", x = 0f, y = 0f, neighbors = new[] { "b" } },
                new CorridorNode { id = "b", x = 100f, y = 0f, neighbors = new[] { "a", "c" } },
                new CorridorNode { id = "c", x = 100f, y = 100f, neighbors = new[] { "b" } }
            };
            List<CorridorSegment> segments = MapScreenFormat.CorridorSegments(nodes);
            Assert.AreEqual(2, segments.Count);
            Assert.AreEqual(0, segments[0].fromIndex);
            Assert.AreEqual(1, segments[0].toIndex);
            Assert.AreEqual(50f, segments[0].midX, 0.001f);
            Assert.AreEqual(0f, segments[0].midY, 0.001f);
            Assert.AreEqual(100f, segments[0].length, 0.001f);
            Assert.AreEqual(0f, segments[0].angleDeg, 0.001f);
            Assert.AreEqual(1, segments[1].fromIndex);
            Assert.AreEqual(2, segments[1].toIndex);
            Assert.AreEqual(100f, segments[1].midX, 0.001f);
            Assert.AreEqual(50f, segments[1].midY, 0.001f);
            Assert.AreEqual(100f, segments[1].length, 0.001f);
            Assert.AreEqual(90f, segments[1].angleDeg, 0.001f);
        }

        [Test]
        public void CorridorSegments_HandlesInvalidInput()
        {
            Assert.AreEqual(0, MapScreenFormat.CorridorSegments(null).Count);
            List<CorridorNode> nodes = new List<CorridorNode>
            {
                null,
                new CorridorNode { id = "a", x = 0f, y = 0f, neighbors = new[] { "a", "zz", "", null, "b" } },
                new CorridorNode { id = "a", x = 5f, y = 5f, neighbors = new[] { "b" } },
                new CorridorNode { id = "b", x = 30f, y = 40f, neighbors = null }
            };
            // duplicate id "a" (index 2) is skipped for lookup and for links; "a"->"b" resolves to the first "a" (index 1) and index 3
            List<CorridorSegment> segments = MapScreenFormat.CorridorSegments(nodes);
            Assert.AreEqual(1, segments.Count);
            Assert.AreEqual(1, segments[0].fromIndex);
            Assert.AreEqual(3, segments[0].toIndex);
            Assert.AreEqual(50f, segments[0].length, 0.001f);
        }

        [Test]
        public void DistrictLine_Formatting()
        {
            Assert.AreEqual("Downtown · street · sites 1/3", MapScreenFormat.DistrictLine("Downtown", "street", 1, 3));
            Assert.AreEqual("The Strip · sites 0/2", MapScreenFormat.DistrictLine("The Strip", "", 0, 2));
            Assert.AreEqual("— · street · sites 2/5", MapScreenFormat.DistrictLine("", "street", 2, 5));
            Assert.AreEqual("— · sites 0/0", MapScreenFormat.DistrictLine(null, null, 0, -1));
        }

        [Test]
        public void SiteStatus_Words()
        {
            Assert.AreEqual("Owned", MapScreenFormat.SiteStatus("player", 400));
            Assert.AreEqual("For sale $400", MapScreenFormat.SiteStatus("", 400));
            Assert.AreEqual("For sale $1,200", MapScreenFormat.SiteStatus("neutral", 1200));
            Assert.AreEqual("For sale", MapScreenFormat.SiteStatus(null, 0));
            Assert.AreEqual("For sale", MapScreenFormat.SiteStatus("neutral", -5));
            Assert.AreEqual("Other", MapScreenFormat.SiteStatus("reds", 400));
            Assert.AreEqual("Other", MapScreenFormat.SiteStatus("iron_hogs", 0));
        }

        [Test]
        public void SiteLine_Formatting()
        {
            Assert.AreEqual("Dive Bar · Downtown · Owned", MapScreenFormat.SiteLine("Dive Bar", "Downtown", "Owned"));
            Assert.AreEqual("Card Room · The Strip · For sale $400", MapScreenFormat.SiteLine("Card Room", "The Strip", "For sale $400"));
            Assert.AreEqual("Card Room · — · Other", MapScreenFormat.SiteLine("Card Room", "", "Other"));
            Assert.AreEqual("Card Room · Old Town", MapScreenFormat.SiteLine("Card Room", "Old Town", ""));
            Assert.AreEqual("", MapScreenFormat.SiteLine("", "Downtown", "Owned"));
        }

        [Test]
        public void CityHeaderAndPageLines()
        {
            Assert.AreEqual("Ashford · 1/5 sites owned", MapScreenFormat.CityHeader("Ashford", 1, 5));
            Assert.AreEqual("— · 0/0 sites owned", MapScreenFormat.CityHeader(null, 0, 0));
            List<string> lines = MapScreenFormat.CityPageLines("Ashford · 1/2 sites owned",
                new List<string> { "Downtown · street · sites 1/2" },
                new List<string> { "Dive Bar · Downtown · Owned", "Card Room · — · For sale $400" });
            Assert.AreEqual(6, lines.Count);
            Assert.AreEqual("Ashford · 1/2 sites owned", lines[0]);
            Assert.AreEqual("Districts (1)", lines[1]);
            Assert.AreEqual("Downtown · street · sites 1/2", lines[2]);
            Assert.AreEqual("Sites (2)", lines[3]);
            Assert.AreEqual("Dive Bar · Downtown · Owned", lines[4]);
            Assert.AreEqual("Card Room · — · For sale $400", lines[5]);
            List<string> empty = MapScreenFormat.CityPageLines("", null, new List<string> { "", " " });
            Assert.AreEqual("Districts (0)", empty[0]);
            Assert.AreEqual("No districts on record.", empty[1]);
            Assert.AreEqual("Sites (0)", empty[2]);
            Assert.AreEqual("No sites on record.", empty[3]);

            // trait row overload: trait sits right after the header and before "Districts (n)"
            List<string> withTrait = MapScreenFormat.CityPageLines("Ashford · 1/2 sites owned",
                "Character: Home Turf — heat -10% · XP +10%",
                new List<string> { "Downtown · street · sites 1/2" },
                new List<string> { "Dive Bar · Downtown · Owned", "Card Room · — · For sale $400" });
            Assert.AreEqual(7, withTrait.Count);
            Assert.AreEqual("Ashford · 1/2 sites owned", withTrait[0]);
            Assert.AreEqual("Character: Home Turf — heat -10% · XP +10%", withTrait[1]);
            Assert.AreEqual("Districts (1)", withTrait[2]);
            Assert.AreEqual("Downtown · street · sites 1/2", withTrait[3]);
            Assert.AreEqual("Sites (2)", withTrait[4]);
            Assert.AreEqual("Dive Bar · Downtown · Owned", withTrait[5]);
            Assert.AreEqual("Card Room · — · For sale $400", withTrait[6]);
            // an empty / whitespace trait line is dropped (same page as the 3-arg call)
            List<string> noTrait = MapScreenFormat.CityPageLines("Ashford · 1/2 sites owned", "   ",
                new List<string> { "Downtown · street · sites 1/2" }, new List<string> { "Dive Bar · Downtown · Owned" });
            Assert.AreEqual(5, noTrait.Count);
            Assert.AreEqual("Districts (1)", noTrait[1]);
            // "No trait recorded." (from TraitLine) is kept as a row when the caller passes it
            List<string> fallback = MapScreenFormat.CityPageLines("", MapScreenFormat.TraitLine("", ""), null, null);
            Assert.AreEqual("No trait recorded.", fallback[0]);
            Assert.AreEqual("Districts (0)", fallback[1]);
        }

        // ------------------------------------------------------------------ LayoutNodes / Truncate

        private static bool Overlaps(MapScreenPoint a, MapScreenPoint b, float nodeW, float nodeH)
        {
            return MathAbs(a.x - b.x) < nodeW - 0.001f && MathAbs(a.y - b.y) < nodeH - 0.001f;
        }

        private static float MathAbs(float v) { return v < 0f ? -v : v; }

        private static void AssertNoPairwiseOverlap(List<MapScreenPoint> pts, float nodeW, float nodeH)
        {
            for (int i = 0; i < pts.Count; i++)
                for (int j = i + 1; j < pts.Count; j++)
                    Assert.IsFalse(Overlaps(pts[i], pts[j], nodeW, nodeH),
                        "nodes " + i + " and " + j + " overlap");
        }

        private static void AssertInsidePadded(List<MapScreenPoint> pts, float nodeW, float nodeH, float areaW, float areaH, float padding)
        {
            float maxX = areaW * 0.5f - padding - nodeW * 0.5f;
            float maxY = areaH * 0.5f - padding - nodeH * 0.5f;
            for (int i = 0; i < pts.Count; i++)
            {
                Assert.IsTrue(pts[i].x >= -maxX - 0.001f && pts[i].x <= maxX + 0.001f, "node " + i + " x outside padded area: " + pts[i].x);
                Assert.IsTrue(pts[i].y >= -maxY - 0.001f && pts[i].y <= maxY + 0.001f, "node " + i + " y outside padded area: " + pts[i].y);
            }
        }

        private static List<MapScreenPoint> CatalogLikeRaw()
        {
            // Raw NodePosition-style points for the 8 catalog cities in the 1180x660 map area
            // (padding 72), incl. the historically crowding Timberline/CedarCrest and
            // StJude/Millport/CityB clusters.
            float[] xs = { -290f, 84f, 250f, 374f, 124f, -104f, -311f, 436f };
            float[] ys = { 62f, -52f, 52f, 145f, 197f, 176f, -83f, -145f };
            List<MapScreenPoint> raw = new List<MapScreenPoint>();
            for (int i = 0; i < xs.Length; i++)
            {
                MapScreenPoint pt;
                pt.x = xs[i];
                pt.y = ys[i];
                raw.Add(pt);
            }
            return raw;
        }

        [Test]
        public void LayoutNodes_CountPreservedAndDeterministic()
        {
            List<MapScreenPoint> raw = CatalogLikeRaw();
            List<MapScreenPoint> a = MapScreenFormat.LayoutNodes(raw, 220f, 56f, 1180f, 660f, 72f);
            List<MapScreenPoint> b = MapScreenFormat.LayoutNodes(raw, 220f, 56f, 1180f, 660f, 72f);
            Assert.AreEqual(raw.Count, a.Count);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].x, b[i].x, 0.0001f);
                Assert.AreEqual(a[i].y, b[i].y, 0.0001f);
            }
            // input is not mutated
            Assert.AreEqual(124f, raw[4].x, 0.001f);
            Assert.AreEqual(0, MapScreenFormat.LayoutNodes(null, 220f, 56f, 1180f, 660f, 72f).Count);
            Assert.AreEqual(0, MapScreenFormat.LayoutNodes(new List<MapScreenPoint>(), 220f, 56f, 1180f, 660f, 72f).Count);
        }

        [Test]
        public void LayoutNodes_ZeroPairwiseOverlapAndInsidePaddedBounds()
        {
            List<MapScreenPoint> laid = MapScreenFormat.LayoutNodes(CatalogLikeRaw(), 220f, 56f, 1180f, 660f, 72f);
            Assert.AreEqual(8, laid.Count);
            AssertNoPairwiseOverlap(laid, 220f, 56f);
            AssertInsidePadded(laid, 220f, 56f, 1180f, 660f, 72f);
        }

        [Test]
        public void LayoutNodes_SingleNodeClampedInside()
        {
            List<MapScreenPoint> raw = new List<MapScreenPoint>
            {
                new MapScreenPoint { x = 9999f, y = -9999f }
            };
            List<MapScreenPoint> laid = MapScreenFormat.LayoutNodes(raw, 220f, 56f, 1180f, 660f, 72f);
            Assert.AreEqual(1, laid.Count);
            AssertInsidePadded(laid, 220f, 56f, 1180f, 660f, 72f);
            // an already-inside single node does not move
            List<MapScreenPoint> inside = MapScreenFormat.LayoutNodes(
                new List<MapScreenPoint> { new MapScreenPoint { x = 10f, y = 20f } }, 220f, 56f, 1180f, 660f, 72f);
            Assert.AreEqual(10f, inside[0].x, 0.001f);
            Assert.AreEqual(20f, inside[0].y, 0.001f);
        }

        [Test]
        public void LayoutNodes_TwoOverlappingAndDegenerateResolve()
        {
            // identical points
            List<MapScreenPoint> same = new List<MapScreenPoint>
            {
                new MapScreenPoint { x = 0f, y = 0f },
                new MapScreenPoint { x = 0f, y = 0f }
            };
            List<MapScreenPoint> laidSame = MapScreenFormat.LayoutNodes(same, 220f, 56f, 1180f, 660f, 72f);
            Assert.AreEqual(2, laidSame.Count);
            AssertNoPairwiseOverlap(laidSame, 220f, 56f);
            AssertInsidePadded(laidSame, 220f, 56f, 1180f, 660f, 72f);
            // partially overlapping pair (the Timberline/CedarCrest shape)
            List<MapScreenPoint> pair = new List<MapScreenPoint>
            {
                new MapScreenPoint { x = 124f, y = 197f },
                new MapScreenPoint { x = -104f, y = 176f }
            };
            List<MapScreenPoint> laidPair = MapScreenFormat.LayoutNodes(pair, 220f, 56f, 1180f, 660f, 72f);
            AssertNoPairwiseOverlap(laidPair, 220f, 56f);
            AssertInsidePadded(laidPair, 220f, 56f, 1180f, 660f, 72f);
            // NaN / infinite coordinates are sanitized deterministically, still no overlap
            List<MapScreenPoint> bogus = new List<MapScreenPoint>
            {
                new MapScreenPoint { x = float.NaN, y = float.PositiveInfinity },
                new MapScreenPoint { x = 0f, y = 0f },
                new MapScreenPoint { x = float.NegativeInfinity, y = float.NaN }
            };
            List<MapScreenPoint> laidBogus = MapScreenFormat.LayoutNodes(bogus, 220f, 56f, 1180f, 660f, 72f);
            Assert.AreEqual(3, laidBogus.Count);
            AssertNoPairwiseOverlap(laidBogus, 220f, 56f);
            for (int i = 0; i < laidBogus.Count; i++)
            {
                Assert.IsFalse(float.IsNaN(laidBogus[i].x) || float.IsInfinity(laidBogus[i].x));
                Assert.IsFalse(float.IsNaN(laidBogus[i].y) || float.IsInfinity(laidBogus[i].y));
            }
        }

        [Test]
        public void LayoutNodes_DisplacementBoundedForSpreadInput()
        {
            // Well-separated input must stay (nearly) put: relaxation only moves overlaps.
            List<MapScreenPoint> raw = new List<MapScreenPoint>
            {
                new MapScreenPoint { x = -400f, y = 200f },
                new MapScreenPoint { x = 0f, y = 200f },
                new MapScreenPoint { x = 400f, y = 200f },
                new MapScreenPoint { x = -400f, y = -200f },
                new MapScreenPoint { x = 0f, y = -200f },
                new MapScreenPoint { x = 400f, y = -200f }
            };
            List<MapScreenPoint> laid = MapScreenFormat.LayoutNodes(raw, 220f, 56f, 1180f, 660f, 72f);
            AssertNoPairwiseOverlap(laid, 220f, 56f);
            for (int i = 0; i < raw.Count; i++)
            {
                float dx = laid[i].x - raw[i].x;
                float dy = laid[i].y - raw[i].y;
                Assert.IsTrue(dx * dx + dy * dy < 1f, "spread node " + i + " moved");
            }
        }

        [Test]
        public void Truncate_RespectsBudgetNullSafe()
        {
            Assert.AreEqual("", MapScreenFormat.Truncate(null, 10));
            Assert.AreEqual("", MapScreenFormat.Truncate("", 10));
            Assert.AreEqual("", MapScreenFormat.Truncate("abc", 0));
            Assert.AreEqual("", MapScreenFormat.Truncate("abc", -3));
            Assert.AreEqual("abc", MapScreenFormat.Truncate("abc", 3));
            Assert.AreEqual("abc", MapScreenFormat.Truncate("abc", 10));
            string cut = MapScreenFormat.Truncate("ABCDEFGHIJ", 5);
            Assert.AreEqual(5, cut.Length);
            Assert.AreEqual("ABCD\u2026", cut);
            Assert.AreEqual("\u2026", MapScreenFormat.Truncate("ABCDEFGHIJ", 1));
            string longLine = new string('x', 500);
            for (int budget = 1; budget <= 80; budget++)
            {
                string t = MapScreenFormat.Truncate(longLine, budget);
                Assert.IsTrue(t.Length <= budget, "budget " + budget + " exceeded: " + t.Length);
            }
            Assert.AreEqual(72, MapScreenFormat.Truncate(longLine, 72).Length);
        }

        [Test]
        public void NodePosition_ClampUnchangedByLayout()
        {
            // NodePosition contract is untouched by LayoutNodes (raw mapping still clamps 0..1).
            MapScreenPoint corner = MapScreenFormat.NodePosition(0f, 1f, 1000f, 600f, 50f);
            Assert.AreEqual(-450f, corner.x, 0.001f);
            Assert.AreEqual(250f, corner.y, 0.001f);
            MapScreenPoint beyond = MapScreenFormat.NodePosition(9f, -9f, 1000f, 600f, 50f);
            Assert.AreEqual(450f, beyond.x, 0.001f);
            Assert.AreEqual(-250f, beyond.y, 0.001f);
        }

        [Test]
        public void LayoutNodes_AnchorStaysAtRawClampedSpot()
        {
            // Three cards stacked on the same spot; the anchor (index 1) stays exactly at its raw
            // point (displacement 0) while the other two separate around it.
            List<MapScreenPoint> raw = new List<MapScreenPoint>
            {
                new MapScreenPoint { x = 100f, y = 50f },
                new MapScreenPoint { x = 100f, y = 50f },
                new MapScreenPoint { x = 100f, y = 50f }
            };
            List<MapScreenPoint> laid = MapScreenFormat.LayoutNodes(raw, 220f, 56f, 1180f, 660f, 72f, MapScreenFormat.NodeLayoutGap, 1);
            Assert.AreEqual(3, laid.Count);
            Assert.AreEqual(100f, laid[1].x, 0.001f);
            Assert.AreEqual(50f, laid[1].y, 0.001f);
            AssertNoPairwiseOverlap(laid, 220f, 56f);
            AssertInsidePadded(laid, 220f, 56f, 1180f, 660f, 72f);
            // the anchor is the only node with zero displacement (nearest to its raw spot)
            for (int i = 0; i < laid.Count; i++)
            {
                float d = MathAbs(laid[i].x - raw[i].x) + MathAbs(laid[i].y - raw[i].y);
                if (i == 1) Assert.AreEqual(0f, d, 0.001f);
                else Assert.IsTrue(d > 0.001f, "non-anchor node " + i + " should have moved");
            }
            // out-of-range anchor index is ignored (same result as no anchor)
            List<MapScreenPoint> fallback = MapScreenFormat.LayoutNodes(raw, 220f, 56f, 1180f, 660f, 72f, MapScreenFormat.NodeLayoutGap, 99);
            List<MapScreenPoint> plain = MapScreenFormat.LayoutNodes(raw, 220f, 56f, 1180f, 660f, 72f);
            for (int i = 0; i < fallback.Count; i++)
            {
                Assert.AreEqual(plain[i].x, fallback[i].x, 0.0001f);
                Assert.AreEqual(plain[i].y, fallback[i].y, 0.0001f);
            }
        }

        [Test]
        public void LayoutNodes_GapAndCrowdedCornerResolveInsideBounds()
        {
            // Five cards piled on the top-right corner: clamp + relaxation + repair must keep all
            // cards inside the padded area with the full clear gap (nodeW + gap / nodeH + gap).
            List<MapScreenPoint> raw = new List<MapScreenPoint>();
            for (int i = 0; i < 5; i++) raw.Add(new MapScreenPoint { x = 5000f, y = 5000f });
            List<MapScreenPoint> laid = MapScreenFormat.LayoutNodes(raw, 220f, 56f, 1180f, 660f, 72f);
            Assert.AreEqual(5, laid.Count);
            AssertInsidePadded(laid, 220f, 56f, 1180f, 660f, 72f);
            float needX = 220f + MapScreenFormat.NodeLayoutGap;
            float needY = 56f + MapScreenFormat.NodeLayoutGap;
            for (int i = 0; i < laid.Count; i++)
            {
                for (int j = i + 1; j < laid.Count; j++)
                {
                    bool apart = MathAbs(laid[i].x - laid[j].x) >= needX - 0.01f || MathAbs(laid[i].y - laid[j].y) >= needY - 0.01f;
                    Assert.IsTrue(apart, "crowded pair " + i + "/" + j + " closer than card + gap");
                }
            }
            // twelve identical points still resolve (grid capacity 4 x 8 in 816 x 460)
            List<MapScreenPoint> crowd = new List<MapScreenPoint>();
            for (int i = 0; i < 12; i++) crowd.Add(new MapScreenPoint { x = 0f, y = 0f });
            List<MapScreenPoint> laidCrowd = MapScreenFormat.LayoutNodes(crowd, 220f, 56f, 1180f, 660f, 72f);
            Assert.AreEqual(12, laidCrowd.Count);
            AssertInsidePadded(laidCrowd, 220f, 56f, 1180f, 660f, 72f);
            AssertNoPairwiseOverlap(laidCrowd, 220f, 56f);
            for (int i = 0; i < laidCrowd.Count; i++)
                for (int j = i + 1; j < laidCrowd.Count; j++)
                    Assert.IsTrue(MathAbs(laidCrowd[i].x - laidCrowd[j].x) >= needX - 0.01f || MathAbs(laidCrowd[i].y - laidCrowd[j].y) >= needY - 0.01f,
                        "crowd pair " + i + "/" + j + " closer than card + gap");
        }

        [Test]
        public void LayoutNodes_SanitizesSizesAndPadding()
        {
            // Zero / negative / NaN area or padding must never throw or produce NaN.
            List<MapScreenPoint> raw = new List<MapScreenPoint>
            {
                new MapScreenPoint { x = 10f, y = 20f },
                new MapScreenPoint { x = -10f, y = -20f }
            };
            List<MapScreenPoint> degenerate = MapScreenFormat.LayoutNodes(raw, 220f, 56f, -5f, float.NaN, 72f);
            Assert.AreEqual(2, degenerate.Count);
            for (int i = 0; i < degenerate.Count; i++)
            {
                Assert.IsFalse(float.IsNaN(degenerate[i].x) || float.IsNaN(degenerate[i].y));
                Assert.AreEqual(0f, degenerate[i].x, 0.001f);
                Assert.AreEqual(0f, degenerate[i].y, 0.001f);
            }
            List<MapScreenPoint> negativePad = MapScreenFormat.LayoutNodes(raw, 220f, 56f, 1180f, 660f, -50f);
            Assert.AreEqual(2, negativePad.Count);
            for (int i = 0; i < negativePad.Count; i++)
                Assert.IsFalse(float.IsNaN(negativePad[i].x) || float.IsNaN(negativePad[i].y));
        }

        [Test]
        public void LayoutConstants_MatchCompactCardAndButtonCopy()
        {
            Assert.AreEqual(220f, MapScreenFormat.CompactNodeWidth, 0.001f);
            Assert.AreEqual(56f, MapScreenFormat.CompactNodeHeight, 0.001f);
            Assert.AreEqual(8f, MapScreenFormat.NodeLayoutGap, 0.001f);
            Assert.AreEqual("[C] City View", MapScreenFormat.CityViewButtonLabel);
            Assert.AreEqual("[C] Map", MapScreenFormat.MapViewButtonLabel);
            Assert.AreEqual("[Esc] Close", MapScreenFormat.CloseButtonLabel);
            Assert.IsTrue(MapScreenFormat.DetailLineMaxChars > 0);
        }

        [Test]
        public void TruncateLines_BudgetPerLineAndNullSafe()
        {
            Assert.AreEqual("", MapScreenFormat.TruncateLines(null, 10));
            Assert.AreEqual("", MapScreenFormat.TruncateLines("", 10));
            Assert.AreEqual("", MapScreenFormat.TruncateLines("abc\ndef", 0));
            Assert.AreEqual("abc\ndef", MapScreenFormat.TruncateLines("abc\ndef", 5));
            string longLine = new string('y', 200);
            string text = "short\n" + longLine + "\nok";
            string cut = MapScreenFormat.TruncateLines(text, 12);
            string[] lines = cut.Split('\n');
            Assert.AreEqual(3, lines.Length);
            Assert.AreEqual("short", lines[0]);
            Assert.AreEqual(12, lines[1].Length);
            Assert.IsTrue(lines[1].EndsWith("\u2026"));
            Assert.AreEqual("ok", lines[2]);
            // real trait line fits the 72-char budget untouched
            string trait = "Character: Boomtown — sale prices +15% · tribute +10% · heat +15%";
            Assert.AreEqual(trait, MapScreenFormat.TruncateLines(trait, MapScreenFormat.DetailLineMaxChars));
        }

        [Test]
        public void ScrollWindowAndClamp()
        {
            List<string> lines = new List<string>();
            for (int i = 0; i < 25; i++) lines.Add("Row " + i);
            Assert.AreEqual(5, MapScreenFormat.MaxScroll(25, 20));
            Assert.AreEqual(0, MapScreenFormat.MaxScroll(10, 20));
            Assert.AreEqual(0, MapScreenFormat.MaxScroll(25, 0));
            Assert.AreEqual(5, MapScreenFormat.ClampScroll(99, 25, 20));
            Assert.AreEqual(0, MapScreenFormat.ClampScroll(-4, 25, 20));
            Assert.AreEqual(3, MapScreenFormat.ClampScroll(3, 25, 20));
            List<string> window = MapScreenFormat.Window(lines, 5, 20);
            Assert.AreEqual(20, window.Count);
            Assert.AreEqual("Row 5", window[0]);
            Assert.AreEqual("Row 24", window[19]);
            List<string> tail = MapScreenFormat.Window(lines, 99, 20);
            Assert.AreEqual(20, tail.Count);
            Assert.AreEqual("Row 5", tail[0]);
            Assert.AreEqual(0, MapScreenFormat.Window(null, 0, 20).Count);
            Assert.AreEqual(0, MapScreenFormat.Window(lines, 0, 0).Count);
            string text = MapScreenFormat.CityViewText(lines, 22, 20);
            Assert.AreEqual("Row 5\nRow 6\nRow 7\nRow 8\nRow 9\nRow 10\nRow 11\nRow 12\nRow 13\nRow 14\nRow 15\nRow 16\nRow 17\nRow 18\nRow 19\nRow 20\nRow 21\nRow 22\nRow 23\nRow 24", text);
            Assert.AreEqual("Rows 6-25 of 25", MapScreenFormat.WindowReadout(25, 5, 20));
            Assert.AreEqual("Rows 1-10 of 10", MapScreenFormat.WindowReadout(10, 0, 20));
            Assert.AreEqual("No rows", MapScreenFormat.WindowReadout(0, 0, 20));
            Assert.AreEqual("No rows", MapScreenFormat.WindowReadout(10, 0, 0));
        }

        // ------------------------------------------------------------------ [M] map redesign: 244x80 cards, 154 px detail, route pills, callout

        // Real 8-city catalog mapPosition values (CoreDataSeeder: ashford, city_b, millport,
        // st_jude, timberline, cedar_crest, caldera, new_york), origin bottom-left 0..1.
        private static readonly float[] RealMapX = { 0.22f, 0.58f, 0.74f, 0.86f, 0.62f, 0.40f, 0.20f, 0.92f };
        private static readonly float[] RealMapY = { 0.62f, 0.40f, 0.60f, 0.78f, 0.88f, 0.84f, 0.34f, 0.22f };

        private static readonly string[] RealCityNames =
        {
            "Ashford", "Red Mesa", "Millport", "St. Jude Parish",
            "Timberline", "Cedar Crest", "Caldera City", "New York"
        };

        private static List<MapScreenPoint> RealCatalogRaw(float areaW, float areaH, float padding)
        {
            List<MapScreenPoint> raw = new List<MapScreenPoint>();
            for (int i = 0; i < RealMapX.Length; i++)
                raw.Add(MapScreenFormat.NodePosition(RealMapX[i], RealMapY[i], areaW, areaH, padding));
            return raw;
        }

        private static void AssertCardGaps(List<MapScreenPoint> pts, float nodeW, float nodeH)
        {
            float needX = nodeW + MapScreenFormat.NodeLayoutGap;
            float needY = nodeH + MapScreenFormat.NodeLayoutGap;
            for (int i = 0; i < pts.Count; i++)
            {
                for (int j = i + 1; j < pts.Count; j++)
                {
                    bool apart = MathAbs(pts[i].x - pts[j].x) >= needX - 0.01f || MathAbs(pts[i].y - pts[j].y) >= needY - 0.01f;
                    Assert.IsTrue(apart, "cards " + i + "/" + j + " closer than card + gap at " + nodeW + "x" + nodeH);
                }
            }
        }

        [Test]
        public void LayoutNodes_RealCatalog244x80_RealAreaZeroOverlapEveryAnchor()
        {
            // Prefab MAP_Frame 1500x940, MAP_Nodes side insets 40 / top inset 96 (prefab offsets)
            // and the controller's 212 px bottom inset above MAP_DetailPanel:
            //   width  = 1500 - 40 - 40            = 1420
            //   height = 940 - 96 - 212            = 632
            Assert.AreEqual(1500f, MapScreenFormat.MapFrameWidth, 0.001f);
            Assert.AreEqual(940f, MapScreenFormat.MapFrameHeight, 0.001f);
            Assert.AreEqual(40f, MapScreenFormat.MapAreaSideInset, 0.001f);
            Assert.AreEqual(96f, MapScreenFormat.MapAreaTopInset, 0.001f);
            Assert.AreEqual(212f, MapScreenFormat.MapAreaBottomInset, 0.001f);
            Assert.AreEqual(244f, MapScreenFormat.CardWidth, 0.001f);
            Assert.AreEqual(80f, MapScreenFormat.CardHeight, 0.001f);
            Assert.IsTrue(MapScreenFormat.MapAreaBottomInset > MapScreenFormat.DetailPanelTopInset,
                "MAP_Nodes bottom inset leaves a clear gap above the detail panel");
            Assert.AreEqual(48f, MapScreenFormat.DetailPanelBottomInset, 0.001f);
            Assert.AreEqual(202f, MapScreenFormat.DetailPanelTopInset, 0.001f);
            Assert.AreEqual(154f, MapScreenFormat.DetailPanelHeight, 0.001f);

            float areaW = MapScreenFormat.MapFrameWidth - 2f * MapScreenFormat.MapAreaSideInset;
            float areaH = MapScreenFormat.MapFrameHeight - MapScreenFormat.MapAreaTopInset - MapScreenFormat.MapAreaBottomInset;
            Assert.AreEqual(1420f, areaW, 0.001f);
            Assert.AreEqual(632f, areaH, 0.001f);

            List<MapScreenPoint> raw = RealCatalogRaw(areaW, areaH, 72f);
            Assert.AreEqual(8, raw.Count);
            float boundX = areaW * 0.5f - 72f - MapScreenFormat.CardWidth * 0.5f;   // 516
            float boundY = areaH * 0.5f - 72f - MapScreenFormat.CardHeight * 0.5f;  // 204
            Assert.AreEqual(516f, boundX, 0.001f);
            Assert.AreEqual(204f, boundY, 0.001f);

            for (int anchor = -1; anchor < raw.Count; anchor++)
            {
                List<MapScreenPoint> laid = MapScreenFormat.LayoutNodes(raw, MapScreenFormat.CardWidth, MapScreenFormat.CardHeight,
                    areaW, areaH, 72f, MapScreenFormat.NodeLayoutGap, anchor);
                Assert.AreEqual(8, laid.Count);
                AssertNoPairwiseOverlap(laid, MapScreenFormat.CardWidth, MapScreenFormat.CardHeight);
                AssertCardGaps(laid, MapScreenFormat.CardWidth, MapScreenFormat.CardHeight);
                AssertInsidePadded(laid, MapScreenFormat.CardWidth, MapScreenFormat.CardHeight, areaW, areaH, 72f);
                if (anchor >= 0)
                {
                    float ex = raw[anchor].x < -boundX ? -boundX : (raw[anchor].x > boundX ? boundX : raw[anchor].x);
                    float ey = raw[anchor].y < -boundY ? -boundY : (raw[anchor].y > boundY ? boundY : raw[anchor].y);
                    Assert.AreEqual(ex, laid[anchor].x, 0.001f, "anchor " + anchor + " x must stay put");
                    Assert.AreEqual(ey, laid[anchor].y, 0.001f, "anchor " + anchor + " y must stay put");
                }
            }

            // Runtime-built fallback area (MAP_Nodes built at 1800x760 when no prefab is assigned) also resolves.
            List<MapScreenPoint> fallbackRaw = RealCatalogRaw(1800f, 760f, 72f);
            List<MapScreenPoint> fallback = MapScreenFormat.LayoutNodes(fallbackRaw, MapScreenFormat.CardWidth, MapScreenFormat.CardHeight,
                1800f, 760f, 72f, MapScreenFormat.NodeLayoutGap, 0);
            Assert.AreEqual(8, fallback.Count);
            AssertNoPairwiseOverlap(fallback, MapScreenFormat.CardWidth, MapScreenFormat.CardHeight);
            AssertCardGaps(fallback, MapScreenFormat.CardWidth, MapScreenFormat.CardHeight);
            AssertInsidePadded(fallback, MapScreenFormat.CardWidth, MapScreenFormat.CardHeight, 1800f, 760f, 72f);
        }

        [Test]
        public void CardRows_FitCardTextAndCopyBudgets()
        {
            Assert.AreEqual("", MapScreenFormat.FitCardText(null, 10));
            Assert.AreEqual("", MapScreenFormat.FitCardText("", 10));
            Assert.AreEqual("", MapScreenFormat.FitCardText("abc", 0));
            Assert.AreEqual("", MapScreenFormat.FitCardText("abc", -4));
            Assert.AreEqual("Ashford", MapScreenFormat.FitCardText("Ashford", 21));
            Assert.AreEqual("\u2026", MapScreenFormat.FitCardText("ABCDEFGHIJ", 1));
            string cut = MapScreenFormat.FitCardText("ABCDEFGHIJKLMNOPQRSTUVWXYZ", 21);
            Assert.AreEqual(21, cut.Length);
            Assert.AreEqual('\u2026', cut[20]);

            // Node card rows (16 bold / 12 / 11 in a NodeWidth - 48 = 196 px column at x = 40..236).
            Assert.AreEqual(196f, MapScreenFormat.CardWidth - 48f, 0.001f);
            Assert.AreEqual(21, MapScreenFormat.CardNameMaxChars);
            Assert.AreEqual(28, MapScreenFormat.CardStateMaxChars);
            Assert.AreEqual(30, MapScreenFormat.CardDetailMaxChars);
            for (int i = 0; i < RealCityNames.Length; i++)
            {
                string selectedName = "> " + RealCityNames[i];
                Assert.IsTrue(selectedName.Length <= MapScreenFormat.CardNameMaxChars, "name budget exceeded: " + selectedName);
                Assert.AreEqual(selectedName, MapScreenFormat.FitCardText(selectedName, MapScreenFormat.CardNameMaxChars));
            }

            Assert.AreEqual("You are here", MapScreenFormat.NodeStateText(true, true, 1));
            Assert.AreEqual("You are here", MapScreenFormat.NodeStateText(true, false, 3));
            Assert.AreEqual("Travel ready", MapScreenFormat.NodeStateText(false, true, 4));
            Assert.AreEqual("Locked - unlocks at Lv 8", MapScreenFormat.NodeStateText(false, false, 8));
            Assert.AreEqual("Locked - unlocks at Lv 1", MapScreenFormat.NodeStateText(false, false, 0));
            for (int lv = 1; lv <= 9; lv++)
            {
                string state = MapScreenFormat.NodeStateText(false, false, lv);
                Assert.IsTrue(state.Length <= MapScreenFormat.CardStateMaxChars, "state budget exceeded: " + state);
                Assert.AreEqual(state, MapScreenFormat.FitCardText(state, MapScreenFormat.CardStateMaxChars));
            }

            Assert.AreEqual("Tier 2 · 12/12 sites", MapScreenFormat.NodeDetailText(2, 12, 12));
            Assert.AreEqual("Tier 1 · 0/0 sites", MapScreenFormat.NodeDetailText(0, 0, 0));
            Assert.AreEqual("Tier 8 · 5/5 sites", MapScreenFormat.NodeDetailText(8, 9, 5));
            string detail = MapScreenFormat.NodeDetailText(8, 12, 12);
            Assert.IsTrue(detail.Length <= MapScreenFormat.CardDetailMaxChars, "detail row budget exceeded: " + detail);
            Assert.AreEqual(detail, MapScreenFormat.FitCardText(detail, MapScreenFormat.CardDetailMaxChars));

            // Vertical budget: rows at y -8 (h 22), -32 (h 18), -52 (h 18) end at -70 inside the 80 px card.
            Assert.IsTrue(52f + 18f <= MapScreenFormat.CardHeight - 10f);

            // Detail banner: 154 px tall holds 5 lines of 15 px text (~18 px line) + 20 px padding.
            Assert.IsTrue(MapScreenFormat.DetailPanelHeight >= 5f * 18f + 20f, "detail panel must hold 5 lines + padding");
        }

        [Test]
        public void DetailPanelBody_FiveRowsAndRealCopyFitsBudget()
        {
            string body = MapScreenFormat.DetailPanelBody(
                "Red Mesa · T2", "Unlocked", "Sites: 1/5 owned", "Heat 20 · Wanted",
                "Character: Boomtown — sale prices +15% · heat +15%", "Districts: Old Town · The Strip",
                "[Enter] Travel", "");
            string[] lines = body.Split('\n');
            Assert.AreEqual(5, lines.Length);
            Assert.AreEqual("Red Mesa · T2  -  Unlocked", lines[0]);
            Assert.AreEqual("Sites: 1/5 owned   |   Heat 20 · Wanted", lines[1]);
            Assert.AreEqual("Character: Boomtown — sale prices +15% · heat +15%", lines[2]);
            Assert.AreEqual("Districts: Old Town · The Strip", lines[3]);
            Assert.AreEqual("[Enter] Travel", lines[4]);

            // Refusal wins over the action line; empty trait / districts rows are dropped.
            string refused = MapScreenFormat.DetailPanelBody("Millport · T3", "Locked — unlocks at level 3", "Sites: 0/2 owned", "Heat 5",
                "", "Districts: —", "[Enter] Travel", "Locked — unlocks at level 3");
            string[] rLines = refused.Split('\n');
            Assert.AreEqual(4, rLines.Length);
            Assert.AreEqual("Millport · T3  -  Locked — unlocks at level 3", rLines[0]);
            Assert.AreEqual("Locked — unlocks at level 3", rLines[3]);
            Assert.AreEqual("", MapScreenFormat.DetailPanelBody("", "", " ", null, null, null, null, null));

            // Longest real BuildDetail line: New York trait row = 103 chars (fits DetailLineMaxChars = 120).
            string nyTrait = MapScreenFormat.TraitLine("The Big Apple",
                "The biggest stage and the hungriest Commission — everything costs more here.");
            Assert.AreEqual(103, nyTrait.Length);
            Assert.IsTrue(nyTrait.Length <= MapScreenFormat.DetailLineMaxChars, "longest real trait must fit one line");
            Assert.AreEqual(nyTrait, MapScreenFormat.TruncateLines(nyTrait, MapScreenFormat.DetailLineMaxChars));
            // Longest real districts line: New York "Districts: Midtown · Penthouse Row · Harbor Yard · Subway Row" = 61 chars.
            string nyDistricts = MapScreenFormat.DistrictsLine(new List<string> { "Midtown", "Penthouse Row", "Harbor Yard", "Subway Row" });
            Assert.AreEqual(61, nyDistricts.Length);
            Assert.IsTrue(nyDistricts.Length <= MapScreenFormat.DetailLineMaxChars);
            // Worst-case row 2 (two-digit site counts + heat + dead-or-alive) also fits.
            string worstRow2 = MapScreenFormat.SitesLine(12, 12) + "   |   " + MapScreenFormat.HeatLine(120, MapScreenFormat.WantedLabel(true, true));
            Assert.IsTrue(worstRow2.Length <= MapScreenFormat.DetailLineMaxChars, "row 2 budget exceeded: " + worstRow2.Length);
            // Five budgeted lines + four newlines fit the whole-body budget.
            Assert.IsTrue(5 * MapScreenFormat.DetailLineMaxChars + 4 <= MapScreenFormat.DetailBodyMaxChars);
            // Trait row still passes the pre-existing budget example untouched.
            string trait = "Character: Boomtown — sale prices +15% · tribute +10% · heat +15%";
            Assert.AreEqual(trait, MapScreenFormat.TruncateLines(trait, MapScreenFormat.DetailLineMaxChars));
            Assert.IsTrue(MapScreenFormat.DetailLineMaxChars >= 103, "DetailLineMaxChars must cover the 103-char NY trait");
        }

        [Test]
        public void RoutePills_AndYouAreHereCalloutGeometry()
        {
            CorridorSegment h;
            h.fromIndex = 0; h.toIndex = 1; h.fromX = 0f; h.fromY = 0f; h.toX = 400f; h.toY = 0f;
            h.midX = 200f; h.midY = 0f; h.length = 400f; h.angleDeg = 0f;
            Assert.AreEqual(156f, MapScreenFormat.ClearStretch(h, 244f, 80f), 0.001f);
            Assert.IsTrue(MapScreenFormat.LinkLabelVisible(h, 244f, 80f));
            h.length = 300f;
            Assert.AreEqual(56f, MapScreenFormat.ClearStretch(h, 244f, 80f), 0.001f);
            Assert.IsFalse(MapScreenFormat.LinkLabelVisible(h, 244f, 80f));

            CorridorSegment v;
            v.fromIndex = 0; v.toIndex = 1; v.fromX = 0f; v.fromY = 0f; v.toX = 0f; v.toY = 300f;
            v.midX = 0f; v.midY = 150f; v.length = 300f; v.angleDeg = 90f;
            Assert.AreEqual(220f, MapScreenFormat.ClearStretch(v, 244f, 80f), 0.001f);
            Assert.IsTrue(MapScreenFormat.LinkLabelVisible(v, 244f, 80f));
            v.length = 0f;
            Assert.AreEqual(0f, MapScreenFormat.ClearStretch(v, 244f, 80f), 0.001f);
            Assert.IsFalse(MapScreenFormat.LinkLabelVisible(v, 244f, 80f));

            Assert.AreEqual(5, MapScreenFormat.LinkDistanceKm(10f));
            Assert.AreEqual(40, MapScreenFormat.LinkDistanceKm(100f));
            Assert.AreEqual(125, MapScreenFormat.LinkDistanceKm(300f));
            Assert.AreEqual(5, MapScreenFormat.LinkDistanceKm(float.NaN));
            Assert.AreEqual(5, MapScreenFormat.LinkDistanceKm(-50f));

            // Callout above the card with a 4 px gap; flips below (4 px gap) when it would clip the top of the area.
            float above = MapScreenFormat.YouAreHereCenterY(0f, 80f, 632f);
            Assert.AreEqual(54f, above, 0.001f);                       // card top 40 + gap 4 + half pill 10
            Assert.AreEqual(44f, above - 10f, 0.001f);                // pill bottom edge
            float below = MapScreenFormat.YouAreHereCenterY(280f, 80f, 632f);
            Assert.AreEqual(226f, below, 0.001f);                     // card bottom 240 - gap 4 - half pill 10
            Assert.AreEqual(236f, below + 10f, 0.001f);               // pill top edge sits 4 px under the card bottom
            Assert.IsTrue(below + 10f <= 280f - 40f - 4f + 0.001f);
            // Real top bound (204): above still fits inside the 632 px area.
            float topBound = MapScreenFormat.YouAreHereCenterY(204f, 80f, 632f);
            Assert.IsTrue(topBound + 10f <= 316f + 0.001f);
            // Callout width 104 stays inside the card's own horizontal footprint (244) and thus inside the map area.
            Assert.IsTrue(MapScreenFormat.YouAreHereWidth <= MapScreenFormat.CardWidth);
            Assert.AreEqual(20f, MapScreenFormat.YouAreHereHeight, 0.001f);
        }
    }
}
#endif
