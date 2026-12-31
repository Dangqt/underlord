using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// The Reading (T-52) — final council decision UI: the 8 Charter strips laid out, the 3 house
    /// heads seated / forced, the 4 fates (Iron Don, Legitimate Tycoon, King of Ashes, The Ghost)
    /// and a two-step "Hold the Reading" that calls GameManager.TryChooseEnding(endingId). On
    /// success the panel closes and EndingUI shows the ending card (the Core raises OnRunEnded
    /// inside TryChooseEnding; Closing also calls EndingUI.RefreshIfNeeded on any EndingUI in the
    /// scene so the card is up even if the event was missed). Runtime-built legacy uGUI (UiKit
    /// tokens/sprites, no prefab nodes required); all copy + row rules live in the pure
    /// ReadingFormat (UL.Gameplay).
    ///
    /// Screen contract: IScreen, ScreenId "reading", Layer Meta (cursor free, UI_Modal), SortOrder
    /// 26, blocks world input, pauses. Time.timeScale is held at 0 through _ownsTimeScale +
    /// UIScreenStack.ExternalTimeScaleOwner with inherited-owner tracking (SaveLoadUI pattern):
    /// closing when another owner already held the flag leaves the flag + timeScale to that owner.
    /// Registered with UIScreenStack in OnEnable/Open, unregistered in OnDisable/OnDestroy.
    /// Refresh subscriptions: GameEvents.OnReturnTrackChanged / OnStateReplaced / OnRunEnded.
    ///
    /// Layout (READING_Panel, 1000 × 700 card, centre): READING_Kicker ("THE CORRIDOR DECIDES"),
    /// READING_Title ("THE READING"), READING_Progress ("Strips 8 / 8 · Seats 3 / 3"):
    ///   left  · READING_StripsHeader, READING_Strip_1..8 (ui_round_8 pills with an amber
    ///           ui_outline_16 border while owned, READING_Strip_N_Label "I · Ashford — the first still")
    ///   right · READING_SeatsHeader, READING_Seat_1..3 (READING_Seat_N_Label name — title,
    ///           READING_Seat_N_State "Seated ✓" / "Forced — leverage" / "Hostile — holds out" /
    ///           "Standing"), READING_FatesHeader, READING_Fate_1..4 (Button + pill +
    ///           READING_Fate_N_Select amber outline + READING_Fate_N_Label "> Iron Don — one hand
    ///           on every string"; locked fates muted "Iron Don — Locked — the O'Kane head holds
    ///           out." and skipped by selection), READING_Detail, READING_Feedback.
    ///   bottom · READING_Hold amber pill (READING_Hold_Label "[Enter] Hold the Reading"),
    ///           READING_Hint ("[W/S] fate · [Enter] hold the Reading · [Esc] back").
    ///
    /// Actions: W/S or Up/Down move the fate selection over unlocked fates (wraps); Enter /
    /// KeypadEnter / Space: first press arms ("This ends the run. Press Enter again."), second
    /// press calls GameManager.TryChooseEnding(selected fate id) — success closes the panel and
    /// EndingUI shows; a Core refusal (not ready / locked / run already over) shows the Core error
    /// verbatim in red and stays open. Esc closes without choosing (gm.CanHoldReading stays true
    /// while the board is ready, so the player can return via ReadingHotkey [V]). Mouse: hover
    /// selects a fate (ReadingFateHover), clicking a fate selects it (clicking the selected fate
    /// arms / confirms), clicking the Hold pill arms / confirms. Never writes WorldState itself.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Reading")]
    public sealed class ReadingUI : MonoBehaviour, IScreen
    {
        public const string RuntimePanelName = "READING_Panel";
        public const string ReadingScreenId = "reading";
        public const int DefaultSortOrder = 26;
        /// <summary>Visible exit pill top-right of the card (same action as Esc): "Close".</summary>
        public const string CloseNodeName = "READING_Close";
        public const string CloseLabelNodeName = "READING_Close_Label";
        public const float CardWidth = 1000f;
        public const float CardHeight = 700f;
        public const float BackdropAlpha = 0.55f;

        /// <summary>Live instance (set in Awake/OnEnable/Open, cleared in OnDisable when still this).</summary>
        public static ReadingUI Instance { get; private set; }

        /// <summary>Raised after Close() when the panel was visible (chosen or cancelled).</summary>
        public static Action OnClosed;

        private readonly ReturnTrackStrip[] _none = new ReturnTrackStrip[0];
        private ReturnTrackView _view;
        private ReadingFateRow[] _fates = new ReadingFateRow[ReadingFormat.FateCount];
        private int _selected;
        private bool _armed;
        private bool _visible;
        private string _feedback = "";
        private bool _feedbackError;
        private bool _ownsTimeScale;
        private bool _inheritedExternalOwner;
        private bool _subscribed;
        private bool _runtimeBuilt;
        private GameObject _panelRoot;
        private Text _kickerText;
        private Text _titleText;
        private Text _progressText;
        private Text _detailText;
        private Text _feedbackText;
        private Text _hintText;
        private Button _holdButton;
        private Button _closeButton;
        private Text _holdLabel;
        private GameObject[] _stripRoots;
        private Image[] _stripOutlines;
        private Text[] _stripLabels;
        private GameObject[] _seatRoots;
        private Text[] _seatLabels;
        private Text[] _seatStates;
        private Image[] _fatePills;
        private Image[] _fateSelects;
        private Text[] _fateLabels;
        private Button[] _fateButtons;
        private UnityAction _holdAction;
        private UnityAction _closeAction;
        private UnityAction[] _fateActions;
        private bool _buttonsBound;

        // ------------------------------------------------------------------ read-outs

        /// <summary>True while the panel is showing.</summary>
        public bool IsVisible { get { return _visible; } }

        /// <summary>IScreen.IsOpen: same as IsVisible.</summary>
        public bool IsOpen { get { return _visible; } }

        /// <summary>Selected fate index 0..3 (0 Iron Don, 1 Legitimate Tycoon, 2 King of Ashes, 3 The Ghost).</summary>
        public int SelectedIndex { get { return _selected; } }

        /// <summary>Ending id of the selected fate ("ending_untouchable" ...).</summary>
        public string SelectedFateId { get { return _fates != null && _selected >= 0 && _selected < _fates.Length ? _fates[_selected].id : ""; } }

        /// <summary>True after the first Enter press (the next Enter calls TryChooseEnding).</summary>
        public bool Armed { get { return _armed; } }

        /// <summary>Feedback line (armed prompt amber / Core refusal red); "" when clean.</summary>
        public string Feedback { get { return _feedback; } }

        /// <summary>True when the feedback is a Core refusal (red).</summary>
        public bool FeedbackIsError { get { return _feedbackError && _feedback.Length > 0; } }

        /// <summary>True while this component holds Time.timeScale at 0.</summary>
        public bool HoldsTimeScale { get { return _ownsTimeScale; } }

        /// <summary>True when the runtime panel was built in code.</summary>
        public bool UsesRuntimePanel { get { return _runtimeBuilt; } }

        /// <summary>READING_Panel root (null before the first Open).</summary>
        public GameObject PanelRoot { get { return _panelRoot; } }

        public string TitleText { get { return _titleText != null ? _titleText.text : ""; } }
        public string KickerText { get { return _kickerText != null ? _kickerText.text : ""; } }
        public string HintText { get { return _hintText != null ? _hintText.text : ""; } }
        public string ProgressText { get { return _progressText != null ? _progressText.text : ""; } }
        public string DetailText { get { return _detailText != null ? _detailText.text : ""; } }
        public string HoldLabelText { get { return _holdLabel != null ? _holdLabel.text : ""; } }

        /// <summary>True when the last view read reported readyForReading (8/8 strips, 3/3 heads).</summary>
        public bool ReadyForReading { get { return _view != null && _view.readyForReading; } }

        public int StripRowCount { get { return ReadingFormat.StripCount; } }
        public int SeatRowCount { get { return ReadingFormat.SeatCount; } }
        public int FateRowCount { get { return ReadingFormat.FateCount; } }

        /// <summary>Strip row text painted for slot 0..7 ("" when no view).</summary>
        public string StripRowText(int slot)
        {
            if (_stripLabels == null || slot < 0 || slot >= _stripLabels.Length || _stripLabels[slot] == null) return "";
            return _stripLabels[slot].text;
        }

        /// <summary>Seat name — title painted for slot 0..2 ("" when no view).</summary>
        public string SeatRowText(int slot)
        {
            if (_seatLabels == null || slot < 0 || slot >= _seatLabels.Length || _seatLabels[slot] == null) return "";
            return _seatLabels[slot].text;
        }

        /// <summary>Seat state text painted for slot 0..2 ("Seated ✓" / "Forced — leverage" / ...).</summary>
        public string SeatState(int slot)
        {
            if (_seatStates == null || slot < 0 || slot >= _seatStates.Length || _seatStates[slot] == null) return "";
            return _seatStates[slot].text;
        }

        /// <summary>Fate row text painted for slot 0..3 ("&gt; Iron Don — one hand on every string" / locked line).</summary>
        public string FateRowText(int slot)
        {
            if (_fateLabels == null || slot < 0 || slot >= _fateLabels.Length || _fateLabels[slot] == null) return "";
            return _fateLabels[slot].text;
        }

        /// <summary>True when fate slot 0..3 is locked by the ruthless rule.</summary>
        public bool FateLocked(int slot)
        {
            return _fates != null && slot >= 0 && slot < _fates.Length && _fates[slot].locked;
        }

        // ------------------------------------------------------------------ IScreen (UIScreenStack, Meta)

        public string ScreenId { get { return ReadingScreenId; } }
        public UILayer Layer { get { return UILayer.Meta; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return true; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
        /// <summary>Sort order 26 — above War Room (0) / Crisis (10) / Staff Clipboard / Busted / Tribute, below System (Pause / Save-Load / Settings / Confirm).</summary>
        public int SortOrder { get { return DefaultSortOrder; } }

        // ------------------------------------------------------------------ static opener

        /// <summary>
        /// Opens The Reading on the scene's ReadingUI (creating one when none exists with a
        /// runtime panel). Returns null when there is no active run or the panel could not open.
        /// </summary>
        public static ReadingUI OpenReading()
        {
            ReadingUI ui = Instance;
            if (ui == null) ui = FindAnyObjectByType<ReadingUI>(FindObjectsInactive.Include);
            if (ui == null)
            {
                GameObject go = new GameObject("ReadingUI", typeof(ReadingUI));
                ui = go.GetComponent<ReadingUI>();
                if (ui == null) ui = go.AddComponent<ReadingUI>();
                UIScreenStack.RequestBuiltInsRefresh();
            }
            if (!ui.Open()) return null;
            return ui;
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
            Subscribe();
            if (!_visible && _panelRoot != null) UiTransition.Deactivate(_panelRoot);
        }

        private void OnDisable()
        {
            Unsubscribe();
            _visible = false;
            _armed = false;
            UnbindButtons();
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            if (_panelRoot != null) UiTransition.Deactivate(_panelRoot);
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            Unsubscribe();
            ReleaseTimeScale();
            UIScreenStack.Unregister(this);
            UIScreenStack.Apply(false);
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!_visible) return;
            if (!UIScreenStack.IsTop(this) || UIScreenStack.ClosedThisFrame) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { MoveSelection(-1); return; }
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { MoveSelection(1); return; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) { ConfirmSelected(); return; }
#endif
        }

        // ------------------------------------------------------------------ open / close

        /// <summary>
        /// Opens The Reading: builds the runtime panel if needed, reads GameManager.ReturnTrack,
        /// selects the first unlocked fate, freezes time (owned / inherited), shows the card and
        /// syncs UIScreenStack. Returns false without an active run or when no panel could be built.
        /// </summary>
        public bool Open()
        {
            if (_visible) { Refresh(); return true; }
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return false;
            Instance = this;
            UIScreenStack.Register(this);
            EnsureUi();
            if (_panelRoot == null) return false;
            _view = ReadView(gm);
            _fates = ReadingFormat.Fates(_view);
            int first = ReadingFormat.FirstSelectable(_fates);
            _selected = first >= 0 ? first : 0;
            _armed = false;
            _feedback = "";
            _feedbackError = false;
            _visible = true;
            AcquireTimeScale();
            Subscribe();
            UiTransition.Activate(_panelRoot);
            Refresh();
            UIScreenStack.Sync(this);
            return true;
        }

        /// <summary>Esc / back: closes without choosing (the Core state is untouched; the Reading can be reopened).</summary>
        public void Close()
        {
            bool wasVisible = _visible;
            _visible = false;
            _armed = false;
            _feedback = "";
            _feedbackError = false;
            ReleaseTimeScale();
            if (_panelRoot != null) UiTransition.Deactivate(_panelRoot);
            UIScreenStack.Sync(this);
            if (!wasVisible) return;
            Action closed = OnClosed;
            if (closed != null)
            {
                try { closed(); }
                catch (Exception ex) { Debug.LogError("ReadingUI OnClosed handler failed: " + ex.Message); }
            }
        }

        // ------------------------------------------------------------------ selection / confirm

        /// <summary>Selects fate `index` (0..3) when it is not locked; clears the arm + feedback. Locked fates are ignored.</summary>
        public void Select(int index)
        {
            if (_fates == null || index < 0 || index >= _fates.Length) return;
            if (_fates[index].locked) return;
            if (index == _selected) return;
            _selected = index;
            _armed = false;
            _feedback = "";
            _feedbackError = false;
            if (_visible) Refresh();
        }

        /// <summary>Moves the fate selection by delta, skipping locked fates, wrapping around the four rows. Clears the arm + feedback.</summary>
        public void MoveSelection(int delta)
        {
            if (_fates == null) return;
            int next = ReadingFormat.NextSelectable(_fates, _selected, delta);
            if (next < 0 || next == _selected) return;
            _selected = next;
            _armed = false;
            _feedback = "";
            _feedbackError = false;
            if (_visible) Refresh();
        }

        /// <summary>
        /// Enter / Hold: first press arms ("This ends the run. Press Enter again.", returns false);
        /// the second press calls GameManager.TryChooseEnding(selected fate). Core success closes
        /// the panel (EndingUI shows) and returns true; a Core refusal shows the error verbatim in
        /// red, disarms and returns false.
        /// </summary>
        public bool ConfirmSelected()
        {
            if (!_visible) return false;
            if (!_armed)
            {
                _armed = true;
                _feedback = ReadingFormat.ArmLine;
                _feedbackError = false;
                Refresh();
                return false;
            }
            return ChooseSelected();
        }

        /// <summary>Calls GameManager.TryChooseEnding for the selected fate immediately (no arm step). See ConfirmSelected.</summary>
        public bool ChooseSelected()
        {
            if (!_visible) return false;
            string endingId = SelectedFateId;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null)
            {
                Fail(ReadingFormat.DefaultRefusalLine);
                return false;
            }
            CoreResult result;
            try { result = gm.TryChooseEnding(endingId); }
            catch (Exception ex) { result = CoreResult.Fail(ex.Message); }
            if (!result.success)
            {
                Fail(ReadingFormat.RefusalLine(result.error));
                return false;
            }
            _armed = false;
            Close();
            // The Core raised OnRunEnded inside TryChooseEnding (EndingUI refreshes on it); nudge any
            // EndingUI in the scene so the ending card is up immediately even if the event was missed.
            EndingUI[] endings = FindObjectsByType<EndingUI>(FindObjectsInactive.Include);
            for (int i = 0; i < endings.Length; i++)
                if (endings[i] != null) endings[i].RefreshIfNeeded();
            return true;
        }

        private void Fail(string message)
        {
            _armed = false;
            _feedback = message ?? "";
            _feedbackError = true;
            Refresh();
        }

        // ------------------------------------------------------------------ refresh

        /// <summary>Re-reads GameManager.ReturnTrack and repaints strips, seats, fates, detail, progress, hold prompt and feedback.</summary>
        public void Refresh()
        {
            if (!_runtimeBuilt || _panelRoot == null) return;
            GameManager gm = GameManager.Instance;
            _view = ReadView(gm);
            _fates = ReadingFormat.Fates(_view);
            if (_selected < 0 || _selected >= _fates.Length || _fates[_selected].locked)
            {
                int first = ReadingFormat.FirstSelectable(_fates);
                _selected = first >= 0 ? first : 0;
            }

            if (_titleText != null) _titleText.text = ReadingFormat.Title;
            if (_kickerText != null) _kickerText.text = ReadingFormat.Kicker;
            if (_hintText != null) _hintText.text = ReadingFormat.Hint;
            if (_progressText != null) _progressText.text = ReadingFormat.ProgressLine(_view);

            // strips
            for (int i = 0; i < _stripLabels.Length; i++)
            {
                ReturnTrackStrip strip = _view != null && _view.strips != null && i < _view.strips.Count ? _view.strips[i] : null;
                if (_stripRoots[i] != null) SetActiveSafe(_stripRoots[i], strip != null);
                if (_stripLabels[i] != null)
                {
                    _stripLabels[i].text = ReadingFormat.StripRow(strip);
                    _stripLabels[i].color = strip != null && strip.owned ? UiKit.Cream : UiKit.Muted;
                }
                if (_stripOutlines[i] != null) SetActiveSafe(_stripOutlines[i].gameObject, strip != null && strip.owned);
            }

            // seats
            for (int i = 0; i < _seatLabels.Length; i++)
            {
                ReturnTrackHead head = _view != null && _view.heads != null && i < _view.heads.Count ? _view.heads[i] : null;
                if (_seatRoots[i] != null) SetActiveSafe(_seatRoots[i], head != null);
                if (_seatLabels[i] != null)
                {
                    _seatLabels[i].text = ReadingFormat.SeatRow(head);
                    _seatLabels[i].color = head != null ? UiKit.Cream : UiKit.Muted;
                }
                if (_seatStates[i] != null)
                {
                    _seatStates[i].text = ReadingFormat.SeatStateText(head);
                    _seatStates[i].color = SeatStateColor(head);
                }
            }

            // fates
            for (int i = 0; i < _fateLabels.Length; i++)
            {
                ReadingFateRow row = _fates[i];
                bool selected = i == _selected;
                if (_fateLabels[i] != null)
                {
                    _fateLabels[i].text = ReadingFormat.FateRow(row, selected);
                    _fateLabels[i].color = selected ? UiKit.Ink : (row.locked ? UiKit.Muted : UiKit.Cream);
                }
                if (_fatePills[i] != null) UiKit.Style(_fatePills[i], UiKit.Round8(), selected ? UiKit.Amber : UiKit.Panel2, true);
                if (_fateSelects[i] != null) SetActiveSafe(_fateSelects[i].gameObject, selected);
            }

            if (_detailText != null)
            {
                _detailText.text = ReadingFormat.FateDetail(_fates[_selected]);
                _detailText.color = UiKit.Muted;
            }
            if (_holdLabel != null) _holdLabel.text = ReadingFormat.HoldPrompt;
            if (_feedbackText != null)
            {
                _feedbackText.text = _feedback;
                _feedbackText.color = _feedbackError ? UiKit.Red : UiKit.Amber;
                SetActiveSafe(_feedbackText.gameObject, _feedback.Length > 0);
            }
        }

        private static Color SeatStateColor(ReturnTrackHead head)
        {
            if (head == null) return UiKit.Muted;
            if (head.forced || head.state == ReturnHeadStates.Leverage) return UiKit.Red;
            if (head.witnessed || head.state == ReturnHeadStates.Standing) return UiKit.Green;
            if (head.state == ReturnHeadStates.Hostile) return UiKit.Red;
            return UiKit.Muted;
        }

        private static ReturnTrackView ReadView(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null) return null;
            try { return gm.ReturnTrack; }
            catch (Exception) { return null; }
        }

        // ------------------------------------------------------------------ events

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            GameEvents.OnReturnTrackChanged += HandleReturnTrackChanged;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnRunEnded += HandleRunEnded;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            GameEvents.OnReturnTrackChanged -= HandleReturnTrackChanged;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnRunEnded -= HandleRunEnded;
        }

        private void HandleReturnTrackChanged()
        {
            if (_visible) Refresh();
        }

        private void HandleStateReplaced()
        {
            if (!_visible) return;
            Refresh();
        }

        private void HandleRunEnded(string outcome, string reason)
        {
            // The chosen ending (or an automatic ending) closes the council before EndingUI shows its card.
            if (_visible) Close();
        }

        // ------------------------------------------------------------------ timeScale ownership (SaveLoadUI pattern)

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
                return;
            }
            UIScreenStack.ExternalTimeScaleOwner = false;
            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------ UI build

        /// <summary>Builds READING_Panel in code under this transform (idempotent).</summary>
        public void BuildRuntimePanel()
        {
            if (_runtimeBuilt && _panelRoot != null) return;
            GameObject panel = UiKit.NewUiObject(RuntimePanelName, transform);
            _panelRoot = panel;
            UiKit.Stretch(UiKit.RectOf(panel));
            UiKit.MakeStretchedImage(panel.transform, "READING_Dimmer", null, new Color(0f, 0f, 0f, BackdropAlpha), true);

            Image frame = UiKit.MakeSizedImage(panel.transform, "READING_Frame", UiKit.Round16(), UiKit.PanelOpaque,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardWidth, CardHeight, true);
            UiKit.EnsureMask(frame);
            Transform ft = frame.transform;
            UiKit.MakeSizedImage(ft, "READING_Outline", UiKit.Outline16(), UiKit.Line,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardWidth, CardHeight, false);

            _kickerText = UiKit.MakeText(ft, "READING_Kicker", ReadingFormat.Kicker, 16, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -16f, 520f, 22f);
            _titleText = UiKit.MakeText(ft, "READING_Title", ReadingFormat.Title, 30, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -38f, 520f, 38f);
            _progressText = UiKit.MakeText(ft, "READING_Progress", "", 16, UiKit.Muted, false, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -172f, -30f, 420f, 24f);
            // Visible exit: "Close" pill top-right of the card (Esc also closes).
            Image closeChip = UiKit.MakeSizedImage(ft, CloseNodeName, UiKit.Pill(), UiKit.Panel2,
                1f, 1f, 1f, 1f, -28f, -16f, 132f, 44f, true);
            _closeButton = closeChip.gameObject.AddComponent<Button>();
            _closeButton.targetGraphic = closeChip;
            Text closeLabel = UiKit.MakeText(closeChip.transform, CloseLabelNodeName, "Close", 16, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(closeLabel.gameObject), 4f, 2f, 4f, 2f);

            // ---- left column: the 8 strips
            UiKit.MakeText(ft, "READING_StripsHeader", ReadingFormat.StripsHeader, 14, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 28f, -90f, 440f, 20f);
            _stripRoots = new GameObject[ReadingFormat.StripCount];
            _stripOutlines = new Image[ReadingFormat.StripCount];
            _stripLabels = new Text[ReadingFormat.StripCount];
            for (int i = 0; i < ReadingFormat.StripCount; i++)
            {
                string node = "READING_Strip_" + (i + 1);
                Image pill = UiKit.MakeSizedImage(ft, node, UiKit.Round8(), UiKit.Panel2,
                    0f, 1f, 0f, 1f, 28f, -116f - i * 48f, 440f, 42f, false);
                Image border = UiKit.MakeStretchedImage(pill.transform, node + "_Border", UiKit.Outline16(), UiKit.Amber, false);
                border.gameObject.SetActive(false);
                Text label = UiKit.MakeText(pill.transform, node + "_Label", "", 16, UiKit.Cream, false, TextAnchor.MiddleLeft,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                UiKit.Stretch(UiKit.RectOf(label.gameObject), 14f, 2f, 10f, 2f);
                _stripRoots[i] = pill.gameObject;
                _stripOutlines[i] = border;
                _stripLabels[i] = label;
            }

            // ---- right column: the 3 seats + the 4 fates
            UiKit.MakeText(ft, "READING_SeatsHeader", ReadingFormat.SeatsHeader, 14, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 492f, -90f, 480f, 20f);
            _seatRoots = new GameObject[ReadingFormat.SeatCount];
            _seatLabels = new Text[ReadingFormat.SeatCount];
            _seatStates = new Text[ReadingFormat.SeatCount];
            for (int i = 0; i < ReadingFormat.SeatCount; i++)
            {
                string node = "READING_Seat_" + (i + 1);
                Image pill = UiKit.MakeSizedImage(ft, node, UiKit.Round8(), UiKit.Panel,
                    0f, 1f, 0f, 1f, 492f, -116f - i * 52f, 480f, 46f, false);
                Text label = UiKit.MakeText(pill.transform, node + "_Label", "", 16, UiKit.Cream, true, TextAnchor.MiddleLeft,
                    0f, 0.5f, 0f, 0.5f, 14f, 0f, 300f, 24f);
                Text state = UiKit.MakeText(pill.transform, node + "_State", "", 15, UiKit.Muted, true, TextAnchor.MiddleRight,
                    1f, 0.5f, 1f, 0.5f, -12f, 0f, 160f, 22f);
                _seatRoots[i] = pill.gameObject;
                _seatLabels[i] = label;
                _seatStates[i] = state;
            }

            UiKit.MakeText(ft, "READING_FatesHeader", ReadingFormat.FatesHeader, 14, UiKit.Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 492f, -280f, 480f, 20f);
            _fatePills = new Image[ReadingFormat.FateCount];
            _fateSelects = new Image[ReadingFormat.FateCount];
            _fateLabels = new Text[ReadingFormat.FateCount];
            _fateButtons = new Button[ReadingFormat.FateCount];
            for (int i = 0; i < ReadingFormat.FateCount; i++)
            {
                string node = "READING_Fate_" + (i + 1);
                Image pill = UiKit.MakeSizedImage(ft, node, UiKit.Round8(), UiKit.Panel2,
                    0f, 1f, 0f, 1f, 492f, -306f - i * 48f, 480f, 42f, true);
                Button btn = pill.gameObject.AddComponent<Button>();
                Image select = UiKit.MakeStretchedImage(pill.transform, node + "_Select", UiKit.Outline16(), UiKit.Amber, false);
                select.gameObject.SetActive(false);
                Text label = UiKit.MakeText(pill.transform, node + "_Label", "", 16, UiKit.Cream, false, TextAnchor.MiddleLeft,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                UiKit.Stretch(UiKit.RectOf(label.gameObject), 12f, 2f, 8f, 2f);
                ReadingFateHover hover = pill.gameObject.AddComponent<ReadingFateHover>();
                hover.owner = this;
                hover.index = i;
                _fatePills[i] = pill;
                _fateSelects[i] = select;
                _fateLabels[i] = label;
                _fateButtons[i] = btn;
            }

            _detailText = UiKit.MakeText(ft, "READING_Detail", "", 15, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 492f, -502f, 480f, 22f);
            _feedbackText = UiKit.MakeText(ft, "READING_Feedback", "", 17, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 492f, -530f, 480f, 24f);

            _hintText = UiKit.MakeText(ft, "READING_Hint", ReadingFormat.Hint, 17, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 0f, 0f, 0f, 28f, 26f, 560f, 26f);

            Image hold = UiKit.MakeSizedImage(ft, "READING_Hold", UiKit.Pill(), UiKit.Amber,
                1f, 0f, 1f, 0f, -28f, 18f, 250f, 44f, true);
            _holdButton = hold.gameObject.AddComponent<Button>();
            _holdLabel = UiKit.MakeText(hold.transform, "READING_Hold_Label", ReadingFormat.HoldPrompt, 17, UiKit.Ink, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(_holdLabel.gameObject), 6f, 2f, 6f, 2f);

            _runtimeBuilt = true;
            _fateActions = null;
            _buttonsBound = false;
            BindButtons();
            UiTransition.Deactivate(_panelRoot);
        }

        private void EnsureUi()
        {
            if (_panelRoot != null) { BindButtons(); return; }
            BuildRuntimePanel();
        }

        private void OnFateClicked(int index)
        {
            if (!_visible) return;
            if (_fates == null || index < 0 || index >= _fates.Length || _fates[index].locked) return;
            if (index == _selected)
            {
                ConfirmSelected();
                return;
            }
            Select(index);
        }

        private void BindButtons()
        {
            if (_buttonsBound) return;
            if (_holdButton != null)
            {
                if (_holdAction == null) _holdAction = delegate { ConfirmSelected(); };
                _holdButton.onClick.RemoveListener(_holdAction);
                _holdButton.onClick.AddListener(_holdAction);
            }
            if (_closeButton != null)
            {
                if (_closeAction == null) _closeAction = delegate { Close(); };
                _closeButton.onClick.RemoveListener(_closeAction);
                _closeButton.onClick.AddListener(_closeAction);
            }
            if (_fateButtons == null) return;
            if (_fateActions == null || _fateActions.Length != _fateButtons.Length) _fateActions = new UnityAction[_fateButtons.Length];
            for (int i = 0; i < _fateButtons.Length; i++)
            {
                Button b = _fateButtons[i];
                if (b == null) continue;
                if (_fateActions[i] == null)
                {
                    int index = i;
                    _fateActions[i] = delegate { OnFateClicked(index); };
                }
                b.onClick.RemoveListener(_fateActions[i]);
                b.onClick.AddListener(_fateActions[i]);
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (_holdButton != null && _holdAction != null) _holdButton.onClick.RemoveListener(_holdAction);
            if (_closeButton != null && _closeAction != null) _closeButton.onClick.RemoveListener(_closeAction);
            if (_fateButtons == null || _fateActions == null) return;
            for (int i = 0; i < _fateButtons.Length && i < _fateActions.Length; i++)
                if (_fateButtons[i] != null && _fateActions[i] != null) _fateButtons[i].onClick.RemoveListener(_fateActions[i]);
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }

    /// <summary>Pointer hover on a READING_Fate_n row selects that fate (EventSystem).</summary>
    public sealed class ReadingFateHover : MonoBehaviour, IPointerEnterHandler
    {
        public ReadingUI owner;
        public int index;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner != null && owner.IsVisible) owner.Select(index);
        }
    }
}
