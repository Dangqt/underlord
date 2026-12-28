using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Underlord.UI
{
    /// <summary>Fuel gauge colour band of a vehicle (UI maps Normal -> green/cream, Low -> amber, Critical -> red).</summary>
    public enum VehicleFuelTone
    {
        Normal = 0,
        Low = 1,
        Critical = 2
    }

    /// <summary>Logical actions of the vehicle panel (VehicleFormat.KeyAction maps key names to these).</summary>
    public enum VehiclePanelKey
    {
        None = 0,
        Up = 1,
        Down = 2,
        Drive = 3,
        Refuel = 4,
        Close = 5
    }

    /// <summary>
    /// The vehicle tunables the formatter needs, copied 1:1 from BalanceConfig by VehicleActions
    /// (no tunable is hardcoded here: the UI reads them from the run's config every refresh).
    /// </summary>
    public struct VehicleTuning
    {
        /// <summary>BalanceConfig.vehicleTankCapacity (fuel scale 0..cap, default 100).</summary>
        public int tankCapacity;
        /// <summary>BalanceConfig.vehicleDriveTickDivisor (drive ticks = max(1, travelTicks / divisor)).</summary>
        public int driveTickDivisor;
        /// <summary>BalanceConfig.vehicleFuelPerDriveTick (fuel burned per drive tick).</summary>
        public int fuelPerDriveTick;
        /// <summary>BalanceConfig.ticksPerHour (drive ticks -> hours label).</summary>
        public int ticksPerHour;
        /// <summary>BalanceConfig.vehicleRefuelUnits (one fill-up, default 50).</summary>
        public int refuelUnits;
        /// <summary>BalanceConfig.vehicleRefuelCost (clean dollars per fill-up of refuelUnits, default 40).</summary>
        public int refuelCost;
    }

    /// <summary>Plain input for one destination row (built from WorldCatalog.cities + Core reads by VehicleActions).</summary>
    public sealed class VehicleDestinationSource
    {
        public string cityId = "";
        public string displayName = "";
        public int unlockLevel = 1;
        /// <summary>Core GameManager.TravelTicksFor(current, city) (route travel ticks, before the auto-drive divisor).</summary>
        public int travelTicks;
        /// <summary>True for the player's current city.</summary>
        public bool here;
        /// <summary>Core CharacterSelectRules.IsCityUnlocked(player, city) — level OR unlockedCityIds.</summary>
        public bool unlocked = true;
    }

    /// <summary>One destination row of the vehicle panel (a city the car could be driven to).</summary>
    public sealed class VehicleDestinationRow
    {
        public int index;
        public string cityId = "";
        public string displayName = "";
        public int travelTicks;
        /// <summary>Auto-drive ticks = VehicleRules.DriveTicks(travelTicks) (0 for the current city row).</summary>
        public int driveTicks;
        /// <summary>Drive ticks converted to whole hours (ticksPerHour, rounded up; 0 for the current city row).</summary>
        public int driveHours;
        /// <summary>Fuel the drive burns = VehicleRules.FuelForDrive(driveTicks) (0 for the current city row).</summary>
        public int fuelCost;
        public int unlockLevel = 1;
        public bool here;
        public bool locked;
        /// <summary>True when Core's TryDrive checks would accept this destination right now.</summary>
        public bool reachable;
        /// <summary>List line: "Millport · 3 h · 15 fuel" (or "Red Mesa · here" for the current city).</summary>
        public string title = "";
        /// <summary>Refusal copy when not reachable ("Out of fuel — the tank is dry.", "You're in jail — travel is off.", "Already here.", "Locked — unlocks at level N"); "" when reachable.</summary>
        public string state = "";
    }

    /// <summary>
    /// Pure, engine-free copy + view-model builders for System 9 vehicles (PM T-48 / H-27): the
    /// vehicle panel, the HUD fuel chip and the VehicleInteractable prompt. No UnityEngine and no
    /// Core types (VehicleActions does the Core reads/calls); every string is deterministic and
    /// testable offline.
    ///
    /// Layout of the rows: fuel gauge "The Sedan · 60 / 100"; tone amber at &lt;= 25 % and red at
    /// &lt;= 10 % / empty; destination rows "Millport · 3 h · 15 fuel" with the refusal state
    /// (Core TryDrive order: jail -> locked -> here -> fuel); refuel label "Refuel 50 — $40" /
    /// "Tank is full." / "Not enough clean cash."; feedback "Drove to Millport — 3 h, fuel 60 → 45.",
    /// "Refuelled 50 — $40.", "Out of fuel — the tank is dry."; HUD chip "SEDAN 60" (and the long
    /// form "SEDAN 60/100"); prompt "The Sedan — 60 / 100 fuel · drive or refuel".
    ///
    /// Rows/feedback are clipped to RowMaxChars (48); the panel hint is 60 chars (HintMaxChars 64).
    /// The small arithmetic helpers (DriveTicks / FuelForDrive / DriveHours / RefuelCost) mirror
    /// Core VehicleRules so the formatter is self-contained; tests assert they equal Core's for
    /// the real BalanceConfig, and VehicleActions always calls Core for the authoritative values.
    /// </summary>
    public static class VehicleFormat
    {
        // ------------------------------------------------------------------ structure / limits

        public const int RowMaxChars = 48;
        public const int FeedbackMaxChars = 48;
        public const int HintMaxChars = 64;
        public const int PromptMaxChars = 64;
        public const int TitleMaxChars = 48;
        public const string PanelName = "VEHICLE_Panel";

        /// <summary>Fallback fuel scale mirroring Core VehicleRules.FuelScale (used only when a tuning struct is empty in formatter-only calls).</summary>
        public const int FuelScale = 100;

        /// <summary>Tone thresholds in whole percent of the tank: amber at &lt;= 25 %, red at &lt;= 10 % (or empty).</summary>
        public const int LowFuelPercent = 25;
        public const int CriticalFuelPercent = 10;

        public const string DrivingLine = "Driving\u2026";
        public const string AlreadyHere = "Already here.";
        public const string OutOfFuel = "Out of fuel \u2014 the tank is dry.";
        public const string JailedLine = "You're in jail \u2014 travel is off.";
        public const string LockedPrefix = "Locked \u2014 unlocks at level ";
        public const string NoVehicle = "No vehicle.";
        public const string CarElsewhere = "Your vehicle is not in this city.";
        public const string NoRunActive = "No run active.";
        public const string TankFull = "Tank is full.";
        public const string NoCleanCash = "Not enough clean cash.";
        public const string DriveFailed = "Could not drive.";
        public const string RefuelFailed = "Could not refuel.";
        public const string NoDestination = "No destination.";
        public const string HereSuffix = " \u00B7 here";
        public const string Dot = " \u00B7 ";
        public const string Separator = " \u2014 ";
        public const string Arrow = " \u2192 ";

        public const string DrivePillLabel = "[Enter] Drive";
        public const string RefuelPrefix = "[R] ";
        public const string Hint = "[W/S] destination \u00B7 [Enter] Drive \u00B7 [R] Refuel \u00B7 [Esc] close";
        public const string DestinationsHeading = "DESTINATIONS";

        public const string ToneNormalKey = "normal";
        public const string ToneLowKey = "low";
        public const string ToneCriticalKey = "critical";

        // ------------------------------------------------------------------ gauge copy

        /// <summary>Panel title / fuel gauge text: "The Sedan · 60 / 100" (display name · fuel / tank).</summary>
        public static string GaugeLine(string displayName, int fuel, int cap)
        {
            string name = DisplayName(displayName);
            int c = TankCapacityOf(cap);
            int f = ClampFuel(fuel, c);
            return Clip(name + Dot + f.ToString(CultureInfo.InvariantCulture) + " / " + c.ToString(CultureInfo.InvariantCulture), TitleMaxChars);
        }

        /// <summary>Kicker: "THE SEDAN · HRL-0413" (upper-case display name + plate; plate omitted when empty).</summary>
        public static string Kicker(string displayName, string plate)
        {
            string name = DisplayName(displayName).ToUpperInvariant();
            string p = (plate ?? "").Trim();
            return p.Length == 0 ? Clip(name, RowMaxChars) : Clip(name + Dot + p, RowMaxChars);
        }

        /// <summary>Short HUD label: "The Sedan" -> "SEDAN" (strips a leading "The ", upper-cases, clips 10).</summary>
        public static string ChipLabel(string displayName)
        {
            string name = DisplayName(displayName).Trim();
            if (name.Length > 4 && name.StartsWith("The ", StringComparison.OrdinalIgnoreCase)) name = name.Substring(4).Trim();
            if (name.Length == 0) name = "CAR";
            return Clip(name.ToUpperInvariant(), 10);
        }

        /// <summary>Short HUD chip text: "SEDAN 60" (label + current fuel).</summary>
        public static string HudChip(string displayName, int fuel)
        {
            int f = fuel < 0 ? 0 : fuel;
            return Clip(ChipLabel(displayName) + " " + f.ToString(CultureInfo.InvariantCulture), RowMaxChars);
        }

        /// <summary>Long HUD chip text: "SEDAN 60/100" (label + fuel/cap).</summary>
        public static string HudChipFull(string displayName, int fuel, int cap)
        {
            int c = TankCapacityOf(cap);
            int f = ClampFuel(fuel, c);
            return Clip(ChipLabel(displayName) + " " + f.ToString(CultureInfo.InvariantCulture) + "/" + c.ToString(CultureInfo.InvariantCulture), RowMaxChars);
        }

        /// <summary>Colour tone of the fuel gauge: Critical at 0 / &lt;= 10 %, Low at &lt;= 25 %, else Normal.</summary>
        public static VehicleFuelTone FuelTone(int fuel, int cap)
        {
            int c = TankCapacityOf(cap);
            if (fuel <= 0) return VehicleFuelTone.Critical;
            if ((long)fuel * 100 <= (long)c * CriticalFuelPercent) return VehicleFuelTone.Critical;
            if ((long)fuel * 100 <= (long)c * LowFuelPercent) return VehicleFuelTone.Low;
            return VehicleFuelTone.Normal;
        }

        /// <summary>Stable string key of a tone ("normal" / "low" / "critical") for tests / serialized views.</summary>
        public static string ToneKey(VehicleFuelTone tone)
        {
            switch (tone)
            {
                case VehicleFuelTone.Low: return ToneLowKey;
                case VehicleFuelTone.Critical: return ToneCriticalKey;
                default: return ToneNormalKey;
            }
        }

        /// <summary>Fuel bar fill 0..1 (0 when empty / no cap, 1 at or above the cap).</summary>
        public static float FuelFill01(int fuel, int cap)
        {
            int c = TankCapacityOf(cap);
            if (fuel <= 0) return 0f;
            if (fuel >= c) return 1f;
            return (float)fuel / c;
        }

        /// <summary>Whole-percent fuel reading 0..100 (rounded).</summary>
        public static int FuelPercent(int fuel, int cap)
        {
            return (int)Math.Round(FuelFill01(fuel, cap) * 100f, MidpointRounding.AwayFromZero);
        }

        /// <summary>Tank capacity of a tuning struct, guarded to FuelScale (100) when unset.</summary>
        public static int TankCapacity(VehicleTuning tuning)
        {
            return tuning.tankCapacity > 0 ? tuning.tankCapacity : FuelScale;
        }

        private static int TankCapacityOf(int cap)
        {
            return cap > 0 ? cap : FuelScale;
        }

        private static int ClampFuel(int fuel, int cap)
        {
            if (fuel < 0) return 0;
            if (fuel > cap) return cap;
            return fuel;
        }

        private static string DisplayName(string displayName)
        {
            string s = (displayName ?? "").Trim();
            return s.Length == 0 ? "Vehicle" : s;
        }

        // ------------------------------------------------------------------ drive math (mirrors Core VehicleRules)

        /// <summary>Auto-drive ticks: max(1, travelTicks / divisor) — mirrors VehicleRules.DriveTicks.</summary>
        public static int DriveTicks(int travelTicks, int divisor)
        {
            int travel = travelTicks <= 0 ? 1 : travelTicks;
            int div = divisor > 0 ? divisor : 1;
            int ticks = travel / div;
            return ticks < 1 ? 1 : ticks;
        }

        /// <summary>Fuel burned by a drive of driveTicks ticks — mirrors VehicleRules.FuelForDrive.</summary>
        public static int FuelForDrive(int driveTicks, int perDriveTick)
        {
            if (driveTicks <= 0 || perDriveTick <= 0) return 0;
            long need = (long)driveTicks * perDriveTick;
            return need > int.MaxValue ? int.MaxValue : (int)need;
        }

        /// <summary>Whole hours for drive ticks (ceil(ticks / ticksPerHour), min 1) — 0 when ticks &lt;= 0.</summary>
        public static int DriveHours(int driveTicks, int ticksPerHour)
        {
            if (driveTicks <= 0) return 0;
            int tph = ticksPerHour > 0 ? ticksPerHour : 1;
            int hours = (driveTicks + tph - 1) / tph;
            return hours < 1 ? 1 : hours;
        }

        /// <summary>Clean dollars for adding `units` fuel — mirrors VehicleRules.RefuelCost (ceil(units x cost / fillUnits)).</summary>
        public static int RefuelCost(int units, int fillUnits, int costPerFill)
        {
            if (units <= 0 || fillUnits <= 0 || costPerFill <= 0) return 0;
            long raw = ((long)units * costPerFill + fillUnits - 1) / fillUnits;
            return raw > int.MaxValue ? int.MaxValue : (int)raw;
        }

        /// <summary>Fuel room left in the tank (0 when full).</summary>
        public static int RefuelRoom(int fuel, int cap)
        {
            int c = TankCapacityOf(cap);
            int room = c - ClampFuel(fuel, c);
            return room < 0 ? 0 : room;
        }

        /// <summary>Units one fill-up would add: min(fillUnits, room); 0 when the tank is full.</summary>
        public static int RefuelAdd(int fuel, int cap, int fillUnits)
        {
            int room = RefuelRoom(fuel, cap);
            if (room <= 0) return 0;
            if (fillUnits <= 0) return room;
            return fillUnits < room ? fillUnits : room;
        }

        // ------------------------------------------------------------------ destination rows

        /// <summary>
        /// Builds the destination rows in catalog order: title "Millport · 3 h · 15 fuel" (or
        /// "Red Mesa · here" for the current city) + refusal state mirroring Core TryDrive
        /// (jail -> locked -> here -> fuel; "" = reachable). Never throws; null cities -> empty list.
        /// </summary>
        public static List<VehicleDestinationRow> BuildDestinations(IList<VehicleDestinationSource> cities, VehicleTuning tuning, int fuel, bool jailed)
        {
            List<VehicleDestinationRow> rows = new List<VehicleDestinationRow>();
            if (cities == null) return rows;
            for (int i = 0; i < cities.Count; i++)
            {
                VehicleDestinationSource src = cities[i];
                if (src == null || string.IsNullOrEmpty((src.cityId ?? "").Trim())) continue;
                VehicleDestinationRow row = new VehicleDestinationRow();
                row.index = rows.Count;
                row.cityId = src.cityId.Trim();
                row.displayName = string.IsNullOrEmpty((src.displayName ?? "").Trim()) ? row.cityId : src.displayName.Trim();
                row.unlockLevel = src.unlockLevel < 1 ? 1 : src.unlockLevel;
                row.here = src.here;
                row.locked = !src.unlocked;
                row.travelTicks = src.travelTicks < 0 ? 0 : src.travelTicks;
                if (row.here)
                {
                    row.driveTicks = 0;
                    row.driveHours = 0;
                    row.fuelCost = 0;
                    row.title = Clip(row.displayName + HereSuffix, RowMaxChars);
                    row.state = AlreadyHere;
                    row.reachable = false;
                }
                else
                {
                    row.driveTicks = DriveTicks(row.travelTicks, tuning.driveTickDivisor);
                    row.driveHours = DriveHours(row.driveTicks, tuning.ticksPerHour);
                    row.fuelCost = FuelForDrive(row.driveTicks, tuning.fuelPerDriveTick);
                    row.title = Clip(row.displayName + Dot + row.driveHours.ToString(CultureInfo.InvariantCulture) + " h"
                        + Dot + row.fuelCost.ToString(CultureInfo.InvariantCulture) + " fuel", RowMaxChars);
                    if (jailed) row.state = JailedLine;
                    else if (row.locked) row.state = LockedLine(row.unlockLevel);
                    else if (fuel < row.fuelCost) row.state = OutOfFuel;
                    else row.state = "";
                    row.reachable = row.state.Length == 0;
                }
                rows.Add(row);
            }
            return rows;
        }

        /// <summary>"Locked — unlocks at level N" (clamped level >= 1).</summary>
        public static string LockedLine(int level)
        {
            int lv = level < 1 ? 1 : level;
            return Clip(LockedPrefix + lv.ToString(CultureInfo.InvariantCulture), RowMaxChars);
        }

        /// <summary>Per-row detail line: reachable -> "Drive to Millport — 3 h, 15 fuel"; else the refusal copy; "" for null.</summary>
        public static string DetailLine(VehicleDestinationRow row)
        {
            if (row == null) return "";
            if (!row.reachable) return row.state ?? "";
            return Clip("Drive to " + row.displayName + Separator + row.driveHours.ToString(CultureInfo.InvariantCulture) + " h, "
                + row.fuelCost.ToString(CultureInfo.InvariantCulture) + " fuel", RowMaxChars);
        }

        /// <summary>Index of the default selection: first reachable row, else first non-here row, else 0; -1 when there are no rows.</summary>
        public static int DefaultSelection(IList<VehicleDestinationRow> rows)
        {
            if (rows == null || rows.Count == 0) return -1;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] != null && rows[i].reachable) return i;
            }
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] != null && !rows[i].here) return i;
            }
            return 0;
        }

        /// <summary>Wraps a selection index by delta over count rows (-1 when count &lt;= 0).</summary>
        public static int WrapSelection(int current, int count, int delta)
        {
            if (count <= 0) return -1;
            if (current < 0 || current >= count) current = 0;
            int next = (current + delta) % count;
            if (next < 0) next += count;
            return next;
        }

        // ------------------------------------------------------------------ refuel + feedback copy

        /// <summary>
        /// Refuel pill text from the already-computed add/cost: "Refuel 50 — $40" / "Tank is full." /
        /// "Not enough clean cash.". add is the units the fill would add (min(fillUnits, room)) and
        /// cost the clean price of that add (Core RefuelCostFor).
        /// </summary>
        public static string RefuelLabelFrom(int fuel, int cap, int add, int cost, int cleanCash)
        {
            int c = TankCapacityOf(cap);
            if (RefuelRoom(fuel, c) <= 0 || add <= 0) return TankFull;
            if (cleanCash < cost) return NoCleanCash;
            return Clip("Refuel " + add.ToString(CultureInfo.InvariantCulture) + Separator + "$" + cost.ToString(CultureInfo.InvariantCulture), RowMaxChars);
        }

        /// <summary>Refuel pill label with the keycap prefix: "[R] Refuel 50 — $40".</summary>
        public static string RefuelPillLabel(string refuelLabel)
        {
            return Clip(RefuelPrefix + (refuelLabel ?? ""), RowMaxChars);
        }

        /// <summary>Drive pill state by a destination row: true when the selected row can be driven to now.</summary>
        public static bool CanDrive(VehicleDestinationRow row)
        {
            return row != null && row.reachable;
        }

        /// <summary>Drive success feedback: "Drove to Millport — 3 h, fuel 60 → 45." (h = drive hours, before/after the fuel).</summary>
        public static string DriveSuccessLine(string cityName, int hours, int fuelBefore, int fuelAfter)
        {
            string name = (cityName ?? "").Trim();
            if (name.Length == 0) name = "the road";
            int h = hours < 0 ? 0 : hours;
            int before = fuelBefore < 0 ? 0 : fuelBefore;
            int after = fuelAfter < 0 ? 0 : fuelAfter;
            return Clip("Drove to " + name + Separator + h.ToString(CultureInfo.InvariantCulture) + " h, fuel "
                + before.ToString(CultureInfo.InvariantCulture) + Arrow + after.ToString(CultureInfo.InvariantCulture) + ".", FeedbackMaxChars);
        }

        /// <summary>Refuel success feedback: "Refuelled 50 — $40.". </summary>
        public static string Refuelled(int added, int cost)
        {
            int a = added < 0 ? 0 : added;
            int c = cost < 0 ? 0 : cost;
            return Clip("Refuelled " + a.ToString(CultureInfo.InvariantCulture) + Separator + "$" + c.ToString(CultureInfo.InvariantCulture) + ".", FeedbackMaxChars);
        }

        /// <summary>
        /// Maps a Core GameManager.TryDrive error string to panel copy: jail -> "You're in jail —
        /// travel is off.", locked -> "Locked — unlocks at level N", already there -> "Already
        /// here.", out of fuel -> "Out of fuel — the tank is dry.", no vehicle / not here -> the
        /// no-vehicle copies; anything else -> the clipped Core error. Never returns null.
        /// </summary>
        public static string DriveErrorLine(string coreError)
        {
            string err = (coreError ?? "").Trim();
            if (err.Length == 0) return DriveFailed;
            string lower = err.ToLowerInvariant();
            if (lower.IndexOf("jailed", StringComparison.Ordinal) >= 0) return JailedLine;
            if (lower.IndexOf("is locked until level", StringComparison.Ordinal) >= 0)
            {
                int level;
                if (TryParseTrailingInt(err, out level)) return LockedLine(level);
                return Clip(err, RowMaxChars);
            }
            if (lower.IndexOf("already in", StringComparison.Ordinal) >= 0) return AlreadyHere;
            if (lower.IndexOf("out of fuel", StringComparison.Ordinal) >= 0) return OutOfFuel;
            if (lower.IndexOf("not in this city", StringComparison.Ordinal) >= 0) return CarElsewhere;
            if (lower.IndexOf("no vehicle", StringComparison.Ordinal) >= 0 || lower.IndexOf("unknown vehicle", StringComparison.Ordinal) >= 0) return NoVehicle;
            return Clip(err, RowMaxChars);
        }

        /// <summary>Maps a Core TryRefuel / TryFillUp error string to panel copy: full -> "Tank is full.", cash -> "Not enough clean cash.", vehicle -> "No vehicle."; else clipped Core error.</summary>
        public static string RefuelErrorLine(string coreError)
        {
            string err = (coreError ?? "").Trim();
            if (err.Length == 0) return RefuelFailed;
            string lower = err.ToLowerInvariant();
            if (lower.IndexOf("already full", StringComparison.Ordinal) >= 0) return TankFull;
            if (lower.IndexOf("insufficient clean cash", StringComparison.Ordinal) >= 0) return NoCleanCash;
            if (lower.IndexOf("no vehicle", StringComparison.Ordinal) >= 0 || lower.IndexOf("unknown vehicle", StringComparison.Ordinal) >= 0) return NoVehicle;
            return Clip(err, RowMaxChars);
        }

        // ------------------------------------------------------------------ prompt + HUD

        /// <summary>World prompt: "The Sedan — 60 / 100 fuel · drive or refuel" (clip 64).</summary>
        public static string PromptLine(string displayName, int fuel, int cap)
        {
            int c = TankCapacityOf(cap);
            int f = ClampFuel(fuel, c);
            return Clip(DisplayName(displayName) + Separator + f.ToString(CultureInfo.InvariantCulture) + " / "
                + c.ToString(CultureInfo.InvariantCulture) + " fuel \u00B7 drive or refuel", PromptMaxChars);
        }

        /// <summary>Fills {name} / {fuel} / {cap} in an optional prompt template; empty template -> fallback.</summary>
        public static string FillPrompt(string template, string fallback, string displayName, int fuel, int cap)
        {
            string t = (template ?? "").Trim();
            if (t.Length == 0) return fallback ?? "";
            int c = TankCapacityOf(cap);
            int f = ClampFuel(fuel, c);
            return Clip(t.Replace("{name}", DisplayName(displayName))
                .Replace("{fuel}", f.ToString(CultureInfo.InvariantCulture))
                .Replace("{cap}", c.ToString(CultureInfo.InvariantCulture)), PromptMaxChars);
        }

        // ------------------------------------------------------------------ keys

        /// <summary>
        /// Maps a key name (KeyCode.ToString(): "W", "UpArrow", "Return", "R", "Escape") to a panel
        /// action: W/Up = Up, S/Down = Down, Return/Enter/KeypadEnter = Drive, R = Refuel,
        /// Escape = Close; everything else None.
        /// </summary>
        public static VehiclePanelKey KeyAction(string keyName, bool shift)
        {
            string k = (keyName ?? "").Trim().ToLowerInvariant();
            switch (k)
            {
                case "w":
                case "up":
                case "uparrow":
                    return VehiclePanelKey.Up;
                case "s":
                case "down":
                case "downarrow":
                    return VehiclePanelKey.Down;
                case "return":
                case "enter":
                case "keypadenter":
                    return VehiclePanelKey.Drive;
                case "r":
                    return VehiclePanelKey.Refuel;
                case "escape":
                case "esc":
                    return VehiclePanelKey.Close;
                default:
                    return VehiclePanelKey.None;
            }
        }

        // ------------------------------------------------------------------ helpers

        private static bool TryParseTrailingInt(string text, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text)) return false;
            int end = text.Length - 1;
            while (end >= 0 && !char.IsDigit(text[end])) end--;
            if (end < 0) return false;
            int start = end;
            while (start > 0 && char.IsDigit(text[start - 1])) start--;
            return int.TryParse(text.Substring(start, end - start + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>Clips text to maxChars: maxChars &lt;= 0 -> ""; longer text -> maxChars - 1 chars (trailing space trimmed) + "…"; null -> "".</summary>
        public static string Clip(string text, int maxChars)
        {
            if (text == null) return "";
            if (maxChars <= 0) return "";
            if (text.Length <= maxChars) return text;
            string head = text.Substring(0, maxChars - 1).TrimEnd();
            return head + "\u2026";
        }
    }
}
