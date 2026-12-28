using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.UI;
using UnityEngine;

namespace Underlord.UI
{
    /// <summary>
    /// HARNESS STUB of the real vehicle panel (Scripts/UI/VehiclePanelUI.cs is NOT compiled into
    /// HandsVerifier — it needs the full UnityEngine.UI / EventSystems surface). Same full type
    /// name + the public bool OpenForVehicleInteractable(VehicleInteractable) method that
    /// VehicleInteractable.Interact() invokes by reflection (UL.Gameplay cannot reference UL.UI).
    /// </summary>
    public sealed class VehiclePanelUI : UnityEngine.MonoBehaviour
    {
        public readonly List<Underlord.Gameplay.VehicleInteractable> Opened = new List<Underlord.Gameplay.VehicleInteractable>();
        public bool ReturnValue = true;

        public bool OpenForVehicleInteractable(Underlord.Gameplay.VehicleInteractable interactable)
        {
            Opened.Add(interactable);
            return ReturnValue;
        }
    }
}

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// PM T-48 / H-27 — System 9 vehicles runtime: pure VehicleFormat copy + destination rows +
    /// fuel tone/bar + refuel labels + Core-error mapping, engine-free VehicleActions over the
    /// real Core (NewGame starting sedan fuel 60 -> destinations -> TryDrive locked / reachable ->
    /// fuel burned, ticks advanced, city + car moved, vehicle_driven logged; TryFillUp refuel /
    /// tank full / no clean cash), the HUD/prompt helper reads and the VehicleInteractable
    /// reflection hook (legacy feedback when no panel).
    /// </summary>
    public static partial class Tests
    {
        public static IEnumerable<KeyValuePair<string, Action>> VehicleRuntimeTests()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            l.Add(T("VehicleFormat_Copy_Gauge_Tone_Chip_Prompt_Keys", VehicleFormat_Copy_Gauge_Tone_Chip_Prompt_Keys));
            l.Add(T("VehicleFormat_Destinations_Here_Locked_Jailed_Fuel_And_Detail", VehicleFormat_Destinations_Here_Locked_Jailed_Fuel_And_Detail));
            l.Add(T("VehicleFormat_Math_Parity_With_Core_VehicleRules", VehicleFormat_Math_Parity_With_Core_VehicleRules));
            l.Add(T("VehicleFormat_Refuel_Labels_Feedback_ErrorMapping", VehicleFormat_Refuel_Labels_Feedback_ErrorMapping));
            l.Add(T("VehicleActions_RealCore_Destinations_Drive_Locked_Millport_OutOfFuel", VehicleActions_RealCore_Destinations_Drive_Locked_Millport_OutOfFuel));
            l.Add(T("VehicleActions_RealCore_Refuel_FillUp_Full_NoCash_Events", VehicleActions_RealCore_Refuel_FillUp_Full_NoCash_Events));
            l.Add(T("VehicleActions_Hud_And_Prompt_Reads_By_City", VehicleActions_Hud_And_Prompt_Reads_By_City));
            l.Add(T("VehicleInteractable_Prompt_Hook_Legacy_NoPanel_Flag_NoCar", VehicleInteractable_Prompt_Hook_Legacy_NoPanel_Flag_NoCar));
            l.Add(T("VehicleRuntime_Static_SourceGuards", VehicleRuntime_Static_SourceGuards));
            return l;
        }

        // ------------------------------------------------------------------ fixtures

        private static WorldCatalog VehicleCatalog(bool withVehicle = true, bool withRoute = true)
        {
            WorldCatalog c = NewCatalog();
            c.cities.Add(new CityData { id = "redmesa", displayName = "Red Mesa", sceneName = "City_B", unlockLevel = 2, neighbors = new List<string> { "ashford" }, startingFactionId = "reds" });
            c.cities.Add(new CityData { id = "millport", displayName = "Millport", sceneName = "City_Millport", unlockLevel = 3, neighbors = new List<string> { "ashford" }, startingFactionId = "reds" });
            c.cities.Add(new CityData { id = "cedar_crest", displayName = "Cedar Crest", sceneName = "City_Cedar_Crest", unlockLevel = 6, neighbors = new List<string>(), startingFactionId = "reds" });
            if (withVehicle)
            {
                c.vehicles.Add(new VehicleData { id = "sedan", kind = "car", displayName = "The Sedan", plate = "HRL-0413", fuelStart = 60, speed = 60 });
            }
            if (withRoute)
            {
                c.routes.Add(new RouteData { fromCityId = "ashford", toCityId = "millport", travelTicks = 6 });
            }
            return c;
        }

        private static GameManager VehicleNewGame(out WorldCatalog catalog, bool withVehicle = true, bool withRoute = true)
        {
            catalog = VehicleCatalog(withVehicle, withRoute);
            BalanceConfig cfg = NewConfig();
            GameManager gm = new GameManager(cfg, catalog);
            gm.NewGame();
            SetInstance(gm);
            return gm;
        }

        private static VehicleTuning VehicleTuningOf(BalanceConfig cfg)
        {
            return VehicleActions.TuningOf(cfg);
        }

        private static VehicleDestinationSource VehicleSrc(string id, string name, int unlock, int travelTicks, bool here, bool unlocked)
        {
            VehicleDestinationSource s = new VehicleDestinationSource();
            s.cityId = id;
            s.displayName = name;
            s.unlockLevel = unlock;
            s.travelTicks = travelTicks;
            s.here = here;
            s.unlocked = unlocked;
            return s;
        }

        // ------------------------------------------------------------------ 1. pure copy

        private static void VehicleFormat_Copy_Gauge_Tone_Chip_Prompt_Keys()
        {
            Check.Equal("VEHICLE_Panel", VehicleFormat.PanelName, "panel name");
            Check.Equal("The Sedan \u00B7 60 / 100", VehicleFormat.GaugeLine("The Sedan", 60, 100), "gauge line");
            Check.Equal("The Sedan \u00B7 0 / 100", VehicleFormat.GaugeLine("The Sedan", -5, 0), "gauge clamps negative fuel / zero cap -> 100");
            Check.Equal("The Sedan \u00B7 100 / 100", VehicleFormat.GaugeLine("The Sedan", 150, 100), "gauge clamps above cap");
            Check.Equal("Vehicle \u00B7 10 / 50", VehicleFormat.GaugeLine(null, 10, 50), "null display name -> Vehicle");
            Check.Equal("THE SEDAN \u00B7 HRL-0413", VehicleFormat.Kicker("The Sedan", "HRL-0413"), "kicker");
            Check.Equal("THE SEDAN", VehicleFormat.Kicker("The Sedan", ""), "kicker no plate");
            Check.Equal("THE SEDAN", VehicleFormat.Kicker("The Sedan", null), "kicker null plate");
            Check.Equal("SEDAN", VehicleFormat.ChipLabel("The Sedan"), "chip label strips The");
            Check.Equal("SEDAN", VehicleFormat.ChipLabel("The Sedan"), "chip label");
            Check.Equal("VEHICLE", VehicleFormat.ChipLabel(""), "chip label empty display name -> VEHICLE");
            Check.Equal("SEDAN", VehicleFormat.ChipLabel("  the sedan  "), "chip label trims + strips The");
            Check.Equal("SEDAN 60", VehicleFormat.HudChip("The Sedan", 60), "HUD chip short");
            Check.Equal("SEDAN 60/100", VehicleFormat.HudChipFull("The Sedan", 60, 100), "HUD chip full");
            Check.Equal("SEDAN 0/100", VehicleFormat.HudChipFull("The Sedan", -3, 0), "HUD chip full clamps");

            // fuel tone thresholds: amber <= 25 %, red <= 10 % / 0
            Check.Equal(VehicleFuelTone.Normal, VehicleFormat.FuelTone(100, 100), "100 -> Normal");
            Check.Equal(VehicleFuelTone.Normal, VehicleFormat.FuelTone(26, 100), "26 -> Normal");
            Check.Equal(VehicleFuelTone.Low, VehicleFormat.FuelTone(25, 100), "25 -> Low (25 %)");
            Check.Equal(VehicleFuelTone.Low, VehicleFormat.FuelTone(11, 100), "11 -> Low");
            Check.Equal(VehicleFuelTone.Critical, VehicleFormat.FuelTone(10, 100), "10 -> Critical (10 %)");
            Check.Equal(VehicleFuelTone.Critical, VehicleFormat.FuelTone(1, 100), "1 -> Critical");
            Check.Equal(VehicleFuelTone.Critical, VehicleFormat.FuelTone(0, 100), "0 -> Critical");
            Check.Equal(VehicleFuelTone.Critical, VehicleFormat.FuelTone(-4, 100), "negative -> Critical");
            Check.Equal(VehicleFuelTone.Low, VehicleFormat.FuelTone(12, 50), "12/50 (24 %) -> Low");
            Check.Equal(VehicleFuelTone.Normal, VehicleFormat.FuelTone(13, 50), "13/50 (26 %) -> Normal");
            Check.Equal(VehicleFuelTone.Critical, VehicleFormat.FuelTone(5, 50), "5/50 (10 %) -> Critical");
            Check.Equal(VehicleFuelTone.Critical, VehicleFormat.FuelTone(0, 0), "0 fuel zero cap -> Critical");
            Check.Equal("normal", VehicleFormat.ToneKey(VehicleFuelTone.Normal), "tone key normal");
            Check.Equal("low", VehicleFormat.ToneKey(VehicleFuelTone.Low), "tone key low");
            Check.Equal("critical", VehicleFormat.ToneKey(VehicleFuelTone.Critical), "tone key critical");

            Check.Near(0.6f, VehicleFormat.FuelFill01(60, 100), 0.0001f, "fill 60/100");
            Check.Near(1f, VehicleFormat.FuelFill01(120, 100), 0.0001f, "fill clamps to 1");
            Check.Near(0f, VehicleFormat.FuelFill01(-5, 100), 0.0001f, "fill clamps to 0");
            Check.Near(0.5f, VehicleFormat.FuelFill01(25, 50), 0.0001f, "fill 25/50");
            Check.Equal(60, VehicleFormat.FuelPercent(60, 100), "fuel percent 60");
            Check.Equal(100, VehicleFormat.FuelPercent(999, 100), "fuel percent clamps 100");

            Check.Equal("The Sedan \u2014 60 / 100 fuel \u00B7 drive or refuel", VehicleFormat.PromptLine("The Sedan", 60, 100), "prompt line");
            Check.True(VehicleFormat.PromptLine("The Sedan", 60, 100).Length <= VehicleFormat.PromptMaxChars, "prompt <= 64");
            Check.Equal("The Sedan: 60/100", VehicleFormat.FillPrompt("{name}: {fuel}/{cap}", "fallback", "The Sedan", 60, 100), "FillPrompt tokens");
            Check.Equal("The Sedan \u2014 60 / 100 fuel \u00B7 drive or refuel", VehicleFormat.FillPrompt("", "The Sedan \u2014 60 / 100 fuel \u00B7 drive or refuel", "The Sedan", 60, 100), "FillPrompt empty template -> fallback");
            Check.Equal("The Sedan \u2014 60 / 100 fuel \u00B7 drive or refuel", VehicleFormat.FillPrompt("   ", "The Sedan \u2014 60 / 100 fuel \u00B7 drive or refuel", "The Sedan", 60, 100), "FillPrompt blank template -> fallback");
            Check.Equal("Get in your car", VehicleFormat.FillPrompt("Get in your car", "fallback", "The Sedan", 60, 100), "FillPrompt static template");

            Check.Equal("[W/S] destination \u00B7 [Enter] Drive \u00B7 [R] Refuel \u00B7 [Esc] close", VehicleFormat.Hint, "hint exact");
            Check.True(VehicleFormat.Hint.Length <= VehicleFormat.HintMaxChars, "hint <= 64");
            Check.Equal("[Enter] Drive", VehicleFormat.DrivePillLabel, "drive pill label");
            Check.Equal("[R] Refuel 50 \u2014 $40", VehicleFormat.RefuelPillLabel("Refuel 50 \u2014 $40"), "refuel pill label");

            Check.Equal(VehiclePanelKey.Up, VehicleFormat.KeyAction("W", false), "W -> Up");
            Check.Equal(VehiclePanelKey.Up, VehicleFormat.KeyAction("UpArrow", false), "UpArrow -> Up");
            Check.Equal(VehiclePanelKey.Down, VehicleFormat.KeyAction("S", false), "S -> Down");
            Check.Equal(VehiclePanelKey.Down, VehicleFormat.KeyAction("DownArrow", false), "DownArrow -> Down");
            Check.Equal(VehiclePanelKey.Drive, VehicleFormat.KeyAction("Return", false), "Return -> Drive");
            Check.Equal(VehiclePanelKey.Drive, VehicleFormat.KeyAction("KeypadEnter", true), "KeypadEnter -> Drive");
            Check.Equal(VehiclePanelKey.Refuel, VehicleFormat.KeyAction("R", false), "R -> Refuel");
            Check.Equal(VehiclePanelKey.Refuel, VehicleFormat.KeyAction("r", true), "lowercase r -> Refuel");
            Check.Equal(VehiclePanelKey.Close, VehicleFormat.KeyAction("Escape", false), "Escape -> Close");
            Check.Equal(VehiclePanelKey.None, VehicleFormat.KeyAction("Z", false), "Z -> None");
            Check.Equal(VehiclePanelKey.None, VehicleFormat.KeyAction(null, false), "null -> None");

            Check.Equal("abc\u2026", VehicleFormat.Clip("abcdefgh", 4), "Clip 4");
            Check.Equal("abc", VehicleFormat.Clip("abc", 10), "Clip short");
            Check.Equal("", VehicleFormat.Clip(null, 10), "Clip null");
            Check.Equal("", VehicleFormat.Clip("abc", 0), "Clip 0");

            string[] rows =
            {
                VehicleFormat.DrivingLine, VehicleFormat.AlreadyHere, VehicleFormat.OutOfFuel, VehicleFormat.JailedLine,
                VehicleFormat.LockedLine(3), VehicleFormat.NoVehicle, VehicleFormat.CarElsewhere, VehicleFormat.NoRunActive,
                VehicleFormat.TankFull, VehicleFormat.NoCleanCash, VehicleFormat.DriveFailed, VehicleFormat.RefuelFailed,
                VehicleFormat.NoDestination, VehicleFormat.DriveSuccessLine("Cedar Crest", 6, 60, 30),
                VehicleFormat.Refuelled(50, 40), VehicleFormat.RefuelLabelFrom(20, 100, 50, 40, 200),
                VehicleFormat.DetailLine(new VehicleDestinationRow { displayName = "Millport", driveHours = 3, fuelCost = 15, reachable = true })
            };
            for (int i = 0; i < rows.Length; i++)
            {
                Check.True(rows[i].Length > 0 && rows[i].Length <= 48, "row/feedback copy <= 48: " + rows[i] + " (" + rows[i].Length + ")");
            }
        }

        // ------------------------------------------------------------------ 2. destinations

        private static void VehicleFormat_Destinations_Here_Locked_Jailed_Fuel_And_Detail()
        {
            VehicleTuning tuning = VehicleTuningOf(NewConfig());
            Check.Equal(100, VehicleFormat.TankCapacity(tuning), "tank capacity from tuning");
            List<VehicleDestinationSource> srcs = new List<VehicleDestinationSource>
            {
                VehicleSrc("ashford", "Ashford", 1, 0, true, true),
                VehicleSrc("redmesa", "Red Mesa", 2, 2, false, true),
                VehicleSrc("millport", "Millport", 3, 6, false, false),
                VehicleSrc("cedar_crest", "Cedar Crest", 6, 12, false, false)
            };
            List<VehicleDestinationRow> rows = VehicleFormat.BuildDestinations(srcs, tuning, 60, false);
            Check.Equal(4, rows.Count, "4 destination rows");
            Check.Equal(0, rows[0].index, "row 0 index");
            Check.Equal("ashford", rows[0].cityId, "row 0 city");
            Check.True(rows[0].here, "row 0 here");
            Check.False(rows[0].reachable, "here row not reachable");
            Check.Equal("Ashford \u00B7 here", rows[0].title, "here title");
            Check.Equal("Already here.", rows[0].state, "here state");
            Check.Equal(0, rows[0].driveTicks, "here drive ticks 0");
            Check.Equal(0, rows[0].fuelCost, "here fuel cost 0");

            VehicleDestinationRow red = rows[1];
            Check.Equal(1, red.driveTicks, "Red Mesa travelTicks 2 -> 1 drive tick (/2)");
            Check.Equal(1, red.driveHours, "Red Mesa 1 h");
            Check.Equal(5, red.fuelCost, "Red Mesa 1 tick x 5 fuel");
            Check.Equal("Red Mesa \u00B7 1 h \u00B7 5 fuel", red.title, "Red Mesa title");
            Check.True(red.reachable, "Red Mesa reachable (unlocked, fuel 60 >= 5)");
            Check.Equal("", red.state, "reachable state empty");
            Check.False(red.locked, "Red Mesa not locked");
            Check.Equal("Drive to Red Mesa \u2014 1 h, 5 fuel", VehicleFormat.DetailLine(red), "reachable detail line");
            Check.True(VehicleFormat.CanDrive(red), "CanDrive reachable");

            VehicleDestinationRow mill = rows[2];
            Check.Equal(3, mill.driveTicks, "Millport travelTicks 6 -> 3 drive ticks");
            Check.Equal(3, mill.driveHours, "Millport 3 h");
            Check.Equal(15, mill.fuelCost, "Millport 3 x 5 = 15 fuel");
            Check.Equal("Millport \u00B7 3 h \u00B7 15 fuel", mill.title, "Millport title");
            Check.True(mill.locked, "Millport locked");
            Check.False(mill.reachable, "locked row not reachable");
            Check.Equal("Locked \u2014 unlocks at level 3", mill.state, "locked state copy");
            Check.Equal("Locked \u2014 unlocks at level 3", VehicleFormat.DetailLine(mill), "locked detail = refusal");
            Check.False(VehicleFormat.CanDrive(mill), "CanDrive locked false");

            VehicleDestinationRow cedar = rows[3];
            Check.Equal(6, cedar.driveTicks, "Cedar Crest travelTicks 12 -> 6 ticks");
            Check.Equal(6, cedar.driveHours, "Cedar Crest 6 h");
            Check.Equal(30, cedar.fuelCost, "Cedar Crest 6 x 5 = 30 fuel");
            Check.Equal("Locked \u2014 unlocks at level 6", cedar.state, "locked level 6");

            // default selection: first reachable (Red Mesa index 1)
            Check.Equal(1, VehicleFormat.DefaultSelection(rows), "default selection = first reachable");

            // no fuel for Red Mesa: out-of-fuel state wins for unlocked rows; default falls back to first non-here
            List<VehicleDestinationRow> low = VehicleFormat.BuildDestinations(srcs, tuning, 4, false);
            Check.Equal("Out of fuel \u2014 the tank is dry.", low[1].state, "fuel 4 < 5 -> out of fuel");
            Check.False(low[1].reachable, "out-of-fuel row not reachable");
            Check.Equal("Out of fuel \u2014 the tank is dry.", VehicleFormat.DetailLine(low[1]), "out-of-fuel detail");
            Check.Equal(1, VehicleFormat.DefaultSelection(low), "no reachable -> first non-here (Red Mesa)");
            // exactly enough fuel is reachable (fuel == cost)
            List<VehicleDestinationRow> exact = VehicleFormat.BuildDestinations(srcs, tuning, 5, false);
            Check.True(exact[1].reachable, "fuel 5 == cost 5 -> reachable");

            // jail: every non-here row refused with the jail line (even unlocked / locked)
            List<VehicleDestinationRow> jailed = VehicleFormat.BuildDestinations(srcs, tuning, 60, true);
            Check.Equal("Already here.", jailed[0].state, "jailed: here row still Already here.");
            Check.Equal("You're in jail \u2014 travel is off.", jailed[1].state, "jailed: unlocked row jail line");
            Check.Equal("You're in jail \u2014 travel is off.", jailed[2].state, "jailed: locked row jail line (Core checks jail first)");
            Check.False(jailed[1].reachable, "jailed row not reachable");
            Check.Equal(1, VehicleFormat.DefaultSelection(jailed), "jailed: default = first non-here");
            Check.Equal("You're in jail \u2014 travel is off.", VehicleFormat.DetailLine(jailed[1]), "jailed detail");

            // all unlocked + enough fuel: first reachable is Red Mesa; selection wrap helpers
            List<VehicleDestinationRow> allOpen = VehicleFormat.BuildDestinations(
                new List<VehicleDestinationSource> { srcs[0], srcs[1], VehicleSrc("millport", "Millport", 3, 6, false, true) }, tuning, 60, false);
            Check.True(allOpen[2].reachable, "millport reachable when unlocked");
            Check.Equal(1, VehicleFormat.DefaultSelection(allOpen), "first reachable is index 1");
            Check.Equal(2, VehicleFormat.WrapSelection(1, 4, 1), "wrap +1");
            Check.Equal(0, VehicleFormat.WrapSelection(3, 4, 1), "wrap 3 +1 -> 0");
            Check.Equal(3, VehicleFormat.WrapSelection(0, 4, -1), "wrap 0 -1 -> 3");
            Check.Equal(-1, VehicleFormat.WrapSelection(0, 0, 1), "wrap with 0 rows -> -1");
            Check.Equal(-1, VehicleFormat.DefaultSelection(null), "DefaultSelection null -> -1");
            Check.Equal(-1, VehicleFormat.DefaultSelection(new List<VehicleDestinationRow>()), "DefaultSelection empty -> -1");

            // null-safe
            Check.Equal(0, VehicleFormat.BuildDestinations(null, tuning, 60, false).Count, "null sources -> 0 rows");
            Check.Equal(0, VehicleFormat.BuildDestinations(new List<VehicleDestinationSource> { null, VehicleSrc("", "", 1, 0, false, true) }, tuning, 60, false).Count, "null/empty entries skipped");
            Check.Equal("", VehicleFormat.DetailLine(null), "DetailLine null -> empty");
            // zero tuning falls back safely (divisor 1, 1 tick, 0 fuel per tick)
            Check.Equal(2, VehicleFormat.DriveTicks(2, 0), "divisor 0 -> 1 (2 ticks)");
            Check.Equal(1, VehicleFormat.DriveTicks(0, 2), "travel 0 -> 1 tick");
            Check.Equal(1, VehicleFormat.DriveTicks(1, 2), "1/2 -> min 1");
            Check.Equal(0, VehicleFormat.FuelForDrive(0, 5), "0 ticks -> 0 fuel");
            Check.Equal(0, VehicleFormat.FuelForDrive(3, 0), "0 per tick -> 0 fuel");
            Check.Equal(2, VehicleFormat.DriveHours(6, 3), "6 ticks @ 3/h -> 2 h");
            Check.Equal(3, VehicleFormat.DriveHours(7, 3), "7 ticks @ 3/h -> ceil 3 h");
            Check.Equal(0, VehicleFormat.DriveHours(0, 1), "0 ticks -> 0 h");
            Check.Equal(2, VehicleFormat.DriveHours(2, 0), "ticksPerHour 0 -> 1 tick per hour (2 ticks = 2 h)");
        }

        // ------------------------------------------------------------------ 3. Parity with Core math

        private static void VehicleFormat_Math_Parity_With_Core_VehicleRules()
        {
            BalanceConfig cfg = NewConfig();
            int[] travels = { 0, 1, 2, 3, 5, 6, 7, 12, 25 };
            for (int i = 0; i < travels.Length; i++)
            {
                int t = travels[i];
                int div = cfg.vehicleDriveTickDivisor;
                Check.Equal(VehicleRules.DriveTicks(t, cfg), VehicleFormat.DriveTicks(t, div), "DriveTicks parity travel=" + t);
                int ticks = VehicleRules.DriveTicks(t, cfg);
                Check.Equal(VehicleRules.FuelForDrive(ticks, cfg), VehicleFormat.FuelForDrive(ticks, cfg.vehicleFuelPerDriveTick), "FuelForDrive parity ticks=" + ticks);
            }
            int[] units = { 0, 1, 10, 25, 35, 40, 50, 75, 100 };
            for (int i = 0; i < units.Length; i++)
            {
                Check.Equal(VehicleRules.RefuelCost(units[i], cfg), VehicleFormat.RefuelCost(units[i], cfg.vehicleRefuelUnits, cfg.vehicleRefuelCost), "RefuelCost parity units=" + units[i]);
            }
            BalanceConfig custom = NewConfig();
            custom.vehicleDriveTickDivisor = 3;
            custom.vehicleFuelPerDriveTick = 7;
            custom.vehicleRefuelUnits = 25;
            custom.vehicleRefuelCost = 30;
            Check.Equal(VehicleRules.DriveTicks(8, custom), VehicleFormat.DriveTicks(8, 3), "custom divisor parity");
            Check.Equal(VehicleRules.FuelForDrive(2, custom), VehicleFormat.FuelForDrive(2, 7), "custom fuel parity");
            Check.Equal(VehicleRules.RefuelCost(25, custom), VehicleFormat.RefuelCost(25, 25, 30), "custom refuel cost parity");
            Check.Equal(25, VehicleRules.RefuelFillAmount(custom), "fill amount from config");
            Check.Equal(VehicleRules.TankCapacity(cfg), VehicleFormat.TankCapacity(VehicleTuningOf(cfg)), "tank capacity parity (default 100)");
            Check.Equal(VehicleRules.TankCapacity(custom), VehicleFormat.TankCapacity(VehicleTuningOf(custom)), "tank capacity parity (custom)");
            Check.Equal(100, VehicleFormat.TankCapacity(new VehicleTuning { tankCapacity = 0 }), "zero tuning capacity falls back to 100");
            Check.Equal(75, VehicleFormat.TankCapacity(new VehicleTuning { tankCapacity = 75 }), "custom tuning capacity 75");
        }

        // ------------------------------------------------------------------ 4. refuel labels, feedback, Core error mapping

        private static void VehicleFormat_Refuel_Labels_Feedback_ErrorMapping()
        {
            // refuel labels from computed add/cost
            Check.Equal("Refuel 50 \u2014 $40", VehicleFormat.RefuelLabelFrom(50, 100, 50, 40, 200), "refuel full fill label");
            Check.Equal("Refuel 40 \u2014 $32", VehicleFormat.RefuelLabelFrom(60, 100, 40, 32, 200), "refuel partial fill (room 40) label");
            Check.Equal("Tank is full.", VehicleFormat.RefuelLabelFrom(100, 100, 0, 0, 200), "refuel full tank copy");
            Check.Equal("Tank is full.", VehicleFormat.RefuelLabelFrom(100, 100, 50, 40, 200), "refuel full tank ignores add");
            Check.Equal("Not enough clean cash.", VehicleFormat.RefuelLabelFrom(20, 100, 50, 40, 10), "refuel no cash copy");
            Check.Equal("Refuel 50 \u2014 $40", VehicleFormat.RefuelLabelFrom(20, 100, 50, 40, 40), "exact clean cash can afford (>= cost)");
            Check.Equal("Refuel 10 \u2014 $8", VehicleFormat.RefuelLabelFrom(40, 50, 10, 8, 8), "partial room 10 cost 8 -> afford exact");
            Check.Equal(40, VehicleFormat.RefuelRoom(60, 100), "room 60/100");
            Check.Equal(0, VehicleFormat.RefuelRoom(120, 100), "room clamps to 0");
            Check.Equal(50, VehicleFormat.RefuelAdd(20, 100, 50), "add fill 50 when room 80");
            Check.Equal(40, VehicleFormat.RefuelAdd(60, 100, 50), "add room 40 when room < fill");
            Check.Equal(0, VehicleFormat.RefuelAdd(100, 100, 50), "add 0 when full");

            // feedback copy
            Check.Equal("Drove to Millport \u2014 3 h, fuel 60 \u2192 45.", VehicleFormat.DriveSuccessLine("Millport", 3, 60, 45), "drive success line");
            Check.Equal("Drove to Cedar Crest \u2014 6 h, fuel 60 \u2192 30.", VehicleFormat.DriveSuccessLine("Cedar Crest", 6, 60, 30), "drive line long city");
            Check.Equal("Drove to Ashford \u2014 1 h, fuel 45 \u2192 40.", VehicleFormat.DriveSuccessLine("Ashford", 1, 45, 40), "drive line short");
            Check.True(VehicleFormat.DriveSuccessLine("A Very Long Destination Name Indeed", 6, 100, 0).Length <= 48, "drive line clipped 48");
            Check.Equal("Refuelled 50 \u2014 $40.", VehicleFormat.Refuelled(50, 40), "refuelled line");
            Check.Equal("Refuelled 40 \u2014 $32.", VehicleFormat.Refuelled(40, 32), "refuelled partial room line");
            Check.Equal("Refuelled 0 \u2014 $0.", VehicleFormat.Refuelled(-2, -5), "refuelled negatives clamp");

            // error mapping: pure strings + real Core error strings from TryDrive / TryFillUp
            Check.Equal("Out of fuel \u2014 the tank is dry.", VehicleFormat.DriveErrorLine("Out of fuel \u2014 the tank is dry."), "map out of fuel");
            Check.Equal("You're in jail \u2014 travel is off.", VehicleFormat.DriveErrorLine("jailed until tick 150"), "map jailed");
            Check.Equal("Locked \u2014 unlocks at level 2", VehicleFormat.DriveErrorLine("city 'city_b' is locked until level 2"), "map locked");
            Check.Equal("Already here.", VehicleFormat.DriveErrorLine("already in 'ashford'"), "map already here");
            Check.Equal("No vehicle.", VehicleFormat.DriveErrorLine("no vehicle"), "map no vehicle");
            Check.Equal("Your vehicle is not in this city.", VehicleFormat.DriveErrorLine("your vehicle is not in this city"), "map car elsewhere");
            Check.Equal("Could not drive.", VehicleFormat.DriveErrorLine(""), "map empty -> DriveFailed");
            Check.Equal("unknown city: 'nowhere'", VehicleFormat.DriveErrorLine("unknown city: 'nowhere'"), "map unknown city passthrough");
            Check.Equal("Tank is full.", VehicleFormat.RefuelErrorLine("tank is already full"), "map tank full");
            Check.Equal("Not enough clean cash.", VehicleFormat.RefuelErrorLine("insufficient clean cash: need $40, have $10"), "map no cash");
            Check.Equal("No vehicle.", VehicleFormat.RefuelErrorLine("no vehicle"), "map refuel no vehicle");
            Check.Equal("No vehicle.", VehicleFormat.RefuelErrorLine("unknown vehicle: 'nope'"), "map refuel unknown vehicle");
            Check.Equal("Could not refuel.", VehicleFormat.RefuelErrorLine(null), "map refuel null -> RefuelFailed");

            // real Core error strings map to the same copy
            WorldCatalog catalog;
            GameManager gm = VehicleNewGame(out catalog);
            DriveResult locked = gm.TryDrive("redmesa"); // level 1: Red Mesa unlock 2
            Check.False(locked.success, "fixture: redmesa locked at level 1");
            Check.Equal("Locked \u2014 unlocks at level 2", VehicleFormat.DriveErrorLine(locked.error), "real locked error maps");
            DriveResult here = gm.TryDrive("ashford");
            Check.Equal("Already here.", VehicleFormat.DriveErrorLine(here.error), "real already-here error maps");
            DriveResult unknown = gm.TryDrive("nowhere");
            Check.Equal("unknown city: 'nowhere'", VehicleFormat.DriveErrorLine(unknown.error), "real unknown city error maps");
            gm.State.player.unlockedCityIds.Add("redmesa");
            gm.CurrentVehicle.fuel = 0;
            DriveResult dry = gm.TryDrive("redmesa");
            Check.Equal("Out of fuel \u2014 the tank is dry.", VehicleFormat.DriveErrorLine(dry.error), "real out-of-fuel error maps");
            gm.CurrentVehicle.fuel = 100;
            CoreResult full = gm.TryFillUp();
            Check.Equal("Tank is full.", VehicleFormat.RefuelErrorLine(full.error), "real tank-full error maps");
            gm.CurrentVehicle.fuel = 20;
            gm.State.player.cleanCash = 5;
            CoreResult poor = gm.TryFillUp();
            Check.Equal("Not enough clean cash.", VehicleFormat.RefuelErrorLine(poor.error), "real no-cash error maps");
            CoreResult noCar = gm.TryFillUp("nope");
            Check.Equal("No vehicle.", VehicleFormat.RefuelErrorLine(noCar.error), "real unknown-vehicle error maps");
        }

        // ------------------------------------------------------------------ 5. real Core drive flow

        private static void VehicleActions_RealCore_Destinations_Drive_Locked_Millport_OutOfFuel()
        {
            WorldCatalog catalog;
            GameManager gm = VehicleNewGame(out catalog);
            Check.True(gm.CurrentVehicle != null, "fixture: starting car exists");
            Check.Equal("sedan", gm.CurrentVehicle.id, "starting car id sedan");
            Check.Equal("The Sedan", gm.CurrentVehicle.displayName, "car display name");
            Check.Equal("HRL-0413", gm.CurrentVehicle.plate, "plate");
            Check.Equal(60, gm.CurrentVehicle.fuel, "starting fuel 60");
            Check.Equal("ashford", gm.CurrentVehicle.cityId, "car parked in ashford");
            Check.Equal("ashford", gm.State.player.currentCityId, "player in ashford");

            VehicleTuning tuning;
            List<VehicleDestinationRow> rows = VehicleActions.Destinations(gm, "", out tuning);
            Check.Equal(4, rows.Count, "4 catalog cities");
            Check.Equal("Ashford", rows[0].displayName, "row 0 Ashford");
            Check.True(rows[0].here, "row 0 here");
            Check.Equal("Red Mesa", rows[1].displayName, "row 1 Red Mesa");
            Check.True(rows[1].locked, "Red Mesa locked at level 1");
            Check.Equal("Locked \u2014 unlocks at level 2", rows[1].state, "Red Mesa locked level 2");
            Check.Equal(1, rows[1].driveTicks, "Red Mesa travelTicks 2 (cfg) -> 1 drive tick");
            Check.Equal(5, rows[1].fuelCost, "Red Mesa 5 fuel");
            Check.Equal("Millport", rows[2].displayName, "row 2 Millport");
            Check.Equal(3, rows[2].driveTicks, "Millport route travelTicks 6 -> 3 ticks");
            Check.Equal(3, rows[2].driveHours, "Millport 3 h");
            Check.Equal(15, rows[2].fuelCost, "Millport 15 fuel");
            Check.Equal("Millport \u00B7 3 h \u00B7 15 fuel", rows[2].title, "Millport row title");
            Check.Equal("Locked \u2014 unlocks at level 3", rows[2].state, "Millport locked at level 1");
            Check.Equal("Cedar Crest", rows[3].displayName, "row 3 Cedar Crest");
            Check.Equal("Locked \u2014 unlocks at level 6", rows[3].state, "Cedar Crest locked level 6");
            Check.Equal(1, VehicleFormat.DefaultSelection(rows), "default selection = first non-here (Red Mesa)");

            // session drive on the locked destination -> red refusal, nothing changes
            VehiclePanelSession s = new VehiclePanelSession();
            s.Open("");
            s.Select(1, rows.Count);
            VehicleDriveOutcome refused = VehicleActions.Drive(gm, "", s.SelectedIndex, s);
            Check.False(refused.success, "locked drive refused");
            Check.Equal("Locked \u2014 unlocks at level 2", refused.feedback, "locked drive feedback");
            Check.Equal("Locked \u2014 unlocks at level 2", s.Feedback, "session feedback set");
            Check.True(s.FeedbackIsError, "locked drive feedback is error");
            Check.Equal("ashford", gm.State.player.currentCityId, "city unchanged after refusal");
            Check.Equal(60, gm.CurrentVehicle.fuel, "fuel unchanged after refusal");
            Check.Equal(0, gm.CurrentVehicle.trips, "trips unchanged");

            // level 3 unlocks Red Mesa + Millport
            gm.State.player.level = 3;
            rows = VehicleActions.Destinations(gm, "", out tuning);
            Check.True(rows[1].reachable, "Red Mesa reachable at level 3");
            Check.Equal("", rows[1].state, "Red Mesa state empty");
            Check.True(rows[2].reachable, "Millport reachable at level 3");
            Check.False(rows[3].reachable, "Cedar Crest still locked at level 6");
            Check.Equal(1, VehicleFormat.DefaultSelection(rows), "default selection Red Mesa at level 3");

            // drive to Millport: 3 ticks, 15 fuel, ticks advanced, city moved, event logged
            long tickBefore = gm.State.tickIndex;
            s.Select(2, rows.Count);
            int logBefore = gm.State.log.Count;
            VehicleDriveOutcome outMill = VehicleActions.Drive(gm, "", s.SelectedIndex, s);
            Check.True(outMill.success, "drive to Millport succeeded: " + outMill.feedback);
            Check.Equal("Drove to Millport \u2014 3 h, fuel 60 \u2192 45.", outMill.feedback, "Millport drive feedback");
            Check.False(outMill.feedbackIsError, "success feedback not error");
            Check.Equal("Drove to Millport \u2014 3 h, fuel 60 \u2192 45.", s.Feedback, "session success feedback");
            Check.Equal("millport", outMill.cityId, "outcome city id");
            Check.Equal("millport", gm.State.player.currentCityId, "player city moved to millport");
            Check.Equal("millport", gm.CurrentVehicle.cityId, "car moved to millport");
            Check.Equal(45, gm.CurrentVehicle.fuel, "fuel 60 - 15 = 45");
            Check.Equal(15, outMill.fuelUsed, "fuel used 15");
            Check.Equal(60, outMill.fuelBefore, "fuel before 60");
            Check.Equal(45, outMill.fuelAfter, "fuel after 45");
            Check.Equal(6, outMill.travelTicks, "travel ticks 6");
            Check.Equal(3, outMill.driveTicks, "drive ticks 3");
            Check.Equal(3, outMill.driveHours, "drive hours 3");
            Check.Equal(1, gm.CurrentVehicle.trips, "trips 1");
            Check.Equal(tickBefore + 3, gm.State.tickIndex, "3 ticks advanced");
            Check.Equal(WorldEventTypes.VehicleDriven, gm.State.log[gm.State.log.Count - 1].type, "vehicle_driven logged");
            Check.True(gm.State.log[gm.State.log.Count - 1].summary.StartsWith("Drove The Sedan to Millport in 3 ticks"), "real summary: " + gm.State.log[gm.State.log.Count - 1].summary);
            Check.Equal(1, VehicleActions_CountEvents(gm, WorldEventTypes.VehicleDriven), "vehicle_driven logged once");

            // selection reset for the new city: Millport is now 'here'; default = first reachable non-here (Ashford index 0)
            rows = VehicleActions.Destinations(gm, "", out tuning);
            Check.True(rows[2].here, "Millport row now here");
            Check.Equal("Millport \u00B7 here", rows[2].title, "here title after drive");
            Check.Equal("Already here.", rows[2].state, "here state after drive");
            Check.True(rows[0].reachable, "Ashford reachable from Millport");
            Check.Equal(1, rows[0].driveTicks, "Ashford travelTicks 2 (cfg, no reverse route) -> 1 tick");
            Check.Equal(0, s.SelectedIndex, "selection reset to default (Ashford index 0)");

            // drive back to Ashford: 1 tick, 5 fuel
            VehicleDriveOutcome outAsh = VehicleActions.Drive(gm, "", s.SelectedIndex, s);
            Check.True(outAsh.success, "drive back to Ashford succeeded: " + outAsh.feedback);
            Check.Equal("Drove to Ashford \u2014 1 h, fuel 45 \u2192 40.", outAsh.feedback, "Ashford drive feedback");
            Check.Equal("ashford", gm.State.player.currentCityId, "back in ashford");
            Check.Equal(40, gm.CurrentVehicle.fuel, "fuel 45 - 5 = 40");
            Check.Equal(2, gm.CurrentVehicle.trips, "trips 2");

            // out of fuel: Red Mesa costs 5, tank 3 -> row refused, drive refused with Core copy + event
            gm.CurrentVehicle.fuel = 3;
            rows = VehicleActions.Destinations(gm, "", out tuning);
            Check.Equal("Out of fuel \u2014 the tank is dry.", rows[1].state, "Red Mesa out-of-fuel row state");
            Check.False(rows[1].reachable, "out-of-fuel row not reachable");
            Check.Equal(0, VehicleActions_CountEvents(gm, WorldEventTypes.VehicleOutOfFuel), "no vehicle_out_of_fuel event before");
            s.Select(1, rows.Count);
            VehicleDriveOutcome dry = VehicleActions.Drive(gm, "", s.SelectedIndex, s);
            Check.False(dry.success, "dry tank drive refused");
            Check.Equal("Out of fuel \u2014 the tank is dry.", dry.feedback, "dry tank feedback = Core copy");
            Check.True(s.FeedbackIsError, "dry tank feedback is error");
            Check.Equal("ashford", gm.State.player.currentCityId, "city unchanged when dry");
            Check.Equal(3, gm.CurrentVehicle.fuel, "fuel unchanged when dry");
            Check.Equal(1, VehicleActions_CountEvents(gm, WorldEventTypes.VehicleOutOfFuel), "vehicle_out_of_fuel event logged by Core");

            // jail: all non-here rows show the jail line and driving is refused
            gm.CurrentVehicle.fuel = 60;
            gm.State.player.jailUntilTick = gm.State.tickIndex + 10;
            rows = VehicleActions.Destinations(gm, "", out tuning);
            Check.Equal("You're in jail \u2014 travel is off.", rows[1].state, "jailed row state");
            s.Select(1, rows.Count);
            VehicleDriveOutcome jailed = VehicleActions.Drive(gm, "", s.SelectedIndex, s);
            Check.False(jailed.success, "jailed drive refused");
            Check.Equal("You're in jail \u2014 travel is off.", jailed.feedback, "jailed feedback");
            Check.Equal("ashford", gm.State.player.currentCityId, "city unchanged jailed");

            // no vehicle at all: drive refused with No vehicle, rows still list cities as just here / locked etc.
            gm.State.player.jailUntilTick = 0;
            gm.State.vehicles.Clear();
            rows = VehicleActions.Destinations(gm, "", out tuning);
            Check.Equal(4, rows.Count, "rows built without a vehicle (fuel 0)");
            VehicleDriveOutcome noCar = VehicleActions.Drive(gm, "", 1, s);
            Check.False(noCar.success, "no vehicle drive refused");
            Check.Equal("No vehicle.", noCar.feedback, "no vehicle feedback");
        }

        private static int VehicleActions_CountEvents(GameManager gm, string type)
        {
            int n = 0;
            for (int i = 0; i < gm.State.log.Count; i++)
            {
                if (gm.State.log[i] != null && gm.State.log[i].type == type) n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ 6. real Core refuel flow

        private static void VehicleActions_RealCore_Refuel_FillUp_Full_NoCash_Events()
        {
            WorldCatalog catalog;
            GameManager gm = VehicleNewGame(out catalog);
            Check.Equal(200, gm.State.player.cleanCash, "fixture clean cash 200");

            // fuel 60 / cap 100, fill 50 -> room 40 -> add 40, cost ceil(40*40/50) = 32
            Check.Equal("Refuel 40 \u2014 $32", VehicleActions.RefuelLabel(gm, gm.CurrentVehicle), "refuel label partial room");
            VehiclePanelSession s = new VehiclePanelSession();
            s.Open("");
            bool ok = VehicleActions.Refuel(gm, "", s);
            Check.True(ok, "refuel succeeded: " + s.Feedback);
            Check.Equal("Refuelled 40 \u2014 $32.", s.Feedback, "refuel feedback");
            Check.False(s.FeedbackIsError, "refuel feedback success");
            Check.Equal(100, gm.CurrentVehicle.fuel, "fuel 60 + 40 = 100");
            Check.Equal(168, gm.State.player.cleanCash, "clean cash 200 - 32 = 168");
            Check.Equal(WorldEventTypes.VehicleRefueled, gm.State.log[gm.State.log.Count - 1].type, "vehicle_refueled logged");
            Check.True(gm.State.log[gm.State.log.Count - 1].summary.StartsWith("Refuelled The Sedan: +40 fuel ($32 clean; tank 100/100)."), "real refuel summary: " + gm.State.log[gm.State.log.Count - 1].summary);

            // tank full: label + refusal, nothing charged
            Check.Equal("Tank is full.", VehicleActions.RefuelLabel(gm, gm.CurrentVehicle), "refuel label full");
            s.ClearFeedback();
            bool full = VehicleActions.Refuel(gm, "", s);
            Check.False(full, "refuel refused when full");
            Check.Equal("Tank is full.", s.Feedback, "full feedback");
            Check.True(s.FeedbackIsError, "full feedback error");
            Check.Equal(168, gm.State.player.cleanCash, "clean cash unchanged when full");
            Check.Equal(100, gm.CurrentVehicle.fuel, "fuel unchanged when full");

            // fuel 20 / room 80 -> add 50, cost 40; clean cash 10 -> label + refusal "Not enough clean cash."
            gm.CurrentVehicle.fuel = 20;
            gm.State.player.cleanCash = 10;
            Check.Equal("Not enough clean cash.", VehicleActions.RefuelLabel(gm, gm.CurrentVehicle), "refuel label no cash");
            s.ClearFeedback();
            bool poor = VehicleActions.Refuel(gm, "", s);
            Check.False(poor, "refuel refused with no cash");
            Check.Equal("Not enough clean cash.", s.Feedback, "no-cash feedback");
            Check.True(s.FeedbackIsError, "no-cash feedback error");
            Check.Equal(20, gm.CurrentVehicle.fuel, "fuel unchanged when poor");
            Check.Equal(10, gm.State.player.cleanCash, "clean cash unchanged when poor");

            // enough cash: full 50 fill
            gm.State.player.cleanCash = 100;
            Check.Equal("Refuel 50 \u2014 $40", VehicleActions.RefuelLabel(gm, gm.CurrentVehicle), "refuel label full fill");
            s.ClearFeedback();
            bool fullFill = VehicleActions.Refuel(gm, "", s);
            Check.True(fullFill, "full fill succeeded");
            Check.Equal("Refuelled 50 \u2014 $40.", s.Feedback, "full fill feedback");
            Check.Equal(70, gm.CurrentVehicle.fuel, "fuel 20 + 50 = 70");
            Check.Equal(60, gm.State.player.cleanCash, "clean cash 100 - 40 = 60");

            // explicit vehicle id works like the empty id; unknown id refused
            gm.State.player.cleanCash = 100;
            s.ClearFeedback();
            Check.True(VehicleActions.Refuel(gm, "sedan", s), "explicit id refuel ok");
            Check.Equal(100, gm.CurrentVehicle.fuel, "fuel 70 + 30 (room) = 100");
            Check.Equal("Refuelled 30 \u2014 $24.", s.Feedback, "explicit id refuel feedback (room 30 -> $24)");
            s.ClearFeedback();
            Check.False(VehicleActions.Refuel(gm, "nope", s), "unknown vehicle id refused");
            Check.Equal("No vehicle.", s.Feedback, "unknown vehicle feedback");
            Check.True(s.FeedbackIsError, "unknown vehicle error");

            // session restrictions: no run / no vehicle / refuel label without a run
            VehiclePanelSession closed = new VehiclePanelSession();
            Check.False(VehicleActions.Refuel(null, "", closed), "refuel without a run refused");
            Check.Equal("No run active.", closed.Feedback, "no-run feedback");
            Check.Equal("", VehicleActions.RefuelLabel(null, null), "no refuel label without a run");
        }

        // ------------------------------------------------------------------ 7. HUD + prompt reads

        private static void VehicleActions_Hud_And_Prompt_Reads_By_City()
        {
            Check.False(VehicleActions.HudVisible(null), "no gm -> HUD hidden");
            Check.Equal("", VehicleActions.HudChip(null), "no gm -> chip empty");
            Check.Equal("", VehicleActions.PromptFor(null, "", ""), "no gm -> prompt empty");

            WorldCatalog catalog;
            GameManager gm = VehicleNewGame(out catalog);
            Check.True(VehicleActions.HudVisible(gm), "HUD visible: car in current city");
            Check.Equal("SEDAN 60", VehicleActions.HudChip(gm), "HUD chip SEDAN 60");
            Check.Equal("The Sedan \u2014 60 / 100 fuel \u00B7 drive or refuel", VehicleActions.PromptFor(gm, "", ""), "prompt default");
            Check.Equal("The Sedan: 60/100", VehicleActions.PromptFor(gm, "", "{name}: {fuel}/{cap}"), "prompt template");
            Check.Equal("The Sedan \u2014 60 / 100 fuel \u00B7 drive or refuel", VehicleActions.PromptFor(gm, "sedan", null), "prompt explicit id");

            // car elsewhere: HUD hidden, chip empty, prompt empty
            gm.CurrentVehicle.cityId = "millport";
            Check.False(VehicleActions.HudVisible(gm), "HUD hidden when car is in another city");
            Check.Equal("", VehicleActions.HudChip(gm), "chip empty when car elsewhere");
            Check.Equal("", VehicleActions.PromptFor(gm, "", ""), "prompt empty when car elsewhere");
            gm.CurrentVehicle.cityId = "ashford";

            // unknown vehicle id: no chip / no prompt (ResolveVehicle null)
            Check.Equal("", VehicleActions.PromptFor(gm, "nope", ""), "prompt empty for unknown vehicle");

            // no vehicle in state: HUD hidden, prompt empty, drive refused No vehicle
            gm.State.vehicles.Clear();
            Check.False(VehicleActions.HudVisible(gm), "HUD hidden with no vehicle");
            Check.Equal("", VehicleActions.HudChip(gm), "chip empty with no vehicle");
            Check.Equal("", VehicleActions.PromptFor(gm, "", ""), "prompt empty with no vehicle");
            VehiclePanelSession s = new VehiclePanelSession();
            s.Open("");
            VehicleDriveOutcome noCar = VehicleActions.Drive(gm, "", 0, s);
            Check.Equal("No vehicle.", noCar.feedback, "drive with no vehicle feedback");

            // fresh game where the catalog has no vehicle at all: NewGame has no car
            WorldCatalog noCarCatalog;
            GameManager noCarGame = VehicleNewGame(out noCarCatalog, false, false);
            Check.True(noCarGame.CurrentVehicle == null, "fixture: catalog without vehicle -> no car");
            Check.False(VehicleActions.HudVisible(noCarGame), "HUD hidden without a catalog vehicle");
            Check.Equal("", VehicleActions.PromptFor(noCarGame, "", ""), "prompt empty without a catalog vehicle");
        }

        // ------------------------------------------------------------------ 8. VehicleInteractable

        private static void VehicleInteractable_Prompt_Hook_Legacy_NoPanel_Flag_NoCar()
        {
            // --- with a stub VehiclePanelUI in the scene: Interact opens it
            WorldCatalog catalog;
            GameManager gm = VehicleNewGame(out catalog);
            VehicleInteractable car = Attach<VehicleInteractable>("Hands_Sedan");
            Check.Equal("The Sedan \u2014 60 / 100 fuel \u00b7 drive or refuel", car.GetPromptText(), "prompt text");
            Check.Equal("sedan", car.VehicleId, "resolved vehicle id = current car");
            Check.Equal("", car.ConfiguredVehicleId, "configured id empty");
            Check.True(car.Vehicle != null && car.Vehicle.fuel == 60, "Vehicle resolved");
            Underlord.UI.VehiclePanelUI screen = Attach<Underlord.UI.VehiclePanelUI>("VehiclePanelUI");

            car.Interact();
            Check.Equal(1, screen.Opened.Count, "OpenForVehicleInteractable invoked");
            Check.True(ReferenceEquals(screen.Opened[0], car), "received the interactable");
            Check.True(car.LastResult.success, "screen open -> LastResult success");
            Check.Equal("", car.LastError, "no LastError when the panel opened");
            Check.Equal("The Sedan \u2014 60 / 100 fuel \u00b7 drive or refuel", car.LastMessage, "LastMessage = status line");
            Check.Equal("ashford", gm.State.player.currentCityId, "no state change from Interact");
            Check.Equal(60, gm.CurrentVehicle.fuel, "fuel untouched");

            // explicit vehicleId + promptOverride template
            VehicleInteractable named = Attach<VehicleInteractable>("Hands_Sedan2");
            SetField(named, "vehicleId", "sedan");
            SetField(named, "promptOverride", "{name} ({fuel}/{cap})");
            Check.Equal("sedan", named.VehicleId, "explicit vehicle id");
            Check.Equal("The Sedan (60/100)", named.GetPromptText(), "prompt template override");
            named.Interact();
            Check.Equal(2, screen.Opened.Count, "explicit-id interactable also opens the panel");

            // --- screen declines -> legacy status feedback, no state change
            screen.ReturnValue = false;
            car.Interact();
            Check.Equal(3, screen.Opened.Count, "panel tried again");
            Check.True(car.LastResult.success, "legacy status ok");
            Check.Equal("", car.LastError, "legacy status no error");
            Check.Equal("The Sedan \u2014 60 / 100 fuel \u00b7 drive or refuel", car.LastMessage, "legacy status message");
            Check.Equal(60, gm.CurrentVehicle.fuel, "legacy path does not refuel");

            // --- flag off -> legacy even with a panel present
            screen.ReturnValue = true;
            VehicleInteractable quiet = Attach<VehicleInteractable>("Hands_SedanQuiet");
            SetField(quiet, "openScreenOnInteract", false);
            quiet.Interact();
            Check.Equal(3, screen.Opened.Count, "flag off: panel not called");
            Check.True(quiet.LastResult.success, "flag off: status ok");
            Check.Equal("The Sedan \u2014 60 / 100 fuel \u00b7 drive or refuel", quiet.LastMessage, "flag off: status message");

            // --- no panel in the scene -> legacy
            SetInstance(null);
            UnityEngine.Object.SceneObjects.Clear();
            GameManager gm2 = VehicleNewGame(out catalog);
            VehicleInteractable lone = Attach<VehicleInteractable>("Hands_SedanLone");
            lone.Interact();
            Check.True(lone.LastResult.success, "no panel: legacy status ok");
            Check.Equal("The Sedan \u2014 60 / 100 fuel \u00b7 drive or refuel", lone.LastMessage, "no panel: status message");

            // --- car not in the current city -> prompt "", Interact refusal
            gm2.CurrentVehicle.cityId = "millport";
            Check.Equal("", lone.GetPromptText(), "car elsewhere -> empty prompt");
            lone.Interact();
            Check.False(lone.LastResult.success, "car elsewhere -> Interact refused");
            Check.Equal("Your vehicle is not in this city.", lone.LastError, "car elsewhere error copy");
            Check.Equal("", lone.LastMessage, "car elsewhere -> no message");
            gm2.CurrentVehicle.cityId = "ashford";

            // --- no vehicle at all -> prompt "", Interact refusal
            gm2.State.vehicles.Clear();
            Check.Equal("", lone.GetPromptText(), "no vehicle -> empty prompt");
            lone.Interact();
            Check.False(lone.LastResult.success, "no vehicle -> Interact refused");
            Check.Equal("No vehicle.", lone.LastError, "no vehicle error copy");

            // --- no game -> prompt "", Interact "no active game"
            SetInstance(null);
            Check.Equal("", lone.GetPromptText(), "no game -> empty prompt");
            lone.Interact();
            Check.False(lone.LastResult.success, "no game -> Interact refused");
            Check.Equal("no active game", lone.LastError, "no game error unchanged");

            // --- minigame active -> prompt "", Interact no-op
            GameManager gm3 = VehicleNewGame(out catalog);
            VehicleInteractable busy = Attach<VehicleInteractable>("Hands_SedanBusy");
            busy.Interact();
            string beforeMinigame = busy.LastMessage;
            Check.Equal("The Sedan \u2014 60 / 100 fuel \u00b7 drive or refuel", beforeMinigame, "fixture: status message before the minigame");
            Check.True(MinigameDirector.TryBegin("still_pressure"), "fixture: real minigame active");
            Check.Equal("", busy.GetPromptText(), "minigame active -> empty prompt");
            busy.Interact();
            Check.Equal(beforeMinigame, busy.LastMessage, "minigame active -> Interact no-op");
            Check.False(busy.LastResult.success == false, "minigame active leaves the last result untouched");
            MinigameDirector.ResetForTests();
        }

        // ------------------------------------------------------------------ 9. source guards

        private static void VehicleRuntime_Static_SourceGuards()
        {
            string formatSrc = ReadSource("Gameplay/Economy/VehicleFormat.cs");
            string actionsSrc = ReadSource("Gameplay/Economy/VehicleActions.cs");
            string panelSrc = ReadSource("UI/VehiclePanelUI.cs");
            string hudSrc = ReadSource("UI/VehicleHudUI.cs");
            string interactSrc = ReadSource("Gameplay/Interactables/Hands/VehicleInteractable.cs");
            string travelSrc = ReadSource("Gameplay/City/CityTravelService.cs");

            // formatter: pure BCL
            string[] allowedUsings = { "using System;", "using System.Collections.Generic;", "using System.Globalization;", "using System.Text;" };
            string[] fmtLines = formatSrc.Split('\n');
            for (int i = 0; i < fmtLines.Length; i++)
            {
                string line = fmtLines[i].Trim();
                if (!line.StartsWith("using ")) continue;
                Check.True(Array.IndexOf(allowedUsings, line) >= 0, "VehicleFormat only uses BCL usings: " + line);
            }
            Check.False(CodeOnly(formatSrc).Contains("UnityEngine"), "VehicleFormat has no UnityEngine");
            Check.False(CodeOnly(formatSrc).Contains("Underlord.Core"), "VehicleFormat has no Core dependency");
            Check.False(formatSrc.Contains("System.Random") || formatSrc.Contains("DateTime") || formatSrc.Contains("Guid"), "VehicleFormat has no dice/clocks");

            // actions: engine-free, Core verbs only
            Check.False(CodeOnly(actionsSrc).Contains("UnityEngine"), "VehicleActions has no UnityEngine");
            Check.True(actionsSrc.Contains("gm.TryDrive("), "actions drive through GameManager.TryDrive");
            Check.True(actionsSrc.Contains("gm.TryFillUp("), "actions refuel through GameManager.TryFillUp");
            Check.True(actionsSrc.Contains("gm.TravelTicksFor("), "destinations read GameManager.TravelTicksFor");
            Check.True(actionsSrc.Contains("gm.RefuelCostFor("), "refuel cost via GameManager.RefuelCostFor");
            Check.True(actionsSrc.Contains("CharacterSelectRules.IsCityUnlocked("), "unlock via CharacterSelectRules.IsCityUnlocked");
            Check.True(actionsSrc.Contains("VehicleRules.TankCapacity(") && actionsSrc.Contains("VehicleRules.RefuelFillAmount("), "tank/fill tunables via Core VehicleRules");
            string actionsCode = CodeOnly(actionsSrc);
            Check.False(actionsCode.Contains("player.currentCityId =") || actionsCode.Contains(".fuel =") || actionsCode.Contains("/vehicle.fuel ="), "VehicleActions never writes Core state directly");
            Check.False(actionsSrc.Contains("System.Random") || actionsSrc.Contains("DateTime") || actionsSrc.Contains("Guid"), "actions have no dice/clocks");

            // panel UI
            Check.True(panelSrc.Contains("public sealed class VehiclePanelUI : MonoBehaviour, IScreen"), "VehiclePanelUI implements IScreen");
            Check.True(panelSrc.Contains("RuntimeScreenId = \"vehicle\""), "runtime screen id constant vehicle");
            Check.True(panelSrc.Contains("public string ScreenId"), "IScreen.ScreenId implemented");
            Check.True(panelSrc.Contains("UILayer.LiveOverlay"), "Layer LiveOverlay");
            Check.True(panelSrc.Contains("public bool PausesTime { get { return false; } }"), "PausesTime false (timeScale stays 1.0)");
            Check.True(panelSrc.Contains("public bool IsVisible { get { return IsOpen; } }"), "IsVisible mirrors IsOpen");
            Check.True(panelSrc.Contains("public static VehiclePanelUI Instance"), "static Instance");
            Check.True(panelSrc.Contains("public static Action OnClosed"), "static OnClosed");
            Check.True(panelSrc.Contains("public static VehiclePanelUI OpenForVehicle(GameManager gm, string vehicleId = null)"), "static OpenForVehicle(gm, vehicleId)");
            Check.True(panelSrc.Contains("public bool OpenForVehicleInteractable(VehicleInteractable interactable)"), "reflection hook OpenForVehicleInteractable");
            Check.True(panelSrc.Contains("public void Confirm()"), "Confirm() drive");
            Check.True(panelSrc.Contains("public void Refuel()"), "Refuel()");
            Check.True(panelSrc.Contains("VehicleActions.Drive(") && panelSrc.Contains("VehicleActions.Refuel("), "actions via VehicleActions");
            Check.True(panelSrc.Contains("CityTravelService") && panelSrc.Contains("FollowDrive("), "scene follow-up via CityTravelService.FollowDrive");
            Check.True(panelSrc.Contains("VehicleFormat.DrivingLine"), "shows the Driving… line when a scene load starts");
            Check.True(panelSrc.Contains("UIScreenStack.Register(this)") && panelSrc.Contains("UIScreenStack.Unregister(this)") && panelSrc.Contains("UIScreenStack.Sync(this)"), "UIScreenStack registration + sync");
            Check.True(panelSrc.Contains("UiKit.Round16()") && panelSrc.Contains("UiKit.Round8()") && panelSrc.Contains("UiKit.Outline16()") && panelSrc.Contains("UiKit.Pill()"), "uses the UiKit sprite kit");
            Check.True(panelSrc.Contains("IPointerClickHandler"), "row clicks via EventSystem pointer handler");
            Check.True(panelSrc.Contains("ENABLE_LEGACY_INPUT_MANAGER"), "legacy Input guarded");
            Check.True(panelSrc.Contains("VehicleFormat.KeyAction("), "keys routed through the pure KeyAction map");
            Check.True(panelSrc.Contains("GameEvents.OnStateReplaced") && panelSrc.Contains("GameEvents.OnWorldEvent") && panelSrc.Contains("GameEvents.OnCashChanged"), "subscribes to state / world / cash events");
            Check.False(CodeOnly(panelSrc).Contains("Time.timeScale"), "panel never touches Time.timeScale");
            Check.False(CodeOnly(panelSrc).Contains(".fuel =") || CodeOnly(panelSrc).Contains("currentCityId ="), "panel never writes Core state directly");

            // HUD chip
            Check.False(hudSrc.Contains("[SerializeField]"), "VehicleHudUI has zero serialized fields");
            Check.True(hudSrc.Contains("HUD_VehicleChip"), "HUD_VehicleChip node");
            Check.True(hudSrc.Contains("VehicleActions.HudVisible(") && hudSrc.Contains("VehicleActions.HudChip("), "HUD reads VehicleActions");
            Check.True(hudSrc.Contains("RefreshInterval = 0.25f"), "0.25 s throttle");
            Check.True(hudSrc.Contains("GameEvents.OnStateReplaced") && hudSrc.Contains("GameEvents.OnWorldEvent"), "HUD subscribes to state / world events");
            Check.True(hudSrc.Contains("public void RefreshNow()"), "RefreshNow()");
            Check.True(hudSrc.Contains("public bool IsVisible"), "IsVisible");
            Check.False(CodeOnly(hudSrc).Contains("Time.timeScale"), "HUD never touches Time.timeScale");
            Check.False(CodeOnly(hudSrc).Contains(".fuel =") || CodeOnly(hudSrc).Contains("TryDrive("), "HUD never writes state or drives");

            // interactable
            Check.True(interactSrc.Contains("public sealed class VehicleInteractable : MonoBehaviour, IInteractable"), "VehicleInteractable implements IInteractable");
            Check.True(interactSrc.Contains("RequireComponent(typeof(BoxCollider))"), "requires a BoxCollider");
            Check.True(interactSrc.Contains("openScreenOnInteract"), "openScreenOnInteract flag");
            Check.True(interactSrc.Contains("Underlord.UI.VehiclePanelUI"), "panel resolved by full type name");
            Check.True(interactSrc.Contains("OpenForVehicleInteractable"), "invokes OpenForVehicleInteractable by reflection");
            Check.True(interactSrc.Contains("TryOpenVehiclePanel()"), "Interact calls TryOpenVehiclePanel");
            Check.False(CodeOnly(interactSrc).Contains("VehiclePanelUI panel"), "no compile-time VehiclePanelUI field");
            Check.False(CodeOnly(interactSrc).Contains(".fuel =") || CodeOnly(interactSrc).Contains("TryDrive(") || CodeOnly(interactSrc).Contains("TryFillUp("), "interactable never mutates state");

            // travel service follow-up
            Check.True(travelSrc.Contains("public bool FollowDrive(string cityId, out string error)"), "CityTravelService.FollowDrive exists");
            Check.True(travelSrc.Contains("private bool BeginSceneLoad("), "scene-load logic shared with TryTravel");
            int follow = travelSrc.IndexOf("public bool FollowDrive(", StringComparison.Ordinal);
            int followEnd = travelSrc.IndexOf("private bool BeginSceneLoad(", StringComparison.Ordinal);
            string followBody = follow >= 0 && followEnd > follow ? travelSrc.Substring(follow, followEnd - follow) : "";
            Check.False(followBody.Contains("gm.Travel("), "FollowDrive does not call GameManager.Travel again");
            Check.True(travelSrc.Contains("CoreResult travel = gm.Travel(cityId);"), "TryTravel still calls GameManager.Travel");
        }
    }

}
