using System;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// L9 ending screen (docs/narrative/hud-spec.md section 23.5): ENDING_Panel with the four
    /// L9 ending ids (RunOutcomes.EndingUntouchable / EndingKingpin / EndingFall / EndingGhost).
    ///
    /// Not a collision with RunOutcomeUI: OutcomeFormat.Title returns "" for the four ending
    /// ids, so RunOutcomeUI hides itself for them and only shows Won / Lost. EndingUI owns the
    /// ending ids, draws above RunOutcomeUI, and hides again when the run resets (OnStateReplaced
    /// / NewGame).
    ///
    /// Shown while RunOutcomes.IsEnding(GameManager.RunOutcome) and no other blocking overlay
    /// (minigame, open dialogue, cycle report, away digest) is up; refreshed on
    /// GameEvents.OnRunEnded, OnStateReplaced and a 4 Hz poll. Copy comes from SyndicateFormat
    /// (kicker, title, tagline, epilogue, stats). The only action is Return to the title:
    /// GameManager.NewGame() + the scene's TitleScreenUI.Show() (when one exists).
    ///
    /// Legacy uGUI Text/Button only. Serialized nodes (hud-spec names): panelRoot (ENDING_Panel),
    /// kickerText (ENDING_Kicker), titleText (ENDING_Title), taglineText (ENDING_Tagline),
    /// epilogueText (ENDING_Epilogue), statsText (ENDING_Stats), returnButton (ENDING_Return),
    /// hintText (ENDING_Hint). No WorldState writes.
    /// </summary>
    public sealed class EndingUI : MonoBehaviour
    {
        /// <summary>Poll interval (unscaled seconds) used to notice an ending or a blocker change.</summary>
        public const float PollSeconds = 0.25f;

        [Header("Panel (ENDING_Panel, hidden by default)")]
        [Tooltip("ENDING_Panel: the full-screen dimmer + ENDING_Frame parent. Toggled with SetActive.")]
        [SerializeField] private GameObject panelRoot;

        [Header("Content")]
        [Tooltip("ENDING_Kicker: \"ENDING · RICO CONVICTION\" / \"ENDING · BEAT THE CASE\" / \"ENDING · CLEAN GETAWAY\" / \"ENDING · GHOST\".")]
        [SerializeField] private Text kickerText;
        [Tooltip("ENDING_Title: \"The Iron Don\" / \"The Legitimate Tycoon\" / \"King of Ashes\" / \"The Ghost\".")]
        [SerializeField] private Text titleText;
        [Tooltip("ENDING_Tagline: section 4.1 tagline.")]
        [SerializeField] private Text taglineText;
        [Tooltip("ENDING_Epilogue: 2-3 lines, wrap.")]
        [SerializeField] private Text epilogueText;
        [Tooltip("ENDING_Stats: \"Day 214 · 8 cities · $412,000 dirty earned · case file 62%\".")]
        [SerializeField] private Text statsText;
        [Tooltip("ENDING_Return: Button labelled \"Return to the title\".")]
        [SerializeField] private Button returnButton;
        [Tooltip("ENDING_Hint: \"[Enter] Return to title\".")]
        [SerializeField] private Text hintText;

        // hud-spec 21 palette
        private static readonly Color Cream = new Color(0.94510f, 0.92549f, 0.87843f, 1f); // #F1ECE0
        private static readonly Color Amber = new Color(0.94902f, 0.72157f, 0.29412f, 1f); // #F2B84B
        private static readonly Color Red = new Color(1f, 0.60392f, 0.54902f, 1f);         // #FF9A8C

        private UnityAction _returnAction;
        private bool _buttonsBound;
        private bool _warnedMissingRefs;
        private float _nextPollTime;
        private string _endingId = "";

        /// <summary>True while the ending panel is showing.</summary>
        public bool IsVisible { get; private set; }

        /// <summary>The ending id on screen (one of SyndicateFormat.EndingIds; "" when hidden).</summary>
        public string CurrentEndingId { get { return IsVisible ? _endingId : ""; } }

        /// <summary>True when the last ReturnToTitle call reached a scene TitleScreenUI.Show().</summary>
        public bool TitleShownOnReturn { get; private set; }

        /// <summary>Set by tests to observe ReturnToTitle without a scene title screen; still calls it after GameManager.NewGame().</summary>
        public static Action AfterReturnHook;

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            IsVisible = false;
            _endingId = "";
            SetActiveSafe(panelRoot, false);
        }

        private void OnEnable()
        {
            GameEvents.OnRunEnded -= HandleRunEnded;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnRunEnded += HandleRunEnded;
            GameEvents.OnStateReplaced += HandleStateReplaced;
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
            GameEvents.OnRunEnded -= HandleRunEnded;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            UnbindButtons();
            IsVisible = false;
            _endingId = "";
            SetActiveSafe(panelRoot, false);
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            // Legacy Input Manager enabled (Active Input Handling = Old or Both). Under New-only
            // this is compiled out: use the ENDING_Return button or ReturnToTitle().
            if (IsVisible && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)))
            {
                ReturnToTitle();
                return;
            }
