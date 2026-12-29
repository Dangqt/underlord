using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Procedural crisis modal (L7; docs/narrative/hud-spec.md section 21.6). Non-dismissible:
    /// shown while GameManager.PendingCrisisId names a crisis in the catalog and no other modal
    /// screen (minigame, dialogue, cycle report, away digest) is open. The world keeps running
    /// behind it (no pause, no timeScale). One of two choices calls GameManager.ResolveCrisis(0|1)
    /// — the only way out; no Esc, no close button. A refusal (empty pending crisis, bad choice,
    /// unknown crisis id) lands in LastError and the modal refreshes.
    ///
    /// "Crisis sits above the War Room": WarRoomUI.IsVisible is not a blocker here, so the modal
    /// shows over the open War Room. A cycle report (WorldReportUI) or the away digest hides the
    /// modal until it is dismissed; so do a running minigame and an open dialogue (same blockers
    /// as WorldTicker).
    ///
    /// Legacy uGUI Text/Button only. Input: 1 / 2 (legacy Input, `#if ENABLE_LEGACY_INPUT_MANAGER`)
    /// or clicking CRISIS_Choice_1 / CRISIS_Choice_2. Refresh runs on GameEvents (OnWorldEvent
    /// crisis / crisis_resolved, OnDayRolled, OnStateReplaced) plus a 4 Hz poll while something
    /// could have changed (cheap string compare, no per-frame work when idle).
    ///
    /// Layer guard (Ada UI/UX audit M-3): UIScreenStack classifies this panel as the Meta built-in
    /// screen "crisis", but the prefab panel draws UNDER runtime-built LiveOverlay panels (vendor /
    /// container / recipe / vehicle / map / phone). IsBlocked() therefore also treats ANY other open
    /// screen in a layer >= LiveOverlay (LiveOverlay / Meta / System, this modal's own adapter
    /// excluded) as a blocker, so the modal waits (4 Hz RefreshIfNeeded) until that screen closes;
    /// and the 1 / 2 legacy keys only fire when this modal is the sole open screen and not on the
    /// frame another screen closed (CanHandleLegacyKeys).
    ///
    /// Serialized nodes (hud-spec names): panelRoot (CRISIS_Panel, the dimmer + frame parent),
    /// titleText (CRISIS_Title), setupText (CRISIS_Setup), choice1Button / choice1Text
    /// (CRISIS_Choice_1), choice2Button / choice2Text (CRISIS_Choice_2), hintText (CRISIS_Hint).
    /// </summary>
    public sealed class CrisisModalUI : MonoBehaviour
    {
        /// <summary>UIScreenStack built-in screen id (UIScreenRules.ScreenIdFor("CrisisModalUI")).</summary>
        public const string ScreenIdValue = "crisis";

        /// <summary>Poll interval (unscaled seconds) used to notice a pending crisis or a blocker change.</summary>
        public const float PollSeconds = 0.25f;

        [Header("Behaviour")]
        [Tooltip("When false, pending crises wait quietly in the War Room ([N]) instead of popping up randomly while walking.")]
        [SerializeField] private bool autoPopupInWorld = false;

        [Header("Panel (CRISIS_Panel, hidden by default)")]
        [Tooltip("CRISIS_Panel: the full-screen dimmer + CRISIS_Frame parent. Toggled with SetActive.")]
        [SerializeField] private GameObject panelRoot;

        [Header("Content")]
        [Tooltip("CRISIS_Title: \"CRISIS · <crisis title>\".")]
        [SerializeField] private Text titleText;
        [Tooltip("CRISIS_Setup: the crisis description (two sentences).")]
        [SerializeField] private Text setupText;
        [Tooltip("CRISIS_Choice_1 button.")]
        [SerializeField] private Button choice1Button;
        [Tooltip("CRISIS_Choice_1 Text: the choice label + its visible stakes from the Core CrisisEffect.")]
        [SerializeField] private Text choice1Text;
        [Tooltip("CRISIS_Choice_2 button.")]
        [SerializeField] private Button choice2Button;
        [Tooltip("CRISIS_Choice_2 Text.")]
        [SerializeField] private Text choice2Text;
        [Tooltip("CRISIS_Hint: \"[1] / [2] choose\".")]
        [SerializeField] private Text hintText;

        private UnityAction _choice1Action;
        private UnityAction _choice2Action;
        private bool _buttonsBound;
        private bool _warnedMissingRefs;
        private string _shownCrisisId = "";
        private float _nextPollTime;

        /// <summary>True while the crisis modal is showing (pending crisis present, in the catalog, not blocked).</summary>
        public bool IsVisible { get; private set; }

        /// <summary>The pending crisis id currently displayed ("" when hidden).</summary>
        public string CurrentCrisisId { get { return IsVisible ? _shownCrisisId : ""; } }

        /// <summary>Last refusal from Choose (Core's error text, "" when clean).</summary>
        public string LastError { get; private set; } = "";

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
            GameEvents.OnDayRolled -= HandleDayRolled;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            GameEvents.OnDayRolled += HandleDayRolled;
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
            GameEvents.OnDayRolled -= HandleDayRolled;
            UnbindButtons();
            IsVisible = false;
            _shownCrisisId = "";
            UiTransition.Deactivate(panelRoot);
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            // Legacy Input Manager enabled. Under New-only this is compiled out: use the choice
            // buttons or Choose(0|1). M-3: never resolve the crisis with 1 / 2 while another screen
            // is open (this modal can sit under a runtime LiveOverlay panel) or on a close frame.
            if (IsVisible && CanHandleLegacyKeys())
            {
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) { Choose(0); return; }
                if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) { Choose(1); return; }
            }
