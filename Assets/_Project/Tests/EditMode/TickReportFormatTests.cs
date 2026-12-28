using System.Collections.Generic;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Pure text tests for TickReportFormat (WorldTicker's "Day N — what happened" cycle report).
    /// TickReportFormat lives in the UL.Gameplay assembly (Scripts/Gameplay/Economy/) with the
    /// Underlord.UI namespace, so this EditMode assembly (references UL.Core + UL.Gameplay) can
    /// test it directly; it has no UnityEngine or Underlord.Core dependencies.
    /// </summary>
    [TestFixture]
    public class TickReportFormatTests
    {
        [Test]
        public void Title_DayNumber()
        {
            Assert.AreEqual("Day 3 \u2014 what happened", TickReportFormat.Title(3));
            Assert.AreEqual("Day 1 \u2014 what happened", TickReportFormat.Title(1));
        }

        [Test]
        public void SignedMoney_PositiveNegativeZero()
        {
            Assert.AreEqual("+$48", TickReportFormat.SignedMoney(48));
            Assert.AreEqual("-$12", TickReportFormat.SignedMoney(-12));
            Assert.AreEqual("+$0", TickReportFormat.SignedMoney(0));
            Assert.AreEqual("-$1200", TickReportFormat.SignedMoney(-1200));
        }

        [Test]
        public void MoneyLine_BothPartsSigned()
        {
            Assert.AreEqual("+$48 clean \u00b7 +$12 dirty", TickReportFormat.MoneyLine(48, 12));
            Assert.AreEqual("-$30 clean \u00b7 +$0 dirty", TickReportFormat.MoneyLine(-30, 0));
        }

        [Test]
        public void UnitsLine_SingularAndPlural()
        {
            Assert.AreEqual("+4 units produced", TickReportFormat.UnitsLine(4));
            Assert.AreEqual("+1 unit produced", TickReportFormat.UnitsLine(1));
            Assert.AreEqual("-2 units produced", TickReportFormat.UnitsLine(-2));
            Assert.AreEqual("-1 unit produced", TickReportFormat.UnitsLine(-1));
            Assert.AreEqual("No units produced", TickReportFormat.UnitsLine(0));
        }

        [Test]
        public void HoursLine_TicksToHours()
        {
            Assert.AreEqual("24 hours passed", TickReportFormat.HoursLine(24));
            Assert.AreEqual("1 hour passed", TickReportFormat.HoursLine(1));
            Assert.AreEqual("", TickReportFormat.HoursLine(0));
        }

        [Test]
        public void QuietCycle_TitleAndQuietLine()
        {
            Assert.IsTrue(TickReportFormat.IsQuiet(0, 0, 0, 0));
            Assert.IsFalse(TickReportFormat.IsQuiet(1, 0, 0, 0));
            List<string> lines = TickReportFormat.Build(5, 0, 0, 0, null);
            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual("Day 5 \u2014 what happened", lines[0]);
            Assert.AreEqual("A quiet day \u2014 nothing moved.", lines[1]);
            Assert.AreEqual(TickReportFormat.QuietLine, lines[1]);
        }

        [Test]
        public void QuietCycle_BlankEventLinesAreIgnored()
        {
            List<string> lines = TickReportFormat.Build(2, 0, 0, 0, new List<string> { "", "   ", null });
            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual(TickReportFormat.QuietLine, lines[1]);
        }

        [Test]
        public void BusyCycle_MoneyUnitsAndEvents()
        {
            List<string> events = new List<string> { "[Day 3 \u00b7 00:00] Darlene left 4 bottles in the crate.", "[Day 3 \u00b7 06:00] Rival crews moved on the east side." };
            List<string> lines = TickReportFormat.Build(3, 48, 12, 4, events);
            Assert.AreEqual(5, lines.Count);
            Assert.AreEqual("Day 3 \u2014 what happened", lines[0]);
            Assert.AreEqual("+$48 clean \u00b7 +$12 dirty", lines[1]);
            Assert.AreEqual("+4 units produced", lines[2]);
            Assert.AreEqual(events[0], lines[3]);
            Assert.AreEqual(events[1], lines[4]);
        }

        [Test]
        public void BusyCycle_ZeroMoneyOrUnitsLinesAreSkipped()
        {
            List<string> lines = TickReportFormat.Build(4, 0, 0, 2, new List<string> { "[Day 4 \u00b7 00:00] Something moved." });
            Assert.AreEqual(3, lines.Count);
            Assert.AreEqual("+2 units produced", lines[1]);
            Assert.AreEqual("[Day 4 \u00b7 00:00] Something moved.", lines[2]);

            List<string> moneyOnly = TickReportFormat.Build(4, 10, 0, 0, null);
            Assert.AreEqual(2, moneyOnly.Count);
            Assert.AreEqual("+$10 clean \u00b7 +$0 dirty", moneyOnly[1]);
        }

        [Test]
        public void Overflow_CapsEventLinesAndCountsTheRest()
        {
            List<string> events = new List<string>();
            for (int i = 0; i < 11; i++) events.Add("event " + i);
            List<string> lines = TickReportFormat.Build(7, 0, 0, 0, events, 3);
            Assert.AreEqual(5, lines.Count);
            Assert.AreEqual("Day 7 \u2014 what happened", lines[0]);
            Assert.AreEqual("event 0", lines[1]);
            Assert.AreEqual("event 1", lines[2]);
            Assert.AreEqual("event 2", lines[3]);
            Assert.AreEqual("+8 more in the phone feed", lines[4]);
            Assert.AreEqual("", TickReportFormat.OverflowLine(4, 4));
            Assert.AreEqual("+1 more in the phone feed", TickReportFormat.OverflowLine(5, 4));
        }

        [Test]
        public void ZeroMaxEventLines_StillReportsOverflow()
        {
            List<string> lines = TickReportFormat.Build(2, -5, 0, 0, new List<string> { "a", "b" }, 0);
            Assert.AreEqual(3, lines.Count);
            Assert.AreEqual("-$5 clean \u00b7 +$0 dirty", lines[1]);
            Assert.AreEqual("+2 more in the phone feed", lines[2]);
        }
    }
}
