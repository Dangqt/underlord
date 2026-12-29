using System;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Visual quality tier of a mixed bottle, derived from the locked shake quality
    /// (plan.html sec. 05: 0.8 / 1.0 / 1.2 -> ShakeStamp Miss / Good / Perfect).
    ///   Flat    (0.8) — dull amber-grey, no glow, lowest light
    ///   Solid   (1.0) — cream, faint sheen
    ///   Perfect (1.2) — bright gold, glow pulse
    /// </summary>
    public enum MixTier
    {
        Flat = 0,
        Solid = 1,
        Perfect = 2
    }

    /// <summary>Plain RGB (0..1) so the engine-free helper stays free of UnityEngine.Color.</summary>
    public struct MixRgb
    {
        public float R;
        public float G;
        public float B;

        public MixRgb(float r, float g, float b) { R = r; G = g; B = b; }
    }

    /// <summary>
    /// Pure, engine-free "feel" math for the still pour/shake minigame (no UnityEngine types, no
    /// BalanceConfig, no Core types) so the tactile polish can be unit-tested:
    ///   hit feedback  — Flash01 / PulseScale / WobbleDegrees (sweet-spot lock flash, band pulse,
    ///                   miss wobble) and ShakeBurstWave (the 0.35 s bottle shake)
    ///   phase weight  — BobOffset / SwayDegrees / EaseOutToward (pour sway + bob, eased release)
    ///   tiers         — TierFor / TierForPercent / TierForStamp / TierLabel / TierColor / TierTint /
    ///                   TierEmission / TierLightScale / TierLightColor (product colour + glow)
    ///   copy          — MissLine / FeedbackLine ("failed mixes should be funny, not punishing")
    ///
    /// Every function is deterministic, allocation-free and NaN-safe: bad / NaN / infinite input
    /// returns the neutral value (0 ring, factor 1, 0 degrees). Nothing here touches gameplay
    /// state, scoring or pricing; MixStation / ShakeTiming / MixCalculator keep owning those.
    /// </summary>
    public static class MixFeel
    {
        // ------------------------------------------------------------------ hit feedback timings (unscaled seconds)

        public const float PerfectFlashSeconds = 0.45f;
        public const float GoodFlashSeconds = 0.34f;
        public const float MissFlashSeconds = 0.42f;

        /// <summary>Extra scale of the bar / stamp pop at the lock frame (1 + amount at elapsed 0 -> 1).</summary>
        public const float PerfectPulseAmount = 0.10f;
        public const float GoodPulseAmount = 0.05f;

        /// <summary>Miss wobble: damped sine, 5 degrees at 10 Hz for 0.30 s.</summary>
        public const float WobbleSeconds = 0.30f;
        public const float WobbleAmplitudeDegrees = 5f;
        public const float WobbleFrequencyHz = 10f;
        /// <summary>Stamp text wobbles at this fraction of the meter's wobble so the two do not move as one block.</summary>
        public const float StampWobbleFactor = 0.6f;

        // ------------------------------------------------------------------ phase / weight motion

        /// <summary>Pour sway: gentle roll while liquid flows (±1.4 deg at 1.7 Hz), scaled by the eased sway amount.</summary>
        public const float PourSwayAmplitudeDegrees = 1.4f;
        public const float PourSwayFrequencyHz = 1.7f;
        /// <summary>Pour bob: gentle vertical bob while pouring (4 mm at 2.2 Hz), scaled by the eased sway amount.</summary>
        public const float PourBobAmplitude = 0.004f;
        public const float PourBobFrequencyHz = 2.2f;
        /// <summary>Half-life (s) of the exponential ease-out when the pour stops (sway/bob settle to rest).</summary>
        public const float SwayHalfLifeSeconds = 0.16f;

        // ------------------------------------------------------------------ tier palette (mirrors UiKit hexes)

        public const string TierFlatHex = "#B3A486";     // dull amber-grey
        public const string TierSolidHex = "#F5F1E6";    // cream (UiKit Cream)
        public const string TierPerfectHex = "#FFD27A";  // bright gold (UiKit Amber)

        /// <summary>How far the bottle tint moves from neutral white toward the tier colour.</summary>
        public const float FlatTintBlend = 0.55f;
        public const float SolidTintBlend = 0.25f;
        public const float PerfectTintBlend = 0.65f;
        /// <summary>Overall brightness multiplier of the tint: Flat is dulled, Solid/Perfect stay full.</summary>
        public const float FlatTintBrightness = 0.78f;
        public const float SolidTintBrightness = 1f;
        public const float PerfectTintBrightness = 1f;
        /// <summary>Emission multiplier written to _EmissionColor (Flat none, Solid faint sheen, Perfect glow).</summary>
        public const float FlatEmission = 0f;
        public const float SolidEmission = 0.10f;
        public const float PerfectEmission = 0.42f;

        // ------------------------------------------------------------------ flash palette

        public const string FlashPerfectHex = "#FFD27A"; // amber
        public const string FlashGoodHex = "#F5F1E6";    // cream
        public const string FlashMissHex = "#FF9A8C";    // red (UiKit Red)
        /// <summary>How much of the good bands also brighten on a Perfect hit (weaker companion flash).</summary>
        public const float PerfectCompanionWeight = 0.35f;
        /// <summary>How much of the perfect band brightens on a Good hit.</summary>
        public const float GoodCompanionWeight = 0.4f;

        // ------------------------------------------------------------------ funny miss copy

        /// <summary>Longest miss flavour line (chars) — fits the 24 pt subtitle under the stamp.</summary>
        public const int MaxMissLineChars = 40;

        private static readonly string[] MissLines =
        {
            "Ugly pour — still sells.",
            "Shaken like a paint mixer.",
            "House special. Label it artisanal.",
            "Smooth as gravel. Someone'll drink it.",
            "The cap did most of the shaking.",
            "A 'well' bottle, not a 'top shelf'.",
            "Local colour. Literally.",
            "Rustic. Bold. Mostly bourbon."
        };

        /// <summary>Number of miss flavour lines.</summary>
        public static int MissLineCount { get { return MissLines.Length; } }

        // ------------------------------------------------------------------ hit feedback functions

        /// <summary>
        /// Decaying 0..1 flash strength for elapsed seconds since the hit: 1 at elapsed 0 falling
        /// to 0 at <paramref name="duration"/> (quadratic ease-out: (1 - t)^2). Outside the window,
        /// NaN or a non-positive / infinite duration -> 0.
        /// </summary>
        public static float Flash01(float elapsed, float duration)
        {
            if (float.IsNaN(elapsed) || float.IsNaN(duration) || float.IsInfinity(duration) || duration <= 0f) return 0f;
            if (elapsed <= 0f) return 1f;   // hit frame (or slightly before): full flash
            if (elapsed >= duration) return 0f;
            float t = elapsed / duration;
            float k = 1f - t;
            return k * k;
        }

        /// <summary>
        /// Scale factor for the hit pop: starts at 1 + amount at elapsed 0 and settles to 1 at
        /// duration (1 + amount * Flash01). Outside the window / NaN -> 1. Negative amount is
        /// honoured (a squash instead of a pop), NaN amount counts as 0.
        /// </summary>
        public static float PulseScale(float elapsed, float duration, float amount)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount)) return 1f;
            return 1f + amount * Flash01(elapsed, duration);
        }

        /// <summary>Flash duration (s) for a lock stamp: Perfect 0.45, Good 0.34, Miss 0.42, None 0.</summary>
        public static float FlashSeconds(ShakeStamp stamp)
        {
            switch (stamp)
            {
                case ShakeStamp.Perfect: return PerfectFlashSeconds;
                case ShakeStamp.Good: return GoodFlashSeconds;
                case ShakeStamp.Miss: return MissFlashSeconds;
                default: return 0f;
            }
        }

        /// <summary>Scale pop amount for a lock stamp: Perfect 0.10, Good 0.05, Miss 0 (wobbles instead).</summary>
        public static float PulseAmount(ShakeStamp stamp)
        {
            switch (stamp)
            {
                case ShakeStamp.Perfect: return PerfectPulseAmount;
                case ShakeStamp.Good: return GoodPulseAmount;
                default: return 0f;
            }
        }

        /// <summary>True for the stamps that wobble instead of popping (Miss only).</summary>
        public static bool Wobbles(ShakeStamp stamp)
        {
            return stamp == ShakeStamp.Miss;
        }

        /// <summary>
        /// Damped wobble in degrees for elapsed seconds after a miss: amplitude * sin(2*pi*f*elapsed)
        /// * (1 - t)^2, 0 outside [0, duration). NaN / bad args -> 0.
        /// </summary>
        public static float WobbleDegrees(float elapsed, float duration, float amplitudeDegrees, float frequencyHz)
        {
            if (float.IsNaN(elapsed) || float.IsNaN(duration) || float.IsNaN(amplitudeDegrees) || float.IsNaN(frequencyHz)) return 0f;
            if (float.IsInfinity(elapsed) || float.IsInfinity(duration) || float.IsInfinity(amplitudeDegrees) || float.IsInfinity(frequencyHz)) return 0f;
            if (duration <= 0f || elapsed < 0f || elapsed >= duration) return 0f;
            float t = elapsed / duration;
            float k = 1f - t;
            return amplitudeDegrees * (float)Math.Sin(2.0 * Math.PI * frequencyHz * elapsed) * k * k;
        }

        /// <summary>Miss wobble with the default feel (5 deg, 10 Hz, 0.30 s).</summary>
        public static float WobbleDegrees(float elapsed)
        {
            return WobbleDegrees(elapsed, WobbleSeconds, WobbleAmplitudeDegrees, WobbleFrequencyHz);
        }

        /// <summary>Unit-ish wave of the 0.35 s bottle shake burst: sin(2*pi*f*t). NaN -> 0.</summary>
        public static float ShakeBurstWave(float t, float frequencyHz)
        {
            if (float.IsNaN(t) || float.IsNaN(frequencyHz) || float.IsInfinity(t) || float.IsInfinity(frequencyHz)) return 0f;
            return (float)Math.Sin(2.0 * Math.PI * frequencyHz * t);
        }

        // ------------------------------------------------------------------ phase / weight functions

        /// <summary>Vertical bob in metres: amplitude * sin(2*pi*f*t). NaN -> 0.</summary>
        public static float BobOffset(float t, float amplitude, float frequencyHz)
        {
            if (float.IsNaN(t) || float.IsNaN(amplitude) || float.IsNaN(frequencyHz)) return 0f;
            if (float.IsInfinity(t) || float.IsInfinity(amplitude) || float.IsInfinity(frequencyHz)) return 0f;
            if (amplitude == 0f) return 0f;
            return amplitude * (float)Math.Sin(2.0 * Math.PI * frequencyHz * t);
        }

        /// <summary>Pour bob with the default feel (4 mm at 2.2 Hz), scaled by amount01 (clamped 0..1).</summary>
        public static float BobOffset(float t, float amount01)
        {
            return BobOffset(t, PourBobAmplitude * Clamp01(amount01), PourBobFrequencyHz);
        }

        /// <summary>Pour sway roll in degrees: amount01 (0..1) * ±1.4 deg * sin(2*pi*1.7*t). NaN -> 0.</summary>
        public static float SwayDegrees(float t, float amount01)
        {
            if (float.IsNaN(t) || float.IsNaN(amount01)) return 0f;
            if (float.IsInfinity(t) || float.IsInfinity(amount01)) return 0f;
            return Clamp01(amount01) * PourSwayAmplitudeDegrees * (float)Math.Sin(2.0 * Math.PI * PourSwayFrequencyHz * t);
        }

        /// <summary>
        /// Exponential ease-out toward a target, frame-rate independent: returns
        /// target + (current - target) * 2^(-dt / halfLife). dt &lt;= 0 / NaN -> current unchanged;
        /// a NaN / infinite / non-positive half-life snaps to target; current == target stays exact.
        /// </summary>
        public static float EaseOutToward(float current, float target, float dt, float halfLifeSeconds)
        {
            if (float.IsNaN(current)) return float.IsNaN(target) ? 0f : target;
            if (float.IsNaN(target)) return current;
            if (float.IsNaN(dt) || dt <= 0f) return current;
            if (float.IsNaN(halfLifeSeconds) || float.IsInfinity(halfLifeSeconds) || halfLifeSeconds <= 0f) return target;
            if (current == target) return target;
            float k = (float)Math.Pow(2.0, -(double)dt / halfLifeSeconds);
            if (k < 0f) k = 0f;
            if (k > 1f) k = 1f;
            float next = target + (current - target) * k;
            // Snap sub-epsilon residuals so a settled pour is exactly at rest.
            if (Math.Abs(next - target) <= 1e-5f) return target;
            return next;
        }

        // ------------------------------------------------------------------ quality tiers

        /// <summary>
        /// Tier for a shake quality value (plan.html: 0.8 low / 1.0 standard / 1.2 high): below the
        /// 0.9 midpoint -> Flat, below the 1.1 midpoint -> Solid, otherwise Perfect. NaN / &lt;= 0 -> Flat.
        /// </summary>
        public static MixTier TierFor(float quality)
        {
            if (float.IsNaN(quality) || quality <= 0f) return MixTier.Flat;
            if (quality < 0.9f) return MixTier.Flat;
            if (quality < 1.1f) return MixTier.Solid;
            return MixTier.Perfect;
        }

        /// <summary>Tier for a quality percent as MixStation.ShakeLocked reports it (80 / 100 / 120): &lt; 90 Flat, &lt; 110 Solid, else Perfect.</summary>
        public static MixTier TierForPercent(float qualityPercent)
        {
            if (float.IsNaN(qualityPercent)) return MixTier.Flat;
            return TierFor(qualityPercent / 100f);
        }

        /// <summary>Tier for a lock stamp: Perfect -> Perfect, Good -> Solid, Miss / None -> Flat.</summary>
        public static MixTier TierForStamp(ShakeStamp stamp)
        {
            switch (stamp)
            {
                case ShakeStamp.Perfect: return MixTier.Perfect;
                case ShakeStamp.Good: return MixTier.Solid;
                default: return MixTier.Flat;
            }
        }

        /// <summary>"Flat" / "Solid" / "Perfect" (HUD stamp / product label word).</summary>
        public static string TierLabel(MixTier tier)
        {
            switch (tier)
            {
                case MixTier.Perfect: return "Perfect";
                case MixTier.Solid: return "Solid";
                default: return "Flat";
            }
        }

        /// <summary>Hex colour of the tier (bottle tint / label): Flat #B3A486, Solid #F5F1E6, Perfect #FFD27A.</summary>
        public static string TierHex(MixTier tier)
        {
            switch (tier)
            {
                case MixTier.Perfect: return TierPerfectHex;
                case MixTier.Solid: return TierSolidHex;
                default: return TierFlatHex;
            }
        }

        /// <summary>RGB of the tier colour (Flat dull amber-grey, Solid cream, Perfect gold).</summary>
        public static MixRgb TierColor(MixTier tier)
        {
            switch (tier)
            {
                case MixTier.Perfect: return new MixRgb(1f, 0.82353f, 0.47843f);       // #FFD27A
                case MixTier.Solid: return new MixRgb(0.96078f, 0.94510f, 0.90196f);   // #F5F1E6
                default: return new MixRgb(0.70196f, 0.64314f, 0.52549f);              // #B3A486
            }
        }

        /// <summary>Blend (0..1) of white -> tier colour used by the bottle tint.</summary>
        public static float TierTintBlend(MixTier tier)
        {
            switch (tier)
            {
                case MixTier.Perfect: return PerfectTintBlend;
                case MixTier.Solid: return SolidTintBlend;
                default: return FlatTintBlend;
            }
        }

        /// <summary>
        /// Final multiplicative bottle tint (MaterialPropertyBlock _BaseColor/_Color): blend from
        /// white toward the tier colour by TierTintBlend, times the tier brightness. Flat is duller
        /// and darker, Solid near-neutral cream, Perfect warm gold.
        /// </summary>
        public static MixRgb TierTint(MixTier tier)
        {
            MixRgb c = TierColor(tier);
            float blend = TierTintBlend(tier);
            float brightness;
            switch (tier)
            {
                case MixTier.Perfect: brightness = PerfectTintBrightness; break;
                case MixTier.Solid: brightness = SolidTintBrightness; break;
                default: brightness = FlatTintBrightness; break;
            }
            MixRgb white = new MixRgb(1f, 1f, 1f);
            MixRgb mixed = Blend(white, c, blend);
            return new MixRgb(Clamp01(mixed.R * brightness), Clamp01(mixed.G * brightness), Clamp01(mixed.B * brightness));
        }

        /// <summary>Emission multiplier of the tier (Flat 0, Solid 0.10, Perfect 0.42).</summary>
        public static float TierEmission(MixTier tier)
        {
            switch (tier)
            {
                case MixTier.Perfect: return PerfectEmission;
                case MixTier.Solid: return SolidEmission;
                default: return FlatEmission;
            }
        }

        /// <summary>
        /// Optional quality light intensity multiplier for a tier at a 0..1 lock pulse: Flat dims
        /// (0.85), Solid rests at 1.0 and pulses +0.15, Perfect rests at 1.10 and pulses +0.55.
        /// </summary>
        public static float TierLightScale(MixTier tier, float pulse01)
        {
            float p = Clamp01(pulse01);
            switch (tier)
            {
                case MixTier.Perfect: return 1.10f + 0.55f * p;
                case MixTier.Solid: return 1.0f + 0.15f * p;
                default: return 0.85f;
            }
        }

        /// <summary>Quality light colour: base light colour blended toward the tier colour (TierTintBlend).</summary>
        public static MixRgb TierLightColor(MixTier tier, MixRgb baseColor)
        {
            return Blend(baseColor, TierColor(tier), TierTintBlend(tier));
        }

        // ------------------------------------------------------------------ flash colour

        /// <summary>Flash colour for a lock stamp: Perfect amber #FFD27A, Good cream #F5F1E6, Miss red #FF9A8C, None white.</summary>
        public static MixRgb FlashColor(ShakeStamp stamp)
        {
            switch (stamp)
            {
                case ShakeStamp.Perfect: return new MixRgb(1f, 0.82353f, 0.47843f);      // #FFD27A
                case ShakeStamp.Good: return new MixRgb(0.96078f, 0.94510f, 0.90196f);   // #F5F1E6
                case ShakeStamp.Miss: return new MixRgb(1f, 0.60392f, 0.54902f);         // #FF9A8C
                default: return new MixRgb(1f, 1f, 1f);
            }
        }

        /// <summary>Hex string of the lock flash colour (Perfect #FFD27A, Good #F5F1E6, Miss #FF9A8C, None #FFFFFF).</summary>
        public static string FlashHex(ShakeStamp stamp)
        {
            switch (stamp)
            {
                case ShakeStamp.Perfect: return FlashPerfectHex;
                case ShakeStamp.Good: return FlashGoodHex;
                case ShakeStamp.Miss: return FlashMissHex;
                default: return "#FFFFFF";
            }
        }

        // ------------------------------------------------------------------ funny miss copy

        /// <summary>
        /// Deterministic miss flavour line (index = seed mod MissLineCount, negative seeds wrap).
        /// Lines are short, funny, and never punish the player ("Ugly pour — still sells.").
        /// </summary>
        public static string MissLine(int seed)
        {
            int i = ((seed % MissLines.Length) + MissLines.Length) % MissLines.Length;
            return MissLines[i];
        }

        /// <summary>Miss flavour line varied by the consecutive-miss streak as well as the seed.</summary>
        public static string MissLine(int seed, int streak)
        {
            int s = streak < 0 ? 0 : streak;
            if (s > 1000) s = 1000;
            return MissLine(seed + s * 3);
        }

        /// <summary>
        /// Flavour line shown under the result stamp: Miss -> a funny MissLine(seed); Perfect / Good /
        /// None -> "" (their stamp text stays exactly as MinigameHudFormat.StampText formats it).
        /// </summary>
        public static string FeedbackLine(ShakeStamp stamp, int seed)
        {
            return stamp == ShakeStamp.Miss ? MissLine(seed) : "";
        }

        /// <summary>True when the feedback line is shown for this stamp (Miss only).</summary>
        public static bool HasFeedbackLine(ShakeStamp stamp)
        {
            return stamp == ShakeStamp.Miss;
        }

        // ------------------------------------------------------------------ small shared helpers

        /// <summary>Linear blend a -> b by t (clamped 0..1): a + (b - a) * t; NaN t counts as 0.</summary>
        public static MixRgb Blend(MixRgb a, MixRgb b, float t)
        {
            float u = Clamp01(t);
            return new MixRgb(a.R + (b.R - a.R) * u, a.G + (b.G - a.G) * u, a.B + (b.B - a.B) * u);
        }

        /// <summary>Clamp to 0..1; NaN / negative -> 0, above 1 -> 1.</summary>
        public static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }
}
