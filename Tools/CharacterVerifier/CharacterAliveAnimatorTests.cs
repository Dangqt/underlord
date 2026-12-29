// Alive-NPC pass: CharacterWalkAnimator behaviour (idle breathing, look-at, gestures) + ProceduralCharacter
// animator lifecycle (lazy on limbless NPCs, never on the player, self-configure via Awake) + source guards.
// Harness stubs only: Transform.position is a plain parent+local sum (no rotation/scale), so rigs are built
// unrotated at the origin and look-at yaw comes from the character root's yaw.
using System;
using System.Reflection;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;
using UnityEngine;

namespace Underlord.CharacterVerifier
{
    public sealed class CharacterAliveAnimatorTests
    {
        private static readonly MethodInfo PcLateUpdate = typeof(ProceduralCharacter).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

        // ------------------------------------------------------------------ rig helpers

        private sealed class Rig
        {
            public GameObject character;
            public CharacterWalkAnimator animator;
            public Transform model;
            public Transform fbx;
            public Transform head;
            public Transform armL, armR, legL, legR;
        }

        /// <summary>Character root + animator + Model wrapper + FBX root + Head (+ optional arms/legs), configured with the explicit phase.</summary>
        private static Rig MakeRig(bool limbs, float phase, float headY = 1.50f)
        {
            Rig r = new Rig();
            r.character = new GameObject("Alive");
            r.animator = r.character.AddComponent<CharacterWalkAnimator>();
            r.model = new GameObject("Model").transform;
            r.model.SetParent(r.character.transform, false);
            r.fbx = Child(r.model, "Fbx", Vector3.zero);
            r.head = Child(r.fbx, "Head", new Vector3(0f, headY, 0f));
            if (limbs)
            {
                r.legL = Child(r.fbx, "LegL", new Vector3(-0.082f, 0.891f, 0f));
                r.legR = Child(r.fbx, "LegR", new Vector3(0.082f, 0.891f, 0f));
                r.armL = Child(r.fbx, "ArmL", new Vector3(-0.16f, 1.33f, 0f));
                r.armR = Child(r.fbx, "ArmR", new Vector3(0.16f, 1.33f, 0f));
            }
            r.animator.Configure(r.model, r.head, phase);
            return r;
        }

