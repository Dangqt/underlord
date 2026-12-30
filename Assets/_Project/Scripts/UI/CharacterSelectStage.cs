using System;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;
using UnityEngine;

namespace Underlord.UI
{
    /// <summary>
    /// Hero 3D stage for the full-screen Character Select screen ("The Lineup"): promotes the old
    /// 136 x 200 CharacterPreviewStage portrait to a full-height hero render. A self-contained
    /// studio rig (own root "CSEL_HeroStage" at (0, -1000, 0), one camera on layer 31, three point
    /// lights and one 720 x 900 RenderTexture) renders the selected playable character's imported
    /// model (Resources/Characters/Char_&lt;characterId&gt;) into a texture that CharacterSelectUI
    /// shows in the CSEL_Hero_Stage RawImage. No gameplay changes, no WorldState access, no UI
    /// mutation: it only renders.
    ///
    /// Rig (built lazily on the first Show that finds a model; nothing exists before that):
    ///   CSEL_HeroStage (root, world (0, -1000, 0))          - NOT DontDestroyOnLoad; destroyed by Dispose
    ///     CSEL_HeroCamera   Camera, child at (0, 1.0, 4.75) looking at (0, 0.98, 0):
    ///                       clearFlags SolidColor, backgroundColor (0, 0, 0, 0) transparent,
    ///                       cullingMask = 1 &lt;&lt; StageLayer (31), targetTexture = CSEL_HeroRT
    ///                       (720 x 900, 16-bit depth, ARGB32, Bilinear, Clamp), FOV 28, near 0.1,
    ///                       far 22 -> a ~1.8 m body fills ~90 % of the 4:5 hero render.
    ///                       enabled only while a character is shown.
    ///     CSEL_HeroKeyLight   point (1.4, 2.1, 2.8)   warm (1, 0.92, 0.82)   intensity 3.5  range 9
    ///     CSEL_HeroFillLight  point (-1.7, 1.5, 1.9)  cool (0.72, 0.82, 1)   intensity 1.2  range 9
    ///     CSEL_HeroRimLight   point (0, 2.0, -2.3)    amber (1, 0.72, 0.30)  intensity 2.2  range 9
    ///     Character_*_*       the hero model (spawned under the rig, origin at the feet, front +Z
    ///                         facing the camera, posed by ApplyPose every visible frame).
    ///   All three are point lights (never directional: a directional light would light the whole
    ///   world); shadows None; children of a root at y = -1000 with range 9 m, so only geometry
    ///   within 9 m of the rig (the hero model) is ever affected. Disabled when nothing is shown.
    ///
    /// Layer: the camera only draws StageLayer = 31 (free in ProjectSettings/TagManager.asset:
    /// layers 9..31 are unnamed, 31 is the highest free slot); Show() sets every Transform of the
    /// spawned model to layer 31. Nothing on layer 31 exists in the world, so other cameras never
    /// see the hero stage.
    ///
    /// Spawning (identical to CharacterPreviewStage): CharacterAssembler.Spawn(CharacterPresets.
    /// CustomerDefault() with ModelKey = "Char_&lt;id&gt;", DisplayName = ""): the non-player preset
    /// path also attaches a world-space nameplate (CharacterNameplate) and a CharacterFillLight
    /// child - SpawnModel destroys the nameplate (the dossier prints the name) and switches the
    /// fill light off (the rig's three lights light the stage instead); all colliders are disabled
    /// (a stage never collides). Model lookup is CharacterModelLibrary.Load("Char_&lt;id&gt;") - a
    /// missing model returns false from Show() (the UI shows its initials medallion hero instead).
    ///
    /// Motion: Character Select is a Meta (timeScale 0) screen, so Update() ticks on
    /// Time.unscaledDeltaTime:
    ///   - idle turntable: IdleDegreesPerSecond (18) deg/s, wrapped into [0, 360);
    ///   - drag-rotate: RotateBy(deltaDeg) adds to the yaw and holds the idle spin for
    ///     DragHoldSeconds (0.6 s) so a drag never fights the turntable;
    ///   - breathing sway: BreathSwayDegrees(t) = 0.6 deg * sin(2*pi*0.6 Hz * t) added to the yaw;
    ///   - vertical bob: BobOffset(t) = 0.012 m * sin(2*pi*0.35 Hz * t);
    ///   - swap crossfade on Show(newId): SwapScale(t) eases the model scale 0.94 -> 1 over
    ///     SwapSeconds (0.22 s) (the model is swapped immediately; the scale-in is the visible
    ///     dip - allocation-free, no extra quad / material).
    /// Update() returns immediately when hidden or without a model (no per-frame work hidden), and
    /// ApplyPose() only writes the transform when the yaw / height / scale actually moved.
    ///
    /// Test seams / pure pieces (engine-free): ModelKeyFor(characterId), WrapDegrees(deg),
    /// IdleStep(yaw, unscaledDt), BreathSwayDegrees(timeSeconds), BobOffset(timeSeconds),
    /// SwapScale(elapsed), ShowOverride (static Func&lt;string, bool&gt;: when set, Show calls the
    /// hook with the trimmed character id instead of touching the 3D rig), ResetForTests().
    ///
    /// UNITY-UNVERIFIED (no Editor on this machine): actual rendered framing (whether 4.75 m /
    /// FOV 28 fills the 720 x 900 hero render for 1.66-1.9 m models), light balance, URP additional
    /// light budget for 3 point lights on layer 31, transparent-background compositing of the
    /// hero RawImage over the character-select backdrop, real-time cost of a 720 x 900 RT at
    /// timeScale 0, and whether the RawImage alpha crossfade in CharacterSelectUI reads correctly.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Character Select Stage")]
    public sealed class CharacterSelectStage : MonoBehaviour
    {
        // ------------------------------------------------------------------ constants

