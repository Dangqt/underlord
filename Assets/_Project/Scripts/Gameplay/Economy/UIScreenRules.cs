using System;
using System.Collections.Generic;

namespace Underlord.UI
{
    /// <summary>
    /// Screen layers of the four-phase UI (UIScreenStack). Higher layer = higher priority; the
    /// top-most OPEN screen decides cursor, timeScale and input map:
    ///   WorldHud    0 — the HUD itself (no screen open): cursor locked + hidden, timeScale 1.0, map Gameplay.
    ///   LiveOverlay 1 — phone, map, container transfer, vendor counter, recipe bench,
    ///                   minigames, dialogue: cursor free, timeScale 1.0 (keeps the curfew / world
    ///                   live), map UI_Live (or Minigame), blocks world input.
    ///   Meta        2 — War Room, Crisis, Charter, Character Select, Sit-Down, Ending, Away Digest,
    ///                   Run Outcome, cycle report, Busted, Staff Clipboard, Tribute Prompt: cursor
    ///                   free, timeScale 0.0, map UI_Modal, blocks world input.
    ///   System      3 — Pause, Settings, Save/Load, Confirm: cursor free, timeScale 0.0, map UI_System, blocks world input.
    /// </summary>
    public enum UILayer
    {
        WorldHud = 0,
        LiveOverlay = 1,
        Meta = 2,
        System = 3
    }

    /// <summary>Input map the current screen wants (single source of truth for routing; legacy Input is what the codebase reads today).</summary>
    public enum UIInputMap
    {
        Gameplay = 0,
        UI_Live = 1,
        Minigame = 2,
        UI_Modal = 3,
        UI_System = 4
    }

    /// <summary>
    /// Minimal screen contract a UI panel exposes to UIScreenStack. Plain interface (no default
    /// members) so it compiles on every C# version and in both UL.Gameplay and UL.UI.
    /// </summary>
    public interface IScreen
    {
        /// <summary>Unique id of the screen kind ("pause_menu", "phone", "war_room", ...).</summary>
        string ScreenId { get; }
        /// <summary>Layer of the screen (policy table in UIScreenRules).</summary>
        UILayer Layer { get; }
        /// <summary>True while the screen is showing.</summary>
        bool IsOpen { get; }
        /// <summary>The screen's own declaration: while it is on top it blocks world input (layer policy is authoritative).</summary>
        bool BlocksWorldInput { get; }
        /// <summary>The screen's own declaration: while it is on top the world should be time-paused (layer policy is authoritative).</summary>
        bool PausesTime { get; }
        /// <summary>Input map this screen wants while it is on top.</summary>
        UIInputMap InputMap { get; }
        /// <summary>Tie-break inside a layer (higher = on top). Open sequence breaks remaining ties (later opened wins).</summary>
        int SortOrder { get; }
    }

    /// <summary>
    /// Engine-free core of the four-phase UI stack: the layer policy table + the built-in screen
    /// classification + the pure stack model (UIScreenStackCore). No UnityEngine types, no Core
    /// types — EditMode-testable (Tests/EditMode/UIScreenStackTests.cs) and usable from
    /// UL.Gameplay (player input gating reads UIScreenRules.WorldInputBlocked). The Unity shell
    /// (UIScreenStack + UIScreenStackDriver in Scripts/UI/UIScreenStack.cs) applies Cursor /
    /// Time.timeScale, discovers built-in panels and routes legacy keys.
    /// </summary>
    public static class UIScreenRules
    {
        public const int LayerCount = 4;

        /// <summary>Screen ids of the Pause rows that open future screens (handoff: Load / Settings).</summary>
        public const string ScreenPauseLoad = "pause_load";
        public const string ScreenPauseSettings = "pause_settings";

        // ------------------------------------------------------------------ layer policy table

        /// <summary>Cursor locked + hidden only at WorldHud (layer 0); free from LiveOverlay up.</summary>
        public static bool CursorLocked(UILayer layer)
        {
            return (int)layer <= (int)UILayer.WorldHud;
        }

        /// <summary>True for layer >= LiveOverlay: the cursor is free and visible.</summary>
        public static bool CursorFree(UILayer layer)
        {
            return !CursorLocked(layer);
        }

        /// <summary>True only for Meta and System (layer >= 2): the world is time-paused (timeScale 0).</summary>
        public static bool PausesTime(UILayer layer)
        {
            return (int)layer >= (int)UILayer.Meta;
        }

