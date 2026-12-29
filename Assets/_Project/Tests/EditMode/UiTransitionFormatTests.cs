#if UNITY_EDITOR
// UNITY_EDITOR guard (same as PauseMenuFormatTests): UiTransitionFormat lives in
// Scripts/Gameplay/Economy/UiTransitionFormat.cs (namespace Underlord.UI, UL.Gameplay assembly,
// BCL only). Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay
// assembly, so this file is compiled out there; Tools/WarRoomVerifier + Unity's EditMode Test
// Runner compile it in.
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure math tests for UiTransitionFormat (open-transition duration, ease-out cubic, alpha / scale curves, finished flag, reduced motion, card-name rule).</summary>
    [TestFixture]
    public class UiTransitionFormatTests
    {
        [Test]
        public void Constants_AreInSpecRange()
        {
            Assert.AreEqual(0.16f, UiTransitionFormat.FadeSeconds, 0.0001f, "fade 0.16 s");
            Assert.IsTrue(UiTransitionFormat.FadeSeconds >= 0.14f && UiTransitionFormat.FadeSeconds <= 0.18f, "0.14-0.18 s");
            Assert.AreEqual(0f, UiTransitionFormat.AlphaFrom, 0.0001f);
            Assert.AreEqual(1f, UiTransitionFormat.AlphaTo, 0.0001f);
            Assert.AreEqual(0.985f, UiTransitionFormat.ScaleFrom, 0.0001f);
            Assert.AreEqual(1f, UiTransitionFormat.ScaleTo, 0.0001f);
            Assert.AreEqual("_Frame", UiTransitionFormat.FrameSuffix);
            Assert.AreEqual("_Card", UiTransitionFormat.CardSuffix);
        }

        [Test]
        public void Clamp01_BoundsAndNaN()
        {
            Assert.AreEqual(0f, UiTransitionFormat.Clamp01(float.NaN));
            Assert.AreEqual(0f, UiTransitionFormat.Clamp01(-0.5f));
            Assert.AreEqual(0f, UiTransitionFormat.Clamp01(0f));
            Assert.AreEqual(0.25f, UiTransitionFormat.Clamp01(0.25f));
            Assert.AreEqual(1f, UiTransitionFormat.Clamp01(1f));
            Assert.AreEqual(1f, UiTransitionFormat.Clamp01(2.5f));
        }

        [Test]
        public void EaseOutCubic_ExactTable()
        {
            Assert.AreEqual(0f, UiTransitionFormat.EaseOutCubic(0f), 0.00001f);
            Assert.AreEqual(0.578125f, UiTransitionFormat.EaseOutCubic(0.25f), 0.00001f);
            Assert.AreEqual(0.875f, UiTransitionFormat.EaseOutCubic(0.5f), 0.00001f);
            Assert.AreEqual(0.984375f, UiTransitionFormat.EaseOutCubic(0.75f), 0.00001f);
            Assert.AreEqual(1f, UiTransitionFormat.EaseOutCubic(1f), 0.00001f);
            // clamped outside 0..1 / NaN
            Assert.AreEqual(0f, UiTransitionFormat.EaseOutCubic(-1f), 0.00001f);
            Assert.AreEqual(1f, UiTransitionFormat.EaseOutCubic(3f), 0.00001f);
            Assert.AreEqual(0f, UiTransitionFormat.EaseOutCubic(float.NaN), 0.00001f);
        }

        [Test]
        public void Progress_NormalisesAndGuards()
        {
            Assert.AreEqual(0f, UiTransitionFormat.Progress(0f, 0.16f), 0.00001f);
            Assert.AreEqual(0.5f, UiTransitionFormat.Progress(0.08f, 0.16f), 0.00001f);
            Assert.AreEqual(1f, UiTransitionFormat.Progress(0.16f, 0.16f), 0.00001f);
            Assert.AreEqual(1f, UiTransitionFormat.Progress(0.5f, 0.16f), 0.00001f);
            Assert.AreEqual(0f, UiTransitionFormat.Progress(-0.1f, 0.16f), 0.00001f);
            Assert.AreEqual(0f, UiTransitionFormat.Progress(float.NaN, 0.16f), 0.00001f);
            // bad durations
            Assert.AreEqual(0f, UiTransitionFormat.Progress(0f, 0f), 0.00001f);
            Assert.AreEqual(1f, UiTransitionFormat.Progress(0.01f, 0f), 0.00001f);
            Assert.AreEqual(0f, UiTransitionFormat.Progress(0f, float.NaN), 0.00001f);
            Assert.AreEqual(1f, UiTransitionFormat.Progress(0.01f, -1f), 0.00001f);
            Assert.AreEqual(1f, UiTransitionFormat.Progress(0.01f, float.PositiveInfinity), 0.00001f);
        }

        [Test]
        public void AlphaAt_StartMidEnd()
        {
            Assert.AreEqual(0f, UiTransitionFormat.AlphaAt(0f), 0.00001f, "t=0 alpha 0");
            Assert.AreEqual(0f, UiTransitionFormat.AlphaAt(-0.05f), 0.00001f, "negative elapsed stays 0");
            Assert.AreEqual(0.875f, UiTransitionFormat.AlphaAt(0.08f), 0.00001f, "mid (0.08 s) = ease(0.5)");
            Assert.AreEqual(1f, UiTransitionFormat.AlphaAt(0.16f), 0.00001f, "t=0.16 alpha 1");
            Assert.AreEqual(1f, UiTransitionFormat.AlphaAt(1f), 0.00001f, "past the end stays 1");
            Assert.AreEqual(0f, UiTransitionFormat.AlphaAt(float.NaN), 0.00001f, "NaN elapsed -> 0");
        }

        [Test]
        public void ScaleAt_StartMidEnd()
        {
            Assert.AreEqual(0.985f, UiTransitionFormat.ScaleAt(0f), 0.00001f, "t=0 scale 0.985");
            // 0.985 + 0.015 * 0.875 = 0.998125
            Assert.AreEqual(0.998125f, UiTransitionFormat.ScaleAt(0.08f), 0.00001f, "mid scale");
            Assert.AreEqual(1f, UiTransitionFormat.ScaleAt(0.16f), 0.00001f, "t=0.16 scale 1");
            Assert.AreEqual(1f, UiTransitionFormat.ScaleAt(5f), 0.00001f, "past the end stays 1");
            Assert.AreEqual(0.985f, UiTransitionFormat.ScaleAt(-1f), 0.00001f, "negative elapsed = start scale");
        }

        [Test]
        public void DurationOverloads_MatchDefault()
        {
            Assert.AreEqual(UiTransitionFormat.AlphaAt(0.04f, UiTransitionFormat.FadeSeconds), UiTransitionFormat.AlphaAt(0.04f), 0.00001f);
            Assert.AreEqual(UiTransitionFormat.ScaleAt(0.12f, UiTransitionFormat.FadeSeconds), UiTransitionFormat.ScaleAt(0.12f), 0.00001f);
            Assert.AreEqual(UiTransitionFormat.Finished(0.16f, UiTransitionFormat.FadeSeconds), UiTransitionFormat.Finished(0.16f));
        }

        [Test]
        public void CustomDuration_ScalesWithDuration()
        {
            // 0.25 s into a 0.5 s transition = half progress = ease(0.5) = 0.875
            Assert.AreEqual(0.875f, UiTransitionFormat.AlphaAt(0.25f, 0.5f), 0.00001f);
            Assert.AreEqual(0.998125f, UiTransitionFormat.ScaleAt(0.25f, 0.5f), 0.00001f);
            Assert.IsFalse(UiTransitionFormat.Finished(0.25f, 0.5f));
            Assert.IsTrue(UiTransitionFormat.Finished(0.5f, 0.5f));
            // a shorter custom duration finishes earlier
            Assert.AreEqual(1f, UiTransitionFormat.AlphaAt(0.05f, 0.05f), 0.00001f);
            Assert.IsTrue(UiTransitionFormat.Finished(0.05f, 0.05f));
        }

        [Test]
        public void ZeroDuration_SnapsToEndState()
        {
            Assert.AreEqual(1f, UiTransitionFormat.AlphaAt(0.01f, 0f), 0.00001f);
            Assert.AreEqual(1f, UiTransitionFormat.ScaleAt(0.01f, 0f), 0.00001f);
            Assert.AreEqual(0f, UiTransitionFormat.AlphaAt(0f, 0f), 0.00001f);
            Assert.AreEqual(0.985f, UiTransitionFormat.ScaleAt(0f, 0f), 0.00001f);
        }

        [Test]
        public void Finished_AtAndPastDuration()
        {
            Assert.IsFalse(UiTransitionFormat.Finished(0f));
            Assert.IsFalse(UiTransitionFormat.Finished(0.159f));
            Assert.IsTrue(UiTransitionFormat.Finished(0.16f));
            Assert.IsTrue(UiTransitionFormat.Finished(0.161f));
            Assert.IsTrue(UiTransitionFormat.Finished(2f));
            Assert.IsFalse(UiTransitionFormat.Finished(float.NaN), "NaN elapsed never finishes");
            Assert.IsFalse(UiTransitionFormat.Finished(0f, 0f), "zero duration at t=0 not finished");
            Assert.IsTrue(UiTransitionFormat.Finished(0.01f, 0f), "zero duration at t>0 finished");
            Assert.IsTrue(UiTransitionFormat.Finished(0.01f, float.NaN), "NaN duration finishes at t>0");
        }

        [Test]
        public void Curves_AreMonotonicAndBounded()
        {
            float prevAlpha = -1f;
            float prevScale = -1f;
            for (int i = 0; i <= 32; i++)
            {
                float t = i * (0.16f / 32f);
                float a = UiTransitionFormat.AlphaAt(t);
                float s = UiTransitionFormat.ScaleAt(t);
                Assert.IsTrue(a >= prevAlpha, "alpha monotonic at step " + i);
                Assert.IsTrue(s >= prevScale, "scale monotonic at step " + i);
                Assert.IsTrue(a >= 0f && a <= 1f, "alpha in 0..1");
                Assert.IsTrue(s >= 0.985f && s <= 1f, "scale in 0.985..1");
                prevAlpha = a;
                prevScale = s;
            }
            Assert.AreEqual(1f, prevAlpha, 0.00001f);
            Assert.AreEqual(1f, prevScale, 0.00001f);
        }

        [Test]
        public void EaseOut_IsFasterThanLinearEarly()
        {
            // ease-out cubic is ahead of linear at the midpoint
            Assert.IsTrue(UiTransitionFormat.EaseOutCubic(0.25f) > 0.25f);
            Assert.IsTrue(UiTransitionFormat.EaseOutCubic(0.5f) > 0.5f);
            Assert.IsTrue(UiTransitionFormat.AlphaAt(0.04f) > 0.25f);
        }

        [Test]
        public void ReducedMotion_FollowsCameraBob()
        {
            Assert.IsFalse(UiTransitionFormat.ReducedMotion(true), "camera bob on -> animation plays");
            Assert.IsTrue(UiTransitionFormat.ReducedMotion(false), "camera bob off -> reduced motion (snap)");
        }

        [Test]
        public void IsStretched_DetectsFullStretchAnchors()
        {
            Assert.IsTrue(UiTransitionFormat.IsStretched(0f, 0f, 1f, 1f));
            Assert.IsTrue(UiTransitionFormat.IsStretched(0.0005f, 0f, 0.9995f, 1f));
            Assert.IsFalse(UiTransitionFormat.IsStretched(0.5f, 0.5f, 0.5f, 0.5f), "centred card");
            Assert.IsFalse(UiTransitionFormat.IsStretched(0f, 0f, 1f, 0f), "bottom strip");
            Assert.IsFalse(UiTransitionFormat.IsStretched(0f, 1f, 1f, 0f), "top strip");
        }

        [Test]
        public void IsCardNodeName_MatchesFrameAndCardSuffixes()
        {
            Assert.IsTrue(UiTransitionFormat.IsCardNodeName("SETTINGS_Frame"));
            Assert.IsTrue(UiTransitionFormat.IsCardNodeName("INV_Card"));
            Assert.IsTrue(UiTransitionFormat.IsCardNodeName("AWAY_Frame"));
            Assert.IsFalse(UiTransitionFormat.IsCardNodeName("CREDITS_Hint"));
            Assert.IsFalse(UiTransitionFormat.IsCardNodeName("SETTINGS_Dimmer"));
            Assert.IsFalse(UiTransitionFormat.IsCardNodeName("Frame"));
            Assert.IsFalse(UiTransitionFormat.IsCardNodeName(""));
            Assert.IsFalse(UiTransitionFormat.IsCardNodeName(null));
        }
    }
}
#endif