        private static Transform Child(Transform parent, string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static void StepN(CharacterWalkAnimator a, int steps, float dt, float speed)
        {
            for (int i = 0; i < steps; i++) a.Step(dt, speed);
        }

        private static float Angle(Quaternion a, Quaternion b) { return Quaternion.Angle(a, b); }

        private static void Near(float actual, float expected, float tol, string what)
        {
            if (float.IsNaN(actual) || Math.Abs(actual - expected) > tol)
                throw new CheckFailedException(what + " (expected " + expected.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + " +-" + tol.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + ", got " + actual.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + ")");
        }

        private static void NearRot(Quaternion actual, Quaternion expected, float tolDeg, string what)
        {
            float a = Quaternion.Angle(actual, expected);
            if (a > tolDeg)
                throw new CheckFailedException(what + " (off by " + a.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " deg, allowed " + tolDeg.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ")");
        }

        private static float EulerX(Quaternion q) { return q.eulerAngles.x; }
        private static float EulerY(Quaternion q)
        {
            float y = q.eulerAngles.y;
            return y > 180f ? y - 360f : y;
        }
        private static float EulerZ(Quaternion q)
        {
            float z = q.eulerAngles.z;
            return z > 180f ? z - 360f : z;
        }

        // ------------------------------------------------------------------ look-at

        [Test]
        private void LookAt_IdleTurnsTorsoThenHead_WalkingHeadOnly_ClampsAndReturnsToNeutral()
        {
            Rig r = MakeRig(true, 0f);      // limbed rig: can stand (torso turns) and walk (head only)
            Rig twin = MakeRig(true, 0f);   // never gets a look target: reference idle pose
            GameObject targetGo = new GameObject("Player");
            targetGo.transform.position = new Vector3(0.8f, 0f, 3.0f);
            Transform target = targetGo.transform;

            // expected angles straight from the pure rules
            Vector3 eye = new Vector3(0f, 1.5f, 0f);
            Vector3 targetPoint = new Vector3(0.8f, CharacterAnimRules.LookTargetEyeHeight, 3.0f);
            float expYaw, expPitch;
            CharacterAnimRules.LookAtAngles(eye, targetPoint, 0f, CharacterAnimRules.LookHeadYawMaxDeg, CharacterAnimRules.LookHeadPitchMaxDeg, out expYaw, out expPitch);
            Check.InRange(expYaw, 14.5f, 15.3f, "sanity: target 15 deg to the right");
            Check.InRange(expPitch, -1.2f, -0.6f, "sanity: target slightly above eye level");

            Check.Equal(null, r.animator.LookTarget, "no target before SetLookAtTarget");
            Check.Equal(0f, r.animator.LookBlend, "look blend starts at 0");

            r.animator.SetLookAtTarget(target); // default weight 1
            Check.True(ReferenceEquals(target, r.animator.LookTarget), "LookTarget stored");
            StepN(r.animator, 20, 0.05f, 0f); // 1 s idle
            StepN(twin.animator, 20, 0.05f, 0f);

            // the look-at aims from the live head position (which includes the idle breathing bob +-1 cm)
            float expYawLive, expPitchLive;
            CharacterAnimRules.LookAtAngles(r.head.position, targetPoint, 0f, CharacterAnimRules.LookHeadYawMaxDeg, CharacterAnimRules.LookHeadPitchMaxDeg, out expYawLive, out expPitchLive);
            Near(r.animator.LookBlend, 1f, 1e-4f, "look weight blends in to 1 (0.25 s)");
            Near(r.animator.LookYawDeg, expYawLive, 0.05f, "LookYawDeg = clamped target yaw");
            Near(r.animator.LookPitchDeg, expPitchLive, 0.05f, "LookPitchDeg = clamped target pitch (from the live head position)");
            Near(expPitchLive, expPitch, 0.6f, "idle breath shifts the eye height by ~1 cm -> pitch varies by < 0.6 deg");
            Near(r.animator.LookTorsoYawDeg, expYawLive, 0.05f, "standing: the whole (~15 deg) yaw is within the 20 deg torso cap -> torso carries it");
            // idle: Model wrapper yaw = torso share (+ chest micro sway), Head carries only the remainder
            float yawModel = EulerY(r.model.localRotation) - EulerY(twin.model.localRotation);
            Near(yawModel, expYawLive, 0.1f, "idle look-at: Model wrapper (torso) turns toward the target");
            float yawHead = EulerY(r.head.localRotation) - EulerY(twin.head.localRotation);
            Near(yawHead, 0f, 0.1f, "idle look-at: head carries only the remainder beyond the torso share");
            float pitchHead = EulerX(r.head.localRotation) - EulerX(twin.head.localRotation);
            Near(pitchHead, expPitchLive, 0.1f, "head pitch adds the look pitch on top of the idle sway");
            // blend timing: after 0.1 s (2 steps) the blend is 0.4, after 0.25 s it is 1
            Rig timing = MakeRig(false, 0f);
            timing.animator.SetLookAtTarget(target);
            StepN(timing.animator, 2, 0.05f, 0f);
            Near(timing.animator.LookBlend, 0.4f, 1e-4f, "blend ramps linearly: 0.1 s -> 0.4");
            StepN(timing.animator, 3, 0.05f, 0f);
            Near(timing.animator.LookBlend, 1f, 1e-4f, "blend reaches 1 at 0.25 s");
            // turn rate limit: target far right (clamped 55 deg) takes >= 55/240 s to arrive
            Rig speedRig = MakeRig(true, 0f);
            GameObject rightGo = new GameObject("Right");
            rightGo.transform.position = new Vector3(4.0f, 0f, 0.05f); // 4 m to the right: inside 80% range, yaw ~89 -> clamped 55
            speedRig.animator.SetLookAtTarget(rightGo.transform);
            speedRig.animator.Step(0.05f, 0f);
            Near(speedRig.animator.LookYawDeg, CharacterAnimRules.LookSpeedDegPerSecond * 0.05f, 0.01f, "one 0.05 s step turns at most 240 deg/s * dt = 12 deg");
            StepN(speedRig.animator, 20, 0.05f, 0f);
            Near(speedRig.animator.LookYawDeg, CharacterAnimRules.LookHeadYawMaxDeg, 0.01f, "yaw clamped to +55 deg");
            Check.True(EulerY(speedRig.armL.localRotation) == 0f && !float.IsNaN(EulerY(speedRig.armL.localRotation)), "no NaN on arms");

            // walking: the torso share drops to 0 (body keeps facing the movement direction), the Head carries the yaw
            StepN(r.animator, 19, 0.05f, 1.3f); // amp -> 1
            Vector3 eyeBeforeLastStep = r.head.position; // the look-at aims from the eye position at the start of the step
            r.animator.Step(0.05f, 1.3f);
            StepN(twin.animator, 20, 0.05f, 1.3f);
            Check.Equal(1f, r.animator.Amplitude, "walking amplitude 1");
            Near(r.animator.LookTorsoYawDeg, 0f, 1e-3f, "walking: torso look yaw share = 0");
            Near(EulerY(r.model.localRotation), 0f, 0.05f, "walking: Model wrapper yaw offset back to 0 (faces movement direction)");
            float walkYaw, walkPitch;
            CharacterAnimRules.LookAtAngles(eyeBeforeLastStep, targetPoint, 0f, CharacterAnimRules.LookHeadYawMaxDeg, CharacterAnimRules.LookHeadPitchMaxDeg, out walkYaw, out walkPitch);
            Near(EulerY(r.head.localRotation), walkYaw, 0.1f, "walking: Head carries the full look yaw (~14.9 deg)");
            Near(r.animator.LookPitchDeg, walkPitch, 0.05f, "walking: look pitch aims from the live (bobbing) head position at the start of the step");
            Check.InRange(r.animator.LookPitchDeg, expPitch - 0.05f, expPitch + 0.72f, "walk bob (0..0.035 m) lifts the eye -> the look-up pitch magnitude shrinks (less negative)");
            Near(EulerX(r.head.localRotation), r.animator.LookPitchDeg, 0.1f, "walking: Head pitch = look pitch (no gesture, idle sway 0 at amp 1)");
            // the walk pose itself is intact (same legs as the twin without look-at)
            NearRot(r.legL.localRotation, twin.legL.localRotation, 0.01f, "look-at never touches the legs");
            NearRot(r.armR.localRotation, twin.armR.localRotation, 0.01f, "look-at never touches the arms");

            // pitch clamp: target far above -> -18 deg (look up), 3 m ahead in range
            targetGo.transform.position = new Vector3(0f, 5.0f, 3.0f);
            StepN(r.animator, 20, 0.05f, 0f); // stand again
            Near(r.animator.LookPitchDeg, -CharacterAnimRules.LookHeadPitchMaxDeg, 0.01f, "pitch clamped to -18 (target high above)");
            Near(r.animator.LookYawDeg, 0f, 0.01f, "straight ahead -> yaw 0");
            // pitch clamp down: target on the floor close by
            targetGo.transform.position = new Vector3(0f, -3.4f, 1.0f); // targetPoint.y = -1.85 -> 3.35 m below the eye
            StepN(r.animator, 20, 0.05f, 0f);
            Near(r.animator.LookPitchDeg, CharacterAnimRules.LookHeadPitchMaxDeg, 0.01f, "pitch clamped to +18 (target below)");

            // behind -> gate 0 -> returns to neutral
            targetGo.transform.position = new Vector3(0f, 0f, -3.0f);
            StepN(r.animator, 20, 0.05f, 0f);
            Near(r.animator.LookBlend, 0f, 1e-4f, "target behind: weight fades to 0");
            Near(r.animator.LookYawDeg, 0f, 1e-3f, "target behind: yaw returns to neutral");
            Near(r.animator.LookPitchDeg, 0f, 1e-3f, "target behind: pitch returns to neutral");
            // out of range -> neutral
            targetGo.transform.position = new Vector3(0.8f, 0f, 3.0f);
            StepN(r.animator, 20, 0.05f, 0f);
            Check.True(r.animator.LookBlend > 0.99f, "in range again -> looks again");
            targetGo.transform.position = new Vector3(0.8f, 0f, 6.0f);
            StepN(r.animator, 20, 0.05f, 0f);
            Near(r.animator.LookBlend, 0f, 1e-4f, "beyond 5 m: weight fades to 0");
            Near(r.animator.LookYawDeg, 0f, 1e-3f, "beyond 5 m: neutral");

            // weight < 1 scales the applied offsets; ClearLookAtTarget eases back to neutral
            // (the twin was not stepped through the r-only clamp blocks above: catch its idle clock up)
            StepN(twin.animator, 100, 0.05f, 0f);
            targetGo.transform.position = new Vector3(0.8f, 0f, 3.0f);
            r.animator.SetLookAtTarget(target, 0.5f);
            StepN(r.animator, 20, 0.05f, 0f);
            StepN(twin.animator, 20, 0.05f, 0f);
            Near(r.animator.LookBlend, 0.5f, 1e-4f, "weight 0.5 -> blend 0.5");
            // the applied torso yaw is weight * torso share: the relative rotation between the rig and its twin is that yaw
            Check.InRange(Angle(r.model.localRotation, twin.model.localRotation), 0.5f * r.animator.LookTorsoYawDeg - 0.15f, 0.5f * r.animator.LookTorsoYawDeg + 0.15f, "weight 0.5 halves the torso yaw (~7.5 deg vs the twin)");
            r.animator.ClearLookAtTarget();
            Check.Equal(null, r.animator.LookTarget, "ClearLookAtTarget clears the target");
            r.animator.Step(0.05f, 0f);
            twin.animator.Step(0.05f, 0f);
            Near(r.animator.LookBlend, 0.3f, 1e-4f, "clearing fades the weight out over 0.25 s (0.05 s -> 0.3)");
            StepN(r.animator, 10, 0.05f, 0f);
            StepN(twin.animator, 10, 0.05f, 0f);
            Near(r.animator.LookBlend, 0f, 1e-4f, "cleared: blend back to 0");
            Near(EulerY(r.model.localRotation) - EulerY(twin.model.localRotation), 0f, 0.05f, "cleared: Model wrapper neutral again");
            Near(EulerY(r.head.localRotation) - EulerY(twin.head.localRotation), 0f, 0.05f, "cleared: Head neutral again");
            r.animator.SetLookAtTarget(null);
            Check.Equal(null, r.animator.LookTarget, "SetLookAtTarget(null) clears");

            // facing: a character yawed 90 deg (facing +X) looks at a target on +X with ~0 offset and ignores one on +Z
            Rig turned = MakeRig(false, 0f);
            turned.character.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            GameObject aheadGo = new GameObject("Ahead");
            aheadGo.transform.position = new Vector3(3.0f, 0f, 0f);
            turned.animator.SetLookAtTarget(aheadGo.transform);
            StepN(turned.animator, 20, 0.05f, 0f);
            Check.True(turned.animator.LookBlend > 0.99f, "target ahead of a +X facing is looked at");
            Near(turned.animator.LookYawDeg, 0f, 0.05f, "along the facing -> 0 yaw offset");
        }

        // ------------------------------------------------------------------ gestures

        private static void CheckGesturePlay_OneShot_And_ReturnsToIdle()
        {
            Rig r = MakeRig(true, 0f);
            Rig twin = MakeRig(true, 0f);
            Check.False(r.animator.IsPlayingGesture, "no gesture yet");
            Check.Equal(string.Empty, r.animator.CurrentGesture, "CurrentGesture empty");

            Check.True(r.animator.PlayGesture("sale"), "PlayGesture('sale') accepted");
            Check.True(r.animator.IsPlayingGesture, "IsPlayingGesture true");
            Check.Equal("sale", r.animator.CurrentGesture, "CurrentGesture 'sale'");
            StepN(r.animator, 9, 0.05f, 0f); // 0.45 s = mid-cycle (t01 0.5)
            StepN(twin.animator, 9, 0.05f, 0f);
            // 1) right arm raised toward the offer (big rotation vs the idle-only twin)
            float armRDiff = Angle(r.armR.localRotation, twin.armR.localRotation);
            Check.InRange(armRDiff, 45f, 75f, "sale mid-cycle: right arm raised (rotation vs idle twin)");
            // 2) left arm untouched by 'sale'
            Check.InRange(Angle(r.armL.localRotation, twin.armL.localRotation), 0f, 0.1f, "sale leaves the left arm alone");
            // 3) head nods (pitch down) relative to the twin
            float nodDiff = EulerX(r.head.localRotation) - EulerX(twin.head.localRotation);
            Check.InRange(nodDiff, 6f, 11f, "sale mid-cycle: head nods down ~10 deg");
            // 4) torso leans toward the offer
            float leanDiff = EulerX(r.model.localRotation) - EulerX(twin.model.localRotation);
            Check.InRange(leanDiff, 2.5f, 5.5f, "sale mid-cycle: slight forward lean");
            // 5) legs still on the idle pose
            NearRot(r.legL.localRotation, twin.legL.localRotation, 0.01f, "gesture never moves the legs");

            // one-shot ends after 0.9 s and the pose equals the idle twin exactly
            StepN(r.animator, 9, 0.05f, 0f); // total 0.9 s
            StepN(twin.animator, 9, 0.05f, 0f);
            Check.False(r.animator.IsPlayingGesture, "sale ends after its 0.9 s cycle");
            Check.Equal(string.Empty, r.animator.CurrentGesture, "CurrentGesture empty after the cycle");
            Check.InRange(Angle(r.armR.localRotation, twin.armR.localRotation), 0f, 0.1f, "arm back to the idle pose");
            Check.InRange(Angle(r.head.localRotation, twin.head.localRotation), 0f, 0.1f, "head back to the idle pose");
            Check.InRange(Angle(r.model.localRotation, twin.model.localRotation), 0f, 0.1f, "torso back to the idle pose");
        }

        [Test]
        private void Gestures_SaleTalkWaveNod_HoldRetriggerIgnore()
        {
            CheckGesturePlay_OneShot_And_ReturnsToIdle();

            // unknown / empty kinds are ignored (state untouched)
            Rig r = MakeRig(true, 0f);
            Rig twin = MakeRig(true, 0f);
            Check.False(r.animator.PlayGesture("dance"), "unknown gesture ignored");
            Check.False(r.animator.PlayGesture(""), "empty gesture ignored");
            Check.False(r.animator.PlayGesture(null), "null gesture ignored");
            Check.False(r.animator.IsPlayingGesture, "still no gesture");
            Check.Equal(string.Empty, r.animator.CurrentGesture, "CurrentGesture still empty");

            // wave: right arm high + roll; left arm quiet
            Check.True(r.animator.PlayGesture("WAVE"), "case-insensitive 'WAVE' accepted");
            Check.Equal("wave", r.animator.CurrentGesture, "CurrentGesture canonical 'wave'");
            StepN(r.animator, 10, 0.05f, 0f);
            StepN(twin.animator, 10, 0.05f, 0f);
            Check.InRange(Angle(r.armR.localRotation, twin.armR.localRotation), 60f, 100f, "wave: right arm raised high");
            Check.InRange(Angle(r.armL.localRotation, twin.armL.localRotation), 0f, 0.1f, "wave leaves the left arm alone");
            StepN(r.animator, 12, 0.05f, 0f); // 1.1 s > 1.0 s
            Check.False(r.animator.IsPlayingGesture, "wave ends after 1.0 s");

            // nod: head only
            Rig n = MakeRig(true, 0f);
            Rig nTwin = MakeRig(true, 0f);
            Check.True(n.animator.PlayGesture("nod"), "PlayGesture('nod')");
            StepN(n.animator, 6, 0.05f, 0f); // 0.3 s = mid
            StepN(nTwin.animator, 6, 0.05f, 0f);
            Check.InRange(EulerX(n.head.localRotation) - EulerX(nTwin.head.localRotation), 10f, 16f, "nod: head dips ~15 deg");
            Check.InRange(Angle(n.armR.localRotation, nTwin.armR.localRotation), 0f, 0.1f, "nod: arms untouched (right)");
            Check.InRange(Angle(n.armL.localRotation, nTwin.armL.localRotation), 0f, 0.1f, "nod: arms untouched (left)");
            StepN(n.animator, 6, 0.05f, 0f);
            Check.False(n.animator.IsPlayingGesture, "nod ends after 0.6 s");

            // talk with a hold: loops its 0.8 s cycle for the hold window; both arms take part
            Rig t = MakeRig(true, 0f);
            Rig tTwin = MakeRig(true, 0f);
            Check.True(t.animator.PlayGesture("talk", 2.0f), "PlayGesture('talk', 2.0 s)");
            StepN(t.animator, 8, 0.05f, 0f); // 0.4 s: first cycle mid
            StepN(tTwin.animator, 8, 0.05f, 0f);
            Check.True(t.animator.IsPlayingGesture, "talk still playing at 0.4 s");
            Check.True(Angle(t.armR.localRotation, tTwin.armR.localRotation) > 2f, "talk moves the right arm");
            Check.True(Angle(t.armL.localRotation, tTwin.armL.localRotation) > 2f, "talk moves the left arm");
            StepN(t.animator, 16, 0.05f, 0f); // 1.2 s total: second cycle, t01 = (1.2 % 0.8) / 0.8 = 0.5
            StepN(tTwin.animator, 16, 0.05f, 0f);
            Check.True(t.animator.IsPlayingGesture, "talk still playing at 1.2 s (hold 2.0 s)");
            Check.InRange(t.animator.GestureTime, 1.19f, 1.21f, "gesture time keeps counting");
            Check.True(Angle(t.armR.localRotation, tTwin.armR.localRotation) > 2f, "talk loops: right arm still emphasised in the second cycle");
            StepN(t.animator, 17, 0.05f, 0f); // 2.05 s > 2.0 s hold
            StepN(tTwin.animator, 17, 0.05f, 0f);
            Check.False(t.animator.IsPlayingGesture, "talk ends at the end of its 2.0 s hold");
            Check.InRange(Angle(t.armR.localRotation, tTwin.armR.localRotation), 0f, 0.1f, "arms back to the idle pose after the hold");

            // re-trigger restarts the cycle and replaces the gesture; ClearGesture stops at once
            Rig x = MakeRig(true, 0f);
            Check.True(x.animator.PlayGesture("wave"), "wave");
            StepN(x.animator, 6, 0.05f, 0f);
            Check.True(x.animator.GestureTime > 0.25f, "gesture time advanced");
            Check.True(x.animator.PlayGesture("nod"), "re-trigger with nod");
            Check.Equal("nod", x.animator.CurrentGesture, "re-trigger replaces the gesture");
            Check.Equal(0f, x.animator.GestureTime, "re-trigger restarts the cycle");
            x.animator.ClearGesture();
            Check.False(x.animator.IsPlayingGesture, "ClearGesture stops the gesture");
            Check.Equal(string.Empty, x.animator.CurrentGesture, "ClearGesture clears the name");

            // limbless rig (no arm transforms): the head/torso part of the gesture still plays, no exceptions
            Rig noArms = MakeRig(false, 0f);
            Rig noArmsTwin = MakeRig(false, 0f);
            Check.True(noArms.animator.PlayGesture("wave"), "limbless rig accepts a gesture");
            StepN(noArms.animator, 10, 0.05f, 0f);
            StepN(noArmsTwin.animator, 10, 0.05f, 0f);
            Check.True(Angle(noArms.head.localRotation, noArmsTwin.head.localRotation) > 0.5f, "limbless rig: head tilt/yaw part of the wave plays");
            Check.True(Angle(noArms.model.localRotation, noArmsTwin.model.localRotation) > 0.5f, "limbless rig: torso yaw part of the wave plays");

            // gestures compose with walking (arm raise on top of the walk swing)
            Rig w = MakeRig(true, 0f);
            Rig wTwin = MakeRig(true, 0f);
            StepN(w.animator, 4, 0.05f, 1.3f);
            StepN(wTwin.animator, 4, 0.05f, 1.3f);
            Check.True(w.animator.PlayGesture("sale"), "sale while walking");
            StepN(w.animator, 5, 0.05f, 1.3f);
            StepN(wTwin.animator, 5, 0.05f, 1.3f);
            Check.True(Angle(w.armR.localRotation, wTwin.armR.localRotation) > 30f, "gesture adds on top of the walk arm swing");
            NearRot(w.legL.localRotation, wTwin.legL.localRotation, 0.01f, "walking legs unaffected by the gesture");
        }

        // ------------------------------------------------------------------ idle breathing

        [Test]
        private void IdleBreathing_PhasesDifferPerCharacter_AmplitudesAndHeadBobMatchRules()
        {
            // limbless FBX rig: Model wrapper +-0.010 m at 0.25 Hz, Head +-0.004 m lagging, phase from Configure
            Rig a = MakeRig(false, 0.4f);
            Rig b = MakeRig(false, 2.9f);
            Rig a2 = MakeRig(false, 0.4f);
            float peakRoot = 0f, peakHead = 0f, diff = 0f;
            for (int i = 1; i <= 80; i++) // 4 s = one full cycle
            {
                a.animator.Step(0.05f, 0f);
                b.animator.Step(0.05f, 0f);
                a2.animator.Step(0.05f, 0f);
                float t = i * 0.05f;
                float dy = a.model.localPosition.y;
                if (Math.Abs(dy) > peakRoot) peakRoot = Math.Abs(dy);
                float hdy = a.head.localPosition.y - 1.50f;
                if (Math.Abs(hdy) > peakHead) peakHead = Math.Abs(hdy);
                Near(dy, CharacterAnimRules.BreathOffset(t, 0.4f, CharacterAnimRules.ChestBreathMeters), 1e-4f, "chest breath follows BreathOffset(t, phase, 0.010) at t=" + t.ToString("0.00"));
                Near(hdy, CharacterAnimRules.HeadBobMeters * Mathf.Sin(CharacterAnimRules.BreathOmega * t + 0.4f + CharacterAnimRules.HeadBobLag), 1e-4f, "head bob follows the lagged breath wave at t=" + t.ToString("0.00"));
                Near(a2.model.localPosition.y, dy, 1e-6f, "same phase -> identical breathing (deterministic)");
                float d = Math.Abs(a.model.localPosition.y - b.model.localPosition.y);
                if (d > diff) diff = d;
            }
            Check.InRange(peakRoot, CharacterAnimRules.ChestBreathMeters * 0.98f, CharacterAnimRules.ChestBreathMeters + 1e-4f, "limbless chest breath peaks at 0.010 m");
            Check.InRange(peakHead, CharacterAnimRules.HeadBobMeters * 0.95f, CharacterAnimRules.HeadBobMeters + 1e-4f, "head bob peaks at 0.004 m");
            Check.True(diff > 0.012f, "two characters with different phase offsets are out of sync (max diff " + diff.ToString("0.0000") + " m)");
            // 0.25 Hz: the breath crosses zero twice per 4 s cycle (peaks ~2 s apart)
            Check.InRange(CharacterAnimRules.BreathOmega, 1.5f, 1.65f, "angular rate ~1.57 rad/s (0.25 Hz)");

            // limb rig: chest breath capped at 0.006 m; legs untouched by the idle layer
            Rig limb = MakeRig(true, 0.4f);
            float peakLimb = 0f;
            for (int i = 1; i <= 80; i++)
            {
                limb.animator.Step(0.05f, 0f);
                float dy = limb.model.localPosition.y;
                if (Math.Abs(dy) > peakLimb) peakLimb = Math.Abs(dy);
                NearRot(limb.legL.localRotation, Quaternion.identity, 0.01f, "idle layer never moves the legs");
            }
            Check.InRange(peakLimb, CharacterAnimRules.LimbedChestBreathMeters * 0.98f, CharacterAnimRules.LimbedChestBreathMeters + 1e-4f, "limb rig chest breath peaks at 0.006 m");
            Check.True(peakLimb < peakRoot, "limb rig breath is smaller than the limbless chest breath (head bob adds the rest)");

            // determinism of per-character phases: different seeds -> different breathing at the same time
            Rig p1 = MakeRig(false, CharacterAnimRules.PhaseFor(1, 4, "A"));
            Rig p2 = MakeRig(false, CharacterAnimRules.PhaseFor(2, 4, "B"));
            StepN(p1.animator, 10, 0.05f, 0f);
            StepN(p2.animator, 10, 0.05f, 0f);
            Check.True(Math.Abs(p1.model.localPosition.y - p2.model.localPosition.y) > 1e-4f, "seeded phases put two characters out of sync");

            // dt = 0 (paused, timeScale 0 -> Time.deltaTime 0): nothing moves, no NaN
            Vector3 pos = p1.model.localPosition;
            Quaternion headRot = p1.head.localRotation;
            p1.animator.Step(0f, 0f);
            Check.Equal(pos.y, p1.model.localPosition.y, "dt 0: pose frozen (scaled time only)");
            Check.Equal(headRot.y, p1.head.localRotation.y, "dt 0: head frozen");
            p1.animator.Step(float.NaN, float.NaN);
            Check.Equal(pos.y, p1.model.localPosition.y, "NaN dt: pose frozen, no NaN");
            Check.False(float.IsNaN(p1.model.localPosition.y), "no NaN in the model position");
        }

        // ------------------------------------------------------------------ ProceduralCharacter lifecycle

        private static Material FakeMat(string name)
        {
            Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.name = name;
            return m;
        }

        private static GameObject MakeFakeModel(string key, bool limbs)
        {
            GameObject root = new GameObject(key);
            MeshRenderer body = root.AddComponent<MeshRenderer>();
            body.sharedMaterials = new[] { FakeMat("M_" + key + "_skin"), FakeMat("M_" + key + "_top") };
            float k = CharacterModelLibrary.DefaultHeight(key) / CharacterDetailOverlay.ModelReferenceHeight;
            GameObject head = new GameObject("Head");
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, CharacterDetailOverlay.ModelNeckPivot * k, 0f);
            head.AddComponent<MeshRenderer>().sharedMaterials = new[] { FakeMat("M_" + key + "_skin") };
            if (limbs)
            {
                string[] names = key == "Darlene" ? new[] { "LegL", "LegR" } : new[] { "LegL", "LegR", "ArmL", "ArmR" };
                for (int i = 0; i < names.Length; i++)
                {
                    GameObject limb = new GameObject(names[i]);
                    limb.transform.SetParent(root.transform, false);
                    limb.transform.localPosition = new Vector3(0.08f, 0.9f * k, 0f);
                    limb.AddComponent<MeshRenderer>().sharedMaterials = new[] { FakeMat("M_" + key + "_bottom") };
                }
            }
            return root;
        }

