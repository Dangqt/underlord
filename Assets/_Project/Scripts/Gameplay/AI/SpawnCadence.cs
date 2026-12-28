using System;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Pure customer spawn cadence (plan.html section 05: "faster spawns at night"). Day and
    /// night each have their own real-seconds interval; night is expected to be shorter but the
    /// helper does not assume it (whichever interval is configured is used). Engine-free so the
    /// cadence is testable without Unity or a clock.
    /// </summary>
    public static class SpawnCadence
    {
        /// <summary>Interval in seconds for the current phase; 0 or less means spawning is off in that phase.</summary>
        public static float IntervalFor(bool isNight, float dayIntervalSec, float nightIntervalSec)
        {
            float interval = isNight ? nightIntervalSec : dayIntervalSec;
            if (float.IsNaN(interval) || interval <= 0f) return 0f;
            return interval;
        }

        /// <summary>True when the accumulator has reached the current phase's interval.</summary>
        public static bool ShouldSpawn(float accumulatorSec, bool isNight, float dayIntervalSec, float nightIntervalSec)
        {
            float interval = IntervalFor(isNight, dayIntervalSec, nightIntervalSec);
            if (interval <= 0f) return false;
            if (float.IsNaN(accumulatorSec)) return false;
            return accumulatorSec >= interval;
        }

        /// <summary>
        /// Adds deltaSec to the accumulator. When the current phase's interval is reached it
        /// sets spawn = true and carries the remainder over (so the cadence does not drift with
        /// frame rate). Returns the clamped accumulator; 0 when spawning is off in this phase.
        /// </summary>
        public static float Advance(float accumulatorSec, float deltaSec, bool isNight, float dayIntervalSec, float nightIntervalSec, out bool spawn)
        {
            spawn = false;
            float interval = IntervalFor(isNight, dayIntervalSec, nightIntervalSec);
            if (interval <= 0f) return 0f;
            float acc = accumulatorSec > 0f && !float.IsNaN(accumulatorSec) ? accumulatorSec : 0f;
            float dt = deltaSec > 0f && !float.IsNaN(deltaSec) ? deltaSec : 0f;
            acc += dt;
            if (acc >= interval)
            {
                spawn = true;
                // Carry at most one interval of slack so a long frame / stall cannot burst-spawn.
                acc -= interval;
                if (acc > interval) acc = interval;
            }
            return acc;
        }

        /// <summary>How many spawns a window of windowSec seconds produces in the given phase (whole intervals only).</summary>
        public static int CountInWindow(float windowSec, bool isNight, float dayIntervalSec, float nightIntervalSec)
        {
            float interval = IntervalFor(isNight, dayIntervalSec, nightIntervalSec);
            if (interval <= 0f || float.IsNaN(windowSec) || windowSec <= 0f) return 0;
            double count = Math.Floor(windowSec / interval + 1e-4);
            if (count <= 0.0) return 0;
            if (count > int.MaxValue) return int.MaxValue;
            return (int)count;
        }
    }
}