        /// <summary>Policy timeScale for a layer: 1.0 for WorldHud / LiveOverlay (curfew stays live), 0.0 for Meta / System.</summary>
        public static float TimeScaleFor(UILayer layer)
        {
            return PausesTime(layer) ? 0f : 1f;
        }

        /// <summary>True for layer >= LiveOverlay: world input (player move/look/interact) is blocked.</summary>
        public static bool BlocksWorldInputFor(UILayer layer)
        {
            return (int)layer >= (int)UILayer.LiveOverlay;
        }

        /// <summary>Default input map for a layer: Gameplay / UI_Live / UI_Modal / UI_System.</summary>
        public static UIInputMap InputMapFor(UILayer layer)
        {
            switch (layer)
            {
                case UILayer.LiveOverlay: return UIInputMap.UI_Live;
                case UILayer.Meta: return UIInputMap.UI_Modal;
                case UILayer.System: return UIInputMap.UI_System;
                default: return UIInputMap.Gameplay;
            }
        }

        // ------------------------------------------------------------------ built-in screen classification

        /// <summary>Type name without its namespace / declaring type prefix ("Underlord.UI.WarRoomUI" -> "WarRoomUI", "A+B" -> "B").</summary>
        public static string ShortTypeName(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return "";
            string s = typeName.Trim();
            int cut = -1;
            for (int i = s.Length - 1; i >= 0; i--)
            {
                char c = s[i];
                if (c == '.' || c == '+') { cut = i; break; }
            }
            if (cut >= 0) s = s.Substring(cut + 1);
            return s;
        }

        // Returns true when the short type name is one of the known UI screens. Layer / screen id /
        // minigame flag follow the mapping documented in the notebook handoff:
        //   LiveOverlay (1, cursor free, timeScale 1.0, UI_Live [Minigame for minigame panels]):
        //     PhoneController ("phone"), PhoneTabsUI ("phone_tabs"), DialogueUI + DialogueRunner
        //     ("dialogue"), MinigameHudController ("minigame", Minigame), MinigameTemplateHud
        //     ("minigame_template", Minigame), WorldMapController ("world_map"), TitleScreenUI ("title"),
        //     ContainerScreenUI ("container_screen", Frankie's container transfer screen),
        //     VendorScreenUI ("vendor_counter", Phase 2 shop / vendor counter),
        //     RecipeBenchUI ("recipe_bench", Phase 2 recipe bench — live overlay, world keeps running)
        //   Meta (2, timeScale 0, UI_Modal):
        //     WarRoomUI ("war_room"), CrisisModalUI ("crisis"), CharacterSelectUI ("character_select"),
        //     SitDownUI ("sit_down"), EndingUI ("ending"), AwayDigestUI ("away_digest"),
        //     RunOutcomeUI ("run_outcome"), WorldReportUI ("world_report"), SleepSummaryUI ("sleep_summary"),
        //     BustedUI ("busted"), StaffClipboardUI ("staff_clipboard"), TributePromptUI ("tribute"),
        //     ReadingUI ("reading", T-52 council — self-registers as IScreen; this case serves the
        //     built-in probe path), CharterBoardUI ("charter_board"), ContactsDossierUI ("contacts_dossier"),
        //     CreditsUI ("credits", sort 30), InventoryUI ("inventory", "DUFFEL BAG" [I] bag — sort 24)
        //   System (3, timeScale 0, UI_System):
        //     PauseMenuUI ("pause_menu"), SettingsUI ("settings"), SaveSlotsUI / SaveLoadUI ("save_load"),
        //     ConfirmModalUI / ConfirmDialogUI ("confirm")
        private static bool Classify(string shortName, out UILayer layer, out string screenId, out bool minigame)
        {
            layer = UILayer.WorldHud;
            screenId = "";
            minigame = false;
            if (string.IsNullOrEmpty(shortName)) return false;
            switch (shortName.ToLowerInvariant())
            {
                // Layer 1 — LiveOverlay
                case "phonecontroller": layer = UILayer.LiveOverlay; screenId = "phone"; return true;
                case "phonetabsui": layer = UILayer.LiveOverlay; screenId = "phone_tabs"; return true;
                case "dialogueui": layer = UILayer.LiveOverlay; screenId = "dialogue"; return true;
                case "dialoguerunner": layer = UILayer.LiveOverlay; screenId = "dialogue"; return true;
                case "minigamehudcontroller": layer = UILayer.LiveOverlay; screenId = "minigame"; minigame = true; return true;
                case "minigametemplatehud": layer = UILayer.LiveOverlay; screenId = "minigame_template"; minigame = true; return true;
                case "worldmapcontroller": layer = UILayer.LiveOverlay; screenId = "world_map"; return true;
                case "titlescreenui": layer = UILayer.Meta; screenId = "title"; return true; // main menu: Layer 2 (world frozen at timeScale 0, cursor free)
                case "containerscreenui": layer = UILayer.LiveOverlay; screenId = "container_screen"; return true;
                case "vendorscreenui": layer = UILayer.LiveOverlay; screenId = "vendor_counter"; return true;
                case "recipebenchui": layer = UILayer.LiveOverlay; screenId = "recipe_bench"; return true;
                // Layer 2 — Meta
                case "warroomui": layer = UILayer.Meta; screenId = "war_room"; return true;
                case "crisismodalui": layer = UILayer.Meta; screenId = "crisis"; return true;
                case "characterselectui": layer = UILayer.Meta; screenId = "character_select"; return true;
                case "sitdownui": layer = UILayer.Meta; screenId = "sit_down"; return true;
                case "endingui": layer = UILayer.Meta; screenId = "ending"; return true;
                case "awaydigestui": layer = UILayer.Meta; screenId = "away_digest"; return true;
                case "runoutcomeui": layer = UILayer.Meta; screenId = "run_outcome"; return true;
                case "worldreportui": layer = UILayer.Meta; screenId = "world_report"; return true;
                case "sleepsummaryui": layer = UILayer.Meta; screenId = "sleep_summary"; return true;
                case "bustedui": layer = UILayer.Meta; screenId = "busted"; return true;
                case "staffclipboardui": layer = UILayer.Meta; screenId = "staff_clipboard"; return true;
                case "tributepromptui": layer = UILayer.Meta; screenId = "tribute"; return true;
                case "readingui": layer = UILayer.Meta; screenId = "reading"; return true;
                case "charterboardui": layer = UILayer.Meta; screenId = "charter_board"; return true;
                case "contactsdossierui": layer = UILayer.Meta; screenId = "contacts_dossier"; return true;
                case "creditsui": layer = UILayer.Meta; screenId = "credits"; return true;
                case "inventoryui": layer = UILayer.Meta; screenId = "inventory"; return true;
                // Layer 3 — System
                case "pausemenuui": layer = UILayer.System; screenId = "pause_menu"; return true;
                case "settingsui": layer = UILayer.System; screenId = "settings"; return true;
                case "saveslotsui":
                case "saveloadui": layer = UILayer.System; screenId = "save_load"; return true;
                case "confirmmodalui":
                case "confirmdialogui": layer = UILayer.System; screenId = "confirm"; return true;
                default: return false;
            }
        }

