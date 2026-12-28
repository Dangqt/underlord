#if UNITY_EDITOR
// UNITY_EDITOR guard (same as TributePromptFormatTests / CharacterSelectFormatTests): the Phase 4
// pure formatters live in Scripts/Gameplay/Economy (namespace Underlord.UI, assembly UL.Gameplay,
// BCL + Core only) so this EditMode assembly (UL.Core + UL.Gameplay) can test them directly.
// Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay assembly, so
// this file is compiled out there; Unity's EditMode assembly defines UNITY_EDITOR.
using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure copy / rules tests for the Phase 4 UI formatters: LoadingScreenFormat, BootSplashFormat, DevProbeFormat.</summary>
    [TestFixture]
    public class LoadingScreenFormatTests
    {
        private static bool Contains(string[] lines, string needle)
        {
            for (int i = 0; i < lines.Length; i++) if (lines[i] != null && lines[i].IndexOf(needle, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        // ------------------------------------------------------------------ LoadingScreenFormat

        [Test]
        public void Title_PerCity_EmptyAndClamped()
        {
            Assert.AreEqual("LOADING ASHFORD", LoadingScreenFormat.Title("Ashford"));
            Assert.AreEqual("LOADING MILLPORT", LoadingScreenFormat.Title("  millport "));
            Assert.AreEqual("LOADING", LoadingScreenFormat.Title(""));
            Assert.AreEqual("LOADING", LoadingScreenFormat.Title(null));
            Assert.AreEqual("LOADING", LoadingScreenFormat.Title("   "));
            string longCity = LoadingScreenFormat.Title("A very long city name that keeps going and going and going forever");
            Assert.LessOrEqual(longCity.Length, LoadingScreenFormat.MaxLineLength);
            Assert.IsTrue(longCity.StartsWith("LOADING "));
            Assert.AreEqual("The corridor is still for sale.", LoadingScreenFormat.Sub);
            Assert.LessOrEqual(LoadingScreenFormat.Hint.Length, 64);
        }

        [Test]
        public void ProgressText_Clamps_AndFormats40Percent()
        {
            Assert.AreEqual("Loading… 0%", LoadingScreenFormat.ProgressText(0f));
            Assert.AreEqual("Loading… 40%", LoadingScreenFormat.ProgressText(0.4f));
            Assert.AreEqual("Loading… 100%", LoadingScreenFormat.ProgressText(1f));
            Assert.AreEqual("Loading… 100%", LoadingScreenFormat.ProgressText(5f));
            Assert.AreEqual("Loading… 0%", LoadingScreenFormat.ProgressText(-2f));
            Assert.AreEqual("Loading… 0%", LoadingScreenFormat.ProgressText(float.NaN));
            Assert.AreEqual(40, LoadingScreenFormat.Percentage(0.4f));
            Assert.AreEqual("Loading… 33%", LoadingScreenFormat.ProgressText(1f / 3f));
            Assert.AreEqual("Loading… 67%", LoadingScreenFormat.ProgressText(2f / 3f));
        }

        [Test]
        public void MapAsyncProgress_ClampsToUnitRange()
        {
            Assert.AreEqual(0f, LoadingScreenFormat.MapAsyncProgress(float.NaN), 1e-6f);
            Assert.AreEqual(0f, LoadingScreenFormat.MapAsyncProgress(-0.5f), 1e-6f);
            Assert.AreEqual(0.4f, LoadingScreenFormat.MapAsyncProgress(0.4f), 1e-6f);
            Assert.AreEqual(0.9f, LoadingScreenFormat.MapAsyncProgress(0.9f), 1e-6f);
            Assert.AreEqual(1f, LoadingScreenFormat.MapAsyncProgress(1f), 1e-6f);
            Assert.AreEqual(1f, LoadingScreenFormat.MapAsyncProgress(3f), 1e-6f);
        }

        [Test]
        public void Tips_Count_Length_NonEmpty_Unique_DefaultConfig()
        {
            string[] tips = LoadingScreenFormat.Tips(new BalanceConfig());
            Assert.GreaterOrEqual(tips.Length, LoadingScreenFormat.MinTipCount);
            Assert.AreEqual(15, tips.Length, "default tip table has 15 lines");
            HashSet<string> seen = new HashSet<string>();
            foreach (string tip in tips)
            {
                Assert.IsFalse(string.IsNullOrEmpty(tip));
                Assert.LessOrEqual(tip.Length, LoadingScreenFormat.MaxLineLength, tip);
                Assert.IsTrue(seen.Add(tip), "duplicate tip: " + tip);
            }
            string[] nullCfg = LoadingScreenFormat.Tips(null);
            Assert.AreEqual(tips.Length, nullCfg.Length, "null cfg falls back to the defaults");
        }

        [Test]
        public void Tips_ScheduleFacts_AreTrueToTheConfig()
        {
            BalanceConfig cfg = new BalanceConfig();
            Assert.AreEqual(8, cfg.shopsOpenHour);
            Assert.AreEqual(18, cfg.shopsCloseHour);
            Assert.AreEqual(18, cfg.warehouseOpenHour);
            Assert.AreEqual(21, cfg.curfewHour);
            Assert.AreEqual(4, cfg.clockLockHour);
            Assert.AreEqual(7, cfg.sleepWakeHour);
            string[] tips = LoadingScreenFormat.Tips(cfg);
            Assert.IsTrue(Contains(tips, "Shops open 08:00 to 18:00. The street closes at 21:00."), "shops 08-18, curfew 21:00");
            Assert.IsTrue(Contains(tips, "Curfew 21:00–04:00"), "curfew 21:00-04:00");
            Assert.IsTrue(Contains(tips, "The clock locks at 04:00. Sleep in a bed to wake at 07:00."), "lock 04:00 + wake 07:00");
            Assert.IsTrue(Contains(tips, "The warehouse is open 18:00 to 21:00, during Dusk."), "warehouse 18-21");
        }

        [Test]
        public void Tips_BankFacts_HalfPercentPerDay_Cap250_Min100()
        {
            BalanceConfig cfg = new BalanceConfig();
            Assert.AreEqual(5, cfg.bankInterestPerMille);
            Assert.AreEqual(100, cfg.bankInterestMinBalance);
            Assert.AreEqual(250, cfg.bankInterestCapPerDay);
            string[] tips = LoadingScreenFormat.Tips(cfg);
            Assert.IsTrue(Contains(tips, "The bank pays 0.5% a day on deposits, capped at $250 a day."), "bank 0.5% capped $250");
            Assert.IsTrue(Contains(tips, "No bank interest under $100"), "interest minimum $100");
            Assert.IsTrue(Contains(tips, "Dirty cash never touches the bank."), "laundering");
        }

        [Test]
        public void Tips_Tribute_Stall_Strike_Packaging_Convoy_Facts()
        {
            BalanceConfig cfg = new BalanceConfig();
            string[] tips = LoadingScreenFormat.Tips(cfg);
            Assert.IsTrue(Contains(tips, "The weekly tribute is $1,000 clean, due Day 7 at 22:00."), "tribute $1,000 Day 7 22:00");
            Assert.IsTrue(Contains(tips, "Stall the tribute once a week: Respect −5, home Heat +10, +24 h."), "stall terms");
            Assert.IsTrue(Contains(tips, "Defaulting costs Heat +25 and a strike. Two strikes end it."), "default strike terms");
            Assert.IsTrue(Contains(tips, "Jars need a city lab (level 1+). Bricks need the block press."), "jar lab / brick press");
            Assert.IsTrue(Contains(tips, "Convoys haul crates between cities"), "convoys + weigh stations");
            Assert.IsTrue(Contains(tips, "A city hop costs about 2 hours"), "travel ticks");
            Assert.IsTrue(Contains(tips, "Your bed is the save point"), "bed autosave");
            Assert.IsTrue(Contains(tips, "Pack 5 loose into a jar, 20 into a brick"), "packing ratios");
        }

        [Test]
        public void Tips_CustomConfig_FollowsTunables_AndStaysWithin64()
        {
            BalanceConfig c = new BalanceConfig();
            c.shopsOpenHour = 9;
            c.shopsCloseHour = 17;
            c.curfewHour = 22;
            c.clockLockHour = 3;
            c.sleepWakeHour = 6;
            c.warehouseOpenHour = 19;
            c.bankInterestPerMille = 10;
            c.bankInterestCapPerDay = 500;
            c.bankInterestMinBalance = 50;
            c.baseTribute = 1500;
            c.tributeDueDay = 6;
            c.tributeDueHour = 20;
            c.tributeStallRespectPenalty = 7;
            c.tributeStallHeatPenalty = 12;
            c.tributeStallGraceTicks = 36;
            c.strikeHeat = 30;
            c.packJarMinLabLevel = 2;
            c.travelTicks = 4;
            c.strikesBeforeLoss = 3;
            string[] custom = LoadingScreenFormat.Tips(c);
            Assert.IsTrue(Contains(custom, "Shops open 09:00 to 17:00. The street closes at 22:00."));
            Assert.IsTrue(Contains(custom, "Curfew 22:00–03:00"));
            Assert.IsTrue(Contains(custom, "The clock locks at 03:00. Sleep in a bed to wake at 06:00."));
            Assert.IsTrue(Contains(custom, "The warehouse is open 19:00 to 22:00, during Dusk."));
            Assert.IsTrue(Contains(custom, "The bank pays 1% a day on deposits, capped at $500 a day."));
            Assert.IsTrue(Contains(custom, "No bank interest under $50"));
            Assert.IsTrue(Contains(custom, "The weekly tribute is $1,500 clean, due Day 6 at 20:00."));
            Assert.IsTrue(Contains(custom, "Respect −7, home Heat +12, +36 h."));
            Assert.IsTrue(Contains(custom, "Heat +30 and a strike. Three strikes end it."));
            Assert.IsTrue(Contains(custom, "Jars need a city lab (level 2+)"));
            Assert.IsTrue(Contains(custom, "A city hop costs about 4 hours"));
            foreach (string tip in custom) Assert.LessOrEqual(tip.Length, 64, tip);

            BalanceConfig x = new BalanceConfig();
            x.baseTribute = 123456789;
            x.bankInterestCapPerDay = 987654321;
            x.tributeStallRespectPenalty = 9999;
            x.tributeStallHeatPenalty = 9999;
            x.tributeStallGraceTicks = 9999;
            x.strikesBeforeLoss = 42;
            foreach (string tip in LoadingScreenFormat.Tips(x))
            {
                Assert.IsFalse(string.IsNullOrEmpty(tip));
                Assert.LessOrEqual(tip.Length, 64, tip);
            }
        }

        [Test]
        public void TipIndex_Deterministic_Rotation_InRange()
        {
            Assert.AreEqual(LoadingScreenFormat.StartTipIndex("Ashford", 15, 142), LoadingScreenFormat.StartTipIndex("Ashford", 15, 142));
            for (int tick = 0; tick < 30; tick++)
            {
                int idx = LoadingScreenFormat.StartTipIndex("Millport", 15, tick);
                Assert.GreaterOrEqual(idx, 0);
                Assert.Less(idx, 15);
                int idxNeg = LoadingScreenFormat.StartTipIndex("Millport", 15, -tick);
                Assert.GreaterOrEqual(idxNeg, 0);
                Assert.Less(idxNeg, 15);
            }
            Assert.AreEqual(0, LoadingScreenFormat.StartTipIndex("x", 0, 5));
            Assert.AreEqual(1, LoadingScreenFormat.NextTipIndex(0, 15));
            Assert.AreEqual(0, LoadingScreenFormat.NextTipIndex(14, 15));
            Assert.AreEqual(0, LoadingScreenFormat.NextTipIndex(3, 0));
            Assert.AreEqual("TIP", LoadingScreenFormat.TipLine("  TIP  "));
            Assert.AreEqual("", LoadingScreenFormat.TipLine(null));
            Assert.AreEqual(64, LoadingScreenFormat.TipLine(new string('a', 80)).Length);
        }

        [Test]
        public void Helpers_HourMoneyPercent_CountWord()
        {
            Assert.AreEqual("08:00", LoadingScreenFormat.HourText(8));
            Assert.AreEqual("22:00", LoadingScreenFormat.HourText(22));
            Assert.AreEqual("00:00", LoadingScreenFormat.HourText(24));
            Assert.AreEqual("23:00", LoadingScreenFormat.HourText(-1));
            Assert.AreEqual("$1,240", LoadingScreenFormat.Money(1240));
            Assert.AreEqual("$0", LoadingScreenFormat.Money(0));
            Assert.AreEqual("$1,000,000", LoadingScreenFormat.Money(1000000));
            Assert.AreEqual("0.5", LoadingScreenFormat.PercentText(5));
            Assert.AreEqual("1", LoadingScreenFormat.PercentText(10));
            Assert.AreEqual("1.2", LoadingScreenFormat.PercentText(12));
            Assert.AreEqual("0", LoadingScreenFormat.PercentText(0));
            Assert.AreEqual("Two", LoadingScreenFormat.CountWord(2));
            Assert.AreEqual("Five", LoadingScreenFormat.CountWord(5));
            Assert.AreEqual("7", LoadingScreenFormat.CountWord(7));
            Assert.AreEqual(64, LoadingScreenFormat.ClampLine(new string('b', 80)).Length);
            Assert.AreEqual("ok", LoadingScreenFormat.ClampLine("ok"));
            Assert.AreEqual("", LoadingScreenFormat.ClampLine(null));
        }

        // ------------------------------------------------------------------ BootSplashFormat

        [Test]
        public void BootSplash_CopyReusesTitleFormat_AndTiming()
        {
            Assert.AreEqual("UNDERLORD", BootSplashFormat.Title);
            Assert.AreEqual(TitleFormat.Title, BootSplashFormat.Title);
            Assert.AreEqual(TitleFormat.Kicker, BootSplashFormat.Kicker);
            Assert.AreEqual("[Enter] Continue", BootSplashFormat.Hint);
            Assert.AreEqual("Loading…", BootSplashFormat.LoadingLine);
            Assert.AreEqual("Autosave: your run saves at the motel bed and on a new day.", BootSplashFormat.NoticeAutosave);
            Assert.AreEqual("Content note: crime, addiction and violence\nare themes of this story.", BootSplashFormat.NoticeContent);
            foreach (string line in BootSplashFormat.AllLines())
            {
                Assert.IsFalse(string.IsNullOrEmpty(line));
                Assert.LessOrEqual(line.Length, 64, line);
            }
            Assert.AreEqual(2, BootSplashFormat.CardCount);
            Assert.GreaterOrEqual(BootSplashFormat.Card1Seconds, BootSplashFormat.MinCardSeconds);
            Assert.GreaterOrEqual(BootSplashFormat.Card2Seconds, BootSplashFormat.MinCardSeconds);
            Assert.AreEqual(2.4f, BootSplashFormat.TotalSeconds, 1e-4f);
            Assert.AreEqual(BootSplashFormat.TotalSeconds, BootSplashFormat.Card1Seconds + BootSplashFormat.Card2Seconds, 1e-4f);
            Assert.AreEqual(0, BootSplashFormat.CardAt(0f));
            Assert.AreEqual(0, BootSplashFormat.CardAt(float.NaN));
            Assert.AreEqual(0, BootSplashFormat.CardAt(1.29f));
            Assert.AreEqual(1, BootSplashFormat.CardAt(1.3f));
            Assert.AreEqual(1, BootSplashFormat.CardAt(2.4f));
            Assert.AreEqual(1.3f, BootSplashFormat.CardStart(1));
            Assert.AreEqual(1.1f, BootSplashFormat.CardDuration(1));
        }

        // ------------------------------------------------------------------ DevProbeFormat

        [Test]
        public void DevProbe_Header_RigLine_Feedback_AndPaths()
        {
            Assert.AreEqual("DEV · t=0.30 · 08:00 · $1,240", DevProbeFormat.Header(0.30f, 8, 1240));
            Assert.AreEqual("DEV · t=0.00 · 00:00 · $0", DevProbeFormat.Header(0f, 0, 0));
            Assert.LessOrEqual(DevProbeFormat.Header(0.30f, 8, 1240).Length, 64);
            Assert.AreEqual("0.30", DevProbeFormat.TimeLabel(0.3f));
            Assert.AreEqual("0.00", DevProbeFormat.TimeLabel(float.NaN));
            Assert.AreEqual("midnight", DevProbeFormat.TimeName(0f));
            Assert.AreEqual("dusk", DevProbeFormat.TimeName(0.30f));
            Assert.AreEqual("noon", DevProbeFormat.TimeName(0.55f));
            Assert.AreEqual("custom", DevProbeFormat.TimeName(0.7f));
            Assert.AreEqual("08:00", DevProbeFormat.HourLabel(8));
            Assert.AreEqual("00:00", DevProbeFormat.HourLabel(24));
            Assert.AreEqual("DayNight t = 0.30 (dusk) — clock", DevProbeFormat.RigLine(0.30f, false));
            Assert.AreEqual("DayNight t = 0.30 (dusk) — forced", DevProbeFormat.RigLine(0.30f, true));
            Assert.AreEqual("Lighting forced: t = 0.30 (dusk)", DevProbeFormat.TimeFeedback(0.30f));
            Assert.AreEqual("+$1,000 clean (test) — clean $1,240", DevProbeFormat.CashFeedback(1000, 1240));
            Assert.AreEqual(1000, DevProbeFormat.TestCash);
            Assert.AreEqual("probe_runtime_1.png", DevProbeFormat.ScreenshotName(1));
            Assert.AreEqual("probe_runtime_3.png", DevProbeFormat.ScreenshotName(3));
            Assert.AreEqual("/data/Underlord/probe_runtime_1.png", DevProbeFormat.ScreenshotPath("/data/", 1));
            Assert.AreEqual("Underlord/probe_runtime_1.png", DevProbeFormat.ScreenshotPath(null, 1));
            Assert.AreEqual("Screenshot saved: probe_runtime_1.png", DevProbeFormat.ScreenshotFeedback("probe_runtime_1.png"));
            Assert.AreEqual(0f, DevProbeFormat.MidnightTime);
            Assert.AreEqual(0.30f, DevProbeFormat.DuskTime);
            Assert.AreEqual(0.55f, DevProbeFormat.NoonTime);
            StringAssert.Contains("[F9]", DevProbeFormat.KeysLighting);
            StringAssert.Contains("[0/R]", DevProbeFormat.KeysLighting);
            StringAssert.Contains("[C]", DevProbeFormat.KeysActions);
            StringAssert.Contains("[P]", DevProbeFormat.KeysActions);
        }
    }
}
#endif
