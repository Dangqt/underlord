using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 2 — the Weekly Tribute / Collection Prompt (Kessler's clean weekly bill: Pay Clean /
    /// Stall / Default; Core verbs TributeRules + GameManager.TryPayTributeClean / TryStallTribute /
    /// TryDefaultTribute, TributeStatus). Triggered by TributeDirector while the bill is open
    /// (TributeStatus.phase "due" or "stalled"); also callable directly (ShowFor / Show).
    /// Runtime-built uGUI through UiKit + IconSprites (zero serialized fields, no prefab nodes —
    /// main adds the component to the HUD_Canvas root next to BustedUI / SleepSummaryUI):
    ///
    ///   TRIBUTE_Root               full-screen RectTransform (inactive while closed)
    ///     TRIBUTE_Dimmer           warm dark #1E160C alpha 0.62, raycast target ON
    ///     TRIBUTE_Panel            840 x 640 centred card, ui_round_16 #14110F alpha 0.96 + TRIBUTE_Outline
    ///                              (ui_outline_16: amber while due, red while stalled, line otherwise)
    ///       TRIBUTE_Icon           52 px IconSprites "cash" (amber, due) / "alert" (red, stalled) / "check" (green, paid) / "lock" (muted)
    ///       TRIBUTE_Kicker         "TRIBUTE" (28 Bold amber due / red stalled / muted otherwise)
    ///       TRIBUTE_Title          "Weekly tribute due" / "Stalled — grace period" / "Paid this week" / "Tribute closed" / "Weekly tribute" (24 Bold cream)
    ///       TRIBUTE_Quota          "$1,000 clean — you have $1,240" / "$1,000 clean — you have $310 (short $690)" (20 cream / muted when short)
    ///       TRIBUTE_Deadline       "Due Day 7 · 22:00 · 1 day left" / "Stalled — new deadline Day 8 · 22:00 · 48 h left" / "Next due Day 7 · 22:00" (18 muted; hidden when empty)
    ///       TRIBUTE_IconRespect / TRIBUTE_IconHeat   (24 px "respect" amber / "heat" red, top-right)
    ///       TRIBUTE_Divider        2 px #3A322C rule
    ///       TRIBUTE_Row_1..3       Button + ui_round_8 row (792 x 56, 8 px gaps) -> TRIBUTE_Row_N_Label (20 Bold):
    ///                              1 Pay Clean — $1,000 (or "Pay Clean — need $690 more")
    ///                              2 Stall — Respect −5 · Heat +10 · +24 h (or "Stall — already used this week")
    ///                              3 Default — strike, Heat +25, the bosses send a message (or the final-strike label)
    ///                              selected: amber outline TRIBUTE_Row_N_Selected + warm background; enabled: Panel2 + cream;
    ///                              disabled: dimmed background + muted label. Selected Default label red.
    ///       TRIBUTE_Detail         what the selected row does (18 muted)
    ///       TRIBUTE_Confirm        "Default tribute? Press Enter again — this costs a strike." (19 Bold red, Default armed only)
    ///       TRIBUTE_Feedback       last result line (19 Bold green ok / red refusal)
    ///       TRIBUTE_Hint           "[W/S] choose · [Enter] confirm · [Esc] remind me later" (17 muted, bottom-left)
    ///       TRIBUTE_Later          "Remind me later" pill button (200 x 44, bottom-right, raycast ON) — same as Esc
    ///
    /// Behaviour:
    ///   - IScreen (UIScreenStack): ScreenId "tribute", Layer Meta (cursor free, timeScale 0, map
    ///     UI_Modal), SortOrder 22; registered in OnEnable, unregistered in OnDisable / OnDestroy.
    ///     While open the component holds Time.timeScale (ExternalTimeScaleOwner = true, timeScale 0).
    ///     Inherited-owner pattern (SaveLoadUI): if another owner already held the freeze (e.g. opened
    ///     over PauseMenuUI) the close paths leave ExternalTimeScaleOwner + Time.timeScale to it
    ///     (UIScreenStack.AnyOtherPausingScreen(this)); otherwise Close() / OnDisable / OnDestroy clear
    ///     the flag and restore Time.timeScale = 1, then UIScreenStack.Sync(this) re-applies a stack pause.
    ///     Legacy keys are read only while UIScreenStack.IsTop(this) and not UIScreenStack.ClosedThisFrame.
    ///   - Show(TributePromptView) / Show(TributeStatus) / static ShowFor(GameManager) (the
    ///     duck-typed entry TributeDirector calls: only while gm.TributeStatus.dueNow): null -> false.
    ///     Re-Show refreshes in place (selection = first enabled row, Default disarmed, feedback cleared).
    ///   - Keys (legacy Input, only while this screen is the stack top and no screen closed this frame):
    ///     W / UpArrow / S / DownArrow select the previous / next ENABLED row
    ///     (disabled rows are skipped, wrap); Enter / KeypadEnter / Space confirm; Esc = remind me
    ///     later (Close). Rows are Buttons: clicking an unselected row selects it, clicking the
    ///     selected row confirms. Default needs two confirms (first arms -> TRIBUTE_Confirm line,
    ///     moving the selection disarms; second calls gm.TryDefaultTribute()).
    ///   - Actions call the real Core verbs: gm.TryPayTributeClean() / gm.TryStallTribute() /
    ///     gm.TryDefaultTribute(). Refusals show the Core error text verbatim in red (CoreResult.error).
    ///     Pay success: green feedback "Paid $1,000 clean — the bosses are pleased." -> the panel closes
    ///     immediately (LastFeedback keeps the line, LastClosedSnoozed false). Default success: green
    ///     "Defaulted — strike N of M." (+ " The run is over." on the final strike) -> closes immediately.
    ///     Stall success: the panel STAYS OPEN, reloads TributeStatus (now phase "stalled", new
    ///     deadline, Stall row disabled), moves the selection to the first enabled row (Pay when
    ///     affordable, else Default), shows "Stalled — Respect 14 → 9, Heat 31 → 41." in green; Pay and
    ///     Default stay available during the grace window.
    ///   - LastClosedSnoozed: true when the panel was closed without a successful Pay / Default (Esc,
    ///     Remind me later, Close()) — TributeDirector reads it to snooze. LastFeedback: the last
    ///     green/red line set by an action (kept after close).
    ///   - No Core writes beyond the three verbs; no new serialized fields.
    ///
    /// UNITY-UNVERIFIED (no Editor here): rendered layout at 1920x1080, icon sprites, pointer
    /// hit-testing, play-mode timing; logic is covered by the temp UI harness + HandsVerifier + csc.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Tribute Prompt UI")]
    public sealed class TributePromptUI : MonoBehaviour, IScreen
    {
        // ------------------------------------------------------------------ constants

        public const string ScreenIdValue = "tribute";
        public const int SortOrderValue = 22;

        public const string RootName = "TRIBUTE_Root";
        public const string DimmerName = "TRIBUTE_Dimmer";
        public const string PanelName = "TRIBUTE_Panel";
        public const string OutlineName = "TRIBUTE_Outline";
        public const string IconName = "TRIBUTE_Icon";
        public const string IconRespectName = "TRIBUTE_IconRespect";
        public const string IconHeatName = "TRIBUTE_IconHeat";
        public const string KickerName = "TRIBUTE_Kicker";
        public const string TitleName = "TRIBUTE_Title";
        public const string QuotaName = "TRIBUTE_Quota";
        public const string DeadlineName = "TRIBUTE_Deadline";
        public const string DividerName = "TRIBUTE_Divider";
        public const string RowNodePrefix = "TRIBUTE_Row_";          // + "1".."3"
        public const string RowLabelSuffix = "_Label";
        public const string RowSelectedSuffix = "_Selected";
        public const string DetailName = "TRIBUTE_Detail";
        public const string ConfirmName = "TRIBUTE_Confirm";
        public const string FeedbackName = "TRIBUTE_Feedback";
        public const string HintName = "TRIBUTE_Hint";
        public const string LaterName = "TRIBUTE_Later";
        public const string LaterLabelName = "TRIBUTE_Later_Label";
        /// <summary>Visible exit pill top-right of the card (same action as Esc / Remind me later): label "Later".</summary>
        public const string CloseNodeName = "TRIBUTE_Close";
        public const string CloseLabelNodeName = "TRIBUTE_Close_Label";
        public const string OwnCanvasName = "TRIBUTE_Canvas";

        public const float PanelWidth = 840f;
        public const float PanelHeight = 640f;
        public const float BodyLeft = 24f;
        public const float RowWidth = 792f;
        public const float RowHeight = 56f;
        public const float RowPitch = 64f;
        public const float RowTop = 176f;
        public const float LaterWidth = 200f;
        public const float LaterHeight = 44f;

        private static readonly Color SelectedRowBack = new Color(0x2E / 255f, 0x24 / 255f, 0x16 / 255f, 0.95f);
        private static readonly Color DisabledRowBack = new Color(0x12 / 255f, 0x11 / 255f, 0x10 / 255f, 0.85f);
        private static readonly Color DimmerColor = new Color(0x1E / 255f, 0x16 / 255f, 0x0C / 255f, 0.62f);

        /// <summary>Raised once each time the panel closes (after it was open).</summary>
        public static Action OnClosed;

        // ------------------------------------------------------------------ runtime state

        private RectTransform _root;
        private RectTransform _panel;
        private Image _outline, _icon, _iconRespect, _iconHeat;
        private Text _kicker, _title, _quota, _deadline, _detail, _confirm, _feedbackLabel, _hint, _laterLabel;
        private Button _later;
        private Button _closeButton;
        private readonly Image[] _rowBack = new Image[TributePromptFormat.RowCount];
        private readonly Image[] _rowSelected = new Image[TributePromptFormat.RowCount];
        private readonly Button[] _rowButton = new Button[TributePromptFormat.RowCount];
        private readonly Text[] _rowLabel = new Text[TributePromptFormat.RowCount];
        private TributePromptView _view;
        private Transform _parentOverride;
        private bool _built;
        private bool _ownsTimeScale;
        private bool _inheritedExternalOwner;
        private int _selected;
        private bool _defaultArmed;
        private string _feedback = "";
        private bool _feedbackIsError;
        private string _lastFeedback = "";
        private bool _resolved;

        /// <summary>The live TributePromptUI (null when none is enabled).</summary>
        public static TributePromptUI Instance { get; private set; }

        public bool IsVisible { get; private set; }
        public bool IsOpen { get { return IsVisible; } }
        public TributePromptView View { get { return _view; } }
        public int SelectedIndex { get { return _selected; } }
        public bool DefaultArmed { get { return _defaultArmed; } }
        /// <summary>Feedback line currently shown in the panel ("" when none).</summary>
        public string Feedback { get { return _feedback ?? ""; } }
        public bool FeedbackIsError { get { return _feedbackIsError; } }
        /// <summary>The last feedback line set by an action (kept after the panel closes).</summary>
        public string LastFeedback { get { return _lastFeedback ?? ""; } }
        /// <summary>True when the last close was a snooze (Esc / Remind me later / Close()) — no Pay / Default resolved.</summary>
        public bool LastClosedSnoozed { get; private set; }
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }
        public RectTransform Root { get { return _root; } }
        public RectTransform Panel { get { return _panel; } }
        public Image OutlineImage { get { return _outline; } }
        public Image IconImage { get { return _icon; } }
        public Text KickerText { get { return _kicker; } }
        public Text TitleText { get { return _title; } }
        public Text QuotaText { get { return _quota; } }
        public Text DeadlineText { get { return _deadline; } }
        public Text DetailText { get { return _detail; } }
        public Text ConfirmText { get { return _confirm; } }
        public Text FeedbackText { get { return _feedbackLabel; } }
        public Text HintText { get { return _hint; } }
        public Button LaterButton { get { return _later; } }
        public Text LaterButtonText { get { return _laterLabel; } }

        public Text RowLabelText(int row) { return row >= 0 && row < TributePromptFormat.RowCount ? _rowLabel[row] : null; }
        public Button RowButton(int row) { return row >= 0 && row < TributePromptFormat.RowCount ? _rowButton[row] : null; }
        public Image RowBackImage(int row) { return row >= 0 && row < TributePromptFormat.RowCount ? _rowBack[row] : null; }
        public Image RowSelectedImage(int row) { return row >= 0 && row < TributePromptFormat.RowCount ? _rowSelected[row] : null; }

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
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { MoveSelection(-1); return; }
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { MoveSelection(1); return; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) { Confirm(); return; }
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); }
#endif
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Shows the Tribute Prompt for <paramref name="view"/>: builds the runtime panel on first
        /// use, fills every text from TributePromptFormat, opens the panel, freezes Time.timeScale
        /// (external owner) and syncs UIScreenStack. Null view -> false (nothing opens / changes).
        /// Selection resets to the first enabled row, Default is disarmed, feedback cleared.
        /// </summary>
        public bool Show(TributePromptView view)
        {
            if (view == null) return false;
            EnsureBuilt();
            if (_root == null || _panel == null) return false;
            _view = view;
            _selected = TributePromptFormat.FirstEnabledRow(view);
            if (_selected < 0) _selected = 0;
            _defaultArmed = false;
            _feedback = "";
            _feedbackIsError = false;
            _resolved = false;
            LastClosedSnoozed = false;
            IsVisible = true;
            if (!_root.gameObject.activeSelf) { _root.gameObject.SetActive(true); UiTransition.Show(_root.gameObject, _panel); }
            AcquireTimeScale();
            Apply();
            UIScreenStack.Sync(this);
            return true;
        }

        /// <summary>Shows the prompt for a Core TributeStatus (tunables + Respect / home Heat / strikes come from GameManager.Instance when present).</summary>
        public bool Show(TributeStatus status)
        {
            if (status == null) return false;
            GameManager gm = GameManager.Instance;
            return Show(TributePromptFormat.From(status, gm != null ? gm.Config : null, gm != null ? gm.State : null));
        }

        /// <summary>
        /// Static entry for TributeDirector (duck-typed reflection: UL.Gameplay cannot reference
        /// UL.UI): shows the prompt when gm.TributeStatus.dueNow, on Instance (else the first
        /// TributePromptUI in the scene). False without a game / bill not open / no panel.
        /// </summary>
        public static bool ShowFor(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.player == null) return false;
            TributeStatus status = gm.TributeStatus;
            if (status == null || !status.dueNow) return false;
            TributePromptView view = TributePromptFormat.FromGame(gm);
            TributePromptUI ui = Instance;
            if (ui == null)
            {
                TributePromptUI[] all;
                try { all = FindObjectsByType<TributePromptUI>(FindObjectsInactive.Include); }
                catch (Exception) { all = null; }
                if (all != null)
                {
                    for (int i = 0; i < all.Length; i++) if (all[i] != null) { ui = all[i]; break; }
                }
            }
            if (ui == null) return false;
            return ui.Show(view);
        }

        /// <summary>Selects a row (0 Pay Clean, 1 Stall, 2 Default; clamped). Moving the selection disarms Default and clears the feedback line.</summary>
        public void Select(int index)
        {
            int i = index < 0 ? 0 : (index >= TributePromptFormat.RowCount ? TributePromptFormat.RowCount - 1 : index);
            if (i == _selected) return;
            _selected = i;
            _defaultArmed = false;
            _feedback = "";
            _feedbackIsError = false;
            if (_view != null) Apply();
        }

        /// <summary>Moves the selection by <paramref name="delta"/> rows (+1 down / -1 up), skipping disabled rows and wrapping.</summary>
        public void MoveSelection(int delta)
        {
            if (_view == null) return;
            int next = TributePromptFormat.NextEnabledRow(_view, _selected, delta);
            if (next < 0 || next == _selected) return;
            Select(next);
        }

        /// <summary>
        /// Enter / Space / row click on the selected row: Pay Clean calls gm.TryPayTributeClean();
        /// Stall calls gm.TryStallTribute(); Default arms on the first confirm and calls
        /// gm.TryDefaultTribute() on the second. See the class summary for close behaviour.
        /// </summary>
        public void Confirm()
        {
            if (!IsVisible || _view == null) return;
            GameManager gm = GameManager.Instance;
            int row = _selected;
            if (row == TributePromptFormat.RowDefault)
            {
                if (!_defaultArmed)
                {
                    _defaultArmed = true;
                    _feedback = "";
                    _feedbackIsError = false;
                    Apply();
                    return;
                }
                _defaultArmed = false;
                if (gm == null || gm.State == null || gm.State.player == null) { FailWith(TributePromptFormat.NoGameFeedback); return; }
                CoreResult r = gm.TryDefaultTribute();
                if (!r.success) { AfterRefusal(r); return; }
                int beforeLoss = gm.Config != null ? gm.Config.strikesBeforeLoss : 2;
                string fb = TributePromptFormat.DefaultFeedback(gm.State.player.strikes, beforeLoss);
                FinishWithFeedback(fb, false);
                return;
            }
            if (row == TributePromptFormat.RowPay)
            {
                if (gm == null || gm.State == null || gm.State.player == null) { FailWith(TributePromptFormat.NoGameFeedback); return; }
                int quota = _view.Quota;
                CoreResult r = gm.TryPayTributeClean();
                if (!r.success) { AfterRefusal(r); return; }
                FinishWithFeedback(TributePromptFormat.PaidFeedback(quota), false);
                return;
            }
            if (row == TributePromptFormat.RowStall)
            {
                if (gm == null || gm.State == null || gm.State.player == null) { FailWith(TributePromptFormat.NoGameFeedback); return; }
                int respectBefore = _view.Respect >= 0 ? _view.Respect : gm.State.player.respect;
                int heatBefore = _view.HomeHeat >= 0 ? _view.HomeHeat : HomeHeatOf(gm);
                CoreResult r = gm.TryStallTribute();
                if (!r.success) { AfterRefusal(r); return; }
                int respectAfter = gm.State.player.respect;
                int heatAfter = HomeHeatOf(gm);
                string fb = TributePromptFormat.StallFeedback(respectBefore, respectAfter, heatBefore >= 0 ? heatBefore : heatAfter, heatAfter >= 0 ? heatAfter : 0);
                ReloadFromGameKeepSelection();
                _selected = TributePromptFormat.FirstEnabledRow(_view);
                if (_selected < 0) _selected = 0;
                _defaultArmed = false;
                _feedback = fb;
                _feedbackIsError = false;
                _lastFeedback = fb;
                Apply();
                return;
            }
        }

        /// <summary>
        /// Closes the panel: hides it, restores Time.timeScale = 1 + clears the external owner, syncs
        /// UIScreenStack and raises OnClosed once (only when it was open). Without a successful Pay /
        /// Default this is a snooze (LastClosedSnoozed = true) for TributeDirector.
        /// </summary>
        public void Close()
        {
            bool wasOpen = IsVisible;
            IsVisible = false;
            LastClosedSnoozed = wasOpen && !_resolved;
            _resolved = false;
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

        private static int HomeHeatOf(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.player == null) return -1;
            CityState home = gm.State.FindCity(gm.State.player.homeCityId);
            if (home == null && gm.State.cities != null && gm.State.cities.Count > 0) home = gm.State.cities[0];
            return home != null ? home.heat : -1;
        }

        private void FailWith(string message)
        {
            _feedback = message ?? "";
            _feedbackIsError = true;
            _lastFeedback = _feedback;
            Apply();
        }

        private void AfterRefusal(CoreResult r)
        {
            _defaultArmed = false;
            string fb = TributePromptFormat.ErrorFeedback(r.error);
            _feedback = fb;
            _feedbackIsError = true;
            _lastFeedback = fb;
            ReloadFromGameKeepSelection();
            Apply();
        }

        private void FinishWithFeedback(string feedback, bool isError)
        {
            _feedback = feedback ?? "";
            _feedbackIsError = isError;
            _lastFeedback = _feedback;
            _resolved = true;
            Apply();
            Close();
        }

        private void ReloadFromGameKeepSelection()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;
            TributeStatus status = gm.TributeStatus;
            if (status == null) return;
            _view = TributePromptFormat.From(status, gm.Config, gm.State);
            if (_selected < 0 || _selected >= TributePromptFormat.RowCount) _selected = 0;
        }

        private void OnRowClicked(int row)
        {
            if (row != _selected)
            {
                Select(row);
                return;
            }
            Confirm();
        }

        private void HandleLaterClicked()
        {
            Close();
        }

        // ------------------------------------------------------------------ build (runtime uGUI, UiKit + IconSprites)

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
            UiKit.MakeStretchedImage(_root, DimmerName, null, DimmerColor, true);

            _panel = UiKit.RectOf(UiKit.NewUiObject(PanelName, _root));
            UiKit.Place(_panel, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, PanelWidth, PanelHeight);
            Image card = _panel.gameObject.AddComponent<Image>();
            UiKit.Style(card, UiKit.Round16(), UiKit.PanelOpaque);
            _outline = UiKit.MakeStretchedImage(_panel, OutlineName, UiKit.Outline16(), UiKit.Amber);
            UiKit.EnsureMask(_panel);

            _icon = UiKit.MakeSizedImage(_panel, IconName, null, UiKit.Amber, 0f, 1f, 0f, 1f, BodyLeft, -22f, 52f, 52f);
            IconSprites.Apply(_icon, "cash", UiKit.Amber, 52f);
            _kicker = UiKit.MakeText(_panel, KickerName, TributePromptFormat.KickerText, 28, UiKit.Amber, true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 92f, -20f, 480f, 34f);
            _title = UiKit.MakeText(_panel, TitleName, "", 24, UiKit.Cream, true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 92f, -52f, 500f, 32f);
            _iconRespect = UiKit.MakeSizedImage(_panel, IconRespectName, null, UiKit.Amber, 1f, 1f, 1f, 1f, -212f, -28f, 24f, 24f);
            IconSprites.Apply(_iconRespect, "respect", UiKit.Amber, 24f);
            _iconHeat = UiKit.MakeSizedImage(_panel, IconHeatName, null, UiKit.Red, 1f, 1f, 1f, 1f, -180f, -28f, 24f, 24f);
            IconSprites.Apply(_iconHeat, "heat", UiKit.Red, 24f);
            // Visible exit: "Later" pill top-right of the card — same action as Esc / the bottom Remind me later button.
            Image closeChip = UiKit.MakeSizedImage(_panel, CloseNodeName, UiKit.Pill(), UiKit.Panel2,
                1f, 1f, 1f, 1f, -24f, -16f, 132f, 44f, true);
            _closeButton = closeChip.gameObject.AddComponent<Button>();
            _closeButton.targetGraphic = closeChip;
            Text closeLabel = UiKit.MakeText(closeChip.transform, CloseLabelNodeName, "Later", 16, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(closeLabel.gameObject), 4f, 2f, 4f, 2f);
            _closeButton.onClick.AddListener(HandleLaterClicked);

            _quota = UiKit.MakeText(_panel, QuotaName, "", 20, UiKit.Cream, false,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, BodyLeft, -100f, RowWidth, 28f);
            _deadline = UiKit.MakeText(_panel, DeadlineName, "", 18, UiKit.Muted, false,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, BodyLeft, -130f, RowWidth, 24f);
            UiKit.MakeSizedImage(_panel, DividerName, null, UiKit.Line, 0f, 1f, 0f, 1f, BodyLeft, -160f, RowWidth, 2f);

            for (int i = 0; i < TributePromptFormat.RowCount; i++)
            {
                string n = (i + 1).ToString();
                Image row = UiKit.MakeSizedImage(_panel, RowNodePrefix + n, UiKit.Round8(), UiKit.Panel2,
                    0f, 1f, 0f, 1f, BodyLeft, -(RowTop + i * RowPitch), RowWidth, RowHeight, true);
                _rowBack[i] = row;
                _rowSelected[i] = UiKit.MakeStretchedImage(row.transform, RowNodePrefix + n + RowSelectedSuffix, UiKit.Outline16(), UiKit.Amber);
                _rowSelected[i].gameObject.SetActive(false);
                _rowButton[i] = row.gameObject.AddComponent<Button>();
                _rowButton[i].targetGraphic = row;
                int captured = i;
                _rowButton[i].onClick.AddListener(delegate { OnRowClicked(captured); });
                _rowLabel[i] = UiKit.MakeText(row.transform, RowNodePrefix + n + RowLabelSuffix, "", 20, UiKit.Cream, true,
                    TextAnchor.MiddleLeft, 0f, 0.5f, 0f, 0.5f, 18f, 0f, RowWidth - 36f, RowHeight - 8f);
            }

            _detail = UiKit.MakeText(_panel, DetailName, "", 18, UiKit.Muted, false,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, BodyLeft, -372f, RowWidth, 26f);
            _confirm = UiKit.MakeText(_panel, ConfirmName, "", 19, UiKit.Red, true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, BodyLeft, -404f, RowWidth, 26f);
            _feedbackLabel = UiKit.MakeText(_panel, FeedbackName, "", 19, UiKit.Green, true,
                TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, BodyLeft, -436f, RowWidth, 26f);

            _hint = UiKit.MakeText(_panel, HintName, TributePromptFormat.HintText, 17, UiKit.Muted, false,
                TextAnchor.MiddleLeft, 0f, 0f, 0f, 0f, BodyLeft, 34f, 520f, 26f);

            Image later = UiKit.MakeSizedImage(_panel, LaterName, UiKit.Pill(), UiKit.Panel2,
                1f, 0f, 1f, 0f, -BodyLeft, 28f, LaterWidth, LaterHeight, true);
            _later = later.gameObject.AddComponent<Button>();
            _later.targetGraphic = later;
            _later.onClick.AddListener(HandleLaterClicked);
            _laterLabel = UiKit.MakeText(later.transform, LaterLabelName, TributePromptFormat.LaterLabel, 18, UiKit.Cream, true,
                TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, LaterWidth, LaterHeight);

            _root.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ painting

        private void Apply()
        {
            TributePromptView v = _view;
            if (v == null) return;
            bool open = TributePromptFormat.IsOpenPhase(v);
            bool stalled = v.Phase == "stalled";
            bool due = v.Phase == "due";
            Color accent = stalled ? UiKit.Red : (due ? UiKit.Amber : UiKit.Line);

            if (_kicker != null)
            {
                _kicker.text = TributePromptFormat.KickerText;
                _kicker.color = stalled ? UiKit.Red : (due ? UiKit.Amber : UiKit.Muted);
            }
            if (_outline != null) _outline.color = accent;
            if (_icon != null)
            {
                if (stalled) IconSprites.Apply(_icon, "alert", UiKit.Red, 52f);
                else if (due) IconSprites.Apply(_icon, "cash", UiKit.Amber, 52f);
                else if (v.PaidThisWeek && (v.Phase == "over" || v.Phase == "idle")) IconSprites.Apply(_icon, "check", UiKit.Green, 52f);
                else IconSprites.Apply(_icon, "lock", UiKit.Muted, 52f);
            }
            if (_title != null)
            {
                _title.text = TributePromptFormat.Title(v);
                _title.color = v.Phase == "over" && !v.PaidThisWeek ? UiKit.Muted : UiKit.Cream;
            }
            if (_quota != null)
            {
                _quota.text = TributePromptFormat.QuotaLine(v);
                _quota.color = v.Shortfall > 0 ? UiKit.Muted : UiKit.Cream;
            }
            if (_deadline != null)
            {
                string dl = TributePromptFormat.DeadlineLine(v);
                _deadline.text = dl;
                if (_deadline.gameObject.activeSelf != (dl.Length > 0)) _deadline.gameObject.SetActive(dl.Length > 0);
            }

            for (int i = 0; i < TributePromptFormat.RowCount; i++)
            {
                bool enabled = TributePromptFormat.RowEnabled(v, i);
                bool selected = open && i == _selected;
                if (_rowLabel[i] != null)
                {
                    string label = TributePromptFormat.RowLabel(v, i);
                    if (_rowLabel[i].text != label) _rowLabel[i].text = label;
                    Color c;
                    if (!enabled) c = Fade(UiKit.Muted, 0.55f);
                    else if (selected) c = i == TributePromptFormat.RowDefault ? UiKit.Red : UiKit.Amber;
                    else c = UiKit.Cream;
                    _rowLabel[i].color = c;
                }
                if (_rowBack[i] != null) _rowBack[i].color = selected ? SelectedRowBack : (enabled ? UiKit.Panel2 : DisabledRowBack);
                if (_rowSelected[i] != null && _rowSelected[i].gameObject.activeSelf != selected) _rowSelected[i].gameObject.SetActive(selected);
                if (_rowButton[i] != null) _rowButton[i].interactable = enabled || i == _selected || !open;
            }

            if (_detail != null) _detail.text = TributePromptFormat.DetailLine(v, _selected);
            if (_confirm != null)
            {
                string cf = TributePromptFormat.ConfirmLine(_defaultArmed && _selected == TributePromptFormat.RowDefault);
                if (_confirm.text != cf) _confirm.text = cf;
            }
            if (_feedbackLabel != null)
            {
                string fb = _feedback ?? "";
                if (_feedbackLabel.text != fb) _feedbackLabel.text = fb;
                _feedbackLabel.color = _feedbackIsError ? UiKit.Red : UiKit.Green;
            }
            if (_hint != null) _hint.text = TributePromptFormat.HintText;
        }

        private static Color Fade(Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }
    }
}
