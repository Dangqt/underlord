#if UNITY_EDITOR
// UNITY_EDITOR guard: LawStatusFormat lives in Scripts/Gameplay/Economy/LawStatusFormat.cs
// (namespace Underlord.UI, assembly UL.Gameplay). Tools/CoreVerifier compiles Tests/EditMode/**
// engine-free WITHOUT the gameplay assembly, so this file is compiled out there;
// Tools/WarRoomVerifier + Unity's EditMode Test Runner compile it in.
using NUnit.Framework;
using Underlord.Core;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure tests for LawStatusFormat (T-04 HUD law-status chip copy, visibility, tone, timers).</summary>
    [TestFixture]
    public class LawStatusFormatTests
    {
        private static BalanceConfig Cfg()
        {
            return new BalanceConfig();   // ticksPerHour 1, hoursPerDay 24
        }

        private static string Chip(string state, int heat = 0, long wantedUntil = 0, long jailedUntil = 0, long tick = 10, BalanceConfig cfg = null)
        {
            return LawStatusFormat.ChipText(state, heat, wantedUntil, jailedUntil, tick, cfg ?? Cfg());
        }

        [Test]
        public void Chip_ClearBelowThreshold_ReadsClearAndHeat()
        {
            Assert.AreEqual("CLEAR · Heat 12", Chip(InvestigationStates.Clear, 12));
            Assert.AreEqual("CLEAR · Heat 0", Chip(InvestigationStates.Clear, 0));
            Assert.AreEqual("CLEAR · Heat 24", Chip(InvestigationStates.Clear, 24));
        }

        [Test]
        public void Chip_ClearAtOrAboveThreshold_ReadsHeatOnly()
        {
            Assert.AreEqual("Heat 25", Chip(InvestigationStates.Clear, 25));
            Assert.AreEqual("Heat 34", Chip(InvestigationStates.Clear, 34));
            Assert.AreEqual("Heat 100", Chip(InvestigationStates.Clear, 500), "heat clamps to 100");
            Assert.AreEqual("CLEAR · Heat 0", Chip(InvestigationStates.Clear, -9), "negative heat clamps to 0");
        }

        [Test]
        public void Chip_Investigating_ShowsHeat()
        {
            Assert.AreEqual("INVESTIGATING · Heat 34", Chip(InvestigationStates.Investigating, 34));
            Assert.AreEqual("INVESTIGATING · Heat 0", Chip(InvestigationStates.Investigating, 0));
            Assert.AreEqual("INVESTIGATING · Heat 100", Chip(InvestigationStates.Investigating, 400));
        }

        [Test]
        public void Chip_Wanted_ShowsUntilHour()
        {
            // tick 10, warrant until tick 28 -> 28 % 24 = 04:00
            Assert.AreEqual("WANTED · until 04:00", Chip(InvestigationStates.Wanted, 55, 28, 0, 10));
            Assert.AreEqual("WANTED · until 00:00", Chip(InvestigationStates.Wanted, 55, 24, 0, 10));
            Assert.AreEqual("WANTED · until 19:00", Chip(InvestigationStates.Wanted, 55, 19 + 48, 0, 10), "hour wraps daily");
        }

        [Test]
        public void Chip_Wanted_NoExpiryOrExpired_IsBareLabel()
        {
            Assert.AreEqual("WANTED", Chip(InvestigationStates.Wanted, 55, 0, 0, 10), "no wantedUntilTick");
            Assert.AreEqual("WANTED", Chip(InvestigationStates.Wanted, 55, 10, 0, 10), "want ends now");
            Assert.AreEqual("WANTED", Chip(InvestigationStates.Wanted, 55, 9, 0, 10), "expired");
        }

        [Test]
        public void Chip_WantedDeadOrAlive_ShowsTicksLeft()
        {
            Assert.AreEqual("WANTED DEAD OR ALIVE · 6 h left", Chip(InvestigationStates.WantedDeadOrAlive, 85, 16, 0, 10));
            Assert.AreEqual("WANTED DEAD OR ALIVE · 24 h left", Chip(InvestigationStates.WantedDeadOrAlive, 85, 34, 0, 10));
            Assert.AreEqual("WANTED DEAD OR ALIVE", Chip(InvestigationStates.WantedDeadOrAlive, 85, 10, 0, 10), "expired");
            Assert.AreEqual("WANTED DEAD OR ALIVE", Chip(InvestigationStates.WantedDeadOrAlive, 85, 0, 0, 10));
        }

        [Test]
        public void Chip_UnderArrest_ShowsWakeHourAndLeft()
        {
            // tick 27, jail until tick 31 -> wake at 07:00 (31 % 24 = 7), 4 h left
            Assert.AreEqual("ARRESTED · wake at 07:00 (4 h)", Chip(InvestigationStates.UnderArrest, 10, 0, 31, 27));
            Assert.AreEqual("ARRESTED · wake at 15:00 (8 h)", Chip(InvestigationStates.UnderArrest, 10, 0, 15, 7), "tick 15 = 15:00, 8 ticks left");
        }

        [Test]
        public void Chip_UnderArrest_NotJailed_IsBareLabel()
        {
            Assert.AreEqual("ARRESTED", Chip(InvestigationStates.UnderArrest, 10, 0, 27, 27), "sentence over");
            Assert.AreEqual("ARRESTED", Chip(InvestigationStates.UnderArrest, 10, 0, 0, 27), "no sentence");
        }

        [Test]
        public void Chip_RunningJail_WithClearStateReadsArrested()
        {
            Assert.AreEqual("ARRESTED · wake at 07:00 (4 h)", Chip(InvestigationStates.Clear, 0, 0, 31, 27),
                "jailedUntilTick > tick reads as arrested even before the state id flips");
            Assert.AreEqual("CLEAR · Heat 5", Chip(InvestigationStates.Clear, 5, 0, 27, 27), "expired jail ignored");
        }

        [Test]
        public void Chip_HalfHourTicks_UseMinutes()
        {
            BalanceConfig cfg = new BalanceConfig();
            cfg.ticksPerHour = 4;   // 15-minute ticks
            Assert.AreEqual("WANTED DEAD OR ALIVE · 45 min left", Chip(InvestigationStates.WantedDeadOrAlive, 90, 10 + 3, 0, 10, cfg));
            Assert.AreEqual("WANTED DEAD OR ALIVE · 1 h 30 min left", Chip(InvestigationStates.WantedDeadOrAlive, 90, 10 + 6, 0, 10, cfg));
            Assert.AreEqual("WANTED DEAD OR ALIVE · 1 h left", Chip(InvestigationStates.WantedDeadOrAlive, 90, 10 + 4, 0, 10, cfg));
            Assert.AreEqual("WANTED · until 05:00", Chip(InvestigationStates.Wanted, 60, 4 * 5, 0, 4 * 4, cfg), "tick 20 = hour 5");
            Assert.AreEqual("ARRESTED · wake at 07:00 (2 h)", Chip(InvestigationStates.UnderArrest, 0, 0, 4 * 7, 4 * 5, cfg));
        }

        [Test]
        public void Chip_UnknownAndNullStateTreatedAsClear()
        {
            Assert.AreEqual("CLEAR · Heat 12", LawStatusFormat.ChipText(null, 12, 0, 0, 0, Cfg()));
            Assert.AreEqual("CLEAR · Heat 12", Chip("", 12));
            Assert.AreEqual("CLEAR · Heat 12", Chip("  bogus  ", 12));
            Assert.AreEqual("Heat 40", Chip("BOGUS", 40, 0, 0, 0), "case/unknown normalised to clear");
            Assert.AreEqual(InvestigationStates.Clear, LawStatusFormat.NormalizeState(null));
            Assert.AreEqual(InvestigationStates.Wanted, LawStatusFormat.NormalizeState("  WANTED "));
        }

        [Test]
        public void Chip_NullCfg_DefaultsToOneTickPerHour()
        {
            BalanceConfig cfg = new BalanceConfig();
            cfg.ticksPerHour = 4;
            string withCfg = LawStatusFormat.ChipText(InvestigationStates.WantedDeadOrAlive, 90, 16, 0, 10, cfg);
            string noCfg = LawStatusFormat.ChipText(InvestigationStates.WantedDeadOrAlive, 90, 16, 0, 10, null);
            Assert.AreEqual("WANTED DEAD OR ALIVE · 6 h left", noCfg, "null cfg -> 1 tick = 1 h");
            Assert.AreEqual("WANTED DEAD OR ALIVE · 1 h 30 min left", withCfg);
            Assert.AreEqual("07:00", LawStatusFormat.HourClock(31, null));
            Assert.AreEqual("05:00", LawStatusFormat.HourClock(4 * 5, cfg));
        }

        [Test]
        public void Visible_ClearOnlyAtHeatThreshold()
        {
            Assert.IsFalse(LawStatusFormat.Visible(InvestigationStates.Clear, 0));
            Assert.IsFalse(LawStatusFormat.Visible(InvestigationStates.Clear, 24));
            Assert.IsTrue(LawStatusFormat.Visible(InvestigationStates.Clear, 25));
            Assert.IsTrue(LawStatusFormat.Visible(InvestigationStates.Clear, 100));
            Assert.IsFalse(LawStatusFormat.Visible(null, 10));
            Assert.IsTrue(LawStatusFormat.Visible(null, 30), "null state normalised to clear");
            Assert.IsFalse(LawStatusFormat.Visible("bogus", 5));
            Assert.AreEqual(25, LawStatusFormat.ClearHeatThreshold);
        }

        [Test]
        public void Visible_ChasingStatesAlwaysShown()
        {
            Assert.IsTrue(LawStatusFormat.Visible(InvestigationStates.Investigating, 0));
            Assert.IsTrue(LawStatusFormat.Visible(InvestigationStates.Wanted, 0));
            Assert.IsTrue(LawStatusFormat.Visible(InvestigationStates.WantedDeadOrAlive, 0));
            Assert.IsTrue(LawStatusFormat.Visible(InvestigationStates.UnderArrest, 0));
        }

        [Test]
        public void Visible_JailOverload()
        {
            Assert.IsTrue(LawStatusFormat.Visible(InvestigationStates.Clear, 0, 20, 10), "jailed at tick 10 until 20 -> visible");
            Assert.IsFalse(LawStatusFormat.Visible(InvestigationStates.Clear, 0, 10, 10), "sentence ends now -> hidden (clear heat 0)");
            Assert.IsFalse(LawStatusFormat.Visible(InvestigationStates.Clear, 0, 9, 10), "expired sentence -> hidden");
            Assert.IsTrue(LawStatusFormat.Visible(InvestigationStates.Wanted, 0, 9, 10), "state visible anyway");
        }

        [Test]
        public void ToneFor_AllStates()
        {
            Assert.AreEqual(LawChipTone.Muted, LawStatusFormat.ToneFor(InvestigationStates.Clear));
            Assert.AreEqual(LawChipTone.Muted, LawStatusFormat.ToneFor(null));
            Assert.AreEqual(LawChipTone.Muted, LawStatusFormat.ToneFor("bogus"));
            Assert.AreEqual(LawChipTone.Amber, LawStatusFormat.ToneFor(InvestigationStates.Investigating));
            Assert.AreEqual(LawChipTone.Amber, LawStatusFormat.ToneFor(InvestigationStates.Wanted));
            Assert.AreEqual(LawChipTone.Red, LawStatusFormat.ToneFor(InvestigationStates.WantedDeadOrAlive));
            Assert.AreEqual(LawChipTone.Red, LawStatusFormat.ToneFor(InvestigationStates.UnderArrest));
        }

        [Test]
        public void ToneFor_JailOverloadIsRed()
        {
            Assert.AreEqual(LawChipTone.Red, LawStatusFormat.ToneFor(InvestigationStates.Clear, 20, 10), "running sentence -> red");
            Assert.AreEqual(LawChipTone.Muted, LawStatusFormat.ToneFor(InvestigationStates.Clear, 10, 10), "sentence over -> state tone");
            Assert.AreEqual(LawChipTone.Amber, LawStatusFormat.ToneFor(InvestigationStates.Investigating, 10, 10));
            Assert.AreEqual(LawChipTone.Amber, LawStatusFormat.ToneFor(InvestigationStates.Wanted, 20, 10), "a wanted warrant outranks a stale jail field");
            Assert.AreEqual(LawChipTone.Red, LawStatusFormat.ToneFor(InvestigationStates.Investigating, 20, 10), "investigating + jail -> red");
        }

        [Test]
        public void TimeLeftText_HoursAndMinutes()
        {
            BalanceConfig h = new BalanceConfig();
            Assert.AreEqual("0 h", LawStatusFormat.TimeLeftText(0, h));
            Assert.AreEqual("0 h", LawStatusFormat.TimeLeftText(-5, h));
            Assert.AreEqual("1 h", LawStatusFormat.TimeLeftText(1, h));
            Assert.AreEqual("4 h", LawStatusFormat.TimeLeftText(4, h));
            Assert.AreEqual("24 h", LawStatusFormat.TimeLeftText(24, h));
            Assert.AreEqual("3 h", LawStatusFormat.TimeLeftText(3, null), "null cfg -> 1 tick/hour");
            BalanceConfig q = new BalanceConfig();
            q.ticksPerHour = 4;
            Assert.AreEqual("0 h", LawStatusFormat.TimeLeftText(0, q));
            Assert.AreEqual("15 min", LawStatusFormat.TimeLeftText(1, q));
            Assert.AreEqual("45 min", LawStatusFormat.TimeLeftText(3, q));
            Assert.AreEqual("1 h", LawStatusFormat.TimeLeftText(4, q));
            Assert.AreEqual("1 h 15 min", LawStatusFormat.TimeLeftText(5, q));
            Assert.AreEqual("2 h 30 min", LawStatusFormat.TimeLeftText(10, q));
        }

        [Test]
        public void WakeLine_JailedAndFree()
        {
            BalanceConfig cfg = Cfg();
            Assert.AreEqual("You wake at 07:00 — 4 h left", LawStatusFormat.WakeLine(27, 31, cfg));
            Assert.AreEqual("You wake at 07:00 — 8 h left", LawStatusFormat.WakeLine(23, 31, cfg));
            Assert.AreEqual("", LawStatusFormat.WakeLine(31, 31, cfg), "sentence over");
            Assert.AreEqual("", LawStatusFormat.WakeLine(32, 31, cfg));
            Assert.AreEqual("", LawStatusFormat.WakeLine(0, 0, cfg));
            Assert.AreEqual("You wake at 07:00 — 4 h left", LawStatusFormat.WakeLine(27, 31, null), "null cfg safe");
        }

        [Test]
        public void IconIdFor_States()
        {
            Assert.AreEqual("wanted", LawStatusFormat.IconIdFor(InvestigationStates.Wanted));
            Assert.AreEqual("wanted_dead_or_alive", LawStatusFormat.IconIdFor(InvestigationStates.WantedDeadOrAlive));
            Assert.AreEqual("jail", LawStatusFormat.IconIdFor(InvestigationStates.UnderArrest));
            Assert.AreEqual("heat", LawStatusFormat.IconIdFor(InvestigationStates.Investigating));
            Assert.AreEqual("heat", LawStatusFormat.IconIdFor(InvestigationStates.Clear));
            Assert.AreEqual("heat", LawStatusFormat.IconIdFor(null));
        }

        [Test]
        public void ChipAndWake_NeverLongerThan40()
        {
            BalanceConfig cfg = Cfg();
            string[] states = { InvestigationStates.Clear, InvestigationStates.Investigating, InvestigationStates.Wanted, InvestigationStates.WantedDeadOrAlive, InvestigationStates.UnderArrest, "bogus", null };
            for (int i = 0; i < states.Length; i++)
            {
                string line = LawStatusFormat.ChipText(states[i], 100, 123456, 987654, 1, cfg);
                Assert.IsTrue(line.Length <= 40, states[i] + ": " + line + " (" + line.Length + ")");
            }
            string wake = LawStatusFormat.WakeLine(0, 100000000000000L, cfg);
            Assert.IsTrue(wake.Length <= 40, wake + " (" + wake.Length + ")");
            Assert.IsTrue(wake.EndsWith("…", System.StringComparison.Ordinal), wake);
            Assert.AreEqual(40, LawStatusFormat.MaxChipLength);
            Assert.AreEqual(40, LawStatusFormat.MaxWakeLength);
            Assert.AreEqual("abcd…", LawStatusFormat.Clip("abcdef", 5));
            Assert.AreEqual("", LawStatusFormat.Clip(null, 5));
        }

        [Test]
        public void EffectiveState_JailOnlyOverridesNonWanted()
        {
            Assert.AreEqual(InvestigationStates.UnderArrest, LawStatusFormat.EffectiveState(InvestigationStates.Clear, 20, 10));
            Assert.AreEqual(InvestigationStates.UnderArrest, LawStatusFormat.EffectiveState(InvestigationStates.Investigating, 20, 10));
            Assert.AreEqual(InvestigationStates.Wanted, LawStatusFormat.EffectiveState(InvestigationStates.Wanted, 20, 10));
            Assert.AreEqual(InvestigationStates.WantedDeadOrAlive, LawStatusFormat.EffectiveState(InvestigationStates.WantedDeadOrAlive, 20, 10));
            Assert.AreEqual(InvestigationStates.Clear, LawStatusFormat.EffectiveState(InvestigationStates.Clear, 10, 10));
        }
    }
}
#endif