        /// <summary>True when the type name is a built-in UI screen class the stack knows how to classify.</summary>
        public static bool IsKnownScreenType(string screenTypeName)
        {
            UILayer layer;
            string id;
            bool minigame;
            return Classify(ShortTypeName(screenTypeName), out layer, out id, out minigame);
        }

        /// <summary>Layer of a built-in panel type name; unknown / null / empty -> WorldHud (not a screen).</summary>
        public static UILayer LayerFor(string screenTypeName)
        {
            UILayer layer;
            string id;
            bool minigame;
            Classify(ShortTypeName(screenTypeName), out layer, out id, out minigame);
            return layer;
        }

        /// <summary>Screen id of a built-in panel type name ("pause_menu", "phone", ...); unknown -> "".</summary>
        public static string ScreenIdFor(string screenTypeName)
        {
            UILayer layer;
            string id;
            bool minigame;
            Classify(ShortTypeName(screenTypeName), out layer, out id, out minigame);
            return id ?? "";
        }

        /// <summary>True for the minigame panels (MinigameHudController, MinigameTemplateHud): input map Minigame.</summary>
        public static bool IsMinigameType(string screenTypeName)
        {
            UILayer layer;
            string id;
            bool minigame;
            Classify(ShortTypeName(screenTypeName), out layer, out id, out minigame);
            return minigame;
        }

        /// <summary>Input map for a built-in panel type: Minigame for minigame panels, else the layer default (Gameplay for unknown).</summary>
        public static UIInputMap InputMapForType(string screenTypeName)
        {
            UILayer layer;
            string id;
            bool minigame;
            Classify(ShortTypeName(screenTypeName), out layer, out id, out minigame);
            if (minigame) return UIInputMap.Minigame;
            return InputMapFor(layer);
        }

