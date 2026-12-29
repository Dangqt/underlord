using System;
using System.Globalization;
using Underlord.Core;
using Underlord.Gameplay;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free helpers for the pour/shake minigame HUD (no UnityEngine types; uses only
    /// BalanceConfig, the plain MixStationState / MixPrompt enums and the ShakeStamp enum that
    /// Rocco publishes from UL.Gameplay), so everything the HUD decides can be unit-tested under
    /// mcs / EditMode.
    ///
    /// The HUD never scores the player: MixStation / ShakeTiming decide the bands, the needle and
    /// the ShakeStamp, and MixCalculator prices the bottle. This class only maps:
    ///   MixPrompt  -> keycap key/label ("X" + "HOLD TO POUR", "S" + "TAP TO SHAKE") and prompt visibility
    ///   state      -> which widgets are visible (panel, pips, meter, fill readout)
    ///   count      -> number of lit pips
    ///   needle01   -> needle x offset on the bar
    ///   band %     -> band edges for the 5-segment meter (miss | good | perfect | good | miss)
    ///   ShakeStamp -> stamp word using BalanceConfig's shakeQualityLow/Standard/High
    ///   StampAge   -> remaining stamp time (0.8 s) + visibility
    ///   PourFill01 -> fill readout text
    ///
    /// Zone widths +-12 % / +-35 % and the 0.8 s stamp are the art direction from
    /// docs/art/minigames.md section 5; the quality numbers (x1.2 / x1.0 / x0.8) and their labels
    /// come from BalanceConfig at runtime, never from literals here.
    /// </summary>
    public static class MinigameHudFormat
    {
        public const float Center01 = 0.5f;
        public const float DefaultPerfectHalfWidth01 = 0.12f; // perfect band: 0.38 .. 0.62
        public const float DefaultGoodHalfWidth01 = 0.35f;    // good band:    0.15 .. 0.85
        public const float StampSeconds = 0.8f;

        public const string MeterLabel = "SWEET SPOT";
        /// <summary>Keycap glyph for the Pour prompt (PlayerControls "Pour" = X, held: MixStationInput.SetPourHeld every frame).</summary>
        public const string PromptKeyPour = "X";
        /// <summary>Prompt word for Pour. The pour is a HOLD (release pauses the fill), so the badge says so.</summary>
        public const string PromptLabelPour = "HOLD TO POUR";
        /// <summary>Keycap glyph for the Shake prompt (PlayerControls "Shake" = S, press: MixStationInput.OnShakePerformed -> BeginShake / LockShake).</summary>
        public const string PromptKeyShake = "S";
        /// <summary>Prompt word for Shake. The shake is a single press (start, then lock the needle), not a hold.</summary>
        public const string PromptLabelShake = "TAP TO SHAKE";

        // Prompt badge geometry (1920 x 1080 reference px) shared with Editor/HudPrefabBuilder.cs and
        // HUD_Canvas.prefab. "HOLD TO POUR" measures ~260 px in Arial Bold 34, so the label box is 326 px
        // (x 80..406 inside the 420 px badge, 14 px right margin) and never clips.
        public const float PromptBadgeWidth = 420f;
        public const float PromptBadgeHeight = 64f;
        public const float PromptLabelWidth = 326f;
        public const float PromptLabelHeight = 56f;
        public const int PromptLabelFontSize = 34;

        /// <summary>Panel is shown during the three hands-on states (prompt, pips or meter).</summary>
        public static bool ShowsPanel(MixStationState state)
        {
            return state == MixStationState.BaseLoaded
                || state == MixStationState.Adding
                || state == MixStationState.Shaking;
        }

        /// <summary>
        /// Keycap badge is shown for MixStation.Prompt == Pour or Shake. LoadBase (Empty) and
        /// Collect (Ready) belong to the generic [E] interact prompt in HudController, not to the
        /// minigame badge; None shows nothing.
        /// </summary>
        public static bool ShowsPrompt(MixPrompt prompt)
        {
            return prompt == MixPrompt.Pour || prompt == MixPrompt.Shake;
        }

        /// <summary>Keycap glyph for the prompt: "X" (Pour), "S" (Shake), else "".</summary>
        public static string PromptKey(MixPrompt prompt)
        {
            if (prompt == MixPrompt.Pour) return PromptKeyPour;
            if (prompt == MixPrompt.Shake) return PromptKeyShake;
            return "";
        }

        /// <summary>Prompt word for the prompt: "HOLD TO POUR" (Pour), "TAP TO SHAKE" (Shake), else "".</summary>
        public static string PromptLabel(MixPrompt prompt)
        {
            if (prompt == MixPrompt.Pour) return PromptLabelPour;
            if (prompt == MixPrompt.Shake) return PromptLabelShake;
            return "";
        }

        /// <summary>Ingredient pips belong to the pour states (3 empty pips in BaseLoaded, lighting as ingredients go in).</summary>
        public static bool ShowsPips(MixStationState state)
        {
            return state == MixStationState.BaseLoaded || state == MixStationState.Adding;
        }

        /// <summary>The SWEET SPOT meter is shown only while shaking.</summary>
        public static bool ShowsMeter(MixStationState state)
        {
            return state == MixStationState.Shaking;
        }

        /// <summary>Optional fill readout belongs to the pour states only.</summary>
        public static bool ShowsFill(MixStationState state)
        {
            return state == MixStationState.BaseLoaded || state == MixStationState.Adding;
        }

        /// <summary>Number of lit pips: ingredient count clamped to [0, pipCount].</summary>
        public static int LitPipCount(int ingredientCount, int pipCount)
        {
            if (pipCount <= 0 || ingredientCount <= 0) return 0;
            return ingredientCount < pipCount ? ingredientCount : pipCount;
        }

        /// <summary>
        /// Needle x offset (relative to bar centre) for a needle position 0..1 on a bar of the
        /// given width: 0 -> -barWidth/2, 0.5 -> 0, 1 -> +barWidth/2. Out-of-range values clamp;
        /// NaN parks the needle at the left end (matching ShakeTiming.NeedleAt's NaN behaviour) so
        /// a bad value never looks like a perfect centre hit. Returns 0 for a bad width.
        /// </summary>
        public static float NeedleX(float needle01, float barWidth)
        {
            if (float.IsNaN(barWidth) || float.IsInfinity(barWidth) || barWidth <= 0f) return 0f;
            float n;
            if (float.IsNaN(needle01)) n = 0f;
            else if (needle01 <= 0f) n = 0f;
            else if (needle01 >= 1f) n = 1f;
            else n = needle01;
            return -barWidth * 0.5f + n * barWidth;
        }

        /// <summary>Band edges in 0..1 bar units for the 5-segment SWEET SPOT meter.</summary>
        public struct BandEdges
        {
            /// <summary>Left edge of the good band (miss | good boundary), 0.5 - good.</summary>
            public float goodLeft;
            /// <summary>Left edge of the perfect band (good | perfect boundary), 0.5 - perfect.</summary>
            public float perfectLeft;
            /// <summary>Right edge of the perfect band (perfect | good boundary), 0.5 + perfect.</summary>
            public float perfectRight;
            /// <summary>Right edge of the good band (good | miss boundary), 0.5 + good.</summary>
            public float goodRight;
        }

        /// <summary>
        /// Band edges around bar centre 0.5. Half-widths are fractions of the full bar width:
        /// MixStation's defaults 0.12 / 0.35 give the 0.38 / 0.62 perfect band and the 0.15 / 0.85
        /// good band. Negative / NaN / infinite widths count as 0; a good band narrower than the
        /// perfect band is widened to match it (same rule as ShakeTiming.BandForMarker); nothing
        /// exceeds 0.5.
        /// </summary>
        public static BandEdges BandEdges01(float perfectHalfWidth01, float goodHalfWidth01)
        {
            float perfect = SanitizeHalfWidth(perfectHalfWidth01);
            float good = SanitizeHalfWidth(goodHalfWidth01);
            if (good < perfect) good = perfect;

            BandEdges edges;
            edges.goodLeft = Center01 - good;
            edges.perfectLeft = Center01 - perfect;
            edges.perfectRight = Center01 + perfect;
            edges.goodRight = Center01 + good;
            return edges;
        }

        /// <summary>
        /// "PERFECT x1.2" / "GOOD x1.0" / "MISS x0.8" built from BalanceConfig's shakeQualityHigh /
        /// Standard / Low; "" for ShakeStamp.None. The stamp itself comes from MixStation
        /// (ShakeResult / ShakeLocked) - the HUD never classifies a marker.
        /// </summary>
        public static string StampText(ShakeStamp stamp, BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            switch (stamp)
            {
                case ShakeStamp.Perfect:
                    return "PERFECT x" + Multiplier(cfg.shakeQualityHigh);
                case ShakeStamp.Good:
                    return "GOOD x" + Multiplier(cfg.shakeQualityStandard);
                case ShakeStamp.Miss:
                    return "MISS x" + Multiplier(cfg.shakeQualityLow);
                default:
                    return "";
            }
        }

        /// <summary>
        /// Seconds of stamp time left from MixStation.StampAge. A non-positive or NaN stamp
        /// duration falls back to StampSeconds (0.8); a non-positive / NaN age counts as age 0.
        /// Never returns below 0.
        /// </summary>
        public static float StampRemaining(float stampAgeSeconds, float stampSeconds)
        {
            float total = stampSeconds;
            if (float.IsNaN(total) || float.IsInfinity(total) || total <= 0f) total = StampSeconds;
            if (float.IsNaN(stampAgeSeconds) || stampAgeSeconds <= 0f) return total;
            float remaining = total - stampAgeSeconds;
            return remaining > 0f ? remaining : 0f;
        }

        /// <summary>True while the stamp countdown still has time left.</summary>
        public static bool StampVisible(float remainingSeconds)
        {
            return remainingSeconds > 0f;
        }

        /// <summary>"Fill 72%" for a 0..1 glass fill (rounded to whole percent; NaN / negative -> 0%, above 1 -> 100%).</summary>
        public static string FillPercent(float fill01)
        {
            float clamped;
            if (float.IsNaN(fill01) || fill01 <= 0f) clamped = 0f;
            else if (fill01 >= 1f) clamped = 1f;
            else clamped = fill01;
            int percent = (int)Math.Round(clamped * 100.0, MidpointRounding.AwayFromZero);
            return "Fill " + percent.ToString(CultureInfo.InvariantCulture) + "%";
        }

        private static float SanitizeHalfWidth(float halfWidth01)
        {
            if (float.IsNaN(halfWidth01) || float.IsInfinity(halfWidth01)) return 0f;
            float width = halfWidth01 < 0f ? -halfWidth01 : halfWidth01;
            return width > Center01 ? Center01 : width;
        }

        private static string Multiplier(float value)
        {
            return value.ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
