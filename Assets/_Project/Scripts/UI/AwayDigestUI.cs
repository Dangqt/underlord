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
    /// adapter hands it — except the decision block below, which calls the real Core verb
    /// GameManager.ResolveCrisis(0|1) when the player picks a choice.
    ///
    /// Entry points:
    ///   Show(int ticks, IReadOnlyList&lt;WorldEvent&gt; events)  - primary public API (newest first shown,
    ///        up to 8 rows; hides itself when ticks &lt;= 0 and no events).
    ///   Show(SaveLoadResult result)                - convenience for LoadGame callers
    ///        (uses result.catchUpTicks / result.catchUpEvents; hides when the load failed or
    ///        nothing was missed).
    ///   Dismiss() / IsShowing
    ///   Choose(int choiceIndex) / DecisionVisible / DecisionCrisisId / OutcomeLine / OutcomeVisible
    ///   Auto-pickup (Start and GameEvents.OnStateReplaced): an explicit serialized
    ///        `digestSource` (MonoBehaviour implementing IAwayDigestSource) takes precedence;
    ///        otherwise the built-in source GameManager.Instance.LastLoad is read - when that
    ///        load succeeded and caught up ticks or logged events, Show(lastLoad) runs once per
    ///        SaveLoadResult object (tracked by reference in _lastHandledLoad, so an unrelated
    ///        OnStateReplaced never re-shows the same load). A failed or zero-catch-up load
    ///        leaves the digest hidden; NewGame clears LastLoad and dismisses a digest that was
    ///        auto-shown from a load.
    ///
    /// IScreen (UIScreenStack): ScreenId "away_digest", Layer Meta, PausesTime, BlocksWorldInput,
    /// InputMap UI_Modal, SortOrder 0 — the same classification UIScreenRules gives the built-in
    /// panel (UIScreenRules.cs "awaydigestui"), now declared directly so legacy keys can use
    /// UIScreenStack.IsTop(this). Registered in OnEnable / unregistered in OnDisable + OnDestroy;
    /// Show() / Dismiss() call UIScreenStack.Sync(this). Time ownership stays the stack's
    /// (layer Meta = timeScale 0 policy like the World Report / Crisis modal); the digest itself
    /// never writes Time.timeScale or Cursor.
    ///
    /// Personality + decision block (runtime-built inside AWAY_Panel/AWAY_Frame — no prefab edit):
    ///   AWAY_Header            "A quiet night in Ashford." / money / rival / trouble / jail / tribute line
    ///   AWAY_Caption           "The city kept moving. One thing needs you now." (crisis pending) or
    ///                          "Nothing needs you — yet."
    ///   AWAY_Decision          900 x 178 card above Continue, only while GameManager.PendingCrisisId
    ///                          names a catalog crisis: AWAY_Decision_Kicker "A DECISION WAITS",
    ///                          AWAY_Decision_Title (crisis title), AWAY_Decision_Prompt (description),
    ///                          AWAY_Choice_A / AWAY_Choice_B pills ("[1] <label>" / "[2] <label>" from
    ///                          CrisisData, amber hover) -> GameManager.ResolveCrisis(index), then the
    ///                          card hides, AWAY_Outcome shows "Settled: <choice> — <stakes>." and the
    ///                          Core crisis_resolved row is prepended to the feed.
    ///   Feed: AWAY_Feed is moved down 24 px for Header + Caption and shortened to 344 px with 5 rows
    ///         while the decision card is up (restored to the prefab 116 / -140 offsets otherwise).
    ///
    /// Dismiss: Continue button (AWAY_Continue, listener bound per instance in OnEnable / removed
    /// in OnDisable), or Enter / KeypadEnter / Space / Esc while showing and top
    /// (legacy Input inside `#if ENABLE_LEGACY_INPUT_MANAGER`, i.e. Old or Both; compiled out
    /// under New-only). Choices: click, or 1 / 2 (same legacy gate + IsTop && !ClosedThisFrame).
    /// OnDisable hides the panel.
    /// Null refs / null GameManager: one warning at Start, then those parts no-op (formatting
    /// falls back to new BalanceConfig() defaults when no GameManager exists).
    ///
    /// Compile/run not yet verified in PlayMode by this author.
    /// </summary>
    public sealed class AwayDigestUI : MonoBehaviour, IScreen
    {
        /// <summary>UIScreenStack screen id (matches UIScreenRules.Classify("AwayDigestUI")).</summary>
        public const string ScreenIdValue = "away_digest";
        /// <summary>Sort order inside the Meta layer (was 0 on the built-in adapter — unchanged).</summary>
        public const int SortOrderValue = 0;

        // ---- runtime layout (AWAY_Frame is 980 x 820; offsets are Unity rect offsets inside it)
        public const float FeedTopWithExtras = -164f;    // was -140 in the prefab: 24 px for AWAY_Header + AWAY_Caption
        public const float FeedDefaultBottom = 116f;     // prefab offsetMin.y (8 rows)
        public const float FeedDecisionBottom = 312f;    // shortened while AWAY_Decision is up (5 rows)
        public const int DecisionVisibleRows = 5;
        public const float HeaderTop = -117f;
        public const float CaptionTop = -139f;
        public const float DecisionY = 118f;
        public const float DecisionWidth = 900f;
        public const float DecisionHeight = 178f;
        public const float ChoiceWidth = 422f;
        public const float ChoiceHeight = 46f;
        public const float ChoiceAX = 20f;
        public const float ChoiceBX = 458f;
        public const float ChoiceY = 12f;
        public const float OutcomeY = 128f;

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

        // ---- runtime-built extras (AWAY_Header / AWAY_Caption / AWAY_Decision / AWAY_Outcome)
        private bool _extrasBuilt;
        private Text _headerText;
        private Text _captionText;
        private Image _decisionRoot;
        private Text _decisionKicker;
        private Text _decisionTitle;
        private Text _decisionPrompt;
        private Image _choiceAImage;
        private Button _choiceAButton;
        private Text _choiceALabel;
        private Image _choiceBImage;
        private Button _choiceBButton;
        private Text _choiceBLabel;
        private Text _outcomeText;
        private RectTransform _feedRect;
        private UnityAction _choiceAAction;
        private UnityAction _choiceBAction;
        private bool _choicesBound;
        private bool _decisionVisible;
        private int _hoverChoice = -1;
        private CrisisData _crisis;
        private string _pendingCrisisId = "";
        private string _outcomeLine = "";
        private bool _outcomeVisible;
        private List<WorldEvent> _events = new List<WorldEvent>();
        private int _ticks;

        /// <summary>True while the digest panel is visible.</summary>
        public bool IsShowing { get; private set; }

        // ------------------------------------------------------------------ IScreen (UIScreenStack, Meta)

        public string ScreenId { get { return ScreenIdValue; } }
        public UILayer Layer { get { return UILayer.Meta; } }
        public bool IsOpen { get { return IsShowing; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return true; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
        public int SortOrder { get { return SortOrderValue; } }

        // ------------------------------------------------------------------ read-outs (tests / hosts)

        /// <summary>True while the AWAY_Decision card is up (a catalog crisis is pending and unresolved).</summary>
        public bool DecisionVisible { get { return _decisionVisible; } }
        /// <summary>Id of the crisis shown in AWAY_Decision ("" when hidden).</summary>
        public string DecisionCrisisId { get { return _pendingCrisisId ?? ""; } }
        /// <summary>Outcome line shown after Choose ("" before it / after Dismiss).</summary>
        public string OutcomeLine { get { return _outcomeLine ?? ""; } }
        /// <summary>True while AWAY_Outcome is showing the settled line.</summary>
        public bool OutcomeVisible { get { return _outcomeVisible; } }
        /// <summary>Current AWAY_Header text ("" before the first Show).</summary>
        public string HeaderLine { get { return _headerText != null ? _headerText.text : ""; } }
        /// <summary>Current AWAY_Caption text.</summary>
        public string CaptionLine { get { return _captionText != null ? _captionText.text : ""; } }
        /// <summary>Runtime-built AWAY_Decision card (null before the first Show).</summary>
        public Image DecisionRoot { get { return _decisionRoot; } }
        public Button ChoiceAButton { get { return _choiceAButton; } }
        public Button ChoiceBButton { get { return _choiceBButton; } }
        public Text ChoiceALabel { get { return _choiceALabel; } }
        public Text ChoiceBLabel { get { return _choiceBLabel; } }
        public Text OutcomeText { get { return _outcomeText; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            GameEvents.OnStateReplaced += HandleStateReplaced;
            UIScreenStack.Register(this);
            BindButton();
            ApplyStaticText();
            if (!IsShowing) UiTransition.Deactivate(panelRoot);
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            BindButton();
            ApplyStaticText();
            if (!IsShowing) UiTransition.Deactivate(panelRoot);
            // Covers CoreHost.Start(): LoadGame already ran and stored GameManager.LastLoad
            // before this HUD's Start (Start order between scene objects is undefined).
            TryAutoShow();
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            UnbindButton();
            UnbindChoices();
            IsShowing = false;
            _shownByAutoPickup = false;
            _decisionVisible = false;
            _outcomeVisible = false;
            _outcomeLine = "";
            _crisis = null;
            _pendingCrisisId = "";
            UiTransition.Deactivate(panelRoot);
            UIScreenStack.Unregister(this);
        }

        private void OnDestroy()
        {
            UIScreenStack.Unregister(this);
            UIScreenStack.Apply(false);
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
            // this is compiled out: dismiss through the Continue button or Dismiss(), and the
            // decisions through the buttons or Choose(0|1).
            if (!UIScreenStack.IsTop(this) || UIScreenStack.ClosedThisFrame) return;   // keys belong to the top screen only
            if (_decisionVisible)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) { Choose(0); return; }
                if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) { Choose(1); return; }
            }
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

        private void BindChoices()
        {
            if (_choiceAButton != null)
            {
                if (_choiceAAction == null) _choiceAAction = delegate { OnChoiceClicked(0); };
                _choiceAButton.onClick.RemoveListener(_choiceAAction);
                _choiceAButton.onClick.AddListener(_choiceAAction);
            }
            if (_choiceBButton != null)
            {
                if (_choiceBAction == null) _choiceBAction = delegate { OnChoiceClicked(1); };
                _choiceBButton.onClick.RemoveListener(_choiceBAction);
                _choiceBButton.onClick.AddListener(_choiceBAction);
            }
            _choicesBound = _choiceAButton != null || _choiceBButton != null;
        }

        private void UnbindChoices()
        {
            if (!_choicesBound) return;
            _choicesBound = false;
            if (_choiceAButton != null && _choiceAAction != null) _choiceAButton.onClick.RemoveListener(_choiceAAction);
            if (_choiceBButton != null && _choiceBAction != null) _choiceBButton.onClick.RemoveListener(_choiceBAction);
        }

        private void OnContinueClicked()
        {
            if (IsShowing) Dismiss();
        }

        private void OnChoiceClicked(int index)
        {
            Choose(index);
        }

        /// <summary>Programmatic wiring (prefab builder / tests): the six serialized nodes of the AWAY screen.</summary>
        public void Wire(GameObject panel, Text title, Text ticks, Text[] rows, Button continueBtn, Text hint)
        {
            panelRoot = panel;
            titleText = title;
            ticksText = ticks;
            feedRows = rows;
            continueButton = continueBtn;
            hintText = hint;
            BindButton();
            ApplyStaticText();
            if (!IsShowing) UiTransition.Deactivate(panelRoot);
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Shows the digest for `ticks` offline ticks and the events logged in that window
        /// (oldest first, as in SaveLoadResult.catchUpEvents; the newest rows are shown first).
        /// With ticks &lt;= 0 and no events it hides the panel instead (nothing was missed).
        /// When a catalog crisis is pending (GameManager.PendingCrisisId) the decision card is
        /// built/filled and shown; otherwise it stays hidden.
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

            _ticks = ticks;
            _events = CopyEvents(events);
            _outcomeLine = "";
            _outcomeVisible = false;

            IsShowing = true;
            UiTransition.Activate(panelRoot);
            ApplyStaticText();
            EnsureExtras();
            BindChoices();
            RefreshCrisisState(manager);
            Render(config);
            UIScreenStack.Sync(this);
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

        /// <summary>
        /// Resolves the pending crisis shown in AWAY_Decision with choice 0 (A) or 1 (B) through
        /// the real Core verb GameManager.ResolveCrisis. Returns true on success: the decision card
        /// hides, AWAY_Outcome shows the settled line, the Core crisis_resolved row is added to the
        /// feed and the copy refreshes. False (nothing changes) when the digest is not showing /
        /// not the top screen, no decision card is up, or Core refuses the resolve.
        /// </summary>
        public bool Choose(int choiceIndex)
        {
            if (!IsShowing || !_decisionVisible || _crisis == null) return false;
            if (!UIScreenStack.IsTop(this) || UIScreenStack.ClosedThisFrame) return false;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return false;
            CrisisData crisis = _crisis;
            CoreResult result = gm.ResolveCrisis(choiceIndex);
            if (!result.success) return false;

            _outcomeLine = AwayDigestFormat.OutcomeLine(crisis, choiceIndex);
            _outcomeVisible = true;
            AppendResolvedEvent(gm);
            _crisis = null;
            _pendingCrisisId = "";
            SetDecisionVisible(false);
            BalanceConfig cfg = gm.Config != null ? gm.Config : new BalanceConfig();
            Render(cfg);
            return true;
        }

        /// <summary>Hides the digest panel.</summary>
        public void Dismiss()
        {
            IsShowing = false;
            _shownByAutoPickup = false;
            _decisionVisible = false;
            _outcomeVisible = false;
            _outcomeLine = "";
            _crisis = null;
            _pendingCrisisId = "";
            _hoverChoice = -1;
            if (_decisionRoot != null) SetActiveSafe(_decisionRoot.gameObject, false);
            if (_outcomeText != null) SetActiveSafe(_outcomeText.gameObject, false);
            UiTransition.Deactivate(panelRoot);
            UIScreenStack.Sync(this);
        }

        // ------------------------------------------------------------------ internals: runtime extras

        private static List<WorldEvent> CopyEvents(IReadOnlyList<WorldEvent> events)
        {
            List<WorldEvent> copy = new List<WorldEvent>();
            if (events != null) for (int i = 0; i < events.Count; i++) copy.Add(events[i]);
            return copy;
        }

        /// <summary>Builds AWAY_Header, AWAY_Caption, AWAY_Decision (+ kicker/title/prompt/two choice pills) and AWAY_Outcome once.</summary>
        private void EnsureExtras()
        {
            if (_extrasBuilt || panelRoot == null) return;
            _extrasBuilt = true;
            Transform frame = panelRoot.transform.Find("AWAY_Frame");
            if (frame == null) frame = panelRoot.transform;

            _headerText = UiKit.MakeText(frame, AwayDigestFormat.HeaderNodeName, "", 18, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0.5f, 1f, 0.5f, 1f, 0f, HeaderTop, 900f, 24f);
            _captionText = UiKit.MakeText(frame, AwayDigestFormat.CaptionNodeName, "", 17, UiKit.Muted, false, TextAnchor.MiddleCenter,
                0.5f, 1f, 0.5f, 1f, 0f, CaptionTop, 900f, 22f);

            // ---- decision card (bottom-centre, above AWAY_Continue; hidden unless a crisis is pending)
            _decisionRoot = UiKit.MakeSizedImage(frame, AwayDigestFormat.DecisionNodeName, UiKit.Round16(), UiKit.Panel2,
                0.5f, 0f, 0.5f, 0f, 0f, DecisionY, DecisionWidth, DecisionHeight, false);
            UiKit.MakeStretchedImage(_decisionRoot.transform, AwayDigestFormat.DecisionOutlineNodeName, UiKit.Outline16(), UiKit.Amber);
            _decisionKicker = UiKit.MakeText(_decisionRoot.transform, AwayDigestFormat.DecisionKickerNodeName, AwayDigestFormat.DecisionKicker, 15, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 20f, -10f, 860f, 20f);
            _decisionTitle = UiKit.MakeText(_decisionRoot.transform, AwayDigestFormat.DecisionTitleNodeName, "", 22, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 20f, -32f, 860f, 28f);
            _decisionPrompt = UiKit.MakeText(_decisionRoot.transform, AwayDigestFormat.DecisionPromptNodeName, "", 17, UiKit.Muted, false, TextAnchor.UpperLeft,
                0f, 1f, 0f, 1f, 20f, -62f, 860f, 42f, true);

            _choiceAImage = UiKit.MakeSizedImage(_decisionRoot.transform, AwayDigestFormat.ChoiceANodeName, UiKit.Pill(), UiKit.Panel,
                0f, 0f, 0f, 0f, ChoiceAX, ChoiceY, ChoiceWidth, ChoiceHeight, true);
            _choiceAButton = _choiceAImage.gameObject.AddComponent<Button>();
            _choiceAButton.targetGraphic = _choiceAImage;
            _choiceALabel = UiKit.MakeText(_choiceAImage.transform, AwayDigestFormat.ChoiceALabelNodeName, "", 17, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, ChoiceWidth, ChoiceHeight);
            UiKit.Stretch(UiKit.RectOf(_choiceALabel.gameObject), 10f, 2f, 10f, 2f);
            AwayChoiceHover hoverA = _choiceAImage.gameObject.AddComponent<AwayChoiceHover>();
            hoverA.owner = this;
            hoverA.index = 0;

            _choiceBImage = UiKit.MakeSizedImage(_decisionRoot.transform, AwayDigestFormat.ChoiceBNodeName, UiKit.Pill(), UiKit.Panel,
                0f, 0f, 0f, 0f, ChoiceBX, ChoiceY, ChoiceWidth, ChoiceHeight, true);
            _choiceBButton = _choiceBImage.gameObject.AddComponent<Button>();
            _choiceBButton.targetGraphic = _choiceBImage;
            _choiceBLabel = UiKit.MakeText(_choiceBImage.transform, AwayDigestFormat.ChoiceBLabelNodeName, "", 17, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, ChoiceWidth, ChoiceHeight);
            UiKit.Stretch(UiKit.RectOf(_choiceBLabel.gameObject), 10f, 2f, 10f, 2f);
            AwayChoiceHover hoverB = _choiceBImage.gameObject.AddComponent<AwayChoiceHover>();
            hoverB.owner = this;
            hoverB.index = 1;

            _outcomeText = UiKit.MakeText(frame, AwayDigestFormat.OutcomeNodeName, "", 18, UiKit.Amber, true, TextAnchor.MiddleCenter,
                0.5f, 0f, 0.5f, 0f, 0f, OutcomeY, 900f, 28f);

            SetActiveSafe(_decisionRoot.gameObject, false);
            SetActiveSafe(_outcomeText.gameObject, false);

            // ---- feed well: keep its rect so the compact decision layout can move / restore it
            Transform feed = null;
            if (feedRows != null && feedRows.Length > 0 && feedRows[0] != null) feed = feedRows[0].transform.parent;
            if (feed == null) feed = frame.Find("AWAY_Feed");
            _feedRect = feed as RectTransform;
        }

        private void RefreshCrisisState(GameManager manager)
        {
            _crisis = null;
            _pendingCrisisId = "";
            if (manager != null && manager.State != null && manager.State.player != null && manager.Catalog != null)
            {
                string pending = manager.PendingCrisisId ?? "";
                if (pending.Length > 0)
                {
                    CrisisData crisis = null;
                    try { crisis = manager.Catalog.FindCrisis(pending); }
                    catch (Exception) { crisis = null; }
                    if (crisis != null)
                    {
                        _crisis = crisis;
                        _pendingCrisisId = pending;
                    }
                }
            }
            if (_crisis != null) FillDecision(_crisis);
            SetDecisionVisible(_crisis != null);
        }

        private void FillDecision(CrisisData crisis)
        {
            if (_decisionKicker != null) _decisionKicker.text = AwayDigestFormat.DecisionKicker;
            if (_decisionTitle != null) _decisionTitle.text = AwayDigestFormat.DecisionTitle(crisis);
            if (_decisionPrompt != null) _decisionPrompt.text = AwayDigestFormat.DecisionPrompt(crisis);
            if (_choiceALabel != null) _choiceALabel.text = AwayDigestFormat.ChoiceLabel(0, crisis.choiceAText);
            if (_choiceBLabel != null) _choiceBLabel.text = AwayDigestFormat.ChoiceLabel(1, crisis.choiceBText);
            _hoverChoice = -1;
            ApplyChoiceStyle();
        }

        private void SetDecisionVisible(bool visible)
        {
            _decisionVisible = visible;
            if (_decisionRoot != null) SetActiveSafe(_decisionRoot.gameObject, visible);
            if (!visible) _hoverChoice = -1;
            ApplyChoiceStyle();
            ApplyFeedLayout();
        }

        /// <summary>Shifts AWAY_Feed below AWAY_Header + AWAY_Caption and shortens it while the decision card is up.</summary>
        private void ApplyFeedLayout()
        {
            if (_feedRect == null) return;
            Vector2 min = _feedRect.offsetMin;
            Vector2 max = _feedRect.offsetMax;
            min.y = _decisionVisible ? FeedDecisionBottom : FeedDefaultBottom;
            max.y = FeedTopWithExtras;
            _feedRect.offsetMin = min;
            _feedRect.offsetMax = max;
        }

        private void AppendResolvedEvent(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.log == null) return;
            WorldEvent found = null;
            for (int i = gm.State.log.Count - 1; i >= 0; i--)
            {
                WorldEvent e = gm.State.log[i];
                if (e != null && e.type == WorldEventTypes.CrisisResolved) { found = e; break; }
            }
            if (found == null) return;
            if (_events == null) _events = new List<WorldEvent>();
            if (_events.Count > 0 && ReferenceEquals(_events[_events.Count - 1], found)) return;
            _events.Add(found);
        }

        private static string ResolveCityName(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null) return "";
            string id = gm.State.player.currentCityId ?? "";
            if (id.Length == 0) return "";
            CityData city = null;
            try { city = gm.Catalog.FindCity(id); }
            catch (Exception) { city = null; }
            return city != null && city.displayName != null ? city.displayName.Trim() : "";
        }

        private void Render(BalanceConfig config)
        {
            GameManager manager = GameManager.Instance;
            bool pending = _crisis != null;

            if (ticksText != null)
            {
                string ticksLine = DigestFormat.TicksLine(_ticks);
                if (ticksText.text != ticksLine) ticksText.text = ticksLine;
                SetActiveSafe(ticksText.gameObject, ticksLine.Length > 0);
            }

            if (_headerText != null) _headerText.text = AwayDigestFormat.HeaderFor(_events, pending, ResolveCityName(manager));
            if (_captionText != null)
            {
                _captionText.text = AwayDigestFormat.CaptionFor(pending);
                _captionText.color = pending ? UiKit.Amber : UiKit.Muted;
            }
            if (_outcomeText != null)
            {
                bool showOutcome = _outcomeVisible && !string.IsNullOrEmpty(_outcomeLine);
                _outcomeText.text = showOutcome ? _outcomeLine : "";
                SetActiveSafe(_outcomeText.gameObject, showOutcome);
            }

            int rowCount = feedRows != null ? feedRows.Length : 0;
            List<string> lines = DigestFormat.BuildFeed(_events, config, rowCount);
            bool empty = lines.Count == 0;
            int cap = _decisionVisible ? Math.Min(DecisionVisibleRows, rowCount) : rowCount;
            for (int i = 0; i < rowCount; i++)
            {
                Text row = feedRows[i];
                if (row == null) continue;
                string text;
                if (i >= cap) text = "";
                else if (empty) text = i == 0 ? DigestFormat.EmptyEventsLine : "";
                else text = i < lines.Count ? lines[i] : "";
                if (row.text != text) row.text = text;
                SetActiveSafe(row.gameObject, text.Length > 0);
            }
        }

        // ------------------------------------------------------------------ hover highlight (choice pills)

        /// <summary>Pointer enter (over = true) / exit (over = false) on a choice pill: amber highlight.</summary>
        public void HoverChoice(int index, bool over)
        {
            if (!_decisionVisible) return;
            if (over) _hoverChoice = index == 1 ? 1 : 0;
            else if (_hoverChoice == index) _hoverChoice = -1;
            ApplyChoiceStyle();
        }

        private void ApplyChoiceStyle()
        {
            StyleChoice(_choiceAImage, _choiceALabel, _hoverChoice == 0);
            StyleChoice(_choiceBImage, _choiceBLabel, _hoverChoice == 1);
        }

        private static void StyleChoice(Image image, Text label, bool highlighted)
        {
            if (image != null) UiKit.Style(image, UiKit.Pill(), highlighted ? UiKit.Amber : UiKit.Panel, true);
            if (label != null) label.color = highlighted ? UiKit.Ink : UiKit.Cream;
        }

        // ------------------------------------------------------------------ auto-pickup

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

    /// <summary>Pointer hover on an AWAY_Choice_A / AWAY_Choice_B pill: amber highlight (same pattern as SettingsRowHover / ReadingFateHover).</summary>
    public sealed class AwayChoiceHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public AwayDigestUI owner;
        public int index;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner != null) owner.HoverChoice(index, true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (owner != null) owner.HoverChoice(index, false);
        }
    }
}
