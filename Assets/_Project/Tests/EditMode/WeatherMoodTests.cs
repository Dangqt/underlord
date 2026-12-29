#if UNITY_EDITOR
// UNITY_EDITOR guard (same as CameraFeelTests): WeatherMood + MixHandheldSway are pure BCL files in
// Scripts/Gameplay/Presentation/WeatherMood.cs and Scripts/Gameplay/Mixing/MixHandheldSway.cs
// (namespace Underlord.Gameplay, assembly UL.Gameplay). Tools/CoreVerifier compiles Tests/EditMode/**
// engine-free WITHOUT the gameplay assembly, so this file is compiled out there; Tools/WarRoomVerifier
// (+ Unity's EditMode Test Runner) compile it in.
using System;
using NUnit.Framework;
using Underlord.Gameplay;

namespace Underlord.Core.Tests
{
    /// <summary>Pure tests for WeatherMood: puddle wetness curve / wrap / heat drying, drizzle showers, flicker depth bounds + determinism, neon pulse.</summary>
    [TestFixture]
    public class WeatherMoodTests
    {
        private static readonly float[] KeyPhases = { 0f, 0.10f, 0.30f, 0.45f, 0.55f, 0.65f, 0.80f, 0.90f, 1f };

        // ------------------------------------------------------------------ constants

        [Test]
        public void Constants_AreStable()
        {
            Assert.AreEqual(0.15f, WeatherMood.MinWetness, 0f, "MinWetness 0.15");
            Assert.AreEqual(1.0f, WeatherMood.MaxWetness, 0f, "MaxWetness 1");
            Assert.AreEqual(0.35f, WeatherMood.DayWetness, 0f, "day 0.35");
            Assert.AreEqual(0.85f, WeatherMood.DuskWetness, 0f, "dusk 0.85");
            Assert.AreEqual(0.60f, WeatherMood.NightWetness, 0f, "night 0.60");
            Assert.AreEqual(0.30f, WeatherMood.DuskPhase, 0f, "dusk phase 0.30");
            Assert.AreEqual(0.55f, WeatherMood.NoonPhase, 0f, "noon phase 0.55");
            Assert.AreEqual(0.18f, WeatherMood.HeatDryFactor, 0f, "heat dry factor");
            Assert.AreEqual(0.25f, WeatherMood.ShowerBoost, 0f, "shower boost");
            Assert.AreEqual(1337, WeatherMood.DefaultDrizzleSeed, "default drizzle seed");
            Assert.AreEqual(0.55f, WeatherMood.MinFlickerMultiplier, 0f, "flicker floor 0.55");
            Assert.AreEqual(0.45f, WeatherMood.MaxFlickerDepth, 1e-6f, "max depth 1 - 0.55");
            Assert.IsTrue(WeatherMood.LampFlickerChance < WeatherMood.NeonFlickerChance, "neon livelier than lamps (chance)");
            Assert.IsTrue(WeatherMood.LampFlickerSlotSeconds > WeatherMood.NeonFlickerSlotSeconds, "lamps rarer than neon (slot)");
            Assert.AreEqual(0.03f, WeatherMood.NeonPulseAmplitude, 0f, "neon pulse +/-3 %");
            Assert.AreEqual(0.97f, WeatherMood.NeonPulseMin, 0f, "pulse min 0.97");
            Assert.AreEqual(1.03f, WeatherMood.NeonPulseMax, 0f, "pulse max 1.03");
        }

        // ------------------------------------------------------------------ wetness

        [Test]
        public void Wetness_KeyPhases()
        {
            Assert.AreEqual(WeatherMood.NightWetness, WeatherMood.Wetness(0.00f, 0f), 1e-5f, "midnight = night 0.60");
            Assert.AreEqual(WeatherMood.NightWetness, WeatherMood.Wetness(0.10f, 0f), 1e-5f, "0.10 night held");
            Assert.AreEqual(WeatherMood.DuskWetness, WeatherMood.Wetness(0.30f, 0f), 1e-5f, "dusk 0.30 = 0.85 peak");
            Assert.AreEqual(0.55f, WeatherMood.Wetness(0.45f, 0f), 1e-5f, "0.45 = 0.55");
            Assert.AreEqual(WeatherMood.DayWetness, WeatherMood.Wetness(0.55f, 0f), 1e-5f, "noon 0.55 = 0.35 low");
            Assert.AreEqual(WeatherMood.DayWetness, WeatherMood.Wetness(0.65f, 0f), 1e-5f, "0.65 day held");
            Assert.AreEqual(0.50f, WeatherMood.Wetness(0.80f, 0f), 1e-5f, "0.80 = 0.50");
            Assert.AreEqual(WeatherMood.NightWetness, WeatherMood.Wetness(0.90f, 0f), 1e-5f, "0.90 night 0.60");
            Assert.AreEqual(WeatherMood.NightWetness, WeatherMood.Wetness(1.00f, 0f), 1e-5f, "1.00 wraps to night 0.60");
            // between keys: smoothstep midpoint 0.10 -> 0.30 at 0.20 = (0.60 + 0.85) / 2
            Assert.AreEqual(0.725f, WeatherMood.Wetness(0.20f, 0f), 1e-4f, "0.20 midpoint 0.725");
        }

