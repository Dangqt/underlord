using Underlord.Core;
using Underlord.Gameplay;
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
    /// AAA HUD micro-polish (HudCounterFormat / HeatPulseFormat — no node names, rects or gameplay logic):
    ///   - Clean and dirty cash roll toward their targets (ease-out cubic over 0.35 s, each counter
    ///     independent; snap at |target - current| &lt;= 0.5, mid-roll retarget continues from the eased
    ///     value, targets clamped &gt;= 0). The text string is rebuilt only when the rounded Displayed
    ///     integer changes (cached in _shownClean / _shownDirty), so no "$1,234" allocation per frame;
    ///     the settled string is the same HudFormat.LabeledMoney(cleanCashLabel, value) as before.
    ///   - A changed cash value flashes the text colour (green tint on increase, red on decrease),
    ///     fading linearly back to the cached base colour over 0.25 s (HudCounterFormat.FlashAlpha).
    ///   - Current-city Heat rises trigger one deterministic pulse on HUD_Heat: colour lerps toward
    ///     hot red + localScale 1 + 0.05 * pulse (HeatPulseFormat.Pulse, 0.6 s, peak at 0.12 s);
    ///     no pulse on a decrease or steady value; a new increase restarts it cleanly; travel / new
    ///     game / load only re-baseline. HUD_Heat is a Text (no fill image bar exists), so the pulse
    ///     is colour + localScale only — rects, anchors and layout are untouched.
    ///   - Time: the tick runs on Time.unscaledDeltaTime (HUD is gameplay UI; unscaled lets a roll
    ///     that started just before a pause settle deterministically). While Time.timeScale == 0
    ///     (pause menu / modal / report hold) every animation snaps to its resting state and the
    ///     Update returns early — documented choice: nothing moves behind a modal and the HUD is
    ///     crisp the instant the world resumes. When settled the Update early-returns (no work).
    ///   - Reduced motion: AccessibilityState.CameraBob == false (the existing motion-comfort
    ///     toggle, same rule as UiTransitionFormat.ReducedMotion) snaps the counters straight to the
    ///     target and skips flash and pulse entirely. The number itself always rolls/changes, so
    ///     direction is never encoded by colour alone.
    ///   - Update runs once per frame while this component is enabled; it is not a second ticker.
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

        // AAA HUD micro-polish state (runtime-only, not serialized).
        private HudRollingNumber _cleanRoll;
        private HudRollingNumber _dirtyRoll;
        private int _shownClean = int.MinValue;
        private int _shownDirty = int.MinValue;
        private bool _hasCashBaseline;
        private int _lastCleanTarget;
        private int _lastDirtyTarget;
        private int _cleanFlashDir;
        private float _cleanFlashElapsed = HudCounterFormat.FlashDuration;
        private int _dirtyFlashDir;
        private float _dirtyFlashElapsed = HudCounterFormat.FlashDuration;
        private bool _hasHeatBaseline;
        private string _lastHeatCityId = "";
        private int _lastHeat;
        private bool _heatTextInitialized;
        private bool _shownHeatValid;
        private int _shownHeat;
        private bool _heatPulseActive;
        private float _heatPulseElapsed = HeatPulseFormat.PulseDuration;
        private bool _colorsCaptured;
        private Color _cleanBaseColor = UiKit.Cream;
        private Color _dirtyBaseColor = UiKit.Amber;
        private Color _heatBaseColor = UiKit.Amber;

        // Live day clock (smooth time): tick + config from the last SetTime, minute-driven refresh from the
        // scene WorldTicker's SubTickProgress01. Runtime-only; the strings are cached so Text.text is only
        // assigned when the visible line actually changed (no per-frame string allocations, ~minute cadence).
        private long _clockTick;
        private BalanceConfig _clockConfig;
        private int _clockMinuteShown = -1;
        private string _lastClockLine;
        private string _lastPhaseLine;
        private WorldTicker _ticker;
        private float _nextTickerLookup;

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
            _ticker = null;
            _nextTickerLookup = 0f;
            _clockConfig = null;
            _clockTick = 0;
            _clockMinuteShown = -1;
            _lastClockLine = null;
            _lastPhaseLine = null;
            AccessibilityState.Changed -= ApplyHudScale;
            GameEvents.OnCashChanged -= HandleCashChanged;
            GameEvents.OnRespectChanged -= HandleRespectChanged;
            GameEvents.OnHeatChanged -= HandleHeatChanged;
            GameEvents.OnTimeChanged -= HandleTimeChanged;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnInteractionPromptChanged -= HandlePromptChanged;
            CancelCleanFlash();
            CancelDirtyFlash();
            CancelHeatPulse();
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

        // ===================================================================== AAA HUD micro-polish tick

        /// <summary>
        /// One tick for the rolling counters, change flash and heat pulse. Runs on
        /// Time.unscaledDeltaTime; snaps everything to rest while paused (Time.timeScale &lt;= 0) or
        /// under reduced motion (AccessibilityState.CameraBob off); does nothing once settled.
        /// </summary>
        private void Update()
        {
            // Live minute clock: runs before the paused / reduced-motion early-outs so the read-out follows
            // the ticker whenever it advances (a held clock yields the same minute and writes nothing).
            RefreshClockMinute();

            if (UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob) || Time.timeScale <= 0f)
            {
                SettleInstantly();
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (float.IsNaN(dt) || dt <= 0f) return;

            if (_hasCashBaseline)
            {
                if (!_cleanRoll.Settled && _cleanRoll.Step(dt)) PushCleanText();
                if (!_dirtyRoll.Settled && _dirtyRoll.Step(dt)) PushDirtyText();
            }

            if (_cleanFlashDir != 0)
            {
                _cleanFlashElapsed += dt;
                float alpha = HudCounterFormat.FlashAlpha(_cleanFlashElapsed, HudCounterFormat.FlashDuration);
                if (alpha <= 0f)
                {
                    _cleanFlashDir = 0;
                    _cleanFlashElapsed = HudCounterFormat.FlashDuration;
                }
                ApplyCleanColor(alpha);
            }

            if (_dirtyFlashDir != 0)
            {
                _dirtyFlashElapsed += dt;
                float alpha = HudCounterFormat.FlashAlpha(_dirtyFlashElapsed, HudCounterFormat.FlashDuration);
                if (alpha <= 0f)
                {
                    _dirtyFlashDir = 0;
                    _dirtyFlashElapsed = HudCounterFormat.FlashDuration;
                }
                ApplyDirtyColor(alpha);
            }

            if (_heatPulseActive)
            {
                _heatPulseElapsed += dt;
                float pulse = HeatPulseFormat.Pulse(_heatPulseElapsed, HeatPulseFormat.PulseDuration);
                if (_heatPulseElapsed >= HeatPulseFormat.PulseDuration || pulse <= 0f)
                {
                    _heatPulseActive = false;
                    _heatPulseElapsed = HeatPulseFormat.PulseDuration;
                    pulse = 0f;
                }
                ApplyHeatPulseVisual(pulse);
            }
        }

        private void SettleInstantly()
        {
            if (_hasCashBaseline)
            {
                if (!_cleanRoll.Settled)
                {
                    _cleanRoll.SnapToTarget();
                    PushCleanText();
                }
                if (!_dirtyRoll.Settled)
                {
                    _dirtyRoll.SnapToTarget();
                    PushDirtyText();
                }
            }
            CancelCleanFlash();
            CancelDirtyFlash();
            CancelHeatPulse();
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
            ApplyHeat(cityId, heat, true);
        }

        private void HandleTimeChanged(long tick)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null) return;
            SetTime(tick, gm.Config);
            // Travel switches player.currentCityId after its tick events and with no dedicated
            // event of its own, so re-reading current-city Heat on every tick event lets the
            // readout correct itself within one tick (10 s at default secondsPerTickReal).
            RefreshCurrentHeat(gm.State, true);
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
                SnapCash(player.cleanCash, player.dirtyCash);
                if (respectText != null) respectText.text = HudFormat.Stat(respectLabel, player.respect);
                RefreshCurrentHeat(state, false);
            }
            SetTime(state.tickIndex, gm.Config);
        }

        private void RefreshCurrentHeat(WorldState state, bool allowPulse)
        {
            if (heatText == null || state == null || state.player == null) return;
            CityState city = state.FindCity(state.player.currentCityId);
            if (city == null)
            {
                ShowHeatMissing();
                _hasHeatBaseline = false;
                _lastHeatCityId = "";
                CancelHeatPulse();
                return;
            }
            ApplyHeat(state.player.currentCityId, city.heat, allowPulse);
        }

        /// <summary>Seeds or updates the Heat readout; pulses only on a same-city increase when allowPulse is true.</summary>
        private void ApplyHeat(string cityId, int heat, bool allowPulse)
        {
            CaptureBaseColors();
            if (!_heatTextInitialized || !_shownHeatValid || _shownHeat != heat)
            {
                _heatTextInitialized = true;
                _shownHeatValid = true;
                _shownHeat = heat;
                heatText.text = HudFormat.Stat(heatLabel, heat);
            }

            bool sameCity = _hasHeatBaseline && string.Equals(_lastHeatCityId, cityId, System.StringComparison.Ordinal);
            if (!sameCity)
            {
                // First reading, or the player travelled: baseline only, never a pulse.
                _hasHeatBaseline = true;
                _lastHeatCityId = cityId ?? "";
                _lastHeat = heat;
                CancelHeatPulse();
                return;
            }

            int previous = _lastHeat;
            _lastHeat = heat;
            if (heat == previous) return;

            bool motionOk = allowPulse
                && !UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob)
                && Time.timeScale > 0f;
            if (motionOk && HeatPulseFormat.ShouldPulse(previous, heat))
            {
                // Restarts cleanly from 0 on every new increase (no pulse on decrease / steady).
                _heatPulseActive = true;
                _heatPulseElapsed = 0f;
                ApplyHeatPulseVisual(HeatPulseFormat.Pulse(0f, HeatPulseFormat.PulseDuration));
            }
            else if (heat < previous)
            {
                CancelHeatPulse();
            }
        }

        private void ShowHeatMissing()
        {
            if (heatText == null) return;
            if (_heatTextInitialized && !_shownHeatValid) return;
            _heatTextInitialized = true;
            _shownHeatValid = false;
            heatText.text = HudFormat.StatMissing(heatLabel);
        }

        // ===================================================================== rolling counters + flash

        /// <summary>OnCashChanged path: rolls toward the new values (snaps on first seed / reduced motion / pause) and flashes on change.</summary>
        private void SetCash(int cleanCash, int dirtyCash)
        {
            int clean = HudCounterFormat.ClampNonNegative(cleanCash);
            int dirty = HudCounterFormat.ClampNonNegative(dirtyCash);

            if (!_hasCashBaseline)
            {
                // First value ever: seed without a roll or flash.
                SnapCash(clean, dirty);
                return;
            }

            bool snap = UiTransitionFormat.ReducedMotion(AccessibilityState.CameraBob) || Time.timeScale <= 0f;

            if (clean != _lastCleanTarget)
            {
                int direction = HudCounterFormat.FlashDirection(_lastCleanTarget, clean);
                _lastCleanTarget = clean;
                _cleanRoll.SetTarget(clean, snap);
                if (!snap && direction != 0) StartCleanFlash(direction);
                else CancelCleanFlash();
            }

            if (dirty != _lastDirtyTarget)
            {
                int direction = HudCounterFormat.FlashDirection(_lastDirtyTarget, dirty);
                _lastDirtyTarget = dirty;
                _dirtyRoll.SetTarget(dirty, snap);
                if (!snap && direction != 0) StartDirtyFlash(direction);
                else CancelDirtyFlash();
            }

            PushCleanText();
            PushDirtyText();
        }

        /// <summary>State-replaced / first-seed path: jumps straight to the values, no roll, no flash.</summary>
        private void SnapCash(int cleanCash, int dirtyCash)
        {
            int clean = HudCounterFormat.ClampNonNegative(cleanCash);
            int dirty = HudCounterFormat.ClampNonNegative(dirtyCash);
            _hasCashBaseline = true;
            _lastCleanTarget = clean;
            _lastDirtyTarget = dirty;
            _cleanRoll.SnapTo(clean);
            _dirtyRoll.SnapTo(dirty);
            CancelCleanFlash();
            CancelDirtyFlash();
            PushCleanText();
            PushDirtyText();
        }

        /// <summary>Rebuilds HUD_Cash_Clean text only when the rounded displayed integer changed (cached string).</summary>
        private void PushCleanText()
        {
            if (cleanCashText == null) return;
            int shown = _cleanRoll.Displayed;
            if (shown == _shownClean) return;
            _shownClean = shown;
            cleanCashText.text = HudFormat.LabeledMoney(cleanCashLabel, shown);
        }

        /// <summary>Rebuilds HUD_Cash_Dirty text only when the rounded displayed integer changed (cached string).</summary>
        private void PushDirtyText()
        {
            if (dirtyCashText == null) return;
            int shown = _dirtyRoll.Displayed;
            if (shown == _shownDirty) return;
            _shownDirty = shown;
            dirtyCashText.text = HudFormat.LabeledMoney(dirtyCashLabel, shown);
        }

        private void CaptureBaseColors()
        {
            if (_colorsCaptured) return;
            _colorsCaptured = true;
            if (cleanCashText != null) _cleanBaseColor = cleanCashText.color;
            if (dirtyCashText != null) _dirtyBaseColor = dirtyCashText.color;
            if (heatText != null) _heatBaseColor = heatText.color;
        }

        private void StartCleanFlash(int direction)
        {
            CaptureBaseColors();
            _cleanFlashDir = direction;
            _cleanFlashElapsed = 0f;
            ApplyCleanColor(HudCounterFormat.FlashAlpha(0f, HudCounterFormat.FlashDuration));
        }

        private void CancelCleanFlash()
        {
            if (_cleanFlashDir == 0) return;
            _cleanFlashDir = 0;
            _cleanFlashElapsed = HudCounterFormat.FlashDuration;
            if (cleanCashText != null && _colorsCaptured) cleanCashText.color = _cleanBaseColor;
        }

        private void ApplyCleanColor(float flashAlpha)
        {
            if (cleanCashText == null) return;
            CaptureBaseColors();
            if (flashAlpha <= 0f)
            {
                cleanCashText.color = _cleanBaseColor;
                return;
            }
            Color target = _cleanFlashDir > 0 ? UiKit.Green : UiKit.Red;
            cleanCashText.color = Color.Lerp(_cleanBaseColor, target, flashAlpha);
        }

        private void StartDirtyFlash(int direction)
        {
            CaptureBaseColors();
            _dirtyFlashDir = direction;
            _dirtyFlashElapsed = 0f;
            ApplyDirtyColor(HudCounterFormat.FlashAlpha(0f, HudCounterFormat.FlashDuration));
        }

        private void CancelDirtyFlash()
        {
            if (_dirtyFlashDir == 0) return;
            _dirtyFlashDir = 0;
            _dirtyFlashElapsed = HudCounterFormat.FlashDuration;
            if (dirtyCashText != null && _colorsCaptured) dirtyCashText.color = _dirtyBaseColor;
        }

        private void ApplyDirtyColor(float flashAlpha)
        {
            if (dirtyCashText == null) return;
            CaptureBaseColors();
            if (flashAlpha <= 0f)
            {
                dirtyCashText.color = _dirtyBaseColor;
                return;
            }
            Color target = _dirtyFlashDir > 0 ? UiKit.Green : UiKit.Red;
            dirtyCashText.color = Color.Lerp(_dirtyBaseColor, target, flashAlpha);
        }

        // ===================================================================== heat pulse visuals

        private void ApplyHeatPulseVisual(float pulse)
        {
            if (heatText == null) return;
            CaptureBaseColors();
            float amount = HeatPulseFormat.Clamp01(pulse);
            if (amount <= 0f)
            {
                heatText.color = _heatBaseColor;
                heatText.rectTransform.localScale = Vector3.one;
                return;
            }
            heatText.color = Color.Lerp(_heatBaseColor, UiKit.Red, amount);
            float scale = HeatPulseFormat.Scale01(amount);
            heatText.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }

        private void CancelHeatPulse()
        {
            if (!_heatPulseActive) return;
            _heatPulseActive = false;
            _heatPulseElapsed = HeatPulseFormat.PulseDuration;
            ApplyHeatPulseVisual(0f);
        }

        private void SetTime(long tick, BalanceConfig config)
        {
            if (config == null) return;
            _clockTick = tick;
            _clockConfig = config;
            float hourFraction = CurrentHourFraction();
            if (!(hourFraction > 0f))
            {
                // Whole-hour boundary (ticker held/missing): the original tick-only lines, via the cache-aware assigners.
                _clockMinuteShown = HudFormat.MinuteOfHour(hourFraction);
                AssignClockLine(HudFormat.DayClockWithPhase(tick, config));
                AssignPhaseLine(HudFormat.PhaseLabel(tick, config));
                return;
            }
            PushClock(hourFraction);
        }

        /// <summary>Sub-hour fraction 0..1 from the cached scene WorldTicker (null-safe: 0 = ":00" fallback).</summary>
        private float CurrentHourFraction()
        {
            WorldTicker ticker = ResolveTicker();
            return ticker != null ? ticker.SubTickProgress01 : 0f;
        }

        /// <summary>
        /// Per-frame live clock check: rebuilds the clock line only when the displayed minute (or the tick, via
        /// SetTime) changed. The ticker lookup is cached; no string is allocated while the minute is unchanged.
        /// </summary>
        private void RefreshClockMinute()
        {
            if (_clockConfig == null || dayClockText == null) return;
            WorldTicker ticker = ResolveTicker();
            if (ticker == null) return;
            float fraction = ticker.SubTickProgress01;
            if (HudFormat.MinuteOfHour(fraction) == _clockMinuteShown) return;
            PushClock(fraction);
        }

        /// <summary>Writes the live day clock + phase label, assigning Text.text only when the line changed.</summary>
        private void PushClock(float hourFraction)
        {
            if (_clockConfig == null) return;
            _clockMinuteShown = HudFormat.MinuteOfHour(hourFraction);
            // Wave A hands-loop §1.2: HUD_DayClock_Text carries the schedule suffix ("Day 3 · 14:37 — Day · shops open",
            // "… — Curfew · shops shut", "… — Locked · go to bed", "… — Morning · shops open at 08:00",
            // "… — Dusk · warehouse open") from HudFormat.DayClockWithPhase (ScheduleRules.PhaseOf + BalanceConfig hours).
            // phaseText stays the old Day/Night label.
            AssignClockLine(HudFormat.DayClockWithPhase(_clockTick, hourFraction, _clockConfig));
            AssignPhaseLine(HudFormat.PhaseLabel(_clockTick, _clockConfig));
        }

        /// <summary>Cached assign for dayClockText: Text.text is written only when the line actually changed.</summary>
        private void AssignClockLine(string line)
        {
            if (dayClockText == null) return;
            if (string.Equals(line, _lastClockLine)) return;
            _lastClockLine = line;
            dayClockText.text = line;
        }

        /// <summary>Cached assign for phaseText: Text.text is written only when the label actually changed.</summary>
        private void AssignPhaseLine(string phase)
        {
            if (phaseText == null) return;
            if (string.Equals(phase, _lastPhaseLine)) return;
            _lastPhaseLine = phase;
            phaseText.text = phase;
        }

        /// <summary>Cached scene WorldTicker lookup (retried every ~2 s while missing).</summary>
        private WorldTicker ResolveTicker()
        {
            if (_ticker != null) return _ticker;
            float now = Time.unscaledTime;
            if (now < _nextTickerLookup) return null;
            _nextTickerLookup = now + 2f;
            _ticker = FindAnyObjectByType<WorldTicker>(FindObjectsInactive.Include);
            return _ticker;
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
