using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// AAA Cinematic Atmosphere, Filmic Post-Processing &amp; Dynamic Weather Director for Underlord
    /// (self-bootstraps on City_* scenes without touching any baked lighting or scene YAML):
    ///   1. Runtime URP Global Volume (ACES Filmic Tonemapping, dynamic Bloom halation for neon &amp;
    ///      practicals, time-of-day Split Toning + Color Grading, and subtle Heat-reactive Vignette).
    ///   2. Dynamic Atmospheric Fog (RenderSettings.fogColor / fogDensity) smoothly interpolating
    ///      Dawn peach mist -&gt; Noon crisp haze -&gt; Dusk amber-indigo -&gt; Night noir teal -&gt; Rain mist.
    ///   3. Indoor-aware Dynamic Rain ParticleSystem (raycasts upward from camera so rain never falls
    ///      inside interiors) + drifting Golden Sunlit Dust Motes / Night Fireflies.
    ///   4. Soft Volumetric Light Cones under Main Street lamps that fade in smoothly at dusk/night
    ///      and intensify during misty rain.
    ///   5. Optional [F6] weather preview toggle (Auto / Clear / Golden Haze / Rainstorm).
    /// </summary>
    public sealed class CinematicAtmosphereDirector : MonoBehaviour
    {
        public enum WeatherOverrideMode
        {
            Auto = 0,
            Clear = 1,
            Rainstorm = 2,
            NoirMist = 3
        }

        public static CinematicAtmosphereDirector Instance { get; private set; }

        private Volume _volume;
        private VolumeProfile _profile;
        private Tonemapping _tonemapping;
        private Bloom _bloom;
        private ColorAdjustments _colorAdjust;
        private SplitToning _splitToning;
        private Vignette _vignette;

        private ParticleSystem _rainPs;
        private ParticleSystem _motesPs;
        private Material _rainMat;
        private Material _motesMat;
        private Material _coneMat;
        private readonly List<Renderer> _lampCones = new List<Renderer>();
        private MaterialPropertyBlock _coneMpb;

        private DayNightLightingRig _rig;
        private WeatherOverrideMode _weatherMode = WeatherOverrideMode.Auto;
        private float _rainIntensity;
        private float _smoothIndoor;
        private float _nextEnvCheck;
        private bool _isIndoors;
        private string _toastText = "";
        private float _toastTimer;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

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
            GameObject go = new GameObject("CinematicAtmosphereDirector");
            go.AddComponent<CinematicAtmosphereDirector>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _coneMpb = new MaterialPropertyBlock();
        }

        private void Start()
        {
            _rig = FindAnyObjectByType<DayNightLightingRig>();
            EnableCameraPostProcessing();
            BuildPostProcessingVolume();
            BuildWeatherParticles();
            BuildStreetlampVolumetricCones();
            ApplyAtmosphere(1f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_profile != null) Destroy(_profile);
            if (_rainMat != null) Destroy(_rainMat);
            if (_motesMat != null) Destroy(_motesMat);
            if (_coneMat != null) Destroy(_coneMat);
        }

        // ------------------------------------------------------------------ 1. URP Filmic Post-FX

        private static void EnableCameraPostProcessing()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            UniversalAdditionalCameraData uacd = cam.GetComponent<UniversalAdditionalCameraData>();
            if (uacd != null) uacd.renderPostProcessing = true;
        }

        private void BuildPostProcessingVolume()
        {
            GameObject volGo = new GameObject("AAA_PostFX_Volume");
            volGo.transform.SetParent(transform, false);
            _volume = volGo.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 60f;
            _volume.weight = 1f;

            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _volume.sharedProfile = _profile;

            _tonemapping = _profile.Add<Tonemapping>(true);
            _tonemapping.mode.overrideState = true;
            _tonemapping.mode.value = TonemappingMode.ACES;

            _bloom = _profile.Add<Bloom>(true);
            _bloom.threshold.overrideState = true;
            _bloom.threshold.value = 0.92f;
            _bloom.intensity.overrideState = true;
            _bloom.intensity.value = 0.42f;
            _bloom.scatter.overrideState = true;
            _bloom.scatter.value = 0.68f;
            _bloom.tint.overrideState = true;
            _bloom.tint.value = new Color(1f, 0.94f, 0.86f, 1f);

            _colorAdjust = _profile.Add<ColorAdjustments>(true);
            _colorAdjust.postExposure.overrideState = true;
            _colorAdjust.postExposure.value = 0.08f;
            _colorAdjust.contrast.overrideState = true;
            _colorAdjust.contrast.value = 12f;
            _colorAdjust.saturation.overrideState = true;
            _colorAdjust.saturation.value = 8f;

            _splitToning = _profile.Add<SplitToning>(true);
            _splitToning.shadows.overrideState = true;
            _splitToning.highlights.overrideState = true;
            _splitToning.balance.overrideState = true;
            _splitToning.balance.value = -10f;

            _vignette = _profile.Add<Vignette>(true);
            _vignette.color.overrideState = true;
            _vignette.color.value = new Color(0.03f, 0.03f, 0.05f, 1f);
            _vignette.intensity.overrideState = true;
            _vignette.intensity.value = 0.20f;
            _vignette.smoothness.overrideState = true;
            _vignette.smoothness.value = 0.48f;
        }

        // ------------------------------------------------------------------ 2. Rain & Dust Motes

        private void BuildWeatherParticles()
        {
            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particleShader == null) particleShader = Shader.Find("Particles/Standard Unlit");
            if (particleShader == null) particleShader = Shader.Find("Sprites/Default");

            // Rain streak particle system
            GameObject rainGo = new GameObject("AAA_DynamicRain");
            rainGo.transform.SetParent(transform, false);
            _rainPs = rainGo.AddComponent<ParticleSystem>();
            var main = _rainPs.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = 900;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(18f, 24f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.045f);
            main.startColor = new Color(0.76f, 0.84f, 0.96f, 0.36f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = _rainPs.emission;
            em.rateOverTime = 0f;

            var shape = _rainPs.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 1f, 26f);

            var vel = _rainPs.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(1.8f);
            vel.y = new ParticleSystem.MinMaxCurve(-22f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.8f);

            ParticleSystemRenderer rainRend = rainGo.GetComponent<ParticleSystemRenderer>();
            rainRend.renderMode = ParticleSystemRenderMode.Stretch;
            rainRend.lengthScale = 6.5f;
            rainRend.velocityScale = 0.04f;
            if (particleShader != null)
            {
                _rainMat = MakeTransparentParticleMat(particleShader, new Color(0.78f, 0.86f, 0.98f, 0.38f));
                rainRend.sharedMaterial = _rainMat;
            }

            // Floating sunlit dust motes / evening fireflies
            GameObject motesGo = new GameObject("AAA_AtmosphereMotes");
            motesGo.transform.SetParent(transform, false);
            _motesPs = motesGo.AddComponent<ParticleSystem>();
            var mm = _motesPs.main;
            mm.loop = true;
            mm.playOnAwake = true;
            mm.maxParticles = 140;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(4.0f, 7.5f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.075f);
            mm.startColor = new Color(1f, 0.88f, 0.56f, 0.42f);
            mm.simulationSpace = ParticleSystemSimulationSpace.World;

            var mem = _motesPs.emission;
            mem.rateOverTime = 16f;

            var mshape = _motesPs.shape;
            mshape.shapeType = ParticleSystemShapeType.Box;
            mshape.scale = new Vector3(18f, 4.5f, 18f);

            var colLife = _motesPs.colorOverLifetime;
            colLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = g;

            ParticleSystemRenderer motesRend = motesGo.GetComponent<ParticleSystemRenderer>();
            if (particleShader != null)
            {
                _motesMat = MakeTransparentParticleMat(particleShader, new Color(1f, 0.88f, 0.56f, 0.48f));
                motesRend.sharedMaterial = _motesMat;
            }
        }

        private static Material MakeTransparentParticleMat(Shader shader, Color col)
        {
            Material m = new Material(shader);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            m.renderQueue = 3100;
            return m;
        }

        // ------------------------------------------------------------------ 3. Volumetric Streetlamp Cones

        private void BuildStreetlampVolumetricCones()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            if (unlit == null) return;

            _coneMat = new Material(unlit);
            if (_coneMat.HasProperty("_Surface")) _coneMat.SetFloat("_Surface", 1f);
            if (_coneMat.HasProperty("_SrcBlend")) _coneMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (_coneMat.HasProperty("_DstBlend")) _coneMat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (_coneMat.HasProperty("_ZWrite")) _coneMat.SetFloat("_ZWrite", 0f);
            _coneMat.renderQueue = 3050;

            Light[] allLights = FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            int added = 0;
            for (int i = 0; i < allLights.Length && added < 18; i++)
            {
                Light l = allLights[i];
                if (l == null || l.type != LightType.Point) continue;
                string n = l.name ?? "";
                bool isStreetLamp = n.IndexOf("Street", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Lamp", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Walkway", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!isStreetLamp || l.transform.position.y < 2.2f) continue;

                GameObject cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Collider col = cone.GetComponent<Collider>();
                if (col != null) Destroy(col);
                cone.name = "VolumetricHalo_" + added;
                cone.transform.SetParent(transform, false);
                float h = Mathf.Clamp(l.transform.position.y - 0.15f, 1.5f, 4.8f);
                cone.transform.position = new Vector3(l.transform.position.x, l.transform.position.y - h * 0.5f, l.transform.position.z);
                cone.transform.localScale = new Vector3(1.65f, h * 0.5f, 1.65f);

                Renderer r = cone.GetComponent<Renderer>();
                r.sharedMaterial = _coneMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                _lampCones.Add(r);
                added++;
            }
        }

        // ------------------------------------------------------------------ Update Loop

        private void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f) _toastText = "";
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F6))
            {
                _weatherMode = (WeatherOverrideMode)(((int)_weatherMode + 1) % 4);
                _toastText = "Atmosphere Weather: " + _weatherMode;
                _toastTimer = 2.4f;
            }
