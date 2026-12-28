using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    [TestFixture]
    public class CustomerRulesTests
    {
        private BalanceConfig _cfg;

        [SetUp]
        public void SetUp()
        {
            _cfg = Slice.NewConfig();
        }

        [Test]
        public void DayBudget_IsWithin20To90()
        {
            bool sawMin = false;
            bool sawMax = false;
            for (int hour = 7; hour <= 18; hour++) // day hours 07:00..18:00
            {
                for (int i = 0; i < 200; i++)
                {
                    long tick = 24L * i + hour; // Day (i+1), hour is always day
                    Assert.IsTrue(GameClock.IsDay(tick, _cfg));
                    int budget = CustomerRules.RollBudget("customer_city", tick, _cfg);
                    Assert.IsTrue(budget >= 20 && budget <= 90, "day budget out of range: " + budget);
                    if (budget == 20) sawMin = true;
                    if (budget == 90) sawMax = true;
                }
            }
            Assert.IsTrue(sawMin && sawMax, "expected the roll to reach both ends of [20, 90]");
        }

        [Test]
        public void NightBudget_IsBudgetTimes1Point3_AwayFromZero()
        {
            for (int i = 0; i < 500; i++)
            {
                long nightTick = 20 + 24L * i; // 20:00, night
                int night = CustomerRules.RollBudget("customer_city", nightTick, _cfg);
                Assert.IsTrue(night >= 26 && night <= 117, "night budget out of range: " + night); // 20*1.3=26 .. 90*1.3=117

                // Recompute the base roll with the same (city#salt, tick, RngSalts.CustomerBudget) stream
                // to check the 1.3 multiplier (salt 0 = first customer of the tick).
                DeterministicRng rng = DeterministicRng.Create("customer_city#0", nightTick, RngSalts.CustomerBudget);
                int baseBudget = rng.NextRange(_cfg.customerBudgetMin, _cfg.customerBudgetMax);
                int expected = (int)System.Math.Round(baseBudget * 1.3, System.MidpointRounding.AwayFromZero);
                Assert.AreEqual(expected, night);
            }
        }

        [Test]
        public void Salt_GivesDifferentBudgetsAmongCustomersOfTheSameTick()
        {
            long tick = 12; // Day 1, 12:00 (day)
            List<int> budgets = new List<int>();
            HashSet<int> distinct = new HashSet<int>();
            for (int salt = 0; salt < 40; salt++)
            {
                int budget = CustomerRules.RollBudget("customer_city", tick, _cfg, salt);
                Assert.IsTrue(budget >= 20 && budget <= 90, "day budget out of range: " + budget);
                budgets.Add(budget);
                distinct.Add(budget);
                Assert.AreEqual(budget, CustomerRules.RollBudget("customer_city", tick, _cfg, salt)); // repeatable
            }
            Assert.IsTrue(distinct.Count >= 10, "expected budget variety across salts, got " + distinct.Count + " distinct values in 40 customers");
            Assert.AreEqual(budgets[0], CustomerRules.RollBudget("customer_city", tick, _cfg)); // 3-arg call == salt 0
        }

        [Test]
        public void Salt_StaysInRangeAtNight_AndVariesBySaltAndCity()
        {
            long nightTick = 20;
            HashSet<int> nightDistinct = new HashSet<int>();
            for (int salt = 0; salt < 40; salt++)
            {
                int night = CustomerRules.RollBudget("customer_city", nightTick, _cfg, salt);
                Assert.IsTrue(night >= 26 && night <= 117, "night budget out of range: " + night);
                nightDistinct.Add(night);
            }
            Assert.IsTrue(nightDistinct.Count >= 10, "expected night budget variety across salts, got " + nightDistinct.Count);

            bool saltChangesAcrossTicks = false;
            for (int salt = 1; salt < 10; salt++)
            {
                if (CustomerRules.RollBudget("customer_city", 12, _cfg, salt) != CustomerRules.RollBudget("customer_city", 12, _cfg, salt - 1)) saltChangesAcrossTicks = true;
            }
            Assert.IsTrue(saltChangesAcrossTicks);
        }

        [Test]
        public void DayBudget_MostlyAffordsA23DollarBottle()
        {
            // A standard-quality bottle with hot_sauce sells for $23 by day; most day customers
            // (budget 20..90) can afford that, some cannot (that is the "walks off" case).
            int affordableDay = 0;
            for (int i = 0; i < 200; i++)
            {
                if (CustomerRules.RollBudget("customer_city", 100 + i, _cfg) >= 23) affordableDay++;
            }
            Assert.IsTrue(affordableDay > 100, "expected most day customers to afford a $23 bottle, got " + affordableDay + "/200");
            Assert.IsTrue(affordableDay < 200, "expected some day customers to be unable to afford $23, got " + affordableDay + "/200");
        }

        [Test]
        public void Roll_IsDeterministic_AndVariesByCityAndTick()
        {
            int a = CustomerRules.RollBudget("city_a", 100, _cfg);
            int b = CustomerRules.RollBudget("city_a", 100, _cfg);
            Assert.AreEqual(a, b);

            bool variesByTick = false;
            bool variesByCity = false;
            for (int i = 1; i <= 40; i++)
            {
                if (CustomerRules.RollBudget("city_a", 100 + i, _cfg) != a) variesByTick = true;
                if (CustomerRules.RollBudget("city_b", 100, _cfg) != a) variesByCity = true;
            }
            Assert.IsTrue(variesByTick);
            Assert.IsTrue(variesByCity);
        }

        [Test]
        public void InvertedRange_UsesMinAsBudget()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.customerBudgetMin = 77;
            cfg.customerBudgetMax = 10; // misconfigured max < min -> clamped to min
            Assert.AreEqual(77, CustomerRules.RollBudget("city_a", 12, cfg));
        }

        [Test]
        public void NullConfig_Throws()
        {
            Assert.Throws<System.ArgumentNullException>(delegate { CustomerRules.RollBudget("city_a", 12, null); });
        }
    }
}
