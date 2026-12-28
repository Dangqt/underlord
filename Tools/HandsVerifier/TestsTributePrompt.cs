using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.UI;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Phase 2 — Weekly Tribute / Collection Prompt: the pure formatter (TributePromptFormat:
    /// TributePromptView snapshot -> copy), the real Core verbs (TributeStatus, TryPayTributeClean /
    /// TryStallTribute / TryDefaultTribute, TributeRules) and the TributeDirector (duck-typed
    /// reflection -> Underlord.UI.TributePromptUI.ShowFor(GameManager): one prompt per due period,
    /// snooze = next in-game hour or once when ticksLeft &lt;= 6, no reopen after settled, reset
    /// next week). The real TributePromptUI panel is NOT compiled here: a stub with the same full
    /// type name + static ShowFor + IsOpen / LastClosedSnoozed stands in; the real panel runs in the
    /// temp UI harness (T/opencode/theo_tribute_ui_harness) + real-DLL csc.
    /// </summary>
    public static partial class Tests
    {
        public static void RegisterTributePrompt(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("TributePromptFormat_PureCopy_And_Lines_Table", TributePromptFormat_PureCopy_And_Lines_Table));
            l.Add(T("TributePromptFormat_RealCore_Status_Verbs_Default", TributePromptFormat_RealCore_Status_Verbs_Default));
            l.Add(T("TributeDirector_RealCore_OpensOnce_Snooze_Resets", TributeDirector_RealCore_OpensOnce_Snooze_Resets));
        }

        // ------------------------------------------------------------------ helpers

        private static TributePromptView DueView(int cleanCash = 1240)
        {
            TributePromptView v = new TributePromptView();
            v.Phase = "due";
            v.Quota = 1000;
            v.CleanCash = cleanCash;
            v.CanAffordClean = cleanCash >= 1000;
            v.DueTick = 166;
            v.DeadlineTick = 166;
            v.TicksLeft = 24;
            v.DaysLeft = 1;
            v.CanStall = true;
            v.Respect = 14;
            v.HomeHeat = 31;
            v.Strikes = 0;
            return v;
        }

        private static void CheckTributeClamped(IList<string> lines, string what)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                Check.True(lines[i] != null && lines[i].Length <= TributePromptFormat.MaxLineLength,
                    what + " line " + i + " <= 64 chars (" + (lines[i] == null ? "null" : lines[i].Length.ToString()) + "): " + lines[i]);
            }
        }

        private static int LogCount(GameManager gm, string type)
        {
            int n = 0;
            for (int i = 0; i < gm.State.log.Count; i++)
            {
                if (gm.State.log[i] != null && gm.State.log[i].type == type) n++;
            }
            return n;
        }

        private static GameManager TributeGame(int tick, int cleanCash, int respect, int heat)
        {
            GameManager gm = NewGame();
            gm.State.tickIndex = tick;
            gm.State.player.cleanCash = cleanCash;
            gm.State.player.respect = respect;
            CityState home = gm.State.FindCity(gm.State.player.homeCityId);
            if (home == null) home = gm.State.FindCity("ashford");
            if (home != null) home.heat = heat;
            return gm;
        }

        private static int HomeHeat(GameManager gm)
        {
            CityState home = gm.State.FindCity(gm.State.player.homeCityId);
            if (home == null) home = gm.State.FindCity("ashford");
            return home != null ? home.heat : -1;
        }

        // ------------------------------------------------------------------ 1. pure copy

        private static void TributePromptFormat_PureCopy_And_Lines_Table()
        {
            Check.Equal(64, TributePromptFormat.MaxLineLength, "MaxLineLength 64");
            Check.Equal("TRIBUTE", TributePromptFormat.KickerText, "kicker");
            Check.Equal("$1,240", TributePromptFormat.Money(1240), "Money thousands");
            Check.Equal("$0", TributePromptFormat.Money(0), "Money 0");
            Check.Equal("1,240", TributePromptFormat.Number(1240), "Number");
            Check.Equal("22:00", TributePromptFormat.HourText(22), "HourText");
            Check.Equal("00:00", TributePromptFormat.HourText(-3), "HourText clamps low");
            Check.Equal("23:00", TributePromptFormat.HourText(99), "HourText clamps high");
            Check.Equal("due today", TributePromptFormat.TimeLeftText(0), "time left today");
            Check.Equal("1 day left", TributePromptFormat.TimeLeftText(1), "time left 1");
            Check.Equal("3 days left", TributePromptFormat.TimeLeftText(3), "time left N");

            // null safety
            Check.Equal("", TributePromptFormat.Title(null), "Title(null)");
            Check.Equal("", TributePromptFormat.QuotaLine(null), "QuotaLine(null)");
            Check.Equal("", TributePromptFormat.DeadlineLine(null), "DeadlineLine(null)");
            Check.Equal("", TributePromptFormat.RowLabel(null, 0), "RowLabel(null)");
            Check.Equal("", TributePromptFormat.DetailLine(null, 0), "DetailLine(null)");
            Check.Equal("", TributePromptFormat.ConfirmLine(false), "ConfirmLine(false)");
            Check.Equal(0, TributePromptFormat.Build(null).Count, "Build(null)");
            Check.False(TributePromptFormat.RowEnabled(null, 0), "RowEnabled(null)");
            Check.Equal(-1, TributePromptFormat.FirstEnabledRow(null), "FirstEnabledRow(null)");
            Check.Equal(-1, TributePromptFormat.NextEnabledRow(null, 0, 1), "NextEnabledRow(null)");
            TributePromptView nullView = TributePromptFormat.From(null, null, null);
            Check.Equal("idle", nullView.Phase, "From(null,...) -> idle view");
            Check.Equal("idle", TributePromptFormat.FromGame(null).Phase, "FromGame(null) -> idle view");

            // due, enough cash
            TributePromptView v = DueView();
            Check.Equal("TRIBUTE", TributePromptFormat.Kicker(v), "kicker");
            Check.Equal("Weekly tribute due", TributePromptFormat.Title(v), "title due");
            Check.Equal("$1,000 clean \u2014 you have $1,240", TributePromptFormat.QuotaLine(v), "quota line enough");
            Check.Equal("Due Day 7 \u00B7 22:00 \u00B7 1 day left", TributePromptFormat.DeadlineLine(v), "deadline due");
            Check.Equal("Pay Clean \u2014 $1,000", TributePromptFormat.RowLabel(v, 0), "Pay row enabled");
            Check.Equal("Stall \u2014 Respect \u22125 \u00B7 Heat +10 \u00B7 +24 h", TributePromptFormat.RowLabel(v, 1), "Stall row enabled");
            Check.Equal("Default \u2014 strike, Heat +25, the bosses send a message", TributePromptFormat.RowLabel(v, 2), "Default row");
            Check.Equal("Pay $1,000 clean now \u2014 settles this week.", TributePromptFormat.DetailLine(v, 0), "Pay detail");
            Check.Equal("Buys 24 h \u2014 Respect \u22125, home Heat +10.", TributePromptFormat.DetailLine(v, 1), "Stall detail");
            Check.Equal("Strike +1, home Heat +25, rivals push harder.", TributePromptFormat.DetailLine(v, 2), "Default detail");
            Check.Equal("Default tribute? Press Enter again \u2014 this costs a strike.", TributePromptFormat.ConfirmLine(true), "confirm line");
            Check.Equal("", TributePromptFormat.ConfirmLine(false), "no confirm when not armed");
            Check.Equal("[W/S] choose \u00B7 [Enter] confirm \u00B7 [Esc] remind me later", TributePromptFormat.Hint(v), "hint");
            Check.True(TributePromptFormat.RowEnabled(v, 0) && TributePromptFormat.RowEnabled(v, 1) && TributePromptFormat.RowEnabled(v, 2), "all rows enabled");
            Check.Equal(0, TributePromptFormat.FirstEnabledRow(v), "first enabled = Pay");
            List<string> build = TributePromptFormat.Build(v);
            Check.Equal(8, build.Count, "build: title, quota, deadline, 3 rows, detail, hint");
            CheckTributeClamped(build, "due enough");
            List<string> armed = TributePromptFormat.Build(v, 2, true);
            Check.Equal(9, armed.Count, "armed Default adds the confirm line");
            Check.Equal(TributePromptFormat.DefaultConfirm, armed[7], "confirm line at index 7");
            CheckTributeClamped(armed, "armed");
            Check.Equal(build.Count, TributePromptFormat.Build(v, 2, false).Count, "not armed: no confirm line even on Default");

            // due, short cash
            TributePromptView shortv = DueView(310);
            Check.Equal("$1,000 clean \u2014 you have $310 (short $690)", TributePromptFormat.QuotaLine(shortv), "quota line short");
            Check.Equal("Pay Clean \u2014 need $690 more", TributePromptFormat.RowLabel(shortv, 0), "Pay row disabled label");
            Check.False(TributePromptFormat.RowEnabled(shortv, 0), "Pay disabled when short");
            Check.True(TributePromptFormat.RowEnabled(shortv, 1), "Stall still enabled");
            Check.Equal("Clean cash only \u2014 you are short $690.", TributePromptFormat.DetailLine(shortv, 0), "Pay disabled detail");
            Check.Equal(1, TributePromptFormat.FirstEnabledRow(shortv), "first enabled = Stall when Pay is disabled");
            Check.Equal(2, TributePromptFormat.NextEnabledRow(shortv, 1, 1), "S from Stall -> Default");
            Check.Equal(1, TributePromptFormat.NextEnabledRow(shortv, 2, 1), "S from Default wraps past disabled Pay -> Stall");
            Check.Equal(2, TributePromptFormat.NextEnabledRow(shortv, 1, -1), "W from Stall wraps -> Default");
            CheckTributeClamped(TributePromptFormat.Build(shortv), "due short");

            // stalled
            TributePromptView stalled = DueView();
            stalled.Phase = "stalled";
            stalled.Stalled = true;
            stalled.CanStall = false;
            stalled.DeadlineTick = 190;
            stalled.TicksLeft = 48;
            stalled.DaysLeft = 2;
            Check.Equal("Stalled \u2014 grace period", TributePromptFormat.Title(stalled), "title stalled");
            Check.Equal("Stalled \u2014 new deadline Day 8 \u00B7 22:00 \u00B7 48 h left", TributePromptFormat.DeadlineLine(stalled), "deadline stalled");
            Check.Equal("Stall \u2014 already used this week", TributePromptFormat.RowLabel(stalled, 1), "Stall row disabled (stalled)");
            Check.False(TributePromptFormat.RowEnabled(stalled, 1), "Stall disabled once stalled");
            Check.True(TributePromptFormat.RowEnabled(stalled, 0) && TributePromptFormat.RowEnabled(stalled, 2), "Pay + Default stay open in grace");
            Check.Equal("Already used this week.", TributePromptFormat.DetailLine(stalled, 1), "Stall disabled detail");
            Check.Equal(2, TributePromptFormat.NextEnabledRow(stalled, 0, 1), "S from Pay skips disabled Stall -> Default");
            Check.Equal(0, TributePromptFormat.NextEnabledRow(stalled, 2, 1), "S wraps Default -> Pay");
            CheckTributeClamped(TributePromptFormat.Build(stalled), "stalled");

            // idle / paid / closed
            TributePromptView idle = DueView(200);
            idle.Phase = "idle";
            idle.CanStall = false;
            idle.TicksLeft = 0;
            idle.DaysLeft = 0;
            Check.Equal("Weekly tribute", TributePromptFormat.Title(idle), "title idle");
            Check.Equal("Next due Day 7 \u00B7 22:00", TributePromptFormat.DeadlineLine(idle), "deadline idle");
            Check.Equal("Stall \u2014 unavailable", TributePromptFormat.RowLabel(idle, 1), "Stall row unavailable when closed");
            Check.False(TributePromptFormat.RowEnabled(idle, 2), "Default disabled while closed");
            Check.Equal(-1, TributePromptFormat.FirstEnabledRow(idle), "no enabled row while closed");
            CheckTributeClamped(TributePromptFormat.Build(idle), "idle");
            TributePromptView paid = DueView();
            paid.Phase = "over";
            paid.PaidThisWeek = true;
            Check.Equal("Paid this week", TributePromptFormat.Title(paid), "title paid");
            Check.Equal("", TributePromptFormat.DeadlineLine(paid), "no deadline when over");
            TributePromptView closed = DueView();
            closed.Phase = "over";
            Check.Equal("Tribute closed", TributePromptFormat.Title(closed), "title closed");
            CheckTributeClamped(TributePromptFormat.Build(paid), "paid");

            // final strike
            TributePromptView last = DueView();
            last.Strikes = 1;
            Check.Equal("Default \u2014 strike 2 of 2 (run lost) \u00B7 Heat +25", TributePromptFormat.RowLabel(last, 2), "final strike row");
            Check.Equal("Final strike \u2014 the run ends.", TributePromptFormat.DetailLine(last, 2), "final strike detail");

            // tunables drive the copy
            TributePromptView custom = DueView();
            custom.StallRespectPenalty = 8;
            custom.StallHeatPenalty = 12;
            custom.StallGraceTicks = 48;
            custom.StrikeHeat = 30;
            Check.Equal("Stall \u2014 Respect \u22128 \u00B7 Heat +12 \u00B7 +48 h", TributePromptFormat.RowLabel(custom, 1), "custom stall copy");
            Check.Equal("Default \u2014 strike, Heat +30, the bosses send a message", TributePromptFormat.RowLabel(custom, 2), "custom strike heat");
            Check.Equal("Buys 48 h \u2014 Respect \u22128, home Heat +12.", TributePromptFormat.DetailLine(custom, 1), "custom stall detail");

            // huge quota stays <= 64
            TributePromptView huge = DueView(5);
            huge.Quota = 1234567;
            huge.CanAffordClean = false;
            CheckTributeClamped(TributePromptFormat.Build(huge), "huge quota");

            // feedback copy
            Check.Equal("Paid $1,000 clean \u2014 the bosses are pleased.", TributePromptFormat.PaidFeedback(1000), "paid feedback");
            Check.Equal("Stalled \u2014 Respect 14 \u2192 9, Heat 31 \u2192 41.", TributePromptFormat.StallFeedback(14, 9, 31, 41), "stall feedback");
            Check.Equal("Defaulted \u2014 strike 1 of 2.", TributePromptFormat.DefaultFeedback(1, 2), "default feedback");
            Check.Equal("Defaulted \u2014 strike 2 of 2. The run is over.", TributePromptFormat.DefaultFeedback(2, 2), "default feedback final");
            Check.Equal("not enough clean cash (need $1000)", TributePromptFormat.ErrorFeedback("not enough clean cash (need $1000)"), "Core error verbatim");
            Check.Equal("Refused.", TributePromptFormat.ErrorFeedback(""), "blank error -> Refused.");
            Check.Equal("Refused.", TributePromptFormat.ErrorFeedback(null), "null error -> Refused.");
            Check.True(TributePromptFormat.PaidFeedback(1000).Length <= 64 && TributePromptFormat.Hint(null).Length <= 64 && TributePromptFormat.DefaultConfirm.Length <= 64, "feedback/hint/confirm <= 64");
        }

        // ------------------------------------------------------------------ 2. real Core: status -> view -> verbs

        private static void TributePromptFormat_RealCore_Status_Verbs_Default()
        {
            // idle at NewGame
            GameManager fresh = NewGame();
            TributeStatus freshStatus = fresh.TributeStatus;
            Check.Equal("idle", freshStatus.phase, "fresh game: phase idle");
            Check.False(freshStatus.dueNow, "fresh game: dueNow false");
            Check.Equal(166L, freshStatus.dueTick, "fresh game: dueTick 166");
            TributePromptView freshView = TributePromptFormat.FromGame(fresh);
            Check.Equal("Weekly tribute", TributePromptFormat.Title(freshView), "fresh title");
            Check.Equal("Next due Day 7 \u00B7 22:00", TributePromptFormat.DeadlineLine(freshView), "fresh deadline line");
            Check.Equal("Pay Clean \u2014 need $800 more", TributePromptFormat.RowLabel(freshView, 0), "fresh Pay row (clean 200 < 1000)");
            CheckTributeClamped(TributePromptFormat.Build(freshView), "fresh");

            // the decision window opens 24 ticks before the due tick
            GameManager gm = TributeGame(142, 1240, 14, 31);
            TributeStatus st = gm.TributeStatus;
            Check.True(st.dueNow, "tick 142: dueNow");
            Check.Equal("due", st.phase, "tick 142: phase due");
            Check.Equal(1000, st.quota, "quota 1000 (base, no owned cities)");
            Check.Equal(1240, st.cleanCash, "clean cash 1240");
            Check.True(st.canAffordClean, "canAffordClean");
            Check.Equal(166L, st.dueTick, "dueTick 166 (Day 7 22:00)");
            Check.Equal(166L, st.deadlineTick, "deadlineTick 166 before a stall");
            Check.Equal(24L, st.ticksLeft, "ticksLeft 24");
            Check.Equal(1, st.daysLeft, "daysLeft 1");
            Check.True(st.canStall, "canStall");
            Check.False(st.stalled, "not stalled");
            TributePromptView view = TributePromptFormat.FromGame(gm);
            Check.Equal("Weekly tribute due", TributePromptFormat.Title(view), "title due");
            Check.Equal("$1,000 clean \u2014 you have $1,240", TributePromptFormat.QuotaLine(view), "quota line");
            Check.Equal("Due Day 7 \u00B7 22:00 \u00B7 1 day left", TributePromptFormat.DeadlineLine(view), "deadline line");
            Check.Equal("Pay Clean \u2014 $1,000", TributePromptFormat.RowLabel(view, 0), "Pay row");
            Check.Equal("Stall \u2014 Respect \u22125 \u00B7 Heat +10 \u00B7 +24 h", TributePromptFormat.RowLabel(view, 1), "Stall row");
            Check.Equal("Default \u2014 strike, Heat +25, the bosses send a message", TributePromptFormat.RowLabel(view, 2), "Default row");
            Check.Equal(14, view.Respect, "view Respect from state");
            Check.Equal(31, view.HomeHeat, "view home Heat from state");
            CheckTributeClamped(TributePromptFormat.Build(view), "real due");

            // short cash: Pay disabled + Core refusal text
            GameManager poor = TributeGame(142, 310, 14, 31);
            TributePromptView poorView = TributePromptFormat.FromGame(poor);
            Check.Equal("$1,000 clean \u2014 you have $310 (short $690)", TributePromptFormat.QuotaLine(poorView), "short quota line");
            Check.Equal("Pay Clean \u2014 need $690 more", TributePromptFormat.RowLabel(poorView, 0), "short Pay row");
            Check.False(TributePromptFormat.RowEnabled(poorView, 0), "short: Pay disabled");
            CoreResult refused = poor.TryPayTributeClean();
            Check.False(refused.success, "short: TryPayTributeClean refused");
            Check.Equal("not enough clean cash (need $1000)", refused.error, "Core refusal text");
            Check.Equal(refused.error, TributePromptFormat.ErrorFeedback(refused.error), "refusal shown verbatim");
            Check.Equal(310, poor.State.player.cleanCash, "refusal leaves clean cash untouched");

            // Pay Clean
            CoreResult paid = gm.TryPayTributeClean();
            Check.True(paid.success, "Pay Clean succeeds");
            Check.Equal(240, gm.State.player.cleanCash, "clean cash 1240 - 1000");
            Check.Equal(1, gm.State.player.tributesPaid, "tributesPaid 1");
            Check.Equal(166L, gm.State.player.tributeSettledTick, "settled at dueTick 166");
            TributeStatus afterPay = gm.TributeStatus;
            Check.Equal("over", afterPay.phase, "after the first payment the run is Won -> phase over");
            Check.True(afterPay.paidThisWeek, "paidThisWeek");
            Check.False(afterPay.dueNow, "dueNow false after pay");
            TributePromptView paidView = TributePromptFormat.FromGame(gm);
            Check.Equal("Paid this week", TributePromptFormat.Title(paidView), "paid title");
            Check.Equal("Paid $1,000 clean \u2014 the bosses are pleased.", TributePromptFormat.PaidFeedback(1000), "paid feedback");
            Check.Equal("no tribute due", gm.TryPayTributeClean().error, "second pay: no tribute due");

            // Stall
            GameManager gs = TributeGame(142, 1240, 14, 31);
            CoreResult stall = gs.TryStallTribute();
            Check.True(stall.success, "Stall succeeds");
            Check.Equal(9, gs.State.player.respect, "Respect 14 - 5 = 9");
            Check.Equal(41, HomeHeat(gs), "home Heat 31 + 10 = 41");
            TributeStatus stStalled = gs.TributeStatus;
            Check.Equal("stalled", stStalled.phase, "phase stalled");
            Check.True(stStalled.dueNow && stStalled.stalled, "dueNow + stalled");
            Check.False(stStalled.canStall, "canStall false after a stall");
            Check.Equal(190L, stStalled.deadlineTick, "deadline 166 + 24 = 190");
            Check.Equal(48L, stStalled.ticksLeft, "ticksLeft 48 at tick 142");
            Check.Equal(2, stStalled.daysLeft, "daysLeft 2 (Day 8 - Day 6)");
            Check.Equal("already stalled this week", gs.TryStallTribute().error, "second stall refused");
            TributePromptView stalledView = TributePromptFormat.FromGame(gs);
            Check.Equal("Stalled \u2014 grace period", TributePromptFormat.Title(stalledView), "stalled title");
            Check.Equal("Stalled \u2014 new deadline Day 8 \u00B7 22:00 \u00B7 48 h left", TributePromptFormat.DeadlineLine(stalledView), "stalled deadline line");
            Check.Equal("Stall \u2014 already used this week", TributePromptFormat.RowLabel(stalledView, 1), "stalled Stall row");
            Check.True(TributePromptFormat.RowEnabled(stalledView, 0), "Pay still enabled during grace");
            Check.True(TributePromptFormat.RowEnabled(stalledView, 2), "Default still enabled during grace");
            Check.Equal("Stalled \u2014 Respect 14 \u2192 9, Heat 31 \u2192 41.", TributePromptFormat.StallFeedback(14, gs.State.player.respect, 31, HomeHeat(gs)), "stall feedback from real values");

            // Pay during the grace window settles the week
            GameManager gpay = TributeGame(142, 2000, 20, 10);
            Check.True(gpay.TryStallTribute().success, "grace fixture: stall");
            gpay.State.tickIndex = 170;
            TributeStatus graceStatus = gpay.TributeStatus;
            Check.Equal("stalled", graceStatus.phase, "tick 170: still stalled in grace");
            Check.Equal(20L, graceStatus.ticksLeft, "tick 170: ticksLeft 20");
            Check.True(gpay.TryPayTributeClean().success, "Pay during the stall grace succeeds");
            Check.Equal(1000, gpay.State.player.cleanCash, "grace pay: 2000 - 1000");
            Check.Equal(166L, gpay.State.player.tributeSettledTick, "grace pay settles at the original due tick 166");

            // Default (enforcement) — strike 1 keeps the run going
            GameManager gd = TributeGame(142, 1240, 14, 31);
            Check.Equal(0, gd.State.player.strikes, "default fixture: 0 strikes");
            CoreResult def1 = gd.TryDefaultTribute();
            Check.True(def1.success, "Default succeeds");
            Check.Equal(1, gd.State.player.strikes, "strike 1");
            Check.Equal(56, HomeHeat(gd), "home Heat 31 + 25 = 56");
            Check.Equal(166L, gd.State.player.tributeSettledTick, "default settles the week at 166");
            Check.Equal(RunOutcomes.InProgress, gd.State.player.runOutcome, "one strike: run continues");
            Check.Equal(1, LogCount(gd, WorldEventTypes.TributeDefaulted), "tribute_defaulted logged");
            Check.Equal(1, LogCount(gd, WorldEventTypes.TributeMissed), "tribute_missed logged");
            TributeStatus afterDef1 = gd.TributeStatus;
            Check.Equal("idle", afterDef1.phase, "after default: idle (next week's window closed)");
            Check.Equal(334L, afterDef1.dueTick, "next due tick 334");
            Check.Equal("Defaulted \u2014 strike 1 of 2.", TributePromptFormat.DefaultFeedback(gd.State.player.strikes, gd.Config.strikesBeforeLoss), "default feedback 1");

            // next week: final strike row copy, then the run is Lost
            gd.State.tickIndex = 310;
            TributeStatus wk2 = gd.TributeStatus;
            Check.Equal("due", wk2.phase, "tick 310: week 2 window open");
            Check.Equal(334L, wk2.dueTick, "week 2 dueTick 334");
            TributePromptView wk2View = TributePromptFormat.FromGame(gd);
            Check.Equal("Default \u2014 strike 2 of 2 (run lost) \u00B7 Heat +25", TributePromptFormat.RowLabel(wk2View, 2), "week 2 final-strike row");
            Check.Equal("Final strike \u2014 the run ends.", TributePromptFormat.DetailLine(wk2View, 2), "week 2 final-strike detail");
            CoreResult def2 = gd.TryDefaultTribute();
            Check.True(def2.success, "second Default succeeds");
            Check.Equal(2, gd.State.player.strikes, "strike 2");
            Check.Equal(RunOutcomes.Lost, gd.State.player.runOutcome, "two strikes: run Lost");
            TributeStatus overStatus = gd.TributeStatus;
            Check.Equal("over", overStatus.phase, "after loss: phase over");
            Check.False(overStatus.paidThisWeek, "over unpaid: paidThisWeek false");
            Check.Equal("Tribute closed", TributePromptFormat.Title(TributePromptFormat.FromGame(gd)), "over unpaid title");
            Check.Equal("Defaulted \u2014 strike 2 of 2. The run is over.", TributePromptFormat.DefaultFeedback(2, gd.Config.strikesBeforeLoss), "default feedback 2");
            Check.Equal("no tribute due", gd.TryDefaultTribute().error, "Default refused once the run is over");
            Check.Equal("no tribute due", gd.TryStallTribute().error, "Stall refused once the run is over");
        }

        // ------------------------------------------------------------------ 3. director (real Core + stub UI)

        private static void TributeDirector_RealCore_OpensOnce_Snooze_Resets()
        {
            TributePromptUI.ResetStub();
            GameManager gm = TributeGame(142, 1240, 14, 31);
            SetInstance(gm);
            TributePromptUI ui = Attach<TributePromptUI>("TributePrompt");
            TributeDirector director = Attach<TributeDirector>("TributeDirector");

            director.Poll();
            Check.Equal(1, TributePromptUI.ShowCalls, "due window: prompt shown once");
            Check.True(director.Announced, "Announced");
            Check.Equal(166L, director.AnnouncedDueTick, "announced for dueTick 166");
            Check.Equal(142L, director.LastPromptTick, "LastPromptTick 142");
            Check.True(director.IsOpen, "IsOpen (stub) true");
            Check.Equal("Weekly tribute due", TributePromptFormat.Title(TributePromptUI.LastView), "stub received the due view");

            director.Poll();
            director.Poll();
            Check.Equal(1, TributePromptUI.ShowCalls, "panel open: no re-show");

            // Esc (snooze) on the same tick: nothing until the next in-game hour
            TributePromptUI.IsOpenStub = false;
            TributePromptUI.SnoozeOnClose = true;
            director.Poll();
            Check.True(director.Snoozed, "snoozed after an Esc close");
            Check.Equal(1, TributePromptUI.ShowCalls, "snoozed: not re-opened on the same tick");

            // next tick = next in-game hour (1 h per tick) -> re-prompt
            gm.State.tickIndex = 143;
            director.Poll();
            Check.Equal(2, TributePromptUI.ShowCalls, "re-prompted on the next in-game hour");
            Check.False(director.Snoozed, "snooze cleared after the re-prompt");
            Check.Equal(143L, director.LastPromptTick, "LastPromptTick 143");
            Check.True(director.IsOpen, "panel open again");

            // Esc again at 143 -> snoozed until tick 144 (hour 00:00)
            TributePromptUI.IsOpenStub = false;
            TributePromptUI.SnoozeOnClose = true;
            director.Poll();
            Check.True(director.Snoozed, "snoozed again");
            director.Poll();
            Check.Equal(2, TributePromptUI.ShowCalls, "still snoozed in the same hour");
            gm.State.tickIndex = 144;
            director.Poll();
            Check.Equal(3, TributePromptUI.ShowCalls, "hour changed -> re-prompted");

            // closed without a snooze (paid / defaulted / external): do not reopen this due period
            TributePromptUI.IsOpenStub = false;
            TributePromptUI.SnoozeOnClose = false;
            director.Poll();
            Check.False(director.Snoozed, "resolved close: not snoozed");
            director.Poll();
            director.Poll();
            Check.Equal(3, TributePromptUI.ShowCalls, "no reopen after a resolved close");

            // phase leaves the window -> reset; the next week's window prompts again
            gm.NewGame();
            director.Poll();
            Check.False(director.Announced, "new game (idle): reset");
            gm.State.tickIndex = 142;
            gm.State.player.cleanCash = 1240;
            director.Poll();
            Check.Equal(4, TributePromptUI.ShowCalls, "next due period prompts again");
            Check.Equal(142L, director.LastPromptTick, "LastPromptTick after reset");

            // stall keeps phase "stalled" inside the same due period -> still the same announcement
            gm.State.player.cleanCash = 1240;
            Check.True(gm.TryStallTribute().success, "stall in the same week");
            TributePromptUI.IsOpenStub = false;
            TributePromptUI.SnoozeOnClose = false;
            director.Poll();
            director.Poll();
            Check.Equal(4, TributePromptUI.ShowCalls, "stalled week (same dueTick): no new prompt after the period was announced");

            // deadline-near re-prompt, same in-game hour (ticksPerHour = 4: one hour = 4 ticks)
            BalanceConfig cfg4 = NewConfig();
            cfg4.ticksPerHour = 4;
            GameManager gm4 = new GameManager(cfg4, NewCatalog());
            gm4.NewGame();
            SetInstance(gm4);
            gm4.State.tickIndex = 656;          // dueTick 664, lead 24 -> window opened at 640; ticksLeft 8; hour 20
            TributePromptUI.ResetStub();
            TributeStatus s4 = gm4.TributeStatus;
            Check.Equal("due", s4.phase, "ticksPerHour 4: phase due at 656");
            Check.Equal(8L, s4.ticksLeft, "ticksPerHour 4: ticksLeft 8");
            Check.Equal(664L, s4.dueTick, "ticksPerHour 4: dueTick 664");
            TributeDirector d4 = Attach<TributeDirector>("TributeDirector4");
            d4.Poll();
            Check.Equal(1, TributePromptUI.ShowCalls, "4-tick hour: prompt at 656");
            TributePromptUI.IsOpenStub = false;
            TributePromptUI.SnoozeOnClose = true;
            d4.Poll();
            Check.True(d4.Snoozed, "4-tick hour: snoozed at hour 20");
            gm4.State.tickIndex = 657;          // same in-game hour (657 / 4 = 164 -> 20:00), ticksLeft 7
            d4.Poll();
            Check.Equal(1, TributePromptUI.ShowCalls, "same hour, ticksLeft 7: no re-prompt");
            gm4.State.tickIndex = 658;          // same hour, ticksLeft 6 -> deadline-near re-prompt
            d4.Poll();
            Check.Equal(2, TributePromptUI.ShowCalls, "same hour, ticksLeft 6: deadline-near re-prompt");
            TributePromptUI.IsOpenStub = false;
            TributePromptUI.SnoozeOnClose = true;
            d4.Poll();
            Check.True(d4.Snoozed, "snoozed again at 658");
            gm4.State.tickIndex = 659;          // same hour, ticksLeft 5, deadline flag already used
            d4.Poll();
            Check.Equal(2, TributePromptUI.ShowCalls, "same hour, deadline already prompted: no re-prompt");
            gm4.State.tickIndex = 660;          // hour 21 -> hour changed
            d4.Poll();
            Check.Equal(3, TributePromptUI.ShowCalls, "next in-game hour: re-prompt");
            d4.Poll();
            Check.Equal(3, TributePromptUI.ShowCalls, "open: no re-show");

            // no UI / no game: null-safe, no throw, retries later
            TributePromptUI.ResetStub();
            UnityEngine.Object.SceneObjects.Remove(ui);
            GameManager gmNoUi = TributeGame(142, 1240, 14, 31);
            SetInstance(gmNoUi);
            TributeDirector bare = Attach<TributeDirector>("TributeDirectorNoUi");
            bare.Poll();
            Check.Equal(0, TributePromptUI.ShowCalls, "no UI: nothing shown");
            Check.False(bare.Announced, "no UI: not announced (retries next poll)");
            SetInstance(null);
            bare.Poll();
            Check.False(bare.Announced, "no game: nothing announced");
            bare.ResetAnnounce();

            // stub refuses (ShowFor false): not announced, retried when it accepts
            TributePromptUI.ResetStub();
            TributePromptUI.ReturnValue = false;
            Attach<TributePromptUI>("TributePromptBack");
            GameManager gmRetry = TributeGame(142, 1240, 14, 31);
            SetInstance(gmRetry);
            TributeDirector retry = Attach<TributeDirector>("TributeDirectorRetry");
            retry.Poll();
            Check.False(retry.Announced, "ShowFor false: not announced");
            TributePromptUI.ReturnValue = true;
            retry.Poll();
            Check.True(retry.Announced, "ShowFor true on the next poll: announced");
            Check.Equal(1, TributePromptUI.ShowCalls, "shown once after the retry");
        }
    }
}

