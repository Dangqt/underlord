#if UNITY_EDITOR
// UNITY_EDITOR guard (same as SettingsFormatTests): CameraFeel + SkyboxBlend are pure BCL files in
// Scripts/Gameplay/Player/CameraFeel.cs and Scripts/Gameplay/Presentation/SkyboxBlend.cs (namespace
// Underlord.Gameplay, assembly UL.Gameplay). Tools/CoreVerifier compiles Tests/EditMode/** engine-free
// WITHOUT the gameplay assembly, so this file is compiled out there; Tools/WarRoomVerifier + Unity's
// EditMode Test Runner compile it in.
using System;
using NUnit.Framework;
using Underlord.Gameplay;

namespace Underlord.Core.Tests
{
    /// <summary>Pure tests for CameraFeel (sprint FOV factor, decaying-sine camera impulses, interact pulse) and SkyboxBlend (day/dusk/night weights).</summary>
    [TestFixture]
    public class CameraFeelTests
    {
        // ------------------------------------------------------------------ CameraFeel constants

        [Test]
        public void Constants_AreStable()
        {
            Assert.AreEqual(0.25f, CameraFeel.MaxImpulseOffsetMeters, 0f);
            Assert.AreEqual(4, CameraFeel.MaxImpulses);
            Assert.AreEqual(0.12f, CameraFeel.BustedImpulseAmplitude, 0f);
            Assert.AreEqual(18f, CameraFeel.BustedImpulseFrequencyHz, 0f);
            Assert.AreEqual(0.35f, CameraFeel.BustedImpulseDuration, 0f);
            Assert.AreEqual(0.025f, CameraFeel.InteractPulseAmplitude, 0f);
            Assert.AreEqual(0.12f, CameraFeel.InteractPulseDuration, 0f);
            Assert.IsTrue(CameraFeel.InteractPulseAmplitude >= 0.02f && CameraFeel.InteractPulseAmplitude <= 0.03f, "interact dip 0.02-0.03 m");
            Assert.IsTrue(CameraFeel.BustedImpulseAmplitude >= 0.10f && CameraFeel.BustedImpulseAmplitude <= 0.14f, "busted knock 0.10-0.14 m");
            Assert.IsTrue(CameraFeel.BustedImpulseFrequencyHz >= 16f && CameraFeel.BustedImpulseFrequencyHz <= 20f, "busted knock 16-20 Hz");
        }

        // ------------------------------------------------------------------ decaying sine

        [Test]
        public void DecaySine_NullEnds()
        {
            Assert.AreEqual(0f, CameraFeel.DecaySine(0f, 0.1f, 10f, 0.5f), "age 0 -> 0");
            Assert.AreEqual(0f, CameraFeel.DecaySine(0.5f, 0.1f, 10f, 0.5f), "age == duration -> 0");
            Assert.AreEqual(0f, CameraFeel.DecaySine(0.8f, 0.1f, 10f, 0.5f), "age > duration -> 0");
            Assert.AreEqual(0f, CameraFeel.DecaySine(-0.01f, 0.1f, 10f, 0.5f), "negative age -> 0");
            Assert.AreEqual(0f, CameraFeel.DecaySine(0.1f, 0f, 10f, 0.5f), "zero amplitude -> 0");
            Assert.AreEqual(0f, CameraFeel.DecaySine(0.1f, 0.1f, 10f, 0f), "zero duration -> 0");
            Assert.AreEqual(0f, CameraFeel.DecaySine(0.1f, 0.1f, 10f, -1f), "negative duration -> 0");
            Assert.AreEqual(0f, CameraFeel.DecaySine(float.NaN, 0.1f, 10f, 0.5f), "NaN age -> 0");
            Assert.AreEqual(0f, CameraFeel.DecaySine(0.1f, float.NaN, 10f, 0.5f), "NaN amplitude -> 0");
            Assert.AreEqual(0f, CameraFeel.DecaySine(0.1f, 0.1f, float.NaN, 0.5f), "NaN frequency -> 0");
            Assert.AreEqual(0f, CameraFeel.DecaySine(0.1f, 0.1f, 10f, float.NaN), "NaN duration -> 0");
        }

