using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Live 3D title backdrop for the main menu (docs/design/title-character-select-overhaul.md
    /// section 4.1 / 8.1): a dedicated "TitleCamera" on Main Street in the reworked City_Ashford
    /// (low at y 1.7, on the east end looking west along the kiosk strip / shopfront row) plus a cheap set of UI overlay
    /// layers ("TITLE_BackdropFx": 96 px letterbox bars, left readability gradient, vignette and
    /// slow amber dust motes). Built lazily by TitleScreenUI when the title is shown; hidden and
    /// destroyed on Dismiss.
    ///
    /// Camera (own root GameObject "TitleCamera", NOT parented to the UI, layer 0):
    ///   clearFlags Skybox, depth = highest enabled camera depth + 10 (renders over the gameplay
    ///   camera and clears it), cullingMask = ~(1 &lt;&lt; 31) (the CharacterPreviewStage layer 31 is
    ///   excluded), FOV 46, near 0.15, far 500. NO Light components, no URP type dependency, no
    ///   post volumes, never touches Time.timeScale and never forces the time of day: the live
    ///   DayNightLightingRig keeps whatever look the scene is in.
    ///   - Dolly: ping-pong x 104 -> 92 over 36 s (smoothstep), z drift +/-0.4 m (sin, 2 cycles per
    ///     loop), y 1.7 (Main St v5 asphalt z 26.5..33.5), always looking at (76, 2.2, 28.2) across Main St toward the kiosk strip.
    ///   - Mouse parallax: yaw +/-1.5 deg, pitch +/-0.8 deg from Input.mousePosition, damped at
    ///     ~3/s; disabled when AccessibilityState.CameraBob is false (reduced motion) and under
    ///     New-only input handling (legacy Input.mousePosition is read under ENABLE_LEGACY_INPUT_MANAGER).
    ///   - Update does nothing while hidden (SetShown(false) disables the camera GameObject so the
    ///     gameplay camera shows again); no per-frame allocations.
    ///
    /// Overlay layers (children of a "TITLE_BackdropFx" rect created under the title panel and
    /// moved to the first sibling so it sits BEHIND the wordmark / menu; every Image has
    /// raycastTarget = false):
    ///   TITLE_Letterbox_Top / _Bottom   96 px bars (#0A0B10 alpha 0.94)
    ///   TITLE_ReadabilityGradient       left 62 % of the screen, runtime 2 x 256 texture:
    ///                                   #0F0D0C alpha 0.88 at x = 0 -> 0 at the right edge
    ///   TITLE_Vignette                  runtime 64 x 64 radial alpha texture stretched full screen
    ///                                   (0 at centre -> 0.45 at the corners)
    ///   TITLE_Dust_1..10                amber ui_disc motes (4..9 px), alpha 0.10..0.25, slow
    ///                                   sin drift (deterministic from the index, no Random)
    ///   The FX root carries a CanvasGroup that fades 0 -> 1 over 0.6 s unscaled when shown.
    ///   Every runtime Texture2D + Sprite is HideAndDontSave and destroyed in Dispose().
    ///
    /// Fallback: when the active scene name does not contain "Ashford" (or anything throws while
    /// building the rig), Ensure() returns false and builds nothing — TitleScreenUI then keeps
    /// the existing TITLE_Background sprite as-is (or a dark #0A0B10 fill when it has no sprite).
    ///
    /// UNITY-UNVERIFIED (no Editor on this machine): the actual rendered framing of the street
    /// shot, URP skybox clearing from a plain Camera, canvas-rebuild cost of the dust motes.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Title Backdrop Rig")]
    public sealed class TitleBackdropRig : MonoBehaviour
    {
        // ------------------------------------------------------------------ constants

        public const string CameraNodeName = "TitleCamera";
        public const string FxRootName = "TITLE_BackdropFx";
        public const string LetterboxTopName = "TITLE_Letterbox_Top";
        public const string LetterboxBottomName = "TITLE_Letterbox_Bottom";
        public const string GradientNodeName = "TITLE_ReadabilityGradient";
        public const string VignetteNodeName = "TITLE_Vignette";
        public const string DustNodePrefix = "TITLE_Dust_";

        /// <summary>Layer 31 is the CharacterPreviewStage preview layer — the title camera never draws it.</summary>
        public const int ExcludedPreviewLayer = 31;
        public const int DepthOffset = 10;

        public const float FieldOfView = 46f;
        public const float NearClip = 0.15f;
        public const float FarClip = 500f;

        public const float CameraY = 1.7f;
        public const float DollyNearX = 104f;
        public const float DollyFarX = 92f;
        public const float DollyZ = 32.4f;
        public const float DollyZDrift = 0.4f;
        public const float DollyPeriod = 36f;
        public static readonly Vector3 LookTarget = new Vector3(76f, 2.2f, 28.2f);

        public const float ParallaxYawDeg = 1.5f;
        public const float ParallaxPitchDeg = 0.8f;
        public const float ParallaxDamping = 3f;

        public const float FadeInSeconds = 0.6f;

        public const float LetterboxHeight = 96f;
        public const float GradientMaxAlpha = 0.88f;
        public const float GradientWidthFraction = 0.62f;
        public const int GradientWidth = 2;
        public const int GradientHeight = 256;
        public const int VignetteSize = 64;
        public const float VignetteMaxAlpha = 0.45f;

        public const int DustCount = 10;
        public const float DustMinAlpha = 0.10f;
        public const float DustMaxAlpha = 0.25f;

        private static readonly Color LetterboxColor = new Color(0.03922f, 0.04314f, 0.06275f, 0.94f); // #0A0B10

        // ------------------------------------------------------------------ state

        private GameObject _cameraGo;
        private Camera _camera;
        private RectTransform _fxRoot;
        private CanvasGroup _fxGroup;
        private Sprite _gradientSprite;
        private Texture2D _gradientTexture;
        private Sprite _vignetteSprite;
        private Texture2D _vignetteTexture;
        private Image[] _dustImages;
        private RectTransform[] _dustRects;
        private float[] _dustPhase;
        private float[] _dustSpeed;
        private float[] _dustAmpX;
        private float[] _dustAmpY;
        private float[] _dustMidAlpha;
        private bool _shown;
        private float _dollySeconds;
        private float _fade;
        private float _dustSeconds;
        private float _yaw;
        private float _pitch;

        // ------------------------------------------------------------------ read-outs

        /// <summary>True between SetShown(true) and SetShown(false) (the title camera is live).</summary>
        public bool IsShown { get { return _shown; } }

        /// <summary>The title camera (null before Ensure builds it / after Dispose).</summary>
        public Camera TitleCamera { get { return _camera; } }

        /// <summary>The FX root "TITLE_BackdropFx" (null before Ensure / after Dispose).</summary>
        public RectTransform FxRoot { get { return _fxRoot; } }

        /// <summary>Current dolly time in seconds (0..DollyPeriod).</summary>
        public float DollySeconds { get { return _dollySeconds; } }

        // ------------------------------------------------------------------ pure helpers

        /// <summary>True when the scene name looks like the reworked town scene ("Ashford", case-insensitive).</summary>
        public static bool IsAshfordScene(string sceneName)
        {
            return !string.IsNullOrEmpty(sceneName) && sceneName.IndexOf("Ashford", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Smoothstep 0..1 (clamped).</summary>
        public static float Smooth(float t)
        {
            float c = t < 0f ? 0f : (t > 1f ? 1f : t);
            return c * c * (3f - 2f * c);
        }

        /// <summary>Triangle ping-pong 0..1..0 over one period (phase in seconds, wrapped by the caller).</summary>
        public static float PingPong01(float seconds)
        {
            float t = seconds <= 0f ? 0f : seconds;
            float phase = (t % DollyPeriod) / DollyPeriod;
            return phase < 0.5f ? phase * 2f : (1f - phase) * 2f;
        }

        /// <summary>Dolly camera position at <paramref name="seconds"/>: x 104 -> 92 (smoothstep ping-pong, 36 s), z 32.4 +/- 0.4, y 1.7.</summary>
        public static Vector3 CameraPositionAt(float seconds)
        {
            float t = seconds <= 0f ? 0f : seconds;
            float s = Smooth(PingPong01(t));
            float phase = (t % DollyPeriod) / DollyPeriod;
            float x = Mathf.Lerp(DollyNearX, DollyFarX, s);
            float z = DollyZ + Mathf.Sin(phase * Mathf.PI * 4f) * DollyZDrift;
            return new Vector3(x, CameraY, z);
        }

        // ------------------------------------------------------------------ ensure / show / dispose

        /// <summary>
        /// Builds the live camera + the TITLE_BackdropFx overlay layers under <paramref name="uiRoot"/>
        /// (usually TITLE_Panel). Returns true when the live backdrop is ready; false (nothing built)
        /// when uiRoot is null, the active scene is not an Ashford scene, or the build threw. Safe to
        /// call again: an already-built rig returns true without rebuilding.
        /// </summary>
        public bool Ensure(Transform uiRoot)
        {
            if (_camera != null && _fxRoot != null) return true;
            if (uiRoot == null) return false;
            try
            {
                string sceneName = SceneManager.GetActiveScene().name;
                if (!IsAshfordScene(sceneName)) return false;
                if (_camera == null) BuildCamera();
                if (_camera == null) return false;
                if (_fxRoot == null) BuildFx(uiRoot);
                if (_fxRoot == null) return false;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("TitleBackdropRig: live backdrop unavailable, keeping the static title background (" + ex.Message + ")");
                Dispose();
                return false;
            }
        }

        /// <summary>Shows or hides the live backdrop. Showing enables the title camera and restarts the dolly / FX fade-in; hiding disables the camera and stops all Update work.</summary>
        public void SetShown(bool shown)
        {
            if (shown)
            {
                _shown = true;
                _dollySeconds = 0f;
                _fade = 0f;
                _dustSeconds = 0f;
                _yaw = 0f;
                _pitch = 0f;
                if (_fxGroup != null) _fxGroup.alpha = 0f;
                if (_fxRoot != null && !_fxRoot.gameObject.activeSelf) _fxRoot.gameObject.SetActive(true);
                if (_camera != null)
                {
                    ApplyCameraPose();
                    if (!_camera.enabled) _camera.enabled = true;
                }
                return;
            }
            _shown = false;
            if (_camera != null && _camera.enabled) _camera.enabled = false;
        }

        /// <summary>Destroys the camera, the FX layers and every runtime texture / sprite. Idempotent, null-safe.</summary>
        public void Dispose()
        {
            _shown = false;
            if (_camera != null) _camera.enabled = false;
            if (_cameraGo != null) DestroySafe(_cameraGo);
            _cameraGo = null;
            _camera = null;
            if (_fxRoot != null) DestroySafe(_fxRoot.gameObject);
            _fxRoot = null;
            _fxGroup = null;
            _dustImages = null;
            _dustRects = null;
            _dustPhase = null;
            _dustSpeed = null;
            _dustAmpX = null;
            _dustAmpY = null;
            _dustMidAlpha = null;
            DestroySpriteAndTexture(ref _gradientSprite, ref _gradientTexture);
            DestroySpriteAndTexture(ref _vignetteSprite, ref _vignetteTexture);
        }

        private void OnDisable()
        {
            if (_camera != null) _camera.enabled = false;
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private void Update()
        {
            if (!_shown || _camera == null) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            if (dt > 0.1f) dt = 0.1f;

            _dollySeconds += dt;
            if (_dollySeconds >= DollyPeriod) _dollySeconds -= DollyPeriod;

            if (_fxGroup != null && _fade < 1f)
            {
                _fade = Mathf.Clamp01(_fade + dt / FadeInSeconds);
                _fxGroup.alpha = _fade;
            }

            float targetYaw = 0f;
            float targetPitch = 0f;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (AccessibilityState.CameraBob && Screen.width > 0 && Screen.height > 0)
            {
                Vector3 m = Input.mousePosition;
                float mx = Mathf.Clamp01(m.x / Screen.width) * 2f - 1f;
                float my = Mathf.Clamp01(m.y / Screen.height) * 2f - 1f;
                targetYaw = mx * ParallaxYawDeg;
                targetPitch = -my * ParallaxPitchDeg;
            }
#endif
            float k = 1f - Mathf.Exp(-ParallaxDamping * dt);
            _yaw += (targetYaw - _yaw) * k;
            _pitch += (targetPitch - _pitch) * k;

            ApplyCameraPose();
            UpdateDust(dt);
        }

        // ------------------------------------------------------------------ camera

        private void BuildCamera()
        {
            GameObject camGo = new GameObject(CameraNodeName);
            camGo.layer = 0;
            Vector3 pos = CameraPositionAt(0f);
            camGo.transform.position = pos;
            Vector3 dir = LookTarget - pos;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
            camGo.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.cullingMask = ~(1 << ExcludedPreviewLayer);
            cam.depth = HighestCameraDepth() + DepthOffset;
            cam.fieldOfView = FieldOfView;
            cam.nearClipPlane = NearClip;
            cam.farClipPlane = FarClip;
            cam.orthographic = false;
            cam.enabled = false;

            _cameraGo = camGo;
            _camera = cam;
        }

        private static int HighestCameraDepth()
        {
            int best = 0;
            Camera[] all = Camera.allCameras;
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    Camera c = all[i];
                    if (c == null) continue;
                    int d = Mathf.RoundToInt(c.depth);
                    if (d > best) best = d;
                }
            }
            return best;
        }

        private void ApplyCameraPose()
        {
            if (_camera == null) return;
            Transform t = _camera.transform;
            Vector3 pos = CameraPositionAt(_dollySeconds);
            t.position = pos;
            Vector3 dir = LookTarget - pos;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
            t.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(_pitch, _yaw, 0f);
        }

        // ------------------------------------------------------------------ overlay layers

        private void BuildFx(Transform uiRoot)
        {
            GameObject fxGo = UiKit.NewUiObject(FxRootName, uiRoot);
            RectTransform fx = UiKit.RectOf(fxGo);
            UiKit.Stretch(fx, 0f, 0f, 0f, 0f);
            fx.SetAsFirstSibling();
            _fxRoot = fx;
            _fxGroup = fxGo.AddComponent<CanvasGroup>();
            _fxGroup.alpha = 0f;
            _fxGroup.interactable = false;
            _fxGroup.blocksRaycasts = false;

            // Letterbox bars (96 px).
            UiKit.MakeImage(fx, LetterboxTopName, null, LetterboxColor, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -LetterboxHeight), Vector2.zero);
            UiKit.MakeImage(fx, LetterboxBottomName, null, LetterboxColor, new Vector2(0f, 0f), new Vector2(1f, 0f),
                Vector2.zero, new Vector2(0f, LetterboxHeight));

            // Left readability gradient: #0F0D0C alpha 0.88 at x = 0 -> 0 at 62 % of the screen width.
            _gradientSprite = BuildGradientSprite(out _gradientTexture);
            UiKit.MakeImage(fx, GradientNodeName, _gradientSprite, Color.white, new Vector2(0f, 0f), new Vector2(GradientWidthFraction, 1f),
                Vector2.zero, Vector2.zero);

            // Vignette: radial alpha 0 at centre -> 0.45 at the corners, stretched full screen.
            _vignetteSprite = BuildVignetteSprite(out _vignetteTexture);
            UiKit.MakeImage(fx, VignetteNodeName, _vignetteSprite, Color.white, Vector2.zero, new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero);

            BuildDust(fx);
        }

        private static Sprite BuildGradientSprite(out Texture2D texture)
        {
            Texture2D tex = new Texture2D(GradientWidth, GradientHeight, TextureFormat.RGBA32, false);
            tex.name = "TITLE_GradientTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            Color32[] pixels = new Color32[GradientWidth * GradientHeight];
            Color32 left = new Color32(0x0F, 0x0D, 0x0C, (byte)Mathf.RoundToInt(GradientMaxAlpha * 255f));
            Color32 right = new Color32(0x0F, 0x0D, 0x0C, 0);
            for (int y = 0; y < GradientHeight; y++)
            {
                int row = y * GradientWidth;
                for (int x = 0; x < GradientWidth; x++) pixels[row + x] = x == 0 ? left : right;
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            texture = tex;
            return Sprite.Create(tex, new Rect(0f, 0f, GradientWidth, GradientHeight), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildVignetteSprite(out Texture2D texture)
        {
            int n = VignetteSize;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.name = "TITLE_VignetteTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            Color32[] pixels = new Color32[n * n];
            const float diagonal = 1.41421356f;
            for (int y = 0; y < n; y++)
            {
                float dy = ((y + 0.5f) / n) * 2f - 1f;
                for (int x = 0; x < n; x++)
                {
                    float dx = ((x + 0.5f) / n) * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / diagonal; // 0 at centre, 1 at the corners
                    float t = Smooth((d - 0.45f) / (0.92f - 0.45f));
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(t * VignetteMaxAlpha) * 255f);
                    pixels[y * n + x] = new Color32(0, 0, 0, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            texture = tex;
            return Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        private void BuildDust(RectTransform fx)
        {
            int n = DustCount;
            _dustImages = new Image[n];
            _dustRects = new RectTransform[n];
            _dustPhase = new float[n];
            _dustSpeed = new float[n];
            _dustAmpX = new float[n];
            _dustAmpY = new float[n];
            _dustMidAlpha = new float[n];
            Sprite disc = UiKit.Disc();
            for (int i = 0; i < n; i++)
            {
                float fxPos = Mathf.Lerp(0.06f, 0.94f, Hash(i * 4 + 1));
                float fyPos = Mathf.Lerp(0.14f, 0.86f, Hash(i * 4 + 2));
                float size = Mathf.Lerp(4f, 9f, Hash(i * 4 + 3));
                float mid = Mathf.Lerp(DustMinAlpha, DustMaxAlpha, Hash(i * 4 + 4));
                Image img = UiKit.MakeSizedImage(fx, DustNodePrefix + (i + 1), disc, new Color(1f, 0.823f, 0.478f, mid),
                    fxPos, fyPos, 0.5f, 0.5f, 0f, 0f, size, size, false);
                _dustImages[i] = img;
                _dustRects[i] = UiKit.RectOf(img.gameObject);
                _dustPhase[i] = Hash(i * 7 + 11) * 6.2831853f;
                _dustSpeed[i] = Mathf.Lerp(0.18f, 0.42f, Hash(i * 7 + 12));
                _dustAmpX[i] = Mathf.Lerp(10f, 34f, Hash(i * 7 + 13));
                _dustAmpY[i] = Mathf.Lerp(6f, 20f, Hash(i * 7 + 14));
                _dustMidAlpha[i] = mid;
            }
        }

        private static float Hash(int i)
        {
            float s = Mathf.Sin(i * 12.9898f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        private void UpdateDust(float dt)
        {
            if (_dustRects == null || _dustImages == null) return;
            _dustSeconds += dt;
            int n = _dustRects.Length;
            for (int i = 0; i < n; i++)
            {
                RectTransform rt = _dustRects[i];
                if (rt == null) continue;
                float angle = _dustSeconds * _dustSpeed[i] + _dustPhase[i];
                rt.anchoredPosition = new Vector2(Mathf.Sin(angle) * _dustAmpX[i], Mathf.Cos(angle * 0.77f + _dustPhase[i]) * _dustAmpY[i]);
                Image img = _dustImages[i];
                if (img == null) continue;
                float a = Mathf.Clamp(_dustMidAlpha[i] + 0.05f * Mathf.Sin(angle * 0.6f + _dustPhase[i] * 1.7f), DustMinAlpha, DustMaxAlpha);
                Color c = img.color;
                if (Mathf.Abs(c.a - a) > 0.004f)
                {
                    c.a = a;
                    img.color = c;
                }
            }
        }

        // ------------------------------------------------------------------ helpers

        private static void DestroySpriteAndTexture(ref Sprite sprite, ref Texture2D texture)
        {
            if (sprite != null) DestroySafe(sprite);
            if (texture != null) DestroySafe(texture);
            sprite = null;
            texture = null;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
