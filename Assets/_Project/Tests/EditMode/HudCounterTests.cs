#if UNITY_EDITOR
// UNITY_EDITOR guard (same as UiTransitionFormatTests): HudCounterFormat / HeatPulseFormat live in
// Scripts/Gameplay/Economy/ (namespace Underlord.UI, UL.Gameplay assembly, BCL only).
// Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay assembly, so this
// file is compiled out there; Tools/WarRoomVerifier + Unity's EditMode Test Runner compile it in.
using System;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Pure tests for the AAA HUD counter micro-polish helpers: HudRollingNumber (roll duration,
    /// ease-out convergence, monotonicity, snap threshold, mid-roll retarget, dt / NaN / negative
    /// guards, displayed-change-only reporting for the formatted-string cache), HudCounterFormat
    /// (flash alpha + direction, reduced motion) and HeatPulseFormat (0 -> peak -> 0 envelope,
    /// scale gain, increase-only trigger, law-state tier table).
    /// </summary>
    [TestFixture]
    public class HudCounterTests
    {
        [Test]
        public void Constants_AreInSpecRange()
        {
            Assert.AreEqual(0.35f, HudCounterFormat.RollDuration, 0.0001f, "roll 0.35 s");
            Assert.IsTrue(HudCounterFormat.RollDuration >= 0.30f && HudCounterFormat.RollDuration <= 0.40f, "roll ~0.35 s");
            Assert.AreEqual(0.5f, HudCounterFormat.SnapThreshold, 0.0001f, "snap threshold 0.5");
            Assert.AreEqual(0.25f, HudCounterFormat.FlashDuration, 0.0001f, "flash 0.25 s");
            Assert.AreEqual(0, HudCounterFormat.MinDisplayed, "cash never negative");

            Assert.AreEqual(0.6f, HeatPulseFormat.PulseDuration, 0.0001f, "pulse 0.6 s");
            Assert.AreEqual(0.05f, HeatPulseFormat.PulseScaleGain, 0.0001f, "pulse scale gain 0.05");
            Assert.AreEqual(0.2f, HeatPulseFormat.PulsePeakFraction, 0.0001f, "pulse peak at 20%");
            Assert.IsTrue(HeatPulseFormat.PulsePeakFraction > 0f && HeatPulseFormat.PulsePeakFraction < 0.5f, "peak in the first half");
        }

        [Test]
        public void Roller_From_IsSettledAtValue()
        {
            HudRollingNumber r = HudRollingNumber.From(1234);
            Assert.IsTrue(r.Settled, "seeded roller is settled");
            Assert.AreEqual(1234, r.Displayed);
            Assert.AreEqual(1234, r.Target);
            Assert.AreEqual(1234f, r.Current, 0.0001f);
            Assert.IsFalse(r.Step(0.016f), "settled step reports no change");
            Assert.IsFalse(r.Step(5f), "settled step never moves");
            Assert.AreEqual(1234, r.Displayed);

            HudRollingNumber z = HudRollingNumber.From(-50);
            Assert.AreEqual(0, z.Displayed, "negative seed clamps to 0");
            Assert.AreEqual(0, z.Target);
            Assert.IsTrue(z.Settled);
        }

        [Test]
        public void Roller_Converges_OverDuration_Monotonic()
        {
            HudRollingNumber r = HudRollingNumber.From(100);
            Assert.IsTrue(r.SetTarget(300), "target changed");
            Assert.IsFalse(r.Settled, "starts rolling");

            int prev = r.Displayed;
            int steps = 0;
            bool reached = false;
            for (int i = 0; i < 240; i++)
            {
                steps++;
                r.Step(1f / 120f);
                Assert.IsTrue(r.Displayed >= prev, "monotonic non-decreasing at step " + i);
                Assert.IsTrue(r.Displayed <= 300, "never past the target");
                Assert.IsTrue(r.Current <= 300f + 0.0001f, "eased value never past the target");
                prev = r.Displayed;
                if (r.Settled) { reached = true; break; }
            }
            Assert.IsTrue(reached, "settles within the loop");
            Assert.AreEqual(300, r.Displayed);
            Assert.AreEqual(300, r.Target);
            Assert.AreEqual(300f, r.Current, 0.0001f);
            float settleSeconds = steps / 120f;
            Assert.IsTrue(settleSeconds <= HudCounterFormat.RollDuration + 0.0001f, "settles within RollDuration, got " + settleSeconds);
            Assert.IsTrue(settleSeconds >= 0.20f, "not instant, got " + settleSeconds);
            Assert.IsFalse(r.Step(1f / 120f), "settled step returns false");
            Assert.AreEqual(300, r.Displayed);
        }

        [Test]
        public void Roller_Decreasing_IsMonotonic_And_ClampsAtZero()
        {
            HudRollingNumber r = HudRollingNumber.From(300);
            Assert.IsTrue(r.SetTarget(100));
            int prev = r.Displayed;
            for (int i = 0; i < 240 && !r.Settled; i++)
            {
                r.Step(1f / 120f);
                Assert.IsTrue(r.Displayed <= prev, "monotonic non-increasing");
                Assert.IsTrue(r.Displayed >= 100, "never below target");
                Assert.IsTrue(r.Current >= 100f - 0.0001f);
                prev = r.Displayed;
            }
            Assert.IsTrue(r.Settled);
            Assert.AreEqual(100, r.Displayed);

            HudRollingNumber n = HudRollingNumber.From(100);
            Assert.IsTrue(n.SetTarget(-50));
            Assert.AreEqual(0, n.Target, "negative target clamps to 0");
            for (int i = 0; i < 240 && !n.Settled; i++)
            {
                n.Step(1f / 120f);
                Assert.IsTrue(n.Displayed >= 0, "never negative");
            }
            Assert.IsTrue(n.Settled);
            Assert.AreEqual(0, n.Displayed);
        }

        [Test]
        public void Roller_SnapThreshold_OnSetTarget_And_InStep()
        {
            HudRollingNumber r = HudRollingNumber.From(100);
            r.SetTarget(110);
            r.Step(0.05f); // ease(0.142857) = 0.3703 -> current ~103.70
            float cur = r.Current;
            Assert.IsTrue(cur > 103.5f && cur < 104.2f, "expected ~103.7, got " + cur);

            // 104 is within SnapThreshold (0.5) of the current eased value -> snaps immediately.
            Assert.IsTrue(r.SetTarget(104));
            Assert.IsTrue(r.Settled, "within 0.5 snaps at once");
            Assert.AreEqual(104, r.Displayed);
            Assert.AreEqual(104f, r.Current, 0.0001f);

            // A far target starts a new roll.
            Assert.IsTrue(r.SetTarget(200));
            Assert.IsFalse(r.Settled);
            Assert.AreEqual(104, r.Displayed, "displayed stays until the roll moves it");

            // Step auto-snaps once the remainder is within SnapThreshold (before RollDuration elapses).
            HudRollingNumber s = HudRollingNumber.From(0);
            s.SetTarget(10);
            int steps = 0;
            while (!s.Settled && steps < 100) { s.Step(0.016f); steps++; }
            Assert.IsTrue(s.Settled, "auto-snapped");
            Assert.AreEqual(10, s.Displayed);
            Assert.IsTrue(steps < 22, "snaps before the 0.35 s roll ends (steps " + steps + ")");
            Assert.IsTrue(s.Elapsed <= HudCounterFormat.RollDuration + 0.0001f);
        }

        [Test]
        public void Roller_Retarget_MidRoll_KeepsCurrent_NoJump()
        {
            HudRollingNumber r = HudRollingNumber.From(0);
            r.SetTarget(100);
            for (int i = 0; i < 6; i++) r.Step(0.02f); // 0.12 s -> ~71.6
            float before = r.Current;
            int shownBefore = r.Displayed;
            Assert.IsTrue(before > 60f && before < 80f, "mid-roll current " + before);
            Assert.AreEqual((int)Math.Floor(before + 0.5), shownBefore, "displayed is the rounded current");

            Assert.IsTrue(r.SetTarget(0), "retarget mid-roll");
            Assert.AreEqual(before, r.Current, 0.0001f, "no jump on retarget");
            Assert.AreEqual(shownBefore, r.Displayed, "displayed unchanged on retarget");
            Assert.IsFalse(r.Settled, "still rolling");

            r.Step(0.01f);
            Assert.IsTrue(r.Current < before, "now easing back down");
            Assert.IsTrue(r.Current > 0f);
            for (int i = 0; i < 240 && !r.Settled; i++) r.Step(0.016f);
            Assert.IsTrue(r.Settled);
            Assert.AreEqual(0, r.Displayed);

            // Same target while rolling: no restart, returns false.
            HudRollingNumber same = HudRollingNumber.From(0);
            same.SetTarget(50);
            same.Step(0.05f);
            float c = same.Current;
            float e = same.Elapsed;
            Assert.IsFalse(same.SetTarget(50), "same target is ignored");
            Assert.AreEqual(c, same.Current, 0.0001f);
            Assert.AreEqual(e, same.Elapsed, 0.0001f);
            Assert.IsFalse(same.Settled);
            Assert.IsFalse(same.SetTarget(50, true), "same target even with snap=true is ignored");
            Assert.IsFalse(same.Settled);
        }

        [Test]
        public void Roller_SnapFlag_SnapsImmediately()
        {
            HudRollingNumber r = HudRollingNumber.From(0);
            r.SetTarget(500, true);
            Assert.IsTrue(r.Settled, "snap=true skips the roll");
            Assert.AreEqual(500, r.Displayed);
            Assert.AreEqual(500, r.Target);
            Assert.IsFalse(r.Step(0.016f));
        }

        [Test]
        public void Roller_DtGuards_Zero_Negative_NaN_Large_Infinity()
        {
            HudRollingNumber r = HudRollingNumber.From(0);
            r.SetTarget(100);
            Assert.IsFalse(r.Step(0f), "dt 0 no progress");
            Assert.AreEqual(0, r.Displayed);
            Assert.IsFalse(r.Settled);
            Assert.IsFalse(r.Step(-0.5f), "negative dt ignored");
            Assert.AreEqual(0f, r.Current, 0.0001f);
            Assert.IsFalse(r.Settled, "still rolling after bad dt");
            Assert.IsFalse(r.Step(float.NaN), "NaN dt ignored");
            Assert.AreEqual(0f, r.Current, 0.0001f);
            Assert.IsFalse(r.Settled);
            Assert.IsFalse(r.Step(float.NegativeInfinity), "negative infinity dt ignored");
            Assert.IsFalse(r.Settled);

            r.Step(0.05f);
            Assert.IsTrue(r.Current > 0f, "a valid dt still rolls after ignored frames");

            HudRollingNumber big = HudRollingNumber.From(0);
            big.SetTarget(500);
            Assert.IsTrue(big.Step(100f), "huge dt reports the jump");
            Assert.AreEqual(500, big.Displayed, "huge dt snaps to target");
            Assert.IsTrue(big.Settled);

            HudRollingNumber inf = HudRollingNumber.From(0);
            inf.SetTarget(500);
            inf.Step(float.PositiveInfinity);
            Assert.AreEqual(500, inf.Displayed, "infinite dt snaps to target");
            Assert.IsTrue(inf.Settled);
            Assert.AreEqual(500, inf.Target);
            Assert.IsFalse(inf.Step(0.016f));
        }

        [Test]
        public void Helpers_RoundToInt_ClampNonNegative_NaNGuards()
        {
            Assert.AreEqual(0, HudCounterFormat.RoundToInt(float.NaN), "NaN rounds to 0");
            Assert.AreEqual(0, HudCounterFormat.RoundToInt(float.NegativeInfinity), "negative infinity clamps to 0");
            Assert.AreEqual(0, HudCounterFormat.RoundToInt(-3.2f), "negative clamps to 0");
            Assert.AreEqual(0, HudCounterFormat.RoundToInt(0f));
            Assert.AreEqual(0, HudCounterFormat.RoundToInt(0.4f), "0.4 rounds down");
            Assert.AreEqual(1, HudCounterFormat.RoundToInt(0.5f), "0.5 rounds up");
            Assert.AreEqual(124, HudCounterFormat.RoundToInt(123.5f));
            Assert.AreEqual(124, HudCounterFormat.RoundToInt(123.6f));
            Assert.AreEqual(int.MaxValue, HudCounterFormat.RoundToInt(float.PositiveInfinity), "overflow-safe");

            Assert.AreEqual(0, HudCounterFormat.ClampNonNegative(-7));
            Assert.AreEqual(0, HudCounterFormat.ClampNonNegative(int.MinValue));
            Assert.AreEqual(42, HudCounterFormat.ClampNonNegative(42));

            Assert.AreEqual(UiTransitionFormat.EaseOutCubic(0.5f), HudCounterFormat.EaseOutCubic(0.5f), 0.00001f, "shares the transition ease curve");
            Assert.AreEqual(0f, HudCounterFormat.EaseOutCubic(float.NaN), 0.00001f);
        }

        [Test]
        public void Roller_StepReportsDisplayedChangesOnly_AllocationCacheGuard()
        {
            HudRollingNumber r = HudRollingNumber.From(0);
            r.SetTarget(100);
            int last = r.Displayed;
            int rebuilds = 0;
            for (int i = 0; i < 600 && !r.Settled; i++)
            {
                bool changed = r.Step(1f / 240f);
                if (changed)
                {
                    rebuilds++;
                    Assert.IsTrue(r.Displayed != last, "Step true only when the rounded integer changed");
                }
                else
                {
                    Assert.IsTrue(r.Displayed == last, "Step false leaves Displayed unchanged (no rebuild needed)");
                }
                last = r.Displayed;
            }
            Assert.IsTrue(r.Settled);
            Assert.AreEqual(100, r.Displayed);
            Assert.IsTrue(rebuilds >= 1, "the roll reports changes");
            Assert.IsTrue(rebuilds <= 101, "at most one rebuild per distinct integer 0..100, got " + rebuilds);
            Assert.AreEqual(100, last);
            Assert.IsFalse(r.Step(1f / 240f), "no more rebuilds once settled");
        }

        [Test]
        public void FlashDirection_And_FlashAlpha()
        {
            Assert.AreEqual(1, HudCounterFormat.FlashDirection(100, 150), "increase -> +1");
            Assert.AreEqual(-1, HudCounterFormat.FlashDirection(150, 100), "decrease -> -1");
            Assert.AreEqual(0, HudCounterFormat.FlashDirection(100, 100), "unchanged -> 0");
            Assert.AreEqual(1, HudCounterFormat.FlashDirection(0, 1));
            Assert.AreEqual(-1, HudCounterFormat.FlashDirection(0, -1));

            Assert.AreEqual(1f, HudCounterFormat.FlashAlpha(0f), 0.0001f, "alpha 1 at the trigger");
            Assert.AreEqual(0.5f, HudCounterFormat.FlashAlpha(0.125f), 0.0001f, "half way = 0.5");
            Assert.AreEqual(0.25f, HudCounterFormat.FlashAlpha(0.1875f), 0.0001f, "three quarters = 0.25");
            Assert.AreEqual(0f, HudCounterFormat.FlashAlpha(0.25f), 0.0001f, "0 at the end");
            Assert.AreEqual(0f, HudCounterFormat.FlashAlpha(1f), 0.0001f, "0 past the end");
            Assert.AreEqual(1f, HudCounterFormat.FlashAlpha(-0.5f), 0.0001f, "negative elapsed clamps to the start");
            Assert.AreEqual(0f, HudCounterFormat.FlashAlpha(float.NaN), 0.0001f, "NaN elapsed -> 0");
            Assert.AreEqual(0f, HudCounterFormat.FlashAlpha(0.1f, 0f), 0.0001f, "zero duration -> 0");
            Assert.AreEqual(0f, HudCounterFormat.FlashAlpha(0.1f, -1f), 0.0001f, "negative duration -> 0");
            Assert.AreEqual(0f, HudCounterFormat.FlashAlpha(0.1f, float.NaN), 0.0001f, "NaN duration -> 0");
            Assert.AreEqual(HudCounterFormat.FlashAlpha(0.05f, HudCounterFormat.FlashDuration), HudCounterFormat.FlashAlpha(0.05f), 0.0001f, "overload matches default duration");

            Assert.IsFalse(HudCounterFormat.FlashFinished(0f, 0.25f));
            Assert.IsFalse(HudCounterFormat.FlashFinished(0.1f, 0.25f));
            Assert.IsTrue(HudCounterFormat.FlashFinished(0.25f, 0.25f));
            Assert.IsTrue(HudCounterFormat.FlashFinished(0.5f, 0.25f));
            Assert.IsTrue(HudCounterFormat.FlashFinished(float.NaN, 0.25f), "NaN elapsed is treated as finished");

            float prev = 1.1f;
            for (int i = 0; i <= 20; i++)
            {
                float a = HudCounterFormat.FlashAlpha(i * 0.0125f, 0.25f);
                Assert.IsTrue(a <= prev + 0.00001f, "flash fades monotonically at step " + i);
                Assert.IsTrue(a >= 0f && a <= 1f, "alpha in 0..1");
                prev = a;
            }
            Assert.AreEqual(0f, prev, 0.0001f);
        }

        [Test]
        public void HeatPulse_Envelope_ZeroPeakZero()
        {
            Assert.AreEqual(0f, HeatPulseFormat.Pulse(0f, 0.6f), 0.0001f, "0 at the start");
            Assert.AreEqual(0f, HeatPulseFormat.Pulse(-0.1f, 0.6f), 0.0001f, "0 before the start");
            Assert.AreEqual(1f, HeatPulseFormat.Pulse(0.12f, 0.6f), 0.0001f, "peak 1 at 0.2 * 0.6 s");
            Assert.AreEqual(1f, HeatPulseFormat.Pulse(0.12f), 0.0001f, "default-duration overload peaks the same");
            Assert.AreEqual(0f, HeatPulseFormat.Pulse(0.6f, 0.6f), 0.0001f, "0 at the end");
            Assert.AreEqual(0f, HeatPulseFormat.Pulse(0.61f, 0.6f), 0.0001f, "0 past the end");
            Assert.AreEqual(0f, HeatPulseFormat.Pulse(float.NaN, 0.6f), 0.0001f, "NaN elapsed -> 0");
            Assert.AreEqual(0f, HeatPulseFormat.Pulse(0.1f, 0f), 0.0001f, "zero duration -> 0");
            Assert.AreEqual(0f, HeatPulseFormat.Pulse(0.1f, -0.5f), 0.0001f, "negative duration -> 0");
            Assert.AreEqual(0f, HeatPulseFormat.Pulse(0.1f, float.NaN), 0.0001f, "NaN duration -> 0");
            Assert.AreEqual(HeatPulseFormat.Pulse(0.3f, HeatPulseFormat.PulseDuration), HeatPulseFormat.Pulse(0.3f), 0.0001f);

            // Rise [0, 0.12]: monotonic up to the peak.
            float prev = -0.01f;
            for (int i = 0; i <= 24; i++)
            {
                float p = HeatPulseFormat.Pulse(i * (0.12f / 24f), 0.6f);
                Assert.IsTrue(p >= prev - 0.00001f, "rising monotonically at step " + i);
                Assert.IsTrue(p >= 0f && p <= 1f, "in 0..1");
                prev = p;
            }
            Assert.AreEqual(1f, prev, 0.0001f, "reaches peak");

            // Decay [0.12, 0.6]: monotonic down to 0.
            prev = 1.01f;
            for (int i = 0; i <= 48; i++)
            {
                float p = HeatPulseFormat.Pulse(0.12f + i * ((0.6f - 0.12f) / 48f), 0.6f);
                Assert.IsTrue(p <= prev + 0.00001f, "decaying monotonically at step " + i);
                Assert.IsTrue(p >= 0f && p <= 1f, "in 0..1");
                prev = p;
            }
            Assert.AreEqual(0f, prev, 0.0001f, "decays back to 0");

            float mid = HeatPulseFormat.Pulse(0.3f, 0.6f);
            Assert.IsTrue(mid > 0f && mid < 1f, "mid decay is between 0 and 1, got " + mid);
        }

        [Test]
        public void HeatPulse_Scale01()
        {
            Assert.AreEqual(1f, HeatPulseFormat.Scale01(0f), 0.0001f, "rest scale 1");
            Assert.AreEqual(1.025f, HeatPulseFormat.Scale01(0.5f), 0.0001f, "half pulse 1.025");
            Assert.AreEqual(1.05f, HeatPulseFormat.Scale01(1f), 0.0001f, "peak 1.05");
            Assert.AreEqual(1.05f, HeatPulseFormat.Scale01(2.5f), 0.0001f, "clamped above 1");
            Assert.AreEqual(1f, HeatPulseFormat.Scale01(-1f), 0.0001f, "negative clamps to rest");
            Assert.AreEqual(1f, HeatPulseFormat.Scale01(float.NaN), 0.0001f, "NaN clamps to rest");
            Assert.AreEqual(0f, HeatPulseFormat.SmoothStep(0f), 0.0001f);
            Assert.AreEqual(0.5f, HeatPulseFormat.SmoothStep(0.5f), 0.0001f);
            Assert.AreEqual(1f, HeatPulseFormat.SmoothStep(1f), 0.0001f);
            Assert.AreEqual(0f, HeatPulseFormat.SmoothStep(float.NaN), 0.0001f);
        }

        [Test]
        public void HeatPulse_ShouldPulse_OnlyOnIncrease()
        {
            Assert.IsTrue(HeatPulseFormat.ShouldPulse(10, 11, 0, 0), "heat rise pulses");
            Assert.IsFalse(HeatPulseFormat.ShouldPulse(11, 11, 0, 0), "steady heat: no pulse");
            Assert.IsFalse(HeatPulseFormat.ShouldPulse(11, 10, 0, 0), "heat drop: no pulse");
            Assert.IsTrue(HeatPulseFormat.ShouldPulse(30, 30, 0, 1), "tier escalation with steady heat pulses");
            Assert.IsTrue(HeatPulseFormat.ShouldPulse(30, 30, 1, 2), "wanted tier up pulses");
            Assert.IsFalse(HeatPulseFormat.ShouldPulse(30, 30, 2, 1), "tier drop: no pulse");
            Assert.IsFalse(HeatPulseFormat.ShouldPulse(30, 30, 2, 2), "same tier: no pulse");
            Assert.IsTrue(HeatPulseFormat.ShouldPulse(30, 31, 2, 2), "heat rise inside same tier pulses");

            Assert.IsTrue(HeatPulseFormat.ShouldPulse(25, 26), "heat-only overload rise");
            Assert.IsFalse(HeatPulseFormat.ShouldPulse(26, 26), "heat-only overload steady");
            Assert.IsFalse(HeatPulseFormat.ShouldPulse(26, 25), "heat-only overload drop");
        }

        [Test]
        public void HeatPulse_StateTier_Table()
        {
            Assert.AreEqual(HeatPulseFormat.TierClear, HeatPulseFormat.StateTier("clear"));
            Assert.AreEqual(HeatPulseFormat.TierClear, HeatPulseFormat.StateTier(null));
            Assert.AreEqual(HeatPulseFormat.TierClear, HeatPulseFormat.StateTier(""));
            Assert.AreEqual(HeatPulseFormat.TierClear, HeatPulseFormat.StateTier("not_a_state"));
            Assert.AreEqual(HeatPulseFormat.TierInvestigating, HeatPulseFormat.StateTier("investigating"));
            Assert.AreEqual(HeatPulseFormat.TierWanted, HeatPulseFormat.StateTier("wanted"));
            Assert.AreEqual(HeatPulseFormat.TierWantedDeadOrAlive, HeatPulseFormat.StateTier("wanted_dead_or_alive"));
            Assert.AreEqual(HeatPulseFormat.TierUnderArrest, HeatPulseFormat.StateTier("under_arrest"));
            Assert.AreEqual(HeatPulseFormat.TierClear, HeatPulseFormat.StateTier("CLEAR"), "normalised before mapping");
            Assert.AreEqual(0, HeatPulseFormat.TierClear);
            Assert.AreEqual(1, HeatPulseFormat.TierInvestigating);
            Assert.AreEqual(2, HeatPulseFormat.TierWanted);
            Assert.AreEqual(3, HeatPulseFormat.TierWantedDeadOrAlive);
            Assert.AreEqual(4, HeatPulseFormat.TierUnderArrest);
        }

        [Test]
        public void ReducedMotion_FollowsCameraBob()
        {
            Assert.IsFalse(HudCounterFormat.ReducedMotion(true), "camera bob on -> counters roll + flash + pulse");
            Assert.IsTrue(HudCounterFormat.ReducedMotion(false), "camera bob off -> reduced motion (snap, no flash/pulse)");
            Assert.AreEqual(UiTransitionFormat.ReducedMotion(false), HudCounterFormat.ReducedMotion(false), "same rule as the UI transitions");
            Assert.AreEqual(UiTransitionFormat.ReducedMotion(true), HudCounterFormat.ReducedMotion(true), "same rule as the UI transitions");
        }
    }

}
#endif