        /// <summary>Dedicated stage layer: 31 is free in TagManager.asset (layers 9..31 are unnamed).</summary>
        public const int StageLayer = 31;
        public const int TextureWidth = 720;
        public const int TextureHeight = 900;

        public const string RigRootName = "CSEL_HeroStage";
        public const string CameraNodeName = "CSEL_HeroCamera";
        public const string KeyLightName = "CSEL_HeroKeyLight";
        public const string FillLightName = "CSEL_HeroFillLight";
        public const string RimLightName = "CSEL_HeroRimLight";
        public const string TextureName = "CSEL_HeroRT";

        public const float RigY = -1000f;
        public const float IdleDegreesPerSecond = 18f;
        public const float InitialYaw = 0f;
        public const float FieldOfView = 28f;
        public const float NearClip = 0.1f;
        public const float FarClip = 22f;

        public const float KeyIntensity = 3.5f;
        public const float FillIntensity = 1.2f;
        public const float RimIntensity = 2.2f;
        public const float LightRange = 9f;

        /// <summary>Breathing yaw sway amplitude in degrees (+/-).</summary>
        public const float BreathSwayDegreesMax = 0.6f;
        /// <summary>Breathing yaw sway frequency in Hz.</summary>
        public const float BreathFrequencyHz = 0.6f;
        /// <summary>Vertical bob amplitude in metres (+/-).</summary>
        public const float BobAmplitude = 0.012f;
        /// <summary>Vertical bob frequency in Hz.</summary>
        public const float BobFrequencyHz = 0.35f;
        /// <summary>Swap crossfade (scale-in) duration in seconds.</summary>
        public const float SwapSeconds = 0.22f;
        /// <summary>Model scale at the start of the swap crossfade (-> 1 at SwapSeconds).</summary>
        public const float SwapScaleFrom = 0.94f;
        /// <summary>Seconds the idle turntable holds after a manual RotateBy (drag).</summary>
        public const float DragHoldSeconds = 0.6f;
        /// <summary>Largest unscaled step consumed in one Update (protects against long hitches).</summary>
        public const float MaxStepSeconds = 0.1f;

