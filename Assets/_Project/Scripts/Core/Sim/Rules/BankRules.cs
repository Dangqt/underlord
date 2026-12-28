using System;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>
    /// Wave F (v11) — bank system. Pure, deterministic, engine-free.
    ///
    /// PlayerProgress.bankBalance is CLEAN money held at the bank (int, >= 0);
    /// bankInterestPaid is the lifetime clean interest the bank has paid (int, >= 0).
    /// Dirty money never touches the bank: deposits require cleanCash, withdrawals pay
    /// cleanCash (laundering is the shells' job).
    ///
    /// BalanceConfig tunables:
    ///   bankInterestPerMille (5)   deposit rate per day in per mille (5 = 0.5%/day)
    ///   bankInterestMinBalance (100) balances under this earn nothing
    ///   bankInterestCapPerDay (250) anti-snowball cap on the daily interest (0 disables interest)
    ///
    /// InterestPerDay(bank, cfg) = bank &lt; min ? 0 : min(cap, floor(bank * perMille / 1000)).
    ///
    /// ProcessRollover(state, cfg, tick), called from EconomySim at the day rollover: when the
    /// day's interest is &gt; 0 it is added to bankBalance and bankInterestPaid and logged as
    /// WorldEventTypes.BankInterest ("Bank interest: +$N clean.").
    ///
    /// GameManager.TryBankDeposit / TryBankWithdraw charge the two balances through Deposit /
    /// Withdraw here (CoreResult; amount &gt; 0; balance checks) and log bank_deposit /
    /// bank_withdraw.
    /// </summary>
    public static class BankRules
    {
        /// <summary>Interest the bank pays on the balance at the next day rollover (0 below the minimum balance).</summary>
        public static int InterestPerDay(int bankBalance, BalanceConfig cfg)
        {
            if (cfg == null || bankBalance <= 0) return 0;
            if (bankBalance < cfg.bankInterestMinBalance) return 0;
            if (cfg.bankInterestPerMille <= 0) return 0;
            long raw = (long)bankBalance * cfg.bankInterestPerMille / 1000;
            int cap = cfg.bankInterestCapPerDay;
            if (cap <= 0) return 0;
            if (raw > cap) raw = cap;
            if (raw < 0) return 0;
            return raw > int.MaxValue ? int.MaxValue : (int)raw;
        }

        /// <summary>Moves amount from cleanCash into bankBalance. Fails (no change) when amount &lt;= 0 or cleanCash &lt; amount.</summary>
        public static CoreResult Deposit(WorldState state, BalanceConfig cfg, int amount)
        {
            if (state == null || state.player == null) return CoreResult.Fail("state unavailable");
            if (amount <= 0) return CoreResult.Fail("amount must be > 0");
            PlayerProgress p = state.player;
            if (p.cleanCash < amount)
                return CoreResult.Fail("insufficient clean cash: need $" + amount.ToString(CultureInfo.InvariantCulture) + ", have $" + p.cleanCash.ToString(CultureInfo.InvariantCulture));
            p.cleanCash -= amount;
            p.bankBalance += amount;
            return CoreResult.Ok();
        }

        /// <summary>Moves amount from bankBalance into cleanCash. Fails (no change) when amount &lt;= 0 or bankBalance &lt; amount.</summary>
        public static CoreResult Withdraw(WorldState state, BalanceConfig cfg, int amount)
        {
            if (state == null || state.player == null) return CoreResult.Fail("state unavailable");
            if (amount <= 0) return CoreResult.Fail("amount must be > 0");
            PlayerProgress p = state.player;
            if (p.bankBalance < amount)
                return CoreResult.Fail("insufficient bank balance: need $" + amount.ToString(CultureInfo.InvariantCulture) + ", have $" + p.bankBalance.ToString(CultureInfo.InvariantCulture));
            p.bankBalance -= amount;
            p.cleanCash += amount;
            return CoreResult.Ok();
        }

        /// <summary>
        /// Day rollover: pays InterestPerDay into bankBalance, accumulates bankInterestPaid and logs
        /// bank_interest ("Bank interest: +$N clean."). Returns the interest paid (0 off-rollover or
        /// below the minimum balance).
        /// </summary>
        public static int ProcessRollover(WorldState state, BalanceConfig cfg, long tick)
        {
            if (state == null || state.player == null || cfg == null) return 0;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return 0;
            PlayerProgress p = state.player;
            int interest = InterestPerDay(p.bankBalance, cfg);
            if (interest <= 0) return 0;
            p.bankBalance += interest;
            p.bankInterestPaid += interest;
            string cityId = !string.IsNullOrEmpty(p.currentCityId) ? p.currentCityId : p.homeCityId;
            SimLog.Add(state, cfg, tick, cityId ?? "", WorldEventTypes.BankInterest, "bank", OwnerIds.Player,
                "Bank interest: +$" + interest.ToString(CultureInfo.InvariantCulture) + " clean.");
            return interest;
        }
    }
}
