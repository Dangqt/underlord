using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Street-level dressing for the dense Ashford Grand Town plan (GrandTownLayout):
    ///   - street trees on both sides of every non-alley street (alternating sides, 16..21 m apart, 3 size variants);
    ///   - bushes, planters and hedge strips along the back edge of the sidewalks;
    ///   - traffic signals (corner pole + 3-colour emissive head) and zebra crosswalks at every intersection of two
    ///     streets with width >= 10 m (one unique intersection per crossing, legs clipped to road width - 2 m);
    ///   - benches, fire hydrants, trash cans, US-style mailboxes and street-name poles on the sidewalks;
    ///   - primitive parked classic cars along the curb lane (body, cabin, glass band, 4 wheels, head/tail lights);
    ///   - a bounded number of low picket / iron fence runs at block corners.
    ///
    /// Everything is placed at world coordinates under the parent, deterministic from the layout and seed (local
    /// Hash01, never UnityEngine.Random), built from primitives with materials cached by colour / emissive and
    /// registered once in owned. Sidewalk props sit on the raised sidewalk top (y = 0.10) on sidewalk strips that
    /// actually exist (the same cut rule GrandTownBuilder uses for its slabs); stripes / cars sit on the road top
    /// (0.03 .. 0.045). Nothing is placed in places (plazas / park / water / pier), inside layout.buildings, inside
    /// scheme lots, within 3 m of rework sites (authored shop fronts stay free) or on district gate pillars / arches.
    /// Colliders only on solid props: car bodies, hydrants, bench seats, traffic-signal poles. No Light components,
    /// no Update loops, no per-frame allocations.
    /// </summary>
    public static class TownStreetFurniture
    {
        private const float SidewalkTopY = 0.10f;
        private const float RoadTopY = 0.03f;
        private const float SidewalkWidth = 2.0f;
        private const float StripeTopY = 0.045f;
        private const float ReworkClearance = 3.0f;
        private const int MaxFenceRuns = 30;

        private struct GateInfo
        {
            public float x, z, cos, sin, halfCorridor;
        }

        private sealed class Ctx
        {
            public Transform root;
            public GrandTownLayout L;
            public List<Material> owned;
            public Shader lit, glow;
            public int seed;

            public readonly Dictionary<int, Material> litCache = new Dictionary<int, Material>();
            public readonly Dictionary<int, Material> glowCache = new Dictionary<int, Material>();
            public readonly List<GateInfo> gates = new List<GateInfo>();

            // Per street * 2 (side -1 -> slot 0, side +1 -> slot 1): along-track position + half footprint of
            // everything already standing on that sidewalk side (builder lamps / signs, signals, trees, props).
            public List<Vector2>[] occ;

            public Material bark, leafA, leafB, leafC, bush, hedge, planterStone, wood, iron, picket;
            public Material hydrantRed, trashDark, mailBlue, white, signGreen, housing, glass, tire;
            public Material[] carBody;
            public Material sigRedOn, sigRedOff, sigAmberOff, sigGreenOn, sigGreenOff, headlight, taillight;

            public int interCount;
            public float[] interX, interZ, interHalfEW, interHalfNS;

            public int trees, greenery, signals, crosswalkLegs, stripes, benches, hydrants, trashCans, mailboxes, namePoles, cars, fences, prims;
        }

        // ------------------------------------------------------------------ entry point

        /// <summary>
        /// Adds street furniture for the whole plan under <paramref name="parent"/> (world coordinates).
        /// Deterministic: the same layout + seed produce the same objects at the same positions.
        /// </summary>
        public static void Build(Transform parent, GrandTownLayout layout, List<Material> owned, int seed)
        {
            if (parent == null || layout == null || layout.streets == null) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            if (lit == null) return;
            Shader glow = Shader.Find("Underlord/EmissiveGlow");
            if (glow == null) glow = lit;

            Ctx c = new Ctx();
            c.L = layout;
            c.owned = owned;
            c.lit = lit;
            c.glow = glow;
            c.seed = seed;
            int n = layout.streets.Count;

            GameObject rootGo = new GameObject("Grand_StreetFurniture");
            c.root = rootGo.transform;
            c.root.SetParent(parent, false);
            c.root.localPosition = Vector3.zero;
            c.root.localRotation = Quaternion.identity;

            InitMaterials(c);
            InitGates(c);
            InitIntersections(c);

            c.occ = new List<Vector2>[n * 2];
            for (int i = 0; i < n * 2; i++) c.occ[i] = new List<Vector2>();

            Transform signalsRoot = Group(c.root, "Signals", Vector3.zero, 0f);
            Transform crossRoot = Group(c.root, "Crosswalks", Vector3.zero, 0f);
            Transform treesRoot = Group(c.root, "Trees", Vector3.zero, 0f);
            Transform furnRoot = Group(c.root, "Furniture", Vector3.zero, 0f);
            Transform greenRoot = Group(c.root, "Greenery", Vector3.zero, 0f);
            Transform carsRoot = Group(c.root, "ParkedCars", Vector3.zero, 0f);
            Transform fenceRoot = Group(c.root, "Fences", Vector3.zero, 0f);

            // Occupancy first (builder lamps / street signs from GrandTownBuilder, then our traffic signals), so
            // trees and furniture never land on top of them.
            for (int i = 0; i < n; i++)
            {
                StreetSpec s = layout.streets[i];
                if (s.kind == StreetKind.Alley) continue;
                SeedBuilderOccupancy(c, s, i);
            }
            BuildSignals(c, signalsRoot);

            for (int i = 0; i < n; i++)
            {
                StreetSpec s = layout.streets[i];
                if (s.kind == StreetKind.Alley) continue;
                BuildTrees(c, treesRoot, i);
                BuildFurniture(c, furnRoot, i);
                BuildGreenery(c, greenRoot, i);
            }

            BuildCrosswalks(c, crossRoot);

            for (int i = 0; i < n; i++)
            {
                StreetSpec s = layout.streets[i];
                if (s.kind == StreetKind.Alley) continue;
                BuildCars(c, carsRoot, i);
            }

            BuildFences(c, fenceRoot);

            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[TownStreetFurniture] built: {0} trees, {1} greenery, {2} signals, {3} crosswalk legs ({4} stripes), {5} benches, {6} hydrants, {7} trash cans, {8} mailboxes, {9} street-name poles, {10} parked cars, {11} fence runs, {12} primitives",
                c.trees, c.greenery, c.signals, c.crosswalkLegs, c.stripes, c.benches, c.hydrants, c.trashCans,
                c.mailboxes, c.namePoles, c.cars, c.fences, c.prims));
        }

        // ------------------------------------------------------------------ deterministic hash

        private static float Hash01(int a, int b, int s)
        {
            unchecked
            {
                int h = a * 73856093 ^ b * 19349663 ^ s * 83492791;
                h ^= h >> 13; h *= 1274126177; h ^= h >> 16;
                return (h & 0xffff) / 65535f;
            }
        }

        // ------------------------------------------------------------------ materials

        private static int PackColor(Color col)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(col.r * 255f), 0, 255);
            int g = Mathf.Clamp(Mathf.RoundToInt(col.g * 255f), 0, 255);
            int b = Mathf.Clamp(Mathf.RoundToInt(col.b * 255f), 0, 255);
            return (r << 16) | (g << 8) | b;
        }

        private static Material LitMat(Ctx c, Color col, float metal, float smooth)
        {
            int key;
            unchecked
            {
                key = (PackColor(col) << 8) | Mathf.Clamp(Mathf.RoundToInt(smooth * 9f), 0, 9);
            }
            if (c.litCache.TryGetValue(key, out Material cached)) return cached;
            if (c.lit == null) return null;
            Material m = new Material(c.lit);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            else if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (c.owned != null) c.owned.Add(m);
            c.litCache[key] = m;
            return m;
        }

        private static Material GlowMat(Ctx c, Color col, float intensity)
        {
            int key = PackColor(col) * 16 + Mathf.Clamp(Mathf.RoundToInt(intensity * 4f), 0, 15);
            if (c.glowCache.TryGetValue(key, out Material cached)) return cached;
            if (c.glow == null) return null;
            Material m = new Material(c.glow);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", col * intensity);
            }
            if (c.owned != null) c.owned.Add(m);
            c.glowCache[key] = m;
            return m;
        }

        private static void InitMaterials(Ctx c)
        {
            c.bark = LitMat(c, new Color(0.30f, 0.21f, 0.14f), 0.02f, 0.16f);
            c.leafA = LitMat(c, new Color(0.16f, 0.38f, 0.17f), 0.02f, 0.20f);
            c.leafB = LitMat(c, new Color(0.22f, 0.44f, 0.18f), 0.02f, 0.22f);
            c.leafC = LitMat(c, new Color(0.32f, 0.46f, 0.16f), 0.02f, 0.22f);
            c.bush = LitMat(c, new Color(0.18f, 0.36f, 0.18f), 0.02f, 0.20f);
            c.hedge = LitMat(c, new Color(0.13f, 0.30f, 0.15f), 0.02f, 0.18f);
            c.planterStone = LitMat(c, new Color(0.52f, 0.50f, 0.45f), 0.05f, 0.25f);
            c.wood = LitMat(c, new Color(0.42f, 0.27f, 0.15f), 0.04f, 0.38f);
            c.iron = LitMat(c, new Color(0.10f, 0.11f, 0.12f), 0.65f, 0.42f);
            c.picket = LitMat(c, new Color(0.86f, 0.84f, 0.78f), 0.02f, 0.25f);
            c.hydrantRed = LitMat(c, new Color(0.74f, 0.12f, 0.10f), 0.20f, 0.45f);
            c.trashDark = LitMat(c, new Color(0.13f, 0.15f, 0.14f), 0.35f, 0.40f);
            c.mailBlue = LitMat(c, new Color(0.10f, 0.25f, 0.58f), 0.25f, 0.48f);
            c.white = LitMat(c, new Color(0.90f, 0.90f, 0.88f), 0.00f, 0.20f);
            c.signGreen = LitMat(c, new Color(0.08f, 0.33f, 0.20f), 0.05f, 0.30f);
            c.housing = LitMat(c, new Color(0.10f, 0.11f, 0.10f), 0.30f, 0.35f);
            c.glass = LitMat(c, new Color(0.10f, 0.16f, 0.20f), 0.30f, 0.90f);
            c.tire = LitMat(c, new Color(0.06f, 0.06f, 0.07f), 0.00f, 0.15f);

            c.carBody = new Material[6];
            c.carBody[0] = LitMat(c, new Color(0.45f, 0.12f, 0.13f), 0.35f, 0.72f); // maroon
            c.carBody[1] = LitMat(c, new Color(0.10f, 0.42f, 0.42f), 0.35f, 0.72f); // teal
            c.carBody[2] = LitMat(c, new Color(0.82f, 0.76f, 0.60f), 0.30f, 0.72f); // cream
            c.carBody[3] = LitMat(c, new Color(0.36f, 0.40f, 0.20f), 0.30f, 0.72f); // olive
            c.carBody[4] = LitMat(c, new Color(0.12f, 0.20f, 0.42f), 0.35f, 0.72f); // navy
            c.carBody[5] = LitMat(c, new Color(0.62f, 0.33f, 0.16f), 0.40f, 0.74f); // copper

            c.sigRedOn = GlowMat(c, new Color(1.00f, 0.14f, 0.10f), 2.6f);
            c.sigRedOff = GlowMat(c, new Color(1.00f, 0.14f, 0.10f), 0.45f);
            c.sigAmberOff = GlowMat(c, new Color(1.00f, 0.62f, 0.08f), 0.40f);
            c.sigGreenOn = GlowMat(c, new Color(0.20f, 1.00f, 0.42f), 2.4f);
            c.sigGreenOff = GlowMat(c, new Color(0.20f, 1.00f, 0.42f), 0.40f);
            c.headlight = GlowMat(c, new Color(1.00f, 0.93f, 0.72f), 2.2f);
            c.taillight = GlowMat(c, new Color(1.00f, 0.16f, 0.10f), 2.0f);
        }

        // ------------------------------------------------------------------ layout precomputation

        private static void InitGates(Ctx c)
        {
            GrandTownLayout L = c.L;
            for (int i = 0; i < L.districts.Count; i++)
            {
                DistrictSpec d = L.districts[i];
                if (d.unlockLevel <= 1) continue; // no arch for the open starting districts (GrandTownBuilder.BuildGates)
                float span = Mathf.Max(6f, d.gateSpan);
                float corridor = span + 2f * SidewalkWidth;
                float rad = d.gateYaw * Mathf.Deg2Rad;
                GateInfo g;
                g.x = d.gateX;
                g.z = d.gateZ;
                g.cos = Mathf.Cos(rad);
                g.sin = Mathf.Sin(rad);
                g.halfCorridor = corridor * 0.5f;
                c.gates.Add(g);
            }
        }

        private static void InitIntersections(Ctx c)
        {
            List<StreetSpec> st = c.L.streets;
            int cap = st.Count * st.Count;
            c.interX = new float[cap];
            c.interZ = new float[cap];
            c.interHalfEW = new float[cap];
            c.interHalfNS = new float[cap];
            for (int i = 0; i < st.Count; i++)
            {
                StreetSpec e = st[i];
                if (!e.eastWest || e.kind == StreetKind.Alley || e.width < 10f) continue;
                for (int j = 0; j < st.Count; j++)
                {
                    StreetSpec n = st[j];
                    if (n.eastWest || n.kind == StreetKind.Alley || n.width < 10f) continue;
                    if (!e.rect.Overlaps(n.rect, 0.01f)) continue;
                    float ix = n.centerCoord, iz = e.centerCoord;
                    // Collinear street pieces (e.g. Main St West + Main St) report the same crossing twice: keep one.
                    bool dup = false;
                    for (int k = 0; k < c.interCount; k++)
                    {
                        if (Mathf.Abs(c.interX[k] - ix) < 3f && Mathf.Abs(c.interZ[k] - iz) < 3f)
                        {
                            if (e.width * 0.5f > c.interHalfEW[k]) c.interHalfEW[k] = e.width * 0.5f;
                            if (n.width * 0.5f > c.interHalfNS[k]) c.interHalfNS[k] = n.width * 0.5f;
                            dup = true;
                            break;
                        }
                    }
                    if (dup) continue;
                    // No signals / crosswalks where a place (plaza, park, water, pier) owns the corner.
                    float zx0 = ix - n.width * 0.5f - SidewalkWidth, zx1 = ix + n.width * 0.5f + SidewalkWidth;
                    float zz0 = iz - e.width * 0.5f - SidewalkWidth, zz1 = iz + e.width * 0.5f + SidewalkWidth;
                    bool inPlace = false;
                    for (int p = 0; p < c.L.places.Count && !inPlace; p++)
                    {
                        TownRect pr = c.L.places[p].rect;
                        inPlace = zx0 < pr.maxX && zx1 > pr.minX && zz0 < pr.maxZ && zz1 > pr.minZ;
                    }
                    if (inPlace) continue;
                    c.interX[c.interCount] = ix;
                    c.interZ[c.interCount] = iz;
                    c.interHalfEW[c.interCount] = e.width * 0.5f;
                    c.interHalfNS[c.interCount] = n.width * 0.5f;
                    c.interCount++;
                }
            }
        }

        // ------------------------------------------------------------------ geometry predicates

        private static bool InExpanded(TownRect r, float x, float z, float margin)
        {
            return x > r.minX - margin && x < r.maxX + margin && z > r.minZ - margin && z < r.maxZ + margin;
        }

        /// <summary>True when the point on street s at the along coordinate lies in a crossing street's cut zone
        /// (the same rule GrandTownBuilder.BuildSidewalkStrips uses to cut the sidewalk slabs: a perpendicular
        /// street whose zone overlaps s's zone removes [o.min - 2, o.max + 2] along s).</summary>
        private static bool InCrossingCut(StreetSpec s, float along, float pad, List<StreetSpec> streets)
        {
            for (int i = 0; i < streets.Count; i++)
            {
                StreetSpec o = streets[i];
                if (ReferenceEquals(o, s) || o.eastWest == s.eastWest) continue;
                float oa0, oa1, sLo, sHi, oLo, oHi;
                if (s.eastWest)
                {
                    oa0 = o.rect.minX; oa1 = o.rect.maxX;
                    sLo = s.rect.minZ - SidewalkWidth; sHi = s.rect.maxZ + SidewalkWidth;
                    oLo = o.rect.minZ - SidewalkWidth; oHi = o.rect.maxZ + SidewalkWidth;
                }
                else
                {
                    oa0 = o.rect.minZ; oa1 = o.rect.maxZ;
                    sLo = s.rect.minX - SidewalkWidth; sHi = s.rect.maxX + SidewalkWidth;
                    oLo = o.rect.minX - SidewalkWidth; oHi = o.rect.maxX + SidewalkWidth;
                }
                if (!(oLo < sHi + 0.01f && oHi > sLo - 0.01f)) continue;
                if (along > oa0 - SidewalkWidth - pad && along < oa1 + SidewalkWidth + pad) return true;
            }
            return false;
        }

        /// <summary>GrandTownBuilder.InOtherStreetZone (pad 0.6) as used for its lamps: mirrored only to know where
        /// the builder's own lamp posts and street signs stand so our props keep clear of them.</summary>
        private static bool InOtherStreetZone(StreetSpec self, float x, float z, float pad, List<StreetSpec> streets)
        {
            float w = SidewalkWidth + pad;
            for (int i = 0; i < streets.Count; i++)
            {
                StreetSpec o = streets[i];
                if (ReferenceEquals(o, self)) continue;
                if (x > o.rect.minX - w && x < o.rect.maxX + w && z > o.rect.minZ - w && z < o.rect.maxZ + w) return true;
            }
            return false;
        }

        /// <summary>True when (x, z) sits on an existing raised sidewalk strip (non-alley street band, inside the
        /// street's own span, not inside any crossing street's cut zone).</summary>
        private static bool OnSidewalk(float x, float z, float cutPad, List<StreetSpec> streets,
            out int streetIdx, out int side, out float along, out float bandPos)
        {
            for (int i = 0; i < streets.Count; i++)
            {
                StreetSpec s = streets[i];
                if (s.kind == StreetKind.Alley) continue;
                float alongV, acrossV, a0, a1;
                if (s.eastWest) { alongV = x; acrossV = z; a0 = s.rect.minX; a1 = s.rect.maxX; }
                else { alongV = z; acrossV = x; a0 = s.rect.minZ; a1 = s.rect.maxZ; }
                if (alongV < a0 + 0.2f || alongV > a1 - 0.2f) continue;
                float d = acrossV - s.centerCoord;
                float half = s.width * 0.5f;
                int sd;
                float bp;
                if (d >= half && d <= half + SidewalkWidth) { sd = 1; bp = d - half; }
                else if (d <= -half && d >= -half - SidewalkWidth) { sd = -1; bp = -d - half; }
                else continue;
                if (bp < 0.15f || bp > SidewalkWidth - 0.15f) continue;
                if (InCrossingCut(s, alongV, cutPad, streets)) continue;
                streetIdx = i;
                side = sd;
                along = alongV;
                bandPos = bp;
                return true;
            }
            streetIdx = -1;
            side = 0;
            along = 0f;
            bandPos = 0f;
            return false;
        }

        /// <summary>Sidewalk prop restrictions: never inside a place, on a rework-site frontage (3 m), inside a
        /// building lot, against a scheme lot, or under a district gate arch / pillar.</summary>
        private static bool SpotAllowed(Ctx c, float x, float z, float radius)
        {
            GrandTownLayout L = c.L;
            for (int i = 0; i < L.places.Count; i++)
                if (InExpanded(L.places[i].rect, x, z, radius + 0.15f)) return false;
            for (int i = 0; i < L.reworkSites.Count; i++)
                if (InExpanded(L.reworkSites[i].rect, x, z, ReworkClearance)) return false;
            for (int i = 0; i < L.schemeLots.Count; i++)
                if (InExpanded(L.schemeLots[i].rect, x, z, radius * 0.45f)) return false;
            for (int i = 0; i < L.buildings.Count; i++)
                if (InExpanded(L.buildings[i].rect, x, z, radius * 0.9f)) return false;
            for (int i = 0; i < c.gates.Count; i++)
            {
                GateInfo g = c.gates[i];
                float dx = x - g.x, dz = z - g.z;
                float along = dx * g.sin + dz * g.cos;     // along the gated road
                float across = dx * g.cos - dz * g.sin;    // across the gated road
                if (Mathf.Abs(along) < 1.4f && Mathf.Abs(across) < g.halfCorridor + radius + 0.6f) return false;
                float pillarX = g.halfCorridor + 0.45f;
                float pdx = Mathf.Abs(across) - pillarX;
                float pr = radius + 1.15f;
                if (along * along + pdx * pdx < pr * pr) return false;
            }
            return true;
        }

        private static bool RectBlockedForRoad(Ctx c, float minX, float minZ, float maxX, float maxZ, float margin)
        {
            GrandTownLayout L = c.L;
            for (int i = 0; i < L.reworkSites.Count; i++)
            {
                TownRect r = L.reworkSites[i].rect;
                if (minX - ReworkClearance < r.maxX && maxX + ReworkClearance > r.minX && minZ - ReworkClearance < r.maxZ && maxZ + ReworkClearance > r.minZ) return true;
            }
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                TownRect r = L.schemeLots[i].rect;
                if (minX - margin < r.maxX && maxX + margin > r.minX && minZ - margin < r.maxZ && maxZ + margin > r.minZ) return true;
            }
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownRect r = L.buildings[i].rect;
                if (minX - margin < r.maxX && maxX + margin > r.minX && minZ - margin < r.maxZ && maxZ + margin > r.minZ) return true;
            }
            return false;
        }

        private static bool RectOverlapsPlaces(Ctx c, float minX, float minZ, float maxX, float maxZ, float margin)
        {
            for (int i = 0; i < c.L.places.Count; i++)
            {
                TownRect r = c.L.places[i].rect;
                if (minX - margin < r.maxX && maxX + margin > r.minX && minZ - margin < r.maxZ && maxZ + margin > r.minZ) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ sidewalk occupancy (along-track)

        private static void AddOcc(Ctx c, int si, int side, float along, float half)
        {
            c.occ[si * 2 + (side > 0 ? 1 : 0)].Add(new Vector2(along, half));
        }

        private static bool OccFree(Ctx c, int si, int side, float along, float half, float gap)
        {
            List<Vector2> list = c.occ[si * 2 + (side > 0 ? 1 : 0)];
            for (int i = 0; i < list.Count; i++)
            {
                Vector2 v = list[i];
                float d = v.x - along;
                if (d < 0f) d = -d;
                if (d < v.y + half + gap) return false;
            }
            return true;
        }

        private static void StreetPoint(StreetSpec s, float along, int side, float offsetFromCenter, out float x, out float z)
        {
            float across = side * offsetFromCenter;
            if (s.eastWest) { x = along; z = s.centerCoord + across; }
            else { x = s.centerCoord + across; z = along; }
        }

        /// <summary>Mirrors GrandTownBuilder.BuildLamps / BuildStreetSign so trees and street furniture do not
        /// grow into the builder's lamp posts and street-name signs.</summary>
        private static void SeedBuilderOccupancy(Ctx c, StreetSpec s, int si)
        {
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            int n = 0;
            for (float p = a0 + 12f; p + 6f <= a1; p += 34f)
            {
                int side = (n & 1) == 0 ? 1 : -1;
                float off = side * (s.width * 0.5f + 0.9f);
                float x = s.eastWest ? p : s.centerCoord + off;
                float z = s.eastWest ? s.centerCoord + off : p;
                if (InOtherStreetZone(s, x, z, 0.6f, c.L.streets)) continue;
                AddOcc(c, si, side, p, 0.55f);
                n++;
            }
            for (float q = a0 + 8f; q <= a1 - 6f; q += 4f)
            {
                float off = s.width * 0.5f + 1.0f;
                float x = s.eastWest ? q : s.centerCoord + off;
                float z = s.eastWest ? s.centerCoord + off : q;
                if (InOtherStreetZone(s, x, z, 0.8f, c.L.streets)) continue;
                AddOcc(c, si, 1, q, 0.7f);
                break;
            }
        }

        // ------------------------------------------------------------------ traffic signals

        private static bool SignalSpotFree(Ctx c, float x, float z, out int si, out int side, out float along)
        {
            if (!OnSidewalk(x, z, 0.35f, c.L.streets, out si, out side, out along, out float bandPos)) return false;
            if (bandPos < 0.5f || bandPos > 1.5f) return false;
            if (!SpotAllowed(c, x, z, 0.35f)) return false;
            if (!OccFree(c, si, side, along, 0.42f, 0.2f)) return false;
            return true;
        }

        private static void BuildSignals(Ctx c, Transform root)
        {
            for (int k = 0; k < c.interCount; k++)
            {
                float ix = c.interX[k], iz = c.interZ[k], hE = c.interHalfEW[k], hN = c.interHalfNS[k];
                bool nsGreen = (k & 1) == 0;
                for (int ci = 0; ci < 4; ci++)
                {
                    int sx = (ci & 1) == 0 ? 1 : -1;
                    int sz = (ci & 2) == 0 ? 1 : -1;
                    float px = 0f, pz = 0f;
                    bool ok = false;
                    int osi = -1, oside = 0;
                    float oalong = 0f;
                    // Candidate A: corner on the east-west street's sidewalk just past the crossing zone.
                    float ax = ix + sx * (hN + SidewalkWidth + 0.8f);
                    float az = iz + sz * (hE + 1.0f);
                    if (SignalSpotFree(c, ax, az, out osi, out oside, out oalong)) { px = ax; pz = az; ok = true; }
                    else
                    {
                        // Candidate B: corner on the north-south street's sidewalk just past the crossing zone.
                        float bx = ix + sx * (hN + 1.0f);
                        float bz = iz + sz * (hE + SidewalkWidth + 0.8f);
                        if (SignalSpotFree(c, bx, bz, out osi, out oside, out oalong)) { px = bx; pz = bz; ok = true; }
                    }
                    if (!ok) continue;

                    bool showGreen = (sx > 0) == nsGreen;
                    float yaw = Mathf.Atan2(ix - px, iz - pz) * Mathf.Rad2Deg;
                    Transform g = Group(root, "Signal_" + c.signals, new Vector3(px, SidewalkTopY, pz), yaw);
                    Cyl(c, g, "Pole", 0f, 0f, 0f, 0.16f, 4.10f, c.iron, true);
                    Box(c, g, "Head", 0f, 3.74f, 0.10f, 0.40f, 1.10f, 0.30f, c.housing);
                    Sph(c, g, "LensRed", 0f, 4.06f, 0.265f, 0.24f, 0.24f, 0.10f, showGreen ? c.sigRedOff : c.sigRedOn);
                    Sph(c, g, "LensAmber", 0f, 3.74f, 0.265f, 0.24f, 0.24f, 0.10f, c.sigAmberOff);
                    Sph(c, g, "LensGreen", 0f, 3.42f, 0.265f, 0.24f, 0.24f, 0.10f, showGreen ? c.sigGreenOn : c.sigGreenOff);
                    AddOcc(c, osi, oside, oalong, 0.42f);
                    c.signals++;
                }
            }
        }

        // ------------------------------------------------------------------ crosswalks

        private static bool StripeBlocked(Ctx c, float minX, float minZ, float maxX, float maxZ)
        {
            if (RectOverlapsPlaces(c, minX, minZ, maxX, maxZ, 0.02f)) return true;
            GrandTownLayout L = c.L;
            for (int i = 0; i < L.reworkSites.Count; i++)
            {
                TownRect r = L.reworkSites[i].rect;
                if (minX < r.maxX && maxX > r.minX && minZ < r.maxZ && maxZ > r.minZ) return true;
            }
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                TownRect r = L.schemeLots[i].rect;
                if (minX < r.maxX && maxX > r.minX && minZ < r.maxZ && maxZ > r.minZ) return true;
            }
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownRect r = L.buildings[i].rect;
                if (minX < r.maxX && maxX > r.minX && minZ < r.maxZ && maxZ > r.minZ) return true;
            }
            return false;
        }

        private static void CrosswalkAcrossNS(Ctx c, Transform root, float ix, float cz)
        {
            List<StreetSpec> streets = c.L.streets;
            StreetSpec hit = null;
            for (int i = 0; i < streets.Count; i++)
            {
                StreetSpec o = streets[i];
                if (o.eastWest || o.kind == StreetKind.Alley) continue;
                if (Mathf.Abs(o.centerCoord - ix) > 0.05f) continue;
                if (cz - 1.0f < o.rect.minZ || cz + 1.0f > o.rect.maxZ) continue; // leg must be on the crossing street's asphalt
                hit = o;
                break;
            }
            if (hit == null) return;
            float span = hit.width - 2.0f; // clipped to road width minus 2 m
            if (span < 4f) return;
            int n = Mathf.Clamp(Mathf.RoundToInt(span / 1.6f), 4, 5);
            bool any = false;
            for (int s = 0; s < n; s++)
            {
                float off = -span * 0.5f + (s + 0.5f) * (span / n);
                float sx = ix + off;
                if (StripeBlocked(c, sx - 0.3f, cz - 1.0f, sx + 0.3f, cz + 1.0f)) continue;
                Box(c, root, "XWalkStripe", sx, StripeTopY - 0.015f, cz, 0.58f, 0.03f, 2.0f, c.white);
                c.stripes++;
                any = true;
            }
            if (any) c.crosswalkLegs++;
        }

        private static void CrosswalkAcrossEW(Ctx c, Transform root, float cx, float iz)
        {
            List<StreetSpec> streets = c.L.streets;
            StreetSpec hit = null;
            for (int i = 0; i < streets.Count; i++)
            {
                StreetSpec o = streets[i];
                if (!o.eastWest || o.kind == StreetKind.Alley) continue;
                if (Mathf.Abs(o.centerCoord - iz) > 0.05f) continue;
                if (cx - 1.0f < o.rect.minX || cx + 1.0f > o.rect.maxX) continue;
                hit = o;
                break;
            }
            if (hit == null) return;
            float span = hit.width - 2.0f;
            if (span < 4f) return;
            int n = Mathf.Clamp(Mathf.RoundToInt(span / 1.6f), 4, 5);
            bool any = false;
            for (int s = 0; s < n; s++)
            {
                float off = -span * 0.5f + (s + 0.5f) * (span / n);
                float sz = iz + off;
                if (StripeBlocked(c, cx - 1.0f, sz - 0.3f, cx + 1.0f, sz + 0.3f)) continue;
                Box(c, root, "XWalkStripe", cx, StripeTopY - 0.015f, sz, 2.0f, 0.03f, 0.58f, c.white);
                c.stripes++;
                any = true;
            }
            if (any) c.crosswalkLegs++;
        }

        private static void BuildCrosswalks(Ctx c, Transform root)
        {
            for (int k = 0; k < c.interCount; k++)
            {
                float ix = c.interX[k], iz = c.interZ[k], hE = c.interHalfEW[k], hN = c.interHalfNS[k];
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    CrosswalkAcrossNS(c, root, ix, iz + sgn * (hE + 1.3f));
                    CrosswalkAcrossEW(c, root, ix + sgn * (hN + 1.3f), iz);
                }
            }
        }

        // ------------------------------------------------------------------ trees

        private static void BuildTrees(Ctx c, Transform root, int si)
        {
            StreetSpec s = c.L.streets[si];
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            int salt = 1000 + si * 131;
            float step = 16f + Hash01(salt, 1, c.seed) * 5f;                 // 16..21 m between trees, sides alternate
            float start = 6f + Hash01(salt, 2, c.seed) * (step - 1.5f);
            float off = s.width * 0.5f + 0.85f;
            float alongYaw = s.eastWest ? 0f : 90f;
            int k = 0;
            for (float p = a0 + start; p + 4f <= a1; p += step)
            {
                int side = ((k & 1) == 0) ? 1 : -1;
                int slot = k;
                k++;
                StreetPoint(s, p, side, off, out float x, out float z);
                if (InCrossingCut(s, p, 0.45f, c.L.streets)) continue;
                if (!SpotAllowed(c, x, z, 1.1f)) continue;
                if (!OccFree(c, si, side, p, 1.0f, 0.3f)) continue;
                float r1 = Hash01(salt + slot, 3, c.seed);
                float r2 = Hash01(salt + slot, 4, c.seed);
                int variant = (int)(r1 * 3f) % 3;
                Material leaf = r2 < 0.38f ? c.leafA : (r2 < 0.74f ? c.leafB : c.leafC);
                float yaw = alongYaw + ((int)(r2 * 4f) % 4) * 90f;
                Transform g = Group(root, "Tree_" + c.trees, new Vector3(x, SidewalkTopY, z), yaw);
                BuildTree(c, g, variant, leaf);
                AddOcc(c, si, side, p, 1.0f);
                c.trees++;
            }
        }

        private static void BuildTree(Ctx c, Transform g, int variant, Material leaf)
        {
            if (variant == 0)
            {
                // Broad street tree: 3 crown spheres.
                float h = 2.6f;
                Cyl(c, g, "Trunk", 0f, 0f, 0f, 0.26f, h, c.bark);
                Sph(c, g, "CrownA", 0f, h + 0.85f, 0f, 2.5f, 2.2f, 2.5f, leaf);
                Sph(c, g, "CrownB", -0.62f, h + 0.42f, 0.24f, 1.6f, 1.4f, 1.6f, leaf);
                Sph(c, g, "CrownC", 0.56f, h + 0.58f, -0.28f, 1.5f, 1.4f, 1.5f, leaf);
            }
            else if (variant == 1)
            {
                // Small ornamental tree: 2 crown spheres.
                float h = 2.1f;
                Cyl(c, g, "Trunk", 0f, 0f, 0f, 0.22f, h, c.bark);
                Sph(c, g, "CrownA", 0f, h + 0.68f, 0f, 2.1f, 1.85f, 2.1f, leaf);
                Sph(c, g, "CrownB", 0.10f, h + 1.22f, -0.08f, 1.45f, 1.25f, 1.45f, leaf);
            }
            else
            {
                // Tall narrow tree: 3 stacked crown spheres.
                float h = 3.1f;
                Cyl(c, g, "Trunk", 0f, 0f, 0f, 0.24f, h, c.bark);
                Sph(c, g, "CrownA", 0f, h + 0.58f, 0f, 1.9f, 1.7f, 1.9f, leaf);
                Sph(c, g, "CrownB", 0f, h + 1.38f, 0f, 1.55f, 1.45f, 1.55f, leaf);
                Sph(c, g, "CrownC", 0f, h + 2.02f, 0f, 1.0f, 1.1f, 1.0f, leaf);
            }
        }

        // ------------------------------------------------------------------ sidewalk furniture

        private static void BuildFurniture(Ctx c, Transform root, int si)
        {
            StreetSpec s = c.L.streets[si];
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            int salt = 3000 + si * 137;
            float step = 17f + Hash01(salt, 1, c.seed) * 6f;                 // 17..23 m between spots, sides alternate
            float start = 5f + Hash01(salt, 2, c.seed) * (step - 1f);
            float off = s.width * 0.5f + 0.95f;
            float alongYaw = s.eastWest ? 0f : 90f;
            int k = 0;
            for (float p = a0 + start; p + 3f <= a1; p += step)
            {
                int side = ((k & 1) == 0) ? -1 : 1;
                int slot = k;
                k++;
                StreetPoint(s, p, side, off, out float x, out float z);
                if (InCrossingCut(s, p, 0.55f, c.L.streets)) continue;
                float r = Hash01(salt + slot, 3, c.seed);
                int type = r < 0.24f ? 0 : (r < 0.42f ? 1 : (r < 0.66f ? 2 : (r < 0.80f ? 3 : 4)));
                float half, rad;
                if (type == 0) { half = 1.05f; rad = 0.65f; }        // bench
                else if (type == 4) { half = 0.70f; rad = 0.50f; }   // street-name pole
                else { half = 0.38f; rad = 0.35f; }                  // hydrant / trash can / mailbox
                if (!SpotAllowed(c, x, z, rad)) continue;
                if (!OccFree(c, si, side, p, half, 0.45f)) continue;

                float propYaw = side > 0 ? 180f : 0f; // benches and mailboxes face the road, back to the lots
                if (type == 0)
                {
                    Transform g = Group(root, "Bench_" + c.benches, new Vector3(x, SidewalkTopY, z), alongYaw + propYaw);
                    Box(c, g, "Seat", 0f, 0.47f, 0f, 1.90f, 0.10f, 0.56f, c.wood, true);
                    Box(c, g, "Back", 0f, 0.85f, -0.26f, 1.90f, 0.48f, 0.08f, c.wood);
                    Box(c, g, "LegL", -0.82f, 0.225f, 0f, 0.10f, 0.45f, 0.50f, c.iron);
                    Box(c, g, "LegR", 0.82f, 0.225f, 0f, 0.10f, 0.45f, 0.50f, c.iron);
                    c.benches++;
                }
                else if (type == 1)
                {
                    Transform g = Group(root, "Hydrant_" + c.hydrants, new Vector3(x, SidewalkTopY, z), alongYaw);
                    Cyl(c, g, "Barrel", 0f, 0f, 0f, 0.30f, 0.54f, c.hydrantRed, true);
                    Sph(c, g, "Dome", 0f, 0.60f, 0f, 0.32f, 0.22f, 0.32f, c.hydrantRed);
                    Box(c, g, "Nubs", 0f, 0.40f, 0f, 0.56f, 0.12f, 0.14f, c.hydrantRed);
                    Cyl(c, g, "Cap", 0f, 0.68f, 0f, 0.14f, 0.09f, c.hydrantRed);
                    c.hydrants++;
                }
                else if (type == 2)
                {
                    Transform g = Group(root, "TrashCan_" + c.trashCans, new Vector3(x, SidewalkTopY, z), alongYaw);
                    Cyl(c, g, "Body", 0f, 0f, 0f, 0.44f, 0.80f, c.trashDark);
                    Cyl(c, g, "Rim", 0f, 0.78f, 0f, 0.50f, 0.06f, c.iron);
                    c.trashCans++;
                }
                else if (type == 3)
                {
                    Transform g = Group(root, "Mailbox_" + c.mailboxes, new Vector3(x, SidewalkTopY, z), alongYaw + propYaw);
                    Box(c, g, "Post", 0f, 0.55f, 0f, 0.14f, 1.10f, 0.14f, c.iron);
                    Box(c, g, "Box", 0f, 1.27f, 0f, 0.46f, 0.34f, 0.36f, c.mailBlue);
                    Box(c, g, "Lid", 0f, 1.46f, 0f, 0.50f, 0.07f, 0.40f, c.mailBlue);
                    Box(c, g, "Label", 0f, 1.29f, 0.185f, 0.26f, 0.11f, 0.02f, c.white);
                    c.mailboxes++;
                }
                else
                {
                    Transform g = Group(root, "StreetNamePole_" + c.namePoles, new Vector3(x, SidewalkTopY, z), alongYaw);
                    Cyl(c, g, "Post", 0f, 0f, 0f, 0.08f, 3.10f, c.iron);
                    Box(c, g, "PlateBorder", 0f, 2.86f, 0f, 1.06f, 0.27f, 0.04f, c.white);
                    Box(c, g, "PlateFace", 0f, 2.86f, 0.025f, 0.96f, 0.19f, 0.04f, c.signGreen);
                    c.namePoles++;
                }
                AddOcc(c, si, side, p, half);
            }
        }

        // ------------------------------------------------------------------ bushes / planters / hedges

        private static void BuildGreenery(Ctx c, Transform root, int si)
        {
            StreetSpec s = c.L.streets[si];
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            int salt = 5000 + si * 139;
            float step = 15f + Hash01(salt, 1, c.seed) * 9f;                 // 15..24 m between spots, sides alternate
            float start = 4.5f + Hash01(salt, 2, c.seed) * (step - 1f);
            float off = s.width * 0.5f + 1.62f;                              // back edge of the sidewalk band
            float alongYaw = s.eastWest ? 0f : 90f;
            int k = 0;
            for (float p = a0 + start; p + 2.5f <= a1; p += step)
            {
                int side = ((k & 1) == 0) ? 1 : -1;
                int slot = k;
                k++;
                StreetPoint(s, p, side, off, out float x, out float z);
                if (InCrossingCut(s, p, 0.6f, c.L.streets)) continue;
                float r = Hash01(salt + slot, 3, c.seed);
                float half = r < 0.34f ? 0.55f : (r < 0.62f ? 0.9f : 0.42f);
                if (!SpotAllowed(c, x, z, 0.9f)) continue;
                if (!OccFree(c, si, side, p, half, 0.4f)) continue;
                if (r < 0.34f)
                {
                    Transform g = Group(root, "Planter_" + c.greenery, new Vector3(x, SidewalkTopY, z), alongYaw);
                    Box(c, g, "Box", 0f, 0.225f, 0f, 1.00f, 0.45f, 0.55f, c.planterStone);
                    Sph(c, g, "Bush", 0f, 0.52f, 0f, 0.84f, 0.62f, 0.80f, c.bush);
                }
                else if (r < 0.62f)
                {
                    Transform g = Group(root, "Hedge_" + c.greenery, new Vector3(x, SidewalkTopY, z), alongYaw);
                    Box(c, g, "Hedge", 0f, 0.27f, 0f, 1.70f, 0.54f, 0.48f, c.hedge);
                }
                else
                {
                    Transform g = Group(root, "Bush_" + c.greenery, new Vector3(x, SidewalkTopY, z), alongYaw);
                    Sph(c, g, "Bush", 0f, 0.30f, -0.05f, 0.78f, 0.66f, 0.78f, c.bush);
                }
                AddOcc(c, si, side, p, half);
                c.greenery++;
            }
        }

        // ------------------------------------------------------------------ parked cars

        private static bool CarSpotFree(Ctx c, StreetSpec s, float x, float z)
        {
            GrandTownLayout L = c.L;
            float hx = s.eastWest ? 2.6f : 1.2f;
            float hz = s.eastWest ? 1.2f : 2.6f;
            float minX = x - hx, maxX = x + hx, minZ = z - hz, maxZ = z + hz;
            // Not inside any crossing street's asphalt + sidewalk zone, nor over a collinear street's seam.
            for (int i = 0; i < L.streets.Count; i++)
            {
                StreetSpec o = L.streets[i];
                if (ReferenceEquals(o, s)) continue;
                float m = SidewalkWidth;
                if (minX < o.rect.maxX + m && maxX > o.rect.minX - m && minZ < o.rect.maxZ + m && maxZ > o.rect.minZ - m) return false;
            }
            if (RectOverlapsPlaces(c, minX, minZ, maxX, maxZ, 0.3f)) return false;
            if (RectBlockedForRoad(c, minX, minZ, maxX, maxZ, 0.4f)) return false;
            for (int i = 0; i < c.gates.Count; i++)
            {
                GateInfo g = c.gates[i];
                float dx = x - g.x, dz = z - g.z;
                float along = dx * g.sin + dz * g.cos;
                float across = dx * g.cos - dz * g.sin;
                if (Mathf.Abs(along) < 3.4f && Mathf.Abs(across) < g.halfCorridor + 2.0f) return false;
            }
            return true;
        }

        private static void BuildCars(Ctx c, Transform root, int si)
        {
            StreetSpec s = c.L.streets[si];
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            int salt = 7000 + si * 149;
            float step = 38f + Hash01(salt, 1, c.seed) * 12f;                // candidate every 38..50 m per street, sides alternate
            float start = 10f + Hash01(salt, 2, c.seed) * 22f;
            float curb = s.width * 0.5f - 1.2f;
            float alongYaw = s.eastWest ? 0f : 90f;
            int k = 0;
            for (float p = a0 + start; p + 4.5f <= a1; p += step)
            {
                int side = ((k & 1) == 0) ? 1 : -1;
                int slot = k;
                k++;
                StreetPoint(s, p, side, curb, out float x, out float z);
                if (!CarSpotFree(c, s, x, z)) continue;
                int colour = (int)(Hash01(salt + slot, 3, c.seed) * 6f) % 6;
                // Right-hand traffic: low-side cars face +along, high-side cars face -along.
                float yaw = alongYaw + (side > 0 ? 270f : 90f);
                Transform g = Group(root, "Car_" + c.cars, new Vector3(x, RoadTopY, z), yaw);
                Material body = c.carBody[colour];
                Box(c, g, "Body", 0f, 0.60f, 0f, 1.80f, 0.58f, 4.40f, body, true);
                Box(c, g, "Cabin", 0f, 1.14f, -0.20f, 1.56f, 0.50f, 2.10f, body);
                Box(c, g, "Windshield", 0f, 1.10f, -0.20f, 1.60f, 0.30f, 2.16f, c.glass);
                for (int wx = -1; wx <= 1; wx += 2)
                {
                    for (int wz = -1; wz <= 1; wz += 2)
                    {
                        Prim(c, PrimitiveType.Cylinder, g, "Wheel", new Vector3(wx * 0.80f, 0.31f, wz * 1.36f),
                            new Vector3(0.62f, 0.11f, 0.62f), c.tire, false, new Vector3(0f, 0f, 90f));
                    }
                }
                for (int h = -1; h <= 1; h += 2)
                {
                    Box(c, g, "Headlight", h * 0.56f, 0.66f, 2.205f, 0.30f, 0.13f, 0.06f, c.headlight);
                    Box(c, g, "Taillight", h * 0.56f, 0.66f, -2.205f, 0.30f, 0.11f, 0.06f, c.taillight);
                }
                c.cars++;
            }
        }

        // ------------------------------------------------------------------ low fences at block corners

        private static bool TryFenceRun(Ctx c, Transform root, float x0, float z0, float x1, float z1, int runId)
        {
            float dx = x1 - x0, dz = z1 - z0;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            if (len < 3.2f) return false;
            int n = Mathf.Max(4, Mathf.CeilToInt(len / 0.5f));
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float x = x0 + dx * t, z = z0 + dz * t;
                if (!OnSidewalk(x, z, 0.15f, c.L.streets, out int si, out int side, out float along, out float bandPos)) return false;
                if (bandPos < 1.45f || bandPos > 1.86f) return false; // back edge of the sidewalk only
                if (!SpotAllowed(c, x, z, 0.3f)) return false;
                if (!OccFree(c, si, side, along, 0.30f, 0.10f)) return false;
            }
            Material m = Hash01(runId, 91, c.seed) < 0.6f ? c.picket : c.iron;
            float yaw = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
            Transform g = Group(root, "Fence_" + runId, new Vector3(x0, SidewalkTopY, z0), yaw);
            int posts = Mathf.Max(3, Mathf.RoundToInt(len / 1.15f) + 1);
            for (int i = 0; i < posts; i++)
            {
                float z = len * i / (posts - 1);
                Box(c, g, "Post", 0f, 0.42f, z, 0.09f, 0.84f, 0.09f, m);
            }
            Box(c, g, "RailTop", 0f, 0.74f, len * 0.5f, 0.05f, 0.07f, len, m);
            Box(c, g, "RailLow", 0f, 0.34f, len * 0.5f, 0.05f, 0.06f, len, m);
            return true;
        }

        private static void BuildFences(Ctx c, Transform root)
        {
            int runs = 0, id = 0;
            for (int k = 0; k < c.interCount && runs < MaxFenceRuns; k++)
            {
                float ix = c.interX[k], iz = c.interZ[k], hE = c.interHalfEW[k], hN = c.interHalfNS[k];
                for (int ci = 0; ci < 4 && runs < MaxFenceRuns; ci++)
                {
                    int sx = (ci & 1) == 0 ? 1 : -1;
                    int sz = (ci & 2) == 0 ? 1 : -1;
                    int salt = k * 7 + ci * 13;
                    float l1 = 4.4f + Hash01(salt, 92, c.seed) * 2.4f;
                    float zc = iz + sz * (hE + 1.82f);
                    float xa = ix + sx * (hN + SidewalkWidth + 1.9f);
                    if (TryFenceRun(c, root, xa, zc, xa + sx * l1, zc, id))
                    {
                        id++;
                        runs++;
                        c.fences++;
                    }
                    if (runs >= MaxFenceRuns) break;
                    float l2 = 4.4f + Hash01(salt, 93, c.seed) * 2.4f;
                    float xc = ix + sx * (hN + 1.82f);
                    float za = iz + sz * (hE + SidewalkWidth + 1.9f);
                    if (TryFenceRun(c, root, xc, za, xc, za + sz * l2, id))
                    {
                        id++;
                        runs++;
                        c.fences++;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ primitives

        private static Transform Group(Transform parent, string name, Vector3 worldPos, float yaw)
        {
            GameObject go = new GameObject(name);
            Transform g = go.transform;
            g.SetParent(parent, false);
            g.position = worldPos;
            g.rotation = Quaternion.Euler(0f, yaw, 0f);
            return g;
        }

        private static void DestroyOrImmediate(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        private static GameObject Prim(Ctx c, PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 scale,
            Material mat, bool keepCollider, Vector3 euler)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            if (!keepCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) DestroyOrImmediate(col);
            }
            go.name = name;
            Transform t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localScale = scale;
            if (euler.x != 0f || euler.y != 0f || euler.z != 0f) t.localRotation = Quaternion.Euler(euler);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            c.prims++;
            return go;
        }

        /// <summary>Box centred on local (x, y, z) in the parent's frame.</summary>
        private static GameObject Box(Ctx c, Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material mat, bool col = false)
        {
            return Prim(c, PrimitiveType.Cube, parent, name, new Vector3(x, y, z), new Vector3(sx, sy, sz), mat, col, Vector3.zero);
        }

        /// <summary>Grounded cylinder: diameter d, height h, base at local baseY.</summary>
        private static GameObject Cyl(Ctx c, Transform parent, string name, float x, float baseY, float z, float d, float h, Material mat, bool col = false)
        {
            return Prim(c, PrimitiveType.Cylinder, parent, name, new Vector3(x, baseY + h * 0.5f, z), new Vector3(d, h * 0.5f, d), mat, col, Vector3.zero);
        }

        /// <summary>Ellipsoid sphere centred on local (x, y, z) with diameters (dx, dy, dz).</summary>
        private static GameObject Sph(Ctx c, Transform parent, string name, float x, float y, float z, float dx, float dy, float dz, Material mat)
        {
            return Prim(c, PrimitiveType.Sphere, parent, name, new Vector3(x, y, z), new Vector3(dx, dy, dz), mat, false, Vector3.zero);
        }
    }
}