namespace Underlord.UI
{
    /// <summary>
    /// HARNESS STUB of the real TributePromptUI (Scripts/UI/TributePromptUI.cs is not compiled in
    /// HandsVerifier — the real runtime panel runs in the temp UI harness + real-DLL csc). Same
    /// full type name + static ShowFor(GameManager) + the IsOpen / LastClosedSnoozed properties the
    /// TributeDirector reads through reflection.
    /// </summary>
    public class TributePromptUI : UnityEngine.MonoBehaviour
    {
        public static int ShowCalls;
        public static TributePromptView LastView;
        public static bool ReturnValue = true;
        public static bool IsOpenStub = false;
        public static bool SnoozeOnClose = true;

        public bool IsOpen { get { return IsOpenStub; } }
        public bool LastClosedSnoozed { get { return SnoozeOnClose; } }

        public static void ResetStub()
        {
            ShowCalls = 0;
            LastView = null;
            ReturnValue = true;
            IsOpenStub = false;
            SnoozeOnClose = true;
        }

        public static bool ShowFor(GameManager gm)
        {
            if (!ReturnValue || gm == null || gm.State == null || gm.State.player == null) return false;
            TributeStatus s = gm.TributeStatus;
            if (s == null || !s.dueNow) return false;
            ShowCalls++;
            LastView = TributePromptFormat.FromGame(gm);
            IsOpenStub = true;
            SnoozeOnClose = false;      // a freshly shown prompt has not been snoozed yet
            return true;
        }
    }
}
