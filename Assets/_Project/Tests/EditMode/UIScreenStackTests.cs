#if UNITY_EDITOR
// UNITY_EDITOR guard (same as PauseMenuFormatTests): UIScreenRules / UIScreenStackCore / IScreen
// live in Scripts/Gameplay/Economy/UIScreenRules.cs (namespace Underlord.UI, assembly UL.Gameplay,
// pure BCL). Tools/CoreVerifier compiles Tests/EditMode/** engine-free WITHOUT the gameplay
// assembly, so this file is compiled out there; Tools/WarRoomVerifier + Unity's EditMode Test
// Runner compile it in.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Pure tests for the four-phase UI stack: the layer policy table, the built-in panel
    /// classification (LayerFor / ScreenIdFor / InputMapForType), and the stack model
    /// (UIScreenStackCore: register / unregister / sync, top by layer + sort + open sequence,
    /// nested lower layers, multiple layers, null safety). The Unity shell (cursor / timeScale /
    /// reflection adapters) is covered by the temp harness.
    /// </summary>
    [TestFixture]
    public class UIScreenStackTests
    {
        private sealed class FakeScreen : IScreen
        {
            public string Id = "fake";
            public UILayer L = UILayer.LiveOverlay;
            public bool Open;
            public bool Blocks = true;
            public bool Pauses;
            public UIInputMap Map = UIInputMap.UI_Live;
            public int Order;

            public string ScreenId { get { return Id; } }
            public UILayer Layer { get { return L; } }
            public bool IsOpen { get { return Open; } }
            public bool BlocksWorldInput { get { return Blocks; } }
            public bool PausesTime { get { return Pauses; } }
            public UIInputMap InputMap { get { return Map; } }
            public int SortOrder { get { return Order; } }
        }

        private static FakeScreen Screen(string id, UILayer layer)
        {
            FakeScreen s = new FakeScreen();
            s.Id = id;
            s.L = layer;
            s.Map = UIScreenRules.InputMapFor(layer);
            s.Blocks = UIScreenRules.BlocksWorldInputFor(layer);
            s.Pauses = UIScreenRules.PausesTime(layer);
            return s;
        }

        // ------------------------------------------------------------------ layer policy table

        [Test]
        public void LayerTable_WorldHud()
        {
            Assert.AreEqual(UILayer.WorldHud, (UILayer)0);
            Assert.IsTrue(UIScreenRules.CursorLocked(UILayer.WorldHud), "cursor locked at WorldHud");
            Assert.IsFalse(UIScreenRules.CursorFree(UILayer.WorldHud), "cursor not free at WorldHud");
            Assert.IsFalse(UIScreenRules.PausesTime(UILayer.WorldHud), "WorldHud does not pause time");
            Assert.AreEqual(1f, UIScreenRules.TimeScaleFor(UILayer.WorldHud), 0.0001f, "WorldHud timeScale 1.0");
            Assert.AreEqual(UIInputMap.Gameplay, UIScreenRules.InputMapFor(UILayer.WorldHud), "WorldHud map Gameplay");
            Assert.IsFalse(UIScreenRules.BlocksWorldInputFor(UILayer.WorldHud), "WorldHud does not block world input");
        }

        [Test]
        public void LayerTable_LiveOverlay()
        {
            Assert.AreEqual(UILayer.LiveOverlay, (UILayer)1);
            Assert.IsFalse(UIScreenRules.CursorLocked(UILayer.LiveOverlay), "cursor not locked at LiveOverlay");
            Assert.IsTrue(UIScreenRules.CursorFree(UILayer.LiveOverlay), "cursor free at LiveOverlay");
            Assert.IsFalse(UIScreenRules.PausesTime(UILayer.LiveOverlay), "LiveOverlay keeps the curfew live (no time pause)");
            Assert.AreEqual(1f, UIScreenRules.TimeScaleFor(UILayer.LiveOverlay), 0.0001f, "LiveOverlay timeScale 1.0");
            Assert.AreEqual(UIInputMap.UI_Live, UIScreenRules.InputMapFor(UILayer.LiveOverlay), "LiveOverlay map UI_Live");
            Assert.IsTrue(UIScreenRules.BlocksWorldInputFor(UILayer.LiveOverlay), "LiveOverlay blocks world input");
        }

        [Test]
        public void LayerTable_Meta()
        {
            Assert.AreEqual(UILayer.Meta, (UILayer)2);
            Assert.IsTrue(UIScreenRules.CursorFree(UILayer.Meta), "cursor free at Meta");
            Assert.IsTrue(UIScreenRules.PausesTime(UILayer.Meta), "Meta pauses time");
            Assert.AreEqual(0f, UIScreenRules.TimeScaleFor(UILayer.Meta), 0.0001f, "Meta timeScale 0.0");
            Assert.AreEqual(UIInputMap.UI_Modal, UIScreenRules.InputMapFor(UILayer.Meta), "Meta map UI_Modal");
            Assert.IsTrue(UIScreenRules.BlocksWorldInputFor(UILayer.Meta), "Meta blocks world input");
        }

        [Test]
        public void LayerTable_System()
        {
            Assert.AreEqual(UILayer.System, (UILayer)3);
            Assert.IsTrue(UIScreenRules.CursorFree(UILayer.System), "cursor free at System");
            Assert.IsTrue(UIScreenRules.PausesTime(UILayer.System), "System pauses time");
            Assert.AreEqual(0f, UIScreenRules.TimeScaleFor(UILayer.System), 0.0001f, "System timeScale 0.0");
            Assert.AreEqual(UIInputMap.UI_System, UIScreenRules.InputMapFor(UILayer.System), "System map UI_System");
            Assert.IsTrue(UIScreenRules.BlocksWorldInputFor(UILayer.System), "System blocks world input");
            Assert.AreEqual(4, UIScreenRules.LayerCount, "4 layers");
        }

        [Test]
        public void LayerFor_LiveOverlayPanels()
        {
            Assert.AreEqual(UILayer.LiveOverlay, UIScreenRules.LayerFor("PhoneController"), "PhoneController");
            Assert.AreEqual(UILayer.LiveOverlay, UIScreenRules.LayerFor("PhoneTabsUI"), "PhoneTabsUI");
            Assert.AreEqual(UILayer.LiveOverlay, UIScreenRules.LayerFor("DialogueUI"), "DialogueUI");
            Assert.AreEqual(UILayer.LiveOverlay, UIScreenRules.LayerFor("DialogueRunner"), "DialogueRunner");
            Assert.AreEqual(UILayer.LiveOverlay, UIScreenRules.LayerFor("MinigameHudController"), "MinigameHudController");
            Assert.AreEqual(UILayer.LiveOverlay, UIScreenRules.LayerFor("MinigameTemplateHud"), "MinigameTemplateHud");
            Assert.AreEqual(UILayer.LiveOverlay, UIScreenRules.LayerFor("WorldMapController"), "WorldMapController");
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("TitleScreenUI"), "TitleScreenUI (main menu is Layer 2: world frozen, cursor free)");
        }

        [Test]
        public void LayerFor_MetaPanels()
        {
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("WarRoomUI"), "WarRoomUI");
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("CrisisModalUI"), "CrisisModalUI");
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("CharacterSelectUI"), "CharacterSelectUI");
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("SitDownUI"), "SitDownUI");
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("EndingUI"), "EndingUI");
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("AwayDigestUI"), "AwayDigestUI");
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("RunOutcomeUI"), "RunOutcomeUI");
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("WorldReportUI"), "WorldReportUI");
        }

        [Test]
        public void LayerFor_SystemPanels()
        {
            Assert.AreEqual(UILayer.System, UIScreenRules.LayerFor("PauseMenuUI"), "PauseMenuUI");
            Assert.AreEqual(UILayer.System, UIScreenRules.LayerFor("SettingsUI"), "SettingsUI");
            Assert.AreEqual(UILayer.System, UIScreenRules.LayerFor("SaveSlotsUI"), "SaveSlotsUI");
            Assert.AreEqual(UILayer.System, UIScreenRules.LayerFor("SaveLoadUI"), "SaveLoadUI");
            Assert.AreEqual(UILayer.System, UIScreenRules.LayerFor("ConfirmModalUI"), "ConfirmModalUI");
            Assert.AreEqual(UILayer.System, UIScreenRules.LayerFor("ConfirmDialogUI"), "ConfirmDialogUI");
        }

        [Test]
        public void LayerFor_Phase1Screens()
        {
            Assert.AreEqual(UILayer.LiveOverlay, UIScreenRules.LayerFor("ContainerScreenUI"), "ContainerScreenUI -> LiveOverlay");
            Assert.AreEqual("container_screen", UIScreenRules.ScreenIdFor("ContainerScreenUI"), "ContainerScreenUI id");
            Assert.AreEqual(UIInputMap.UI_Live, UIScreenRules.InputMapForType("ContainerScreenUI"), "container screen map UI_Live");
            Assert.IsTrue(UIScreenRules.IsKnownScreenType("ContainerScreenUI"), "ContainerScreenUI known");
            Assert.AreEqual(UILayer.System, UIScreenRules.LayerFor("SaveLoadUI"), "SaveLoadUI -> System");
            Assert.AreEqual("save_load", UIScreenRules.ScreenIdFor("SaveLoadUI"), "SaveLoadUI id");
            Assert.AreEqual(UIInputMap.UI_System, UIScreenRules.InputMapForType("SaveLoadUI"), "SaveLoadUI map UI_System");
            Assert.AreEqual(UILayer.System, UIScreenRules.LayerFor("SettingsUI"), "SettingsUI -> System");
            Assert.AreEqual("settings", UIScreenRules.ScreenIdFor("SettingsUI"), "SettingsUI id");
            Assert.AreEqual(UILayer.System, UIScreenRules.LayerFor("PauseMenuUI"), "PauseMenuUI -> System");
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("TitleScreenUI"), "TitleScreenUI -> Meta (main menu freezes the world behind it)");
            Assert.AreEqual("title", UIScreenRules.ScreenIdFor("TitleScreenUI"), "TitleScreenUI id");
            Assert.AreEqual(UIInputMap.UI_Modal, UIScreenRules.InputMapForType("TitleScreenUI"), "title map UI_Modal");
            Assert.AreEqual(UILayer.LiveOverlay, UIScreenRules.LayerFor("VendorScreenUI"), "VendorScreenUI -> LiveOverlay (Phase 2 vendor counter)");
            Assert.AreEqual("vendor_counter", UIScreenRules.ScreenIdFor("VendorScreenUI"), "VendorScreenUI id vendor_counter");
            Assert.AreEqual(UIInputMap.UI_Live, UIScreenRules.InputMapForType("VendorScreenUI"), "vendor counter map UI_Live");
            Assert.IsTrue(UIScreenRules.IsKnownScreenType("VendorScreenUI"), "VendorScreenUI known");
        }

        [Test]
        public void Classification_Phase2Panels()
        {
            // LiveOverlay (cursor free, timeScale stays 1.0)
            Assert.AreEqual(UILayer.LiveOverlay, UIScreenRules.LayerFor("RecipeBenchUI"), "RecipeBenchUI -> LiveOverlay");
            Assert.AreEqual("recipe_bench", UIScreenRules.ScreenIdFor("RecipeBenchUI"), "RecipeBenchUI id recipe_bench");
            Assert.AreEqual(UIInputMap.UI_Live, UIScreenRules.InputMapForType("RecipeBenchUI"), "recipe bench map UI_Live");
            // Meta (timeScale 0)
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("BustedUI"), "BustedUI -> Meta");
            Assert.AreEqual("busted", UIScreenRules.ScreenIdFor("BustedUI"), "BustedUI id busted");
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("StaffClipboardUI"), "StaffClipboardUI -> Meta");
            Assert.AreEqual("staff_clipboard", UIScreenRules.ScreenIdFor("StaffClipboardUI"), "StaffClipboardUI id staff_clipboard");
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("TributePromptUI"), "TributePromptUI -> Meta");
            Assert.AreEqual("tribute", UIScreenRules.ScreenIdFor("TributePromptUI"), "TributePromptUI id tribute");
            Assert.AreEqual(UIInputMap.UI_Modal, UIScreenRules.InputMapForType("BustedUI"), "busted map UI_Modal");
            Assert.AreEqual(UIInputMap.UI_Modal, UIScreenRules.InputMapForType("StaffClipboardUI"), "staff clipboard map UI_Modal");
            Assert.AreEqual(UIInputMap.UI_Modal, UIScreenRules.InputMapForType("TributePromptUI"), "tribute map UI_Modal");
            Assert.IsTrue(UIScreenRules.IsKnownScreenType("BustedUI"), "BustedUI known");
            Assert.IsTrue(UIScreenRules.IsKnownScreenType("RecipeBenchUI"), "RecipeBenchUI known");
            Assert.IsTrue(UIScreenRules.IsKnownScreenType("StaffClipboardUI"), "StaffClipboardUI known");
            Assert.IsTrue(UIScreenRules.IsKnownScreenType("TributePromptUI"), "TributePromptUI known");
            // full-name inputs resolve too
            Assert.AreEqual("recipe_bench", UIScreenRules.ScreenIdFor("Underlord.UI.RecipeBenchUI"), "namespace-qualified name");
            Assert.IsFalse(UIScreenRules.IsKnownScreenType("BustedUIFake"), "unknown near-miss not classified");
        }

        [Test]
        public void Classification_Phase3Panels()
        {
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("ReadingUI"), "ReadingUI -> Meta");
            Assert.AreEqual("reading", UIScreenRules.ScreenIdFor("ReadingUI"), "ReadingUI id reading");
            Assert.AreEqual(UIInputMap.UI_Modal, UIScreenRules.InputMapForType("ReadingUI"), "ReadingUI map UI_Modal");
            Assert.IsTrue(UIScreenRules.IsKnownScreenType("ReadingUI"), "ReadingUI known");
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("CharterBoardUI"), "CharterBoardUI -> Meta");
            Assert.AreEqual("charter_board", UIScreenRules.ScreenIdFor("CharterBoardUI"), "CharterBoardUI id charter_board");
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("ContactsDossierUI"), "ContactsDossierUI -> Meta");
            Assert.AreEqual("contacts_dossier", UIScreenRules.ScreenIdFor("ContactsDossierUI"), "ContactsDossierUI id contacts_dossier");
            // T-56 confirm popup: System "confirm"
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("CreditsUI"), "CreditsUI -> Meta");
            Assert.AreEqual("credits", UIScreenRules.ScreenIdFor("CreditsUI"), "CreditsUI id credits");
            Assert.AreEqual(UIInputMap.UI_Modal, UIScreenRules.InputMapForType("CreditsUI"), "CreditsUI map UI_Modal");
            Assert.IsTrue(UIScreenRules.IsKnownScreenType("CreditsUI"), "CreditsUI known");
            Assert.AreEqual(UILayer.System, UIScreenRules.LayerFor("ConfirmModalUI"), "ConfirmModalUI -> System");
            Assert.AreEqual("confirm", UIScreenRules.ScreenIdFor("ConfirmModalUI"), "ConfirmModalUI id confirm");
            Assert.AreEqual(UIInputMap.UI_System, UIScreenRules.InputMapForType("ConfirmModalUI"), "ConfirmModalUI map UI_System");
            // Inventory screen ("DUFFEL BAG", [I]): Meta "inventory" (cursor free, UI_Modal, timeScale 0, hides the HUD)
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("InventoryUI"), "InventoryUI -> Meta");
            Assert.AreEqual("inventory", UIScreenRules.ScreenIdFor("InventoryUI"), "InventoryUI id inventory");
            Assert.AreEqual(UIInputMap.UI_Modal, UIScreenRules.InputMapForType("InventoryUI"), "InventoryUI map UI_Modal");
            Assert.IsTrue(UIScreenRules.IsKnownScreenType("InventoryUI"), "InventoryUI known");
        }

        [Test]
        public void IsTop_AndAnyScreenAbove_AndPausingOther()
        {
            UIScreenStackCore core = new UIScreenStackCore();
            FakeScreen pause = Screen("pause_menu", UILayer.System);
            pause.Order = 0;
            FakeScreen saveLoad = Screen("save_load", UILayer.System);
            saveLoad.Order = 5;
            FakeScreen vendor = Screen("vendor_counter", UILayer.LiveOverlay);
            vendor.Pauses = false;
            Assert.IsFalse(core.IsTop(null), "null screen is never top");
            Assert.IsTrue(core.IsTop(pause), "nothing open -> IsTop true");
            Assert.IsFalse(core.AnyScreenAbove(pause), "nothing open -> nothing above");

            core.Register(pause);
            core.Register(saveLoad);
            core.Register(vendor);
            core.SyncAll();
            Assert.IsTrue(core.IsTop(pause), "registered but closed -> nothing open -> top");
            Assert.IsFalse(core.AnyScreenAbove(pause));

            pause.Open = true;
            core.Sync(pause);
            Assert.IsTrue(core.IsTop(pause), "pause open alone -> top");
            Assert.IsFalse(core.AnyScreenAbove(pause));
            Assert.IsFalse(core.AnyOpenPausingOtherThan(pause), "no other pausing screen");

            saveLoad.Open = true;
            core.Sync(saveLoad);
            Assert.IsFalse(core.IsTop(pause), "save_load (sort 5) is above pause (sort 0)");
            Assert.IsTrue(core.IsTop(saveLoad), "save_load top");
            Assert.IsTrue(core.AnyScreenAbove(pause), "save_load above pause");
            Assert.IsFalse(core.AnyScreenAbove(saveLoad), "nothing above save_load");
            Assert.IsTrue(core.AnyOpenPausingOtherThan(pause), "save_load still pauses while pause closes");
            Assert.IsTrue(core.AnyOpenPausingOtherThan(saveLoad), "pause still pauses while save_load closes");

            vendor.Open = true;
            core.Sync(vendor);
            Assert.IsFalse(core.IsTop(vendor), "offer (LiveOverlay) cannot outrank open System screens");
            Assert.IsTrue(core.IsTop(saveLoad), "top stays save_load");

            vendor.Open = false;
            saveLoad.Open = false;
            core.Sync(vendor);
            core.Sync(saveLoad);
            Assert.IsTrue(core.IsTop(pause), "pause top again");
            Assert.AreEqual(2, core.CloseCounter, "two open -> closed transitions counted");

            pause.Open = false;
            core.Sync(pause);
            Assert.IsTrue(core.IsTop(pause), "nothing open -> IsTop true again");
            Assert.IsTrue(core.AnyScreenAbove(pause) == false);
            Assert.AreEqual(3, core.CloseCounter);
            Assert.AreEqual(0, core.OpenCount);
            // unregistering an open screen counts as a close; unregistering a closed one does not
            FakeScreen other = Screen("other", UILayer.LiveOverlay);
            core.Register(other);
            other.Open = true;
            core.Sync(other);
            Assert.IsTrue(core.Unregister(other));
            Assert.AreEqual(4, core.CloseCounter, "unregistering an open screen counts as a close");
            Assert.IsTrue(core.IsTop(pause), "nothing open after unregister -> IsTop");
        }

        [Test]
        public void LayerFor_NamespaceNestedAndUnknownNames()
        {
            Assert.AreEqual(UILayer.Meta, UIScreenRules.LayerFor("Underlord.UI.WarRoomUI"), "namespace-qualified name");
            Assert.AreEqual(UILayer.System, UIScreenRules.LayerFor("Outer+PauseMenuUI"), "nested type name");
            Assert.AreEqual("WarRoomUI", UIScreenRules.ShortTypeName("Underlord.UI.WarRoomUI"), "short name");
            Assert.AreEqual("PauseMenuUI", UIScreenRules.ShortTypeName("Outer+PauseMenuUI"), "short nested name");
            Assert.AreEqual(UILayer.WorldHud, UIScreenRules.LayerFor("HudToastUI"), "toasts are not a screen");
            Assert.AreEqual(UILayer.WorldHud, UIScreenRules.LayerFor("StoryTrackerUI"), "tracker is not a screen");
            Assert.AreEqual(UILayer.WorldHud, UIScreenRules.LayerFor("SomeRandomThing"), "unknown -> WorldHud");
            Assert.AreEqual(UILayer.WorldHud, UIScreenRules.LayerFor(""), "empty -> WorldHud");
            Assert.AreEqual(UILayer.WorldHud, UIScreenRules.LayerFor(null), "null -> WorldHud");
            Assert.IsFalse(UIScreenRules.IsKnownScreenType("SomeRandomThing"), "unknown not known");
            Assert.IsFalse(UIScreenRules.IsKnownScreenType(null), "null not known");
            Assert.IsTrue(UIScreenRules.IsKnownScreenType("PauseMenuUI"), "PauseMenuUI known");
        }

        [Test]
        public void ScreenIdFor_BuiltIns()
        {
            Assert.AreEqual("phone", UIScreenRules.ScreenIdFor("PhoneController"));
            Assert.AreEqual("phone_tabs", UIScreenRules.ScreenIdFor("PhoneTabsUI"));
            Assert.AreEqual("dialogue", UIScreenRules.ScreenIdFor("DialogueUI"));
            Assert.AreEqual("dialogue", UIScreenRules.ScreenIdFor("DialogueRunner"));
            Assert.AreEqual("minigame", UIScreenRules.ScreenIdFor("MinigameHudController"));
            Assert.AreEqual("minigame_template", UIScreenRules.ScreenIdFor("MinigameTemplateHud"));
            Assert.AreEqual("world_map", UIScreenRules.ScreenIdFor("WorldMapController"));
            Assert.AreEqual("title", UIScreenRules.ScreenIdFor("TitleScreenUI"));
            Assert.AreEqual("war_room", UIScreenRules.ScreenIdFor("WarRoomUI"));
            Assert.AreEqual("crisis", UIScreenRules.ScreenIdFor("CrisisModalUI"));
            Assert.AreEqual("character_select", UIScreenRules.ScreenIdFor("CharacterSelectUI"));
            Assert.AreEqual("sit_down", UIScreenRules.ScreenIdFor("SitDownUI"));
            Assert.AreEqual("ending", UIScreenRules.ScreenIdFor("EndingUI"));
            Assert.AreEqual("away_digest", UIScreenRules.ScreenIdFor("AwayDigestUI"));
            Assert.AreEqual("run_outcome", UIScreenRules.ScreenIdFor("RunOutcomeUI"));
            Assert.AreEqual("world_report", UIScreenRules.ScreenIdFor("WorldReportUI"));
            Assert.AreEqual("pause_menu", UIScreenRules.ScreenIdFor("PauseMenuUI"));
            Assert.AreEqual("settings", UIScreenRules.ScreenIdFor("SettingsUI"));
            Assert.AreEqual("save_load", UIScreenRules.ScreenIdFor("SaveSlotsUI"));
            Assert.AreEqual("", UIScreenRules.ScreenIdFor("Unknown"));
            Assert.AreEqual("", UIScreenRules.ScreenIdFor(null));
        }

        [Test]
        public void InputMapForType_MinigamePanelsUseMinigameMap()
        {
            Assert.AreEqual(UIInputMap.Minigame, UIScreenRules.InputMapForType("MinigameHudController"), "minigame HUD -> Minigame");
            Assert.AreEqual(UIInputMap.Minigame, UIScreenRules.InputMapForType("MinigameTemplateHud"), "minigame template -> Minigame");
            Assert.IsTrue(UIScreenRules.IsMinigameType("MinigameHudController"), "minigame type");
            Assert.IsTrue(UIScreenRules.IsMinigameType("MinigameTemplateHud"), "minigame template type");
            Assert.IsFalse(UIScreenRules.IsMinigameType("PhoneController"), "phone is not a minigame type");
            Assert.AreEqual(UIInputMap.UI_Live, UIScreenRules.InputMapForType("PhoneController"), "phone -> UI_Live");
            Assert.AreEqual(UIInputMap.UI_Modal, UIScreenRules.InputMapForType("WarRoomUI"), "war room -> UI_Modal");
            Assert.AreEqual(UIInputMap.UI_System, UIScreenRules.InputMapForType("PauseMenuUI"), "pause -> UI_System");
            Assert.AreEqual(UIInputMap.Gameplay, UIScreenRules.InputMapForType("Unknown"), "unknown -> Gameplay");
            Assert.AreEqual(UIInputMap.Gameplay, UIScreenRules.InputMapForType(null), "null -> Gameplay");
        }

        // ------------------------------------------------------------------ stack model

        [Test]
        public void Register_NullAndDuplicateSafety()
        {
            UIScreenStackCore core = new UIScreenStackCore();
            Assert.IsFalse(core.Register(null), "Register(null) false");
            FakeScreen s = Screen("pause_x", UILayer.System);
            Assert.IsTrue(core.Register(s), "first Register true");
            Assert.IsFalse(core.Register(s), "duplicate instance false");
            Assert.AreEqual(1, core.RegisteredCount, "1 registered");
            FakeScreen twin = Screen("pause_x", UILayer.System);
            Assert.IsTrue(core.Register(twin), "same id different instance allowed");
            Assert.AreEqual(2, core.RegisteredCount, "2 registered");
            Assert.IsFalse(core.Unregister((IScreen)null), "Unregister(null) false");
            Assert.IsFalse(core.Unregister(Screen("ghost", UILayer.Meta)), "unregistered instance false");
            Assert.IsFalse(core.Sync(null), "Sync(null) false");
            Assert.IsFalse(core.Sync(Screen("ghost", UILayer.Meta)), "Sync unknown false");
            Assert.IsFalse(core.IsOpen(null), "IsOpen(null) false");
            Assert.IsFalse(core.IsOpen(""), "IsOpen(\"\") false");
            Assert.IsNull(core.Open("ghost"), "Open(unknown) null");
            Assert.IsNull(core.TopScreen, "no top with everything closed");
            Assert.AreEqual(UILayer.WorldHud, core.CurrentLayer, "WorldHud with everything closed");
            Assert.AreEqual(UIInputMap.Gameplay, core.CurrentInputMap, "Gameplay map with everything closed");
            Assert.IsFalse(core.WorldInputBlocked, "world input not blocked when closed");
            Assert.IsFalse(core.TimePaused, "not paused when closed");
            Assert.IsFalse(core.CursorFree, "cursor locked when closed");
            Assert.AreEqual(1f, core.TimeScale, 0.0001f, "timeScale 1 when closed");
        }

        [Test]
        public void PushPop_TopAndPolicyChange()
        {
            UIScreenStackCore core = new UIScreenStackCore();
            FakeScreen phone = Screen("phone", UILayer.LiveOverlay);
            core.Register(phone);
            int v0 = core.StateVersion;
            phone.Open = true;
            Assert.IsTrue(core.Sync(phone), "opening the LiveOverlay screen changes state");
            Assert.Greater(core.StateVersion, v0, "StateVersion bumped");
            Assert.AreSame(phone, core.TopScreen, "top = phone");
            Assert.AreEqual(UILayer.LiveOverlay, core.CurrentLayer, "layer LiveOverlay");
            Assert.AreEqual(UIInputMap.UI_Live, core.CurrentInputMap, "map UI_Live");
            Assert.IsTrue(core.WorldInputBlocked, "world input blocked");
            Assert.IsFalse(core.TimePaused, "LiveOverlay does not pause time");
            Assert.AreEqual(1f, core.TimeScale, 0.0001f, "timeScale stays 1.0 for LiveOverlay");
            Assert.IsTrue(core.CursorFree, "cursor free");
            Assert.AreEqual(1, core.OpenCount, "1 open");
            Assert.IsTrue(core.IsOpen("phone"), "IsOpen(phone)");
            Assert.AreSame(phone, core.Open("phone"), "Open(phone)");
            Assert.IsFalse(core.Sync(phone), "syncing without a change returns false");
            phone.Open = false;
            Assert.IsTrue(core.Sync(phone), "closing changes state");
            Assert.IsNull(core.TopScreen, "no top after close");
            Assert.AreEqual(UILayer.WorldHud, core.CurrentLayer, "back to WorldHud");
            Assert.IsFalse(core.WorldInputBlocked, "world input unblocked");
            Assert.IsFalse(core.CursorFree, "cursor locked again");
            Assert.AreEqual(0, core.OpenCount, "0 open");
        }

        [Test]
        public void TopByLayer_OverSortOrderAndOpenSequence()
        {
            UIScreenStackCore core = new UIScreenStackCore();
            FakeScreen phone = Screen("phone", UILayer.LiveOverlay);
            FakeScreen war = Screen("war_room", UILayer.Meta);
            core.Register(phone);
            core.Register(war);
            phone.Open = true;
            war.Open = true;
            core.SyncAll();
            Assert.AreSame(war, core.TopScreen, "Meta beats LiveOverlay");
            Assert.AreEqual(UILayer.Meta, core.CurrentLayer, "layer Meta");
            Assert.AreEqual(UIInputMap.UI_Modal, core.CurrentInputMap, "map UI_Modal");
            Assert.IsTrue(core.TimePaused, "Meta pauses time");
            Assert.AreEqual(0f, core.TimeScale, 0.0001f, "timeScale 0");
            Assert.AreEqual(2, core.OpenCount, "2 open");
            // same layer: higher SortOrder wins
            FakeScreen a = Screen("a", UILayer.Meta);
            FakeScreen b = Screen("b", UILayer.Meta);
            b.Order = 5;
            core.Register(a);
            core.Register(b);
            a.Open = true;
            b.Open = true;
            core.SyncAll();
            Assert.AreSame(b, core.TopScreen, "SortOrder 5 beats 0 within Meta");
            // same layer + sort: the later opened wins
            a.Order = 5;
            b.Order = 5;
            a.Open = false;
            core.Sync(a);
            a.Open = true;
            core.Sync(a);
            Assert.AreSame(a, core.TopScreen, "re-opened screen wins the same-layer tie");
            Assert.AreSame(a, core.OpenScreens[core.OpenScreens.Count - 1], "OpenScreens is bottom -> top");
            Assert.AreSame(b, core.OpenScreens[core.OpenScreens.Count - 2], "open sequence order");
        }

        [Test]
        public void NestedLowerLayer_UnderHigherScreen_KeepsHigherPolicy()
        {
            UIScreenStackCore core = new UIScreenStackCore();
            FakeScreen war = Screen("war_room", UILayer.Meta);
            FakeScreen phone = Screen("phone", UILayer.LiveOverlay);
            core.Register(war);
            core.Register(phone);
            war.Open = true;
            core.Sync(war);
            Assert.IsTrue(core.TimePaused, "Meta paused");
            phone.Open = true; // a LiveOverlay screen opens while Meta is up
            core.Sync(phone);
            Assert.AreSame(war, core.TopScreen, "Meta stays on top");
            Assert.AreEqual(UILayer.Meta, core.CurrentLayer, "layer still Meta");
            Assert.AreEqual(UIInputMap.UI_Modal, core.CurrentInputMap, "map still UI_Modal");
            Assert.IsTrue(core.TimePaused, "time still paused");
            Assert.IsTrue(core.WorldInputBlocked, "world input still blocked");
            Assert.AreEqual(2, core.OpenCount, "both open");
            Assert.IsTrue(core.IsOpen("phone"), "lower layer is still open");
            phone.Open = false;
            core.Sync(phone);
            Assert.AreSame(war, core.TopScreen, "Meta still top after the lower screen closes");
            war.Open = false;
            core.Sync(war);
            Assert.IsNull(core.TopScreen, "nothing open");
            Assert.IsFalse(core.TimePaused, "unpaused after Meta closes");
        }

        [Test]
        public void MultipleLayers_PopFallsBackToNextLayer()
        {
            UIScreenStackCore core = new UIScreenStackCore();
            FakeScreen map = Screen("world_map", UILayer.LiveOverlay);
            FakeScreen report = Screen("world_report", UILayer.Meta);
            FakeScreen pause = Screen("pause_menu", UILayer.System);
            core.Register(map);
            core.Register(report);
            core.Register(pause);
            map.Open = true;
            report.Open = true;
            pause.Open = true;
            core.SyncAll();
            Assert.AreSame(pause, core.TopScreen, "System on top");
            Assert.AreEqual(UIInputMap.UI_System, core.CurrentInputMap, "map UI_System");
            Assert.AreEqual(3, core.OpenCount, "3 open");
            Assert.AreEqual("world_map", core.OpenScreens[0].ScreenId, "OpenScreens[0] = LiveOverlay");
            Assert.AreEqual("world_report", core.OpenScreens[1].ScreenId, "OpenScreens[1] = Meta");
            Assert.AreEqual("pause_menu", core.OpenScreens[2].ScreenId, "OpenScreens[2] = System");
            pause.Open = false;
            core.Sync(pause);
            Assert.AreSame(report, core.TopScreen, "falls back to Meta");
            Assert.AreEqual(UIInputMap.UI_Modal, core.CurrentInputMap, "map UI_Modal");
            Assert.IsTrue(core.TimePaused, "still paused at Meta");
            report.Open = false;
            core.Sync(report);
            Assert.AreSame(map, core.TopScreen, "falls back to LiveOverlay");
            Assert.IsFalse(core.TimePaused, "unpaused at LiveOverlay");
            Assert.IsTrue(core.WorldInputBlocked, "world input still blocked");
            Assert.AreEqual(UIInputMap.UI_Live, core.CurrentInputMap, "map UI_Live");
            map.Open = false;
            core.Sync(map);
            Assert.AreEqual(UILayer.WorldHud, core.CurrentLayer, "WorldHud at the end");
        }

        [Test]
        public void MinigameScreen_UsesMinigameMap_WithoutPausingTime()
        {
            UIScreenStackCore core = new UIScreenStackCore();
            FakeScreen phone = Screen("phone", UILayer.LiveOverlay);
            FakeScreen mini = Screen("minigame", UILayer.LiveOverlay);
            mini.Map = UIInputMap.Minigame;
            mini.Order = 10;
            core.Register(phone);
            core.Register(mini);
            phone.Open = true;
            mini.Open = true;
            core.SyncAll();
            Assert.AreSame(mini, core.TopScreen, "minigame probe (SortOrder 10) on top of the phone");
            Assert.AreEqual(UIInputMap.Minigame, core.CurrentInputMap, "map Minigame");
            Assert.IsFalse(core.TimePaused, "minigame does not pause time");
            Assert.AreEqual(1f, core.TimeScale, 0.0001f, "timeScale 1.0");
            Assert.IsTrue(core.CursorFree, "cursor free at LiveOverlay");
        }

        [Test]
        public void BlocksWorldInputFlag_AppliesAtWorldHudToo()
        {
            UIScreenStackCore core = new UIScreenStackCore();
            FakeScreen hud = Screen("hud_modal", UILayer.WorldHud);
            hud.Blocks = true;
            core.Register(hud);
            hud.Open = true;
            core.Sync(hud);
            Assert.AreEqual(UILayer.WorldHud, core.CurrentLayer, "still WorldHud layer");
            Assert.IsTrue(core.WorldInputBlocked, "a WorldHud screen declaring BlocksWorldInput blocks world input");
            Assert.IsFalse(core.TimePaused, "WorldHud layer never pauses time");
            Assert.IsFalse(core.CursorFree, "WorldHud layer keeps the cursor locked");
            hud.Open = false;
            core.Sync(hud);
            Assert.IsFalse(core.WorldInputBlocked, "unblocked when it closes");
        }

        [Test]
        public void Unregister_ByReferenceAndById_FallsBack()
        {
            UIScreenStackCore core = new UIScreenStackCore();
            FakeScreen phone = Screen("phone", UILayer.LiveOverlay);
            FakeScreen war = Screen("war_room", UILayer.Meta);
            core.Register(phone);
            core.Register(war);
            phone.Open = true;
            war.Open = true;
            core.SyncAll();
            int before = core.StateVersion;
            Assert.IsTrue(core.Unregister(war), "Unregister(war) true");
            Assert.Greater(core.StateVersion, before, "state version bumped by unregister");
            Assert.AreSame(phone, core.TopScreen, "top falls back to phone");
            Assert.IsFalse(core.TimePaused, "no longer paused");
            Assert.AreEqual(1, core.RegisteredCount, "1 registered");
            Assert.IsFalse(core.Unregister(war), "second Unregister false");
            Assert.IsTrue(core.Unregister("phone"), "Unregister(id) removes the open phone");
            Assert.IsNull(core.TopScreen, "nothing left open");
            Assert.AreEqual(0, core.RegisteredCount, "0 registered");
            Assert.IsFalse(core.Unregister("phone"), "Unregister(id) with nothing left false");
            Assert.IsFalse(core.Unregister(""), "Unregister(empty id) false");
        }

        [Test]
        public void Clear_ResetsRegistryAndState()
        {
            UIScreenStackCore core = new UIScreenStackCore();
            FakeScreen pause = Screen("pause_menu", UILayer.System);
            core.Register(pause);
            pause.Open = true;
            core.Sync(pause);
            Assert.IsTrue(core.TimePaused, "paused before Clear");
            int before = core.StateVersion;
            core.Clear();
            Assert.Greater(core.StateVersion, before, "Clear bumps StateVersion");
            Assert.AreEqual(0, core.RegisteredCount, "registry empty");
            Assert.AreEqual(0, core.OpenCount, "no open screens");
            Assert.IsNull(core.TopScreen, "no top");
            Assert.AreEqual(UILayer.WorldHud, core.CurrentLayer, "WorldHud after Clear");
            Assert.IsFalse(core.TimePaused, "not paused after Clear");
            Assert.IsFalse(core.WorldInputBlocked, "not blocked after Clear");
            Assert.AreEqual(1f, core.TimeScale, 0.0001f, "timeScale 1 after Clear");
        }

        [Test]
        public void RegisteredOpenScreen_TakesOpenSequenceOnRegister()
        {
            UIScreenStackCore core = new UIScreenStackCore();
            FakeScreen a = Screen("a", UILayer.LiveOverlay);
            a.Open = true;
            Assert.IsTrue(core.Register(a), "register an already-open screen");
            Assert.AreEqual(1, core.OpenCount, "already-open screen counts as open");
            Assert.AreSame(a, core.TopScreen, "already-open screen is top");
            Assert.IsTrue(core.WorldInputBlocked, "already-open LiveOverlay blocks world input");
            FakeScreen b = Screen("b", UILayer.LiveOverlay);
            b.Open = true;
            core.Register(b);
            core.SyncAll();
            Assert.AreSame(b, core.TopScreen, "later registered open screen wins the tie");
        }

        [Test]
        public void StateVersion_StableWhenNothingChanges()
        {
            UIScreenStackCore core = new UIScreenStackCore();
            FakeScreen phone = Screen("phone", UILayer.LiveOverlay);
            core.Register(phone);
            phone.Open = true;
            core.Sync(phone);
            int v = core.StateVersion;
            core.SyncAll();
            core.SyncAll();
            Assert.AreEqual(v, core.StateVersion, "StateVersion stable across no-op syncs");
            phone.Open = false;
            core.Sync(phone);
            core.SyncAll();
            int v2 = core.StateVersion;
            Assert.Greater(v2, v, "StateVersion bumped once on close");
            core.SyncAll();
            Assert.AreEqual(v2, core.StateVersion, "stable again after close");
        }

        [Test]
        public void SharedInstance_StartsCleanAndWorldInputGateFollowsIt()
        {
            UIScreenStackCore shared = UIScreenStackCore.Shared;
            Assert.IsNotNull(shared, "Shared exists");
            shared.Clear();
            Assert.IsFalse(UIScreenRules.WorldInputBlocked, "WorldInputBlocked false on a clean Shared");
            FakeScreen pause = Screen("pause_menu", UILayer.System);
            shared.Register(pause);
            pause.Open = true;
            shared.Sync(pause);
            Assert.IsTrue(UIScreenRules.WorldInputBlocked, "WorldInputBlocked true while a screen is open on Shared");
            Assert.IsTrue(shared.TimePaused, "Shared paused at System");
            pause.Open = false;
            shared.Sync(pause);
            Assert.IsFalse(UIScreenRules.WorldInputBlocked, "WorldInputBlocked false after closing Shared");
            shared.Clear();
        }
    }
}
#endif
