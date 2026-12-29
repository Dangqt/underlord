using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 3 (PM T-50) — the Charter &amp; Evidence Board: a strip-holder wall for the eight
    /// Charter fragments, the three Heads' witness checkboxes (or leverage overrides) and the
    /// counter-con paper proofs (Box 118, Exhibit 14, Yvette's tape) plus the Reading readiness.
    /// Runtime-built legacy uGUI via UiKit (no prefab, no TextMeshPro): one component under the
    /// HUD Canvas (the canvas needs a GraphicRaycaster + the scene an EventSystem for the head
    /// row / force pill clicks).
    ///
    /// IScreen: Layer Meta (2, timeScale 0 owned by UIScreenStack, input map UI_Modal,
    /// SortOrder 23), ScreenId "charter_board", BlocksWorldInput true, PausesTime true.
    /// Registered in OnEnable / unregistered in OnDisable, synced on Open/Close (like
    /// PauseMenuUI). IsVisible mirrors IsOpen for WorldTicker.pauseWhileOpen if main adds it.
    ///
    /// Card `CHARTER_Panel` 1100 x 660 centred: kicker THE READING, title THE CHARTER &amp; THE
    /// EVIDENCE, progress line (Strips 8 / 8 · Heads 3 / 3 · Proofs 2 / 3), left column THE EIGHT
    /// STRIPS (8 holder cards 2 x 4: roman numeral, city, clause or "(empty)", amber outline when
    /// owned, muted when empty), right column THE THREE HEADS (3 rows: witness box [x] / [L] /
    /// [ ], name — title, house tag O'Kane / Beaumont / Halloran, state line, amber selection
    /// outline, [F] Force with leverage pill enabled when a leverage token applies), COUNTER-CON
    /// (3 proof lines "[x] Box 118"), leverage line ("Leverage: 1 token"), next-step line,
    /// READY FOR THE READING banner when Core's readyForReading, feedback line and the keycap
    /// hint.
    ///
    /// Actions: F / force pill -> GameManager.TryForceHead(headId) (spends the house's leverage
    /// token, Core marks the head forced = ruthless reading); feedback = green "Forced Siobhan
    /// O'Kane — the O'Kane seat stands." or the mapped Core refusal ("Already stands — no
    /// leverage needed.", "No leverage token for the O'Kane house.", …). Read-only otherwise:
    /// the board never writes WorldState; it renders GameManager.ReturnTrack (a fresh snapshot).
    ///
    /// Keys (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER; CharterBoardFormat.KeyAction):
    /// W/S (or Up/Down) select a head, F force the selected head with leverage, Esc close. Mouse:
    /// click a head row to select it, click the force pill. Refresh on GameEvents.
    /// OnReturnTrackChanged / OnStateReplaced while open. Hotkey: CharterBoardHotkey ([J]) opens
    /// the board when no UI screen blocks world input and a run is active.
    ///
    /// Null-safe: with no active run the board opens with "No run active." feedback and empty
    /// rows; raising no exceptions.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharterBoardUI : MonoBehaviour, IScreen
    {
        public const string RuntimeScreenId = "charter_board";
        public const int SortOrderValue = 23;
        public const float PanelWidth = 1100f;
        public const float PanelHeight = 660f;
        public const int MaxHeads = 3;
        public const int MaxStrips = 8;
        public const int MaxProofs = 3;

        // node names (main / Mika / tests can Find() them under the panel)
        public const string PanelNodeName = CharterBoardFormat.PanelName;
        public const string FrameNodeName = "CHARTER_Frame";
        public const string KickerNodeName = "CHARTER_Kicker";
        public const string TitleNodeName = "CHARTER_Title";
        public const string CountNodeName = "CHARTER_Count";
        public const string StripsHeadingNodeName = "CHARTER_StripsHeading";
        public const string StripPrefix = "CHARTER_Strip_";
        public const string StripNumSuffix = "_Num";
        public const string StripCitySuffix = "_City";
        public const string StripClauseSuffix = "_Clause";
        public const string StripsOutlinePrefix = "CHARTER_StripOutline_";
        public const string HeadsHeadingNodeName = "CHARTER_HeadsHeading";
        public const string HeadPrefix = "CHARTER_Head_";
        public const string HeadSelPrefix = "CHARTER_HeadSel_";
        public const string HeadBoxPrefix = "CHARTER_HeadBox_";
        public const string HeadLabelPrefix = "CHARTER_HeadLabel_";
        public const string HeadHousePrefix = "CHARTER_HeadHouse_";
        public const string HeadStatePrefix = "CHARTER_HeadState_";
        public const string ForcePillNodeName = "CHARTER_ForcePill";
        public const string ForceLabelNodeName = "CHARTER_ForcePill_Label";
        public const string ProofsHeadingNodeName = "CHARTER_ProofsHeading";
        public const string ProofPrefix = "CHARTER_Proof_";
        public const string LeverageNodeName = "CHARTER_Leverage";
        public const string NextStepNodeName = "CHARTER_NextStep";
        public const string ReadyNodeName = "CHARTER_Ready";
        public const string FeedbackNodeName = "CHARTER_Feedback";
        public const string HintNodeName = "CHARTER_Hint";
        /// <summary>Visible exit pill top-right of the card (same action as Esc): "Close".</summary>
        public const string CloseNodeName = "CHARTER_Close";
        public const string CloseLabelNodeName = "CHARTER_Close_Label";

        private static readonly KeyCode[] ScreenKeys = new KeyCode[]
        {
            KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow, KeyCode.F, KeyCode.Escape
        };

        private sealed class HeadCell
        {
            public GameObject root;
            public Image background;
            public Image selection;
            public Text box;
            public Text label;
            public Text house;
            public Text state;
            public CharterHeadPointer pointer;
        }

        private sealed class StripCell
        {
            public GameObject root;
            public Image background;
            public Image outline;
            public Text num;
            public Text city;
            public Text clause;
        }

        // ------------------------------------------------------------------ statics

        /// <summary>The live Charter board in the scene (null when none is enabled).</summary>
        public static CharterBoardUI Instance { get; private set; }

        /// <summary>Raised after the board closes from an open state.</summary>
        public static Action OnClosed;

        // ------------------------------------------------------------------ state

        private readonly List<StripCell> _stripCells = new List<StripCell>();
        private readonly List<HeadCell> _headCells = new List<HeadCell>();
        private readonly List<Text> _proofLines = new List<Text>();
        private GameObject _panel;
        private Text _kickerText;
        private Text _titleText;
        private Text _countText;
        private Text _stripsHeading;
        private Text _headsHeading;
        private Text _proofsHeading;
        private Image _forceImage;
        private Button _forceButton;
        private Button _closeButton;
        private Text _forceLabel;
        private Text _leverageText;
        private Text _nextStepText;
        private Text _readyText;
        private Text _feedbackText;
        private Text _hintText;
        private CharterBoardView _view;
        private int _selectedHead = -1;
        private string _feedback = "";
        private bool _feedbackIsError;
        private bool _uiReady;
        private bool _subscribed;
        private bool _ownsTimeScale;
        private bool _inheritedExternalOwner;

        /// <summary>True while the board is shown.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Same as IsOpen — public visibility flag for WorldTicker.pauseWhileOpen / UIScreenStack (reflection).</summary>
        public bool IsVisible { get { return IsOpen; } }

        /// <summary>Last built view-model (null before the first refresh).</summary>
        public CharterBoardView View { get { return _view; } }

        /// <summary>Selected head index (-1 when there are no heads).</summary>
        public int SelectedHead { get { return _view != null && _view.heads.Count > 0 ? _view.selectedHead : -1; } }

        /// <summary>Last feedback line shown in the feedback row.</summary>
        public string Feedback { get { return _feedback; } }

        /// <summary>True when the last feedback line is an error / refusal.</summary>
        public bool FeedbackIsError { get { return _feedbackIsError; } }

        /// <summary>True while this panel holds Time.timeScale at 0 (its own freeze, or inherited from a pausing owner it was opened over).</summary>
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }

        // ------------------------------------------------------------------ IScreen (Meta, timeScale 0)

        public string ScreenId { get { return RuntimeScreenId; } }
        public UILayer Layer { get { return UILayer.Meta; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return true; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
        public int SortOrder { get { return SortOrderValue; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            Instance = this;
            Subscribe();
            UIScreenStack.Register(this);
            if (!IsOpen) UiTransition.Deactivate(_panel);
        }

        private void OnDisable()
        {
            Unsubscribe();
            if (IsOpen) CloseInternal(false);
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            UIScreenStack.Apply(false);
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnReturnTrackChanged += HandleReturnTrackChanged;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnReturnTrackChanged -= HandleReturnTrackChanged;
            _subscribed = false;
        }

        private void HandleStateReplaced()
        {
            if (IsOpen) Refresh();
        }

        private void HandleReturnTrackChanged()
        {
            if (IsOpen) Refresh();
        }

        // ------------------------------------------------------------------ open / close

        /// <summary>
        /// Finds the board in the scene (Instance, else any CharterBoardUI including inactive) and
        /// opens it. Returns the board (null when the scene has none) — the CharterBoardHotkey
        /// entry point.
        /// </summary>
        public static CharterBoardUI OpenIfAvailable()
        {
            CharterBoardUI ui = Instance;
            if (ui == null) ui = FindAnyObjectByType<CharterBoardUI>(FindObjectsInactive.Include);
            if (ui == null) return null;
            return ui.Open() ? ui : null;
        }

        /// <summary>Opens the board (fresh selection on the first unsettled head, cleared feedback) and refreshes from Core.</summary>
        public bool Open()
        {
            EnsureUi();
            _selectedHead = -1;
            _feedback = "";
            _feedbackIsError = false;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null)
            {
                _feedback = CharterBoardFormat.NoRunActive;
                _feedbackIsError = true;
            }
            IsOpen = true;
            AcquireTimeScale();
            UiTransition.Activate(_panel);
            UIScreenStack.Sync(this);
            Refresh();
            return true;
        }

        /// <summary>Closes the board (hides the panel, syncs the stack, raises OnClosed).</summary>
        public void Close()
        {
            if (!IsOpen) return;
            CloseInternal(true);
        }

        private void CloseInternal(bool raiseClosed)
        {
            IsOpen = false;
            ReleaseTimeScale();
            UiTransition.Deactivate(_panel);
            UIScreenStack.Sync(this);
            if (raiseClosed)
            {
                Action handler = OnClosed;
                if (handler != null) handler();
            }
        }

        // ------------------------------------------------------------------ selection + actions

        /// <summary>Moves the head selection by delta (wraps over the three heads). Returns true when it changed.</summary>
        public bool MoveSelection(int delta)
        {
            if (!IsOpen) return false;
            int count = _view != null ? _view.heads.Count : 0;
            int current = _view != null ? _view.heads.Count > 0 ? _view.selectedHead : 0 : 0;
            int next = CharterBoardFormat.WrapSelection(current, count, delta);
            if (next < 0) return false;
            bool changed = next != _selectedHead;
            _selectedHead = next;
            Refresh();
            return changed;
        }

        /// <summary>Selects a head row (clamped to 0..2).</summary>
        public void SelectHead(int index)
        {
            if (!IsOpen) return;
            int count = _view != null ? _view.heads.Count : 0;
            if (count <= 0) return;
            if (index < 0) index = 0;
            if (index > count - 1) index = count - 1;
            _selectedHead = index;
            Refresh();
        }

        /// <summary>Mouse click on a head row: selects it.</summary>
        public void HandleHeadClick(int index)
        {
            if (!IsOpen) return;
            SelectHead(index);
        }

        /// <summary>
        /// Force the selected head with leverage (F key / force pill): calls
        /// GameManager.TryForceHead(headId); feedback is the green "Forced …" line or the mapped
        /// Core refusal; then Refresh (and Core raises OnReturnTrackChanged).
        /// </summary>
        public void ConfirmForce()
        {
            if (!IsOpen) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null)
            {
                SetFeedback(CharterBoardFormat.NoRunActive, true);
                Refresh();
                return;
            }
            CharterHeadView head = SelectedHeadView();
            if (head == null)
            {
                SetFeedback(CharterBoardFormat.UnknownHead, true);
                Refresh();
                return;
            }
            CoreResult result = gm.TryForceHead(head.id);
            SetFeedback(CharterBoardFormat.ForceFeedback(result.success, head.name, head.houseId, result.error), !result.success);
            Refresh();
        }

        private CharterHeadView SelectedHeadView()
        {
            if (_view == null || _view.heads.Count == 0) return null;
            int sel = _view.selectedHead;
            if (sel < 0 || sel >= _view.heads.Count) return null;
            return _view.heads[sel];
        }

        private void SetFeedback(string text, bool error)
        {
            _feedback = CharterBoardFormat.Clip(text ?? "", CharterBoardFormat.FeedbackMaxChars);
            _feedbackIsError = error && _feedback.Length > 0;
        }

        // ------------------------------------------------------------------ update (keys)

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!IsOpen) return;
            // Legacy-key ownership: ignore keys while another screen ranks above this one
            // (e.g. a System/Meta confirmation over this panel); pointer clicks are already
            // blocked by the top panel's raycast target.
            if (!UIScreenStack.IsTop(this)) return;
            for (int i = 0; i < ScreenKeys.Length; i++)
            {
                KeyCode key = ScreenKeys[i];
                if (Input.GetKeyDown(key) && HandleKey(key)) return;
            }
