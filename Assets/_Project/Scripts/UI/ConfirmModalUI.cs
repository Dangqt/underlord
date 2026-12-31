using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// T-56 — reusable confirm popup (the Phase 2 "Confirm Popups" of the System layer): a
    /// runtime-built uGUI modal (UiKit tokens/sprites, no prefab nodes required) that asks a yes/no
    /// question before a destructive action. One modal at a time: a second Ask while one is open is
    /// refused (returns false; the first stays up). All copy + row rules live in the pure
    /// ConfirmFormat.
    ///
    /// Screen contract: IScreen, ScreenId "confirm", Layer System (cursor free, UI_System),
    /// SortOrder 20 (above Settings 10 / Save-Load 5 / Pause 0 inside the System layer), blocks
    /// world input, pauses. Registered with UIScreenStack in OnEnable/Open, unregistered in
    /// OnDisable/OnDestroy. Time.timeScale is held at 0 through _ownsTimeScale +
    /// UIScreenStack.ExternalTimeScaleOwner with inherited-owner tracking (same pattern as
    /// SaveLoadUI): when opened over PauseMenuUI / SaveLoadUI / SettingsUI (ExternalTimeScaleOwner
    /// already true) the inherited flag is remembered and Close() leaves the freeze + flag to the
    /// underlying owner; standalone (over the HUD) Open() freezes at 0 and Close() restores 1.
    ///
    /// Runtime nodes (under CONFIRM_Panel, 560 × 300 card): CONFIRM_Dimmer (full-screen #000000
    /// a0.55, raycast target), CONFIRM_Frame (ui_round_16, PanelOpaque) + CONFIRM_Outline
    /// (ui_outline_16, Line), CONFIRM_Title, CONFIRM_Message (wrapped), two rows CONFIRM_Cancel
    /// (index 0) and CONFIRM_Confirm (index 1) — each a ui_round_8 pill + Button +
    /// _Select (ui_outline_16 amber, shown on the selected row) + _Label ("> Cancel" / "Cancel");
    /// selected row = amber fill + ink text + amber outline; an unselected Confirm label is red
    /// (#FF9A8C) when danger is true, cream otherwise; CONFIRM_Hint.
    ///
    /// Keys (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER): W/S/A/D or arrows switch rows,
    /// Enter / KeypadEnter / Space / E activates the selected row, Esc cancels. Mouse: hover
    /// selects (ConfirmRowHover), clicking a row selects and activates it (Cancel closes false,
    /// Confirm closes true).
    ///
    /// Close(confirmed): closes the modal FIRST (hides the card, releases the timeScale hold,
    /// syncs UIScreenStack, records ClosedFrame) and then raises the instance OnClosed(confirmed)
    /// event + static OnAnyClosed(confirmed), and finally invokes the request's onConfirm once
    /// (only when confirmed) — so the callback can open another screen or restore timeScale
    /// cleanly. The callback never runs twice (Close is idempotent once answered), never on cancel
    /// / Esc / OnDisable, and an exception thrown by it is logged, not propagated. Host panels use
    /// IsOpenAnywhere / ClosedFrame to ignore legacy input on the frame the modal closes.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Confirm Modal")]
    public sealed class ConfirmModalUI : MonoBehaviour, IScreen
    {
        public const string RuntimePanelName = "CONFIRM_Panel";
        public const string ConfirmScreenId = "confirm";
        public const int SystemSortOrder = 20;
        public const float CardWidth = 560f;
        public const float CardHeight = 300f;

        [Tooltip("Set Time.timeScale = 0 while open (restored on close / disable / destroy unless an underlying owner still holds it).")]
        [SerializeField] private bool freezeTimeWhileOpen = true;

        /// <summary>Live instance (set in Awake/OnEnable/Open, cleared in OnDisable when still this).</summary>
        public static ConfirmModalUI Instance { get; private set; }

        /// <summary>Raised after every close with the answer (true = confirmed), after the instance OnClosed event.</summary>
        public static Action<bool> OnAnyClosed;

        /// <summary>Time.frameCount of the last Close (host panels ignore legacy input on that frame; -1 before any close).</summary>
        public static int ClosedFrame { get; private set; }

        /// <summary>True while a confirm popup is showing (pause / save-load legacy input guards).</summary>
        public static bool IsOpenAnywhere { get { return Instance != null && Instance.IsVisible; } }

        /// <summary>Raised after this modal closes with the answer (true = confirmed). Cleared on the next Open.</summary>
        public event Action<bool> OnClosed;

        private ConfirmRequest _request;
        private bool _hasRequest;
        private bool _answered;
        private bool _visible;
        private int _selected;
        private bool _ownsTimeScale;
        private bool _inheritedExternalOwner;
        private bool _runtimeBuilt;
        private GameObject _panelRoot;
        private Text _titleText;
        private Text _messageText;
        private Text _hintText;
        private Image[] _rowImages = new Image[ConfirmFormat.RowCount];
        private Image[] _rowSelects = new Image[ConfirmFormat.RowCount];
        private Text[] _rowLabels = new Text[ConfirmFormat.RowCount];
        private Button[] _rowButtons = new Button[ConfirmFormat.RowCount];
        private UnityAction[] _rowActions;
        private bool _buttonsBound;

        // ------------------------------------------------------------------ read-outs

        /// <summary>True while the popup is showing.</summary>
        public bool IsVisible { get { return _visible; } }

        /// <summary>IScreen.IsOpen: same as IsVisible.</summary>
        public bool IsOpen { get { return _visible; } }

        /// <summary>Selected row: 0 Cancel, 1 Confirm.</summary>
        public int SelectedIndex { get { return _selected; } }

        /// <summary>True when the open request was made with danger: true (or false when closed).</summary>
        public bool IsDanger { get { return _hasRequest && _request.danger; } }

        /// <summary>True while a request is loaded (from Open until Close / OnDisable).</summary>
        public bool HasRequest { get { return _hasRequest; } }

        /// <summary>Answer of the last Close (true = confirmed, false = cancelled); null before the first close.</summary>
        public bool? Answer { get; private set; }

        /// <summary>True while this component holds Time.timeScale at 0.</summary>
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }

        /// <summary>True when the runtime panel was built in code.</summary>
        public bool UsesRuntimePanel { get { return _runtimeBuilt; } }

        /// <summary>CONFIRM_Panel root (null before the first Open).</summary>
        public GameObject PanelRoot { get { return _panelRoot; } }

        /// <summary>The request currently open (default when closed).</summary>
        public ConfirmRequest Request { get { return _request; } }

        /// <summary>Title currently painted.</summary>
        public string TitleText { get { return _titleText != null ? _titleText.text : ""; } }

        /// <summary>Message currently painted.</summary>
        public string MessageText { get { return _messageText != null ? _messageText.text : ""; } }

        /// <summary>Hint line currently painted.</summary>
        public string HintText { get { return _hintText != null ? _hintText.text : ""; } }

        /// <summary>Cancel row label currently painted ("> Cancel" when selected).</summary>
        public string CancelLabelText { get { return RowTextAt(ConfirmFormat.CancelIndex); } }

        /// <summary>Confirm row label currently painted ("> Confirm" when selected).</summary>
        public string ConfirmLabelText { get { return RowTextAt(ConfirmFormat.ConfirmIndex); } }

        private string RowTextAt(int index)
        {
            if (_rowLabels == null || index < 0 || index >= _rowLabels.Length || _rowLabels[index] == null) return "";
            return _rowLabels[index].text;
        }

        // ------------------------------------------------------------------ IScreen (UIScreenStack, layer 3 System)

        public string ScreenId { get { return ConfirmScreenId; } }
        public UILayer Layer { get { return UILayer.System; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return true; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_System; } }
        /// <summary>Sort order 20 — above SettingsUI (10), SaveLoadUI (5) and PauseMenuUI (0) inside the System layer.</summary>
        public int SortOrder { get { return SystemSortOrder; } }

        // ------------------------------------------------------------------ statics

        /// <summary>
        /// Convenience question: builds a ConfirmRequest (ConfirmFormat.Make) and opens it on the
        /// scene's ConfirmModalUI (creating one when none exists). Returns false when a confirm is
        /// already open (single modal: the first stays up) or no panel could be built. Null-safe:
        /// empty title / labels fall back to "Confirm" / "Confirm" / "Cancel"; a null callback is
        /// allowed.
        /// </summary>
        public static bool Ask(string title, string message, string confirmLabel, Action onConfirm,
            bool danger = false, string cancelLabel = ConfirmFormat.DefaultCancelLabel)
        {
            return Ask(ConfirmFormat.Make(title, message, confirmLabel, onConfirm, danger, cancelLabel));
        }

        /// <summary>Opens an already-built ConfirmRequest (see Ask(string, string, string, Action, bool, string)).</summary>
        public static bool Ask(ConfirmRequest request)
        {
            ConfirmModalUI ui = ResolveInstance();
            if (ui == null) return false;
            return ui.Open(request);
        }

        private static ConfirmModalUI ResolveInstance()
        {
            ConfirmModalUI ui = Instance;
            if (ui == null) ui = FindAnyObjectByType<ConfirmModalUI>(FindObjectsInactive.Include);
            if (ui == null)
            {
                // Fallback only: host the modal under the HUD canvas so it can actually render / take clicks.
                // Never create a bare root object without a Canvas (invisible popup that still paused time).
                Transform host = null;
                GameObject hud = GameObject.Find("HUD_Canvas");
                if (hud != null) host = hud.transform;
                if (host == null)
                {
                    Canvas canvas = FindAnyObjectByType<Canvas>(FindObjectsInactive.Include);
                    if (canvas != null) host = canvas.transform;
                }
                if (host == null) return null;
                GameObject go = new GameObject("ConfirmModalUI", typeof(ConfirmModalUI));
                go.transform.SetParent(host, false);
                ui = go.GetComponent<ConfirmModalUI>();
                if (ui == null) ui = go.AddComponent<ConfirmModalUI>();
                UIScreenStack.RequestBuiltInsRefresh();
            }
            return ui;
        }

        /// <summary>Test seam: clears the static instance / OnAnyClosed / ClosedFrame between harness cases.</summary>
        public static void ResetForTests()
        {
            Instance = null;
            OnAnyClosed = null;
            ClosedFrame = -1;
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            Instance = this;
            UIScreenStack.Register(this);
            if (!_visible && _panelRoot != null) UiTransition.Deactivate(_panelRoot);
        }

        private void OnDisable()
        {
            _visible = false;
            _hasRequest = false;
            _request = default(ConfirmRequest);
            UnbindButtons();
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            if (_panelRoot != null) UiTransition.Deactivate(_panelRoot);
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            UIScreenStack.Apply(false);
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!_visible) return;
            if (!UIScreenStack.IsTop(this)) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(false); return; }
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) { MoveSelection(-1); return; }
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) { MoveSelection(1); return; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E)) { ActivateSelected(); return; }
#endif
        }

        // ------------------------------------------------------------------ open / close

        /// <summary>
        /// Opens the popup on a request: builds the runtime panel if needed, selects the default
        /// row (Cancel for danger, Confirm otherwise), freezes time (owned / inherited) and shows
        /// the card. Returns false when a confirm is already open or no panel could be built.
        /// </summary>
        public bool Open(ConfirmRequest request)
        {
            if (_visible) return false;
            Instance = this;
            UIScreenStack.Register(this);
            EnsureUi();
            if (_panelRoot == null) return false;
            _request = request;
            _hasRequest = true;
            _answered = false;
            Answer = null;
            _selected = ConfirmFormat.DefaultSelected(request);
            _visible = true;
            AcquireTimeScale();
            UiTransition.Activate(_panelRoot);
            ApplyTexts();
            UIScreenStack.Sync(this);
            return true;
        }

        /// <summary>Esc / Cancel / Close(): closes the popup with the answer false (callback not run).</summary>
        public void Close()
        {
            Close(false);
        }

        /// <summary>
        /// Closes the popup with the answer (true = confirmed). Idempotent once answered. Hides the
        /// card and releases the timeScale hold FIRST, then raises OnClosed / OnAnyClosed and, when
        /// confirmed, invokes the request callback exactly once (exceptions logged, not thrown).
        /// </summary>
        public void Close(bool confirmed)
        {
            if (!_visible || _answered) return;
            _answered = true;
            Action callback = confirmed ? _request.onConfirm : null;
            _visible = false;
            _hasRequest = false;
            _request = default(ConfirmRequest);
            Answer = confirmed;
            ReleaseTimeScale();
            if (_panelRoot != null) UiTransition.Deactivate(_panelRoot);
            ClosedFrame = Time.frameCount;
            UIScreenStack.Sync(this);

            Action<bool> closed = OnClosed;
            if (closed != null)
            {
                try { closed(confirmed); }
                catch (Exception ex) { Debug.LogError("ConfirmModalUI OnClosed handler failed: " + ex.Message); }
            }
            Action<bool> any = OnAnyClosed;
            if (any != null)
            {
                try { any(confirmed); }
                catch (Exception ex) { Debug.LogError("ConfirmModalUI OnAnyClosed handler failed: " + ex.Message); }
            }
            if (callback != null)
            {
                try { callback(); }
                catch (Exception ex) { Debug.LogError("ConfirmModalUI onConfirm failed: " + ex.Message); }
            }
        }

        /// <summary>Confirms the open request (same as activating the Confirm row). Returns false when closed.</summary>
        public bool Confirm()
        {
            if (!_visible) return false;
            Close(true);
            return true;
        }

        /// <summary>Cancels the open request (same as Esc). Returns false when already closed.</summary>
        public bool Cancel()
        {
            if (!_visible) return false;
            Close(false);
            return true;
        }

        // ------------------------------------------------------------------ selection

        /// <summary>Selects row `index` (clamped 0..1: 0 Cancel, 1 Confirm).</summary>
        public void Select(int index)
        {
            int next = index <= 0 ? ConfirmFormat.CancelIndex : ConfirmFormat.ConfirmIndex;
            if (next == _selected) return;
            _selected = next;
            if (_visible) ApplyTexts();
        }

        /// <summary>Moves the selection by delta with wrap-around between Cancel and Confirm.</summary>
        public void MoveSelection(int delta)
        {
            int next = ConfirmFormat.NextIndex(_selected, delta);
            if (next == _selected) return;
            _selected = next;
            if (_visible) ApplyTexts();
        }

        /// <summary>Enter / Space / click on the selected row: Confirm closes true, Cancel closes false. Returns true when confirmed.</summary>
        public bool ActivateSelected()
        {
            if (!_visible) return false;
            if (_selected == ConfirmFormat.ConfirmIndex)
            {
                Close(true);
                return true;
            }
            Close(false);
            return false;
        }

        private void OnRowClicked(int index)
        {
            if (!_visible) return;
            Select(index);
            Close(index == ConfirmFormat.ConfirmIndex);
        }

        // ------------------------------------------------------------------ timeScale ownership (SaveLoadUI pattern)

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
                // The owner this hold was inherited from (PauseMenuUI / SaveLoadUI / SettingsUI) is still
                // open: leave the freeze to it.
                return;
            }
            // Own hold, or the inherited owner closed first: clear the flag and hand timeScale back
            // (Close's Sync(this) re-applies 0 when another pausing screen is still open).
            UIScreenStack.ExternalTimeScaleOwner = false;
            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------ rendering

        private void ApplyTexts()
        {
            if (_panelRoot == null) return;
            if (_titleText != null) _titleText.text = ConfirmFormat.Title(_request);
            if (_messageText != null) _messageText.text = ConfirmFormat.Message(_request);
            if (_hintText != null) _hintText.text = ConfirmFormat.Hint;
            for (int i = 0; i < ConfirmFormat.RowCount; i++)
            {
                bool selected = i == _selected;
                if (_rowLabels != null && _rowLabels[i] != null)
                {
                    _rowLabels[i].text = ConfirmFormat.RowText(_request, i, selected);
                    Color color = UiKit.Cream;
                    if (selected) color = UiKit.Ink;
                    else if (i == ConfirmFormat.ConfirmIndex && _request.danger) color = UiKit.Red;
                    _rowLabels[i].color = color;
                }
                if (_rowImages != null && _rowImages[i] != null)
                    UiKit.Style(_rowImages[i], UiKit.Round8(), selected ? UiKit.Amber : UiKit.Panel2, true);
                if (_rowSelects != null && _rowSelects[i] != null)
                    SetActiveSafe(_rowSelects[i].gameObject, selected);
            }
        }

        /// <summary>Builds CONFIRM_Panel in code under this transform (idempotent).</summary>
        public void BuildRuntimePanel()
        {
            if (_runtimeBuilt && _panelRoot != null) return;
            GameObject panel = UiKit.NewUiObject(RuntimePanelName, transform);
            _panelRoot = panel;
            UiKit.Stretch(UiKit.RectOf(panel));
            UiKit.MakeStretchedImage(panel.transform, "CONFIRM_Dimmer", null, new Color(0f, 0f, 0f, 0.55f), true);

            Image frame = UiKit.MakeSizedImage(panel.transform, "CONFIRM_Frame", UiKit.Round16(), UiKit.PanelOpaque,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardWidth, CardHeight, true);
            UiKit.EnsureMask(frame);
            Transform ft = frame.transform;
            UiKit.MakeSizedImage(ft, "CONFIRM_Outline", UiKit.Outline16(), UiKit.Line,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardWidth, CardHeight, false);

            _titleText = UiKit.MakeText(ft, "CONFIRM_Title", ConfirmFormat.DefaultTitle, 24, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 26f, -18f, CardWidth - 52f, 36f);
            _messageText = UiKit.MakeText(ft, "CONFIRM_Message", "", 18, UiKit.Cream, false, TextAnchor.UpperLeft,
                0f, 1f, 0f, 1f, 26f, -62f, CardWidth - 52f, 86f, true);

            _rowImages = new Image[ConfirmFormat.RowCount];
            _rowSelects = new Image[ConfirmFormat.RowCount];
            _rowLabels = new Text[ConfirmFormat.RowCount];
            _rowButtons = new Button[ConfirmFormat.RowCount];
            for (int i = 0; i < ConfirmFormat.RowCount; i++)
            {
                string node = ConfirmFormat.RowNodeName(i);
                Image pill = UiKit.MakeSizedImage(ft, node, UiKit.Round8(), UiKit.Panel2,
                    0f, 1f, 0f, 1f, 26f, -160f - i * 52f, CardWidth - 52f, 44f, true);
                Button btn = pill.gameObject.AddComponent<Button>();
                Image select = UiKit.MakeStretchedImage(pill.transform, ConfirmFormat.RowSelectNodeName(i), UiKit.Outline16(), UiKit.Amber, false);
                select.gameObject.SetActive(false);
                Text label = UiKit.MakeText(pill.transform, ConfirmFormat.RowLabelNodeName(i), "", 19, UiKit.Cream, true, TextAnchor.MiddleCenter,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                UiKit.Stretch(UiKit.RectOf(label.gameObject), 8f, 2f, 8f, 2f);
                ConfirmRowHover hover = pill.gameObject.AddComponent<ConfirmRowHover>();
                hover.owner = this;
                hover.index = i;
                _rowImages[i] = pill;
                _rowSelects[i] = select;
                _rowLabels[i] = label;
                _rowButtons[i] = btn;
            }

            _hintText = UiKit.MakeText(ft, "CONFIRM_Hint", ConfirmFormat.Hint, 17, UiKit.Muted, false, TextAnchor.MiddleCenter,
                0.5f, 0f, 0.5f, 0f, 0f, 10f, CardWidth - 40f, 26f);

            _runtimeBuilt = true;
            _rowActions = null;
            _buttonsBound = false;
            BindButtons();
            UiTransition.Deactivate(_panelRoot);
        }

        private void EnsureUi()
        {
            if (_panelRoot != null) { BindButtons(); return; }
            BuildRuntimePanel();
        }

        private void BindButtons()
        {
            if (_buttonsBound || _rowButtons == null) return;
            if (_rowActions == null || _rowActions.Length != _rowButtons.Length) _rowActions = new UnityAction[_rowButtons.Length];
            for (int i = 0; i < _rowButtons.Length; i++)
            {
                Button b = _rowButtons[i];
                if (b == null) continue;
                if (_rowActions[i] == null)
                {
                    int index = i;
                    _rowActions[i] = delegate { OnRowClicked(index); };
                }
                b.onClick.RemoveListener(_rowActions[i]);
                b.onClick.AddListener(_rowActions[i]);
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (_rowButtons == null || _rowActions == null) return;
            for (int i = 0; i < _rowButtons.Length && i < _rowActions.Length; i++)
            {
                if (_rowButtons[i] != null && _rowActions[i] != null) _rowButtons[i].onClick.RemoveListener(_rowActions[i]);
            }
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }

    /// <summary>Pointer hover on a CONFIRM_Cancel / CONFIRM_Confirm pill selects that row (EventSystem).</summary>
    public sealed class ConfirmRowHover : MonoBehaviour, IPointerEnterHandler
    {
        public ConfirmModalUI owner;
        public int index;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner != null && owner.IsVisible) owner.Select(index);
        }
    }
}
