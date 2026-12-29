using System;

namespace Underlord.Gameplay
{
    /// <summary>Local-space axis a camera impulse moves the view camera along (camera localPosition is relative to the upright player root).</summary>
    public enum CameraImpulseAxis
    {
        Vertical = 0,
        Forward = 1,
        Lateral = 2
    }

    /// <summary>Waveform of a camera impulse: decaying sine (knock / shake) or a half-sine pulse (a one-way dip and return).</summary>
    public enum CameraImpulseShape
    {
        DecaySine = 0,
        Pulse = 1
    }

    /// <summary>
    /// One active camera impulse: amplitude (metres), frequency (Hz, DecaySine only), duration (seconds),
    /// age (seconds since it started), axis and shape. Value type — PlayerController keeps a small fixed
    /// array of these and advances them on UNSCALED time (so a knock still plays while a modal screen
    /// holds Time.timeScale at 0, e.g. the Busted screen).
    /// </summary>
    public struct CameraImpulse
    {
        public float amplitude;
        public float frequencyHz;
        public float durationSec;
        public float age;
        public CameraImpulseAxis axis;
        public CameraImpulseShape shape;

        /// <summary>True while the impulse still contributes (age &lt; durationSec and durationSec &gt; 0).</summary>
        public bool Active { get { return durationSec > 0f && age < durationSec; } }

        /// <summary>Offset in metres for the current age (0 before the start / at / after the end).</summary>
        public float Sample()
        {
            return CameraFeel.Shape(shape, age, amplitude, frequencyHz, durationSec);
        }

        /// <summary>Advances the age by `dt` seconds (negative dt is ignored).</summary>
        public void Advance(float dt)
        {
            if (dt > 0f) age += dt;
        }
    }

    /// <summary>
    /// Pure first-person camera-feel maths (BCL only, no UnityEngine): deterministic helpers used by
    /// PlayerController (sprint FOV curve, stacked decaying camera impulses, interact pulse) and
    /// documented constants for the gameplay feel events (Busted knock, Interact dip). Unit-tested
    /// offline (Tests/EditMode/CameraFeelTests.cs + WarRoomVerifier + the rocco_camera_feel_verify harness).
    ///
    /// Sprint FOV curve (`SprintFovFactor`): 0 at rest / walking speed, rises with a smoothstep as the
    /// planar speed passes from walkSpeed to walkSpeed * sprintMultiplier while Sprint is held and
    /// moving (1 at full sprint) — so starting a sprint pushes the FOV out gently as the speed builds,
    /// and releasing / stopping eases it back (PlayerController still eases the actual FOV toward
    /// base + sprintFovKick * factor with fovSmooth). Sprint only scales the kick; the base FOV,
    /// the sole-writer contract (base + kick + FovOffset) are unchanged.
    ///
    /// Impulses: DecaySine = amplitude * sin(2*pi*f*age) * (1 - age/duration)^2 (knock, shake);
    /// Pulse = amplitude * sin(pi * age/duration) (one-way dip and return, 0 at both ends).
    /// PlayerController sums every active impulse per axis, clamps each axis to
    /// +/- MaxImpulseOffsetMeters, and adds the result on top of the camera base position + head bob.
    /// When AccessibilityState.CameraBob is off, player impulses are skipped (they are camera motion).
    ///
    /// Landing dip (Wave 4): ShouldLandDip(airborneSeconds, verticalSpeed) is the landing edge rule
    /// (airborne &gt;= LandingMinAirborneSeconds 0.12 s and downward speed &gt;= LandingMinSpeed 2.5 m/s);
    /// LandingDip(verticalSpeed) maps the touchdown speed to 0.02..0.065 m (2.5 -> 9 m/s, clamped).
    /// PlayerController queues it NEGATED on Vertical as a Pulse over LandingDipDuration (0.22 s).
    ///
    /// Sprint breath settle (Wave 5): stopping from a sprint (sprint no longer held or Move released
    /// while planar speed was still at/above SprintSettleMinSpeed 3.9 m/s) triggers a tiny damped
    /// settle over SprintSettleDuration 0.35 s. SprintSettleAmplitude(speed, wasSprinting, elapsed)
    /// is one decaying sine cycle: positive (forward nudge) in the first half, negative (settle back)
    /// in the second, scaled by speed (SprintSettleMinSpeed..SprintSettleFullSpeed, clamped) and the
    /// squared (1 - x) envelope. The scale constant is SprintSettleMaxAmplitude 0.025 m and the
    /// actual peak is ~0.61 of it (~0.015 m at full sprint). PlayerController adds it to the camera
    /// localPosition on top of base + bob (forward = +settle, vertical = -settle * VerticalShare),
    /// on scaled dt, skipped/cleared when AccessibilityState.CameraBob (or head bob) is off and on
    /// disable/restore. It never touches movement.
    ///
    /// Door cue (Wave 5): an interactor whose target implements IDoorInteractable (PlayerInteractor)
    /// queues a gentler forward pulse (DoorPulseAmplitude 0.015 m, DoorPulseDuration 0.14 s) instead
    /// of the generic 0.025 m / 0.12 s interact dip — one pulse, never both. DoorPulse(age) samples it.
    ///
    /// DoorFeel (same namespace, pure BCL) holds the hinge swing tween maths for future door scripts:
    /// cubic ease-out over SwingDuration 0.20 s to SwingOpenDegrees 72 deg, reversible from the
    /// current angle (SwingAngle / EaseOut / IsSettled).
    /// </summary>
    public static class CameraFeel
    {
        /// <summary>Hard clamp of the summed impulse offset per axis, in metres.</summary>
        public const float MaxImpulseOffsetMeters = 0.25f;
        /// <summary>Maximum simultaneous impulses PlayerController keeps (the oldest slot is recycled when full).</summary>
        public const int MaxImpulses = 4;

