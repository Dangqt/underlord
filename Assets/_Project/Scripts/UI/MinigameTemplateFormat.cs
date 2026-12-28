using System;
using System.Globalization;
using Underlord.Core.Minigames;

namespace Underlord.UI
{
    /// <summary>
    /// Engine-free text + geometry rules for the minigame template HUD (T-068). No UnityEngine
    /// types; the only dependency is the pure Core contract (Underlord.Core.Minigames enums +
    /// MinigameRules.QualityLabel). MinigameTemplateHud renders exactly these strings and uses
    /// these clamps for its rects, so the formatting can be tested without Unity.
    ///
    /// Vocabulary: short verbs in caps ("TAP", "HOLD", "SORT", "SPOT"), hint lines with the
    /// controls, and never colour-only state (PERFECT / OK / MISS / OVERFLOW / HIT are words).
    /// </summary>
    public static class MinigameTemplateFormat
    {
        /// <summary>How long a round-resolution flash (PERFECT / OK / GREAT / MISS / HIT) stays on screen.</summary>
        public const float FlashSeconds = 0.35f;

        /// <summary>How long the result banner (QualityLabel + numeric quality) stays before SubmitResult.</summary>
        public const float ResultBannerSeconds = 0.8f;

        /// <summary>Most ClickSort slots the HUD will build (ClickSort key path covers 1..6 = <see cref="MaxKeySlots"/>).</summary>
        public const int MaxSlots = 8;

        /// <summary>Number keys 1..6 select ClickSort slots 0..5.</summary>
        public const int MaxKeySlots = 6;

        /// <summary>ClickSort slot box size and gap at 1920 x 1080 (hud-spec section 19.4).</summary>
        public const float SlotSize = 76f;
        public const float SlotGap = 10f;

        // ---- feedback words (never colour-only) ----
        public const string OverflowLabel = "OVERFLOW";
        public const string MissLabel = "MISS";
        public const string OkLabel = "OK";
        public const string GreatLabel = "GREAT";
        public const string PerfectLabel = "PERFECT";
        public const string HitLabel = "HIT";

        // ---- SpotTheTell default tell lines + option labels ----
        public const string ApproveLabel = "[A] APPROVE";
        public const string FlagLabel = "[D] FLAG";
        public const string TellNoneText = "Nothing unusual";
        public const string TellOneText = "Something's off… (tell 1)";
        public const string TellTwoText = "Something's off… (tell 2)";

        // ---- per-template control hints (no verb; VerbLine prepends Def.Verb) ----
        public const string HintTimingBar = "SPACE / CLICK";
        public const string HintHoldFill = "HOLD SPACE / CLICK · RELEASE IN THE BAND";
        public const string HintClickSort = "1-6 OR CLICK A SLOT";
        public const string HintSpotTheTell = "[A] APPROVE · [D] FLAG";

        // ------------------------------------------------------------------ header lines

        /// <summary>Control hint for a template (the part after the verb).</summary>
        public static string ControlHint(MinigameTemplate template)
        {
            switch (template)
            {
                case MinigameTemplate.TimingBar: return HintTimingBar;
                case MinigameTemplate.HoldFill: return HintHoldFill;
                case MinigameTemplate.ClickSort: return HintClickSort;
                case MinigameTemplate.SpotTheTell: return HintSpotTheTell;
                default: return "";
            }
        }

        /// <summary>
        /// Header verb line: "TAP · SPACE / CLICK" (Def.Verb upper-cased + " · " + the control
        /// hint). When the verb is empty the hint stands alone; when the hint already starts
        /// with the verb word ("Hold" + "HOLD SPACE / CLICK · …") the prefix is not repeated.
        /// </summary>
        public static string VerbLine(MinigameTemplate template, string defVerb)
        {
            string hint = ControlHint(template);
            string verb = (defVerb ?? "").Trim().ToUpperInvariant();
            if (verb.Length == 0) return hint;
            if (hint.Length == 0) return verb;
            if (hint.StartsWith(verb + " ", StringComparison.Ordinal)) return hint;
            return verb + " · " + hint;
        }

        /// <summary>"ROUND 2 / 4" (clamped to 1..rounds). Empty when rounds is 0 or negative.</summary>
        public static string RoundLine(int round, int rounds)
        {
            if (rounds <= 0) return "";
            int r = round < 1 ? 1 : round;
            if (r > rounds) r = rounds;
            return "ROUND " + r.ToString(CultureInfo.InvariantCulture) + " / " + rounds.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>"4.2s" (seconds remaining, one decimal, never negative; NaN → "0.0s").</summary>
        public static string TimeLine(float timeRemaining)
        {
            float t = timeRemaining;
            if (float.IsNaN(t) || t < 0f) t = 0f;
            return t.ToString("0.0", CultureInfo.InvariantCulture) + "s";
        }

        /// <summary>Remaining-time fraction 0..1 for the thin timer bar (0 when duration is 0/negative/NaN).</summary>
        public static float TimerFraction(float timeRemaining, float durationSeconds)
        {
            if (float.IsNaN(timeRemaining) || float.IsNaN(durationSeconds) || durationSeconds <= 0f) return 0f;
            return Clamp01(timeRemaining / durationSeconds);
        }

        // ------------------------------------------------------------------ track geometry (0..1 anchors)

        /// <summary>0..1 clamp with NaN → 0.</summary>
        public static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value <= 0f) return 0f;
            if (value >= 1f) return 1f;
            return value;
        }