        [Test]
        public void DecaySine_ClosedForm()
        {
            // 10 Hz, 0.5 s, 0.1 m: age 0.025 = quarter cycle -> sin(pi/2) = 1, envelope (1 - 0.05)^2 = 0.9025
            Assert.AreEqual(0.1f * 0.9025f, CameraFeel.DecaySine(0.025f, 0.1f, 10f, 0.5f), 1e-5f);
            // 0.075 = 3/4 cycle -> sin = -1, envelope (1 - 0.15)^2 = 0.7225
            Assert.AreEqual(-0.1f * 0.7225f, CameraFeel.DecaySine(0.075f, 0.1f, 10f, 0.5f), 1e-5f);
            // half a cycle (0.05 s) -> sin(pi) = 0
            Assert.AreEqual(0f, CameraFeel.DecaySine(0.05f, 0.1f, 10f, 0.5f), 1e-5f);
            // half the duration is also the end of the 5th cycle -> 0
            Assert.AreEqual(0f, CameraFeel.DecaySine(0.25f, 0.1f, 10f, 0.5f), 1e-5f);
            // zero frequency: sin(0) = 0 everywhere
            Assert.AreEqual(0f, CameraFeel.DecaySine(0.1f, 0.1f, 0f, 0.5f), 1e-6f);
        }

        [Test]
        public void DecaySine_EnvelopeDecays()
        {
            float firstPeak = 0f, latePeak = 0f;
            // peaks of a 10 Hz / 0.5 s wave: 0.025 (1st), 0.425 (14th, age 0.425 < 0.5)
            firstPeak = Math.Abs(CameraFeel.DecaySine(0.025f, 0.12f, 10f, 0.5f));
            latePeak = Math.Abs(CameraFeel.DecaySine(0.425f, 0.12f, 10f, 0.5f));
            Assert.IsTrue(firstPeak > 0.1f, "first peak keeps most of the amplitude: " + firstPeak);
            Assert.IsTrue(latePeak < firstPeak * 0.05f, "late peak is nearly gone: " + latePeak);
            Assert.IsTrue(Math.Abs(CameraFeel.DecaySine(0.025f, 0.12f, 10f, 0.5f)) <= 0.12f + 1e-6f, "never exceeds the amplitude");
            // signs alternate half a cycle apart
            Assert.IsTrue(CameraFeel.DecaySine(0.025f, 0.12f, 10f, 0.5f) > 0f);
            Assert.IsTrue(CameraFeel.DecaySine(0.075f, 0.12f, 10f, 0.5f) < 0f);
        }

        [Test]
        public void BustedKnock_PeaksThenSettles()
        {
            // Busted impulse: 0.12 m, 18 Hz, 0.35 s
            float peak = 0f;
            for (int i = 1; i < 350; i++)
            {
                float age = i * 0.001f;
                float v = Math.Abs(CameraFeel.DecaySine(age, CameraFeel.BustedImpulseAmplitude, CameraFeel.BustedImpulseFrequencyHz, CameraFeel.BustedImpulseDuration));
                if (v > peak) peak = v;
            }
            Assert.IsTrue(peak > 0.08f && peak <= CameraFeel.BustedImpulseAmplitude + 1e-4f, "knock peak inside 0.08..0.12 m: " + peak);
            Assert.AreEqual(0f, CameraFeel.DecaySine(CameraFeel.BustedImpulseDuration, CameraFeel.BustedImpulseAmplitude, CameraFeel.BustedImpulseFrequencyHz, CameraFeel.BustedImpulseDuration), "ends at 0");
            Assert.IsTrue(Math.Abs(CameraFeel.DecaySine(0.349f, CameraFeel.BustedImpulseAmplitude, CameraFeel.BustedImpulseFrequencyHz, CameraFeel.BustedImpulseDuration)) < 0.002f, "settled by the end");
        }

        // ------------------------------------------------------------------ pulse

