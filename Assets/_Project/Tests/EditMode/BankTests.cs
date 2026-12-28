using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Wave F (schemaVersion 11) — the bank: clean-only deposits / withdrawals, daily interest
    /// (minimum balance / per-mille rate / anti-snowball cap), the rollover payout and its event,
    /// read helpers, save round-trip, migration and normalisation.
    /// </summary>
    [TestFixture]
    public class BankTests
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
            _cfg.staffDealerRobbedChancePerMille = 0;
            _cfg.staffDealerArrestedChancePerMille = 0;
            _cfg.clockLockHour = 0;
            _cfg.wakeHour = 0;
            _cfg.curfewSuspicionPerTick = 0;
            _catalog = Slice.BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private GameManager NewGame(BalanceConfig cfg = null)
        {
            GameManager gm = new GameManager(cfg ?? _cfg, _catalog);
            gm.NewGame();
            return gm;
        }

        private static int CountLog(GameManager gm, string type)
        {
            int n = 0;
            for (int i = 0; i < gm.State.log.Count; i++) if (gm.State.log[i].type == type) n++;
            return n;
        }

        private static string FindLogSummary(GameManager gm, string type)
        {
            for (int i = gm.State.log.Count - 1; i >= 0; i--) if (gm.State.log[i].type == type) return gm.State.log[i].summary;
            return "";
        }

        // ------------------------------------------------------------------ defaults / read helpers

        [Test]
        public void NewGame_HasEmptyBank_AndDefaultTunables()
        {
            GameManager gm = NewGame();
            Assert.AreEqual(0, gm.BankBalance);
            Assert.AreEqual(0, gm.BankInterestPaid);
            Assert.AreEqual(0, gm.BankInterestPerDay, "no balance, no interest preview");
            Assert.AreEqual(0, gm.State.player.bankBalance);
            Assert.AreEqual(0, gm.State.player.bankInterestPaid);
            Assert.AreEqual(5, _cfg.bankInterestPerMille);
            Assert.AreEqual(100, _cfg.bankInterestMinBalance);
            Assert.AreEqual(250, _cfg.bankInterestCapPerDay);
        }

        [Test]
        public void Clone_CopiesTheBankTunables()
        {
            BalanceConfig clone = _cfg.Clone();
            clone.bankInterestPerMille = 9;
            clone.bankInterestMinBalance = 50;
            clone.bankInterestCapPerDay = 10;
            Assert.AreEqual(5, _cfg.bankInterestPerMille, "original untouched");
            Assert.AreEqual(100, _cfg.bankInterestMinBalance);
            Assert.AreEqual(250, _cfg.bankInterestCapPerDay);
            BalanceConfig fresh = _cfg.Clone();
            Assert.AreEqual(5, fresh.bankInterestPerMille);
            Assert.AreEqual(100, fresh.bankInterestMinBalance);
            Assert.AreEqual(250, fresh.bankInterestCapPerDay);
        }

        // ------------------------------------------------------------------ deposit / withdraw

        [Test]
        public void Deposit_MovesCleanCashToBank_LogsAndRaisesCashChanged()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewGame();
                gm.AddCleanCash(150);
                Assert.AreEqual(200, gm.State.player.cleanCash);

                CoreResult r = gm.TryBankDeposit(120);
                Assert.IsTrue(r.success, r.error);
                Assert.AreEqual(80, gm.State.player.cleanCash);
                Assert.AreEqual(120, gm.BankBalance);
                Assert.AreEqual(80, rec.LastClean);
                Assert.IsTrue(rec.CashCount > 0);
                Assert.AreEqual(1, CountLog(gm, WorldEventTypes.BankDeposit));
                Assert.AreEqual("Banked $120 clean.", FindLogSummary(gm, WorldEventTypes.BankDeposit));
            }
        }

        [Test]
        public void Deposit_Refuses_AmountNotPositive_AndInsufficientCleanCash()
        {
            GameManager gm = NewGame();
            gm.AddCleanCash(50); // clean 100
            gm.AddDirtyCash(400);

            CoreResult zero = gm.TryBankDeposit(0);
            Assert.IsFalse(zero.success);
            Assert.AreEqual("amount must be > 0", zero.error);
            CoreResult negative = gm.TryBankDeposit(-25);
            Assert.IsFalse(negative.success);
            Assert.AreEqual("amount must be > 0", negative.error);

            CoreResult tooMuch = gm.TryBankDeposit(101);
            Assert.IsFalse(tooMuch.success);
            Assert.AreEqual("insufficient clean cash: need $101, have $100", tooMuch.error);
            Assert.AreEqual(100, gm.State.player.cleanCash, "failed deposit changes nothing");
            Assert.AreEqual(0, gm.BankBalance);
            Assert.AreEqual(400, gm.State.player.dirtyCash);
            Assert.AreEqual(0, CountLog(gm, WorldEventTypes.BankDeposit));
        }

        [Test]
        public void Deposit_IgnoresDirtyCash_DirtyCannotEnterTheBank()
        {
            GameManager gm = NewGame();
            Assert.AreEqual(50, gm.State.player.cleanCash);
            gm.AddDirtyCash(500);
            CoreResult r = gm.TryBankDeposit(300);
            Assert.IsFalse(r.success, "dirty cash is not deposit-able");
            Assert.AreEqual(50, gm.State.player.cleanCash);
            Assert.AreEqual(500, gm.State.player.dirtyCash, "dirty cash untouched");
            Assert.AreEqual(0, gm.BankBalance);
        }

        [Test]
        public void Withdraw_MovesBankToCleanCash_LogsAndRaisesCashChanged()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = NewGame();
                gm.AddCleanCash(450); // clean 500
                Assert.IsTrue(gm.TryBankDeposit(400).success);
                Assert.AreEqual(100, gm.State.player.cleanCash);
                Assert.AreEqual(400, gm.BankBalance);

                CoreResult r = gm.TryBankWithdraw(250);
                Assert.IsTrue(r.success, r.error);
                Assert.AreEqual(150, gm.BankBalance);
                Assert.AreEqual(350, gm.State.player.cleanCash);
                Assert.AreEqual(350, rec.LastClean);
                Assert.AreEqual(1, CountLog(gm, WorldEventTypes.BankWithdraw));
                Assert.AreEqual("Withdrew $250 clean from the bank.", FindLogSummary(gm, WorldEventTypes.BankWithdraw));
            }
        }

        [Test]
        public void Withdraw_Refuses_AmountNotPositive_AndInsufficientBankBalance()
        {
            GameManager gm = NewGame();
            gm.AddCleanCash(150);
            Assert.IsTrue(gm.TryBankDeposit(100).success);

            CoreResult zero = gm.TryBankWithdraw(0);
            Assert.IsFalse(zero.success);
            Assert.AreEqual("amount must be > 0", zero.error);
            CoreResult negative = gm.TryBankWithdraw(-1);
            Assert.IsFalse(negative.success);

            CoreResult tooMuch = gm.TryBankWithdraw(101);
            Assert.IsFalse(tooMuch.success);
            Assert.AreEqual("insufficient bank balance: need $101, have $100", tooMuch.error);
            Assert.AreEqual(100, gm.BankBalance, "failed withdrawal changes nothing");
            Assert.AreEqual(100, gm.State.player.cleanCash);
            Assert.AreEqual(0, CountLog(gm, WorldEventTypes.BankWithdraw));
        }

        [Test]
        public void DepositAndWithdraw_RoundTrip_RestoresTheSameBalances()
        {
            GameManager gm = NewGame();
            gm.AddCleanCash(1000);
            int cleanBefore = gm.State.player.cleanCash;
            Assert.IsTrue(gm.TryBankDeposit(750).success);
            Assert.IsTrue(gm.TryBankWithdraw(750).success);
            Assert.AreEqual(cleanBefore, gm.State.player.cleanCash);
            Assert.AreEqual(0, gm.BankBalance);
            Assert.IsTrue(gm.TryBankDeposit(cleanBefore).success);
            Assert.AreEqual(0, gm.State.player.cleanCash, "the whole clean balance can sit in the bank");
            Assert.AreEqual(cleanBefore, gm.BankBalance);
            Assert.IsTrue(gm.TryBankWithdraw(cleanBefore).success);
            Assert.AreEqual(cleanBefore, gm.State.player.cleanCash);
        }

        // ------------------------------------------------------------------ interest math

        [Test]
        public void InterestPerDay_ZeroBelowMinimumBalance_AndFloorsPerMille()
        {
            Assert.AreEqual(0, BankRules.InterestPerDay(0, _cfg));
            Assert.AreEqual(0, BankRules.InterestPerDay(99, _cfg), "below bankInterestMinBalance 100");
            Assert.AreEqual(0, BankRules.InterestPerDay(100, _cfg), "floor(100 x 5 / 1000) = 0");
            Assert.AreEqual(0, BankRules.InterestPerDay(199, _cfg), "floor(199 x 5 / 1000) = 0");
            Assert.AreEqual(1, BankRules.InterestPerDay(200, _cfg), "floor(200 x 5 / 1000) = 1");
            Assert.AreEqual(5, BankRules.InterestPerDay(1000, _cfg));
            Assert.AreEqual(50, BankRules.InterestPerDay(10000, _cfg));
            Assert.AreEqual(249, BankRules.InterestPerDay(49999, _cfg));
        }

        [Test]
        public void InterestPerDay_CapLimitsLargeBalances()
        {
            Assert.AreEqual(250, BankRules.InterestPerDay(50000, _cfg), "50,000 x 0.5% = 250 = cap");
            Assert.AreEqual(250, BankRules.InterestPerDay(1000000, _cfg), "capped at bankInterestCapPerDay 250");
            Assert.AreEqual(250, BankRules.InterestPerDay(int.MaxValue, _cfg), "no overflow at int.MaxValue");
        }

        [Test]
        public void InterestPerDay_HonoursCustomRateMinAndCap()
        {
            BalanceConfig cfg = _cfg.Clone();
            cfg.bankInterestPerMille = 10; // 1%/day
            cfg.bankInterestMinBalance = 0;
            cfg.bankInterestCapPerDay = 40;
            Assert.AreEqual(10, BankRules.InterestPerDay(1000, cfg));
            Assert.AreEqual(40, BankRules.InterestPerDay(10000, cfg), "capped at 40");

            cfg.bankInterestPerMille = 0;
            Assert.AreEqual(0, BankRules.InterestPerDay(10000, cfg), "0 per mille disables interest");
            cfg.bankInterestPerMille = 10;
            cfg.bankInterestCapPerDay = 0;
            Assert.AreEqual(0, BankRules.InterestPerDay(10000, cfg), "0 cap disables interest");
            cfg.bankInterestCapPerDay = 40;
            cfg.bankInterestMinBalance = 2000;
            Assert.AreEqual(0, BankRules.InterestPerDay(1999, cfg), "custom minimum balance");
            Assert.AreEqual(20, BankRules.InterestPerDay(2000, cfg));
        }

        [Test]
        public void BankInterestPerDay_IsAPreviewOfTheNextRollover()
        {
            BalanceConfig cfg = _cfg.Clone();
            GameManager gm = NewGame(cfg);
            gm.AddCleanCash(9950); // clean 10000
            Assert.AreEqual(0, gm.BankInterestPerDay, "clean cash outside the bank earns nothing");
            Assert.IsTrue(gm.TryBankDeposit(10000).success);
            Assert.AreEqual(50, gm.BankInterestPerDay, "10,000 x 0.5% = $50/day preview");
        }

        // ------------------------------------------------------------------ rollover

        [Test]
        public void Rollover_PaysInterest_LogsEvent_AndAccumulatesBankInterestPaid()
        {
            GameManager gm = NewGame();
            gm.AddCleanCash(9950); // clean 10000
            Assert.IsTrue(gm.TryBankDeposit(10000).success);
            gm.State.AddEvent(new WorldEvent(7, Slice.Ashford, "test", "", "", "clear log"), 50);
            gm.State.log.Clear();

            gm.AdvanceTicks(17); // tick 24 = day rollover

            Assert.AreEqual(24L, gm.State.tickIndex);
            Assert.AreEqual(10050, gm.BankBalance, "10000 + 50 interest");
            Assert.AreEqual(50, gm.BankInterestPaid, "lifetime interest tracked");
            Assert.AreEqual(1, CountLog(gm, WorldEventTypes.BankInterest));
            Assert.AreEqual("Bank interest: +$50 clean.", FindLogSummary(gm, WorldEventTypes.BankInterest));

            gm.AdvanceTicks(24); // tick 48 = next rollover: 10050 x 0.5% = 50 (floor 50.25)
            Assert.AreEqual(10100, gm.BankBalance);
            Assert.AreEqual(100, gm.BankInterestPaid);
            Assert.AreEqual(2, CountLog(gm, WorldEventTypes.BankInterest));
        }

        [Test]
        public void Rollover_NoInterestBelowMinimum_NoEvent_AndNoDirtyInterest()
        {
            GameManager gm = NewGame();
            gm.AddCleanCash(20); // clean 70
            Assert.IsTrue(gm.TryBankDeposit(70).success); // below min 100
            gm.AddDirtyCash(500);
            gm.AdvanceTicks(17); // tick 24 rollover

            Assert.AreEqual(70, gm.BankBalance, "no interest under bankInterestMinBalance");
            Assert.AreEqual(0, gm.BankInterestPaid);
            Assert.AreEqual(0, CountLog(gm, WorldEventTypes.BankInterest));
            Assert.AreEqual(500, gm.State.player.dirtyCash, "dirty cash is never banked or interested");
        }

        [Test]
        public void Rollover_InterestIsCapped_AndCompoundsFromTheNewBalance()
        {
            BalanceConfig cfg = _cfg.Clone();
            GameManager gm = NewGame(cfg);
            gm.AddCleanCash(99950); // clean 100000
            Assert.IsTrue(gm.TryBankDeposit(100000).success);

            gm.AdvanceTicks(17); // tick 24 rollover: 100000 x 0.5% = 500 -> capped at 250
            Assert.AreEqual(100250, gm.BankBalance);
            Assert.AreEqual(250, gm.BankInterestPaid);
            Assert.AreEqual(250, gm.BankInterestPerDay, "preview stays at the cap");
        }

        [Test]
        public void Withdraw_DoesNotChangeAlreadyPaidInterest()
        {
            GameManager gm = NewGame();
            gm.AddCleanCash(9950);
            Assert.IsTrue(gm.TryBankDeposit(10000).success);
            gm.AdvanceTicks(17); // +50 interest -> 10050
            Assert.IsTrue(gm.TryBankWithdraw(10050).success);
            Assert.AreEqual(0, gm.BankBalance);
            Assert.AreEqual(50, gm.BankInterestPaid, "lifetime interest stays");
            Assert.AreEqual(0, gm.BankInterestPerDay);
            gm.AdvanceTicks(24); // rollover with an empty bank: nothing paid
            Assert.AreEqual(0, gm.BankBalance);
            Assert.AreEqual(50, gm.BankInterestPaid);
        }

        // ------------------------------------------------------------------ save / migration / normalise

        [Test]
        public void SaveRoundTrip_PreservesBankFields()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.AddCleanCash(9950);
            Assert.IsTrue(gm.TryBankDeposit(10000).success);
            gm.AdvanceTicks(17); // one interest payout -> bankBalance 10050, bankInterestPaid 50

            Assert.IsTrue(saves.Save(gm.State), "save");
            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(12, result.fromSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "v11 state with bank fields round-trips deep-equal");
            Assert.AreEqual(10050, result.state.player.bankBalance);
            Assert.AreEqual(50, result.state.player.bankInterestPaid);
        }

        [Test]
        public void MigrationV10ToV11_DefaultsBankFields()
        {
            WorldState v10 = GameManager.CreateNewState(_cfg, _catalog);
            v10.schemaVersion = 10;
            v10.player.bankBalance = -40;
            v10.player.bankInterestPaid = -7;
            WorldState migrated = SaveMigration.Migrate(v10);
            Assert.AreEqual(12, migrated.schemaVersion, "v10 save migrates two steps to the current schema 12");
            Assert.AreEqual(0, migrated.player.bankBalance);
            Assert.AreEqual(0, migrated.player.bankInterestPaid);
        }

        [Test]
        public void Normalise_ClampsNegativeBankFields()
        {
            WorldState state = GameManager.CreateNewState(_cfg, _catalog);
            state.player.bankBalance = -500;
            state.player.bankInterestPaid = -10;
            SaveMigration.Normalise(state);
            Assert.AreEqual(0, state.player.bankBalance);
            Assert.AreEqual(0, state.player.bankInterestPaid);

            state.player.bankBalance = 1234;
            state.player.bankInterestPaid = 56;
            SaveMigration.Normalise(state);
            Assert.AreEqual(1234, state.player.bankBalance, "valid bank values are kept");
            Assert.AreEqual(56, state.player.bankInterestPaid);
        }

        [Test]
        public void Bank_IsIndependentOfLaundering_AndOfWages()
        {
            // Money in the bank is out of reach for the daily wage bill (clean cash only) — and
            // the bank pays interest even while dirty cash sits unlaundered.
            GameManager gm = NewGame();
            gm.AddDirtyCash(300);
            gm.AddCleanCash(9950);
            Assert.IsTrue(gm.TryBankDeposit(10000).success);
            Assert.AreEqual(0, gm.State.player.cleanCash);
            Assert.AreEqual(300, gm.State.player.dirtyCash);
            gm.AdvanceTicks(17); // tick 24 rollover
            Assert.AreEqual(10050, gm.BankBalance, "interest paid regardless of dirty cash");
            Assert.AreEqual(300, gm.State.player.dirtyCash, "interest is clean, dirty cash untouched");
            Assert.AreEqual(0, gm.State.player.cleanCash, "interest stays in the bank until withdrawn");
        }
    }
}
