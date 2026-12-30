using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Schedule I-style identity pass for the F1 procedural towns. ProceduralCityBuilder calls
    /// Build() after the generic F1 layout geometry: it adds a themed terrain ring beyond the city
    /// edge, a big skyline/horizon silhouette, ONE iconic landmark per district (placed in a free
    /// spot near the district hub, never on a road or building lot) and a handful of themed street
    /// dressing props. Layout itself still comes from F1CityGenerator. All props are grounded
    /// primitives; decor has no colliders except the solid mass of landmarks.
    /// </summary>
    public static class TownLandmarksFactory
    {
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

        // ------------------------------------------------------------------ primitives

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

        private static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 lp, Vector3 scale, Material m, bool col, Vector3 euler)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            if (!col)
            {
                Collider cc = go.GetComponent<Collider>();
                if (cc != null)
                {
                    cc.enabled = false;
                    UnityEngine.Object.Destroy(cc);
                }
            }
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && m != null) r.sharedMaterial = m;
            return go;
        }

        /// <summary>Grounded box: baseY is the underside, so it never floats.</summary>
        private static GameObject B(Transform p, string n, float x, float baseY, float z, float sx, float sy, float sz, Material m, bool col = false, float yaw = 0f)
        {
            return Prim(PrimitiveType.Cube, p, n, new Vector3(x, baseY + sy * 0.5f, z), new Vector3(sx, sy, sz), m, col, new Vector3(0f, yaw, 0f));
        }

        /// <summary>Grounded cylinder with diameter d and height h.</summary>
        private static GameObject C(Transform p, string n, float x, float baseY, float z, float d, float h, Material m, bool col = false)
        {
            return Prim(PrimitiveType.Cylinder, p, n, new Vector3(x, baseY + h * 0.5f, z), new Vector3(d, h * 0.5f, d), m, col, Vector3.zero);
        }

        private static GameObject S(Transform p, string n, float x, float cy, float z, float d, Material m)
        {
            return Prim(PrimitiveType.Sphere, p, n, new Vector3(x, cy, z), new Vector3(d, d, d), m, false, Vector3.zero);
        }

        /// <summary>Half-buried dome: sphere centered on the ground plane, top at height h.</summary>
        private static GameObject Dome(Transform p, string n, float x, float z, float d, float h, Material m)
        {
            return Prim(PrimitiveType.Sphere, p, n, new Vector3(x, 0f, z), new Vector3(d, h * 2f, d), m, false, Vector3.zero);
        }

        /// <summary>Stacked-cylinder cone/taper (pines, volcanoes, spires, cooling towers).</summary>
        private static void Taper(Transform p, string n, float x, float baseY, float z, float dBase, float dTop, float h, int steps, Material m)
        {
            float stepH = h / steps;
            for (int i = 0; i < steps; i++)
            {
                float t = steps <= 1 ? 0f : (float)i / (steps - 1);
                float d = Mathf.Lerp(dBase, dTop, t);
                C(p, n + "_" + i, x, baseY + i * stepH, z, d, stepH + 0.02f, m);
            }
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
            Prim(PrimitiveType.Cube, g.transform, n + "_L", new Vector3(-half * 0.5f, rise * 0.5f, 0f), new Vector3(len, 0.25f, d + 0.8f), m, false, new Vector3(0f, 0f, ang));
            Prim(PrimitiveType.Cube, g.transform, n + "_R", new Vector3(half * 0.5f, rise * 0.5f, 0f), new Vector3(len, 0.25f, d + 0.8f), m, false, new Vector3(0f, 0f, -ang));
        }

        private static void Windows(Transform p, float cx, float baseY, float faceZ, float w, float h, int rows, int cols, Material m, float sign)
        {
            float cw = w / cols;
            float rh = h / rows;
            for (int r = 0; r < rows; r++)
            {
                for (int k = 0; k < cols; k++)
                {
                    float x = cx - w * 0.5f + cw * (k + 0.5f);
                    float y = baseY + rh * (r + 0.5f);
                    B(p, "Win", x, y - 0.5f, faceZ + sign * 0.06f, Mathf.Min(1.1f, cw * 0.6f), 1.0f, 0.12f, m);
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
            Color ground;
            switch (c.theme)
            {
                case Theme.RedMesa: ground = new Color(0.66f, 0.38f, 0.24f); break;
                case Theme.Millport: ground = new Color(0.30f, 0.33f, 0.34f); break;
                case Theme.StJude: ground = new Color(0.16f, 0.26f, 0.16f); break;
                case Theme.Timberline: ground = new Color(0.14f, 0.28f, 0.16f); break;
                case Theme.CedarCrest: ground = new Color(0.26f, 0.52f, 0.24f); break;
                case Theme.Caldera: ground = new Color(0.07f, 0.06f, 0.06f); break;
                case Theme.NewYork: ground = new Color(0.20f, 0.21f, 0.23f); break;
                default: ground = new Color(0.3f, 0.3f, 0.3f); break;
            }
            float span = Mathf.Max(c.halfW, c.halfD) * 2f + 1400f;
            // Top at -0.30 so it sits just below the F1 fringe (-0.17); walkable apron past the city edge.
            TownSurface ringSurface = (c.theme == Theme.RedMesa || c.theme == Theme.Caldera) ? TownSurface.Dirt : TownSurface.Grass;
            B(c.root, "Ring_Terrain", 0f, -0.9f, 0f, span, 0.6f, span,
                MatTex(c, ground, ringSurface, Mathf.Clamp(span / 14f, 20f, 160f), 0.02f, 0.12f), false);

            if (c.theme == Theme.StJude)
            {
                Material water = Mat(c, new Color(0.10f, 0.22f, 0.20f), 0.2f, 0.9f);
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
                Material lava = Glow(c, new Color(1f, 0.38f, 0.08f), 2.6f);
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
                Material fair = Mat(c, new Color(0.34f, 0.66f, 0.28f), 0.02f, 0.15f);
                float R = Mathf.Max(c.halfW, c.halfD) + 70f;
                // golf fairway stripes beyond the east fringe
                for (int i = 0; i < 6; i++)
                    B(c.root, "Fairway", R + 40f + i * 3f, -0.31f, -60f + i * 20f, 120f, 0.04f, 10f, Mat(c, i % 2 == 0 ? new Color(0.36f, 0.70f, 0.30f) : new Color(0.30f, 0.60f, 0.26f), 0.02f, 0.15f));
                C(c.root, "Putting_Green", R + 60f, -0.30f, 70f, 36f, 0.06f, fair);
                Material flag = Mat(c, new Color(0.95f, 0.15f, 0.15f));
                C(c.root, "Flag_Pole", R + 60f, -0.30f, 70f, 0.15f, 5f, Mat(c, Color.white));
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
            Material s1 = Mat(c, new Color(0.62f, 0.30f, 0.18f), 0.02f, 0.1f);
            Material s2 = Mat(c, new Color(0.78f, 0.46f, 0.28f), 0.02f, 0.1f);
            Material s3 = Mat(c, new Color(0.88f, 0.66f, 0.44f), 0.02f, 0.1f);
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
            Material s2 = Mat(c, new Color(0.74f, 0.40f, 0.24f), 0.02f, 0.1f);
            Material s3 = Mat(c, new Color(0.90f, 0.62f, 0.40f), 0.02f, 0.1f);
            // one huge hero mesa behind the north skyline
            B(p, "Hero_Mesa_Body", 0f, 0f, R + 80f, 220f, 95f, 90f, s2);
            B(p, "Hero_Mesa_Cap", 0f, 95f, R + 80f, 208f, 16f, 84f, s3);
            B(p, "Hero_Butte", 150f, 0f, R + 40f, 30f, 120f, 30f, s2);
            B(p, "Hero_Butte_Cap", 150f, 120f, R + 40f, 34f, 10f, 34f, s3);
        }

        private static void SkylineMillport(Ctx c, Transform p, int i, float x, float z, float yaw, float r1, float r2)
        {
            Material brick = MatTex(c, new Color(0.46f, 0.24f, 0.20f), TownSurface.Brick, 2.5f, 0.05f, 0.2f);
            Material steel = MatTex(c, new Color(0.30f, 0.36f, 0.40f), TownSurface.Corrugated, 2.5f, 0.5f, 0.4f);
            Material orange = Mat(c, new Color(0.84f, 0.34f, 0.12f), 0.4f, 0.4f);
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
                BuildPortCrane(c, g, orange, steel, 0f, 0f, 1f);
            }
            else if (kind == 2)
            {
                // container stacks
                Color[] cols = { new Color(0.68f, 0.18f, 0.16f), new Color(0.16f, 0.36f, 0.58f), new Color(0.78f, 0.54f, 0.16f), new Color(0.14f, 0.46f, 0.44f) };
                for (int a = 0; a < 4; a++)
                    for (int b = 0; b < 3; b++)
                        for (int h = 0; h < 1 + (int)(H(a * 7 + b, i, c.seed) * 4f); h++)
                            B(g, "Container", a * 6.4f - 10f, h * 2.7f, b * 2.8f, 6f, 2.6f, 2.5f, Mat(c, cols[(a + b + h) % 4], 0.3f, 0.4f));
            }
            else
            {
                C(g, "Smokestack", 0f, 0f, 0f, 5f, 42f + r1 * 20f, brick);
                C(g, "Stack_Band", 0f, 36f, 0f, 5.3f, 2f, Mat(c, new Color(0.9f, 0.9f, 0.85f)));
                B(g, "Boiler_House", 12f, 0f, 0f, 20f, 14f, 16f, steel);
            }
        }

        private static void BuildPortCrane(Ctx c, Transform g, Material orange, Material steel, float x, float z, float scale)
        {
            float legH = 38f * scale;
            B(g, "Crane_LegA", x - 9f * scale, 0f, z - 6f * scale, 2f, legH, 2f, orange);
            B(g, "Crane_LegB", x - 9f * scale, 0f, z + 6f * scale, 2f, legH, 2f, orange);
            B(g, "Crane_LegC", x + 9f * scale, 0f, z - 6f * scale, 2f, legH, 2f, orange);
            B(g, "Crane_LegD", x + 9f * scale, 0f, z + 6f * scale, 2f, legH, 2f, orange);
            B(g, "Crane_Deck", x, legH, z, 22f * scale, 2.2f, 16f * scale, steel);
            B(g, "Crane_Boom", x + 20f * scale, legH + 2.2f, z, 52f * scale, 2.4f, 3f, orange);
            B(g, "Crane_Cab", x - 4f * scale, legH + 2.2f, z, 7f, 5f, 5f, steel);
            B(g, "Crane_Cable", x + 30f * scale, legH - 12f, z, 0.25f, 14f, 0.25f, steel);
            B(g, "Crane_Hook_Container", x + 30f * scale, legH - 15f, z, 6f, 2.6f, 2.5f, Mat(c, new Color(0.68f, 0.18f, 0.16f), 0.3f, 0.4f));
        }

        private static void SkylineBayou(Ctx c, Transform p, int i, float x, float z, float r1, float r2)
        {
            Material bark = Mat(c, new Color(0.22f, 0.17f, 0.12f), 0.02f, 0.1f);
            Material leaf = Mat(c, new Color(0.10f, 0.26f, 0.14f), 0.02f, 0.15f);
            Material moss = Mat(c, new Color(0.55f, 0.62f, 0.46f), 0.0f, 0.1f);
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
            Material bark = Mat(c, new Color(0.28f, 0.18f, 0.11f), 0.02f, 0.1f);
            Material pine = Mat(c, new Color(0.08f, 0.24f, 0.13f), 0.02f, 0.12f);
            Material pine2 = Mat(c, new Color(0.12f, 0.32f, 0.17f), 0.02f, 0.12f);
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
            Taper(p, "Pine_Crown", x, h * 0.22f, z, h * 0.46f, 0.6f, h * 0.78f, 6, leaf);
        }

        private static void BuildMountains(Ctx c, Transform p, float R)
        {
            Material rock = Mat(c, new Color(0.34f, 0.38f, 0.40f), 0.02f, 0.15f);
            Material snow = Mat(c, new Color(0.92f, 0.95f, 0.98f), 0.0f, 0.3f);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * 6.2831f;
                float rr = R + 120f + H(i, 9, c.seed) * 60f;
                float d = 150f + H(i, 10, c.seed) * 120f;
                float h = 110f + H(i, 11, c.seed) * 90f;
                float x = Mathf.Cos(a) * rr;
                float z = Mathf.Sin(a) * rr;
                Taper(p, "Mountain", x, 0f, z, d, 8f, h, 10, rock);
                C(p, "Snowcap", x, h * 0.9f, z, d * 0.12f + 6f, h * 0.1f + 0.5f, snow);
            }
        }

        private static void SkylineHills(Ctx c, Transform p, int i, float x, float z, float r1, float r2)
        {
            Material hill = Mat(c, new Color(0.24f, 0.50f, 0.22f), 0.0f, 0.1f);
            Material roof = Mat(c, new Color(0.70f, 0.30f, 0.20f));
            Material wall = Mat(c, new Color(0.96f, 0.93f, 0.84f));
            float d = 110f + r1 * 90f;
            float h = 20f + r2 * 28f;
            Dome(p, "Rolling_Hill", x, z, d, h, hill);
            // hilltop villa
            B(p, "Hill_Villa", x, h * 0.93f, z, 16f, 7f, 11f, wall);
            Gable(p, "Hill_Villa_Roof", x, h * 0.93f + 7f, z, 17f, 11f, 3.2f, roof, 0f);
            Material leaf = Mat(c, new Color(0.14f, 0.40f, 0.18f));
            for (int k = 0; k < 4; k++)
            {
                float tx = x + (H(i, k, 21) - 0.5f) * d * 0.6f;
                float tz = z + (H(i, k, 22) - 0.5f) * d * 0.6f;
                C(p, "Hill_Trunk", tx, 0f, tz, 1.0f, 8f, Mat(c, new Color(0.3f, 0.2f, 0.12f)));
                S(p, "Hill_Tree", tx, 11f, tz, 8f, leaf);
            }
        }

        private static void SkylineVolcanic(Ctx c, Transform p, int i, float x, float z, float r1, float r2)
        {
            Material rock = Mat(c, new Color(0.08f, 0.07f, 0.08f), 0.3f, 0.35f);
            Material rock2 = Mat(c, new Color(0.15f, 0.12f, 0.12f), 0.2f, 0.3f);
            Material lava = Glow(c, new Color(1f, 0.38f, 0.08f), 2.8f);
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
            Material rock = Mat(c, new Color(0.10f, 0.08f, 0.08f), 0.2f, 0.3f);
            Material lava = Glow(c, new Color(1f, 0.34f, 0.06f), 3.2f);
            float x = 0f;
            float z = R + 170f;
            Taper(p, "Caldera_Volcano", x, 0f, z, 380f, 60f, 210f, 14, rock);
            C(p, "Volcano_Crater_Lava", x, 207f, z, 56f, 4f, lava);
            for (int i = 0; i < 5; i++)
                C(p, "Lava_Flow_Band", x, 40f + i * 32f, z, 330f - i * 56f + 2f, 1.6f, lava);
            Material ash = Mat(c, new Color(0.28f, 0.24f, 0.24f), 0f, 0.1f);
            for (int i = 0; i < 6; i++)
                S(p, "Ash_Plume", x + (i - 2.5f) * 8f, 240f + i * 26f, z, 40f + i * 14f, ash);
        }

        private static void SkylineTowers(Ctx c, Transform p, int i, float x, float z, float yaw, float r1, float r2)
        {
            Material stone = MatTex(c, new Color(0.30f, 0.30f, 0.34f), TownSurface.Concrete, 2f, 0.2f, 0.4f);
            Material glass = Mat(c, new Color(0.14f, 0.22f, 0.34f), 0.75f, 0.9f);
            Material glass2 = Mat(c, new Color(0.22f, 0.28f, 0.30f), 0.7f, 0.85f);
            Material win = Glow(c, new Color(1f, 0.84f, 0.52f), 1.8f);
            Material winCool = Glow(c, new Color(0.60f, 0.86f, 1f), 1.6f);
            Material m = r1 < 0.33f ? stone : (r1 < 0.66f ? glass : glass2);
            float w = 22f + r2 * 22f;
            float d = 20f + H(i, 9, c.seed) * 18f;
            float h = 90f + H(i, 8, c.seed) * 150f;
            Transform g = Group(c, "Tower_" + i, x, z, yaw);
            g.SetParent(p, false);
            B(g, "Tower_Base", 0f, 0f, 0f, w + 4f, h * 0.55f, d + 4f, m);
            B(g, "Tower_Upper", 0f, h * 0.55f, 0f, w, h * 0.35f, d, m);
            B(g, "Tower_Crown", 0f, h * 0.90f, 0f, w * 0.65f, h * 0.10f, d * 0.65f, m);
            C(g, "Tower_Antenna", 0f, h, 0f, 0.8f, 18f, stone);
            for (int k = 0; k < 6; k++)
            {
                float y = 8f + k * (h * 0.85f / 6f);
                B(g, "Tower_WinBand", 0f, y, -(d + 4f) * 0.5f - 0.05f, w * 0.8f, 2.4f, 0.1f, (k + i) % 3 == 0 ? winCool : win);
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
            }
        }

        private static float LandmarkRadius(Theme t, int i)
        {
            return 9f;
        }

        // --- Red Mesa: adobe + desert
        private static void LandmarkMesa(Ctx c, Transform g, int i)
        {
            Material adobe = MatTex(c, new Color(0.80f, 0.55f, 0.36f), TownSurface.Stucco, 1.5f, 0.02f, 0.1f);
            Material adobeD = MatTex(c, new Color(0.62f, 0.38f, 0.24f), TownSurface.Stucco, 1.5f, 0.02f, 0.1f);
            Material wood = MatTex(c, new Color(0.34f, 0.22f, 0.14f), TownSurface.Wood, 2f);
            Material turq = Mat(c, new Color(0.18f, 0.70f, 0.66f));
            Material win = Glow(c, new Color(1f, 0.72f, 0.36f), 1.8f);
            switch (i % 5)
            {
                case 0: // adobe mission church with twin bell towers
                    B(g, "Mission_Nave", 0f, 0f, 0f, 12f, 9f, 16f, adobe, true);
                    B(g, "Mission_TowerL", -5.5f, 0f, -7f, 4f, 15f, 4f, adobe, true);
                    B(g, "Mission_TowerR", 5.5f, 0f, -7f, 4f, 15f, 4f, adobe, true);
                    B(g, "Mission_BellL", -5.5f, 15f, -7f, 3f, 2.4f, 3f, adobeD);
                    B(g, "Mission_BellR", 5.5f, 15f, -7f, 3f, 2.4f, 3f, adobeD);
                    B(g, "Mission_CrossV", 0f, 9f, -7.6f, 0.5f, 3.5f, 0.5f, wood);
                    B(g, "Mission_CrossH", 0f, 11f, -7.6f, 2f, 0.5f, 0.5f, wood);
                    B(g, "Mission_Door", 0f, 0f, -8.05f, 3.2f, 4.6f, 0.2f, wood);
                    Label(g, "MISSION SAN MESA", new Vector3(0f, 7.4f, -8.3f), 0.2f, new Color(1f, 0.85f, 0.6f), 180f);
                    break;
                case 1: // desert water tower
                    for (int k = 0; k < 4; k++)
                        B(g, "Tower_Leg", (k % 2 == 0 ? -2.2f : 2.2f), 0f, (k < 2 ? -2.2f : 2.2f), 0.5f, 14f, 0.5f, wood, true);
                    C(g, "Tank", 0f, 14f, 0f, 8f, 6f, adobeD);
                    C(g, "Tank_Cap", 0f, 20f, 0f, 8.4f, 0.6f, wood);
                    B(g, "Tank_Brace", 0f, 8f, 0f, 5.2f, 0.3f, 0.3f, wood);
                    Label(g, "RED MESA", new Vector3(0f, 16.8f, -4.2f), 0.45f, new Color(1f, 0.92f, 0.8f), 180f);
                    break;
                case 2: // saloon with false front + giant cactus
                    B(g, "Saloon_Body", 0f, 0f, 0f, 12f, 6f, 9f, wood, true);
                    B(g, "Saloon_FalseFront", 0f, 0f, -4.6f, 12.4f, 10f, 0.8f, wood);
                    B(g, "Saloon_Porch", 0f, 3.2f, -6.3f, 12.4f, 0.3f, 3.2f, adobeD);
                    B(g, "Saloon_Door", 0f, 0f, -4.9f, 2.4f, 3.2f, 0.2f, adobeD);
                    Windows(g, -3.6f, 1.6f, -5.0f, 3f, 2.4f, 1, 2, win, -1f);
                    Windows(g, 3.6f, 1.6f, -5.0f, 3f, 2.4f, 1, 2, win, -1f);
                    Label(g, "SALOON", new Vector3(0f, 8.2f, -5.1f), 0.5f, new Color(1f, 0.85f, 0.5f), 180f);
                    BuildSaguaro(c, g, 9f, 0f, 11f);
                    break;
                case 3: // windmill water pump
                    C(g, "Mill_Mast", 0f, 0f, 0f, 0.8f, 13f, wood, true);
                    for (int k = 0; k < 8; k++)
                        B(g, "Mill_Blade", 0f, 12.5f, -0.6f, 0.5f, 5f, 0.1f, turq).transform.localRotation = Quaternion.Euler(0f, 0f, k * 45f);
                    C(g, "Mill_Hub", 0f, 12.2f, -0.3f, 0.9f, 0.5f, wood);
                    B(g, "Mill_Tail", 0f, 12.6f, 2.4f, 0.1f, 1.8f, 4f, turq);
                    C(g, "Mill_Trough", 3f, 0f, 0f, 4f, 0.8f, adobeD);
                    break;
                default: // trading-post silo + radio mast
                    B(g, "Post_Body", 0f, 0f, 0f, 14f, 6f, 9f, adobe, true);
                    B(g, "Post_Parapet", 0f, 6f, 0f, 14.6f, 0.8f, 9.6f, adobeD);
                    C(g, "Post_Silo", -8f, 0f, 3f, 5f, 12f, adobeD, true);
                    Taper(g, "Post_Radio_Mast", 5f, 6.8f, 2f, 1.0f, 0.2f, 22f, 4, Mat(c, new Color(0.5f, 0.2f, 0.16f)));
                    C(g, "Post_Beacon", 5f, 28.4f, 2f, 0.7f, 0.7f, Glow(c, new Color(1f, 0.2f, 0.15f), 3f));
                    Label(g, "TRADING POST", new Vector3(0f, 5f, -4.7f), 0.35f, new Color(1f, 0.9f, 0.7f), 180f);
                    break;
            }
        }

        private static void BuildSaguaro(Ctx c, Transform g, float x, float baseY, float z)
        {
            Material cac = Mat(c, new Color(0.22f, 0.46f, 0.24f), 0.0f, 0.2f);
            C(g, "Saguaro_Trunk", x, baseY, z, 1.3f, 8f, cac);
            C(g, "Saguaro_ArmL_Out", x - 1.6f, baseY + 3f, z, 0.9f, 0.9f, cac);
            C(g, "Saguaro_ArmL_Up", x - 2.0f, baseY + 3f, z, 0.9f, 3.4f, cac);
            C(g, "Saguaro_ArmR_Out", x + 1.6f, baseY + 4.5f, z, 0.9f, 0.9f, cac);
            C(g, "Saguaro_ArmR_Up", x + 2.0f, baseY + 4.5f, z, 0.9f, 2.6f, cac);
        }

        // --- Millport: harbor + brick
        private static void LandmarkMillport(Ctx c, Transform g, int i)
        {
            Material brick = MatTex(c, new Color(0.50f, 0.25f, 0.20f), TownSurface.Brick, 2.5f, 0.04f, 0.2f);
            Material white = MatTex(c, new Color(0.92f, 0.93f, 0.92f), TownSurface.Stone, 2f, 0.05f, 0.4f);
            Material red = Mat(c, new Color(0.78f, 0.16f, 0.14f));
            Material steel = MatTex(c, new Color(0.30f, 0.36f, 0.40f), TownSurface.Corrugated, 2.5f, 0.5f, 0.4f);
            Material orange = Mat(c, new Color(0.84f, 0.34f, 0.12f), 0.4f, 0.4f);
            Material beam = Glow(c, new Color(1f, 0.95f, 0.7f), 3f);
            switch (i % 5)
            {
                case 0: // lighthouse
                    Taper(g, "Lighthouse_Shaft", 0f, 0f, 0f, 7f, 4.2f, 26f, 6, white);
                    C(g, "Lighthouse_Band1", 0f, 7f, 0f, 6.1f, 3.5f, red);
                    C(g, "Lighthouse_Band2", 0f, 16f, 0f, 5.0f, 3.5f, red);
                    C(g, "Lighthouse_Gallery", 0f, 26f, 0f, 6f, 0.5f, steel);
                    C(g, "Lighthouse_Lamp", 0f, 26.5f, 0f, 3f, 3f, beam);
                    C(g, "Lighthouse_Roof", 0f, 29.5f, 0f, 3.8f, 1f, red);
                    B(g, "Lighthouse_Keeper", 6f, 0f, 0f, 6f, 4f, 5f, brick, true);
                    break;
                case 1: // brick clock tower
                    B(g, "Clock_Shaft", 0f, 0f, 0f, 7f, 24f, 7f, brick, true);
                    B(g, "Clock_Cornice", 0f, 24f, 0f, 8f, 1.2f, 8f, white);
                    B(g, "Clock_Belfry", 0f, 25.2f, 0f, 5.5f, 4f, 5.5f, brick);
                    Gable(g, "Clock_Roof", 0f, 29.2f, 0f, 6.5f, 6.5f, 4f, steel, 0f);
                    C(g, "Clock_Face_Z", 0f, 17f, -3.6f, 4.4f, 0.2f, white).transform.localEulerAngles = new Vector3(90f, 0f, 0f);
                    B(g, "Clock_Hand", 0f, 17f, -3.75f, 0.2f, 1.7f, 0.1f, steel);
                    break;
                case 2: // gantry crane
                    BuildPortCrane(c, g, orange, steel, 0f, 0f, 0.9f);
                    break;
                case 3: // fish market with anchor sign
                    B(g, "Market_Hall", 0f, 0f, 0f, 16f, 6f, 10f, brick, true);
                    Gable(g, "Market_Roof", 0f, 6f, 0f, 16f, 10f, 3f, steel, 90f);
                    C(g, "Anchor_Post", 0f, 6f, -5.4f, 0.4f, 6f, steel);
                    B(g, "Anchor_Bar", 0f, 10.5f, -5.4f, 3f, 0.4f, 0.4f, orange);
                    B(g, "Anchor_Shank", 0f, 8f, -5.4f, 0.4f, 3.5f, 0.4f, orange);
                    Label(g, "FISH MARKET", new Vector3(0f, 4.4f, -5.2f), 0.3f, new Color(1f, 0.95f, 0.85f), 180f);
                    break;
                default: // cannery stack
                    B(g, "Cannery_Hall", 0f, 0f, 0f, 18f, 9f, 11f, brick, true);
                    C(g, "Cannery_Stack", 6f, 9f, 2f, 3.4f, 24f, brick);
                    C(g, "Cannery_Stack_Cap", 6f, 31f, 2f, 3.8f, 2f, white);
                    B(g, "Cannery_Roof", 0f, 9f, 0f, 18.6f, 0.5f, 11.6f, steel);
                    Label(g, "MILLPORT CANNERY", new Vector3(0f, 7f, -5.7f), 0.28f, new Color(0.95f, 0.85f, 0.7f), 180f);
                    break;
            }
        }

        // --- St. Jude Parish: bayou
        private static void LandmarkBayou(Ctx c, Transform g, int i)
        {
            Material wood = MatTex(c, new Color(0.36f, 0.26f, 0.17f), TownSurface.Wood, 2f);
            Material woodL = MatTex(c, new Color(0.56f, 0.46f, 0.32f), TownSurface.Wood, 2f);
            Material white = MatTex(c, new Color(0.88f, 0.88f, 0.82f), TownSurface.Siding, 2.5f);
            Material tin = MatTex(c, new Color(0.46f, 0.30f, 0.24f), TownSurface.Corrugated, 2.5f, 0.4f, 0.3f);
            Material moss = Mat(c, new Color(0.56f, 0.64f, 0.46f));
            Material leaf = Mat(c, new Color(0.10f, 0.26f, 0.14f));
            Material win = Glow(c, new Color(1f, 0.80f, 0.42f), 1.8f);
            switch (i % 5)
            {
                case 0: // church with tall steeple
                    B(g, "Church_Nave", 0f, 0f, 0f, 10f, 8f, 15f, white, true);
                    Gable(g, "Church_Roof", 0f, 8f, 0f, 10f, 15f, 3.5f, tin, 0f);
                    B(g, "Steeple_Base", 0f, 0f, -6f, 5f, 12f, 5f, white, true);
                    Taper(g, "Steeple_Spire", 0f, 12f, -6f, 4f, 0.4f, 14f, 6, tin);
                    B(g, "Steeple_Cross_V", 0f, 26f, -6f, 0.3f, 2.4f, 0.3f, white);
                    B(g, "Steeple_Cross_H", 0f, 27.4f, -6f, 1.4f, 0.3f, 0.3f, white);
                    Windows(g, 0f, 2.5f, -8.55f, 3f, 4f, 1, 2, win, -1f);
                    Label(g, "ST. JUDE PARISH", new Vector3(0f, 9f, -8.7f), 0.22f, new Color(0.95f, 0.95f, 0.85f), 180f);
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
                        Windows(g, x, 4.4f, z - 2.65f, 4f, 1.6f, 1, 2, win, -1f);
                    }
                    break;
                case 2: // paddle steamer on a bayou pool
                    C(g, "Pool", 0f, -0.02f, 0f, 24f, 0.1f, Mat(c, new Color(0.10f, 0.22f, 0.20f), 0.2f, 0.9f));
                    B(g, "Steamer_Hull", 0f, 0.1f, 0f, 6f, 1.6f, 15f, white, true);
                    B(g, "Steamer_Deck", 0f, 1.7f, 0f, 5f, 2.6f, 11f, woodL);
                    B(g, "Steamer_Pilot", 0f, 4.3f, -1f, 3.4f, 2f, 4f, white);
                    C(g, "Steamer_StackL", -1.4f, 4.3f, 3.5f, 0.9f, 5f, Mat(c, new Color(0.12f, 0.12f, 0.13f)));
                    C(g, "Steamer_StackR", 1.4f, 4.3f, 3.5f, 0.9f, 5f, Mat(c, new Color(0.12f, 0.12f, 0.13f)));
                    GameObject wheel = C(g, "Steamer_PaddleWheel", 0f, 0.6f, 7.8f, 5.2f, 5.6f, Mat(c, new Color(0.62f, 0.14f, 0.12f)));
                    wheel.transform.localEulerAngles = new Vector3(0f, 0f, 90f);
                    wheel.transform.localPosition = new Vector3(0f, 2.7f, 8.4f);
                    break;
                case 3: // great mossy live oak
                    C(g, "Oak_Trunk", 0f, 0f, 0f, 3.6f, 9f, Mat(c, new Color(0.24f, 0.18f, 0.12f)), true);
                    S(g, "Oak_Canopy", 0f, 12f, 0f, 22f, leaf);
                    S(g, "Oak_CanopyL", -8f, 10f, 2f, 14f, leaf);
                    S(g, "Oak_CanopyR", 8f, 10.5f, -2f, 14f, leaf);
                    for (int k = 0; k < 14; k++)
                    {
                        float a = k / 14f * 6.2831f;
                        float len = 4f + H(k, i, c.seed) * 5f;
                        B(g, "Spanish_Moss", Mathf.Cos(a) * 9f, 11f - len, Mathf.Sin(a) * 9f, 0.6f, len, 0.6f, moss);
                    }
                    break;
                default: // crawfish shack + giant crawfish sign
                    B(g, "Shack", 0f, 0f, 0f, 9f, 4.5f, 7f, woodL, true);
                    Gable(g, "Shack_Roof", 0f, 4.5f, 0f, 9.4f, 7f, 2f, tin, 90f);
                    C(g, "Sign_Pole", 6f, 0f, 0f, 0.4f, 9f, wood);
                    Material cray = Glow(c, new Color(0.95f, 0.22f, 0.12f), 1.6f);
                    B(g, "Crawfish_Body", 6f, 9f, 0f, 1.6f, 1.2f, 3.4f, cray);
                    B(g, "Crawfish_ClawL", 5f, 9.4f, -2f, 0.6f, 0.6f, 1.6f, cray);
                    B(g, "Crawfish_ClawR", 7f, 9.4f, -2f, 0.6f, 0.6f, 1.6f, cray);
                    Label(g, "CRAWFISH", new Vector3(0f, 3.3f, -3.6f), 0.28f, new Color(1f, 0.9f, 0.6f), 180f);
                    break;
            }
        }

        // --- Timberline: lumber
        private static void LandmarkTimber(Ctx c, Transform g, int i)
        {
            Material log = MatTex(c, new Color(0.40f, 0.25f, 0.14f), TownSurface.Wood, 2f, 0.02f, 0.15f);
            Material logL = MatTex(c, new Color(0.58f, 0.40f, 0.24f), TownSurface.Wood, 2f, 0.02f, 0.15f);
            Material bark = Mat(c, new Color(0.28f, 0.18f, 0.11f));
            Material roof = MatTex(c, new Color(0.20f, 0.22f, 0.20f), TownSurface.Shingle, 2.5f, 0.2f, 0.3f);
            Material tin = MatTex(c, new Color(0.50f, 0.52f, 0.54f), TownSurface.Corrugated, 2.5f, 0.5f, 0.4f);
            Material pine = Mat(c, new Color(0.08f, 0.26f, 0.14f));
            Material win = Glow(c, new Color(1f, 0.78f, 0.4f), 1.8f);
            switch (i % 5)
            {
                case 0: // great log lodge
                    for (int k = 0; k < 7; k++)
                        B(g, "Lodge_LogCourse", 0f, k * 1.1f, 0f, 16f, 1.0f, 10f, k % 2 == 0 ? log : logL, k == 0);
                    Gable(g, "Lodge_Roof", 0f, 7.7f, 0f, 16.8f, 10f, 4.5f, roof, 90f);
                    B(g, "Lodge_Chimney", 6f, 0f, 1f, 2.4f, 12f, 2.4f, Mat(c, new Color(0.42f, 0.40f, 0.38f)));
                    Windows(g, 0f, 2f, -5.1f, 10f, 3f, 1, 4, win, -1f);
                    Label(g, "TIMBERLINE LODGE", new Vector3(0f, 6.6f, -5.3f), 0.25f, new Color(1f, 0.9f, 0.7f), 180f);
                    break;
                case 1: // sawmill with log pile + saw blade
                    B(g, "Mill_Shed", 0f, 0f, 0f, 16f, 7f, 10f, tin, true);
                    Gable(g, "Mill_Roof", 0f, 7f, 0f, 16.6f, 10f, 2.4f, roof, 90f);
                    C(g, "Mill_Stack", 6f, 7f, 2f, 1.6f, 9f, Mat(c, new Color(0.2f, 0.2f, 0.2f)));
                    GameObject blade = C(g, "Saw_Blade", -10f, 0f, 0f, 5f, 0.25f, Mat(c, new Color(0.78f, 0.80f, 0.82f), 0.8f, 0.8f));
                    blade.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
                    blade.transform.localPosition = new Vector3(-10f, 3.2f, 0f);
                    B(g, "Saw_Stand", -10f, 0f, 0f, 1f, 0.8f, 0.6f, bark);
                    for (int r = 0; r < 4; r++)
                        for (int k = 0; k < 5 - r; k++)
                        {
                            GameObject lg = C(g, "Log", 10f + k * 1.2f + r * 0.6f, 0f, 6f, 1.1f, 7f, bark);
                            lg.transform.localEulerAngles = new Vector3(0f, 0f, 90f);
                            lg.transform.localPosition = new Vector3(0f, 0.55f + r * 1.0f, 6f + k * 1.1f + r * 0.55f) + new Vector3(-9f, 0f, 0f);
                        }
                    Label(g, "SAWMILL", new Vector3(0f, 5.4f, -5.2f), 0.4f, new Color(1f, 0.9f, 0.7f), 180f);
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
                    Windows(g, 0f, 18.4f, -3.25f, 5f, 1.6f, 1, 3, win, -1f);
                    break;
                case 3: // giant axe in a stump monument
                    C(g, "Stump", 0f, 0f, 0f, 7f, 3f, bark, true);
                    C(g, "Stump_Rings", 0f, 3f, 0f, 6.4f, 0.1f, logL);
                    B(g, "Axe_Handle", 0f, 3f, 0f, 0.7f, 13f, 0.7f, log);
                    B(g, "Axe_Head", 1.8f, 12f, 0f, 3.8f, 2.6f, 0.5f, Mat(c, new Color(0.70f, 0.72f, 0.76f), 0.85f, 0.7f));
                    Label(g, "LUMBER CAPITAL", new Vector3(0f, 6f, -4f), 0.22f, new Color(1f, 0.9f, 0.7f), 180f);
                    break;
                default: // log arch + tall pine grove
                    B(g, "Arch_PostL", -5f, 0f, 0f, 1.6f, 9f, 1.6f, log, true);
                    B(g, "Arch_PostR", 5f, 0f, 0f, 1.6f, 9f, 1.6f, log, true);
                    B(g, "Arch_Beam", 0f, 9f, 0f, 13f, 1.6f, 1.8f, logL);
                    for (int k = 0; k < 5; k++)
                        BuildPine(g, -6f + k * 3f, 7f + (k % 2) * 3f, 16f + k * 2f, bark, pine);
                    Label(g, "TIMBERLINE", new Vector3(0f, 10.2f, -1.1f), 0.5f, new Color(1f, 0.9f, 0.7f), 180f);
                    break;
            }
        }

        // --- Cedar Crest: wealthy hills
        private static void LandmarkCedar(Ctx c, Transform g, int i)
        {
            Material cream = MatTex(c, new Color(0.96f, 0.93f, 0.84f), TownSurface.Stucco, 1.5f, 0.04f, 0.35f);
            Material marble = MatTex(c, new Color(0.92f, 0.92f, 0.90f), TownSurface.Stone, 2f, 0.1f, 0.6f);
            Material tile = MatTex(c, new Color(0.72f, 0.30f, 0.20f), TownSurface.Shingle, 2.5f);
            Material gold = Mat(c, new Color(0.88f, 0.70f, 0.22f), 0.8f, 0.8f);
            Material water = Mat(c, new Color(0.20f, 0.62f, 0.82f), 0.1f, 0.95f);
            Material hedge = Mat(c, new Color(0.12f, 0.38f, 0.16f));
            Material sand = Mat(c, new Color(0.90f, 0.84f, 0.62f));
            Material turf = Mat(c, new Color(0.30f, 0.62f, 0.26f), 0.0f, 0.15f);
            Material win = Glow(c, new Color(1f, 0.9f, 0.66f), 1.6f);
            switch (i % 5)
            {
                case 0: // country club with columns
                    B(g, "Club_Hall", 0f, 0f, 0f, 18f, 8f, 11f, cream, true);
                    Gable(g, "Club_Roof", 0f, 8f, 0f, 18.6f, 11f, 3f, tile, 90f);
                    for (int k = 0; k < 6; k++)
                        C(g, "Club_Column", -7.5f + k * 3f, 0f, -6.4f, 0.9f, 8f, marble);
                    B(g, "Club_Pediment", 0f, 8f, -6.4f, 17f, 0.8f, 2.4f, marble);
                    Windows(g, 0f, 2.5f, -5.55f, 14f, 3.5f, 1, 5, win, -1f);
                    Label(g, "CEDAR CREST COUNTRY CLUB", new Vector3(0f, 9.4f, -6.9f), 0.2f, new Color(0.88f, 0.70f, 0.22f), 180f);
                    break;
                case 1: // tiered fountain
                    C(g, "Fountain_Basin", 0f, 0f, 0f, 16f, 1.2f, marble, true);
                    C(g, "Fountain_Water", 0f, 1.0f, 0f, 14.6f, 0.2f, water);
                    C(g, "Fountain_Tier1", 0f, 1.2f, 0f, 7f, 2.2f, marble);
                    C(g, "Fountain_Tier1w", 0f, 3.2f, 0f, 6.2f, 0.2f, water);
                    C(g, "Fountain_Tier2", 0f, 3.4f, 0f, 3.2f, 2.4f, marble);
                    S(g, "Fountain_Orb", 0f, 6.8f, 0f, 2.4f, gold);
                    Material jet = Glow(c, new Color(0.7f, 0.95f, 1f), 1.4f);
                    C(g, "Fountain_Jet", 0f, 7.9f, 0f, 0.4f, 4f, jet);
                    break;
                case 2: // grand villa with red tile roof
                    B(g, "Villa_Main", 0f, 0f, 0f, 18f, 7f, 10f, cream, true);
                    B(g, "Villa_Wing", -11f, 0f, 2f, 7f, 5.5f, 9f, cream, true);
                    Gable(g, "Villa_Roof", 0f, 7f, 0f, 18.6f, 10f, 3.4f, tile, 90f);
                    Gable(g, "Villa_WingRoof", -11f, 5.5f, 2f, 7.6f, 9f, 2.6f, tile, 90f);
                    B(g, "Villa_Tower", 7f, 0f, -3f, 5f, 12f, 5f, cream);
                    Taper(g, "Villa_TowerCap", 7f, 12f, -3f, 6f, 0.4f, 4f, 4, tile);
                    Windows(g, 0f, 1.8f, -5.05f, 14f, 4f, 1, 5, win, -1f);
                    for (int k = 0; k < 6; k++)
                        S(g, "Villa_Hedge", -8f + k * 3.2f, 0.9f, -8.5f, 2.2f, hedge);
                    break;
                case 3: // golf green with flag, bunker, cart
                    C(g, "Green", 0f, 0f, 0f, 22f, 0.12f, turf);
                    C(g, "Bunker", 7f, 0.12f, 3f, 7f, 0.05f, sand);
                    C(g, "Flag_Pole", -2f, 0.12f, 1f, 0.15f, 6f, Mat(c, Color.white));
                    B(g, "Flag", -1.3f, 5.2f, 1f, 1.4f, 0.9f, 0.05f, Mat(c, new Color(0.95f, 0.15f, 0.15f)));
                    C(g, "Hole", -2f, 0.125f, 1f, 0.5f, 0.02f, Mat(c, Color.black));
                    B(g, "Cart_Body", -6f, 0.4f, -5f, 2.6f, 1f, 1.4f, Mat(c, Color.white));
                    B(g, "Cart_Roof", -6f, 2.4f, -5f, 2.8f, 0.12f, 1.5f, Mat(c, Color.white));
                    B(g, "Cart_Post", -7.2f, 1.4f, -5.6f, 0.1f, 1f, 0.1f, Mat(c, Color.white));
                    B(g, "Cart_Post", -4.8f, 1.4f, -5.6f, 0.1f, 1f, 0.1f, Mat(c, Color.white));
                    break;
                default: // gazebo + clock + gold gates
                    C(g, "Gazebo_Floor", 0f, 0f, 0f, 10f, 0.6f, marble, true);
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k / 8f * 6.2831f;
                        C(g, "Gazebo_Post", Mathf.Cos(a) * 4.4f, 0.6f, Mathf.Sin(a) * 4.4f, 0.35f, 4.6f, cream);
                    }
                    Taper(g, "Gazebo_Roof", 0f, 5.2f, 0f, 11f, 0.8f, 3f, 4, tile);
                    S(g, "Gazebo_Finial", 0f, 8.6f, 0f, 0.8f, gold);
                    B(g, "Gate_PillarL", -7f, 0f, -9f, 1.6f, 5f, 1.6f, marble, true);
                    B(g, "Gate_PillarR", 7f, 0f, -9f, 1.6f, 5f, 1.6f, marble, true);
                    S(g, "Gate_OrbL", -7f, 5.5f, -9f, 1.4f, gold);
                    S(g, "Gate_OrbR", 7f, 5.5f, -9f, 1.4f, gold);
                    break;
            }
        }

        // --- Caldera: volcanic
        private static void LandmarkCaldera(Ctx c, Transform g, int i)
        {
            Material rock = MatTex(c, new Color(0.08f, 0.07f, 0.08f), TownSurface.Stone, 2f, 0.3f, 0.35f);
            Material rock2 = MatTex(c, new Color(0.16f, 0.13f, 0.13f), TownSurface.Stone, 2f, 0.2f, 0.3f);
            Material lava = Glow(c, new Color(1f, 0.38f, 0.08f), 3f);
            Material steam = Mat(c, new Color(0.82f, 0.82f, 0.84f), 0f, 0.1f);
            Material steel = MatTex(c, new Color(0.40f, 0.42f, 0.46f), TownSurface.Corrugated, 2.5f, 0.6f, 0.4f);
            Material win = Glow(c, new Color(1f, 0.55f, 0.2f), 1.8f);
            switch (i % 5)
            {
                case 0: // geothermal vent field
                    for (int k = 0; k < 5; k++)
                    {
                        float x = (k - 2) * 4.6f;
                        float z = (k % 2) * 3.4f;
                        Taper(g, "Vent_Cone", x, 0f, z, 3.4f, 1.2f, 2.2f, 3, rock2);
                        for (int s = 0; s < 4; s++)
                            S(g, "Vent_Steam", x, 3.2f + s * 2.4f, z, 1.6f + s * 0.9f, steam);
                        C(g, "Vent_Glow", x, 2.1f, z, 1f, 0.15f, lava);
                    }
                    break;
                case 1: // obsidian spire
                    Taper(g, "Obsidian_Spire", 0f, 0f, 0f, 8f, 0.6f, 30f, 9, Mat(c, new Color(0.04f, 0.04f, 0.07f), 0.9f, 0.95f));
                    for (int k = 0; k < 4; k++)
                        Taper(g, "Obsidian_Shard", -5f + k * 3.4f, 0f, 3f, 3f, 0.3f, 9f + k * 2f, 4, Mat(c, new Color(0.04f, 0.04f, 0.07f), 0.9f, 0.95f));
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
                    {
                        Taper(g, "Cooling_Tower", -5f + k * 11f, 0f, 0f, 9f, 6f, 15f, 5, Mat(c, new Color(0.46f, 0.44f, 0.42f)));
                        for (int s = 0; s < 3; s++)
                            S(g, "Plant_Steam", -5f + k * 11f, 17f + s * 3.2f, 0f, 4f + s * 1.8f, steam);
                    }
                    B(g, "Plant_Hall", 0f, 0f, 9f, 20f, 6f, 7f, steel, true);
                    B(g, "Plant_Pipe", 0f, 6f, 9f, 18f, 0.9f, 0.9f, Mat(c, new Color(0.78f, 0.36f, 0.14f), 0.5f, 0.4f));
                    Windows(g, 0f, 2f, 5.4f, 14f, 2.4f, 1, 5, win, 1f);
                    Label(g, "CALDERA GEOTHERMAL", new Vector3(0f, 5f, 5.3f), 0.2f, new Color(1f, 0.7f, 0.4f), 0f);
                    break;
                default: // observatory dome
                    B(g, "Obs_Base", 0f, 0f, 0f, 12f, 6f, 12f, rock2, true);
                    S(g, "Obs_Dome", 0f, 6f, 0f, 11f, steel);
                    B(g, "Obs_Slit", 0f, 6.4f, -2.8f, 1.2f, 5f, 0.4f, win);
                    B(g, "Obs_Scope", 0f, 9.4f, -3.6f, 0.8f, 0.8f, 4f, rock);
                    break;
            }
        }

        // --- New York
        private static void LandmarkNewYork(Ctx c, Transform g, int i)
        {
            Material stone = MatTex(c, new Color(0.62f, 0.60f, 0.56f), TownSurface.Stone, 2f, 0.2f, 0.4f);
            Material deco = MatTex(c, new Color(0.70f, 0.68f, 0.62f), TownSurface.Concrete, 2f, 0.3f, 0.5f);
            Material glass = Mat(c, new Color(0.14f, 0.24f, 0.36f), 0.75f, 0.9f);
            Material steel = MatTex(c, new Color(0.40f, 0.42f, 0.46f), TownSurface.Corrugated, 2.5f, 0.6f, 0.4f);
            Material brown = MatTex(c, new Color(0.46f, 0.26f, 0.20f), TownSurface.Brick, 2.5f);
            Material win = Glow(c, new Color(1f, 0.84f, 0.52f), 1.8f);
            Material pink = Glow(c, new Color(1f, 0.2f, 0.6f), 2.4f);
            Material cyan = Glow(c, new Color(0.2f, 0.9f, 1f), 2.4f);
            Material yellow = Glow(c, new Color(1f, 0.85f, 0.15f), 2.2f);
            Material green = Glow(c, new Color(0.2f, 1f, 0.4f), 2.2f);
            switch (i % 5)
            {
                case 0: // art-deco stepped spire
                    B(g, "Deco_Base", 0f, 0f, 0f, 16f, 22f, 16f, deco, true);
                    B(g, "Deco_Step1", 0f, 22f, 0f, 12f, 18f, 12f, deco);
                    B(g, "Deco_Step2", 0f, 40f, 0f, 8f, 16f, 8f, deco);
                    B(g, "Deco_Step3", 0f, 56f, 0f, 5f, 10f, 5f, deco);
                    Taper(g, "Deco_Spire", 0f, 66f, 0f, 3f, 0.3f, 16f, 5, steel);
                    for (int k = 0; k < 6; k++)
                        B(g, "Deco_WinBand", 0f, 4f + k * 3.4f, -8.05f, 11f, 1.8f, 0.1f, win);
                    C(g, "Deco_Beacon", 0f, 82f, 0f, 0.8f, 0.8f, Glow(c, new Color(1f, 0.2f, 0.15f), 3f));
                    break;
                case 1: // times-square billboard cluster
                    B(g, "Billboard_Podium", 0f, 0f, 0f, 14f, 5f, 8f, brown, true);
                    B(g, "Billboard_Frame", 0f, 5f, -3f, 15f, 11f, 0.6f, Mat(c, new Color(0.08f, 0.08f, 0.1f)));
                    B(g, "Billboard_PanelA", -4f, 6f, -3.4f, 6f, 4.4f, 0.2f, pink);
                    B(g, "Billboard_PanelB", 4f, 6f, -3.4f, 6f, 4.4f, 0.2f, cyan);
                    B(g, "Billboard_PanelC", 0f, 11f, -3.4f, 13f, 4f, 0.2f, yellow);
                    B(g, "Billboard_Brace", 0f, 5f, 0f, 1f, 11f, 3f, steel);
                    Label(g, "NEW YORK  NEVER SLEEPS", new Vector3(0f, 13.4f, -3.8f), 0.4f, Color.black, 180f);
                    break;
                case 2: // subway entrance + steam stack
                    BuildSubwayEntrance(c, g, 0f, 0f, 0f, steel, green);
                    B(g, "Station_Kiosk", 8f, 0f, 0f, 5f, 3.4f, 4f, brown, true);
                    BuildSteamStack(c, g, -6f, 0f, 3f);
                    BuildSteamStack(c, g, 6f, 0f, 6f);
                    break;
                case 3: // brownstone row with rooftop water tower
                    for (int k = 0; k < 4; k++)
                    {
                        B(g, "Brownstone", -9f + k * 6.2f, 0f, 0f, 6f, 13f + (k % 2) * 2f, 11f, k % 2 == 0 ? brown : Mat(c, new Color(0.56f, 0.34f, 0.26f)), true);
                        B(g, "Brownstone_Cornice", -9f + k * 6.2f, 13f + (k % 2) * 2f, 0f, 6.4f, 0.8f, 11.4f, deco);
                        B(g, "Brownstone_Stoop", -9f + k * 6.2f, 0f, -6.2f, 2.6f, 1.2f, 1.8f, stone);
                        Windows(g, -9f + k * 6.2f, 3f, -5.55f, 4.6f, 9f, 3, 2, win, -1f);
                    }
                    for (int k = 0; k < 4; k++)
                        B(g, "WaterTower_Leg", -9f + (k % 2) * 2.2f, 15f, -1f + (k / 2) * 2.2f, 0.25f, 3f, 0.25f, steel);
                    C(g, "WaterTower_Tank", -7.9f, 18f, 0f, 3.4f, 3.6f, Mat(c, new Color(0.42f, 0.28f, 0.18f)));
                    Taper(g, "WaterTower_Cap", -7.9f, 21.6f, 0f, 3.6f, 0.4f, 1.6f, 3, Mat(c, new Color(0.3f, 0.2f, 0.14f)));
                    break;
                default: // supertall glass tower with helipad + crown light
                    B(g, "Super_Base", 0f, 0f, 0f, 16f, 30f, 16f, glass, true);
                    B(g, "Super_Mid", 0f, 30f, 0f, 12f, 40f, 12f, glass);
                    B(g, "Super_Top", 0f, 70f, 0f, 8f, 24f, 8f, glass);
                    B(g, "Super_Helipad", 0f, 94f, 0f, 9f, 0.5f, 9f, Mat(c, new Color(0.2f, 0.2f, 0.22f)));
                    C(g, "Super_H", 0f, 94.5f, 0f, 5f, 0.05f, yellow);
                    for (int k = 0; k < 10; k++)
                        B(g, "Super_WinBand", 0f, 4f + k * 9f, -8.05f, 13f, 1.6f, 0.1f, k % 3 == 0 ? cyan : win);
                    C(g, "Super_Antenna", 0f, 94.5f, 3.5f, 0.6f, 16f, steel);
                    break;
            }
        }

        private static void BuildSubwayEntrance(Ctx c, Transform g, float x, float baseY, float z, Material steel, Material greenLamp)
        {
            Material rail = Mat(c, new Color(0.08f, 0.2f, 0.12f), 0.4f, 0.4f);
            Material dark = Mat(c, new Color(0.05f, 0.05f, 0.06f));
            B(g, "Subway_Floor", x, baseY, z, 4f, 0.2f, 4.6f, dark, false);
            B(g, "Subway_RailL", x - 1.9f, baseY, z, 0.2f, 1.1f, 4.6f, rail);
            B(g, "Subway_RailR", x + 1.9f, baseY, z, 0.2f, 1.1f, 4.6f, rail);
            B(g, "Subway_Void", x, baseY + 0.05f, z, 3.4f, 0.1f, 4f, Mat(c, Color.black));
            C(g, "Subway_PostL", x - 1.9f, baseY, z - 2.2f, 0.2f, 3.4f, rail);
            C(g, "Subway_PostR", x + 1.9f, baseY, z - 2.2f, 0.2f, 3.4f, rail);
            S(g, "Subway_GlobeL", x - 1.9f, baseY + 3.6f, z - 2.2f, 0.7f, greenLamp);
            S(g, "Subway_GlobeR", x + 1.9f, baseY + 3.6f, z - 2.2f, 0.7f, greenLamp);
            Label(g, "SUBWAY", new Vector3(x, baseY + 4.5f, z - 2.2f), 0.2f, new Color(0.9f, 1f, 0.9f), 180f);
        }

        private static void BuildSteamStack(Ctx c, Transform g, float x, float baseY, float z)
        {
            Material stripe = Mat(c, new Color(0.9f, 0.4f, 0.1f), 0.2f, 0.4f);
            Material steam = Mat(c, new Color(0.9f, 0.9f, 0.92f), 0f, 0.1f);
            C(g, "Steam_Stack", x, baseY, z, 0.9f, 3.4f, stripe);
            C(g, "Steam_Stack_Stripe", x, baseY + 2.4f, z, 0.95f, 0.5f, Mat(c, Color.white));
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
                        else if (i == 1) SigWaterTower(c, g, new Color(0.80f, 0.55f, 0.36f), TownSurface.Stucco, new Color(0.34f, 0.22f, 0.14f), "RED MESA", 15f);
                        else SigMesaMotelSign(c, g);
                        break;
                    case Theme.Millport:
                        if (i == 0) SigMillportFoundry(c, g);
                        else if (i == 1) SigGrainSilo(c, g);
                        else SigMillportDockCrane(c, g);
                        break;
                    case Theme.StJude:
                        if (i == 0) SigStJudeCathedral(c, g);
                        else if (i == 1) SigWaterTower(c, g, new Color(0.40f, 0.28f, 0.18f), TownSurface.Wood, new Color(0.22f, 0.30f, 0.18f), "ST. JUDE", 12f);
                        else SigStJudeTownHall(c, g);
                        break;
                    case Theme.Timberline:
                        if (i == 0) SigTimberMill(c, g);
                        else if (i == 1) SigRailDepot(c, g);
                        else if (i == 2) SigWaterTower(c, g, new Color(0.44f, 0.30f, 0.18f), TownSurface.Wood, new Color(0.20f, 0.24f, 0.22f), "TIMBERLINE", 16f);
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
                        else SigWaterTower(c, g, new Color(0.40f, 0.28f, 0.18f), TownSurface.Wood, new Color(0.22f, 0.30f, 0.18f), "TOWN SQUARE", 14f);
                        break;
                }
            }
        }

        // --- shared: classic elevated wooden/steel water tower
        private static void SigWaterTower(Ctx c, Transform g, Color tankCol, TownSurface tankSurf, Color roofCol, string label, float tankTopY)
        {
            Material tank = MatTex(c, tankCol, tankSurf, 2f, 0.04f, 0.25f);
            Material leg = MatTex(c, new Color(0.30f, 0.24f, 0.18f), TownSurface.Wood, 2f);
            Material roof = MatTex(c, roofCol, TownSurface.Corrugated, 2.5f, 0.35f, 0.35f);
            Material steel = Mat(c, new Color(0.30f, 0.32f, 0.34f), 0.6f, 0.4f);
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
            C(g, "WT_ConeBase", 0f, legH + 5.6f, 0f, 8.3f, 0.32f, roof);
            C(g, "WT_ConeMid", 0f, legH + 6.24f, 0f, 5.8f, 0.48f, roof);
            C(g, "WT_ConeTop", 0f, legH + 7.2f, 0f, 2.8f, 0.42f, roof);
            C(g, "WT_Finial", 0f, legH + 8.04f, 0f, 0.22f, 0.7f, steel);
            Label(g, label, new Vector3(0f, legH + 2.6f, -3.9f), 0.34f, new Color(1f, 0.94f, 0.82f), 180f);
        }

        // --- Red Mesa: adobe mission, water tower, googie motel sign
        private static void SigMesaMission(Ctx c, Transform g)
        {
            Material adobe = MatTex(c, new Color(0.82f, 0.58f, 0.38f), TownSurface.Stucco, 1.5f, 0.02f, 0.1f);
            Material adobeD = MatTex(c, new Color(0.64f, 0.40f, 0.26f), TownSurface.Stucco, 1.5f, 0.02f, 0.1f);
            Material stone = MatTex(c, new Color(0.74f, 0.62f, 0.46f), TownSurface.Stone, 2f);
            Material wood = MatTex(c, new Color(0.36f, 0.23f, 0.14f), TownSurface.Wood, 2f);
            Material win = Glow(c, new Color(1f, 0.74f, 0.38f), 1.9f);
            B(g, "Mission_Nave", 0f, 0f, 1.5f, 11.5f, 7.5f, 13f, adobe, true);
            B(g, "Mission_Espadana", 0f, 0f, -5.2f, 7.4f, 11.5f, 1.6f, adobe, false);
            B(g, "Mission_BellArchL", -1.6f, 6.6f, -6.06f, 1.5f, 2.4f, 0.3f, adobeD);
            B(g, "Mission_BellArchR", 1.6f, 6.6f, -6.06f, 1.5f, 2.4f, 0.3f, adobeD);
            B(g, "Mission_BellL", -1.6f, 7.0f, -6.20f, 0.8f, 1.0f, 0.16f, wood);
            B(g, "Mission_BellR", 1.6f, 7.0f, -6.20f, 0.8f, 1.0f, 0.16f, wood);
            B(g, "Mission_CrossV", 0f, 9.2f, -6.05f, 0.4f, 3.0f, 0.4f, wood);
            B(g, "Mission_CrossH", 0f, 10.8f, -6.05f, 1.8f, 0.4f, 0.4f, wood);
            B(g, "Mission_Door", 0f, 0f, -6.08f, 2.6f, 4.0f, 0.22f, wood);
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
            B(g, "Mission_LancetL", -2.6f, 1.6f, -6.10f, 1.2f, 1.6f, 0.14f, win);
            B(g, "Mission_LancetR", 2.6f, 1.6f, -6.10f, 1.2f, 1.6f, 0.14f, win);
            Label(g, "MISSION SAN MESA", new Vector3(0f, 7.6f, -6.24f), 0.18f, new Color(1f, 0.88f, 0.68f), 180f);
        }

        private static void SigMesaMotelSign(Ctx c, Transform g)
        {
            Material stucco = MatTex(c, new Color(0.86f, 0.78f, 0.62f), TownSurface.Stucco, 1.5f);
            Material teal = Mat(c, new Color(0.20f, 0.62f, 0.60f), 0.2f, 0.4f);
            Material red = MatTex(c, new Color(0.74f, 0.24f, 0.16f), TownSurface.Stucco, 1.5f);
            Material neon = Glow(c, new Color(1f, 0.72f, 0.22f), 2.6f);
            Material neonPink = Glow(c, new Color(1f, 0.30f, 0.46f), 2.4f);
            B(g, "MotelSign_Plinth", 0f, 0f, 0f, 3.4f, 1.0f, 2.6f, stucco, true);
            B(g, "MotelSign_Shaft", 0f, 1.0f, 0f, 1.35f, 7.4f, 1.35f, teal, true);
            Prim(PrimitiveType.Cube, g, "MotelSign_BarL", new Vector3(-1.35f, 8.5f, 0f), new Vector3(3.0f, 0.55f, 0.5f), red, false, new Vector3(0f, 0f, 14f));
            Prim(PrimitiveType.Cube, g, "MotelSign_BarR", new Vector3(1.35f, 8.5f, 0f), new Vector3(3.0f, 0.55f, 0.5f), red, false, new Vector3(0f, 0f, -14f));
            Prim(PrimitiveType.Cube, g, "MotelSign_BarTop", new Vector3(0f, 9.7f, 0f), new Vector3(4.6f, 0.55f, 0.5f), teal, false, Vector3.zero);
            for (int k = 0; k < 4; k++)
            {
                float a = 25f + k * 30f;
                Prim(PrimitiveType.Cube, g, "MotelSign_Ray", new Vector3(0f, 12.2f, 0f), new Vector3(0.22f, 2.4f, 0.2f), neon, false, new Vector3(0f, 0f, a));
            }
            S(g, "MotelSign_StarCore", 0f, 12.2f, 0f, 1.1f, neon);
            B(g, "MotelSign_TubeV", 0f, 5.2f, -0.72f, 0.5f, 1.6f, 0.1f, neonPink);
            B(g, "MotelSign_TubeH", 0f, 7.4f, -0.72f, 1.0f, 0.22f, 0.1f, neon);
            B(g, "MotelSign_ArrowShaft", 2.6f, 3.2f, 0f, 2.4f, 0.36f, 0.24f, neon);
            Prim(PrimitiveType.Cube, g, "MotelSign_ArrowHead", new Vector3(4.0f, 3.38f, 0f), new Vector3(0.9f, 0.34f, 0.24f), neon, false, new Vector3(0f, 0f, 40f));
            Label(g, "MOTEL", new Vector3(0f, 6.9f, -0.75f), 0.4f, new Color(1f, 0.92f, 0.7f), 180f);
        }

        // --- Millport: riverfront foundry, grain silo, dock crane
        private static void SigMillportFoundry(Ctx c, Transform g)
        {
            Material brick = MatTex(c, new Color(0.52f, 0.26f, 0.20f), TownSurface.Brick, 2.5f, 0.04f, 0.2f);
            Material brickD = MatTex(c, new Color(0.38f, 0.20f, 0.17f), TownSurface.Brick, 2.5f, 0.04f, 0.2f);
            Material steel = MatTex(c, new Color(0.30f, 0.36f, 0.40f), TownSurface.Corrugated, 2.5f, 0.5f, 0.4f);
            Material white = MatTex(c, new Color(0.90f, 0.90f, 0.86f), TownSurface.Stone, 2f);
            Material win = Glow(c, new Color(1f, 0.72f, 0.34f), 1.8f);
            Material fire = Glow(c, new Color(1f, 0.44f, 0.14f), 2.6f);
            B(g, "Foundry_Hall", 0f, 0f, 1f, 22f, 11f, 12f, brick, true);
            for (int k = 0; k < 3; k++)
            {
                B(g, "Foundry_SawRoof", -6.8f + k * 6.8f, 11f, 1f, 5.6f, 1.9f, 10.4f, steel);
                B(g, "Foundry_SawGlass", -6.8f + k * 6.8f, 11.5f, -4.24f, 4.4f, 1.0f, 0.12f, win);
            }
            B(g, "Foundry_Boiler", -10.4f, 0f, -1.5f, 5.2f, 8f, 6.4f, brickD, true);
            for (int k = 0; k < 3; k++)
            {
                float sx = 4.5f + k * 3.4f;
                float sz = -2.2f + (k % 2) * 2.6f;
                float sh = 24f + k * 3.5f;
                Taper(g, "Foundry_Stack", sx, 0f, sz, 2.6f, 1.7f, sh, 4, brick);
                C(g, "Foundry_StackBand", sx, sh - 3.0f, sz, 2.2f, 1.4f, white);
                C(g, "Foundry_StackLip", sx, sh, sz, 2.0f, 0.5f, steel);
                C(g, "Foundry_StackGlow", sx, sh + 0.4f, sz, 1.4f, 0.2f, fire);
            }
            Windows(g, 0f, 3.2f, -5.05f, 18f, 4.4f, 2, 6, win, -1f);
            B(g, "Foundry_Door", 0f, 0f, -5.08f, 3.6f, 4.6f, 0.2f, MatTex(c, new Color(0.20f, 0.22f, 0.24f), TownSurface.Corrugated, 2f, 0.5f, 0.4f));
            Label(g, "MILLPORT IRON WORKS", new Vector3(0f, 9.6f, -5.15f), 0.24f, new Color(1f, 0.92f, 0.8f), 180f);
        }

        private static void SigGrainSilo(Ctx c, Transform g)
        {
            Material concrete = MatTex(c, new Color(0.72f, 0.70f, 0.66f), TownSurface.Concrete, 2f, 0.05f, 0.2f);
            Material steel = MatTex(c, new Color(0.42f, 0.46f, 0.48f), TownSurface.Corrugated, 2.5f, 0.5f, 0.4f);
            Material win = Glow(c, new Color(1f, 0.80f, 0.44f), 1.7f);
            for (int k = 0; k < 6; k++)
            {
                float sx = -4.6f + (k % 3) * 4.6f;
                float sz = (k < 3) ? -2.0f : 2.2f;
                C(g, "Silo_Tube", sx, 0f, sz, 4.2f, 17f, concrete);
                C(g, "Silo_Cap", sx, 17f, sz, 4.0f, 0.9f, steel);
            }
            B(g, "Silo_Headhouse", 0f, 0f, -0.2f, 5.2f, 23f, 3.4f, concrete, true);
            B(g, "Silo_HeadRoof", 0f, 23f, -0.2f, 5.6f, 0.6f, 3.8f, steel);
            Prim(PrimitiveType.Cube, g, "Silo_Conveyor", new Vector3(6.6f, 3.6f, -0.2f), new Vector3(9.8f, 0.9f, 0.9f), steel, false, new Vector3(0f, 0f, 26f));
            Windows(g, 0f, 15f, -1.96f, 3.4f, 3.0f, 2, 2, win, -1f);
            B(g, "Silo_Door", 0f, 0f, -1.96f, 2.2f, 3.2f, 0.2f, Mat(c, new Color(0.16f, 0.16f, 0.18f)));
            Label(g, "MILLPORT GRAIN", new Vector3(0f, 12.4f, -1.9f), 0.22f, new Color(0.94f, 0.92f, 0.86f), 180f);
        }

        private static void SigMillportDockCrane(Ctx c, Transform g)
        {
            Material quay = MatTex(c, new Color(0.52f, 0.52f, 0.50f), TownSurface.Concrete, 2f);
            Material orange = Mat(c, new Color(0.84f, 0.36f, 0.12f), 0.4f, 0.4f);
            Material steel = MatTex(c, new Color(0.32f, 0.38f, 0.42f), TownSurface.Corrugated, 2.5f, 0.5f, 0.4f);
            B(g, "Crane_Quay", -3f, 0f, 0f, 16f, 0.8f, 12f, quay, true);
            GameObject craneGo = new GameObject("Crane_Tower");
            Transform crane = craneGo.transform;
            crane.SetParent(g, false);
            crane.localPosition = new Vector3(-6f, 0.8f, 0f);
            BuildPortCrane(c, crane, orange, steel, 0f, 0f, 0.42f);
            B(g, "Quay_ContainerA", -2.35f, 0.8f, 4.4f, 2.2f, 2.3f, 5.4f, MatTex(c, new Color(0.68f, 0.18f, 0.16f), TownSurface.Corrugated, 2f, 0.3f, 0.4f));
            B(g, "Quay_ContainerB", -2.35f, 3.1f, 4.4f, 2.2f, 2.3f, 5.4f, MatTex(c, new Color(0.16f, 0.36f, 0.58f), TownSurface.Corrugated, 2f, 0.3f, 0.4f));
        }

        // --- St. Jude: green cathedral, bayou water tower, parish town hall
        private static void SigStJudeCathedral(Ctx c, Transform g)
        {
            Material white = MatTex(c, new Color(0.90f, 0.90f, 0.84f), TownSurface.Siding, 2.5f);
            Material green = MatTex(c, new Color(0.16f, 0.42f, 0.26f), TownSurface.Shingle, 2.5f, 0.05f, 0.3f);
            Material greenD = MatTex(c, new Color(0.12f, 0.32f, 0.20f), TownSurface.Shingle, 2.5f, 0.05f, 0.3f);
            Material wood = MatTex(c, new Color(0.34f, 0.24f, 0.16f), TownSurface.Wood, 2f);
            Material win = Glow(c, new Color(1f, 0.84f, 0.46f), 1.9f);
            Material rose = Glow(c, new Color(0.72f, 0.36f, 1f), 2.0f);
            B(g, "Cath_Nave", 0f, 0f, 1.5f, 10.5f, 9f, 16f, white, true);
            Gable(g, "Cath_Roof", 0f, 9f, 1.5f, 11.2f, 16.2f, 4.2f, green, 0f);
            B(g, "Cath_Transept", 0f, 0f, 1.5f, 16f, 8f, 6.2f, white, false);
            Gable(g, "Cath_TranseptRoof", 0f, 8f, 1.5f, 16.4f, 6.6f, 3.0f, greenD, 0f);
            for (int k = 0; k < 2; k++)
            {
                float tx = k == 0 ? -4.6f : 4.6f;
                B(g, "Cath_Tower", tx, 0f, -6.8f, 3.6f, 15f, 3.6f, white, true);
                B(g, "Cath_Belfry", tx, 15f, -6.8f, 3.9f, 1.0f, 3.9f, wood);
                Taper(g, "Cath_Spire", tx, 16f, -6.8f, 3.4f, 0.4f, 11f, 5, green);
                B(g, "Cath_CrossV", tx, 27f, -6.8f, 0.24f, 2.2f, 0.24f, wood);
                B(g, "Cath_CrossH", tx, 28.1f, -6.8f, 1.2f, 0.24f, 0.24f, wood);
            }
            for (int k = 0; k < 4; k++)
                B(g, "Cath_Buttress", (k < 2 ? -5.6f : 5.6f), 0f, -1.5f + (k % 2) * 6.4f, 1.0f, 6.6f, 1.0f, white);
            GameObject roseDisc = C(g, "Cath_Rose", 0f, 0f, 0f, 3.2f, 0.3f, rose);
            roseDisc.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
            roseDisc.transform.localPosition = new Vector3(0f, 7.0f, -6.68f);
            B(g, "Cath_Door", 0f, 0f, -6.62f, 2.8f, 4.6f, 0.25f, wood);
            B(g, "Cath_DoorArch", 0f, 4.6f, -6.66f, 3.4f, 0.4f, 0.3f, wood);
            B(g, "Cath_LancetL", -2.1f, 2.0f, -6.58f, 0.7f, 2.2f, 0.14f, win);
            B(g, "Cath_LancetR", 2.1f, 2.0f, -6.58f, 0.7f, 2.2f, 0.14f, win);
            Label(g, "ST. JUDE CATHEDRAL", new Vector3(0f, 9.0f, -6.98f), 0.2f, new Color(0.96f, 0.94f, 0.82f), 180f);
        }

        private static void SigStJudeTownHall(Ctx c, Transform g)
        {
            Material brick = MatTex(c, new Color(0.62f, 0.36f, 0.28f), TownSurface.Brick, 2.5f, 0.05f, 0.25f);
            Material trim = MatTex(c, new Color(0.90f, 0.88f, 0.82f), TownSurface.Stone, 2f);
            Material roof = MatTex(c, new Color(0.20f, 0.36f, 0.24f), TownSurface.Corrugated, 2.5f, 0.3f, 0.35f);
            Material win = Glow(c, new Color(1f, 0.84f, 0.48f), 1.8f);
            B(g, "Hall_Body", 0f, 0f, 1.5f, 16f, 8.5f, 10f, brick, true);
            B(g, "Hall_Cornice", 0f, 8.5f, 1.5f, 16.8f, 0.7f, 10.8f, trim);
            Gable(g, "Hall_Roof", 0f, 9.2f, 1.5f, 16.8f, 10.8f, 2.6f, roof, 0f);
            for (int k = 0; k < 4; k++)
                C(g, "Hall_Column", -5.4f + k * 3.6f, 0f, -4.6f, 0.85f, 7.2f, trim);
            B(g, "Hall_PorticoTop", 0f, 7.2f, -5.0f, 14.6f, 0.8f, 2.6f, trim);
            Gable(g, "Hall_Pediment", 0f, 8.0f, -5.0f, 14.6f, 1.6f, 2.2f, trim, 0f);
            B(g, "Hall_Door", 0f, 0f, -3.62f, 2.6f, 4.2f, 0.2f, MatTex(c, new Color(0.30f, 0.20f, 0.12f), TownSurface.Wood, 2f));
            B(g, "Hall_Steps", 0f, 0f, -5.6f, 6.4f, 0.3f, 1.8f, trim);
            B(g, "Hall_CupolaBase", 0f, 9.4f, 1.5f, 3.6f, 3.4f, 3.6f, trim);
            Taper(g, "Hall_CupolaRoof", 0f, 12.8f, 1.5f, 4.0f, 0.5f, 3.4f, 4, roof);
            Windows(g, 0f, 2.6f, -3.56f, 12f, 3.2f, 1, 4, win, -1f);
            Label(g, "ST. JUDE PARISH HALL", new Vector3(0f, 7.6f, -5.25f), 0.2f, new Color(0.94f, 0.9f, 0.78f), 180f);
        }

        // --- Timberline: lumber mill, rail depot, timber water tower, church spire
        private static void SigTimberMill(Ctx c, Transform g)
        {
            Material wood = MatTex(c, new Color(0.42f, 0.28f, 0.16f), TownSurface.Wood, 2.5f, 0.03f, 0.18f);
            Material log = MatTex(c, new Color(0.32f, 0.20f, 0.12f), TownSurface.Wood, 2f);
            Material tin = MatTex(c, new Color(0.44f, 0.46f, 0.48f), TownSurface.Corrugated, 2.5f, 0.5f, 0.4f);
            Material win = Glow(c, new Color(1f, 0.80f, 0.44f), 1.8f);
            B(g, "Mill_Shed", 0f, 0f, 1f, 18f, 8f, 12f, wood, true);
            Gable(g, "Mill_Roof", 0f, 8f, 1f, 18.6f, 12.6f, 3.2f, tin, 0f);
            B(g, "Mill_Monitor", -2f, 10.2f, 1f, 6.0f, 1.8f, 3.2f, wood);
            B(g, "Mill_MonitorWin", -2f, 10.7f, -0.64f, 4.8f, 0.8f, 0.12f, win);
            C(g, "Mill_Stack", 7.6f, 8f, 3.6f, 1.7f, 12f, MatTex(c, new Color(0.24f, 0.24f, 0.26f), TownSurface.Corrugated, 2f, 0.5f, 0.4f));
            C(g, "Mill_StackCap", 7.6f, 19.6f, 3.6f, 2.0f, 0.5f, tin);
            B(g, "Mill_BladeStand", -10.2f, 0f, -2.0f, 1.2f, 1.2f, 0.8f, log);
            GameObject blade = C(g, "Mill_Blade", -10.2f, 0f, -2.0f, 4.6f, 0.22f, Mat(c, new Color(0.78f, 0.80f, 0.82f), 0.8f, 0.8f));
            blade.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
            blade.transform.localPosition = new Vector3(-10.2f, 3.4f, -2.0f);
            B(g, "Mill_LogDeck", 4.5f, 0f, 9.6f, 12f, 0.8f, 3.6f, log);
            for (int r = 0; r < 3; r++)
                for (int k = 0; k < 4 - r; k++)
                {
                    GameObject lg = C(g, "Mill_Log", 0f, 0f, 0f, 0.95f, 6.4f, log);
                    lg.transform.localEulerAngles = new Vector3(0f, 0f, 90f);
                    lg.transform.localPosition = new Vector3(0f, 1.25f + r * 0.86f, 9.2f + k * 0.95f + r * 0.48f);
                }
            Windows(g, 0f, 2.4f, -5.05f, 14f, 3.2f, 1, 5, win, -1f);
            Label(g, "TIMBERLINE SAWMILL", new Vector3(0f, 7.0f, -5.45f), 0.26f, new Color(1f, 0.92f, 0.74f), 180f);
        }

        private static void SigRailDepot(Ctx c, Transform g)
        {
            Material wood = MatTex(c, new Color(0.52f, 0.30f, 0.20f), TownSurface.Siding, 2.5f, 0.04f, 0.22f);
            Material roof = MatTex(c, new Color(0.24f, 0.22f, 0.20f), TownSurface.Shingle, 2.5f, 0.1f, 0.3f);
            Material stone = MatTex(c, new Color(0.56f, 0.54f, 0.50f), TownSurface.Concrete, 2f, 0.04f, 0.2f);
            Material steel = MatTex(c, new Color(0.36f, 0.38f, 0.42f), TownSurface.Corrugated, 2.5f, 0.6f, 0.4f);
            Material win = Glow(c, new Color(1f, 0.82f, 0.46f), 1.8f);
            Material lamp = Glow(c, new Color(0.4f, 1f, 0.5f), 2.2f);
            B(g, "Depot_House", 0f, 0f, 0f, 13f, 6f, 7f, wood, true);
            Gable(g, "Depot_Roof", 0f, 6f, 0f, 13.8f, 7.6f, 2.8f, roof, 0f);
            B(g, "Depot_Chimney", 4.4f, 6f, 1.5f, 1.2f, 4.2f, 1.2f, MatTex(c, new Color(0.48f, 0.24f, 0.20f), TownSurface.Brick, 2.5f));
            Label(g, "TIMBERLINE DEPOT", new Vector3(0f, 5.0f, -3.62f), 0.24f, new Color(1f, 0.92f, 0.74f), 180f);
            Windows(g, 0f, 2.0f, -3.56f, 10f, 2.0f, 1, 4, win, -1f);
            B(g, "Depot_Platform", 0f, 0f, 8.2f, 28f, 0.55f, 4.6f, stone);
            for (int k = 0; k < 4; k++)
                B(g, "Depot_CanopyPost", -8.4f + k * 5.6f, 0.55f, 6.4f, 0.28f, 3.6f, 0.28f, steel);
            B(g, "Depot_Canopy", 0f, 4.15f, 7.8f, 25f, 0.22f, 4.4f, roof);
            for (int k = 0; k < 2; k++)
                B(g, "Depot_Rail", 0f, 0.60f, 9.6f + k * 1.35f, 28f, 0.14f, 0.14f, steel);
            for (int k = 0; k < 6; k++)
                B(g, "Depot_Sleeper", -11.5f + k * 4.6f, 0.55f, 10.3f, 0.4f, 0.10f, 2.4f, MatTex(c, new Color(0.26f, 0.17f, 0.11f), TownSurface.Wood, 2f));
            B(g, "Depot_SignalPost", 11.4f, 0.55f, 6.2f, 0.24f, 5.4f, 0.24f, steel);
            S(g, "Depot_SignalLamp", 11.4f, 6.1f, 6.2f, 0.6f, lamp);
        }

        private static void SigTimberChurch(Ctx c, Transform g)
        {
            Material white = MatTex(c, new Color(0.88f, 0.86f, 0.80f), TownSurface.Siding, 2.5f);
            Material roof = MatTex(c, new Color(0.20f, 0.22f, 0.22f), TownSurface.Shingle, 2.5f, 0.05f, 0.3f);
            Material wood = MatTex(c, new Color(0.34f, 0.22f, 0.12f), TownSurface.Wood, 2f);
            Material win = Glow(c, new Color(1f, 0.84f, 0.46f), 1.8f);
            B(g, "Church_Nave", 0f, 0f, 2f, 9.5f, 7f, 13f, white, true);
            Gable(g, "Church_Roof", 0f, 7f, 2f, 10.2f, 13.8f, 3.6f, roof, 0f);
            B(g, "Church_Tower", 0f, 0f, -5.4f, 4.6f, 14f, 4.6f, white, true);
            B(g, "Church_Belfry", 0f, 14f, -5.4f, 5.0f, 0.8f, 5.0f, wood);
            Taper(g, "Church_Spire", 0f, 14.8f, -5.4f, 4.4f, 0.3f, 10f, 5, roof);
            B(g, "Church_CrossV", 0f, 24.8f, -5.4f, 0.22f, 2.0f, 0.22f, wood);
            B(g, "Church_CrossH", 0f, 25.8f, -5.4f, 1.1f, 0.22f, 0.22f, wood);
            B(g, "Church_Door", 0f, 0f, -7.76f, 2.2f, 3.6f, 0.2f, wood);
            B(g, "Church_Lancet", 0f, 5.4f, -7.74f, 1.1f, 1.9f, 0.14f, win);
            Windows(g, 0f, 2.2f, -4.56f, 6.4f, 2.2f, 1, 3, win, -1f);
            Label(g, "TIMBERLINE CHAPEL", new Vector3(0f, 8.2f, -7.9f), 0.18f, new Color(1f, 0.92f, 0.76f), 180f);
        }

        // --- Cedar Crest: mountain resort lodge, clock tower, gondola pylon
        private static void SigCedarLodge(Ctx c, Transform g)
        {
            Material stone = MatTex(c, new Color(0.56f, 0.50f, 0.44f), TownSurface.Stone, 2.5f, 0.04f, 0.2f);
            Material wood = MatTex(c, new Color(0.44f, 0.28f, 0.16f), TownSurface.Wood, 2.5f, 0.04f, 0.22f);
            Material roof = MatTex(c, new Color(0.24f, 0.20f, 0.18f), TownSurface.Shingle, 2.5f, 0.06f, 0.25f);
            Material trim = MatTex(c, new Color(0.88f, 0.82f, 0.70f), TownSurface.Stone, 2f);
            Material win = Glow(c, new Color(1f, 0.86f, 0.52f), 1.9f);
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
            B(g, "Lodge_Door", 0f, 0f, -6.16f, 3.4f, 3.4f, 0.2f, MatTex(c, new Color(0.26f, 0.17f, 0.10f), TownSurface.Wood, 2f));
            Windows(g, 0f, 1.6f, -6.04f, 16f, 2.4f, 1, 6, win, -1f);
            Windows(g, 0f, 6.0f, -5.42f, 16f, 2.2f, 1, 6, win, -1f);
            Label(g, "CEDAR CREST LODGE", new Vector3(0f, 8.4f, -6.2f), 0.26f, new Color(1f, 0.92f, 0.74f), 180f);
        }

        private static void SigClockTower(Ctx c, Transform g)
        {
            Material stone = MatTex(c, new Color(0.66f, 0.62f, 0.56f), TownSurface.Stone, 2.5f, 0.06f, 0.25f);
            Material wood = MatTex(c, new Color(0.44f, 0.28f, 0.16f), TownSurface.Wood, 2f);
            Material roof = MatTex(c, new Color(0.26f, 0.40f, 0.30f), TownSurface.Shingle, 2.5f, 0.05f, 0.3f);
            Material face = Mat(c, new Color(0.94f, 0.92f, 0.84f), 0.05f, 0.4f);
            Material dark = Mat(c, new Color(0.10f, 0.10f, 0.12f));
            B(g, "Clock_Plinth", 0f, 0f, 0f, 7.4f, 2.2f, 7.4f, stone, true);
            B(g, "Clock_Shaft", 0f, 2.2f, 0f, 5.6f, 18f, 5.6f, stone, true);
            B(g, "Clock_Band", 0f, 14f, 0f, 5.9f, 0.5f, 5.9f, wood);
            B(g, "Clock_Belfry", 0f, 20.2f, 0f, 6.2f, 0.7f, 6.2f, wood);
            B(g, "Clock_BelfryOpen", 0f, 20.9f, 0f, 4.4f, 3.2f, 4.4f, dark);
            Taper(g, "Clock_Roof", 0f, 24.1f, 0f, 6.0f, 0.5f, 5.4f, 5, roof);
            B(g, "Clock_Finial", 0f, 29.5f, 0f, 0.24f, 1.6f, 0.24f, wood);
            for (int k = 0; k < 4; k++)
            {
                GameObject dialGo = new GameObject("ClockDial_" + k);
                Transform dial = dialGo.transform;
                dial.SetParent(g, false);
                dial.localPosition = Vector3.zero;
                dial.localEulerAngles = new Vector3(0f, k * 90f, 0f);
                GameObject disc = C(dial, "Clock_Face", 0f, 0f, 0f, 3.4f, 0.18f, face);
                disc.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
                disc.transform.localPosition = new Vector3(0f, 17.6f, -2.86f);
                B(dial, "Clock_HandH", 0f, 16.8f, -2.96f, 1.3f, 0.16f, 0.08f, dark);
                B(dial, "Clock_HandV", 0f, 17.7f, -2.96f, 0.16f, 1.5f, 0.08f, dark);
            }
        }

        private static void SigGondolaPylon(Ctx c, Transform g)
        {
            Material steel = MatTex(c, new Color(0.34f, 0.38f, 0.42f), TownSurface.Corrugated, 2.5f, 0.6f, 0.4f);
            Material concrete = MatTex(c, new Color(0.58f, 0.56f, 0.52f), TownSurface.Concrete, 2f);
            Material cabin = Mat(c, new Color(0.72f, 0.20f, 0.16f), 0.25f, 0.5f);
            Material glass = Glow(c, new Color(0.86f, 0.94f, 1f), 1.5f);
            Material cable = Mat(c, new Color(0.10f, 0.10f, 0.12f), 0.5f, 0.4f);
            B(g, "Pylon_Base", 0f, 0f, 0f, 3.6f, 1.0f, 3.6f, concrete, true);
            Prim(PrimitiveType.Cube, g, "Pylon_LegA", new Vector3(-1.3f, 8.0f, 0f), new Vector3(0.42f, 15.4f, 0.42f), steel, false, new Vector3(0f, 0f, 7f));
            Prim(PrimitiveType.Cube, g, "Pylon_LegB", new Vector3(1.3f, 8.0f, 0f), new Vector3(0.42f, 15.4f, 0.42f), steel, false, new Vector3(0f, 0f, -7f));
            B(g, "Pylon_BraceA", 0f, 5.0f, 0f, 2.4f, 0.26f, 0.3f, steel);
            B(g, "Pylon_BraceB", 0f, 9.5f, 0f, 1.6f, 0.26f, 0.3f, steel);
            B(g, "Pylon_Head", 0f, 15.2f, 0f, 2.8f, 0.9f, 1.6f, steel);
            B(g, "Pylon_CrossArm", 0f, 15.8f, 0f, 9.6f, 0.42f, 0.6f, steel);
            C(g, "Pylon_SheaveL", -4.2f, 16.1f, 0f, 1.5f, 0.2f, cable);
            C(g, "Pylon_SheaveR", 4.2f, 16.1f, 0f, 1.5f, 0.2f, cable);
            Prim(PrimitiveType.Cube, g, "Pylon_CableL", new Vector3(-8.6f, 13.6f, 0f), new Vector3(9.6f, 0.10f, 0.10f), cable, false, new Vector3(0f, 0f, -20f));
            Prim(PrimitiveType.Cube, g, "Pylon_CableR", new Vector3(8.6f, 13.6f, 0f), new Vector3(9.6f, 0.10f, 0.10f), cable, false, new Vector3(0f, 0f, 20f));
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
            Material corr = MatTex(c, new Color(0.30f, 0.26f, 0.24f), TownSurface.Corrugated, 2.5f, 0.5f, 0.38f);
            Material brick = MatTex(c, new Color(0.34f, 0.18f, 0.14f), TownSurface.Brick, 2.5f, 0.06f, 0.2f);
            Material concrete = MatTex(c, new Color(0.30f, 0.28f, 0.27f), TownSurface.Concrete, 2f, 0.04f, 0.2f);
            Material steel = MatTex(c, new Color(0.42f, 0.42f, 0.44f), TownSurface.Corrugated, 2f, 0.6f, 0.4f);
            Material flare = Glow(c, new Color(1f, 0.44f, 0.12f), 3.0f);
            Material win = Glow(c, new Color(1f, 0.56f, 0.20f), 1.9f);
            B(g, "Refinery_Hall", 0f, 0f, 2f, 20f, 9f, 11f, brick, true);
            B(g, "Refinery_Roof", 0f, 9f, 2f, 20.8f, 0.6f, 11.8f, corr);
            B(g, "Refinery_Annex", -12.5f, 0f, -1f, 5.4f, 6f, 7f, corr, true);
            for (int k = 0; k < 3; k++)
            {
                float sx = 3.0f + k * 4.4f;
                float sz = 9.2f;
                float sh = 22f + k * 5f;
                Taper(g, "Refinery_FlareStack", sx, 0f, sz, 2.3f, 1.4f, sh, 4, steel);
                C(g, "Refinery_FlareTip", sx, sh, sz, 1.5f, 0.4f, flare);
                S(g, "Refinery_FlarePlume", sx, sh + 1.6f, sz, 2.6f, flare);
            }
            for (int k = 0; k < 2; k++)
            {
                C(g, "Refinery_Tank", -11.5f + k * 7.0f, 0f, 9.0f, 5.2f, 7.5f, concrete);
                C(g, "Refinery_TankDome", -11.5f + k * 7.0f, 7.5f, 9.0f, 5.0f, 0.8f, corr);
            }
            B(g, "Refinery_PipeA", 0f, 5.0f, 7.2f, 18f, 0.5f, 0.5f, steel);
            B(g, "Refinery_PipeB", 0f, 5.9f, 7.2f, 18f, 0.4f, 0.4f, Mat(c, new Color(0.72f, 0.34f, 0.12f), 0.5f, 0.4f));
            Windows(g, 0f, 2.2f, -3.56f, 16f, 3.0f, 1, 6, win, -1f);
            Label(g, "CALDERA REFINING", new Vector3(0f, 7.6f, -3.68f), 0.24f, new Color(1f, 0.72f, 0.42f), 180f);
        }

        private static void SigCoolingTowers(Ctx c, Transform g)
        {
            Material concrete = MatTex(c, new Color(0.50f, 0.48f, 0.46f), TownSurface.Concrete, 2f, 0.03f, 0.18f);
            Material steam = Mat(c, new Color(0.84f, 0.84f, 0.86f), 0f, 0.1f);
            Material steel = MatTex(c, new Color(0.34f, 0.34f, 0.36f), TownSurface.Corrugated, 2.5f, 0.5f, 0.4f);
            Material win = Glow(c, new Color(1f, 0.52f, 0.18f), 1.8f);
            for (int k = 0; k < 2; k++)
            {
                float tx = k == 0 ? -6.2f : 6.2f;
                C(g, "Cooling_Base", tx, 0f, 0f, 11.6f, 4.2f, concrete);
                C(g, "Cooling_WaistLow", tx, 4.2f, 0f, 8.8f, 5.6f, concrete);
                C(g, "Cooling_WaistHigh", tx, 9.8f, 0f, 8.8f, 4.4f, concrete);
                C(g, "Cooling_Top", tx, 14.2f, 0f, 10.2f, 3.0f, concrete);
                C(g, "Cooling_Rim", tx, 17.2f, 0f, 10.8f, 0.5f, steel);
                for (int s = 0; s < 3; s++)
                    S(g, "Cooling_Steam", tx + (s - 1) * 0.6f, 19.2f + s * 2.4f, 0f, 5.0f + s * 1.8f, steam);
            }
            B(g, "Cooling_Pumphouse", 0f, 0f, 9.0f, 12f, 5f, 5f, steel, true);
            B(g, "Cooling_Pipe", 0f, 3.6f, 6.2f, 12.5f, 0.7f, 0.7f, steel);
            Windows(g, 0f, 1.4f, 6.5f, 9f, 2.0f, 1, 4, win, -1f);
            Label(g, "CALDERA GEOTHERMAL", new Vector3(0f, 4.4f, 6.4f), 0.2f, new Color(1f, 0.7f, 0.42f), 180f);
        }

        private static void SigSlagHeaps(Ctx c, Transform g)
        {
            Material slag = MatTex(c, new Color(0.20f, 0.17f, 0.16f), TownSurface.Stone, 2.5f, 0.15f, 0.25f);
            Material slag2 = MatTex(c, new Color(0.28f, 0.20f, 0.17f), TownSurface.Stone, 2.5f, 0.15f, 0.25f);
            Material steel = MatTex(c, new Color(0.34f, 0.34f, 0.36f), TownSurface.Corrugated, 2.5f, 0.5f, 0.4f);
            Material ember = Glow(c, new Color(1f, 0.36f, 0.08f), 2.8f);
            Taper(g, "Slag_HeapA", -4.6f, 0f, 1.8f, 12f, 1.6f, 9f, 5, slag);
            Taper(g, "Slag_HeapB", 4.2f, 0f, 3.4f, 9.5f, 1.2f, 6.6f, 4, slag2);
            Taper(g, "Slag_HeapC", 0.6f, 0f, -5.4f, 8f, 1.0f, 5.2f, 4, slag);
            S(g, "Slag_EmberA", -4.6f, 8.6f, 1.8f, 1.4f, ember);
            S(g, "Slag_EmberB", 4.2f, 6.2f, 3.4f, 1.0f, ember);
            Prim(PrimitiveType.Cube, g, "Slag_Conveyor", new Vector3(-10.4f, 4.6f, 1.8f), new Vector3(10.4f, 0.8f, 0.9f), steel, false, new Vector3(0f, 0f, -24f));
            B(g, "Slag_TrestleA", -8.6f, 0f, 1.8f, 0.4f, 4.2f, 0.4f, steel);
            B(g, "Slag_TrestleB", -11.8f, 0f, 1.8f, 0.4f, 2.4f, 0.4f, steel);
            B(g, "Slag_SignPost", 0.6f, 0f, -7.9f, 0.3f, 6.0f, 0.3f, steel);
            Label(g, "SLAG POINT", new Vector3(0.6f, 6.3f, -8.1f), 0.24f, new Color(1f, 0.66f, 0.36f), 180f);
        }

        // --- New York: brownstone row, elevated rail, neon theatre marquee, suspension bridge
        private static void SigBrownstoneRow(Ctx c, Transform g)
        {
            Material brownA = MatTex(c, new Color(0.48f, 0.27f, 0.20f), TownSurface.Brick, 2.5f, 0.04f, 0.22f);
            Material brownB = MatTex(c, new Color(0.56f, 0.34f, 0.26f), TownSurface.Brick, 2.5f, 0.04f, 0.22f);
            Material stone = MatTex(c, new Color(0.66f, 0.62f, 0.56f), TownSurface.Stone, 2f, 0.1f, 0.35f);
            Material wood = MatTex(c, new Color(0.30f, 0.20f, 0.13f), TownSurface.Wood, 2f);
            Material win = Glow(c, new Color(1f, 0.84f, 0.52f), 1.8f);
            Material dark = Mat(c, new Color(0.10f, 0.12f, 0.14f), 0.2f, 0.5f);
            Material steel = MatTex(c, new Color(0.34f, 0.36f, 0.38f), TownSurface.Corrugated, 2f, 0.6f, 0.4f);
            for (int k = 0; k < 3; k++)
            {
                float bx = -6.0f + k * 6.0f;
                float bh = 13f + (k % 2) * 1.8f;
                B(g, "Brownstone_Body", bx, 0f, 0f, 5.8f, bh, 10f, k % 2 == 0 ? brownA : brownB, true);
                B(g, "Brownstone_Cornice", bx, bh, 0f, 6.2f, 0.7f, 10.4f, stone);
                B(g, "Brownstone_Stoop", bx, 0f, -5.8f, 2.4f, 1.3f, 2.2f, stone);
                B(g, "Brownstone_FrontDoor", bx, 1.3f, -5.06f, 1.2f, 2.5f, 0.16f, wood);
                for (int fl = 0; fl < 3; fl++)
                {
                    float wy = 4.6f + fl * 2.75f;
                    for (int wx = -1; wx <= 1; wx += 2)
                    {
                        B(g, "Brownstone_WinFrame", bx + wx * 1.55f, wy - 0.08f, -5.02f, 1.25f, 1.95f, 0.10f, stone);
                        B(g, "Brownstone_WinGlass", bx + wx * 1.55f, wy, -5.08f, 0.95f, 1.62f, 0.08f, ((k + fl + wx) & 3) == 0 ? dark : win);
                    }
                }
            }
            B(g, "Row_TankLegA", -6.0f, 14.8f, 0f, 3.0f, 0.14f, 0.14f, steel);
            B(g, "Row_TankLegB", -6.0f, 14.8f, 0f, 0.14f, 0.14f, 3.0f, steel);
            C(g, "Row_Tank", -6.0f, 16.6f, 0f, 3.4f, 3.4f, wood);
            C(g, "Row_TankCap", -6.0f, 20.0f, 0f, 3.7f, 0.6f, steel);
        }

        private static void SigElevatedRail(Ctx c, Transform g)
        {
            Material steel = MatTex(c, new Color(0.30f, 0.38f, 0.34f), TownSurface.Corrugated, 2.5f, 0.5f, 0.4f);
            Material deck = MatTex(c, new Color(0.24f, 0.24f, 0.26f), TownSurface.Concrete, 2f, 0.1f, 0.25f);
            Material brick = MatTex(c, new Color(0.46f, 0.26f, 0.20f), TownSurface.Brick, 2.5f, 0.04f, 0.22f);
            Material win = Glow(c, new Color(1f, 0.84f, 0.52f), 1.8f);
            Material lamp = Glow(c, new Color(1f, 0.22f, 0.2f), 2.4f);
            const float len = 30f;
            for (int k = 0; k < 3; k++)
            {
                float cx = -11f + k * 11f;
                B(g, "Rail_ColL", cx, 0f, -2.2f, 0.6f, 7.2f, 0.6f, steel, true);
                B(g, "Rail_ColR", cx, 0f, 2.2f, 0.6f, 7.2f, 0.6f, steel, true);
                B(g, "Rail_Tie", cx, 6.4f, 0f, 0.7f, 0.6f, 5.6f, steel);
                B(g, "Rail_ColCap", cx, 7.2f, 0f, 1.0f, 0.5f, 5.6f, steel);
            }
            B(g, "Rail_Deck", 0f, 7.7f, 0f, len, 0.5f, 4.0f, deck);
            B(g, "Rail_GirderL", 0f, 7.55f, -1.85f, len, 0.7f, 0.3f, steel);
            B(g, "Rail_GirderR", 0f, 7.55f, 1.85f, len, 0.7f, 0.3f, steel);
            B(g, "Rail_TrackA", 0f, 8.2f, -0.55f, len, 0.14f, 0.16f, steel);
            B(g, "Rail_TrackB", 0f, 8.2f, 0.55f, len, 0.14f, 0.16f, steel);
            B(g, "Rail_Station", 12.4f, 0f, 5.0f, 5.1f, 5.4f, 3.6f, brick, true);
            B(g, "Rail_StationRoof", 12.4f, 5.4f, 5.0f, 5.5f, 0.4f, 4.0f, deck);
            Windows(g, 12.4f, 1.3f, 3.18f, 3.6f, 1.8f, 1, 3, win, -1f);
            B(g, "Rail_SignalPost", -13.6f, 7.9f, 1.8f, 0.22f, 2.4f, 0.22f, steel);
            S(g, "Rail_SignalLamp", -13.6f, 10.6f, 1.8f, 0.5f, lamp);
            Label(g, "ELEVATED", new Vector3(12.4f, 4.8f, 3.1f), 0.2f, new Color(1f, 0.9f, 0.7f), 180f);
        }

        private static void SigTheatreMarquee(Ctx c, Transform g)
        {
            Material brick = MatTex(c, new Color(0.40f, 0.24f, 0.22f), TownSurface.Brick, 2.5f, 0.04f, 0.22f);
            Material stone = MatTex(c, new Color(0.84f, 0.80f, 0.72f), TownSurface.Stone, 2f);
            Material dark = Mat(c, new Color(0.08f, 0.08f, 0.10f), 0.2f, 0.5f);
            Material yellow = Glow(c, new Color(1f, 0.86f, 0.24f), 2.6f);
            Material pink = Glow(c, new Color(1f, 0.28f, 0.56f), 2.5f);
            Material cyan = Glow(c, new Color(0.24f, 0.86f, 1f), 2.4f);
            Material poster = Glow(c, new Color(1f, 0.72f, 0.4f), 1.4f);
            B(g, "Theatre_Body", 0f, 0f, 0f, 12f, 13f, 11f, brick, true);
            B(g, "Theatre_Cornice", 0f, 13f, 0f, 12.8f, 0.8f, 11.8f, stone);
            B(g, "Theatre_PilasterL", -5.4f, 0f, -5.75f, 1.2f, 13f, 1.4f, stone);
            B(g, "Theatre_PilasterR", 5.4f, 0f, -5.75f, 1.2f, 13f, 1.4f, stone);
            B(g, "Theatre_Frieze", 0f, 11.4f, -5.7f, 10.2f, 1.6f, 0.5f, stone);
            B(g, "Theatre_Marquee", 0f, 3.9f, -7.0f, 8.2f, 1.1f, 3.2f, dark);
            B(g, "Theatre_MarqueeNeonFront", 0f, 4.95f, -8.62f, 8.3f, 0.16f, 0.1f, yellow);
            B(g, "Theatre_MarqueeNeonSideL", -4.12f, 4.95f, -7.0f, 0.1f, 0.16f, 3.2f, yellow);
            B(g, "Theatre_MarqueeNeonSideR", 4.12f, 4.95f, -7.0f, 0.1f, 0.16f, 3.2f, yellow);
            B(g, "Theatre_MarqueeUnderglow", 0f, 3.88f, -7.2f, 7.4f, 0.10f, 2.4f, poster);
            B(g, "Theatre_BladeBack", 4.9f, 5.6f, -6.4f, 0.34f, 6.6f, 1.5f, dark);
            B(g, "Theatre_BladeNeonA", 4.9f, 10.8f, -6.95f, 0.24f, 0.7f, 0.62f, pink);
            B(g, "Theatre_BladeNeonB", 4.9f, 9.4f, -6.95f, 0.24f, 0.7f, 0.62f, cyan);
            B(g, "Theatre_BladeNeonC", 4.9f, 8.0f, -6.95f, 0.24f, 0.7f, 0.62f, yellow);
            B(g, "Theatre_BladeNeonD", 4.9f, 6.6f, -6.95f, 0.24f, 0.7f, 0.62f, pink);
            B(g, "Theatre_Door", 0f, 0f, -5.56f, 3.6f, 3.4f, 0.2f, dark);
            B(g, "Theatre_GlassDoorL", -1.0f, 1.3f, -5.70f, 1.1f, 2.2f, 0.08f, poster);
            B(g, "Theatre_GlassDoorR", 1.0f, 1.3f, -5.70f, 1.1f, 2.2f, 0.08f, poster);
            B(g, "Theatre_PosterL", -4.2f, 1.5f, -5.58f, 1.3f, 1.9f, 0.12f, Glow(c, new Color(0.86f, 0.4f, 1f), 1.5f));
            B(g, "Theatre_PosterR", 4.2f, 1.5f, -5.58f, 1.3f, 1.9f, 0.12f, poster);
            Label(g, "THEATRE", new Vector3(0f, 11.75f, -6.0f), 0.36f, new Color(1f, 0.92f, 0.62f), 180f);
        }

        private static void SigBridge(Ctx c, Transform g)
        {
            Material stone = MatTex(c, new Color(0.54f, 0.52f, 0.48f), TownSurface.Stone, 2.5f, 0.05f, 0.25f);
            Material steel = MatTex(c, new Color(0.36f, 0.40f, 0.44f), TownSurface.Corrugated, 2.5f, 0.5f, 0.4f);
            Material deck = MatTex(c, new Color(0.22f, 0.22f, 0.24f), TownSurface.Asphalt, 3f, 0.05f, 0.25f);
            Material cable = Mat(c, new Color(0.14f, 0.15f, 0.17f), 0.5f, 0.4f);
            Material lamp = Glow(c, new Color(1f, 0.86f, 0.52f), 2.0f);
            for (int k = 0; k < 2; k++)
            {
                float tx = k == 0 ? -6.4f : 6.4f;
                B(g, "Bridge_PierL", tx, 0f, -2.6f, 2.6f, 13.2f, 2.6f, stone, true);
                B(g, "Bridge_PierR", tx, 0f, 2.6f, 2.6f, 13.2f, 2.6f, stone, true);
                B(g, "Bridge_TowerBeam", tx, 10.6f, 0f, 2.8f, 1.4f, 8.2f, stone);
                B(g, "Bridge_TowerArchTop", tx, 12.0f, 0f, 3.0f, 1.2f, 8.6f, stone);
                S(g, "Bridge_TowerLamp", tx, 13.9f, 0f, 0.9f, lamp);
            }
            B(g, "Bridge_Deck", 0f, 6.4f, 0f, 34f, 0.7f, 6.6f, deck);
            B(g, "Bridge_SideGirderN", 0f, 6.5f, -3.3f, 34f, 1.1f, 0.3f, steel);
            B(g, "Bridge_SideGirderS", 0f, 6.5f, 3.3f, 34f, 1.1f, 0.3f, steel);
            for (int sz = -1; sz <= 1; sz += 2)
            {
                float cz = sz * 3.55f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Prim(PrimitiveType.Cube, g, "Bridge_CableOuter", new Vector3(side * 11.3f, 10.0f, cz), new Vector3(12.4f, 0.24f, 0.24f), cable, false, new Vector3(0f, 0f, -side * 31f));
                    Prim(PrimitiveType.Cube, g, "Bridge_CableInner", new Vector3(side * 3.2f, 10.7f, cz), new Vector3(8.4f, 0.24f, 0.24f), cable, false, new Vector3(0f, 0f, side * 38f));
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

        // ------------------------------------------------------------------ street dressing

        private static void BuildStreetDressing(Ctx c)
        {
            Transform p = Group(c, "ThemedDressing", 0f, 0f, 0f);
            int count = 16 + (c.layout.sizeSpec != null ? c.layout.sizeSpec.gridHalfExtent * 2 : 0);
            for (int i = 0; i < count; i++)
            {
                float x = (H(i, 41, c.seed) * 2f - 1f) * (c.halfW - 8f);
                float z = (H(i, 43, c.seed) * 2f - 1f) * (c.halfD - 8f);
                if (!SpotFree(c, x, z, 2.4f)) continue;
                c.placed.Add(new Vector3(x, z, 2.4f));
                Transform g = Group(c, "Dress_" + i, x, z, H(i, 47, c.seed) * 360f);
                g.SetParent(p, false);
                DressingProp(c, g, i);
            }
        }

        private static void DressingProp(Ctx c, Transform g, int i)
        {
            switch (c.theme)
            {
                case Theme.RedMesa:
                    if (i % 3 == 0) BuildSaguaro(c, g, 0f, 0f, 0f);
                    else if (i % 3 == 1) B(g, "Adobe_Wall", 0f, 0f, 0f, 4f, 1.4f, 0.6f, MatTex(c, new Color(0.78f, 0.52f, 0.34f), TownSurface.Stucco, 1.5f));
                    else S(g, "Tumbleweed", 0f, 0.6f, 0f, 1.2f, Mat(c, new Color(0.62f, 0.5f, 0.3f)));
                    break;
                case Theme.Millport:
                    if (i % 2 == 0) B(g, "Dock_Container", 0f, 0f, 0f, 6f, 2.6f, 2.5f, Mat(c, i % 4 == 0 ? new Color(0.68f, 0.18f, 0.16f) : new Color(0.16f, 0.36f, 0.58f), 0.3f, 0.4f));
                    else { C(g, "Bollard", 0f, 0f, 0f, 0.7f, 1f, Mat(c, new Color(0.9f, 0.7f, 0.1f))); C(g, "Mooring_Barrel", 1.4f, 0f, 0f, 1f, 1.1f, Mat(c, new Color(0.3f, 0.2f, 0.12f))); }
                    break;
                case Theme.StJude:
                    if (i % 2 == 0)
                    {
                        C(g, "Cypress_Trunk", 0f, 0f, 0f, 1.2f, 6f, Mat(c, new Color(0.22f, 0.17f, 0.12f)));
                        S(g, "Cypress_Crown", 0f, 7f, 0f, 6f, Mat(c, new Color(0.10f, 0.26f, 0.14f)));
                        for (int k = 0; k < 4; k++) B(g, "Moss", Mathf.Cos(k * 1.57f) * 2.6f, 3.6f, Mathf.Sin(k * 1.57f) * 2.6f, 0.4f, 3.4f, 0.4f, Mat(c, new Color(0.56f, 0.64f, 0.46f)));
                    }
                    else { B(g, "Crate_Stack", 0f, 0f, 0f, 1.6f, 1.2f, 1.6f, Mat(c, new Color(0.40f, 0.30f, 0.20f))); C(g, "Lantern_Post", 2f, 0f, 0f, 0.2f, 3f, Mat(c, new Color(0.2f, 0.2f, 0.2f))); S(g, "Lantern", 2f, 3.2f, 0f, 0.6f, Glow(c, new Color(1f, 0.8f, 0.4f), 2f)); }
                    break;
                case Theme.Timberline:
                    if (i % 2 == 0) BuildPine(g, 0f, 0f, 9f + H(i, 5, c.seed) * 7f, Mat(c, new Color(0.28f, 0.18f, 0.11f)), Mat(c, new Color(0.08f, 0.26f, 0.14f)));
                    else
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            GameObject lg = C(g, "Log", 0f, 0f, 0f, 0.9f, 4f, Mat(c, new Color(0.28f, 0.18f, 0.11f)));
                            lg.transform.localEulerAngles = new Vector3(0f, 0f, 90f);
                            lg.transform.localPosition = new Vector3(0f, 0.45f + (k == 2 ? 0.8f : 0f), (k == 2 ? 0.5f : k) * 0.95f);
                        }
                    }
                    break;
                case Theme.CedarCrest:
                    if (i % 2 == 0)
                    {
                        C(g, "Topiary_Trunk", 0f, 0f, 0f, 0.4f, 2f, Mat(c, new Color(0.3f, 0.2f, 0.12f)));
                        S(g, "Topiary", 0f, 3f, 0f, 2.6f, Mat(c, new Color(0.14f, 0.44f, 0.18f)));
                    }
                    else
                    {
                        B(g, "Hedge", 0f, 0f, 0f, 4.4f, 1.2f, 1f, Mat(c, new Color(0.12f, 0.38f, 0.16f)));
                        C(g, "Urn", 3f, 0f, 0f, 0.8f, 1.1f, Mat(c, new Color(0.92f, 0.92f, 0.9f)));
                    }
                    break;
                case Theme.Caldera:
                    if (i % 2 == 0)
                    {
                        Taper(g, "Rock_Spike", 0f, 0f, 0f, 2.6f, 0.2f, 4f + H(i, 6, c.seed) * 4f, 4, Mat(c, new Color(0.10f, 0.08f, 0.09f), 0.3f, 0.35f));
                        C(g, "Ember_Crack", 1.6f, 0.02f, 0f, 1.6f, 0.06f, Glow(c, new Color(1f, 0.38f, 0.08f), 3f));
                    }
                    else
                    {
                        Taper(g, "Vent_Cone", 0f, 0f, 0f, 2f, 0.9f, 1.2f, 2, Mat(c, new Color(0.16f, 0.13f, 0.13f)));
                        for (int k = 0; k < 3; k++) S(g, "Vent_Steam", 0f, 1.8f + k * 1.5f, 0f, 1.0f + k * 0.6f, Mat(c, new Color(0.82f, 0.82f, 0.84f)));
                    }
                    break;
                case Theme.NewYork:
                    if (i % 3 == 0) BuildSteamStack(c, g, 0f, 0f, 0f);
                    else if (i % 3 == 1)
                    {
                        C(g, "Hydrant", 0f, 0f, 0f, 0.5f, 0.9f, Mat(c, new Color(0.85f, 0.12f, 0.1f)));
                        B(g, "Newsstand", 2.4f, 0f, 0f, 2f, 2.4f, 1.4f, Mat(c, new Color(0.10f, 0.30f, 0.46f)));
                    }
                    else BuildSubwayEntrance(c, g, 0f, 0f, 0f, Mat(c, new Color(0.4f, 0.42f, 0.46f)), Glow(c, new Color(0.2f, 1f, 0.4f), 2.2f));
                    break;
            }
        }
    }
}
