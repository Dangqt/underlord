using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    [TestFixture]
    public class GameClockTests
    {
        private BalanceConfig _cfg;

        [SetUp]
        public void SetUp()
        {
            _cfg = Slice.NewConfig();
        }

        [Test]
        public void TickIndexing_TickZeroIsDay1Midnight()
        {
            Assert.AreEqual(1, GameClock.DayOf(0, _cfg));
            Assert.AreEqual(0, GameClock.HourOf(0, _cfg));
            Assert.AreEqual(1, GameClock.DayOf(7, _cfg));
            Assert.AreEqual(7, GameClock.HourOf(7, _cfg));
            Assert.AreEqual(1, GameClock.DayOf(23, _cfg));
            Assert.AreEqual(23, GameClock.HourOf(23, _cfg));
            Assert.AreEqual(2, GameClock.DayOf(24, _cfg));
            Assert.AreEqual(0, GameClock.HourOf(24, _cfg));
            Assert.AreEqual(7, GameClock.DayOf(166, _cfg));
            Assert.AreEqual(22, GameClock.HourOf(166, _cfg));
        }

        [Test]
        public void DayNight_Hours7To19AreDay()
        {
            // Day 1 hours 07:00..18:59 are day, 19:00..06:59 are night.
            for (int h = 0; h < 24; h++)
            {
                long tick = h; // Day 1, hour h
                bool expectedDay = h >= 7 && h < 19;
                Assert.AreEqual(expectedDay, GameClock.IsDay(tick, _cfg), "hour " + h + " day flag");
                Assert.AreEqual(!expectedDay, GameClock.IsNight(tick, _cfg), "hour " + h + " night flag");
            }
            Assert.IsTrue(GameClock.IsDay(7, _cfg));
            Assert.IsTrue(GameClock.IsDay(18, _cfg));
            Assert.IsFalse(GameClock.IsDay(19, _cfg));
            Assert.IsTrue(GameClock.IsNight(19, _cfg));
            Assert.IsTrue(GameClock.IsNight(6, _cfg));
            Assert.IsFalse(GameClock.IsNight(7, _cfg));
            Assert.IsTrue(GameClock.IsNight(24 + 3, _cfg)); // Day 2, 03:00
            Assert.IsTrue(GameClock.IsDay(24 + 7, _cfg));
        }

        [Test]
        public void TributeDueTick_IsDay7At22()
        {
            // Convention: tick 0 = Day 1 00:00, 1 tick = 1 hour -> Day 7 22:00 = 6*24 + 22 = 166.
            Assert.AreEqual(166L, GameClock.TributeDueTick(_cfg));
            Assert.AreEqual(7, GameClock.DayOf(166, _cfg));
            Assert.AreEqual(22, GameClock.HourOf(166, _cfg));
            Assert.IsTrue(GameClock.IsTributeDueTick(166, _cfg));
            Assert.IsFalse(GameClock.IsTributeDueTick(165, _cfg));
            Assert.IsFalse(GameClock.IsTributeDueTick(167, _cfg));
            // Weekly: next due tick is 166 + 7*24 = 334 (Day 14 22:00)
            Assert.AreEqual(334L, GameClock.TributeDueTick(1, _cfg));
            Assert.IsTrue(GameClock.IsTributeDueTick(334, _cfg));
            Assert.IsFalse(GameClock.IsTributeDueTick(24 * 7 + 22 + 1, _cfg));
        }

        [Test]
        public void DayRolloverTick_IsMidnight()
        {
            Assert.IsFalse(GameClock.IsDayRolloverTick(0, _cfg));
            Assert.IsFalse(GameClock.IsDayRolloverTick(7, _cfg));
            Assert.IsFalse(GameClock.IsDayRolloverTick(23, _cfg));
            Assert.IsTrue(GameClock.IsDayRolloverTick(24, _cfg));
            Assert.IsTrue(GameClock.IsDayRolloverTick(48, _cfg));
            Assert.AreEqual(2, GameClock.DayOf(24, _cfg));
        }

        [Test]
        public void StartTick_IsDay1At07()
        {
            Assert.AreEqual(7L, GameClock.StartTick(_cfg));
        }

        [Test]
        public void SleepTarget_IsNext07()
        {
            // Before 07:00 -> same day 07:00
            Assert.AreEqual(7L, GameClock.SleepTargetTick(0, _cfg));
            Assert.AreEqual(7L, GameClock.SleepTargetTick(6, _cfg));
            // At 07:00 -> tomorrow 07:00
            Assert.AreEqual(31L, GameClock.SleepTargetTick(7, _cfg));
            // Daytime -> tomorrow 07:00
            Assert.AreEqual(31L, GameClock.SleepTargetTick(12, _cfg));
            Assert.AreEqual(31L, GameClock.SleepTargetTick(30, _cfg));
            // Late night (after midnight) -> same day 07:00
            Assert.AreEqual(31L, GameClock.SleepTargetTick(25, _cfg));
            Assert.AreEqual(55L, GameClock.SleepTargetTick(31, _cfg));
        }

        [Test]
        public void OfflineElapsedTicks_ThreeDays_CapsAt72()
        {
            long last = 1000000L;
            Assert.AreEqual(72, GameClock.OfflineElapsedTicks(last, last + 3L * 24 * 3600, _cfg));
            Assert.AreEqual(72, GameClock.OfflineElapsedTicks(last, last + 10L * 24 * 3600, _cfg));
        }

        [Test]
        public void OfflineElapsedTicks_NormalAndPartial()
        {
            long last = 1000000L;
            Assert.AreEqual(0, GameClock.OfflineElapsedTicks(last, last, _cfg));
            Assert.AreEqual(0, GameClock.OfflineElapsedTicks(last, last + 9, _cfg));   // 9 s < 10 s per tick
            Assert.AreEqual(1, GameClock.OfflineElapsedTicks(last, last + 10, _cfg));
            Assert.AreEqual(1, GameClock.OfflineElapsedTicks(last, last + 19, _cfg));  // partial tick discarded
            Assert.AreEqual(2, GameClock.OfflineElapsedTicks(last, last + 25, _cfg));
            Assert.AreEqual(30, GameClock.OfflineElapsedTicks(last, last + 300, _cfg));
            Assert.AreEqual(72, GameClock.OfflineElapsedTicks(last, last + 720, _cfg)); // cap exact
            Assert.AreEqual(72, GameClock.OfflineElapsedTicks(last, last + 721, _cfg));
        }

        [Test]
        public void OfflineElapsedTicks_FutureOrUnset_ClampsToZero()
        {
            long last = 2000000L;
            Assert.AreEqual(0, GameClock.OfflineElapsedTicks(last, last - 3600, _cfg)); // clock went backwards
            Assert.AreEqual(0, GameClock.OfflineElapsedTicks(last, 0, _cfg));            // now before last
            Assert.AreEqual(0, GameClock.OfflineElapsedTicks(0, last, _cfg));            // unset baseline
            Assert.AreEqual(0, GameClock.OfflineElapsedTicks(-5, last, _cfg));           // invalid baseline
        }

        [Test]
        public void SecondsPerTickReal_UsesConfig_AndClampsToAtLeastOneSecond()
        {
            Assert.AreEqual(10f, GameClock.SecondsPerTickReal(_cfg));
            BalanceConfig fast = Slice.NewConfig();
            fast.secondsPerTickReal = 3;
            Assert.AreEqual(3f, GameClock.SecondsPerTickReal(fast));
            fast.secondsPerTickReal = 0;
            Assert.AreEqual(1f, GameClock.SecondsPerTickReal(fast));
            fast.secondsPerTickReal = -7;
            Assert.AreEqual(1f, GameClock.SecondsPerTickReal(fast));
            Assert.Throws<System.ArgumentNullException>(delegate { GameClock.SecondsPerTickReal(null); });
        }

        [Test]
        public void OfflineElapsedTicks_WithClampedOneSecondTicks()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.secondsPerTickReal = 0; // clamped to 1 s per tick
            cfg.offlineCatchUpCapTicks = 10;
            Assert.AreEqual(4, GameClock.OfflineElapsedTicks(1000, 1004, cfg));
            Assert.AreEqual(10, GameClock.OfflineElapsedTicks(1000, 100000, cfg));
        }

        [Test]
        public void OfflineCap_IsConfigurable()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.offlineCatchUpCapTicks = 5;
            Assert.AreEqual(5, GameClock.OfflineElapsedTicks(1000, 1000 + 600, cfg));
            Assert.AreEqual(3, GameClock.OfflineElapsedTicks(1000, 1000 + 35, cfg));
        }
    }
}
