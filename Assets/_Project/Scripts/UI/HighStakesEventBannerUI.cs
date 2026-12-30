using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.UI
{
    /// <summary>
    /// Stylized comic/noir High-Stakes Event Title Cards that slam smoothly onto the screen
    /// for 4.0 seconds on major empire moments (Alliance Forged, Turf War Declared, Betrayal,
    /// District Captured, New City Unlocked, Syndicate Rank Up) without blocking player movement
    /// or cursor input.
    ///
    /// Self-bootstraps on all <c>City_*</c> scenes and auto-subscribes to
    /// <see cref="GameEvents.OnLevelUp"/> to celebrate syndicate rank-ups and city unlocks.
    ///
    /// Public static entry point (also reflection-discoverable from UL.Gameplay):
    /// <c>HighStakesEventBannerUI.Show(string kicker, string headline, string subline, Color accentColor)</c>.
    /// </summary>
    public sealed class HighStakesEventBannerUI : MonoBehaviour
    {
        // ------------------------------------------------------------------ Accent Palette

        /// <summary>Gold accent — Alliance Forged / Syndicate Rank Up.</summary>
        public static readonly Color AccentGold = new Color(0.957f, 0.769f, 0.306f, 1f);     // #F4C44E
        /// <summary>Crimson accent — Turf War Declared / Betrayal.</summary>
        public static readonly Color AccentCrimson = new Color(0.910f, 0.231f, 0.282f, 1f);  // #E83B48
        /// <summary>Emerald accent — District Captured.</summary>
        public static readonly Color AccentEmerald = new Color(0.180f, 0.878f, 0.549f, 1f);  // #2EE08C
        /// <summary>Cyan accent — New City Unlocked.</summary>
        public static readonly Color AccentCyan = new Color(0.220f, 0.851f, 0.961f, 1f);     // #38D9F5

        // ------------------------------------------------------------------ Timing Constants

        public const float SlideInSeconds = 0.34f;
        public const float HoldSeconds = 3.22f;
        public const float SlideOutSeconds = 0.44f;
        public const float TotalDurationSeconds = SlideInSeconds + HoldSeconds + SlideOutSeconds; // 4.0s
        private const int MaxQueueSize = 6;
        private const float NoirTiltDegrees = -1.6f;

        private sealed class BannerEntry
        {
            public string kicker;
            public string headline;
            public string subline;
            public Color accent;
            public float duration;
        }

        public static HighStakesEventBannerUI Instance { get; private set; }

        private readonly Queue<BannerEntry> _queue = new Queue<BannerEntry>();
        private BannerEntry _active;
        private float _elapsed;
        private bool _subscribed;

        // Procedural textures (cleaned up in OnDestroy)
        private Texture2D _whiteTex;
        private Texture2D _obsidianGradTex;
        private Texture2D _glowStripTex;
        private Texture2D _halftoneTex;

        // Cached IMGUI styles
        private GUIStyle _kickerStyle;
        private GUIStyle _headlineStyle;
        private GUIStyle _headlineShadowStyle;
        private GUIStyle _sublineStyle;
        private GUIStyle _sublineShadowStyle;

        // ------------------------------------------------------------------ Self-Bootstrap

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
            GameObject go = new GameObject("HighStakesEventBannerUI");
            go.AddComponent<HighStakesEventBannerUI>();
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
                GameEvents.OnLevelUp += HandleLevelUp;
                GameEvents.OnStateReplaced += HandleStateReplaced;
                _subscribed = true;
            }
        }

        private void OnDisable()
        {
            if (_subscribed)
            {
                GameEvents.OnLevelUp -= HandleLevelUp;
                GameEvents.OnStateReplaced -= HandleStateReplaced;
                _subscribed = false;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            DestroyTex(ref _whiteTex);
            DestroyTex(ref _obsidianGradTex);
            DestroyTex(ref _glowStripTex);
            DestroyTex(ref _halftoneTex);
        }

        private static void DestroyTex(ref Texture2D tex)
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
        }

        // ------------------------------------------------------------------ Public Static API

        /// <summary>
        /// Displays a comic/noir high-stakes event title card for 4.0 seconds (queues cleanly if
        /// another card is already on screen). Single <c>Show</c> signature so reflection callers
        /// in <c>UL.Gameplay</c> resolve unambiguously.
        /// </summary>
        public static void Show(string kicker, string headline, string subline, Color accentColor)
        {
            if (Instance == null) EnsureInActiveScene();
            if (Instance == null) return;

            string k = string.IsNullOrWhiteSpace(kicker) ? "HIGH STAKES EVENT" : kicker.Trim();
            string h = string.IsNullOrWhiteSpace(headline) ? "SYNDICATE UPDATE" : headline.Trim();
            string s = subline != null ? subline.Trim() : "";

            Color col = accentColor;
            col.a = 1f;
            if (col.r < 0.05f && col.g < 0.05f && col.b < 0.05f)
            {
                col = AccentGold;
            }

            Instance.EnqueueBanner(k, h, s, col, TotalDurationSeconds);
        }

        /// <summary>Gold preset card for forging an alliance.</summary>
        public static void ShowAllianceForged(string partnerName, string detail = null)
        {
            string who = string.IsNullOrWhiteSpace(partnerName) ? "SYNDICATE PACT" : partnerName.Trim().ToUpperInvariant();
            string sub = string.IsNullOrWhiteSpace(detail)
                ? "Joint street operations active — shared leverage across the corridor."
                : detail;
            Show("ALLIANCE FORGED", who, sub, AccentGold);
        }

        /// <summary>Crimson preset card for a declared turf war.</summary>
        public static void ShowTurfWarDeclared(string districtName, string rivalName = null)
        {
            string title = string.IsNullOrWhiteSpace(districtName)
                ? "STREETS ON FIRE"
                : districtName.Trim().ToUpperInvariant();
            string sub = string.IsNullOrWhiteSpace(rivalName)
                ? "Rival crews are moving on your corners — defend the block."
                : rivalName.Trim() + " declared open war for control of the district.";
            Show("TURF WAR DECLARED", title, sub, AccentCrimson);
        }

        /// <summary>Crimson preset card for a rival or crew betrayal.</summary>
        public static void ShowBetrayal(string rivalName, string detail = null)
        {
            string who = string.IsNullOrWhiteSpace(rivalName) ? "DOUBLE-CROSS" : rivalName.Trim().ToUpperInvariant();
            string sub = string.IsNullOrWhiteSpace(detail)
                ? "Trust shattered — expect retaliation on your turf."
                : detail;
            Show("BETRAYAL", who, sub, AccentCrimson);
        }

        /// <summary>Emerald preset card for capturing a district.</summary>
        public static void ShowDistrictCaptured(string districtName, string rewardSummary = null)
        {
            string title = string.IsNullOrWhiteSpace(districtName)
                ? "TERRITORY SECURED"
                : districtName.Trim().ToUpperInvariant();
            string sub = string.IsNullOrWhiteSpace(rewardSummary)
                ? "Your colors fly over every corner — street tribute flows in."
                : rewardSummary;
            Show("DISTRICT CAPTURED", title, sub, AccentEmerald);
        }

        /// <summary>Cyan preset card for unlocking a new corridor city.</summary>
        public static void ShowNewCityUnlocked(string cityName, int unlockLevel)
        {
            string title = string.IsNullOrWhiteSpace(cityName)
                ? "NEW TERRITORY"
                : cityName.Trim().ToUpperInvariant();
            string sub = "Level " + unlockLevel.ToString(CultureInfo.InvariantCulture)
                + " corridor route open — press [M] to travel and expand.";
            Show("NEW CITY UNLOCKED", title, sub, AccentCyan);
        }

        /// <summary>Clears any active and queued title cards.</summary>
        public static void ClearQueue()
        {
            if (Instance == null) return;
            Instance._queue.Clear();
            Instance._active = null;
            Instance._elapsed = 0f;
        }

        /// <summary>True while a high-stakes title card is currently animating on screen.</summary>
        public static bool IsShowing
        {
            get { return Instance != null && Instance._active != null; }
        }

        // ------------------------------------------------------------------ Event Handlers

        private void HandleStateReplaced()
        {
            _queue.Clear();
            _active = null;
            _elapsed = 0f;
        }

        private void HandleLevelUp(int newLevel)
        {
            if (newLevel <= 1) return;

            string unlockedCityName = FindUnlockedCityName(newLevel);
            string rankTitle = SyndicateRankTitle(newLevel);
            string levelText = newLevel.ToString(CultureInfo.InvariantCulture);

            string subline = string.IsNullOrEmpty(unlockedCityName)
                ? "Rank " + levelText + " attained — syndicate respect and street reach surge."
                : "Rank " + levelText + " attained — new corridor access unlocked ahead.";

            EnqueueBanner(
                "SYNDICATE RANK UP · LVL " + levelText,
                rankTitle,
                subline,
                AccentGold,
                TotalDurationSeconds);

            if (!string.IsNullOrEmpty(unlockedCityName))
            {
                ShowNewCityUnlocked(unlockedCityName, newLevel);
            }
        }

        private static string FindUnlockedCityName(int newLevel)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Catalog == null || gm.Catalog.cities == null) return "";

            List<CityData> cities = gm.Catalog.cities;
            for (int i = 0; i < cities.Count; i++)
            {
                CityData city = cities[i];
                if (city != null && city.unlockLevel == newLevel)
                {
                    return string.IsNullOrEmpty(city.displayName) ? city.id : city.displayName;
                }
            }
            return "";
        }

        private static string SyndicateRankTitle(int level)
        {
            switch (level)
            {
                case 2: return "STREET HUSTLER";
                case 3: return "BLOCK CAPTAIN";
                case 4: return "CREW LIEUTENANT";
                case 5: return "DISTRICT BOSS";
                case 6: return "CORRIDOR UNDERBOSS";
                case 7: return "HEARTLAND BARON";
                default: return level >= 8 ? "THE UNDERLORD" : "SYNDICATE OPERATIVE";
            }
        }

        // ------------------------------------------------------------------ Queue & Update

        private void EnqueueBanner(string kicker, string headline, string subline, Color accent, float duration)
        {
            if (_active != null
                && string.Equals(_active.kicker, kicker, StringComparison.OrdinalIgnoreCase)
                && string.Equals(_active.headline, headline, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (_queue.Count >= MaxQueueSize)
            {
                _queue.Dequeue();
            }

            var entry = new BannerEntry
            {
                kicker = kicker,
                headline = headline,
                subline = subline,
                accent = accent,
                duration = Mathf.Clamp(duration, 3.5f, 4.5f)
            };

            if (_active == null)
            {
                _active = entry;
                _elapsed = 0f;
            }
            else
            {
                _queue.Enqueue(entry);
            }
        }

        private void Update()
        {
            if (_active == null)
            {
                if (_queue.Count > 0)
                {
                    _active = _queue.Dequeue();
                    _elapsed = 0f;
                }
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _elapsed += dt;

            if (_elapsed >= _active.duration)
            {
                _active = _queue.Count > 0 ? _queue.Dequeue() : null;
                _elapsed = 0f;
            }
        }

        // ------------------------------------------------------------------ IMGUI Rendering

        private void OnGUI()
        {
            if (_active == null) return;
            if (UIScreenRules.FrontMenuActive) return;

            EnsureAssetsAndStyles();

            float dur = _active.duration;
            float slideIn = SlideInSeconds;
            float slideOut = SlideOutSeconds;
            float holdEnd = Mathf.Max(slideIn, dur - slideOut);

            bool reducedMotion = !AccessibilityState.CameraBob;

            float alpha;
            float slideOffsetX = 0f;
            float scalePunch = 1f;
            float flashSweep01 = -1f;

            if (_elapsed < slideIn)
            {
                float t = Mathf.Clamp01(_elapsed / slideIn);
                float eased = EaseOutBack(t);
                alpha = EaseOutCubic(t);
                if (!reducedMotion)
                {
                    slideOffsetX = Mathf.Lerp(-460f, 0f, eased);
                    scalePunch = Mathf.Lerp(1.04f, 1.0f, EaseOutCubic(t));
                }
                flashSweep01 = t;
            }
            else if (_elapsed < holdEnd)
            {
                alpha = 1f;
                float holdElapsed = _elapsed - slideIn;
                if (holdElapsed < 0.22f)
                {
                    flashSweep01 = 1f + (holdElapsed / 0.22f) * 0.4f;
                }
            }
            else
            {
                float t = Mathf.Clamp01((_elapsed - holdEnd) / slideOut);
                float eased = EaseInCubic(t);
                alpha = 1f - eased;
                if (!reducedMotion)
                {
                    slideOffsetX = Mathf.Lerp(0f, 340f, eased);
                }
            }

            if (alpha <= 0.004f) return;

            float cardW = Mathf.Clamp(Screen.width * 0.46f, 440f, 680f);
            cardW = Mathf.Min(cardW, Screen.width - 48f);
            float cardH = 122f;
            float centerX = Screen.width * 0.5f + slideOffsetX;
            float topY = Mathf.Clamp(Screen.height * 0.11f, 76f, 132f);
            float centerY = topY + cardH * 0.5f;

            int prevDepth = GUI.depth;
            Color prevColor = GUI.color;
            Matrix4x4 prevMatrix = GUI.matrix;

            GUI.depth = -25;

            if (!reducedMotion)
            {
                Matrix4x4 m = Matrix4x4.TRS(
                    new Vector3(centerX, centerY, 0f),
                    Quaternion.Euler(0f, 0f, NoirTiltDegrees),
                    new Vector3(scalePunch, scalePunch, 1f));
                GUI.matrix = prevMatrix * m * Matrix4x4.Translate(new Vector3(-centerX, -centerY, 0f));
            }

            Rect cardRect = new Rect(centerX - cardW * 0.5f, topY, cardW, cardH);
            Color accent = _active.accent;
            float pulse = 0.86f + 0.14f * Mathf.Sin(_elapsed * 5.2f);
            float holdProgress = 1f - Mathf.Clamp01((_elapsed - slideIn) / Mathf.Max(0.1f, holdEnd - slideIn));

            DrawNoirCard(cardRect, accent, alpha, pulse, holdProgress, flashSweep01);
            DrawCardTypography(cardRect, _active, accent, alpha);

            GUI.matrix = prevMatrix;
            GUI.color = prevColor;
            GUI.depth = prevDepth;
        }

        private void DrawNoirCard(Rect rect, Color accent, float alpha, float pulse, float holdProgress, float flashSweep01)
        {
            // 1. Deep comic-ink drop shadow
            GUI.color = new Color(0f, 0f, 0f, 0.72f * alpha);
            GUI.DrawTexture(new Rect(rect.x + 8f, rect.y + 9f, rect.width, rect.height), _whiteTex);

            // 2. Soft luminous accent aura behind card
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.24f * pulse * alpha);
            GUI.DrawTexture(new Rect(rect.x - 5f, rect.y - 5f, rect.width + 10f, rect.height + 10f), _whiteTex);

            // 3. Outer crisp accent rim
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.92f * alpha);
            GUI.DrawTexture(new Rect(rect.x - 2f, rect.y - 2f, rect.width + 4f, rect.height + 4f), _whiteTex);

            // 4. Dark-obsidian card surface
            GUI.color = new Color(1f, 1f, 1f, 0.97f * alpha);
            GUI.DrawTexture(rect, _obsidianGradTex);

            // 5. Subtle comic halftone dot texture across the card
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.08f * alpha);
            GUI.DrawTextureWithTexCoords(
                rect,
                _halftoneTex,
                new Rect(0f, 0f, rect.width / 32f, rect.height / 32f));

            // 6. Subtle inner noir hairline border
            GUI.color = new Color(1f, 1f, 1f, 0.10f * alpha);
            DrawBorder(new Rect(rect.x + 4f, rect.y + 4f, rect.width - 8f, rect.height - 8f), 1f);

            // 7. Bright glowing left vertical pillar + soft bloom strip
            GUI.color = new Color(accent.r, accent.g, accent.b, 1f * alpha);
            GUI.DrawTexture(new Rect(rect.x, rect.y, 9f, rect.height), _whiteTex);

            GUI.color = new Color(accent.r, accent.g, accent.b, 0.42f * pulse * alpha);
            GUI.DrawTexture(new Rect(rect.x + 9f, rect.y, 44f, rect.height), _glowStripTex);

            // 8. Top-right accent notch bar & right edge razor trim
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.95f * pulse * alpha);
            GUI.DrawTexture(new Rect(rect.x + rect.width - 88f, rect.y, 88f, 4f), _whiteTex);
            GUI.DrawTexture(new Rect(rect.x + rect.width - 4f, rect.y, 4f, rect.height), _whiteTex);

            // 9. Bottom luminous drain bar showing remaining hold beat
            float barW = (rect.width - 13f) * holdProgress;
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.22f * alpha);
            GUI.DrawTexture(new Rect(rect.x + 9f, rect.y + rect.height - 4f, rect.width - 13f, 4f), _whiteTex);
            if (barW > 1f)
            {
                GUI.color = new Color(accent.r, accent.g, accent.b, 0.95f * pulse * alpha);
                GUI.DrawTexture(new Rect(rect.x + 9f, rect.y + rect.height - 4f, barW, 4f), _whiteTex);
            }

            // 10. Impact light-sweep highlight on slam-in
            if (flashSweep01 >= 0f && flashSweep01 <= 1.4f)
            {
                float sweepX = Mathf.Lerp(rect.x - 60f, rect.x + rect.width + 20f, Mathf.Clamp01(flashSweep01));
                float sweepAlpha = (1f - Mathf.Clamp01(flashSweep01 / 1.4f)) * 0.28f * alpha;
                GUI.color = new Color(1f, 0.98f, 0.92f, sweepAlpha);
                GUI.DrawTexture(new Rect(sweepX, rect.y, 52f, rect.height), _whiteTex);
            }
        }

        private void DrawCardTypography(Rect rect, BannerEntry entry, Color accent, float alpha)
        {
            float padLeft = 26f;
            float padRight = 22f;
            float contentW = rect.width - padLeft - padRight;
            float x = rect.x + padLeft;

            // Kicker ribbon chip
            string kickerLabel = "\u25C6  " + entry.kicker.ToUpperInvariant() + "  \u25C6";
            Rect kickerBg = new Rect(x, rect.y + 13f, Mathf.Min(contentW, 380f), 22f);
            GUI.color = new Color(accent.r * 0.22f, accent.g * 0.22f, accent.b * 0.22f, 0.85f * alpha);
            GUI.DrawTexture(kickerBg, _whiteTex);
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.85f * alpha);
            GUI.DrawTexture(new Rect(kickerBg.x, kickerBg.y + kickerBg.height - 1.5f, kickerBg.width, 1.5f), _whiteTex);

            GUI.color = new Color(1f, 1f, 1f, alpha);
            _kickerStyle.normal.textColor = Color.Lerp(accent, Color.white, 0.22f);
            GUI.Label(new Rect(kickerBg.x + 8f, kickerBg.y + 1f, kickerBg.width - 16f, kickerBg.height), kickerLabel, _kickerStyle);

            // Headline with bold noir drop-shadow
            Rect headRect = new Rect(x, rect.y + 39f, contentW, 42f);
            string headlineUpper = entry.headline.ToUpperInvariant();
            _headlineShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.90f * alpha);
            GUI.Label(new Rect(headRect.x + 2.5f, headRect.y + 2.5f, headRect.width, headRect.height), headlineUpper, _headlineShadowStyle);

            _headlineStyle.normal.textColor = new Color(0.985f, 0.965f, 0.925f, alpha);
            GUI.Label(headRect, headlineUpper, _headlineStyle);

            // Subline
            if (!string.IsNullOrEmpty(entry.subline))
            {
                Rect subRect = new Rect(x, rect.y + 82f, contentW, 32f);
                _sublineShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f * alpha);
                GUI.Label(new Rect(subRect.x + 1.5f, subRect.y + 1.5f, subRect.width, subRect.height), entry.subline, _sublineShadowStyle);

                _sublineStyle.normal.textColor = new Color(0.84f, 0.83f, 0.79f, 0.96f * alpha);
                GUI.Label(subRect, entry.subline, _sublineStyle);
            }
        }

        private void DrawBorder(Rect r, float thickness)
        {
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, thickness), _whiteTex);
            GUI.DrawTexture(new Rect(r.x, r.y + r.height - thickness, r.width, thickness), _whiteTex);
            GUI.DrawTexture(new Rect(r.x, r.y, thickness, r.height), _whiteTex);
            GUI.DrawTexture(new Rect(r.x + r.width - thickness, r.y, thickness, r.height), _whiteTex);
        }

        // ------------------------------------------------------------------ Procedural Textures & Styles

        private void EnsureAssetsAndStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }

            if (_obsidianGradTex == null)
            {
                const int w = 64;
                const int h = 8;
                _obsidianGradTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                _obsidianGradTex.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < h; y++)
                {
                    float vy = y / (float)(h - 1);
                    for (int x = 0; x < w; x++)
                    {
                        float vx = x / (float)(w - 1);
                        float sheen = Mathf.Exp(-Mathf.Pow((vx - 0.28f) * 3.2f, 2f)) * 0.045f;
                        float topLift = vy * 0.025f;
                        float r = 0.048f + sheen + topLift;
                        float g = 0.044f + sheen * 0.9f + topLift;
                        float b = 0.056f + sheen * 1.1f + topLift;
                        _obsidianGradTex.SetPixel(x, y, new Color(r, g, b, 0.96f));
                    }
                }
                _obsidianGradTex.Apply();
            }

            if (_glowStripTex == null)
            {
                const int w = 64;
                _glowStripTex = new Texture2D(w, 1, TextureFormat.RGBA32, false);
                _glowStripTex.wrapMode = TextureWrapMode.Clamp;
                for (int x = 0; x < w; x++)
                {
                    float t = x / (float)(w - 1);
                    float falloff = Mathf.Pow(1f - t, 2.2f);
                    _glowStripTex.SetPixel(x, 0, new Color(1f, 1f, 1f, falloff));
                }
                _glowStripTex.Apply();
            }

            if (_halftoneTex == null)
            {
                const int size = 16;
                _halftoneTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                _halftoneTex.wrapMode = TextureWrapMode.Repeat;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        bool dot = ((x % 8 == 2 || x % 8 == 3) && (y % 8 == 2 || y % 8 == 3))
                            || ((x % 8 == 6 || x % 8 == 7) && (y % 8 == 6 || y % 8 == 7));
                        _halftoneTex.SetPixel(x, y, dot ? new Color(1f, 1f, 1f, 0.9f) : new Color(0f, 0f, 0f, 0f));
                    }
                }
                _halftoneTex.Apply();
            }

            if (_kickerStyle == null)
            {
                _kickerStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    wordWrap = false,
                    clipping = TextClipping.Clip
                };
            }

            if (_headlineStyle == null)
            {
                _headlineStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 28,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    wordWrap = false,
                    clipping = TextClipping.Clip
                };
                _headlineShadowStyle = new GUIStyle(_headlineStyle);
            }

            if (_sublineStyle == null)
            {
                _sublineStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Normal,
                    alignment = TextAnchor.UpperLeft,
                    wordWrap = true,
                    clipping = TextClipping.Clip
                };
                _sublineShadowStyle = new GUIStyle(_sublineStyle);
            }
        }

        // ------------------------------------------------------------------ Easing Math

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            return 1f - inv * inv * inv;
        }

        private static float EaseInCubic(float t)
        {
            float c = Mathf.Clamp01(t);
            return c * c * c;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.35f;
            const float c3 = c1 + 1f;
            float x = Mathf.Clamp01(t) - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }
    }
}
