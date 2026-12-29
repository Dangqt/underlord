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

        // ================================================================== MilestoneToastFormat

        [Test]
        public void Milestone_Constants_Timing_And_Colours()
        {
            Assert.AreEqual(2.5f, MilestoneToastFormat.DefaultSeconds, 0.0001f, "base default 2.5 s (mirror of HudToastUI.DefaultSeconds)");
            Assert.AreEqual(0.8f, MilestoneToastFormat.MilestoneBonusSeconds, 0.0001f, "milestone bonus +0.8 s");
            Assert.AreEqual("#F2B84B", MilestoneToastFormat.AccentHex, "gold/amber accent token");
            Assert.AreEqual("#FFF0C2", MilestoneToastFormat.TitleHex, "bright warm title token");
            Assert.AreEqual("#1A1206", MilestoneToastFormat.PillHex, "warm pill tint token");

            // RGB tokens match their hex strings (byte / 255 within 0.001).
            Assert.AreEqual(0xF2 / 255f, MilestoneToastFormat.Accent.R, 0.001f, "accent R");
            Assert.AreEqual(0xB8 / 255f, MilestoneToastFormat.Accent.G, 0.001f, "accent G");
            Assert.AreEqual(0x4B / 255f, MilestoneToastFormat.Accent.B, 0.001f, "accent B");
            Assert.AreEqual(0xFF / 255f, MilestoneToastFormat.Title.R, 0.001f, "title R");
            Assert.AreEqual(0xF0 / 255f, MilestoneToastFormat.Title.G, 0.001f, "title G");
            Assert.AreEqual(0xC2 / 255f, MilestoneToastFormat.Title.B, 0.001f, "title B");
            Assert.AreEqual(0x1A / 255f, MilestoneToastFormat.PillTint.R, 0.001f, "pill R");
            Assert.AreEqual(0x12 / 255f, MilestoneToastFormat.PillTint.G, 0.001f, "pill G");
            Assert.AreEqual(0x06 / 255f, MilestoneToastFormat.PillTint.B, 0.001f, "pill B");

            // Gold hue order R > G > B; title is brighter than the accent; the pill is dark.
            Assert.IsTrue(MilestoneToastFormat.Accent.R > MilestoneToastFormat.Accent.G && MilestoneToastFormat.Accent.G > MilestoneToastFormat.Accent.B, "accent is warm gold");
            Assert.IsTrue(MilestoneToastFormat.Title.R + MilestoneToastFormat.Title.G + MilestoneToastFormat.Title.B > MilestoneToastFormat.Accent.R + MilestoneToastFormat.Accent.G + MilestoneToastFormat.Accent.B, "title brighter than accent bar");
            Assert.IsTrue(MilestoneToastFormat.PillTint.R < 0.2f && MilestoneToastFormat.PillTint.G < 0.2f && MilestoneToastFormat.PillTint.B < 0.2f, "pill tint stays dark");
            Assert.IsTrue(MilestoneToastFormat.Title.R >= 0.9f && MilestoneToastFormat.Title.G >= 0.9f && MilestoneToastFormat.Title.B >= 0.7f, "title is a bright warm white");
        }

        [Test]
        public void Milestone_Classify_Money()
        {
            Assert.AreEqual(MilestoneToastKind.Money, MilestoneToastFormat.Classify("$10,000 clean"), "$ amount line");
            Assert.AreEqual(MilestoneToastKind.Money, MilestoneToastFormat.Classify("$1,000 in the bank"), "$ amount line with words");
            Assert.AreEqual(MilestoneToastKind.Money, MilestoneToastFormat.Classify("  $500 · first grand  "), "leading/trailing whitespace trimmed");
            Assert.AreEqual(MilestoneToastKind.Money, MilestoneToastFormat.Classify("$0"), "digit right after $");
            Assert.AreEqual(MilestoneToastKind.Money, MilestoneToastFormat.Classify("$10,000 milestone"), "milestone word + money prefix -> Money");

            Assert.AreEqual(MilestoneToastKind.Plain, MilestoneToastFormat.Classify("$"), "bare $ without a digit is not a milestone");
            Assert.AreEqual(MilestoneToastKind.Plain, MilestoneToastFormat.Classify("$abc"), "$ without digit is not a milestone");
            Assert.AreEqual(MilestoneToastKind.Plain, MilestoneToastFormat.Classify("Wages paid · $27"), "crew wage toast stays plain");
            Assert.AreEqual(MilestoneToastKind.Plain, MilestoneToastFormat.Classify("Cash: $500"), "money not at line start stays plain");
            Assert.IsTrue(MilestoneToastFormat.IsMilestone("$10,000 clean"), "IsMilestone true for money");
            Assert.IsFalse(MilestoneToastFormat.IsMilestone("Wages paid · $27"), "IsMilestone false for crew wage");
        }

        [Test]
        public void Milestone_Classify_Respect()
        {
            Assert.AreEqual(MilestoneToastKind.Respect, MilestoneToastFormat.Classify("Respect up — Respect 50"), "respect up");
            Assert.AreEqual(MilestoneToastKind.Respect, MilestoneToastFormat.Classify("Respect rank 2"), "respect rank");
            Assert.AreEqual(MilestoneToastKind.Respect, MilestoneToastFormat.Classify("Respect maxed — 100"), "respect max(ed)");
            Assert.AreEqual(MilestoneToastKind.Respect, MilestoneToastFormat.Classify("Max respect reached"), "max respect");
            Assert.AreEqual(MilestoneToastKind.Respect, MilestoneToastFormat.Classify("Respect title — Kingpin"), "respect title");
            Assert.AreEqual(MilestoneToastKind.Respect, MilestoneToastFormat.Classify("Respect unlocked"), "respect unlocked");
            Assert.AreEqual(MilestoneToastKind.Respect, MilestoneToastFormat.Classify("Respect milestone — 50"), "respect + milestone word");

            Assert.AreEqual(MilestoneToastKind.Plain, MilestoneToastFormat.Classify("Respect 10"), "plain respect stat");
            Assert.AreEqual(MilestoneToastKind.Plain, MilestoneToastFormat.Classify("Respect +5"), "plain respect delta is not a milestone");
            Assert.AreEqual(MilestoneToastKind.Plain, MilestoneToastFormat.Classify("Respect — 30"), "plain respect line");
            Assert.IsTrue(MilestoneToastFormat.IsMilestone("Respect up — Respect 50"), "IsMilestone true for respect");
        }

        [Test]
        public void Milestone_Classify_Rank()
        {
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("Level up — Level 4"), "level up");
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("Level-Up: rank 3"), "level-up hyphen");
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("LEVELUP"), "levelup no space");
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("Rank up — Made Man"), "rank up");
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("rank-up"), "rank-up hyphen");
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("New rank: Soldier"), "new rank");
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("Empire level 4"), "empire level");
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("Empire rank 2"), "empire rank");
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("Promoted to captain"), "promoted");
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("Max level reached"), "max level");
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("Rank 2 — Made Man"), "Rank <digit> prefix");
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("  rank 7"), "Rank <digit> after leading spaces");

            Assert.AreEqual(MilestoneToastKind.Plain, MilestoneToastFormat.Classify("Ranking up the coast"), "ranking up is not rank up");
            Assert.AreEqual(MilestoneToastKind.Plain, MilestoneToastFormat.Classify("Rank — the list"), "Rank without digit is plain");
            Assert.AreEqual(MilestoneToastKind.Plain, MilestoneToastFormat.Classify("Ranked 2nd in the county"), "Ranked is not Rank <digit>");
            Assert.AreEqual(MilestoneToastKind.Plain, MilestoneToastFormat.Classify("Level 4 unlocked"), "bare level line is plain");
        }

        [Test]
        public void Milestone_Classify_MilestoneWord_And_Case()
        {
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("Milestone: first city flipped"), "milestone word defaults to Rank");
            Assert.AreEqual(MilestoneToastKind.Respect, MilestoneToastFormat.Classify("Milestone — respect earned"), "milestone word + respect -> Respect");
            Assert.AreEqual(MilestoneToastKind.Money, MilestoneToastFormat.Classify("$10,000 milestone"), "milestone word + $ prefix -> Money");

            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("MILESTONE"), "case-insensitive milestone");
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("LEVEL UP"), "case-insensitive level up");
            Assert.AreEqual(MilestoneToastKind.Respect, MilestoneToastFormat.Classify("rEsPeCt Up"), "mixed case respect up");
            Assert.AreEqual(MilestoneToastKind.Rank, MilestoneToastFormat.Classify("PROMOTED"), "case-insensitive promoted");
        }

        [Test]
        public void Milestone_Classify_Plain_Real_Toasts_And_Nulls()
        {
            // Real lines raised by HudToastUI (CrewFormat) and BustedDirector (LawPromptFormat).
            string[] plain =
            {
                null, "", "   ", "\t\n",
                "Wages paid · $27",
                "Wages unpaid — crew loyalty is slipping",
                "Darlene unpaid — loyalty -8 (Restless 44)",
                "Darlene is Mutinous (loyalty 24) — output halved",
                "Darlene walked out (loyalty 0) — output stopped",
                "Frisk: clean - on your way.",
                "Respect 10",
                "Heat 12",
                "Day 3 · 14:00",
                "Saved · Day 3, 14:00"
            };
            for (int i = 0; i < plain.Length; i++)
            {
                Assert.AreEqual(MilestoneToastKind.Plain, MilestoneToastFormat.Classify(plain[i]), "plain: " + (plain[i] ?? "<null>"));
                Assert.IsFalse(MilestoneToastFormat.IsMilestone(plain[i]), "IsMilestone false: " + (plain[i] ?? "<null>"));
            }
        }

        [Test]
        public void Milestone_DisplaySeconds_Extends_Only_Milestones()
        {
            Assert.AreEqual(2.5f, MilestoneToastFormat.DisplaySeconds(2.5f, false), 0.0001f, "normal default unchanged");
            Assert.AreEqual(3f, MilestoneToastFormat.DisplaySeconds(3f, false), 0.0001f, "normal explicit seconds unchanged");
            Assert.AreEqual(1.2f, MilestoneToastFormat.DisplaySeconds(1.2f, false), 0.0001f, "normal short seconds unchanged");
            Assert.AreEqual(3.3f, MilestoneToastFormat.DisplaySeconds(2.5f, true), 0.0001f, "milestone default 2.5 -> 3.3");
            Assert.AreEqual(3.8f, MilestoneToastFormat.DisplaySeconds(3f, true), 0.0001f, "milestone explicit 3 -> 3.8");
            Assert.AreEqual(2.0f, MilestoneToastFormat.DisplaySeconds(1.2f, true), 0.0001f, "milestone short 1.2 -> 2.0");
            Assert.AreEqual(2.5f, MilestoneToastFormat.DisplaySeconds(float.NaN, false), 0.0001f, "NaN falls back to default (normal)");
            Assert.AreEqual(3.3f, MilestoneToastFormat.DisplaySeconds(float.NaN, true), 0.0001f, "NaN falls back to default then bonus");
            Assert.AreEqual(2.5f, MilestoneToastFormat.DisplaySeconds(float.PositiveInfinity, false), 0.0001f, "+Inf falls back to default");
            Assert.AreEqual(3.3f, MilestoneToastFormat.DisplaySeconds(float.NegativeInfinity, true), 0.0001f, "-Inf falls back then bonus");
            Assert.AreEqual(2.5f, MilestoneToastFormat.DisplaySeconds(0f, false), 0.0001f, "0 falls back to default");
            Assert.AreEqual(3.3f, MilestoneToastFormat.DisplaySeconds(-4f, true), 0.0001f, "negative falls back then bonus");
            for (int i = 0; i < 6; i++)
            {
                float[] probes = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 0f, -1f, 2.5f };
                float v = MilestoneToastFormat.DisplaySeconds(probes[i], true);
                Assert.IsFalse(float.IsNaN(v) || float.IsInfinity(v), "finite milestone seconds");
                Assert.AreEqual(MilestoneToastFormat.DisplaySeconds(probes[i], false) + 0.8f, v, 0.0001f, "milestone = base + 0.8");
            }
        }

        [Test]
        public void Milestone_TitleOf_And_PillOf()
        {
            MilestoneColor baseColor = new MilestoneColor(0.945f, 0.925f, 0.878f); // cream
            MilestoneColor titlePlain = MilestoneToastFormat.TitleOf(baseColor, false);
            Assert.AreEqual(baseColor.R, titlePlain.R, 0.0001f);
            Assert.AreEqual(baseColor.G, titlePlain.G, 0.0001f);
            Assert.AreEqual(baseColor.B, titlePlain.B, 0.0001f);
            MilestoneColor titleMilestone = MilestoneToastFormat.TitleOf(baseColor, true);
            Assert.AreEqual(MilestoneToastFormat.Title.R, titleMilestone.R, 0.0001f);
            Assert.AreEqual(MilestoneToastFormat.Title.G, titleMilestone.G, 0.0001f);
            Assert.AreEqual(MilestoneToastFormat.Title.B, titleMilestone.B, 0.0001f);

            MilestoneColor pillPlain = MilestoneToastFormat.PillOf(baseColor, false);
            Assert.AreEqual(baseColor.R, pillPlain.R, 0.0001f);
            Assert.AreEqual(baseColor.G, pillPlain.G, 0.0001f);
            Assert.AreEqual(baseColor.B, pillPlain.B, 0.0001f);
            MilestoneColor pillMilestone = MilestoneToastFormat.PillOf(baseColor, true);
            Assert.AreEqual(MilestoneToastFormat.PillTint.R, pillMilestone.R, 0.0001f);
            Assert.AreEqual(MilestoneToastFormat.PillTint.G, pillMilestone.G, 0.0001f);
            Assert.AreEqual(MilestoneToastFormat.PillTint.B, pillMilestone.B, 0.0001f);
        }
    }
}
#endif
