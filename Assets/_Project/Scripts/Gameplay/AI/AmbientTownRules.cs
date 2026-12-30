using System;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Pure decision helpers for the AAA ambient-town pass (BCL only - no UnityEngine, no Core,
    /// no allocations, no clocks, no dice). Every method is deterministic: same inputs -> same
    /// outputs. The engine side feeds these numbers into transforms, materials and NavMeshAgents:
    ///
    ///   * Dusk / headlights - IsDusk(phase01) and HeadlightIntensity(phase01) over the
    ///     DayNightLightingRig's normalized time of day (0 = midnight, 0.30 = rig dusk reference /
    ///     start of the day look, 0.55 = noon, 0.70 = evening onset, 0.80 = full dusk/night).
    ///     Headlights and passing traffic only show while IsDusk; intensity ramps in over the
    ///     evening [0.70 .. 0.80] and out over the morning [0.20 .. 0.30].
    ///   * Traffic - two distant passing silhouettes on Main Street (AmbientTownAtmosphere):
    ///     TrafficOffset(time, index) is the normalized loop phase (0..1) of silhouette index at
    ///     scene time; TrafficX / TrafficZ / TrafficYaw place it. Index 0 drives east (+X) in the
    ///     south lane (z = 27.6, 9.6 m/s, period 25 s); index 1 drives west (-X) in the north lane
    ///     (z = 32.4, 11.4 m/s, period ~21.05 s), staggered 9.5 s. Both run the 240 m highway
    ///     span x = -60 .. 180 (60 m past each end of the playable block).
    ///     LEGACY authored-block coordinates (City_B / pre-rework Ashford block); the reworked base
    ///     town has TownTraffic loops on the v5 streets and AmbientTownAtmosphere builds no ambient
    ///     traffic silhouettes there (see ReworkedTownRootName).
    ///   * Parked silhouettes - ParkedX / ParkedZ / ParkedYaw for the 3 curbside vehicles in
    ///     front of the Rusty Spur (x 24.0, 29.1) and the Hardware store (x 45.9) in the south
    ///     parking lane of Main Street (z 25.15, y 0.03, all facing east).
    ///     LEGACY authored-block coordinates (the 120x60 City_B layout). The reworked base town
    ///     (GrandTownBuilder / GrandTown_Ashford) has its own parked cars (TownStreetFurniture) and
    ///     moving traffic (TownTraffic) on the v5 streets, so AmbientTownAtmosphere does not build
    ///     these silhouettes there (z 25.15 would sit on the v5 south sidewalk).
    ///   * Customer idle clusters - deterministic hash picks for customers idling outside the
    ///     Rusty Spur / Hardware front (CustomerSpawner + CustomerBrain): ClusterHash /
    ///     ClusterVenueFor / ClusterSlotFor / ClusterSpot give the venue and anchor-relative
    ///     spot, ClusterFacingPoint the venue door they face, ClusterDwellSeconds the 8..20 s
    ///     dwell, ClusterTalkInterval the staggered 3..5 s talk-gesture cadence while 2+
    ///     clustered peers stand within ClusterPeerRange (2.5 m).
    ///   * Pedestrian cadence (AAA Wave 4) - PedestrianDensity / PedestrianCadence map the
    ///     normalized time of day to a bounded crowd multiplier on one smooth, cyclic keyframe
    ///     curve (C1 at every keyframe and across midnight): busy day / dusk reference
    ///     1.8..2.2x over phase 0.28..0.55, moderate afternoon (~1.15x at 0.64), quiet evening
    ///     and late night 0.22..0.35x over 0.70..0.95, neutral 1.0x for NaN / Infinity.
    ///     IdleSpawnInterval scales the spawner's base idle interval by the inverse density
    ///     (base / density, bounded to [base/2.2, base/0.2]); MaxIdleClustersFor adds one
    ///     extra cluster (PeakClusterBonus, at most PeakClusterBonusMax) while density is at
    ///     or above PeakClusterDensityThreshold (1.75 -> peak day/dusk window ~0.25..0.58).
    ///   * Customer reaction beat - IsWildEffect / ShouldReactOnEffect decide when a freshly
    ///     applied wild effect (big_head / neon_glow / hoppy) plays the body's "react" flinch
    ///     once per Apply (ReactGestureKind).
    ///   * Cop strobe emphasis - StrobeScaleFor(wanted) returns 1.0 on patrol / holding a stop
    ///     and 1.35 while the player is wanted (InvestigationProbe.IsWanted), so CopBrain only
    ///     re-attaches VFX_PoliceStrobe on a scale transition.
    ///   * Bar toast beat (AAA Wave 5) - IsBarSocialHour(phase01) gates the evening social window
    ///     [0.68 .. 0.92]; BarToastCadence(venue, time, phase) / NextBarToastDelay(venue) /
    ///     BarToastOffset(venue) / BarToastBeat(venue, time) give each cluster venue a
    ///     deterministic 10..18 s beat with a 0.75 s pulse window; ShouldBarToast(clusteredPatrons,
    ///     phase, busy) needs >= 2 patrons and no gesture playing. The lead patron raises a glass
    ///     with BarToastLeadGestureKind ("sale": arm raise ~58 deg, 0.9 s) and clustered neighbours
    ///     answer BarToastReplyDelay (0.35 s) later with BarToastReplyGestureKind ("acknowledge":
    ///     0.55 s nod).
    ///   * Wanted cop scan (AAA Wave 5) - CopScanInterval/Duration/Amplitude(scanIndex) roll a
    ///     deterministic 6..10 s trigger cooldown, 1.2..2.0 s pause and +/-35..50 deg sweep;
    ///     ShouldCopScan(wanted, patrolling, sinceLast, scanIndex) and ShouldContinueCopScan(
    ///     wanted, playerDistance, elapsed, duration, clearance) gate it; CopScanYaw(elapsed,
    ///     duration, amplitude) is one full sinusoid 0 -> +amp -> 0 -> -amp -> 0 over the pause.
    ///   * Landmark clearance (AAA Wave 5) - AvoidLandmarkPoint / ClearLandmarks push a candidate
    ///     spot out of LandmarkClearanceRadius (1.2 m) around static landmark anchors (nearby
    ///     static obstacles / venue door anchors) without touching the NavMesh.
    /// </summary>
    public static class AmbientTownRules
    {
        // ------------------------------------------------------------------ dusk / headlights

        /// <summary>Phase where the lighting rig's day look begins (== DayNightLightingRig.ReferenceTime / SkyboxBlend.DuskReferencePhase).</summary>
        public const float DayStartPhase = 0.30f;
        /// <summary>Evening phase where headlights start fading in (traffic silhouettes appear).</summary>
        public const float DuskOnsetPhase = 0.70f;
        /// <summary>Evening phase where headlights reach full intensity.</summary>
        public const float HeadlightFullPhase = 0.80f;
        /// <summary>Morning phase until which headlights stay at full intensity.</summary>
        public const float HeadlightDawnEndPhase = 0.20f;

        /// <summary>Wraps a normalized time of day to [0, 1). NaN / Infinity -> 0.</summary>
        public static float Wrap01(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return 0f;
            double r = value % 1.0;
            if (r < 0.0) r += 1.0;
            float f = (float)r;
            return f >= 1f ? 0f : f;
        }

        /// <summary>
        /// True while the dusk / night look is on: phase before the day start (morning dusk/night)
        /// or after the evening onset. Day (0.30 .. 0.70 inclusive) and NaN are false.
        /// </summary>
        public static bool IsDusk(float phase01)
        {
            if (float.IsNaN(phase01) || float.IsInfinity(phase01)) return false;
            float p = Wrap01(phase01);
            return p < DayStartPhase || p > DuskOnsetPhase;
        }

        /// <summary>
        /// Headlight / glow intensity for a normalized time of day, in [0, 1]:
        ///   0 for the day window [0.30 .. 0.70],
        ///   smooth 0 -> 1 over the evening ramp [0.70 .. 0.80],
        ///   1 through the night [0.80 .. 1] and [0 .. 0.20],
        ///   smooth 1 -> 0 over the morning ramp [0.20 .. 0.30].
        /// NaN / Infinity -> 0.
        /// </summary>
        public static float HeadlightIntensity(float phase01)
        {
            if (float.IsNaN(phase01) || float.IsInfinity(phase01)) return 0f;
            float p = Wrap01(phase01);
            if (p >= DuskOnsetPhase && p < HeadlightFullPhase)
            {
                return Smooth01((p - DuskOnsetPhase) / (HeadlightFullPhase - DuskOnsetPhase));
            }
            if (p >= HeadlightFullPhase || p <= HeadlightDawnEndPhase) return 1f;
            if (p > HeadlightDawnEndPhase && p < DayStartPhase)
            {
                return 1f - Smooth01((p - HeadlightDawnEndPhase) / (DayStartPhase - HeadlightDawnEndPhase));
            }
            return 0f;
        }

        private static float Smooth01(float x)
        {
            if (!(x > 0f)) return 0f;
            if (x >= 1f) return 1f;
            return x * x * (3f - 2f * x);
        }

        // ------------------------------------------------------------------ distant traffic silhouettes

        /// <summary>Number of passing traffic silhouettes (AmbientTownAtmosphere builds one root each).</summary>
        public const int TrafficCount = 2;
        /// <summary>Highway span start (x, metres) - 60 m west of the authored block (legacy; see class summary).</summary>
        public const float TrafficSpanStartX = -60f;
        /// <summary>Highway span end (x, metres) - 60 m east of the playable block.</summary>
        public const float TrafficSpanEndX = 180f;
        /// <summary>Road-surface height the traffic silhouettes ride at (m).</summary>
        public const float TrafficY = 0.03f;
        /// <summary>Eastbound lane centre z (legacy authored Main St, road z 24..36). The reworked town uses
        /// TownTraffic lanes at half - 1.5 (v5 Main St asphalt z 26.5..33.5).</summary>
        public const float TrafficLaneZA = 27.6f;
        /// <summary>Westbound lane centre z (north half of Main Street).</summary>
        public const float TrafficLaneZB = 32.4f;
        /// <summary>Minimum / maximum passing speed (m/s) the traffic design must respect.</summary>
        public const float TrafficMinSpeed = 8f;
        public const float TrafficMaxSpeed = 12f;
        /// <summary>Shortest / longest loop period (s) the traffic design must respect.</summary>
        public const float TrafficMinPeriod = 18f;
        public const float TrafficMaxPeriod = 35f;

        /// <summary>Passing speed (m/s): index 0 = 9.6 m/s eastbound, index 1 = 11.4 m/s westbound.</summary>
        public static float TrafficSpeed(int index)
        {
            return index == 1 ? 11.4f : 9.6f;
        }

        /// <summary>Loop period (s) = span (240 m) / speed: 25.0 s for index 0, ~21.05 s for index 1.</summary>
        public static float TrafficPeriod(int index)
        {
            float speed = TrafficSpeed(index);
            return (TrafficSpanEndX - TrafficSpanStartX) / speed;
        }

        /// <summary>Start-time stagger (s): index 0 starts at 0, index 1 is 9.5 s into its loop at t = 0.</summary>
        public static float TrafficStagger(int index)
        {
            return index == 1 ? 9.5f : 0f;
        }

        /// <summary>Travel direction on X: +1 eastbound (index 0), -1 westbound (index 1).</summary>
        public static float TrafficDirection(int index)
        {
            return index == 1 ? -1f : 1f;
        }

        /// <summary>Lane centre z for silhouette index (27.6 eastbound, 32.4 westbound).</summary>
        public static float TrafficLaneZ(int index)
        {
            return index == 1 ? TrafficLaneZB : TrafficLaneZA;
        }

        /// <summary>Yaw (degrees, 0 = +Z, 90 = +X) the silhouette faces: 90 eastbound, 270 westbound.</summary>
        public static float TrafficYaw(int index)
        {
            return index == 1 ? 270f : 90f;
        }

        /// <summary>
        /// Normalized loop phase in [0, 1) of silhouette <paramref name="index"/> at scene time
        /// <paramref name="time"/> (seconds): Wrap01((time + stagger) / period). Deterministic,
        /// wraps at the period; negative time wraps too; NaN -> 0.
        /// </summary>
        public static float TrafficOffset(float time, int index)
        {
            if (float.IsNaN(time) || float.IsInfinity(time)) return 0f;
            float period = TrafficPeriod(index);
            if (!(period > 0f)) return 0f;
            return Wrap01((time + TrafficStagger(index)) / period);
        }

        /// <summary>
        /// World X of silhouette <paramref name="index"/> at scene time <paramref name="time"/>:
        /// index 0 lerps -60 -> 180 (eastbound), index 1 lerps 180 -> -60 (westbound) over its
        /// normalized loop phase. Continuous except the wrap jump at the loop boundary.
        /// </summary>
        public static float TrafficX(float time, int index)
        {
            float u = TrafficOffset(time, index);
            if (index == 1) return TrafficSpanEndX + (TrafficSpanStartX - TrafficSpanEndX) * u;
            return TrafficSpanStartX + (TrafficSpanEndX - TrafficSpanStartX) * u;
        }

        // ------------------------------------------------------------------ parked silhouettes

        /// <summary>Number of parked vehicle silhouettes at the Spur / Hardware kerb (2..4).</summary>
        public const int ParkedCount = 3;
        /// <summary>Road-surface height the parked silhouettes stand on (m).</summary>
        public const float ParkedY = 0.03f;
        /// <summary>Kerbside parking lane z (south edge of Main Street, 1.15 m off the south sidewalk) - authored
        /// block layout (City_B); the reworked base town skips the ambient silhouettes (see class summary).</summary>
        public const float ParkedZ = 25.15f;
        /// <summary>All parked silhouettes face east along the south kerb (yaw 90 = +X).</summary>
        public const float ParkedYaw = 90f;

        /// <summary>
        /// Parked vehicle centre X: 24.0 and 29.1 in front of the Rusty Spur (legacy door x 27.15),
        /// 45.9 in front of the Hardware store (legacy door x 46.0); the reworked town relocates row_a by
        /// -25/+3.0 (doors now Spur centre x 2.2, Hardware x 19.75..22.25) and skips these silhouettes.
        /// Unknown index -> the Spur spot.
        /// </summary>
        public static float ParkedX(int index)
        {
            if (index == 1) return 29.1f;
            if (index == 2) return 45.9f;
            return 24.0f;
        }

        // ------------------------------------------------------------------ customer idle clusters

        public const int ClusterVenueSpur = 0;
        public const int ClusterVenueHardware = 1;
        /// <summary>Venues with idle-cluster anchor spots (Rusty Spur front, Hardware front).</summary>
        public const int ClusterVenueCount = 2;
        /// <summary>Cluster spots per venue.</summary>
        public const int ClusterSpotCount = 3;
        /// <summary>Sidewalk slab top y the cluster spots stand on (m).</summary>
        public const float ClusterY = 0.10f;
        /// <summary>Planar distance (m) within which two clustered customers count as peers (face each other + talk).</summary>
        public const float ClusterPeerRange = 2.5f;
        /// <summary>Dwell time range at a cluster spot (seconds).</summary>
        public const float ClusterDwellMin = 8f;
        public const float ClusterDwellMax = 20f;
        /// <summary>Talk gesture cadence range while clustered with a peer (seconds).</summary>
        public const float ClusterTalkIntervalMin = 3f;
        public const float ClusterTalkIntervalMax = 5f;
        /// <summary>Lead-in before the first talk gesture at a cluster spot (seconds).</summary>
        public const float ClusterTalkLeadMin = 0.8f;
        public const float ClusterTalkLeadMax = 2.4f;
        /// <summary>Spur anchor (Spur_RustySpurDoor, authored z 23.1; relocated by row_a -25/+3.0 in the reworked
        /// town) is on the sidewalk; the door sits this far south (authored z 22.0). Anchor-relative, unchanged.</summary>
        public const float SpurDoorOffsetZ = -1.1f;

        // Anchor-relative cluster spots (dx, dz) measured from the venue anchor transform (the anchors below are
        // the authored-block coordinates; in the reworked town BaseTownRework moves the anchors by row_a -25/+3.0
        // and the same relative offsets apply):
        //   Spur: anchor = Spur_RustySpurDoor (authored sidewalk in front of the door, z 23.1)
        //         slot 0 = 2.10 m west, 1.70 m clear of the doorway edge; slot 1 = 2.25 m east;
        //         slot 2 = 3.05 m west, 0.20 m toward the kerb (skips the chalkboard at authored x 24.6).
        //   Hardware: anchor = midpoint of Hardware_DoorLeaf_L / Hardware_DoorLeaf_R (authored z 22.03)
        //         slot 0 = 2.45 m west, 0.85 m out onto the sidewalk (1.2 m clear of the door edge);
        //         slot 1 = 2.55 m east; slot 2 = 3.55 m east, 1.25 m out.
        private static readonly float[] SpurSpotDx = { -2.10f, 2.25f, -3.05f };
        private static readonly float[] SpurSpotDz = { -0.10f, -0.10f, 0.20f };
        private static readonly float[] HardwareSpotDx = { -2.45f, 2.55f, 3.55f };
        private static readonly float[] HardwareSpotDz = { 0.85f, 0.85f, 1.25f };

        /// <summary>Deterministic 31-bit hash for idle-cluster customer sequence number (stable across runs).</summary>
        public static int ClusterHash(int sequence)
        {
            unchecked
            {
                uint x = (uint)sequence ^ 0x9E3779B9u;
                x *= 0x85EBCA6Bu;
                x ^= x >> 13;
                x *= 0xC2B2AE35u;
                x ^= x >> 16;
                return (int)(x & 0x7FFFFFFFu);
            }
        }

        /// <summary>Deterministic 24-bit fraction in [0, 1) derived from a cluster hash and a salt.</summary>
        public static float ClusterHash01(int hash, int salt)
        {
            unchecked
            {
                uint x = (uint)hash ^ ((uint)salt * 0x9E3779B9u);
                x ^= x >> 16;
                x *= 0x7FEB352Du;
                x ^= x >> 15;
                x *= 0x846CA68Bu;
                x ^= x >> 16;
                return (x & 0x00FFFFFFu) / 16777216f;
            }
        }

        /// <summary>Venue for a cluster hash: ClusterVenueSpur or ClusterVenueHardware (~50/50).</summary>
        public static int ClusterVenueFor(int hash)
        {
            return ClusterHash01(hash, 1) < 0.5f ? ClusterVenueSpur : ClusterVenueHardware;
        }

        /// <summary>Cluster slot 0..ClusterSpotCount-1 for a hash at a venue.</summary>
        public static int ClusterSlotFor(int hash, int venue)
        {
            float f = ClusterHash01(hash, 11 + venue * 3);
            int slot = (int)(f * ClusterSpotCount);
            if (slot < 0) slot = 0;
            if (slot >= ClusterSpotCount) slot = ClusterSpotCount - 1;
            return slot;
        }

        /// <summary>Dwell time in [ClusterDwellMin, ClusterDwellMax] seconds (8..20 s).</summary>
        public static float ClusterDwellSeconds(int hash)
        {
            float v = ClusterDwellMin + ClusterHash01(hash, 2) * (ClusterDwellMax - ClusterDwellMin);
            return v > ClusterDwellMax ? ClusterDwellMax : v;
        }

        /// <summary>Talk gesture interval in [ClusterTalkIntervalMin, ClusterTalkIntervalMax] seconds (3..5 s), staggered per talk index.</summary>
        public static float ClusterTalkInterval(int hash, int talkIndex)
        {
            float f = ClusterHash01(hash, 31 + talkIndex * 7);
            float v = ClusterTalkIntervalMin + f * (ClusterTalkIntervalMax - ClusterTalkIntervalMin);
            return v > ClusterTalkIntervalMax ? ClusterTalkIntervalMax : v;
        }

        /// <summary>Seconds before the first talk gesture at the cluster spot (0.8..2.4 s).</summary>
        public static float ClusterTalkLeadSeconds(int hash)
        {
            return ClusterTalkLeadMin + ClusterHash01(hash, 3) * (ClusterTalkLeadMax - ClusterTalkLeadMin);
        }

        /// <summary>
        /// Anchor-relative cluster spot for venue + slot. Returns false (x = z = anchor) for an
        /// unknown venue or slot. The caller passes the venue anchor's world (x, z):
        /// Spur_RustySpurDoor for the Spur, the Hardware door-leaf midpoint for the Hardware store.
        /// </summary>
        public static bool ClusterSpot(int venue, int slot, float anchorX, float anchorZ, out float x, out float z)
        {
            float dx, dz;
            if (venue == ClusterVenueSpur && slot >= 0 && slot < SpurSpotDx.Length)
            {
                dx = SpurSpotDx[slot];
                dz = SpurSpotDz[slot];
            }
            else if (venue == ClusterVenueHardware && slot >= 0 && slot < HardwareSpotDx.Length)
            {
                dx = HardwareSpotDx[slot];
                dz = HardwareSpotDz[slot];
            }
            else
            {
                x = anchorX;
                z = anchorZ;
                return false;
            }
            x = anchorX + dx;
            z = anchorZ + dz;
            return true;
        }

        /// <summary>World point a clustered customer faces when no peer is nearby: the venue door.</summary>
        public static void ClusterFacingPoint(int venue, float anchorX, float anchorZ, out float fx, out float fz)
        {
            if (venue == ClusterVenueSpur)
            {
                fx = anchorX;
                fz = anchorZ + SpurDoorOffsetZ;
                return;
            }
            fx = anchorX;
            fz = anchorZ;
        }

        /// <summary>Yaw (degrees, atan2(dx, dz) convention) to face from one spot to a facing point.</summary>
        public static float ClusterFacingYaw(float fromX, float fromZ, float faceX, float faceZ)
        {
            double dx = (double)faceX - fromX;
            double dz = (double)faceZ - fromZ;
            if (Math.Abs(dx) < 1e-9 && Math.Abs(dz) < 1e-9) return 0f;
            double yaw = Math.Atan2(dx, dz) * 180.0 / Math.PI;
            yaw %= 360.0;
            if (yaw <= -180.0) yaw += 360.0;
            else if (yaw > 180.0) yaw -= 360.0;
            return (float)yaw;
        }

        /// <summary>Planar distance between two spots (metres); used for the peer test (ClusterPeerRange).</summary>
        public static float PlanarDistance(float ax, float az, float bx, float bz)
        {
            double dx = (double)ax - bx;
            double dz = (double)az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        // ------------------------------------------------------------------ pedestrian cadence (time of day)

        /// <summary>Time-of-day phase used when neither a lighting rig nor a game clock is available (0.30 = morning / day reference).</summary>
        public const float PedestrianPhaseFallback = 0.30f;
        /// <summary>Neutral density: interval == base idle interval, cluster cap == maxIdleClusters (also the NaN / Infinity answer).</summary>
        public const float PedestrianReferenceDensity = 1f;
        /// <summary>Lowest density the curve can reach (deep night); kept above 0 so the interval stays finite.</summary>
        public const float PedestrianMinDensity = 0.20f;
        /// <summary>Highest density the curve can reach (peak day / dusk); bounded.</summary>
        public const float PedestrianMaxDensity = 2.20f;
        /// <summary>Density at or above which one extra idle cluster is allowed on top of maxIdleClusters.</summary>
        public const float PeakClusterDensityThreshold = 1.75f;
        /// <summary>Extra idle clusters allowed at peak density (cap = maxIdleClusters + PeakClusterBonus).</summary>
        public const int PeakClusterBonus = 1;
        /// <summary>Hard upper bound on the peak bonus (never more than one extra cluster).</summary>
        public const int PeakClusterBonusMax = 1;

        // Cyclic keyframes (phase01, density). Smoothstep between neighbours -> zero slope at every
        // keyframe, so the curve is C1 across midnight (the 1.00 keyframe repeats the 0.00 one).
        //   0.00 midnight 0.80 | 0.10 early morning 0.45 | 0.28 day/dusk 2.00 | 0.42 peak 2.10 |
        //   0.55 end of the busy stretch 1.90 | 0.64 afternoon 1.15 | 0.70 evening 0.35 |
        //   0.80 night 0.25 | 0.88 deep night 0.22 | 0.95 0.32 | 1.00 == 0.00 0.80.
        private static readonly float[] CadencePhase = { 0.00f, 0.10f, 0.28f, 0.42f, 0.55f, 0.64f, 0.70f, 0.80f, 0.88f, 0.95f, 1.00f };
        private static readonly float[] CadenceDensity = { 0.80f, 0.45f, 2.00f, 2.10f, 1.90f, 1.15f, 0.35f, 0.25f, 0.22f, 0.32f, 0.80f };

        /// <summary>
        /// Pedestrian / crowd density multiplier for a normalized time of day, bounded to
        /// [PedestrianMinDensity, PedestrianMaxDensity] (0.20..2.20). Smooth cyclic keyframe
        /// curve: busy 1.9..2.1x over phase 0.28..0.55 (day / dusk reference), moderate
        /// afternoon (~1.15x at 0.64), quiet 0.22..0.35x over 0.70..0.95 (evening / late
        /// night), wrapping continuously through midnight. Deterministic, no allocations.
        /// NaN / Infinity -> PedestrianReferenceDensity (1.0).
        /// </summary>
        public static float PedestrianDensity(float phase01)
        {
            if (float.IsNaN(phase01) || float.IsInfinity(phase01)) return PedestrianReferenceDensity;
            float p = Wrap01(phase01);
            int last = CadencePhase.Length - 1;
            for (int i = 0; i < last; i++)
            {
                float a = CadencePhase[i];
                float b = CadencePhase[i + 1];
                if (p < a || p > b) continue;
                float span = b - a;
                float t = span > 0f ? (p - a) / span : 0f;
                float d = CadenceDensity[i] + (CadenceDensity[i + 1] - CadenceDensity[i]) * Smooth01(t);
                return ClampDensity(d);
            }
            return ClampDensity(CadenceDensity[0]);
        }

        /// <summary>Alias of <see cref="PedestrianDensity"/>: the crowd cadence multiplier at a time of day.</summary>
        public static float PedestrianCadence(float phase01)
        {
            return PedestrianDensity(phase01);
        }

        /// <summary>
        /// Effective ambient idle-cluster spawn interval (seconds): baseInterval / PedestrianDensity
        /// (shorter at busy day / dusk, longer late at night), bounded by the density clamp to
        /// [base / PedestrianMaxDensity, base / PedestrianMinDensity] = [base/2.2, 5 * base].
        /// baseInterval &lt;= 0, NaN or Infinity -> 0 (cadence disabled, caller's guard).
        /// </summary>
        public static float IdleSpawnInterval(float phase01, float baseInterval)
        {
            if (float.IsNaN(baseInterval) || float.IsInfinity(baseInterval) || baseInterval <= 0f) return 0f;
            float density = PedestrianDensity(phase01);
            if (density < PedestrianMinDensity) density = PedestrianMinDensity;
            return baseInterval / density;
        }

        /// <summary>
        /// Idle-cluster cap for a time of day: baseMax, plus PeakClusterBonus (1) while
        /// PedestrianDensity(phase01) >= PeakClusterDensityThreshold (1.75) - the peak day / dusk
        /// window. Never more than baseMax + PeakClusterBonusMax; baseMax &lt;= 0 -> 0
        /// (disabled); NaN / Infinity -> baseMax.
        /// </summary>
        public static int MaxIdleClustersFor(float phase01, int baseMax = 2)
        {
            if (baseMax <= 0) return 0;
            if (float.IsNaN(phase01) || float.IsInfinity(phase01)) return baseMax;
            int bonus = PedestrianDensity(phase01) >= PeakClusterDensityThreshold ? PeakClusterBonus : 0;
            if (bonus > PeakClusterBonusMax) bonus = PeakClusterBonusMax;
            if (bonus < 0) bonus = 0;
            return baseMax + bonus;
        }

        private static float ClampDensity(float d)
        {
            if (float.IsNaN(d) || d < PedestrianMinDensity) return PedestrianMinDensity;
            if (d > PedestrianMaxDensity) return PedestrianMaxDensity;
            return d;
        }

        // ------------------------------------------------------------------ customer reaction beat

        /// <summary>Gesture kind played once when a wild effect lands (CharacterWalkAnimator "react": 0.5 s flinch).</summary>
        public const string ReactGestureKind = "react";

        /// <summary>True for the three wild starting-effect ids: big_head, neon_glow, hoppy (trimmed, case-insensitive).</summary>
        public static bool IsWildEffect(string effectId)
        {
            if (string.IsNullOrEmpty(effectId)) return false;
            string id = effectId.Trim();
            if (id.Length == 0) return false;
            return string.Equals(id, "big_head", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "neon_glow", StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "hoppy", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when a freshly applied effect should play the body's "react" gesture: a wild effect, once per Apply.</summary>
        public static bool ShouldReactOnEffect(string effectId, bool alreadyReacted)
        {
            return !alreadyReacted && IsWildEffect(effectId);
        }

        // ------------------------------------------------------------------ cop strobe emphasis

        /// <summary>Strobe scale while patrolling / holding a stop with no warrant out (baseline).</summary>
        public const float CopStrobePatrolScale = 1f;
        /// <summary>Strobe scale while the player is wanted / under investigation (emphasised).</summary>
        public const float CopStrobeWantedScale = 1.35f;

        /// <summary>Strobe attach scale: CopStrobeWantedScale (1.35) when wanted, else CopStrobePatrolScale (1.0).</summary>
        public static float StrobeScaleFor(bool wanted)
        {
            return wanted ? CopStrobeWantedScale : CopStrobePatrolScale;
        }

        // ------------------------------------------------------------------ bar toast beat (AAA Wave 5)

        /// <summary>Evening social window start (phase): the venue front starts gathering just before dusk onset (0.70).</summary>
        public const float BarSocialStartPhase = 0.68f;
        /// <summary>Evening social window end (phase): the toast beat winds down before deep night (~0.92, late evening).</summary>
        public const float BarSocialEndPhase = 0.92f;
        /// <summary>Minimum dwelling clustered patrons near a venue before a toast beat fires (one raises, at least one answers).</summary>
        public const int BarToastMinPatrons = 2;
        /// <summary>Shortest / longest gap between two toast beats at one venue (the per-venue cooldown, seconds).</summary>
        public const float BarToastIntervalMin = 10f;
        public const float BarToastIntervalMax = 18f;
        /// <summary>Width of the beat's pulse window (seconds); a frame-rate Tick always lands inside it once per beat.</summary>
        public const float BarToastPulseSec = 0.75f;
        /// <summary>Delay (seconds) before the clustered neighbours answer the lead patron's raised glass.</summary>
        public const float BarToastReplyDelay = 0.35f;
        /// <summary>Planar range (m) from a venue anchor within which a dwelling clustered patron counts as "at the venue".</summary>
        public const float BarToastPatronRange = 5.5f;
        /// <summary>Lead gesture: "sale" = arm raise ~58 deg, 0.9 s one-shot (reads as raising a glass).</summary>
        public const string BarToastLeadGestureKind = "sale";
        /// <summary>Neighbour reply gesture: "acknowledge" = 0.55 s nod + head tilt (reads as cheering / toasting back).</summary>
        public const string BarToastReplyGestureKind = "acknowledge";

        /// <summary>
        /// True during the evening bar social window: phase in [BarSocialStartPhase .. BarSocialEndPhase]
        /// = [0.68 .. 0.92] (gathering as the lamps come on at 0.70, through late evening before
        /// deep night). NaN / Infinity -> false.
        /// </summary>
        public static bool IsBarSocialHour(float phase01)
        {
            if (float.IsNaN(phase01) || float.IsInfinity(phase01)) return false;
            float p = Wrap01(phase01);
            return p >= BarSocialStartPhase && p <= BarSocialEndPhase;
        }

        /// <summary>
        /// Deterministic per-venue toast period / cooldown (seconds) in [BarToastIntervalMin,
        /// BarToastIntervalMax] = [10, 18]. Same venue index -> same value every run.
        /// </summary>
        public static float NextBarToastDelay(int venueIndex)
        {
            float f = ClusterHash01(ClusterHash(venueIndex * 131 + 17), 71);
            float d = BarToastIntervalMin + f * (BarToastIntervalMax - BarToastIntervalMin);
            if (d < BarToastIntervalMin) d = BarToastIntervalMin;
            if (d > BarToastIntervalMax) d = BarToastIntervalMax;
            return d;
        }

        /// <summary>Deterministic phase offset in [0, NextBarToastDelay(venueIndex)) that staggers the venue beats against each other.</summary>
        public static float BarToastOffset(int venueIndex)
        {
            float f = ClusterHash01(ClusterHash(venueIndex * 131 + 17), 73);
            return f * NextBarToastDelay(venueIndex);
        }

        /// <summary>
        /// Venue beat number at scene time <paramref name="time"/>: floor((time + offset) / period).
        /// Monotonic in time; -1 for negative / NaN / Infinity time.
        /// </summary>
        public static int BarToastBeat(int venueIndex, float time)
        {
            if (float.IsNaN(time) || float.IsInfinity(time) || time < 0f) return -1;
            float period = NextBarToastDelay(venueIndex);
            if (!(period > 0f)) return -1;
            double beat = Math.Floor(((double)time + BarToastOffset(venueIndex)) / period);
            if (beat > int.MaxValue) return int.MaxValue;
            if (beat < 0.0) return -1;
            return (int)beat;
        }

        /// <summary>
        /// Deterministic toast cadence for venue <paramref name="venueIndex"/> at scene time
        /// <paramref name="time"/> and time-of-day <paramref name="phase01"/>: true only during
        /// IsBarSocialHour and within the first BarToastPulseSec (0.75 s) of a venue beat whose
        /// period is NextBarToastDelay(venueIndex) (10..18 s). Callers latch the beat number
        /// (BarToastBeat) so one pulse fires at most one toast. NaN / Infinity / negative time -> false.
        /// </summary>
        public static bool BarToastCadence(int venueIndex, float time, float phase01)
        {
            if (!IsBarSocialHour(phase01)) return false;
            int beat = BarToastBeat(venueIndex, time);
            if (beat < 0) return false;
            float period = NextBarToastDelay(venueIndex);
            double local = ((double)time + BarToastOffset(venueIndex)) - beat * (double)period;
            return local >= 0.0 && local < BarToastPulseSec;
        }

        /// <summary>
        /// Gate for a toast beat: at least BarToastMinPatrons (2) dwelling clustered patrons at the
        /// venue, inside the social hour, and no dialogue / reaction / gesture currently playing.
        /// </summary>
        public static bool ShouldBarToast(int clusteredPatrons, float phase01, bool busy)
        {
            if (busy) return false;
            if (clusteredPatrons < BarToastMinPatrons) return false;
            return IsBarSocialHour(phase01);
        }

        // ------------------------------------------------------------------ wanted cop scan (AAA Wave 5)

        /// <summary>Slowest / widest yaw sweep of the wanted intersection scan (degrees either side of the pause facing).</summary>
        public const float CopScanAmplitudeMinDeg = 35f;
        public const float CopScanAmplitudeMaxDeg = 50f;
        /// <summary>Shortest / longest scan pause at a waypoint (seconds).</summary>
        public const float CopScanDurationMin = 1.2f;
        public const float CopScanDurationMax = 2.0f;
        /// <summary>Shortest / longest gap between scan pauses while wanted (seconds, per scan index).</summary>
        public const float CopScanIntervalMin = 6f;
        public const float CopScanIntervalMax = 10f;
        /// <summary>Player distance (m) within which a patrolling cop yields out of the scan immediately.</summary>
        public const float CopScanPlayerClearance = 3f;

        /// <summary>Deterministic cooldown before scan number <paramref name="scanIndex"/> (6..10 s, per cop scan sequence).</summary>
        public static float CopScanInterval(int scanIndex)
        {
            float f = ClusterHash01(ClusterHash(scanIndex * 53 + 7), 91);
            return Clamp(CopScanIntervalMin + f * (CopScanIntervalMax - CopScanIntervalMin), CopScanIntervalMin, CopScanIntervalMax);
        }

        /// <summary>Deterministic pause length for scan number <paramref name="scanIndex"/> (1.2..2.0 s).</summary>
        public static float CopScanDuration(int scanIndex)
        {
            float f = ClusterHash01(ClusterHash(scanIndex * 53 + 7), 93);
            return Clamp(CopScanDurationMin + f * (CopScanDurationMax - CopScanDurationMin), CopScanDurationMin, CopScanDurationMax);
        }

        /// <summary>Deterministic yaw amplitude for scan number <paramref name="scanIndex"/> (35..50 deg).</summary>
        public static float CopScanAmplitude(int scanIndex)
        {
            float f = ClusterHash01(ClusterHash(scanIndex * 53 + 7), 95);
            return Clamp(CopScanAmplitudeMinDeg + f * (CopScanAmplitudeMaxDeg - CopScanAmplitudeMinDeg), CopScanAmplitudeMinDeg, CopScanAmplitudeMaxDeg);
        }

        /// <summary>
        /// True when a patrolling cop should start scan number <paramref name="scanIndex"/>: the
        /// player is wanted, the cop is in a patrol state (never chase / arrest / leave), and at
        /// least CopScanInterval(scanIndex) (6..10 s) have passed since the last scan.
        /// </summary>
        public static bool ShouldCopScan(bool wanted, bool patrolling, float elapsedSinceLastScan, int scanIndex)
        {
            if (!wanted || !patrolling) return false;
            if (float.IsNaN(elapsedSinceLastScan) || float.IsInfinity(elapsedSinceLastScan)) return false;
            return elapsedSinceLastScan >= CopScanInterval(scanIndex);
        }

        /// <summary>
        /// True while an in-progress scan should keep running: still wanted, pause not over
        /// (elapsed &lt; duration), and the player is farther than the clearance (3 m) - otherwise
        /// the scan yields immediately. NaN duration / elapsed / non-positive duration -> false.
        /// </summary>
        public static bool ShouldContinueCopScan(bool wanted, float playerDistance, float elapsed, float duration, float playerClearance = CopScanPlayerClearance)
        {
            if (!wanted) return false;
            if (float.IsNaN(elapsed) || float.IsNaN(duration) || !(duration > 0f)) return false;
            if (elapsed >= duration) return false;
            if (float.IsNaN(playerDistance)) return true;
            return playerDistance > playerClearance;
        }

        /// <summary>
        /// Additive yaw offset (degrees) of the scan sweep at <paramref name="elapsed"/> seconds into
        /// a scan of <paramref name="duration"/> seconds: amplitude * sin(2*pi*elapsed/duration),
        /// a full slow sweep 0 -> +amplitude (at 1/4) -> 0 (at 1/2) -> -amplitude (at 3/4) -> 0
        /// (at duration). Returns 0 outside (0, duration), for duration &lt;= 0 and for NaN.
        /// </summary>
        public static float CopScanYaw(float elapsed, float duration, float amplitude)
        {
            if (float.IsNaN(elapsed) || float.IsNaN(duration) || float.IsNaN(amplitude)) return 0f;
            if (float.IsInfinity(elapsed) || !(duration > 0f) || elapsed <= 0f || elapsed >= duration) return 0f;
            double u = (double)elapsed / duration;
            return (float)((double)amplitude * Math.Sin(2.0 * Math.PI * u));
        }

        // ------------------------------------------------------------------ landmark clearance (AAA Wave 5)

        /// <summary>Default clearance (m) a pedestrian destination keeps from a static landmark anchor.</summary>
        public const float LandmarkClearanceRadius = 1.2f;

        /// <summary>
        /// Pushes point (x, z) radially out to <paramref name="radius"/> from one static landmark
        /// (landmarkX, landmarkZ) when it lies inside that radius. Returns true when it moved
        /// (outX / outZ = pushed point); false leaves (outX, outZ) = (x, z) (outside, radius &lt;= 0,
        /// NaN or Infinity). Coincident with the landmark: deterministic push toward +Z.
        /// </summary>
        public static bool AvoidLandmarkPoint(float x, float z, float landmarkX, float landmarkZ, float radius, out float outX, out float outZ)
        {
            outX = x;
            outZ = z;
            if (float.IsNaN(x) || float.IsNaN(z) || float.IsNaN(landmarkX) || float.IsNaN(landmarkZ)) return false;
            if (float.IsInfinity(x) || float.IsInfinity(z) || float.IsInfinity(landmarkX) || float.IsInfinity(landmarkZ)) return false;
            if (!(radius > 0f) || float.IsInfinity(radius)) return false;
            double dx = (double)x - landmarkX;
            double dz = (double)z - landmarkZ;
            double d = Math.Sqrt(dx * dx + dz * dz);
            if (d >= radius) return false;
            if (d < 1e-4)
            {
                outX = landmarkX;
                outZ = landmarkZ + radius;
                return true;
            }
            double s = radius / d;
            outX = (float)(landmarkX + dx * s);
            outZ = (float)(landmarkZ + dz * s);
            return true;
        }

        /// <summary>
        /// Clears a candidate point against a list of static landmark anchors (parallel arrays of
        /// landmark X / Z, first <paramref name="count"/> entries; null or empty -> unchanged).
        /// Applies AvoidLandmarkPoint once per landmark in order (deterministic; no allocations).
        /// Returns true when any landmark moved the point.
        /// </summary>
        public static bool ClearLandmarks(float x, float z, float[] landmarkXs, float[] landmarkZs, int count, float radius, out float outX, out float outZ)
        {
            outX = x;
            outZ = z;
            if (landmarkXs == null || landmarkZs == null) return false;
            if (!(radius > 0f) || float.IsInfinity(radius)) return false;
            int n = count;
            if (n > landmarkXs.Length) n = landmarkXs.Length;
            if (n > landmarkZs.Length) n = landmarkZs.Length;
            if (n <= 0) return false;
            bool moved = false;
            float cx = x;
            float cz = z;
            for (int i = 0; i < n; i++)
            {
                float nx, nz;
                if (!AvoidLandmarkPoint(cx, cz, landmarkXs[i], landmarkZs[i], radius, out nx, out nz)) continue;
                cx = nx;
                cz = nz;
                moved = true;
            }
            outX = cx;
            outZ = cz;
            return moved;
        }

        private static float Clamp(float v, float min, float max)
        {
            if (float.IsNaN(v)) return min;
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
