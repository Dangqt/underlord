using System;
using System.Collections.Generic;
using Underlord.Core.Minigames;

namespace Underlord.Core
{
    /// <summary>One product's sales inside a DailyLedger window: units and the cash actually paid.</summary>
    public sealed class LedgerSaleLine
    {
        public string productId = "";
        public string productName = "";
        public MoneyScheme scheme = MoneyScheme.None;
        public int units = 0;
        public int revenue = 0;
    }

    /// <summary>
    /// Wave G — the daily ledger that feeds the Sleep / End-of-Day Summary. Plain in-memory
    /// bookkeeping owned by GameManager; it is NOT part of WorldState and NOT saved (no schema
    /// change). It resets at every day rollover (GameClock day change), when Sleep() finishes and
    /// on NewGame / LoadGame — so it resets on load.
    ///
    /// A ledger window covers one in-game day: from its Begin() cash snapshot to "now". Every
    /// bucket is a positive amount in dollars:
    ///   sales        — per-product units + revenue (Sell, TryCompleteDeal, staff dealer sales)
    ///   income       — interest (bank), quests, storylets, sit-down tributes, collected
    ///                  stockpile/trash, other (reconciled remainder, crises, dialogue, ...)
    ///   expenses     — wages (crew + lieutenants + staff payroll at the rollover), supplies
    ///                  (ingredient buys), fines (frisk fine), launder fee (no fee exists today:
    ///                  stays 0), other (reconciled remainder: business buys, shells, labs,
    ///                  fines taken inside the sim, seizures, ...)
    ///   dirtyToClean — dirty -> clean transfers (laundering; not income or expense)
    ///
    /// Reconcile(totalCashNow) makes the ledger balance to reality: incomeTotal - expenseTotal
    /// always equals the change in (cleanCash + dirtyCash + bankBalance) since cashStart; any
    /// flow that was not recorded explicitly is booked to incomeOther / spendOther. Reconcile is
    /// idempotent for a fixed totalCashNow.
    /// </summary>
    public sealed class DailyLedger
    {
        /// <summary>GameClock day number this window belongs to (1-based).</summary>
        public int dayIndex = 1;
        /// <summary>Tick at which this window opened.</summary>
        public long tickStart = 0;

        // opening snapshot
        public int cashStart = 0;
        public int cleanStart = 0;
        public int dirtyStart = 0;
        public int bankStart = 0;
        public int respectStart = 0;
        public int xpStart = 0;
        public int levelStart = 1;

        /// <summary>Current-city Heat captured just before the rollover that opened this window (-1 = this window did not open at a rollover).</summary>
        public int heatBeforeRollover = -1;
        public string heatBeforeRolloverCityId = "";

        // sales
        public List<LedgerSaleLine> sales = new List<LedgerSaleLine>();
        public int salesUnits = 0;
        public int salesClean = 0;
        public int salesDirty = 0;

        // income (other than sales)
        public int incomeInterest = 0;
        public int incomeQuests = 0;
        public int incomeStorylets = 0;
        public int incomeSitDowns = 0;
        public int incomeCollected = 0;
        public int incomeOther = 0;

        // expenses
        public int spendWages = 0;
        public int spendSupplies = 0;
        public int spendFines = 0;
        public int spendLaunderFee = 0;
        public int spendOther = 0;

        /// <summary>Dirty dollars converted to clean (laundering; a transfer, not income or expense).</summary>
        public int dirtyToClean = 0;

        public int SalesTotal { get { return salesClean + salesDirty; } }
        public int IncomeOther { get { return incomeInterest + incomeQuests + incomeStorylets + incomeSitDowns + incomeCollected + incomeOther; } }
        public int IncomeTotal { get { return SalesTotal + IncomeOther; } }
        public int ExpenseTotal { get { return spendWages + spendSupplies + spendFines + spendLaunderFee + spendOther; } }
        public int NetChange { get { return IncomeTotal - ExpenseTotal; } }

