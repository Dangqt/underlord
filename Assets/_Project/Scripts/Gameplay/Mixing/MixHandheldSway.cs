using System;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Pure handheld sway maths for the first-person mix viewmodel (BCL only, no UnityEngine;
    /// unit-tested offline by Tests/EditMode/WeatherMoodTests.cs — MixHandheldSwayTests — and
    /// applied by MixViewmodel on top of the captured bottleRoot base pose).
    ///
    ///   Idle breathing   vertical bob +IdleBobMeters (0.005 = +/-0.5 cm) at IdleBobHz (0.27 Hz),
    ///                    lateral drift +/-IdleLateralMeters (0.2 cm) at half that frequency,
    ///                    roll +/-IdleRollDegrees (0.4 deg) quarter-phase off the bob.
    ///                    Multiplied by SpeedSwayScale: 1.0 idle, 1.35 at walking speed (~4 m/s),
    ///                    +0.25 while sprinting at speed (max 1.6).
    ///   Inertia lag      camera yaw / pitch rate (deg/s) pulls a smoothed lag: lateral = -yawRate *
    ///                    0.00025 m/(deg/s), vertical = +pitchRate * 0.00025 m/(deg/s) (a fast
    ///                    40 deg/s turn reaches the 0.01 m clamp), smoothed with 1 - exp(-2*pi*7*dt)
    ///                    (7 Hz), clamped to +/- MaxInertiaMeters (1 cm) per axis. dt <= 0 freezes the
    ///                    lag (pauses with the game at Time.timeScale 0). Roll tilts up to 0.5 deg
    ///                    with the lateral lag.
    /// All time comes from a scaled dt clock accumulated by the caller, so every output freezes at
    /// timeScale 0. NaN / infinity inputs are sanitised. No allocations.
    /// </summary>
    public static class MixHandheldSway
    {
        public const float IdleBobMeters = 0.005f;
        public const float IdleBobHz = 0.27f;
        public const float IdleRollDegrees = 0.4f;
        public const float IdleLateralMeters = 0.002f;
        public const float IdleLateralHzRatio = 0.5f;
        public const float MaxInertiaMeters = 0.01f;
        /// <summary>Metres of lag per degree/second of camera turn: 40 deg/s -> the 1 cm clamp.</summary>
        public const float InertiaGainMetersPerDegPerSec = 0.00025f;
        public const float InertiaSmoothingHz = 7f;
        /// <summary>Degrees of roll per metre of lateral lag: 0.01 m -> 0.5 deg.</summary>
        public const float InertiaRollDegreesPerMeter = 50f;
        public const float MaxInertiaRollDegrees = MaxInertiaMeters * InertiaRollDegreesPerMeter;
        /// <summary>Idle sway multiplier at walking speed (schedule: 1.0 idle -> 1.35 walk -> 1.6 sprint).</summary>
        public const float WalkSwayScale = 1.35f;
        public const float SprintSwayBonus = 0.25f;
        /// <summary>Planar speed (m/s) that earns the full walk scale (PlayerController walkSpeed is 3.9).</summary>
        public const float SpeedScaleReference = 4.0f;

        private const double TwoPi = Math.PI * 2.0;
        private const float LateralPhase = 0.7f;
        private const float RollPhase = (float)(Math.PI * 0.5);

        /// <summary>Camera-local sway lag in metres (X = lateral, Y = vertical).</summary>
        public struct HandheldLag
        {
            public float X;
            public float Y;
        }

        /// <summary>Idle sway strength from planar speed: 1 at rest, up to WalkSwayScale (1.35) at ~4 m/s, +0.25 while sprinting.</summary>
        public static float SpeedSwayScale(float planarSpeed, bool sprinting)
        {
            if (float.IsNaN(planarSpeed) || planarSpeed < 0f) planarSpeed = 0f;
            float k = Math.Min(1f, planarSpeed / SpeedScaleReference);
            float scale = 1f + (WalkSwayScale - 1f) * k;
            if (sprinting) scale += SprintSwayBonus * k;
            return scale;
        }

        /// <summary>Idle breathing bob in metres: sin(2*pi*hz*time) * amplitude * speedScale.</summary>
        public static float IdleBobY(float time, float speedScale, float amplitudeMeters = IdleBobMeters, float hz = IdleBobHz)
        {
            if (float.IsNaN(time) || float.IsInfinity(time)) return 0f;
            float a = SafeAbs(amplitudeMeters);
            float f = SafeAbs(hz);
            return (float)Math.Sin(TwoPi * f * time) * a * SafeScale(speedScale);
        }

        /// <summary>Idle lateral drift in metres: sin(2*pi*(hz/2)*time + 0.7) * amplitude * speedScale.</summary>
        public static float IdleDriftX(float time, float speedScale, float amplitudeMeters = IdleLateralMeters, float bobHz = IdleBobHz)
        {
            if (float.IsNaN(time) || float.IsInfinity(time)) return 0f;
            float a = SafeAbs(amplitudeMeters);
            float f = SafeAbs(bobHz) * IdleLateralHzRatio;
            return (float)Math.Sin(TwoPi * f * time + LateralPhase) * a * SafeScale(speedScale);
        }

        /// <summary>Idle roll in degrees: sin(2*pi*hz*time + pi/2) * amplitudeDegrees * speedScale.</summary>
        public static float IdleRoll(float time, float speedScale, float amplitudeDegrees = IdleRollDegrees, float hz = IdleBobHz)
        {
            if (float.IsNaN(time) || float.IsInfinity(time)) return 0f;
            float a = SafeAbs(amplitudeDegrees);
            float f = SafeAbs(hz);
            return (float)Math.Sin(TwoPi * f * time + RollPhase) * a * SafeScale(speedScale);
        }

        /// <summary>
        /// Advances the inertia lag by one frame from the camera's yaw / pitch change (degrees this frame):
        /// target lateral = clamp(-yawRate * gain), target vertical = clamp(+pitchRate * gain) with
        /// yawRate = yawDeltaDeg / dt, smoothed by 1 - exp(-2*pi*smoothingHz*dt). dt &lt;= 0 (paused) or NaN
        /// returns the current lag clamped (freeze). NaN deltas count as 0. Result is clamped to +/- maxMeters.
        /// </summary>
        public static HandheldLag StepInertia(HandheldLag current, float yawDeltaDeg, float pitchDeltaDeg, float dt,
            float maxMeters = MaxInertiaMeters, float smoothingHz = InertiaSmoothingHz)
        {
            float max = SafeAbs(maxMeters);
            if (float.IsNaN(current.X)) current.X = 0f;
            if (float.IsNaN(current.Y)) current.Y = 0f;
            if (float.IsNaN(dt) || dt <= 0f || float.IsInfinity(dt)) return ClampLag(current, max);

            float yawDelta = float.IsNaN(yawDeltaDeg) || float.IsInfinity(yawDeltaDeg) ? 0f : yawDeltaDeg;
            float pitchDelta = float.IsNaN(pitchDeltaDeg) || float.IsInfinity(pitchDeltaDeg) ? 0f : pitchDeltaDeg;
            float yawRate = yawDelta / dt;
            float pitchRate = pitchDelta / dt;
            float targetX = Clamp(-yawRate * InertiaGainMetersPerDegPerSec, -max, max);
            float targetY = Clamp(pitchRate * InertiaGainMetersPerDegPerSec, -max, max);

            float hz = float.IsNaN(smoothingHz) || smoothingHz < 0f ? 0f : smoothingHz;
            float alpha = hz <= 0f ? 1f : 1f - (float)Math.Exp(-TwoPi * hz * dt);
            current.X += (targetX - current.X) * alpha;
            current.Y += (targetY - current.Y) * alpha;
            return ClampLag(current, max);
        }

        /// <summary>Roll (degrees) that tilts with the lateral lag: -lagX / maxMeters * 0.5 deg, clamped +/-0.5 deg.</summary>
        public static float InertiaRoll(float lagX, float maxMeters = MaxInertiaMeters)
        {
            float max = SafeAbs(maxMeters);
            if (max <= 0f || float.IsNaN(lagX)) return 0f;
            float k = Clamp(lagX / max, -1f, 1f);
            return -k * (max * InertiaRollDegreesPerMeter);
        }

        private static HandheldLag ClampLag(HandheldLag lag, float max)
        {
            lag.X = Clamp(lag.X, -max, max);
            lag.Y = Clamp(lag.Y, -max, max);
            return lag;
        }

        private static float SafeScale(float speedScale)
        {
            if (float.IsNaN(speedScale) || speedScale < 0f) return 1f;
            return speedScale;
        }

        private static float SafeAbs(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return 0f;
            return v < 0f ? -v : v;
        }

        private static float Clamp(float v, float min, float max)
        {
            if (float.IsNaN(v)) return 0f;
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
