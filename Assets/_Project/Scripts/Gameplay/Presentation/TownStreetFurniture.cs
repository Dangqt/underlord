using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Street-level dressing for the Ashford Grand Town plan (GrandTownLayout) — round 3 "clean look, simplified
    /// colours, no flashing lights, high-poly models" refitted to the compact v5 street widths (6 / 6.5 / 7 / 7.5 m
    /// asphalt, 1.5 m sidewalks) with LODGroup culling (docs/team/ashford-compact-v5-lod-nav.md §A / §B).
    ///
    /// What is built (everything is placed at world coordinates under the parent, deterministic from the layout and
    /// seed via a local Hash01):
    ///   - street trees along Main St (West / Main / East) and the main avenues / boulevard only, alternating sides;
    ///     hybrid geometry: tapered 14-side SMOOTH trunk + 2-3 blatantly FACETED, flat-shaded icosphere crown lobes
    ///     (TownMeshKit.FacetedIcoSphere(1, variant), variant = (treeIndex + lobe) % 4) in two muted greens; each
    ///     tree root carries a LODGroup: LOD0 = trunk + crown lobes (0.10), LOD1 = TaperedCylinder(8, 0.62) low trunk
    ///     + one FacetedIcoSphere(1, variant) canopy envelope (0.025), then culled;
    ///   - a quiet set of sidewalk furniture (benches, hydrants, trash cans, mailboxes) in a muted palette, built
    ///     from TownMeshKit smooth cylinders / smooth spheres / beveled boxes; benches may pair with a matching bin;
    ///     every small prop root (bench, hydrant, bin, mailbox, bus shelter, STOP sign, street-name pole, planter,
    ///     hedge) carries a single-level LODGroup: all its renderers in LOD0 with transition 0.05, then culled;
    ///   - a small number of planters with a smooth bush or low rounded hedges along the back edge of sidewalks;
    ///     each Planter_<n> / Hedge_<n> root carries the same single-level LODGroup (0.05, every renderer under the
    ///     group), so greenery culls at distance like the other small props;
    ///   - static mast-arm traffic signals at exactly four major intersections (Main St x Founders Ave, Main St x
    ///     Center St, Main St x East Ave, Main St West x Downtown Ave), two masts each: smooth pole, beveled arm,
    ///     beveled head, three lenses — green STEADY on the east-west axis, red STEADY on the north-south axis, the
    ///     unlit lenses dark; nothing pulses, blinks or animates. The arm reaches the near-lane centre (v5 lane
    ///     offset = half - 1.5 m), so the head hangs over the lane on every road width; the Signal_<n> groups carry
    ///     NO LODGroup on purpose (intersection markers that must read at distance); the mast poles, street-name
    ///     posts and STOP posts are oxidized teal (poleGreen #3E7A76) with a short slightly-wider grime collar
    ///     (poleGrime #2C5551, SmoothCylinder(16), 0.22 m tall) sitting on the sidewalk at each base;
    ///   - zebra crosswalks: every leg of every intersection of two non-alley streets of at least 6 m asphalt width
    ///     (away from places) and a stop bar across each approach lane (all on the road top, clipped to asphalt).
    ///     The zebra span is width - 2 m (1 m kerb margin each side); bars are 0.58 m wide with a gap of at least
    ///     0.38 m and the count is the number of (bar + min gap) pitches that fit in the span (3..5) — a 6 m road
    ///     gets 4 bars on a 1.00 m pitch inside its 4 m span;
    ///   - clean street-name signs at major intersections: smooth post + beveled crossbar + borderless deep-green
    ///     blades (one blade per street direction: the pole's street on axis 0, the crossing street on axis 1); each
    ///     blade's face plate is a 0.05-thick plate rendered in the transparent queue (renderQueue 3000) with the two
    ///     legacy TextMesh labels set proud on the side each one reads from (yaw 0 / 180 or -90 / +90), so the opaque
    ///     face sorts between the two labels and hides the far label's glyphs (legacy TextMesh draws through geometry);
    ///   - STOP signs (beveled muted-red octagon plate + cream STOP label) on the minor approach of unequal,
    ///     non-signalised crossings (the narrower road when the half widths differ by more than 0.25 m);
    ///   - at most two bus shelters, only on boulevards of at least 7.5 m asphalt (beveled roof, smooth posts,
    ///     tinted panes, timber seat, navy BUS plate);
    ///   - high-poly parked cars on kerb-parking roads only: width >= 6.5 m and NOT a TownTraffic loop street
    ///     (Main St West / Main St / Main St East / South Street / North Street / Founders Avenue / Center Street /
    ///     East Avenue / Downtown Avenue). TownMeshKit.CarShell() sedan body (one MeshRenderer, paint + glass),
    ///     SmoothCylinder(24) wheels, hubcaps, beveled bumpers, dark grille, small beveled warm headlights / muted
    ///     red taillights, small mirrors; four muted paints only; the kerb facing yaw rule keeps each car facing its
    ///     adjacent lane's traffic direction; BoxCollider on the car root. Each car root carries a LODGroup whose
    ///     LOD0 (0.10) holds the 13 small detail parts (hubcaps, bumpers, grille, lights, mirrors); the CarShell
    ///     body and the 4 wheels are in no LOD level, so the low-poly silhouette stays drawn at any distance;
    ///   - short, light parking-lane marks only beside parked cars that actually exist.
    ///
    /// Removed in round 3 (clutter cut): utility poles + wires, parking meters, bollards, news boxes, phone booths,
    /// manholes, kerb paint marks, lane arrows and fence runs.
    ///
    /// Sidewalk props sit on the raised sidewalk top (y = 0.10) on sidewalk strips that actually exist (the same cut
    /// rule GrandTownBuilder uses for its slabs); markings and cars sit on the road top (0.03 .. 0.045). Nothing is
    /// placed in places (plazas / park / water / pier), inside layout.buildings, inside scheme lots, within 3 m of
    /// rework sites or on district gate pillars / arches. Every mesh is built through TownMeshKit.MeshObject (no
    /// engine primitive game objects); colliders are BoxColliders on the whitelist only: parked-car root, bench seat,
    /// hydrant barrel, street-name / stop-sign post, signal pole, bus-shelter front posts and mailbox post.
    /// Colliders stay on the group roots / solid parts and are unaffected by LOD. No Light components, no Update
    /// loops, no per-frame allocations. Materials are cached by colour / surface / emissive and each is added to
    /// owned exactly once (the low LOD meshes reuse the same materials and TownMeshKit cache).
    /// LODGroup budget on the v5 plan: 335 groups = 150 trees + 42 parked cars + 111 props (benches, hydrants,
    /// bins, mailboxes, bus shelters, STOP signs, street-name poles) + 32 greenery (planters / hedges, MaxGreenery);
    /// the 8 Signal_<n> groups carry none on purpose.
    /// </summary>
    public static class TownStreetFurniture
    {
        private const float SidewalkTopY = 0.10f;
        private const float RoadTopY = 0.03f;
        // Compact town v5: 1.5 m sidewalk bands everywhere; asphalt widths 6.0 m (core grid), 6.5 m (outer),
        // 7.0 m (Main St family) and 7.5 m (boulevards). All width-dependent math below reads s.width — no width
        // is hard-coded outside these tunables.
        private const float SidewalkWidth = 1.5f;
        private const float StripeTopY = 0.053f;              // 23 mm proud of RoadTopY 0.03 (was 0.045 = 15 mm: z-fight shimmer at distance)
        private const float MarkingLift = 0.007f;             // stop bars / parking lines: centre = RoadTopY + lift, 0.03 tall -> top 22 mm proud
        private const float ReworkClearance = 3.0f;

        // Oxidized-teal pole grime collar: one short SmoothCylinder(16) band at the base of every signal mast,
        // street-name post and STOP post, bottom on the sidewalk top (local y 0 in each pole group), diameter 1.15x
        // the wrapped base (pole diameter * 1.15; the signal mast wraps its 0.42 m PoleBase footprint, because a
        // 0.24 * 1.15 band would sit inside the 0.42 m PoleBase box and never show).
        private const float PoleGrimeHeight = 0.22f;
        private const float PoleGrimeRadiusScale = 1.15f;

        // Intersections (crosswalks, stop bars, signals, street-name poles, STOP signs) exist wherever two non-alley
        // streets of at least this asphalt width cross. v5: the narrowest road is 6.0 m (core grid), so every
        // junction of two non-alley streets qualifies.
        private const float MinIntersectionWidth = 6f;

        // Signal masts: the corner pole stands this far in from the kerb on its sidewalk band (0.8 m pole base half
        // 0.21 fits the 1.5 m band with 0.29 m to the back edge), this far along past the crossing street's sidewalk
        // cut, and the arm reaches from the pole to the centre of the near lane. v5 lane centre sits half - 1.5 m
        // from the road centreline (the TownTraffic lane offset rule: 6.0 -> 1.5, 6.5 -> 1.75, 7.0 -> 2.0,
        // 7.5 -> 2.25). The pole is half + SignalPoleInset from the centreline, the head hangs SignalHeadLead back
        // from the arm tip, so head centre = half + Inset - (Inset + LaneInset) = half - 1.5 exactly, independent of
        // the road width: the head (0.42 m deep) spans half - 1.71 .. half - 1.29, over the lane and inside asphalt.
        private const float SignalPoleInset = 1.0f;
        private const float SignalPoleCornerGap = 0.8f;
        private const float SignalLaneInset = 1.5f;
        private const float SignalHeadLead = 0.15f;

        // Sidewalk prop band (bandPos from the kerb): props stay 0.2 m off the kerb and 0.2 m off the building line
        // (bandPos 0.2 .. 1.3 on the 1.5 m sidewalk).
        private const float PropBandKerbMargin = 0.2f;

        // Two-way STOP sign rule: the narrower road of an unequal crossing (half-width difference above this).
        // Equal widths get none; 6 vs 7 / 7.5 m (half difference 0.5 m) and 6.5 vs 7.5 m (0.5 m) qualify; 6 vs 6.5
        // (0.25 m) and 7 vs 7.5 (0.25 m) stay all-way.
        private const float StopMinorHalfGap = 0.25f;

        // Bus shelter: 1.50 m deep roof; placed so the roof back edge sits on the back edge of the 1.5 m sidewalk
        // (front posts 0.22 m off the kerb, back posts 1.32 m in, roof 0.01 .. 1.51 m from the kerb). v5: only
        // boulevards 7.5 m and wider carry one (the 6 / 6.5 / 7 m roads never do).
        private const float ShelterBandDepth = 0.80f;
        private const float ShelterMinRoadWidth = 7.5f;

        // SpotAllowed clearance radii for trees (bandPos 0.85 -> 0.75 m from the front wall at 1.6 m) and
        // greenery (back edge bandPos 1.22 -> 0.38 m from the wall): the old 1.1 / 0.9 radii (building margin
        // 0.99 / 0.81) rejected every frontage tree and planter once lots moved up to 1.6 m from the asphalt.
        // Trunk radius 0.17 and planter half-depth 0.28 still clear the wall (0.58 / 0.10 m).
        private const float TreeSpotRadius = 0.80f;
        private const float GreenerySpotRadius = 0.38f;

        // Text: legacy TextMesh at fontSize 48 -> world cap height ~= characterSize * 4.8, average advance ~= 0.67 * height.
        private const int TextFontSize = 48;
        private const float TextLineFactor = 4.8f;
        private const float TextAvgAdvance = 0.67f;
        private const float NameTextCharSize = 0.06f;
        private const float SmallTextCharSize = 0.05f;
        private const float BusTextCharSize = 0.075f;

        // Zebra crosswalk bars (v5): span = road width - 2 * CrosswalkKerbMargin (1 m kerb margin each side). Bars
        // are CrosswalkBarWidth wide and at least CrosswalkMinGap apart; the bar count is the number of
        // (bar + min gap) pitches that fit in the span, clamped to 3..5, and the bar narrows (>= 0.40 m) only when
        // a pitch cannot hold a full 0.58 m bar. Resulting pitches: 6.0 m -> 4 bars @ 1.000 (gap 0.42),
        // 6.5 -> 4 @ 1.125, 7.0 -> 5 @ 1.000, 7.5 -> 5 @ 1.100; outer bar edge stays >= 1.21 m from the centreline
        // (>= 1.21 m kerb clearance on a 6 m road: 1.79 m from the centreline, half 3.0).
        private const float CrosswalkKerbMargin = 1.0f;
        private const float CrosswalkBarWidth = 0.58f;
        private const float CrosswalkMinGap = 0.38f;
        private const float CrosswalkMinBarWidth = 0.40f;
        private const int CrosswalkMinBars = 3;
        private const int CrosswalkMaxBars = 5;
        private const float CrosswalkLength = 2.0f;

        // Round-3 hard caps (clean look: cut clutter, muted palette, high-poly models); v5 cap for parked cars.
        private const int MaxTrees = 150;
        private const int MaxGreenery = 32;
        private const int MaxBenches = 24;
        private const int MaxHydrants = 18;
        private const int MaxTrashCans = 36;
        private const int MaxMailboxes = 10;
        private const int MaxNamePoles = 13;
        private const int MaxStopSigns = 10;
        private const int MaxBusStops = 2;
        private const int MaxTextLabels = 70;
        private const int MaxParkedCars = 42;
        private const int MaxParkingLineSides = 8;
        private const int MaxParkingLines = 24;
        private const int MaxLinesPerSide = 3;

        // Parked cars (CarShell sedans): kerb-lane slot pitch, selection chance per slot and hard cap. v5: cars only
        // park on kerb-parking roads (width >= 6.5 m, kerb offset half - 1.25 m keeps the 1.82 m body inside the
        // asphalt with 0.34 m to the kerb) that carry NO TownTraffic loop, so they never block the moving cars.
        private const float CarPitch = 7.5f;
        private const float CarSlotChance = 0.045f;
        private const float CarMinRoadWidth = 6.5f;

        // The four signalised crossings: the east-west Main St pieces x these north-south streets.
        private static readonly string[] SignalCrossStreets = { "Founders Avenue", "Center Street", "East Avenue", "Downtown Avenue" };

        // TownTraffic loop streets (TownTraffic.cs BuildLoop: Loop A "Main St" / "East Avenue" / "North Street" /
        // "Center Street"; Loop B "Main St" / "Center Street" / "North Street" / "Founders Avenue"; Loop C
        // "South Street" / "Center Street" / "Main St" / "Founders Avenue"; Loop D "South Street" / "Downtown Avenue" /
        // "Main St West" / "Founders Avenue" — plus the Main St East continuation of the Main St axis). No parked
        // car may sit on these; loop cars drive the lane centre half - 1.5 m that the parked cars would occupy.
        private static readonly string[] CarExcludedStreets = { "Main St West", "Main St", "Main St East", "South Street", "North Street", "Founders Avenue", "Center Street", "East Avenue", "Downtown Avenue" };

        // LOD (docs/team/ashford-compact-v5-lod-nav.md §B): Unity LODGroup screen-relative transition heights.
        private const float TreeLod0Transition = 0.10f;    // full trunk + crown lobes -> low trunk + low canopy
        private const float TreeLod1Transition = 0.025f;   // low tree -> culled
        private const float CarDetailTransition = 0.10f;   // 13 small detail parts -> only body + 4 wheels stay
        private const float PropLodTransition = 0.05f;     // single-level small props + greenery (planter / hedge) -> culled beyond it

        private static readonly Vector3 WheelEuler = new Vector3(0f, 0f, 90f);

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
            // Per street * 2: along-track positions of parked cars placed on that kerb (drives the parking lines).
            public List<float>[] carAlong;

            // Shared high-poly meshes (TownMeshKit, cached once per Build call).
            public Mesh bev, bevRound, bevSharp, flat, cyl12, cyl14, cyl16, cyl20, cyl24, sph16, sphLens, trunk, carShell;
            public Mesh trunkLow;
            // Faceted flat-shaded icosphere crown meshes, subdiv 1, variants 0..3 (index = variant % 4).
            public Mesh[] ico1;

            // Calm, muted palette.
            public Material bark, leafA, leafB, hedge, planterStone, wood, iron, poleGreen, poleGrime, signalHead;
            public Material mutedRed, trashBody, mailNavy, marking, markingFaint, trimWhite;
            public Material glass, tire, hub, lampWarm, lampRed, lensRedOff, lensAmberOff, lensGreenOff;
            public Material signFace, signFaceBlue, textMat;
            public Color whiteText;
            public Material[] carBody;
            public Material[][] carMats;
            public Material sigRedOn, sigGreenOn;

            public int interCount;
            public float[] interX, interZ, interHalfEW, interHalfNS;
            public int[] interEwIdx, interNsIdx;

            public int trees, greenery, signals, crosswalkLegs, stripes, benches, hydrants, trashCans, mailboxes, namePoles, cars, stopSigns, busStops;
            // lodGroups on the v5 plan: 335 = 150 trees + 42 parked cars + 111 props + 32 greenery (signals carry none).
            public int stopBars, parkingLines, textLabels, objects, colliders, lodGroups;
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
            InitMeshCache(c);
            InitGates(c);
            InitIntersections(c);

            c.occ = new List<Vector2>[n * 2];
            for (int i = 0; i < n * 2; i++) c.occ[i] = new List<Vector2>();
            c.carAlong = new List<float>[n * 2];
            for (int i = 0; i < n * 2; i++) c.carAlong[i] = new List<float>();

            Transform signalsRoot = Group(c.root, "Signals", Vector3.zero, 0f);
            Transform crossRoot = Group(c.root, "Crosswalks", Vector3.zero, 0f);
            Transform roadRoot = Group(c.root, "RoadMarkings", Vector3.zero, 0f);
            Transform treesRoot = Group(c.root, "Trees", Vector3.zero, 0f);
            Transform furnRoot = Group(c.root, "Furniture", Vector3.zero, 0f);
            Transform greenRoot = Group(c.root, "Greenery", Vector3.zero, 0f);
            Transform propsRoot = Group(c.root, "StreetProps", Vector3.zero, 0f);
            Transform carsRoot = Group(c.root, "ParkedCars", Vector3.zero, 0f);

            // Occupancy first (builder lamps / street signs from GrandTownBuilder, then our signal poles), so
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
            BuildBusStops(c, propsRoot);
            BuildStreetNameSigns(c, propsRoot);
            BuildStopSigns(c, propsRoot);

            for (int i = 0; i < n; i++)
            {
                StreetSpec s = layout.streets[i];
                if (s.kind == StreetKind.Alley) continue;
                BuildCars(c, carsRoot, i);
            }
            BuildParkingLines(c, roadRoot);

            // c.lodGroups counts every AddLodGroup call (v5 plan: 335 = 150 trees + 42 cars + 111 props + 32 greenery).
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[TownStreetFurniture] built: {0} trees, {1} greenery, {2} signals, {3} crosswalk legs ({4} stripes), {5} benches, {6} hydrants, {7} trash cans, {8} mailboxes, {9} street-name poles, {10} parked cars, {11} stop signs, {12} bus shelters, {13} stop bars, {14} parking lines, {15} text labels, {16} mesh objects, {17} colliders, {18} LOD groups",
                c.trees, c.greenery, c.signals, c.crosswalkLegs, c.stripes, c.benches, c.hydrants, c.trashCans,
                c.mailboxes, c.namePoles, c.cars, c.stopSigns, c.busStops, c.stopBars, c.parkingLines,
                c.textLabels, c.objects, c.colliders, c.lodGroups));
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

        /// <summary>0xRRGGBB sRGB hex -> Color (the blueprint's palette is given in hex).</summary>
        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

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

        /// <summary>Steady emissive material for the lit signal lenses only (no animation, never pulsed).</summary>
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

            // Round-3 muted palette (docs/team/town-clean-highpoly-blueprint.md). Textured props take the calm
            // TownTextureLibrary surfaces: bark = dirt, foliage / hedge = grass, planter / trim stone = concrete,
            // benches / mailbox posts = wood. Metal, paint, glass and road paint stay smooth.
            c.bark = LitMat(c, Hex(0x524438), 0.02f, 0.16f, TownSurface.Dirt, 1.5f);
            c.leafA = LitMat(c, Hex(0x5E7A48), 0.02f, 0.22f, TownSurface.Grass, 2f);          // sunlit olive A #5E7A48
            c.leafB = LitMat(c, Hex(0x738F54), 0.02f, 0.22f, TownSurface.Grass, 2f);          // sunlit sage B #738F54
            c.hedge = LitMat(c, Hex(0x4E7048), 0.02f, 0.20f, TownSurface.Grass, 2f);
            c.planterStone = LitMat(c, Hex(0xBDB7A9), 0.03f, 0.25f, TownSurface.Concrete, 1f);  // warm limestone
            c.wood = LitMat(c, Hex(0x6B4A2E), 0.03f, 0.34f, TownSurface.Wood, 2f);            // bench / shelter timber
            c.iron = LitMat(c, Hex(0x3E454C), 0.35f, 0.45f);                                   // gunmetal: bench metal, bin rims, shelter roof
            c.poleGreen = LitMat(c, Hex(0x3E7A76), 0.30f, 0.42f);                             // oxidized teal: signal / stop / street-name / shelter poles
            c.poleGrime = LitMat(c, Hex(0x2C5551), 0.25f, 0.35f);                             // teal pole grime collar near the base
            c.signalHead = LitMat(c, Hex(0x2E3338), 0.25f, 0.35f);                            // signal heads / bases
            c.mutedRed = LitMat(c, Hex(0xA6503F), 0.15f, 0.40f);                              // hydrants + STOP plates
            c.trashBody = LitMat(c, Hex(0x2F3A33), 0.25f, 0.40f);                             // bins
            c.mailNavy = LitMat(c, Hex(0x2E4A6B), 0.20f, 0.45f);                              // mailboxes
            c.marking = LitMat(c, Hex(0xD9D5CC), 0.00f, 0.20f);                               // crosswalk / stop-bar off-white #D9D5CC
            c.markingFaint = LitMat(c, Hex(0xC9C3B4), 0.00f, 0.18f);                          // short parking-lane marks warm #C9C3B4
            c.trimWhite = LitMat(c, Hex(0xEDE8DC), 0.00f, 0.25f);
            // Dark tinted automotive glass (car shell submesh 1, shelter panes): deep blue-grey, glossy.
            c.glass = LitMat(c, Hex(0x263544), 0.20f, 0.90f);
            c.tire = LitMat(c, Hex(0x141518), 0.00f, 0.15f);
            c.hub = LitMat(c, Hex(0xB8BCC0), 0.55f, 0.55f);
            c.lampWarm = LitMat(c, Hex(0xE8E0C8), 0.10f, 0.60f);                              // parked-car headlights (unlit)
            c.lampRed = LitMat(c, Hex(0x8C3B33), 0.10f, 0.55f);                               // parked-car taillights (unlit)
            c.lensRedOff = LitMat(c, Hex(0x40221F), 0.10f, 0.35f);                            // unlit signal lenses (dark)
            c.lensAmberOff = LitMat(c, Hex(0x42382A), 0.10f, 0.35f);
            c.lensGreenOff = LitMat(c, Hex(0x1F3A2C), 0.10f, 0.35f);
            c.whiteText = Hex(0xF0ECE0);                                                      // cream label text

            // Sign faces (deep-green street names, navy BUS plate) drawn in the transparent queue (3000) so each
            // plate sorts between its two labels (see NameBlade).
            c.signFace = SignFaceMat(c, Hex(0x2F5D45));
            c.signFaceBlue = SignFaceMat(c, Hex(0x2E4A6B));

            // 4 muted paints only: white, silver, slate blue, dark red (no two-tone).
            c.carBody = new Material[4];
            c.carBody[0] = LitMat(c, Hex(0xE6E4DE), 0.12f, 0.72f); // white
            c.carBody[1] = LitMat(c, Hex(0xB8BCC0), 0.45f, 0.72f); // silver
            c.carBody[2] = LitMat(c, Hex(0x3F5670), 0.30f, 0.72f); // slate blue
            c.carBody[3] = LitMat(c, Hex(0x7A3B36), 0.30f, 0.72f); // dark red
            c.carMats = new Material[4][];
            for (int i = 0; i < 4; i++) c.carMats[i] = new Material[] { c.carBody[i], c.glass };

            // Steady signal lenses: green on the east-west axis, red on the north-south axis. No animation.
            c.sigRedOn = GlowMat(c, new Color(0.95f, 0.20f, 0.14f), 1.5f);
            c.sigGreenOn = GlowMat(c, new Color(0.25f, 0.88f, 0.42f), 1.5f);
        }

        /// <summary>Fetches the shared high-poly TownMeshKit meshes once (static cache, rebuilt lazily).</summary>
        private static void InitMeshCache(Ctx c)
        {
            c.bev = TownMeshKit.BeveledBox(0.08f);
            c.bevRound = TownMeshKit.BeveledBox(0.12f);
            c.bevSharp = TownMeshKit.BeveledBox(0.02f);
            c.flat = TownMeshKit.BeveledBox(0.01f);
            c.cyl12 = TownMeshKit.SmoothCylinder(12);
            c.cyl14 = TownMeshKit.SmoothCylinder(14);
            c.cyl16 = TownMeshKit.SmoothCylinder(16);
            c.cyl20 = TownMeshKit.SmoothCylinder(20);
            c.cyl24 = TownMeshKit.SmoothCylinder(24);
            c.sph16 = TownMeshKit.SmoothSphere(16, 10);
            c.sphLens = TownMeshKit.SmoothSphere(10, 6);
            c.trunk = TownMeshKit.TaperedCylinder(14, 0.62f);
            c.carShell = TownMeshKit.CarShell();
            // Hybrid-geometry crown meshes: blatantly faceted, flat-shaded icospheres (subdiv 1 = 80 tris, 4
            // deterministic jitter variants) for both the LOD0 crown lobes and the LOD1 canopy envelope; trunks stay
            // smooth. The shared TownMeshKit cache builds each variant once.
            c.ico1 = new Mesh[4];
            for (int i = 0; i < 4; i++) c.ico1[i] = TownMeshKit.FacetedIcoSphere(1, i);
            // v5 LOD meshes (same TownMeshKit cache + materials, no new geometry authored): low tree trunk 8 sides.
            c.trunkLow = TownMeshKit.TaperedCylinder(8, 0.62f);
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
                if (!e.eastWest || e.kind == StreetKind.Alley || e.width < MinIntersectionWidth) continue;
                for (int j = 0; j < st.Count; j++)
                {
                    StreetSpec n = st[j];
                    if (n.eastWest || n.kind == StreetKind.Alley || n.width < MinIntersectionWidth) continue;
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

        /// <summary>True for the four signalised crossings: Main St (West / Main / East) x Founders Avenue,
        /// Center Street, East Avenue or Downtown Avenue.</summary>
        private static bool IsSignalIntersection(Ctx c, int k)
        {
            int ew = c.interEwIdx[k], ns = c.interNsIdx[k];
            if (ew < 0 || ew >= c.L.streets.Count || ns < 0 || ns >= c.L.streets.Count) return false;
            string ewName = c.L.streets[ew].name;
            if (string.IsNullOrEmpty(ewName) || !ewName.StartsWith("Main", StringComparison.Ordinal)) return false;
            string nsName = c.L.streets[ns].name;
            for (int i = 0; i < SignalCrossStreets.Length; i++)
                if (nsName == SignalCrossStreets[i]) return true;
            return false;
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
            if (bandPos < PropBandKerbMargin || bandPos > SidewalkWidth - PropBandKerbMargin) return false;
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
        /// fitX condenses long names horizontally so they stay inside their plate. Null font -> no label built.
        /// Text material = c.textMat (Underlord/TextDepth) with the font material as fallback; capped so the whole
        /// streetscape never exceeds MaxTextLabels labels.</summary>
        private static TextMesh Label(Ctx c, Transform parent, string name, string text, float x, float y, float z,
            float yaw, float charSize, float fitX)
        {
            if (c.font == null || string.IsNullOrEmpty(text) || c.textLabels >= MaxTextLabels) return null;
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

        /// <summary>Clean two-sided deep-green street-name blade (borderless face plate + condensed TextMesh on both
        /// sides) centred on local (0, y, 0). axis = 0: plate spans local X, faces +-Z (toward the road / lots);
        /// axis = 1: spans local Z, faces +-X (readable walking along the street).
        ///
        /// Facing convention (same as BuildStopSign): a legacy TextMesh label is readable from its local -Z side.
        /// Euler(0, 0, 0) reads from -Z, Euler(0, 180, 0) from +Z, Euler(0, -90, 0) from +X, Euler(0, 90, 0) from -X.
        /// So every label sits proud on the side it is readable from: +-0.035 on the 0.05-thick face plate (10 mm
        /// proud). The face plate uses the transparent-queue material (renderQueue 3000): a nearer TextMesh is sorted
        /// after it and the opaque face overwrites the far label's glyphs, which legacy TextMesh would otherwise draw
        /// straight through the plate (mirrored bleed). No white border frame (round 3 clean look).</summary>
        private static void NameBlade(Ctx c, Transform parent, string text, float y, int axis, float plateW)
        {
            float inner = plateW - 0.10f;
            float fit = FitScaleX(text, inner, NameTextCharSize);
            Material face = c.signFace != null ? c.signFace : c.iron;
            if (axis == 0)
            {
                BoxS(c, parent, "PlateFace", 0f, y, 0f, plateW, 0.24f, 0.05f, face);
                // -Z side: proud at z = -0.035, yaw 0 (readable from -Z); +Z side: proud at z = +0.035, yaw 180.
                Label(c, parent, "NameText", text, 0f, y, -0.035f, 0f, NameTextCharSize, fit);
                Label(c, parent, "NameTextBack", text, 0f, y, 0.035f, 180f, NameTextCharSize, fit);
            }
            else
            {
                BoxS(c, parent, "PlateFaceX", 0f, y, 0f, 0.05f, 0.24f, plateW, face);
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

        // ------------------------------------------------------------------ traffic signals (static, 4 major crossings)

        private static bool SignalSpotFree(Ctx c, float x, float z, out int si, out int side, out float along)
        {
            if (!OnSidewalk(x, z, 0.35f, c.L.streets, out si, out side, out along, out float bandPos)) return false;
            if (bandPos < 0.5f || bandPos > SidewalkWidth - 0.15f) return false;
            if (!SpotAllowed(c, x, z, 0.35f)) return false;
            if (!OccFree(c, si, side, along, 0.45f, 0.2f)) return false;
            return true;
        }

        /// <summary>Two static masts at each of the four signalised crossings (8 masts total).</summary>
        private static void BuildSignals(Ctx c, Transform root)
        {
            // Signal_<n> groups intentionally carry NO LODGroup (unlike the 0.05 small props): intersection markers must read at distance.
            for (int k = 0; k < c.interCount && c.signals < 16; k++)
            {
                if (!IsSignalIntersection(c, k)) continue;
                float ix = c.interX[k], iz = c.interZ[k], hE = c.interHalfEW[k], hN = c.interHalfNS[k];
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
                        int corner = cand & 3;                        // 0: preferred, 1: opposite, 2/3: remaining two
                        bool ewStreet = (cand < 4) == (m == 0);       // mast 1 tries the EW sidewalk first, mast 2 the NS one
                        int sx = (corner & 1) == 0 ? sxA : -sxA;
                        int sz = (corner & 2) == 0 ? szA : -szA;
                        if (TryBuildMast(c, root, ix, iz, hE, hN, sx, sz, ewStreet)) built = true;
                    }
                }
            }
        }

        /// <summary>One static mast-arm signal: smooth corner pole, beveled horizontal arm reaching over the road the
        /// pole's sidewalk belongs to and a beveled 3-lens head hanging over its inner lane, facing that road's
        /// traffic. East-west heads show a steady green, north-south heads a steady red; unlit lenses are dark.
        /// World-aligned group (yaw 0).</summary>
        private static bool TryBuildMast(Ctx c, Transform root, float ix, float iz, float hE, float hN,
            int sx, int sz, bool ewStreet)
        {
            float px, pz;
            if (ewStreet) { px = ix + sx * (hN + SidewalkWidth + SignalPoleCornerGap); pz = iz + sz * (hE + SignalPoleInset); }
            else { px = ix + sx * (hN + SignalPoleInset); pz = iz + sz * (hE + SidewalkWidth + SignalPoleCornerGap); }
            if (!SignalSpotFree(c, px, pz, out int si, out int side, out float along)) return false;

            bool showGreen = ewStreet;                     // EW axis steady green, NS axis steady red
            Transform g = Group(root, "Signal_" + c.signals, new Vector3(px, SidewalkTopY, pz), 0f);
            GameObject pole = Part(c, g, "Pole", c.cyl14, c.poleGreen, 0f, 2.875f, 0f, 0.24f, 5.75f, 0.24f);
            AddCollider(pole);
            BoxR(c, g, "PoleBase", 0f, 0.15f, 0f, 0.42f, 0.30f, 0.42f, c.signalHead);
            PoleGrimeBand(c, g, 0.42f);                    // grime collar wraps the 0.42 m PoleBase footprint
            float half = ewStreet ? hE : hN;              // half width of the road the arm reaches over
            // v5: pole sits half + SignalPoleInset from the centreline; the arm runs SignalPoleInset +
            // SignalLaneInset + SignalHeadLead long and the head hangs SignalHeadLead back from its tip, so the
            // head centre sits exactly at half - 1.5 m from the centreline = the near-lane centre (TownTraffic lane
            // offset rule) on every road width: 6 m -> 1.50, 6.5 -> 1.75, 7.0 -> 2.00, 7.5 -> 2.25. The 0.42 m
            // deep head spans half - 1.71 .. half - 1.29, over the asphalt and clear of the kerb.
            float reach = SignalPoleInset + SignalLaneInset + SignalHeadLead;
            float ax = ewStreet ? 0f : -sx;               // direction toward the road centre (X for NS streets)
            float az = ewStreet ? -sz : 0f;               // direction toward the road centre (Z for EW streets)
            float hx = ax * (reach - 0.15f), hz = az * (reach - 0.15f);
            if (ewStreet)
            {
                BoxR(c, g, "MastArm", ax * reach * 0.5f, 5.50f, az * reach * 0.5f, 0.15f, 0.15f, reach, c.poleGreen);
                BoxR(c, g, "Bracket", hx, 5.44f, hz, 0.09f, 0.14f, 0.09f, c.poleGreen);
                Box(c, g, "Head", hx, 4.84f, hz, 0.30f, 1.08f, 0.42f, c.signalHead);
                float lx = hx + sz * 0.17f;
                Part(c, g, "LensRed", c.sphLens, showGreen ? c.lensRedOff : c.sigRedOn, lx, 5.16f, hz, 0.09f, 0.25f, 0.25f);
                Part(c, g, "LensAmber", c.sphLens, c.lensAmberOff, lx, 4.84f, hz, 0.09f, 0.25f, 0.25f);
                Part(c, g, "LensGreen", c.sphLens, showGreen ? c.sigGreenOn : c.lensGreenOff, lx, 4.52f, hz, 0.09f, 0.25f, 0.25f);
            }
            else
            {
                BoxR(c, g, "MastArm", ax * reach * 0.5f, 5.50f, az * reach * 0.5f, reach, 0.15f, 0.15f, c.poleGreen);
                BoxR(c, g, "Bracket", hx, 5.44f, hz, 0.09f, 0.14f, 0.09f, c.poleGreen);
                Box(c, g, "Head", hx, 4.84f, hz, 0.42f, 1.08f, 0.30f, c.signalHead);
                float lz = hz - sx * 0.17f;               // high-x side traffic travels +Z (approaches from -Z): face normal -sx
                Part(c, g, "LensRed", c.sphLens, showGreen ? c.lensRedOff : c.sigRedOn, hx, 5.16f, lz, 0.25f, 0.25f, 0.09f);
                Part(c, g, "LensAmber", c.sphLens, c.lensAmberOff, hx, 4.84f, lz, 0.25f, 0.25f, 0.09f);
                Part(c, g, "LensGreen", c.sphLens, showGreen ? c.sigGreenOn : c.lensGreenOff, hx, 4.52f, lz, 0.25f, 0.25f, 0.09f);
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

        /// <summary>Off-white stop bar across the approach lane of a crosswalk that crosses the NS street at cz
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
            Flat(c, roadRoot, "StopBar", xc, RoadTopY + MarkingLift, zBar, w, 0.03f, 0.45f, c.marking);
            c.stopBars++;
        }

        /// <summary>Off-white stop bar across the approach lane of a crosswalk that crosses the EW street at cx.</summary>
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
            Flat(c, roadRoot, "StopBar", xBar, RoadTopY + MarkingLift, zc, 0.45f, 0.03f, w, c.marking);
            c.stopBars++;
        }

        /// <summary>Zebra bar layout across a crossing road of the given asphalt width: bars evenly spread over the
        /// span (width - 2 * CrosswalkKerbMargin, centred on the road) at pitch = span / n, n = number of
        /// (CrosswalkBarWidth + CrosswalkMinGap) pitches that fit, clamped to CrosswalkMinBars..CrosswalkMaxBars; the
        /// bar narrows (never below CrosswalkMinBarWidth) only when a pitch cannot hold a full 0.58 m bar. Returns 0
        /// (and zeroes the outs) when even the minimum bars do not fit.</summary>
        private static int CrosswalkBars(float width, out float span, out float pitch, out float barWidth)
        {
            span = width - 2f * CrosswalkKerbMargin;
            pitch = 0f;
            barWidth = 0f;
            if (span <= 0f) return 0;
            int n = Mathf.Clamp(Mathf.FloorToInt(span / (CrosswalkBarWidth + CrosswalkMinGap)), CrosswalkMinBars, CrosswalkMaxBars);
            float p = span / n;
            float b = Mathf.Min(CrosswalkBarWidth, p - CrosswalkMinGap);
            if (b < CrosswalkMinBarWidth) return 0;
            pitch = p;
            barWidth = b;
            return n;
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
            // v5: span = road width - 2 m (1 m kerb margin each side); 4 bars @ 1.00 m on a 6 m road.
            int n = CrosswalkBars(hit.width, out float span, out float pitch, out float barW);
            if (n <= 0) return;
            float halfBar = barW * 0.5f;
            bool any = false;
            for (int s = 0; s < n; s++)
            {
                float off = -span * 0.5f + (s + 0.5f) * pitch;
                float sx = ix + off;
                if (StripeBlocked(c, sx - halfBar, cz - 1.0f, sx + halfBar, cz + 1.0f)) continue;
                Flat(c, root, "XWalkStripe", sx, StripeTopY - 0.015f, cz, barW, 0.03f, CrosswalkLength, c.marking);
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
            int n = CrosswalkBars(hit.width, out float span, out float pitch, out float barW);
            if (n <= 0) return;
            float halfBar = barW * 0.5f;
            bool any = false;
            for (int s = 0; s < n; s++)
            {
                float off = -span * 0.5f + (s + 0.5f) * pitch;
                float sz = iz + off;
                if (StripeBlocked(c, cx - 1.0f, sz - halfBar, cx + 1.0f, sz + halfBar)) continue;
                Flat(c, root, "XWalkStripe", cx, StripeTopY - 0.015f, sz, CrosswalkLength, 0.03f, barW, c.marking);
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

        // ------------------------------------------------------------------ trees (street trees, smooth crowns)

        /// <summary>Trees only along Main St (West / Main / East) and the main avenues / boulevard.</summary>
        private static bool TreeStreet(StreetSpec s)
        {
            if (s.kind == StreetKind.Alley) return false;
            if (s.kind == StreetKind.Avenue || s.kind == StreetKind.Boulevard) return true;
            return !string.IsNullOrEmpty(s.name) && s.name.StartsWith("Main", StringComparison.Ordinal);
        }

        private static void BuildTrees(Ctx c, Transform root, int si)
        {
            StreetSpec s = c.L.streets[si];
            if (!TreeStreet(s)) return;
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            int salt = 1000 + si * 131;
            float step = 11.2f + Hash01(salt, 1, c.seed) * 3.2f;             // 11.2..14.4 m between trees, sides alternate
            float start = 5f + Hash01(salt, 2, c.seed) * (step - 1.5f);
            float off = s.width * 0.5f + 0.85f;
            float alongYaw = s.eastWest ? 0f : 90f;
            int k = 0;
            for (float p = a0 + start; p + 4f <= a1 && c.trees < MaxTrees; p += step)
            {
                int side = ((k & 1) == 0) ? 1 : -1;
                int slot = k;
                k++;
                StreetPoint(s, p, side, off, out float x, out float z);
                if (InCrossingCut(s, p, 0.45f, c.L.streets)) continue;
                if (!SpotAllowed(c, x, z, TreeSpotRadius)) continue;
                if (!OccFree(c, si, side, p, 1.0f, 0.3f)) continue;
                float r1 = Hash01(salt + slot, 3, c.seed);
                float r2 = Hash01(salt + slot, 4, c.seed);
                int variant = (int)(r1 * 3f) % 3;
                Material leaf = r2 < 0.5f ? c.leafA : c.leafB;                 // two muted greens only
                float yaw = alongYaw + ((int)(r2 * 4f) % 4) * 90f;
                Transform g = Group(root, "Tree_" + c.trees, new Vector3(x, SidewalkTopY, z), yaw);
                BuildTree(c, g, c.trees, variant, leaf);
                AddOcc(c, si, side, p, 1.0f);
                c.trees++;
            }
        }

        /// <summary>Faceted icosphere crown mesh, variant folded into 0..3 (null when the mesh cache is empty).</summary>
        private static Mesh Ico1(Ctx c, int variant)
        {
            if (c.ico1 == null || c.ico1.Length == 0) return null;
            int i = ((variant % c.ico1.Length) + c.ico1.Length) % c.ico1.Length;
            return c.ico1[i];
        }

        /// <summary>Hybrid-geometry tree with a root LODGroup: LOD0 = 14-side tapered SMOOTH trunk (0.34 m, 2.6-3.1 m
        /// tall) + 2-3 FACETED, flat-shaded icosphere crown lobes (TownMeshKit.FacetedIcoSphere(1, variant), variant
        /// = (treeIndex + lobe) % 4; 2.4-3.2 m across, slightly flattened vertically) at TreeLod0Transition; LOD1 =
        /// low 8-side smooth trunk TaperedCylinder(8, 0.62) + one faceted FacetedIcoSphere(1, variant) canopy
        /// envelope sized to the bounding box of the high crown lobes at TreeLod1Transition, then culled. Lobe
        /// positions and scales are unchanged from the old SmoothSphere(18, 12) / SmoothSphere(10, 6) lobes (the +-9 %
        /// icosphere jitter stays inside the LOD1 envelope). All LOD1 renderers are children of the tree root (the
        /// LODGroup's GameObject) and reuse the same materials.</summary>
        private static void BuildTree(Ctx c, Transform g, int treeIndex, int variant, Material leaf)
        {
            Renderer[] hi = new Renderer[4];
            Renderer[] lo = new Renderer[2];
            int hn = 0, ln = 0;
            int salt = treeIndex & 3;
            Mesh icoA = Ico1(c, salt), icoB = Ico1(c, salt + 1), icoC = Ico1(c, salt + 2);
            float h, lowY, lowSx, lowSy, lowSz;
            if (variant == 0)
            {
                // Broad street tree: 2.9 m trunk, 3 crown lobes. Canopy box: x -2.04..1.93, y h-0.73..h+2.35,
                // z -1.60..1.56 -> low canopy centroid (0, h + 0.81, 0), envelope 4.1 x 3.1 x 3.2 m.
                h = 2.9f;
                hn = CollectRenderer(hi, hn, Part(c, g, "Trunk", c.trunk, c.bark, 0f, h * 0.5f, 0f, 0.34f, h, 0.34f));
                hn = CollectRenderer(hi, hn, Part(c, g, "CrownA", icoA, leaf, 0f, h + 0.95f, 0f, 3.2f, 2.8f, 3.2f));
                hn = CollectRenderer(hi, hn, Part(c, g, "CrownB", icoB, leaf, -0.74f, h + 0.42f, 0.26f, 2.6f, 2.3f, 2.6f));
                hn = CollectRenderer(hi, hn, Part(c, g, "CrownC", icoC, leaf, 0.68f, h + 0.58f, -0.30f, 2.5f, 2.2f, 2.5f));
                lowY = h + 0.81f; lowSx = 4.1f; lowSy = 3.1f; lowSz = 3.2f;
            }
            else if (variant == 1)
            {
                // Compact ornamental tree: 2.6 m trunk, 2 crown lobes. Canopy box x/z +-1.40, y h-0.45..h+2.74
                // -> low canopy centroid (0, h + 1.15, 0), envelope 2.8 x 3.2 x 2.8 m.
                h = 2.6f;
                hn = CollectRenderer(hi, hn, Part(c, g, "Trunk", c.trunk, c.bark, 0f, h * 0.5f, 0f, 0.34f, h, 0.34f));
                hn = CollectRenderer(hi, hn, Part(c, g, "CrownA", icoA, leaf, 0f, h + 0.80f, 0f, 2.8f, 2.5f, 2.8f));
                hn = CollectRenderer(hi, hn, Part(c, g, "CrownB", icoB, leaf, 0.12f, h + 1.64f, -0.10f, 2.4f, 2.2f, 2.4f));
                lowY = h + 1.15f; lowSx = 2.8f; lowSy = 3.2f; lowSz = 2.8f;
            }
            else
            {
                // Tall avenue tree: 3.1 m trunk, 3 stacked crown lobes. Canopy box x/z +-1.40, y h-0.48..h+3.35
                // -> low canopy centroid (0, h + 1.44, 0), envelope 2.8 x 3.9 x 2.8 m.
                h = 3.1f;
                hn = CollectRenderer(hi, hn, Part(c, g, "Trunk", c.trunk, c.bark, 0f, h * 0.5f, 0f, 0.34f, h, 0.34f));
                hn = CollectRenderer(hi, hn, Part(c, g, "CrownA", icoA, leaf, 0f, h + 0.72f, 0f, 2.8f, 2.4f, 2.8f));
                hn = CollectRenderer(hi, hn, Part(c, g, "CrownB", icoB, leaf, 0f, h + 1.58f, 0f, 2.6f, 2.3f, 2.6f));
                hn = CollectRenderer(hi, hn, Part(c, g, "CrownC", icoC, leaf, 0f, h + 2.30f, 0f, 2.4f, 2.1f, 2.4f));
                lowY = h + 1.44f; lowSx = 2.8f; lowSy = 3.9f; lowSz = 2.8f;
            }
            // LOD1 (light): low 8-side smooth trunk (same height / radius) + one faceted icosphere (variant salt + 3)
            // scaled to the canopy envelope.
            ln = CollectRenderer(lo, ln, Part(c, g, "TrunkLow", c.trunkLow, c.bark, 0f, h * 0.5f, 0f, 0.34f, h, 0.34f));
            ln = CollectRenderer(lo, ln, Part(c, g, "CrownLow", Ico1(c, salt + 3), leaf, 0f, lowY, 0f, lowSx, lowSy, lowSz));
            LOD[] levels = BuildTwoLevelLods(hi, hn, lo, ln, TreeLod0Transition, TreeLod1Transition);
            if (levels != null)
            {
                // Low tree proxies never cast sun shadows; the full tree (LOD0 trunk + crown lobes) does.
                for (int i = 0; i < ln; i++) if (lo[i] != null) lo[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ApplyLods(AddLodGroup(c, g), levels);
            }
        }

        // ------------------------------------------------------------------ sidewalk furniture

        private static void BuildFurniture(Ctx c, Transform root, int si)
        {
            StreetSpec s = c.L.streets[si];
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            int salt = 3000 + si * 137;
            float step = 40f + Hash01(salt, 1, c.seed) * 10f;                // 40..50 m between spots, sides alternate
            float start = 9f + Hash01(salt, 2, c.seed) * (step - 6f);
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
                int type = r < 0.30f ? 0 : (r < 0.48f ? 1 : (r < 0.86f ? 2 : 3));   // bench / hydrant / trash can / mailbox
                bool room = type == 0 ? c.benches < MaxBenches
                    : type == 1 ? c.hydrants < MaxHydrants
                    : type == 2 ? c.trashCans < MaxTrashCans
                    : c.mailboxes < MaxMailboxes;
                if (!room) continue;
                float half, rad;
                if (type == 0) { half = 1.05f; rad = 0.65f; }        // bench
                else { half = 0.38f; rad = 0.35f; }                  // hydrant / trash can / mailbox
                if (!SpotAllowed(c, x, z, rad)) continue;
                if (!OccFree(c, si, side, p, half, 0.60f)) continue;

                float propYaw = side > 0 ? 180f : 0f; // benches and mailboxes face the road, back to the lots
                if (type == 0)
                {
                    Transform g = Group(root, "Bench_" + c.benches, new Vector3(x, SidewalkTopY, z), alongYaw + propYaw);
                    GameObject seat = BoxR(c, g, "Seat", 0f, 0.47f, 0f, 1.90f, 0.10f, 0.56f, c.wood);
                    AddCollider(seat);
                    BoxR(c, g, "Back", 0f, 0.85f, -0.26f, 1.90f, 0.48f, 0.08f, c.wood);
                    BoxR(c, g, "LegL", -0.82f, 0.225f, 0f, 0.10f, 0.45f, 0.50f, c.iron);
                    BoxR(c, g, "LegR", 0.82f, 0.225f, 0f, 0.10f, 0.45f, 0.50f, c.iron);
                    ApplyPropLod(c, g);
                    c.benches++;
                    // Tidy pairing: a matching bin 1.95 m along the same sidewalk when the spot is free.
                    if (c.trashCans < MaxTrashCans && Hash01(salt + slot, 21, c.seed) < 0.6f)
                    {
                        float binAlong = p + 1.95f;
                        if (SidewalkSpot(c, si, side, binAlong, 0.92f, 0.45f, 0.35f, 0.34f, 0.35f, out float binX, out float binZ))
                        {
                            BuildTrashCan(c, root, alongYaw, binX, binZ);
                            AddOcc(c, si, side, binAlong, 0.34f);
                        }
                    }
                }
                else if (type == 1)
                {
                    Transform g = Group(root, "Hydrant_" + c.hydrants, new Vector3(x, SidewalkTopY, z), alongYaw);
                    GameObject barrel = Part(c, g, "Barrel", c.cyl16, c.mutedRed, 0f, 0.25f, 0f, 0.30f, 0.50f, 0.30f);
                    AddCollider(barrel);
                    Part(c, g, "Dome", c.sph16, c.mutedRed, 0f, 0.52f, 0f, 0.32f, 0.24f, 0.32f);
                    BoxR(c, g, "Nubs", 0f, 0.36f, 0f, 0.56f, 0.12f, 0.14f, c.mutedRed);
                    Part(c, g, "Cap", c.cyl12, c.mutedRed, 0f, 0.66f, 0f, 0.15f, 0.10f, 0.15f);
                    ApplyPropLod(c, g);
                    c.hydrants++;
                }
                else if (type == 2)
                {
                    BuildTrashCan(c, root, alongYaw, x, z);
                }
                else
                {
                    Transform g = Group(root, "Mailbox_" + c.mailboxes, new Vector3(x, SidewalkTopY, z), alongYaw + propYaw);
                    GameObject post = BoxR(c, g, "Post", 0f, 0.55f, 0f, 0.14f, 1.10f, 0.14f, c.wood);
                    AddCollider(post);
                    BoxR(c, g, "Box", 0f, 1.27f, 0f, 0.46f, 0.34f, 0.36f, c.mailNavy);
                    BoxR(c, g, "Lid", 0f, 1.46f, 0f, 0.50f, 0.08f, 0.40f, c.mailNavy);
                    BoxS(c, g, "Label", 0f, 1.29f, 0.185f, 0.26f, 0.11f, 0.02f, c.trimWhite);
                    ApplyPropLod(c, g);
                    c.mailboxes++;
                }
                AddOcc(c, si, side, p, half);
            }
        }

        /// <summary>Smooth 16-side bin, 0.80 m tall, dark green body + dark grey rim.</summary>
        private static void BuildTrashCan(Ctx c, Transform root, float alongYaw, float x, float z)
        {
            Transform g = Group(root, "TrashCan_" + c.trashCans, new Vector3(x, SidewalkTopY, z), alongYaw);
            Part(c, g, "Body", c.cyl16, c.trashBody, 0f, 0.40f, 0f, 0.46f, 0.80f, 0.46f);
            Part(c, g, "Rim", c.cyl16, c.iron, 0f, 0.80f, 0f, 0.52f, 0.08f, 0.52f);
            ApplyPropLod(c, g);
            c.trashCans++;
        }

        /// <summary>Clean street-name poles at the first major intersections: smooth post + beveled crossbar and
        /// one deep-green blade per street direction (the pole's street on axis 0, the crossing street on axis 1).</summary>
        private static void BuildStreetNameSigns(Ctx c, Transform root)
        {
            for (int k = 0; k < c.interCount && c.namePoles < MaxNamePoles; k++)
            {
                if (c.textLabels + 4 > MaxTextLabels) break;
                int ew = c.interEwIdx[k], ns = c.interNsIdx[k];
                if (ew < 0 || ew >= c.L.streets.Count || ns < 0 || ns >= c.L.streets.Count) continue;
                StreetSpec se = c.L.streets[ew], sn = c.L.streets[ns];
                string ewName = UpperName(se), nsName = UpperName(sn);
                if (string.IsNullOrEmpty(ewName) || string.IsNullOrEmpty(nsName)) continue;
                float ix = c.interX[k], iz = c.interZ[k], hE = c.interHalfEW[k], hN = c.interHalfNS[k];
                bool placed = false;
                for (int cand = 0; cand < 8 && !placed; cand++)
                {
                    int corner = cand >> 1;
                    bool onEw = (cand & 1) == 0;
                    int sx = (((corner + k) & 1) == 0) ? 1 : -1;
                    int sz = (((corner + (k >> 1)) & 2) == 0) ? 1 : -1;
                    int si = onEw ? ew : ns;
                    StreetSpec s = onEw ? se : sn;
                    int side = onEw ? sz : sx;
                    float halfCross = onEw ? hN : hE;
                    float along = (onEw ? ix : iz) + (onEw ? sx : sz) * (halfCross + SidewalkWidth + 6.0f);
                    if (!SidewalkSpot(c, si, side, along, 1.05f, 0.45f, 0.30f, 0.45f, 0.45f, out float x, out float z)) continue;
                    float ownYaw = s.eastWest ? 0f : 90f;
                    Transform g = Group(root, "StreetNamePole_" + c.namePoles, new Vector3(x, SidewalkTopY, z), ownYaw);
                    GameObject post = Part(c, g, "Post", c.cyl14, c.poleGreen, 0f, 1.525f, 0f, 0.09f, 3.05f, 0.09f);
                    AddCollider(post);
                    PoleGrimeBand(c, g, 0.09f);                // grime collar: 0.09 * 1.15 wide, on the sidewalk top
                    BoxR(c, g, "Crossbar", 0f, 2.86f, 0f, 0.18f, 0.06f, 0.18f, c.poleGreen);
                    string own = UpperName(s);
                    string other = onEw ? nsName : ewName;
                    if (!string.IsNullOrEmpty(own)) NameBlade(c, g, own, 2.86f, 0, PlateWidthFor(own));
                    if (!string.IsNullOrEmpty(other)) NameBlade(c, g, other, 2.50f, 1, PlateWidthFor(other));
                    ApplyPropLod(c, g);
                    AddOcc(c, si, side, along, 0.45f);
                    c.namePoles++;
                    placed = true;
                }
            }
        }

        /// <summary>Planters with a smooth bush or low rounded hedges along the back edge of the sidewalks (quiet).</summary>
        private static void BuildGreenery(Ctx c, Transform root, int si)
        {
            if (c.greenery >= MaxGreenery) return;
            StreetSpec s = c.L.streets[si];
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            int salt = 5000 + si * 139;
            float step = 34f + Hash01(salt, 1, c.seed) * 10f;                // 34..44 m between spots, sides alternate
            float start = 12f + Hash01(salt, 2, c.seed) * (step - 6f);
            float off = s.width * 0.5f + (SidewalkWidth - 0.28f);            // back edge of the 1.5 m sidewalk band
            float alongYaw = s.eastWest ? 0f : 90f;
            int k = 0;
            for (float p = a0 + start; p + 2.5f <= a1 && c.greenery < MaxGreenery; p += step)
            {
                int side = ((k & 1) == 0) ? 1 : -1;
                int slot = k;
                k++;
                StreetPoint(s, p, side, off, out float x, out float z);
                if (InCrossingCut(s, p, 0.6f, c.L.streets)) continue;
                float r = Hash01(salt + slot, 3, c.seed);
                float half = r < 0.58f ? 0.55f : 0.90f;
                if (!SpotAllowed(c, x, z, GreenerySpotRadius)) continue;
                if (!OccFree(c, si, side, p, half, 0.5f)) continue;
                Transform g;
                if (r < 0.58f)
                {
                    g = Group(root, "Planter_" + c.greenery, new Vector3(x, SidewalkTopY, z), alongYaw);
                    BoxR(c, g, "Box", 0f, 0.225f, 0f, 1.00f, 0.45f, 0.55f, c.planterStone);
                    Part(c, g, "Bush", c.sph16, ((slot & 1) == 0) ? c.leafA : c.leafB, 0f, 0.52f, 0f, 0.84f, 0.62f, 0.80f);
                }
                else
                {
                    g = Group(root, "Hedge_" + c.greenery, new Vector3(x, SidewalkTopY, z), alongYaw);
                    BoxR(c, g, "Hedge", 0f, 0.27f, 0f, 1.70f, 0.54f, 0.48f, c.hedge);
                }
                ApplyPropLod(c, g);              // single-level LODGroup (0.05, every renderer under the group), then culled
                AddOcc(c, si, side, p, half);
                c.greenery++;
            }
        }

        // ------------------------------------------------------------------ bus shelters (2 max)

        private static void BuildBusStops(Ctx c, Transform root)
        {
            int built = 0;
            for (int si = 0; si < c.L.streets.Count && built < MaxBusStops; si++)
            {
                StreetSpec s = c.L.streets[si];
                // v5: only boulevards of at least 7.5 m asphalt carry a shelter (6 / 6.5 / 7 m roads never do). On
                // exactly 7.5 m the bandPos (SidewalkWidth - 0.80 = 0.70) still keeps the 1.50 m roof inside the
                // 1.5 m sidewalk band: roof 0.01 .. 1.51 m from the kerb, front posts at 0.22 m, back posts at 1.32 m.
                if (s.kind == StreetKind.Alley || s.kind == StreetKind.Highway || s.width < ShelterMinRoadWidth) continue;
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
                    if (!SidewalkSpot(c, si, side, along, SidewalkWidth - ShelterBandDepth, 2.9f, 0.70f, 2.45f, 0.6f, out float x, out float z)) continue;
                    Transform g = Group(root, "BusShelter_" + c.busStops, new Vector3(x, SidewalkTopY, z), FacingYaw(alongYaw, side));
                    BuildBusShelter(c, g);
                    AddOcc(c, si, side, along, 2.45f);
                    c.busStops++;
                    built++;
                    break;
                }
            }
        }

        /// <summary>Bus shelter in a road-facing local frame (local +Z toward the road, local X along the street):
        /// beveled roof, smooth posts (front pair with colliders), tinted panes, timber seat and a navy route plate
        /// with two-sided BUS labels.</summary>
        private static void BuildBusShelter(Ctx c, Transform g)
        {
            BoxR(c, g, "Roof", 0f, 2.32f, -0.06f, 3.34f, 0.12f, 1.50f, c.poleGreen);
            BoxS(c, g, "BackGlass", 0f, 1.20f, -0.62f, 2.92f, 1.90f, 0.05f, c.glass);
            BoxS(c, g, "SideGlassL", -1.44f, 1.20f, -0.20f, 0.05f, 1.90f, 0.80f, c.glass);
            BoxS(c, g, "SideGlassR", 1.44f, 1.20f, -0.20f, 0.05f, 1.90f, 0.80f, c.glass);
            GameObject postL = Part(c, g, "PostL", c.cyl12, c.poleGreen, -1.44f, 1.12f, 0.48f, 0.10f, 2.24f, 0.10f);
            AddCollider(postL);
            GameObject postR = Part(c, g, "PostR", c.cyl12, c.poleGreen, 1.44f, 1.12f, 0.48f, 0.10f, 2.24f, 0.10f);
            AddCollider(postR);
            Part(c, g, "BackPostL", c.cyl12, c.poleGreen, -1.44f, 1.12f, -0.62f, 0.09f, 2.24f, 0.09f);
            Part(c, g, "BackPostR", c.cyl12, c.poleGreen, 1.44f, 1.12f, -0.62f, 0.09f, 2.24f, 0.09f);
            BoxR(c, g, "Seat", 0f, 0.52f, -0.28f, 2.10f, 0.08f, 0.42f, c.wood);
            BoxR(c, g, "LegL", -0.85f, 0.26f, -0.28f, 0.08f, 0.52f, 0.34f, c.iron);
            BoxR(c, g, "LegR", 0.85f, 0.26f, -0.28f, 0.08f, 0.52f, 0.34f, c.iron);
            // Route sign at the up-street end: plate faces along the walk (readable approaching from both sides).
            Part(c, g, "RoutePole", c.cyl12, c.poleGreen, 2.05f, 1.21f, -0.50f, 0.07f, 2.42f, 0.07f);
            BoxS(c, g, "RouteFace", 2.05f, 2.16f, -0.50f, 0.07f, 0.52f, 0.62f, c.signFaceBlue != null ? c.signFaceBlue : c.mailNavy);
            string bus = "BUS";
            float fit = FitScaleX(bus, 0.48f, BusTextCharSize);
            // Labels 7 mm proud of the 0.07-thick face on the side each one reads from (yaw -90 -> +X, +90 -> -X).
            Label(c, g, "BusText", bus, 2.05f + 0.042f, 2.16f, -0.50f, -90f, BusTextCharSize, fit);
            Label(c, g, "BusTextBack", bus, 2.05f - 0.042f, 2.16f, -0.50f, 90f, BusTextCharSize, fit);
            ApplyPropLod(c, g);
        }

        // ------------------------------------------------------------------ stop signs

        private static void BuildStopSigns(Ctx c, Transform root)
        {
            for (int k = 0; k < c.interCount && c.stopSigns < MaxStopSigns; k++)
            {
                if (IsSignalIntersection(c, k)) continue;                // signalised crossings carry no STOP signs
                float ix = c.interX[k], iz = c.interZ[k], hE = c.interHalfEW[k], hN = c.interHalfNS[k];
                // Two-way stop for the narrower road of an unequal crossing (the wider road keeps priority; equal
                // widths are all-way crossings). No candidate when the halves differ by StopMinorHalfGap or less
                // (v5: 6 m street half 3.0 vs 7 m Main St 3.5 / 7.5 m boulevard 3.75 -> 0.5 / 0.75 m difference ->
                // the 6 m road stops; 6.5 vs 7.5 = 0.5 m -> the 6.5 m road stops).
                bool ewMinor;
                if (hE < hN - StopMinorHalfGap) ewMinor = true;
                else if (hN < hE - StopMinorHalfGap) ewMinor = false;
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
                    if (c.textLabels >= MaxTextLabels) break;
                    float signYaw = a == 0 ? dirYaw : dirYaw + 180f;   // readable face looks at the oncoming lane
                    Transform g = Group(root, "StopSign_" + c.stopSigns, new Vector3(x, SidewalkTopY, z), signYaw);
                    BuildStopSign(c, g);
                    AddOcc(c, si, side, along, 0.35f);
                    c.stopSigns++;
                }
            }
        }

        /// <summary>Stop sign in a traffic-facing local frame (local +Z = the direction the approached traffic travels,
        /// so the TextMesh readable face (local -Z) looks at the oncoming lane; local X spans the kerb): smooth post
        /// with collider, beveled muted-red octagon plate (axis-aligned square + the same square rotated 45 deg) with
        /// a proud beveled face and a cream STOP label.</summary>
        private static void BuildStopSign(Ctx c, Transform g)
        {
            GameObject post = Part(c, g, "Post", c.cyl14, c.poleGreen, 0f, 1.225f, 0f, 0.075f, 2.45f, 0.075f);
            AddCollider(post);
            PoleGrimeBand(c, g, 0.075f);                   // grime collar: 0.075 * 1.15 wide, on the sidewalk top
            BoxR(c, g, "PlateA", 0f, 2.18f, 0f, 0.66f, 0.66f, 0.035f, c.mutedRed);
            PartRot(c, g, "PlateB", c.bevRound, c.mutedRed, 0f, 2.18f, 0f, 0.66f, 0.66f, 0.035f, new Vector3(0f, 0f, 45f));
            BoxR(c, g, "PlateFace", 0f, 2.18f, 0f, 0.60f, 0.60f, 0.05f, c.mutedRed);
            string stop = "STOP";
            float fit = FitScaleX(stop, 0.52f, SmallTextCharSize);
            // Proud at z = -0.03 on the traffic-facing side of the 0.05-thick PlateFace (-0.025); yaw 0 reads from
            // local -Z (= the oncoming lane, see BuildStopSigns).
            Label(c, g, "StopText", stop, 0f, 2.18f, -0.03f, 0f, SmallTextCharSize, fit);
            ApplyPropLod(c, g);
        }

        // ------------------------------------------------------------------ parked cars (high-poly CarShell sedans)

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

        /// <summary>v5 kerb-parking rule: parked cars only on roads at least 6.5 m wide (kerb offset half - 1.25 m
        /// keeps the 0.91 m half-width body 0.34 m clear of the kerb) that are NOT TownTraffic loop streets (the
        /// loops drive their moving cars along the lane centre half - 1.5 m that a parked car would occupy).</summary>
        private static bool CarStreet(StreetSpec s)
        {
            if (s == null || s.kind == StreetKind.Alley || s.width < CarMinRoadWidth) return false;
            string n = s.name;
            if (string.IsNullOrEmpty(n)) return true;
            for (int i = 0; i < CarExcludedStreets.Length; i++)
                if (string.Equals(n, CarExcludedStreets[i], StringComparison.Ordinal)) return false;
            return true;
        }

        private static void BuildCars(Ctx c, Transform root, int si)
        {
            StreetSpec s = c.L.streets[si];
            if (!CarStreet(s)) return;
            float a0 = s.eastWest ? s.rect.minX : s.rect.minZ;
            float a1 = s.eastWest ? s.rect.maxX : s.rect.maxZ;
            float len = a1 - a0;
            if (len < 18f) return;
            int salt = 7000 + si * 149;
            // Kerb lane: body half-width 0.91 m -> car spans half - 2.16 .. half - 0.34 (0.34 m clear of the kerb,
            // inner flank on the half - 2.15 parking lane line).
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
                    int colour = (int)(Hash01(sideSalt + slot * 53, 3, c.seed) * 4f) & 3;   // 4 muted paints only
                    // Right-hand traffic, facing the direction of travel of the adjacent lane:
                    // EW south kerb (side -1) -> +X (yaw 90), EW north kerb (side +1) -> -X (yaw 270),
                    // NS east kerb (side +1, high x) -> +Z (yaw 0), NS west kerb (side -1) -> -Z (yaw 180).
                    float yaw = alongYaw + (side > 0 ? 270f : 90f);
                    Transform g = Group(root, "Car_" + c.cars, new Vector3(x, RoadTopY, z), yaw);
                    BuildCar(c, g, colour);
                    c.carAlong[si * 2 + sideIdx].Add(p);
                    c.cars++;
                }
            }
        }

        /// <summary>High-poly parked sedan, local +Z = front, root at the road top:
        /// one CarShell MeshRenderer (submesh 0 paint, submesh 1 glass) + 4 SmoothCylinder(24) wheels + 4 hubcaps +
        /// 2 beveled bumpers + beveled grille + 2 beveled warm-white headlights + 2 beveled muted-red taillights +
        /// 2 small beveled mirrors = 18 renderers; BoxCollider (1.82 x 1.44 x 4.42 at y 0.72) on the car root.
        /// Root LODGroup: LOD0 (CarDetailTransition) = the 13 small detail renderers (4 hubcaps, 2 bumpers, grille,
        /// 2 headlights, 2 taillights, 2 mirrors); the CarShell body and the 4 wheels are in NO LOD level, so the
        /// low-poly silhouette (body + wheels) stays drawn at any distance. Every renderer is in at most one level.</summary>
        private static void BuildCar(Ctx c, Transform g, int colour)
        {
            int idx = colour & 3;
            Material body = c.carBody[idx];
            GameObject shell = TownMeshKit.MeshObject("Body", c.carShell, c.carMats[idx], g);
            if (shell != null) c.objects++;
            BoxCollider col = g.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.72f, 0f);
            col.size = new Vector3(1.82f, 1.44f, 4.42f);
            c.colliders++;
            Renderer[] detail = new Renderer[13];
            int dn = 0;
            // 4 smooth tyres (axis along X, never in a LOD level) + 4 hubcaps proud on the outer face (LOD0).
            for (int wx = -1; wx <= 1; wx += 2)
            {
                for (int wz = -1; wz <= 1; wz += 2)
                {
                    PartRot(c, g, "Wheel", c.cyl24, c.tire, wx * 0.80f, 0.31f, wz * 1.38f, 0.62f, 0.22f, 0.62f, WheelEuler);
                    dn = CollectRenderer(detail, dn, PartRot(c, g, "Hubcap", c.cyl20, c.hub, wx * 0.905f, 0.31f, wz * 1.38f, 0.34f, 0.04f, 0.34f, WheelEuler));
                }
            }
            // Beveled body-colour bumpers, dark grille, small beveled warm headlights / muted red taillights, mirrors
            // (all LOD0 detail parts: 4 hubcaps + 2 + 1 + 2 + 2 + 2 = 13).
            dn = CollectRenderer(detail, dn, BoxR(c, g, "BumperF", 0f, 0.46f, 2.23f, 1.86f, 0.16f, 0.18f, body));
            dn = CollectRenderer(detail, dn, BoxR(c, g, "BumperR", 0f, 0.46f, -2.23f, 1.86f, 0.16f, 0.18f, body));
            dn = CollectRenderer(detail, dn, BoxR(c, g, "Grille", 0f, 0.665f, 2.235f, 0.66f, 0.13f, 0.06f, c.iron));
            dn = CollectRenderer(detail, dn, BoxR(c, g, "Headlight", -0.44f, 0.665f, 2.232f, 0.26f, 0.11f, 0.06f, c.lampWarm));
            dn = CollectRenderer(detail, dn, BoxR(c, g, "Headlight", 0.44f, 0.665f, 2.232f, 0.26f, 0.11f, 0.06f, c.lampWarm));
            dn = CollectRenderer(detail, dn, BoxR(c, g, "Taillight", -0.45f, 0.67f, -2.232f, 0.28f, 0.10f, 0.06f, c.lampRed));
            dn = CollectRenderer(detail, dn, BoxR(c, g, "Taillight", 0.45f, 0.67f, -2.232f, 0.28f, 0.10f, 0.06f, c.lampRed));
            dn = CollectRenderer(detail, dn, BoxR(c, g, "Mirror", -0.86f, 0.94f, 0.78f, 0.16f, 0.09f, 0.12f, body));
            dn = CollectRenderer(detail, dn, BoxR(c, g, "Mirror", 0.86f, 0.94f, 0.78f, 0.16f, 0.09f, 0.12f, body));
            Renderer[] lvl0 = TrimRenderers(detail, dn);
            if (lvl0 != null)
            {
                // Car trim (hubcaps, bumpers, grille, lights, mirrors) does not cast sun shadows; body + wheels do.
                for (int i = 0; i < lvl0.Length; i++) if (lvl0[i] != null) lvl0[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ApplyLods(AddLodGroup(c, g), new LOD[] { new LOD(CarDetailTransition, lvl0) });
            }
        }

        // ------------------------------------------------------------------ simple parking lines (beside real parked cars)

        /// <summary>Short, light parking-lane marks: only on kerbs where parked cars actually landed, one 3.2 m mark
        /// beside up to MaxLinesPerSide cars per kerb (first / middle / last), at the inner edge of the kerb lane.</summary>
        private static void BuildParkingLines(Ctx c, Transform root)
        {
            int sides = 0;
            for (int si = 0; si < c.L.streets.Count && sides < MaxParkingLineSides && c.parkingLines < MaxParkingLines; si++)
            {
                StreetSpec s = c.L.streets[si];
                if (s.kind == StreetKind.Alley) continue;
                float half = s.width * 0.5f;
                for (int sideIdx = 0; sideIdx < 2 && sides < MaxParkingLineSides && c.parkingLines < MaxParkingLines; sideIdx++)
                {
                    List<float> list = c.carAlong[si * 2 + sideIdx];
                    if (list == null || list.Count == 0) continue;
                    int side = sideIdx == 0 ? -1 : 1;
                    float across = side * (half - 2.15f);
                    int laid = 0, prevIdx = -1;
                    for (int m = 0; m < MaxLinesPerSide && c.parkingLines < MaxParkingLines; m++)
                    {
                        if (m > 0 && list.Count <= m) break;
                        int idx = m == 0 ? 0 : (m == 1 ? list.Count / 2 : list.Count - 1);
                        if (idx == prevIdx) continue;
                        prevIdx = idx;
                        float along = list[idx];
                        if (InCrossingCut(s, along, 2.2f, c.L.streets)) continue;
                        float x, z;
                        if (s.eastWest) { x = along; z = s.centerCoord + across; }
                        else { x = s.centerCoord + across; z = along; }
                        float hx = s.eastWest ? 1.6f : 0.04f, hz = s.eastWest ? 0.04f : 1.6f;
                        if (StripeBlocked(c, x - hx, z - hz, x + hx, z + hz)) continue;
                        if (s.eastWest) Flat(c, root, "ParkingLine", x, RoadTopY + MarkingLift, z, 3.2f, 0.03f, 0.08f, c.markingFaint);
                        else Flat(c, root, "ParkingLine", x, RoadTopY + MarkingLift, z, 0.08f, 0.03f, 3.2f, c.markingFaint);
                        c.parkingLines++;
                        laid++;
                    }
                    if (laid > 0) sides++;
                }
            }
        }

        // ------------------------------------------------------------------ LOD helpers (Unity LODGroup)

        /// <summary>Adds a LODGroup to the group root (all renderers of a level are children of the LODGroup's own
        /// GameObject) and counts it. Null-safe: returns null when the group is missing.</summary>
        private static LODGroup AddLodGroup(Ctx c, Transform group)
        {
            if (group == null) return null;
            LODGroup lg = group.gameObject.AddComponent<LODGroup>();
            if (lg == null) return null;
            c.lodGroups++;
            return lg;
        }

        /// <summary>Applies the level table (ordered from the highest transition to the lowest) and recalculates
        /// the group bounds. No LODGroup or empty table -> no-op.</summary>
        private static void ApplyLods(LODGroup lg, LOD[] levels)
        {
            if (lg == null || levels == null || levels.Length == 0) return;
            lg.SetLODs(levels);
            lg.RecalculateBounds();
        }

        /// <summary>Two-level table: LOD0 = hi[0..hn) at t0, LOD1 = lo[0..ln) at t1, then culled. Falls back to a
        /// single LOD0 level when LOD1 is empty and to null when LOD0 is empty.</summary>
        private static LOD[] BuildTwoLevelLods(Renderer[] hi, int hn, Renderer[] lo, int ln, float t0, float t1)
        {
            Renderer[] lvl0 = TrimRenderers(hi, hn);
            if (lvl0 == null) return null;
            Renderer[] lvl1 = TrimRenderers(lo, ln);
            if (lvl1 == null) return new LOD[] { new LOD(t0, lvl0) };
            return new LOD[] { new LOD(t0, lvl0), new LOD(t1, lvl1) };
        }

        /// <summary>Collects a part's Renderer into a fixed array (returns the new count; no-op for null parts).</summary>
        private static int CollectRenderer(Renderer[] arr, int count, GameObject go)
        {
            if (go == null || arr == null || count >= arr.Length) return count;
            Renderer r = go.GetComponent<Renderer>();
            if (r == null) return count;
            arr[count] = r;
            return count + 1;
        }

        /// <summary>Exact-length copy of the first count renderers, or null when none were collected.</summary>
        private static Renderer[] TrimRenderers(Renderer[] arr, int count)
        {
            if (arr == null || count <= 0) return null;
            if (count == arr.Length) return arr;
            Renderer[] trimmed = new Renderer[count];
            Array.Copy(arr, trimmed, count);
            return trimmed;
        }

        /// <summary>Single-level LODGroup for a small prop or greenery root (bench, hydrant, bin, mailbox,
        /// street-name pole, STOP sign, bus shelter, planter, hedge): every direct child renderer (mesh parts +
        /// legacy TextMesh labels) goes into LOD0 with PropLodTransition, so nothing stays always visible and the
        /// whole prop culls beyond that screen height. No renderers -> skipped (no LODGroup).</summary>
        private static void ApplyPropLod(Ctx c, Transform group)
        {
            if (group == null) return;
            int n = group.childCount;
            if (n <= 0) return;
            Renderer[] all = new Renderer[n];
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                Transform ch = group.GetChild(i);
                if (ch == null) continue;
                Renderer r = ch.GetComponent<Renderer>();
                if (r != null) all[k++] = r;
            }
            Renderer[] lvl0 = TrimRenderers(all, k);
            if (lvl0 == null) return;
            // Small props / greenery (benches, bins, hydrants, mailboxes, poles, signs, shelters, planters, hedges)
            // do not cast sun shadows: the cascades skip hundreds of tiny renderers.
            for (int i = 0; i < lvl0.Length; i++) if (lvl0[i] != null) lvl0[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            LODGroup lg = AddLodGroup(c, group);
            if (lg == null) return;
            ApplyLods(lg, new LOD[] { new LOD(PropLodTransition, lvl0) });
        }

        // ------------------------------------------------------------------ mesh objects (TownMeshKit)

        /// <summary>Short slightly-wider oxidized-teal grime collar at a teal pole's base: one SmoothCylinder(16)
        /// band, PoleGrimeHeight tall, diameter = wrapped base diameter * PoleGrimeRadiusScale, bottom on the sidewalk
        /// top (local y 0 in every pole group: Signal_&lt;n&gt;, StreetNamePole_&lt;n&gt;, StopSign_&lt;n&gt;). One mesh per pole;
        /// it is a direct child of the group root, so the prop LODGroup / signal group picks it up with the pole.</summary>
        private static GameObject PoleGrimeBand(Ctx c, Transform g, float baseDiameter)
        {
            float d = baseDiameter * PoleGrimeRadiusScale;
            return Part(c, g, "PoleGrime", c.cyl16, c.poleGrime, 0f, PoleGrimeHeight * 0.5f, 0f, d, PoleGrimeHeight, d);
        }

        private static Transform Group(Transform parent, string name, Vector3 worldPos, float yaw)
        {
            GameObject go = new GameObject(name);
            Transform g = go.transform;
            g.SetParent(parent, false);
            g.position = worldPos;
            g.rotation = Quaternion.Euler(0f, yaw, 0f);
            return g;
        }

        /// <summary>MeshObject from a cached TownMeshKit mesh at local (x, y, z) with local scale (sx, sy, sz).</summary>
        private static GameObject Part(Ctx c, Transform parent, string name, Mesh mesh, Material mat, float x, float y, float z,
            float sx, float sy, float sz)
        {
            if (mesh == null) return null;
            GameObject go = TownMeshKit.MeshObject(name, mesh, mat, parent);
            if (go == null) return null;
            Transform t = go.transform;
            t.localPosition = new Vector3(x, y, z);
            t.localScale = new Vector3(sx, sy, sz);
            c.objects++;
            return go;
        }

        /// <summary>Part with a local Euler rotation.</summary>
        private static GameObject PartRot(Ctx c, Transform parent, string name, Mesh mesh, Material mat, float x, float y, float z,
            float sx, float sy, float sz, Vector3 euler)
        {
            GameObject go = Part(c, parent, name, mesh, mat, x, y, z, sx, sy, sz);
            if (go != null) go.transform.localRotation = Quaternion.Euler(euler);
            return go;
        }

        /// <summary>Chamfered box centred on local (x, y, z): default 8 % bevel (props, heads, housings).</summary>
        private static GameObject Box(Ctx c, Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material mat)
        {
            return Part(c, parent, name, c.bev, mat, x, y, z, sx, sy, sz);
        }

        /// <summary>Chunkier 12 % bevel box (timber, bumpers, small car parts, posts, plates).</summary>
        private static GameObject BoxR(Ctx c, Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material mat)
        {
            return Part(c, parent, name, c.bevRound, mat, x, y, z, sx, sy, sz);
        }

        /// <summary>Flat crisp plate (2 % bevel) for sign faces, glass panes and labels.</summary>
        private static GameObject BoxS(Ctx c, Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material mat)
        {
            return Part(c, parent, name, c.bevSharp, mat, x, y, z, sx, sy, sz);
        }

        /// <summary>Road paint slab (1 % bevel) lying on the road top.</summary>
        private static GameObject Flat(Ctx c, Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material mat)
        {
            return Part(c, parent, name, c.flat, mat, x, y, z, sx, sy, sz);
        }

        /// <summary>Explicit BoxCollider (unit cube, scaled by the object's own transform) on a whitelisted solid part.</summary>
        private static void AddCollider(GameObject go)
        {
            if (go == null) return;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = Vector3.zero;
            bc.size = Vector3.one;
        }
    }
}
