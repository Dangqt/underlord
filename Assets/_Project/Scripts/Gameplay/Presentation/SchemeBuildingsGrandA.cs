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
    /// Round 3 (docs/team/town-clean-highpoly-blueprint.md): clean muted palette (max 2 wall tones + ONE
    /// accent per building), uniform steady warm shop glow, high-poly TownMeshKit meshes (BeveledBox,
    /// SmoothCylinder, SmoothSphere, TaperedCylinder, CurvedAwning, ArchPanel) instead of primitives,
    /// static signage only (no spinners, no pulsing lights, no rainbow accents).
    /// Detail LOD: each building root (Grand_PackShop / Grand_VapeLounge / Grand_ChopShop) gets ONE LODGroup
    /// with a single level (DetailLodTransition = 0.14f, detailRenderers); detailRenderers = every enabled child
    /// renderer whose part name is NOT essential per IsEssentialPart. Essential renderers (LotPad, main walls,
    /// floor slabs, RoofSlab / Parapet_* / Cornice_*, big roof shapes, main doors + Lock* label, fascia / sign
    /// boards + text, *_Glass window glass, ShopPane panes, exterior pylons) sit in no LOD level, so Unity keeps
    /// them drawn at every distance; window frame bars, sills, awnings, roof units, interior furniture, props
    /// and small trim are culled far away. LOD only hides renderers: colliders, interactables, lights, names,
    /// materials and positions are untouched; AddComponent&lt;LODGroup&gt; in ApplyDetailLod is the only new
    /// component kind.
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

        // materials (blueprint section 2 muted palette)
        private Material _brick, _brickAlt, _stone, _cream, _sand, _sage, _slateBlue, _trim;
        private Material _roof, _roofBrown, _metal, _metalLight, _brass, _glass, _warm;
        private Material _green, _slateDeep, _coral;
        private Material _walnut, _walnutLight, _parquet, _leather, _felt, _velvet;
        private Material _concrete, _concreteLight, _rubber, _tireMat, _cageMat;
        private Material _wreckGreen, _wreckBlue, _wreckBeige, _wreckWhite, _paint;
        private Material _textMat;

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

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
        }

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader emi = Shader.Find("Underlord/EmissiveGlow");
            if (emi == null) emi = lit;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _textMat = TextDepthMat(_font, _owned);

            // Blueprint section 2: walls (brick / cream / stone / sage / slate blue / sand), off-white trim,
            // charcoal / brown roofs, dark blue-grey glass, dark metal, ONE accent per building.
            // Normal-map pass (docs/team/town-normal-maps.md, seat N2): structural surfaces take the shared
            // TownTextureLibrary albedo + normal map through Lit(shader, color, metal, smooth, surface, tiling);
            // _BaseColor is untouched so the palette hexes stay identical. TownMeshKit faces carry 0..1 planar UVs,
            // so tiling = repeats across one face: brick 5.5, stone / stucco walls 4.5, concrete 4.0, parquet 4.5,
            // walnut joinery / counters 3.0-3.5. Glass, glows, metals, rubber, leather, felt, velvet and painted
            // accents stay smooth (plain Lit, no texture / normal map).
            _brick = Lit(lit, Hex(0xA9563F), 0.02f, 0.18f, TownSurface.Brick, 5.5f);
            _brickAlt = Lit(lit, Hex(0x9A4E3B), 0.02f, 0.16f, TownSurface.Brick, 5.5f);
            _stone = Lit(lit, Hex(0xCFC4B0), 0.02f, 0.24f, TownSurface.Stone, 4.5f);
            _cream = Lit(lit, Hex(0xE4D8BE), 0.02f, 0.26f, TownSurface.Stucco, 4.5f);
            _sand = Lit(lit, Hex(0xD8C49E), 0.02f, 0.24f, TownSurface.Stucco, 4.5f);
            _sage = Lit(lit, Hex(0x9DAE94), 0.02f, 0.22f, TownSurface.Stucco, 4.5f);
            _slateBlue = Lit(lit, Hex(0x8FA3B0), 0.02f, 0.24f, TownSurface.Stucco, 4.5f);
            _trim = Lit(lit, Hex(0xEDE8DC), 0.02f, 0.28f);
            _roof = Lit(lit, Hex(0x3A3D42), 0.05f, 0.24f);
            _roofBrown = Lit(lit, Hex(0x4E3F33), 0.05f, 0.24f);
            _metal = Lit(lit, Hex(0x2B2E31), 0.55f, 0.46f);
            _metalLight = Lit(lit, Hex(0x6E7478), 0.65f, 0.48f);
            _brass = Lit(lit, Hex(0xC9A23A), 0.78f, 0.56f);
            _glass = Lit(lit, Hex(0x263544), 0.22f, 0.62f);
            // accents: PackShop deep green, VapeLounge slate blue, ChopShop muted coral
            _green = Lit(lit, Hex(0x2F5D45), 0.04f, 0.26f);
            _slateDeep = Lit(lit, Hex(0x44586A), 0.05f, 0.28f);
            _coral = Lit(lit, Hex(0xA6503F), 0.05f, 0.28f);
            // interior floors / furniture: muted walnut + parquet (Wood albedo + normal map; leather / felt /
            // velvet stay smooth fabrics)
            _walnut = Lit(lit, new Color(0.26f, 0.19f, 0.13f), 0.03f, 0.36f, TownSurface.Wood, 3.5f);
            _walnutLight = Lit(lit, new Color(0.42f, 0.31f, 0.21f), 0.03f, 0.34f, TownSurface.Wood, 3.0f);
            _parquet = Lit(lit, new Color(0.47f, 0.36f, 0.24f), 0.03f, 0.42f, TownSurface.Wood, 4.5f);
            _leather = Lit(lit, new Color(0.33f, 0.22f, 0.15f), 0.03f, 0.34f);
            _felt = Lit(lit, Hex(0x2F5D45), 0.0f, 0.12f);
            _velvet = Lit(lit, Hex(0x44586A), 0.02f, 0.18f);
            _concrete = Lit(lit, new Color(0.32f, 0.32f, 0.31f), 0.04f, 0.22f, TownSurface.Concrete, 4.0f);
            _concreteLight = Lit(lit, new Color(0.50f, 0.50f, 0.49f), 0.04f, 0.24f, TownSurface.Concrete, 4.0f);
            _rubber = Lit(lit, new Color(0.10f, 0.10f, 0.11f), 0.02f, 0.16f);
            _tireMat = Lit(lit, new Color(0.12f, 0.12f, 0.13f), 0.02f, 0.10f);
            _cageMat = Lit(lit, new Color(0.36f, 0.38f, 0.40f), 0.60f, 0.38f);
            _wreckGreen = Lit(lit, Hex(0x9DAE94), 0.25f, 0.26f);
            _wreckBlue = Lit(lit, Hex(0x3F5670), 0.30f, 0.28f);
            _wreckBeige = Lit(lit, Hex(0xB8BCC0), 0.30f, 0.28f);
            _wreckWhite = Lit(lit, Hex(0xE6E4DE), 0.28f, 0.30f);
            _paint = Lit(lit, Hex(0x7A3B36), 0.20f, 0.36f);
            // ONE uniform steady warm shop / counter glow: #F0C878, emission ~2.0 (no cyan / magenta / violet)
            _warm = Glow(emi, Hex(0xF0C878), new Color(1.88f, 1.57f, 0.94f));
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

        /// <summary>Lit material + shared TownTextureLibrary surface: applies the tiling albedo (_BaseMap /
        /// _MainTex) and its normal map (_BumpMap + _NORMALMAP) while _BaseColor stays the palette tint.
        /// The material is created and registered in _owned once by the plain Lit overload.</summary>
        private Material Lit(Shader s, Color c, float metal, float smooth, TownSurface surface, float tiling)
        {
            Material m = Lit(s, c, metal, smooth);
            TownTextureLibrary.Apply(m, surface, tiling);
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

        // ------------------------------------------------------------------ high-poly part builders (TownMeshKit)

        /// <summary>BeveledBox bevel fraction for a world-space size (chamfer ~bevelM along the longest axis,
        /// quantised to 0.005 steps so only a small set of shared meshes is cached).</summary>
        private static float BevelFrac(Vector3 size, float bevelM)
        {
            float maxDim = Mathf.Max(Mathf.Abs(size.x), Mathf.Max(Mathf.Abs(size.y), Mathf.Abs(size.z)));
            float b = Mathf.Clamp(2f * bevelM / Mathf.Max(0.05f, maxDim), 0.01f, 0.32f);
            return Mathf.Clamp(Mathf.Round(b * 200f) / 200f, 0.01f, 0.32f);
        }

        private static GameObject Place(GameObject go, Vector3 pos, Vector3 size, Quaternion? rot = null)
        {
            if (go == null) return null;
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            return go;
        }

        /// <summary>Beveled high-poly box (TownMeshKit.BeveledBox + MeshObject, no primitives). collide adds a
        /// BoxCollider on the scaled part (size 1, centre 0) so the world bounds equal the box exactly.</summary>
        private static GameObject Box(Transform p, string n, Vector3 pos, Vector3 size, Material m, bool collide = false, Quaternion? rot = null)
        {
            GameObject go = Place(TownMeshKit.MeshObject(n, TownMeshKit.BeveledBox(BevelFrac(size, 0.07f)), m, p), pos, size, rot);
            if (collide && go != null)
            {
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.size = Vector3.one;
                bc.center = Vector3.zero;
            }
            return go;
        }

        /// <summary>Box with its bottom sitting at baseY (grounded helper).</summary>
        private static GameObject BoxG(Transform p, string n, float x, float baseY, float z, Vector3 size, Material m, bool collide = false)
        {
            return Box(p, n, new Vector3(x, baseY + size.y * 0.5f, z), size, m, collide);
        }

        /// <summary>Smooth cylinder (TownMeshKit.SmoothCylinder(20), unit diameter x unit height, centred).
        /// collide adds the same world capsule the legacy primitive carried (radius dia/2, height).</summary>
        private static GameObject Cyl(Transform p, string n, Vector3 pos, float dia, float height, Material m, Quaternion? rot = null, bool collide = false)
        {
            GameObject go = Place(TownMeshKit.MeshObject(n, TownMeshKit.SmoothCylinder(20), m, p), pos, new Vector3(dia, height, dia), rot);
            if (collide && go != null)
            {
                CapsuleCollider cc = go.AddComponent<CapsuleCollider>();
                cc.direction = 1;
                cc.radius = 0.5f;
                cc.height = 1f;
                cc.center = Vector3.zero;
            }
            return go;
        }

        /// <summary>Tapered smooth cylinder (TownMeshKit.TaperedCylinder): base radius 0.5 at -Y, top 0.5*topScale at +Y.</summary>
        private static GameObject Taper(Transform p, string n, Vector3 pos, Vector3 size, Material m, float topScale = 0.55f, int sides = 20)
        {
            return Place(TownMeshKit.MeshObject(n, TownMeshKit.TaperedCylinder(sides, topScale), m, p), pos, size);
        }

        /// <summary>Smooth sphere (TownMeshKit.SmoothSphere(18, 12)); size = diameters.</summary>
        private static GameObject Sph(Transform p, string n, Vector3 pos, Vector3 size, Material m)
        {
            return Place(TownMeshKit.MeshObject(n, TownMeshKit.SmoothSphere(18, 12), m, p), pos, size);
        }

        /// <summary>Curved canvas awning (TownMeshKit.CurvedAwning): top edge attached at pos (y = 0, z = 0 local),
        /// curving down -Y and out +Z.</summary>
        private static GameObject Curved(Transform p, string n, Vector3 pos, float width, float depth, float drop, Material m, float thickness = 0.06f)
        {
            return Place(TownMeshKit.MeshObject(n, TownMeshKit.CurvedAwning(width, depth, drop, thickness), m, p), pos, Vector3.one);
        }

        /// <summary>Arched panel (TownMeshKit.ArchPanel(12)): scale = (width, height, thickness), semicircular top.</summary>
        private static GameObject Arch(Transform p, string n, Vector3 pos, Vector3 size, Material m)
        {
            return Place(TownMeshKit.MeshObject(n, TownMeshKit.ArchPanel(12), m, p), pos, size);
        }

        /// <summary>Invisible BoxCollider carrier (bounds only, no rendered surface).</summary>
        private static GameObject InvisibleCollider(Transform p, string n, Vector3 pos, Vector3 size)
        {
            GameObject go = Box(p, n, pos, size, null, true);
            if (go != null)
            {
                Renderer r = go.GetComponent<Renderer>();
                if (r != null) r.enabled = false;
            }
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

        /// <summary>Static steady point light (no pulsing / blinking anywhere in this builder).</summary>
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
            Box(t, "Plinth", new Vector3(0f, 0.04f, 0f), new Vector3(1.08f, 0.08f, 0.58f), _metal);
            Box(t, "Desk", new Vector3(0f, 0.50f, 0f), new Vector3(1.05f, 0.92f, 0.56f), body);
            Box(t, "Top", new Vector3(0f, 0.99f, 0f), new Vector3(1.12f, 0.06f, 0.62f), _brass);
            Box(t, "GlowStrip", new Vector3(0f, 0.86f, 0.29f), new Vector3(0.96f, 0.05f, 0.03f), glow);
            Box(t, "Register", new Vector3(0.22f, 1.13f, 0f), new Vector3(0.32f, 0.22f, 0.26f), _metal);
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
            Box(t, "Plinth", new Vector3(0f, 0.04f, 0f), new Vector3(1.04f, 0.08f, 0.58f), _metal);
            Box(t, "BenchBase", new Vector3(0f, 0.48f, 0f), new Vector3(1.00f, 0.88f, 0.56f), body);
            Box(t, "WorkTop", new Vector3(0f, 0.95f, 0f), new Vector3(1.08f, 0.06f, 0.62f), _brass);
            Box(t, "Apparatus", new Vector3(0f, 1.18f, 0f), new Vector3(0.46f, 0.40f, 0.34f), _metal);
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
            Box(p, n + "_T", new Vector3(cx, cy + h * 0.5f, z), new Vector3(w + 2 * t, t, 0.16f), frame);
            Box(p, n + "_B", new Vector3(cx, cy - h * 0.5f, z), new Vector3(w + 2 * t, t, 0.16f), frame);
            Box(p, n + "_L", new Vector3(cx - w * 0.5f, cy, z), new Vector3(t, h, 0.16f), frame);
            Box(p, n + "_R", new Vector3(cx + w * 0.5f, cy, z), new Vector3(t, h, 0.16f), frame);
            Box(p, n + "_M", new Vector3(cx, cy, z), new Vector3(0.06f, h, 0.12f), frame);
        }

        /// <summary>Arched upper window: ArchPanel frame (recessed) + ArchPanel glass (proud) + stone sill.</summary>
        private static void ArchWindow(Transform p, Material frame, Material glass, Material sill, string n, float cx, float cy, float z, float w, float h)
        {
            Arch(p, n + "_Frame", new Vector3(cx, cy, z), new Vector3(w + 0.3f, h + 0.3f, 0.1f), frame);
            Arch(p, n + "_Glass", new Vector3(cx, cy, z + 0.04f), new Vector3(w, h, 0.08f), glass);
            Box(p, n + "_Sill", new Vector3(cx, cy - h * 0.5f - 0.08f, z + 0.08f), new Vector3(w + 0.5f, 0.14f, 0.34f), sill);
        }

        /// <summary>Roof slab, parapet and cornice on four sides (front is +Z).</summary>
        private void RoofAndParapet(float x0, float x1, float zb, float zf, float y, Material slab, Material parapet, Material cornice)
        {
            Box(_root, "RoofSlab", new Vector3((x0 + x1) * 0.5f, y + 0.15f, (zb + zf) * 0.5f), new Vector3(x1 - x0 + 0.4f, 0.3f, zf - zb + 0.4f), slab, true);
            Wall(_root, "Parapet_F", x0 - 0.2f, zf + 0.15f, x1 + 0.2f, zf + 0.15f, y + 0.3f, y + 1.2f, 0.3f, parapet, false);
            Wall(_root, "Parapet_B", x0 - 0.2f, zb - 0.15f, x1 + 0.2f, zb - 0.15f, y + 0.3f, y + 1.2f, 0.3f, parapet, false);
            Wall(_root, "Parapet_L", x0 - 0.15f, zb, x0 - 0.15f, zf, y + 0.3f, y + 1.2f, 0.3f, parapet, false);
            Wall(_root, "Parapet_R", x1 + 0.15f, zb, x1 + 0.15f, zf, y + 0.3f, y + 1.2f, 0.3f, parapet, false);
            Box(_root, "Cornice_F", new Vector3((x0 + x1) * 0.5f, y + 1.25f, zf + 0.25f), new Vector3(x1 - x0 + 0.9f, 0.16f, 0.6f), cornice);
            Box(_root, "Cornice_L", new Vector3(x0 - 0.25f, y + 1.25f, (zb + zf) * 0.5f), new Vector3(0.6f, 0.16f, zf - zb + 0.9f), cornice);
            Box(_root, "Cornice_R", new Vector3(x1 + 0.25f, y + 1.25f, (zb + zf) * 0.5f), new Vector3(0.6f, 0.16f, zf - zb + 0.9f), cornice);
            Box(_root, "Cornice_B", new Vector3((x0 + x1) * 0.5f, y + 1.25f, zb - 0.25f), new Vector3(x1 - x0 + 0.9f, 0.16f, 0.6f), cornice);
        }

        /// <summary>Door blocker + sign driven by the lot unlock level.</summary>
        private void MakeGate(Transform parent, string name, float doorX, float zf, float doorW, float doorH, int unlockLevel, Material doorMat)
        {
            if (unlockLevel <= 1) return; // open from the start (Downtown Pack & Card Shop on its level-1 lot)
            GameObject g = Group(parent, name, new Vector3(doorX, 0f, zf));
            GameObject panel = Box(g.transform, "LockedDoorPanel", new Vector3(0f, Slab + doorH * 0.5f, 0.0f), new Vector3(doorW, doorH, 0.14f), doorMat, true);
            GameObject lockBar = Box(g.transform, "LockBar", new Vector3(0f, Slab + doorH * 0.58f, 0.12f), new Vector3(1.2f, 0.08f, 0.06f), _brass);
            GameObject lockPlate = Box(g.transform, "LockPlate", new Vector3(0f, Slab + doorH * 0.52f, 0.1f), new Vector3(2.0f, 0.56f, 0.04f), _coral);
            GameObject sign = Group(g.transform, "LockedSign", new Vector3(0f, Slab + doorH * 0.52f, 0.2f));
            Label(sign.transform, "LockText", "LOCKED  LV " + unlockLevel, Vector3.zero, 0f, 0.28f, new Color(0.96f, 0.92f, 0.82f));
            GateWatcher gw = g.AddComponent<GateWatcher>();
            gw.Level = unlockLevel;
            gw.Closed = new[] { panel, lockBar, lockPlate, sign };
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
            Box(g.transform, "Frame", new Vector3(0f, 0.22f, 0f), new Vector3(0.40f, 0.40f, 0.40f), _walnut);
        }

        private void Stool(Transform p, string n, float x, float z, float baseY, Material seat)
        {
            GameObject g = Group(p, n, new Vector3(x, baseY, z));
            Cyl(g.transform, "Post", new Vector3(0f, 0.34f, 0f), 0.08f, 0.68f, _metalLight);
            Cyl(g.transform, "Seat", new Vector3(0f, 0.70f, 0f), 0.42f, 0.10f, seat);
            Cyl(g.transform, "Foot", new Vector3(0f, 0.02f, 0f), 0.36f, 0.04f, _metalLight);
        }

        // ------------------------------------------------------------------ detail LOD (one LODGroup per building root)

        /// <summary>Screen-relative height below which the detail-only parts are switched off (single level).</summary>
        public const float DetailLodTransition = 0.14f;

        /// <summary>Essential (always drawn) part families, matched on the start of the renderer's GameObject name.</summary>
        private static readonly string[] EssentialPrefixes =
        {
            "Wall",        // Wall_Back / Wall_Left / Wall_Right (exterior walls; WallBlueprint props excluded below)
            "Front",       // Front_Pier* / Front_Lintel / Front_Spandrel / Front_Upper* / Front_Beam* / Front_Band
            "SidePlinth", "SideBand",
            "Parapet",     // Parapet_F/B/L/R + ParapetCap
            "Cornice",     // Cornice_F/L/R/B
            "Gable_",      // gable_Step1..3 + Gable_Cap
            "Turret",      // Turret / TurretRing / TurretRoof (finial / ball / win excluded below)
            "ShopPane",    // VapeLounge ground storey glowing panes
            "Upper_Front", // VapeLounge cantilevered upper storey wall
            "Pylon",       // VapeLounge stone pylons
            "Door",        // DoorFrame* / DoorFanlight / DoorArch / Door_OpenLeaf* / DoorDrum* / DoorRail* (DoorStep excluded)
            "Lock",        // LockedDoorPanel / LockBar / LockPlate / LockedSign / LockText
            "Fascia",      // fascia trim / board / plate / text
            "Sign",        // sign trim / board / text
            "OpenSign",    // forecourt OPEN board
            "BayPlate", "BayNumText",
            "Sawtooth",    // ChopShop sawtooth roof slopes / sky glass / risers
            "Chimney",     // chop shop brick chimney + cap
            "Tower",       // roof water tower legs / tank / cone
            "Crane"        // roof service crane mast / jib / cable / hook
        };

        /// <summary>Essential (always drawn) parts matched on the exact renderer GameObject name.</summary>
        private static readonly string[] EssentialExact =
        {
            "LotPad", "Slab", "RoofSlab", "Cantilever_Soffit"
        };

        private static bool StartsWith(string s, string prefix)
        {
            return s.StartsWith(prefix, StringComparison.Ordinal);
        }

        private static bool IsIn(string s, string[] names)
        {
            for (int i = 0; i < names.Length; i++) if (s == names[i]) return true;
            return false;
        }

        /// <summary>
        /// Detail-vs-essential classifier. True = always-visible essential (listed in no LOD level): LotPad,
        /// main walls (Wall_*, Front_*), flank plinths / bands, floor slabs (Slab, *_Slab), RoofSlab / Parapet* /
        /// Cornice*, gable / turret mass, chop shop sawtooth roof / chimney / water tower / crane, main doors
        /// (DoorFrame* / DoorFanlight / DoorArch / Door_OpenLeaf* / roll-up DoorDrum* + DoorRail* + BayPlate* +
        /// BayNumText*), Lock* gate panel + lock bar / plate / sign / LockText, fascia + sign boards and their
        /// labels, ShopPane panes, ShopWindow / UpWin / Ribbon *_Glass panes, Cantilever_Soffit, Upper_Front,
        /// Pylon*. False = detail hidden when the building is far: window frame bars _T/_B/_L/_R/_M, sills,
        /// mullions, pilasters, awnings + posts, planters, roof units / vents, all interior walls, floors,
        /// stairs, rails, balusters, furniture, counters, benches, cases, booths, cars, drums, tires, props
        /// and every label other than fascia / sign / bay / Lock text. Unknown or new parts default to detail.
        /// </summary>
        public static bool IsEssentialPart(string partName)
        {
            if (string.IsNullOrEmpty(partName)) return false;
            // detail parts that share a prefix with an essential family
            if (StartsWith(partName, "FrontBumper")) return false;    // car bumper
            if (StartsWith(partName, "WallBlueprint")) return false;  // framed office blueprint
            if (StartsWith(partName, "TurretFinial") || StartsWith(partName, "TurretBall") || StartsWith(partName, "TurretWin")) return false;
            if (partName == "DoorStep") return false;
            // *_Glass: WindowFrame / ArchWindow panes (also the glass hall wall) keep facades readable at distance
            if (partName.EndsWith("_Glass", StringComparison.Ordinal)) return true;
            // floor slabs (Mezz_Slab / Loft_Slab / Office_Slab); Slab / RoofSlab are exact matches below
            if (partName.EndsWith("_Slab", StringComparison.Ordinal)) return true;
            if (IsIn(partName, EssentialExact)) return true;
            for (int i = 0; i < EssentialPrefixes.Length; i++)
                if (StartsWith(partName, EssentialPrefixes[i])) return true;
            return false;
        }

        /// <summary>
        /// Adds ONE LODGroup to the building root: a single level at DetailLodTransition holding every enabled
        /// child renderer whose part name is NOT essential (IsEssentialPart false). Essential renderers are
        /// listed in no LOD level, so Unity keeps drawing them at every distance. Disabled renderers (the
        /// InvisibleCollider carriers) are skipped so the LODGroup never re-enables them. Colliders,
        /// interactables, lights and TextMesh data are not touched; no new material, mesh or geometry.
        /// </summary>
        private static void ApplyDetailLod(Transform root)
        {
            if (root == null) return;
            Renderer[] all = root.GetComponentsInChildren<Renderer>(true);
            if (all == null || all.Length == 0) return;
            List<Renderer> detailRenderers = new List<Renderer>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                Renderer rend = all[i];
                if (rend == null || !rend.enabled) continue;
                if (IsEssentialPart(rend.gameObject.name)) continue;
                detailRenderers.Add(rend);
            }
            if (detailRenderers.Count == 0) return;
            // Detail parts (window bars/sills, furniture, railings, roof units, tools ...) do not cast sun shadows.
            for (int i = 0; i < detailRenderers.Count; i++)
            {
                if (detailRenderers[i] != null) detailRenderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            LODGroup lg = root.GetComponent<LODGroup>();
            if (lg == null) lg = root.gameObject.AddComponent<LODGroup>();
            LOD[] lods = { new LOD(DetailLodTransition, detailRenderers.ToArray()) };
            lg.SetLODs(lods);
            lg.RecalculateBounds();
        }

        // ================================================================== 1. PACK & CARD SHOP (accent: deep green + brass)

        private void BuildPackShop(LotFrame f)
        {
            Transform r = BeginBuilding("Grand_PackShop", f);
            float W = Mathf.Min(f.w - 1.0f, 14f);
            float D = Mathf.Min(f.d - 1.5f, 16.5f);
            float x0 = -W * 0.5f, x1 = W * 0.5f;
            float zb = -f.d * 0.5f + 0.75f, zf = zb + D;
            float cz = (zb + zf) * 0.5f;
            float doorW = 2.8f, doorH = 3.1f;
            Material accent = _green;

            // --- ground slab + muted parquet floor + ONE clean entrance runner
            Box(r, "Slab", new Vector3(0f, Slab * 0.5f, cz), new Vector3(W, Slab, D), _concrete, true);
            Box(r, "ParquetFloor", new Vector3(0f, Slab + 0.01f, cz), new Vector3(W - 0.5f, 0.02f, D - 0.5f), _parquet);
            Box(r, "EntranceRunner", new Vector3(0f, Slab + 0.026f, zf - 2.0f), new Vector3(2.2f, 0.012f, 3.4f), accent);

            // --- walls (warm brick exterior, stone piers / trim)
            float wallTop = RoofY;
            Wall(r, "Wall_Back", x0, zb, x1, zb, 0f, wallTop, WallT, _brick);
            Wall(r, "Wall_Left", x0, zb, x0, zf, 0f, wallTop, WallT, _brick);
            Wall(r, "Wall_Right", x1, zb, x1, zf, 0f, wallTop, WallT, _brick);
            Wall(r, "Front_PierL", x0, zf, x0 + 0.9f, zf, 0f, StoreyH, WallT, _stone);
            Wall(r, "Front_PierR", x1 - 0.9f, zf, x1, zf, 0f, StoreyH, WallT, _stone);
            Wall(r, "Front_PierDoorL", -doorW * 0.5f - 0.7f, zf, -doorW * 0.5f, zf, 0f, StoreyH, WallT, _stone);
            Wall(r, "Front_PierDoorR", doorW * 0.5f, zf, doorW * 0.5f + 0.7f, zf, 0f, StoreyH, WallT, _stone);
            Wall(r, "Front_Lintel", -doorW * 0.5f, zf, doorW * 0.5f, zf, doorH, StoreyH, WallT, _stone);
            Wall(r, "Front_Spandrel", x0, zf, x1, zf, StoreyH, StoreyH + 0.5f, WallT, _trim);
            Wall(r, "Front_Upper", x0, zf, x1, zf, StoreyH + 0.5f, wallTop, WallT, _brick);
            // stone plinth band along both flanks + one clean trim band (replaces the ladder of 8 bands)
            for (int s = -1; s <= 1; s += 2)
            {
                Box(r, "SidePlinth" + s, new Vector3(s * (W * 0.5f + 0.04f), 0.4f, cz), new Vector3(0.1f, 0.8f, D), _stone);
                Box(r, "SideBand" + s, new Vector3(s * (W * 0.5f + 0.04f), StoreyH + 0.25f, cz), new Vector3(0.1f, 0.16f, D), _trim);
            }

            // display windows: uniform warm shop pane (#F0C878) in an off-white frame, accent header, stone sill
            float ww = (-doorW * 0.5f - 0.7f) - (x0 + 0.9f);
            float wx = (x0 + 0.9f + (-doorW * 0.5f - 0.7f)) * 0.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                float cxw = s * Mathf.Abs(wx);
                Wall(r, "Knee" + s, cxw - ww * 0.5f, zf, cxw + ww * 0.5f, zf, 0f, 0.7f, WallT, _walnut);
                WindowFrame(r, _trim, _warm, "ShopWindow" + s, cxw, 0.7f + 1.1f, zf + 0.04f, ww, 2.2f, true);
                Box(r, "ShopSill" + s, new Vector3(cxw, 0.7f, zf + 0.16f), new Vector3(ww + 0.34f, 0.1f, 0.34f), _stone);
                Box(r, "WinHeader" + s, new Vector3(cxw, StoreyH - 0.28f, zf + 0.1f), new Vector3(ww + 0.3f, 0.42f, 0.12f), accent);
                Light(r, "WinGlow" + s, new Vector3(cxw, StoreyH - 0.6f, zf - 1.0f), new Color(1f, 0.84f, 0.58f), 1.8f, 6f);
            }

            // arched upper windows (3) — ArchPanel frame + dark glass + stone sill
            for (int i = 0; i < 3; i++)
            {
                float ux = -4.3f + i * 4.3f;
                ArchWindow(r, _trim, _glass, _stone, "UpWin" + i, ux, StoreyH + 2.6f, zf + 0.2f, 2.2f, 2.4f);
            }
            // upper-storey brick pilasters (kept clear of the arched windows)
            for (int i = 0; i < 4; i++)
                Box(r, "Pilaster" + i, new Vector3(x0 + 0.4f + i * (W - 0.8f) / 3f, (wallTop + StoreyH + 0.5f) * 0.5f, zf + 0.12f), new Vector3(0.4f, wallTop - StoreyH - 0.5f, 0.16f), _brickAlt);

            // doorway: off-white frame, deep green arched fanlight, stone step, open dark-glass leaves
            Box(r, "DoorFrameL", new Vector3(-doorW * 0.5f, doorH * 0.5f, zf + 0.1f), new Vector3(0.16f, doorH, 0.3f), _trim);
            Box(r, "DoorFrameR", new Vector3(doorW * 0.5f, doorH * 0.5f, zf + 0.1f), new Vector3(0.16f, doorH, 0.3f), _trim);
            Box(r, "DoorFrameT", new Vector3(0f, doorH, zf + 0.1f), new Vector3(doorW + 0.16f, 0.16f, 0.3f), _trim);
            Arch(r, "DoorFanlight", new Vector3(0f, doorH + 0.28f, zf + 0.18f), new Vector3(2.0f, 0.72f, 0.08f), accent);
            Box(r, "DoorStep", new Vector3(0f, 0.04f, zf + 0.6f), new Vector3(doorW + 0.6f, 0.08f, 1.0f), _stone);
            Box(r, "Door_OpenLeafL", new Vector3(-doorW * 0.5f - 0.05f, doorH * 0.5f, zf + 0.7f), new Vector3(0.06f, doorH, 1.3f), _glass, false);
            Box(r, "Door_OpenLeafR", new Vector3(doorW * 0.5f + 0.05f, doorH * 0.5f, zf + 0.7f), new Vector3(0.06f, doorH, 1.3f), _glass, false);

            // clean curved canvas awning: cream / deep green / cream (3 curved sections, no 14-strip cycle)
            float aw = W - 0.3f;
            float awY = StoreyH + 0.02f;
            float awDrop = 0.62f;
            Curved(r, "Awning_L", new Vector3(-aw * 0.33f, awY, zf + 0.16f), aw * 0.333f, 1.9f, awDrop, _cream, 0.06f);
            Curved(r, "Awning_C", new Vector3(0f, awY, zf + 0.16f), aw * 0.334f, 1.9f, awDrop, accent, 0.06f);
            Curved(r, "Awning_R", new Vector3(aw * 0.33f, awY, zf + 0.16f), aw * 0.333f, 1.9f, awDrop, _cream, 0.06f);
            for (int s = -1; s <= 1; s += 2)
                Cyl(r, "AwningPost" + s, new Vector3(s * (x1 - 0.5f), (awY - awDrop) * 0.5f, zf + 1.95f), 0.1f, awY - awDrop, _brass);

            // ONE clean fascia sign board (deep green plate, off-white trim, warm cream lettering)
            Box(r, "FasciaTrim", new Vector3(0f, StoreyH + 0.9f, zf + 0.1f), new Vector3(9.1f, 1.06f, 0.1f), _trim);
            Box(r, "FasciaBoard", new Vector3(0f, StoreyH + 0.9f, zf + 0.14f), new Vector3(8.8f, 0.86f, 0.12f), accent);
            Label(r, "FasciaText", "PACK & CARD EMPORIUM", new Vector3(0f, StoreyH + 0.9f, zf + 0.24f), 0f, 0.5f, new Color(0.96f, 0.92f, 0.82f));

            // roofline: charcoal-brown slab, brick parapet, off-white cornice, stepped gable, domed turret
            RoofAndParapet(x0, x1, zb, zf, wallTop, _roofBrown, _brick, _trim);
            Box(r, "Gable_Step1", new Vector3(0f, wallTop + 1.95f, zf - 0.1f), new Vector3(8f, 1.5f, 0.4f), _brick);
            Box(r, "Gable_Step2", new Vector3(0f, wallTop + 3.0f, zf - 0.1f), new Vector3(5f, 0.9f, 0.4f), _brick);
            Box(r, "Gable_Step3", new Vector3(0f, wallTop + 3.7f, zf - 0.1f), new Vector3(2.4f, 0.6f, 0.4f), _trim);
            Box(r, "Gable_Cap", new Vector3(0f, wallTop + 4.1f, zf - 0.1f), new Vector3(2.9f, 0.16f, 0.6f), _trim);
            float tx = x1 - 1.3f, tzp = zf - 1.3f;
            Cyl(r, "Turret", new Vector3(tx, wallTop + 2.2f, tzp), 2.4f, 2.0f, _brick);
            Cyl(r, "TurretRing", new Vector3(tx, wallTop + 3.25f, tzp), 2.8f, 0.2f, _trim);
            Taper(r, "TurretRoof", new Vector3(tx, wallTop + 4.25f, tzp), new Vector3(2.9f, 1.8f, 2.9f), accent, 0.16f, 24);
            Cyl(r, "TurretFinial", new Vector3(tx, wallTop + 5.55f, tzp), 0.08f, 0.8f, _brass);
            Sph(r, "TurretBall", new Vector3(tx, wallTop + 6.0f, tzp), new Vector3(0.22f, 0.22f, 0.22f), _brass);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f * Mathf.Deg2Rad;
                Box(r, "TurretWin" + i, new Vector3(tx + Mathf.Sin(a) * 1.19f, wallTop + 2.3f, tzp + Mathf.Cos(a) * 1.19f), new Vector3(0.42f, 0.8f, 0.08f), _warm, false, Quaternion.Euler(0f, i * 90f, 0f));
            }
            // ONE simple rooftop unit (no rotating card sign, no neon tubes)
            Box(r, "RoofUnit", new Vector3(-1.5f, wallTop + 0.8f, zb + 3f), new Vector3(1.6f, 0.9f, 1.2f), _metal);
            Box(r, "RoofUnitCap", new Vector3(-1.5f, wallTop + 1.28f, zb + 3f), new Vector3(1.8f, 0.08f, 1.4f), _trim);

            // --- interior
            Wall(r, "Panel_Back", x0 + 0.16f, zb + 0.17f, x1 - 0.16f, zb + 0.17f, Slab, StoreyH, 0.04f, _walnut, false);
            Wall(r, "Panel_Left", x0 + 0.17f, zb + 0.2f, x0 + 0.17f, zf - 0.2f, Slab, StoreyH, 0.04f, _walnut, false);
            Wall(r, "Panel_Right", x1 - 0.17f, zb + 0.2f, x1 - 0.17f, zf - 0.2f, Slab, StoreyH, 0.04f, _walnut, false);
            Box(r, "Wainscot_Cap", new Vector3(0f, 1.2f, zb + 0.2f), new Vector3(W - 0.4f, 0.06f, 0.08f), _trim);

            // mezzanine collectors loft over the back 5.8m (smooth brass columns + clean rail)
            float mz0 = zb + 0.15f, mz1 = zb + 6.2f;
            Box(r, "Mezz_Slab", new Vector3(0f, L2 - 0.15f, (mz0 + mz1) * 0.5f), new Vector3(W - 0.3f, 0.3f, mz1 - mz0), _walnut, true);
            Box(r, "Mezz_Floor", new Vector3(0f, L2 + 0.005f, (mz0 + mz1) * 0.5f), new Vector3(W - 0.4f, 0.02f, mz1 - mz0 - 0.1f), _parquet);
            for (int i = 0; i < 4; i++)
                Cyl(r, "Mezz_Col" + i, new Vector3(-W * 0.5f + 2.5f + i * (W - 5f) / 3f, Slab + (L2 - Slab - 0.3f) * 0.5f, mz1 - 0.2f), 0.26f, L2 - Slab - 0.3f, _brass, null, true);
            float railX0 = x0 + 2.0f;
            for (int i = 0; i <= 6; i++)
                Cyl(r, "Baluster" + i, new Vector3(railX0 + i * ((x1 - 0.2f - railX0) / 6f), L2 + 0.5f, mz1 - 0.08f), 0.05f, 1.0f, _brass);
            Box(r, "Mezz_RailTop", new Vector3((railX0 + x1 - 0.2f) * 0.5f, L2 + 1.0f, mz1 - 0.08f), new Vector3(x1 - 0.2f - railX0, 0.07f, 0.12f), _walnut, true);
            InvisibleCollider(r, "Mezz_RailTopCollider", new Vector3((railX0 + x1 - 0.2f) * 0.5f, L2 + 0.5f, mz1 - 0.08f), new Vector3(x1 - 0.2f - railX0, 1.0f, 0.08f));
            Box(r, "Mezz_StairRail", new Vector3(x0 + 2.0f, L2 + 0.5f, mz1 - 0.3f), new Vector3(0.06f, 1.0f, 0.5f), _brass);
            Stair(r, "Stair", x0 + 1.15f, mz1 + 0.15f + 17 * 0.32f, -0.32f, 1.6f, 18, 0.2f, _walnutLight);
            Box(r, "StairRail", new Vector3(x0 + 2.0f, 2.0f, mz1 + 0.15f + 8.5f * 0.32f), new Vector3(0.05f, 0.9f, 5.4f), _brass, false, Quaternion.Euler(-Mathf.Atan2(L2 - 0.6f, 5.4f) * Mathf.Rad2Deg * 0.0f, 0f, 0f));

            // loft dressing: 3 clean walnut shelf cabinets with ONE row of 5 muted books each
            for (int i = 0; i < 3; i++)
            {
                float sx = -1.5f + i * 3.1f;
                BoxG(r, "LoftShelf" + i, sx, L2, zb + 0.5f, new Vector3(2.8f, 2.4f, 0.4f), _walnutLight, true);
                for (int b = 0; b < 5; b++)
                {
                    Material bm = (b % 3 == 0) ? accent : (b % 3 == 1 ? _cream : _brass);
                    Box(r, "LoftBook" + i + "_" + b, new Vector3(sx - 1.0f + b * 0.36f, L2 + 1.3f, zb + 0.71f), new Vector3(0.22f, 0.38f, 0.06f), bm);
                }
            }
            Box(r, "LoftRug", new Vector3(1.8f, L2 + 0.02f, zb + 3.6f), new Vector3(5.0f, 0.02f, 2.6f), _felt);
            for (int i = 0; i < 2; i++)
            {
                GameObject cs = Group(r, "LoftCase" + i, new Vector3(0.6f + i * 3.4f, L2, zb + 3.6f));
                BoxG(cs.transform, "Base", 0f, 0f, 0f, new Vector3(1.8f, 0.8f, 0.9f), _walnut, true);
                Box(cs.transform, "GlassTop", new Vector3(0f, 1.05f, 0f), new Vector3(1.76f, 0.5f, 0.86f), _glass);
                Box(cs.transform, "Card", new Vector3(0f, 0.84f, 0f), new Vector3(0.5f, 0.02f, 0.7f), i == 0 ? accent : _brass);
                Box(cs.transform, "Trim", new Vector3(0f, 0.82f, 0.46f), new Vector3(1.8f, 0.04f, 0.03f), _brass);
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
            Sph(r, "LoftLampShade", new Vector3(-5.5f, L2 + 1.7f, zb + 5.2f), new Vector3(0.5f, 0.42f, 0.5f), _warm);
            Light(r, "LoftLight", new Vector3(0f, L2 + 2.3f, zb + 3.5f), new Color(1f, 0.82f, 0.58f), 2.2f, 8f);
            Label(r, "LoftSign", "COLLECTORS LOFT", new Vector3(2.0f, L2 + 2.7f, mz1 - 0.2f), 0f, 0.3f, new Color(0.96f, 0.9f, 0.78f));

            // vault door: smooth round steel door in an off-white frame under the mezzanine (back-right wall)
            float vx = x1 - 3.0f;
            Box(r, "Vault_Frame", new Vector3(vx, 1.55f, zb + 0.22f), new Vector3(2.8f, 2.8f, 0.14f), _trim);
            Cyl(r, "Vault_Door", new Vector3(vx, 1.55f, zb + 0.35f), 2.3f, 0.2f, _metalLight, Quaternion.Euler(90f, 0f, 0f));
            Cyl(r, "Vault_Ring", new Vector3(vx, 1.55f, zb + 0.46f), 1.7f, 0.06f, _metal, Quaternion.Euler(90f, 0f, 0f));
            Cyl(r, "Vault_Hub", new Vector3(vx, 1.55f, zb + 0.55f), 0.5f, 0.12f, _brass, Quaternion.Euler(90f, 0f, 0f));
            for (int i = 0; i < 3; i++)
                Box(r, "Vault_Spoke" + i, new Vector3(vx, 1.55f, zb + 0.64f), new Vector3(1.0f, 0.07f, 0.07f), _brass, false, Quaternion.Euler(0f, 0f, i * 60f));
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f * Mathf.Deg2Rad;
                Cyl(r, "Vault_Bolt" + i, new Vector3(vx + Mathf.Cos(a) * 1.05f, 1.55f + Mathf.Sin(a) * 1.05f, zb + 0.5f), 0.12f, 0.1f, _brass, Quaternion.Euler(90f, 0f, 0f));
            }
            Box(r, "Vault_HingeA", new Vector3(vx - 1.2f, 2.3f, zb + 0.5f), new Vector3(0.18f, 0.5f, 0.2f), _metal);
            Box(r, "Vault_HingeB", new Vector3(vx - 1.2f, 0.8f, zb + 0.5f), new Vector3(0.18f, 0.5f, 0.2f), _metal);
            Box(r, "Vault_Sign", new Vector3(vx, 3.1f, zb + 0.22f), new Vector3(2.2f, 0.3f, 0.06f), accent);
            Label(r, "Vault_Label", "VAULT - GRADED SLABS", new Vector3(vx, 3.1f, zb + 0.27f), 0f, 0.2f, new Color(0.96f, 0.92f, 0.82f));
            for (int i = 0; i < 2; i++)
            {
                float sx2 = vx - 0.6f + i * 1.2f;
                Cyl(r, "Stanchion" + i, new Vector3(sx2, Slab + 0.45f, zb + 1.9f), 0.07f, 0.9f, _brass);
                Cyl(r, "StanchionBase" + i, new Vector3(sx2, Slab + 0.02f, zb + 1.9f), 0.3f, 0.04f, _brass);
                if (i < 1) Box(r, "Rope" + i, new Vector3(sx2 + 0.6f, Slab + 0.8f, zb + 1.9f), new Vector3(1.2f, 0.04f, 0.04f), accent);
            }

            // tournament room: glass-walled bay behind the mezzanine, two clean felt tables
            float rx0 = x0 + 2.6f, rx1 = rx0 + 6.6f, rz0 = mz1 + 0.8f, rz1 = rz0 + 5.0f;
            Wall(r, "TourneyWall_Back", rx0, rz0, rx1, rz0, Slab, StoreyH, 0.12f, _walnut);
            Wall(r, "TourneyWall_Right_A", rx1, rz0, rx1, rz0 + 1.6f, Slab, StoreyH, 0.12f, _walnut);
            Wall(r, "TourneyWall_Right_B", rx1, rz0 + 3.2f, rx1, rz1, Slab, StoreyH, 0.12f, _walnut);
            Box(r, "TourneyDoorHeader", new Vector3(rx1, 3.0f, rz0 + 2.4f), new Vector3(0.14f, 0.6f, 1.6f), _walnut);
            Wall(r, "TourneyWall_Front_Glass", rx0, rz1, rx1, rz1, Slab, StoreyH - 0.2f, 0.06f, _glass);
            Wall(r, "TourneyWall_Left", rx0, rz0, rx0, rz1, Slab, StoreyH, 0.12f, _walnut, false);
            Box(r, "TourneyCeiling", new Vector3((rx0 + rx1) * 0.5f, StoreyH - 0.1f, (rz0 + rz1) * 0.5f), new Vector3(rx1 - rx0, 0.12f, rz1 - rz0), _walnut);
            Label(r, "TourneySign", "TOURNAMENT ROOM", new Vector3(rx1 + 0.12f, 3.1f, rz0 + 2.4f), 90f, 0.2f, new Color(0.96f, 0.9f, 0.78f));
            for (int t = 0; t < 2; t++)
            {
                float tx2 = rx0 + 1.9f + t * 2.9f;
                float tz2 = (rz0 + rz1) * 0.5f;
                GameObject tb = Group(r, "TourneyTable" + t, new Vector3(tx2, Slab, tz2));
                BoxG(tb.transform, "Pedestal", 0f, 0f, 0f, new Vector3(0.24f, 0.72f, 0.24f), _walnut, true);
                BoxG(tb.transform, "Base", 0f, 0f, 0f, new Vector3(0.9f, 0.06f, 0.9f), _walnut);
                Box(tb.transform, "Top", new Vector3(0f, 0.76f, 0f), new Vector3(1.4f, 0.08f, 1.9f), _walnut, true);
                Box(tb.transform, "Felt", new Vector3(0f, 0.81f, 0f), new Vector3(1.3f, 0.02f, 1.8f), _felt);
                for (int c = 0; c < 3; c++)
                    Box(tb.transform, "TCard" + c, new Vector3(-0.3f + c * 0.3f, 0.83f, -0.3f + c * 0.25f), new Vector3(0.14f, 0.01f, 0.2f), c == 0 ? _trim : (c == 1 ? _brass : accent), false, Quaternion.Euler(0f, c * 31f, 0f));
                for (int s = 0; s < 2; s++)
                    Chair(tb.transform, "Seat" + s, 0f, (s == 0 ? -1.3f : 1.3f), (s == 0 ? 0f : 180f), _leather, 0f);
            }
            Light(r, "TourneyLight", new Vector3((rx0 + rx1) * 0.5f, StoreyH - 0.4f, (rz0 + rz1) * 0.5f), new Color(1f, 0.86f, 0.64f), 1.8f, 7f);
            Cyl(r, "TourneyLamp", new Vector3((rx0 + rx1) * 0.5f, StoreyH - 0.3f, (rz0 + rz1) * 0.5f), 0.5f, 0.08f, _warm);

            // back-wall vitrine under the mezzanine edge (walnut cabinet, glass top, 4 muted cards)
            BoxG(r, "Vitrine", x1 - 6.2f, Slab, zb + 0.55f, new Vector3(3.6f, 0.9f, 0.7f), _walnutLight, true);
            Box(r, "VitrineTop", new Vector3(x1 - 6.2f, Slab + 1.0f, zb + 0.55f), new Vector3(3.7f, 0.06f, 0.78f), _glass);
            for (int c = 0; c < 4; c++)
                Box(r, "VitCard" + c, new Vector3(x1 - 6.85f + c * 0.44f, Slab + 0.93f, zb + 0.55f), new Vector3(0.26f, 0.02f, 0.4f), c == 0 ? accent : (c % 2 == 0 ? _trim : _brass));

            // chandelier in the double-height hall (smooth ring + 8 warm bulb globes) + steady warm lights
            Cyl(r, "ChandelierChain", new Vector3(0f, RoofY - 1.2f, zf - 4.5f), 0.04f, 2.4f, _metal);
            Cyl(r, "ChandelierRing", new Vector3(0f, RoofY - 2.5f, zf - 4.5f), 2.2f, 0.08f, _brass);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                Sph(r, "ChandBulb" + i, new Vector3(Mathf.Cos(a) * 1.05f, RoofY - 2.38f, zf - 4.5f + Mathf.Sin(a) * 1.05f), new Vector3(0.2f, 0.24f, 0.2f), _warm);
            }
            Light(r, "HallLight", new Vector3(0f, RoofY - 2.7f, zf - 4.5f), new Color(1f, 0.84f, 0.6f), 3.0f, 11f);
            Light(r, "HallLightFront", new Vector3(0f, 2.8f, zf - 1.2f), new Color(1f, 0.86f, 0.64f), 2.0f, 9f);
            Box(r, "HallCeilingBeamA", new Vector3(0f, RoofY - 0.15f, zf - 3f), new Vector3(W - 0.4f, 0.3f, 0.3f), _walnut);
            Box(r, "HallCeilingBeamB", new Vector3(0f, RoofY - 0.15f, zf - 7f), new Vector3(W - 0.4f, 0.3f, 0.3f), _walnut);
            Box(r, "HallCeiling", new Vector3(0f, RoofY - 0.02f, cz), new Vector3(W - 0.3f, 0.04f, D - 0.3f), _cream);

            // gameplay hooks: store counter left of door, seal bench right of door (same ids, names, colliders)
            StoreCounter(r, "PackShop_StoreCounter", new Vector3(x0 + 3.2f, Slab, zf - 4.6f), "Pack & Card Counter", "packs", "ashford_pack_shop", _walnutLight, _warm, 90f);
            ProcessBench(r, "PackShop_ProcessBench", new Vector3(x1 - 1.2f, Slab, zf - 4.6f), "Pack Seal & Holo Bench", "packs", accent, _warm, -90f);

            // gate: level-locked doorway
            MakeGate(r, "Gate_Packs", 0f, zf + 0.05f, doorW, doorH, f.level, _metal);
            // steady street light + turret wash (warm, never red / pulsing)
            Light(r, "StreetFrontGlow", new Vector3(0f, 3.2f, zf + 2.5f), new Color(1f, 0.84f, 0.6f), 2.4f, 10f);
            Light(r, "TurretGlow", new Vector3(tx, wallTop + 3f, tzp + 1.5f), new Color(1f, 0.84f, 0.6f), 1.3f, 7f);
            // sidewalk planters flanking the entrance (stone boxes + sage shrubs)
            for (int s = -1; s <= 1; s += 2)
            {
                BoxG(r, "Planter" + s, s * (doorW * 0.5f + 1.2f), 0.04f, zf + 1.4f, new Vector3(0.7f, 0.65f, 0.7f), _stone, true);
                Sph(r, "Shrub" + s, new Vector3(s * (doorW * 0.5f + 1.2f), 1.2f, zf + 1.4f), new Vector3(0.8f, 0.7f, 0.8f), _sage);
            }
            ApplyDetailLod(r);
        }

        // ================================================================== 2. VAPE LOUNGE (accent: slate blue)

        private void BuildVapeLounge(LotFrame f)
        {
            Transform r = BeginBuilding("Grand_VapeLounge", f);
            float W = Mathf.Min(f.w - 1.0f, 13.5f);
            float D = Mathf.Min(f.d - 1.5f, 16.5f);
            float x0 = -W * 0.5f, x1 = W * 0.5f;
            float zb = -f.d * 0.5f + 0.75f, zf = zb + D;
            float cz = (zb + zf) * 0.5f;
            float doorW = 2.8f, doorH = 3.1f;
            Material accent = _slateDeep;

            // --- slab, muted walnut floor, ONE slate-blue entrance mat (no cyan/magenta LED floor grid)
            Box(r, "Slab", new Vector3(0f, Slab * 0.5f, cz), new Vector3(W, Slab, D), _concrete, true);
            Box(r, "FloorWood", new Vector3(0f, Slab + 0.01f, cz), new Vector3(W - 0.4f, 0.02f, D - 0.4f), _walnut);
            Box(r, "EntranceMat", new Vector3(0f, Slab + 0.026f, zf - 1.6f), new Vector3(1.8f, 0.012f, 2.2f), accent);

            // walls: cream walls with stone plinth + slate-blue cantilevered upper storey (2 wall tones)
            float top = RoofY;
            Wall(r, "Wall_Back", x0, zb, x1, zb, 0f, top, WallT, _cream);
            Wall(r, "Wall_Left", x0, zb, x0, zf, 0f, top, WallT, _cream);
            Wall(r, "Wall_Right", x1, zb, x1, zf, 0f, top, WallT, _cream);
            Wall(r, "Front_PierL", x0, zf, x0 + 0.6f, zf, 0f, StoreyH, WallT, _stone);
            Wall(r, "Front_PierR", x1 - 0.6f, zf, x1, zf, 0f, StoreyH, WallT, _stone);
            Wall(r, "Front_PierDoorL", -doorW * 0.5f - 0.3f, zf, -doorW * 0.5f, zf, 0f, StoreyH, WallT, _stone);
            Wall(r, "Front_PierDoorR", doorW * 0.5f, zf, doorW * 0.5f + 0.3f, zf, 0f, StoreyH, WallT, _stone);
            Wall(r, "Front_Lintel", -doorW * 0.5f, zf, doorW * 0.5f, zf, doorH, StoreyH, WallT, _stone);
            for (int s = -1; s <= 1; s += 2)
                Box(r, "SidePlinth" + s, new Vector3(s * (W * 0.5f + 0.04f), 0.4f, cz), new Vector3(0.1f, 0.8f, D), _stone);

            // front ground storey: warm uniform shop panes behind clean off-white mullions (no neon strips)
            float gl0 = x0 + 0.6f, gl1 = -doorW * 0.5f - 0.3f;
            for (int s = -1; s <= 1; s += 2)
            {
                float a = s < 0 ? gl0 : doorW * 0.5f + 0.3f;
                float b = s < 0 ? gl1 : x1 - 0.6f;
                Wall(r, "ShopPane" + s, a, zf + 0.02f, b, zf + 0.02f, 0.2f, StoreyH, 0.06f, _warm);
                int n = 2;
                for (int m = 0; m <= n; m++)
                    Box(r, "Mullion" + s + m, new Vector3(a + (b - a) * m / n, StoreyH * 0.5f + 0.1f, zf + 0.08f), new Vector3(0.12f, StoreyH - 0.2f, 0.16f), _trim);
                Box(r, "ShopHead" + s, new Vector3((a + b) * 0.5f, StoreyH - 0.1f, zf + 0.1f), new Vector3(b - a, 0.14f, 0.2f), _trim);
                Box(r, "ShopSill" + s, new Vector3((a + b) * 0.5f, 0.24f, zf + 0.1f), new Vector3(b - a, 0.14f, 0.2f), _trim);
                Box(r, "ShopBase" + s, new Vector3((a + b) * 0.5f, 0.1f, zf + 0.1f), new Vector3(b - a, 0.2f, 0.16f), _stone);
            }

            // cantilevered upper storey overhangs 1.4 m to the street on two smooth stone pylons
            float oz = zf + 1.4f;
            Box(r, "Cantilever_Soffit", new Vector3(0f, StoreyH + 0.15f, (zb + oz) * 0.5f), new Vector3(W + 0.2f, 0.3f, oz - zb), _cream, true);
            Wall(r, "Upper_Front", x0 - 0.1f, oz, x1 + 0.1f, oz, StoreyH + 0.3f, top, WallT, _slateBlue);
            Box(r, "CantileverEdge", new Vector3(0f, StoreyH + 0.3f, oz + 0.08f), new Vector3(W + 0.3f, 0.12f, 0.16f), _trim);
            // ONE muted accent strip: slate-blue band under the cantilever front edge
            Box(r, "AccentStrip", new Vector3(0f, StoreyH + 0.02f, oz - 0.02f), new Vector3(W + 0.1f, 0.1f, 0.08f), accent);
            WindowFrame(r, _trim, _glass, "Ribbon", 0f, StoreyH + 2.3f, oz + 0.14f, W - 1.4f, 1.9f, false);
            for (int i = 0; i < 4; i++)
                Box(r, "RibbonMullion" + i, new Vector3(x0 + 0.7f + i * (W - 1.4f) / 3f, StoreyH + 2.3f, oz + 0.17f), new Vector3(0.1f, 1.9f, 0.14f), _trim);
            for (int s = -1; s <= 1; s += 2)
                Cyl(r, "Pylon" + s, new Vector3(s * (x1 - 0.7f), StoreyH * 0.5f, oz - 0.3f), 0.34f, StoreyH, _stone, null, true);

            // doorway: off-white frame, slate-blue arched fanlight, stone step
            Box(r, "DoorFrameL", new Vector3(-doorW * 0.5f, doorH * 0.5f, zf + 0.1f), new Vector3(0.16f, doorH, 0.3f), _trim);
            Box(r, "DoorFrameR", new Vector3(doorW * 0.5f, doorH * 0.5f, zf + 0.1f), new Vector3(0.16f, doorH, 0.3f), _trim);
            Box(r, "DoorFrameT", new Vector3(0f, doorH, zf + 0.1f), new Vector3(doorW + 0.16f, 0.16f, 0.3f), _trim);
            Arch(r, "DoorArch", new Vector3(0f, doorH + 0.28f, zf + 0.18f), new Vector3(2.0f, 0.72f, 0.08f), accent);
            Box(r, "DoorStep", new Vector3(0f, 0.04f, zf + 0.6f), new Vector3(doorW + 0.6f, 0.08f, 1.0f), _stone);

            // ONE clean fascia sign board on the cantilever front (slate-blue plate, off-white trim)
            Box(r, "FasciaTrim", new Vector3(0f, StoreyH + 0.86f, oz + 0.17f), new Vector3(8.2f, 1.04f, 0.1f), _trim);
            Box(r, "FasciaPlate", new Vector3(0f, StoreyH + 0.86f, oz + 0.21f), new Vector3(7.8f, 0.84f, 0.1f), accent);
            Label(r, "FasciaText", "CLOUD LOUNGE", new Vector3(0f, StoreyH + 1.0f, oz + 0.3f), 0f, 0.5f, new Color(0.96f, 0.92f, 0.82f));
            Label(r, "FasciaSub", "VAPE  *  HOOKAH  *  LAB", new Vector3(0f, StoreyH + 0.58f, oz + 0.3f), 0f, 0.16f, new Color(0.86f, 0.87f, 0.85f));

            // roofline: charcoal slab, slate-blue parapet, off-white cornice; ONE roof unit + ONE tapered vent stack
            RoofAndParapet(x0, x1, zb, oz, top, _roof, _slateBlue, _trim);
            Box(r, "RoofUnit", new Vector3(x1 - 2.4f, top + 0.8f, zb + 3.0f), new Vector3(2.0f, 1.0f, 1.8f), _metal);
            Box(r, "RoofUnitCap", new Vector3(x1 - 2.4f, top + 1.34f, zb + 3.0f), new Vector3(2.2f, 0.08f, 2.0f), _trim);
            Taper(r, "RoofVent", new Vector3(x0 + 2.4f, top + 1.0f, zb + 3.2f), new Vector3(0.8f, 1.4f, 0.8f), _metalLight, 0.6f, 20);

            // --- interior
            Wall(r, "Skin_Back", x0 + 0.16f, zb + 0.17f, x1 - 0.16f, zb + 0.17f, Slab, StoreyH, 0.05f, _walnut, false);
            Box(r, "Ceiling_G", new Vector3(0f, StoreyH - 0.04f, (zb + oz) * 0.5f), new Vector3(W - 0.3f, 0.08f, oz - zb - 0.3f), _cream);
            for (int i = 0; i < 3; i++)
            {
                Cyl(r, "PendantWire" + i, new Vector3(-2.6f + i * 2.6f, StoreyH - 0.55f, zf - 3.0f), 0.03f, 0.9f, _metal);
                Sph(r, "PendantLamp" + i, new Vector3(-2.6f + i * 2.6f, StoreyH - 1.08f, zf - 3.0f), new Vector3(0.34f, 0.28f, 0.34f), _warm);
            }
            Light(r, "FillFront", new Vector3(-2.4f, 2.8f, zf - 4f), new Color(1f, 0.84f, 0.6f), 2.6f, 9f);
            Light(r, "FillBack", new Vector3(2.6f, 2.8f, zb + 4f), new Color(1f, 0.84f, 0.6f), 2.6f, 9f);

            // flavor wall: walnut cabinet + back board, 3 tiers x 7 smooth bottles (muted glass / brass / sage)
            float fwX0 = x1 - 7.2f, fwX1 = x1 - 0.4f;
            BoxG(r, "FlavorCabinet", (fwX0 + fwX1) * 0.5f, Slab, zb + 0.5f, new Vector3(fwX1 - fwX0, 0.9f, 0.7f), _walnut, true);
            Box(r, "FlavorBack", new Vector3((fwX0 + fwX1) * 0.5f, Slab + 2.35f, zb + 0.22f), new Vector3(fwX1 - fwX0, 2.7f, 0.08f), _walnutLight);
            for (int t = 0; t < 3; t++)
            {
                float sy = Slab + 1.15f + t * 0.6f;
                Box(r, "FlavorShelf" + t, new Vector3((fwX0 + fwX1) * 0.5f, sy, zb + 0.5f), new Vector3(fwX1 - fwX0, 0.06f, 0.34f), _glass);
                for (int b = 0; b < 7; b++)
                {
                    Material bm = (b % 3 == 0) ? _glass : (b % 3 == 1 ? _brass : _sage);
                    float bx = fwX0 + 0.5f + b * ((fwX1 - fwX0 - 1.0f) / 6f);
                    Cyl(r, "Flavor" + t + "_" + b, new Vector3(bx, sy + 0.19f, zb + 0.5f), 0.13f, 0.3f, bm);
                    Cyl(r, "FlavorCap" + t + "_" + b, new Vector3(bx, sy + 0.36f, zb + 0.5f), 0.06f, 0.05f, _brass);
                }
            }
            Box(r, "FlavorLightStrip", new Vector3((fwX0 + fwX1) * 0.5f, Slab + 3.05f, zb + 0.3f), new Vector3(fwX1 - fwX0 - 0.4f, 0.06f, 0.1f), _warm);
            Label(r, "FlavorSign", "FLAVOR WALL", new Vector3((fwX0 + fwX1) * 0.5f, StoreyH - 0.35f, zb + 0.27f), 0f, 0.3f, new Color(0.96f, 0.9f, 0.78f));

            // bar in front of the flavor wall: walnut base, off-white top, ONE slate-blue front band, 5 stools
            float barZ = zb + 2.2f;
            BoxG(r, "Bar_Base", (fwX0 + fwX1) * 0.5f, Slab, barZ, new Vector3(fwX1 - fwX0 - 0.6f, 1.0f, 0.8f), _walnutLight, true);
            Box(r, "Bar_Top", new Vector3((fwX0 + fwX1) * 0.5f, Slab + 1.04f, barZ), new Vector3(fwX1 - fwX0 - 0.4f, 0.08f, 1.0f), _trim);
            Box(r, "Bar_Front", new Vector3((fwX0 + fwX1) * 0.5f, Slab + 0.5f, barZ + 0.41f), new Vector3(fwX1 - fwX0 - 0.8f, 0.86f, 0.04f), accent);
            Box(r, "Bar_FootRail", new Vector3((fwX0 + fwX1) * 0.5f, Slab + 0.28f, barZ + 0.55f), new Vector3(fwX1 - fwX0 - 0.8f, 0.05f, 0.05f), _brass);
            for (int i = 0; i < 5; i++)
                Stool(r, "BarStool" + i, fwX0 + 1.2f + i * 1.15f, barZ + 1.05f, Slab, _velvet);

            // lounge seating pods on the left (muted slate velvet sofas, walnut tables, brass hookahs)
            for (int i = 0; i < 2; i++)
            {
                float pz = zb + 3.8f + i * 3.8f;
                GameObject pod = Group(r, "SeatPod" + i, new Vector3(x0 + 2.3f, Slab, pz));
                BoxG(pod.transform, "SofaBase", 0f, 0f, 0f, new Vector3(1.0f, 0.45f, 2.6f), _velvet, true);
                BoxG(pod.transform, "SofaBack", -0.55f, 0f, 0f, new Vector3(0.22f, 1.0f, 2.6f), _velvet);
                BoxG(pod.transform, "SofaArmA", 0f, 0.4f, -1.3f, new Vector3(1.0f, 0.3f, 0.2f), _velvet);
                BoxG(pod.transform, "SofaArmB", 0f, 0.4f, 1.3f, new Vector3(1.0f, 0.3f, 0.2f), _velvet);
                GameObject tb = Group(r, "LoungeTable" + i, new Vector3(x0 + 3.7f, Slab, pz));
                Cyl(tb.transform, "Stem", new Vector3(0f, 0.2f, 0f), 0.1f, 0.4f, _metalLight, null, true);
                Cyl(tb.transform, "Top", new Vector3(0f, 0.42f, 0f), 0.9f, 0.05f, _walnutLight);
                Cyl(tb.transform, "Foot", new Vector3(0f, 0.02f, 0f), 0.5f, 0.04f, _metalLight);
                Cyl(tb.transform, "Hookah", new Vector3(0.2f, 0.62f, 0f), 0.14f, 0.45f, _brass);
            }

            // back lab (dark-glass partition, back-left): walnut bench, 3 muted flasks, fume cabinet
            float lx0 = x0 + 0.3f, lx1 = x0 + 4.6f, lz0 = zb + 0.3f, lz1 = zb + 4.6f;
            Wall(r, "Lab_GlassFront", lx0 + 1.3f, lz1, lx1, lz1, Slab, StoreyH - 0.2f, 0.06f, _glass);
            Wall(r, "Lab_GlassSide", lx1, lz0, lx1, lz1, Slab, StoreyH - 0.2f, 0.06f, _glass);
            Box(r, "Lab_FrameTop", new Vector3((lx0 + lx1) * 0.5f, StoreyH - 0.2f, lz1), new Vector3(lx1 - lx0, 0.08f, 0.1f), _trim);
            Box(r, "Lab_Floor", new Vector3((lx0 + lx1) * 0.5f, Slab + 0.025f, (lz0 + lz1) * 0.5f), new Vector3(lx1 - lx0, 0.02f, lz1 - lz0), _concreteLight);
            Label(r, "Lab_Sign", "R&D  LAB", new Vector3(lx0 + 2.3f, StoreyH - 0.55f, lz1 + 0.1f), 0f, 0.25f, new Color(0.96f, 0.9f, 0.78f));
            BoxG(r, "Lab_Bench", (lx0 + lx1) * 0.5f + 0.2f, Slab, lz0 + 1.1f, new Vector3(3.0f, 0.92f, 0.8f), _walnutLight, true);
            for (int i = 0; i < 3; i++)
            {
                float fx2 = lx0 + 1.4f + i * 0.7f;
                Cyl(r, "Lab_Flask" + i, new Vector3(fx2, Slab + 0.92f + 0.14f, lz0 + 1.1f), 0.22f, 0.26f, i == 1 ? _brass : _glass);
                Cyl(r, "Lab_Neck" + i, new Vector3(fx2, Slab + 0.92f + 0.38f, lz0 + 1.1f), 0.06f, 0.2f, _glass);
            }
            BoxG(r, "Lab_FumeCab", lx0 + 0.6f, Slab, lz0 + 0.5f, new Vector3(1.0f, 2.2f, 0.7f), _metal, true);
            Box(r, "Lab_FumeGlow", new Vector3(lx0 + 0.6f, Slab + 1.4f, lz0 + 0.88f), new Vector3(0.8f, 0.9f, 0.03f), _warm);
            Light(r, "Lab_Light", new Vector3((lx0 + lx1) * 0.5f, StoreyH - 0.5f, (lz0 + lz1) * 0.5f), new Color(1f, 0.86f, 0.64f), 2.0f, 6f);

            // gameplay hooks (same ids, names, colliders)
            StoreCounter(r, "Vape_StoreCounter", new Vector3(x0 + 5.8f, Slab, zf - 3.6f), "Cloud Lounge Counter", "pods", "ashford_vape_kiosk", _walnutLight, _warm, 90f);
            ProcessBench(r, "Vape_ProcessBench", new Vector3(x1 - 1.2f, Slab, zf - 3.6f), "Vape Pod Fill Bench", "pods", accent, _warm, -90f);

            // VIP loft: upper floor over the whole footprint, stair along right wall
            Box(r, "Loft_Slab", new Vector3(0f, L2 - 0.15f, (zb + zf) * 0.5f - 1.0f), new Vector3(W - 0.3f, 0.3f, D - 2.4f), _walnut, true);
            Box(r, "Loft_Floor", new Vector3(0f, L2 + 0.005f, (zb + zf) * 0.5f - 1.0f), new Vector3(W - 0.4f, 0.02f, D - 2.5f), _parquet);
            float sz0 = zf - 0.9f;
            Stair(r, "VipStair", x1 - 1.1f, sz0, -0.32f, 1.5f, 18, 0.2f, _walnutLight);
            // loft void rail above the double-height front (smooth posts, ONE slate-blue accent rail)
            for (int i = 0; i <= 6; i++)
                Cyl(r, "LoftBaluster" + i, new Vector3(x0 + 0.6f + i * ((x1 - 2.4f - (x0 + 0.6f)) / 6f), L2 + 0.5f, zf - 3.3f), 0.05f, 1.0f, _metalLight);
            Box(r, "LoftRail", new Vector3((x0 + 0.6f + x1 - 2.4f) * 0.5f, L2 + 1.0f, zf - 3.3f), new Vector3(x1 - 2.4f - (x0 + 0.6f), 0.06f, 0.1f), accent, true);
            InvisibleCollider(r, "LoftRailCollider", new Vector3((x0 + 0.6f + x1 - 2.4f) * 0.5f, L2 + 0.5f, zf - 3.3f), new Vector3(x1 - 2.4f - (x0 + 0.6f), 1.0f, 0.06f));
            for (int i = 0; i < 3; i++)
            {
                GameObject bo = Group(r, "VipBooth" + i, new Vector3(x0 + 2.4f + i * 3.4f, L2, zb + 1.6f));
                BoxG(bo.transform, "Seat", 0f, 0f, 0f, new Vector3(2.4f, 0.5f, 1.0f), _velvet, true);
                BoxG(bo.transform, "Back", 0f, 0.4f, -0.5f, new Vector3(2.4f, 1.1f, 0.2f), _velvet);
                BoxG(r, "VipTable" + i, x0 + 2.4f + i * 3.4f, L2, zb + 2.9f, new Vector3(1.4f, 0.55f, 0.8f), _walnut, true);
                Box(r, "VipTableTop" + i, new Vector3(x0 + 2.4f + i * 3.4f, L2 + 0.57f, zb + 2.9f), new Vector3(1.5f, 0.05f, 0.9f), accent);
            }
            Light(r, "LoftLight", new Vector3(0f, L2 + 2.4f, zb + 4f), new Color(1f, 0.84f, 0.6f), 2.8f, 9f);
            Box(r, "LoftCeiling", new Vector3(0f, RoofY - 0.05f, cz), new Vector3(W - 0.3f, 0.08f, D - 0.3f), _cream);
            Label(r, "VipSign", "VIP CLOUD DECK", new Vector3(0f, L2 + 2.6f, zb + 0.25f), 0f, 0.3f, new Color(0.96f, 0.9f, 0.78f));

            MakeGate(r, "Gate_Vapes", 0f, zf + 0.05f, doorW, doorH, f.level, _metal);
            Light(r, "StreetFrontGlow", new Vector3(0f, 3.0f, zf + 2.6f), new Color(1f, 0.84f, 0.6f), 2.4f, 10f);
            ApplyDetailLod(r);
        }

        // ================================================================== 3. CHOP SHOP (accent: muted coral)

        private void Car(Transform p, string n, Vector3 pos, float yaw, Material body, bool stripped, float tilt, bool noWheelFL)
        {
            // length along local X (4.3m), width Z (1.8m); pos is ground contact point (bottom of wheels)
            GameObject c = Group(p, n, pos, yaw);
            Transform t = c.transform;
            float wr = 0.33f;
            if (tilt != 0f) c.transform.localRotation = Quaternion.Euler(0f, yaw, tilt);
            Box(t, "Chassis", new Vector3(0f, wr + 0.28f, 0f), new Vector3(4.3f, 0.30f, 1.7f), body, false);
            Box(t, "Floorpan", new Vector3(0f, wr + 0.14f, 0f), new Vector3(4.1f, 0.06f, 1.5f), _metal);
            if (!stripped)
            {
                Box(t, "Hood", new Vector3(1.45f, wr + 0.55f, 0f), new Vector3(1.4f, 0.14f, 1.7f), body);
                Box(t, "Trunk", new Vector3(-1.6f, wr + 0.55f, 0f), new Vector3(1.0f, 0.14f, 1.7f), body);
                Box(t, "Cabin", new Vector3(-0.1f, wr + 0.95f, 0f), new Vector3(2.0f, 0.7f, 1.55f), body);
                Box(t, "Windshield", new Vector3(0.88f, wr + 0.95f, 0f), new Vector3(0.06f, 0.55f, 1.4f), _glass, false, Quaternion.Euler(0f, 0f, -22f));
                Box(t, "RearGlass", new Vector3(-1.08f, wr + 0.95f, 0f), new Vector3(0.06f, 0.55f, 1.4f), _glass, false, Quaternion.Euler(0f, 0f, 22f));
                Box(t, "SideGlassA", new Vector3(-0.1f, wr + 1.0f, 0.79f), new Vector3(1.7f, 0.4f, 0.04f), _glass);
                Box(t, "SideGlassB", new Vector3(-0.1f, wr + 1.0f, -0.79f), new Vector3(1.7f, 0.4f, 0.04f), _glass);
                Box(t, "Roof", new Vector3(-0.1f, wr + 1.32f, 0f), new Vector3(2.0f, 0.06f, 1.55f), body);
            }
            else
            {
                // half-stripped: bare cage, no hood/doors, engine exposed, seats, roof frame only
                Box(t, "Firewall", new Vector3(0.7f, wr + 0.75f, 0f), new Vector3(0.08f, 0.9f, 1.6f), _paint);
                Box(t, "Engine", new Vector3(1.4f, wr + 0.55f, 0f), new Vector3(1.0f, 0.5f, 0.9f), _metal);
                Box(t, "EngineHead", new Vector3(1.4f, wr + 0.85f, 0f), new Vector3(0.9f, 0.12f, 0.8f), _metalLight);
                for (int i = 0; i < 4; i++) Cyl(t, "Pipe" + i, new Vector3(1.0f + i * 0.2f, wr + 0.95f, 0.2f), 0.06f, 0.3f, _metalLight);
                Box(t, "RoofPillarA", new Vector3(0.7f, wr + 1.2f, 0.78f), new Vector3(0.07f, 1.0f, 0.07f), body);
                Box(t, "RoofPillarB", new Vector3(0.7f, wr + 1.2f, -0.78f), new Vector3(0.07f, 1.0f, 0.07f), body);
                Box(t, "RoofPillarC", new Vector3(-1.2f, wr + 1.2f, 0.78f), new Vector3(0.07f, 1.0f, 0.07f), body);
                Box(t, "RoofPillarD", new Vector3(-1.2f, wr + 1.2f, -0.78f), new Vector3(0.07f, 1.0f, 0.07f), body);
                Box(t, "RoofSkin", new Vector3(-0.25f, wr + 1.7f, 0f), new Vector3(2.0f, 0.05f, 1.6f), body);
                Box(t, "SeatA", new Vector3(-0.3f, wr + 0.5f, 0.4f), new Vector3(0.6f, 0.35f, 0.5f), _leather);
                Box(t, "SeatB", new Vector3(-0.3f, wr + 0.5f, -0.4f), new Vector3(0.6f, 0.35f, 0.5f), _leather);
                Box(t, "Trunk", new Vector3(-1.6f, wr + 0.55f, 0f), new Vector3(1.0f, 0.14f, 1.7f), body);
                Box(t, "Bumper", new Vector3(-2.2f, wr + 0.25f, 0f), new Vector3(0.14f, 0.2f, 1.7f), _metalLight);
            }
            Box(t, "FrontBumper", new Vector3(2.2f, wr + 0.22f, 0f), new Vector3(0.16f, 0.22f, 1.7f), stripped ? _metal : _metalLight);
            for (int i = 0; i < 4; i++)
            {
                if (noWheelFL && i == 0) continue;
                float wx = (i < 2) ? 1.35f : -1.35f;
                float wz = (i % 2 == 0) ? 0.88f : -0.88f;
                Cyl(t, "Wheel" + i, new Vector3(wx, wr, wz), wr * 2f, 0.24f, _tireMat, Quaternion.Euler(90f, 0f, 0f));
                Cyl(t, "Rim" + i, new Vector3(wx, wr, wz + (wz > 0 ? 0.01f : -0.01f)), wr * 1.1f, 0.26f, _metalLight, Quaternion.Euler(90f, 0f, 0f));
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
                Cyl(g.transform, "Hub" + i, new Vector3(0f, 0.13f + i * 0.26f, 0f), 0.30f, 0.27f, _metalLight);
            }
            CapsuleCollider cc = g.AddComponent<CapsuleCollider>();
            cc.radius = 0.36f; cc.height = count * 0.26f; cc.center = new Vector3(0f, count * 0.13f, 0f);
        }

        private void Drum(Transform p, string n, float x, float z, float baseY, Material m)
        {
            GameObject g = Group(p, n, new Vector3(x, baseY, z));
            Cyl(g.transform, "Body", new Vector3(0f, 0.45f, 0f), 0.58f, 0.9f, m);
            Cyl(g.transform, "RingA", new Vector3(0f, 0.25f, 0f), 0.6f, 0.04f, _metal);
            Cyl(g.transform, "RingB", new Vector3(0f, 0.65f, 0f), 0.6f, 0.04f, _metal);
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
            Material accent = _coral;

            Box(r, "Slab", new Vector3(0f, Slab * 0.5f, cz), new Vector3(W, Slab, D), _concrete, true);
            // forecourt apron (sits on lot pad) + clean painted bay lines (no hazard yellow / oil stains)
            Box(r, "Forecourt", new Vector3(0f, 0.045f, zf + 2.2f), new Vector3(W + 3f, 0.03f, 4.4f), _rubber);
            for (int i = 0; i < 2; i++)
            {
                float bx = i == 0 ? bayAx : bayBx;
                Box(r, "BayLineL" + i, new Vector3(bx - 1.2f, Slab + 0.014f, zf - 4.5f), new Vector3(0.08f, 0.01f, 8.5f), _trim);
                Box(r, "BayLineR" + i, new Vector3(bx + 1.2f, Slab + 0.014f, zf - 4.5f), new Vector3(0.08f, 0.01f, 8.5f), _trim);
            }
            Box(r, "BayDivider", new Vector3(0f, Slab + 0.014f, zf - 4.5f), new Vector3(0.12f, 0.01f, 8.5f), _concreteLight);

            // walls: warm brick lower, alternate brick upper band, off-white trim (no corrugated fins)
            float top = RoofY - 0.4f;
            Wall(r, "Wall_Back", x0, zb, x1, zb, 0f, top, WallT, _brickAlt);
            Wall(r, "Wall_Left", x0, zb, x0, zf, 0f, top, WallT, _brick);
            Wall(r, "Wall_Right", x1, zb, x1, zf, 0f, top, WallT, _brick);
            Wall(r, "Front_PierL", x0, zf, bayAx - bayW * 0.5f, zf, 0f, bayH + 0.3f, WallT, _brick);
            Wall(r, "Front_PierM", bayAx + bayW * 0.5f, zf, bayBx - bayW * 0.5f, zf, 0f, bayH + 0.3f, WallT, _brick);
            Wall(r, "Front_PierR", bayBx + bayW * 0.5f, zf, x1, zf, 0f, bayH + 0.3f, WallT, _brick);
            Wall(r, "Front_BeamA", bayAx - bayW * 0.5f, zf, bayAx + bayW * 0.5f, zf, bayH, bayH + 0.3f, WallT, _metal);
            Wall(r, "Front_BeamB", bayBx - bayW * 0.5f, zf, bayBx + bayW * 0.5f, zf, bayH, bayH + 0.3f, WallT, _metal);
            Wall(r, "Front_UpperBrick", x0, zf, x1, zf, bayH + 0.3f, StoreyH + 1.2f, WallT, _brick);
            Wall(r, "Front_Upper", x0, zf, x1, zf, StoreyH + 1.2f, top, WallT, _brickAlt);
            Box(r, "Front_Band", new Vector3(0f, StoreyH + 1.2f, zf + 0.08f), new Vector3(W + 0.1f, 0.16f, 0.16f), _trim);
            for (int s = -1; s <= 1; s += 2)
                Box(r, "SidePlinth" + s, new Vector3(s * (W * 0.5f + 0.04f), 0.4f, cz), new Vector3(0.1f, 0.8f, D), _stone);

            // upper storey office windows (3): off-white frame + dark glass, no grilles, no glow lights
            for (int i = 0; i < 3; i++)
            {
                float ux = -4.4f + i * 4.4f;
                WindowFrame(r, _trim, _glass, "UpWin" + i, ux, StoreyH + 2.35f, zf + 0.16f, 2.2f, 1.5f, false);
                Box(r, "UpSill" + i, new Vector3(ux, StoreyH + 1.52f, zf + 0.2f), new Vector3(2.5f, 0.12f, 0.32f), _stone);
            }
            // roll-up bay doors: smooth drum, clean trim rails, brass number plate, warm bulb, steady flood
            for (int i = 0; i < 2; i++)
            {
                float bx = i == 0 ? bayAx : bayBx;
                Cyl(r, "DoorDrum" + i, new Vector3(bx, bayH - 0.12f, zf + 0.25f), 0.42f, bayW - 0.1f, _metalLight, Quaternion.Euler(0f, 0f, 90f));
                for (int s = 0; s < 2; s++)
                    Box(r, "DoorRail" + i + s, new Vector3(bx + (s == 0 ? -1 : 1) * (bayW * 0.5f + 0.05f), bayH * 0.5f, zf + 0.15f), new Vector3(0.12f, bayH, 0.2f), _trim);
                Box(r, "BayPlate" + i, new Vector3(bx, bayH + 0.7f, zf + 0.2f), new Vector3(0.8f, 0.5f, 0.08f), _brass);
                Label(r, "BayNumText" + i, (i + 1).ToString(), new Vector3(bx, bayH + 0.7f, zf + 0.26f), 0f, 0.4f, new Color(0.16f, 0.17f, 0.18f));
                Sph(r, "BayLamp" + i, new Vector3(bx - bayW * 0.5f - 0.1f, bayH + 0.6f, zf + 0.4f), new Vector3(0.25f, 0.25f, 0.25f), _warm);
                Light(r, "BayFlood" + i, new Vector3(bx, bayH + 0.5f, zf + 1.3f), new Color(1f, 0.82f, 0.6f), 2.2f, 8f);
            }
            // ONE clean fascia sign board (muted coral plate + off-white trim, warm cream lettering)
            Box(r, "SignTrim", new Vector3(0f, StoreyH + 0.62f, zf + 0.17f), new Vector3(6.7f, 1.04f, 0.1f), _trim);
            Box(r, "SignBoard", new Vector3(0f, StoreyH + 0.62f, zf + 0.22f), new Vector3(6.4f, 0.9f, 0.12f), accent);
            Label(r, "SignText", "CHOP SHOP", new Vector3(0f, StoreyH + 0.66f, zf + 0.32f), 0f, 0.6f, new Color(0.96f, 0.92f, 0.82f));
            Label(r, "SignSub", "PARTS * SALVAGE * NO QUESTIONS", new Vector3(0f, StoreyH + 0.26f, zf + 0.32f), 0f, 0.14f, new Color(0.92f, 0.88f, 0.8f));

            // sawtooth roof (3 clean bays), tapered brick chimney, water tower, service crane, ONE roof unit
            Box(r, "RoofSlab", new Vector3(0f, top + 0.15f, cz), new Vector3(W + 0.4f, 0.3f, D + 0.4f), _roof, true);
            Wall(r, "Parapet_F", x0 - 0.2f, zf + 0.15f, x1 + 0.2f, zf + 0.15f, top + 0.3f, top + 1.0f, 0.3f, _brickAlt, false);
            Box(r, "ParapetCap", new Vector3(0f, top + 1.04f, zf + 0.15f), new Vector3(W + 0.8f, 0.1f, 0.42f), _trim);
            for (int i = 0; i < 3; i++)
            {
                float sz = zb + 2.4f + i * ((D - 4.8f) / 2f);
                Box(r, "SawtoothSlope" + i, new Vector3(0f, top + 0.95f, sz), new Vector3(W - 0.8f, 0.12f, 2.6f), _roofBrown, false, Quaternion.Euler(-22f, 0f, 0f));
                Box(r, "SawtoothSky" + i, new Vector3(0f, top + 1.15f, sz + 1.3f), new Vector3(W - 1.2f, 1.0f, 0.08f), _glass);
                Box(r, "SawtoothRiser" + i, new Vector3(0f, top + 0.7f, sz + 1.35f), new Vector3(W - 1.2f, 0.9f, 0.1f), _metal);
            }
            Taper(r, "Chimney", new Vector3(x0 + 1.8f, top + 2.2f, zb + 2.4f), new Vector3(1.1f, 4.0f, 1.1f), _brickAlt, 0.72f, 20);
            Cyl(r, "ChimneyCap", new Vector3(x0 + 1.8f, top + 4.28f, zb + 2.4f), 1.14f, 0.2f, _trim);
            for (int i = 0; i < 4; i++)
                Cyl(r, "TowerLeg" + i, new Vector3(x1 - 2.6f + (i % 2) * 1.4f, top + 2.1f, zb + 3.0f + (i / 2) * 1.4f), 0.14f, 3.6f, _metal);
            Cyl(r, "TowerTank", new Vector3(x1 - 1.9f, top + 4.4f, zb + 3.7f), 2.1f, 1.8f, _roofBrown);
            Taper(r, "TowerCone", new Vector3(x1 - 1.9f, top + 5.4f, zb + 3.7f), new Vector3(2.2f, 0.7f, 2.2f), _metal, 0.2f, 20);
            Cyl(r, "CraneMast", new Vector3(x0 + 3.8f, top + 2.7f, zf - 1.5f), 0.2f, 5.0f, _metal);
            Box(r, "CraneJib", new Vector3(x0 + 5.8f, top + 5.1f, zf - 1.5f), new Vector3(5.0f, 0.2f, 0.2f), accent);
            Cyl(r, "CraneCable", new Vector3(x0 + 7.9f, top + 4.1f, zf - 1.5f), 0.03f, 2.0f, _metal);
            Box(r, "CraneHook", new Vector3(x0 + 7.9f, top + 3.1f, zf - 1.5f), new Vector3(0.25f, 0.3f, 0.25f), accent);
            Box(r, "RoofUnit", new Vector3(x1 - 3.0f, top + 0.85f, zf - 2.4f), new Vector3(1.6f, 1.1f, 1.4f), _metalLight);
            Box(r, "RoofUnitCap", new Vector3(x1 - 3.0f, top + 1.44f, zf - 2.4f), new Vector3(1.8f, 0.08f, 1.6f), _trim);

            // --- interior: charcoal ceiling, 3 steel girders, 2 pairs of warm pendant lamps
            Box(r, "WorkshopCeiling", new Vector3(0f, top - 0.05f, cz), new Vector3(W - 0.3f, 0.1f, D - 0.3f), _roof);
            for (int i = 0; i < 3; i++)
                Box(r, "CeilingGirder" + i, new Vector3(0f, top - 0.3f, zb + 2.5f + i * ((D - 5f) / 2f)), new Vector3(W - 0.4f, 0.36f, 0.28f), _metal);
            for (int i = 0; i < 2; i++)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Cyl(r, "LampWire" + i + s, new Vector3(s * 3.5f, top - 0.9f, zb + 4.2f + i * 5.2f), 0.03f, 1.2f, _metal);
                    Cyl(r, "LampShade" + i + s, new Vector3(s * 3.5f, top - 1.6f, zb + 4.2f + i * 5.2f), 0.7f, 0.24f, _metal);
                    Sph(r, "LampBulb" + i + s, new Vector3(s * 3.5f, top - 1.78f, zb + 4.2f + i * 5.2f), new Vector3(0.28f, 0.24f, 0.28f), _warm);
                }
                Light(r, "WorkLight" + i, new Vector3(0f, top - 1.8f, zb + 4.2f + i * 5.2f), new Color(1f, 0.86f, 0.64f), 2.8f, 10f);
            }
            // 2 tool pegboards (3 tools each) + coral tool chest
            for (int i = 0; i < 2; i++)
            {
                Box(r, "Pegboard" + i, new Vector3(x0 + 0.2f, 1.9f, zb + 5.4f + i * 2.6f), new Vector3(0.06f, 1.4f, 2.2f), _walnutLight);
                for (int t = 0; t < 3; t++)
                    Box(r, "Tool" + i + t, new Vector3(x0 + 0.27f, 1.6f + (t % 2) * 0.45f, zb + 4.7f + i * 2.6f + t * 0.55f), new Vector3(0.06f, 0.08f, 0.42f), _metalLight);
            }
            BoxG(r, "ToolChest", x0 + 0.65f, Slab, zb + 10.3f, new Vector3(0.7f, 1.1f, 1.2f), accent, true);
            Box(r, "ToolChestTop", new Vector3(x0 + 0.65f, Slab + 1.14f, zb + 10.3f), new Vector3(0.74f, 0.06f, 1.24f), _metal);

            // PARTS CAGE: back-left, smooth post frame + two clean rails per side, dark-glass panels, shelves
            float cgx0 = x0 + 0.4f, cgx1 = x0 + 5.0f, cgz0 = zb + 0.4f, cgz1 = zb + 4.8f;
            for (int i = 0; i <= 4; i++)
                Cyl(r, "CagePostF" + i, new Vector3(cgx0 + i * (cgx1 - cgx0) / 4f, Slab + 1.3f, cgz1), 0.08f, 2.6f, _cageMat, null, true);
            for (int i = 0; i <= 3; i++)
                Cyl(r, "CagePostS" + i, new Vector3(cgx1, Slab + 1.3f, cgz0 + i * (cgz1 - cgz0) / 3f), 0.08f, 2.6f, _cageMat, null, true);
            for (int h = 0; h < 2; h++)
            {
                Box(r, "CageRailF" + h, new Vector3((cgx0 + cgx1) * 0.5f, Slab + 0.45f + h * 1.1f, cgz1), new Vector3(cgx1 - cgx0, 0.04f, 0.04f), _cageMat);
                Box(r, "CageRailSide" + h, new Vector3(cgx1, Slab + 0.45f + h * 1.1f, (cgz0 + cgz1) * 0.5f), new Vector3(0.04f, 0.04f, cgz1 - cgz0), _cageMat);
            }
            Box(r, "CageMeshSide", new Vector3(cgx1, Slab + 1.3f, (cgz0 + cgz1) * 0.5f), new Vector3(0.03f, 2.4f, cgz1 - cgz0), _glass, true);
            Box(r, "CageMeshFrontA", new Vector3((cgx0 + cgx0 + 1.4f) * 0.5f, Slab + 1.3f, cgz1), new Vector3(1.4f, 2.4f, 0.03f), _glass, true);
            Box(r, "CageMeshFrontB", new Vector3((cgx0 + 3.0f + cgx1) * 0.5f, Slab + 1.3f, cgz1), new Vector3(cgx1 - cgx0 - 3.0f, 2.4f, 0.03f), _glass, true);
            Box(r, "CageLintel", new Vector3(cgx0 + 2.2f, Slab + 2.55f, cgz1), new Vector3(1.6f, 0.2f, 0.1f), _cageMat);
            Box(r, "CageGateSign", new Vector3(cgx0 + 2.2f, Slab + 2.8f, cgz1 + 0.05f), new Vector3(1.4f, 0.25f, 0.05f), accent);
            Label(r, "CageGateLabel", "PARTS - STAFF ONLY", new Vector3(cgx0 + 2.2f, Slab + 2.8f, cgz1 + 0.09f), 0f, 0.14f, new Color(0.96f, 0.92f, 0.82f));
            Box(r, "CageRoof", new Vector3((cgx0 + cgx1) * 0.5f, Slab + 2.65f, (cgz0 + cgz1) * 0.5f), new Vector3(cgx1 - cgx0, 0.04f, cgz1 - cgz0), _cageMat);
            for (int s = 0; s < 3; s++)
            {
                BoxG(r, "CageShelf" + s, cgx0 + 0.75f + s * 1.5f, Slab, cgz0 + 0.45f, new Vector3(1.3f, 1.8f, 0.5f), _walnut, true);
                for (int h = 0; h < 2; h++)
                {
                    float sy = Slab + 0.6f + h * 0.6f;
                    Box(r, "CageBoard" + s + h, new Vector3(cgx0 + 0.75f + s * 1.5f, sy, cgz0 + 0.45f), new Vector3(1.34f, 0.04f, 0.56f), _metalLight);
                    if (h == 0) Box(r, "EngineBlock" + s, new Vector3(cgx0 + 0.75f + s * 1.5f, sy + 0.26f, cgz0 + 0.45f), new Vector3(0.8f, 0.4f, 0.42f), _paint);
                    else Cyl(r, "SpareRim" + s + h, new Vector3(cgx0 + 0.75f + s * 1.5f, sy + 0.24f, cgz0 + 0.46f), 0.45f, 0.14f, _metalLight, Quaternion.Euler(90f, 0f, 0f));
                }
            }
            Light(r, "CageLight", new Vector3((cgx0 + cgx1) * 0.5f, Slab + 2.4f, (cgz0 + cgz1) * 0.5f), new Color(1f, 0.84f, 0.62f), 1.8f, 6f);

            // 2-post LIFT in bay B with a half-stripped car on it (muted coral posts, same colliders)
            float lz = zf - 4.4f;
            float liftX = bayBx;
            Box(r, "LiftBase", new Vector3(liftX, Slab + 0.04f, lz), new Vector3(3.4f, 0.04f, 3.4f), _metalLight);
            for (int s = -1; s <= 1; s += 2)
            {
                BoxG(r, "LiftPost" + s, liftX + s * 1.7f, Slab, lz, new Vector3(0.28f, 3.0f, 0.4f), accent, true);
                Box(r, "LiftCarriage" + s, new Vector3(liftX + s * 1.7f, Slab + 1.7f, lz), new Vector3(0.4f, 0.4f, 0.5f), _metal);
                for (int a = -1; a <= 1; a += 2)
                    Box(r, "LiftArm" + s + a, new Vector3(liftX + s * 1.0f, Slab + 1.7f, lz + a * 0.75f), new Vector3(1.6f, 0.1f, 0.14f), _metalLight);
            }
            Box(r, "LiftTopBeam", new Vector3(liftX, Slab + 3.08f, lz), new Vector3(3.8f, 0.14f, 0.3f), accent);
            Light(r, "LiftSpot", new Vector3(liftX, Slab + 2.8f, lz + 1.2f), new Color(1f, 0.86f, 0.66f), 2.8f, 7f);
            // car yawed 90 so its length runs along Z (drive-in direction); raised 1.6m, sits on arm pads
            Car(r, "Car_OnLift", new Vector3(liftX, Slab + 1.75f - 0.33f + 0.33f - 0.33f + 0.0f, lz), 90f, _wreckBlue, true, 0f, true);
            // grounded exploded parts on the floor by the lift: hood, doors, wheel
            Box(r, "Part_Hood", new Vector3(liftX + 2.9f, Slab + 0.05f, lz + 0.6f), new Vector3(1.4f, 0.1f, 1.7f), _wreckBlue, false, Quaternion.Euler(0f, 25f, 0f));
            Box(r, "Part_DoorA", new Vector3(liftX - 2.9f, Slab + 0.9f, lz - 1.2f), new Vector3(0.1f, 1.0f, 1.1f), _wreckBlue, false, Quaternion.Euler(0f, 0f, 8f));
            Box(r, "Part_DoorB", new Vector3(liftX - 2.8f, Slab + 0.9f, lz + 0.2f), new Vector3(0.1f, 1.0f, 1.1f), _wreckBlue, false, Quaternion.Euler(0f, 0f, -8f));
            Cyl(r, "Part_Wheel", new Vector3(liftX + 2.5f, Slab + 0.13f, lz - 1.6f), 0.66f, 0.26f, _tireMat);

            // bay A: second car being worked on (white shell, hood up) — entry passage stays clear on its left
            Car(r, "Car_Project", new Vector3(-4.6f, Slab, zb + 8.5f), 0f, _wreckWhite, false, 0f, false);
            Box(r, "Car_ProjectHoodUp", new Vector3(-3.0f, Slab + 1.4f, zb + 8.5f), new Vector3(1.2f, 0.08f, 1.5f), _wreckWhite, false, Quaternion.Euler(0f, 0f, 55f));

            // OFFICE mezzanine: back-right over the shop floor, walnut slab, dark-glass wall, desk, sand-blueprint boards
            float ox0 = x1 - 6.0f, oz0 = zb + 0.3f, oz1 = zb + 6.2f;
            Box(r, "Office_Slab", new Vector3((ox0 + x1) * 0.5f, L2 - 0.15f, (oz0 + oz1) * 0.5f), new Vector3(x1 - ox0 - 0.3f, 0.3f, oz1 - oz0), _walnut, true);
            Box(r, "Office_Floor", new Vector3((ox0 + x1) * 0.5f, L2 + 0.005f, (oz0 + oz1) * 0.5f), new Vector3(x1 - ox0 - 0.4f, 0.02f, oz1 - oz0 - 0.1f), _parquet);
            for (int i = 0; i < 2; i++)
                Cyl(r, "Office_Col" + i, new Vector3(ox0 + 0.2f + i * 2.8f, Slab + (L2 - Slab - 0.3f) * 0.5f, oz1 - 0.1f), 0.22f, L2 - Slab - 0.3f, _trim, null, true);
            Wall(r, "Office_GlassF_A", ox0, oz1 - 0.05f, ox0 + 2.2f, oz1 - 0.05f, L2, L2 + 2.4f, 0.06f, _glass);
            Wall(r, "Office_GlassF_B", ox0 + 3.4f, oz1 - 0.05f, x1 - 0.2f, oz1 - 0.05f, L2, L2 + 2.4f, 0.06f, _glass);
            Box(r, "Office_Rail", new Vector3(ox0 + 1.2f, L2 + 1.0f, oz1 - 0.05f), new Vector3(2.4f, 0.06f, 0.08f), accent);
            Box(r, "Office_RoofBeam", new Vector3((ox0 + x1) * 0.5f, L2 + 2.4f, oz1 - 0.05f), new Vector3(x1 - ox0, 0.14f, 0.14f), _metal);
            Box(r, "Office_Ceiling", new Vector3((ox0 + x1) * 0.5f, L2 + 2.6f, (oz0 + oz1) * 0.5f), new Vector3(x1 - ox0 - 0.3f, 0.08f, oz1 - oz0), _cream);
            Label(r, "Office_Sign", "OFFICE", new Vector3(ox0 + 2.8f, L2 + 2.0f, oz1 + 0.02f), 0f, 0.25f, new Color(0.96f, 0.9f, 0.78f));
            BoxG(r, "Desk_Top", x1 - 2.2f, L2 + 0.7f, zb + 3.0f, new Vector3(2.0f, 0.06f, 0.9f), _walnutLight, true);
            BoxG(r, "Desk_PedA", x1 - 3.0f, L2, zb + 3.0f, new Vector3(0.5f, 0.7f, 0.8f), _walnut, true);
            BoxG(r, "Desk_PedB", x1 - 1.4f, L2, zb + 3.0f, new Vector3(0.5f, 0.7f, 0.8f), _walnut, true);
            Chair(r, "Desk_Chair", x1 - 2.2f, zb + 2.2f, 180f, _leather, L2);
            Box(r, "Desk_Laptop", new Vector3(x1 - 2.0f, L2 + 0.8f, zb + 3.0f), new Vector3(0.38f, 0.02f, 0.26f), _metal);
            Box(r, "Desk_Screen", new Vector3(x1 - 2.0f, L2 + 0.95f, zb + 3.13f), new Vector3(0.38f, 0.25f, 0.02f), _warm, false, Quaternion.Euler(-12f, 0f, 0f));
            Cyl(r, "Desk_LampStem", new Vector3(x1 - 2.7f, L2 + 0.95f, zb + 3.0f), 0.03f, 0.5f, _metal);
            Sph(r, "Desk_LampHead", new Vector3(x1 - 2.7f, L2 + 1.22f, zb + 3.0f), new Vector3(0.22f, 0.18f, 0.22f), _warm);
            Box(r, "Blueprint_Table", new Vector3(x1 - 2.2f, L2 + 0.82f, zb + 3.45f), new Vector3(1.0f, 0.01f, 0.4f), _sand);
            for (int i = 0; i < 2; i++)
                Cyl(r, "BlueprintRoll" + i, new Vector3(x1 - 3.1f + i * 0.16f, L2 + 0.88f, zb + 2.7f), 0.1f, 0.6f, _sand, Quaternion.Euler(0f, 0f, 90f));
            for (int i = 0; i < 3; i++)
            {
                float bpx = ox0 + 1.0f + i * 1.6f;
                Box(r, "BPFrame" + i, new Vector3(bpx, L2 + 1.5f, zb + 0.2f), new Vector3(1.1f, 0.85f, 0.03f), _walnut);
                Box(r, "WallBlueprint" + i, new Vector3(bpx, L2 + 1.5f, zb + 0.23f), new Vector3(1.0f, 0.75f, 0.03f), _sand);
            }
            BoxG(r, "FilingCabinet", ox0 + 0.45f, L2, zb + 1.2f, new Vector3(0.6f, 1.4f, 0.55f), _metalLight, true);
            for (int i = 0; i < 2; i++) Box(r, "Drawer" + i, new Vector3(ox0 + 0.45f, L2 + 0.45f + i * 0.55f, zb + 1.49f), new Vector3(0.5f, 0.4f, 0.03f), _metal);
            Light(r, "OfficeLight", new Vector3((ox0 + x1) * 0.5f, L2 + 2.3f, zb + 3.2f), new Color(1f, 0.86f, 0.66f), 1.9f, 6f);
            Stair(r, "OfficeStair", ox0 - 0.9f, oz1 + 6.0f + 0.0f, -0.32f, 1.5f, 18, 0.2f, _walnutLight);
            Box(r, "OfficeStairRail", new Vector3(ox0 - 0.1f, 2.1f, oz1 + 3.2f), new Vector3(0.06f, 0.9f, 5.7f), accent);

            // counter + process bench (same ids, names, colliders) + muted gas tanks, drums, tire stacks
            StoreCounter(r, "Chop_StoreCounter", new Vector3(x0 + 1.0f, Slab, zf - 3.6f), "Chop Shop Parts Fence", "parts", "ashford_chop_shop", accent, _warm, 90f);
            ProcessBench(r, "Chop_ProcessBench", new Vector3(x1 - 1.0f, Slab, zf - 8.0f), "Torch & Strip Bench", "parts", _metal, _warm, -90f);
            Cyl(r, "GasTankA", new Vector3(x1 - 1.0f, Slab + 0.6f, zf - 9.3f), 0.28f, 1.2f, _paint);
            Cyl(r, "GasTankB", new Vector3(x1 - 1.0f, Slab + 0.6f, zf - 9.7f), 0.28f, 1.2f, _metal);
            Drum(r, "DrumIn0", x0 + 0.7f, zb + 5.3f + 0f, Slab, _wreckBlue);
            TireStack(r, "TireStackIn0", x0 + 1.5f, zb + 6.8f, 4, Slab);
            TireStack(r, "TireStackIn1", x0 + 0.7f, zb + 6.9f, 3, Slab);

            // --- forecourt: 3 muted wrecks, 2 tire stacks, 2 drums, static OPEN board, steady warm flood
            Car(r, "Wreck_Green", new Vector3(-5.0f, 0.06f, zf + 2.5f), 15f, _wreckGreen, false, 0f, true);
            Car(r, "Wreck_Beige", new Vector3(5.2f, 0.06f, zf + 3.0f), -12f, _wreckBeige, false, 0f, false);
            Car(r, "Wreck_Rust", new Vector3(0.2f, 0.06f, zf + 4.8f), 80f, _paint, true, 0f, false);
            TireStack(r, "TireStackA", x0 + 0.5f, zf + 1.2f, 5, 0.06f);
            TireStack(r, "TireStackC", x1 - 0.5f, zf + 1.2f, 5, 0.06f);
            Drum(r, "DrumA", x1 - 1.6f, zf + 1.2f, 0.06f, _paint);
            Drum(r, "DrumB", x1 - 2.2f, zf + 1.0f, 0.06f, _wreckBlue);
            Box(r, "OpenSignBack", new Vector3(x1 + 0.25f, 2.6f, zf + 0.35f), new Vector3(1.4f, 0.6f, 0.1f), _metal);
            Box(r, "OpenSignFace", new Vector3(x1 + 0.25f, 2.6f, zf + 0.42f), new Vector3(1.2f, 0.44f, 0.04f), accent);
            Label(r, "OpenSignText", "OPEN", new Vector3(x1 + 0.25f, 2.6f, zf + 0.46f), 0f, 0.3f, new Color(0.96f, 0.92f, 0.82f));
            Light(r, "ForecourtFlood", new Vector3(0f, 5.0f, zf + 4.0f), new Color(1f, 0.86f, 0.66f), 3.0f, 14f);
            MakeGate(r, "Gate_Chop", bayAx, zf + 0.05f, bayW, bayH, f.level, _metalLight);
            ApplyDetailLod(r);
        }
    }
}
