using System;
using System.Collections.Generic;
using Underlord.Gameplay;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// NPC movement pass: pure decision rules (NpcMovementRules.cs, BCL only) + the geometric
    /// guarantee for the Ashford till scenario (customer never steps on / through the player at
    /// the sale counter) + source guards for the scene-serialized field names and the no-state-
    /// write rule of the touched AI / SalePoint files.
    /// </summary>
    public static partial class Tests
    {
        public static IEnumerable<KeyValuePair<string, Action>> NpcMovementTests()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            l.Add(T("NpcMovement_NormalizeYaw_DeltaYaw_TurnStep_ShortestArc", NpcMovement_NormalizeYaw_DeltaYaw_TurnStep_ShortestArc));
            l.Add(T("NpcMovement_YawToward_Convention_And_Degenerate", NpcMovement_YawToward_Convention_And_Degenerate));
            l.Add(T("NpcMovement_IdleLookYaw_Delay_Ramp_Bound_Periodic_Deterministic", NpcMovement_IdleLookYaw_Delay_Ramp_Bound_Periodic_Deterministic));
            l.Add(T("NpcMovement_ShouldYield_Distance_Cone_NaN", NpcMovement_ShouldYield_Distance_Cone_NaN));
            l.Add(T("NpcMovement_ApproachStoppingDistance_Table_And_Clamps", NpcMovement_ApproachStoppingDistance_Table_And_Clamps));
            l.Add(T("NpcMovement_SideStepOffset_AwayFromPlayer_Clamp_Deadzone", NpcMovement_SideStepOffset_AwayFromPlayer_Clamp_Deadzone));
            l.Add(T("NpcMovement_QueueGap_And_StandPoint_Table", NpcMovement_QueueGap_And_StandPoint_Table));
            l.Add(T("NpcMovement_Planar_DistanceToSegment_DestinationMoved", NpcMovement_Planar_DistanceToSegment_DestinationMoved));
            l.Add(T("NpcMovement_TillLane_PlayerSweep_NeverWithinCapsuleSum", NpcMovement_TillLane_PlayerSweep_NeverWithinCapsuleSum));
            l.Add(T("NpcMovement_Static_SourceGuards_SerializedFields_And_NoStateWrites", NpcMovement_Static_SourceGuards_SerializedFields_And_NoStateWrites));
            return l;
        }

        private const float Eps = 1e-3f;

        // ------------------------------------------------------------------ turning

        private static void NpcMovement_NormalizeYaw_DeltaYaw_TurnStep_ShortestArc()
        {
            Check.Near(0f, NpcMovementRules.NormalizeYaw(0f), Eps, "0");
            Check.Near(180f, NpcMovementRules.NormalizeYaw(180f), Eps, "180 stays 180");
            Check.Near(180f, NpcMovementRules.NormalizeYaw(-180f), Eps, "-180 -> 180 (range (-180, 180])");
            Check.Near(170f, NpcMovementRules.NormalizeYaw(530f), Eps, "530 -> 170");
            Check.Near(-170f, NpcMovementRules.NormalizeYaw(190f), Eps, "190 -> -170");
            Check.Near(0f, NpcMovementRules.NormalizeYaw(float.NaN), Eps, "NaN -> 0");
            Check.Near(0f, NpcMovementRules.NormalizeYaw(float.PositiveInfinity), Eps, "Inf -> 0");

            Check.Near(20f, NpcMovementRules.DeltaYaw(170f, -170f), Eps, "170 -> -170 is +20 (short arc)");
            Check.Near(-20f, NpcMovementRules.DeltaYaw(-170f, 170f), Eps, "-170 -> 170 is -20");
            Check.Near(-90f, NpcMovementRules.DeltaYaw(0f, -90f), Eps, "0 -> -90 is -90");

            // 170 -> -170 at 100 deg/s for 0.1 s = +10 deg -> 180 (wrapped)
            Check.Near(180f, NpcMovementRules.TurnStep(170f, -170f, 100f, 0.1f), Eps, "crosses 180 the short way");
            // 180 -> 170 is -10 deg: a 5 deg step at 100 deg/s lands on 175
            Check.Near(175f, NpcMovementRules.TurnStep(180f, 170f, 100f, 0.05f), Eps, "180 -> 170 steps down the short way");
            // large dt lands exactly on the target
            Check.Near(-90f, NpcMovementRules.TurnStep(0f, -90f, 420f, 10f), Eps, "big dt lands on target");
            // 420 deg/s for 1/60 s = 7 deg per frame: 0 -> 90 takes 13 frames
            float yaw = 0f;
            int frames = 0;
            while (Math.Abs(NpcMovementRules.DeltaYaw(yaw, 90f)) > 0.01f && frames < 100)
            {
                yaw = NpcMovementRules.TurnStep(yaw, 90f, 420f, 1f / 60f);
                frames++;
            }
            Check.Equal(13, frames, "0 -> 90 at 420 deg/s, 60 fps = 13 frames (smooth, not snapped)");
            Check.Near(90f, yaw, 0.01f, "reaches 90");
            // never overshoots
            Check.Near(4.2f, NpcMovementRules.TurnStep(0f, 50f, 420f, 0.01f), Eps, "1% of a second = 4.2 deg step");
            // invalid inputs do nothing
            Check.Near(30f, NpcMovementRules.TurnStep(30f, 120f, 420f, 0f), Eps, "dt 0");
            Check.Near(30f, NpcMovementRules.TurnStep(30f, 120f, 420f, -1f), Eps, "dt negative");
            Check.Near(30f, NpcMovementRules.TurnStep(30f, 120f, 420f, float.NaN), Eps, "dt NaN");
            Check.Near(30f, NpcMovementRules.TurnStep(30f, 120f, 0f, 0.1f), Eps, "0 deg/s");
            Check.Near(30f, NpcMovementRules.TurnStep(30f, 120f, float.NaN, 0.1f), Eps, "NaN deg/s");
            Check.Near(30f, NpcMovementRules.TurnStep(30f, float.NaN, 420f, 0.1f), Eps, "NaN target");
            // already there
            Check.Near(45f, NpcMovementRules.TurnStep(45f, 45f, 420f, 0.016f), Eps, "at target stays");
        }

        private static void NpcMovement_YawToward_Convention_And_Degenerate()
        {
            Check.Near(0f, NpcMovementRules.YawToward(0f, 0f, 0f, 5f), Eps, "+Z = 0");
            Check.Near(90f, NpcMovementRules.YawToward(0f, 0f, 5f, 0f), Eps, "+X = 90");
            Check.Near(180f, NpcMovementRules.YawToward(0f, 0f, 0f, -5f), Eps, "-Z = 180 (or -180)");
            Check.Near(-90f, NpcMovementRules.YawToward(0f, 0f, -5f, 0f), Eps, "-X = -90");
            Check.Near(-135f, NpcMovementRules.YawToward(1f, 1f, 0f, 0f), Eps, "-X-Z = -135");
            Check.Near(0f, NpcMovementRules.YawToward(3f, 4f, 3f, 4f), Eps, "coincident -> 0");
        }

        // ------------------------------------------------------------------ idle look

        private static void NpcMovement_IdleLookYaw_Delay_Ramp_Bound_Periodic_Deterministic()
        {
            Check.Near(0f, NpcMovementRules.IdleLookYaw(0f, 0.25f, 22f, 5.5f), Eps, "t=0 -> 0");
            Check.Near(0f, NpcMovementRules.IdleLookYaw(NpcMovementRules.IdleLookDelay, 0.25f, 22f, 5.5f), Eps, "at delay -> 0");
            Check.Near(0f, NpcMovementRules.IdleLookYaw(NpcMovementRules.IdleLookDelay + 0.0001f, 0f, 22f, 5.5f), Eps, "just after delay, phase 0 -> ~0");
            // bounded by the amplitude everywhere over 3 periods
            float maxSeen = 0f;
            for (int i = 0; i <= 600; i++)
            {
                float t = i * 0.05f;
                float v = NpcMovementRules.IdleLookYaw(t, 0.125f, 22f, 5.5f);
                Check.True(Math.Abs(v) <= 22f + Eps, "|IdleLookYaw| <= amplitude at t=" + t + " (got " + v + ")");
                if (Math.Abs(v) > maxSeen) maxSeen = Math.Abs(v);
            }
            Check.True(maxSeen > 21.5f, "reaches (nearly) full amplitude, saw " + maxSeen);
            // ramp: peak of the first half cycle is smaller than the steady peak
            float earlyPeak = 0f, latePeak = 0f;
            for (int i = 0; i <= 100; i++)
            {
                float t = NpcMovementRules.IdleLookDelay + i * 0.01f;      // first 1 s (within the 1.5 s ramp)
                earlyPeak = Math.Max(earlyPeak, Math.Abs(NpcMovementRules.IdleLookYaw(t, 0f, 22f, 5.5f)));
                float t2 = NpcMovementRules.IdleLookDelay + 10f + i * 0.01f; // steady state
                latePeak = Math.Max(latePeak, Math.Abs(NpcMovementRules.IdleLookYaw(t2, 0f, 22f, 5.5f)));
            }
            Check.True(earlyPeak < latePeak, "ramps in (" + earlyPeak + " < " + latePeak + ")");
            // amplitude clamp to 25 deg (brief: 20-25) and invalid amplitude / period -> 0
            float biggest = 0f;
            for (int i = 0; i <= 600; i++) biggest = Math.Max(biggest, Math.Abs(NpcMovementRules.IdleLookYaw(i * 0.05f, 0.3f, 90f, 4f)));
            Check.True(biggest <= NpcMovementRules.IdleLookAmplitudeMax + Eps, "amplitude clamped to 25, saw " + biggest);
            Check.Near(0f, NpcMovementRules.IdleLookYaw(5f, 0.2f, -5f, 4f), Eps, "negative amplitude -> 0");
            Check.Near(0f, NpcMovementRules.IdleLookYaw(5f, 0.2f, 22f, 0f), Eps, "zero period -> 0");
            Check.Near(0f, NpcMovementRules.IdleLookYaw(float.NaN, 0.2f, 22f, 4f), Eps, "NaN elapsed -> 0");
            // deterministic + phase differs
            float a1 = NpcMovementRules.IdleLookYaw(3.3f, 0.1f, 22f, 5.5f);
            float a2 = NpcMovementRules.IdleLookYaw(3.3f, 0.1f, 22f, 5.5f);
            float b = NpcMovementRules.IdleLookYaw(3.3f, 0.6f, 22f, 5.5f);
            Check.Equal(a1, a2, "same inputs -> same output");
            Check.True(Math.Abs(a1 - b) > 0.1f, "phase changes the sway");
            // periodic in periodSec once ramped
            float p1 = NpcMovementRules.IdleLookYaw(20f, 0.2f, 22f, 5f);
            float p2 = NpcMovementRules.IdleLookYaw(20f + 5f, 0.2f, 22f, 5f);
            Check.Near(p1, p2, 1e-3f, "periodic after the ramp");
            // PhaseFor in [0,1) and stable
            for (int i = -5; i <= 5; i++)
            {
                float ph = NpcMovementRules.PhaseFor(i * 7.3f, i * -3.1f);
                Check.True(ph >= 0f && ph < 1f, "PhaseFor in [0,1): " + ph);
                Check.Equal(ph, NpcMovementRules.PhaseFor(i * 7.3f, i * -3.1f), "PhaseFor deterministic");
            }
        }

        // ------------------------------------------------------------------ yield / approach

        private static void NpcMovement_ShouldYield_Distance_Cone_NaN()
        {
            Check.True(NpcMovementRules.ShouldYield(1.0f, 0.9f), "close + straight ahead -> yield");
            Check.True(NpcMovementRules.ShouldYield(1.24f, 0.36f), "just inside the defaults");
            Check.False(NpcMovementRules.ShouldYield(1.25f, 0.9f), "at yieldDistance -> no (strict <)");
            Check.False(NpcMovementRules.ShouldYield(2.0f, 0.9f), "far -> no");
            Check.False(NpcMovementRules.ShouldYield(1.0f, 0.35f), "dot at threshold -> no (strict >)");
            Check.False(NpcMovementRules.ShouldYield(1.0f, 0.0f), "player to the side -> no");
            Check.False(NpcMovementRules.ShouldYield(1.0f, -0.8f), "player behind -> no");
            Check.False(NpcMovementRules.ShouldYield(-0.5f, 0.9f), "negative distance -> no");
            Check.False(NpcMovementRules.ShouldYield(float.NaN, 0.9f), "NaN distance -> no");
            Check.False(NpcMovementRules.ShouldYield(1.0f, float.NaN), "NaN dot -> no");
            Check.False(NpcMovementRules.ShouldYield(0.5f, 0.9f, 0f), "zero yieldDistance -> no");
            Check.True(NpcMovementRules.ShouldYield(0.5f, 0.5f, 2f, 0.4f), "custom thresholds");
        }

        private static void NpcMovement_ApproachStoppingDistance_Table_And_Clamps()
        {
            // 1.6 m/s, 6 m/s^2 braking: 1.2 + 2.56/12 = 1.4133 within [1.2, 1.5]
            Check.Near(1.2f + 1.6f * 1.6f / 12f, NpcMovementRules.ApproachStoppingDistance(1.6f, 6f, 1.2f, 1.5f), Eps, "trooper chase 1.6 m/s");
            // 2.4 m/s (demanding regular chase) clamps at maxStop
            Check.Near(1.5f, NpcMovementRules.ApproachStoppingDistance(2.4f, 6f, 1.2f, 1.5f), Eps, "2.4 m/s clamps at 1.5");
            Check.Near(1.2f, NpcMovementRules.ApproachStoppingDistance(0f, 6f, 1.2f, 1.5f), Eps, "speed 0 -> minStop");
            Check.Near(1.2f, NpcMovementRules.ApproachStoppingDistance(-3f, 6f, 1.2f, 1.5f), Eps, "negative speed -> minStop");
            Check.Near(1.5f, NpcMovementRules.ApproachStoppingDistance(float.PositiveInfinity, 6f, 1.2f, 1.5f), Eps, "infinite speed -> maxStop");
            Check.Near(1.2f, NpcMovementRules.ApproachStoppingDistance(float.NaN, 6f, 1.2f, 1.5f), Eps, "NaN speed -> minStop");
            Check.Near(1.5f, NpcMovementRules.ApproachStoppingDistance(1.6f, 0f, 1.2f, 1.5f), Eps, "no braking -> maxStop");
            Check.Near(1.5f, NpcMovementRules.ApproachStoppingDistance(1.6f, float.NaN, 1.2f, 1.5f), Eps, "NaN braking -> maxStop");
            // minStop 0, maxStop 0: always 0; maxStop < minStop collapses to minStop
            Check.Near(0f, NpcMovementRules.ApproachStoppingDistance(1.6f, 6f, 0f, 0f), Eps, "0..0");
            Check.Near(0.5f, NpcMovementRules.ApproachStoppingDistance(1.6f, 6f, 0.5f, 0.2f), Eps, "max < min -> min");
            // monotonic in speed
            float prev = -1f;
            for (int i = 0; i <= 20; i++)
            {
                float v = NpcMovementRules.ApproachStoppingDistance(i * 0.3f, 6f, 0.5f, 3f);
                Check.True(v >= prev - Eps, "non-decreasing in speed at i=" + i);
                Check.True(v >= 0.5f - Eps && v <= 3f + Eps, "within [min,max] at i=" + i);
                prev = v;
            }
            // speed that lands inside the band exactly: 1 m/s, 4 m/s^2 -> 1.0 + 1/8 = 1.125
            Check.Near(1.125f, NpcMovementRules.ApproachStoppingDistance(1f, 4f, 1.0f, 2f), Eps, "1 m/s @ 4 -> 1.125");
        }

        // ------------------------------------------------------------------ side-step

        private static void NpcMovement_SideStepOffset_AwayFromPlayer_Clamp_Deadzone()
        {
            // player centred on the lane -> positive (deterministic) side at the base offset
            Check.Near(0.85f, NpcMovementRules.SideStepOffset(0f, 0.85f), Eps, "centred -> +0.85");
            Check.Near(0.85f, NpcMovementRules.SideStepOffset(NpcMovementRules.SideStepDeadzone, 0.85f), Eps, "inside deadzone (+0.10) -> + side");
            Check.Near(-0.85f, NpcMovementRules.SideStepOffset(NpcMovementRules.SideStepDeadzone + 0.01f, 0.85f), Eps, "past deadzone -> away from player (-)");
            Check.Near(-0.85f, NpcMovementRules.SideStepOffset(0.6f, 0.85f), Eps, "player on + side -> step -0.85");
            Check.Near(0.85f, NpcMovementRules.SideStepOffset(-0.6f, 0.85f), Eps, "player on - side -> step +0.85");
            // clamp of the requested base offset into [0.75, 0.9]
            Check.Near(0.75f, NpcMovementRules.SideStepOffset(0f, 0.2f), Eps, "base 0.2 -> clamped to 0.75");
            Check.Near(0.9f, NpcMovementRules.SideStepOffset(0f, 3f), Eps, "base 3 -> clamped to 0.9");
            Check.Near(-0.9f, NpcMovementRules.SideStepOffset(0.5f, 3f), Eps, "base 3 away side -> -0.9");
            Check.Near(0.85f, NpcMovementRules.SideStepOffset(0f, 0f), Eps, "base 0 -> default 0.85");
            Check.Near(0.85f, NpcMovementRules.SideStepOffset(0f, float.NaN), Eps, "NaN base -> default 0.85");
            Check.Near(0.85f, NpcMovementRules.SideStepOffset(float.NaN, 0.85f), Eps, "NaN lateral -> + side");
            Check.True(NpcMovementRules.SideStepMin >= 0.75f - Eps && NpcMovementRules.SideStepMax <= 0.9f + Eps, "defaults stay inside the 0.75..0.9 band");
            // separation check for a centred player: capsule sum (0.28 + 0.30 = 0.58) must stay clear
            Check.True(0.85f > 0.58f + 0.2f, "side step leaves room for both capsules");
        }

        private static void NpcMovement_QueueGap_And_StandPoint_Table()
        {
            Check.Near(0f, NpcMovementRules.QueueGapFor(0.8f, 0, 2), Eps, "front customer never pulled back");
            Check.Near(0.8f, NpcMovementRules.QueueGapFor(0.8f, 1, 2), Eps, "index 1 -> 0.8");
            Check.Near(0.8f, NpcMovementRules.QueueGapFor(0.8f, 2, 2), Eps, "index 2 (last slot) -> 0.8");
            Check.Near(1.6f, NpcMovementRules.QueueGapFor(0.8f, 3, 2), Eps, "first extra sharing the last slot -> 2 gaps");
            Check.Near(2.4f, NpcMovementRules.QueueGapFor(0.8f, 4, 2), Eps, "second extra -> 3 gaps");
            Check.Near(1.6f, NpcMovementRules.QueueGapFor(0.8f, 1, 0), Eps, "single slot: index 1 already shares the last slot -> 2 gaps");
            Check.Near(2.4f, NpcMovementRules.QueueGapFor(0.8f, 2, 0), Eps, "single slot: index 2 -> 3 gaps");
            Check.Near(0f, NpcMovementRules.QueueGapFor(0f, 2, 2), Eps, "gap 0 -> 0");
            Check.Near(0f, NpcMovementRules.QueueGapFor(float.NaN, 2, 2), Eps, "NaN gap -> 0");
            Check.Near(0f, NpcMovementRules.QueueGapFor(0.8f, -1, 2), Eps, "negative index -> 0");

            float x, z;
            // from due north of the slot: stand 0.8 m north of it
            Check.True(NpcMovementRules.QueueStandPoint(20.2f, 17.6f, 20.2f, 20.0f, 0.8f, out x, out z), "stand point valid");
            Check.Near(20.2f, x, Eps, "x unchanged when approaching along z");
            Check.Near(18.4f, z, Eps, "slot 17.6 + 0.8 toward the approach side");
            // diagonal approach: exactly 0.8 m from the slot, on the approach side
            Check.True(NpcMovementRules.QueueStandPoint(21f, 17f, 24f, 20f, 0.8f, out x, out z), "diagonal valid");
            Check.Near(0.8f, NpcMovementRules.PlanarDistance(x, z, 21f, 17f), Eps, "distance from the slot = gap");
            Check.True(x > 21f && z > 17f, "pulled toward the customer's side");
            // customer already closer than the gap: stays put (never jumps forward)
            Check.True(NpcMovementRules.QueueStandPoint(21f, 17f, 21.3f, 17.4f, 0.8f, out x, out z), "inside gap valid");
            Check.Near(21.3f, x, Eps, "x stays at the customer");
            Check.Near(17.4f, z, Eps, "z stays at the customer");
            // degenerate / invalid -> false and the slot copied out
            Check.False(NpcMovementRules.QueueStandPoint(21f, 17f, 21f, 17f, 0.8f, out x, out z), "coincident -> false");
            Check.Near(21f, x, Eps, "slot x copied");
            Check.Near(17f, z, Eps, "slot z copied");
            Check.False(NpcMovementRules.QueueStandPoint(21f, 17f, 21f, 19f, 0f, out x, out z), "zero gap -> false");
            Check.False(NpcMovementRules.QueueStandPoint(float.NaN, 17f, 21f, 19f, 0.8f, out x, out z), "NaN slot -> false");
            Check.False(NpcMovementRules.QueueStandPoint(21f, 17f, 21f, 19f, float.NaN, out x, out z), "NaN gap -> false");
        }

        private static void NpcMovement_Planar_DistanceToSegment_DestinationMoved()
        {
            Check.Near(5f, NpcMovementRules.PlanarDistance(0f, 0f, 3f, 4f), Eps, "3-4-5");
            Check.Near(0f, NpcMovementRules.PlanarDistance(1f, 2f, 1f, 2f), Eps, "same point");
            // horizontal segment (0,0)-(10,0)
            Check.Near(3f, NpcMovementRules.DistanceToSegment(5f, 3f, 0f, 0f, 10f, 0f), Eps, "perpendicular foot");
            Check.Near(0f, NpcMovementRules.DistanceToSegment(5f, 0f, 0f, 0f, 10f, 0f), Eps, "on the segment");
            Check.Near(5f, NpcMovementRules.DistanceToSegment(-3f, 4f, 0f, 0f, 10f, 0f), Eps, "beyond A clamps to A");
            Check.Near(5f, NpcMovementRules.DistanceToSegment(13f, -4f, 0f, 0f, 10f, 0f), Eps, "beyond B clamps to B");
            Check.Near(2f, NpcMovementRules.DistanceToSegment(5f, 3f, 5f, 5f, 5f, 5f), Eps, "degenerate segment = point");
            // Ashford lane: slot0 (21,17) -> serve (21,15.6)
            Check.Near(0f, NpcMovementRules.DistanceToSegment(21f, 16.3f, 21f, 17f, 21f, 15.6f), Eps, "anchor is on the lane (the bug)");
            Check.Near(0.85f, NpcMovementRules.DistanceToSegment(21.85f, 16.3f, 21f, 17f, 21f, 15.6f), Eps, "lateral distance");
            Check.Near(0.7f, NpcMovementRules.DistanceToSegment(21f, 17.7f, 21f, 17f, 21f, 15.6f), Eps, "behind slot 0 clamps to slot 0");
            // DestinationMoved
            Check.False(NpcMovementRules.DestinationMoved(1f, 1f, 1.1f, 1f, 0.15f), "0.10 m < 0.15 -> not moved");
            Check.True(NpcMovementRules.DestinationMoved(1f, 1f, 1.2f, 1f, 0.15f), "0.20 m > 0.15 -> moved");
            Check.True(NpcMovementRules.DestinationMoved(1f, 1f, 1.1f, 1f, 0f), "threshold 0 -> any difference (equal is not moved)");
            Check.False(NpcMovementRules.DestinationMoved(1f, 1f, 1f, 1f, 0f), "identical with threshold 0 -> not moved");
            Check.True(NpcMovementRules.DestinationMoved(1f, 1f, 1f, 1f, float.NaN), "NaN threshold -> re-issue");
            Check.True(NpcMovementRules.DestinationMoved(1f, 1f, float.NaN, 1f, 0.15f), "NaN target -> re-issue");
        }

        // ------------------------------------------------------------------ the Ashford till geometry

        /// <summary>
        /// Replays the real Rusty Spur numbers (SceneWiringBuilder): queue slot 0 (21.0, 17.0),
        /// serve point (21.0, 15.6), player capsule radius 0.30, customer capsule radius 0.28,
        /// SaleCounter box x 20.2..21.8, z 14.6..15.4. The customer enters Buy ~0.4 m short of
        /// slot 0 (from the door side, north) and is sent sideways to the corner on the side-step
        /// line, then parallel to the lane to the stand spot (x = 21 -/+ offset, z = 15.95). For
        /// every player position in the serve corridor those three legs keep a clearance above the
        /// capsule sum (0.58) so no CharacterController depenetration can shove the player, and
        /// the stand spot stays within reach of the till. (A player standing right on slot 0 -
        /// within yieldDestinationClearance of the customer's Travel destination - makes the
        /// customer wait before arriving; that case is the NpcBrain yield, not this geometry.)
        /// </summary>
        private static void NpcMovement_TillLane_PlayerSweep_NeverWithinCapsuleSum()
        {
            const float slot0x = 21.0f, slot0z = 17.0f;
            const float servex = 21.0f, servez = 15.6f;
            const float fx = 0f, fz = -1f;                 // lane forward (slot0 -> serve, normalised)
            const float rx = -1f, rz = 0f;                 // right of the lane = (fz, -fx)
            const float capsuleSum = 0.28f + 0.30f;        // customer + player
            const float clearance = capsuleSum + 0.1f;     // margin above the capsule sum
            const float backOff = 0.35f;
            const float baseOffset = 0.85f;
            const float ex = 21.0f, ez = 17.4f;            // entry: 0.4 m north of slot 0 (door side)

            float worstStand = float.MaxValue, worstCorner = float.MaxValue, worstLeg = float.MaxValue, worstEntry = float.MaxValue;
            int samples = 0, entrySamples = 0;
            for (int ai = -22; ai <= 22; ai++)             // player lateral offset -1.1 .. +1.1
            {
                float lateral = ai * 0.05f;
                for (int bi = 4; bi <= 28; bi++)           // player depth behind the serve point: 0.2 .. 1.4 m (slot 0 at 1.4)
                {
                    float b = bi * 0.05f;
                    // player = serve - f * b + right * lateral  (b > 0 = back toward slot 0)
                    float px = servex - fx * b + rx * lateral;
                    float pz = servez - fz * b + rz * lateral;
                    float distLane = NpcMovementRules.DistanceToSegment(px, pz, slot0x, slot0z, servex, servez);
                    Check.True(distLane <= 1.1f + 1e-4f, "sweep point inside the corridor");
                    float offset = NpcMovementRules.SideStepOffset(lateral, baseOffset);
                    float offsetMag = offset < 0f ? -offset : offset;
                    Check.True(offsetMag >= 0.75f - 1e-4f && offsetMag <= 0.9f + 1e-4f, "offset in 0.75..0.9");
                    float standx = servex + rx * offset - fx * backOff;
                    float standz = servez + rz * offset - fz * backOff;
                    // corner: entry shifted sideways onto the side-step line (entry lateral is 0)
                    float cornerx = ex + rx * offset;
                    float cornerz = ez + rz * offset;

                    float dStand = NpcMovementRules.PlanarDistance(px, pz, standx, standz);
                    float dCorner = NpcMovementRules.PlanarDistance(px, pz, cornerx, cornerz);
                    float dLeg = NpcMovementRules.DistanceToSegment(px, pz, cornerx, cornerz, standx, standz);
                    float dEntry = NpcMovementRules.DistanceToSegment(px, pz, ex, ez, cornerx, cornerz);
                    worstStand = Math.Min(worstStand, dStand);
                    worstCorner = Math.Min(worstCorner, dCorner);
                    worstLeg = Math.Min(worstLeg, dLeg);
                    if (NpcMovementRules.PlanarDistance(px, pz, slot0x, slot0z) >= 0.65f)
                    {
                        worstEntry = Math.Min(worstEntry, dEntry);
                        entrySamples++;
                        Check.True(dEntry > clearance - 0.05f, "entry->corner leg clear at lateral " + lateral + " b " + b + " (got " + dEntry + ")");
                    }
                    Check.True(dStand > clearance, "stand spot clear of the player at lateral " + lateral + " b " + b + " (got " + dStand + ")");
                    Check.True(dCorner > clearance - 0.1f, "corner clear of the player at lateral " + lateral + " b " + b + " (got " + dCorner + ")");
                    Check.True(dLeg > clearance, "corner->stand leg clear at lateral " + lateral + " b " + b + " (got " + dLeg + ")");

                    // within reach of the till: at most a step from the serve point, and the
                    // customer capsule stays off the SaleCounter box (x 20.2..21.8, z 14.6..15.4)
                    float dServe = NpcMovementRules.PlanarDistance(standx, standz, servex, servez);
                    Check.True(dServe <= 1.0f, "stand spot within 1 m of the serve point (got " + dServe + ")");
                    Check.True(CapsuleClearsBox(standx, standz, 0.28f, 20.2f, 21.8f, 14.6f, 15.4f), "customer capsule does not overlap the counter box");
                    samples++;
                }
            }
            Check.True(samples == 45 * 25, "swept 1125 player positions");
            Check.True(entrySamples > 700, "entry leg checked for the non-slot-0 player positions (" + entrySamples + ")");
            Check.True(worstStand > 0.74f, "worst stand separation " + worstStand + " > 0.74 (deadzone edge 0.85 - 0.10)");
            Check.True(worstCorner > 0.80f, "worst corner separation " + worstCorner + " > 0.80");
            Check.True(worstLeg > 0.74f, "worst parallel leg separation " + worstLeg + " > 0.74 (deadzone edge)");
            Check.True(worstEntry > 0.70f, "worst entry separation " + worstEntry + " > 0.70");

            // The exact documented playthrough spot: player at the till anchor (21.0, 16.3).
            float anchorLat = (21.0f - servex) * rx + (16.3f - servez) * rz;
            float anchorOffset = NpcMovementRules.SideStepOffset(anchorLat, baseOffset);
            float ax = servex + rx * anchorOffset;
            float az = servez - fz * backOff;
            Check.Near(20.15f, ax, Eps, "anchor: side-step stands at x 20.15 (west of the lane)");
            Check.Near(15.95f, az, Eps, "anchor: side-step stands at z 15.95 (0.35 back toward the queue)");
            Check.Near(0.9192f, NpcMovementRules.PlanarDistance(21.0f, 16.3f, ax, az), 0.002f, "anchor separation ~0.92 m (was 0.3 m on the lane)");
            Check.True(NpcMovementRules.PlanarDistance(21.0f, 16.3f, ax, az) > 0.35f + capsuleSum - 0.03f, "separation > 0.35 shove threshold");
            // the customer's ready spot is off the lane, so the old through-the-anchor path is gone
            Check.True(NpcMovementRules.DistanceToSegment(ax, az, slot0x, slot0z, servex, servez) >= 0.75f, "stand spot is >= 0.75 m off the lane");
            // the corner at the entry depth is 0.85 m off the lane too, and the parallel leg keeps 0.85 m
            Check.Near(20.15f, ex + rx * anchorOffset, Eps, "anchor: corner sits west at x 20.15 (entry depth z 17.4)");
            Check.Near(0.85f, NpcMovementRules.DistanceToSegment(21.0f, 16.3f, ex + rx * anchorOffset, ez, ax, az), 0.01f, "parallel leg stays 0.85 m from the anchor");

            // Player on the east side (the playthrough's relocated anchor 21.7, 16.3): steps west, further away.
            float eastLat = (21.7f - servex) * rx + (16.3f - servez) * rz;
            float eastOffset = NpcMovementRules.SideStepOffset(eastLat, baseOffset);
            float eStandx = servex + rx * eastOffset;
            float eStandz = servez - fz * backOff;
            Check.Near(20.15f, eStandx, Eps, "east-side player: step stays west");
            Check.True(NpcMovementRules.PlanarDistance(21.7f, 16.3f, eStandx, eStandz) > 1.5f, "east-side player is > 1.5 m from the stand spot");

            // Player slightly west (+0.1 lateral is the deadzone edge): same side as the +offset, worst case ~0.75 m clear.
            Check.Near(0.85f, NpcMovementRules.SideStepOffset(0.1f, baseOffset), Eps, "deadzone edge keeps the + side");
            Check.True(NpcMovementRules.PlanarDistance(21.0f - 0.1f, 15.95f, servex + rx * 0.85f, servez - fz * backOff) > capsuleSum + 0.15f, "deadzone-edge stand separation > 0.73");
        }

        private static bool CapsuleClearsBox(float cx, float cz, float radius, float minX, float maxX, float minZ, float maxZ)
        {
            float nx = cx < minX ? minX : (cx > maxX ? maxX : cx);
            float nz = cz < minZ ? minZ : (cz > maxZ ? maxZ : cz);
            return NpcMovementRules.PlanarDistance(cx, cz, nx, nz) > radius;
        }

        // ------------------------------------------------------------------ source guards

        private static void NpcMovement_Static_SourceGuards_SerializedFields_And_NoStateWrites()
        {
            string brain = ReadSource("Gameplay/AI/NpcBrain.cs");
            string customer = ReadSource("Gameplay/AI/CustomerBrain.cs");
            string cop = ReadSource("Gameplay/AI/CopBrain.cs");
            string worker = ReadSource("Gameplay/AI/WorkerBrain.cs");
            string sale = ReadSource("Gameplay/City/SalePoint.cs");
            string checkpoint = ReadSource("Gameplay/AI/CheckpointSpawner.cs");
            string demanding = ReadSource("Gameplay/AI/DemandingCustomerDirector.cs");
            string presenter = ReadSource("Gameplay/AI/NpcCharacterPresenter.cs");
            string spawner = ReadSource("Gameplay/AI/CustomerSpawner.cs");
            string copSpawner = ReadSource("Gameplay/AI/CopSpawner.cs");
            string rules = ReadSource("Gameplay/AI/NpcMovementRules.cs");

            // NpcMovementRules is pure BCL: no UnityEngine / Core / mutable statics / clocks / dice.
            string rulesCode = StripLineComments(rules);
            Check.False(rulesCode.Contains("UnityEngine"), "NpcMovementRules has no UnityEngine");
            Check.False(rulesCode.Contains("Underlord.Core"), "NpcMovementRules has no Core dependency");
            Check.False(rulesCode.Contains("MonoBehaviour"), "NpcMovementRules is not a MonoBehaviour");
            string[] forbidden = { "WorldState", "CityState", "System.Random", "new Random", "Random.", "DateTime", "Guid", "PlayerPrefs", "Physics.IgnoreCollision" };
            string[][] codes =
            {
                new[] { "NpcMovementRules", rulesCode },
                new[] { "NpcBrain", StripLineComments(brain) },
                new[] { "CustomerBrain", StripLineComments(customer) },
                new[] { "CopBrain", StripLineComments(cop) },
                new[] { "WorkerBrain", StripLineComments(worker) },
                new[] { "SalePoint", StripLineComments(sale) },
                new[] { "CheckpointSpawner", StripLineComments(checkpoint) },
                new[] { "DemandingCustomerBrain", StripLineComments(demanding) },
                new[] { "NpcCharacterPresenter", StripLineComments(presenter) },
            };
            for (int i = 0; i < codes.Length; i++)
            {
                for (int k = 0; k < forbidden.Length; k++)
                {
                    Check.False(codes[i][1].Contains(forbidden[k]), codes[i][0] + " code must not contain '" + forbidden[k] + "'");
                }
            }

            // Pure AI classes never touch GameManager (CustomerBrain / SalePoint only read Catalog / Bottles through it, as before).
            string demandingBrainCode = StripLineComments(demanding.Substring(demanding.IndexOf("public sealed class DemandingCustomerBrain", StringComparison.Ordinal)));
            foreach (string pair in new[] { "NpcMovementRules|" + rulesCode, "NpcBrain|" + StripLineComments(brain), "CopBrain|" + StripLineComments(cop), "WorkerBrain|" + StripLineComments(worker), "NpcCharacterPresenter|" + StripLineComments(presenter) })
            {
                int bar = pair.IndexOf('|');
                string name = pair.Substring(0, bar);
                string src = pair.Substring(bar + 1);
                Check.False(src.Contains("GameManager"), name + " never touches GameManager");
            }
            // DemandingCustomerBrain only reads gm.Catalog for its reaction EffectData (pre-existing); no Core verbs.
            Check.False(demandingBrainCode.Contains("gm.Sell(") || demandingBrainCode.Contains("TrySpend") || demandingBrainCode.Contains("AddBottle(") || demandingBrainCode.Contains("AdvanceTick"), "DemandingCustomerBrain calls no Core mutation verbs");

            // ---- serialized field / public API names the scene wiring and PlayMode tests depend on
            string[] brainFields = { "agent", "walkSpeed", "arriveThreshold" };
            for (int i = 0; i < brainFields.Length; i++) Check.True(brain.Contains(" " + brainFields[i] + " ="), "NpcBrain keeps serialized field " + brainFields[i]);
            string[] brainApi =
            {
                "public bool AgentDeferred", "public NpcState State", "public bool HasEnteredState", "public float StateTime",
                "public NavMeshAgent Agent", "public float WalkSpeed", "public float ArriveThreshold", "public bool ChangeState(NpcState next)",
                "public void Tick(float deltaTime)", "public bool HasArrived()", "public static bool Arrived(bool pathPending, float remainingDistance, float threshold)",
                "public bool SetDestination(Vector3 destination)", "protected void StopMoving()", "protected virtual void OnAwake()",
                "protected virtual void OnAgentReady()", "protected virtual void OnStateEnter(NpcState state)", "protected virtual void OnStateUpdate(NpcState state)",
                "protected virtual void Awake()", "protected virtual void OnEnable()", "public const float DeferredSampleRadius", "public const float DeferredTimeoutSec",
            };
            for (int i = 0; i < brainApi.Length; i++) Check.True(brain.Contains(brainApi[i]), "NpcBrain keeps API: " + brainApi[i]);
            Check.True(brain.Contains("AddComponent<NavMeshAgent>()") && brain.Contains("OnAgentReady();"), "NpcBrain keeps the lazy agent creation path");
            Check.True(brain.Contains("agent.avoidancePriority") && brain.Contains("agent.angularSpeed") && brain.Contains("agent.acceleration") && brain.Contains("ObstacleAvoidanceType.HighQualityObstacleAvoidance"), "agent steering / avoidance setup present");
            Check.True(brain.Contains("protected bool MoveTo(Vector3 destination, bool force = false)") && brain.Contains("repathThreshold = 0.15f"), "throttled MoveTo + 0.15 m repath threshold");
            Check.True(brain.Contains("stuckSeconds = 2f") && brain.Contains("stuckPendingSeconds = 1.5f") && brain.Contains("_stuckRetried"), "bounded stuck / pathPending re-path");
            Check.True(brain.Contains("_yieldPaused") && brain.Contains("protected bool YieldToPlayer"), "player yield with opt-out");
            Check.True(brain.Contains("yieldPathHalfWidth = 0.62f") && brain.Contains("yieldPauseBeforeAvoid = 0.35f") && brain.Contains("yieldPassOffset = 0.85f") && brain.Contains("yieldAvoidTimeout = 2f") && brain.Contains("yieldMaxAvoids = 3"), "walk-around tunables present with defaults");
            Check.True(brain.Contains("private bool TryBeginAvoid(Vector3 travelDirection)") && brain.Contains("private void FinishAvoid()") && brain.Contains("if (_avoiding) return false;"), "walk-around side step + HasArrived false during the step");
            Check.True(brain.Contains("yieldPathHalfWidth") && brain.Contains("DistanceToSegment(") && brain.Contains("SampleNavMesh(candidate"), "walk-around corridor test + NavMesh-checked side step");
            Check.True(brain.Contains("protected void FacePoint(Vector3 worldPoint, float dt)") && brain.Contains("protected void IdleLookAround(float dt)"), "smooth facing + idle look helpers");

            string[] customerFields = { "effects" };
            for (int i = 0; i < customerFields.Length; i++) Check.True(customer.Contains(" " + customerFields[i] + ";"), "CustomerBrain keeps serialized field " + customerFields[i]);
            foreach (string api in new[] { "public bool ReadyToServe", "public bool IsAtServePoint", "public int QueueIndex", "public int Budget", "public SalePoint SalePoint",
                "public void PrepareForVisit(int budget, Transform leavePoint)", "public void OnQueueAssigned(SalePoint salePoint, int queueIndex)", "public void DetachFromSalePoint()",
                "public void OnSaleCompleted(SaleResult sale)", "public void OnSaleDeclined(int price)", "public void ReturnToPool()", "public event Action<CustomerBrain> LeaveCompleted" })
            {
                Check.True(customer.Contains(api), "CustomerBrain keeps API: " + api);
            }
            Check.True(customer.Contains("TryGetServeStand") && customer.Contains("_serveLeg") && customer.Contains("SampleNavMesh"), "CustomerBrain serves from the SalePoint side-step (corner leg)");
            Check.True(customer.Contains("QueueStandPosition") && customer.Contains("IdleLookAround(TickDelta)"), "CustomerBrain queue gap + idle look");
            Check.False(StripLineComments(customer).Contains("Quaternion.LookRotation"), "CustomerBrain never snaps rotation");

            foreach (string field in new[] { "queueSlots", "servePoint", "autoServe" })
                Check.True(sale.Contains(" " + field + ";") || sale.Contains(" " + field + " ="), "SalePoint keeps serialized field " + field);
            foreach (string api in new[] { "public bool AutoServe", "public bool HasServePoint", "public Vector3 ServePosition", "public int StockCount", "public bool RegisterCustomer(CustomerBrain customer)",
                "public bool UnregisterCustomer(CustomerBrain customer)", "public SaleResult ServeNext()", "public bool EnqueueBottle(MixedBatch batch)", "public MixedBatch PeekBottle()",
                "public void Configure(Transform[] slots, Transform serve, bool autoServeEnabled = true)", "public Vector3 QueueSlotPosition(int index, Vector3 fallback)",
                "public event Action<SaleResult> Sold", "public event Action<CustomerBrain, CustomerLeaveReason> CustomerLeft", "public enum ServeStatus", "public enum CustomerLeaveReason" })
            {
                Check.True(sale.Contains(api), "SalePoint keeps API: " + api);
            }
            Check.True(sale.Contains("if (front != null && front.ReadyToServe) ServeNext();"), "SalePoint autoServe semantics unchanged");
            Check.True(sale.Contains("public bool TryGetServeStand(Vector3 playerPosition, Vector3 fromPosition, out Vector3 stand, out Vector3 corner)"), "SalePoint.TryGetServeStand");
            Check.True(sale.Contains("NpcMovementRules.SideStepOffset(lateral, sideStepOffset)") && sale.Contains("NpcMovementRules.DistanceToSegment("), "side-step decision routed through NpcMovementRules");
            Check.True(sale.Contains("public Vector3 QueueStandPosition(int index, Vector3 slot, Vector3 from)") && sale.Contains("NpcMovementRules.QueueGapFor("), "queue gap routed through NpcMovementRules");
            Check.True(sale.Contains("(_standIsSideStep ? playerClearanceHysteresis : 0f)"), "side-step latch hysteresis present");

            foreach (string field in new[] { "waypoints", "pingPong", "startWaypointIndex", "waypointPauseSec", "stopDurationSec", "exitPoint", "animator", "stopBoolParam" })
                Check.True(cop.Contains(" " + field + ";") || cop.Contains(" " + field + " ="), "CopBrain keeps serialized field " + field);
            Check.True(cop.Contains("public static int StepWaypoint(int current, int count, bool pingPong, ref int direction)") && cop.Contains("public bool RequestStop()") && cop.Contains("public void BeginLeave()") && cop.Contains("public void PreparePatrol(Transform exit, int waypointIndexOverride = -1)"), "CopBrain keeps API");
            Check.True(cop.Contains("IdleLookAround(TickDelta)") && cop.Contains("FacePoint(CurrentWaypointPosition(), TickDelta)"), "CopBrain pause idle look + turn-around toward the next waypoint");

            foreach (string field in new[] { "workPoint", "restPoint", "idleDurationSec", "workDurationSec", "animator", "workingBoolParam" })
                Check.True(worker.Contains(" " + field + ";") || worker.Contains(" " + field + " ="), "WorkerBrain keeps serialized field " + field);
            Check.True(worker.Contains("FacePoint(player.position, TickDelta)") && worker.Contains("FacePoint(WorkFacingPoint(), TickDelta)") && worker.Contains("IdleLookAround(TickDelta)"), "WorkerBrain faces the player / work point, idle-looks otherwise");

            foreach (string field in new[] { "playerTransform", "checkpointSpots", "poolRoot", "spawnOffset", "interactableLayer", "radius", "checkSeconds", "despawnSeconds", "moveSpeed", "searchRange", "cooldownSeconds", "checkpointChancePerCheckPerMille", "searchKind", "handleAlternativeKeys", "resistKey", "shoveKey", "strikeKey" })
                Check.True(checkpoint.Contains(" " + field + ";") || checkpoint.Contains(" " + field + " ="), "CheckpointSpawner keeps serialized field " + field);
            Check.True(checkpoint.Contains("public sealed class CheckpointTrooperBrain : NpcBrain") && checkpoint.Contains("repathDistance = 0.75f"), "CheckpointTrooperBrain keeps repathDistance");
            Check.True(checkpoint.Contains("YieldToPlayer = false"), "trooper turns the player yield off");
            Check.True(checkpoint.Contains("ApproachStoppingDistance(WalkSpeed, chaseBraking, chaseMinStop, chaseMaxStop)") && checkpoint.Contains("chaseMinStop = 1.2f") && checkpoint.Contains("chaseMaxStop = 1.5f"), "trooper chase stops 1.2-1.5 m short of the player");
            Check.True(checkpoint.Contains("FacePoint(player.position, dt)") && checkpoint.Contains("TryBeginGiveWay(player)") && checkpoint.Contains("giveWayRadius = 0.8f"), "trooper smooth face + side-step give-way");
            Check.False(StripLineComments(checkpoint).Contains("Quaternion.LookRotation"), "CheckpointTrooperBrain no longer snaps rotation");
            Check.True(checkpoint.Contains("ResetGiveWay") && checkpoint.Contains("SetDestination(_post)"), "trooper returns to its post after giving way");

            Check.True(demanding.Contains("public sealed class DemandingCustomerBrain : NpcBrain") && demanding.Contains("YieldToPlayer = false"), "DemandingCustomerBrain : NpcBrain, yield off");
            Check.True(demanding.Contains("FacePoint(_player.position, dt)"), "DemandingCustomerBrain faces the player smoothly");
            Check.False(StripLineComments(demanding).Contains("Quaternion.LookRotation"), "DemandingCustomerBrain no longer snaps rotation");
            Check.True(demanding.Contains("repathDistance = 0.75f") && demanding.Contains("public void Prepare(Transform player, float stopDistanceMetres, float resumeDistanceMetres, float chaseMetersPerSecond,"), "DemandingCustomerBrain API kept");

            Check.True(presenter.Contains("private bool facePlayerInRange = true;") && presenter.Contains("NpcMovementRules.TurnStep(") && presenter.Contains("GetComponent<NpcBrain>()"), "NpcCharacterPresenter faces a nearby player when there is no NpcBrain");
            Check.True(presenter.Contains("facePlayerRange = 3f") && presenter.Contains("faceTurnSpeedDeg = 300f"), "presenter presence tunables have safe defaults");

            // spawner wiring field names untouched
            foreach (string field in new[] { "proceduralBodies", "salePoint", "spawnPoints", "customerPrefabs", "exitPoint", "poolRoot", "maxConcurrent", "dayIntervalSec", "nightIntervalSec" })
                Check.True(spawner.Contains(" " + field + ";") || spawner.Contains(" " + field + " ="), "CustomerSpawner keeps serialized field " + field);
            foreach (string field in new[] { "proceduralBodies", "patrolWaypoints", "patrolPingPong", "copPrefab", "spawnPoints", "exitPoint", "poolRoot" })
                Check.True(copSpawner.Contains(" " + field + ";") || copSpawner.Contains(" " + field + " ="), "CopSpawner keeps serialized field " + field);

            // no fixes via collision ignoring / teleporting into the player
            Check.False(StripLineComments(customer).Contains("Physics.IgnoreCollision") || StripLineComments(sale).Contains("Physics.IgnoreCollision"), "no Physics.IgnoreCollision shortcut");
        }

        private static string StripLineComments(string src)
        {
            return string.Join("\n", Array.FindAll(src.Split('\n'), l => !l.TrimStart().StartsWith("//")));
        }
    }
}
