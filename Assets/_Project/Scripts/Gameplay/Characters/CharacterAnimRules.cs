using System;
using UnityEngine;

namespace Underlord.Gameplay.Characters
{
    /// <summary>Gesture kinds accepted by <see cref="CharacterAnimRules.TryParseGesture"/> / CharacterWalkAnimator.PlayGesture.</summary>
    public enum CharacterGesture
    {
        None = 0,
        /// <summary>"sale": right-hand offer raise + nod + slight forward lean (~0.9 s one-shot).</summary>
        Sale = 1,
        /// <summary>"talk": conversational head bob + both-arm emphasis beats, held/looped while talking (~0.8 s cycle).</summary>
        Talk = 2,
        /// <summary>"nod": head nod + tiny lean (~0.6 s one-shot).</summary>
        Nod = 3,
        /// <summary>"wave": right arm raised high + sideways wave (~1.0 s cycle).</summary>
        Wave = 4,
        /// <summary>"acknowledge": short acknowledging nod (10-12 deg) + slight head tilt (3-4 deg) (~0.55 s one-shot).</summary>
        Acknowledge = 5,
        /// <summary>"react": quick startle / flinch - head pulls back/up, torso leans back, small arm guard (~0.5 s one-shot).</summary>
        React = 6
    }

    /// <summary>One sampled gesture pose (additive on top of the walk / idle layer). All angles in degrees; Weight 0..1.</summary>
    public struct GestureSample
    {
        public float Weight;
        public float RightArmRaiseDeg;   // forward raise of ArmR (applied as negative X rotation)
        public float RightArmSpreadDeg;  // outward abduction of ArmR (+Z)
        public float RightArmRollDeg;    // extra +Z wave on ArmR
        public float LeftArmRaiseDeg;    // forward raise of ArmL (negative X)
        public float LeftArmSpreadDeg;   // outward abduction of ArmL (-Z)
        public float LeftArmRollDeg;     // extra -Z on ArmL
        public float HeadNodDeg;         // +X = nod down
        public float HeadTiltDeg;        // Z
        public float HeadYawDeg;         // Y
        public float TorsoLeanDeg;       // +X forward lean
        public float TorsoYawDeg;        // Y
        public float LiftMeters;         // small vertical body lift
    }

    /// <summary>
    /// Pure animation math for the alive-NPC pass (docs/art/characters/animation.md): deterministic idle
    /// breathing, damping helpers, look-at angle clamping (shortest-arc yaw + pitch), proximity gating and
    /// gesture envelopes. Engine-free apart from UnityEngine.Vector3 inputs in LookAtAngles/LookAtGate;
    /// no allocations, no time or random sources. CharacterWalkAnimator is the only caller in the runtime.
    /// </summary>
    public static class CharacterAnimRules
    {
        // ---- idle breathing (chest ~0.22-0.28 Hz, head bob, micro sway) ----
        /// <summary>Breathing frequency in Hz (0.25 Hz = 4 s cycle).</summary>
        public const float BreathHz = 0.25f;
        /// <summary>Angular breathing rate (rad/s) = 2*pi*BreathHz.</summary>
        public const float BreathOmega = 2f * (float)Math.PI * BreathHz;
        /// <summary>Chest rise amplitude (metres, half peak-to-peak) for upper-body-only characters (limbless FBX: Model wrapper).</summary>
        public const float ChestBreathMeters = 0.010f;
        /// <summary>Chest rise amplitude used when the rig has leg limbs (walk animator legacy budget 0.006 m; the Head adds the rest).</summary>
        public const float LimbedChestBreathMeters = 0.006f;
        /// <summary>Head bob amplitude (metres, half peak-to-peak), lagging the chest.</summary>
        public const float HeadBobMeters = 0.004f;
        /// <summary>Phase lag (radians) of the head bob behind the chest rise.</summary>
        public const float HeadBobLag = 0.7f;
        public const float ChestPitchDeg = 0.7f;
        public const float ChestPitchPhase = 0.4f;
        public const float ChestRollDeg = 0.5f;
        public const float ChestRollPhase = 2.1f;
        public const float ChestYawDeg = 0.6f;
        public const float ChestYawPhase = 4.0f;
        public const float HeadPitchDeg = 0.9f;
        public const float HeadPitchPhase = 0.7f;
        public const float HeadRollDeg = 0.7f;
        public const float HeadRollPhase = 2.6f;
        public const float HeadYawDeg = 0.9f;
        public const float HeadYawPhase = 4.4f;
        public const float ArmIdleSwayDeg = 2.0f;
        public const float ArmIdleLag = 0.9f;
        public const float ArmIdleOutDeg = 0.8f;

