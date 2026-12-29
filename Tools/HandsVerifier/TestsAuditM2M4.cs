using System;
using System.Collections.Generic;
using Underlord.UI;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Ada UI/UX audit M-2 (phone / phone tabs / world map key bleed + phone-map stacking) and
    /// M-4 (WarRoom R toggle under modals, WarRoom own keys without IsTop): source guards for the
    /// four runtime UI files (they need real uGUI, so the behavioural checks live in the temp
    /// harness rocco_m2m4_verify; the same files are compiled by the real-DLL csc check).
    ///
    /// M-2 rule: the phone (PhoneController "phone" + PhoneTabsUI "phone_tabs" = one key space)
    /// and the world map ("world_map") are sibling LiveOverlay screens that never stack. Legacy
    /// keys act only while the phone cluster / map is the top-most owner of UIScreenStack
    /// (ClosedThisFrame false, TopScreenId is the cluster, no other open screen); Tab / M open
    /// only from the bare live HUD (nothing open, not front-menu, world input unblocked); opening
    /// the phone closes an open map and opening the map closes an open phone.
    ///
    /// M-4 rule: WarRoomUI implements IScreen ("war_room", Meta, sort 0) and registers/syncs with
    /// UIScreenStack; R opens only from the bare live HUD (CanToggleFromHud: !ClosedThisFrame,
    /// !FrontMenuActive, !WorldInputBlocked, WorldHud, stack empty) and IsBlockedByOverlay() now
    /// treats ANY open screen other than the War Room itself as blocking; while visible every
    /// legacy key (and R/Esc close) runs only under CanHandleLegacyKeys (IsTop(this),
    /// TopScreenId "war_room", no other open screen, not on a close frame).
    /// </summary>
    public static partial class Tests
    {
        public static void RegisterAuditM2M4(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("AuditM2_Phone_KeyOwnership_And_MapExclusivity_SourceGuard", AuditM2_Phone_KeyOwnership_And_MapExclusivity_SourceGuard));
            l.Add(T("AuditM2_PhoneTabs_LegacyKeysOnlyWhilePhoneOwnsTop_SourceGuard", AuditM2_PhoneTabs_LegacyKeysOnlyWhilePhoneOwnsTop_SourceGuard));
            l.Add(T("AuditM2_WorldMap_KeyOwnership_ClosesPhone_SourceGuard", AuditM2_WorldMap_KeyOwnership_ClosesPhone_SourceGuard));
            l.Add(T("AuditM4_WarRoom_IScreen_RToggleFromHud_OverlayBlock_KeysTopGated_SourceGuard", AuditM4_WarRoom_IScreen_RToggleFromHud_OverlayBlock_KeysTopGated_SourceGuard));
        }

        private static string Between(string src, string startMarker, string endMarker)
        {
            int a = src.IndexOf(startMarker, StringComparison.Ordinal);
            if (a < 0) return "";
            int b = src.IndexOf(endMarker, a + startMarker.Length, StringComparison.Ordinal);
            if (b < 0) b = src.Length;
            return src.Substring(a, b - a);
        }

        private static void AuditM2_Phone_KeyOwnership_And_MapExclusivity_SourceGuard()
        {
            string src = ReadSource("UI/PhoneController.cs");
            string code = CodeOnly(src);
            Check.True(src.Contains("public const string ScreenIdValue = \"phone\";"), "PhoneController exposes its UIScreenStack screen id \"phone\"");
            Check.True(src.Contains("public static bool PhoneOwnsLegacyKeys()"), "PhoneController.PhoneOwnsLegacyKeys() (phone cluster top owner)");
            Check.True(src.Contains("public static bool HudOwnsLegacyKeys()"), "PhoneController.HudOwnsLegacyKeys() (bare HUD owner)");
            Check.True(src.Contains("private static void CloseOpenMapScreens()"), "PhoneController.CloseOpenMapScreens() (phone/map exclusivity)");

            // old Meta-only guard is gone
            Check.False(code.Contains("UIScreenStack.CurrentLayer >= UILayer.Meta"), "PhoneController.Update no longer uses the Meta-only layer guard");

            // Update: toggle gated by IsOpen ? PhoneOwnsLegacyKeys() : HudOwnsLegacyKeys(), before Toggle()
            string update = Between(code, "private void Update()", "public static bool PhoneOwnsLegacyKeys()");
            Check.True(update.Length > 0, "PhoneController.Update found");
            int gate = update.IndexOf("bool allowed = IsOpen ? PhoneOwnsLegacyKeys() : (HudOwnsLegacyKeys() || MapOwnsLegacyKeys());", StringComparison.Ordinal);
            int toggle = update.IndexOf("if (allowed) Toggle();", StringComparison.Ordinal);
            Check.True(gate > 0 && toggle > gate, "Tab toggle gated by the ownership helpers (phone top / bare HUD / map handoff) before Toggle()");
            Check.True(update.IndexOf("Input.GetKeyDown(toggleKey)", StringComparison.Ordinal) > 0, "toggle key read inside the gated block");
            int crew = update.IndexOf("Input.GetKeyDown(crewToggleKey)", StringComparison.Ordinal);
            int crewGate = update.IndexOf("&& PhoneOwnsLegacyKeys()", StringComparison.Ordinal);
            Check.True(crew > 0 && crewGate > crew && crewGate - crew < 60, "crew toggle key also requires PhoneOwnsLegacyKeys() (same condition)");

            // PhoneOwnsLegacyKeys body
            string owns = Between(code, "public static bool PhoneOwnsLegacyKeys()", "public static bool HudOwnsLegacyKeys()");
            Check.True(owns.Contains("UIScreenStack.ClosedThisFrame"), "PhoneOwnsLegacyKeys: never on a close frame");
            Check.True(owns.Contains("UIScreenStack.TopScreenId"), "PhoneOwnsLegacyKeys: reads the top screen id");
            Check.True(owns.Contains("ScreenIdValue") && owns.Contains("PhoneTabsUI.ScreenIdValue"), "PhoneOwnsLegacyKeys: top must be \"phone\" or \"phone_tabs\"");
            Check.True(owns.Contains("UIScreenStack.OpenScreens"), "PhoneOwnsLegacyKeys: scans the open screens");
            Check.True(owns.Contains("if (id != ScreenIdValue && id != PhoneTabsUI.ScreenIdValue) return false;"), "PhoneOwnsLegacyKeys: any other open screen (map / vendor / Meta / System) takes the keys");

            // MapOwnsLegacyKeys body (Tab while the map is the sole top screen hands off map -> phone)
            string mapOwns = Between(code, "public static bool MapOwnsLegacyKeys()", "private static void CloseOpenMapScreens()");
            Check.True(mapOwns.Length > 0, "PhoneController.MapOwnsLegacyKeys() (map -> phone handoff)");
            Check.True(mapOwns.Contains("UIScreenStack.ClosedThisFrame"), "MapOwnsLegacyKeys: never on a close frame");
            Check.True(mapOwns.Contains("UIScreenStack.TopScreenId != WorldMapController.ScreenIdValue"), "MapOwnsLegacyKeys: top must be world_map");
            Check.True(mapOwns.Contains("UIScreenStack.OpenScreens") && mapOwns.Contains("!= WorldMapController.ScreenIdValue) return false;"), "MapOwnsLegacyKeys: no other open screen");

            // HudOwnsLegacyKeys body
            string hud = Between(code, "public static bool HudOwnsLegacyKeys()", "public static bool MapOwnsLegacyKeys()");
            Check.True(hud.Contains("UIScreenStack.ClosedThisFrame"), "HudOwnsLegacyKeys: never on a close frame");
            Check.True(hud.Contains("UIScreenRules.FrontMenuActive"), "HudOwnsLegacyKeys: front menu blocks");
            Check.True(hud.Contains("UIScreenStack.WorldInputBlocked"), "HudOwnsLegacyKeys: world-input block");
            Check.True(hud.Contains("UIScreenStack.CurrentLayer != UILayer.WorldHud"), "HudOwnsLegacyKeys: only at WorldHud");
            Check.True(hud.Contains("UIScreenStack.TopScreenId == \"\"") && hud.Contains("open.Count == 0"), "HudOwnsLegacyKeys: nothing open on the stack");

            // Open() closes an open map first; OpenCrewPage routes through Open()
            string open = Between(code, "public void Open()", "public void Close()");
            int closeCall = open.IndexOf("CloseOpenMapScreens();", StringComparison.Ordinal);
            int openCall = open.IndexOf("SetOpenInternal(true);", StringComparison.Ordinal);
            Check.True(closeCall > 0 && openCall > closeCall, "Open() closes an open map before opening the phone");
            string crewOpen = Between(code, "public void OpenCrewPage()", "public void CloseCrewPage()");
            Check.True(crewOpen.Contains("if (!IsOpen) Open();"), "OpenCrewPage opens through Open() (closes an open map first)");
            string closeMap = Between(code, "private static void CloseOpenMapScreens()", "// ------------------------------------------------------------------ open / close API");
            Check.True(closeMap.Contains("FindObjectsByType<WorldMapController>") && closeMap.Contains("maps[i].IsOpen") && closeMap.Contains("maps[i].Close()"), "CloseOpenMapScreens closes open WorldMapController instances");
        }

        private static void AuditM2_PhoneTabs_LegacyKeysOnlyWhilePhoneOwnsTop_SourceGuard()
        {
            string src = ReadSource("UI/PhoneTabsUI.cs");
            string code = CodeOnly(src);
            Check.True(src.Contains("public const string ScreenIdValue = \"phone_tabs\";"), "PhoneTabsUI exposes its UIScreenStack screen id \"phone_tabs\"");
            Check.False(code.Contains("UIScreenStack.CurrentLayer >= UILayer.Meta"), "PhoneTabsUI.Update no longer uses the Meta-only layer guard");
            string update = Between(code, "private void Update()", "private void HandleDataChanged()");
            Check.True(update.Length > 0, "PhoneTabsUI.Update found");
            int guard = update.IndexOf("if (IsVisible && PhoneController.PhoneOwnsLegacyKeys())", StringComparison.Ordinal);
            int firstKey = update.IndexOf("Input.GetKeyDown(KeyCode.Alpha1)", StringComparison.Ordinal);
            int enter = update.IndexOf("Input.GetKeyDown(KeyCode.Return)", StringComparison.Ordinal);
            int bank = update.IndexOf("ActOnSelectedBankRow()", StringComparison.Ordinal);
            int deal = update.IndexOf("ActOnSelectedDeal()", StringComparison.Ordinal);
            Check.True(guard > 0, "PhoneTabsUI.Update keys wrapped in if (IsVisible && PhoneController.PhoneOwnsLegacyKeys())");
            Check.True(firstKey > guard, "the ownership guard sits BEFORE the digit tab keys");
            Check.True(enter > guard && bank > guard && deal > guard, "Enter -> ActOnSelectedBankRow / ActOnSelectedDeal run under the same guard");
            Check.True(update.Contains("SyncFromPhone();"), "SyncFromPhone still runs every frame outside the legacy guard");
            Check.True(src.Contains("Key ownership (Ada UI/UX audit M-2)"), "PhoneTabsUI class doc documents the M-2 key ownership");
        }

        private static void AuditM2_WorldMap_KeyOwnership_ClosesPhone_SourceGuard()
        {
            string src = ReadSource("UI/WorldMapController.cs");
            string code = CodeOnly(src);
            Check.True(src.Contains("public const string ScreenIdValue = \"world_map\";"), "WorldMapController exposes its UIScreenStack screen id \"world_map\"");
            Check.True(src.Contains("private static bool MapOwnsLegacyKeys()"), "WorldMapController.MapOwnsLegacyKeys()");
            Check.True(src.Contains("private static bool HudOwnsLegacyKeys()"), "WorldMapController.HudOwnsLegacyKeys()");
            Check.True(src.Contains("private static void CloseOpenPhoneScreens()"), "WorldMapController.CloseOpenPhoneScreens() (map/phone exclusivity)");
            Check.False(code.Contains("UIScreenStack.CurrentLayer >= UILayer.Meta"), "WorldMapController.Update no longer uses the Meta-only layer guard");

            string owns = Between(code, "private static bool MapOwnsLegacyKeys()", "private static bool HudOwnsLegacyKeys()");
            Check.True(owns.Contains("UIScreenStack.ClosedThisFrame"), "MapOwnsLegacyKeys: never on a close frame");
            Check.True(owns.Contains("UIScreenStack.TopScreenId != ScreenIdValue"), "MapOwnsLegacyKeys: top must be world_map");
            Check.True(owns.Contains("UIScreenStack.OpenScreens"), "MapOwnsLegacyKeys: scans the open screens");
            Check.True(owns.Contains("if ((screen.ScreenId ?? \"\") != ScreenIdValue) return false;"), "MapOwnsLegacyKeys: any other open screen takes the keys");
            string hud = Between(code, "private static bool HudOwnsLegacyKeys()", "private static void CloseOpenPhoneScreens()");
            Check.True(hud.Contains("UIScreenStack.ClosedThisFrame") && hud.Contains("UIScreenRules.FrontMenuActive") && hud.Contains("UIScreenStack.WorldInputBlocked"), "map HudOwnsLegacyKeys: close frame / front menu / world-input block");
            Check.True(hud.Contains("UIScreenStack.CurrentLayer != UILayer.WorldHud") && hud.Contains("open.Count == 0"), "map HudOwnsLegacyKeys: bare HUD only");

            string update = Between(code, "private void Update()", "// ------------------------------------------------------------------ selection");
            Check.True(update.Length > 0, "WorldMapController.Update found");
            int toggleKey = update.IndexOf("Input.GetKeyDown(toggleKey)", StringComparison.Ordinal);
            int toggleClosed = update.IndexOf("if (IsOpen) { if (MapOwnsLegacyKeys()) Toggle(); }", StringComparison.Ordinal);
            int openHud = update.IndexOf("else if (HudOwnsLegacyKeys() || PhoneController.PhoneOwnsLegacyKeys()) Open();", StringComparison.Ordinal);
            Check.True(toggleKey > 0 && toggleClosed > toggleKey && openHud > toggleClosed, "M toggle: close only while map owns top, open from the bare HUD or the phone->map handoff (Open closes the phone first)");
            int mapGate = update.IndexOf("if (!MapOwnsLegacyKeys()) return;", StringComparison.Ordinal);
            int esc = update.IndexOf("Input.GetKeyDown(KeyCode.Escape)", StringComparison.Ordinal);
            int enter = update.IndexOf("Input.GetKeyDown(KeyCode.Return)", StringComparison.Ordinal);
            int cKey = update.IndexOf("Input.GetKeyDown(KeyCode.C)", StringComparison.Ordinal);
            Check.True(mapGate > toggleKey && esc > mapGate && enter > mapGate && cKey > mapGate, "Esc / C / W-S / A-D / Enter read only under MapOwnsLegacyKeys()");

            string open = Between(code, "public void Open()", "public void Close()");
            int closePhone = open.IndexOf("CloseOpenPhoneScreens();", StringComparison.Ordinal);
            int ensure = open.IndexOf("EnsureUi();", StringComparison.Ordinal);
            Check.True(closePhone > 0 && ensure > closePhone, "Open() closes an open phone before building/showing the map");
            string closePhoneBody = Between(code, "private static void CloseOpenPhoneScreens()", "private void Update()");
            Check.True(closePhoneBody.Contains("FindObjectsByType<PhoneController>") && closePhoneBody.Contains("phones[i].Close()"), "CloseOpenPhoneScreens closes open PhoneController instances");
        }

        private static void AuditM4_WarRoom_IScreen_RToggleFromHud_OverlayBlock_KeysTopGated_SourceGuard()
        {
            string src = ReadSource("UI/WarRoomUI.cs");
            string code = CodeOnly(src);
            Check.True(src.Contains("public sealed class WarRoomUI : MonoBehaviour, IWarRoomView, IScreen"), "WarRoomUI implements IScreen");
            Check.True(src.Contains("public const string ScreenIdValue = \"war_room\";"), "WarRoomUI screen id \"war_room\"");
            string iface = Between(code, "public string ScreenId { get { return ScreenIdValue; } }", "public bool IsVisible");
            Check.True(iface.Length >= 0 && code.Contains("public UILayer Layer { get { return UILayer.Meta; } }"), "IScreen.Layer Meta");
            Check.True(code.Contains("public bool IsOpen { get { return IsVisible; } }"), "IScreen.IsOpen mirrors IsVisible");
            Check.True(code.Contains("public bool BlocksWorldInput { get { return true; } }"), "IScreen.BlocksWorldInput true");
            Check.True(code.Contains("public bool PausesTime { get { return true; } }"), "IScreen.PausesTime true (Meta layer policy)");
            Check.True(code.Contains("public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }"), "IScreen.InputMap UI_Modal");
            Check.True(code.Contains("public int SortOrder { get { return 0; } }"), "IScreen.SortOrder 0");

            string onEnable = Between(code, "private void OnEnable()", "private void Start()");
            string onDisable = Between(code, "private void OnDisable()", "private void Update()");
            Check.True(onEnable.Contains("UIScreenStack.Register(this);"), "OnEnable registers the WarRoom IScreen");
            Check.True(onDisable.Contains("UIScreenStack.Unregister(this);"), "OnDisable unregisters the WarRoom IScreen");
            string show = Between(code, "public void Show()", "public void Hide()");
            string hide = Between(code, "public void Hide()", "public void Toggle()");
            Check.True(show.Contains("UIScreenStack.Sync(this);"), "Show() syncs the stack immediately");
            Check.True(hide.Contains("UIScreenStack.Sync(this);"), "Hide() syncs the stack immediately");

            // IsBlockedByOverlay: front menu + any other open stack screen + the direct checks
            string blocked = Between(code, "public bool IsBlockedByOverlay()", "private bool AnyOtherScreenOpen()");
            Check.True(blocked.Length > 0, "IsBlockedByOverlay found");
            Check.True(blocked.Contains("if (UIScreenRules.FrontMenuActive) return true;"), "IsBlockedByOverlay: front menu blocks");
            Check.True(blocked.Contains("if (AnyOtherScreenOpen()) return true;"), "IsBlockedByOverlay consults AnyOtherScreenOpen()");
            Check.True(blocked.Contains("MinigameDirector.IsActive") && blocked.Contains("DialogueRunner"), "direct blockers kept");
            string other = Between(code, "private bool AnyOtherScreenOpen()", "private bool CanHandleLegacyKeys()");
            Check.True(other.Contains("UIScreenStack.OpenScreens"), "AnyOtherScreenOpen scans the open screens");
            Check.True(other.Contains("if (ReferenceEquals(screen, this)) continue;"), "AnyOtherScreenOpen excludes this War Room (IScreen)");
            Check.True(other.Contains("if (adapter != null && ReferenceEquals(adapter.Target, this)) continue;"), "AnyOtherScreenOpen excludes a built-in adapter targeting this War Room");
            Check.True(other.Contains("if (screen.Layer < UILayer.LiveOverlay) continue;"), "LiveOverlay / Meta / System all count as blocking");

            string keys = Between(code, "private bool CanHandleLegacyKeys()", "private static bool CanToggleFromHud()");
            Check.True(keys.Length > 0, "CanHandleLegacyKeys found");
            Check.True(keys.Contains("if (UIScreenStack.ClosedThisFrame) return false;"), "own keys: never on a close frame");
            Check.True(keys.Contains("if (!UIScreenStack.IsTop(this)) return false;"), "own keys: IsTop(this)");
            Check.True(keys.Contains("if (UIScreenStack.CurrentLayer != UILayer.Meta) return false;"), "own keys: Meta layer");
            Check.True(keys.Contains("if (UIScreenStack.TopScreenId != ScreenIdValue) return false;"), "own keys: TopScreenId war_room");
            Check.True(keys.Contains("UIScreenStack.OpenScreens") && keys.Contains("return false;"), "own keys: no other open screen");

            string toggle = Between(code, "private static bool CanToggleFromHud()", "private static IWorldReportView[] FilterReports");
            Check.True(toggle.Contains("UIScreenStack.ClosedThisFrame"), "CanToggleFromHud: never on a close frame");
            Check.True(toggle.Contains("UIScreenRules.FrontMenuActive"), "CanToggleFromHud: front menu blocks");
            Check.True(toggle.Contains("UIScreenStack.WorldInputBlocked"), "CanToggleFromHud: world-input block");
            Check.True(toggle.Contains("UIScreenStack.CurrentLayer != UILayer.WorldHud"), "CanToggleFromHud: WorldHud only");
            Check.True(toggle.Contains("UIScreenStack.TopScreenId == \"\"") && toggle.Contains("open.Count == 0"), "CanToggleFromHud: nothing open on the stack");

            string update = Between(code, "private void Update()", "// ------------------------------------------------------------------ public API");
            Check.True(update.Length > 0, "WarRoomUI.Update found");
            int rKey = update.IndexOf("Input.GetKeyDown(toggleKey)", StringComparison.Ordinal);
            int hideTop = update.IndexOf("if (CanHandleLegacyKeys()) Hide();", StringComparison.Ordinal);
            int showHud = update.IndexOf("else if (CanToggleFromHud() && !IsBlockedByOverlay())", StringComparison.Ordinal);
            int showCall = update.IndexOf("Show();", StringComparison.Ordinal);
            Check.True(rKey > 0 && hideTop > rKey && showHud > hideTop && showCall > showHud, "R: close only as sole top screen, open only from the bare HUD with no overlay blocker");
            int bodyGate = update.IndexOf("if (!CanHandleLegacyKeys()) return;", StringComparison.Ordinal);
            int esc = update.IndexOf("Input.GetKeyDown(KeyCode.Escape)", StringComparison.Ordinal);
            int digit = update.IndexOf("Input.GetKeyDown(KeyCode.Alpha1)", StringComparison.Ordinal);
            int enter = update.IndexOf("Input.GetKeyDown(KeyCode.Return)", StringComparison.Ordinal);
            Check.True(bodyGate > showHud && esc > bodyGate && digit > bodyGate && enter > bodyGate, "Esc / digits / W-S-A-D / Enter read only under CanHandleLegacyKeys()");
            Check.True(update.Contains("if (!IsVisible) return;"), "hidden WarRoom reads no keys");
            // no bare un-guarded legacy R toggle left
            Check.False(code.Contains("else if (!IsBlockedByOverlay()) Show();"), "old un-gated R -> Show() path is gone");
        }
    }
}