        /// <summary>Progress clamped to the track (0..1).</summary>
        public static float ProgressClamp(float progress)
        {
            return Clamp01(progress);
        }

        /// <summary>Left edge of the target band as a 0..1 track anchor (center − halfWidth, clamped).</summary>
        public static float BandLeft(float bandCenter, float bandHalfWidth)
        {
            return Clamp01(Safe(bandCenter) - SafeHalf(bandHalfWidth));
        }

        /// <summary>Right edge of the target band as a 0..1 track anchor (center + halfWidth, clamped).</summary>
        public static float BandRight(float bandCenter, float bandHalfWidth)
        {
            return Clamp01(Safe(bandCenter) + SafeHalf(bandHalfWidth));
        }

        /// <summary>True when a HoldFill progress has passed the band's right edge ("OVERFLOW").</summary>
        public static bool IsOverfilled(float progress, float bandCenter, float bandHalfWidth)
        {
            if (float.IsNaN(progress)) return false;
            return Clamp01(progress) > BandRight(bandCenter, bandHalfWidth);
        }

        /// <summary>0..1 pulse for the active ClickSort slot (period ≈ 1.05 s, unscaled time).</summary>
        public static float Pulse01(float unscaledTimeSeconds)
        {
            if (float.IsNaN(unscaledTimeSeconds) || float.IsInfinity(unscaledTimeSeconds)) return 1f;
            return 0.5f + 0.5f * (float)Math.Sin(unscaledTimeSeconds * 6d);
        }

        private static float Safe(float value)
        {
            return float.IsNaN(value) || value < 0f ? 0f : (value > 1f ? 1f : value);
        }

        private static float SafeHalf(float halfWidth)
        {
            return float.IsNaN(halfWidth) || halfWidth < 0f ? 0f : (halfWidth > 1f ? 1f : halfWidth);
        }

        // ------------------------------------------------------------------ ClickSort

        /// <summary>Slot index label "1".."N" for a 0-based index.</summary>
        public static string SlotLabel(int index0)
        {
            int i = index0 < 0 ? 0 : index0;
            return (i + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Number of slots to build for an ItemCount (0..<see cref="MaxSlots"/>).</summary>
        public static int SlotCount(int itemCount)
        {
            if (itemCount <= 0) return 0;
            return itemCount > MaxSlots ? MaxSlots : itemCount;
        }

        /// <summary>True when the 1..6 key path covers slot <paramref name="index0"/>.</summary>
        public static bool IsKeySlot(int index0)
        {
            return index0 >= 0 && index0 < MaxKeySlots;
        }

        // ------------------------------------------------------------------ SpotTheTell

        /// <summary>"ITEM 2 / 5" for a 0-based ActiveIndex (empty when itemCount is 0).</summary>
        public static string ItemLine(int activeIndex, int itemCount)
        {
            if (itemCount <= 0) return "";
            int i = activeIndex + 1;
            if (i < 1) i = 1;
            if (i > itemCount) i = itemCount;
            return "ITEM " + i.ToString(CultureInfo.InvariantCulture) + " / " + itemCount.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Default Tell line for a snapshot Tell: 0 → "Nothing unusual"; 1 → "Something's off… (tell 1)";
        /// 2+ → "Something's off… (tell N)". Tint check: 0 = calm (green), 1 = amber, 2+ = red.
        /// </summary>
        public static string TellText(int tell)
        {
            if (tell <= 0) return TellNoneText;
            if (tell == 1) return TellOneText;
            return "Something's off… (tell " + tell.ToString(CultureInfo.InvariantCulture) + ")";
        }

        /// <summary>0 = calm (tell 0), 1 = caution (tell 1), 2 = alarm (tell 2+).</summary>
        public static int TellLevel(int tell)
        {
            if (tell <= 0) return 0;
            return tell == 1 ? 1 : 2;
        }

        // ------------------------------------------------------------------ feedback / result

        /// <summary>
        /// Flash word for a resolved round: TimingBar / HoldFill → MinigameRules.QualityLabel(quality)
        /// (PERFECT / GREAT / OK / MISS); ClickSort → HIT / MISS; SpotTheTell → "" (no flash line).
        /// </summary>
        public static string FeedbackText(MinigameTemplate template, float quality)
        {
            switch (template)
            {
                case MinigameTemplate.TimingBar:
                case MinigameTemplate.HoldFill:
                    return MinigameRules.QualityLabel(quality) ?? "";
                case MinigameTemplate.ClickSort:
                    return quality >= MinigameRules.SuccessThreshold ? HitLabel : MissLabel;
                default:
                    return "";
            }
        }

        /// <summary>Result banner numeric line: "Quality 0.87" (2 decimals, clamped 0..1; NaN → 0.00).</summary>
        public static string QualityLine(float quality)
        {
            float q = float.IsNaN(quality) ? 0f : (quality < 0f ? 0f : (quality > 1f ? 1f : quality));
            return "Quality " + q.ToString("0.00", CultureInfo.InvariantCulture);
        }

        /// <summary>Fallback headline when MinigameRules.QualityLabel returns an empty string.</summary>
        public const string ResultFallbackHeadline = "RESULT";
    }
}
