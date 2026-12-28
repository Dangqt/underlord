using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// HARNESS STUB of the real storage screen (Scripts/UI/ContainerScreenUI.cs is NOT compiled
    /// into HandsVerifier — it needs the full UnityEngine.UI / EventSystems surface). Same full
    /// type name + the public bool OpenForContainer(string) method that StashContainerInteractable
    /// invokes by reflection (UL.Gameplay cannot reference UL.UI), so the hook can be tested live.
    /// </summary>
    public sealed class ContainerScreenUI : MonoBehaviour
    {
        public readonly List<string> OpenedContainers = new List<string>();
        public bool ReturnValue = true;

        public bool OpenForContainer(string containerId)
        {
            OpenedContainers.Add(containerId ?? "");
            return ReturnValue;
        }
    }
}

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// UI Phase 1 — Container / Storage screen: pure ContainerScreenFormat copy + view-models,
    /// pure ContainerScreenState machine, and ContainerScreenActions against the REAL Core
    /// (NewGame -> TryAddBottle / AddProductUnits / TryCreateContainer -> quick-move both ways,
    /// partial moves, refusals, split 10 -> 5 + 5 in hotbar and container), plus the additive
    /// StashContainerInteractable screen hook (reflection) and legacy fallback.
    /// </summary>
    public static partial class Tests
    {
        public static IEnumerable<KeyValuePair<string, Action>> ContainerScreenTests()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            l.Add(T("ContainerFormat_KindTitleHeader_TierLabels", ContainerFormat_KindTitleHeader_TierLabels));
            l.Add(T("ContainerFormat_SlotViews_Grids_Padding_Locked_Types", ContainerFormat_SlotViews_Grids_Padding_Locked_Types));
            l.Add(T("ContainerFormat_Detail_SplitLine_Hints_Feedback_48Cap", ContainerFormat_Detail_SplitLine_Hints_Feedback_48Cap));
            l.Add(T("ContainerFormat_KeyAction_Table_And_NullSafety", ContainerFormat_KeyAction_Table_And_NullSafety));
            l.Add(T("ContainerState_Machine_OpenSelectMoveSwapClose_Feedback", ContainerState_Machine_OpenSelectMoveSwapClose_Feedback));
            l.Add(T("ContainerActions_RealCore_QuickMoveHotbarToContainer_AndBack", ContainerActions_RealCore_QuickMoveHotbarToContainer_AndBack));
            l.Add(T("ContainerActions_RealCore_PartialMoves_LeaveRemainder_BothWays", ContainerActions_RealCore_PartialMoves_LeaveRemainder_BothWays));
            l.Add(T("ContainerActions_RealCore_Refusals_NoRoom_StackFull_LockedSlot", ContainerActions_RealCore_Refusals_NoRoom_StackFull_LockedSlot));
            l.Add(T("ContainerActions_RealCore_HotbarFull_Refusals_NewKey_And_SameKey", ContainerActions_RealCore_HotbarFull_Refusals_NewKey_And_SameKey));
            l.Add(T("ContainerActions_RealCore_SplitHotbar_10_To_5_And_5_Refusals", ContainerActions_RealCore_SplitHotbar_10_To_5_And_5_Refusals));
            l.Add(T("ContainerActions_RealCore_SplitContainer_10_To_5_And_5_ThenMoveBack", ContainerActions_RealCore_SplitContainer_10_To_5_And_5_ThenMoveBack));
            l.Add(T("ContainerActions_NoGame_NullContainer_Helpers", ContainerActions_NoGame_NullContainer_Helpers));
            l.Add(T("ContainerScreen_StashHook_Reflection_Open_LegacyFallback", ContainerScreen_StashHook_Reflection_Open_LegacyFallback));
            l.Add(T("ContainerScreen_RowViews_FromRealInputs_HotbarAndContainer", ContainerScreen_RowViews_FromRealInputs_HotbarAndContainer));
            l.Add(T("ContainerScreen_Static_SourceGuards", ContainerScreen_Static_SourceGuards));
            return l;
        }

        // ------------------------------------------------------------------ format (pure copy)

        private static void ContainerFormat_KindTitleHeader_TierLabels()
        {
            Check.Equal("Hotbar", ContainerScreenFormat.KindName("hotbar"), "KindName hotbar");
            Check.Equal("Crate", ContainerScreenFormat.KindName("crate"), "KindName crate");
            Check.Equal("Rack", ContainerScreenFormat.KindName("rack"), "KindName rack");
            Check.Equal("Safe", ContainerScreenFormat.KindName("safe"), "KindName safe");
            Check.Equal("Trunk", ContainerScreenFormat.KindName("trunk"), "KindName trunk");
            Check.Equal("Dealer Pouch", ContainerScreenFormat.KindName("dealer"), "KindName dealer");
            Check.Equal("Pallet", ContainerScreenFormat.KindName("pallet"), "KindName pallet");
            Check.Equal("Storage", ContainerScreenFormat.KindName("mystery"), "KindName unknown");
            Check.Equal("Storage", ContainerScreenFormat.KindName(null), "KindName null");

            Check.Equal("STORAGE", ContainerScreenFormat.ScreenTitle("mystery"), "ScreenTitle unknown -> STORAGE");
            Check.Equal("TRUNK", ContainerScreenFormat.ScreenTitle("trunk"), "ScreenTitle trunk");
            Check.Equal("SAFE", ContainerScreenFormat.ScreenTitle("safe"), "ScreenTitle safe");
            Check.Equal("RACK", ContainerScreenFormat.ScreenTitle("rack"), "ScreenTitle rack");
            Check.Equal("DEALER POUCH", ContainerScreenFormat.ScreenTitle("dealer"), "ScreenTitle dealer pouch");
            Check.Equal("PALLET", ContainerScreenFormat.ScreenTitle("pallet"), "ScreenTitle pallet");
            Check.Equal("STORAGE", ContainerScreenFormat.ScreenTitle(null), "ScreenTitle null");

            Check.Equal("Trunk \u00B7 6 / 24 packs", ContainerScreenFormat.Header("trunk", 6, 24, 0), "Header no slots");
            Check.Equal("Trunk \u00B7 6 / 24 packs \u00B7 16 slots", ContainerScreenFormat.Header("trunk", 6, 24, 16), "Header with slots");
            Check.Equal("Dealer Pouch \u00B7 0 / 0 packs", ContainerScreenFormat.Header("dealer", -3, -9, 0), "Header clamps negatives");
            Check.True(ContainerScreenFormat.Header("trunk", 6, 24, 16).Length <= 64, "Header fits a line");

            Check.Equal("Loose", ContainerScreenFormat.TierLabel("loose"), "TierLabel loose");
            Check.Equal("Baggie", ContainerScreenFormat.TierLabel("baggie"), "TierLabel baggie");
            Check.Equal("Jar", ContainerScreenFormat.TierLabel("jar"), "TierLabel jar");
            Check.Equal("Brick", ContainerScreenFormat.TierLabel("brick"), "TierLabel brick");
            Check.Equal("Loose", ContainerScreenFormat.TierLabel(""), "TierLabel empty -> Loose");
            Check.Equal("Loose", ContainerScreenFormat.TierLabel(null), "TierLabel null -> Loose");

            Check.Equal(1, ContainerScreenFormat.UnitsPerPack("loose"), "UnitsPerPack loose");
            Check.Equal(1, ContainerScreenFormat.UnitsPerPack("baggie"), "UnitsPerPack baggie");
            Check.Equal(5, ContainerScreenFormat.UnitsPerPack("jar"), "UnitsPerPack jar");
            Check.Equal(20, ContainerScreenFormat.UnitsPerPack("brick"), "UnitsPerPack brick");
            Check.Equal(1, ContainerScreenFormat.UnitsPerPack(null), "UnitsPerPack null -> 1");

            Check.Equal("Loose \u00B7 Q100 \u00B7 \u00D76", ContainerScreenFormat.SlotSubtitle("loose", 100, 6), "SlotSubtitle loose");
            Check.Equal("Jar \u00B7 Q80 \u00B7 \u00D71", ContainerScreenFormat.SlotSubtitle("jar", 80, 1), "SlotSubtitle jar");
            Check.Equal("\u00D76", ContainerScreenFormat.CountText(6), "CountText");
            Check.Equal("", ContainerScreenFormat.CountText(0), "CountText 0 is empty");
            Check.Equal("100%", ContainerScreenFormat.QualityText(100), "QualityText");
            Check.Equal("0%", ContainerScreenFormat.QualityText(-5), "QualityText clamps");
            Check.Equal("HER", ContainerScreenFormat.IconGlyph("herb"), "IconGlyph 3 letters");
            Check.Equal("BO", ContainerScreenFormat.IconGlyph("bo"), "IconGlyph short");
            Check.Equal("\u2014", ContainerScreenFormat.IconGlyph(""), "IconGlyph empty");
            Check.Equal("\u2014", ContainerScreenFormat.IconGlyph(null), "IconGlyph null");
        }

        private static ContainerSlotInput SlotInput(string itemId, string display, string tier, int quality, int count, string effectId = "", int ingredients = 0)
        {
            ContainerSlotInput i = new ContainerSlotInput();
            i.itemId = itemId;
            i.displayName = display;
            i.packageTier = tier;
            i.qualityPercent = quality;
            i.count = count;
            i.effectId = effectId;
            i.ingredientCount = ingredients;
            return i;
        }

        private static void ContainerFormat_SlotViews_Grids_Padding_Locked_Types()
        {
            List<ContainerSlotInput> hot = new List<ContainerSlotInput>();
            hot.Add(SlotInput("herb", "Herb", "loose", 100, 6, "hoppy", 2));
            hot.Add(SlotInput("bourbon", "Bourbon", "jar", 80, 1));
            List<ContainerSlotView> views = ContainerScreenFormat.HotbarColumns(hot);
            Check.Equal(8, views.Count, "hotbar always shows 8 slots");
            Check.Equal(2, ContainerScreenFormat.HotbarGridShape().columns, "hotbar 2 columns");
            Check.Equal(4, ContainerScreenFormat.HotbarGridShape().rows, "hotbar 4 rows");

            ContainerSlotView v0 = views[0];
            Check.Equal(0, v0.index, "slot 0 index");
            Check.False(v0.empty, "slot 0 occupied");
            Check.Equal("herb", v0.itemId, "slot 0 itemId");
            Check.Equal("herb", v0.iconId, "slot 0 iconId");
            Check.Equal("HER", v0.glyph, "slot 0 glyph fallback");
            Check.Equal("Herb", v0.title, "slot 0 title");
            Check.Equal("Loose \u00B7 Q100 \u00B7 \u00D76", v0.subtitle, "slot 0 subtitle");
            Check.Equal("\u00D76", v0.countText, "slot 0 count");
            Check.Equal("100%", v0.qualityText, "slot 0 quality");
            Check.Equal("Loose", v0.tierLabel, "slot 0 tier label");
            Check.Equal("loose", v0.tintKey, "slot 0 tintKey");
            Check.Equal(6, v0.count, "slot 0 count");
            Check.Equal(6, v0.units, "slot 0 units (loose 1/pack)");
            Check.Equal("hoppy", v0.effectId, "slot 0 effect");
            Check.Equal(2, v0.ingredientCount, "slot 0 ingredients");

            ContainerSlotView v1 = views[1];
            Check.Equal("Jar \u00B7 Q80 \u00B7 \u00D71", v1.subtitle, "slot 1 jar subtitle");
            Check.Equal(5, v1.units, "jar units 5/pack");

            Check.Equal("Empty", views[2].title, "slot 2 empty title");
            Check.True(views[2].empty, "slot 2 empty");
            Check.Equal("\u2014", views[2].glyph, "slot 2 glyph");
            Check.Equal("", views[2].subtitle, "slot 2 empty subtitle");
            Check.Equal("", views[2].countText, "slot 2 empty count");
            Check.Equal(7, views[7].index, "slot 7 index");
            Check.True(views[7].empty, "slot 7 empty");

            // missing / short stack lists pad to 8
            Check.Equal(8, ContainerScreenFormat.HotbarColumns(null).Count, "null inputs pad to 8");
            Check.Equal(8, ContainerScreenFormat.HotbarColumns(new List<ContainerSlotInput>()).Count, "empty inputs pad to 8");
            Check.True(ContainerScreenFormat.HotbarColumns(new List<ContainerSlotInput> { null })[0].empty, "null input -> empty slot");

            // locked slots below the configured hotbarSlots
            List<ContainerSlotView> locked = ContainerScreenFormat.HotbarColumns(hot, 1);
            Check.Equal(8, locked.Count, "locked config still shows 8 cells");
            Check.False(locked[0].locked, "slot 0 active");
            Check.True(locked[1].locked, "slot 1 locked when activeSlots = 1");
            Check.Equal("Locked", locked[1].title, "locked title");
            Check.Equal("", locked[1].subtitle, "locked subtitle empty");
            Check.True(locked[7].locked, "slot 7 locked");

            // more active slots than the 8 display cells -> list grows
            Check.Equal(10, ContainerScreenFormat.HotbarColumns(hot, 10).Count, "activeSlots > 8 grows the list");

            // container grids: exact maxSlots cells, inputs beyond maxSlots ignored, short inputs pad Empty
            List<ContainerSlotView> cells = ContainerScreenFormat.ContainerColumns(hot, 5);
            Check.Equal(5, cells.Count, "container shows maxSlots cells");
            Check.Equal("Bourbon", cells[1].title, "cell 1 bourbon");
            Check.Equal("Empty", cells[2].title, "cell 2 pads Empty");
            Check.Equal("Empty", cells[4].title, "cell 4 pads Empty");
            Check.Equal(0, ContainerScreenFormat.ContainerColumns(hot, 0).Count, "0 maxSlots -> 0 cells");
            Check.Equal(0, ContainerScreenFormat.ContainerColumns(hot, -4).Count, "negative maxSlots -> 0 cells");
            Check.Equal(5, ContainerScreenFormat.ContainerColumns(hot, 5)[2].index + 3, "cell index aligns");
            Check.Equal(1, ContainerScreenFormat.ContainerColumns(hot, 1).Count, "extra inputs beyond maxSlots ignored");
            Check.Equal("Herb", ContainerScreenFormat.ContainerColumns(hot, 1)[0].title, "only the first input kept");

            // grid shapes for every stored kind from the real ContainerRules / BalanceConfig
            BalanceConfig cfg = NewConfig();
            ContainerGridShape rack = ContainerScreenFormat.ContainerGridShape(ContainerRules.SlotsFor(ContainerKinds.Rack, cfg));
            Check.Equal(4, rack.columns, "container grid 4 columns");
            Check.Equal(12, ContainerRules.SlotsFor(ContainerKinds.Rack, cfg), "rack default 12 slots");
            Check.Equal(3, rack.rows, "rack 4x3");
            Check.Equal(2, ContainerScreenFormat.ContainerGridShape(ContainerRules.SlotsFor(ContainerKinds.Safe, cfg)).rows, "safe 8 -> 2 rows");
            Check.Equal(4, ContainerScreenFormat.ContainerGridShape(ContainerRules.SlotsFor(ContainerKinds.Trunk, cfg)).rows, "trunk 16 -> 4 rows");
            Check.Equal(2, ContainerScreenFormat.ContainerGridShape(ContainerRules.SlotsFor(ContainerKinds.Dealer, cfg)).rows, "dealer 5 -> 2 rows");
            Check.Equal(5, ContainerScreenFormat.ContainerGridShape(ContainerRules.SlotsFor(ContainerKinds.Pallet, cfg)).rows, "pallet 20 -> 5 rows");
            Check.Equal(8, ContainerScreenFormat.ContainerColumns(new List<ContainerSlotInput>(), ContainerRules.SlotsFor(ContainerKinds.Safe, cfg)).Count, "safe grid 8 cells");
            Check.Equal(16, ContainerScreenFormat.ContainerColumns(new List<ContainerSlotInput>(), ContainerRules.SlotsFor(ContainerKinds.Trunk, cfg)).Count, "trunk grid 16 cells");
            Check.Equal(5, ContainerScreenFormat.ContainerColumns(new List<ContainerSlotInput>(), ContainerRules.SlotsFor(ContainerKinds.Dealer, cfg)).Count, "dealer grid 5 cells");
            Check.Equal(20, ContainerScreenFormat.ContainerColumns(new List<ContainerSlotInput>(), ContainerRules.SlotsFor(ContainerKinds.Pallet, cfg)).Count, "pallet grid 20 cells");

            Check.Equal(2, ContainerScreenFormat.UsedSlots(hot), "UsedSlots 2");
            Check.Equal(7, ContainerScreenFormat.UsedPacks(hot), "UsedPacks 6 + 1");
            Check.Equal(0, ContainerScreenFormat.UsedSlots(null), "UsedSlots null");
            Check.Equal(0, ContainerScreenFormat.UsedPacks(null), "UsedPacks null");
            Check.Equal(1, ContainerScreenFormat.GridShape(0, 0).columns, "GridShape clamps cols to 1");
        }

        private static void ContainerFormat_Detail_SplitLine_Hints_Feedback_48Cap()
        {
            ContainerSlotView herb = ContainerScreenFormat.HotbarColumns(new List<ContainerSlotInput>
            {
                SlotInput("herb", "Herb", "loose", 100, 6, "hoppy", 2)
            })[0];
            ContainerSlotView plain = ContainerScreenFormat.HotbarColumns(new List<ContainerSlotInput>
            {
                SlotInput("bourbon", "Bourbon", "brick", 80, 1)
            })[0];
            ContainerSlotView empty = ContainerScreenFormat.HotbarColumns(null)[0];

            Check.Equal("Herb", ContainerScreenFormat.DetailTitle(herb), "DetailTitle herb");
            Check.Equal("Loose \u00B7 100% \u00B7 \u00D76 packs (6 units) \u00B7 2 ingredients \u00B7 effect hoppy",
                ContainerScreenFormat.DetailLine(herb), "DetailLine herb full");
            Check.Equal("Brick \u00B7 80% \u00B7 \u00D71 packs (20 units)", ContainerScreenFormat.DetailLine(plain), "DetailLine plain brick");
            Check.Equal("Herb\n" + ContainerScreenFormat.DetailLine(herb), ContainerScreenFormat.DetailText(herb), "DetailText two lines");
            Check.Equal("Empty", ContainerScreenFormat.DetailTitle(empty), "DetailTitle empty");
            Check.Equal("", ContainerScreenFormat.DetailLine(empty), "DetailLine empty");
            Check.Equal("Empty", ContainerScreenFormat.DetailText(empty), "DetailText empty has no newline");
            Check.Equal("Empty", ContainerScreenFormat.DetailTitle(null), "DetailTitle null");
            Check.Equal("", ContainerScreenFormat.DetailLine(null), "DetailLine null");
            Check.Equal("Locked", ContainerScreenFormat.DetailTitle(ContainerScreenFormat.HotbarColumns(null, 1)[1]), "DetailTitle locked");

            Check.Equal(ContainerScreenFormat.HintNoSelection, ContainerScreenFormat.ActionHint(false, false), "ActionHint no selection");
            Check.Equal(ContainerScreenFormat.HintSelected, ContainerScreenFormat.ActionHint(true, true), "ActionHint selected can move");
            Check.Equal(ContainerScreenFormat.HintSelectedLocked, ContainerScreenFormat.ActionHint(true, false), "ActionHint selected cannot move");
            Check.True(ContainerScreenFormat.HintNoSelection.Length <= ContainerScreenFormat.HintMaxChars, "hint fits");
            Check.True(ContainerScreenFormat.HintSelected.Length <= ContainerScreenFormat.HintMaxChars, "hint selected fits");

            Check.Equal("Split Loose \u00D7 10 \u2192 5 / 5", ContainerScreenFormat.SplitLine("loose", 10), "SplitLine 10");
            Check.Equal("Split Brick \u00D7 5 \u2192 2 / 3", ContainerScreenFormat.SplitLine("brick", 5), "SplitLine odd");
            Check.Equal("Nothing to split.", ContainerScreenFormat.SplitLine("loose", 1), "SplitLine 1");
            Check.Equal("Nothing to split.", ContainerScreenFormat.SplitLine(null, 0), "SplitLine 0 null-safe");

            Check.Equal("Moved 5 to Trunk.", ContainerScreenFormat.Moved(5, "trunk"), "Moved copy");
            Check.Equal("Moved 5 to Trunk \u00B7 5 left.", ContainerScreenFormat.MovedPartial(5, 5, "trunk"), "MovedPartial copy");
            Check.Equal("Split into 5 + 5.", ContainerScreenFormat.SplitInto(5, 5), "SplitInto copy");
            Check.Equal("No room in Trunk.", ContainerScreenFormat.NoRoom("trunk"), "NoRoom copy");
            Check.Equal("No room in Hotbar.", ContainerScreenFormat.NoRoom("hotbar"), "NoRoom hotbar");
            Check.Equal("Stack full.", ContainerScreenFormat.StackFull, "StackFull copy");
            Check.Equal("Hotbar slot locked.", ContainerScreenFormat.LockedSlot, "LockedSlot copy");
            Check.Equal("No run active.", ContainerScreenFormat.NoRunActive, "NoRunActive copy");

            string[] all =
            {
                ContainerScreenFormat.NoRunActive, ContainerScreenFormat.NoContainer, ContainerScreenFormat.EmptySlot,
                ContainerScreenFormat.LockedSlot, ContainerScreenFormat.NothingToSplit, ContainerScreenFormat.StackFull,
                ContainerScreenFormat.CannotCarry, ContainerScreenFormat.HotbarFullSplit, ContainerScreenFormat.ContainerFullSplit,
                ContainerScreenFormat.TargetSameSlot, ContainerScreenFormat.Moved(999, "pallet"),
                ContainerScreenFormat.MovedPartial(999, 999, "dealer"), ContainerScreenFormat.SplitInto(999, 999),
                ContainerScreenFormat.SplitLine("brick", 99999)
            };
            for (int i = 0; i < all.Length; i++)
            {
                Check.True(all[i].Length > 0 && all[i].Length <= 48, "string <= 48 chars: " + all[i]);
            }
            Check.Equal(48, ContainerScreenFormat.ClipFeedback(new string('x', 100)).Length, "ClipFeedback caps at 48");
            Check.True(ContainerScreenFormat.ClipFeedback(new string('x', 100)).EndsWith("\u2026"), "clipped string ends with ellipsis");
            Check.Equal("", ContainerScreenFormat.ClipFeedback(null), "ClipFeedback null -> empty");
            Check.Equal("short", ContainerScreenFormat.Clip("short", 10), "Clip keeps short text");
            Check.Equal("", ContainerScreenFormat.Clip("abc", 0), "Clip 0 -> empty");
            Check.Equal("abc\u2026", ContainerScreenFormat.Clip("abcdef", 4), "Clip 4 -> 3 chars + ellipsis");
        }

        private static void ContainerFormat_KeyAction_Table_And_NullSafety()
        {
            Check.Equal(ContainerScreenKey.Up, ContainerScreenFormat.KeyAction("W", false), "W -> Up");
            Check.Equal(ContainerScreenKey.Up, ContainerScreenFormat.KeyAction("UpArrow", false), "UpArrow -> Up");
            Check.Equal(ContainerScreenKey.Down, ContainerScreenFormat.KeyAction("S", false), "S -> Down");
            Check.Equal(ContainerScreenKey.Down, ContainerScreenFormat.KeyAction("DownArrow", false), "DownArrow -> Down");
            Check.Equal(ContainerScreenKey.Left, ContainerScreenFormat.KeyAction("A", false), "A -> Left");
            Check.Equal(ContainerScreenKey.Left, ContainerScreenFormat.KeyAction("LeftArrow", false), "LeftArrow -> Left");
            Check.Equal(ContainerScreenKey.Right, ContainerScreenFormat.KeyAction("D", false), "D -> Right");
            Check.Equal(ContainerScreenKey.Right, ContainerScreenFormat.KeyAction("RightArrow", false), "RightArrow -> Right");
            Check.Equal(ContainerScreenKey.SwapPanel, ContainerScreenFormat.KeyAction("Tab", false), "Tab -> SwapPanel");
            Check.Equal(ContainerScreenKey.SwapPanel, ContainerScreenFormat.KeyAction("Q", false), "Q -> SwapPanel");
            Check.Equal(ContainerScreenKey.SwapPanel, ContainerScreenFormat.KeyAction("E", false), "E -> SwapPanel");
            Check.Equal(ContainerScreenKey.QuickMove, ContainerScreenFormat.KeyAction("F", false), "F -> QuickMove");
            Check.Equal(ContainerScreenKey.QuickMove, ContainerScreenFormat.KeyAction("M", false), "M -> QuickMove");
            Check.Equal(ContainerScreenKey.QuickMove, ContainerScreenFormat.KeyAction("Return", true), "Shift+Return -> QuickMove");
            Check.Equal(ContainerScreenKey.None, ContainerScreenFormat.KeyAction("Return", false), "Return alone -> None");
            Check.Equal(ContainerScreenKey.Split, ContainerScreenFormat.KeyAction("X", true), "X -> Split");
            Check.Equal(ContainerScreenKey.Close, ContainerScreenFormat.KeyAction("Escape", false), "Escape -> Close");
            Check.Equal(ContainerScreenKey.None, ContainerScreenFormat.KeyAction("Z", false), "Z -> None");
            Check.Equal(ContainerScreenKey.None, ContainerScreenFormat.KeyAction(null, false), "null -> None");
            Check.Equal(ContainerScreenKey.None, ContainerScreenFormat.KeyAction("", false), "empty -> None");
            Check.Equal(ContainerScreenKey.Up, ContainerScreenFormat.KeyAction("w", false), "lowercase w -> Up");
            Check.Equal(ContainerScreenKey.QuickMove, ContainerScreenFormat.KeyAction(" m ", true), "trimmed lowercase m");

            // null inputs never throw
            Check.Equal("Empty", ContainerScreenFormat.HotbarColumns(new List<ContainerSlotInput> { null })[0].title, "null slot input renders Empty");
        }

        // ------------------------------------------------------------------ pure screen state

        private static void ContainerState_Machine_OpenSelectMoveSwapClose_Feedback()
        {
            ContainerScreenState s = new ContainerScreenState();
            Check.False(s.IsOpen, "closed at start");
            s.Open("trunk", "container_01", 8, 12);
            Check.True(s.IsOpen, "open");
            Check.Equal("trunk", s.Kind, "kind");
            Check.Equal("container_01", s.ContainerId, "container id");
            Check.Equal(ContainerSlotPanel.Hotbar, s.Panel, "starts on hotbar");
            Check.Equal(0, s.Slot, "starts on slot 0");
            Check.Equal(8, s.HotbarSlots, "8 hotbar slots");
            Check.Equal(12, s.ContainerSlots, "12 container slots");
            Check.Equal(2, s.PanelColumns(ContainerSlotPanel.Hotbar), "hotbar 2 columns");
            Check.Equal(4, s.PanelColumns(ContainerSlotPanel.Container), "container 4 columns");

            // move on the 2x4 hotbar grid: right, down, clamps
            Check.True(s.MoveSelection(1, 0), "right moves 0 -> 1");
            Check.Equal(1, s.Slot, "slot 1");
            Check.True(s.MoveSelection(0, 1), "down moves 1 -> 3 (row 1 col 1)");
            Check.Equal(3, s.Slot, "slot 3");
            Check.False(s.MoveSelection(1, 0), "right clamps at column edge");
            Check.Equal(3, s.Slot, "stays on slot 3");
            Check.True(s.MoveSelection(0, 1), "down 3 -> 5");
            Check.Equal(5, s.Slot, "slot 5");
            Check.True(s.MoveSelection(0, 1), "down 5 -> 7");
            Check.Equal(7, s.Slot, "slot 7");
            Check.False(s.MoveSelection(0, 1), "down at the bottom row is a no-op");
            Check.False(s.MoveSelection(1, 0), "right at the last column is a no-op");
            Check.True(s.MoveSelection(-1, 0), "left 7 -> 6");
            Check.Equal(6, s.Slot, "slot 6");
            Check.False(s.MoveSelection(-5, 0), "left clamps");

            // panel swap keeps a clamped slot
            Check.True(s.SwapPanel(), "swap to container");
            Check.Equal(ContainerSlotPanel.Container, s.Panel, "on container panel");
            Check.Equal(6, s.Slot, "slot kept (6 < 12)");
            Check.True(s.MoveSelection(1, 0), "right 6 -> 7? column of 6 is col 2 -> col 3 = 7");
            Check.Equal(7, s.Slot, "slot 7");
            Check.True(s.MoveSelection(0, 1), "down 7 (row 1 col 3) -> 11");
            Check.Equal(11, s.Slot, "slot 11");
            Check.False(s.MoveSelection(0, 1), "down clamps on last row (12 slots -> rows 3)");
            Check.True(s.MoveSelection(0, -1), "up 11 -> 7");
            Check.Equal(7, s.Slot, "slot 7");
            Check.True(s.MoveSelection(-1, 0), "left 7 -> 6");
            Check.Equal(6, s.Slot, "slot 6");
            Check.True(s.MoveSelection(-3, 0), "left clamps to col 0");
            Check.Equal(4, s.Slot, "slot 4 (row 1 col 0)");

            // empty container panel: swap refused, select clamped to 0
            s.SetGrid(8, 0);
            Check.Equal(0, s.PanelSlotCount(ContainerSlotPanel.Container), "container panel empty");
            Check.True(s.SwapPanel(), "swap back to hotbar");
            Check.False(s.SwapPanel(), "cannot swap into the empty container panel");
            Check.Equal(ContainerSlotPanel.Hotbar, s.Panel, "still hotbar");
            s.Select(ContainerSlotPanel.Container, 99);
            Check.Equal(0, s.Slot, "empty panel clamps slot to 0");
            s.Select(ContainerSlotPanel.Hotbar, 99);
            Check.Equal(7, s.Slot, "select clamps to last hotbar slot");
            s.Select(ContainerSlotPanel.Hotbar, -3);
            Check.Equal(0, s.Slot, "select clamps to 0");

            // feedback clips to 48 and colours errors
            s.SetFeedback(new string('e', 80), true);
            Check.Equal(48, s.Feedback.Length, "feedback clipped to 48");
            Check.True(s.FeedbackIsError, "error flag");
            s.SetFeedback("Moved 5 to Trunk.", false);
            Check.Equal("Moved 5 to Trunk.", s.Feedback, "feedback text");
            Check.False(s.FeedbackIsError, "non-error feedback");
            s.SetFeedback("", true);
            Check.False(s.FeedbackIsError, "empty feedback clears the error flag");
            s.ClearFeedback();
            Check.Equal("", s.Feedback, "ClearFeedback");

            // close resets everything
            s.Open("safe", "container_02", 8, 8);
            s.Close();
            Check.False(s.IsOpen, "closed");
            Check.Equal("", s.Kind, "kind cleared");
            Check.Equal("", s.ContainerId, "container id cleared");
            Check.Equal(ContainerSlotPanel.Hotbar, s.Panel, "panel reset");
            Check.Equal(0, s.Slot, "slot reset");
            Check.Equal("", s.Feedback, "feedback cleared");

            // opening with a null kind / bogus counts stays safe
            s.Open(null, null, 0, -5);
            Check.True(s.IsOpen, "open null-safe");
            Check.Equal("", s.Kind, "null kind -> empty");
            Check.Equal(1, s.HotbarSlots, "hotbar slots min 1");
            Check.Equal(0, s.ContainerSlots, "container slots min 0");
        }

        // ------------------------------------------------------------------ actions on real Core

        private static BottleStock AddStack(GameManager gm, string productId, string[] ingredients, int qualityPercent, int count, string tier = "loose")
        {
            BottleStock b = new BottleStock(productId, ingredients, qualityPercent, count);
            b.packageTier = tier;
            CoreResult r = gm.TryAddBottle(b, -1);
            Check.True(r.success, "fixture: TryAddBottle " + productId + " x" + count + " (" + r.error + ")");
            return b;
        }

        private static ContainerState NewContainer(GameManager gm, string kind, string cityId, int maxSlots = 0)
        {
            string id;
            CoreResult r = gm.TryCreateContainer(kind, cityId, "", out id, maxSlots);
            Check.True(r.success, "fixture: TryCreateContainer " + kind + " (" + r.error + ")");
            ContainerState c = gm.FindContainer(id);
            Check.True(c != null, "fixture: container " + id + " found");
            return c;
        }

        private static void ContainerActions_RealCore_QuickMoveHotbarToContainer_AndBack()
        {
            GameManager gm = NewGame();
            AddStack(gm, "herb", null, 100, 10);
            ContainerState trunk = NewContainer(gm, ContainerKinds.Trunk, "ashford");

            Check.Equal(8, ContainerScreenActions.HotbarSlotCount(gm.Config, 1), "hotbar slot count 8");
            Check.Equal(20, ContainerScreenActions.PackPerSlot(gm.Config), "pack per slot 20");
            Check.Equal(160, ContainerScreenActions.HotbarCapacityPacks(gm.Config, 1), "hotbar capacity 160");
            Check.Equal(320, ContainerScreenActions.ContainerCapacityPacks(trunk, gm.Config), "trunk capacity 320");

            List<ContainerSlotInput> hotInputs = ContainerScreenActions.HotbarInputs(gm);
            Check.Equal(1, hotInputs.Count, "1 hotbar input");
            Check.Equal("herb", hotInputs[0].itemId, "hotbar itemId");
            Check.Equal("Herb", hotInputs[0].displayName, "hotbar display name from catalog");
            Check.Equal("loose", hotInputs[0].packageTier, "hotbar tier");
            Check.Equal(100, hotInputs[0].qualityPercent, "hotbar quality");
            Check.Equal(10, hotInputs[0].count, "hotbar count");

            // hotbar -> container (whole stack)
            string fb;
            int moved = ContainerScreenActions.QuickMoveHotbarToContainer(gm, 0, trunk, out fb);
            Check.Equal(10, moved, "moved 10 hotbar -> trunk");
            Check.Equal("Moved 10 to Trunk.", fb, "feedback hotbar -> container");
            Check.Equal(0, gm.State.player.bottles.Count, "hotbar empty after the move");
            Check.Equal(1, trunk.stacks.Count, "trunk has one stack");
            Check.Equal(10, trunk.stacks[0].count, "trunk stack count 10");
            Check.Equal("herb", trunk.stacks[0].productId, "trunk stack product");
            Check.Equal("loose", ItemStacks.TierOf(trunk.stacks[0]), "trunk stack tier");

            List<ContainerSlotInput> contInputs = ContainerScreenActions.ContainerInputs(gm, trunk);
            Check.Equal(1, contInputs.Count, "1 container input");
            Check.Equal("Herb", contInputs[0].displayName, "container input display name");
            Check.Equal(10, contInputs[0].count, "container input count");

            // container -> hotbar (whole stack)
            moved = ContainerScreenActions.QuickMoveContainerToHotbar(gm, trunk, 0, out fb);
            Check.Equal(10, moved, "moved 10 trunk -> hotbar");
            Check.Equal("Moved 10 to Hotbar.", fb, "feedback container -> hotbar");
            Check.Equal(0, trunk.stacks.Count, "trunk empty after the move");
            Check.Equal(1, gm.State.player.bottles.Count, "hotbar has one stack again");
            Check.Equal(10, gm.State.player.bottles[0].count, "hotbar stack count 10");
            Check.Equal("herb", gm.State.player.bottles[0].productId, "hotbar product herb");
            Check.Equal("loose", gm.State.player.bottles[0].packageTier, "hotbar tier loose");
            Check.Equal(100, gm.State.player.bottles[0].qualityPercent, "hotbar quality 100");
            Check.Equal(10, gm.BottleCount, "GameManager bottle count still 10 (no loss / dup)");
        }

        private static void ContainerActions_RealCore_PartialMoves_LeaveRemainder_BothWays()
        {
            // hotbar -> container partial (same-key merge into a 1-slot container)
            GameManager gm = NewGame();
            ContainerState trunk = NewContainer(gm, ContainerKinds.Trunk, "ashford", 1);
            AddStack(gm, "herb", null, 100, 15);
            string fb;
            int moved = ContainerScreenActions.QuickMoveHotbarToContainer(gm, 0, trunk, out fb);
            Check.Equal(15, moved, "first move fills the container slot to 15");
            Check.Equal("Moved 15 to Trunk.", fb, "full move feedback");

            AddStack(gm, "herb", null, 100, 10);
            moved = ContainerScreenActions.QuickMoveHotbarToContainer(gm, 0, trunk, out fb);
            Check.Equal(5, moved, "second move tops up the same-key stack to 20");
            Check.Equal("Moved 5 to Trunk \u00B7 5 left.", fb, "partial move feedback");
            Check.Equal(20, trunk.stacks[0].count, "trunk stack at the 20 limit");
            Check.Equal(5, gm.State.player.bottles[0].count, "5 left in the hotbar slot");
            Check.Equal(1, trunk.stacks.Count, "no new slot opened (it was the last one)");

            // the remainder cannot move: same-key stack full and no free slot
            moved = ContainerScreenActions.QuickMoveHotbarToContainer(gm, 0, trunk, out fb);
            Check.Equal(0, moved, "stack full refusal");
            Check.Equal("Stack full.", fb, "stack-full feedback");
            Check.Equal(5, gm.State.player.bottles[0].count, "remainder untouched");
            Check.Equal(20, trunk.stacks[0].count, "container untouched");

            // container -> hotbar partial (hotbar full, same-key slot has 5 free)
            GameManager gm2 = NewGame();
            ContainerState trunk2 = NewContainer(gm2, ContainerKinds.Trunk, "ashford");
            AddStack(gm2, "herb", new[] { "chili" }, 100, 20);
            AddStack(gm2, "herb", new[] { "mint" }, 100, 20);
            AddStack(gm2, "herb", new[] { "chili", "mint" }, 100, 20);
            AddStack(gm2, "herb", null, 90, 20);
            AddStack(gm2, "herb", null, 95, 20);
            AddStack(gm2, "herb", null, 92, 20);
            AddStack(gm2, "bourbon", null, 100, 20);
            AddStack(gm2, "herb", null, 100, 15);
            Check.Equal(8, gm2.State.player.bottles.Count, "fixture: hotbar full (8 slots)");
            Check.True(ContainerRules.Add(trunk2, ItemStacks.Product("herb", null, "", 1f, "loose", 10), 20), "fixture: trunk has 10 herb");
            moved = ContainerScreenActions.QuickMoveContainerToHotbar(gm2, trunk2, 0, out fb);
            Check.Equal(5, moved, "container -> hotbar moves only the 5 that fit");
            Check.Equal("Moved 5 to Hotbar \u00B7 5 left.", fb, "partial container -> hotbar feedback");
            Check.Equal(20, gm2.State.player.bottles[7].count, "hotbar slot topped up to 20");
            Check.Equal(5, trunk2.stacks[0].count, "5 left in the container slot");
            Check.Equal(8, gm2.State.player.bottles.Count, "no new hotbar slot (full)");
        }

        private static void ContainerActions_RealCore_Refusals_NoRoom_StackFull_LockedSlot()
        {
            GameManager gm = NewGame();
            ContainerState trunk = NewContainer(gm, ContainerKinds.Trunk, "ashford", 2);

            // container capacity limit: 2 slots of 20 = 40 packs
            AddStack(gm, "herb", null, 100, 20);
            AddStack(gm, "bourbon", null, 100, 20);
            string fb;
            Check.Equal(20, ContainerScreenActions.QuickMoveHotbarToContainer(gm, 0, trunk, out fb), "herb 20 into trunk slot 0");
            Check.Equal(20, ContainerScreenActions.QuickMoveHotbarToContainer(gm, 0, trunk, out fb), "bourbon 20 into trunk slot 1");
            Check.Equal(40, ContainerScreenFormat.UsedPacks(ContainerScreenActions.ContainerInputs(gm, trunk)), "container at capacity 40 packs");
            Check.Equal(2, ContainerRules.TotalSlotsUsed(trunk), "container 2/2 slots used");

            // a different key: no same-key stack, no free slots -> No room in Trunk.
            AddStack(gm, "herb", new[] { "chili" }, 100, 5);
            int moved = ContainerScreenActions.QuickMoveHotbarToContainer(gm, 0, trunk, out fb);
            Check.Equal(0, moved, "new key refused when the container is full");
            Check.Equal("No room in Trunk.", fb, "No room feedback");
            Check.Equal(5, gm.State.player.bottles[0].count, "hotbar untouched on refusal");
            Check.Equal(2, trunk.stacks.Count, "container slots unchanged");

            // same key at the 20 limit, no free slots -> Stack full.
            AddStack(gm, "herb", null, 100, 5);
            Check.Equal(2, gm.State.player.bottles.Count, "fixture: herb['chili'] slot 0 + herb slot 1");
            moved = ContainerScreenActions.QuickMoveHotbarToContainer(gm, 1, trunk, out fb);
            Check.Equal(0, moved, "same key at limit refused");
            Check.Equal("Stack full.", fb, "stack full feedback");
            Check.Equal(20, trunk.stacks[0].count, "container slot stays 20");

            // locked slot: config with 4 hotbar slots
            BalanceConfig cfg = NewConfig();
            cfg.hotbarSlots = 4;
            GameManager locked = NewGame(cfg);
            AddStack(locked, "herb", null, 100, 5);
            ContainerState safe = NewContainer(locked, ContainerKinds.Safe, "ashford");
            moved = ContainerScreenActions.QuickMoveHotbarToContainer(locked, 2, safe, out fb);
            Check.Equal(0, moved, "slot 2 is empty (only 1 stack)");
            Check.Equal("Empty slot.", fb, "empty hotbar slot feedback");
            moved = ContainerScreenActions.QuickMoveHotbarToContainer(locked, 5, safe, out fb);
            Check.Equal(0, moved, "slot 5 is above hotbarSlots 4");
            Check.Equal("Hotbar slot locked.", fb, "locked slot feedback");
            moved = ContainerScreenActions.SplitHotbar(locked, 5, out fb);
            Check.Equal(0, moved, "split on a locked slot refused");
            Check.Equal("Hotbar slot locked.", fb, "split locked feedback");
            Check.Equal(4, ContainerScreenActions.HotbarSlotCount(cfg, 1), "slot count follows Config.hotbarSlots");

            // no container
            moved = ContainerScreenActions.QuickMoveHotbarToContainer(locked, 0, null, out fb);
            Check.Equal(0, moved, "null container refused");
            Check.Equal("No container.", fb, "null container feedback");
            moved = ContainerScreenActions.SplitContainer(locked, null, 0, out fb);
            Check.Equal(0, moved, "split on null container refused");
            Check.Equal("No container.", fb, "split null container feedback");
        }

        private static void ContainerActions_RealCore_HotbarFull_Refusals_NewKey_And_SameKey()
        {
            GameManager gm = NewGame();
            ContainerState trunk = NewContainer(gm, ContainerKinds.Trunk, "ashford");
            AddStack(gm, "herb", new[] { "chili" }, 100, 20);
            AddStack(gm, "herb", new[] { "mint" }, 100, 20);
            AddStack(gm, "herb", new[] { "chili", "mint" }, 100, 20);
            AddStack(gm, "herb", null, 90, 20);
            AddStack(gm, "herb", null, 95, 20);
            AddStack(gm, "herb", null, 92, 20);
            AddStack(gm, "bourbon", null, 100, 20);
            Check.True(ContainerRules.Add(trunk, ItemStacks.Product("herb", null, "", 1f, "loose", 15), 20), "fixture: herb 15 in trunk");
            // hotbar has 7 slots full; slot 7 is free -> a new key still fits there... fill it:
            AddStack(gm, "bourbon", new[] { "chili" }, 100, 20);
            Check.Equal(8, gm.State.player.bottles.Count, "fixture: hotbar full (8 slots, none herb loose 100)");

            string fb;
            int moved = ContainerScreenActions.QuickMoveContainerToHotbar(gm, trunk, 0, out fb);
            Check.Equal(0, moved, "new key refused: hotbar full");
            Check.Equal("No room in Hotbar.", fb, "No room in Hotbar feedback");
            Check.Equal(15, trunk.stacks[0].count, "container untouched");
            Check.Equal(8, gm.State.player.bottles.Count, "hotbar slot count unchanged");

            // same-key stack already full in the hotbar + no free slots -> Stack full.
            GameManager gm2 = NewGame();
            ContainerState trunk2 = NewContainer(gm2, ContainerKinds.Trunk, "ashford");
            AddStack(gm2, "herb", null, 100, 20);
            AddStack(gm2, "herb", new[] { "chili" }, 100, 20);
            AddStack(gm2, "herb", new[] { "mint" }, 100, 20);
            AddStack(gm2, "herb", new[] { "chili", "mint" }, 100, 20);
            AddStack(gm2, "herb", null, 90, 20);
            AddStack(gm2, "herb", null, 95, 20);
            AddStack(gm2, "herb", null, 92, 20);
            AddStack(gm2, "bourbon", null, 100, 20);
            Check.Equal(8, gm2.State.player.bottles.Count, "fixture: hotbar full with herb loose 100 at 20");
            Check.True(ContainerRules.Add(trunk2, ItemStacks.Product("herb", null, "", 1f, "loose", 5), 20), "fixture: herb 5 in trunk");
            moved = ContainerScreenActions.QuickMoveContainerToHotbar(gm2, trunk2, 0, out fb);
            Check.Equal(0, moved, "same key at the limit refused");
            Check.Equal("Stack full.", fb, "stack full feedback (hotbar)");
            Check.Equal(5, trunk2.stacks[0].count, "container untouched");
            Check.Equal(20, gm2.State.player.bottles[0].count, "hotbar slot stays 20");
        }

        private static void ContainerActions_RealCore_SplitHotbar_10_To_5_And_5_Refusals()
        {
            GameManager gm = NewGame();
            AddStack(gm, "herb", null, 100, 10);
            string fb;
            int split = ContainerScreenActions.SplitHotbar(gm, 0, out fb);
            Check.Equal(5, split, "split hotbar 10 -> 2 x 5");
            Check.Equal("Split into 5 + 5.", fb, "split feedback");
            Check.Equal(2, gm.State.player.bottles.Count, "two stacks after the split");
            Check.Equal(5, gm.State.player.bottles[0].count, "source keeps the remainder 5");
            Check.Equal(5, gm.State.player.bottles[1].count, "new stack holds the floor half 5");
            string key0 = ItemStacks.StackKey(ItemStacks.Product(gm.State.player.bottles[0].productId, gm.State.player.bottles[0].ingredientIds, "", gm.State.player.bottles[0].Quality, PackageRules.BottleTier(gm.State.player.bottles[0]), 1));
            string key1 = ItemStacks.StackKey(ItemStacks.Product(gm.State.player.bottles[1].productId, gm.State.player.bottles[1].ingredientIds, "", gm.State.player.bottles[1].Quality, PackageRules.BottleTier(gm.State.player.bottles[1]), 1));
            Check.Equal(key0, key1, "split stacks share the same stack key");
            Check.Equal("herb", gm.State.player.bottles[1].productId, "clone product herb");
            Check.Equal(100, gm.State.player.bottles[1].qualityPercent, "clone quality 100");
            Check.Equal("loose", gm.State.player.bottles[1].packageTier, "clone tier loose");

            // odd count: 5 -> remainder 3 stays, floor 2 moves to the new stack
            AddStack(gm, "herb", null, 90, 5);
            split = ContainerScreenActions.SplitHotbar(gm, 2, out fb);
            Check.Equal(2, split, "split odd 5 -> 2 + 3");
            Check.Equal("Split into 2 + 3.", fb, "odd split feedback");
            Check.Equal(3, gm.State.player.bottles[2].count, "source keeps 3");
            Check.Equal(2, gm.State.player.bottles[3].count, "new stack 2");

            // count 1 refused
            AddStack(gm, "bourbon", null, 100, 1);
            split = ContainerScreenActions.SplitHotbar(gm, 4, out fb);
            Check.Equal(0, split, "split count 1 refused");
            Check.Equal("Nothing to split.", fb, "nothing to split feedback");

            // empty slot refused
            split = ContainerScreenActions.SplitHotbar(gm, 6, out fb);
            Check.Equal(0, split, "split empty slot refused");
            Check.Equal("Empty slot.", fb, "empty split feedback");

            // hotbar full refused: top up to 8 slots
            AddStack(gm, "herb", new[] { "chili" }, 100, 2);
            AddStack(gm, "herb", new[] { "mint" }, 100, 2);
            AddStack(gm, "bourbon", new[] { "chili" }, 100, 2);
            Check.Equal(8, gm.State.player.bottles.Count, "fixture: 8 hotbar slots used");
            split = ContainerScreenActions.SplitHotbar(gm, 0, out fb);
            Check.Equal(0, split, "split refused when the hotbar is full");
            Check.Equal("Hotbar full \u2014 can't split.", fb, "hotbar full split feedback");
            Check.Equal(5, gm.State.player.bottles[0].count, "source stack untouched");
            Check.Equal(8, gm.State.player.bottles.Count, "slot count unchanged");
        }

        private static void ContainerActions_RealCore_SplitContainer_10_To_5_And_5_ThenMoveBack()
        {
            GameManager gm = NewGame();
            AddStack(gm, "herb", null, 100, 10);
            ContainerState trunk = NewContainer(gm, ContainerKinds.Trunk, "ashford");
            string fb;
            Check.Equal(10, ContainerScreenActions.QuickMoveHotbarToContainer(gm, 0, trunk, out fb), "fixture: 10 moved to trunk");

            int split = ContainerScreenActions.SplitContainer(gm, trunk, 0, out fb);
            Check.Equal(5, split, "split container 10 -> 2 x 5");
            Check.Equal("Split into 5 + 5.", fb, "container split feedback");
            Check.Equal(2, trunk.stacks.Count, "two container stacks after the split");
            Check.Equal(5, trunk.stacks[0].count, "source keeps 5");
            Check.Equal(5, trunk.stacks[1].count, "new stack 5");
            Check.Equal(ItemStacks.StackKey(trunk.stacks[0]), ItemStacks.StackKey(trunk.stacks[1]), "container split stacks share the key");
            Check.Equal("herb", trunk.stacks[1].productId, "clone product herb");

            // quick-move both split stacks back -> they re-merge into one 10 stack
            Check.Equal(5, ContainerScreenActions.QuickMoveContainerToHotbar(gm, trunk, 0, out fb), "move first 5 back");
            Check.Equal(5, ContainerScreenActions.QuickMoveContainerToHotbar(gm, trunk, 0, out fb), "move second 5 back");
            Check.Equal(0, trunk.stacks.Count, "trunk empty after moving both back");
            Check.Equal(1, gm.State.player.bottles.Count, "hotbar merged into one stack");
            Check.Equal(10, gm.State.player.bottles[0].count, "hotbar stack 10 again");

            // container split refusals: count 1, empty, full container
            GameManager gm2 = NewGame();
            ContainerState full = NewContainer(gm2, ContainerKinds.Trunk, "ashford", 1);
            Check.True(ContainerRules.Add(full, ItemStacks.Product("herb", null, "", 1f, "loose", 10), 20), "fixture: full container 10");
            split = ContainerScreenActions.SplitContainer(gm2, full, 0, out fb);
            Check.Equal(0, split, "split refused when the container has no free slot");
            Check.Equal("Container full \u2014 can't split.", fb, "container full split feedback");
            Check.Equal(10, full.stacks[0].count, "stack untouched");

            ContainerState one = NewContainer(gm2, ContainerKinds.Safe, "ashford");
            Check.True(ContainerRules.Add(one, ItemStacks.Product("herb", null, "", 1f, "loose", 1), 20), "fixture: 1 pack in safe");
            split = ContainerScreenActions.SplitContainer(gm2, one, 0, out fb);
            Check.Equal(0, split, "split count 1 refused");
            Check.Equal("Nothing to split.", fb, "container nothing to split");
            split = ContainerScreenActions.SplitContainer(gm2, one, 4, out fb);
            Check.Equal(0, split, "split empty container slot refused");
            Check.Equal("Empty slot.", fb, "container empty slot feedback");

            // pack totals are conserved in both fixtures (10 in the hotbar / 10 + 1 in the containers)
            Check.Equal(10, gm.BottleCount, "first fixture: 10 packs back in the hotbar");
            Check.Equal(11, ContainerRules.CountUnits(full, "herb") + ContainerRules.CountUnits(one, "herb"), "second fixture: 10 + 1 packs in the containers");
        }

        private static void ContainerActions_NoGame_NullContainer_Helpers()
        {
            string fb;
            Check.Equal(0, ContainerScreenActions.QuickMoveHotbarToContainer(null, 0, null, out fb), "no game hotbar -> container");
            Check.Equal("No run active.", fb, "no game feedback");
            Check.Equal(0, ContainerScreenActions.QuickMoveContainerToHotbar(null, null, 0, out fb), "no game container -> hotbar");
            Check.Equal("No run active.", fb, "no game feedback (container -> hotbar)");
            Check.Equal(0, ContainerScreenActions.SplitHotbar(null, 0, out fb), "no game split hotbar");
            Check.Equal("No run active.", fb, "no game split hotbar feedback");
            Check.Equal(0, ContainerScreenActions.SplitContainer(null, null, 0, out fb), "no game split container");
            Check.Equal("No run active.", fb, "no game split container feedback");

            Check.Equal(0, ContainerScreenActions.HotbarInputs(null).Count, "HotbarInputs null");
            Check.Equal(0, ContainerScreenActions.ContainerInputs(null, null).Count, "ContainerInputs null");
            Check.Equal(0, ContainerScreenActions.ContainerCapacityPacks(null, null), "ContainerCapacityPacks null");
            Check.Equal(8, ContainerScreenActions.HotbarSlotCount(null, 0), "HotbarSlotCount null cfg -> display 8");
            Check.Equal(8, ContainerScreenActions.HotbarSlotCount(null, 2), "HotbarSlotCount null cfg with 2 bottles");
            Check.Equal(20, ContainerScreenActions.PackPerSlot(null), "PackPerSlot null cfg -> default 20");
            Check.Equal(160, ContainerScreenActions.HotbarCapacityPacks(null, 0), "HotbarCapacityPacks null cfg -> 160");

            // empty GameManager (no NewGame): state player null -> null-safe everywhere
            GameManager blank = new GameManager(NewConfig(), NewCatalog());
            Check.Equal(0, ContainerScreenActions.QuickMoveHotbarToContainer(blank, 0, null, out fb), "blank game hotbar -> container");
            Check.Equal("No run active.", fb, "blank game = no run active");
            Check.Equal(0, ContainerScreenActions.HotbarInputs(blank).Count, "blank game hotbar inputs");

            // active game but out-of-range container slot
            GameManager gm = NewGame();
            ContainerState trunk = NewContainer(gm, ContainerKinds.Trunk, "ashford");
            Check.Equal(0, ContainerScreenActions.QuickMoveContainerToHotbar(gm, trunk, 3, out fb), "container slot 3 is empty");
            Check.Equal("Empty slot.", fb, "empty container slot feedback");
        }

        // ------------------------------------------------------------------ stash hook

        private static void ContainerScreen_StashHook_Reflection_Open_LegacyFallback()
        {
            // 1. screen in the scene -> Interact creates the stash, opens the screen on its mirror
            //    container and does NOT auto-deposit.
            GameManager gm = NewGame();
            SetInstance(gm);
            CityState ash = gm.State.FindCity("ashford");
            BottleStocks.Add(ash.crate, "herb", 100, 30);
            StashContainerInteractable stash = NewStash("Hands_StashLocker", null);
            List<string> created = new List<string>();
            List<string> deposited = new List<string>();
            stash.Created += delegate(string id) { created.Add(id); };
            stash.Deposited += delegate(string p, int n) { deposited.Add(p + ":" + n); };
            Underlord.UI.ContainerScreenUI screen = Attach<Underlord.UI.ContainerScreenUI>("ContainerScreenUI");

            stash.Interact();
            Check.Equal("stash_1", stash.StashId, "stash created before the screen opens");
            Check.Seq(new[] { "stash_1" }, created, "Created raised once");
            Check.True(stash.Stash != null && !string.IsNullOrEmpty(stash.Stash.containerId), "stash has a mirror container id");
            Check.Seq(new[] { stash.Stash.containerId }, screen.OpenedContainers, "screen opened on the stash mirror container");
            Check.Equal(0, stash.Stash.count, "no auto-deposit when the screen opens");
            Check.Equal(30, StashRules.UnitsOf(ash.crate, "herb"), "crate untouched when the screen opens");
            Check.Equal(0, stash.LastDeposited, "LastDeposited 0 when the screen opens");
            Check.Equal(0, deposited.Count, "no Deposited event when the screen opens");

            // 2. screen refuses (returns false) -> legacy deposit path runs
            screen.ReturnValue = false;
            stash.Interact();
            Check.True(stash.LastResult.success, "legacy deposit ok when the screen declines");
            Check.Equal("herb", stash.Stash.productId, "legacy deposit product");
            Check.Equal(24, stash.Stash.count, "legacy deposit 24 (free capacity)");
            Check.Equal(6, StashRules.UnitsOf(ash.crate, "herb"), "crate 6 left");
            Check.Seq(new[] { "herb:24" }, deposited, "Deposited(herb, 24)");
            Check.Equal(2, screen.OpenedContainers.Count, "screen was tried again");

            // 3. flag off -> legacy path even with a screen in the scene
            SetInstance(null);
            GameManager gm2 = NewGame();
            SetInstance(gm2);
            CityState ash2 = gm2.State.FindCity("ashford");
            BottleStocks.Add(ash2.crate, "herb", 100, 10);
            StashContainerInteractable stash2 = NewStash("Hands_Trunk", StashKinds.Trunk);
            SetField(stash2, "openScreenOnInteract", false);
            int before = screen.OpenedContainers.Count;
            stash2.Interact();
            Check.Equal(10, stash2.Stash.count, "flag off: legacy deposit runs");
            Check.Equal(before, screen.OpenedContainers.Count, "flag off: screen not called");

            // 4. no screen in the scene at all -> legacy path (existing behaviour preserved)
            SetInstance(null);
            UnityEngine.Object.SceneObjects.Clear();
            GameManager gm3 = NewGame();
            SetInstance(gm3);
            CityState ash3 = gm3.State.FindCity("ashford");
            BottleStocks.Add(ash3.crate, "herb", 100, 7);
            StashContainerInteractable stash3 = NewStash("Hands_RoomStash", StashKinds.Room);
            stash3.Interact();
            Check.True(stash3.LastResult.success, "no screen: legacy deposit ok");
            Check.Equal(7, stash3.Stash.count, "no screen: 7 deposited");
            Check.Equal(0, StashRules.UnitsOf(ash3.crate, "herb"), "no screen: crate emptied of herb");
        }

        private static void ContainerScreen_RowViews_FromRealInputs_HotbarAndContainer()
        {
            GameManager gm = NewGame();
            AddStack(gm, "herb", new[] { "chili" }, 100, 10);
            AddStack(gm, "bourbon", null, 120, 3, "brick");
            ContainerState trunk = NewContainer(gm, ContainerKinds.Trunk, "ashford");
            string fb;
            Check.Equal(3, ContainerScreenActions.QuickMoveHotbarToContainer(gm, 1, trunk, out fb), "move the brick stack into the trunk");

            List<ContainerSlotView> hot = ContainerScreenFormat.HotbarColumns(ContainerScreenActions.HotbarInputs(gm), 8);
            Check.Equal(8, hot.Count, "hotbar 8 views");
            Check.Equal("Herb", hot[0].title, "hot slot 0 title");
            Check.Equal("Loose \u00B7 Q100 \u00B7 \u00D710", hot[0].subtitle, "hot slot 0 subtitle");
            Check.Equal(1, hot[0].ingredientCount, "hot slot 0 carries 1 ingredient");
            Check.True(hot[1].empty, "hot slot 1 empty after the move");
            Check.True(hot[7].empty, "hot slot 7 empty");

            List<ContainerSlotView> cont = ContainerScreenFormat.ContainerColumns(ContainerScreenActions.ContainerInputs(gm, trunk), trunk.maxSlots);
            Check.Equal(16, cont.Count, "trunk 16 views");
            Check.Equal("Bourbon", cont[0].title, "container slot 0 title");
            Check.Equal("Brick \u00B7 Q120 \u00B7 \u00D73", cont[0].subtitle, "container slot 0 subtitle");
            Check.Equal(60, cont[0].units, "brick 3 packs = 60 units");
            Check.True(cont[1].empty, "container slot 1 empty");
            Check.Equal("Empty", cont[15].title, "container pads to 16");
        }

        // ------------------------------------------------------------------ source guards

        private static void ContainerScreen_Static_SourceGuards()
        {
            string formatSrc = ReadSource("Gameplay/Economy/ContainerScreenFormat.cs");
            string actionsSrc = ReadSource("Gameplay/Economy/ContainerScreenActions.cs");
            string uiSrc = ReadSource("UI/ContainerScreenUI.cs");
            string stashSrc = ReadSource("Gameplay/Interactables/Hands/StashContainerInteractable.cs");

            // formatter is pure BCL: no UnityEngine, no Core, no IO
            string[] formatUsings = { "using System;", "using System.Collections.Generic;", "using System.Globalization;", "using System.Text;" };
            string[] fmt = formatSrc.Split('\n');
            for (int i = 0; i < fmt.Length; i++)
            {
                string line = fmt[i].Trim();
                if (!line.StartsWith("using ")) continue;
                Check.True(Array.IndexOf(formatUsings, line) >= 0, "ContainerScreenFormat only uses BCL usings: " + line);
            }
            Check.False(CodeOnly(formatSrc).Contains("UnityEngine"), "ContainerScreenFormat has no UnityEngine");
            Check.False(CodeOnly(formatSrc).Contains("Underlord.Core"), "ContainerScreenFormat has no Core");
            Check.False(CodeOnly(formatSrc).Contains("System.Random") || formatSrc.Contains("DateTime") || formatSrc.Contains("Guid"), "ContainerScreenFormat has no dice/clocks");

            // actions: engine-free, mutates through Core API only
            Check.False(CodeOnly(actionsSrc).Contains("UnityEngine"), "ContainerScreenActions has no UnityEngine");
            Check.True(actionsSrc.Contains("ContainerRules.Add(") && actionsSrc.Contains("ContainerRules.Remove("), "actions use ContainerRules.Add / Remove");
            Check.True(actionsSrc.Contains("gm.TryAddBottle("), "container -> hotbar uses GameManager.TryAddBottle");
            Check.True(actionsSrc.Contains("GameEvents.RaiseBottlesChanged("), "hotbar edits raise OnBottlesChanged like GameManager");
            Check.True(actionsSrc.Contains("BottleStocks.FindIndex("), "merge uses BottleStocks.FindIndex");
            Check.True(actionsSrc.Contains("ItemStacks.StackKey(") && actionsSrc.Contains("ItemStacks.Product("), "uses ItemStacks keys/products");
            Check.False(actionsSrc.Contains("System.Random") || actionsSrc.Contains("DateTime") || actionsSrc.Contains("Guid"), "actions have no dice/clocks");

            // UI: runtime-built legacy uGUI, IsVisible/IsOpen, pause-friendly, no state writes
            Check.True(uiSrc.Contains("public bool IsVisible { get { return IsOpen; } }"), "ContainerScreenUI exposes IsVisible");
            Check.True(uiSrc.Contains("public bool IsOpen { get; private set; }"), "ContainerScreenUI exposes IsOpen");
            Check.True(uiSrc.Contains("public void Open(ContainerState container, string kind)"), "Open(container, kind)");
            Check.True(uiSrc.Contains("public bool OpenFor(GameManager gm, string containerIdOrKind)"), "OpenFor(gm, idOrKind)");
            Check.True(uiSrc.Contains("public bool OpenForContainer(string containerId)"), "OpenForContainer reflection hook");
            Check.True(uiSrc.Contains("public void Close()"), "Close()");
            Check.True(uiSrc.Contains("UiKit.Round16()") && uiSrc.Contains("UiKit.Round8()") && uiSrc.Contains("UiKit.Outline16()"), "uses the UiKit sprite kit");
            Check.True(uiSrc.Contains("GameEvents.OnStateReplaced") && uiSrc.Contains("GameEvents.OnBottlesChanged"), "subscribes to state + bottle events");
            Check.True(uiSrc.Contains("ENABLE_LEGACY_INPUT_MANAGER"), "legacy Input guarded");
            Check.True(uiSrc.Contains("ContainerScreenFormat.KeyAction("), "keys routed through the pure KeyAction map");
            Check.True(uiSrc.Contains("IPointerClickHandler"), "mouse clicks via EventSystem pointer handler");
            Check.True(uiSrc.Contains("ContainerScreenActions.QuickMoveHotbarToContainer(") && uiSrc.Contains("ContainerScreenActions.QuickMoveContainerToHotbar("), "quick-move through ContainerScreenActions");
            Check.True(uiSrc.Contains("ContainerScreenActions.SplitHotbar(") && uiSrc.Contains("ContainerScreenActions.SplitContainer("), "split through ContainerScreenActions");
            string uiCode = CodeOnly(uiSrc);
            Check.False(uiCode.Contains("dirtyCash =") || uiCode.Contains("cleanCash =") || uiCode.Contains(".bottles.Add(") || uiCode.Contains(".stacks.Add("), "UI does not mutate Core state directly");
            Check.False(uiCode.Contains("IconSprites."), "UI does not compile-depend on Juno's IconSprites");
            Check.True(uiSrc.Contains("Resources.Load<Sprite>"), "product icons loaded from Resources when present");
            Check.True(uiSrc.Contains("ContainerScreenFormat.LockedTitle") || uiSrc.Contains("LockedTitle"), "locked hotbar slots rendered");

            // additive stash hook kept legacy path intact
            Check.True(stashSrc.Contains("openScreenOnInteract"), "stash has the additive openScreenOnInteract flag");
            Check.True(stashSrc.Contains("Underlord.UI.ContainerScreenUI"), "stash resolves ContainerScreenUI by full type name");
            Check.True(stashSrc.Contains("OpenForContainer"), "stash calls OpenForContainer by reflection");
            Check.True(stashSrc.Contains("TryOpenContainerScreen(stash)"), "Interact calls TryOpenContainerScreen");
            Check.True(stashSrc.Contains("TryDepositStash(") && stashSrc.Contains("TryCreateStash(") && stashSrc.Contains("TryWithdrawStash("), "legacy deposit / withdraw paths intact");
            Check.False(CodeOnly(stashSrc).Contains("using Underlord.UI"), "UL.Gameplay still does not reference UL.UI");
            Check.False(CodeOnly(stashSrc).Contains("ContainerScreenUI screen"), "no compile-time UL.UI field in the stash interactable");
        }
    }
}