        [Test]
        public void Pulse_OneWayDipAndReturn()
        {
            Assert.AreEqual(0f, CameraFeel.Pulse(0f, 0.025f, 0.12f), "starts at 0");
            Assert.AreEqual(0.025f, CameraFeel.Pulse(0.06f, 0.025f, 0.12f), 1e-6f, "peak at the midpoint");
            Assert.AreEqual(0f, CameraFeel.Pulse(0.12f, 0.025f, 0.12f), "returns to 0 at the end");
            Assert.AreEqual(0f, CameraFeel.Pulse(0.2f, 0.025f, 0.12f), "0 after the end");
            Assert.AreEqual(0.025f * (float)Math.Sin(Math.PI * 0.25), CameraFeel.Pulse(0.03f, 0.025f, 0.12f), 1e-6f, "quarter point sin(pi/4)");
            // stays non-negative over the whole pulse (a dip, not an oscillation)
            for (int i = 0; i <= 120; i++) Assert.IsTrue(CameraFeel.Pulse(i * 0.001f, 0.025f, 0.12f) >= 0f, "non-negative at " + i + " ms");
        }

        [Test]
        public void Pulse_InvalidInputs()
        {
            Assert.AreEqual(0f, CameraFeel.Pulse(-0.01f, 0.025f, 0.12f));
            Assert.AreEqual(0f, CameraFeel.Pulse(0.06f, 0f, 0.12f));
            Assert.AreEqual(0f, CameraFeel.Pulse(0.06f, 0.025f, 0f));
            Assert.AreEqual(0f, CameraFeel.Pulse(0.06f, 0.025f, -0.12f));
            Assert.AreEqual(0f, CameraFeel.Pulse(float.NaN, 0.025f, 0.12f));
            Assert.AreEqual(0f, CameraFeel.Pulse(0.06f, float.NaN, 0.12f));
            Assert.AreEqual(0f, CameraFeel.Pulse(0.06f, 0.025f, float.NaN));
        }

        [Test]
        public void Shape_Dispatches()
        {
            Assert.AreEqual(CameraFeel.DecaySine(0.03f, 0.1f, 12f, 0.4f), CameraFeel.Shape(CameraImpulseShape.DecaySine, 0.03f, 0.1f, 12f, 0.4f), 1e-6f);
            Assert.AreEqual(CameraFeel.Pulse(0.03f, 0.1f, 0.4f), CameraFeel.Shape(CameraImpulseShape.Pulse, 0.03f, 0.1f, 12f, 0.4f), 1e-6f);
            // Pulse ignores the frequency
            Assert.AreEqual(CameraFeel.Shape(CameraImpulseShape.Pulse, 0.05f, 0.05f, 1f, 0.2f), CameraFeel.Shape(CameraImpulseShape.Pulse, 0.05f, 0.05f, 99f, 0.2f), 0f);
        }

        [Test]
        public void ClampImpulse_And_IsValid()
        {
            Assert.AreEqual(0.1f, CameraFeel.ClampImpulse(0.1f), 0f);
            Assert.AreEqual(0.25f, CameraFeel.ClampImpulse(0.6f), 0f, "clamped to +Max");
            Assert.AreEqual(-0.25f, CameraFeel.ClampImpulse(-9f), 0f, "clamped to -Max");
            Assert.AreEqual(0f, CameraFeel.ClampImpulse(float.NaN), 0f);

            Assert.IsTrue(CameraFeel.IsValidImpulse(0.12f, 18f, 0.35f));
            Assert.IsTrue(CameraFeel.IsValidImpulse(0.025f, 0f, 0.12f), "pulse (frequency 0) is valid");
            Assert.IsFalse(CameraFeel.IsValidImpulse(0f, 18f, 0.35f), "zero amplitude");
            Assert.IsFalse(CameraFeel.IsValidImpulse(float.NaN, 18f, 0.35f), "NaN amplitude");
            Assert.IsFalse(CameraFeel.IsValidImpulse(float.PositiveInfinity, 18f, 0.35f), "infinite amplitude");
            Assert.IsFalse(CameraFeel.IsValidImpulse(0.1f, -1f, 0.35f), "negative frequency");
            Assert.IsFalse(CameraFeel.IsValidImpulse(0.1f, float.NaN, 0.35f), "NaN frequency");
            Assert.IsFalse(CameraFeel.IsValidImpulse(0.1f, 18f, 0f), "zero duration");
            Assert.IsFalse(CameraFeel.IsValidImpulse(0.1f, 18f, -0.2f), "negative duration");
            Assert.IsFalse(CameraFeel.IsValidImpulse(0.1f, 18f, float.NaN), "NaN duration");
        }