#endif
        }

        private bool HandleKey(KeyCode key)
        {
            CharterBoardKey action = CharterBoardFormat.KeyAction(key.ToString(), false);
            switch (action)
            {
                case CharterBoardKey.Up: MoveSelection(-1); return true;
                case CharterBoardKey.Down: MoveSelection(1); return true;
                case CharterBoardKey.Force: ConfirmForce(); return true;
                case CharterBoardKey.Close: Close(); return true;
                default: return false;
            }
        }

        // ------------------------------------------------------------------ ui build

        private void EnsureUi()
        {
            if (_uiReady && _panel != null) return;
            BuildRuntime();
            _uiReady = true;
        }

        private void BuildRuntime()
        {
            Image bg = UiKit.MakeSizedImage(transform, PanelNodeName, UiKit.Round16(), UiKit.Panel,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, PanelWidth, PanelHeight, true);
            _panel = bg.gameObject;
            UiKit.EnsureMask(bg);
            UiKit.MakeImage(_panel.transform, FrameNodeName, UiKit.Outline16(), UiKit.Line,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);

            _kickerText = UiKit.MakeText(_panel.transform, KickerNodeName, CharterBoardFormat.Kicker, 13, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -18f, 520f, 20f);
            _titleText = UiKit.MakeText(_panel.transform, TitleNodeName, CharterBoardFormat.Title, 28, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -36f, 740f, 38f);
            _countText = UiKit.MakeText(_panel.transform, CountNodeName, "", 16, UiKit.Muted, false, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -172f, -46f, 520f, 24f);
            // Visible exit: "Close" pill top-right of the card (Esc also closes).
            Image closeChip = UiKit.MakeSizedImage(_panel.transform, CloseNodeName, UiKit.Pill(), UiKit.Panel2,
                1f, 1f, 1f, 1f, -28f, -16f, 132f, 44f, true);
            _closeButton = closeChip.gameObject.AddComponent<Button>();
            _closeButton.targetGraphic = closeChip;
            Text closeLabel = UiKit.MakeText(closeChip.transform, CloseLabelNodeName, "Close", 16, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(closeLabel.gameObject), 4f, 2f, 4f, 2f);
            _closeButton.onClick.AddListener(HandleCloseClicked);

            _stripsHeading = UiKit.MakeText(_panel.transform, StripsHeadingNodeName, CharterBoardFormat.StripsHeading, 14, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -92f, 420f, 20f);
            for (int i = 0; i < MaxStrips; i++)
            {
                _stripCells.Add(CreateStripCell(_panel.transform, i));
            }

            _headsHeading = UiKit.MakeText(_panel.transform, HeadsHeadingNodeName, CharterBoardFormat.HeadsHeading, 14, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 548f, -92f, 420f, 20f);
            for (int i = 0; i < MaxHeads; i++)
            {
                _headCells.Add(CreateHeadCell(_panel.transform, i));
            }

            Text forceLabel;
            _forceImage = UiKit.MakeSizedImage(_panel.transform, ForcePillNodeName, UiKit.Pill(), UiKit.Panel2,
                0f, 1f, 0f, 1f, 548f, -292f, 320f, 38f, true);
            _forceButton = _forceImage.gameObject.AddComponent<Button>();
            _forceButton.targetGraphic = _forceImage;
            forceLabel = UiKit.MakeText(_forceImage.transform, ForceLabelNodeName, CharterBoardFormat.ForcePillLabel, 16, UiKit.Muted, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 320f, 38f);
            UiKit.Stretch(UiKit.RectOf(forceLabel.gameObject));
            _forceLabel = forceLabel;
            _forceButton.onClick.AddListener(HandleForceClicked);

            _proofsHeading = UiKit.MakeText(_panel.transform, ProofsHeadingNodeName, CharterBoardFormat.ProofsHeading, 14, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 548f, -344f, 420f, 20f);
            for (int i = 0; i < MaxProofs; i++)
            {
                Text line = UiKit.MakeText(_panel.transform, ProofPrefix + (i + 1), "", 16, UiKit.Cream, false, TextAnchor.MiddleLeft,
                    0f, 1f, 0f, 1f, 548f, -368f - i * 24f, 524f, 22f);
                _proofLines.Add(line);
            }
            _leverageText = UiKit.MakeText(_panel.transform, LeverageNodeName, "", 15, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 548f, -448f, 524f, 22f);

            _nextStepText = UiKit.MakeText(_panel.transform, NextStepNodeName, "", 15, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -516f, 1044f, 22f);
            _readyText = UiKit.MakeText(_panel.transform, ReadyNodeName, "", 19, UiKit.Green, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -544f, 1044f, 28f);
            _feedbackText = UiKit.MakeText(_panel.transform, FeedbackNodeName, "", 17, UiKit.Green, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -584f, 1044f, 24f);
            _hintText = UiKit.MakeText(_panel.transform, HintNodeName, CharterBoardFormat.Hint, 17, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -616f, 1044f, 24f);

            UiTransition.Deactivate(_panel);
        }

        private StripCell CreateStripCell(Transform parent, int index)
        {
            int n = index + 1;
            int col = index % 2;
            int row = index / 2;
            float x = 28f + col * 256f;
            float y = -116f - row * 96f;
            Image card = UiKit.MakeSizedImage(parent, StripPrefix + n, UiKit.Round8(), UiKit.Panel,
                0f, 1f, 0f, 1f, x, y, 244f, 88f, false);
            StripCell cell = new StripCell();
            cell.root = card.gameObject;
            cell.background = card;
            cell.outline = UiKit.MakeImage(card.transform, StripsOutlinePrefix + n, UiKit.Outline16(), UiKit.Amber,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
            cell.outline.gameObject.SetActive(false);
            cell.num = UiKit.MakeText(card.transform, StripPrefix + n + StripNumSuffix, "", 18, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 10f, -8f, 46f, 24f);
            cell.city = UiKit.MakeText(card.transform, StripPrefix + n + StripCitySuffix, "", 15, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 52f, -8f, 184f, 22f);
            cell.clause = UiKit.MakeText(card.transform, StripPrefix + n + StripClauseSuffix, "", 13, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 10f, -40f, 224f, 20f);
            SetActiveSafe(cell.root, false);
            return cell;
        }

        private HeadCell CreateHeadCell(Transform parent, int index)
        {
            int n = index + 1;
            float y = -116f - index * 54f;
            Image rowBg = UiKit.MakeSizedImage(parent, HeadPrefix + n, UiKit.Round8(), UiKit.Panel,
                0f, 1f, 0f, 1f, 548f, y, 524f, 48f, true);
            HeadCell cell = new HeadCell();
            cell.root = rowBg.gameObject;
            cell.background = rowBg;
            cell.selection = UiKit.MakeImage(rowBg.transform, HeadSelPrefix + n, UiKit.Outline16(), UiKit.Amber,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
            cell.selection.gameObject.SetActive(false);
            cell.box = UiKit.MakeText(rowBg.transform, HeadBoxPrefix + n, "[ ]", 18, UiKit.Muted, true, TextAnchor.MiddleCenter,
                0f, 1f, 0f, 1f, 6f, -10f, 46f, 26f);
            cell.label = UiKit.MakeText(rowBg.transform, HeadLabelPrefix + n, "", 15, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 56f, -4f, 336f, 20f);
            cell.house = UiKit.MakeText(rowBg.transform, HeadHousePrefix + n, "", 12, UiKit.Muted, true, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -12f, -4f, 120f, 18f);
            cell.state = UiKit.MakeText(rowBg.transform, HeadStatePrefix + n, "", 12, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 56f, -24f, 450f, 18f);
            cell.pointer = rowBg.gameObject.AddComponent<CharterHeadPointer>();
            cell.pointer.owner = this;
            cell.pointer.index = index;
            SetActiveSafe(cell.root, false);
            return cell;
        }

        private void HandleForceClicked()
        {
            ConfirmForce();
        }

        private void HandleCloseClicked()
        {
            Close();
        }

        // ------------------------------------------------------------------ refresh

        /// <summary>Re-reads GameManager.ReturnTrack and repaints the strips, heads, proofs, leverage line, next step, banner and feedback.</summary>
        public void Refresh()
        {
            if (!_uiReady || _panel == null || !IsOpen) return;
            GameManager gm = GameManager.Instance;
            bool runActive = gm != null && gm.State != null && gm.State.player != null && gm.Config != null && gm.Catalog != null;
            List<CharterStripInput> strips = new List<CharterStripInput>();
            List<CharterHeadInput> heads = new List<CharterHeadInput>();
            List<CharterProofInput> proofs = new List<CharterProofInput>();
            int leverage = 0;
            if (runActive)
            {
                ReturnTrackView rt = gm.ReturnTrack;
                if (rt != null)
                {
                    if (rt.strips != null)
                    {
                        for (int i = 0; i < rt.strips.Count; i++)
                        {
                            ReturnTrackStrip s = rt.strips[i];
                            if (s == null) continue;
                            CharterStripInput input = new CharterStripInput();
                            input.order = s.order;
                            input.cityId = s.cityId ?? "";
                            input.cityName = s.cityName ?? "";
                            input.clause = s.clause ?? "";
                            input.label = s.label ?? "";
                            input.owned = s.owned;
                            strips.Add(input);
                        }
                    }
                    if (rt.heads != null)
                    {
                        for (int i = 0; i < rt.heads.Count; i++)
                        {
                            ReturnTrackHead h = rt.heads[i];
                            if (h == null) continue;
                            CharterHeadInput input = new CharterHeadInput();
                            input.id = h.id ?? "";
                            input.houseId = h.houseId ?? "";
                            input.name = h.name ?? "";
                            input.title = h.title ?? "";
                            input.state = h.state ?? "";
                            input.witnessed = h.witnessed;
                            input.forced = h.forced;
                            input.leverageAvailable = h.leverageAvailable;
                            heads.Add(input);
                        }
                    }
                    if (rt.proofs != null)
                    {
                        for (int i = 0; i < rt.proofs.Count; i++)
                        {
                            ReturnTrackProof p = rt.proofs[i];
                            if (p == null) continue;
                            CharterProofInput input = new CharterProofInput();
                            input.id = p.id ?? "";
                            input.label = p.label ?? "";
                            input.held = p.held;
                            proofs.Add(input);
                        }
                    }
                    leverage = rt.leverageTokens != null ? rt.leverageTokens.Count : 0;
                }
            }

            int selected = _selectedHead;
            if (!runActive || heads.Count == 0) selected = 0;
            _view = CharterBoardFormat.BuildView(strips, heads, proofs, leverage, selected);
            if (_view.heads.Count > 0 && (_selectedHead < 0 || _selectedHead >= _view.heads.Count))
            {
                int def = CharterBoardFormat.DefaultHeadSelection(_view.heads);
                _selectedHead = def < 0 ? 0 : def;
                _view = CharterBoardFormat.BuildView(strips, heads, proofs, leverage, _selectedHead);
            }

            _kickerText.text = CharterBoardFormat.Kicker;
            _titleText.text = CharterBoardFormat.Title;
            _countText.text = runActive ? _view.progressLine : "";

            // strip holders
            for (int i = 0; i < _stripCells.Count; i++)
            {
                StripCell cell = _stripCells[i];
                if (i >= _view.strips.Count)
                {
                    SetActiveSafe(cell.root, false);
                    continue;
                }
                CharterStripView strip = _view.strips[i];
                SetActiveSafe(cell.root, true);
                cell.background.color = strip.owned ? UiKit.Panel2 : UiKit.Panel;
                SetActiveSafe(cell.outline.gameObject, strip.owned);
                cell.num.text = strip.roman;
                cell.num.color = strip.owned ? UiKit.Amber : UiKit.Muted;
                cell.city.text = string.IsNullOrEmpty(strip.cityName) ? CharterBoardFormat.EmptyLine : strip.cityName;
                cell.city.color = strip.owned ? UiKit.Cream : UiKit.Muted;
                cell.clause.text = strip.owned ? strip.clause : "(empty)";
                cell.clause.color = strip.owned ? UiKit.Muted : UiKit.Muted;
            }

            // head rows
            for (int i = 0; i < _headCells.Count; i++)
            {
                HeadCell cell = _headCells[i];
                if (i >= _view.heads.Count)
                {
                    SetActiveSafe(cell.root, false);
                    continue;
                }
                CharterHeadView head = _view.heads[i];
                SetActiveSafe(cell.root, true);
                cell.background.color = head.selected ? UiKit.Panel2 : UiKit.Panel;
                SetActiveSafe(cell.selection.gameObject, head.selected);
                cell.box.text = head.witnessBox;
                cell.box.color = head.witnessed ? UiKit.Green : (head.forced ? UiKit.Amber : UiKit.Muted);
                cell.label.text = head.nameTitle;
                cell.label.color = head.selected ? UiKit.Cream : UiKit.Cream;
                cell.house.text = head.houseTag;
                cell.house.color = head.selected ? UiKit.Amber : UiKit.Muted;
                cell.state.text = head.stateLine;
                cell.state.color = head.state == CharterHeadState.Standing ? UiKit.Green
                    : (head.state == CharterHeadState.Leverage ? UiKit.Amber
                        : (head.state == CharterHeadState.Hostile ? UiKit.Red : UiKit.Muted));
                cell.pointer.owner = this;
                cell.pointer.index = i;
            }

            // proofs
            for (int i = 0; i < _proofLines.Count; i++)
            {
                Text line = _proofLines[i];
                if (i >= _view.proofs.Count)
                {
                    line.text = "";
                    continue;
                }
                CharterProofView proof = _view.proofs[i];
                line.text = proof.line;
                line.color = proof.held ? UiKit.Cream : UiKit.Muted;
            }

            _leverageText.text = runActive ? _view.leverageLine : "";
            _nextStepText.text = runActive ? (_view.nextStep ?? "") : "";
            _readyText.text = runActive ? (_view.readyBanner ?? "") : "";
            _readyText.color = UiKit.Green;

            // force pill: amber when the selected head can be forced now, else dim
            CharterHeadView selectedHead = SelectedHeadView();
            bool canForce = selectedHead != null && selectedHead.canForce;
            UiKit.Style(_forceImage, UiKit.Pill(), canForce ? UiKit.Amber : UiKit.Panel2, true);
            if (_forceButton != null) _forceButton.targetGraphic = _forceImage;
            _forceLabel.color = canForce ? UiKit.Ink : UiKit.Muted;

            _feedbackText.text = _feedback;
            _feedbackText.color = _feedbackIsError ? UiKit.Red : UiKit.Green;
            _hintText.text = CharterBoardFormat.Hint;
        }

        // ------------------------------------------------------------------ timeScale ownership (SaveLoadUI / ConfirmModalUI pattern)

        private void AcquireTimeScale()
        {
            if (_ownsTimeScale) return;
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
                // The owner this hold was inherited from (PauseMenuUI / SettingsUI / SaveLoadUI / ...) is
                // still open: leave the flag + Time.timeScale to it (it restores 1 when it closes).
                return;
            }
            // Own hold, or the inherited owner already closed first: clear the flag and hand timeScale
            // back (CloseInternal's Sync(this) re-applies 0 if a stack-driven pausing screen remains).
            UIScreenStack.ExternalTimeScaleOwner = false;
            Time.timeScale = 1f;
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }

    /// <summary>Mouse click on one head row (uGUI EventSystem): selects that head.</summary>
    public sealed class CharterHeadPointer : MonoBehaviour, IPointerClickHandler
    {
        public CharterBoardUI owner;
        public int index;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (owner != null) owner.HandleHeadClick(index);
        }
    }
}