#endif
            float now = Time.unscaledTime;
            if (now < _nextPollTime) return;
            _nextPollTime = now + PollSeconds;
            RefreshIfNeeded();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Resolves the pending crisis with choice 0 (A) or 1 (B) through GameManager.ResolveCrisis.
        /// Returns true on success (the modal hides on the refresh; LastError ""); false leaves the
        /// modal showing with LastError = Core's error.
        /// </summary>
        public bool Choose(int choiceIndex)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null || gm.Config == null)
            {
                LastError = "no active game";
                return false;
            }
            CoreResult result = gm.ResolveCrisis(choiceIndex);
            if (!result.success)
            {
                LastError = string.IsNullOrEmpty(result.error) ? "crisis could not be resolved" : result.error;
                return false;
            }
            LastError = "";
            Refresh();
            return true;
        }

        /// <summary>Re-reads the pending crisis and the blockers and shows/hides/refills the modal.</summary>
        public void Refresh()
        {
            ApplyStaticText();

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null || gm.Config == null)
            {
                Hide();
                return;
            }
            string pending = gm.PendingCrisisId ?? "";
            CrisisData crisis = string.IsNullOrEmpty(pending) ? null : gm.Catalog.FindCrisis(pending);
            if (crisis == null || IsBlocked())
            {
                Hide();
                return;
            }

            if (!IsVisible || _shownCrisisId != pending)
            {
                _shownCrisisId = pending;
                Fill(crisis);
            }
            IsVisible = true;
            UiTransition.Activate(panelRoot);
        }

        /// <summary>Refresh only when the pending crisis id / blocker state / visibility would change (4 Hz poll).</summary>
        public void RefreshIfNeeded()
        {
            GameManager gm = GameManager.Instance;
            string pending = "";
            bool hasGame = gm != null && gm.State != null && gm.State.player != null && gm.Catalog != null && gm.Config != null;
            if (hasGame) pending = gm.PendingCrisisId ?? "";
            bool shouldShow = hasGame && !string.IsNullOrEmpty(pending) && gm.Catalog.FindCrisis(pending) != null && !IsBlocked();
            if (shouldShow == IsVisible && (!shouldShow || pending == _shownCrisisId)) return;
            Refresh();
        }

        /// <summary>True while another modal screen holds the screen (any open UIScreenStack screen above the HUD: vendor / container / recipe / vehicle / map / phone LiveOverlay panels, War Room / Tribute / Busted / other Meta panels, Pause / Settings / Confirm System panels; plus minigame, dialogue, cycle report, away digest).</summary>
        public bool IsBlocked()
        {
            if (!autoPopupInWorld) return true;
            // Main menu hygiene: never pop the crisis modal over the Title screen / boot splash (a save auto-loaded at boot
            // can carry a pending crisis; it waits until the player is in the world).
            if (UIScreenRules.FrontMenuActive) return true;
            // M-3: any open screen above the HUD layer blocks the modal (this modal's own "crisis" adapter excluded).
            // A pending crisis waits here and the 4 Hz RefreshIfNeeded shows it once the screen closes.
            if (BlockedByOpenScreen()) return true;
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
        /// M-3: true when any open UIScreenStack screen in a layer >= LiveOverlay is not this modal
        /// itself (BuiltInScreenAdapter.Target == this, or a direct IScreen on this component).
        /// </summary>
        private bool BlockedByOpenScreen()
        {
            try
            {
                IReadOnlyList<IScreen> open = UIScreenStack.OpenScreens;
                if (open == null) return false;
                for (int i = 0; i < open.Count; i++)
                {
                    IScreen screen = open[i];
                    if (screen == null) continue;
                    if (screen.Layer < UILayer.LiveOverlay) continue;
                    BuiltInScreenAdapter adapter = screen as BuiltInScreenAdapter;
                    if (adapter != null && ReferenceEquals(adapter.Target, this)) continue;
                    MonoBehaviour own = screen as MonoBehaviour;
                    if (own != null && ReferenceEquals(own, this)) continue;
                    return true;
                }
                return false;
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// M-3 legacy-key ownership gate: true only when the crisis modal is the sole open screen in
        /// UIScreenStack (top of the stack, id "crisis", no other screen in a layer >= LiveOverlay) and
        /// not on the frame another screen closed (UIScreenStack.ClosedThisFrame).
        /// </summary>
        private static bool CanHandleLegacyKeys()
        {
            try
            {
                if (UIScreenStack.ClosedThisFrame) return false;
                if (UIScreenStack.TopScreenId != ScreenIdValue) return false;
                if (UIScreenStack.CurrentLayer < UILayer.LiveOverlay) return false;
                IReadOnlyList<IScreen> open = UIScreenStack.OpenScreens;
                if (open == null) return false;
                for (int i = 0; i < open.Count; i++)
                {
                    IScreen screen = open[i];
                    if (screen == null) continue;
                    if (screen.Layer < UILayer.LiveOverlay) continue;
                    if ((screen.ScreenId ?? "") != ScreenIdValue) return false;
                }
                return true;
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        /// <summary>Programmatic wiring (prefab builder / tests): the seven nodes of section 21.6.</summary>
        public void Wire(GameObject panel, Text title, Text setup, Button choiceA, Text choiceAText, Button choiceB, Text choiceBText, Text hint)
        {
            panelRoot = panel;
            titleText = title;
            setupText = setup;
            choice1Button = choiceA;
            choice1Text = choiceAText;
            choice2Button = choiceB;
            choice2Text = choiceBText;
            hintText = hint;
            BindButtons();
            ApplyStaticText();
            if (!IsVisible) UiTransition.Deactivate(panelRoot);
        }

        // ------------------------------------------------------------------ events

        private void HandleStateReplaced()
        {
            LastError = "";
            Refresh();
        }

        private void HandleWorldEvent(WorldEvent evt)
        {
            if (evt == null) return;
            if (evt.type == WorldEventTypes.Crisis || evt.type == WorldEventTypes.CrisisResolved) Refresh();
        }

        private void HandleDayRolled(int day)
        {
            Refresh();
        }

        // ------------------------------------------------------------------ internals

        private void Fill(CrisisData crisis)
        {
            SetText(titleText, WarRoomFormat.CrisisTitle(crisis.title, crisis.id));
            SetText(setupText, crisis.description ?? "");
            CrisisEffect a = crisis.choiceA;
            CrisisEffect b = crisis.choiceB;
            SetText(choice1Text, WarRoomFormat.CrisisChoiceLine(crisis.choiceAText,
                a != null ? a.cleanCash : 0, a != null ? a.dirtyCash : 0, a != null ? a.heat : 0, a != null ? a.auditHeat : 0,
                a != null ? a.morale : 0, a != null ? a.siteIntegrity : 0, a != null ? a.unitLoss : 0));
            SetText(choice2Text, WarRoomFormat.CrisisChoiceLine(crisis.choiceBText,
                b != null ? b.cleanCash : 0, b != null ? b.dirtyCash : 0, b != null ? b.heat : 0, b != null ? b.auditHeat : 0,
                b != null ? b.morale : 0, b != null ? b.siteIntegrity : 0, b != null ? b.unitLoss : 0));
        }

        private void Hide()
        {
            IsVisible = false;
            _shownCrisisId = "";
            UiTransition.Deactivate(panelRoot);
        }

        private void ApplyStaticText()
        {
            SetText(hintText, WarRoomFormat.CrisisHint);
        }

        private void BindButtons()
        {
            // Idempotent (RemoveListener before AddListener): OnEnable, Start and Wire all call it,
            // so a Wire() made after OnEnable still binds the choice buttons.
            _buttonsBound = true;
            if (_choice1Action == null) _choice1Action = OnChoice1Clicked;
            if (_choice2Action == null) _choice2Action = OnChoice2Clicked;
            if (choice1Button != null) { choice1Button.onClick.RemoveListener(_choice1Action); choice1Button.onClick.AddListener(_choice1Action); }
            if (choice2Button != null) { choice2Button.onClick.RemoveListener(_choice2Action); choice2Button.onClick.AddListener(_choice2Action); }
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (choice1Button != null && _choice1Action != null) choice1Button.onClick.RemoveListener(_choice1Action);
            if (choice2Button != null && _choice2Action != null) choice2Button.onClick.RemoveListener(_choice2Action);
        }

        private void OnChoice1Clicked() { Choose(0); }
        private void OnChoice2Clicked() { Choose(1); }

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
            if (setupText == null) missing += " setupText";
            if (choice1Button == null || choice2Button == null) missing += " choice1Button/choice2Button";
            if (missing.Length > 0)
            {
                Debug.LogWarning("CrisisModalUI: unassigned serialized field(s):" + missing + ". Those parts will be skipped.");
            }
        }
    }
}
