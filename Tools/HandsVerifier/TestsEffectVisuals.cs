using System;
using System.Collections.Generic;
using Underlord.Gameplay;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Wave B effect-visual timeline tests (pure EffectMotion: wave B ids anti_gravity / shrinking /
    /// explosive; boundaries, continuity, range clamps, unknown-id no-op classification).
    /// </summary>
    public static partial class Tests
    {
        public static IEnumerable<KeyValuePair<string, Action>> EffectVisualTests()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            l.Add(T("EffectVisuals_ClassifyEffect_Ids_And_UnknownNoOp", EffectVisuals_ClassifyEffect_Ids_And_UnknownNoOp));
            l.Add(T("EffectVisuals_AntiGravityOffset_Table_Boundaries_Continuity_Range", EffectVisuals_AntiGravityOffset_Table_Boundaries_Continuity_Range));
            l.Add(T("EffectVisuals_AntiGravityYaw_Table_Range_Monotonic", EffectVisuals_AntiGravityYaw_Table_Range_Monotonic));
            l.Add(T("EffectVisuals_ShrinkScale_Table_Symmetry_Range_Continuity", EffectVisuals_ShrinkScale_Table_Symmetry_Range_Continuity));
            l.Add(T("EffectVisuals_Explosive_Phase_CharacterScale_BurstScale_Table", EffectVisuals_Explosive_Phase_CharacterScale_BurstScale_Table));
            l.Add(T("EffectVisuals_ExplosiveJitter_Bounds_And_ZeroOutsideFuse", EffectVisuals_ExplosiveJitter_Bounds_And_ZeroOutsideFuse));
            l.Add(T("EffectVisuals_LegacyHop_And_Progress_Unchanged", EffectVisuals_LegacyHop_And_Progress_Unchanged));
            return l;
        }

        private static void EffectVisuals_ClassifyEffect_Ids_And_UnknownNoOp()
        {
            // Wave B ids (docs/design/hands-loop.md §2)
            Check.Equal("anti_gravity", EffectMotion.AntiGravityEffectId, "anti_gravity id constant");
            Check.Equal("shrinking", EffectMotion.ShrinkingEffectId, "shrinking id constant");
            Check.Equal("explosive", EffectMotion.ExplosiveEffectId, "explosive id constant");
            Check.Equal(EffectVisual.AntiGravity, EffectMotion.ClassifyEffect("anti_gravity"), "anti_gravity -> AntiGravity");
            Check.Equal(EffectVisual.Shrinking, EffectMotion.ClassifyEffect("shrinking"), "shrinking -> Shrinking");
            Check.Equal(EffectVisual.Explosive, EffectMotion.ClassifyEffect("explosive"), "explosive -> Explosive");
            Check.Equal(EffectVisual.AntiGravity, EffectMotion.ClassifyEffect("  anti_gravity "), "trimmed id resolves");
            Check.Equal(EffectVisual.Explosive, EffectMotion.ClassifyEffect("explosive\t"), "trailing tab trimmed");

            // unknown / legacy ids -> None (no Wave B motion; the legacy channels stay in charge; an unknown id is a no-op)
            string[] noneIds = { null, "", "   ", "hoppy", "neon_glow", "big_head", "munchies", "wired", "focused", "mystery_effect", "ANTI_GRAVITY", "Shrinking", "anti-gravity" };
            for (int i = 0; i < noneIds.Length; i++)
            {
                Check.Equal(EffectVisual.None, EffectMotion.ClassifyEffect(noneIds[i]), "not a Wave B id: '" + (noneIds[i] ?? "null") + "'");
            }
            Check.Equal(0, (int)EffectVisual.None, "EffectVisual.None = 0");
            Check.Equal(1, (int)EffectVisual.AntiGravity, "AntiGravity = 1");
            Check.Equal(2, (int)EffectVisual.Shrinking, "Shrinking = 2");
            Check.Equal(3, (int)EffectVisual.Explosive, "Explosive = 3");
            Check.Equal(4, Enum.GetValues(typeof(EffectVisual)).Length, "4 EffectVisual values");
        }

        private static void EffectVisuals_AntiGravityOffset_Table_Boundaries_Continuity_Range()
        {
            // constants: subtle float <= 0.35 m, 4-6 s bob cycle
            Check.True(EffectMotion.AntiGravityMaxRise == 0.30f, "max rise 0.30 m");
            Check.True(EffectMotion.AntiGravityBobAmplitude == 0.05f, "bob amplitude 0.05 m");
            Check.True(EffectMotion.AntiGravityBobCycleSec >= 4f && EffectMotion.AntiGravityBobCycleSec <= 6f, "bob cycle within 4-6 s");
            Check.True(EffectMotion.AntiGravityMaxFloat == 0.35f, "max float <= 0.35 m");
            Check.True(EffectMotion.AntiGravityMaxRise + EffectMotion.AntiGravityBobAmplitude <= EffectMotion.AntiGravityMaxFloat + 1e-6f, "rise + bob within the 0.35 cap");

            // boundaries: 0 at both ends and outside the effect; NaN / bad durations are the rest pose
            Check.Equal(0f, EffectMotion.AntiGravityOffset(0f, 8f), "offset at elapsed 0 = 0");
            Check.Equal(0f, EffectMotion.AntiGravityOffset(8f, 8f), "offset at elapsed == duration = 0");
            Check.Equal(0f, EffectMotion.AntiGravityOffset(-1f, 8f), "negative elapsed = 0");
            Check.Equal(0f, EffectMotion.AntiGravityOffset(9f, 8f), "elapsed over duration = 0");
            Check.Equal(0f, EffectMotion.AntiGravityOffset(float.NaN, 8f), "NaN elapsed = 0");
            Check.Equal(0f, EffectMotion.AntiGravityOffset(1f, float.NaN), "NaN duration = 0");
            Check.Equal(0f, EffectMotion.AntiGravityOffset(1f, 0f), "zero duration = 0");
            Check.Equal(0f, EffectMotion.AntiGravityOffset(1f, -2f), "negative duration = 0");
            Check.Equal(0f, EffectMotion.AntiGravityOffset(float.PositiveInfinity, 8f), "infinite elapsed = 0");

            // pinned values (duration 8 s, bob cycle 4 s -> sin(2*pi*e/4) is 0 at even seconds, +-1 at odd seconds)
            Check.Near(0.30f, EffectMotion.AntiGravityOffset(4f, 8f), 1e-5f, "mid-duration: rise 0.30, bob 0");
            Check.Near(0.35f * 0.38268343f, EffectMotion.AntiGravityOffset(1f, 8f), 1e-5f, "1 s: 0.35 * sin(pi/8)");
            Check.Near(0.30f * 0.70710678f, EffectMotion.AntiGravityOffset(2f, 8f), 1e-5f, "2 s: 0.30 * sin(pi/4)");
            Check.Near(0.25f * 0.92387953f, EffectMotion.AntiGravityOffset(3f, 8f), 1e-5f, "3 s: 0.25 * sin(3pi/8) (bob down)");
            Check.Near(0.30f * 0.70710678f, EffectMotion.AntiGravityOffset(6f, 8f), 1e-5f, "6 s: symmetric to 2 s");
            Check.Near(0.25f * 0.38268343f, EffectMotion.AntiGravityOffset(7f, 8f), 1e-5f, "7 s: 0.25 * sin(7pi/8) (bob down)");

            // rise then fall: strictly above 0 inside, peak near the middle, range scan within [0, 0.35]
            float[] durations = { 3f, 6f, 8f, 12.5f };
            for (int d = 0; d < durations.Length; d++)
            {
                float dur = durations[d];
                float max = 0f, min = 0f, prev = EffectMotion.AntiGravityOffset(0f, dur);
                for (int i = 1; i <= 1000; i++)
                {
                    float e = dur * i / 1000f;
                    float y = EffectMotion.AntiGravityOffset(e, dur);
                    if (y > max) max = y;
                    if (y < min) min = y;
                    Check.True(y >= -1e-6f && y <= EffectMotion.AntiGravityMaxFloat + 1e-5f, "offset in [0, 0.35] at " + e + "/" + dur);
                    Check.True(Math.Abs(y - prev) < 0.02f, "continuous step at " + e + "/" + dur + " (delta " + Math.Abs(y - prev) + ")");
                    prev = y;
                }
                Check.True(min >= 0f, "never below 0 (duration " + dur + ")");
                Check.True(max > 0.20f && max <= EffectMotion.AntiGravityMaxFloat + 1e-5f, "peaks inside (0.20, 0.35] (duration " + dur + ", max " + max + ")");
            }
            // continuity at the start boundary: tiny elapsed -> tiny offset
            Check.True(EffectMotion.AntiGravityOffset(0.0001f, 8f) < 0.001f, "offset ~0 just after the start (no snap)");
            Check.True(EffectMotion.AntiGravityOffset(7.9999f, 8f) < 0.001f, "offset ~0 just before the end (no snap)");
            // determinism
            Check.Equal(EffectMotion.AntiGravityOffset(3.3f, 9f), EffectMotion.AntiGravityOffset(3.3f, 9f), "deterministic");
        }

        private static void EffectVisuals_AntiGravityYaw_Table_Range_Monotonic()
        {
            Check.Equal(360f, EffectMotion.AntiGravitySpinDegrees, "one slow full turn");
            Check.Equal(0f, EffectMotion.AntiGravityYaw(0f, 8f), "yaw at 0 = 0");
            Check.Equal(0f, EffectMotion.AntiGravityYaw(8f, 8f), "yaw at duration = 0 (360 == 0 mod 360)");
            Check.Equal(0f, EffectMotion.AntiGravityYaw(-1f, 8f), "negative elapsed = 0");
            Check.Equal(0f, EffectMotion.AntiGravityYaw(9f, 8f), "over duration = 0");
            Check.Equal(0f, EffectMotion.AntiGravityYaw(float.NaN, 8f), "NaN elapsed = 0");
            Check.Equal(0f, EffectMotion.AntiGravityYaw(1f, 0f), "zero duration = 0");
            Check.Equal(0f, EffectMotion.AntiGravityYaw(1f, -1f), "negative duration = 0");

            Check.Near(180f, EffectMotion.AntiGravityYaw(4f, 8f), 1e-4f, "mid duration = 180 deg (smoothstep 0.5)");
            Check.Near(56.25f, EffectMotion.AntiGravityYaw(2f, 8f), 1e-4f, "quarter time: 360 * 0.15625");
            Check.Near(303.75f, EffectMotion.AntiGravityYaw(6f, 8f), 1e-4f, "three quarters: 360 * 0.84375");
            Check.Near(15.46875f, EffectMotion.AntiGravityYaw(1f, 8f), 1e-4f, "eighth: 360 * (0.125^2 * 2.75)");

            float prev = 0f;
            for (int i = 1; i < 1000; i++)
            {
                float e = 8f * i / 1000f;
                float yaw = EffectMotion.AntiGravityYaw(e, 8f);
                Check.True(yaw >= prev - 1e-4f, "monotonic non-decreasing at " + e);
                Check.True(yaw >= 0f && yaw < 360f, "yaw in [0, 360) at " + e);
                prev = yaw;
            }
            Check.Equal(0f, EffectMotion.AntiGravityYaw(8f, 8f), "at elapsed == duration the yaw is 0 (same pose as 360)");
            Check.True(EffectMotion.AntiGravityYaw(0.0001f, 8f) < 0.05f, "gentle start (eased)");
            Check.True(EffectMotion.AntiGravityYaw(7.9999f, 8f) > 359.9f, "ends at one full turn (same pose as 0)");
        }

        private static void EffectVisuals_ShrinkScale_Table_Symmetry_Range_Continuity()
        {
            Check.Equal(0.62f, EffectMotion.ShrinkMinScale, "min scale ~0.62");
            Check.Equal(1f, EffectMotion.ShrinkScale(0f), "scale at t01 0 = 1");
            Check.Equal(1f, EffectMotion.ShrinkScale(1f), "scale at t01 1 = 1");
            Check.Equal(1f, EffectMotion.ShrinkScale(-0.2f), "negative t01 = 1");
            Check.Equal(1f, EffectMotion.ShrinkScale(1.2f), "t01 > 1 = 1");
            Check.Equal(1f, EffectMotion.ShrinkScale(float.NaN), "NaN = 1");
            Check.Equal(1f, EffectMotion.ShrinkScale(float.PositiveInfinity), "infinite = 1");

            Check.Near(0.62f, EffectMotion.ShrinkScale(0.5f), 1e-6f, "t01 0.5 -> 0.62");
            Check.Near(0.81f, EffectMotion.ShrinkScale(0.25f), 1e-5f, "t01 0.25 -> 1 - 0.38 * 0.5 = 0.81");
            Check.Near(0.81f, EffectMotion.ShrinkScale(0.75f), 1e-5f, "t01 0.75 -> 0.81");
            Check.Near(1f - 0.38f * 0.0954915f, EffectMotion.ShrinkScale(0.1f), 1e-5f, "t01 0.1 -> 0.9637 (eased start)");

            float prev = 1f;
            for (int i = 0; i <= 1000; i++)
            {
                float t = i / 1000f;
                float s = EffectMotion.ShrinkScale(t);
                Check.True(s >= EffectMotion.ShrinkMinScale - 1e-6f && s <= 1f + 1e-6f, "scale in [0.62, 1] at " + t);
                Check.Near(s, EffectMotion.ShrinkScale(1f - t), 1e-5f, "symmetric around 0.5 at " + t);
                if (i > 0)
                {
                    Check.True(Math.Abs(s - prev) < 0.01f, "continuous at " + t);
                    if (t <= 0.5f) Check.True(s <= prev + 1e-6f, "easing down on [0, 0.5] at " + t);
                    else Check.True(s >= prev - 1e-6f, "easing back up on [0.5, 1] at " + t);
                }
                prev = s;
            }
            Check.True(EffectMotion.ShrinkScale(0.001f) < 1f && EffectMotion.ShrinkScale(0.001f) > 0.999f, "essentially 1 just after the start (sin^2 ease in)");
            Check.Near(1f - 0.38f * 0.0244717f, EffectMotion.ShrinkScale(0.05f), 1e-5f, "t01 0.05 -> 0.9907 (eased start)");
            Check.Equal(EffectMotion.ShrinkScale(0.37f), EffectMotion.ShrinkScale(0.37f), "deterministic");
        }

        private static void EffectVisuals_Explosive_Phase_CharacterScale_BurstScale_Table()
        {
            Check.True(EffectMotion.ExplosivePopAt > 0f && EffectMotion.ExplosivePopAt < EffectMotion.ExplosivePopEnd, "fuse < pop < end");
            Check.True(EffectMotion.ExplosivePopEnd < 1f, "an After window follows the pop");

            // phases (clamped t01; NaN -> 0 -> Fuse)
            Check.Equal(ExplosivePhase.Fuse, EffectMotion.ExplosivePhaseOf(-1f), "t01 -1 -> Fuse");
            Check.Equal(ExplosivePhase.Fuse, EffectMotion.ExplosivePhaseOf(0f), "t01 0 -> Fuse");
            Check.Equal(ExplosivePhase.Fuse, EffectMotion.ExplosivePhaseOf(0.35f), "t01 0.35 -> Fuse");
            Check.Equal(ExplosivePhase.Fuse, EffectMotion.ExplosivePhaseOf(0.6999f), "t01 0.6999 -> Fuse");
            Check.Equal(ExplosivePhase.Pop, EffectMotion.ExplosivePhaseOf(0.70f), "t01 0.70 -> Pop");
            Check.Equal(ExplosivePhase.Pop, EffectMotion.ExplosivePhaseOf(0.76f), "t01 0.76 -> Pop");
            Check.Equal(ExplosivePhase.Pop, EffectMotion.ExplosivePhaseOf(0.8199f), "t01 0.8199 -> Pop");
            Check.Equal(ExplosivePhase.After, EffectMotion.ExplosivePhaseOf(0.82f), "t01 0.82 -> After");
            Check.Equal(ExplosivePhase.After, EffectMotion.ExplosivePhaseOf(1f), "t01 1 -> After");
            Check.Equal(ExplosivePhase.After, EffectMotion.ExplosivePhaseOf(2f), "t01 > 1 clamps to After");
            Check.Equal(ExplosivePhase.Fuse, EffectMotion.ExplosivePhaseOf(float.NaN), "NaN -> Fuse");
            Check.Equal(0, (int)ExplosivePhase.Fuse, "ExplosivePhase.Fuse = 0");
            Check.Equal(1, (int)ExplosivePhase.Pop, "ExplosivePhase.Pop = 1");
            Check.Equal(2, (int)ExplosivePhase.After, "ExplosivePhase.After = 2");

            // character scale: fuse swell 1 -> 1.12, pop squash 0.86 -> 1, after 1
            Check.Equal(1f, EffectMotion.ExplosiveCharacterScale(-1f), "char scale t01 -1 = 1");
            Check.Equal(1f, EffectMotion.ExplosiveCharacterScale(0f), "char scale t01 0 = 1");
            Check.Near(1.06f, EffectMotion.ExplosiveCharacterScale(0.35f), 1e-5f, "halfway through the fuse: 1.06");
            Check.Near(1.12f, EffectMotion.ExplosiveCharacterScale(0.6999f), 1e-3f, "end of fuse swells to 1.12");
            Check.Near(0.86f, EffectMotion.ExplosiveCharacterScale(0.70f), 1e-6f, "pop start squashes to 0.86");
            Check.Near(0.93f, EffectMotion.ExplosiveCharacterScale(0.76f), 1e-5f, "mid pop: 0.93");
            Check.Near(1f, EffectMotion.ExplosiveCharacterScale(0.8199f), 1e-3f, "pop end springs back to 1");
            Check.Equal(1f, EffectMotion.ExplosiveCharacterScale(0.82f), "after: 1");
            Check.Equal(1f, EffectMotion.ExplosiveCharacterScale(1f), "end: 1");
            Check.Equal(1f, EffectMotion.ExplosiveCharacterScale(2f), "over: 1");
            Check.Equal(1f, EffectMotion.ExplosiveCharacterScale(float.NaN), "NaN: 1");
            float minChar = float.MaxValue, maxChar = float.MinValue;
            for (int i = 0; i <= 1000; i++)
            {
                float s = EffectMotion.ExplosiveCharacterScale(i / 1000f);
                if (s < minChar) minChar = s;
                if (s > maxChar) maxChar = s;
            }
            Check.True(minChar >= 0.86f - 1e-5f && maxChar <= 1.12f + 1e-5f, "char scale range [0.86, 1.12] (" + minChar + ".." + maxChar + ")");

            // burst scale: 0 outside the pop, 0.15 -> 2.20 ease-out inside
            Check.Equal(0f, EffectMotion.ExplosiveBurstScale(-1f), "burst t01 -1 = 0");
            Check.Equal(0f, EffectMotion.ExplosiveBurstScale(0f), "burst t01 0 = 0");
            Check.Equal(0f, EffectMotion.ExplosiveBurstScale(0.35f), "burst during fuse = 0");
            Check.Equal(0f, EffectMotion.ExplosiveBurstScale(0.6999f), "burst just before the pop = 0");
            Check.Near(0.15f, EffectMotion.ExplosiveBurstScale(0.70f), 1e-6f, "burst appears at 0.15");
            Check.Near(1.6875f, EffectMotion.ExplosiveBurstScale(0.76f), 1e-4f, "mid pop: 0.15 + 2.05 * 0.75 = 1.6875");
            Check.Near(2.20f, EffectMotion.ExplosiveBurstScale(0.8199f), 1e-3f, "burst grows to 2.20 at the pop end");
            Check.Equal(0f, EffectMotion.ExplosiveBurstScale(0.82f), "burst gone at 0.82");
            Check.Equal(0f, EffectMotion.ExplosiveBurstScale(0.9f), "burst gone after the pop");
            Check.Equal(0f, EffectMotion.ExplosiveBurstScale(1f), "burst gone at the end");
            Check.Equal(0f, EffectMotion.ExplosiveBurstScale(float.NaN), "burst NaN = 0");
            float prevBurst = 0f;
            for (int i = 0; i <= 1000; i++)
            {
                float t = i / 1000f;
                float b = EffectMotion.ExplosiveBurstScale(t);
                Check.True(b >= 0f && b <= EffectMotion.ExplosiveBurstMaxScale + 1e-5f, "burst in [0, 2.20] at " + t);
                if (t >= EffectMotion.ExplosivePopAt && t < EffectMotion.ExplosivePopEnd)
                {
                    Check.True(b > 0f, "burst visible inside the pop at " + t);
                    Check.True(b >= prevBurst - 1e-6f, "burst grows inside the pop at " + t);
                }
                else Check.Equal(0f, b, "burst hidden outside the pop at " + t);
                prevBurst = b;
            }
            Check.True(EffectMotion.ExplosiveBurstHeight > 0f, "burst floats at torso height");
            Check.True(EffectMotion.ExplosiveBurstEmission >= 1f, "burst emission strong enough to read");
        }

        private static void EffectVisuals_ExplosiveJitter_Bounds_And_ZeroOutsideFuse()
        {
            Check.True(EffectMotion.ExplosiveJitterMetres <= 0.05f, "jitter stays subtle (<= 0.05 m)");
            Check.Equal(0f, EffectMotion.ExplosiveJitter(0f, 10f), "jitter at elapsed 0 = 0");
            Check.Equal(0f, EffectMotion.ExplosiveJitter(-1f, 10f), "negative elapsed = 0");
            Check.Equal(0f, EffectMotion.ExplosiveJitter(7.0f, 10f), "jitter at the pop start (t01 0.70) = 0");
            Check.Equal(0f, EffectMotion.ExplosiveJitter(7.5f, 10f), "jitter during pop = 0");
            Check.Equal(0f, EffectMotion.ExplosiveJitter(10f, 10f), "jitter at duration = 0");
            Check.Equal(0f, EffectMotion.ExplosiveJitter(1f, 0f), "zero duration = 0");
            Check.Equal(0f, EffectMotion.ExplosiveJitter(1f, -5f), "negative duration = 0");
            Check.Equal(0f, EffectMotion.ExplosiveJitter(float.NaN, 10f), "NaN elapsed = 0");
            Check.Equal(0f, EffectMotion.ExplosiveJitter(1f, float.NaN), "NaN duration = 0");

            // fast deterministic tremble during the fuse, bounded by the amplitude, vanishing at both fuse ends
            float maxAbs = 0f;
            int nonZero = 0;
            for (int i = 0; i <= 700; i++)
            {
                float e = 7f * i / 700f; // 0 .. 0.70*10 s = the fuse of a 10 s effect
                float j = EffectMotion.ExplosiveJitter(e, 10f);
                float a = Math.Abs(j);
                if (a > maxAbs) maxAbs = a;
                if (a > 0.001f) nonZero++;
                Check.True(a <= EffectMotion.ExplosiveJitterMetres + 1e-6f, "jitter within amplitude at " + e);
            }
            Check.True(maxAbs > 0.015f, "jitter actually trembles during the fuse (max " + maxAbs + ")");
            Check.True(nonZero > 300, "jitter oscillates across the fuse (" + nonZero + " samples above 1 mm)");
            Check.True(Math.Abs(EffectMotion.ExplosiveJitter(0.0001f, 10f)) < 0.0005f, "jitter fades in at the fuse start");
            Check.True(Math.Abs(EffectMotion.ExplosiveJitter(6.999f, 10f)) < 0.001f, "jitter fades out at the fuse end");
            Check.Equal(EffectMotion.ExplosiveJitter(1.23f, 10f), EffectMotion.ExplosiveJitter(1.23f, 10f), "deterministic");
            Check.True(Math.Abs(EffectMotion.ExplosiveJitter(0.2f, 10f)) > 0.0005f, "non-zero sample at 0.2 s");
        }

        private static void EffectVisuals_LegacyHop_And_Progress_Unchanged()
        {
            // existing curve untouched (other harnesses pin the same values)
            Check.Near(0f, EffectMotion.Hop(0f, 1f), 1e-6f, "Hop(0) = 0");
            Check.Near(0f, EffectMotion.Hop(1f, 1f), 1e-6f, "Hop(1) = 0");
            Check.Near(1f, EffectMotion.Hop(0.5f, 1f), 1e-6f, "Hop(0.5) = peak");
            Check.Near(0.6f, EffectMotion.Hop(0.5f, 0.6f), 1e-6f, "Hop scales with hopHeight");
            Check.Near(0f, EffectMotion.Progress(0f, 2f), 1e-6f, "Progress start");
            Check.Near(0.5f, EffectMotion.Progress(1f, 2f), 1e-6f, "Progress mid");
            Check.Near(1f, EffectMotion.Progress(2f, 2f), 1e-6f, "Progress end");
            Check.Near(1f, EffectMotion.Progress(0f, 0f), 1e-6f, "Progress zero duration = 1");
        }
    }
}
