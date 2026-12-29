using System;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free envelope for the HUD heat / wanted pulse: when the current-city heat rises
    /// (HudController's HUD_Heat readout) or the law-status tier escalates (LawStatusHudUI's
    /// HUD_LawChip: clear -> investigating -> wanted -> wanted_dead_or_alive / under_arrest), the
    /// widget plays one deterministic 0.6 s pulse instead of snapping. BCL only (namespace
    /// Underlord.UI, UL.Gameplay assembly like the other *Format helpers); no UnityEngine types,
    /// EditMode-testable (Tools/WarRoomVerifier fixture HudCounterTests).
    ///
    /// Envelope Pulse(elapsed, duration): 0 at 0, eases up (smoothstep) to 1 at PulsePeakFraction
    /// (0.2) of duration, eases back down to 0 at duration, 0 outside [0, duration]. The widget
    /// maps it to colour (Color.Lerp(base, hot, pulse)) and scale (Scale01 = 1 + 0.05 * pulse).
    /// No pulse on a decrease/steady value: ShouldPulse(prev, next) is strictly greater.
    /// Reduced motion (camera bob off) is checked by the widget (UiTransitionFormat.ReducedMotion);
    /// it skips the pulse entirely, so nothing here needs a reduce flag.
    /// </summary>
    public static class HeatPulseFormat
    {
        /// <summary>Pulse length in unscaled seconds.</summary>
        public const float PulseDuration = 0.6f;
        /// <summary>Scale gain at the pulse peak: localScale = 1 + PulseScaleGain * pulse (1.05 max).</summary>
        public const float PulseScaleGain = 0.05f;
        /// <summary>Fraction of the duration spent rising to the peak (0.2 = 0.12 s attack, 0.48 s decay).</summary>
        public const float PulsePeakFraction = 0.2f;

        public const int TierClear = 0;
        public const int TierInvestigating = 1;
        public const int TierWanted = 2;
        public const int TierWantedDeadOrAlive = 3;
        public const int TierUnderArrest = 4;

        /// <summary>Clamp to 0..1; NaN or negative -&gt; 0, at/above 1 -&gt; 1.</summary>
        public static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0f) return 0f;
            return value >= 1f ? 1f : value;
        }

        /// <summary>Smoothstep 3t^2 - 2t^3 on t clamped 0..1 (0 -&gt; 0, 0.5 -&gt; 0.5, 1 -&gt; 1).</summary>
        public static float SmoothStep(float t)
        {
            float x = Clamp01(t);
            return x * x * (3f - 2f * x);
        }

        /// <summary>
        /// Pulse envelope 0..1 for elapsedSeconds inside a pulse lasting durationSeconds: 0 at/before
        /// 0, rises to 1 at PulsePeakFraction * duration, decays to 0 at duration, 0 afterwards.
        /// NaN elapsed or NaN/non-positive duration -&gt; 0.
        /// </summary>
        public static float Pulse(float elapsedSeconds, float durationSeconds)
        {
            if (float.IsNaN(elapsedSeconds) || float.IsNaN(durationSeconds) || durationSeconds <= 0f) return 0f;
            if (elapsedSeconds <= 0f || elapsedSeconds >= durationSeconds) return 0f;
            float t = elapsedSeconds / durationSeconds;
            const float peak = PulsePeakFraction;
            if (t < peak) return SmoothStep(t / peak);
            return SmoothStep(1f - (t - peak) / (1f - peak));
        }

        /// <summary>Envelope for the default PulseDuration (0.6 s).</summary>
        public static float Pulse(float elapsedSeconds)
        {
            return Pulse(elapsedSeconds, PulseDuration);
        }

        /// <summary>Scale multiplier for a pulse amount: 1 + 0.05 * clamp01(pulse) (1 at rest, 1.05 at peak); NaN -&gt; 1.</summary>
        public static float Scale01(float pulse)
        {
            return 1f + PulseScaleGain * Clamp01(pulse);
        }

        /// <summary>True when the value rose strictly (heat increase / tier escalation); equal or lower -&gt; false (no pulse).</summary>
        public static bool ShouldPulse(int previousHeat, int nextHeat, int previousTier, int nextTier)
        {
            return nextHeat > previousHeat || nextTier > previousTier;
        }

        /// <summary>Heat-only overload: strictly greater heat than the previous reading.</summary>
        public static bool ShouldPulse(int previousHeat, int nextHeat)
        {
            return nextHeat > previousHeat;
        }

        /// <summary>
        /// Law-status tier of an investigation state id: clear/unknown 0, investigating 1, wanted 2,
        /// wanted_dead_or_alive 3, under_arrest 4 (uses LawStatusFormat.NormalizeState; null-safe).
        /// </summary>
        public static int StateTier(string stateName)
        {
            switch (LawStatusFormat.NormalizeState(stateName))
            {
                case InvestigationStates.Investigating: return TierInvestigating;
                case InvestigationStates.Wanted: return TierWanted;
                case InvestigationStates.WantedDeadOrAlive: return TierWantedDeadOrAlive;
                case InvestigationStates.UnderArrest: return TierUnderArrest;
                default: return TierClear;
            }
        }
    }
}
