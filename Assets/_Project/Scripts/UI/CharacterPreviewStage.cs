using System;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;
using UnityEngine;

namespace Underlord.UI
{
    /// <summary>
    /// Live 3D turntable preview for the Character Select detail strip: a self-contained studio
    /// rig (own root "CSEL_PreviewStage" at (0, -1000, 0), one portrait camera, three point
    /// lights and one 300 x 420 RenderTexture) that renders the selected playable character's
    /// imported model (Resources/Characters/Char_&lt;characterId&gt;) into a texture that
    /// CharacterSelectUI shows in a RawImage. Makes no gameplay changes and touches no state.
    ///
    /// Rig (built lazily on the first Show that finds a model; nothing exists before that):
    ///   CSEL_PreviewStage (root, world (0, -1000, 0))      — NOT DontDestroyOnLoad; destroyed by Dispose
    ///     CSEL_PreviewCamera  Camera, child at (0, 1.02, 4.1) looking at (0, 0.98, 0):
    ///                         clearFlags SolidColor, backgroundColor (0, 0, 0, 0) transparent,
    ///                         cullingMask = 1 &lt;&lt; PreviewLayer (31), targetTexture = CSEL_PreviewRT
    ///                         (300 x 420, 16-bit depth, ARGB32, Bilinear, Clamp), FOV 27, near 0.1,
    ///                         far 20 -> a ~1.8 m body fills ~90 % of the portrait with margin.
    ///                         enabled only while a character is shown.
    ///     CSEL_PreviewKeyLight   point (1.3, 2.0, 2.6)  warm (1, 0.92, 0.82)  intensity 3.5  range 9
    ///     CSEL_PreviewFillLight  point (-1.6, 1.4, 1.8) cool (0.72, 0.82, 1)  intensity 1.2  range 9
    ///     CSEL_PreviewRimLight   point (0, 1.9, -2.2)   amber (1, 0.72, 0.30) intensity 2.2  range 9
    ///     Character_*_*          the preview model (spawned under the rig, origin at the feet,
    ///                            front +Z facing the camera, rotated by Yaw each frame).
    ///   All four are point lights (NOT directional: a directional light would light the whole
    ///   world); shadows None. They are children of a root at y = -1000 with range 9 m, so only
    ///   geometry within 9 m of the rig (the preview model) is ever affected — the street / map
    ///   at y ~ 0 is untouched. Disabled when no character is shown.
    ///
    /// Layer: the camera only draws PreviewLayer = 31 (free in ProjectSettings/TagManager.asset:
    /// layers 9..31 are unnamed, 31 is the highest free slot); Show() sets every Transform of the
    /// spawned model to layer 31. The rig root/camera/lights also live on layer 31; nothing on
    /// layer 31 exists in the world, so other cameras never see the preview stage.
    ///
    /// Spawning: CharacterAssembler.Spawn(CharacterPresets.CustomerDefault() with ModelKey =
    /// "Char_&lt;id&gt;", DisplayName = ""): the non-player preset path also attaches a world-space
    /// nameplate (CharacterNameplate) and a CharacterFillLight child — Show() destroys the
    /// nameplate (the strip already prints the name) and switches the fill light off (the rig's
    /// three lights light the studio instead); all colliders are disabled (a preview never
    /// collides). Model lookup is CharacterModelLibrary.Load("Char_&lt;id&gt;") — a missing model
    /// returns false from Show() (the UI keeps its initials medallion fallback).
    ///
    /// Spin: Character Select is a Meta (timeScale 0) screen, so Update() rotates the model by
    /// SpinDegreesPerSecond (30) * Time.unscaledDeltaTime and wraps at 360; no Update work while
    /// hidden. Camera rendering itself is frame-based and runs at timeScale 0.
    ///
    /// Test seams / pure pieces (engine-free): ModelKeyFor(characterId), SpinStep(yaw, unscaledDt),
    /// ShowOverride (static Func&lt;string, bool&gt;: when set, Show calls the hook with the trimmed
    /// character id instead of touching the 3D rig), ResetForTests().
    ///
    /// UNITY-UNVERIFIED (no Editor on this machine): actual rendered framing (whether 4.1 m / FOV
    /// 27 fills ~90 % of a 300 x 420 portrait for 1.66-1.9 m models), light balance, URP additional
    /// light budget for 3 point lights on the preview layer, transparent-background compositing
    /// over the panel-2 frame. No shadows and no post-processing on the preview.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Character Preview Stage")]
    public sealed class CharacterPreviewStage : MonoBehaviour
    {
        // ------------------------------------------------------------------ constants

        /// <summary>Dedicated preview layer: 31 is free in TagManager.asset (layers 9..31 are unnamed).</summary>
        public const int PreviewLayer = 31;
        public const int TextureWidth = 300;
        public const int TextureHeight = 420;

        public const string RigRootName = "CSEL_PreviewStage";
        public const string CameraNodeName = "CSEL_PreviewCamera";
        public const string KeyLightName = "CSEL_PreviewKeyLight";
        public const string FillLightName = "CSEL_PreviewFillLight";
        public const string RimLightName = "CSEL_PreviewRimLight";
        public const string TextureName = "CSEL_PreviewRT";

