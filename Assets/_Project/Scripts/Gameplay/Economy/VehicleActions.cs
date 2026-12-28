using System;
using System.Collections.Generic;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>
    /// Engine-free session state of the open vehicle panel: the target vehicle id, the selected
    /// destination index and the feedback row. The UI (VehiclePanelUI) renders it and feeds input
    /// in; every method is deterministic and testable without Unity.
    /// </summary>
    public sealed class VehiclePanelSession
    {
        public bool IsOpen { get; private set; }
        /// <summary>Vehicle id the panel was opened for ("" = the player's current car).</summary>
        public string VehicleId { get; private set; } = "";
        /// <summary>Selected destination row index (clamped 0..rowCount-1).</summary>
        public int SelectedIndex { get; private set; }
        public string Feedback { get; private set; } = "";
        public bool FeedbackIsError { get; private set; }

        public void Open(string vehicleId)
        {
            IsOpen = true;
            VehicleId = (vehicleId ?? "").Trim();
            SelectedIndex = 0;
            Feedback = "";
            FeedbackIsError = false;
        }

        public void Close()
        {
            IsOpen = false;
            VehicleId = "";
            SelectedIndex = 0;
            Feedback = "";
            FeedbackIsError = false;
        }

        /// <summary>Selects a destination row (clamped; 0 when there are no rows).</summary>
        public void Select(int index, int rowCount)
        {
            if (rowCount <= 0) { SelectedIndex = 0; return; }
            if (index < 0) index = 0;
            if (index > rowCount - 1) index = rowCount - 1;
            SelectedIndex = index;
        }

        /// <summary>Moves the selection by delta over rowCount rows (wraps). Returns true when it changed.</summary>
        public bool Move(int delta, int rowCount)
        {
            int next = VehicleFormat.WrapSelection(SelectedIndex, rowCount, delta);
            if (next < 0) { SelectedIndex = 0; return false; }
            bool changed = next != SelectedIndex;
            SelectedIndex = next;
            return changed;
        }

        /// <summary>Sets the feedback row (clipped to 48; error colours it red).</summary>
        public void SetFeedback(string text, bool error)
        {
            Feedback = VehicleFormat.Clip(text ?? "", VehicleFormat.FeedbackMaxChars);
            FeedbackIsError = error && Feedback.Length > 0;
        }

        public void ClearFeedback()
        {
            Feedback = "";
            FeedbackIsError = false;
        }
    }

    /// <summary>Result of one VehicleActions.Drive call (the Core DriveResult + feedback copy).</summary>
    public sealed class VehicleDriveOutcome
    {
        public bool success;
        public string cityId = "";
        public string cityName = "";
        public int travelTicks;
        public int driveTicks;
        public int driveHours;
        public int fuelBefore;
        public int fuelAfter;
        public int fuelUsed;
        public bool checkpointInterrupt;
        public string feedback = "";
        public bool feedbackIsError;
        public DriveResult result;
    }

    /// <summary>
    /// Engine-free vehicle operations over the REAL Core (System 9 T-01: GameManager.Vehicles /
    /// CurrentVehicle / FindVehicle / TravelTicksFor / RefuelCostFor / TryDrive / TryFillUp +
    /// VehicleRules). No UnityEngine types.
    ///
    ///   TuningOf        — BalanceConfig vehicle* tunables + ticksPerHour -> VehicleTuning.
    ///   Destinations    — every WorldCatalog.cities entry: display name, unlock (Core
    ///                     CharacterSelectRules.IsCityUnlocked), TravelTicksFor -> auto-drive ticks
    ///                     (VehicleRules.DriveTicks), fuel (FuelForDrive), here/jailed/locked/out-of-fuel
    ///                     state -> VehicleFormat.BuildDestinations rows.
    ///   Drive           — GameManager.TryDrive(row.cityId) (Core moves the player + car, advances
    ///                     drive ticks, burns fuel, logs vehicle_driven, saves). Feedback mapped from
    ///                     DriveResult (success line / Core error copy). On success the selection is
    ///                     reset to the default row for the new city.
    ///   Refuel          — GameManager.TryFillUp(vehicleId) (fills up to vehicleRefuelUnits, charges
    ///                     pro-rated clean cash, logs vehicle_refueled). Feedback "Refuelled N — $C."
    ///                     or the mapped refusal (Tank is full. / Not enough clean cash.).
    ///   HudVisible/HudChip/PromptFor — read-only helpers for VehicleHudUI / VehicleInteractable:
    ///                     the chip and prompt show only while the car is parked in the player's
    ///                     current city.
    ///
    /// Core gap note (no Core edits here): TryDrive moves State.player.currentCityId and saves but
    /// never loads a scene. The scene follow-up is CityTravelService.FollowDrive(cityId, out error)
    /// (Gameplay, additive): it resolves + loads the destination scene exactly like TryTravel's
    /// scene step without calling GameManager.Travel again (no double tick advance). The panel calls
    /// it after a successful drive; when a scene load is in flight the panel shows "Driving…" and
    /// closes. Driving keeps the full scene/position reset to the travel service / city scene
    /// (Core only records the city id — the player spawn/vehicle prop position in the new city is
    /// whoever loads the scene). Refuelling has no gas-station site gate in Core (TryRefuel works
    /// anywhere the car is); the bench/panel follows Core.
    /// </summary>
    public static class VehicleActions
    {
        // ------------------------------------------------------------------ reads

        /// <summary>True when a run is active (GameManager with State/player/Config/Catalog).</summary>
        public static bool RunActive(GameManager gm)
        {
            return gm != null && gm.State != null && gm.State.player != null && gm.Config != null && gm.Catalog != null;
        }

        /// <summary>The run's vehicle tunables copied from BalanceConfig (zero struct for a null config; VehicleFormat guards the zero cases).</summary>
        public static VehicleTuning TuningOf(BalanceConfig cfg)
        {
            VehicleTuning t = new VehicleTuning();
            if (cfg == null) return t;
            t.tankCapacity = cfg.vehicleTankCapacity;
            t.driveTickDivisor = cfg.vehicleDriveTickDivisor;
            t.fuelPerDriveTick = cfg.vehicleFuelPerDriveTick;
            t.ticksPerHour = cfg.ticksPerHour;
            t.refuelUnits = cfg.vehicleRefuelUnits;
            t.refuelCost = cfg.vehicleRefuelCost;
            return t;
        }

        /// <summary>Resolves a vehicle id ("" = the player's current car) to a live VehicleState, or null.</summary>
        public static VehicleState ResolveVehicle(GameManager gm, string vehicleId = null)
        {
            if (!RunActive(gm)) return null;
            string id = (vehicleId ?? "").Trim();
            return id.Length == 0 ? gm.CurrentVehicle : gm.FindVehicle(id);
        }

        /// <summary>Destination rows for the vehicle's driver (player's current city / level / unlocked cities + jail + fuel).</summary>
        public static List<VehicleDestinationRow> Destinations(GameManager gm, VehicleState vehicle, out VehicleTuning tuning)
        {
            tuning = TuningOf(gm != null ? gm.Config : null);
            List<VehicleDestinationSource> sources = new List<VehicleDestinationSource>();
            if (!RunActive(gm) || gm.Catalog.cities == null) return VehicleFormat.BuildDestinations(sources, tuning, 0, false);
            PlayerProgress player = gm.State.player;
            string current = player.currentCityId ?? "";
            bool jailed = gm.IsJailed;
            for (int i = 0; i < gm.Catalog.cities.Count; i++)
            {
                CityData city = gm.Catalog.cities[i];
                if (city == null || string.IsNullOrEmpty(city.id)) continue;
                VehicleDestinationSource src = new VehicleDestinationSource();
                src.cityId = city.id;
                src.displayName = string.IsNullOrEmpty(city.displayName) ? city.id : city.displayName;
                src.unlockLevel = city.unlockLevel;
                src.here = city.id == current;
                src.travelTicks = src.here ? 0 : gm.TravelTicksFor(current, city.id);
                src.unlocked = CharacterSelectRules.IsCityUnlocked(player, city);
                sources.Add(src);
            }
            int fuel = vehicle != null ? vehicle.fuel : 0;
            return VehicleFormat.BuildDestinations(sources, tuning, fuel, jailed);
        }

        /// <summary>Destinations for a vehicle id ("" = the current car).</summary>
        public static List<VehicleDestinationRow> Destinations(GameManager gm, string vehicleId, out VehicleTuning tuning)
        {
            return Destinations(gm, ResolveVehicle(gm, vehicleId), out tuning);
        }

        /// <summary>Fuel a fill-up would add and its clean price (min(vehicleRefuelUnits, tank room), Core RefuelCostFor).</summary>
        public static void RefuelPreview(GameManager gm, VehicleState vehicle, out int add, out int cost)
        {
            add = 0;
            cost = 0;
            if (!RunActive(gm) || vehicle == null) return;
            int cap = VehicleRules.TankCapacity(gm.Config);
            int fill = VehicleRules.RefuelFillAmount(gm.Config);
            int room = cap - vehicle.fuel;
            if (room <= 0) return;
            add = fill > 0 && fill < room ? fill : room;
            cost = gm.RefuelCostFor(add);
        }

        /// <summary>Refuel pill copy: "Refuel 50 — $40" / "Tank is full." / "Not enough clean cash." ("" without a run / vehicle).</summary>
        public static string RefuelLabel(GameManager gm, VehicleState vehicle)
        {
            if (!RunActive(gm) || vehicle == null) return "";
            int cap = VehicleRules.TankCapacity(gm.Config);
            int add;
            int cost;
            RefuelPreview(gm, vehicle, out add, out cost);
            return VehicleFormat.RefuelLabelFrom(vehicle.fuel, cap, add, cost, gm.State.player.cleanCash);
        }

        // ------------------------------------------------------------------ actions

        /// <summary>
        /// Drives to the destination row at <paramref name="selectedIndex"/>: Core TryDrive moves
        /// the player + car, advances drive ticks, burns fuel, logs vehicle_driven and saves.
        /// Writes the feedback (success line / mapped Core refusal) into the session and returns
        /// the outcome (success + DriveResult + feedback). On success the session selection resets
        /// to the default row of the new city. Never throws.
        /// </summary>
        public static VehicleDriveOutcome Drive(GameManager gm, string vehicleId, int selectedIndex, VehiclePanelSession session)
        {
            VehicleDriveOutcome outcome = new VehicleDriveOutcome();
            if (!RunActive(gm))
            {
                outcome.feedback = VehicleFormat.NoRunActive;
                outcome.feedbackIsError = true;
                ApplyFeedback(session, outcome.feedback, true);
                return outcome;
            }
            VehicleState vehicle = ResolveVehicle(gm, vehicleId);
            if (vehicle == null)
            {
                outcome.feedback = VehicleFormat.NoVehicle;
                outcome.feedbackIsError = true;
                ApplyFeedback(session, outcome.feedback, true);
                return outcome;
            }
            VehicleTuning tuning;
            List<VehicleDestinationRow> rows = Destinations(gm, vehicle, out tuning);
            if (selectedIndex < 0 || selectedIndex >= rows.Count)
            {
                outcome.feedback = rows.Count == 0 ? VehicleFormat.NoRunActive : VehicleFormat.NoDestination;
                outcome.feedbackIsError = true;
                ApplyFeedback(session, outcome.feedback, true);
                return outcome;
            }
            VehicleDestinationRow row = rows[selectedIndex];
            outcome.cityId = row.cityId;
            outcome.cityName = row.displayName;
            int fuelStart = vehicle.fuel;
            outcome.fuelBefore = fuelStart;
            outcome.fuelAfter = fuelStart;

            DriveResult result = gm.TryDrive(row.cityId);
            outcome.result = result;
            if (result == null || !result.success)
            {
                outcome.feedback = VehicleFormat.DriveErrorLine(result != null ? result.error : "");
                outcome.feedbackIsError = true;
                ApplyFeedback(session, outcome.feedback, true);
                return outcome;
            }

            outcome.success = true;
            outcome.travelTicks = result.travelTicks;
            outcome.driveTicks = result.ticksAdvanced;
            outcome.driveHours = VehicleFormat.DriveHours(result.ticksAdvanced, tuning.ticksPerHour);
            outcome.fuelUsed = result.fuelUsed;
            outcome.fuelBefore = fuelStart;
            outcome.fuelAfter = result.fuelLeft;
            outcome.checkpointInterrupt = result.checkpointInterrupt;
            outcome.feedback = VehicleFormat.DriveSuccessLine(row.displayName, outcome.driveHours, outcome.fuelBefore, outcome.fuelAfter);
            outcome.feedbackIsError = false;
            ApplyFeedback(session, outcome.feedback, false);

            if (session != null)
            {
                VehicleTuning afterTuning;
                List<VehicleDestinationRow> after = Destinations(gm, vehicle, out afterTuning);
                int sel = VehicleFormat.DefaultSelection(after);
                session.Select(sel < 0 ? 0 : sel, after.Count);
            }
            return outcome;
        }

        /// <summary>
        /// Refuels the vehicle through Core TryFillUp (adds up to BalanceConfig.vehicleRefuelUnits,
        /// clamps to tank room, charges the pro-rated clean cash, logs vehicle_refueled). Feedback:
        /// "Refuelled 50 — $40." or the mapped refusal ("Tank is full." / "Not enough clean cash.").
        /// Returns true on success. Never throws.
        /// </summary>
        public static bool Refuel(GameManager gm, string vehicleId, VehiclePanelSession session)
        {
            if (!RunActive(gm))
            {
                ApplyFeedback(session, VehicleFormat.NoRunActive, true);
                return false;
            }
            VehicleState vehicle = ResolveVehicle(gm, vehicleId);
            if (vehicle == null)
            {
                ApplyFeedback(session, VehicleFormat.NoVehicle, true);
                return false;
            }
            int add;
            int cost;
            RefuelPreview(gm, vehicle, out add, out cost);
            string id = (vehicleId ?? "").Trim();
            CoreResult result = gm.TryFillUp(id.Length == 0 ? null : id);
            if (!result.success)
            {
                ApplyFeedback(session, VehicleFormat.RefuelErrorLine(result.error ?? ""), true);
                return false;
            }
            ApplyFeedback(session, VehicleFormat.Refuelled(add, cost), false);
            return true;
        }

        // ------------------------------------------------------------------ HUD / prompt reads

        /// <summary>True while the vehicle HUD chip should show: a run is active, the car exists and is parked in the player's current city.</summary>
        public static bool HudVisible(GameManager gm)
        {
            if (!RunActive(gm)) return false;
            VehicleState vehicle = gm.CurrentVehicle;
            if (vehicle == null) return false;
            string current = gm.State.player.currentCityId ?? "";
            return current.Length > 0 && vehicle.cityId == current;
        }

        /// <summary>HUD chip text "SEDAN 60" ("" when the chip is hidden).</summary>
        public static string HudChip(GameManager gm)
        {
            if (!HudVisible(gm)) return "";
            VehicleState vehicle = gm.CurrentVehicle;
            return VehicleFormat.HudChip(vehicle.displayName, vehicle.fuel);
        }

        /// <summary>
        /// Interactable prompt for a vehicle: "The Sedan — 60 / 100 fuel · drive or refuel" (or the
        /// optional template with {name}/{fuel}/{cap}). "" when no run, no vehicle, or the car is not
        /// parked in the player's current city. Minigame gating is done by the interactable.
        /// </summary>
        public static string PromptFor(GameManager gm, string vehicleId, string template)
        {
            if (!RunActive(gm)) return "";
            VehicleState vehicle = ResolveVehicle(gm, vehicleId);
            if (vehicle == null) return "";
            string current = gm.State.player.currentCityId ?? "";
            if (current.Length == 0 || vehicle.cityId != current) return "";
            int cap = VehicleRules.TankCapacity(gm.Config);
            string fallback = VehicleFormat.PromptLine(vehicle.displayName, vehicle.fuel, cap);
            return VehicleFormat.FillPrompt(template, fallback, vehicle.displayName, vehicle.fuel, cap);
        }

        private static void ApplyFeedback(VehiclePanelSession session, string text, bool error)
        {
            if (session != null) session.SetFeedback(text, error);
        }
    }
}