        // Gameplay feel events (the values PlayerController / BustedUI / PlayerInteractor pass in).
        /// <summary>Busted screen knock: 0.12 m vertical decaying sine.</summary>
        public const float BustedImpulseAmplitude = 0.12f;
        public const float BustedImpulseFrequencyHz = 18f;
        public const float BustedImpulseDuration = 0.35f;
        /// <summary>Interact dip: 2.5 cm forward half-sine pulse.</summary>
        public const float InteractPulseAmplitude = 0.025f;
        public const float InteractPulseDuration = 0.12f;

        // Landing dip (falling onto the ground -> short downward half-sine pulse on Vertical).
        /// <summary>Downward landing speed (m/s, magnitude) below which a landing is silent.</summary>
        public const float LandingMinSpeed = 2.5f;
        /// <summary>Downward landing speed (m/s, magnitude) at which the dip reaches its maximum.</summary>
        public const float LandingFullSpeed = 9f;
        /// <summary>Smallest landing dip amplitude (metres) — a landing just past LandingMinSpeed.</summary>
        public const float LandingDipMinAmplitude = 0.02f;
        /// <summary>Largest landing dip amplitude (metres) — a fall of LandingFullSpeed or harder.</summary>
        public const float LandingDipMaxAmplitude = 0.065f;
        /// <summary>Landing dip duration (seconds), one half-sine pulse (down and back).</summary>
        public const float LandingDipDuration = 0.22f;
        /// <summary>Minimum time airborne (seconds) before a grounded frame counts as a landing (hysteresis: no dip on slopes / stairs / single-frame ground flickers).</summary>
        public const float LandingMinAirborneSeconds = 0.12f;

        // Sprint breath settle (stopping from a sprint -> tiny decaying forward/vertical settle).
        /// <summary>Scale bound (metres) of the sprint breath settle; the actual peak is ~0.61 of this (~0.015 m at full sprint).</summary>
        public const float SprintSettleMaxAmplitude = 0.025f;
        /// <summary>Sprint breath settle duration (seconds): one decaying sine cycle (positive forward, then back/settle).</summary>
        public const float SprintSettleDuration = 0.35f;
        /// <summary>Planar speed (m/s) at the stop below which no settle plays (only a real stop from sprint).</summary>
        public const float SprintSettleMinSpeed = 3.9f;
        /// <summary>Planar speed (m/s) at which the settle reaches full strength (default walk 3.9 * sprint 1.6 = 6.24).</summary>
        public const float SprintSettleFullSpeed = 6.24f;
        /// <summary>Vertical share of the settle: camera local Y = -settle * this (a slight dip as the body settles).</summary>
        public const float SprintSettleVerticalShare = 0.45f;

