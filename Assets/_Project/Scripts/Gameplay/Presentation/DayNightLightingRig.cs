using Underlord.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Normalized day/night lighting rig (L3/L4 directive: drive the whole lighting look from one timeOfDay 0..1 instead
    /// of eye-tuned per-lamp numbers). Built and configured by Editor/DayNightRigBuilder.cs on the scene root
    /// "Lighting_Rig"; the rig sits OUTSIDE RuntimeRoot / Lighting_Dusk / Signage so those rebuilds never destroy it.
    ///
    /// What it scales at runtime (realtime state only - never baked data):
    ///   - the one directional sun / moon Light: rotation = Quaternion.Euler(sunElevationCurve(t), sunYaw, 0),
    ///     color = sunTint.Evaluate(t), intensity = outdoorNorm * maxSunIntensity,
    ///     shadows = Soft while outdoorNorm > shadowThreshold else None.
    ///   - the environment: RenderSettings.ambientMode = Trilight; ambientSkyColor / ambientEquatorColor /
    ///     ambientGroundColor = gradient(t) * envIntensity, envIntensity = Lerp(minEnvironmentIntensity,
    ///     maxEnvironmentIntensity, outdoorNorm). The night floor keeps the environment well above zero (indigo).
    ///   - interiorFillLights (the Fill / Bounce / Cool / FillFloor lights recorded by the builder):
    ///     intensity = base * Lerp(minInteriorFill, maxInteriorFill, indoorNorm) - 0.92 at noon, 1.00 at t = 0.30,
    ///     1.2333 at night. The lamps carry the interiors all day: lightmapped static interiors only see the realtime
    ///     direct lamps, so the noon floor stays close to 1.0 (readable rooms at noon, brighter at night).
    ///   - practicalLamps (the rest of the non-sun lights: interior practicals, street lamps, sign pool points,
    ///     car-wash and grow-room lights): intensity = base * Lerp(minPractical, maxPractical, indoorNorm) - 0.88 at
    ///     noon, 1.00 at t = 0.30, 1.35 at night.
    ///   - neonRenderers: emission via MaterialPropertyBlock only - the base _EmissionColor read from the shared
    ///     materials in Awake is scaled by Lerp(neonMinBoost, neonMaxBoost, indoorNorm) and pushed with
    ///     Renderer.SetPropertyBlock (one reused MaterialPropertyBlock, GetPropertyBlock first). The shared materials
    ///     are never mutated.
    /// NOT touched here: Lightmapping / LightmapSettings.lightmaps, LightingSettings.indirectScale, baked light probes,
    /// reflection probe resolution / probes, the URP Volume post profile, fog. Baked GI and probes stay baked.
    ///
    /// Optional skybox blend (default off): when skyBlendMaterial (an Underlord/SkyboxBlend material) AND all three
    /// sky textures (skyDayTexture / skyDuskTexture / skyNightTexture) are assigned, ApplyNormalizedTime also
    /// pushes the textures + _BlendDusk / _BlendNight from SkyboxBlend.Weights(TimeOfDay01) (pure phase -> weights,
    /// smoothstep night -> dusk -> day -> dusk -> night) into that material and makes it RenderSettings.skybox.
    /// While any of the four fields is null NOTHING skybox-related happens: RenderSettings.skybox (the current
    /// Sky_Ashford_Dusk material) is left completely untouched, so existing scenes behave exactly as before.
    /// EDITOR HYGIENE: the serialized skyBlendMaterial asset (Sky_Heartland_Blend.mat) is NEVER written. The first
    /// ready ApplySkybox lazily creates a runtime copy `_skyBlendRuntime = new Material(skyBlendMaterial)` named
    /// "<asset> (Runtime)" with HideFlags.DontSave; all SetTexture / SetFloat calls and the RenderSettings.skybox
    /// assignment go to that copy (reused across frames and enable/disable, recreated if destroyed or if the
    /// serialized source material changes, destroyed in OnDestroy — which also clears RenderSettings.skybox if it
    /// still points at the copy). So PlayMode no longer dirties/saves the .mat asset with _BlendDusk / _BlendNight.
    ///
    /// Calibration reference t = 0.30 (the Linear-tuned dusk look, VT-01 / VT-06 retune + lifted ambient floor): the
    /// curves / gradients / ceilings below reproduce that look at ApplyNormalizedTime(0.30f).
    /// Clock: with followGameClock = true, Update() reads the scene WorldTicker's continuous time of day
    /// (WorldTicker.ContinuousTimeOfDay01 = (hour + sub-tick fraction) / hoursPerDay, so the sun / sky / ambient move
    /// smoothly through the 75 s in-game hour) and re-applies only when it moved by at least GameClock.TimeReapplyEpsilon
    /// (1e-4). Without a ticker it falls back to whole-hour steps (GameClock.HourOf / hoursPerDay); while the ticker is
    /// paused the current look is held. TimeOfDay01 / ApplyNormalizedTime(t) / static ApplyAll(t) let a driver or
    /// the render probe override at any time. Null-safe throughout.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DayNightLightingRig : MonoBehaviour
    {
        // ---- calibration reference (single source of truth shared with Editor/DayNightRigBuilder.cs) ----
        public const float ReferenceTime = 0.30f;          // dusk look (also the scene's initial TimeOfDay01)
        public const float DefaultSunYaw = 215f;
        // Ceilings (curves are authored normalized 0..1 and multiply these; 1.0 at t = 0.30 for fills / practicals).
        public const float DefaultMaxSunIntensity = 1.00f;             // == LightingPassBuilder.SunIntensity (CC0 normalisation, visual-tone.md sec. 14)
        // Lifted dusk-slate ambient at t = 0.30: sky #5E5278, equator #4A4159, ground #3B3135. 2.80 -> 3.40 (x1.21):
        // the old warm equator (#B88E70) is replaced by a cool slate one, so the linear energy is redistributed; 3.40
        // sits between the old 2.80 and the sRGB-luma ratio (3.87-4.37) / linear-energy ratio (6.4-8.0).
        public const float DefaultMinEnvironmentIntensity = 0.4743f;   // night floor = 30.6 % of the reference (1.55 x NightEnvironmentFloorRatio)
        public const float DefaultMaxEnvironmentIntensity = 1.55f;      // == LightingPassBuilder.AmbientIntensity (t = 0.30 reference and noon)
        // One normalized indoor curve (indoorPracticalCurve) drives BOTH groups. Lightmapped static interiors only see
        // the realtime DIRECT lamps (baked indirect is at scale 0.12 and runtime ambient never reaches lightmapped
        // statics), so the noon floor has to stay close to 1.0 or rooms turn dark at midday (L3/L4 gate, 2026-12-28:
        // noon practicals x0.22 / fills x0.35 left spur_bar 62 % near-black, hardware_wide 44 %, motel 23 %):
        //   practicals = Lerp(0.88, 1.35, c): 0.88 at noon (c = 0), 1.00 at t = 0.30 (c = RefIndoor01), 1.35 at night.
        //   fills      = Lerp(0.92, 1.23333, c): 0.92 at noon (the fill floor), 1.00 at t = 0.30, 1.2333 at night.
        // RefIndoor01 is the curve value that makes the practicals exactly 1.0 at the reference; DefaultMaxInteriorFill
        // is chosen so the fills are exactly 1.0 at the same curve value. Interiors stay readable all day and are
        // still brighter at night (1.35 / 1.2333 vs 0.88 / 0.92).
        public const float DefaultMinInteriorFill = 0.92f;
        public const float DefaultMinPractical = 0.88f;
        public const float DefaultMaxPractical = 1.35f;
        public const float RefIndoor01 = (1f - DefaultMinPractical) / (DefaultMaxPractical - DefaultMinPractical); // 0.2553191
        public const float DefaultMaxInteriorFill = DefaultMinInteriorFill + (1f - DefaultMinInteriorFill) / RefIndoor01; // 1.233333
        public const float DefaultNeonMinBoost = 0.93143f;   // Lerp(0.93143, 1.20, RefIndoor01) = 1.00 at the reference
        public const float DefaultNeonMaxBoost = 1.20f;
        public const float DefaultShadowThreshold = 0.18f;
        public const float DefaultTimeOfDay01 = ReferenceTime;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SkyDayTexId = Shader.PropertyToID("_DayTex");
        private static readonly int SkyDuskTexId = Shader.PropertyToID("_DuskTex");
        private static readonly int SkyNightTexId = Shader.PropertyToID("_NightTex");
        private static readonly int BlendDuskId = Shader.PropertyToID("_BlendDusk");
        private static readonly int BlendNightId = Shader.PropertyToID("_BlendNight");

        [Header("Sun / moon")]
        [Tooltip("The one directional sun/moon light (Lighting_Dusk/Dusk_Sun).")]
        [SerializeField] private Light sunLight;
        [Tooltip("X = timeOfDay 0..1, Y = sun pitch in degrees (negative = below the horizon). Key 0.30 = 14 deg (reference).")]
        [SerializeField] private AnimationCurve sunElevationCurve = DefaultSunElevationCurve();
        [Tooltip("Normalized outdoor light 0..1 (sun intensity and environment intensity): 0.14 night, 1.0 from 0.30 to 0.60.")]
        [SerializeField] private AnimationCurve outdoorLightCurve = DefaultOutdoorLightCurve();
        [Tooltip("Normalized indoor demand 0..1 (1 = deepest night, 0 at noon; 0.255 at t = 0.30): scales practicals (0.88..1.35) and fills (0.92..1.2333) via Lerp(min, max, c).")]
        [SerializeField] private AnimationCurve indoorPracticalCurve = DefaultIndoorPracticalCurve();
        [SerializeField] private Gradient sunTint = DefaultSunTint();
        [SerializeField] private Gradient skyTint = DefaultSkyTint();
        [SerializeField] private Gradient equatorTint = DefaultEquatorTint();
        [SerializeField] private Gradient groundTint = DefaultGroundTint();
        [SerializeField] private float sunYaw = DefaultSunYaw;

        [Header("Calibrated ceilings (reference t = 0.30 = the dusk look)")]
        [SerializeField] private float maxSunIntensity = DefaultMaxSunIntensity;
        [SerializeField] private float minEnvironmentIntensity = DefaultMinEnvironmentIntensity;
        [SerializeField] private float maxEnvironmentIntensity = DefaultMaxEnvironmentIntensity;
        [SerializeField] private float minInteriorFill = DefaultMinInteriorFill;
        [SerializeField] private float maxInteriorFill = DefaultMaxInteriorFill;
        [SerializeField] private float minPractical = DefaultMinPractical;
        [SerializeField] private float maxPractical = DefaultMaxPractical;
        [SerializeField] private float neonMinBoost = DefaultNeonMinBoost;
        [SerializeField] private float neonMaxBoost = DefaultNeonMaxBoost;
        [SerializeField] private float shadowThreshold = DefaultShadowThreshold;

        [Header("Groups (base values recorded by DayNightRigBuilder from LightingPassBuilder's look)")]
        [Tooltip("Fill-classified lights (name contains Fill / Bounce, or ends with _Cool): Dusk_Fill, Interior_*_Fill, *_Bounce, *_Cool, the five *_FillFloor bounce lights.")]
        [SerializeField] private Light[] interiorFillLights = new Light[0];
        [SerializeField] private float[] interiorFillBase = new float[0];
        [Tooltip("The rest of the non-sun lights under Lighting_Dusk: interior practicals, street lamps, sign pool points, car-wash and grow-room lights.")]
        [SerializeField] private Light[] practicalLamps = new Light[0];
        [SerializeField] private float[] practicalBase = new float[0];
        [Tooltip("Renderers whose _EmissionColor is scaled through a MaterialPropertyBlock (M_Sign_* emissive faces under Signage, Ashford_Sign_Neon / *Neon* greybox renderers).")]
        [SerializeField] private Renderer[] neonRenderers = new Renderer[0];

        [Header("Skybox blend (optional — ALL four fields must be set; empty = current skybox untouched)")]
        [Tooltip("An Underlord/SkyboxBlend material. Used only when this AND skyDayTexture / skyDuskTexture / skyNightTexture are all assigned.")]
        [SerializeField] private Material skyBlendMaterial;
        [Tooltip("Day sky texture (SkyboxBlend _DayTex) — equirect imported as a Cubemap / 'Cube' texture, or a cubemap.")]
        [SerializeField] private Texture skyDayTexture;
        [Tooltip("Dusk sky texture (SkyboxBlend _DuskTex).")]
        [SerializeField] private Texture skyDuskTexture;
        [Tooltip("Night sky texture (SkyboxBlend _NightTex).")]
        [SerializeField] private Texture skyNightTexture;

        [Header("Clock")]
        [Tooltip("Follow the game clock continuously: WorldTicker.ContinuousTimeOfDay01 (hour + sub-tick fraction) when a ticker is in the scene, else the whole-hour fallback GameClock.HourOf(tick) / hoursPerDay.")]
        [SerializeField] private bool followGameClock = true;
        [Tooltip("Initial normalized time, applied in OnEnable (0.30 = the dusk reference look).")]
        [SerializeField] private float timeOfDay01 = DefaultTimeOfDay01;

        /// <summary>Current normalized time of day 0..1 (0 = midnight, 0.30 = dusk reference, 0.55 = noon).</summary>
        public float TimeOfDay01 { get; private set; }

        /// <summary>True when skyBlendMaterial and all three sky textures are assigned (the skybox blend is applied on every ApplyNormalizedTime).</summary>
        public bool SkyboxBlendReady { get { return skyBlendMaterial != null && skyDayTexture != null && skyDuskTexture != null && skyNightTexture != null; } }

        /// <summary>Day weight of the last skybox blend applied (0..1; 1 when not ready — default).</summary>
        public float SkyBlendDay { get; private set; }
        /// <summary>Dusk weight of the last skybox blend applied (0..1).</summary>
        public float SkyBlendDusk { get; private set; }
        /// <summary>Night weight of the last skybox blend applied (0..1).</summary>
        public float SkyBlendNight { get; private set; }

        private Color[] _neonBase;
        private MaterialPropertyBlock _neonBlock;
        private bool _initialised;
        private int _lastHour = -1;
        private WorldTicker _ticker;
        private float _nextTickerLookup;
        // Runtime copy of skyBlendMaterial (never write the serialized asset; HideFlags.DontSave; destroyed in OnDestroy).
        private Material _skyBlendRuntime;
        private Material _skyBlendSource;

        // =====================================================================================================
        //  LIFECYCLE
        // =====================================================================================================
        private void Awake()
        {
            Initialise();
        }

        private void OnEnable()
        {
            if (!_initialised) Initialise();
            ApplyNormalizedTime(TimeOfDay01);
        }

        private void Initialise()
        {
            _initialised = true;
            TimeOfDay01 = Mathf.Repeat(timeOfDay01, 1f);
            SkyBlendDay = 1f;
            SkyBlendDusk = 0f;
            SkyBlendNight = 0f;
            CacheNeonBase();
        }

        private void Update()
        {
            if (!followGameClock) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Config == null) return;
            int hoursPerDay = gm.Config.hoursPerDay;
            if (hoursPerDay <= 0) return;

            WorldTicker ticker = ResolveTicker();
            float next;
            if (ticker != null)
            {
                // Continuous sub-hour time: the sun / sky / ambient slide smoothly through each 75 s in-game hour.
                // While the ticker is held (minigame / dialogue / report / pause menu) SubTickProgress01 reads 0,
                // so hold the current look instead of snapping back to the hour boundary.
                if (ticker.IsPaused) return;
                next = ticker.ContinuousTimeOfDay01;
            }
            else
            {
                // Fallback without a ticker (tests / scenes without WorldTicker): whole-hour steps.
                int hour = GameClock.HourOf(gm.State.tickIndex, gm.Config);
                if (hour == _lastHour) return;
                _lastHour = hour;
                next = hour / (float)hoursPerDay;
            }

            // Early-out: sub-epsilon change (or a held clock) writes no lights / ambient / skybox this frame.
            if (!GameClock.ShouldReapplyTime(TimeOfDay01, next)) return;
            ApplyNormalizedTime(next);
        }

        /// <summary>Cached scene WorldTicker (retried every ~2 s while missing).</summary>
        private WorldTicker ResolveTicker()
        {
            if (_ticker != null) return _ticker;
            float now = Time.unscaledTime;
            if (now < _nextTickerLookup) return null;
            _nextTickerLookup = now + 2f;
            _ticker = FindAnyObjectByType<WorldTicker>(FindObjectsInactive.Include);
            return _ticker;
        }

        /// <summary>Applies the whole rig at normalized time t (wrapped to 0..1). Curves are clamped 0..1 where they are
        /// normalized; the sun elevation stays in degrees.</summary>
        public void ApplyNormalizedTime(float t)
        {
            t = Mathf.Repeat(t, 1f);
            TimeOfDay01 = t;

            float outdoor = Mathf.Clamp01(Evaluate(outdoorLightCurve, t));
            float indoor = Mathf.Clamp01(Evaluate(indoorPracticalCurve, t));
            float sunPitch = Evaluate(sunElevationCurve, t);

            // ---- sun / moon ----
            if (sunLight != null)
            {
                sunLight.transform.rotation = Quaternion.Euler(sunPitch, sunYaw, 0f);
                sunLight.color = sunTint != null ? sunTint.Evaluate(t) : Color.white;
                sunLight.intensity = outdoor * maxSunIntensity;
                sunLight.shadows = outdoor > shadowThreshold ? LightShadows.Soft : LightShadows.None;
            }

            // ---- environment: Trilight ambient, colours = tint.Evaluate(t) * envIntensity ----
            float envIntensity = Mathf.Lerp(minEnvironmentIntensity, maxEnvironmentIntensity, outdoor);
            Color sky = skyTint != null ? skyTint.Evaluate(t) : Color.gray;
            Color eq = equatorTint != null ? equatorTint.Evaluate(t) : Color.gray;
            Color gnd = groundTint != null ? groundTint.Evaluate(t) : Color.gray;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(sky.r * envIntensity, sky.g * envIntensity, sky.b * envIntensity, 1f);
            RenderSettings.ambientEquatorColor = new Color(eq.r * envIntensity, eq.g * envIntensity, eq.b * envIntensity, 1f);
            RenderSettings.ambientGroundColor = new Color(gnd.r * envIntensity, gnd.g * envIntensity, gnd.b * envIntensity, 1f);

            // ---- fills: base * Lerp(minInteriorFill, maxInteriorFill, indoorNorm) ----
            float fillMul = Mathf.Lerp(minInteriorFill, maxInteriorFill, indoor);
            if (interiorFillLights != null)
            {
                for (int i = 0; i < interiorFillLights.Length; i++)
                {
                    Light l = interiorFillLights[i];
                    if (l == null) continue;
                    float b = (interiorFillBase != null && i < interiorFillBase.Length) ? interiorFillBase[i] : l.intensity;
                    l.intensity = b * fillMul;
                }
            }

            // ---- practicals: base * Lerp(minPractical, maxPractical, indoorNorm) ----
            float pracMul = Mathf.Lerp(minPractical, maxPractical, indoor);
            if (practicalLamps != null)
            {
                for (int i = 0; i < practicalLamps.Length; i++)
                {
                    Light l = practicalLamps[i];
                    if (l == null) continue;
                    float b = (practicalBase != null && i < practicalBase.Length) ? practicalBase[i] : l.intensity;
                    l.intensity = b * pracMul;
                }
            }

            // ---- neon emission: base * Lerp(neonMinBoost, neonMaxBoost, indoorNorm) via MaterialPropertyBlock only ----
            ApplyNeon(Mathf.Lerp(neonMinBoost, neonMaxBoost, indoor));

            // ---- optional skybox blend (default off: no-op unless material + all three textures are assigned) ----
            ApplySkybox(t);

            // ---- distance fog (aerial perspective) follows the same day / dusk / night weights ----
            ApplyFog(t);
        }

        // ---- visual upgrade (Gemini art direction 2026-12-31, docs/team/visual-upgrade-2026-12-31.md) ----
        /// <summary>Distance fog (ExponentialSquared) blended with the skybox day / dusk / night weights: pale blue-grey
        /// by day (#C9D3DC, density 0.0030), warm dusty rose-mauve at dusk (#7A5C78, 0.0052 - washes the far street into
        /// the sunset haze), deep navy at night (#181A2C, 0.0056).
        /// Gives the town aerial perspective so distant blocks and the skyline fade into the sky instead of reading as
        /// flat dark silhouettes. Skipped while an F1 procedural city is active (ProceduralCityBuilder sets its own
        /// per-city fog hint). Colours are authored sRGB and converted to linear so they match the skybox in linear space.</summary>
        private static void ApplyFog(float t)
        {
            ProceduralCityBuilder proc = ProceduralCityBuilder.Instance;
            if (proc != null && proc.IsInProceduralCity) return;
            float wDay, wDusk, wNight;
            SkyboxBlend.Weights(t, out wDay, out wDusk, out wNight);
            Color day = Srgb(0xC9, 0xD3, 0xDC), dusk = Srgb(0x7A, 0x5C, 0x78), night = Srgb(0x18, 0x1A, 0x2C);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(
                day.r * wDay + dusk.r * wDusk + night.r * wNight,
                day.g * wDay + dusk.g * wDusk + night.g * wNight,
                day.b * wDay + dusk.b * wDusk + night.b * wNight, 1f);
            RenderSettings.fogDensity = 0.0030f * wDay + 0.0052f * wDusk + 0.0056f * wNight;
        }

        private static Color Srgb(byte r, byte g, byte b)
        {
            return new Color(Mathf.GammaToLinearSpace(r / 255f), Mathf.GammaToLinearSpace(g / 255f), Mathf.GammaToLinearSpace(b / 255f), 1f);
        }

        /// <summary>
        /// Optional day / dusk / night skybox blend. No-op unless skyBlendMaterial and all three sky
        /// textures are assigned (SkyboxBlendReady): the current RenderSettings.skybox (Sky_Ashford_Dusk)
        /// is then left completely untouched. When ready: ensures the runtime copy of skyBlendMaterial
        /// (the serialized asset is never written — see EnsureSkyBlendRuntime), pushes the three textures
        /// and _BlendDusk / _BlendNight = SkyboxBlend.Weights(t) into that copy and assigns it as
        /// RenderSettings.skybox. Read-outs SkyBlendDay / SkyBlendDusk / SkyBlendNight hold the weights.
        /// </summary>
        private void ApplySkybox(float t)
        {
            if (!SkyboxBlendReady) return;
            float wDay, wDusk, wNight;
            SkyboxBlend.Weights(t, out wDay, out wDusk, out wNight);
            SkyBlendDay = wDay;
            SkyBlendDusk = wDusk;
            SkyBlendNight = wNight;
            Material runtime = EnsureSkyBlendRuntime();
            if (runtime == null) return;
            runtime.SetTexture(SkyDayTexId, skyDayTexture);
            runtime.SetTexture(SkyDuskTexId, skyDuskTexture);
            runtime.SetTexture(SkyNightTexId, skyNightTexture);
            runtime.SetFloat(BlendDuskId, wDusk);
            runtime.SetFloat(BlendNightId, wNight);
            if (!ReferenceEquals(RenderSettings.skybox, runtime)) RenderSettings.skybox = runtime;
        }

        /// <summary>Runtime copy of skyBlendMaterial currently driving RenderSettings.skybox (null until the first ready ApplySkybox / after OnDestroy).</summary>
        public Material SkyBlendRuntimeMaterial { get { return _skyBlendRuntime; } }

        /// <summary>
        /// Lazily creates (and reuses) a runtime COPY of the serialized skyBlendMaterial so PlayMode never
        /// dirties the material asset: `new Material(skyBlendMaterial)`, name "<asset> (Runtime)",
        /// HideFlags.DontSave. Reused across frames and enable/disable; recreated if Unity destroyed it or
        /// if skyBlendMaterial was swapped. Null when the source is null (default-off path).
        /// </summary>
        private Material EnsureSkyBlendRuntime()
        {
            if (skyBlendMaterial == null) return null;
            if (_skyBlendRuntime != null && ReferenceEquals(_skyBlendSource, skyBlendMaterial)) return _skyBlendRuntime;
            DestroySkyBlendRuntime();
            _skyBlendSource = skyBlendMaterial;
            _skyBlendRuntime = new Material(skyBlendMaterial);
            _skyBlendRuntime.name = skyBlendMaterial.name + " (Runtime)";
            _skyBlendRuntime.hideFlags = HideFlags.DontSave;
            return _skyBlendRuntime;
        }

        /// <summary>Destroys the runtime skybox copy (never the serialized asset) and clears RenderSettings.skybox if it still points at it.</summary>
        private void DestroySkyBlendRuntime()
        {
            if (_skyBlendRuntime != null)
            {
                if (ReferenceEquals(RenderSettings.skybox, _skyBlendRuntime)) RenderSettings.skybox = null;
                Destroy(_skyBlendRuntime);
            }
            _skyBlendRuntime = null;
            _skyBlendSource = null;
        }

        private void OnDestroy()
        {
            DestroySkyBlendRuntime();
        }

        /// <summary>Applies normalized time t to every rig in the loaded scenes (probes / tests / drivers).</summary>
        public static void ApplyAll(float t)
        {
            // (the FindObjectsSortMode overload is obsolete in Unity 6000.7; the inactive-including overload is enough)
            DayNightLightingRig[] rigs = FindObjectsByType<DayNightLightingRig>(FindObjectsInactive.Include);
            for (int i = 0; i < rigs.Length; i++)
            {
                if (rigs[i] != null) rigs[i].ApplyNormalizedTime(t);
            }
        }

        // =====================================================================================================
        //  NEON (MaterialPropertyBlock only - shared materials are never mutated)
        // =====================================================================================================
        private void CacheNeonBase()
        {
            if (neonRenderers == null) { _neonBase = new Color[0]; return; }
            if (_neonBase == null || _neonBase.Length != neonRenderers.Length) _neonBase = new Color[neonRenderers.Length];
            for (int i = 0; i < neonRenderers.Length; i++)
            {
                Renderer r = neonRenderers[i];
                Color best = Color.black;
                float bestMax = 0f;
                if (r != null)
                {
                    Material[] mats = r.sharedMaterials;
                    if (mats != null)
                    {
                        for (int m = 0; m < mats.Length; m++)
                        {
                            Material mat = mats[m];
                            if (mat == null || !mat.HasProperty("_EmissionColor")) continue;
                            Color e = mat.GetColor("_EmissionColor");
                            float mx = Mathf.Max(Mathf.Abs(e.r), Mathf.Max(Mathf.Abs(e.g), Mathf.Abs(e.b)));
                            if (mx > bestMax) { bestMax = mx; best = e; }
                        }
                    }
                }
                _neonBase[i] = best;
            }
        }

        private void ApplyNeon(float mul)
        {
            if (neonRenderers == null || neonRenderers.Length == 0) return;
            if (_neonBase == null || _neonBase.Length != neonRenderers.Length) CacheNeonBase(); // also covers edit-mode ApplyAll (no Awake)
            for (int i = 0; i < neonRenderers.Length; i++)
            {
                Renderer r = neonRenderers[i];
                if (r == null) continue;
                Color b = _neonBase[i];
                if (b.r <= 0f && b.g <= 0f && b.b <= 0f) continue; // nothing to scale
                if (_neonBlock == null) _neonBlock = new MaterialPropertyBlock();
                r.GetPropertyBlock(_neonBlock);
                _neonBlock.SetColor(EmissionColorId, new Color(b.r * mul, b.g * mul, b.b * mul, b.a));
                r.SetPropertyBlock(_neonBlock);
            }
        }

        private static float Evaluate(AnimationCurve c, float t)
        {
            return c == null || c.length == 0 ? 0f : c.Evaluate(t);
        }

        // =====================================================================================================
        //  DEFAULT CURVES / GRADIENTS (the calibration tables; DayNightRigBuilder authors the same values via these)
        //  Keys use zero tangents -> smooth, overshoot-free S-curves between keys; the checkpoints 0.00 / 0.30 / 0.55
        //  are keys, so the checkpoint values are exact.
        // =====================================================================================================
        private static AnimationCurve MakeCurve(float[] t, float[] v)
        {
            Keyframe[] keys = new Keyframe[t.Length];
            for (int i = 0; i < t.Length; i++) keys[i] = new Keyframe(t[i], v[i], 0f, 0f);
            AnimationCurve c = new AnimationCurve(keys);
            c.preWrapMode = WrapMode.Clamp;
            c.postWrapMode = WrapMode.Clamp;
            return c;
        }

        /// <summary>Sun pitch in degrees: 0.00 midnight -25; 0.22 -4; 0.27 2; 0.30 14 (the old SunElevation = dusk
        /// reference); 0.40 38; 0.50 58; 0.55 55 (noon); 0.68 18; 0.74 2; 0.80 -8; 1.00 -25.</summary>
        public static AnimationCurve DefaultSunElevationCurve()
        {
            return MakeCurve(new[] { 0.00f, 0.22f, 0.27f, 0.30f, 0.40f, 0.50f, 0.55f, 0.68f, 0.74f, 0.80f, 1.00f },
                             new[] { -25f, -4f, 2f, 14f, 38f, 58f, 55f, 18f, 2f, -8f, -25f });
        }

        /// <summary>Normalized outdoor light 0..1 (sun + environment intensity): 0.14 night floor, 0.20 at 0.22,
        /// 0.50 at 0.25, 0.85 at 0.28, 1.00 from 0.30 to 0.60, 0.95 at 0.68, 0.78 at 0.72, 0.52 at 0.75, 0.28 at 0.78,
        /// 0.16 at 0.82, 0.14 from 0.88 to 1.00.</summary>
        public static AnimationCurve DefaultOutdoorLightCurve()
        {
            return MakeCurve(new[] { 0.00f, 0.18f, 0.22f, 0.25f, 0.28f, 0.30f, 0.40f, 0.50f, 0.60f, 0.68f, 0.72f, 0.75f, 0.78f, 0.82f, 0.88f, 1.00f },
                             new[] { 0.14f, 0.14f, 0.20f, 0.50f, 0.85f, 1.00f, 1.00f, 1.00f, 1.00f, 0.95f, 0.78f, 0.52f, 0.28f, 0.16f, 0.14f, 0.14f });
        }

        /// <summary>Normalized indoor demand 0..1, authored from multiplier targets (practicals = 0.88 + 0.47 * c):
        /// t 0.00 1.35 (c 1.0000) | 0.18 1.35 | 0.24 1.13 (c 0.5319) | 0.30 1.00 (c 0.2553 = RefIndoor01) | 0.40 0.92
        /// (c 0.0851) | 0.50 0.89 (c 0.0213) | 0.55 0.88 (c 0.0000) | 0.62 0.89 (c 0.0213) | 0.70 0.92 (c 0.0851) |
        /// 0.76 1.02 (c 0.2979) | 0.82 1.17 (c 0.6170) | 0.90 1.35 (c 1.0000) | 1.00 1.35. Fill multiplier =
        /// 0.92 + (1.23333 - 0.92) * c: 0.92 at noon, 1.00 at 0.30, 1.2333 at night. Neon = Lerp(0.93143, 1.20, c):
        /// 0.931 at noon, 1.00 at 0.30, 1.20 at night.</summary>
        public static AnimationCurve DefaultIndoorPracticalCurve()
        {
            float[] t = { 0.00f, 0.18f, 0.24f, 0.30f, 0.40f, 0.50f, 0.55f, 0.62f, 0.70f, 0.76f, 0.82f, 0.90f, 1.00f };
            float[] m = { 1.35f, 1.35f, 1.13f, 1.00f, 0.92f, 0.89f, 0.88f, 0.89f, 0.92f, 1.02f, 1.17f, 1.35f, 1.35f };
            float[] v = new float[t.Length];
            for (int i = 0; i < t.Length; i++) v[i] = Mathf.Clamp01((m[i] - DefaultMinPractical) / (DefaultMaxPractical - DefaultMinPractical));
            return MakeCurve(t, v);
        }

        // ---- Unity Gradient hard limit: 8 color keys and 8 alpha keys (Gradient.SetKeys logs "Max number of color keys
        // is 8 (given N)" and drops the call otherwise - PlayMode gate 17: 0/8 from 12-key gradients, 2026-12-28).
        // Every gradient below is authored with 8 color keys (+ 2 alpha keys, both alpha 1) and the night colours hold
        // through the key clamping (t <= first key / t >= last key). The 8 keys were sampled from the earlier 12-stop
        // tables so that t = 0.00, 0.30 (dusk reference) and 0.55 (noon) evaluate to exactly the same colours and the
        // dawn / sunset transitions stay within ~10-30/255 of the 12-stop curve (weighted by sun brightness for the
        // sun tint; the sizes 0.18 keys hold the night colour at 0.00-0.18 and 0.90-1.00 by clamping).
        public const int MaxGradientKeys = 8;

        /// <summary>Sun / moon tint (8 keys, night held by clamping): slate-blue #9FB0E0 at night (clamped 0.00-0.18),
        /// low amber #E8925A at dawn/dusk (0.27-0.30 / 0.75), warm #FFD9A8 0.42, warm mid-afternoon #FFE3B8 midday
        /// (0.52-0.60), slate-blue #9FB0E0 1.00 (moon). (Visual upgrade: warmer afternoon sun, amber key at dusk.)</summary>
        public static Gradient DefaultSunTint()
        {
            return MakeGradient(
                new[] { 0.18f, 0.27f, 0.30f, 0.42f, 0.52f, 0.60f, 0.75f, 1.00f },
                new[] { "#9FB0E0", "#E8925A", "#E8925A", "#FFD9A8", "#FFE3B8", "#FFE3B8", "#E8925A", "#9FB0E0" });
        }

        /// <summary>Ambient sky tint (8 keys): night indigo #2A2A4A (clamped 0.00-0.18), dusk slate-indigo #44507A
        /// (0.27-0.30; 0.30 = #44507A), #5F79A4 0.40, day cerulean #8EB2D1 (0.50-0.60; 0.55 = #8EB2D1), dusk #44507A
        /// 0.75, night #2A2A4A 0.90 (held to 1.00).</summary>
        public static Gradient DefaultSkyTint()
        {
            return MakeGradient(
                new[] { 0.18f, 0.27f, 0.30f, 0.40f, 0.50f, 0.60f, 0.75f, 0.90f },
                new[] { "#2A2A4A", "#44507A", "#44507A", "#5F79A4", "#8EB2D1", "#8EB2D1", "#44507A", "#2A2A4A" });
        }

        /// <summary>Ambient equator tint (8 keys): night #2B2A33 (clamped 0.00-0.18), dusk mauve #6E556B (0.30),
        /// #9A8C8E 0.40, warm day #C8B9A3 (0.50-0.60; 0.55 = #C8B9A3), sunset #9A7E70 0.70, dusk #6E556B 0.75,
        /// night #2B2A33 0.90 (held to 1.00).</summary>
        public static Gradient DefaultEquatorTint()
        {
            return MakeGradient(
                new[] { 0.18f, 0.30f, 0.40f, 0.50f, 0.60f, 0.70f, 0.75f, 0.90f },
                new[] { "#2B2A33", "#6E556B", "#9A8C8E", "#C8B9A3", "#C8B9A3", "#9A7E70", "#6E556B", "#2B2A33" });
        }

        /// <summary>Ambient ground tint (8 keys; what lights ceilings / overhangs undersides and bar fronts): night
        /// #1E1D26 (clamped 0.00-0.18), warm-dark dusk ground #2F2E3A (0.30), #48423E 0.40, warm day #625A50
        /// (0.50-0.60; 0.55 = #625A50), sunset #3E3636 0.70, dusk #2F2E3A 0.75, night #1E1D26 0.90 (held to 1.00).</summary>
        public static Gradient DefaultGroundTint()
        {
            return MakeGradient(
                new[] { 0.18f, 0.30f, 0.40f, 0.50f, 0.60f, 0.70f, 0.75f, 0.90f },
                new[] { "#1E1D26", "#2F2E3A", "#48423E", "#625A50", "#625A50", "#3E3636", "#2F2E3A", "#1E1D26" });
        }

        private static Gradient MakeGradient(float[] times, string[] hexes)
        {
            int n = Mathf.Min(times.Length, hexes != null ? hexes.Length : 0);
            if (n <= 0) return new Gradient();
            if (n > MaxGradientKeys)
            {
                // Defensive: subsample evenly (endpoints kept) so SetKeys can never exceed Unity's 8-key limit.
                int k = MaxGradientKeys;
                float[] t2 = new float[k]; string[] h2 = new string[k];
                for (int i = 0; i < k; i++)
                {
                    int idx = Mathf.RoundToInt(i * (n - 1) / (float)(k - 1));
                    t2[i] = times[idx]; h2[i] = hexes[idx];
                }
                times = t2; hexes = h2; n = k;
            }
            GradientColorKey[] colors = new GradientColorKey[n];
            for (int i = 0; i < n; i++) colors[i] = new GradientColorKey(Hex(hexes[i]), Mathf.Clamp01(times[i]));
            // 2 alpha keys (alpha 1 at 0 and 1) - Unity allows max 8 alpha keys as well.
            GradientAlphaKey[] alphas = { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) };
            Gradient g = new Gradient();
            g.mode = GradientMode.Blend;
            g.SetKeys(colors, alphas);
            return g;
        }

        /// <summary>Returns a gradient that respects Unity's 8 color / 8 alpha key limit: the same instance when it is
        /// already valid, otherwise a copy with the color keys subsampled evenly (endpoints kept) and 2 alpha keys
        /// (first / last alpha). Used by DayNightRigBuilder before assigning a gradient through SerializedProperty.</summary>
        public static Gradient SanitiseGradient(Gradient g)
        {
            if (g == null) return null;
            GradientColorKey[] colors = g.colorKeys ?? new GradientColorKey[0];
            GradientAlphaKey[] alphas = g.alphaKeys ?? new GradientAlphaKey[0];
            bool colorsOk = colors.Length > 0 && colors.Length <= MaxGradientKeys;
            bool alphasOk = alphas.Length > 0 && alphas.Length <= MaxGradientKeys;
            if (colorsOk && alphasOk) return g;
            GradientColorKey[] c2 = colors;
            if (!colorsOk)
            {
                int k = colors.Length == 0 ? 2 : MaxGradientKeys;
                c2 = new GradientColorKey[k];
                if (colors.Length == 0)
                {
                    c2[0] = new GradientColorKey(Color.white, 0f);
                    c2[1] = new GradientColorKey(Color.white, 1f);
                }
                else
                {
                    for (int i = 0; i < k; i++)
                    {
                        int idx = Mathf.RoundToInt(i * (colors.Length - 1) / (float)(k - 1));
                        c2[i] = new GradientColorKey(colors[idx].color, Mathf.Clamp01(colors[idx].time));
                    }
                }
            }
            GradientAlphaKey[] a2 = alphas;
            if (!alphasOk)
            {
                float a0 = alphas.Length > 0 ? alphas[0].alpha : 1f;
                float a1 = alphas.Length > 1 ? alphas[alphas.Length - 1].alpha : 1f;
                a2 = new[] { new GradientAlphaKey(a0, 0f), new GradientAlphaKey(a1, 1f) };
            }
            Gradient n = new Gradient();
            n.mode = g.mode;
            n.SetKeys(c2, a2);
            return n;
        }

        private static Color Hex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.white;
            string h = hex.Trim();
            if (h.StartsWith("#")) h = h.Substring(1);
            if (h.Length != 6) return Color.white;
            int r, g, b;
            if (!int.TryParse(h.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out r)) return Color.white;
            if (!int.TryParse(h.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out g)) return Color.white;
            if (!int.TryParse(h.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out b)) return Color.white;
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }
    }
}
