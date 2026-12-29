using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 2 — the Busted / Arrested screen (police arrest; there is no HP system in Core, so
    /// the "HP zero" half of the spec is not applicable yet). Triggered by BustedDirector when a
    /// frisk catches contraband or the Core books an arrest (InvestigationStates.UnderArrest).
    /// Runtime-built uGUI through UiKit + IconSprites (zero serialized fields, no prefab nodes —
    /// main adds the component to the HUD_Canvas root next to PauseMenuUI / SleepSummaryUI):
    ///
    ///   BUSTED_Root                full-screen RectTransform (inactive while closed)
    ///     BUSTED_Dimmer            red-tinged #2A0F0C alpha 0.6, raycast target ON
    ///     BUSTED_Panel             820 x 620 centred card, ui_round_16 #14110F alpha 0.96 + BUSTED_Outline (ui_outline_16)
    ///       BUSTED_Icon            56 x 56 IconSprites "jail" (red) / "check" (amber, Released variant)
    ///       BUSTED_Kicker          "BUSTED" (30 Bold red #FF9A8C) / "RELEASED" (amber #FFD27A)
    ///       BUSTED_Title           "Arrested — Heat 62 → 18" / "Arrested — Ashford" / "Released — 07:00" (22 Bold cream)
    ///       BUSTED_Place           "Ashford Precinct · 22:00" / "Motel Room 14 · Ashford · 07:00" (17 muted)
    ///       BUSTED_IconHeat / BUSTED_IconCash   26 x 26 IconSprites "heat" (red) + "dirty_cash" (amber), top-right
    ///       BUSTED_Divider         2 px #3A322C rule
    ///       BUSTED_Line_L1..n      body lines from BustedScreenFormat.Build(info): confiscated stacks,
    ///                              fine, heat, suspicion, time skipped, wake line, case-closed line
    ///                              (20 pt, 26 px pitch, 764 px wide, up to 15 lines; pooled + reused;
    ///                              wake line amber, case-closed line muted, rest cream)
    ///       BUSTED_Hint            "[Enter] Wake Up" (19 muted, bottom-left)
    ///       BUSTED_Wake            amber ui_pill button 220 x 52 bottom-right (raycast ON) + BUSTED_Wake_Label
    ///                              "Wake Up" (22 Bold ink) — click == Wake Up
    ///
    /// Behaviour:
    ///   - IScreen (UIScreenStack): ScreenId "busted", Layer Meta (cursor free, timeScale 0, map
    ///     UI_Modal), SortOrder 25; registered in OnEnable, unregistered in OnDisable / OnDestroy.
    ///     While open the component holds Time.timeScale (ExternalTimeScaleOwner = true, timeScale 0).
    ///     Inherited-owner pattern (SaveLoadUI): if another owner already held the freeze (e.g. opened
    ///     over PauseMenuUI) Close() / OnDisable / OnDestroy leave ExternalTimeScaleOwner + Time.timeScale
    ///     to it (UIScreenStack.AnyOtherPausingScreen(this)); otherwise they clear the flag and restore
    ///     Time.timeScale = 1, then UIScreenStack.Sync(this) re-applies a stack pause. Legacy keys are
    ///     read only while UIScreenStack.IsTop(this) and not UIScreenStack.ClosedThisFrame.
    ///   - Show(BustedInfo info): null -> false (nothing opens / changes). Otherwise fills the texts
    ///     (kicker + outline + icon colour by variant, title, place, body lines), opens the panel,
    ///     freezes time and syncs the stack. Calling Show again with another info refreshes in place.
    ///   - static ShowInfo(BustedInfo info): the duck-typed entry BustedDirector calls (UL.Gameplay
    ///     cannot reference UL.UI): uses Instance (else any BustedUI in the scene).
    ///   - static ShowFor(GameManager gm, FriskResult result): builds BustedScreenFormat.FromGame(gm,
    ///     result, null) (no pre-bust snapshot: totals-only confiscation line) and shows it.
    ///   - Close(): hides the panel, restores timeScale + owner, syncs the stack and raises OnClosed
    ///     once (only when it was open). Enter / KeypadEnter / Space / Esc (legacy Input) and the
    ///     Wake Up button all call Close(). Closing does NOT touch the jail sentence or the clock:
    ///     Core jail is time-based (tick < jailUntilTick) and there is no release API — the world
    ///     ticker resumes on close.
    ///   - No Core writes; no new serialized fields.
    ///
    /// UNITY-UNVERIFIED (no Editor here): rendered layout at 1920x1080, real icon sprite look,
    /// pointer hit-testing, play-mode timing; logic is covered by the temp UI harness,
    /// HandsVerifier and real-DLL csc.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Busted UI")]
    public sealed class BustedUI : MonoBehaviour, IScreen
    {
        // ------------------------------------------------------------------ constants

        public const string ScreenIdValue = "busted";
        public const int SortOrderValue = 25;

        public const string RootName = "BUSTED_Root";
        public const string DimmerName = "BUSTED_Dimmer";
        public const string PanelName = "BUSTED_Panel";
        public const string OutlineName = "BUSTED_Outline";
        public const string IconName = "BUSTED_Icon";
        public const string IconHeatName = "BUSTED_IconHeat";
        public const string IconCashName = "BUSTED_IconCash";
        public const string KickerName = "BUSTED_Kicker";
        public const string TitleName = "BUSTED_Title";
        public const string PlaceName = "BUSTED_Place";
        public const string DividerName = "BUSTED_Divider";
        public const string LineNodePrefix = "BUSTED_Line_";
        public const string HintName = "BUSTED_Hint";
        public const string WakeButtonName = "BUSTED_Wake";
        public const string WakeLabelName = "BUSTED_Wake_Label";
        /// <summary>Visible exit pill top-right of the card (same action as Esc / Wake Up): "Close".</summary>
        public const string CloseNodeName = "BUSTED_Close";
        public const string CloseLabelNodeName = "BUSTED_Close_Label";
        public const string OwnCanvasName = "BUSTED_Canvas";

        public const float PanelWidth = 820f;
        public const float PanelHeight = 620f;
        public const float BodyTop = 128f;
        public const float BodyLeft = 28f;
        public const float LinePitch = 26f;
        public const int LineFontSize = 20;
        public const int MaxBodyLines = 15;
        public const float WakeButtonWidth = 220f;
        public const float WakeButtonHeight = 52f;
        public const float WakeButtonMargin = 22f;
        public const string OverflowPrefix = "\u2026 +";
        public const string OverflowSuffix = " more";

        /// <summary>Raised once each time the panel closes (after it was open) — Wake Up / Enter / Space / Esc / Close().</summary>
        public static Action OnClosed;

        // ------------------------------------------------------------------ runtime state

        private RectTransform _root;
        private RectTransform _panel;
        private Image _outline, _icon, _iconHeat, _iconCash;
        private Text _kicker, _title, _place, _hint, _wakeLabel;
        private Button _wakeButton;
        private Button _closeButton;
        private readonly List<Text> _linePool = new List<Text>();
        private Transform _parentOverride;
        private bool _built;
        private bool _ownsTimeScale;
        private bool _inheritedExternalOwner;

        /// <summary>The live BustedUI (null when none is enabled).</summary>
        public static BustedUI Instance { get; private set; }

        /// <summary>True while the busted panel is on screen (IScreen.IsOpen == IsVisible).</summary>
        public bool IsVisible { get; private set; }

        /// <summary>IScreen.IsOpen: same as IsVisible.</summary>
        public bool IsOpen { get { return IsVisible; } }

        /// <summary>The bust view-model currently shown (null before the first Show).</summary>
        public BustedInfo Info { get; private set; }

        /// <summary>Number of body line Texts currently shown.</summary>
        public int LineCount { get; private set; }

        /// <summary>True while this component holds Time.timeScale at 0 (cleared on Close / OnDisable / OnDestroy).</summary>
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }

        public RectTransform Root { get { return _root; } }
        public RectTransform Panel { get { return _panel; } }
        public Image IconImage { get { return _icon; } }
        public Image OutlineImage { get { return _outline; } }
        public Text KickerText { get { return _kicker; } }
        public Text TitleText { get { return _title; } }
        public Text PlaceText { get { return _place; } }
        public Text HintText { get { return _hint; } }
        public Text WakeButtonText { get { return _wakeLabel; } }
        public Button WakeButton { get { return _wakeButton; } }

        // ------------------------------------------------------------------ IScreen (UIScreenStack, layer 2 Meta)

        public string ScreenId { get { return ScreenIdValue; } }
        public UILayer Layer { get { return UILayer.Meta; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return true; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
        public int SortOrder { get { return SortOrderValue; } }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            Instance = this;
            UIScreenStack.Register(this);
        }

        private void OnDisable()
        {
            IsVisible = false;
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            if (_root != null) { UiTransition.Hide(_root.gameObject); if (_root.gameObject.activeSelf) _root.gameObject.SetActive(false); }
            if (ReferenceEquals(Instance, this)) Instance = null;
        }

        private void OnDestroy()
        {
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            if (ReferenceEquals(Instance, this)) Instance = null;
            if (_root != null)
            {
                if (Application.isPlaying) Destroy(_root.gameObject);
                else DestroyImmediate(_root.gameObject);
                _root = null;
                _panel = null;
            }
            UIScreenStack.Apply(false);
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!IsVisible) return;
            if (!UIScreenStack.IsTop(this) || UIScreenStack.ClosedThisFrame) return;   // Ada audit: keys belong to the top screen only
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }
#endif
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Shows the Busted / Arrested panel for <paramref name="info"/>: builds the runtime panel on
        /// first use, fills every text from BustedScreenFormat, opens the panel, freezes Time.timeScale
        /// (external owner) and syncs UIScreenStack. Null info returns false and changes nothing.
        /// Calling Show again with another info refreshes the texts in place.
        /// </summary>
        public bool Show(BustedInfo info)
        {
            if (info == null) return false;
            EnsureBuilt();
            if (_root == null || _panel == null) return false;

            bool wasVisible = IsVisible;
            Info = info;
            Apply(info);
            IsVisible = true;
            if (!_root.gameObject.activeSelf) { _root.gameObject.SetActive(true); UiTransition.Show(_root.gameObject, _panel); }
            AcquireTimeScale();
            UIScreenStack.Sync(this);
            // Camera feel: a subtle knock when the Busted screen OPENS (not on a same-screen refresh).
            // PlayerController plays it on unscaled time, so it still runs while this screen holds
            // Time.timeScale at 0; it is skipped when AccessibilityState.CameraBob is off.
            if (!wasVisible) TriggerBustedImpulse();
            return true;
        }

        /// <summary>Busted knock (view only): CameraFeel.BustedImpulse* (0.12 m, 18 Hz, 0.35 s vertical decaying sine) on the scene's PlayerController, if any.</summary>
        private static void TriggerBustedImpulse()
        {
            try
            {
                PlayerController controller = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
                if (controller != null)
                {
                    controller.AddCameraImpulse(CameraFeel.BustedImpulseAmplitude, CameraFeel.BustedImpulseFrequencyHz, CameraFeel.BustedImpulseDuration);
                }
            }
            catch (Exception)
            {
                // camera feel is cosmetic: never let it break opening the Busted screen
            }
        }

        /// <summary>
        /// Static entry for BustedDirector (duck-typed reflection: UL.Gameplay cannot reference
        /// UL.UI): shows <paramref name="info"/> on Instance (else the first BustedUI in the scene).
        /// False for null info or when no BustedUI component exists.
        /// </summary>
        public static bool ShowInfo(BustedInfo info)
        {
            if (info == null) return false;
            BustedUI ui = Instance;
            if (ui == null)
            {
                BustedUI[] all;
                try { all = FindObjectsByType<BustedUI>(FindObjectsInactive.Include); }
                catch (Exception) { all = null; }
                if (all != null)
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i] != null) { ui = all[i]; break; }
                    }
                }
            }
            if (ui == null) return false;
            return ui.Show(info);
        }

        /// <summary>
        /// Convenience: builds the view-model from the real game (BustedScreenFormat.FromGame(gm,
        /// result, null, false) — no pre-bust snapshot, so the confiscation line is the totals line)
        /// and shows it. Null game -> false.
        /// </summary>
        public static bool ShowFor(GameManager gm, FriskResult result)
        {
            if (gm == null) return false;
            return ShowInfo(BustedScreenFormat.FromGame(gm, result, null, false));
        }

        /// <summary>
        /// Wake Up: hides the panel (IsVisible / IsOpen false), restores Time.timeScale = 1 and the
        /// external time-scale owner, syncs UIScreenStack and raises OnClosed once (only when the
        /// panel was open). Does not touch the jail sentence or the clock. Idempotent.
        /// </summary>
        public void Close()
        {
            bool wasOpen = IsVisible;
            IsVisible = false;
            if (_root != null) { UiTransition.Hide(_root.gameObject); if (_root.gameObject.activeSelf) _root.gameObject.SetActive(false); }
            ReleaseTimeScale();
            UIScreenStack.Sync(this);
            if (wasOpen)
            {
                Action handler = OnClosed;
                if (handler != null) handler();
            }
        }

        /// <summary>Programmatic parent override (tests / custom canvas); null = this transform. Call before the first Show.</summary>
        public void Configure(Transform parent)
        {
            if (parent != null && !ReferenceEquals(parent, transform)) _parentOverride = parent;
        }

        // ------------------------------------------------------------------ internals / timeScale ownership

        private void AcquireTimeScale()
        {
            if (_ownsTimeScale) return;
            // Ada audit (inherited-owner pattern, same as SaveLoadUI / PauseMenuUI): remember whether another
            // owner (PauseMenuUI, SettingsUI, SaveLoadUI, ...) already held the freeze before we take it.
            _inheritedExternalOwner = UIScreenStack.ExternalTimeScaleOwner;
            _ownsTimeScale = true;
            UIScreenStack.ExternalTimeScaleOwner = true;   // this component holds Time.timeScale (the stack must not fight it)
            Time.timeScale = 0f;
        }

        private void ReleaseTimeScale()
        {
            if (!_ownsTimeScale) return;
            _ownsTimeScale = false;
            bool inherited = _inheritedExternalOwner;
            _inheritedExternalOwner = false;
            if (inherited && UIScreenStack.ExternalTimeScaleOwner && UIScreenStack.AnyOtherPausingScreen(this))
            {
                // The owner this hold was inherited from (PauseMenuUI / SettingsUI / SaveLoadUI / ...) is still
                // open: leave ExternalTimeScaleOwner + Time.timeScale to it (it restores 1 when it closes).
                // A stack-driven pause (no external owner) is not "inherited" here: it falls through, and
                // Close()'s UIScreenStack.Sync(this) re-applies 0 from the stack.
                return;
            }
            // Own hold, or the inherited owner already closed first: clear the flag and hand timeScale back
            // (Close's Sync(this) re-applies 0 when another pausing screen is still open).
            UIScreenStack.ExternalTimeScaleOwner = false;
            Time.timeScale = 1f;
        }

        private void HandleWakeClicked()
        {
            Close();
        }

        private void HandleCloseClicked()
        {
            Close();
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Transform parent = _parentOverride != null ? _parentOverride : transform;
            if (parent.GetComponentInParent<Canvas>() == null)
            {
                // No Canvas ancestor: own ScreenSpaceOverlay canvas (sort 100, 1920×1080, match 0.5) like the HUD_Canvas.
                GameObject canvasGo = new GameObject(OwnCanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvasGo.transform.SetParent(parent, false);
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                parent = canvasGo.transform;
            }

            _root = UiKit.RectOf(UiKit.NewUiObject(RootName, parent));
            UiKit.Stretch(_root);
            // red-tinged dimmer behind the card; blocks clicks to the HUD
            UiKit.MakeStretchedImage(_root, DimmerName, null, new Color(0x2A / 255f, 0x0F / 255f, 0x0C / 255f, 0.6f), true);

            _panel = UiKit.RectOf(UiKit.NewUiObject(PanelName, _root));
            UiKit.Place(_panel, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, PanelWidth, PanelHeight);
            Image card = _panel.gameObject.AddComponent<Image>();
            UiKit.Style(card, UiKit.Round16(), UiKit.PanelOpaque);
            _outline = UiKit.MakeStretchedImage(_panel, OutlineName, UiKit.Outline16(), UiKit.Red);
            UiKit.EnsureMask(_panel);

            // header icon + kicker + title + place
            _icon = UiKit.MakeSizedImage(_panel, IconName, null, UiKit.Red, 0f, 1f, 0f, 1f, BodyLeft, -24f, 56f, 56f);
            IconSprites.Apply(_icon, "jail", UiKit.Red, 56f);
            _kicker = UiKit.MakeText(_panel, KickerName, BustedScreenFormat.KickerBusted, 30, UiKit.Red, true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 100f, -22f, 460f, 36f);
            _title = UiKit.MakeText(_panel, TitleName, "", 22, UiKit.Cream, true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 100f, -56f, 540f, 30f);
            _place = UiKit.MakeText(_panel, PlaceName, "", 17, UiKit.Muted, false,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 100f, -86f, 540f, 24f);
            _iconHeat = UiKit.MakeSizedImage(_panel, IconHeatName, null, UiKit.Red, 1f, 1f, 1f, 1f, -214f, -28f, 26f, 26f);
            IconSprites.Apply(_iconHeat, "heat", UiKit.Red, 26f);
            _iconCash = UiKit.MakeSizedImage(_panel, IconCashName, null, UiKit.Amber, 1f, 1f, 1f, 1f, -180f, -28f, 26f, 26f);
            IconSprites.Apply(_iconCash, "dirty_cash", UiKit.Amber, 26f);
            // Visible exit: "Close" pill top-right of the card (Esc / Enter / Wake Up also close).
            Image closeChip = UiKit.MakeSizedImage(_panel, CloseNodeName, UiKit.Pill(), UiKit.Panel2,
                1f, 1f, 1f, 1f, -24f, -16f, 132f, 44f, true);
            _closeButton = closeChip.gameObject.AddComponent<Button>();
            _closeButton.targetGraphic = closeChip;
            Text closeLabel = UiKit.MakeText(closeChip.transform, CloseLabelNodeName, "Close", 16, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(closeLabel.gameObject), 4f, 2f, 4f, 2f);
            _closeButton.onClick.AddListener(HandleCloseClicked);
            UiKit.MakeSizedImage(_panel, DividerName, null, UiKit.Line, 0f, 1f, 0f, 1f, BodyLeft, -116f, PanelWidth - 2f * BodyLeft, 2f);

            _hint = UiKit.MakeText(_panel, HintName, BustedScreenFormat.Hint, 19, UiKit.Muted, false,
                TextAnchor.MiddleLeft, 0f, 0f, 0f, 0f, BodyLeft, 24f, 420f, 34f);

            Image wakeImg = UiKit.MakeSizedImage(_panel, WakeButtonName, UiKit.Pill(), UiKit.Amber,
                1f, 0f, 1f, 0f, -BodyLeft, WakeButtonMargin, WakeButtonWidth, WakeButtonHeight, true);
            _wakeButton = wakeImg.gameObject.AddComponent<Button>();
            _wakeButton.targetGraphic = wakeImg;
            _wakeButton.onClick.AddListener(HandleWakeClicked);
            _wakeLabel = UiKit.MakeText(wakeImg.transform, WakeLabelName, BustedScreenFormat.WakeButtonLabel, 22, UiKit.Ink, true,
                TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, WakeButtonWidth, WakeButtonHeight);

            _root.gameObject.SetActive(false);
        }

        private void Apply(BustedInfo info)
        {
            if (info == null) return;
            bool released = info.Released;
            Color accent = released ? UiKit.Amber : UiKit.Red;
            if (_kicker != null)
            {
                string k = BustedScreenFormat.Kicker(info);
                if (_kicker.text != k) _kicker.text = k;
                _kicker.color = accent;
            }
            if (_outline != null) _outline.color = accent;
            if (_icon != null) IconSprites.Apply(_icon, released ? "check" : "jail", accent, 56f);
            if (_title != null) _title.text = BustedScreenFormat.TitleLine(info);
            if (_place != null) _place.text = BustedScreenFormat.PlaceLine(info);
            if (_hint != null) _hint.text = BustedScreenFormat.Hint;
            if (_wakeLabel != null) _wakeLabel.text = BustedScreenFormat.WakeButtonLabel;

            List<string> lines = BustedScreenFormat.Build(info);
            string wakeLine = BustedScreenFormat.WakeLine(info);
            string stateLine = BustedScreenFormat.StateCopy;
            int total = lines != null ? lines.Count : 0;
            int shown = total > MaxBodyLines ? MaxBodyLines - 1 : total;
            for (int i = 0; i < shown; i++)
            {
                Text t = GetLineText(i);
                string text = lines[i] ?? "";
                if (t.text != text) t.text = text;
                Color c = UiKit.Cream;
                if (text == stateLine) c = UiKit.Muted;
                else if (text == wakeLine) c = UiKit.Amber;
                t.color = c;
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            }
            if (total > MaxBodyLines)
            {
                Text overflow = GetLineText(shown);
                overflow.text = OverflowPrefix + (total - shown).ToString(CultureInfo.InvariantCulture) + OverflowSuffix;
                overflow.color = UiKit.Muted;
                if (!overflow.gameObject.activeSelf) overflow.gameObject.SetActive(true);
                shown++;
            }
            for (int i = shown; i < _linePool.Count; i++)
            {
                if (_linePool[i] != null && _linePool[i].gameObject.activeSelf) _linePool[i].gameObject.SetActive(false);
            }
            LineCount = shown;
        }

        private Text GetLineText(int index)
        {
            while (_linePool.Count <= index)
            {
                Text t = UiKit.MakeText(_panel, LineNodePrefix + (index + 1).ToString(CultureInfo.InvariantCulture), "", LineFontSize,
                    UiKit.Cream, false, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f,
                    BodyLeft, -(BodyTop + index * LinePitch), PanelWidth - 2f * BodyLeft, LinePitch);
                _linePool.Add(t);
            }
            return _linePool[index];
        }
    }
}
