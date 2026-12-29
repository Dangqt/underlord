using System;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Pure weather / mood rules for the street atmosphere (BCL only, no UnityEngine; unit-tested
    /// offline by Tests/EditMode/WeatherMoodTests.cs through Tools/WarRoomVerifier and used by
    /// AtmosphereMoodRunner). Everything here is deterministic: the same arguments always give
    /// the same number, so the runtime runner can evaluate it on a slow 10 Hz tick without any
    /// stored simulation state.
    ///
    /// Phase convention = normalized time of day of DayNightLightingRig.TimeOfDay01:
    /// 0.00 = midnight, 0.30 = dusk reference, 0.55 = noon, 0.75 = evening dusk, 1.00 wraps to 0.00.
    ///
    ///   Wetness(phase01, heat01)      puddle dampness 0.15..1: night 0.60, dusk peak 0.85,
    ///                                 noon low 0.35, smoothstep between keys, wraps exactly;
    ///                                 heat multiplies by (1 - 0.18 * heat01) (hotter = slightly drier).
    ///   Drizzle(phase01, seed)        slow cyclic shower 0..1: 2 showers per day, each a smooth
    ///                                 rise / hold / fall bump (~35 % of a half-day cycle), shifted by
    ///                                 a hash of the seed; mostly 0.
    ///   EffectiveWetness(...)         Wetness + ShowerBoost * Drizzle * (1 - Wetness), clamped:
    ///                                 the value AtmosphereMoodRunner pushes to the puddle _Wetness.
    ///   LampFlicker(time, index, amt) multiplier ~1 with rare smooth dips (sin^2 burst, slot 9 s,
    ///                                 16 % chance per slot, 0.30..0.70 s long, depth 0.6..1.0 x amt),
    ///                                 hash-based per index; never below 0.55 (amount clamped 0..0.45).
    ///   NeonFlicker(time, index, amt) livelier neon twin (slot 4.5 s, 30 % chance, 0.10..0.42 s),
    ///                                 same 0.55 floor.
    ///   NeonPulse(time, index)        gentle neon breathing 1 +/- 3 % at 0.45..0.70 Hz per-index
    ///                                 frequency / phase (0.97..1.03).
    ///   Evening01(phase01)            SkyboxBlend night + dusk weight (0 at noon, 1 at dusk / night).
    ///   LampFlickerAmount(...)        0..0.36: 0.06 day .. 0.30 evening + up to 0.06 with heat.
    ///   NeonFlickerAmount(...)        0..0.45: 0.10 day .. 0.42 evening + up to 0.03 with heat.
    /// NaN / infinity inputs are sanitised (phase -> 0 = midnight, heat -> 0, time -> steady 1).
    /// </summary>
    public static class WeatherMood
    {
        // ---- wetness (puddles) ----
        public const float MinWetness = 0.15f;
        public const float MaxWetness = 1.0f;
        public const float DayWetness = 0.35f;
        public const float DuskWetness = 0.85f;
        public const float NightWetness = 0.60f;
        public const float DuskPhase = 0.30f;
        public const float NoonPhase = 0.55f;
        /// <summary>At heat01 = 1 the base dampness is multiplied by (1 - 0.18) = 0.82 (slightly drier).</summary>
        public const float HeatDryFactor = 0.18f;
        /// <summary>Lift a full shower adds toward 1: wet + 0.25 * drizzle * (1 - wet).</summary>
        public const float ShowerBoost = 0.25f;
        public const int DrizzleCyclesPerDay = 2;
        public const int DefaultDrizzleSeed = 1337;

        // ---- flicker ----
        /// <summary>Flicker multipliers never drop below this (amounts are clamped to 1 - 0.55 = 0.45).</summary>
        public const float MinFlickerMultiplier = 0.55f;
        public const float MaxFlickerDepth = 1.0f - MinFlickerMultiplier;
        public const float LampFlickerSlotSeconds = 9.0f;
        public const float LampFlickerChance = 0.16f;
        public const float LampDipMinSeconds = 0.30f;
        public const float LampDipMaxSeconds = 0.70f;
        public const float NeonFlickerSlotSeconds = 4.5f;
        public const float NeonFlickerChance = 0.30f;
        public const float NeonDipMinSeconds = 0.10f;
        public const float NeonDipMaxSeconds = 0.42f;

        // ---- neon pulse ----
        public const float NeonPulseAmplitude = 0.03f;
        public const float NeonPulseMin = 0.97f;
        public const float NeonPulseMax = 1.03f;
        public const float NeonPulseBaseHz = 0.45f;
        public const float NeonPulseHzJitter = 0.25f;

        // ---- flicker amounts (evening stronger) ----
        public const float LampAmountDay = 0.06f;
        public const float LampAmountEvening = 0.30f;
        public const float LampAmountHeat = 0.06f;
        public const float NeonAmountDay = 0.10f;
        public const float NeonAmountEvening = 0.42f;
        public const float NeonAmountHeat = 0.03f;

        // Wetness key frames: midnight 0.60 (night held 0.00..0.10), dusk peak 0.85 at 0.30,
        // noon low 0.35 (held 0.55..0.65), evening ramp back up to night 0.60 at 1.00 == 0.00.
        private static readonly float[] WetnessPhases = { 0.00f, 0.10f, 0.30f, 0.45f, 0.55f, 0.65f, 0.80f, 0.90f, 1.00f };
        private static readonly float[] WetnessValues = { NightWetness, NightWetness, DuskWetness, 0.55f, DayWetness, DayWetness, 0.50f, NightWetness, NightWetness };

        private const double TwoPi = Math.PI * 2.0;

        /// <summary>Wraps a phase into 0..1 (NaN / infinity -> 0 = midnight).</summary>
        public static float Wrap01(float phase01)
        {
            return SkyboxBlend.Wrap01(phase01);
        }

        // =====================================================================================================
        //  WETNESS
        // =====================================================================================================

        /// <summary>
        /// Puddle wetness 0..1 from the normalized time of day and Heat 0..1: night 0.60, dusk peak
        /// 0.85 at phase 0.30, noon low 0.35 at 0.55, smoothstep between keys (wraps exactly at 0/1),
        /// multiplied by (1 - HeatDryFactor * heat01) and clamped to MinWetness..MaxWetness.
        /// </summary>
        public static float Wetness(float phase01, float heat01)
        {
            float t = Wrap01(phase01);
            float heat = Clamp01Safe(heat01);
            float baseWet = SampleWetnessKeys(t);
            float w = baseWet * (1f - HeatDryFactor * heat);
            return Clamp(w, MinWetness, MaxWetness);
        }

        private static float SampleWetnessKeys(float t)
        {
            int n = WetnessPhases.Length;
            if (t <= WetnessPhases[0]) return WetnessValues[0];
            for (int i = 1; i < n; i++)
            {
                if (t <= WetnessPhases[i])
                {
                    float span = WetnessPhases[i] - WetnessPhases[i - 1];
                    float x = span <= 0f ? 1f : (t - WetnessPhases[i - 1]) / span;
                    return Lerp(WetnessValues[i - 1], WetnessValues[i], Smooth01(x));
                }
            }
            return WetnessValues[n - 1];
        }

        /// <summary>
        /// Slow cyclic shower 0..1 (deterministic per seed): DrizzleCyclesPerDay cycles per day, each
        /// with a smooth rise (0.55..0.68), hold (0.68..0.80) and fall (0.80..0.90) bump; the rest of
        /// the cycle is 0. The seed hashes the cycle offset so different seeds rain at different times.
        /// Wraps exactly at phase 0 / 1.
        /// </summary>
        public static float Drizzle(float phase01, int seed)
        {
            float t = Wrap01(phase01);
            float offset = Hash01(seed, 17);
            float x = t * DrizzleCyclesPerDay + offset;
            x = x - (float)Math.Floor(x);
            float rise = Smooth01((x - 0.55f) / 0.13f);
            float fall = 1f - Smooth01((x - 0.80f) / 0.10f);
            return Clamp01(rise * fall);
        }

        /// <summary>
        /// Wetness including the slow cyclic shower: Wetness + ShowerBoost * Drizzle * (1 - Wetness),
        /// clamped to MinWetness..MaxWetness. This is the value the runner writes to _Wetness.
        /// </summary>
        public static float EffectiveWetness(float phase01, float heat01, int seed)
        {
            float wet = Wetness(phase01, heat01);
            float drizzle = Drizzle(phase01, seed);
            float w = wet + ShowerBoost * drizzle * (1f - wet);
            return Clamp(w, MinWetness, MaxWetness);
        }

        // =====================================================================================================
        //  EVENING WEIGHT + FLICKER AMOUNTS
        // =====================================================================================================

        /// <summary>Evening / night weight 0..1: 1 - SkyboxBlend day weight (0 at noon, 1 at dusk and night, smooth wrap).</summary>
        public static float Evening01(float phase01)
        {
            float wDay, wDusk, wNight;
            SkyboxBlend.Weights(phase01, out wDay, out wDusk, out wNight);
            return Clamp01(1f - wDay);
        }

        /// <summary>Streetlamp flicker depth 0..0.36: Lerp(0.06, 0.30, evening) + 0.06 * heat (capped at 0.45).</summary>
        public static float LampFlickerAmount(float phase01, float heat01)
        {
            float evening = Evening01(phase01);
            float heat = Clamp01Safe(heat01);
            float amount = Lerp(LampAmountDay, LampAmountEvening, evening) + LampAmountHeat * heat;
            return Clamp(amount, 0f, MaxFlickerDepth);
        }

        /// <summary>Neon flicker depth 0..0.45: Lerp(0.10, 0.42, evening) + 0.03 * heat (capped at 0.45).</summary>
        public static float NeonFlickerAmount(float phase01, float heat01)
        {
            float evening = Evening01(phase01);
            float heat = Clamp01Safe(heat01);
            float amount = Lerp(NeonAmountDay, NeonAmountEvening, evening) + NeonAmountHeat * heat;
            return Clamp(amount, 0f, MaxFlickerDepth);
        }

        // =====================================================================================================
        //  FLICKER / PULSE MULTIPLIERS (around 1.0)
        // =====================================================================================================

        /// <summary>
        /// Streetlamp emission multiplier (~1.0, never below 0.55): rare smooth dips — one deterministic
        /// hash slot every LampFlickerSlotSeconds, LampFlickerChance probability, 0.30..0.70 s long
        /// sin^2 burst, depth 0.6..1.0 of the clamped amount. amount 0 (or NaN time) -> exactly 1.
        /// </summary>
        public static float LampFlicker(float time, int index, float amount)
        {
            return Flicker(time, index, amount, LampFlickerSlotSeconds, LampFlickerChance, LampDipMinSeconds, LampDipMaxSeconds, 11);
        }

        /// <summary>
        /// Neon emission multiplier (~1.0, never below 0.55): livelier than LampFlicker — a hash slot
        /// every 4.5 s, 30 % chance, 0.10..0.42 s burst, depth 0.6..1.0 of the clamped amount.
        /// </summary>
        public static float NeonFlicker(float time, int index, float amount)
        {
            return Flicker(time, index, amount, NeonFlickerSlotSeconds, NeonFlickerChance, NeonDipMinSeconds, NeonDipMaxSeconds, 29);
        }

        private static float Flicker(float time, int index, float amount, float slotSeconds, float chance, float minDur, float maxDur, int salt)
        {
            if (float.IsNaN(time) || float.IsInfinity(time)) return 1f;
            float depth = Clamp(amount, 0f, MaxFlickerDepth);
            if (depth <= 0f) return 1f;
            if (slotSeconds <= 0f) return 1f;

            double t = time;
            double slotIndex = Math.Floor(t / slotSeconds);
            long k = (long)slotIndex;
            double local = t - slotIndex * slotSeconds;

            float roll = Hash01(index, salt, k);
            if (roll >= chance) return 1f;

            float hStart = Hash01(index, salt + 1, k);
            float hDur = Hash01(index, salt + 2, k);
            float hDepth = Hash01(index, salt + 3, k);
            float dur = Lerp(minDur, maxDur, hDur);
            float slack = slotSeconds - dur;
            if (slack < 0f) slack = 0f;
            float start = hStart * slack;
            float u = (float)((local - start) / dur);
            if (u <= 0f || u >= 1f) return 1f;

            float s = (float)Math.Sin(Math.PI * u);
            float envelope = s * s;                         // smooth 0 -> 1 -> 0 burst
            float scale = 0.6f + 0.4f * hDepth;             // 0.6..1.0 of the amount
            float mult = 1f - depth * scale * envelope;
            return Clamp(mult, MinFlickerMultiplier, 1f);
        }

        /// <summary>
        /// Gentle neon breathing multiplier around 1.0: 1 + 0.03 * sin(2*pi*hz*time + phase),
        /// hz = 0.45..0.70 per index, phase hashed per index; bounded 0.97..1.03; NaN time -> 1.
        /// </summary>
        public static float NeonPulse(float time, int index)
        {
            if (float.IsNaN(time) || float.IsInfinity(time)) return 1f;
            float hz = NeonPulseBaseHz + NeonPulseHzJitter * Hash01(index, 43);
            float phase = (float)(TwoPi * Hash01(index, 47));
            float v = 1f + NeonPulseAmplitude * (float)Math.Sin(TwoPi * hz * time + phase);
            return Clamp(v, NeonPulseMin, NeonPulseMax);
        }

        // =====================================================================================================
        //  HELPERS
        // =====================================================================================================

        private static float Hash01(int index, int salt)
        {
            return Hash01(index, salt, 0L);
        }

        /// <summary>Deterministic 24-bit hash in 0..1 from (index, salt, slot): splitmix-style 64-bit mixer.</summary>
        private static float Hash01(int index, int salt, long k)
        {
            ulong x = (ulong)(uint)index * 0x9E3779B97F4A7C15UL
                    ^ (ulong)(uint)salt * 0xC2B2AE3D27D4EB4FUL
                    ^ (ulong)k * 0x165667B19E3779F9UL;
            x ^= x >> 33;
            x *= 0xFF51AFD7ED558CCDUL;
            x ^= x >> 33;
            x *= 0xC4CEB9FE1A85EC53UL;
            x ^= x >> 33;
            return (x >> 40) * (1f / 16777216f);
        }

        private static float Clamp01Safe(float v)
        {
            if (float.IsNaN(v) || v <= 0f) return 0f;
            if (v >= 1f) return 1f;
            return v;
        }

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        /// <summary>Hermite smoothstep 0..1 with x clamped to 0..1 (NaN -> 0).</summary>
        private static float Smooth01(float x)
        {
            if (float.IsNaN(x) || x <= 0f) return 0f;
            if (x >= 1f) return 1f;
            return x * x * (3f - 2f * x);
        }

        private static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }
    }
}
