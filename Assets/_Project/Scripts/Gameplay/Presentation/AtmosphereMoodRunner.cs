using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Runtime applier for the AAA street atmosphere mood (pure rules in WeatherMood / mix sway is
    /// MixViewmodel's own). A hidden, DontDestroyOnLoad singleton created automatically from
    /// [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] (Install) — no scene
    /// or prefab wiring needed; null-safe everywhere; skips silently when nothing matches.
    ///
    /// Every RefreshIntervalSeconds (0.1 s = 10 Hz, scaled Time.deltaTime so it pauses with the game at
    /// Time.timeScale 0) it:
    ///
    ///   PUDDLES  finds renderers whose material is M_Puddle / uses the Underlord/PuddleWet shader
    ///            (or whose GameObject name starts with "Wet_Puddle"), reads the current property block,
    ///            sets _Wetness = WeatherMood.EffectiveWetness(phase, heat, drizzleSeed) and writes it
    ///            back through the SAME block (GetPropertyBlock -> SetPropertyBlock: PlanarReflectionSurface's
    ///            _ReflectionTex override is preserved; shared materials are never touched). The block is
    ///            only written when the wetness moved by more than 0.001. The shader scales the final alpha
    ///            by Lerp(0.35, 1.0, _Wetness) (default _Wetness = 1 = the old look).
    ///
    ///   EMISSIVE finds lamp / neon renderers by material + renderer name convention among renderers
    ///            whose shared material has a non-black _EmissionColor (read once at rescan):
    ///              NEON  material or object name contains "neon", or a sign face (material "M_Sign_*",
    ///                    e.g. M_Sign_Spur / M_Sign_Diner / M_Sign_CarWash, Ashford_Sign_Neon, NeonStrip)
    ///                    -> NeonPulse(time, index) * NeonFlicker(time, index, NeonFlickerAmount)
    ///              LAMP  warm glow / bulb materials (Kit_Glow_Warm, *Glow*, *Bulb*, *Lamp*, *LightTube*)
    ///                    -> LampFlicker(time, index, LampFlickerAmount)
    ///            EXCLUDED (steady): lit windows / curtains / blinds (D_Room_*, D_CurtainLit_*, D_BlindLit,
    ///            M_House_Glass_Lit) — they are home / interior light, not lamps or neon.
    ///            The emission is modulated through MaterialPropertyBlock only (_EmissionColor, id cached;
    ///            the shared material is never modified). Composition with DayNightLightingRig: every tick
    ///            reads the renderer's current block; if the rig rewrote _EmissionColor (its neon boost on
    ///            an hour change) the new value is adopted as the base and the flicker multiplier is
    ///            applied on top, so the two never fight. Writes are skipped when neither the multiplier
    ///            nor the base changed (at steady multiplier 1 a renderer without an override is untouched).
    ///            Rescan() keeps a per-renderer state record (_states, keyed by renderer instance) across
    ///            rescans: the last value written by this runner is remembered, so a rescan taken mid-dip
    ///            still recognises its own dimmed MPB (external == LastApplied) and keeps the real base;
    ///            the record only restarts when the shared material's _EmissionColor itself changed
    ///            (then the stale override is ignored and the new material base is used). Destroyed
    ///            renderer records are pruned on every rescan.
    ///
    ///   RANGE  lamp multipliers are 0.55..1 (dips only); neon = NeonPulse (0.97..1.03) * NeonFlicker
    ///            (0.55..1.0) so neon breathes slightly both ways — the product is 0.53..1.03 in theory,
    ///            but ApplyEmissives floors EVERY multiplier at WeatherMood.MinFlickerMultiplier (0.55),
    ///            so nothing ever goes below 0.55 of its base.
    ///
    ///   ACCESSIBILITY  flicker is visual motion: when AccessibilityState.CameraBob is false (reduced
    ///            motion) the multiplier is forced to 1 (no flicker, no pulse) and any override is
    ///            restored to the steady base. Puddles keep following the time of day.
    ///
    /// Phase comes from DayNightLightingRig.TimeOfDay01 when a rig exists in the scene (falling back to
    /// fallbackPhase01 = 0.30 dusk), Heat 0..1 from GameManager.State.FindCity(player.currentCityId).heat /
    /// Config.heatMax (0 when no game). Renderer lists are rebuilt on scene change (SceneManager.sceneLoaded
    /// or a different active scene name) and on the public Rescan(); Refresh(time) is a direct test seam.
    /// No allocations in Update (reused lists / property blocks, reused enum-free entry objects).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AtmosphereMoodRunner : MonoBehaviour
    {
        public const string RunnerObjectName = "AtmosphereMoodRunner";
        /// <summary>Refresh cadence: 10 Hz (0.1 s). Scaled deltaTime, so the runner pauses with the game.</summary>
        public const float RefreshIntervalSeconds = 0.1f;
        /// <summary>Phase used when no DayNightLightingRig is in the scene (dusk reference, same as the rig default).</summary>
        public const float DefaultFallbackPhase01 = 0.30f;
        public const float WetnessEpsilon = 0.001f;
        public const float EmissionChangeEpsilon = 1e-4f;
        public const float MinEmissiveComponent = 0.01f;
        public const string PuddleMaterialName = "M_Puddle";
        public const string PuddleShaderName = "Underlord/PuddleWet";
        public const string PuddleRendererPrefix = "Wet_Puddle";
        public const string PuddleWetnessProperty = "_Wetness";
        public const string EmissionColorProperty = "_EmissionColor";

        private static readonly int EmissionColorId = Shader.PropertyToID(EmissionColorProperty);
        private static readonly int WetnessId = Shader.PropertyToID(PuddleWetnessProperty);

        private enum EmissiveKind { Lamp = 0, Neon = 1 }

        private sealed class EmissiveEntry
        {
            public Renderer Renderer;
            public EmissiveKind Kind;
            public int Index;
            public Color MaterialBase;     // shared-material _EmissionColor read once at rescan
            public Color ActiveBase;       // base currently in effect (material base or the rig's boosted value)
            public Color LastApplied;      // last colour this runner wrote
            public float LastMultiplier = 1f;
            public bool HasApplied;
            /// <summary>False after a material-base reset: ignore whatever MPB sits on the renderer (it is our stale override) until the next write.</summary>
            public bool AdoptExternal = true;
        }

        private static AtmosphereMoodRunner _instance;

        [Header("Tunables")]
        [Tooltip("Phase (0..1 normalized time of day) used when no DayNightLightingRig is in the scene: 0.30 = dusk reference. Replaced by the rig's TimeOfDay01 read-out whenever a rig exists.")]
        [SerializeField] private float fallbackPhase01 = DefaultFallbackPhase01;
        [Tooltip("Seed for the slow cyclic shower (WeatherMood.Drizzle).")]
        [SerializeField] private int drizzleSeed = WeatherMood.DefaultDrizzleSeed;
        [Tooltip("Optional DayNightLightingRig override; null = found in the active scene on every rescan.")]
        [SerializeField] private DayNightLightingRig lightingRig;

        private readonly List<EmissiveEntry> _emissives = new List<EmissiveEntry>();
        // Persistent per-renderer records that survive Rescan() (pruned when the renderer is destroyed), so a
        // rescan taken mid-dip still recognises this runner's own MPB _EmissionColor as LastApplied and never
        // adopts a dimmed value as the new base (audit MINOR-1).
        private readonly List<EmissiveEntry> _states = new List<EmissiveEntry>();
        private readonly List<Renderer> _puddles = new List<Renderer>();
        private MaterialPropertyBlock _readBlock;
        private MaterialPropertyBlock _writeBlock;
        private MaterialPropertyBlock _wetBlock;
        private float _tickAccum;
        private string _scannedScene;
        private bool _rescanNeeded = true;
        private float _lastWetness = -1f;

        // ---- read-outs (view state only) ----
        /// <summary>The live singleton (null before Install / after destroy).</summary>
        public static AtmosphereMoodRunner Instance { get { return _instance; } }
        public int EmissiveCount { get { return _emissives.Count; } }
        public int LampCount { get { return CountKind(EmissiveKind.Lamp); } }
        public int NeonCount { get { return CountKind(EmissiveKind.Neon); } }
        public int PuddleCount { get { return _puddles.Count; } }
        /// <summary>Per-renderer state records kept across rescans (destroyed renderers are pruned on Rescan).</summary>
        public int TrackedEmissiveCount { get { return _states.Count; } }
        /// <summary>Last wetness pushed to the puddles (_Wetness, 0..1).</summary>
        public float CurrentWetness { get; private set; }
        public float CurrentLampFlickerAmount { get; private set; }
        public float CurrentNeonFlickerAmount { get; private set; }
        public float LastPhase01 { get; private set; }
        public float LastHeat01 { get; private set; }
        public float LastTime { get; private set; }
        public int RefreshCount { get; private set; }
        public int RescanCount { get; private set; }
        public int EmissiveWriteCount { get; private set; }
        public string ScannedScene { get { return _scannedScene ?? ""; } }

        // =====================================================================================================
        //  BOOTSTRAP
        // =====================================================================================================

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        /// <summary>
        /// AfterSceneLoad hook + manual entry: creates the hidden DontDestroyOnLoad "AtmosphereMoodRunner"
        /// when none exists (or adopts an existing one). Null-safe, idempotent.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static AtmosphereMoodRunner Install()
        {
            if (_instance != null) return _instance;
            AtmosphereMoodRunner existing = null;
            try { existing = FindAnyObjectByType<AtmosphereMoodRunner>(FindObjectsInactive.Include); }
            catch (Exception) { existing = null; }
            if (existing != null)
            {
                _instance = existing;
                return existing;
            }
            GameObject go = new GameObject(RunnerObjectName);
            go.hideFlags = HideFlags.HideInHierarchy;
            _instance = go.AddComponent<AtmosphereMoodRunner>();
            try { DontDestroyOnLoad(go); } catch (Exception) { }
            return _instance;
        }

        /// <summary>Test seam: forgets the singleton reference (does not destroy the GameObject).</summary>
        public static void ResetForTests()
        {
            _instance = null;
        }

        // =====================================================================================================
        //  LIFECYCLE
        // =====================================================================================================

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            _rescanNeeded = true;
            _tickAccum = 0f;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            RestoreSteady();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (ReferenceEquals(_instance, this)) _instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _rescanNeeded = true;
            _scannedScene = null;
            _tickAccum = 0f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (float.IsNaN(dt) || dt < 0f) dt = 0f;
            _tickAccum += dt;
            if (_tickAccum < RefreshIntervalSeconds && !_rescanNeeded) return;
            if (_tickAccum >= RefreshIntervalSeconds)
            {
                _tickAccum -= RefreshIntervalSeconds * (float)Math.Floor(_tickAccum / RefreshIntervalSeconds);
            }
            string scene = SafeActiveSceneName();
            if (_rescanNeeded || !string.Equals(scene, _scannedScene ?? "", StringComparison.Ordinal))
            {
                Rescan();
            }
            Refresh(Time.time);
        }

        private static string SafeActiveSceneName()
        {
            try { return SceneManager.GetActiveScene().name ?? ""; }
            catch (Exception) { return ""; }
        }

        // =====================================================================================================
        //  DISCOVERY (scene change / manual Rescan)
        // =====================================================================================================

        /// <summary>
        /// Rebuilds the cached puddle + lamp + neon renderer lists from the active scene and re-acquires
        /// the DayNightLightingRig when none is referenced. Called on scene change, on the first tick
        /// and from tests. Never throws; skips renderers whose materials cannot be read.
        /// </summary>
        public void Rescan()
        {
            _rescanNeeded = false;
            _scannedScene = SafeActiveSceneName();
            _tickAccum = 0f;
            _emissives.Clear();
            _puddles.Clear();
            _lastWetness = -1f;
            // prune records of destroyed renderers; live ones keep their base / last-written values across rescans
            for (int i = _states.Count - 1; i >= 0; i--)
            {
                EmissiveEntry st = _states[i];
                if (st == null || st.Renderer == null) _states.RemoveAt(i);
            }
            if (_readBlock == null) _readBlock = new MaterialPropertyBlock();
            if (_writeBlock == null) _writeBlock = new MaterialPropertyBlock();
            if (_wetBlock == null) _wetBlock = new MaterialPropertyBlock();
            RescanCount++;

            Renderer[] all;
            try { all = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude); }
            catch (Exception) { all = new Renderer[0]; }

            int lampIndex = 0;
            int neonIndex = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null) continue;
                Material[] mats;
                try { mats = r.sharedMaterials; }
                catch (Exception) { continue; }
                if (mats == null || mats.Length == 0) continue;
                string rname = SafeRendererName(r);

                bool isPuddle = false;
                Color best = new Color(0f, 0f, 0f, 0f);
                float bestMax = 0f;
                bool sawNeon = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;
                    string matName = mat.name ?? "";
                    string shaderName = "";
                    try { if (mat.shader != null) shaderName = mat.shader.name ?? ""; }
                    catch (Exception) { shaderName = ""; }

                    if (IsPuddleMaterial(matName, shaderName)) isPuddle = true;
                    if (IsExcludedSteadyMaterial(matName)) continue;

                    Color e;
                    try
                    {
                        if (!mat.HasProperty(EmissionColorProperty)) continue;
                        e = mat.GetColor(EmissionColorProperty);
                    }
                    catch (Exception) { continue; }
                    float mx = Mathf.Max(Mathf.Abs(e.r), Mathf.Max(Mathf.Abs(e.g), Mathf.Abs(e.b)));
                    if (mx <= MinEmissiveComponent) continue;

                    if (ClassifyKind(matName, rname) == EmissiveKind.Neon) sawNeon = true;
                    if (mx > bestMax) { bestMax = mx; best = e; }
                }

                if (isPuddle || rname.StartsWith(PuddleRendererPrefix, StringComparison.Ordinal))
                {
                    _puddles.Add(r);
                }
                if (bestMax <= 0f) continue;

                EmissiveKind kind = sawNeon ? EmissiveKind.Neon : EmissiveKind.Lamp;   // neon wins when a renderer has both
                int index = kind == EmissiveKind.Neon ? neonIndex++ : lampIndex++;
                EmissiveEntry entry = FindState(r);
                if (entry == null)
                {
                    entry = new EmissiveEntry();
                    entry.Renderer = r;
                    entry.MaterialBase = best;
                    entry.ActiveBase = best;
                    entry.LastApplied = best;
                    entry.HasApplied = false;
                    entry.LastMultiplier = 1f;
                    entry.AdoptExternal = true;
                    _states.Add(entry);
                }
                else if (!Approximately(entry.MaterialBase, best))
                {
                    // the shared material's base emission itself changed: restart from it and ignore the
                    // stale override on the renderer (it is this runner's old dimmed/boosted value)
                    entry.MaterialBase = best;
                    entry.ActiveBase = best;
                    entry.LastApplied = best;
                    entry.HasApplied = false;
                    entry.LastMultiplier = 1f;
                    entry.AdoptExternal = false;
                }
                // else: same material base -> keep ActiveBase / LastApplied / LastMultiplier / HasApplied, so a
                // rescan mid-dip recognises the renderer's MPB as this runner's own write (MINOR-1).
                entry.Kind = kind;
                entry.Index = index;
                _emissives.Add(entry);
            }

            if (lightingRig == null)
            {
                try { lightingRig = FindAnyObjectByType<DayNightLightingRig>(FindObjectsInactive.Exclude); }
                catch (Exception) { lightingRig = null; }
            }
        }

        private EmissiveEntry FindState(Renderer r)
        {
            for (int i = 0; i < _states.Count; i++)
            {
                EmissiveEntry st = _states[i];
                if (st != null && ReferenceEquals(st.Renderer, r)) return st;
            }
            return null;
        }

        private static string SafeRendererName(Renderer r)
        {
            try
            {
                if (r.gameObject != null && !string.IsNullOrEmpty(r.gameObject.name)) return r.gameObject.name;
            }
            catch (Exception) { }
            try { return r.name ?? ""; }
            catch (Exception) { return ""; }
        }

        /// <summary>Puddle material convention: material name "M_Puddle*" or the Underlord/PuddleWet shader.</summary>
        public static bool IsPuddleMaterial(string materialName, string shaderName)
        {
            string m = materialName ?? "";
            if (m.StartsWith(PuddleMaterialName, StringComparison.Ordinal)) return true;
            return string.Equals(shaderName ?? "", PuddleShaderName, StringComparison.Ordinal);
        }

        /// <summary>Steady lights that are not lamps or neon: lit windows, curtains, blinds, house glass.</summary>
        private static bool IsExcludedSteadyMaterial(string materialName)
        {
            string m = (materialName ?? "").ToLowerInvariant();
            return m.Contains("room_") || m.Contains("curtain") || m.Contains("blind") || m.Contains("house_glass") || m.Contains("window");
        }

        /// <summary>Neon convention: "neon" in the material or renderer name, or a sign face material "M_Sign_*".</summary>
        public static bool IsNeonConvention(string materialName, string rendererName)
        {
            string m = (materialName ?? "").ToLowerInvariant();
            string r = (rendererName ?? "").ToLowerInvariant();
            if (m.Contains("neon") || r.Contains("neon")) return true;
            if (m.StartsWith("m_sign_", StringComparison.Ordinal)) return true;
            return r.Contains("sign");
        }

        private static EmissiveKind ClassifyKind(string materialName, string rendererName)
        {
            return IsNeonConvention(materialName, rendererName) ? EmissiveKind.Neon : EmissiveKind.Lamp;
        }

        // =====================================================================================================
        //  INPUTS (phase from the lighting rig, heat from the live game state)
        // =====================================================================================================

        /// <summary>Normalized time of day 0..1: the lighting rig's TimeOfDay01 when alive, else fallbackPhase01.</summary>
        public float CurrentPhase01()
        {
            if (lightingRig != null) return lightingRig.TimeOfDay01;
            return fallbackPhase01;
        }

        /// <summary>Heat 0..1 of the player's current city (0 when no game is running / no city).</summary>
        public float CurrentHeat01()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.State == null || gm.Config == null || gm.State.player == null) return 0f;
                CityState city = gm.State.FindCity(gm.State.player.currentCityId);
                if (city == null) return 0f;
                int max = gm.Config.heatMax > 0 ? gm.Config.heatMax : 100;
                float h = city.heat / (float)max;
                if (float.IsNaN(h) || h < 0f) return 0f;
                if (h > 1f) return 1f;
                return h;
            }
            catch (Exception) { return 0f; }
        }

        // =====================================================================================================
        //  APPLY
        // =====================================================================================================

        /// <summary>
        /// Applies the mood for the given game time (seconds, Time.time): puddle _Wetness from
        /// WeatherMood.EffectiveWetness(phase, heat, drizzleSeed) and lamp / neon _EmissionColor multipliers
        /// from WeatherMood. Public so tests and probes can evaluate one tick directly.
        /// </summary>
        public void Refresh(float time)
        {
            float phase = CurrentPhase01();
            float heat = CurrentHeat01();
            LastPhase01 = phase;
            LastHeat01 = heat;
            LastTime = time;
            RefreshCount++;

            float wetness = WeatherMood.EffectiveWetness(phase, heat, drizzleSeed);
            CurrentWetness = wetness;
            // Clean look (round 3, user "no more flashing lights"): lamps and neon stay STEADY at multiplier 1.
            // WeatherMood.LampFlicker / NeonFlicker / NeonPulse pure rules remain unchanged (WeatherMoodTests); the
            // runner simply no longer applies any flicker or pulse to town emissives.
            float lampAmount = 0f;
            float neonAmount = 0f;
            CurrentLampFlickerAmount = lampAmount;
            CurrentNeonFlickerAmount = neonAmount;
            bool motion = false;

            ApplyPuddles(wetness);
            ApplyEmissives(time, motion, lampAmount, neonAmount);
        }

        private void ApplyPuddles(float wetness)
        {
            int n = _puddles.Count;
            if (n == 0) return;
            bool changed = _lastWetness < 0f || Mathf.Abs(wetness - _lastWetness) > WetnessEpsilon;
            if (!changed) return;
            if (_wetBlock == null) _wetBlock = new MaterialPropertyBlock();
            for (int i = 0; i < n; i++)
            {
                Renderer r = _puddles[i];
                if (r == null) continue;
                // read-modify-write the SAME block so PlanarReflectionSurface's _ReflectionTex survives
                r.GetPropertyBlock(_wetBlock);
                _wetBlock.SetFloat(WetnessId, wetness);
                r.SetPropertyBlock(_wetBlock);
            }
            _lastWetness = wetness;
        }

        private void ApplyEmissives(float time, bool motion, float lampAmount, float neonAmount)
        {
            int n = _emissives.Count;
            if (n == 0) return;
            if (_readBlock == null) _readBlock = new MaterialPropertyBlock();
            if (_writeBlock == null) _writeBlock = new MaterialPropertyBlock();
            for (int i = 0; i < n; i++)
            {
                EmissiveEntry e = _emissives[i];
                Renderer r = e.Renderer;
                if (r == null) continue;

                float mul = 1f;
                if (motion)
                {
                    if (e.Kind == EmissiveKind.Neon)
                    {
                        mul = WeatherMood.NeonPulse(time, e.Index) * WeatherMood.NeonFlicker(time, e.Index, neonAmount);
                    }
                    else
                    {
                        mul = WeatherMood.LampFlicker(time, e.Index, lampAmount);
                    }
                }
                // lamps only dim (<= 1); neon breathes 0.97..1.03 around 1 (pulse) and dips to 0.55 at most
                if (float.IsNaN(mul) || mul > WeatherMood.NeonPulseMax) mul = WeatherMood.NeonPulseMax;
                if (mul < WeatherMood.MinFlickerMultiplier) mul = WeatherMood.MinFlickerMultiplier;

                // Compose with whatever is on the renderer right now (material base or the lighting rig's boost).
                r.GetPropertyBlock(_readBlock);
                Color external = _readBlock.HasColor(EmissionColorId) ? _readBlock.GetColor(EmissionColorId) : e.MaterialBase;
                bool changed = false;
                if (!e.HasApplied)
                {
                    // first sight: adopt what is already on the renderer (material base or an external boost);
                    // after a material-base reset the override is stale (our own old value) -> use MaterialBase
                    e.ActiveBase = e.AdoptExternal ? external : e.MaterialBase;
                    e.AdoptExternal = true;
                    changed = true;
                }
                else if (!Approximately(external, e.LastApplied))
                {
                    e.ActiveBase = external;
                    changed = true;
                }

                if (!changed && Mathf.Abs(mul - e.LastMultiplier) <= 1e-5f) continue;

                bool steadyNoOverride = Mathf.Abs(mul - 1f) < 1e-6f && !e.HasApplied && Approximately(external, e.MaterialBase);
                if (!steadyNoOverride)
                {
                    Color outColor = new Color(e.ActiveBase.r * mul, e.ActiveBase.g * mul, e.ActiveBase.b * mul, e.ActiveBase.a);
                    _writeBlock.Clear();
                    _writeBlock.SetColor(EmissionColorId, outColor);
                    r.SetPropertyBlock(_writeBlock);
                    e.LastApplied = outColor;
                    e.HasApplied = true;
                    EmissiveWriteCount++;
                }
                e.LastMultiplier = mul;
            }
        }

        /// <summary>Writes the steady base (multiplier 1) back to every renderer this runner modulated (OnDisable).</summary>
        private void RestoreSteady()
        {
            if (_emissives.Count == 0 || _writeBlock == null) return;
            for (int i = 0; i < _emissives.Count; i++)
            {
                EmissiveEntry e = _emissives[i];
                Renderer r = e.Renderer;
                if (r == null || !e.HasApplied) continue;
                if (Mathf.Abs(e.LastMultiplier - 1f) < 1e-6f) continue;
                _writeBlock.Clear();
                _writeBlock.SetColor(EmissionColorId, e.ActiveBase);
                r.SetPropertyBlock(_writeBlock);
                e.LastApplied = e.ActiveBase;
                e.LastMultiplier = 1f;
            }
        }

        private static bool Approximately(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) <= EmissionChangeEpsilon
                && Mathf.Abs(a.g - b.g) <= EmissionChangeEpsilon
                && Mathf.Abs(a.b - b.b) <= EmissionChangeEpsilon
                && Mathf.Abs(a.a - b.a) <= EmissionChangeEpsilon;
        }

        private int CountKind(EmissiveKind kind)
        {
            int n = 0;
            for (int i = 0; i < _emissives.Count; i++) if (_emissives[i].Kind == kind) n++;
            return n;
        }
    }
}