#endif
            float now = Time.unscaledTime;
            if (now < _nextPollTime) return;
            _nextPollTime = now + PollSeconds;
            RefreshIfNeeded();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Re-reads GameManager.RunOutcome: shows the ending panel when the run ended in one of the
        /// four ending ids and no blocking overlay is up; hides it otherwise (Won/Lost/InProgress
        /// stay with RunOutcomeUI).
        /// </summary>
        public void Refresh()
        {
            ApplyStaticText();
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null || gm.Config == null)
            {
                Hide();
                return;
            }
            string outcome = gm.RunOutcome ?? "";
            if (!RunOutcomes.IsEnding(outcome) || IsBlocked())
            {
                Hide();
                return;
            }
            _endingId = outcome;
            Fill(gm, outcome);
            IsVisible = true;
            SetActiveSafe(panelRoot, true);
        }

        /// <summary>Refresh only when the ending / visibility would change (4 Hz poll).</summary>
        public void RefreshIfNeeded()
        {
            GameManager gm = GameManager.Instance;
            bool hasGame = gm != null && gm.State != null && gm.State.player != null && gm.Catalog != null && gm.Config != null;
            string outcome = hasGame ? (gm.RunOutcome ?? "") : "";
            bool shouldShow = hasGame && RunOutcomes.IsEnding(outcome) && !IsBlocked();
            if (shouldShow == IsVisible && (!shouldShow || outcome == _endingId)) return;
            Refresh();
        }

        /// <summary>True while another overlay holds the screen (minigame, dialogue, cycle report, away digest). The ending panel draws above crisis / sit-down panels.</summary>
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
            return false;
        }

        /// <summary>
        /// ENDING_Return / [Enter]: resets the run with GameManager.NewGame() (the StateReplaced
        /// event hides this panel) and shows the scene's TitleScreenUI when one exists. Never
        /// throws when no manager / no title screen is present.
        /// </summary>
        public void ReturnToTitle()
        {
            TitleShownOnReturn = false;
            GameManager gm = GameManager.Instance;
            if (gm != null) gm.NewGame();
            Hide();
            TitleScreenUI[] titles = FindObjectsByType<TitleScreenUI>(FindObjectsInactive.Include);
            for (int i = 0; i < titles.Length; i++)
            {
                if (titles[i] == null) continue;
                titles[i].Show();
                if (titles[i].IsShown) TitleShownOnReturn = true;
                break;
            }
            Action hook = AfterReturnHook;
            if (hook != null) hook();
        }

        /// <summary>Programmatic wiring (prefab builder / tests) for every ENDING_Panel node.</summary>
        public void Wire(GameObject panel, Text kicker, Text title, Text tagline, Text epilogue, Text stats, Button returnBtn, Text hint)
        {
            panelRoot = panel;
            kickerText = kicker;
            titleText = title;
            taglineText = tagline;
            epilogueText = epilogue;
            statsText = stats;
            returnButton = returnBtn;
            hintText = hint;
            BindButtons();
            ApplyStaticText();
            if (!IsVisible) SetActiveSafe(panelRoot, false);
        }

        // ------------------------------------------------------------------ events

        private void HandleStateReplaced()
        {
            Refresh();
        }

        private void HandleRunEnded(string outcome, string reason)
        {
            Refresh();
        }

        // ------------------------------------------------------------------ internals

        private void Fill(GameManager gm, string outcome)
        {
            SetText(kickerText, SyndicateFormat.EndingKicker(outcome));
            SetText(titleText, SyndicateFormat.EndingTitle(outcome));
            SetText(taglineText, SyndicateFormat.EndingTagline(outcome));
            SetText(epilogueText, SyndicateFormat.EndingEpilogue(outcome));
            BalanceConfig cfg = gm.Config;
            PlayerProgress player = gm.State.player;
            int day = GameClock.DayOf(gm.State.tickIndex, cfg);
            int cities = CountControlledCities(gm.State);
            int dirtyEarned = (int)Math.Min(int.MaxValue, Math.Max(0L, player.totalDirtyEarned));
            int capacity = EvidenceCapacity(cfg);
            SetText(statsText, SyndicateFormat.EndingStatsLine(day, cities, dirtyEarned, gm.CaseWeight, capacity));
            if (titleText != null)
            {
                titleText.color = outcome == SyndicateFormat.EndingFall ? Red : (outcome == SyndicateFormat.EndingUntouchable ? Cream : Amber);
            }
        }

        private static int CountControlledCities(WorldState state)
        {
            if (state == null || state.cities == null) return 0;
            int count = 0;
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState c = state.cities[i];
                if (c != null && c.ownerFactionId == OwnerIds.Player) count++;
            }
            return count;
        }

        private static int EvidenceCapacity(BalanceConfig cfg)
        {
            if (cfg == null || cfg.evidenceWeights == null || cfg.evidenceWeights.Count == 0) return SyndicateFormat.CaseTotalWeight;
            int sum = 0;
            for (int i = 0; i < cfg.evidenceWeights.Count; i++) if (cfg.evidenceWeights[i] > 0) sum += cfg.evidenceWeights[i];
            return sum > 0 ? sum : SyndicateFormat.CaseTotalWeight;
        }

        private void Hide()
        {
            IsVisible = false;
            _endingId = "";
            SetActiveSafe(panelRoot, false);
        }

        private void ApplyStaticText()
        {
            SetText(hintText, SyndicateFormat.EndingHint);
        }

        private void BindButtons()
        {
            // Idempotent (RemoveListener before AddListener): OnEnable, Start and Wire all call it.
            _buttonsBound = true;
            if (returnButton == null) return;
            if (_returnAction == null) _returnAction = OnReturnClicked;
            returnButton.onClick.RemoveListener(_returnAction);
            returnButton.onClick.AddListener(_returnAction);
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (returnButton != null && _returnAction != null) returnButton.onClick.RemoveListener(_returnAction);
        }

        private void OnReturnClicked() { ReturnToTitle(); }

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
            if (kickerText == null) missing += " kickerText";
            if (titleText == null) missing += " titleText";
            if (epilogueText == null) missing += " epilogueText";
            if (returnButton == null) missing += " returnButton";
            if (missing.Length > 0)
            {
                Debug.LogWarning("EndingUI: unassigned serialized field(s):" + missing + ". Those parts will be skipped.");
            }
        }
    }
}