        /// <summary>
        /// Live world-input gate for UL.Gameplay code (PlayerController / PlayerInteractor read
        /// this — UL.Gameplay cannot reference the UL.UI shell). True while the live stack's top
        /// screen is in a layer >= LiveOverlay (or declares BlocksWorldInput).
        /// </summary>
        public static bool WorldInputBlocked
        {
            get { return UIScreenStackCore.Shared.WorldInputBlocked; }
        }

        /// <summary>
        /// True while the front-end owns the screen: the Title screen is visible or the boot / splash sequence is
        /// playing. Refreshed at the start of every frame by UIScreenStackDriver (execution order -1000) so gameplay
        /// directors (tribute prompt, arrest screen, reading hotkey) can suppress auto-opened panels on the main menu
        /// even before the first stack Poll of a frame. Set by the UI layer; gameplay only reads it.
        /// </summary>
        public static bool FrontMenuActive { get; set; }
    }

    /// <summary>One registered screen in UIScreenStackCore, with its last-read state.</summary>
    public sealed class UIScreenEntry
    {
        public IScreen Screen;
        public string ScreenId = "";
        public UILayer Layer = UILayer.WorldHud;
        public bool IsOpen;
        public bool BlocksWorldInput;
        public bool PausesTime;
        public UIInputMap InputMap = UIInputMap.Gameplay;
        public int SortOrder;
        public int RegisterOrder;
        /// <summary>Sequence stamp of the most recent closed -> open transition (later opened = higher).</summary>
        public int OpenSequence;
    }

    /// <summary>
    /// Pure stack model (no UnityEngine): Register / Unregister / Sync (push / pop is detected
    /// from each screen's IsOpen), resolves the top screen by (Layer, SortOrder, OpenSequence,
    /// RegisterOrder) and derives the policy state: CurrentLayer, CurrentInputMap,
    /// WorldInputBlocked, TimePaused, CursorFree, TimeScale. The Unity shell (UIScreenStack) owns
    /// one shared instance (Shared) and mirrors Cursor / Time.timeScale from it.
    /// </summary>
    public sealed class UIScreenStackCore
    {
        /// <summary>Live instance used by the Unity shell and by UIScreenRules.WorldInputBlocked.</summary>
        public static readonly UIScreenStackCore Shared = new UIScreenStackCore();

        private readonly List<UIScreenEntry> _entries = new List<UIScreenEntry>();
        private readonly List<UIScreenEntry> _openEntries = new List<UIScreenEntry>();
        private readonly List<IScreen> _openScreens = new List<IScreen>();
        private UIScreenEntry _top;
        private int _sequence;
        private int _stateVersion;
        private int _closeCounter;
        private string _signature = "";
        private UILayer _currentLayer = UILayer.WorldHud;
        private UIInputMap _currentInputMap = UIInputMap.Gameplay;
        private bool _worldInputBlocked;
        private bool _timePaused;
        private bool _cursorFree;

        /// <summary>Monotonic count of open -> closed transitions (Sync / SyncAll / Unregister / Clear). The shell turns a change into LastClosedFrame.</summary>
        public int CloseCounter { get { return _closeCounter; } }

        /// <summary>Number of registered screens (open or closed).</summary>
        public int RegisteredCount { get { return _entries.Count; } }

        /// <summary>Number of open screens.</summary>
        public int OpenCount { get { return _openEntries.Count; } }

        /// <summary>Registered entries in registration order (read-only view; do not mutate).</summary>
        public IReadOnlyList<UIScreenEntry> Entries { get { return _entries; } }

        /// <summary>Open entries ordered bottom -> top (last = top).</summary>
        public IReadOnlyList<UIScreenEntry> OpenEntries { get { return _openEntries; } }

        /// <summary>Open screens ordered bottom -> top (last = TopScreen).</summary>
        public IReadOnlyList<IScreen> OpenScreens { get { return _openScreens; } }

        /// <summary>The top-most open entry, or null when nothing is open.</summary>
        public UIScreenEntry TopEntry { get { return _top; } }

        /// <summary>The top-most open screen, or null when nothing is open.</summary>
        public IScreen TopScreen { get { return _top != null ? _top.Screen : null; } }

        /// <summary>Layer of the top open screen, or WorldHud when nothing is open.</summary>
        public UILayer CurrentLayer { get { return _currentLayer; } }

