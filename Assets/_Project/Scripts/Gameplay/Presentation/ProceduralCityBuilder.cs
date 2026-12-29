using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// 3D Runtime Procedural City Builder driven by Worley F1 cellular noise (F1CityGenerator).
    /// Constructs different-sized cities scaled by city tier (unlockLevel 1..8: Small Outpost ->
    /// Mid-Size Coastal Port -> Large Regional Hub -> Industrial Basin -> Towering Metropolis Skyline)
    /// at a clean world offset (0, 0, 400) so authored City_Ashford / City_B geometry is untouched.
    ///
    /// Triggered automatically when travelling via [M] Map to any procedural city (Millport,
    /// St. Jude Parish, Timberline, Cedar Crest, Caldera City, New York), OR press [F7] anytime
    /// during play to preview and walk through any F1-generated city size live!
    /// </summary>
    public sealed class ProceduralCityBuilder : MonoBehaviour
    {
        private static readonly Vector3 ProceduralOrigin = new Vector3(0f, 0f, 400f);

        private static readonly string[] PreviewCityIds =
        {
            "millport",
            "st_jude",
            "timberline",
            "cedar_crest",
            "caldera",
            "new_york"
        };

        private static readonly int[] PreviewCityTiers = { 3, 4, 5, 6, 7, 8 };

        public static ProceduralCityBuilder Instance { get; private set; }

        public bool IsInProceduralCity { get { return _cityRoot != null; } }
        public string ActiveCityId { get { return _activeCityId; } }
        public GeneratedCityLayout ActiveLayout { get { return _activeLayout; } }

        private GameObject _cityRoot;
        private string _activeCityId = "";
        private GeneratedCityLayout _activeLayout;
        private Vector3 _savedReturnPos;
        private bool _hasSavedReturnPos;
        private int _previewIndex = -1;

        private readonly List<Material> _ownedMaterials = new List<Material>();
        private string _hudInfo = "";
        private float _hudTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInActiveScene();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureInActiveScene();
        }

        private static void EnsureInActiveScene()
        {
            string name = SceneManager.GetActiveScene().name ?? "";
            if (!name.StartsWith("City_", StringComparison.OrdinalIgnoreCase)) return;
            if (Instance != null) return;
            GameObject go = new GameObject("ProceduralCityBuilder");
            go.AddComponent<ProceduralCityBuilder>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            ClearProceduralCity(false);
        }

        private void Update()
        {
            if (_hudTimer > 0f)
            {
                _hudTimer -= Time.unscaledDeltaTime;
                if (_hudTimer <= 0f) _hudInfo = "";
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F7))
            {
                _previewIndex++;
                if (_previewIndex >= PreviewCityIds.Length)
                {
                    _previewIndex = -1;
                    ClearProceduralCity(true);
                    ShowHud("Returned to Authored City", 3.0f);
                }
                else
                {
                    string cid = PreviewCityIds[_previewIndex];
                    int tier = PreviewCityTiers[_previewIndex];
                    BuildAndTeleport(cid, tier);
                }
            }
