using System;

namespace Underlord.UI
{
    /// <summary>
    /// One frame of the screen-edge law vignette: tint (R/G/B 0..1), edge alpha (0..1), the law tier
    /// it was evaluated for and whether a fresh flush currently dominates the steady/breathing body.
    /// Plain data, no engine types.
    /// </summary>
    public struct EdgePulse
    {
        public float R;
        public float G;
        public float B;
        public float A;
        public int Tier;
        public int Tone;
        public bool Flush;
    }

    /// <summary>
    /// Pure, engine-free maths for the subtle screen-edge crimson / blue vignette that LawStatusHudUI
    /// paints while the player is under investigation, wanted or under arrest. BCL only (namespace
    /// Underlord.UI, UL.Gameplay assembly like the other *Format helpers); no UnityEngine types,
    /// EditMode-testable (Tools/WarRoomVerifier fixture HudPolishTests).
    ///
    /// Tiers reuse HeatPulseFormat.StateTier / InvestigationStates semantics:
    ///   0 clear             -> alpha 0, no tint (always, even while a flush is still running)
    ///   1 investigating     -> cool blue, steady thin alpha Lerp(0.05, 0.08, heat01), no breathing
    ///   2 wanted            -> crimson, slow breathing 1.0 Hz between 0.10 and 0.16
    ///   3 wanted_dead_alive -> crimson, same 1.0 Hz breathing band
    ///   4 under_arrest      -> cool blue (police lights), breathing 1.2 Hz in the same 0.10..0.16 band
    ///
    /// Breathing: breath01 = 0.5 - 0.5 * cos(2*pi*hz*t) (0 at t = 0 -> trough, 1 at half a period),
    /// alpha = WantedMinAlpha + (WantedMaxAlpha - WantedMinAlpha) * breath01 * weight, where
    /// weight = Lerp(MinHeatAmplitude 0.6, 1, heat01): heat 0 gives a 0.10..0.136 pulse, heat 1 the full
    /// 0.10..0.16 band. The alpha never leaves [0.10, 0.16] for wanted / under arrest, whatever heat01 is.
    ///
    /// Flush: when the tier escalates INTO wanted or above (ShouldFlush(previousTier, nextTier) =
    /// nextTier > previousTier &amp;&amp; nextTier >= wanted; also covers a fresh under_arrest), the widget
    /// restarts the flush clock. Flush01(elapsed) = 1 at 0, smoothsteps down to 0 at FlushSeconds (0.5 s);
    /// flush alpha = FlushAlpha (0.35) * Flush01(elapsed). Final alpha = max(body, flush alpha), so the
    /// flush peaks at ~0.35 and decays into the breathing body without ever exceeding 0.35.
    ///
    /// Reduced motion (camera bob off, UiTransitionFormat.ReducedMotion): no breathing and no flush —
    /// investigating keeps its steady thin alpha, wanted / under arrest hold ReducedMotionAlpha (0.12),
    /// clear stays 0.
    ///
    /// NaN safety: NaN/Infinity seconds -> breath 0 (trough); NaN / +Infinity flush elapsed -> flush 0
    /// (finished); NaN heat01 -> 0; tier is clamped to 0..4 (negative / unknown -> clear). Every output
    /// is finite.
    /// </summary>
    public static class ScreenEdgePulseFormat
    {
        // ------------------------------------------------------------------ alpha constants

        /// <summary>Thin steady blue alpha for investigating at heat01 = 0 (0.05).</summary>
        public const float InvestigatingMinAlpha = 0.05f;
        /// <summary>Thin steady blue alpha for investigating at heat01 = 1 (0.08); never breathes.</summary>
        public const float InvestigatingMaxAlpha = 0.08f;
        /// <summary>Wanted / under-arrest breathing trough (0.10).</summary>
        public const float WantedMinAlpha = 0.10f;
        /// <summary>Wanted / under-arrest breathing peak at heat01 = 1 (0.16).</summary>
        public const float WantedMaxAlpha = 0.16f;
        /// <summary>Steady alpha for wanted / under arrest when reduced motion is on (0.12, inside the band).</summary>
        public const float ReducedMotionAlpha = 0.12f;
        /// <summary>Heat01 = 0 still breathes at this fraction of the band (0.6); heat01 = 1 breathes the whole band.</summary>
        public const float MinHeatAmplitude = 0.6f;

