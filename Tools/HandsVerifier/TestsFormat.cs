using System;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.Gameplay.WorldUI;
using Underlord.UI;

namespace Underlord.HandsVerifier
{
    public static partial class Tests
    {
        // =================================================================== HandsPromptFormat (pure copy)

        private static void HandsFormat_TrashStrings_Table()
        {
            Check.Equal("Recycle the trash", HandsPromptFormat.TrashCollectPrompt, "trash collect prompt");
            Check.Equal("Nothing to collect \u2014 yard clean.", HandsPromptFormat.TrashEmpty, "trash empty line (§5 #7)");
            Check.Equal("Trash Collector", HandsPromptFormat.TrashTitle, "trash title");

            Check.Equal("0 bags", HandsPromptFormat.Bags(0), "bags 0");
            Check.Equal("1 bag", HandsPromptFormat.Bags(1), "bags 1 singular");
            Check.Equal("3 bags", HandsPromptFormat.Bags(3), "bags 3");
            Check.Equal("50 bags", HandsPromptFormat.Bags(50), "bags 50");
            Check.Equal("0 bags", HandsPromptFormat.Bags(-2), "negative bags clamp");

            Check.Equal("$24", HandsPromptFormat.Money(24), "money 24");
            Check.Equal("$0", HandsPromptFormat.Money(0), "money 0");
            Check.Equal("$0", HandsPromptFormat.Money(-3), "negative money clamps to $0");
            Check.Equal("$1,234", HandsPromptFormat.Money(1234), "money thousands separator");

            Check.Equal("Trash Collector \u2014 6 bags \u00B7 $24", HandsPromptFormat.TrashPreview("Trash Collector", 6, 24), "preview 6 bags");
            Check.Equal("Trash Collector \u2014 1 bag \u00B7 $4", HandsPromptFormat.TrashPreview("", 1, 4), "preview 1 bag + default title");
            Check.Equal("Trash Collector \u2014 yard clean", HandsPromptFormat.TrashPreview("Trash Collector", 0, 0), "preview empty");
            Check.Equal("Yard Bags \u2014 50 bags \u00B7 $200", HandsPromptFormat.TrashPreview("Yard Bags", 50, 200), "preview custom title + 50 bags");
            Check.Equal("Trash Collector \u2014 yard clean", HandsPromptFormat.TrashPreview(null, -1, -5), "preview negative bags -> yard clean");
            Check.Equal("Trash Collector \u2014 2 bags \u00B7 $0", HandsPromptFormat.TrashPreview(null, 2, -5), "preview negative payout clamps to $0");
        }

