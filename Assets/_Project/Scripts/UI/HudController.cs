using Underlord.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// M1 HUD (plan.html section 08 "prompt HUD"; m1-acceptance A29): interaction prompt,
    /// clean / dirty cash, day + clock, and (small optional extra) Respect and current-city Heat.
    ///
    /// Rules honoured here:
    ///   - Reads GameManager.Instance.State / Config and reacts to GameEvents only.
    ///   - Never mutates WorldState, never runs gameplay rules, never hardcodes balance values:
    ///     every number shown comes from state or BalanceConfig, every label is a serialized field.
    ///   - Subscribes in OnEnable, unsubscribes in OnDisable (GameEvents is static).
    ///   - Seed order: OnEnable and Start both read state if it exists; OnStateReplaced re-reads
    ///     everything (new game / load / state swap). If the host has not created a WorldState yet
    ///     (CoreHost.Start runs NewGame/LoadGame after Awake), the first OnStateReplaced seeds us.
    ///   - Day rollover needs no extra handler: GameManager raises OnTimeChanged(tick) on every
    ///     tick including the 00:00 rollover tick, before OnDayRolled, so the day readout driven
    ///     by OnTimeChanged is already correct when OnDayRolled arrives.
    ///   - Heat is shown for State.player.currentCityId only. OnHeatChanged for other cities is
    ///     ignored; after Travel (which changes currentCityId without its own event) the Heat
    ///     readout corrects on the next OnTimeChanged tick, at most one tick (10 s) stale.
    ///   - Access tab (Phase 4): promptRoot (HUD_Prompt, incl. the keycap badge parented to it) follows
    ///     AccessibilityState.HudScale (0.8..1.2, default 1) on OnEnable and AccessibilityState.Changed;
    ///     the plain cash/time/heat/respect Texts have no root reference and are not scaled.
    ///   - Missing Inspector references: one warning at Start listing them, then that part no-ops.
    ///
    /// Compile/run not yet verified in PlayMode by this author: authored against Core source and
    /// legacy uGUI (UnityEngine.UI.Text, no TextMeshPro).
    /// </summary>
    public sealed class HudController : MonoBehaviour
    {
        [Header("Interaction prompt (bottom centre)")]
        [SerializeField] private GameObject promptRoot;
        [SerializeField] private Text promptText;
        [Tooltip("Key name shown in brackets before the prompt text. Leave empty for no key hint.")]
        [SerializeField] private string interactKeyHint = "E";

        [Header("Cash (top left)")]
        [SerializeField] private Text cleanCashText;
        [SerializeField] private Text dirtyCashText;
        [SerializeField] private string cleanCashLabel = "Clean";
        [SerializeField] private string dirtyCashLabel = "Dirty";

        [Header("Day and clock (top right)")]
        [SerializeField] private Text dayClockText;
        [SerializeField] private Text phaseText;

        [Header("Optional extra: Respect and current-city Heat")]
        [SerializeField] private Text respectText;
        [SerializeField] private Text heatText;
        [SerializeField] private string respectLabel = "Respect";
        [SerializeField] private string heatLabel = "Heat";

        private bool _warnedMissingRefs;
        private bool _warnedNoManager;
        private string _lastPrompt = "";
        private bool _promptKeycapOwned;

        private void OnEnable()
        {
            GameEvents.OnCashChanged += HandleCashChanged;
            GameEvents.OnRespectChanged += HandleRespectChanged;
            GameEvents.OnHeatChanged += HandleHeatChanged;
            GameEvents.OnTimeChanged += HandleTimeChanged;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnInteractionPromptChanged += HandlePromptChanged;
            AccessibilityState.Changed += ApplyHudScale;

            // Safe whether or not the host has a state yet; RefreshAll no-ops without one.
            ApplyHudScale();
            RefreshAll();
        }

        private void OnDisable()
        {
            AccessibilityState.Changed -= ApplyHudScale;
            GameEvents.OnCashChanged -= HandleCashChanged;
            GameEvents.OnRespectChanged -= HandleRespectChanged;
            GameEvents.OnHeatChanged -= HandleHeatChanged;
            GameEvents.OnTimeChanged -= HandleTimeChanged;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnInteractionPromptChanged -= HandlePromptChanged;
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            if (GameManager.Instance == null && !_warnedNoManager)
            {
                _warnedNoManager = true;
                Debug.LogWarning("HudController: GameManager.Instance is null; HUD will seed when GameEvents fire.");
            }
            // Clear any placeholder prompt left active in the prefab even if no state exists yet.
            ClearPrompt();
            RefreshAll();
        }

        // ===================================================================== Access tab (HUD scale)

        /// <summary>
        /// Access tab (Phase 4): applies AccessibilityState.HudScale (0.8..1.2, default 1) to the prompt root
        /// (HUD_Prompt incl. the keycap badge). Null-safe: no promptRoot -> no-op; never touches the CanvasScaler
        /// or prefab layout values.
        /// </summary>
        private void ApplyHudScale()
        {
            if (promptRoot == null) return;
            Transform t = promptRoot.transform;
            if (t == null) return;
            float scale = GameSettingsRules.EffectiveHudScale(AccessibilityState.HudScale);
            t.localScale = new Vector3(scale, scale, 1f);
        }

        // ===================================================================== event handlers

        private void HandleCashChanged(int cleanCash, int dirtyCash)
        {
            SetCash(cleanCash, dirtyCash);
        }

        private void HandleRespectChanged(int respect)
        {
            if (respectText == null) return;
            respectText.text = HudFormat.Stat(respectLabel, respect);
        }

        private void HandleHeatChanged(string cityId, int heat)
        {
            if (heatText == null) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;
            // Only display Heat for the city the player is currently in.
            if (!string.Equals(cityId, gm.State.player.currentCityId, System.StringComparison.Ordinal)) return;
            heatText.text = HudFormat.Stat(heatLabel, heat);
        }

        private void HandleTimeChanged(long tick)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null) return;
            SetTime(tick, gm.Config);
            // Travel switches player.currentCityId after its tick events and with no dedicated
            // event of its own, so re-reading current-city Heat on every tick event lets the
            // readout correct itself within one tick (10 s at default secondsPerTickReal).
            RefreshCurrentHeat(gm.State);
        }

        private void HandleStateReplaced()
        {
            // New game / load / state swap: drop the stale prompt and re-read every readout.
            RefreshAll();
        }

        private void HandlePromptChanged(string prompt)
        {
            ShowPrompt(prompt);
        }

        // ===================================================================== readouts

        /// <summary>Re-reads every readout from GameManager.Instance.State. No-op without a state.</summary>
        private void RefreshAll()
        {
            ClearPrompt();

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null) return;

            WorldState state = gm.State;
            PlayerProgress player = state.player;
            if (player != null)
            {
                SetCash(player.cleanCash, player.dirtyCash);
                if (respectText != null) respectText.text = HudFormat.Stat(respectLabel, player.respect);
                RefreshCurrentHeat(state);
            }
            SetTime(state.tickIndex, gm.Config);
        }

        private void RefreshCurrentHeat(WorldState state)
        {
            if (heatText == null || state == null || state.player == null) return;
            CityState city = state.FindCity(state.player.currentCityId);
            heatText.text = city != null ? HudFormat.Stat(heatLabel, city.heat) : HudFormat.StatMissing(heatLabel);
        }

        private void SetCash(int cleanCash, int dirtyCash)
        {
            if (cleanCashText != null) cleanCashText.text = HudFormat.LabeledMoney(cleanCashLabel, cleanCash);
            if (dirtyCashText != null) dirtyCashText.text = HudFormat.LabeledMoney(dirtyCashLabel, dirtyCash);
        }

        private void SetTime(long tick, BalanceConfig config)
        {
            if (config == null) return;
            // Wave A hands-loop §1.2: HUD_DayClock_Text carries the schedule suffix ("Day 3 · 14:00 — Day · shops open",
            // "… — Curfew · shops shut", "… — Locked · go to bed", "… — Morning · shops open at 08:00",
            // "… — Dusk · warehouse open") from HudFormat.DayClockWithPhase (ScheduleRules.PhaseOf + BalanceConfig hours).
            // phaseText stays the old Day/Night label.
            if (dayClockText != null) dayClockText.text = HudFormat.DayClockWithPhase(tick, config);
            if (phaseText != null) phaseText.text = HudFormat.PhaseLabel(tick, config);
        }

        private void ShowPrompt(string prompt)
        {
            // Phase 1 hotbar (HotbarHudUI): while a separate keycap badge owns the key, the pill shows the
            // raw prompt without the "[E] " prefix (HudFormat.Prompt("", prompt)); otherwise unchanged.
            string raw = prompt ?? string.Empty;
            string line = _promptKeycapOwned ? HudFormat.Prompt("", raw) : HudFormat.Prompt(interactKeyHint, raw);
            if (line.Length == 0)
            {
                ClearPrompt();
                return;
            }
            _lastPrompt = raw;
            if (promptRoot != null && !promptRoot.activeSelf) promptRoot.SetActive(true);
            if (promptText != null) promptText.text = line;
        }

        private void ClearPrompt()
        {
            _lastPrompt = string.Empty;
            if (promptRoot != null && promptRoot.activeSelf) promptRoot.SetActive(false);
            if (promptText != null) promptText.text = "";
        }

        // ===================================================================== Phase 1 hotbar hooks (additive, runtime-only)

        /// <summary>
        /// True while a separate keycap badge (HotbarHudUI's HUD_Keycap beside the prompt pill) shows the
        /// interact key: ShowPrompt then writes the raw prompt text without the "[E] " prefix, so the pill
        /// reads "Talk to Darla" next to the amber keycap. Runtime-only, not serialized; default false =
        /// the original behaviour ("[E] Talk to Darla"). Switching it re-applies the current prompt.
        /// </summary>
        public bool PromptKeycapOwned
        {
            get { return _promptKeycapOwned; }
            set
            {
                if (_promptKeycapOwned == value) return;
                _promptKeycapOwned = value;
                if (!string.IsNullOrEmpty(_lastPrompt)) ShowPrompt(_lastPrompt);
            }
        }

        /// <summary>RectTransform of the prompt pill (HUD_Prompt), or null when unassigned. Read-only hook for HotbarHudUI's keycap badge.</summary>
        public RectTransform PromptRoot
        {
            get
            {
                if (promptRoot == null) return null;
                RectTransform rt = promptRoot.transform as RectTransform;
                return rt;
            }
        }

        /// <summary>The prompt text component (HUD_Prompt_Text), or null when unassigned.</summary>
        public Text PromptText { get { return promptText; } }

        /// <summary>The bare interact key for the keycap badge: the serialized hint without brackets, "E" when blank.</summary>
        public string InteractKeyHint
        {
            get
            {
                string k = interactKeyHint != null ? interactKeyHint.Trim() : string.Empty;
                if (k.Length >= 2 && k[0] == '[' && k[k.Length - 1] == ']') k = k.Substring(1, k.Length - 2).Trim();
                return k.Length > 0 ? k : "E";
            }
        }

        /// <summary>True while the prompt pill is shown (HUD_Prompt active).</summary>
        public bool PromptVisible { get { return promptRoot != null && promptRoot.activeSelf; } }

        // ===================================================================== setup checks

        private void WarnMissingRefsOnce()
        {
            if (_warnedMissingRefs) return;
            _warnedMissingRefs = true;

            string missing = "";
            if (promptText == null) missing += " promptText";
            if (cleanCashText == null) missing += " cleanCashText";
            if (dirtyCashText == null) missing += " dirtyCashText";
            if (dayClockText == null) missing += " dayClockText";
            if (phaseText == null) missing += " phaseText";
            if (respectText == null) missing += " respectText";
            if (heatText == null) missing += " heatText";

            if (missing.Length > 0)
            {
                Debug.LogWarning("HudController: unassigned serialized field(s):" + missing + ". Those readouts will be skipped.");
            }
        }
    }
}
