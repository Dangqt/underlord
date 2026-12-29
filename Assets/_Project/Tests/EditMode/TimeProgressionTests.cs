using System;
using System.IO;
using NUnit.Framework;
using Underlord.Core;

#if UNITY_EDITOR
using Underlord.UI;
#endif

namespace Underlord.Tests.EditMode
{
    /// <summary>
    /// Smooth time progression (WorldTicker sub-tick read-outs + DayNightLightingRig + live HUD clock):
    ///   - GameClock.SubTickFraction / ContinuousTimeOfDay01 / ShouldReapplyTime (pure, engine-free;
    ///     also run by Tools/CoreVerifier).
    ///   - HudFormat.MinuteOfHour / DayClock(tick, fraction, cfg) / DayClockWithPhase(tick, fraction, cfg)
    ///     plus the unchanged whole-hour overloads (WarRoomVerifier + Unity EditMode).
    ///   - Source guards: WorldTicker read-outs allocate nothing; DayNightLightingRig.Update early-outs
    ///     when the fraction is unchanged; HudController caches the last clock string and only assigns
    ///     Text.text when the line changed.
    /// </summary>
    [TestFixture]
    public class TimeProgressionTests
    {
        // Field initializer (not [SetUp] only): Tools/WarRoomVerifier's runner only invokes [Test] methods.
        private readonly BalanceConfig _cfg = new BalanceConfig { startingCityId = "ashford" };

        // ================================================================== GameClock pure sub-tick math

        [Test]
        public void SubTickFraction_ZeroHalfFullAndClamped()
        {
            Assert.AreEqual(0f, GameClock.SubTickFraction(0f, 1800f, 24), 1e-6f, "accumulator 0 -> 0");
            Assert.AreEqual(0.5f, GameClock.SubTickFraction(37.5f, 1800f, 24), 1e-5f, "half of the 75 s tick -> 0.5");
            Assert.AreEqual(1f, GameClock.SubTickFraction(75f, 1800f, 24), 1e-6f, "a full tick -> 1");
            Assert.AreEqual(1f, GameClock.SubTickFraction(150f, 1800f, 24), 1e-6f, "past a full tick clamps to 1");
            Assert.AreEqual(0.2f, GameClock.SubTickFraction(15f, 1800f, 24), 1e-5f, "15 s of 75 s -> 0.2");
        }

        [Test]
        public void SubTickFraction_InvalidInputs_AreZero()
        {
            Assert.AreEqual(0f, GameClock.SubTickFraction(-5f, 1800f, 24), "negative accumulator");
            Assert.AreEqual(0f, GameClock.SubTickFraction(float.NaN, 1800f, 24), "NaN accumulator");
            Assert.AreEqual(0f, GameClock.SubTickFraction(float.PositiveInfinity, 1800f, 24), "infinite accumulator");
            Assert.AreEqual(0f, GameClock.SubTickFraction(10f, 0f, 24), "zero secondsPerCycle");
            Assert.AreEqual(0f, GameClock.SubTickFraction(10f, -1f, 24), "negative secondsPerCycle");
            Assert.AreEqual(0f, GameClock.SubTickFraction(10f, float.NaN, 24), "NaN secondsPerCycle");
            Assert.AreEqual(0f, GameClock.SubTickFraction(10f, 1800f, 0), "zero ticksPerCycle");
            Assert.AreEqual(0f, GameClock.SubTickFraction(10f, 1800f, -3), "negative ticksPerCycle");
        }

        [Test]
        public void ContinuousTimeOfDay01_MapsHourPlusFraction()
        {
            // 0.5 through hour 0 of 24 -> 0.5 / 24 = 0.0208333...
            Assert.AreEqual(0.5f / 24f, GameClock.ContinuousTimeOfDay01(0, 0.5f, _cfg), 1e-6f, "hour 0 + 0.5");
            // 12.5 / 24 = 0.5208333...
            Assert.AreEqual(12.5f / 24f, GameClock.ContinuousTimeOfDay01(12, 0.5f, _cfg), 1e-6f, "hour 12 + 0.5");
            // Whole hour: 7 / 24.
            Assert.AreEqual(7f / 24f, GameClock.ContinuousTimeOfDay01(7, 0f, _cfg), 1e-6f, "hour 7 + 0");
            // Day 2 hour 7 (tick 31) maps to the same time of day as tick 7.
            Assert.AreEqual(GameClock.ContinuousTimeOfDay01(7, 0.25f, _cfg), GameClock.ContinuousTimeOfDay01(31, 0.25f, _cfg), 1e-6f, "wraps across days");
            // Tribute tick: Day 7, 22:00 (tick 166) + a quarter hour -> 22.25 / 24 = 0.9270833...
            Assert.AreEqual(22.25f / 24f, GameClock.ContinuousTimeOfDay01(166, 0.25f, _cfg), 1e-6f, "Day 7 22:15");
            // Next midnight wraps to 0.
            Assert.AreEqual(0f, GameClock.ContinuousTimeOfDay01(24, 0f, _cfg), 1e-6f, "next midnight wraps to 0");
        }

