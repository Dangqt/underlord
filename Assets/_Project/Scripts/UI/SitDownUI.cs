using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// L8 Sit-Down negotiation modal (docs/narrative/hud-spec.md section 23.2). Shown while
    /// GameManager.SitDown.active is true (a sit-down begun with TryBeginSitDown and not yet
    /// finished), and stays up for one confirm after the finishing move to show SIT_Result
    /// (tribute / truce / breakdown / walk out). Modal: keys 1-6 (or Up/Down, or clicking a move)
    /// highlight one of the six moves, Enter / Confirms executes it (GameManager.TrySitDownMove),
    /// Esc = Walk out. After a terminal move the result banner shows the Core outcome line;
    /// Enter / click / Esc closes the panel.
    ///
    /// Blocker: hidden while a minigame, open dialogue, cycle report, away digest, crisis modal
    /// or ending panel holds the screen (same overlay family as CrisisModalUI). The world pauses
    /// while the panel is visible when the host lists it in WorldTicker.pauseWhileOpen.
    ///
    /// Legacy uGUI Text/Button only. Input keys live under #if ENABLE_LEGACY_INPUT_MANAGER
    /// (1-6 highlight a move, Up/Down move the highlight, Enter executes, Esc walks out; on the
    /// result: Enter / Esc closes). A 4 Hz poll (unscaled) notices a sit-down begun or ended
    /// outside the panel (TryBeginSitDown, state replace, a blocker closing).
    ///
    /// Serialized nodes (hud-spec names): panelRoot (SITDOWN_Panel), kickerText (SIT_Kicker),
    /// titleText (SIT_Title), roundText (SIT_Round), openingText (SIT_Opening),
    /// yourLeverageText (SIT_YourLeverage), theirLeverageText (SIT_TheirLeverage),
    /// cardsText (SIT_Cards, optional), moveButtons / moveTexts (SIT_Move_1..6),
    /// logTexts (SIT_Log_1..5), resultText (SIT_Result), hintText (SIT_Hint),
    /// errorText (SIT_Error, optional), confirmButton (SIT_Confirm, optional).
    /// </summary>
    public sealed class SitDownUI : MonoBehaviour
    {
        /// <summary>Poll interval (unscaled seconds) used to notice a sit-down start/end or a blocker change.</summary>
        public const float PollSeconds = 0.25f;

        [Header("Panel (SITDOWN_Panel, hidden by default)")]
        [Tooltip("SITDOWN_Panel: the full-screen dimmer + SIT_Frame parent. Toggled with SetActive.")]
        [SerializeField] private GameObject panelRoot;

        [Header("Header (SIT_Kicker / SIT_Title / SIT_Round / SIT_Opening)")]
        [SerializeField] private Text kickerText;
        [SerializeField] private Text titleText;
        [SerializeField] private Text roundText;
        [SerializeField] private Text openingText;

        [Header("Leverage meters (SIT_YourLeverage / SIT_TheirLeverage / SIT_Cards)")]
        [SerializeField] private Text yourLeverageText;
        [SerializeField] private Text theirLeverageText;
        [Tooltip("SIT_Cards: optional. Core's sit-down has no leverage-card state, so this stays empty.")]
        [SerializeField] private Text cardsText;

        [Header("Moves (SIT_Move_1..6: Button + Text)")]
        [SerializeField] private Button[] moveButtons = new Button[0];
        [SerializeField] private Text[] moveTexts = new Text[0];
        [Tooltip("SIT_Confirm: optional button that confirms the highlighted move (same as Enter).")]
        [SerializeField] private Button confirmButton;

        [Header("Round log (SIT_Log_1..5, oldest first) and result")]
        [SerializeField] private Text[] logTexts = new Text[0];
        [SerializeField] private Text resultText;
        [SerializeField] private Text hintText;
        [Tooltip("SIT_Error: optional refusal line.")]
        [SerializeField] private Text errorText;

        // hud-spec 21 palette (same as WarRoomUI / CrisisModalUI)
        private static readonly Color Cream = new Color(0.94510f, 0.92549f, 0.87843f, 1f); // #F1ECE0
        private static readonly Color Amber = new Color(0.94902f, 0.72157f, 0.29412f, 1f); // #F2B84B
        private static readonly Color Red = new Color(1f, 0.60392f, 0.54902f, 1f);         // #FF9A8C

        private readonly List<string> _log = new List<string>();
        private UnityAction[] _moveActions;
        private UnityAction _confirmAction;
        private bool _buttonsBound;
        private bool _warnedMissingRefs;
        private float _nextPollTime;
        private int _moveSelected;
        private bool _resultShowing;
        private string _resultOutcome = "";
        private string _logOwner = "";

        /// <summary>True while the sit-down panel is showing.</summary>
        public bool IsVisible { get; private set; }

        /// <summary>The nemesis id of the sit-down on screen ("" when hidden).</summary>
        public string CurrentNemesisId
        {
            get
            {
                if (!IsVisible) return "";
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.State == null || gm.State.player == null) return "";
                SitDownState sit = gm.SitDown;
                return sit != null ? (sit.nemesisId ?? "") : "";
            }
        }

        /// <summary>Last refusal (Core error formatted by WarRoomFormat.ErrorLine, "" when clean).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>True while the result banner is showing (after the finishing move; close with Enter / click / Esc).</summary>
        public bool IsResultShowing { get { return _resultShowing; } }

        /// <summary>Highlighted move index 0..5 (Demand tribute ... Walk out).</summary>
        public int SelectedMoveIndex { get { return _moveSelected; } }

        /// <summary>Highlighted move id (one of SitDownMoveIds).</summary>
        public string SelectedMoveId { get { return SyndicateFormat.SitDownMoveIds[Clamp(_moveSelected, 0, SyndicateFormat.SitDownMoveCount - 1)]; } }

        /// <summary>Number of round-log rows currently kept (max = logTexts length, at least 5).</summary>
        public int LogCount { get { return _log.Count; } }

        /// <summary>The result banner text (SIT_Result) as last written ("" when none).</summary>
        public string ResultText { get; private set; } = "";

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            IsVisible = false;
            UiTransition.Deactivate(panelRoot);
        }

        private void OnEnable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            GameEvents.OnRunEnded -= HandleRunEnded;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            GameEvents.OnRunEnded += HandleRunEnded;
            BindButtons();
            ApplyStaticText();
            Refresh();
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            BindButtons();
            ApplyStaticText();
            Refresh();
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            GameEvents.OnRunEnded -= HandleRunEnded;
            UnbindButtons();
            IsVisible = false;
            _resultShowing = false;
            _resultOutcome = "";
            _log.Clear();
            _logOwner = "";
            UiTransition.Deactivate(panelRoot);
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            // Legacy Input Manager enabled (Active Input Handling = Old or Both). Under New-only
            // this is compiled out: use SelectMove / ConfirmMove / ActMove / ActMoveId / CloseResult.
            if (IsVisible)
            {
                bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
                if (_resultShowing)
                {
                    if (enter || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Space)) { CloseResult(); return; }
                }
                else
                {
                    if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) { SelectMove(0); return; }
                    if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) { SelectMove(1); return; }
                    if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) { SelectMove(2); return; }
                    if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) { SelectMove(3); return; }
                    if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) { SelectMove(4); return; }
                    if (Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6)) { SelectMove(5); return; }
                    if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) { SelectMove(_moveSelected - 1); return; }
                    if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) { SelectMove(_moveSelected + 1); return; }
                    if (enter) { ConfirmMove(); return; }
                    if (Input.GetKeyDown(KeyCode.Escape)) { ActMoveId("walk_out"); return; }
                }
            }
