using System;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Pure pour sub-phase math (no UnityEngine, no BalanceConfig dependency) for the v3.2 pour
    /// (docs/art/minigames.md section 4). All numbers are [Mika] art proposals; MixStation
    /// serializes its own copies so they can be tuned in the Inspector.
    ///
    ///   tilt: holding Pour ramps tilt01 0 -> 1 in tiltUpSeconds (0.25 s, = 0 -> 55 deg);
    ///         releasing ramps it back to 0 in tiltDownSeconds (0.15 s).
    ///   fill: 0..1 at fillPerSecond (0.55 / s) scaled by tilt:
    ///         tilt &lt;= 0 deg        -> 0 (upright bottle pours nothing)
    ///         0 &lt; tilt &lt;= 15 deg  -> dribble, x0.25
    ///         tilt &gt; 15 deg        -> full stream, x1.0
    /// No pour score or price multiplier exists (plan.html section 05 has none).
    /// </summary>
    public static class PourTiming
    {
        public const float DefaultMaxTiltDegrees = 55f;
        public const float DefaultTiltUpSeconds = 0.25f;
        public const float DefaultTiltDownSeconds = 0.15f;
        public const float DefaultFillPerSecond = 0.55f;
        public const float DefaultDribbleMaxDegrees = 15f;
        public const float DefaultDribbleMultiplier = 0.25f;

        /// <summary>
        /// Moves a 0..1 tilt toward 1 (pour held) or 0 (released) by deltaSeconds / duration,
        /// clamped to [0, 1]. A non-positive delta leaves the tilt unchanged; a bad duration
        /// snaps to the target.
        /// </summary>
        public static float StepTilt(float tilt01, bool pourHeld, float deltaSeconds, float tiltUpSeconds, float tiltDownSeconds)
        {
            float current = Clamp01(tilt01);
            if (float.IsNaN(deltaSeconds) || deltaSeconds <= 0f) return current;
            float target = pourHeld ? 1f : 0f;
            float duration = pourHeld ? tiltUpSeconds : tiltDownSeconds;
            if (float.IsNaN(duration) || duration <= 0f) return target;
            float step = deltaSeconds / duration;
            if (step >= 1f) return target;
            float next = current < target ? Math.Min(target, current + step) : Math.Max(target, current - step);
            // Snap sub-epsilon residuals to the target so a released pour never leaves a
            // micro-tilt that keeps dribbling fill.
            if (Math.Abs(next - target) <= 1e-5f) return target;
            return next;
        }

        /// <summary>Tilt in degrees: tilt01 (clamped 0..1) * maxTiltDegrees.</summary>
        public static float TiltDegrees(float tilt01, float maxTiltDegrees)
        {
            if (float.IsNaN(maxTiltDegrees)) return 0f;
            return Clamp01(tilt01) * maxTiltDegrees;
        }

        /// <summary>
        /// Fill units per second for a given tilt in degrees: 0 at 0 deg, dribble multiplier at
        /// (0, dribbleMaxDegrees], full fillPerSecond above it.
        /// </summary>
        public static float FillRateForTiltDegrees(float tiltDegrees, float fillPerSecond, float dribbleMaxDegrees, float dribbleMultiplier)
        {
            if (float.IsNaN(tiltDegrees) || tiltDegrees <= 0f) return 0f;
            if (float.IsNaN(fillPerSecond) || fillPerSecond <= 0f) return 0f;
            float multiplier = tiltDegrees <= dribbleMaxDegrees ? dribbleMultiplier : 1f;
            if (float.IsNaN(multiplier) || multiplier < 0f) multiplier = 0f;
            return fillPerSecond * multiplier;
        }

        public static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }
}
