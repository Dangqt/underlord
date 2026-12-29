// T-077: CharacterWalkAnimator (procedural walk cycle on the limb-split FBX models). Pure Step()
// checks plus LateUpdate speed sourcing (NavMeshAgent velocity vs position delta) against the
// hand-written stubs in UnityStubs.cs. Real FBX limb hierarchy / visual look is Unity-verified.
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using Underlord.Gameplay.Characters;

namespace Underlord.CharacterVerifier
{
    public class WalkAnimatorTests
    {
        private static readonly MethodInfo LateUpdateMethod =
            typeof(CharacterWalkAnimator).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

        // ---------------------------------------------------------------------------------------------
        //  helpers
        // ---------------------------------------------------------------------------------------------

        private static void Near(float actual, float expected, float tolerance, string what)
        {
            if (float.IsNaN(actual) || Math.Abs(actual - expected) > tolerance)
            {
                throw new CheckFailedException(what + " (expected " + expected.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture)
                    + " ± " + tolerance.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture)
                    + ", got " + actual.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture) + ")");
            }
        }

        private static void AngleNear(Quaternion actual, Quaternion expected, float maxDegrees, string what)
        {
            float angle = Quaternion.Angle(actual, expected);
            if (angle > maxDegrees)
            {
                throw new CheckFailedException(what + " (rotations differ by " + angle.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + " deg, allowed " + maxDegrees + ")");
            }
        }

        private static void AngleAtLeast(Quaternion actual, Quaternion other, float minDegrees, string what)
        {
            float angle = Quaternion.Angle(actual, other);
            if (angle < minDegrees)
            {
                throw new CheckFailedException(what + " (rotations differ by only " + angle.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + " deg, expected at least " + minDegrees + ")");
            }
        }

        private static void NearVec(Vector3 actual, Vector3 expected, float tolerance, string what)
        {
            Near(actual.x, expected.x, tolerance, what + " x");
            Near(actual.y, expected.y, tolerance, what + " y");
            Near(actual.z, expected.z, tolerance, what + " z");
        }

        private static Transform AddChild(Transform parent, string name, Vector3 localPosition, Quaternion localRotation)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            return go.transform;
        }

        private sealed class Rig
        {
            public GameObject character;
            public CharacterWalkAnimator animator;
            public Transform model;   // "Model" wrapper = modelRoot passed to Configure
            public Transform fbxRoot; // "<Key>" under Model
            public Transform legL, legR, armL, armR;
        }

        /// <summary>
        /// Character root + CharacterWalkAnimator + "Model" wrapper + "Darlene"-style FBX root; adds
        /// LegL/LegR (and ArmL/ArmR when <paramref name="arms"/>) at identity rest rotation.
        /// </summary>
        private static Rig MakeRig(bool legs = true, bool arms = true, bool configure = true)
        {
            Rig rig = new Rig();
            rig.character = new GameObject("Walker");
            rig.animator = rig.character.AddComponent<CharacterWalkAnimator>();
            rig.model = new GameObject("Model").transform;
            rig.model.SetParent(rig.character.transform, false);
            rig.fbxRoot = AddChild(rig.model, "Darlene", Vector3.zero, Quaternion.identity);
            AddChild(rig.fbxRoot, "Head", new Vector3(0f, 1.40f, 0f), Quaternion.identity);
            if (legs)
            {
                rig.legL = AddChild(rig.fbxRoot, "LegL", new Vector3(-0.082f, 0.891f, 0.006f), Quaternion.identity);
                rig.legR = AddChild(rig.fbxRoot, "LegR", new Vector3(0.082f, 0.891f, 0.006f), Quaternion.identity);
            }
            if (arms)
            {
                rig.armL = AddChild(rig.fbxRoot, "ArmL", new Vector3(-0.160f, 1.333f, 0f), Quaternion.identity);
                rig.armR = AddChild(rig.fbxRoot, "ArmR", new Vector3(0.160f, 1.333f, 0f), Quaternion.identity);
            }
            if (configure) rig.animator.Configure(rig.model);
            return rig;
        }

        private static void InvokeLateUpdate(CharacterWalkAnimator animator)
        {
            LateUpdateMethod.Invoke(animator, null);
        }

        // ---------------------------------------------------------------------------------------------
        //  Configure
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Configure_FindsLimbs_CaseInsensitive_ReportsNamesAndCounts()
        {
            // full rig: 4 limbs
            Rig full = MakeRig(true, true, false);
            Check.False(full.animator.HasLimbs, "not configured yet -> HasLimbs false");
            Check.True(CharacterWalkAnimator.HasLimbChildren(full.model), "HasLimbChildren(Model) true for a limbed model");
            full.animator.Configure(full.model);
            Check.True(full.animator.HasLimbs, "HasLimbs with legs");
            Check.Equal(4, full.animator.LimbCount, "LimbCount (LegL,LegR,ArmL,ArmR)");
            Check.Equal("LegL,LegR,ArmL,ArmR", full.animator.LimbNames, "LimbNames");
            Check.True(ReferenceEquals(full.animator.ModelRoot, full.model), "ModelRoot = the configured Model wrapper");

            // legs only (Darlene): 2 limbs, no arms
            Rig darlene = MakeRig(true, false, true);
            Check.True(darlene.animator.HasLimbs, "HasLimbs with legs only");
            Check.Equal(2, darlene.animator.LimbCount, "LimbCount legs only");
            Check.Equal("LegL,LegR", darlene.animator.LimbNames, "LimbNames legs only");
            Check.False(CharacterWalkAnimator.HasLimbChildren(CharacterWalkAnimator.FindDeep(darlene.model, "LegL")), "a limb transform has no limb children itself");
            darlene.animator.Step(0.05f, 1.3f);
            Check.True(AngleNearValue(darlene.legL.localRotation, Quaternion.identity) > 0.5f, "legs-only rig still swings the legs");

            // case-insensitive child names (lower / upper / mixed)
            Rig mixed = new Rig();
            mixed.character = new GameObject("Mixed");
            mixed.animator = mixed.character.AddComponent<CharacterWalkAnimator>();
            mixed.model = new GameObject("Model").transform;
            mixed.model.SetParent(mixed.character.transform, false);
            Transform root = AddChild(mixed.model, "FBX", Vector3.zero, Quaternion.identity);
            Transform l1 = AddChild(root, "legl", new Vector3(-0.1f, 0.9f, 0f), Quaternion.identity);
            Transform l2 = AddChild(root, "LEGR", new Vector3(0.1f, 0.9f, 0f), Quaternion.identity);
            Transform a1 = AddChild(root, "arml", new Vector3(-0.2f, 1.3f, 0f), Quaternion.identity);
            Transform a2 = AddChild(root, "ArMr", new Vector3(0.2f, 1.3f, 0f), Quaternion.identity);
            mixed.animator.Configure(mixed.model);
            Check.True(mixed.animator.HasLimbs, "case-insensitive limb lookup");
            Check.Equal(4, mixed.animator.LimbCount, "case-insensitive LimbCount");
            Check.Equal("LegL,LegR,ArmL,ArmR", mixed.animator.LimbNames, "canonical LimbNames");
            mixed.animator.Step(0.05f, 1.3f);
            Check.True(AngleNearValue(l1.localRotation, Quaternion.identity) > 0.5f, "lower-case legl swings");
            Check.True(AngleNearValue(l2.localRotation, Quaternion.identity) > 0.5f, "upper-case LEGR swings");
            Check.True(AngleNearValue(a1.localRotation, Quaternion.identity) > 0.5f, "lower-case arml swings");
            Check.True(AngleNearValue(a2.localRotation, Quaternion.identity) > 0.5f, "mixed-case ArMr swings");

            // no limbs (Player / Randy / Shopkeeper style: root + Head only)
            Rig none = MakeRig(false, false, true);
            Check.False(none.animator.HasLimbs, "no limb children -> HasLimbs false");
            Check.Equal(0, none.animator.LimbCount, "LimbCount 0");
            Check.Equal(string.Empty, none.animator.LimbNames, "LimbNames empty");
            Check.False(CharacterWalkAnimator.HasLimbChildren(none.model), "HasLimbChildren false without limbs");

            // arms without legs: limbs are counted, but HasLimbs needs at least one leg
            Rig armsOnly = MakeRig(false, true, true);
            Check.False(armsOnly.animator.HasLimbs, "arms without legs -> HasLimbs false");
            Check.Equal(2, armsOnly.animator.LimbCount, "arms-only LimbCount");

            // null / disconnected
            none.animator.Configure(null);
            Check.False(none.animator.HasLimbs, "Configure(null) detaches");
            Check.Equal(null, none.animator.ModelRoot, "ModelRoot null after Configure(null)");
            Check.False(CharacterWalkAnimator.HasLimbChildren(null), "HasLimbChildren(null) false");
            Check.Equal(null, CharacterWalkAnimator.FindDeep(null, "LegL"), "FindDeep(null) null");

            // name predicates
            Check.True(CharacterWalkAnimator.IsLimbName("LegL"), "IsLimbName LegL");
            Check.True(CharacterWalkAnimator.IsLimbName("armr"), "IsLimbName armr (case-insensitive)");
            Check.False(CharacterWalkAnimator.IsLimbName("Head"), "IsLimbName Head false");
            Check.False(CharacterWalkAnimator.IsLimbName(null), "IsLimbName null false");
        }

        private static float AngleNearValue(Quaternion a, Quaternion b)
        {
            return Quaternion.Angle(a, b);
        }

        // ---------------------------------------------------------------------------------------------
        //  Step — the pure gait core
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Step_AmplitudeRamp_PhaseAdvance_AndGaitRateScaling()
        {
            float gait = CharacterWalkAnimator.GaitRate;
            Near(gait, (float)(2.0 * Math.PI * 1.75), 1e-4f, "GaitRate = 2*pi*1.75");
            Check.Equal(1.3f, CharacterWalkAnimator.ReferenceSpeed, "ReferenceSpeed 1.3");
            Check.Equal(28f, CharacterWalkAnimator.LegSwingDegrees, "LegSwingDegrees 28");
            Check.Equal(0.65f, CharacterWalkAnimator.ArmSwingRatio, "ArmSwingRatio 0.65");

            Rig rig = MakeRig(true, true, true); // +y up/forward, 28 deg max, amplitude 0.3 after 0.05 s at 6/s, speed 1.3, gait 1.0
            rig.animator.Step(0.05f, 1.3f);
            Near(rig.animator.Amplitude, 0.3f, 1e-4f, "amplitude after 1 step (6/s * 0.05 s)");
            Near(rig.animator.Phase, 0.05f * gait, 1e-4f, "phase after 1 step at ReferenceSpeed");
            Near(rig.animator.CurrentSpeed, 1.3f, 1e-5f, "CurrentSpeed = planar speed");

            rig.animator.Step(0.05f, 1.3f);
            Near(rig.animator.Amplitude, 0.6f, 1e-4f, "amplitude after 2 steps");
            Near(rig.animator.Phase, 0.10f * gait, 1e-4f, "phase after 2 steps");
            rig.animator.Step(0.05f, 1.3f);
            Near(rig.animator.Amplitude, 0.9f, 1e-4f, "amplitude after 3 steps");
            rig.animator.Step(0.05f, 1.3f);
            Near(rig.animator.Amplitude, 1.0f, 1e-5f, "amplitude saturates at 1");
            Near(rig.animator.Phase, 4f * 0.05f * gait, 1e-3f, "phase after 4 steps");

            // gait scale: clamped to [0.55, 1.5] * speed / ReferenceSpeed
            Rig slow = MakeRig(true, true, true);
            slow.animator.Step(0.1f, 0.26f); // ratio 0.2 -> clamped to 0.55 (still > 0.08 so moving)
            Near(slow.animator.Phase, 0.1f * gait * 0.55f, 1e-4f, "slow walk phase (min gait scale 0.55)");
            Near(slow.animator.Amplitude, 0.6f, 1e-4f, "slow walk still ramps amplitude");

            Rig mid = MakeRig(true, true, true);
            mid.animator.Step(0.1f, 1.0f);
            Near(mid.animator.Phase, 0.1f * gait * (1.0f / 1.3f), 1e-4f, "phase scales with speed / ReferenceSpeed");

            Rig fast = MakeRig(true, true, true);
            fast.animator.Step(0.1f, 3.0f); // ratio 2.3 -> clamped to 1.5
            Near(fast.animator.Phase, 0.1f * gait * 1.5f, 1e-4f, "fast walk phase (max gait scale 1.5)");

            // below the move threshold: not moving -> no phase advance, amplitude decays
            Rig still = MakeRig(true, true, true);
            still.animator.Step(0.1f, 0.05f);
            Near(still.animator.Phase, 0f, 1e-6f, "speed <= 0.08 -> idle, phase does not advance");
            Near(still.animator.Amplitude, 0f, 1e-6f, "idle keeps amplitude at 0");
            Check.Equal(0.08f, CharacterWalkAnimator.MoveThreshold, "MoveThreshold 0.08");

            // negative / NaN inputs are treated as zero speed, no exceptions
            Rig odd = MakeRig(true, true, true);
            odd.animator.Step(0.05f, -2f);
            Near(odd.animator.Phase, 0f, 1e-6f, "negative speed -> idle");
            odd.animator.Step(float.NaN, 1.3f);
            Near(odd.animator.Phase, 0f, 1e-6f, "NaN dt -> no phase advance");
            odd.animator.Step(0.05f, float.NaN);
            Near(odd.animator.Amplitude, 0f, 1e-6f, "NaN speed -> idle");
        }

        [Test]
        private void Step_LegsAndArms_SwingOpposite_DegreesAndRatio()
        {
            Rig rig = MakeRig(true, true, true);
            Quaternion baseLegL = rig.legL.localRotation, baseLegR = rig.legR.localRotation;
            Quaternion baseArmL = rig.armL.localRotation, baseArmR = rig.armR.localRotation;

            // 4 steps at 1.3 m/s: amplitude 1, phase = 4 * 0.05 * GaitRate = 2.199 rad, sin > 0
            for (int i = 0; i < 4; i++) rig.animator.Step(0.05f, 1.3f);
            double phase = rig.animator.Phase;
            double sin = Math.Sin(phase);
            Check.True(sin > 0.7, "phase lands in the first forward-swing half (sin " + sin.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + ")");
            float swing = (float)(28.0 * 1.0 * sin);

            AngleNear(rig.legL.localRotation, baseLegL * Quaternion.Euler(swing, 0f, 0f), 0.02f, "LegL = base * Euler(+angle,0,0)");
            AngleNear(rig.legR.localRotation, baseLegR * Quaternion.Euler(-swing, 0f, 0f), 0.02f, "LegR = base * Euler(-angle,0,0) (opposite phase)");
            AngleNear(rig.armL.localRotation, baseArmL * Quaternion.Euler(-swing * 0.65f, 0f, 0f), 0.02f, "ArmL = base * Euler(-0.65*angle,0,0)");
            AngleNear(rig.armR.localRotation, baseArmR * Quaternion.Euler(swing * 0.65f, 0f, 0f), 0.02f, "ArmR = base * Euler(+0.65*angle,0,0)");

            // same-side arm swings opposite to the leg; arm magnitude is 0.65 of the leg magnitude
            float legAngle = Quaternion.Angle(baseLegL, rig.legL.localRotation);
            float armLForward = Quaternion.Angle(baseArmL, rig.armL.localRotation);
            float armLBackward = Quaternion.Angle(rig.armL.localRotation, baseArmL * Quaternion.Euler(-swing * 0.65f, 0f, 0f));
            Near(legAngle, Math.Abs(swing), 0.05f, "LegL swing magnitude = 28 * amp * |sin(phase)|");
            Near(armLForward, Math.Abs(swing) * 0.65f, 0.05f, "ArmL swing magnitude = 0.65 * leg swing");
            AngleAtLeast(rig.armL.localRotation, baseArmL * Quaternion.Euler(+swing * 0.65f, 0f, 0f), 20f, "ArmL is NOT swinging with the same-side leg (opposite sign)");
            Check.True(armLBackward < 0.05f, "ArmL matches the opposite-sign rotation");

            // legs are opposite to each other: LegL = +angle, LegR = -angle
            AngleAtLeast(rig.legL.localRotation, baseLegL * Quaternion.Euler(-swing, 0f, 0f), 30f, "LegL is NOT swinging with LegR");
            Check.True(Quaternion.Angle(rig.legL.localRotation, rig.legR.localRotation) > 30f, "legs are out of phase");
            Check.True(Quaternion.Angle(rig.armL.localRotation, rig.armR.localRotation) > 20f, "arms are out of phase with each other");

            // advance past the half cycle: sin flips sign, all four limbs flip with it
            rig.animator.Step(0.25f, 1.3f);
            double phase2 = rig.animator.Phase;
            double sin2 = Math.Sin(phase2);
            Check.True(sin2 < -0.9, "after +0.25 s the phase is in the back-swing half (sin " + sin2.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + ")");
            float swing2 = (float)(28.0 * 1.0 * sin2);
            AngleNear(rig.legL.localRotation, baseLegL * Quaternion.Euler(swing2, 0f, 0f), 0.02f, "LegL back swing");
            AngleNear(rig.legR.localRotation, baseLegR * Quaternion.Euler(-swing2, 0f, 0f), 0.02f, "LegR back swing");
            AngleNear(rig.armL.localRotation, baseArmL * Quaternion.Euler(-swing2 * 0.65f, 0f, 0f), 0.02f, "ArmL back swing");
            AngleNear(rig.armR.localRotation, baseArmR * Quaternion.Euler(swing2 * 0.65f, 0f, 0f), 0.02f, "ArmR back swing");

            // swing magnitude peaks at exactly 28 degrees (arms 0.65 * 28 = 18.2) when sin(phase) == 1
            Rig peak = MakeRig(true, true, true);
            for (int i = 0; i < 4; i++) peak.animator.Step(0.05f, 1.3f); // amplitude 1
            double target = 2.0 * Math.PI + Math.PI / 2.0;
            double deltaPhase = target - peak.animator.Phase;
            Check.True(deltaPhase > 0.0, "target peak ahead of the current phase");
            peak.animator.Step((float)(deltaPhase / CharacterWalkAnimator.GaitRate), 1.3f);
            Near((float)Math.Sin(peak.animator.Phase), 1f, 1e-3f, "phase lands on sin == 1");
            Check.InRange(Quaternion.Angle(Quaternion.identity, peak.legL.localRotation), 27.95f, 28.02f, "peak leg swing == 28 degrees");
            Check.InRange(Quaternion.Angle(Quaternion.identity, peak.legR.localRotation), 27.95f, 28.02f, "peak leg swing LegR == 28 degrees");
            Check.InRange(Quaternion.Angle(Quaternion.identity, peak.armL.localRotation), 18.15f, 18.25f, "peak arm swing == 0.65 * 28 = 18.2 degrees");
            Check.InRange(Quaternion.Angle(Quaternion.identity, peak.armR.localRotation), 18.15f, 18.25f, "peak arm swing ArmR == 18.2 degrees");
        }

        [Test]
        private void Step_ComposesWithNonIdentityRestPose()
        {
            Rig rig = MakeRig(true, true, true);
            // give the rig a yawed model root, offset base position and slightly bent rest limbs, then configure again
            rig.model.localPosition = new Vector3(0.1f, 0.2f, -0.05f);
            rig.model.localRotation = Quaternion.Euler(0f, 25f, 0f);
            rig.legL.localRotation = Quaternion.Euler(4f, 0f, 0f);
            rig.armR.localRotation = Quaternion.Euler(0f, 0f, 6f);
            rig.animator.Configure(rig.model);

            Quaternion baseModelRot = rig.model.localRotation;
            Quaternion baseLegL = rig.legL.localRotation;
            Quaternion baseArmR = rig.armR.localRotation;
            Vector3 baseModelPos = rig.model.localPosition;

            rig.animator.Step(0.05f, 1.3f);
            float phase = rig.animator.Phase;
            float amp = rig.animator.Amplitude;
            float swing = 28f * amp * (float)Math.Sin(phase);

            // alive-NPC layer: idle terms are scaled by (1 - amplitude); phase offset 0 (1-arg Configure)
            float idleW = 1f - amp;
            float theta = CharacterAnimRules.BreathOmega * 0.05f;
            float idleArm = CharacterAnimRules.ArmIdleSwayDeg * idleW * (float)Math.Sin(theta + CharacterAnimRules.ArmIdleLag);
            float idleArmOut = CharacterAnimRules.ArmIdleOutDeg * idleW * (float)Math.Sin(theta + CharacterAnimRules.ArmIdleLag);
            float chestPitch = CharacterAnimRules.ChestPitchDeg * idleW * (float)Math.Sin(theta + CharacterAnimRules.ChestPitchPhase);
            float chestRoll = CharacterAnimRules.ChestRollDeg * idleW * (float)Math.Sin(theta + CharacterAnimRules.ChestRollPhase);
            float chestYaw = CharacterAnimRules.ChestYawDeg * idleW * (float)Math.Sin(theta + CharacterAnimRules.ChestYawPhase);
            // slow idle life at partial amplitude (scaled by the same idleW = 1 - amplitude)
            float shiftRoll = CharacterAnimRules.TorsoShiftDeg(0.05f, 0f, idleW);
            float shiftX = CharacterAnimRules.TorsoShiftMeters(0.05f, 0f, idleW);
            float headTilt = CharacterAnimRules.HeadTiltOffset(0.05f, 0f, idleW);

            AngleNear(rig.legL.localRotation, baseLegL * Quaternion.Euler(swing, 0f, 0f), 0.1f, "LegL = rest rotation * swing");
            AngleNear(rig.armR.localRotation, baseArmR * Quaternion.Euler(swing * 0.65f - idleArm, 0f, idleArmOut), 0.1f, "ArmR = rest rotation * (walk swing + idle sway)");
            AngleNear(rig.model.localRotation, baseModelRot * Quaternion.Euler(3.5f * amp + chestPitch, chestYaw, chestRoll + shiftRoll), 0.15f, "Model rotation = rest * (lean + chest sway + weight-shift roll)");

            double bob = 0.035 * amp * (0.5 - 0.5 * Math.Cos(2.0 * phase));
            float breath = CharacterAnimRules.BreathOffset(0.05f, 0f, CharacterAnimRules.LimbedChestBreathMeters) * idleW;
            NearVec(rig.model.localPosition, baseModelPos + new Vector3(shiftX, (float)bob + breath, 0f), 2e-4f, "Model position = rest + bob + limb-rig breath + lateral weight shift");
            Transform head = CharacterWalkAnimator.FindDeep(rig.model, "Head");
            float headBob = CharacterAnimRules.HeadBobMeters * idleW * (float)Math.Sin(theta + CharacterAnimRules.HeadBobLag);
            Near(head.localPosition.y, 1.40f + headBob, 1e-4f, "Head y = rest + idle head bob");
            AngleNear(head.localRotation, Quaternion.Euler(
                CharacterAnimRules.HeadPitchDeg * idleW * (float)Math.Sin(theta + CharacterAnimRules.HeadPitchPhase),
                CharacterAnimRules.HeadYawDeg * idleW * (float)Math.Sin(theta + CharacterAnimRules.HeadYawPhase),
                CharacterAnimRules.HeadRollDeg * idleW * (float)Math.Sin(theta + CharacterAnimRules.HeadRollPhase) + headTilt), 0.1f, "Head micro sway + slow tilt at partial amplitude");

            rig.animator.ResetPose();
            AngleNear(rig.legL.localRotation, baseLegL, 0.01f, "ResetPose restores the non-identity LegL rest rotation");
            AngleNear(rig.armR.localRotation, baseArmR, 0.01f, "ResetPose restores the non-identity ArmR rest rotation");
            AngleNear(rig.model.localRotation, baseModelRot, 0.01f, "ResetPose restores the model rest rotation");
            NearVec(rig.model.localPosition, baseModelPos, 1e-5f, "ResetPose restores the model rest position");
            Near(head.localPosition.y, 1.40f, 1e-5f, "ResetPose restores the Head position");
            AngleNear(head.localRotation, Quaternion.identity, 0.01f, "ResetPose restores the Head rotation");
        }

        [Test]
        private void Step_BodyBob_Lean_AndIdleBreath()
        {
            Rig rig = MakeRig(true, true, true);
            Vector3 basePos = rig.model.localPosition;
            Quaternion baseRot = rig.model.localRotation;

            // walking: 4 steps -> amp 1, breath 0, bob > 0, forward lean 3.5 deg
            for (int i = 0; i < 4; i++) rig.animator.Step(0.05f, 1.3f);
            float phase = rig.animator.Phase;
            Check.Equal(1f, rig.animator.Amplitude, "amplitude 1 after 4 steps");
            float expectedBob = 0.035f * (0.5f - 0.5f * (float)Math.Cos(2.0 * phase));
            Check.True(expectedBob > 0.005f, "bob is positive away from the rest pose (cos(2*phase) < 1)");
            Near(rig.model.localPosition.y - basePos.y, expectedBob, 1e-4f, "walking bob on the Model wrapper");
            Near(rig.model.localPosition.x, basePos.x, 1e-6f, "bob is purely vertical (x)");
            Near(rig.model.localPosition.z, basePos.z, 1e-6f, "bob is purely vertical (z)");
            AngleNear(rig.model.localRotation, baseRot * Quaternion.Euler(3.5f, 0f, 0f), 0.02f, "forward lean 3.5 deg at full amplitude");

            // idle: 4 steps at speed 0 -> amplitude 1 -> 0: legs back at rest, arms only idle-sway, the chest
            // breathes at 0.25 Hz (limb rigs: 0.006 m) and the Head bobs +-0.004 m with micro sway
            for (int i = 0; i < 4; i++) rig.animator.Step(0.05f, 0f);
            Check.Equal(0f, rig.animator.Amplitude, "amplitude 0 after 4 idle steps");
            float idlePhase = rig.animator.Phase;
            Near(idlePhase, phase, 1e-5f, "phase frozen while idle");
            AngleNear(rig.legL.localRotation, Quaternion.identity, 0.01f, "LegL back at rest when amplitude 0");
            AngleNear(rig.legR.localRotation, Quaternion.identity, 0.01f, "LegR back at rest when amplitude 0");
            Transform head = CharacterWalkAnimator.FindDeep(rig.model, "Head");
            float time = 8f * 0.05f; // 8 Steps total
            float theta = CharacterAnimRules.BreathOmega * time;
            float expectedBreath = CharacterAnimRules.BreathOffset(time, 0f, CharacterAnimRules.LimbedChestBreathMeters);
            Near(rig.model.localPosition.y - basePos.y, expectedBreath, 1e-4f, "limb-rig idle breath = LimbedChestBreathMeters (0.006 m) * sin(omega * t)");
            Check.Equal(CharacterAnimRules.ChestBreathMeters > CharacterAnimRules.LimbedChestBreathMeters, true, "limbless chest breath (0.010) > limb-rig breath (0.006)");
            Check.InRange(CharacterAnimRules.BreathHz, 0.22f, 0.28f, "breath frequency in the 0.22-0.28 Hz band");
            // arms: idle sway bounded by ArmIdleSwayDeg (2 deg), alternating
            float sinLag = (float)Math.Sin(theta + CharacterAnimRules.ArmIdleLag);
            AngleNear(rig.armL.localRotation, Quaternion.Euler(CharacterAnimRules.ArmIdleSwayDeg * sinLag, 0f, -CharacterAnimRules.ArmIdleOutDeg * sinLag), 0.05f, "ArmL idle sway (no walk swing when idle)");
            AngleNear(rig.armR.localRotation, Quaternion.Euler(-CharacterAnimRules.ArmIdleSwayDeg * sinLag, 0f, CharacterAnimRules.ArmIdleOutDeg * sinLag), 0.05f, "ArmR idle sway (no walk swing when idle)");
            Check.InRange(Quaternion.Angle(rig.armL.localRotation, rig.armR.localRotation), 0f, 4.5f, "idle arm sway stays within +-2 deg per arm (<= ~4.3 deg between the arms)");
            // chest: micro sway + slow weight-shift roll only (no 3.5 deg walk lean)
            float expectedT0 = 0.4f; // 8 steps * 0.05 s
            float chestPitch0 = CharacterAnimRules.ChestPitchDeg * (float)Math.Sin(CharacterAnimRules.BreathOmega * expectedT0 + CharacterAnimRules.ChestPitchPhase);
            float chestYaw0 = CharacterAnimRules.ChestYawDeg * (float)Math.Sin(CharacterAnimRules.BreathOmega * expectedT0 + CharacterAnimRules.ChestYawPhase);
            float chestRoll0 = CharacterAnimRules.ChestRollDeg * (float)Math.Sin(CharacterAnimRules.BreathOmega * expectedT0 + CharacterAnimRules.ChestRollPhase);
            Quaternion expectedChest = Quaternion.Euler(chestPitch0, chestYaw0, chestRoll0 + CharacterAnimRules.TorsoShiftDeg(expectedT0, 0f, 1f));
            AngleNear(rig.model.localRotation, baseRot * expectedChest, 0.1f, "idle chest sway + weight-shift roll follow the rules");
            Check.InRange(Quaternion.Angle(rig.model.localRotation, baseRot), 0f, 1.8f, "idle torso motion stays micro (breath sway <= ~1 deg + <= 0.5 deg weight-shift roll), no walk lean");
            // head: bob + micro rotation + slow tilt (0.125 Hz, +-2.5 deg)
            float expectedHeadBob = CharacterAnimRules.HeadBobMeters * (float)Math.Sin(theta + CharacterAnimRules.HeadBobLag);
            Near(head.localPosition.y, 1.40f + expectedHeadBob, 1e-4f, "idle head bob = +-0.004 m, lagging the chest");
            float headRoll0 = CharacterAnimRules.HeadRollDeg * (float)Math.Sin(CharacterAnimRules.BreathOmega * expectedT0 + CharacterAnimRules.HeadRollPhase);
            Quaternion expectedHead0 = Quaternion.Euler(
                CharacterAnimRules.HeadPitchDeg * (float)Math.Sin(CharacterAnimRules.BreathOmega * expectedT0 + CharacterAnimRules.HeadPitchPhase),
                CharacterAnimRules.HeadYawDeg * (float)Math.Sin(CharacterAnimRules.BreathOmega * expectedT0 + CharacterAnimRules.HeadYawPhase),
                headRoll0 + CharacterAnimRules.HeadTiltOffset(expectedT0, 0f, 1f));
            AngleNear(head.localRotation, expectedHead0, 0.1f, "idle head micro sway + slow tilt follow the rules");
            Check.InRange(Quaternion.Angle(Quaternion.identity, head.localRotation), 0.01f, 4.0f, "idle head motion = micro sway + <= 2.5 deg tilt (<= ~3.5 deg combined)");
            Check.InRange(CharacterAnimRules.HeadBobMeters, 0.0035f, 0.0045f, "head bob amplitude 0.4 cm");

            // breath moves over time, stays within +-0.006 m (limb rig); head bob within +-0.004 m
            rig.animator.Step(0.05f, 0f);
            float expectedBreath2 = CharacterAnimRules.BreathOffset(0.45f, 0f, CharacterAnimRules.LimbedChestBreathMeters);
            Near(rig.model.localPosition.y - basePos.y, expectedBreath2, 1e-4f, "idle breath advances with time");
            float peak = 0f, headPeak = 0f, armPeak = 0f;
            for (int i = 0; i < 120; i++)
            {
                rig.animator.Step(0.05f, 0f);
                float dy = Math.Abs(rig.model.localPosition.y - basePos.y);
                if (dy > peak) peak = dy;
                float hdy = Math.Abs(head.localPosition.y - 1.40f);
                if (hdy > headPeak) headPeak = hdy;
                float aa = Quaternion.Angle(rig.armL.localRotation, rig.armR.localRotation);
                if (aa > armPeak) armPeak = aa;
            }
            Check.InRange(peak, 0.0055f, 0.00601f, "limb-rig idle breath peak == 0.006 m");
            Check.InRange(headPeak, 0.0037f, 0.00401f, "head bob peak == 0.004 m");
            Check.InRange(armPeak, 3.9f, 4.4f, "idle arm sway peak ~ 4.3 deg between the arms (2 deg sway + 0.8 deg out each)");
            // lateral weight shift (local X, +-0.0035 m at 0.125 Hz) rides on the vertical breath
            float tEnd = 0.45f + 120 * 0.05f;
            Near(rig.model.localPosition.x - basePos.x, CharacterAnimRules.TorsoShiftMeters(tEnd, 0f, 1f), 1e-4f, "idle lateral weight shift = TorsoShiftMeters(t, 0, 1) (<= 0.0035 m)");
            Check.InRange(Math.Abs(rig.model.localPosition.x - basePos.x), 0f, CharacterAnimRules.TorsoSwayMeters + 1e-5f, "lateral weight shift stays inside +-0.35 cm");
            Near(rig.model.localPosition.z, basePos.z, 1e-6f, "no forward/back drift (z)");

            // breathing only when amplitude is below 1: half-ramped -> bob and breath mixed
            Rig half = MakeRig(true, true, true);
            half.animator.Step(0.05f, 1.3f); // amp 0.3, time 0.05
            float pHalf = half.animator.Phase;
            float aHalf = half.animator.Amplitude;
            double total = 0.035 * aHalf * (0.5 - 0.5 * Math.Cos(2.0 * pHalf)) + (1.0 - aHalf) * CharacterAnimRules.BreathOffset(0.05f, 0f, CharacterAnimRules.LimbedChestBreathMeters);
            Near(half.model.localPosition.y, (float)total, 1e-4f, "bob and breath combine at partial amplitude");
        }

        [Test]
        private void Step_NoLimbs_WalkLayerInert_IdleLayerAnimatesRootAndHead()
        {
            // Limbless rig (only Model wrapper + Head under it, e.g. Randy / Shopkeeper static FBX). Alive-NPC pass:
            // the walk layer stays inert (no phase, no amplitude, no speed, no leg swing) but the idle layer
            // breathes on the Model wrapper (+-0.010 m, 0.25 Hz), bobs the Head (+-0.004 m) and adds micro sway.
            Rig none = MakeRig(false, false, false);
            none.model.localPosition = new Vector3(0.02f, 0.03f, 0.04f);
            none.model.localRotation = Quaternion.Euler(0f, 10f, 0f);
            none.animator.Configure(none.model); // rest pose = the offset wrapper
            Transform head = CharacterWalkAnimator.FindDeep(none.model, "Head");
            Vector3 headBasePos = head.localPosition;
            Quaternion headRot = head.localRotation;
            Vector3 baseModelPos = none.model.localPosition;
            Quaternion baseModelRot = none.model.localRotation;

            float peakRoot = 0f, peakHead = 0f;
            for (int i = 0; i < 40; i++) // 2 s: half a breath cycle at 0.25 Hz
            {
                none.animator.Step(0.05f, 1.8f);
                float dy = Math.Abs(none.model.localPosition.y - baseModelPos.y);
                if (dy > peakRoot) peakRoot = dy;
                float hdy = Math.Abs(head.localPosition.y - headBasePos.y);
                if (hdy > peakHead) peakHead = hdy;
            }
            Check.False(none.animator.HasLimbs, "HasLimbs false without limb children");
            Check.Equal(0f, none.animator.Phase, "no phase advance without limbs");
            Check.Equal(0f, none.animator.Amplitude, "no amplitude without limbs");
            Check.Equal(0f, none.animator.CurrentSpeed, "no speed tracking without limbs");
            float t2 = 40 * 0.05f;
            Near(none.model.localPosition.x - baseModelPos.x, CharacterAnimRules.TorsoShiftMeters(t2, 0f, 1f), 1e-4f, "limbless idle lateral weight shift = TorsoShiftMeters(t, 0, 1) (local X, <= 0.0035 m)");
            Check.InRange(Math.Abs(none.model.localPosition.x - baseModelPos.x), 0f, CharacterAnimRules.TorsoSwayMeters + 1e-5f, "lateral weight shift stays inside +-0.35 cm");
            Near(none.model.localPosition.z, baseModelPos.z, 1e-6f, "no forward/back drift (z)");
            Check.InRange(peakRoot, 0.006f, CharacterAnimRules.ChestBreathMeters + 1e-4f, "limbless Model wrapper breathes at the chest breath budget (0.010 m)");
            Check.InRange(peakHead, 0.002f, CharacterAnimRules.HeadBobMeters + 1e-4f, "Head bobs within its 4 mm budget");
            Check.InRange(Quaternion.Angle(baseModelRot, none.model.localRotation), 0.01f, 1.8f, "limbless chest sways gently (micro rotation + <= 0.5 deg weight-shift roll)");
            Check.InRange(Quaternion.Angle(headRot, head.localRotation), 0.01f, 4.0f, "Head micro sway + <= 2.5 deg tilt on the limbless rig");
            Check.Equal(0f, none.animator.HeadTransform.localScale.x - 1f, "head local scale untouched");

            // the component's own transform (character root) is never moved by the idle layer
            Check.Equal(0f, none.animator.transform.localPosition.x, "animator never moves its own transform");

            // detached (Configure(null)): truly inert
            none.animator.Configure(null);
            none.model.localPosition = new Vector3(0.02f, 0.03f, 0.04f);
            none.model.localRotation = Quaternion.Euler(0f, 10f, 0f);
            none.animator.Step(0.05f, 1.8f);
            NearVec(none.model.localPosition, new Vector3(0.02f, 0.03f, 0.04f), 1e-7f, "detached animator leaves the Model alone");
            Check.False(none.animator.IsConfigured, "detached animator is not configured");
            Check.Equal(null, none.animator.HeadTransform, "detached animator has no Head");

            // a fresh component that was never configured is inert and never throws
            GameObject freshGo = new GameObject("Unconfigured");
            CharacterWalkAnimator fresh = freshGo.AddComponent<CharacterWalkAnimator>();
            fresh.Step(0.05f, 1.5f);
            fresh.ResetPose();
            fresh.Configure(null);
            fresh.Step(0.05f, 1.5f);
            Check.False(fresh.HasLimbs, "unconfigured animator has no limbs");
            Check.Equal(0, fresh.LimbCount, "unconfigured LimbCount 0");
            Check.Equal(string.Empty, fresh.LimbNames, "unconfigured LimbNames empty");
            Check.False(fresh.IsConfigured, "unconfigured animator is not configured");
            NearVec(freshGo.transform.localPosition, Vector3.zero, 1e-7f, "unconfigured animator leaves its own transform alone");

            // LateUpdate on a limbless animator: still no walk speed, but it advances the idle clock (breathing)
            Time.deltaTime = 0.05f;
            try
            {
                Rig live = MakeRig(false, false, true);
                Transform liveHead = CharacterWalkAnimator.FindDeep(live.model, "Head");
                float before = live.model.localPosition.y;
                float headBefore = liveHead.localPosition.y;
                bool moved = false;
                for (int i = 0; i < 6; i++)
                {
                    InvokeLateUpdate(live.animator);
                    if (Math.Abs(live.model.localPosition.y - before) > 1e-4f || Math.Abs(liveHead.localPosition.y - headBefore) > 1e-5f) moved = true;
                }
                Check.Equal(0f, live.animator.CurrentSpeed, "LateUpdate without limbs records no walk speed");
                Check.Equal(0f, live.animator.Phase, "LateUpdate without limbs never advances the walk phase");
                Check.True(moved, "LateUpdate without limbs animates the idle layer (breath / head bob)");
                Check.InRange(Math.Abs(live.model.localPosition.y - before), 0f, CharacterAnimRules.ChestBreathMeters + 1e-4f, "limbless LateUpdate breath stays within 0.010 m");
            }
            finally
            {
                Time.deltaTime = 0.016f;
            }
        }

        [Test]
        private void ResetPose_RestoresRestAndClearsWalkState()
        {
            Rig rig = MakeRig(true, true, true);
            for (int i = 0; i < 6; i++) rig.animator.Step(0.05f, 1.3f);
            Check.True(rig.animator.Amplitude > 0.99f, "walking before reset");
            Check.True(rig.animator.Phase > 1f, "phase advanced before reset");
            Check.True(Quaternion.Angle(rig.legL.localRotation, Quaternion.identity) > 1f, "LegL rotated before reset");
            Check.True(Quaternion.Angle(rig.model.localRotation, Quaternion.identity) > 1f, "Model leaning before reset");

            rig.animator.ResetPose();
            Check.Equal(0f, rig.animator.Phase, "ResetPose clears phase");
            Check.Equal(0f, rig.animator.Amplitude, "ResetPose clears amplitude");
            Check.Equal(0f, rig.animator.CurrentSpeed, "ResetPose clears speed");
            AngleNear(rig.legL.localRotation, Quaternion.identity, 1e-4f, "LegL rest after ResetPose");
            AngleNear(rig.legR.localRotation, Quaternion.identity, 1e-4f, "LegR rest after ResetPose");
            AngleNear(rig.armL.localRotation, Quaternion.identity, 1e-4f, "ArmL rest after ResetPose");
            AngleNear(rig.armR.localRotation, Quaternion.identity, 1e-4f, "ArmR rest after ResetPose");
            NearVec(rig.model.localPosition, Vector3.zero, 1e-6f, "Model position rest after ResetPose");
            AngleNear(rig.model.localRotation, Quaternion.identity, 1e-4f, "Model rotation rest after ResetPose");
            Check.True(rig.animator.HasLimbs, "ResetPose keeps the limbs configured");

            // walking resumes from a clean state: 1 step -> amplitude 0.3, phase = 0.05 * GaitRate
            rig.animator.Step(0.05f, 1.3f);
            Near(rig.animator.Amplitude, 0.3f, 1e-4f, "amplitude restarts from 0 after ResetPose");
            Near(rig.animator.Phase, 0.05f * CharacterWalkAnimator.GaitRate, 1e-4f, "phase restarts from 0 after ResetPose");

            // ResetPose with no limbs / no configure never throws
            GameObject g = new GameObject("Empty");
            CharacterWalkAnimator a = g.AddComponent<CharacterWalkAnimator>();
            a.ResetPose();
            a.Configure(null);
            a.ResetPose();
        }

        [Test]
        private void Configure_Twice_DoesNotAccumulate()
        {
            Rig once = MakeRig(true, true, false);
            once.animator.Configure(once.model);
            Rig twice = MakeRig(true, true, false);
            twice.animator.Configure(twice.model);
            twice.animator.Configure(twice.model);

            for (int i = 0; i < 4; i++)
            {
                once.animator.Step(0.05f, 1.3f);
                twice.animator.Step(0.05f, 1.3f);
            }
            Near(twice.animator.Phase, once.animator.Phase, 1e-6f, "Configure twice: same phase");
            Near(twice.animator.Amplitude, once.animator.Amplitude, 1e-6f, "Configure twice: same amplitude");
            Near(twice.animator.Phase, 4f * 0.05f * CharacterWalkAnimator.GaitRate, 1e-3f, "Configure twice: phase is not doubled");
            Near(twice.animator.Amplitude, 1f, 1e-5f, "Configure twice: amplitude saturates at 1, not 2");
            AngleNear(twice.legL.localRotation, once.legL.localRotation, 0.01f, "Configure twice: same LegL pose");
            AngleNear(twice.legR.localRotation, once.legR.localRotation, 0.01f, "Configure twice: same LegR pose");
            AngleNear(twice.armL.localRotation, once.armL.localRotation, 0.01f, "Configure twice: same ArmL pose");
            AngleNear(twice.armR.localRotation, once.armR.localRotation, 0.01f, "Configure twice: same ArmR pose");
            NearVec(twice.model.localPosition, once.model.localPosition, 1e-6f, "Configure twice: same bob");
            AngleNear(twice.model.localRotation, once.model.localRotation, 0.01f, "Configure twice: same lean");

            // re-configuring a rig in motion resets phase/amplitude and re-reads the rest pose (no accumulation)
            for (int i = 0; i < 4; i++) once.animator.Step(0.05f, 1.3f);
            once.model.localPosition = Vector3.zero;
            once.model.localRotation = Quaternion.identity;
            once.legL.localRotation = Quaternion.identity;
            once.legR.localRotation = Quaternion.identity;
            once.armL.localRotation = Quaternion.identity;
            once.armR.localRotation = Quaternion.identity;
            once.animator.Configure(once.model);
            Check.Equal(0f, once.animator.Phase, "re-Configure resets phase");
            Check.Equal(0f, once.animator.Amplitude, "re-Configure resets amplitude");
            once.animator.Step(0.05f, 1.3f);
            Near(once.animator.Phase, 0.05f * CharacterWalkAnimator.GaitRate, 1e-4f, "re-Configure: single step phase");
            Near(once.animator.Amplitude, 0.3f, 1e-4f, "re-Configure: single step amplitude");
            Check.Equal(4, once.animator.LimbCount, "re-Configure keeps exactly the 4 limbs");
        }

        // ---------------------------------------------------------------------------------------------
        //  LateUpdate — speed source and dt clamp
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void LateUpdate_UsesAgentVelocity_ElsePositionDelta_ClampsDt()
        {
            float gait = CharacterWalkAnimator.GaitRate;
            Time.deltaTime = 0.05f;
            try
            {
                // --- no NavMeshAgent: planar speed from the root's XZ position delta / dt ---
                Rig rig = MakeRig(true, true, true);
                rig.character.transform.position = new Vector3(0f, 0f, 0f);
                InvokeLateUpdate(rig.animator); // first frame: no previous position -> speed 0
                Check.Equal(0f, rig.animator.CurrentSpeed, "first LateUpdate has no delta -> speed 0");
                Check.Equal(0f, rig.animator.Amplitude, "still idle on the first frame");

                rig.character.transform.position = new Vector3(0.13f, 0.4f, 0f); // 0.13 m in 0.05 s in XZ (y ignored)
                InvokeLateUpdate(rig.animator);
                Near(rig.animator.CurrentSpeed, 2.6f, 1e-3f, "position delta speed = 0.13 m / 0.05 s on XZ (y ignored)");
                Near(rig.animator.Amplitude, 0.3f, 1e-4f, "LateUpdate ramps the amplitude");
                Near(rig.animator.Phase, 0.05f * gait * 1.5f, 1e-3f, "2.6 m/s -> gait scale clamped to 1.5");

                rig.character.transform.position = new Vector3(0.13f, 0.4f, 0f); // did not move in XZ
                InvokeLateUpdate(rig.animator);
                Check.Equal(0f, rig.animator.CurrentSpeed, "no XZ movement -> speed 0");
                Near(rig.animator.Amplitude, 0.0f, 1e-5f, "0.3 - 6*0.05 = 0 -> amplitude back to 0");

                // moving only along y (hop) is not planar motion
                rig.character.transform.position = new Vector3(0.13f, 0.9f, 0f);
                InvokeLateUpdate(rig.animator);
                Check.Equal(0f, rig.animator.CurrentSpeed, "vertical (hop) motion is not planar speed");

                // --- NavMeshAgent on a parent: velocity is preferred over the position delta ---
                GameObject wrapper = new GameObject("NpcRoot");
                rig.character.transform.SetParent(wrapper.transform, false);
                NavMeshAgent agent = wrapper.AddComponent<NavMeshAgent>();
                agent.enabled = false;
                rig.character.transform.position = new Vector3(0f, 0f, 0f);
                InvokeLateUpdate(rig.animator); // seed last position
                rig.character.transform.position = new Vector3(0.065f, 0f, 0f); // delta would be 1.3 m/s
                InvokeLateUpdate(rig.animator);
                Near(rig.animator.CurrentSpeed, 1.3f, 1e-3f, "disabled agent -> fallback to position delta (0.065/0.05 = 1.3)");

                agent.enabled = true;
                agent.isOnNavMesh = true;
                agent.velocity = new Vector3(0.3f, 0f, 0.4f); // 0.5 m/s, y component ignored
                InvokeLateUpdate(rig.animator);
                Near(rig.animator.CurrentSpeed, 0.5f, 1e-3f, "enabled agent on navmesh -> speed = |velocity.xz|");

                agent.velocity = new Vector3(0f, 0f, 0f); // agent says stopped even though the transform jumped
                rig.character.transform.position = new Vector3(2f, 0f, 0f);
                InvokeLateUpdate(rig.animator);
                Check.Equal(0f, rig.animator.CurrentSpeed, "agent velocity wins over the position delta");

                agent.isOnNavMesh = false;
                agent.velocity = new Vector3(2f, 0f, 0f);
                InvokeLateUpdate(rig.animator);
                Near(rig.animator.CurrentSpeed, 0f, 1e-3f, "agent off the navmesh -> position delta (no movement this frame)");

                // --- dt clamp: Time.deltaTime 0.5 s is treated as 0.05 s ---
                agent.isOnNavMesh = true;
                agent.velocity = new Vector3(1.3f, 0f, 0f);
                Rig clamped = MakeRig(true, true, true);
                clamped.character.transform.SetParent(wrapper.transform, false);
                Time.deltaTime = 0.5f;
                InvokeLateUpdate(clamped.animator);
                Near(clamped.animator.CurrentSpeed, 1.3f, 1e-3f, "clamped frame still reads the agent speed");
                Near(clamped.animator.Amplitude, 0.3f, 1e-4f, "dt clamped to 0.05 s for the amplitude ramp (6 * 0.05)");
                Near(clamped.animator.Phase, 0.05f * gait, 1e-3f, "dt clamped to 0.05 s for the phase advance");

                // ...and the agent on the character's OWN GameObject is found too
                Time.deltaTime = 0.05f;
                Rig own = MakeRig(true, true, true);
                NavMeshAgent ownAgent = own.character.AddComponent<NavMeshAgent>();
                ownAgent.velocity = new Vector3(0f, 0f, 1.3f);
                InvokeLateUpdate(own.animator);
                Near(own.animator.CurrentSpeed, 1.3f, 1e-3f, "NavMeshAgent on the character root itself is found (GetComponentInParent includes self)");
                Near(own.animator.Phase, 0.05f * gait, 1e-3f, "own-agent walk advances phase at ReferenceSpeed");

                // dt = 0 (paused / first frame): no phase change, no NaN
                Time.deltaTime = 0f;
                float phaseBefore = own.animator.Phase;
                InvokeLateUpdate(own.animator);
                Near(own.animator.Phase, phaseBefore, 1e-6f, "dt 0 -> no phase change");
                Near(own.animator.CurrentSpeed, 1.3f, 1e-3f, "dt 0 with agent still reports the agent speed");
            }
            finally
            {
                Time.deltaTime = 0.016f;
            }
        }

        [Test]
        private void OnEnableDisable_AreSafe_AndDontSpikeTheFirstFrame()
        {
            Time.deltaTime = 0.05f;
            try
            {
                Rig rig = MakeRig(true, true, true);
                rig.character.transform.position = Vector3.zero;
                InvokeLateUpdate(rig.animator);
                rig.character.transform.position = new Vector3(10f, 0f, 0f);
                // simulate disable -> teleport while disabled -> enable: the first frame after OnEnable must not see the teleport
                rig.animator.enabled = false;
                MethodInfo onDisable = typeof(CharacterWalkAnimator).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo onEnable = typeof(CharacterWalkAnimator).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
                onDisable.Invoke(rig.animator, null);
                rig.character.transform.position = new Vector3(25f, 0f, 3f);
                onEnable.Invoke(rig.animator, null);
                InvokeLateUpdate(rig.animator);
                Check.Equal(0f, rig.animator.CurrentSpeed, "no speed spike after re-enabling (stale position is dropped)");
                rig.character.transform.position = new Vector3(25.065f, 0f, 3f);
                InvokeLateUpdate(rig.animator);
                Near(rig.animator.CurrentSpeed, 1.3f, 1e-3f, "position delta resumes on the next frame");
            }
            finally
            {
                Time.deltaTime = 0.016f;
            }
        }
    }
}
