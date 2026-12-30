using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Live In-World Turf Territory Beacons &amp; Neon Banners (self-bootstrapping on City_* scenes).
    /// Places 5 grounded glowing neon street-corner territory totems/banners representing the city's
    /// 5 districts and polls TurfWarRules.GetOrSeedDistricts(currentCityId) every 0.5 s so territory
    /// colors flip live when you win or lose a Turf War:
    ///   - Player-owned district : glowing Emerald-Gold banner + warm amber spotlight
    ///   - Rival-owned district  : glowing Crimson-Violet banner
    ///   - Active Turf War       : rapid pulsing Red-Amber warning beacon
    /// </summary>
    public sealed class TurfTerritoryMarkers : MonoBehaviour
    {
        private enum MarkerVisualState
        {
            None = 0,
            PlayerOwned = 1,
            RivalOwned = 2,
            ActiveWar = 3
        }

        private sealed class TerritoryTotem
        {
            public int districtIndex;
            public GameObject root;
            public Material bannerCoreMat;
            public Material neonTrimMat;
            public Material beaconMat;
            public Light beaconLight;
            public TextMesh labelFront;
            public TextMesh labelBack;
            public MarkerVisualState state;
            public string lastLabel = "";
        }

        private const float PollIntervalSeconds = 0.5f;
        private const float WarPulseSpeed = 11.5f;
        private const string EmissiveShaderName = "Underlord/EmissiveGlow";
        private const string LitShaderName = "Universal Render Pipeline/Lit";

        // 5 grounded street-corner placements along City_Ashford's sidewalks (clear of buildings & lanes).
        // ASHFORD BASE-TOWN REWORK v3 (2026-12-30, docs/team/ashford-layout-v3.md): sidewalk corners of the v3
        // regular level-1 grid. Main St asphalt is z 24..36 (sidewalks z 22..24 and 36..38); NS street asphalt:
        // Founders Ave x -33..-23, Center St x 39..49, East Ave x 111..121. Totem footprint is 1.06 x 1.06 m.
        private static readonly Vector3[] AshfordCornerPositions =
        {
            new Vector3(-20.5f, 0f, 23.4f),  // District 1: Main St West south sidewalk just east of Founders Ave (asphalt -33..-23, 2.5 m clear)
            new Vector3(36.5f, 0f, 23.4f),   // District 2: Main St south sidewalk west of Center St (asphalt 39..49, 2.5 m clear)
            new Vector3(51.5f, 0f, 23.4f),   // District 3: Main St south sidewalk east of Center St (2.5 m clear), west of Car Wash site (53..84)
            new Vector3(110.0f, 0f, 23.4f),  // District 4: East Ave west sidewalk (band 109..111, asphalt 111..121), on the Main St south sidewalk band
            new Vector3(30.0f, 0f, 36.8f)    // District 5: Main St north sidewalk (z 36..38) in front of the motel court (rework site -21..31, 37..59.5)
        };

        private static readonly float[] AshfordCornerYaws = { 0f, 0f, 180f, 0f, 0f };

        // Player-owned palette (Emerald-Gold + Warm Amber spotlight)
        private static readonly Color PlayerCoreBase = new Color(0.08f, 0.72f, 0.42f, 1f);
        private static readonly Color PlayerCoreEmission = new Color(0.18f, 1.85f, 0.95f, 1f);
        private static readonly Color PlayerTrimBase = new Color(1.00f, 0.80f, 0.24f, 1f);
        private static readonly Color PlayerTrimEmission = new Color(2.40f, 1.80f, 0.42f, 1f);
        private static readonly Color PlayerLightColor = new Color(1.00f, 0.76f, 0.34f, 1f);

        // Rival-owned palette (Crimson-Violet)
        private static readonly Color RivalCoreBase = new Color(0.84f, 0.12f, 0.24f, 1f);
        private static readonly Color RivalCoreEmission = new Color(2.05f, 0.20f, 0.42f, 1f);
        private static readonly Color RivalTrimBase = new Color(0.64f, 0.18f, 0.94f, 1f);
        private static readonly Color RivalTrimEmission = new Color(1.55f, 0.35f, 2.35f, 1f);
        private static readonly Color RivalLightColor = new Color(0.86f, 0.18f, 0.48f, 1f);

        // Active Turf War pulsing palette (Red-Amber warning beacon)
        private static readonly Color WarRedBase = new Color(1.00f, 0.12f, 0.08f, 1f);
        private static readonly Color WarRedEmission = new Color(3.20f, 0.25f, 0.14f, 1f);
        private static readonly Color WarAmberBase = new Color(1.00f, 0.68f, 0.10f, 1f);
        private static readonly Color WarAmberEmission = new Color(3.00f, 1.85f, 0.20f, 1f);

        public static TurfTerritoryMarkers Instance { get; private set; }

        private readonly List<Material> _ownedMaterials = new List<Material>();
        private readonly List<TerritoryTotem> _totems = new List<TerritoryTotem>();

        private Material _plinthMat;
        private Material _steelMat;
        private Material _brassMat;
        private Shader _emissiveShader;
        private float _pollTimer;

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
            string sceneName = SceneManager.GetActiveScene().name ?? "";
            if (!sceneName.StartsWith("City_", StringComparison.OrdinalIgnoreCase)) return;
            if (Instance != null) return;

            GameObject go = new GameObject("TurfTerritoryMarkers");
            go.AddComponent<TurfTerritoryMarkers>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            BuildSharedMaterials();
            BuildAllTotems();
            RefreshDistrictStates();
        }

        private void Update()
        {
            _pollTimer += Time.unscaledDeltaTime;
            if (_pollTimer >= PollIntervalSeconds)
            {
                _pollTimer = 0f;
                RefreshDistrictStates();
            }

            UpdateActiveWarPulses();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;

            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                {
                    Destroy(_ownedMaterials[i]);
                }
            }
            _ownedMaterials.Clear();
            _totems.Clear();
        }

        private void BuildSharedMaterials()
        {
            Shader lit = Shader.Find(LitShaderName);
            if (lit == null) lit = Shader.Find("Standard");
            if (lit == null) lit = Shader.Find("Sprites/Default");

            _emissiveShader = Shader.Find(EmissiveShaderName);
            if (_emissiveShader == null) _emissiveShader = lit;

            _plinthMat = CreateLitMaterial(lit, new Color(0.16f, 0.16f, 0.18f, 1f), 0.10f, 0.30f);
            _steelMat = CreateLitMaterial(lit, new Color(0.12f, 0.13f, 0.16f, 1f), 0.72f, 0.62f);
            _brassMat = CreateLitMaterial(lit, new Color(0.76f, 0.58f, 0.24f, 1f), 0.80f, 0.78f);
        }

        private void BuildAllTotems()
        {
            int count = Mathf.Min(TurfWarRules.DistrictCount, AshfordCornerPositions.Length);
            for (int i = 0; i < count; i++)
            {
                Vector3 pos = GroundPosition(AshfordCornerPositions[i]);
                Quaternion rot = Quaternion.Euler(0f, AshfordCornerYaws[i], 0f);
                TerritoryTotem totem = BuildSingleTotem(i + 1, pos, rot);
                _totems.Add(totem);
            }
        }

        private TerritoryTotem BuildSingleTotem(int districtIndex, Vector3 worldPos, Quaternion worldRot)
        {
            GameObject root = new GameObject("TurfTotem_District_" + districtIndex);
            root.transform.SetParent(transform, false);
            root.transform.position = worldPos;
            root.transform.rotation = worldRot;
            Transform t = root.transform;

            Material coreMat = CreateGlowMaterial(RivalCoreBase, RivalCoreEmission);
            Material trimMat = CreateGlowMaterial(RivalTrimBase, RivalTrimEmission);
            Material beaconMat = CreateGlowMaterial(RivalTrimBase, RivalTrimEmission);

            // Grounded concrete/obsidian plinth & brass collar
            MakePrim(t, "PlinthBase", PrimitiveType.Cube, new Vector3(0f, 0.18f, 0f), new Vector3(0.92f, 0.36f, 0.92f), Quaternion.identity, _plinthMat);
            MakePrim(t, "PlinthCollar", PrimitiveType.Cube, new Vector3(0f, 0.39f, 0f), new Vector3(0.72f, 0.08f, 0.72f), Quaternion.identity, _brassMat);

            // Ground-level glowing neon territory curb ring
            MakePrim(t, "CurbGlow_N", PrimitiveType.Cube, new Vector3(0f, 0.03f, 0.50f), new Vector3(1.06f, 0.04f, 0.06f), Quaternion.identity, trimMat);
            MakePrim(t, "CurbGlow_S", PrimitiveType.Cube, new Vector3(0f, 0.03f, -0.50f), new Vector3(1.06f, 0.04f, 0.06f), Quaternion.identity, trimMat);
            MakePrim(t, "CurbGlow_E", PrimitiveType.Cube, new Vector3(0.50f, 0.03f, 0f), new Vector3(0.06f, 0.04f, 1.06f), Quaternion.identity, trimMat);
            MakePrim(t, "CurbGlow_W", PrimitiveType.Cube, new Vector3(-0.50f, 0.03f, 0f), new Vector3(0.06f, 0.04f, 1.06f), Quaternion.identity, trimMat);

            // Vertical dark-steel mast & banner crossbars
            MakePrim(t, "MastPole", PrimitiveType.Cylinder, new Vector3(0f, 2.25f, 0f), new Vector3(0.14f, 1.95f, 0.14f), Quaternion.identity, _steelMat);
            MakePrim(t, "TopCrossbar", PrimitiveType.Cube, new Vector3(0f, 3.58f, 0f), new Vector3(1.48f, 0.09f, 0.10f), Quaternion.identity, _steelMat);
            MakePrim(t, "BotCrossbar", PrimitiveType.Cube, new Vector3(0f, 1.68f, 0f), new Vector3(1.36f, 0.07f, 0.09f), Quaternion.identity, _steelMat);

            // Glowing vertical faction banner panel
            MakePrim(t, "BannerBacker", PrimitiveType.Cube, new Vector3(0f, 2.63f, 0f), new Vector3(1.26f, 1.78f, 0.05f), Quaternion.identity, _steelMat);
            MakePrim(t, "BannerCore", PrimitiveType.Cube, new Vector3(0f, 2.63f, 0f), new Vector3(1.14f, 1.64f, 0.08f), Quaternion.identity, coreMat);

            // Neon edge tubes framing the banner
            MakePrim(t, "NeonFrame_Top", PrimitiveType.Cube, new Vector3(0f, 3.49f, 0f), new Vector3(1.24f, 0.06f, 0.11f), Quaternion.identity, trimMat);
            MakePrim(t, "NeonFrame_Bot", PrimitiveType.Cube, new Vector3(0f, 1.77f, 0f), new Vector3(1.24f, 0.06f, 0.11f), Quaternion.identity, trimMat);
            MakePrim(t, "NeonFrame_L", PrimitiveType.Cube, new Vector3(-0.61f, 2.63f, 0f), new Vector3(0.06f, 1.72f, 0.11f), Quaternion.identity, trimMat);
            MakePrim(t, "NeonFrame_R", PrimitiveType.Cube, new Vector3(0.61f, 2.63f, 0f), new Vector3(0.06f, 1.72f, 0.11f), Quaternion.identity, trimMat);

            // Central rotated diamond faction emblem (visible from both sides of the banner)
            MakePrim(t, "FactionEmblem", PrimitiveType.Cube, new Vector3(0f, 2.74f, 0f), new Vector3(0.42f, 0.42f, 0.12f), Quaternion.Euler(0f, 0f, 45f), trimMat);

            // Crown warning beacon lantern at the top of the mast
            MakePrim(t, "BeaconCollar", PrimitiveType.Cylinder, new Vector3(0f, 4.18f, 0f), new Vector3(0.32f, 0.06f, 0.32f), Quaternion.identity, _brassMat);
            MakePrim(t, "BeaconOrb", PrimitiveType.Sphere, new Vector3(0f, 4.38f, 0f), new Vector3(0.34f, 0.34f, 0.34f), Quaternion.identity, beaconMat);

            // Dedicated territory spotlight / point light
            GameObject lightGo = new GameObject("TerritoryLight");
            lightGo.transform.SetParent(t, false);
            lightGo.transform.localPosition = new Vector3(0f, 3.85f, 0.35f);
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            light.color = RivalLightColor;
            light.intensity = 1.4f;
            light.range = 8.0f;

            // Front & back 3D street signage labels
            TextMesh labelFront = CreateSignLabel(t, "LabelFront", new Vector3(0f, 2.12f, 0.07f), Quaternion.Euler(0f, 180f, 0f));
            TextMesh labelBack = CreateSignLabel(t, "LabelBack", new Vector3(0f, 2.12f, -0.07f), Quaternion.identity);

            return new TerritoryTotem
            {
                districtIndex = districtIndex,
                root = root,
                bannerCoreMat = coreMat,
                neonTrimMat = trimMat,
                beaconMat = beaconMat,
                beaconLight = light,
                labelFront = labelFront,
                labelBack = labelBack,
                state = MarkerVisualState.None
            };
        }

        private void RefreshDistrictStates()
        {
            string cityId = ResolveCurrentCityId();
            List<TurfDistrictStatus> districts = TurfWarRules.GetOrSeedDistricts(cityId);
            if (districts == null) return;

            TurfDistrictStatus activeWar = TurfWarRules.ActiveWar;

            for (int i = 0; i < _totems.Count; i++)
            {
                TerritoryTotem totem = _totems[i];
                if (totem == null) continue;

                TurfDistrictStatus status = FindDistrictByIndex(districts, totem.districtIndex);
                if (status == null) continue;

                bool isWar = status.warActive
                    || (activeWar != null
                        && activeWar.warActive
                        && activeWar.districtIndex == status.districtIndex
                        && string.Equals(activeWar.cityId, status.cityId, StringComparison.OrdinalIgnoreCase));

                bool isPlayerOwned = string.Equals(status.ownerId, TurfWarRules.PlayerOwnerId, StringComparison.OrdinalIgnoreCase);

                MarkerVisualState targetState = isWar
                    ? MarkerVisualState.ActiveWar
                    : (isPlayerOwned ? MarkerVisualState.PlayerOwned : MarkerVisualState.RivalOwned);

                if (totem.state != targetState)
                {
                    totem.state = targetState;
                    ApplySteadyStateVisuals(totem, targetState);
                }

                string distName = string.IsNullOrEmpty(status.districtName)
                    ? ("DISTRICT " + status.districtIndex)
                    : status.districtName.ToUpperInvariant();
                string ownerLine = isWar
                    ? "TURF WAR!"
                    : (isPlayerOwned
                        ? "YOUR TURF"
                        : (string.IsNullOrEmpty(status.ownerName) ? "RIVAL TURF" : status.ownerName.ToUpperInvariant()));
                string fullLabel = distName + "\n" + ownerLine;

                if (!string.Equals(totem.lastLabel, fullLabel, StringComparison.Ordinal))
                {
                    totem.lastLabel = fullLabel;
                    if (totem.labelFront != null) totem.labelFront.text = fullLabel;
                    if (totem.labelBack != null) totem.labelBack.text = fullLabel;
                }
            }
        }

        private void ApplySteadyStateVisuals(TerritoryTotem totem, MarkerVisualState state)
        {
            if (state == MarkerVisualState.PlayerOwned)
            {
                SetGlowColors(totem.bannerCoreMat, PlayerCoreBase, PlayerCoreEmission);
                SetGlowColors(totem.neonTrimMat, PlayerTrimBase, PlayerTrimEmission);
                SetGlowColors(totem.beaconMat, PlayerTrimBase, PlayerTrimEmission);
                if (totem.beaconLight != null)
                {
                    totem.beaconLight.enabled = true;
                    totem.beaconLight.color = PlayerLightColor;
                    totem.beaconLight.intensity = 2.8f;
                    totem.beaconLight.range = 11.0f;
                }
                SetLabelColor(totem, new Color(1.0f, 0.94f, 0.68f, 1f));
            }
            else if (state == MarkerVisualState.RivalOwned)
            {
                SetGlowColors(totem.bannerCoreMat, RivalCoreBase, RivalCoreEmission);
                SetGlowColors(totem.neonTrimMat, RivalTrimBase, RivalTrimEmission);
                SetGlowColors(totem.beaconMat, RivalTrimBase, RivalTrimEmission);
                if (totem.beaconLight != null)
                {
                    totem.beaconLight.enabled = true;
                    totem.beaconLight.color = RivalLightColor;
                    totem.beaconLight.intensity = 1.45f;
                    totem.beaconLight.range = 7.5f;
                }
                SetLabelColor(totem, new Color(1.0f, 0.78f, 0.86f, 1f));
            }
            else if (state == MarkerVisualState.ActiveWar)
            {
                if (totem.beaconLight != null)
                {
                    totem.beaconLight.enabled = true;
                    totem.beaconLight.range = 13.5f;
                }
                SetLabelColor(totem, new Color(1.0f, 0.92f, 0.42f, 1f));
            }
        }

        private void UpdateActiveWarPulses()
        {
            // Clean look: steady war colours (no flashing/pulsing totem lights; user "no more flashing lights").
            float pulse = 0.5f;
            Color baseCol = Color.Lerp(WarRedBase, WarAmberBase, pulse);
            Color emCol = Color.Lerp(WarRedEmission, WarAmberEmission, pulse);
            Color invBase = Color.Lerp(WarAmberBase, WarRedBase, pulse);
            Color invEm = Color.Lerp(WarAmberEmission, WarRedEmission, pulse);
            float lightIntensity = Mathf.Lerp(1.6f, 4.4f, pulse);

            for (int i = 0; i < _totems.Count; i++)
            {
                TerritoryTotem totem = _totems[i];
                if (totem == null || totem.state != MarkerVisualState.ActiveWar) continue;

                SetGlowColors(totem.beaconMat, baseCol, emCol);
                SetGlowColors(totem.neonTrimMat, baseCol, emCol);
                SetGlowColors(totem.bannerCoreMat, invBase, invEm);

                if (totem.beaconLight != null)
                {
                    totem.beaconLight.color = baseCol;
                    totem.beaconLight.intensity = lightIntensity;
                }
            }
        }

        private static string ResolveCurrentCityId()
        {
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State != null && gm.State.player != null && !string.IsNullOrEmpty(gm.State.player.currentCityId))
            {
                return gm.State.player.currentCityId;
            }

            string sceneName = SceneManager.GetActiveScene().name ?? "";
            if (sceneName.StartsWith("City_", StringComparison.OrdinalIgnoreCase) && sceneName.Length > 5)
            {
                return sceneName.Substring(5).ToLowerInvariant();
            }

            return "ashford";
        }

        private static TurfDistrictStatus FindDistrictByIndex(List<TurfDistrictStatus> districts, int districtIndex)
        {
            for (int i = 0; i < districts.Count; i++)
            {
                if (districts[i] != null && districts[i].districtIndex == districtIndex)
                {
                    return districts[i];
                }
            }
            return null;
        }

        private static Vector3 GroundPosition(Vector3 nominalPos)
        {
            Vector3 rayStart = new Vector3(nominalPos.x, 12.0f, nominalPos.z);
            RaycastHit hit;
            if (Physics.Raycast(rayStart, Vector3.down, out hit, 20.0f))
            {
                if (hit.point.y >= -1.0f && hit.point.y <= 3.0f)
                {
                    return new Vector3(nominalPos.x, hit.point.y, nominalPos.z);
                }
            }
            return new Vector3(nominalPos.x, 0.0f, nominalPos.z);
        }

        private Material CreateLitMaterial(Shader shader, Color color, float metallic, float smoothness)
        {
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            _ownedMaterials.Add(m);
            return m;
        }

        private Material CreateGlowMaterial(Color baseCol, Color emCol)
        {
            Material m = new Material(_emissiveShader);
            SetGlowColors(m, baseCol, emCol);
            _ownedMaterials.Add(m);
            return m;
        }

        private static void SetGlowColors(Material m, Color baseCol, Color emCol)
        {
            if (m == null) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emCol);
            }
        }

        private static void SetLabelColor(TerritoryTotem totem, Color color)
        {
            if (totem.labelFront != null) totem.labelFront.color = color;
            if (totem.labelBack != null) totem.labelBack.color = color;
        }

        private static TextMesh CreateSignLabel(Transform parent, string name, Vector3 localPos, Quaternion localRot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = new Vector3(0.055f, 0.055f, 0.055f);

            TextMesh tm = go.AddComponent<TextMesh>();
            tm.alignment = TextAlignment.Center;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.fontSize = 28;
            tm.fontStyle = FontStyle.Bold;
            tm.color = Color.white;
            tm.text = "";
            return tm;
        }

        private static void MakePrim(Transform parent, string name, PrimitiveType kind, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(kind);
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
            }
        }
    }
}
