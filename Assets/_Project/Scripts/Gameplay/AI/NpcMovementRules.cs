using System;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Pure decision helpers for the NPC movement pass (BCL only - no UnityEngine, no Core, no
    /// allocations, no clocks, no dice). Every method is deterministic: same inputs -> same outputs.
    /// The engine side (NpcBrain / CustomerBrain / SalePoint / CopBrain / WorkerBrain /
    /// CheckpointTrooperBrain / DemandingCustomerBrain) feeds these numbers into transforms and
    /// NavMeshAgents:
    ///
    ///   * TurnStep / NormalizeYaw / DeltaYaw / YawToward - shortest-arc yaw stepping so NPCs turn
    ///     smoothly instead of snapping (Unity yaw convention: 0 = +Z, 90 = +X, atan2(dx, dz)).
    ///   * IdleLookYaw / PhaseFor - deterministic small look-around while standing idle.
    ///   * ShouldYield - the gentle "player in my way" test (distance + ahead cone).
    ///   * ApproachStoppingDistance - braking distance added to a minimum stop radius (chase /
    ///     approach targets stop short of the player instead of walking into them).
    ///   * SideStepOffset / DistanceToSegment / QueueGapFor / QueueStandPoint - the till serve
    ///     side-step (front customer steps beside the lane when the player stands in it) and the
    ///     queue gap (waiting customers stop short of their slot).
    /// </summary>
    public static class NpcMovementRules
    {
        // ---- serve side-step tunables (SideStepOffset clamps a requested base offset into this band)
        /// <summary>Lateral offset used when the caller passes no / an invalid base offset.</summary>
        public const float SideStepDefault = 0.85f;
        /// <summary>Smallest lateral serve side-step in metres.</summary>
        public const float SideStepMin = 0.75f;
        /// <summary>Largest lateral serve side-step in metres (must stay within reach of the till).</summary>
        public const float SideStepMax = 0.9f;
        /// <summary>|player lateral offset| below this counts as "centred on the lane" and takes the + side.</summary>
        public const float SideStepDeadzone = 0.1f;

        // ---- idle look-around
        /// <summary>Seconds standing still before the idle look-around starts.</summary>
        public const float IdleLookDelay = 1.0f;
        /// <summary>Seconds for the look-around to ramp from 0 to full amplitude (no pop when it starts).</summary>
        public const float IdleLookRamp = 1.5f;
        /// <summary>Upper clamp for the idle look-around amplitude in degrees (brief: 20-25 deg).</summary>
        public const float IdleLookAmplitudeMax = 25f;

        // ------------------------------------------------------------------ yaw / turning

        /// <summary>Wraps a yaw in degrees to (-180, 180]. NaN / Infinity -> 0.</summary>
        public static float NormalizeYaw(float yawDeg)
        {
            if (float.IsNaN(yawDeg) || float.IsInfinity(yawDeg)) return 0f;
            double r = yawDeg % 360.0;
            if (r <= -180.0) r += 360.0;
            else if (r > 180.0) r -= 360.0;
            return (float)r;
        }

        /// <summary>Shortest signed step from <paramref name="currentYaw"/> to <paramref name="targetYaw"/> in (-180, 180].</summary>
        public static float DeltaYaw(float currentYaw, float targetYaw)
        {
            if (float.IsNaN(currentYaw) || float.IsNaN(targetYaw) || float.IsInfinity(currentYaw) || float.IsInfinity(targetYaw)) return 0f;
            return NormalizeYaw(NormalizeYaw(targetYaw) - NormalizeYaw(currentYaw));
        }

        /// <summary>
        /// One shortest-arc yaw step from currentYaw toward targetYaw at most degPerSec * dt degrees.
        /// Returns the new yaw wrapped to (-180, 180]. A non-positive / NaN dt or degPerSec leaves
        /// the yaw unchanged; a large dt lands exactly on the target. The path never wraps the long
        /// way (170 -> -170 turns +20 deg through 180).
        /// </summary>
        public static float TurnStep(float currentYaw, float targetYaw, float degPerSec, float dt)
        {
            float cur = NormalizeYaw(currentYaw);
            if (!(dt > 0f)) return cur;
            float delta = DeltaYaw(cur, targetYaw);
            if (float.IsNaN(delta)) return cur;
            float max = degPerSec > 0f ? degPerSec * dt : 0f;
            if (float.IsNaN(max)) max = 0f;
            if (Math.Abs(delta) <= max) return NormalizeYaw(cur + delta);
            return NormalizeYaw(cur + (delta > 0f ? max : -max));
        }

        /// <summary>Yaw (degrees, atan2(dx, dz) convention) of the planar direction from (fromX, fromZ) to (toX, toZ). 0 when coincident.</summary>
        public static float YawToward(float fromX, float fromZ, float toX, float toZ)
        {
            double dx = (double)toX - fromX;
            double dz = (double)toZ - fromZ;
            if (Math.Abs(dx) < 1e-9 && Math.Abs(dz) < 1e-9) return 0f;
            return NormalizeYaw((float)(Math.Atan2(dx, dz) * 180.0 / Math.PI));
        }

        // ------------------------------------------------------------------ idle look-around

        /// <summary>Deterministic per-position look phase in [0, 1): spreads NPCs so they do not sway in sync.</summary>
        public static float PhaseFor(float x, float z)
        {
            double v = (double)x * 0.137 + (double)z * 0.293;
            v -= Math.Floor(v);
            if (double.IsNaN(v) || double.IsInfinity(v)) return 0f;
            return (float)v;
        }

        /// <summary>
        /// Yaw offset (degrees) of the idle look-around <paramref name="elapsedSec"/> after the NPC
        /// stopped: 0 before IdleLookDelay, then a sine of period periodSec ramped in over
        /// IdleLookRamp, bounded by |amplitudeDeg| (clamped to [0, IdleLookAmplitudeMax]).
        /// </summary>
        public static float IdleLookYaw(float elapsedSec, float phase, float amplitudeDeg, float periodSec)
        {
            if (!(elapsedSec > IdleLookDelay) || !(periodSec > 0f)) return 0f;
            float amp = amplitudeDeg;
            if (!(amp > 0f)) return 0f;
            if (amp > IdleLookAmplitudeMax) amp = IdleLookAmplitudeMax;
            float t = elapsedSec - IdleLookDelay;
            float ramp = t < IdleLookRamp ? t / IdleLookRamp : 1f;
            double angle = 2.0 * Math.PI * (t / (double)periodSec) + (double)phase * 2.0 * Math.PI;
            return (float)(amp * ramp * Math.Sin(angle));
        }

        // ------------------------------------------------------------------ yield / approach

        /// <summary>
        /// True when the player stands in the way of a moving NPC: closer than yieldDistance and
        /// ahead within the cone where aheadDot = dot(unit to player, unit travel direction) is
        /// above aheadDotThreshold (0.35 ~ 70 degrees). NaN / negative inputs are false.
        /// </summary>
        public static bool ShouldYield(float distanceToPlayer, float aheadDot, float yieldDistance = 1.25f, float aheadDotThreshold = 0.35f)
        {
            if (float.IsNaN(distanceToPlayer) || float.IsNaN(aheadDot)) return false;
            if (!(yieldDistance > 0f)) return false;
            if (distanceToPlayer < 0f || distanceToPlayer >= yieldDistance) return false;
            return aheadDot > aheadDotThreshold;
        }

        /// <summary>
        /// Stopping distance for an approach at <paramref name="speed"/> m/s with
        /// <paramref name="braking"/> m/s^2 deceleration: minStop + v^2 / (2 * braking), clamped to
        /// [minStop, maxStop]. No speed -> minStop; no braking -> maxStop. Used so a chaser / walker
        /// stops short of the player instead of walking into them.
        /// </summary>
        public static float ApproachStoppingDistance(float speed, float braking, float minStop, float maxStop)
        {
            float lo = minStop > 0f ? minStop : 0f;
            float hi = maxStop > lo ? maxStop : lo;
            if (float.IsNaN(speed) || speed <= 0f) return lo;
            if (float.IsInfinity(speed)) return hi;
            if (float.IsNaN(braking) || braking <= 0f) return hi;
            float d = speed * speed / (2f * braking);
            if (float.IsNaN(d)) return lo;
            float total = lo + d;
            return total > hi ? hi : total;
        }

        // ------------------------------------------------------------------ serve side-step / queue

        /// <summary>
        /// Signed lateral offset (metres, along the lane's right vector) the front customer steps
        /// to when the player stands in the serve lane: always AWAY from the player, magnitude
        /// clamped to [SideStepMin, SideStepMax] (invalid baseOffset -> SideStepDefault). A player
        /// centred on the lane (|playerLateral| &lt;= SideStepDeadzone) takes the positive side so
        /// the choice is deterministic; the deadzone stops the side flipping while the player
        /// hovers over the lane centre.
        /// </summary>
        public static float SideStepOffset(float playerLateral, float baseOffset)
        {
            float mag = baseOffset;
            if (!(mag > 0f) || float.IsNaN(mag) || float.IsInfinity(mag)) mag = SideStepDefault;
            if (mag < SideStepMin) mag = SideStepMin;
            if (mag > SideStepMax) mag = SideStepMax;
            if (!float.IsNaN(playerLateral) && playerLateral > SideStepDeadzone) return -mag;
            return mag;
        }

        /// <summary>
        /// Extra gap multiplier-safe distance for a queueing customer: queueGap for the first slot
        /// behind the front; customers sharing the last authored slot line up one gap deeper per
        /// extra customer. Index 0 / non-positive gap -> 0 (the front customer is never pulled back).
        /// </summary>
        public static float QueueGapFor(float queueGap, int index, int lastSlotIndex)
        {
            if (!(queueGap > 0f) || float.IsNaN(queueGap)) return 0f;
            if (index <= 0) return 0f;
            int last = lastSlotIndex < 0 ? 0 : lastSlotIndex;
            int extra = index > last ? index - last : 0;
            return queueGap * (1 + extra);
        }

        /// <summary>
        /// Standing point for a queueing customer: the slot pulled back toward the customer's
        /// current position (the approach side) by <paramref name="gap"/> metres, never further
        /// than the customer is from the slot (so a customer already inside the gap stays put).
        /// False when the gap is not usable (non-positive, coincident, NaN) - caller keeps the slot.
        /// </summary>
        public static bool QueueStandPoint(float slotX, float slotZ, float fromX, float fromZ, float gap, out float standX, out float standZ)
        {
            standX = slotX;
            standZ = slotZ;
            if (!(gap > 0f) || float.IsNaN(gap) || float.IsNaN(slotX) || float.IsNaN(slotZ) || float.IsNaN(fromX) || float.IsNaN(fromZ)) return false;
            double dx = (double)fromX - slotX;
            double dz = (double)fromZ - slotZ;
            double d = Math.Sqrt(dx * dx + dz * dz);
            if (d < 0.05) return false;
            double back = gap < d ? gap : d;
            standX = (float)(slotX + dx / d * back);
            standZ = (float)(slotZ + dz / d * back);
            return true;
        }

        // ------------------------------------------------------------------ planar helpers

        /// <summary>Planar (x/z) distance between two points.</summary>
        public static float PlanarDistance(float ax, float az, float bx, float bz)
        {
            double dx = (double)ax - bx;
            double dz = (double)az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Planar distance from point P to the segment A-B (0 for a degenerate A == B segment).</summary>
        public static float DistanceToSegment(float px, float pz, float ax, float az, float bx, float bz)
        {
            double vx = (double)bx - ax;
            double vz = (double)bz - az;
            double wx = (double)px - ax;
            double wz = (double)pz - az;
            double len2 = vx * vx + vz * vz;
            double t = len2 > 1e-12 ? (wx * vx + wz * vz) / len2 : 0.0;
            if (t < 0.0) t = 0.0;
            else if (t > 1.0) t = 1.0;
            double cx = ax + vx * t;
            double cz = az + vz * t;
            double dx = px - cx;
            double dz = pz - cz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>True when (bx, bz) is more than <paramref name="threshold"/> metres from (ax, az). NaN threshold / distance -> true (re-issue).</summary>
        public static bool DestinationMoved(float ax, float az, float bx, float bz, float threshold)
        {
            if (float.IsNaN(threshold) || threshold < 0f) return true;
            float dx = bx - ax;
            float dz = bz - az;
            if (float.IsNaN(dx) || float.IsNaN(dz)) return true;
            return dx * dx + dz * dz > threshold * threshold;
        }
    }
}