        [Test]
        public void ImpulseStruct_AdvanceAndSample()
        {
            CameraImpulse imp = new CameraImpulse();
            imp.amplitude = 0.1f; imp.frequencyHz = 10f; imp.durationSec = 0.5f; imp.age = 0f;
            imp.axis = CameraImpulseAxis.Vertical; imp.shape = CameraImpulseShape.DecaySine;
            Assert.IsTrue(imp.Active, "active at age 0");
            Assert.AreEqual(0f, imp.Sample(), 0f, "sample at age 0 is 0");
            imp.Advance(0.025f);
            Assert.AreEqual(CameraFeel.DecaySine(0.025f, 0.1f, 10f, 0.5f), imp.Sample(), 1e-6f);
            imp.Advance(-1f);
            Assert.AreEqual(0.025f, imp.age, 1e-6f, "negative dt ignored");
            imp.Advance(10f);
            Assert.IsFalse(imp.Active, "inactive after the duration");
            Assert.AreEqual(0f, imp.Sample(), 0f, "sample after the end is 0");
            CameraImpulse none = default(CameraImpulse);
            Assert.IsFalse(none.Active, "default impulse is inactive");
        }

        // ------------------------------------------------------------------ sprint FOV curve

        [Test]
        public void SprintFovFactor_StateGate()
        {
            Assert.AreEqual(0f, CameraFeel.SprintFovFactor(6.24f, 3.9f, 1.6f, false), "not sprinting -> 0 even at sprint speed");
            Assert.AreEqual(0f, CameraFeel.SprintFovFactor(0f, 3.9f, 1.6f, true), "sprinting from standstill -> 0 (speed-scaled)");
            Assert.AreEqual(0f, CameraFeel.SprintFovFactor(float.NaN, 3.9f, 1.6f, true), "NaN speed -> 0");
            Assert.AreEqual(0f, CameraFeel.SprintFovFactor(-5f, 3.9f, 1.6f, true), "negative speed -> 0");
        }

        [Test]
        public void SprintFovFactor_RampsBetweenWalkAndSprint()
        {
            const float walk = 3.9f, mult = 1.6f;   // top = 6.24 m/s
            Assert.AreEqual(0f, CameraFeel.SprintFovFactor(3.9f, walk, mult, true), 1e-6f, "at walk speed -> 0");
            Assert.AreEqual(0f, CameraFeel.SprintFovFactor(2.0f, walk, mult, true), 1e-6f, "below walk speed -> 0");
            Assert.AreEqual(0.5f, CameraFeel.SprintFovFactor(5.07f, walk, mult, true), 1e-5f, "midpoint (walk + top)/2 -> smoothstep 0.5");
            Assert.AreEqual(1f, CameraFeel.SprintFovFactor(6.24f, walk, mult, true), 1e-6f, "full sprint speed -> 1");
            Assert.AreEqual(1f, CameraFeel.SprintFovFactor(9f, walk, mult, true), 1e-6f, "above top clamps to 1");
            float prev = 0f;
            for (int i = 0; i <= 30; i++)
            {
                float speed = 3.9f + (6.24f - 3.9f) * i / 30f;
                float f = CameraFeel.SprintFovFactor(speed, walk, mult, true);
                Assert.IsTrue(f >= prev - 1e-6f, "monotonic at step " + i);
                Assert.IsTrue(f >= 0f && f <= 1f, "in 0..1 at step " + i);
                prev = f;
            }
            // smoothstep values: x = 0.25 -> 0.15625, x = 0.75 -> 0.84375
            Assert.AreEqual(0.15625f, CameraFeel.SprintFovFactor(3.9f + 0.25f * 2.34f, walk, mult, true), 1e-4f);
            Assert.AreEqual(0.84375f, CameraFeel.SprintFovFactor(3.9f + 0.75f * 2.34f, walk, mult, true), 1e-4f);
            // kick degrees: 5 deg * factor
            Assert.AreEqual(2.5f, 5f * CameraFeel.SprintFovFactor(5.07f, walk, mult, true), 1e-4f);
        }