        // Door interact cue (a softer forward pulse than the generic interact dip; replaces it for door targets).
        /// <summary>Door cue forward pulse peak (metres): gentler than InteractPulseAmplitude 0.025 m.</summary>
        public const float DoorPulseAmplitude = 0.015f;
        /// <summary>Door cue duration (seconds).</summary>
        public const float DoorPulseDuration = 0.14f;

        /// <summary>
        /// Decaying sine offset (metres): amplitude * sin(2*pi*f*age) * (1 - age/duration)^2.
        /// 0 for age &lt; 0, age &gt;= duration, duration &lt;= 0, zero amplitude or non-finite inputs.
        /// </summary>
        public static float DecaySine(float age, float amplitudeMeters, float frequencyHz, float durationSec)
        {
            if (durationSec <= 0f || amplitudeMeters == 0f) return 0f;
            if (float.IsNaN(age) || float.IsNaN(amplitudeMeters) || float.IsNaN(frequencyHz) || float.IsNaN(durationSec)) return 0f;
            if (age < 0f || age >= durationSec) return 0f;
            double x = age / durationSec;
            double envelope = (1.0 - x) * (1.0 - x);
            double phase = 2.0 * Math.PI * (frequencyHz > 0f ? frequencyHz : 0f) * age;
            return (float)(amplitudeMeters * Math.Sin(phase) * envelope);
        }

        /// <summary>
        /// One-way pulse (metres): amplitude * sin(pi * age / duration) — 0 at age 0, peak amplitude at
        /// the midpoint, 0 at age = duration. 0 outside [0, duration), for duration &lt;= 0 or non-finite input.
        /// </summary>
        public static float Pulse(float age, float amplitudeMeters, float durationSec)
        {
            if (durationSec <= 0f || amplitudeMeters == 0f) return 0f;
            if (float.IsNaN(age) || float.IsNaN(amplitudeMeters) || float.IsNaN(durationSec)) return 0f;
            if (age < 0f || age >= durationSec) return 0f;
            return (float)(amplitudeMeters * Math.Sin(Math.PI * (age / durationSec)));
        }

        /// <summary>Samples an impulse of the given shape (Pulse ignores frequencyHz).</summary>
        public static float Shape(CameraImpulseShape shape, float age, float amplitudeMeters, float frequencyHz, float durationSec)
        {
            return shape == CameraImpulseShape.Pulse
                ? Pulse(age, amplitudeMeters, durationSec)
                : DecaySine(age, amplitudeMeters, frequencyHz, durationSec);
        }

        /// <summary>Clamps a summed impulse offset to +/- MaxImpulseOffsetMeters.</summary>
        public static float ClampImpulse(float offsetMeters)
        {
            if (float.IsNaN(offsetMeters)) return 0f;
            if (offsetMeters > MaxImpulseOffsetMeters) return MaxImpulseOffsetMeters;
            if (offsetMeters < -MaxImpulseOffsetMeters) return -MaxImpulseOffsetMeters;
            return offsetMeters;
        }

        /// <summary>True when the arguments describe a usable impulse (finite, non-zero amplitude, positive duration, non-negative frequency).</summary>
        public static bool IsValidImpulse(float amplitudeMeters, float frequencyHz, float durationSec)
        {
            if (float.IsNaN(amplitudeMeters) || float.IsInfinity(amplitudeMeters) || amplitudeMeters == 0f) return false;
            if (float.IsNaN(frequencyHz) || float.IsInfinity(frequencyHz) || frequencyHz < 0f) return false;
            if (float.IsNaN(durationSec) || float.IsInfinity(durationSec) || durationSec <= 0f) return false;
            return true;
        }