        private static void ResetHarness()
        {
            Resources.Clear();
            CharacterModelLibrary.ResetCache();
            CharacterMaterials.ClearCache();
            NameplateAttacher.Calls.Clear();
            Debug.Logs.Clear();
            Debug.Warnings.Clear();
        }

        [Test]
        private void ProceduralCharacter_Animator_LazyOnLimblessNpcs_SelfConfigures_NeverOnPlayer()
        {
            ResetHarness();
            try
            {
                Resources.Register("Characters/Darlene", MakeFakeModel("Darlene", true));
                Resources.Register("Characters/Randy", MakeFakeModel("Randy", false));
                Resources.Register("Characters/Shopkeeper", MakeFakeModel("Shopkeeper", false));
                Resources.Register("Characters/Player", MakeFakeModel("Player", false));
                Resources.Register("Characters/CustomerA", MakeFakeModel("CustomerA", true));
                Resources.Register("Characters/CustomerB", MakeFakeModel("CustomerB", true));

                // limb model: animator exists right after Spawn (T-077 contract), configured with Model wrapper + Head + phase
                GameObject d = CharacterAssembler.SpawnDarlene(null, Vector3.zero, 0f);
                ProceduralCharacter dpc = d.GetComponent<ProceduralCharacter>();
                CharacterWalkAnimator dwalk = d.GetComponent<CharacterWalkAnimator>();
                Check.NotNull(dwalk, "limbed model: CharacterWalkAnimator attached at build time");
                Check.True(ReferenceEquals(dwalk, dpc.WalkAnimator), "WalkAnimator returns the attached animator");
                Check.True(dwalk.HasLimbs, "Darlene walk limbs configured");
                Check.True(dwalk.IsConfigured, "configured");
                Check.True(ReferenceEquals(dwalk.ModelRoot, d.transform.Find("Model")), "ModelRoot = Model wrapper");
                Check.True(ReferenceEquals(dwalk.HeadTransform, CharacterWalkAnimator.FindDeep(d.transform.Find("Model"), "Head")), "HeadTransform = FBX Head child");
                Check.Equal(CharacterAnimRules.PhaseFor(0, (int)CharacterArchetype.Darlene, CharacterPresets.Darlene().DisplayName), dwalk.PhaseOffset, "deterministic idle phase from seed + archetype + display name");

                // limbless model: no animator right after Spawn (EditMode contract) ... until Ensure / first LateUpdate
                GameObject r = CharacterAssembler.SpawnRandy(null, Vector3.zero, 0f);
                ProceduralCharacter rpc = r.GetComponent<ProceduralCharacter>();
                Check.True(rpc.UsesModel, "Randy uses the fake model");
                Check.Equal(null, r.GetComponent<CharacterWalkAnimator>(), "limbless model: no animator immediately after Spawn (EditMode tests rely on this)");
                Check.False(rpc.HasWalkAnimator, "HasWalkAnimator false before ensure");
                CharacterWalkAnimator raw = r.AddComponent<CharacterWalkAnimator>(); // the NPC presenter's raw AddComponent path: Awake self-configures
                Check.True(raw.IsConfigured, "self-configured in Awake via ProceduralCharacter");
                Check.False(raw.HasLimbs, "limbless: walk layer off");
                Check.True(ReferenceEquals(raw.ModelRoot, r.transform.Find("Model")), "self-configured ModelRoot = Model wrapper");
                Check.True(ReferenceEquals(raw.HeadTransform, CharacterWalkAnimator.FindDeep(r.transform.Find("Model"), "Head")), "self-configured HeadTransform = FBX Head");
                Check.Equal(CharacterAnimRules.PhaseFor(0, (int)CharacterArchetype.Randy, CharacterPresets.Randy().DisplayName), raw.PhaseOffset, "Randy phase from seed + archetype + name");
                Check.Equal(1, r.GetComponentsInChildren<CharacterWalkAnimator>(true).Length, "DisallowMultipleComponent / single animator");
                Check.True(ReferenceEquals(raw, rpc.WalkAnimator), "WalkAnimator returns the existing animator");
                Check.True(ReferenceEquals(raw, CharacterWalkAnimator.Ensure(r)), "Ensure returns the same animator");

                // Shopkeeper: nobody called Ensure -> the first ProceduralCharacter.LateUpdate brings the animator up once
                GameObject s = CharacterAssembler.SpawnShopkeeper(null, Vector3.zero, 0f);
                ProceduralCharacter spc = s.GetComponent<ProceduralCharacter>();
                Check.Equal(null, s.GetComponent<CharacterWalkAnimator>(), "Shopkeeper: none after Spawn");
                PcLateUpdate.Invoke(spc, null);
                CharacterWalkAnimator swalk = s.GetComponent<CharacterWalkAnimator>();
                Check.NotNull(swalk, "Shopkeeper: animator created by the first LateUpdate");
                Check.True(swalk.IsConfigured, "Shopkeeper animator configured");
                Check.False(swalk.HasLimbs, "Shopkeeper: no walk limbs");
                PcLateUpdate.Invoke(spc, null);
                Check.True(ReferenceEquals(swalk, s.GetComponent<CharacterWalkAnimator>()), "LateUpdate is idempotent (same animator)");
                Check.Equal(1, s.GetComponentsInChildren<CharacterWalkAnimator>(true).Length, "exactly one animator");
                // stepping it breathes (Model wrapper + Head) within the rules budgets
                float modelBaseY = swalk.ModelRoot.localPosition.y;
                float headBaseY = swalk.HeadTransform.localPosition.y;
                float peakM = 0f, peakH = 0f;
                for (int i = 0; i < 60; i++)
                {
                    swalk.Step(0.05f, 0f);
                    float dm = Math.Abs(swalk.ModelRoot.localPosition.y - modelBaseY);
                    float dh = Math.Abs(swalk.HeadTransform.localPosition.y - headBaseY);
                    if (dm > peakM) peakM = dm;
                    if (dh > peakH) peakH = dh;
                }
                Check.InRange(peakM, 0.007f, CharacterAnimRules.ChestBreathMeters + 1e-4f, "Shopkeeper idle breath on the wrapper");
                Check.InRange(peakH, 0.003f, CharacterAnimRules.HeadBobMeters + 1e-4f, "Shopkeeper head bob");

                // the Player body never gets an animator, even via Ensure / LateUpdate / the pass-through API
                GameObject p = CharacterAssembler.SpawnPlayer(null, Vector3.zero, 0f);
                ProceduralCharacter ppc = p.GetComponent<ProceduralCharacter>();
                Check.True(ppc.IsPlayer, "player flag");
                Check.Equal(null, ppc.WalkAnimator, "WalkAnimator null on the player body");
                Check.Equal(null, ppc.EnsureWalkAnimator(), "EnsureWalkAnimator null on the player body");
                Check.Equal(null, CharacterWalkAnimator.Ensure(p), "CharacterWalkAnimator.Ensure null on the player body");
                PcLateUpdate.Invoke(ppc, null);
                Check.Equal(null, p.GetComponent<CharacterWalkAnimator>(), "player body: no animator after LateUpdate either");
                GameObject target = new GameObject("T"); target.transform.position = new Vector3(0.8f, 0f, 3.0f);
                ppc.SetLookAtTarget(target.transform); // no-op
                ppc.ClearLookAtTarget();
                Check.False(ppc.PlayGesture("wave"), "PlayGesture false on the player body");
                Check.False(ppc.PlayGesture("sale", 1f), "PlayGesture(hold) false on the player body");
                Check.False(ppc.IsPlayingGesture, "IsPlayingGesture false on the player body");
                Check.Equal(string.Empty, ppc.CurrentGesture, "CurrentGesture empty on the player body");
                Check.Equal(null, p.GetComponent<CharacterWalkAnimator>(), "pass-through calls never add an animator to the player");

                // pass-through API + self-config on a limb customer model (Theo's AddComponent path covered above)
                CharacterRecipe c = CharacterRecipeGenerator.Customer(3);
                GameObject cg = CharacterAssembler.Spawn(c, null, Vector3.zero, 0f);
                ProceduralCharacter cpc = cg.GetComponent<ProceduralCharacter>();
                Check.Equal("CustomerB", cpc.ModelKey, "seed 3 -> CustomerB");
                cpc.SetLookAtTarget(target.transform, 0.75f);
                CharacterWalkAnimator cwalk = cg.GetComponent<CharacterWalkAnimator>();
                Check.NotNull(cwalk, "limb customer has the animator at build time");
                Check.True(ReferenceEquals(cwalk, cpc.WalkAnimator), "pass-through used the existing animator");
                Check.True(ReferenceEquals(target.transform, cwalk.LookTarget), "SetLookAtTarget forwarded");
                Check.True(cpc.PlayGesture("talk", 1.5f), "PlayGesture('talk', 1.5) forwarded");
                Check.True(cpc.IsPlayingGesture, "IsPlayingGesture forwarded");
                Check.Equal("talk", cpc.CurrentGesture, "CurrentGesture forwarded");
                cpc.ClearLookAtTarget();
                Check.Equal(null, cwalk.LookTarget, "ClearLookAtTarget forwarded");
                for (int i = 0; i < 6; i++) cwalk.Step(0.05f, 0f);
                Check.True(cwalk.IsPlayingGesture, "talk still held at 0.3 s");
            }
            finally
            {
                ResetHarness();
            }
        }