        /// <summary>Opens a fresh window for the given day/tick from the state's current cash/progress.</summary>
        public void Begin(WorldState state, long tick, int dayIndex)
        {
            this.dayIndex = dayIndex;
            tickStart = tick;
            sales.Clear();
            salesUnits = 0;
            salesClean = 0;
            salesDirty = 0;
            incomeInterest = 0;
            incomeQuests = 0;
            incomeStorylets = 0;
            incomeSitDowns = 0;
            incomeCollected = 0;
            incomeOther = 0;
            spendWages = 0;
            spendSupplies = 0;
            spendFines = 0;
            spendLaunderFee = 0;
            spendOther = 0;
            dirtyToClean = 0;
            heatBeforeRollover = -1;
            heatBeforeRolloverCityId = "";

            PlayerProgress p = state != null ? state.player : null;
            cleanStart = p != null ? p.cleanCash : 0;
            dirtyStart = p != null ? p.dirtyCash : 0;
            bankStart = p != null ? p.bankBalance : 0;
            cashStart = cleanStart + dirtyStart + bankStart;
            respectStart = p != null ? p.respect : 0;
            xpStart = p != null ? p.xp : 0;
            levelStart = p != null && p.level > 0 ? p.level : 1;
        }

        /// <summary>Records one sale (merges into the product's line). revenue = cash actually paid (dirty + clean).</summary>
        public void RecordSale(string productId, string productName, MoneyScheme scheme, int units, int revenue, int cleanRevenue = 0)
        {
            if (units <= 0 && revenue <= 0) return;
            string id = productId ?? "";
            if (units < 0) units = 0;
            if (revenue < 0) revenue = 0;
            if (cleanRevenue < 0) cleanRevenue = 0;
            if (cleanRevenue > revenue) cleanRevenue = revenue;
            LedgerSaleLine line = null;
            for (int i = 0; i < sales.Count; i++)
            {
                if (sales[i] != null && sales[i].productId == id) { line = sales[i]; break; }
            }
            if (line == null)
            {
                line = new LedgerSaleLine();
                line.productId = id;
                line.scheme = scheme;
                sales.Add(line);
            }
            line.productName = string.IsNullOrEmpty(productName) ? id : productName;
            line.scheme = scheme;
            line.units += units;
            line.revenue += revenue;
            salesUnits += units;
            salesDirty += revenue - cleanRevenue;
            salesClean += cleanRevenue;
        }

        public void RecordInterest(int amount) { if (amount > 0) incomeInterest += amount; }
        public void RecordCollected(int amount) { if (amount > 0) incomeCollected += amount; }
        public void RecordWages(int amount) { if (amount > 0) spendWages += amount; }
        public void RecordSupplies(int amount) { if (amount > 0) spendSupplies += amount; }
        public void RecordFine(int amount) { if (amount > 0) spendFines += amount; }
        public void RecordLaunderFee(int amount) { if (amount > 0) spendLaunderFee += amount; }
        public void RecordLaunder(int amount) { if (amount > 0) dirtyToClean += amount; }

        /// <summary>Quest reward cash (clean and dirty deltas); a negative total books to spendOther.</summary>
        public void RecordQuest(int cleanDelta, int dirtyDelta)
        {
            int total = cleanDelta + dirtyDelta;
            if (total > 0) incomeQuests += total;
            else if (total < 0) spendOther += -total;
        }

        /// <summary>Storylet cash movement (clean and dirty deltas).</summary>
        public void RecordStorylet(int cleanDelta, int dirtyDelta)
        {
            int total = cleanDelta + dirtyDelta;
            if (total > 0) incomeStorylets += total;
            else if (total < 0) spendOther += -total;
        }

        /// <summary>Sit-down cash movement (a tribute win pays dirty cash to the player).</summary>
        public void RecordSitDown(int cleanDelta, int dirtyDelta)
        {
            int total = cleanDelta + dirtyDelta;
            if (total > 0) incomeSitDowns += total;
            else if (total < 0) spendOther += -total;
        }

        /// <summary>Crisis resolution cash movement.</summary>
        public void RecordCrisis(int cleanDelta, int dirtyDelta)
        {
            int total = cleanDelta + dirtyDelta;
            if (total > 0) incomeOther += total;
            else if (total < 0) spendOther += -total;
        }

        /// <summary>
        /// Books the unexplained difference between the ledger's recorded net and the actual
        /// change in (clean + dirty + bank) since cashStart to incomeOther (positive) or
        /// spendOther (negative). Idempotent for the same totalCashNow.
        /// </summary>
        public void Reconcile(int totalCashNow)
        {
            int expected = NetChange;
            int observed = totalCashNow - cashStart;
            int diff = observed - expected;
            if (diff > 0) incomeOther += diff;
            else if (diff < 0) spendOther += -diff;
        }

