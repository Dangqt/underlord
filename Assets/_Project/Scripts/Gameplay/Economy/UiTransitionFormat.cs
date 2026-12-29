using System;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free timing constants + curves for the shared modal panel transition
    /// (UiTransition in Scripts/UI). One motion for every runtime-built / prefab panel:
    ///   fade:  panel CanvasGroup alpha 0 -> 1 over FadeSeconds (0.16 s), ease-out cubic
    ///   scale: card localScale 0.985 -> 1.0 over the same 0.16 s, ease-out cubic
    ///   open only; closing stays instant (Close()/timeScale release/input gating never wait)
    ///   reduced motion: when the player has camera bob off (AccessibilityState.CameraBob == false —
    ///                   the existing motion-comfort toggle; there is no dedicated UI-motion flag
    ///                   yet) the helper snaps alpha 1 / scale 1 and never ticks.
    /// All values are functions of unscaled elapsed seconds (Meta/System screens run at
    /// Time.timeScale = 0, so scaled time would freeze). No UnityEngine types; EditMode-testable
    /// (Tools/WarRoomVerifier fixture UiTransitionFormatTests) and compiled in UL.Gameplay like
    /// the other *Format helpers.
    /// </summary>
    public static class UiTransitionFormat
    {
        /// <summary>Total transition length in unscaled seconds (alpha + card scale share it).</summary>
        public const float FadeSeconds = 0.16f;
        /// <summary>Alpha at the first frame of the open transition.</summary>
        public const float AlphaFrom = 0f;
        /// <summary>Alpha when the transition finishes.</summary>
        public const float AlphaTo = 1f;
        /// <summary>Card localScale at the first frame (98.5 % -> subtle pop, no layout shift at rest).</summary>
        public const float ScaleFrom = 0.985f;
        /// <summary>Card localScale when the transition finishes.</summary>
        public const float ScaleTo = 1f;
        /// <summary>Node-name suffix of a card/frame child the helper may scale (e.g. SETTINGS_Frame, INV_Card).</summary>
        public const string FrameSuffix = "_Frame";
        public const string CardSuffix = "_Card";
        /// <summary>Anchor tolerance for treating a rect as full-stretch (no card scale on edge-to-edge roots).</summary>
        public const float StretchEpsilon = 0.001f;

        /// <summary>Clamp to 0..1; NaN or negative -> 0, anything at/above 1 -> 1.</summary>
        public static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0f) return 0f;
            return value >= 1f ? 1f : value;
        }

        /// <summary>Ease-out cubic: 1 - (1 - t)^3 (t clamped to 0..1). 0 -> 0, 0.5 -> 0.875, 1 -> 1.</summary>
        public static float EaseOutCubic(float t)
        {
            float x = Clamp01(t);
            float inv = 1f - x;
            return 1f - inv * inv * inv;
        }

        /// <summary>Normalised progress 0..1 for elapsed/duration (elapsed &lt;= 0 or NaN -> 0; non-positive/NaN duration -> finished at elapsed &gt; 0).</summary>
        public static float Progress(float elapsedSeconds, float durationSeconds)
        {
            if (float.IsNaN(durationSeconds) || float.IsInfinity(durationSeconds) || durationSeconds <= 0f)
                return elapsedSeconds > 0f ? 1f : 0f;
            if (float.IsNaN(elapsedSeconds) || elapsedSeconds <= 0f) return 0f;
            if (elapsedSeconds >= durationSeconds) return 1f;
            return elapsedSeconds / durationSeconds;
        }

        /// <summary>Panel alpha at elapsedSeconds for a transition lasting durationSeconds (ease-out cubic 0 -> 1).</summary>
        public static float AlphaAt(float elapsedSeconds, float durationSeconds)
        {
            return AlphaFrom + (AlphaTo - AlphaFrom) * EaseOutCubic(Progress(elapsedSeconds, durationSeconds));
        }

        /// <summary>Panel alpha at elapsedSeconds for the default FadeSeconds.</summary>
        public static float AlphaAt(float elapsedSeconds)
        {
            return AlphaAt(elapsedSeconds, FadeSeconds);
        }

        /// <summary>Card localScale at elapsedSeconds for a transition lasting durationSeconds (ease-out cubic 0.985 -> 1.0).</summary>
        public static float ScaleAt(float elapsedSeconds, float durationSeconds)
        {
            return ScaleFrom + (ScaleTo - ScaleFrom) * EaseOutCubic(Progress(elapsedSeconds, durationSeconds));
        }

        /// <summary>Card localScale at elapsedSeconds for the default FadeSeconds.</summary>
        public static float ScaleAt(float elapsedSeconds)
        {
            return ScaleAt(elapsedSeconds, FadeSeconds);
        }

        /// <summary>True once elapsedSeconds has reached durationSeconds (values stay clamped at the end state).</summary>
        public static bool Finished(float elapsedSeconds, float durationSeconds)
        {
            if (float.IsNaN(durationSeconds) || float.IsInfinity(durationSeconds) || durationSeconds <= 0f) return elapsedSeconds > 0f;
            if (float.IsNaN(elapsedSeconds)) return false;
            return elapsedSeconds >= durationSeconds;
        }

        /// <summary>True once elapsedSeconds has reached the default FadeSeconds.</summary>
        public static bool Finished(float elapsedSeconds)
        {
            return Finished(elapsedSeconds, FadeSeconds);
        }

        /// <summary>
        /// Reduced-motion rule: the transition is skipped when camera head bob is off
        /// (AccessibilityState.CameraBob == false — the existing motion-comfort option; there is no
        /// dedicated UI-motion setting yet).
        /// </summary>
        public static bool ReducedMotion(bool cameraBobEnabled)
        {
            return !cameraBobEnabled;
        }

        /// <summary>True when the anchors describe a full-stretch rect (min 0,0 / max 1,1 within StretchEpsilon) — a dimmer/backdrop root, not a card.</summary>
        public static bool IsStretched(float anchorMinX, float anchorMinY, float anchorMaxX, float anchorMaxY)
        {
            return Math.Abs(anchorMinX - 0f) <= StretchEpsilon && Math.Abs(anchorMinY - 0f) <= StretchEpsilon
                && Math.Abs(anchorMaxX - 1f) <= StretchEpsilon && Math.Abs(anchorMaxY - 1f) <= StretchEpsilon;
        }

        /// <summary>True for a child node name the auto card-picker may scale: a "*_Frame" or "*_Card" node (case-sensitive suffix).</summary>
        public static bool IsCardNodeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.EndsWith(FrameSuffix, StringComparison.Ordinal) || name.EndsWith(CardSuffix, StringComparison.Ordinal);
        }
    }
}
