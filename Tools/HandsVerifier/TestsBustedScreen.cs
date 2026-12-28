using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.UI;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Phase 2 Busted / Arrested screen — the pure formatter (BustedScreenFormat: BustedInfo /
    /// BustedBefore / BustedInfo.FromGame) over the real Core (GameManager.NewGame ->
    /// AddProductUnits / AddBottle -> BustedBefore.Capture -> ResolveFrisk -> FriskResult) and the
    /// BustedDirector (SearchInteractable.Resolved + InvestigationState poll -> duck-typed
    /// Underlord.UI.BustedUI.ShowInfo via reflection). The real BustedUI panel (UiKit uGUI) is NOT
    /// compiled here: a stub with the same full type name + static ShowInfo stands in; the real
    /// panel runs in the temp UI harness (T/opencode/theo_busted_ui_harness) + real-DLL csc.
    /// Core has no HP system: only the arrest / busted path is covered (documented).
    /// </summary>
    public static partial class Tests
    {
        public static void RegisterBusted(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("BustedFormat_PureCopy_And_Lines_Table", BustedFormat_PureCopy_And_Lines_Table));
            l.Add(T("BustedFormat_RealCore_Frisk_FromGame_Snapshot", BustedFormat_RealCore_Frisk_FromGame_Snapshot));
            l.Add(T("BustedDirector_RealCore_ShowsOnce_Resets_NullSafe", BustedDirector_RealCore_ShowsOnce_Resets_NullSafe));
        }

        // ------------------------------------------------------------------ helpers

        private static BustedInfo SampleBusted()
        {
            BustedInfo info = new BustedInfo();
            info.Outcome = "caught";
            info.CityId = "ashford";
            info.CityName = "Ashford";
            info.TickAtBust = 22;
            info.HourAtBust = 22;
            info.JailTicks = 9;
            info.JailUntilTick = 31;
            info.Fine = 240;
            info.DirtyBefore = 1200;
            info.DirtyAfter = 960;
            info.HeatBefore = 62;
            info.HeatAfter = 18;
            info.SuspicionBefore = 70;
            info.SuspicionAfter = 10;
            info.ConfiscatedHotbarPackUnits = 6;
            info.ConfiscatedHotbarUnits = 6;
            info.ConfiscatedTrunkPackUnits = 0;
            info.ConfiscatedTrunkUnits = 0;
            info.Items.Add(new BustedItem { ProductId = "house_elixir", ProductName = "House Elixir", PackTier = PackageTiers.Baggie, PackUnits = 6, Units = 6 });
            return info;
        }

        private static void CheckClamped(IList<string> lines, string what)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                Check.True(lines[i] != null && lines[i].Length <= BustedScreenFormat.MaxLineLength, what + " line " + i + " <= 64 chars (" + (lines[i] == null ? "null" : lines[i].Length.ToString()) + "): " + lines[i]);
            }
        }

        // ------------------------------------------------------------------ 1. pure copy

        private static void BustedFormat_PureCopy_And_Lines_Table()
        {
            Check.Equal(64, BustedScreenFormat.MaxLineLength, "MaxLineLength 64");
            Check.Equal("BUSTED", BustedScreenFormat.KickerBusted, "kicker busted");
            Check.Equal("RELEASED", BustedScreenFormat.KickerReleased, "kicker released");
            Check.Equal("Wake at Precinct", BustedScreenFormat.WakeAtPrecinct, "wake at precinct");
            Check.Equal("Wake at Motel", BustedScreenFormat.WakeAtMotel, "wake at motel");
            Check.Equal("Wake Up", BustedScreenFormat.WakeButtonLabel, "wake button");
            Check.Equal("[Enter] Wake Up", BustedScreenFormat.Hint, "hint");
            Check.Equal("Case closed \u2014 stay clean for a while.", BustedScreenFormat.StateCopy, "state copy");
            Check.True(BustedScreenFormat.FeedbackNoGame.Length <= 64 && BustedScreenFormat.FeedbackNoSnapshot.Length <= 64 && BustedScreenFormat.FeedbackClosed.Length <= 64, "feedback strings <= 64");
            Check.Equal("Confiscated: none", BustedScreenFormat.NoConfiscation, "no confiscation copy");

            // primitives
            Check.Equal("22:00", BustedScreenFormat.HourText(22), "HourText 22");
            Check.Equal("00:00", BustedScreenFormat.HourText(-3), "HourText clamps low");
            Check.Equal("23:00", BustedScreenFormat.HourText(99), "HourText clamps high");
            Check.Equal("", BustedScreenFormat.DurationText(0), "Duration 0");
            Check.Equal("8 h", BustedScreenFormat.DurationText(8), "Duration 8");
            Check.Equal("1 day", BustedScreenFormat.DurationText(24), "Duration 24");
            Check.Equal("1 day, 8 h", BustedScreenFormat.DurationText(32), "Duration 32");
            Check.Equal("2 days", BustedScreenFormat.DurationText(48), "Duration 48");
            Check.Equal("2 days, 2 h", BustedScreenFormat.DurationText(50), "Duration 50");
            Check.Equal("1,240", BustedScreenFormat.Number(1240), "Number thousands");
            Check.Equal("240", BustedScreenFormat.Number(-240), "Number magnitude");
            Check.Equal("Loose", BustedScreenFormat.TierLabel("loose"), "tier loose");
            Check.Equal("Baggie", BustedScreenFormat.TierLabel("baggie"), "tier baggie");
            Check.Equal("Jar", BustedScreenFormat.TierLabel("jar"), "tier jar");
            Check.Equal("Brick", BustedScreenFormat.TierLabel("brick"), "tier brick");
            Check.Equal("Loose", BustedScreenFormat.TierLabel("nonsense"), "unknown tier -> Loose");
            Check.Equal("House elixir", BustedScreenFormat.Title("house_elixir"), "Title fallback");
            Check.Equal("Herb", BustedScreenFormat.NameOf(NewCatalog(), "herb"), "NameOf catalog product");
            Check.Equal("Chili", BustedScreenFormat.NameOf(NewCatalog(), "chili"), "NameOf catalog ingredient");
            Check.Equal("House elixir", BustedScreenFormat.NameOf(null, "house_elixir"), "NameOf null catalog -> Title");
            string sixtyFour = new string('x', 64);
            Check.Equal(sixtyFour, BustedScreenFormat.Clamp(sixtyFour), "Clamp keeps 64 chars");
            Check.Equal(new string('x', 63) + "\u2026", BustedScreenFormat.Clamp(sixtyFour + "y"), "Clamp cuts 65 to 63 + ellipsis");
            Check.Equal("", BustedScreenFormat.Clamp(null), "Clamp null -> ''");

            // null-safety
            Check.Equal("BUSTED", BustedScreenFormat.Kicker(null), "Kicker(null)");
            Check.Equal("", BustedScreenFormat.TitleLine(null), "TitleLine(null)");
            Check.Equal("", BustedScreenFormat.PlaceLine(null), "PlaceLine(null)");
            Check.Equal(0, BustedScreenFormat.ConfiscationLines(null).Count, "ConfiscationLines(null)");
            Check.Equal("Fine: $0", BustedScreenFormat.FineLine(null), "FineLine(null)");
            Check.Equal("", BustedScreenFormat.HeatLine(null), "HeatLine(null)");
            Check.Equal("", BustedScreenFormat.SuspicionLine(null), "SuspicionLine(null)");
            Check.Equal("Time skipped: none", BustedScreenFormat.TimeLine(null), "TimeLine(null)");
            Check.Equal("Wake at Precinct", BustedScreenFormat.WakeLine(null), "WakeLine(null)");
            Check.Equal(0, BustedScreenFormat.Build(null).Count, "Build(null)");

            // full arrest sample
            BustedInfo s = SampleBusted();
            Check.Equal("BUSTED", BustedScreenFormat.Kicker(s), "kicker busted");
            Check.Equal("Arrested \u2014 Heat 62 \u2192 18", BustedScreenFormat.TitleLine(s), "title with heat move");
            Check.Equal("Ashford Precinct \u00B7 22:00", BustedScreenFormat.PlaceLine(s), "place line");
            List<string> seized = BustedScreenFormat.ConfiscationLines(s);
            Check.Equal(1, seized.Count, "one seized stack -> one line");
            Check.Equal("Confiscated: 6 \u00D7 House Elixir (Baggie)", seized[0], "confiscated item line");
            Check.Equal("Fine: \u2212$240 dirty", BustedScreenFormat.FineLine(s), "fine line (dirty cash)");
            Check.Equal("Heat reset: 62 \u2192 18", BustedScreenFormat.HeatLine(s), "heat reset line");
            Check.Equal("Suspicion: 70 \u2192 10 (reset)", BustedScreenFormat.SuspicionLine(s), "suspicion reset line");
            Check.Equal("Time skipped: 22:00 \u2192 07:00 (9 h)", BustedScreenFormat.TimeLine(s), "time skipped line");
            Check.Equal("Wake at Precinct", BustedScreenFormat.WakeLine(s), "wake at precinct");
            List<string> lines = BustedScreenFormat.Build(s);
            Check.Equal(7, lines.Count, "body: confiscated, fine, heat, suspicion, time, wake, state");
            Check.Equal("Confiscated: 6 \u00D7 House Elixir (Baggie)", lines[0], "line 0");
            Check.Equal("Fine: \u2212$240 dirty", lines[1], "line 1");
            Check.Equal("Heat reset: 62 \u2192 18", lines[2], "line 2");
            Check.Equal("Suspicion: 70 \u2192 10 (reset)", lines[3], "line 3");
            Check.Equal("Time skipped: 22:00 \u2192 07:00 (9 h)", lines[4], "line 4");
            Check.Equal("Wake at Precinct", lines[5], "line 5");
            Check.Equal("Case closed \u2014 stay clean for a while.", lines[6], "line 6 (state copy)");
            CheckClamped(lines, "sample");

            // Core's arrest path: city Heat unchanged -> "Heat: 62 — unchanged", title falls back to the city
            s.HeatAfter = 62;
            Check.Equal("Arrested \u2014 Ashford", BustedScreenFormat.TitleLine(s), "title without heat move uses the city");
            Check.Equal("Heat: 62 \u2014 unchanged", BustedScreenFormat.HeatLine(s), "unchanged heat line");
            s.HeatBefore = -1;
            Check.Equal("", BustedScreenFormat.HeatLine(s), "unknown heat -> no line");
            s.HeatBefore = 62;

            // totals-only fallback (no item list) + zero items
            s.Items.Clear();
            s.ConfiscatedHotbarUnits = 9;
            s.ConfiscatedTrunkUnits = 0;
            s.ConfiscatedHotbarPackUnits = 9;
            Check.Equal("Confiscated: 9 units (hotbar 9 \u00B7 trunk 0)", BustedScreenFormat.ConfiscationLines(s)[0], "totals line");
            s.ConfiscatedHotbarUnits = 0;
            s.ConfiscatedHotbarPackUnits = 0;
            Check.Equal("Confiscated: none", BustedScreenFormat.ConfiscationLines(s)[0], "nothing seized -> none");

            // huge fine stays within 64 chars; fine 0
            s.Fine = 1234567;
            Check.Equal("Fine: \u2212$1,234,567 dirty", BustedScreenFormat.FineLine(s), "huge fine with separators");
            Check.True(BustedScreenFormat.FineLine(s).Length <= 64, "huge fine line <= 64");
            s.Fine = 0;
            Check.Equal("Fine: $0", BustedScreenFormat.FineLine(s), "no fine");

            // no jail -> "Time skipped: none"; multi-day sentence
            s.JailTicks = 0;
            Check.Equal("Time skipped: none", BustedScreenFormat.TimeLine(s), "no jail -> none");
            s.JailTicks = 32;
            Check.Equal("Time skipped: 22:00 \u2192 06:00 (1 day, 8 h)", BustedScreenFormat.TimeLine(s), "32 h sentence");

            // Released / wake variant
            BustedInfo r = new BustedInfo();
            r.Released = true;
            r.CityName = "Ashford";
            r.HourAtBust = 22;
            r.JailTicks = 9;
            r.WakeHour = 7;
            r.Fine = 0;
            Check.Equal("RELEASED", BustedScreenFormat.Kicker(r), "released kicker");
            Check.Equal("Released \u2014 07:00", BustedScreenFormat.TitleLine(r), "released title");
            Check.Equal("Motel Room 14 \u00B7 Ashford \u00B7 07:00", BustedScreenFormat.PlaceLine(r), "released place line");
            Check.Equal("Wake at Motel", BustedScreenFormat.WakeLine(r), "wake at motel");
            Check.Equal("Time skipped: 22:00 \u2192 07:00 (9 h)", BustedScreenFormat.TimeLine(r), "released time line");
            List<string> rl = BustedScreenFormat.Build(r);
            Check.Equal(5, rl.Count, "released body: confiscated, fine, time, wake, state (no heat/suspicion)");
            Check.Equal("Wake at Motel", rl[3], "released wake line position");
            CheckClamped(rl, "released");

            // long product name clamps the whole line
            BustedInfo longName = SampleBusted();
            longName.Items[0].ProductName = new string('W', 70);
            List<string> ll = BustedScreenFormat.Build(longName);
            CheckClamped(ll, "long name");
            Check.True(ll[0].EndsWith("\u2026", StringComparison.Ordinal), "long confiscated line ends with ellipsis");
        }

        // ------------------------------------------------------------------ 2. real Core frisk -> snapshot -> lines

        private static void BustedFormat_RealCore_Frisk_FromGame_Snapshot()
        {
            GameManager gm = NewGame();
            Check.True(gm.AddProductUnits("herb", 1.0f, null, 6).success, "fixture: 6 loose herb");
            BottleStock jar = new BottleStock("bourbon", null, 100, 2);
            jar.packageTier = PackageTiers.Jar;
            Check.True(gm.AddBottle(jar).success, "fixture: 2 jars of bourbon");
            CityState city = gm.State.FindCity("ashford");
            city.heat = 62;
            long tickBefore = gm.State.tickIndex;

            BustedBefore before = BustedBefore.Capture(gm);
            Check.Equal(tickBefore, before.Tick, "snapshot tick");
            Check.Equal(500, before.DirtyCash, "snapshot dirty cash 500");
            Check.Equal(62, before.CityHeat, "snapshot city heat 62");
            Check.Equal(0, before.Suspicion, "snapshot suspicion 0");
            Check.Equal(2, before.Contraband.Count, "snapshot sees the 2 contraband stacks");
            Check.Equal("Herb", before.Contraband[0].ProductName, "item 0 name from the catalog");
            Check.Equal(PackageTiers.Loose, before.Contraband[0].PackTier, "item 0 tier loose");
            Check.Equal(6, before.Contraband[0].PackUnits, "item 0 pack units");
            Check.Equal(6, before.Contraband[0].Units, "item 0 units");
            Check.Equal("Bourbon", before.Contraband[1].ProductName, "item 1 name");
            Check.Equal(PackageTiers.Jar, before.Contraband[1].PackTier, "item 1 tier jar");
            Check.Equal(2, before.Contraband[1].PackUnits, "item 1 pack units (2 jars)");
            Check.Equal(10, before.Contraband[1].Units, "item 1 units (2 jars x 5)");
            Check.Equal(8, before.TotalPackUnits, "snapshot total pack units 8");
            Check.Equal(16, before.TotalUnits, "snapshot total units 16");

            FriskResult result = gm.ResolveFrisk(false);
            Check.Equal("caught", result.outcome, "frisk caught");
            Check.Equal(100, result.fine, "fine = 20 % of 500 dirty = $100");
            Check.Equal(8, result.jailTicks, "jail 8 ticks");
            Check.Equal(8, result.confiscatedHotbarPackUnits, "8 pack units confiscated");
            Check.Equal(16, result.confiscatedHotbarUnits, "16 units confiscated");
            Check.Equal(0, result.confiscatedTrunkUnits, "no trunk units");
            Check.Equal("under_arrest", result.newState, "newState under_arrest");
            Check.Equal(10, result.newInvestigationHeat, "suspicion reset to 10");
            Check.Equal("under_arrest", gm.InvestigationState, "state under_arrest");
            Check.Equal(400, gm.State.player.dirtyCash, "dirty cash 400 after the fine");
            Check.Equal(0, gm.BottleCount, "carried bottles confiscated");
            Check.Equal(62, city.heat, "Core fact: the arrest leaves city Heat at 62 (no Heat reset in Core)");
            Check.Equal(tickBefore + 8, gm.JailUntilTick, "jailUntilTick = tick + 8");

            BustedInfo info = BustedScreenFormat.FromGame(gm, result, before);
            Check.Equal("caught", info.Outcome, "info outcome");
            Check.False(info.Released, "arrest variant");
            Check.Equal("Ashford", info.CityName, "city name");
            Check.Equal(tickBefore, info.TickAtBust, "tick at bust = lastFriskTick");
            Check.Equal(7, info.HourAtBust, "hour at bust = 07:00");
            Check.Equal(8, info.JailTicks, "jail ticks");
            Check.Equal(tickBefore + 8, info.JailUntilTick, "jail until tick");
            Check.Equal(100, info.Fine, "fine");
            Check.Equal(500, info.DirtyBefore, "dirty before");
            Check.Equal(400, info.DirtyAfter, "dirty after");
            Check.Equal(62, info.HeatBefore, "heat before");
            Check.Equal(62, info.HeatAfter, "heat after (unchanged)");
            Check.Equal(0, info.SuspicionBefore, "suspicion before");
            Check.Equal(10, info.SuspicionAfter, "suspicion after");
            Check.Equal(2, info.Items.Count, "full seizure -> 2 per-stack item lines");

            Check.Equal("BUSTED", BustedScreenFormat.Kicker(info), "kicker");
            Check.Equal("Arrested \u2014 Ashford", BustedScreenFormat.TitleLine(info), "title (heat unchanged -> city)");
            Check.Equal("Ashford Precinct \u00B7 07:00", BustedScreenFormat.PlaceLine(info), "place");
            List<string> seized = BustedScreenFormat.ConfiscationLines(info);
            Check.Equal(2, seized.Count, "two confiscated lines");
            Check.Equal("Confiscated: 6 \u00D7 Herb (Loose)", seized[0], "herb line");
            Check.Equal("Confiscated: 2 \u00D7 Bourbon (Jar)", seized[1], "bourbon jar line");
            Check.Equal("Fine: \u2212$100 dirty", BustedScreenFormat.FineLine(info), "fine line");
            Check.Equal("Heat: 62 \u2014 unchanged", BustedScreenFormat.HeatLine(info), "heat unchanged line");
            Check.Equal("Suspicion: 0 \u2192 10 (reset)", BustedScreenFormat.SuspicionLine(info), "suspicion reset line");
            Check.Equal("Time skipped: 07:00 \u2192 15:00 (8 h)", BustedScreenFormat.TimeLine(info), "time line (07:00 + 8 h)");
            Check.Equal("Wake at Precinct", BustedScreenFormat.WakeLine(info), "wake line");
            List<string> lines = BustedScreenFormat.Build(info);
            Check.Equal(8, lines.Count, "real arrest body: 2 confiscated + fine + heat + suspicion + time + wake + state");
            CheckClamped(lines, "real arrest");

            // Released variant built from the same game (amber RELEASED, Wake at Motel, 07:00 wake hour)
            BustedInfo released = BustedScreenFormat.FromGame(gm, result, before, true);
            Check.True(released.Released, "released flag");
            Check.Equal("RELEASED", BustedScreenFormat.Kicker(released), "released kicker");
            Check.Equal("Released \u2014 07:00", BustedScreenFormat.TitleLine(released), "released title (wakeHour 7)");
            Check.Equal("Motel Room 14 \u00B7 Ashford \u00B7 07:00", BustedScreenFormat.PlaceLine(released), "released place");
            Check.Equal("Wake at Motel", BustedScreenFormat.WakeLine(released), "released wake line");

            // partial confiscation (friskConfiscateFraction 0.5): no per-stack list -> totals line
            BalanceConfig halfCfg = NewConfig();
            halfCfg.friskConfiscateFraction = 0.5f;
            GameManager half = NewGame(halfCfg);
            Check.True(half.AddProductUnits("herb", 1.0f, null, 3).success, "fixture: 3 herb");
            BustedBefore halfBefore = BustedBefore.Capture(half);
            FriskResult halfResult = half.ResolveFrisk(false);
            Check.Equal("caught", halfResult.outcome, "half: caught");
            Check.Equal(2, halfResult.confiscatedHotbarPackUnits, "half: ceil(3 x 0.5) = 2 pack units");
            BustedInfo halfInfo = BustedScreenFormat.FromGame(half, halfResult, halfBefore);
            Check.Equal(0, halfInfo.Items.Count, "partial seizure: no per-stack list");
            Check.Equal("Confiscated: 2 units (hotbar 2 \u00B7 trunk 0)", BustedScreenFormat.ConfiscationLines(halfInfo)[0], "partial seizure -> totals line");

            // trunk container stack is in scope (hotbar + trunks)
            GameManager gmT = NewGame();
            Check.True(gmT.AddProductUnits("herb", 1.0f, null, 1).success, "fixture: 1 herb in the hotbar");
            ContainerState trunk = new ContainerState();
            trunk.id = "trunk_1";
            trunk.kind = ContainerKinds.Trunk;
            trunk.ownerId = OwnerIds.Player;
            trunk.stacks = new List<ItemStack>();
            trunk.stacks.Add(new ItemStack("bourbon", "bourbon", null, "", 1f, PackageTiers.Jar, 1));
            gmT.State.player.containers = new List<ContainerState> { trunk };
            BustedBefore tBefore = BustedBefore.Capture(gmT);
            Check.Equal(2, tBefore.Contraband.Count, "snapshot sees the hotbar stack + the trunk stack");
            Check.True(tBefore.Contraband[1].FromTrunk, "trunk item flagged");
            FriskResult tResult = gmT.ResolveFrisk(false);
            Check.Equal("caught", tResult.outcome, "trunk: caught");
            Check.Equal(1, tResult.confiscatedTrunkPackUnits, "trunk: 1 pack unit confiscated");
            Check.Equal(5, tResult.confiscatedTrunkUnits, "trunk: 5 units confiscated");
            BustedInfo tInfo = BustedScreenFormat.FromGame(gmT, tResult, tBefore);
            Check.Equal(2, tInfo.Items.Count, "trunk scenario: 2 per-stack lines");
            List<string> tLines = BustedScreenFormat.ConfiscationLines(tInfo);
            Check.Equal("Confiscated: 1 \u00D7 Herb (Loose)", tLines[0], "trunk scenario: hotbar line");
            Check.Equal("Confiscated: 1 \u00D7 Bourbon (Jar)", tLines[1], "trunk scenario: trunk line");

            // poll-detected arrest without a FriskResult (InvestigationRules.Tick path): no fine / nothing seized, jail = friskJailTicks
            GameManager gm2 = NewGame();
            BustedBefore b2 = BustedBefore.Capture(gm2);
            BustedInfo tickInfo = BustedScreenFormat.FromGame(gm2, null, b2);
            Check.Equal(8, tickInfo.JailTicks, "null result -> jail = cfg.friskJailTicks (8)");
            Check.Equal(0, tickInfo.Fine, "null result -> no fine");
            Check.Equal(0, tickInfo.Items.Count, "null result -> no items");
            Check.Equal("Confiscated: none", BustedScreenFormat.ConfiscationLines(tickInfo)[0], "null result -> nothing seized");
            Check.Equal("Fine: $0", BustedScreenFormat.FineLine(tickInfo), "null result -> $0 fine");

            // null game -> default info (null-safe)
            BustedInfo none = BustedScreenFormat.FromGame(null, null, null);
            Check.Equal("BUSTED", BustedScreenFormat.Kicker(none), "null game: kicker");
            Check.Equal("Arrested", BustedScreenFormat.TitleLine(none), "null game: title fallback");
            Check.Equal("Time skipped: none", BustedScreenFormat.TimeLine(none), "null game: no time line");
            CheckClamped(BustedScreenFormat.Build(none), "null game");
        }

        // ------------------------------------------------------------------ 3. director (real Core + stub UI)

        private static void BustedDirector_RealCore_ShowsOnce_Resets_NullSafe()
        {
            BustedUI.ResetStub();
            GameManager gm = NewGame();
            SetInstance(gm);
            Check.True(gm.AddProductUnits("herb", 1.0f, null, 6).success, "fixture: 6 herb");
            SearchInteractable search = Attach<SearchInteractable>("Search");

            BustedDirector director = Attach<BustedDirector>("BustedDirector");
            director.Poll();
            Check.Equal(null, director.LastBusted, "clean state: nothing busted yet");
            Check.False(director.Announced, "clean state: not announced");
            Check.False(director.IsOpen, "clean state: panel closed");

            // no BustedUI in the scene: the arrest is still recorded, LastShown false, no throw
            search.Interact();
            Check.Equal("caught", search.LastOutcome, "SearchInteractable caught");
            Check.True(director.Announced, "arrest announced");
            Check.True(director.LastBusted != null, "LastBusted recorded without a UI");
            Check.False(director.LastShown, "no UI: LastShown false");
            Check.Equal("BustedUI not found", director.LastError, "no UI: LastError");
            Check.Equal("caught", director.LastBusted.Outcome, "LastBusted outcome");
            Check.Equal(100, director.LastBusted.Fine, "LastBusted fine from the FriskResult");
            Check.Equal(1, director.LastBusted.Items.Count, "LastBusted per-stack item (from the pre-arrest snapshot)");
            Check.Equal("Confiscated: 6 \u00D7 Herb (Loose)", BustedScreenFormat.ConfiscationLines(director.LastBusted)[0], "LastBusted confiscated line");
            Check.Equal("Time skipped: 07:00 \u2192 15:00 (8 h)", BustedScreenFormat.TimeLine(director.LastBusted), "LastBusted time line");

            // UI appears later: repeated polls do not re-announce the same arrest
            BustedUI ui = Attach<BustedUI>("BustedUI");
            director.Poll();
            director.Poll();
            Check.Equal(0, BustedUI.ShowCalls, "same arrest: panel not reopened by later polls");

            // state leaves under_arrest -> latch resets; next arrest opens the panel once
            gm.State.player.jailUntilTick = 0;
            gm.State.player.investigationState = InvestigationStates.Clear;
            director.Poll();
            Check.False(director.Announced, "left under_arrest -> latch reset");
            Check.Equal(0, BustedUI.ShowCalls, "no show while clear");

            Check.True(gm.AddProductUnits("herb", 1.0f, null, 2).success, "fixture: 2 herb");
            BottleStock bag = new BottleStock("bourbon", null, 100, 1);
            bag.packageTier = PackageTiers.Baggie;
            Check.True(gm.AddBottle(bag).success, "fixture: 1 baggie");
            director.Poll();   // refresh the pre-arrest snapshot
            search.Interact();
            Check.Equal("caught", search.LastOutcome, "second frisk caught");
            Check.Equal(1, BustedUI.ShowCalls, "panel shown once through the duck-typed ShowInfo");
            Check.True(director.LastShown, "LastShown true");
            Check.Equal("", director.LastError, "no error with the UI present");
            Check.True(BustedUI.LastInfo != null, "stub received the BustedInfo");
            Check.Equal(2, BustedUI.LastInfo.Items.Count, "second bust: 2 per-stack lines (herb + baggie)");
            Check.Equal("Confiscated: 1 \u00D7 Bourbon (Baggie)", BustedScreenFormat.ConfiscationLines(BustedUI.LastInfo)[1], "baggie line");
            Check.Equal(80, BustedUI.LastInfo.Fine, "fine = 20 % of the 400 dirty left after the first fine (500 -> 400 -> 320)");
            ui.IsOpen = true;
            Check.True(director.IsOpen, "IsOpen reflects the panel's IsOpen property (reflection)");
            ui.IsOpen = false;
            Check.False(director.IsOpen, "IsOpen false when the panel is closed");
            director.Poll();
            Check.Equal(1, BustedUI.ShowCalls, "one-shot: polls while under_arrest never reopen");

            // poll-detected arrest (no SearchInteractable event): gm.ResolveFrisk called directly
            gm.State.player.jailUntilTick = 0;
            gm.State.player.investigationState = InvestigationStates.Clear;
            director.Poll();
            Check.True(gm.AddProductUnits("herb", 1.0f, null, 3).success, "fixture: 3 herb before the direct frisk");
            director.Poll();   // pre-arrest snapshot
            FriskResult direct = gm.ResolveFrisk(false);
            Check.Equal("caught", direct.outcome, "direct ResolveFrisk caught");
            director.Poll();
            Check.Equal(2, BustedUI.ShowCalls, "poll-detected arrest shows the panel too");
            Check.Equal(null, BustedUI.LastInfo.Outcome == null ? "x" : null, "info present");
            Check.Equal(1, BustedUI.LastInfo.Items.Count, "poll-detected arrest: per-stack list from the snapshot");
            Check.Equal(64, BustedUI.LastInfo.Fine, "poll-detected arrest: fine 20 % of 320 dirty = 64");
            director.Poll();
            Check.Equal(2, BustedUI.ShowCalls, "still one-shot after the poll-detected arrest");

            // ShowInfo declines (stub ReturnValue false) -> LastShown false, LastError set
            gm.State.player.jailUntilTick = 0;
            gm.State.player.investigationState = InvestigationStates.Clear;
            director.Poll();
            BustedUI.ReturnValue = false;
            gm.State.player.investigationState = InvestigationStates.UnderArrest;
            director.Poll();
            Check.False(director.LastShown, "ShowInfo false -> LastShown false");
            Check.Equal("BustedUI not found", director.LastError, "ShowInfo false -> LastError");
            BustedUI.ReturnValue = true;

            // no GameManager -> safe no-op
            BustedUI.ResetStub();
            SetInstance(null);
            director.Poll();
            Check.False(director.Announced, "no game: nothing announced");
            Check.Equal(0, BustedUI.ShowCalls, "no game: no show");
        }
    }
}

namespace Underlord.UI
{
    /// <summary>
    /// HARNESS STUB of the real BustedUI (Scripts/UI/BustedUI.cs is not compiled in HandsVerifier —
    /// the real runtime panel runs in the temp UI harness + real-DLL csc). Same full type name and
    /// the static bool ShowInfo(BustedInfo) entry BustedDirector invokes through reflection.
    /// </summary>
    public class BustedUI : UnityEngine.MonoBehaviour
    {
        public static int ShowCalls;
        public static BustedInfo LastInfo;
        public static bool ReturnValue = true;

        public bool IsOpen { get; set; }

        public static void ResetStub()
        {
            ShowCalls = 0;
            LastInfo = null;
            ReturnValue = true;
        }

        public static bool ShowInfo(BustedInfo info)
        {
            if (!ReturnValue || info == null) return false;
            ShowCalls++;
            LastInfo = info;
            return true;
        }
    }
}
