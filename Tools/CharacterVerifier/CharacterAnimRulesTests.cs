// Alive-NPC pass: pure CharacterAnimRules checks (idle breathing, damping, yaw wrap, look-at clamp/gate,
// gesture parse + envelopes). Engine-free apart from Vector3 inputs from the harness stubs.
using System;
using Underlord.Gameplay.Characters;
using UnityEngine;

namespace Underlord.CharacterVerifier
{
    public sealed class CharacterAnimRulesTests
    {
        private static float Rad(float deg) { return deg * Mathf.Deg2Rad; }

        // ------------------------------------------------------------------ phase / breathing

        [Test]
        private void Rules_PhaseFor_Deterministic_InRange_AndVaries()
        {
            float a = CharacterAnimRules.PhaseFor(7, (int)CharacterArchetype.Customer, "Mick");
            float b = CharacterAnimRules.PhaseFor(7, (int)CharacterArchetype.Customer, "Mick");
            Check.Equal(a, b, "PhaseFor deterministic");
            Check.InRange(a, 0f, 2f * Mathf.PI, "PhaseFor in [0, 2pi)");
            Check.NotEqual(a, CharacterAnimRules.PhaseFor(8, (int)CharacterArchetype.Customer, "Mick"), "seed changes the phase");
            Check.NotEqual(a, CharacterAnimRules.PhaseFor(7, (int)CharacterArchetype.Cop, "Mick"), "archetype changes the phase");
            Check.NotEqual(a, CharacterAnimRules.PhaseFor(7, (int)CharacterArchetype.Customer, "June"), "label changes the phase");
            Check.NotEqual(a, CharacterAnimRules.PhaseFor(7), "seed-only overload differs from a labelled one");

            // a crowd is not in sync: 200 seeds spread across the circle
            int buckets = 8;
            int[] count = new int[buckets];
            for (int seed = 0; seed < 200; seed++)
            {
                float p = CharacterAnimRules.PhaseFor(seed);
                Check.InRange(p, 0f, 2f * Mathf.PI, "PhaseFor(" + seed + ") in range");
                count[(int)(p / (2f * Mathf.PI) * buckets) % buckets]++;
            }
            for (int i = 0; i < buckets; i++) Check.True(count[i] > 10, "phase bucket " + i + " populated: " + count[i]);
            Console.WriteLine("  phase[0]=" + CharacterAnimRules.PhaseFor(0).ToString("0.0000") + " phase[Customer,7,Mick]=" + a.ToString("0.0000"));
        }

        [Test]
        private void Rules_BreathOffset_AmplitudeFrequencyPhase()
        {
            Check.InRange(CharacterAnimRules.BreathHz, 0.22f, 0.28f, "breath frequency 0.22-0.28 Hz");
            Check.InRange(CharacterAnimRules.BreathOmega, 2f * Mathf.PI * 0.22f, 2f * Mathf.PI * 0.28f, "omega = 2*pi*f");
            Check.InRange(CharacterAnimRules.ChestBreathMeters, 0.008f, 0.012f, "chest breath amplitude 0.8-1.2 cm");
            Check.InRange(CharacterAnimRules.HeadBobMeters, 0.0035f, 0.0045f, "head bob amplitude ~0.4 cm");
            Check.True(CharacterAnimRules.LimbedChestBreathMeters <= 0.006f + 1e-6f, "limb-rig chest breath stays inside the walk animator's 0.006 m idle budget");

            float amp = 0.01f;
            Check.Equal(0f, CharacterAnimRules.BreathOffset(0f, 0f, amp), "t=0, phase 0 -> 0");
            Check.InRange(CharacterAnimRules.BreathOffset(0f, 1.0f, amp), amp * 0.8414f - 1e-4f, amp * 0.8415f + 1e-4f, "t=0 -> amp*sin(phase)");
            Check.InRange(CharacterAnimRules.BreathOffset(1f, 0f, amp), amp - 1e-5f, amp + 1e-5f, "quarter cycle (1 s at 0.25 Hz) -> +amp");
            Check.InRange(CharacterAnimRules.BreathOffset(3f, 0f, amp), -amp - 1e-5f, -amp + 1e-5f, "three quarters (3 s) -> -amp");
            Check.InRange(CharacterAnimRules.BreathOffset(2f, 0f, amp), -1e-5f, 1e-5f, "half cycle (2 s) -> 0");
            float peak = 0f;
            for (int i = 0; i < 400; i++)
            {
                float v = CharacterAnimRules.BreathOffset(i * 0.05f, 0.3f, amp);
                if (Math.Abs(v) > peak) peak = Math.Abs(v);
            }
            Check.InRange(peak, amp * 0.995f, amp + 1e-6f, "peaks at +-amplitude");
            Check.Equal(0f, CharacterAnimRules.BreathOffset(1f, 0f, 0f), "zero amplitude -> 0");
            Check.Equal(0f, CharacterAnimRules.BreathOffset(1f, 0f, -1f), "negative amplitude -> 0");
            Check.Equal(0f, CharacterAnimRules.BreathOffset(float.NaN, 0f, amp), "NaN t -> 0");
            Check.Equal(0f, CharacterAnimRules.BreathOffset(1f, float.PositiveInfinity, amp), "infinite phase -> 0");
        }

