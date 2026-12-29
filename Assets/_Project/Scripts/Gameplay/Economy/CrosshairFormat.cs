using System;

namespace Underlord.UI
{
    /// <summary>Resolved reticle look for one frame (view-only: CrosshairUI writes these onto two Images).</summary>
    public struct CrosshairState
    {
        /// <summary>Alpha of the centre dot (0..1).</summary>
        public float DotAlpha;
        /// <summary>Alpha of the ring (0..1).</summary>
        public float RingAlpha;
        /// <summary>Ring diameter in 1920x1080 reference pixels.</summary>
        public float RingSize;
        /// <summary>Uniform local scale of the ring (1 = none).</summary>
        public float RingScale;
    }

    /// <summary>
    /// Pure first-person reticle maths (BCL only, no UnityEngine) for the crosshair interaction
    /// pulse. There was no crosshair in the project before Wave 4; CrosshairUI (Scripts/UI, UL.UI)
    /// builds its own tiny Screen Space Overlay canvas and drives two uGUI Images from these helpers.
    ///
    /// Look (1920x1080 reference canvas, CanvasScaler ScaleWithScreenSize):
    ///   centre dot   4 px, cream #F5F1E6, soft alpha 0.40 idle / 0.90 while looking at an interactable.
    ///   ring         26 px subtle idle ring (alpha 0.18); on a target it contracts to 18 px
    ///                (alpha 0.85). While the 0.18 s TargetPulse envelope plays (0 -> 1 -> 0,
    ///                sin(pi * t)) the ring brightens (+0.15 * pulse, clamped to 1), spreads by
    ///                +5 px and scales 1 + 0.10 * pulse, then settles back to 18 px / 0.85.
    ///   reduced motion (AccessibilityState.CameraBob == false): static reticle — the pulse is
    ///     ignored entirely (ring size / alpha snap to the idle or target pose, scale 1).
    ///
    /// Visible() is the pure gameplay rule: show only while Time.timeScale > 0 (not paused), no UI
    /// screen / minigame owns input (worldInputBlocked false), the title/character-select gate is
    /// inactive, a PlayerInteractor exists and the targeted station is not mid-minigame
    /// (minigameWindowOpen false — the still pour/shake window hides the reticle).
    ///
    /// NaN / infinity safety: TargetPulse returns 0, Evaluate treats a NaN pulse as 0, Visible is a
    /// plain boolean conjunction. Pure tests live in Tests/EditMode/AmbientMotionTests.cs
    /// (WarRoomVerifier); the real CrosshairUI is covered by the rocco_camera_feel_verify harness.
    /// </summary>
    public static class CrosshairFormat
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;

        // Centre dot
        public const float DotSizePx = 4f;
        public const float DotAlphaIdle = 0.40f;
        public const float DotAlphaTarget = 0.90f;

        // Ring
        public const float RingSizeIdlePx = 26f;
        public const float RingSizeTargetPx = 18f;
        public const float RingPulseExpandPx = 5f;
        public const float RingAlphaIdle = 0.18f;
        public const float RingAlphaTarget = 0.85f;
        public const float RingPulseAlphaGain = 0.15f;
        public const float RingPulseScaleGain = 0.10f;

        // Interaction pulse
        public const float PulseDuration = 0.18f;

        // Reticle tint: UiKit Cream #F5F1E6 (kept as floats so this file stays engine-free)
        public const float ReticleR = 0.9607843f;
        public const float ReticleG = 0.9450980f;
        public const float ReticleB = 0.9019608f;
        public const string ReticleHex = "#F5F1E6";

        /// <summary>
        /// 0 -> 1 -> 0 interaction pulse envelope over `durationSeconds`: sin(pi * elapsed / duration).
        /// 0 outside (0, duration) or for non-finite / non-positive inputs.
        /// </summary>
        public static float TargetPulse(float elapsedSeconds, float durationSeconds)
        {
            if (float.IsNaN(elapsedSeconds) || float.IsNaN(durationSeconds)) return 0f;
            if (durationSeconds <= 0f || elapsedSeconds <= 0f || elapsedSeconds >= durationSeconds) return 0f;
            return (float)Math.Sin(Math.PI * (elapsedSeconds / durationSeconds));
        }

        /// <summary>
        /// Resolves the reticle look for one frame. `pulse` is TargetPulse(...) (clamped 0..1,
        /// NaN -> 0). reducedMotion ignores pulse and scale entirely (alpha / size snap only).
        /// </summary>
        public static CrosshairState Evaluate(bool hasTarget, float pulse, bool reducedMotion)
        {
            float p = Clamp01(pulse);
            CrosshairState state;
            state.DotAlpha = hasTarget ? DotAlphaTarget : DotAlphaIdle;
            if (reducedMotion)
            {
                state.RingAlpha = hasTarget ? RingAlphaTarget : RingAlphaIdle;
                state.RingSize = hasTarget ? RingSizeTargetPx : RingSizeIdlePx;
                state.RingScale = 1f;
                return state;
            }
            if (hasTarget)
            {
                state.RingAlpha = Clamp01(RingAlphaTarget + RingPulseAlphaGain * p);
                state.RingSize = RingSizeTargetPx + RingPulseExpandPx * p;
                state.RingScale = 1f + RingPulseScaleGain * p;
            }
            else
            {
                state.RingAlpha = RingAlphaIdle;
                state.RingSize = RingSizeIdlePx;
                state.RingScale = 1f;
            }
            return state;
        }

        /// <summary>
        /// Gameplay visibility rule: show the reticle only while the world owns input, the player
        /// exists and no minigame window (still pour/shake) is open on the targeted station.
        /// </summary>
        public static bool Visible(bool timeScalePositive, bool worldInputBlocked, bool titleGateActive, bool hasInteractor, bool minigameWindowOpen = false)
        {
            return timeScalePositive && !worldInputBlocked && !titleGateActive && hasInteractor && !minigameWindowOpen;
        }

        private static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0f) return 0f;
            if (value >= 1f) return 1f;
            return value;
        }
    }
}