        /// <summary>
        /// Landing dip amplitude in metres from the player's vertical velocity at touch-down
        /// (verticalSpeed is PlayerController's vertical velocity: negative while descending).
        /// 0 when the downward speed (-verticalSpeed) is below LandingMinSpeed, then linear from
        /// LandingDipMinAmplitude (0.02 m) at LandingMinSpeed (2.5 m/s) to LandingDipMaxAmplitude
        /// (0.065 m) at LandingFullSpeed (9 m/s) and clamped there. NaN -> 0; an upward / zero
        /// velocity -> 0. The result is a positive magnitude: PlayerController queues it NEGATED on
        /// CameraImpulseAxis.Vertical (camera-local -Y = down) as a CameraImpulseShape.Pulse over
        /// LandingDipDuration (0.22 s), so the view dips down and returns to base.
        /// </summary>
        public static float LandingDip(float verticalSpeed)
        {
            if (float.IsNaN(verticalSpeed)) return 0f;
            float downward = -verticalSpeed;
            if (downward < LandingMinSpeed) return 0f;
            if (downward >= LandingFullSpeed) return LandingDipMaxAmplitude;
            float t = (downward - LandingMinSpeed) / (LandingFullSpeed - LandingMinSpeed);
            return LandingDipMinAmplitude + (LandingDipMaxAmplitude - LandingDipMinAmplitude) * t;
        }

        /// <summary>
        /// Landing edge rule (hysteresis + threshold): true only when the player was airborne for at
        /// least LandingMinAirborneSeconds (0.12 s) and touched down with a downward speed
        /// (-verticalSpeed) of at least LandingMinSpeed (2.5 m/s). Non-finite inputs -> false.
        /// Walking down slopes / stairs keeps the CharacterController grounded (or airborne only a
        /// frame or two), so it never double-fires a dip.
        /// </summary>
        public static bool ShouldLandDip(float airborneSeconds, float verticalSpeed)
        {
            if (float.IsNaN(airborneSeconds) || float.IsNaN(verticalSpeed)) return false;
            if (float.IsInfinity(airborneSeconds) || float.IsInfinity(verticalSpeed)) return false;
            if (airborneSeconds < LandingMinAirborneSeconds) return false;
            return -verticalSpeed >= LandingMinSpeed;
        }

        /// <summary>
        /// Sprint breath settle offset in metres at `elapsed` seconds after stopping from a sprint.
        /// 0 when !wasSprinting, elapsed outside [0, SprintSettleDuration), non-finite inputs, or
        /// `speed` below SprintSettleMinSpeed (3.9 m/s). Strength ramps linearly from 0 at
        /// SprintSettleMinSpeed to 1 at SprintSettleFullSpeed (6.24 m/s, clamped). Waveform is one
        /// decaying sine cycle: SprintSettleMaxAmplitude * strength * sin(2*pi*x) * (1 - x)^2 with
        /// x = elapsed / SprintSettleDuration. Positive (forward nudge) over the first half,
        /// negative (settle back) over the second, 0 at both ends; |result| &lt;= SprintSettleMaxAmplitude.
        /// </summary>
        public static float SprintSettleAmplitude(float speed, bool wasSprinting, float elapsed)
        {
            if (!wasSprinting) return 0f;
            if (float.IsNaN(speed) || float.IsNaN(elapsed) || float.IsInfinity(speed) || float.IsInfinity(elapsed)) return 0f;
            if (elapsed <= 0f || elapsed >= SprintSettleDuration) return 0f;
            if (speed < SprintSettleMinSpeed) return 0f;
            float strength;
            if (speed >= SprintSettleFullSpeed) strength = 1f;
            else strength = (speed - SprintSettleMinSpeed) / (SprintSettleFullSpeed - SprintSettleMinSpeed);
            if (strength < 0f) strength = 0f;
            else if (strength > 1f) strength = 1f;
            double x = elapsed / SprintSettleDuration;
            double envelope = (1.0 - x) * (1.0 - x);
            double wave = Math.Sin(2.0 * Math.PI * x);
            return (float)(SprintSettleMaxAmplitude * strength * wave * envelope);
        }

        /// <summary>
        /// Samples the door interact cue: a forward half-sine pulse of DoorPulseAmplitude (0.015 m)
        /// over DoorPulseDuration (0.14 s) — 0 at both ends, peak at the midpoint, 0 outside /
        /// non-finite. Same Pulse shape as the generic interact dip, just gentler and slightly longer.
        /// </summary>
        public static float DoorPulse(float age)
        {
            return Pulse(age, DoorPulseAmplitude, DoorPulseDuration);
        }