        [Test]
        public void ContinuousTimeOfDay01_EverySampleMatchesTheTickerFormula()
        {
            // Every hour/fraction sample equals (hour + frac) / 24 exactly (no drift, monotonic within a day).
            for (int h = 0; h < 24; h++)
            {
                for (int s = 0; s < 4; s++)
                {
                    float frac = s / 4f;
                    float expected = (h + frac) / 24f;
                    if (expected >= 1f) expected -= 1f;
                    Assert.AreEqual(expected, GameClock.ContinuousTimeOfDay01(h, frac, _cfg), 1e-6f, "hour " + h + " frac " + frac);
                }
            }
        }

        [Test]
        public void ContinuousTimeOfDay01_WrapsAndIsInvalidSafe()
        {
            // 23:00 with a full tick fraction = 24:00 -> wraps to 0.
            Assert.AreEqual(0f, GameClock.ContinuousTimeOfDay01(23, 1f, _cfg), 1e-6f, "24:00 wraps to 0");
            // Fraction clamped: 2.0 behaves like 1.0.
            Assert.AreEqual(GameClock.ContinuousTimeOfDay01(5, 1f, _cfg), GameClock.ContinuousTimeOfDay01(5, 2f, _cfg), 1e-6f, "fraction clamps to 1");
            // NaN / negative fraction counts as 0 (start of the hour).
            Assert.AreEqual(5f / 24f, GameClock.ContinuousTimeOfDay01(5, float.NaN, _cfg), 1e-6f, "NaN fraction -> 0");
            Assert.AreEqual(5f / 24f, GameClock.ContinuousTimeOfDay01(5, -0.4f, _cfg), 1e-6f, "negative fraction -> 0");
            // Null config -> 0 (no throw).
            Assert.AreEqual(0f, GameClock.ContinuousTimeOfDay01(5, 0.5f, null), 1e-6f, "null cfg");
            // Result is always in [0, 1).
            for (int h = 0; h < 24; h++)
            {
                for (int s = 0; s <= 4; s++)
                {
                    float t = GameClock.ContinuousTimeOfDay01(h, s / 4f, _cfg);
                    Assert.IsTrue(t >= 0f && t < 1f, "in range for hour " + h + " frac " + (s / 4f) + " -> " + t);
                }
            }
        }

        [Test]
        public void ShouldReapplyTime_EarlyOutThreshold()
        {
            Assert.AreEqual(1e-4f, GameClock.TimeReapplyEpsilon, 1e-9f, "epsilon is 1e-4");
            Assert.IsFalse(GameClock.ShouldReapplyTime(0.30f, 0.30f), "same value -> no write");
            Assert.IsFalse(GameClock.ShouldReapplyTime(0.30f, 0.30f + 5e-5f), "diff 5e-5 < 1e-4 -> no write");
            Assert.IsFalse(GameClock.ShouldReapplyTime(0.30f, 0.30f - 5e-5f), "diff -5e-5 -> no write");
            Assert.IsFalse(GameClock.ShouldReapplyTime(0.30f, 0.30f + 1e-5f), "well under 1e-4 -> no write");
            Assert.IsTrue(GameClock.ShouldReapplyTime(0.30f, 0.30f + 2e-4f), "diff 2e-4 -> write");
            Assert.IsTrue(GameClock.ShouldReapplyTime(0.30f, 0.30f - 2e-4f), "diff -2e-4 -> write");
            Assert.IsTrue(GameClock.ShouldReapplyTime(0.30f, 0.30f + 2e-4f), "just above 1e-4 -> write");
            Assert.IsFalse(GameClock.ShouldReapplyTime(0.30f, float.NaN), "NaN next never writes");
            Assert.IsTrue(GameClock.ShouldReapplyTime(float.NaN, 0.30f), "NaN applied treated as 0 -> re-applies");
        }

#if UNITY_EDITOR
        // HudFormat lives in the UL.UI assembly and UL.Tests.EditMode does not reference UL.UI, so the
        // HudFormat behaviour tests run in Tools/WarRoomVerifier (compiles HudFormat.cs as BCL source).
#if !UNITY_INCLUDE_TESTS
        // ================================================================== HudFormat live clock

