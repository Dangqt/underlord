using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Live In-World Turf Territory Beacons &amp; Banners (self-bootstrapping on City_* scenes).
    /// Places 5 grounded high-poly street-corner territory totems/banners (TownMeshKit beveled boxes,
    /// smooth cylinders, smooth sphere orb) representing the city's 5 districts and polls
    /// TurfWarRules.GetOrSeedDistricts(currentCityId) every 0.5 s so territory colours flip when you
    /// win or lose a Turf War. Clean muted palette, steady state colours, NO pulsing / blinking:
    ///   - Player-owned district : deep green banner + muted amber trim + warm #F0C878 spotlight
    ///   - Rival-owned district  : muted red banner + slate trim + steady muted warm spotlight
    ///   - Active Turf War       : steady muted red / muted amber war colours (static, no flash)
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
        private const string EmissiveShaderName = "Underlord/EmissiveGlow";
        private const string LitShaderName = "Universal Render Pipeline/Lit";

        // 5 grounded street-corner placements along City_Ashford's sidewalks (clear of buildings & lanes).
        // ASHFORD COMPACT LAYOUT v5 (2026-12-30, docs/team/ashford-compact-v5-lod-nav.md §A): sidewalk corners of the v5
        // grid. Main St asphalt is z 26.5..33.5 (sidewalks z 25.0..26.5 and 33.5..35.0); NS street asphalt:
        // Founders Ave x -31..-25, Center St x 41..47, East Ave x 113..119. Totem footprint is 1.06 x 1.06 m.
        // Main St south mid-line z = 25.75, north mid-line z = 34.25.
        private static readonly Vector3[] AshfordCornerPositions =
        {
            new Vector3(-20.5f, 0f, 25.75f),  // District 1: Main St West south sidewalk just east of Founders Ave (asphalt -31..-25)
            new Vector3(36.5f, 0f, 25.75f),   // District 2: Main St south sidewalk west of Center St (asphalt 41..47)
            new Vector3(51.5f, 0f, 25.75f),   // District 3: Main St south sidewalk east of Center St, west of Car Wash (55..83)
            new Vector3(110.0f, 0f, 25.75f),  // District 4: East Ave west sidewalk (band 111.5..113), on the Main St south sidewalk band
            new Vector3(30.0f, 0f, 34.25f)    // District 5: Main St north sidewalk (z 33.5..35.0) in front of the motel court (rework site -21..31, 34..56.5)
        };

        private static readonly float[] AshfordCornerYaws = { 0f, 0f, 180f, 0f, 0f };

        // Clean look palette (docs/team/town-clean-highpoly-blueprint.md section 2): muted bases + steady warm emissive.
        // Player-owned palette (deep green accent + muted amber trim + warm #F0C878 spotlight)
        private static readonly Color PlayerCoreBase = new Color(0.184f, 0.365f, 0.271f, 1f);   // #2F5D45
        private static readonly Color PlayerCoreEmission = new Color(0.56f, 0.47f, 0.28f, 1f);   // warm #F0C878 * 0.6
        private static readonly Color PlayerTrimBase = new Color(0.788f, 0.635f, 0.227f, 1f);    // #C9A23A
        private static readonly Color PlayerTrimEmission = new Color(0.75f, 0.63f, 0.38f, 1f);   // warm #F0C878 * 0.8
        private static readonly Color PlayerLightColor = new Color(0.941f, 0.784f, 0.471f, 1f);  // #F0C878

        // Rival-owned palette (muted red accent + slate trim + steady muted warm spotlight)
        private static readonly Color RivalCoreBase = new Color(0.651f, 0.314f, 0.247f, 1f);     // #A6503F
        private static readonly Color RivalCoreEmission = new Color(0.42f, 0.21f, 0.17f, 1f);
        private static readonly Color RivalTrimBase = new Color(0.561f, 0.639f, 0.690f, 1f);     // #8FA3B0
        private static readonly Color RivalTrimEmission = new Color(0.36f, 0.30f, 0.22f, 1f);
        private static readonly Color RivalLightColor = new Color(0.80f, 0.52f, 0.42f, 1f);

        // Active Turf War steady palette (muted red / muted amber warning beacon, NO pulsing)
        private static readonly Color WarRedBase = new Color(0.651f, 0.314f, 0.247f, 1f);        // #A6503F
        private static readonly Color WarRedEmission = new Color(0.56f, 0.28f, 0.22f, 1f);
        private static readonly Color WarAmberBase = new Color(0.788f, 0.635f, 0.227f, 1f);      // #C9A23A
        private static readonly Color WarAmberEmission = new Color(0.70f, 0.58f, 0.35f, 1f);
        private static readonly Color WarLightColor = new Color(0.941f, 0.784f, 0.471f, 1f);     // #F0C878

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

            // Clean look: no per-frame colour / emission modulation at all; war totems stay steady (see ApplySteadyStateVisuals).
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

            _plinthMat = CreateLitMaterial(lit, new Color(0.169f, 0.180f, 0.192f, 1f), 0.10f, 0.30f);   // charcoal #2B2E31
            _steelMat = CreateLitMaterial(lit, new Color(0.541f, 0.565f, 0.588f, 1f), 0.72f, 0.62f);    // steel #8A9096
            _brassMat = CreateLitMaterial(lit, new Color(0.788f, 0.635f, 0.227f, 1f), 0.80f, 0.78f);    // muted amber #C9A23A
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

            // High-poly rebuild (TownMeshKit): chamfered plinth + smooth round collar
            MakeBox(t, "PlinthBase", new Vector3(0f, 0.18f, 0f), new Vector3(0.92f, 0.36f, 0.92f), Quaternion.identity, _plinthMat);
            MakeCylinder(t, "PlinthCollar", new Vector3(0f, 0.39f, 0f), new Vector3(0.72f, 0.08f, 0.72f), Quaternion.identity, _brassMat);

            // Ground-level steady territory curb ring (beveled bars)
            MakeBox(t, "CurbGlow_N", new Vector3(0f, 0.03f, 0.50f), new Vector3(1.06f, 0.04f, 0.06f), Quaternion.identity, trimMat);
            MakeBox(t, "CurbGlow_S", new Vector3(0f, 0.03f, -0.50f), new Vector3(1.06f, 0.04f, 0.06f), Quaternion.identity, trimMat);
            MakeBox(t, "CurbGlow_E", new Vector3(0.50f, 0.03f, 0f), new Vector3(0.06f, 0.04f, 1.06f), Quaternion.identity, trimMat);
            MakeBox(t, "CurbGlow_W", new Vector3(-0.50f, 0.03f, 0f), new Vector3(0.06f, 0.04f, 1.06f), Quaternion.identity, trimMat);

            // Vertical smooth steel mast & beveled banner crossbars (mast spans y 0.30..4.20 as before)
            MakeCylinder(t, "MastPole", new Vector3(0f, 2.25f, 0f), new Vector3(0.14f, 3.90f, 0.14f), Quaternion.identity, _steelMat);
            MakeBox(t, "TopCrossbar", new Vector3(0f, 3.58f, 0f), new Vector3(1.48f, 0.09f, 0.10f), Quaternion.identity, _steelMat);
            MakeBox(t, "BotCrossbar", new Vector3(0f, 1.68f, 0f), new Vector3(1.36f, 0.07f, 0.09f), Quaternion.identity, _steelMat);

            // Steady faction banner panel (beveled backer + accent core)
            MakeBox(t, "BannerBacker", new Vector3(0f, 2.63f, 0f), new Vector3(1.26f, 1.78f, 0.05f), Quaternion.identity, _steelMat);
            MakeBox(t, "BannerCore", new Vector3(0f, 2.63f, 0f), new Vector3(1.14f, 1.64f, 0.08f), Quaternion.identity, coreMat);

            // Accent edge bars framing the banner
            MakeBox(t, "NeonFrame_Top", new Vector3(0f, 3.49f, 0f), new Vector3(1.24f, 0.06f, 0.11f), Quaternion.identity, trimMat);
            MakeBox(t, "NeonFrame_Bot", new Vector3(0f, 1.77f, 0f), new Vector3(1.24f, 0.06f, 0.11f), Quaternion.identity, trimMat);
            MakeBox(t, "NeonFrame_L", new Vector3(-0.61f, 2.63f, 0f), new Vector3(0.06f, 1.72f, 0.11f), Quaternion.identity, trimMat);
            MakeBox(t, "NeonFrame_R", new Vector3(0.61f, 2.63f, 0f), new Vector3(0.06f, 1.72f, 0.11f), Quaternion.identity, trimMat);

            // Central rotated diamond faction emblem (beveled, visible from both sides of the banner)
            MakeBox(t, "FactionEmblem", new Vector3(0f, 2.74f, 0f), new Vector3(0.42f, 0.42f, 0.12f), Quaternion.Euler(0f, 0f, 45f), trimMat);

            // Crown beacon lantern at the top of the mast (smooth collar + smooth sphere orb)
            MakeCylinder(t, "BeaconCollar", new Vector3(0f, 4.18f, 0f), new Vector3(0.32f, 0.12f, 0.32f), Quaternion.identity, _brassMat);
            MakeSphere(t, "BeaconOrb", new Vector3(0f, 4.38f, 0f), new Vector3(0.34f, 0.34f, 0.34f), Quaternion.identity, beaconMat);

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
                // Clean look: steady muted red/amber war colours, NO per-frame pulse / flicker.
                SetGlowColors(totem.bannerCoreMat, WarAmberBase, WarAmberEmission);
                SetGlowColors(totem.neonTrimMat, WarRedBase, WarRedEmission);
                SetGlowColors(totem.beaconMat, WarRedBase, WarRedEmission);
                if (totem.beaconLight != null)
                {
                    totem.beaconLight.enabled = true;
                    totem.beaconLight.color = WarLightColor;
                    totem.beaconLight.intensity = 1.8f;
                    totem.beaconLight.range = 11.0f;
                }
                SetLabelColor(totem, new Color(0.96f, 0.90f, 0.80f, 1f));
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

        private static void MakeBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            MakeMesh(parent, name, TownMeshKit.BeveledBox(0.08f), localPos, localScale, localRot, mat);
        }

        private static void MakeCylinder(Transform parent, string name, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            MakeMesh(parent, name, TownMeshKit.SmoothCylinder(24), localPos, localScale, localRot, mat);
        }

        private static void MakeSphere(Transform parent, string name, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            MakeMesh(parent, name, TownMeshKit.SmoothSphere(24, 14), localPos, localScale, localRot, mat);
        }

        private static void MakeMesh(Transform parent, string name, Mesh mesh, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            GameObject go = TownMeshKit.MeshObject(name, mesh, mat, parent);
            if (go == null) return;
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
        }
    }
}
