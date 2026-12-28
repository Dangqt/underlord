using Underlord.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Underlord.Gameplay
{
    /// <summary>
    /// First-person driver for a CharacterController (Milestone M1; movement feel T-076). Reads the
    /// Input System actions "Move" (Value/Vector2), "Look" (Value/Vector2) and "Sprint" (Button)
    /// from the serialized PlayerControls.inputactions asset, found by name — no generated wrapper
    /// class.
    ///
    /// Movement is acceleration-based on the ground (CharacterController.Move only, no Rigidbody):
    /// a horizontal planar velocity is eased toward wish * speed with groundAcceleration /
    /// groundDeceleration (airAcceleration while airborne) — walkSpeed 3.9 m/s, sprint x1.6.
    /// Head bob and a sprint FOV kick are view polish on the child camera transform only:
    /// localPosition (base + offset, never accumulated) and fieldOfView; pitch stays on the
    /// camera's localRotation.
    ///
    /// This component holds view state only (yaw/pitch, planar and vertical velocity, bob phase,
    /// cursor lock). It touches no gameplay state and never references GameManager. plan.html
    /// gives no numbers for walk speed or look feel, so the serialized tunables below are owned
    /// by this component (NOT BalanceConfig values).
    ///
    /// Cursor: locked and hidden while playing; Esc releases it; left click inside the game
    /// re-locks after an Esc release (relockOnClick). A release requested by UI through
    /// SetCursorLocked(false) does not re-lock on click; while the cursor is free no look/move
    /// input is read (planar velocity decelerates to rest, gravity still applies). Disabling the
    /// component releases the cursor, stops reading input and restores the camera pose and FOV.
    ///
    /// Settings (Phase 1 Settings menu -> Controls tab): reads the gameplay-side mirror
    /// GameSettingsState (published by GameSettings.Apply(), UL.Gameplay/Economy/SettingsFormat.cs):
    ///   MouseSensitivity (0.2..5, default 1) multiplies BOTH mouse-look axes on top of the serialized
    ///     mouseLookSensitivity (which is never rewritten): yaw = dx * base * mult, pitch = dy * base * mult;
    ///   InvertY negates the vertical (pitch) look input only — mouse and right stick;
    ///   Fov (60..110, default 80) is the base camera field of view; the sprint kick still adds
    ///     sprintFovKick on top and the settled-at-base "don't overwrite other FOV nudges" rule is kept.
    /// Access tab (Phase 4): AccessibilityState.CameraBob gates the head bob (false = the camera stays at its
    /// base local position; switching it off mid-bob snaps back at once via AccessibilityState.Changed).
    /// Defaults (true / published-at-boot) keep the pre-Phase-4 bob exactly.
    /// Before the first publish (HasPublished == false: EditMode tests / a scene without
    /// GameSettings.Load()) sensitivity is 1, InvertY false and the base FOV stays the camera's own
    /// serialized fieldOfView — i.e. the pre-settings behaviour. In the game GameSettings.Load() runs
    /// at AfterSceneLoad and publishes, so the base FOV becomes GameSettings.Fov (default 80; the
    /// scene camera's own 60 is only the pre-publish fallback — change the Fov default or the saved
    /// value if 60 is wanted). Subscribes GameSettingsState.Changed in OnEnable (unsubscribes in
    /// OnDisable), starts with Start() and re-applies the FOV immediately on every publish.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        private const string MoveActionName = "Move";
        private const string LookActionName = "Look";
        private const string SprintActionName = "Sprint";

        // Robustness applied in Awake when the CharacterController is still at Unity defaults.
        private const float UnityDefaultStepOffset = 0.3f;
        private const float UnityDefaultSlopeLimit = 45f;
        private const float UnityDefaultSkinWidth = 0.08f;
        private const float TunedSkinWidth = 0.03f;
        private const float SkinWidthDefaultTolerance = 0.005f;

        // Feel constants (not tunables).
        private const float MaxStepDeltaTime = 0.05f;
        private const float BobMinSpeed = 0.15f;
        private const float BobEaseRate = 6f;
        private const float TwoPi = Mathf.PI * 2f;
        private const float PhaseWrapLimit = TwoPi * 512f;

        [Header("Input")]
        [Tooltip("Assets/_Project/Settings/Input/PlayerControls.inputactions")]
        [SerializeField] private InputActionAsset inputActions;

        [Header("Look (starting guesses — not from plan/BalanceConfig)")]
        [Tooltip("Pitch is applied to this transform; yaw to the player root. Defaults to the first Camera in children.")]
        [SerializeField] private Transform cameraTransform;
        [Tooltip("Degrees of rotation per pixel of mouse delta (mouse delta is already per-frame). Multiplied by GameSettings.MouseSensitivity (default 1); this serialized base value is never rewritten.")]
        [SerializeField] private float mouseLookSensitivity = 0.12f;
        [Tooltip("Degrees per second at full right-stick deflection.")]
        [SerializeField] private float stickLookDegreesPerSecond = 140f;
        [SerializeField] private float stickLookDeadzone = 0.15f;
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;

        [Header("Move (starting guesses — not from plan/BalanceConfig)")]
        [Tooltip("Metres per second at full walk, reached after the ground acceleration ramp.")]
        [SerializeField] private float walkSpeed = 3.9f;
        [Tooltip("Speed multiplier while Sprint is held and Move has input.")]
        [SerializeField] private float sprintMultiplier = 1.6f;
        [SerializeField] private float moveDeadzone = 0.15f;
        [Tooltip("Metres per second squared while Move has input on the ground.")]
        [SerializeField] private float groundAcceleration = 38f;
        [Tooltip("Metres per second squared while there is no Move input on the ground (eases to a stop).")]
        [SerializeField] private float groundDeceleration = 30f;
        [Tooltip("Metres per second squared for horizontal velocity changes while airborne (speeding up and slowing down).")]
        [SerializeField] private float airAcceleration = 8f;
        [SerializeField] private float gravity = -20f;
        [Tooltip("Small downward velocity kept while grounded so the CharacterController stays snapped to floors.")]
        [SerializeField] private float groundedStickVelocity = -2f;

        [Header("Head bob (view polish on the camera transform)")]
        [Tooltip("Enable the head bob on the camera localPosition. Off: the camera stays at its base local position.")]
        [SerializeField] private bool headBobEnabled = true;
        [Tooltip("Bob cycles per second at walk speed.")]
        [SerializeField] private float bobFrequency = 1.8f;
        [Tooltip("Vertical bob amplitude in metres (sin of twice the phase).")]
        [SerializeField] private float bobVertical = 0.028f;
        [Tooltip("Lateral (sideways) bob amplitude in metres (sin of the phase).")]
        [SerializeField] private float bobLateral = 0.014f;

        [Header("Sprint FOV kick (view polish on the camera fieldOfView)")]
        [Tooltip("Widen the camera field of view while sprinting and moving.")]
        [SerializeField] private bool sprintFovKickEnabled = true;
        [Tooltip("Extra degrees of field of view at full sprint, eased in over fovSmooth.")]
        [SerializeField] private float sprintFovKick = 5f;
        [Tooltip("Degrees per second the field of view eases toward its target.")]
        [SerializeField] private float fovSmooth = 8f;

        [Header("Cursor")]
        [Tooltip("Left click re-locks the cursor after it was released with Esc. Never applies to SetCursorLocked(false).")]
        [SerializeField] private bool relockOnClick = true;

        private CharacterController _controller;
        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _sprintAction;
        private Camera _camera;
        private Vector3 _cameraBaseLocalPosition;
        private float _baseFieldOfView;
        private float _currentFieldOfView;
        private float _fovOffset;
        private Vector3 _planarVelocity;
        private float _bobPhase;
        private float _bobAmplitude;
        private float _yaw;
        private float _pitch;
        private float _verticalVelocity;
        private bool _cursorLocked;
        private bool _unlockedByEscape;
        private bool _missingAssetLogged;

        /// <summary>True while the cursor is locked and look/move input is being read.</summary>
        public bool CursorLocked { get { return _cursorLocked; } }

        /// <summary>CharacterController.isGrounded as of the last Move this frame.</summary>
        public bool IsGrounded { get; private set; }

        /// <summary>Horizontal velocity in m/s (always y = 0).</summary>
        public Vector3 PlanarVelocity { get { return _planarVelocity; } }

        /// <summary>Horizontal speed in m/s (magnitude of PlanarVelocity).</summary>
        public float PlanarSpeed { get { return _planarVelocity.magnitude; } }

        /// <summary>True while Sprint is held and there is Move input (the FOV kick condition).</summary>
        public bool IsSprinting { get; private set; }

        /// <summary>Head-bob phase in radians (advances only while grounded and moving).</summary>
        public float BobPhase { get { return _bobPhase; } }

        /// <summary>Head-bob blend 0..1 (eased toward 1 while grounded and moving, else toward 0).</summary>
        public float BobAmplitude { get { return _bobAmplitude; } }

        /// <summary>Camera field of view captured at Awake/OnEnable (0 when there is no separate camera transform).</summary>
        public float BaseFieldOfView { get { return _baseFieldOfView; } }

        /// <summary>Field of view currently applied to the camera (eases between base and base + sprintFovKick).</summary>
        public float CurrentFieldOfView { get { return _currentFieldOfView; } }

        /// <summary>Additive field-of-view offset in degrees (negative = zoom in) contributed by other view scripts.</summary>
        public float FovOffset { get { return _fovOffset; } }

        /// <summary>
        /// Sets the additive FOV offset (degrees) that other view scripts layer on top of the base FOV. PlayerController is
        /// the single writer of Camera.fieldOfView: MixViewmodel's minigame focus zoom sends its eased offset here instead
        /// of writing the camera itself (two writers with different rest FOVs made the view snap/zoom when sprinting).
        /// </summary>
        public void SetFovOffset(float degrees)
        {
            _fovOffset = degrees;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            ConfigureController(_controller);
            _yaw = transform.eulerAngles.y;
            if (cameraTransform == null)
            {
                Camera childCamera = GetComponentInChildren<Camera>();
                if (childCamera != null) cameraTransform = childCamera.transform;
            }
            CacheCameraBase();
            ResolveActions();
        }

        private void OnEnable()
        {
            ResolveActions();
            if (inputActions == null && !_missingAssetLogged)
            {
                _missingAssetLogged = true;
                Debug.LogWarning("PlayerController: no InputActionAsset assigned (expected PlayerControls.inputactions); player input is off.", this);
            }
            EnableAction(_moveAction);
            EnableAction(_lookAction);
            EnableAction(_sprintAction);
            _unlockedByEscape = false;
            _planarVelocity = Vector3.zero;
            _bobPhase = 0f;
            _bobAmplitude = 0f;
            IsSprinting = false;
            GameSettingsState.Changed += OnSettingsChanged;
            AccessibilityState.Changed += OnAccessibilityChanged;
            CacheCameraBase();
            ApplyCursor(true);
        }

        private void OnDisable()
        {
            GameSettingsState.Changed -= OnSettingsChanged;
            AccessibilityState.Changed -= OnAccessibilityChanged;
            DisableAction(_moveAction);
            DisableAction(_lookAction);
            DisableAction(_sprintAction);
            _unlockedByEscape = false;
            _planarVelocity = Vector3.zero;
            IsSprinting = false;
            RestoreCameraBase();
            ApplyCursor(false);
        }

        private void Start()
        {
            // Settings may have been published before OnEnable subscribed (e.g. domain reload disabled):
            // apply the current GameSettingsState (no-op when nothing was ever published).
            OnSettingsChanged();
            OnAccessibilityChanged();
        }

        /// <summary>
        /// AccessibilityState.Changed handler: Camera Bob off snaps the camera back to its base local position
        /// and clears the bob blend (UpdateCameraPolish keeps the camera at base while CameraBob is false).
        /// </summary>
        private void OnAccessibilityChanged()
        {
            if (AccessibilityState.CameraBob) return;
            _bobAmplitude = 0f;
            if (cameraTransform != null && cameraTransform != transform) cameraTransform.localPosition = _cameraBaseLocalPosition;
        }

        /// <summary>GameSettingsState.Changed handler: re-applies the base FOV (sensitivity / InvertY are read live in ReadLookDelta).</summary>
        private void OnSettingsChanged()
        {
            if (!GameSettingsState.HasPublished) return;
            ApplySettingsFov(GameSettingsRules.EffectiveBaseFov(GameSettingsState.Fov));
        }

        /// <summary>Sets the base camera FOV from the settings; while settled (no sprint kick) the camera follows at once, during a kick UpdateCameraPolish eases toward base + sprintFovKick.</summary>
        private void ApplySettingsFov(float fov)
        {
            _baseFieldOfView = fov;
            if (_camera == null) return;
            if (!IsSprinting)
            {
                _currentFieldOfView = fov;
                _camera.fieldOfView = fov + _fovOffset;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt < 0f) dt = 0f;
            if (dt > MaxStepDeltaTime) dt = MaxStepDeltaTime;

            if (UIScreenRules.WorldInputBlocked)
            {
                // A UI screen owns the cursor and input (UIScreenStack layer >= LiveOverlay): no
                // look or movement input and no Esc-unlock; planar velocity settles while gravity
                // still applies. The stack restores the cursor when the top screen closes.
                StepMovement(Vector2.zero, false, dt);
                return;
            }

            if (_cursorLocked)
            {
                if (EscapePressedThisFrame())
                {
                    _unlockedByEscape = true;
                    ApplyCursor(false);
                    return;
                }
            }
            else
            {
                if (_unlockedByEscape && relockOnClick && LeftClickPressedThisFrame())
                {
                    // Re-lock only: the click that recaptures the cursor must not also turn the camera.
                    _unlockedByEscape = false;
                    ApplyCursor(true);
                    return;
                }
                else
                {
                    // Cursor is free (UI / Esc): no look or movement input; planar velocity
                    // decelerates to rest, gravity still applies and the camera polish eases back.
                    StepMovement(Vector2.zero, false, dt);
                    return;
                }
            }

            ApplyLook(ReadLookDelta(dt));

            Vector2 moveInput = ReadMove();
            bool sprintHeld = _sprintAction != null && _sprintAction.IsPressed();
            StepMovement(moveInput, sprintHeld, dt);
        }

        /// <summary>
        /// Locks (true) or releases (false) the cursor. While released no look/move input is
        /// read. UI can call this to hand the cursor over; unlike an Esc release, a release
        /// through this method does not re-lock on left click.
        /// </summary>
        public void SetCursorLocked(bool locked)
        {
            _unlockedByEscape = false;
            ApplyCursor(locked);
        }

        // ------------------------------------------------------------------ internals

        /// <summary>
        /// Raises stepOffset / slopeLimit to the slice minimums only while they are at Unity's
        /// defaults or lower (a deliberately higher value is kept), moves skinWidth from the
        /// Unity default 0.08 to 0.03 (any other explicit value is kept) and zeroes
        /// minMoveDistance so the CharacterController does not swallow small moves.
        /// </summary>
        private static void ConfigureController(CharacterController controller)
        {
            if (controller == null) return;
            if (controller.stepOffset < UnityDefaultStepOffset) controller.stepOffset = UnityDefaultStepOffset;
            if (controller.slopeLimit < UnityDefaultSlopeLimit) controller.slopeLimit = UnityDefaultSlopeLimit;
            float skin = controller.skinWidth;
            if (skin <= 0f || Mathf.Abs(skin - UnityDefaultSkinWidth) <= SkinWidthDefaultTolerance)
            {
                controller.skinWidth = TunedSkinWidth;
            }
            controller.minMoveDistance = 0f;
        }

        private void ResolveActions()
        {
            if (inputActions == null)
            {
                _moveAction = null;
                _lookAction = null;
                _sprintAction = null;
                return;
            }
            if (_moveAction == null) _moveAction = inputActions.FindAction(MoveActionName, false);
            if (_lookAction == null) _lookAction = inputActions.FindAction(LookActionName, false);
            if (_sprintAction == null) _sprintAction = inputActions.FindAction(SprintActionName, false);
        }

        private static void EnableAction(InputAction action)
        {
            if (action != null) action.Enable();
        }

        private static void DisableAction(InputAction action)
        {
            if (action != null) action.Disable();
        }

        private Vector2 ReadMove()
        {
            if (_moveAction == null) return Vector2.zero;
            Vector2 raw = _moveAction.ReadValue<Vector2>();
            float magnitudeSquared = raw.sqrMagnitude;
            float deadzone = moveDeadzone > 0f ? moveDeadzone : 0f;
            if (magnitudeSquared <= deadzone * deadzone) return Vector2.zero;
            // Analogue stick gives 0..1; a WASD diagonal can exceed 1 — clamp to unit length.
            if (magnitudeSquared > 1f) raw = raw / Mathf.Sqrt(magnitudeSquared);
            return raw;
        }

        private Vector2 ReadLookDelta(float dt)
        {
            if (_lookAction == null) return Vector2.zero;
            Vector2 raw = _lookAction.ReadValue<Vector2>();
            if (raw.x == 0f && raw.y == 0f) return Vector2.zero;

            InputControl active = _lookAction.activeControl;
            // "Look" is bound to <Mouse>/delta and <Gamepad>/rightStick. Mouse deltas are pixels
            // per frame (scale by sensitivity); sticks are -1..1 (scale by degrees/second).
            bool fromPointer = active == null || active.device is Pointer;
            if (fromPointer)
            {
                // Settings (Controls tab): serialized mouseLookSensitivity x GameSettingsState.MouseSensitivity on
                // BOTH axes; InvertY negates the pitch (vertical) axis only. Pure rule in GameSettingsRules.ApplyLook.
                float yawDelta;
                float pitchDelta;
                GameSettingsRules.ApplyLook(mouseLookSensitivity, raw.x, raw.y, GameSettingsState.MouseSensitivity, GameSettingsState.InvertY,
                    out yawDelta, out pitchDelta);
                return new Vector2(yawDelta, pitchDelta);
            }

            float magnitudeSquared = raw.sqrMagnitude;
            float deadzone = stickLookDeadzone > 0f ? stickLookDeadzone : 0f;
            if (magnitudeSquared <= deadzone * deadzone) return Vector2.zero;
            // Sticks keep their own degrees/second rate (the mouse multiplier is mouse-only); InvertY still flips pitch.
            float stickScale = stickLookDegreesPerSecond * dt;
            return new Vector2(raw.x * stickScale, GameSettingsRules.InvertPitch(raw.y * stickScale, GameSettingsState.InvertY));
        }

        private void ApplyLook(Vector2 lookDelta)
        {
            if (lookDelta.x == 0f && lookDelta.y == 0f) return;
            _yaw += lookDelta.x;
            _pitch = Mathf.Clamp(_pitch - lookDelta.y, minPitch, maxPitch);
            // Yaw always on the upright player body; pitch only on the child camera transform
            // (rotating the CharacterController body would tilt the capsule).
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraTransform != null && cameraTransform != transform)
            {
                cameraTransform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        /// <summary>
        /// One movement step: accelerate/decelerate the planar velocity, apply vertical velocity
        /// and move the CharacterController, then refresh the camera polish.
        /// </summary>
        private void StepMovement(Vector2 moveInput, bool sprintHeld, float dt)
        {
            Vector3 wish = transform.forward * moveInput.y + transform.right * moveInput.x;
            if (wish.sqrMagnitude > 1f) wish = wish.normalized;
            bool hasInput = wish.sqrMagnitude > 0.000001f;

            bool sprinting = sprintHeld && hasInput;
            float speed = walkSpeed * (sprinting ? sprintMultiplier : 1f);
            if (speed < 0f) speed = 0f;

            Vector3 target = hasInput ? wish * speed : Vector3.zero;
            bool groundedBeforeMove = _controller != null && _controller.isGrounded;
            float rate = groundedBeforeMove
                ? (hasInput ? groundAcceleration : groundDeceleration)
                : airAcceleration;
            if (rate < 0f) rate = 0f;

            _planarVelocity = Vector3.MoveTowards(_planarVelocity, target, rate * dt);
            _planarVelocity.y = 0f;
            IsSprinting = sprinting;

            UpdateVerticalVelocity(dt, groundedBeforeMove);
            if (_controller != null)
            {
                _controller.Move((_planarVelocity + Vector3.up * _verticalVelocity) * dt);
                IsGrounded = _controller.isGrounded;
            }
            else
            {
                IsGrounded = false;
            }

            UpdateCameraPolish(dt);
        }

        private void UpdateVerticalVelocity(float dt, bool grounded)
        {
            if (grounded && _verticalVelocity < 0f) _verticalVelocity = groundedStickVelocity;
            else _verticalVelocity += gravity * dt;
        }

        private void CacheCameraBase()
        {
            _camera = null;
            _cameraBaseLocalPosition = Vector3.zero;
            _baseFieldOfView = 0f;
            _currentFieldOfView = 0f;
            if (cameraTransform == null || cameraTransform == transform) return;

            _cameraBaseLocalPosition = cameraTransform.localPosition;
            _camera = cameraTransform.GetComponent<Camera>();
            if (_camera == null) _camera = cameraTransform.GetComponentInChildren<Camera>();
            if (_camera != null)
            {
                // Base FOV: GameSettings.Fov once GameSettings published (Load runs at AfterSceneLoad); before
                // that (EditMode tests / no settings loaded) the camera's own serialized fieldOfView is kept.
                if (GameSettingsState.HasPublished)
                {
                    _baseFieldOfView = GameSettingsRules.EffectiveBaseFov(GameSettingsState.Fov);
                    _camera.fieldOfView = _baseFieldOfView;
                }
                else
                {
                    _baseFieldOfView = _camera.fieldOfView;
                }
                _currentFieldOfView = _baseFieldOfView;
            }
        }

        private void RestoreCameraBase()
        {
            _bobPhase = 0f;
            _bobAmplitude = 0f;
            if (cameraTransform != null && cameraTransform != transform)
            {
                cameraTransform.localPosition = _cameraBaseLocalPosition;
            }
            _fovOffset = 0f;
            if (_camera != null)
            {
                _currentFieldOfView = _baseFieldOfView;
                _camera.fieldOfView = _baseFieldOfView;
            }
        }

        /// <summary>
        /// Head bob on the camera localPosition (always base + offset, never accumulated) and
        /// the sprint FOV kick on the camera fieldOfView. No gameplay state.
        /// </summary>
        private void UpdateCameraPolish(float dt)
        {
            if (cameraTransform == null || cameraTransform == transform) return;

            float planarSpeed = _planarVelocity.magnitude;
            bool bobAllowed = headBobEnabled && AccessibilityState.CameraBob;   // Access tab: Camera Bob off = no head bob
            bool bobMoving = bobAllowed && IsGrounded && planarSpeed > BobMinSpeed;
            if (bobMoving)
            {
                float reference = walkSpeed > 0.0001f ? walkSpeed : 1f;
                float frequency = bobFrequency > 0f ? bobFrequency : 0f;
                _bobPhase += dt * TwoPi * frequency * Mathf.Clamp01(planarSpeed / reference);
                if (_bobPhase >= PhaseWrapLimit) _bobPhase -= PhaseWrapLimit;
            }

            _bobAmplitude = Mathf.MoveTowards(_bobAmplitude, bobMoving ? 1f : 0f, dt * BobEaseRate);
            _bobAmplitude = Mathf.Clamp01(_bobAmplitude);

            Vector3 offset = Vector3.zero;
            if (bobAllowed && _bobAmplitude > 0f)
            {
                float vertical = Mathf.Sin(_bobPhase * 2f) * bobVertical * _bobAmplitude;
                float lateral = Mathf.Sin(_bobPhase) * bobLateral * _bobAmplitude;
                offset = Vector3.up * vertical + transform.right * lateral;
            }
            cameraTransform.localPosition = _cameraBaseLocalPosition + offset;

            if (_camera != null)
            {
                // PlayerController is the single writer of Camera.fieldOfView. The sprint kick eases between base and
                // base + sprintFovKick; other view scripts (MixViewmodel's minigame focus zoom) contribute an additive
                // FovOffset instead of writing the camera themselves. Before this, MixViewmodel forced the camera to its
                // own captured rest FOV (60) every frame while this script kept base 80: the camera sat at 60 and snapped
                // to 80..85 the moment a sprint kick made this script write again (the "camera zoom when sprinting").
                float targetFov = _baseFieldOfView + (sprintFovKickEnabled && IsSprinting ? sprintFovKick : 0f);
                float smooth = fovSmooth > 0f ? fovSmooth : 0f;
                _currentFieldOfView = smooth > 0f ? Mathf.MoveTowards(_currentFieldOfView, targetFov, smooth * dt) : targetFov;
                float applied = _currentFieldOfView + _fovOffset;
                if (_camera.fieldOfView != applied) _camera.fieldOfView = applied;
            }
        }

        private void ApplyCursor(bool locked)
        {
            _cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private static bool EscapePressedThisFrame()
        {
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
        }

        private static bool LeftClickPressedThisFrame()
        {
            Mouse mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame;
        }
    }
}
