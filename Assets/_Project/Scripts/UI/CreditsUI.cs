using System;
using Underlord.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 4 UI — Credits screen. Self-building runtime uGUI panel in the SettingsUI / SaveLoadUI style
    /// (UiKit tokens + sprites, no prefab nodes required): put the component on the always-active HUD
    /// canvas and call Open() (or CreditsUI.OpenIfAvailable()). Copy comes from the pure CreditsFormat
    /// (Scripts/Gameplay/Economy/CreditsFormat.cs, mirrors CREDITS.md).
    ///
    /// Panel (built once in code by BuildRuntimePanel, shown on Open) — CREDITS_Panel, dimmer + 900x680
    /// card (CREDITS_Frame, ui_round_8/16 + CREDITS_Outline):
    ///   CREDITS_Title "CREDITS" (amber), CREDITS_Page "1–16 / 55" (muted, top-right),
    ///   CREDITS_Divider, 16 line slots CREDITS_Line_1..16 (heading lines amber bold 17, body lines
    ///   cream 15), CREDITS_ScrollUp / CREDITS_ScrollDown pills, CREDITS_ScrollHint "[W/S] scroll · [PgUp/PgDn] page",
    ///   CREDITS_Hint "[Esc/Enter] close".
    ///
    /// Keys while open (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER): W / Up scroll one line up,
    /// S / Down one line down, PageUp / PageDown a full window, Esc / Enter / KeypadEnter / Space close.
    /// Mouse: the Up / Down pills scroll by CreditsUI.ScrollStep (3) lines.
    ///
    /// Screen contract: IScreen — ScreenId "credits", Layer Meta (cursor free, UI_Modal, timeScale 0),
    /// SortOrder 30. Registered with UIScreenStack in OnEnable/Open, unregistered OnDisable/OnDestroy.
    /// Time.timeScale is held through _ownsTimeScale + UIScreenStack.ExternalTimeScaleOwner (the
    /// SaveLoadUI contract: an inherited owner is left holding on Close). Open()/Close() call
    /// UIScreenStack.Sync(this); Close() raises OnClosed once per open.
    ///
    /// No Core state is read or written (credits are static copy); the page is repainted only on scroll.
    /// UIScreenRules.Classify has no case for CreditsUI yet — add
    /// `case "creditsui": layer = UILayer.Meta; screenId = "credits"; return true;` (Rocco / UI-stack
    /// owner; handoff in docs/notebooks/lux.md).
    /// </summary>
    public sealed class CreditsUI : MonoBehaviour, IScreen
    {
        public const string RuntimePanelName = "CREDITS_Panel";
        /// <summary>Visible exit pill top-right of the card (same action as Esc / Enter): "Close".</summary>
        public const string CloseNodeName = "CREDITS_Close";
        public const string CloseLabelNodeName = "CREDITS_Close_Label";
        public const string FrameName = "CREDITS_Frame";
        public const string CreditsScreenId = "credits";
        public const int SortOrderValue = 30;
        public const int VisibleLines = 16;
        public const int ScrollStep = 3;

        [Header("Behaviour")]
        [Tooltip("When no panel exists, build CREDITS_Panel in code on Open().")]
        [SerializeField] private bool buildRuntimePanelWhenMissing = true;
        [Tooltip("Set Time.timeScale = 0 while open (restored on close / disable / destroy unless an underlying owner still holds it).")]
        [SerializeField] private bool freezeTimeWhileOpen = true;

        /// <summary>Live instance (set in Awake / OnEnable / Open, cleared in OnDisable / OnDestroy).</summary>
        public static CreditsUI Instance { get; private set; }

        /// <summary>Raised at the end of Close() when the credits were open.</summary>
        public static Action OnClosed;

        // ---- state ----
        private int _scrollIndex;
        private CreditsLine[] _lines = new CreditsLine[0];
        private bool _ownsTimeScale;
        private bool _inheritedExternalOwner;
        private bool _runtimeBuilt;
        private bool _buttonsBound;

        // ---- built widgets ----
        private GameObject _panelRoot;
        private Image _frameImage;
        private Text _titleText;
        private Text _pageText;
        private Text[] _lineTexts;
        private Button _upButton;
        private Button _downButton;
        private Button _closeButton;
        private Text _upLabel;
        private Text _downLabel;
        private Text _scrollHintText;
        private Text _hintText;
        private UnityAction _upAction;
        private UnityAction _downAction;
        private UnityAction _closeAction;

        // ------------------------------------------------------------------ read-outs

        /// <summary>True while the credits card is showing.</summary>
        public bool IsVisible { get; private set; }

        /// <summary>IScreen.IsOpen read-out: same as IsVisible.</summary>
        public bool IsOpen { get { return IsVisible; } }

        /// <summary>Index of the first visible line (0-based, clamped 0..MaxScroll).</summary>
        public int ScrollIndex { get { return _scrollIndex; } }

        /// <summary>Highest valid ScrollIndex (0 when all lines fit).</summary>
        public int MaxScroll { get { return CreditsFormat.MaxScroll(VisibleLines, LineCount); } }

        /// <summary>Number of flat display lines (headings + body).</summary>
        public int LineCount { get { return _lines != null ? _lines.Length : 0; } }

        /// <summary>The flat display lines currently laid out (CreditsFormat.BuildLines).</summary>
        public CreditsLine[] Lines { get { return _lines ?? new CreditsLine[0]; } }

        /// <summary>True while this component holds Time.timeScale at 0.</summary>
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }

        /// <summary>True when the runtime panel was built in code.</summary>
        public bool UsesRuntimePanel { get { return _runtimeBuilt; } }

        /// <summary>CREDITS_Panel root (null before the first Open).</summary>
        public GameObject PanelRoot { get { return _panelRoot; } }

        public string TitleText { get { return _titleText != null ? _titleText.text : ""; } }
        public string PageText { get { return _pageText != null ? _pageText.text : ""; } }
        public string HintText { get { return _hintText != null ? _hintText.text : ""; } }

        /// <summary>Texts of the 16 visible line slots (empty string for unused slots).</summary>
        public int VisibleTextCount { get { return VisibleLines; } }

        // ------------------------------------------------------------------ IScreen (UIScreenStack, layer 2 Meta)

        public string ScreenId { get { return CreditsScreenId; } }
        public UILayer Layer { get { return UILayer.Meta; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return true; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
        /// <summary>Sort order 30 — above the other Meta screens (War Room 0, Staff Clipboard 15).</summary>
        public int SortOrder { get { return SortOrderValue; } }

        // ------------------------------------------------------------------ static opener

        /// <summary>Opens the credits on the live instance; returns the UI or null when no CreditsUI exists.</summary>
        public static CreditsUI OpenIfAvailable()
        {
            CreditsUI ui = Instance;
            if (ui == null) return null;
            return ui.Open() ? ui : null;
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            Instance = this;
            BindButtons();
            UIScreenStack.Register(this);
            if (!IsVisible) UiTransition.Deactivate(_panelRoot);
        }

        private void OnDisable()
        {
            UnbindButtons();
            IsVisible = false;
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            UiTransition.Deactivate(_panelRoot);
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            UIScreenStack.Apply(false);
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!IsVisible) return;
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) { Close(); return; }
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { Scroll(-1); return; }
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { Scroll(1); return; }
            if (Input.GetKeyDown(KeyCode.PageUp)) { Scroll(-VisibleLines); return; }
            if (Input.GetKeyDown(KeyCode.PageDown)) { Scroll(VisibleLines); return; }
#endif
        }

        // ------------------------------------------------------------------ open / close / scroll

        /// <summary>
        /// Opens the credits: builds the runtime panel if needed, lays out the lines at the top, freezes
        /// time (owned) and shows the card. Returns false only when no panel could be built.
        /// </summary>
        public bool Open()
        {
            if (Instance == null) Instance = this;
            UIScreenStack.Register(this);
            EnsureUi();
            if (_panelRoot == null) return false;
            _lines = CreditsFormat.BuildLines();
            _scrollIndex = 0;
            IsVisible = true;
            AcquireTimeScale();
            UiTransition.Activate(_panelRoot);
            ApplyWidgets();
            UIScreenStack.Sync(this);
            return true;
        }

        /// <summary>Hides the card, releases the timeScale hold (unless inherited), syncs the stack and raises OnClosed once.</summary>
        public void Close()
        {
            bool wasOpen = IsVisible;
            IsVisible = false;
            ReleaseTimeScale();
            if (_panelRoot != null) UiTransition.Deactivate(_panelRoot);
            if (!wasOpen) return;
            UIScreenStack.Sync(this);
            Action closed = OnClosed;
            if (closed != null) closed();
        }

        /// <summary>Scrolls the first visible line by delta (clamped 0..MaxScroll) and repaints; no-op while hidden.</summary>
        public void Scroll(int delta)
        {
            if (!IsVisible || delta == 0) return;
            int next = CreditsFormat.ClampScroll(_scrollIndex + delta, VisibleLines, LineCount);
            if (next == _scrollIndex) return;
            _scrollIndex = next;
            ApplyWidgets();
        }

        public void ScrollToTop()
        {
            if (!IsVisible) return;
            if (_scrollIndex == 0) return;
            _scrollIndex = 0;
            ApplyWidgets();
        }

        public void ScrollToBottom()
        {
            if (!IsVisible) return;
            int max = MaxScroll;
            if (_scrollIndex == max) return;
            _scrollIndex = max;
            ApplyWidgets();
        }

        // ------------------------------------------------------------------ timeScale ownership (SaveLoadUI contract)

        private void AcquireTimeScale()
        {
            if (!freezeTimeWhileOpen || _ownsTimeScale) return;
            _inheritedExternalOwner = UIScreenStack.ExternalTimeScaleOwner;
            _ownsTimeScale = true;
            UIScreenStack.ExternalTimeScaleOwner = true;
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
                // The owner this hold was inherited from (PauseMenuUI / SaveLoadUI / another Meta/System
                // screen) is still open: leave the shared flag + Time.timeScale to it (it restores 1 itself).
                return;
            }
            // Own hold, or the inherited owner already closed first (its release cleared the flag or left it
            // to a stack-driven pause): clear the flag and hand timeScale back to 1; a Sync(this) that follows
            // lets UIScreenStack.Apply re-assert 0 if another stack-driven pausing screen is still open.
            UIScreenStack.ExternalTimeScaleOwner = false;
            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------ runtime panel

        private void EnsureUi()
        {
            if (_panelRoot != null)
            {
                BindButtons();
                return;
            }
            if (!buildRuntimePanelWhenMissing) return;
            if (!_runtimeBuilt) BuildRuntimePanel(transform);
        }

        /// <summary>Builds CREDITS_Panel in code under this transform (idempotent).</summary>
        public void BuildRuntimePanel()
        {
            BuildRuntimePanel(transform);
        }

        /// <summary>
        /// Builds CREDITS_Panel (dimmer + 900x680 card) under `parent` in code: CREDITS_Title, CREDITS_Page,
        /// CREDITS_Divider, CREDITS_Line_1..16, CREDITS_ScrollUp / CREDITS_ScrollDown (+ _Label),
        /// CREDITS_ScrollHint, CREDITS_Hint. Idempotent.
        /// </summary>
        public void BuildRuntimePanel(Transform parent)
        {
            if (_runtimeBuilt && _panelRoot != null) return;
            Transform root = parent != null ? parent : transform;

            GameObject panel = UiKit.NewUiObject(RuntimePanelName, root);
            _panelRoot = panel;
            UiKit.Stretch(UiKit.RectOf(panel));

            // Full-screen dimmer: raycast target, blocks clicks to the HUD / world underneath.
            UiKit.MakeStretchedImage(panel.transform, "CREDITS_Dimmer", null, UiKit.Dim, true);

            // Card 900 x 680 centered + ui_outline_16 frame outline.
            _frameImage = UiKit.MakeSizedImage(panel.transform, FrameName, UiKit.Round16(), UiKit.PanelOpaque,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 900f, 680f, true);
            UiKit.EnsureMask(_frameImage);
            Transform frame = _frameImage.transform;
            UiKit.MakeSizedImage(frame, "CREDITS_Outline", UiKit.Outline16(), UiKit.Line,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 900f, 680f, false);

            // Header.
            _titleText = MakeTopLeftText(frame, "CREDITS_Title", CreditsFormat.Title, 30, UiKit.Amber, true, TextAnchor.MiddleLeft,
                32f, -18f, 480f, 40f);
            _pageText = UiKit.MakeText(frame, "CREDITS_Page", "", 13, UiKit.Muted, false, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -176f, -28f, 240f, 22f);
            // Visible exit: "Close" pill top-right of the card (Esc / Enter also close).
            Image closeChip = UiKit.MakeSizedImage(frame, CloseNodeName, UiKit.Pill(), UiKit.Panel2,
                1f, 1f, 1f, 1f, -24f, -16f, 132f, 44f, true);
            _closeButton = closeChip.gameObject.AddComponent<Button>();
            _closeButton.targetGraphic = closeChip;
            Text closeLabel = UiKit.MakeText(closeChip.transform, CloseLabelNodeName, "Close", 16, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(closeLabel.gameObject), 4f, 2f, 4f, 2f);
            UiKit.MakeSizedImage(frame, "CREDITS_Divider", null, UiKit.Line, 0f, 1f, 0f, 1f, 32f, -66f, 836f, 2f, false);

            // Line slots: 16 rows, 31 px apart (y -78 .. -543).
            _lineTexts = new Text[VisibleLines];
            for (int i = 0; i < VisibleLines; i++)
            {
                _lineTexts[i] = MakeTopLeftText(frame, "CREDITS_Line_" + (i + 1), "", 15, UiKit.Cream, false, TextAnchor.MiddleLeft,
                    32f, -78f - i * 31f, 836f, 27f);
            }

            // Scroll buttons + caption.
            Image upImg = MakeTopLeftImage(frame, "CREDITS_ScrollUp", UiKit.Pill(), UiKit.Panel2, 32f, -606f, 92f, 28f, true);
            _upButton = upImg.gameObject.AddComponent<Button>();
            _upLabel = UiKit.MakeText(upImg.transform, "CREDITS_ScrollUp_Label", "Up", 14, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(_upLabel.gameObject), 4f, 2f, 4f, 2f);

            Image downImg = MakeTopLeftImage(frame, "CREDITS_ScrollDown", UiKit.Pill(), UiKit.Panel2, 132f, -606f, 92f, 28f, true);
            _downButton = downImg.gameObject.AddComponent<Button>();
            _downLabel = UiKit.MakeText(downImg.transform, "CREDITS_ScrollDown_Label", "Down", 14, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(_downLabel.gameObject), 4f, 2f, 4f, 2f);

            _scrollHintText = MakeTopLeftText(frame, "CREDITS_ScrollHint", "[W/S] scroll · [PgUp/PgDn] page", 17, UiKit.Muted, false, TextAnchor.MiddleLeft,
                236f, -606f, 380f, 28f);
            _hintText = UiKit.MakeText(frame, "CREDITS_Hint", CreditsFormat.Hint, 17, UiKit.Muted, false, TextAnchor.MiddleCenter,
                0.5f, 0f, 0.5f, 0f, 0f, 14f, 836f, 26f);

            _runtimeBuilt = true;
            _buttonsBound = false;
            BindButtons();
            UiTransition.Deactivate(_panelRoot);
        }

        private static Image MakeTopLeftImage(Transform parent, string name, Sprite sprite, Color color, float x, float y, float w, float h, bool raycast)
        {
            return UiKit.MakeSizedImage(parent, name, sprite, color, 0f, 1f, 0f, 1f, x, y, w, h, raycast);
        }

        private static Text MakeTopLeftText(Transform parent, string name, string content, int fontSize, Color color, bool bold, TextAnchor alignment,
            float x, float y, float w, float h)
        {
            return UiKit.MakeText(parent, name, content, fontSize, color, bold, alignment, 0f, 1f, 0f, 1f, x, y, w, h);
        }

        // ------------------------------------------------------------------ paint

        private void ApplyWidgets()
        {
            if (_panelRoot == null) return;
            SetText(_titleText, CreditsFormat.Title);
            SetText(_hintText, CreditsFormat.Hint);
            int total = LineCount;
            _scrollIndex = CreditsFormat.ClampScroll(_scrollIndex, VisibleLines, total);
            SetText(_pageText, CreditsFormat.PageText(_scrollIndex, VisibleLines, total));
            SetText(_upLabel, "Up");
            SetText(_downLabel, "Down");
            if (_upButton != null) _upButton.interactable = _scrollIndex > 0;
            if (_downButton != null) _downButton.interactable = _scrollIndex < MaxScroll;
            if (_lineTexts == null) return;
            for (int i = 0; i < _lineTexts.Length; i++)
            {
                Text t = _lineTexts[i];
                if (t == null) continue;
                int index = _scrollIndex + i;
                if (index < 0 || index >= total)
                {
                    SetText(t, "");
                    continue;
                }
                CreditsLine line = _lines[index];
                SetText(t, line != null ? line.Text : "");
                bool heading = line != null && line.Heading;
                t.color = heading ? UiKit.Amber : UiKit.Cream;
                t.fontStyle = heading ? FontStyle.Bold : FontStyle.Normal;
                t.fontSize = heading ? 17 : 15;
            }
        }

        // ------------------------------------------------------------------ button wiring

        private void OnCloseClicked()
        {
            Close();
        }

        private void OnUpClicked()
        {
            Scroll(-ScrollStep);
        }

        private void OnDownClicked()
        {
            Scroll(ScrollStep);
        }

        private void BindButtons()
        {
            if (_buttonsBound) return;
            if (_upButton != null)
            {
                if (_upAction == null) _upAction = OnUpClicked;
                _upButton.onClick.RemoveListener(_upAction);
                _upButton.onClick.AddListener(_upAction);
            }
            if (_downButton != null)
            {
                if (_downAction == null) _downAction = OnDownClicked;
                _downButton.onClick.RemoveListener(_downAction);
                _downButton.onClick.AddListener(_downAction);
            }
            if (_closeButton != null)
            {
                if (_closeAction == null) _closeAction = OnCloseClicked;
                _closeButton.onClick.RemoveListener(_closeAction);
                _closeButton.onClick.AddListener(_closeAction);
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (_upButton != null && _upAction != null) _upButton.onClick.RemoveListener(_upAction);
            if (_downButton != null && _downAction != null) _downButton.onClick.RemoveListener(_downAction);
            if (_closeButton != null && _closeAction != null) _closeButton.onClick.RemoveListener(_closeAction);
        }

        private static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value ?? "";
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }
}