        public static readonly Vector3 CameraPosition = new Vector3(0f, 1.0f, 4.75f);
        public static readonly Vector3 CameraTarget = new Vector3(0f, 0.98f, 0f);
        public static readonly Vector3 KeyLightPosition = new Vector3(1.4f, 2.1f, 2.8f);
        public static readonly Vector3 FillLightPosition = new Vector3(-1.7f, 1.5f, 1.9f);
        public static readonly Vector3 RimLightPosition = new Vector3(0f, 2.0f, -2.3f);
        public static readonly Color KeyColor = new Color(1f, 0.92f, 0.82f, 1f);
        public static readonly Color FillColor = new Color(0.72f, 0.82f, 1f, 1f);
        public static readonly Color RimColor = new Color(1f, 0.72f, 0.30f, 1f);

        /// <summary>
        /// Test seam: when set, Show(characterId) hands the trimmed id to the hook and returns its
        /// result without touching the 3D rig (no rig, RT or model is built). Null in production.
        /// </summary>
        public static Func<string, bool> ShowOverride;

        // ------------------------------------------------------------------ state

        private GameObject _rig;
        private Camera _camera;
        private RenderTexture _texture;
        private GameObject _model;
        private Transform _modelTransform;
        private Transform _host;
        private string _currentId = "";
        private bool _visible;
        private float _yaw;
        private float _time;
        private float _swapT = SwapSeconds;
        private float _dragHold;
        private float _appliedYaw;
        private float _appliedY;
        private float _appliedScale;
        private bool _poseApplied;

        // ------------------------------------------------------------------ read-outs

        /// <summary>The 720 x 900 hero RenderTexture (null before the first Show with a model / after Dispose).</summary>
        public RenderTexture Texture { get { return _texture; } }

        /// <summary>True while a model is on the hero stage and the stage camera is enabled.</summary>
        public bool IsShowing { get { return _visible; } }

        /// <summary>Character id currently on the stage ("" when hidden / no model).</summary>
        public string CurrentCharacterId { get { return _currentId; } }

        /// <summary>The spawned hero model root (null before the first Show with a model / after Dispose).</summary>
        public GameObject Model { get { return _model; } }

        /// <summary>The stage rig root "CSEL_HeroStage" (null before the first Show with a model / after Dispose).</summary>
        public GameObject Rig { get { return _rig; } }

        /// <summary>The hero camera (null before the first Show with a model / after Dispose).</summary>
        public Camera StageCamera { get { return _camera; } }

        /// <summary>Current turntable yaw in degrees (0..360, without the breathing sway).</summary>
        public float Yaw { get { return _yaw; } }

        /// <summary>0..1 progress of the swap crossfade (1 when settled).</summary>
        public float SwapProgress { get { return Mathf.Clamp01(_swapT / SwapSeconds); } }

        /// <summary>Number of Show() calls handled since creation (diagnostic / tests).</summary>
        public int ShowCalls { get; private set; }

        /// <summary>Number of hero models spawned since creation (diagnostic / tests).</summary>
        public int ModelSpawns { get; private set; }

        // ------------------------------------------------------------------ pure helpers

        /// <summary>Model key for a character id: "Char_" + id ("" for an empty id).</summary>
        public static string ModelKeyFor(string characterId)
        {
            string id = characterId == null ? "" : characterId.Trim();
            return id.Length == 0 ? "" : CharacterSelectFormat.ModelKeyPrefix + id;
        }

        /// <summary>Wraps an angle in degrees into [0, 360). NaN -&gt; 0.</summary>
        public static float WrapDegrees(float deg)
        {
            if (float.IsNaN(deg) || float.IsInfinity(deg)) return 0f;
            float next = deg % 360f;
            if (next < 0f) next += 360f;
            return next == 360f ? 0f : next;
        }

        /// <summary>Idle turntable step: yaw + IdleDegreesPerSecond * max(0, unscaledDt), wrapped into [0, 360).</summary>
        public static float IdleStep(float yawDeg, float unscaledDt)
        {
            float dt = unscaledDt > 0f ? unscaledDt : 0f;
            if (float.IsNaN(dt) || float.IsInfinity(dt)) dt = 0f;
            return WrapDegrees(yawDeg + IdleDegreesPerSecond * dt);
        }

