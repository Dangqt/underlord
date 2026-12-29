using System;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free maths for the AAA HUD counter micro-polish (HudController's clean / dirty
    /// cash readouts): a rolling number that eases toward its target, a change flash that fades
    /// back to the base colour, and the shared guards. BCL only (namespace Underlord.UI, UL.Gameplay
    /// assembly like the other *Format helpers); no UnityEngine types, EditMode-testable
    /// (Tools/WarRoomVerifier fixture HudCounterTests).
    ///
    /// RollingNumber (struct below):
    ///   From(1234)              settled at 1234 (no animation on the first seed)
    ///   SetTarget(1500)         roll starts from the current eased value (mid-roll retarget never
    ///                           jumps); snaps at once when snap == true or |target - current| &lt;=
    ///                           SnapThreshold (0.5); a target below 0 is clamped to 0 (cash never
    ///                           goes negative; the guard is defensive)
    ///   Step(dt)                advances ease-out cubic (roll duration 0.35 s) and returns true ONLY
    ///                           when the rounded Displayed integer changed — the widget rebuilds its
    ///                           "$1,234" string only then (no per-frame allocation)
    ///   Settled                 true once Displayed == Target; Step then returns false
    ///   dt guards               dt &lt;= 0 or NaN: no progress; +Infinity / huge dt or NaN math: snap
    ///
    /// Flash: FlashAlpha(elapsed, duration) decays 1 -&gt; 0 linearly over FlashDuration (0.25 s);
    /// FlashDirection(previous, next) is +1 on increase, -1 on decrease, 0 when unchanged.
    /// Reduced motion (camera bob off) is UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob);
    /// the widget snaps and skips flash/pulse, no separate UI-motion flag exists.
    /// </summary>
    public static class HudCounterFormat
    {
        /// <summary>Roll length in unscaled seconds (ease-out cubic from the start value to the target).</summary>
        public const float RollDuration = 0.35f;
        /// <summary>Snap at once when |target - current| &lt;= this many dollars (or whatever unit).</summary>
        public const float SnapThreshold = 0.5f;
        /// <summary>Change-flash fade length in unscaled seconds (alpha 1 -&gt; 0 linear).</summary>
        public const float FlashDuration = 0.25f;
        /// <summary>Lowest displayed/target value: cash never goes negative; anything below is clamped here.</summary>
        public const int MinDisplayed = 0;

        /// <summary>Clamp to &gt;= MinDisplayed (negative cash guard).</summary>
        public static int ClampNonNegative(int value)
        {
            return value < MinDisplayed ? MinDisplayed : value;
        }

        /// <summary>Ease-out cubic: 1 - (1 - t)^3, t clamped 0..1 (delegates to the shared transition curve).</summary>
        public static float EaseOutCubic(float t)
        {
            return UiTransitionFormat.EaseOutCubic(t);
        }

        /// <summary>Rounds current to the nearest whole number (floor(x + 0.5)); NaN/&lt; MinDisplayed -&gt; MinDisplayed; overflow-safe.</summary>
        public static int RoundToInt(float current)
        {
            if (float.IsNaN(current)) return MinDisplayed;
            if (current <= MinDisplayed) return MinDisplayed;
            if (current >= int.MaxValue) return int.MaxValue;
            return (int)Math.Floor(current + 0.5d);
        }

        /// <summary>
        /// Flash decay at elapsedSeconds for a flash lasting durationSeconds: 1 at/before 0, linear
        /// down to 0 at durationSeconds, 0 afterwards. NaN elapsed / NaN or non-positive duration -&gt; 0.
        /// </summary>
        public static float FlashAlpha(float elapsedSeconds, float durationSeconds)
        {
            if (float.IsNaN(elapsedSeconds) || float.IsNaN(durationSeconds) || durationSeconds <= 0f) return 0f;
            if (elapsedSeconds >= durationSeconds) return 0f;
            if (elapsedSeconds <= 0f) return 1f;
            return 1f - elapsedSeconds / durationSeconds;
        }

        /// <summary>Flash decay for the default FlashDuration (0.25 s).</summary>
        public static float FlashAlpha(float elapsedSeconds)
        {
            return FlashAlpha(elapsedSeconds, FlashDuration);
        }

        /// <summary>Flash direction for a value change: +1 increase, -1 decrease, 0 unchanged.</summary>
        public static int FlashDirection(int previousValue, int newValue)
        {
            if (newValue > previousValue) return 1;
            if (newValue < previousValue) return -1;
            return 0;
        }

        /// <summary>True once elapsedSeconds has reached the flash duration (or is NaN -&gt; treat as finished).</summary>
        public static bool FlashFinished(float elapsedSeconds, float durationSeconds)
        {
            if (float.IsNaN(elapsedSeconds) || float.IsNaN(durationSeconds)) return true;
            return elapsedSeconds >= durationSeconds;
        }

        /// <summary>Reduced-motion rule shared with UiTransitionFormat: camera head bob off (AccessibilityState.CameraBob == false) = snap, no flash, no pulse.</summary>
        public static bool ReducedMotion(bool cameraBobEnabled)
        {
            return UiTransitionFormat.ReducedMotion(cameraBobEnabled);
        }
    }

    /// <summary>
    /// A single rolling number (see HudCounterFormat). Value type: hold it in a field and call
    /// SetTarget / Step on that field directly (mutating methods). No allocations in Step.
    /// </summary>
    public struct HudRollingNumber
    {
        private int _target;
        private int _displayed;
        private float _current;
        private float _start;
        private float _elapsed;
        private bool _settled;

        /// <summary>Target the roll is easing toward (always &gt;= MinDisplayed).</summary>
        public int Target { get { return _target; } }
        /// <summary>Rounded integer currently shown (what the cached string was built from).</summary>
        public int Displayed { get { return _displayed; } }
        /// <summary>Eased float value (fractional between start and target).</summary>
        public float Current { get { return _current; } }
        /// <summary>Unscaled seconds spent in the current roll (clamped to RollDuration when settled).</summary>
        public float Elapsed { get { return _elapsed; } }
        /// <summary>True when Displayed == Target and Step has nothing left to do.</summary>
        public bool Settled { get { return _settled; } }

        /// <summary>Creates a settled roller at value (clamped to &gt;= 0).</summary>
        public static HudRollingNumber From(int value)
        {
            int v = HudCounterFormat.ClampNonNegative(value);
            HudRollingNumber r = new HudRollingNumber();
            r._target = v;
            r._displayed = v;
            r._current = v;
            r._start = v;
            r._elapsed = HudCounterFormat.RollDuration;
            r._settled = true;
            return r;
        }

        /// <summary>
        /// Sets a new target (clamped to &gt;= 0). Returns true when the target changed. Starting
        /// from the current eased value means a mid-roll retarget never jumps. Snaps immediately
        /// when snap is true or |target - current| &lt;= SnapThreshold. Re-setting the same target
        /// (including while a roll is in flight) returns false and leaves the roll running.
        /// </summary>
        public bool SetTarget(int target, bool snap = false)
        {
            int t = HudCounterFormat.ClampNonNegative(target);
            if (t == _target) return false;
            _target = t;
            if (snap || Math.Abs(t - _current) <= HudCounterFormat.SnapThreshold || float.IsNaN(_current))
            {
                SnapToTarget();
                return true;
            }
            _start = _current;
            _elapsed = 0f;
            _settled = false;
            return true;
        }

        /// <summary>Jumps straight to value (clamped): target, displayed, current, settled.</summary>
        public void SnapTo(int value)
        {
            int v = HudCounterFormat.ClampNonNegative(value);
            _target = v;
            _current = v;
            _start = v;
            _displayed = v;
            _elapsed = HudCounterFormat.RollDuration;
            _settled = true;
        }

        /// <summary>Jumps straight to the current target (settled).</summary>
        public void SnapToTarget()
        {
            _current = _target;
            _start = _target;
            _displayed = _target;
            _elapsed = HudCounterFormat.RollDuration;
            _settled = true;
        }

        /// <summary>
        /// Advances the roll by dt unscaled seconds (ease-out cubic over RollDuration). Returns true
        /// ONLY when the rounded Displayed integer changed — callers rebuild the formatted text
        /// only then. dt &lt;= 0 or NaN does nothing; +Infinity / huge dt or NaN maths snaps to the
        /// target. Settled rollers return false without touching anything.
        /// </summary>
        public bool Step(float dt)
        {
            if (_settled) return false;
            if (float.IsNaN(dt) || dt <= 0f) return false;

            int before = _displayed;
            _elapsed += dt;
            float t = _elapsed / HudCounterFormat.RollDuration;
            if (float.IsInfinity(_elapsed) || float.IsNaN(t) || t >= 1f)
            {
                SnapToTarget();
                return _displayed != before;
            }

            float p = HudCounterFormat.EaseOutCubic(t);
            float value = _start + (_target - _start) * p;
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                SnapToTarget();
                return _displayed != before;
            }

            _current = value;
            if (Math.Abs(_target - _current) <= HudCounterFormat.SnapThreshold)
            {
                SnapToTarget();
            }
            else
            {
                _displayed = HudCounterFormat.RoundToInt(_current);
            }
            return _displayed != before;
        }
    }
}