        private static void HandsFormat_StashStrings_Table()
        {
            Check.Equal("Stash Locker", HandsPromptFormat.StashTitle("locker"), "title locker");
            Check.Equal("Room Stash", HandsPromptFormat.StashTitle("room"), "title room");
            Check.Equal("Trunk", HandsPromptFormat.StashTitle("trunk"), "title trunk");
            Check.Equal("Warehouse Stash", HandsPromptFormat.StashTitle("warehouse"), "title warehouse");
            Check.Equal("Stash", HandsPromptFormat.StashTitle("crate"), "title unknown kind");
            Check.Equal("Stash", HandsPromptFormat.StashTitle(""), "title empty kind");
            Check.Equal("Stash", HandsPromptFormat.StashTitle(null), "title null kind");

            Check.Equal("Open the stash locker", HandsPromptFormat.StashOpenPrompt("locker"), "open locker");
            Check.Equal("Open the room stash", HandsPromptFormat.StashOpenPrompt("room"), "open room");
            Check.Equal("Open the trunk", HandsPromptFormat.StashOpenPrompt("trunk"), "open trunk");
            Check.Equal("Open the warehouse stash", HandsPromptFormat.StashOpenPrompt("warehouse"), "open warehouse");
            Check.Equal("Open the stash", HandsPromptFormat.StashOpenPrompt("crate"), "open unknown kind");
            Check.Equal("Open the stash", HandsPromptFormat.StashOpenPrompt(null), "open null kind");

            Check.Equal("Stash Locker \u2014 12/24", HandsPromptFormat.StashStatus("locker", 12, 24), "status locker");
            Check.Equal("Room Stash \u2014 0/12", HandsPromptFormat.StashStatus("room", 0, 12), "status room");
            Check.Equal("Trunk \u2014 4/40", HandsPromptFormat.StashStatus("trunk", 4, 40), "status trunk");
            Check.Equal("Warehouse Stash \u2014 180/200", HandsPromptFormat.StashStatus("warehouse", 180, 200), "status warehouse");
            Check.Equal("Stash Locker \u2014 0/24", HandsPromptFormat.StashStatus("locker", -5, 24), "status negative count clamp");
            Check.Equal("Stash Locker \u2014 3/0", HandsPromptFormat.StashStatus("locker", 3, -1), "status negative capacity clamp");

            Check.Equal("Open the stash locker", HandsPromptFormat.StashPrompt("locker", false, 0, 0), "prompt missing stash -> open");
            Check.Equal("Stash Locker \u2014 12/24", HandsPromptFormat.StashPrompt("locker", true, 12, 24), "prompt existing stash -> status");
            Check.Equal("Stash Locker \u2014 24/24", HandsPromptFormat.StashPrompt("locker", true, 24, 24), "prompt full stash -> status");

            Check.Equal("stash 'stash_1' holds 'herb'", HandsPromptFormat.StashHolds("stash_1", "herb"), "stash holds text");
            Check.Equal("stash '' holds ''", HandsPromptFormat.StashHolds(null, null), "stash holds null safe");
            Check.Equal("Stash full \u2014 sell, move, or upgrade.", HandsPromptFormat.StashFull, "stash full copy (§5 #6)");
            Check.Equal("Nothing in the crate to stash.", HandsPromptFormat.StashNothingToDeposit, "nothing to deposit copy");
            Check.Equal("The stash is empty.", HandsPromptFormat.StashEmpty, "stash empty copy");
        }

        private static void HandsFormat_Hours_Shop_Warehouse_Table()
        {
            Check.Equal("00:00", HandsPromptFormat.HourClock(0), "hour 0");
            Check.Equal("07:00", HandsPromptFormat.HourClock(7), "hour 7");
            Check.Equal("08:00", HandsPromptFormat.HourClock(8), "hour 8");
            Check.Equal("18:00", HandsPromptFormat.HourClock(18), "hour 18");
            Check.Equal("21:00", HandsPromptFormat.HourClock(21), "hour 21");
            Check.Equal("23:00", HandsPromptFormat.HourClock(23), "hour 23");
            Check.Equal("00:00", HandsPromptFormat.HourClock(24), "hour 24 wraps to 00:00");
            Check.Equal("23:00", HandsPromptFormat.HourClock(-1), "negative hour wraps to 23:00");

            Check.Equal("Shop closed \u2014 opens 08:00", HandsPromptFormat.ShopClosed(8), "shop closed 08:00");
            Check.Equal("Shop closed \u2014 opens 09:00", HandsPromptFormat.ShopClosed(9), "shop closed 09:00 (config hour)");
            Check.Equal("Shops are shut \u2014 open 08:00 to 18:00.", HandsPromptFormat.ShopShut(8, 18), "shop shut refusal (§5 #4)");
            Check.Equal("Shops are shut \u2014 open 10:00 to 20:00.", HandsPromptFormat.ShopShut(10, 20), "shop shut refusal custom hours");
            Check.Equal("Warehouse closed \u2014 opens 18:00", HandsPromptFormat.WarehouseClosed(18), "warehouse closed");
            Check.Equal("The warehouse is open 18:00 to 21:00.", HandsPromptFormat.WarehouseShut(18, 21), "warehouse shut refusal (§5 #4)");
        }

