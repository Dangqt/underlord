using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.UI;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Ada UI/UX audit M-3 (WorldReportUI / CrisisModalUI key guards + WorldTicker report deferral):
    /// runtime tests against the real WorldTicker + real pure UIScreenStackCore, plus source guards for
    /// the two UI panels (WorldReportUI / CrisisModalUI need real uGUI and are compiled by csc, not here).
    /// </summary>
    public static partial class Tests
    {
        /// <summary>Minimal IScreen for driving UIScreenStackCore.Shared in the harness (same contract as the real screens).</summary>
        private sealed class AuditFakeScreen : IScreen
        {
            private readonly string _id;
            private readonly UILayer _layer;
            public bool Open;

            public AuditFakeScreen(string id, UILayer layer)
            {
                _id = id;
                _layer = layer;
            }

            public string ScreenId { get { return _id; } }
            public UILayer Layer { get { return _layer; } }
            public bool IsOpen { get { return Open; } }
            public bool BlocksWorldInput { get { return _layer >= UILayer.LiveOverlay; } }
            public bool PausesTime { get { return _layer >= UILayer.Meta; } }
            public UIInputMap InputMap { get { return UIScreenRules.InputMapFor(_layer); } }
            public int SortOrder { get { return 0; } }
        }

        // =================================================================== WorldTicker: deferred report (M-3)

        private static void AuditM3_Ticker_ReportDeferred_WhileLiveOverlayOpen_ShownAfterClose()
        {
            UIScreenStackCore core = UIScreenStackCore.Shared;
            core.Clear();
            UIScreenRules.FrontMenuActive = false;
            AuditFakeScreen vendor = new AuditFakeScreen("vendor_counter", UILayer.LiveOverlay);
            try
            {
                GameManager gm = NewGame();                          // tick 7 = Day 1 07:00
                WorldReportUI view = NewReportStub();
                WorldTicker ticker = NewTicker(2f, 2, true, view);   // 1 s per tick, 2-tick cycle
                TickTicker(ticker, 1f);                              // tick 8 (baseline close-gate sync)
                Check.Equal(8L, gm.State.tickIndex, "tick 8");

                // a runtime LiveOverlay panel (vendor / container / recipe / vehicle / map / phone) opens:
                // timeScale stays 1, the ticker keeps ticking, the report must NOT pop over it.
                core.Register(vendor);
                vendor.Open = true;
                core.Sync(vendor);
                Check.True(UIScreenRules.WorldInputBlocked, "vendor open: WorldInputBlocked true");
                Check.False(ticker.IsBlocked, "a LiveOverlay screen is not a ticker blocker (clock keeps running)");

                TickTicker(ticker, 1f);                              // tick 9 -> cycle 1 completes under the panel
                Check.Equal(9L, gm.State.tickIndex, "tick 9 advanced under the live overlay");
                Check.Equal(1, ticker.CycleCount, "cycle 1 completed under the live overlay");
                Check.Equal(0, view.Shown.Count, "report NOT shown over the open LiveOverlay screen");
                Check.False(view.IsVisible, "report panel stays hidden");
                Check.True(ticker.LastReport != null && ticker.LastReport.endTick == 9L, "LastReport still recorded");
                Check.False(ticker.IsBlocked, "deferred (not shown) report does not block the ticker");

                // ticker keeps running while the screen stays open: the newest cycle replaces the pending report
                TickTicker(ticker, 1f);                              // tick 10
                TickTicker(ticker, 1f);                              // tick 11 -> cycle 2
                Check.Equal(2, ticker.CycleCount, "cycle 2 completed while still open");
                Check.Equal(0, view.Shown.Count, "still no report while the screen is open");

                // close the screen: the report waits one ticker Update (close frame deferral), then shows
                vendor.Open = false;
                core.Sync(vendor);
                Check.False(UIScreenRules.WorldInputBlocked, "vendor closed: WorldInputBlocked false");
                TickTicker(ticker, 0f);
                Check.Equal(0, view.Shown.Count, "first Update after the close: report still deferred (ClosedThisFrame equivalent)");
                TickTicker(ticker, 0f);
                Check.Equal(1, view.Shown.Count, "deferred report shown once the screen is closed");
                Check.True(view.IsVisible, "report visible");
                Check.Equal(2, view.Shown[0].cycleIndex, "newest pending report shown (cycle 2 replaced cycle 1)");
                Check.Equal(11L, view.Shown[0].endTick, "pending report endTick 11");
                Check.True(ticker.IsBlocked, "visible report blocks the ticker");
                Check.Equal(11L, gm.State.tickIndex, "no tick while the report is visible");

                // dismissing the report resumes the ticker (existing behaviour unchanged)
                view.IsVisible = false;
                TickTicker(ticker, 1f);
                Check.Equal(12L, gm.State.tickIndex, "tick 12 after dismissing the report");
            }
            finally
            {
                vendor.Open = false;
                core.Unregister(vendor);
                core.Clear();
                UIScreenRules.FrontMenuActive = false;
            }
        }

        private static void AuditM3_Ticker_ReportDeferred_ForFrontMenu_ShownAfter()
        {
            UIScreenStackCore core = UIScreenStackCore.Shared;
            core.Clear();
            UIScreenRules.FrontMenuActive = false;
            try
            {
                GameManager gm = NewGame();
                WorldReportUI view = NewReportStub();
                WorldTicker ticker = NewTicker(2f, 2, true, view);
                UIScreenRules.FrontMenuActive = true;                // Title screen / boot splash owns the screen
                TickTicker(ticker, 1f);                              // tick 8
                TickTicker(ticker, 1f);                              // tick 9 -> cycle completes
                Check.Equal(1, ticker.CycleCount, "cycle completed while the front-end is active");
                Check.Equal(0, view.Shown.Count, "no report popped over the front-end");
                Check.False(view.IsVisible, "report panel stays hidden");
                UIScreenRules.FrontMenuActive = false;
                TickTicker(ticker, 0f);
                Check.Equal(1, view.Shown.Count, "deferred report shown once the front-end releases the screen");
                Check.True(view.IsVisible, "report visible");
                Check.Equal(9L, view.Shown[0].endTick, "deferred report endTick 9");
            }
            finally
            {
                UIScreenRules.FrontMenuActive = false;
                core.Clear();
            }
        }

        private static void AuditM3_Ticker_PendingReport_DroppedOnStateReplaced()
        {
            UIScreenStackCore core = UIScreenStackCore.Shared;
            core.Clear();
            UIScreenRules.FrontMenuActive = false;
            AuditFakeScreen phone = new AuditFakeScreen("phone", UILayer.LiveOverlay);
            try
            {
                GameManager gm = NewGame();
                WorldReportUI view = NewReportStub();
                WorldTicker ticker = NewTicker(2f, 2, true, view);
                TickTicker(ticker, 1f);                              // tick 8
                core.Register(phone);
                phone.Open = true;
                core.Sync(phone);
                TickTicker(ticker, 1f);                              // tick 9 -> cycle 1 deferred while the phone is open
                Check.Equal(1, ticker.CycleCount, "cycle 1 completed");
                Check.Equal(0, view.Shown.Count, "deferred while the phone is open");

                gm.NewGame();                                        // NewGame / LoadGame -> OnStateReplaced
                phone.Open = false;
                core.Sync(phone);
                TickTicker(ticker, 0f);
                TickTicker(ticker, 0f);
                TickTicker(ticker, 0f);
                Check.Equal(0, view.Shown.Count, "pending report dropped by a state replace");
                Check.True(ticker.LastReport == null && ticker.CycleCount == 0, "state replace cleared the cycle counters");
            }
            finally
            {
                phone.Open = false;
                core.Unregister(phone);
                core.Clear();
                UIScreenRules.FrontMenuActive = false;
            }
        }

        // =================================================================== source guards (M-3)

        private static void AuditM3_WorldReportUI_LegacyKeysGatedBySoleTopScreen()
        {
            string src = ReadSource("UI/WorldReportUI.cs");
            Check.True(src.Contains("public const string ScreenIdValue = \"world_report\";"), "WorldReportUI exposes its UIScreenStack screen id");
            int update = src.IndexOf("private void Update()", StringComparison.Ordinal);
            Check.True(update > 0, "WorldReportUI.Update found");
            string tail = src.Substring(update);
            int guard = tail.IndexOf("if (!CanHandleLegacyKeys()) return;", StringComparison.Ordinal);
            int key = tail.IndexOf("Input.GetKeyDown(KeyCode.Return)", StringComparison.Ordinal);
            Check.True(guard > 0, "WorldReportUI.Update gates legacy keys with CanHandleLegacyKeys()");
            Check.True(key > guard, "the key guard sits BEFORE any legacy key read");
            string guardBody = src.Substring(src.IndexOf("private static bool CanHandleLegacyKeys()", StringComparison.Ordinal));
            guardBody = guardBody.Substring(0, guardBody.IndexOf("private void BindButton()", StringComparison.Ordinal));
            Check.True(guardBody.Contains("UIScreenStack.ClosedThisFrame"), "guard: never on a close frame");
            Check.True(guardBody.Contains("UIScreenStack.CurrentLayer != UILayer.Meta"), "guard: only when the top layer is Meta");
            Check.True(guardBody.Contains("UIScreenStack.TopScreenId != ScreenIdValue"), "guard: only while world_report is the top screen");
            Check.True(guardBody.Contains("UIScreenStack.OpenScreens"), "guard: scans the open screens");
            Check.True(guardBody.Contains("(screen.ScreenId ?? \"\") != ScreenIdValue"), "guard: ignores keys while ANY other screen is open (LiveOverlay panel beneath included)");
            Check.True(src.Contains("if (!IsVisible) return;"), "hidden report reads no keys");
        }

        private static void AuditM3_CrisisModalUI_KeysGated_AndBlockedByOpenScreen()
        {
            string src = ReadSource("UI/CrisisModalUI.cs");
            Check.True(src.Contains("public const string ScreenIdValue = \"crisis\";"), "CrisisModalUI exposes its UIScreenStack screen id");
            int key = src.IndexOf("if (IsVisible && CanHandleLegacyKeys())", StringComparison.Ordinal);
            Check.True(key > 0, "CrisisModalUI keys gated by CanHandleLegacyKeys()");
            int alpha1 = src.IndexOf("Input.GetKeyDown(KeyCode.Alpha1)", StringComparison.Ordinal);
            Check.True(alpha1 > key, "the guard sits BEFORE the 1 / 2 key reads");
            Check.True(src.Contains("if (BlockedByOpenScreen()) return true;"), "IsBlocked() consults BlockedByOpenScreen()");
            int blocked = src.IndexOf("public bool IsBlocked()", StringComparison.Ordinal);
            int auto = src.IndexOf("if (BlockedByOpenScreen()) return true;", StringComparison.Ordinal);
            Check.True(blocked > 0 && auto > blocked, "the open-screen block sits inside IsBlocked()");

            int blockFn = src.IndexOf("private bool BlockedByOpenScreen()", StringComparison.Ordinal);
            Check.True(blockFn > 0, "BlockedByOpenScreen found");
            string blockBody = src.Substring(blockFn, src.IndexOf("private static bool CanHandleLegacyKeys()", StringComparison.Ordinal) - blockFn);
            Check.True(blockBody.Contains("UIScreenStack.OpenScreens"), "BlockedByOpenScreen scans the open screens");
            Check.True(blockBody.Contains("if (screen.Layer < UILayer.LiveOverlay) continue;"), "any layer >= LiveOverlay (LiveOverlay / Meta / System) counts");
            Check.True(blockBody.Contains("adapter != null && ReferenceEquals(adapter.Target, this)"), "the modal's own built-in adapter is excluded");
            Check.True(blockBody.Contains("return true;"), "other open screens block the modal");

            int keysFn = src.IndexOf("private static bool CanHandleLegacyKeys()", StringComparison.Ordinal);
            Check.True(keysFn > 0, "CanHandleLegacyKeys found");
            string keysBody = src.Substring(keysFn);
            keysBody = keysBody.Substring(0, keysBody.IndexOf("Programmatic wiring", StringComparison.Ordinal));
            Check.True(keysBody.Contains("UIScreenStack.ClosedThisFrame"), "guard: never on a close frame");
            Check.True(keysBody.Contains("UIScreenStack.TopScreenId != ScreenIdValue"), "guard: only while crisis is the top screen");
            Check.True(keysBody.Contains("UIScreenStack.CurrentLayer < UILayer.LiveOverlay"), "guard: top layer must be a screen layer");
            Check.True(keysBody.Contains("(screen.ScreenId ?? \"\") != ScreenIdValue"), "guard: ignores keys while ANY other screen is open");
        }

        private static void AuditM3_WorldTicker_DefersReport_SourceGuard()
        {
            string src = ReadSource("Gameplay/Economy/WorldTicker.cs");
            Check.True(src.Contains("private WorldCycleReport _pendingReport;"), "WorldTicker keeps a pending (deferred) report");
            int update = src.IndexOf("private void Update()", StringComparison.Ordinal);
            Check.True(update > 0, "WorldTicker.Update found");
            string updateBody = src.Substring(update, src.IndexOf("Advances one Core tick", StringComparison.Ordinal) - update);
            Check.True(updateBody.Contains("SyncScreenCloseGate();"), "Update snapshots CloseCounter");
            Check.True(updateBody.Contains("FlushPendingReport();"), "Update flushes a deferred report");
            Check.True(updateBody.IndexOf("FlushPendingReport();", StringComparison.Ordinal) < updateBody.IndexOf("if (!running) return;", StringComparison.Ordinal),
                "the flush runs before the running / locked / blocked early-outs");
            int cycle = src.IndexOf("private void CompleteCycle(GameManager gm)", StringComparison.Ordinal);
            Check.True(cycle > 0, "CompleteCycle found");
            string cycleBody = src.Substring(cycle, src.IndexOf("M-3 report deferral", StringComparison.Ordinal) - cycle);
            Check.True(cycleBody.Contains("if (ReportBlocked())") && cycleBody.Contains("_pendingReport = report;"), "CompleteCycle defers Show() while a screen blocks the HUD");
            Check.True(cycleBody.IndexOf("if (ReportBlocked())", StringComparison.Ordinal) < cycleBody.IndexOf("view.Show(report)", StringComparison.Ordinal),
                "ReportBlocked() is checked before view.Show(report)");
            int rb = src.IndexOf("private bool ReportBlocked()", StringComparison.Ordinal);
            Check.True(rb > 0, "ReportBlocked found");
            string rbBody = src.Substring(rb, src.IndexOf("private void SyncScreenCloseGate()", StringComparison.Ordinal) - rb);
            Check.True(rbBody.Contains("if (_screenClosedSinceLastUpdate) return true;"), "blocks the first Update after any screen closed");
            Check.True(rbBody.Contains("Underlord.UI.UIScreenRules.FrontMenuActive"), "blocks while the front-end is active");
            Check.True(rbBody.Contains("Underlord.UI.UIScreenRules.WorldInputBlocked"), "blocks while a screen above the HUD layer is on top (LiveOverlay / Meta / System)");
            int sync = src.IndexOf("private void SyncScreenCloseGate()", StringComparison.Ordinal);
            string syncBody = src.Substring(sync, src.IndexOf("private void FlushPendingReport()", StringComparison.Ordinal) - sync);
            Check.True(syncBody.Contains("Underlord.UI.UIScreenStackCore.Shared"), "reads the shared pure stack model (UL.Gameplay cannot see the UI shell)");
            Check.True(syncBody.Contains("CloseCounter"), "tracks CloseCounter (ClosedThisFrame equivalent)");
            int flush = src.IndexOf("private void FlushPendingReport()", StringComparison.Ordinal);
            string flushBody = src.Substring(flush, src.IndexOf("The assigned report panel", StringComparison.Ordinal) - flush);
            Check.True(flushBody.Contains("if (ReportBlocked()) return;") && flushBody.Contains("if (IsBlocked) return;"), "flush waits for both the screen gate and the other blockers");
            Check.True(src.Contains("_pendingReport = null;") && src.Contains("private void HandleStateReplaced()"), "pending report cleared on state replace / enable / disable");
        }
    }
}