        // ------------------------------------------------------------------ damping / yaw

        [Test]
        private void Rules_Damp_And_MoveTowards()
        {
            Check.Equal(0f, CharacterAnimRules.Damp(0f, 10f, 10f, 0f), "dt 0 -> unchanged");
            Check.Equal(2f, CharacterAnimRules.Damp(2f, 10f, 0f, 0.5f), "lambda 0 -> unchanged");
            Check.Equal(2f, CharacterAnimRules.Damp(2f, 10f, 10f, -1f), "negative dt -> unchanged");
            float one = CharacterAnimRules.Damp(0f, 10f, 10f, 0.1f);
            Check.InRange(one, 6.31f, 6.33f, "Damp 0->10, lambda 10, dt 0.1 = 10*(1-e^-1)");
            float prev = 0f;
            for (int i = 0; i < 200; i++)
            {
                float v = CharacterAnimRules.Damp(prev, 10f, 10f, 0.1f);
                Check.True(v >= prev, "monotonic toward target");
                Check.True(v <= 10f, "never overshoots");
                prev = v;
            }
            Check.InRange(prev, 9.999f, 10f, "converges to the target");
            // frame-rate independence: 10 x 0.01 s ~= 1 x 0.1 s
            float stepwise = 0f;
            for (int i = 0; i < 10; i++) stepwise = CharacterAnimRules.Damp(stepwise, 10f, 10f, 0.01f);
            Check.InRange(stepwise, one - 0.05f, one + 0.05f, "Damp is frame-rate independent");
            Check.Equal(5f, CharacterAnimRules.Damp(5f, float.NaN, 10f, 0.1f), "NaN target -> current");

            Check.Equal(3f, CharacterAnimRules.MoveTowards(0f, 10f, 3f), "MoveTowards steps by maxDelta");
            Check.Equal(-3f, CharacterAnimRules.MoveTowards(0f, -10f, 3f), "MoveTowards negative direction");
            Check.Equal(1.5f, CharacterAnimRules.MoveTowards(1.5f, 1.5f, 3f), "at target");
            Check.Equal(10f, CharacterAnimRules.MoveTowards(9f, 10f, 3f), "never overshoots");
            Check.Equal(2f, CharacterAnimRules.MoveTowards(2f, 10f, 0f), "zero maxDelta -> unchanged");
            Check.Equal(0f, CharacterAnimRules.Smooth01(-1f), "Smooth01 clamps low");
            Check.Equal(1f, CharacterAnimRules.Smooth01(2f), "Smooth01 clamps high");
            Check.Equal(0.5f, CharacterAnimRules.Smooth01(0.5f), "Smooth01(0.5)=0.5");
        }

