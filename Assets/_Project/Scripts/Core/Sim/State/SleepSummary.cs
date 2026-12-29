using System;
using System.Collections.Generic;
using Underlord.Core.Minigames;

namespace Underlord.Core
{
    /// <summary>One product row of the Sleep Summary sales table.</summary>
    public sealed class SleepSaleLine
    {
        public string productId = "";
        public string productName = "";
        public MoneyScheme scheme = MoneyScheme.None;
        public string schemeName = "";
        public int units = 0;
        public int revenue = 0;
    }

    /// <summary>One money-scheme row of the Sleep Summary scheme breakdown (revenue per scheme).</summary>
    public sealed class SleepSchemeLine
    {
        public MoneyScheme scheme = MoneyScheme.None;
        public string schemeName = "";
        public int revenue = 0;
    }

    /// <summary>One expense row of the Sleep Summary (kind wages / supplies / fines / launder / other).</summary>
    public sealed class SleepExpenseLine
    {
        public string kind = "";
        public string label = "";
        public int amount = 0;
    }

    /// <summary>
    /// Wave G — snapshot of the day that just ended, shown by the Sleep / End-of-Day Summary:
    /// sales, scheme breakdown, other income, expenses, net, respect/level/xp, overnight Heat
    /// move, weekly tribute countdown, autosave confirmation. NOT saved (rebuilt on demand from
    /// the in-memory ledger + live WorldState).
    ///
    /// GameManager.PrepareSleepSummary() returns the preview before Sleep() jumps the clock
    /// (heatAfter is then the projected post-rollover Heat via LawSim.HeatDecayFor);
    /// GameManager.Sleep() fills GameManager.LastSleepSummary after waking (autosaved = true when
    /// the autosave slot was written, heatAfter/cleanAfter/dirty/respect/level/xp actual).
    /// Text rendering lives in SleepSummaryFormat (pure, engine-free).
    /// </summary>
    public sealed class SleepSummary
    {
        // header
        public int day = 1;          // the ledger day covered (the day that ended)
        public int wakeDay = 1;      // GameClock day when the summary is shown (after Sleep)
        public int hour = 7;         // wake hour
        public string characterId = "";
        public string characterName = "";
        public string cityId = "";
        public string cityName = "";

        // sales
        public List<SleepSaleLine> salesLines = new List<SleepSaleLine>();
        public int salesTotal = 0;
        public int salesClean = 0;
        public int salesDirty = 0;
        public int salesUnits = 0;
        public List<SleepSchemeLine> schemeLines = new List<SleepSchemeLine>();

        // income (other than sales)
        public int incomeOther = 0;
        public int incomeInterest = 0;
        public int incomeQuests = 0;
        public int incomeStorylets = 0;
        public int incomeSitDowns = 0;
        public int incomeCollected = 0;
        public int incomeUnlabelled = 0;
        public int incomeTotal = 0;

        // expenses
        public int expenseTotal = 0;
        public int spendWages = 0;
        public int spendSupplies = 0;
        public int spendFines = 0;
        public int spendLaunderFee = 0;
        public int spendOther = 0;
        public List<SleepExpenseLine> expenseLines = new List<SleepExpenseLine>();
        /// <summary>Dirty converted to clean (laundering; a transfer, not income or expense).</summary>
        public int laundered = 0;

        // net / cash
        public int netChange = 0;
        public int cleanBefore = 0;
        public int cleanAfter = 0;
        public int cleanChange = 0;
        public int dirtyBefore = 0;
        public int dirty = 0;        // dirty cash now
        public int dirtyChange = 0;
        public int bankAfter = 0;
        public int bankChange = 0;

        // progression
        public int respect = 0;
        public int respectChange = 0;
        public int level = 1;
        public int xp = 0;
        public int xpForNextLevel = 0; // 0 at max level

        // heat (player's current city)
        public int heatBefore = 0;
        public int heatAfter = 0;
        public int heatDecay = 0;      // heatBefore - heatAfter (positive = cooled overnight)

        // weekly tribute
        public bool tributeDue = false;
        public bool tributePaidThisWeek = false;
        public int tributeQuota = 0;
        public int tributeDueDay = 0;
        public int tributeDaysLeft = 0;
        public string tributeLine = "";

        // autosave
        public bool autosaved = false;
        public string autosaveSlot = "";
        public string autosaveAt = "";
        public string autosaveError = "";
    }

    /// <summary>Tribute countdown values for the Sleep Summary (see SleepSummaryRules.Tribute).</summary>
    public struct SleepTributeInfo
    {
        public bool due;             // a weekly bill is still ahead
        public bool paidThisWeek;    // the tribute is settled (paid; the slice stops tribute once the run is Won)
        public int quota;            // clean dollars due
        public int dueDay;           // GameClock day of the next due tick (0 when not due)
        public int daysLeft;         // dueDay - today (0 = today)
    }

    /// <summary>Pure Sleep Summary calculations: the weekly tribute countdown (no strings, no state mutation).</summary>
    public static class SleepSummaryRules
    {
        /// <summary>
        /// Weekly tribute countdown at `tick`, from the real TributeRules/GameClock state:
        ///   - run over (Won / an ending / Lost): tribute collection has stopped — paidThisWeek =
        ///     tributesPaid &gt; 0, due = false;
        ///   - InProgress: due = true, dueDay = the next Day 7-like tribute-due tick strictly
        ///     after `tick` (GameClock.TributeDueTick + whole weeks), quota = TributeRules.Quota,
        ///     daysLeft = dueDay - GameClock.DayOf(tick).
        /// </summary>
        public static SleepTributeInfo Tribute(WorldState state, BalanceConfig cfg, long tick, WorldCatalog catalog = null)
        {
            SleepTributeInfo info = new SleepTributeInfo();
            if (state == null || state.player == null || cfg == null) return info;
            info.quota = TributeRules.Quota(state, cfg, catalog);
            PlayerProgress p = state.player;
            string outcome = RunOutcomes.Normalise(p.runOutcome);
            if (outcome != RunOutcomes.InProgress)
            {
                info.due = false;
                info.paidThisWeek = p.tributesPaid > 0;
                return info;
            }
            long first = GameClock.TributeDueTick(cfg);
            long week = GameClock.TicksPerWeek(cfg);
            if (week <= 0) week = 1;
            long next;
            if (tick < first) next = first;
            else next = first + ((tick - first) / week + 1) * week;
            info.due = true;
            info.dueDay = GameClock.DayOf(next, cfg);
            info.daysLeft = info.dueDay - GameClock.DayOf(tick, cfg);
            if (info.daysLeft < 0) info.daysLeft = 0;
            return info;
        }
    }
}
