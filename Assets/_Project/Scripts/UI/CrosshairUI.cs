using System;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Minimal first-person reticle: a tiny centre dot + a ring that contracts and pulses when the
    /// player is looking at an interactable (PlayerInteractor.CurrentTarget != null). Pure maths in
    /// CrosshairFormat (Gameplay/Economy, BCL); this component only builds a small runtime
    /// Screen Space Overlay canvas and drives two legacy uGUI Images from it.
    ///
    /// Bootstrap: [RuntimeInitializeOnLoadMethod(AfterSceneLoad)] Install() creates a hidden
    /// DontDestroyOnLoad "CrosshairUI" object when none exists (idempotent, adopts an existing
    /// one; SubsystemRegistration resets the static). No scene / prefab / HUD_Canvas wiring and no
    /// scene edits. The canvas is built lazily on the first frame the reticle is actually visible.
    ///
    /// Canvas: own "CrosshairCanvas" child (Canvas renderMode ScreenSpaceOverlay, sortingOrder
    /// 32000 so it sits above every uGUI canvas; CanvasScaler ScaleWithScreenSize 1920x1080,
    /// match 0.5). Two Images — "CrosshairDot" and "CrosshairRing" — from two procedural white
    /// RGBA32 sprites (soft disc 32x32, anti-aliased annulus 64x64 with a 6 px band), both
    /// raycastTarget = false, anchored centre, cream #F5F1E6 tinted per frame only when the
    /// value changed. Textures / sprites / canvas are created once and destroyed in OnDestroy.
    /// No GraphicRaycaster, no EventSystem dependency, no new shader (UI/Default).
    ///
    /// Update (no per-frame allocations, no Find in Update): the PlayerInteractor is resolved once
    /// and retried at most every InteractorRetrySeconds (1 s, unscaled clock) while missing.
    /// Visibility (CrosshairFormat.Visible): hidden when Time.timeScale &lt;= 0 (pause / meta
    /// screens), when a UI screen or minigame blocks world input (UIScreenStack.WorldInputBlocked
    /// or MinigameDirector.IsActive — covers phone, vendor, dialogue, minigame window, pause ...),
    /// when HudTitleGate.ScreenGateActive (title / character select and every non-minigame screen),
    /// when no active PlayerInteractor exists (title / boot / empty scene), or while the still
    /// pour/shake minigame window is open on the targeted MixStation (State != Empty — the still
    /// minigame has no UIScreenStack entry; its own state is the window read-out). While hidden
    /// the canvas GameObject is deactivated; nothing is written to the Images.
    ///
    /// Pulse: on the rising edge of CurrentTarget != null a 0.18 s TargetPulse (0 -> 1 -> 0)
    /// starts; its clock is Time.unscaledDeltaTime so it settles even if timeScale changes
    /// mid-burst (while hidden the pulse is simply dropped). Reduced motion
    /// (AccessibilityState.CameraBob == false) passes reducedMotion = true to
    /// CrosshairFormat.Evaluate: static reticle, alpha / size snap only, no pulse or scale.
    /// View-only: reads no gameplay state, writes nothing but its own canvas.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CrosshairUI : MonoBehaviour
    {
        public const string RunnerObjectName = "CrosshairUI";
        public const string CanvasObjectName = "CrosshairCanvas";
        public const string DotObjectName = "CrosshairDot";
        public const string RingObjectName = "CrosshairRing";
        /// <summary>Overlay canvas sorting order — above every other uGUI canvas (panels use &lt; 1000).</summary>
        public const int SortingOrder = 32000;
        /// <summary>Seconds between PlayerInteractor lookups while none is found (unscaled).</summary>
        public const float InteractorRetrySeconds = 1f;
        public const int DotTextureSize = 32;
        public const int RingTextureSize = 64;
        public const float RingTextureThicknessPx = 6f;

        private static CrosshairUI _instance;

        private PlayerInteractor _interactor;
        private float _nextInteractorSearch;

        private GameObject _canvasGo;
        private Canvas _canvas;
        private Image _dot;
        private Image _ring;
        private RectTransform _dotRect;
        private RectTransform _ringRect;
        private Texture2D _dotTexture;
        private Texture2D _ringTexture;
        private Sprite _dotSprite;
        private Sprite _ringSprite;

        private bool _built;
        private bool _shown;
        private bool _visible;
        private bool _hasTarget;
        private bool _wasTarget;
        private float _pulseAge;
        private int _pulseCount;
        private float _lastPulse;
        private CrosshairState _lastState;
        private float _appliedDotAlpha = -1f;
        private float _appliedRingAlpha = -1f;
        private float _appliedRingSize = -1f;
        private float _appliedRingScale = -1f;

        // ------------------------------------------------------------------ read-outs (tests / debug)

        public static CrosshairUI Instance { get { return _instance; } }
        public PlayerInteractor Interactor { get { return _interactor; } }
        public GameObject CanvasRoot { get { return _canvasGo; } }
        public Canvas Canvas { get { return _canvas; } }
        public Image DotImage { get { return _dot; } }
        public Image RingImage { get { return _ring; } }
        public RectTransform DotRect { get { return _dotRect; } }
        public RectTransform RingRect { get { return _ringRect; } }
        public Texture2D DotTexture { get { return _dotTexture; } }
        public Texture2D RingTexture { get { return _ringTexture; } }
        public Sprite DotSprite { get { return _dotSprite; } }
        public Sprite RingSprite { get { return _ringSprite; } }
        public bool IsBuilt { get { return _built; } }
        public bool IsShown { get { return _shown; } }
        public bool IsVisible { get { return _visible; } }
        public bool HasTarget { get { return _hasTarget; } }
        public float CurrentPulse { get { return _lastPulse; } }
        public CrosshairState CurrentState { get { return _lastState; } }
        public int PulseCount { get { return _pulseCount; } }

        // =====================================================================================================
        //  BOOTSTRAP
        // =====================================================================================================

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        /// <summary>
        /// AfterSceneLoad hook + manual entry: creates the hidden DontDestroyOnLoad "CrosshairUI"
        /// when none exists (or adopts an existing one). Null-safe, idempotent.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static CrosshairUI Install()
        {
            if (_instance != null) return _instance;
            CrosshairUI existing = null;
            try { existing = FindAnyObjectByType<CrosshairUI>(FindObjectsInactive.Include); }
            catch (Exception) { existing = null; }
            if (existing != null)
            {
                _instance = existing;
                return existing;
            }
            GameObject go = new GameObject(RunnerObjectName);
            go.hideFlags = HideFlags.HideInHierarchy;
            _instance = go.AddComponent<CrosshairUI>();
            try { DontDestroyOnLoad(go); } catch (Exception) { }
            return _instance;
        }

        /// <summary>Test seam: forgets the singleton reference (does not destroy the GameObject).</summary>
        public static void ResetForTests()
        {
            _instance = null;
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(_instance, this)) _instance = null;
            ReleaseBuilt();
        }

        // =====================================================================================================
        //  UPDATE
        // =====================================================================================================

        private void Update()
        {
            float now = Time.unscaledTime;
            if (_interactor == null && now >= _nextInteractorSearch)
            {
                _nextInteractorSearch = now + InteractorRetrySeconds;
                try { _interactor = FindAnyObjectByType<PlayerInteractor>(FindObjectsInactive.Exclude); }
                catch (Exception) { _interactor = null; }
            }
            bool hasInteractor = _interactor != null && _interactor.isActiveAndEnabled;
            bool blocked = UIScreenStack.WorldInputBlocked || MinigameDirector.IsActive;
            bool titleGate = HudTitleGate.ScreenGateActive;

            // Still pour/shake minigame (MixStation on this player, no UIScreenStack entry): the targeted
            // station's own state machine is the window read-out — BaseLoaded / Adding / Shaking / Ready
            // means the bottle minigame is on screen, so the reticle hides until the glass is collected.
            IInteractable currentTarget = hasInteractor ? _interactor.CurrentTarget : null;
            bool hasTarget = currentTarget != null;
            bool minigameWindowOpen = false;
            if (hasTarget && !blocked)
            {
                MixStation station = currentTarget as MixStation;
                if (station != null && station.State != MixStationState.Empty) minigameWindowOpen = true;
            }

            bool visible = CrosshairFormat.Visible(Time.timeScale > 0f, blocked, titleGate, hasInteractor, minigameWindowOpen);
            _visible = visible;
            if (!visible)
            {
                _wasTarget = false;
                _hasTarget = false;
                _lastPulse = 0f;
                SetShown(false);
                return;
            }
            if (hasTarget && !_wasTarget)
            {
                _pulseAge = 0f;
                _pulseCount++;
            }
            _wasTarget = hasTarget;
            _hasTarget = hasTarget;

            float pulse = hasTarget ? CrosshairFormat.TargetPulse(_pulseAge, CrosshairFormat.PulseDuration) : 0f;
            float udt = Time.unscaledDeltaTime;
            if (float.IsNaN(udt) || udt < 0f) udt = 0f;
            if (hasTarget) _pulseAge += udt;   // unscaled: the burst settles even if timeScale changes mid-pulse

            bool reducedMotion = !AccessibilityState.CameraBob;
            CrosshairState state = CrosshairFormat.Evaluate(hasTarget, pulse, reducedMotion);
            _lastPulse = pulse;
            _lastState = state;
            SetShown(true);
            Apply(state);
        }

        private void Apply(CrosshairState state)
        {
            if (_dot != null && _appliedDotAlpha != state.DotAlpha)
            {
                _appliedDotAlpha = state.DotAlpha;
                _dot.color = new Color(CrosshairFormat.ReticleR, CrosshairFormat.ReticleG, CrosshairFormat.ReticleB, state.DotAlpha);
            }
            if (_ring == null) return;
            if (_appliedRingAlpha != state.RingAlpha)
            {
                _appliedRingAlpha = state.RingAlpha;
                _ring.color = new Color(CrosshairFormat.ReticleR, CrosshairFormat.ReticleG, CrosshairFormat.ReticleB, state.RingAlpha);
            }
            if (_ringRect == null) return;
            if (_appliedRingSize != state.RingSize)
            {
                _appliedRingSize = state.RingSize;
                _ringRect.sizeDelta = new Vector2(state.RingSize, state.RingSize);
            }
            if (_appliedRingScale != state.RingScale)
            {
                _appliedRingScale = state.RingScale;
                _ringRect.localScale = new Vector3(state.RingScale, state.RingScale, 1f);
            }
        }

        private void SetShown(bool show)
        {
            if (show && !_built) EnsureBuilt();
            if (_canvasGo == null)
            {
                _shown = false;
                return;
            }
            if (_shown == show) return;
            _shown = show;
            _canvasGo.SetActive(show);
        }

        // =====================================================================================================
        //  RUNTIME CANVAS
        // =====================================================================================================

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            _dotTexture = BuildDiscTexture(DotTextureSize);
            _dotSprite = CreateSprite(_dotTexture, DotTextureSize, "CrosshairDotSprite");
            _ringTexture = BuildRingTexture(RingTextureSize, RingTextureThicknessPx);
            _ringSprite = CreateSprite(_ringTexture, RingTextureSize, "CrosshairRingSprite");

            _canvasGo = new GameObject(CanvasObjectName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _canvasGo.transform.SetParent(transform, false);
            _canvasGo.SetActive(false);
            _shown = false;

            _canvas = _canvasGo.GetComponent<Canvas>();
            if (_canvas != null)
            {
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = SortingOrder;
            }
            CanvasScaler scaler = _canvasGo.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(CrosshairFormat.ReferenceWidth, CrosshairFormat.ReferenceHeight);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }

            _dot = BuildReticleImage(DotObjectName, _dotSprite, CrosshairFormat.DotSizePx, out _dotRect);
            _ring = BuildReticleImage(RingObjectName, _ringSprite, CrosshairFormat.RingSizeIdlePx, out _ringRect);
            _appliedDotAlpha = -1f;
            _appliedRingAlpha = -1f;
            _appliedRingSize = -1f;
            _appliedRingScale = -1f;
        }

        private Image BuildReticleImage(string objectName, Sprite sprite, float sizePx, out RectTransform rect)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_canvasGo.transform, false);
            rect = go.transform as RectTransform;
            if (rect != null)
            {
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(sizePx, sizePx);
                rect.localScale = Vector3.one;
            }
            Image image = go.GetComponent<Image>();
            if (image != null)
            {
                image.sprite = sprite;
                image.type = Image.Type.Simple;
                image.preserveAspect = true;
                image.raycastTarget = false;
                image.color = new Color(CrosshairFormat.ReticleR, CrosshairFormat.ReticleG, CrosshairFormat.ReticleB, 0f);
            }
            return image;
        }

        private void ReleaseBuilt()
        {
            _built = false;
            _shown = false;
            _visible = false;
            _hasTarget = false;
            _dot = null;
            _ring = null;
            _dotRect = null;
            _ringRect = null;
            _canvas = null;
            if (_dotSprite != null) Destroy(_dotSprite);
            if (_ringSprite != null) Destroy(_ringSprite);
            if (_dotTexture != null) Destroy(_dotTexture);
            if (_ringTexture != null) Destroy(_ringTexture);
            if (_canvasGo != null) Destroy(_canvasGo);
            _dotSprite = null;
            _ringSprite = null;
            _dotTexture = null;
            _ringTexture = null;
            _canvasGo = null;
            _appliedDotAlpha = -1f;
            _appliedRingAlpha = -1f;
            _appliedRingSize = -1f;
            _appliedRingScale = -1f;
        }

        private static Sprite CreateSprite(Texture2D texture, int size, string spriteName)
        {
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            if (sprite != null)
            {
                sprite.name = spriteName;
                sprite.hideFlags = HideFlags.HideAndDontSave;
            }
            return sprite;
        }

        /// <summary>Soft-edged white disc (alpha only; the Image colour supplies the tint).</summary>
        private static Texture2D BuildDiscTexture(int size)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "CrosshairDiscTexture";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.HideAndDontSave;
            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            float radius = half - 1.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = y + 0.5f - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((radius - d) / 1.5f + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        /// <summary>Anti-aliased white annulus: 1 px AA band around a `thicknessPx` ring band.</summary>
        private static Texture2D BuildRingTexture(int size, float thicknessPx)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "CrosshairRingTexture";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.hideFlags = HideFlags.HideAndDontSave;
            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            float thickness = Mathf.Max(1f, thicknessPx);
            float centre = (half - 0.5f) - thickness * 0.5f;
            float halfThickness = thickness * 0.5f;
            const float aa = 1f;
            for (int y = 0; y < size; y++)
            {
                float dy = y + 0.5f - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float band = Mathf.Clamp01((halfThickness + aa - Mathf.Abs(d - centre)) / (2f * aa));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(band * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }
    }
}
