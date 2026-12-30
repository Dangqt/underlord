using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using Underlord.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Indie-meets-AAA combat &amp; action game-feel juice (self-bootstraps on City_* scenes):
    ///   1. <see cref="PopFloatingText"/> — crisp rising/fading screen-projected world popups
    ///      (+$150, KO!, TURF CAPTURED!, ALLIANCE FORGED!) rendered in OnGUI with bold drop shadow.
    ///   2. <see cref="TriggerScreenPunch"/> — brief 0.16 s damped camera kick + subtle radial edge
    ///      flash (respects <see cref="AccessibilityState.CameraBob"/> for all camera motion).
    ///   3. <see cref="SpawnSparkBurst"/> — short-lived glowing URP additive spark burst at impact
    ///      or capture points, sharing a single pooled Material + radial glow Texture2D.
    ///   4. Auto-listens to <see cref="GameEvents.OnCashChanged"/> and <see cref="GameEvents.OnLevelUp"/>
    ///      for automatic cash-delta popups and celebratory level-up feedback.
    /// </summary>
    public sealed class CombatAndActionJuice : MonoBehaviour
    {
        public const float ScreenPunchDuration = 0.16f;
        private const int MaxFloatingPopups = 32;
        private const int MaxConcurrentSparkBursts = 16;

        public static CombatAndActionJuice Instance { get; private set; }

        private struct FloatingPopup
        {
            public Vector3 worldPos;
            public string text;
            public Color color;
            public float age;
            public float duration;
            public float riseMeters;
            public float screenDriftPx;
        }

        private readonly List<FloatingPopup> _popups = new List<FloatingPopup>(MaxFloatingPopups);
        private readonly List<GameObject> _activeBursts = new List<GameObject>(MaxConcurrentSparkBursts);

        // Screen punch + edge flash state
        private float _punchTimer;
        private float _punchIntensity;
        private float _punchRollSign = 1f;
        private bool _appliedRollActive;
        private Camera _rollCamera;

        private float _flashTimer;
        private float _flashDuration = ScreenPunchDuration;
        private float _flashPeakAlpha;
        private Color _flashColor = Color.white;

        // Cached references & procedural assets (all destroyed in OnDestroy)
        private PlayerController _cachedPlayer;
        private Material _sparkMat;
        private Texture2D _sparkTex;
        private Texture2D _edgeFlashTex;
        private GUIStyle _popupStyle;
        private GUIStyle _popupShadowStyle;

        // Auto-event tracking
        private bool _subscribed;
        private bool _cashSeeded;
        private int _lastCleanCash;
        private int _lastDirtyCash;

        // ------------------------------------------------------------------ Bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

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
            GameObject go = new GameObject("CombatAndActionJuice");
            go.AddComponent<CombatAndActionJuice>();
        }

        // ------------------------------------------------------------------ Static API

        /// <summary>
        /// Spawns a crisp rising and fading screen-projected floating popup at <paramref name="worldPos"/>.
        /// Safe to call from any gameplay script; silent no-op outside play mode or with empty text.
        /// </summary>
        public static void PopFloatingText(Vector3 worldPos, string text, Color color)
        {
            if (!Application.isPlaying) return;
            if (string.IsNullOrEmpty(text)) return;
            if (Instance == null) EnsureInActiveScene();
            if (Instance == null) return;
            Instance.AddFloatingTextInternal(worldPos, text, color);
        }

        /// <summary>
        /// Triggers a brief 0.16 s damped camera kick and subtle radial edge flash.
        /// Camera motion is strictly gated by <see cref="AccessibilityState.CameraBob"/>.
        /// </summary>
        public static void TriggerScreenPunch(float intensity01, Color flashColor)
        {
            if (!Application.isPlaying) return;
            float clamped = Mathf.Clamp01(intensity01);
            if (clamped <= 0.001f) return;
            if (Instance == null) EnsureInActiveScene();
            if (Instance == null) return;
            Instance.TriggerScreenPunchInternal(clamped, flashColor);
        }

        /// <summary>
        /// Spawns a short-lived glowing URP spark burst at <paramref name="worldPos"/>.
        /// </summary>
        public static void SpawnSparkBurst(Vector3 worldPos, Color color, int count = 14)
        {
            if (!Application.isPlaying) return;
            if (Instance == null) EnsureInActiveScene();
            if (Instance == null) return;
            Instance.SpawnSparkBurstInternal(worldPos, color, count);
        }

        // ------------------------------------------------------------------ Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            if (!_subscribed)
            {
                GameEvents.OnCashChanged += HandleCashChanged;
                GameEvents.OnLevelUp += HandleLevelUp;
                GameEvents.OnStateReplaced += HandleStateReplaced;
                _subscribed = true;
            }
            SeedCashFromState();
        }

        private void OnDisable()
        {
            if (_subscribed)
            {
                GameEvents.OnCashChanged -= HandleCashChanged;
                GameEvents.OnLevelUp -= HandleLevelUp;
                GameEvents.OnStateReplaced -= HandleStateReplaced;
                _subscribed = false;
            }
            RestoreCameraRoll();
        }

        private void OnDestroy()
        {
            RestoreCameraRoll();
            if (Instance == this) Instance = null;

            _popups.Clear();
            _activeBursts.Clear();

            if (_sparkMat != null)
            {
                Destroy(_sparkMat);
                _sparkMat = null;
            }
            if (_sparkTex != null)
            {
                Destroy(_sparkTex);
                _sparkTex = null;
            }
            if (_edgeFlashTex != null)
            {
                Destroy(_edgeFlashTex);
                _edgeFlashTex = null;
            }
        }

        private void Update()
        {
            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.05f);

            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                FloatingPopup p = _popups[i];
                p.age += dt;
                if (p.age >= p.duration)
                {
                    _popups.RemoveAt(i);
                }
                else
                {
                    _popups[i] = p;
                }
            }

            if (_flashTimer > 0f)
            {
                _flashTimer = Mathf.Max(0f, _flashTimer - dt);
            }

            if (_punchTimer > 0f)
            {
                _punchTimer = Mathf.Max(0f, _punchTimer - dt);
            }

            for (int i = _activeBursts.Count - 1; i >= 0; i--)
            {
                if (_activeBursts[i] == null) _activeBursts.RemoveAt(i);
            }
        }

        private void LateUpdate()
        {
            if (_punchTimer <= 0f || !AccessibilityState.CameraBob)
            {
                if (_appliedRollActive) RestoreCameraRoll();
                return;
            }

            Camera cam = Camera.main;
            if (cam == null) return;

            float t = 1f - (_punchTimer / ScreenPunchDuration);
            float envelope = (1f - t) * (1f - t);
            float rollDeg = _punchRollSign
                * Mathf.Lerp(0.45f, 2.0f, _punchIntensity)
                * Mathf.Sin(t * Mathf.PI * 2.5f)
                * envelope;

            Vector3 euler = cam.transform.localEulerAngles;
            cam.transform.localRotation = Quaternion.Euler(euler.x, euler.y, rollDeg);
            _rollCamera = cam;
            _appliedRollActive = true;
        }

        // ------------------------------------------------------------------ Auto GameEvents

        private void HandleStateReplaced()
        {
            _cashSeeded = false;
            SeedCashFromState();
        }

        private void SeedCashFromState()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null)
            {
                _cashSeeded = false;
                return;
            }
            _lastCleanCash = gm.State.player.cleanCash;
            _lastDirtyCash = gm.State.player.dirtyCash;
            _cashSeeded = true;
        }

        private void HandleCashChanged(int cleanCash, int dirtyCash)
        {
            if (!_cashSeeded)
            {
                _lastCleanCash = cleanCash;
                _lastDirtyCash = dirtyCash;
                _cashSeeded = true;
                return;
            }

            int deltaClean = cleanCash - _lastCleanCash;
            int deltaDirty = dirtyCash - _lastDirtyCash;
            _lastCleanCash = cleanCash;
            _lastDirtyCash = dirtyCash;

            int totalDelta = deltaClean + deltaDirty;
            Vector3 anchor;
            if (!TryGetCameraAnchor(2.35f, 0.26f, out anchor)) return;

            if (totalDelta > 0)
            {
                string label = "+$" + totalDelta.ToString("N0", CultureInfo.InvariantCulture);
                Color gainColor = new Color(0.46f, 0.96f, 0.54f, 1f);
                AddFloatingTextInternal(anchor, label, gainColor);

                if (totalDelta >= 100)
                {
                    float punch = Mathf.Clamp01(0.18f + (totalDelta / 1200f) * 0.28f);
                    TriggerScreenPunchInternal(punch, new Color(0.95f, 0.82f, 0.32f, 1f));
                    SpawnSparkBurstInternal(anchor, new Color(1f, 0.86f, 0.36f, 1f), 12);
                }
            }
            else if (totalDelta < 0)
            {
                string label = "-$" + (-totalDelta).ToString("N0", CultureInfo.InvariantCulture);
                Color lossColor = new Color(1f, 0.44f, 0.38f, 1f);
                AddFloatingTextInternal(anchor, label, lossColor);
            }
            else if (deltaClean > 0)
            {
                // Pure laundering transfer (dirty -> clean)
                string label = "CLEANED +$" + deltaClean.ToString("N0", CultureInfo.InvariantCulture);
                Color launderColor = new Color(0.45f, 0.92f, 1f, 1f);
                AddFloatingTextInternal(anchor, label, launderColor);
                SpawnSparkBurstInternal(anchor, launderColor, 10);
            }
        }

        private void HandleLevelUp(int newLevel)
        {
            Color gold = new Color(1f, 0.86f, 0.28f, 1f);
            Vector3 anchor;
            if (TryGetCameraAnchor(2.6f, 0.34f, out anchor))
            {
                AddFloatingTextInternal(
                    anchor,
                    "LEVEL " + newLevel.ToString(CultureInfo.InvariantCulture) + "!",
                    gold);
                SpawnSparkBurstInternal(anchor, gold, 22);
            }
            TriggerScreenPunchInternal(0.55f, gold);
        }

        private static bool TryGetCameraAnchor(float forwardDist, float upOffset, out Vector3 worldPos)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                worldPos = Vector3.zero;
                return false;
            }
            Transform ct = cam.transform;
            float lateral = UnityEngine.Random.Range(-0.22f, 0.22f);
            worldPos = ct.position + ct.forward * forwardDist + ct.up * upOffset + ct.right * lateral;
            return true;
        }

        // ------------------------------------------------------------------ Core Effects

        private void AddFloatingTextInternal(Vector3 worldPos, string text, Color color)
        {
            if (_popups.Count >= MaxFloatingPopups)
            {
                _popups.RemoveAt(0);
            }

            Vector3 jitter = new Vector3(
                UnityEngine.Random.Range(-0.14f, 0.14f),
                UnityEngine.Random.Range(0f, 0.08f),
                UnityEngine.Random.Range(-0.14f, 0.14f));

            _popups.Add(new FloatingPopup
            {
                worldPos = worldPos + jitter,
                text = text,
                color = color,
                age = 0f,
                duration = 1.35f,
                riseMeters = 0.85f,
                screenDriftPx = 38f
            });
        }

        private void TriggerScreenPunchInternal(float intensity01, Color flashColor)
        {
            // Subtle radial edge flash (visual feedback, never blinding)
            _flashColor = flashColor;
            _flashDuration = ScreenPunchDuration;
            _flashTimer = ScreenPunchDuration;
            _flashPeakAlpha = Mathf.Lerp(0.14f, 0.34f, intensity01);

            // Damped camera kick (strictly gated by AccessibilityState.CameraBob)
            if (!AccessibilityState.CameraBob) return;

            _punchTimer = ScreenPunchDuration;
            _punchIntensity = Mathf.Max(_punchIntensity * 0.4f, intensity01);
            _punchRollSign = -_punchRollSign;

            if (_cachedPlayer == null)
            {
                _cachedPlayer = FindAnyObjectByType<PlayerController>();
            }
            if (_cachedPlayer != null)
            {
                float verticalAmp = Mathf.Lerp(0.025f, 0.095f, intensity01);
                float recoilAmp = Mathf.Lerp(0.015f, 0.055f, intensity01);
                _cachedPlayer.AddCameraImpulse(verticalAmp, 22f, ScreenPunchDuration);
                _cachedPlayer.AddCameraPulse(-recoilAmp, ScreenPunchDuration, CameraImpulseAxis.Forward);
            }
        }

        private void RestoreCameraRoll()
        {
            if (!_appliedRollActive) return;
            _appliedRollActive = false;
            Camera cam = _rollCamera != null ? _rollCamera : Camera.main;
            _rollCamera = null;
            if (cam == null) return;
            Vector3 euler = cam.transform.localEulerAngles;
            cam.transform.localRotation = Quaternion.Euler(euler.x, euler.y, 0f);
        }

        private void SpawnSparkBurstInternal(Vector3 worldPos, Color color, int count)
        {
            int clampedCount = Mathf.Clamp(count, 1, 64);
            EnsureSparkMaterial();

            if (_activeBursts.Count >= MaxConcurrentSparkBursts)
            {
                GameObject oldest = _activeBursts[0];
                _activeBursts.RemoveAt(0);
                if (oldest != null) Destroy(oldest);
            }

            GameObject burstGo = new GameObject("JuiceSparkBurst");
            burstGo.transform.position = worldPos;

            ParticleSystem ps = burstGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.45f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 6.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.11f);
            main.gravityModifier = 0.95f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = clampedCount;

            // HDR-boosted color so URP Bloom gives sparks a crisp luminous core
            Color hdrColor = new Color(
                Mathf.Clamp(color.r * 2.1f, 0f, 3f),
                Mathf.Clamp(color.g * 2.1f, 0f, 3f),
                Mathf.Clamp(color.b * 2.1f, 0f, 3f),
                1f);
            main.startColor = new ParticleSystem.MinMaxGradient(hdrColor);

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)clampedCount) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.55f, 0.65f),
                new Keyframe(1f, 0f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(color, 0.45f),
                    new GradientColorKey(color, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.9f, 0.4f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOverLife.color = grad;

            ParticleSystemRenderer rend = burstGo.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.renderMode = ParticleSystemRenderMode.Stretch;
                rend.lengthScale = 2.6f;
                rend.velocityScale = 0.08f;
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
                if (_sparkMat != null) rend.sharedMaterial = _sparkMat;
            }

            ps.Play();
            _activeBursts.Add(burstGo);
            Destroy(burstGo, 0.75f);
        }

        // ------------------------------------------------------------------ Procedural Assets

        private void EnsureSparkMaterial()
        {
            if (_sparkMat != null) return;

            if (_sparkTex == null)
            {
                _sparkTex = CreateRadialGlowTexture(32);
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return;

            _sparkMat = new Material(shader);
            _sparkMat.name = "CombatAndActionJuice_SparkMat";
            if (_sparkMat.HasProperty("_Surface")) _sparkMat.SetFloat("_Surface", 1f);
            if (_sparkMat.HasProperty("_Blend")) _sparkMat.SetFloat("_Blend", 2f); // Additive
            if (_sparkMat.HasProperty("_SrcBlend")) _sparkMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (_sparkMat.HasProperty("_DstBlend")) _sparkMat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (_sparkMat.HasProperty("_ZWrite")) _sparkMat.SetFloat("_ZWrite", 0f);
            if (_sparkMat.HasProperty("_BaseColor")) _sparkMat.SetColor("_BaseColor", Color.white);
            if (_sparkMat.HasProperty("_Color")) _sparkMat.SetColor("_Color", Color.white);
            if (_sparkTex != null)
            {
                if (_sparkMat.HasProperty("_BaseMap")) _sparkMat.SetTexture("_BaseMap", _sparkTex);
                if (_sparkMat.HasProperty("_MainTex")) _sparkMat.SetTexture("_MainTex", _sparkTex);
            }
            _sparkMat.renderQueue = 3150;
        }

        private void EnsureEdgeFlashTexture()
        {
            if (_edgeFlashTex != null) return;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "CombatAndActionJuice_EdgeFlashTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size) * 2f - 1f;
                    // Rectangular + radial edge distance: clear center, soft glowing perimeter
                    float edgeDist = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
                    float radialDist = Mathf.Sqrt(nx * nx + ny * ny) * 0.72f;
                    float d = Mathf.Clamp01(Mathf.Max(edgeDist, radialDist));
                    float a = Mathf.SmoothStep(0.58f, 1.0f, d);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a * a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            _edgeFlashTex = tex;
        }

        private static Texture2D CreateRadialGlowTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "CombatAndActionJuice_SparkGlowTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = ((y + 0.5f) / size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size) * 2f - 1f;
                    float dist = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                    float core = Mathf.Pow(1f - dist, 2.2f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, core);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        // ------------------------------------------------------------------ OnGUI Rendering

        private void OnGUI()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            if (_flashTimer <= 0f && _popups.Count == 0) return;

            Color prevColor = GUI.color;

            // 1. Subtle radial edge flash
            if (_flashTimer > 0f && _flashDuration > 0f)
            {
                EnsureEdgeFlashTexture();
                if (_edgeFlashTex != null)
                {
                    float t = Mathf.Clamp01(_flashTimer / _flashDuration);
                    float alpha = _flashPeakAlpha * t * t;
                    GUI.color = new Color(_flashColor.r, _flashColor.g, _flashColor.b, alpha);
                    GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _edgeFlashTex, ScaleMode.StretchToFill);
                }
            }

            // 2. Crisp rising/fading screen-projected floating popups with bold drop shadow
            if (_popups.Count > 0)
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    EnsurePopupStyles();
                    float hudScale = Mathf.Clamp(AccessibilityState.HudScale, 0.8f, 1.25f);
                    int baseFontSize = Mathf.RoundToInt(22f * hudScale);

                    for (int i = 0; i < _popups.Count; i++)
                    {
                        FloatingPopup p = _popups[i];
                        float u = Mathf.Clamp01(p.age / p.duration);

                        // Ease-out cubic rise
                        float easeOut = 1f - (1f - u) * (1f - u) * (1f - u);
                        Vector3 sampleWorld = p.worldPos + Vector3.up * (p.riseMeters * easeOut);
                        Vector3 screen = cam.WorldToScreenPoint(sampleWorld);
                        if (screen.z <= 0.05f) continue;

                        float guiX = screen.x;
                        float guiY = Screen.height - screen.y - (p.screenDriftPx * easeOut);

                        // Quick pop-in scale punch (first 12%), smooth fade out (last 35%)
                        float popScale = u < 0.12f
                            ? Mathf.Lerp(0.72f, 1.16f, u / 0.12f)
                            : (u < 0.24f ? Mathf.Lerp(1.16f, 1f, (u - 0.12f) / 0.12f) : 1f);
                        float alpha = u > 0.65f ? Mathf.Clamp01((1f - u) / 0.35f) : 1f;
                        alpha *= alpha;

                        int fontSize = Mathf.Clamp(Mathf.RoundToInt(baseFontSize * popScale), 12, 42);
                        _popupShadowStyle.fontSize = fontSize;
                        _popupStyle.fontSize = fontSize;

                        float boxW = Mathf.Max(260f, p.text.Length * fontSize * 0.72f + 32f);
                        float boxH = fontSize + 16f;
                        Rect rect = new Rect(guiX - boxW * 0.5f, guiY - boxH * 0.5f, boxW, boxH);

                        // Bold multi-offset drop shadow for high-contrast legibility
                        GUI.color = new Color(0f, 0f, 0f, alpha * 0.86f);
                        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), p.text, _popupShadowStyle);
                        GUI.Label(new Rect(rect.x - 1f, rect.y + 1f, rect.width, rect.height), p.text, _popupShadowStyle);

                        // Crisp foreground text
                        GUI.color = new Color(p.color.r, p.color.g, p.color.b, alpha);
                        GUI.Label(rect, p.text, _popupStyle);
                    }
                }
            }

            GUI.color = prevColor;
        }

        private void EnsurePopupStyles()
        {
            if (_popupStyle == null)
            {
                _popupStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold,
                    richText = false,
                    wordWrap = false
                };
                _popupStyle.normal.textColor = Color.white;
            }
            if (_popupShadowStyle == null)
            {
                _popupShadowStyle = new GUIStyle(_popupStyle);
                _popupShadowStyle.normal.textColor = Color.black;
            }
        }
    }
}
