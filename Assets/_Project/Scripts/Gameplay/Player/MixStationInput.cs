using Underlord.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Player-side glue between the Input System and MixStation for the v3.2 minigame inputs:
    ///   Pour  (hold X / gamepad west)   -> station.SetPourHeld(true/false) every frame
    ///   Shake (press S / gamepad north) -> station.LockShake() while the player is at the station
    /// Reads the "Pour" and "Shake" actions by name from the serialized PlayerControls asset and
    /// enables/disables only those two actions (PlayerController owns Move/Look/Sprint,
    /// PlayerInteractor owns Interact). Optional `interactor` gate: when assigned, Pour/Shake only
    /// reach the station while the player is looking at it (interactor.CurrentTarget is the
    /// station); left null, the inputs always reach the station.
    ///
    /// Note: "Shake" is bound to the S key as specified by the v3.2 concept sheet, which is also
    /// Move-back on WASD; at the still, backing up while Shaking locks the shake.
    /// </summary>
    public sealed class MixStationInput : MonoBehaviour
    {
        private const string PourActionName = "Pour";
        private const string ShakeActionName = "Shake";

        [Header("Wiring")]
        [Tooltip("The MixStation to drive.")]
        [SerializeField] private MixStation station;
        [Tooltip("Optional PlayerInteractor: when assigned, Pour/Shake only count while it targets the station.")]
        [SerializeField] private PlayerInteractor interactor;
        [Tooltip("Assets/_Project/Settings/Input/PlayerControls.inputactions (needs 'Pour' and 'Shake').")]
        [SerializeField] private InputActionAsset inputActions;

        private InputAction _pourAction;
        private InputAction _shakeAction;
        private bool _missingActionsLogged;

        private void Awake()
        {
            ResolveActions();
        }

        private void OnEnable()
        {
            ResolveActions();
            if (_shakeAction != null)
            {
                _shakeAction.performed += OnShakePerformed;
                _shakeAction.Enable();
            }
            if (_pourAction != null) _pourAction.Enable();
            if (inputActions != null && (_pourAction == null || _shakeAction == null) && !_missingActionsLogged)
            {
                _missingActionsLogged = true;
                Debug.LogWarning("MixStationInput: the InputActionAsset is missing the 'Pour' and/or 'Shake' action; minigame input is off.", this);
            }
        }

        private void OnDisable()
        {
            if (_shakeAction != null)
            {
                _shakeAction.performed -= OnShakePerformed;
                _shakeAction.Disable();
            }
            if (_pourAction != null) _pourAction.Disable();
            if (station != null) station.SetPourHeld(false);
        }

        private void Update()
        {
            if (station == null || _pourAction == null) return;
            if (MinigameDirector.IsActive)
            {
                station.SetPourHeld(false);
                return;
            }
            bool held = _pourAction.IsPressed() && AtStation();
            station.SetPourHeld(held);
        }

        private void OnShakePerformed(InputAction.CallbackContext context)
        {
            if (MinigameDirector.IsActive) return;
            if (station == null || !AtStation()) return;
            if (station.State == MixStationState.Shaking)
            {
                station.LockShake();
                return;
            }
            // Legacy instant-add path: an Adding station whose ingredient cap is already reached
            // shows the SHAKE prompt while still in Adding; the Shake press starts the needle.
            if (station.Prompt == MixPrompt.Shake) station.BeginShake();
        }

        private bool AtStation()
        {
            if (interactor == null) return true;
            IInteractable target = interactor.CurrentTarget;
            if (target == null) return false;
            return ReferenceEquals(target, station);
        }

        private void ResolveActions()
        {
            if (inputActions == null)
            {
                _pourAction = null;
                _shakeAction = null;
                return;
            }
            if (_pourAction == null) _pourAction = inputActions.FindAction(PourActionName, false);
            if (_shakeAction == null) _shakeAction = inputActions.FindAction(ShakeActionName, false);
        }
    }
}
