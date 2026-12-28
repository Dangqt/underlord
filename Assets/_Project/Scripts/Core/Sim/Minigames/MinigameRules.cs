using System;

namespace Underlord.Core.Minigames
{
    /// <summary>
    /// Pure rules shared by every minigame template (T-067): the success threshold, the Heat
    /// penalty/relief a finished run converts into, and the quality label. No state, no engine.
    /// </summary>
    public static class MinigameRules
    {
        /// <summary>Quality at or above this is a success (Result.Success).</summary>
        public const float SuccessThreshold = 0.5f;

        /// <summary>Smallest Heat a failed risky minigame can add (see HeatPenalty).</summary>
        public const int MinHeatPenalty = 1;

        /// <summary>Largest Heat a failed minigame can add: the ceiling of HeatRisk * 5 * (1 - Quality) * 2.</summary>
        public const int MaxHeatPenalty = 10;

        /// <summary>Quality label boundaries (see QualityLabel).</summary>
        public const float OkThreshold = 0.5f;
        public const float GreatThreshold = 0.8f;
        public const float PerfectThreshold = 0.95f;

        /// <summary>
        /// Heat added for a finished run:
        ///   0 when the run succeeded or was cancelled;
        ///   otherwise ceil(HeatRisk * 5 * (1 - Quality) * 2) clamped to
        ///   [MinHeatPenalty (1), MaxHeatPenalty (10)].
        /// (HeatRisk and Quality are clamped to 0..1 first; a 1e-4 tolerance keeps exact integer
        /// thresholds such as HeatRisk 0.3 / Quality 0 at 3 instead of 4 caused by float drift.)
        /// </summary>
        public static int HeatPenalty(MinigameResult r)
        {
            if (r.Success || r.Cancelled) return 0;
            double risk = Clamp01(r.HeatRisk);
            double quality = Clamp01(r.Quality);
            double raw = risk * 5.0 * (1.0 - quality) * 2.0;
            int penalty = (int)Math.Ceiling(raw - 0.0001);
            if (penalty < MinHeatPenalty) penalty = MinHeatPenalty;
            if (penalty > MaxHeatPenalty) penalty = MaxHeatPenalty;
            return penalty;
        }

        /// <summary>
        /// Heat removed for a finished run: a success relieves ceil(maxRelief * Quality) (clamped
        /// to 0..maxRelief); a failure or cancel relieves 0; a non-positive maxRelief is 0.
        /// </summary>
        public static int HeatRelief(MinigameResult r, int maxRelief)
        {
            if (maxRelief <= 0) return 0;
            if (r.Cancelled || !r.Success) return 0;
            double quality = Clamp01(r.Quality);
            int relief = (int)Math.Ceiling(maxRelief * quality - 0.0001);
            if (relief < 0) relief = 0;
            if (relief > maxRelief) relief = maxRelief;
            return relief;
        }

        /// <summary>"MISS" below 0.5, "OK" 0.5..0.79, "GREAT" 0.8..0.94, "PERFECT" at or above 0.95 (NaN = "MISS").</summary>
        public static string QualityLabel(float q)
        {
            if (!(q >= OkThreshold)) return "MISS";
            if (q < GreatThreshold) return "OK";
            if (q < PerfectThreshold) return "GREAT";
            return "PERFECT";
        }

        /// <summary>Clamps to 0..1; NaN becomes 0.</summary>
        public static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }
}
