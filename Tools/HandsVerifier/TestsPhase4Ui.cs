using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.UI;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Phase 4 UI — pure formatters for the Boot / Splash sequence (BootSplashFormat), the city
    /// Loading Screen (LoadingScreenFormat) and the F9 Dev / Lighting Probe overlay
    /// (DevProbeFormat). All engine-free (BCL + BalanceConfig), so they run here under dotnet.
    /// The runtime panels (BootSplashUI, LoadingScreenUI + LoadingLoadDriver, DevProbeOverlay)
    /// are UL.UI and need UnityEngine: covered by the temp UI harness
    /// (T/opencode/theo_phase4_ui_harness) + real-DLL csc only. The same pure checks live in
    /// Tests/EditMode/LoadingScreenFormatTests.cs for Unity's Test Runner.
    /// </summary>
    public static partial class Tests
    {
        public static void RegisterPhase4(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("Phase4_LoadingFormat_Titles_Progress_Tips_TrueFacts", Phase4_LoadingFormat_Titles_Progress_Tips_TrueFacts));
            l.Add(T("Phase4_BootSplashFormat_Copy_Timing", Phase4_BootSplashFormat_Copy_Timing));
            l.Add(T("Phase4_DevProbeFormat_Header_Rig_Feedback", Phase4_DevProbeFormat_Header_Rig_Feedback));
        }

        private static void Phase4CheckTips(string[] tips, BalanceConfig cfg, string what)
        {
            Check.True(tips != null && tips.Length >= LoadingScreenFormat.MinTipCount, what + ": at least " + LoadingScreenFormat.MinTipCount + " tips (got " + (tips == null ? 0 : tips.Length) + ")");
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < tips.Length; i++)
            {
                string tip = tips[i];
                Check.True(!string.IsNullOrEmpty(tip), what + ": tip " + i + " non-empty");
                Check.True(tip.Length <= LoadingScreenFormat.MaxLineLength, what + ": tip " + i + " <= 64 chars (" + tip.Length + "): " + tip);
                Check.True(seen.Add(tip), what + ": tip " + i + " unique");
            }
        }

        private static bool Phase4Contains(string[] lines, string needle)
        {
            for (int i = 0; i < lines.Length; i++) if (lines[i] != null && lines[i].IndexOf(needle, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        // ------------------------------------------------------------------ 1. LoadingScreenFormat

        private static void Phase4_LoadingFormat_Titles_Progress_Tips_TrueFacts()
        {
            Check.Equal(64, LoadingScreenFormat.MaxLineLength, "MaxLineLength 64");
            Check.Equal("LOADING ASHFORD", LoadingScreenFormat.Title("Ashford"), "Title('Ashford')");
            Check.Equal("LOADING ASHFORD", LoadingScreenFormat.Title("  ashford  "), "Title trims + uppercases");
            Check.Equal("LOADING", LoadingScreenFormat.Title(""), "Title('')");
            Check.Equal("LOADING", LoadingScreenFormat.Title(null), "Title(null)");
            Check.Equal("LOADING", LoadingScreenFormat.Title("   "), "Title whitespace");
            Check.Equal("LOADING MILLPORT", LoadingScreenFormat.Title("Millport"), "Title('Millport')");
            string longCity = LoadingScreenFormat.Title("A very long city name that keeps going and going and going forever");
            Check.True(longCity.Length <= 64 && longCity.StartsWith("LOADING "), "Title clamps to 64: " + longCity);
            Check.Equal("The corridor is still for sale.", LoadingScreenFormat.Sub, "Sub copy");
            Check.True(LoadingScreenFormat.Hint.Length <= 64, "hint <= 64");

            // progress text: "Loading… 40%"
            Check.Equal("Loading… 0%", LoadingScreenFormat.ProgressText(0f), "progress 0");
            Check.Equal("Loading… 40%", LoadingScreenFormat.ProgressText(0.4f), "progress 40%");
            Check.Equal("Loading… 100%", LoadingScreenFormat.ProgressText(1f), "progress 100%");
            Check.Equal("Loading… 100%", LoadingScreenFormat.ProgressText(2.5f), "progress clamps high");
            Check.Equal("Loading… 0%", LoadingScreenFormat.ProgressText(-1f), "progress clamps low");
            Check.Equal("Loading… 0%", LoadingScreenFormat.ProgressText(float.NaN), "progress NaN -> 0");
            Check.Equal("Loading… 33%", LoadingScreenFormat.ProgressText(1f / 3f), "progress rounds 33%");
            Check.Equal("Loading… 67%", LoadingScreenFormat.ProgressText(2f / 3f), "progress rounds 67%");
            Check.Equal(40, LoadingScreenFormat.Percentage(0.4f), "Percentage 40");
            Check.Equal(0, LoadingScreenFormat.Percentage(-3f), "Percentage clamps");
            Check.Equal(0, LoadingScreenFormat.Percentage(float.NaN), "Percentage NaN");
            Check.Near(0f, LoadingScreenFormat.MapAsyncProgress(float.NaN), 1e-6f, "MapAsyncProgress NaN -> 0");
            Check.Near(0.9f, LoadingScreenFormat.MapAsyncProgress(0.9f), 1e-6f, "MapAsyncProgress 0.9");
            Check.Near(1f, LoadingScreenFormat.MapAsyncProgress(1.7f), 1e-6f, "MapAsyncProgress clamps high");
            Check.Near(0f, LoadingScreenFormat.Clamp01(-0.2f), 1e-6f, "Clamp01 low");

            // tips from the default config: count, length, uniqueness
            BalanceConfig d = new BalanceConfig();
            string[] tips = LoadingScreenFormat.Tips(d);
            Phase4CheckTips(tips, d, "default tips");
            Check.True(tips.Length == 15, "15 default tips (got " + tips.Length + ")");
            Check.True(LoadingScreenFormat.Tips(null).Length == tips.Length, "null cfg -> default tips");

            // true facts straight from the BalanceConfig defaults
            Check.Equal(8, d.shopsOpenHour, "cfg shopsOpenHour 8");
            Check.Equal(18, d.shopsCloseHour, "cfg shopsCloseHour 18");
            Check.Equal(18, d.warehouseOpenHour, "cfg warehouseOpenHour 18");
            Check.Equal(21, d.curfewHour, "cfg curfewHour 21");
            Check.Equal(4, d.clockLockHour, "cfg clockLockHour 4");
            Check.Equal(7, d.sleepWakeHour, "cfg sleepWakeHour 7");
            Check.Equal(5, d.bankInterestPerMille, "cfg bankInterestPerMille 5 (0.5%/day)");
            Check.Equal(100, d.bankInterestMinBalance, "cfg bankInterestMinBalance 100");
            Check.Equal(250, d.bankInterestCapPerDay, "cfg bankInterestCapPerDay 250");
            Check.Equal(1000, d.baseTribute, "cfg baseTribute 1000");
            Check.Equal(7, d.tributeDueDay, "cfg tributeDueDay 7");
            Check.Equal(22, d.tributeDueHour, "cfg tributeDueHour 22");
            Check.True(Phase4Contains(tips, "Shops open 08:00 to 18:00. The street closes at 21:00."), "shops tip exact");
            Check.True(Phase4Contains(tips, "Curfew 21:00–04:00"), "curfew range 21:00-04:00");
            Check.True(Phase4Contains(tips, "The clock locks at 04:00. Sleep in a bed to wake at 07:00."), "lock + wake tip");
            Check.True(Phase4Contains(tips, "The warehouse is open 18:00 to 21:00, during Dusk."), "warehouse dusk tip");
            Check.True(Phase4Contains(tips, "The bank pays 0.5% a day on deposits, capped at $250 a day."), "bank tip 0.5% capped $250");
            Check.True(Phase4Contains(tips, "No bank interest under $100"), "bank minimum tip");
            Check.True(Phase4Contains(tips, "Dirty cash never touches the bank."), "laundering tip");
            Check.True(Phase4Contains(tips, "Jars need a city lab (level 1+). Bricks need the block press."), "lab / press tip");
            Check.True(Phase4Contains(tips, "Convoys haul crates between cities"), "convoy tip");
            Check.True(Phase4Contains(tips, "A city hop costs about 2 hours"), "travel tip");
            Check.True(Phase4Contains(tips, "The weekly tribute is $1,000 clean, due Day 7 at 22:00."), "tribute tip");
            Check.True(Phase4Contains(tips, "Stall the tribute once a week: Respect −5, home Heat +10, +24 h."), "stall tip");
            Check.True(Phase4Contains(tips, "Defaulting costs Heat +25 and a strike. Two strikes end it."), "default tip");
            Check.True(Phase4Contains(tips, "Your bed is the save point"), "bed autosave tip");
            Check.True(Phase4Contains(tips, "Pack 5 loose into a jar, 20 into a brick"), "packing tip");

            // the tips follow the tunables (a custom config changes the numbers)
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
            Phase4CheckTips(custom, c, "custom tips");
            Check.True(Phase4Contains(custom, "Shops open 09:00 to 17:00. The street closes at 22:00."), "custom shops");
            Check.True(Phase4Contains(custom, "Curfew 22:00–03:00"), "custom curfew");
            Check.True(Phase4Contains(custom, "The clock locks at 03:00. Sleep in a bed to wake at 06:00."), "custom lock/wake");
            Check.True(Phase4Contains(custom, "The warehouse is open 19:00 to 22:00, during Dusk."), "custom warehouse");
            Check.True(Phase4Contains(custom, "The bank pays 1% a day on deposits, capped at $500 a day."), "custom bank (1%, $500)");
            Check.True(Phase4Contains(custom, "No bank interest under $50"), "custom min balance");
            Check.True(Phase4Contains(custom, "The weekly tribute is $1,500 clean, due Day 6 at 20:00."), "custom tribute");
            Check.True(Phase4Contains(custom, "Respect −7, home Heat +12, +36 h."), "custom stall");
            Check.True(Phase4Contains(custom, "Heat +30 and a strike. Three strikes end it."), "custom default (Three)");
            Check.True(Phase4Contains(custom, "Jars need a city lab (level 2+)"), "custom lab level");
            Check.True(Phase4Contains(custom, "A city hop costs about 4 hours"), "custom travel");

            // extreme config still yields valid ≤ 64 lines
            BalanceConfig x = new BalanceConfig();
            x.baseTribute = 123456789;
            x.bankInterestCapPerDay = 987654321;
            x.tributeStallRespectPenalty = 9999;
            x.tributeStallHeatPenalty = 9999;
            x.tributeStallGraceTicks = 9999;
            x.strikesBeforeLoss = 42;
            string[] extreme = LoadingScreenFormat.Tips(x);
            Phase4CheckTips(extreme, x, "extreme tips");

            // tip rotation helpers
            Check.Equal(LoadingScreenFormat.StartTipIndex("Ashford", 15, 142), LoadingScreenFormat.StartTipIndex("Ashford", 15, 142), "StartTipIndex deterministic");
            for (int t = 0; t < 30; t++)
            {
                int idx = LoadingScreenFormat.StartTipIndex("Millport", 15, t);
                Check.True(idx >= 0 && idx < 15, "StartTipIndex in range at tick " + t);
            }
            Check.Equal(0, LoadingScreenFormat.StartTipIndex("x", 0, 5), "StartTipIndex count 0");
            Check.Equal(0, LoadingScreenFormat.StartTipIndex(null, 15, -7) >= 0 ? 0 : 1, "negative tick safe");
            Check.Equal(1, LoadingScreenFormat.NextTipIndex(0, 15), "NextTipIndex 0->1");
            Check.Equal(0, LoadingScreenFormat.NextTipIndex(14, 15), "NextTipIndex wraps 14->0");
            Check.Equal(0, LoadingScreenFormat.NextTipIndex(3, 0), "NextTipIndex count 0");
            Check.Equal("TIP", LoadingScreenFormat.TipLine("  TIP  "), "TipLine trims");
            Check.Equal("", LoadingScreenFormat.TipLine(null), "TipLine null");
            Check.Equal(64, LoadingScreenFormat.TipLine(new string('a', 80)).Length, "TipLine clamps to 64");

            // small helpers
            Check.Equal("08:00", LoadingScreenFormat.HourText(8), "HourText 8");
            Check.Equal("00:00", LoadingScreenFormat.HourText(24), "HourText wraps 24");
            Check.Equal("23:00", LoadingScreenFormat.HourText(-1), "HourText wraps -1");
            Check.Equal("$1,240", LoadingScreenFormat.Money(1240), "Money 1240");
            Check.Equal("$0", LoadingScreenFormat.Money(0), "Money 0");
            Check.Equal("$1,000,000", LoadingScreenFormat.Money(1000000), "Money millions");
            Check.Equal("0.5", LoadingScreenFormat.PercentText(5), "PercentText 5 per mille");
            Check.Equal("1", LoadingScreenFormat.PercentText(10), "PercentText 10 per mille");
            Check.Equal("1.2", LoadingScreenFormat.PercentText(12), "PercentText 12 per mille");
            Check.Equal("0", LoadingScreenFormat.PercentText(0), "PercentText 0");
            Check.Equal("Two", LoadingScreenFormat.CountWord(2), "CountWord 2");
            Check.Equal("Five", LoadingScreenFormat.CountWord(5), "CountWord 5");
            Check.Equal("6", LoadingScreenFormat.CountWord(6), "CountWord 6");
            Check.Equal("No", LoadingScreenFormat.CountWord(0), "CountWord 0");
        }

        // ------------------------------------------------------------------ 2. BootSplashFormat

        private static void Phase4_BootSplashFormat_Copy_Timing()
        {
            Check.Equal("UNDERLORD", BootSplashFormat.Title, "boot title");
            Check.Equal(TitleFormat.Title, BootSplashFormat.Title, "boot title == TitleFormat.Title");
            Check.Equal("A HEARTLAND CRIME STORY", BootSplashFormat.Kicker, "boot kicker");
            Check.Equal(TitleFormat.Kicker, BootSplashFormat.Kicker, "boot kicker == TitleFormat.Kicker");
            Check.Equal("Loading…", BootSplashFormat.LoadingLine, "boot loading line");
            Check.Equal("[Enter] Continue", BootSplashFormat.Hint, "boot hint");
            Check.Equal("BEFORE YOU START", BootSplashFormat.NoticeHead, "notice head");
            Check.Equal("Autosave: your run saves at the motel bed and on a new day.", BootSplashFormat.NoticeAutosave, "autosave notice");
            Check.Equal("Content note: crime, addiction and violence\nare themes of this story.", BootSplashFormat.NoticeContent, "content notice");
            string[] lines = BootSplashFormat.AllLines();
            Check.Equal(8, lines.Length, "AllLines count");
            for (int i = 0; i < lines.Length; i++)
            {
                Check.True(!string.IsNullOrEmpty(lines[i]), "boot line " + i + " non-empty");
                Check.True(lines[i].Length <= BootSplashFormat.MaxLineLength, "boot line " + i + " <= 64 (" + lines[i].Length + "): " + lines[i]);
            }
            Check.True(BootSplashFormat.NoticeAutosave.Length <= 64, "autosave notice <= 64");
            Check.True(BootSplashFormat.NoticeContentLine1.Length <= 64 && BootSplashFormat.NoticeContentLine2.Length <= 64, "content lines <= 64");

            // timing: 2 cards, each >= 1.0 s, sum == total 2.4 s
            Check.Equal(2, BootSplashFormat.CardCount, "2 cards");
            Check.Equal(1.3f, BootSplashFormat.Card1Seconds, "card 1 = 1.3 s");
            Check.Equal(1.1f, BootSplashFormat.Card2Seconds, "card 2 = 1.1 s");
            Check.Equal(2.4f, BootSplashFormat.TotalSeconds, "total 2.4 s");
            Check.True(BootSplashFormat.Card1Seconds >= BootSplashFormat.MinCardSeconds, "card 1 >= 1.0 s");
            Check.True(BootSplashFormat.Card2Seconds >= BootSplashFormat.MinCardSeconds, "card 2 >= 1.0 s");
            Check.True(Math.Abs((BootSplashFormat.Card1Seconds + BootSplashFormat.Card2Seconds) - BootSplashFormat.TotalSeconds) < 1e-4f, "cards sum to the total");
            Check.Equal(0, BootSplashFormat.CardAt(0f), "CardAt 0 -> card 0");
            Check.Equal(0, BootSplashFormat.CardAt(-5f), "CardAt negative -> card 0");
            Check.Equal(0, BootSplashFormat.CardAt(float.NaN), "CardAt NaN -> card 0");
            Check.Equal(0, BootSplashFormat.CardAt(1.29f), "CardAt 1.29 -> card 0");
            Check.Equal(1, BootSplashFormat.CardAt(1.3f), "CardAt 1.3 -> card 1");
            Check.Equal(1, BootSplashFormat.CardAt(2.4f), "CardAt 2.4 -> card 1");
            Check.Equal(0f, BootSplashFormat.CardStart(0), "CardStart 0");
            Check.Equal(1.3f, BootSplashFormat.CardStart(1), "CardStart 1");
            Check.Equal(1.3f, BootSplashFormat.CardDuration(0), "CardDuration 0");
            Check.Equal(1.1f, BootSplashFormat.CardDuration(1), "CardDuration 1");
        }

        // ------------------------------------------------------------------ 3. DevProbeFormat

        private static void Phase4_DevProbeFormat_Header_Rig_Feedback()
        {
            Check.Equal("DEV · t=0.30 · 08:00 · $1,240", DevProbeFormat.Header(0.30f, 8, 1240), "header copy");
            Check.Equal("DEV · t=0.00 · 00:00 · $0", DevProbeFormat.Header(0f, 0, 0), "header midnight, no cash");
            Check.Equal("DEV · t=0.55 · 22:00 · $2,147,483,647", DevProbeFormat.Header(0.55f, 22, int.MaxValue), "header max cash");
            Check.True(DevProbeFormat.Header(0.30f, 8, 1240).Length <= 64, "header <= 64");
            Check.Equal("0.30", DevProbeFormat.TimeLabel(0.3f), "TimeLabel 0.30");
            Check.Equal("0.00", DevProbeFormat.TimeLabel(-1f), "TimeLabel clamps low");
            Check.Equal("1.00", DevProbeFormat.TimeLabel(2f), "TimeLabel clamps high");
            Check.Equal("0.00", DevProbeFormat.TimeLabel(float.NaN), "TimeLabel NaN");
            Check.Equal("midnight", DevProbeFormat.TimeName(0f), "TimeName 0");
            Check.Equal("dusk", DevProbeFormat.TimeName(0.30f), "TimeName 0.30");
            Check.Equal("noon", DevProbeFormat.TimeName(0.55f), "TimeName 0.55");
            Check.Equal("custom", DevProbeFormat.TimeName(0.7f), "TimeName other");
            Check.Equal("08:00", DevProbeFormat.HourLabel(8), "HourLabel 8");
            Check.Equal("00:00", DevProbeFormat.HourLabel(24), "HourLabel wraps");
            Check.Equal("23:00", DevProbeFormat.HourLabel(-1), "HourLabel wraps negative");
            Check.Equal("$1,240", DevProbeFormat.Money(1240), "Money");
            Check.Equal("$0", DevProbeFormat.Money(0), "Money 0");
            Check.Equal("- $50".Replace(" ", ""), DevProbeFormat.Money(-50), "Money negative");
            Check.Equal("DayNight t = 0.30 (dusk) — clock", DevProbeFormat.RigLine(0.30f, false), "rig line clock");
            Check.Equal("DayNight t = 0.30 (dusk) — forced", DevProbeFormat.RigLine(0.30f, true), "rig line forced");
            Check.Equal("DayNight t = 0.00 (midnight) — forced", DevProbeFormat.RigLine(0f, true), "rig line midnight");
            Check.Equal("DayNight t = 0.55 (noon) — forced", DevProbeFormat.RigLine(0.55f, true), "rig line noon");
            Check.Equal("Lighting forced: t = 0.30 (dusk)", DevProbeFormat.TimeFeedback(0.30f), "time feedback");
            Check.Equal("+$1,000 clean (test) — clean $1,240", DevProbeFormat.CashFeedback(1000, 1240), "cash feedback");
            Check.Equal("+$1,000 clean (test) — clean $1,240", DevProbeFormat.CashFeedback(DevProbeFormat.TestCash, 1240), "cash feedback uses TestCash 1000");
            Check.Equal(1000, DevProbeFormat.TestCash, "TestCash 1000");
            Check.Equal("probe_runtime_1.png", DevProbeFormat.ScreenshotName(1), "screenshot name 1");
            Check.Equal("probe_runtime_3.png", DevProbeFormat.ScreenshotName(3), "screenshot name 3");
            Check.Equal("probe_runtime_1.png", DevProbeFormat.ScreenshotName(0), "screenshot name clamps 0 -> 1");
            Check.Equal("/Users/me/Library/Application Support/Underlord/probe_runtime_2.png", DevProbeFormat.ScreenshotPath("/Users/me/Library/Application Support", 2), "screenshot path default folder");
            Check.Equal("/data/Underlord/probe_runtime_1.png", DevProbeFormat.ScreenshotPath("/data/", 1), "screenshot path trims slash");
            Check.Equal("Underlord/probe_runtime_1.png", DevProbeFormat.ScreenshotPath("", 1), "screenshot path empty root");
            Check.Equal("Underlord/probe_runtime_1.png", DevProbeFormat.ScreenshotPath(null, 1), "screenshot path null root");
            Check.Equal("Screenshot saved: probe_runtime_1.png", DevProbeFormat.ScreenshotFeedback("probe_runtime_1.png"), "screenshot feedback");
            Check.Equal("Screenshot saved: ", DevProbeFormat.ScreenshotFeedback(null), "screenshot feedback null");
            Check.Equal(0f, DevProbeFormat.MidnightTime, "MidnightTime 0.00");
            Check.Equal(0.30f, DevProbeFormat.DuskTime, "DuskTime 0.30");
            Check.Equal(0.55f, DevProbeFormat.NoonTime, "NoonTime 0.55");

            // key copy lists the real keys
            Check.True(DevProbeFormat.KeysLighting.IndexOf("[F9]", StringComparison.Ordinal) >= 0, "keys line mentions F9");
            Check.True(DevProbeFormat.KeysLighting.IndexOf("[0/R]", StringComparison.Ordinal) >= 0, "keys line mentions 0/R");
            Check.True(DevProbeFormat.KeysLighting.IndexOf("0.00", StringComparison.Ordinal) >= 0 && DevProbeFormat.KeysLighting.IndexOf("0.30", StringComparison.Ordinal) >= 0 && DevProbeFormat.KeysLighting.IndexOf("0.55", StringComparison.Ordinal) >= 0, "keys line lists 1/2/3 times");
            Check.True(DevProbeFormat.KeysActions.IndexOf("[C]", StringComparison.Ordinal) >= 0 && DevProbeFormat.KeysActions.IndexOf("[P]", StringComparison.Ordinal) >= 0, "cash line lists C and P");
        }
    }
}