        [Test]
        private void ProceduralCharacter_Fallback_AnimatesHeadOnly_LookAtAndGesturesWork()
        {
            ResetHarness();
            try
            {
                // no models registered -> procedural fallback: body mesh on the root, only the "Head" child can animate
                GameObject r = CharacterAssembler.SpawnRandy(null, Vector3.zero, 0f);
                ProceduralCharacter pc = r.GetComponent<ProceduralCharacter>();
                Check.False(pc.UsesModel, "fallback path");
                Check.Equal(null, r.GetComponent<CharacterWalkAnimator>(), "fallback: no animator right after Spawn (existing test contract)");
                PcLateUpdate.Invoke(pc, null);
                CharacterWalkAnimator walk = r.GetComponent<CharacterWalkAnimator>();
                Check.NotNull(walk, "fallback: animator brought up by LateUpdate");
                Check.True(walk.IsConfigured, "fallback animator configured");
                Check.False(walk.HasLimbs, "fallback has no limbs");
                Check.Equal(null, walk.ModelRoot, "fallback has no Model wrapper (the body mesh sits on the root - never moved)");
                Check.NotNull(walk.HeadTransform, "fallback animator binds the fallback Head child");
                Check.True(ReferenceEquals(walk.HeadTransform, pc.HeadTransform), "HeadTransform is the ProceduralCharacter's Head");
                Check.Equal(CharacterAnimRules.PhaseFor(0, (int)CharacterArchetype.Randy, CharacterPresets.Randy().DisplayName), walk.PhaseOffset, "fallback phase from seed + archetype + name");

                Vector3 rootPos = r.transform.localPosition;
                Quaternion rootRot = r.transform.localRotation;
                Vector3 headBase = walk.HeadTransform.localPosition;
                float peakHeadY = 0f;
                for (int i = 0; i < 60; i++)
                {
                    walk.Step(0.05f, 0f);
                    peakHeadY = Math.Max(peakHeadY, Math.Abs(walk.HeadTransform.localPosition.y - headBase.y));
                }
                Check.InRange(peakHeadY, 0.003f, CharacterAnimRules.HeadBobMeters + 1e-4f, "fallback: Head bobs within 0.004 m");
                Check.Equal(rootPos.x, r.transform.localPosition.x, "fallback: character root untouched (x)");
                Check.Equal(rootPos.y, r.transform.localPosition.y, "fallback: character root untouched (y)");
                Check.Equal(rootRot.y, r.transform.localRotation.y, "fallback: character root rotation untouched");

                // look-at on the fallback: no torso transform -> the Head takes the full clamped yaw
                GameObject target = new GameObject("Player");
                target.transform.position = new Vector3(0.8f, 0f, 3.0f);
                pc.SetLookAtTarget(target.transform);
                for (int i = 0; i < 20; i++) walk.Step(0.05f, 0f);
                float expYaw, expPitch;
                Vector3 eye = walk.HeadTransform.position;
                Vector3 tp = new Vector3(0.8f, CharacterAnimRules.LookTargetEyeHeight, 3.0f);
                CharacterAnimRules.LookAtAngles(eye, tp, 0f, CharacterAnimRules.LookHeadYawMaxDeg, CharacterAnimRules.LookHeadPitchMaxDeg, out expYaw, out expPitch);
                Near(walk.LookBlend, 1f, 1e-4f, "fallback look blend 1");
                Near(walk.LookTorsoYawDeg, 0f, 1e-4f, "fallback: no torso share (no Model wrapper)");
                Near(walk.LookYawDeg, expYaw, 0.05f, "fallback LookYawDeg");
                float headYaw = EulerY(walk.HeadTransform.localRotation) - EulerY(Quaternion.identity);
                Check.True(Math.Abs(headYaw) >= 5f, "fallback: Head turns toward the target (yaw " + headYaw.ToString("0.0") + " deg)");
                // head pitch includes the look pitch on top of the idle sway
                Check.True(EulerX(walk.HeadTransform.localRotation) < 0f || Math.Abs(EulerX(walk.HeadTransform.localRotation)) < 3f, "fallback: head pitch sane");

                // gesture on the fallback: head nod part plays
                pc.ClearLookAtTarget();
                for (int i = 0; i < 20; i++) walk.Step(0.05f, 0f);
                Check.True(pc.PlayGesture("nod"), "fallback accepts PlayGesture('nod')");
                float before = EulerX(walk.HeadTransform.localRotation);
                for (int i = 0; i < 6; i++) walk.Step(0.05f, 0f);
                Check.True(pc.IsPlayingGesture && pc.CurrentGesture == "nod", "fallback gesture state");
                Check.True(Math.Abs(EulerX(walk.HeadTransform.localRotation) - before) > 4f, "fallback: nod moves the Head pitch");
                for (int i = 0; i < 8; i++) walk.Step(0.05f, 0f);
                Check.False(pc.IsPlayingGesture, "fallback nod ends after its 0.6 s");

                // model -> fallback rebuild on a limbed character: the stale animator is re-bound to the fallback Head
                ResetHarness();
                Resources.Register("Characters/Darlene", MakeFakeModel("Darlene", true));
                GameObject d = CharacterAssembler.SpawnDarlene(null, Vector3.zero, 0f);
                ProceduralCharacter dpc = d.GetComponent<ProceduralCharacter>();
                CharacterWalkAnimator dwalk = d.GetComponent<CharacterWalkAnimator>();
                Check.True(dpc.UsesModel && dwalk.HasLimbs, "Darlene on the model path with limbs");
                ResetHarness(); // models gone -> the rebuild falls back to the procedural mesh
                dpc.Rebuild(CharacterPresets.Darlene());
                Check.False(dpc.UsesModel, "rebuilt onto the procedural fallback");
                Check.True(ReferenceEquals(dwalk, d.GetComponent<CharacterWalkAnimator>()), "same animator kept across the rebuild");
                Check.False(dwalk.HasLimbs, "fallback has no limbs");
                Check.Equal(null, dwalk.ModelRoot, "fallback: ModelRoot cleared (no wrapper)");
                Check.True(ReferenceEquals(dwalk.HeadTransform, dpc.HeadTransform), "fallback: animator re-bound to the fallback Head");
                Check.Equal(1, d.GetComponentsInChildren<CharacterWalkAnimator>(true).Length, "still exactly one animator");
                dwalk.Step(0.05f, 1.3f);
                Check.Equal(0f, dwalk.Amplitude, "fallback: walk layer inert");
            }
            finally
            {
                ResetHarness();
            }
        }