        [Test]
        public void Wetness_WrapsAndIsSmooth()
        {
            Assert.AreEqual(WeatherMood.Wetness(0f, 0.2f), WeatherMood.Wetness(1f, 0.2f), 1e-6f, "0 == 1");
            Assert.AreEqual(WeatherMood.Wetness(0.30f, 0.1f), WeatherMood.Wetness(1.30f, 0.1f), 1e-6f, "1.30 wraps to 0.30");
            Assert.AreEqual(WeatherMood.Wetness(0.30f, 0.1f), WeatherMood.Wetness(-0.70f, 0.1f), 1e-6f, "-0.70 wraps to 0.30");
            Assert.AreEqual(WeatherMood.Wetness(0.55f, 0f), WeatherMood.Wetness(2.55f, 0f), 1e-6f, "2.55 wraps to 0.55");
            // continuity across the wrap seam
            Assert.IsTrue(Math.Abs(WeatherMood.Wetness(0.9999f, 0f) - WeatherMood.Wetness(0.0001f, 0f)) < 0.001f, "continuous at 0/1");
            // no steps anywhere in the day
            float prev = WeatherMood.Wetness(0f, 0.3f);
            float maxStep = 0f;
            for (int i = 1; i <= 2000; i++)
            {
                float w = WeatherMood.Wetness(i / 2000f, 0.3f);
                float step = Math.Abs(w - prev);
                if (step > maxStep) maxStep = step;
                prev = w;
            }
            Assert.IsTrue(maxStep < 0.003f, "smooth curve (max step " + maxStep + ")");
        }

        [Test]
        public void Wetness_RangeAndProfile()
        {
            float min = float.MaxValue, max = float.MinValue;
            float duskPeak = WeatherMood.Wetness(0.30f, 0f);
            float noonLow = WeatherMood.Wetness(0.55f, 0f);
            for (int p = 0; p <= 360; p++)
            {
                float phase = p / 360f;
                for (int h = 0; h <= 10; h++)
                {
                    float w = WeatherMood.Wetness(phase, h / 10f);
                    Assert.IsTrue(!float.IsNaN(w), "not NaN");
                    Assert.IsTrue(w >= WeatherMood.MinWetness - 1e-6f && w <= WeatherMood.MaxWetness + 1e-6f, "in 0.15..1 at p=" + phase + " h=" + h);
                    if (w < min) min = w;
                    if (w > max) max = w;
                    float w0 = WeatherMood.Wetness(phase, 0f);
                    Assert.IsTrue(w0 <= duskPeak + 1e-5f, "dusk is the peak at phase " + phase);
                    Assert.IsTrue(w0 >= noonLow - 1e-5f, "noon is the low at phase " + phase);
                }
            }
            Assert.AreEqual(0.85f, max, 1e-4f, "max 0.85 (dusk, no heat)");
            Assert.IsTrue(min >= WeatherMood.MinWetness - 1e-6f, "min inside the clamp (" + min + ")");
            Assert.IsTrue(min < 0.30f, "hot noon dries below 0.30 (" + min + ")");
        }

        [Test]
        public void Wetness_HeatDriesSlightly()
        {
            for (int i = 0; i < KeyPhases.Length; i++)
            {
                float p = KeyPhases[i];
                float dry = WeatherMood.Wetness(p, 0f);
                float hot = WeatherMood.Wetness(p, 1f);
                Assert.IsTrue(hot < dry, "hotter is drier at " + p);
                Assert.AreEqual(dry * (1f - WeatherMood.HeatDryFactor), hot, 1e-5f, "heat 1 multiplies by 0.82 at " + p);
                Assert.IsTrue(dry - hot <= 0.16f, "only slightly drier at " + p);
                float prev = dry;
                for (int k = 1; k <= 10; k++)
                {
                    float w = WeatherMood.Wetness(p, k / 10f);
                    Assert.IsTrue(w <= prev + 1e-6f, "monotone non-increasing in heat at " + p);
                    prev = w;
                }
            }
            Assert.AreEqual(WeatherMood.Wetness(0.30f, 0f), WeatherMood.Wetness(0.30f, -2f), 1e-6f, "negative heat clamps to 0");
            Assert.AreEqual(WeatherMood.Wetness(0.30f, 1f), WeatherMood.Wetness(0.30f, 5f), 1e-6f, "heat > 1 clamps to 1");
            Assert.AreEqual(WeatherMood.Wetness(0.30f, 0f), WeatherMood.Wetness(0.30f, float.NaN), 1e-6f, "NaN heat -> 0");
        }

        // ------------------------------------------------------------------ drizzle

