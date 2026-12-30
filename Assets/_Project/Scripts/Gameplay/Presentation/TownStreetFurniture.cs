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
    ///   - mast-arm traffic signals (corner mast pole, horizontal arm over the road, 3-light emissive head, pedestrian
    ///     signal box, 2 masts per major intersection) and zebra crosswalks at every intersection of two streets with
    ///     width >= 10 m, with white stop bars across the approach lanes, lane arrows on avenues / boulevards /
    ///     highways, parking lane lines, kerb paint marks and manhole covers (all on the road top, clipped to asphalt);
    ///   - readable street-name signs (post + crossbar + green blades with TextMesh, plus the crossing street's name):
    ///     each blade is a white-bordered green plate with the two TextMesh labels set proud on their own side
    ///     (0.06-thick face, labels at +-0.035 with yaw 0 / 180 or -90 / +90 so each side's near label reads
    ///     correctly) and the face plate rendered in the transparent queue (renderQueue 3000) so it sorts between the
    ///     two labels and overwrites the far label's glyphs (legacy LegacyRuntime TextMesh draws through geometry);
    ///   - benches (with a paired trash bin), fire hydrants, trash cans, US-style mailboxes, parking meters,
    ///     bollards, bus shelters, phone booths (two-sided BUS / PHONE labels on the same two-sided scheme),
    ///     single-colour newspaper-box rows mid-block (pedestal + body + dark window pane + masthead + coin slot),
    ///     stop signs on the minor approach of unequal crossings and wooden utility poles with thin sagging wires
    ///     along the back edge of residential / industrial streets;
    ///   - compact Schedule-I parked sedans along the kerb lane, facing the adjacent lane's traffic direction:
    ///     22 primitives each (body, hood, trunk, dark tinted cabin, sloped windshield, sloped rear glass, roof,
    ///     4 tyres + 4 hubcaps, 2 bumpers, grille, 2 warm headlights, 2 red taillights), 8 paint colours with a
    ///     rare two-tone roof, body collider only;
    ///   - a bounded number of low picket / iron fence runs at block corners.
    ///
    /// Everything is placed at world coordinates under the parent, deterministic from the layout and seed (local
    /// Hash01, never UnityEngine.Random), built from primitives with materials cached by colour / surface / emissive
    /// and registered once in owned (props carry procedural TownTextureLibrary surfaces: wood benches / fences /
    /// poles, grass foliage, dirt bark, concrete planters / housings). Sidewalk props sit on the raised sidewalk top
    /// (y = 0.10) on sidewalk strips that actually exist (the same cut rule GrandTownBuilder uses for its slabs);
    /// stripes / markings / cars sit on the road top (0.03 .. 0.045). Nothing is placed in places (plazas / park /
    /// water / pier), inside layout.buildings, inside scheme lots, within 3 m of rework sites (authored shop fronts
    /// stay free) or on district gate pillars / arches. Colliders only on solid props: car bodies, hydrants, bench
    /// seats, signal poles, street-name posts, bus-shelter posts, phone-booth base, utility poles. No Light components,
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

        // Text: legacy TextMesh at fontSize 48 -> world cap height ~= characterSize * 4.8, average advance ~= 0.67 * height.
        private const int TextFontSize = 48;
        private const float TextLineFactor = 4.8f;
        private const float TextAvgAdvance = 0.67f;
        private const float NameTextCharSize = 0.06f;
        private const float SmallTextCharSize = 0.05f;
        private const float BusTextCharSize = 0.075f;
        private const float PhoneTextCharSize = 0.045f;

        // Bounded counts for the realistic-streetscape pass.
        private const int MaxStopSigns = 26;
        private const int MaxArrows = 64;
        private const int MaxParkingMeters = 20;
        private const int MaxUtilityPoles = 26;
        private const int MaxBusStops = 4;
        private const int MaxPhoneBooths = 3;
        private const int MaxNewsClusters = 2;
        private const int MaxBollards = 24;
        private const int MaxParkingLineSides = 8;
        private const int MaxManholes = 16;
        private const int MaxNewsPerCluster = 4;

        // Parked cars (Schedule-I sedans): kerb-lane slot pitch, selection chance per slot and hard cap.
        private const int MaxParkedCars = 100;
        private const float CarPitch = 7.5f;
        private const float CarSlotChance = 0.070f;
        private const float WireThickness = 0.022f;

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
            public Font font;

            public readonly Dictionary<long, Material> litCache = new Dictionary<long, Material>();
            public readonly Dictionary<int, Material> glowCache = new Dictionary<int, Material>();
            public readonly List<GateInfo> gates = new List<GateInfo>();

            // Per street * 2 (side -1 -> slot 0, side +1 -> slot 1): along-track position + half footprint of
            // everything already standing on that sidewalk side (builder lamps / signs, signals, trees, props).
            public List<Vector2>[] occ;

            public Material bark, leafA, leafB, leafC, bush, hedge, planterStone, wood, iron, picket;
            public Material hydrantRed, trashDark, mailBlue, white, housing, glass, tire, paintYellow;
            public Material chrome, carTrim, signFace, signFaceBlue, newsRed, newsBlue, textMat;
            public Color whiteText;
            public Material[] carBody;
            public Material sigRedOn, sigRedOff, sigAmberOff, sigGreenOn, sigGreenOff, headlight, taillight;

            public int interCount;
            public float[] interX, interZ, interHalfEW, interHalfNS;
            public int[] interEwIdx, interNsIdx;

            public int trees, greenery, signals, crosswalkLegs, stripes, benches, hydrants, trashCans, mailboxes, namePoles, cars, fences, prims;
            public int stopSigns, busStops, phoneBooths, newsBoxes, newsClusters, utilityPoles, wires, parkingMeters, bollards;
            public int stopBars, arrows, parkingLines, curbMarks, manholes, textLabels;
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
            c.font = LoadFont();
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
            Transform roadRoot = Group(c.root, "RoadMarkings", Vector3.zero, 0f);
            Transform treesRoot = Group(c.root, "Trees", Vector3.zero, 0f);
            Transform furnRoot = Group(c.root, "Furniture", Vector3.zero, 0f);
            Transform greenRoot = Group(c.root, "Greenery", Vector3.zero, 0f);
            Transform propsRoot = Group(c.root, "StreetProps", Vector3.zero, 0f);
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

            BuildCrosswalks(c, crossRoot, roadRoot);
            BuildRoadMarkings(c, roadRoot);
            BuildUtilityPoles(c, propsRoot);
            BuildParkingMeters(c, propsRoot);
            BuildBusStops(c, propsRoot);
            BuildPhoneBooths(c, propsRoot);
            BuildNewsBoxes(c, propsRoot);
            BuildStopSigns(c, propsRoot);
            BuildBollards(c, propsRoot);

            for (int i = 0; i < n; i++)
            {
                StreetSpec s = layout.streets[i];
                if (s.kind == StreetKind.Alley) continue;
                BuildCars(c, carsRoot, i);
            }

            BuildFences(c, fenceRoot);

            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[TownStreetFurniture] built: {0} trees, {1} greenery, {2} signals, {3} crosswalk legs ({4} stripes), {5} benches, {6} hydrants, {7} trash cans, {8} mailboxes, {9} street-name poles, {10} parked cars, {11} fence runs, {12} stop signs, {13} bus shelters, {14} phone booths, {15} news boxes ({16} clusters), {17} utility poles ({18} wires), {19} parking meters, {20} bollards, {21} stop bars, {22} arrows, {23} parking lines, {24} kerb marks, {25} manholes, {26} text labels, {27} primitives",
                c.trees, c.greenery, c.signals, c.crosswalkLegs, c.stripes, c.benches, c.hydrants, c.trashCans,
                c.mailboxes, c.namePoles, c.cars, c.fences, c.stopSigns, c.busStops, c.phoneBooths, c.newsBoxes,
                c.newsClusters, c.utilityPoles, c.wires, c.parkingMeters, c.bollards, c.stopBars, c.arrows,
                c.parkingLines, c.curbMarks, c.manholes, c.textLabels, c.prims));
        }

        private static Font LoadFont()
        {
            Font f = null;
            try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch (Exception) { f = null; }
            if (f == null)
            {
                try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
                catch (Exception) { f = null; }
            }
            return f;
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
            return LitMat(c, col, metal, smooth, TownSurface.Concrete, 0f);
        }

        /// <summary>Cached Lit material keyed by colour + smoothness + optional TownTextureLibrary surface (+ tiling).
        /// tiling 0 = untextured (smooth paint / metal). Each material is created once and added to owned once.</summary>
        private static Material LitMat(Ctx c, Color col, float metal, float smooth, TownSurface surface, float tiling)
        {
            int quantT = (tiling > 0f && !float.IsNaN(tiling)) ? Mathf.Clamp(Mathf.RoundToInt(tiling * 4f), 1, 15) : 0;
            long key;
            unchecked
            {
                key = ((long)PackColor(col) << 20)
                    | ((long)Mathf.Clamp(Mathf.RoundToInt(smooth * 9f), 0, 9) << 16)
                    | ((long)((int)surface & 0xF) << 12)
                    | ((long)quantT << 8);
            }
            if (c.litCache.TryGetValue(key, out Material cached)) return cached;
            if (c.lit == null) return null;
            Material m = new Material(c.lit);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            else if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (quantT > 0) TownTextureLibrary.Apply(m, surface, tiling);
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

        /// <summary>Opaque URP Lit sign-face material parked in the transparent queue (renderQueue 3000, default
        /// LEqual depth test) so it is drawn after the far-side TextMesh label and before the near-side one.</summary>
        private static Material SignFaceMat(Ctx c, Color col)
        {
            if (c.lit == null) return null;
            Material m = new Material(c.lit);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.05f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.30f);
            else if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.30f);
            m.renderQueue = 3000;
            if (c.owned != null) c.owned.Add(m);
            return m;
        }

        /// <summary>Depth-tested label material (Underlord/TextDepth, ZTest LEqual): the stock LegacyRuntime font
        /// material is ZTest Always + double-sided, which let far-side / occluded labels bleed through plates, trees
        /// and buildings. Null when the shader is missing (callers fall back to c.font.material).</summary>
        private static Material TextDepthMat(Ctx c)
        {
            if (c.font == null) return null;
            Shader sh = null;
            try { sh = Shader.Find("Underlord/TextDepth"); } catch (Exception) { sh = null; }
            if (sh == null) return null;
            Material m = new Material(sh);
            if (c.font.material != null)
            {
                m.mainTexture = c.font.material.mainTexture;
                if (m.HasProperty("_TextureRgb")) m.SetFloat("_TextureRgb", 0f);
                if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            }
            if (c.owned != null) c.owned.Add(m);
            return m;
        }

        private static void InitMaterials(Ctx c)
        {
            c.textMat = TextDepthMat(c);
            // Textured props (TownTextureLibrary): bark = tinted dirt, foliage = grass, stone / housings = concrete,
            // benches / fences / utility poles / mailbox posts / pickets = wood. Iron frames and car paint stay smooth.
            c.bark = LitMat(c, new Color(0.30f, 0.21f, 0.14f), 0.02f, 0.16f, TownSurface.Dirt, 1.5f);
            c.leafA = LitMat(c, new Color(0.16f, 0.38f, 0.17f), 0.02f, 0.20f, TownSurface.Grass, 2f);
            c.leafB = LitMat(c, new Color(0.22f, 0.44f, 0.18f), 0.02f, 0.22f, TownSurface.Grass, 2f);
            c.leafC = LitMat(c, new Color(0.32f, 0.46f, 0.16f), 0.02f, 0.22f, TownSurface.Grass, 2f);
            c.bush = LitMat(c, new Color(0.18f, 0.36f, 0.18f), 0.02f, 0.20f, TownSurface.Grass, 2f);
            c.hedge = LitMat(c, new Color(0.13f, 0.30f, 0.15f), 0.02f, 0.18f, TownSurface.Grass, 2f);
            c.planterStone = LitMat(c, new Color(0.52f, 0.50f, 0.45f), 0.05f, 0.25f, TownSurface.Concrete, 1f);
            c.wood = LitMat(c, new Color(0.42f, 0.27f, 0.15f), 0.04f, 0.38f, TownSurface.Wood, 2f);
            c.iron = LitMat(c, new Color(0.10f, 0.11f, 0.12f), 0.65f, 0.42f);
            c.picket = LitMat(c, new Color(0.86f, 0.84f, 0.78f), 0.02f, 0.25f, TownSurface.Wood, 2f);
            c.hydrantRed = LitMat(c, new Color(0.74f, 0.12f, 0.10f), 0.20f, 0.45f);
            c.trashDark = LitMat(c, new Color(0.13f, 0.15f, 0.14f), 0.35f, 0.40f);
            c.mailBlue = LitMat(c, new Color(0.10f, 0.25f, 0.58f), 0.25f, 0.48f);
            c.white = LitMat(c, new Color(0.90f, 0.90f, 0.88f), 0.00f, 0.20f);
            c.paintYellow = LitMat(c, new Color(0.92f, 0.74f, 0.16f), 0.00f, 0.25f);
            c.housing = LitMat(c, new Color(0.10f, 0.11f, 0.10f), 0.30f, 0.35f, TownSurface.Concrete, 1f);
            // Dark tinted automotive glass (windscreen / cabin / booth + shelter panes): deep blue-black, glossy.
            c.glass = LitMat(c, new Color(0.10f, 0.14f, 0.20f), 0.25f, 0.90f);
            c.tire = LitMat(c, new Color(0.06f, 0.06f, 0.07f), 0.00f, 0.15f);
            c.chrome = LitMat(c, new Color(0.74f, 0.76f, 0.79f), 0.65f, 0.70f);
            c.carTrim = LitMat(c, new Color(0.10f, 0.11f, 0.12f), 0.25f, 0.35f);
            c.newsRed = LitMat(c, new Color(0.66f, 0.14f, 0.12f), 0.15f, 0.45f);
            c.newsBlue = LitMat(c, new Color(0.10f, 0.26f, 0.56f), 0.15f, 0.45f);
            c.whiteText = new Color(0.96f, 0.94f, 0.86f, 1f);

            // Sign faces (street-name green, BUS / PHONE blue) drawn in the transparent queue (3000) so each plate
            // sorts between its two labels (see NameBlade).
            c.signFace = SignFaceMat(c, new Color(0.08f, 0.33f, 0.20f));
            c.signFaceBlue = SignFaceMat(c, new Color(0.10f, 0.25f, 0.58f));

            // 8 Schedule-I paint colours: red, blue, white, silver, dark green, taxi yellow, charcoal, teal.
            c.carBody = new Material[8];
            c.carBody[0] = LitMat(c, new Color(0.66f, 0.13f, 0.12f), 0.35f, 0.74f); // red
            c.carBody[1] = LitMat(c, new Color(0.13f, 0.30f, 0.58f), 0.35f, 0.74f); // blue
            c.carBody[2] = LitMat(c, new Color(0.88f, 0.88f, 0.86f), 0.20f, 0.72f); // white
            c.carBody[3] = LitMat(c, new Color(0.60f, 0.63f, 0.67f), 0.55f, 0.76f); // silver
            c.carBody[4] = LitMat(c, new Color(0.10f, 0.28f, 0.16f), 0.35f, 0.74f); // dark green
            c.carBody[5] = LitMat(c, new Color(0.93f, 0.72f, 0.10f), 0.25f, 0.74f); // taxi yellow
            c.carBody[6] = LitMat(c, new Color(0.16f, 0.17f, 0.19f), 0.40f, 0.72f); // charcoal
            c.carBody[7] = LitMat(c, new Color(0.08f, 0.40f, 0.42f), 0.35f, 0.74f); // teal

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
            c.interEwIdx = new int[cap];
            c.interNsIdx = new int[cap];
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
                            if (e.width * 0.5f > c.interHalfEW[k]) { c.interHalfEW[k] = e.width * 0.5f; c.interEwIdx[k] = i; }
                            if (n.width * 0.5f > c.interHalfNS[k]) { c.interHalfNS[k] = n.width * 0.5f; c.interNsIdx[k] = j; }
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
                    c.interEwIdx[c.interCount] = i;
                    c.interNsIdx[c.interCount] = j;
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

        /// <summary>Candidate spot on the raised sidewalk band of street si at (along, bandPos from the kerb):
        /// inside the street span, outside every crossing cut by cutPad, allowed for a prop of the given radius and
        /// free in the along-track occupancy table for a footprint of half-width halfOcc (gap to neighbours).</summary>
        private static bool SidewalkSpot(Ctx c, int si, int side, float along, float bandPos, float cutPad,
            float radius, float halfOcc, float gap, out float x, out float z)
        {
            x = 0f; z = 0f;
            if (si < 0 || si >= c.L.streets.Count) return false;
            StreetSpec s = c.L.streets[si];
            if (s.kind == StreetKind.Alley) return false;
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            if (along < a0 + 0.7f || along > a1 - 0.7f) return false;
            if (bandPos < 0.25f || bandPos > SidewalkWidth - 0.18f) return false;
            StreetPoint(s, along, side, s.width * 0.5f + bandPos, out x, out z);
            if (InCrossingCut(s, along, cutPad, c.L.streets)) { x = 0f; z = 0f; return false; }
            if (!SpotAllowed(c, x, z, radius)) { x = 0f; z = 0f; return false; }
            if (!OccFree(c, si, side, along, halfOcc, gap)) { x = 0f; z = 0f; return false; }
            return true;
        }

        /// <summary>Group yaw that makes local +Z point from the sidewalk toward the road.</summary>
        private static float FacingYaw(float alongYaw, int side)
        {
            return alongYaw + (side > 0 ? 180f : 0f);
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

        // ------------------------------------------------------------------ text (legacy TextMesh)

        private static float EstimateTextWidth(string text, float charSize)
        {
            int n = string.IsNullOrEmpty(text) ? 0 : text.Length;
            return n * charSize * TextLineFactor * TextAvgAdvance;
        }

        private static float FitScaleX(string text, float innerWidth, float charSize)
        {
            float est = EstimateTextWidth(text, charSize);
            if (est <= innerWidth || est <= 0.0001f) return 1f;
            return innerWidth / est;
        }

        private static float PlateWidthFor(string text)
        {
            int n = string.IsNullOrEmpty(text) ? 0 : text.Length;
            return Mathf.Clamp(0.42f + 0.185f * n, 0.9f, 2.2f);
        }

        /// <summary>World-space legacy TextMesh label (built-in LegacyRuntime font). Reads from its local -Z side.
        /// fitX condenses long names horizontally so they stay inside their plate. Null font -> no label built.</summary>
        private static readonly Color TextCream = new Color(0.96f, 0.94f, 0.86f, 1f);

        private static TextMesh Label(Ctx c, Transform parent, string name, string text, float x, float y, float z,
            float yaw, float charSize, float fitX)
        {
            if (c.font == null || string.IsNullOrEmpty(text)) return null;
            GameObject go = new GameObject(name);
            Transform t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = new Vector3(x, y, z);
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            t.localScale = new Vector3(fitX, 1f, 1f);
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = c.font;
            tm.text = text;
            tm.fontSize = TextFontSize;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.richText = false;
            tm.color = c.whiteText;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = c.textMat != null ? c.textMat : c.font.material;
            c.textLabels++;
            return tm;
        }

        /// <summary>Two-sided green street-name blade (border + face + condensed TextMesh on both sides) centred
        /// on local (0, y, 0). axis = 0: plate spans local X, faces +-Z (toward the road / lots); axis = 1: spans
        /// local Z, faces +-X (readable walking along the street).
        ///
        /// Facing convention (same as BuildStopSign): a legacy TextMesh label is readable from its local -Z side.
        /// Euler(0, 0, 0) reads from -Z, Euler(0, 180, 0) from +Z, Euler(0, -90, 0) from +X, Euler(0, 90, 0) from -X.
        /// So every label sits proud on the side it is readable from: +-0.035 on the 0.06-thick face plate (5 mm
        /// proud, border half-thickness 0.025). The face plate uses the transparent-queue material (renderQueue
        /// 3000): a nearer TextMesh is sorted after it and the opaque face overwrites the far label's glyphs,
        /// which legacy TextMesh would otherwise draw straight through the plate (mirrored bleed).</summary>
        private static void NameBlade(Ctx c, Transform parent, string text, float y, int axis, float plateW)
        {
            float border = plateW + 0.08f;
            float inner = plateW - 0.10f;
            float fit = FitScaleX(text, inner, NameTextCharSize);
            Material face = c.signFace != null ? c.signFace : c.white;
            if (axis == 0)
            {
                Box(c, parent, "PlateBorder", 0f, y, 0f, border, 0.30f, 0.05f, c.white);
                Box(c, parent, "PlateFace", 0f, y, 0f, plateW, 0.22f, 0.06f, face);
                // -Z side: proud at z = -0.035, yaw 0 (readable from -Z); +Z side: proud at z = +0.035, yaw 180.
                Label(c, parent, "NameText", text, 0f, y, -0.035f, 0f, NameTextCharSize, fit);
                Label(c, parent, "NameTextBack", text, 0f, y, 0.035f, 180f, NameTextCharSize, fit);
            }
            else
            {
                Box(c, parent, "PlateBorderX", 0f, y, 0f, 0.05f, 0.30f, border, c.white);
                Box(c, parent, "PlateFaceX", 0f, y, 0f, 0.06f, 0.22f, plateW, face);
                // +X side: proud at x = +0.035, yaw -90 (readable from +X); -X side: proud at x = -0.035, yaw +90.
                Label(c, parent, "NameTextX", text, 0.035f, y, 0f, -90f, NameTextCharSize, fit);
                Label(c, parent, "NameTextXBack", text, -0.035f, y, 0f, 90f, NameTextCharSize, fit);
            }
        }

        private static string UpperName(StreetSpec s)
        {
            if (s == null) return null;
            if (!string.IsNullOrEmpty(s.name)) return s.name.ToUpperInvariant();
            return s.kind.ToString().ToUpperInvariant();
        }

        /// <summary>Nearest perpendicular non-alley street crossing street s within maxAlong metres of the pole.</summary>
        private static StreetSpec NearestCrossStreet(Ctx c, StreetSpec s, float along, float maxAlong)
        {
            StreetSpec best = null;
            float bestD = maxAlong;
            for (int i = 0; i < c.L.streets.Count; i++)
            {
                StreetSpec o = c.L.streets[i];
                if (ReferenceEquals(o, s) || o.eastWest == s.eastWest || o.kind == StreetKind.Alley) continue;
                if (string.IsNullOrEmpty(o.name)) continue;
                if (!s.rect.Overlaps(o.rect, 0.01f)) continue;
                float d = Mathf.Abs(o.centerCoord - along);
                if (d <= bestD) { bestD = d; best = o; }
            }
            return best;
        }

        // ------------------------------------------------------------------ traffic signals (mast arms)

        private static bool SignalSpotFree(Ctx c, float x, float z, out int si, out int side, out float along)
        {
            if (!OnSidewalk(x, z, 0.35f, c.L.streets, out si, out side, out along, out float bandPos)) return false;
            if (bandPos < 0.5f || bandPos > 1.5f) return false;
            if (!SpotAllowed(c, x, z, 0.35f)) return false;
            if (!OccFree(c, si, side, along, 0.45f, 0.2f)) return false;
            return true;
        }

        private static void BuildSignals(Ctx c, Transform root)
        {
            for (int k = 0; k < c.interCount; k++)
            {
                float ix = c.interX[k], iz = c.interZ[k], hE = c.interHalfEW[k], hN = c.interHalfNS[k];
                bool nsGreen = (k & 1) == 0;
                int sx0 = (k & 1) == 0 ? 1 : -1;
                int sz0 = (k & 2) == 0 ? 1 : -1;
                // Two masts per intersection on opposite corners: mast 1 prefers the EW street's sidewalk at
                // (sx0, sz0) with its arm over the EW road, mast 2 the opposite corner on the NS street's sidewalk
                // with its arm over the NS road; the remaining corners are fallbacks when a corner is blocked.
                for (int m = 0; m < 2; m++)
                {
                    int sxA = m == 0 ? sx0 : -sx0;
                    int szA = m == 0 ? sz0 : -sz0;
                    bool built = false;
                    for (int cand = 0; cand < 8 && !built; cand++)
                    {
                        int corner = cand >> 1;                       // 0: preferred, 1: opposite, 2/3: remaining two
                        bool ewStreet = ((cand & 1) == (m == 0 ? 0 : 1));
                        int sx = (corner & 1) == 0 ? sxA : -sxA;
                        int sz = (corner & 2) == 0 ? szA : -szA;
                        if (TryBuildMast(c, root, ix, iz, hE, hN, sx, sz, ewStreet, nsGreen)) built = true;
                    }
                }
            }
        }

        /// <summary>One mast-arm signal: corner pole, horizontal arm reaching over the road the pole's sidewalk
        /// belongs to, a 3-lens head hanging over the inner lane of the pole's side facing that traffic, and a
        /// pedestrian signal box facing across the road. World-aligned group (yaw 0).</summary>
        private static bool TryBuildMast(Ctx c, Transform root, float ix, float iz, float hE, float hN,
            int sx, int sz, bool ewStreet, bool nsGreen)
        {
            float px, pz;
            if (ewStreet) { px = ix + sx * (hN + SidewalkWidth + 0.8f); pz = iz + sz * (hE + 1.0f); }
            else { px = ix + sx * (hN + 1.0f); pz = iz + sz * (hE + SidewalkWidth + 0.8f); }
            if (!SignalSpotFree(c, px, pz, out int si, out int side, out float along)) return false;

            bool showGreen = (sx > 0) == nsGreen;
            Transform g = Group(root, "Signal_" + c.signals, new Vector3(px, SidewalkTopY, pz), 0f);
            Cyl(c, g, "Pole", 0f, 0f, 0f, 0.24f, 5.75f, c.iron, true);
            Cyl(c, g, "PoleBase", 0f, 0f, 0f, 0.42f, 0.30f, c.housing);
            float half = ewStreet ? hE : hN;              // half width of the road the arm reaches over
            float reach = 1.0f + half * 0.78f;            // pole -> head: lands over the inner lane of the pole's side
            float ax = ewStreet ? 0f : -sx;               // direction toward the road centre (X for NS streets)
            float az = ewStreet ? -sz : 0f;               // direction toward the road centre (Z for EW streets)
            float hx = ax * (reach - 0.15f), hz = az * (reach - 0.15f);
            if (ewStreet)
            {
                Box(c, g, "MastArm", ax * reach * 0.5f, 5.50f, az * reach * 0.5f, 0.15f, 0.15f, reach, c.iron);
                Box(c, g, "Bracket", hx, 5.44f, hz, 0.09f, 0.14f, 0.09f, c.iron);
                Box(c, g, "Head", hx, 4.84f, hz, 0.30f, 1.08f, 0.42f, c.housing);
                float lx = hx + sz * 0.18f;
                Sph(c, g, "LensRed", lx, 5.16f, hz, 0.10f, 0.24f, 0.24f, showGreen ? c.sigRedOff : c.sigRedOn);
                Sph(c, g, "LensAmber", lx, 4.84f, hz, 0.10f, 0.24f, 0.24f, c.sigAmberOff);
                Sph(c, g, "LensGreen", lx, 4.52f, hz, 0.10f, 0.24f, 0.24f, showGreen ? c.sigGreenOn : c.sigGreenOff);
                Box(c, g, "PedBox", 0f, 2.75f, -sz * 0.20f, 0.36f, 0.38f, 0.20f, c.housing);
                Box(c, g, "PedLens", 0f, 2.75f, -sz * 0.31f, 0.24f, 0.24f, 0.03f, showGreen ? c.sigRedOn : c.sigGreenOn);
            }
            else
            {
                Box(c, g, "MastArm", ax * reach * 0.5f, 5.50f, az * reach * 0.5f, reach, 0.15f, 0.15f, c.iron);
                Box(c, g, "Bracket", hx, 5.44f, hz, 0.09f, 0.14f, 0.09f, c.iron);
                Box(c, g, "Head", hx, 4.84f, hz, 0.42f, 1.08f, 0.30f, c.housing);
                float lz = hz - sx * 0.18f;   // high-x side traffic travels +Z (approaches from -Z): face normal -sx
                Sph(c, g, "LensRed", hx, 5.16f, lz, 0.24f, 0.24f, 0.10f, showGreen ? c.sigRedOff : c.sigRedOn);
                Sph(c, g, "LensAmber", hx, 4.84f, lz, 0.24f, 0.24f, 0.10f, c.sigAmberOff);
                Sph(c, g, "LensGreen", hx, 4.52f, lz, 0.24f, 0.24f, 0.10f, showGreen ? c.sigGreenOn : c.sigGreenOff);
                Box(c, g, "PedBox", -sx * 0.20f, 2.75f, 0f, 0.20f, 0.38f, 0.36f, c.housing);
                Box(c, g, "PedLens", -sx * 0.31f, 2.75f, 0f, 0.03f, 0.24f, 0.24f, showGreen ? c.sigRedOn : c.sigGreenOn);
            }
            AddOcc(c, si, side, along, 0.45f);
            c.signals++;
            return true;
        }

        // ------------------------------------------------------------------ crosswalks + stop bars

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

        /// <summary>White stop bar across the approach lane of a crosswalk that crosses the NS street at cz
        /// (zSide = +1: crosswalk on the +Z side of the intersection; traffic comes from +Z travelling -Z and keeps
        /// right, i.e. the -X half; zSide = -1: traffic from -Z travels +Z on the +X half).</summary>
        private static void StopBarNS(Ctx c, Transform roadRoot, StreetSpec hit, float ix, float cz, int zSide)
        {
            float hb = hit.width * 0.5f;
            if (hb < 2.5f) return;
            float zBar = cz + zSide * 1.25f;
            float w = hb - 0.6f;
            float xc = ix - zSide * hb * 0.5f;
            if (xc - w * 0.5f < hit.rect.minX + 0.15f || xc + w * 0.5f > hit.rect.maxX - 0.15f) return;
            if (zBar - 0.225f < hit.rect.minZ + 0.15f || zBar + 0.225f > hit.rect.maxZ - 0.15f) return;
            if (StripeBlocked(c, xc - w * 0.5f, zBar - 0.225f, xc + w * 0.5f, zBar + 0.225f)) return;
            Box(c, roadRoot, "StopBar", xc, RoadTopY, zBar, w, 0.03f, 0.45f, c.white);
            c.stopBars++;
        }

        /// <summary>White stop bar across the approach lane of a crosswalk that crosses the EW street at cx.</summary>
        private static void StopBarEW(Ctx c, Transform roadRoot, StreetSpec hit, float iz, float cx, int xSide)
        {
            float hb = hit.width * 0.5f;
            if (hb < 2.5f) return;
            float xBar = cx + xSide * 1.25f;
            float w = hb - 0.6f;
            float zc = iz + xSide * hb * 0.5f;
            if (zc - w * 0.5f < hit.rect.minZ + 0.15f || zc + w * 0.5f > hit.rect.maxZ - 0.15f) return;
            if (xBar - 0.225f < hit.rect.minX + 0.15f || xBar + 0.225f > hit.rect.maxX - 0.15f) return;
            if (StripeBlocked(c, xBar - 0.225f, zc - w * 0.5f, xBar + 0.225f, zc + w * 0.5f)) return;
            Box(c, roadRoot, "StopBar", xBar, RoadTopY, zc, 0.45f, 0.03f, w, c.white);
            c.stopBars++;
        }

        private static void CrosswalkAcrossNS(Ctx c, Transform root, Transform roadRoot, float ix, float iz, float cz)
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
            if (any)
            {
                c.crosswalkLegs++;
                StopBarNS(c, roadRoot, hit, ix, cz, cz >= iz ? 1 : -1);
            }
        }

        private static void CrosswalkAcrossEW(Ctx c, Transform root, Transform roadRoot, float ix, float iz, float cx)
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
            if (any)
            {
                c.crosswalkLegs++;
                StopBarEW(c, roadRoot, hit, iz, cx, cx >= ix ? 1 : -1);
            }
        }

        private static void BuildCrosswalks(Ctx c, Transform root, Transform roadRoot)
        {
            for (int k = 0; k < c.interCount; k++)
            {
                float ix = c.interX[k], iz = c.interZ[k], hE = c.interHalfEW[k], hN = c.interHalfNS[k];
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    CrosswalkAcrossNS(c, root, roadRoot, ix, iz, iz + sgn * (hE + 1.3f));
                    CrosswalkAcrossEW(c, root, roadRoot, ix, iz, ix + sgn * (hN + 1.3f));
                }
            }
        }

        // ------------------------------------------------------------------ lane arrows, parking lines, manholes

        private static void ArrowPoint(float baseYaw, float lx, float lz, out float rotX, out float rotZ)
        {
            float rad = baseYaw * Mathf.Deg2Rad;
            float cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
            rotX = lx * cs + lz * sn;
            rotZ = -lx * sn + lz * cs;
        }

        /// <summary>Small white lane arrow (shaft + two chevron head boxes) on the road top, pointing along
        /// dirSign * street axis, clipped to the street's asphalt rect.</summary>
        private static bool TryArrow(Ctx c, Transform root, StreetSpec s, float along, float acrossAbs, float dirSign)
        {
            if (c.arrows >= MaxArrows) return false;
            float x0 = s.eastWest ? along : acrossAbs;
            float z0 = s.eastWest ? acrossAbs : along;
            float dx = s.eastWest ? dirSign : 0f, dz = s.eastWest ? 0f : dirSign;
            float baseYaw = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
            // AABB half extents: 1.10 along the travel axis, 0.55 across.
            float ehx = s.eastWest ? 1.10f : 0.55f;
            float ehz = s.eastWest ? 0.55f : 1.10f;
            if (x0 - ehx < s.rect.minX + 0.15f || x0 + ehx > s.rect.maxX - 0.15f) return false;
            if (z0 - ehz < s.rect.minZ + 0.15f || z0 + ehz > s.rect.maxZ - 0.15f) return false;
            if (StripeBlocked(c, x0 - ehx, z0 - ehz, x0 + ehx, z0 + ehz)) return false;
            float y = RoadTopY;
            ArrowPoint(baseYaw, 0f, -0.30f, out float rx, out float rz);
            Prim(c, PrimitiveType.Cube, root, "ArrowShaft", new Vector3(x0 + rx, y, z0 + rz), new Vector3(0.18f, 0.03f, 1.90f), c.white, false, new Vector3(0f, baseYaw, 0f));
            ArrowPoint(baseYaw, 0.225f, 0.685f, out rx, out rz);
            Prim(c, PrimitiveType.Cube, root, "ArrowHeadR", new Vector3(x0 + rx, y, z0 + rz), new Vector3(0.15f, 0.03f, 0.80f), c.white, false, new Vector3(0f, baseYaw - 40f, 0f));
            ArrowPoint(baseYaw, -0.225f, 0.685f, out rx, out rz);
            Prim(c, PrimitiveType.Cube, root, "ArrowHeadL", new Vector3(x0 + rx, y, z0 + rz), new Vector3(0.15f, 0.03f, 0.80f), c.white, false, new Vector3(0f, baseYaw + 40f, 0f));
            c.arrows++;
            return true;
        }

        private static bool LaneArrowStreet(StreetSpec s)
        {
            if (s.width < 12f) return false;
            return s.kind == StreetKind.Avenue || s.kind == StreetKind.Boulevard || s.kind == StreetKind.Highway;
        }

        private static void BuildRoadMarkings(Ctx c, Transform root)
        {
            List<StreetSpec> streets = c.L.streets;

            // Lane direction arrows on avenues / boulevards / highways near intersections (one per approach lane).
            for (int k = 0; k < c.interCount && c.arrows < MaxArrows; k++)
            {
                float ix = c.interX[k], iz = c.interZ[k], hE = c.interHalfEW[k], hN = c.interHalfNS[k];
                int ewIdx = c.interEwIdx[k], nsIdx = c.interNsIdx[k];
                if (ewIdx >= 0 && ewIdx < streets.Count)
                {
                    StreetSpec s = streets[ewIdx];
                    if (LaneArrowStreet(s) && c.arrows < MaxArrows)
                    {
                        float half = s.width * 0.5f;
                        float d = hN + 1.3f + 1.25f + 4.0f;           // crosswalk + stop bar + arrow run-in
                        TryArrow(c, root, s, ix - d, iz - half * 0.5f, 1f);   // +X-bound lane (low side)
                        TryArrow(c, root, s, ix + d, iz + half * 0.5f, -1f);  // -X-bound lane (high side)
                    }
                }
                if (nsIdx >= 0 && nsIdx < streets.Count)
                {
                    StreetSpec s = streets[nsIdx];
                    if (LaneArrowStreet(s) && c.arrows < MaxArrows)
                    {
                        float half = s.width * 0.5f;
                        float d = hE + 1.3f + 1.25f + 4.0f;
                        TryArrow(c, root, s, iz - d, ix + half * 0.5f, 1f);   // +Z-bound lane (high x side, approaches from -Z)
                        TryArrow(c, root, s, iz + d, ix - half * 0.5f, -1f);  // -Z-bound lane (low x side, approaches from +Z)
                    }
                }
            }

            // Parking lane lines + a kerb paint mark on a few avenue / street blocks.
            int sides = 0;
            for (int i = 0; i < streets.Count && sides < MaxParkingLineSides; i++)
            {
                StreetSpec s = streets[i];
                if (s.kind == StreetKind.Alley || s.width < 12f) continue;
                if (s.kind != StreetKind.Avenue && s.kind != StreetKind.Street && s.kind != StreetKind.Boulevard) continue;
                float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
                float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
                if (a1 - a0 < 60f) continue;
                int side = ((i & 1) == 0) ? 1 : -1;
                int salt = 12000 + i * 167;
                float start = a0 + 16f + Hash01(salt, 1, c.seed) * 14f;
                float half = s.width * 0.5f;
                float acrossLine = side * (half - 2.15f);
                float acrossKerb = side * (half - 0.20f);
                int laid = 0;
                for (int seg = 0; seg < 4; seg++)
                {
                    float along = start + seg * 6.6f;
                    if (along - 2.75f < a0 + 0.3f || along + 2.75f > a1 - 0.3f) continue;
                    if (InCrossingCut(s, along, 6.5f, streets)) continue;
                    float x, z;
                    if (s.eastWest) { x = along; z = s.centerCoord + acrossLine; }
                    else { x = s.centerCoord + acrossLine; z = along; }
                    float hx = s.eastWest ? 2.75f : 0.05f, hz = s.eastWest ? 0.05f : 2.75f;
                    if (StripeBlocked(c, x - hx, z - hz, x + hx, z + hz)) continue;
                    if (s.eastWest) Box(c, root, "ParkingLine", x, RoadTopY, z, 5.5f, 0.03f, 0.10f, c.white);
                    else Box(c, root, "ParkingLine", x, RoadTopY, z, 0.10f, 0.03f, 5.5f, c.white);
                    c.parkingLines++;
                    laid++;
                }
                if (laid == 0) continue;
                sides++;
                // Kerb paint (no-parking yellow) just ahead of the block start.
                float kAlong = start - 4.2f;
                if (kAlong - 1.1f >= a0 + 0.3f && kAlong + 1.1f <= a1 - 0.3f && !InCrossingCut(s, kAlong, 3.2f, streets))
                {
                    float x, z;
                    if (s.eastWest) { x = kAlong; z = s.centerCoord + acrossKerb; }
                    else { x = s.centerCoord + acrossKerb; z = kAlong; }
                    float hx = s.eastWest ? 1.1f : 0.11f, hz = s.eastWest ? 0.11f : 1.1f;
                    if (!StripeBlocked(c, x - hx, z - hz, x + hx, z + hz))
                    {
                        if (s.eastWest) Box(c, root, "KerbPaint", x, RoadTopY, z, 2.2f, 0.03f, 0.22f, c.paintYellow);
                        else Box(c, root, "KerbPaint", x, RoadTopY, z, 0.22f, 0.03f, 2.2f, c.paintYellow);
                        c.curbMarks++;
                    }
                }
            }

            // Manhole covers in intersection boxes (flat cast-iron discs, on the road top).
            for (int k = 0; k < c.interCount && c.manholes < MaxManholes; k += 2)
            {
                float ix = c.interX[k], iz = c.interZ[k], hE = c.interHalfEW[k], hN = c.interHalfNS[k];
                float x = ix + 1.2f, z = iz - 1.0f;
                if (Mathf.Abs(x - ix) > hN - 0.6f || Mathf.Abs(z - iz) > hE - 0.6f) continue;
                if (StripeBlocked(c, x - 0.45f, z - 0.45f, x + 0.45f, z + 0.45f)) continue;
                Prim(c, PrimitiveType.Cylinder, root, "Manhole", new Vector3(x, RoadTopY + 0.01f, z), new Vector3(0.80f, 0.01f, 0.80f), c.iron, false, Vector3.zero);
                c.manholes++;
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
                else if (type == 4) { half = 0.80f; rad = 0.60f; }   // street-name sign pole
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
                    // Tidy pairing: a matching trash bin 1.95 m along the same sidewalk when the spot is free.
                    if (Hash01(salt + slot, 21, c.seed) < 0.6f)
                    {
                        float binAlong = p + 1.95f;
                        if (SidewalkSpot(c, si, side, binAlong, 0.92f, 0.45f, 0.35f, 0.34f, 0.35f, out float binX, out float binZ))
                        {
                            Transform bg = Group(root, "TrashCan_" + c.trashCans, new Vector3(binX, SidewalkTopY, binZ), alongYaw);
                            Cyl(c, bg, "Body", 0f, 0f, 0f, 0.44f, 0.80f, c.trashDark);
                            Cyl(c, bg, "Rim", 0f, 0.78f, 0f, 0.50f, 0.06f, c.iron);
                            AddOcc(c, si, side, binAlong, 0.34f);
                            c.trashCans++;
                        }
                    }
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
                    Box(c, g, "Post", 0f, 0.55f, 0f, 0.14f, 1.10f, 0.14f, c.wood);
                    Box(c, g, "Box", 0f, 1.27f, 0f, 0.46f, 0.34f, 0.36f, c.mailBlue);
                    Box(c, g, "Lid", 0f, 1.46f, 0f, 0.50f, 0.07f, 0.40f, c.mailBlue);
                    Box(c, g, "Label", 0f, 1.29f, 0.185f, 0.26f, 0.11f, 0.02f, c.white);
                    c.mailboxes++;
                }
                else
                {
                    BuildStreetNameSign(c, root, s, x, z, alongYaw, p);
                    c.namePoles++;
                }
                AddOcc(c, si, side, p, half);
            }
        }

        /// <summary>Readable street-name sign at the street's alongYaw (local X along the street, local Z across it):
        /// metal post, crossbar bracket, a green blade spanning the street axis with the street's own name (TextMesh on
        /// both faces, readable from the road / both sidewalks) and, when a perpendicular named street crosses within
        /// 30 m, a second blade at right angles spanning the kerb line that carries the crossing street's name.</summary>
        private static void BuildStreetNameSign(Ctx c, Transform root, StreetSpec s, float x, float z, float alongYaw, float poleAlong)
        {
            Transform g = Group(root, "StreetNamePole_" + c.namePoles, new Vector3(x, SidewalkTopY, z), alongYaw);
            Cyl(c, g, "Post", 0f, 0f, 0f, 0.09f, 3.05f, c.iron, true);
            Box(c, g, "Crossbar", 0f, 2.86f, 0f, 0.18f, 0.06f, 0.18f, c.iron);
            string own = UpperName(s);
            if (!string.IsNullOrEmpty(own)) NameBlade(c, g, own, 2.86f, 0, PlateWidthFor(own));
            StreetSpec cross = NearestCrossStreet(c, s, poleAlong, 30f);
            if (cross != null)
            {
                string other = UpperName(cross);
                if (!string.IsNullOrEmpty(other)) NameBlade(c, g, other, 2.50f, 1, PlateWidthFor(other));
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

        // ------------------------------------------------------------------ utility poles + sagging wires

        /// <summary>Thin box beam from local point a to local point b in the parent's frame.</summary>
        private static void Beam(Ctx c, Transform parent, string name, Vector3 a, Vector3 b, float thick, Material mat)
        {
            float dx = b.x - a.x, dy = b.y - a.y, dz = b.z - a.z;
            float len = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 0.05f) return;
            float yaw = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(dy / len, -1f, 1f)) * Mathf.Rad2Deg;
            Prim(c, PrimitiveType.Cube, parent, name, new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, (a.z + b.z) * 0.5f),
                new Vector3(thick, thick, len), mat, false, new Vector3(pitch, yaw, 0f));
        }

        /// <summary>Two sagging wires (2 straight segments each) from the previous pole to this pole's group
        /// (group at the new pole, local +Z along the street). No colliders on wires.</summary>
        private static void WireSpan(Ctx c, Transform group, float yaw, float prevWorldDx, float prevWorldDz, float attachY)
        {
            float rad = yaw * Mathf.Deg2Rad;
            float cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
            float lx = prevWorldDx * cs - prevWorldDz * sn;
            float lz = prevWorldDx * sn + prevWorldDz * cs;
            const float sag = 0.62f;
            for (int w = 0; w < 2; w++)
            {
                float off = w == 0 ? -0.55f : 0.55f;
                Vector3 a = new Vector3(lx + off, attachY, lz);
                Vector3 b = new Vector3(off, attachY, 0f);
                Vector3 mid = new Vector3((a.x + b.x) * 0.5f, attachY - sag, (a.z + b.z) * 0.5f);
                Beam(c, group, "WireA", a, mid, WireThickness, c.iron);
                Beam(c, group, "WireB", mid, b, WireThickness, c.iron);
            }
            c.wires += 2;
        }

        private static void BuildUtilityPoles(Ctx c, Transform root)
        {
            for (int si = 0; si < c.L.streets.Count && c.utilityPoles < MaxUtilityPoles; si++)
            {
                StreetSpec s = c.L.streets[si];
                if (s.kind != StreetKind.Street && s.kind != StreetKind.Highway) continue; // residential / industrial streets
                float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
                float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
                if (a1 - a0 < 90f) continue;
                int salt = 13000 + si * 173;
                float step = 30f + Hash01(salt, 1, c.seed) * 6f;   // 30..36 m between poles
                float start = a0 + 14f + Hash01(salt, 2, c.seed) * (step - 8f);
                int side = ((si & 1) == 0) ? -1 : 1;               // one side per street, at the back edge of the sidewalk
                float alongYaw = s.eastWest ? 0f : 90f;
                int onStreet = 0;
                bool hasPrev = false;
                float prevX = 0f, prevZ = 0f, prevAlong = 0f;
                for (float p = start; p <= a1 - 9f && onStreet < 6 && c.utilityPoles < MaxUtilityPoles; )
                {
                    if (!SidewalkSpot(c, si, side, p, 1.62f, 0.95f, 0.30f, 0.42f, 0.5f, out float x, out float z))
                    {
                        p += 2.0f;      // nudge along until a free spot is found (keeps the wire chain alive)
                        continue;
                    }
                    Transform g = Group(root, "UtilityPole_" + c.utilityPoles, new Vector3(x, SidewalkTopY, z), alongYaw);
                    Cyl(c, g, "Pole", 0f, 0f, 0f, 0.26f, 6.80f, c.wood, true);
                    Box(c, g, "Crossarm", 0f, 6.45f, 0f, 1.70f, 0.10f, 0.10f, c.wood);
                    Cyl(c, g, "InsulatorL", -0.55f, 6.50f, 0f, 0.09f, 0.14f, c.glass);
                    Cyl(c, g, "InsulatorR", 0.55f, 6.50f, 0f, 0.09f, 0.14f, c.glass);
                    if (hasPrev && p - prevAlong <= step * 1.6f + 4f)
                        WireSpan(c, g, alongYaw, prevX - x, prevZ - z, 6.30f);
                    AddOcc(c, si, side, p, 0.42f);
                    prevX = x; prevZ = z; prevAlong = p; hasPrev = true;
                    c.utilityPoles++;
                    onStreet++;
                    p += step;
                }
            }
        }

        // ------------------------------------------------------------------ parking meters

        private static void BuildParkingMeters(Ctx c, Transform root)
        {
            int streetsPicked = 0;
            for (int si = 0; si < c.L.streets.Count && c.parkingMeters < MaxParkingMeters && streetsPicked < 5; si++)
            {
                StreetSpec s = c.L.streets[si];
                if (s.kind != StreetKind.Avenue && s.kind != StreetKind.Street) continue;
                if (s.width < 12f) continue;
                float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
                float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
                if (a1 - a0 < 70f) continue;
                int salt = 14000 + si * 179;
                int side = ((si & 1) == 0) ? 1 : -1;
                float alongYaw = s.eastWest ? 0f : 90f;
                float start = a0 + 16f + Hash01(salt, 1, c.seed) * 18f;
                int placed = 0;
                for (int mIdx = 0; mIdx < 6 && c.parkingMeters < MaxParkingMeters; mIdx++)
                {
                    float along = start + mIdx * 8.0f;
                    if (!SidewalkSpot(c, si, side, along, 0.48f, 0.55f, 0.25f, 0.22f, 0.35f, out float x, out float z)) continue;
                    Transform g = Group(root, "ParkingMeter_" + c.parkingMeters, new Vector3(x, SidewalkTopY, z), FacingYaw(alongYaw, side));
                    Cyl(c, g, "Post", 0f, 0f, 0f, 0.07f, 1.05f, c.iron);
                    Box(c, g, "Head", 0f, 1.19f, 0.02f, 0.20f, 0.28f, 0.12f, c.housing);
                    Box(c, g, "Display", 0f, 1.23f, 0.085f, 0.12f, 0.08f, 0.02f, c.glass);
                    Sph(c, g, "Cap", 0f, 1.35f, 0.02f, 0.18f, 0.10f, 0.14f, c.iron);
                    AddOcc(c, si, side, along, 0.22f);
                    c.parkingMeters++;
                    placed++;
                }
                if (placed > 0) streetsPicked++;
            }
        }

        // ------------------------------------------------------------------ bus shelters

        private static void BuildBusStops(Ctx c, Transform root)
        {
            int built = 0;
            for (int si = 0; si < c.L.streets.Count && built < MaxBusStops; si++)
            {
                StreetSpec s = c.L.streets[si];
                if (s.kind == StreetKind.Alley || s.kind == StreetKind.Highway || s.width < 14f) continue;
                float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
                float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
                float len = a1 - a0;
                if (len < 80f) continue;
                int salt = 15000 + si * 181;
                int side = ((si + built) & 1) == 0 ? 1 : -1;
                float alongYaw = s.eastWest ? 0f : 90f;
                for (int t = 0; t < 4; t++)
                {
                    float along = a0 + 26f + Hash01(salt + t, 1, c.seed) * (len - 52f);
                    if (!SidewalkSpot(c, si, side, along, 1.28f, 2.9f, 0.70f, 2.45f, 0.6f, out float x, out float z)) continue;
                    Transform g = Group(root, "BusShelter_" + c.busStops, new Vector3(x, SidewalkTopY, z), FacingYaw(alongYaw, side));
                    BuildBusShelter(c, g);
                    AddOcc(c, si, side, along, 2.45f);
                    c.busStops++;
                    built++;
                    break;
                }
            }
        }

        /// <summary>Bus shelter in a road-facing local frame (local +Z toward the road, local X along the street).</summary>
        private static void BuildBusShelter(Ctx c, Transform g)
        {
            Box(c, g, "Roof", 0f, 2.32f, -0.06f, 3.30f, 0.10f, 1.42f, c.housing);
            Box(c, g, "BackGlass", 0f, 1.20f, -0.62f, 2.92f, 1.90f, 0.05f, c.glass);
            Box(c, g, "SideGlassL", -1.44f, 1.20f, -0.20f, 0.05f, 1.90f, 0.80f, c.glass);
            Box(c, g, "SideGlassR", 1.44f, 1.20f, -0.20f, 0.05f, 1.90f, 0.80f, c.glass);
            Box(c, g, "PostL", -1.44f, 1.12f, 0.48f, 0.10f, 2.24f, 0.10f, c.iron, true);
            Box(c, g, "PostR", 1.44f, 1.12f, 0.48f, 0.10f, 2.24f, 0.10f, c.iron, true);
            Box(c, g, "BackPostL", -1.44f, 1.12f, -0.62f, 0.09f, 2.24f, 0.09f, c.iron);
            Box(c, g, "BackPostR", 1.44f, 1.12f, -0.62f, 0.09f, 2.24f, 0.09f, c.iron);
            Box(c, g, "Seat", 0f, 0.52f, -0.28f, 2.10f, 0.08f, 0.42f, c.wood);
            Box(c, g, "LegL", -0.85f, 0.26f, -0.28f, 0.08f, 0.52f, 0.34f, c.iron);
            Box(c, g, "LegR", 0.85f, 0.26f, -0.28f, 0.08f, 0.52f, 0.34f, c.iron);
            // Route sign at the up-street end: plate faces along the walk (readable approaching from both sides).
            Cyl(c, g, "RoutePole", 2.05f, 0f, -0.50f, 0.07f, 2.42f, c.iron);
            Box(c, g, "RoutePlate", 2.05f, 2.16f, -0.50f, 0.06f, 0.62f, 0.72f, c.white);
            Box(c, g, "RouteFace", 2.05f, 2.16f, -0.50f, 0.07f, 0.52f, 0.62f, c.signFaceBlue != null ? c.signFaceBlue : c.mailBlue);
            string bus = "BUS";
            float fit = FitScaleX(bus, 0.48f, BusTextCharSize);
            // Labels 7 mm proud of the 0.07-thick face on the side each one reads from (yaw -90 -> +X, +90 -> -X).
            Label(c, g, "BusText", bus, 2.05f + 0.042f, 2.16f, -0.50f, -90f, BusTextCharSize, fit);
            Label(c, g, "BusTextBack", bus, 2.05f - 0.042f, 2.16f, -0.50f, 90f, BusTextCharSize, fit);
        }

        // ------------------------------------------------------------------ phone booths

        private static void BuildPhoneBooths(Ctx c, Transform root)
        {
            int built = 0;
            for (int si = 0; si < c.L.streets.Count && built < MaxPhoneBooths; si++)
            {
                StreetSpec s = c.L.streets[si];
                if (s.kind == StreetKind.Alley || s.kind == StreetKind.Highway || s.kind == StreetKind.Waterfront || s.width < 12f) continue;
                float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
                float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
                float len = a1 - a0;
                if (len < 60f) continue;
                int salt = 16000 + si * 191;
                int side = ((si + built) & 1) == 0 ? -1 : 1;
                float alongYaw = s.eastWest ? 0f : 90f;
                for (int t = 0; t < 4; t++)
                {
                    float along = a0 + 22f + Hash01(salt + t, 1, c.seed) * (len - 44f);
                    if (!SidewalkSpot(c, si, side, along, 1.12f, 1.0f, 0.55f, 0.75f, 0.6f, out float x, out float z)) continue;
                    Transform g = Group(root, "PhoneBooth_" + c.phoneBooths, new Vector3(x, SidewalkTopY, z), FacingYaw(alongYaw, side));
                    BuildPhoneBooth(c, g);
                    AddOcc(c, si, side, along, 0.75f);
                    c.phoneBooths++;
                    built++;
                    break;
                }
            }
        }

        /// <summary>Phone booth, road-facing local frame (local +Z toward the road).</summary>
        private static void BuildPhoneBooth(Ctx c, Transform g)
        {
            Box(c, g, "Base", 0f, 0.07f, 0f, 0.94f, 0.14f, 0.94f, c.iron, true);
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                    Box(c, g, "Post", ix * 0.43f, 1.18f, iz * 0.43f, 0.08f, 2.10f, 0.08f, c.iron);
            Box(c, g, "BackGlass", 0f, 1.03f, -0.43f, 0.80f, 1.76f, 0.04f, c.glass);
            Box(c, g, "SideGlassL", -0.43f, 1.03f, 0f, 0.04f, 1.76f, 0.80f, c.glass);
            Box(c, g, "SideGlassR", 0.43f, 1.03f, 0f, 0.04f, 1.76f, 0.80f, c.glass);
            Box(c, g, "FrontGlass", 0f, 1.03f, 0.43f, 0.80f, 1.76f, 0.04f, c.glass);
            // Sign bands use the transparent-queue blue face material so each band sorts between the two PHONE labels
            // and overwrites the far label's glyphs (same scheme as NameBlade).
            Material band = c.signFaceBlue != null ? c.signFaceBlue : c.mailBlue;
            Box(c, g, "SignBand", 0f, 2.04f, 0.43f, 0.90f, 0.26f, 0.10f, band);
            Box(c, g, "SignBandBack", 0f, 2.04f, -0.43f, 0.90f, 0.26f, 0.10f, band);
            Box(c, g, "Roof", 0f, 2.29f, 0f, 1.06f, 0.10f, 1.06f, c.housing);
            Box(c, g, "Light", 0f, 1.88f, 0f, 0.50f, 0.05f, 0.50f, c.headlight);
            string phone = "PHONE";
            float fit = FitScaleX(phone, 0.80f, PhoneTextCharSize);
            // +Z (road) side label is proud at z = +0.49 and reads from +Z -> yaw 180; the -Z (lot) side label is
            // proud at z = -0.49 and reads from -Z -> yaw 0 (TextMesh readable face = local -Z).
            Label(c, g, "PhoneText", phone, 0f, 2.04f, 0.49f, 180f, PhoneTextCharSize, fit);
            Label(c, g, "PhoneTextBack", phone, 0f, 2.04f, -0.49f, 0f, PhoneTextCharSize, fit);
        }

        // ------------------------------------------------------------------ newspaper boxes

        private static void BuildNewsBoxes(Ctx c, Transform root)
        {
            // 1-2 single-colour newspaper-box rows on a mid-block sidewalk (never on a crosswalk corner): the slot
            // starts 14..22 m past the intersection corner and must clear crossing cuts, rework frontages, lots, etc.
            // Pass 0 prefers Main St frontage (where the player walks); pass 1 is the general fallback.
            int clusters = 0;
            for (int pass = 0; pass < 2 && clusters < MaxNewsClusters; pass++)
            {
                for (int k = 0; k < c.interCount && clusters < MaxNewsClusters; k++)
                {
                    float ix = c.interX[k], iz = c.interZ[k], hE = c.interHalfEW[k], hN = c.interHalfNS[k];
                    for (int ci = 0; ci < 4 && clusters < MaxNewsClusters; ci++)
                    {
                        int sx = (ci & 1) == 0 ? 1 : -1;
                        int sz = (ci & 2) == 0 ? 1 : -1;
                        // Try the east-west street's sidewalk near the corner, then the north-south street's.
                        for (int opt = 0; opt < 2 && clusters < MaxNewsClusters; opt++)
                        {
                            int si = opt == 0 ? c.interEwIdx[k] : c.interNsIdx[k];
                            if (si < 0 || si >= c.L.streets.Count) continue;
                            StreetSpec s = c.L.streets[si];
                            if (s.kind == StreetKind.Alley) continue;
                            if (pass == 0 && !(opt == 0 && !string.IsNullOrEmpty(s.name) && s.name.StartsWith("Main", StringComparison.Ordinal))) continue;
                            int side = opt == 0 ? sz : sx;
                            float halfCross = opt == 0 ? hN : hE;
                            float sign = opt == 0 ? sx : sz;
                            int salt = k * 31 + ci * 7 + opt * 3;
                            float setback = 14f + Hash01(salt, 61, c.seed) * 8f;      // 14..22 m clear of the corner
                            float along = (opt == 0 ? ix : iz) + sign * (halfCross + SidewalkWidth + setback);
                            int count = 3 + ((k + ci + opt) & 1);
                            if (count > MaxNewsPerCluster) count = MaxNewsPerCluster;
                            if (!SidewalkSpot(c, si, side, along, 1.42f, 0.35f, 0.55f, 1.05f, 0.45f, out float x, out float z)) continue;
                            BuildNewsRow(c, root, clusters, s, x, z, side, count);
                            AddOcc(c, si, side, along, 1.05f);
                            clusters++;
                        }
                    }
                }
            }
            c.newsClusters = clusters;
        }

        /// <summary>One newspaper-box row, road-facing frame (local +Z toward the road, X along the street): all
        /// boxes in the row share one colour; each box = iron pedestal, coloured body, dark glass window pane, white
        /// masthead strip and a metal coin-slot plate (5 prims).</summary>
        private static void BuildNewsRow(Ctx c, Transform root, int rowId, StreetSpec s, float x, float z, int side, int count)
        {
            float alongYaw = s.eastWest ? 0f : 90f;
            Transform g = Group(root, "NewsBox_" + rowId, new Vector3(x, SidewalkTopY, z), FacingYaw(alongYaw, side));
            Material body = (rowId & 1) == 0 ? c.newsRed : c.newsBlue;
            float pitch = 0.46f;
            float x0 = -pitch * (count - 1) * 0.5f;
            for (int b = 0; b < count; b++)
            {
                float bx = x0 + b * pitch;
                Box(c, g, "Leg", bx, 0.12f, 0f, 0.36f, 0.24f, 0.32f, c.iron);
                Box(c, g, "Body", bx, 0.64f, 0f, 0.42f, 0.80f, 0.38f, body);
                Box(c, g, "Window", bx, 0.83f, 0.195f, 0.31f, 0.27f, 0.03f, c.glass);
                Box(c, g, "Masthead", bx, 1.05f, 0.17f, 0.36f, 0.07f, 0.08f, c.white);
                Box(c, g, "CoinSlot", bx, 0.60f, 0.20f, 0.10f, 0.08f, 0.03f, c.chrome);
                c.newsBoxes++;
            }
        }

        // ------------------------------------------------------------------ stop signs

        private static void BuildStopSigns(Ctx c, Transform root)
        {
            for (int k = 0; k < c.interCount && c.stopSigns < MaxStopSigns; k++)
            {
                float ix = c.interX[k], iz = c.interZ[k], hE = c.interHalfEW[k], hN = c.interHalfNS[k];
                // Two-way stop for the narrower road of an unequal crossing (the wider road keeps priority; equal
                // widths are the signalised 4-way crossings). No candidate when both halves are within 0.5 m.
                bool ewMinor;
                if (hE < hN - 0.5f) ewMinor = true;
                else if (hN < hE - 0.5f) ewMinor = false;
                else continue;
                int si = ewMinor ? c.interEwIdx[k] : c.interNsIdx[k];
                if (si < 0 || si >= c.L.streets.Count) continue;
                StreetSpec s = c.L.streets[si];
                if (s.kind == StreetKind.Alley) continue;
                float halfCross = ewMinor ? hN : hE;
                float cross = ewMinor ? ix : iz;
                // Yaw at which local +Z points along the street's +along direction (TextMesh reads from local -Z).
                float dirYaw = s.eastWest ? 90f : 0f;
                // Right-hand traffic: +along travel keeps right on the low side of an EW street, the high side of a NS street.
                int plusSide = s.eastWest ? -1 : 1;
                for (int a = 0; a < 2 && c.stopSigns < MaxStopSigns; a++)
                {
                    int side = a == 0 ? plusSide : -plusSide;   // right-hand kerb of the approach coming from -along / +along
                    float along = a == 0 ? cross - halfCross - 3.5f : cross + halfCross + 3.5f;
                    if (!SidewalkSpot(c, si, side, along, 1.05f, 0.25f, 0.30f, 0.35f, 0.4f, out float x, out float z)) continue;
                    float signYaw = a == 0 ? dirYaw : dirYaw + 180f;   // readable face looks at the oncoming lane
                    Transform g = Group(root, "StopSign_" + c.stopSigns, new Vector3(x, SidewalkTopY, z), signYaw);
                    BuildStopSign(c, g);
                    AddOcc(c, si, side, along, 0.35f);
                    c.stopSigns++;
                }
            }
        }

        /// <summary>Stop sign in a traffic-facing local frame (local +Z = the direction the approached traffic travels,
        /// so the TextMesh readable face (local -Z) looks at the oncoming lane; local X spans the kerb).</summary>
        private static void BuildStopSign(Ctx c, Transform g)
        {
            Cyl(c, g, "Post", 0f, 0f, 0f, 0.075f, 2.45f, c.iron);
            // Octagon-ish red plate: axis-aligned square + the same square rotated 45 deg (eight points) + proud face.
            Box(c, g, "PlateA", 0f, 2.18f, 0f, 0.62f, 0.62f, 0.03f, c.hydrantRed);
            Prim(c, PrimitiveType.Cube, g, "PlateB", new Vector3(0f, 2.18f, 0f), new Vector3(0.62f, 0.62f, 0.03f), c.hydrantRed, false, new Vector3(0f, 0f, 45f));
            Box(c, g, "PlateFace", 0f, 2.18f, 0f, 0.56f, 0.56f, 0.05f, c.hydrantRed);
            string stop = "STOP";
            float fit = FitScaleX(stop, 0.50f, SmallTextCharSize);
            // Proud at z = -0.03 on the traffic-facing side of the 0.05-thick PlateFace (-0.025); yaw 0 reads from
            // local -Z (= the oncoming lane, see BuildStopSigns).
            Label(c, g, "StopText", stop, 0f, 2.18f, -0.03f, 0f, SmallTextCharSize, fit);
        }

        // ------------------------------------------------------------------ bollards

        private static void BuildBollards(Ctx c, Transform root)
        {
            for (int k = 0; k < c.interCount && c.bollards < MaxBollards; k++)
            {
                float ix = c.interX[k], iz = c.interZ[k], hE = c.interHalfEW[k], hN = c.interHalfNS[k];
                int ci = k & 3;
                int sx = (ci & 1) == 0 ? 1 : -1;
                int sz = (ci & 2) == 0 ? 1 : -1;
                for (int b = 0; b < 2 && c.bollards < MaxBollards; b++)
                {
                    float along = ix + sx * (hN + SidewalkWidth + 0.6f + b * 1.5f);
                    bool ok = SidewalkSpot(c, c.interEwIdx[k], sz, along, 0.42f, 0.15f, 0.22f, 0.20f, 0.3f, out float x, out float z);
                    if (!ok)
                    {
                        float along2 = iz + sz * (hE + SidewalkWidth + 0.6f + b * 1.5f);
                        ok = SidewalkSpot(c, c.interNsIdx[k], sx, along2, 0.42f, 0.15f, 0.22f, 0.20f, 0.3f, out x, out z);
                    }
                    if (!ok) continue;
                    Transform g = Group(root, "Bollard_" + c.bollards, new Vector3(x, SidewalkTopY, z), 0f);
                    Cyl(c, g, "Post", 0f, 0f, 0f, 0.17f, 0.86f, c.iron);
                    Sph(c, g, "Cap", 0f, 0.88f, 0f, 0.19f, 0.12f, 0.19f, c.iron);
                    if (OnSidewalk(x, z, 0.15f, c.L.streets, out int osi, out int oside, out float oalong, out float obp))
                        AddOcc(c, osi, oside, oalong, 0.20f);
                    c.bollards++;
                }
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
            if (s.kind == StreetKind.Alley) return;
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            float len = a1 - a0;
            if (len < 18f) return;
            int salt = 7000 + si * 149;
            // Kerb lane: body half-width 0.90 m -> car spans half - 2.15 .. half - 0.35 (0.35 m clear of the kerb,
            // inner flank exactly on the half - 2.15 parking lane line).
            float curb = s.width * 0.5f - 1.25f;
            float alongYaw = s.eastWest ? 0f : 90f;
            for (int sideIdx = 0; sideIdx < 2 && c.cars < MaxParkedCars; sideIdx++)
            {
                int side = sideIdx == 0 ? -1 : 1;                                 // kerb side of the street centre
                int sideSalt = salt + sideIdx * 409;
                float phase = Hash01(sideSalt, 1, c.seed) * CarPitch;             // deterministic slot phase per kerb
                int slot = 0;
                for (float p = a0 + 4.6f + phase; p + 2.4f <= a1 && c.cars < MaxParkedCars; p += CarPitch, slot++)
                {
                    if (Hash01(sideSalt + slot * 37, 5, c.seed) >= CarSlotChance) continue;
                    StreetPoint(s, p, side, curb, out float x, out float z);
                    if (!CarSpotFree(c, s, x, z)) continue;
                    int colour = (int)(Hash01(sideSalt + slot * 53, 3, c.seed) * 8f) & 7;
                    bool twoTone = Hash01(sideSalt + slot * 59, 9, c.seed) < 0.12f;
                    // Right-hand traffic, facing the direction of travel of the adjacent lane:
                    // EW south kerb (side -1) -> +X (yaw 90), EW north kerb -> -X (yaw 270),
                    // NS west kerb (side -1, low x) -> -Z (yaw 180), NS east kerb -> +Z (yaw 0).
                    float yaw = alongYaw + (side > 0 ? 270f : 90f);
                    Transform g = Group(root, "Car_" + c.cars, new Vector3(x, RoadTopY, z), yaw);
                    BuildCar(c, g, colour, twoTone);
                    c.cars++;
                }
            }
        }

        /// <summary>Compact Schedule-I sedan, 22 primitives, local +Z = front, root at the road top:
        /// 1 Body (collider) + 2 Hood + 3 Trunk; 4 Cabin (dark tinted glass core) + 5 Windshield (sloped 42.4 deg)
        /// + 6 RearGlass (sloped -47.3 deg) + 7 Roof (body colour or the rare two-tone roof); 8-11 tyres +
        /// 12-15 hubcaps; 16-17 chrome bumpers; 18 grille; 19-20 warm headlights; 21-22 red taillights.
        /// Overall 4.60 m long over the bumpers (4.40 m body) x 1.80 m wide x 1.445 m tall (root at y = 0.03).</summary>
        private static void BuildCar(Ctx c, Transform g, int colour, bool twoTone)
        {
            Material body = c.carBody[colour & 7];
            // Rare two-tone: white roof over dark / coloured paint, charcoal roof over white, silver or taxi yellow.
            Material roof = body;
            if (twoTone)
            {
                bool lightPaint = colour == 2 || colour == 3 || colour == 5;
                roof = c.carBody[lightPaint ? 6 : 2];
            }
            // Lower body shell, hood and trunk (three-box silhouette).
            Box(c, g, "Body", 0f, 0.56f, 0f, 1.80f, 0.52f, 4.40f, body, true);
            Box(c, g, "Hood", 0f, 0.80f, 1.55f, 1.64f, 0.10f, 1.10f, body);
            Box(c, g, "Trunk", 0f, 0.80f, -1.72f, 1.64f, 0.09f, 0.72f, body);
            // Greenhouse: dark tinted glass core between a sloped windshield (cowl z 1.00 / y 0.85 -> roof front
            // z 0.45 / y 1.37, pitched +42.4 deg about X) and a sloped rear glass (roof rear z -0.96 / y 1.37 ->
            // trunk front z -1.42 / y 0.85, pitched -47.3 deg about X), capped by the roof panel.
            Box(c, g, "Cabin", 0f, 1.09f, -0.27f, 1.46f, 0.49f, 1.36f, c.glass);
            Prim(c, PrimitiveType.Cube, g, "Windshield", new Vector3(0f, 1.11f, 0.725f), new Vector3(1.48f, 0.05f, 0.76f), c.glass, false, new Vector3(42.4f, 0f, 0f));
            Prim(c, PrimitiveType.Cube, g, "RearGlass", new Vector3(0f, 1.11f, -1.19f), new Vector3(1.48f, 0.05f, 0.70f), c.glass, false, new Vector3(-47.3f, 0f, 0f));
            Box(c, g, "Roof", 0f, 1.375f, -0.27f, 1.52f, 0.08f, 1.44f, roof);
            // 4 tyres (axis along X) + 4 hubcaps proud on the outer face.
            for (int wx = -1; wx <= 1; wx += 2)
            {
                for (int wz = -1; wz <= 1; wz += 2)
                {
                    Prim(c, PrimitiveType.Cylinder, g, "Wheel", new Vector3(wx * 0.80f, 0.31f, wz * 1.35f),
                        new Vector3(0.62f, 0.11f, 0.62f), c.tire, false, new Vector3(0f, 0f, 90f));
                    Prim(c, PrimitiveType.Cylinder, g, "Hubcap", new Vector3(wx * 0.915f, 0.31f, wz * 1.35f),
                        new Vector3(0.34f, 0.02f, 0.34f), c.chrome, false, new Vector3(0f, 0f, 90f));
                }
            }
            // Chrome bumpers, dark grille, 2 warm emissive headlights, 2 red emissive taillights.
            Box(c, g, "BumperF", 0f, 0.46f, 2.24f, 1.86f, 0.14f, 0.12f, c.chrome);
            Box(c, g, "BumperR", 0f, 0.46f, -2.24f, 1.86f, 0.14f, 0.12f, c.chrome);
            Box(c, g, "Grille", 0f, 0.69f, 2.205f, 0.62f, 0.14f, 0.04f, c.carTrim);
            Sph(c, g, "Headlight", -0.60f, 0.68f, 2.17f, 0.24f, 0.14f, 0.12f, c.headlight);
            Sph(c, g, "Headlight", 0.60f, 0.68f, 2.17f, 0.24f, 0.14f, 0.12f, c.headlight);
            Box(c, g, "Taillight", -0.60f, 0.70f, -2.19f, 0.30f, 0.12f, 0.05f, c.taillight);
            Box(c, g, "Taillight", 0.60f, 0.70f, -2.19f, 0.30f, 0.12f, 0.05f, c.taillight);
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