        [Test]
        private void Rules_YawWrap_ShortestArc_TurnStep()
        {
            Check.Equal(180f, CharacterAnimRules.NormalizeYaw(180f), "180 stays 180");
            Check.Equal(-170f, CharacterAnimRules.NormalizeYaw(190f), "190 -> -170");
            Check.Equal(170f, CharacterAnimRules.NormalizeYaw(-190f), "-190 -> 170");
            Check.Equal(0f, CharacterAnimRules.NormalizeYaw(360f), "360 -> 0");
            Check.Equal(0f, CharacterAnimRules.NormalizeYaw(float.NaN), "NaN -> 0");
            Check.Equal(20f, CharacterAnimRules.DeltaYaw(170f, -170f), "shortest arc 170 -> -170 is +20 (across 180)");
            Check.Equal(-20f, CharacterAnimRules.DeltaYaw(-170f, 170f), "shortest arc -170 -> 170 is -20");
            Check.Equal(-90f, CharacterAnimRules.DeltaYaw(10f, -80f), "plain arc");

            // 170 -> -170 must turn the short way (+20 through 180), speed limited to 10 deg/s
            float y = CharacterAnimRules.TurnStep(170f, -170f, 10f, 1f);
            Check.InRange(Mathf.Abs(y), 179.9f, 180.01f, "TurnStep(170 -> -170, 10 deg) wraps through 180: " + y);
            float y2 = CharacterAnimRules.TurnStep(170f, -170f, 60f, 1f);
            Check.InRange(CharacterAnimRules.DeltaYaw(y2, -170f), -1e-3f, 1e-3f, "large step lands exactly on the target (-170, wrapped from 190)");
            Check.InRange(CharacterAnimRules.DeltaYaw(170f, y2), 19.9f, 20.1f, "turned +20 (short way), not -340");
            Check.Equal(0f, CharacterAnimRules.DeltaYaw(25f, CharacterAnimRules.TurnStep(25f, 80f, 0f, 0.1f)), "zero speed -> no turn");
            Check.InRange(CharacterAnimRules.DeltaYaw(0f, CharacterAnimRules.TurnStep(0f, 50f, 100f, 0.1f)), 9.99f, 10.01f, "10 deg in 0.1 s at 100 deg/s");
        }

        // ------------------------------------------------------------------ look-at

        [Test]
        private void Rules_LookAtAngles_ClampsYawPitch_AndWrap()
        {
            Vector3 eye = new Vector3(0f, 1.5f, 0f);
            float yaw, pitch;
            // target straight ahead at eye height -> 0, 0
            CharacterAnimRules.LookAtAngles(eye, new Vector3(0f, 1.5f, 3f), 0f, 55f, 18f, out yaw, out pitch);
            Check.InRange(yaw, -1e-3f, 1e-3f, "ahead yaw 0");
            Check.InRange(pitch, -1e-3f, 1e-3f, "level pitch 0");

            // target to the right (+X) at 30 deg -> yaw +30, within caps
            CharacterAnimRules.LookAtAngles(eye, new Vector3((float)Math.Tan(Rad(30f)) * 2f, 1.5f, 2f), 0f, 55f, 18f, out yaw, out pitch);
            Check.InRange(yaw, 29.9f, 30.1f, "right target -> +yaw (clockwise from above)");
            Check.InRange(pitch, -0.01f, 0.01f, "level target -> pitch 0");

            // far right -> clamped to +55
            CharacterAnimRules.LookAtAngles(eye, new Vector3(10f, 1.5f, 0.5f), 0f, 55f, 18f, out yaw, out pitch);
            Check.Equal(55f, yaw, "yaw clamped to +maxYaw");
            // far left -> clamped to -55
            CharacterAnimRules.LookAtAngles(eye, new Vector3(-10f, 1.5f, 0.5f), 0f, 55f, 18f, out yaw, out pitch);
            Check.Equal(-55f, yaw, "yaw clamped to -maxYaw");

            // target above -> negative pitch (look up), clamped to -18
            CharacterAnimRules.LookAtAngles(eye, new Vector3(0f, 1.8f, 2f), 0f, 55f, 18f, out yaw, out pitch);
            Check.InRange(pitch, -8.7f, -8.3f, "slightly raised target -> look up (negative Euler X)");
            CharacterAnimRules.LookAtAngles(eye, new Vector3(0f, 5f, 1f), 0f, 55f, 18f, out yaw, out pitch);
            Check.Equal(-18f, pitch, "pitch clamped to -maxPitch (up)");
            // target below -> positive pitch, clamped to +18
            CharacterAnimRules.LookAtAngles(eye, new Vector3(0f, -1f, 2f), 0f, 55f, 18f, out yaw, out pitch);
            Check.Equal(18f, pitch, "pitch clamped to +maxPitch (down)");

            // body yaw 90 (facing +X): target straight ahead (+X) -> yaw offset 0
            CharacterAnimRules.LookAtAngles(eye, new Vector3(3f, 1.5f, 0f), 90f, 55f, 18f, out yaw, out pitch);
            Check.InRange(yaw, -1e-3f, 1e-3f, "target along the body facing -> 0 offset");
            // body yaw 170, target at -170 (across the wrap): offset +20 not -340
            float tx = (float)Math.Sin(Rad(-170f)) * 3f, tz = (float)Math.Cos(Rad(-170f)) * 3f;
            CharacterAnimRules.LookAtAngles(eye, new Vector3(tx, 1.5f, tz), 170f, 55f, 18f, out yaw, out pitch);
            Check.InRange(yaw, 19.9f, 20.1f, "shortest-arc yaw across the +-180 wrap");

            // degenerate inputs
            CharacterAnimRules.LookAtAngles(eye, eye, 0f, 55f, 18f, out yaw, out pitch);
            Check.Equal(0f, yaw, "coincident -> yaw 0");
            Check.Equal(0f, pitch, "coincident -> pitch 0");
            CharacterAnimRules.LookAtAngles(eye, new Vector3(float.NaN, 1.5f, 2f), 0f, 55f, 18f, out yaw, out pitch);
            Check.Equal(0f, yaw, "NaN target -> 0");
            Check.Equal(0f, pitch, "NaN target -> 0");
        }

