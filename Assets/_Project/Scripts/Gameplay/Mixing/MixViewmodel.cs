using System;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// View-only driver for the first-person pour/shake viewmodel (docs/art/minigames.md §1-§6).
    /// Every Update it maps MixStation's read-only state to motion; it never changes gameplay state:
    ///
    ///   bottleRoot   z-axis pour tilt 0..55 deg from PourTilt01 (pourTiltAxis/pourTiltDegrees);
    ///                rises into frame / lowers with a 0.15 s blend (hiddenOffset) while the
    ///                minigame window is open and drops after 1.2 s in Ready;
    ///                shake burst on ShakeLocked: 0.35 s, +/-0.04 m vertical, +/-10 deg roll at 3.5 Hz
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
        [Tooltip("Local offset applied to bottleRoot when the viewmodel is lowered out of frame.")]
        [SerializeField] private Vector3 hiddenOffset = new Vector3(0f, -0.30f, 0f);
        [Tooltip("Seconds to rise into / lower out of frame (docs: 0.15 s rise).")]
        [SerializeField] private float riseSeconds = 0.15f;
        [Tooltip("Seconds the viewmodel stays up once Ready before lowering (docs: 1.2 s).")]
        [SerializeField] private float readyHoldSeconds = 1.2f;
        [Tooltip("FOV used when cameraRoot has no meaningful resting value (cameraRoot null).")]
        [SerializeField] private float restingFov = 60f;
        [Tooltip("FOV while the minigame window is open (docs: 60 -> 52).")]
        [SerializeField] private float focusFov = 52f;
        [SerializeField] private float fovBlendSeconds = 0.2f;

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

            bool windowOpen = state == MixStationState.BaseLoaded
                || state == MixStationState.Adding
                || state == MixStationState.Shaking
                || (state == MixStationState.Ready && stampAge < readyHoldSeconds);
            _window01 = Mathf.MoveTowards(_window01, windowOpen ? 1f : 0f, dt / Mathf.Max(0.0001f, riseSeconds));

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
                    float wave = Mathf.Sin(2f * Mathf.PI * shakeBurstFrequencyHz * t);
                    burstOffsetY = shakeBurstAmplitude * wave;
                    burstRoll = shakeBurstRollDegrees * wave;
                }
            }

            if (bottleRoot != null)
            {
                float tiltDegrees = pourTiltDegrees * PourTiming.Clamp01(tilt01);
                bottleRoot.localPosition = _bottleBasePos + hiddenOffset * (1f - _window01) + Vector3.up * burstOffsetY;
                bottleRoot.localRotation = _bottleBaseRot
                    * Quaternion.Euler(pourTiltAxis * tiltDegrees)
                    * Quaternion.Euler(0f, 0f, burstRoll);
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

        // ------------------------------------------------------------------ helpers

        private void CaptureBasePose()
        {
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
