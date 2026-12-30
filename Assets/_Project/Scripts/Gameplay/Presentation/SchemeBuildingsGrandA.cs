using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Grand standalone landmark buildings for the Pack and Card Shop, Vape Lounge and Chop Shop,
    /// placed on the scheme lots reserved by GrandTownPlan. Each is 2 storeys with a dressed interior,
    /// street-readable exterior, and the same gameplay hooks (site / product ids) as the legacy kiosks.
    /// Local frame: origin = lot centre on the ground, +Z = street-facing front of the building.
    /// </summary>
    public sealed class SchemeBuildingsGrandA : MonoBehaviour
    {
        private struct LotFrame
        {
            public float cx, cz, w, d, yaw, y;
            public int level;
        }

        private const float Slab = 0.12f;      // ground slab top
        private const float StoreyH = 3.6f;    // ground storey height
        private const float L2 = 3.72f;        // upper floor walking surface
        private const float RoofY = 7.6f;      // roof slab underside
        private const float WallT = 0.3f;

        private readonly List<Material> _owned = new List<Material>();
        private Font _font;

        // materials
        private Material _brick, _brickDark, _stone, _cream, _walnut, _walnutLight, _parquet, _felt, _crimson, _crimsonDeep;
        private Material _brass, _chrome, _steel, _steelDark, _obsidian, _concrete, _concreteLight, _rubber, _corrug, _rust;
        private Material _hazard, _glass, _smoked, _velvet, _leather, _wreckGreen, _wreckBlue, _wreckBeige, _wreckWhite, _paint;
        private Material _gold, _cyan, _magenta, _warm, _red, _amber, _green, _white, _violet, _tireMat, _cageMat, _textMat;
        private Material[] _accent;

        private Transform _root;

        // ------------------------------------------------------------------ bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInActiveScene();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { EnsureInActiveScene(); }

        private static void EnsureInActiveScene()
        {
            string name = SceneManager.GetActiveScene().name ?? "";
            if (name.IndexOf("Ashford", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (FindAnyObjectByType<SchemeBuildingsGrandA>() != null) return;
            LotFrame probe;
            if (!TryResolveLot("packs", out probe)) return; // plan not available -> no grand buildings
            // The legacy-authored kiosks inside the reserved Old Town block stay in service (level-1 access);
            // the grand two-storey landmarks open on their level-gated GrandTownPlan lots as the player levels up.
            new GameObject("SchemeBuildings_GrandA").AddComponent<SchemeBuildingsGrandA>();
        }

        private void Start()
        {
            BuildMaterials();
            LotFrame f;
            if (TryResolveLot("packs", out f)) BuildPackShop(f);
            if (TryResolveLot("vapes", out f)) BuildVapeLounge(f);
            if (TryResolveLot("chop", out f)) BuildChopShop(f);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _owned.Count; i++) if (_owned[i] != null) Destroy(_owned[i]);
            _owned.Clear();
        }

        // ------------------------------------------------------------------ lot resolution (GrandTownPlan adapter)

        /// <summary>Seed shared with GrandTownBuilder so both read the exact same GrandTownPlan layout.</summary>
        public const int TownSeed = 1234;
        public const float LotGroundY = 0.02f;

        private static SchemeLotKind KindFor(string key)
        {
            switch ((key ?? "").Trim().ToLowerInvariant())
            {
                case "packs": return SchemeLotKind.Pack;
                case "vapes": return SchemeLotKind.Vapes;
                case "chop": return SchemeLotKind.ChopShop;
                case "shroom": return SchemeLotKind.ShroomCellar;
                case "elixir": return SchemeLotKind.KitchenElixir;
                case "brick": return SchemeLotKind.BrickPress;
                case "front": return SchemeLotKind.Front;
                default: return SchemeLotKind.Pack;
            }
        }

        private static bool TryResolveLot(string key, out LotFrame f)
        {
            f = default(LotFrame);
            string k = (key ?? "").Trim().ToLowerInvariant();
            if (k != "packs" && k != "vapes" && k != "chop" && k != "shroom" && k != "elixir" && k != "brick" && k != "front") return false;
            GrandTownLayout layout = GrandTownPlan.Build("ashford", TownSeed);
            SchemeLotSpec lot = layout.LotByKind(KindFor(k));
            if (lot == null) return false;
            // Lot rects are world-axis aligned; the building frame is local (+Z = street-facing front).
            // When the lot faces east/west (yaw 90/270) its local width runs along world Z.
            bool sideways = Mathf.Abs(Mathf.DeltaAngle(lot.yaw, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(lot.yaw, 270f)) < 1f;
            f.cx = lot.rect.CenterX;
            f.cz = lot.rect.CenterZ;
            f.w = sideways ? lot.rect.Depth : lot.rect.Width;
            f.d = sideways ? lot.rect.Width : lot.rect.Depth;
            f.yaw = lot.yaw;
            f.y = LotGroundY;
            f.level = lot.unlockLevel;
            return true;
        }

        // ------------------------------------------------------------------ materials

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader emi = Shader.Find("Underlord/EmissiveGlow");
            if (emi == null) emi = lit;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _textMat = TextDepthMat(_font, _owned);

            _brick = Lit(lit, new Color(0.50f, 0.22f, 0.16f), 0.02f, 0.18f);
            _brickDark = Lit(lit, new Color(0.30f, 0.14f, 0.11f), 0.02f, 0.16f);
            _stone = Lit(lit, new Color(0.70f, 0.67f, 0.60f), 0.02f, 0.25f);
            _cream = Lit(lit, new Color(0.92f, 0.87f, 0.76f), 0.02f, 0.28f);
            _walnut = Lit(lit, new Color(0.22f, 0.13f, 0.08f), 0.04f, 0.42f);
            _walnutLight = Lit(lit, new Color(0.45f, 0.29f, 0.15f), 0.03f, 0.38f);
            _parquet = Lit(lit, new Color(0.34f, 0.20f, 0.10f), 0.03f, 0.50f);
            _felt = Lit(lit, new Color(0.06f, 0.32f, 0.20f), 0.0f, 0.15f);
            _crimson = Lit(lit, new Color(0.66f, 0.11f, 0.14f), 0.05f, 0.35f);
            _crimsonDeep = Lit(lit, new Color(0.38f, 0.06f, 0.10f), 0.04f, 0.30f);
            _brass = Lit(lit, new Color(0.80f, 0.63f, 0.26f), 0.84f, 0.78f);
            _chrome = Lit(lit, new Color(0.80f, 0.84f, 0.88f), 0.88f, 0.92f);
            _steel = Lit(lit, new Color(0.55f, 0.58f, 0.62f), 0.78f, 0.60f);
            _steelDark = Lit(lit, new Color(0.16f, 0.18f, 0.21f), 0.68f, 0.52f);
            _obsidian = Lit(lit, new Color(0.07f, 0.08f, 0.11f), 0.26f, 0.72f);
            _concrete = Lit(lit, new Color(0.26f, 0.27f, 0.28f), 0.05f, 0.22f);
            _concreteLight = Lit(lit, new Color(0.50f, 0.50f, 0.49f), 0.04f, 0.24f);
            _rubber = Lit(lit, new Color(0.08f, 0.08f, 0.09f), 0.02f, 0.16f);
            _corrug = Lit(lit, new Color(0.46f, 0.50f, 0.52f), 0.60f, 0.40f);
            _rust = Lit(lit, new Color(0.50f, 0.22f, 0.12f), 0.35f, 0.30f);
            _hazard = Lit(lit, new Color(0.92f, 0.72f, 0.10f), 0.12f, 0.54f);
            _glass = Glass(lit, new Color(0.46f, 0.74f, 0.86f, 0.24f));
            _smoked = Glass(lit, new Color(0.10f, 0.12f, 0.22f, 0.50f));
            _velvet = Lit(lit, new Color(0.26f, 0.10f, 0.28f), 0.02f, 0.20f);
            _leather = Lit(lit, new Color(0.30f, 0.14f, 0.08f), 0.03f, 0.40f);
            _wreckGreen = Lit(lit, new Color(0.22f, 0.40f, 0.26f), 0.30f, 0.28f);
            _wreckBlue = Lit(lit, new Color(0.20f, 0.34f, 0.58f), 0.30f, 0.28f);
            _wreckBeige = Lit(lit, new Color(0.62f, 0.55f, 0.40f), 0.30f, 0.26f);
            _wreckWhite = Lit(lit, new Color(0.78f, 0.78f, 0.74f), 0.30f, 0.30f);
            _paint = Lit(lit, new Color(0.80f, 0.30f, 0.12f), 0.20f, 0.40f);
            _tireMat = Lit(lit, new Color(0.12f, 0.12f, 0.13f), 0.02f, 0.10f);
            _cageMat = Lit(lit, new Color(0.30f, 0.33f, 0.36f), 0.70f, 0.40f);

            _gold = Glow(emi, new Color(1f, 0.80f, 0.26f), new Color(2.3f, 1.65f, 0.40f));
            _cyan = Glow(emi, new Color(0.18f, 0.92f, 1f), new Color(0.35f, 2.1f, 2.4f));
            _magenta = Glow(emi, new Color(1f, 0.22f, 0.68f), new Color(2.4f, 0.40f, 1.55f));
            _warm = Glow(emi, new Color(1f, 0.88f, 0.62f), new Color(2.2f, 1.75f, 0.95f));
            _red = Glow(emi, new Color(1f, 0.20f, 0.18f), new Color(2.6f, 0.30f, 0.24f));
            _amber = Glow(emi, new Color(1f, 0.56f, 0.10f), new Color(2.8f, 1.35f, 0.18f));
            _green = Glow(emi, new Color(0.25f, 0.95f, 0.42f), new Color(0.45f, 2.2f, 0.85f));
            _white = Glow(emi, new Color(0.86f, 0.95f, 1f), new Color(2.0f, 2.35f, 2.6f));
            _violet = Glow(emi, new Color(0.62f, 0.28f, 1f), new Color(1.45f, 0.50f, 2.6f));
            _accent = new[] { _crimson, _felt, _velvet, Lit(lit, new Color(0.16f, 0.30f, 0.62f), 0.1f, 0.4f), _hazard, Lit(lit, new Color(0.85f, 0.45f, 0.15f), 0.1f, 0.4f) };
        }

        private Material Lit(Shader s, Color c, float metal, float smooth)
        {
            Material m = new Material(s);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            _owned.Add(m);
            return m;
        }

        private Material Glass(Shader s, Color c)
        {
            Material m = Lit(s, c, 0.10f, 0.95f);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            return m;
        }

        private Material Glow(Shader s, Color b, Color e)
        {
            Material m = new Material(s);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", b);
            if (m.HasProperty("_Color")) m.SetColor("_Color", b);
            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", e); }
            _owned.Add(m);
            return m;
        }

        // ------------------------------------------------------------------ primitives (local to _root / given parent)

        private static GameObject Box(Transform p, string n, Vector3 pos, Vector3 size, Material m, bool collide = false, Quaternion? rot = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n;
            Collider c = go.GetComponent<Collider>();
            if (!collide && c != null) Destroy(c);
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.transform.localScale = size;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && m != null) r.sharedMaterial = m;
            return go;
        }

        /// <summary>Box with its bottom sitting at baseY (grounded helper).</summary>
        private static GameObject BoxG(Transform p, string n, float x, float baseY, float z, Vector3 size, Material m, bool collide = false)
        {
            return Box(p, n, new Vector3(x, baseY + size.y * 0.5f, z), size, m, collide);
        }

        private static GameObject Cyl(Transform p, string n, Vector3 pos, float dia, float height, Material m, Quaternion? rot = null, bool collide = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = n;
            Collider c = go.GetComponent<Collider>();
            if (!collide && c != null) Destroy(c);
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.transform.localScale = new Vector3(dia, height * 0.5f, dia);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && m != null) r.sharedMaterial = m;
            return go;
        }

        private static GameObject Sph(Transform p, string n, Vector3 pos, Vector3 size, Material m)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = n;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && m != null) r.sharedMaterial = m;
            return go;
        }

        private static GameObject Group(Transform p, string n, Vector3 pos, float yaw = 0f)
        {
            GameObject go = new GameObject(n);
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        private static void Light(Transform p, string n, Vector3 pos, Color col, float intensity, float range)
        {
            GameObject go = new GameObject(n);
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        /// <summary>Text label. yaw 0 = surface normal faces +Z (reads from the front).</summary>
        private TextMesh Label(Transform p, string n, string text, Vector3 pos, float yaw, float letterH, Color col)
        {
            GameObject go = new GameObject(n);
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw + 180f, 0f);
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = _font;
            tm.fontSize = 100;
            tm.characterSize = letterH * 0.1f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = col;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && _font != null) mr.sharedMaterial = _textMat != null ? _textMat : _font.material;
            return tm;
        }

        /// <summary>Depth-tested label material (Underlord/TextDepth, ZTest LEqual) for every TextMesh this builder
        /// creates: the stock font material draws through geometry. Null when the shader is missing.</summary>
        private static Material TextDepthMat(Font font, List<Material> owned)
        {
            if (font == null) return null;
            Shader sh = null;
            try { sh = Shader.Find("Underlord/TextDepth"); } catch (Exception) { sh = null; }
            if (sh == null) return null;
            Material m = new Material(sh);
            if (font.material != null)
            {
                m.mainTexture = font.material.mainTexture;
                if (m.HasProperty("_TextureRgb")) m.SetFloat("_TextureRgb", 0f);
                if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            }
            if (owned != null) owned.Add(m);
            return m;
        }

        /// <summary>Solid wall segment along X (thickness along Z) or along Z, with a collider.</summary>
        private static GameObject Wall(Transform p, string n, float x0, float z0, float x1, float z1, float y0, float y1, float thick, Material m, bool collide = true)
        {
            Vector3 c = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            float lx = Mathf.Abs(x1 - x0), lz = Mathf.Abs(z1 - z0);
            Vector3 s = new Vector3(Mathf.Max(lx, thick), y1 - y0, Mathf.Max(lz, thick));
            return Box(p, n, c, s, m, collide);
        }

        // ------------------------------------------------------------------ hooks (identical pattern to legacy builders)

        private void StoreCounter(Transform parent, string name, Vector3 pos, string title, string productId, string siteId, Material body, Material glow, float yaw)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.layer = 8;
            Transform t = go.transform;
            Box(t, "Plinth", new Vector3(0f, 0.04f, 0f), new Vector3(1.08f, 0.08f, 0.58f), _obsidian);
            Box(t, "Desk", new Vector3(0f, 0.50f, 0f), new Vector3(1.05f, 0.92f, 0.56f), body);
            Box(t, "Top", new Vector3(0f, 0.99f, 0f), new Vector3(1.12f, 0.06f, 0.62f), _chrome);
            Box(t, "GlowStrip", new Vector3(0f, 0.86f, 0.29f), new Vector3(0.96f, 0.05f, 0.03f), glow);
            Box(t, "Register", new Vector3(0.22f, 1.13f, 0f), new Vector3(0.32f, 0.22f, 0.26f), _obsidian);
            Box(t, "Screen", new Vector3(0.22f, 1.15f, 0.135f), new Vector3(0.24f, 0.12f, 0.02f), glow);
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.58f, 0f);
            col.size = new Vector3(1.16f, 1.16f, 0.68f);
            SchemeStoreCounterInteractable store = go.AddComponent<SchemeStoreCounterInteractable>();
            store.Configure(title, productId, siteId);
        }

        private void ProcessBench(Transform parent, string name, Vector3 pos, string title, string productId, Material body, Material glow, float yaw)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.layer = 8;
            Transform t = go.transform;
            Box(t, "Plinth", new Vector3(0f, 0.04f, 0f), new Vector3(1.04f, 0.08f, 0.58f), _obsidian);
            Box(t, "BenchBase", new Vector3(0f, 0.48f, 0f), new Vector3(1.00f, 0.88f, 0.56f), body);
            Box(t, "WorkTop", new Vector3(0f, 0.95f, 0f), new Vector3(1.08f, 0.06f, 0.62f), _chrome);
            Box(t, "Apparatus", new Vector3(0f, 1.18f, 0f), new Vector3(0.46f, 0.40f, 0.34f), _obsidian);
            Box(t, "StatusLED", new Vector3(0f, 1.24f, 0.18f), new Vector3(0.34f, 0.10f, 0.02f), glow);
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.62f, 0f);
            col.size = new Vector3(1.12f, 1.24f, 0.68f);
            SchemeProcessBenchInteractable bench = go.AddComponent<SchemeProcessBenchInteractable>();
            bench.Configure(title, productId);
        }

        // ------------------------------------------------------------------ shared building parts

        private Transform BeginBuilding(string name, LotFrame f)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(f.cx, f.y, f.cz);
            go.transform.rotation = Quaternion.Euler(0f, f.yaw, 0f);
            _root = go.transform;
            // ground pad: world y -0.02 (GrandTownBuilder.GroundTopY) .. +0.05, so the apron sits on the
            // grand ground top (f.y = LotGroundY 0.02 -> local -0.04..+0.03) and nothing floats over terrain
            Box(_root, "LotPad", new Vector3(0f, -0.005f, 0f), new Vector3(f.w, 0.07f, f.d), _concreteLight, false);
            return _root;
        }

        private static void WindowFrame(Transform p, Material frame, Material glass, string n, float cx, float cy, float z, float w, float h, bool collide)
        {
            Box(p, n + "_Glass", new Vector3(cx, cy, z), new Vector3(w, h, 0.06f), glass, collide);
            float t = 0.10f;
            Box(p, n + "_T", new Vector3(cx, cy + h * 0.5f, z), new Vector3(w + 2 * t, t, 0.2f), frame);
            Box(p, n + "_B", new Vector3(cx, cy - h * 0.5f, z), new Vector3(w + 2 * t, t, 0.2f), frame);
            Box(p, n + "_L", new Vector3(cx - w * 0.5f, cy, z), new Vector3(t, h, 0.2f), frame);
            Box(p, n + "_R", new Vector3(cx + w * 0.5f, cy, z), new Vector3(t, h, 0.2f), frame);
            Box(p, n + "_M", new Vector3(cx, cy, z), new Vector3(0.06f, h, 0.14f), frame);
        }

        /// <summary>Roof slab, parapet and cornice on four sides (front is +Z).</summary>
        private void RoofAndParapet(float x0, float x1, float zb, float zf, float y, Material slab, Material parapet, Material cornice)
        {
            Box(_root, "RoofSlab", new Vector3((x0 + x1) * 0.5f, y + 0.15f, (zb + zf) * 0.5f), new Vector3(x1 - x0 + 0.4f, 0.3f, zf - zb + 0.4f), slab, true);
            float py = y + 0.3f + 0.45f;
            Wall(_root, "Parapet_F", x0 - 0.2f, zf + 0.15f, x1 + 0.2f, zf + 0.15f, y + 0.3f, y + 1.2f, 0.3f, parapet, false);
            Wall(_root, "Parapet_B", x0 - 0.2f, zb - 0.15f, x1 + 0.2f, zb - 0.15f, y + 0.3f, y + 1.2f, 0.3f, parapet, false);
            Wall(_root, "Parapet_L", x0 - 0.15f, zb, x0 - 0.15f, zf, y + 0.3f, y + 1.2f, 0.3f, parapet, false);
            Wall(_root, "Parapet_R", x1 + 0.15f, zb, x1 + 0.15f, zf, y + 0.3f, y + 1.2f, 0.3f, parapet, false);
            Box(_root, "Cornice_F", new Vector3((x0 + x1) * 0.5f, y + 1.25f, zf + 0.25f), new Vector3(x1 - x0 + 0.9f, 0.16f, 0.6f), cornice);
            Box(_root, "Cornice_L", new Vector3(x0 - 0.25f, y + 1.25f, (zb + zf) * 0.5f), new Vector3(0.6f, 0.16f, zf - zb + 0.9f), cornice);
            Box(_root, "Cornice_R", new Vector3(x1 + 0.25f, y + 1.25f, (zb + zf) * 0.5f), new Vector3(0.6f, 0.16f, zf - zb + 0.9f), cornice);
            Box(_root, "Cornice_B", new Vector3((x0 + x1) * 0.5f, y + 1.25f, zb - 0.25f), new Vector3(x1 - x0 + 0.9f, 0.16f, 0.6f), cornice);
            if (py < 0f) return;
        }

        /// <summary>Door blocker + sign driven by the lot unlock level.</summary>
        private void MakeGate(Transform parent, string name, float doorX, float zf, float doorW, float doorH, int unlockLevel, Material doorMat)
        {
            if (unlockLevel <= 1) return; // open from the start (Downtown Pack & Card Shop on its level-1 lot)
            GameObject g = Group(parent, name, new Vector3(doorX, 0f, zf));
            GameObject panel = Box(g.transform, "LockedDoorPanel", new Vector3(0f, Slab + doorH * 0.5f, 0.0f), new Vector3(doorW, doorH, 0.14f), doorMat, true);
            Box(panel.transform, "LockBar", new Vector3(0f, 0f, 0.6f), new Vector3(0.9f, 0.06f, 0.4f), _red);
            GameObject sign = Group(g.transform, "LockedSign", new Vector3(0f, Slab + doorH * 0.5f, 0.2f));
            Label(sign.transform, "LockText", "LOCKED  LV " + unlockLevel, Vector3.zero, 0f, 0.28f, new Color(1f, 0.35f, 0.3f));
            GateWatcher gw = g.AddComponent<GateWatcher>();
            gw.Level = unlockLevel;
            gw.Closed = new[] { panel, sign };
        }

        private sealed class GateWatcher : MonoBehaviour
        {
            public int Level;
            public GameObject[] Closed;
            private float _next;
            private void Update()
            {
                if (Time.unscaledTime < _next) return;
                _next = Time.unscaledTime + 0.5f;
                int lv = 1;
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.State != null && gm.State.player != null) lv = Mathf.Max(1, gm.State.player.level);
                if (lv < Level) return;
                for (int i = 0; i < Closed.Length; i++) if (Closed[i] != null) Destroy(Closed[i]);
                Destroy(this);
            }
        }

        private sealed class Spinner : MonoBehaviour
        {
            public float DegPerSec = 40f;
            private void Update() { transform.Rotate(0f, DegPerSec * Time.deltaTime, 0f, Space.Self); }
        }

        private sealed class Pulse : MonoBehaviour
        {
            public Light L; public float Base = 1.2f; public float Amp = 0.5f; public float Speed = 3f;
            private void Update() { if (L != null) L.intensity = Base + Mathf.Sin(Time.time * Speed) * Amp; }
        }

        private static void Stair(Transform p, string n, float x, float zStart, float dz, float width, int steps, float rise, Material m)
        {
            // steps climb toward -Z if dz < 0 (zStart is the lowest step front). Solid block steps with colliders, grounded.
            for (int i = 0; i < steps; i++)
            {
                float h = Slab + (i + 1) * rise;
                float z = zStart + dz * i;
                Box(p, n + i, new Vector3(x, h * 0.5f, z), new Vector3(width, h, Mathf.Abs(dz)), m, true);
            }
        }

        private void Chair(Transform p, string n, float x, float z, float yaw, Material seat, float baseY)
        {
            GameObject g = Group(p, n, new Vector3(x, baseY, z), yaw);
            Box(g.transform, "Seat", new Vector3(0f, 0.45f, 0f), new Vector3(0.46f, 0.07f, 0.46f), seat);
            Box(g.transform, "Back", new Vector3(0f, 0.78f, -0.21f), new Vector3(0.46f, 0.6f, 0.06f), seat);
            for (int i = 0; i < 4; i++)
                Box(g.transform, "Leg" + i, new Vector3((i % 2 == 0 ? -1 : 1) * 0.19f, 0.21f, (i < 2 ? -1 : 1) * 0.19f), new Vector3(0.05f, 0.42f, 0.05f), _walnut);
        }

        private void Stool(Transform p, string n, float x, float z, float baseY, Material seat)
        {
            GameObject g = Group(p, n, new Vector3(x, baseY, z));
            Cyl(g.transform, "Post", new Vector3(0f, 0.34f, 0f), 0.08f, 0.68f, _chrome);
            Cyl(g.transform, "Seat", new Vector3(0f, 0.70f, 0f), 0.42f, 0.10f, seat);
            Cyl(g.transform, "Foot", new Vector3(0f, 0.02f, 0f), 0.36f, 0.04f, _chrome);
        }

        // ================================================================== 1. PACK & CARD SHOP

        private void BuildPackShop(LotFrame f)
        {
            Transform r = BeginBuilding("Grand_PackShop", f);
            float W = Mathf.Min(f.w - 1.0f, 14f);
            float D = Mathf.Min(f.d - 1.5f, 16.5f);
            float x0 = -W * 0.5f, x1 = W * 0.5f;
            float zb = -f.d * 0.5f + 0.75f, zf = zb + D;
            float cz = (zb + zf) * 0.5f;
            float doorW = 2.8f, doorH = 3.1f;

            // --- ground slab + floors
            Box(r, "Slab", new Vector3(0f, Slab * 0.5f, cz), new Vector3(W, Slab, D), _concrete, true);
            Box(r, "ParquetFloor", new Vector3(0f, Slab + 0.01f, cz), new Vector3(W - 0.5f, 0.02f, D - 0.5f), _parquet);
            for (int i = 0; i < 6; i++)
                Box(r, "FloorInlay" + i, new Vector3(0f, Slab + 0.025f, zb + 1.5f + i * 2.5f), new Vector3(W - 0.6f, 0.008f, 0.06f), _brass);
            // checker rug under the main hall
            for (int gx = 0; gx < 6; gx++)
                for (int gz = 0; gz < 7; gz++)
                    Box(r, "Rug_" + gx + "_" + gz, new Vector3(-2.6f + gx * 0.9f + 0.45f, Slab + 0.03f, zf - 2.6f - gz * 0.9f), new Vector3(0.88f, 0.012f, 0.88f), ((gx + gz) % 2 == 0) ? _crimson : _cream);

            // --- walls (brick exterior, wood paneled interior skin)
            float wallTop = RoofY;
            Wall(r, "Wall_Back", x0, zb, x1, zb, 0f, wallTop, WallT, _brick);
            Wall(r, "Wall_Left", x0, zb, x0, zf, 0f, wallTop, WallT, _brick);
            Wall(r, "Wall_Right", x1, zb, x1, zf, 0f, wallTop, WallT, _brick);
            // front wall: door in the centre, display windows either side, upper-floor arched windows
            float sideW = (W - doorW) * 0.5f;
            Wall(r, "Front_PierL", x0, zf, x0 + 0.9f, zf, 0f, StoreyH, WallT, _stone);
            Wall(r, "Front_PierR", x1 - 0.9f, zf, x1, zf, 0f, StoreyH, WallT, _stone);
            Wall(r, "Front_PierDoorL", -doorW * 0.5f - 0.7f, zf, -doorW * 0.5f, zf, 0f, StoreyH, WallT, _stone);
            Wall(r, "Front_PierDoorR", doorW * 0.5f, zf, doorW * 0.5f + 0.7f, zf, 0f, StoreyH, WallT, _stone);
            Wall(r, "Front_Lintel", -doorW * 0.5f, zf, doorW * 0.5f, zf, doorH, StoreyH, WallT, _stone);
            Wall(r, "Front_Spandrel", x0, zf, x1, zf, StoreyH, StoreyH + 0.5f, WallT, _stone);
            Wall(r, "Front_Upper", x0, zf, x1, zf, StoreyH + 0.5f, wallTop, WallT, _brick);
            // display window kneewalls + glass
            float wx = (x0 + 0.9f + (-doorW * 0.5f - 0.7f)) * 0.5f;
            float ww = (-doorW * 0.5f - 0.7f) - (x0 + 0.9f);
            for (int s = -1; s <= 1; s += 2)
            {
                float cxw = s * Mathf.Abs(wx);
                Wall(r, "Knee" + s, cxw - ww * 0.5f, zf, cxw + ww * 0.5f, zf, 0f, 0.7f, WallT, _walnut);
                WindowFrame(r, _brass, _glass, "ShopWindow" + s, cxw, 0.7f + 1.1f, zf + 0.02f, ww, 2.2f, true);
                Box(r, "WinHeader" + s, new Vector3(cxw, StoreyH - 0.3f, zf + 0.06f), new Vector3(ww + 0.3f, 0.5f, 0.1f), _walnut);
                // window display stage (grounded) with showcase cards
                BoxG(r, "WinStage" + s, cxw, Slab, zf - 0.8f, new Vector3(ww - 0.6f, 0.5f, 1.0f), _crimsonDeep);
                for (int c = 0; c < 4; c++)
                {
                    float px = cxw - 1.2f + c * 0.8f;
                    Box(r, "WinCard" + s + c, new Vector3(px, Slab + 1.05f, zf - 0.8f), new Vector3(0.42f, 0.58f, 0.04f), _accent[(c + (s > 0 ? 2 : 0)) % _accent.Length], false, Quaternion.Euler(-12f, 0f, 0f));
                    Box(r, "WinCardEdge" + s + c, new Vector3(px, Slab + 1.35f, zf - 0.76f), new Vector3(0.44f, 0.03f, 0.05f), _gold);
                    Box(r, "WinCardStand" + s + c, new Vector3(px, Slab + 0.6f, zf - 0.8f), new Vector3(0.05f, 0.18f, 0.05f), _brass);
                }
                Light(r, "WinGlow" + s, new Vector3(cxw, StoreyH - 0.6f, zf - 1.0f), new Color(1f, 0.82f, 0.5f), 2.0f, 6f);
            }
            // arched upper windows (3) with warm glow
            for (int i = 0; i < 3; i++)
            {
                float ux = -4.3f + i * 4.3f;
                WindowFrame(r, _cream, _glass, "UpWin" + i, ux, StoreyH + 2.4f, zf + 0.02f, 2.6f, 2.4f, false);
                Box(r, "UpArch" + i, new Vector3(ux, StoreyH + 3.8f, zf + 0.05f), new Vector3(3.0f, 0.3f, 0.2f), _cream);
                Box(r, "UpSill" + i, new Vector3(ux, StoreyH + 1.1f, zf + 0.15f), new Vector3(3.0f, 0.14f, 0.4f), _stone);
                Light(r, "UpGlow" + i, new Vector3(ux, StoreyH + 2.4f, zf - 1.0f), new Color(1f, 0.8f, 0.5f), 1.5f, 5f);
            }
            // vertical brick buttress strips
            for (int i = 0; i < 5; i++)
                Box(r, "Pilaster" + i, new Vector3(x0 + 0.1f + i * (W - 0.2f) / 4f, wallTop * 0.5f, zf + 0.12f), new Vector3(0.36f, wallTop, 0.16f), _brickDark);
            // side-wall brick banding (so flanks do not read flat)
            for (int i = 0; i < 4; i++)
            {
                Box(r, "BandL" + i, new Vector3(x0 - 0.1f, 1.8f + i * 1.8f, cz), new Vector3(0.1f, 0.14f, D), _stone);
                Box(r, "BandR" + i, new Vector3(x1 + 0.1f, 1.8f + i * 1.8f, cz), new Vector3(0.1f, 0.14f, D), _stone);
            }
            // doorway frame & double doors (open leaves) + step
            Box(r, "DoorFrameL", new Vector3(-doorW * 0.5f, doorH * 0.5f, zf + 0.1f), new Vector3(0.14f, doorH, 0.3f), _brass);
            Box(r, "DoorFrameR", new Vector3(doorW * 0.5f, doorH * 0.5f, zf + 0.1f), new Vector3(0.14f, doorH, 0.3f), _brass);
            Box(r, "DoorFrameT", new Vector3(0f, doorH, zf + 0.1f), new Vector3(doorW + 0.14f, 0.14f, 0.3f), _brass);
            Box(r, "DoorStep", new Vector3(0f, 0.04f, zf + 0.6f), new Vector3(doorW + 0.6f, 0.08f, 1.0f), _stone);
            Box(r, "Door_OpenLeafL", new Vector3(-doorW * 0.5f - 0.05f, doorH * 0.5f, zf + 0.7f), new Vector3(0.06f, doorH, 1.3f), _glass, false);
            Box(r, "Door_OpenLeafR", new Vector3(doorW * 0.5f + 0.05f, doorH * 0.5f, zf + 0.7f), new Vector3(0.06f, doorH, 1.3f), _glass, false);

            // striped awning across the whole street frontage (supported by posts - grounded)
            int stripes = 14;
            float sw = (W - 0.4f) / stripes;
            for (int s = 0; s < stripes; s++)
            {
                float sx = x0 + 0.2f + sw * (s + 0.5f);
                Material sm = (s % 2 == 0) ? _crimson : _cream;
                Box(r, "Awning" + s, new Vector3(sx, StoreyH + 0.05f, zf + 0.95f), new Vector3(sw, 0.08f, 2.0f), sm, false, Quaternion.Euler(14f, 0f, 0f));
                Box(r, "Valance" + s, new Vector3(sx, StoreyH - 0.45f, zf + 1.93f), new Vector3(sw, 0.34f, 0.05f), sm);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Cyl(r, "AwningPost" + s, new Vector3(s * (x1 - 0.5f), StoreyH * 0.5f - 0.1f, zf + 1.9f), 0.1f, StoreyH - 0.2f + 0.0f, _brass);
            }
            // brass storefront lettering on the fascia
            Box(r, "FasciaPlate", new Vector3(0f, StoreyH + 0.9f, zf + 0.12f), new Vector3(8.6f, 0.8f, 0.1f), _walnut);
            Label(r, "FasciaText", "PACK & CARD EMPORIUM", new Vector3(0f, StoreyH + 0.9f, zf + 0.2f), 0f, 0.5f, new Color(0.96f, 0.78f, 0.30f));

            // roofline: parapet, cornice, stepped gable, dome turret, rotating neon card sign
            RoofAndParapet(x0, x1, zb, zf, wallTop, _brickDark, _brick, _stone);
            Box(r, "Gable_Step1", new Vector3(0f, wallTop + 1.95f, zf - 0.1f), new Vector3(8f, 1.5f, 0.4f), _brick);
            Box(r, "Gable_Step2", new Vector3(0f, wallTop + 3.0f, zf - 0.1f), new Vector3(5f, 0.9f, 0.4f), _brick);
            Box(r, "Gable_Step3", new Vector3(0f, wallTop + 3.7f, zf - 0.1f), new Vector3(2.4f, 0.6f, 0.4f), _stone);
            Box(r, "Gable_Cap", new Vector3(0f, wallTop + 4.1f, zf - 0.1f), new Vector3(2.9f, 0.16f, 0.6f), _stone);
            // turret at front-right corner
            float tx = x1 - 1.3f, tzp = zf - 1.3f;
            Cyl(r, "Turret", new Vector3(tx, wallTop + 2.2f, tzp), 2.4f, 2.0f, _brick);
            Cyl(r, "TurretRing", new Vector3(tx, wallTop + 3.25f, tzp), 2.8f, 0.2f, _stone);
            Sph(r, "TurretDome", new Vector3(tx, wallTop + 3.6f, tzp), new Vector3(2.6f, 2.0f, 2.6f), _crimsonDeep);
            Cyl(r, "TurretFinial", new Vector3(tx, wallTop + 5.1f, tzp), 0.08f, 1.0f, _brass);
            Sph(r, "TurretBall", new Vector3(tx, wallTop + 5.65f, tzp), new Vector3(0.22f, 0.22f, 0.22f), _brass);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f * Mathf.Deg2Rad;
                Box(r, "TurretWin" + i, new Vector3(tx + Mathf.Sin(a) * 1.21f, wallTop + 2.3f, tzp + Mathf.Cos(a) * 1.21f), new Vector3(0.5f, 0.9f, 0.5f), _warm, false, Quaternion.Euler(0f, i * 90f, 0f));
            }
            // rotating neon playing-card sign on the roof (left side of gable)
            GameObject spin = Group(r, "RotatingCardSign", new Vector3(-4.2f, wallTop + 2.3f, zf - 1.2f));
            spin.AddComponent<Spinner>().DegPerSec = 38f;
            Cyl(r, "SignMast", new Vector3(-4.2f, wallTop + 1.1f, zf - 1.2f), 0.14f, 2.0f, _steelDark);
            Transform st = spin.transform;
            Box(st, "CardBack", new Vector3(0f, 0f, 0f), new Vector3(1.9f, 2.7f, 0.12f), _obsidian);
            Box(st, "NeonT", new Vector3(0f, 1.2f, 0.07f), new Vector3(1.6f, 0.07f, 0.04f), _gold);
            Box(st, "NeonB", new Vector3(0f, -1.2f, 0.07f), new Vector3(1.6f, 0.07f, 0.04f), _gold);
            Box(st, "NeonL", new Vector3(-0.8f, 0f, 0.07f), new Vector3(0.07f, 2.4f, 0.04f), _gold);
            Box(st, "NeonR", new Vector3(0.8f, 0f, 0.07f), new Vector3(0.07f, 2.4f, 0.04f), _gold);
            Box(st, "Diamond", new Vector3(0f, 0f, 0.08f), new Vector3(0.7f, 0.7f, 0.05f), _red, false, Quaternion.Euler(0f, 0f, 45f));
            Box(st, "NeonBackT", new Vector3(0f, 1.2f, -0.07f), new Vector3(1.6f, 0.07f, 0.04f), _cyan);
            Box(st, "NeonBackB", new Vector3(0f, -1.2f, -0.07f), new Vector3(1.6f, 0.07f, 0.04f), _cyan);
            Box(st, "SpadeBack", new Vector3(0f, 0f, -0.08f), new Vector3(0.7f, 0.7f, 0.05f), _cyan, false, Quaternion.Euler(0f, 0f, 45f));
            Light(r, "SignGlow", new Vector3(-4.2f, wallTop + 2.3f, zf - 0.2f), new Color(1f, 0.8f, 0.4f), 3f, 9f);
            // rooftop vent boxes
            Box(r, "RoofVentA", new Vector3(-1.5f, wallTop + 0.85f, zb + 3f), new Vector3(1.6f, 0.9f, 1.2f), _steelDark);
            Box(r, "RoofVentB", new Vector3(2.5f, wallTop + 0.85f, zb + 4f), new Vector3(1.2f, 0.9f, 1.2f), _steelDark);

            // --- interior
            // wood-paneled inner skin
            Wall(r, "Panel_Back", x0 + 0.16f, zb + 0.17f, x1 - 0.16f, zb + 0.17f, Slab, StoreyH, 0.04f, _walnut, false);
            Wall(r, "Panel_Left", x0 + 0.17f, zb + 0.2f, x0 + 0.17f, zf - 0.2f, Slab, StoreyH, 0.04f, _walnut, false);
            Wall(r, "Panel_Right", x1 - 0.17f, zb + 0.2f, x1 - 0.17f, zf - 0.2f, Slab, StoreyH, 0.04f, _walnut, false);
            Box(r, "Wainscot_Cap", new Vector3(0f, 1.2f, zb + 0.2f), new Vector3(W - 0.4f, 0.06f, 0.08f), _brass);

            // mezzanine collectors loft over the back 5.8m (supports + slab + brass rail)
            float mz0 = zb + 0.15f, mz1 = zb + 6.2f;
            Box(r, "Mezz_Slab", new Vector3(0f, L2 - 0.15f, (mz0 + mz1) * 0.5f), new Vector3(W - 0.3f, 0.3f, mz1 - mz0), _walnut, true);
            Box(r, "Mezz_Floor", new Vector3(0f, L2 + 0.005f, (mz0 + mz1) * 0.5f - 0.0f), new Vector3(W - 0.4f, 0.02f, mz1 - mz0 - 0.1f), _parquet);
            for (int i = 0; i < 4; i++)
                Cyl(r, "Mezz_Col" + i, new Vector3(-W * 0.5f + 2.5f + i * (W - 5f) / 3f, Slab + (L2 - Slab - 0.3f) * 0.5f, mz1 - 0.2f), 0.26f, L2 - Slab - 0.3f, _brass, null, true);
            // rail with brass balusters along front edge of mezzanine (leaving the stair opening on the left)
            float railX0 = x0 + 2.0f;
            for (int i = 0; i <= 18; i++)
                Cyl(r, "Baluster" + i, new Vector3(railX0 + i * ((x1 - 0.2f - railX0) / 18f), L2 + 0.5f, mz1 - 0.08f), 0.04f, 1.0f, _brass);
            Box(r, "Mezz_RailTop", new Vector3((railX0 + x1 - 0.2f) * 0.5f, L2 + 1.0f, mz1 - 0.08f), new Vector3(x1 - 0.2f - railX0, 0.07f, 0.1f), _brass, true);
            Box(r, "Mezz_RailTopCollider", new Vector3((railX0 + x1 - 0.2f) * 0.5f, L2 + 0.5f, mz1 - 0.08f), new Vector3(x1 - 0.2f - railX0, 1.0f, 0.08f), null, true).GetComponent<Renderer>().enabled = false;
            // side rails: left stair void edge
            Box(r, "Mezz_StairRail", new Vector3(x0 + 2.0f, L2 + 0.5f, mz1 - 0.3f), new Vector3(0.06f, 1.0f, 0.5f), _brass);
            // grand stair up the left wall (18 steps x 0.2 rise)
            Stair(r, "Stair", x0 + 1.15f, mz1 + 0.15f + 17 * 0.32f, -0.32f, 1.6f, 18, 0.2f, _walnutLight);
            Box(r, "StairRail", new Vector3(x0 + 2.0f, 2.0f, mz1 + 0.15f + 8.5f * 0.32f), new Vector3(0.05f, 0.9f, 5.4f), _brass, false, Quaternion.Euler(-Mathf.Atan2(L2 - 0.6f, 5.4f) * Mathf.Rad2Deg * 0.0f, 0f, 0f));
            // loft dressing: library shelves, display tables, armchairs, rug
            for (int i = 0; i < 3; i++)
            {
                BoxG(r, "LoftShelf" + i, -1.5f + i * 3.1f, L2, zb + 0.5f, new Vector3(2.8f, 2.4f, 0.4f), _walnutLight, true);
                for (int row = 0; row < 4; row++)
                    for (int b = 0; b < 8; b++)
                        Box(r, "LoftBook" + i + row + b, new Vector3(-2.7f + i * 3.1f + b * 0.32f, L2 + 0.35f + row * 0.55f, zb + 0.72f), new Vector3(0.22f, 0.38f, 0.1f), _accent[(i + row + b) % _accent.Length]);
            }
            Box(r, "LoftRug", new Vector3(1.8f, L2 + 0.02f, zb + 3.6f), new Vector3(5.0f, 0.02f, 2.6f), _crimsonDeep);
            for (int i = 0; i < 2; i++)
            {
                GameObject cs = Group(r, "LoftCase" + i, new Vector3(0.6f + i * 3.4f, L2, zb + 3.6f));
                BoxG(cs.transform, "Base", 0f, 0f, 0f, new Vector3(1.8f, 0.8f, 0.9f), _walnut, true);
                Box(cs.transform, "GlassTop", new Vector3(0f, 1.05f, 0f), new Vector3(1.76f, 0.5f, 0.86f), _glass);
                Box(cs.transform, "Card", new Vector3(0f, 0.84f, 0f), new Vector3(0.5f, 0.02f, 0.7f), _accent[i + 2]);
                Box(cs.transform, "Trim", new Vector3(0f, 0.82f, 0.46f), new Vector3(1.8f, 0.04f, 0.03f), _gold);
            }
            for (int i = 0; i < 2; i++)
            {
                GameObject ac = Group(r, "Armchair" + i, new Vector3(-3.9f + i * 1.8f, L2, zb + 4.5f), 160f - i * 40f);
                BoxG(ac.transform, "Seat", 0f, 0f, 0f, new Vector3(0.9f, 0.45f, 0.9f), _leather, true);
                BoxG(ac.transform, "Back", 0f, 0.4f, -0.4f, new Vector3(0.9f, 0.7f, 0.18f), _leather);
                BoxG(ac.transform, "ArmL", -0.5f, 0f, 0f, new Vector3(0.14f, 0.65f, 0.9f), _leather);
                BoxG(ac.transform, "ArmR", 0.5f, 0f, 0f, new Vector3(0.14f, 0.65f, 0.9f), _leather);
            }
            Cyl(r, "LoftLampStand", new Vector3(-5.5f, L2 + 0.8f, zb + 5.2f), 0.06f, 1.6f, _brass);
            Sph(r, "LoftLampShade", new Vector3(-5.5f, L2 + 1.7f, zb + 5.2f), new Vector3(0.5f, 0.4f, 0.5f), _warm);
            Light(r, "LoftLight", new Vector3(0f, L2 + 2.3f, zb + 3.5f), new Color(1f, 0.78f, 0.5f), 2.4f, 8f);
            Label(r, "LoftSign", "COLLECTORS LOFT", new Vector3(2.0f, L2 + 2.7f, mz1 - 0.2f), 0f, 0.3f, new Color(0.96f, 0.78f, 0.3f));

            // vault door: round steel door in a stone alcove, back-right wall, under the mezzanine
            float vx = x1 - 3.0f;
            Box(r, "Vault_Frame", new Vector3(vx, 1.55f, zb + 0.22f), new Vector3(2.8f, 2.8f, 0.14f), _brass);
            Cyl(r, "Vault_Door", new Vector3(vx, 1.55f, zb + 0.35f), 2.3f, 0.2f, _steel, Quaternion.Euler(90f, 0f, 0f));
            Cyl(r, "Vault_Ring", new Vector3(vx, 1.55f, zb + 0.46f), 1.7f, 0.06f, _steelDark, Quaternion.Euler(90f, 0f, 0f));
            Cyl(r, "Vault_Hub", new Vector3(vx, 1.55f, zb + 0.55f), 0.5f, 0.12f, _brass, Quaternion.Euler(90f, 0f, 0f));
            for (int i = 0; i < 3; i++)
                Box(r, "Vault_Spoke" + i, new Vector3(vx, 1.55f, zb + 0.64f), new Vector3(1.0f, 0.07f, 0.07f), _brass, false, Quaternion.Euler(0f, 0f, i * 60f));
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                Cyl(r, "Vault_Bolt" + i, new Vector3(vx + Mathf.Cos(a) * 1.05f, 1.55f + Mathf.Sin(a) * 1.05f, zb + 0.5f), 0.12f, 0.1f, _brass, Quaternion.Euler(90f, 0f, 0f));
            }
            Box(r, "Vault_HingeA", new Vector3(vx - 1.2f, 2.3f, zb + 0.5f), new Vector3(0.18f, 0.5f, 0.2f), _steelDark);
            Box(r, "Vault_HingeB", new Vector3(vx - 1.2f, 0.8f, zb + 0.5f), new Vector3(0.18f, 0.5f, 0.2f), _steelDark);
            Box(r, "Vault_Sign", new Vector3(vx, 3.1f, zb + 0.22f), new Vector3(2.0f, 0.3f, 0.06f), _red);
            Label(r, "Vault_Label", "VAULT - GRADED SLABS", new Vector3(vx, 3.1f, zb + 0.27f), 0f, 0.2f, Color.white);
            // stanchions (grounded) in front of vault
            for (int i = 0; i < 3; i++)
            {
                float sx2 = vx - 1.2f + i * 1.2f;
                Cyl(r, "Stanchion" + i, new Vector3(sx2, Slab + 0.45f, zb + 1.9f), 0.07f, 0.9f, _brass);
                Cyl(r, "StanchionBase" + i, new Vector3(sx2, Slab + 0.02f, zb + 1.9f), 0.3f, 0.04f, _brass);
                if (i < 2) Box(r, "Rope" + i, new Vector3(sx2 + 0.6f, Slab + 0.8f, zb + 1.9f), new Vector3(1.2f, 0.04f, 0.04f), _crimson);
            }

            // tournament table room: glass-walled bay, front-left of the mezzanine shadow (x -6.4..-0.4, z zb+6.6..zb+11.4)
            // keep stairs clear: stair is on x0+0.35..x0+1.95 ; room starts x0+2.6
            float rx0 = x0 + 2.6f, rx1 = rx0 + 6.6f, rz0 = mz1 + 0.8f, rz1 = rz0 + 5.0f;
            Wall(r, "TourneyWall_Back", rx0, rz0, rx1, rz0, Slab, StoreyH, 0.12f, _walnut);
            Wall(r, "TourneyWall_Right_A", rx1, rz0, rx1, rz0 + 1.6f, Slab, StoreyH, 0.12f, _walnut);
            Wall(r, "TourneyWall_Right_B", rx1, rz0 + 3.2f, rx1, rz1, Slab, StoreyH, 0.12f, _walnut);
            Box(r, "TourneyDoorHeader", new Vector3(rx1, 3.0f, rz0 + 2.4f), new Vector3(0.14f, 0.6f, 1.6f), _walnut);
            Wall(r, "TourneyWall_Front_Glass", rx0, rz1, rx1, rz1, Slab, StoreyH - 0.2f, 0.06f, _glass);
            Wall(r, "TourneyWall_Left", rx0, rz0, rx0, rz1, Slab, StoreyH, 0.12f, _walnut, false);
            Box(r, "TourneyCeiling", new Vector3((rx0 + rx1) * 0.5f, StoreyH - 0.1f, (rz0 + rz1) * 0.5f), new Vector3(rx1 - rx0, 0.12f, rz1 - rz0), _walnut);
            Label(r, "TourneySign", "TOURNAMENT ROOM", new Vector3(rx1 + 0.12f, 3.1f, rz0 + 2.4f), 90f, 0.2f, new Color(0.96f, 0.78f, 0.3f));
            for (int t = 0; t < 3; t++)
            {
                float tx2 = rx0 + 1.5f + t * 2.0f;
                float tz2 = (rz0 + rz1) * 0.5f;
                GameObject tb = Group(r, "TourneyTable" + t, new Vector3(tx2, Slab, tz2));
                BoxG(tb.transform, "Pedestal", 0f, 0f, 0f, new Vector3(0.22f, 0.72f, 0.22f), _walnut, true);
                BoxG(tb.transform, "Base", 0f, 0f, 0f, new Vector3(0.9f, 0.06f, 0.9f), _walnut);
                Box(tb.transform, "Top", new Vector3(0f, 0.76f, 0f), new Vector3(1.4f, 0.08f, 1.9f), _walnut, true);
                Box(tb.transform, "Felt", new Vector3(0f, 0.81f, 0f), new Vector3(1.3f, 0.02f, 1.8f), _felt);
                for (int c = 0; c < 6; c++)
                    Box(tb.transform, "TCard" + c, new Vector3(-0.4f + (c % 2) * 0.8f, 0.83f, -0.6f + (c / 2) * 0.6f), new Vector3(0.14f, 0.01f, 0.2f), _accent[(t + c) % _accent.Length], false, Quaternion.Euler(0f, c * 31f, 0f));
                for (int s = 0; s < 2; s++)
                    Chair(tb.transform, "Seat" + s, 0f, (s == 0 ? -1.3f : 1.3f), (s == 0 ? 0f : 180f), _leather, 0f);
            }
            Light(r, "TourneyLight", new Vector3((rx0 + rx1) * 0.5f, StoreyH - 0.4f, (rz0 + rz1) * 0.5f), new Color(0.9f, 1f, 0.9f), 2.0f, 7f);
            Box(r, "TourneyLamp", new Vector3((rx0 + rx1) * 0.5f, StoreyH - 0.25f, (rz0 + rz1) * 0.5f), new Vector3(5.0f, 0.06f, 0.5f), _white);

            // back-wall holo vitrine + three tiers of slab shelves beneath the mezzanine edge
            BoxG(r, "Vitrine", x1 - 6.2f, Slab, zb + 0.55f, new Vector3(3.6f, 0.9f, 0.7f), _walnutLight, true);
            Box(r, "VitrineTop", new Vector3(x1 - 6.2f, Slab + 1.0f, zb + 0.55f), new Vector3(3.7f, 0.06f, 0.78f), _glass);
            for (int c = 0; c < 6; c++)
                Box(r, "VitCard" + c, new Vector3(x1 - 7.6f + c * 0.55f, Slab + 0.93f, zb + 0.55f), new Vector3(0.28f, 0.02f, 0.4f), _accent[c % _accent.Length], false, Quaternion.Euler(0f, 0f, 0f));

            // hanging chandelier in the double-height hall
            Cyl(r, "ChandelierChain", new Vector3(0f, RoofY - 1.2f, zf - 4.5f), 0.04f, 2.4f, _brass);
            Cyl(r, "ChandelierRing", new Vector3(0f, RoofY - 2.5f, zf - 4.5f), 2.2f, 0.08f, _brass);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                Sph(r, "ChandBulb" + i, new Vector3(Mathf.Cos(a) * 1.05f, RoofY - 2.4f, zf - 4.5f + Mathf.Sin(a) * 1.05f), new Vector3(0.2f, 0.2f, 0.2f), _warm);
            }
            Light(r, "HallLight", new Vector3(0f, RoofY - 2.7f, zf - 4.5f), new Color(1f, 0.82f, 0.55f), 3.2f, 11f);
            Light(r, "HallLightFront", new Vector3(0f, 2.8f, zf - 1.2f), new Color(1f, 0.85f, 0.6f), 2.2f, 9f);
            Box(r, "HallCeilingBeamA", new Vector3(0f, RoofY - 0.15f, zf - 3f), new Vector3(W - 0.4f, 0.3f, 0.3f), _walnut);
            Box(r, "HallCeilingBeamB", new Vector3(0f, RoofY - 0.15f, zf - 7f), new Vector3(W - 0.4f, 0.3f, 0.3f), _walnut);
            Box(r, "HallCeiling", new Vector3(0f, RoofY - 0.02f, cz), new Vector3(W - 0.3f, 0.04f, D - 0.3f), _cream);

            // gameplay hooks: store counter left of door, seal bench right of door (same ids as legacy)
            StoreCounter(r, "PackShop_StoreCounter", new Vector3(x0 + 3.2f, Slab, zf - 4.6f), "Pack & Card Counter", "packs", "ashford_pack_shop", _walnutLight, _gold, 90f);
            ProcessBench(r, "PackShop_ProcessBench", new Vector3(x1 - 1.2f, Slab, zf - 4.6f), "Pack Seal & Holo Bench", "packs", _crimson, _cyan, -90f);
            // card racks: floor-standing spinner racks (grounded)
            for (int i = 0; i < 2; i++)
            {
                float rx = -1.0f + i * 2.6f;
                Cyl(r, "SpinnerRackPost" + i, new Vector3(rx, Slab + 0.9f, zf - 6.0f), 0.1f, 1.8f, _brass);
                Cyl(r, "SpinnerRackBase" + i, new Vector3(rx, Slab + 0.03f, zf - 6.0f), 0.6f, 0.06f, _brass);
                GameObject rack = Group(r, "SpinnerRack" + i, new Vector3(rx, Slab + 1.3f, zf - 6.0f));
                rack.AddComponent<Spinner>().DegPerSec = 14f;
                for (int c = 0; c < 4; c++)
                    Box(rack.transform, "Pack" + c, new Vector3(0f, -c * 0.34f, 0.3f), new Vector3(0.5f, 0.28f, 0.04f), _accent[(c + i) % _accent.Length]);
                Box(rack.transform, "Core", new Vector3(0f, -0.5f, 0f), new Vector3(0.5f, 1.4f, 0.4f), _walnut);
                Cyl(r, "RackCollider" + i, new Vector3(rx, Slab + 0.9f, zf - 6.0f), 0.6f, 1.8f, null, null, true).GetComponent<Renderer>().enabled = false;
            }

            // gate: level-locked doorway
            MakeGate(r, "Gate_Packs", 0f, zf + 0.05f, doorW, doorH, f.level, _steelDark);
            // street light & signage lamp pools
            Light(r, "StreetFrontGlow", new Vector3(0f, 3.2f, zf + 2.5f), new Color(1f, 0.8f, 0.5f), 2.6f, 10f);
            Light(r, "TurretGlow", new Vector3(tx, wallTop + 3f, tzp + 1.5f), new Color(1f, 0.4f, 0.4f), 1.4f, 7f);
            // sidewalk planters flanking entrance (grounded)
            for (int s = -1; s <= 1; s += 2)
            {
                BoxG(r, "Planter" + s, s * (doorW * 0.5f + 1.2f), 0.04f, zf + 1.2f, new Vector3(0.7f, 0.7f, 0.7f), _stone, true);
                Sph(r, "Shrub" + s, new Vector3(s * (doorW * 0.5f + 1.2f), 1.25f, zf + 1.2f), new Vector3(0.8f, 0.7f, 0.8f), _green);
            }
        }

        // ================================================================== 2. VAPE LOUNGE

        private void BuildVapeLounge(LotFrame f)
        {
            Transform r = BeginBuilding("Grand_VapeLounge", f);
            float W = Mathf.Min(f.w - 1.0f, 13.5f);
            float D = Mathf.Min(f.d - 1.5f, 16.5f);
            float x0 = -W * 0.5f, x1 = W * 0.5f;
            float zb = -f.d * 0.5f + 0.75f, zf = zb + D;
            float cz = (zb + zf) * 0.5f;
            float doorW = 2.8f, doorH = 3.1f;

            Box(r, "Slab", new Vector3(0f, Slab * 0.5f, cz), new Vector3(W, Slab, D), _obsidian, true);
            Box(r, "FloorGloss", new Vector3(0f, Slab + 0.01f, cz), new Vector3(W - 0.4f, 0.02f, D - 0.4f), _steelDark);
            // glowing floor LED grid lines
            for (int i = 0; i < 7; i++)
                Box(r, "FloorLedX" + i, new Vector3(x0 + 1.0f + i * (W - 2f) / 6f, Slab + 0.025f, cz), new Vector3(0.04f, 0.01f, D - 1.2f), (i % 2 == 0) ? _cyan : _magenta);
            for (int i = 0; i < 4; i++)
                Box(r, "FloorLedZ" + i, new Vector3(0f, Slab + 0.025f, zb + 2.5f + i * 3.6f), new Vector3(W - 1.2f, 0.01f, 0.04f), (i % 2 == 0) ? _magenta : _cyan);

            // walls: obsidian with inset LED reveals
            float top = RoofY;
            Wall(r, "Wall_Back", x0, zb, x1, zb, 0f, top, WallT, _obsidian);
            Wall(r, "Wall_Left", x0, zb, x0, zf, 0f, top, WallT, _obsidian);
            Wall(r, "Wall_Right", x1, zb, x1, zf, 0f, top, WallT, _obsidian);
            // front ground storey: smoked glass curtain wall with obsidian mullions, door in centre
            Wall(r, "Front_PierL", x0, zf, x0 + 0.6f, zf, 0f, StoreyH, WallT, _obsidian);
            Wall(r, "Front_PierR", x1 - 0.6f, zf, x1, zf, 0f, StoreyH, WallT, _obsidian);
            Wall(r, "Front_PierDoorL", -doorW * 0.5f - 0.3f, zf, -doorW * 0.5f, zf, 0f, StoreyH, WallT, _obsidian);
            Wall(r, "Front_PierDoorR", doorW * 0.5f, zf, doorW * 0.5f + 0.3f, zf, 0f, StoreyH, WallT, _obsidian);
            Wall(r, "Front_Lintel", -doorW * 0.5f, zf, doorW * 0.5f, zf, doorH, StoreyH, WallT, _obsidian);
            float gl0 = x0 + 0.6f, gl1 = -doorW * 0.5f - 0.3f;
            for (int s = -1; s <= 1; s += 2)
            {
                float a = s < 0 ? gl0 : doorW * 0.5f + 0.3f;
                float b = s < 0 ? gl1 : x1 - 0.6f;
                Wall(r, "SmokedGlass" + s, a, zf + 0.02f, b, zf + 0.02f, 0.2f, StoreyH, 0.06f, _smoked);
                int n = 4;
                for (int m = 0; m <= n; m++)
                    Box(r, "Mullion" + s + m, new Vector3(a + (b - a) * m / n, StoreyH * 0.5f, zf + 0.06f), new Vector3(0.1f, StoreyH, 0.14f), _steelDark);
                Box(r, "SillLED" + s, new Vector3((a + b) * 0.5f, 0.25f, zf + 0.1f), new Vector3(b - a, 0.05f, 0.05f), s < 0 ? _cyan : _magenta);
                Box(r, "HeadLED" + s, new Vector3((a + b) * 0.5f, StoreyH - 0.1f, zf + 0.1f), new Vector3(b - a, 0.05f, 0.05f), s < 0 ? _magenta : _cyan);
            }
            // cantilevered upper storey: overhangs 1.4m to the street on two chrome pylons
            float oz = zf + 1.4f;
            Box(r, "Cantilever_Soffit", new Vector3(0f, StoreyH + 0.15f, (zb + oz) * 0.5f), new Vector3(W + 0.2f, 0.3f, oz - zb), _steelDark, true);
            Wall(r, "Upper_Front", x0 - 0.1f, oz, x1 + 0.1f, oz, StoreyH + 0.3f, top, WallT, _obsidian);
            // wrap-around ribbon window on the upper floor
            WindowFrame(r, _steelDark, _smoked, "Ribbon", 0f, StoreyH + 2.3f, oz + 0.02f, W - 1.4f, 1.9f, false);
            for (int i = 0; i < 7; i++)
                Box(r, "RibbonMullion" + i, new Vector3(x0 + 0.7f + i * (W - 1.4f) / 6f, StoreyH + 2.3f, oz + 0.06f), new Vector3(0.08f, 1.9f, 0.14f), _steelDark);
            Box(r, "UpperEdgeLED_T", new Vector3(0f, top - 0.1f, oz + 0.12f), new Vector3(W + 0.2f, 0.08f, 0.06f), _magenta);
            Box(r, "UpperEdgeLED_B", new Vector3(0f, StoreyH + 0.45f, oz + 0.12f), new Vector3(W + 0.2f, 0.08f, 0.06f), _cyan);
            Box(r, "UpperEdgeLED_L", new Vector3(x0 - 0.1f, StoreyH + 0.3f + (top - StoreyH - 0.3f) * 0.5f, oz + 0.12f), new Vector3(0.08f, top - StoreyH - 0.3f, 0.06f), _cyan);
            Box(r, "UpperEdgeLED_R", new Vector3(x1 + 0.1f, StoreyH + 0.3f + (top - StoreyH - 0.3f) * 0.5f, oz + 0.12f), new Vector3(0.08f, top - StoreyH - 0.3f, 0.06f), _magenta);
            for (int s = -1; s <= 1; s += 2)
            {
                Cyl(r, "Pylon" + s, new Vector3(s * (x1 - 0.7f), StoreyH * 0.5f, oz - 0.3f), 0.34f, StoreyH, _chrome, null, true);
                Box(r, "PylonLED" + s, new Vector3(s * (x1 - 0.7f), StoreyH * 0.5f, oz - 0.12f), new Vector3(0.05f, StoreyH - 0.2f, 0.03f), s < 0 ? _cyan : _magenta);
            }
            // side walls extension under cantilever + glowing side LED strips vertical
            for (int i = 0; i < 4; i++)
            {
                Box(r, "SideLEDL" + i, new Vector3(x0 - 0.16f, 1.0f + i * 1.9f, cz), new Vector3(0.05f, 0.05f, D), (i % 2 == 0) ? _cyan : _magenta);
                Box(r, "SideLEDR" + i, new Vector3(x1 + 0.16f, 1.0f + i * 1.9f, cz), new Vector3(0.05f, 0.05f, D), (i % 2 == 0) ? _magenta : _cyan);
            }
            // doorway: chrome frame, neon arch, step
            Box(r, "DoorFrameL", new Vector3(-doorW * 0.5f, doorH * 0.5f, zf + 0.1f), new Vector3(0.12f, doorH, 0.3f), _chrome);
            Box(r, "DoorFrameR", new Vector3(doorW * 0.5f, doorH * 0.5f, zf + 0.1f), new Vector3(0.12f, doorH, 0.3f), _chrome);
            Box(r, "DoorFrameT", new Vector3(0f, doorH, zf + 0.1f), new Vector3(doorW + 0.12f, 0.12f, 0.3f), _chrome);
            Box(r, "DoorNeonL", new Vector3(-doorW * 0.5f - 0.1f, doorH * 0.5f, zf + 0.28f), new Vector3(0.05f, doorH, 0.04f), _cyan);
            Box(r, "DoorNeonR", new Vector3(doorW * 0.5f + 0.1f, doorH * 0.5f, zf + 0.28f), new Vector3(0.05f, doorH, 0.04f), _magenta);
            Box(r, "DoorNeonT", new Vector3(0f, doorH + 0.14f, zf + 0.28f), new Vector3(doorW + 0.3f, 0.05f, 0.04f), _violet);
            Box(r, "DoorStep", new Vector3(0f, 0.04f, zf + 0.6f), new Vector3(doorW + 0.6f, 0.08f, 1.0f), _concrete);
            // fascia blade
            Box(r, "FasciaPlate", new Vector3(0f, StoreyH + 0.0f, zf + 0.08f), new Vector3(7.8f, 0.0f, 0.0f), _obsidian);
            Label(r, "FasciaText", "CLOUD LOUNGE", new Vector3(0f, StoreyH + 1.0f, oz + 0.18f), 0f, 0.7f, new Color(0.3f, 0.95f, 1f));
            Label(r, "FasciaSub", "VAPE  *  HOOKAH  *  LAB", new Vector3(0f, StoreyH + 0.55f, oz + 0.18f), 0f, 0.2f, new Color(1f, 0.4f, 0.8f));
            // under-cantilever neon strips & downlights
            for (int i = 0; i < 5; i++)
            {
                Box(r, "SoffitLED" + i, new Vector3(x0 + 1.5f + i * (W - 3f) / 4f, StoreyH - 0.02f, zf + 0.7f), new Vector3(0.1f, 0.04f, 1.2f), (i % 2 == 0) ? _cyan : _magenta);
            }

            // roofline: parapet, slanted cyber fins, giant rotating ring sign, antenna masts
            RoofAndParapet(x0, x1, zb, zf + 1.4f, top, _steelDark, _obsidian, _chrome);
            for (int i = 0; i < 5; i++)
                Box(r, "RoofFin" + i, new Vector3(x0 + 1.5f + i * (W - 3f) / 4f, top + 1.9f, oz - 0.3f), new Vector3(0.18f, 1.6f + (i % 2) * 0.6f, 0.9f), _obsidian, false, Quaternion.Euler(-18f, 0f, 0f));
            GameObject ring = Group(r, "RoofRingSign", new Vector3(0f, top + 4.3f, zf - 0.6f));
            ring.AddComponent<Spinner>().DegPerSec = 24f;
            int seg = 20;
            for (int i = 0; i < seg; i++)
            {
                float a = i * 360f / seg * Mathf.Deg2Rad;
                Material rm = (i % 2 == 0) ? _cyan : _magenta;
                Box(ring.transform, "RingSeg" + i, new Vector3(Mathf.Cos(a) * 2.6f, Mathf.Sin(a) * 2.6f, 0f), new Vector3(0.12f, 1.0f, 0.18f), rm, false, Quaternion.Euler(0f, 0f, i * 360f / seg));
            }
            Box(ring.transform, "RingCoreX", Vector3.zero, new Vector3(4.6f, 0.08f, 0.1f), _violet);
            Box(ring.transform, "RingCoreY", Vector3.zero, new Vector3(0.08f, 4.6f, 0.1f), _violet);
            Cyl(r, "RingMast", new Vector3(0f, top + 1.9f, zf - 0.6f), 0.3f, 3.2f, _chrome);
            Box(r, "RingBase", new Vector3(0f, top + 0.5f, zf - 0.6f), new Vector3(1.6f, 0.5f, 1.2f), _steelDark);
            Light(r, "RingGlow", new Vector3(0f, top + 4.3f, zf + 0.5f), new Color(0.5f, 0.6f, 1f), 3.4f, 12f);
            for (int i = 0; i < 2; i++)
            {
                Cyl(r, "Antenna" + i, new Vector3(x0 + 1.2f + i * 1.0f, top + 3.0f, zb + 2.2f), 0.06f, 4.2f, _steel);
                Sph(r, "AntennaTip" + i, new Vector3(x0 + 1.2f + i * 1.0f, top + 5.15f, zb + 2.2f), new Vector3(0.18f, 0.18f, 0.18f), _red);
            }
            for (int i = 0; i < 3; i++)
                Box(r, "RoofAC" + i, new Vector3(x1 - 2.0f, top + 0.9f, zb + 2f + i * 2.8f), new Vector3(1.8f, 1.2f, 1.6f), _steel);
            Box(r, "VerticalBlade", new Vector3(x1 + 0.5f, top - 3.2f, zf + 1.4f), new Vector3(0.3f, 5.0f, 0.5f), _obsidian);
            Box(r, "VerticalBladeLED", new Vector3(x1 + 0.5f, top - 3.2f, zf + 1.68f), new Vector3(0.1f, 4.6f, 0.04f), _cyan);

            // --- interior
            Wall(r, "Skin_Back", x0 + 0.16f, zb + 0.17f, x1 - 0.16f, zb + 0.17f, Slab, StoreyH, 0.05f, _steelDark, false);
            // ceiling ground storey with LED coves
            Box(r, "Ceiling_G", new Vector3(0f, StoreyH - 0.04f, (zb + oz) * 0.5f), new Vector3(W - 0.3f, 0.08f, oz - zb - 0.3f), _obsidian);
            for (int i = 0; i < 4; i++)
            {
                Box(r, "CoveCyan" + i, new Vector3(-2.4f + i * 1.6f, StoreyH - 0.1f, zb + 4.5f + i * 0.0f), new Vector3(0.08f, 0.04f, 7.0f), _cyan);
                Box(r, "CoveMag" + i, new Vector3(2.4f - i * 1.6f, StoreyH - 0.1f, zf - 6.0f), new Vector3(0.08f, 0.04f, 5.0f), _magenta);
            }
            for (int i = 0; i < 4; i++)
            {
                Cyl(r, "PendantWire" + i, new Vector3(-3.0f + i * 2.0f, StoreyH - 0.6f, zf - 3.0f), 0.02f, 1.0f, _steel);
                Cyl(r, "PendantRing" + i, new Vector3(-3.0f + i * 2.0f, StoreyH - 1.15f, zf - 3.0f), 0.7f, 0.05f, (i % 2 == 0) ? _cyan : _magenta);
            }
            Light(r, "CyanFill", new Vector3(-3.0f, 2.8f, zf - 4f), new Color(0.2f, 0.9f, 1f), 3.4f, 9f);
            Light(r, "MagentaFill", new Vector3(3.0f, 2.8f, zb + 4f), new Color(1f, 0.2f, 0.7f), 3.4f, 9f);
            Light(r, "VioletFill", new Vector3(0f, 2.8f, cz), new Color(0.6f, 0.3f, 1f), 2.2f, 9f);

            // flavor wall: back wall, 4 tiers x 10 bottles, glowing (grounded on a plinth cabinet)
            float fwX0 = x1 - 7.2f, fwX1 = x1 - 0.4f;
            BoxG(r, "FlavorCabinet", (fwX0 + fwX1) * 0.5f, Slab, zb + 0.5f, new Vector3(fwX1 - fwX0, 0.9f, 0.7f), _obsidian, true);
            for (int t = 0; t < 4; t++)
            {
                float sy = Slab + 1.15f + t * 0.55f;
                Box(r, "FlavorShelf" + t, new Vector3((fwX0 + fwX1) * 0.5f, sy, zb + 0.45f), new Vector3(fwX1 - fwX0, 0.05f, 0.34f), _glass);
                Box(r, "FlavorLED" + t, new Vector3((fwX0 + fwX1) * 0.5f, sy - 0.04f, zb + 0.3f), new Vector3(fwX1 - fwX0, 0.03f, 0.03f), (t % 2 == 0) ? _cyan : _magenta);
                for (int b = 0; b < 12; b++)
                {
                    Material bm = _accent[(t + b) % _accent.Length];
                    float bx = fwX0 + 0.35f + b * ((fwX1 - fwX0 - 0.7f) / 11f);
                    Box(r, "Flavor" + t + "_" + b, new Vector3(bx, sy + 0.17f, zb + 0.45f), new Vector3(0.12f, 0.3f, 0.12f), bm);
                    Box(r, "FlavorCap" + t + "_" + b, new Vector3(bx, sy + 0.34f, zb + 0.45f), new Vector3(0.06f, 0.05f, 0.06f), _chrome);
                }
            }
            Box(r, "FlavorBacklight", new Vector3((fwX0 + fwX1) * 0.5f, Slab + 2.4f, zb + 0.2f), new Vector3(fwX1 - fwX0, 2.8f, 0.04f), _violet);
            Label(r, "FlavorSign", "FLAVOR WALL", new Vector3((fwX0 + fwX1) * 0.5f, StoreyH - 0.35f, zb + 0.22f), 0f, 0.3f, new Color(0.3f, 0.95f, 1f));

            // bar (L-shape) with stools, in front of the flavor wall
            float barZ = zb + 2.2f;
            BoxG(r, "Bar_Base", (fwX0 + fwX1) * 0.5f, Slab, barZ, new Vector3(fwX1 - fwX0 - 0.6f, 1.0f, 0.8f), _obsidian, true);
            Box(r, "Bar_Top", new Vector3((fwX0 + fwX1) * 0.5f, Slab + 1.04f, barZ), new Vector3(fwX1 - fwX0 - 0.4f, 0.08f, 1.0f), _chrome);
            Box(r, "Bar_Glow", new Vector3((fwX0 + fwX1) * 0.5f, Slab + 0.25f, barZ + 0.41f), new Vector3(fwX1 - fwX0 - 0.8f, 0.06f, 0.03f), _magenta);
            Box(r, "Bar_FootRail", new Vector3((fwX0 + fwX1) * 0.5f, Slab + 0.3f, barZ + 0.55f), new Vector3(fwX1 - fwX0 - 0.8f, 0.05f, 0.05f), _chrome);
            for (int i = 0; i < 6; i++)
                Stool(r, "BarStool" + i, fwX0 + 0.9f + i * 1.0f, barZ + 1.05f, Slab, (i % 2 == 0) ? _crimsonDeep : _velvet);

            // lounge seating pods on the left (curved sofas as boxes) + low tables with glowing tops
            for (int i = 0; i < 2; i++)
            {
                float pz = zb + 3.8f + i * 3.8f;
                GameObject pod = Group(r, "SeatPod" + i, new Vector3(x0 + 2.3f, Slab, pz));
                BoxG(pod.transform, "SofaBase", 0f, 0f, 0f, new Vector3(1.0f, 0.45f, 2.6f), _velvet, true);
                BoxG(pod.transform, "SofaBack", -0.55f, 0f, 0f, new Vector3(0.22f, 1.0f, 2.6f), _velvet);
                BoxG(pod.transform, "SofaArmA", 0f, 0.4f, -1.3f, new Vector3(1.0f, 0.3f, 0.2f), _velvet);
                BoxG(pod.transform, "SofaArmB", 0f, 0.4f, 1.3f, new Vector3(1.0f, 0.3f, 0.2f), _velvet);
                Box(pod.transform, "SofaLED", new Vector3(0f, 0.05f, 0f), new Vector3(1.1f, 0.04f, 2.7f), (i == 0) ? _cyan : _magenta);
                GameObject tb = Group(r, "LoungeTable" + i, new Vector3(x0 + 3.7f, Slab, pz));
                Cyl(tb.transform, "Stem", new Vector3(0f, 0.2f, 0f), 0.1f, 0.4f, _chrome, null, true);
                Cyl(tb.transform, "Top", new Vector3(0f, 0.42f, 0f), 0.9f, 0.05f, (i == 0) ? _magenta : _cyan);
                Cyl(tb.transform, "Foot", new Vector3(0f, 0.02f, 0f), 0.5f, 0.04f, _chrome);
                Cyl(tb.transform, "Hookah", new Vector3(0.2f, 0.65f, 0f), 0.14f, 0.45f, _glass);
            }

            // back lab (glass partition, back-left): benches with glassware + fume cabinet
            float lx0 = x0 + 0.3f, lx1 = x0 + 4.6f, lz0 = zb + 0.3f, lz1 = zb + 4.6f;
            Wall(r, "Lab_GlassFront", lx0 + 1.3f, lz1, lx1, lz1, Slab, StoreyH - 0.2f, 0.06f, _glass);
            Wall(r, "Lab_GlassSide", lx1, lz0, lx1, lz1, Slab, StoreyH - 0.2f, 0.06f, _glass);
            Box(r, "Lab_FrameTop", new Vector3((lx0 + lx1) * 0.5f, StoreyH - 0.2f, lz1), new Vector3(lx1 - lx0, 0.08f, 0.1f), _chrome);
            Box(r, "Lab_Floor", new Vector3((lx0 + lx1) * 0.5f, Slab + 0.025f, (lz0 + lz1) * 0.5f), new Vector3(lx1 - lx0, 0.02f, lz1 - lz0), _concreteLight);
            Label(r, "Lab_Sign", "R&D  LAB", new Vector3(lx0 + 2.3f, StoreyH - 0.55f, lz1 + 0.1f), 0f, 0.25f, new Color(0.7f, 1f, 1f));
            BoxG(r, "Lab_Bench", (lx0 + lx1) * 0.5f + 0.2f, Slab, lz0 + 1.1f, new Vector3(3.0f, 0.92f, 0.8f), _steel, true);
            for (int i = 0; i < 5; i++)
            {
                Cyl(r, "Lab_Flask" + i, new Vector3(lx0 + 1.2f + i * 0.55f, Slab + 0.92f + 0.14f, lz0 + 1.1f), 0.2f, 0.28f, (i % 2 == 0) ? _cyan : _magenta);
                Cyl(r, "Lab_Neck" + i, new Vector3(lx0 + 1.2f + i * 0.55f, Slab + 0.92f + 0.38f, lz0 + 1.1f), 0.06f, 0.2f, _glass);
            }
            BoxG(r, "Lab_FumeCab", lx0 + 0.6f, Slab, lz0 + 0.5f, new Vector3(1.0f, 2.2f, 0.7f), _steelDark, true);
            Box(r, "Lab_FumeGlow", new Vector3(lx0 + 0.6f, Slab + 1.4f, lz0 + 0.88f), new Vector3(0.8f, 0.9f, 0.03f), _white);
            Light(r, "Lab_Light", new Vector3((lx0 + lx1) * 0.5f, StoreyH - 0.5f, (lz0 + lz1) * 0.5f), new Color(0.8f, 1f, 1f), 2.2f, 6f);

            // gameplay hooks
            StoreCounter(r, "Vape_StoreCounter", new Vector3(x0 + 5.8f, Slab, zf - 3.6f), "Cloud Lounge Counter", "pods", "ashford_vape_kiosk", _obsidian, _cyan, 90f);
            ProcessBench(r, "Vape_ProcessBench", new Vector3(x1 - 1.2f, Slab, zf - 3.6f), "Vape Pod Fill Bench", "pods", _obsidian, _magenta, -90f);

            // VIP loft: upper floor over the whole footprint, stair along right wall
            Box(r, "Loft_Slab", new Vector3(0f, L2 - 0.15f, (zb + zf) * 0.5f - 1.0f), new Vector3(W - 0.3f, 0.3f, D - 2.4f), _steelDark, true);
            Box(r, "Loft_Floor", new Vector3(0f, L2 + 0.005f, (zb + zf) * 0.5f - 1.0f), new Vector3(W - 0.4f, 0.02f, D - 2.5f), _obsidian);
            // stair: along left wall climbing toward back (starts front, ends at slab edge)
            float sz0 = zf - 0.9f;
            Stair(r, "VipStair", x1 - 1.1f, sz0, -0.32f, 1.5f, 18, 0.2f, _steelDark);
            // lounge void: the loft stops 3.0m short of the front glass so the street sees the double height
            for (int i = 0; i <= 10; i++)
                Cyl(r, "LoftBaluster" + i, new Vector3(x0 + 0.6f + i * ((x1 - 2.4f - (x0 + 0.6f)) / 10f), L2 + 0.5f, zf - 3.3f), 0.04f, 1.0f, _chrome);
            Box(r, "LoftRail", new Vector3((x0 + 0.6f + x1 - 2.4f) * 0.5f, L2 + 1.0f, zf - 3.3f), new Vector3(x1 - 2.4f - (x0 + 0.6f), 0.06f, 0.08f), _cyan, true);
            Box(r, "LoftRailCollider", new Vector3((x0 + 0.6f + x1 - 2.4f) * 0.5f, L2 + 0.5f, zf - 3.3f), new Vector3(x1 - 2.4f - (x0 + 0.6f), 1.0f, 0.06f), null, true).GetComponent<Renderer>().enabled = false;
            // wait: slab covers z up to (zb+zf)/2 -1 + (D-2.4)/2 = zf-2.2 ; rail sits just inside
            for (int i = 0; i < 3; i++)
            {
                GameObject bo = Group(r, "VipBooth" + i, new Vector3(x0 + 2.4f + i * 3.4f, L2, zb + 1.6f));
                BoxG(bo.transform, "Seat", 0f, 0f, 0f, new Vector3(2.4f, 0.5f, 1.0f), _crimsonDeep, true);
                BoxG(bo.transform, "Back", 0f, 0.4f, -0.5f, new Vector3(2.4f, 1.1f, 0.2f), _crimsonDeep);
                BoxG(r, "VipTable" + i, x0 + 2.4f + i * 3.4f, L2, zb + 2.9f, new Vector3(1.4f, 0.55f, 0.8f), _obsidian, true);
                Box(r, "VipTableGlow" + i, new Vector3(x0 + 2.4f + i * 3.4f, L2 + 0.58f, zb + 2.9f), new Vector3(1.3f, 0.03f, 0.7f), (i % 2 == 0) ? _magenta : _cyan);
            }
            Light(r, "LoftLight", new Vector3(0f, L2 + 2.4f, zb + 4f), new Color(0.9f, 0.4f, 1f), 3.2f, 9f);
            Box(r, "LoftCeiling", new Vector3(0f, RoofY - 0.05f, cz), new Vector3(W - 0.3f, 0.08f, D - 0.3f), _obsidian);
            Label(r, "VipSign", "VIP CLOUD DECK", new Vector3(0f, L2 + 2.6f, zb + 0.25f), 0f, 0.3f, new Color(1f, 0.45f, 0.85f));

            MakeGate(r, "Gate_Vapes", 0f, zf + 0.05f, doorW, doorH, f.level, _steelDark);
            Light(r, "StreetNeonWash", new Vector3(0f, 3.0f, zf + 2.6f), new Color(0.6f, 0.4f, 1f), 3.0f, 10f);
        }

        // ================================================================== 3. CHOP SHOP

        private void Car(Transform p, string n, Vector3 pos, float yaw, Material body, bool stripped, float tilt, bool noWheelFL)
        {
            // length along local X (4.3m), width Z (1.8m); pos is ground contact point (bottom of wheels)
            GameObject c = Group(p, n, pos, yaw);
            Transform t = c.transform;
            float wr = 0.33f;
            if (tilt != 0f) c.transform.localRotation = Quaternion.Euler(0f, yaw, tilt);
            Box(t, "Chassis", new Vector3(0f, wr + 0.28f, 0f), new Vector3(4.3f, 0.30f, 1.7f), body, false);
            Box(t, "Floorpan", new Vector3(0f, wr + 0.14f, 0f), new Vector3(4.1f, 0.06f, 1.5f), _steelDark);
            if (!stripped)
            {
                Box(t, "Hood", new Vector3(1.45f, wr + 0.55f, 0f), new Vector3(1.4f, 0.14f, 1.7f), body);
                Box(t, "Trunk", new Vector3(-1.6f, wr + 0.55f, 0f), new Vector3(1.0f, 0.14f, 1.7f), body);
                Box(t, "Cabin", new Vector3(-0.1f, wr + 0.95f, 0f), new Vector3(2.0f, 0.7f, 1.55f), body);
                Box(t, "Windshield", new Vector3(0.88f, wr + 0.95f, 0f), new Vector3(0.06f, 0.55f, 1.4f), _smoked, false, Quaternion.Euler(0f, 0f, -22f));
                Box(t, "RearGlass", new Vector3(-1.08f, wr + 0.95f, 0f), new Vector3(0.06f, 0.55f, 1.4f), _smoked, false, Quaternion.Euler(0f, 0f, 22f));
                Box(t, "SideGlassA", new Vector3(-0.1f, wr + 1.0f, 0.79f), new Vector3(1.7f, 0.4f, 0.04f), _smoked);
                Box(t, "SideGlassB", new Vector3(-0.1f, wr + 1.0f, -0.79f), new Vector3(1.7f, 0.4f, 0.04f), _smoked);
                Box(t, "Roof", new Vector3(-0.1f, wr + 1.32f, 0f), new Vector3(2.0f, 0.06f, 1.55f), body);
            }
            else
            {
                // half-stripped: bare cage, no hood/doors, engine exposed, seats, roof frame only
                Box(t, "Firewall", new Vector3(0.7f, wr + 0.75f, 0f), new Vector3(0.08f, 0.9f, 1.6f), _rust);
                Box(t, "Engine", new Vector3(1.4f, wr + 0.55f, 0f), new Vector3(1.0f, 0.5f, 0.9f), _steelDark);
                Box(t, "EngineHead", new Vector3(1.4f, wr + 0.85f, 0f), new Vector3(0.9f, 0.12f, 0.8f), _steel);
                for (int i = 0; i < 4; i++) Cyl(t, "Pipe" + i, new Vector3(1.0f + i * 0.2f, wr + 0.95f, 0.2f), 0.06f, 0.3f, _chrome);
                Box(t, "RoofPillarA", new Vector3(0.7f, wr + 1.2f, 0.78f), new Vector3(0.07f, 1.0f, 0.07f), body);
                Box(t, "RoofPillarB", new Vector3(0.7f, wr + 1.2f, -0.78f), new Vector3(0.07f, 1.0f, 0.07f), body);
                Box(t, "RoofPillarC", new Vector3(-1.2f, wr + 1.2f, 0.78f), new Vector3(0.07f, 1.0f, 0.07f), body);
                Box(t, "RoofPillarD", new Vector3(-1.2f, wr + 1.2f, -0.78f), new Vector3(0.07f, 1.0f, 0.07f), body);
                Box(t, "RoofSkin", new Vector3(-0.25f, wr + 1.7f, 0f), new Vector3(2.0f, 0.05f, 1.6f), body);
                Box(t, "SeatA", new Vector3(-0.3f, wr + 0.5f, 0.4f), new Vector3(0.6f, 0.35f, 0.5f), _leather);
                Box(t, "SeatB", new Vector3(-0.3f, wr + 0.5f, -0.4f), new Vector3(0.6f, 0.35f, 0.5f), _leather);
                Box(t, "Trunk", new Vector3(-1.6f, wr + 0.55f, 0f), new Vector3(1.0f, 0.14f, 1.7f), body);
                Box(t, "Bumper", new Vector3(-2.2f, wr + 0.25f, 0f), new Vector3(0.14f, 0.2f, 1.7f), _chrome);
            }
            Box(t, "FrontBumper", new Vector3(2.2f, wr + 0.22f, 0f), new Vector3(0.16f, 0.22f, 1.7f), stripped ? _rust : _chrome);
            for (int i = 0; i < 4; i++)
            {
                if (noWheelFL && i == 0) continue;
                float wx = (i < 2) ? 1.35f : -1.35f;
                float wz = (i % 2 == 0) ? 0.88f : -0.88f;
                Cyl(t, "Wheel" + i, new Vector3(wx, wr, wz), wr * 2f, 0.24f, _tireMat, Quaternion.Euler(90f, 0f, 0f));
                Cyl(t, "Rim" + i, new Vector3(wx, wr, wz + (wz > 0 ? 0.01f : -0.01f)), wr * 1.1f, 0.26f, _chrome, Quaternion.Euler(90f, 0f, 0f));
            }
            if (noWheelFL)
            {
                for (int i = 0; i < 3; i++) Box(t, "Block" + i, new Vector3(1.35f, 0.1f + i * 0.2f, 0.88f), new Vector3(0.4f, 0.2f, 0.2f), _concreteLight);
            }
            // colliderless decor: add one box collider so players don't clip wrecks
            BoxCollider bc = c.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.8f, 0f);
            bc.size = new Vector3(4.4f, 1.6f, 1.9f);
        }

        private void TireStack(Transform p, string n, float x, float z, int count, float baseY)
        {
            GameObject g = Group(p, n, new Vector3(x, baseY, z));
            for (int i = 0; i < count; i++)
            {
                Cyl(g.transform, "Tire" + i, new Vector3(0f, 0.13f + i * 0.26f, 0f), 0.72f, 0.26f, _tireMat);
                Cyl(g.transform, "Hub" + i, new Vector3(0f, 0.13f + i * 0.26f, 0f), 0.30f, 0.27f, _steel);
            }
            CapsuleCollider cc = g.AddComponent<CapsuleCollider>();
            cc.radius = 0.36f; cc.height = count * 0.26f; cc.center = new Vector3(0f, count * 0.13f, 0f);
        }

        private void Drum(Transform p, string n, float x, float z, float baseY, Material m)
        {
            GameObject g = Group(p, n, new Vector3(x, baseY, z));
            Cyl(g.transform, "Body", new Vector3(0f, 0.45f, 0f), 0.58f, 0.9f, m);
            Cyl(g.transform, "RingA", new Vector3(0f, 0.25f, 0f), 0.6f, 0.04f, _steelDark);
            Cyl(g.transform, "RingB", new Vector3(0f, 0.65f, 0f), 0.6f, 0.04f, _steelDark);
            CapsuleCollider cc = g.AddComponent<CapsuleCollider>();
            cc.radius = 0.29f; cc.height = 0.9f; cc.center = new Vector3(0f, 0.45f, 0f);
        }

        private void BuildChopShop(LotFrame f)
        {
            Transform r = BeginBuilding("Grand_ChopShop", f);
            float W = Mathf.Min(f.w - 1.0f, 14f);
            float D = Mathf.Min(f.d - 3.0f, 16.5f);
            if (D < 14f) D = Mathf.Min(f.d - 1.5f, 16.5f);
            float x0 = -W * 0.5f, x1 = W * 0.5f;
            float zb = -f.d * 0.5f + 0.5f, zf = zb + D;
            float cz = (zb + zf) * 0.5f;
            float bayW = 3.8f, bayH = 3.3f;
            float bayAx = -3.6f, bayBx = 3.6f;

            Box(r, "Slab", new Vector3(0f, Slab * 0.5f, cz), new Vector3(W, Slab, D), _concrete, true);
            // forecourt asphalt apron (sits on lot pad), oil stains and bay lines
            Box(r, "Forecourt", new Vector3(0f, 0.045f, zf + 2.2f), new Vector3(W + 3f, 0.03f, 4.4f), _rubber);
            for (int i = 0; i < 3; i++)
                Box(r, "OilStain" + i, new Vector3(-4f + i * 3.4f, Slab + 0.012f, zf - 2.5f - i * 1.5f), new Vector3(1.6f, 0.01f, 1.2f), _rubber);
            for (int i = 0; i < 2; i++)
            {
                float bx = i == 0 ? bayAx : bayBx;
                Box(r, "BayLineL" + i, new Vector3(bx - 1.2f, Slab + 0.014f, zf - 4.5f), new Vector3(0.08f, 0.01f, 8.5f), _hazard);
                Box(r, "BayLineR" + i, new Vector3(bx + 1.2f, Slab + 0.014f, zf - 4.5f), new Vector3(0.08f, 0.01f, 8.5f), _hazard);
            }

            // walls: brick lower, corrugated upper
            float top = RoofY - 0.4f;
            Wall(r, "Wall_Back", x0, zb, x1, zb, 0f, top, WallT, _brickDark);
            Wall(r, "Wall_Left", x0, zb, x0, zf, 0f, top, WallT, _brick);
            Wall(r, "Wall_Right", x1, zb, x1, zf, 0f, top, WallT, _brick);
            for (int i = 0; i < 6; i++)
            {
                Box(r, "CorrugL" + i, new Vector3(x0 - 0.16f, 4.4f, zb + 1.2f + i * (D - 2.4f) / 5f), new Vector3(0.06f, 3.0f, 0.3f), _corrug);
                Box(r, "CorrugR" + i, new Vector3(x1 + 0.16f, 4.4f, zb + 1.2f + i * (D - 2.4f) / 5f), new Vector3(0.06f, 3.0f, 0.3f), _corrug);
            }
            // front wall: two bay openings
            Wall(r, "Front_PierL", x0, zf, bayAx - bayW * 0.5f, zf, 0f, bayH + 0.3f, WallT, _brick);
            Wall(r, "Front_PierM", bayAx + bayW * 0.5f, zf, bayBx - bayW * 0.5f, zf, 0f, bayH + 0.3f, WallT, _brick);
            Wall(r, "Front_PierR", bayBx + bayW * 0.5f, zf, x1, zf, 0f, bayH + 0.3f, WallT, _brick);
            Wall(r, "Front_BeamA", bayAx - bayW * 0.5f, zf, bayAx + bayW * 0.5f, zf, bayH, bayH + 0.3f, WallT, _steelDark);
            Wall(r, "Front_BeamB", bayBx - bayW * 0.5f, zf, bayBx + bayW * 0.5f, zf, bayH, bayH + 0.3f, WallT, _steelDark);
            Wall(r, "Front_UpperBrick", x0, zf, x1, zf, bayH + 0.3f, StoreyH + 1.2f, WallT, _brick);
            Wall(r, "Front_UpperCorr", x0, zf, x1, zf, StoreyH + 1.2f, top, WallT, _corrug);
            // upper storey office windows (3) with grilles
            for (int i = 0; i < 3; i++)
            {
                float ux = -4.4f + i * 4.4f;
                WindowFrame(r, _steelDark, _glass, "UpWin" + i, ux, StoreyH + 2.7f, zf + 0.03f, 2.4f, 1.6f, false);
                for (int g = 0; g < 4; g++) Box(r, "Grille" + i + g, new Vector3(ux - 0.9f + g * 0.6f, StoreyH + 2.7f, zf + 0.12f), new Vector3(0.04f, 1.6f, 0.04f), _steelDark);
                Light(r, "UpWinGlow" + i, new Vector3(ux, StoreyH + 2.7f, zf - 1.0f), new Color(1f, 0.85f, 0.55f), 1.2f, 4.5f);
            }
            // roll-up bay doors: bay A is the entrance (open), bay B open to show the lift
            for (int i = 0; i < 2; i++)
            {
                float bx = i == 0 ? bayAx : bayBx;
                Cyl(r, "DoorDrum" + i, new Vector3(bx, bayH - 0.12f, zf + 0.25f), 0.42f, bayW - 0.1f, _steel, Quaternion.Euler(0f, 0f, 90f));
                for (int s = 0; s < 2; s++)
                    Box(r, "DoorRail" + i + s, new Vector3(bx + (s == 0 ? -1 : 1) * (bayW * 0.5f + 0.05f), bayH * 0.5f, zf + 0.15f), new Vector3(0.1f, bayH, 0.18f), _steelDark);
                Box(r, "DoorHazardL" + i, new Vector3(bx - bayW * 0.5f - 0.2f, 1.0f, zf + 0.18f), new Vector3(0.14f, 2.0f, 0.04f), _hazard);
                Box(r, "DoorHazardR" + i, new Vector3(bx + bayW * 0.5f + 0.2f, 1.0f, zf + 0.18f), new Vector3(0.14f, 2.0f, 0.04f), _hazard);
                Box(r, "BayNumber" + i, new Vector3(bx, bayH + 0.7f, zf + 0.2f), new Vector3(0.8f, 0.5f, 0.06f), _amber);
                Label(r, "BayNumText" + i, (i + 1).ToString(), new Vector3(bx, bayH + 0.7f, zf + 0.25f), 0f, 0.4f, Color.black);
                // warning lamp above bay
                Sph(r, "BayLamp" + i, new Vector3(bx - bayW * 0.5f - 0.1f, bayH + 0.6f, zf + 0.5f), new Vector3(0.25f, 0.25f, 0.25f), _amber);
                Light(r, "BayFlood" + i, new Vector3(bx, bayH + 0.5f, zf + 1.3f), new Color(1f, 0.75f, 0.35f), 2.4f, 8f);
            }
            // big sign on the facade
            Box(r, "SignBoard", new Vector3(0f, StoreyH + 0.62f, zf + 0.2f), new Vector3(9.0f, 0.9f, 0.14f), _steelDark);
            Label(r, "SignText", "CHOP SHOP", new Vector3(0f, StoreyH + 0.62f, zf + 0.3f), 0f, 0.7f, new Color(1f, 0.65f, 0.15f));
            Label(r, "SignSub", "PARTS * SALVAGE * NO QUESTIONS", new Vector3(0f, StoreyH + 0.05f, zf + 0.3f), 0f, 0.17f, new Color(1f, 0.9f, 0.6f));
            Box(r, "SignNeonT", new Vector3(0f, StoreyH + 1.1f, zf + 0.3f), new Vector3(9.0f, 0.06f, 0.05f), _red);
            Box(r, "SignNeonB", new Vector3(0f, StoreyH + 0.15f, zf + 0.3f), new Vector3(9.0f, 0.06f, 0.05f), _red);

            // sawtooth roof with skylights, chimney, water tower, crane arm and rooftop billboard gear
            Box(r, "RoofSlab", new Vector3(0f, top + 0.15f, cz), new Vector3(W + 0.4f, 0.3f, D + 0.4f), _steelDark, true);
            Wall(r, "Parapet_F", x0 - 0.2f, zf + 0.15f, x1 + 0.2f, zf + 0.15f, top + 0.3f, top + 1.0f, 0.3f, _brickDark, false);
            for (int i = 0; i < 4; i++)
            {
                float sz = zb + 2f + i * ((D - 4f) / 3f);
                Box(r, "SawtoothSlope" + i, new Vector3(0f, top + 1.0f, sz), new Vector3(W - 0.6f, 0.12f, 2.6f), _corrug, false, Quaternion.Euler(-22f, 0f, 0f));
                Box(r, "SawtoothSky" + i, new Vector3(0f, top + 1.2f, sz + 1.3f), new Vector3(W - 0.8f, 1.1f, 0.08f), _glass);
                Box(r, "SawtoothRiser" + i, new Vector3(0f, top + 0.75f, sz + 1.35f), new Vector3(W - 0.8f, 0.9f, 0.1f), _steelDark);
            }
            Cyl(r, "Chimney", new Vector3(x0 + 1.8f, top + 2.2f, zb + 2.4f), 1.1f, 4.0f, _brickDark);
            Cyl(r, "ChimneyCap", new Vector3(x0 + 1.8f, top + 4.25f, zb + 2.4f), 1.4f, 0.2f, _steelDark);
            Sph(r, "Smoke0", new Vector3(x0 + 1.8f, top + 5.0f, zb + 2.4f), new Vector3(1.0f, 0.7f, 1.0f), _concreteLight);
            // water tower on legs (grounded to roof)
            for (int i = 0; i < 4; i++)
                Cyl(r, "TowerLeg" + i, new Vector3(x1 - 2.6f + (i % 2) * 1.4f, top + 2.1f, zb + 3.0f + (i / 2) * 1.4f), 0.14f, 3.6f, _steelDark);
            Cyl(r, "TowerTank", new Vector3(x1 - 1.9f, top + 4.4f, zb + 3.7f), 2.1f, 1.8f, _rust);
            Cyl(r, "TowerCone", new Vector3(x1 - 1.9f, top + 5.5f, zb + 3.7f), 1.2f, 0.5f, _steelDark);
            // crane arm
            Cyl(r, "CraneMast", new Vector3(x0 + 3.8f, top + 2.7f, zf - 1.5f), 0.22f, 5.0f, _hazard);
            Box(r, "CraneJib", new Vector3(x0 + 5.8f, top + 5.1f, zf - 1.5f), new Vector3(5.0f, 0.2f, 0.2f), _hazard);
            Cyl(r, "CraneCable", new Vector3(x0 + 7.9f, top + 4.1f, zf - 1.5f), 0.03f, 2.0f, _steelDark);
            Box(r, "CraneHook", new Vector3(x0 + 7.9f, top + 3.1f, zf - 1.5f), new Vector3(0.25f, 0.3f, 0.25f), _hazard);
            // rooftop billboard: spinning wheel sign (a giant gear)
            GameObject gear = Group(r, "RoofGear", new Vector3(x1 - 3.0f, top + 3.0f, zf - 0.8f));
            gear.AddComponent<Spinner>().DegPerSec = 18f;
            gear.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
            Cyl(gear.transform, "GearDisc", Vector3.zero, 2.2f, 0.18f, _amber, Quaternion.Euler(90f, 0f, 0f));
            for (int i = 0; i < 10; i++)
                Box(gear.transform, "Tooth" + i, new Vector3(Mathf.Cos(i * 36f * Mathf.Deg2Rad) * 1.2f, 0f, Mathf.Sin(i * 36f * Mathf.Deg2Rad) * 1.2f), new Vector3(0.36f, 0.2f, 0.36f), _amber, false, Quaternion.Euler(0f, -i * 36f, 0f));
            // chop shop gear sign spins about vertical axis (Spinner = Y rotation); mast keeps it grounded
            Cyl(r, "GearMast", new Vector3(x1 - 3.0f, top + 1.2f, zf - 0.8f), 0.18f, 1.8f, _steelDark);
            Light(r, "GearGlow", new Vector3(x1 - 3.0f, top + 3.0f, zf + 0.4f), new Color(1f, 0.6f, 0.2f), 2.4f, 8f);

            // --- interior
            Box(r, "WorkshopCeiling", new Vector3(0f, top - 0.05f, cz), new Vector3(W - 0.3f, 0.1f, D - 0.3f), _steelDark);
            for (int i = 0; i < 4; i++)
                Box(r, "CeilingGirder" + i, new Vector3(0f, top - 0.3f, zb + 2f + i * ((D - 4f) / 3f)), new Vector3(W - 0.4f, 0.4f, 0.3f), _hazard);
            for (int i = 0; i < 3; i++)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Cyl(r, "LampWire" + i + s, new Vector3(s * 3.5f, top - 0.9f, zb + 3.5f + i * 4.2f), 0.02f, 1.2f, _steel);
                    Cyl(r, "LampShade" + i + s, new Vector3(s * 3.5f, top - 1.6f, zb + 3.5f + i * 4.2f), 0.7f, 0.22f, _steelDark);
                    Sph(r, "LampBulb" + i + s, new Vector3(s * 3.5f, top - 1.78f, zb + 3.5f + i * 4.2f), new Vector3(0.28f, 0.22f, 0.28f), _warm);
                }
                Light(r, "WorkLight" + i, new Vector3(0f, top - 1.8f, zb + 3.5f + i * 4.2f), new Color(1f, 0.88f, 0.65f), 3.0f, 9f);
            }
            // tool pegboard along left wall + tool chests (grounded)
            for (int i = 0; i < 3; i++)
            {
                Box(r, "Pegboard" + i, new Vector3(x0 + 0.2f, 1.9f, zb + 5.2f + i * 2.2f), new Vector3(0.06f, 1.4f, 2.0f), _walnutLight);
                for (int t = 0; t < 6; t++) Box(r, "Tool" + i + t, new Vector3(x0 + 0.27f, 1.5f + (t % 3) * 0.35f, zb + 4.5f + i * 2.2f + (t / 3) * 1.0f), new Vector3(0.06f, 0.08f, 0.5f), _steel);
            }
            BoxG(r, "ToolChest", x0 + 0.65f, Slab, zb + 10.3f, new Vector3(0.7f, 1.1f, 1.2f), _red, true);
            Box(r, "ToolChestTop", new Vector3(x0 + 0.65f, Slab + 1.14f, zb + 10.3f), new Vector3(0.74f, 0.06f, 1.24f), _steelDark);

            // PARTS CAGE: back-left, chain-link posts + horizontal rails + lockable gate; shelves with engines & rims
            float cgx0 = x0 + 0.4f, cgx1 = x0 + 5.0f, cgz0 = zb + 0.4f, cgz1 = zb + 4.8f;
            for (int i = 0; i <= 4; i++)
            {
                float px = cgx0 + i * (cgx1 - cgx0) / 4f;
                Cyl(r, "CagePostF" + i, new Vector3(px, Slab + 1.3f, cgz1), 0.08f, 2.6f, _cageMat, null, true);
                if (i > 0 && i < 4)
                    for (int h = 0; h < 5; h++) Box(r, "CageRailF" + i + h, new Vector3(px - (cgx1 - cgx0) / 8f, Slab + 0.4f + h * 0.5f, cgz1), new Vector3((cgx1 - cgx0) / 4f, 0.03f, 0.03f), _cageMat);
            }
            for (int i = 0; i <= 3; i++)
            {
                float pz = cgz0 + i * (cgz1 - cgz0) / 3f;
                Cyl(r, "CagePostS" + i, new Vector3(cgx1, Slab + 1.3f, pz), 0.08f, 2.6f, _cageMat, null, true);
                for (int h = 0; h < 5; h++) Box(r, "CageRailS" + i + h, new Vector3(cgx1, Slab + 0.4f + h * 0.5f, pz + (cgz1 - cgz0) / 6f), new Vector3(0.03f, 0.03f, (cgz1 - cgz0) / 3f), _cageMat);
            }
            // mesh panels as thin translucent boxes with colliders (front has 1.6m gate gap)
            Box(r, "CageMeshSide", new Vector3(cgx1, Slab + 1.3f, (cgz0 + cgz1) * 0.5f), new Vector3(0.03f, 2.4f, cgz1 - cgz0), _glass, true);
            Box(r, "CageMeshFrontA", new Vector3((cgx0 + cgx0 + 1.4f) * 0.5f, Slab + 1.3f, cgz1), new Vector3(1.4f, 2.4f, 0.03f), _glass, true);
            Box(r, "CageMeshFrontB", new Vector3((cgx0 + 3.0f + cgx1) * 0.5f, Slab + 1.3f, cgz1), new Vector3(cgx1 - cgx0 - 3.0f, 2.4f, 0.03f), _glass, true);
            Box(r, "CageLintel", new Vector3(cgx0 + 2.2f, Slab + 2.55f, cgz1), new Vector3(1.6f, 0.2f, 0.1f), _cageMat);
            Box(r, "CageGateSign", new Vector3(cgx0 + 2.2f, Slab + 2.8f, cgz1 + 0.05f), new Vector3(1.4f, 0.25f, 0.04f), _red);
            Label(r, "CageGateLabel", "PARTS - STAFF ONLY", new Vector3(cgx0 + 2.2f, Slab + 2.8f, cgz1 + 0.09f), 0f, 0.14f, Color.white);
            Box(r, "CageRoof", new Vector3((cgx0 + cgx1) * 0.5f, Slab + 2.65f, (cgz0 + cgz1) * 0.5f), new Vector3(cgx1 - cgx0, 0.04f, cgz1 - cgz0), _cageMat);
            for (int s = 0; s < 3; s++)
            {
                BoxG(r, "CageShelf" + s, cgx0 + 0.75f + s * 1.5f, Slab, cgz0 + 0.45f, new Vector3(1.3f, 1.8f, 0.5f), _steelDark, true);
                for (int h = 0; h < 3; h++)
                {
                    float sy = Slab + 0.55f + h * 0.55f;
                    Box(r, "CageBoard" + s + h, new Vector3(cgx0 + 0.75f + s * 1.5f, sy, cgz0 + 0.45f), new Vector3(1.3f, 0.04f, 0.5f), _steel);
                    if (h == 0) Box(r, "EngineBlock" + s, new Vector3(cgx0 + 0.75f + s * 1.5f, Slab + 0.4f, cgz0 + 0.45f), new Vector3(0.8f, 0.4f, 0.4f), _paint);
                    else Cyl(r, "SpareRim" + s + h, new Vector3(cgx0 + 0.75f + s * 1.5f, sy + 0.2f, cgz0 + 0.45f), 0.45f, 0.14f, _chrome, Quaternion.Euler(90f, 0f, 0f));
                }
            }
            Light(r, "CageLight", new Vector3((cgx0 + cgx1) * 0.5f, Slab + 2.4f, (cgz0 + cgz1) * 0.5f), new Color(1f, 0.9f, 0.7f), 2.0f, 6f);

            // 2-post LIFT in bay B with a half-stripped car on it (car sits on arm pads, grounded via posts)
            float lz = zf - 4.4f;
            float liftX = bayBx;
            Box(r, "LiftBase", new Vector3(liftX, Slab + 0.04f, lz), new Vector3(3.4f, 0.04f, 3.4f), _steelDark);
            for (int s = -1; s <= 1; s += 2)
            {
                BoxG(r, "LiftPost" + s, liftX + s * 1.7f, Slab, lz, new Vector3(0.28f, 3.0f, 0.4f), _hazard, true);
                Box(r, "LiftCarriage" + s, new Vector3(liftX + s * 1.7f, Slab + 1.7f, lz), new Vector3(0.4f, 0.4f, 0.5f), _steelDark);
                for (int a = -1; a <= 1; a += 2)
                    Box(r, "LiftArm" + s + a, new Vector3(liftX + s * 1.0f, Slab + 1.7f, lz + a * 0.75f), new Vector3(1.6f, 0.1f, 0.14f), _steel);
            }
            Box(r, "LiftTopBeam", new Vector3(liftX, Slab + 3.08f, lz), new Vector3(3.8f, 0.14f, 0.3f), _hazard);
            Light(r, "LiftSpot", new Vector3(liftX, Slab + 2.8f, lz + 1.2f), new Color(1f, 0.95f, 0.8f), 3.0f, 7f);
            // car yawed 90 so its length runs along Z (drive-in direction); raised 1.6m, sits on arm pads
            Car(r, "Car_OnLift", new Vector3(liftX, Slab + 1.75f - 0.33f + 0.33f - 0.33f + 0.0f, lz), 90f, _wreckBlue, true, 0f, true);
            // grounded exploded parts on the floor by the lift: hood, doors, seat, wheels
            Box(r, "Part_Hood", new Vector3(liftX + 2.9f, Slab + 0.05f, lz + 0.6f), new Vector3(1.4f, 0.1f, 1.7f), _wreckBlue, false, Quaternion.Euler(0f, 25f, 0f));
            Box(r, "Part_DoorA", new Vector3(liftX - 2.9f, Slab + 0.9f, lz - 1.2f), new Vector3(0.1f, 1.0f, 1.1f), _wreckBlue, false, Quaternion.Euler(0f, 0f, 8f));
            Box(r, "Part_DoorB", new Vector3(liftX - 2.8f, Slab + 0.9f, lz + 0.2f), new Vector3(0.1f, 1.0f, 1.1f), _wreckBlue, false, Quaternion.Euler(0f, 0f, -8f));
            Cyl(r, "Part_Wheel", new Vector3(liftX + 2.5f, Slab + 0.13f, lz - 1.6f), 0.66f, 0.26f, _tireMat);

            // bay A: second car being worked on (white, hood up) — the entry passage stays clear on its left
            // (bay A passage x -5.5..-1.7). Place the project car off to the side against the left wall
            Car(r, "Car_Project", new Vector3(-4.6f, Slab, zb + 8.5f), 0f, _wreckWhite, false, 0f, false);
            Box(r, "Car_ProjectHoodUp", new Vector3(-3.0f, Slab + 1.4f, zb + 8.5f), new Vector3(1.2f, 0.08f, 1.5f), _wreckWhite, false, Quaternion.Euler(0f, 0f, 55f));

            // OFFICE mezzanine: back-right over the shop floor, with a glass wall, desk, blueprints, filing cabinet
            float ox0 = x1 - 6.0f, oz0 = zb + 0.3f, oz1 = zb + 6.2f;
            Box(r, "Office_Slab", new Vector3((ox0 + x1) * 0.5f, L2 - 0.15f, (oz0 + oz1) * 0.5f), new Vector3(x1 - ox0 - 0.3f, 0.3f, oz1 - oz0), _steelDark, true);
            Box(r, "Office_Floor", new Vector3((ox0 + x1) * 0.5f, L2 + 0.005f, (oz0 + oz1) * 0.5f), new Vector3(x1 - ox0 - 0.4f, 0.02f, oz1 - oz0 - 0.1f), _walnut);
            for (int i = 0; i < 3; i++)
                Cyl(r, "Office_Col" + i, new Vector3(ox0 + 0.2f + i * 2.8f, Slab + (L2 - Slab - 0.3f) * 0.5f, oz1 - 0.1f), 0.22f, L2 - Slab - 0.3f, _hazard, null, true);
            // office front glass partition + door gap
            Wall(r, "Office_GlassF_A", ox0, oz1 - 0.05f, ox0 + 2.2f, oz1 - 0.05f, L2, L2 + 2.4f, 0.06f, _glass);
            Wall(r, "Office_GlassF_B", ox0 + 3.4f, oz1 - 0.05f, x1 - 0.2f, oz1 - 0.05f, L2, L2 + 2.4f, 0.06f, _glass);
            Box(r, "Office_Rail", new Vector3(ox0 + 1.2f, L2 + 1.0f, oz1 - 0.05f), new Vector3(2.4f, 0.05f, 0.06f), _hazard);
            Box(r, "Office_RoofBeam", new Vector3((ox0 + x1) * 0.5f, L2 + 2.4f, oz1 - 0.05f), new Vector3(x1 - ox0, 0.14f, 0.14f), _steelDark);
            Box(r, "Office_Ceiling", new Vector3((ox0 + x1) * 0.5f, L2 + 2.6f, (oz0 + oz1) * 0.5f), new Vector3(x1 - ox0 - 0.3f, 0.08f, oz1 - oz0), _steelDark);
            Label(r, "Office_Sign", "OFFICE", new Vector3(ox0 + 2.8f, L2 + 2.0f, oz1 + 0.02f), 0f, 0.25f, new Color(1f, 0.85f, 0.4f));
            // desk (grounded on office floor), chair, lamp, laptop, blueprint rolls & wall blueprints
            BoxG(r, "Desk_Top", x1 - 2.2f, L2 + 0.7f, zb + 3.0f, new Vector3(2.0f, 0.06f, 0.9f), _walnutLight, true);
            BoxG(r, "Desk_PedA", x1 - 3.0f, L2, zb + 3.0f, new Vector3(0.5f, 0.7f, 0.8f), _walnut, true);
            BoxG(r, "Desk_PedB", x1 - 1.4f, L2, zb + 3.0f, new Vector3(0.5f, 0.7f, 0.8f), _walnut, true);
            Chair(r, "Desk_Chair", x1 - 2.2f, zb + 2.2f, 180f, _leather, L2);
            Box(r, "Desk_Laptop", new Vector3(x1 - 2.0f, L2 + 0.8f, zb + 3.0f), new Vector3(0.38f, 0.02f, 0.26f), _steel);
            Box(r, "Desk_Screen", new Vector3(x1 - 2.0f, L2 + 0.95f, zb + 3.13f), new Vector3(0.38f, 0.25f, 0.02f), _cyan, false, Quaternion.Euler(-12f, 0f, 0f));
            Cyl(r, "Desk_LampStem", new Vector3(x1 - 2.7f, L2 + 0.95f, zb + 3.0f), 0.03f, 0.5f, _steelDark);
            Sph(r, "Desk_LampHead", new Vector3(x1 - 2.7f, L2 + 1.22f, zb + 3.0f), new Vector3(0.22f, 0.16f, 0.22f), _warm);
            Box(r, "Blueprint_Table", new Vector3(x1 - 2.2f, L2 + 0.82f, zb + 3.45f), new Vector3(1.0f, 0.01f, 0.4f), _cyan);
            for (int i = 0; i < 3; i++)
                Cyl(r, "BlueprintRoll" + i, new Vector3(x1 - 3.1f + i * 0.14f, L2 + 0.88f, zb + 2.7f), 0.1f, 0.6f, _cyan, Quaternion.Euler(0f, 0f, 90f));
            for (int i = 0; i < 4; i++)
            {
                float bpx = ox0 + 0.9f + i * 1.3f;
                Box(r, "WallBlueprint" + i, new Vector3(bpx, L2 + 1.6f, zb + 0.22f), new Vector3(1.0f, 0.75f, 0.03f), _cyan);
                Box(r, "BPFrame" + i, new Vector3(bpx, L2 + 1.6f, zb + 0.2f), new Vector3(1.1f, 0.85f, 0.03f), _walnut);
                Box(r, "BPLineH" + i, new Vector3(bpx, L2 + 1.6f, zb + 0.245f), new Vector3(0.8f, 0.02f, 0.01f), Color.white == Color.black ? _white : _white);
                Box(r, "BPLineV" + i, new Vector3(bpx, L2 + 1.6f, zb + 0.245f), new Vector3(0.02f, 0.55f, 0.01f), _white);
            }
            BoxG(r, "FilingCabinet", ox0 + 0.45f, L2, zb + 1.2f, new Vector3(0.6f, 1.4f, 0.55f), _steel, true);
            for (int i = 0; i < 3; i++) Box(r, "Drawer" + i, new Vector3(ox0 + 0.45f, L2 + 0.3f + i * 0.42f, zb + 1.5f), new Vector3(0.5f, 0.34f, 0.02f), _steelDark);
            Light(r, "OfficeLight", new Vector3((ox0 + x1) * 0.5f, L2 + 2.3f, zb + 3.2f), new Color(1f, 0.9f, 0.7f), 2.0f, 6f);
            // stair to office along right wall (x1-1.2), 18 steps from the shop floor front
            Stair(r, "OfficeStair", ox0 - 0.9f, oz1 + 6.0f + 0.0f, -0.32f, 1.5f, 18, 0.2f, _steelDark);
            // stair rail
            Box(r, "OfficeStairRail", new Vector3(ox0 - 0.1f, 2.1f, oz1 + 3.2f), new Vector3(0.05f, 0.9f, 5.7f), _hazard);

            // counter + process bench (same ids as legacy)
            StoreCounter(r, "Chop_StoreCounter", new Vector3(x0 + 1.0f, Slab, zf - 3.6f), "Chop Shop Parts Fence", "parts", "ashford_chop_shop", _red, _amber, 90f);
            ProcessBench(r, "Chop_ProcessBench", new Vector3(x1 - 1.0f, Slab, zf - 8.0f), "Torch & Strip Bench", "parts", _obsidian, _amber, -90f);
            // welding rig by bench
            Cyl(r, "GasTankA", new Vector3(x1 - 1.0f, Slab + 0.6f, zf - 9.3f), 0.28f, 1.2f, _drumColor(_paint));
            Cyl(r, "GasTankB", new Vector3(x1 - 1.0f, Slab + 0.6f, zf - 9.7f), 0.28f, 1.2f, _steelDark);
            // oil drums + tire stacks inside
            Drum(r, "DrumIn0", x0 + 0.7f, zb + 5.3f + 0f, Slab, _wreckBlue);
            TireStack(r, "TireStackIn0", x0 + 1.5f, zb + 6.8f, 5, Slab);
            TireStack(r, "TireStackIn1", x0 + 0.7f, zb + 6.9f, 4, Slab);

            // --- forecourt: wrecks (NOT black), tire stacks, drums, fence, neon open sign
            Car(r, "Wreck_Green", new Vector3(-5.0f, 0.06f, zf + 2.5f), 15f, _wreckGreen, false, 0f, true);
            Car(r, "Wreck_Beige", new Vector3(5.2f, 0.06f, zf + 3.0f), -12f, _wreckBeige, false, 0f, false);
            Car(r, "Wreck_Rust", new Vector3(0.2f, 0.06f, zf + 4.8f), 80f, _rust, true, 0f, false);
            TireStack(r, "TireStackA", x0 + 0.5f, zf + 1.2f, 6, 0.06f);
            TireStack(r, "TireStackB", x0 + 1.3f, zf + 1.3f, 4, 0.06f);
            TireStack(r, "TireStackC", x1 - 0.5f, zf + 1.2f, 7, 0.06f);
            Drum(r, "DrumA", x1 - 1.6f, zf + 1.2f, 0.06f, _rust);
            Drum(r, "DrumB", x1 - 2.2f, zf + 1.0f, 0.06f, _wreckBlue);
            // chain-link fence segments along forecourt sides (decor, posts only get colliders)
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 5; i++)
                {
                    Cyl(r, "FencePost" + s + i, new Vector3(s * (W * 0.5f + 1.4f), 0.06f + 0.9f, zf + 0.4f + i * 1.0f), 0.08f, 1.8f, _cageMat);
                }
                Box(r, "FenceMesh" + s, new Vector3(s * (W * 0.5f + 1.4f), 0.06f + 0.9f, zf + 2.4f), new Vector3(0.02f, 1.6f, 4.0f), _glass);
                Box(r, "FenceTop" + s, new Vector3(s * (W * 0.5f + 1.4f), 0.06f + 1.8f, zf + 2.4f), new Vector3(0.05f, 0.05f, 4.0f), _cageMat);
            }
            // big neon: OPEN + wrench sign hanging at the front corner
            Box(r, "OpenSignBack", new Vector3(x1 + 0.25f, 2.6f, zf + 0.35f), new Vector3(1.4f, 0.6f, 0.08f), _obsidian);
            Box(r, "OpenSignTube", new Vector3(x1 + 0.25f, 2.6f, zf + 0.42f), new Vector3(1.2f, 0.1f, 0.04f), _red);
            Label(r, "OpenSignText", "OPEN", new Vector3(x1 + 0.25f, 2.6f, zf + 0.46f), 0f, 0.3f, new Color(1f, 0.3f, 0.3f));
            Box(r, "WrenchNeonShaft", new Vector3(x0 - 0.35f, 2.6f, zf + 0.5f), new Vector3(0.1f, 1.6f, 0.06f), _amber, false, Quaternion.Euler(0f, 0f, 35f));
            Sph(r, "WrenchNeonHead", new Vector3(x0 - 0.35f - 0.46f, 2.6f + 0.66f, zf + 0.5f), new Vector3(0.4f, 0.4f, 0.1f), _amber);
            Light(r, "WrenchGlow", new Vector3(x0 - 0.5f, 2.6f, zf + 1.4f), new Color(1f, 0.6f, 0.2f), 1.8f, 6f);
            Light(r, "ForecourtFlood", new Vector3(0f, 5.0f, zf + 4.0f), new Color(1f, 0.85f, 0.6f), 3.4f, 14f);
            GameObject flick = Group(r, "ForecourtFlickerHost", new Vector3(0f, 3.0f, zf + 3.0f));
            Light fl = flick.AddComponent<Light>();
            fl.type = LightType.Point; fl.color = new Color(1f, 0.3f, 0.2f); fl.range = 6f; fl.shadows = LightShadows.None;
            Pulse pu = flick.AddComponent<Pulse>(); pu.L = fl; pu.Base = 1.2f; pu.Amp = 0.6f; pu.Speed = 4f;

            MakeGate(r, "Gate_Chop", bayAx, zf + 0.05f, bayW, bayH, f.level, _corrug);
        }

        private Material _drumColor(Material m) { return m; }
    }
}
