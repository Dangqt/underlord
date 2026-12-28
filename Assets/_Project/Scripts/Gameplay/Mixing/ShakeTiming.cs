using System;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Pure shake-bar math (no UnityEngine, no BalanceConfig dependency) for the v3.2 SWEET SPOT
    /// meter (docs/art/minigames.md section 5). The needle ping-pongs 0 -> 1 -> 0 linearly on a
    /// period; one "pass" is one traverse of the bar (0 -> 1 or 1 -> 0), so two passes = one
    /// full period. Bands are centred on 0.5:
    ///   perfect: 0.5 +/- 0.12  -> shakeQuality 1.2 (ShakeStamp.Perfect)
    ///   good:    0.5 +/- 0.35  -> shakeQuality 1.0 (ShakeStamp.Good)
    ///   outside                -> shakeQuality 0.8 (ShakeStamp.Miss)
    /// The 0.8 / 1.0 / 1.2 values remain plan.html section 05 numbers; the zone widths, periods
    /// and pass count are the [Mika] art proposals (tunables on MixStation).
    /// </summary>
    public static class ShakeTiming
    {
        public const float MarkerCenter = 0.5f;

        /// <summary>Absorbs float representation noise on decimal band edges (0.38f - 0.5f is 0.120000005).</summary>
        public const float BandEpsilon = 1e-5f;

        // [Mika] docs/art/minigames.md section 5 proposals (MixStation serializes its own copies).
        public const float DefaultFirstPeriodSeconds = 1.0f;
        public const float DefaultLaterPeriodSeconds = 0.8f;
        public const float DefaultPeriodSeconds = DefaultFirstPeriodSeconds; // T-004 name kept
        public const int DefaultMaxPasses = 2;
        public const float DefaultPerfectHalfWidth = 0.12f;
        public const float DefaultGoodHalfWidth = 0.35f;

        // BalanceConfig defaults (shakeQualityHigh / shakeQualityStandard / shakeQualityLow).
        public const float DefaultPerfectQuality = 1.2f;
        public const float DefaultGoodQuality = 1.0f;
        public const float DefaultMissQuality = 0.8f;

        /// <summary>
        /// Needle position 0 -> 1 -> 0 (linear ping-pong) for the elapsed shake time. Elapsed
        /// &lt;= 0 or a non-positive / NaN period returns 0 (needle parked at the left end).
        /// </summary>
        public static float NeedleAt(float elapsedSeconds, float periodSeconds)
        {
            if (float.IsNaN(elapsedSeconds) || float.IsInfinity(elapsedSeconds)) return 0f;
            if (float.IsNaN(periodSeconds) || float.IsInfinity(periodSeconds) || periodSeconds <= 0f) return 0f;
            if (elapsedSeconds <= 0f) return 0f;

            double periods = (double)elapsedSeconds / (double)periodSeconds;
            double phase = periods - Math.Floor(periods); // 0..1, wraps every period
            double triangle = phase <= 0.5d ? phase * 2d : 2d - (phase * 2d);
            if (triangle < 0d) triangle = 0d;
            if (triangle > 1d) triangle = 1d;
            return (float)triangle;
        }

        /// <summary>T-004 name for NeedleAt; kept so existing callers keep compiling.</summary>
        public static float MarkerAt(float elapsedSeconds, float periodSeconds)
        {
            return NeedleAt(elapsedSeconds, periodSeconds);
        }

        /// <summary>
        /// Passes remaining before the needle auto-locks as a miss. One pass = one traverse of
        /// the bar (period / 2 seconds); with maxPasses 2 the window is one full period.
        /// Returns maxPasses for elapsed &lt;= 0 / bad period, 0 once the passes are used up.
        /// </summary>
        public static int PassesLeft(float elapsedSeconds, float periodSeconds, int maxPasses)
        {
            if (maxPasses <= 0) return 0;
            if (float.IsNaN(elapsedSeconds) || float.IsInfinity(elapsedSeconds)) return maxPasses;
            if (float.IsNaN(periodSeconds) || float.IsInfinity(periodSeconds) || periodSeconds <= 0f) return maxPasses;
            if (elapsedSeconds <= 0f) return maxPasses;

            double passLength = (double)periodSeconds * 0.5d;
            double passes = (double)elapsedSeconds / passLength;
            if (passes >= maxPasses) return 0;
            int done = (int)Math.Floor(passes);
            int left = maxPasses - done;
            return left < 0 ? 0 : left;
        }

        /// <summary>Plan default bands (+/-0.12 perfect, +/-0.35 good): Perfect / Good / Miss.</summary>
        public static ShakeStamp BandForMarker(float marker)
        {
            return BandForMarker(marker, DefaultPerfectHalfWidth, DefaultGoodHalfWidth);
        }

        /// <summary>
        /// Band stamp for a needle position (0..1, sweet spot 0.5). Bands are inclusive with a
        /// 1e-5 float-representation epsilon; a good band narrower than the perfect band is
        /// widened to the perfect band; NaN is always a miss.
        /// </summary>
        public static ShakeStamp BandForMarker(float marker, float perfectHalfWidth, float goodHalfWidth)
        {
            float distance = DistanceFromCenter(marker);
            float perfect = SafeWidth(perfectHalfWidth);
            float good = SafeWidth(goodHalfWidth);
            if (good < perfect) good = perfect;
            if (distance <= perfect + BandEpsilon) return ShakeStamp.Perfect;
            if (distance <= good + BandEpsilon) return ShakeStamp.Good;
            return ShakeStamp.Miss;
        }

        /// <summary>Plan default qualities for the marker's band: Perfect 1.2, Good 1.0, Miss 0.8.</summary>
        public static float QualityForMarker(float marker, float perfectHalfWidth, float goodHalfWidth)
        {
            return QualityForBand(BandForMarker(marker, perfectHalfWidth, goodHalfWidth));
        }

        /// <summary>Same rules with explicit quality values (MixStation passes BalanceConfig's shakeQualityLow/Standard/High).</summary>
        public static float QualityForMarker(float marker, float perfectHalfWidth, float goodHalfWidth, float missQuality, float goodQuality, float perfectQuality)
        {
            return QualityForBand(BandForMarker(marker, perfectHalfWidth, goodHalfWidth), missQuality, goodQuality, perfectQuality);
        }

        /// <summary>Maps a stamp to its shake quality (None is treated as Miss).</summary>
        public static float QualityForBand(ShakeStamp stamp, float missQuality = DefaultMissQuality, float goodQuality = DefaultGoodQuality, float perfectQuality = DefaultPerfectQuality)
        {
            switch (stamp)
            {
                case ShakeStamp.Perfect: return perfectQuality;
                case ShakeStamp.Good: return goodQuality;
                default: return missQuality;
            }
        }

        /// <summary>0 at the bar centre, 0.5 at either end; NaN counts as an unreachable miss (PositiveInfinity).</summary>
        public static float DistanceFromCenter(float marker)
        {
            if (float.IsNaN(marker)) return float.PositiveInfinity;
            float clamped = marker < 0f ? 0f : (marker > 1f ? 1f : marker);
            float distance = Math.Abs(clamped - MarkerCenter);
            return distance > 0.5f ? 0.5f : distance;
        }

        private static float SafeWidth(float halfWidth)
        {
            if (float.IsNaN(halfWidth) || float.IsInfinity(halfWidth)) return 0f;
            return Math.Abs(halfWidth);
        }
    }
}