        [Test]
        private void Rules_LookAtGate_RangeAndFrontHemisphere()
        {
            Vector3 eye = new Vector3(0f, 1.5f, 0f);
            float range = CharacterAnimRules.LookRangeMeters;
            float front = CharacterAnimRules.LookFrontHalfAngleDeg;
            Check.Equal(1f, CharacterAnimRules.LookAtGate(eye, new Vector3(0f, 1.5f, 2f), 0f, range, front), "2 m ahead -> full weight");
            Check.Equal(1f, CharacterAnimRules.LookAtGate(eye, new Vector3(0f, 1.5f, range * 0.75f), 0f, range, front), "inside 80% range -> full");
            float far = CharacterAnimRules.LookAtGate(eye, new Vector3(0f, 1.5f, range * 0.9f), 0f, range, front);
            Check.InRange(far, 0.05f, 0.95f, "between 80% and 100% range -> fading");
            Check.Equal(0f, CharacterAnimRules.LookAtGate(eye, new Vector3(0f, 1.5f, range + 0.5f), 0f, range, front), "beyond range -> 0");
            Check.Equal(0f, CharacterAnimRules.LookAtGate(eye, new Vector3(0f, 1.5f, -2f), 0f, range, front), "directly behind -> 0");
            float side = CharacterAnimRules.LookAtGate(eye, new Vector3(2f, 1.5f, 0f), 0f, range, front);
            Check.InRange(side, 0.05f, 0.95f, "90 deg to the side: inside the 95 deg half-angle, past the 65% full zone -> fading");
            float frontEdge = CharacterAnimRules.LookAtGate(eye, new Vector3((float)Math.Sin(Rad(front - 20f)) * 2f, 1.5f, (float)Math.Cos(Rad(front - 20f)) * 2f), 0f, range, front);
            Check.InRange(frontEdge, 0f, 0.99f, "within the front fade band");
            float behindEdge = CharacterAnimRules.LookAtGate(eye, new Vector3((float)Math.Sin(Rad(front + 5f)) * 2f, 1.5f, (float)Math.Cos(Rad(front + 5f)) * 2f), 0f, range, front);
            Check.Equal(0f, behindEdge, "past the front half-angle -> 0 (behind)");
            // facing +X (yaw 90): target +X is ahead
            Check.Equal(1f, CharacterAnimRules.LookAtGate(eye, new Vector3(2f, 1.5f, 0f), 90f, range, front), "gate follows the body facing yaw");
            float sideOld = CharacterAnimRules.LookAtGate(eye, new Vector3(0f, 1.5f, 2f), 90f, range, front);
            Check.InRange(sideOld, 0f, 0.5f, "target 90 deg off a +X facing: in the 95 deg half-angle fade band (weak)");
            Check.Equal(0f, CharacterAnimRules.LookAtGate(eye, new Vector3(-2f, 1.5f, 0f), 90f, range, front), "target directly behind a +X facing -> 0");
            Check.Equal(0f, CharacterAnimRules.LookAtGate(eye, new Vector3(0f, 1.5f, -2f), 0f, 0f, front), "zero range -> 0");
            Check.Equal(0f, CharacterAnimRules.LookAtGate(eye, eye, 0f, range, front), "coincident -> 0");
        }

        // ------------------------------------------------------------------ gestures

