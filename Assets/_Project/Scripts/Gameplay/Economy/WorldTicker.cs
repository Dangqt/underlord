using System;
using System.Collections.Generic;
using System.Reflection;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Raw data for one world cycle (WorldTicker): what changed over the cycle's Core ticks.
    /// Plain data only (no formatting — TickReportFormat in Underlord.UI builds the text).
    /// </summary>
    public sealed class WorldCycleReport
    {
        /// <summary>Day number of the new tick (GameClock.DayOf(state.tickIndex, config)).</summary>
        public int day;
        /// <summary>Core ticks advanced this cycle (== TicksPerCycle unless the ticker was stopped mid-cycle).</summary>
        public int ticksAdvanced;
        /// <summary>Net change in player.cleanCash over the cycle's ticks.</summary>
        public int cleanDelta;
        /// <summary>Net change in player.dirtyCash over the cycle's ticks.</summary>
        public int dirtyDelta;
        /// <summary>Net change in product units (every city's crate + the player's carried bottles) over the cycle's ticks.</summary>
        public int unitsDelta;
        /// <summary>World tick index after the last tick of the cycle.</summary>
        public long endTick;
        /// <summary>1-based index of this cycle since the ticker started (or since the last state replace).</summary>
        public int cycleIndex;
        /// <summary>WorldEvents logged during the cycle's ticks, oldest first (WorldState.log entries with tick == the tick that produced them).</summary>
        public List<WorldEvent> events = new List<WorldEvent>();

        /// <summary>True when nothing moved (no money, no units, no events).</summary>
        public bool IsQuiet
        {
            get { return cleanDelta == 0 && dirtyDelta == 0 && unitsDelta == 0 && (events == null || events.Count == 0); }
        }
    }

    /// <summary>
    /// Contract for the cycle report panel. Underlord.UI.WorldReportUI implements it: UL.UI
    /// references UL.Gameplay (not the other way round), so the ticker talks to the panel through
    /// this interface instead of the concrete UI type.
    /// </summary>
    public interface IWorldReportView
    {
        /// <summary>True while the report panel is showing (the ticker pauses while it is).</summary>
        bool IsVisible { get; }
        /// <summary>Shows the report (replaces any report already shown).</summary>
        void Show(WorldCycleReport report);
    }

    /// <summary>
    /// Drives Core's clock during live play. Nothing else in the Unity layer calls
    /// GameManager.AdvanceTick() (only editor/tests and the offline catch-up on load), so without
    /// this component underling production, wages and world events never fire while playing.
    ///
    /// One cycle = `secondsPerCycle` (1800 s = 30 real minutes, scaled Time.deltaTime) of real time = `ticksPerCycle`
    /// (24) Core ticks = one in-game day; each Core tick (1 in-game hour) comes every
    /// secondsPerCycle / ticksPerCycle (75 s = 1 in-game hour). PlanTickCount (pure, static) turns a frame delta
    /// into whole ticks + remainder, capped at 2 ticks per frame so a long hitch cannot
    /// fast-forward many ticks/cycles.
    ///
    /// Accumulation pauses while blocked (Update skips the frame; resumes automatically):
    ///   - running == false (serialized switch);
    ///   - any minigame running (MinigameDirector.IsActive);
    ///   - a dialogue is open (any DialogueRunner.IsOpen — UL.Gameplay; DialogueUI has no public
    ///     visibility flag, the runner is the authoritative state);
    ///   - a report panel is visible (any IWorldReportView.IsVisible, e.g. WorldReportUI);
    ///   - the away digest is showing (Underlord.UI.AwayDigestUI.IsShowing — duck-typed by
    ///     reflection because UL.Gameplay cannot reference UL.UI; the landed property is
    ///     IsShowing);
    ///   - any `pauseWhileOpen` component that is active and enabled.
    /// Without an active game (no GameManager / State / Config) Update simply does nothing.
    ///
    /// Each tick: GameManager.AdvanceTick(), then the clean/dirty cash delta, the product-unit
    /// delta (every CityState.crate + player.bottles, BottleStocks.Total) and the WorldEvents
    /// logged with that tick's index are accumulated. Every ticksPerCycle ticks the ticker builds
    /// a WorldCycleReport, resets the cycle counters, shows it on the report view (Show) and
    /// raises CycleCompleted(report). While that report is visible the built-in report blocker
    /// keeps the clock paused, so the next cycle starts after the panel is dismissed.
    ///
    /// Core clock lock (Wave A schedule spine, hands-loop.md §1.1): Core refuses AdvanceTick
    /// between 04:00 and 06:59 (GameManager.IsClockLocked) until Sleep() jumps to 07:00. While
    /// locked the ticker holds the cycle exactly like a pause - IsLocked is true, IsPaused includes
    /// it, Update neither accumulates nor ticks (IsBlocked keeps its blocker-only meaning; the
    /// locked state is exposed separately as IsLocked so the HUD can show "PAUSED · SLEEP") - and
    /// if AdvanceTick refuses a planned tick (the clock locked between the plan and the loop) the
    /// tick is not counted. StepOneTick also checks the bool AdvanceTick() result.
    ///
    /// Sleep() / tick discontinuity: GameEvents.OnTimeChanged is observed. The ticker's own ticks
    /// only move the baseline (_stepping); a tick that arrives while the ticker is NOT stepping
    /// came from outside (Sleep() advancing to 07:00 tick by tick, Travel, a bulk AdvanceTicks or
    /// a debug key): the partial cycle (sub-tick accumulator + cycle ticks / deltas / events) is
    /// dropped WITHOUT raising a report and the next cycle starts fresh from the new tick.
    /// CycleCount / LastReport are kept as they were (no wake report in this change - a WakeReport
    /// line on Sleep stays a follow-up for TickReportFormat / WorldReportUI).
    ///
    /// GameEvents.OnStateReplaced (NewGame / LoadGame) resets the partial accumulator + cycle
    /// counters (CycleCount back to 0) and re-seeds the tick baseline. OnEnable re-subscribes and
    /// rescans the scene for blockers. No WorldState writes: the clock, money, units and events
    /// all come from GameManager.
    ///
    /// Scene wiring (Mika): put WorldTicker on the CoreHost / GameRoot object (next to
    /// CityTravelService); assign `reportUi` = the WorldReportUI (or leave empty to auto-find the
    /// first IWorldReportView in the scene); `pauseWhileOpen` is optional.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldTicker : MonoBehaviour
    {
        /// <summary>At most this many Core ticks are advanced in one Update (a long hitch cannot fast-forward cycles).</summary>
        public const int MaxTicksPerFrame = 2;
        private const string AwayDigestTypeName = "Underlord.UI.AwayDigestUI";
        private const string AwayDigestVisibleProperty = "IsShowing";

        [Header("Clock")]
        [Tooltip("Real seconds (scaled time) for one world cycle. 1800 with ticksPerCycle 24 = one in-game day per 30 real minutes (75 s per in-game hour).")]
        [SerializeField] private float secondsPerCycle = 1800f;
        [Tooltip("Core clock ticks advanced per cycle (1 tick = 1 in-game hour). 24 = one in-game day.")]
        [SerializeField] private int ticksPerCycle = 24;
        [Tooltip("Off = the clock does not advance (IsPaused is true).")]
        [SerializeField] private bool running = true;

        [Header("Report")]
        [Tooltip("Report panel: any MonoBehaviour implementing IWorldReportView (e.g. WorldReportUI). Empty = the first IWorldReportView in the scene is found automatically.")]
        [SerializeField] private MonoBehaviour reportUi;
        [Tooltip("Optional extra blockers: the clock pauses while any of these components is active and enabled (e.g. a modal panel object that is SetActive(false) when closed).")]
        [SerializeField] private MonoBehaviour[] pauseWhileOpen = new MonoBehaviour[0];

        private float _accumulator;
        private int _cycleTicks;
        private int _cycleCleanDelta;
        private int _cycleDirtyDelta;
        private int _cycleUnitsDelta;
        private readonly List<WorldEvent> _cycleEvents = new List<WorldEvent>();
        private bool _sceneScanned;
        private IWorldReportView _foundView;
        private MonoBehaviour _awayDigest;
        private PropertyInfo _awayDigestVisible;
        private DialogueRunner[] _runners;
        private bool _warnedReportUi;
        private bool _stepping;
        private long _lastSeenTick = long.MinValue;
        // M-3 (Ada UI/UX audit): a cycle report finished while a UI screen above the HUD layer is open is
        // deferred here and shown by Update once the screen closes. _lastCloseCounter mirrors
        // UIScreenStackCore.Shared.CloseCounter so the report also waits one ticker frame after any close
        // (the UL.Gameplay equivalent of UIScreenStack.ClosedThisFrame; UL.Gameplay cannot see the shell).
        private WorldCycleReport _pendingReport;
        private int _lastCloseCounter = -1;
        private bool _screenClosedSinceLastUpdate;

        /// <summary>Raised at every cycle boundary with the finished report (after the report view is shown).</summary>
        public event Action<WorldCycleReport> CycleCompleted;

        /// <summary>Number of completed cycles since the ticker enabled / the last state replace.</summary>
        public int CycleCount { get; private set; }

        /// <summary>The most recent finished cycle report (null before the first cycle / after a state replace).</summary>
        public WorldCycleReport LastReport { get; private set; }

        /// <summary>Seconds (scaled) per cycle as serialized.</summary>
        public float SecondsPerCycle { get { return secondsPerCycle; } }

        /// <summary>Core ticks per cycle as serialized.</summary>
        public int TicksPerCycle { get { return ticksPerCycle; } }

        /// <summary>False when the serialized `running` switch is off.</summary>
        public bool Running { get { return running; } }

        /// <summary>0..1 progress through the current cycle: completed ticks plus the partial sub-tick time.</summary>
        public float CycleProgress01
        {
            get
            {
                if (ticksPerCycle <= 0 || secondsPerCycle <= 0f) return 0f;
                float perTick = secondsPerCycle / ticksPerCycle;
                float partial = perTick > 0f ? _accumulator / perTick : 0f;
                if (!(partial > 0f)) partial = 0f; // also catches NaN
                if (partial > 1f) partial = 1f;
                float progress = (_cycleTicks + partial) / ticksPerCycle;
                if (!(progress > 0f)) return 0f;
                return progress > 1f ? 1f : progress;
            }
        }

        /// <summary>
        /// 0..1 progress through the current in-game hour (tick): _accumulator / (secondsPerCycle / ticksPerCycle),
        /// clamped 0..1 (GameClock.SubTickFraction). 0 when not running, the Core clock is locked, a blocker holds
        /// the clock, or there is no active game / invalid timing. Allocation-free read-out (no per-frame allocs);
        /// drives smooth lighting (DayNightLightingRig) and the live HUD minute clock (HudController).
        /// Sub-tick time is DROPPED on any external tick discontinuity (Sleep / Travel / bulk AdvanceTicks): the
        /// same ResetPartialCycle path zeroes _accumulator, so this read-out (and ContinuousTimeOfDay01) snap back
        /// to a whole-hour boundary - correct, because a sleep jump is a hard cut, not a smooth slide.
        /// </summary>
        public float SubTickProgress01
        {
            get
            {
                if (!running || IsLocked || IsBlocked) return 0f;
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null || gm.Catalog == null) return 0f;
                return GameClock.SubTickFraction(_accumulator, secondsPerCycle, ticksPerCycle);
            }
        }

        /// <summary>
        /// Continuous normalized time of day 0..1 (0 = midnight): (GameClock.HourOf(tickIndex, cfg) +
        /// SubTickProgress01) / hoursPerDay, wrapped into [0, 1) by GameClock.ContinuousTimeOfDay01. Null-safe:
        /// without an active game (or with hoursPerDay &lt;= 0) returns the rig default
        /// GameClock.DefaultTimeOfDay01 (0.30, the rig's dusk reference). Allocation-free; see SubTickProgress01 for the
        /// discontinuity note (Sleep / Travel drop sub-tick time back to a whole-hour boundary).
        /// </summary>
        public float ContinuousTimeOfDay01
        {
            get
            {
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.State == null || gm.Config == null || gm.Config.hoursPerDay <= 0)
                    return GameClock.DefaultTimeOfDay01; // 0.30, matches DayNightLightingRig.DefaultTimeOfDay01
                return GameClock.ContinuousTimeOfDay01(gm.State.tickIndex, SubTickProgress01, gm.Config);
            }
        }

        /// <summary>True when the clock is held: not running, the Core clock is locked (04:00-06:59, see <see cref="IsLocked"/>) or a blocker is open (minigame, dialogue, report panel, away digest, pauseWhileOpen).</summary>
        public bool IsPaused { get { return !running || IsLocked || IsBlocked; } }

        /// <summary>
        /// True while the Core clock is locked (GameManager.IsClockLocked - ScheduleRules: 04:00-06:59
        /// by default, BalanceConfig.clockLockHour..wakeHour-1). The ticker holds the cycle (no
        /// accumulation, no ticks, progress frozen) until Sleep() moves the clock to wakeHour and
        /// drops the partial cycle. False without an active game.
        /// </summary>
        public bool IsLocked
        {
            get
            {
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.State == null || gm.Config == null) return false;
                return gm.IsClockLocked;
            }
        }

        /// <summary>True when a built-in or serialized blocker currently holds the clock (independent of `running` and of the Core clock lock, which is <see cref="IsLocked"/>).</summary>
        public bool IsBlocked
        {
            get
            {
                if (MinigameDirector.IsActive) return true;
                if (!_sceneScanned) ScanScene();
                if (AnyDialogueOpen()) return true;
                IWorldReportView view = ResolveReportView();
                if (view != null && view.IsVisible) return true;
                if (IsAwayDigestShowing()) return true;
                if (pauseWhileOpen != null)
                {
                    for (int i = 0; i < pauseWhileOpen.Length; i++)
                    {
                        if (IsBlockerOpen(pauseWhileOpen[i])) return true;
                    }
                }
                return false;
            }
        }

        // A pauseWhileOpen entry blocks while it is active+enabled AND, when it exposes a public bool IsVisible (the modal
        // panel scripts: CharacterSelectUI, SitDownUI, EndingUI), only while that panel is actually up - these scripts
        // live on the always-active HUD_Canvas root and toggle their panels with SetActive, so isActiveAndEnabled alone
        // would hold the clock paused forever (Mika's Gate F note). Reflection is cached per type; no per-frame allocs.
        private static readonly Dictionary<Type, PropertyInfo> _visibleProps = new Dictionary<Type, PropertyInfo>();

        private static bool IsBlockerOpen(MonoBehaviour blocker)
        {
            if (blocker == null || !blocker.isActiveAndEnabled) return false;
            Type t = blocker.GetType();
            PropertyInfo prop;
            if (!_visibleProps.TryGetValue(t, out prop))
            {
                prop = t.GetProperty("IsVisible", BindingFlags.Instance | BindingFlags.Public);
                if (prop != null && prop.PropertyType != typeof(bool)) prop = null;
                _visibleProps[t] = prop;
            }
            if (prop == null) return true;
            try { return (bool)prop.GetValue(blocker, null); }
            catch { return true; }
        }

        // ------------------------------------------------------------------ pure planner

        /// <summary>
        /// Pure sub-tick planner: how many whole Core ticks are due for `deltaSeconds` added to
        /// `accumulator`, and how much time carries into the next frame. One tick is
        /// secondsPerCycle / ticksPerCycle seconds. The result is capped at `maxPerFrame`
        /// (&lt;= 0 = no cap); when the cap bites, the backlog is dropped (remainder 0) so a long
        /// hitch or a long pause cannot fast-forward several ticks at once. `remainder` is always
        /// in [0, secondsPerTick). Invalid timing (secondsPerCycle &lt;= 0, ticksPerCycle &lt;= 0)
        /// yields (0, 0); negative or NaN inputs count as 0.
        /// </summary>
        public static (int ticks, float remainder) PlanTickCount(float deltaSeconds, float accumulator, float secondsPerCycle, int ticksPerCycle, int maxPerFrame = 2)
        {
            if (ticksPerCycle <= 0 || !(secondsPerCycle > 0f)) return (0, 0f);
            double secondsPerTick = (double)secondsPerCycle / ticksPerCycle;
            if (!(secondsPerTick > 0.0)) return (0, 0f);

            double acc = accumulator;
            double delta = deltaSeconds;
            if (!(acc > 0.0) || double.IsInfinity(acc)) acc = 0.0;
            if (!(delta > 0.0) || double.IsInfinity(delta)) delta = 0.0;
            double total = acc + delta;
            if (!(total > 0.0)) return (0, 0f);

            int raw = (int)Math.Floor(total / secondsPerTick + 1e-6);
            if (raw <= 0) return (0, (float)total);

            if (maxPerFrame > 0 && raw > maxPerFrame)
            {
                // Cap hit: advance the cap and drop the backlog.
                return (maxPerFrame, 0f);
            }

            double remainder = total - raw * secondsPerTick;
            if (!(remainder > 0.0)) remainder = 0.0;
            if (remainder >= secondsPerTick) remainder = 0.0; // float edge guard: never carry a full tick
            return (raw, (float)remainder);
        }

        // ------------------------------------------------------------------ product units

        /// <summary>
        /// Total product units in the world: every city's back-room crate (CityState.crate) plus
        /// the player's carried bottles (player.bottles) — BottleStocks.Total sums the stacks.
        /// Underling/station production raises it; moving units from a crate to the player does not.
        /// </summary>
        public static int CountProductUnits(WorldState state)
        {
            if (state == null) return 0;
            int total = 0;
            if (state.player != null && state.player.bottles != null) total += BottleStocks.Total(state.player.bottles);
            if (state.cities != null)
            {
                for (int i = 0; i < state.cities.Count; i++)
                {
                    CityState city = state.cities[i];
                    if (city != null && city.crate != null) total += BottleStocks.Total(city.crate);
                }
            }
            return total;
        }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnTimeChanged += HandleTimeChanged;
            _sceneScanned = false;
            _foundView = null;
            _awayDigest = null;
            _awayDigestVisible = null;
            _runners = null;
            _stepping = false;
            _lastSeenTick = CurrentTickOrMin();
            _pendingReport = null;
            _lastCloseCounter = -1;
            _screenClosedSinceLastUpdate = false;
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnTimeChanged -= HandleTimeChanged;
            _pendingReport = null;
            _lastCloseCounter = -1;
            _screenClosedSinceLastUpdate = false;
        }

        /// <summary>NewGame / LoadGame: drop the partial cycle (and the cycle counter), re-seed the tick baseline.</summary>
        private void HandleStateReplaced()
        {
            ResetPartialCycle();
            CycleCount = 0;
            LastReport = null;
            _pendingReport = null;
            _stepping = false;
            _lastSeenTick = CurrentTickOrMin();
        }

        /// <summary>
        /// GameEvents.OnTimeChanged. While the ticker itself is stepping (StepOneTick -> AdvanceTick)
        /// the event only moves the baseline. A tick that arrives while the ticker is NOT stepping
        /// came from outside the ticker (Sleep() advancing tick by tick to 07:00, Travel, a bulk
        /// AdvanceTicks, a debug key): it is a discontinuity - the partial cycle (sub-tick
        /// accumulator + cycle ticks / deltas / events) is dropped without a report and the ticker
        /// continues with a fresh cycle from the new tick. CycleCount / LastReport are kept.
        /// </summary>
        private void HandleTimeChanged(long tick)
        {
            if (_stepping)
            {
                _lastSeenTick = tick;
                return;
            }
            if (_lastSeenTick != long.MinValue && tick == _lastSeenTick) return;
            ResetPartialCycle();
            _lastSeenTick = tick;
        }

        /// <summary>Drops the partial cycle (sub-tick accumulator and the cycle ticks / deltas / events); CycleCount and LastReport are kept.</summary>
        private void ResetPartialCycle()
        {
            _accumulator = 0f;
            _cycleTicks = 0;
            _cycleCleanDelta = 0;
            _cycleDirtyDelta = 0;
            _cycleUnitsDelta = 0;
            _cycleEvents.Clear();
        }

        private static long CurrentTickOrMin()
        {
            GameManager gm = GameManager.Instance;
            return gm != null && gm.State != null ? gm.State.tickIndex : long.MinValue;
        }

        private void Update()
        {
            SyncScreenCloseGate();
            FlushPendingReport();
            if (!running) return;
            if (IsLocked) return;
            if (IsBlocked) return;
            float dt = Time.deltaTime;
            if (!(dt > 0f)) return;

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null || gm.Catalog == null) return;
            if (ticksPerCycle <= 0 || !(secondsPerCycle > 0f)) return;

            (int ticks, float remainder) plan = PlanTickCount(dt, _accumulator, secondsPerCycle, ticksPerCycle, MaxTicksPerFrame);
            _accumulator = plan.remainder;
            for (int i = 0; i < plan.ticks; i++)
            {
                if (!StepOneTick(gm)) break;
                if (_cycleTicks >= ticksPerCycle) CompleteCycle(gm);
            }
        }

        /// <summary>Advances one Core tick and folds its deltas + events into the current cycle. False when there is no state.</summary>
        private bool StepOneTick(GameManager gm)
        {
            WorldState state = gm.State;
            if (state == null || state.player == null) return false;

            int cleanBefore = state.player.cleanCash;
            int dirtyBefore = state.player.dirtyCash;
            int unitsBefore = CountProductUnits(state);

            bool advanced;
            _stepping = true;
            try { advanced = gm.AdvanceTick(); }
            finally { _stepping = false; }
            if (!advanced) return false; // Core refused the tick (clock locked 04:00-06:59): not counted, loop stops

            state = gm.State;
            if (state == null || state.player == null) return false;
            _lastSeenTick = state.tickIndex;

            _cycleTicks++;
            _cycleCleanDelta += state.player.cleanCash - cleanBefore;
            _cycleDirtyDelta += state.player.dirtyCash - dirtyBefore;
            _cycleUnitsDelta += CountProductUnits(state) - unitsBefore;
            CollectTickEvents(state, state.tickIndex);
            return true;
        }

        /// <summary>Appends the WorldEvents logged during `tick` (State.log is chronological, events carry the tick that logged them).</summary>
        private void CollectTickEvents(WorldState state, long tick)
        {
            List<WorldEvent> log = state != null ? state.log : null;
            if (log == null || log.Count == 0) return;

            int start = log.Count;
            for (int i = log.Count - 1; i >= 0; i--)
            {
                WorldEvent evt = log[i];
                if (evt == null) continue;
                if (evt.tick < tick) break;
                if (evt.tick == tick) start = i;
            }
            for (int i = start; i < log.Count; i++)
            {
                WorldEvent evt = log[i];
                if (evt != null && evt.tick == tick) _cycleEvents.Add(evt);
            }
        }

        private void CompleteCycle(GameManager gm)
        {
            WorldState state = gm.State;
            WorldCycleReport report = new WorldCycleReport();
            report.day = GameClock.DayOf(state != null ? state.tickIndex : 0L, gm.Config);
            report.ticksAdvanced = _cycleTicks;
            report.cleanDelta = _cycleCleanDelta;
            report.dirtyDelta = _cycleDirtyDelta;
            report.unitsDelta = _cycleUnitsDelta;
            report.endTick = state != null ? state.tickIndex : 0L;
            report.cycleIndex = CycleCount + 1;
            report.events.AddRange(_cycleEvents);

            _cycleTicks = 0;
            _cycleCleanDelta = 0;
            _cycleDirtyDelta = 0;
            _cycleUnitsDelta = 0;
            _cycleEvents.Clear();
            CycleCount++;
            LastReport = report;

            // M-3: never pop the report over an open UI screen above the HUD layer (vendor / container /
            // recipe / vehicle / map / phone LiveOverlay panels, Meta/System panels, title). Defer it;
            // Update shows the newest pending report once the screen closes.
            if (ReportBlocked())
            {
                _pendingReport = report;
            }
            else
            {
                _pendingReport = null;
                IWorldReportView view = ResolveReportView();
                if (view != null) view.Show(report);
            }

            Action<WorldCycleReport> handler = CycleCompleted;
            if (handler != null) handler(report);
        }

        // ------------------------------------------------------------------ M-3 report deferral

        /// <summary>
        /// True while a UI screen above the HUD layer owns the screen (UIScreenRules.WorldInputBlocked:
        /// LiveOverlay / Meta / System on top), while the front-end (Title / boot splash) is active, or on
        /// the first ticker Update after any screen closed (CloseCounter moved since the last Update).
        /// </summary>
        private bool ReportBlocked()
        {
            if (_screenClosedSinceLastUpdate) return true;
            try
            {
                if (Underlord.UI.UIScreenRules.FrontMenuActive) return true;
                return Underlord.UI.UIScreenRules.WorldInputBlocked;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Snapshots UIScreenStackCore.Shared.CloseCounter once per Update: a close since the last Update defers a report for this frame.</summary>
        private void SyncScreenCloseGate()
        {
            try
            {
                Underlord.UI.UIScreenStackCore stack = Underlord.UI.UIScreenStackCore.Shared;
                int closes = stack != null ? stack.CloseCounter : 0;
                if (_lastCloseCounter < 0)
                {
                    _lastCloseCounter = closes;
                    _screenClosedSinceLastUpdate = false;
                }
                else
                {
                    _screenClosedSinceLastUpdate = closes != _lastCloseCounter;
                    _lastCloseCounter = closes;
                }
            }
            catch (Exception)
            {
                _screenClosedSinceLastUpdate = false;
            }
        }

        /// <summary>Shows a deferred cycle report once no UI screen blocks it and no other blocker holds the HUD; keeps the newest report queued otherwise.</summary>
        private void FlushPendingReport()
        {
            if (_pendingReport == null) return;
            if (ReportBlocked()) return;
            if (IsBlocked) return;
            IWorldReportView view = ResolveReportView();
            WorldCycleReport report = _pendingReport;
            _pendingReport = null;
            if (view != null) view.Show(report);
        }

        // ------------------------------------------------------------------ blockers / report view

        /// <summary>The assigned report panel (a MonoBehaviour implementing IWorldReportView), else the first one found in the scene.</summary>
        private IWorldReportView ResolveReportView()
        {
            IWorldReportView assigned = reportUi as IWorldReportView;
            if (assigned != null) return assigned;
            if (reportUi != null && !_warnedReportUi)
            {
                _warnedReportUi = true;
                Debug.LogWarning("WorldTicker: reportUi '" + reportUi.GetType().Name + "' does not implement IWorldReportView; looking for a report panel in the scene instead.");
            }
            if (!_sceneScanned) ScanScene();
            return _foundView;
        }

        private void ScanScene()
        {
            _sceneScanned = true;
            _runners = FindObjectsByType<DialogueRunner>(FindObjectsInactive.Include);
            MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
            for (int i = 0; i < all.Length; i++)
            {
                MonoBehaviour mb = all[i];
                if (mb == null) continue;
                if (_foundView == null)
                {
                    IWorldReportView view = mb as IWorldReportView;
                    if (view != null) _foundView = view;
                }
                if (_awayDigest == null && mb.GetType().FullName == AwayDigestTypeName)
                {
                    _awayDigest = mb;
                    _awayDigestVisible = mb.GetType().GetProperty(AwayDigestVisibleProperty, BindingFlags.Instance | BindingFlags.Public);
                }
            }
        }

        private bool AnyDialogueOpen()
        {
            if (_runners == null) return false;
            for (int i = 0; i < _runners.Length; i++)
            {
                DialogueRunner runner = _runners[i];
                if (runner != null && runner.isActiveAndEnabled && runner.IsOpen) return true;
            }
            return false;
        }

        private bool IsAwayDigestShowing()
        {
            if (_awayDigest == null || _awayDigestVisible == null) return false;
            if (!_awayDigest.isActiveAndEnabled) return false;
            object value = _awayDigestVisible.GetValue(_awayDigest, null);
            return value is bool && (bool)value;
        }
    }
}