        [Test]
        public void SprintFovFactor_NoSpeedChangeAndBadTunables()
        {
            Assert.AreEqual(1f, CameraFeel.SprintFovFactor(3.9f, 3.9f, 1f, true), "sprint multiplier 1 -> state alone");
            Assert.AreEqual(1f, CameraFeel.SprintFovFactor(3.9f, 3.9f, 0.5f, true), "sprint multiplier < 1 -> state alone");
            Assert.AreEqual(0f, CameraFeel.SprintFovFactor(3.9f, 3.9f, 1f, false), "not sprinting still 0");
            Assert.AreEqual(1f, CameraFeel.SprintFovFactor(1f, 0f, 1f, true), "zero walk speed falls back to 0.0001");
            Assert.AreEqual(0f, CameraFeel.SprintFovFactor(0f, 0f, 1.6f, true), "zero speed -> 0");
            // the full sprint FOV (base 80 + 5 deg kick) is only reached at full sprint speed
            float fovMid = 80f + 5f * CameraFeel.SprintFovFactor(5.07f, 3.9f, 1.6f, true);
            Assert.IsTrue(fovMid > 80f && fovMid < 85f, "gentle push: FOV at sprint midpoint is between base and full kick");
        }

        // ------------------------------------------------------------------ SkyboxBlend weights

        [Test]
        public void SkyboxBlend_KeyPhases()
        {
            float d, k, n;
            SkyboxBlend.Weights(0f, out d, out k, out n);
            Assert.AreEqual(0f, d, 1e-6f); Assert.AreEqual(0f, k, 1e-6f); Assert.AreEqual(1f, n, 1e-6f, "0.00 midnight = night");
            SkyboxBlend.Weights(SkyboxBlend.NightHoldEndPhase, out d, out k, out n);
            Assert.AreEqual(1f, n, 1e-6f, "0.18 still night");
            SkyboxBlend.Weights(SkyboxBlend.DuskReferencePhase, out d, out k, out n);
            Assert.AreEqual(1f, k, 1e-6f, "0.30 = dusk reference");
            Assert.AreEqual(0f, d, 1e-6f); Assert.AreEqual(0f, n, 1e-6f);
            SkyboxBlend.Weights(SkyboxBlend.NoonPhase, out d, out k, out n);
            Assert.AreEqual(1f, d, 1e-6f, "0.55 = noon / day");
            Assert.AreEqual(0f, k, 1e-6f); Assert.AreEqual(0f, n, 1e-6f);
            SkyboxBlend.Weights(SkyboxBlend.EveningDuskPhase, out d, out k, out n);
            Assert.AreEqual(1f, k, 1e-6f, "0.75 = evening dusk");
            SkyboxBlend.Weights(SkyboxBlend.NightStartPhase, out d, out k, out n);
            Assert.AreEqual(1f, n, 1e-6f, "0.88 = night");
            SkyboxBlend.Weights(1f, out d, out k, out n);
            Assert.AreEqual(1f, n, 1e-6f, "1.00 wraps to 0 = night");
            Assert.AreEqual(0.30f, SkyboxBlend.DuskReferencePhase, 0f);
            Assert.AreEqual(0.55f, SkyboxBlend.NoonPhase, 0f);
        }

        [Test]
        public void SkyboxBlend_CrossfadeMidpoints()
        {
            float d, k, n;
            // dawn: night 0.18 -> dusk 0.30, midpoint 0.24
            SkyboxBlend.Weights(0.24f, out d, out k, out n);
            Assert.AreEqual(0f, d, 1e-6f); Assert.AreEqual(0.5f, k, 1e-6f); Assert.AreEqual(0.5f, n, 1e-6f);
            // morning: dusk 0.30 -> day 0.55, midpoint 0.425
            SkyboxBlend.Weights(0.425f, out d, out k, out n);
            Assert.AreEqual(0.5f, d, 1e-6f); Assert.AreEqual(0.5f, k, 1e-6f); Assert.AreEqual(0f, n, 1e-6f);
            // afternoon: day 0.55 -> dusk 0.75, midpoint 0.65
            SkyboxBlend.Weights(0.65f, out d, out k, out n);
            Assert.AreEqual(0.5f, d, 1e-6f); Assert.AreEqual(0.5f, k, 1e-6f); Assert.AreEqual(0f, n, 1e-6f);
            // evening: dusk 0.75 -> night 0.88, midpoint 0.815
            SkyboxBlend.Weights(0.815f, out d, out k, out n);
            Assert.AreEqual(0f, d, 1e-6f); Assert.AreEqual(0.5f, k, 1e-6f); Assert.AreEqual(0.5f, n, 1e-6f);
        }