        private static void HandsFormat_LabelParity_WorldLabelPresets_Hands()
        {
            // The formatter titles must equal the WorldLabelPresets.Hands(key) titles (single copy home).
            Check.Equal(WorldLabelPresets.Hands("trash_collector").Title, HandsPromptFormat.TrashTitle, "trash title parity");
            Check.Equal(WorldLabelPresets.Hands("stash_locker").Title, HandsPromptFormat.StashTitle("locker"), "locker title parity");
            Check.Equal(WorldLabelPresets.Hands("room_stash").Title, HandsPromptFormat.StashTitle("room"), "room title parity");
            Check.Equal(WorldLabelPresets.Hands("trunk").Title, HandsPromptFormat.StashTitle("trunk"), "trunk title parity");
            Check.Equal(WorldLabelPresets.Hands("warehouse_stash").Title, HandsPromptFormat.StashTitle("warehouse"), "warehouse title parity");
            Check.Equal("Trash Collector", HandsPromptFormat.TrashTitle, "preset title Trash Collector");
            Check.Equal("Stash Locker", HandsPromptFormat.StashTitle("locker"), "preset title Stash Locker");
            Check.Equal("Room Stash", HandsPromptFormat.StashTitle("room"), "preset title Room Stash");
            Check.Equal("Trunk", HandsPromptFormat.StashTitle("trunk"), "preset title Trunk");
            Check.Equal("Warehouse Stash", HandsPromptFormat.StashTitle("warehouse"), "preset title Warehouse Stash");
        }

        // =================================================================== HudFormat day-clock suffix

        private static void HudFormat_DayClockWithPhase_Table()
        {
            BalanceConfig cfg = new BalanceConfig();
            // DayClock itself is unchanged (existing HUD tests / phone header).
            Check.Equal("Day 1 \u00B7 07:00", HudFormat.DayClock(7, cfg), "DayClock unchanged");
            Check.Equal("Day 2 \u00B7 07:00", HudFormat.DayClock(31, cfg), "DayClock unchanged day 2");

            // hands-loop §1.2 / §5 #1: Day 3 · 14:00 — Day · shops open (Locked uses the brief's "Locked · go to bed").
            Check.Equal("Day 1 \u00B7 07:00 \u2014 Morning \u00B7 shops open at 08:00", HudFormat.DayClockWithPhase(7, cfg), "07:00 Morning");
            Check.Equal("Day 1 \u00B7 08:00 \u2014 Day \u00B7 shops open", HudFormat.DayClockWithPhase(8, cfg), "08:00 Day");
            Check.Equal("Day 1 \u00B7 14:00 \u2014 Day \u00B7 shops open", HudFormat.DayClockWithPhase(14, cfg), "14:00 Day");
            Check.Equal("Day 1 \u00B7 17:00 \u2014 Day \u00B7 shops open", HudFormat.DayClockWithPhase(17, cfg), "17:00 Day");
            Check.Equal("Day 1 \u00B7 18:00 \u2014 Dusk \u00B7 warehouse open", HudFormat.DayClockWithPhase(18, cfg), "18:00 Dusk");
            Check.Equal("Day 1 \u00B7 20:00 \u2014 Dusk \u00B7 warehouse open", HudFormat.DayClockWithPhase(20, cfg), "20:00 Dusk");
            Check.Equal("Day 1 \u00B7 21:00 \u2014 Curfew \u00B7 shops shut", HudFormat.DayClockWithPhase(21, cfg), "21:00 Curfew");
            Check.Equal("Day 1 \u00B7 23:00 \u2014 Curfew \u00B7 shops shut", HudFormat.DayClockWithPhase(23, cfg), "23:00 Curfew");
            Check.Equal("Day 2 \u00B7 00:00 \u2014 Curfew \u00B7 shops shut", HudFormat.DayClockWithPhase(24, cfg), "Day 2 00:00 Curfew");
            Check.Equal("Day 2 \u00B7 03:00 \u2014 Curfew \u00B7 shops shut", HudFormat.DayClockWithPhase(27, cfg), "Day 2 03:00 Curfew");
            Check.Equal("Day 2 \u00B7 04:00 \u2014 Locked \u00B7 go to bed", HudFormat.DayClockWithPhase(28, cfg), "Day 2 04:00 Locked");
            Check.Equal("Day 2 \u00B7 06:00 \u2014 Locked \u00B7 go to bed", HudFormat.DayClockWithPhase(30, cfg), "Day 2 06:00 Locked");
            Check.Equal("Day 2 \u00B7 07:00 \u2014 Morning \u00B7 shops open at 08:00", HudFormat.DayClockWithPhase(31, cfg), "Day 2 07:00 Morning");
            Check.Equal("Day 2 \u00B7 08:00 \u2014 Day \u00B7 shops open", HudFormat.DayClockWithPhase(32, cfg), "Day 2 08:00 Day");

            Check.Equal("Day \u00B7 shops open", HudFormat.PhaseHint(8, cfg), "PhaseHint Day");
            Check.Equal("Curfew \u00B7 shops shut", HudFormat.PhaseHint(21, cfg), "PhaseHint Curfew");
            Check.Equal("Locked \u00B7 go to bed", HudFormat.PhaseHint(28, cfg), "PhaseHint Locked");
            Check.Equal("Dusk \u00B7 warehouse open", HudFormat.PhaseHint(18, cfg), "PhaseHint Dusk");
            Check.Equal("Morning \u00B7 shops open at 08:00", HudFormat.PhaseHint(7, cfg), "PhaseHint Morning");
            Check.Equal(" \u2014 ", HudFormat.PhaseSeparator, "PhaseSeparator em dash");
            Check.Equal("08:00", HudFormat.HourClock(8), "HudFormat.HourClock 8");
            Check.Equal("18:00", HudFormat.HourClock(18), "HudFormat.HourClock 18");
        }