#endif

            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 cp = cam.transform.position;
                if (_rainPs != null) _rainPs.transform.position = new Vector3(cp.x, cp.y + 11f, cp.z);
                if (_motesPs != null) _motesPs.transform.position = new Vector3(cp.x, cp.y + 1.4f, cp.z);

                if (Time.unscaledTime >= _nextEnvCheck)
                {
                    _nextEnvCheck = Time.unscaledTime + 0.25f;
                    // Raycast straight up from camera: hitting a ceiling within 8 m means player is indoors.
                    _isIndoors = Physics.Raycast(cp + Vector3.up * 0.2f, Vector3.up, 8.5f);
                }
            }

            ApplyAtmosphere(Time.unscaledDeltaTime);
        }

        private void ApplyAtmosphere(float dt)
        {
            float t = _rig != null ? _rig.TimeOfDay01 : 0.30f;
            // Normalized night factor: 1 at midnight (0.0 / 1.0), 0 at noon (0.50), ~0.45 at dusk (0.30 / 0.78)
            float noonDist = Mathf.Abs(t - 0.50f) * 2f; // 0 at noon, 1 at midnight
            float night01 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((noonDist - 0.22f) / 0.65f));
            float duskPeak = Mathf.Exp(-Mathf.Pow((t - 0.28f) / 0.11f, 2f)) + Mathf.Exp(-Mathf.Pow((t - 0.76f) / 0.11f, 2f));
            duskPeak = Mathf.Clamp01(duskPeak);

            // Target rain intensity from WeatherMood or manual [F6] override
            float targetRain = 0f;
            float extraMist = 0f;
            switch (_weatherMode)
            {
                case WeatherOverrideMode.Clear:
                    targetRain = 0f;
                    break;
                case WeatherOverrideMode.Rainstorm:
                    targetRain = 1f;
                    extraMist = 0.0045f;
                    break;
                case WeatherOverrideMode.NoirMist:
                    targetRain = 0.18f;
                    extraMist = 0.0060f;
                    break;
                default:
                    float drizzle = WeatherMood.Drizzle(Time.time, WeatherMood.DefaultDrizzleSeed);
                    targetRain = Mathf.Clamp01((drizzle - 0.45f) * 1.8f);
                    extraMist = targetRain * 0.0035f;
                    break;
            }

            _rainIntensity = Mathf.MoveTowards(_rainIntensity, targetRain, dt * 0.45f);
            _smoothIndoor = Mathf.MoveTowards(_smoothIndoor, _isIndoors ? 1f : 0f, dt * 2.5f);

            // City heat tension (0..1)
            float heat01 = 0f;
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State != null && gm.State.player != null && gm.Config != null && gm.Config.heatMax > 0)
            {
                CityState city = gm.State.FindCity(gm.State.player.currentCityId);
                if (city != null) heat01 = Mathf.Clamp01((float)city.heat / gm.Config.heatMax);
            }

            // 1. Dynamic Atmospheric Fog
            Color dayFog = new Color(0.68f, 0.75f, 0.84f, 1f);
            Color duskFog = new Color(0.46f, 0.30f, 0.34f, 1f);
            Color nightFog = new Color(0.08f, 0.11f, 0.18f, 1f);
            Color rainFog = new Color(0.18f, 0.22f, 0.28f, 1f);

            Color fogCol = Color.Lerp(dayFog, nightFog, night01);
            fogCol = Color.Lerp(fogCol, duskFog, duskPeak * 0.75f);
            fogCol = Color.Lerp(fogCol, rainFog, _rainIntensity * 0.65f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogCol;
            float baseFogDensity = Mathf.Lerp(0.0028f, 0.0076f, night01) + duskPeak * 0.0014f + extraMist;
            // Slightly clearer fog indoors so interiors stay crisp
            RenderSettings.fogDensity = Mathf.Lerp(baseFogDensity, baseFogDensity * 0.45f, _smoothIndoor);

            // 2. Dynamic URP Filmic Post-FX Grading
            if (_bloom != null)
            {
                _bloom.intensity.value = Mathf.Lerp(0.26f, 0.56f, night01) + duskPeak * 0.10f + _rainIntensity * 0.08f;
                _bloom.tint.value = Color.Lerp(new Color(1f, 0.94f, 0.82f, 1f), new Color(0.86f, 0.92f, 1f, 1f), night01 * 0.5f);
            }
            if (_colorAdjust != null)
            {
                _colorAdjust.contrast.value = Mathf.Lerp(10f, 16f, night01) + heat01 * 5f;
                _colorAdjust.saturation.value = Mathf.Lerp(9f, 4f, night01) - _rainIntensity * 7f;
                _colorAdjust.postExposure.value = Mathf.Lerp(0.08f, 0.02f, night01) - _rainIntensity * 0.05f;
            }
            if (_splitToning != null)
            {
                Color shadowDay = new Color(0.42f, 0.48f, 0.58f, 1f);
                Color shadowNight = new Color(0.24f, 0.34f, 0.50f, 1f);
                Color highDay = new Color(1f, 0.93f, 0.80f, 1f);
                Color highDusk = new Color(1f, 0.72f, 0.44f, 1f);
                Color highNight = new Color(1f, 0.82f, 0.56f, 1f);

                _splitToning.shadows.value = Color.Lerp(shadowDay, shadowNight, night01);
                Color hi = Color.Lerp(highDay, highNight, night01);
                hi = Color.Lerp(hi, highDusk, duskPeak * 0.7f);
                _splitToning.highlights.value = hi;
            }
            if (_vignette != null)
            {
                _vignette.intensity.value = Mathf.Lerp(0.16f, 0.27f, night01) + heat01 * 0.10f;
            }

            // 3. Rain & Dust Motes Emission (zero rain indoors)
            if (_rainPs != null)
            {
                var em = _rainPs.emission;
                em.rateOverTime = _rainIntensity * (1f - _smoothIndoor) * 420f;
            }
            if (_motesPs != null)
            {
                var mem = _motesPs.emission;
                mem.rateOverTime = Mathf.Lerp(14f, 22f, duskPeak + night01 * 0.5f) * (1f - _rainIntensity * 0.75f);
            }

            // 4. Volumetric Streetlamp Cones (fade in at dusk/night, boost in mist/rain)
            float coneAlpha = Mathf.Clamp01((night01 * 0.85f + duskPeak * 0.50f) * (0.065f + _rainIntensity * 0.055f));
            Color coneCol = new Color(1f, 0.78f, 0.44f, coneAlpha);
            for (int i = 0; i < _lampCones.Count; i++)
            {
                Renderer r = _lampCones[i];
                if (r == null) continue;
                r.enabled = coneAlpha > 0.004f;
                if (!r.enabled) continue;
                r.GetPropertyBlock(_coneMpb);
                _coneMpb.SetColor(BaseColorId, coneCol);
                _coneMpb.SetColor(ColorId, coneCol);
                r.SetPropertyBlock(_coneMpb);
            }
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(_toastText)) return;
            float w = 290f;
            Rect r = new Rect((Screen.width - w) * 0.5f, 18f, w, 30f);
            GUI.color = new Color(0.06f, 0.06f, 0.08f, 0.86f);
            GUI.Box(r, "");
            GUI.color = new Color(1f, 0.86f, 0.48f, 1f);
            GUI.Label(new Rect(r.x + 12f, r.y + 5f, r.width - 24f, 22f), _toastText);
            GUI.color = Color.white;
        }
    }
}