        [Test]
        public void SkyboxBlend_WeightsAlwaysSumToOne()
        {
            for (int i = 0; i < 1000; i++)
            {
                float t = i / 1000f;
                float d, k, n;
                SkyboxBlend.Weights(t, out d, out k, out n);
                Assert.AreEqual(1f, d + k + n, 1e-5f, "sum at t=" + t);
                Assert.IsTrue(d >= 0f && d <= 1f && k >= 0f && k <= 1f && n >= 0f && n <= 1f, "range at t=" + t);
            }
            // smoothstep on the narrowest segment (0.18..0.30 = 0.12 wide, max slope 1.5) moves at most
            // 1.5 * 0.001 / 0.12 = 0.0125 per 0.001 step: no jump over 0.02 per step.
            float pd, pk, pn;
            SkyboxBlend.Weights(0f, out pd, out pk, out pn);
            for (int i = 1; i <= 1000; i++)
            {
                float d, k, n;
                SkyboxBlend.Weights(i / 1000f, out d, out k, out n);
                Assert.IsTrue(Math.Abs(d - pd) < 0.02f && Math.Abs(k - pk) < 0.02f && Math.Abs(n - pn) < 0.02f, "continuity at " + i);
                pd = d; pk = k; pn = n;
            }
        }

        [Test]
        public void SkyboxBlend_WrapAndDominantPhase()
        {
            Assert.AreEqual(0.3f, SkyboxBlend.Wrap01(1.3f), 1e-6f, "wraps > 1");
            Assert.AreEqual(0.3f, SkyboxBlend.Wrap01(-0.7f), 1e-6f, "wraps < 0");
            Assert.AreEqual(0f, SkyboxBlend.Wrap01(0f), 0f);
            Assert.AreEqual(0f, SkyboxBlend.Wrap01(float.NaN), 0f, "NaN -> 0");
            Assert.AreEqual(0f, SkyboxBlend.Wrap01(float.PositiveInfinity), 0f, "infinity -> 0");
            Assert.AreEqual(0.5f, SkyboxBlend.Wrap01(2.5f), 1e-6f);

            float d, k, n;
            SkyboxBlend.Weights(1.3f, out d, out k, out n);
            Assert.AreEqual(1f, k, 1e-6f, "1.3 wraps to 0.30 -> dusk");
            SkyboxBlend.Weights(-0.7f, out d, out k, out n);
            Assert.AreEqual(1f, k, 1e-6f, "-0.7 wraps to 0.30 -> dusk");
            SkyboxBlend.Weights(float.NaN, out d, out k, out n);
            Assert.AreEqual(1f, n, 1e-6f, "NaN -> midnight night");

            Assert.AreEqual("Night", SkyboxBlend.DominantPhase(0f));
            Assert.AreEqual("Night", SkyboxBlend.DominantPhase(0.1f));
            Assert.AreEqual("Dusk", SkyboxBlend.DominantPhase(0.30f));
            Assert.AreEqual("Dusk", SkyboxBlend.DominantPhase(0.25f));
            Assert.AreEqual("Day", SkyboxBlend.DominantPhase(0.50f));
            Assert.AreEqual("Day", SkyboxBlend.DominantPhase(0.55f));
            Assert.AreEqual("Dusk", SkyboxBlend.DominantPhase(0.75f));
            Assert.AreEqual("Night", SkyboxBlend.DominantPhase(0.82f));
            Assert.AreEqual("Night", SkyboxBlend.DominantPhase(0.95f));
        }

        // ------------------------------------------------------------------ landing dip (Wave 4)

        [Test]
        public void LandingDip_Constants_AreInSpecRange()
        {
            Assert.AreEqual(2.5f, CameraFeel.LandingMinSpeed, 0f);
            Assert.AreEqual(9f, CameraFeel.LandingFullSpeed, 0f);
            Assert.AreEqual(0.02f, CameraFeel.LandingDipMinAmplitude, 0f);
            Assert.AreEqual(0.065f, CameraFeel.LandingDipMaxAmplitude, 0f);
            Assert.AreEqual(0.22f, CameraFeel.LandingDipDuration, 0f);
            Assert.AreEqual(0.12f, CameraFeel.LandingMinAirborneSeconds, 0f);
            Assert.IsTrue(CameraFeel.LandingDipMinAmplitude >= 0.02f && CameraFeel.LandingDipMaxAmplitude <= 0.065f, "dip clamp 0.02..0.065 m");
            Assert.IsTrue(CameraFeel.LandingDipDuration >= 0.18f && CameraFeel.LandingDipDuration <= 0.26f, "duration ~0.22 s");
            Assert.IsTrue(CameraFeel.LandingDipMaxAmplitude < CameraFeel.MaxImpulseOffsetMeters, "single dip well inside the impulse clamp");
        }

