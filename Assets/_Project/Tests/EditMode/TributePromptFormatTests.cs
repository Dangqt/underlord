#if UNITY_EDITOR
// UNITY_EDITOR guard (same as CharacterSelectFormatTests / SaveLoadFormatTests): TributePromptFormat
// lives in Scripts/Gameplay/Economy/TributePromptFormat.cs (namespace Underlord.UI, assembly
// UL.Gameplay, pure BCL) so this EditMode assembly (UL.Core + UL.Gameplay) can test it directly.
// Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay assembly, so this
// file is compiled out there; Unity's EditMode assembly defines UNITY_EDITOR.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure copy tests for the Phase 2 Weekly Tribute Prompt formatter (TributePromptFormat / TributePromptView).</summary>
    [TestFixture]
    public class TributePromptFormatTests
    {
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

        [Test]
        public void Due_EnoughCash_HeaderRowsDetailHint()
        {
            TributePromptView v = DueView();
            Assert.AreEqual("TRIBUTE", TributePromptFormat.Kicker(v));
            Assert.AreEqual("Weekly tribute due", TributePromptFormat.Title(v));
            Assert.AreEqual("$1,000 clean \u2014 you have $1,240", TributePromptFormat.QuotaLine(v));
            Assert.AreEqual("Due Day 7 \u00B7 22:00 \u00B7 1 day left", TributePromptFormat.DeadlineLine(v));
            Assert.AreEqual("Pay Clean \u2014 $1,000", TributePromptFormat.RowLabel(v, TributePromptFormat.RowPay));
            Assert.AreEqual("Stall \u2014 Respect \u22125 \u00B7 Heat +10 \u00B7 +24 h", TributePromptFormat.RowLabel(v, TributePromptFormat.RowStall));
            Assert.AreEqual("Default \u2014 strike, Heat +25, the bosses send a message", TributePromptFormat.RowLabel(v, TributePromptFormat.RowDefault));
            Assert.AreEqual("Pay $1,000 clean now \u2014 settles this week.", TributePromptFormat.DetailLine(v, TributePromptFormat.RowPay));
            Assert.AreEqual("Buys 24 h \u2014 Respect \u22125, home Heat +10.", TributePromptFormat.DetailLine(v, TributePromptFormat.RowStall));
            Assert.AreEqual("Strike +1, home Heat +25, rivals push harder.", TributePromptFormat.DetailLine(v, TributePromptFormat.RowDefault));
            Assert.AreEqual("[W/S] choose \u00B7 [Enter] confirm \u00B7 [Esc] remind me later", TributePromptFormat.Hint(v));
            Assert.AreEqual("Default tribute? Press Enter again \u2014 this costs a strike.", TributePromptFormat.ConfirmLine(true));
            Assert.AreEqual("", TributePromptFormat.ConfirmLine(false));
            Assert.IsTrue(TributePromptFormat.RowEnabled(v, 0) && TributePromptFormat.RowEnabled(v, 1) && TributePromptFormat.RowEnabled(v, 2));
            List<string> lines = TributePromptFormat.Build(v);
            Assert.AreEqual(8, lines.Count, "title, quota, deadline, 3 rows, detail, hint");
            foreach (string line in lines) Assert.LessOrEqual(line.Length, TributePromptFormat.MaxLineLength);
            Assert.AreEqual(9, TributePromptFormat.Build(v, 2, true).Count, "armed Default adds the confirm line");
        }

        [Test]
        public void ShortCash_DisablesPay_AndSkipsItInSelection()
        {
            TributePromptView v = DueView(310);
            Assert.AreEqual("$1,000 clean \u2014 you have $310 (short $690)", TributePromptFormat.QuotaLine(v));
            Assert.AreEqual("Pay Clean \u2014 need $690 more", TributePromptFormat.RowLabel(v, 0));
            Assert.IsFalse(TributePromptFormat.RowEnabled(v, 0));
            Assert.IsTrue(TributePromptFormat.RowEnabled(v, 1));
            Assert.AreEqual("Clean cash only \u2014 you are short $690.", TributePromptFormat.DetailLine(v, 0));
            Assert.AreEqual(1, TributePromptFormat.FirstEnabledRow(v));
            Assert.AreEqual(2, TributePromptFormat.NextEnabledRow(v, 1, 1));
            Assert.AreEqual(1, TributePromptFormat.NextEnabledRow(v, 2, 1), "wrap skips the disabled Pay row");
            Assert.AreEqual(2, TributePromptFormat.NextEnabledRow(v, 1, -1));
        }

        [Test]
        public void Stalled_GraceDeadline_DisabledStall_FinalStrike_Idle_Over()
        {
            TributePromptView stalled = DueView();
            stalled.Phase = "stalled";
            stalled.Stalled = true;
            stalled.CanStall = false;
            stalled.DeadlineTick = 190;
            stalled.TicksLeft = 48;
            stalled.DaysLeft = 2;
            Assert.AreEqual("Stalled \u2014 grace period", TributePromptFormat.Title(stalled));
            Assert.AreEqual("Stalled \u2014 new deadline Day 8 \u00B7 22:00 \u00B7 48 h left", TributePromptFormat.DeadlineLine(stalled));
            Assert.AreEqual("Stall \u2014 already used this week", TributePromptFormat.RowLabel(stalled, 1));
            Assert.IsFalse(TributePromptFormat.RowEnabled(stalled, 1));
            Assert.IsTrue(TributePromptFormat.RowEnabled(stalled, 0) && TributePromptFormat.RowEnabled(stalled, 2));
            Assert.AreEqual(2, TributePromptFormat.NextEnabledRow(stalled, 0, 1));

            TributePromptView last = DueView();
            last.Strikes = 1;
            Assert.AreEqual("Default \u2014 strike 2 of 2 (run lost) \u00B7 Heat +25", TributePromptFormat.RowLabel(last, 2));
            Assert.AreEqual("Final strike \u2014 the run ends.", TributePromptFormat.DetailLine(last, 2));

            TributePromptView idle = DueView(200);
            idle.Phase = "idle";
            idle.CanStall = false;
            Assert.AreEqual("Weekly tribute", TributePromptFormat.Title(idle));
            Assert.AreEqual("Next due Day 7 \u00B7 22:00", TributePromptFormat.DeadlineLine(idle));
            Assert.AreEqual("Stall \u2014 unavailable", TributePromptFormat.RowLabel(idle, 1));
            Assert.AreEqual(-1, TributePromptFormat.FirstEnabledRow(idle));

            TributePromptView paid = DueView();
            paid.Phase = "over";
            paid.PaidThisWeek = true;
            Assert.AreEqual("Paid this week", TributePromptFormat.Title(paid));
            Assert.AreEqual("", TributePromptFormat.DeadlineLine(paid));
            TributePromptView closed = DueView();
            closed.Phase = "over";
            Assert.AreEqual("Tribute closed", TributePromptFormat.Title(closed));
        }

        [Test]
        public void Feedback_CopyAndHelpers_NullSafe()
        {
            Assert.AreEqual("Paid $1,000 clean \u2014 the bosses are pleased.", TributePromptFormat.PaidFeedback(1000));
            Assert.AreEqual("Stalled \u2014 Respect 14 \u2192 9, Heat 31 \u2192 41.", TributePromptFormat.StallFeedback(14, 9, 31, 41));
            Assert.AreEqual("Defaulted \u2014 strike 1 of 2.", TributePromptFormat.DefaultFeedback(1, 2));
            Assert.AreEqual("Defaulted \u2014 strike 2 of 2. The run is over.", TributePromptFormat.DefaultFeedback(2, 2));
            Assert.AreEqual("not enough clean cash (need $1000)", TributePromptFormat.ErrorFeedback("not enough clean cash (need $1000)"));
            Assert.AreEqual("Refused.", TributePromptFormat.ErrorFeedback(null));
            Assert.AreEqual("$1,240", TributePromptFormat.Money(1240));
            Assert.AreEqual("22:00", TributePromptFormat.HourText(22));
            Assert.AreEqual("1 day left", TributePromptFormat.TimeLeftText(1));
            Assert.AreEqual("due today", TributePromptFormat.TimeLeftText(0));
            Assert.AreEqual(7, TributePromptFormat.DayOfTick(166, DueView()));
            Assert.AreEqual(22, TributePromptFormat.HourOfTick(166, DueView()));
            Assert.AreEqual("Day 8 \u00B7 22:00", TributePromptFormat.TickLabel(190, DueView()));

            Assert.AreEqual("", TributePromptFormat.Title(null));
            Assert.AreEqual("", TributePromptFormat.QuotaLine(null));
            Assert.AreEqual("", TributePromptFormat.DeadlineLine(null));
            Assert.AreEqual("", TributePromptFormat.RowLabel(null, 0));
            Assert.AreEqual("", TributePromptFormat.DetailLine(null, 0));
            Assert.AreEqual(0, TributePromptFormat.Build(null).Count);
            Assert.AreEqual(-1, TributePromptFormat.FirstEnabledRow(null));
            Assert.AreEqual(-1, TributePromptFormat.NextEnabledRow(null, 0, 1));
            Assert.AreEqual("idle", TributePromptFormat.FromGame(null).Phase);
            Assert.AreEqual("idle", TributePromptFormat.From(null, null, null).Phase);
        }
    }
}
#endif
