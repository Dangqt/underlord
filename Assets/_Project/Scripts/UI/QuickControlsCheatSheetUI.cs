using System;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.UI
{
    /// <summary>
    /// [F1] Quick Controls &amp; Empire Guide Overlay.
    /// Displays a crisp two-column dark-gold IMGUI cheat sheet covering every core street
    /// control and syndicate empire loop, plus a non-intrusive bottom-left HUD hint pill
    /// while in UILayer.WorldHud.
    ///
    /// Implements IScreen at UILayer.LiveOverlay so UIScreenStack automatically frees the
    /// cursor and blocks world input while open without pausing the live world.
    /// Auto-bootstraps on City_* scenes.
    /// </summary>
    public sealed class QuickControlsCheatSheetUI : MonoBehaviour, IScreen
    {
        private readonly struct ControlEntry
        {
            public readonly string KeyLabel;
            public readonly string Title;
            public readonly string Detail;
            public readonly bool Highlighted;

            public ControlEntry(string keyLabel, string title, string detail, bool highlighted = false)
            {
                KeyLabel = keyLabel;
                Title = title;
                Detail = detail;
                Highlighted = highlighted;
            }
        }

        public const string ScreenIdValue = "quick_controls_guide";
        private const string HudPillText = "[F1] Controls · [J] Friends · [K] Craft · [L] Clean Cash";

        public static QuickControlsCheatSheetUI Instance { get; private set; }

        // IScreen
        public string ScreenId { get { return ScreenIdValue; } }
        public UILayer Layer { get { return UILayer.LiveOverlay; } }
        public bool IsOpen { get { return _isOpen; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return false; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Live; } }
        public int SortOrder { get { return 22; } }

        private static readonly ControlEntry[] CoreStreetControls =
        {
            new ControlEntry("WASD / Shift", "Move & Sprint", "Navigate streets, alleys, storefronts & interiors"),
            new ControlEntry("E", "Interact / Talk / Stock Counter", "Speak with NPCs, use benches, enter shops & stock counters"),
            new ControlEntry("1–8", "Select Hotbar Slot", "Hold [LMB] to Use/Consume held item!"),
            new ControlEntry("K", "Open Crafting & Mixing Bench", "Prepare batches, mix ingredients & run craft tasks"),
            new ControlEntry("B", "Interior Grid Build Mode", "Place grow pots, stations, racks & furniture indoors"),
            new ControlEntry("P / G / LMB·F", "Street Hustle & Combat", "[P] Rob NPC · [G] Pickpocket · [LMB/F] Brawl"),
            new ControlEntry("V / R", "Police Checkpoints", "[V] Bribe Police · [R] Run from Checkpoint")
        };

        private static readonly ControlEntry[] EmpireTurfControls =
        {
            new ControlEntry("M", "Heartland World Map", "View districts, routes & fast-travel landmarks"),
            new ControlEntry("Tab", "Phone", "Businesses, Deals, Bank & Live Street Feed"),
            new ControlEntry("J", "Friends & Rivals Corkboard", "Alliances & Turf Wars", true),
            new ControlEntry("L", "Clean / Launder Dirty Cash", "Wash street earnings into clean spendable cash", true),
            new ControlEntry("F6", "Cycle Weather", "Switch live Heartland atmosphere & weather"),
            new ControlEntry("F7", "Enter/Cycle F1 Procedural Cities", "Explore & cycle generated city layouts"),
            new ControlEntry("F8", "Preview All 5 Districts Unlocked", "Inspect every Heartland district right away"),
            new ControlEntry("F1", "Toggle This Guide", "Open or dismiss this controls sheet anytime")
        };

        private bool _isOpen;
        private int _openedFrame = -1;

        private Texture2D _whiteTex;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _sectionHeaderStyle;
        private GUIStyle _keyBadgeStyle;
        private GUIStyle _entryTitleStyle;
        private GUIStyle _entryDetailStyle;
        private GUIStyle _footerStyle;
        private GUIStyle _footerRightStyle;
        private GUIStyle _closeBtnStyle;
        private GUIStyle _hudPillStyle;

        // Dark-gold palette
        private static readonly Color ScrimColor = new Color(0.02f, 0.02f, 0.03f, 0.78f);
        private static readonly Color GoldBorderColor = new Color(0.92f, 0.72f, 0.30f, 0.92f);
        private static readonly Color GoldAccentColor = new Color(1.00f, 0.84f, 0.42f, 1.00f);
        private static readonly Color GoldMutedColor = new Color(0.84f, 0.68f, 0.34f, 0.50f);
        private static readonly Color CardBgColor = new Color(0.08f, 0.07f, 0.06f, 0.97f);
        private static readonly Color ColumnBgColor = new Color(0.11f, 0.10f, 0.09f, 0.92f);
        private static readonly Color RowBgColor = new Color(0.14f, 0.13f, 0.11f, 0.94f);
        private static readonly Color RowHighlightBgColor = new Color(0.18f, 0.15f, 0.10f, 0.96f);
        private static readonly Color RowHoverBgColor = new Color(0.22f, 0.19f, 0.13f, 0.98f);
        private static readonly Color KeyBadgeBgColor = new Color(0.07f, 0.06f, 0.05f, 0.98f);
        private static readonly Color KeyBadgeRimColor = new Color(0.86f, 0.67f, 0.28f, 0.78f);
        private static readonly Color HudPillBgColor = new Color(0.06f, 0.05f, 0.05f, 0.76f);
        private static readonly Color HudPillBorderColor = new Color(0.90f, 0.72f, 0.32f, 0.48f);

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
            GameObject go = new GameObject("QuickControlsCheatSheetUI");
            go.AddComponent<QuickControlsCheatSheetUI>();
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

        private void OnEnable()
        {
            UIScreenStack.Register(this);
            GameEvents.OnStateReplaced += HandleStateReplaced;
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            Close();
            UIScreenStack.Unregister(this);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_whiteTex != null) Destroy(_whiteTex);
        }

        private void HandleStateReplaced()
        {
            Close();
        }

        public bool Open()
        {
            if (_isOpen) return true;
            if (UIScreenRules.FrontMenuActive) return false;
            if (Underlord.Gameplay.MinigameDirector.IsActive) return false;

            _isOpen = true;
            _openedFrame = Time.frameCount;
            UIScreenStack.Sync(this);
            return true;
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            UIScreenStack.Sync(this);
        }

        public void Toggle()
        {
            if (_isOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!_isOpen)
            {
                if (Input.GetKeyDown(KeyCode.F1)
                    && UIScreenStack.CurrentLayer == UILayer.WorldHud
                    && !UIScreenStack.ClosedThisFrame
                    && !UIScreenRules.FrontMenuActive
                    && !Underlord.Gameplay.MinigameDirector.IsActive)
                {
                    Open();
                }
                return;
            }

            if (Time.frameCount == _openedFrame) return;

            if (Input.GetKeyDown(KeyCode.F1) || Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }
#endif
        }

        // ------------------------------------------------------------------ IMGUI Styles & Helpers

        private void EnsureStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }

            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 22,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
                _titleStyle.normal.textColor = GoldAccentColor;
            }

            if (_subtitleStyle == null)
            {
                _subtitleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Normal,
                    alignment = TextAnchor.MiddleLeft
                };
                _subtitleStyle.normal.textColor = new Color(0.76f, 0.72f, 0.64f, 1f);
            }

            if (_sectionHeaderStyle == null)
            {
                _sectionHeaderStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
                _sectionHeaderStyle.normal.textColor = GoldAccentColor;
            }

            if (_keyBadgeStyle == null)
            {
                _keyBadgeStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _keyBadgeStyle.normal.textColor = new Color(1f, 0.88f, 0.50f, 1f);
            }

            if (_entryTitleStyle == null)
            {
                _entryTitleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
                _entryTitleStyle.normal.textColor = new Color(0.96f, 0.94f, 0.89f, 1f);
            }

            if (_entryDetailStyle == null)
            {
                _entryDetailStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    wordWrap = true,
                    alignment = TextAnchor.UpperLeft
                };
                _entryDetailStyle.normal.textColor = new Color(0.76f, 0.74f, 0.69f, 1f);
            }

            if (_footerStyle == null)
            {
                _footerStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
                _footerStyle.normal.textColor = new Color(0.86f, 0.78f, 0.58f, 1f);
            }

            if (_footerRightStyle == null)
            {
                _footerRightStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    alignment = TextAnchor.MiddleRight
                };
                _footerRightStyle.normal.textColor = new Color(0.68f, 0.66f, 0.62f, 1f);
            }

            if (_closeBtnStyle == null)
            {
                _closeBtnStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _closeBtnStyle.normal.textColor = new Color(1f, 0.92f, 0.70f, 1f);
                _closeBtnStyle.hover.textColor = Color.white;
            }

            if (_hudPillStyle == null)
            {
                _hudPillStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _hudPillStyle.normal.textColor = new Color(0.95f, 0.88f, 0.70f, 0.95f);
            }
        }

        private void DrawRect(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = Color.white;
        }

        private void DrawOutline(Rect r, float thickness, Color c)
        {
            DrawRect(new Rect(r.x, r.y, r.width, thickness), c);
            DrawRect(new Rect(r.x, r.yMax - thickness, r.width, thickness), c);
            DrawRect(new Rect(r.x, r.y, thickness, r.height), c);
            DrawRect(new Rect(r.xMax - thickness, r.y, thickness, r.height), c);
        }

        private bool IsHovered(Rect r)
        {
            return Event.current != null && r.Contains(Event.current.mousePosition);
        }

        private void DrawHoverFrame(Rect r, bool hovered)
        {
            if (!hovered) return;
            DrawRect(r, new Color(1f, 0.92f, 0.62f, 0.18f));
            DrawOutline(r, 2f, new Color(1f, 0.88f, 0.44f, 0.98f));
        }

        // ------------------------------------------------------------------ OnGUI

        private void OnGUI()
        {
            EnsureStyles();

            if (!_isOpen)
            {
                DrawWorldHudPill();
                return;
            }

            DrawCheatSheetOverlay();
        }

        private void DrawWorldHudPill()
        {
            if (UIScreenStack.CurrentLayer != UILayer.WorldHud) return;
            if (UIScreenRules.FrontMenuActive) return;
            if (Underlord.Gameplay.MinigameDirector.IsActive) return;

            GUIContent content = new GUIContent(HudPillText);
            Vector2 size = _hudPillStyle.CalcSize(content);
            float pillW = Mathf.Min(size.x + 22f, Screen.width - 28f);
            float pillH = 24f;
            float pillX = 14f;
            float pillY = Screen.height - pillH - 12f;

            Rect pillRect = new Rect(pillX, pillY, pillW, pillH);
            DrawRect(pillRect, HudPillBgColor);
            DrawOutline(pillRect, 1f, HudPillBorderColor);
            GUI.Label(pillRect, content, _hudPillStyle);
        }

        private void DrawCheatSheetOverlay()
        {
            // Fullscreen dark scrim
            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), ScrimColor);

            // Card size: 80% screen width, max 1100x720, safely clamped inside viewport
            float pw = Mathf.Min(Mathf.Min(Screen.width * 0.80f, 1100f), Screen.width - 28f);
            float ph = Mathf.Min(Mathf.Min(Screen.height * 0.86f, 720f), Screen.height - 28f);
            float px = (Screen.width - pw) * 0.5f;
            float py = (Screen.height - ph) * 0.5f;

            // Outer gold border + obsidian card surface
            Rect outerRect = new Rect(px - 2f, py - 2f, pw + 4f, ph + 4f);
            Rect cardRect = new Rect(px, py, pw, ph);
            DrawRect(outerRect, GoldBorderColor);
            DrawRect(cardRect, CardBgColor);
            DrawOutline(new Rect(px + 5f, py + 5f, pw - 10f, ph - 10f), 1f, new Color(0.92f, 0.72f, 0.30f, 0.22f));

            // Header bar
            float padX = 22f;
            float headerTop = py + 16f;
            GUI.Label(new Rect(px + padX, headerTop, pw - 180f, 28f), "QUICK CONTROLS & EMPIRE GUIDE", _titleStyle);
            GUI.Label(new Rect(px + padX, headerTop + 26f, pw - 180f, 18f),
                "HEARTLAND UNDERLORD  ·  EVERY STREET ACTION, WORKBENCH & SYNDICATE HOTKEY AT A GLANCE", _subtitleStyle);

            // Hover-highlighted Close button ([F1 / Esc])
            Rect closeRect = new Rect(px + pw - padX - 108f, headerTop + 6f, 108f, 30f);
            bool hoverClose = IsHovered(closeRect);
            DrawRect(closeRect, hoverClose ? new Color(0.28f, 0.22f, 0.12f, 0.98f) : new Color(0.15f, 0.13f, 0.10f, 0.96f));
            DrawOutline(closeRect, 1f, hoverClose ? GoldAccentColor : GoldMutedColor);
            if (GUI.Button(closeRect, "[F1 / Esc]", _closeBtnStyle))
            {
                Close();
                return;
            }
            DrawHoverFrame(closeRect, hoverClose);

            // Header divider
            float dividerY = py + 68f;
            DrawRect(new Rect(px + padX, dividerY, pw - padX * 2f, 1f), GoldMutedColor);

            // Two-column body region
            float footerH = 38f;
            float contentTop = dividerY + 14f;
            float contentH = (py + ph - footerH - 8f) - contentTop;
            float colGap = 18f;
            float colW = (pw - padX * 2f - colGap) * 0.5f;
            float leftX = px + padX;
            float rightX = leftX + colW + colGap;

            DrawControlColumn(
                new Rect(leftX, contentTop, colW, contentH),
                "CORE & STREET CONTROLS",
                CoreStreetControls);

            DrawControlColumn(
                new Rect(rightX, contentTop, colW, contentH),
                "EMPIRE, FRIENDS & TURF WARS",
                EmpireTurfControls);

            // Footer bar
            float footerY = py + ph - footerH;
            DrawRect(new Rect(px + padX, footerY, pw - padX * 2f, 1f), new Color(0.92f, 0.72f, 0.30f, 0.28f));
            GUI.Label(new Rect(px + padX, footerY + 6f, pw * 0.68f, 24f),
                "LOOP: Craft & Mix [K]  →  Hustle & Sell [E]  →  Launder Cash [L]  →  Build Empire [Tab / J / M]", _footerStyle);
            GUI.Label(new Rect(px + pw - padX - 240f, footerY + 6f, 240f, 24f),
                "Press [F1] or [Esc] to close", _footerRightStyle);
        }

        private void DrawControlColumn(Rect colRect, string heading, ControlEntry[] entries)
        {
            DrawRect(colRect, ColumnBgColor);
            DrawOutline(colRect, 1f, new Color(0.92f, 0.72f, 0.30f, 0.24f));

            // Column header strip
            Rect headRect = new Rect(colRect.x, colRect.y, colRect.width, 32f);
            DrawRect(headRect, new Color(0.16f, 0.13f, 0.09f, 0.96f));
            DrawRect(new Rect(headRect.x, headRect.y, 4f, headRect.height), GoldAccentColor);
            GUI.Label(new Rect(headRect.x + 14f, headRect.y, headRect.width - 20f, headRect.height), heading, _sectionHeaderStyle);

            float innerPad = 10f;
            float listTop = headRect.yMax + innerPad;
            float availH = colRect.yMax - listTop - innerPad;
            int count = entries.Length;
            float rowGap = 6f;
            float rowH = Mathf.Clamp((availH - rowGap * (count - 1)) / count, 40f, 64f);
            float badgeW = Mathf.Clamp(colRect.width * 0.27f, 108f, 134f);

            for (int i = 0; i < count; i++)
            {
                ControlEntry item = entries[i];
                float ry = listTop + i * (rowH + rowGap);
                Rect rowRect = new Rect(colRect.x + innerPad, ry, colRect.width - innerPad * 2f, rowH);
                bool hovered = IsHovered(rowRect);

                Color bg = hovered
                    ? RowHoverBgColor
                    : (item.Highlighted ? RowHighlightBgColor : RowBgColor);
                DrawRect(rowRect, bg);

                if (item.Highlighted)
                {
                    DrawRect(new Rect(rowRect.x, rowRect.y, 3f, rowRect.height), GoldAccentColor);
                }
                if (hovered)
                {
                    DrawOutline(rowRect, 1f, new Color(1f, 0.86f, 0.44f, 0.65f));
                }

                // Keycap badge
                float badgePadY = Mathf.Max(6f, (rowH - 28f) * 0.5f);
                Rect badgeRect = new Rect(rowRect.x + 10f, rowRect.y + badgePadY, badgeW, rowH - badgePadY * 2f);
                DrawRect(badgeRect, KeyBadgeBgColor);
                DrawOutline(badgeRect, 1f, item.Highlighted ? GoldAccentColor : KeyBadgeRimColor);
                GUI.Label(badgeRect, "[" + item.KeyLabel + "]", _keyBadgeStyle);

                // Action title + description
                float textX = badgeRect.xMax + 12f;
                float textW = rowRect.xMax - textX - 10f;
                float titleY = rowRect.y + (rowH >= 50f ? 6f : 3f);
                float titleH = 19f;
                GUI.Label(new Rect(textX, titleY, textW, titleH), item.Title, _entryTitleStyle);
                GUI.Label(new Rect(textX, titleY + titleH, textW, rowRect.yMax - (titleY + titleH) - 2f), item.Detail, _entryDetailStyle);
            }
        }
    }
}
