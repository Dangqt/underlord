using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Handcrafted indie-AAA street storytelling props for the legacy City_Ashford street layout
    /// (self-bootstrapping on legacy Ashford scenes, zero walkway colliders, zero floating props,
    /// clean OnDestroy() disposal of all runtime Materials and Texture2Ds).
    /// NOTE (2026-12-30 Ashford base-town rework): the old 120x60 city block is dissolved at runtime by
    /// BaseTownRework and City_Ashford is rebuilt on the GrandTownPlan street grid, so this component
    /// skips building entirely in City_Ashford (its 141 fixed old-street coordinates no longer exist).
    ///   1. Four cast-iron Main Street manhole steam vents (z = 26..30) with soft rising
    ///      white-amber ParticleSystem steam wisps and subtle subterranean glow.
    ///   2. Three glowing vintage mid-century payphone booths on Main Street sidewalks with
    ///      backlit marquee headers, glass panes, interior handsets, and warm dusk lighting.
    ///   3. Four retro street-corner newspaper dispenser box clusters (9 enamel boxes total)
    ///      with glass display fronts, newsprint stacks, and chrome pull handles.
    ///   4. Four gritty alley dumpster clusters with propped lids, trash bags, crates/drums,
    ///      and wall-mounted warm sodium-vapor gooseneck alley lamps.
    ///   5. Skyline storytelling: two wooden rooftop water towers (Hardware &amp; Car Wash roofs)
    ///      and mid-century neon Motel rooftop crown sign, starburst pylons, &amp; parapet tubes
    ///      with subtle vintage neon hum/flicker.
    /// </summary>
    public sealed class LivingStreetProps : MonoBehaviour
    {
        private struct DynamicLightEntry
        {
            public Light Light;
            public float DayIntensity;
            public float NightIntensity;
        }

        private readonly List<Material> _ownedMaterials = new List<Material>();
        private readonly List<Texture2D> _ownedTextures = new List<Texture2D>();
        private readonly List<DynamicLightEntry> _duskLights = new List<DynamicLightEntry>();

        // Shared architectural & prop materials
        private Material _castIronMat;
        private Material _darkSteelMat;
        private Material _aluminumMat;
        private Material _chromeMat;
        private Material _concreteMat;
        private Material _cedarWoodMat;
        private Material _shingleDarkMat;
        private Material _crateWoodMat;
        private Material _cardboardMat;
        private Material _trashBagMat;
        private Material _dumpsterGreenMat;
        private Material _dumpsterBlueMat;
        private Material _dumpsterLidMat;
        private Material _drumRustMat;
        private Material _boothCrimsonMat;
        private Material _boothGlassMat;
        private Material _newsCrimsonMat;
        private Material _newsMustardMat;
        private Material _newsCobaltMat;
        private Material _newsForestMat;
        private Material _newsCreamMat;
        private Material _paperMat;
        private Material _phoneBookMat;

        // Emissive & particle materials
        private Material _steamParticleMat;
        private Material _steamUnderGlowMat;
        private Material _phoneMarqueeMat;
        private Material _warmBulbMat;
        private Material _sodiumGlowMat;
        private Material _neonCoralMat;
        private Material _neonAmberMat;
        private Material _neonCyanMat;
        private Material _vacancyFlickerMat;
        private Material _beaconRedMat;

        private DayNightLightingRig _rig;
        private float _nextRigCheckTime;
        private float _lastAppliedNightFactor = -1f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static readonly Color VacancyBaseColor = new Color(0.28f, 0.94f, 0.98f, 1f);
        private static readonly Color VacancyEmissionColor = new Color(0.45f, 2.25f, 2.60f, 1f);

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
            if (sceneName.IndexOf("Ashford", StringComparison.OrdinalIgnoreCase) < 0) return;
            // ASHFORD BASE-TOWN REWORK (2026-12-30): the old 120x60 street layout of City_Ashford is dissolved
            // (see BaseTownRework / docs/team/ashford-rework-spec.md), so these 141 fixed old-street props would
            // float in the new Grand Town blocks. Skip the Ashford street props entirely; other scenes untouched.
            if (IsReworkedAshfordScene(sceneName)) return;
            if (FindAnyObjectByType<LivingStreetProps>() != null) return;
            GameObject go = new GameObject("Ashford_LivingStreetProps");
            go.AddComponent<LivingStreetProps>();
        }

        private static bool IsReworkedAshfordScene(string sceneName)
        {
            return string.Equals(sceneName, "City_Ashford", StringComparison.OrdinalIgnoreCase);
        }

        private void Start()
        {
            // Defensive: an already-placed LivingStreetProps in the reworked City_Ashford builds nothing.
            if (IsReworkedAshfordScene(SceneManager.GetActiveScene().name ?? ""))
            {
                enabled = false;
                return;
            }
            _rig = FindAnyObjectByType<DayNightLightingRig>();
            BuildMaterials();
            BuildManholeSteamVents();
            BuildVintagePayphoneBooths();
            BuildRetroNewspaperBoxes();
            BuildAlleyDumpsterClusters();
            BuildRooftopWaterTowers();
            BuildNeonMotelRooftopAccents();
            UpdateDuskLighting(true);
        }

        private void Update()
        {
            UpdateDuskLighting(false);
            UpdateVacancyFlicker();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();

            for (int i = 0; i < _ownedTextures.Count; i++)
            {
                if (_ownedTextures[i] != null) Destroy(_ownedTextures[i]);
            }
            _ownedTextures.Clear();

            _duskLights.Clear();
        }

        // ------------------------------------------------------------------ Materials & Steam Texture

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader emissive = Shader.Find("Underlord/EmissiveGlow");
            if (emissive == null) emissive = lit;

            _castIronMat = MakeLit(lit, new Color(0.14f, 0.14f, 0.15f, 1f), 0.72f, 0.34f);
            _darkSteelMat = MakeLit(lit, new Color(0.17f, 0.19f, 0.21f, 1f), 0.68f, 0.44f);
            _aluminumMat = MakeLit(lit, new Color(0.68f, 0.71f, 0.74f, 1f), 0.80f, 0.68f);
            _chromeMat = MakeLit(lit, new Color(0.84f, 0.87f, 0.90f, 1f), 0.92f, 0.90f);
            _concreteMat = MakeLit(lit, new Color(0.46f, 0.45f, 0.43f, 1f), 0.02f, 0.18f);
            _cedarWoodMat = MakeLit(lit, new Color(0.38f, 0.25f, 0.16f, 1f), 0.02f, 0.22f);
            _shingleDarkMat = MakeLit(lit, new Color(0.18f, 0.16f, 0.16f, 1f), 0.06f, 0.20f);
            _crateWoodMat = MakeLit(lit, new Color(0.52f, 0.38f, 0.22f, 1f), 0.02f, 0.24f);
            _cardboardMat = MakeLit(lit, new Color(0.56f, 0.43f, 0.28f, 1f), 0.0f, 0.14f);
            _trashBagMat = MakeLit(lit, new Color(0.09f, 0.09f, 0.10f, 1f), 0.08f, 0.66f);
            _dumpsterGreenMat = MakeLit(lit, new Color(0.16f, 0.30f, 0.20f, 1f), 0.34f, 0.30f);
            _dumpsterBlueMat = MakeLit(lit, new Color(0.16f, 0.26f, 0.38f, 1f), 0.34f, 0.30f);
            _dumpsterLidMat = MakeLit(lit, new Color(0.11f, 0.11f, 0.12f, 1f), 0.10f, 0.32f);
            _drumRustMat = MakeLit(lit, new Color(0.46f, 0.21f, 0.13f, 1f), 0.42f, 0.26f);
            _boothCrimsonMat = MakeLit(lit, new Color(0.62f, 0.13f, 0.14f, 1f), 0.24f, 0.56f);
            _boothGlassMat = MakeGlass(lit, new Color(0.62f, 0.80f, 0.88f, 0.28f), 0.94f);

            _newsCrimsonMat = MakeLit(lit, new Color(0.70f, 0.14f, 0.15f, 1f), 0.20f, 0.54f);
            _newsMustardMat = MakeLit(lit, new Color(0.82f, 0.62f, 0.16f, 1f), 0.18f, 0.52f);
            _newsCobaltMat = MakeLit(lit, new Color(0.15f, 0.34f, 0.64f, 1f), 0.20f, 0.54f);
            _newsForestMat = MakeLit(lit, new Color(0.15f, 0.42f, 0.24f, 1f), 0.18f, 0.50f);
            _newsCreamMat = MakeLit(lit, new Color(0.88f, 0.83f, 0.72f, 1f), 0.12f, 0.46f);
            _paperMat = MakeLit(lit, new Color(0.90f, 0.88f, 0.82f, 1f), 0.0f, 0.12f);
            _phoneBookMat = MakeLit(lit, new Color(0.92f, 0.76f, 0.18f, 1f), 0.02f, 0.22f);

            _steamUnderGlowMat = MakeGlow(emissive, new Color(0.96f, 0.72f, 0.38f, 1f), new Color(1.40f, 0.92f, 0.36f, 1f));
            _phoneMarqueeMat = MakeGlow(emissive, new Color(0.94f, 0.97f, 1.0f, 1f), new Color(1.85f, 2.05f, 2.25f, 1f));
            _warmBulbMat = MakeGlow(emissive, new Color(1.0f, 0.88f, 0.60f, 1f), new Color(2.40f, 1.75f, 0.82f, 1f));
            _sodiumGlowMat = MakeGlow(emissive, new Color(1.0f, 0.68f, 0.26f, 1f), new Color(2.85f, 1.45f, 0.32f, 1f));
            _neonCoralMat = MakeGlow(emissive, new Color(1.0f, 0.26f, 0.22f, 1f), new Color(2.65f, 0.44f, 0.32f, 1f));
            _neonAmberMat = MakeGlow(emissive, new Color(1.0f, 0.76f, 0.24f, 1f), new Color(2.50f, 1.55f, 0.32f, 1f));
            _neonCyanMat = MakeGlow(emissive, new Color(0.24f, 0.92f, 0.98f, 1f), new Color(0.42f, 2.10f, 2.45f, 1f));
            _vacancyFlickerMat = MakeGlow(emissive, VacancyBaseColor, VacancyEmissionColor);
            _beaconRedMat = MakeGlow(emissive, new Color(1.0f, 0.16f, 0.14f, 1f), new Color(2.80f, 0.22f, 0.18f, 1f));

            _steamParticleMat = BuildSteamParticleMaterial();
        }

        private Material BuildSteamParticleMaterial()
        {
            Shader psShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (psShader == null) psShader = Shader.Find("Particles/Standard Unlit");
            if (psShader == null) psShader = Shader.Find("Sprites/Default");

            Texture2D tex = BuildSoftSteamTexture(64);
            Material m = new Material(psShader);
            _ownedMaterials.Add(m);

            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, new Color(1f, 0.95f, 0.86f, 1f));
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, new Color(1f, 0.95f, 0.86f, 1f));
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            return m;
        }

        private Texture2D BuildSoftSteamTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float r2 = dx * dx + dy * dy;
                    float a = r2 >= 1f ? 0f : Mathf.Pow(1f - r2, 2.2f);
                    pixels[y * size + x] = new Color(1f, 0.97f, 0.90f, a);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            _ownedTextures.Add(tex);
            return tex;
        }

        // ------------------------------------------------------------------ 1. Main Street Manhole Steam Vents

        private void BuildManholeSteamVents()
        {
            Transform group = MakeGroup("MainStreet_SteamVents");
            // 4 road grates along Main Street (Road_Asphalt top y = 0.03, z = 26..30),
            // positioned cleanly clear of CD_Manhole_A/B and kerbside parked vehicles.
            Vector3[] gratePositions =
            {
                new Vector3(20.5f, 0.03f, 27.2f),
                new Vector3(41.8f, 0.03f, 28.4f),
                new Vector3(66.5f, 0.03f, 26.8f),
                new Vector3(88.5f, 0.03f, 29.0f)
            };

            for (int i = 0; i < gratePositions.Length; i++)
            {
                BuildSteamGrate(group, "SteamGrate_" + (i + 1), gratePositions[i]);
            }
        }

        private void BuildSteamGrate(Transform parent, string name, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Transform t = go.transform;

            // Cast-iron outer curb ring (flush on asphalt y = 0.03, total height 0.025m)
            Box(t, "PitBack", new Vector3(0f, 0.004f, 0f), new Vector3(0.86f, 0.008f, 0.86f), _dumpsterLidMat);
            Box(t, "RimN", new Vector3(0f, 0.012f, 0.43f), new Vector3(0.96f, 0.024f, 0.08f), _castIronMat);
            Box(t, "RimS", new Vector3(0f, 0.012f, -0.43f), new Vector3(0.96f, 0.024f, 0.08f), _castIronMat);
            Box(t, "RimE", new Vector3(0.43f, 0.012f, 0f), new Vector3(0.08f, 0.024f, 0.80f), _castIronMat);
            Box(t, "RimW", new Vector3(-0.43f, 0.012f, 0f), new Vector3(0.08f, 0.024f, 0.80f), _castIronMat);

            // 5 slotted cast-iron grate bars + center cross-rib
            for (int b = -2; b <= 2; b++)
            {
                Box(t, "Bar_" + (b + 2), new Vector3(0f, 0.015f, b * 0.145f), new Vector3(0.80f, 0.020f, 0.055f), _castIronMat);
            }
            Box(t, "CenterRib", new Vector3(0f, 0.016f, 0f), new Vector3(0.06f, 0.022f, 0.80f), _castIronMat);

            // Subtle warm amber subterranean strip peeking through the grate slots
            Box(t, "SubGlow", new Vector3(0f, 0.009f, 0f), new Vector3(0.56f, 0.004f, 0.56f), _steamUnderGlowMat);

            // Rising soft white-amber steam wisps ParticleSystem
            GameObject psGo = new GameObject("SteamWisps");
            psGo.transform.SetParent(t, false);
            psGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            psGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = 48;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.52f, 1.02f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.42f, 0.82f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.94f, 0.82f, 0.24f),
                new Color(0.92f, 0.84f, 0.72f, 0.15f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.02f;

            var em = ps.emission;
            em.rateOverTime = 7.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.30f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.14f, 0.36f);
            vel.y = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.12f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.45f, 1.45f),
                new Keyframe(1f, 2.35f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.0f, 0.92f, 0.78f), 0f),
                    new GradientColorKey(new Color(0.96f, 0.94f, 0.90f), 0.55f),
                    new GradientColorKey(new Color(0.88f, 0.88f, 0.92f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.85f, 0.18f),
                    new GradientAlphaKey(0.48f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = grad;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.22f;
            noise.frequency = 0.45f;
            noise.scrollSpeed = 0.25f;

            ParticleSystemRenderer psr = psGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null && _steamParticleMat != null)
            {
                psr.sharedMaterial = _steamParticleMat;
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }
        }

        // ------------------------------------------------------------------ 2. Glowing Vintage Payphone Booths

        private void BuildVintagePayphoneBooths()
        {
            Transform group = MakeGroup("MainStreet_PayphoneBooths");
            // Grounded flush on Sidewalk_South & Sidewalk_North (top y = 0.10), tucked cleanly
            // at building corners / outer curb edges with zero colliders.
            BuildPayphoneBooth(group, "PayphoneBooth_SpurWest", new Vector3(7.4f, 0.10f, 22.48f), 0f);
            BuildPayphoneBooth(group, "PayphoneBooth_MotelNorth", new Vector3(46.5f, 0.10f, 37.45f), 180f);
            BuildPayphoneBooth(group, "PayphoneBooth_BusStopEast", new Vector3(82.4f, 0.10f, 22.48f), 0f);
        }

        private void BuildPayphoneBooth(Transform parent, string name, Vector3 pos, float yawDeg)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            Transform t = go.transform;

            // Grounded concrete & steel plinth (y = 0..0.09)
            Box(t, "Plinth", new Vector3(0f, 0.045f, 0f), new Vector3(1.04f, 0.09f, 1.04f), _concreteMat);

            // 4 vertical corner frame mullions (y = 0.09..2.28)
            float cx = 0.45f;
            float cz = 0.45f;
            Box(t, "Post_FL", new Vector3(-cx, 1.185f, cz), new Vector3(0.07f, 2.19f, 0.07f), _boothCrimsonMat);
            Box(t, "Post_FR", new Vector3(cx, 1.185f, cz), new Vector3(0.07f, 2.19f, 0.07f), _boothCrimsonMat);
            Box(t, "Post_BL", new Vector3(-cx, 1.185f, -cz), new Vector3(0.07f, 2.19f, 0.07f), _boothCrimsonMat);
            Box(t, "Post_BR", new Vector3(cx, 1.185f, -cz), new Vector3(0.07f, 2.19f, 0.07f), _boothCrimsonMat);

            // Lower enamel kick-panels (left, right, back)
            Box(t, "Kick_Back", new Vector3(0f, 0.36f, -cz), new Vector3(0.84f, 0.54f, 0.04f), _boothCrimsonMat);
            Box(t, "Kick_Left", new Vector3(-cx, 0.36f, 0f), new Vector3(0.04f, 0.54f, 0.84f), _boothCrimsonMat);
            Box(t, "Kick_Right", new Vector3(cx, 0.36f, 0f), new Vector3(0.04f, 0.54f, 0.84f), _boothCrimsonMat);

            // Mid brushed-aluminum mullions + translucent glass side/back panes
            Box(t, "Rail_Back", new Vector3(0f, 0.65f, -cz), new Vector3(0.86f, 0.05f, 0.06f), _aluminumMat);
            Box(t, "Rail_Left", new Vector3(-cx, 0.65f, 0f), new Vector3(0.06f, 0.05f, 0.86f), _aluminumMat);
            Box(t, "Rail_Right", new Vector3(cx, 0.65f, 0f), new Vector3(0.06f, 0.05f, 0.86f), _aluminumMat);

            Box(t, "Glass_Back", new Vector3(0f, 1.38f, -cz), new Vector3(0.82f, 1.40f, 0.02f), _boothGlassMat);
            Box(t, "Glass_Left", new Vector3(-cx, 1.38f, 0f), new Vector3(0.02f, 1.40f, 0.82f), _boothGlassMat);
            Box(t, "Glass_Right", new Vector3(cx, 1.38f, 0f), new Vector3(0.02f, 1.40f, 0.82f), _boothGlassMat);

            // Half-folded bifold front door leaf on the left side (inviting & readable silhouette)
            Box(t, "DoorFrame", new Vector3(-0.27f, 1.12f, cz), new Vector3(0.32f, 1.98f, 0.04f), _aluminumMat);
            Box(t, "DoorGlass", new Vector3(-0.27f, 1.34f, cz), new Vector3(0.24f, 1.32f, 0.02f), _boothGlassMat);
            Box(t, "DoorKick", new Vector3(-0.27f, 0.36f, cz), new Vector3(0.26f, 0.52f, 0.045f), _boothCrimsonMat);

            // Glowing backlit "PHONE" marquee header & stepped aluminum roof cap (y = 2.08..2.42)
            Box(t, "MarqueeGlow", new Vector3(0f, 2.20f, 0f), new Vector3(0.92f, 0.22f, 0.92f), _phoneMarqueeMat);
            Box(t, "MarqueeBandF", new Vector3(0f, 2.20f, 0.468f), new Vector3(0.68f, 0.06f, 0.015f), _boothCrimsonMat);
            Box(t, "MarqueeBandL", new Vector3(-0.468f, 2.20f, 0f), new Vector3(0.015f, 0.06f, 0.68f), _boothCrimsonMat);
            Box(t, "MarqueeBandR", new Vector3(0.468f, 2.20f, 0f), new Vector3(0.015f, 0.06f, 0.68f), _boothCrimsonMat);
            Box(t, "RoofRim", new Vector3(0f, 2.34f, 0f), new Vector3(1.06f, 0.08f, 1.06f), _boothCrimsonMat);
            Box(t, "RoofCrown", new Vector3(0f, 2.40f, 0f), new Vector3(0.86f, 0.06f, 0.86f), _aluminumMat);

            // Interior payphone box, shelf, yellow phone directory & handset
            Box(t, "Shelf", new Vector3(0f, 0.98f, -0.24f), new Vector3(0.76f, 0.05f, 0.34f), _aluminumMat);
            Box(t, "PhoneBook", new Vector3(0.18f, 1.035f, -0.23f), new Vector3(0.22f, 0.06f, 0.26f), _phoneBookMat);
            Box(t, "PayphoneBody", new Vector3(0f, 1.38f, -0.34f), new Vector3(0.28f, 0.48f, 0.16f), _darkSteelMat);
            Box(t, "PayphoneFace", new Vector3(0f, 1.42f, -0.255f), new Vector3(0.22f, 0.24f, 0.02f), _chromeMat);
            Box(t, "Handset", new Vector3(-0.16f, 1.40f, -0.29f), new Vector3(0.06f, 0.26f, 0.07f), _dumpsterLidMat);

            // Interior overhead warm bulb + dusk-responsive warm spill light
            Sph(t, "InteriorBulb", new Vector3(0f, 2.02f, 0f), new Vector3(0.18f, 0.10f, 0.18f), _warmBulbMat);
            AddDuskLight(t, "BoothGlowLight", new Vector3(0f, 1.92f, 0.08f),
                new Color(1.0f, 0.84f, 0.56f), 0.35f, 1.85f, 5.4f);
        }

        // ------------------------------------------------------------------ 3. Retro Newspaper Dispenser Boxes

        private void BuildRetroNewspaperBoxes()
        {
            Transform group = MakeGroup("MainStreet_NewspaperBoxes");
            // Grounded flush on sidewalks (y = 0.10), spaced clear of CD_NewsBox_HW & CD_CarWash_NewsA.
            BuildNewsCluster(group, "NewsCluster_Spur", new Vector3(21.4f, 0.10f, 23.58f), 0f,
                new[] { _newsCrimsonMat, _newsMustardMat });

            BuildNewsCluster(group, "NewsCluster_Hardware", new Vector3(38.0f, 0.10f, 23.58f), 0f,
                new[] { _newsCobaltMat, _newsCrimsonMat, _newsCreamMat });

            BuildNewsCluster(group, "NewsCluster_MotelNorth", new Vector3(19.5f, 0.10f, 36.42f), 180f,
                new[] { _newsForestMat, _newsMustardMat });

            BuildNewsCluster(group, "NewsCluster_BusStop", new Vector3(87.4f, 0.10f, 23.58f), 0f,
                new[] { _newsCrimsonMat, _newsCobaltMat });
        }

        private void BuildNewsCluster(Transform parent, string name, Vector3 pos, float yawDeg, Material[] boxMats)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            Transform t = go.transform;

            float spacing = 0.54f;
            float startX = -(boxMats.Length - 1) * spacing * 0.5f;
            for (int i = 0; i < boxMats.Length; i++)
            {
                BuildSingleNewsBox(t, "Box_" + i, new Vector3(startX + i * spacing, 0f, 0f), boxMats[i]);
            }
        }

        private void BuildSingleNewsBox(Transform parent, string name, Vector3 localPos, Material bodyMat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Transform t = go.transform;

            // Grounded iron pedestal base & column (y = 0..0.44)
            Box(t, "BasePlate", new Vector3(0f, 0.025f, 0f), new Vector3(0.42f, 0.05f, 0.36f), _castIronMat);
            Box(t, "Pedestal", new Vector3(0f, 0.24f, 0f), new Vector3(0.14f, 0.38f, 0.14f), _darkSteelMat);

            // Enameled cabinet body (y = 0.43..1.02)
            Box(t, "Cabinet", new Vector3(0f, 0.725f, 0f), new Vector3(0.46f, 0.59f, 0.38f), bodyMat);

            // Recessed front window + visible folded newspaper stack + chrome handle
            Box(t, "PaperStack", new Vector3(0f, 0.67f, 0.155f), new Vector3(0.32f, 0.34f, 0.06f), _paperMat);
            Box(t, "HeadlineBand", new Vector3(0f, 0.78f, 0.188f), new Vector3(0.28f, 0.06f, 0.01f), _castIronMat);
            Box(t, "FrontWindow", new Vector3(0f, 0.70f, 0.194f), new Vector3(0.36f, 0.38f, 0.015f), _boothGlassMat);
            Box(t, "ChromeHandle", new Vector3(0f, 0.94f, 0.21f), new Vector3(0.26f, 0.035f, 0.045f), _chromeMat);

            // Top coin-mechanism hood
            Box(t, "CoinHood", new Vector3(0f, 1.07f, -0.02f), new Vector3(0.44f, 0.11f, 0.30f), bodyMat);
            Box(t, "CoinFace", new Vector3(0.13f, 1.07f, 0.135f), new Vector3(0.10f, 0.08f, 0.02f), _chromeMat);
        }

        // ------------------------------------------------------------------ 4. Alley Dumpster Clusters & Warm Sodium Lamps

        private void BuildAlleyDumpsterClusters()
        {
            Transform group = MakeGroup("Ashford_AlleyDumpsterClusters");

            // 1. Spur-Hardware Alley (tucked against east wall x = 34.0, floor y = 0.105, walkway stays clear)
            BuildAlleyCluster(group, "AlleyCluster_SpurHardware",
                new Vector3(33.25f, 0.105f, 14.4f), -90f, _dumpsterGreenMat, true,
                new Vector3(33.92f, 3.25f, 14.4f), -90f);

            // 2. Rusty Spur West Service Alley (against west wall x = 5.8, ground y = 0.02)
            BuildAlleyCluster(group, "AlleyCluster_SpurWest",
                new Vector3(4.92f, 0.02f, 17.6f), -90f, _dumpsterBlueMat, false,
                new Vector3(5.76f, 3.35f, 17.6f), -90f);

            // 3. Car Wash East Service Alley (against east wall x = 90.0, south of Vape Lounge, ground y = 0.02)
            BuildAlleyCluster(group, "AlleyCluster_CarWashEast",
                new Vector3(90.88f, 0.02f, 11.8f), 90f, _dumpsterGreenMat, true,
                new Vector3(90.06f, 3.45f, 11.8f), 90f);

            // 4. Motel East Service Corner (against Motel east wall x = 44.2, ground y = 0.02)
            BuildAlleyCluster(group, "AlleyCluster_MotelEast",
                new Vector3(45.05f, 0.02f, 51.8f), 90f, _dumpsterBlueMat, false,
                new Vector3(44.24f, 2.95f, 51.8f), 90f);
        }

        private void BuildAlleyCluster(
            Transform parent, string name, Vector3 dumpsterPos, float yawDeg,
            Material bodyMat, bool includeOilDrum, Vector3 lampWallPos, float lampYawDeg)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = dumpsterPos;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            Transform t = go.transform;

            // 4 caster wheels grounded at y = 0..0.12
            Box(t, "Caster_FL", new Vector3(-0.62f, 0.06f, 0.36f), new Vector3(0.12f, 0.12f, 0.08f), _castIronMat);
            Box(t, "Caster_FR", new Vector3(0.62f, 0.06f, 0.36f), new Vector3(0.12f, 0.12f, 0.08f), _castIronMat);
            Box(t, "Caster_BL", new Vector3(-0.62f, 0.06f, -0.36f), new Vector3(0.12f, 0.12f, 0.08f), _castIronMat);
            Box(t, "Caster_BR", new Vector3(0.62f, 0.06f, -0.36f), new Vector3(0.12f, 0.12f, 0.08f), _castIronMat);

            // Heavy steel dumpster tub + forklift side channels + upper lip (y = 0.12..1.16)
            Box(t, "Tub", new Vector3(0f, 0.64f, 0f), new Vector3(1.52f, 1.04f, 0.96f), bodyMat);
            Box(t, "TopRim", new Vector3(0f, 1.15f, 0f), new Vector3(1.60f, 0.08f, 1.04f), _darkSteelMat);
            Box(t, "ForkPocket_L", new Vector3(-0.79f, 0.62f, 0f), new Vector3(0.08f, 0.18f, 0.72f), _darkSteelMat);
            Box(t, "ForkPocket_R", new Vector3(0.79f, 0.62f, 0f), new Vector3(0.08f, 0.18f, 0.72f), _darkSteelMat);

            // Split black plastic lids (left flat, right slightly propped ajar)
            Box(t, "Lid_Left", new Vector3(-0.39f, 1.22f, 0f), new Vector3(0.76f, 0.06f, 1.02f), _dumpsterLidMat);
            Prim(t, "Lid_RightAjar", PrimitiveType.Cube,
                new Vector3(0.39f, 1.27f, -0.04f), new Vector3(0.76f, 0.06f, 1.00f),
                Quaternion.Euler(-11f, 0f, 0f), _dumpsterLidMat);

            // Grounded storytelling clutter beside dumpster (trash bags + stacked cardboard + crate/drum)
            Sph(t, "TrashBag_A", new Vector3(-1.08f, 0.24f, 0.14f), new Vector3(0.46f, 0.48f, 0.44f), _trashBagMat);
            Sph(t, "TrashBag_B", new Vector3(-1.32f, 0.20f, -0.18f), new Vector3(0.40f, 0.40f, 0.38f), _trashBagMat);
            Box(t, "Cardboard_Bot", new Vector3(1.08f, 0.21f, 0.05f), new Vector3(0.48f, 0.42f, 0.44f), _cardboardMat);
            Prim(t, "Cardboard_Top", PrimitiveType.Cube,
                new Vector3(1.06f, 0.54f, 0.02f), new Vector3(0.38f, 0.26f, 0.36f),
                Quaternion.Euler(0f, 18f, 0f), _cardboardMat);

            if (includeOilDrum)
            {
                Cyl(t, "OilDrum", new Vector3(-1.06f, 0.44f, -0.34f), new Vector3(0.56f, 0.44f, 0.56f), _drumRustMat);
                Cyl(t, "OilDrum_RibA", new Vector3(-1.06f, 0.30f, -0.34f), new Vector3(0.59f, 0.02f, 0.59f), _castIronMat);
                Cyl(t, "OilDrum_RibB", new Vector3(-1.06f, 0.58f, -0.34f), new Vector3(0.59f, 0.02f, 0.59f), _castIronMat);
            }
            else
            {
                Box(t, "WoodCrate", new Vector3(-1.12f, 0.27f, -0.32f), new Vector3(0.58f, 0.54f, 0.54f), _crateWoodMat);
            }

            // Wall-mounted warm sodium-vapor gooseneck alley lamp
            BuildSodiumAlleyLamp(parent, name + "_SodiumLamp", lampWallPos, lampYawDeg);
        }

        private void BuildSodiumAlleyLamp(Transform parent, string name, Vector3 wallPos, float yawDeg)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = wallPos;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            Transform t = go.transform;

            // Wall mounting plate + curved gooseneck conduit + enamel hood
            Box(t, "WallPlate", new Vector3(0f, 0f, 0f), new Vector3(0.18f, 0.22f, 0.06f), _castIronMat);
            Box(t, "ArmOut", new Vector3(0f, 0.06f, 0.34f), new Vector3(0.05f, 0.05f, 0.68f), _darkSteelMat);
            Box(t, "ArmDrop", new Vector3(0f, -0.06f, 0.66f), new Vector3(0.05f, 0.22f, 0.05f), _darkSteelMat);
            Cyl(t, "ReflectorShade", new Vector3(0f, -0.18f, 0.66f), new Vector3(0.42f, 0.08f, 0.42f), _darkSteelMat);
            Sph(t, "SodiumBulb", new Vector3(0f, -0.25f, 0.66f), new Vector3(0.18f, 0.14f, 0.18f), _sodiumGlowMat);

            AddDuskLight(t, "SodiumPointLight", new Vector3(0f, -0.45f, 0.72f),
                new Color(1.0f, 0.60f, 0.20f), 0.40f, 2.35f, 8.8f);
        }

        // ------------------------------------------------------------------ 5A. Rooftop Wooden Water Towers

        private void BuildRooftopWaterTowers()
        {
            Transform group = MakeGroup("Ashford_RooftopWaterTowers");
            // Grounded flush on Hardware_Roof (topY = 5.345) and CarWash_Body roof (topY = 5.60)
            BuildWoodenWaterTower(group, "WaterTower_Hardware", new Vector3(52.5f, 5.345f, 15.5f), 12f);
            BuildWoodenWaterTower(group, "WaterTower_CarWash", new Vector3(83.2f, 5.60f, 13.8f), -18f);
        }

        private void BuildWoodenWaterTower(Transform parent, string name, Vector3 roofBasePos, float yawDeg)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = roofBasePos;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            Transform t = go.transform;

            // 4 concrete anchor pads & dark-steel trestle legs (y = 0..2.20)
            float legOff = 0.92f;
            Vector2[] corners =
            {
                new Vector2(-legOff, -legOff),
                new Vector2(legOff, -legOff),
                new Vector2(legOff, legOff),
                new Vector2(-legOff, legOff)
            };
            for (int i = 0; i < corners.Length; i++)
            {
                float cx = corners[i].x;
                float cz = corners[i].y;
                Box(t, "Pad_" + i, new Vector3(cx, 0.08f, cz), new Vector3(0.42f, 0.16f, 0.42f), _concreteMat);
                Box(t, "Leg_" + i, new Vector3(cx, 1.14f, cz), new Vector3(0.16f, 2.12f, 0.16f), _darkSteelMat);
            }

            // Horizontal trestle ties & diagonal X-bracing
            Box(t, "TieN", new Vector3(0f, 1.12f, legOff), new Vector3(legOff * 2f, 0.10f, 0.10f), _darkSteelMat);
            Box(t, "TieS", new Vector3(0f, 1.12f, -legOff), new Vector3(legOff * 2f, 0.10f, 0.10f), _darkSteelMat);
            Box(t, "TieE", new Vector3(legOff, 1.12f, 0f), new Vector3(0.10f, 0.10f, legOff * 2f), _darkSteelMat);
            Box(t, "TieW", new Vector3(-legOff, 1.12f, 0f), new Vector3(0.10f, 0.10f, legOff * 2f), _darkSteelMat);

            Prim(t, "BraceF_A", PrimitiveType.Cube, new Vector3(0f, 1.12f, legOff),
                new Vector3(2.50f, 0.07f, 0.07f), Quaternion.Euler(0f, 0f, 44f), _castIronMat);
            Prim(t, "BraceF_B", PrimitiveType.Cube, new Vector3(0f, 1.12f, legOff),
                new Vector3(2.50f, 0.07f, 0.07f), Quaternion.Euler(0f, 0f, -44f), _castIronMat);
            Prim(t, "BraceR_A", PrimitiveType.Cube, new Vector3(0f, 1.12f, -legOff),
                new Vector3(2.50f, 0.07f, 0.07f), Quaternion.Euler(0f, 0f, 44f), _castIronMat);
            Prim(t, "BraceR_B", PrimitiveType.Cube, new Vector3(0f, 1.12f, -legOff),
                new Vector3(2.50f, 0.07f, 0.07f), Quaternion.Euler(0f, 0f, -44f), _castIronMat);

            // Central iron standpipe running straight into the roof + support deck
            Cyl(t, "RiserPipe", new Vector3(0f, 1.12f, 0f), new Vector3(0.32f, 1.12f, 0.32f), _castIronMat);
            Box(t, "DeckA", new Vector3(0f, 2.24f, 0f), new Vector3(2.65f, 0.16f, 2.65f), _darkSteelMat);
            Cyl(t, "TankFloor", new Vector3(0f, 2.38f, 0f), new Vector3(2.72f, 0.08f, 2.72f), _cedarWoodMat);

            // Weathered cedar-stave wooden tank (y = 2.42..4.92) + 4 iron tension hoops
            Cyl(t, "WoodenTank", new Vector3(0f, 3.67f, 0f), new Vector3(2.56f, 1.25f, 2.56f), _cedarWoodMat);
            float[] hoopY = { 2.72f, 3.25f, 3.85f, 4.48f };
            for (int h = 0; h < hoopY.Length; h++)
            {
                Cyl(t, "IronHoop_" + h, new Vector3(0f, hoopY[h], 0f), new Vector3(2.63f, 0.035f, 2.63f), _castIronMat);
            }

            // Stepped conical dark-shingle roof cap + finial spire + red aviation beacon
            Cyl(t, "RoofCap_0", new Vector3(0f, 5.02f, 0f), new Vector3(2.88f, 0.12f, 2.88f), _shingleDarkMat);
            Cyl(t, "RoofCap_1", new Vector3(0f, 5.26f, 0f), new Vector3(2.12f, 0.14f, 2.12f), _shingleDarkMat);
            Cyl(t, "RoofCap_2", new Vector3(0f, 5.52f, 0f), new Vector3(1.32f, 0.14f, 1.32f), _shingleDarkMat);
            Cyl(t, "RoofCap_3", new Vector3(0f, 5.76f, 0f), new Vector3(0.58f, 0.12f, 0.58f), _shingleDarkMat);
            Cyl(t, "Finial", new Vector3(0f, 6.10f, 0f), new Vector3(0.08f, 0.30f, 0.08f), _castIronMat);
            Sph(t, "BeaconBulb", new Vector3(0f, 6.44f, 0f), new Vector3(0.18f, 0.18f, 0.18f), _beaconRedMat);

            // Side iron access ladder grounded at roof (y = 0..4.95)
            float lx = 1.34f;
            Box(t, "LadderRail_A", new Vector3(lx, 2.48f, -0.20f), new Vector3(0.05f, 4.96f, 0.05f), _castIronMat);
            Box(t, "LadderRail_B", new Vector3(lx, 2.48f, 0.20f), new Vector3(0.05f, 4.96f, 0.05f), _castIronMat);
            for (int r = 0; r < 12; r++)
            {
                Box(t, "LadderRung_" + r, new Vector3(lx, 0.35f + r * 0.40f, 0f), new Vector3(0.04f, 0.035f, 0.42f), _castIronMat);
            }
        }

        // ------------------------------------------------------------------ 5B. Neon Motel Rooftop Accents

        private void BuildNeonMotelRooftopAccents()
        {
            Transform group = MakeGroup("Ashford_MotelRooftopNeon");
            // Motel_Roof spans x = 3.8..44.2, z = 49.6..56.2, topY = 3.545 (faces -Z toward Main St).
            const float roofY = 3.545f;

            // 1. Hero rooftop steel-truss "MOTEL / VACANCY" neon crown sign
            GameObject signGo = new GameObject("MotelRoof_CrownSign");
            signGo.transform.SetParent(group, false);
            signGo.transform.position = new Vector3(24.0f, roofY, 50.25f);
            Transform s = signGo.transform;

            // Steel A-frame legs & rear diagonal braces grounded flush on roofY
            float[] legX = { -3.2f, 0f, 3.2f };
            for (int i = 0; i < legX.Length; i++)
            {
                Box(s, "TrussFoot_" + i, new Vector3(legX[i], 0.05f, 0f), new Vector3(0.38f, 0.10f, 0.46f), _castIronMat);
                Box(s, "TrussLeg_" + i, new Vector3(legX[i], 1.48f, 0f), new Vector3(0.14f, 2.86f, 0.14f), _darkSteelMat);
                Prim(s, "TrussBrace_" + i, PrimitiveType.Cube,
                    new Vector3(legX[i], 1.15f, 0.85f), new Vector3(0.10f, 2.55f, 0.10f),
                    Quaternion.Euler(-34f, 0f, 0f), _darkSteelMat);
            }

            // Main sign backboard + coral/amber neon tube bars (facing -Z toward Main St)
            Box(s, "SignBackboard", new Vector3(0f, 2.18f, -0.06f), new Vector3(8.60f, 1.56f, 0.22f), _darkSteelMat);
            Box(s, "SignTrimTop", new Vector3(0f, 2.98f, -0.06f), new Vector3(8.84f, 0.10f, 0.28f), _aluminumMat);
            Box(s, "SignTrimBot", new Vector3(0f, 1.38f, -0.06f), new Vector3(8.84f, 0.10f, 0.28f), _aluminumMat);

            // Neon tubes on front (-Z) face
            Box(s, "NeonBorder_Top", new Vector3(0f, 2.82f, -0.20f), new Vector3(8.20f, 0.08f, 0.06f), _neonCoralMat);
            Box(s, "NeonBorder_Bot", new Vector3(0f, 1.54f, -0.20f), new Vector3(8.20f, 0.08f, 0.06f), _neonCoralMat);
            Box(s, "NeonBorder_L", new Vector3(-4.06f, 2.18f, -0.20f), new Vector3(0.08f, 1.34f, 0.06f), _neonCoralMat);
            Box(s, "NeonBorder_R", new Vector3(4.06f, 2.18f, -0.20f), new Vector3(0.08f, 1.34f, 0.06f), _neonCoralMat);

            // Stylized neon letter-block cadence ("M O T E L" visual rhythm in warm amber)
            float[] letterX = { -2.85f, -1.42f, 0f, 1.42f, 2.85f };
            for (int i = 0; i < letterX.Length; i++)
            {
                Box(s, "MotelGlyph_" + i, new Vector3(letterX[i], 2.18f, -0.21f), new Vector3(0.92f, 0.68f, 0.06f), _neonAmberMat);
                Box(s, "MotelGlyphCut_" + i, new Vector3(letterX[i], 2.18f, -0.225f), new Vector3(0.42f, 0.30f, 0.04f), _darkSteelMat);
            }

            // Mid-century 4-point neon starburst crest above the center of the sign
            Box(s, "StarMast", new Vector3(0f, 3.38f, -0.06f), new Vector3(0.10f, 0.72f, 0.10f), _aluminumMat);
            Prim(s, "StarVert", PrimitiveType.Cube, new Vector3(0f, 3.86f, -0.14f), new Vector3(0.14f, 1.05f, 0.07f), Quaternion.identity, _neonAmberMat);
            Prim(s, "StarHoriz", PrimitiveType.Cube, new Vector3(0f, 3.86f, -0.14f), new Vector3(1.05f, 0.14f, 0.07f), Quaternion.identity, _neonAmberMat);
            Prim(s, "StarDiagA", PrimitiveType.Cube, new Vector3(0f, 3.86f, -0.14f), new Vector3(0.76f, 0.09f, 0.07f), Quaternion.Euler(0f, 0f, 45f), _neonCoralMat);
            Prim(s, "StarDiagB", PrimitiveType.Cube, new Vector3(0f, 3.86f, -0.14f), new Vector3(0.76f, 0.09f, 0.07f), Quaternion.Euler(0f, 0f, -45f), _neonCoralMat);

            // Suspended lower "VACANCY" neon sub-box (gently hums/flickers in Update)
            Box(s, "VacancyBox", new Vector3(0f, 0.86f, -0.08f), new Vector3(3.10f, 0.56f, 0.18f), _darkSteelMat);
            Box(s, "VacancyTube_Top", new Vector3(0f, 1.08f, -0.20f), new Vector3(2.86f, 0.06f, 0.06f), _vacancyFlickerMat);
            Box(s, "VacancyTube_Mid", new Vector3(0f, 0.86f, -0.20f), new Vector3(2.42f, 0.14f, 0.06f), _vacancyFlickerMat);
            Box(s, "VacancyTube_Bot", new Vector3(0f, 0.64f, -0.20f), new Vector3(2.86f, 0.06f, 0.06f), _vacancyFlickerMat);

            // Subtle dusk/night neon wash lights over the Motel rooftop sign
            AddDuskLight(s, "MotelNeonLight_Coral", new Vector3(-2.6f, 2.15f, -1.15f),
                new Color(1.0f, 0.36f, 0.30f), 0.30f, 2.10f, 9.5f);
            AddDuskLight(s, "MotelNeonLight_Cyan", new Vector3(2.6f, 1.65f, -1.15f),
                new Color(0.24f, 0.88f, 0.96f), 0.25f, 1.90f, 9.0f);

            // 2. Continuous dual-tone neon parapet accent strips along the full Motel roofline
            Box(group, "MotelParapet_TubeCoral", new Vector3(24.0f, roofY + 0.12f, 49.68f), new Vector3(38.8f, 0.07f, 0.07f), _neonCoralMat);
            Box(group, "MotelParapet_TubeCyan", new Vector3(24.0f, roofY + 0.26f, 49.68f), new Vector3(38.8f, 0.06f, 0.06f), _neonCyanMat);

            // 3. Twin mid-century corner accent pylons at west & east ends of Motel_Roof
            BuildMotelCornerPylon(group, "MotelPylon_West", new Vector3(4.8f, roofY, 50.05f), 14f);
            BuildMotelCornerPylon(group, "MotelPylon_East", new Vector3(43.2f, roofY, 50.05f), -14f);
        }

        private void BuildMotelCornerPylon(Transform parent, string name, Vector3 basePos, float tiltZDeg)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = basePos;
            Transform t = go.transform;

            Box(t, "Base", new Vector3(0f, 0.07f, 0f), new Vector3(0.54f, 0.14f, 0.54f), _concreteMat);
            Prim(t, "Fin", PrimitiveType.Cube, new Vector3(0f, 1.05f, 0f),
                new Vector3(0.16f, 2.00f, 0.42f), Quaternion.Euler(0f, 0f, tiltZDeg), _darkSteelMat);
            Prim(t, "NeonStripe", PrimitiveType.Cube, new Vector3(0f, 1.05f, -0.23f),
                new Vector3(0.08f, 1.82f, 0.06f), Quaternion.Euler(0f, 0f, tiltZDeg), _neonCyanMat);
            Sph(t, "CapGlow", new Vector3(-Mathf.Sin(tiltZDeg * Mathf.Deg2Rad) * 1.05f, 2.10f, 0f),
                new Vector3(0.26f, 0.26f, 0.26f), _neonAmberMat);
        }

        // ------------------------------------------------------------------ Dusk Lighting & Subtle Neon Flicker

        private void UpdateDuskLighting(bool force)
        {
            if (_rig == null && Time.time >= _nextRigCheckTime)
            {
                _nextRigCheckTime = Time.time + 2f;
                _rig = FindAnyObjectByType<DayNightLightingRig>();
            }

            float nightFactor = 0.72f; // Warm default dusk ambiance if no lighting rig is present
            if (_rig != null)
            {
                float p = _rig.TimeOfDay01;
                // Smooth dusk-to-night ramp: bright dusk/night (p < 0.22 or p > 0.68), subtle by day
                if (p >= 0.68f) nightFactor = Mathf.Clamp01((p - 0.68f) / 0.14f);
                else if (p <= 0.22f) nightFactor = 1f - Mathf.Clamp01((p - 0.10f) / 0.12f);
                else nightFactor = 0.12f;
            }

            if (!force && Mathf.Abs(nightFactor - _lastAppliedNightFactor) < 0.01f) return;
            _lastAppliedNightFactor = nightFactor;

            for (int i = 0; i < _duskLights.Count; i++)
            {
                DynamicLightEntry entry = _duskLights[i];
                if (entry.Light != null)
                {
                    entry.Light.intensity = Mathf.Lerp(entry.DayIntensity, entry.NightIntensity, nightFactor);
                }
            }
        }

        private void UpdateVacancyFlicker()
        {
            if (_vacancyFlickerMat == null) return;
            float t = Time.time;
            // Gentle 60Hz-style vintage neon hum + occasional subtle micro-dip
            float hum = 0.94f + 0.06f * Mathf.Sin(t * 7.4f);
            float cycle = t % 6.5f;
            float dip = (cycle > 5.85f && cycle < 5.98f) ? 0.42f : 1.0f;
            float gain = hum * dip;

            if (_vacancyFlickerMat.HasProperty(EmissionColorId))
            {
                _vacancyFlickerMat.SetColor(EmissionColorId, VacancyEmissionColor * gain);
            }
            if (_vacancyFlickerMat.HasProperty(BaseColorId))
            {
                _vacancyFlickerMat.SetColor(BaseColorId, VacancyBaseColor * (0.65f + 0.35f * gain));
            }
        }

        // ------------------------------------------------------------------ Helpers (Zero Colliders Guaranteed)

        private Transform MakeGroup(string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        private void AddDuskLight(Transform parent, string name, Vector3 localPos, Color color,
            float dayIntensity, float nightIntensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = nightIntensity;
            l.range = range;
            l.shadows = LightShadows.None;
            _duskLights.Add(new DynamicLightEntry
            {
                Light = l,
                DayIntensity = dayIntensity,
                NightIntensity = nightIntensity
            });
        }

        private Material MakeLit(Shader shader, Color color, float metallic, float smoothness)
        {
            Material m = new Material(shader);
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, color);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            _ownedMaterials.Add(m);
            return m;
        }

        private Material MakeGlass(Shader shader, Color color, float smoothness)
        {
            Material m = new Material(shader);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, color);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            _ownedMaterials.Add(m);
            return m;
        }

        private Material MakeGlow(Shader shader, Color baseCol, Color emCol)
        {
            Material m = new Material(shader);
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, baseCol);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, baseCol);
            if (m.HasProperty(EmissionColorId))
            {
                m.SetColor(EmissionColorId, emCol);
                m.EnableKeyword("_EMISSION");
            }
            _ownedMaterials.Add(m);
            return m;
        }

        private static void Box(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            Prim(parent, name, PrimitiveType.Cube, localPos, scale, Quaternion.identity, mat);
        }

        private static void Cyl(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            Prim(parent, name, PrimitiveType.Cylinder, localPos, scale, Quaternion.identity, mat);
        }

        private static void Sph(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            Prim(parent, name, PrimitiveType.Sphere, localPos, scale, Quaternion.identity, mat);
        }

        private static void Prim(Transform parent, string name, PrimitiveType type,
            Vector3 localPos, Vector3 scale, Quaternion localRot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;

            // Zero walkway colliders: strip every primitive collider immediately.
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                col.enabled = false;
                Destroy(col);
            }

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null)
            {
                r.sharedMaterial = mat;
            }
        }
    }
}