        /// <summary>Input map of the top open screen, or Gameplay when nothing is open.</summary>
        public UIInputMap CurrentInputMap { get { return _currentInputMap; } }

        /// <summary>True while a layer >= LiveOverlay screen is on top (or the top screen declares BlocksWorldInput).</summary>
        public bool WorldInputBlocked { get { return _worldInputBlocked; } }

        /// <summary>True while the top layer is Meta or System (timeScale 0 policy).</summary>
        public bool TimePaused { get { return _timePaused; } }

        /// <summary>True from LiveOverlay up (cursor free + visible).</summary>
        public bool CursorFree { get { return _cursorFree; } }

        /// <summary>Policy timeScale: 0 when TimePaused, else 1.</summary>
        public float TimeScale { get { return _timePaused ? 0f : 1f; } }

        /// <summary>Increments whenever the resolved top state changes (top identity, layer, map, blocked, paused, cursor, open count).</summary>
        public int StateVersion { get { return _stateVersion; } }

        // ------------------------------------------------------------------ registry

        /// <summary>Registers a screen (idempotent per instance: the same instance twice returns false). Null -> false.</summary>
        public bool Register(IScreen screen)
        {
            if (screen == null) return false;
            if (FindEntry(screen) != null) return false;
            UIScreenEntry entry = new UIScreenEntry();
            entry.Screen = screen;
            entry.RegisterOrder = ++_sequence;
            ReadScreen(entry);
            _entries.Add(entry);
            UpdateSummary();
            return true;
        }

        /// <summary>Unregisters a screen by reference; false when null or not registered.</summary>
        public bool Unregister(IScreen screen)
        {
            if (screen == null) return false;
            UIScreenEntry entry = FindEntry(screen);
            if (entry == null) return false;
            if (entry.IsOpen) _closeCounter++;
            _entries.Remove(entry);
            UpdateSummary();
            return true;
        }

        /// <summary>Unregisters every screen with the given id; false when nothing matched (or id is empty).</summary>
        public bool Unregister(string screenId)
        {
            if (string.IsNullOrEmpty(screenId)) return false;
            int removed = 0;
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                if (_entries[i].ScreenId == screenId)
                {
                    if (_entries[i].IsOpen) _closeCounter++;
                    _entries.RemoveAt(i);
                    removed++;
                }
            }
            if (removed > 0) UpdateSummary();
            return removed > 0;
        }

        /// <summary>Removes every registered screen and resets the resolved state (StateVersion bumps).</summary>
        public void Clear()
        {
            for (int i = 0; i < _entries.Count; i++)
                if (_entries[i] != null && _entries[i].IsOpen) _closeCounter++;
            _entries.Clear();
            UpdateSummary();
            _stateVersion++;
        }

        // ------------------------------------------------------------------ top / ownership queries

        /// <summary>
        /// True when `screen` may treat itself as the top-most owner of input: nothing is open
        /// (TopScreen == null) or `screen` itself is TopScreen. Null -> false.
        /// </summary>
        public bool IsTop(IScreen screen)
        {
            if (screen == null) return false;
            return _top == null || ReferenceEquals(_top.Screen, screen);
        }

        /// <summary>
        /// True when some open screen ranks above `screen`: TopScreen is non-null, is not
        /// `screen`, and (when `screen` is registered + open) outranks its entry.
        /// </summary>
        public bool AnyScreenAbove(IScreen screen)
        {
            if (_top == null) return false;
            if (screen == null) return true;
            if (ReferenceEquals(_top.Screen, screen)) return false;
            UIScreenEntry mine = FindEntry(screen);
            if (mine != null && mine.IsOpen) return RankCompare(_top, mine) > 0;
            return true;
        }

        /// <summary>True when any open screen other than `screen` pauses time (IScreen.PausesTime).</summary>
        public bool AnyOpenPausingOtherThan(IScreen screen)
        {
            for (int i = 0; i < _openEntries.Count; i++)
            {
                UIScreenEntry e = _openEntries[i];
                if (e == null || ReferenceEquals(e.Screen, screen)) continue;
                if (e.PausesTime) return true;
            }
            return false;
        }

        /// <summary>The entry of a registered screen instance, or null.</summary>
        public UIScreenEntry FindEntry(IScreen screen)
        {
            if (screen == null) return null;
            for (int i = 0; i < _entries.Count; i++)
                if (ReferenceEquals(_entries[i].Screen, screen)) return _entries[i];
            return null;
        }

