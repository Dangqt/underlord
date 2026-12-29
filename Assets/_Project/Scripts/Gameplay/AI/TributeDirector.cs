using System;
using System.Reflection;
using UnityEngine;
using Underlord.Core;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Phase 2 — watches the weekly tribute bill (TributeStatus.phase "due" / "stalled") and opens
    /// the Tribute Prompt (Underlord.UI.TributePromptUI, screen id "tribute", Meta layer) once per
    /// due period. Put one on RuntimeRoot/GameRoot next to BustedDirector (main wires it; zero
    /// serialized fields — everything is read from GameManager.Instance).
    ///
    /// Rules:
    ///   - New due period (TributeStatus.dueTick != the announced one): show the prompt. If the
    ///     panel is already open (opened by someone else) it is adopted instead of re-shown.
    ///   - Same due period, panel open: nothing to do (no re-show, no re-entrancy).
    ///   - The panel just closed: if TributePromptUI.LastClosedSnoozed (Esc / Remind me later /
    ///     Close() — no Pay / Default resolved) the director snoozes; otherwise (paid, defaulted,
    ///     external close) it does NOT reopen for this due period.
    ///   - Snoozed: re-prompt when the in-game hour changes (GameClock.HourOf(tick)) OR once when
    ///     the deadline is near (TributeStatus.ticksLeft &lt;= SnoozeDeadlineTicks = 6); a repeated
    ///     snooze inside the last 6 ticks waits for the next hour change, never loops.
    ///   - Phase "idle" / "over" (or no game): state resets, so the next week prompts again.
    ///   - Never writes Core state; shows through duck-typed reflection (UL.Gameplay cannot
    ///     reference UL.UI): a MonoBehaviour whose full type name is "Underlord.UI.TributePromptUI"
    ///     (else Type.GetType("Underlord.UI.TributePromptUI, UL.UI")) → static bool
    ///     ShowFor(GameManager). No panel / a throw → nothing shown, retried on the next Poll.
    ///   - Payment presentation: listens to GameEvents.OnWorldEvent for Core's tribute_paid
    ///     event (WorldEventTypes.TributePaid - raised by GameManager.TryPayTributeClean and by
    ///     the weekly tick payment) and plays one VFX_CashBurst (VfxSpawner) near the player,
    ///     1.2 m up. One burst per event (same-frame duplicate guarded); VfxSpawner no-ops
    ///     silently when Resources/VFX/VFX_CashBurst is not present yet.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TributeDirector : MonoBehaviour
    {
        public const string PromptUiTypeName = "Underlord.UI.TributePromptUI";
        public const string PromptUiAssemblyQualified = "Underlord.UI.TributePromptUI, UL.UI";
        public const string PromptUiShowMethod = "ShowFor";
        /// <summary>A snoozed prompt re-opens (once) when ticksLeft &lt;= this many ticks.</summary>
        public const int SnoozeDeadlineTicks = 6;

        /// <summary>Height above the player root where the tribute cash burst plays (metres).</summary>
        public const float TributeFxHeight = 1.2f;

        private long _announcedDueTick;
        private bool _snoozed;
        private int _snoozeHour = -1;
        private bool _deadlinePrompted;
        private bool _panelOpenTracked;

        // Tribute cash-burst presentation (tribute_paid world event -> VFX_CashBurst).
        private Transform _fxPlayerProbe;
        private float _fxPlayerProbeRetry;
        private int _lastFxFrame = -1;

        /// <summary>True while a prompt has been shown (or adopted) for the current due period.</summary>
        public bool Announced { get; private set; }

        /// <summary>State tick of the last prompt shown (0 before the first).</summary>
        public long LastPromptTick { get; private set; }

        /// <summary>The due tick the current announcement belongs to (0 = none).</summary>
        public long AnnouncedDueTick { get { return _announcedDueTick; } }

        /// <summary>True after a snooze (Esc / Remind me later) until the prompt re-opens or the period ends.</summary>
        public bool Snoozed { get { return _snoozed; } }

        /// <summary>True while the Tribute Prompt panel is on screen (reads TributePromptUI.IsOpen by reflection).</summary>
        public bool IsOpen
        {
            get
            {
                try
                {
                    MonoBehaviour mb = FindPromptUi();
                    if (mb == null) return false;
                    PropertyInfo prop = mb.GetType().GetProperty("IsOpen", BindingFlags.Public | BindingFlags.Instance);
                    if (prop == null) return false;
                    object v = prop.GetValue(mb);
                    return v is bool && (bool)v;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>Clears the announcement + snooze state (tests / a forced re-prompt). Does not touch Core state.</summary>
        public void ResetAnnounce()
        {
            _announcedDueTick = 0;
            Announced = false;
            _snoozed = false;
            _snoozeHour = -1;
            _deadlinePrompted = false;
            _panelOpenTracked = false;
        }

        private void OnEnable()
        {
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            GameEvents.OnWorldEvent += HandleWorldEvent;
        }

        private void OnDisable()
        {
            GameEvents.OnWorldEvent -= HandleWorldEvent;
        }

        private void Update()
        {
            Poll();
        }

        /// <summary>
        /// Presentation hook for Core's real payment event: WorldEventTypes.TributePaid
        /// ("tribute_paid", logged by TributeRules.PayCore when the weekly quota is paid -
        /// manually through TryPayTributeClean or by the weekly tick). Plays one VFX_CashBurst
        /// near the player, TributeFxHeight metres up. Other events, null events, a missing
        /// player/camera and repeated events in the same frame are ignored. Never throws.
        /// </summary>
        private void HandleWorldEvent(WorldEvent worldEvent)
        {
            if (worldEvent == null || worldEvent.type != WorldEventTypes.TributePaid) return;
            int frame = Time.frameCount;
            if (frame == _lastFxFrame) return;
            Transform player = ResolveFxPlayer();
            if (player == null) return;
            _lastFxFrame = frame;
            VfxSpawner.Play("VFX_CashBurst", player.position + Vector3.up * TributeFxHeight);
        }

        /// <summary>The player root: parent of Camera.main (same rule as the NPC / SalePoint probes), cached; a missing camera is retried at most every 0.5 s.</summary>
        private Transform ResolveFxPlayer()
        {
            if (_fxPlayerProbe != null) return _fxPlayerProbe;
            float now = Time.time;
            if (now < _fxPlayerProbeRetry) return null;
            _fxPlayerProbeRetry = now + 0.5f;
            Camera cam = Camera.main;
            if (cam != null && cam.transform != null && cam.transform.parent != null) _fxPlayerProbe = cam.transform.parent;
            return _fxPlayerProbe;
        }

        /// <summary>One reconciliation pass (Update calls this; tests / EditMode call it directly). Never throws.</summary>
        public void Poll()
        {
            // Main menu / modal hygiene: never auto-open the tribute prompt while another screen blocks the world
            // (Title over the auto-loaded save at boot, boot splash, pause, settings, ...). Once announced, Poll keeps
            // reconciling so an open panel still tracks its close.
            if (!Announced && (Underlord.UI.UIScreenRules.FrontMenuActive || Underlord.UI.UIScreenRules.WorldInputBlocked)) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null)
            {
                ResetAnnounce();
                return;
            }
            TributeStatus status = gm.TributeStatus;
            if (status == null)
            {
                ResetAnnounce();
                return;
            }
            bool openPhase = status.phase == "due" || status.phase == "stalled";
            if (!openPhase)
            {
                ResetAnnounce();
                return;
            }

            // New due period: prompt (or adopt a panel someone already opened).
            if (_announcedDueTick != status.dueTick)
            {
                _deadlinePrompted = false;
                if (IsOpen)
                {
                    MarkAnnounced(gm, status, 0);
                    return;
                }
                if (TryShow(gm)) MarkAnnounced(gm, status, 0);
                return;
            }

            // Same due period: detect the panel closing.
            if (_panelOpenTracked)
            {
                if (IsOpen) return;
                _panelOpenTracked = false;
                bool snoozed = WasLastCloseSnooze();
                if (snoozed)
                {
                    _snoozed = true;
                    _snoozeHour = CurrentHour(gm);
                }
                else
                {
                    _snoozed = false;   // paid / defaulted / closed elsewhere: do not reopen this period
                }
                return;
            }
            if (!_snoozed) return;

            // Snoozed: re-prompt on the next in-game hour, or once when the deadline is near.
            int hour = CurrentHour(gm);
            bool hourChanged = _snoozeHour < 0 || hour != _snoozeHour;
            bool deadlineNear = !_deadlinePrompted && status.ticksLeft <= SnoozeDeadlineTicks;
            if (!hourChanged && !deadlineNear) return;
            if (TryShow(gm))
            {
                MarkAnnounced(gm, status, deadlineNear ? 1 : 0);
            }
        }

        private void MarkAnnounced(GameManager gm, TributeStatus status, int deadlineFlag)
        {
            _announcedDueTick = status.dueTick;
            Announced = true;
            _snoozed = false;
            _snoozeHour = -1;
            _panelOpenTracked = true;
            if (deadlineFlag == 1) _deadlinePrompted = true;
            LastPromptTick = gm.State.tickIndex;
        }

        // ------------------------------------------------------------------ reflection (UL.UI is not referenced by UL.Gameplay)

        private static MonoBehaviour FindPromptUi()
        {
            try
            {
                MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
                if (all == null) return null;
                for (int i = 0; i < all.Length; i++)
                {
                    MonoBehaviour mb = all[i];
                    if (mb != null && mb.GetType().FullName == PromptUiTypeName) return mb;
                }
            }
            catch (Exception)
            {
            }
            return null;
        }

        private static bool TryShow(GameManager gm)
        {
            if (gm == null) return false;
            Type type = null;
            try
            {
                MonoBehaviour mb = FindPromptUi();
                if (mb != null) type = mb.GetType();
                if (type == null) type = Type.GetType(PromptUiAssemblyQualified);
            }
            catch (Exception)
            {
                return false;
            }
            if (type == null) return false;
            MethodInfo show;
            try
            {
                show = type.GetMethod(PromptUiShowMethod, BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(GameManager) }, null);
            }
            catch (Exception)
            {
                show = null;
            }
            if (show == null) return false;
            try
            {
                object result = show.Invoke(null, new object[] { gm });
                return result is bool && (bool)result;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool WasLastCloseSnooze()
        {
            try
            {
                MonoBehaviour mb = FindPromptUi();
                if (mb == null) return false;
                PropertyInfo prop = mb.GetType().GetProperty("LastClosedSnoozed", BindingFlags.Public | BindingFlags.Instance);
                if (prop == null) return false;
                object v = prop.GetValue(mb);
                return v is bool && (bool)v;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static int CurrentHour(GameManager gm)
        {
            if (gm == null || gm.State == null) return 0;
            if (gm.Config != null) return GameClock.HourOf(gm.State.tickIndex, gm.Config);
            return (int)(((gm.State.tickIndex % 24) + 24) % 24);
        }
    }
}
