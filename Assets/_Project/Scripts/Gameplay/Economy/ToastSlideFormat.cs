using System;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free timing + curves for the HUD toast slide-in (HudToastUI, HUD_Toast at the top
    /// centre). BCL only (namespace Underlord.UI, UL.Gameplay assembly like the other *Format
    /// helpers); no UnityEngine types, EditMode-testable (Tools/WarRoomVerifier fixture
    /// HudPolishTests).
    ///
    /// Motion (unscaled seconds — toasts are gameplay UI and their timer already runs unscaled):
    ///   slide-in:  SlideSeconds = 0.18 s, ease-out cubic. The toast drops 16 px into place: the
    ///              y offset added to its base anchoredPosition is SlidePixels * (1 - eased)
    ///              (16 px above rest at t = 0 -> 0 px at SlideSeconds). Alpha eases 0 -> 1 with the
    ///              same curve (shorter distance, no overshoot).
    ///   fade-out:  HideSeconds = 0.12 s. The last 0.12 s of the existing hold timer (Remaining)
    ///              fade the toast out (OutAlpha = remaining / HideSeconds); the timer / Hide logic
    ///              itself is unchanged and still hides at Remaining <= 0.
    ///   AlphaAt = min(InAlpha, OutAlpha): a toast shorter than the slide never exceeds its out-fade.
    ///   reduced motion (camera bob off, UiTransitionFormat.ReducedMotion): no slide and no fade —
    ///              OffsetAt = 0, InAlpha = OutAlpha = AlphaAt = 1, Finished = true (alpha snap: the
    ///              toast is simply shown at its resting position, as before the polish).
    ///
    /// NaN safety: NaN elapsed behaves like t = 0 (alpha 0, full offset); NaN remaining -> OutAlpha 1
    /// (no fade); non-positive / NaN durations follow UiTransitionFormat.Progress semantics. Every
    /// output is finite and inside its documented range.
    /// </summary>
    public static class ToastSlideFormat
    {
        /// <summary>Slide-in length in unscaled seconds (0.18 s).</summary>
        public const float SlideSeconds = 0.18f;
        /// <summary>Vertical distance the toast travels into place, in reference pixels (16 px, starts above rest).</summary>
        public const float SlidePixels = 16f;
        /// <summary>Out-fade window at the end of the toast's remaining time, in unscaled seconds (0.12 s).</summary>
        public const float HideSeconds = 0.12f;
        /// <summary>Alpha at the first frame of the slide-in.</summary>
        public const float StartAlpha = 0f;
        /// <summary>Alpha once the slide-in has finished.</summary>
        public const float EndAlpha = 1f;

        /// <summary>Clamp to 0..1; NaN or negative -> 0, at/above 1 -> 1.</summary>
        public static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0f) return 0f;
            return value >= 1f ? 1f : value;
        }

        /// <summary>Ease-out cubic 1 - (1 - t)^3 on t clamped 0..1 (shared curve with UiTransitionFormat).</summary>
        public static float EaseOutCubic(float t)
        {
            return UiTransitionFormat.EaseOutCubic(t);
        }

        /// <summary>Normalised progress 0..1 for elapsed/duration (NaN elapsed -> 0; non-positive/NaN duration -> finished when elapsed &gt; 0).</summary>
        public static float Progress(float elapsedSeconds, float durationSeconds)
        {
            return UiTransitionFormat.Progress(elapsedSeconds, durationSeconds);
        }

        /// <summary>
        /// Reduced-motion rule: camera head bob off (AccessibilityState.CameraBob == false) — the
        /// existing motion-comfort toggle, same rule as UiTransitionFormat.ReducedMotion.
        /// </summary>
        public static bool ReducedMotion(bool cameraBobEnabled)
        {
            return !cameraBobEnabled;
        }

        /// <summary>Slide-in alpha at elapsedSeconds (ease-out cubic 0 -> 1 over SlideSeconds); reduced motion snaps to 1.</summary>
        public static float InAlpha(float elapsedSeconds, bool reducedMotion = false)
        {
            if (reducedMotion) return EndAlpha;
            return StartAlpha + (EndAlpha - StartAlpha) * EaseOutCubic(Progress(elapsedSeconds, SlideSeconds));
        }

        /// <summary>
        /// Out-fade alpha for the remaining hold time: 1 while remaining &gt;= HideSeconds, falls
        /// linearly to 0 at remaining 0, 0 at/below 0. NaN remaining -> 1 (no fade). Reduced motion -> 1
        /// (alpha snap; the toast is deactivated at expiry by the existing timer).
        /// </summary>
        public static float OutAlpha(float remainingSeconds, bool reducedMotion = false)
        {
            if (reducedMotion) return EndAlpha;
            if (float.IsNaN(remainingSeconds)) return EndAlpha;
            if (remainingSeconds >= HideSeconds) return EndAlpha;
            if (remainingSeconds <= 0f) return 0f;
            return Clamp01(remainingSeconds / HideSeconds);
        }

        /// <summary>
        /// Toast alpha at a frame: min(InAlpha, OutAlpha). Reduced motion -> 1 (snap; the widget hides
        /// at expiry). Slide-in and out-fade never stack into a brighter or darker value.
        /// </summary>
        public static float AlphaAt(float elapsedSeconds, float remainingSeconds, bool reducedMotion = false)
        {
            if (reducedMotion) return EndAlpha;
            float inAlpha = InAlpha(elapsedSeconds, false);
            float outAlpha = OutAlpha(remainingSeconds, false);
            return inAlpha < outAlpha ? inAlpha : outAlpha;
        }

        /// <summary>
        /// Y offset (reference pixels, added to the toast's base anchoredPosition.y) at elapsedSeconds:
        /// +SlidePixels at t = 0 easing down to 0 at SlideSeconds (the toast drops into place).
        /// Reduced motion -> 0. Always within [0, SlidePixels].
        /// </summary>
        public static float OffsetAt(float elapsedSeconds, bool reducedMotion = false)
        {
            if (reducedMotion) return 0f;
            return SlidePixels * (1f - EaseOutCubic(Progress(elapsedSeconds, SlideSeconds)));
        }

        /// <summary>True once the slide-in is finished (elapsed &gt;= SlideSeconds), or always under reduced motion.</summary>
        public static bool Finished(float elapsedSeconds, bool reducedMotion = false)
        {
            if (reducedMotion) return true;
            return UiTransitionFormat.Finished(elapsedSeconds, SlideSeconds);
        }
    }
}