        /// <summary>True when at least one screen with this id is registered AND open.</summary>
        public bool IsOpen(string screenId)
        {
            if (string.IsNullOrEmpty(screenId)) return false;
            for (int i = 0; i < _openEntries.Count; i++)
                if (_openEntries[i].ScreenId == screenId) return true;
            return false;
        }

        /// <summary>The top-most open screen with this id, or null.</summary>
        public IScreen Open(string screenId)
        {
            if (string.IsNullOrEmpty(screenId)) return null;
            for (int i = _openEntries.Count - 1; i >= 0; i--)
                if (_openEntries[i].ScreenId == screenId) return _openEntries[i].Screen;
            return null;
        }

        // ------------------------------------------------------------------ polling

        /// <summary>
        /// Re-reads one registered screen (push/pop detected from IsOpen). Returns true when the
        /// resolved top state changed. Unknown / null screen -> false.
        /// </summary>
        public bool Sync(IScreen screen)
        {
            if (screen == null) return false;
            UIScreenEntry entry = FindEntry(screen);
            if (entry == null) return false;
            int before = _stateVersion;
            ReadScreen(entry);
            UpdateSummary();
            return _stateVersion != before;
        }

        /// <summary>Re-reads every registered screen once (the per-frame poll).</summary>
        public void SyncAll()
        {
            for (int i = 0; i < _entries.Count; i++) ReadScreen(_entries[i]);
            UpdateSummary();
        }

        // ------------------------------------------------------------------ internals

        private void ReadScreen(UIScreenEntry entry)
        {
            IScreen s = entry.Screen;
            if (s == null) return;
            bool wasOpen = entry.IsOpen;
            entry.ScreenId = s.ScreenId ?? "";
            entry.Layer = s.Layer;
            entry.IsOpen = s.IsOpen;
            if (wasOpen && !entry.IsOpen) _closeCounter++;
            entry.BlocksWorldInput = s.BlocksWorldInput;
            entry.PausesTime = s.PausesTime;
            entry.InputMap = s.InputMap;
            entry.SortOrder = s.SortOrder;
            if (entry.IsOpen && (!wasOpen || entry.OpenSequence == 0)) entry.OpenSequence = ++_sequence;
        }

        /// <summary>Rank compare: Layer, then SortOrder, then OpenSequence, then RegisterOrder (higher wins).</summary>
        public static int RankCompare(UIScreenEntry a, UIScreenEntry b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return -1;
            if (b == null) return 1;
            int c = ((int)a.Layer).CompareTo((int)b.Layer);
            if (c != 0) return c;
            c = a.SortOrder.CompareTo(b.SortOrder);
            if (c != 0) return c;
            c = a.OpenSequence.CompareTo(b.OpenSequence);
            if (c != 0) return c;
            return a.RegisterOrder.CompareTo(b.RegisterOrder);
        }

        private void UpdateSummary()
        {
            _openEntries.Clear();
            _openScreens.Clear();
            UIScreenEntry top = null;
            for (int i = 0; i < _entries.Count; i++)
            {
                UIScreenEntry e = _entries[i];
                if (e == null || !e.IsOpen) continue;
                _openEntries.Add(e);
                if (top == null || RankCompare(e, top) > 0) top = e;
            }
            _openEntries.Sort(RankCompare);
            for (int i = 0; i < _openEntries.Count; i++) _openScreens.Add(_openEntries[i].Screen);

            _top = top;
            UILayer layer = top != null ? top.Layer : UILayer.WorldHud;
            UIInputMap map = top != null ? top.InputMap : UIInputMap.Gameplay;
            bool blocked = (int)layer >= (int)UILayer.LiveOverlay || (top != null && top.BlocksWorldInput);
            bool paused = (int)layer >= (int)UILayer.Meta;
            bool cursorFree = (int)layer >= (int)UILayer.LiveOverlay;
            _currentLayer = layer;
            _currentInputMap = map;
            _worldInputBlocked = blocked;
            _timePaused = paused;
            _cursorFree = cursorFree;

            string sig = (top == null ? "none" : (top.ScreenId ?? "") + "#" + top.RegisterOrder + "#" + top.OpenSequence + "#" + (int)top.Layer)
                + "|" + (int)layer + "|" + (int)map + "|" + (blocked ? '1' : '0') + "|" + (paused ? '1' : '0')
                + "|" + (cursorFree ? '1' : '0') + "|" + _openEntries.Count;
            if (sig != _signature)
            {
                _signature = sig;
                _stateVersion++;
            }
        }
    }
}