        /// <summary>
        /// Sprint FOV kick factor 0..1 from the player's planar speed and sprint state: 0 when not
        /// sprinting (or Sprint is held without movement), smoothstep((speed - walk) / (walk * sprintMultiplier - walk))
        /// while sprinting, so it reaches 1 only at full sprint speed. sprintMultiplier &lt;= 1 means the
        /// sprint does not change speed: the factor is then 1 whenever sprinting. Non-finite / negative
        /// speeds count as 0.
        /// </summary>
        public static float SprintFovFactor(float planarSpeed, float walkSpeed, float sprintMultiplier, bool sprinting)
        {
            if (!sprinting) return 0f;
            if (float.IsNaN(planarSpeed) || planarSpeed <= 0f) return 0f;
            float walk = walkSpeed > 0.0001f ? walkSpeed : 0.0001f;
            float multiplier = sprintMultiplier > 1f ? sprintMultiplier : 1f;
            float top = walk * multiplier;
            if (multiplier <= 1.0001f) return 1f;          // sprint does not change speed -> state alone drives the kick
            if (planarSpeed <= walk) return 0f;
            if (planarSpeed >= top) return 1f;
            float x = (planarSpeed - walk) / (top - walk);
            return x * x * (3f - 2f * x);
        }
    }

    /// <summary>
    /// Pure door feel maths (BCL only, no UnityEngine): a hinge swing tween for a future door
    /// script that rotates a hinge transform between its cached closed rotation and an open
    /// rotation. Gameplay state / collider switches must keep happening IMMEDIATELY at interact;
    /// this only describes how the hinge visually catches up: cubic ease-out over SwingDuration
    /// (0.20 s, spec 0.18..0.24 s) through SwingOpenDegrees (72 deg, spec 65..80 deg), starting
    /// from whatever angle the hinge currently shows so a reverse interact mid-swing turns
    /// around smoothly from the current angle. Unit-tested offline (CameraFeelTests +
    /// rocco_camera_feel_verify). The camera side of a door interact is CameraFeel.DoorPulse.
    /// </summary>
    public static class DoorFeel
    {
        /// <summary>Seconds for a full closed -> open (or open -> closed) hinge swing (spec 0.18..0.24 s).</summary>
        public const float SwingDuration = 0.20f;
        /// <summary>Hinge swing angle in degrees from closed to open (spec 65..80 deg).</summary>
        public const float SwingOpenDegrees = 72f;
        /// <summary>An angle within this many degrees of the target counts as settled (snap / stop tweening).</summary>
        public const float SwingSettleEpsilonDegrees = 0.05f;

        /// <summary>
        /// Cubic ease-out on a 0..1 progress: 1 - (1 - t)^3 (fast start, soft landing).
        /// t &lt;= 0 -> 0; t &gt;= 1 or NaN -> 1 (treat a bad progress as finished, never overshoot).
        /// Monotonic, range 0..1.
        /// </summary>
        public static float EaseOut(float t)
        {
            if (float.IsNaN(t)) return 1f;
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            double inv = 1.0 - t;
            return (float)(1.0 - inv * inv * inv);
        }

        /// <summary>
        /// Hinge angle in degrees during a swing: moves from `fromDegrees` (the angle the hinge
        /// currently shows) toward openDegrees when `opening` or closedDegrees when closing, eased
        /// with EaseOut over SwingDuration. elapsed &lt;= 0 or NaN -> fromDegrees (holds); elapsed
        /// &gt;= SwingDuration -> the target angle. A reverse interact passes the current angle as
        /// `fromDegrees` and the opposite target, so it reverses smoothly with no snap.
        /// </summary>
        public static float SwingAngle(float fromDegrees, float closedDegrees, float openDegrees, bool opening, float elapsedSeconds)
        {
            float target = opening ? openDegrees : closedDegrees;
            if (float.IsNaN(fromDegrees)) return target;
            if (float.IsNaN(elapsedSeconds) || elapsedSeconds <= 0f) return fromDegrees;
            if (elapsedSeconds >= SwingDuration) return target;
            return fromDegrees + (target - fromDegrees) * EaseOut(elapsedSeconds / SwingDuration);
        }

        /// <summary>True when `angleDegrees` is within SwingSettleEpsilonDegrees of the target angle for the state (NaN counts as settled).</summary>
        public static bool IsSettled(float angleDegrees, bool opening, float closedDegrees, float openDegrees)
        {
            float target = opening ? openDegrees : closedDegrees;
            if (float.IsNaN(angleDegrees)) return true;
            return Math.Abs(angleDegrees - target) <= SwingSettleEpsilonDegrees;
        }
    }
}