#endif
            float now = Time.unscaledTime;
            if (now < _nextPollTime) return;
            _nextPollTime = now + PollSeconds;
            RefreshIfNeeded();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Highlights move `index` (0..5, clamped) and refreshes the labels.</summary>
        public void SelectMove(int index)
        {
            _moveSelected = Clamp(index, 0, SyndicateFormat.SitDownMoveCount - 1);
            if (IsVisible) Refresh();
        }

        /// <summary>Executes the highlighted move (Enter / SIT_Confirm). Closes the result banner when it is showing.</summary>
        public bool ConfirmMove()
        {
            if (_resultShowing) { CloseResult(); return true; }
            return ActMoveId(SelectedMoveId);
        }

        /// <summary>Highlights move `index` and executes it: GameManager.TrySitDownMove(moveId).</summary>
        public bool ActMove(int moveIndex)
        {
            _moveSelected = Clamp(moveIndex, 0, SyndicateFormat.SitDownMoveCount - 1);
            return ActMoveId(SelectedMoveId);
        }

        /// <summary>
        /// Plays one sit-down move through GameManager.TrySitDownMove(moveId). On success a round
        /// log row is appended; a finishing move (tribute / truce / breakdown / walk_out) keeps the
        /// panel up with the result banner until CloseResult(). Refusals land in LastError (Core
        /// error via WarRoomFormat.ErrorLine). While the result is showing the call just closes it.
        /// </summary>
        public bool ActMoveId(string moveId)
        {
            if (_resultShowing) { CloseResult(); return true; }
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null || gm.Config == null)
            {
                LastError = "No active game.";
                RenderError();
                return false;
            }
            SitDownState sit = gm.SitDown;
            if (sit == null || !sit.active) { SetError("no sit-down active"); return false; }
            int beforeRound = sit.round;
            CoreResult result = gm.TrySitDownMove(moveId);
            if (!result.success)
            {
                SetError(string.IsNullOrEmpty(result.error) ? "that move did not work" : result.error);
                Refresh();
                return false;
            }
            LastError = "";
            _log.Add(SyndicateFormat.SitDownLogRow(beforeRound, moveId, sit.playerLeverage, sit.nemesisLeverage));
            TrimLog();
            if (!sit.active)
            {
                _resultShowing = true;
                _resultOutcome = sit.lastOutcome ?? "";
            }
            Refresh();
            return true;
        }

        /// <summary>Closes the result banner (after a finishing move) and hides the panel.</summary>
        public void CloseResult()
        {
            if (!_resultShowing) return;
            _resultShowing = false;
            _resultOutcome = "";
            _log.Clear();
            _logOwner = "";
            _moveSelected = 0;
            LastError = "";
            Hide();
        }

        /// <summary>Re-reads GameManager.SitDown / the blocker state and shows, refills or hides the panel.</summary>
        public void Refresh()
        {
            ApplyStaticText();
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null || gm.Config == null)
            {
                Hide();
                return;
            }
            SitDownState sit = gm.SitDown;
            if (!_resultShowing && (sit == null || !sit.active))
            {
                Hide();
                return;
            }
            if (IsBlocked())
            {
                Hide();
                return;
            }
            if (_resultShowing)
            {
                FillResult(gm, sit);
                IsVisible = true;
                UiTransition.Activate(panelRoot);
                RenderError();
                return;
            }
            NemesisState n = gm.FindNemesis(sit.nemesisId);
            if (n == null || n.defeated)
            {
                // hud-spec 23.2 edge: a boss who became Defeated mid-Sit-Down never shows.
                _resultShowing = true;
                _resultOutcome = "";
                FillResult(gm, sit);
                IsVisible = true;
                UiTransition.Activate(panelRoot);
                RenderError();
                return;
            }
            if (_logOwner != sit.nemesisId) { _log.Clear(); _logOwner = sit.nemesisId ?? ""; }
            if (sit.round == 1 && sit.lastOutcome == "begun" && _log.Count > 0) _log.Clear();

            string cityName = CityNameOf(gm.Catalog, n.cityId);
            SetText(kickerText, SyndicateFormat.SitDownKicker);
            SetText(titleText, SyndicateFormat.SitDownTitle(n.displayName, cityName));
            SetText(roundText, SyndicateFormat.SitDownRoundLine(sit.round, true, n.displayName));
            SetText(openingText, SyndicateFormat.SitDownOpeningLine(n.archetypeId));
            SetText(yourLeverageText, SyndicateFormat.SitDownYourLeverageLine(sit.playerLeverage));
            SetText(theirLeverageText, SyndicateFormat.SitDownTheirLeverageLine(sit.nemesisLeverage));
            SetText(cardsText, "");
            SetResult("");
            SetText(hintText, SyndicateFormat.SitDownHint);
            _moveSelected = Clamp(_moveSelected, 0, SyndicateFormat.SitDownMoveCount - 1);
            for (int i = 0; i < SyndicateFormat.SitDownMoveCount; i++)
            {
                bool selected = i == _moveSelected;
                Text label = Get(moveTexts, i);
                SetText(label, SyndicateFormat.SitDownMoveLine(SyndicateFormat.SitDownMoveIds[i], selected));
                if (label != null) label.color = selected ? Amber : Cream;
                Button button = Get(moveButtons, i);
                if (button != null) button.interactable = true;
            }
            FillLog();
            if (confirmButton != null) confirmButton.interactable = true;
            IsVisible = true;
            UiTransition.Activate(panelRoot);
            RenderError();
        }

        /// <summary>Refresh only when the show/hide state would change (4 Hz poll).</summary>
        public void RefreshIfNeeded()
        {
            GameManager gm = GameManager.Instance;
            bool hasGame = gm != null && gm.State != null && gm.State.player != null && gm.Catalog != null && gm.Config != null;
            bool shouldShow = false;
            if (hasGame)
            {
                SitDownState sit = gm.SitDown;
                shouldShow = (_resultShowing || (sit != null && sit.active)) && !IsBlocked();
            }
            if (shouldShow == IsVisible) return;
            Refresh();
        }

        /// <summary>True while another modal screen holds the screen (minigame, dialogue, cycle report, away digest, crisis, ending).</summary>
        public bool IsBlocked()
        {
            if (MinigameDirector.IsActive) return true;
            DialogueRunner[] runners = FindObjectsByType<DialogueRunner>(FindObjectsInactive.Include);
            for (int i = 0; i < runners.Length; i++)
            {
                if (runners[i] != null && runners[i].isActiveAndEnabled && runners[i].IsOpen) return true;
            }
            MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
            for (int i = 0; i < all.Length; i++)
            {
                IWorldReportView view = all[i] as IWorldReportView;
                if (view != null && view.IsVisible) return true;
            }
            AwayDigestUI[] digests = FindObjectsByType<AwayDigestUI>(FindObjectsInactive.Include);
            for (int i = 0; i < digests.Length; i++)
            {
                if (digests[i] != null && digests[i].IsShowing) return true;
            }
            CrisisModalUI[] crises = FindObjectsByType<CrisisModalUI>(FindObjectsInactive.Include);
            for (int i = 0; i < crises.Length; i++)
            {
                if (crises[i] != null && crises[i].IsVisible) return true;
            }
            EndingUI[] endings = FindObjectsByType<EndingUI>(FindObjectsInactive.Include);
            for (int i = 0; i < endings.Length; i++)
            {
                if (endings[i] != null && endings[i].IsVisible) return true;
            }
            return false;
        }

        /// <summary>Programmatic wiring (prefab builder / tests) for every SITDOWN_Panel node.</summary>
        public void Wire(GameObject panel, Text kicker, Text title, Text round, Text opening,
            Text yourLeverage, Text theirLeverage, Text cards, Button[] moves, Text[] moveLabels,
            Text[] log, Text result, Text hint, Text error = null, Button confirm = null)
        {
            panelRoot = panel;
            kickerText = kicker;
            titleText = title;
            roundText = round;
            openingText = opening;
            yourLeverageText = yourLeverage;
            theirLeverageText = theirLeverage;
            cardsText = cards;
            moveButtons = moves ?? new Button[0];
            moveTexts = moveLabels ?? new Text[0];
            logTexts = log ?? new Text[0];
            resultText = result;
            hintText = hint;
            errorText = error;
            confirmButton = confirm;
            BindButtons();
            ApplyStaticText();
            if (!IsVisible) UiTransition.Deactivate(panelRoot);
        }

        // ------------------------------------------------------------------ events

        private void HandleStateReplaced()
        {
            LastError = "";
            _resultShowing = false;
            _resultOutcome = "";
            _log.Clear();
            _logOwner = "";
            _moveSelected = 0;
            Refresh();
        }

        private void HandleWorldEvent(WorldEvent evt)
        {
            if (!IsVisible || evt == null) return;
            Refresh();
        }

        private void HandleRunEnded(string outcome, string reason)
        {
            if (!IsVisible) return;
            Refresh();
        }

        // ------------------------------------------------------------------ internals

        private void FillResult(GameManager gm, SitDownState sit)
        {
            string outcome = _resultOutcome ?? "";
            string nemesisId = sit != null ? (sit.nemesisId ?? "") : "";
            NemesisState n = string.IsNullOrEmpty(nemesisId) ? null : gm.FindNemesis(nemesisId);
            string name = n != null ? (n.displayName ?? "") : "";
            string cityName = n != null ? CityNameOf(gm.Catalog, n.cityId) : "";
            SetText(kickerText, SyndicateFormat.SitDownKicker);
            SetText(titleText, SyndicateFormat.SitDownTitle(name, cityName));
            SetText(openingText, "");
            SetText(cardsText, "");
            SetText(yourLeverageText, sit != null ? SyndicateFormat.SitDownYourLeverageLine(sit.playerLeverage) : "");
            SetText(theirLeverageText, sit != null ? SyndicateFormat.SitDownTheirLeverageLine(sit.nemesisLeverage) : "");

            if (outcome.Length == 0)
            {
                // No opponent (defeated mid-sit-down) or unknown outcome: message + close on confirm.
                SetText(roundText, "");
                SetResult(SyndicateFormat.SitDownNoOpponentLine);
                SetText(hintText, SyndicateFormat.SitDownResultHint);
                DisableMoves();
                FillLog();
                return;
            }

            int round = sit != null ? sit.round : 1;
            SetText(roundText, outcome == "breakdown" ? SyndicateFormat.SitDownDeadlockLine : SyndicateFormat.SitDownRoundLine(round, true, name));
            string line = SyndicateFormat.SitDownOutcomeLine(outcome, name);
            string detail = SyndicateFormat.SitDownOutcomeDetail(outcome, gm.Config.sitDownTributeDirty, gm.Config.sitDownTruceTicks, gm.Config.sitDownBreakdownGrudge);
            string banner = line.Length == 0 ? detail : (detail.Length == 0 ? line : line + "\n" + detail);
            if (banner.Length == 0) banner = SyndicateFormat.SitDownOutcomeLine("walk_out", name);
            SetResult(banner);
            SetText(hintText, SyndicateFormat.SitDownResultHint);
            DisableMoves();
            FillLog();
        }

        private void FillLog()
        {
            if (logTexts == null) return;
            int capacity = logTexts.Length;
            int visible = _log.Count < capacity ? _log.Count : capacity;
            int start = _log.Count - visible;
            for (int i = 0; i < capacity; i++)
            {
                string line = i < visible ? _log[start + i] : "";
                SetText(logTexts[i], line);
                if (logTexts[i] != null) SetActiveSafe(logTexts[i].gameObject, line.Length > 0);
            }
        }

        private void DisableMoves()
        {
            if (moveButtons != null)
            {
                for (int i = 0; i < moveButtons.Length; i++) if (moveButtons[i] != null) moveButtons[i].interactable = false;
            }
            if (confirmButton != null) confirmButton.interactable = false;
        }

        private void TrimLog()
        {
            int capacity = logTexts != null && logTexts.Length > 0 ? logTexts.Length : 5;
            while (_log.Count > capacity) _log.RemoveAt(0);
        }

        private void SetResult(string text)
        {
            ResultText = text ?? "";
            SetText(resultText, ResultText);
            if (resultText != null) SetActiveSafe(resultText.gameObject, ResultText.Length > 0);
        }

        private void Hide()
        {
            IsVisible = false;
            UiTransition.Deactivate(panelRoot);
        }

        private void ApplyStaticText()
        {
            SetText(kickerText, SyndicateFormat.SitDownKicker);
            if (!_resultShowing)
            {
                SetText(hintText, SyndicateFormat.SitDownHint);
            }
        }

        private void RenderError()
        {
            SetText(errorText, LastError);
            if (errorText != null)
            {
                errorText.color = Red;
                SetActiveSafe(errorText.gameObject, LastError.Length > 0);
            }
        }

        private void SetError(string coreError)
        {
            LastError = WarRoomFormat.ErrorLine(coreError);
            RenderError();
        }

        private string CityNameOf(WorldCatalog catalog, string cityId)
        {
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }

        private void BindButtons()
        {
            // Idempotent (RemoveListener before AddListener): OnEnable, Start and Wire all call it.
            _buttonsBound = true;
            if (moveButtons != null)
            {
                if (_moveActions == null || _moveActions.Length < moveButtons.Length) _moveActions = new UnityAction[moveButtons.Length];
                for (int i = 0; i < moveButtons.Length; i++)
                {
                    Button b = moveButtons[i];
                    if (b == null) continue;
                    if (_moveActions[i] == null) { int move = i; _moveActions[i] = () => OnMoveClicked(move); }
                    b.onClick.RemoveListener(_moveActions[i]);
                    b.onClick.AddListener(_moveActions[i]);
                }
            }
            if (confirmButton != null)
            {
                if (_confirmAction == null) _confirmAction = OnConfirmClicked;
                confirmButton.onClick.RemoveListener(_confirmAction);
                confirmButton.onClick.AddListener(_confirmAction);
            }
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (moveButtons != null && _moveActions != null)
            {
                for (int i = 0; i < moveButtons.Length && i < _moveActions.Length; i++) Unbind(moveButtons[i], _moveActions[i]);
            }
            Unbind(confirmButton, _confirmAction);
        }

        private static void Unbind(Button button, UnityAction action)
        {
            if (button != null && action != null) button.onClick.RemoveListener(action);
        }

        private void OnMoveClicked(int index)
        {
            if (_resultShowing) { CloseResult(); return; }
            SelectMove(index);
        }

        private void OnConfirmClicked()
        {
            ConfirmMove();
        }

        private static T Get<T>(T[] array, int index) where T : class
        {
            if (array == null || index < 0 || index >= array.Length) return null;
            return array[index];
        }

        private static int Clamp(int value, int min, int max)
        {
            if (max < min) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        private void WarnMissingRefsOnce()
        {
            if (_warnedMissingRefs) return;
            _warnedMissingRefs = true;
            string missing = "";
            if (panelRoot == null) missing += " panelRoot";
            if (titleText == null) missing += " titleText";
            if (roundText == null) missing += " roundText";
            if (moveButtons == null || moveButtons.Length < SyndicateFormat.SitDownMoveCount) missing += " moveButtons[6]";
            if (resultText == null) missing += " resultText";
            if (missing.Length > 0)
            {
                Debug.LogWarning("SitDownUI: unassigned serialized field(s):" + missing + ". Those parts will be skipped.");
            }
        }
    }
}