        /// <summary>Breathing sway in degrees: +/- BreathSwayDegreesMax * sin(2*pi*BreathFrequencyHz*t).</summary>
        public static float BreathSwayDegrees(float timeSeconds)
        {
            float t = timeSeconds > 0f ? timeSeconds : 0f;
            if (float.IsNaN(t) || float.IsInfinity(t)) t = 0f;
            return BreathSwayDegreesMax * Mathf.Sin(2f * Mathf.PI * BreathFrequencyHz * t);
        }

        /// <summary>Vertical bob in metres: +/- BobAmplitude * sin(2*pi*BobFrequencyHz*t).</summary>
        public static float BobOffset(float timeSeconds)
        {
            float t = timeSeconds > 0f ? timeSeconds : 0f;
            if (float.IsNaN(t) || float.IsInfinity(t)) t = 0f;
            return BobAmplitude * Mathf.Sin(2f * Mathf.PI * BobFrequencyHz * t);
        }

        /// <summary>Swap crossfade scale: SwapScaleFrom -&gt; 1 over SwapSeconds with ease-out cubic.</summary>
        public static float SwapScale(float elapsed)
        {
            float t = elapsed <= 0f ? 0f : (elapsed >= SwapSeconds ? 1f : elapsed / SwapSeconds);
            if (float.IsNaN(t)) t = 0f;
            float inv = 1f - t;
            float eased = 1f - inv * inv * inv;
            return SwapScaleFrom + (1f - SwapScaleFrom) * eased;
        }

        /// <summary>Test seam: clears ShowOverride between harness cases.</summary>
        public static void ResetForTests()
        {
            ShowOverride = null;
        }

        // ------------------------------------------------------------------ ensure / show / hide / dispose

        /// <summary>
        /// Binds the stage to a UI root (idempotent, null-safe) and returns this stage. The 3D rig
        /// itself is built lazily on the first Show that finds a model, so nothing is allocated
        /// while every preview model is missing.
        /// </summary>
        public CharacterSelectStage Ensure(Transform uiRoot)
        {
            if (uiRoot != null) _host = uiRoot;
            return this;
        }

        /// <summary>
        /// Puts character <paramref name="characterId"/> on the hero stage: model key "Char_" + id
        /// via CharacterModelLibrary.Load; a missing model hides the stage and returns false (the
        /// UI keeps its initials medallion hero). The same id already showing is a no-op that
        /// returns true; a different id destroys the old model and spawns the new one immediately,
        /// restarting the swap crossfade and resetting the yaw. Returns true when the character is
        /// showing.
        /// </summary>
        public bool Show(string characterId)
        {
            ShowCalls++;
            string id = characterId == null ? "" : characterId.Trim();
            Func<string, bool> hook = ShowOverride;
            if (hook != null)
            {
                bool hooked = false;
                try { hooked = hook(id); }
                catch (Exception) { hooked = false; }
                if (!hooked)
                {
                    _currentId = "";
                    _visible = false;
                    return false;
                }
                _currentId = id;
                _visible = true;
                return true;
            }

            if (id.Length == 0) { Hide(); return false; }
            string key = ModelKeyFor(id);
            GameObject prefab = null;
            try { prefab = CharacterModelLibrary.Load(key); }
            catch (Exception) { prefab = null; }
            if (prefab == null) { Hide(); return false; }

            EnsureRig();
            if (_rig == null || _camera == null) { Hide(); return false; }

            if (_visible && _currentId == id && _model != null)
            {
                if (_camera != null) _camera.enabled = true;
                if (!_rig.activeSelf) _rig.SetActive(true);
                return true;
            }

            DestroyModel();
            GameObject model = SpawnModel(key);
            if (model == null) { Hide(); return false; }
            _model = model;
            _modelTransform = model.transform;
            _currentId = id;
            _visible = true;
            _yaw = InitialYaw;
            _time = 0f;
            _dragHold = 0f;
            _swapT = 0f;
            _poseApplied = false;
            ApplyPose();
            if (!_rig.activeSelf) _rig.SetActive(true);
            if (_camera != null) _camera.enabled = true;
            return true;
        }

