#if UNITY_EDITOR
// UNITY_EDITOR guard (same as CameraFeelTests): CrosshairFormat and AmbientPumpjackRules are pure
// BCL files in Scripts/Gameplay/Economy/CrosshairFormat.cs and Scripts/Gameplay/Presentation/
// AmbientPumpjackRules.cs (UL.Gameplay assembly). Tools/CoreVerifier compiles Tests/EditMode/**
// engine-free WITHOUT the gameplay assembly, so this file is compiled out there;
// Tools/WarRoomVerifier + Unity's EditMode Test Runner compile it in. The runtime appliers
// (CrosshairUI, AmbientPumpjackMotion — MonoBehaviours) are covered by the rocco_camera_feel_verify
// harness (real components under fake Unity) + HandsVerifier source guards.
using System;
using NUnit.Framework;
using Underlord.Gameplay;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Pure tests for the Wave 4 first-person polish helpers: the crosshair / reticle interaction
    /// pulse (CrosshairFormat: constants, TargetPulse 0 -> 1 -> 0 envelope, Evaluate idle / target /
    /// pulse / reduced-motion poses, NaN safety, Visible rule) and the ambient pumpjack nod
    /// (AmbientPumpjackRules: amplitude / frequency, sine curve, period, per-index phase offset,
    /// reduced motion, clock wrap, pumpjack / beam child name conventions).
    /// </summary>
    [TestFixture]
    public class AmbientMotionTests
    {
        // ================================================================== CrosshairFormat

        [Test]
        public void Crosshair_Constants_AreInSpecRange()
        {
            Assert.AreEqual(1920f, CrosshairFormat.ReferenceWidth, 0f);
            Assert.AreEqual(1080f, CrosshairFormat.ReferenceHeight, 0f);
            Assert.AreEqual(4f, CrosshairFormat.DotSizePx, 0f);
            Assert.AreEqual(0.40f, CrosshairFormat.DotAlphaIdle, 1e-6f);
            Assert.AreEqual(0.90f, CrosshairFormat.DotAlphaTarget, 1e-6f);
            Assert.IsTrue(CrosshairFormat.DotSizePx >= 2f && CrosshairFormat.DotSizePx <= 6f, "tiny centre dot 2..6 px");
            Assert.IsTrue(CrosshairFormat.DotAlphaIdle >= 0.25f && CrosshairFormat.DotAlphaIdle <= 0.55f, "soft idle dot opacity");
            Assert.AreEqual(26f, CrosshairFormat.RingSizeIdlePx, 0f);
            Assert.AreEqual(18f, CrosshairFormat.RingSizeTargetPx, 0f);
            Assert.AreEqual(5f, CrosshairFormat.RingPulseExpandPx, 0f);
            Assert.AreEqual(0.18f, CrosshairFormat.RingAlphaIdle, 1e-6f);
            Assert.AreEqual(0.85f, CrosshairFormat.RingAlphaTarget, 1e-6f);
            Assert.AreEqual(0.15f, CrosshairFormat.RingPulseAlphaGain, 1e-6f);
            Assert.AreEqual(0.10f, CrosshairFormat.RingPulseScaleGain, 1e-6f);
            Assert.AreEqual(0.18f, CrosshairFormat.PulseDuration, 0.0001f, "pulse ~0.18 s");
            Assert.IsTrue(CrosshairFormat.PulseDuration >= 0.14f && CrosshairFormat.PulseDuration <= 0.24f, "pulse 0.14..0.24 s");
            // target ring contracts from the idle ring and the pulse stays inside the idle spread
            Assert.IsTrue(CrosshairFormat.RingSizeTargetPx < CrosshairFormat.RingSizeIdlePx, "target ring contracts");
            Assert.IsTrue(CrosshairFormat.RingSizeTargetPx + CrosshairFormat.RingPulseExpandPx < CrosshairFormat.RingSizeIdlePx, "pulse peak stays tighter than idle");
            Assert.IsTrue(CrosshairFormat.RingAlphaIdle < CrosshairFormat.RingAlphaTarget, "target ring is brighter");
            Assert.AreEqual("#F5F1E6", CrosshairFormat.ReticleHex, "cream reticle tint");
            Assert.AreEqual(0.9607843f, CrosshairFormat.ReticleR, 1e-5f);
            Assert.AreEqual(0.9450980f, CrosshairFormat.ReticleG, 1e-5f);
            Assert.AreEqual(0.9019608f, CrosshairFormat.ReticleB, 1e-5f);
        }

        [Test]
        public void Crosshair_TargetPulse_EnvelopeZeroToOneToZero()
        {
            float d = CrosshairFormat.PulseDuration;
            Assert.AreEqual(0f, CrosshairFormat.TargetPulse(0f, d), 0f, "age 0 -> 0");
            Assert.AreEqual(1f, CrosshairFormat.TargetPulse(d * 0.5f, d), 1e-6f, "midpoint -> 1");
            Assert.AreEqual(0f, CrosshairFormat.TargetPulse(d, d), 0f, "age == duration -> 0");
            Assert.AreEqual(0f, CrosshairFormat.TargetPulse(d + 0.1f, d), 0f, "past the end -> 0");
            Assert.AreEqual(0f, CrosshairFormat.TargetPulse(-0.01f, d), 0f, "negative age -> 0");
            // quarter / three-quarter: sin(pi/4) = 0.7071
            Assert.AreEqual(0.70710678f, CrosshairFormat.TargetPulse(d * 0.25f, d), 1e-5f);
            Assert.AreEqual(0.70710678f, CrosshairFormat.TargetPulse(d * 0.75f, d), 1e-5f);
            // symmetry + rise then fall
            float prev = 0f;
            for (int i = 1; i <= 9; i++)
            {
                float t = d * i / 10f;
                float p = CrosshairFormat.TargetPulse(t, d);
                Assert.AreEqual(p, CrosshairFormat.TargetPulse(d - t, d), 1e-5f, "symmetric at " + i);
                if (i <= 5) Assert.IsTrue(p >= prev - 1e-6f, "rises to the midpoint");
                else Assert.IsTrue(p <= prev + 1e-6f, "falls after the midpoint");
                Assert.IsTrue(p >= 0f && p <= 1f, "in 0..1");
                prev = p;
            }
        }

        [Test]
        public void Crosshair_TargetPulse_GuardsNonFiniteAndBadDuration()
        {
            Assert.AreEqual(0f, CrosshairFormat.TargetPulse(float.NaN, 0.18f), 0f, "NaN elapsed");
            Assert.AreEqual(0f, CrosshairFormat.TargetPulse(0.05f, float.NaN), 0f, "NaN duration");
            Assert.AreEqual(0f, CrosshairFormat.TargetPulse(0.05f, 0f), 0f, "zero duration");
            Assert.AreEqual(0f, CrosshairFormat.TargetPulse(0.05f, -0.2f), 0f, "negative duration");
            Assert.AreEqual(0f, CrosshairFormat.TargetPulse(float.PositiveInfinity, 0.18f), 0f, "+inf elapsed");
            Assert.AreEqual(0f, CrosshairFormat.TargetPulse(float.NegativeInfinity, 0.18f), 0f, "-inf elapsed");
            Assert.AreEqual(0f, CrosshairFormat.TargetPulse(0.05f, float.PositiveInfinity), 0f, "+inf duration -> t 0 -> 0");
        }

        [Test]
        public void Crosshair_Evaluate_IdlePose()
        {
            CrosshairState s = CrosshairFormat.Evaluate(false, 0f, false);
            Assert.AreEqual(CrosshairFormat.DotAlphaIdle, s.DotAlpha, 1e-6f, "idle dot soft alpha");
            Assert.AreEqual(CrosshairFormat.RingAlphaIdle, s.RingAlpha, 1e-6f, "subtle idle ring");
            Assert.AreEqual(CrosshairFormat.RingSizeIdlePx, s.RingSize, 1e-6f, "idle ring spread");
            Assert.AreEqual(1f, s.RingScale, 1e-6f, "no scale at idle");
            // a pulse value without a target changes nothing
            CrosshairState s2 = CrosshairFormat.Evaluate(false, 1f, false);
            Assert.AreEqual(s.DotAlpha, s2.DotAlpha, 0f);
            Assert.AreEqual(s.RingAlpha, s2.RingAlpha, 0f);
            Assert.AreEqual(s.RingSize, s2.RingSize, 0f);
            Assert.AreEqual(1f, s2.RingScale, 1e-6f);
        }

        [Test]
        public void Crosshair_Evaluate_TargetPoseAndPulse()
        {
            CrosshairState t0 = CrosshairFormat.Evaluate(true, 0f, false);
            Assert.AreEqual(CrosshairFormat.DotAlphaTarget, t0.DotAlpha, 1e-6f, "target dot brighter");
            Assert.AreEqual(CrosshairFormat.RingAlphaTarget, t0.RingAlpha, 1e-6f, "target ring alpha");
            Assert.AreEqual(CrosshairFormat.RingSizeTargetPx, t0.RingSize, 1e-6f, "target ring contracted to 18 px");
            Assert.AreEqual(1f, t0.RingScale, 1e-6f, "settled scale 1");

            CrosshairState t1 = CrosshairFormat.Evaluate(true, 1f, false);
            Assert.AreEqual(0.90f, t1.DotAlpha, 1e-6f, "dot alpha snaps, not pulsed");
            Assert.AreEqual(1.0f, t1.RingAlpha, 1e-6f, "ring alpha at pulse peak clamped to 1.0 (0.85 + 0.15)");
            Assert.AreEqual(23f, t1.RingSize, 1e-5f, "ring spreads +5 px at pulse peak");
            Assert.AreEqual(1.10f, t1.RingScale, 1e-5f, "ring scales 1.10 at pulse peak");

            CrosshairState half = CrosshairFormat.Evaluate(true, 0.5f, false);
            Assert.AreEqual(0.925f, half.RingAlpha, 1e-5f);
            Assert.AreEqual(20.5f, half.RingSize, 1e-5f);
            Assert.AreEqual(1.05f, half.RingScale, 1e-5f);
        }

        [Test]
        public void Crosshair_Evaluate_FullEnvelopeAndPulseClamps()
        {
            float d = CrosshairFormat.PulseDuration;
            CrosshairState mid = CrosshairFormat.Evaluate(true, CrosshairFormat.TargetPulse(d * 0.5f, d), false);
            CrosshairState end = CrosshairFormat.Evaluate(true, CrosshairFormat.TargetPulse(d, d), false);
            Assert.AreEqual(1.0f, mid.RingAlpha, 1e-5f, "peak ring alpha 1.0");
            Assert.AreEqual(23f, mid.RingSize, 1e-4f, "peak ring size 23 px");
            Assert.AreEqual(1.10f, mid.RingScale, 1e-4f, "peak ring scale 1.10");
            Assert.AreEqual(CrosshairFormat.RingAlphaTarget, end.RingAlpha, 1e-6f, "settles back to 0.85");
            Assert.AreEqual(CrosshairFormat.RingSizeTargetPx, end.RingSize, 1e-6f, "settles back to 18 px");
            Assert.AreEqual(1f, end.RingScale, 1e-6f, "settles back to scale 1");

            CrosshairState t0 = CrosshairFormat.Evaluate(true, 0f, false);
            CrosshairState t1 = CrosshairFormat.Evaluate(true, 1f, false);
            CrosshairState over = CrosshairFormat.Evaluate(true, 5f, false);
            Assert.AreEqual(t1.RingSize, over.RingSize, 1e-6f, "pulse > 1 clamps to 1");
            Assert.AreEqual(t1.RingAlpha, over.RingAlpha, 1e-6f);
            Assert.AreEqual(t1.RingScale, over.RingScale, 1e-6f);
            CrosshairState neg = CrosshairFormat.Evaluate(true, -3f, false);
            Assert.AreEqual(t0.RingSize, neg.RingSize, 1e-6f, "negative pulse clamps to 0");
            CrosshairState nan = CrosshairFormat.Evaluate(true, float.NaN, false);
            Assert.AreEqual(t0.RingSize, nan.RingSize, 1e-6f, "NaN pulse -> 0");
            Assert.AreEqual(t0.RingAlpha, nan.RingAlpha, 1e-6f);
            Assert.AreEqual(1f, nan.RingScale, 1e-6f);
            CrosshairState inf = CrosshairFormat.Evaluate(true, float.PositiveInfinity, false);
            Assert.AreEqual(t1.RingSize, inf.RingSize, 1e-6f, "+inf pulse clamps to 1");
        }

        [Test]
        public void Crosshair_Evaluate_ReducedMotionIsStatic()
        {
            CrosshairState idle = CrosshairFormat.Evaluate(false, 0f, true);
            Assert.AreEqual(CrosshairFormat.DotAlphaIdle, idle.DotAlpha, 1e-6f);
            Assert.AreEqual(CrosshairFormat.RingAlphaIdle, idle.RingAlpha, 1e-6f);
            Assert.AreEqual(CrosshairFormat.RingSizeIdlePx, idle.RingSize, 1e-6f);
            Assert.AreEqual(1f, idle.RingScale, 1e-6f);
            // target at any pulse value: alpha snap only, no ring pulse / scale / spread animation
            for (int i = 0; i <= 10; i++)
            {
                float pulse = i / 10f;
                CrosshairState s = CrosshairFormat.Evaluate(true, pulse, true);
                Assert.AreEqual(CrosshairFormat.DotAlphaTarget, s.DotAlpha, 1e-6f, "dot alpha snapped at pulse " + pulse);
                Assert.AreEqual(CrosshairFormat.RingAlphaTarget, s.RingAlpha, 1e-6f, "ring alpha static at pulse " + pulse);
                Assert.AreEqual(CrosshairFormat.RingSizeTargetPx, s.RingSize, 1e-6f, "ring size static at pulse " + pulse);
                Assert.AreEqual(1f, s.RingScale, 1e-6f, "no scale animation at pulse " + pulse);
            }
            CrosshairState nan = CrosshairFormat.Evaluate(true, float.NaN, true);
            Assert.AreEqual(CrosshairFormat.RingSizeTargetPx, nan.RingSize, 1e-6f, "reduced motion NaN-safe");
        }

        [Test]
        public void Crosshair_Visible_OnlyWhileWorldOwnsInputAndPlayerExists()
        {
            Assert.IsTrue(CrosshairFormat.Visible(true, false, false, true), "gameplay: visible");
            Assert.IsFalse(CrosshairFormat.Visible(false, false, false, true), "timeScale <= 0 (pause/meta): hidden");
            Assert.IsFalse(CrosshairFormat.Visible(true, true, false, true), "UI screen / minigame blocks input: hidden");
            Assert.IsFalse(CrosshairFormat.Visible(true, false, true, true), "title / character select gate: hidden");
            Assert.IsFalse(CrosshairFormat.Visible(true, false, false, false), "no PlayerInteractor: hidden");
            Assert.IsFalse(CrosshairFormat.Visible(false, true, true, false), "everything off: hidden");
            Assert.IsTrue(CrosshairFormat.Visible(true, false, false, true, false), "no minigame window: visible");
            Assert.IsFalse(CrosshairFormat.Visible(true, false, false, true, true), "still pour/shake minigame window open: hidden");
        }

        // ================================================================== AmbientPumpjackRules

        [Test]
        public void Pumpjack_Constants_AreInSpecRange()
        {
            Assert.AreEqual(3.0f, AmbientPumpjackRules.AmplitudeDegrees, 0f);
            Assert.IsTrue(AmbientPumpjackRules.AmplitudeDegrees >= 2.5f && AmbientPumpjackRules.AmplitudeDegrees <= 3.5f, "amplitude 2.5..3.5 deg");
            Assert.AreEqual(0.18f, AmbientPumpjackRules.FrequencyHz, 1e-6f, "0.18 Hz");
            Assert.AreEqual(1f / 0.18f, AmbientPumpjackRules.PeriodSeconds, 1e-4f, "period ~5.56 s");
            Assert.AreEqual(0.37f, AmbientPumpjackRules.PhaseOffsetPerIndexRad, 1e-6f);
            Assert.AreEqual(0f, AmbientPumpjackRules.ReducedMotionFactor, 0f, "reduced motion = fully still");
            Assert.AreEqual(AmbientPumpjackRules.PeriodSeconds * 500f, AmbientPumpjackRules.ClockWrapSeconds, 1e-2f);
        }

        [Test]
        public void Pumpjack_Angle_ZeroQuarterHalfAndPeriod()
        {
            float period = AmbientPumpjackRules.PeriodSeconds;
            Assert.AreEqual(0f, AmbientPumpjackRules.AngleDegrees(0f, 0), 1e-5f, "t=0 -> 0");
            Assert.AreEqual(3f, AmbientPumpjackRules.AngleDegrees(period * 0.25f, 0), 1e-4f, "quarter period -> +3 deg");
            Assert.AreEqual(0f, AmbientPumpjackRules.AngleDegrees(period * 0.5f, 0), 1e-4f, "half period -> 0");
            Assert.AreEqual(-3f, AmbientPumpjackRules.AngleDegrees(period * 0.75f, 0), 1e-4f, "three-quarter period -> -3 deg");
            Assert.AreEqual(0f, AmbientPumpjackRules.AngleDegrees(period, 0), 1e-4f, "one period -> back to 0");
            Assert.AreEqual(0f, AmbientPumpjackRules.AngleDegrees(period * 2f, 0), 1e-3f, "two periods -> 0");
            // at 0.18 Hz the nod is slow: 1 s is only 64.8 degrees of phase
            float expected1s = 3f * (float)Math.Sin(2.0 * Math.PI * 0.18 * 1.0);
            Assert.AreEqual(expected1s, AmbientPumpjackRules.AngleDegrees(1f, 0), 1e-5f, "closed form at 1 s");
        }

        [Test]
        public void Pumpjack_Angle_StaysWithinAmplitude()
        {
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i <= 6000; i++)
            {
                float t = i * 0.01f;
                float a = AmbientPumpjackRules.AngleDegrees(t, 0);
                if (a < min) min = a;
                if (a > max) max = a;
                Assert.IsTrue(Math.Abs(a) <= AmbientPumpjackRules.AmplitudeDegrees + 1e-4f, "within +/- amplitude at t=" + t);
            }
            Assert.IsTrue(max > 2.95f, "reaches near +3 deg over 60 s, got " + max);
            Assert.IsTrue(min < -2.95f, "reaches near -3 deg over 60 s, got " + min);
        }

        [Test]
        public void Pumpjack_Angle_PerIndexPhaseOffsetIsTinyAndDeterministic()
        {
            float t = 1.3f;
            float a0 = AmbientPumpjackRules.AngleDegrees(t, 0);
            float a1 = AmbientPumpjackRules.AngleDegrees(t, 1);
            float a1Again = AmbientPumpjackRules.AngleDegrees(t, 1);
            Assert.AreEqual(a1, a1Again, 0f, "deterministic");
            float expected1 = 3f * (float)Math.Sin(2.0 * Math.PI * 0.18 * t + 0.37);
            Assert.AreEqual(expected1, a1, 1e-5f, "index 1 = index 0 phase + 0.37 rad");
            Assert.IsTrue(Math.Abs(a1 - a0) < 1.2f, "offset is small (not a full phase flip), got " + Math.Abs(a1 - a0));
            Assert.IsTrue(Math.Abs(a1 - a0) > 1e-4f, "indices are not in lockstep");
            float b2 = AmbientPumpjackRules.AngleDegrees(2.0f, 2);
            Assert.AreEqual(3f * (float)Math.Sin(2.0 * Math.PI * 0.18 * 2.0 + 2 * 0.37), b2, 1e-5f);
        }

        [Test]
        public void Pumpjack_Angle_ReducedMotionAndNonFiniteTime()
        {
            float period = AmbientPumpjackRules.PeriodSeconds;
            for (int i = 0; i < 40; i++)
            {
                float t = period * 0.25f + i * 0.13f;
                Assert.AreEqual(0f, AmbientPumpjackRules.AngleDegrees(t, 0, true), 0f, "reduced motion -> 0 at t=" + t);
                Assert.AreEqual(0f, AmbientPumpjackRules.AngleDegrees(t, 3, true), 0f, "reduced motion -> 0 (index 3)");
            }
            Assert.AreEqual(0f, AmbientPumpjackRules.AngleDegrees(float.NaN, 0), 0f, "NaN time");
            Assert.AreEqual(0f, AmbientPumpjackRules.AngleDegrees(float.PositiveInfinity, 0), 0f, "+inf time");
            Assert.AreEqual(0f, AmbientPumpjackRules.AngleDegrees(float.NegativeInfinity, 0), 0f, "-inf time");
        }

        [Test]
        public void Pumpjack_WrapClock_KeepsPhaseAndGuardsBadInput()
        {
            Assert.AreEqual(0f, AmbientPumpjackRules.WrapClock(float.NaN), 0f, "NaN -> 0");
            Assert.AreEqual(0f, AmbientPumpjackRules.WrapClock(-5f), 0f, "negative -> 0");
            Assert.AreEqual(0f, AmbientPumpjackRules.WrapClock(0f), 0f);
            Assert.AreEqual(12.5f, AmbientPumpjackRules.WrapClock(12.5f), 1e-4f, "inside the wrap window unchanged");
            float wrap = AmbientPumpjackRules.ClockWrapSeconds;
            float wrapped = AmbientPumpjackRules.WrapClock(wrap + 12.5f);
            Assert.AreEqual(12.5f, wrapped, 1e-2f, "wrap + x -> x");
            Assert.IsTrue(wrapped >= 0f && wrapped < wrap, "stays inside [0, wrap)");
            // the wrap is 500 whole periods: the nod angle at wrap + 5 s equals the angle at 5 s
            Assert.AreEqual(AmbientPumpjackRules.AngleDegrees(5f, 0), AmbientPumpjackRules.AngleDegrees(AmbientPumpjackRules.WrapClock(wrap + 5f), 0), 0.02f, "same phase after the clock wrap");
            Assert.AreEqual(0f, AmbientPumpjackRules.AngleDegrees(AmbientPumpjackRules.WrapClock(wrap), 0), 0.02f, "wrap lands on a zero crossing");
        }

        [Test]
        public void Pumpjack_Names_PumpjackConvention()
        {
            Assert.IsTrue(AmbientPumpjackRules.IsPumpjackName("Prop_Hero_Pumpjack"), "Prop_Hero_Pumpjack");
            Assert.IsTrue(AmbientPumpjackRules.IsPumpjackName("Prop_Hero_Pumpjack_CityB"), "Prop_Hero_Pumpjack_CityB");
            Assert.IsTrue(AmbientPumpjackRules.IsPumpjackName("prop_hero_pumpjack"), "case-insensitive");
            Assert.IsTrue(AmbientPumpjackRules.IsPumpjackName("Ashford_Pumpjack_01"), "contains the token");
            Assert.IsFalse(AmbientPumpjackRules.IsPumpjackName("Prop_Hero_WaterTower"), "water tower is not a pumpjack");
            Assert.IsFalse(AmbientPumpjackRules.IsPumpjackName("Still_Hero"), "still is not a pumpjack");
            Assert.IsFalse(AmbientPumpjackRules.IsPumpjackName(""), "empty name");
            Assert.IsFalse(AmbientPumpjackRules.IsPumpjackName(null), "null name");
        }

        [Test]
        public void Pumpjack_Names_BeamConvention()
        {
            Assert.IsTrue(AmbientPumpjackRules.IsBeamName("Beam"), "Beam");
            Assert.IsTrue(AmbientPumpjackRules.IsBeamName("Pumpjack_Beam"), "Pumpjack_Beam");
            Assert.IsTrue(AmbientPumpjackRules.IsBeamName("Horsehead"), "Horsehead");
            Assert.IsTrue(AmbientPumpjackRules.IsBeamName("HorseHead_Main"), "case-insensitive horsehead");
            Assert.IsTrue(AmbientPumpjackRules.IsBeamName("WalkingBeam"), "WalkingBeam");
            Assert.IsFalse(AmbientPumpjackRules.IsBeamName("Base"), "Base is not a beam");
            Assert.IsFalse(AmbientPumpjackRules.IsBeamName("Motor"), "Motor is not a beam");
            Assert.IsFalse(AmbientPumpjackRules.IsBeamName(""), "empty name");
            Assert.IsFalse(AmbientPumpjackRules.IsBeamName(null), "null name");
        }

        [Test]
        public void Pumpjack_PickBeamChild_FirstMatchOrMinusOne()
        {
            Assert.AreEqual(2, AmbientPumpjackRules.PickBeamChild(new[] { "Base", "Motor", "Beam" }), "Beam at index 2");
            Assert.AreEqual(1, AmbientPumpjackRules.PickBeamChild(new[] { "Base", "Horsehead" }), "Horsehead child");
            Assert.AreEqual(1, AmbientPumpjackRules.PickBeamChild(new[] { "Base", "WalkingBeam" }), "Walking beam child");
            Assert.AreEqual(0, AmbientPumpjackRules.PickBeamChild(new[] { "Beam", "Horsehead" }), "first match wins");
            Assert.AreEqual(2, AmbientPumpjackRules.PickBeamChild(new[] { "Base", "Motor", "Pumpjack_Horsehead_Head", "Beam" }), "prefers the first beam-like child");
            Assert.AreEqual(-1, AmbientPumpjackRules.PickBeamChild(new[] { "Base", "Motor" }), "no beam child -> -1 (static no-op)");
            Assert.AreEqual(-1, AmbientPumpjackRules.PickBeamChild(new string[0]), "no children -> -1");
            Assert.AreEqual(-1, AmbientPumpjackRules.PickBeamChild(null), "null -> -1");
        }

        [Test]
        public void Pumpjack_Names_HeroRootConvention()
        {
            Assert.IsTrue(AmbientPumpjackRules.IsHeroRootName("Prop_Hero_Pumpjack"), "Prop_Hero_Pumpjack");
            Assert.IsTrue(AmbientPumpjackRules.IsHeroRootName("Prop_Hero_Pumpjack_CityB"), "Prop_Hero_Pumpjack_CityB");
            Assert.IsTrue(AmbientPumpjackRules.IsHeroRootName("prop_hero_pumpjack_cityb"), "case-insensitive");
            Assert.IsTrue(AmbientPumpjackRules.IsHeroRootName("Hero_Pumpjack"), "Hero_Pumpjack");
            Assert.IsTrue(AmbientPumpjackRules.IsHeroRootName("Hero Pumpjack"), "Hero Pumpjack (spaced)");
            Assert.IsFalse(AmbientPumpjackRules.IsHeroRootName("Pumpjack_Prop"), "primitive Pumpjack_Prop is not a hero root");
            Assert.IsFalse(AmbientPumpjackRules.IsHeroRootName("Prop_Hero_WaterTower"), "hero water tower is not a pumpjack");
            Assert.IsFalse(AmbientPumpjackRules.IsHeroRootName("Pumpjack_Prop_Hero"), "primitive with a trailing hero word is not a hero root name");
            Assert.IsFalse(AmbientPumpjackRules.IsHeroRootName(""), "empty name");
            Assert.IsFalse(AmbientPumpjackRules.IsHeroRootName(null), "null name");
            // hero roots are still pumpjack roots
            Assert.IsTrue(AmbientPumpjackRules.IsPumpjackName("Prop_Hero_Pumpjack"), "hero root is a pumpjack");
        }

        [Test]
        public void Pumpjack_Names_PrimitiveRootBeamAndRealSceneChildren()
        {
            Assert.IsTrue(AmbientPumpjackRules.IsPrimitiveRootName("Pumpjack_Prop"), "Pumpjack_Prop");
            Assert.IsTrue(AmbientPumpjackRules.IsPrimitiveRootName("pumpjack_prop"), "case-insensitive");
            Assert.IsTrue(AmbientPumpjackRules.IsPrimitiveRootName("Zone_Pumpjack_Prop"), "contains pumpjack_prop");
            Assert.IsFalse(AmbientPumpjackRules.IsPrimitiveRootName("Prop_Hero_Pumpjack"), "hero root is not primitive");
            Assert.IsFalse(AmbientPumpjackRules.IsPrimitiveRootName(null) || AmbientPumpjackRules.IsPrimitiveRootName(""), "null / empty");

            Assert.IsTrue(AmbientPumpjackRules.IsPrimitiveBeamName("Pumpjack_Beam"), "Pumpjack_Beam");
            Assert.IsTrue(AmbientPumpjackRules.IsPrimitiveBeamName("pumpjack_beam"), "case-insensitive");
            Assert.IsTrue(AmbientPumpjackRules.IsPrimitiveBeamName("Pumpjack_HorseHead"), "Pumpjack_HorseHead");
            Assert.IsFalse(AmbientPumpjackRules.IsPrimitiveBeamName("WalkingBeam"), "hero WalkingBeam is not a primitive beam name");
            Assert.IsFalse(AmbientPumpjackRules.IsPrimitiveBeamName("Beam"), "plain Beam is not a primitive beam name");
            Assert.IsFalse(AmbientPumpjackRules.IsPrimitiveBeamName(null), "null");

            // the real Ashford / City_B Pumpjack_Prop child order (City_Ashford.unity): the first beam-like child is Pumpjack_Beam
            string[] sceneChildren =
            {
                "Pumpjack_Skid", "Pumpjack_Frame_L", "Pumpjack_Frame_R", "Pumpjack_Saddle",
                "Pumpjack_Beam", "Pumpjack_HorseHead", "Pumpjack_Counterweight", "Pumpjack_Wellhead", "Pumpjack_Rod"
            };
            Assert.AreEqual(4, AmbientPumpjackRules.PickBeamChild(sceneChildren), "primitive scene children: picks Pumpjack_Beam (index 4)");
            Assert.AreEqual("Pumpjack_Beam", sceneChildren[AmbientPumpjackRules.PickBeamChild(sceneChildren)], "picked child name");
        }

        [Test]
        public void Pumpjack_RockAxisFor_PrimitiveZ_HeroX_DefaultX()
        {
            // primitive scene hierarchy: lever along X pre-tilted about Z -> rock about Z (Forward)
            Assert.AreEqual(PumpjackRockAxis.Forward, AmbientPumpjackRules.RockAxisFor("Pumpjack_Prop", "Pumpjack_Beam"), "Pumpjack_Prop / Pumpjack_Beam -> Z");
            Assert.AreEqual(PumpjackRockAxis.Forward, AmbientPumpjackRules.RockAxisFor("pumpjack_prop", "Pumpjack_Beam"), "lower-case primitive root -> Z");
            Assert.AreEqual(PumpjackRockAxis.Forward, AmbientPumpjackRules.RockAxisFor("Pumpjack_Prop", "Pumpjack_HorseHead"), "primitive root + primitive horsehead -> Z");
            Assert.AreEqual(PumpjackRockAxis.Forward, AmbientPumpjackRules.RockAxisFor("Ashford_Pumpjack", "Pumpjack_Beam"), "any root with a primitive Pumpjack_* beam -> Z");
            // hero hierarchy: WalkingBeam / Horsehead are oriented for pitch about X -> rock about X (Right)
            Assert.AreEqual(PumpjackRockAxis.Right, AmbientPumpjackRules.RockAxisFor("Prop_Hero_Pumpjack", "WalkingBeam"), "Prop_Hero_Pumpjack / WalkingBeam -> X");
            Assert.AreEqual(PumpjackRockAxis.Right, AmbientPumpjackRules.RockAxisFor("Prop_Hero_Pumpjack_CityB", "Horsehead"), "hero / Horsehead -> X");
            Assert.AreEqual(PumpjackRockAxis.Right, AmbientPumpjackRules.RockAxisFor("Hero Pumpjack", "WalkingBeam"), "spaced hero root -> X");
            Assert.AreEqual(PumpjackRockAxis.Right, AmbientPumpjackRules.RockAxisFor("Prop_Hero_Pumpjack", "Pumpjack_Beam"), "hero root beats a primitive beam-name token -> X");
            // default: X
            Assert.AreEqual(PumpjackRockAxis.Right, AmbientPumpjackRules.RockAxisFor("Ashford_Pumpjack", "Beam"), "unknown root / plain Beam -> default X");
            Assert.AreEqual(PumpjackRockAxis.Right, AmbientPumpjackRules.RockAxisFor(null, null), "null -> default X");
            Assert.AreEqual(PumpjackRockAxis.Right, AmbientPumpjackRules.RockAxisFor("", ""), "empty -> default X");
            // the enum stays pinned (runner maps Forward -> Vector3.forward, Right -> Vector3.right)
            Assert.AreEqual(0, (int)PumpjackRockAxis.Right);
            Assert.AreEqual(1, (int)PumpjackRockAxis.Forward);
        }

        [Test]
        public void Pumpjack_Wave5HeroNames_MatchRules()
        {
            // Wave 5 hero pumpjack: root "Hero_Pumpjack" or "Prop_Hero_Pumpjack" with a direct child
            // "WalkingBeam" (pivot on Vector3.right), or a "...Beam"/"Beam" child.
            Assert.IsTrue(AmbientPumpjackRules.IsPumpjackName("Hero_Pumpjack"), "Hero_Pumpjack is discovered as a pumpjack root");
            Assert.IsTrue(AmbientPumpjackRules.IsPumpjackName("Prop_Hero_Pumpjack"), "Prop_Hero_Pumpjack is discovered");
            Assert.IsTrue(AmbientPumpjackRules.IsHeroRootName("Hero_Pumpjack"), "Hero_Pumpjack matches IsHeroRootName");
            Assert.IsTrue(AmbientPumpjackRules.IsHeroRootName("Prop_Hero_Pumpjack"), "Prop_Hero_Pumpjack matches IsHeroRootName");
            Assert.IsTrue(AmbientPumpjackRules.IsHeroRootName("hero_pumpjack"), "hero_pumpjack lowercase matches");
            Assert.IsFalse(AmbientPumpjackRules.IsPrimitiveRootName("Hero_Pumpjack"), "Hero_Pumpjack is not the primitive root");
            Assert.IsFalse(AmbientPumpjackRules.IsPrimitiveRootName("Prop_Hero_Pumpjack"), "Prop_Hero_Pumpjack is not the primitive root");

            // beam child names
            Assert.IsTrue(AmbientPumpjackRules.IsBeamName("WalkingBeam"), "WalkingBeam matches IsBeamName");
            Assert.IsTrue(AmbientPumpjackRules.IsBeamName("Hero_Pumpjack_Beam"), "Hero_Pumpjack_Beam matches IsBeamName");
            Assert.IsTrue(AmbientPumpjackRules.IsBeamName("Beam"), "Beam matches IsBeamName");
            Assert.IsTrue(AmbientPumpjackRules.IsBeamName("Horsehead"), "Horsehead matches IsBeamName");
            Assert.IsFalse(AmbientPumpjackRules.IsBeamName("Hero_Pumpjack"), "the hero root name itself is not a beam");

            // first beam-like direct child is picked regardless of sibling order
            Assert.AreEqual(2, AmbientPumpjackRules.PickBeamChild(new[] { "Base", "Tower", "WalkingBeam" }), "WalkingBeam picked at index 2");
            Assert.AreEqual(1, AmbientPumpjackRules.PickBeamChild(new[] { "Base", "Hero_Pumpjack_Beam" }), "Hero_Pumpjack_Beam picked at index 1");
            Assert.AreEqual(1, AmbientPumpjackRules.PickBeamChild(new[] { "Base", "Beam" }), "Beam picked at index 1");
            Assert.AreEqual(1, AmbientPumpjackRules.PickBeamChild(new[] { "Base", "WalkingBeam", "Beam" }), "first match (WalkingBeam at index 1) wins");

            // axis: every hero root + beam combination rocks about local X (Right = pitch)
            Assert.AreEqual(PumpjackRockAxis.Right, AmbientPumpjackRules.RockAxisFor("Hero_Pumpjack", "WalkingBeam"), "Hero_Pumpjack / WalkingBeam -> Right (X)");
            Assert.AreEqual(PumpjackRockAxis.Right, AmbientPumpjackRules.RockAxisFor("Prop_Hero_Pumpjack", "WalkingBeam"), "Prop_Hero_Pumpjack / WalkingBeam -> Right (X)");
            Assert.AreEqual(PumpjackRockAxis.Right, AmbientPumpjackRules.RockAxisFor("Hero_Pumpjack", "Hero_Pumpjack_Beam"), "Hero_Pumpjack / Hero_Pumpjack_Beam -> Right (X)");
            Assert.AreEqual(PumpjackRockAxis.Right, AmbientPumpjackRules.RockAxisFor("Hero_Pumpjack", "Beam"), "Hero_Pumpjack / Beam -> Right (X)");
            Assert.AreEqual(PumpjackRockAxis.Right, AmbientPumpjackRules.RockAxisFor("Hero_Pumpjack", "Pumpjack_Beam"), "hero root beats a primitive beam token -> Right (X)");
            // primitive stays Forward (Z) on the same rules
            Assert.AreEqual(PumpjackRockAxis.Forward, AmbientPumpjackRules.RockAxisFor("Pumpjack_Prop", "Pumpjack_Beam"), "primitive unchanged -> Forward (Z)");
        }
    }
}
#endif