        [Test]
        public void Drizzle_BoundedDeterministicWrapping()
        {
            int[] seeds = { 1337, 0, 7, -42 };
            for (int s = 0; s < seeds.Length; s++)
            {
                int seed = seeds[s];
                Assert.AreEqual(WeatherMood.Drizzle(0f, seed), WeatherMood.Drizzle(1f, seed), 1e-6f, "wraps at 0/1 seed " + seed);
                Assert.AreEqual(WeatherMood.Drizzle(0.42f, seed), WeatherMood.Drizzle(0.42f, seed), 0f, "deterministic seed " + seed);
                float peak = 0f;
                int wetSamples = 0;
                int total = 2000;
                float prev = WeatherMood.Drizzle(0f, seed);
                float maxStep = 0f;
                for (int i = 1; i <= total; i++)
                {
                    float d = WeatherMood.Drizzle(i / (float)total, seed);
                    Assert.IsTrue(d >= 0f && d <= 1f, "0..1 at " + i);
                    if (d > peak) peak = d;
                    if (d > 0.05f) wetSamples++;
                    float step = Math.Abs(d - prev);
                    if (step > maxStep) maxStep = step;
                    prev = d;
                }
                Assert.AreEqual(1f, peak, 0.02f, "shower reaches full strength seed " + seed);
                Assert.IsTrue(maxStep < 0.02f, "drizzle is slow / smooth (max step " + maxStep + ")");
                float fraction = wetSamples / (float)total;
                Assert.IsTrue(fraction > 0.10f && fraction < 0.45f, "showers cover a minority of the day (seed " + seed + ": " + fraction + ")");
            }
            // two seeds rain at different times
            bool differs = false;
            for (int i = 0; i < 100 && !differs; i++)
            {
                if (Math.Abs(WeatherMood.Drizzle(i / 100f, 1337) - WeatherMood.Drizzle(i / 100f, 7)) > 0.05f) differs = true;
            }
            Assert.IsTrue(differs, "seed shifts the shower timing");
        }

        [Test]
        public void EffectiveWetness_AddsShowerLift()
        {
            bool sawZero = false;
            bool sawFull = false;
            for (int i = 0; i < 400; i++)
            {
                float phase = i / 400f;
                float heat = 0.3f;
                float wet = WeatherMood.Wetness(phase, heat);
                float d = WeatherMood.Drizzle(phase, WeatherMood.DefaultDrizzleSeed);
                float eff = WeatherMood.EffectiveWetness(phase, heat, WeatherMood.DefaultDrizzleSeed);
                Assert.IsTrue(eff >= wet - 1e-6f, "shower never dries (" + phase + ")");
                Assert.IsTrue(eff >= WeatherMood.MinWetness - 1e-6f && eff <= WeatherMood.MaxWetness + 1e-6f, "clamped 0.15..1");
                Assert.AreEqual(wet + WeatherMood.ShowerBoost * d * (1f - wet), eff, 1e-4f, "shower formula at " + phase);
                if (d <= 1e-6f) { sawZero = true; Assert.AreEqual(wet, eff, 1e-6f, "no drizzle = Wetness"); }
                if (d >= 0.999f) sawFull = true;
                Assert.AreEqual(eff, WeatherMood.EffectiveWetness(phase + 1f, heat, WeatherMood.DefaultDrizzleSeed), 1e-6f, "wraps");
            }
            Assert.IsTrue(sawZero, "fixture: some phases have no drizzle");
            Assert.IsTrue(sawFull, "fixture: some phases are at full drizzle");
        }

        // ------------------------------------------------------------------ evening weight + flicker amounts

        [Test]
        public void Evening01_Curve()
        {
            Assert.AreEqual(0f, WeatherMood.Evening01(0.55f), 1e-5f, "noon = 0");
            Assert.AreEqual(1f, WeatherMood.Evening01(0.30f), 1e-5f, "dusk = 1");
            Assert.AreEqual(1f, WeatherMood.Evening01(0f), 1e-5f, "midnight = 1");
            Assert.AreEqual(1f, WeatherMood.Evening01(0.75f), 1e-5f, "evening dusk = 1");
            Assert.AreEqual(0.5f, WeatherMood.Evening01(0.425f), 1e-4f, "halfway noon -> dusk = 0.5");
            Assert.AreEqual(WeatherMood.Evening01(0f), WeatherMood.Evening01(1f), 1e-6f, "wraps");
            Assert.AreEqual(WeatherMood.Evening01(0f), WeatherMood.Evening01(float.NaN), 1e-6f, "NaN -> midnight");
            for (int i = 0; i <= 100; i++)
            {
                float e = WeatherMood.Evening01(i / 100f);
                Assert.IsTrue(e >= 0f && e <= 1f, "0..1 at " + i);
            }
        }