        [Test]
        public void MinuteOfHour_MapsFractionToMinute()
        {
            Assert.AreEqual(0, HudFormat.MinuteOfHour(0f), "0 -> :00");
            Assert.AreEqual(30, HudFormat.MinuteOfHour(0.5f), "0.5 -> :30");
            Assert.AreEqual(58, HudFormat.MinuteOfHour(0.9833f), "0.9833 -> :58");
            Assert.AreEqual(59, HudFormat.MinuteOfHour(0.99999f), "0.99999 -> :59");
            Assert.AreEqual(59, HudFormat.MinuteOfHour(1f), "1.0 clamps to :59");
            Assert.AreEqual(59, HudFormat.MinuteOfHour(3f), "above 1 clamps to :59");
            Assert.AreEqual(0, HudFormat.MinuteOfHour(float.NaN), "NaN -> :00");
            Assert.AreEqual(0, HudFormat.MinuteOfHour(float.PositiveInfinity), "infinity -> :00");
            Assert.AreEqual(0, HudFormat.MinuteOfHour(-0.3f), "negative -> :00");
        }

        [Test]
        public void DayClock_WithFraction_ShowsLiveMinutes()
        {
            // tick 31 = Day 2, 07:00.
            Assert.AreEqual("Day 2 \u00B7 07:00", HudFormat.DayClock(31, 0f, _cfg), "fraction 0 -> :00");
            Assert.AreEqual("Day 2 \u00B7 07:30", HudFormat.DayClock(31, 0.5f, _cfg), "fraction 0.5 -> :30");
            Assert.AreEqual("Day 2 \u00B7 07:58", HudFormat.DayClock(31, 0.9833f, _cfg), "fraction 0.9833 -> :58");
            Assert.AreEqual("Day 2 \u00B7 07:00", HudFormat.DayClock(31, float.NaN, _cfg), "NaN -> :00");
            Assert.AreEqual("Day 2 \u00B7 07:00", HudFormat.DayClock(31, -1f, _cfg), "negative -> :00");
            // tick 62 = Day 3, 14:00 -> 0.6166667 -> :37.
            Assert.AreEqual("Day 3 \u00B7 14:37", HudFormat.DayClock(62, 37f / 60f, _cfg), "Day 3 14:37");
            Assert.AreEqual("Day 3 \u00B7 14:59", HudFormat.DayClock(62, 1f, _cfg), "fraction 1 clamps to :59");
        }

        [Test]
        public void DayClock_OldOverloads_Unchanged()
        {
            Assert.AreEqual("Day 2 \u00B7 07:00", HudFormat.DayClock(31, _cfg), "whole-hour overload still :00");
            Assert.AreEqual("Day 3 \u00B7 14:00", HudFormat.DayClock(62, _cfg), "whole-hour overload Day 3 14:00");
            Assert.AreEqual(HudFormat.DayClock(62, _cfg) + HudFormat.PhaseSeparator + HudFormat.PhaseHint(62, _cfg),
                HudFormat.DayClockWithPhase(62, _cfg), "old DayClockWithPhase unchanged");
            string live = HudFormat.DayClockWithPhase(62, 37f / 60f, _cfg);
            Assert.AreEqual("Day 3 \u00B7 14:37" + HudFormat.PhaseSeparator + HudFormat.PhaseHint(62, _cfg), live, "live DayClockWithPhase");
            Assert.IsTrue(live.StartsWith("Day 3 \u00B7 14:37", StringComparison.Ordinal), "live suffix starts with the minute clock");
            Assert.AreEqual(HudFormat.DayClock(31, 0f, _cfg), HudFormat.DayClock(31, _cfg), "zero fraction equals the whole-hour overload");
            // cfg null still throws on both overloads.
            Assert.Throws<ArgumentNullException>(() => HudFormat.DayClock(31, 0.5f, null));
            Assert.Throws<ArgumentNullException>(() => HudFormat.DayClockWithPhase(31, 0.5f, null));
        }