        /// <summary>Deep copy of this ledger.</summary>
        public DailyLedger Copy()
        {
            DailyLedger c = new DailyLedger();
            c.dayIndex = dayIndex;
            c.tickStart = tickStart;
            c.cashStart = cashStart;
            c.cleanStart = cleanStart;
            c.dirtyStart = dirtyStart;
            c.bankStart = bankStart;
            c.respectStart = respectStart;
            c.xpStart = xpStart;
            c.levelStart = levelStart;
            c.heatBeforeRollover = heatBeforeRollover;
            c.heatBeforeRolloverCityId = heatBeforeRolloverCityId ?? "";
            for (int i = 0; i < sales.Count; i++)
            {
                LedgerSaleLine s = sales[i];
                if (s == null) continue;
                LedgerSaleLine copy = new LedgerSaleLine();
                copy.productId = s.productId;
                copy.productName = s.productName;
                copy.scheme = s.scheme;
                copy.units = s.units;
                copy.revenue = s.revenue;
                c.sales.Add(copy);
            }
            c.salesUnits = salesUnits;
            c.salesClean = salesClean;
            c.salesDirty = salesDirty;
            c.incomeInterest = incomeInterest;
            c.incomeQuests = incomeQuests;
            c.incomeStorylets = incomeStorylets;
            c.incomeSitDowns = incomeSitDowns;
            c.incomeCollected = incomeCollected;
            c.incomeOther = incomeOther;
            c.spendWages = spendWages;
            c.spendSupplies = spendSupplies;
            c.spendFines = spendFines;
            c.spendLaunderFee = spendLaunderFee;
            c.spendOther = spendOther;
            c.dirtyToClean = dirtyToClean;
            return c;
        }

        /// <summary>
        /// Merges two consecutive ledger windows (earlier, then later) into a new ledger whose
        /// window starts at the earlier one's snapshot. Sales lines are merged per productId.
        /// </summary>
        public static DailyLedger Merge(DailyLedger earlier, DailyLedger later)
        {
            if (earlier == null) return later != null ? later.Copy() : new DailyLedger();
            DailyLedger m = earlier.Copy();
            if (later == null) return m;
            for (int i = 0; i < later.sales.Count; i++)
            {
                LedgerSaleLine s = later.sales[i];
                if (s == null) continue;
                LedgerSaleLine existing = null;
                for (int k = 0; k < m.sales.Count; k++)
                {
                    if (m.sales[k] != null && m.sales[k].productId == s.productId) { existing = m.sales[k]; break; }
                }
                if (existing != null)
                {
                    existing.units += s.units;
                    existing.revenue += s.revenue;
                    if (string.IsNullOrEmpty(existing.productName)) existing.productName = s.productName;
                }
                else
                {
                    LedgerSaleLine copy = new LedgerSaleLine();
                    copy.productId = s.productId;
                    copy.productName = s.productName;
                    copy.scheme = s.scheme;
                    copy.units = s.units;
                    copy.revenue = s.revenue;
                    m.sales.Add(copy);
                }
            }
            m.salesClean += later.salesClean;
            m.salesDirty += later.salesDirty;
            m.salesUnits += later.salesUnits;
            m.incomeInterest += later.incomeInterest;
            m.incomeQuests += later.incomeQuests;
            m.incomeStorylets += later.incomeStorylets;
            m.incomeSitDowns += later.incomeSitDowns;
            m.incomeCollected += later.incomeCollected;
            m.incomeOther += later.incomeOther;
            m.spendWages += later.spendWages;
            m.spendSupplies += later.spendSupplies;
            m.spendFines += later.spendFines;
            m.spendLaunderFee += later.spendLaunderFee;
            m.spendOther += later.spendOther;
            m.dirtyToClean += later.dirtyToClean;
            if (m.heatBeforeRollover < 0 && later.heatBeforeRollover >= 0)
            {
                m.heatBeforeRollover = later.heatBeforeRollover;
                m.heatBeforeRolloverCityId = later.heatBeforeRolloverCityId ?? "";
            }
            return m;
        }
    }
}