        [Test]
        public void FlickerAmounts_EveningStrongerAndBounded()
        {
            Assert.AreEqual(WeatherMood.LampAmountDay, WeatherMood.LampFlickerAmount(0.55f, 0f), 1e-5f, "lamp day amount");
            Assert.AreEqual(WeatherMood.LampAmountEvening, WeatherMood.LampFlickerAmount(0.30f, 0f), 1e-5f, "lamp dusk amount");
            Assert.AreEqual(WeatherMood.LampAmountEvening, WeatherMood.LampFlickerAmount(0f, 0f), 1e-5f, "lamp night amount");
            Assert.AreEqual(WeatherMood.LampAmountEvening + WeatherMood.LampAmountHeat, WeatherMood.LampFlickerAmount(0.30f, 1f), 1e-5f, "lamp dusk + heat");
            Assert.AreEqual(WeatherMood.NeonAmountDay, WeatherMood.NeonFlickerAmount(0.55f, 0f), 1e-5f, "neon day amount");
            Assert.AreEqual(WeatherMood.NeonAmountEvening, WeatherMood.NeonFlickerAmount(0.30f, 0f), 1e-5f, "neon dusk amount");
            Assert.AreEqual(WeatherMood.MaxFlickerDepth, WeatherMood.NeonFlickerAmount(0.30f, 1f), 1e-5f, "neon dusk + heat caps at 0.45");

            for (int i = 0; i <= 100; i++)
            {
                float p = i / 100f;
                for (int h = 0; h <= 4; h++)
                {
                    float heat = h / 4f;
                    float lamp = WeatherMood.LampFlickerAmount(p, heat);
                    float neon = WeatherMood.NeonFlickerAmount(p, heat);
                    Assert.IsTrue(lamp >= 0f && lamp <= WeatherMood.MaxFlickerDepth + 1e-6f, "lamp amount in 0..0.45");
                    Assert.IsTrue(neon >= 0f && neon <= WeatherMood.MaxFlickerDepth + 1e-6f, "neon amount in 0..0.45");
                    Assert.IsTrue(neon >= lamp - 1e-6f, "neon at least as lively as lamps at " + p);
                    Assert.IsTrue(WeatherMood.LampFlickerAmount(p, heat) >= WeatherMood.LampFlickerAmount(0.55f, 0f) - 1e-6f, "evening >= day");
                }
            }
            Assert.IsTrue(WeatherMood.LampFlickerAmount(0.55f, 1f) > WeatherMood.LampFlickerAmount(0.55f, 0f), "heat adds flicker");
            Assert.IsTrue(WeatherMood.NeonFlickerAmount(0.55f, 1f) > WeatherMood.NeonFlickerAmount(0.55f, 0f), "heat adds neon flicker");
        }

        // ------------------------------------------------------------------ flicker multipliers

        [Test]
        public void LampFlicker_BoundedRareDeterministic()
        {
            const int indexes = 12;
            const int samples = 6000;       // 0..120 s at 20 ms
            const float dt = 0.02f;
            int dipSamples = 0;
            int total = 0;
            float deepest = 1f;
            for (int idx = 0; idx < indexes; idx++)
            {
                for (int s = 0; s < samples; s++)
                {
                    float t = s * dt;
                    float m = WeatherMood.LampFlicker(t, idx, 0.45f);
                    Assert.IsTrue(!float.IsNaN(m), "not NaN");
                    Assert.IsTrue(m >= WeatherMood.MinFlickerMultiplier - 1e-6f && m <= 1f + 1e-6f, "0.55..1 at t=" + t + " idx=" + idx + " -> " + m);
                    Assert.AreEqual(m, WeatherMood.LampFlicker(t, idx, 0.45f), 0f, "deterministic");
                    if (m < 0.999f) dipSamples++;
                    if (m < deepest) deepest = m;
                    total++;
                }
            }
            float fraction = dipSamples / (float)total;
            Assert.IsTrue(fraction > 0.001f, "lamps do dip sometimes (fraction " + fraction + ")");
            Assert.IsTrue(fraction < 0.06f, "lamps are mostly steady (dip fraction " + fraction + ")");
            Assert.IsTrue(deepest < 0.9f, "a full-amount dip is visible (" + deepest + ")");
            Assert.AreEqual(1f, WeatherMood.LampFlicker(3.2f, 4, 0f), 0f, "amount 0 -> exactly 1");
            Assert.AreEqual(1f, WeatherMood.LampFlicker(3.2f, 4, -1f), 0f, "negative amount -> exactly 1");
            Assert.AreEqual(1f, WeatherMood.LampFlicker(float.NaN, 4, 0.4f), 0f, "NaN time -> 1");
            Assert.AreEqual(1f, WeatherMood.LampFlicker(float.PositiveInfinity, 4, 0.4f), 0f, "inf time -> 1");
            // over-amount is capped at MaxFlickerDepth: never below 0.55
            float minBig = 1f;
            for (int s = 0; s < 6000; s++)
            {
                float m = WeatherMood.LampFlicker(s * 0.02f, 3, 10f);
                if (m < minBig) minBig = m;
                Assert.IsTrue(m >= WeatherMood.MinFlickerMultiplier - 1e-6f, "amount 10 still floors at 0.55");
            }
            Assert.IsTrue(minBig >= WeatherMood.MinFlickerMultiplier - 1e-6f, "cap honoured");
        }

        [Test]
        public void LampFlicker_DipsAreSmoothBursts()
        {
            // find a dip for index 0..11 at amount 0.45, walk through it at 5 ms and check the envelope
            bool found = false;
            for (int idx = 0; idx < 24 && !found; idx++)
            {
                float prev = 1f;
                for (int s = 0; s < 4000; s++)
                {
                    float t = s * 0.005f;
                    float m = WeatherMood.LampFlicker(t, idx, 0.45f);
                    Assert.IsTrue(Math.Abs(m - prev) < 0.05f, "max 5 ms step < 0.05 (got " + Math.Abs(m - prev) + ")");
                    if (m < 0.99f && prev >= 0.99f)
                    {
                        found = true;
                        // no hard edge: the sample just before the burst is essentially 1
                        Assert.IsTrue(prev > 0.98f, "burst eases in smoothly (" + prev + ")");
                        // a burst ends: within 0.8 s the value is back to 1
                        Assert.AreEqual(1f, WeatherMood.LampFlicker(t + 0.8f, idx, 0.45f), 0f, "burst is short (back to 1 within 0.8 s)");
                        break;
                    }
                    prev = m;
                }
            }
            Assert.IsTrue(found, "fixture: found at least one lamp dip in 20 s across 24 indexes");
        }