        [Test]
        private void Rules_GestureParse_Names_Durations()
        {
            CharacterGesture g;
            Check.True(CharacterAnimRules.TryParseGesture("sale", out g) && g == CharacterGesture.Sale, "parse sale");
            Check.True(CharacterAnimRules.TryParseGesture("TALK", out g) && g == CharacterGesture.Talk, "parse TALK (case-insensitive)");
            Check.True(CharacterAnimRules.TryParseGesture(" nod ", out g) == false, "whitespace is not trimmed (strict names)");
            Check.True(CharacterAnimRules.TryParseGesture("Nod", out g) && g == CharacterGesture.Nod, "parse Nod");
            Check.True(CharacterAnimRules.TryParseGesture("wave", out g) && g == CharacterGesture.Wave, "parse wave");
            Check.False(CharacterAnimRules.TryParseGesture("", out g), "empty not parsed");
            Check.False(CharacterAnimRules.TryParseGesture(null, out g), "null not parsed");
            Check.False(CharacterAnimRules.TryParseGesture("dance", out g), "unknown not parsed");
            Check.False(CharacterAnimRules.TryParseGesture("none", out g), "none not parsed");
            Check.Equal(CharacterGesture.None, g, "failed parse -> None");

            Check.Equal("sale", CharacterAnimRules.GestureName(CharacterGesture.Sale), "name sale");
            Check.Equal("talk", CharacterAnimRules.GestureName(CharacterGesture.Talk), "name talk");
            Check.Equal("nod", CharacterAnimRules.GestureName(CharacterGesture.Nod), "name nod");
            Check.Equal("wave", CharacterAnimRules.GestureName(CharacterGesture.Wave), "name wave");
            Check.Equal(string.Empty, CharacterAnimRules.GestureName(CharacterGesture.None), "name none");
            Check.True(ReferenceEquals(CharacterAnimRules.GestureName(CharacterGesture.Sale), CharacterAnimRules.GestureName(CharacterGesture.Sale)), "names are interned literals (no allocation)");
            Check.InRange(CharacterAnimRules.GestureDuration(CharacterGesture.Sale), 0.6f, 1.0f, "sale duration 0.6-1.0 s");
            Check.InRange(CharacterAnimRules.GestureDuration(CharacterGesture.Talk), 0.6f, 1.0f, "talk duration 0.6-1.0 s");
            Check.InRange(CharacterAnimRules.GestureDuration(CharacterGesture.Nod), 0.5f, 1.0f, "nod duration 0.5-1.0 s");
            Check.InRange(CharacterAnimRules.GestureDuration(CharacterGesture.Wave), 0.6f, 1.0f, "wave duration 0.6-1.0 s");
            Check.Equal(0f, CharacterAnimRules.GestureDuration(CharacterGesture.None), "none duration 0");
        }

