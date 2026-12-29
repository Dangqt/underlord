#if UNITY_EDITOR
// UNITY_EDITOR guard (same as HudCounterTests / UiTransitionFormatTests): ScreenEdgePulseFormat
// and ToastSlideFormat live in Scripts/Gameplay/Economy/ (namespace Underlord.UI, UL.Gameplay
// assembly, BCL only). Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the
// gameplay assembly, so this file is compiled out there; Tools/WarRoomVerifier + Unity's EditMode
// Test Runner compile it in.
using System;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Pure tests for the AAA Wave 4 HUD polish helpers:
    ///   ScreenEdgePulseFormat — screen-edge law vignette (clear 0 / investigating thin blue /
    ///     wanted + under-arrest breathing band / escalation flush decay / reduced motion / NaN).
    ///   ToastSlideFormat — HUD toast slide-in easing (ease-out cubic alpha + offset, optional
    ///     out-fade in the last HideSeconds, reduced-motion snap, NaN).
    /// </summary>
    [TestFixture]
    public class HudPolishTests
    {
        // ================================================================== ScreenEdgePulseFormat

        [Test]
        public void Edge_Constants_AreInSpecRange()
        {
            Assert.AreEqual(0.05f, ScreenEdgePulseFormat.InvestigatingMinAlpha, 0.0001f, "investigating floor 0.05");
            Assert.AreEqual(0.08f, ScreenEdgePulseFormat.InvestigatingMaxAlpha, 0.0001f, "investigating ceiling 0.08");
            Assert.IsTrue(ScreenEdgePulseFormat.InvestigatingMinAlpha >= 0.05f && ScreenEdgePulseFormat.InvestigatingMaxAlpha <= 0.08f, "investigating in 0.05..0.08");
            Assert.AreEqual(0.10f, ScreenEdgePulseFormat.WantedMinAlpha, 0.0001f, "wanted trough 0.10");
            Assert.AreEqual(0.16f, ScreenEdgePulseFormat.WantedMaxAlpha, 0.0001f, "wanted peak 0.16");
            Assert.IsTrue(ScreenEdgePulseFormat.WantedMinAlpha >= 0.10f && ScreenEdgePulseFormat.WantedMaxAlpha <= 0.16f, "wanted band in 0.10..0.16");
            Assert.AreEqual(0.12f, ScreenEdgePulseFormat.ReducedMotionAlpha, 0.0001f, "reduced-motion steady 0.12");
            Assert.IsTrue(ScreenEdgePulseFormat.ReducedMotionAlpha >= ScreenEdgePulseFormat.WantedMinAlpha && ScreenEdgePulseFormat.ReducedMotionAlpha <= ScreenEdgePulseFormat.WantedMaxAlpha, "reduced steady inside band");
            Assert.AreEqual(0.6f, ScreenEdgePulseFormat.MinHeatAmplitude, 0.0001f, "heat 0 amplitude 0.6");
            Assert.AreEqual(1.0f, ScreenEdgePulseFormat.WantedBreathHz, 0.0001f, "wanted 1.0 Hz");
            Assert.AreEqual(1.2f, ScreenEdgePulseFormat.ArrestBreathHz, 0.0001f, "arrest 1.2 Hz");
            Assert.IsTrue(ScreenEdgePulseFormat.WantedBreathHz >= 0.9f && ScreenEdgePulseFormat.WantedBreathHz <= 1.2f, "wanted Hz in 0.9..1.2");
            Assert.IsTrue(ScreenEdgePulseFormat.ArrestBreathHz >= 0.9f && ScreenEdgePulseFormat.ArrestBreathHz <= 1.2f, "arrest Hz in 0.9..1.2");
            Assert.AreEqual(0.35f, ScreenEdgePulseFormat.FlushAlpha, 0.0001f, "flush peak 0.35");
            Assert.AreEqual(0.5f, ScreenEdgePulseFormat.FlushSeconds, 0.0001f, "flush decay 0.5 s");
            Assert.IsTrue(ScreenEdgePulseFormat.FlushAlpha > ScreenEdgePulseFormat.WantedMaxAlpha, "flush stronger than breathing");
        }

        [Test]
        public void Edge_Clear_IsAlwaysZero()
        {
            for (int i = 0; i < 12; i++)
            {
                float t = i * 0.13f;
                Assert.AreEqual(0f, ScreenEdgePulseFormat.Alpha(0, t, 1f, 0f, false), 0.0001f, "clear alpha 0 at " + t);
                Assert.AreEqual(0f, ScreenEdgePulseFormat.Alpha(0, t, 1f, 0f, true), 0.0001f, "clear alpha 0 reduced");
            }
            EdgePulse clear = ScreenEdgePulseFormat.Evaluate(0, 0.1f, 1f, 0f, false);
            Assert.AreEqual(0f, clear.A, 0.0001f, "clear evaluates to 0");
            Assert.AreEqual(0f, clear.R, 0.0001f, "clear no tint R");
            Assert.AreEqual(0f, clear.G, 0.0001f, "clear no tint G");
            Assert.AreEqual(0f, clear.B, 0.0001f, "clear no tint B");
            Assert.AreEqual(ScreenEdgePulseFormat.ToneNone, clear.Tone, "clear tone none");
            Assert.AreEqual(0, clear.Tier);
            Assert.IsFalse(clear.Flush, "no flush on clear");

            // Out-of-range tiers clamp: negative / unknown -> clear.
            Assert.AreEqual(0f, ScreenEdgePulseFormat.Alpha(-3, 0.1f, 1f, 0f, false), 0.0001f, "negative tier clamps to clear");
            Assert.AreEqual(0, ScreenEdgePulseFormat.ClampTier(int.MinValue), "int.MinValue clamps to 0");
            Assert.AreEqual(4, ScreenEdgePulseFormat.ClampTier(int.MaxValue), "int.MaxValue clamps to 4");
            Assert.AreEqual(0, ScreenEdgePulseFormat.ToneOf(0), "clear tone");
            Assert.AreEqual(0, ScreenEdgePulseFormat.ToneOf(-1), "negative tone");
        }

        [Test]
        public void Edge_Investigating_ThinFaint_Steady_Blue_NoFlush()
        {
            Assert.AreEqual(ScreenEdgePulseFormat.ToneBlue, ScreenEdgePulseFormat.ToneOf(1), "investigating is cool blue");
            Assert.AreEqual(0f, ScreenEdgePulseFormat.BreathHz(1), 0.0001f, "investigating never breathes");
            Assert.AreEqual(0f, ScreenEdgePulseFormat.Breath01(1, 0.37f), 0.0001f, "investigating breath 0");

            for (int i = 0; i <= 20; i++)
            {
                float heat = i / 20f;
                float expected = 0.05f + (0.08f - 0.05f) * heat;
                Assert.AreEqual(expected, ScreenEdgePulseFormat.Alpha(1, 0.0f, heat, ScreenEdgePulseFormat.FlushSeconds, false), 0.0001f, "investigating alpha lerps by heat");
                // Steady: same value at any clock, and no flush even if the flush clock sits at 0.
                Assert.AreEqual(expected, ScreenEdgePulseFormat.Alpha(1, 0.53f, heat, 0f, false), 0.0001f, "investigating steady, flush ignored");
                Assert.AreEqual(expected, ScreenEdgePulseFormat.Alpha(1, 1.77f, heat, ScreenEdgePulseFormat.FlushSeconds, true), 0.0001f, "investigating steady under reduced motion");
                Assert.IsTrue(expected >= 0.05f - 0.0001f && expected <= 0.08f + 0.0001f, "investigating inside 0.05..0.08");
            }

            EdgePulse p = ScreenEdgePulseFormat.Evaluate(1, 0.3f, 0.5f, 0f, false);
            Assert.AreEqual(0.065f, p.A, 0.0001f, "mid heat investigating 0.065");
            Assert.AreEqual(ScreenEdgePulseFormat.BlueR, p.R, 0.0001f, "blue R");
            Assert.AreEqual(ScreenEdgePulseFormat.BlueG, p.G, 0.0001f, "blue G");
            Assert.AreEqual(ScreenEdgePulseFormat.BlueB, p.B, 0.0001f, "blue B");
            Assert.AreEqual(ScreenEdgePulseFormat.ToneBlue, p.Tone, "blue tone");
            Assert.IsFalse(p.Flush, "investigating never reports a flush");
        }

        [Test]
        public void Edge_Wanted_BreathingBand_Bounds_Periodic_MonotonicHalfCycle()
        {
            Assert.AreEqual(ScreenEdgePulseFormat.ToneCrimson, ScreenEdgePulseFormat.ToneOf(2), "wanted is crimson");
            Assert.AreEqual(ScreenEdgePulseFormat.ToneCrimson, ScreenEdgePulseFormat.ToneOf(3), "wanted_dead_or_alive is crimson");
            Assert.AreEqual(1.0f, ScreenEdgePulseFormat.BreathHz(2), 0.0001f, "wanted 1.0 Hz");
            Assert.AreEqual(1.0f, ScreenEdgePulseFormat.BreathHz(3), 0.0001f, "wanted_dead_or_alive 1.0 Hz");
            Assert.AreEqual(0f, ScreenEdgePulseFormat.Breath01(2, 0f), 0.0001f, "breath starts at trough 0");
            Assert.AreEqual(1f, ScreenEdgePulseFormat.Breath01(2, 0.5f), 0.0001f, "breath peaks at half period");
            Assert.AreEqual(0f, ScreenEdgePulseFormat.Breath01(2, 1.0f), 0.0001f, "breath back to 0 after one period");

            float period = 1f / ScreenEdgePulseFormat.WantedBreathHz;
            for (int tier = 2; tier <= 3; tier++)
            {
                float min = float.MaxValue, max = float.MinValue;
                float prev = -1f;
                for (int i = 0; i <= 400; i++)
                {
                    float t = period * 2f * i / 400f;
                    float a = ScreenEdgePulseFormat.Alpha(tier, t, 1f, ScreenEdgePulseFormat.FlushSeconds, false);
                    Assert.IsTrue(a >= ScreenEdgePulseFormat.WantedMinAlpha - 0.0001f, "alpha >= 0.10 at t=" + t + " got " + a);
                    Assert.IsTrue(a <= ScreenEdgePulseFormat.WantedMaxAlpha + 0.0001f, "alpha <= 0.16 at t=" + t + " got " + a);
                    if (a < min) min = a;
                    if (a > max) max = a;
                    float aLater = ScreenEdgePulseFormat.Alpha(tier, t + period, 1f, ScreenEdgePulseFormat.FlushSeconds, false);
                    Assert.AreEqual(a, aLater, 0.0002f, "periodic: alpha(t + period) == alpha(t)");
                    if (i > 0 && i <= 100) Assert.IsTrue(a >= prev - 0.0001f, "rising half-cycle monotonic");
                    if (i > 300 && i <= 400) Assert.IsTrue(a <= prev + 0.0001f, "falling half-cycle monotonic");
                    if (i > 200 && i <= 300) Assert.IsTrue(a >= prev - 0.0001f, "second rising half-cycle monotonic");
                    prev = a;
                }
                Assert.AreEqual(ScreenEdgePulseFormat.WantedMinAlpha, min, 0.0005f, "trough reaches 0.10");
                Assert.AreEqual(ScreenEdgePulseFormat.WantedMaxAlpha, max, 0.0005f, "peak reaches 0.16");
            }

            EdgePulse p = ScreenEdgePulseFormat.Evaluate(2, 0.5f, 1f, ScreenEdgePulseFormat.FlushSeconds, false);
            Assert.AreEqual(0.16f, p.A, 0.0001f, "peak alpha 0.16 at half period");
            Assert.AreEqual(ScreenEdgePulseFormat.CrimsonR, p.R, 0.0001f, "crimson R");
            Assert.AreEqual(ScreenEdgePulseFormat.CrimsonG, p.G, 0.0001f, "crimson G");
            Assert.AreEqual(ScreenEdgePulseFormat.CrimsonB, p.B, 0.0001f, "crimson B");
            Assert.AreEqual(ScreenEdgePulseFormat.ToneCrimson, p.Tone, "crimson tone");
            Assert.IsFalse(p.Flush, "no flush once decayed");
        }

        [Test]
        public void Edge_UnderArrest_IsBlue_AndBreathesFaster()
        {
            Assert.AreEqual(ScreenEdgePulseFormat.ToneBlue, ScreenEdgePulseFormat.ToneOf(4), "under arrest is cool blue");
            Assert.AreEqual(1.2f, ScreenEdgePulseFormat.BreathHz(4), 0.0001f, "under arrest 1.2 Hz");
            float period = 1f / ScreenEdgePulseFormat.ArrestBreathHz;
            Assert.AreEqual(1f, ScreenEdgePulseFormat.Breath01(4, period * 0.5f), 0.0001f, "arrest peak at half its period");
            Assert.AreEqual(0f, ScreenEdgePulseFormat.Breath01(4, period), 0.0001f, "arrest back to trough after one period");

            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i <= 300; i++)
            {
                float t = period * i / 300f;
                float a = ScreenEdgePulseFormat.Alpha(4, t, 1f, ScreenEdgePulseFormat.FlushSeconds, false);
                Assert.IsTrue(a >= ScreenEdgePulseFormat.WantedMinAlpha - 0.0001f, "arrest alpha >= 0.10");
                Assert.IsTrue(a <= ScreenEdgePulseFormat.WantedMaxAlpha + 0.0001f, "arrest alpha <= 0.16");
                if (a < min) min = a;
                if (a > max) max = a;
            }
            Assert.AreEqual(0.10f, min, 0.0005f, "arrest trough 0.10");
            Assert.AreEqual(0.16f, max, 0.0005f, "arrest peak 0.16");

            EdgePulse p = ScreenEdgePulseFormat.Evaluate(4, period * 0.5f, 1f, ScreenEdgePulseFormat.FlushSeconds, false);
            Assert.AreEqual(0.16f, p.A, 0.0001f, "arrest peak alpha");
            Assert.AreEqual(ScreenEdgePulseFormat.BlueR, p.R, 0.0001f, "arrest blue R");
            Assert.AreEqual(ScreenEdgePulseFormat.BlueG, p.G, 0.0001f, "arrest blue G");
            Assert.AreEqual(ScreenEdgePulseFormat.BlueB, p.B, 0.0001f, "arrest blue B");
            Assert.AreEqual(1.2f / 1.0f, ScreenEdgePulseFormat.BreathHz(4) / ScreenEdgePulseFormat.BreathHz(2), 0.0001f, "arrest breathes faster than wanted");
        }

        [Test]
        public void Edge_Heat01_WeightsAmplitude_StaysInsideBand()
        {
            // heat 0: 0.10 + 0.06 * breath * 0.6 -> peak 0.136.
            float max0 = 0f, min0 = 1f;
            float maxHalf = 0f;
            for (int i = 0; i <= 200; i++)
            {
                float t = 0.5f * i / 200f; // one full 1 Hz period
                float a0 = ScreenEdgePulseFormat.Alpha(2, t, 0f, ScreenEdgePulseFormat.FlushSeconds, false);
                float ah = ScreenEdgePulseFormat.Alpha(2, t, 0.5f, ScreenEdgePulseFormat.FlushSeconds, false);
                float a1 = ScreenEdgePulseFormat.Alpha(2, t, 1f, ScreenEdgePulseFormat.FlushSeconds, false);
                Assert.IsTrue(a0 <= ah + 0.0001f && ah <= a1 + 0.0001f, "higher heat never lowers the alpha at t=" + t);
                if (a0 > max0) max0 = a0;
                if (a0 < min0) min0 = a0;
                if (ah > maxHalf) maxHalf = ah;
                Assert.IsTrue(a0 >= 0.10f - 0.0001f && a0 <= 0.16f + 0.0001f, "heat 0 stays in band");
            }
            Assert.AreEqual(0.10f, min0, 0.0005f, "heat 0 trough 0.10");
            Assert.AreEqual(0.10f + 0.06f * 0.6f, max0, 0.0005f, "heat 0 peak 0.136");
            Assert.AreEqual(0.10f + 0.06f * 0.8f, maxHalf, 0.0005f, "heat 0.5 peak 0.148");

            // NaN heat behaves like 0 (never NaN, still inside the band).
            float nan = ScreenEdgePulseFormat.Alpha(2, 0.5f, float.NaN, ScreenEdgePulseFormat.FlushSeconds, false);
            Assert.IsFalse(float.IsNaN(nan), "NaN heat -> finite");
            Assert.AreEqual(0.10f + 0.06f * 0.6f, nan, 0.0005f, "NaN heat -> heat 0 amplitude");
            Assert.AreEqual(0f, ScreenEdgePulseFormat.Clamp01(float.NaN), 0.0001f, "Clamp01 NaN -> 0");
        }

        [Test]
        public void Edge_Flush_DecaysOverHalfSecond_FromPeak()
        {
            Assert.AreEqual(1f, ScreenEdgePulseFormat.Flush01(0f), 0.0001f, "flush 1 at 0");
            Assert.AreEqual(1f, ScreenEdgePulseFormat.Flush01(-0.2f), 0.0001f, "flush 1 before 0");
            Assert.AreEqual(0.5f, ScreenEdgePulseFormat.Flush01(0.25f), 0.0001f, "flush 0.5 at quarter... mid");
            Assert.AreEqual(0f, ScreenEdgePulseFormat.Flush01(0.5f), 0.0001f, "flush 0 at FlushSeconds");
            Assert.AreEqual(0f, ScreenEdgePulseFormat.Flush01(9f), 0.0001f, "flush 0 after");

            // Alpha at the escalation instant is exactly the 0.35 peak (seconds 0 -> breathing trough).
            Assert.AreEqual(0.35f, ScreenEdgePulseFormat.Alpha(2, 0f, 1f, 0f, false), 0.0001f, "flush peak 0.35");
            EdgePulse first = ScreenEdgePulseFormat.Evaluate(2, 0f, 1f, 0f, false);
            Assert.IsTrue(first.Flush, "flush flag set at the peak");
            Assert.AreEqual(0.35f, first.A, 0.0001f, "evaluate peak 0.35");
            Assert.AreEqual(ScreenEdgePulseFormat.ToneCrimson, first.Tone, "flush keeps the tier tint");

            // Strictly decaying over the flush window, never above 0.35.
            float prev = float.MaxValue;
            for (int i = 0; i <= 50; i++)
            {
                float e = ScreenEdgePulseFormat.FlushSeconds * i / 50f;
                float a = ScreenEdgePulseFormat.Alpha(2, 0f, 1f, e, false);
                Assert.IsTrue(a <= 0.35f + 0.0001f, "flush never above 0.35");
                Assert.IsTrue(a <= prev + 0.00001f, "flush decays monotonically");
                if (e < 0.30f) Assert.IsTrue(a > 0.10f, "flush dominates early in the decay");
                prev = a;
            }

            // Mid flush: 0.35 * 0.5 = 0.175 (body at t=0 is 0.10).
            Assert.AreEqual(0.175f, ScreenEdgePulseFormat.Alpha(2, 0f, 1f, 0.25f, false), 0.0001f, "flush mid 0.175");
            EdgePulse mid = ScreenEdgePulseFormat.Evaluate(2, 0f, 1f, 0.25f, false);
            Assert.IsTrue(mid.Flush, "flush flag mid");
            Assert.AreEqual(0.175f, mid.A, 0.0001f);

            // Once decayed, alpha returns to the breathing body.
            Assert.AreEqual(0.10f, ScreenEdgePulseFormat.Alpha(2, 0f, 1f, ScreenEdgePulseFormat.FlushSeconds, false), 0.0001f, "back to body");
            EdgePulse done = ScreenEdgePulseFormat.Evaluate(2, 0f, 1f, ScreenEdgePulseFormat.FlushSeconds, false);
            Assert.IsFalse(done.Flush, "flush flag cleared");
            Assert.IsFalse(ScreenEdgePulseFormat.Evaluate(2, 0f, 1f, 0.5f, false).Flush, "no flush flag at exactly FlushSeconds");

            // Flush also applies to wanted_dead_or_alive and a fresh under_arrest.
            Assert.AreEqual(0.35f, ScreenEdgePulseFormat.Alpha(3, 0f, 1f, 0f, false), 0.0001f, "flush on wanted_dead_or_alive");
            Assert.AreEqual(0.35f, ScreenEdgePulseFormat.Alpha(4, 0f, 1f, 0f, false), 0.0001f, "flush on fresh under_arrest");
        }

        [Test]
        public void Edge_ShouldFlush_OnlyOnEscalationIntoWantedOrAbove()
        {
            bool[,] expected =
            {
                // next: 0      1      2      3      4
                { false, false, true,  true,  true  }, // prev 0 clear
                { false, false, true,  true,  true  }, // prev 1 investigating
                { false, false, false, true,  true  }, // prev 2 wanted
                { false, false, false, false, true  }, // prev 3 wanted_dead_or_alive
                { false, false, false, false, false }, // prev 4 under_arrest
            };
            for (int p = 0; p <= 4; p++)
            {
                for (int n = 0; n <= 4; n++)
                {
                    Assert.AreEqual(expected[p, n], ScreenEdgePulseFormat.ShouldFlush(p, n), "ShouldFlush(" + p + "," + n + ")");
                }
            }
            Assert.IsFalse(ScreenEdgePulseFormat.ShouldFlush(-5, 1), "negative prev clamps to clear, investigating does not flush");
            Assert.IsTrue(ScreenEdgePulseFormat.ShouldFlush(-5, 2), "clear -> wanted flushes");
            Assert.IsTrue(ScreenEdgePulseFormat.ShouldFlush(1, 99), "huge next clamps to under_arrest -> flushes");
            Assert.IsFalse(ScreenEdgePulseFormat.ShouldFlush(99, 99), "under_arrest -> under_arrest does not re-flush");
        }

        [Test]
        public void Edge_ReducedMotion_Steady_NoBreathing_NoFlush()
        {
            for (int i = 0; i <= 40; i++)
            {
                float t = i * 0.125f;
                Assert.AreEqual(0.12f, ScreenEdgePulseFormat.Alpha(2, t, 1f, ScreenEdgePulseFormat.FlushSeconds, true), 0.0001f, "reduced wanted steady 0.12");
                Assert.AreEqual(0.12f, ScreenEdgePulseFormat.Alpha(3, t, 1f, 0f, true), 0.0001f, "reduced wanted_dead steady 0.12 even at flush 0");
                Assert.AreEqual(0.12f, ScreenEdgePulseFormat.Alpha(4, t, 0f, 0f, true), 0.0001f, "reduced arrest steady 0.12 even at flush 0");
                Assert.AreEqual(0.065f, ScreenEdgePulseFormat.Alpha(1, t, 0.5f, 0f, true), 0.0001f, "reduced investigating keeps thin steady alpha");
                Assert.AreEqual(0f, ScreenEdgePulseFormat.Alpha(0, t, 1f, 0f, true), 0.0001f, "reduced clear 0");
            }
            EdgePulse p = ScreenEdgePulseFormat.Evaluate(2, 0.5f, 1f, 0f, true);
            Assert.AreEqual(0.12f, p.A, 0.0001f, "reduced evaluate alpha");
            Assert.IsFalse(p.Flush, "reduced never reports a flush");
            Assert.AreEqual(ScreenEdgePulseFormat.ToneCrimson, p.Tone, "reduced keeps the tint");
        }

        [Test]
        public void Edge_NaN_And_Infinity_AreSafe()
        {
            Assert.AreEqual(0f, ScreenEdgePulseFormat.Breath01(2, float.NaN), 0.0001f, "NaN seconds -> breath 0");
            Assert.AreEqual(0f, ScreenEdgePulseFormat.Breath01(2, float.PositiveInfinity), 0.0001f, "+Inf seconds -> breath 0");
            Assert.AreEqual(0f, ScreenEdgePulseFormat.Breath01(2, float.NegativeInfinity), 0.0001f, "-Inf seconds -> breath 0");
            Assert.AreEqual(0f, ScreenEdgePulseFormat.Flush01(float.NaN), 0.0001f, "NaN flush -> 0");
            Assert.AreEqual(0f, ScreenEdgePulseFormat.Flush01(float.PositiveInfinity), 0.0001f, "+Inf flush -> 0");
            Assert.AreEqual(1f, ScreenEdgePulseFormat.Flush01(float.NegativeInfinity), 0.0001f, "-Inf flush -> 1");

            float[] bad = { float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            foreach (float s in bad)
            {
                foreach (float f in bad)
                {
                    foreach (int tier in new[] { 0, 1, 2, 3, 4 })
                    {
                        float a = ScreenEdgePulseFormat.Alpha(tier, s, float.NaN, f, false);
                        Assert.IsFalse(float.IsNaN(a) || float.IsInfinity(a), "alpha finite for tier " + tier + " s=" + s + " f=" + f);
                        Assert.IsTrue(a >= 0f && a <= ScreenEdgePulseFormat.FlushAlpha + 0.0001f, "alpha within 0..0.35");
                        EdgePulse p = ScreenEdgePulseFormat.Evaluate(tier, s, s, f, false);
                        Assert.IsFalse(float.IsNaN(p.A) || float.IsNaN(p.R) || float.IsNaN(p.G) || float.IsNaN(p.B), "evaluate finite");
                        Assert.IsTrue(p.R >= 0f && p.R <= 1f && p.G >= 0f && p.G <= 1f && p.B >= 0f && p.B <= 1f, "tint 0..1");
                    }
                }
            }
            // NaN seconds at flush peak still gives the flush peak (flush is independent of the clock).
            Assert.AreEqual(0.35f, ScreenEdgePulseFormat.Alpha(2, float.NaN, 1f, 0f, false), 0.0001f, "NaN clock + flush 0 -> 0.35");
            // NaN flush elapsed never flushes: alpha falls back to the breathing body.
            Assert.AreEqual(0.10f, ScreenEdgePulseFormat.Alpha(2, 0f, 1f, float.NaN, false), 0.0001f, "NaN flush -> body 0.10");
        }

        // ================================================================== ToastSlideFormat

        [Test]
        public void Toast_Constants_AreInSpecRange()
        {
            Assert.AreEqual(0.18f, ToastSlideFormat.SlideSeconds, 0.0001f, "slide 0.18 s");
            Assert.AreEqual(16f, ToastSlideFormat.SlidePixels, 0.0001f, "slide 16 px");
            Assert.AreEqual(0.12f, ToastSlideFormat.HideSeconds, 0.0001f, "hide fade 0.12 s");
            Assert.AreEqual(0f, ToastSlideFormat.StartAlpha, 0.0001f, "starts transparent");
            Assert.AreEqual(1f, ToastSlideFormat.EndAlpha, 0.0001f, "ends opaque");
            Assert.IsTrue(ToastSlideFormat.HideSeconds < ToastSlideFormat.SlideSeconds, "fade-out window shorter than the slide");
        }

        [Test]
        public void Toast_InAlpha_StartMidEnd_EaseOutCubic()
        {
            Assert.AreEqual(0f, ToastSlideFormat.InAlpha(0f), 0.0001f, "alpha 0 at t=0");
            Assert.AreEqual(1f, ToastSlideFormat.InAlpha(ToastSlideFormat.SlideSeconds), 0.0001f, "alpha 1 at SlideSeconds");
            Assert.AreEqual(1f, ToastSlideFormat.InAlpha(5f), 0.0001f, "alpha clamped at 1 after");

            float mid = ToastSlideFormat.InAlpha(ToastSlideFormat.SlideSeconds * 0.5f);
            Assert.AreEqual(0.875f, mid, 0.0001f, "ease-out cubic at half: 0.875");
            Assert.IsTrue(mid > 0.5f, "ease-out is ahead of linear at the midpoint");

            float quarter = ToastSlideFormat.InAlpha(ToastSlideFormat.SlideSeconds * 0.25f);
            Assert.AreEqual(1f - 0.75f * 0.75f * 0.75f, quarter, 0.0001f, "ease-out cubic at quarter: 0.578125");

            float prev = -1f;
            for (int i = 0; i <= 60; i++)
            {
                float a = ToastSlideFormat.InAlpha(ToastSlideFormat.SlideSeconds * i / 60f);
                Assert.IsTrue(a >= prev - 0.00001f, "alpha monotonic non-decreasing");
                Assert.IsTrue(a >= 0f && a <= 1f, "alpha within 0..1");
                prev = a;
            }
            Assert.AreEqual(0.875f, ToastSlideFormat.EaseOutCubic(0.5f), 0.0001f, "shared ease-out cubic");
        }

        [Test]
        public void Toast_OffsetAt_StartMidEnd_DropsIntoPlace()
        {
            Assert.AreEqual(16f, ToastSlideFormat.OffsetAt(0f), 0.0001f, "starts 16 px above rest");
            Assert.AreEqual(0f, ToastSlideFormat.OffsetAt(ToastSlideFormat.SlideSeconds), 0.0001f, "0 at SlideSeconds");
            Assert.AreEqual(0f, ToastSlideFormat.OffsetAt(1f), 0.0001f, "0 after");
            Assert.AreEqual(2f, ToastSlideFormat.OffsetAt(ToastSlideFormat.SlideSeconds * 0.5f), 0.0001f, "2 px at half (16 * 0.125)");
            Assert.AreEqual(16f * (1f - (1f - 0.75f * 0.75f * 0.75f)), ToastSlideFormat.OffsetAt(ToastSlideFormat.SlideSeconds * 0.25f), 0.0001f, "6.75 px at quarter");

            float prev = float.MaxValue;
            for (int i = 0; i <= 60; i++)
            {
                float o = ToastSlideFormat.OffsetAt(ToastSlideFormat.SlideSeconds * i / 60f);
                Assert.IsTrue(o <= prev + 0.00001f, "offset monotonic non-increasing");
                Assert.IsTrue(o >= 0f && o <= ToastSlideFormat.SlidePixels + 0.0001f, "offset within 0..16 px");
                prev = o;
            }
        }

        [Test]
        public void Toast_Finished_AtSlideEnd()
        {
            Assert.IsFalse(ToastSlideFormat.Finished(0f), "not finished at 0");
            Assert.IsFalse(ToastSlideFormat.Finished(ToastSlideFormat.SlideSeconds * 0.99f), "not finished just before end");
            Assert.IsTrue(ToastSlideFormat.Finished(ToastSlideFormat.SlideSeconds), "finished at SlideSeconds");
            Assert.IsTrue(ToastSlideFormat.Finished(10f), "finished after");
            Assert.IsTrue(ToastSlideFormat.Finished(0f, true), "reduced motion is finished at once");
        }

        [Test]
        public void Toast_OutAlpha_FadesInTheLastHideSeconds()
        {
            Assert.AreEqual(1f, ToastSlideFormat.OutAlpha(1f), 0.0001f, "opaque while holding");
            Assert.AreEqual(1f, ToastSlideFormat.OutAlpha(ToastSlideFormat.HideSeconds), 0.0001f, "opaque at the window start");
            Assert.AreEqual(0.5f, ToastSlideFormat.OutAlpha(ToastSlideFormat.HideSeconds * 0.5f), 0.0001f, "half at half the window");
            Assert.AreEqual(0.25f, ToastSlideFormat.OutAlpha(ToastSlideFormat.HideSeconds * 0.25f), 0.0001f, "quarter at quarter");
            Assert.AreEqual(0f, ToastSlideFormat.OutAlpha(0f), 0.0001f, "0 at expiry");
            Assert.AreEqual(0f, ToastSlideFormat.OutAlpha(-1f), 0.0001f, "0 past expiry");
            Assert.AreEqual(1f, ToastSlideFormat.OutAlpha(float.NaN), 0.0001f, "NaN remaining -> no fade (1)");
            Assert.AreEqual(1f, ToastSlideFormat.OutAlpha(0f, true), 0.0001f, "reduced motion never fades (snap)");

            float prev = -1f;
            for (int i = 0; i <= 30; i++)
            {
                float o = ToastSlideFormat.OutAlpha(ToastSlideFormat.HideSeconds * i / 30f);
                Assert.IsTrue(o >= prev - 0.00001f, "out alpha rises with remaining time");
                Assert.IsTrue(o >= 0f && o <= 1f, "out alpha within 0..1");
                prev = o;
            }
        }

        [Test]
        public void Toast_AlphaAt_IsMinOfInAndOut()
        {
            float slide = ToastSlideFormat.SlideSeconds;
            float hide = ToastSlideFormat.HideSeconds;
            // Mid slide, hold timer still long: slide-in alpha only.
            Assert.AreEqual(0.875f, ToastSlideFormat.AlphaAt(slide * 0.5f, 2f), 0.0001f, "mid slide, long hold -> 0.875");
            // Mid slide, only half the fade window left: the out-fade wins.
            Assert.AreEqual(0.5f, ToastSlideFormat.AlphaAt(slide * 0.5f, hide * 0.5f), 0.0001f, "mid slide, fading -> min 0.5");
            // At t = 0 nothing is visible even while the out-fade says 0.5.
            Assert.AreEqual(0f, ToastSlideFormat.AlphaAt(0f, hide * 0.5f), 0.0001f, "t=0 alpha 0");
            // Slide done, fading.
            Assert.AreEqual(0.25f, ToastSlideFormat.AlphaAt(slide, hide * 0.25f), 0.0001f, "slide done, fading -> 0.25");
            // Slide done, holding.
            Assert.AreEqual(1f, ToastSlideFormat.AlphaAt(slide, 1f), 0.0001f, "settled alpha 1");
            // Never exceeds either curve.
            for (int i = 0; i <= 20; i++)
            {
                for (int j = 0; j <= 20; j++)
                {
                    float e = slide * i / 20f;
                    float r = 2f * j / 20f;
                    float a = ToastSlideFormat.AlphaAt(e, r);
                    Assert.IsTrue(a >= 0f && a <= 1f, "alpha within 0..1");
                    Assert.IsTrue(a <= ToastSlideFormat.InAlpha(e) + 0.0001f, "alpha <= slide-in curve");
                    Assert.IsTrue(a <= ToastSlideFormat.OutAlpha(r) + 0.0001f, "alpha <= out-fade curve");
                }
            }
        }

        [Test]
        public void Toast_ReducedMotion_SnapsToRest()
        {
            Assert.IsTrue(ToastSlideFormat.ReducedMotion(false), "camera bob off -> reduced motion");
            Assert.IsFalse(ToastSlideFormat.ReducedMotion(true), "camera bob on -> normal motion");
            float[] times = { -1f, 0f, 0.03f, 0.09f, 0.18f, 1f };
            foreach (float t in times)
            {
                Assert.AreEqual(1f, ToastSlideFormat.InAlpha(t, true), 0.0001f, "reduced in alpha snaps to 1 at " + t);
                Assert.AreEqual(0f, ToastSlideFormat.OffsetAt(t, true), 0.0001f, "reduced offset 0 at " + t);
                Assert.AreEqual(1f, ToastSlideFormat.AlphaAt(t, 0.03f, true), 0.0001f, "reduced alpha stays 1 (snap) at " + t);
                Assert.IsTrue(ToastSlideFormat.Finished(t, true), "reduced always finished at " + t);
            }
        }

        [Test]
        public void Toast_NaN_Safe()
        {
            float[] bad = { float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            foreach (float b in bad)
            {
                float inA = ToastSlideFormat.InAlpha(b);
                Assert.IsFalse(float.IsNaN(inA) || float.IsInfinity(inA), "InAlpha finite for " + b);
                Assert.IsTrue(inA >= 0f && inA <= 1f, "InAlpha in 0..1 for " + b);
                float off = ToastSlideFormat.OffsetAt(b);
                Assert.IsFalse(float.IsNaN(off) || float.IsInfinity(off), "OffsetAt finite for " + b);
                Assert.IsTrue(off >= 0f && off <= ToastSlideFormat.SlidePixels + 0.0001f, "OffsetAt in 0..16 for " + b);
                float outA = ToastSlideFormat.OutAlpha(b);
                Assert.IsFalse(float.IsNaN(outA) || float.IsInfinity(outA), "OutAlpha finite for " + b);
                Assert.IsTrue(outA >= 0f && outA <= 1f, "OutAlpha in 0..1 for " + b);
                float both = ToastSlideFormat.AlphaAt(b, b);
                Assert.IsFalse(float.IsNaN(both) || float.IsInfinity(both), "AlphaAt finite for " + b);
                Assert.IsTrue(both >= 0f && both <= 1f, "AlphaAt in 0..1 for " + b);
            }
            // NaN elapsed behaves like t = 0: transparent, full 16 px offset.
            Assert.AreEqual(0f, ToastSlideFormat.InAlpha(float.NaN), 0.0001f, "NaN elapsed -> alpha 0");
            Assert.AreEqual(16f, ToastSlideFormat.OffsetAt(float.NaN), 0.0001f, "NaN elapsed -> 16 px");
            Assert.IsFalse(ToastSlideFormat.Finished(float.NaN), "NaN elapsed is not finished");
            Assert.AreEqual(0f, ToastSlideFormat.AlphaAt(0f, float.NaN), 0.0001f, "AlphaAt(0, NaN) -> 0 (slide-in governs)");
            Assert.AreEqual(1f, ToastSlideFormat.AlphaAt(ToastSlideFormat.SlideSeconds, float.NaN), 0.0001f, "AlphaAt(end, NaN) -> 1 (no out fade)");
        }
    }
}
#endif