        // ------------------------------------------------------------------ timing constants

        /// <summary>Wanted / wanted_dead_or_alive breathing rate in Hz (1.0 Hz, inside 0.9..1.2).</summary>
        public const float WantedBreathHz = 1.0f;
        /// <summary>Under-arrest breathing rate in Hz (1.2 Hz, inside 0.9..1.2).</summary>
        public const float ArrestBreathHz = 1.2f;
        /// <summary>Peak edge alpha of the escalation / fresh-arrest flush (0.35).</summary>
        public const float FlushAlpha = 0.35f;
        /// <summary>Seconds the flush takes to decay from FlushAlpha to the breathing body (0.5 s).</summary>
        public const float FlushSeconds = 0.5f;

        // ------------------------------------------------------------------ tint constants

        public const int ToneNone = 0;
        /// <summary>Cool police blue — investigating and under arrest.</summary>
        public const int ToneBlue = 1;
        /// <summary>Crimson — wanted and wanted dead or alive.</summary>
        public const int ToneCrimson = 2;

        public const float CrimsonR = 1.0f;
        public const float CrimsonG = 0.24f;
        public const float CrimsonB = 0.18f;
        public const float BlueR = 0.36f;
        public const float BlueG = 0.56f;
        public const float BlueB = 0.93f;

        // ------------------------------------------------------------------ helpers