        [Test]
        public void DayClockWithPhase_WithFraction_KeepsPhaseSuffix()
        {
            string line = HudFormat.DayClockWithPhase(31, 0.5f, _cfg); // Day 2, 07:30 (Morning)
            Assert.IsTrue(line.StartsWith("Day 2 \u00B7 07:30" + HudFormat.PhaseSeparator, StringComparison.Ordinal), "starts with live clock + dash");
            Assert.IsTrue(line.EndsWith(HudFormat.PhaseHint(31, _cfg), StringComparison.Ordinal), "keeps the schedule phase hint");
        }
#endif

        // ================================================================== source guards

        private static string ReadSource(string relativePath)
        {
            string[] starts = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            for (int s = 0; s < starts.Length; s++)
            {
                string dir = starts[s];
                for (int depth = 0; depth < 10 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, relativePath);
                    if (File.Exists(candidate)) return File.ReadAllText(candidate);
                    string withGame = Path.Combine(dir, "game", relativePath);
                    if (File.Exists(withGame)) return File.ReadAllText(withGame);
                    DirectoryInfo parent = null;
                    try { parent = Directory.GetParent(dir); } catch (Exception) { parent = null; }
                    dir = parent != null ? parent.FullName : null;
                }
            }
            Assert.Fail("could not locate source file " + relativePath);
            return "";
        }

        private static string Section(string text, string startMarker, string endMarker)
        {
            int start = text.IndexOf(startMarker, StringComparison.Ordinal);
            Assert.IsTrue(start >= 0, "missing marker: " + startMarker);
            int end = text.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
            Assert.IsTrue(end > start, "missing end marker: " + endMarker);
            return text.Substring(start, end - start);
        }

        [Test]
        public void WorldTicker_SubTickReadOuts_ArePureDelegates_NoAllocations()
        {
            string code = ReadSource("Assets/_Project/Scripts/Gameplay/Economy/WorldTicker.cs");
            string subTick = Section(code, "public float SubTickProgress01", "public float ContinuousTimeOfDay01");
            string continuous = Section(code, "public float ContinuousTimeOfDay01", "public bool IsPaused");

            Assert.IsTrue(subTick.Contains("GameClock.SubTickFraction(_accumulator, secondsPerCycle, ticksPerCycle)"), "delegates to the pure sub-tick helper");
            Assert.IsTrue(subTick.Contains("if (!running || IsLocked || IsBlocked) return 0f;"), "guard: running / locked / blocked -> 0");
            Assert.IsFalse(subTick.Contains("new "), "no allocations in SubTickProgress01");
            Assert.IsFalse(subTick.Contains("ToString"), "no string building in SubTickProgress01");
            Assert.IsTrue(continuous.Contains("GameClock.ContinuousTimeOfDay01(gm.State.tickIndex, SubTickProgress01, gm.Config)"), "delegates to the pure continuous mapping");
            Assert.IsTrue(continuous.Contains("DayNightLightingRig.DefaultTimeOfDay01"), "null-safe fallback is the rig default");
            Assert.IsFalse(continuous.Contains("new "), "no allocations in ContinuousTimeOfDay01");
        }

        [Test]
        public void DayNightLightingRig_Update_EarlyOutsAndFollowsContinuousTicker()
        {
            string code = ReadSource("Assets/_Project/Scripts/Gameplay/Presentation/DayNightLightingRig.cs");
            string update = Section(code, "private void Update()", "private WorldTicker ResolveTicker()");

            Assert.IsTrue(update.Contains("ResolveTicker()"), "uses the cached ticker lookup");
            Assert.IsTrue(update.Contains("ticker.ContinuousTimeOfDay01"), "reads continuous time of day");
            Assert.IsTrue(update.Contains("if (ticker.IsPaused) return;"), "holds the look while the clock is paused (no snap back)");
            Assert.IsTrue(update.Contains("if (!GameClock.ShouldReapplyTime(TimeOfDay01, next)) return;"), "early-outs under 1e-4");
            Assert.IsTrue(update.Contains("ApplyNormalizedTime(next);"), "applies the continuous time");
            Assert.IsTrue(update.Contains("if (hour == _lastHour) return;"), "whole-hour fallback kept when no ticker is present");
            Assert.IsTrue(update.IndexOf("ResolveTicker()", StringComparison.Ordinal) < update.IndexOf("if (hour == _lastHour) return;", StringComparison.Ordinal),
                "ticker path is checked before the whole-hour fallback");
            // ticker lookup is cached + retried, not found every frame
            Assert.IsTrue(code.Contains("_ticker = FindAnyObjectByType<WorldTicker>(FindObjectsInactive.Include);"), "caches the scene ticker");
            Assert.IsTrue(code.Contains("if (_ticker != null) return _ticker;"), "reuses the cached ticker");
            Assert.IsTrue(code.Contains("_nextTickerLookup = now + 2f;"), "retries the lookup every ~2 s");
            int finds = code.Split(new[] { "FindAnyObjectByType<WorldTicker>" }, StringSplitOptions.None).Length - 1;
            Assert.AreEqual(1, finds, "single cached ticker lookup site");
        }