        [Test]
        public void NeonFlicker_LivelierThanLamps()
        {
            int lampDips = 0, neonDips = 0, total = 0;
            const float dt = 0.02f;
            for (int idx = 0; idx < 12; idx++)
            {
                for (int s = 0; s < 6000; s++)
                {
                    float t = s * dt;
                    float lamp = WeatherMood.LampFlicker(t, idx, 0.45f);
                    float neon = WeatherMood.NeonFlicker(t, idx, 0.45f);
                    Assert.AreEqual(neon, WeatherMood.NeonFlicker(t, idx, 0.45f), 1e-6f, "neon deterministic");
                    Assert.IsTrue(neon >= WeatherMood.MinFlickerMultiplier - 1e-6f && neon <= 1f + 1e-6f, "neon 0.55..1");
                    if (lamp < 0.999f) lampDips++;
                    if (neon < 0.999f) neonDips++;
                    total++;
                }
            }
            Assert.IsTrue(neonDips > lampDips, "neon flickers more often than lamps (" + neonDips + " vs " + lampDips + " of " + total + ")");
            Assert.IsTrue(neonDips > 0, "neon dips at all");
            Assert.IsTrue(neonDips < total * 0.15f, "neon still mostly steady (" + neonDips + "/" + total + ")");
            Assert.AreEqual(1f, WeatherMood.NeonFlicker(1.7f, 2, 0f), 0f, "amount 0 -> 1");
            Assert.AreEqual(1f, WeatherMood.NeonFlicker(float.NaN, 2, 0.4f), 0f, "NaN time -> 1");
        }

        [Test]
        public void NeonPulse_BoundsDeterministic()
        {
            float min = float.MaxValue, max = float.MinValue;
            for (int idx = 0; idx < 10; idx++)
            {
                float idxMin = float.MaxValue, idxMax = float.MinValue;
                float prev = WeatherMood.NeonPulse(0f, idx);
                for (int s = 1; s <= 12000; s++)   // 60 s at 5 ms
                {
                    float t = s * 0.005f;
                    float v = WeatherMood.NeonPulse(t, idx);
                    Assert.IsTrue(!float.IsNaN(v), "not NaN");
                    Assert.IsTrue(v >= WeatherMood.NeonPulseMin - 1e-6f && v <= WeatherMood.NeonPulseMax + 1e-6f, "0.97..1.03 (" + v + ")");
                    Assert.AreEqual(v, WeatherMood.NeonPulse(t, idx), 0f, "deterministic");
                    Assert.IsTrue(Math.Abs(v - prev) < 0.005f, "continuous (5 ms step)");
                    if (v < min) min = v;
                    if (v > max) max = v;
                    if (v < idxMin) idxMin = v;
                    if (v > idxMax) idxMax = v;
                    prev = v;
                }
                Assert.IsTrue(idxMax - idxMin > 0.04f, "index " + idx + " actually breathes (range " + (idxMax - idxMin) + ")");
            }
            Assert.IsTrue(min >= WeatherMood.NeonPulseMin - 1e-6f && max <= WeatherMood.NeonPulseMax + 1e-6f, "global bounds");
            Assert.AreEqual(1f, WeatherMood.NeonPulse(float.NaN, 0), 0f, "NaN time -> 1");
            Assert.AreEqual(1f, WeatherMood.NeonPulse(float.PositiveInfinity, 0), 0f, "inf time -> 1");
            // distinct indexes have distinct phases
            bool differs = false;
            for (int s = 0; s < 200 && !differs; s++)
            {
                if (Math.Abs(WeatherMood.NeonPulse(s * 0.05f, 0) - WeatherMood.NeonPulse(s * 0.05f, 1)) > 0.005f) differs = true;
            }
            Assert.IsTrue(differs, "per-index pulse phase");
        }

        [Test]
        public void CombinedNeon_StaysInRange()
        {
            for (int idx = 0; idx < 8; idx++)
            {
                for (int s = 0; s < 2000; s++)
                {
                    float t = s * 0.05f;
                    float m = WeatherMood.NeonPulse(t, idx) * WeatherMood.NeonFlicker(t, idx, WeatherMood.MaxFlickerDepth);
                    Assert.IsTrue(!float.IsNaN(m), "not NaN");
                    Assert.IsTrue(m >= WeatherMood.NeonPulseMin * WeatherMood.MinFlickerMultiplier - 1e-5f, "product floor " + m);
                    Assert.IsTrue(m <= WeatherMood.NeonPulseMax + 1e-5f, "product ceiling " + m);
                }
            }
        }