        /// <summary>Stops the stage: camera off, rig inactive, model kept (hidden). Model id is cleared so a later Show rebuilds.</summary>
        public void Hide()
        {
            _visible = false;
            _currentId = "";
            if (_camera != null) _camera.enabled = false;
            if (_rig != null && _rig.activeSelf) _rig.SetActive(false);
            if (_model != null && _model.activeSelf) _model.SetActive(false);
        }

        /// <summary>Destroys the model, the RenderTexture, the rig (camera + lights) and forgets them. Idempotent; null-safe.</summary>
        public void Dispose()
        {
            _visible = false;
            _currentId = "";
            DestroyModel();
            if (_camera != null)
            {
                _camera.enabled = false;
                _camera.targetTexture = null;
            }
            if (_texture != null)
            {
                try { _texture.Release(); } catch (Exception) { }
                DestroySafe(_texture);
            }
            if (_rig != null) DestroySafe(_rig);
            _camera = null;
            _texture = null;
            _rig = null;
            _host = null;
        }

        // ------------------------------------------------------------------ rotation / motion API

        /// <summary>Adds to the turntable yaw (drag-rotate: negative dragDx * 0.35 deg/px) and holds the idle spin for DragHoldSeconds.</summary>
        public void RotateBy(float deltaDeg)
        {
            if (float.IsNaN(deltaDeg) || float.IsInfinity(deltaDeg)) return;
            _yaw = WrapDegrees(_yaw + deltaDeg);
            _dragHold = DragHoldSeconds;
            if (_visible && _modelTransform != null) ApplyPose();
        }

        /// <summary>Resets the turntable yaw to InitialYaw and releases any drag hold.</summary>
        public void ResetYaw()
        {
            _yaw = InitialYaw;
            _dragHold = 0f;
            if (_visible && _modelTransform != null) ApplyPose();
        }

        // ------------------------------------------------------------------ lifecycle

