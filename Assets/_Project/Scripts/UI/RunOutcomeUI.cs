using Underlord.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Win/Lose screen (T-038; plan.html §08 M3 "reach $1,000 clean by Day 7 → Win screen.
    /// Miss twice → Lose screen", M7 "lose every city → Lose screen"). Legacy uGUI Text/Button
    /// only, no TextMeshPro. Read-only over Core: shows GameManager.RunOutcome /
    /// RunOutcomeReason, never writes WorldState; the only action is New game →
    /// GameManager.NewGame() (and optional Quit → Application.Quit()).
    ///
    /// Shown when GameManager.Instance.RunOutcome is RunOutcomes.Won ("YOU WON") or
    /// RunOutcomes.Lost ("GAME OVER"):
    ///   - GameEvents.OnRunEnded(outcome, reason) (raised when the run ends this tick, on a
    ///     RefreshCityControl that ends it, and once during the load/new-game refresh when the
    ///     state is already over);
    ///   - Start / GameEvents.OnStateReplaced read RunOutcome + RunOutcomeReason directly, so a
    ///     loaded finished run shows immediately and a NewGame (InProgress) hides the panel.
    /// Modal: not dismissible by Esc/click; New game button, New game() or the N key
    /// (legacy Input inside `#if ENABLE_LEGACY_INPUT_MANAGER`: Active Input Handling = Old or
    /// Both; compiled out under New-only - use the button or NewGame()).
    ///
    /// Stats summary is read from State.player (cleanCash, dirtyCash, tributesPaid,
    /// capturedCityIds.Count, strikes) and GameClock.DayOf(tickIndex, Config), formatted by the
    /// engine-free OutcomeFormat. Outcome is always written as words ("YOU WON" / "GAME OVER"),
    /// never colour alone. Null GameManager / null refs: one warning at Start, then those parts
    /// no-op (no throws).
    ///
    /// Compile/run not yet verified in PlayMode by this author.
    /// </summary>
    public sealed class RunOutcomeUI : MonoBehaviour
    {
        [Header("Panel")]
        [Tooltip("RUNOUTCOME_Panel. Hidden in Start; shown when RunOutcome is Won or Lost.")]
        [SerializeField] private GameObject panelRoot;

        [Header("Content")]
        [SerializeField] private Text titleText;        // RUNOUTCOME_Title ("YOU WON" / "GAME OVER")
        [SerializeField] private Text reasonText;       // RUNOUTCOME_Reason (RunOutcomeReason)
        [SerializeField] private Text statsText;        // RUNOUTCOME_Stats (3 lines, OutcomeFormat.StatsText)
        [SerializeField] private Button newGameButton;  // RUNOUTCOME_NewGame -> GameManager.NewGame()
        [SerializeField] private Button quitButton;     // RUNOUTCOME_Quit (optional) -> Application.Quit()
        [SerializeField] private Text hintText;         // RUNOUTCOME_Hint (optional, "[N] New game")

        [Header("Title colours (the title text carries the outcome too)")]
        [SerializeField] private Color wonTitleColor = new Color(1f, 0.82353f, 0.47843f, 1f);    // #FFD27A
        [SerializeField] private Color lostTitleColor = new Color(0.92549f, 0.54118f, 0.48235f, 1f); // #EC8A7B

        private UnityAction _newGameAction;
        private UnityAction _quitAction;
        private bool _buttonsBound;
        private bool _subscribed;
        private bool _warnedMissingRefs;

        /// <summary>True while the Win/Lose panel is visible.</summary>
        public bool IsShowing { get; private set; }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            Subscribe();
            BindButtons();
            ApplyStaticText();
            Sync();
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            Subscribe();
            BindButtons();
            ApplyStaticText();
            Sync();
        }

        private void OnDisable()
        {
            Unsubscribe();
            UnbindButtons();
            IsShowing = false;
            SetActiveSafe(panelRoot, false);
        }

        private void Update()
        {
            if (!IsShowing) return;
#if ENABLE_LEGACY_INPUT_MANAGER
            // Legacy Input Manager enabled (Active Input Handling = Old or Both). Under New-only
            // this is compiled out: use the New game button or NewGame().
            if (Input.GetKeyDown(KeyCode.N)) NewGame();
#endif
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            GameEvents.OnRunEnded += HandleRunEnded;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            GameEvents.OnRunEnded -= HandleRunEnded;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            _subscribed = false;
        }

        private void BindButtons()
        {
            if (_buttonsBound) return;
            if (newGameButton != null)
            {
                if (_newGameAction == null) _newGameAction = OnNewGameClicked;
                newGameButton.onClick.RemoveListener(_newGameAction);
                newGameButton.onClick.AddListener(_newGameAction);
            }
            if (quitButton != null)
            {
                if (_quitAction == null) _quitAction = OnQuitClicked;
                quitButton.onClick.RemoveListener(_quitAction);
                quitButton.onClick.AddListener(_quitAction);
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (newGameButton != null && _newGameAction != null) newGameButton.onClick.RemoveListener(_newGameAction);
            if (quitButton != null && _quitAction != null) quitButton.onClick.RemoveListener(_quitAction);
        }

        private void OnNewGameClicked()
        {
            NewGame();
        }

        private void OnQuitClicked()
        {
            QuitGame();
        }

        // ------------------------------------------------------------------ events

        private void HandleRunEnded(string outcome, string reason)
        {
            if (RunOutcomes.IsOver(outcome)) Present(outcome, reason);
            else Sync();
        }

        private void HandleStateReplaced()
        {
            // New game / load: re-read RunOutcome (a loaded finished run shows here; NewGame hides).
            Sync();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Starts a fresh run through GameManager.Instance.NewGame() (which raises
        /// OnStateReplaced and clears LastLoad; the screen hides because the outcome resets to
        /// InProgress). No-op when there is no GameManager.
        /// </summary>
        public void NewGame()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null)
            {
                Hide();
                return;
            }
            gm.NewGame();
            Sync();
        }

        /// <summary>Quits the application (does nothing in the Unity Editor play mode; exits in a build).</summary>
        public void QuitGame()
        {
            Application.Quit();
        }

        /// <summary>Re-reads GameManager.Instance.RunOutcome / RunOutcomeReason and shows or hides the panel.</summary>
        public void Sync()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null)
            {
                Hide();
                return;
            }
            string outcome = gm.RunOutcome;
            if (!RunOutcomes.IsOver(outcome))
            {
                Hide();
                return;
            }
            Present(outcome, gm.RunOutcomeReason);
        }

        // ------------------------------------------------------------------ presentation

        private void Present(string outcome, string reason)
        {
            string title = OutcomeFormat.Title(outcome);
            if (title.Length == 0)
            {
                Hide();
                return;
            }

            GameManager gm = GameManager.Instance;
            IsShowing = true;
            SetActiveSafe(panelRoot, true);
            ApplyStaticText();

            if (titleText != null)
            {
                if (titleText.text != title) titleText.text = title;
                titleText.color = outcome == RunOutcomes.Won ? wonTitleColor : lostTitleColor;
            }

            if (reasonText != null)
            {
                string reasonLine = OutcomeFormat.ReasonLine(outcome, reason);
                if (reasonText.text != reasonLine) reasonText.text = reasonLine;
            }

            if (statsText != null)
            {
                string stats = "";
                BalanceConfig cfg = gm != null ? gm.Config : null;
                PlayerProgress player = gm != null && gm.State != null ? gm.State.player : null;
                if (cfg != null && player != null)
                {
                    int day = GameClock.DayOf(gm.State.tickIndex, cfg);
                    int citiesTaken = player.capturedCityIds != null ? player.capturedCityIds.Count : 0;
                    stats = OutcomeFormat.StatsText(day, player.cleanCash, player.dirtyCash, player.tributesPaid, citiesTaken, player.strikes);
                }
                if (statsText.text != stats) statsText.text = stats;
            }
        }

        private void Hide()
        {
            IsShowing = false;
            SetActiveSafe(panelRoot, false);
        }

        private void ApplyStaticText()
        {
            if (hintText != null && hintText.text != OutcomeFormat.Hint) hintText.text = OutcomeFormat.Hint;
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
            if (reasonText == null) missing += " reasonText";
            if (statsText == null) missing += " statsText";
            if (newGameButton == null) missing += " newGameButton";

            if (missing.Length > 0)
            {
                Debug.LogWarning("RunOutcomeUI: unassigned serialized field(s):" + missing + ". Those parts will be skipped.");
            }
        }
    }
}
