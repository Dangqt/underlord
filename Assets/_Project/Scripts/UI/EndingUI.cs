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
    /// T-52 per-character epilogue: under the fixed ending blurb (ENDING_Epilogue =
    /// SyndicateFormat.EndingEpilogue) the card adds the run character's epilogue from Core
    /// (GameManager.EndingEpilogue; fallback GameManager.EndingEpilogueGeneric(outcome), then the
    /// blurb itself) as a wrapped paragraph — header "EPILOGUE — <character name>" (character
    /// display name from the catalog; "the runner" for a legacy run) + the ≤ 220-char Core line
    /// (2–3 wrapped lines, 18 pt). Optional serialized nodes characterEpilogueHeaderText
    /// (ENDING_CharEpilogue_Header) + characterEpilogueText (ENDING_CharEpilogue). When the
    /// prefab wires only the original 8 nodes, the first Fill builds both Text nodes in code
    /// under epilogueText's parent and shrinks ENDING_Epilogue's rect (top -238, 960 × 100) to
    /// fit the paragraph between the blurb and ENDING_Stats (-344 header, -370 body 960 × 66).
    /// Read-outs: CharacterEpilogueHeaderText, CharacterEpilogueText, UsesRuntimeCharacterEpilogue.
    ///
    /// Legacy uGUI Text/Button only. Serialized nodes (hud-spec names): panelRoot (ENDING_Panel),
    /// kickerText (ENDING_Kicker), titleText (ENDING_Title), taglineText (ENDING_Tagline),
    /// epilogueText (ENDING_Epilogue), statsText (ENDING_Stats), returnButton (ENDING_Return),
    /// hintText (ENDING_Hint) + optional characterEpilogueHeaderText / characterEpilogueText.
    /// No WorldState writes.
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
        [Tooltip("ENDING_Hint: \"[Enter] return to title\".")]
        [SerializeField] private Text hintText;

        [Header("T-52 per-character epilogue (optional: built in code under ENDING_Frame when unassigned)")]
        [Tooltip("ENDING_CharEpilogue_Header: \"EPILOGUE — Della\" (amber, centred).")]
        [SerializeField] private Text characterEpilogueHeaderText;
        [Tooltip("ENDING_CharEpilogue: the Core per-character epilogue line from gm.EndingEpilogue (cream, 18 pt, wrapped).")]
        [SerializeField] private Text characterEpilogueText;

        // hud-spec 21 palette
        private static readonly Color Cream = new Color(0.94510f, 0.92549f, 0.87843f, 1f); // #F1ECE0
        private static readonly Color Amber = new Color(0.94902f, 0.72157f, 0.29412f, 1f); // #F2B84B
        private static readonly Color Red = new Color(1f, 0.60392f, 0.54902f, 1f);         // #FF9A8C

        // T-52 runtime character-epilogue nodes (built only when the prefab wires the original 8 refs)
        public const string CharacterEpilogueHeaderName = "ENDING_CharEpilogue_Header";
        public const string CharacterEpilogueBodyName = "ENDING_CharEpilogue";
        public const string EpilogueHeaderPrefix = "EPILOGUE — ";
        public const string EpilogueLegacyName = "the runner";
        public const float RuntimeBlurbTop = -238f;
        public const float RuntimeBlurbHeight = 100f;
        public const float RuntimeHeaderTop = -344f;
        public const float RuntimeHeaderHeight = 22f;
        public const float RuntimeBodyTop = -370f;
        public const float RuntimeBodyHeight = 66f;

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

        /// <summary>T-52: header painted above the per-character paragraph ("EPILOGUE — Della"); "" when hidden / hidden by a blocker.</summary>
        public string CharacterEpilogueHeaderText { get; private set; }

        /// <summary>T-52: per-character epilogue line painted (GameManager.EndingEpilogue / generic fallback); "" when hidden.</summary>
        public string CharacterEpilogueText { get; private set; }

        /// <summary>True when the character-epilogue Text nodes were built in code (prefab wires only the original 8 refs).</summary>
        public bool UsesRuntimeCharacterEpilogue { get; private set; }

        /// <summary>"EPILOGUE — &lt;name&gt;" ("the runner" when the character name is empty).</summary>
        public static string EpilogueHeaderFor(string characterName)
        {
            string name = characterName == null ? "" : characterName.Trim();
            return EpilogueHeaderPrefix + (name.Length > 0 ? name : EpilogueLegacyName);
        }

        /// <summary>Character display name for the run (catalog playable character displayName; fallback id; "" without a game).</summary>
        public static string CharacterNameOf(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.player == null) return "";
            string id = gm.State.player.characterId ?? "";
            if (id.Length == 0) return "";
            if (gm.Catalog != null)
            {
                PlayableCharacterData data = gm.Catalog.FindPlayableCharacter(id);
                if (data != null && !string.IsNullOrEmpty(data.displayName)) return data.displayName;
            }
            return id;
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            IsVisible = false;
            _endingId = "";
            UiTransition.Deactivate(panelRoot);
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
            UiTransition.Deactivate(panelRoot);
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
            UiTransition.Activate(panelRoot);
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
            Wire(panel, kicker, title, tagline, epilogue, stats, returnBtn, hint, null, null);
        }

        /// <summary>T-52 overload: also binds the optional ENDING_CharEpilogue_Header / ENDING_CharEpilogue nodes (null = built in code).</summary>
        public void Wire(GameObject panel, Text kicker, Text title, Text tagline, Text epilogue, Text stats, Button returnBtn, Text hint,
            Text charEpilogueHeader, Text charEpilogueBody)
        {
            panelRoot = panel;
            kickerText = kicker;
            titleText = title;
            taglineText = tagline;
            epilogueText = epilogue;
            statsText = stats;
            returnButton = returnBtn;
            hintText = hint;
            characterEpilogueHeaderText = charEpilogueHeader;
            characterEpilogueText = charEpilogueBody;
            BindButtons();
            ApplyStaticText();
            if (!IsVisible) UiTransition.Deactivate(panelRoot);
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
            string blurb = SyndicateFormat.EndingEpilogue(outcome);
            SetText(epilogueText, blurb);
            EnsureCharacterEpilogueNodes();
            FillCharacterEpilogue(gm, outcome, blurb);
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

        private void FillCharacterEpilogue(GameManager gm, string outcome, string blurb)
        {
            string line = "";
            if (gm != null)
            {
                try { line = gm.EndingEpilogue ?? ""; }
                catch (Exception) { line = ""; }
                if (line.Length == 0)
                {
                    try { line = gm.EndingEpilogueGeneric(outcome) ?? ""; }
                    catch (Exception) { line = ""; }
                }
            }
            line = line.Trim();
            if (line.Length == 0) line = (blurb ?? "").Trim();
            string header = line.Length > 0 ? EpilogueHeaderFor(CharacterNameOf(gm)) : "";
            CharacterEpilogueHeaderText = header;
            CharacterEpilogueText = line;
            SetText(characterEpilogueHeaderText, header);
            SetText(characterEpilogueText, line);
            SetActiveSafe(characterEpilogueHeaderText != null ? characterEpilogueHeaderText.gameObject : null, header.Length > 0);
            SetActiveSafe(characterEpilogueText != null ? characterEpilogueText.gameObject : null, line.Length > 0);
        }

        /// <summary>
        /// T-52: builds ENDING_CharEpilogue_Header / ENDING_CharEpilogue in code under epilogueText's
        /// parent when the prefab does not wire them, and shrinks ENDING_Epilogue's rect (960 × 100
        /// at y -238) so the blurb + header (-344) + 3-line paragraph (-370, 960 × 66) fit above
        /// ENDING_Stats (-440). Idempotent; safe without refs.
        /// </summary>
        private void EnsureCharacterEpilogueNodes()
        {
            if (characterEpilogueText != null) return;
            if (epilogueText == null) return;
            Transform parent = epilogueText.transform != null ? epilogueText.transform.parent : null;
            if (parent == null) return;
            RectTransform blurbRect = UiKit.RectOf(epilogueText.gameObject);
            if (blurbRect != null)
            {
                blurbRect.anchoredPosition = new Vector2(120f, RuntimeBlurbTop);
                blurbRect.sizeDelta = new Vector2(960f, RuntimeBlurbHeight);
            }
            characterEpilogueHeaderText = UiKit.MakeText(parent, CharacterEpilogueHeaderName, "", 16, Amber, true, TextAnchor.MiddleCenter,
                0f, 1f, 0f, 1f, 120f, RuntimeHeaderTop, 960f, RuntimeHeaderHeight);
            characterEpilogueText = UiKit.MakeText(parent, CharacterEpilogueBodyName, "", 18, Cream, false, TextAnchor.UpperCenter,
                0f, 1f, 0f, 1f, 120f, RuntimeBodyTop, 960f, RuntimeBodyHeight, true);
            UsesRuntimeCharacterEpilogue = true;
            SetActiveSafe(characterEpilogueHeaderText.gameObject, false);
            SetActiveSafe(characterEpilogueText.gameObject, false);
        }

        private void Hide()
        {
            IsVisible = false;
            _endingId = "";
            CharacterEpilogueHeaderText = "";
            CharacterEpilogueText = "";
            SetActiveSafe(characterEpilogueHeaderText != null ? characterEpilogueHeaderText.gameObject : null, false);
            SetActiveSafe(characterEpilogueText != null ? characterEpilogueText.gameObject : null, false);
            UiTransition.Deactivate(panelRoot);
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
