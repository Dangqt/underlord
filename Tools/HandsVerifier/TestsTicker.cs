using System;
using System.Collections.Generic;
using System.Reflection;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.HandsVerifier
{
    /// <summary>Test blocker for the IsVisible-aware pauseWhileOpen check (same shape as CharacterSelectUI / SitDownUI / EndingUI).</summary>
    public sealed class VisiblePauseBlocker : MonoBehaviour
    {
        public bool IsVisible { get; set; }
    }

    public static partial class Tests
    {
        // =================================================================== WorldTicker: Core clock lock

        private static void Ticker_Lock_0400_NoTick_IsLockedIsPaused_NotBlocked()
        {
            GameManager gm = NewGame();                     // tick 7 = Day 1 07:00
            WorldReportUI view = NewReportStub();
            WorldTicker ticker = NewTicker(24f, 24, true, view);
            Check.Equal(7L, gm.State.tickIndex, "fixture starts at tick 7 (07:00)");
            Check.False(ticker.IsLocked, "07:00 not locked");
            Check.False(ticker.IsPaused, "07:00 not paused");
            Check.False(ticker.IsBlocked, "07:00 not blocked");

            gm.AdvanceTicks(20);                            // tick 27 = Day 2 03:00 (bulk advance: ticker baseline follows)
            Check.Equal(27L, gm.State.tickIndex, "tick 27 = 03:00");
            Check.False(ticker.IsLocked, "03:00 not locked");
            Check.False(ticker.IsPaused, "03:00 not paused");

            TickTicker(ticker, 1f);                         // 03:00 -> 04:00 is allowed (Core: "the tick from 03:00 to 04:00 is allowed")
            Check.Equal(28L, gm.State.tickIndex, "03:00 -> 04:00 tick allowed");
            Check.True(gm.IsClockLocked, "Core clock locked at 04:00");
            Check.Equal(SchedulePhase.Locked, gm.CurrentPhase, "CurrentPhase Locked");
            Check.True(ticker.IsLocked, "ticker.IsLocked true at 04:00");
            Check.True(ticker.IsPaused, "ticker.IsPaused true while locked");
            Check.False(ticker.IsBlocked, "IsBlocked stays blocker-only (no blocker open)");
            Check.Near(1f / 24f, ticker.CycleProgress01, 1e-4f, "progress = 1/24 after the allowed 03:00 -> 04:00 tick");

            Check.False(gm.AdvanceTick(), "Core AdvanceTick refuses while locked");

            TickTicker(ticker, 1f);
            TickTicker(ticker, 1f);
            TickTicker(ticker, 0.5f);
            Check.Equal(28L, gm.State.tickIndex, "no ticks while the clock is locked");
            Check.Near(1f / 24f, ticker.CycleProgress01, 1e-4f, "no accumulation while locked (progress frozen, accumulator untouched)");
            Check.True(ticker.IsLocked && ticker.IsPaused && !ticker.IsBlocked, "still locked / paused / not blocked");
            Check.Equal(0, view.Shown.Count, "no report while locked");
            Check.Equal(0, ticker.CycleCount, "CycleCount 0");
            Check.Equal(0, Debug.Warnings.Count, "no warnings");
        }

        private static void Ticker_Sleep_WakesAt0700_ResetsPartialCycle_NoReport()
        {
            GameManager gm = NewGame();
            WorldReportUI view = NewReportStub();
            WorldTicker ticker = NewTicker(24f, 24, true, view);
            gm.AdvanceTicks(21);                            // tick 28 = Day 2 04:00 (locked)
            Check.Equal(28L, gm.State.tickIndex, "tick 28 = 04:00");
            Check.True(ticker.IsLocked, "locked before Sleep");

            int slept = gm.Sleep();                         // 04:00 -> 07:00 = 3 ticks
            Check.Equal(3, slept, "Sleep from 04:00 advances 3 ticks to 07:00");
            Check.Equal(31L, gm.State.tickIndex, "wakes at tick 31 = Day 2 07:00");
            Check.Equal(SchedulePhase.Morning, gm.CurrentPhase, "wake lands in Morning");
            Check.False(gm.IsClockLocked, "clock unlocked after Sleep");
            Check.False(ticker.IsLocked, "ticker.IsLocked false after Sleep");
            Check.False(ticker.IsPaused, "ticker.IsPaused false after Sleep");
            Check.False(ticker.IsBlocked, "not blocked");
            Check.Equal(0f, ticker.CycleProgress01, "partial cycle progress reset to 0");
            Check.Equal(0f, (float)GetField(ticker, "_accumulator"), "partial cycle accumulator reset to 0");
            Check.Equal(0, (int)GetField(ticker, "_cycleTicks"), "partial cycle tick counter reset to 0");
            Check.Equal(0, ticker.CycleCount, "CycleCount unchanged by Sleep (no report)");
            Check.True(ticker.LastReport == null, "LastReport stays null");
            Check.Equal(0, view.Shown.Count, "no WorldCycleReport raised on Sleep (kept simple; wake report is a follow-up)");
            Check.False(view.IsVisible, "report panel not shown on Sleep");

            TickTicker(ticker, 1f);                         // 07:00 -> 08:00
            Check.Equal(32L, gm.State.tickIndex, "07:00 -> 08:00 tick advances after wake");
            Check.Near(1f / 24f, ticker.CycleProgress01, 1e-4f, "fresh cycle progress 1/24 after wake");
            Check.Equal(0, ticker.CycleCount, "no cycle completed yet");
        }

        private static void Ticker_LockedTick_SecondTickInFrame_RefusedNotCounted()
        {
            GameManager gm = NewGame();
            gm.AdvanceTicks(20);                            // tick 27 = 03:00
            WorldReportUI view = NewReportStub();
            WorldTicker ticker = NewTicker(2f, 2, true, view); // 1 s per tick, 2-tick cycle

            TickTicker(ticker, 2f);                         // plan says 2 ticks: 03:00 -> 04:00 counted, 04:00 refused
            Check.Equal(28L, gm.State.tickIndex, "only the first of the two planned ticks advanced");
            Check.Equal(0, ticker.CycleCount, "refused second tick is not counted (no cycle completed)");
            Check.Equal(0, view.Shown.Count, "no report raised");
            Check.Near(0.5f, ticker.CycleProgress01, 1e-4f, "progress 1 of 2 ticks (the refused tick did not count)");
            Check.True(ticker.IsLocked, "locked after the 04:00 tick");

            TickTicker(ticker, 1f);
            Check.Equal(28L, gm.State.tickIndex, "still tick 28");
            Check.Near(0.5f, ticker.CycleProgress01, 1e-4f, "progress frozen at 1/2");
        }

        private static void Ticker_Sleep_DropsPartialAccumulator_FreshCycleAfterWake()
        {
            GameManager gm = NewGame();
            WorldTicker ticker = NewTicker(10f, 10, true, null); // 1 s per tick, 10-tick cycle
            gm.AdvanceTicks(20);                            // tick 27 = 03:00
            TickTicker(ticker, 0.6f);                       // accumulator 0.6
            Check.Equal(27L, gm.State.tickIndex, "no tick yet at 0.6 s");
            Check.Near(0.06f, ticker.CycleProgress01, 1e-4f, "progress 0.06 from the partial sub-tick time");
            Check.Near(0.6f, (float)GetField(ticker, "_accumulator"), 1e-5f, "accumulator 0.6");

            int slept = gm.Sleep();                         // 03:00 -> 07:00 = 4 ticks (28, 29, 30, 31)
            Check.Equal(4, slept, "Sleep from 03:00 advances 4 ticks");
            Check.Equal(31L, gm.State.tickIndex, "wake tick 31 = 07:00");
            Check.Equal(0f, ticker.CycleProgress01, "progress reset after the Sleep tick jump");
            Check.Near(0f, (float)GetField(ticker, "_accumulator"), 1e-6f, "accumulator dropped by the Sleep jump");

            TickTicker(ticker, 0.5f);                       // fresh: 0.5 s (not 1.1 s)
            Check.Equal(31L, gm.State.tickIndex, "0.5 s after wake: no tick (accumulator restarted at 0)");
            Check.Near(0.05f, ticker.CycleProgress01, 1e-4f, "progress 0.05");
            TickTicker(ticker, 0.5f);                       // 1.0 s -> tick 32 (08:00)
            Check.Equal(32L, gm.State.tickIndex, "1.0 s after wake: tick 32 = 08:00");
            Check.Near(0.1f, ticker.CycleProgress01, 1e-4f, "progress 0.1 (1 of 10 ticks)");
        }

        private static void Ticker_ExternalAdvanceTick_ResetsPartialCycle()
        {
            GameManager gm = NewGame();
            WorldTicker ticker = NewTicker(10f, 10, true, null);
            TickTicker(ticker, 0.6f);
            Check.Near(0.06f, ticker.CycleProgress01, 1e-4f, "progress 0.06 before the external tick");
            Check.True(gm.AdvanceTick(), "external AdvanceTick 07:00 -> 08:00");
            Check.Equal(8L, gm.State.tickIndex, "tick 8");
            Check.Equal(0f, ticker.CycleProgress01, "external tick (OnTimeChanged while not stepping) drops the partial cycle");
            TickTicker(ticker, 0.5f);
            Check.Near(0.05f, ticker.CycleProgress01, 1e-4f, "fresh cycle: 0.5 s -> progress 0.05");
            Check.Equal(8L, gm.State.tickIndex, "no tick yet at 0.5 s");
            Check.True(gm.AdvanceTick(), "external AdvanceTick 08:00 -> 09:00");
            Check.Equal(0f, ticker.CycleProgress01, "second external tick also drops the partial cycle");
            // Same tick repeated (no change) does not wipe a running partial cycle.
            TickTicker(ticker, 0.4f);
            GameEvents.RaiseTimeChanged(gm.State.tickIndex);
            Check.Near(0.04f, ticker.CycleProgress01, 1e-4f, "OnTimeChanged with the same tick keeps the partial cycle");
        }

        private static void Ticker_ExistingApi_And_Blockers_Unchanged()
        {
            Type t = typeof(WorldTicker);
            string[] props = { "CycleCount", "LastReport", "SecondsPerCycle", "TicksPerCycle", "Running", "CycleProgress01", "IsPaused", "IsBlocked", "IsLocked" };
            for (int i = 0; i < props.Length; i++)
            {
                PropertyInfo p = t.GetProperty(props[i], BindingFlags.Public | BindingFlags.Instance);
                Check.True(p != null, "public property " + props[i] + " present");
            }
            Check.True(t.GetEvent("CycleCompleted", BindingFlags.Public | BindingFlags.Instance) != null, "CycleCompleted event present");
            Check.Equal(2, WorldTicker.MaxTicksPerFrame, "MaxTicksPerFrame unchanged 2");
            Check.True(t.GetMethod("PlanTickCount", BindingFlags.Public | BindingFlags.Static) != null, "static PlanTickCount present");
            Check.True(t.GetMethod("CountProductUnits", BindingFlags.Public | BindingFlags.Static) != null, "static CountProductUnits present");
            Check.Equal(1, t.GetConstructors(BindingFlags.Public | BindingFlags.Instance).Length, "public parameterless ctor (AddComponent)");

            GameManager gm = NewGame();
            WorldReportUI view = NewReportStub();
            VisiblePauseBlocker blocker = Attach<VisiblePauseBlocker>("CharacterSelectUI");
            blocker.IsVisible = false;
            WorldTicker ticker = NewTicker(10f, 10, true, view, new MonoBehaviour[] { blocker });
            Check.False(ticker.IsPaused || ticker.IsBlocked || ticker.IsLocked, "fresh ticker: unpaused, unblocked, unlocked");

            // Main agent's IsVisible-aware pauseWhileOpen patch stays: active blocker with IsVisible=false does not block.
            TickTicker(ticker, 1f);
            Check.Equal(8L, gm.State.tickIndex, "blocker with IsVisible=false does not hold the clock");
            blocker.IsVisible = true;
            Check.True(ticker.IsBlocked && ticker.IsPaused && !ticker.IsLocked, "blocker with IsVisible=true blocks");
            TickTicker(ticker, 1f);
            Check.Equal(8L, gm.State.tickIndex, "blocked: no tick");
            blocker.IsVisible = false;
            Check.False(ticker.IsBlocked, "unblocked again");

            Check.True(MinigameDirector.TryBegin("still_pressure"), "real MinigameDirector starts still_pressure");
            Check.True(ticker.IsBlocked && ticker.IsPaused, "minigame blocks");
            TickTicker(ticker, 1f);
            Check.Equal(8L, gm.State.tickIndex, "minigame: no tick");
            MinigameDirector.Cancel();
            Check.False(MinigameDirector.IsActive, "real MinigameDirector idle after Cancel");

            SetField(ticker, "running", false);
            Check.True(ticker.IsPaused && !ticker.IsBlocked, "running=false: paused but not blocked");
            TickTicker(ticker, 1f);
            Check.Equal(8L, gm.State.tickIndex, "running=false: no tick");
            SetField(ticker, "running", true);

            view.IsVisible = true;
            Check.True(ticker.IsBlocked && ticker.IsPaused, "report view visible blocks");
            TickTicker(ticker, 1f);
            Check.Equal(8L, gm.State.tickIndex, "report visible: no tick");
            view.IsVisible = false;
            Check.False(ticker.IsBlocked, "report dismissed");

            TickTicker(ticker, 0.6f);
            Check.True(ticker.CycleProgress01 > 0f, "partial accumulation before state replace");
            GameEvents.RaiseStateReplaced();
            Check.Equal(0f, ticker.CycleProgress01, "OnStateReplaced resets the partial cycle");
            Check.Equal(0, ticker.CycleCount, "CycleCount reset to 0");
            Check.True(ticker.LastReport == null, "LastReport cleared");
            TickTicker(ticker, 1f);
            Check.Equal(9L, gm.State.tickIndex, "ticks resume after state replace");
        }

        private static void Ticker_NoGame_IsLockedFalse_UpdateNoOp()
        {
            SetInstance(null);
            WorldTicker ticker = NewTicker(10f, 10, true, null);
            Check.False(ticker.IsLocked, "no game: IsLocked false");
            Check.False(ticker.IsPaused, "no game: not paused (running true, no blockers)");
            Check.False(ticker.IsBlocked, "no game: not blocked");
            TickTicker(ticker, 1f);
            Check.Equal(0f, ticker.CycleProgress01, "no game: Update does nothing");
            Check.Equal(0, ticker.CycleCount, "no game: no cycle");
        }

        private static void Ticker_CycleRollover_Unlocked_ReportAndPause()
        {
            GameManager gm = NewGame();
            WorldReportUI view = NewReportStub();
            WorldTicker ticker = NewTicker(2f, 2, true, view); // 1 s per tick, 2-tick cycle
            TickTicker(ticker, 1f);                         // tick 8
            Check.Equal(8L, gm.State.tickIndex, "tick 8");
            Check.Equal(0, ticker.CycleCount, "no cycle yet");
            Check.Near(0.5f, ticker.CycleProgress01, 1e-4f, "progress 1/2");
            TickTicker(ticker, 1f);                         // tick 9 -> cycle complete
            Check.Equal(9L, gm.State.tickIndex, "tick 9");
            Check.Equal(SchedulePhase.Day, gm.CurrentPhase, "tick 9 is Day (08:00-17:59)");
            Check.Equal(1, ticker.CycleCount, "CycleCount 1");
            Check.Equal(1, view.Shown.Count, "report shown");
            Check.Equal(1, ticker.LastReport.day, "report day 1");
            Check.Equal(2, ticker.LastReport.ticksAdvanced, "report ticksAdvanced 2");
            Check.Equal(9L, ticker.LastReport.endTick, "report endTick 9");
            Check.Equal(1, ticker.LastReport.cycleIndex, "report cycleIndex 1");
            Check.Equal(0f, ticker.CycleProgress01, "progress reset for the next cycle");
            Check.True(ticker.IsBlocked && ticker.IsPaused && !ticker.IsLocked, "paused by the visible report while unlocked");
            TickTicker(ticker, 1f);
            Check.Equal(9L, gm.State.tickIndex, "no tick while the report is visible");
            view.IsVisible = false;
            TickTicker(ticker, 1f);
            Check.Equal(10L, gm.State.tickIndex, "tick 10 after dismissing the report");
            Check.Near(0.5f, ticker.CycleProgress01, 1e-4f, "new cycle progress 1/2");
        }

        // =================================================================== WorldCycleHud instance (real ticker)

        private static void AssertColor(Color actual, float r, float g, float b, float a, string label)
        {
            Check.Near(r, actual.r, 1e-4f, label + " r");
            Check.Near(g, actual.g, 1e-4f, label + " g");
            Check.Near(b, actual.b, 1e-4f, label + " b");
            Check.Near(a, actual.a, 1e-4f, label + " a");
        }

        private static void Hud_Locked_PausedSleep_And_LockedPhaseLine_ThenWake()
        {
            GameManager gm = NewGame();
            gm.AdvanceTicks(20);                            // tick 27 = Day 2 03:00
            WorldReportUI view = NewReportStub();           // IsVisible false
            WorldTicker ticker = NewTicker(24f, 24, true, view);
            Text phaseText, pausedText;
            Image ring, chipBack;
            WorldCycleHud hud = NewHud(ticker, out phaseText, out pausedText, out ring, out chipBack);

            // 03:00 Day 2, Night phase, full cycle left: "Night · 24s left"
            Check.Equal("Night \u00B7 24s left", hud.PhaseLine, "03:00 phase line");
            Check.Equal(hud.PhaseLine, phaseText.text, "phase text written");
            Check.False(hud.PausedShown, "not paused at 03:00");
            Check.Equal("", hud.PausedLine, "no paused line at 03:00");
            Check.False(pausedText.gameObject.activeSelf, "paused text hidden");
            AssertColor(ring.color, 1f, 0.8235294f, 0.4784314f, 1f, "ring amber while running");
            Check.Near(0f, ring.fillAmount, 1e-5f, "ring fill 0");

            TickTicker(ticker, 1f);                         // 03:00 -> 04:00 = tick 28 (locked)
            Check.Equal(28L, gm.State.tickIndex, "tick 28 = 04:00");
            RefreshHud(hud);
            Check.Equal("LOCKED \u00B7 SLEEP \u2014 go to bed", hud.PhaseLine, "locked phase line");
            Check.Equal("LOCKED \u00B7 SLEEP \u2014 go to bed", phaseText.text, "locked phase text");
            Check.True(hud.PausedShown, "paused chip shown while locked");
            Check.Equal("PAUSED \u00B7 SLEEP", hud.PausedLine, "paused chip PAUSED · SLEEP");
            Check.Equal("PAUSED \u00B7 SLEEP", pausedText.text, "paused text written");
            Check.True(pausedText.gameObject.activeSelf, "paused text shown");
            Check.Near(1f / 24f, ring.fillAmount, 1e-4f, "ring fill = frozen progress 1/24");
            AssertColor(ring.color, 0.7450981f, 0.7843137f, 0.8470588f, 1f, "ring muted while locked");
            AssertColor(chipBack.color, 0.1411765f, 0.1019608f, 0.1098039f, 0.86f, "chip background paused tint");

            TickTicker(ticker, 1f);
            RefreshHud(hud);
            Check.Equal(28L, gm.State.tickIndex, "still locked: no tick");
            Check.Equal("LOCKED \u00B7 SLEEP \u2014 go to bed", hud.PhaseLine, "locked phase line stays");
            Check.Equal("PAUSED \u00B7 SLEEP", hud.PausedLine, "paused line stays");
            Check.Near(1f / 24f, ring.fillAmount, 1e-4f, "ring frozen while locked");

            // Locked takes precedence over a visible report for the paused token (hands-loop: PAUSED · SLEEP shown whenever locked).
            view.IsVisible = true;
            RefreshHud(hud);
            Check.Equal("PAUSED \u00B7 SLEEP", hud.PausedLine, "locked wins the paused token over a visible report");
            view.IsVisible = false;

            // Sleep 04:00 -> 07:00 (3 ticks): wake up, unlocked, partial cycle reset
            int slept = gm.Sleep();
            Check.Equal(3, slept, "Sleep 04:00 -> 07:00");
            Check.Equal(31L, gm.State.tickIndex, "tick 31 = Day 2 07:00");
            RefreshHud(hud);
            Check.False(ticker.IsLocked, "ticker unlocked after wake");
            Check.False(ticker.IsPaused, "ticker unpaused after wake");
            Check.Equal("Dawn \u00B7 24s left", hud.PhaseLine, "07:00 wakes to Dawn with a fresh cycle");
            Check.Equal("Dawn \u00B7 24s left", phaseText.text, "phase text after wake");
            Check.False(hud.PausedShown, "paused chip hidden after wake");
            Check.Equal("", hud.PausedLine, "paused line cleared after wake");
            Check.False(pausedText.gameObject.activeSelf, "paused text hidden after wake");
            Check.Near(0f, ring.fillAmount, 1e-5f, "ring progress reset after wake");
            AssertColor(ring.color, 1f, 0.8235294f, 0.4784314f, 1f, "ring amber again after wake");
            AssertColor(chipBack.color, 0.07843138f, 0.06666667f, 0.05882353f, 0.78f, "chip background running tint");

            TickTicker(ticker, 1f);                         // 07:00 -> 08:00
            RefreshHud(hud);
            Check.Equal(32L, gm.State.tickIndex, "tick 32 = 08:00");
            Check.Equal("Day \u00B7 23s left", hud.PhaseLine, "08:00 Day, 23s left");
            Check.Equal("Day \u00B7 23s left", phaseText.text, "phase text updated to Day");
        }

        private static void Hud_ReportPaused_WhileUnlocked_IsPausedReport()
        {
            GameManager gm = NewGame();                     // tick 7 = Day 1 07:00 (Morning, unlocked)
            WorldReportUI view = NewReportStub();
            WorldTicker ticker = NewTicker(10f, 10, true, view);
            Text phaseText, pausedText;
            Image ring, chipBack;
            WorldCycleHud hud = NewHud(ticker, out phaseText, out pausedText, out ring, out chipBack);

            Check.Equal("Dawn \u00B7 10s left", hud.PhaseLine, "07:00 Dawn 10s left");
            Check.False(hud.PausedShown, "not paused");

            view.IsVisible = true;
            RefreshHud(hud);
            Check.True(hud.PausedShown, "report visible: paused chip shown");
            Check.Equal("PAUSED \u00B7 REPORT", hud.PausedLine, "unlocked report pause token");
            Check.Equal("Dawn \u00B7 10s left", hud.PhaseLine, "phase line unaffected by the report pause");
            TickTicker(ticker, 1f);
            RefreshHud(hud);
            Check.Equal(7L, gm.State.tickIndex, "no tick while the report is visible");

            view.IsVisible = false;
            RefreshHud(hud);
            Check.False(hud.PausedShown, "report dismissed: chip hidden");
            Check.Equal("", hud.PausedLine, "paused line cleared");
            TickTicker(ticker, 1f);
            RefreshHud(hud);
            Check.Equal(8L, gm.State.tickIndex, "tick 8 after dismiss");
            Check.Equal("Day \u00B7 9s left", hud.PhaseLine, "08:00 Day 9s left");
        }
    }
}