        [Test]
        public void NaNAndInfinity_AreSafe()
        {
            Assert.AreEqual(WeatherMood.NightWetness, WeatherMood.Wetness(float.NaN, 0f), 1e-5f, "NaN phase -> midnight");
            Assert.AreEqual(WeatherMood.NightWetness, WeatherMood.Wetness(float.PositiveInfinity, 0f), 1e-5f, "inf phase -> midnight");
            Assert.AreEqual(WeatherMood.Drizzle(0f, 1337), WeatherMood.Drizzle(float.NaN, 1337), 1e-6f, "NaN drizzle phase -> 0");
            Assert.AreEqual(WeatherMood.EffectiveWetness(0f, 0f, 1337), WeatherMood.EffectiveWetness(float.NaN, float.NaN, 1337), 1e-6f, "NaN effective wetness -> midnight/no heat");
            Assert.AreEqual(1f, WeatherMood.Evening01(float.NaN), 1e-5f, "NaN evening -> midnight (1)");
            Assert.AreEqual(WeatherMood.LampFlickerAmount(0f, 0f), WeatherMood.LampFlickerAmount(float.NaN, float.NaN), 1e-5f, "NaN lamp amount -> night");
            Assert.AreEqual(WeatherMood.NeonFlickerAmount(0f, 0f), WeatherMood.NeonFlickerAmount(float.NaN, float.NaN), 1e-5f, "NaN neon amount -> night");
        }

        // ------------------------------------------------------------------ MixHandheldSway (idle breathing + inertia lag)

        [Test]
        public void Sway_Constants_AreStable()
        {
            Assert.AreEqual(0.005f, MixHandheldSway.IdleBobMeters, 0f, "bob +/-0.5 cm");
            Assert.AreEqual(0.27f, MixHandheldSway.IdleBobHz, 0f, "0.27 Hz");
            Assert.AreEqual(0.4f, MixHandheldSway.IdleRollDegrees, 0f, "roll +/-0.4 deg");
            Assert.AreEqual(0.002f, MixHandheldSway.IdleLateralMeters, 0f, "idle drift 0.2 cm");
            Assert.AreEqual(0.01f, MixHandheldSway.MaxInertiaMeters, 0f, "inertia clamp 1 cm");
            Assert.AreEqual(7f, MixHandheldSway.InertiaSmoothingHz, 0f, "7 Hz smoothing");
            Assert.AreEqual(1.35f, MixHandheldSway.WalkSwayScale, 0f, "walk scale 1.35");
            Assert.AreEqual(0.25f, MixHandheldSway.SprintSwayBonus, 0f, "sprint bonus 0.25");
            Assert.AreEqual(0.5f, MixHandheldSway.MaxInertiaRollDegrees, 1e-6f, "inertia roll 0.5 deg");
            Assert.IsTrue(MixHandheldSway.InertiaSmoothingHz >= 6f && MixHandheldSway.InertiaSmoothingHz <= 8f, "smoothing 6-8 Hz");
        }

        [Test]
        public void Sway_SpeedScale_IdleWalkSprint()
        {
            Assert.AreEqual(1f, MixHandheldSway.SpeedSwayScale(0f, false), 1e-6f, "idle = 1");
            Assert.AreEqual(1f, MixHandheldSway.SpeedSwayScale(-3f, false), 1e-6f, "negative speed = idle");
            Assert.AreEqual(1f, MixHandheldSway.SpeedSwayScale(float.NaN, false), 1e-6f, "NaN speed = idle");
            Assert.AreEqual(MixHandheldSway.WalkSwayScale, MixHandheldSway.SpeedSwayScale(4f, false), 1e-6f, "4 m/s = walk scale");
            Assert.AreEqual(MixHandheldSway.WalkSwayScale, MixHandheldSway.SpeedSwayScale(9f, false), 1e-6f, "capped at walk scale");
            Assert.AreEqual(MixHandheldSway.WalkSwayScale + MixHandheldSway.SprintSwayBonus, MixHandheldSway.SpeedSwayScale(4f, true), 1e-6f, "sprint adds 0.25 at speed");
            Assert.AreEqual(1f, MixHandheldSway.SpeedSwayScale(0f, true), 1e-6f, "sprinting at rest = idle");
            float half = MixHandheldSway.SpeedSwayScale(2f, false);
            Assert.IsTrue(half > 1f && half < MixHandheldSway.WalkSwayScale, "2 m/s between idle and walk (" + half + ")");
            Assert.IsTrue(MixHandheldSway.SpeedSwayScale(3.9f, false) > 1f, "PlayerController walkSpeed 3.9 earns sway");
            float prev = 0f;
            for (int i = 0; i <= 50; i++)
            {
                float s = MixHandheldSway.SpeedSwayScale(i * 0.1f, false);
                Assert.IsTrue(s >= prev - 1e-6f, "monotone in speed");
                prev = s;
            }
        }

