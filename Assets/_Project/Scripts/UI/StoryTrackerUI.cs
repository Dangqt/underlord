using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Autonomy Arc story tracker (T-051): a compact HUD widget that shows the current chapter
    /// and objective, the "what now runs without you" line, and a step counter.
    ///
    /// Read-only over Core (T-050): seeds from GameManager.Instance.StoryStep / StoryStepIndex /
    /// StoryStepCount / IsStoryComplete (StoryRules.Steps is the single source of copy), reacts
    /// to GameEvents.OnStoryStepChanged(index, stepId) and OnStateReplaced (new game / load
    /// re-seeds), never writes WorldState, never runs gameplay logic and hardcodes no objective
    /// text or numbers. Legacy uGUI Text only, no TMP. No keyboard input.
    ///
    /// Display:
    ///   HUD_Story_Chapter   "CH 2 · THE FIRST HAND"
    ///   HUD_Story_Title     objective title from StoryStepDef.Title
    ///   HUD_Story_Detail    StoryStepDef.Detail (trimmed)
    ///   HUD_Story_Autonomy  "Automation: <AutonomyLabel>" (hidden when the label is empty)
    ///   HUD_Story_Counter   "Step 5 of 13" (+ " · complete" when IsStoryComplete)   [optional]
    ///   HUD_Story_Flash     "NEW OBJECTIVE" / "ARC COMPLETE" for 1.5 s after a REAL advance [optional]
    /// The panel stays visible through Won/Lost (it only hides when there is no GameManager,
    /// no State or StoryStep is null).
    ///
    /// Flash rule: Core raises OnStoryStepChanged both for real advances and for NewGame / LoadGame
    /// seeds (GameManager.RaiseStateReplaced re-raises it with the resting index). The tracker
    /// keeps `_shownIndex` (the index currently on screen, -1 before the first seed) and only
    /// flashes when an event's index differs from what is already shown: the seed/re-seed events
    /// (same index, or the first event after subscribe, or a NewGame back to 0 after OnStateReplaced
    /// already re-seeded) refresh the texts silently. OnStateReplaced cancels any flash in flight
    /// and re-seeds. A real advance (a higher index) flashes once and resets the timer.
    ///
    /// Subscribes in OnEnable/Start, unsubscribes in OnDisable. Null refs: one warning at Start,
    /// those parts no-op (no throws). Compile/run not yet verified in PlayMode by this author.
    /// </summary>
    public sealed class StoryTrackerUI : MonoBehaviour
    {
        [Header("Panel")]
        [Tooltip("HUD_Story. Hidden in Start; shown while GameManager has a StoryStep.")]
        [SerializeField] private GameObject panelRoot;

        [Header("Story texts")]
        [SerializeField] private Text chapterText;    // HUD_Story_Chapter
        [SerializeField] private Text titleText;      // HUD_Story_Title
        [SerializeField] private Text detailText;     // HUD_Story_Detail
        [SerializeField] private Text autonomyText;   // HUD_Story_Autonomy (hidden when empty)
        [SerializeField] private Text counterText;    // HUD_Story_Counter (optional)

        [Header("Step-change flash (optional)")]
        [Tooltip("HUD_Story_Flash. Shows flashLabel (or completeFlashLabel) for flashSeconds after a step change.")]
        [SerializeField] private Text flashText;
        [SerializeField] private string flashLabel = StoryFormat.FlashNewObjective;
        [SerializeField] private string completeFlashLabel = StoryFormat.FlashArcComplete;
        [SerializeField] private float flashSeconds = StoryFormat.FlashSeconds;

        private float _flashRemaining;
        private int _shownIndex = -1;
        private bool _subscribed;
        private bool _warnedMissingRefs;

        /// <summary>True while the tracker panel is visible.</summary>
        public bool IsShowing { get; private set; }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            Subscribe();
            _flashRemaining = 0f;
            _shownIndex = -1;
            ClearFlash();
            Refresh();
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            Subscribe();
            Refresh();
        }

        private void OnDisable()
        {
            Unsubscribe();
            HidePanel();
        }

        private void Update()
        {
            if (_flashRemaining <= 0f) return;
            _flashRemaining = StoryFormat.NextFlashRemaining(_flashRemaining, Time.unscaledDeltaTime);
            if (_flashRemaining <= 0f)
            {
                _flashRemaining = 0f;
                ClearFlash();
            }
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            GameEvents.OnStoryStepChanged += HandleStoryStepChanged;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnBottlesChanged += HandleBottlesChanged;
            GameEvents.OnIngredientsChanged += HandleIngredientsChanged;
            GameEvents.OnCashChanged += HandleCashChanged;
            GameEvents.OnXpChanged += HandleXpChanged;
            GameEvents.OnLevelUp += HandleLevelUp;
            GameEvents.OnTimeChanged += HandleTimeChanged;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            GameEvents.OnStoryStepChanged -= HandleStoryStepChanged;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnBottlesChanged -= HandleBottlesChanged;
            GameEvents.OnIngredientsChanged -= HandleIngredientsChanged;
            GameEvents.OnCashChanged -= HandleCashChanged;
            GameEvents.OnXpChanged -= HandleXpChanged;
            GameEvents.OnLevelUp -= HandleLevelUp;
            GameEvents.OnTimeChanged -= HandleTimeChanged;
            _subscribed = false;
        }

        private void HandleBottlesChanged(int carried, int crate) { if (IsShowing) Refresh(); }
        private void HandleIngredientsChanged(string id, int count) { if (IsShowing) Refresh(); }
        private void HandleCashChanged(int clean, int dirty) { if (IsShowing) Refresh(); }
        private void HandleXpChanged(int xp, int level) { if (IsShowing) Refresh(); }
        private void HandleLevelUp(int level) { if (IsShowing) Refresh(); }
        private void HandleTimeChanged(long tick) { if (IsShowing) Refresh(); }

        // ------------------------------------------------------------------ events

        private void HandleStoryStepChanged(int index, string stepId)
        {
            // Only an event whose index differs from what is already displayed is an advance worth
            // flashing: the first event after subscribe (shown index -1) and seed/re-seed events
            // (same index, e.g. NewGame/LoadGame re-raising the resting step after OnStateReplaced)
            // just refresh the texts.
            bool isAdvance = _shownIndex >= 0 && index != _shownIndex;
            Refresh();
            if (isAdvance) StartFlash();
        }

        private void HandleStateReplaced()
        {
            // New game / load: cancel any flash in flight and re-seed silently (Refresh records the
            // shown index so the OnStoryStepChanged that follows a NewGame/LoadGame does not flash).
            _flashRemaining = 0f;
            ClearFlash();
            Refresh();
        }

        // ------------------------------------------------------------------ rendering

        /// <summary>Re-reads GameManager.Instance.StoryStep and updates every text. Hides without a step.</summary>
        public void Refresh()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null)
            {
                HidePanel();
                return;
            }

            StoryStepDef step = gm.StoryStep;
            if (step == null)
            {
                HidePanel();
                return;
            }

            IsShowing = true;
            _shownIndex = gm.StoryStepIndex;
            SetActiveSafe(panelRoot, true);

            SetText(chapterText, StoryFormat.ChapterLine(step.Chapter, step.ChapterTitle));
            SetText(titleText, StoryFormat.ObjectiveLine(step.Title));
            EnsureHintFit();
            string liveHint = BuildLiveHint(gm, step);
            SetText(detailText, string.IsNullOrEmpty(liveHint) ? StoryFormat.DetailLine(step.Detail) : liveHint);

            if (autonomyText != null)
            {
                string autonomy = StoryFormat.AutonomyLine(step.AutonomyLabel);
                SetText(autonomyText, autonomy);
                SetActiveSafe(autonomyText.gameObject, autonomy.Length > 0);
            }

            if (counterText != null)
            {
                int stepNumber = StepNumber(gm, step);
                int stepCount = gm.StoryStepCount;
                SetText(counterText, StoryFormat.CounterLine(stepNumber, stepCount, gm.IsStoryComplete));
            }
        }

        /// <summary>
        /// 1-based step number for the counter. Looks the current step up in StoryRules.Steps by
        /// id (independent of the 0/1-based convention of StoryStepIndex); falls back to
        /// StoryStepIndex + 1 when the lookup finds nothing.
        /// </summary>
        private bool _hintFitted;

        private void EnsureHintFit()
        {
            if (_hintFitted) return;
            _hintFitted = true;
            if (titleText != null)
            {
                titleText.horizontalOverflow = HorizontalWrapMode.Wrap;
                titleText.verticalOverflow = VerticalWrapMode.Truncate;
            }
            if (detailText != null)
            {
                detailText.horizontalOverflow = HorizontalWrapMode.Wrap;
                detailText.verticalOverflow = VerticalWrapMode.Truncate;
                RectTransform rt = detailText.rectTransform;
                if (rt != null && rt.sizeDelta.y < 68f)
                    rt.sizeDelta = new Vector2(rt.sizeDelta.x, 68f);
            }
        }

        /// <summary>
        /// Actionable, live-progress guidance for the active story step (exact location, keys, and
        /// live counts from Core state) so the player always knows what to do next.
        /// </summary>
        private static string BuildLiveHint(GameManager gm, StoryStepDef step)
        {
            if (gm == null || gm.State == null || gm.State.player == null || step == null) return "";
            PlayerProgress p = gm.State.player;
            BalanceConfig cfg = gm.Config;
            bool shopOpen = cfg == null || gm.IsShopOpenNow;
            int bottles = gm.BottleCount;
            int ingredients = IngredientStocks.Total(p.ingredients);
            string id = step.Id ?? "";

            switch (id)
            {
                case "setup":
                    if (!shopOpen)
                        return "Shops closed now — walk to Motel bed [E] to Sleep until 07:00.";
                    if (bottles <= 0 && ingredients <= 0)
                        return "Go to Hardware Store (Main St) → [E] counter → buy Bourbon ($10) + 1 Mix-in.";
                    if (bottles > 0 && ingredients <= 0)
                        return "Bourbon OK · Need 1 Mix-in — at Hardware Store [E], pick any mix-in & press [Enter].";
                    return "Mix-in OK · Need Bourbon — at Hardware Store [E], buy Small-Batch Bourbon ($10).";

                case "first_sale":
                    if (bottles <= 0)
                        return "Alley Still (behind Rusty Spur): [E] load base, hold [X] pour, tap [S] shake, [E] collect.";
                    return "Bottle ready! Walk to Rusty Spur bar/customer → press [E] at the till to sell it.";

                case "dirty_100":
                {
                    int target = cfg != null && cfg.darleneCutInCost > 0 ? cfg.darleneCutInCost : 100;
                    string carry = bottles > 0
                        ? "Carrying " + bottles + " — sell at Rusty Spur till [E]."
                        : "Mix at Alley Still [E] & sell at Rusty Spur till.";
                    return "Dirty cash: $" + p.dirtyCash + " / $" + target + " · " + carry;
                }

                case "recruit_darlene":
                    return "Enter The Rusty Spur → back room → talk to Darlene [E] to cut her in.";

                case "assign_darlene":
                    return "Behind The Rusty Spur bar → press [E] at the Back-Room Crate to put Darlene to work.";

                case "buy_spur":
                    return "Talk to Randy behind The Rusty Spur bar [E] to buy the bar as your laundering front.";

                case "first_launder":
                    return "Walk to your Motel Room bed → press [E] to Sleep until morning so the Spur launders cash.";

                case "tribute":
                {
                    int quota = cfg != null && cfg.baseTribute > 0 ? cfg.baseTribute : 1000;
                    return "Clean cash: $" + p.cleanCash + " / $" + quota + " — Sleep to launder dirty cash, pay Tribute by Day 7.";
                }

                case "take_ashford":
                {
                    int owned = 0, total = 0;
                    CityState cs = gm.State.FindCity(p.homeCityId);
                    if (cs != null && cs.businesses != null)
                    {
                        total = cs.businesses.Count;
                        for (int i = 0; i < total; i++)
                            if (cs.businesses[i] != null && cs.businesses[i].owner == OwnerIds.Player) owned++;
                    }
                    return "Sites owned: " + owned + " / " + total + " — Buy Motel HQ + 60% of Ashford sites ([M] → [C] City View).";
                }

                case "level_2":
                    return "Level " + p.level + " (XP " + p.xp + ") — Reach Level 2 via sales, new recipes, buyouts, or tribute.";

                case "travel_other":
                    return "Press [M] to open World Map → pick an unlocked city [A/D] → press [Enter] to travel.";

                case "take_second_city":
                    return "Buy the HQ + 60% of sites in your new city, then assign an underling to run it.";

                case "heartland":
                    return "Press [M] to expand across all 8 Heartland cities & [R] for War Room operations.";

                default:
                    return StoryFormat.DetailLine(step.Detail);
            }
        }

        private static int StepNumber(GameManager gm, StoryStepDef step)
        {
            IReadOnlyList<StoryStepDef> steps = StoryRules.Steps;
            if (steps != null && step != null && !string.IsNullOrEmpty(step.Id))
            {
                for (int i = 0; i < steps.Count; i++)
                {
                    StoryStepDef candidate = steps[i];
                    if (candidate != null && string.Equals(candidate.Id, step.Id, StringComparison.Ordinal))
                    {
                        return i + 1;
                    }
                }
            }
            return gm.StoryStepIndex + 1;
        }

        private void StartFlash()
        {
            if (flashText == null || !IsShowing) return;

            GameManager gm = GameManager.Instance;
            bool complete = gm != null && gm.State != null && gm.IsStoryComplete;
            string label = complete ? completeFlashLabel : flashLabel;
            if (string.IsNullOrEmpty(label)) label = StoryFormat.FlashLine(complete);

            if (flashText.text != label) flashText.text = label;
            SetActiveSafe(flashText.gameObject, true);

            float seconds = flashSeconds;
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f) seconds = StoryFormat.FlashSeconds;
            _flashRemaining = seconds;
        }

        private void ClearFlash()
        {
            if (flashText == null) return;
            if (flashText.text.Length > 0) flashText.text = "";
            SetActiveSafe(flashText.gameObject, false);
        }

        private void HidePanel()
        {
            IsShowing = false;
            _shownIndex = -1;
            _flashRemaining = 0f;
            ClearFlash();
            SetActiveSafe(panelRoot, false);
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
            if (chapterText == null) missing += " chapterText";
            if (titleText == null) missing += " titleText";
            if (detailText == null) missing += " detailText";
            if (autonomyText == null) missing += " autonomyText";

            if (missing.Length > 0)
            {
                Debug.LogWarning("StoryTrackerUI: unassigned serialized field(s):" + missing + ". Those parts will be skipped.");
            }
        }
    }
}
