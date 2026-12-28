using System;
using System.Collections.Generic;
using System.Reflection;
using Underlord.Core;
using Underlord.UI;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// System 9 (T-01 / T-48) — the player's car as a world interactable. Put it on a prop
    /// (the `Hands_Sedan` holder in City_Ashford, next to — NOT enclosing — the `Hands_Trunk`
    /// stash collider) with a BoxCollider and the Interactable layer + a WorldTitleTag
    /// (WorldLabelPresets.Hands("your_car") = "Your Car" / "Get in your car").
    ///
    /// Serialized `vehicleId` ("" = the run's current vehicle, GameManager.CurrentVehicle),
    /// `promptOverride` (optional template; {name} / {fuel} / {cap} tokens) and
    /// `openScreenOnInteract` (default true).
    ///
    /// Prompt (GetPromptText(), "" while a minigame runs / no active run / no vehicle / the car is
    /// not parked in the player's current city):
    ///   "The Sedan — 60 / 100 fuel · drive or refuel"   (VehicleFormat.PromptLine; clip 64)
    ///   template: promptOverride with {name}/{fuel}/{cap} filled.
    ///
    /// Interact() -> opens the vehicle panel (Underlord.UI.VehiclePanelUI) through reflection:
    /// UL.Gameplay cannot reference UL.UI, so this is duck-typed like StashContainerInteractable /
    /// LabBenchInteractable: scan FindObjectsByType&lt;MonoBehaviour&gt; for the full type name
    /// "Underlord.UI.VehiclePanelUI" and invoke bool OpenForVehicleInteractable(VehicleInteractable).
    /// When the panel opens: LastResult = Ok, LastError = "", LastMessage = the prompt line.
    /// Otherwise (no panel in the scene, openScreenOnInteract off, the panel declined) the legacy
    /// feedback path runs without changing any Core state: LastResult = Ok + LastMessage = the
    /// status line when the car is parked here, or a Core-style refusal ("No vehicle." /
    /// "Your vehicle is not in this city." / "no active game") in LastError + a failed LastResult.
    /// A no-op while a minigame runs.
    ///
    /// Read-only except for the panel it opens: no WorldState field is written here; drive /
    /// refuel go through GameManager.TryDrive / TryFillUp inside VehiclePanelUI -> VehicleActions.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class VehicleInteractable : MonoBehaviour, IInteractable
    {
        [Tooltip("WorldState vehicle id (WorldState.vehicles[].id, e.g. 'sedan'). Empty = the run's current vehicle (GameManager.CurrentVehicle).")]
        [SerializeField] private string vehicleId = "";
        [Tooltip("Optional prompt template; {name}, {fuel}, {cap} are filled. Empty = \"The Sedan — 60 / 100 fuel · drive or refuel\". Copy-table suggestion: \"Get in your car\".")]
        [SerializeField] private string promptOverride = "";
        [Tooltip("When a VehiclePanelUI exists in the scene, Interact() opens it. No panel in the scene / off = legacy status feedback only (no state change).")]
        [SerializeField] private bool openScreenOnInteract = true;

        /// <summary>Full type name of the vehicle panel (UL.Gameplay cannot reference UL.UI; duck-typed like StashContainerInteractable).</summary>
        private const string PanelTypeName = "Underlord.UI.VehiclePanelUI";
        /// <summary>Public instance method on VehiclePanelUI: bool OpenForVehicleInteractable(VehicleInteractable interactable).</summary>
        private const string PanelOpenMethod = "OpenForVehicleInteractable";

        /// <summary>CoreResult of the last Interact (default(CoreResult) before the first call).</summary>
        public CoreResult LastResult { get; private set; }

        /// <summary>Why the last Interact did nothing ("" after a successful open / status read).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Status line of the last Interact (the prompt line; "" on failure / before the first call).</summary>
        public string LastMessage { get; private set; } = "";

        /// <summary>Resolved vehicle id: the serialized id when set, else the run's current vehicle id ("" without a run/vehicle).</summary>
        public string VehicleId
        {
            get
            {
                string configured = (vehicleId ?? "").Trim();
                if (configured.Length > 0) return configured;
                GameManager manager = GameManager.Instance;
                VehicleState vehicle = VehicleActions.ResolveVehicle(manager, "");
                return vehicle != null ? (vehicle.id ?? "") : "";
            }
        }

        /// <summary>Serialized vehicle id ("" = the current car).</summary>
        public string ConfiguredVehicleId { get { return vehicleId ?? ""; } }

        /// <summary>Serialized prompt template ("" = built-in wording).</summary>
        public string PromptOverride { get { return promptOverride ?? ""; } }

        /// <summary>The live VehicleState for this interactable, or null (no run / unknown id / no car yet).</summary>
        public VehicleState Vehicle
        {
            get { return VehicleActions.ResolveVehicle(GameManager.Instance, vehicleId); }
        }

        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            GameManager manager = GameManager.Instance;
            if (!VehicleActions.RunActive(manager)) return "";
            return VehicleActions.PromptFor(manager, vehicleId, promptOverride);
        }

        public void Interact()
        {
            if (MinigameDirector.IsActive) return;
            LastMessage = "";

            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null)
            {
                LastError = "no active game";
                LastResult = CoreResult.Fail(LastError);
                return;
            }

            VehicleState vehicle = VehicleActions.ResolveVehicle(manager, vehicleId);
            if (vehicle == null)
            {
                LastError = VehicleFormat.NoVehicle;
                LastResult = CoreResult.Fail(LastError);
                return;
            }
            string current = manager.State.player.currentCityId ?? "";
            if (vehicle.cityId != current)
            {
                LastError = VehicleFormat.CarElsewhere;
                LastResult = CoreResult.Fail(LastError);
                return;
            }

            if (openScreenOnInteract && TryOpenVehiclePanel())
            {
                LastError = "";
                LastResult = CoreResult.Ok();
                LastMessage = VehicleActions.PromptFor(manager, vehicleId, promptOverride);
                return;
            }

            // Legacy feedback (no VehiclePanelUI in the scene / flag off / the panel declined):
            // report the car's status without changing any state.
            LastError = "";
            LastResult = CoreResult.Ok();
            LastMessage = VehicleActions.PromptFor(manager, vehicleId, promptOverride);
        }

        // ------------------------------------------------------------------ internals

        /// <summary>
        /// Opens the scene's vehicle panel (Underlord.UI.VehiclePanelUI) through reflection
        /// (UL.Gameplay cannot reference UL.UI): scans FindObjectsByType&lt;MonoBehaviour&gt; for the
        /// full type name and invokes bool OpenForVehicleInteractable(VehicleInteractable). Returns
        /// true when the panel opened, false to fall through to the legacy feedback.
        /// </summary>
        private bool TryOpenVehiclePanel()
        {
            MonoBehaviour[] all;
            try { all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include); }
            catch (Exception) { return false; }
            if (all == null) return false;
            for (int i = 0; i < all.Length; i++)
            {
                MonoBehaviour mb = all[i];
                if (mb == null || mb.GetType().FullName != PanelTypeName) continue;
                MethodInfo open;
                try
                {
                    open = mb.GetType().GetMethod(PanelOpenMethod, BindingFlags.Instance | BindingFlags.Public,
                        null, new Type[] { typeof(VehicleInteractable) }, null);
                }
                catch (Exception) { open = null; }
                if (open == null) continue;
                object result;
                try { result = open.Invoke(mb, new object[] { this }); }
                catch (Exception) { continue; }
                if (result is bool && (bool)result) return true;
            }
            return false;
        }
    }
}