        private static void HudFormat_PhaseHint_CustomHours_And_NullCfg()
        {
            BalanceConfig cfg = new BalanceConfig();
            cfg.wakeHour = 6;
            cfg.shopsOpenHour = 9;
            cfg.shopsCloseHour = 20;
            cfg.warehouseOpenHour = 20;
            cfg.curfewHour = 22;
            cfg.clockLockHour = 2;
            Check.Equal("Day 1 \u00B7 06:00 \u2014 Morning \u00B7 shops open at 09:00", HudFormat.DayClockWithPhase(6, cfg), "custom Morning 06:00 opens at 09:00");
            Check.Equal("Day 1 \u00B7 08:00 \u2014 Morning \u00B7 shops open at 09:00", HudFormat.DayClockWithPhase(8, cfg), "custom 08:00 still Morning");
            Check.Equal("Day 1 \u00B7 09:00 \u2014 Day \u00B7 shops open", HudFormat.DayClockWithPhase(9, cfg), "custom 09:00 Day");
            Check.Equal("Day 1 \u00B7 19:00 \u2014 Day \u00B7 shops open", HudFormat.DayClockWithPhase(19, cfg), "custom 19:00 Day");
            Check.Equal("Day 1 \u00B7 20:00 \u2014 Dusk \u00B7 warehouse open", HudFormat.DayClockWithPhase(20, cfg), "custom 20:00 Dusk");
            Check.Equal("Day 1 \u00B7 21:00 \u2014 Dusk \u00B7 warehouse open", HudFormat.DayClockWithPhase(21, cfg), "custom 21:00 Dusk");
            Check.Equal("Day 1 \u00B7 22:00 \u2014 Curfew \u00B7 shops shut", HudFormat.DayClockWithPhase(22, cfg), "custom 22:00 Curfew");
            Check.Equal("Day 1 \u00B7 01:00 \u2014 Curfew \u00B7 shops shut", HudFormat.DayClockWithPhase(1, cfg), "custom 01:00 Curfew");
            Check.Equal("Day 1 \u00B7 02:00 \u2014 Locked \u00B7 go to bed", HudFormat.DayClockWithPhase(2, cfg), "custom 02:00 Locked");
            Check.Equal("Day 1 \u00B7 05:00 \u2014 Locked \u00B7 go to bed", HudFormat.DayClockWithPhase(5, cfg), "custom 05:00 Locked");

            Check.Throws<ArgumentNullException>(delegate { HudFormat.PhaseHint(7, null); }, "PhaseHint null cfg throws");
            Check.Throws<ArgumentNullException>(delegate { HudFormat.DayClockWithPhase(7, null); }, "DayClockWithPhase null cfg throws");
        }