        // ------------------------------------------------------------------ slow idle life: head tilt + weight shift

        [Test]
        private void IdleTilt_AndWeightShift_OnlyInIdleLayer_ComposesWithLookAtAndGesture()
        {
            // --- limbless rig: head roll = breath micro roll + slow tilt (0.125 Hz, +-2.5 deg); wrapper x = weight shift ---
            Rig r = MakeRig(false, 0f);
            float peakTilt = 0f, peakShift = 0f, peakRoll = 0f, peakRollNoTilt = 0f;
            float peakHeadY = 0f;
            for (int i = 1; i <= 160; i++) // 8 s = one full 0.125 Hz tilt cycle
            {
                r.animator.Step(0.05f, 0f);
                float t = i * 0.05f;
                float theta = CharacterAnimRules.BreathOmega * t;
                float breathRoll = CharacterAnimRules.HeadRollDeg * Mathf.Sin(theta + CharacterAnimRules.HeadRollPhase);
                float tilt = CharacterAnimRules.HeadTiltOffset(t, 0f, 1f);
                float breathPitch = CharacterAnimRules.HeadPitchDeg * Mathf.Sin(theta + CharacterAnimRules.HeadPitchPhase);
                float breathYaw = CharacterAnimRules.HeadYawDeg * Mathf.Sin(theta + CharacterAnimRules.HeadYawPhase);
                float expRoll = breathRoll + tilt;
                Near(EulerZ(r.head.localRotation), expRoll, 0.15f, "head roll = breath micro roll + HeadTiltOffset(t, phase, 1) at t=" + t.ToString("0.00"));
                Near(EulerX(r.head.localRotation), breathPitch, 0.15f, "head pitch unchanged by the slow tilt");
                Near(EulerY(r.head.localRotation), breathYaw, 0.15f, "head yaw unchanged by the slow tilt");
                float expShift = CharacterAnimRules.TorsoShiftMeters(t, 0f, 1f);
                Near(r.model.localPosition.x, expShift, 1e-4f, "Model wrapper local X = TorsoShiftMeters (lateral weight shift) at t=" + t.ToString("0.00"));
                Near(r.model.localPosition.z, 0f, 1e-6f, "weight shift never moves the wrapper in Z");
                float expShiftRoll = CharacterAnimRules.TorsoShiftDeg(t, 0f, 1f);
                float chestRoll = CharacterAnimRules.ChestRollDeg * Mathf.Sin(theta + CharacterAnimRules.ChestRollPhase);
                float chestPitch = CharacterAnimRules.ChestPitchDeg * Mathf.Sin(theta + CharacterAnimRules.ChestPitchPhase);
                float chestYaw = CharacterAnimRules.ChestYawDeg * Mathf.Sin(theta + CharacterAnimRules.ChestYawPhase);
                NearRot(r.model.localRotation, Quaternion.Euler(chestPitch, chestYaw, chestRoll + expShiftRoll), 0.2f, "torso rotation = breath sway + weight-shift roll at t=" + t.ToString("0.00"));
                // breathing semantics kept: Head.localPosition.y still bobs +-0.004 m, chest y = BreathOffset(0.010 m)
                float headBob = CharacterAnimRules.HeadBobMeters * Mathf.Sin(theta + CharacterAnimRules.HeadBobLag);
                Near(r.head.localPosition.y - 1.50f, headBob, 1e-4f, "Head bob semantics kept (0.004 m, lagging the breath)");
                Near(r.model.localPosition.y, CharacterAnimRules.BreathOffset(t, 0f, CharacterAnimRules.ChestBreathMeters), 1e-4f, "limbless chest breath semantics kept (0.010 m)");
                if (Mathf.Abs(tilt) > peakTilt) peakTilt = Mathf.Abs(tilt);
                if (Mathf.Abs(expShift) > peakShift) peakShift = Mathf.Abs(expShift);
                if (Mathf.Abs(expRoll) > peakRoll) peakRoll = Mathf.Abs(expRoll);
                if (Mathf.Abs(breathRoll) > peakRollNoTilt) peakRollNoTilt = Mathf.Abs(breathRoll);
                if (Mathf.Abs(headBob) > peakHeadY) peakHeadY = Mathf.Abs(headBob);
            }
            Check.InRange(peakTilt, 2.0f, 3.0f, "slow head tilt reaches 2.0-3.0 deg over the cycle");
            Check.InRange(peakTilt, CharacterAnimRules.HeadTiltDeg * 0.99f, CharacterAnimRules.HeadTiltDeg + 1e-3f, "tilt reaches +-HeadTiltDeg");
            Check.InRange(peakShift, CharacterAnimRules.TorsoSwayMeters * 0.99f, CharacterAnimRules.TorsoSwayMeters + 1e-5f, "lateral weight shift reaches +-0.35 cm");
            Check.InRange(peakShift, 0f, 0.0035f + 1e-6f, "lateral weight shift <= 0.35 cm");
            Check.True(peakRoll > peakRollNoTilt + 1f, "the tilt visibly adds to the breath roll");
            Check.InRange(peakHeadY, CharacterAnimRules.HeadBobMeters * 0.95f, CharacterAnimRules.HeadBobMeters + 1e-4f, "head bob peak still 0.004 m");
            Check.False(r.animator.transform.localRotation.x != 0f || r.animator.transform.localPosition.x != 0f, "character root untouched by tilt / weight shift");

            // --- walking (limbed rig): at full amplitude every idle term is 0 -> tilt / weight shift do not fight the walk ---
            Rig w = MakeRig(true, 0f);
            StepN(w.animator, 4, 0.05f, 1.3f);
            Check.Equal(1f, w.animator.Amplitude, "walk amplitude 1");
            for (int i = 0; i < 12; i++)
            {
                w.animator.Step(0.05f, 1.3f);
                Near(EulerZ(w.head.localRotation), 0f, 0.01f, "walking: no head tilt / idle roll (head Euler Z = 0)");
                Near(w.model.localPosition.x, 0f, 1e-6f, "walking: no lateral weight shift (Model x = rest)");
            }
            // partial amplitude: tilt and weight shift scale by idleW = 1 - amplitude
            Rig half = MakeRig(false, 0f);
            StepN(half.animator, 1, 0.05f, 0f); // t = 0.05, idleW 1
            Near(EulerZ(half.head.localRotation), CharacterAnimRules.HeadRollDeg * Mathf.Sin(CharacterAnimRules.BreathOmega * 0.05f + CharacterAnimRules.HeadRollPhase) + CharacterAnimRules.HeadTiltOffset(0.05f, 0f, 1f), 0.1f, "idle rig: tilt at idleW 1");
            Rig limb = MakeRig(true, 0f);
            limb.animator.Step(0.05f, 1.3f); // amplitude 0.3 -> idleW 0.7
            float idleW = 1f - limb.animator.Amplitude;
            Near(idleW, 0.7f, 1e-4f, "idle weight 0.7 at amplitude 0.3");
            float rollHalf = CharacterAnimRules.HeadRollDeg * idleW * Mathf.Sin(CharacterAnimRules.BreathOmega * 0.05f + CharacterAnimRules.HeadRollPhase) + CharacterAnimRules.HeadTiltOffset(0.05f, 0f, idleW);
            Near(EulerZ(limb.head.localRotation), rollHalf, 0.15f, "partial amplitude: tilt/dle roll scaled by (1 - amplitude)");
            Near(limb.model.localPosition.x, CharacterAnimRules.TorsoShiftMeters(0.05f, 0f, idleW), 1e-4f, "partial amplitude: weight shift scaled by (1 - amplitude)");

            // --- look-at composes on top: idle baseline (incl. tilt) first, look deltas added in the same rest-pose Euler ---
            Rig l = MakeRig(false, 0f);
            Rig twin = MakeRig(false, 0f);
            GameObject targetGo = new GameObject("Player");
            targetGo.transform.position = new Vector3(0.8f, 0f, 3.0f);
            l.animator.SetLookAtTarget(targetGo.transform);
            StepN(l.animator, 164, 0.05f, 0f); // t = 8.2 s
            StepN(twin.animator, 164, 0.05f, 0f);
            float tl = 8.2f;
            float thetaL = CharacterAnimRules.BreathOmega * tl;
            float lRoll = CharacterAnimRules.HeadRollDeg * Mathf.Sin(thetaL + CharacterAnimRules.HeadRollPhase) + CharacterAnimRules.HeadTiltOffset(tl, 0f, 1f);
            float lPitch = CharacterAnimRules.HeadPitchDeg * Mathf.Sin(thetaL + CharacterAnimRules.HeadPitchPhase);
            float lYaw = CharacterAnimRules.HeadYawDeg * Mathf.Sin(thetaL + CharacterAnimRules.HeadYawPhase);
            Check.InRange(l.animator.LookBlend, 0.99f, 1f, "look-at blended in");
            Check.True(Mathf.Abs(l.animator.LookYawDeg) > 5f, "look-at yaw toward the target");
            float lookPitch = l.animator.LookPitchDeg * l.animator.LookBlend;
            float lookYaw = (l.animator.LookYawDeg - l.animator.LookTorsoYawDeg) * l.animator.LookBlend;
            NearRot(l.head.localRotation, Quaternion.Euler(lPitch + lookPitch, lYaw + lookYaw, lRoll), 0.25f, "look-at pitch/yaw added on top of the idle tilt (rest pose * Euler(idle + look))");
            NearRot(twin.head.localRotation, Quaternion.Euler(lPitch, lYaw, lRoll), 0.15f, "twin without look-at = pure idle pose (with tilt)");
            Check.InRange(EulerZ(l.head.localRotation), lRoll - 0.6f, lRoll + 0.6f, "tilt survives look-at");
            Check.InRange(l.animator.LookYawDeg, 14.5f, 15.3f, "look-at yaw sane (~15 deg right target)");
            l.animator.ClearLookAtTarget();

            // --- gesture composes on top of the idle tilt too (react on a limbed rig, acknowledge on a limbless one) ---
            Rig g = MakeRig(false, 0f);
            Rig gTwin = MakeRig(false, 0f);
            Check.True(g.animator.PlayGesture("react"), "react accepted");
            StepN(g.animator, 5, 0.05f, 0f); // 0.25 s -> t01 = 0.5
            StepN(gTwin.animator, 5, 0.05f, 0f);
            float tg = 0.25f;
            float gTheta = CharacterAnimRules.BreathOmega * tg;
            GestureSample reactMid = CharacterAnimRules.GesturePose(CharacterGesture.React, 0.5f);
            float gPitch = CharacterAnimRules.HeadPitchDeg * Mathf.Sin(gTheta + CharacterAnimRules.HeadPitchPhase) + reactMid.HeadNodDeg;
            float gYaw = CharacterAnimRules.HeadYawDeg * Mathf.Sin(gTheta + CharacterAnimRules.HeadYawPhase) + reactMid.HeadYawDeg;
            float gRoll = CharacterAnimRules.HeadRollDeg * Mathf.Sin(gTheta + CharacterAnimRules.HeadRollPhase) + CharacterAnimRules.HeadTiltOffset(tg, 0f, 1f) + reactMid.HeadTiltDeg;
            NearRot(g.head.localRotation, Quaternion.Euler(gPitch, gYaw, gRoll), 0.2f, "react head delta (back/up + tiny tilt) adds on top of the idle tilt");
            float gTorsoPitch = CharacterAnimRules.ChestPitchDeg * Mathf.Sin(gTheta + CharacterAnimRules.ChestPitchPhase) + reactMid.TorsoLeanDeg;
            Near(EulerX(g.model.localRotation), gTorsoPitch, 0.2f, "react torso lean-back adds on top of the idle chest sway");
            Near(g.model.localPosition.x, CharacterAnimRules.TorsoShiftMeters(tg, 0f, 1f), 1e-4f, "weight shift stays under the gesture");
            Check.InRange(EulerX(g.head.localRotation) - EulerX(gTwin.head.localRotation), -8f, -6f, "react head pulls back/up 6-8 deg vs the idle twin");
        }

