using System;
using System.Collections.Generic;
using Underlord.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Underlord.Gameplay
{
    /// <summary>
    /// View-only driver for the first-person pour/shake viewmodel (docs/art/minigames.md §1-§6).
    /// Every Update it maps MixStation's read-only state to motion; it never changes gameplay state:
    ///
    ///   bottleRoot   z-axis pour tilt 0..55 deg from PourTilt01 (pourTiltAxis/pourTiltDegrees);
    ///                rises into frame / lowers with a 0.15 s blend (hiddenOffset, Y clamped to at
    ///                most MixBottleRig.MinHiddenOffsetY = -0.95 m so the lowered bottle is below
    ///                the view at FOV 60-110) while the minigame window is open and drops after
    ///                1.2 s in Ready; shake burst on ShakeLocked: 0.35 s, +/-0.04 m vertical,
    ///                +/-10 deg roll at 3.5 Hz.
    ///                VISIBILITY (live gate fix): the bottle is SHOWN only while the window is open
    ///                or still sliding (shown = windowOpen || _window01 > 0.0001). When that turns
    ///                false (station Empty / not at the still → never opened, or after the Ready
    ///                hold) the bottle is hidden completely: the runtime rig root is SetActive(false),
    ///                every bottle renderer (runtime or wired) gets enabled = false, and qualityLight
    ///                (BottleQualityLight or wired) gets enabled = false — so nothing shows at the
    ///                motel spawn or behind a pause menu, and no stray light lights the player's
    ///                surroundings. Shown again (root/renderers/light enabled) the moment the window
    ///                target opens; a wired bottleRoot only has its renderers toggled (its GameObject
    ///                is never deactivated or destroyed). OnDisable hides it too.
    ///                RUNTIME FALLBACK RIG (spec in MixBottleRig): the scene wires no bottleRoot, so
    ///                when bottleRoot is null at capture time (Awake / first OnEnable / first Update)
    ///                EnsureRuntimeBottleRig builds a low-poly first-person bottle as a child of this
    ///                viewmodel's own transform (camera space — the same parent the wired root would
    ///                use): BottleRoot at (0.30, -0.26, 0.58) rotated (0, -18, 8), pivot at the base;
    ///                Bottle_Body / _Shoulder / _Neck (cylinders, dark green-brown glass), _Cap (dark),
    ///                _Liquid (amber inner cylinder), _Label (cream cube on the camera-facing side),
    ///                _Glow (warm sphere beside the liquid, shown for Solid / Perfect), plus
    ///                BottleQualityLight (Point, range 0.9, intensity 0.8, shadows None) assigned to
    ///                qualityLight when none is wired. Primitives come from GameObject.CreatePrimitive
    ///                with their colliders disabled + destroyed, layer = cameraRoot's layer,
    ///                shadowCastingMode Off, receiveShadows false. Five shared URP Lit materials
    ///                (Standard / Sprites/Default fallbacks) are created once, _EMISSION enabled so
    ///                the tier _EmissionColor shows, the glass body best-effort transparent; they are
    ///                destroyed in OnDestroy and the rig root with them. qualityRenderers is set to
    ///                the created renderers so the tier tint needs no child scan. A wired bottleRoot
    ///                is never touched (nothing is built or destroyed).
    ///   fillRoot     localScale.y and localPosition along fillRiseAxis = PourFill01 (0..1)
    ///   streamRoot   active while MixStation.Pouring
    ///   capRoot      active while Shaking or Ready ("cap on")
    ///   leftHandRoot active while the minigame window is open
    ///   cameraRoot   optional FOV nudge restingFov (60) -> focusFov (52) over 0.2 s while the
    ///                minigame window is open (BaseLoaded / Adding / Shaking / first 1.2 s of Ready)
    ///   audioSource  optional: pourLoop plays while Pouring with pitch steps per 25% fill and a
    ///                ~10% pitch down at the glass-full beat; shakeClip one-shot on ShakeLocked
    ///                with pitch 1.0 / 0.95 / 0.82 (Perfect / Good / Miss). Null clips = silent.
    ///
    /// Tactile polish (visual only — no gameplay state; pure math in MixFeel, unscaled flash clock):
    ///   quality tier  once the station is Ready with a ShakeResult, the bottle is tinted by the
    ///                 locked tier via MaterialPropertyBlock (never a material instance): Flat 0.8 =
    ///                 dull amber-grey + dimmer, Solid 1.0 = cream, Perfect 1.2 = warm gold + glow
    ///                 (_BaseColor / _Color / _EmissionColor). Renderers come from qualityRenderers
    ///                 when wired, else every Renderer under bottleRoot (resolved once). The block is
    ///                 cleared (SetPropertyBlock(null)) whenever the bottle is no longer a locked
    ///                 Ready batch (reset / collected / new base / OnDisable).
    ///   quality light optional qualityLight: colour = base blended toward the tier colour, intensity
    ///                 = base * MixFeel.TierLightScale(tier, lock pulse) (Flat dim, Solid +pulse,
    ///                 Perfect strong glow pulse); base colour/intensity restored on clear.
    ///   pour sway     while pouring, the bottle bobs (4 mm, 2.2 Hz) and sways (+/-1.4 deg, 1.7 Hz)
    ///                 with an eased sway amount (MixFeel.EaseOutToward, half-life 0.16 s) so the
    ///                 release settles instead of snapping; added on top of the pour tilt / burst.
    ///   lock flash    ShakeLocked starts an unscaled flash pulse (MixFeel.Flash01, 0.45 / 0.34 / 0.42 s
    ///                 for Perfect / Good / Miss) exposed as LockFlash01 for the HUD/light pulse.
    ///
    /// VFX hooks (Frankie's Underlord.Gameplay.VfxSpawner — one-shot Play / looping Attach; both are
    /// no-ops when Resources/VFX/<name> is missing, and VfxSpawner itself is null-safe):
    ///   pour splash   rising edge of MixStation.Pouring -> VfxSpawner.Play("VFX_PourSplash", pour point
    ///                 world position) ONCE per pour (not every frame): the pour point is streamRoot.position
    ///                 when wired, else bottleRoot.position, else this transform + forward * 0.45 m.
    ///   still steam   rising edge of the minigame window (state BaseLoaded / Adding / Shaking / first
    ///                 readyHoldSeconds of Ready) -> VfxSpawner.Attach("VFX_StillSteam", station.transform,
    ///                 (0, 1.45, 0), 1, stillSteamLifetimeSeconds) ONCE per window, only when station != null.
    ///                 The attach lifetime is stillSteamLifetimeSeconds (serialized, default 15 s = a normal
    ///                 pour + shake round + margin) so the looping steam ends on its own when the window
    ///                 closes; lifetime 0 would leave it on the station until the station is destroyed.
    ///
    /// Handheld sway (AAA polish, view only; pure math in MixHandheldSway):
    ///   idle breathing   bottleRoot bobs +/- IdleBobMeters (0.5 cm) at 0.27 Hz, drifts +/- 0.2 cm
    ///                    laterally at half that frequency and rolls +/- 0.4 deg, all scaled by planar
    ///                    speed (1.0 idle, 1.35 walking, up to 1.6 sprinting; read from PlayerController).
    ///   inertia lag      the camera's yaw / pitch change per frame (cameraRoot.eulerAngles) pulls a
    ///                    smoothed (7 Hz) lag: lateral = -yawRate * 0.00025 m/(deg/s), vertical =
    ///                    +pitchRate * 0.00025 m/(deg/s), clamped +/- 1 cm per axis, plus roll up to
    ///                    0.5 deg with the lateral lag. Composed onto the captured bottleRoot base pose
    ///                    (added to localPosition / appended to localRotation) — pour tilt, shake burst,
    ///                    hidden slide, fill, stream/cap/hand toggles, FOV offset and VFX hooks untouched.
    ///   clock            accumulated scaled Time.deltaTime (freezes at Time.timeScale 0), so it pauses
    ///                    with the game. AccessibilityState.CameraBob off = zero sway, lag / clock reset
    ///                    and the bottle snaps back to its base pose (no camera-motion sway). No per-frame
    ///                    allocations; never touches MixCalculator or the station logic.
    ///
    /// Null-safe: every reference is optional and skipped when missing; with no station the
    /// viewmodel behaves as if the station were Empty. Station events are subscribed in
    /// OnEnable / unsubscribed in OnDisable, and synced again on each Update so a station
    /// assigned or swapped after enable (or cleared / destroyed) still works.
    /// </summary>
    public sealed class MixViewmodel : MonoBehaviour
    {
        [Header("References (all optional — missing refs are skipped)")]
        [Tooltip("The MixStation this viewmodel follows.")]
        [SerializeField] private MixStation station;
        [SerializeField] private Transform bottleRoot;
        [SerializeField] private Transform capRoot;
        [SerializeField] private Transform streamRoot;
        [SerializeField] private Transform fillRoot;
        [SerializeField] private Transform leftHandRoot;
        [Tooltip("Player camera; only its fieldOfView is nudged while the minigame window is open.")]
        [SerializeField] private Camera cameraRoot;

        [Header("Quality feedback (optional; all null = skipped)")]
        [Tooltip("Renderers tinted by the locked quality tier via MaterialPropertyBlock (no material instances). Empty = every Renderer under bottleRoot, resolved once.")]
        [SerializeField] private Renderer[] qualityRenderers;
        [Tooltip("Optional light tinted / pulsed by the quality tier and the lock flash. Null = skipped.")]
        [SerializeField] private Light qualityLight;

        [Header("Audio (optional; clips null = silent)")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip pourLoop;
        [SerializeField] private AudioClip shakeClip;

        [Header("Pour motion")]
        [Tooltip("Axis the bottle tilts around (local). z = roll; flip pourTiltDegrees to tilt the other way.")]
        [SerializeField] private Vector3 pourTiltAxis = new Vector3(0f, 0f, 1f);
        [Tooltip("Bottle tilt at PourTilt01 = 1, in degrees (docs/art/minigames.md: 0 -> 55).")]
        [SerializeField] private float pourTiltDegrees = PourTiming.DefaultMaxTiltDegrees;
        [SerializeField] private Vector3 fillRiseAxis = new Vector3(0f, 1f, 0f);
        [Tooltip("Meters the liquid surface travels along fillRiseAxis from fill 0 to fill 1 (art tunable).")]
        [SerializeField] private float fillRiseMeters = 0.06f;

        [Header("Minigame framing")]
        [Tooltip("Local offset applied to bottleRoot as the window closes (1 - window01). The Y drop is clamped to at most MixBottleRig.MinHiddenOffsetY (-0.95 m) so the bottle leaves the view at FOV 60-110; the renderers + quality light are switched off once the slide completes (window01 <= 0.0001 and the window is closed).")]
        [SerializeField] private Vector3 hiddenOffset = new Vector3(0f, -0.95f, 0f);
        [Tooltip("Seconds to rise into / lower out of frame (docs: 0.15 s rise).")]
        [SerializeField] private float riseSeconds = 0.15f;
        [Tooltip("Seconds the viewmodel stays up once Ready before lowering (docs: 1.2 s).")]
        [SerializeField] private float readyHoldSeconds = 1.2f;
        [Tooltip("FOV used when cameraRoot has no meaningful resting value (cameraRoot null).")]
        [SerializeField] private float restingFov = 60f;
        [Tooltip("FOV while the minigame window is open (docs: 60 -> 52).")]
        [SerializeField] private float focusFov = 52f;
        [SerializeField] private float fovBlendSeconds = 0.2f;

        [Header("VFX (VfxSpawner; missing Resources/VFX prefabs are silent no-ops)")]
        [Tooltip("Seconds the VFX_StillSteam attach lives after the minigame window opens (one attach per window; 0 = until the station is destroyed).")]
        [SerializeField] private float stillSteamLifetimeSeconds = 15f;

        [Header("Handheld sway (view only; CameraBob off = zero sway, snaps to base)")]
        [Tooltip("Idle breathing bob amplitude in metres at the bottle root (0.005 = +/-0.5 cm), scaled by planar speed (1.0 idle, 1.35 walk, up to 1.6 sprint).")]
        [SerializeField] private float swayIdleBobMeters = MixHandheldSway.IdleBobMeters;
        [Tooltip("Idle breathing frequency in Hz (breathing ~0.27 Hz).")]
        [SerializeField] private float swayIdleHz = MixHandheldSway.IdleBobHz;
        [Tooltip("Idle roll amplitude in degrees (0.4 deg).")]
        [SerializeField] private float swayIdleRollDegrees = MixHandheldSway.IdleRollDegrees;
        [Tooltip("Idle lateral drift amplitude in metres (0.2 cm at half the breathing frequency).")]
        [SerializeField] private float swayIdleLateralMeters = MixHandheldSway.IdleLateralMeters;
        [Tooltip("Maximum lateral / vertical inertia lag in metres (0.01 = 1 cm).")]
        [SerializeField] private float swayMaxInertiaMeters = MixHandheldSway.MaxInertiaMeters;
        [Tooltip("Smoothing frequency of the inertia lag in Hz (6-8 Hz).")]
        [SerializeField] private float swaySmoothingHz = MixHandheldSway.InertiaSmoothingHz;

        [Header("Shake burst (on ShakeLocked)")]
        [SerializeField] private float shakeBurstSeconds = 0.35f;
        [SerializeField] private float shakeBurstAmplitude = 0.04f;
        [SerializeField] private float shakeBurstRollDegrees = 10f;
        [SerializeField] private float shakeBurstFrequencyHz = 3.5f;

        [Header("Audio pitch rules (docs/art/minigames.md §5-§6; starting values)")]
        [SerializeField] private float pourBasePitch = 1f;
        [Tooltip("Pitch added per 25% fill pip (0.25 / 0.5 / 0.75).")]
        [SerializeField] private float pourPipPitchStep = 0.05f;
        [Tooltip("Pitch multiplier (~10% down) at the glass-full beat.")]
        [SerializeField] private float pourFullPitch = 0.9f;
        [SerializeField] private float pourFullPitchHoldSeconds = 0.12f;
        [SerializeField] private float shakePitchPerfect = 1f;
        [SerializeField] private float shakePitchGood = 0.95f;
        [SerializeField] private float shakePitchMiss = 0.82f;

        private bool _captured;
        private Vector3 _bottleBasePos;
        private Quaternion _bottleBaseRot;
        private Vector3 _fillBasePos;
        private Vector3 _fillBaseScale;
        private float _restFov = 60f;
        private PlayerController _playerController;
        private float _window01;
        private float _fov01;
        private float _shakeBurstStart;
        private bool _shakeBurstActive;
        private bool _streamOn;
        private bool _capOn;
        private bool _handOn;
        private bool _activeApplied;
        private bool _pourLoopPlaying;
        private float _pourPitchDropUntil;
        private MixStation _subscribedStation;

        // VFX hooks (view only; rising-edge latches so Play / Attach fire once per pour / window)
        public const string PourSplashVfxName = "VFX_PourSplash";
        public const string StillSteamVfxName = "VFX_StillSteam";
        public const float StillSteamHeight = 1.45f;
        private static readonly Vector3 StillSteamLocalOffset = new Vector3(0f, StillSteamHeight, 0f);
        private bool _pourSplashLatched;
        private bool _stillSteamLatched;

        // tactile polish state (view only)
        private Renderer[] _tintRenderers;
        private bool _tintResolved;
        private MaterialPropertyBlock _tintBlock;
        private int _appliedTier = -1;          // -1 = no tint (cleared), else (int)MixTier
        private int _tintedCount;
        private float _lockFlashStart;
        private bool _lockFlashActive;
        private ShakeStamp _lockStamp = ShakeStamp.None;
        private float _flash01;
        private float _sway01;
        private float _swayTime;
        private bool _lightCaptured;
        private float _lightBaseIntensity = 1f;
        private Color _lightBaseColor = Color.white;

        // handheld sway state (view only; pure math in MixHandheldSway)
        private float _swayClock;
        private MixHandheldSway.HandheldLag _swayLag;
        private float _swayYaw;
        private float _swayPitch;
        private bool _swayHasAngles;
        private float _swayLateral;
        private float _swayVertical;
        private float _swayRoll;
        private float _swaySpeedScale = 1f;

        // runtime fallback bottle rig (built only when no bottleRoot is wired; owned + destroyed by this component)
        private bool _runtimeRigBuilt;
        private GameObject _runtimeRigRoot;
        private Material[] _runtimeMaterials;
        private GameObject _rigGlow;
        private Transform _rigLiquid;
        private bool _runtimeOwnedRendererList;
        private bool _runtimeOwnedLight;
        private bool _bottleVisibilityApplied;
        private bool _bottleVisible;

        private void Awake()
        {
            CaptureBasePose();
        }

        private void OnEnable()
        {
            if (!_captured) CaptureBasePose();
            SyncStationSubscription();
        }

        private void OnDisable()
        {
            UnsubscribeStation();
            StopPourLoop();
            if (_playerController != null) _playerController.SetFovOffset(0f);
            // never leave a tinted bottle / lit halo behind when the viewmodel is switched off
            ApplyBottleTier(-1);
            RestoreQualityLightBase();
            _lockFlashActive = false;
            _flash01 = 0f;
            _sway01 = 0f;
            _swayTime = 0f;
            ResetHandheldSway();
            ApplyBottleVisibility(false);
            _pourSplashLatched = false;
            _stillSteamLatched = false;
        }

        private void OnDestroy()
        {
            ReleaseRuntimeBottleRig();
        }

        private void Update()
        {
            if (!_captured) CaptureBasePose();
            // Subscribes on the first Update when the station was assigned after OnEnable
            // (or re-subscribes when the reference changes / unsubscribes when it is cleared).
            SyncStationSubscription();
            float dt = Time.deltaTime;

            bool hasStation = station != null;
            MixStationState state = hasStation ? station.State : MixStationState.Empty;
            float tilt01 = hasStation ? station.PourTilt01 : 0f;
            float fill01 = hasStation ? station.PourFill01 : 0f;
            bool pouring = hasStation && station.Pouring;
            float stampAge = hasStation ? station.StampAge : 0f;

            // ---- tactile polish (visual only): unscaled lock flash, quality tier tint, eased pour sway/bob
            float unscaledNow = Time.unscaledTime;
            float flashElapsed = unscaledNow - _lockFlashStart;
            if (_lockFlashActive && (flashElapsed < 0f || flashElapsed >= MixFeel.FlashSeconds(_lockStamp)))
            {
                _lockFlashActive = false;
            }
            _flash01 = _lockFlashActive ? MixFeel.Flash01(flashElapsed, MixFeel.FlashSeconds(_lockStamp)) : 0f;

            int wantedTier = (hasStation && state == MixStationState.Ready && station.ShakeResult != ShakeStamp.None)
                ? (int)MixFeel.TierForStamp(station.ShakeResult)
                : -1;
            if (wantedTier != _appliedTier) ApplyBottleTier(wantedTier);
            if (qualityLight != null) ApplyQualityLight(wantedTier < 0 ? (MixTier)(-1) : (MixTier)wantedTier, _flash01);

            _sway01 = MixFeel.EaseOutToward(_sway01, pouring ? 1f : 0f, dt, MixFeel.SwayHalfLifeSeconds);
            if (_sway01 > 0.0005f) _swayTime += dt;
            else { _sway01 = 0f; _swayTime = 0f; }
            float swayDegrees = MixFeel.SwayDegrees(_swayTime, _sway01);
            float pourBob = MixFeel.BobOffset(_swayTime, _sway01);

            bool windowOpen = state == MixStationState.BaseLoaded
                || state == MixStationState.Adding
                || state == MixStationState.Shaking
                || (state == MixStationState.Ready && stampAge < readyHoldSeconds);
            _window01 = Mathf.MoveTowards(_window01, windowOpen ? 1f : 0f, dt / Mathf.Max(0.0001f, riseSeconds));
            // Live gate fix: hide the bottle completely when the window is closed and the lower slide
            // has finished (shown while the window target is open or while still sliding out / in).
            // Renderers + quality light off, runtime rig root inactive -> nothing at the spawn / under
            // a pause menu, no stray light. Re-enabled the frame the window opens (it then rises in).
            ApplyBottleVisibility(windowOpen || _window01 > 0.0001f);

            // ---- VFX hooks (one-shot on the rising edges only; VfxSpawner no-ops when the prefab is absent)
            UpdateVfxHooks(pouring, windowOpen);

            // Optional camera FOV nudge toward the still while the minigame window is open. The PlayerController owns
            // Camera.fieldOfView (single writer): send the eased zoom as an additive relative offset (focusFov - restingFov,
            // e.g. 52 - 60 = -8 deg) so the base FOV (settings, default 80) and the sprint kick combine with it instead of
            // being overwritten. Only when there is no PlayerController (bare scene / unit tests) write the camera directly.
            _fov01 = Mathf.MoveTowards(_fov01, windowOpen ? 1f : 0f, dt / Mathf.Max(0.0001f, fovBlendSeconds));
            if (cameraRoot != null)
            {
                if (_playerController == null) _playerController = cameraRoot.GetComponentInParent<PlayerController>();
                if (_playerController != null)
                {
                    _playerController.SetFovOffset((focusFov - restingFov) * _fov01);
                }
                else
                {
                    cameraRoot.fieldOfView = _restFov + (focusFov - _restFov) * _fov01;
                }
            }

            // 0.35 s shake burst after a lock: +/-0.04 m vertical, +/-10 deg roll at ~3.5 Hz.
            float burstOffsetY = 0f;
            float burstRoll = 0f;
            if (_shakeBurstActive)
            {
                float t = Time.time - _shakeBurstStart;
                if (t < 0f || t >= shakeBurstSeconds)
                {
                    _shakeBurstActive = false;
                }
                else
                {
                    float wave = MixFeel.ShakeBurstWave(t, shakeBurstFrequencyHz);
                    burstOffsetY = shakeBurstAmplitude * wave;
                    burstRoll = shakeBurstRollDegrees * wave;
                }
            }

            // handheld sway (idle breathing + camera inertia lag; zero and snapped to base when CameraBob is off)
            UpdateHandheldSway(dt);

            if (bottleRoot != null)
            {
                float tiltDegrees = pourTiltDegrees * PourTiming.Clamp01(tilt01);
                Vector3 handheldOffset = new Vector3(_swayLateral, _swayVertical, 0f);
                bottleRoot.localPosition = _bottleBasePos + EffectiveHiddenOffset() * (1f - _window01) + Vector3.up * (burstOffsetY + pourBob) + handheldOffset;
                bottleRoot.localRotation = _bottleBaseRot
                    * Quaternion.Euler(pourTiltAxis * tiltDegrees)
                    * Quaternion.Euler(0f, 0f, burstRoll + swayDegrees + _swayRoll);
            }

            if (fillRoot != null)
            {
                float fill = PourTiming.Clamp01(fill01);
                fillRoot.localScale = new Vector3(_fillBaseScale.x, _fillBaseScale.y * fill, _fillBaseScale.z);
                fillRoot.localPosition = _fillBasePos + fillRiseAxis * (fillRiseMeters * fill);
            }

            SetActive(streamRoot, ref _streamOn, pouring);
            SetActive(capRoot, ref _capOn, state == MixStationState.Shaking || state == MixStationState.Ready);
            SetActive(leftHandRoot, ref _handOn, _window01 > 0f);
            _activeApplied = true;

            UpdatePourAudio(pouring, fill01);
        }

        // ------------------------------------------------------------------ read-outs (tactile polish)

        /// <summary>Tier of the bottle currently tinted in Ready (Flat / Solid / Perfect); Flat when no tint is applied.</summary>
        public MixTier QualityTier { get { return _appliedTier < 0 ? MixTier.Flat : (MixTier)_appliedTier; } }

        /// <summary>Signed applied tier: -1 = no tint (not Ready / no lock / cleared), else (int)MixTier.</summary>
        public int AppliedTier { get { return _appliedTier; } }

        /// <summary>True while the bottle carries the tier tint and at least one renderer accepted the property block.</summary>
        public bool HasQualityTint { get { return _appliedTier >= 0 && _tintedCount > 0; } }

        /// <summary>Renderers tinted by the last ApplyBottleTier (0 when cleared or none found).</summary>
        public int TintedRendererCount { get { return _tintedCount; } }

        /// <summary>ShakeStamp whose lock flash is running right now (None when idle).</summary>
        public ShakeStamp LockFlashStamp { get { return _lockFlashActive ? _lockStamp : ShakeStamp.None; } }

        /// <summary>Decaying 0..1 lock flash (MixFeel.Flash01 on unscaled time; 0 when idle).</summary>
        public float LockFlash01 { get { return _flash01; } }

        /// <summary>Eased pour sway amount 0..1 (rises while Pouring, exponential ease-out to rest on release).</summary>
        public float Sway01 { get { return _sway01; } }

        /// <summary>Current pour sway roll added to the bottle (degrees, MixFeel.SwayDegrees).</summary>
        public float SwayDegrees { get { return MixFeel.SwayDegrees(_swayTime, _sway01); } }

        /// <summary>Current pour bob added to the bottle (metres, MixFeel.BobOffset).</summary>
        public float BobMeters { get { return MixFeel.BobOffset(_swayTime, _sway01); } }

        // ------------------------------------------------------------------ handheld sway read-outs (view only)

        /// <summary>Lateral handheld sway offset added to bottleRoot.localPosition.x this frame, metres (idle drift + inertia lag).</summary>
        public float SwayLateralMeters { get { return _swayLateral; } }

        /// <summary>Vertical handheld sway offset added to bottleRoot.localPosition.y this frame, metres (breathing bob + inertia lag).</summary>
        public float SwayVerticalMeters { get { return _swayVertical; } }

        /// <summary>Roll added to the bottle rotation this frame, degrees (idle roll + inertia roll).</summary>
        public float SwayRollDegrees { get { return _swayRoll; } }

        /// <summary>Accumulated scaled time driving the idle sway, seconds (freezes at timeScale 0; reset by OnDisable / CameraBob off).</summary>
        public float SwayClock { get { return _swayClock; } }

        /// <summary>Inertia lag vector (X lateral, Y vertical) in metres, each axis clamped to +/- swayMaxInertiaMeters.</summary>
        public MixHandheldSway.HandheldLag SwayLag { get { return _swayLag; } }

        /// <summary>Idle sway strength from planar speed this frame (1.0 idle, 1.35 walk, up to 1.6 sprint).</summary>
        public float SwaySpeedScale { get { return _swaySpeedScale; } }

        // ------------------------------------------------------------------ runtime rig read-outs

        /// <summary>The bottle root in use: the wired serialized root, or the runtime-built rig root (null before capture / after destroy).</summary>
        public Transform BottleRootNode { get { return bottleRoot; } }

        /// <summary>True when this component built (and owns) the runtime fallback bottle rig because no bottleRoot was wired.</summary>
        public bool UsesRuntimeRig { get { return _runtimeRigBuilt; } }

        /// <summary>True while the bottle is shown (window open or still sliding out/in): rig root active, renderers enabled, quality light enabled.</summary>
        public bool BottleVisible { get { return _bottleVisible; } }

        /// <summary>Serialized hiddenOffset with the Y drop clamped to at most MixBottleRig.MinHiddenOffsetY (-0.95 m).</summary>
        public float EffectiveHiddenDropY { get { return hiddenOffset.y <= MixBottleRig.MinHiddenOffsetY ? hiddenOffset.y : MixBottleRig.MinHiddenOffsetY; } }

        /// <summary>The quality light in use (wired, or the runtime rig's BottleQualityLight).</summary>
        public Light QualityLightNode { get { return qualityLight; } }

        /// <summary>Renderers the tier tint applies to (wired list, the runtime rig's part renderers, or the bottleRoot scan once resolved).</summary>
        public Renderer[] QualityRenderers { get { return qualityRenderers != null && qualityRenderers.Length > 0 ? qualityRenderers : ResolveQualityRenderers(); } }

        /// <summary>Runtime glow sphere of the fallback rig (Bottle_Glow; null when a wired root is used). Active only for Solid / Perfect tiers.</summary>
        public Transform RuntimeGlowNode { get { return _rigGlow != null ? _rigGlow.transform : null; } }

        /// <summary>Number of runtime-created materials owned by the fallback rig (0 when a wired root is used).</summary>
        public int RuntimeMaterialCount { get { return _runtimeMaterials != null ? _runtimeMaterials.Length : 0; } }

        /// <summary>Runtime-created material of the fallback rig by key ("glass" / "cap" / "liquid" / "label" / "glow"); null when not created.</summary>
        public Material RuntimeRigMaterial(string key)
        {
            if (_runtimeMaterials == null || string.IsNullOrEmpty(key)) return null;
            string wanted = MixBottleRig.MaterialPrefix + key;
            for (int i = 0; i < _runtimeMaterials.Length; i++)
            {
                Material m = _runtimeMaterials[i];
                if (m != null && m.name == wanted) return m;
            }
            return null;
        }

        // ------------------------------------------------------------------ handheld sway (view only)

        /// <summary>Clears the handheld sway state so the next frame starts from the captured base pose.</summary>
        private void ResetHandheldSway()
        {
            _swayClock = 0f;
            _swayLag = default(MixHandheldSway.HandheldLag);
            _swayYaw = 0f;
            _swayPitch = 0f;
            _swayHasAngles = false;
            _swayLateral = 0f;
            _swayVertical = 0f;
            _swayRoll = 0f;
            _swaySpeedScale = 1f;
        }

        /// <summary>
        /// Idle breathing + camera inertia lag for the bottle root (pure math in MixHandheldSway).
        /// AccessibilityState.CameraBob off = no sway at all (lag / clock reset, offsets zeroed ->
        /// the bottle sits on its captured base pose). Scaled dt only: freezes at Time.timeScale 0.
        /// Reads PlayerController.PlanarSpeed / IsSprinting when available for the walk sway scale.
        /// </summary>
        private void UpdateHandheldSway(float dt)
        {
            if (!AccessibilityState.CameraBob)
            {
                if (_swayLateral != 0f || _swayVertical != 0f || _swayRoll != 0f || _swayClock != 0f
                    || _swayLag.X != 0f || _swayLag.Y != 0f || _swayHasAngles)
                {
                    ResetHandheldSway();
                }
                return;
            }
            if (float.IsNaN(dt) || dt < 0f) dt = 0f;
            _swayClock += dt;

            float speedScale = 1f;
            if (_playerController != null)
            {
                speedScale = MixHandheldSway.SpeedSwayScale(_playerController.PlanarSpeed, _playerController.IsSprinting);
            }
            _swaySpeedScale = speedScale;

            float yawDelta = 0f;
            float pitchDelta = 0f;
            Transform cam = cameraRoot != null ? cameraRoot.transform : null;
            if (cam != null)
            {
                Vector3 euler = cam.eulerAngles;
                if (_swayHasAngles)
                {
                    yawDelta = Mathf.DeltaAngle(_swayYaw, euler.y);
                    pitchDelta = Mathf.DeltaAngle(_swayPitch, euler.x);
                }
                _swayYaw = euler.y;
                _swayPitch = euler.x;
                _swayHasAngles = true;
            }
            else
            {
                _swayHasAngles = false;
            }

            _swayLag = MixHandheldSway.StepInertia(_swayLag, yawDelta, pitchDelta, dt, swayMaxInertiaMeters, swaySmoothingHz);
            float idleX = MixHandheldSway.IdleDriftX(_swayClock, speedScale, swayIdleLateralMeters, swayIdleHz);
            float idleY = MixHandheldSway.IdleBobY(_swayClock, speedScale, swayIdleBobMeters, swayIdleHz);
            float idleRoll = MixHandheldSway.IdleRoll(_swayClock, speedScale, swayIdleRollDegrees, swayIdleHz);
            _swayLateral = idleX + _swayLag.X;
            _swayVertical = idleY + _swayLag.Y;
            _swayRoll = idleRoll + MixHandheldSway.InertiaRoll(_swayLag.X, swayMaxInertiaMeters);
        }

        // ------------------------------------------------------------------ station events

        /// <summary>
        /// Keeps the event subscription in sync with the serialized station reference. Cheap
        /// when nothing changed (one reference compare); called from OnEnable and Update.
        /// </summary>
        private void SyncStationSubscription()
        {
            MixStation wanted = station != null ? station : null; // destroyed Unity object -> null
            if (ReferenceEquals(_subscribedStation, wanted)) return;
            UnsubscribeStation();
            if (wanted == null) return;
            wanted.ShakeLocked += HandleShakeLocked;
            wanted.PourCompleted += HandlePourCompleted;
            _subscribedStation = wanted;
        }

        private void UnsubscribeStation()
        {
            MixStation subscribed = _subscribedStation;
            _subscribedStation = null;
            if (ReferenceEquals(subscribed, null)) return;
            if (subscribed == null) return; // destroyed Unity object: its events went with it
            subscribed.ShakeLocked -= HandleShakeLocked;
            subscribed.PourCompleted -= HandlePourCompleted;
        }

        private void HandleShakeLocked(int qualityPercent, ShakeStamp stamp)
        {
            _shakeBurstStart = Time.time;
            _shakeBurstActive = true;
            // unscaled lock flash (works at any timeScale) — the tier tint itself is applied from Update
            // once the station reads Ready with a ShakeResult, so load / collect / reset restore it.
            _lockFlashStart = Time.unscaledTime;
            _lockFlashActive = true;
            _lockStamp = stamp;

            if (audioSource == null || shakeClip == null) return;
            StopPourLoop();
            audioSource.pitch = PitchForStamp(stamp);
            audioSource.PlayOneShot(shakeClip);
        }

        private void HandlePourCompleted()
        {
            _pourPitchDropUntil = Time.time + Mathf.Max(0f, pourFullPitchHoldSeconds);
        }

        private float PitchForStamp(ShakeStamp stamp)
        {
            switch (stamp)
            {
                case ShakeStamp.Perfect: return shakePitchPerfect;
                case ShakeStamp.Good: return shakePitchGood;
                default: return shakePitchMiss;
            }
        }

        // ------------------------------------------------------------------ quality tier tint / light (view only)

        /// <summary>Renderers to tint: the serialized qualityRenderers, else every Renderer under bottleRoot (resolved once).</summary>
        private Renderer[] ResolveQualityRenderers()
        {
            if (_tintResolved) return _tintRenderers;
            _tintResolved = true;
            if (qualityRenderers != null && qualityRenderers.Length > 0)
            {
                _tintRenderers = qualityRenderers;
            }
            else if (bottleRoot != null)
            {
                _tintRenderers = bottleRoot.GetComponentsInChildren<Renderer>(true);
            }
            if (_tintRenderers == null) _tintRenderers = new Renderer[0];
            return _tintRenderers;
        }

        /// <summary>
        /// Applies the quality-tier tint through a single MaterialPropertyBlock (never a material
        /// instance): _BaseColor / _Color = MixFeel.TierTint(tier), _EmissionColor = tier colour *
        /// MixFeel.TierEmission(tier). tier &lt; 0 clears the override (SetPropertyBlock(null)) and
        /// restores the untouched look. Only called when the wanted tier changes.
        /// </summary>
        private void ApplyBottleTier(int tier)
        {
            _appliedTier = tier;
            // Rig glow sphere: visible for Solid / Perfect only (Flat and "no lock" keep it off).
            if (_rigGlow != null)
            {
                bool showGlow = MixBottleRig.GlowVisibleFor(tier);
                if (_rigGlow.activeSelf != showGlow) _rigGlow.SetActive(showGlow);
            }
            Renderer[] renderers = ResolveQualityRenderers();
            if (tier < 0)
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null) renderers[i].SetPropertyBlock(null);
                }
                _tintedCount = 0;
                return;
            }
            if (renderers.Length == 0) { _tintedCount = 0; return; }

            if (_tintBlock == null) _tintBlock = new MaterialPropertyBlock();
            _tintBlock.Clear();
            MixTier mixTier = (MixTier)tier;
            MixRgb tint = MixFeel.TierTint(mixTier);
            Color baseColor = new Color(tint.R, tint.G, tint.B, 1f);
            MixRgb glowRgb = MixFeel.TierColor(mixTier);
            float emission = MixFeel.TierEmission(mixTier);
            Color emissionColor = new Color(glowRgb.R * emission, glowRgb.G * emission, glowRgb.B * emission, 1f);
            _tintBlock.SetColor("_BaseColor", baseColor);     // URP Lit albedo override
            _tintBlock.SetColor("_Color", baseColor);         // legacy / Standard alias
            _tintBlock.SetColor("_EmissionColor", emissionColor);

            int tinted = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                r.SetPropertyBlock(_tintBlock);
                tinted++;
            }
            _tintedCount = tinted;
        }

        /// <summary>Optional quality light: tier colour blend + intensity scale (incl. the unscaled lock pulse); tier &lt; 0 restores the captured base.</summary>
        private void ApplyQualityLight(MixTier tier, float flash01)
        {
            if (qualityLight == null) return;
            if (!_lightCaptured)
            {
                _lightCaptured = true;
                _lightBaseIntensity = qualityLight.intensity;
                _lightBaseColor = qualityLight.color;
            }
            if (tier < 0)
            {
                qualityLight.intensity = _lightBaseIntensity;
                qualityLight.color = _lightBaseColor;
                return;
            }
            MixRgb baseRgb = new MixRgb(_lightBaseColor.r, _lightBaseColor.g, _lightBaseColor.b);
            MixRgb c = MixFeel.TierLightColor(tier, baseRgb);
            qualityLight.color = new Color(c.R, c.G, c.B, _lightBaseColor.a);
            // Clean look (docs/team/town-clean-highpoly-blueprint.md §1): steady quality light — the lock flash
            // stays a HUD read-out (LockFlash01), it no longer pulses the viewmodel light's intensity per frame.
            flash01 = 0f;
            qualityLight.intensity = _lightBaseIntensity * MixFeel.TierLightScale(tier, flash01);
        }

        private void RestoreQualityLightBase()
        {
            if (qualityLight == null || !_lightCaptured) return;
            qualityLight.intensity = _lightBaseIntensity;
            qualityLight.color = _lightBaseColor;
        }

        // ------------------------------------------------------------------ bottle visibility (hide with the window)

        private Vector3 EffectiveHiddenOffset()
        {
            float y = EffectiveHiddenDropY;
            return new Vector3(hiddenOffset.x, y, hiddenOffset.z);
        }

        /// <summary>
        /// Shows or hides the bottle. Hidden = runtime rig root SetActive(false) (when owned), every
        /// bottle renderer enabled = false (runtime or wired — wired GameObjects are never deactivated
        /// or destroyed beyond their renderers), qualityLight.enabled = false (no stray light at the
        /// spawn). Shown = the reverse; the tier tint / glow state is untouched and stays whatever
        /// ApplyBottleTier last set (glow only for Solid / Perfect, cleared on collect / OnDisable).
        /// Cheap no-op when nothing changed (no per-frame allocation).
        /// </summary>
        private void ApplyBottleVisibility(bool visible)
        {
            if (_bottleVisibilityApplied && _bottleVisible == visible) return;
            _bottleVisibilityApplied = true;
            _bottleVisible = visible;
            if (_runtimeRigRoot != null && _runtimeRigRoot.activeSelf != visible) _runtimeRigRoot.SetActive(visible);
            Renderer[] renderers = ResolveQualityRenderers();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r != null) r.enabled = visible;
            }
            if (qualityLight != null) qualityLight.enabled = visible;
        }

        // ------------------------------------------------------------------ runtime fallback bottle rig

        /// <summary>
        /// Builds the low-poly first-person bottle rig (MixBottleRig spec) when no bottleRoot is
        /// wired: a child of this viewmodel's own transform (camera space, same parent a wired root
        /// would use), 7 primitives with colliders stripped, layer = cameraRoot's layer, shadows off,
        /// 5 shared runtime materials (destroyed in OnDestroy), and a tiny point quality light when
        /// qualityLight is null. Runs once; a wired bottleRoot is left untouched.
        /// </summary>
        private void EnsureRuntimeBottleRig()
        {
            if (bottleRoot != null || _runtimeRigBuilt) return;
            _runtimeRigBuilt = true;

            int layer = 0;
            if (cameraRoot != null && cameraRoot.gameObject != null) layer = cameraRoot.gameObject.layer;
            else if (gameObject != null) layer = gameObject.layer;

            GameObject root = new GameObject(MixBottleRig.RootName);
            root.layer = layer;
            root.transform.SetParent(transform, false);
            root.transform.localPosition = new Vector3(MixBottleRig.RootX, MixBottleRig.RootY, MixBottleRig.RootZ);
            root.transform.localRotation = Quaternion.Euler(MixBottleRig.RootPitchDegrees, MixBottleRig.RootYawDegrees, MixBottleRig.RootRollDegrees);
            root.transform.localScale = Vector3.one * MixBottleRig.RootScale;

            RigMaterialSpec[] specs = MixBottleRig.Materials();
            Material[] slots = new Material[specs.Length];
            List<Material> created = new List<Material>(specs.Length);
            for (int i = 0; i < specs.Length; i++)
            {
                slots[i] = null;
                Material m = CreateRigMaterial(specs[i]);
                if (m == null) continue;
                slots[i] = m;
                created.Add(m);
            }
            _runtimeMaterials = created.Count > 0 ? created.ToArray() : null;

            RigPartSpec[] parts = MixBottleRig.Parts();
            Renderer[] ownedRenderers = new Renderer[parts.Length];
            int rendererCount = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                RigPartSpec part = parts[i];
                GameObject go = GameObject.CreatePrimitive(ToPrimitive(part.Primitive));
                if (go == null) continue;
                go.name = part.Name;
                go.layer = layer;
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(part.X, part.Y, part.Z);
                go.transform.localScale = new Vector3(part.SX, part.SY, part.SZ);

                // The viewmodel must never be hit by physics rays: disable + destroy the primitive collider.
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    col.enabled = false;
                    Destroy(col);
                }

                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr == null) mr = go.GetComponent<Renderer>() as MeshRenderer;
                if (mr != null)
                {
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    Material mat = SlotFor(specs, slots, part.MaterialKey);
                    if (mat != null) mr.sharedMaterial = mat;
                    ownedRenderers[rendererCount++] = mr;
                }
                if (part.Name == MixBottleRig.GlowName) _rigGlow = go;
                else if (part.Name == MixBottleRig.LiquidName) _rigLiquid = go.transform;
            }

            if (rendererCount != ownedRenderers.Length)
            {
                Renderer[] trimmed = new Renderer[rendererCount];
                Array.Copy(ownedRenderers, trimmed, rendererCount);
                ownedRenderers = trimmed;
            }

            _runtimeRigRoot = root;
            bottleRoot = root.transform;
            if (qualityRenderers == null || qualityRenderers.Length == 0)
            {
                qualityRenderers = ownedRenderers;   // tier tint applies to the rig without a child scan
                _runtimeOwnedRendererList = true;
            }
            _tintResolved = false;

            if (qualityLight == null)
            {
                GameObject lightGo = new GameObject(MixBottleRig.LightName);
                lightGo.layer = layer;
                lightGo.transform.SetParent(root.transform, false);
                lightGo.transform.localPosition = new Vector3(MixBottleRig.LightX, MixBottleRig.LightY, MixBottleRig.LightZ);
                Light l = lightGo.AddComponent<Light>();
                MixRgb lc = MixBottleRig.LightColor();
                l.type = LightType.Point;
                l.range = MixBottleRig.LightRange;
                l.intensity = MixBottleRig.LightIntensity;
                l.color = new Color(lc.R, lc.G, lc.B, 1f);
                l.shadows = LightShadows.None;
                l.cullingMask = 1 << layer;
                qualityLight = l;
                _runtimeOwnedLight = true;
                _lightCaptured = false;
            }

            if (_rigGlow != null) _rigGlow.SetActive(false);   // glow shows only for Solid / Perfect

            // Hidden until the first Update decides from the station state: never flashes visible at the
            // motel spawn, and the owned quality light is off until the window opens.
            root.SetActive(false);
            if (qualityLight != null) qualityLight.enabled = false;   // owned BottleQualityLight or a wired light: off while hidden
            _bottleVisibilityApplied = true;
            _bottleVisible = false;
        }

        private static PrimitiveType ToPrimitive(RigPrimitive primitive)
        {
            switch (primitive)
            {
                case RigPrimitive.Sphere: return PrimitiveType.Sphere;
                case RigPrimitive.Cube: return PrimitiveType.Cube;
                default: return PrimitiveType.Cylinder;
            }
        }

        private static Material SlotFor(RigMaterialSpec[] specs, Material[] slots, string key)
        {
            if (specs == null || slots == null) return null;
            for (int i = 0; i < specs.Length && i < slots.Length; i++)
            {
                if (specs[i].Key == key) return slots[i];
            }
            return null;
        }

        /// <summary>
        /// Creates one runtime material: URP Lit, fallback Standard, fallback Sprites/Default; null
        /// when no shader is available (primitives then keep Unity's default material). Colour goes
        /// to _BaseColor and _Color, metallic / smoothness to _Metallic / _Smoothness (and Standard's
        /// _Glossiness); _EMISSION is enabled so the tier _EmissionColor from the property block shows;
        /// the glass body gets a best-effort URP transparent surface (no-op when the shader lacks
        /// the surface properties -> opaque fallback).
        /// </summary>
        private static Material CreateRigMaterial(RigMaterialSpec spec)
        {
            Shader shader = null;
            try { shader = Shader.Find("Universal Render Pipeline/Lit"); } catch (Exception) { shader = null; }
            if (shader == null) { try { shader = Shader.Find("Standard"); } catch (Exception) { shader = null; } }
            if (shader == null) { try { shader = Shader.Find("Sprites/Default"); } catch (Exception) { shader = null; } }
            if (shader == null) return null;

            Material m = new Material(shader);
            m.name = MixBottleRig.MaterialPrefix + spec.Key;
            Color c = new Color(spec.R, spec.G, spec.B, spec.A);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", spec.Metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", spec.Smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", spec.Smoothness);
            if (spec.Emissive) m.EnableKeyword("_EMISSION");
            if (spec.Transparent) MakeGlassTransparent(m);
            return m;
        }

        private static void MakeGlassTransparent(Material m)
        {
            try
            {
                if (!m.HasProperty("_Surface")) return;   // Standard / Sprites fallback: stay opaque
                m.SetFloat("_Surface", 1f);               // URP Lit: 0 opaque, 1 transparent
                if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);             // alpha blend
                if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", 5f);       // BlendMode.SrcAlpha
                if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", 10f);      // BlendMode.OneMinusSrcAlpha
                if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = 3000;
            }
            catch (Exception)
            {
                // keep the opaque glass fallback
            }
        }

        /// <summary>OnDestroy cleanup: destroys the runtime-created materials and the rig root (only what this component built); wired refs are left alone.</summary>
        private void ReleaseRuntimeBottleRig()
        {
            if (_runtimeMaterials != null)
            {
                for (int i = 0; i < _runtimeMaterials.Length; i++)
                {
                    Material m = _runtimeMaterials[i];
                    if (m == null) continue;
                    if (Application.isPlaying) Destroy(m);
                    else DestroyImmediate(m);
                }
                _runtimeMaterials = null;
            }
            if (_runtimeRigRoot != null)
            {
                if (Application.isPlaying) Destroy(_runtimeRigRoot);
                else DestroyImmediate(_runtimeRigRoot);
                _runtimeRigRoot = null;
            }
            if (_runtimeRigBuilt)
            {
                bottleRoot = null;
                if (_runtimeOwnedRendererList) qualityRenderers = null;
                _runtimeOwnedRendererList = false;
                if (_runtimeOwnedLight) qualityLight = null;
                _runtimeOwnedLight = false;
                _rigGlow = null;
                _rigLiquid = null;
                _runtimeRigBuilt = false;
                _tintResolved = false;
                _lightCaptured = false;
                _bottleVisibilityApplied = false;
                _bottleVisible = false;
            }
        }

        // ------------------------------------------------------------------ helpers

        private void CaptureBasePose()
        {
            EnsureRuntimeBottleRig();
            if (bottleRoot != null)
            {
                _bottleBasePos = bottleRoot.localPosition;
                _bottleBaseRot = bottleRoot.localRotation;
            }
            if (fillRoot != null)
            {
                _fillBasePos = fillRoot.localPosition;
                _fillBaseScale = fillRoot.localScale;
            }
            _restFov = cameraRoot != null && cameraRoot.fieldOfView > 1f ? cameraRoot.fieldOfView : restingFov;
            _playerController = cameraRoot != null ? cameraRoot.GetComponentInParent<PlayerController>() : null;
            _captured = true;
        }

        private void SetActive(Transform target, ref bool lastState, bool active)
        {
            if (target == null) return;
            // The first Update always applies so a GameObject left active in the prefab is
            // switched off when the stream/cap/hand should start hidden.
            if (_activeApplied && lastState == active) return;
            lastState = active;
            if (target.gameObject != null) target.gameObject.SetActive(active);
        }

        // ------------------------------------------------------------------ VFX hooks

        /// <summary>
        /// VfxSpawner calls on the rising edges: VFX_PourSplash once per pour (Play at the pour point),
        /// VFX_StillSteam once per minigame window (Attach to the station at (0, 1.45, 0), lifetime
        /// stillSteamLifetimeSeconds). Missing prefabs / no station are skipped (VfxSpawner is null-safe
        /// for missing Resources/VFX/&lt;name&gt; prefabs, station == null skips the steam attach).
        /// </summary>
        private void UpdateVfxHooks(bool pouring, bool windowOpen)
        {
            if (pouring && !_pourSplashLatched)
            {
                VfxSpawner.Play(PourSplashVfxName, PourSplashWorldPosition());
            }
            _pourSplashLatched = pouring;

            if (windowOpen && !_stillSteamLatched && station != null)
            {
                VfxSpawner.Attach(StillSteamVfxName, station.transform, StillSteamLocalOffset, 1f, stillSteamLifetimeSeconds);
            }
            _stillSteamLatched = windowOpen;
        }

        /// <summary>World position the pour splash plays at: the stream mesh when wired, else the bottle root, else 0.45 m ahead of the viewmodel.</summary>
        private Vector3 PourSplashWorldPosition()
        {
            if (streamRoot != null) return streamRoot.position;
            if (bottleRoot != null) return bottleRoot.position;
            return transform.position + transform.forward * 0.45f;
        }

        private void UpdatePourAudio(bool pouring, float fill01)
        {
            if (audioSource == null) return;
            if (!pouring || pourLoop == null)
            {
                StopPourLoop();
                return;
            }

            if (!_pourLoopPlaying || audioSource.clip != pourLoop)
            {
                audioSource.clip = pourLoop;
                audioSource.loop = true;
                audioSource.pitch = pourBasePitch;
                audioSource.Play();
                _pourLoopPlaying = true;
            }

            if (Time.time < _pourPitchDropUntil)
            {
                audioSource.pitch = pourBasePitch * pourFullPitch;
                return;
            }

            float fill = PourTiming.Clamp01(fill01);
            int pips = fill >= 1f ? 3 : (int)Mathf.Floor(fill * 4f);
            if (pips < 0) pips = 0;
            if (pips > 3) pips = 3;
            audioSource.pitch = pourBasePitch + pips * pourPipPitchStep;
        }

        private void StopPourLoop()
        {
            if (audioSource != null && _pourLoopPlaying) audioSource.Stop();
            _pourLoopPlaying = false;
        }
    }
}