#endif
        }

        // ------------------------------------------------------------------ Public Build & Teleport

        public void BuildAndTeleport(string cityId, int unlockLevel)
        {
            Transform player = FindPlayerRoot();
            if (!_hasSavedReturnPos && player != null && !IsInProceduralCity)
            {
                _savedReturnPos = player.position;
                _hasSavedReturnPos = true;
            }

            ClearProceduralCity(false);

            GeneratedCityLayout layout = F1CityGenerator.Generate(cityId, unlockLevel);
            _activeLayout = layout;
            _activeCityId = layout.cityId;

            _cityRoot = new GameObject("ProceduralCity_" + layout.cityId);
            _cityRoot.transform.SetParent(transform, false);
            _cityRoot.transform.position = ProceduralOrigin;

            BuildGeometry(layout, _cityRoot.transform);

            if (player != null)
            {
                TeleportPlayer(player, ProceduralOrigin + new Vector3(layout.spawnX, 1.15f, layout.spawnZ));
            }

            string msg = "F1 PROCEDURAL CITY · " + layout.cityId.ToUpperInvariant()
                + " (" + layout.sizeSpec.sizeLabel + " · Tier " + layout.unlockLevel + " · "
                + layout.buildings.Count.ToString(CultureInfo.InvariantCulture) + " buildings · Max "
                + layout.sizeSpec.maxStories + " floors)   [F7] Next Size / Return";
            ShowHud(msg, 6.0f);
        }

        public void ClearProceduralCity(bool returnPlayer)
        {
            if (returnPlayer && _hasSavedReturnPos)
            {
                Transform player = FindPlayerRoot();
                if (player != null) TeleportPlayer(player, _savedReturnPos);
                _hasSavedReturnPos = false;
            }
            if (_cityRoot != null)
            {
                Destroy(_cityRoot);
                _cityRoot = null;
            }
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
            _activeCityId = "";
            _activeLayout = null;
        }

        // ------------------------------------------------------------------ 3D Construction

        private void BuildGeometry(GeneratedCityLayout layout, Transform root)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader glow = Shader.Find("Underlord/EmissiveGlow");
            if (glow == null) glow = lit;

            Color[] facadeColors = PaletteForCity(layout.cityId);
            Material[] facadeMats = new Material[facadeColors.Length];
            for (int i = 0; i < facadeColors.Length; i++)
                facadeMats[i] = MakeLit(lit, facadeColors[i], 0.08f, 0.36f);

            Material towerGlass = MakeLit(lit, Color.Lerp(facadeColors[0], new Color(0.14f, 0.22f, 0.32f, 1f), 0.65f), 0.55f, 0.85f);
            Material asphalt = MakeLit(lit, new Color(0.11f, 0.11f, 0.12f, 1f), 0.02f, 0.24f);
            Material sidewalk = MakeLit(lit, new Color(0.32f, 0.31f, 0.30f, 1f), 0.0f, 0.20f);
            Material roofTrim = MakeLit(lit, new Color(0.18f, 0.17f, 0.17f, 1f), 0.15f, 0.35f);
            Material laneYellow = MakeLit(lit, new Color(0.88f, 0.68f, 0.18f, 1f), 0.0f, 0.25f);
            Material chrome = MakeLit(lit, new Color(0.75f, 0.78f, 0.82f, 1f), 0.82f, 0.85f);

            Material winWarm = MakeGlow(glow, new Color(1f, 0.86f, 0.56f, 1f), new Color(1.9f, 1.45f, 0.65f, 1f));
            Material winCool = MakeGlow(glow, new Color(0.68f, 0.90f, 1f, 1f), new Color(0.95f, 1.55f, 2.0f, 1f));
            Material neonAccent = MakeGlow(glow, AccentForCity(layout.cityId), AccentForCity(layout.cityId) * 2.2f);

            // 1. Solid asphalt ground plane
            float groundW = layout.totalWidth + 36f;
            float groundD = layout.totalDepth + 36f;
            GameObject ground = Box(root, "Asphalt_Ground", new Vector3(0f, -0.25f, 0f), new Vector3(groundW, 0.50f, groundD), asphalt, true);
            ground.layer = 0;

            // Main boulevard sidewalk curbs & dashed yellow center stripes along gx == 0
            Box(root, "Boulevard_CurbL", new Vector3(-4.6f, 0.07f, 0f), new Vector3(1.4f, 0.14f, layout.totalDepth), sidewalk, false);
            Box(root, "Boulevard_CurbR", new Vector3(4.6f, 0.07f, 0f), new Vector3(1.4f, 0.14f, layout.totalDepth), sidewalk, false);

            float halfD = layout.totalDepth * 0.5f;
            for (float z = -halfD + 4f; z < halfD - 4f; z += 7.5f)
            {
                Box(root, "LaneDash_" + z.ToString("0"), new Vector3(0f, 0.015f, z), new Vector3(0.18f, 0.02f, 3.2f), laneYellow, false);
            }

            // 2. F1-Generated Buildings
            for (int i = 0; i < layout.buildings.Count; i++)
            {
                CityBuildingSpec b = layout.buildings[i];
                Material mat = b.district == CityDistrictKind.DowntownTower
                    ? towerGlass
                    : facadeMats[b.colorVariant % facadeMats.Length];

                GameObject bldg = Box(root, "Bldg_" + i + "_" + b.district,
                    new Vector3(b.worldX, b.height * 0.5f, b.worldZ),
                    new Vector3(b.width, b.height, b.depth), mat, true);

                // Parapet rim
                Box(root, "RoofRim_" + i,
                    new Vector3(b.worldX, b.height + 0.18f, b.worldZ),
                    new Vector3(b.width + 0.25f, 0.36f, b.depth + 0.25f), roofTrim, false);

                // Rooftop penthouse / mechanical unit on taller towers
                if (b.stories >= 4)
                {
                    Box(root, "Penthouse_" + i,
                        new Vector3(b.worldX, b.height + 1.15f, b.worldZ),
                        new Vector3(b.width * 0.45f, 1.9f, b.depth * 0.45f), roofTrim, false);
                }

                // Glowing window bands (up to 6 evenly spaced bands to keep draw calls crisp)
                int bands = Mathf.Min(b.stories, 6);
                Material winMat = (b.district == CityDistrictKind.DowntownTower && (i % 2 == 0)) ? winCool : winWarm;
                for (int s = 0; s < bands; s++)
                {
                    float wy = 2.4f + (s * (b.height - 3.2f) / Mathf.Max(1, bands));
                    Box(root, "WinBand_" + i + "_" + s,
                        new Vector3(b.worldX, wy, b.worldZ),
                        new Vector3(b.width + 0.06f, 0.72f, b.depth + 0.06f), winMat, false);
                }

                // Storefront neon stripe on commercial / downtown blocks near the boulevard
                if (b.hasNeon && Mathf.Abs(b.worldX) <= layout.sizeSpec.lotSize * 2.2f)
                {
                    float signX = b.worldX > 0f ? (b.worldX - b.width * 0.5f - 0.08f) : (b.worldX + b.width * 0.5f + 0.08f);
                    Box(root, "NeonSign_" + i,
                        new Vector3(signX, 3.2f, b.worldZ),
                        new Vector3(0.08f, 0.55f, b.depth * 0.62f), neonAccent, false);
                }
            }

            // 3. Boulevard Streetlamps
            int lampIdx = 0;
            for (float z = -halfD + 10f; z <= halfD - 10f && lampIdx < 16; z += 18f)
            {
                float lx = (lampIdx % 2 == 0) ? -4.3f : 4.3f;
                Cyl(root, "LampPost_" + lampIdx, new Vector3(lx, 2.6f, z), new Vector3(0.10f, 2.6f, 0.10f), chrome);
                Sph(root, "LampBulb_" + lampIdx, new Vector3(lx * 0.88f, 5.15f, z), new Vector3(0.32f, 0.24f, 0.32f), winWarm);
                if (lampIdx < 8)
                {
                    GameObject lgo = new GameObject("CityLampLight_" + lampIdx);
                    lgo.transform.SetParent(root, false);
                    lgo.transform.localPosition = new Vector3(lx * 0.85f, 4.9f, z);
                    Light l = lgo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1f, 0.80f, 0.48f);
                    l.intensity = 2.6f;
                    l.range = 14f;
                    l.shadows = LightShadows.None;
                }
                lampIdx++;
            }

            // 4. Central Plaza Local Scheme Store Counter & Process Bench (so every procedural city is playable!)
            string cityProduct = ProductForCity(layout.cityId);
            BuildPlazaStation(root, "CityPlaza_Store", new Vector3(-4.2f, 0f, 4.5f),
                layout.cityId.ToUpperInvariant() + " Supply & Fence", cityProduct, layout.cityId, true, roofTrim, chrome, neonAccent);
            BuildPlazaStation(root, "CityPlaza_Bench", new Vector3(4.2f, 0f, 4.5f),
                layout.cityId.ToUpperInvariant() + " Process Bench", cityProduct, layout.cityId, false, roofTrim, chrome, winWarm);
        }

        private void BuildPlazaStation(Transform root, string name, Vector3 localPos, string title, string productId, string cityId, bool isStore, Material body, Material top, Material glow)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = localPos;
            go.layer = 8;

            Box(go.transform, "Base", new Vector3(0f, 0.48f, 0f), new Vector3(1.2f, 0.96f, 0.65f), body, false);
            Box(go.transform, "Top", new Vector3(0f, 0.98f, 0f), new Vector3(1.28f, 0.06f, 0.72f), top, false);
            Box(go.transform, "Glow", new Vector3(0f, 1.16f, 0f), new Vector3(0.55f, 0.28f, 0.26f), glow, false);

            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.6f, 0f);
            col.size = new Vector3(1.3f, 1.2f, 0.8f);

            if (isStore)
            {
                SchemeStoreCounterInteractable s = go.AddComponent<SchemeStoreCounterInteractable>();
                s.Configure(title, productId, cityId);
            }
            else
            {
                SchemeProcessBenchInteractable b = go.AddComponent<SchemeProcessBenchInteractable>();
                b.Configure(title, productId);
            }
        }

        // ------------------------------------------------------------------ Helpers

        private static Transform FindPlayerRoot()
        {
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) return pc.transform;
            Camera cam = Camera.main;
            return cam != null ? (cam.transform.parent != null ? cam.transform.parent : cam.transform) : null;
        }

        private static void TeleportPlayer(Transform player, Vector3 worldPos)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.position = worldPos;
            player.rotation = Quaternion.identity;
            if (cc != null) cc.enabled = true;
        }

        private void ShowHud(string msg, float seconds)
        {
            _hudInfo = msg ?? "";
            _hudTimer = seconds;
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(_hudInfo)) return;
            float w = Mathf.Min(820f, Screen.width - 40f);
            Rect r = new Rect((Screen.width - w) * 0.5f, 152f, w, 32f);
            GUI.color = new Color(0.06f, 0.06f, 0.08f, 0.90f);
            GUI.Box(r, "");
            GUI.color = new Color(0.45f, 0.92f, 1f, 1f);
            GUI.Label(new Rect(r.x + 12f, r.y + 6f, r.width - 24f, 22f), _hudInfo);
            GUI.color = Color.white;
        }

        private static string ProductForCity(string cityId)
        {
            string id = (cityId ?? "").ToLowerInvariant();
            if (id.Contains("millport")) return "pods";
            if (id.Contains("jude")) return "caps";
            if (id.Contains("timber")) return "herb";
            if (id.Contains("cedar")) return "packs";
            if (id.Contains("caldera")) return "elixir";
            if (id.Contains("york")) return "blocks";
            return "bourbon";
        }

        private static Color[] PaletteForCity(string cityId)
        {
            string id = (cityId ?? "").ToLowerInvariant();
            if (id.Contains("millport"))
                return new[] { new Color(0.32f, 0.42f, 0.46f), new Color(0.50f, 0.34f, 0.28f), new Color(0.24f, 0.34f, 0.40f), new Color(0.44f, 0.46f, 0.44f) };
            if (id.Contains("jude"))
                return new[] { new Color(0.46f, 0.38f, 0.36f), new Color(0.30f, 0.36f, 0.34f), new Color(0.38f, 0.28f, 0.42f), new Color(0.52f, 0.44f, 0.34f) };
            if (id.Contains("timber"))
                return new[] { new Color(0.34f, 0.24f, 0.18f), new Color(0.28f, 0.32f, 0.34f), new Color(0.42f, 0.32f, 0.22f), new Color(0.24f, 0.30f, 0.26f) };
            if (id.Contains("cedar"))
                return new[] { new Color(0.56f, 0.44f, 0.30f), new Color(0.44f, 0.36f, 0.28f), new Color(0.36f, 0.34f, 0.36f), new Color(0.60f, 0.50f, 0.36f) };
            if (id.Contains("caldera"))
                return new[] { new Color(0.34f, 0.24f, 0.22f), new Color(0.26f, 0.26f, 0.28f), new Color(0.46f, 0.28f, 0.20f), new Color(0.22f, 0.22f, 0.24f) };
            if (id.Contains("york"))
                return new[] { new Color(0.20f, 0.24f, 0.30f), new Color(0.28f, 0.28f, 0.32f), new Color(0.18f, 0.22f, 0.26f), new Color(0.36f, 0.34f, 0.32f) };
            return new[] { new Color(0.42f, 0.34f, 0.28f), new Color(0.34f, 0.32f, 0.30f), new Color(0.48f, 0.38f, 0.30f), new Color(0.30f, 0.34f, 0.36f) };
        }

        private static Color AccentForCity(string cityId)
        {
            string id = (cityId ?? "").ToLowerInvariant();
            if (id.Contains("millport")) return new Color(0.22f, 0.88f, 0.96f, 1f);
            if (id.Contains("jude")) return new Color(0.84f, 0.34f, 1f, 1f);
            if (id.Contains("timber")) return new Color(0.34f, 0.92f, 0.52f, 1f);
            if (id.Contains("cedar")) return new Color(1f, 0.78f, 0.28f, 1f);
            if (id.Contains("caldera")) return new Color(1f, 0.36f, 0.20f, 1f);
            if (id.Contains("york")) return new Color(0.28f, 0.84f, 1f, 1f);
            return new Color(1f, 0.74f, 0.26f, 1f);
        }

        private Material MakeLit(Shader shader, Color color, float metallic, float smoothness)
        {
            Material m = new Material(shader);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            _ownedMaterials.Add(m);
            return m;
        }

        private Material MakeGlow(Shader shader, Color baseCol, Color emCol)
        {
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emCol);
            _ownedMaterials.Add(m);
            return m;
        }

        private static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!keepCollider)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static void Cyl(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        private static void Sph(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }
    }
}