        [Test]
        public void LandingDip_AmplitudeScalesWithImpactSpeed()
        {
            Assert.AreEqual(0f, CameraFeel.LandingDip(0f), 0f, "no speed -> 0");
            Assert.AreEqual(0f, CameraFeel.LandingDip(-1f), 0f, "below threshold -> 0");
            Assert.AreEqual(0f, CameraFeel.LandingDip(-2.49f), 0f, "just below 2.5 m/s -> 0");
            Assert.AreEqual(0f, CameraFeel.LandingDip(5f), 0f, "upward velocity -> 0");
            Assert.AreEqual(0.02f, CameraFeel.LandingDip(-CameraFeel.LandingMinSpeed), 1e-6f, "2.5 m/s -> 0.02 m floor");
            Assert.AreEqual(0.0425f, CameraFeel.LandingDip(-5.75f), 1e-5f, "midpoint 5.75 m/s -> 0.0425 m");
            Assert.AreEqual(0.065f, CameraFeel.LandingDip(-CameraFeel.LandingFullSpeed), 1e-6f, "9 m/s -> 0.065 m ceiling");
            Assert.AreEqual(0.065f, CameraFeel.LandingDip(-25f), 1e-6f, "hard fall clamps at 0.065 m");
            float prev = 0f;
            for (int i = 0; i <= 40; i++)
            {
                float speed = 2.5f + i * 0.25f;
                float amp = CameraFeel.LandingDip(-speed);
                Assert.IsTrue(amp >= prev - 1e-6f, "monotonic at " + speed);
                Assert.IsTrue(amp >= CameraFeel.LandingDipMinAmplitude - 1e-6f && amp <= CameraFeel.LandingDipMaxAmplitude + 1e-6f, "clamped at " + speed);
                prev = amp;
            }
            Assert.AreEqual(0f, CameraFeel.LandingDip(float.NaN), 0f, "NaN speed -> 0");
            Assert.AreEqual(CameraFeel.LandingDipMaxAmplitude, CameraFeel.LandingDip(float.NegativeInfinity), 0f, "-inf clamps to max");
        }

        [Test]
        public void ShouldLandDip_ThresholdAndHysteresis()
        {
            Assert.IsFalse(CameraFeel.ShouldLandDip(0f, -8f), "0 s airborne -> no dip");
            Assert.IsFalse(CameraFeel.ShouldLandDip(0.05f, -8f), "one frame airborne -> no dip");
            Assert.IsFalse(CameraFeel.ShouldLandDip(0.119f, -8f), "just under 0.12 s -> no dip (slope flicker)");
            Assert.IsTrue(CameraFeel.ShouldLandDip(0.12f, -8f), "0.12 s airborne at 8 m/s -> dip");
            Assert.IsTrue(CameraFeel.ShouldLandDip(0.5f, -2.5f), "threshold speed counts");
            Assert.IsFalse(CameraFeel.ShouldLandDip(0.5f, -2.49f), "below threshold speed -> no dip");
            Assert.IsFalse(CameraFeel.ShouldLandDip(0.5f, -2f), "grounded stick velocity (-2) is below the threshold");
            Assert.IsFalse(CameraFeel.ShouldLandDip(1f, 3f), "moving up -> no dip");
            Assert.IsFalse(CameraFeel.ShouldLandDip(float.NaN, -8f), "NaN time -> false");
            Assert.IsFalse(CameraFeel.ShouldLandDip(0.3f, float.NaN), "NaN speed -> false");
            Assert.IsFalse(CameraFeel.ShouldLandDip(float.PositiveInfinity, -8f), "infinite airborne time -> false");
            Assert.IsFalse(CameraFeel.ShouldLandDip(0.3f, float.NegativeInfinity), "infinite speed -> false");
        }
    }
}
#endif