        [Test]
        public void IdlePose_BoundsPeriodAndPhase()
        {
            float period = 1f / MixHandheldSway.IdleBobHz;
            Assert.AreEqual(0f, MixHandheldSway.IdleBobY(0f, 1f), 1e-6f, "bob starts at 0");
            Assert.AreEqual(MixHandheldSway.IdleBobMeters, MixHandheldSway.IdleBobY(period * 0.25f, 1f), 1e-6f, "peak +0.5 cm at quarter period");
            Assert.AreEqual(-MixHandheldSway.IdleBobMeters, MixHandheldSway.IdleBobY(period * 0.75f, 1f), 1e-6f, "trough -0.5 cm");
            Assert.AreEqual(MixHandheldSway.IdleBobY(0.3f, 1f), MixHandheldSway.IdleBobY(0.3f + period, 1f), 1e-5f, "period 1/0.27 s");
            Assert.AreEqual(MixHandheldSway.IdleRollDegrees, MixHandheldSway.IdleRoll(0f, 1f), 1e-6f, "roll starts at +0.4 deg");
            Assert.AreEqual(0f, MixHandheldSway.IdleRoll(period * 0.25f, 1f), 1e-6f, "roll quarter-phase off the bob");

            float maxBob = 0f, maxDrift = 0f, maxRoll = 0f;
            for (int i = 0; i < 4000; i++)
            {
                float t = i * 0.01f;
                float scale = MixHandheldSway.SpeedSwayScale(3.9f, false);
                float bob = Math.Abs(MixHandheldSway.IdleBobY(t, scale));
                float drift = Math.Abs(MixHandheldSway.IdleDriftX(t, scale));
                float roll = Math.Abs(MixHandheldSway.IdleRoll(t, scale));
                if (bob > maxBob) maxBob = bob;
                if (drift > maxDrift) maxDrift = drift;
                if (roll > maxRoll) maxRoll = roll;
                Assert.IsTrue(Math.Abs(MixHandheldSway.IdleBobY(t, 1f)) <= MixHandheldSway.IdleBobMeters + 1e-6f, "idle bob within +/-0.5 cm");
                Assert.IsTrue(Math.Abs(MixHandheldSway.IdleDriftX(t, 1f)) <= MixHandheldSway.IdleLateralMeters + 1e-6f, "idle drift within +/-0.2 cm");
                Assert.IsTrue(Math.Abs(MixHandheldSway.IdleRoll(t, 1f)) <= MixHandheldSway.IdleRollDegrees + 1e-6f, "idle roll within +/-0.4 deg");
            }
            Assert.IsTrue(maxBob > 0.005f && maxBob <= 0.005f * 1.35f + 1e-5f, "walk bob slightly stronger than idle (" + maxBob + ")");
            Assert.IsTrue(maxRoll > 0.4f && maxRoll <= 0.4f * 1.35f + 1e-5f, "walk roll slightly stronger than idle (" + maxRoll + ")");
            Assert.IsTrue(maxDrift <= 0.002f * 1.35f + 1e-5f, "walk drift bounded (" + maxDrift + ")");
            Assert.AreEqual(MixHandheldSway.IdleBobMeters, MixHandheldSway.IdleBobY(period * 0.25f, 1f), 1e-6f, "peak");
            Assert.AreEqual(0.01f, MixHandheldSway.IdleBobY(period * 0.25f, 1f, 0.01f, MixHandheldSway.IdleBobHz), 1e-6f, "amplitude override");
            Assert.AreEqual(0f, MixHandheldSway.IdleBobY(float.NaN, 1f), 0f, "NaN time -> 0");
            Assert.AreEqual(0f, MixHandheldSway.IdleDriftX(float.PositiveInfinity, 1f), 0f, "inf time -> 0");
            Assert.AreEqual(0f, MixHandheldSway.IdleRoll(float.NaN, 1f), 0f, "NaN time -> 0");
        }

        [Test]
        public void Inertia_YawAndPitchLagOpposeTheTurn()
        {
            float dt = 1f / 60f;
            float alpha = 1f - (float)Math.Exp(-2.0 * Math.PI * MixHandheldSway.InertiaSmoothingHz * dt);
            MixHandheldSway.HandheldLag start = default(MixHandheldSway.HandheldLag);

            // 1 deg in one 60 fps frame = 60 deg/s -> target -0.015 -> clamped -0.01
            MixHandheldSway.HandheldLag right = MixHandheldSway.StepInertia(start, 1f, 0f, dt);
            Assert.AreEqual(-0.01f * alpha, right.X, 1e-4f, "yaw right -> lateral lag left (smoothed)");
            Assert.AreEqual(0f, right.Y, 0f, "no pitch -> no vertical lag");
            Assert.IsTrue(right.X >= -0.01f - 1e-6f, "clamped at 1 cm");

            MixHandheldSway.HandheldLag left = MixHandheldSway.StepInertia(start, -1f, 0f, dt);
            Assert.AreEqual(0.01f * alpha, left.X, 1e-4f, "yaw left -> lateral lag right");

            // pitch +1 deg (camera looks down) -> vertical lag up (+)
            MixHandheldSway.HandheldLag down = MixHandheldSway.StepInertia(start, 0f, 1f, dt);
            Assert.AreEqual(0.01f * alpha, down.Y, 1e-4f, "pitch down -> +Y lag");
            MixHandheldSway.HandheldLag up = MixHandheldSway.StepInertia(start, 0f, -1f, dt);
            Assert.AreEqual(-0.01f * alpha, up.Y, 1e-4f, "pitch up -> -Y lag");

            // small slow turn: 0.1 deg in a frame = 6 deg/s -> -1.5 mm target
            MixHandheldSway.HandheldLag slow = MixHandheldSway.StepInertia(start, 0.1f, 0f, dt);
            Assert.AreEqual(-0.0015f * alpha, slow.X, 1e-4f, "6 deg/s -> 1.5 mm lag");
        }