        // ---- slow idle life: head tilt (roll) + torso weight shift (lateral micro-sway) ----
        /// <summary>Slow head-tilt frequency in Hz: half the breath rate (BreathHz * 0.5 = 0.125 Hz, 8 s cycle), phase-offset from the breath.</summary>
        public const float HeadTiltHz = BreathHz * 0.5f;
        /// <summary>Angular rate of the slow head tilt / weight shift (rad/s) = 2*pi*HeadTiltHz (~0.785 rad/s).</summary>
        public const float HeadTiltOmega = 2f * (float)Math.PI * HeadTiltHz;
        /// <summary>Head tilt (roll) amplitude in degrees (+-2.5 deg).</summary>
        public const float HeadTiltDeg = 2.5f;
        /// <summary>Phase offset (radians) of the head tilt behind the breath phase (tilt peaks never coincide with breath peaks).</summary>
        public const float HeadTiltPhaseOffset = 2.2f;
        /// <summary>Lateral torso weight-shift amplitude in metres (+-0.35 cm, local X on the Model wrapper).</summary>
        public const float TorsoSwayMeters = 0.0035f;
        /// <summary>Roll (degrees, +-0.5 deg) accompanying the lateral weight shift.</summary>
        public const float TorsoSwayRollDeg = 0.5f;
        /// <summary>Phase offset (radians) of the torso weight shift behind the breath phase.</summary>
        public const float TorsoSwayPhaseOffset = 0.9f;

        // ---- look-at ----
        public const float LookHeadYawMaxDeg = 55f;
        public const float LookHeadPitchMaxDeg = 18f;
        public const float LookTorsoYawMaxDeg = 20f;
        /// <summary>Targets beyond this planar distance are ignored (m).</summary>
        public const float LookRangeMeters = 5f;
        /// <summary>Targets further off the facing direction than this (deg) count as behind and are ignored.</summary>
        public const float LookFrontHalfAngleDeg = 95f;
        /// <summary>Seconds for the look-at weight to fade fully in or out.</summary>
        public const float LookBlendSeconds = 0.25f;
        /// <summary>Maximum head/torso turn rate toward the target (deg/s).</summary>
        public const float LookSpeedDegPerSecond = 240f;
        /// <summary>Height of the target's head above its transform position (m) — eyes look at the player's face.</summary>
        public const float LookTargetEyeHeight = 1.55f;
        /// <summary>Where a target counts as fully inside the range gate (fraction of the range).</summary>
        public const float LookRangeFullFraction = 0.8f;
        /// <summary>Where a target counts as fully inside the front gate (fraction of the half angle).</summary>
        public const float LookFrontFullFraction = 0.65f;

        // ---- gestures ----
        public const float SaleDuration = 0.9f;
        public const float TalkDuration = 0.8f;
        public const float NodDuration = 0.6f;
        public const float WaveDuration = 1.0f;
        public const float AcknowledgeDuration = 0.55f;
        public const float ReactDuration = 0.5f;

        private const double Deg2RadD = Math.PI / 180.0;
        private const double Rad2DegD = 180.0 / Math.PI;

        // ------------------------------------------------------------------ deterministic phase

