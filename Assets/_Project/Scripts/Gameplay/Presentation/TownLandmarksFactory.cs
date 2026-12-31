using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Schedule-I-style identity pass for the F1 procedural towns (round 3 "clean look, simplified colours,
    /// no flashing lights, high-poly models" - docs/team/town-clean-highpoly-blueprint.md).
    /// ProceduralCityBuilder calls Build() after the generic F1 layout geometry: it adds a themed terrain ring
    /// beyond the city edge, a calm horizon silhouette, ONE iconic landmark per district (placed in a free spot
    /// near the district hub, never on a road or building lot), 2-4 signature civic landmarks per city and a
    /// small set of themed street-dressing props. Layout itself still comes from F1CityGenerator.
    ///
    /// Round-3 rules honoured here:
    ///   - Muted palette only: walls warm brick #A9563F / #9A4E3B, cream #E4D8BE, stone #CFC4B0, sage #9DAE94,
    ///     slate blue #8FA3B0, sand #D8C49E; trim #EDE8DC; roofs charcoal #3A3D42 / dark brown #4E3F33;
    ///     glass #263544; ONE muted accent per theme (green #2F5D45, navy #2E4A6B, coral #A6503F,
    ///     sage #5E7355, slate #44586A); every emissive is steady soft warm (no neon glow planes,
    ///     no multi-colour lights, no pulsing / blinking).
    ///   - Windows are uniform dark glass with off-white frames (no random lit checkerboard).
    ///   - Every mesh is a TownMeshKit high-poly mesh (BeveledBox, SmoothCylinder, TaperedCylinder,
    ///     SmoothSphere, ArchPanel) via TownMeshKit.MeshObject - no GameObject.CreatePrimitive.
    ///   - Landmark silhouettes and street-facing TextMesh labels are kept; decor has no colliders except the
    ///     solid mass of landmarks (BoxCollider on solid boxes / cylinders).
    ///
    /// LOD (docs/team/f1-lod-and-sweep.md §L2, same convention as TownStreetFurniture):
    ///   - every district / signature landmark group root carries ONE LODGroup: its big masses (main body, roof,
    ///     tower / silo / tank shell, arch frame, big sign panel, statue base, fountain basin) stay always drawn
    ///     (in no LOD level) and every other renderer (window frames/glass, railings, braces, fins, awnings, steps,
    ///     totems, crates, lamp heads, flags, TextMesh labels) is detail in a single level at DetailLodTransition,
    ///     so it culls with distance; unknown names default to detail;
    ///   - landmark trees (the St. Jude live oak: trunk + SmoothSphere lobes) get two levels: full at
    ///     TreeLod0Transition, then a low TaperedCylinder(8, 0.62) trunk + one SmoothSphere(10, 6) crown proxy at
    ///     TreeLod1Transition, then culled;
    ///   - tiny street-dressing prop groups (crates, bollards, lamps, logs, hydrants...) get a single-level LODGroup
    ///     at PropLodTransition listing all their renderers;
    ///   - skyline / terrain-ring / backdrop meshes are far silhouettes and carry NO LODGroup.
    /// </summary>
    public static class TownLandmarksFactory
    {
        // LOD (docs/team/f1-lod-and-sweep.md §L2): Unity LODGroup screen-relative transition heights.
        private const float DetailLodTransition = 0.14f;   // landmark detail renderers (frames, glass, braces, rails, steps, fins, labels) -> culled
        private const float PropLodTransition = 0.05f;     // single-level tiny props (dressing: crates, bollards, lamps, logs) -> culled
        private const float TreeLod0Transition = 0.10f;    // full landmark tree (trunk + crown lobes) -> low proxy
        private const float TreeLod1Transition = 0.025f;   // low tree proxy -> culled

        public struct AtmosphereHint
        {
            public Color fogColor;
            public float fogDensity;
            public Color ambientSky;
        }

        public static AtmosphereHint AtmosphereFor(string cityId)
        {
            string id = (cityId ?? "").ToLowerInvariant();
            AtmosphereHint h = new AtmosphereHint { fogColor = new Color(0.62f, 0.66f, 0.72f), fogDensity = 0.0012f, ambientSky = new Color(0.55f, 0.6f, 0.68f) };
            if (id.Contains("mesa") || id == "city_b") { h.fogColor = new Color(0.86f, 0.62f, 0.44f); h.fogDensity = 0.0016f; h.ambientSky = new Color(0.82f, 0.62f, 0.46f); }
            else if (id.Contains("millport")) { h.fogColor = new Color(0.58f, 0.68f, 0.76f); h.fogDensity = 0.0018f; h.ambientSky = new Color(0.50f, 0.62f, 0.72f); }
            else if (id.Contains("jude")) { h.fogColor = new Color(0.50f, 0.62f, 0.46f); h.fogDensity = 0.0034f; h.ambientSky = new Color(0.46f, 0.60f, 0.46f); }
            else if (id.Contains("timber")) { h.fogColor = new Color(0.60f, 0.70f, 0.66f); h.fogDensity = 0.0020f; h.ambientSky = new Color(0.50f, 0.64f, 0.60f); }
            else if (id.Contains("cedar")) { h.fogColor = new Color(0.78f, 0.86f, 0.92f); h.fogDensity = 0.0009f; h.ambientSky = new Color(0.66f, 0.76f, 0.88f); }
            else if (id.Contains("caldera")) { h.fogColor = new Color(0.34f, 0.18f, 0.12f); h.fogDensity = 0.0030f; h.ambientSky = new Color(0.52f, 0.30f, 0.22f); }
            else if (id.Contains("york")) { h.fogColor = new Color(0.46f, 0.50f, 0.58f); h.fogDensity = 0.0016f; h.ambientSky = new Color(0.44f, 0.48f, 0.60f); }
            return h;
        }

        private enum Theme { Generic, RedMesa, Millport, StJude, Timberline, CedarCrest, Caldera, NewYork }

        private static Theme ThemeOf(string cityId)
        {
            string id = (cityId ?? "").ToLowerInvariant();
            if (id.Contains("mesa") || id == "city_b") return Theme.RedMesa;
            if (id.Contains("millport")) return Theme.Millport;
            if (id.Contains("jude")) return Theme.StJude;
            if (id.Contains("timber")) return Theme.Timberline;
            if (id.Contains("cedar")) return Theme.CedarCrest;
            if (id.Contains("caldera")) return Theme.Caldera;
            if (id.Contains("york")) return Theme.NewYork;
            return Theme.Generic;
        }

        /// <summary>True for themes whose own coast/harbor should keep the generic west water.</summary>
        public static bool KeepsHarbor(string cityId)
        {
            Theme t = ThemeOf(cityId);
            return t == Theme.Millport || t == Theme.StJude || t == Theme.NewYork || t == Theme.Generic;
        }

        private sealed class MatEntry
        {
            public Color color;
            public float metal;
            public float smooth;
            public bool glow;
            public int surface = -1;   // TownSurface index or -1 for untextured
            public float tiling = 1f;
            public Material mat;
        }

        private sealed class Ctx
        {
            public Transform root;
            public GeneratedCityLayout layout;
            public Theme theme;
            public List<Material> owned;
            public Shader lit;
            public Shader glow;
            public float halfW;
            public float halfD;
            public int seed;
            public readonly List<MatEntry> cache = new List<MatEntry>();
            public readonly List<Vector3> placed = new List<Vector3>();
        }

        // ------------------------------------------------------------------ entry point

        public static void Build(Transform root, GeneratedCityLayout layout, string cityId, List<Material> ownedMaterials)
        {
            if (root == null || layout == null) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader glow = Shader.Find("Underlord/EmissiveGlow");
            if (glow == null) glow = lit;

            Ctx c = new Ctx
            {
                root = new GameObject("TownLandmarks").transform,
                layout = layout,
                theme = ThemeOf(cityId),
                owned = ownedMaterials ?? new List<Material>(),
                lit = lit,
                glow = glow,
                halfW = layout.totalWidth * 0.5f,
                halfD = layout.totalDepth * 0.5f,
                seed = layout.seed
            };
            c.root.SetParent(root, false);
            c.root.localPosition = Vector3.zero;

            BuildTerrainRing(c);
            BuildSkyline(c);
            BuildDistrictLandmarks(c);
            BuildSignatureLandmarks(c);
            BuildStreetDressing(c);
        }

        // ------------------------------------------------------------------ materials

        private static Color Hex(uint rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        private static Material Mat(Ctx c, Color col, float metal, float smooth)
        {
            return MatFull(c, col, metal, smooth, -1, 1f);
        }

        private static Material Mat(Ctx c, Color col) { return Mat(c, col, 0.05f, 0.25f); }

        /// <summary>Textured lit material: applies a TownTextureLibrary surface (shared static textures, not owned).</summary>
        private static Material MatTex(Ctx c, Color col, TownSurface surface, float tiling, float metal, float smooth)
        {
            return MatFull(c, col, metal, smooth, (int)surface, tiling);
        }

        private static Material MatTex(Ctx c, Color col, TownSurface surface, float tiling)
        {
            return MatFull(c, col, 0.05f, 0.25f, (int)surface, tiling);
        }

        private static Material MatFull(Ctx c, Color col, float metal, float smooth, int surface, float tiling)
        {
            for (int i = 0; i < c.cache.Count; i++)
            {
                MatEntry e = c.cache[i];
                if (!e.glow && e.color == col && Mathf.Approximately(e.metal, metal) && Mathf.Approximately(e.smooth, smooth)
                    && e.surface == surface && Mathf.Approximately(e.tiling, tiling)) return e.mat;
            }
            if (c.lit == null) return null;
            Material m = new Material(c.lit);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            else if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (surface >= 0) TownTextureLibrary.Apply(m, (TownSurface)surface, tiling);
            c.owned.Add(m);
            c.cache.Add(new MatEntry { color = col, metal = metal, smooth = smooth, glow = false, surface = surface, tiling = tiling, mat = m });
            return m;
        }

        private static Material Glow(Ctx c, Color col, float intensity)
        {
            for (int i = 0; i < c.cache.Count; i++)
            {
                MatEntry e = c.cache[i];
                if (e.glow && e.color == col && Mathf.Approximately(e.metal, intensity)) return e.mat;
            }
            if (c.glow == null) return null;
            Material m = new Material(c.glow);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", col * intensity);
            c.owned.Add(m);
            c.cache.Add(new MatEntry { color = col, metal = intensity, smooth = 0f, glow = true, mat = m });
            return m;
        }

        // ------------------------------------------------------------------ palette shortcuts (blueprint §2)

        private static Material Glass(Ctx c) { return Mat(c, Hex(0x263544), 0.25f, 0.90f); }            // dark glass
        private static Material Trim(Ctx c) { return Mat(c, Hex(0xEDE8DC), 0.02f, 0.28f); }              // off-white trim
        private static Material DarkMat(Ctx c) { return Mat(c, Hex(0x2B2E33), 0.25f, 0.34f); }           // charcoal metal
        private static Material IronMat(Ctx c) { return Mat(c, Hex(0x2C2F33), 0.35f, 0.45f); }           // dark iron
        private static Material Warm(Ctx c) { return Glow(c, new Color(1f, 0.80f, 0.48f, 1f), 1.75f); }  // steady soft warm glow
        private static Material Lava(Ctx c) { return Glow(c, new Color(1f, 0.46f, 0.18f, 1f), 1.75f); }  // steady muted lava
        private static Material Steel(Ctx c) { return MatTex(c, Hex(0x7C8892), TownSurface.Corrugated, 2.5f, 0.45f, 0.36f); }
        private static Material SteelPlain(Ctx c) { return Mat(c, Hex(0x7C8892), 0.50f, 0.42f); }
        private static Material Wood(Ctx c) { return MatTex(c, Hex(0x5A4334), TownSurface.Wood, 2f, 0.04f, 0.22f); }
        private static Material WoodL(Ctx c) { return MatTex(c, Hex(0x7A6048), TownSurface.Wood, 2f, 0.04f, 0.22f); }
        private static Material RoofCharcoal(Ctx c) { return MatTex(c, Hex(0x3A3D42), TownSurface.Shingle, 2.5f, 0.05f, 0.25f); }
        private static Material RoofBrown(Ctx c) { return MatTex(c, Hex(0x4E3F33), TownSurface.Shingle, 2.5f, 0.05f, 0.25f); }
        private static Material Stone(Ctx c) { return MatTex(c, Hex(0xCFC4B0), TownSurface.Stone, 2f, 0.05f, 0.28f); }
        private static Material Concrete(Ctx c) { return MatTex(c, Hex(0xCFC9BC), TownSurface.Concrete, 2f, 0.05f, 0.22f); }
        private static Material Brick(Ctx c) { return MatTex(c, Hex(0xA9563F), TownSurface.Brick, 2.5f, 0.04f, 0.22f); }
        private static Material BrickAlt(Ctx c) { return MatTex(c, Hex(0x9A4E3B), TownSurface.Brick, 2.5f, 0.04f, 0.22f); }
        private static Material CreamTex(Ctx c) { return MatTex(c, Hex(0xE4D8BE), TownSurface.Stucco, 1.5f, 0.03f, 0.22f); }
        private static Material SandTex(Ctx c) { return MatTex(c, Hex(0xD8C49E), TownSurface.Stucco, 1.5f, 0.03f, 0.22f); }
        private static Material SageTex(Ctx c) { return MatTex(c, Hex(0x9DAE94), TownSurface.Siding, 2.5f, 0.04f, 0.24f); }
        private static Material SlateBlueTex(Ctx c) { return MatTex(c, Hex(0x8FA3B0), TownSurface.Siding, 2.5f, 0.04f, 0.24f); }
        private static Material AccentGreen(Ctx c) { return Mat(c, Hex(0x2F5D45), 0.05f, 0.26f); }
        private static Material AccentNavy(Ctx c) { return Mat(c, Hex(0x2E4A6B), 0.05f, 0.26f); }
        private static Material AccentCoral(Ctx c) { return Mat(c, Hex(0xA6503F), 0.05f, 0.26f); }
        private static Material AccentSage(Ctx c) { return Mat(c, Hex(0x5E7355), 0.05f, 0.26f); }
        private static Material AccentSlate(Ctx c) { return Mat(c, Hex(0x44586A), 0.05f, 0.26f); }
        private static Material LeafA(Ctx c) { return MatTex(c, Hex(0x4B7A43), TownSurface.Grass, 2f, 0.02f, 0.20f); }
        private static Material LeafB(Ctx c) { return MatTex(c, Hex(0x5B8A4A), TownSurface.Grass, 2f, 0.02f, 0.20f); }
        private static Material LeafDeep(Ctx c) { return MatTex(c, Hex(0x3F6A3E), TownSurface.Grass, 2f, 0.02f, 0.20f); }
        private static Material Water(Ctx c) { return Mat(c, Hex(0x2B4250), 0.20f, 0.90f); }
        private static Material FountainWater(Ctx c) { return Mat(c, Hex(0x4F7F8C), 0.10f, 0.88f); }

        // ------------------------------------------------------------------ high-poly primitives (TownMeshKit)

        private static float BevelFrac(Vector3 size, float bevelM)
        {
            float maxDim = Mathf.Max(Mathf.Abs(size.x), Mathf.Max(Mathf.Abs(size.y), Mathf.Abs(size.z)));
            float b = Mathf.Clamp(2f * bevelM / Mathf.Max(0.05f, maxDim), 0.01f, 0.32f);
            return Mathf.Clamp(Mathf.Round(b * 200f) / 200f, 0.01f, 0.32f);
        }

        private static GameObject MeshPart(Transform parent, string name, Mesh mesh, Material m, Vector3 lp, Vector3 scale, Vector3 euler)
        {
            if (mesh == null) return null;
            GameObject go = TownMeshKit.MeshObject(name, mesh, m, parent);
            if (go == null) return null;
            go.transform.localPosition = lp;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            return go;
        }

        /// <summary>Beveled box centered at lp with optional BoxCollider (solid landmark masses only).</summary>
        private static GameObject BAt(Transform p, string n, Vector3 lp, Vector3 size, Material m, bool col, Vector3 euler)
        {
            GameObject go = MeshPart(p, n, TownMeshKit.BeveledBox(BevelFrac(size, 0.07f)), m, lp, size, euler);
            if (go != null && col) go.AddComponent<BoxCollider>();
            return go;
        }

        /// <summary>Grounded beveled box: baseY is the underside, so it never floats.</summary>
        private static GameObject B(Transform p, string n, float x, float baseY, float z, float sx, float sy, float sz, Material m, bool col = false, float yaw = 0f)
        {
            return BAt(p, n, new Vector3(x, baseY + sy * 0.5f, z), new Vector3(sx, sy, sz), m, col, new Vector3(0f, yaw, 0f));
        }

        /// <summary>Rotated beveled box centered at (x, cy, z).</summary>
        private static GameObject BR(Transform p, string n, float x, float cy, float z, float sx, float sy, float sz, Material m, Vector3 euler)
        {
            return BAt(p, n, new Vector3(x, cy, z), new Vector3(sx, sy, sz), m, false, euler);
        }

        /// <summary>Grounded smooth cylinder (TownMeshKit.SmoothCylinder(20)) with diameter d and height h.</summary>
        private static GameObject C(Transform p, string n, float x, float baseY, float z, float d, float h, Material m, bool col = false)
        {
            GameObject go = MeshPart(p, n, TownMeshKit.SmoothCylinder(20), m, new Vector3(x, baseY + h * 0.5f, z), new Vector3(d, h, d), Vector3.zero);
            if (go != null && col) go.AddComponent<BoxCollider>();
            return go;
        }

        private static GameObject S(Transform p, string n, float x, float cy, float z, float d, Material m)
        {
            return MeshPart(p, n, TownMeshKit.SmoothSphere(18, 12), m, new Vector3(x, cy, z), new Vector3(d, d, d), Vector3.zero);
        }

        private static GameObject S3(Transform p, string n, float x, float cy, float z, float dx, float dy, float dz, Material m)
        {
            return MeshPart(p, n, TownMeshKit.SmoothSphere(18, 12), m, new Vector3(x, cy, z), new Vector3(dx, dy, dz), Vector3.zero);
        }

        /// <summary>Half-buried smooth dome: sphere centered on the ground plane, top at height h.</summary>
        private static GameObject Dome(Transform p, string n, float x, float z, float d, float h, Material m)
        {
            return MeshPart(p, n, TownMeshKit.SmoothSphere(18, 12), m, new Vector3(x, 0f, z), new Vector3(d, h * 2f, d), Vector3.zero);
        }

        /// <summary>Single smooth tapered cylinder segment baseY..baseY+h, base diameter dBase, top diameter dTop.</summary>
        private static GameObject TaperSeg(Transform p, string n, float x, float baseY, float z, float dBase, float dTop, float h, Material m)
        {
            float topScale = Mathf.Clamp(dTop / Mathf.Max(0.05f, dBase), 0.05f, 1.5f);
            topScale = Mathf.Clamp(Mathf.Round(topScale * 20f) / 20f, 0.05f, 1.5f);
            return MeshPart(p, n, TownMeshKit.TaperedCylinder(20, topScale), m, new Vector3(x, baseY + h * 0.5f, z), new Vector3(dBase, h, dBase), Vector3.zero);
        }

        /// <summary>Smooth cone/taper (pines, volcanoes, spires, cooling towers, stacks). `steps` is kept for call-site
        /// compatibility; the geometry is one high-poly TaperedCylinder.</summary>
        private static void Taper(Transform p, string n, float x, float baseY, float z, float dBase, float dTop, float h, int steps, Material m)
        {
            TaperSeg(p, n, x, baseY, z, dBase, dTop, h, m);
        }

        /// <summary>Unit arched panel (TownMeshKit.ArchPanel): width w, total height h, bottom at baseY.</summary>
        private static GameObject Arch(Transform p, string n, float x, float baseY, float z, float w, float h, float thickness, Material m, bool col = false)
        {
            GameObject go = MeshPart(p, n, TownMeshKit.ArchPanel(12), m, new Vector3(x, baseY + h * 0.5f, z), new Vector3(w, h, thickness), Vector3.zero);
            if (go != null && col) go.AddComponent<BoxCollider>();
            return go;
        }

        private static void Gable(Transform p, string n, float x, float baseY, float z, float w, float d, float rise, Material m, float yaw)
        {
            GameObject g = new GameObject(n);
            g.transform.SetParent(p, false);
            g.transform.localPosition = new Vector3(x, baseY, z);
            g.transform.localEulerAngles = new Vector3(0f, yaw, 0f);
            float half = w * 0.5f;
            float ang = Mathf.Atan2(rise, half) * Mathf.Rad2Deg;
            float len = Mathf.Sqrt(half * half + rise * rise) + 0.3f;
            BAt(g.transform, n + "_L", new Vector3(-half * 0.5f, rise * 0.5f, 0f), new Vector3(len, 0.25f, d + 0.8f), m, false, new Vector3(0f, 0f, ang));
            BAt(g.transform, n + "_R", new Vector3(half * 0.5f, rise * 0.5f, 0f), new Vector3(len, 0.25f, d + 0.8f), m, false, new Vector3(0f, 0f, -ang));
        }

        /// <summary>Uniform dark-glass window grid with off-white frames proud of the wall (no lit checkerboard).</summary>
        private static void Windows(Transform p, float cx, float baseY, float faceZ, float w, float h, int rows, int cols, Material glass, Material frame, float sign)
        {
            float cw = w / cols;
            float rh = h / rows;
            float wf = Mathf.Min(1.20f, cw * 0.68f);
            float wg = Mathf.Min(1.00f, cw * 0.56f);
            for (int r = 0; r < rows; r++)
            {
                for (int k = 0; k < cols; k++)
                {
                    float x = cx - w * 0.5f + cw * (k + 0.5f);
                    float y = baseY + rh * (r + 0.5f);
                    B(p, "WinFrame", x, y - 0.56f, faceZ + sign * 0.05f, wf, 1.12f, 0.10f, frame);
                    B(p, "WinGlass", x, y - 0.50f, faceZ + sign * 0.09f, wg, 1.00f, 0.08f, glass);
                }
            }
        }

        private static void Label(Transform p, string text, Vector3 lp, float size, Color color, float yaw)
        {
            GameObject go = new GameObject("Label");
            go.transform.SetParent(p, false);
            go.transform.localPosition = lp;
            go.transform.localEulerAngles = new Vector3(0f, yaw, 0f);
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.alignment = TextAlignment.Center;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.characterSize = size;
            tm.fontSize = 48;
            tm.color = color;
        }

        private static float H(int a, int b, int salt)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393) ^ (uint)(b * 668265263) ^ (uint)(salt * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        private static Transform Group(Ctx c, string name, float x, float z, float yaw)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(c.root, false);
            g.transform.localPosition = new Vector3(x, 0f, z);
            g.transform.localEulerAngles = new Vector3(0f, yaw, 0f);
            return g.transform;
        }

        // ------------------------------------------------------------------ LOD (Unity LODGroup, docs/team/f1-lod-and-sweep.md §L2)

        /// <summary>
        /// Shared single-level detail LOD (docs/team/f1-lod-and-sweep.md §L2.1): collects every Renderer under
        /// <paramref name="root"/> (MeshRenderers, legacy TextMesh labels, inactive children). Renderers whose
        /// GameObject name matches one of <paramref name="essentialPrefixes"/> (exact or ordinal prefix) stay
        /// ALWAYS drawn (in no LOD level); every other renderer is DETAIL and goes into ONE LOD level at
        /// <paramref name="transition"/> so it culls with distance. Unknown names default to detail (newly added
        /// trim culls). No detail renderers -> no LODGroup; null root or an existing LODGroup -> no-op.
        /// </summary>
        private static LODGroup AddDetailLod(GameObject root, float transition = DetailLodTransition, params string[] essentialPrefixes)
        {
            return AddDetailLodExcluding(root, transition, essentialPrefixes, null);
        }

        /// <summary>
        /// Same as AddDetailLod, plus renderers whose name matches <paramref name="excludePrefixes"/> are always
        /// DETAIL even when they also match an essential prefix (e.g. "Brownstone" body essential while
        /// "Brownstone_Win" / "Brownstone_Stoop" / "Brownstone_FrontDoor" stay detail).
        /// </summary>
        private static LODGroup AddDetailLodExcluding(GameObject root, float transition, string[] essentialPrefixes, string[] excludePrefixes)
        {
            if (root == null) return null;
            if (root.GetComponent<LODGroup>() != null) return null;
            Renderer[] all = root.GetComponentsInChildren<Renderer>(true);
            if (all == null || all.Length == 0) return null;
            List<Renderer> details = new List<Renderer>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null) continue;
                string partName = r.gameObject.name;
                if (MatchesAnyPrefix(partName, excludePrefixes)) { details.Add(r); continue; }
                if (MatchesAnyPrefix(partName, essentialPrefixes)) continue;
                details.Add(r);
            }
            if (details.Count == 0) return null;
            // Landmark details (arches, doors, frames, rails, braces, props, labels) do not cast sun shadows.
            for (int i = 0; i < details.Count; i++) if (details[i] != null) details[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            LODGroup lg = root.AddComponent<LODGroup>();
            if (lg == null) return null;
            lg.SetLODs(new LOD[] { new LOD(transition, details.ToArray()) });
            lg.RecalculateBounds();
            return lg;
        }

        /// <summary>True when <paramref name="name"/> equals or starts with any non-empty entry (ordinal).</summary>
        private static bool MatchesAnyPrefix(string name, string[] prefixes)
        {
            if (string.IsNullOrEmpty(name) || prefixes == null) return false;
            for (int i = 0; i < prefixes.Length; i++)
            {
                string p = prefixes[i];
                if (string.IsNullOrEmpty(p)) continue;
                if (name == p || name.StartsWith(p, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>Tiny prop group (street dressing: crates, bollards, lamps, logs, hydrants): single-level
        /// LODGroup at PropLodTransition listing ALL its renderers (including TextMesh label renderers), then
        /// culled. Empty group -> no-op.</summary>
        private static void AddPropLod(Transform g)
        {
            if (g == null) return;
            AddDetailLod(g.gameObject, PropLodTransition);
        }

        /// <summary>
        /// Landmark tree LOD (docs/team/f1-lod-and-sweep.md §L2.3): LOD0 at TreeLod0Transition = every full
        /// renderer under the group (trunk, SmoothSphere crown lobes, hanging moss); LOD1 at TreeLod1Transition =
        /// one low TaperedCylinder(8, 0.62f) trunk proxy (same local placement / scale as the full trunk) + one low
        /// SmoothSphere(10, 6) crown proxy scaled to the union bounding box of the full crown lobes; then culled.
        /// Lobes are (x, centreY, z, diameter) in the group's local space; proxies reuse the tree's own bark and
        /// foliage materials (no new materials). Null-safe: any missing input -> no LODGroup.
        /// </summary>
        private static void AddTreeLod(Transform root, GameObject trunk, Vector4[] lobes, Material bark, Material leaf)
        {
            if (root == null || trunk == null || lobes == null || lobes.Length == 0) return;
            if (root.GetComponent<LODGroup>() != null) return;
            Renderer[] full = root.GetComponentsInChildren<Renderer>(true);
            if (full == null || full.Length == 0) return;

            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            for (int i = 0; i < lobes.Length; i++)
            {
                Vector4 l = lobes[i];
                float r = l.w * 0.5f;
                if (l.x - r < minX) minX = l.x - r;
                if (l.x + r > maxX) maxX = l.x + r;
                if (l.y - r < minY) minY = l.y - r;
                if (l.y + r > maxY) maxY = l.y + r;
                if (l.z - r < minZ) minZ = l.z - r;
                if (l.z + r > maxZ) maxZ = l.z + r;
            }
            Vector3 crownCenter = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f);
            Vector3 crownSize = new Vector3(maxX - minX, maxY - minY, maxZ - minZ);

            Transform tt = trunk.transform;
            GameObject trunkLow = MeshPart(root, trunk.name + "Low", TownMeshKit.TaperedCylinder(8, 0.62f), bark,
                tt.localPosition, tt.localScale, tt.localEulerAngles);
            GameObject crownLow = MeshPart(root, "CrownLow", TownMeshKit.SmoothSphere(10, 6), leaf, crownCenter, crownSize, Vector3.zero);
            Renderer trunkLowRenderer = trunkLow != null ? trunkLow.GetComponent<Renderer>() : null;
            Renderer crownLowRenderer = crownLow != null ? crownLow.GetComponent<Renderer>() : null;
            if (trunkLowRenderer == null || crownLowRenderer == null)
            {
                if (trunkLow != null) trunkLow.SetActive(false);
                if (crownLow != null) crownLow.SetActive(false);
                return;
            }
            // Low tree proxies never cast sun shadows; the full tree (LOD0) does.
            trunkLowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            crownLowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            LODGroup lg = root.gameObject.AddComponent<LODGroup>();
            if (lg == null) return;
            lg.SetLODs(new LOD[] { new LOD(TreeLod0Transition, full), new LOD(TreeLod1Transition, new Renderer[] { trunkLowRenderer, crownLowRenderer }) });
            lg.RecalculateBounds();
        }

        /// <summary>District landmark LOD dispatch (docs/team/f1-lod-and-sweep.md §L2.2): the St. Jude live oak
        /// (i % 5 == 3) already carries its own two-level tree LOD from LandmarkBayou; the N.Y. brownstone row
        /// keeps its window frames / glass / stoops / front doors as detail although the body uses one prefix.</summary>
        private static void ApplyDistrictLod(Theme t, int i, Transform g)
        {
            if (g == null) return;
            if (t == Theme.StJude && i % 5 == 3) return;
            if (t == Theme.NewYork && i % 5 == 3)
            {
                AddDetailLodExcluding(g.gameObject, DetailLodTransition, DistrictEssentials(t, i),
                    new[] { "Brownstone_Win", "Brownstone_Stoop", "Brownstone_FrontDoor" });
                return;
            }
            AddDetailLod(g.gameObject, DetailLodTransition, DistrictEssentials(t, i));
        }

        /// <summary>Always-drawn prefixes per district landmark (variant i % 5, same switch as Landmark*): big
        /// masses only - main body, roof, tower / silo / tank shell, arch frame, big sign, steamer, pool, statue
        /// base. Everything else in the group defaults to detail (window frames/glass, braces, railings, steps,
        /// totems, planters, crates, lamp heads, flags, labels) and culls at DetailLodTransition.</summary>
        private static string[] DistrictEssentials(Theme t, int i)
        {
            switch (t)
            {
                case Theme.RedMesa:
                    switch (i % 5)
                    {
                        case 0: return new[] { "Mission_Nave", "Mission_Tower", "Mission_BellL", "Mission_BellR" };            // church mass + twin bell towers
                        case 1: return new[] { "Tower_Leg", "Tank", "Tank_Cap" };                                              // water tower legs + tank shell + cap (brace rides the Tank prefix)
                        case 2: return new[] { "Saloon_Body", "Saloon_FalseFront", "Saloon_Porch" };                           // saloon mass + false front + porch overhang
                        case 3: return new[] { "Mill_Mast", "Mill_Blade", "Mill_Hub", "Mill_Tail" };                           // windmill mast + wheel (trough is detail)
                        default: return new[] { "Post_Body", "Post_Parapet", "Post_Silo", "Post_Radio_Mast", "Post_Beacon" }; // trading post + silo + mast
                    }
                case Theme.Millport:
                    switch (i % 5)
                    {
                        case 0: return new[] { "Lighthouse_Shaft", "Lighthouse_Band", "Lighthouse_Lamp", "Lighthouse_Roof", "Lighthouse_Keeper" }; // gallery rail is detail
                        case 1: return new[] { "Clock_Shaft", "Clock_Cornice", "Clock_Belfry", "Clock_Roof", "Clock_Face_Z" }; // clock face drawn, hand is detail
                        case 2: return new[] { "Crane_Leg", "Crane_Deck", "Crane_Boom" };                                      // crane frame (cab, cable, hook container are detail)
                        case 3: return new[] { "Market_Hall", "Market_Roof" };                                                  // anchor sign + label are detail
                        default: return new[] { "Cannery" };                                                                   // hall + stack + cap + roof
                    }
                case Theme.StJude:
                    switch (i % 5)
                    {
                        case 0: return new[] { "Church_Nave", "Church_Roof", "Steeple_Base", "Steeple_Spire" };                 // cross, windows, label are detail
                        case 1: return new[] { "Stilt" };                                                                      // stilt legs, floor, house, roof, porch (windows + label are detail)
                        case 2: return new[] { "Pool", "Steamer_Hull", "Steamer_Deck", "Steamer_Pilot", "Steamer_PaddleWheel" }; // the two stacks are detail
                        case 3: return new string[0];                                                                          // live oak: two-level tree LOD (AddTreeLod), never reached
                        default: return new[] { "Shack", "Sign_Pole", "Crawfish" };                                            // shack + roof + sign totem (label is detail)
                    }
                case Theme.Timberline:
                    switch (i % 5)
                    {
                        case 0: return new[] { "Lodge_LogCourse", "Lodge_Roof" };                                              // chimney, windows, label are detail
                        case 1: return new[] { "Mill_Shed", "Mill_Roof", "Mill_Stack", "Saw_Blade" };                          // log pile, saw stand, label are detail
                        case 2: return new[] { "Lookout_Leg", "Lookout_Cab", "Lookout_Roof" };                                 // braces, rail, windows are detail
                        case 3: return new[] { "Stump", "Axe_Handle", "Axe_Head" };                                            // label is detail
                        default: return new[] { "Arch_Post", "Arch_Beam" };                                                    // log arch frame (pines + label are detail)
                    }
                case Theme.CedarCrest:
                    switch (i % 5)
                    {
                        case 0: return new[] { "Club_Hall", "Club_Roof", "Club_Column", "Club_Pediment" };                     // windows + label are detail
                        case 1: return new[] { "Fountain_Basin", "Fountain_Water", "Fountain_Tier1", "Fountain_Tier2" };      // orb + jet are detail
                        case 2: return new[] { "Villa_Main", "Villa_Wing", "Villa_Roof", "Villa_Tower" };                       // tower cap rides the tower prefix (windows, hedges are detail)
                        case 3: return new[] { "Green", "Bunker", "Flag_Pole" };                                               // flag, hole, cart are detail
                        default: return new[] { "Gazebo_Floor", "Gazebo_Roof", "Gazebo_Finial", "Gate_Pillar" };               // gazebo posts + gate orbs are detail
                    }
                case Theme.Caldera:
                    switch (i % 5)
                    {
                        case 0: return new[] { "Vent_Cone" };                                                                  // steam puffs + glow are detail
                        case 1: return new[] { "Obsidian" };                                                                   // spire + shards (glow ring is detail)
                        case 2: return new[] { "Lava_Pool", "Lavafall" };                                                      // pool + cliff + fall (the 8 rim boulders are detail)
                        case 3: return new[] { "Cooling_Tower_Base", "Cooling_Tower_Upper", "Cooling_Tower_Rim", "Plant_Hall" }; // steam puffs, pipe, windows, label are detail
                        default: return new[] { "Obs_Base", "Obs_Dome", "Obs_Scope" };                                         // slit is detail
                    }
                case Theme.NewYork:
                    switch (i % 5)
                    {
                        case 0: return new[] { "Deco_Base", "Deco_Step", "Deco_Spire" };                                       // window bands + beacon are detail
                        case 1: return new[] { "Billboard_Podium", "Billboard_Frame", "Billboard_Panel" };                     // big sign panels drawn (brace + label are detail)
                        case 2: return new[] { "Subway_Floor", "Subway_Void", "Subway_Post", "Station_Kiosk", "Steam_Stack" }; // rails, globes, steam puffs, label are detail
                        case 3: return new[] { "Brownstone", "WaterTower_Tank", "WaterTower_Cap" };                            // frames/glass/stoops/doors/tank legs excluded as detail, see ApplyDistrictLod
                        default: return new[] { "Super_Base", "Super_Mid", "Super_Top", "Super_Helipad", "Super_Antenna" };     // window bands + helipad H are detail
                    }
                default:
                    return new string[0];
            }
        }

        /// <summary>Always-drawn prefixes per signature civic landmark (docs/team/f1-lod-and-sweep.md §L2.2): big
        /// masses, roof/roof slabs, towers / silos / tank shells, arch frames, big sign panels, bridges' piers,
        /// deck, girders and anchors; details (window frames/glass, braces, railings, steps, balconies, awnings,
        /// totems, planters, lamp heads, crates, flags, labels) cull at DetailLodTransition.</summary>
        private static string[] SigEssentials(Theme t, int i)
        {
            string[] waterTower = { "WT_Leg", "WT_Tank", "WT_Cone" };                     // braces, finial, label are detail
            switch (t)
            {
                case Theme.RedMesa:
                    if (i == 0) return new[] { "Mission_Nave", "Mission_Espadana", "Mission_Buttress", "Mission_Arcade" }; // bells, arches, cross, door, steps, lancets, label are detail
                    if (i == 1) return waterTower;
                    return new[] { "MotelSign_Plinth", "MotelSign_Shaft", "MotelSign_Bar", "MotelSign_StarCore" };           // rays, tubes, arrow, label are detail
                case Theme.Millport:
                    if (i == 0) return new[] { "Foundry_Hall", "Foundry_SawRoof", "Foundry_Boiler", "Foundry_Stack" };      // saw glass, windows, door, label are detail
                    if (i == 1) return new[] { "Silo_Tube", "Silo_Cap", "Silo_Head", "Silo_Conveyor" };                     // windows, door, label are detail
                    return new[] { "Crane_Quay", "Crane_Leg", "Crane_Deck", "Crane_Boom", "Quay_Container" };               // cab, cable, hook container are detail
                case Theme.StJude:
                    if (i == 0) return new[] { "Cath_Nave", "Cath_Roof", "Cath_Transept", "Cath_Tower", "Cath_Belfry", "Cath_Spire" }; // crosses, buttresses, rose, doors, lancets, label are detail
                    if (i == 1) return waterTower;
                    return new[] { "Hall_Body", "Hall_Cornice", "Hall_Roof", "Hall_Column", "Hall_PorticoTop", "Hall_Pediment", "Hall_Cupola" }; // door, steps, windows, label are detail
                case Theme.Timberline:
                    if (i == 0) return new[] { "Mill_Shed", "Mill_Roof", "Mill_Monitor", "Mill_Stack", "Mill_Blade" };      // log deck, log pile, windows, label are detail
                    if (i == 1) return new[] { "Depot_House", "Depot_Roof", "Depot_Chimney", "Depot_Platform", "Depot_Canopy" }; // rails, sleepers, signal, windows, label are detail
                    if (i == 2) return waterTower;
                    return new[] { "Church_Nave", "Church_Roof", "Church_Tower", "Church_Belfry", "Church_Spire" };          // cross, door, lancet, windows, label are detail
                case Theme.CedarCrest:
                    if (i == 0) return new[] { "Lodge_StoneBase", "Lodge_TimberUpper", "Lodge_Roof", "Lodge_Chimney" };      // balcony, rails, entry canopy/posts, door, windows, label are detail
                    if (i == 1) return new[] { "Clock_Plinth", "Clock_Shaft", "Clock_Belfry", "Clock_Roof", "Clock_Face" };  // band, finial, hands are detail
                    return new[] { "Pylon_Base", "Pylon_Leg", "Pylon_Head", "Pylon_CrossArm", "Gondola_Body", "Gondola_Roof" }; // braces, sheaves, cables, hangers, windows are detail
                case Theme.Caldera:
                    if (i == 0) return new[] { "Refinery_Hall", "Refinery_Roof", "Refinery_Annex", "Refinery_FlareStack", "Refinery_Tank" }; // tips, plumes, pipes, windows, label are detail
                    if (i == 1) return new[] { "Cooling_Tower_Base", "Cooling_Tower_Upper", "Cooling_Tower_Rim", "Cooling_Pumphouse" }; // steam puffs, pipe, windows, label are detail
                    return new[] { "Slag_Heap" };                                                                          // embers, conveyor, trestle, sign post, label are detail
                case Theme.NewYork:
                    if (i == 0) return new[] { "Brownstone_Body", "Brownstone_Cornice", "Row_Tank" };                       // stoops, doors, windows are detail
                    if (i == 1) return new[] { "Rail_Col", "Rail_Tie", "Rail_Deck", "Rail_Girder", "Rail_Track", "Rail_Station" }; // windows, signal, label are detail
                    if (i == 2) return new[] { "Theatre_Body", "Theatre_Cornice", "Theatre_Pilaster", "Theatre_Frieze", "Theatre_Marquee", "Theatre_BladeBack" }; // blade panels, doors, posters, label are detail
                    return new[] { "Bridge_Pier", "Bridge_TowerBeam", "Bridge_TowerArchTop", "Bridge_Deck", "Bridge_SideGirder", "Bridge_Anchor" }; // lamps, cables, hangers are detail
                default:
                    if (i == 0) return new[] { "Hall_Body", "Hall_Cornice", "Hall_Roof", "Hall_Column", "Hall_PorticoTop", "Hall_Pediment", "Hall_Cupola" };
                    return waterTower;
            }
        }

        // ------------------------------------------------------------------ free-spot search

        private static bool SpotFree(Ctx c, float x, float z, float rad)
        {
            float lim = Mathf.Min(c.halfW, c.halfD) - rad - 2f;
            if (Mathf.Abs(x) > lim || Mathf.Abs(z) > lim) return false;
            float plaza = c.layout.plazaHalfSize + rad + 3f;
            if (Mathf.Abs(x) < plaza && Mathf.Abs(z) < plaza) return false;
            for (int i = 0; i < c.layout.roads.Count; i++)
            {
                RoadArterySpec r = c.layout.roads[i];
                float d = Mathf.Abs((r.isEastWest ? z : x) - r.centerCoord);
                if (d < r.width * 0.5f + rad + 4f) return false;
            }
            for (int i = 0; i < c.layout.buildings.Count; i++)
            {
                CityBuildingSpec b = c.layout.buildings[i];
                if (Mathf.Abs(x - b.worldX) < b.width * 0.5f + rad + 1.5f && Mathf.Abs(z - b.worldZ) < b.depth * 0.5f + rad + 1.5f) return false;
            }
            for (int i = 0; i < c.layout.districts.Count; i++)
            {
                DistrictZoneSpec d = c.layout.districts[i];
                if (Mathf.Abs(x - d.gateX) < rad + 9f && Mathf.Abs(z - d.gateZ) < rad + 9f) return false;
            }
            for (int i = 0; i < c.placed.Count; i++)
            {
                Vector3 q = c.placed[i];
                if (Mathf.Abs(x - q.x) < rad + q.z + 1f && Mathf.Abs(z - q.y) < rad + q.z + 1f) return false;
            }
            return true;
        }

        private static Vector2 FindSpot(Ctx c, float cx, float cz, float rad, int salt)
        {
            for (float r = 6f; r <= 150f; r += 4f)
            {
                int steps = 12;
                float off = H(salt, (int)r, c.seed) * 6.2831f;
                for (int k = 0; k < steps; k++)
                {
                    float a = off + k * (6.2831f / steps);
                    float x = cx + Mathf.Cos(a) * r;
                    float z = cz + Mathf.Sin(a) * r;
                    if (SpotFree(c, x, z, rad))
                    {
                        c.placed.Add(new Vector3(x, z, rad));
                        return new Vector2(x, z);
                    }
                }
            }
            // Fallback: just outside the city edge, east side
            float fx = c.halfW + 16f + rad;
            float fz = Mathf.Clamp(cz, -c.halfD, c.halfD);
            c.placed.Add(new Vector3(fx, fz, rad));
            return new Vector2(fx, fz);
        }

        // ------------------------------------------------------------------ terrain ring

        private static void BuildTerrainRing(Ctx c)
        {
            // Calm single-tone terrain: grass #5E8C4A for green themes, muted sand / dirt for Red Mesa / Caldera.
            Color ground;
            switch (c.theme)
            {
                case Theme.RedMesa: ground = Hex(0xC9B58F); break;
                case Theme.Caldera: ground = Hex(0x6B625C); break;
                default: ground = Hex(0x5E8C4A); break;
            }
            float span = Mathf.Max(c.halfW, c.halfD) * 2f + 1400f;
            // Top at -0.30 so it sits just below the F1 fringe (-0.17); walkable apron past the city edge.
            TownSurface ringSurface = (c.theme == Theme.RedMesa || c.theme == Theme.Caldera) ? TownSurface.Dirt : TownSurface.Grass;
            B(c.root, "Ring_Terrain", 0f, -0.9f, 0f, span, 0.6f, span,
                MatTex(c, ground, ringSurface, Mathf.Clamp(span / 14f, 20f, 160f), 0.02f, 0.12f), false);

            if (c.theme == Theme.StJude)
            {
                Material water = Water(c);
                float R = Mathf.Max(c.halfW, c.halfD) * 1.45f + 70f;
                for (int i = 0; i < 18; i++)
                {
                    float a = (i + H(i, 3, c.seed) * 0.6f) / 18f * 6.2831f;
                    float rr = R * (0.8f + H(i, 5, c.seed) * 0.5f);
                    float d = 40f + H(i, 7, c.seed) * 60f;
                    C(c.root, "Bayou_Pool", Mathf.Cos(a) * rr, -0.31f, Mathf.Sin(a) * rr, d, 0.04f, water);
                }
            }
            if (c.theme == Theme.Caldera)
            {
                Material lava = Lava(c);
                float R = Mathf.Max(c.halfW, c.halfD) * 1.45f + 60f;
                for (int i = 0; i < 14; i++)
                {
                    float a = (i + H(i, 11, c.seed) * 0.7f) / 14f * 6.2831f;
                    float rr = R * (0.85f + H(i, 13, c.seed) * 0.4f);
                    C(c.root, "Lava_Pool", Mathf.Cos(a) * rr, -0.31f, Mathf.Sin(a) * rr, 14f + H(i, 17, c.seed) * 22f, 0.05f, lava);
                }
            }
            if (c.theme == Theme.CedarCrest)
            {
                Material fair = MatTex(c, Hex(0x5E8C4A), TownSurface.Grass, 2f, 0.02f, 0.15f);
                Material fairLight = MatTex(c, Hex(0x6B9A55), TownSurface.Grass, 2f, 0.02f, 0.15f);
                float R = Mathf.Max(c.halfW, c.halfD) + 70f;
                // golf fairway stripes beyond the east fringe (two calm greens)
                for (int i = 0; i < 6; i++)
                    B(c.root, "Fairway", R + 40f + i * 3f, -0.31f, -60f + i * 20f, 120f, 0.04f, 10f, i % 2 == 0 ? fairLight : fair);
                C(c.root, "Putting_Green", R + 60f, -0.30f, 70f, 36f, 0.06f, fair);
                Material flag = AccentCoral(c);
                C(c.root, "Flag_Pole", R + 60f, -0.30f, 70f, 0.15f, 5f, Trim(c));
                B(c.root, "Flag", R + 60.7f, 4f, 70f, 1.4f, 0.9f, 0.05f, flag);
            }
        }

        // ------------------------------------------------------------------ skyline

        private static void BuildSkyline(Ctx c)
        {
            Transform sky = Group(c, "Skyline", 0f, 0f, 0f);
            float R = Mathf.Max(c.halfW, c.halfD) * 1.45f + 115f;
            int n;
            switch (c.theme)
            {
                case Theme.RedMesa: n = 26; break;
                case Theme.Millport: n = 28; break;
                case Theme.StJude: n = 54; break;
                case Theme.Timberline: n = 70; break;
                case Theme.CedarCrest: n = 22; break;
                case Theme.Caldera: n = 20; break;
                case Theme.NewYork: n = 64; break;
                default: n = 20; break;
            }
            for (int i = 0; i < n; i++)
            {
                float a = (i + H(i, 1, c.seed) * 0.5f) / n * 6.2831f;
                float rr = R * (0.95f + H(i, 2, c.seed) * 0.35f);
                float x = Mathf.Cos(a) * rr;
                float z = Mathf.Sin(a) * rr;
                float yaw = -a * Mathf.Rad2Deg;
                float r1 = H(i, 3, c.seed);
                float r2 = H(i, 4, c.seed);
                switch (c.theme)
                {
                    case Theme.RedMesa: SkylineMesa(c, sky, i, x, z, r1, r2); break;
                    case Theme.Millport: SkylineMillport(c, sky, i, x, z, yaw, r1, r2); break;
                    case Theme.StJude: SkylineBayou(c, sky, i, x, z, r1, r2); break;
                    case Theme.Timberline: SkylinePines(c, sky, i, x, z, r1, r2); break;
                    case Theme.CedarCrest: SkylineHills(c, sky, i, x, z, r1, r2); break;
                    case Theme.Caldera: SkylineVolcanic(c, sky, i, x, z, r1, r2); break;
                    case Theme.NewYork: SkylineTowers(c, sky, i, x, z, yaw, r1, r2); break;
                }
            }
            if (c.theme == Theme.Caldera) BuildGreatVolcano(c, sky, R);
            if (c.theme == Theme.Timberline) BuildMountains(c, sky, R);
            if (c.theme == Theme.RedMesa) BuildBigMesaBackdrop(c, sky, R);
        }

        private static void SkylineMesa(Ctx c, Transform p, int i, float x, float z, float r1, float r2)
        {
            // Muted sandstone layers: brick-sand / sand / stone
            Material s1 = MatTex(c, Hex(0x9A6A4A), TownSurface.Dirt, 2f, 0.02f, 0.1f);
            Material s2 = MatTex(c, Hex(0xB58862), TownSurface.Dirt, 2f, 0.02f, 0.1f);
            Material s3 = MatTex(c, Hex(0xCFC4B0), TownSurface.Dirt, 2f, 0.02f, 0.1f);
            float w = 34f + r1 * 60f;
            float h = 28f + r2 * 70f;
            float d = w * (0.6f + r1 * 0.5f);
            B(p, "Mesa_Talus", x, 0f, z, w * 1.25f, h * 0.35f, d * 1.25f, s1);
            B(p, "Mesa_Wall", x, h * 0.35f, z, w, h * 0.45f, d, s2);
            B(p, "Mesa_Cap", x, h * 0.80f, z, w * 0.96f, h * 0.20f, d * 0.96f, s3);
            if (r1 > 0.55f)
                B(p, "Butte_Spire", x + w * 0.9f, 0f, z, 10f, h * 1.1f, 10f, s2);
        }

        private static void BuildBigMesaBackdrop(Ctx c, Transform p, float R)
        {
            Material s2 = MatTex(c, Hex(0xB58862), TownSurface.Dirt, 2f, 0.02f, 0.1f);
            Material s3 = MatTex(c, Hex(0xD8C49E), TownSurface.Dirt, 2f, 0.02f, 0.1f);
            // one huge hero mesa behind the north skyline
            B(p, "Hero_Mesa_Body", 0f, 0f, R + 80f, 220f, 95f, 90f, s2);
            B(p, "Hero_Mesa_Cap", 0f, 95f, R + 80f, 208f, 16f, 84f, s3);
            B(p, "Hero_Butte", 150f, 0f, R + 40f, 30f, 120f, 30f, s2);
            B(p, "Hero_Butte_Cap", 150f, 120f, R + 40f, 34f, 10f, 34f, s3);
        }

        private static void SkylineMillport(Ctx c, Transform p, int i, float x, float z, float yaw, float r1, float r2)
        {
            Material brick = Brick(c);
            Material steel = Steel(c);
            Material rust = Mat(c, Hex(0x8A5A3F), 0.4f, 0.4f);
            Transform g = Group(c, "Port_" + i, x, z, yaw);
            g.SetParent(p, false);
            int kind = i % 4;
            if (kind == 0)
            {
                // warehouse block with sawtooth roof
                float w = 30f + r1 * 30f;
                B(g, "Warehouse", 0f, 0f, 0f, w, 11f + r2 * 8f, 22f, brick);
                B(g, "Roof_Step", 0f, 11f + r2 * 8f, 0f, w * 0.9f, 2f, 18f, steel);
            }
            else if (kind == 1)
            {
                BuildPortCrane(c, g, rust, steel, 0f, 0f, 1f);
            }
            else if (kind == 2)
            {
                // container stacks (muted coral / navy / slate / sage corrugated boxes)
                Material[] cols =
                {
                    MatTex(c, Hex(0xA6503F), TownSurface.Corrugated, 2f, 0.3f, 0.4f),
                    MatTex(c, Hex(0x2E4A6B), TownSurface.Corrugated, 2f, 0.3f, 0.4f),
                    MatTex(c, Hex(0x44586A), TownSurface.Corrugated, 2f, 0.3f, 0.4f),
                    MatTex(c, Hex(0x5E7355), TownSurface.Corrugated, 2f, 0.3f, 0.4f)
                };
                for (int a = 0; a < 4; a++)
                    for (int b = 0; b < 3; b++)
                        for (int h = 0; h < 1 + (int)(H(a * 7 + b, i, c.seed) * 3f); h++)
                            B(g, "Container", a * 6.4f - 10f, h * 2.7f, b * 2.8f, 6f, 2.6f, 2.5f, cols[(a + b + h) % 4]);
            }
            else
            {
                float sh = 42f + r1 * 20f;
                TaperSeg(g, "Smokestack", 0f, 0f, 0f, 5f, 3f, sh, brick);
                C(g, "Stack_Band", 0f, sh - 6f, 0f, 5.3f, 2f, Trim(c));
                B(g, "Boiler_House", 12f, 0f, 0f, 20f, 14f, 16f, steel);
            }
        }

        private static void BuildPortCrane(Ctx c, Transform g, Material rust, Material steel, float x, float z, float scale)
        {
            float legH = 38f * scale;
            B(g, "Crane_LegA", x - 9f * scale, 0f, z - 6f * scale, 2f, legH, 2f, rust);
            B(g, "Crane_LegB", x - 9f * scale, 0f, z + 6f * scale, 2f, legH, 2f, rust);
            B(g, "Crane_LegC", x + 9f * scale, 0f, z - 6f * scale, 2f, legH, 2f, rust);
            B(g, "Crane_LegD", x + 9f * scale, 0f, z + 6f * scale, 2f, legH, 2f, rust);
            B(g, "Crane_Deck", x, legH, z, 22f * scale, 2.2f, 16f * scale, steel);
            B(g, "Crane_Boom", x + 20f * scale, legH + 2.2f, z, 52f * scale, 2.4f, 3f, rust);
            B(g, "Crane_Cab", x - 4f * scale, legH + 2.2f, z, 7f, 5f, 5f, steel);
            B(g, "Crane_Cable", x + 30f * scale, legH - 12f, z, 0.25f, 14f, 0.25f, steel);
            B(g, "Crane_Hook_Container", x + 30f * scale, legH - 15f, z, 6f, 2.6f, 2.5f, MatTex(c, Hex(0xA6503F), TownSurface.Corrugated, 2f, 0.3f, 0.4f));
        }

        private static void SkylineBayou(Ctx c, Transform p, int i, float x, float z, float r1, float r2)
        {
            Material bark = Wood(c);
            Material leaf = LeafDeep(c);
            Material moss = Mat(c, Hex(0x7C8C5E), 0.0f, 0.1f);
            float h = 14f + r1 * 12f;
            C(p, "Cypress_Trunk", x, 0f, z, 2.2f + r2 * 1.5f, h, bark);
            S(p, "Cypress_Canopy", x, h + 2f, z, 16f + r2 * 12f, leaf);
            S(p, "Cypress_Canopy2", x + 5f, h - 1f, z + 3f, 11f, leaf);
            for (int k = 0; k < 6; k++)
            {
                float a = k / 6f * 6.2831f;
                float len = 4f + H(i, k, c.seed) * 5f;
                B(p, "Spanish_Moss", x + Mathf.Cos(a) * 6.5f, h - 1f - len, z + Mathf.Sin(a) * 6.5f, 0.5f, len, 0.5f, moss);
            }
        }

        private static void SkylinePines(Ctx c, Transform p, int i, float x, float z, float r1, float r2)
        {
            Material bark = Wood(c);
            Material pine = LeafDeep(c);
            Material pine2 = LeafA(c);
            for (int k = 0; k < 3; k++)
            {
                float px = x + (H(i, k, 5) - 0.5f) * 40f;
                float pz = z + (H(i, k, 6) - 0.5f) * 40f;
                BuildPine(p, px, pz, 18f + H(i, k, 7) * 20f, bark, k % 2 == 0 ? pine : pine2);
            }
        }

        private static void BuildPine(Transform p, float x, float z, float h, Material bark, Material leaf)
        {
            C(p, "Pine_Trunk", x, 0f, z, 1.1f, h * 0.3f, bark);
            TaperSeg(p, "Pine_Crown", x, h * 0.22f, z, h * 0.46f, 0.6f, h * 0.78f, leaf);
        }

        private static void BuildMountains(Ctx c, Transform p, float R)
        {
            Material rock = MatTex(c, Hex(0x8A8F94), TownSurface.Stone, 2f, 0.02f, 0.15f);
            Material snow = Mat(c, Hex(0xEDE8DC), 0.0f, 0.3f);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * 6.2831f;
                float rr = R + 120f + H(i, 9, c.seed) * 60f;
                float d = 150f + H(i, 10, c.seed) * 120f;
                float h = 110f + H(i, 11, c.seed) * 90f;
                float x = Mathf.Cos(a) * rr;
                float z = Mathf.Sin(a) * rr;
                Taper(p, "Mountain", x, 0f, z, d, 8f, h, 10, rock);
                TaperSeg(p, "Snowcap", x, h * 0.9f, z, d * 0.12f + 6f, 2.0f, h * 0.1f + 0.5f, snow);
            }
        }

        private static void SkylineHills(Ctx c, Transform p, int i, float x, float z, float r1, float r2)
        {
            Material hill = MatTex(c, Hex(0x5E8C4A), TownSurface.Grass, 2f, 0.0f, 0.1f);
            Material roof = RoofBrown(c);
            Material wall = CreamTex(c);
            float d = 110f + r1 * 90f;
            float h = 20f + r2 * 28f;
            Dome(p, "Rolling_Hill", x, z, d, h, hill);
            // hilltop villa
            B(p, "Hill_Villa", x, h * 0.93f, z, 16f, 7f, 11f, wall);
            Gable(p, "Hill_Villa_Roof", x, h * 0.93f + 7f, z, 17f, 11f, 3.2f, roof, 0f);
            Material leaf = LeafA(c);
            Material bark = Wood(c);
            for (int k = 0; k < 4; k++)
            {
                float tx = x + (H(i, k, 21) - 0.5f) * d * 0.6f;
                float tz = z + (H(i, k, 22) - 0.5f) * d * 0.6f;
                C(p, "Hill_Trunk", tx, 0f, tz, 1.0f, 8f, bark);
                S(p, "Hill_Tree", tx, 11f, tz, 8f, leaf);
            }
        }

        private static void SkylineVolcanic(Ctx c, Transform p, int i, float x, float z, float r1, float r2)
        {
            Material rock = MatTex(c, Hex(0x3A3638), TownSurface.Stone, 2f, 0.3f, 0.35f);
            Material rock2 = MatTex(c, Hex(0x4E4847), TownSurface.Stone, 2f, 0.2f, 0.3f);
            Material lava = Lava(c);
            for (int k = 0; k < 4; k++)
            {
                float h = 14f + H(i, k, 31) * 40f;
                float w = 6f + H(i, k, 32) * 10f;
                float px = x + (H(i, k, 33) - 0.5f) * 50f;
                float pz = z + (H(i, k, 34) - 0.5f) * 50f;
                Taper(p, "Basalt_Spike", px, 0f, pz, w, 1f, h, 5, k % 2 == 0 ? rock : rock2);
            }
            C(p, "Lava_Crack", x, 0.02f, z, 8f + r1 * 8f, 0.12f, lava);
        }

        private static void BuildGreatVolcano(Ctx c, Transform p, float R)
        {
            Material rock = MatTex(c, Hex(0x4E4847), TownSurface.Stone, 2f, 0.2f, 0.3f);
            Material lava = Lava(c);
            float x = 0f;
            float z = R + 170f;
            Taper(p, "Caldera_Volcano", x, 0f, z, 380f, 60f, 210f, 14, rock);
            C(p, "Volcano_Crater_Lava", x, 207f, z, 56f, 4f, lava);
            for (int i = 0; i < 5; i++)
                C(p, "Lava_Flow_Band", x, 40f + i * 32f, z, 330f - i * 56f + 2f, 1.6f, lava);
            Material ash = Mat(c, Hex(0xA8A29E), 0f, 0.1f);
            for (int i = 0; i < 6; i++)
                S(p, "Ash_Plume", x + (i - 2.5f) * 8f, 240f + i * 26f, z, 40f + i * 14f, ash);
        }

        private static void SkylineTowers(Ctx c, Transform p, int i, float x, float z, float yaw, float r1, float r2)
        {
            Material stone = MatTex(c, Hex(0xCFC4B0), TownSurface.Concrete, 2f, 0.2f, 0.4f);
            Material glass = Mat(c, Hex(0x465A6C), 0.25f, 0.55f);
            Material glass2 = Mat(c, Hex(0x5E7689), 0.22f, 0.50f);
            Material band = Glass(c); // uniform dark glass bands (no random lit / multi-colour glow)
            Material m = r1 < 0.33f ? stone : (r1 < 0.66f ? glass : glass2);
            float w = 22f + r2 * 22f;
            float d = 20f + H(i, 9, c.seed) * 18f;
            float h = 90f + H(i, 8, c.seed) * 150f;
            Transform g = Group(c, "Tower_" + i, x, z, yaw);
            g.SetParent(p, false);
            B(g, "Tower_Base", 0f, 0f, 0f, w + 4f, h * 0.55f, d + 4f, m);
            B(g, "Tower_Upper", 0f, h * 0.55f, 0f, w, h * 0.35f, d, m);
            B(g, "Tower_Crown", 0f, h * 0.90f, 0f, w * 0.65f, h * 0.10f, d * 0.65f, m);
            C(g, "Tower_Antenna", 0f, h, 0f, 0.8f, 18f, SteelPlain(c));
            for (int k = 0; k < 6; k++)
            {
                float y = 8f + k * (h * 0.85f / 6f);
                B(g, "Tower_WinBand", 0f, y, -(d + 4f) * 0.5f - 0.05f, w * 0.8f, 2.4f, 0.1f, band);
            }
        }

        // ------------------------------------------------------------------ per-district landmarks

        private static void BuildDistrictLandmarks(Ctx c)
        {
            int count = c.layout.districts.Count;
            for (int i = 0; i < count; i++)
            {
                DistrictZoneSpec d = c.layout.districts[i];
                float rad = LandmarkRadius(c.theme, i);
                Vector2 pos = FindSpot(c, d.centerX, d.centerZ, rad, 100 + i);
                // face toward the district center so the front reads from the hub
                float yaw = Mathf.Atan2(d.centerX - pos.x, d.centerZ - pos.y) * Mathf.Rad2Deg;
                Transform g = Group(c, "Landmark_" + d.id, pos.x, pos.y, yaw);
                switch (c.theme)
                {
                    case Theme.RedMesa: LandmarkMesa(c, g, i); break;
                    case Theme.Millport: LandmarkMillport(c, g, i); break;
                    case Theme.StJude: LandmarkBayou(c, g, i); break;
                    case Theme.Timberline: LandmarkTimber(c, g, i); break;
                    case Theme.CedarCrest: LandmarkCedar(c, g, i); break;
                    case Theme.Caldera: LandmarkCaldera(c, g, i); break;
                    case Theme.NewYork: LandmarkNewYork(c, g, i); break;
                }
                ApplyDistrictLod(c.theme, i, g);
            }
        }

        private static float LandmarkRadius(Theme t, int i)
        {
            return 9f;
        }

        // --- Red Mesa: adobe + desert (sand / stone / brick + coral accent)
        private static void LandmarkMesa(Ctx c, Transform g, int i)
        {
            Material adobe = SandTex(c);
            Material adobeD = Stone(c);
            Material wood = Wood(c);
            Material accent = AccentCoral(c);
            Material glass = Glass(c);
            Material trim = Trim(c);
            Material warm = Warm(c);
            switch (i % 5)
            {
                case 0: // adobe mission church with twin bell towers
                    B(g, "Mission_Nave", 0f, 0f, 0f, 12f, 9f, 16f, adobe, true);
                    B(g, "Mission_TowerL", -5.5f, 0f, -7f, 4f, 15f, 4f, adobe, true);
                    B(g, "Mission_TowerR", 5.5f, 0f, -7f, 4f, 15f, 4f, adobe, true);
                    B(g, "Mission_BellL", -5.5f, 15f, -7f, 3f, 2.4f, 3f, adobeD);
                    B(g, "Mission_BellR", 5.5f, 15f, -7f, 3f, 2.4f, 3f, adobeD);
                    Arch(g, "Mission_BellArchL", -5.5f, 15.35f, -8.56f, 1.5f, 1.9f, 0.14f, adobeD);
                    Arch(g, "Mission_BellArchR", 5.5f, 15.35f, -8.56f, 1.5f, 1.9f, 0.14f, adobeD);
                    B(g, "Mission_CrossV", 0f, 9f, -7.6f, 0.5f, 3.5f, 0.5f, wood);
                    B(g, "Mission_CrossH", 0f, 11f, -7.6f, 2f, 0.5f, 0.5f, wood);
                    Arch(g, "Mission_Door", 0f, 0f, -8.02f, 3.2f, 4.6f, 0.18f, wood);
                    Label(g, "MISSION SAN MESA", new Vector3(0f, 7.4f, -8.3f), 0.2f, new Color(0.96f, 0.92f, 0.84f), 180f);
                    break;
                case 1: // desert water tower
                    for (int k = 0; k < 4; k++)
                        B(g, "Tower_Leg", (k % 2 == 0 ? -2.2f : 2.2f), 0f, (k < 2 ? -2.2f : 2.2f), 0.5f, 14f, 0.5f, wood, true);
                    C(g, "Tank", 0f, 14f, 0f, 8f, 6f, adobeD, true);
                    TaperSeg(g, "Tank_Cap", 0f, 20f, 0f, 8.6f, 1.2f, 1.8f, wood);
                    B(g, "Tank_Brace", 0f, 8f, 0f, 5.2f, 0.3f, 0.3f, wood);
                    Label(g, "RED MESA", new Vector3(0f, 16.8f, -4.2f), 0.45f, new Color(1f, 0.94f, 0.84f), 180f);
                    break;
                case 2: // saloon with false front + giant saguaro
                    B(g, "Saloon_Body", 0f, 0f, 0f, 12f, 6f, 9f, wood, true);
                    B(g, "Saloon_FalseFront", 0f, 0f, -4.6f, 12.4f, 10f, 0.8f, wood);
                    B(g, "Saloon_Porch", 0f, 3.2f, -6.3f, 12.4f, 0.3f, 3.2f, adobeD);
                    Arch(g, "Saloon_Door", 0f, 0f, -5.06f, 2.4f, 3.2f, 0.16f, adobeD);
                    Windows(g, -3.6f, 1.6f, -5.0f, 3f, 2.4f, 1, 2, glass, trim, -1f);
                    Windows(g, 3.6f, 1.6f, -5.0f, 3f, 2.4f, 1, 2, glass, trim, -1f);
                    B(g, "Saloon_SignBoard", 0f, 7.4f, -5.08f, 6.4f, 0.9f, 0.16f, accent);
                    Label(g, "SALOON", new Vector3(0f, 8.2f, -5.22f), 0.5f, new Color(0.96f, 0.92f, 0.84f), 180f);
                    BuildSaguaro(c, g, 9f, 0f, 11f);
                    break;
                case 3: // windmill water pump
                    C(g, "Mill_Mast", 0f, 0f, 0f, 0.8f, 13f, wood, true);
                    for (int k = 0; k < 8; k++)
                        BR(g, "Mill_Blade", 0f, 14.9f, -0.6f, 0.5f, 5f, 0.1f, accent, new Vector3(0f, 0f, k * 45f));
                    C(g, "Mill_Hub", 0f, 12.2f, -0.3f, 0.9f, 0.5f, wood);
                    B(g, "Mill_Tail", 0f, 12.6f, 2.4f, 0.1f, 1.8f, 4f, accent);
                    C(g, "Mill_Trough", 3f, 0f, 0f, 4f, 0.8f, adobeD);
                    break;
                default: // trading-post silo + radio mast
                    B(g, "Post_Body", 0f, 0f, 0f, 14f, 6f, 9f, adobe, true);
                    B(g, "Post_Parapet", 0f, 6f, 0f, 14.6f, 0.8f, 9.6f, adobeD);
                    C(g, "Post_Silo", -8f, 0f, 3f, 5f, 12f, adobeD, true);
                    TaperSeg(g, "Post_Radio_Mast", 5f, 6.8f, 2f, 1.0f, 0.18f, 22f, accent);
                    S(g, "Post_Beacon", 5f, 28.9f, 2f, 0.7f, warm);
                    Label(g, "TRADING POST", new Vector3(0f, 5f, -4.7f), 0.35f, new Color(1f, 0.94f, 0.84f), 180f);
                    break;
            }
        }

        private static void BuildSaguaro(Ctx c, Transform g, float x, float baseY, float z)
        {
            Material cac = MatTex(c, Hex(0x5E7355), TownSurface.Grass, 2f, 0.0f, 0.2f);
            C(g, "Saguaro_Trunk", x, baseY, z, 1.3f, 8f, cac);
            C(g, "Saguaro_ArmL_Out", x - 1.6f, baseY + 3f, z, 0.9f, 0.9f, cac);
            C(g, "Saguaro_ArmL_Up", x - 2.0f, baseY + 3f, z, 0.9f, 3.4f, cac);
            C(g, "Saguaro_ArmR_Out", x + 1.6f, baseY + 4.5f, z, 0.9f, 0.9f, cac);
            C(g, "Saguaro_ArmR_Up", x + 2.0f, baseY + 4.5f, z, 0.9f, 2.6f, cac);
        }

        // --- Millport: harbor + brick (brick / stone / slate + coral bands, warm lamp)
        private static void LandmarkMillport(Ctx c, Transform g, int i)
        {
            Material brick = Brick(c);
            Material white = Stone(c);
            Material red = AccentCoral(c);
            Material steel = Steel(c);
            Material rust = Mat(c, Hex(0x8A5A3F), 0.4f, 0.4f);
            Material warm = Warm(c);
            switch (i % 5)
            {
                case 0: // lighthouse
                    TaperSeg(g, "Lighthouse_Shaft", 0f, 0f, 0f, 7f, 4.2f, 26f, white);
                    C(g, "Lighthouse_Band1", 0f, 7f, 0f, 6.15f, 3.5f, red);
                    C(g, "Lighthouse_Band2", 0f, 16f, 0f, 5.30f, 3.5f, red);
                    C(g, "Lighthouse_Gallery", 0f, 26f, 0f, 6f, 0.5f, steel);
                    C(g, "Lighthouse_Lamp", 0f, 26.5f, 0f, 3f, 3f, warm);
                    TaperSeg(g, "Lighthouse_Roof", 0f, 29.5f, 0f, 3.8f, 0.5f, 1.6f, red);
                    B(g, "Lighthouse_Keeper", 6f, 0f, 0f, 6f, 4f, 5f, brick, true);
                    break;
                case 1: // brick clock tower
                    B(g, "Clock_Shaft", 0f, 0f, 0f, 7f, 24f, 7f, brick, true);
                    B(g, "Clock_Cornice", 0f, 24f, 0f, 8f, 1.2f, 8f, white);
                    B(g, "Clock_Belfry", 0f, 25.2f, 0f, 5.5f, 4f, 5.5f, brick);
                    Gable(g, "Clock_Roof", 0f, 29.2f, 0f, 6.5f, 6.5f, 4f, RoofCharcoal(c), 0f);
                    MeshPart(g, "Clock_Face_Z", TownMeshKit.SmoothCylinder(20), white,
                        new Vector3(0f, 17f, -3.6f), new Vector3(4.4f, 0.2f, 4.4f), new Vector3(90f, 0f, 0f));
                    B(g, "Clock_Hand", 0f, 17f, -3.75f, 0.2f, 1.7f, 0.1f, steel);
                    break;
                case 2: // gantry crane
                    BuildPortCrane(c, g, rust, steel, 0f, 0f, 0.9f);
                    break;
                case 3: // fish market with anchor sign
                    B(g, "Market_Hall", 0f, 0f, 0f, 16f, 6f, 10f, brick, true);
                    Gable(g, "Market_Roof", 0f, 6f, 0f, 16f, 10f, 3f, steel, 90f);
                    C(g, "Anchor_Post", 0f, 6f, -5.4f, 0.4f, 6f, steel);
                    B(g, "Anchor_Bar", 0f, 10.5f, -5.4f, 3f, 0.4f, 0.4f, rust);
                    B(g, "Anchor_Shank", 0f, 8f, -5.4f, 0.4f, 3.5f, 0.4f, rust);
                    Label(g, "FISH MARKET", new Vector3(0f, 4.4f, -5.2f), 0.3f, new Color(0.96f, 0.92f, 0.84f), 180f);
                    break;
                default: // cannery stack
                    B(g, "Cannery_Hall", 0f, 0f, 0f, 18f, 9f, 11f, brick, true);
                    TaperSeg(g, "Cannery_Stack", 6f, 9f, 2f, 3.4f, 2.4f, 24f, brick);
                    C(g, "Cannery_Stack_Cap", 6f, 33f, 2f, 3.2f, 1.4f, white);
                    B(g, "Cannery_Roof", 0f, 9f, 0f, 18.6f, 0.5f, 11.6f, steel);
                    Label(g, "MILLPORT CANNERY", new Vector3(0f, 7f, -5.7f), 0.28f, new Color(0.96f, 0.92f, 0.84f), 180f);
                    break;
            }
        }

        // --- St. Jude Parish: bayou (cream / wood / charcoal roof + oldtown green)
        private static void LandmarkBayou(Ctx c, Transform g, int i)
        {
            Material wood = Wood(c);
            Material woodL = WoodL(c);
            Material white = CreamTex(c);
            Material tin = RoofCharcoal(c);
            Material moss = Mat(c, Hex(0x7C8C5E), 0.0f, 0.1f);
            Material leaf = LeafDeep(c);
            Material glass = Glass(c);
            Material trim = Trim(c);
            switch (i % 5)
            {
                case 0: // church with tall steeple
                    B(g, "Church_Nave", 0f, 0f, 0f, 10f, 8f, 15f, white, true);
                    Gable(g, "Church_Roof", 0f, 8f, 0f, 10f, 15f, 3.5f, tin, 0f);
                    B(g, "Steeple_Base", 0f, 0f, -6f, 5f, 12f, 5f, white, true);
                    TaperSeg(g, "Steeple_Spire", 0f, 12f, -6f, 4f, 0.4f, 14f, tin);
                    B(g, "Steeple_Cross_V", 0f, 26f, -6f, 0.3f, 2.4f, 0.3f, trim);
                    B(g, "Steeple_Cross_H", 0f, 27.4f, -6f, 1.4f, 0.3f, 0.3f, trim);
                    Windows(g, 0f, 2.5f, -7.55f, 3f, 4f, 1, 2, glass, trim, -1f);
                    Label(g, "ST. JUDE PARISH", new Vector3(0f, 9f, -7.7f), 0.22f, new Color(0.96f, 0.92f, 0.84f), 180f);
                    break;
                case 1: // wooden stilt house cluster
                    for (int k = 0; k < 3; k++)
                    {
                        float x = (k - 1) * 9.5f;
                        float z = (k % 2) * 3f;
                        for (int s = 0; s < 4; s++)
                            B(g, "Stilt", x + (s % 2 == 0 ? -3f : 3f), 0f, z + (s < 2 ? -2.5f : 2.5f), 0.5f, 3.4f, 0.5f, wood, true);
                        B(g, "Stilt_House_Floor", x, 3.4f, z, 7.6f, 0.4f, 6.4f, wood);
                        B(g, "Stilt_House", x, 3.8f, z, 6.4f, 3.6f, 5.2f, k == 1 ? woodL : wood, true);
                        Gable(g, "Stilt_Roof", x, 7.4f, z, 6.8f, 5.6f, 2.2f, tin, 90f);
                        B(g, "Stilt_Porch", x, 3.4f, z - 4.2f, 6.4f, 0.3f, 2f, woodL);
                        B(g, "Stilt_Stairs", x + 2f, 0f, z - 6.2f, 1.4f, 3.4f, 0.6f, woodL);
                        Windows(g, x, 4.4f, z - 2.65f, 4f, 1.6f, 1, 2, glass, trim, -1f);
                    }
                    break;
                case 2: // paddle steamer on a bayou pool
                    C(g, "Pool", 0f, -0.02f, 0f, 24f, 0.1f, Water(c));
                    B(g, "Steamer_Hull", 0f, 0.1f, 0f, 6f, 1.6f, 15f, white, true);
                    B(g, "Steamer_Deck", 0f, 1.7f, 0f, 5f, 2.6f, 11f, woodL);
                    B(g, "Steamer_Pilot", 0f, 4.3f, -1f, 3.4f, 2f, 4f, white);
                    C(g, "Steamer_StackL", -1.4f, 4.3f, 3.5f, 0.9f, 5f, DarkMat(c));
                    C(g, "Steamer_StackR", 1.4f, 4.3f, 3.5f, 0.9f, 5f, DarkMat(c));
                    MeshPart(g, "Steamer_PaddleWheel", TownMeshKit.SmoothCylinder(20), AccentCoral(c),
                        new Vector3(0f, 2.7f, 8.4f), new Vector3(5.2f, 5.6f, 5.2f), new Vector3(0f, 0f, 90f));
                    break;
                case 3: // great mossy live oak (two-level tree LOD: full -> low trunk + one sphere crown proxy -> culled)
                    GameObject oakTrunk = C(g, "Oak_Trunk", 0f, 0f, 0f, 3.6f, 9f, Wood(c), true);
                    S(g, "Oak_Canopy", 0f, 12f, 0f, 22f, leaf);
                    S(g, "Oak_CanopyL", -8f, 10f, 2f, 14f, leaf);
                    S(g, "Oak_CanopyR", 8f, 10.5f, -2f, 14f, LeafA(c));
                    for (int k = 0; k < 10; k++)
                    {
                        float a = k / 10f * 6.2831f;
                        float len = 4f + H(k, i, c.seed) * 5f;
                        B(g, "Spanish_Moss", Mathf.Cos(a) * 9f, 11f - len, Mathf.Sin(a) * 9f, 0.6f, len, 0.6f, moss);
                    }
                    AddTreeLod(g, oakTrunk,
                        new[] { new Vector4(0f, 12f, 0f, 22f), new Vector4(-8f, 10f, 2f, 14f), new Vector4(8f, 10.5f, -2f, 14f) },
                        Wood(c), leaf);
                    break;
                default: // crawfish shack + crawfish sign (lit muted coral, not neon)
                    B(g, "Shack", 0f, 0f, 0f, 9f, 4.5f, 7f, woodL, true);
                    Gable(g, "Shack_Roof", 0f, 4.5f, 0f, 9.4f, 7f, 2f, tin, 90f);
                    C(g, "Sign_Pole", 6f, 0f, 0f, 0.4f, 9f, wood);
                    Material cray = AccentCoral(c);
                    B(g, "Crawfish_Body", 6f, 9f, 0f, 1.6f, 1.2f, 3.4f, cray);
                    B(g, "Crawfish_ClawL", 5f, 9.4f, -2f, 0.6f, 0.6f, 1.6f, cray);
                    B(g, "Crawfish_ClawR", 7f, 9.4f, -2f, 0.6f, 0.6f, 1.6f, cray);
                    Label(g, "CRAWFISH", new Vector3(0f, 3.3f, -3.6f), 0.28f, new Color(0.96f, 0.92f, 0.84f), 180f);
                    break;
            }
        }

        // --- Timberline: lumber (cream / wood / charcoal roof / sage accent)
        private static void LandmarkTimber(Ctx c, Transform g, int i)
        {
            Material log = Wood(c);
            Material logL = WoodL(c);
            Material bark = MatTex(c, Hex(0x4A3524), TownSurface.Dirt, 1.5f, 0.02f, 0.18f);
            Material roof = RoofCharcoal(c);
            Material tin = Steel(c);
            Material pine = LeafDeep(c);
            Material pine2 = LeafA(c);
            Material glass = Glass(c);
            Material trim = Trim(c);
            switch (i % 5)
            {
                case 0: // great log lodge
                    for (int k = 0; k < 7; k++)
                        B(g, "Lodge_LogCourse", 0f, k * 1.1f, 0f, 16f, 1.0f, 10f, k % 2 == 0 ? log : logL, k == 0);
                    Gable(g, "Lodge_Roof", 0f, 7.7f, 0f, 16.8f, 10f, 4.5f, roof, 90f);
                    B(g, "Lodge_Chimney", 6f, 0f, 1f, 2.4f, 12f, 2.4f, Stone(c));
                    Windows(g, 0f, 2f, -5.1f, 10f, 3f, 1, 4, glass, trim, -1f);
                    Label(g, "TIMBERLINE LODGE", new Vector3(0f, 6.6f, -5.3f), 0.25f, new Color(1f, 0.94f, 0.84f), 180f);
                    break;
                case 1: // sawmill with log pile + saw blade
                    B(g, "Mill_Shed", 0f, 0f, 0f, 16f, 7f, 10f, tin, true);
                    Gable(g, "Mill_Roof", 0f, 7f, 0f, 16.6f, 10f, 2.4f, roof, 90f);
                    C(g, "Mill_Stack", 6f, 7f, 2f, 1.6f, 9f, Mat(c, Hex(0x5B5F63), 0.45f, 0.38f));
                    MeshPart(g, "Saw_Blade", TownMeshKit.SmoothCylinder(20), SteelPlain(c),
                        new Vector3(-10f, 3.2f, 0f), new Vector3(5f, 0.25f, 5f), new Vector3(90f, 0f, 0f));
                    B(g, "Saw_Stand", -10f, 0f, 0f, 1f, 0.8f, 0.6f, bark);
                    for (int r = 0; r < 3; r++)
                    {
                        for (int k = 0; k < 4 - r; k++)
                        {
                            MeshPart(g, "Log", TownMeshKit.SmoothCylinder(12), logL,
                                new Vector3(-9f, 0.55f + r * 1.0f, 6f + k * 1.15f + r * 0.55f),
                                new Vector3(1.1f, 7f, 1.1f), new Vector3(0f, 0f, 90f));
                        }
                    }
                    Label(g, "SAWMILL", new Vector3(0f, 5.4f, -5.2f), 0.4f, new Color(1f, 0.94f, 0.84f), 180f);
                    break;
                case 2: // fire lookout tower
                    for (int k = 0; k < 4; k++)
                    {
                        float x = (k % 2 == 0 ? -2.2f : 2.2f);
                        float z = (k < 2 ? -2.2f : 2.2f);
                        B(g, "Lookout_Leg", x, 0f, z, 0.5f, 18f, 0.5f, log, true);
                    }
                    for (int k = 0; k < 3; k++)
                        B(g, "Lookout_Brace", 0f, 4f + k * 5f, 0f, 5f, 0.25f, 0.25f, logL);
                    B(g, "Lookout_Cab", 0f, 18f, 0f, 6.4f, 3.2f, 6.4f, logL);
                    Gable(g, "Lookout_Roof", 0f, 21.2f, 0f, 7.6f, 7.6f, 2.2f, roof, 0f);
                    B(g, "Lookout_Rail", 0f, 17.6f, 0f, 7.4f, 0.4f, 7.4f, log);
                    Windows(g, 0f, 18.4f, -3.25f, 5f, 1.6f, 1, 3, glass, trim, -1f);
                    break;
                case 3: // giant axe in a stump monument
                    C(g, "Stump", 0f, 0f, 0f, 7f, 3f, bark, true);
                    C(g, "Stump_Rings", 0f, 3f, 0f, 6.4f, 0.1f, logL);
                    B(g, "Axe_Handle", 0f, 3f, 0f, 0.7f, 13f, 0.7f, log);
                    B(g, "Axe_Head", 1.8f, 12f, 0f, 3.8f, 2.6f, 0.5f, SteelPlain(c));
                    Label(g, "LUMBER CAPITAL", new Vector3(0f, 6f, -4f), 0.22f, new Color(1f, 0.94f, 0.84f), 180f);
                    break;
                default: // log arch + tall pine grove
                    B(g, "Arch_PostL", -5f, 0f, 0f, 1.6f, 9f, 1.6f, log, true);
                    B(g, "Arch_PostR", 5f, 0f, 0f, 1.6f, 9f, 1.6f, log, true);
                    B(g, "Arch_Beam", 0f, 9f, 0f, 13f, 1.6f, 1.8f, logL);
                    for (int k = 0; k < 5; k++)
                        BuildPine(g, -6f + k * 3f, 7f + (k % 2) * 3f, 16f + k * 2f, bark, k % 2 == 0 ? pine : pine2);
                    Label(g, "TIMBERLINE", new Vector3(0f, 10.2f, -1.1f), 0.5f, new Color(1f, 0.94f, 0.84f), 180f);
                    break;
            }
        }

        // --- Cedar Crest: wealthy hills (cream / stone / brown roof / brass + oldtown green)
        private static void LandmarkCedar(Ctx c, Transform g, int i)
        {
            Material cream = CreamTex(c);
            Material marble = Stone(c);
            Material tile = RoofBrown(c);
            Material gold = Mat(c, Hex(0xA98F52), 0.75f, 0.75f);
            Material water = FountainWater(c);
            Material hedge = LeafDeep(c);
            Material sand = SandTex(c);
            Material turf = MatTex(c, Hex(0x5E8C4A), TownSurface.Grass, 2f, 0.0f, 0.15f);
            Material glass = Glass(c);
            Material trim = Trim(c);
            Material warm = Warm(c);
            switch (i % 5)
            {
                case 0: // country club with columns
                    B(g, "Club_Hall", 0f, 0f, 0f, 18f, 8f, 11f, cream, true);
                    Gable(g, "Club_Roof", 0f, 8f, 0f, 18.6f, 11f, 3f, tile, 90f);
                    for (int k = 0; k < 6; k++)
                        C(g, "Club_Column", -7.5f + k * 3f, 0f, -6.4f, 0.9f, 8f, marble);
                    B(g, "Club_Pediment", 0f, 8f, -6.4f, 17f, 0.8f, 2.4f, marble);
                    Windows(g, 0f, 2.5f, -5.55f, 14f, 3.5f, 1, 5, glass, trim, -1f);
                    Label(g, "CEDAR CREST COUNTRY CLUB", new Vector3(0f, 9.4f, -6.9f), 0.2f, new Color(0.86f, 0.80f, 0.64f), 180f);
                    break;
                case 1: // tiered fountain
                    C(g, "Fountain_Basin", 0f, 0f, 0f, 16f, 1.2f, marble, true);
                    C(g, "Fountain_Water", 0f, 1.0f, 0f, 14.6f, 0.2f, water);
                    C(g, "Fountain_Tier1", 0f, 1.2f, 0f, 7f, 2.2f, marble);
                    C(g, "Fountain_Tier1w", 0f, 3.2f, 0f, 6.2f, 0.2f, water);
                    C(g, "Fountain_Tier2", 0f, 3.4f, 0f, 3.2f, 2.4f, marble);
                    S(g, "Fountain_Orb", 0f, 6.8f, 0f, 2.4f, gold);
                    C(g, "Fountain_Jet", 0f, 7.9f, 0f, 0.4f, 4f, warm);
                    break;
                case 2: // grand villa with dark roof
                    B(g, "Villa_Main", 0f, 0f, 0f, 18f, 7f, 10f, cream, true);
                    B(g, "Villa_Wing", -11f, 0f, 2f, 7f, 5.5f, 9f, cream, true);
                    Gable(g, "Villa_Roof", 0f, 7f, 0f, 18.6f, 10f, 3.4f, tile, 90f);
                    Gable(g, "Villa_WingRoof", -11f, 5.5f, 2f, 7.6f, 9f, 2.6f, tile, 90f);
                    B(g, "Villa_Tower", 7f, 0f, -3f, 5f, 12f, 5f, cream);
                    TaperSeg(g, "Villa_TowerCap", 7f, 12f, -3f, 6f, 0.4f, 4f, tile);
                    Windows(g, 0f, 1.8f, -5.05f, 14f, 4f, 1, 5, glass, trim, -1f);
                    for (int k = 0; k < 6; k++)
                        S(g, "Villa_Hedge", -8f + k * 3.2f, 0.9f, -8.5f, 2.2f, hedge);
                    break;
                case 3: // golf green with flag, bunker, cart
                    C(g, "Green", 0f, 0f, 0f, 22f, 0.12f, turf);
                    C(g, "Bunker", 7f, 0.12f, 3f, 7f, 0.05f, sand);
                    C(g, "Flag_Pole", -2f, 0.12f, 1f, 0.15f, 6f, Trim(c));
                    B(g, "Flag", -1.3f, 5.2f, 1f, 1.4f, 0.9f, 0.05f, AccentCoral(c));
                    C(g, "Hole", -2f, 0.125f, 1f, 0.5f, 0.02f, DarkMat(c));
                    B(g, "Cart_Body", -6f, 0.4f, -5f, 2.6f, 1f, 1.4f, Trim(c));
                    B(g, "Cart_Roof", -6f, 2.4f, -5f, 2.8f, 0.12f, 1.5f, Trim(c));
                    B(g, "Cart_Post", -7.2f, 1.4f, -5.6f, 0.1f, 1f, 0.1f, Trim(c));
                    B(g, "Cart_Post", -4.8f, 1.4f, -5.6f, 0.1f, 1f, 0.1f, Trim(c));
                    break;
                default: // gazebo + clock + gold gates
                    C(g, "Gazebo_Floor", 0f, 0f, 0f, 10f, 0.6f, marble, true);
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k / 8f * 6.2831f;
                        C(g, "Gazebo_Post", Mathf.Cos(a) * 4.4f, 0.6f, Mathf.Sin(a) * 4.4f, 0.35f, 4.6f, cream);
                    }
                    TaperSeg(g, "Gazebo_Roof", 0f, 5.2f, 0f, 11f, 0.8f, 3f, tile);
                    S(g, "Gazebo_Finial", 0f, 8.6f, 0f, 0.8f, gold);
                    B(g, "Gate_PillarL", -7f, 0f, -9f, 1.6f, 5f, 1.6f, marble, true);
                    B(g, "Gate_PillarR", 7f, 0f, -9f, 1.6f, 5f, 1.6f, marble, true);
                    S(g, "Gate_OrbL", -7f, 5.5f, -9f, 1.4f, gold);
                    S(g, "Gate_OrbR", 7f, 5.5f, -9f, 1.4f, gold);
                    break;
            }
        }

        /// <summary>High-poly cooling tower: two smooth tapered shell segments (flare in -> flare out), rim and
        /// three soft steam puffs. Reused by the district landmark and the Caldera signature plant.</summary>
        private static void CoolingTower(Transform g, string name, float x, float z, float baseD, float waistD, float topD, float h, Material shell, Material rim, Material steam)
        {
            float h1 = h * 0.42f;
            float h2 = h * 0.58f;
            TaperSeg(g, name + "_Base", x, 0f, z, baseD, waistD, h1, shell);
            TaperSeg(g, name + "_Upper", x, h1, z, waistD, topD, h2, shell);
            C(g, name + "_Rim", x, h - 0.35f, z, topD * 1.05f, 0.42f, rim);
            for (int s = 0; s < 3; s++)
                S(g, name + "_Steam", x + (s - 1) * 0.45f, h + 1.6f + s * 2.0f, z, topD * 0.36f + s * 1.4f, steam);
        }

        // --- Caldera: volcanic (stone / brick / steel + steady muted lava glow)
        private static void LandmarkCaldera(Ctx c, Transform g, int i)
        {
            Material rock = MatTex(c, Hex(0x3A3638), TownSurface.Stone, 2f, 0.3f, 0.35f);
            Material rock2 = MatTex(c, Hex(0x4E4847), TownSurface.Stone, 2f, 0.2f, 0.3f);
            Material lava = Lava(c);
            Material steam = Mat(c, Hex(0xC9C9CC), 0f, 0.1f);
            Material steel = Steel(c);
            Material glass = Glass(c);
            Material trim = Trim(c);
            switch (i % 5)
            {
                case 0: // geothermal vent field
                    for (int k = 0; k < 5; k++)
                    {
                        float x = (k - 2) * 4.6f;
                        float z = (k % 2) * 3.4f;
                        TaperSeg(g, "Vent_Cone", x, 0f, z, 3.4f, 1.2f, 2.2f, rock2);
                        for (int s = 0; s < 4; s++)
                            S(g, "Vent_Steam", x, 3.2f + s * 2.4f, z, 1.6f + s * 0.9f, steam);
                        C(g, "Vent_Glow", x, 2.1f, z, 1f, 0.15f, lava);
                    }
                    break;
                case 1: // obsidian spire
                    Material obs = Mat(c, Hex(0x2A2C33), 0.85f, 0.90f);
                    TaperSeg(g, "Obsidian_Spire", 0f, 0f, 0f, 8f, 0.6f, 30f, obs);
                    for (int k = 0; k < 4; k++)
                        TaperSeg(g, "Obsidian_Shard", -5f + k * 3.4f, 0f, 3f, 3f, 0.3f, 9f + k * 2f, obs);
                    C(g, "Spire_Glow", 0f, 0.05f, 0f, 11f, 0.1f, lava);
                    break;
                case 2: // lava pool + lavafall
                    C(g, "Lava_Pool", 0f, 0f, 0f, 16f, 0.5f, lava);
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k / 8f * 6.2831f;
                        B(g, "Lava_Rim", Mathf.Cos(a) * 8.6f, 0f, Mathf.Sin(a) * 8.6f, 3.4f, 1.8f + H(k, i, c.seed) * 1.6f, 3.4f, rock2, true);
                    }
                    B(g, "Lavafall_Cliff", 0f, 0f, 9f, 14f, 10f, 3f, rock, true);
                    B(g, "Lavafall", 0f, 0.5f, 7.4f, 3f, 9.4f, 0.3f, lava);
                    break;
                case 3: // geothermal power plant with cooling towers
                    for (int k = 0; k < 2; k++)
                        CoolingTower(g, "Cooling_Tower", -5f + k * 11f, 0f, 10f, 7.2f, 8.4f, 15f, Mat(c, Hex(0x8E8A82), 0.05f, 0.25f), steel, steam);
                    B(g, "Plant_Hall", 0f, 0f, 9f, 20f, 6f, 7f, steel, true);
                    MeshPart(g, "Plant_Pipe", TownMeshKit.SmoothCylinder(16), Mat(c, Hex(0x8A5A3F), 0.4f, 0.4f),
                        new Vector3(0f, 6.45f, 9f), new Vector3(0.9f, 18f, 0.9f), new Vector3(0f, 0f, 90f));
                    Windows(g, 0f, 2f, 5.4f, 14f, 2.4f, 1, 5, glass, trim, 1f);
                    Label(g, "CALDERA GEOTHERMAL", new Vector3(0f, 5f, 5.3f), 0.2f, new Color(1f, 0.92f, 0.82f), 0f);
                    break;
                default: // observatory dome
                    B(g, "Obs_Base", 0f, 0f, 0f, 12f, 6f, 12f, rock2, true);
                    S(g, "Obs_Dome", 0f, 6f, 0f, 11f, steel);
                    B(g, "Obs_Slit", 0f, 6.4f, -2.8f, 1.2f, 5f, 0.4f, Warm(c));
                    B(g, "Obs_Scope", 0f, 9.4f, -3.6f, 0.8f, 0.8f, 4f, rock);
                    break;
            }
        }

        // --- New York (stone / brick / navy accent; no neon billboards)
        private static void LandmarkNewYork(Ctx c, Transform g, int i)
        {
            Material stone = Stone(c);
            Material deco = MatTex(c, Hex(0xD8D0C0), TownSurface.Concrete, 2f, 0.25f, 0.45f);
            Material glassTower = Mat(c, Hex(0x465A6C), 0.25f, 0.55f);
            Material steel = Steel(c);
            Material brown = Brick(c);
            Material brown2 = BrickAlt(c);
            Material glass = Glass(c);
            Material trim = Trim(c);
            Material warm = Warm(c);
            Material navy = AccentNavy(c);
            Material slate = SlateBlueTex(c);
            Material cream = CreamTex(c);
            switch (i % 5)
            {
                case 0: // art-deco stepped spire
                    B(g, "Deco_Base", 0f, 0f, 0f, 16f, 22f, 16f, deco, true);
                    B(g, "Deco_Step1", 0f, 22f, 0f, 12f, 18f, 12f, deco);
                    B(g, "Deco_Step2", 0f, 40f, 0f, 8f, 16f, 8f, deco);
                    B(g, "Deco_Step3", 0f, 56f, 0f, 5f, 10f, 5f, deco);
                    TaperSeg(g, "Deco_Spire", 0f, 66f, 0f, 3f, 0.3f, 16f, SteelPlain(c));
                    for (int k = 0; k < 6; k++)
                        B(g, "Deco_WinBand", 0f, 4f + k * 3.4f, -8.05f, 11f, 1.8f, 0.1f, glass);
                    S(g, "Deco_Beacon", 0f, 82.4f, 0f, 0.8f, warm);
                    break;
                case 1: // billboard cluster (calm navy / cream / slate panels, no neon)
                    B(g, "Billboard_Podium", 0f, 0f, 0f, 14f, 5f, 8f, brown, true);
                    B(g, "Billboard_Frame", 0f, 5f, -3f, 15f, 11f, 0.6f, DarkMat(c));
                    B(g, "Billboard_PanelA", -4f, 6f, -3.4f, 6f, 4.4f, 0.2f, navy);
                    B(g, "Billboard_PanelB", 4f, 6f, -3.4f, 6f, 4.4f, 0.2f, cream);
                    B(g, "Billboard_PanelC", 0f, 11f, -3.4f, 13f, 4f, 0.2f, slate);
                    B(g, "Billboard_Brace", 0f, 5f, 0f, 1f, 11f, 3f, steel);
                    Label(g, "NEW YORK  NEVER SLEEPS", new Vector3(0f, 13.4f, -3.8f), 0.4f, new Color(0.16f, 0.18f, 0.2f), 180f);
                    break;
                case 2: // subway entrance + steam stack
                    BuildSubwayEntrance(c, g, 0f, 0f, 0f, steel, warm);
                    B(g, "Station_Kiosk", 8f, 0f, 0f, 5f, 3.4f, 4f, brown, true);
                    BuildSteamStack(c, g, -6f, 0f, 3f);
                    BuildSteamStack(c, g, 6f, 0f, 6f);
                    break;
                case 3: // brownstone row with rooftop water tower
                    for (int k = 0; k < 4; k++)
                    {
                        B(g, "Brownstone", -9f + k * 6.2f, 0f, 0f, 6f, 13f + (k % 2) * 2f, 11f, k % 2 == 0 ? brown : brown2, true);
                        B(g, "Brownstone_Cornice", -9f + k * 6.2f, 13f + (k % 2) * 2f, 0f, 6.4f, 0.8f, 11.4f, deco);
                        B(g, "Brownstone_Stoop", -9f + k * 6.2f, 0f, -6.2f, 2.6f, 1.2f, 1.8f, stone);
                        Windows(g, -9f + k * 6.2f, 3f, -5.55f, 4.6f, 9f, 3, 2, glass, trim, -1f);
                    }
                    for (int k = 0; k < 4; k++)
                        B(g, "WaterTower_Leg", -9f + (k % 2) * 2.2f, 15f, -1f + (k / 2) * 2.2f, 0.25f, 3f, 0.25f, steel);
                    C(g, "WaterTower_Tank", -7.9f, 18f, 0f, 3.4f, 3.6f, Wood(c));
                    TaperSeg(g, "WaterTower_Cap", -7.9f, 21.6f, 0f, 3.6f, 0.4f, 1.6f, RoofBrown(c));
                    break;
                default: // supertall glass tower with helipad + antenna
                    B(g, "Super_Base", 0f, 0f, 0f, 16f, 30f, 16f, glassTower, true);
                    B(g, "Super_Mid", 0f, 30f, 0f, 12f, 40f, 12f, glassTower);
                    B(g, "Super_Top", 0f, 70f, 0f, 8f, 24f, 8f, glassTower);
                    B(g, "Super_Helipad", 0f, 94f, 0f, 9f, 0.5f, 9f, DarkMat(c));
                    MeshPart(g, "Super_H", TownMeshKit.SmoothCylinder(20), trim,
                        new Vector3(0f, 94.56f, 0f), new Vector3(5f, 0.05f, 5f), Vector3.zero);
                    for (int k = 0; k < 10; k++)
                        B(g, "Super_WinBand", 0f, 4f + k * 9f, -8.05f, 13f, 1.6f, 0.1f, glass);
                    C(g, "Super_Antenna", 0f, 94.5f, 3.5f, 0.6f, 16f, steel);
                    break;
            }
        }

        private static void BuildSubwayEntrance(Ctx c, Transform g, float x, float baseY, float z, Material steel, Material lampMat)
        {
            Material rail = AccentGreen(c);
            Material dark = DarkMat(c);
            B(g, "Subway_Floor", x, baseY, z, 4f, 0.2f, 4.6f, dark, false);
            B(g, "Subway_RailL", x - 1.9f, baseY, z, 0.2f, 1.1f, 4.6f, rail);
            B(g, "Subway_RailR", x + 1.9f, baseY, z, 0.2f, 1.1f, 4.6f, rail);
            B(g, "Subway_Void", x, baseY + 0.05f, z, 3.4f, 0.1f, 4f, dark);
            C(g, "Subway_PostL", x - 1.9f, baseY, z - 2.2f, 0.2f, 3.4f, rail);
            C(g, "Subway_PostR", x + 1.9f, baseY, z - 2.2f, 0.2f, 3.4f, rail);
            S(g, "Subway_GlobeL", x - 1.9f, baseY + 3.6f, z - 2.2f, 0.7f, lampMat);
            S(g, "Subway_GlobeR", x + 1.9f, baseY + 3.6f, z - 2.2f, 0.7f, lampMat);
            Label(g, "SUBWAY", new Vector3(x, baseY + 4.5f, z - 2.2f), 0.2f, new Color(0.94f, 0.92f, 0.86f), 180f);
        }

        private static void BuildSteamStack(Ctx c, Transform g, float x, float baseY, float z)
        {
            Material stripe = Mat(c, Hex(0x8A5A3F), 0.2f, 0.4f);
            Material steam = Mat(c, Hex(0xD9D5CC), 0f, 0.1f);
            C(g, "Steam_Stack", x, baseY, z, 0.9f, 3.4f, stripe);
            C(g, "Steam_Stack_Stripe", x, baseY + 2.4f, z, 0.95f, 0.5f, Trim(c));
            for (int k = 0; k < 4; k++)
                S(g, "Steam_Puff", x + k * 0.15f, baseY + 4.2f + k * 1.6f, z, 1.2f + k * 0.7f, steam);
        }

        // ------------------------------------------------------------------ signature civic landmarks (2-4 per city)

        private static int SignatureCount(Theme t)
        {
            switch (t)
            {
                case Theme.RedMesa: return 3;
                case Theme.Millport: return 3;
                case Theme.StJude: return 3;
                case Theme.Timberline: return 4;
                case Theme.CedarCrest: return 3;
                case Theme.Caldera: return 3;
                case Theme.NewYork: return 4;
                default: return 2;
            }
        }

        private static float SignatureRadius(Theme t, int i)
        {
            switch (t)
            {
                case Theme.RedMesa: return i == 0 ? 13f : (i == 1 ? 10f : 9f);
                case Theme.Millport: return i == 0 ? 15f : (i == 1 ? 11f : 16f);
                case Theme.StJude: return i == 0 ? 13f : (i == 1 ? 10f : 13f);
                case Theme.Timberline: return i == 0 ? 15f : (i == 1 ? 15f : (i == 2 ? 9f : 12f));
                case Theme.CedarCrest: return i == 0 ? 16f : (i == 1 ? 9f : 12f);
                case Theme.Caldera: return i == 0 ? 17f : (i == 1 ? 15f : 13f);
                case Theme.NewYork: return i == 0 ? 14f : (i == 1 ? 17f : (i == 2 ? 12f : 18f));
                default: return 12f;
            }
        }

        /// <summary>2-4 signature civic landmarks per city anchored on the plaza rim and district hubs.</summary>
        private static void BuildSignatureLandmarks(Ctx c)
        {
            int count = SignatureCount(c.theme);
            int dcount = c.layout.districts.Count;
            for (int i = 0; i < count; i++)
            {
                float rad = SignatureRadius(c.theme, i);
                float ax = 0f, az = 0f;
                if (i > 0 && dcount > 0)
                {
                    int di = i == 1 ? 1 : (i == 2 ? 3 : 0);
                    if (di >= dcount) di = dcount - 1;
                    DistrictZoneSpec d = c.layout.districts[di];
                    ax = d.centerX;
                    az = d.centerZ;
                }
                Vector2 pos = FindSpot(c, ax, az, rad, 300 + i);
                float yaw = Mathf.Atan2(ax - pos.x, az - pos.y) * Mathf.Rad2Deg;
                Transform g = Group(c, "Signature_" + c.theme + "_" + i, pos.x, pos.y, yaw);
                switch (c.theme)
                {
                    case Theme.RedMesa:
                        if (i == 0) SigMesaMission(c, g);
                        else if (i == 1) SigWaterTower(c, g, Hex(0xD8C49E), TownSurface.Stucco, 0x4E3F33, "RED MESA", 15f);
                        else SigMesaMotelSign(c, g);
                        break;
                    case Theme.Millport:
                        if (i == 0) SigMillportFoundry(c, g);
                        else if (i == 1) SigGrainSilo(c, g);
                        else SigMillportDockCrane(c, g);
                        break;
                    case Theme.StJude:
                        if (i == 0) SigStJudeCathedral(c, g);
                        else if (i == 1) SigWaterTower(c, g, Hex(0x7A6048), TownSurface.Wood, 0x3A3D42, "ST. JUDE", 12f);
                        else SigStJudeTownHall(c, g);
                        break;
                    case Theme.Timberline:
                        if (i == 0) SigTimberMill(c, g);
                        else if (i == 1) SigRailDepot(c, g);
                        else if (i == 2) SigWaterTower(c, g, Hex(0x7A6048), TownSurface.Wood, 0x3A3D42, "TIMBERLINE", 16f);
                        else SigTimberChurch(c, g);
                        break;
                    case Theme.CedarCrest:
                        if (i == 0) SigCedarLodge(c, g);
                        else if (i == 1) SigClockTower(c, g);
                        else SigGondolaPylon(c, g);
                        break;
                    case Theme.Caldera:
                        if (i == 0) SigCalderaRefinery(c, g);
                        else if (i == 1) SigCoolingTowers(c, g);
                        else SigSlagHeaps(c, g);
                        break;
                    case Theme.NewYork:
                        if (i == 0) SigBrownstoneRow(c, g);
                        else if (i == 1) SigElevatedRail(c, g);
                        else if (i == 2) SigTheatreMarquee(c, g);
                        else SigBridge(c, g);
                        break;
                    default:
                        if (i == 0) SigStJudeTownHall(c, g);
                        else SigWaterTower(c, g, Hex(0x7A6048), TownSurface.Wood, 0x3A3D42, "TOWN SQUARE", 14f);
                        break;
                }
                AddDetailLod(g.gameObject, DetailLodTransition, SigEssentials(c.theme, i));
            }
        }

        // --- shared: classic elevated smooth-cylinder water tower with tapered roof
        private static void SigWaterTower(Ctx c, Transform g, Color tankCol, TownSurface tankSurf, uint roofHex, string label, float tankTopY)
        {
            Material tank = MatTex(c, tankCol, tankSurf, 2f, 0.04f, 0.25f);
            Material leg = Wood(c);
            Material roof = MatTex(c, Hex(roofHex), TownSurface.Corrugated, 2.5f, 0.35f, 0.35f);
            Material steel = SteelPlain(c);
            float legH = tankTopY - 5.6f;
            for (int k = 0; k < 4; k++)
            {
                float lx = (k % 2 == 0) ? -2.4f : 2.4f;
                float lz = (k < 2) ? -2.4f : 2.4f;
                B(g, "WT_Leg", lx, 0f, lz, 0.45f, legH, 0.45f, leg, true);
            }
            B(g, "WT_BraceA", 0f, legH * 0.42f, 0f, 6.2f, 0.26f, 0.26f, steel);
            B(g, "WT_BraceB", 0f, legH * 0.42f, 0f, 0.26f, 0.26f, 6.2f, steel);
            B(g, "WT_BraceC", 0f, legH * 0.78f, 0f, 5.6f, 0.22f, 0.22f, steel);
            B(g, "WT_BraceD", 0f, legH * 0.78f, 0f, 0.22f, 0.22f, 5.6f, steel);
            C(g, "WT_Tank", 0f, legH, 0f, 7.6f, 5.6f, tank);
            C(g, "WT_TankBandA", 0f, legH + 1.4f, 0f, 7.8f, 0.16f, steel);
            C(g, "WT_TankBandB", 0f, legH + 3.8f, 0f, 7.8f, 0.16f, steel);
            C(g, "WT_ConeBase", 0f, legH + 5.6f, 0f, 8.3f, 0.30f, roof);
            TaperSeg(g, "WT_Cone", 0f, legH + 5.8f, 0f, 8.0f, 0.35f, 1.9f, roof);
            C(g, "WT_Finial", 0f, legH + 7.70f, 0f, 0.22f, 0.7f, steel);
            Label(g, label, new Vector3(0f, legH + 2.6f, -3.9f), 0.34f, new Color(1f, 0.95f, 0.86f), 180f);
        }

        // --- Red Mesa: adobe mission, water tower, muted googie motel sign
        private static void SigMesaMission(Ctx c, Transform g)
        {
            Material adobe = SandTex(c);
            Material adobeD = Stone(c);
            Material stone = Stone(c);
            Material wood = Wood(c);
            Material warm = Warm(c);
            B(g, "Mission_Nave", 0f, 0f, 1.5f, 11.5f, 7.5f, 13f, adobe, true);
            B(g, "Mission_Espadana", 0f, 0f, -5.2f, 7.4f, 11.5f, 1.6f, adobe, false);
            Arch(g, "Mission_BellArchL", -1.6f, 6.6f, -6.02f, 1.5f, 2.4f, 0.26f, adobeD);
            Arch(g, "Mission_BellArchR", 1.6f, 6.6f, -6.02f, 1.5f, 2.4f, 0.26f, adobeD);
            B(g, "Mission_BellL", -1.6f, 6.85f, -6.20f, 0.8f, 1.0f, 0.16f, wood);
            B(g, "Mission_BellR", 1.6f, 6.85f, -6.20f, 0.8f, 1.0f, 0.16f, wood);
            B(g, "Mission_CrossV", 0f, 9.2f, -6.05f, 0.4f, 3.0f, 0.4f, wood);
            B(g, "Mission_CrossH", 0f, 10.8f, -6.05f, 1.8f, 0.4f, 0.4f, wood);
            Arch(g, "Mission_Door", 0f, 0f, -6.00f, 2.6f, 4.0f, 0.18f, wood);
            B(g, "Mission_DoorLintel", 0f, 4.0f, -6.12f, 3.4f, 0.42f, 0.3f, adobeD);
            for (int k = 0; k < 4; k++)
            {
                float bx = (k < 2) ? -6.15f : 6.15f;
                float bz = (k % 2 == 0) ? -1.5f : 3.5f;
                B(g, "Mission_Buttress", bx, 0f, bz, 1.1f, 5.2f, 1.3f, adobeD);
            }
            B(g, "Mission_StepLow", 0f, 0f, -7.4f, 5.0f, 0.28f, 1.4f, stone);
            B(g, "Mission_StepHigh", 0f, 0.28f, -6.7f, 4.2f, 0.28f, 1.0f, stone);
            B(g, "Mission_ArcadeLintel", 8.4f, 3.6f, 1.0f, 1.6f, 0.5f, 11f, adobeD);
            for (int k = 0; k < 4; k++)
                C(g, "Mission_ArcadeCol", 8.4f, 0f, -3.8f + k * 3.2f, 0.7f, 3.6f, stone);
            Arch(g, "Mission_LancetL", -2.6f, 1.6f, -6.02f, 1.2f, 1.9f, 0.12f, warm);
            Arch(g, "Mission_LancetR", 2.6f, 1.6f, -6.02f, 1.2f, 1.9f, 0.12f, warm);
            Label(g, "MISSION SAN MESA", new Vector3(0f, 7.6f, -6.24f), 0.18f, new Color(1f, 0.92f, 0.82f), 180f);
        }

        private static void SigMesaMotelSign(Ctx c, Transform g)
        {
            Material stucco = SandTex(c);
            Material accent = AccentCoral(c);
            Material slate = AccentSlate(c);
            Material warm = Warm(c);
            B(g, "MotelSign_Plinth", 0f, 0f, 0f, 3.4f, 1.0f, 2.6f, stucco, true);
            B(g, "MotelSign_Shaft", 0f, 1.0f, 0f, 1.35f, 7.4f, 1.35f, slate, true);
            BR(g, "MotelSign_BarL", -1.35f, 8.5f, 0f, 3.0f, 0.55f, 0.5f, accent, new Vector3(0f, 0f, 14f));
            BR(g, "MotelSign_BarR", 1.35f, 8.5f, 0f, 3.0f, 0.55f, 0.5f, accent, new Vector3(0f, 0f, -14f));
            BR(g, "MotelSign_BarTop", 0f, 9.7f, 0f, 4.6f, 0.55f, 0.5f, slate, Vector3.zero);
            for (int k = 0; k < 4; k++)
            {
                float a = 25f + k * 30f;
                BR(g, "MotelSign_Ray", 0f, 12.2f, 0f, 0.22f, 2.4f, 0.2f, warm, new Vector3(0f, 0f, a));
            }
            S(g, "MotelSign_StarCore", 0f, 12.2f, 0f, 1.1f, warm);
            B(g, "MotelSign_TubeV", 0f, 5.2f, -0.72f, 0.5f, 1.6f, 0.1f, accent);
            B(g, "MotelSign_TubeH", 0f, 7.4f, -0.72f, 1.0f, 0.22f, 0.1f, warm);
            B(g, "MotelSign_ArrowShaft", 2.6f, 3.2f, 0f, 2.4f, 0.36f, 0.24f, accent);
            BR(g, "MotelSign_ArrowHead", 4.0f, 3.38f, 0f, 0.9f, 0.34f, 0.24f, accent, new Vector3(0f, 0f, 40f));
            Label(g, "MOTEL", new Vector3(0f, 6.9f, -0.75f), 0.4f, new Color(0.96f, 0.92f, 0.84f), 180f);
        }

        // --- Millport: iron foundry, grain silo, dock crane
        private static void SigMillportFoundry(Ctx c, Transform g)
        {
            Material brick = Brick(c);
            Material brickD = BrickAlt(c);
            Material steel = Steel(c);
            Material trim = Trim(c);
            Material glass = Glass(c);
            Material warm = Warm(c);
            B(g, "Foundry_Hall", 0f, 0f, 1f, 22f, 11f, 12f, brick, true);
            for (int k = 0; k < 3; k++)
            {
                B(g, "Foundry_SawRoof", -6.8f + k * 6.8f, 11f, 1f, 5.6f, 1.9f, 10.4f, steel);
                B(g, "Foundry_SawGlass", -6.8f + k * 6.8f, 11.5f, -4.24f, 4.4f, 1.0f, 0.12f, glass);
            }
            B(g, "Foundry_Boiler", -10.4f, 0f, -1.5f, 5.2f, 8f, 6.4f, brickD, true);
            for (int k = 0; k < 3; k++)
            {
                float sx = 4.5f + k * 3.4f;
                float sz = -2.2f + (k % 2) * 2.6f;
                float sh = 24f + k * 3.5f;
                TaperSeg(g, "Foundry_Stack", sx, 0f, sz, 2.6f, 1.7f, sh, brick);
                C(g, "Foundry_StackBand", sx, sh - 3.0f, sz, 2.2f, 1.4f, trim);
                C(g, "Foundry_StackLip", sx, sh, sz, 2.0f, 0.5f, steel);
                C(g, "Foundry_StackGlow", sx, sh + 0.4f, sz, 1.4f, 0.2f, warm);
            }
            Windows(g, 0f, 3.2f, -5.05f, 18f, 4.4f, 2, 6, glass, trim, -1f);
            B(g, "Foundry_Door", 0f, 0f, -5.08f, 3.6f, 4.6f, 0.2f, Mat(c, Hex(0x5B5F63), 0.45f, 0.38f));
            Label(g, "MILLPORT IRON WORKS", new Vector3(0f, 9.6f, -5.15f), 0.24f, new Color(1f, 0.94f, 0.84f), 180f);
        }

        private static void SigGrainSilo(Ctx c, Transform g)
        {
            Material concrete = Stone(c);
            Material steel = Steel(c);
            Material glass = Glass(c);
            Material trim = Trim(c);
            for (int k = 0; k < 6; k++)
            {
                float sx = -4.6f + (k % 3) * 4.6f;
                float sz = (k < 3) ? -2.0f : 2.2f;
                C(g, "Silo_Tube", sx, 0f, sz, 4.2f, 17f, concrete);
                C(g, "Silo_Cap", sx, 17f, sz, 4.0f, 0.9f, steel);
            }
            B(g, "Silo_Headhouse", 0f, 0f, -0.2f, 5.2f, 23f, 3.4f, concrete, true);
            B(g, "Silo_HeadRoof", 0f, 23f, -0.2f, 5.6f, 0.6f, 3.8f, steel);
            BR(g, "Silo_Conveyor", 6.6f, 3.6f, -0.2f, 9.8f, 0.9f, 0.9f, steel, new Vector3(0f, 0f, 26f));
            Windows(g, 0f, 15f, -1.96f, 3.4f, 3.0f, 2, 2, glass, trim, -1f);
            B(g, "Silo_Door", 0f, 0f, -1.96f, 2.2f, 3.2f, 0.2f, DarkMat(c));
            Label(g, "MILLPORT GRAIN", new Vector3(0f, 12.4f, -1.9f), 0.22f, new Color(0.96f, 0.92f, 0.84f), 180f);
        }

        private static void SigMillportDockCrane(Ctx c, Transform g)
        {
            Material quay = Concrete(c);
            Material rust = Mat(c, Hex(0x8A5A3F), 0.4f, 0.4f);
            Material steel = Steel(c);
            B(g, "Crane_Quay", -3f, 0f, 0f, 16f, 0.8f, 12f, quay, true);
            GameObject craneGo = new GameObject("Crane_Tower");
            Transform crane = craneGo.transform;
            crane.SetParent(g, false);
            crane.localPosition = new Vector3(-6f, 0.8f, 0f);
            BuildPortCrane(c, crane, rust, steel, 0f, 0f, 0.42f);
            B(g, "Quay_ContainerA", -2.35f, 0.8f, 4.4f, 2.2f, 2.3f, 5.4f, MatTex(c, Hex(0xA6503F), TownSurface.Corrugated, 2f, 0.3f, 0.4f));
            B(g, "Quay_ContainerB", -2.35f, 3.1f, 4.4f, 2.2f, 2.3f, 5.4f, MatTex(c, Hex(0x2E4A6B), TownSurface.Corrugated, 2f, 0.3f, 0.4f));
        }

        // --- St. Jude: green cathedral, bayou water tower, parish town hall
        private static void SigStJudeCathedral(Ctx c, Transform g)
        {
            Material white = CreamTex(c);
            Material green = MatTex(c, Hex(0x2F5D45), TownSurface.Shingle, 2.5f, 0.05f, 0.3f);
            Material greenD = MatTex(c, Hex(0x274E3A), TownSurface.Shingle, 2.5f, 0.05f, 0.3f);
            Material wood = Wood(c);
            Material warm = Warm(c);
            B(g, "Cath_Nave", 0f, 0f, 1.5f, 10.5f, 9f, 16f, white, true);
            Gable(g, "Cath_Roof", 0f, 9f, 1.5f, 11.2f, 16.2f, 4.2f, green, 0f);
            B(g, "Cath_Transept", 0f, 0f, 1.5f, 16f, 8f, 6.2f, white, false);
            Gable(g, "Cath_TranseptRoof", 0f, 8f, 1.5f, 16.4f, 6.6f, 3.0f, greenD, 0f);
            for (int k = 0; k < 2; k++)
            {
                float tx = k == 0 ? -4.6f : 4.6f;
                B(g, "Cath_Tower", tx, 0f, -6.8f, 3.6f, 15f, 3.6f, white, true);
                B(g, "Cath_Belfry", tx, 15f, -6.8f, 3.9f, 1.0f, 3.9f, wood);
                TaperSeg(g, "Cath_Spire", tx, 16f, -6.8f, 3.4f, 0.4f, 11f, green);
                B(g, "Cath_CrossV", tx, 27f, -6.8f, 0.24f, 2.2f, 0.24f, wood);
                B(g, "Cath_CrossH", tx, 28.1f, -6.8f, 1.2f, 0.24f, 0.24f, wood);
            }
            for (int k = 0; k < 4; k++)
                B(g, "Cath_Buttress", (k < 2 ? -5.6f : 5.6f), 0f, -1.5f + (k % 2) * 6.4f, 1.0f, 6.6f, 1.0f, white);
            MeshPart(g, "Cath_Rose", TownMeshKit.SmoothCylinder(20), warm,
                new Vector3(0f, 7.0f, -6.68f), new Vector3(3.2f, 0.3f, 3.2f), new Vector3(90f, 0f, 0f));
            Arch(g, "Cath_Door", 0f, 0f, -6.56f, 2.8f, 4.6f, 0.20f, wood);
            B(g, "Cath_DoorArch", 0f, 4.6f, -6.62f, 3.4f, 0.4f, 0.3f, wood);
            Arch(g, "Cath_LancetL", -2.1f, 2.0f, -6.52f, 0.7f, 2.4f, 0.12f, warm);
            Arch(g, "Cath_LancetR", 2.1f, 2.0f, -6.52f, 0.7f, 2.4f, 0.12f, warm);
            Label(g, "ST. JUDE CATHEDRAL", new Vector3(0f, 9.0f, -6.98f), 0.2f, new Color(0.96f, 0.94f, 0.86f), 180f);
        }

        private static void SigStJudeTownHall(Ctx c, Transform g)
        {
            Material brick = Brick(c);
            Material trim = Trim(c);
            Material stone = Stone(c);
            Material roof = RoofCharcoal(c);
            Material glass = Glass(c);
            Material wood = Wood(c);
            B(g, "Hall_Body", 0f, 0f, 1.5f, 16f, 8.5f, 10f, brick, true);
            B(g, "Hall_Cornice", 0f, 8.5f, 1.5f, 16.8f, 0.7f, 10.8f, trim);
            Gable(g, "Hall_Roof", 0f, 9.2f, 1.5f, 16.8f, 10.8f, 2.6f, roof, 0f);
            for (int k = 0; k < 4; k++)
                C(g, "Hall_Column", -5.4f + k * 3.6f, 0f, -4.6f, 0.85f, 7.2f, stone);
            B(g, "Hall_PorticoTop", 0f, 7.2f, -5.0f, 14.6f, 0.8f, 2.6f, trim);
            Gable(g, "Hall_Pediment", 0f, 8.0f, -5.0f, 14.6f, 1.6f, 2.2f, trim, 0f);
            Arch(g, "Hall_Door", 0f, 0f, -3.60f, 2.6f, 4.2f, 0.18f, wood);
            B(g, "Hall_Steps", 0f, 0f, -5.6f, 6.4f, 0.3f, 1.8f, trim);
            B(g, "Hall_CupolaBase", 0f, 9.4f, 1.5f, 3.6f, 3.4f, 3.6f, trim);
            TaperSeg(g, "Hall_CupolaRoof", 0f, 12.8f, 1.5f, 4.0f, 0.5f, 3.4f, roof);
            Windows(g, 0f, 2.6f, -3.56f, 12f, 3.2f, 1, 4, glass, trim, -1f);
            Label(g, "ST. JUDE PARISH HALL", new Vector3(0f, 7.6f, -5.25f), 0.2f, new Color(0.96f, 0.92f, 0.84f), 180f);
        }

        // --- Timberline: lumber mill, rail depot, timber water tower, church spire
        private static void SigTimberMill(Ctx c, Transform g)
        {
            Material wood = Wood(c);
            Material log = MatTex(c, Hex(0x4A3524), TownSurface.Dirt, 1.5f, 0.03f, 0.18f);
            Material tin = Steel(c);
            Material glass = Glass(c);
            Material trim = Trim(c);
            Material metal = Mat(c, Hex(0x5B5F63), 0.45f, 0.38f);
            B(g, "Mill_Shed", 0f, 0f, 1f, 18f, 8f, 12f, wood, true);
            Gable(g, "Mill_Roof", 0f, 8f, 1f, 18.6f, 12.6f, 3.2f, tin, 0f);
            B(g, "Mill_Monitor", -2f, 10.2f, 1f, 6.0f, 1.8f, 3.2f, wood);
            B(g, "Mill_MonitorWin", -2f, 10.7f, -0.64f, 4.8f, 0.8f, 0.12f, glass);
            TaperSeg(g, "Mill_Stack", 7.6f, 8f, 3.6f, 1.7f, 1.3f, 12f, metal);
            C(g, "Mill_StackCap", 7.6f, 19.6f, 3.6f, 2.0f, 0.5f, tin);
            B(g, "Mill_BladeStand", -10.2f, 0f, -2.0f, 1.2f, 1.2f, 0.8f, log);
            MeshPart(g, "Mill_Blade", TownMeshKit.SmoothCylinder(20), SteelPlain(c),
                new Vector3(-10.2f, 3.4f, -2.0f), new Vector3(4.6f, 0.22f, 4.6f), new Vector3(90f, 0f, 0f));
            B(g, "Mill_LogDeck", 4.5f, 0f, 9.6f, 12f, 0.8f, 3.6f, log);
            for (int r = 0; r < 3; r++)
            {
                for (int k = 0; k < 4 - r; k++)
                {
                    MeshPart(g, "Mill_Log", TownMeshKit.SmoothCylinder(12), log,
                        new Vector3(0f, 1.25f + r * 0.86f, 9.2f + k * 0.95f + r * 0.48f),
                        new Vector3(0.95f, 6.4f, 0.95f), new Vector3(0f, 0f, 90f));
                }
            }
            Windows(g, 0f, 2.4f, -5.05f, 14f, 3.2f, 1, 5, glass, trim, -1f);
            Label(g, "TIMBERLINE SAWMILL", new Vector3(0f, 7.0f, -5.45f), 0.26f, new Color(1f, 0.94f, 0.84f), 180f);
        }

        private static void SigRailDepot(Ctx c, Transform g)
        {
            Material wood = MatTex(c, Hex(0x7A6048), TownSurface.Siding, 2.5f, 0.04f, 0.22f);
            Material roof = RoofCharcoal(c);
            Material stone = Concrete(c);
            Material steel = Steel(c);
            Material glass = Glass(c);
            Material trim = Trim(c);
            Material warm = Warm(c);
            Material sleeper = Wood(c);
            Material brick = Brick(c);
            B(g, "Depot_House", 0f, 0f, 0f, 13f, 6f, 7f, wood, true);
            Gable(g, "Depot_Roof", 0f, 6f, 0f, 13.8f, 7.6f, 2.8f, roof, 0f);
            B(g, "Depot_Chimney", 4.4f, 6f, 1.5f, 1.2f, 4.2f, 1.2f, brick);
            Label(g, "TIMBERLINE DEPOT", new Vector3(0f, 5.0f, -3.62f), 0.24f, new Color(1f, 0.94f, 0.84f), 180f);
            Windows(g, 0f, 2.0f, -3.56f, 10f, 2.0f, 1, 4, glass, trim, -1f);
            B(g, "Depot_Platform", 0f, 0f, 8.2f, 28f, 0.55f, 4.6f, stone);
            for (int k = 0; k < 4; k++)
                C(g, "Depot_CanopyPost", -8.4f + k * 5.6f, 0.55f, 6.4f, 0.28f, 3.6f, steel);
            B(g, "Depot_Canopy", 0f, 4.15f, 7.8f, 25f, 0.22f, 4.4f, roof);
            for (int k = 0; k < 2; k++)
                B(g, "Depot_Rail", 0f, 0.60f, 9.6f + k * 1.35f, 28f, 0.14f, 0.14f, steel);
            for (int k = 0; k < 6; k++)
                B(g, "Depot_Sleeper", -11.5f + k * 4.6f, 0.55f, 10.3f, 0.4f, 0.10f, 2.4f, sleeper);
            C(g, "Depot_SignalPost", 11.4f, 0.55f, 6.2f, 0.24f, 5.4f, steel);
            S(g, "Depot_SignalLamp", 11.4f, 6.1f, 6.2f, 0.6f, warm);
        }

        private static void SigTimberChurch(Ctx c, Transform g)
        {
            Material white = MatTex(c, Hex(0xE4D8BE), TownSurface.Siding, 2.5f, 0.04f, 0.24f);
            Material roof = RoofCharcoal(c);
            Material wood = Wood(c);
            Material glass = Glass(c);
            Material trim = Trim(c);
            Material warm = Warm(c);
            B(g, "Church_Nave", 0f, 0f, 2f, 9.5f, 7f, 13f, white, true);
            Gable(g, "Church_Roof", 0f, 7f, 2f, 10.2f, 13.8f, 3.6f, roof, 0f);
            B(g, "Church_Tower", 0f, 0f, -5.4f, 4.6f, 14f, 4.6f, white, true);
            B(g, "Church_Belfry", 0f, 14f, -5.4f, 5.0f, 0.8f, 5.0f, wood);
            TaperSeg(g, "Church_Spire", 0f, 14.8f, -5.4f, 4.4f, 0.3f, 10f, roof);
            B(g, "Church_CrossV", 0f, 24.8f, -5.4f, 0.22f, 2.0f, 0.22f, wood);
            B(g, "Church_CrossH", 0f, 25.8f, -5.4f, 1.1f, 0.22f, 0.22f, wood);
            Arch(g, "Church_Door", 0f, 0f, -7.70f, 2.2f, 3.6f, 0.16f, wood);
            Arch(g, "Church_Lancet", 0f, 5.4f, -7.68f, 1.1f, 2.2f, 0.12f, warm);
            Windows(g, 0f, 2.2f, -4.56f, 6.4f, 2.2f, 1, 3, glass, trim, -1f);
            Label(g, "TIMBERLINE CHAPEL", new Vector3(0f, 8.2f, -7.9f), 0.18f, new Color(1f, 0.94f, 0.84f), 180f);
        }

        // --- Cedar Crest: mountain resort lodge, clock tower, gondola pylon
        private static void SigCedarLodge(Ctx c, Transform g)
        {
            Material stone = Stone(c);
            Material wood = Wood(c);
            Material roof = RoofBrown(c);
            Material trim = Trim(c);
            Material glass = Glass(c);
            B(g, "Lodge_StoneBase", 0f, 0f, 0f, 22f, 5f, 12f, stone, true);
            B(g, "Lodge_TimberUpper", 0f, 5f, 0f, 20.4f, 4.2f, 10.8f, wood, false);
            Gable(g, "Lodge_Roof", 0f, 9.2f, 0f, 22.4f, 13.2f, 4.6f, roof, 0f);
            B(g, "Lodge_ChimneyL", -8f, 0f, 2.4f, 1.7f, 15.5f, 1.7f, stone);
            B(g, "Lodge_ChimneyR", 8f, 0f, 2.4f, 1.7f, 15.5f, 1.7f, stone);
            B(g, "Lodge_ChimneyCapL", -8f, 15.5f, 2.4f, 2.1f, 0.4f, 2.1f, trim);
            B(g, "Lodge_ChimneyCapR", 8f, 15.5f, 2.4f, 2.1f, 0.4f, 2.1f, trim);
            B(g, "Lodge_Balcony", 0f, 5.1f, -7.1f, 21f, 0.3f, 2.4f, wood);
            for (int k = 0; k < 5; k++)
                B(g, "Lodge_BalconyPost", -9.6f + k * 4.8f, 5.4f, -8.2f, 0.24f, 1.2f, 0.24f, trim);
            B(g, "Lodge_BalconyRail", 0f, 6.5f, -8.2f, 20.6f, 0.16f, 0.16f, trim);
            B(g, "Lodge_EntryCanopy", 0f, 3.6f, -7.6f, 6.4f, 0.4f, 3.2f, wood);
            for (int k = 0; k < 2; k++)
                C(g, "Lodge_EntryPost", -2.6f + k * 5.2f, 0f, -8.6f, 0.4f, 3.6f, wood);
            Arch(g, "Lodge_Door", 0f, 0f, -6.10f, 3.4f, 3.4f, 0.18f, Wood(c));
            Windows(g, 0f, 1.6f, -6.04f, 16f, 2.4f, 1, 6, glass, trim, -1f);
            Windows(g, 0f, 6.0f, -5.42f, 16f, 2.2f, 1, 6, glass, trim, -1f);
            Label(g, "CEDAR CREST LODGE", new Vector3(0f, 8.4f, -6.2f), 0.26f, new Color(1f, 0.94f, 0.84f), 180f);
        }

        private static void SigClockTower(Ctx c, Transform g)
        {
            Material stone = Stone(c);
            Material wood = Wood(c);
            Material roof = RoofCharcoal(c);
            Material face = Trim(c);
            Material dark = DarkMat(c);
            B(g, "Clock_Plinth", 0f, 0f, 0f, 7.4f, 2.2f, 7.4f, stone, true);
            B(g, "Clock_Shaft", 0f, 2.2f, 0f, 5.6f, 18f, 5.6f, stone, true);
            B(g, "Clock_Band", 0f, 14f, 0f, 5.9f, 0.5f, 5.9f, wood);
            B(g, "Clock_Belfry", 0f, 20.2f, 0f, 6.2f, 0.7f, 6.2f, wood);
            B(g, "Clock_BelfryOpen", 0f, 20.9f, 0f, 4.4f, 3.2f, 4.4f, dark);
            TaperSeg(g, "Clock_Roof", 0f, 24.1f, 0f, 6.0f, 0.5f, 5.4f, roof);
            B(g, "Clock_Finial", 0f, 29.5f, 0f, 0.24f, 1.6f, 0.24f, wood);
            for (int k = 0; k < 4; k++)
            {
                GameObject dialGo = new GameObject("ClockDial_" + k);
                Transform dial = dialGo.transform;
                dial.SetParent(g, false);
                dial.localPosition = Vector3.zero;
                dial.localEulerAngles = new Vector3(0f, k * 90f, 0f);
                MeshPart(dial, "Clock_Face", TownMeshKit.SmoothCylinder(20), face,
                    new Vector3(0f, 17.6f, -2.86f), new Vector3(3.4f, 0.18f, 3.4f), new Vector3(90f, 0f, 0f));
                B(dial, "Clock_HandH", 0f, 16.8f, -2.96f, 1.3f, 0.16f, 0.08f, dark);
                B(dial, "Clock_HandV", 0f, 17.7f, -2.96f, 0.16f, 1.5f, 0.08f, dark);
            }
        }

        private static void SigGondolaPylon(Ctx c, Transform g)
        {
            Material steel = Steel(c);
            Material concrete = Concrete(c);
            Material cabin = AccentCoral(c);
            Material glass = Glass(c);
            Material cable = DarkMat(c);
            B(g, "Pylon_Base", 0f, 0f, 0f, 3.6f, 1.0f, 3.6f, concrete, true);
            BR(g, "Pylon_LegA", -1.3f, 8.0f, 0f, 0.42f, 15.4f, 0.42f, steel, new Vector3(0f, 0f, 7f));
            BR(g, "Pylon_LegB", 1.3f, 8.0f, 0f, 0.42f, 15.4f, 0.42f, steel, new Vector3(0f, 0f, -7f));
            B(g, "Pylon_BraceA", 0f, 5.0f, 0f, 2.4f, 0.26f, 0.3f, steel);
            B(g, "Pylon_BraceB", 0f, 9.5f, 0f, 1.6f, 0.26f, 0.3f, steel);
            B(g, "Pylon_Head", 0f, 15.2f, 0f, 2.8f, 0.9f, 1.6f, steel);
            B(g, "Pylon_CrossArm", 0f, 15.8f, 0f, 9.6f, 0.42f, 0.6f, steel);
            C(g, "Pylon_SheaveL", -4.2f, 16.1f, 0f, 1.5f, 0.2f, cable);
            C(g, "Pylon_SheaveR", 4.2f, 16.1f, 0f, 1.5f, 0.2f, cable);
            BR(g, "Pylon_CableL", -8.6f, 13.6f, 0f, 9.6f, 0.10f, 0.10f, cable, new Vector3(0f, 0f, -20f));
            BR(g, "Pylon_CableR", 8.6f, 13.6f, 0f, 9.6f, 0.10f, 0.10f, cable, new Vector3(0f, 0f, 20f));
            for (int k = 0; k < 2; k++)
            {
                float cx = k == 0 ? -6.6f : 6.6f;
                float cy = 8.4f;
                B(g, "Gondola_Hanger", cx, cy + 3.0f, 0f, 0.14f, 1.6f, 0.14f, cable);
                B(g, "Gondola_Body", cx, cy, 0f, 2.2f, 2.4f, 2.0f, cabin, true);
                B(g, "Gondola_Roof", cx, cy + 2.4f, 0f, 2.4f, 0.24f, 2.2f, steel);
                B(g, "Gondola_Window", cx, cy + 1.1f, -1.02f, 1.6f, 0.9f, 0.06f, glass);
            }
        }

        // --- Caldera: flare-stack refinery, cooling towers, slag heaps
        private static void SigCalderaRefinery(Ctx c, Transform g)
        {
            Material corr = MatTex(c, Hex(0x5B5F63), TownSurface.Corrugated, 2.5f, 0.45f, 0.38f);
            Material brick = BrickAlt(c);
            Material concrete = Concrete(c);
            Material steel = Steel(c);
            Material warm = Warm(c);
            Material glass = Glass(c);
            Material trim = Trim(c);
            Material pipe = Mat(c, Hex(0x8A5A3F), 0.4f, 0.4f);
            B(g, "Refinery_Hall", 0f, 0f, 2f, 20f, 9f, 11f, brick, true);
            B(g, "Refinery_Roof", 0f, 9f, 2f, 20.8f, 0.6f, 11.8f, corr);
            B(g, "Refinery_Annex", -12.5f, 0f, -1f, 5.4f, 6f, 7f, corr, true);
            for (int k = 0; k < 3; k++)
            {
                float sx = 3.0f + k * 4.4f;
                float sz = 9.2f;
                float sh = 22f + k * 5f;
                TaperSeg(g, "Refinery_FlareStack", sx, 0f, sz, 2.3f, 1.4f, sh, steel);
                C(g, "Refinery_FlareTip", sx, sh, sz, 1.5f, 0.4f, warm);
                S(g, "Refinery_FlarePlume", sx, sh + 1.4f, sz, 1.6f, warm);
            }
            for (int k = 0; k < 2; k++)
            {
                C(g, "Refinery_Tank", -11.5f + k * 7.0f, 0f, 9.0f, 5.2f, 7.5f, concrete);
                S3(g, "Refinery_TankDome", -11.5f + k * 7.0f, 7.5f, 9.0f, 5.0f, 1.7f, 5.0f, corr);
            }
            MeshPart(g, "Refinery_PipeA", TownMeshKit.SmoothCylinder(16), steel,
                new Vector3(0f, 5.25f, 7.2f), new Vector3(0.5f, 18f, 0.5f), new Vector3(0f, 0f, 90f));
            MeshPart(g, "Refinery_PipeB", TownMeshKit.SmoothCylinder(16), pipe,
                new Vector3(0f, 6.10f, 7.2f), new Vector3(0.4f, 18f, 0.4f), new Vector3(0f, 0f, 90f));
            Windows(g, 0f, 2.2f, -3.56f, 16f, 3.0f, 1, 6, glass, trim, -1f);
            Label(g, "CALDERA REFINING", new Vector3(0f, 7.6f, -3.68f), 0.24f, new Color(1f, 0.92f, 0.82f), 180f);
        }

        private static void SigCoolingTowers(Ctx c, Transform g)
        {
            Material concrete = Mat(c, Hex(0x8E8A82), 0.03f, 0.20f);
            Material steam = Mat(c, Hex(0xD9D5CC), 0f, 0.1f);
            Material steel = Steel(c);
            Material glass = Glass(c);
            Material trim = Trim(c);
            for (int k = 0; k < 2; k++)
                CoolingTower(g, "Cooling_Tower", k == 0 ? -6.2f : 6.2f, 0f, 12.0f, 8.8f, 10.4f, 17.5f, concrete, steel, steam);
            B(g, "Cooling_Pumphouse", 0f, 0f, 9.0f, 12f, 5f, 5f, steel, true);
            MeshPart(g, "Cooling_Pipe", TownMeshKit.SmoothCylinder(16), steel,
                new Vector3(0f, 3.95f, 6.2f), new Vector3(0.7f, 12.5f, 0.7f), new Vector3(0f, 0f, 90f));
            Windows(g, 0f, 1.4f, 6.5f, 9f, 2.0f, 1, 4, glass, trim, -1f);
            Label(g, "CALDERA GEOTHERMAL", new Vector3(0f, 4.4f, 6.4f), 0.2f, new Color(1f, 0.92f, 0.82f), 180f);
        }

        private static void SigSlagHeaps(Ctx c, Transform g)
        {
            Material slag = MatTex(c, Hex(0x3A3638), TownSurface.Stone, 2.5f, 0.15f, 0.25f);
            Material slag2 = MatTex(c, Hex(0x4E4847), TownSurface.Stone, 2.5f, 0.15f, 0.25f);
            Material steel = Steel(c);
            Material ember = Warm(c);
            TaperSeg(g, "Slag_HeapA", -4.6f, 0f, 1.8f, 12f, 1.6f, 9f, slag);
            TaperSeg(g, "Slag_HeapB", 4.2f, 0f, 3.4f, 9.5f, 1.2f, 6.6f, slag2);
            TaperSeg(g, "Slag_HeapC", 0.6f, 0f, -5.4f, 8f, 1.0f, 5.2f, slag);
            S(g, "Slag_EmberA", -4.6f, 8.6f, 1.8f, 1.4f, ember);
            S(g, "Slag_EmberB", 4.2f, 6.2f, 3.4f, 1.0f, ember);
            BR(g, "Slag_Conveyor", -10.4f, 4.6f, 1.8f, 10.4f, 0.8f, 0.9f, steel, new Vector3(0f, 0f, -24f));
            B(g, "Slag_TrestleA", -8.6f, 0f, 1.8f, 0.4f, 4.2f, 0.4f, steel);
            B(g, "Slag_TrestleB", -11.8f, 0f, 1.8f, 0.4f, 2.4f, 0.4f, steel);
            B(g, "Slag_SignPost", 0.6f, 0f, -7.9f, 0.3f, 6.0f, 0.3f, steel);
            Label(g, "SLAG POINT", new Vector3(0.6f, 6.3f, -8.1f), 0.24f, new Color(1f, 0.92f, 0.82f), 180f);
        }

        // --- New York: brownstone row, elevated rail, muted theatre marquee, bridge
        private static void SigBrownstoneRow(Ctx c, Transform g)
        {
            Material brownA = Brick(c);
            Material brownB = BrickAlt(c);
            Material stone = Stone(c);
            Material wood = Wood(c);
            Material glass = Glass(c);
            Material trim = Trim(c);
            Material steel = Steel(c);
            for (int k = 0; k < 3; k++)
            {
                float bx = -6.0f + k * 6.0f;
                float bh = 13f + (k % 2) * 1.8f;
                B(g, "Brownstone_Body", bx, 0f, 0f, 5.8f, bh, 10f, k % 2 == 0 ? brownA : brownB, true);
                B(g, "Brownstone_Cornice", bx, bh, 0f, 6.2f, 0.7f, 10.4f, stone);
                B(g, "Brownstone_Stoop", bx, 0f, -5.8f, 2.4f, 1.3f, 2.2f, stone);
                Arch(g, "Brownstone_FrontDoor", bx, 1.3f, -5.02f, 1.2f, 2.5f, 0.14f, wood);
                for (int fl = 0; fl < 3; fl++)
                {
                    float wy = 4.6f + fl * 2.75f;
                    for (int wx = -1; wx <= 1; wx += 2)
                    {
                        B(g, "Brownstone_WinFrame", bx + wx * 1.55f, wy - 0.08f, -5.02f, 1.25f, 1.95f, 0.10f, trim);
                        B(g, "Brownstone_WinGlass", bx + wx * 1.55f, wy, -5.08f, 0.95f, 1.62f, 0.08f, glass);
                    }
                }
            }
            B(g, "Row_TankLegA", -6.0f, 14.8f, 0f, 3.0f, 0.14f, 0.14f, steel);
            B(g, "Row_TankLegB", -6.0f, 14.8f, 0f, 0.14f, 0.14f, 3.0f, steel);
            C(g, "Row_Tank", -6.0f, 16.6f, 0f, 3.4f, 3.4f, Wood(c));
            C(g, "Row_TankCap", -6.0f, 20.0f, 0f, 3.7f, 0.6f, steel);
        }

        private static void SigElevatedRail(Ctx c, Transform g)
        {
            Material steel = MatTex(c, Hex(0x5E6B64), TownSurface.Corrugated, 2.5f, 0.5f, 0.4f);
            Material deck = Concrete(c);
            Material brick = Brick(c);
            Material glass = Glass(c);
            Material trim = Trim(c);
            Material warm = Warm(c);
            const float len = 30f;
            for (int k = 0; k < 3; k++)
            {
                float cx = -11f + k * 11f;
                C(g, "Rail_ColL", cx, 0f, -2.2f, 0.6f, 7.2f, steel, true);
                C(g, "Rail_ColR", cx, 0f, 2.2f, 0.6f, 7.2f, steel, true);
                B(g, "Rail_Tie", cx, 6.4f, 0f, 0.7f, 0.6f, 5.6f, steel);
                B(g, "Rail_ColCap", cx, 7.2f, 0f, 1.0f, 0.5f, 5.6f, steel);
            }
            B(g, "Rail_Deck", 0f, 7.7f, 0f, len, 0.5f, 4.0f, deck);
            B(g, "Rail_GirderL", 0f, 7.55f, -1.85f, len, 0.7f, 0.3f, steel);
            B(g, "Rail_GirderR", 0f, 7.55f, 1.85f, len, 0.7f, 0.3f, steel);
            B(g, "Rail_TrackA", 0f, 8.20f, -0.55f, len, 0.14f, 0.16f, steel);
            B(g, "Rail_TrackB", 0f, 8.20f, 0.55f, len, 0.14f, 0.16f, steel);
            B(g, "Rail_Station", 12.4f, 0f, 5.0f, 5.1f, 5.4f, 3.6f, brick, true);
            B(g, "Rail_StationRoof", 12.4f, 5.4f, 5.0f, 5.5f, 0.4f, 4.0f, deck);
            Windows(g, 12.4f, 1.3f, 3.18f, 3.6f, 1.8f, 1, 3, glass, trim, -1f);
            B(g, "Rail_SignalPost", -13.6f, 7.9f, 1.8f, 0.22f, 2.4f, 0.22f, steel);
            S(g, "Rail_SignalLamp", -13.6f, 10.6f, 1.8f, 0.5f, warm);
            Label(g, "ELEVATED", new Vector3(12.4f, 4.8f, 3.1f), 0.2f, new Color(0.96f, 0.92f, 0.84f), 180f);
        }

        private static void SigTheatreMarquee(Ctx c, Transform g)
        {
            Material brick = BrickAlt(c);
            Material stone = Stone(c);
            Material dark = DarkMat(c);
            Material warm = Warm(c);
            Material navy = AccentNavy(c);
            B(g, "Theatre_Body", 0f, 0f, 0f, 12f, 13f, 11f, brick, true);
            B(g, "Theatre_Cornice", 0f, 13f, 0f, 12.8f, 0.8f, 11.8f, stone);
            B(g, "Theatre_PilasterL", -5.4f, 0f, -5.75f, 1.2f, 13f, 1.4f, stone);
            B(g, "Theatre_PilasterR", 5.4f, 0f, -5.75f, 1.2f, 13f, 1.4f, stone);
            B(g, "Theatre_Frieze", 0f, 11.4f, -5.7f, 10.2f, 1.6f, 0.5f, stone);
            B(g, "Theatre_Marquee", 0f, 3.9f, -7.0f, 8.2f, 1.1f, 3.2f, dark);
            // steady warm marquee strip (no multi-colour neon)
            B(g, "Theatre_MarqueeGlowFront", 0f, 4.95f, -8.62f, 8.3f, 0.16f, 0.1f, warm);
            B(g, "Theatre_MarqueeGlowSideL", -4.12f, 4.95f, -7.0f, 0.1f, 0.16f, 3.2f, warm);
            B(g, "Theatre_MarqueeGlowSideR", 4.12f, 4.95f, -7.0f, 0.1f, 0.16f, 3.2f, warm);
            B(g, "Theatre_MarqueeUnderglow", 0f, 3.88f, -7.2f, 7.4f, 0.10f, 2.4f, warm);
            B(g, "Theatre_BladeBack", 4.9f, 5.6f, -6.4f, 0.34f, 6.6f, 1.5f, dark);
            B(g, "Theatre_BladePanelA", 4.9f, 10.8f, -6.95f, 0.24f, 0.7f, 0.62f, navy);
            B(g, "Theatre_BladePanelB", 4.9f, 9.4f, -6.95f, 0.24f, 0.7f, 0.62f, stone);
            B(g, "Theatre_BladePanelC", 4.9f, 8.0f, -6.95f, 0.24f, 0.7f, 0.62f, navy);
            B(g, "Theatre_BladePanelD", 4.9f, 6.6f, -6.95f, 0.24f, 0.7f, 0.62f, stone);
            Arch(g, "Theatre_Door", 0f, 0f, -5.54f, 3.6f, 3.4f, 0.16f, dark);
            B(g, "Theatre_GlassDoorL", -1.0f, 1.3f, -5.70f, 1.1f, 2.2f, 0.08f, warm);
            B(g, "Theatre_GlassDoorR", 1.0f, 1.3f, -5.70f, 1.1f, 2.2f, 0.08f, warm);
            B(g, "Theatre_PosterL", -4.2f, 1.5f, -5.58f, 1.3f, 1.9f, 0.12f, warm);
            B(g, "Theatre_PosterR", 4.2f, 1.5f, -5.58f, 1.3f, 1.9f, 0.12f, warm);
            Label(g, "THEATRE", new Vector3(0f, 11.75f, -6.0f), 0.36f, new Color(0.96f, 0.92f, 0.84f), 180f);
        }

        private static void SigBridge(Ctx c, Transform g)
        {
            Material stone = Stone(c);
            Material steel = Steel(c);
            Material deck = MatTex(c, Hex(0x3B3E43), TownSurface.Asphalt, 3f, 0.05f, 0.25f);
            Material cable = DarkMat(c);
            Material warm = Warm(c);
            for (int k = 0; k < 2; k++)
            {
                float tx = k == 0 ? -6.4f : 6.4f;
                B(g, "Bridge_PierL", tx, 0f, -2.6f, 2.6f, 13.2f, 2.6f, stone, true);
                B(g, "Bridge_PierR", tx, 0f, 2.6f, 2.6f, 13.2f, 2.6f, stone, true);
                B(g, "Bridge_TowerBeam", tx, 10.6f, 0f, 2.8f, 1.4f, 8.2f, stone);
                B(g, "Bridge_TowerArchTop", tx, 12.0f, 0f, 3.0f, 1.2f, 8.6f, stone);
                S(g, "Bridge_TowerLamp", tx, 13.9f, 0f, 0.9f, warm);
            }
            B(g, "Bridge_Deck", 0f, 6.4f, 0f, 34f, 0.7f, 6.6f, deck);
            B(g, "Bridge_SideGirderN", 0f, 6.5f, -3.3f, 34f, 1.1f, 0.3f, steel);
            B(g, "Bridge_SideGirderS", 0f, 6.5f, 3.3f, 34f, 1.1f, 0.3f, steel);
            for (int sz = -1; sz <= 1; sz += 2)
            {
                float cz = sz * 3.55f;
                for (int side = -1; side <= 1; side += 2)
                {
                    BR(g, "Bridge_CableOuter", side * 11.3f, 10.0f, cz, 12.4f, 0.24f, 0.24f, cable, new Vector3(0f, 0f, -side * 31f));
                    BR(g, "Bridge_CableInner", side * 3.2f, 10.7f, cz, 8.4f, 0.24f, 0.24f, cable, new Vector3(0f, 0f, side * 38f));
                }
            }
            for (int k = 0; k < 6; k++)
            {
                float hx = k < 3 ? (-12.6f + k * 2.2f) : (4.2f + (k - 3) * 2.2f);
                float hy = k < 3 ? (9.4f + k * 1.4f) : (12.2f - (k - 3) * 1.4f);
                B(g, "Bridge_HangerN", hx, 7.1f, -3.5f, 0.12f, Mathf.Max(1.0f, hy - 7.1f), 0.12f, cable);
                B(g, "Bridge_HangerS", hx, 7.1f, 3.5f, 0.12f, Mathf.Max(1.0f, hy - 7.1f), 0.12f, cable);
            }
            B(g, "Bridge_AnchorW", -16.2f, 0f, 0f, 2.6f, 5.6f, 8.4f, stone, true);
            B(g, "Bridge_AnchorE", 16.2f, 0f, 0f, 2.6f, 5.6f, 8.4f, stone, true);
        }

        // ------------------------------------------------------------------ street dressing (small, calm set)

        private static void BuildStreetDressing(Ctx c)
        {
            Transform p = Group(c, "ThemedDressing", 0f, 0f, 0f);
            int count = 6 + (c.layout.sizeSpec != null ? c.layout.sizeSpec.gridHalfExtent : 0);
            for (int i = 0; i < count; i++)
            {
                float x = (H(i, 41, c.seed) * 2f - 1f) * (c.halfW - 8f);
                float z = (H(i, 43, c.seed) * 2f - 1f) * (c.halfD - 8f);
                if (!SpotFree(c, x, z, 2.4f)) continue;
                c.placed.Add(new Vector3(x, z, 2.4f));
                Transform g = Group(c, "Dress_" + i, x, z, H(i, 47, c.seed) * 360f);
                g.SetParent(p, false);
                DressingProp(c, g, i);
                AddPropLod(g);
            }
        }

        private static void DressingProp(Ctx c, Transform g, int i)
        {
            switch (c.theme)
            {
                case Theme.RedMesa:
                    if (i % 3 == 0) BuildSaguaro(c, g, 0f, 0f, 0f);
                    else if (i % 3 == 1) B(g, "Adobe_Wall", 0f, 0f, 0f, 4f, 1.4f, 0.6f, SandTex(c));
                    else S(g, "Tumbleweed", 0f, 0.6f, 0f, 1.2f, SandTex(c));
                    break;
                case Theme.Millport:
                    if (i % 2 == 0)
                        B(g, "Dock_Container", 0f, 0f, 0f, 6f, 2.6f, 2.5f,
                            MatTex(c, i % 4 == 0 ? Hex(0xA6503F) : Hex(0x2E4A6B), TownSurface.Corrugated, 2f, 0.3f, 0.4f));
                    else
                    {
                        C(g, "Bollard", 0f, 0f, 0f, 0.7f, 1f, SteelPlain(c));
                        C(g, "Mooring_Barrel", 1.4f, 0f, 0f, 1f, 1.1f, Wood(c));
                    }
                    break;
                case Theme.StJude:
                    if (i % 2 == 0)
                        B(g, "Crate_Stack", 0f, 0f, 0f, 1.6f, 1.2f, 1.6f, WoodL(c));
                    else
                        C(g, "Post", 0f, 0f, 0f, 0.2f, 3.0f, IronMat(c));
                    C(g, "Lantern_Post", 2f, 0f, 0f, 0.2f, 3f, IronMat(c));
                    S(g, "Lantern", 2f, 3.2f, 0f, 0.6f, Warm(c));
                    break;
                case Theme.Timberline:
                    for (int k = 0; k < 3; k++)
                    {
                        MeshPart(g, "Log", TownMeshKit.SmoothCylinder(12), WoodL(c),
                            new Vector3(0f, 0.45f + (k == 2 ? 0.8f : 0f), (k == 2 ? 0.5f : k) * 0.95f),
                            new Vector3(0.9f, 4f, 0.9f), new Vector3(0f, 0f, 90f));
                    }
                    break;
                case Theme.CedarCrest:
                    if (i % 2 == 0)
                    {
                        B(g, "Hedge", 0f, 0f, 0f, 4.4f, 1.2f, 1f, LeafDeep(c));
                        C(g, "Urn", 3f, 0f, 0f, 0.8f, 1.1f, Stone(c));
                    }
                    else
                    {
                        B(g, "Hedge", 0f, 0f, 0f, 2.4f, 0.8f, 1.0f, LeafDeep(c));
                        S(g, "Shrub", 0f, 1.05f, 0f, 1.0f, LeafA(c));
                    }
                    break;
                case Theme.Caldera:
                    if (i % 2 == 0)
                    {
                        TaperSeg(g, "Rock_Spike", 0f, 0f, 0f, 2.6f, 0.2f, 4f + H(i, 6, c.seed) * 4f, Mat(c, Hex(0x3A3638), 0.3f, 0.35f));
                        C(g, "Ember_Crack", 1.6f, 0.02f, 0f, 1.6f, 0.06f, Lava(c));
                    }
                    else
                    {
                        TaperSeg(g, "Vent_Cone", 0f, 0f, 0f, 2f, 0.9f, 1.2f, Mat(c, Hex(0x4E4847), 0.2f, 0.3f));
                        for (int k = 0; k < 3; k++)
                            S(g, "Vent_Steam", 0f, 1.8f + k * 1.5f, 0f, 1.0f + k * 0.6f, Mat(c, Hex(0xC9C9CC), 0f, 0.1f));
                    }
                    break;
                case Theme.NewYork:
                    if (i % 2 == 0) BuildSteamStack(c, g, 0f, 0f, 0f);
                    else C(g, "Hydrant", 0f, 0f, 0f, 0.5f, 0.9f, AccentCoral(c));
                    break;
            }
        }
    }
}