        [Test]
        public void Inertia_ClampedFreezesAndDecays()
        {
            float dt = 1f / 60f;
            MixHandheldSway.HandheldLag lag = default(MixHandheldSway.HandheldLag);
            for (int i = 0; i < 60; i++) lag = MixHandheldSway.StepInertia(lag, 5f, -5f, dt);   // 300 deg/s sustained
            Assert.IsTrue(lag.X >= -0.01f - 1e-6f && lag.X <= 0.01f + 1e-6f, "lateral clamped " + lag.X);
            Assert.IsTrue(lag.Y >= -0.01f - 1e-6f && lag.Y <= 0.01f + 1e-6f, "vertical clamped " + lag.Y);
            Assert.AreEqual(-0.01f, lag.X, 1e-4f, "sustained yaw right saturates at -1 cm");
            Assert.AreEqual(-0.01f, lag.Y, 1e-4f, "sustained pitch up saturates at -1 cm");

            // camera stops: lag decays toward 0 and never changes sign
            float prevAbs = 0.01f;
            for (int i = 0; i < 60; i++)
            {
                lag = MixHandheldSway.StepInertia(lag, 0f, 0f, dt);
                float abs = Math.Abs(lag.X);
                Assert.IsTrue(abs <= prevAbs + 1e-6f, "decays monotonically");
                Assert.IsTrue(lag.X <= 0f, "no sign flip while decaying");
                prevAbs = abs;
            }
            Assert.IsTrue(Math.Abs(lag.X) < 0.0005f, "settled within 1 s (" + lag.X + ")");

            // dt <= 0 / NaN dt freezes (timeScale 0)
            MixHandheldSway.HandheldLag held = MixHandheldSway.StepInertia(new MixHandheldSway.HandheldLag { X = -0.004f, Y = 0.003f }, 3f, 3f, 0f);
            Assert.AreEqual(-0.004f, held.X, 1e-6f, "dt 0 keeps lag X");
            Assert.AreEqual(0.003f, held.Y, 1e-6f, "dt 0 keeps lag Y");
            MixHandheldSway.HandheldLag heldNeg = MixHandheldSway.StepInertia(new MixHandheldSway.HandheldLag { X = -0.004f, Y = 0.003f }, 3f, 3f, -1f);
            Assert.AreEqual(-0.004f, heldNeg.X, 1e-6f, "dt < 0 keeps lag X");
            MixHandheldSway.HandheldLag heldNan = MixHandheldSway.StepInertia(new MixHandheldSway.HandheldLag { X = -0.004f, Y = 0.003f }, 3f, 3f, float.NaN);
            Assert.AreEqual(-0.004f, heldNan.X, 1e-6f, "NaN dt keeps lag X");

            // NaN deltas count as 0 -> decays
            MixHandheldSway.HandheldLag nanTurn = MixHandheldSway.StepInertia(new MixHandheldSway.HandheldLag { X = -0.005f, Y = 0f }, float.NaN, float.NaN, dt);
            Assert.IsTrue(Math.Abs(nanTurn.X) < 0.005f, "NaN deltas decay the lag");
            // huge delta is clamped
            MixHandheldSway.HandheldLag huge = MixHandheldSway.StepInertia(default(MixHandheldSway.HandheldLag), 10000f, -10000f, dt);
            Assert.IsTrue(huge.X >= -0.01f && huge.X <= 0.01f && huge.Y >= -0.01f && huge.Y <= 0.01f, "huge delta clamped");
        }

        [Test]
        public void Inertia_FrameRateIndependent()
        {
            // steady 40 deg/s turn held for 0.1 s at 60 fps vs 30 fps -> same lag
            MixHandheldSway.HandheldLag a = default(MixHandheldSway.HandheldLag);
            for (int i = 0; i < 6; i++) a = MixHandheldSway.StepInertia(a, 40f / 60f, 0f, 1f / 60f);
            MixHandheldSway.HandheldLag b = default(MixHandheldSway.HandheldLag);
            for (int i = 0; i < 3; i++) b = MixHandheldSway.StepInertia(b, 40f / 30f, 0f, 1f / 30f);
            Assert.AreEqual(a.X, b.X, 2e-4f, "60 fps and 30 fps reach the same lag");
            Assert.AreEqual(-0.01f, a.X, 3e-4f, "40 deg/s saturates at -1 cm after ~0.1 s");
        }

        [Test]
        public void InertiaRoll_TracksLateralLag()
        {
            Assert.AreEqual(0f, MixHandheldSway.InertiaRoll(0f), 1e-6f, "no lateral lag -> no roll");
            Assert.AreEqual(MixHandheldSway.MaxInertiaRollDegrees, MixHandheldSway.InertiaRoll(-0.01f), 1e-5f, "-1 cm lag -> +0.5 deg");
            Assert.AreEqual(-MixHandheldSway.MaxInertiaRollDegrees, MixHandheldSway.InertiaRoll(0.01f), 1e-5f, "+1 cm lag -> -0.5 deg");
            Assert.AreEqual(-MixHandheldSway.MaxInertiaRollDegrees, MixHandheldSway.InertiaRoll(0.5f), 1e-5f, "clamped");
            Assert.AreEqual(0f, MixHandheldSway.InertiaRoll(0.005f, 0f), 0f, "zero max -> 0");
            Assert.AreEqual(0f, MixHandheldSway.InertiaRoll(float.NaN), 0f, "NaN -> 0");
        }
    }
}
#endif