        private void OnDisable()
        {
            Hide();
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private void Update()
        {
            if (!_visible || _modelTransform == null) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            if (dt > MaxStepSeconds) dt = MaxStepSeconds;
            _time += dt;
            if (_dragHold > 0f)
            {
                _dragHold -= dt;
                if (_dragHold < 0f) _dragHold = 0f;
            }
            if (_dragHold <= 0f) _yaw = IdleStep(_yaw, dt);
            if (_swapT < SwapSeconds)
            {
                _swapT += dt;
                if (_swapT > SwapSeconds) _swapT = SwapSeconds;
            }
            ApplyPose();
        }

        private void ApplyPose()
        {
            Transform t = _modelTransform;
            if (t == null) return;
            float yaw = WrapDegrees(_yaw + BreathSwayDegrees(_time));
            float y = BobOffset(_time);
            float scale = SwapScale(_swapT);
            if (_poseApplied
                && Mathf.Abs(Mathf.DeltaAngle(_appliedYaw, yaw)) < 0.002f
                && Mathf.Abs(_appliedY - y) < 0.00005f
                && Mathf.Abs(_appliedScale - scale) < 0.0002f)
                return;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            t.localPosition = new Vector3(0f, y, 0f);
            t.localScale = new Vector3(scale, scale, scale);
            _appliedYaw = yaw;
            _appliedY = y;
            _appliedScale = scale;
            _poseApplied = true;
        }

        // ------------------------------------------------------------------ rig

        private void EnsureRig()
        {
            if (_rig != null) return;

            GameObject rig = new GameObject(RigRootName);
            if (_host != null) rig.transform.SetParent(_host, false);
            rig.transform.position = new Vector3(0f, RigY, 0f);
            rig.transform.rotation = Quaternion.identity;
            rig.layer = StageLayer;

            RenderTexture rt = new RenderTexture(TextureWidth, TextureHeight, 16, RenderTextureFormat.ARGB32);
            rt.name = TextureName;
            rt.filterMode = FilterMode.Bilinear;
            rt.wrapMode = TextureWrapMode.Clamp;
            rt.antiAliasing = 1;
            rt.useMipMap = false;
            rt.autoGenerateMips = false;
            try { rt.Create(); } catch (Exception) { }
            _texture = rt;

            GameObject camGo = new GameObject(CameraNodeName);
            camGo.transform.SetParent(rig.transform, false);
            camGo.transform.localPosition = CameraPosition;
            Vector3 toTarget = CameraTarget - CameraPosition;
            if (toTarget.sqrMagnitude < 1e-8f) toTarget = new Vector3(0f, 0f, -1f);
            camGo.transform.localRotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            camGo.layer = StageLayer;
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << StageLayer;
            cam.targetTexture = rt;
            cam.fieldOfView = FieldOfView;
            cam.nearClipPlane = NearClip;
            cam.farClipPlane = FarClip;
            cam.orthographic = false;
            cam.enabled = false;
            _camera = cam;

            CreatePointLight(rig.transform, KeyLightName, KeyLightPosition, KeyColor, KeyIntensity, LightRange);
            CreatePointLight(rig.transform, FillLightName, FillLightPosition, FillColor, FillIntensity, LightRange);
            CreatePointLight(rig.transform, RimLightName, RimLightPosition, RimColor, RimIntensity, LightRange);

            rig.SetActive(false);
            _rig = rig;
        }

        private static Light CreatePointLight(Transform parent, string name, Vector3 localPosition, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.layer = StageLayer;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;          // point, never directional (a directional light would light the whole world)
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
            return light;
        }

        // ------------------------------------------------------------------ model

        private GameObject SpawnModel(string key)
        {
            GameObject model = null;
            try
            {
                CharacterRecipe recipe = CharacterPresets.CustomerDefault();
                recipe.ModelKey = key;
                CharacterFamilyStyle.ApplyToRecipe(recipe, key);
                recipe.DisplayName = "";
                Transform parent = _rig != null ? _rig.transform : null;
                model = CharacterAssembler.Spawn(recipe, parent, new Vector3(0f, RigY, 0f), InitialYaw);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("CharacterSelectStage: Spawn('" + key + "') failed: " + ex.Message);
                return null;
            }
            if (model == null) return null;

            // The non-player Spawn path attaches a world-space nameplate and a fill light: the
            // dossier already prints the name and the rig has its own three lights -> strip both.
            CharacterNameplate[] plates = model.GetComponentsInChildren<CharacterNameplate>(true);
            if (plates != null)
            {
                for (int i = 0; i < plates.Length; i++)
                    if (plates[i] != null) DestroySafe(plates[i].gameObject);
            }
            CharacterFillLight[] fills = model.GetComponentsInChildren<CharacterFillLight>(true);
            if (fills != null)
            {
                for (int i = 0; i < fills.Length; i++)
                    if (fills[i] != null) fills[i].gameObject.SetActive(false);
            }

            SetLayerRecursive(model, StageLayer);
            Collider[] colliders = model.GetComponentsInChildren<Collider>(true);
            if (colliders != null)
            {
                for (int i = 0; i < colliders.Length; i++)
                    if (colliders[i] != null) colliders[i].enabled = false;
            }
            model.SetActive(true);
            ModelSpawns++;
            return model;
        }

        private void DestroyModel()
        {
            if (_model == null)
            {
                _model = null;
                _modelTransform = null;
                return;
            }
            DestroySafe(_model);
            _model = null;
            _modelTransform = null;
        }

        private static void SetLayerRecursive(GameObject root, int layer)
        {
            if (root == null) return;
            root.layer = layer;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            if (all == null) return;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                GameObject go = all[i].gameObject;
                if (go != null) go.layer = layer;
            }
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