        private static void WorldCycleHud_PhaseLineFor_Table()
        {
            Check.Equal("LOCKED \u00B7 SLEEP \u2014 go to bed", WorldCycleHud.LockedPhaseLine, "LockedPhaseLine copy");
            Check.Equal(26, WorldCycleHud.LockedPhaseLine.Length, "LockedPhaseLine length 26 (hands-loop §5 #2)");
            Check.Equal(14, "PAUSED \u00B7 SLEEP".Length, "PAUSED · SLEEP length 14 (hands-loop §5 #2)");
            Check.Equal(WorldCycleHud.LockedPhaseLine, WorldCycleHud.PhaseLineFor(14, true, 42), "locked -> LOCKED line (day hour)");
            Check.Equal(WorldCycleHud.LockedPhaseLine, WorldCycleHud.PhaseLineFor(2, true, 0), "locked -> LOCKED line (night hour)");
            Check.Equal(WorldCycleHud.LockedPhaseLine, WorldCycleHud.PhaseLineFor(4, true, -5), "locked -> LOCKED line (negative left)");
            Check.Equal("Day \u00B7 42s left", WorldCycleHud.PhaseLineFor(14, false, 42), "running Day");
            Check.Equal("Dusk \u00B7 42s left", WorldCycleHud.PhaseLineFor(19, false, 42), "running Dusk");
            Check.Equal("Night \u00B7 42s left", WorldCycleHud.PhaseLineFor(2, false, 42), "running Night");
            Check.Equal("Dawn \u00B7 16s left", WorldCycleHud.PhaseLineFor(7, false, 16), "running Dawn");
            Check.Equal("Night \u00B7 0s left", WorldCycleHud.PhaseLineFor(22, false, 0), "running Night 0s");
            Check.Equal("Day \u00B7 0s left", WorldCycleHud.PhaseLineFor(14, false, -3), "negative seconds clamp to 0");
            Check.Equal("Day", WorldCycleHud.PhaseNameForHour(14), "PhaseNameForHour Day unchanged");
            Check.Equal("Night", WorldCycleHud.PhaseNameForHour(2), "PhaseNameForHour Night unchanged");
            Check.Equal("Dawn", WorldCycleHud.PhaseNameForHour(7), "PhaseNameForHour Dawn unchanged");
            Check.Equal("Dusk", WorldCycleHud.PhaseNameForHour(18), "PhaseNameForHour Dusk unchanged");
            Check.Equal(42, WorldCycleHud.SecondsLeft(60f, 0.3f), "SecondsLeft unchanged");
            Check.Equal(0, WorldCycleHud.SecondsLeft(0f, 0.5f), "SecondsLeft no cycle");
        }

        private static void HudController_UsesDayClockWithPhase_SourceCheck()
        {
            string src = ReadSource("UI/HudController.cs");
            Check.True(src.Contains("HudFormat.DayClockWithPhase(tick, config)"), "HudController.SetTime uses HudFormat.DayClockWithPhase for HUD_DayClock_Text");
            Check.False(src.Contains("dayClockText.text = HudFormat.DayClock(tick, config)"), "HudController no longer writes the bare DayClock to HUD_DayClock_Text");
            Check.True(src.Contains("HudFormat.PhaseLabel(tick, config)"), "phaseText stays the Day/Night label");
        }
    }
}
