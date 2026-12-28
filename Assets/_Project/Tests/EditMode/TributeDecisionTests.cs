using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Wave G2 (T-33) — weekly tribute prompt Core verbs: Pay Clean / Stall / Default on top of
    /// TributeRules.ProcessIfDue (which stays the automatic weekly processor: pays from clean
    /// cash when affordable, otherwise applies the Default enforcement path unchanged).
    /// </summary>
    [TestFixture]
    public class TributeDecisionTests
    {
        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _cfg.rivalExpansionBaseChancePerMille = 0;
            _cfg.undercoverChancePerMille = 0;
            _cfg.curfewSuspicionPerTick = 0;
            _catalog = Slice.BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private GameManager NewGame(BalanceConfig cfg = null, long cleanCash = -1)
        {
            GameManager gm = new GameManager(cfg ?? _cfg, _catalog);
            gm.NewGame();
            if (cleanCash >= 0) gm.State.player.cleanCash = (int)cleanCash;
            return gm;
        }

        private static bool HasLog(GameManager gm, string type, long tick = -1)
        {
            for (int i = 0; i < gm.State.log.Count; i++)
            {
                WorldEvent e = gm.State.log[i];
                if (e != null && e.type == type && (tick < 0 || e.tick == tick)) return true;
            }
            return false;
        }

        private static int CountLog(GameManager gm, string type)
        {
            int n = 0;
            for (int i = 0; i < gm.State.log.Count; i++)
            {
                if (gm.State.log[i] != null && gm.State.log[i].type == type) n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ status

        [Test]
        public void Status_OpensTheDecisionWindow_LeadTicksBeforeTheDueTick()
        {
            GameManager gm = NewGame();
            TributeStatus early = gm.TributeStatus;
            Assert.IsFalse(early.dueNow, "tick 7: the bill is not open yet");
            Assert.AreEqual("idle", early.phase);
            Assert.AreEqual(166L, early.dueTick);
            Assert.AreEqual(166L, early.deadlineTick);
            Assert.AreEqual(0L, early.ticksLeft);
            Assert.AreEqual(1000, early.quota);
            Assert.AreEqual(50, early.cleanCash);
            Assert.IsFalse(early.canAffordClean);
            Assert.IsFalse(early.canStall);
            Assert.IsFalse(gm.TributeDueNow);

            gm.State.tickIndex = 166 - _cfg.tributeDecisionLeadTicks - 1; // one tick before the window
            Assert.IsFalse(gm.TributeDueNow, "tick 141: still closed");

            gm.State.tickIndex = 166 - _cfg.tributeDecisionLeadTicks; // 142 = Day 6 22:00
            TributeStatus open = gm.TributeStatus;
            Assert.IsTrue(open.dueNow, "tick 142: the bill opens 24 ticks before the due tick");
            Assert.AreEqual("due", open.phase);
            Assert.IsTrue(gm.TributeDueNow);
            Assert.AreEqual(166L, open.dueTick);
            Assert.AreEqual(166L, open.deadlineTick);
            Assert.AreEqual(24L, open.ticksLeft);
            Assert.AreEqual(1, open.daysLeft, "Day 7 - Day 6");
            Assert.IsTrue(open.canStall);
            Assert.IsFalse(open.stalled);
            Assert.IsFalse(open.runOver);
        }

        [Test]
        public void Status_QuotaScalesWithOwnedCities_AndReflectsTheBank()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.startingCleanCash = 2000;
            GameManager gm = NewGame(cfg);
            gm.GetCity(Slice.Ashford).ownerFactionId = OwnerIds.Player;
            Assert.IsTrue(gm.TryBankDeposit(1500).success); // clean 500, bank 1500
            gm.State.tickIndex = 150;
            TributeStatus s = gm.TributeStatus;
            Assert.IsTrue(s.dueNow);
            Assert.AreEqual(1500, s.quota, "1000 x (1 + 0.5 x 1 owned city)");
            Assert.AreEqual(500, s.cleanCash);
            Assert.IsFalse(s.canAffordClean, "the bank balance does not count as clean cash");
        }

        // ------------------------------------------------------------------ Pay Clean

        [Test]
        public void PayClean_TakesTheQuotaFromCleanCash_SettlesTheWeek_AndWinsTheRun()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewGame(null, 1500);
                gm.State.player.dirtyCash = 400;
                gm.State.tickIndex = 150;
                int cashEvents = rec.CashCount;

                CoreResult r = gm.TryPayTributeClean();

                Assert.IsTrue(r.success, r.error);
                Assert.AreEqual(500, gm.State.player.cleanCash, "1500 - 1000");
                Assert.AreEqual(400, gm.State.player.dirtyCash, "dirty cash untouched");
                Assert.AreEqual(1, gm.State.player.tributesPaid);
                Assert.AreEqual(0, gm.State.player.strikes);
                Assert.AreEqual(50, gm.State.player.xp, "xpTributeHit");
                Assert.AreEqual(166L, gm.State.player.tributeSettledTick);
                Assert.AreEqual(RunOutcomes.Won, gm.State.player.runOutcome);
                Assert.AreEqual(RunStateRules.WinReasonTribute, gm.State.player.runOutcomeReason);
                Assert.IsNotNull(rec);
                Assert.IsTrue(rec.CashCount > cashEvents, "OnCashChanged raised");
                Assert.AreEqual(1, rec.RunEndedCount, "OnRunEnded raised when the first tribute is paid");
                Assert.AreEqual(RunOutcomes.Won, rec.LastOutcome);
                Assert.IsTrue(rec.WorldEvents.Exists(e => e != null && e.type == WorldEventTypes.TributePaid && e.tick == 150));
                Assert.IsTrue(HasLog(gm, WorldEventTypes.TributePaid, 150));

                TributeStatus after = gm.TributeStatus;
                Assert.IsTrue(after.runOver);
                Assert.IsTrue(after.paidThisWeek);
                Assert.AreEqual("over", after.phase);
                Assert.IsFalse(after.dueNow);
            }
        }

        [Test]
        public void PayClean_Refuses_WhenCleanCashIsShort_AndNeverUsesDirtyOrBank()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.startingCleanCash = 4500;
            GameManager gm = NewGame(cfg);
            Assert.IsTrue(gm.TryBankDeposit(4000).success); // clean 500, bank 4000
            gm.State.player.dirtyCash = 5000;
            gm.State.tickIndex = 150;

            CoreResult r = gm.TryPayTributeClean();

            Assert.IsFalse(r.success);
            Assert.AreEqual("not enough clean cash (need $1000)", r.error);
            Assert.AreEqual(500, gm.State.player.cleanCash, "clean untouched");
            Assert.AreEqual(5000, gm.State.player.dirtyCash, "dirty untouched");
            Assert.AreEqual(4000, gm.BankBalance, "bank untouched");
            Assert.AreEqual(0, gm.State.player.tributesPaid);
            Assert.AreEqual(0L, gm.State.player.tributeSettledTick);
            Assert.IsFalse(HasLog(gm, WorldEventTypes.TributePaid));
            Assert.IsTrue(gm.TributeDueNow, "the bill stays open after a refused payment");
        }

        [Test]
        public void PayClean_Refuses_WhenNoBillIsOpen()
        {
            GameManager gm = NewGame(null, 5000);
            CoreResult early = gm.TryPayTributeClean();
            Assert.IsFalse(early.success);
            Assert.AreEqual("no tribute due", early.error);
            Assert.AreEqual(5000, gm.State.player.cleanCash);
            Assert.AreEqual(0, gm.State.player.tributesPaid);

            gm.State.player.runOutcome = RunOutcomes.Lost;
            gm.State.tickIndex = 150;
            CoreResult over = gm.TryPayTributeClean();
            Assert.IsFalse(over.success);
            Assert.AreEqual("no tribute due", over.error);
        }

        [Test]
        public void PayClean_Early_IsSkippedByTheDueTick_NoDoubleCharge()
        {
            GameManager gm = NewGame(null, 1500);
            gm.State.tickIndex = 150;
            Assert.IsTrue(gm.TryPayTributeClean().success);
            Assert.AreEqual(500, gm.State.player.cleanCash);

            gm.AdvanceTicks(16); // 150 -> 166: the due tick arrives
            Assert.AreEqual(166L, gm.State.tickIndex);
            Assert.AreEqual(500, gm.State.player.cleanCash, "no second charge at the due tick");
            Assert.AreEqual(1, gm.State.player.tributesPaid);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.TributePaid));
            Assert.IsFalse(HasLog(gm, WorldEventTypes.TributeMissed));
            Assert.AreEqual(RunOutcomes.Won, gm.RunOutcome);
        }

        // ------------------------------------------------------------------ Stall

        [Test]
        public void Stall_AppliesRespectAndHeatPenalties_ExtendsDeadline_OncePerWeek()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewGame(null, 500);
                gm.State.tickIndex = 150;
                int respectEvents = rec.RespectCount;
                int heatEvents = rec.HeatCount;

                CoreResult r = gm.TryStallTribute();

                Assert.IsTrue(r.success, r.error);
                Assert.AreEqual(10 - _cfg.tributeStallRespectPenalty, gm.State.player.respect, "Respect -5");
                Assert.AreEqual(_cfg.tributeStallHeatPenalty, gm.GetCity(Slice.Ashford).heat, "home city Heat +10");
                Assert.AreEqual(166L, gm.State.player.tributeStallDueTick);
                Assert.AreEqual(0, gm.State.player.strikes, "a stall is not a strike");
                Assert.AreEqual(0, gm.State.player.tributesPaid);
                Assert.IsTrue(rec.RespectCount > respectEvents, "OnRespectChanged raised");
                Assert.IsTrue(rec.HeatCount > heatEvents, "OnHeatChanged raised (home city)");
                Assert.IsTrue(HasLog(gm, WorldEventTypes.TributeStalled, 150));
                Assert.IsTrue(rec.WorldEvents.Exists(e => e != null && e.type == WorldEventTypes.TributeStalled));

                TributeStatus s = gm.TributeStatus;
                Assert.IsTrue(s.dueNow, "the bill stays open during the grace window");
                Assert.IsTrue(s.stalled);
                Assert.IsFalse(s.canStall);
                Assert.AreEqual("stalled", s.phase);
                Assert.AreEqual(166L + _cfg.tributeStallGraceTicks, s.deadlineTick, "deadline = due tick + grace (24)");
                Assert.AreEqual(40L, s.ticksLeft, "190 - 150");
                Assert.AreEqual(1, s.daysLeft, "Day 8 - Day 7 (tick 150 is Day 7 06:00)");

                CoreResult again = gm.TryStallTribute();
                Assert.IsFalse(again.success);
                Assert.AreEqual("already stalled this week", again.error);
                Assert.AreEqual(10 - _cfg.tributeStallRespectPenalty, gm.State.player.respect, "no second respect hit");
                Assert.AreEqual(_cfg.tributeStallHeatPenalty, gm.GetCity(Slice.Ashford).heat, "no second heat hit");
                Assert.AreEqual(1, CountLog(gm, WorldEventTypes.TributeStalled));
            }
        }

        [Test]
        public void Stall_Refused_BeforeTheWindow_AndAfterTheRunEnded()
        {
            GameManager gm = NewGame(null, 5000);
            CoreResult early = gm.TryStallTribute();
            Assert.IsFalse(early.success);
            Assert.AreEqual("no tribute due", early.error);
            Assert.AreEqual(10, gm.State.player.respect);
            Assert.AreEqual(0, gm.GetCity(Slice.Ashford).heat);

            gm.State.player.runOutcome = RunOutcomes.Won;
            gm.State.tickIndex = 150;
            CoreResult over = gm.TryStallTribute();
            Assert.IsFalse(over.success);
            Assert.AreEqual("no tribute due", over.error);
        }

        [Test]
        public void StalledWeek_ProcessIfDueDefers_ToTheGraceDeadline()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.cleanCash = 500; // cannot pay
            Assert.IsTrue(TributeRules.Stall(state, _cfg, 150).success);

            Assert.AreEqual(TributeOutcome.Stalled, TributeRules.ProcessIfDue(state, _cfg, 166), "due tick of a stalled week defers");
            Assert.AreEqual(0, state.player.strikes);
            Assert.AreEqual(0L, state.player.tributeSettledTick);

            Assert.AreEqual(TributeOutcome.NotDue, TributeRules.ProcessIfDue(state, _cfg, 167));
            Assert.AreEqual(TributeOutcome.NotDue, TributeRules.ProcessIfDue(state, _cfg, 189));

            Assert.AreEqual(TributeOutcome.Missed, TributeRules.ProcessIfDue(state, _cfg, 190), "grace deadline: default enforcement");
            Assert.AreEqual(1, state.player.strikes);
            Assert.AreEqual(166L, state.player.tributeSettledTick);
            Assert.AreEqual(_cfg.tributeStallHeatPenalty + _cfg.strikeHeat, state.FindCity(Slice.Ashford).heat, "stall Heat 10 + strike Heat 25");
            Assert.IsNotNull(FindEvent(state, WorldEventTypes.TributeMissed, 190));
            Assert.IsNotNull(FindEvent(state, WorldEventTypes.TributeDefaulted, 190));
        }

        [Test]
        public void StalledWeek_PayCleanDuringGrace_SettlesTheWeek()
        {
            GameManager gm = NewGame(null, 500);
            gm.State.tickIndex = 150;
            Assert.IsTrue(gm.TryStallTribute().success);

            Assert.AreEqual(TributeOutcome.Stalled, TributeRules.ProcessIfDue(gm.State, _cfg, 166), "due tick defers");
            Assert.AreEqual(0, gm.State.player.tributesPaid);

            gm.State.player.cleanCash = 1000; // the money arrives during the grace window
            gm.State.tickIndex = 170;
            Assert.IsTrue(gm.TributeDueNow, "grace window keeps the bill open");
            CoreResult r = gm.TryPayTributeClean();
            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(0, gm.State.player.cleanCash);
            Assert.AreEqual(1, gm.State.player.tributesPaid);
            Assert.AreEqual(166L, gm.State.player.tributeSettledTick, "settles the week's due tick");
            Assert.AreEqual(RunOutcomes.Won, gm.RunOutcome);

            Assert.AreEqual(TributeOutcome.NotDue, TributeRules.ProcessIfDue(gm.State, _cfg, 190), "settled: the grace deadline does nothing");
            Assert.AreEqual(0, gm.State.player.strikes);
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.TributePaid));
        }

        [Test]
        public void StalledWeek_AutoPayAtDeadline_WhenCashIsAvailable()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.cleanCash = 500;
            Assert.IsTrue(TributeRules.Stall(state, _cfg, 150).success);
            Assert.AreEqual(TributeOutcome.Stalled, TributeRules.ProcessIfDue(state, _cfg, 166));

            state.player.cleanCash = 2000;
            Assert.AreEqual(TributeOutcome.Paid, TributeRules.ProcessIfDue(state, _cfg, 190));
            Assert.AreEqual(1000, state.player.cleanCash);
            Assert.AreEqual(1, state.player.tributesPaid);
            Assert.AreEqual(0, state.player.strikes);
            Assert.AreEqual(RunOutcomes.Won, state.player.runOutcome);
            Assert.AreEqual(166L, state.player.tributeSettledTick);
        }

        [Test]
        public void StalledWeek_DefaultsTwice_ReachesTheLossThreshold()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.cleanCash = 0;
            Assert.IsTrue(TributeRules.Stall(state, _cfg, 150).success);
            Assert.AreEqual(TributeOutcome.Stalled, TributeRules.ProcessIfDue(state, _cfg, 166));
            Assert.AreEqual(TributeOutcome.Missed, TributeRules.ProcessIfDue(state, _cfg, 190));
            Assert.AreEqual(1, state.player.strikes);
            Assert.AreEqual(RunOutcomes.InProgress, state.player.runOutcome);

            // Week 2: stall is available again for the new week (tick 334 due, window from 310).
            Assert.AreEqual(334L, TributeRules.NextDueTick(state, _cfg));
            Assert.IsTrue(TributeRules.Stall(state, _cfg, 320).success, "one stall per week, not per run");
            Assert.AreEqual(TributeOutcome.Stalled, TributeRules.ProcessIfDue(state, _cfg, 334));
            Assert.AreEqual(TributeOutcome.Missed, TributeRules.ProcessIfDue(state, _cfg, 358));
            Assert.AreEqual(2, state.player.strikes);
            Assert.AreEqual(RunOutcomes.Lost, state.player.runOutcome);
        }

        // ------------------------------------------------------------------ Default

        [Test]
        public void Default_Verb_AppliesEnforcementNow_AndSettlesTheWeek()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewGame(null, 500);
                gm.State.tickIndex = 150;
                int heatEvents = rec.HeatCount;

                CoreResult r = gm.TryDefaultTribute();

                Assert.IsTrue(r.success, r.error);
                Assert.AreEqual(1, gm.State.player.strikes);
                Assert.AreEqual(500, gm.State.player.cleanCash, "default pays nothing");
                Assert.AreEqual(_cfg.strikeHeat, gm.GetCity(Slice.Ashford).heat, "home city Heat +strikeHeat");
                Assert.AreEqual(_cfg.strikeAggressionBump, gm.GetCity(Slice.Ashford).rivalAggressionBonus);
                Assert.AreEqual(_cfg.strikeAggressionBump, gm.GetCity(Slice.CityB).rivalAggressionBonus);
                Assert.AreEqual(166L, gm.State.player.tributeSettledTick);
                Assert.IsTrue(rec.HeatCount > heatEvents);
                Assert.IsTrue(rec.WorldEvents.Exists(e => e != null && e.type == WorldEventTypes.TributeDefaulted && e.tick == 150));
                Assert.IsTrue(rec.WorldEvents.Exists(e => e != null && e.type == WorldEventTypes.TributeMissed && e.tick == 150));
                Assert.IsTrue(HasLog(gm, WorldEventTypes.TributeDefaulted, 150));

                TributeStatus after = gm.TributeStatus;
                Assert.IsFalse(after.dueNow, "the week is settled — no bill open until the next window");
                Assert.AreEqual("idle", after.phase);
                Assert.AreEqual(334L, after.dueTick);

                Assert.AreEqual(TributeOutcome.NotDue, TributeRules.ProcessIfDue(gm.State, _cfg, 166), "the due tick skips a defaulted week");
                Assert.AreEqual(1, gm.State.player.strikes);

                CoreResult again = gm.TryDefaultTribute();
                Assert.IsFalse(again.success);
                Assert.AreEqual("no tribute due", again.error);
            }
        }

        [Test]
        public void Default_Verb_SecondStrike_LosesTheRun_AndRaisesRunEnded()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewGame(null, 0);
                gm.State.tickIndex = 150;
                Assert.IsTrue(gm.TryDefaultTribute().success);
                Assert.AreEqual(RunOutcomes.InProgress, gm.RunOutcome);
                Assert.AreEqual(0, rec.RunEndedCount);

                gm.State.tickIndex = 320; // week 2 window (334 - 24 = 310)
                Assert.IsTrue(gm.TributeDueNow);
                Assert.IsTrue(gm.TryDefaultTribute().success);
                Assert.AreEqual(2, gm.State.player.strikes);
                Assert.AreEqual(RunOutcomes.Lost, gm.RunOutcome);
                Assert.AreEqual(RunStateRules.LossReasonStrikes(_cfg), gm.RunOutcomeReason);
                Assert.AreEqual(1, rec.RunEndedCount);
                Assert.AreEqual(RunOutcomes.Lost, rec.LastOutcome);
                Assert.IsFalse(gm.TributeDueNow, "run over: no further bill");
            }
        }

        [Test]
        public void Default_Verb_Refused_WhenNoBillIsOpen()
        {
            GameManager gm = NewGame(null, 0);
            CoreResult early = gm.TryDefaultTribute();
            Assert.IsFalse(early.success);
            Assert.AreEqual("no tribute due", early.error);
            Assert.AreEqual(0, gm.State.player.strikes);
        }

        // ------------------------------------------------------------------ unchanged auto path

        [Test]
        public void DueTick_WithoutADecision_AutoPays_WhenCleanCashCoversTheQuota()
        {
            GameManager gm = NewGame(null, 1000);
            gm.State.tickIndex = 165;
            gm.AdvanceTick(); // -> tick 166
            Assert.AreEqual(1, gm.State.player.tributesPaid);
            Assert.AreEqual(0, gm.State.player.cleanCash);
            Assert.AreEqual(166L, gm.State.player.tributeSettledTick);
            Assert.AreEqual(RunOutcomes.Won, gm.RunOutcome);
            TributeStatus s = gm.TributeStatus;
            Assert.IsTrue(s.runOver);
            Assert.IsTrue(s.paidThisWeek);
            Assert.AreEqual("over", s.phase);
            Assert.IsFalse(s.dueNow);
        }

        [Test]
        public void DueTick_WithoutADecision_AndShortCleanCash_DefaultsWithBothEvents()
        {
            GameManager gm = NewGame(null, 999);
            gm.State.tickIndex = 165;
            gm.AdvanceTick(); // -> tick 166
            Assert.AreEqual(1, gm.State.player.strikes);
            Assert.AreEqual(166L, gm.State.player.tributeSettledTick);
            Assert.IsTrue(HasLog(gm, WorldEventTypes.TributeMissed, 166));
            Assert.IsTrue(HasLog(gm, WorldEventTypes.TributeDefaulted, 166));
            Assert.IsFalse(gm.TributeDueNow, "settled at the due tick");
            Assert.AreEqual(334L, gm.TributeStatus.dueTick);
        }

        [Test]
        public void NextWeek_BillOpensAgain_AndCanBePaidThroughTheVerb()
        {
            GameManager gm = NewGame(null, 0);
            gm.State.tickIndex = 150;
            Assert.IsTrue(gm.TryDefaultTribute().success); // week 1 default (strike 1), still InProgress
            gm.State.player.cleanCash = 2000;
            gm.State.tickIndex = 310; // week 2 window opens (334 - 24)
            Assert.IsTrue(gm.TributeDueNow);
            TributeStatus s = gm.TributeStatus;
            Assert.AreEqual(334L, s.dueTick);
            Assert.AreEqual(334L, s.deadlineTick);
            Assert.IsTrue(s.canStall, "a new week gets its own stall");
            CoreResult r = gm.TryPayTributeClean();
            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(1000, gm.State.player.cleanCash);
            Assert.AreEqual(1, gm.State.player.tributesPaid);
            Assert.AreEqual(1, gm.State.player.strikes);
            Assert.AreEqual(RunOutcomes.Won, gm.RunOutcome);
            Assert.AreEqual(334L, gm.State.player.tributeSettledTick);
        }

        private static WorldEvent FindEvent(WorldState state, string type, long tick)
        {
            for (int i = 0; i < state.log.Count; i++)
            {
                WorldEvent e = state.log[i];
                if (e != null && e.type == type && e.tick == tick) return e;
            }
            return null;
        }
    }
}
