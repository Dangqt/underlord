using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Optional auto-pickup seam for the away digest. Any component assigned to
    /// AwayDigestUI.digestSource that implements this interface supplies the pending catch-up
    /// summary once (CoreHost / a save adapter / a test double). GameManager does not expose the
    /// last SaveLoadResult (see hud-spec.md § 13), so this interface and the public
    /// Show(ticks, events) / Show(SaveLoadResult) methods are how the digest is fed.
    /// </summary>
    public interface IAwayDigestSource
    {
        bool TryGetPendingDigest(out int ticks, out IReadOnlyList<WorldEvent> events);
    }

    /// <summary>
    /// "While you were away…" digest (T-031; plan.html §03 "first thing shown on load after
    /// catch-up: a short digest of what rivals and your underlings did"). Legacy uGUI Text/Button
    /// only, no TextMeshPro. No gameplay logic: it only formats ticks/events that Core or a save
    /// adapter hands it.
    ///
    /// Entry points:
    ///   Show(int ticks, IReadOnlyList&lt;WorldEvent&gt; events)  - primary public API (newest first shown,
    ///        up to 8 rows; hides itself when ticks &lt;= 0 and no events).
    ///   Show(SaveLoadResult result)                - convenience for LoadGame callers
    ///        (uses result.catchUpTicks / result.catchUpEvents; hides when the load failed or
    ///        nothing was missed).
    ///   Dismiss() / IsShowing
    ///   Auto-pickup (Start and GameEvents.OnStateReplaced): an explicit serialized
    ///        `digestSource` (MonoBehaviour implementing IAwayDigestSource) takes precedence;
    ///        otherwise the built-in source GameManager.Instance.LastLoad is read - when that
    ///        load succeeded and caught up ticks or logged events, Show(lastLoad) runs once per
    ///        SaveLoadResult object (tracked by reference in _lastHandledLoad, so an unrelated
    ///        OnStateReplaced never re-shows the same load). A failed or zero-catch-up load
    ///        leaves the digest hidden; NewGame clears LastLoad and dismisses a digest that was
    ///        auto-shown from a load.
    ///
    /// Dismiss: Continue button (AWAY_Continue, listener bound per instance in OnEnable / removed
    /// in OnDisable), or Enter / KeypadEnter / Space / Esc while showing (legacy Input inside
    /// `#if ENABLE_LEGACY_INPUT_MANAGER`, i.e. Old or Both; compiled out under New-only).
    /// OnDisable hides the panel.
    /// Null refs / null GameManager: one warning at Start, then those parts no-op (formatting
    /// falls back to new BalanceConfig() defaults when no GameManager exists).
    ///
    /// Compile/run not yet verified in PlayMode by this author.
    /// </summary>
    public sealed class AwayDigestUI : MonoBehaviour
    {
        [Header("Panel")]
        [Tooltip("AWAY_Panel. Hidden until Show(...) is called with ticks or events.")]
        [SerializeField] private GameObject panelRoot;

        [Header("Content")]
        [SerializeField] private Text titleText;          // AWAY_Title ("While you were away…")
        [SerializeField] private Text ticksText;          // AWAY_Ticks ("N ticks passed")
        [SerializeField] private Text[] feedRows;         // AWAY_Feed/AWAY_Row_1..8 (newest at index 0)
        [SerializeField] private Button continueButton;   // AWAY_Continue
        [SerializeField] private Text hintText;           // AWAY_Hint (optional, "[Enter] Continue")

        [Header("Auto-pickup (optional)")]
        [Tooltip("Optional component implementing IAwayDigestSource; polled once on Start.")]
        [SerializeField] private MonoBehaviour digestSource;

        private UnityAction _continueAction;
        private SaveLoadResult _lastHandledLoad;
        private bool _shownByAutoPickup;
        private bool _buttonBound;
        private bool _warnedMissingRefs;

        /// <summary>True while the digest panel is visible.</summary>
        public bool IsShowing { get; private set; }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            GameEvents.OnStateReplaced += HandleStateReplaced;
            BindButton();
            ApplyStaticText();
            if (!IsShowing) SetActiveSafe(panelRoot, false);
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            BindButton();
            ApplyStaticText();
            if (!IsShowing) SetActiveSafe(panelRoot, false);
            // Covers CoreHost.Start(): LoadGame already ran and stored GameManager.LastLoad
            // before this HUD's Start (Start order between scene objects is undefined).
            TryAutoShow();
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            UnbindButton();
            IsShowing = false;
            _shownByAutoPickup = false;
            SetActiveSafe(panelRoot, false);
        }

        private void HandleStateReplaced()
        {
            // LoadGame raises OnStateReplaced after storing LastLoad; NewGame clears LastLoad
            // (and raises it with a fresh InProgress state).
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.LastLoad == null)
            {
                // New game / no load: drop a digest that was auto-shown from a previous load.
                DismissAutoShown();
                return;
            }
            TryAutoShow();
        }

        private static bool BootPendingOrPlaying()
        {
            if (BootSplashUI.Enabled && !Application.isBatchMode && !BootSplashUI.BootedThisSession) return true;
            BootSplashUI[] boots = FindObjectsByType<BootSplashUI>(FindObjectsInactive.Include);
            for (int i = 0; i < boots.Length; i++) if (boots[i] != null && (boots[i].IsVisible || boots[i].IsPlaying)) return true;
            return false;
        }

        private static bool AnyTitleShown()
        {
            TitleScreenUI[] titles = FindObjectsByType<TitleScreenUI>(FindObjectsInactive.Include);
            for (int i = 0; i < titles.Length; i++) if (titles[i] != null && titles[i].IsVisible) return true;
            return false;
        }

        /// <summary>Dismisses a digest that came from auto-pickup (never one shown by an explicit Show call).</summary>
        private void DismissAutoShown()
        {
            if (IsShowing && _shownByAutoPickup) Dismiss();
        }

        private void Update()
        {
            if (!IsShowing) return;
#if ENABLE_LEGACY_INPUT_MANAGER
            // Legacy Input Manager enabled (Active Input Handling = Old or Both). Under New-only
            // this is compiled out: dismiss through the Continue button or Dismiss().
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
            {
                Dismiss();
            }
#endif
        }

        private void BindButton()
        {
            if (_buttonBound || continueButton == null) return;
            if (_continueAction == null) _continueAction = OnContinueClicked;
            continueButton.onClick.RemoveListener(_continueAction);
            continueButton.onClick.AddListener(_continueAction);
            _buttonBound = true;
        }

        private void UnbindButton()
        {
            if (!_buttonBound) return;
            _buttonBound = false;
            if (continueButton != null && _continueAction != null) continueButton.onClick.RemoveListener(_continueAction);
        }

        private void OnContinueClicked()
        {
            if (IsShowing) Dismiss();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Shows the digest for `ticks` offline ticks and the events logged in that window
        /// (oldest first, as in SaveLoadResult.catchUpEvents; the newest rows are shown first).
        /// With ticks &lt;= 0 and no events it hides the panel instead (nothing was missed).
        /// </summary>
        public void Show(int ticks, IReadOnlyList<WorldEvent> events)
        {
            _shownByAutoPickup = false;
            int eventCount = events != null ? events.Count : 0;
            if (!DigestFormat.ShouldShow(ticks, eventCount))
            {
                Dismiss();
                return;
            }

            GameManager manager = GameManager.Instance;
            BalanceConfig config = manager != null ? manager.Config : null;
            if (config == null) config = new BalanceConfig(); // formatting fallback only; no gameplay use

            IsShowing = true;
            SetActiveSafe(panelRoot, true);
            ApplyStaticText();

            if (ticksText != null)
            {
                string ticksLine = DigestFormat.TicksLine(ticks);
                if (ticksText.text != ticksLine) ticksText.text = ticksLine;
                SetActiveSafe(ticksText.gameObject, ticksLine.Length > 0);
            }

            int rowCount = feedRows != null ? feedRows.Length : 0;
            List<string> lines = DigestFormat.BuildFeed(events, config, rowCount);
            bool empty = lines.Count == 0;
            for (int i = 0; i < rowCount; i++)
            {
                Text row = feedRows[i];
                if (row == null) continue;
                string text;
                if (empty) text = i == 0 ? DigestFormat.EmptyEventsLine : "";
                else text = i < lines.Count ? lines[i] : "";
                if (row.text != text) row.text = text;
                SetActiveSafe(row.gameObject, text.Length > 0);
            }
        }

        /// <summary>
        /// Convenience overload for a GameManager.LoadGame result: shows result.catchUpTicks /
        /// result.catchUpEvents; hides the digest when the load failed or nothing was missed.
        /// </summary>
        public void Show(SaveLoadResult result)
        {
            if (result == null || !result.success)
            {
                Dismiss();
                return;
            }
            Show(result.catchUpTicks, result.catchUpEvents);
        }

        /// <summary>Hides the digest panel.</summary>
        public void Dismiss()
        {
            IsShowing = false;
            _shownByAutoPickup = false;
            SetActiveSafe(panelRoot, false);
        }

        // ------------------------------------------------------------------ internals

        /// <summary>
        /// Explicit source first, then the built-in GameManager.Instance.LastLoad. Each
        /// SaveLoadResult object is handled at most once (_lastHandledLoad); a failed load or one
        /// with nothing missed stays hidden.
        /// </summary>
        private void TryAutoShow()
        {
            // Main menu hygiene: never auto-open the away digest over the Title screen. CoreHost.Start() auto-loads
            // the last save at boot, which gives GameManager.LastLoad a catch-up digest; showing it on top of the
            // title buried the main menu. It stays hidden until a load happens after the title is dismissed.
            // Also skips while the boot splash / title / any modal owns the screen: the digest from the boot auto-load
            // must not pop over the main menu.
            if (AnyTitleShown() || BootPendingOrPlaying() || UIScreenRules.WorldInputBlocked) return;

            GameManager gm = GameManager.Instance;
            SaveLoadResult load = gm != null ? gm.LastLoad : null;

            // 1. Explicit source (scene adapter / test double) takes precedence.
            if (digestSource != null)
            {
                IAwayDigestSource source = digestSource as IAwayDigestSource;
                if (source != null)
                {
                    int ticks;
                    IReadOnlyList<WorldEvent> events;
                    if (source.TryGetPendingDigest(out ticks, out events))
                    {
                        _lastHandledLoad = load; // the explicit result covers the current LastLoad
                        Show(ticks, events);
                        if (IsShowing) _shownByAutoPickup = true;
                        return;
                    }
                }
            }

            // 2. Built-in: the most recent GameManager.LoadGame result (survives CoreHost.Start()).
            if (load == null)
            {
                DismissAutoShown();
                return;
            }
            if (ReferenceEquals(load, _lastHandledLoad)) return; // same result already handled
            _lastHandledLoad = load;

            int eventCount = load.catchUpEvents != null ? load.catchUpEvents.Count : 0;
            bool showable = load.success && (load.catchUpTicks > 0 || eventCount > 0);
            if (!showable)
            {
                // A new failed or zero-catch-up load (or NewGame) supersedes an auto-shown digest.
                DismissAutoShown();
                return;
            }

            Show(load);
            if (IsShowing) _shownByAutoPickup = true;
        }

        private void ApplyStaticText()
        {
            if (titleText != null && titleText.text != DigestFormat.Title) titleText.text = DigestFormat.Title;
            if (hintText != null && hintText.text != DigestFormat.Hint) hintText.text = DigestFormat.Hint;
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
            if (ticksText == null) missing += " ticksText";
            if (feedRows == null || feedRows.Length == 0) missing += " feedRows";
            if (continueButton == null) missing += " continueButton";

            if (missing.Length > 0)
            {
                Debug.LogWarning("AwayDigestUI: unassigned serialized field(s):" + missing + ". Those parts will be skipped.");
            }
        }
    }
}
