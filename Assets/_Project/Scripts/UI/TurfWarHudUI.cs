using System;
using System.Globalization;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.UI
{
    /// <summary>
    /// Live High-Stakes Turf War HUD Overlay.
    /// Self-bootstraps on City_* scenes and renders in OnGUI while TurfWarRules.ActiveWar != null:
    ///   - Subtle pulsing crimson screen-edge glow scaled by war escalation tier
    ///   - Top-center crimson-and-gold tactical war bar showing:
    ///       * TURF WAR · &lt;DistrictName&gt; + Escalation Tier (SKIRMISH / BLOCK WAR / SYNDICATE WAR)
    ///       * AT STAKE: $&lt;WagerCash&gt; + DISTRICT CONTROL
    ///       * Live progress bar showing ENFORCERS REMAINING: X / Y
    ///       * Bottom prompt hint: [LMB / F] Fight Enforcers · Defeat rival crew to claim the district!
    /// Pure display HUD: never blocks world input or modifies WorldState.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TurfWarHudUI : MonoBehaviour
    {
        public static TurfWarHudUI Instance { get; private set; }

        private const string PromptHint = "[LMB / F] Fight Enforcers \u00B7 Defeat rival crew to claim the district!";

        // Palette tokens (crimson & syndicate gold)
        private static readonly Color PanelBg = new Color(0.08f, 0.025f, 0.035f, 0.93f);
        private static readonly Color PanelHeaderWash = new Color(0.36f, 0.04f, 0.07f, 0.42f);
        private static readonly Color PanelShadow = new Color(0f, 0f, 0f, 0.58f);
        private static readonly Color GoldBorder = new Color(0.90f, 0.70f, 0.25f, 0.95f);
        private static readonly Color GoldBright = new Color(1.00f, 0.85f, 0.42f, 1.00f);
        private static readonly Color CrimsonAccent = new Color(0.84f, 0.11f, 0.17f, 1.00f);
        private static readonly Color CrimsonFillTop = new Color(0.98f, 0.36f, 0.26f, 0.78f);
        private static readonly Color TrackBg = new Color(0.06f, 0.02f, 0.03f, 0.96f);
        private static readonly Color TrackBorder = new Color(0.74f, 0.56f, 0.20f, 0.82f);
        private static readonly Color IvoryText = new Color(0.99f, 0.95f, 0.87f, 1.00f);
        private static readonly Color HintText = new Color(0.90f, 0.85f, 0.76f, 0.94f);
        private static readonly Color TierSkirmishBg = new Color(0.68f, 0.30f, 0.09f, 0.95f);
        private static readonly Color TierBlockWarBg = new Color(0.72f, 0.10f, 0.15f, 0.96f);
        private static readonly Color TierSyndicateBg = new Color(0.84f, 0.06f, 0.16f, 0.98f);

        private Texture2D _whiteTex;
        private GUIStyle _titleStyle;
        private GUIStyle _titleShadowStyle;
        private GUIStyle _tierBadgeStyle;
        private GUIStyle _stakesStyle;
        private GUIStyle _barLabelStyle;
        private GUIStyle _barLabelShadowStyle;
        private GUIStyle _hintStyle;

        private TurfDistrictStatus _trackedWar;
        private float _displayedFill01 = 1f;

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

            GameObject go = new GameObject("TurfWarHudUI");
            go.AddComponent<TurfWarHudUI>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_whiteTex != null)
            {
                Destroy(_whiteTex);
                _whiteTex = null;
            }
        }

        private void Update()
        {
            TurfDistrictStatus war = TurfWarRules.ActiveWar;
            if (war == null)
            {
                _trackedWar = null;
                _displayedFill01 = 1f;
                return;
            }

            int total = Mathf.Max(1, war.totalEnemies);
            int remaining = Mathf.Clamp(war.enemiesRemaining, 0, total);
            float targetFill = (float)remaining / total;

            if (_trackedWar != war)
            {
                _trackedWar = war;
                _displayedFill01 = targetFill;
            }
            else
            {
                _displayedFill01 = Mathf.MoveTowards(_displayedFill01, targetFill, Time.unscaledDeltaTime * 2.5f);
            }
        }

        private void EnsureResources()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _whiteTex.name = "TurfWarHudUI_White";
                _whiteTex.hideFlags = HideFlags.HideAndDontSave;
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }

            if (_titleStyle != null) return;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Clip
            };
            _titleStyle.normal.textColor = IvoryText;

            _titleShadowStyle = new GUIStyle(_titleStyle);
            _titleShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);

            _tierBadgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip
            };
            _tierBadgeStyle.normal.textColor = IvoryText;

            _stakesStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip
            };
            _stakesStyle.normal.textColor = GoldBright;

            _barLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip
            };
            _barLabelStyle.normal.textColor = IvoryText;

            _barLabelShadowStyle = new GUIStyle(_barLabelStyle);
            _barLabelShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.90f);

            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip
            };
            _hintStyle.normal.textColor = HintText;
        }

        private void OnGUI()
        {
            TurfDistrictStatus war = TurfWarRules.ActiveWar;
            if (war == null) return;
            if (UIScreenRules.FrontMenuActive) return;
            if (Event.current == null || Event.current.type != EventType.Repaint) return;

            EnsureResources();

            int prevDepth = GUI.depth;
            Color prevColor = GUI.color;
            GUI.depth = 5;

            try
            {
                TurfWarTier tier = TurfWarRules.TierForTension(war.tension);
                float pulseSpeed = TierPulseSpeed(tier);
                float pulse01 = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);

                DrawCrimsonEdgeGlow(tier, pulse01);
                DrawTopWarBar(war, tier, pulse01);
            }
            finally
            {
                GUI.color = prevColor;
                GUI.depth = prevDepth;
            }
        }

        private void DrawCrimsonEdgeGlow(TurfWarTier tier, float pulse01)
        {
            float sw = Screen.width;
            float sh = Screen.height;
            float intensity = tier == TurfWarTier.SyndicateWar ? 1.25f
                : (tier == TurfWarTier.BlockWar ? 1.10f : 0.95f);

            float outerAlpha = Mathf.Lerp(0.10f, 0.22f, pulse01) * intensity;
            float midAlpha = Mathf.Lerp(0.045f, 0.10f, pulse01) * intensity;
            float innerAlpha = Mathf.Lerp(0.015f, 0.045f, pulse01) * intensity;

            DrawEdgeBand(sw, sh, 6f, new Color(0.86f, 0.06f, 0.12f, Mathf.Clamp01(outerAlpha)));
            DrawEdgeBand(sw, sh, 20f, new Color(0.76f, 0.05f, 0.10f, Mathf.Clamp01(midAlpha)));
            DrawEdgeBand(sw, sh, 44f, new Color(0.58f, 0.03f, 0.07f, Mathf.Clamp01(innerAlpha)));
        }

        private void DrawEdgeBand(float sw, float sh, float thickness, Color color)
        {
            float t = Mathf.Min(thickness, Mathf.Min(sw, sh) * 0.25f);
            DrawSolidRect(new Rect(0f, 0f, sw, t), color);
            DrawSolidRect(new Rect(0f, sh - t, sw, t), color);
            float midH = Mathf.Max(0f, sh - t * 2f);
            DrawSolidRect(new Rect(0f, t, t, midH), color);
            DrawSolidRect(new Rect(sw - t, t, t, midH), color);
        }

        private void DrawTopWarBar(TurfDistrictStatus war, TurfWarTier tier, float pulse01)
        {
            float maxW = Mathf.Max(320f, Screen.width - 24f);
            float barW = Mathf.Clamp(Screen.width * 0.46f, 490f, 680f);
            if (barW > maxW) barW = maxW;
            const float barH = 134f;

            float x = Mathf.Round((Screen.width - barW) * 0.5f);
            const float y = 14f;
            Rect panel = new Rect(x, y, barW, barH);

            // Drop shadow + dark obsidian-crimson body
            DrawSolidRect(new Rect(panel.x + 3f, panel.y + 4f, panel.width, panel.height), PanelShadow);
            DrawSolidRect(panel, PanelBg);

            // Top tactical crimson header wash
            DrawSolidRect(new Rect(panel.x + 2f, panel.y + 2f, panel.width - 4f, 42f), PanelHeaderWash);

            // Crisp gold outer frame + pulsing inner crimson hairline
            DrawBorder(panel, 2f, GoldBorder);
            Color innerGlow = new Color(CrimsonAccent.r, CrimsonAccent.g, CrimsonAccent.b, Mathf.Lerp(0.45f, 0.90f, pulse01));
            DrawBorder(new Rect(panel.x + 3f, panel.y + 3f, panel.width - 6f, panel.height - 6f), 1f, innerGlow);

            // Top gold center crest bar
            float crestW = Mathf.Min(160f, panel.width * 0.28f);
            DrawSolidRect(new Rect(panel.x + (panel.width - crestW) * 0.5f, panel.y - 1f, crestW, 3f), GoldBright);

            // Row 1: TURF WAR · <DistrictName> + Escalation Tier Pill
            string districtLabel = string.IsNullOrEmpty(war.districtName) ? "CONTESTED BLOCK" : war.districtName.ToUpperInvariant();
            string headerText = "TURF WAR \u00B7 " + districtLabel;
            string tierText = TierDisplayLabel(tier);

            const float padX = 16f;
            float badgeW = tier == TurfWarTier.SyndicateWar ? 132f : 112f;
            const float badgeH = 24f;
            Rect badgeRect = new Rect(panel.xMax - padX - badgeW, panel.y + 11f, badgeW, badgeH);
            Rect titleRect = new Rect(panel.x + padX, panel.y + 9f, Mathf.Max(120f, badgeRect.x - (panel.x + padX) - 10f), 28f);

            GUI.Label(new Rect(titleRect.x + 1f, titleRect.y + 1f, titleRect.width, titleRect.height), headerText, _titleShadowStyle);
            GUI.Label(titleRect, headerText, _titleStyle);

            Color tierBg = TierBadgeColor(tier);
            DrawSolidRect(badgeRect, tierBg);
            Color badgeBorder = tier == TurfWarTier.SyndicateWar
                ? Color.Lerp(GoldBorder, GoldBright, pulse01)
                : GoldBorder;
            DrawBorder(badgeRect, 1f, badgeBorder);
            GUI.Label(badgeRect, tierText, _tierBadgeStyle);

            // Divider line under header
            DrawSolidRect(new Rect(panel.x + padX, panel.y + 44f, panel.width - padX * 2f, 1f), new Color(0.90f, 0.70f, 0.25f, 0.35f));

            // Row 2: AT STAKE: $<WagerCash> + DISTRICT CONTROL
            int wager = Mathf.Max(0, war.wagerCash);
            string wagerStr = wager.ToString("N0", CultureInfo.InvariantCulture);
            string stakesText = "AT STAKE: $" + wagerStr + " + DISTRICT CONTROL";
            Rect stakesRect = new Rect(panel.x + padX, panel.y + 49f, panel.width - padX * 2f, 22f);
            GUI.Label(stakesRect, stakesText, _stakesStyle);

            // Row 3: Live Progress Bar — ENFORCERS REMAINING: X / Y
            int total = Mathf.Max(1, war.totalEnemies);
            int remaining = Mathf.Clamp(war.enemiesRemaining, 0, total);
            float fill01 = Mathf.Clamp01(_displayedFill01);

            Rect barRect = new Rect(panel.x + padX, panel.y + 75f, panel.width - padX * 2f, 26f);
            DrawSolidRect(barRect, TrackBg);

            float innerW = Mathf.Max(0f, barRect.width - 4f);
            float fillW = Mathf.Round(innerW * fill01);
            if (fillW > 0f)
            {
                Color fillCol = Color.Lerp(new Color(0.76f, 0.09f, 0.14f, 0.96f), new Color(0.92f, 0.16f, 0.18f, 0.98f), pulse01);
                Rect fillRect = new Rect(barRect.x + 2f, barRect.y + 2f, fillW, barRect.height - 4f);
                DrawSolidRect(fillRect, fillCol);
                // Top specular highlight along the fill
                DrawSolidRect(new Rect(fillRect.x, fillRect.y, fillRect.width, 3f), CrimsonFillTop);
                // Gold leading-edge cap
                if (fillW >= 4f && fill01 < 0.999f)
                {
                    DrawSolidRect(new Rect(fillRect.xMax - 2f, fillRect.y, 2f, fillRect.height), GoldBright);
                }
            }

            DrawBorder(barRect, 1.5f, TrackBorder);

            string enforcersText = "ENFORCERS REMAINING: " + remaining.ToString(CultureInfo.InvariantCulture)
                + " / " + total.ToString(CultureInfo.InvariantCulture);
            GUI.Label(new Rect(barRect.x + 1f, barRect.y + 1f, barRect.width, barRect.height), enforcersText, _barLabelShadowStyle);
            GUI.Label(barRect, enforcersText, _barLabelStyle);

            // Row 4: Bottom prompt hint
            Rect hintRect = new Rect(panel.x + padX, panel.y + 106f, panel.width - padX * 2f, 22f);
            GUI.Label(hintRect, PromptHint, _hintStyle);
        }

        private void DrawSolidRect(Rect rect, Color color)
        {
            if (rect.width <= 0f || rect.height <= 0f || _whiteTex == null) return;
            GUI.color = color;
            GUI.DrawTexture(rect, _whiteTex);
            GUI.color = Color.white;
        }

        private void DrawBorder(Rect rect, float thickness, Color color)
        {
            DrawSolidRect(new Rect(rect.x, rect.y, rect.width, thickness), color);
            DrawSolidRect(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            DrawSolidRect(new Rect(rect.x, rect.y, thickness, rect.height), color);
            DrawSolidRect(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        private static string TierDisplayLabel(TurfWarTier tier)
        {
            switch (tier)
            {
                case TurfWarTier.SyndicateWar: return "SYNDICATE WAR";
                case TurfWarTier.BlockWar: return "BLOCK WAR";
                default: return "SKIRMISH";
            }
        }

        private static Color TierBadgeColor(TurfWarTier tier)
        {
            switch (tier)
            {
                case TurfWarTier.SyndicateWar: return TierSyndicateBg;
                case TurfWarTier.BlockWar: return TierBlockWarBg;
                default: return TierSkirmishBg;
            }
        }

        private static float TierPulseSpeed(TurfWarTier tier)
        {
            switch (tier)
            {
                case TurfWarTier.SyndicateWar: return 5.2f;
                case TurfWarTier.BlockWar: return 4.0f;
                default: return 3.0f;
            }
        }
    }
}