        [Test]
        public void DayNightLightingRig_PublicSurfaceUnchanged()
        {
            string code = ReadSource("Assets/_Project/Scripts/Gameplay/Presentation/DayNightLightingRig.cs");
            Assert.IsTrue(code.Contains("public void ApplyNormalizedTime(float t)"), "ApplyNormalizedTime stays public");
            Assert.IsTrue(code.Contains("public float TimeOfDay01 { get; private set; }"), "TimeOfDay01 read-out kept");
            Assert.IsTrue(code.Contains("public const float DefaultTimeOfDay01 = ReferenceTime;"), "DefaultTimeOfDay01 default kept");
            Assert.IsTrue(code.Contains("GameClock.HourOf(gm.State.tickIndex, gm.Config)"), "whole-hour fallback preserved");
        }

        [Test]
        public void HudController_ClockPath_CachesStringAndOnlyAssignsOnChange()
        {
            string code = ReadSource("Assets/_Project/Scripts/UI/HudController.cs");
            string refresh = Section(code, "private void RefreshClockMinute()", "private void PushClock(float hourFraction)");

            // Cached write: dayClockText.text is assigned from the cached line only (never straight from HudFormat per frame).
            Assert.IsTrue(code.Contains("_lastClockLine"), "caches the last clock line");
            Assert.IsTrue(code.Contains("if (string.Equals(line, _lastClockLine)) return;"), "skips the write when the line is unchanged");
            Assert.AreEqual(1, code.Split(new[] { "dayClockText.text = line;" }, StringSplitOptions.None).Length - 1, "single cached assignment site");
            Assert.AreEqual(0, code.Split(new[] { "dayClockText.text = HudFormat" }, StringSplitOptions.None).Length - 1,
                "no unconditional DayClock formatting/assignment");
            Assert.IsTrue(refresh.Contains("HudFormat.MinuteOfHour(fraction) == _clockMinuteShown"), "minute-gated refresh (no per-frame string alloc)");
            Assert.IsTrue(refresh.Contains("if (ticker == null) return;"), "null-safe without a ticker");
            // per-frame entry runs before the paused / reduced-motion early-outs
            int updateStart = code.IndexOf("private void Update()", StringComparison.Ordinal);
            int callIdx = code.IndexOf("RefreshClockMinute();", updateStart, StringComparison.Ordinal);
            int pauseIdx = code.IndexOf("Time.timeScale <= 0f", updateStart, StringComparison.Ordinal);
            Assert.IsTrue(updateStart >= 0 && callIdx > updateStart, "Update calls RefreshClockMinute");
            Assert.IsTrue(pauseIdx > callIdx, "clock refresh runs before the paused early-out");
            Assert.IsTrue(code.Contains("private void SetTime(long tick, BalanceConfig config)"), "SetTime signature kept");
            Assert.IsTrue(code.Contains("return ticker != null ? ticker.SubTickProgress01 : 0f;"), "falls back to a whole hour (:00) without a ticker");
            Assert.IsTrue(code.Contains("PushClock(hourFraction);"), "SetTime threads the ticker fraction into PushClock");
        }

        [Test]
        public void HudFormat_KeepsOldOverloadsAndAddsLiveMinute()
        {
            string code = ReadSource("Assets/_Project/Scripts/UI/HudFormat.cs");
            Assert.IsTrue(code.Contains("public static string DayClock(long tick, BalanceConfig cfg)"), "old DayClock overload kept");
            Assert.IsTrue(code.Contains("public static string DayClock(long tick, float hourFraction, BalanceConfig cfg)"), "live DayClock overload added");
            Assert.IsTrue(code.Contains("public static string DayClockWithPhase(long tick, BalanceConfig cfg)"), "old DayClockWithPhase kept");
            Assert.IsTrue(code.Contains("public static string DayClockWithPhase(long tick, float hourFraction, BalanceConfig cfg)"), "live DayClockWithPhase added");
            Assert.IsTrue(code.Contains("public static int MinuteOfHour(float hourFraction)"), "MinuteOfHour helper added");
        }
#endif
    }
}