        [Test]
        private void Rules_GesturePose_EnvelopesBoundsAndCharacter()
        {
            CharacterGesture[] kinds = { CharacterGesture.Sale, CharacterGesture.Talk, CharacterGesture.Nod, CharacterGesture.Wave };
            float[] maxRaiseR = new float[4];
            float[] maxNod = new float[4];
            float[] maxRaiseL = new float[4];
            for (int k = 0; k < kinds.Length; k++)
            {
                GestureSample start = CharacterAnimRules.GesturePose(kinds[k], 0f);
                GestureSample end = CharacterAnimRules.GesturePose(kinds[k], 1f);
                Check.Equal(0f, start.Weight, kinds[k] + ": weight 0 at t01=0");
                Check.Equal(0f, end.Weight, kinds[k] + ": weight 0 at t01=1 (blends back into idle)");
                Check.Equal(0f, start.RightArmRaiseDeg, kinds[k] + ": no arm raise at t01=0");
                Check.Equal(0f, end.RightArmRaiseDeg, kinds[k] + ": arm lowered at t01=1");
                Check.InRange(end.HeadNodDeg, -1e-3f, 1e-3f, kinds[k] + ": head neutral at t01=1");
                GestureSample mid = CharacterAnimRules.GesturePose(kinds[k], 0.5f);
                Check.True(mid.Weight > 0.9f, kinds[k] + ": full weight mid-cycle: " + mid.Weight);
                for (int i = 0; i <= 100; i++)
                {
                    float t = i / 100f;
                    GestureSample a = CharacterAnimRules.GesturePose(kinds[k], t);
                    GestureSample b = CharacterAnimRules.GesturePose(kinds[k], t);
                    Check.Equal(a.Weight, b.Weight, "GesturePose deterministic (weight)");
                    Check.Equal(a.RightArmRaiseDeg, b.RightArmRaiseDeg, "GesturePose deterministic (arm)");
                    Check.InRange(a.Weight, 0f, 1f, kinds[k] + ": weight in 0..1");
                    Check.InRange(a.RightArmRaiseDeg, 0f, 82f, kinds[k] + ": right arm raise within limits");
                    Check.InRange(a.LeftArmRaiseDeg, 0f, 82f, kinds[k] + ": left arm raise within limits");
                    Check.InRange(a.RightArmSpreadDeg, 0f, 25f, kinds[k] + ": spread within limits");
                    Check.InRange(Mathf.Abs(a.RightArmRollDeg), 0f, 17f, kinds[k] + ": roll within limits");
                    Check.InRange(Mathf.Abs(a.HeadNodDeg), 0f, 16f, kinds[k] + ": head nod within limits");
                    Check.InRange(Mathf.Abs(a.HeadTiltDeg), 0f, 8f, kinds[k] + ": head tilt within limits");
                    Check.InRange(Mathf.Abs(a.HeadYawDeg), 0f, 8f, kinds[k] + ": head yaw within limits");
                    Check.InRange(a.TorsoLeanDeg, -1f, 6f, kinds[k] + ": torso lean within limits");
                    Check.InRange(Mathf.Abs(a.TorsoYawDeg), 0f, 6f, kinds[k] + ": torso yaw within limits");
                    Check.Equal(0f, a.LiftMeters, kinds[k] + ": no body lift");
                    if (a.RightArmRaiseDeg > maxRaiseR[k]) maxRaiseR[k] = a.RightArmRaiseDeg;
                    if (a.LeftArmRaiseDeg > maxRaiseL[k]) maxRaiseL[k] = a.LeftArmRaiseDeg;
                    if (Mathf.Abs(a.HeadNodDeg) > maxNod[k]) maxNod[k] = Mathf.Abs(a.HeadNodDeg);
                }
            }
            // sale: right-hand offer + nod, left arm quiet
            Check.InRange(maxRaiseR[0], 50f, 60f, "sale right arm raise peak ~58 deg");
            Check.Equal(0f, maxRaiseL[0], "sale leaves the left arm alone");
            Check.InRange(maxNod[0], 9f, 10.1f, "sale nods ~10 deg");
            // talk: both arms + head bob
            Check.InRange(maxRaiseR[1], 12f, 20f, "talk right arm emphasis");
            Check.InRange(maxRaiseL[1], 8f, 14f, "talk left arm emphasis");
            Check.InRange(maxNod[1], 4f, 6.1f, "talk head bob");
            // nod: head only
            Check.Equal(0f, maxRaiseR[2], "nod has no arm raise");
            Check.Equal(0f, maxRaiseL[2], "nod has no left arm raise");
            Check.InRange(maxNod[2], 14f, 15.1f, "nod ~15 deg");
            // wave: high right arm, left quiet
            Check.InRange(maxRaiseR[3], 76f, 81f, "wave right arm raised high");
            Check.Equal(0f, maxRaiseL[3], "wave leaves the left arm alone");

            GestureSample none = CharacterAnimRules.GesturePose("unknown", 0.5f);
            Check.Equal(0f, none.Weight, "unknown gesture -> zero pose");
            Check.Equal(0f, none.RightArmRaiseDeg, "unknown gesture -> zero arm");
            GestureSample byString = CharacterAnimRules.GesturePose("wave", 0.5f);
            Check.Equal(CharacterAnimRules.GesturePose(CharacterGesture.Wave, 0.5f).RightArmRaiseDeg, byString.RightArmRaiseDeg, "string overload == enum overload");
            Check.Equal(CharacterAnimRules.GesturePose(CharacterGesture.Sale, -3f).Weight, CharacterAnimRules.GesturePose(CharacterGesture.Sale, 0f).Weight, "t01 clamped low");
            Check.Equal(CharacterAnimRules.GesturePose(CharacterGesture.Sale, 7f).Weight, CharacterAnimRules.GesturePose(CharacterGesture.Sale, 1f).Weight, "t01 clamped high");

            // Edge envelope
            Check.Equal(0f, CharacterAnimRules.Edge(0f, 0.2f, 0.2f), "Edge 0");
            Check.Equal(0f, CharacterAnimRules.Edge(1f, 0.2f, 0.2f), "Edge 1");
            Check.Equal(1f, CharacterAnimRules.Edge(0.5f, 0.2f, 0.2f), "Edge mid");
            Check.Equal(1f, CharacterAnimRules.Edge(0.5f, 0f, 0f), "Edge without ramps");
        }
    }
}