        // ------------------------------------------------------------------ acknowledge / react

        [Test]
        private void Gestures_AcknowledgeReact_PlayRetriggerIgnoreHold()
        {
            // ---- acknowledge: short nod 10-12 deg + 3-4 deg tilt, returns cleanly, duration 0.55 s ----
            Rig a = MakeRig(true, 0f);
            Rig aTwin = MakeRig(true, 0f);
            Check.True(a.animator.PlayGesture("ACKNOWLEDGE"), "PlayGesture('ACKNOWLEDGE') accepted (case-insensitive)");
            Check.Equal("acknowledge", a.animator.CurrentGesture, "CurrentGesture canonical 'acknowledge'");
            StepN(a.animator, 5, 0.05f, 0f); // 0.25 s of 0.55 s -> t01 = 0.4545 (nod ~10.8 deg, tilt ~3.5 deg)
            StepN(aTwin.animator, 5, 0.05f, 0f);
            float nod = EulerX(a.head.localRotation) - EulerX(aTwin.head.localRotation);
            float tilt = EulerZ(a.head.localRotation) - EulerZ(aTwin.head.localRotation);
            Check.InRange(nod, 9f, 12f, "acknowledge: head nods down 10-12 deg");
            Check.InRange(tilt, 2.6f, 4f, "acknowledge: head tilts 3-4 deg");
            Check.InRange(Angle(a.armR.localRotation, aTwin.armR.localRotation), 0f, 0.1f, "acknowledge leaves the right arm alone");
            Check.InRange(Angle(a.armL.localRotation, aTwin.armL.localRotation), 0f, 0.1f, "acknowledge leaves the left arm alone");
            Check.InRange(Angle(a.legL.localRotation, aTwin.legL.localRotation), 0f, 0.01f, "acknowledge never moves the legs");
            StepN(a.animator, 5, 0.05f, 0f); // 0.5 s < 0.55 s
            StepN(aTwin.animator, 5, 0.05f, 0f);
            Check.True(a.animator.IsPlayingGesture, "acknowledge still playing at 0.5 s (0.55 s cycle)");
            Check.InRange(a.animator.GestureTime, 0.49f, 0.51f, "GestureTime counts");
            StepN(a.animator, 2, 0.05f, 0f); // 0.6 s >= 0.55 s
            StepN(aTwin.animator, 2, 0.05f, 0f);
            Check.False(a.animator.IsPlayingGesture, "acknowledge ends after its 0.55 s cycle");
            Check.Equal(string.Empty, a.animator.CurrentGesture, "CurrentGesture empty after the cycle");
            Check.InRange(Angle(a.head.localRotation, aTwin.head.localRotation), 0f, 0.1f, "acknowledge returns cleanly (head back on the idle pose)");
            Check.InRange(Angle(a.model.localRotation, aTwin.model.localRotation), 0f, 0.1f, "acknowledge returns cleanly (torso back on the idle pose)");

            // ---- react: startle / flinch — head back/up 7 deg, torso back 3 deg, both arms guard 10 deg, 0.5 s ----
            Rig r = MakeRig(true, 0f);
            Rig rTwin = MakeRig(true, 0f);
            Check.True(r.animator.PlayGesture("React"), "PlayGesture('React') accepted (case-insensitive)");
            Check.Equal("react", r.animator.CurrentGesture, "CurrentGesture canonical 'react'");
            StepN(r.animator, 5, 0.05f, 0f); // 0.25 s -> t01 = 0.5
            StepN(rTwin.animator, 5, 0.05f, 0f);
            float headBack = EulerX(r.head.localRotation) - EulerX(rTwin.head.localRotation);
            float leanBack = EulerX(r.model.localRotation) - EulerX(rTwin.model.localRotation);
            Check.InRange(headBack, -8f, -6f, "react: head pulls back/up 6-8 deg (negative Euler X)");
            Check.InRange(leanBack, -3.5f, -2.5f, "react: torso leans back ~3 deg");
            Check.InRange(Angle(r.armR.localRotation, rTwin.armR.localRotation), 8.5f, 11.5f, "react: right arm guards (~10 deg)");
            Check.InRange(Angle(r.armL.localRotation, rTwin.armL.localRotation), 8.5f, 11.5f, "react: left arm guards (~10 deg)");
            Check.InRange(Angle(r.legL.localRotation, rTwin.legL.localRotation), 0f, 0.01f, "react never moves the legs");
            StepN(r.animator, 4, 0.05f, 0f); // 0.45 s < 0.5 s
            Check.True(r.animator.IsPlayingGesture, "react still playing at 0.45 s");
            StepN(r.animator, 1, 0.05f, 0f); // 0.5 s >= duration
            StepN(rTwin.animator, 5, 0.05f, 0f);
            Check.False(r.animator.IsPlayingGesture, "react ends after its 0.5 s cycle");
            Check.Equal(string.Empty, r.animator.CurrentGesture, "CurrentGesture empty after react");
            Check.InRange(Angle(r.head.localRotation, rTwin.head.localRotation), 0f, 0.1f, "react settles back to the idle pose (head)");
            Check.InRange(Angle(r.model.localRotation, rTwin.model.localRotation), 0f, 0.1f, "react settles back to the idle pose (torso)");
            Check.InRange(Angle(r.armR.localRotation, rTwin.armR.localRotation), 0f, 0.1f, "react settles back to the idle pose (right arm)");
            Check.InRange(Angle(r.armL.localRotation, rTwin.armL.localRotation), 0f, 0.1f, "react settles back to the idle pose (left arm)");

            // limbless rig: react plays its head/torso part (no arm transforms, no exception)
            Rig noArms = MakeRig(false, 0f);
            Rig noArmsTwin = MakeRig(false, 0f);
            Check.True(noArms.animator.PlayGesture("react", 0f), "limbless rig accepts react");
            StepN(noArms.animator, 5, 0.05f, 0f);
            StepN(noArmsTwin.animator, 5, 0.05f, 0f);
            Check.InRange(EulerX(noArms.head.localRotation) - EulerX(noArmsTwin.head.localRotation), -8f, -6f, "limbless react: head still pulls back/up");
            Check.InRange(EulerX(noArms.model.localRotation) - EulerX(noArmsTwin.model.localRotation), -3.5f, -2.5f, "limbless react: torso still leans back");
            StepN(noArms.animator, 5, 0.05f, 0f);
            Check.False(noArms.animator.IsPlayingGesture, "limbless react ends after 0.5 s");

            // acknowledge on a limbless rig: nod + tilt still play
            Rig noArmsAck = MakeRig(false, 0f);
            Rig noArmsAckTwin = MakeRig(false, 0f);
            Check.True(noArmsAck.animator.PlayGesture("acknowledge"), "limbless rig accepts acknowledge");
            StepN(noArmsAck.animator, 5, 0.05f, 0f);
            StepN(noArmsAckTwin.animator, 5, 0.05f, 0f);
            Check.InRange(EulerX(noArmsAck.head.localRotation) - EulerX(noArmsAckTwin.head.localRotation), 9f, 12f, "limbless acknowledge: nod plays");
            Check.InRange(EulerZ(noArmsAck.head.localRotation) - EulerZ(noArmsAckTwin.head.localRotation), 2.6f, 4f, "limbless acknowledge: tilt plays");

            // gestures compose with walking (react guard on top of the walk arm swing)
            Rig w = MakeRig(true, 0f);
            Rig wTwin = MakeRig(true, 0f);
            StepN(w.animator, 4, 0.05f, 1.3f);
            StepN(wTwin.animator, 4, 0.05f, 1.3f);
            Check.True(w.animator.PlayGesture("react"), "react while walking");
            StepN(w.animator, 5, 0.05f, 1.3f);
            StepN(wTwin.animator, 5, 0.05f, 1.3f);
            Check.InRange(Angle(w.armR.localRotation, wTwin.armR.localRotation), 8.5f, 11.5f, "react arm guard adds on top of the walk arm swing");
            NearRot(w.legL.localRotation, wTwin.legL.localRotation, 0.01f, "walking legs unaffected by react");

            // ---- re-trigger restarts and replaces; unknown names are ignored and leave the state untouched ----
            Rig x = MakeRig(true, 0f);
            Check.True(x.animator.PlayGesture("acknowledge"), "acknowledge");
            StepN(x.animator, 3, 0.05f, 0f);
            Check.True(x.animator.GestureTime > 0.14f, "acknowledge time advanced");
            Check.True(x.animator.PlayGesture("react"), "re-trigger with react replaces the gesture");
            Check.Equal("react", x.animator.CurrentGesture, "re-trigger replaces the gesture name");
            Check.Equal(0f, x.animator.GestureTime, "re-trigger restarts the cycle");
            StepN(x.animator, 2, 0.05f, 0f);
            Check.True(x.animator.PlayGesture("React"), "re-trigger with the same gesture");
            Check.Equal("react", x.animator.CurrentGesture, "same-gesture re-trigger keeps the name");
            Check.Equal(0f, x.animator.GestureTime, "same-gesture re-trigger restarts the cycle");
            float timeBefore = x.animator.GestureTime;
            Check.False(x.animator.PlayGesture("ack"), "unknown 'ack' ignored");
            Check.False(x.animator.PlayGesture("jump"), "unknown 'jump' ignored");
            Check.Equal("react", x.animator.CurrentGesture, "ignored trigger leaves the playing gesture untouched");
            Check.Equal(timeBefore, x.animator.GestureTime, "ignored trigger leaves the timer untouched");
            x.animator.ClearGesture();
            Check.False(x.animator.IsPlayingGesture, "ClearGesture stops the new gestures too");

            // ---- holdSeconds loops the cycle like the existing gestures ----
            Rig h = MakeRig(true, 0f);
            Rig hTwin = MakeRig(true, 0f);
            Check.True(h.animator.PlayGesture("acknowledge", 1.4f), "acknowledge held 1.4 s");
            StepN(h.animator, 11, 0.05f, 0f); // 0.55 s: end of first cycle, second cycle starts
            StepN(hTwin.animator, 11, 0.05f, 0f);
            Check.True(h.animator.IsPlayingGesture, "held acknowledge still playing after one cycle");
            StepN(h.animator, 5, 0.05f, 0f); // 0.8 s -> second cycle t01 = (0.8 % 0.55)/0.55 = 0.4545
            StepN(hTwin.animator, 5, 0.05f, 0f);
            Check.InRange(EulerX(h.head.localRotation) - EulerX(hTwin.head.localRotation), 9f, 12f, "held acknowledge loops its nod in the second cycle");
            StepN(h.animator, 13, 0.05f, 0f); // 1.45 s > 1.4 s
            Check.False(h.animator.IsPlayingGesture, "held acknowledge ends at the end of its hold window");
            StepN(hTwin.animator, 13, 0.05f, 0f);
            Check.InRange(Angle(h.head.localRotation, hTwin.head.localRotation), 0f, 0.1f, "after the hold the head is back on the idle pose");
        }

