using System;
using System.Collections.Generic;
using System.Reflection;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// AAA Wave 3 ambient-town pass (offline: pure AmbientTownRules + AmbientTownAtmosphere with
    /// UnityEngine stubbed + source guards for CityRuntimeBinder / CopBrain / CustomerBrain /
    /// CustomerSpawner hooks). No Unity Editor ran; visual look and in-scene coordinates are
    /// covered only by the source guards + scene-YAML-derived anchor values in the rule tests.
    /// </summary>
    public static partial class Tests
    {
        public static IEnumerable<KeyValuePair<string, Action>> AmbientTownTests()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            l.Add(T("AmbientTown_Traffic_Constants_And_Loop_Wrap", AmbientTown_Traffic_Constants_And_Loop_Wrap));
            l.Add(T("AmbientTown_DuskGate_And_HeadlightIntensity_Table", AmbientTown_DuskGate_And_HeadlightIntensity_Table));
            l.Add(T("AmbientTown_ParkedSpots_NearVenues_OnRoad", AmbientTown_ParkedSpots_NearVenues_OnRoad));
            l.Add(T("AmbientTown_Cluster_Spots_Bounded_ClearOfDoorways_BothScenes", AmbientTown_Cluster_Spots_Bounded_ClearOfDoorways_BothScenes));
            l.Add(T("AmbientTown_Cluster_HashRules_Deterministic_And_Ranges", AmbientTown_Cluster_HashRules_Deterministic_And_Ranges));
            l.Add(T("AmbientTownAtmosphere_Build_Structure_NoCollidersOrLights", AmbientTownAtmosphere_Build_Structure_NoCollidersOrLights));
            l.Add(T("AmbientTownAtmosphere_DuskFade_TrafficVisibility_And_Tick", AmbientTownAtmosphere_DuskFade_TrafficVisibility_And_Tick));
            l.Add(T("AmbientTownAtmosphere_NullSafe_Fallbacks_And_Teardown", AmbientTownAtmosphere_NullSafe_Fallbacks_And_Teardown));
            l.Add(T("AmbientTown_SourceGuards_Atmosphere_NoAlloc_NoColliders_NoLights", AmbientTown_SourceGuards_Atmosphere_NoAlloc_NoColliders_NoLights));
            l.Add(T("AmbientTown_SourceGuards_CityRuntimeBinder_LampDust", AmbientTown_SourceGuards_CityRuntimeBinder_LampDust));
            l.Add(T("AmbientTown_Binder_LateRun_WithinBudget_AttachesOnTick", AmbientTown_Binder_LateRun_WithinBudget_AttachesOnTick));
            l.Add(T("AmbientTown_Binder_LateNewGame_AfterBudget_EventPath_StillAttaches_NoDuplicates", AmbientTown_Binder_LateNewGame_AfterBudget_EventPath_StillAttaches_NoDuplicates));
            l.Add(T("AmbientTown_SourceGuards_CustomerClustering_Hook", AmbientTown_SourceGuards_CustomerClustering_Hook));
            l.Add(T("AmbientTownRules_Source_Pure_BCL", AmbientTownRules_Source_Pure_BCL));
            l.Add(T("AmbientTown_PedestrianCadence_Curve_Bands_Wrap_NaN", AmbientTown_PedestrianCadence_Curve_Bands_Wrap_NaN));
            l.Add(T("AmbientTown_Wave4_Rules_StrobeAndReact", AmbientTown_Wave4_Rules_StrobeAndReact));
            l.Add(T("AmbientTown_SourceGuards_PedestrianCadence_Spawner", AmbientTown_SourceGuards_PedestrianCadence_Spawner));
            l.Add(T("AmbientTown_SourceGuards_CopStrobe_Emphasis", AmbientTown_SourceGuards_CopStrobe_Emphasis));
            l.Add(T("AmbientTown_Wave5_BarToast_Rules", AmbientTown_Wave5_BarToast_Rules));
            l.Add(T("AmbientTown_Wave5_CopScan_Rules", AmbientTown_Wave5_CopScan_Rules));
            l.Add(T("AmbientTown_Wave5_LandmarkAvoidance_Rules", AmbientTown_Wave5_LandmarkAvoidance_Rules));
            l.Add(T("AmbientTown_SourceGuards_Wave5_BarToast", AmbientTown_SourceGuards_Wave5_BarToast));
            l.Add(T("AmbientTown_SourceGuards_Wave5_CopScan", AmbientTown_SourceGuards_Wave5_CopScan));
            return l;
        }

        // ------------------------------------------------------------------ fixture

        private static void AmbientFixtureReset()
        {
            VfxFixtureReset();
            Shader.Clear();
            UnityEngine.Debug.Clear();
        }

        private static void AmbientFixtureTeardown()
        {
            Shader.Clear();
            VfxFixtureTeardown();
        }

        private static float CountOccurrencesIn(string text, string needle)
        {
            int n = 0, i = 0;
            while ((i = text.IndexOf(needle, i, StringComparison.Ordinal)) >= 0) { n++; i += needle.Length; }
            return n;
        }

        /// <summary>Body of the method that starts at <paramref name="signature"/> up to its matching closing brace.</summary>
        private static string MethodBody(string source, string signature)
        {
            int start = source.IndexOf(signature, StringComparison.Ordinal);
            if (start < 0) return "";
            int open = source.IndexOf('{', start);
            if (open < 0) return "";
            int depth = 0;
            for (int i = open; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}')
                {
                    depth--;
                    if (depth == 0) return source.Substring(open, i - open + 1);
                }
            }
            return "";
        }

        // ------------------------------------------------------------------ 1. traffic rules

        private static void AmbientTown_Traffic_Constants_And_Loop_Wrap()
        {
            Check.Equal(2, AmbientTownRules.TrafficCount, "two distant traffic silhouettes");
            float span = AmbientTownRules.TrafficSpanEndX - AmbientTownRules.TrafficSpanStartX;
            Check.Near(240f, span, 1e-4f, "highway span 240 m (-60..180, 60 m past each block end)");
            Check.True(AmbientTownRules.TrafficSpanStartX <= -1f && AmbientTownRules.TrafficSpanEndX >= 121f, "span starts before x=0 and ends after x=120");

            for (int i = 0; i < AmbientTownRules.TrafficCount; i++)
            {
                float speed = AmbientTownRules.TrafficSpeed(i);
                float period = AmbientTownRules.TrafficPeriod(i);
                Check.True(speed >= AmbientTownRules.TrafficMinSpeed && speed <= AmbientTownRules.TrafficMaxSpeed, "speed " + i + " in 8..12 m/s: " + speed);
                Check.True(period >= AmbientTownRules.TrafficMinPeriod && period <= AmbientTownRules.TrafficMaxPeriod, "period " + i + " in 18..35 s: " + period);
                Check.Near(span / speed, period, 1e-3f, "period = span / speed");
                float laneZ = AmbientTownRules.TrafficLaneZ(i);
                Check.True(laneZ > 24f && laneZ < 36f, "lane z " + i + " inside Main Street road band 24..36: " + laneZ);
                Check.True(laneZ < 30f || laneZ > 30f, "lane is not on the centre line");
                Check.True(AmbientTownRules.TrafficY > 0.02f && AmbientTownRules.TrafficY < 0.2f, "traffic rides just above the road surface (y ~ 0.03)");

                for (int k = 0; k < 40; k++)
                {
                    float t = k * 1.37f;
                    float u = AmbientTownRules.TrafficOffset(t, i);
                    Check.True(u >= 0f && u < 1f, "TrafficOffset in [0,1): " + u);
                    Check.Near(u, AmbientTownRules.TrafficOffset(t + period, i), 1e-4f, "TrafficOffset wraps at the period (" + i + ", t=" + t + ")");
                }
                // 3 full periods wrap exactly (within float epsilon)
                Check.Near(AmbientTownRules.TrafficOffset(2f, i), AmbientTownRules.TrafficOffset(2f + period * 3f, i), 1e-3f, "offset after 3 periods matches");
                // monotonic X within one loop, opposite direction for index 1
                float x0 = AmbientTownRules.TrafficX(0f, i);
                float x1 = AmbientTownRules.TrafficX(period * 0.25f, i);
                float x2 = AmbientTownRules.TrafficX(period * 0.5f, i);
                if (i == 0)
                {
                    Check.True(x1 > x0 && x2 > x1, "index 0 drives east (+X): " + x0 + " < " + x1 + " < " + x2);
                }
                else
                {
                    Check.True(x1 < x0 && x2 < x1, "index 1 drives west (-X): " + x0 + " > " + x1 + " > " + x2);
                }
                Check.True(AmbientTownRules.TrafficX(0f, i) >= AmbientTownRules.TrafficSpanStartX - 1e-3f && AmbientTownRules.TrafficX(0f, i) <= AmbientTownRules.TrafficSpanEndX + 1e-3f, "TrafficX inside the span");
            }
            Check.Equal(1f, AmbientTownRules.TrafficDirection(0), "index 0 direction +1");
            Check.Equal(-1f, AmbientTownRules.TrafficDirection(1), "index 1 direction -1");
            Check.Equal(90f, AmbientTownRules.TrafficYaw(0), "index 0 faces +X (yaw 90)");
            Check.Equal(270f, AmbientTownRules.TrafficYaw(1), "index 1 faces -X (yaw 270)");
            Check.True(AmbientTownRules.TrafficLaneZ(0) != AmbientTownRules.TrafficLaneZ(1), "the two silhouettes use opposite lanes");
            Check.True(Math.Abs(AmbientTownRules.TrafficStagger(0) - AmbientTownRules.TrafficStagger(1)) > 1f, "index 1 is staggered against index 0");
            Check.True(Math.Abs(AmbientTownRules.TrafficOffset(0f, 0) - AmbientTownRules.TrafficOffset(0f, 1)) > 0.05f, "staggered offsets at t=0");
            Check.Equal(0f, AmbientTownRules.TrafficOffset(float.NaN, 0), "NaN time -> offset 0");
            Check.Equal(0f, AmbientTownRules.TrafficOffset(float.PositiveInfinity, 1), "Infinity time -> offset 0");
            // the 2010 sample: offset 0 -> start of span, index 1 -> end of span
            Check.Near(AmbientTownRules.TrafficSpanStartX, AmbientTownRules.TrafficX(-AmbientTownRules.TrafficStagger(0), 0), 1e-3f, "index 0 starts at the west end");
            Check.Near(AmbientTownRules.TrafficSpanEndX, AmbientTownRules.TrafficX(-AmbientTownRules.TrafficStagger(1), 1), 1e-3f, "index 1 starts at the east end");
        }

        // ------------------------------------------------------------------ 2. dusk / headlights

        private static void AmbientTown_DuskGate_And_HeadlightIntensity_Table()
        {
            // day window: no dusk, no headlights
            float[] day = { 0.30f, 0.40f, 0.55f, 0.60f, 0.70f };
            for (int i = 0; i < day.Length; i++)
            {
                Check.False(AmbientTownRules.IsDusk(day[i]), "day phase not dusk: " + day[i]);
                Check.Equal(0f, AmbientTownRules.HeadlightIntensity(day[i]), "day headlights off: " + day[i]);
            }
            // dusk / night window
            float[] dusk = { 0.0f, 0.10f, 0.20f, 0.25f, 0.29f, 0.71f, 0.75f, 0.85f, 0.90f, 0.99f };
            for (int i = 0; i < dusk.Length; i++) Check.True(AmbientTownRules.IsDusk(dusk[i]), "dusk/night phase: " + dusk[i]);
            // night full
            float[] night = { 0f, 0.05f, 0.12f, 0.20f, 0.80f, 0.88f, 0.95f, 0.999f };
            for (int i = 0; i < night.Length; i++) Check.Near(1f, AmbientTownRules.HeadlightIntensity(night[i]), 1e-4f, "full headlights at night: " + night[i]);
            // evening ramp 0.70 -> 0.80 smooth
            Check.Near(0f, AmbientTownRules.HeadlightIntensity(0.70f), 1e-5f, "evening ramp starts at 0");
            Check.Near(0.5f, AmbientTownRules.HeadlightIntensity(0.75f), 1e-4f, "evening ramp midpoint 0.5");
            Check.Near(1f, AmbientTownRules.HeadlightIntensity(0.80f), 1e-5f, "evening ramp ends at 1");
            float prev = 0f;
            for (int k = 1; k <= 20; k++)
            {
                float v = AmbientTownRules.HeadlightIntensity(0.70f + 0.10f * k / 20f);
                Check.True(v >= prev - 1e-5f, "evening ramp monotonic");
                prev = v;
            }
            // morning ramp 0.20 -> 0.30 smooth down
            Check.Near(1f, AmbientTownRules.HeadlightIntensity(0.20f), 1e-5f, "morning ramp starts at 1");
            Check.Near(0.5f, AmbientTownRules.HeadlightIntensity(0.25f), 1e-4f, "morning ramp midpoint 0.5");
            Check.Near(0f, AmbientTownRules.HeadlightIntensity(0.30f), 1e-5f, "morning ramp ends at 0");
            prev = 1f;
            for (int k = 1; k <= 20; k++)
            {
                float v = AmbientTownRules.HeadlightIntensity(0.20f + 0.10f * k / 20f);
                Check.True(v <= prev + 1e-5f, "morning ramp monotonic down");
                prev = v;
            }
            // wrapping + invalid input
            Check.Near(AmbientTownRules.HeadlightIntensity(0.95f), AmbientTownRules.HeadlightIntensity(-0.05f), 1e-4f, "negative phase wraps");
            Check.Near(AmbientTownRules.HeadlightIntensity(0.25f), AmbientTownRules.HeadlightIntensity(1.25f), 1e-4f, "phase > 1 wraps");
            Check.Equal(0f, AmbientTownRules.HeadlightIntensity(float.NaN), "NaN -> 0 headlights");
            Check.Equal(0f, AmbientTownRules.HeadlightIntensity(float.PositiveInfinity), "Infinity -> 0 headlights");
            Check.False(AmbientTownRules.IsDusk(float.NaN), "NaN phase is not dusk");
            Check.Near(0.75f, AmbientTownRules.Wrap01(-0.25f), 1e-5f, "Wrap01(-0.25) is 0.75");
            Check.Near(0.75f, AmbientTownRules.Wrap01(1.75f), 1e-5f, "Wrap01(1.75) = 0.75");
            Check.Equal(0f, AmbientTownRules.Wrap01(float.NaN), "Wrap01(NaN) = 0");
        }

        // ------------------------------------------------------------------ 3. parked spots

        private static void AmbientTown_ParkedSpots_NearVenues_OnRoad()
        {
            Check.True(AmbientTownRules.ParkedCount >= 2 && AmbientTownRules.ParkedCount <= 4, "2..4 parked vehicles");
            Check.True(AmbientTownRules.ParkedY > 0.02f && AmbientTownRules.ParkedY < 0.1f, "parked y ~ road surface (0.03)");
            Check.Equal(90f, AmbientTownRules.ParkedYaw, "parked vehicles face east along the south kerb");
            Check.True(AmbientTownRules.ParkedZ > 24.15f && AmbientTownRules.ParkedZ < 25.9f, "parked lane sits on the road beside the south kerb (24..26)");
            bool spurCovered = false, hardwareCovered = false;
            for (int i = 0; i < AmbientTownRules.ParkedCount; i++)
            {
                float x = AmbientTownRules.ParkedX(i);
                Check.True(x > 2f && x < 118f, "parked x " + i + " inside the block road (0..120): " + x);
                float dSpur = Math.Abs(x - 27.15f);
                float dHardware = Math.Abs(x - 46.0f);
                Check.True(dSpur <= 6f || dHardware <= 6f, "parked vehicle " + i + " at x=" + x + " near the Spur or Hardware frontage");
                if (dSpur <= 6f) spurCovered = true;
                if (dHardware <= 6f) hardwareCovered = true;
                for (int k = 0; k < i; k++)
                {
                    Check.True(Math.Abs(x - AmbientTownRules.ParkedX(k)) >= 4.4f, "parked vehicles " + k + " and " + i + " do not overlap (4.2 m bodies)");
                }
            }
            Check.True(spurCovered, "at least one parked vehicle in front of the Rusty Spur");
            Check.True(hardwareCovered, "at least one parked vehicle in front of the Hardware store");
            // cars in the parking lane must not sit in the moving traffic lanes
            for (int i = 0; i < AmbientTownRules.TrafficCount; i++)
            {
                float lane = AmbientTownRules.TrafficLaneZ(i);
                Check.True(Math.Abs(lane - AmbientTownRules.ParkedZ) > 1.9f, "traffic lane " + i + " clears the parked lane (car half-widths 0.89 + 0.89)");
            }
        }

        // ------------------------------------------------------------------ 4. cluster spots

        private static void AmbientTown_Cluster_Spots_Bounded_ClearOfDoorways_BothScenes()
        {
            Check.Equal(2, AmbientTownRules.ClusterVenueCount, "two cluster venues");
            Check.Equal(3, AmbientTownRules.ClusterSpotCount, "three spots per venue");

            // Anchor world coords read from City_Ashford.unity / City_B.unity (Spur_RustySpurDoor + Hardware_DoorLeaf_L/R midpoint).
            // Authored (pre-rework) coordinates: in the reworked Ashford runtime BaseTownRework relocates these anchors by
            // row_a -25/+3.0 (and the Hardware front door to x 19.75..22.25, z 25.0); the cluster offsets are anchor-relative,
            // so the same dx/dz clearances hold there. City_B keeps the authored block.
            float[][] scenes =
            {
                new[] { 0f, 27.2f, 23.1f, 0f, 46.0f, 22.03f, 26.6f, 27.7f, 44.75f, 47.25f },   // Ashford
                new[] { 1f, 67.55f, 23.1f, 1f, 50.0f, 22.03f, 67.0f, 68.1f, 48.75f, 51.25f }, // City_B
            };
            for (int s = 0; s < scenes.Length; s++)
            {
                float[] sc = scenes[s];
                float spurAnchorX = sc[1], spurAnchorZ = sc[2], hwAnchorX = sc[4], hwAnchorZ = sc[5];
                float spurDoorX = (sc[6] + sc[7]) * 0.5f, spurMin = sc[6], spurMax = sc[7];
                float hwDoorX = (sc[8] + sc[9]) * 0.5f, hwMin = sc[8], hwMax = sc[9];

                float[] xs = new float[AmbientTownRules.ClusterSpotCount];
                float[] zs = new float[AmbientTownRules.ClusterSpotCount];
                for (int venue = 0; venue < AmbientTownRules.ClusterVenueCount; venue++)
                {
                    float ax = venue == AmbientTownRules.ClusterVenueSpur ? spurAnchorX : hwAnchorX;
                    float az = venue == AmbientTownRules.ClusterVenueSpur ? spurAnchorZ : hwAnchorZ;
                    float doorX = venue == AmbientTownRules.ClusterVenueSpur ? spurDoorX : hwDoorX;
                    float doorMin = venue == AmbientTownRules.ClusterVenueSpur ? spurMin : hwMin;
                    float doorMax = venue == AmbientTownRules.ClusterVenueSpur ? spurMax : hwMax;
                    for (int slot = 0; slot < AmbientTownRules.ClusterSpotCount; slot++)
                    {
                        float x, z;
                        Check.True(AmbientTownRules.ClusterSpot(venue, slot, ax, az, out x, out z), "ClusterSpot resolves venue " + venue + " slot " + slot);
                        xs[slot] = x;
                        zs[slot] = z;
                        Check.True(z >= 22.45f && z <= 23.55f, "scene " + s + " venue " + venue + " slot " + slot + " on the south sidewalk (z 22..24): z=" + z);
                        Check.True(x > 0f && x < 120f, "spot x inside the block");
                        float dCentre = Math.Abs(x - doorX);
                        Check.True(dCentre >= 1.8f && dCentre <= 4.0f, "scene " + s + " venue " + venue + " slot " + slot + " 1.8..4 m from the door centre: " + dCentre);
                        Check.True(x < doorMin - 0.35f || x > doorMax + 0.35f, "scene " + s + " venue " + venue + " slot " + slot + " clear of the doorway lane (x=" + x + ", door " + doorMin + ".." + doorMax + ")");
                        // facing point: Spur faces the door (spur anchor + 1.1 m south), Hardware faces its anchor (the door centre)
                        float fx, fz;
                        AmbientTownRules.ClusterFacingPoint(venue, ax, az, out fx, out fz);
                        if (venue == AmbientTownRules.ClusterVenueSpur)
                        {
                            Check.Near(ax, fx, 1e-4f, "spur cluster faces the door (x)");
                            Check.Near(22.0f, fz, 1e-3f, "spur cluster faces the door (z = anchor z - 1.1)");
                        }
                        else
                        {
                            Check.Near(ax, fx, 1e-4f, "hardware cluster faces the door centre (x)");
                            Check.Near(az, fz, 1e-4f, "hardware cluster faces the door centre (z)");
                        }
                        float yaw = AmbientTownRules.ClusterFacingYaw(x, z, fx, fz);
                        Check.True(yaw > -180f && yaw <= 180f, "facing yaw normalised");
                    }
                    for (int a = 0; a < AmbientTownRules.ClusterSpotCount; a++)
                    {
                        for (int b = a + 1; b < AmbientTownRules.ClusterSpotCount; b++)
                        {
                            float d = AmbientTownRules.PlanarDistance(xs[a], zs[a], xs[b], zs[b]);
                            Check.True(d >= 0.9f, "scene " + s + " venue " + venue + " spots " + a + "/" + b + " are separate standing spots: " + d);
                        }
                    }
                }
            }
            float ox, oz;
            Check.False(AmbientTownRules.ClusterSpot(9, 0, 5f, 6f, out ox, out oz), "unknown venue refused");
            Check.Equal(5f, ox, "unknown venue leaves x at anchor");
            Check.Equal(6f, oz, "unknown venue leaves z at anchor");
            Check.False(AmbientTownRules.ClusterSpot(0, 7, 5f, 6f, out ox, out oz), "unknown slot refused");
            Check.Equal(0.10f, AmbientTownRules.ClusterY, "cluster spots stand on the sidewalk slab top (y 0.10)");
            Check.Near(2.5f, AmbientTownRules.ClusterPeerRange, 1e-4f, "peer range 2.5 m");
        }

        // ------------------------------------------------------------------ 5. cluster hash rules

        private static void AmbientTown_Cluster_HashRules_Deterministic_And_Ranges()
        {
            // determinism
            for (int seq = 0; seq < 12; seq++)
            {
                int h = AmbientTownRules.ClusterHash(seq);
                Check.Equal(h, AmbientTownRules.ClusterHash(seq), "ClusterHash deterministic for seq " + seq);
                Check.True(h >= 0, "ClusterHash is a non-negative 31-bit hash");
                Check.Equal(AmbientTownRules.ClusterDwellSeconds(h), AmbientTownRules.ClusterDwellSeconds(h), "dwell deterministic");
                Check.Equal(AmbientTownRules.ClusterSlotFor(h, 0), AmbientTownRules.ClusterSlotFor(h, 0), "slot deterministic");
                Check.Equal(AmbientTownRules.ClusterVenueFor(h), AmbientTownRules.ClusterVenueFor(h), "venue deterministic");
                Check.Equal(AmbientTownRules.ClusterTalkInterval(h, 2), AmbientTownRules.ClusterTalkInterval(h, 2), "talk interval deterministic");
            }
            bool sawSpur = false, sawHardware = false;
            bool[] slotSeen = new bool[AmbientTownRules.ClusterSpotCount];
            for (int seq = 0; seq < 40; seq++)
            {
                int h = AmbientTownRules.ClusterHash(seq);
                int venue = AmbientTownRules.ClusterVenueFor(h);
                Check.True(venue == AmbientTownRules.ClusterVenueSpur || venue == AmbientTownRules.ClusterVenueHardware, "venue is Spur or Hardware");
                if (venue == AmbientTownRules.ClusterVenueSpur) sawSpur = true; else sawHardware = true;
                int slot = AmbientTownRules.ClusterSlotFor(h, venue);
                Check.True(slot >= 0 && slot < AmbientTownRules.ClusterSpotCount, "slot in 0..2: " + slot);
                slotSeen[slot] = true;
                float dwell = AmbientTownRules.ClusterDwellSeconds(h);
                Check.True(dwell >= 8f && dwell <= 20f, "dwell 8..20 s: " + dwell);
                float lead = AmbientTownRules.ClusterTalkLeadSeconds(h);
                Check.True(lead >= 0.8f && lead <= 2.4f, "talk lead 0.8..2.4 s: " + lead);
                for (int k = 0; k < 4; k++)
                {
                    float iv = AmbientTownRules.ClusterTalkInterval(h, k);
                    Check.True(iv >= 3f && iv <= 5f, "talk interval 3..5 s: " + iv);
                }
            }
            Check.True(sawSpur && sawHardware, "both venues are picked over 40 sequences");
            for (int i = 0; i < slotSeen.Length; i++) Check.True(slotSeen[i], "slot " + i + " is picked over 40 sequences");
            // both venues offered on a fixed hash: ClusterSlotFor accepts the venue argument
            int hh = AmbientTownRules.ClusterHash(7);
            int s0 = AmbientTownRules.ClusterSlotFor(hh, AmbientTownRules.ClusterVenueSpur);
            int s1 = AmbientTownRules.ClusterSlotFor(hh, AmbientTownRules.ClusterVenueHardware);
            Check.True(s0 >= 0 && s0 < 3 && s1 >= 0 && s1 < 3, "slot valid for both venues");
            Check.True(AmbientTownRules.ClusterHash01(hh, 1) >= 0f && AmbientTownRules.ClusterHash01(hh, 1) < 1f, "ClusterHash01 in [0,1)");
            // facing yaw: from the east spot toward the Spur door is south-west (~ -113.5 deg)
            float yaw = AmbientTownRules.ClusterFacingYaw(29.45f, 23.0f, 27.15f, 22.0f);
            float expected = (float)(Math.Atan2(-2.3, -1.0) * 180.0 / Math.PI);
            Check.Near(expected, yaw, 1e-3f, "ClusterFacingYaw uses atan2(dx, dz)");
            // spot 1 (29.45, 23.0) is 2.72 m from spot 0 (25.10, 23.0) at Ashford: within peer range? 4.35 -> not peer
            Check.True(AmbientTownRules.PlanarDistance(29.45f, 23.0f, 25.10f, 23.0f) > AmbientTownRules.ClusterPeerRange, "opposite flank spots are not peers");
            // spot 2 (24.15, 23.30) is 1.0 m from spot 0 -> peers
            Check.True(AmbientTownRules.PlanarDistance(24.15f, 23.30f, 25.10f, 23.0f) <= AmbientTownRules.ClusterPeerRange, "neighbouring spur spots are peers");
            _ = AmbientTownRules.ClusterHash(0x7FFFFFFF);
            _ = AmbientTownRules.ClusterDwellSeconds(int.MinValue);
        }

        // ------------------------------------------------------------------ 6. atmosphere build

        private static void AmbientTownAtmosphere_Build_Structure_NoCollidersOrLights()
        {
            try
            {
                AmbientFixtureReset();
                DayNightLightingRig rig = Attach<DayNightLightingRig>("Lighting_Rig");
                rig.TimeOfDay01 = 0.92f;

                AmbientTownAtmosphere atm = Attach<AmbientTownAtmosphere>("AmbientTownAtmosphere");
                atm.Build();

                Check.True(atm.IsBuilt, "atmosphere built");
                Check.Equal("Underlord/EmissiveGlow", Shader.FindCalls.Count > 0 ? Shader.FindCalls[0] : "", "first shader tried is Underlord/EmissiveGlow");
                Check.True(atm.HeadlightMaterial != null && atm.BodyMaterial != null && atm.WheelMaterial != null, "three runtime materials cached");
                Check.True(ReferenceEquals(atm.BodyMaterial.shader, atm.WheelMaterial.shader), "body and wheel materials share the lit shader");
                Check.Equal(AmbientTownRules.ParkedCount, atm.ParkedCount, "all parked silhouettes built");
                Check.Equal(AmbientTownRules.TrafficCount, atm.TrafficCount, "all traffic silhouettes built");
                Check.Equal(AmbientTownRules.ParkedCount + AmbientTownRules.TrafficCount, atm.transform.childCount, "single root parents every silhouette");
                Check.True(AmbientTownRules.ParkedCount + AmbientTownRules.TrafficCount <= 10, "silhouette roots <= ~10");

                for (int i = 0; i < AmbientTownRules.ParkedCount; i++)
                {
                    Transform root = atm.ParkedVehicle(i);
                    Check.True(root != null, "parked root " + i + " exists");
                    Check.Equal(AmbientTownAtmosphere.ParkedNamePrefix + i, root.gameObject.name, "parked root name");
                    Check.True(root.gameObject.GetComponent<Renderer>() == null, "vehicle root itself has no renderer (children only)");
                    Check.Near(AmbientTownRules.ParkedX(i), root.position.x, 1e-4f, "parked x");
                    Check.Near(AmbientTownRules.ParkedY, root.position.y, 1e-4f, "parked y");
                    Check.Near(AmbientTownRules.ParkedZ, root.position.z, 1e-4f, "parked z");
                    Check.Near(AmbientTownRules.ParkedYaw, root.rotation.euler.y, 1e-3f, "parked yaw");
                    CheckVehicleChildren(root, "parked " + i);
                }
                for (int i = 0; i < AmbientTownRules.TrafficCount; i++)
                {
                    Transform root = atm.TrafficVehicle(i);
                    Check.True(root != null, "traffic root " + i + " exists");
                    Check.Equal(AmbientTownAtmosphere.TrafficNamePrefix + i, root.gameObject.name, "traffic root name");
                    Check.Near(AmbientTownRules.TrafficX(0f, i), root.position.x, 1e-3f, "traffic initial x = TrafficX(0, i)");
                    Check.Near(AmbientTownRules.TrafficY, root.position.y, 1e-4f, "traffic y");
                    Check.Near(AmbientTownRules.TrafficLaneZ(i), root.position.z, 1e-4f, "traffic lane z");
                    Check.Near(AmbientTownRules.TrafficYaw(i), root.rotation.euler.y, 1e-3f, "traffic yaw");
                    CheckVehicleChildren(root, "traffic " + i);
                }
                Check.True(atm.ParkedVehicle(-1) == null && atm.ParkedVehicle(99) == null, "ParkedVehicle out of range is null");
                Check.True(atm.TrafficVehicle(-1) == null && atm.TrafficVehicle(99) == null, "TrafficVehicle out of range is null");

                // no colliders, no lights anywhere under the root
                Check.Equal(0, atm.GetComponentsInChildren<Collider>(true).Length, "no Collider component in the atmosphere hierarchy");
                Check.Equal(0, atm.GetComponentsInChildren<Light>(true).Length, "no Light component in the atmosphere hierarchy");
                int renderers = CountRenderers(atm.transform);
                Check.Equal((AmbientTownRules.ParkedCount + AmbientTownRules.TrafficCount) * 6, renderers, "6 primitives per silhouette (body, cabin, 2 axles, 2 headlights)");
                CheckNoCollidersOrLights(atm.transform);

                // idempotent
                int before = atm.transform.childCount;
                atm.Build();
                Check.Equal(before, atm.transform.childCount, "second Build is a no-op");
            }
            finally
            {
                AmbientFixtureTeardown();
            }
        }

        private static int CountRenderers(Transform root)
        {
            if (root == null) return 0;
            int n = 0;
            Renderer r = root.gameObject.GetComponent<Renderer>();
            if (r != null)
            {
                Check.True(r.sharedMaterial != null, "renderer has a shared material: " + root.gameObject.name);
                n++;
            }
            for (int i = 0; i < root.childCount; i++) n += CountRenderers(root.GetChild(i));
            return n;
        }

        private static void CheckNoCollidersOrLights(Transform root)
        {
            if (root == null) return;
            Check.True(root.gameObject.GetComponent<Collider>() == null, "no collider on " + root.gameObject.name);
            Check.True(root.gameObject.GetComponent<Light>() == null, "no light on " + root.gameObject.name);
            for (int i = 0; i < root.childCount; i++) CheckNoCollidersOrLights(root.GetChild(i));
        }

        private static void CheckVehicleChildren(Transform root, string label)
        {
            Check.Equal(6, root.childCount, label + ": body + cabin + 2 wheel axles + 2 headlights");
            Transform body = root.Find("Body");
            Transform cabin = root.Find("Cabin");
            Transform wheelF = root.Find("Wheel_Front");
            Transform wheelR = root.Find("Wheel_Rear");
            Transform lightL = root.Find("Headlight_L");
            Transform lightR = root.Find("Headlight_R");
            Check.True(body != null && cabin != null && wheelF != null && wheelR != null && lightL != null && lightR != null, label + ": all six children present");
            Check.Near(AmbientTownAtmosphere.BodyLength, body.localScale.z, 1e-4f, label + ": body length 4.2 m along +Z");
            Check.Near(AmbientTownAtmosphere.BodyWidth, body.localScale.x, 1e-4f, label + ": body width 1.78 m");
            Check.Near(AmbientTownAtmosphere.BodyCentreY, body.localPosition.y, 1e-4f, label + ": body centre height");
            Check.Near(AmbientTownAtmosphere.CabinCentreZ, cabin.localPosition.z, 1e-4f, label + ": cabin offset");
            Check.Near(90f, wheelF.localRotation.euler.z, 1e-3f, label + ": wheel cylinder axle laid along X");
            Check.Near(AmbientTownAtmosphere.WheelRadius, wheelF.localPosition.y, 1e-4f, label + ": wheel centre at radius height");
            Check.Near(AmbientTownAtmosphere.WheelAxleZ, wheelF.localPosition.z, 1e-4f, label + ": front axle");
            Check.Near(-AmbientTownAtmosphere.WheelAxleZ, wheelR.localPosition.z, 1e-4f, label + ": rear axle");
            Check.Near(AmbientTownAtmosphere.HeadlightZ, lightL.localPosition.z, 1e-4f, label + ": headlights on the front face (+Z)");
            Check.Near(-AmbientTownAtmosphere.HeadlightX, lightL.localPosition.x, 1e-4f, label + ": left headlight x");
            Check.Near(AmbientTownAtmosphere.HeadlightX, lightR.localPosition.x, 1e-4f, label + ": right headlight x");
            Check.True(body.gameObject.GetComponent<Renderer>() != null && cabin.gameObject.GetComponent<Renderer>() != null, label + ": body/cabin renderers present");
        }

        // ------------------------------------------------------------------ 7. dusk fade + traffic tick

        private static void AmbientTownAtmosphere_DuskFade_TrafficVisibility_And_Tick()
        {
            try
            {
                AmbientFixtureReset();
                DayNightLightingRig rig = Rig(0.92f);
                AmbientTownAtmosphere atm = Attach<AmbientTownAtmosphere>("AmbientTownAtmosphere");
                atm.Build();

                Check.True(atm.TrafficVisible, "night (0.92): traffic visible");
                Check.Near(1f, atm.CurrentHeadlightIntensity, 1e-4f, "night: full headlights");
                Check.True(atm.TrafficVehicle(0).gameObject.activeSelf && atm.TrafficVehicle(1).gameObject.activeSelf, "night: traffic roots active");
                Check.True(HeadlightActive(atm, true), "night: parked headlights shown");
                Color emission = atm.HeadlightMaterial.GetColor("_EmissionColor");
                Check.Near(AmbientTownAtmosphere.GlowEmissionColor.r * AmbientTownAtmosphere.GlowHdrGain, emission.r, 1e-3f, "night emission r = glow * HDR gain");
                Check.Near(AmbientTownAtmosphere.GlowEmissionColor.g * AmbientTownAtmosphere.GlowHdrGain, emission.g, 1e-3f, "night emission g");
                Color baseColor = atm.HeadlightMaterial.GetColor("_BaseColor");
                Check.Near(AmbientTownAtmosphere.GlowBaseColor.r, baseColor.r, 1e-3f, "night base colour full");

                // dusk ramp mid point
                atm.ApplyPhase(0.75f);
                Check.True(atm.TrafficVisible, "dusk (0.75): traffic visible");
                Check.Near(0.5f, atm.CurrentHeadlightIntensity, 1e-3f, "dusk (0.75): half headlights");
                Check.True(HeadlightActive(atm, true), "dusk: parked headlights shown");
                float mid = AmbientTownAtmosphere.GlowDayBase + (1f - AmbientTownAtmosphere.GlowDayBase) * 0.5f;
                Check.Near(AmbientTownAtmosphere.GlowBaseColor.r * mid, atm.HeadlightMaterial.GetColor("_BaseColor").r, 1e-3f, "dusk base colour faded half way");
                Check.Near(AmbientTownAtmosphere.GlowEmissionColor.r * AmbientTownAtmosphere.GlowHdrGain * 0.5f, atm.HeadlightMaterial.GetColor("_EmissionColor").r, 1e-3f, "dusk emission faded half way");

                // day
                atm.ApplyPhase(0.55f);
                Check.False(atm.TrafficVisible, "day (0.55): traffic hidden");
                Check.Equal(0f, atm.CurrentHeadlightIntensity, "day: headlights off");
                Check.False(atm.TrafficVehicle(0).gameObject.activeSelf || atm.TrafficVehicle(1).gameObject.activeSelf, "day: traffic roots inactive");
                Check.True(HeadlightActive(atm, false), "day: parked headlights hidden");
                Check.Near(AmbientTownAtmosphere.GlowBaseColor.r * AmbientTownAtmosphere.GlowDayBase, atm.HeadlightMaterial.GetColor("_BaseColor").r, 1e-3f, "day base colour at the dim floor");
                Check.Near(0f, atm.HeadlightMaterial.GetColor("_EmissionColor").r, 1e-4f, "day emission 0");

                // Tick: day -> traffic positions are not touched (rig agrees it is day)
                Vector3 parkedBefore = atm.TrafficVehicle(0).position;
                rig.TimeOfDay01 = 0.55f;
                Time.time = 0f;
                atm.Tick(0.016f, 12f);
                Check.False(atm.TrafficVisible, "rig day (0.55) keeps traffic hidden on Tick");
                Check.Near(parkedBefore.x, atm.TrafficVehicle(0).position.x, 1e-5f, "day Tick does not move traffic");

                // Tick with the rig at night: traffic follows TrafficX(time, i)
                rig.TimeOfDay01 = 0.95f;
                atm.Tick(0.016f, 12f);
                Check.True(atm.TrafficVisible, "rig night picked up by Tick");
                Check.Near(AmbientTownRules.TrafficX(12f, 0), atm.TrafficVehicle(0).position.x, 1e-3f, "traffic 0 x = TrafficX(12, 0)");
                Check.Near(AmbientTownRules.TrafficX(12f, 1), atm.TrafficVehicle(1).position.x, 1e-3f, "traffic 1 x = TrafficX(12, 1)");
                Check.Near(AmbientTownRules.TrafficY, atm.TrafficVehicle(0).position.y, 1e-4f, "traffic y");
                Check.Near(AmbientTownRules.TrafficLaneZ(0), atm.TrafficVehicle(0).position.z, 1e-4f, "traffic lane z");
                float t0 = 12f;
                float period0 = AmbientTownRules.TrafficPeriod(0);
                atm.Tick(0.016f, t0 + period0 * 0.1f);
                Check.Near(AmbientTownRules.TrafficX(t0 + period0 * 0.1f, 0), atm.TrafficVehicle(0).position.x, 1e-3f, "traffic 0 advances deterministically");
                float later = AmbientTownRules.TrafficX(t0 + period0 * 0.1f, 0);
                Check.True(later > AmbientTownRules.TrafficX(t0, 0), "traffic 0 moves east while a period is running");
                // wraps back to the same place after one full period
                atm.Tick(0.016f, t0 + period0);
                Check.Near(AmbientTownRules.TrafficX(t0, 0), atm.TrafficVehicle(0).position.x, 1e-2f, "traffic 0 wraps to the same x after one period");

                // NaN phase falls back to the neutral phase (day) and never throws
                atm.ApplyPhase(float.NaN);
                Check.Near(AmbientTownAtmosphere.DefaultPhaseFallback, atm.CurrentPhase01, 1e-5f, "NaN phase -> fallback phase");
                Check.False(atm.TrafficVisible, "NaN phase -> day (fallback 0.30), traffic hidden");
                atm.ApplyPhase(float.PositiveInfinity);
                Check.Near(AmbientTownAtmosphere.DefaultPhaseFallback, atm.CurrentPhase01, 1e-5f, "Infinity phase -> fallback phase");

                // Tick before Build is a quiet no-op
                AmbientTownAtmosphere unbuilt = Attach<AmbientTownAtmosphere>("Unbuilt");
                unbuilt.Tick(0.016f, 5f);
                unbuilt.ApplyPhase(0.9f);
                Check.False(unbuilt.IsBuilt, "unbuilt atmosphere stays unbuilt after Tick/ApplyPhase");
                Check.True(unbuilt.TrafficVehicle(0) == null, "no silhouettes before Build");
            }
            finally
            {
                AmbientFixtureTeardown();
            }
        }

        private static DayNightLightingRig Rig(float phase)
        {
            DayNightLightingRig rig = Attach<DayNightLightingRig>("Lighting_Rig");
            rig.TimeOfDay01 = phase;
            return rig;
        }

        private static bool HeadlightActive(AmbientTownAtmosphere atm, bool expected)
        {
            for (int i = 0; i < AmbientTownRules.ParkedCount; i++)
            {
                Transform root = atm.ParkedVehicle(i);
                if (root == null) return false;
                Transform l = root.Find("Headlight_L");
                Transform r = root.Find("Headlight_R");
                if (l == null || r == null) return false;
                if (l.gameObject.activeSelf != expected || r.gameObject.activeSelf != expected) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ 8. null-safety / fallbacks / teardown

        private static void AmbientTownAtmosphere_NullSafe_Fallbacks_And_Teardown()
        {
            try
            {
                AmbientFixtureReset();
                // no rig, no game: fallback phase (day), still builds, never throws
                AmbientTownAtmosphere atm = Attach<AmbientTownAtmosphere>("AmbientTownAtmosphere");
                atm.Build();
                Check.True(atm.IsBuilt, "builds without a rig / game");
                Check.Near(AmbientTownAtmosphere.DefaultPhaseFallback, atm.CurrentPhase01, 1e-5f, "fallback phase without rig/game");
                Check.False(atm.TrafficVisible, "fallback phase (0.30) hides traffic");

                // game clock fallback: hour 22 -> 22/24 = 0.9167 -> night
                GameManager gm = NewGame();
                SetInstance(gm);
                gm.State.tickIndex = 22L * gm.Config.ticksPerHour;
                AmbientTownAtmosphere clockAtm = Attach<AmbientTownAtmosphere>("ClockAtmosphere");
                clockAtm.Build();
                float expectedPhase = AmbientTownRules.Wrap01(GameClock.HourOf(gm.State.tickIndex, gm.Config) / (float)gm.Config.hoursPerDay);
                Check.Near(expectedPhase, clockAtm.CurrentPhase01, 1e-4f, "game clock fallback phase = hour / hoursPerDay");
                Check.True(clockAtm.TrafficVisible, "22:00 via game clock -> night traffic visible");
                SetInstance(null);

                // layout: materials destroyed with the manager
                Material glow = atm.HeadlightMaterial;
                Material body = atm.BodyMaterial;
                Material wheel = atm.WheelMaterial;
                UnityEngine.Object.DestroyCalls.Clear();
                InvokePrivate(atm, "OnDestroy");
                Check.True(atm.HeadlightMaterial == null && atm.BodyMaterial == null && atm.WheelMaterial == null, "OnDestroy releases the cached materials");
                Check.Equal(3, UnityEngine.Object.DestroyCalls.Count, "three runtime materials scheduled for destroy");
                Check.True(UnityEngine.Object.DestroyCalls.Exists(d => ReferenceEquals(d.Key, glow)), "headlight material scheduled for destroy");
                Check.True(UnityEngine.Object.DestroyCalls.Exists(d => ReferenceEquals(d.Key, body)), "body material scheduled for destroy");
                Check.True(UnityEngine.Object.DestroyCalls.Exists(d => ReferenceEquals(d.Key, wheel)), "wheel material scheduled for destroy");
                atm.ApplyPhase(0.9f);
                atm.Tick(0.016f, 3f);
                atm.Build();
                Check.False(atm.TrafficVisible, "no work after OnDestroy");
                Check.Equal(AmbientTownRules.ParkedCount + AmbientTownRules.TrafficCount, atm.transform.childCount, "Build after OnDestroy does not rebuild");

                // no shader at all: quiet no-op, nothing built
                Shader.FindCalls.Clear();
                Shader.ReturnNull = true;
                AmbientTownAtmosphere noShader = Attach<AmbientTownAtmosphere>("NoShader");
                noShader.Build();
                Check.False(noShader.IsBuilt, "no shader -> IsBuilt false");
                Check.Equal(0, noShader.transform.childCount, "no shader -> no silhouettes");
                Check.Equal(3, Shader.FindCalls.Count, "all three shader candidates tried once");
                Check.Equal("Underlord/EmissiveGlow", Shader.FindCalls[0], "tried EmissiveGlow first");
                Check.Equal("Universal Render Pipeline/Unlit", Shader.FindCalls[1], "then URP Unlit");
                Check.Equal("Sprites/Default", Shader.FindCalls[2], "then Sprites/Default");
                noShader.Tick(0.016f, 1f);
                noShader.ApplyPhase(0.9f);
                InvokePrivate(noShader, "OnDestroy");
                Shader.ReturnNull = false;

                // Shader.Find throwing is swallowed (fallback chain continues)
                Shader.ThrowOnFind = true;
                AmbientTownAtmosphere throwing = Attach<AmbientTownAtmosphere>("ThrowingShader");
                bool threw = false;
                try { throwing.Build(); } catch (Exception) { threw = true; }
                Check.False(threw, "Build never throws when Shader.Find throws");
                Check.False(throwing.IsBuilt, "throwing shader find -> not built");
                Shader.ThrowOnFind = false;

                // Update with no build / destroyed atmosphere is a quiet no-op
                UnityEngine.Time.deltaTime = 0.016f;
                UnityEngine.Time.time = 1f;
                InvokePrivate(unbuiltSafe(), "Update");
            }
            finally
            {
                AmbientFixtureTeardown();
            }
        }

        private static AmbientTownAtmosphere unbuiltSafe()
        {
            return Attach<AmbientTownAtmosphere>("UpdateSafe");
        }

        // ------------------------------------------------------------------ 9. atmosphere source guards

        private static void AmbientTown_SourceGuards_Atmosphere_NoAlloc_NoColliders_NoLights()
        {
            string src = ReadSource("Gameplay/Presentation/AmbientTownAtmosphere.cs");
            string tick = MethodBody(src, "public void Tick(float deltaTime, float time)");
            string update = MethodBody(src, "private void Update()");
            string applyPhase = MethodBody(src, "public void ApplyPhase(float phase01)");
            string resolve = MethodBody(src, "private float ResolvePhase()");
            Check.True(tick.Length > 50 && update.Length > 10 && applyPhase.Length > 50 && resolve.Length > 50, "method bodies found");

            // visual only: no colliders / lights / physics created
            Check.False(src.Contains("AddComponent<Collider"), "never adds a Collider");
            Check.False(src.Contains("AddComponent<BoxCollider"), "never adds a BoxCollider");
            Check.False(src.Contains("AddComponent<MeshCollider"), "never adds a MeshCollider");
            Check.False(src.Contains("AddComponent<Light"), "never adds a Light");
            Check.False(src.Contains("Physics."), "no physics calls");
            Check.False(src.Contains("Rigidbody"), "no rigidbody");
            Check.True(src.Contains("collider.enabled = false;") && src.Contains("UnityEngine.Object.Destroy(collider);"), "primitive colliders are disabled and destroyed");
            Check.Equal(1, CountOccurrencesIn(src, "GameObject.CreatePrimitive("), "single primitive factory (AddPrimitive)");

            // materials: runtime only, cached, destroyed
            Check.True(src.Contains("Shader.Find(EmissiveShaderName)") && src.Contains("\"Underlord/EmissiveGlow\""), "Shader.Find Underlord/EmissiveGlow first");
            Check.True(src.Contains("\"Universal Render Pipeline/Unlit\"") && src.Contains("\"Sprites/Default\""), "URP Unlit + Sprites/Default fallbacks");
            Check.Equal(1, CountOccurrencesIn(src, "new Material(shader)"), "materials only created in CreateMaterial (Build)");
            Check.True(src.Contains("private void OnDestroy()") && CountOccurrencesIn(MethodBody(src, "private void OnDestroy()"), "Destroy(") == 3, "OnDestroy destroys the three runtime materials");
            Check.True(src.Contains("FindAnyObjectByType<DayNightLightingRig>(FindObjectsInactive.Include)"), "reads DayNightLightingRig.TimeOfDay01 via FindAnyObjectByType");

            // per-frame path: no allocations, no lookups
            Check.True(update.Contains("Tick(Time.deltaTime, Time.time);"), "Update forwards to Tick");
            Check.Equal(1, CountOccurrencesIn(update, ";"), "Update has one statement (Tick)");
            string[] allocTokens = { "new GameObject", "new Material", "new List", "new HashSet", "new Dictionary", "FindAnyObjectByType", "FindObjectsByType", "GetComponent", "GetComponentsInChildren", "ToString(", "string.Format", "string.Concat", ".Split(", "Instantiate(" };
            for (int i = 0; i < allocTokens.Length; i++)
            {
                Check.False(tick.Contains(allocTokens[i]), "Tick has no '" + allocTokens[i] + "'");
                Check.False(applyPhase.Contains(allocTokens[i]), "ApplyPhase has no '" + allocTokens[i] + "'");
                if (allocTokens[i] == "FindAnyObjectByType") continue;   // ResolvePhase's throttled rig lookup is the only one
                Check.False(resolve.Contains(allocTokens[i]), "ResolvePhase has no '" + allocTokens[i] + "'");
            }
            Check.Equal(1, CountOccurrencesIn(src, "FindAnyObjectByType"), "single FindAnyObjectByType site (throttled rig lookup)");
            Check.False(tick.Replace("new Vector3(", "(").Contains("new "), "Tick allocates nothing on the heap (only the Vector3 struct)");
            Check.False(applyPhase.Contains("new "), "ApplyPhase allocates nothing (no 'new' at all)");
            Check.True(tick.Contains("if (!_trafficVisible) return;"), "day phases skip traffic work entirely");
            Check.True(src.Contains("private void Update()") && CountOccurrencesIn(src, "void Update(") == 1, "one Update, no coroutines");

            // rules routed through AmbientTownRules
            Check.True(src.Contains("AmbientTownRules.HeadlightIntensity(") && src.Contains("AmbientTownRules.IsDusk(") && src.Contains("AmbientTownRules.TrafficX("), "dusk / headlight / traffic rules come from AmbientTownRules");
            Check.True(src.Contains("AmbientTownRules.ParkedX(i)") && src.Contains("AmbientTownRules.ParkedZ") && src.Contains("AmbientTownRules.TrafficLaneZ(i)"), "placement comes from AmbientTownRules");
            Check.True(src.Contains("AmbientTownAtmosphere") && src.Contains("public sealed class AmbientTownAtmosphere : MonoBehaviour"), "sealed MonoBehaviour");
            Check.False(src.Contains("void Start()"), "no Start work (explicit Build from CityRuntimeBinder)");
        }

        // ------------------------------------------------------------------ 10. binder + cop source guards

        private static void AmbientTown_SourceGuards_CityRuntimeBinder_LampDust()
        {
            string binder = ReadSource("Gameplay/City/CityRuntimeBinder.cs");
            string code = string.Join("\n", Array.FindAll(binder.Split('\n'), line => !line.TrimStart().StartsWith("//")));

            // contract: one attach site, exact prefab name, zero offset on the lamp head
            Check.True(binder.Contains("public const string StreetDustPrefab = \"VFX_StreetDustMotes\";"), "prefab name constant VFX_StreetDustMotes");
            Check.Equal(1, CountOccurrencesIn(binder, "VfxSpawner.Attach(StreetDustPrefab, anchor, offset, 1f, 0f)"), "single attach call site with lifetime 0");
            Check.Equal(1, CountOccurrencesIn(binder, "VfxSpawner.Attach("), "binder has exactly one VfxSpawner.Attach call");
            Check.True(binder.Contains("public int AttachStreetLampDust()"), "public AttachStreetLampDust entry");

            // lamp discovery: Lamp_Street_1..4, StreetLamp_1..4, *Lamp_* light-head fallback
            Check.True(binder.Contains("for (int i = 1; i <= StreetLampCount; i++)"), "numbered loops over 1..StreetLampCount");
            Check.Equal(2, CountOccurrencesIn(binder, "for (int i = 1; i <= StreetLampCount; i++)"), "one loop for Lamp_Street_N, one for StreetLamp_N");
            Check.True(binder.Contains("GameObject.Find(\"Lamp_Street_\" + i)"), "looks up Lamp_Street_1..4");
            Check.True(binder.Contains("GameObject.Find(\"StreetLamp_\" + i)"), "looks up StreetLamp_1..4");
            Check.True(binder.Contains("t.name.IndexOf(\"Lamp_\", StringComparison.Ordinal) < 0"), "fallback matches transforms whose name contains Lamp_");
            Check.True(binder.Contains("FindObjectsByType<Transform>(FindObjectsInactive.Exclude)"), "fallback scans scene transforms (non-deprecated overload, no FindObjectsSortMode)");
            Check.False(binder.Contains("FindObjectsSortMode"), "no deprecated FindObjectsSortMode usage");
            Check.True(binder.Contains("candidate.GetComponent<Light>() != null") && binder.Contains("light.GetComponent<Light>() != null"), "fallback requires a real Light head (self or direct child Light)");
            Check.Equal(2, CountOccurrencesIn(binder, "FindLightHead("), "FindLightHead declared once and called once from the fallback loop");
            // head anchor preference + fallback offset
            Check.True(binder.Contains("Transform light = lampRoot.Find(\"Light\");") && binder.Contains("Transform head = lampRoot.Find(\"Head\");") && binder.Contains("Transform lens = lampRoot.Find(\"Lens\");"), "StreetLamp head resolved Light -> Head -> Lens");
            Check.True(binder.Contains("public const float LampHeadFallbackOffsetY = 4.2f;") && binder.Contains("offset = new Vector3(0f, LampHeadFallbackOffsetY, 0f);"), "+4.2 m head fallback offset when no child exists");
            Check.True(binder.Contains("if (lampRoot.childCount > 0)"), "first-child fallback before the root offset");

            // once guards + existing-child skip
            Check.True(binder.Contains("if (_lampAnchors.Contains(anchor)) return false;"), "a lamp anchor is never dressed twice");
            Check.True(binder.Contains("if (HasStreetDustChild(anchor)) return false;"), "skips lamps that already carry the emitter");
            Check.True(binder.Contains("child.name.StartsWith(StreetDustPrefab, StringComparison.Ordinal)"), "existing child recognised by VFX_StreetDustMotes prefix (covers Clone)");
            Check.True(binder.Contains("private bool _lampDustDone;") && binder.Contains("private bool _ambientSettled;"), "one-shot flags on the binder");

            // activation gating + retries + deterministic call points
            Check.True(binder.Contains("if (!ambientTown)") && binder.Contains("if (!Application.isPlaying) return;"), "edit-mode + disable guard");
            Check.True(binder.Contains("if (!InvestigationProbe.GameActive())"), "waits for an active game");
            Check.True(binder.Contains("_nextAmbientAttempt = Time.time + (ambientRetrySec > 0f ? ambientRetrySec : 0.5f);"), "bounded poll cadence");
            // Ada Wave 3 audit MAJOR-1: waiting for a run must never settle the ambient town
            Check.False(binder.Contains("_ambientAttempts >= ambientMaxAttempts) _ambientSettled = true"), "inactive give-up no longer settles the ambient town (MAJOR-1)");
            Check.True(binder.Contains("if (ambientMaxAttempts > 0 && _ambientAttempts >= ambientMaxAttempts) _ambientIdle = true;"), "bounded retry pauses the timer (AmbientTownPaused) after ambientMaxAttempts inactive tries");
            Check.True(binder.Contains("public bool AmbientTownPaused { get { return _ambientIdle; } }"), "AmbientTownPaused read-out");
            Check.Equal(4, CountOccurrencesIn(binder, "EnsureAmbientTown();"), "EnsureAmbientTown called from OnEnable, Start, HandleStateReplaced and Update");
            Check.Equal(2, CountOccurrencesIn(binder, "ResetAmbientRetry();"), "ResetAmbientRetry called from OnEnable and HandleStateReplaced");
            Check.True(MethodBody(binder, "private void OnEnable()").Contains("EnsureAmbientTown();") && MethodBody(binder, "private void OnEnable()").Contains("ResetAmbientRetry();"), "OnEnable restarts the retry + bootstraps ambient town");
            Check.True(MethodBody(binder, "private void Start()").Contains("EnsureAmbientTown();"), "Start bootstraps ambient town");
            Check.True(MethodBody(binder, "private void HandleStateReplaced()").Contains("EnsureAmbientTown();") && MethodBody(binder, "private void HandleStateReplaced()").Contains("ResetAmbientRetry();"), "NewGame/LoadGame restarts the retry + bootstraps ambient town");
            string updateBody = MethodBody(binder, "private void Update()");
            Check.True(updateBody.Contains("if (!ambientTown || _ambientSettled || _ambientIdle) return;"), "Update idles when settled or paused (no spin)");
            Check.True(updateBody.Contains("if (Time.time < _nextAmbientAttempt) return;") && updateBody.Contains("EnsureAmbientTown();"), "Update retries on the ambientRetrySec cadence");
            Check.True(MethodBody(binder, "public void EnsureAmbientTown()").Contains("_ambientSettled = true;\n            _ambientIdle = false;\n            _ambientAttempts = 0;"), "settling only happens after GameActive() succeeded, resetting the retry budget");
            Check.True(MethodBody(binder, "public void ResetAmbientRetry()").Contains("_ambientIdle = false;") && !MethodBody(binder, "public void ResetAmbientRetry()").Contains("_ambientSettled = false"), "ResetAmbientRetry keeps a completed ambient town settled");

            // atmosphere is a child of the binder, built once
            Check.True(binder.Contains("new GameObject(AmbientTownAtmosphere.RootName)") && binder.Contains("go.transform.SetParent(transform, false);"), "atmosphere root is a child of the binder");
            Check.True(binder.Contains("go.AddComponent<AmbientTownAtmosphere>()") && binder.Contains("atmosphere.Build();"), "atmosphere added + built explicitly");
            Check.True(binder.Contains("public AmbientTownAtmosphere Atmosphere { get { return _atmosphere; } }"), "Atmosphere read-out");
            Check.True(binder.Contains("public int StreetLampFxCount { get { return _streetLampFxCount; } }"), "StreetLampFxCount read-out");
            Check.True(MethodBody(binder, "public AmbientTownAtmosphere EnsureAtmosphere()").Contains("if (_atmosphere != null) return _atmosphere;"), "EnsureAtmosphere is idempotent");

            // CopBrain duplicate removed
            string cop = ReadSource("Gameplay/AI/CopBrain.cs");
            Check.False(cop.Contains("VFX_StreetDustMotes"), "CopBrain no longer references VFX_StreetDustMotes");
            Check.False(cop.Contains("StreetDust"), "CopBrain has no street-dust code");
            Check.False(cop.Contains("Lamp_Street") && cop.Contains("GameObject.Find"), "CopBrain no longer finds lamps");
            Check.False(cop.Contains("GameManager"), "CopBrain pure-brain guard stays green");
            Check.Equal(1, CountOccurrencesIn(cop, "VfxSpawner.Attach("), "CopBrain keeps only the strobe attach");
            Check.True(cop.Contains("VfxSpawner.Attach(\"VFX_PoliceStrobe\""), "CopBrain strobe attach intact");
            Check.True(MethodBody(cop, "private void TickPresentationFx()").Contains("UpdateStrobe();"), "CopBrain strobe poll intact");
        }

        // ------------------------------------------------------------------ 10b. binder runtime (stub-driven)

        /// <summary>Scene fixture: Lamp_Street_1 (Light on the transform) + StreetLamp_1 (Pole/Head/Lens/Light children).</summary>
        private static void BuildLampFixture(out GameObject lamp, out GameObject streetLamp, out GameObject head, out GameObject lightChild)
        {
            lamp = new GameObject("Lamp_Street_1");
            lamp.AddComponent<Light>();
            UnityEngine.Object.Register(lamp);

            streetLamp = new GameObject("StreetLamp_1");
            GameObject pole = new GameObject("Pole");
            pole.transform.SetParent(streetLamp.transform, false);
            pole.AddComponent<Renderer>();
            head = new GameObject("Head");
            head.transform.SetParent(streetLamp.transform, false);
            head.AddComponent<Renderer>();
            GameObject lens = new GameObject("Lens");
            lens.transform.SetParent(streetLamp.transform, false);
            lens.AddComponent<Renderer>();
            lightChild = new GameObject("Light");
            lightChild.transform.SetParent(streetLamp.transform, false);
            lightChild.AddComponent<Light>();
            UnityEngine.Object.Register(streetLamp);
        }

        private static void AmbientTown_Binder_LateRun_WithinBudget_AttachesOnTick()
        {
            try
            {
                AmbientFixtureReset();
                MakeVfxPrefab("VFX_StreetDustMotes", 0.4f, 0.4f);
                Application.isPlaying = true;
                Time.time = 0f;

                GameObject lamp, streetLamp, head, lightChild;
                BuildLampFixture(out lamp, out streetLamp, out head, out lightChild);

                // title-screen GameManager: exists, but State is null until New Game
                GameManager gm = new GameManager(NewConfig(), NewCatalog());
                Check.True(gm.State == null, "fixture: title-screen GameManager has no State");
                SetInstance(gm);

                CityRuntimeBinder binder = Attach<CityRuntimeBinder>("GameRoot");
                InvokePrivate(binder, "OnEnable");
                Check.False(binder.AmbientTownReady, "inactive: not settled");
                Check.False(binder.AmbientTownPaused, "inactive, budget not spent: timer still polling");
                Check.Equal(1, (int)GetField(binder, "_ambientAttempts"), "OnEnable counts one inactive attempt");
                Check.Equal(0, VfxSpawner.SpawnCount, "inactive: nothing spawned");
                Check.True(binder.Atmosphere == null, "inactive: no atmosphere");

                // inside the retry window Update does not spin
                InvokePrivate(binder, "Update");
                Check.Equal(1, (int)GetField(binder, "_ambientAttempts"), "same-time Update is throttled by ambientRetrySec");

                // one more cadence tick while still on title
                Time.time = 0.6f;
                InvokePrivate(binder, "Update");
                Check.Equal(2, (int)GetField(binder, "_ambientAttempts"), "second cadence tick counted");
                Check.False(binder.AmbientTownReady, "still not settled before the run exists");

                // the run loads (State assigned); the next Update picks it up without any event
                WorldState state = GameManager.CreateNewState(NewConfig(), NewCatalog());
                PropertyInfo stateProp = typeof(GameManager).GetProperty("State", BindingFlags.Public | BindingFlags.Instance);
                stateProp.SetValue(gm, state, null);
                Check.True(InvestigationProbe.GameActive(), "fixture: run is active after State is assigned");

                Time.time = 1.2f;
                InvokePrivate(binder, "Update");
                Check.True(binder.AmbientTownReady, "settled on the first Update after the run exists");
                Check.False(binder.AmbientTownPaused, "not paused after settling");
                Check.Equal(0, (int)GetField(binder, "_ambientAttempts"), "settling resets the retry counter");
                Check.Equal(2, binder.StreetLampFxCount, "lamp dust attached on Lamp_Street_1 and StreetLamp_1/Light");
                Check.Equal(2, VfxSpawner.SpawnCount, "two dust emitters spawned");
                Check.True(lamp.transform.Find("VFX_StreetDustMotes") != null, "dust on Lamp_Street_1");
                Check.True(lightChild.transform.Find("VFX_StreetDustMotes") != null, "dust on StreetLamp_1/Light child (preferred over Head)");
                Check.True(head.transform.Find("VFX_StreetDustMotes") == null, "StreetLamp_1/Head not dressed");
                Check.True(streetLamp.transform.Find("VFX_StreetDustMotes") == null, "StreetLamp_1 root not dressed");
                Check.True(binder.Atmosphere != null && binder.Atmosphere.IsBuilt, "AmbientTownAtmosphere built");
                Check.Equal(1, binder.transform.childCount, "single atmosphere root child under the binder");
                Check.True(ReferenceEquals(binder.Atmosphere.transform.parent, binder.transform), "atmosphere parented to the binder");
                Check.Equal(AmbientTownRules.ParkedCount + AmbientTownRules.TrafficCount, binder.Atmosphere.transform.childCount, "parked + traffic silhouettes built");

                // following ticks and a state replace are no-ops (no duplicates, same atmosphere)
                AmbientTownAtmosphere atmo = binder.Atmosphere;
                for (int i = 0; i < 3; i++)
                {
                    Time.time += 1f;
                    InvokePrivate(binder, "Update");
                }
                GameEvents.RaiseStateReplaced();
                binder.ResetAmbientRetry();
                Time.time += 1f;
                InvokePrivate(binder, "Update");
                Check.Equal(2, VfxSpawner.SpawnCount, "no duplicate lamp dust after ticks / state replace / ResetAmbientRetry");
                Check.Equal(2, binder.StreetLampFxCount, "lamp count stable");
                Check.True(ReferenceEquals(atmo, binder.Atmosphere), "atmosphere not rebuilt");
                Check.Equal(1, binder.transform.childCount, "still one atmosphere child");
                Check.Equal(1, lamp.transform.childCount, "Lamp_Street_1 still has exactly one dust child");
                Check.Equal(1, lightChild.transform.childCount, "StreetLamp_1/Light carries exactly one (dust) child");
            }
            finally
            {
                SetInstance(null);
                AmbientFixtureTeardown();
            }
        }

        /// <summary>Ada Wave 3 audit MAJOR-1 regression: lingering on title/character select past ambientMaxAttempts * ambientRetrySec must not disable the ambient town.</summary>
        private static void AmbientTown_Binder_LateNewGame_AfterBudget_EventPath_StillAttaches_NoDuplicates()
        {
            try
            {
                AmbientFixtureReset();
                MakeVfxPrefab("VFX_StreetDustMotes", 0.4f, 0.4f);
                Application.isPlaying = true;
                Time.time = 0f;

                GameObject lamp, streetLamp, head, lightChild;
                BuildLampFixture(out lamp, out streetLamp, out head, out lightChild);

                GameManager gm = new GameManager(NewConfig(), NewCatalog());
                Check.True(gm.State == null, "fixture: title-screen GameManager has no State");
                SetInstance(gm);

                CityRuntimeBinder binder = Attach<CityRuntimeBinder>("GameRoot");
                InvokePrivate(binder, "OnEnable");
                Check.Equal(40, (int)GetField(binder, "ambientMaxAttempts"), "default budget 40 attempts x 0.5 s = 20 s");

                // 1) linger on the title / character-select screen far longer than the 20 s budget
                int maxAttempts = (int)GetField(binder, "ambientMaxAttempts");
                for (int i = 0; i < maxAttempts + 30; i++)
                {
                    Time.time += 0.5f;
                    InvokePrivate(binder, "Update");
                }
                Check.False(InvestigationProbe.GameActive(), "fixture: still no loaded run");
                Check.False(binder.AmbientTownReady, "MAJOR-1: not settled after lingering inactive past the budget");
                Check.True(binder.AmbientTownPaused, "after the budget the Update timer pauses (idle) instead of settling");
                Check.Equal(maxAttempts, (int)GetField(binder, "_ambientAttempts"), "attempts stop at the budget (no endless polling)");
                Check.Equal(0, VfxSpawner.SpawnCount, "no dust spawned while inactive");
                Check.Equal(0, binder.StreetLampFxCount, "no lamp head targeted while inactive");
                Check.True(binder.Atmosphere == null, "no atmosphere while inactive");
                Check.Equal(0, binder.transform.childCount, "no child built while inactive");

                // paused Update is a cheap no-op: no EnsureAmbientTown calls, no attempt growth, no spawns
                for (int i = 0; i < 20; i++)
                {
                    Time.time += 2f;
                    InvokePrivate(binder, "Update");
                }
                Check.Equal(maxAttempts, (int)GetField(binder, "_ambientAttempts"), "paused Update never re-enters EnsureAmbientTown");
                Check.Equal(0, VfxSpawner.SpawnCount, "paused Update spawns nothing");
                Check.True(binder.Atmosphere == null, "paused Update builds nothing");

                // 2) the player finally presses New Game -> GameEvents.OnStateReplaced -> ambient town attaches
                UnityEngine.Debug.Clear();
                gm.NewGame();
                Check.True(gm.State != null, "NewGame loaded a run");
                Check.True(binder.AmbientTownReady, "state replaced + active: settled immediately");
                Check.False(binder.AmbientTownPaused, "pause cleared on settle");
                Check.Equal(0, (int)GetField(binder, "_ambientAttempts"), "retry counter reset on settle");
                Check.Equal(2, binder.StreetLampFxCount, "lamp dust attached to both lamp heads");
                Check.Equal(2, VfxSpawner.SpawnCount, "exactly two VFX_StreetDustMotes spawned");
                Check.True(lamp.transform.Find("VFX_StreetDustMotes") != null, "dust on Lamp_Street_1");
                Check.True(lightChild.transform.Find("VFX_StreetDustMotes") != null, "dust on StreetLamp_1/Light child");
                Check.True(head.transform.Find("VFX_StreetDustMotes") == null, "StreetLamp_1/Head not dressed");
                Check.True(binder.Atmosphere != null && binder.Atmosphere.IsBuilt, "AmbientTownAtmosphere built after New Game");
                Check.Equal(1, binder.transform.childCount, "single atmosphere root child");
                Check.True(ReferenceEquals(binder.Atmosphere.transform.parent, binder.transform), "atmosphere parented to the binder");
                Check.Equal(AmbientTownRules.ParkedCount + AmbientTownRules.TrafficCount, binder.Atmosphere.transform.childCount, "parked + traffic silhouettes built");
                Check.Equal(0, UnityEngine.Debug.Warnings.Count + UnityEngine.Debug.Errors.Count, "no warning / error logged by the late activation");

                // a couple of ticks after settling do nothing
                AmbientTownAtmosphere atmo = binder.Atmosphere;
                for (int i = 0; i < 2; i++)
                {
                    Time.time += 0.6f;
                    InvokePrivate(binder, "Update");
                }
                Check.Equal(2, VfxSpawner.SpawnCount, "ticks after settling are no-ops");
                Check.True(ReferenceEquals(atmo, binder.Atmosphere), "atmosphere stays the same instance");

                // 3) re-entering state replaced (LoadGame / another NewGame) after settled never duplicates anything
                GameEvents.RaiseStateReplaced();
                GameEvents.RaiseStateReplaced();
                gm.NewGame();
                Time.time += 0.6f;
                InvokePrivate(binder, "Update");
                Check.True(binder.AmbientTownReady, "still settled after state replaces");
                Check.Equal(2, VfxSpawner.SpawnCount, "state replaced after settled never duplicates lamp dust");
                Check.Equal(2, binder.StreetLampFxCount, "lamp head count stable");
                Check.Equal(1, lamp.transform.childCount, "Lamp_Street_1 still carries exactly one dust child");
                Check.Equal(1, lightChild.transform.childCount, "StreetLamp_1/Light still carries exactly one (dust) child");
                Check.True(ReferenceEquals(atmo, binder.Atmosphere), "atmosphere not rebuilt on a second state replace");
                Check.Equal(1, binder.transform.childCount, "still a single atmosphere root child");
                Check.Equal(AmbientTownRules.ParkedCount + AmbientTownRules.TrafficCount, binder.Atmosphere.transform.childCount, "silhouette count unchanged");
            }
            finally
            {
                SetInstance(null);
                AmbientFixtureTeardown();
            }
        }

        // ------------------------------------------------------------------ 11. customer clustering guards

        private static void AmbientTown_SourceGuards_CustomerClustering_Hook()
        {
            string customer = ReadSource("Gameplay/AI/CustomerBrain.cs");
            string cCode = string.Join("\n", Array.FindAll(customer.Split('\n'), line => !line.TrimStart().StartsWith("//")));

            // additive idle layer: public entry, Work state only, guarded hooks
            Check.True(customer.Contains("public void BeginIdleCluster(Vector3 spot, Vector3 facePoint, Transform leavePoint, int hash, bool hasPeer)"), "BeginIdleCluster API");
            Check.True(MethodBody(customer, "public void BeginIdleCluster(Vector3 spot, Vector3 facePoint, Transform leavePoint, int hash, bool hasPeer)").Contains("ChangeState(NpcState.Work)"), "cluster entry enters Work");
            Check.True(MethodBody(customer, "public void BeginIdleCluster(Vector3 spot, Vector3 facePoint, Transform leavePoint, int hash, bool hasPeer)").Contains("_salePoint = null;"), "cluster entry clears the ShoppingPoint goal");
            Check.True(customer.Contains("if (_clusterPhase != 0) EnterIdleClusterWalk();"), "Work enter guarded by _clusterPhase");
            Check.True(customer.Contains("if (_clusterPhase != 0) UpdateIdleCluster();"), "Work update guarded by _clusterPhase");
            Check.True(customer.Contains("public bool IsIdleClustered") && customer.Contains("public bool IsClusterDwelling") && customer.Contains("public Vector3 ClusterSpot") && customer.Contains("public bool ClusterHasPeer"), "cluster read-outs");

            // pure rules drive dwell / facing / talk
            Check.True(customer.Contains("AmbientTownRules.ClusterDwellSeconds(_clusterHash)"), "dwell from AmbientTownRules");
            Check.True(customer.Contains("AmbientTownRules.ClusterTalkLeadSeconds(_clusterHash)"), "talk lead from AmbientTownRules");
            Check.True(customer.Contains("AmbientTownRules.ClusterTalkInterval(_clusterHash, _clusterTalkIndex)"), "talk cadence from AmbientTownRules");
            Check.True(customer.Contains("FacePoint(_clusterFacePoint, TickDelta);"), "dwell faces peer / venue smoothly (no snap)");
            Check.False(cCode.Contains("Quaternion.LookRotation"), "no snap rotation in CustomerBrain");
            Check.True(customer.Contains("SampleNavMesh(_clusterSpot, out sampled, 1.2f)"), "cluster spot sampled on the baked NavMesh");
            Check.True(customer.Contains("if (!HasArrived()) return;"), "waits for arrival before dwelling");
            Check.True(customer.Contains("ChangeState(NpcState.Leave);"), "dwell end leaves through the normal Leave path");

            // talk gesture through the body's public PlayGesture (presenter has no public PlayGesture path)
            Check.True(customer.Contains("_clusterVisual = GetComponentInChildren<ProceduralCharacter>(true);"), "cached body lookup");
            Check.True(customer.Contains("if (_clusterVisual == null) return;") && customer.Contains("if (_clusterVisual.IsPlayingGesture) return;"), "talk gesture null-safe + not interrupting");
            Check.True(customer.Contains("_clusterVisual.PlayGesture(NpcPresenceRules.TalkGestureKind);"), "plays the 'talk' gesture");
            Check.False(customer.Contains("GetComponent<NpcCharacterPresenter>()"), "presenter untouched / not required (no public PlayGesture path on it)");

            // shopping flow intact
            Check.True(customer.Contains("get { return State == NpcState.Buy && !_saleSettled && _salePoint != null && _queueIndex == 0 && _atServePoint; }"), "ReadyToServe semantics unchanged");
            Check.True(customer.Contains("TryGetServeStand") && customer.Contains("_serveLeg") && customer.Contains("QueueStandPosition"), "serve side-step + queue gap intact");
            Check.True(MethodBody(customer, "public void PrepareForVisit(int budget, Transform leavePoint)").Contains("ResetClusterState();"), "pool reuse resets the cluster state (PrepareForVisit)");
            Check.True(MethodBody(customer, "public void ReturnToPool()").Contains("ResetClusterState();"), "pool return resets the cluster state");
            Check.False(cCode.Contains("gm.Sell(") || cCode.Contains("TrySpend") || cCode.Contains("AddBottle(") || cCode.Contains("AdvanceTick"), "no Core mutation verbs added");
            Check.False(cCode.Contains("System.Random") || cCode.Contains("DateTime") || cCode.Contains("Guid"), "no dice/clocks in CustomerBrain");
            Check.False(cCode.Contains("WorldState") || cCode.Contains("CityState"), "never touches WorldState/CityState");

            // spawner: separate idle pool, sale path untouched
            string spawner = ReadSource("Gameplay/AI/CustomerSpawner.cs");
            Check.True(spawner.Contains("private bool idleClustersEnabled = true;") && spawner.Contains("private int maxIdleClusters = 2;") && spawner.Contains("private float idleSpawnIntervalSec = 14f;"), "idle cluster defaults (enabled, 2, 14 s)");
            Check.True(spawner.Contains("private readonly List<CustomerBrain> _idleActive = new List<CustomerBrain>();") && spawner.Contains("private readonly Queue<CustomerBrain> _idlePool = new Queue<CustomerBrain>();"), "separate idle list + pool");
            Check.True(MethodBody(spawner, "public void Tick(float deltaTime)").Contains("TickIdleClusters(deltaTime);"), "Tick drives idle clusters");
            int idleCall = spawner.IndexOf("TickIdleClusters(deltaTime);", StringComparison.Ordinal);
            int saleGuard = spawner.IndexOf("if (salePoint == null || spawnPoints == null", StringComparison.Ordinal);
            Check.True(idleCall > 0 && saleGuard > idleCall, "idle clusters tick before the sale-source guard");
            Check.True(spawner.Contains("public CustomerBrain SpawnIdleClusterOne()"), "SpawnIdleClusterOne API");
            Check.True(spawner.Contains("if (!idleClustersEnabled || maxIdleClusters <= 0) return null;") && spawner.Contains("if (_idleActive.Count >= IdleClusterCapFor(ResolveIdlePhase())) return null;"), "idle cap guard (dynamic time-of-day cap)");
            Check.True(spawner.Contains("AmbientTownRules.ClusterHash(salt)") && spawner.Contains("AmbientTownRules.ClusterVenueFor(hash)") && spawner.Contains("AmbientTownRules.ClusterSlotFor(hash, venue)"), "cluster hash rules");
            Check.True(spawner.Contains("AmbientTownRules.ClusterSpot(venue, slot, anchorX, anchorZ, out spotX, out spotZ)"), "cluster spot from AmbientTownRules");
            Check.True(spawner.Contains("AmbientTownRules.ClusterFacingPoint(venue, anchorX, anchorZ, out faceX, out faceZ)"), "venue facing point from AmbientTownRules");
            Check.True(spawner.Contains("AmbientTownRules.PlanarDistance(spotX, spotZ, peerSpot.x, peerSpot.z) > AmbientTownRules.ClusterPeerRange"), "peer range test");
            Check.True(spawner.Contains("GameObject.Find(\"Spur_RustySpurDoor\")") && spawner.Contains("GameObject.Find(\"Hardware_DoorLeaf_L\")") && spawner.Contains("GameObject.Find(\"Hardware_DoorLeaf_R\")"), "venue anchors resolved from scene objects");
            Check.True(spawner.Contains("customer.BeginIdleCluster("), "spawner starts the cluster on the customer");
            Check.True(spawner.Contains("_idleActive.Add(customer);"), "idle customer tracked in the idle list (not _active)");
            Check.Equal(1, CountOccurrencesIn(spawner, "_active.Add(customer);"), "sale list only gets SpawnOne customers");
            Check.Equal(1, CountOccurrencesIn(spawner, "salePoint.RegisterCustomer(customer)"), "only SpawnOne registers at the SalePoint");
            Check.True(spawner.Contains("public int IdleActiveCount") && spawner.Contains("public int IdlePooledCount") && spawner.Contains("public int ActiveCount { get { return _active.Count; } }"), "ActiveCount still the sale queue only");
            Check.True(spawner.Contains("public CustomerBrain SpawnOne()") && spawner.Contains("customer.LeaveCompleted += HandleCustomerLeft;"), "SpawnOne flow unchanged");
            string recycle = MethodBody(spawner, "public void RecycleAll()");
            Check.True(recycle.Contains("_idleActive.RemoveAt(i);") && recycle.Contains("_idlePool.Enqueue(customer);"), "RecycleAll recycles idle customers too");
            Check.True(spawner.Contains("private void HandleIdleCustomerLeft(CustomerBrain customer)"), "idle leave handler returns to the idle pool");
        }

        // ------------------------------------------------------------------ 12. pure rules source

        private static void AmbientTownRules_Source_Pure_BCL()
        {
            Type t = typeof(AmbientTownRules);
            Check.True(t.IsAbstract && t.IsSealed, "AmbientTownRules is a static class");
            string src = ReadSource("Gameplay/AI/AmbientTownRules.cs");
            string code = string.Join("\n", Array.FindAll(src.Split('\n'), line => !line.TrimStart().StartsWith("//")));
            Check.False(code.Contains("UnityEngine"), "no UnityEngine");
            Check.False(code.Contains("Underlord.Core"), "no Core dependency");
            Check.False(code.Contains("MonoBehaviour"), "not a MonoBehaviour");
            string[] forbidden = { "WorldState", "CityState", "System.Random", "new Random", "Random.", "DateTime", "Guid", "PlayerPrefs", "UnityEngine", "Console.", "Stopwatch" };
            for (int i = 0; i < forbidden.Length; i++) Check.False(code.Contains(forbidden[i]), "AmbientTownRules has no '" + forbidden[i] + "'");
        }
        // ------------------------------------------------------------------ 13. pedestrian cadence (AAA Wave 4)

        private static void AmbientTown_PedestrianCadence_Curve_Bands_Wrap_NaN()
        {
            // documented constants
            Check.Equal(0.30f, AmbientTownRules.PedestrianPhaseFallback, "fallback phase 0.30");
            Check.Equal(1f, AmbientTownRules.PedestrianReferenceDensity, "reference density 1.0");
            Check.Equal(0.20f, AmbientTownRules.PedestrianMinDensity, "min density 0.20");
            Check.Equal(2.20f, AmbientTownRules.PedestrianMaxDensity, "max density 2.20");
            Check.Equal(1.75f, AmbientTownRules.PeakClusterDensityThreshold, "peak cluster threshold 1.75");
            Check.Equal(1, AmbientTownRules.PeakClusterBonus, "peak bonus 1 cluster");
            Check.Equal(1, AmbientTownRules.PeakClusterBonusMax, "peak bonus bounded to 1");

            // busy day / dusk reference band 0.28..0.55: 1.8..2.2x density
            for (int k = 0; k <= 54; k++)
            {
                float p = 0.28f + (0.55f - 0.28f) * k / 54f;
                float d = AmbientTownRules.PedestrianDensity(p);
                Check.True(d >= 1.79f && d <= 2.21f, "busy band 0.28..0.55 density in 1.8..2.2: p=" + p + " d=" + d);
                Check.Near(d, AmbientTownRules.PedestrianCadence(p), 1e-6f, "PedestrianCadence aliases PedestrianDensity");
            }
            Check.Near(2.00f, AmbientTownRules.PedestrianDensity(0.28f), 1e-4f, "density keyframe 0.28 = 2.00");
            Check.Near(2.10f, AmbientTownRules.PedestrianDensity(0.42f), 1e-4f, "peak density 0.42 = 2.10");
            Check.Near(1.90f, AmbientTownRules.PedestrianDensity(0.55f), 1e-4f, "density keyframe 0.55 = 1.90");
            Check.True(AmbientTownRules.PedestrianDensity(0.30f) > 1.95f, "phase 0.30 (fallback) is in the busy window");

            // moderate afternoon around 0.64 (~1.15x), evening / late night 0.70..0.95: 0.2..0.35x
            Check.Near(1.15f, AmbientTownRules.PedestrianDensity(0.64f), 1e-4f, "afternoon 0.64 = 1.15");
            Check.True(AmbientTownRules.PedestrianDensity(0.60f) < AmbientTownRules.PedestrianDensity(0.55f), "afternoon is quieter than the busy evening reference");
            for (int k = 0; k <= 50; k++)
            {
                float p = 0.70f + (0.95f - 0.70f) * k / 50f;
                float d = AmbientTownRules.PedestrianDensity(p);
                Check.True(d >= 0.199f && d <= 0.351f, "quiet band 0.70..0.95 density in 0.2..0.35: p=" + p + " d=" + d);
            }
            Check.Near(0.35f, AmbientTownRules.PedestrianDensity(0.70f), 1e-4f, "evening 0.70 = 0.35");
            Check.Near(0.25f, AmbientTownRules.PedestrianDensity(0.80f), 1e-4f, "night 0.80 = 0.25");
            Check.Near(0.22f, AmbientTownRules.PedestrianDensity(0.88f), 1e-4f, "deep night 0.88 = 0.22");
            Check.Near(0.80f, AmbientTownRules.PedestrianDensity(0.00f), 1e-4f, "midnight 0.00 = 0.80");

            // periodic + deterministic + bounded over the whole day
            for (int k = 0; k < 720; k++)
            {
                float p = k / 720f;
                float d = AmbientTownRules.PedestrianDensity(p);
                Check.True(d >= AmbientTownRules.PedestrianMinDensity - 1e-5f && d <= AmbientTownRules.PedestrianMaxDensity + 1e-5f, "density bounded at p=" + p);
                Check.Near(d, AmbientTownRules.PedestrianDensity(p + 1f), 1e-4f, "period 1 (p+1) at " + p);
                Check.Near(d, AmbientTownRules.PedestrianDensity(p - 2f), 1e-4f, "period 1 (p-2) at " + p);
                Check.Equal(d, AmbientTownRules.PedestrianDensity(p), "deterministic at " + p);
                Check.Near(d, AmbientTownRules.PedestrianDensity(AmbientTownRules.Wrap01(p)), 1e-6f, "raw phase == wrapped phase");
            }

            // smooth wrapping at midnight and zero-slope keyframes (C1)
            Check.True(Math.Abs(AmbientTownRules.PedestrianDensity(0.9995f) - AmbientTownRules.PedestrianDensity(0.0005f)) < 0.01f, "continuous across midnight (0.9995 vs 0.0005)");
            Check.True(Math.Abs(AmbientTownRules.PedestrianDensity(1f - 1e-4f) - AmbientTownRules.PedestrianDensity(1e-4f)) < 0.01f, "continuous across 1.0/0.0");
            float[] keys = { 0.10f, 0.28f, 0.42f, 0.55f, 0.64f, 0.70f, 0.80f, 0.88f, 0.95f };
            for (int i = 0; i < keys.Length; i++)
            {
                float before = AmbientTownRules.PedestrianDensity(keys[i] - 0.0005f);
                float after = AmbientTownRules.PedestrianDensity(keys[i] + 0.0005f);
                Check.True(Math.Abs(after - before) < 0.01f, "no jump at keyframe " + keys[i]);
                // slope near the keyframe is ~0 on both sides (smoothstep -> C1)
                const float h = 0.0002f;
                float anchor = AmbientTownRules.PedestrianDensity(keys[i]);
                float leftSlope = (anchor - AmbientTownRules.PedestrianDensity(keys[i] - h)) / h;
                float rightSlope = (AmbientTownRules.PedestrianDensity(keys[i] + h) - anchor) / h;
                Check.True(Math.Abs(leftSlope) < 0.4f && Math.Abs(rightSlope) < 0.4f, "zero slope at keyframe " + keys[i] + " (left " + leftSlope + ", right " + rightSlope + ")");
            }

            // NaN / Infinity -> neutral reference density
            Check.Equal(1f, AmbientTownRules.PedestrianDensity(float.NaN), "NaN -> reference 1.0");
            Check.Equal(1f, AmbientTownRules.PedestrianDensity(float.PositiveInfinity), "+Inf -> 1.0");
            Check.Equal(1f, AmbientTownRules.PedestrianDensity(float.NegativeInfinity), "-Inf -> 1.0");
            Check.Equal(1f, AmbientTownRules.PedestrianCadence(float.NaN), "NaN -> 1.0 (cadence alias)");

            // IdleSpawnInterval: base / density, bounded, disabled for a bad base
            float baseInterval = 14f;
            Check.Near(baseInterval / 2.10f, AmbientTownRules.IdleSpawnInterval(0.42f, baseInterval), 1e-3f, "14 s base at peak 2.10 -> ~6.67 s");
            Check.Near(baseInterval / 0.22f, AmbientTownRules.IdleSpawnInterval(0.88f, baseInterval), 1e-2f, "14 s base deep night 0.22 -> ~63.6 s");
            Check.Near(baseInterval, AmbientTownRules.IdleSpawnInterval(float.NaN, baseInterval), 1e-4f, "NaN phase -> neutral base interval");
            Check.True(AmbientTownRules.IdleSpawnInterval(0.42f, baseInterval) < AmbientTownRules.IdleSpawnInterval(0.64f, baseInterval), "busy interval shorter than afternoon");
            Check.True(AmbientTownRules.IdleSpawnInterval(0.64f, baseInterval) < AmbientTownRules.IdleSpawnInterval(0.88f, baseInterval), "afternoon interval shorter than late night");
            for (int k = 0; k < 200; k++)
            {
                float p = k / 200f;
                float iv = AmbientTownRules.IdleSpawnInterval(p, baseInterval);
                Check.True(iv >= baseInterval / AmbientTownRules.PedestrianMaxDensity - 1e-4f && iv <= baseInterval / AmbientTownRules.PedestrianMinDensity + 1e-3f, "interval bounded at p=" + p + ": " + iv);
                Check.Near(baseInterval / AmbientTownRules.PedestrianDensity(p), iv, 1e-3f, "interval == base / density at p=" + p);
            }
            Check.Equal(0f, AmbientTownRules.IdleSpawnInterval(0.30f, 0f), "base 0 -> 0 (disabled)");
            Check.Equal(0f, AmbientTownRules.IdleSpawnInterval(0.30f, -5f), "negative base -> 0");
            Check.Equal(0f, AmbientTownRules.IdleSpawnInterval(0.30f, float.NaN), "NaN base -> 0");
            Check.Equal(0f, AmbientTownRules.IdleSpawnInterval(0.30f, float.PositiveInfinity), "Inf base -> 0");

            // MaxIdleClustersFor: base cap (+1 at peak density), bounded
            Check.Equal(2, AmbientTownRules.MaxIdleClustersFor(0.10f, 2), "early morning: base 2");
            Check.Equal(2, AmbientTownRules.MaxIdleClustersFor(0.64f, 2), "afternoon: base 2");
            Check.Equal(2, AmbientTownRules.MaxIdleClustersFor(0.85f, 2), "night: base 2");
            Check.Equal(3, AmbientTownRules.MaxIdleClustersFor(0.30f, 2), "phase 0.30: 2 + 1");
            Check.Equal(3, AmbientTownRules.MaxIdleClustersFor(0.42f, 2), "peak dusk 0.42: 2 + 1 = 3");
            Check.Equal(3, AmbientTownRules.MaxIdleClustersFor(0.55f, 2), "end of busy stretch 0.55: 3");
            Check.Equal(3, AmbientTownRules.MaxIdleClustersFor(0.42f), "default baseMax 2 -> 3 at peak");
            Check.Equal(2, AmbientTownRules.MaxIdleClustersFor(0.85f), "default baseMax 2 -> 2 at night");
            Check.Equal(0, AmbientTownRules.MaxIdleClustersFor(0.42f, 0), "base 0 (disabled) -> 0, never a bonus");
            Check.Equal(0, AmbientTownRules.MaxIdleClustersFor(0.42f, -3), "negative base -> 0");
            Check.Equal(6, AmbientTownRules.MaxIdleClustersFor(0.42f, 5), "base 5 peak -> 6");
            Check.Equal(5, AmbientTownRules.MaxIdleClustersFor(0.42f + 0f, 5) - 1, "bonus is never more than 1");
            Check.Equal(4, AmbientTownRules.MaxIdleClustersFor(float.NaN, 4), "NaN phase -> base");
            Check.Equal(4, AmbientTownRules.MaxIdleClustersFor(float.PositiveInfinity, 4), "Inf phase -> base");
            for (int k = 0; k < 200; k++)
            {
                float p = k / 200f;
                int cap = AmbientTownRules.MaxIdleClustersFor(p, 2);
                Check.True(cap == 2 || cap == 2 + AmbientTownRules.PeakClusterBonusMax, "cap is 2 or 3 at p=" + p + ": " + cap);
            }
        }

        private static void AmbientTown_Wave4_Rules_StrobeAndReact()
        {
            // cop strobe emphasis scale
            Check.Equal(1f, AmbientTownRules.CopStrobePatrolScale, "patrol strobe scale 1.0");
            Check.Equal(1.35f, AmbientTownRules.CopStrobeWantedScale, "wanted strobe scale 1.35");
            Check.Equal(1f, AmbientTownRules.StrobeScaleFor(false), "not wanted -> baseline 1.0");
            Check.Equal(1.35f, AmbientTownRules.StrobeScaleFor(true), "wanted -> emphasised 1.35");
            Check.True(AmbientTownRules.StrobeScaleFor(true) > AmbientTownRules.StrobeScaleFor(false), "wanted is strictly more emphatic");
            Check.True(AmbientTownRules.StrobeScaleFor(true) <= 2f, "emphasis bounded");
            Check.Equal(AmbientTownRules.CopStrobePatrolScale, AmbientTownRules.StrobeScaleFor(false), "false maps to the patrol constant");

            // customer reaction beat rules
            Check.Equal("react", AmbientTownRules.ReactGestureKind, "gesture kind 'react'");
            Check.True(string.Equals(NpcPresenceRules.ReactGestureKind, AmbientTownRules.ReactGestureKind, StringComparison.Ordinal), "matches the existing react gesture kind");
            string[] wild = { "big_head", "neon_glow", "hoppy", "BIG_HEAD", " Neon_Glow ", "Hoppy " };
            for (int i = 0; i < wild.Length; i++)
            {
                Check.True(AmbientTownRules.IsWildEffect(wild[i]), "wild effect: '" + wild[i] + "'");
                Check.True(AmbientTownRules.ShouldReactOnEffect(wild[i], false), "fresh apply reacts: '" + wild[i] + "'");
                Check.False(AmbientTownRules.ShouldReactOnEffect(wild[i], true), "already reacted does not repeat: '" + wild[i] + "'");
            }
            string[] calm = { null, "", "   ", "explosive", "anti_gravity", "shrinking", "bighead", "neon-glow", "hopp" };
            for (int i = 0; i < calm.Length; i++)
            {
                Check.False(AmbientTownRules.IsWildEffect(calm[i]), "not a wild effect: '" + (calm[i] ?? "<null>") + "'");
                Check.False(AmbientTownRules.ShouldReactOnEffect(calm[i], false), "no react for: '" + (calm[i] ?? "<null>") + "'");
            }
        }

        private static void AmbientTown_SourceGuards_PedestrianCadence_Spawner()
        {
            string spawner = ReadSource("Gameplay/AI/CustomerSpawner.cs");
            Check.True(spawner.Contains("private bool idleCadenceCurve = true;"), "idle cadence curve toggle defaults on");
            Check.True(spawner.Contains("private const float IdlePhaseRigRetrySeconds = 1f;"), "rig lookup retry cadence 1 s");
            Check.True(spawner.Contains("private DayNightLightingRig _idlePhaseRig;") && spawner.Contains("private float _nextIdlePhaseLookup;"), "cached rig + throttled lookup stamps");
            Check.True(spawner.Contains("public int EffectiveMaxIdleClusters") && spawner.Contains("public float EffectiveIdleSpawnInterval") && spawner.Contains("public float IdlePhase"), "cadence read-outs");
            Check.True(spawner.Contains("public bool IdleCadenceCurve"), "toggle read-out");

            string tickIdle = MethodBody(spawner, "private void TickIdleClusters(float deltaTime)");
            Check.True(tickIdle.Contains("float phase = ResolveIdlePhase();") && tickIdle.Contains("int cap = IdleClusterCapFor(phase);") && tickIdle.Contains("float interval = IdleIntervalFor(phase);"), "TickIdleClusters resolves phase -> dynamic cap + interval");
            Check.True(tickIdle.Contains("if (cap <= 0 || _idleActive.Count >= cap)"), "idle accumulator resets at the dynamic cap");
            Check.True(tickIdle.Contains("if (_idleAccumulator < interval) return;"), "idle accumulator compares against the scaled interval");
            Check.False(tickIdle.Contains("_active."), "idle tick never touches the sale list");
            Check.False(tickIdle.Contains("salePoint"), "idle tick never touches the SalePoint");

            string spawnIdle = MethodBody(spawner, "public CustomerBrain SpawnIdleClusterOne()");
            Check.True(spawnIdle.Contains("if (!idleClustersEnabled || maxIdleClusters <= 0) return null;"), "disabled / zero cap still refused");
            Check.True(spawnIdle.Contains("if (_idleActive.Count >= IdleClusterCapFor(ResolveIdlePhase())) return null;"), "SpawnIdleClusterOne guard uses the dynamic cap");
            Check.False(spawnIdle.Contains("_active."), "idle spawn never touches the sale list");
            Check.False(spawnIdle.Contains("salePoint"), "idle spawn never registers at the SalePoint");
            Check.False(spawnIdle.Contains("maxConcurrent"), "idle spawn never reads maxConcurrent");

            string capBody = MethodBody(spawner, "private int IdleClusterCapFor(float phase)");
            Check.True(capBody.Contains("if (maxIdleClusters <= 0) return 0;") && capBody.Contains("if (!idleCadenceCurve) return maxIdleClusters;") && capBody.Contains("return AmbientTownRules.MaxIdleClustersFor(phase, maxIdleClusters);"), "cap = AmbientTownRules.MaxIdleClustersFor (curve off: constant)");
            string intervalBody = MethodBody(spawner, "private float IdleIntervalFor(float phase)");
            Check.True(intervalBody.Contains("if (idleSpawnIntervalSec <= 0f) return 0f;") && intervalBody.Contains("if (!idleCadenceCurve) return idleSpawnIntervalSec;") && intervalBody.Contains("return AmbientTownRules.IdleSpawnInterval(phase, idleSpawnIntervalSec);"), "interval = AmbientTownRules.IdleSpawnInterval (curve off: constant)");
            string phaseBody = MethodBody(spawner, "private float ResolveIdlePhase()");
            Check.True(phaseBody.Contains("if (_idlePhaseRig == null && Time.time >= _nextIdlePhaseLookup)"), "rig lookup is throttled");
            Check.True(phaseBody.Contains("_nextIdlePhaseLookup = Time.time + IdlePhaseRigRetrySeconds;"), "next lookup stamp");
            Check.True(phaseBody.Contains("UnityEngine.Object.FindAnyObjectByType<DayNightLightingRig>(FindObjectsInactive.Include)"), "finds the lighting rig once (inactive included)");
            Check.True(phaseBody.Contains("return AmbientTownRules.Wrap01(_idlePhaseRig.TimeOfDay01);"), "rig TimeOfDay01 is the phase");
            Check.True(phaseBody.Contains("GameClock.HourOf(gm.State.tickIndex, gm.Config)") && phaseBody.Contains("gm.Config.hoursPerDay"), "fallback: game clock hour / hoursPerDay");
            Check.True(phaseBody.Contains("return AmbientTownRules.PedestrianPhaseFallback;"), "final fallback 0.30");
            float finds = CountOccurrencesIn(phaseBody, "FindAnyObjectByType");
            Check.Equal(1f, finds, "one rig lookup site in the phase resolver");

            // sale path / pools untouched
            Check.Equal(1, CountOccurrencesIn(spawner, "_active.Add(customer);"), "sale list only gets SpawnOne customers");
            Check.Equal(1, CountOccurrencesIn(spawner, "salePoint.RegisterCustomer(customer)"), "only SpawnOne registers at the SalePoint");
            string tick = MethodBody(spawner, "public void Tick(float deltaTime)");
            Check.False(tick.Contains("IdleSpawnInterval"), "sale cadence does not use the pedestrian curve");
            Check.True(tick.Contains("SpawnCadence.Advance(_accumulator, deltaTime, night, dayIntervalSec, nightIntervalSec, out spawn)"), "sale cadence unchanged");
            Check.True(spawner.Contains("private bool idleClustersEnabled = true;") && spawner.Contains("private int maxIdleClusters = 2;") && spawner.Contains("private float idleSpawnIntervalSec = 14f;"), "base idle tunables kept (enabled, 2, 14 s)");
        }

        private static void AmbientTown_SourceGuards_CopStrobe_Emphasis()
        {
            string cop = ReadSource("Gameplay/AI/CopBrain.cs");
            string code = string.Join("\n", Array.FindAll(cop.Split('\n'), line => !line.TrimStart().StartsWith("//")));

            Check.True(cop.Contains("private float _strobeScale;"), "remembers the attached strobe scale");
            string update = MethodBody(cop, "private void UpdateStrobe()");
            Check.True(update.Contains("bool wanted = InvestigationProbe.IsWanted();"), "wanted flag from InvestigationProbe");
            Check.True(update.Contains("bool want = State != NpcState.Leave && (State == NpcState.Work || wanted);"), "strobe on Work or wanted, never on Leave");
            Check.True(update.Contains("float scale = AmbientTownRules.StrobeScaleFor(wanted);"), "scale from the pure rule");
            Check.True(update.Contains("if (_strobe == null)\n            {\n                AttachStrobe(scale);\n            }\n            else if (scale != _strobeScale)\n            {\n                StopStrobe();\n                AttachStrobe(scale);\n            }"), "attach only when missing or when the wanted scale flips");
            Check.False(update.Contains("VfxSpawner.Attach("), "no inline attach in UpdateStrobe");
            Check.Equal(2, CountOccurrencesIn(update, "AttachStrobe(scale);"), "attach helper called from the missing and the flip branch only");
            string attach = MethodBody(cop, "private void AttachStrobe(float scale)");
            Check.True(attach.Contains("_strobeScale = scale;") && attach.Contains("_strobe = VfxSpawner.Attach(\"VFX_PoliceStrobe\", transform, strobeOffset, scale, 0f);"), "single attach helper uses the ruled scale");
            Check.True(MethodBody(cop, "private void StopStrobe()").Contains("_strobeScale = 0f;"), "stop resets the remembered scale");
            Check.Equal(1, CountOccurrencesIn(cop, "VfxSpawner.Attach("), "single strobe attach call site overall");
            // Wave 5: the wanted flag is read once in UpdateStrobe (strobe) and once at the top of
            // OnStateUpdate (patrol scan, Idle/Travel only - never Work/Leave).
            Check.Equal(2, CountOccurrencesIn(cop, "InvestigationProbe.IsWanted()"), "wanted read once per UpdateStrobe + once per patrol OnStateUpdate");
            Check.True(CountOccurrencesIn(update, "InvestigationProbe.IsWanted()") == 1, "UpdateStrobe keeps its own single wanted read");
            string scanUpdate = MethodBody(cop, "protected override void OnStateUpdate(NpcState state)");
            Check.Equal(1, CountOccurrencesIn(scanUpdate, "InvestigationProbe.IsWanted()"), "scan wanted read lives in OnStateUpdate only");
            Check.True(scanUpdate.Contains("if (state == NpcState.Idle || state == NpcState.Travel) wanted = InvestigationProbe.IsWanted();"), "wanted read only while patrolling (Idle/Travel), never Work/Leave");
            Check.True(MethodBody(cop, "protected override void OnStateEnter(NpcState state)").Contains("UpdateStrobe();"), "strobe refreshed on state enter");
            string poll = MethodBody(cop, "private void TickPresentationFx()");
            Check.True(poll.Contains("if (now >= _nextStrobePoll)") && poll.Contains("UpdateStrobe();"), "strobe refreshed on the 0.5 s poll only");
            Check.False(code.Contains("private void Update()"), "no per-frame Update in CopBrain");
            Check.False(code.Contains("GameManager"), "CopBrain never touches GameManager (pure-brain guard)");
            Check.False(code.Contains("Headlight"), "no headlight object exists on a cop (strobe is the whole emphasis)");
            Check.False(code.Contains("new GameObject") || code.Contains("AddComponent") || code.Contains("Physics."), "no new scene objects / colliders added");
            Check.False(cop.Contains("VfxSpawner.Play("), "no additional one-shot VFX added");
        }
        // ------------------------------------------------------------------ 19. Wave 5 pure rules: bar toast beat

        private static void AmbientTown_Wave5_BarToast_Rules()
        {
            // social hour window: evening [0.68 .. 0.92]
            Check.Equal(0.68f, AmbientTownRules.BarSocialStartPhase, "social window starts 0.68 (just before dusk onset 0.70)");
            Check.Equal(0.92f, AmbientTownRules.BarSocialEndPhase, "social window ends 0.92 (late evening, before deep night)");
            Check.True(AmbientTownRules.BarSocialStartPhase < AmbientTownRules.DuskOnsetPhase, "gathering begins before the dusk onset");
            Check.True(AmbientTownRules.BarSocialEndPhase < 1f && AmbientTownRules.BarSocialEndPhase > AmbientTownRules.HeadlightFullPhase, "window covers dusk into evening");
            Check.True(AmbientTownRules.IsBarSocialHour(0.68f), "0.68 in social hour");
            Check.True(AmbientTownRules.IsBarSocialHour(0.70f), "dusk onset in social hour");
            Check.True(AmbientTownRules.IsBarSocialHour(0.80f), "night onset in social hour");
            Check.True(AmbientTownRules.IsBarSocialHour(0.92f), "0.92 in social hour");
            Check.False(AmbientTownRules.IsBarSocialHour(0.679f), "0.679 before social hour");
            Check.False(AmbientTownRules.IsBarSocialHour(0.921f), "0.921 after social hour");
            Check.False(AmbientTownRules.IsBarSocialHour(0.55f), "noon is not social hour");
            Check.False(AmbientTownRules.IsBarSocialHour(0.30f), "morning is not social hour");
            Check.False(AmbientTownRules.IsBarSocialHour(0.05f), "deep night is not social hour");
            Check.False(AmbientTownRules.IsBarSocialHour(float.NaN), "NaN phase -> false");
            Check.False(AmbientTownRules.IsBarSocialHour(float.PositiveInfinity), "Infinity phase -> false");
            Check.True(AmbientTownRules.IsBarSocialHour(1.75f), "1.75 wraps to 0.75 (social hour)");

            // gestures + gating constants
            Check.Equal("sale", AmbientTownRules.BarToastLeadGestureKind, "lead gesture 'sale' (arm raise reads as raising a glass)");
            Check.Equal("acknowledge", AmbientTownRules.BarToastReplyGestureKind, "reply gesture 'acknowledge' (nod)");
            Check.Equal(2, AmbientTownRules.BarToastMinPatrons, "at least 2 clustered patrons");
            Check.True(AmbientTownRules.BarToastIntervalMin >= 10f && AmbientTownRules.BarToastIntervalMax <= 18f, "toast interval 10..18 s");
            Check.True(AmbientTownRules.BarToastIntervalMin < AmbientTownRules.BarToastIntervalMax, "interval range is a real range");
            Check.Equal(0.35f, AmbientTownRules.BarToastReplyDelay, "reply staggered 0.35 s later");
            Check.True(AmbientTownRules.BarToastPulseSec > 0f && AmbientTownRules.BarToastPulseSec < AmbientTownRules.BarToastIntervalMin, "pulse window shorter than the cooldown");
            Check.True(AmbientTownRules.BarToastPatronRange >= AmbientTownRules.ClusterPeerRange && AmbientTownRules.BarToastPatronRange <= 8f, "patron range covers the cluster spots");

            for (int venue = 0; venue < AmbientTownRules.ClusterVenueCount; venue++)
            {
                float delay = AmbientTownRules.NextBarToastDelay(venue);
                Check.True(delay >= 10f && delay <= 18f, "venue " + venue + " toast period 10..18 s: " + delay);
                Check.Equal(delay, AmbientTownRules.NextBarToastDelay(venue), "deterministic period (venue " + venue + ")");
                float offset = AmbientTownRules.BarToastOffset(venue);
                Check.True(offset >= 0f && offset < delay, "venue " + venue + " stagger offset inside one period: " + offset);
                Check.Equal(AmbientTownRules.BarToastBeat(venue, 0f), AmbientTownRules.BarToastBeat(venue, 0f), "deterministic beat");
                Check.True(AmbientTownRules.BarToastBeat(venue, -1f) == -1, "negative time -> beat -1");
                Check.True(AmbientTownRules.BarToastBeat(venue, float.NaN) == -1 && AmbientTownRules.BarToastBeat(venue, float.PositiveInfinity) == -1, "NaN/Inf time -> beat -1");
                Check.True(AmbientTownRules.BarToastBeat(venue, 0f) == 0 && AmbientTownRules.BarToastBeat(venue, delay * 2f) == 2, "beat steps once per period");

                // scan scene time: pulses only inside the social hour, one per beat, spacing == period
                int lastBeat = -1;
                float lastPulseTime = -1f;
                float pulseStart = -1f;
                int pulseCount = 0;
                float period = delay;
                for (int k = 0; k <= 12000; k++)
                {
                    float t = k * 0.01f;
                    float phase = 0.80f;
                    bool on = AmbientTownRules.BarToastCadence(venue, t, phase);
                    int beat = AmbientTownRules.BarToastBeat(venue, t);
                    if (on)
                    {
                        if (pulseStart < 0f) pulseStart = t;
                        if (beat != lastBeat)
                        {
                            if (lastBeat >= 0)
                            {
                                float gap = t - lastPulseTime;
                                Check.Near(period, gap, 0.02f, "venue " + venue + " pulse spacing == period (" + gap + ")");
                            }
                            lastBeat = beat;
                            lastPulseTime = t;
                            pulseCount++;
                        }
                    }
                    else if (pulseStart >= 0f && beat == lastBeat && t - lastPulseTime < period * 0.4f)
                    {
                        // pulse width: first off frame after a pulse started is ~BarToastPulseSec wide
                        float width = t - lastPulseTime;
                        Check.True(width >= AmbientTownRules.BarToastPulseSec - 0.02f && width <= AmbientTownRules.BarToastPulseSec + 0.02f, "pulse width == BarToastPulseSec (" + width + ")");
                        pulseStart = -1f;
                    }
                    if (t > period * 4f + 2f) break;
                }
                Check.True(pulseCount >= 4, "venue " + venue + " several pulses fire in 4 periods: " + pulseCount);
                // outside the social hour the cadence never fires
                for (int k = 0; k < 400; k++)
                {
                    float t = k * 0.07f;
                    Check.False(AmbientTownRules.BarToastCadence(venue, t, 0.40f), "no toast pulses in daytime");
                    Check.False(AmbientTownRules.BarToastCadence(venue, t, 0.10f), "no toast pulses late night");
                }
                Check.False(AmbientTownRules.BarToastCadence(venue, float.NaN, 0.80f), "NaN time -> no cadence");
                Check.False(AmbientTownRules.BarToastCadence(venue, float.PositiveInfinity, 0.80f), "Inf time -> no cadence");
                Check.False(AmbientTownRules.BarToastCadence(venue, -1f, 0.80f), "negative time -> no cadence");
                Check.False(AmbientTownRules.BarToastCadence(venue, 5f, float.NaN), "NaN phase -> no cadence");
            }
            Check.True(AmbientTownRules.NextBarToastDelay(0) != AmbientTownRules.NextBarToastDelay(1), "two venues get different periods / offsets");
            Check.True(AmbientTownRules.BarToastOffset(0) != AmbientTownRules.BarToastOffset(1), "two venues are staggered");

            // ShouldBarToast gate: >= 2 patrons, social hour, not busy
            Check.False(AmbientTownRules.ShouldBarToast(0, 0.80f, false), "0 patrons -> no toast");
            Check.False(AmbientTownRules.ShouldBarToast(1, 0.80f, false), "1 patron -> no toast (needs an audience)");
            Check.True(AmbientTownRules.ShouldBarToast(2, 0.80f, false), "2 patrons in social hour -> toast");
            Check.True(AmbientTownRules.ShouldBarToast(3, 0.72f, false), "3 patrons -> toast");
            Check.False(AmbientTownRules.ShouldBarToast(2, 0.80f, true), "busy (gesture/dialogue playing) -> no toast");
            Check.False(AmbientTownRules.ShouldBarToast(2, 0.30f, false), "daytime -> no toast");
            Check.False(AmbientTownRules.ShouldBarToast(2, float.NaN, false), "NaN phase -> no toast");
        }

        // ------------------------------------------------------------------ 20. Wave 5 pure rules: wanted cop scan

        private static void AmbientTown_Wave5_CopScan_Rules()
        {
            Check.True(AmbientTownRules.CopScanAmplitudeMinDeg >= 35f && AmbientTownRules.CopScanAmplitudeMinDeg <= 50f, "min sweep amplitude 35 deg");
            Check.True(AmbientTownRules.CopScanAmplitudeMaxDeg <= 50f && AmbientTownRules.CopScanAmplitudeMaxDeg >= 35f, "max sweep amplitude 50 deg");
            Check.True(AmbientTownRules.CopScanDurationMin >= 1.2f && AmbientTownRules.CopScanDurationMin <= 2.0f, "min pause 1.2 s");
            Check.True(AmbientTownRules.CopScanDurationMax <= 2.0f && AmbientTownRules.CopScanDurationMax >= 1.2f, "max pause 2.0 s");
            Check.True(AmbientTownRules.CopScanIntervalMin >= 6f && AmbientTownRules.CopScanIntervalMin <= 10f, "min trigger 6 s");
            Check.True(AmbientTownRules.CopScanIntervalMax <= 10f && AmbientTownRules.CopScanIntervalMax >= 6f, "max trigger 10 s");
            Check.Equal(3f, AmbientTownRules.CopScanPlayerClearance, "player clearance 3 m");

            for (int i = 0; i < 24; i++)
            {
                float interval = AmbientTownRules.CopScanInterval(i);
                float duration = AmbientTownRules.CopScanDuration(i);
                float amp = AmbientTownRules.CopScanAmplitude(i);
                Check.True(interval >= 6f && interval <= 10f, "scan " + i + " interval 6..10 s: " + interval);
                Check.True(duration >= 1.2f && duration <= 2.0f, "scan " + i + " duration 1.2..2.0 s: " + duration);
                Check.True(amp >= 35f && amp <= 50f, "scan " + i + " amplitude 35..50 deg: " + amp);
                Check.Equal(interval, AmbientTownRules.CopScanInterval(i), "deterministic interval");
                Check.Equal(duration, AmbientTownRules.CopScanDuration(i), "deterministic duration");
                Check.Equal(amp, AmbientTownRules.CopScanAmplitude(i), "deterministic amplitude");

                // trigger gate
                Check.False(AmbientTownRules.ShouldCopScan(false, true, interval + 1f, i), "not wanted -> never scan");
                Check.False(AmbientTownRules.ShouldCopScan(true, false, interval + 1f, i), "not patrolling -> never scan");
                Check.False(AmbientTownRules.ShouldCopScan(true, true, interval - 0.05f, i), "before the cooldown -> no scan");
                Check.True(AmbientTownRules.ShouldCopScan(true, true, interval, i), "at the cooldown -> scan");
                Check.True(AmbientTownRules.ShouldCopScan(true, true, interval + 3f, i), "after the cooldown -> scan");
                Check.False(AmbientTownRules.ShouldCopScan(true, true, float.NaN, i), "NaN elapsed -> no scan");

                // continue gate
                Check.False(AmbientTownRules.ShouldContinueCopScan(false, 99f, duration * 0.5f, duration), "wanted cleared -> yield");
                Check.False(AmbientTownRules.ShouldContinueCopScan(true, 1.5f, duration * 0.5f, duration), "player close -> yield");
                Check.False(AmbientTownRules.ShouldContinueCopScan(true, 3f, duration * 0.5f, duration), "player at clearance -> yield");
                Check.True(AmbientTownRules.ShouldContinueCopScan(true, 3.01f, duration * 0.5f, duration), "player beyond clearance -> keep scanning");
                Check.True(AmbientTownRules.ShouldContinueCopScan(true, float.NaN, duration * 0.5f, duration), "no player (NaN distance) -> keep scanning");
                Check.False(AmbientTownRules.ShouldContinueCopScan(true, 99f, duration, duration), "elapsed >= duration -> done");
                Check.False(AmbientTownRules.ShouldContinueCopScan(true, 99f, 0.1f, 0f), "zero duration -> false");

                // yaw envelope: 0 -> +amp -> 0 -> -amp -> 0
                float maxSeen = 0f;
                float minSeen = 0f;
                for (int k = 0; k <= 100; k++)
                {
                    float u = k / 100f;
                    float yaw = AmbientTownRules.CopScanYaw(duration * u, duration, amp);
                    Check.True(Math.Abs(yaw) <= amp + 1e-3f, "yaw stays within +/- amplitude");
                    if (yaw > maxSeen) maxSeen = yaw;
                    if (yaw < minSeen) minSeen = yaw;
                    float mirror = AmbientTownRules.CopScanYaw(duration * (1f - u), duration, amp);
                    Check.Near(-yaw, mirror, 1e-3f, "sweep is antisymmetric around mid-pause");
                }
                Check.Near(0f, AmbientTownRules.CopScanYaw(0f, duration, amp), 1e-4f, "yaw starts at 0");
                Check.Near(0f, AmbientTownRules.CopScanYaw(duration, duration, amp), 1e-4f, "yaw ends at 0");
                Check.Near(amp, AmbientTownRules.CopScanYaw(duration * 0.25f, duration, amp), 1e-3f, "yaw +amp at 1/4");
                Check.Near(0f, AmbientTownRules.CopScanYaw(duration * 0.5f, duration, amp), 1e-3f, "yaw 0 at 1/2");
                Check.Near(-amp, AmbientTownRules.CopScanYaw(duration * 0.75f, duration, amp), 1e-3f, "yaw -amp at 3/4");
                Check.Near(amp, maxSeen, 1e-2f, "peak reaches +amplitude");
                Check.Near(-amp, minSeen, 1e-2f, "trough reaches -amplitude");
            }
            Check.Near(0f, AmbientTownRules.CopScanYaw(-0.1f, 1.5f, 40f), 1e-5f, "negative elapsed -> 0");
            Check.Near(0f, AmbientTownRules.CopScanYaw(1.6f, 1.5f, 40f), 1e-5f, "past duration -> 0");
            Check.Near(0f, AmbientTownRules.CopScanYaw(0.5f, 0f, 40f), 1e-5f, "zero duration -> 0");
            Check.Near(0f, AmbientTownRules.CopScanYaw(float.NaN, 1.5f, 40f), 1e-5f, "NaN elapsed -> 0");
            Check.Near(0f, AmbientTownRules.CopScanYaw(0.5f, 1.5f, float.NaN), 1e-5f, "NaN amplitude -> 0");
            Check.True(AmbientTownRules.CopScanInterval(0) != AmbientTownRules.CopScanInterval(1) || AmbientTownRules.CopScanDuration(0) != AmbientTownRules.CopScanDuration(1), "scan sequence varies per index");
        }

        // ------------------------------------------------------------------ 21. Wave 5 pure rules: landmark clearance

        private static void AmbientTown_Wave5_LandmarkAvoidance_Rules()
        {
            Check.Equal(1.2f, AmbientTownRules.LandmarkClearanceRadius, "landmark clearance 1.2 m");
            float ox, oz;

            // outside the radius: unchanged
            Check.False(AmbientTownRules.AvoidLandmarkPoint(5f, 0f, 0f, 0f, 1.2f, out ox, out oz), "outside radius -> no move");
            Check.Near(5f, ox, 1e-5f, "outside x unchanged");
            Check.Near(0f, oz, 1e-5f, "outside z unchanged");
            Check.False(AmbientTownRules.AvoidLandmarkPoint(1.2f, 0f, 0f, 0f, 1.2f, out ox, out oz), "exactly on the radius -> no move");

            // inside: pushed radially out to exactly the radius
            Check.True(AmbientTownRules.AvoidLandmarkPoint(0.3f, 0f, 0f, 0f, 1.2f, out ox, out oz), "inside radius -> pushed");
            Check.Near(1.2f, ox, 1e-4f, "pushed to radius along +X");
            Check.Near(0f, oz, 1e-4f, "pushed stays on the axis");
            Check.True(AmbientTownRules.AvoidLandmarkPoint(0f, -0.4f, 0f, 0f, 1.2f, out ox, out oz), "inside on -Z -> pushed");
            Check.Near(0f, ox, 1e-4f, "x stays 0");
            Check.Near(-1.2f, oz, 1e-4f, "pushed to -Z radius");
            Check.True(AmbientTownRules.AvoidLandmarkPoint(10.5f, 10.5f, 10f, 10f, 1.2f, out ox, out oz), "diagonal inside -> pushed");
            Check.Near(1.2f, AmbientTownRules.PlanarDistance(ox, oz, 10f, 10f), 1e-3f, "diagonal push distance == radius");

            // coincident: deterministic +Z push
            Check.True(AmbientTownRules.AvoidLandmarkPoint(3f, 3f, 3f, 3f, 1.2f, out ox, out oz), "coincident -> deterministic push");
            Check.Near(3f, ox, 1e-5f, "coincident x stays");
            Check.Near(4.2f, oz, 1e-4f, "coincident pushed +Z by radius");

            // bad inputs: unchanged, false
            Check.False(AmbientTownRules.AvoidLandmarkPoint(0.1f, 0f, 0f, 0f, 0f, out ox, out oz), "zero radius -> no move");
            Check.False(AmbientTownRules.AvoidLandmarkPoint(0.1f, 0f, 0f, 0f, -1f, out ox, out oz), "negative radius -> no move");
            Check.Near(0.1f, ox, 1e-5f, "bad radius x unchanged");
            Check.False(AmbientTownRules.AvoidLandmarkPoint(float.NaN, 0f, 0f, 0f, 1.2f, out ox, out oz), "NaN point -> no move");
            Check.False(AmbientTownRules.AvoidLandmarkPoint(0.1f, 0f, 0f, 0f, float.NaN, out ox, out oz), "NaN radius -> no move");
            Check.False(AmbientTownRules.AvoidLandmarkPoint(0.1f, 0f, 0f, 0f, float.PositiveInfinity, out ox, out oz), "Inf radius -> no move");

            // list variant: null / empty / count 0 -> unchanged; sequential pushes work
            Check.False(AmbientTownRules.ClearLandmarks(0.5f, 0f, null, null, 1, 1.2f, out ox, out oz), "null arrays -> no move");
            float[] lx = { 0f, 10f };
            float[] lz = { 0f, 0f };
            Check.False(AmbientTownRules.ClearLandmarks(0.5f, 0f, lx, lz, 0, 1.2f, out ox, out oz), "count 0 -> no move");
            Check.True(AmbientTownRules.ClearLandmarks(0.5f, 0f, lx, lz, 2, 1.2f, out ox, out oz), "inside landmark 0 -> moved");
            Check.Near(1.2f, ox, 1e-4f, "cleared to radius of landmark 0");
            Check.False(AmbientTownRules.ClearLandmarks(5f, 5f, lx, lz, 2, 1.2f, out ox, out oz), "clear of both -> no move");
            Check.Near(5f, ox, 1e-5f, "clear x unchanged");
            float[] bigX = new float[5];
            float[] bigZ = new float[5];
            for (int i = 0; i < 5; i++) { bigX[i] = 0f; bigZ[i] = 0f; }
            Check.True(AmbientTownRules.ClearLandmarks(0f, 0f, bigX, bigZ, 5, 1.2f, out ox, out oz), "coincident list -> moved");
            Check.True(AmbientTownRules.PlanarDistance(ox, oz, 0f, 0f) >= 1.2f - 1e-3f, "cleared point is at least the radius away");
            Check.False(AmbientTownRules.ClearLandmarks(0.1f, 0f, lx, lz, 2, float.NaN, out ox, out oz), "NaN radius -> no move");

            // venue door anchors from both scenes clear the current cluster spots (no-op wiring)
            float[] anchorsX = { 27.2f, 46.0f };
            float[] anchorsZ = { 23.1f, 22.03f };
            for (int venue = 0; venue < AmbientTownRules.ClusterVenueCount; venue++)
            {
                for (int slot = 0; slot < AmbientTownRules.ClusterSpotCount; slot++)
                {
                    float sx, sz;
                    Check.True(AmbientTownRules.ClusterSpot(venue, slot, anchorsX[venue], anchorsZ[venue], out sx, out sz), "cluster spot resolves");
                    Check.False(AmbientTownRules.ClearLandmarks(sx, sz, anchorsX, anchorsZ, 2, AmbientTownRules.LandmarkClearanceRadius, out ox, out oz), "cluster spot (venue " + venue + " slot " + slot + ") already clear of door anchors");
                }
            }
        }

        // ------------------------------------------------------------------ 22. Wave 5 source guards: bar toast beat

        private static void AmbientTown_SourceGuards_Wave5_BarToast()
        {
            string customer = ReadSource("Gameplay/AI/CustomerBrain.cs");
            string cCode = string.Join("\n", Array.FindAll(customer.Split('\n'), line => !line.TrimStart().StartsWith("//")));

            Check.True(customer.Contains("public bool TryPlayToastLead()"), "TryPlayToastLead API");
            string lead = MethodBody(customer, "public bool TryPlayToastLead()");
            Check.True(lead.Contains("if (_clusterPhase != 2) return false;"), "lead toast only while dwelling at the cluster spot");
            Check.True(lead.Contains("return PlayClusterGesture(AmbientTownRules.BarToastLeadGestureKind);"), "lead raises the glass with the ruled gesture");
            Check.True(customer.Contains("public void ScheduleToastReply()"), "ScheduleToastReply API");
            string reply = MethodBody(customer, "public void ScheduleToastReply()");
            Check.True(reply.Contains("if (_clusterPhase != 2) return;") && reply.Contains("_toastReplyLeft = AmbientTownRules.BarToastReplyDelay;"), "reply scheduled only while dwelling");
            string gesture = MethodBody(customer, "private bool PlayClusterGesture(string kind)");
            Check.True(gesture.Contains("_clusterVisual = GetComponentInChildren<ProceduralCharacter>(true);"), "cached body lookup for toast gestures");
            Check.True(gesture.Contains("if (_clusterVisual == null) return false;") && gesture.Contains("if (_clusterVisual.IsPlayingGesture) return false;"), "toast gesture null-safe + never interrupts dialogue/reaction/gesture");
            Check.True(gesture.Contains("return _clusterVisual.PlayGesture(kind);"), "plays the gesture through the body animator");
            Check.False(gesture.Contains("GetComponent<NpcCharacterPresenter>()"), "presenter untouched");
            string dwell = MethodBody(customer, "private void UpdateIdleCluster()");
            Check.True(dwell.Contains("_toastReplyLeft -= TickDelta;") && dwell.Contains("PlayClusterGesture(AmbientTownRules.BarToastReplyGestureKind);"), "dwell counts down and plays the reply gesture");
            Check.True(MethodBody(customer, "private void ResetClusterState()").Contains("_toastReplyLeft = 0f;"), "cluster reset clears the pending reply");
            Check.True(MethodBody(customer, "public void BeginIdleCluster(Vector3 spot, Vector3 facePoint, Transform leavePoint, int hash, bool hasPeer)").Contains("_toastReplyLeft = 0f;"), "new cluster stay clears any pending reply");
            Check.False(cCode.Contains("WorldState") || cCode.Contains("CityState"), "toast beat never touches WorldState/CityState");
            Check.False(cCode.Contains("System.Random") || cCode.Contains("DateTime") || cCode.Contains("Guid"), "no dice/clocks in CustomerBrain");

            string spawner = ReadSource("Gameplay/AI/CustomerSpawner.cs");
            string tick = MethodBody(spawner, "public void Tick(float deltaTime)");
            Check.True(tick.Contains("TickBarToasts();"), "Tick drives the bar toast beat");
            int idleCall = tick.IndexOf("TickIdleClusters(deltaTime);", StringComparison.Ordinal);
            int toastCall = tick.IndexOf("TickBarToasts();", StringComparison.Ordinal);
            int saleGuard = tick.IndexOf("if (salePoint == null || spawnPoints == null", StringComparison.Ordinal);
            Check.True(idleCall > 0 && toastCall > idleCall && saleGuard > toastCall, "toast tick runs after idle clusters, before the sale-source guard");
            Check.True(spawner.Contains("private void TickBarToasts()"), "TickBarToasts exists");
            string toast = MethodBody(spawner, "private void TickBarToasts()");
            Check.True(toast.Contains("if (!idleClustersEnabled || _idleActive.Count < AmbientTownRules.BarToastMinPatrons) return;"), "toast tick cheap-skip when disabled or < 2 idles");
            Check.True(toast.Contains("float phase = ResolveIdlePhase();") && toast.Contains("if (!AmbientTownRules.IsBarSocialHour(phase)) return;"), "social-hour gate from the pure rule");
            Check.True(toast.Contains("if (!AmbientTownRules.BarToastCadence(venue, now, phase)) continue;"), "per-venue deterministic cadence");
            Check.True(toast.Contains("int beat = AmbientTownRules.BarToastBeat(venue, now);"), "beat index latched");
            Check.True(toast.Contains("if (beat < 0 || _barToastLastBeat[venue] == beat) continue;"), "one toast per beat pulse (cooldown)");
            Check.True(toast.Contains("!patron.IsClusterDwelling") && toast.Contains("AmbientTownRules.PlanarDistance(spot.x, spot.z, anchorX, anchorZ) > AmbientTownRules.BarToastPatronRange"), "counts only dwelling clustered patrons near the venue anchor");
            Check.True(toast.Contains("if (patrons < AmbientTownRules.BarToastMinPatrons) continue;"), "at least 2 patrons required");
            Check.True(toast.Contains("if (AmbientTownRules.ShouldBarToast(patrons, phase, false))"), "gate from the pure rule");
            Check.True(toast.Contains("if (patron.TryPlayToastLead()) lead = patron;"), "one lead patron raises (skips gesturing bodies)");
            Check.True(toast.Contains("patron.ScheduleToastReply();"), "neighbours answer 0.35 s later");
            Check.True(toast.Contains("_barToastLastBeat[venue] = beat;"), "beat latched after evaluation");
            Check.False(toast.Contains("salePoint") || toast.Contains("_active."), "toast tick never touches the sale queue");
            Check.False(toast.Contains("GameObject.Find") || toast.Contains("FindAnyObjectByType") || toast.Contains("GetComponent"), "no per-frame lookups in the toast tick");
            Check.False(toast.Contains("new GameObject") || toast.Contains("AddComponent") || toast.Contains("VfxSpawner"), "no new scene objects / VFX from the toast beat");
            Check.True(MethodBody(spawner, "private void EnsureClusterVenues()").Contains("_barToastLastBeat[i] = int.MinValue;"), "beat latches initialised to -1-equivalent (never beat 0 at start)");

            // landmark clearance wiring
            string spawnIdle = MethodBody(spawner, "public CustomerBrain SpawnIdleClusterOne()");
            Check.True(spawnIdle.Contains("AmbientTownRules.ClearLandmarks(spotX, spotZ, _clusterLandmarkX, _clusterLandmarkZ, _clusterLandmarkCount, AmbientTownRules.LandmarkClearanceRadius, out clearX, out clearZ)"), "cluster spot cleared against the venue door anchors");
            Check.True(spawnIdle.Contains("spotX = clearX;") && spawnIdle.Contains("spotZ = clearZ;"), "cleared spot applied");
            string venues = MethodBody(spawner, "private void EnsureClusterVenues()");
            Check.True(venues.Contains("_clusterLandmarkCount = 0;") && venues.Contains("_clusterLandmarkX[_clusterLandmarkCount] = p.x;"), "door anchors collected once as landmark anchors");
            Check.Equal(1, CountOccurrencesIn(spawner, "_active.Add(customer);"), "sale list only gets SpawnOne customers");
            Check.Equal(1, CountOccurrencesIn(spawner, "salePoint.RegisterCustomer(customer)"), "only SpawnOne registers at the SalePoint");
        }

        // ------------------------------------------------------------------ 23. Wave 5 source guards: wanted cop scan

        private static void AmbientTown_SourceGuards_Wave5_CopScan()
        {
            string cop = ReadSource("Gameplay/AI/CopBrain.cs");
            string code = string.Join("\n", Array.FindAll(cop.Split('\n'), line => !line.TrimStart().StartsWith("//")));

            Check.True(cop.Contains("private bool _scanning;") && cop.Contains("private int _scanIndex;") && cop.Contains("private float _sinceScan;"), "scan state fields");
            Check.True(cop.Contains("private float scanYieldRange = AmbientTownRules.CopScanPlayerClearance;"), "scan yield range defaults to the rule (3 m)");
            string update = MethodBody(cop, "protected override void OnStateUpdate(NpcState state)");
            Check.True(update.Contains("if (state == NpcState.Idle || state == NpcState.Travel) wanted = InvestigationProbe.IsWanted();"), "wanted read only in patrol states");
            string idleCase = update.Substring(update.IndexOf("case NpcState.Idle:", StringComparison.Ordinal));
            idleCase = idleCase.Substring(0, idleCase.IndexOf("case NpcState.Travel:", StringComparison.Ordinal));
            Check.True(idleCase.Contains("if (WaypointCount == 0)") && idleCase.Contains("if (UpdateWantedScan(wanted)) break;"), "scan hooks into the waypoint Idle pause only");
            Check.True(idleCase.IndexOf("if (UpdateWantedScan(wanted)) break;", StringComparison.Ordinal) > idleCase.IndexOf("if (WaypointCount == 0)", StringComparison.Ordinal), "scan skipped when the cop has no route");
            string workCase = update.Substring(update.IndexOf("case NpcState.Work:", StringComparison.Ordinal));
            workCase = workCase.Substring(0, workCase.IndexOf("case NpcState.Leave:", StringComparison.Ordinal));
            Check.False(workCase.Contains("Scan"), "Work (stop / arrest) never runs or interrupts the scan");
            Check.True(workCase.Contains("if (StateTime >= stopDurationSec) ChangeState(NpcState.Idle);"), "Work stop duration unchanged");
            string travelCase = update.Substring(update.IndexOf("case NpcState.Travel:", StringComparison.Ordinal));
            travelCase = travelCase.Substring(0, travelCase.IndexOf("case NpcState.Work:", StringComparison.Ordinal));
            Check.True(travelCase.Contains("_sinceScan = wanted ? _sinceScan + TickDelta : 0f;"), "patrol clock accumulates in Travel");
            Check.False(travelCase.Contains("ApplyScanYaw") || travelCase.Contains("BeginScan"), "scan sweep never starts while walking");

            string scan = MethodBody(cop, "private bool UpdateWantedScan(bool wanted)");
            Check.True(scan.Contains("AmbientTownRules.ShouldContinueCopScan(wanted, playerDistance, _scanElapsed, _scanDuration, scanYieldRange)"), "continue gate from the pure rule (yields on wanted clear / player close)");
            Check.True(scan.Contains("AmbientTownRules.CopScanYaw(_scanElapsed, _scanDuration, _scanAmplitude)"), "sweep yaw from the pure rule");
            Check.True(scan.Contains("AmbientTownRules.ShouldCopScan(true, true, _sinceScan, _scanIndex)"), "trigger gate from the pure rule");
            Check.True(scan.Contains("if (!wanted)") && scan.Contains("_sinceScan = 0f;"), "cooldown resets when wanted clears");
            Check.False(scan.Contains("GameManager") || scan.Contains("VfxSpawner") || scan.Contains("new "), "scan logic pure presentation, no state writes / VFX");
            Check.True(cop.Contains("_scanDuration = AmbientTownRules.CopScanDuration(_scanIndex);") && cop.Contains("_scanAmplitude = AmbientTownRules.CopScanAmplitude(_scanIndex);"), "scan duration / amplitude rolled deterministically per scan index");
            string yaw = MethodBody(cop, "private void ApplyScanYaw(float yaw)");
            Check.True(yaw.Contains("_scanPivot.localRotation = _scanPivotBase * Quaternion.Euler(0f, yaw, 0f);"), "additive local rotation on the visual pivot (root / NavMeshAgent untouched)");
            Check.False(yaw.Contains("transform.position") || yaw.Contains("SetDestination"), "scan never fights root navigation");
            string end = MethodBody(cop, "private void EndScan(bool complete)");
            Check.True(end.Contains("if (_scanPivot != null) _scanPivot.localRotation = _scanPivotBase;"), "pivot rotation restored on exit");
            Check.True(end.Contains("if (complete) _scanIndex = _scanIndex < int.MaxValue ? _scanIndex + 1 : 0;"), "scan sequence advances only on completion");
            Check.True(MethodBody(cop, "private void ResolveScanPivot()").Contains("else if (transform.childCount > 0) _scanPivot = transform.GetChild(0);"), "pivot is the character child (scanVisual override, else first child, else root)");
            Check.True(MethodBody(cop, "protected override void OnStateExit(NpcState state)").Contains("if (state == NpcState.Idle && _scanning) EndScan(false);"), "scan cancelled on Idle exit");
            Check.True(MethodBody(cop, "public void PreparePatrol(Transform exit, int waypointIndexOverride = -1)").Contains("if (_scanning) EndScan(false);"), "pool reuse cancels any active scan");
            Check.False(code.Contains("GameManager"), "CopBrain never touches GameManager (pure-brain guard)");
            Check.False(code.Contains("private void Update()"), "no per-frame Update added");
            Check.False(code.Contains("new GameObject") || code.Contains("AddComponent") || code.Contains("Physics."), "no new scene objects added for the scan");
            Check.False(cop.Contains("VfxSpawner.Play("), "scan adds no VFX");
            Check.False(cop.Contains("Quaternion.LookRotation"), "no snap rotation");
        }

    }
}
