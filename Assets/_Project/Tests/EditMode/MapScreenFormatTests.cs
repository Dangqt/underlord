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
    }
}
#endif