        public const float RigY = -1000f;
        public const float SpinDegreesPerSecond = 30f;
        public const float InitialYaw = 0f;
        public const float FieldOfView = 27f;
        public const float NearClip = 0.1f;
        public const float FarClip = 20f;

        public const float KeyIntensity = 3.5f;
        public const float FillIntensity = 1.2f;
        public const float RimIntensity = 2.2f;
        public const float LightRange = 9f;

        public static readonly Vector3 CameraPosition = new Vector3(0f, 1.02f, 4.1f);
        public static readonly Vector3 CameraTarget = new Vector3(0f, 0.98f, 0f);
        public static readonly Vector3 KeyLightPosition = new Vector3(1.3f, 2.0f, 2.6f);
        public static readonly Vector3 FillLightPosition = new Vector3(-1.6f, 1.4f, 1.8f);
        public static readonly Vector3 RimLightPosition = new Vector3(0f, 1.9f, -2.2f);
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
        private string _currentId = "";
        private bool _visible;
        private float _yaw;

        // ------------------------------------------------------------------ read-outs

        /// <summary>The 300 x 420 portrait RenderTexture (null before the first Show with a model / after Dispose).</summary>
        public RenderTexture Texture { get { return _texture; } }

        /// <summary>True while a model is on the turntable and the preview camera is enabled.</summary>
        public bool IsVisible { get { return _visible; } }

        /// <summary>Character id currently on the turntable ("" when hidden / no model).</summary>
        public string CurrentCharacterId { get { return _currentId; } }

        /// <summary>The spawned preview model root (null before the first Show with a model / after Dispose).</summary>
        public GameObject Model { get { return _model; } }

        /// <summary>The studio rig root "CSEL_PreviewStage" (null before the first Show with a model / after Dispose).</summary>
        public GameObject Rig { get { return _rig; } }

        /// <summary>The portrait camera (null before the first Show with a model / after Dispose).</summary>
        public Camera PreviewCamera { get { return _camera; } }

        /// <summary>Current turntable yaw in degrees (0..360).</summary>
        public float Yaw { get { return _yaw; } }

        /// <summary>Number of Show() calls handled since creation (diagnostic / tests).</summary>
        public int ShowCalls { get; private set; }

        /// <summary>Number of preview models spawned since creation (diagnostic / tests).</summary>
        public int ModelSpawns { get; private set; }

        // ------------------------------------------------------------------ pure helpers

        /// <summary>Model key for a character id: "Char_" + id ("" for an empty id).</summary>
        public static string ModelKeyFor(string characterId)
        {
            string id = characterId == null ? "" : characterId.Trim();
            return id.Length == 0 ? "" : CharacterSelectFormat.ModelKeyPrefix + id;
        }

        /// <summary>Turntable step: yaw + SpinDegreesPerSecond * max(0, unscaledDt), wrapped into [0, 360).</summary>
        public static float SpinStep(float yawDeg, float unscaledDt)
        {
            float dt = unscaledDt > 0f ? unscaledDt : 0f;
            float next = yawDeg + SpinDegreesPerSecond * dt;
            next = next % 360f;
            if (next < 0f) next += 360f;
            return next;
        }

        /// <summary>Test seam: clears ShowOverride between harness cases.</summary>
        public static void ResetForTests()
        {
            ShowOverride = null;
        }

        // ------------------------------------------------------------------ show / hide / dispose

        /// <summary>
        /// Puts character <paramref name="characterId"/> on the turntable: model key "Char_" + id via
        /// CharacterModelLibrary.Load; a missing model hides the preview and returns false (the UI
        /// keeps its medallion fallback). The same id already shown is a no-op that returns true; a
        /// different id destroys the old model and spawns the new one immediately. Returns true when
        /// the character is showing.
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
            _currentId = id;
            _visible = true;
            _yaw = InitialYaw;
            ApplyYaw();
            if (!_rig.activeSelf) _rig.SetActive(true);
            if (_camera != null) _camera.enabled = true;
            return true;
        }

        /// <summary>Stops the preview: camera off, rig inactive, model kept (hidden). Model id is cleared so a later Show rebuilds.</summary>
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
            if (!_visible || _model == null) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            _yaw = SpinStep(_yaw, dt);
            ApplyYaw();
        }

        private void ApplyYaw()
        {
            if (_model == null) return;
            Transform t = _model.transform;
            if (t == null) return;
            t.localRotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        // ------------------------------------------------------------------ rig

        private void EnsureRig()
        {
            if (_rig != null) return;

            GameObject rig = new GameObject(RigRootName);
            rig.transform.position = new Vector3(0f, RigY, 0f);
            rig.transform.rotation = Quaternion.identity;
            rig.layer = PreviewLayer;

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
            camGo.layer = PreviewLayer;
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << PreviewLayer;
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
            go.layer = PreviewLayer;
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
                Debug.LogWarning("CharacterPreviewStage: Spawn('" + key + "') failed: " + ex.Message);
                return null;
            }
            if (model == null) return null;

            // The non-player Spawn path attaches a world-space nameplate and a fill light: the strip
            // already prints the name and the rig has its own three lights -> strip both.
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

            SetLayerRecursive(model, PreviewLayer);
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
            if (_model == null) return;
            DestroySafe(_model);
            _model = null;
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
