using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Sleep / End-of-Day Summary screen (four-phase UI, Phase 1 — triggered by the Motel Room 14
    /// bed: BedInteractable calls GameManager.Sleep() and then this panel with
    /// GameManager.LastSleepSummary). Runtime-built uGUI through UiKit (no prefab nodes needed —
    /// main adds the component to the HUD_Canvas root next to PauseMenuUI / PhoneTabsUI):
    ///
    ///   SLEEP_Root                 full-screen RectTransform (inactive while closed)
    ///     SLEEP_Dimmer             #000000 α0.55, raycast target ON (blocks the HUD underneath)
    ///     SLEEP_Panel              860 × 720 centred card, ui_round_16 #14110F α0.96 + SLEEP_Outline (ui_outline_16 #3A322C)
    ///       SLEEP_Kicker           "END OF DAY"            15 Bold amber #FFD27A, top-left
    ///       SLEEP_Title            "Day 3 — Sleep Summary" 32 Bold cream #F5F1E6
    ///       SLEEP_Room             "Motel Room 14 · Ashford · 07:00" 19 muted #BEC8D8
    ///       SLEEP_Divider          2 px #3A322C rule
    ///       SLEEP_Line_L1..n / SLEEP_Line_R1..n   body lines from SleepSummaryLayout.Build(summary)
    ///                              (20 pt, 26 px pitch, ≤ 64 chars; 1 column ≤ 20 lines, else 2 columns
    ///                              x = 24 / 440, width 396: Sales / schemes left, money moved / net /
    ///                              respect / heat / tribute / autosave right; Net amber (+red when
    ///                              negative), tribute amber while due (green paid), autosaved green
    ///                              with a ✓ before "Autosaved (autosave)", autosave failure red
    ///                              "Autosave failed — save manually.", muted "Not autosaved")
    ///       SLEEP_Hint             "[Enter] Wake Up"       19 muted, bottom-left
    ///       SLEEP_Wake             amber ui_pill button 220 × 52 bottom-right (raycast ON) with
    ///         SLEEP_Wake_Label     "Wake Up" 22 Bold #0F0D0C on amber — click == Wake Up
    ///
    /// Behaviour:
    ///   - IScreen (UIScreenStack): ScreenId "sleep_summary", Layer Meta (cursor free, timeScale 0,
    ///     map UI_Modal), SortOrder 20; registered in OnEnable / unregistered in OnDisable + OnDestroy.
    ///     While open the component holds Time.timeScale: Show() records whether another owner already
    ///     held the freeze (_inheritedExternalOwner, SaveLoadUI pattern), sets ExternalTimeScaleOwner =
    ///     true and Time.timeScale = 0. Close() / OnDisable / OnDestroy leave the flag + timeScale to the
    ///     inherited owner while it is still open (UIScreenStack.AnyOtherPausingScreen(this)); otherwise
    ///     they restore Time.timeScale = 1 and clear the flag, then UIScreenStack.Sync(this) re-applies a
    ///     stack pause. Legacy keys are read only while UIScreenStack.IsTop(this) and not ClosedThisFrame.
    ///   - Show(summary): null summary -> false (panel stays as it was; nothing opens). Otherwise updates
    ///     the texts, opens the panel, freezes time, UIScreenStack.Sync. Calling Show again with a new
    ///     summary refreshes the texts in place (no duplicate nodes).
    ///   - ShowFor(GameManager): convenience for BedInteractable's duck-typed reflection (UL.Gameplay
    ///     cannot reference UL.UI): shows gm.LastSleepSummary when present (else PrepareSleepSummary()
    ///     preview — autosaved = false). Returns false when no summary / not shown.
    ///   - Close(): hides the panel (IsVisible / IsOpen false), restores timeScale + owner, syncs the
    ///     stack and raises OnClosed once (only when it was open). Enter / KeypadEnter / Space / Esc
    ///     (legacy Input, #if ENABLE_LEGACY_INPUT_MANAGER) and the Wake Up button all call Close().
    ///   - No Core writes; no keys beyond Enter / Space / Esc; does not join WorldTicker.pauseWhileOpen
    ///     (the ticker runs on Time.deltaTime and timeScale 0 freezes it — see the notebook handoff);
    ///     no prefab / serialized fields.
    ///   - Instance: the live component (set in Awake / OnEnable, cleared in OnDisable / OnDestroy).
    ///
    /// UNITY-UNVERIFIED (no Editor here): the rendered layout against the real HUD canvas at 1920×1080
    /// and play-mode timing; the panel logic, the pure layout and the screen-stack transitions are
    /// covered by the temp UI harness + HandsVerifier + real-DLL csc.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Sleep Summary UI")]
    public sealed class SleepSummaryUI : MonoBehaviour, IScreen
    {
        // ------------------------------------------------------------------ constants

        public const string ScreenIdValue = "sleep_summary";
        public const int SortOrderValue = 20;

        public const string RootName = "SLEEP_Root";
        public const string DimmerName = "SLEEP_Dimmer";
        public const string PanelName = "SLEEP_Panel";
        public const string OutlineName = "SLEEP_Outline";
        public const string KickerName = "SLEEP_Kicker";
        public const string TitleName = "SLEEP_Title";
        public const string RoomName = "SLEEP_Room";
        public const string DividerName = "SLEEP_Divider";
        public const string LineNodePrefix = "SLEEP_Line_";
        public const string HintName = "SLEEP_Hint";
        public const string WakeButtonName = "SLEEP_Wake";
        public const string WakeLabelName = "SLEEP_Wake_Label";
        /// <summary>Visible exit pill top-right of the card (same action as Esc / Wake Up): "Close".</summary>
        public const string CloseNodeName = "SLEEP_Close";
        public const string CloseLabelNodeName = "SLEEP_Close_Label";
        public const string OwnCanvasName = "SLEEP_Canvas";

        public const float PanelWidth = SleepSummaryLayout.PanelWidth;     // 860
        public const float PanelHeight = SleepSummaryLayout.PanelHeight;   // 720
        public const float WakeButtonWidth = 220f;
        public const float WakeButtonHeight = 52f;
        public const float WakeButtonMargin = 20f;

        /// <summary>Raised once each time the panel closes (after it was open) — Wake Up / Enter / Space / Esc / Close().</summary>
        public static Action OnClosed;

        // ------------------------------------------------------------------ runtime state

        private RectTransform _root;
        private RectTransform _panel;
        private Text _kicker, _title, _room, _hint, _wakeLabel;
        private Button _wakeButton;
        private Button _closeButton;
        private readonly List<Text> _linePool = new List<Text>();
        private Transform _parentOverride;
        private bool _built;
        private bool _ownsTimeScale;
        private bool _inheritedExternalOwner;

        /// <summary>The live SleepSummaryUI (null when none is enabled / registered).</summary>
        public static SleepSummaryUI Instance { get; private set; }

        /// <summary>True while the summary panel is on screen (IScreen.IsOpen == IsVisible).</summary>
        public bool IsVisible { get; private set; }

        /// <summary>IScreen.IsOpen: same as IsVisible.</summary>
        public bool IsOpen { get { return IsVisible; } }

        /// <summary>The summary currently shown (null before the first Show).</summary>
        public SleepSummary Summary { get; private set; }

        /// <summary>Layout of the last Show (null before the first Show).</summary>
        public SleepLayout Layout { get; private set; }

        /// <summary>Number of body line Texts currently shown (Left + Right of the layout).</summary>
        public int LineCount { get; private set; }

        /// <summary>True while this component is holding Time.timeScale at 0 (cleared on Close / OnDisable / OnDestroy).</summary>
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }

        /// <summary>Runtime-built root (SLEEP_Root; null before the first Show).</summary>
        public RectTransform Root { get { return _root; } }

        /// <summary>Runtime-built 860 × 720 card (SLEEP_Panel; null before the first Show).</summary>
        public RectTransform Panel { get { return _panel; } }

        public Text KickerText { get { return _kicker; } }
        public Text TitleText { get { return _title; } }
        public Text RoomText { get { return _room; } }
        public Text HintText { get { return _hint; } }
        public Text WakeButtonText { get { return _wakeLabel; } }
        public Button WakeButton { get { return _wakeButton; } }

        // ------------------------------------------------------------------ IScreen (UIScreenStack, layer 2 Meta)

        /// <summary>IScreen.ScreenId: "sleep_summary".</summary>
        public string ScreenId { get { return ScreenIdValue; } }
        /// <summary>IScreen.Layer: Meta (2) — cursor free, timeScale 0, map UI_Modal.</summary>
        public UILayer Layer { get { return UILayer.Meta; } }
        /// <summary>IScreen.BlocksWorldInput: the summary owns input while open.</summary>
        public bool BlocksWorldInput { get { return true; } }
        /// <summary>IScreen.PausesTime: the summary freezes the world (timeScale 0 via its own _ownsTimeScale).</summary>
        public bool PausesTime { get { return true; } }
        /// <summary>IScreen.InputMap: UI_Modal (Meta layer).</summary>
        public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
        /// <summary>IScreen.SortOrder: 20.</summary>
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
        /// Shows the Sleep / End-of-Day Summary panel for <paramref name="summary"/>: builds the
        /// runtime panel on first use, fills every text from SleepSummaryLayout.Build(summary), opens
        /// the panel, freezes Time.timeScale (this component becomes the external time-scale owner)
        /// and syncs UIScreenStack. A null summary returns false and changes nothing. Calling Show
        /// again with a new summary refreshes the texts in place.
        /// </summary>
        public bool Show(SleepSummary summary)
        {
            if (summary == null) return false;
            EnsureBuilt();
            if (_root == null || _panel == null) return false;

            Summary = summary;
            ApplyLayout(SleepSummaryLayout.Build(summary));
            IsVisible = true;
            if (!_root.gameObject.activeSelf) { _root.gameObject.SetActive(true); UiTransition.Show(_root.gameObject, _panel); }
            AcquireTimeScale();
            UIScreenStack.Sync(this);
            return true;
        }

        /// <summary>
        /// Convenience for BedInteractable's duck-typed reflection: shows gm.LastSleepSummary (the
        /// summary GameManager.Sleep() just stored); when that is null falls back to
        /// gm.PrepareSleepSummary() (preview only — autosaved = false). False for a null game, no
        /// summary, or no live panel component.
        /// </summary>
        public static bool ShowFor(GameManager gm)
        {
            if (gm == null) return false;
            SleepSummary summary = gm.LastSleepSummary;
            if (summary == null) summary = gm.PrepareSleepSummary();
            if (summary == null) return false;
            SleepSummaryUI ui = Instance;
            if (ui == null)
            {
                SleepSummaryUI[] all;
                try { all = FindObjectsByType<SleepSummaryUI>(FindObjectsInactive.Include); }
                catch (Exception) { all = null; }
                if (all == null) return false;
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null) { ui = all[i]; break; }
                }
            }
            if (ui == null) return false;
            return ui.Show(summary);
        }

        /// <summary>
        /// Wake Up: hides the panel (IsVisible / IsOpen false), restores Time.timeScale = 1 and the
        /// external time-scale owner, syncs UIScreenStack and raises OnClosed once (only when the panel
        /// was open). Idempotent.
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
            UiKit.MakeStretchedImage(_root, DimmerName, null, new Color(0f, 0f, 0f, 0.55f), true);

            _panel = UiKit.RectOf(UiKit.NewUiObject(PanelName, _root));
            UiKit.Place(_panel, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, PanelWidth, PanelHeight);
            Image card = _panel.gameObject.AddComponent<Image>();
            UiKit.Style(card, UiKit.Round16(), UiKit.PanelOpaque);
            UiKit.MakeStretchedImage(_panel, OutlineName, UiKit.Outline16(), UiKit.Line);
            UiKit.EnsureMask(_panel);

            _kicker = UiKit.MakeText(_panel, KickerName, SleepSummaryLayout.Kicker, 15, Token(SleepSummaryLayout.TintAmber, 1f), true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, SleepSummaryLayout.BodyLeft, -18f, 420f, 20f);
            _title = UiKit.MakeText(_panel, TitleName, "", 32, Token(SleepSummaryLayout.TintCream, 1f), true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, SleepSummaryLayout.BodyLeft, -40f, 640f, 40f);
            // Visible exit: "Close" pill top-right of the card (Esc / Enter / Wake Up also close).
            Image closeChip = UiKit.MakeSizedImage(_panel, CloseNodeName, UiKit.Pill(), UiKit.Panel2,
                1f, 1f, 1f, 1f, -24f, -16f, 132f, 44f, true);
            _closeButton = closeChip.gameObject.AddComponent<Button>();
            _closeButton.targetGraphic = closeChip;
            Text closeLabel = UiKit.MakeText(closeChip.transform, CloseLabelNodeName, "Close", 16, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(closeLabel.gameObject), 4f, 2f, 4f, 2f);
            _closeButton.onClick.AddListener(HandleCloseClicked);
            _room = UiKit.MakeText(_panel, RoomName, "", 19, Token(SleepSummaryLayout.TintMuted, 1f), false,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, SleepSummaryLayout.BodyLeft, -82f, SleepSummaryLayout.ColumnWidthSingle, 24f);
            UiKit.MakeSizedImage(_panel, DividerName, null, UiKit.Line, 0f, 1f, 0f, 1f, SleepSummaryLayout.BodyLeft, -110f, SleepSummaryLayout.ColumnWidthSingle, 2f);

            _hint = UiKit.MakeText(_panel, HintName, SleepSummaryFormat.Hint, 19, Token(SleepSummaryLayout.TintMuted, 1f), false,
                TextAnchor.MiddleLeft, 0f, 0f, 0f, 0f, SleepSummaryLayout.BodyLeft, 24f, 420f, 34f);

            Image wakeImg = UiKit.MakeSizedImage(_panel, WakeButtonName, UiKit.Pill(), Token(SleepSummaryLayout.TintAmber, 1f),
                1f, 0f, 1f, 0f, -SleepSummaryLayout.BodyLeft, WakeButtonMargin, WakeButtonWidth, WakeButtonHeight, true);
            _wakeButton = wakeImg.gameObject.AddComponent<Button>();
            _wakeButton.targetGraphic = wakeImg;
            _wakeButton.onClick.AddListener(HandleWakeClicked);
            _wakeLabel = UiKit.MakeText(wakeImg.transform, WakeLabelName, SleepSummaryLayout.WakeLabel, 22, UiKit.Ink, true,
                TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, WakeButtonWidth, WakeButtonHeight);

            _root.gameObject.SetActive(false);
        }

        private void ApplyLayout(SleepLayout layout)
        {
            if (layout == null) return;
            Layout = layout;
            if (_kicker != null) _kicker.text = layout.Kicker ?? SleepSummaryLayout.Kicker;
            if (_title != null) _title.text = layout.Title ?? "";
            if (_room != null) _room.text = layout.Room ?? "";
            if (_hint != null) _hint.text = layout.Hint ?? SleepSummaryFormat.Hint;
            if (_wakeLabel != null) _wakeLabel.text = layout.WakeLabel ?? SleepSummaryLayout.WakeLabel;

            float leftWidth = layout.TwoColumns ? SleepSummaryLayout.ColumnWidth : SleepSummaryLayout.ColumnWidthSingle;
            int used = PlaceColumn(layout.Left, 0, SleepSummaryLayout.BodyLeft, leftWidth, 0);
            used += PlaceColumn(layout.Right, 1, SleepSummaryLayout.ColumnRightX, SleepSummaryLayout.ColumnWidth, used);
            for (int i = used; i < _linePool.Count; i++)
            {
                if (_linePool[i] != null && _linePool[i].gameObject.activeSelf) _linePool[i].gameObject.SetActive(false);
            }
            LineCount = used;
        }

        private int PlaceColumn(List<SleepSummaryLine> lines, int column, float x, float width, int poolStart)
        {
            if (lines == null || lines.Count == 0) return 0;
            int used = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                SleepSummaryLine line = lines[i];
                if (line == null) continue;
                Text t = GetLineText(poolStart + used);
                string nodeName = LineNodePrefix + (column == 0 ? "L" : "R") + (used + 1).ToString(CultureInfo.InvariantCulture);
                if (t.gameObject.name != nodeName) t.gameObject.name = nodeName;
                UiKit.Place(UiKit.RectOf(t.gameObject), 0f, 1f, 0f, 1f, x,
                    -(SleepSummaryLayout.BodyTop + used * SleepSummaryLayout.LinePitch), width, SleepSummaryLayout.LinePitch);
                string text = line.Mark ? SleepSummaryLayout.CheckMark + " " + line.Text : line.Text;
                if (t.text != text) t.text = text;
                t.color = Token(line.Tint, 1f);
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                used++;
            }
            return used;
        }

        private Text GetLineText(int index)
        {
            while (_linePool.Count <= index)
            {
                Text t = UiKit.MakeText(_panel, LineNodePrefix + (index + 1).ToString(CultureInfo.InvariantCulture), "", SleepSummaryLayout.LineFontSize,
                    Token(SleepSummaryLayout.TintCream, 1f), false, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f,
                    SleepSummaryLayout.BodyLeft, -SleepSummaryLayout.BodyTop, SleepSummaryLayout.ColumnWidthSingle, SleepSummaryLayout.LinePitch);
                _linePool.Add(t);
            }
            return _linePool[index];
        }

        private static Color Token(string tint, float alpha)
        {
            Color c;
            switch (tint)
            {
                case SleepSummaryLayout.TintMuted: c = UiKit.Muted; break;
                case SleepSummaryLayout.TintAmber: c = UiKit.Amber; break;
                case SleepSummaryLayout.TintRed: c = UiKit.Red; break;
                case SleepSummaryLayout.TintGreen: c = UiKit.Green; break;
                default: c = UiKit.Cream; break;
            }
            c.a = alpha;
            return c;
        }
    }
}