        /// <summary>Clamp to 0..1; NaN or negative -> 0, at/above 1 -> 1.</summary>
        public static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0f) return 0f;
            return value >= 1f ? 1f : value;
        }

        /// <summary>Law tier clamped to 0..4 (0 clear, 1 investigating, 2 wanted, 3 wanted_dead_or_alive, 4 under_arrest).</summary>
        public static int ClampTier(int tier)
        {
            if (tier <= HeatPulseFormat.TierClear) return HeatPulseFormat.TierClear;
            if (tier >= HeatPulseFormat.TierUnderArrest) return HeatPulseFormat.TierUnderArrest;
            return tier;
        }

        /// <summary>Breathing rate for a tier: 0 for clear / investigating, 1.0 Hz wanted, 1.2 Hz under arrest.</summary>
        public static float BreathHz(int tier)
        {
            int t = ClampTier(tier);
            if (t <= HeatPulseFormat.TierInvestigating) return 0f;
            if (t >= HeatPulseFormat.TierUnderArrest) return ArrestBreathHz;
            return WantedBreathHz;
        }

        /// <summary>Tint tone for a tier: wanted / wanted_dead_or_alive -> crimson; investigating / under_arrest -> blue; clear -> none.</summary>
        public static int ToneOf(int tier)
        {
            switch (ClampTier(tier))
            {
                case HeatPulseFormat.TierInvestigating: return ToneBlue;
                case HeatPulseFormat.TierWanted: return ToneCrimson;
                case HeatPulseFormat.TierWantedDeadOrAlive: return ToneCrimson;
                case HeatPulseFormat.TierUnderArrest: return ToneBlue;
                default: return ToneNone;
            }
        }

        /// <summary>
        /// Breathing envelope 0..1 for elapsed seconds: 0.5 - 0.5*cos(2*pi*hz*t), phase wrapped to one
        /// period so large clocks stay exact. 0 at t = 0 (trough), 1 at half a period, period 1/hz.
        /// 0 for clear / investigating tiers and for NaN / Infinity seconds.
        /// </summary>
        public static float Breath01(int tier, float seconds)
        {
            int t = ClampTier(tier);
            if (t <= HeatPulseFormat.TierInvestigating) return 0f;
            if (float.IsNaN(seconds) || float.IsInfinity(seconds)) return 0f;
            double cycles = (double)seconds * BreathHz(t);
            cycles -= Math.Floor(cycles);
            return (float)(0.5 - 0.5 * Math.Cos(2.0 * Math.PI * cycles));
        }

        /// <summary>
        /// Flush decay envelope 0..1: 1 at elapsed &lt;= 0, smoothstep (HeatPulseFormat.SmoothStep) down to
        /// 0 at FlushSeconds, 0 afterwards. NaN -> 0 (no flush); +Infinity -> 0; -Infinity -> 1.
        /// </summary>
        public static float Flush01(float elapsedSeconds)
        {
            if (float.IsNaN(elapsedSeconds)) return 0f;
            if (float.IsPositiveInfinity(elapsedSeconds)) return 0f;
            if (elapsedSeconds <= 0f) return 1f;
            if (elapsedSeconds >= FlushSeconds) return 0f;
            float t = 1f - elapsedSeconds / FlushSeconds;
            return HeatPulseFormat.SmoothStep(t);
        }

        /// <summary>
        /// True when moving from previousTier to nextTier should fire the brief stronger flush: a
        /// strictly higher tier that lands on wanted or above (clear -> wanted, investigating ->
        /// wanted, wanted -> wanted_dead_or_alive, any -> under_arrest). Clear -> investigating does
        /// not flush; decreases and steady tiers do not flush.
        /// </summary>
        public static bool ShouldFlush(int previousTier, int nextTier)
        {
            int p = ClampTier(previousTier);
            int n = ClampTier(nextTier);
            return n > p && n >= HeatPulseFormat.TierWanted;
        }

        /// <summary>
        /// Edge alpha 0..1 for a frame: clear 0; investigating = steady Lerp(0.05, 0.08, heat01);
        /// reduced motion + wanted/arrest = 0.12; wanted/arrest = breathing body 0.10..0.16 (heat01
        /// weights the amplitude 0.6..1) raised to max(body, 0.35 * Flush01(flushElapsed)).
        /// </summary>
        public static float Alpha(int tier, float seconds, float heat01, float flushElapsed, bool reducedMotion)
        {
            int t = ClampTier(tier);
            if (t <= HeatPulseFormat.TierClear) return 0f;
            float h = Clamp01(heat01);
            if (t == HeatPulseFormat.TierInvestigating)
                return InvestigatingMinAlpha + (InvestigatingMaxAlpha - InvestigatingMinAlpha) * h;
            if (reducedMotion) return ReducedMotionAlpha;

            float weight = MinHeatAmplitude + (1f - MinHeatAmplitude) * h;
            float body = WantedMinAlpha + (WantedMaxAlpha - WantedMinAlpha) * Breath01(t, seconds) * weight;
            float flush = FlushAlpha * Flush01(flushElapsed);
            return flush > body ? flush : body;
        }

        /// <summary>
        /// Full frame for the overlay: tint (blue / crimson by tier), alpha (see Alpha), tier and whether
        /// the flush currently dominates. A zero-alpha frame (clear) reports ToneNone and RGB 0.
        /// </summary>
        public static EdgePulse Evaluate(int tier, float seconds, float heat01, float flushElapsed, bool reducedMotion)
        {
            int t = ClampTier(tier);
            EdgePulse p = new EdgePulse();
            p.Tier = t;
            p.Tone = ToneOf(t);
            if (t <= HeatPulseFormat.TierClear)
            {
                p.Tone = ToneNone;
                return p;
            }

            float h = Clamp01(heat01);
            if (t == HeatPulseFormat.TierInvestigating)
            {
                p.A = InvestigatingMinAlpha + (InvestigatingMaxAlpha - InvestigatingMinAlpha) * h;
            }
            else if (reducedMotion)
            {
                p.A = ReducedMotionAlpha;
            }
            else
            {
                float weight = MinHeatAmplitude + (1f - MinHeatAmplitude) * h;
                float body = WantedMinAlpha + (WantedMaxAlpha - WantedMinAlpha) * Breath01(t, seconds) * weight;
                float flush = FlushAlpha * Flush01(flushElapsed);
                if (flush > body)
                {
                    p.A = flush;
                    p.Flush = true;
                }
                else
                {
                    p.A = body;
                }
            }

            if (p.A <= 0f)
            {
                p.A = 0f;
                p.Tone = ToneNone;
                return p;
            }
            if (p.Tone == ToneCrimson)
            {
                p.R = CrimsonR;
                p.G = CrimsonG;
                p.B = CrimsonB;
            }
            else if (p.Tone == ToneBlue)
            {
                p.R = BlueR;
                p.G = BlueG;
                p.B = BlueB;
            }
            return p;
        }
    }
}