        /// <summary>
        /// Deterministic idle phase offset in [0, 2*pi) for a character: mixes seed, archetype and a label
        /// (e.g. display name) with an FNV-1a + SplitMix64-style integer hash. Same inputs -> same phase.
        /// </summary>
        public static float PhaseFor(int seed, int archetype, string label)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                if (label != null)
                {
                    for (int i = 0; i < label.Length; i++)
                    {
                        h ^= label[i];
                        h *= 1099511628211UL;
                    }
                }
                h ^= (ulong)(uint)seed;
                h *= 1099511628211UL;
                h ^= (ulong)(uint)archetype + 0x9E3779B97F4A7C15UL;
                h *= 0xBF58476D1CE4E5B9UL;
                h ^= h >> 30;
                h *= 0x94D049BB133111EBUL;
                h ^= h >> 27;
                h *= 0xBF58476D1CE4E5B9UL;
                h ^= h >> 31;
                double unit = (h >> 40) / (double)(1UL << 24);   // 24-bit fraction in [0,1)
                return (float)(unit * 2.0 * Math.PI);
            }
        }

        /// <summary>Deterministic phase offset in [0, 2*pi) for a bare seed (archetype 0, empty label).</summary>
        public static float PhaseFor(int seed)
        {
            return PhaseFor(seed, 0, string.Empty);
        }

        // ------------------------------------------------------------------ breathing / damping helpers

        /// <summary>Breathing offset: amplitude * sin(BreathOmega * t + phase). Amplitude &lt;= 0 or non-finite inputs -> 0.</summary>
        public static float BreathOffset(float t, float phase, float amplitude)
        {
            if (!IsFinite(t) || !IsFinite(phase) || !(amplitude > 0f) || float.IsInfinity(amplitude)) return 0f;
            return amplitude * (float)Math.Sin((double)BreathOmega * t + phase);
        }

        /// <summary>
        /// Slow head-tilt (roll) offset in degrees: weight * HeadTiltDeg * sin(HeadTiltOmega * t + phase + HeadTiltPhaseOffset).
        /// weight is the idle factor (1 - walk amplitude). Non-finite inputs or weight &lt;= 0 -> 0.
        /// </summary>
        public static float HeadTiltOffset(float t, float phase, float weight)
        {
            if (!IsFinite(t) || !IsFinite(phase) || !IsFinite(weight) || !(weight > 0f)) return 0f;
            return weight * HeadTiltDeg * (float)Math.Sin((double)HeadTiltOmega * t + phase + HeadTiltPhaseOffset);
        }

        /// <summary>
        /// Lateral torso weight-shift offset in metres (local X of the Model wrapper):
        /// weight * TorsoSwayMeters * sin(HeadTiltOmega * t + phase + TorsoSwayPhaseOffset). Non-finite or weight &lt;= 0 -> 0.
        /// </summary>
        public static float TorsoShiftMeters(float t, float phase, float weight)
        {
            if (!IsFinite(t) || !IsFinite(phase) || !IsFinite(weight) || !(weight > 0f)) return 0f;
            return weight * TorsoSwayMeters * (float)Math.Sin((double)HeadTiltOmega * t + phase + TorsoSwayPhaseOffset);
        }

        /// <summary>Roll in degrees that goes with <see cref="TorsoShiftMeters"/> (same wave, amplitude +-TorsoSwayRollDeg).</summary>
        public static float TorsoShiftDeg(float t, float phase, float weight)
        {
            if (!IsFinite(t) || !IsFinite(phase) || !IsFinite(weight) || !(weight > 0f)) return 0f;
            return weight * TorsoSwayRollDeg * (float)Math.Sin((double)HeadTiltOmega * t + phase + TorsoSwayPhaseOffset);
        }

        /// <summary>
        /// Frame-rate independent exponential damping: current + (target - current) * (1 - exp(-lambda * dt)).
        /// dt &lt;= 0, lambda &lt;= 0 or non-finite inputs return current unchanged.
        /// </summary>
        public static float Damp(float current, float target, float lambda, float dt)
        {
            if (!IsFinite(current) || !IsFinite(target) || !IsFinite(lambda) || !IsFinite(dt)) return current;
            if (!(dt > 0f) || !(lambda > 0f)) return current;
            float k = (float)(1.0 - Math.Exp(-(double)lambda * dt));
            if (k < 0f) k = 0f;
            if (k > 1f) k = 1f;
            return current + (target - current) * k;
        }

        /// <summary>Linear approach: moves current toward target by at most maxDelta (never overshoots). maxDelta &lt;= 0 -> current.</summary>
        public static float MoveTowards(float current, float target, float maxDelta)
        {
            if (!IsFinite(current)) return IsFinite(target) ? target : 0f;
            if (!IsFinite(target)) return current;
            if (!(maxDelta > 0f)) return current;
            float d = target - current;
            if (d > maxDelta) return current + maxDelta;
            if (d < -maxDelta) return current - maxDelta;
            return target;
        }

        /// <summary>Clamp01 helper.</summary>
        public static float Clamp01(float v)
        {
            if (!(v > 0f)) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        /// <summary>Smoothstep of clamp01(t): 3t^2 - 2t^3 (zero slope at both ends).</summary>
        public static float Smooth01(float t)
        {
            float x = Clamp01(t);
            return x * x * (3f - 2f * x);
        }

        // ------------------------------------------------------------------ yaw helpers / look-at

        /// <summary>Wraps an angle in degrees to (-180, 180]. Non-finite -> 0.</summary>
        public static float NormalizeYaw(float yawDeg)
        {
            if (!IsFinite(yawDeg)) return 0f;
            double r = yawDeg % 360.0;
            if (r <= -180.0) r += 360.0;
            else if (r > 180.0) r -= 360.0;
            return (float)r;
        }

        /// <summary>Shortest signed arc from <paramref name="fromDeg"/> to <paramref name="toDeg"/> in (-180, 180].</summary>
        public static float DeltaYaw(float fromDeg, float toDeg)
        {
            return NormalizeYaw(NormalizeYaw(toDeg) - NormalizeYaw(fromDeg));
        }

        /// <summary>One speed-limited shortest-arc yaw step (deg): at most maxDegPerSecond * dt degrees toward targetDeg.</summary>
        public static float TurnStep(float currentDeg, float targetDeg, float maxDegPerSecond, float dt)
        {
            return MoveTowards(currentDeg, currentDeg + DeltaYaw(currentDeg, targetDeg), maxDegPerSecond * dt);
        }

        /// <summary>
        /// Desired head look offsets toward a target. <paramref name="yawDeg"/> is the body facing yaw
        /// (Unity yaw: 0 = +Z, +90 = +X); returns <paramref name="yawDeg"/> offset (positive = turn right,
        /// clamped to ±maxYawDeg) and <paramref name="pitchDeg"/> (Unity Euler X: positive = look down,
        /// negative = look up, clamped to ±maxPitchDeg). Coincident / non-finite inputs -> (0, 0).
        /// </summary>
        public static void LookAtAngles(Vector3 eyePos, Vector3 targetPos, float yawDeg, float maxYawDeg, float maxPitchDeg, out float yaw, out float pitch)
        {
            yaw = 0f; pitch = 0f;
            float dx = targetPos.x - eyePos.x;
            float dy = targetPos.y - eyePos.y;
            float dz = targetPos.z - eyePos.z;
            if (!IsFinite(dx) || !IsFinite(dy) || !IsFinite(dz) || !IsFinite(yawDeg)) return;
            double planar = Math.Sqrt((double)dx * dx + (double)dz * dz);
            double dist = Math.Sqrt((double)dx * dx + (double)dy * dy + (double)dz * dz);
            if (dist < 1e-4) return;
            double targetYaw = Math.Atan2(dx, dz) * Rad2DegD;
            double elevation = Math.Atan2(dy, planar) * Rad2DegD;
            float rel = NormalizeYaw((float)(targetYaw - yawDeg));
            float maxYaw = maxYawDeg > 0f ? maxYawDeg : 0f;
            float maxPitch = maxPitchDeg > 0f ? maxPitchDeg : 0f;
            yaw = ClampAbs(rel, maxYaw);
            pitch = ClampAbs((float)(-elevation), maxPitch);
        }

        /// <summary>
        /// Proximity gate 0..1 for look-at: 1 while the target is inside 80% of <paramref name="rangeMetres"/>
        /// and within 65% of <paramref name="frontHalfAngleDeg"/> of the facing yaw, smoothly fading to 0 at
        /// the range / half-angle limits (so targets behind the character or far away return 0).
        /// </summary>
        public static float LookAtGate(Vector3 eyePos, Vector3 targetPos, float yawDeg, float rangeMetres, float frontHalfAngleDeg)
        {
            float dx = targetPos.x - eyePos.x;
            float dz = targetPos.z - eyePos.z;
            if (!IsFinite(dx) || !IsFinite(dz) || !IsFinite(yawDeg) || !(rangeMetres > 0f) || !(frontHalfAngleDeg > 0f)) return 0f;
            float dist = (float)Math.Sqrt((double)dx * dx + (double)dz * dz);
            if (dist < 1e-4f) return 0f;
            float rangeFull = rangeMetres * LookRangeFullFraction;
            float rangeGate = 1f - Smooth01((dist - rangeFull) / (rangeMetres - rangeFull));
            if (rangeGate <= 0f) return 0f;
            double targetYaw = Math.Atan2(dx, dz) * Rad2DegD;
            float rel = (float)Math.Abs(DeltaYaw(yawDeg, (float)targetYaw));
            float frontFull = frontHalfAngleDeg * LookFrontFullFraction;
            float frontGate = 1f - Smooth01((rel - frontFull) / (frontHalfAngleDeg - frontFull));
            if (frontGate <= 0f) return 0f;
            return rangeGate * frontGate;
        }

        // ------------------------------------------------------------------ gestures

        /// <summary>Parses a gesture name ("sale", "talk", "nod", "wave", "acknowledge", "react", case-insensitive; "none"/"" -> None). Unknown -> false.</summary>
        public static bool TryParseGesture(string kind, out CharacterGesture gesture)
        {
            gesture = CharacterGesture.None;
            if (string.IsNullOrEmpty(kind)) return false;
            if (string.Equals(kind, "sale", StringComparison.OrdinalIgnoreCase)) { gesture = CharacterGesture.Sale; return true; }
            if (string.Equals(kind, "talk", StringComparison.OrdinalIgnoreCase)) { gesture = CharacterGesture.Talk; return true; }
            if (string.Equals(kind, "nod", StringComparison.OrdinalIgnoreCase)) { gesture = CharacterGesture.Nod; return true; }
            if (string.Equals(kind, "wave", StringComparison.OrdinalIgnoreCase)) { gesture = CharacterGesture.Wave; return true; }
            if (string.Equals(kind, "acknowledge", StringComparison.OrdinalIgnoreCase)) { gesture = CharacterGesture.Acknowledge; return true; }
            if (string.Equals(kind, "react", StringComparison.OrdinalIgnoreCase)) { gesture = CharacterGesture.React; return true; }
            if (string.Equals(kind, "none", StringComparison.OrdinalIgnoreCase)) return false;
            return false;
        }

        /// <summary>Canonical lowercase gesture name (static literals — no allocation), "" for None.</summary>
        public static string GestureName(CharacterGesture gesture)
        {
            switch (gesture)
            {
                case CharacterGesture.Sale: return "sale";
                case CharacterGesture.Talk: return "talk";
                case CharacterGesture.Nod: return "nod";
                case CharacterGesture.Wave: return "wave";
                case CharacterGesture.Acknowledge: return "acknowledge";
                case CharacterGesture.React: return "react";
                default: return string.Empty;
            }
        }

        /// <summary>Cycle duration of a gesture in seconds (0 for None).</summary>
        public static float GestureDuration(CharacterGesture gesture)
        {
            switch (gesture)
            {
                case CharacterGesture.Sale: return SaleDuration;
                case CharacterGesture.Talk: return TalkDuration;
                case CharacterGesture.Nod: return NodDuration;
                case CharacterGesture.Wave: return WaveDuration;
                case CharacterGesture.Acknowledge: return AcknowledgeDuration;
                case CharacterGesture.React: return ReactDuration;
                default: return 0f;
            }
        }

        /// <summary>
        /// Gesture pose at normalised cycle position <paramref name="t01"/> (0..1; clamped). Every gesture
        /// starts and ends at a zero pose (smooth edge envelope: rise over the first 16-20%, fall over the
        /// last 20-25%), so one-shots blend cleanly into the idle pose and held gestures can loop.
        /// </summary>
        public static GestureSample GesturePose(CharacterGesture kind, float t01)
        {
            GestureSample s = default(GestureSample);
            float t = Clamp01(t01);
            switch (kind)
            {
                case CharacterGesture.Sale:
                {
                    float reach = Smooth01(t / 0.35f) * (1f - Smooth01((t - 0.70f) / 0.25f));
                    s.Weight = Edge(t, 0.18f, 0.22f);
                    s.RightArmRaiseDeg = 58f * reach;
                    s.RightArmSpreadDeg = 16f * reach;
                    s.RightArmRollDeg = 6f * reach * (float)Math.Sin(2.0 * Math.PI * 1.5 * t);
                    // one clear nod peaking mid-offer
                    float nodU = Clamp01((t - 0.22f) / 0.50f);
                    s.HeadNodDeg = 10f * (float)Math.Sin(Math.PI * nodU);
                    s.TorsoLeanDeg = 4f * reach;
                    s.TorsoYawDeg = 5f * reach;
                    s.LiftMeters = 0f;
                    break;
                }
                case CharacterGesture.Talk:
                {
                    float w = Edge(t, 0.15f, 0.20f);
                    double beat = 2.0 * Math.PI * 2.0 * t;      // two emphasis beats per cycle
                    float pulse = 0.5f - 0.5f * (float)Math.Cos(beat);
                    s.Weight = w;
                    s.RightArmRaiseDeg = 18f * w * (0.35f + 0.65f * pulse);
                    s.RightArmSpreadDeg = 7f * w * (0.4f + 0.6f * pulse);
                    s.RightArmRollDeg = 4f * w * (float)Math.Sin(beat);
                    s.LeftArmRaiseDeg = 12f * w * (0.35f + 0.65f * (1f - pulse));
                    s.LeftArmSpreadDeg = 5f * w;
                    s.HeadNodDeg = 6f * w * (float)Math.Sin(beat + 0.6);
                    s.HeadYawDeg = 4f * w * (float)Math.Sin(2.0 * Math.PI * t);
                    s.HeadTiltDeg = 2f * w * (float)Math.Sin(2.0 * Math.PI * t + 1.0);
                    s.TorsoYawDeg = 2.5f * w * (float)Math.Sin(2.0 * Math.PI * t);
                    s.TorsoLeanDeg = 1.5f * w;
                    s.LiftMeters = 0f;
                    break;
                }
                case CharacterGesture.Nod:
                {
                    float w = Edge(t, 0.20f, 0.25f);
                    s.Weight = w;
                    s.HeadNodDeg = 15f * w * (0.5f - 0.5f * (float)Math.Cos(2.0 * Math.PI * t));
                    s.TorsoLeanDeg = 1.5f * w;
                    break;
                }
                case CharacterGesture.Wave:
                {
                    float w = Edge(t, 0.16f, 0.20f);
                    s.Weight = w;
                    s.RightArmRaiseDeg = 80f * w;
                    s.RightArmSpreadDeg = 22f * w;
                    s.RightArmRollDeg = 16f * w * (float)Math.Sin(2.0 * Math.PI * 2.0 * t);
                    s.HeadTiltDeg = 5f * w;
                    s.HeadYawDeg = 3f * w * (float)Math.Sin(2.0 * Math.PI * t);
                    s.TorsoYawDeg = 4f * w;
                    break;
                }
                case CharacterGesture.Acknowledge:
                {
                    // short acknowledging nod (peaks mid-cycle at 11 deg) with a 3.5 deg head tilt; edge envelope returns to zero
                    float w = Edge(t, 0.25f, 0.30f);
                    float nod = 0.5f - 0.5f * (float)Math.Cos(2.0 * Math.PI * t);
                    s.Weight = w;
                    s.HeadNodDeg = 11f * w * nod;
                    s.HeadTiltDeg = 3.5f * w * (float)Math.Sin(Math.PI * t);
                    s.TorsoLeanDeg = 0.8f * w;
                    break;
                }
                case CharacterGesture.React:
                {
                    // quick startle / flinch: head pulls back/up (-X) 7 deg, torso leans back 3 deg, both arms guard 10 deg
                    float env = Edge(t, 0.20f, 0.45f) * (float)Math.Sin(Math.PI * t);
                    s.Weight = env;
                    s.HeadNodDeg = -7f * env;
                    s.HeadTiltDeg = 1.5f * env;
                    s.TorsoLeanDeg = -3f * env;
                    s.RightArmRaiseDeg = 10f * env;
                    s.LeftArmRaiseDeg = 10f * env;
                    s.RightArmSpreadDeg = 4f * env;
                    s.LeftArmSpreadDeg = 4f * env;
                    break;
                }
            }
            return s;
        }

        /// <summary>String overload: unknown names / "none" return the zero pose.</summary>
        public static GestureSample GesturePose(string kind, float t01)
        {
            CharacterGesture g;
            if (!TryParseGesture(kind, out g)) return default(GestureSample);
            return GesturePose(g, t01);
        }

        /// <summary>Smooth in/out edge envelope: 0 at t=0 and t=1, 1 in the middle (rise &lt;= 0 / fall &lt;= 0 are skipped).</summary>
        public static float Edge(float t01, float riseFraction, float fallFraction)
        {
            float t = Clamp01(t01);
            float up = riseFraction > 0f ? Smooth01(t / riseFraction) : 1f;
            float down = fallFraction > 0f ? 1f - Smooth01((t - (1f - fallFraction)) / fallFraction) : 1f;
            return up * down;
        }

        // ------------------------------------------------------------------ helpers

        private static float ClampAbs(float v, float maxAbs)
        {
            if (v > maxAbs) return maxAbs;
            if (v < -maxAbs) return -maxAbs;
            return v;
        }

        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }
    }
}
