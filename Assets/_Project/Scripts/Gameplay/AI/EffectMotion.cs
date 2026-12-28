using System;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Wave B visual kind of an EffectData.id (EffectMotion.ClassifyEffect): the three mutation
    /// effects that carry their own motion timeline. Existing effects (Big Head / Neon Glow /
    /// Hoppy...) and unknown ids classify as None and keep the legacy channels of
    /// CustomerEffects (headScale / glowEmission / hopHeight) - an unknown id is a safe no-op.
    /// </summary>
    public enum EffectVisual
    {
        None = 0,
        AntiGravity = 1,
        Shrinking = 2,
        Explosive = 3
    }

    /// <summary>Phase of the Explosive effect timeline (EffectMotion.ExplosivePhaseOf): fuse -> pop -> after.</summary>
    public enum ExplosivePhase
    {
        Fuse = 0,
        Pop = 1,
        After = 2
    }

    /// <summary>
    /// Pure motion helpers for customer effects (EffectData.headScale / glowEmission / hopHeight
    /// and the Wave B mutation visuals anti_gravity / shrinking / explosive, parsed by
    /// CustomerEffects). Engine-free on purpose so every curve / timeline is testable without
    /// Unity, and deterministic: every value is a pure function of elapsed seconds, duration
    /// and the public constants below - no dice, no wall clock, no per-instance state. All
    /// functions treat NaN / non-finite inputs and out-of-range times as the rest pose (0 / 1 /
    /// Fuse) so a bad EffectData can never produce NaN transforms.
    ///
    /// Wave B effect ids (docs/design/hands-loop.md §2 - matched by EffectData.id string only; the
    /// Core assets can land later, unknown ids stay None):
    ///   anti_gravity  float up to 0.30 m + 0.05 m bob (4 s cycle, total <= 0.35 m) and a slow
    ///                 360° turn; both ease out to 0 at the end of the duration.
    ///   shrinking     scale pulse 1.0 -> 0.62 -> 1.0 (sin² ease in/out at t01 = 0.5).
    ///   explosive     fuse 0..0.70 (scale swells 1.0 -> 1.12, jitter <= 0.03 m), pop 0.70..0.82
    ///                 (character squashes to 0.86 and springs back, burst sphere grows 0.15 ->
    ///                 2.20), after 0.82..1.0 (rest pose: normal motion).
    /// </summary>
    public static class EffectMotion
    {
        // ---- Wave B effect ids (EffectData.id strings) ----
        public const string AntiGravityEffectId = "anti_gravity";
        public const string ShrinkingEffectId = "shrinking";
        public const string ExplosiveEffectId = "explosive";

        // ---- anti_gravity timeline ----
        /// <summary>Peak rise of the float envelope (metres).</summary>
        public const float AntiGravityMaxRise = 0.30f;
        /// <summary>Gentle bob amplitude on top of the rise (metres).</summary>
        public const float AntiGravityBobAmplitude = 0.05f;
        /// <summary>Bob cycle (seconds), inside the 4-6 s band of the design brief.</summary>
        public const float AntiGravityBobCycleSec = 4f;
        /// <summary>Hard upper bound of the float offset (metres): rise + bob = 0.35.</summary>
        public const float AntiGravityMaxFloat = 0.35f;
        /// <summary>Total yaw of the slow spin over the effect (one full gentle turn; 0 and 360 are the same pose).</summary>
        public const float AntiGravitySpinDegrees = 360f;

        // ---- shrinking timeline ----
        /// <summary>Smallest scale of the pulse (1.0 -> 0.62 -> 1.0). The design brief says ~0.62.</summary>
        public const float ShrinkMinScale = 0.62f;

        // ---- explosive timeline ----
        /// <summary>Normalised progress where the fuse ends and the pop starts (0..1).</summary>
        public const float ExplosivePopAt = 0.70f;
        /// <summary>Normalised progress where the pop ends and normal motion resumes (0..1).</summary>
        public const float ExplosivePopEnd = 0.82f;
        /// <summary>Character scale at the end of the fuse (swells from 1.0 to this).</summary>
        public const float ExplosiveFuseScale = 1.12f;
        /// <summary>Character scale right at the pop (squash), springing back to 1.0 by ExplosivePopEnd.</summary>
        public const float ExplosiveSquashScale = 0.86f;
        /// <summary>Burst sphere scale at the start of the pop.</summary>
        public const float ExplosiveBurstStartScale = 0.15f;
        /// <summary>Burst sphere scale at the end of the pop (ease-out grow).</summary>
        public const float ExplosiveBurstMaxScale = 2.20f;
        /// <summary>Burst sphere height above the character root (metres).</summary>
        public const float ExplosiveBurstHeight = 0.90f;
        /// <summary>Emission multiplier for the burst sphere's shared emissive material (glowColor * this).</summary>
        public const float ExplosiveBurstEmission = 3.0f;
        /// <summary>Max horizontal fuse jitter (metres).</summary>
        public const float ExplosiveJitterMetres = 0.03f;
        /// <summary>Fuse jitter frequency (Hz).</summary>
        public const float ExplosiveJitterHz = 7f;

        /// <summary>Normalised 0..1 progress of elapsed seconds through a duration. duration &lt;= 0 counts as finished (1).</summary>
        public static float Progress(float elapsed, float duration)
        {
            if (float.IsNaN(elapsed) || float.IsNaN(duration)) return 0f;
            if (duration <= 0f) return 1f;
            if (elapsed <= 0f) return 0f;
            if (elapsed >= duration) return 1f;
            return elapsed / duration;
        }

        /// <summary>
        /// Vertical hop offset in metres at normalised progress t01: one smooth arc that is 0 at
        /// t01 &lt;= 0 and t01 &gt;= 1, peaks at hopHeight at t01 = 0.5 and is 0 for hopHeight &lt;= 0.
        /// </summary>
        public static float Hop(float t01, float hopHeight)
        {
            if (float.IsNaN(t01) || float.IsNaN(hopHeight)) return 0f;
            if (hopHeight <= 0f) return 0f;
            if (t01 <= 0f || t01 >= 1f) return 0f;
            return hopHeight * (float)Math.Sin(Math.PI * t01);
        }

        // ------------------------------------------------------------------ effect id classification

        /// <summary>
        /// Wave B visual kind for an EffectData.id: "anti_gravity" / "shrinking" / "explosive"
        /// (trimmed, ordinal - Core ids are lower snake case); every other id, empty or null is
        /// None (legacy channels only; an unknown id is a safe no-op).
        /// </summary>
        public static EffectVisual ClassifyEffect(string effectId)
        {
            if (string.IsNullOrEmpty(effectId)) return EffectVisual.None;
            string id = effectId.Trim();
            if (id == AntiGravityEffectId) return EffectVisual.AntiGravity;
            if (id == ShrinkingEffectId) return EffectVisual.Shrinking;
            if (id == ExplosiveEffectId) return EffectVisual.Explosive;
            return EffectVisual.None;
        }

        // ------------------------------------------------------------------ anti_gravity

        /// <summary>
        /// anti_gravity float offset in metres at `elapsed` seconds into an effect of `duration`
        /// seconds: a smooth rise (sin(pi*t01), peak 0.30 m at mid-duration) plus a gentle bob
        /// (0.05 m * sin(2*pi*elapsed/4 s), faded in/out by the same sin envelope), clamped to
        /// [0, AntiGravityMaxFloat = 0.35]. 0 at elapsed &lt;= 0 and elapsed &gt;= duration, so the
        /// pose is continuous at both boundaries and the restore never pops.
        /// </summary>
        public static float AntiGravityOffset(float elapsed, float duration)
        {
            if (float.IsNaN(elapsed) || float.IsNaN(duration) || duration <= 0f) return 0f;
            if (elapsed <= 0f || elapsed >= duration) return 0f;
            float t01 = elapsed / duration;
            float envelope = (float)Math.Sin(Math.PI * t01);
            float rise = AntiGravityMaxRise * envelope;
            float bob = AntiGravityBobAmplitude * envelope * (float)Math.Sin(2.0 * Math.PI * elapsed / AntiGravityBobCycleSec);
            float y = rise + bob;
            if (y < 0f) return 0f;
            if (y > AntiGravityMaxFloat) return AntiGravityMaxFloat;
            return y;
        }

        /// <summary>
        /// anti_gravity gentle yaw in degrees at `elapsed` seconds: smoothstep 0 -> 360 over the
        /// duration (one slow turn, eased at both ends). Exactly 0 at elapsed &lt;= 0 and
        /// elapsed &gt;= duration (360 is the same orientation as 0, returning 0 keeps the
        /// boundary continuous mod 360).
        /// </summary>
        public static float AntiGravityYaw(float elapsed, float duration)
        {
            if (float.IsNaN(elapsed) || float.IsNaN(duration) || duration <= 0f) return 0f;
            if (elapsed <= 0f || elapsed >= duration) return 0f;
            float t01 = elapsed / duration;
            float smooth = t01 * t01 * (3f - 2f * t01);
            return AntiGravitySpinDegrees * smooth;
        }

        // ------------------------------------------------------------------ shrinking

        /// <summary>
        /// shrinking scale at normalised progress t01: 1.0 at t01 &lt;= 0 and t01 &gt;= 1, 0.62 at
        /// t01 = 0.5, sin²(pi*t01) ease in/out in between. Always in [ShrinkMinScale, 1]; NaN -> 1.
        /// </summary>
        public static float ShrinkScale(float t01)
        {
            if (float.IsNaN(t01) || t01 <= 0f || t01 >= 1f) return 1f;
            float s = (float)Math.Sin(Math.PI * t01);
            float pulse = s * s;
            return 1f - (1f - ShrinkMinScale) * pulse;
        }

        // ------------------------------------------------------------------ explosive

        /// <summary>
        /// Explosive phase at normalised progress t01 (clamped to 0..1; NaN -> 0):
        /// Fuse [0, 0.70), Pop [0.70, 0.82), After [0.82, 1].
        /// </summary>
        public static ExplosivePhase ExplosivePhaseOf(float t01)
        {
            float t = Clamp01(t01);
            if (t < ExplosivePopAt) return ExplosivePhase.Fuse;
            if (t < ExplosivePopEnd) return ExplosivePhase.Pop;
            return ExplosivePhase.After;
        }

        /// <summary>
        /// Character root scale during the explosive effect at normalised progress t01:
        ///   Fuse  (t01 &lt; 0.70): 1.0 -> 1.12 linear swelling;
        ///   Pop   [0.70, 0.82):  snaps to 0.86 (squash) and springs back linearly to 1.0;
        ///   After [0.82, 1]:    1.0 (rest pose).
        /// The jump 1.12 -> 0.86 at t01 = 0.70 is the pop beat. 1.0 at t01 &lt;= 0 and t01 &gt;= 1.
        /// </summary>
        public static float ExplosiveCharacterScale(float t01)
        {
            float t = Clamp01(t01);
            if (t < ExplosivePopAt)
            {
                float f = t / ExplosivePopAt;
                return 1f + (ExplosiveFuseScale - 1f) * f;
            }
            if (t < ExplosivePopEnd)
            {
                float p = (t - ExplosivePopAt) / (ExplosivePopEnd - ExplosivePopAt);
                return ExplosiveSquashScale + (1f - ExplosiveSquashScale) * p;
            }
            return 1f;
        }

        /// <summary>
        /// Burst sphere scale during the explosive effect at normalised progress t01: 0 outside the
        /// Pop window [0.70, 0.82); inside it eases out from 0.15 to 2.20 (0.15 + (2.20 - 0.15) *
        /// (1 - (1 - p)^2)). 0 before the pop and after it (the burst is destroyed at 0.82).
        /// </summary>
        public static float ExplosiveBurstScale(float t01)
        {
            float t = Clamp01(t01);
            if (t < ExplosivePopAt || t >= ExplosivePopEnd) return 0f;
            float p = (t - ExplosivePopAt) / (ExplosivePopEnd - ExplosivePopAt);
            float easeOut = 1f - (1f - p) * (1f - p);
            return ExplosiveBurstStartScale + (ExplosiveBurstMaxScale - ExplosiveBurstStartScale) * easeOut;
        }

        /// <summary>
        /// Horizontal fuse jitter offset in metres at `elapsed` seconds: 0 at elapsed &lt;= 0 and from
        /// the pop on (t01 &gt;= 0.70), otherwise 0.03 m * sin(pi * fuse progress) *
        /// sin(2*pi*7 Hz*elapsed) - a fast tremble that fades in and out over the fuse. |value| &lt;= 0.03.
        /// </summary>
        public static float ExplosiveJitter(float elapsed, float duration)
        {
            if (float.IsNaN(elapsed) || float.IsNaN(duration) || duration <= 0f) return 0f;
            if (elapsed <= 0f || elapsed >= duration) return 0f;
            float t01 = elapsed / duration;
            if (t01 >= ExplosivePopAt) return 0f;
            float fuseProgress = t01 / ExplosivePopAt;
            float envelope = (float)Math.Sin(Math.PI * fuseProgress);
            return ExplosiveJitterMetres * envelope * (float)Math.Sin(2.0 * Math.PI * ExplosiveJitterHz * elapsed);
        }

        private static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0f) return 0f;
            if (value >= 1f) return 1f;
            return value;
        }
    }
}