        // ------------------------------------------------------------------ source guards

        private static string SourceFile(string fileName)
        {
            string rel = "Assets/_Project/Scripts/Gameplay/Characters/" + fileName;
            string[] starts = { System.IO.Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < starts.Length; s++)
            {
                if (string.IsNullOrEmpty(starts[s])) continue;
                System.IO.DirectoryInfo dir;
                try { dir = new System.IO.DirectoryInfo(starts[s]); } catch (Exception) { continue; }
                for (int depth = 0; depth < 12 && dir != null; depth++)
                {
                    string candidate = System.IO.Path.Combine(dir.FullName, rel);
                    if (System.IO.File.Exists(candidate)) return System.IO.File.ReadAllText(candidate);
                    dir = dir.Parent;
                }
            }
            return null;
        }

        /// <summary>Removes // line comments (the files use no URLs / string literals containing //).</summary>
        private static string StripComments(string code)
        {
            string[] lines = code.Replace("\r", "").Split('\n');
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                int cut = lines[i].IndexOf("//", StringComparison.Ordinal);
                sb.Append(cut >= 0 ? lines[i].Substring(0, cut) : lines[i]).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>Body of the first method starting at <paramref name="signature"/> (brace-matched).</summary>
        private static string MethodBody(string code, string signature)
        {
            int start = code.IndexOf(signature, StringComparison.Ordinal);
            if (start < 0) return null;
            int open = code.IndexOf('{', start);
            if (open < 0) return null;
            int depth = 0;
            for (int i = open; i < code.Length; i++)
            {
                if (code[i] == '{') depth++;
                else if (code[i] == '}')
                {
                    depth--;
                    if (depth == 0) return code.Substring(open, i - open + 1);
                }
            }
            return null;
        }

        private static void NoAllocationTokens(string body, string label)
        {
            Check.True(body != null, label + ": body found");
            string[] banned = { "new ", "string.Format", ".ToString(", "System.Linq", "Linq", "GetComponentsInChildren", "GetComponents<", "string.Concat", "StringBuilder", "List<", "ToArray(", "ToLower(", "ToUpper(" };
            for (int i = 0; i < banned.Length; i++) Check.False(body.Contains(banned[i]), label + ": per-frame body must not allocate / use '" + banned[i] + "'");
            // string concatenation with literals
            Check.False(body.Contains(" + \"") || body.Contains("\" +"), label + ": no string concatenation in the per-frame body");
        }

        [Test]
        private void Animator_ApiSurface_AndSourceGuards()
        {
            // --- public API (exact signatures for the NPC presenter / tests) ---
            Type t = typeof(CharacterWalkAnimator);
            MethodInfo setLook = t.GetMethod("SetLookAtTarget", new[] { typeof(Transform), typeof(float) });
            Check.NotNull(setLook, "SetLookAtTarget(Transform, float)");
            Check.True(setLook.GetParameters()[1].HasDefaultValue && Math.Abs((float)setLook.GetParameters()[1].DefaultValue - 1f) < 1e-6f, "SetLookAtTarget weight default = 1");
            Check.Equal(typeof(void), setLook.ReturnType, "SetLookAtTarget returns void");
            MethodInfo clearLook = t.GetMethod("ClearLookAtTarget", Type.EmptyTypes);
            Check.NotNull(clearLook, "ClearLookAtTarget()");
            MethodInfo play1 = t.GetMethod("PlayGesture", new[] { typeof(string) });
            MethodInfo play2 = t.GetMethod("PlayGesture", new[] { typeof(string), typeof(float) });
            Check.NotNull(play1, "PlayGesture(string)");
            Check.NotNull(play2, "PlayGesture(string, float)");
            Check.Equal(typeof(bool), play1.ReturnType, "PlayGesture returns bool");
            Check.Equal(typeof(bool), play2.ReturnType, "PlayGesture(string,float) returns bool");
            Check.NotNull(t.GetProperty("IsPlayingGesture"), "IsPlayingGesture property");
            Check.Equal(typeof(bool), t.GetProperty("IsPlayingGesture").PropertyType, "IsPlayingGesture type");
            Check.NotNull(t.GetProperty("CurrentGesture"), "CurrentGesture property");
            Check.Equal(typeof(string), t.GetProperty("CurrentGesture").PropertyType, "CurrentGesture type");
            Check.NotNull(t.GetProperty("HeadTransform"), "HeadTransform property");
            Check.NotNull(t.GetProperty("IsConfigured"), "IsConfigured property");
            Check.NotNull(t.GetMethod("Ensure", BindingFlags.Public | BindingFlags.Static), "static Ensure(GameObject)");
            Check.NotNull(t.GetMethod("Configure", new[] { typeof(Transform) }), "legacy Configure(Transform) kept");
            Check.NotNull(t.GetMethod("Configure", new[] { typeof(Transform), typeof(Transform), typeof(float) }), "extended Configure(Transform, Transform, float)");
            Check.NotNull(t.GetMethod("Step", new[] { typeof(float), typeof(float) }), "Step(float, float) kept");
            Check.NotNull(t.GetMethod("ResetPose", Type.EmptyTypes), "ResetPose() kept");
            // ProceduralCharacter pass-throughs
            Type pct = typeof(ProceduralCharacter);
            Check.NotNull(pct.GetProperty("WalkAnimator"), "ProceduralCharacter.WalkAnimator");
            Check.NotNull(pct.GetMethod("EnsureWalkAnimator"), "ProceduralCharacter.EnsureWalkAnimator");
            Check.NotNull(pct.GetMethod("SetLookAtTarget", new[] { typeof(Transform), typeof(float) }), "ProceduralCharacter.SetLookAtTarget");
            Check.NotNull(pct.GetMethod("ClearLookAtTarget", Type.EmptyTypes), "ProceduralCharacter.ClearLookAtTarget");
            Check.NotNull(pct.GetMethod("PlayGesture", new[] { typeof(string) }), "ProceduralCharacter.PlayGesture(string)");
            Check.NotNull(pct.GetMethod("PlayGesture", new[] { typeof(string), typeof(float) }), "ProceduralCharacter.PlayGesture(string,float)");
            Check.NotNull(pct.GetProperty("IsPlayingGesture"), "ProceduralCharacter.IsPlayingGesture");
            Check.NotNull(pct.GetProperty("CurrentGesture"), "ProceduralCharacter.CurrentGesture");
            Check.NotNull(PcLateUpdate, "ProceduralCharacter.LateUpdate (lazy animator bring-up)");

            // --- source guards ---
            string walkSrc = SourceFile("CharacterWalkAnimator.cs");
            string rulesSrc = SourceFile("CharacterAnimRules.cs");
            string pcSrc = SourceFile("ProceduralCharacter.cs");
            if (walkSrc == null || rulesSrc == null || pcSrc == null) return; // sources not found (packaged run): reflection checks above still ran
            string walk = StripComments(walkSrc);
            string rules = StripComments(rulesSrc);
            string pc = StripComments(pcSrc);

            // head rotation / root motion compose from the captured base pose
            Check.True(walk.Contains("_baseHeadRotation * Quaternion.Euler("), "head rotation composes from the captured base (_baseHeadRotation * offset)");
            Check.True(walk.Contains("_head.localPosition = headPos"), "head bob writes base position + offset");
            Check.True(walk.Contains("_baseRootRotation * Quaternion.Euler("), "model root rotation composes from the captured base");
            Check.True(walk.Contains("_baseRootPosition"), "model root position composes from the captured base");
            Check.True(walk.Contains("_baseArmL * Quaternion.Euler(") && walk.Contains("_baseArmR * Quaternion.Euler("), "arm gestures/sway compose from the captured arm base rotations");
            Check.True(walk.Contains("_baseLegL * Quaternion.Euler(") && walk.Contains("_baseLegR * Quaternion.Euler("), "leg swing composes from the captured leg base rotations");
            // the character root transform is never rotated / moved by the animator
            Check.False(walk.Contains("transform.localRotation =") || walk.Contains("transform.rotation =") || walk.Contains("transform.localPosition =") || walk.Contains("transform.position ="), "animator never writes its own (root) transform");
            Check.True(walk.Contains("transform.eulerAngles.y"), "look-at facing comes from the root's yaw (read-only)");
            // scaled time only
            Check.False(walk.Contains("unscaledDeltaTime") || walk.Contains("unscaledTime") || walk.Contains("realtimeSinceStartup"), "animator uses scaled time only (pauses with timeScale 0)");
            Check.True(walk.Contains("Time.deltaTime"), "animator reads Time.deltaTime");
            // look-at / gesture state machine present
            Check.True(walk.Contains("public void SetLookAtTarget(Transform target, float weight = 1f)"), "SetLookAtTarget signature");
            Check.True(walk.Contains("public void ClearLookAtTarget()"), "ClearLookAtTarget signature");
            Check.True(walk.Contains("public bool PlayGesture(string kind)"), "PlayGesture(string) signature");
            Check.True(walk.Contains("public bool PlayGesture(string kind, float holdSeconds)"), "PlayGesture(string,float) signature");
            Check.True(walk.Contains("LookAtAngles(") && walk.Contains("LookAtGate(") && walk.Contains("GesturePose("), "animator delegates the math to CharacterAnimRules");
            Check.True(walk.Contains("owner.EnsureWalkAnimator()"), "Awake self-configures through ProceduralCharacter");
            // slow idle life: tilt / weight shift applied in the idle layer, composed in the same rest-pose Euler (look/gesture on top)
            Check.True(walk.Contains("CharacterAnimRules.HeadTiltOffset(") && walk.Contains("CharacterAnimRules.TorsoShiftMeters(") && walk.Contains("CharacterAnimRules.TorsoShiftDeg("), "idle layer applies HeadTiltOffset / TorsoShiftMeters / TorsoShiftDeg");
            Check.True(walk.Contains("headRollIdle + headTiltIdle + _gestureSample.HeadTiltDeg"), "head tilt composes with breath roll, look-at and gesture in the rest-pose Euler (never the root)");
            Check.True(walk.Contains("rootPos.x += torsoShift"), "lateral weight shift rides on the Model wrapper local X");
            Check.False(walk.Contains("Random"), "animator: no randomness (seeded phase only)");
            Check.False(walk.Contains("DateTime") || walk.Contains("Stopwatch"), "animator: no clocks");

            // no per-frame allocations in the hot paths (Step / ApplyPose / UpdateLookAt / UpdateGesture / LateUpdate / OnEnable / OnDisable)
            NoAllocationTokens(MethodBody(walk, "public void Step(float dt, float planarSpeed)"), "CharacterWalkAnimator.Step");
            NoAllocationTokens(MethodBody(walk, "private void ApplyPose()"), "CharacterWalkAnimator.ApplyPose");
            NoAllocationTokens(MethodBody(walk, "private void UpdateLookAt(float dt)"), "CharacterWalkAnimator.UpdateLookAt");
            NoAllocationTokens(MethodBody(walk, "private void UpdateGesture(float dt)"), "CharacterWalkAnimator.UpdateGesture");
            NoAllocationTokens(MethodBody(walk, "private void LateUpdate()"), "CharacterWalkAnimator.LateUpdate");
            NoAllocationTokens(MethodBody(walk, "private void OnEnable()"), "CharacterWalkAnimator.OnEnable");
            NoAllocationTokens(MethodBody(walk, "private void OnDisable()"), "CharacterWalkAnimator.OnDisable");
            // CharacterAnimRules: pure, allocation-free, no clocks / randomness / collections
            Check.False(rules.Contains("new "), "CharacterAnimRules: no heap allocations ('new ')");
            Check.False(rules.Contains("System.Collections") || rules.Contains("Linq"), "CharacterAnimRules: no collections");
            Check.False(rules.Contains("ToString(") || rules.Contains("string.Format") || rules.Contains(" + \""), "CharacterAnimRules: no string building");
            Check.False(rules.Contains("DateTime") || rules.Contains("Random") || rules.Contains("Time.") || rules.Contains("Stopwatch"), "CharacterAnimRules: no clocks / randomness (deterministic pure math)");
            Check.True(rules.Contains("public static void LookAtAngles(") && rules.Contains("public static float Damp(") && rules.Contains("public static float BreathOffset(") && rules.Contains("public static GestureSample GesturePose("), "CharacterAnimRules exposes LookAtAngles / Damp / BreathOffset / GesturePose");
            Check.True(rules.Contains("public static float HeadTiltOffset(float t, float phase, float weight)") && rules.Contains("public static float TorsoShiftMeters(float t, float phase, float weight)") && rules.Contains("public static float TorsoShiftDeg(float t, float phase, float weight)"), "CharacterAnimRules exposes the tilt / weight-shift helpers");
            Check.True(rules.Contains("\"acknowledge\"") && rules.Contains("\"react\"") && rules.Contains("CharacterGesture.Acknowledge") && rules.Contains("CharacterGesture.React"), "CharacterAnimRules knows the acknowledge / react gestures");
            Check.True(rules.Contains("public const float HeadTiltHz") && rules.Contains("public const float TorsoSwayMeters") && rules.Contains("public const float AcknowledgeDuration") && rules.Contains("public const float ReactDuration"), "tilt / weight-shift / new gesture constants present");
            // ProceduralCharacter lifecycle guards
            string pcl = MethodBody(pc, "private void LateUpdate()");
            Check.True(pcl != null && pcl.Contains("_isPlayer") && pcl.Contains("EnsureWalkAnimator()"), "ProceduralCharacter.LateUpdate guards the player and ensures the animator");
            string ensure = MethodBody(pc, "public CharacterWalkAnimator EnsureWalkAnimator()");
            Check.True(ensure != null && ensure.Contains("if (_isPlayer || _recipe == null) return null;"), "EnsureWalkAnimator never creates an animator for the player");
            Check.True(pc.Contains("CharacterAnimRules.PhaseFor("), "ProceduralCharacter derives the deterministic phase from the recipe");
        }
    }
}
