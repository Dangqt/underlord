using Underlord.Core;
using Underlord.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Marker for a door interactable (Wave 5). A target implementing this is treated as a door by
    /// PlayerInteractor: its interact feedback is the gentler CameraFeel.DoorPulse (0.015 m over
    /// 0.14 s) instead of the generic 0.025 m / 0.12 s interact dip — one pulse, never both.
    /// Purely a camera-feel hint; the door's own collider / state / keep logic is untouched.
    /// No door script exists in the repo yet (doors are static greybox leaves); a future door
    /// interactable opts in by implementing this interface (and can tween its hinge with DoorFeel).
    /// </summary>
    public interface IDoorInteractable : IInteractable
    {
    }

    /// <summary>
    /// "What am I looking at?" (plan.html section 07). A ray of 3 m from the view camera along
    /// its forward axis; the first hit collider that has an IInteractable on itself or a parent
    /// becomes the current target. Its prompt goes to the HUD through
    /// GameEvents.RaiseInteractionPrompt(string) — only when the target or its prompt text
    /// changes, never every frame. Pressing Interact (the "Interact" action: E / gamepad
    /// south) or calling Interact() from UI/tests runs the target's Interact().
    ///
    /// Camera feel: when Interact() actually calls a live target's Interact(), the interactor
    /// queues a tiny forward camera dip on the same GameObject / parent PlayerController
    /// (CameraFeel.InteractPulseAmplitude 0.025 m, CameraFeel.InteractPulseDuration 0.12 s,
    /// CameraImpulseAxis.Forward). For a door target (one implementing IDoorInteractable) the
    /// gentler CameraFeel.DoorPulse (0.015 m over 0.14 s) replaces that generic dip — exactly one
    /// pulse per interact, never both. Skipped when a minigame / UI screen blocks input, when there
    /// is nothing targeted, when the target's Interact() throws, when there is no PlayerController,
    /// or when AccessibilityState.CameraBob is off (PlayerController drops camera impulses then).
    ///
    /// Inspector wiring:
    ///   inputActions   the PlayerControls.inputactions asset (optional; without it only
    ///                  Interact() calls work)
    ///   viewCamera     the first-person camera (defaults to a child Camera, then Camera.main)
    ///   range          3 m (plan section 07)
    ///   interactableMask  the "Interactable" layer once it exists: create it in
    ///                  Project Settings > Tags and Layers (a user layer named exactly
    ///                  "Interactable"), put every interactable's collider on it, and set this
    ///                  mask to that layer only. Default is Everything, which still works in a
    ///                  greybox scene because colliders without an IInteractable produce no prompt.
    /// </summary>
    public sealed class PlayerInteractor : MonoBehaviour
    {
        private const string InteractActionName = "Interact";

        [Header("Input")]
        [Tooltip("Assets/_Project/Settings/Input/PlayerControls.inputactions — needs the 'Interact' action. Optional: without it only Interact() from UI/tests works.")]
        [SerializeField] private InputActionAsset inputActions;

        [Header("Raycast")]
        [Tooltip("Ray origin and direction. Defaults to a Camera in children, then Camera.main, then this transform.")]
        [SerializeField] private Camera viewCamera;
        [Tooltip("Plan section 07: 3 metres.")]
        [SerializeField] private float range = 3f;
        [Tooltip("Layers that count as interactables. Assign only the 'Interactable' layer once it is defined in Project Settings > Tags and Layers.")]
        [SerializeField] private LayerMask interactableMask = ~0;
        [Tooltip("Draw the interaction ray in the Scene view while this object is selected.")]
        [SerializeField] private bool drawDebugRay = false;

        private InputAction _interactAction;
        private IInteractable _currentTarget;
        private string _lastPrompt = "";
        private bool _missingActionLogged;
        private PlayerController _controller;

        /// <summary>The interactable currently under the ray; null when nothing is targeted.</summary>
        public IInteractable CurrentTarget { get { return _currentTarget; } }

        /// <summary>The last prompt string raised on GameEvents ("" when nothing is targeted).</summary>
        public string CurrentPrompt { get { return _lastPrompt; } }

        private void Awake()
        {
            if (viewCamera == null)
            {
                viewCamera = GetComponentInChildren<Camera>();
                if (viewCamera == null) viewCamera = Camera.main;
            }
            ResolveAction();
        }

        private void OnEnable()
        {
            ResolveAction();
            if (_interactAction != null)
            {
                _interactAction.performed += OnInteractPerformed;
                _interactAction.Enable();
            }
            else if (inputActions != null && !_missingActionLogged)
            {
                _missingActionLogged = true;
                Debug.LogWarning("PlayerInteractor: the InputActionAsset has no '" + InteractActionName + "' action; keyboard/gamepad interaction is off.", this);
            }
        }

        private void OnDisable()
        {
            if (_interactAction != null)
            {
                _interactAction.performed -= OnInteractPerformed;
                _interactAction.Disable();
            }
            _currentTarget = null;
            _lastPrompt = "";
            GameEvents.RaiseInteractionPrompt(""); // HUD hides the prompt while the interactor is off
        }

        private void Update()
        {
            RefreshTarget();
            if (drawDebugRay)
            {
                Transform origin = RayOrigin();
                Debug.DrawRay(origin.position, origin.forward * NonNegativeRange(), _currentTarget != null ? Color.green : Color.red);
            }
        }

        /// <summary>
        /// Runs the current target's Interact(). Edge-triggered: the "Interact" action calls
        /// this once per press (Input System Button "performed"), and UI/tests may call it once
        /// themselves. Does nothing when nothing (alive) is targeted.
        /// </summary>
        public void Interact()
        {
            // While a template minigame is running (MinigameDirector, T-069) or a UI screen owns
            // input (UIScreenStack layer >= LiveOverlay) the world behind is untouchable: Interact
            // (E / gamepad south) must not trigger anything.
            if (MinigameDirector.IsActive) return;
            if (UIScreenRules.WorldInputBlocked) return;
            IInteractable target = _currentTarget;
            if (!IsAlive(target)) return;
            target.Interact();
            PulseCameraOnInteract(target);
        }

        /// <summary>
        /// Interact feedback (view only): a forward camera dip + return on the PlayerController
        /// (PlayerController skips it while CameraBob is off). Door targets (IDoorInteractable) get
        /// the gentler CameraFeel.DoorPulse (0.015 m / 0.14 s) INSTEAD of the generic 0.025 m / 0.12 s
        /// interact dip — one pulse per interact, never two.
        /// </summary>
        private void PulseCameraOnInteract(IInteractable target)
        {
            PlayerController controller = _controller;
            if (controller == null)
            {
                controller = GetComponent<PlayerController>();
                if (controller == null) controller = GetComponentInParent<PlayerController>();
                _controller = controller;
            }
            if (controller == null) return;
            if (target is IDoorInteractable)
            {
                controller.AddCameraPulse(CameraFeel.DoorPulseAmplitude, CameraFeel.DoorPulseDuration, CameraImpulseAxis.Forward);
            }
            else
            {
                controller.AddCameraPulse(CameraFeel.InteractPulseAmplitude, CameraFeel.InteractPulseDuration, CameraImpulseAxis.Forward);
            }
        }

        private void OnInteractPerformed(InputAction.CallbackContext context)
        {
            Interact();
        }

        private void RefreshTarget()
        {
            IInteractable found = null;

            // While a template minigame is running (MinigameDirector, T-069) or a UI screen owns
            // input (UIScreenStack) there is no world target: no raycast, no prompt — the target
            // clears and the HUD prompt hides.
            if (!MinigameDirector.IsActive && !UIScreenRules.WorldInputBlocked)
            {
                Transform origin = RayOrigin();
                float distance = NonNegativeRange();

                RaycastHit hit;
                if (distance > 0f && Physics.Raycast(origin.position, origin.forward, out hit, distance, interactableMask.value, QueryTriggerInteraction.Collide))
                {
                    Collider hitCollider = hit.collider;
                    if (hitCollider != null)
                    {
                        found = hitCollider.GetComponentInParent<IInteractable>();
                        if (!IsAlive(found)) found = null;
                    }
                }
                // Standing INSIDE an interactable volume (e.g. the checkpoint search box around the
                // troopers): a ray that starts inside a collider never reports it, so the prompt used to
                // vanish / E did nothing right in front of the officer. Fall back to the interactable
                // volume the viewer is currently inside.
                if (found == null) found = FindInsideVolume(origin.position);
            }

            string prompt = found != null ? (found.GetPromptText() ?? "") : "";
            if (!ReferenceEquals(found, _currentTarget) || prompt != _lastPrompt)
            {
                _currentTarget = found;
                _lastPrompt = prompt;
                GameEvents.RaiseInteractionPrompt(prompt);
            }
        }

        private void ResolveAction()
        {
            if (_interactAction == null && inputActions != null)
            {
                _interactAction = inputActions.FindAction(InteractActionName, false);
            }
        }

        private Transform RayOrigin()
        {
            return viewCamera != null ? viewCamera.transform : transform;
        }

        /// <summary>The nearest alive IInteractable whose collider volume contains `point` and currently shows a prompt ("" prompt ignored). Null when none.</summary>
        private IInteractable FindInsideVolume(Vector3 point)
        {
            Collider[] overlaps;
            try
            {
                overlaps = Physics.OverlapSphere(point, 0.05f, interactableMask.value, QueryTriggerInteraction.Collide);
            }
            catch (System.Exception)
            {
                return null;
            }
            if (overlaps == null || overlaps.Length == 0) return null;
            IInteractable best = null;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < overlaps.Length; i++)
            {
                Collider c = overlaps[i];
                if (c == null) continue;
                IInteractable candidate = c.GetComponentInParent<IInteractable>();
                if (!IsAlive(candidate)) continue;
                string prompt = candidate.GetPromptText() ?? "";
                if (prompt.Length == 0) continue;
                float d = (c.bounds.center - point).sqrMagnitude;
                if (d < bestSqr)
                {
                    bestSqr = d;
                    best = candidate;
                }
            }
            return best;
        }

        private float NonNegativeRange()
        {
            return range > 0f ? range : 0f;
        }

        /// <summary>False for null and for destroyed UnityEngine.Object implementors (fake-null).</summary>
        private static bool IsAlive(IInteractable target)
        {
            if (ReferenceEquals(target, null)) return false;
            if (target is Object)
            {
                Object unityObject = (Object)target;
                return unityObject != null;
            }
            return true;
        }

        private void OnDrawGizmosSelected()
        {
            Transform origin = RayOrigin();
            float distance = NonNegativeRange();
            Gizmos.color = Color.yellow;
            Vector3 end = origin.position + origin.forward * distance;
            Gizmos.DrawLine(origin.position, end);
            Gizmos.DrawWireSphere(end, 0.05f);
        }
    }
}
