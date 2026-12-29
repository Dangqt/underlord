using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// The burner phone (T-026): a read-only "empire is legible" panel.
    /// Shows day + clock, clean/dirty cash, Respect, current-city Heat, the next tribute
    /// (day/time + quota), XP/level and next-level progress, and a message feed of recent
    /// world events (newest first) plus tribute notices.
    ///
    /// Rules honoured here:
    ///   - Reads GameManager.Instance.State / Config and reacts to GameEvents only:
    ///     OnCashChanged, OnRespectChanged, OnHeatChanged, OnTimeChanged, OnXpChanged,
    ///     OnWorldEvent, OnTributeDue, OnStateReplaced, OnIngredientsChanged. Subscribes in
    ///     OnEnable, unsubscribes in OnDisable. The optional PHONE_Stock line reads
    ///     GameManager.Instance.Ingredients (T-035 ingredient inventory) via PhoneFormat.StockLine.
    ///   - Never mutates WorldState, never runs gameplay rules and holds no balance numbers:
    ///     quota comes from GameManager.TributeQuota() (trait-aware TributeRules.Quota with the catalog), the next due tick from GameClock.TributeDueTick /
    ///     TicksPerWeek (via PhoneFormat), XP/level from ProgressionSystem, all strings from
    ///     PhoneFormat (engine-free).
    ///   - Seeded in Start / on OnStateReplaced (new game / load) by re-reading state; the feed
    ///     is rebuilt from WorldState.log newest-first, then kept current from OnWorldEvent /
    ///     OnTributeDue.
    ///   - Toggle: legacy Input.GetKeyDown(toggleKey) (default Tab) plus public Open() / Close() /
    ///     Toggle() / IsOpen for buttons, dialogue and tests. The legacy read sits inside
    ///     `#if ENABLE_LEGACY_INPUT_MANAGER` (Active Input Handling = Old or Both); under
    ///     New-only it is compiled out and you call Open()/Close()/Toggle() yourself.
    ///   - Key ownership (Ada UI/UX audit M-2): the phone (PhoneController + PhoneTabsUI = one key
    ///     space, ids "phone"/"phone_tabs") and the world map (WorldMapController, "world_map") are
    ///     sibling LiveOverlay screens that NEVER stack. Only the top-most screen reads its own keys,
    ///     with ONE deliberate cross-screen handoff each way: Tab while the map is the sole top
    ///     screen closes the map and opens the phone (MapOwnsLegacyKeys), and M while the phone is
    ///     the sole top screen closes the phone and opens the map (WorldMapController). Tab / C act
    ///     only while the phone cluster owns the top of UIScreenStack (PhoneOwnsLegacyKeys: no screen
    ///     closed this frame, top id is "phone" or "phone_tabs", no other screen open) — Tab may OPEN
    ///     the phone only from the bare HUD (HudOwnsLegacyKeys: nothing open, not front-end/title,
    ///     world input not blocked) or switch from the map. While a vendor / container / recipe panel
    ///     or any Meta/System screen is up the phone ignores keys. Opening the phone closes an open
    ///     map first (CloseOpenMapScreens) and WorldMapController.Open() closes an open phone first,
    ///     so both are never visible/key-active together.
    ///   - Null references or a null GameManager: one warning at Start, then those parts no-op.
    ///   - L2 crew page (optional): an assigned CrewPageUI (hud-spec section 20) adds a second page
    ///     inside the phone; while open, crewToggleKey (default C) swaps Feed <-> Crew through
    ///     CrewPageUI.Show()/Hide(), the feed rows are hidden while the crew page shows and
    ///     PHONE_Hint becomes "[Tab] close · [C] Crew" / "[Tab] close · [C] Feed". With no
    ///     crewPageUI everything above behaves exactly as before.
    ///
    /// Compile/run not yet verified in PlayMode by this author: legacy uGUI
    /// (UnityEngine.UI.Text only, no TextMeshPro).
    /// </summary>
    public sealed class PhoneController : MonoBehaviour
    {
        /// <summary>UIScreenStack built-in screen id (UIScreenRules.ScreenIdFor("PhoneController")).</summary>
        public const string ScreenIdValue = "phone";

        [Header("Panel")]
        [Tooltip("PHONE_Panel. Hidden in Start; Tab (toggleKey) or Open()/Close()/Toggle() shows it.")]
        [SerializeField] private GameObject panelRoot;

        [Tooltip("Key that toggles the phone. KeyCode.None disables keyboard toggling (use Open()/Close()).")]
        [SerializeField] private KeyCode toggleKey = KeyCode.Tab;

        [Header("Readouts")]
        [SerializeField] private Text headerText;     // PHONE_Header ("Day 1 · 07:00")
        [SerializeField] private Text cashText;       // PHONE_Cash ("Clean $50 · Dirty $0")
        [SerializeField] private Text statsText;      // PHONE_Stats ("Respect 10 · Heat 0 · Ashford")
        [SerializeField] private Text tributeText;    // PHONE_Tribute ("Tribute due Day 7 · 22:00 · $1,000 clean")
        [SerializeField] private Text xpText;         // PHONE_Xp ("Level 1 · 0 XP · 100 XP to Level 2")
        [SerializeField] private Text stockText;      // PHONE_Stock ("Stock: Energy Drink ×2 · Hot Sauce ×1" / "No ingredients"), optional
        [SerializeField] private Text[] feedRows;     // PHONE_Feed/PHONE_Feed_Row_1..6, newest at index 0
        [SerializeField] private Text hintText;       // PHONE_Hint ("[Tab] close"), optional

        [Header("Crew page (L2, optional — hud-spec section 20)")]
        [Tooltip("CrewPageUI on the same HUD_Canvas root (PHONE_Crew_Page). Empty = no crew page; the phone behaves exactly as before.")]
        [SerializeField] private CrewPageUI crewPageUI;
        [Tooltip("Key that switches Feed <-> Crew while the phone is open (KeyCode.None disables it).")]
        [SerializeField] private KeyCode crewToggleKey = KeyCode.C;

        [Header("Tab strip (Wave B, optional — hands-loop section 2.2)")]
        [Tooltip("PhoneTabsUI (PHONE_Tabs: Messages / Products / Deliveries / Map / Dealers). Empty = auto-find the first PhoneTabsUI in the scene; with none the phone behaves exactly as before. While a non-Messages tab is active the feed rows are hidden; the crew page (C) still covers the well while it is open.")]
        [SerializeField] private PhoneTabsUI tabsUI;

        private readonly List<string> _feed = new List<string>();
        private bool _warnedMissingRefs;
        private bool _warnedNoManager;
        private bool _crewPageOpen;
        private PhoneTabsUI _tabsFound;
        private bool _tabsSearched;

        /// <summary>True while the phone panel is open.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>True while the open phone shows the Crew page instead of the Feed page (only with a crewPageUI assigned).</summary>
        public bool IsCrewPageOpen { get { return _crewPageOpen; } }

        /// <summary>PHONE_Panel GameObject (PhoneTabsUI parents its runtime strip here when no prefab nodes are wired).</summary>
        public GameObject PanelRoot { get { return panelRoot; } }

        /// <summary>Optional wiring seam for the Wave B tab strip (same slot as the serialized tabsUI field; null clears it).</summary>
        public void WireTabs(PhoneTabsUI tabs)
        {
            tabsUI = tabs;
            _tabsFound = tabs;
            _tabsSearched = tabs != null;
            RenderFeed();
        }

        /// <summary>Re-applies the feed-row visibility after the tab strip changed its active tab (called by PhoneTabsUI).</summary>
        public void RefreshFeedCover()
        {
            RenderFeed();
        }

        /// <summary>The tab strip: the serialized tabsUI, else the first PhoneTabsUI found in the scene once (null = none).</summary>
        private PhoneTabsUI Tabs()
        {
            if (tabsUI != null) return tabsUI;
            if (_tabsSearched) return _tabsFound;
            _tabsSearched = true;
            PhoneTabsUI[] all = FindObjectsByType<PhoneTabsUI>(FindObjectsInactive.Include);
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null) { _tabsFound = all[i]; break; }
                }
            }
            return _tabsFound;
        }

        private int FeedCapacity
        {
            get { return feedRows != null ? feedRows.Length : 0; }
        }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            GameEvents.OnCashChanged += HandleCashChanged;
            GameEvents.OnRespectChanged += HandleRespectChanged;
            GameEvents.OnHeatChanged += HandleHeatChanged;
            GameEvents.OnTimeChanged += HandleTimeChanged;
            GameEvents.OnXpChanged += HandleXpChanged;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            GameEvents.OnTributeDue += HandleTributeDue;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnIngredientsChanged += HandleIngredientsChanged;

            RefreshAll();
        }

        private void OnDisable()
        {
            GameEvents.OnCashChanged -= HandleCashChanged;
            GameEvents.OnRespectChanged -= HandleRespectChanged;
            GameEvents.OnHeatChanged -= HandleHeatChanged;
            GameEvents.OnTimeChanged -= HandleTimeChanged;
            GameEvents.OnXpChanged -= HandleXpChanged;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            GameEvents.OnTributeDue -= HandleTributeDue;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnIngredientsChanged -= HandleIngredientsChanged;

            SetOpenInternal(false);
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            if (GameManager.Instance == null && !_warnedNoManager)
            {
                _warnedNoManager = true;
                Debug.LogWarning("PhoneController: GameManager.Instance is null; phone will seed when GameEvents fire.");
            }
            ApplyHint();
            SetOpenInternal(false);
            RefreshAll();
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            // Legacy Input Manager enabled (Active Input Handling = Old or Both). Under New-only
            // this is compiled out: call Open()/Close()/Toggle() from a UI button or input glue.
            // Ada UI/UX audit M-2: the phone shares the LiveOverlay key space with the map / vendor /
            // container / recipe bench. Tab acts only while the phone cluster owns the top of the
            // stack (PhoneOwnsLegacyKeys) or, to open the phone, while the bare HUD is up
            // (HudOwnsLegacyKeys); any other screen on top (map, vendor, Meta, System) keeps the keys,
            // and the frame any screen closed never re-handles the key (ClosedThisFrame).
            if (toggleKey != KeyCode.None && Input.GetKeyDown(toggleKey))
            {
                bool allowed = IsOpen ? PhoneOwnsLegacyKeys() : (HudOwnsLegacyKeys() || MapOwnsLegacyKeys());
                if (allowed) Toggle();
                return;
            }
            // L2: while the phone is open and owns the keys, crewToggleKey swaps the feed page for the crew page.
            if (IsOpen && crewPageUI != null && crewToggleKey != KeyCode.None && crewToggleKey != toggleKey
                && Input.GetKeyDown(crewToggleKey) && PhoneOwnsLegacyKeys())
            {
                ToggleCrewPage();
            }
#endif
        }

        /// <summary>
        /// M-2 key ownership: true while the phone cluster (PhoneController "phone" + its tab strip
        /// PhoneTabsUI "phone_tabs") is the top-most owner of legacy keys — no screen closed this
        /// frame, the top screen is one of the two phone ids, nothing else is open on the stack.
        /// False when the map, a vendor/container/recipe panel or any Meta/System screen is up.
        /// </summary>
        public static bool PhoneOwnsLegacyKeys()
        {
            try
            {
                if (UIScreenStack.ClosedThisFrame) return false;
                string top = UIScreenStack.TopScreenId;
                if (top != ScreenIdValue && top != PhoneTabsUI.ScreenIdValue) return false;
                IReadOnlyList<IScreen> open = UIScreenStack.OpenScreens;
                if (open == null || open.Count == 0) return false;
                for (int i = 0; i < open.Count; i++)
                {
                    IScreen screen = open[i];
                    if (screen == null) return false;
                    string id = screen.ScreenId ?? "";
                    if (id != ScreenIdValue && id != PhoneTabsUI.ScreenIdValue) return false;
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// M-2: true while the bare live HUD owns the keys — nothing open on UIScreenStack, not on
        /// the front-end (title / character select / boot), world input not blocked. The only state
        /// in which Tab may open the phone from the world (it never opens over the map / another screen).
        /// </summary>
        public static bool HudOwnsLegacyKeys()
        {
            try
            {
                if (UIScreenStack.ClosedThisFrame) return false;
                if (UIScreenRules.FrontMenuActive) return false;
                if (UIScreenStack.WorldInputBlocked) return false;
                if (UIScreenStack.CurrentLayer != UILayer.WorldHud) return false;
                IReadOnlyList<IScreen> open = UIScreenStack.OpenScreens;
                return UIScreenStack.TopScreenId == "" && open != null && open.Count == 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// M-2: true while the world map ("world_map") is the sole top-most owner of the keys — no
        /// screen closed this frame, the top id is "world_map" and nothing else is open. Tab then
        /// performs the documented handoff: Toggle() -> Open() closes the map first (CloseOpenMapScreens)
        /// and shows the phone instead, so the two screens never stack.
        /// </summary>
        public static bool MapOwnsLegacyKeys()
        {
            try
            {
                if (UIScreenStack.ClosedThisFrame) return false;
                if (UIScreenStack.TopScreenId != WorldMapController.ScreenIdValue) return false;
                IReadOnlyList<IScreen> open = UIScreenStack.OpenScreens;
                if (open == null || open.Count == 0) return false;
                for (int i = 0; i < open.Count; i++)
                {
                    IScreen screen = open[i];
                    if (screen == null) return false;
                    if ((screen.ScreenId ?? "") != WorldMapController.ScreenIdValue) return false;
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>M-2: closes any open WorldMapController so the phone and the map never stack (phone wins).</summary>
        private static void CloseOpenMapScreens()
        {
            try
            {
                WorldMapController[] maps = FindObjectsByType<WorldMapController>(FindObjectsInactive.Include);
                for (int i = 0; i < maps.Length; i++)
                {
                    if (maps[i] != null && maps[i].IsOpen) maps[i].Close();
                }
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------ open / close API

        /// <summary>Opens the phone (closing an open world map first — M-2: the phone and the map never stack) and refreshes every readout from the current state.</summary>
        public void Open()
        {
            CloseOpenMapScreens();
            SetOpenInternal(true);
            if (IsOpen) RefreshAll();
        }

        /// <summary>Closes the phone.</summary>
        public void Close()
        {
            SetOpenInternal(false);
        }

        /// <summary>Toggles the phone open/closed.</summary>
        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        /// <summary>
        /// Switches the phone to the Crew page (opens the phone first if needed). No-op when no
        /// crewPageUI is assigned. The feed page (PHONE_Feed rows) is hidden while the crew page shows.
        /// </summary>
        public void OpenCrewPage()
        {
            if (crewPageUI == null) return;
            if (!IsOpen) Open();   // closes an open map first (M-2), then opens the phone
            SetCrewPageInternal(true);
        }

        /// <summary>Returns the open phone to the Feed page (no-op when no crewPageUI is assigned).</summary>
        public void CloseCrewPage()
        {
            if (crewPageUI == null) return;
            SetCrewPageInternal(false);
        }

        /// <summary>Swaps between the Feed page and the Crew page on the open phone.</summary>
        public void ToggleCrewPage()
        {
            if (crewPageUI == null) return;
            if (_crewPageOpen) CloseCrewPage();
            else OpenCrewPage();
        }

        private void SetOpenInternal(bool open)
        {
            IsOpen = open;
            if (panelRoot != null)
            {
                if (open) UiTransition.Activate(panelRoot);
                else UiTransition.Deactivate(panelRoot);
            }
            if (!open) SetCrewPageInternal(false);
            PhoneTabsUI tabs = Tabs();
            if (tabs != null) tabs.NotifyPhoneStateChanged(IsOpen, _crewPageOpen);
            ApplyHint();
        }

        private void SetCrewPageInternal(bool open)
        {
            bool next = open && crewPageUI != null && IsOpen;
            _crewPageOpen = next;
            if (crewPageUI != null)
            {
                if (next) crewPageUI.Show();
                else crewPageUI.Hide();
            }
            // Notify the tab strip before RenderFeed so the feed cover reflects the crew page state.
            PhoneTabsUI tabs = Tabs();
            if (tabs != null) tabs.NotifyPhoneStateChanged(IsOpen, _crewPageOpen);
            RenderFeed();
            ApplyHint();
        }

        // ------------------------------------------------------------------ event handlers

        private void HandleCashChanged(int cleanCash, int dirtyCash)
        {
            SetText(cashText, PhoneFormat.CashLine(cleanCash, dirtyCash));
        }

        private void HandleRespectChanged(int respect)
        {
            RefreshStats();
        }

        private void HandleHeatChanged(string cityId, int heat)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;
            // Only the city the player is currently in affects the phone's Heat line.
            if (!string.Equals(cityId, gm.State.player.currentCityId, StringComparison.Ordinal)) return;
            RefreshStats();
        }

        private void HandleTimeChanged(long tick)
        {
            ApplyTime(tick);
        }

        private void HandleXpChanged(int xp, int level)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Config == null) return;
            SetText(xpText, PhoneFormat.XpLine(xp, gm.Config));
        }

        private void HandleWorldEvent(WorldEvent evt)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Config == null || evt == null) return;
            string line = PhoneFormat.EventLine(evt, gm.Config);
            AddFeedLine(line);
        }

        private void HandleTributeDue(int quota)
        {
            AddFeedLine(PhoneFormat.TributeNoticeLine(quota));
            // The due tick has already advanced (OnTributeDue fires after OnTimeChanged), so the
            // tribute line now points at next week's due tick.
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State != null && gm.Config != null)
            {
                ApplyTribute(gm.State.tickIndex, gm);
            }
        }

        private void HandleStateReplaced()
        {
            RefreshAll();
        }

        private void HandleIngredientsChanged(string ingredientId, int newCount)
        {
            RefreshStock();
        }

        // ------------------------------------------------------------------ readouts

        /// <summary>Re-reads every readout and rebuilds the feed from WorldState.log. No-op without a state.</summary>
        private void RefreshAll()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Config == null) return;

            WorldState state = gm.State;
            BalanceConfig cfg = gm.Config;
            PlayerProgress player = state.player;
            if (player == null) return;

            SetText(headerText, PhoneFormat.HeaderLine(state.tickIndex, cfg));
            SetText(cashText, PhoneFormat.CashLine(player.cleanCash, player.dirtyCash));
            RefreshStats();
            ApplyTribute(state.tickIndex, gm);
            SetText(xpText, PhoneFormat.XpLine(player.xp, cfg));
            RefreshStock();
            RebuildFeed(state, cfg);
        }

        /// <summary>Updates PHONE_Stock from GameManager.Instance.Ingredients ("No ingredients" when empty).</summary>
        private void RefreshStock()
        {
            if (stockText == null) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Config == null) return;
            IReadOnlyList<IngredientStock> stocks = gm.Ingredients;
            SetText(stockText, PhoneFormat.StockLine(stocks, gm.Catalog));
        }

        private void RefreshStats()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Config == null) return;
            PlayerProgress player = gm.State.player;
            if (player == null) return;
            CityState city = gm.State.FindCity(player.currentCityId);
            int heat = city != null ? city.heat : 0;
            string cityName = gm.CityName(player.currentCityId);
            SetText(statsText, PhoneFormat.StatsLine(player.respect, heat, cityName));
        }

        private void ApplyTime(long tick)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Config == null) return;
            SetText(headerText, PhoneFormat.HeaderLine(tick, gm.Config));
            if (gm.State != null) ApplyTribute(tick, gm);
        }

        private void ApplyTribute(long tick, GameManager gm)
        {
            if (gm == null || gm.State == null || gm.Config == null) return;
            // Trait-aware quota: the current city's tributePct applies (CityTraitRules via TributeRules.Quota).
            int quota = gm.TributeQuota();
            SetText(tributeText, PhoneFormat.TributeLine(tick, quota, gm.Config));
        }

        // ------------------------------------------------------------------ feed

        private void RebuildFeed(WorldState state, BalanceConfig cfg)
        {
            _feed.Clear();
            int capacity = FeedCapacity;
            if (capacity > 0 && state.log != null)
            {
                // Newest first: WorldState.log is append-only and trimmed to the newest entries.
                for (int i = state.log.Count - 1; i >= 0 && _feed.Count < capacity; i--)
                {
                    string line = PhoneFormat.EventLine(state.log[i], cfg);
                    if (line.Length > 0) _feed.Add(line);
                }
            }
            RenderFeed();
        }

        private void AddFeedLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            int capacity = FeedCapacity;
            if (capacity <= 0) return;

            _feed.Insert(0, line);
            if (_feed.Count > capacity) _feed.RemoveRange(capacity, _feed.Count - capacity);
            RenderFeed();
        }

        private void RenderFeed()
        {
            if (feedRows == null) return;
            bool empty = _feed.Count == 0;
            for (int i = 0; i < feedRows.Length; i++)
            {
                Text row = feedRows[i];
                if (row == null) continue;
                string line;
                if (empty) line = i == 0 ? PhoneFormat.EmptyFeedLine : "";
                else line = i < _feed.Count ? _feed[i] : "";

                if (row.text != line) row.text = line;
                // L2: the crew page shares the feed well; Wave B: a non-Messages tab of the tab strip covers it too.
                bool visible = line.Length > 0 && !_crewPageOpen && !TabsCoverFeed();
                if (row.gameObject != null && row.gameObject.activeSelf != visible) row.gameObject.SetActive(visible);
            }
        }

        // ------------------------------------------------------------------ helpers

        private void ApplyHint()
        {
            if (hintText == null) return;
            string close = toggleKey == KeyCode.None ? "" : "[" + toggleKey + "] close";
            if (crewPageUI == null)
            {
                // No crew page: the hint is exactly the pre-L2 string ("[Tab] close", or "" without a toggle key).
                hintText.text = close;
                return;
            }
            string page = crewToggleKey == KeyCode.None ? "" : (_crewPageOpen ? "[" + crewToggleKey + "] Feed" : "[" + crewToggleKey + "] Crew");
            string text;
            if (close.Length == 0) text = page;
            else if (page.Length == 0) text = close;
            else text = close + " · " + page;
            hintText.text = text;
        }

        private bool TabsCoverFeed()
        {
            PhoneTabsUI tabs = Tabs();
            return tabs != null && tabs.CoversFeed;
        }

        private static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }

        private void WarnMissingRefsOnce()
        {
            if (_warnedMissingRefs) return;
            _warnedMissingRefs = true;

            string missing = "";
            if (panelRoot == null) missing += " panelRoot";
            if (headerText == null) missing += " headerText";
            if (cashText == null) missing += " cashText";
            if (statsText == null) missing += " statsText";
            if (tributeText == null) missing += " tributeText";
            if (xpText == null) missing += " xpText";
            if (feedRows == null || feedRows.Length == 0) missing += " feedRows";

            if (missing.Length > 0)
            {
                Debug.LogWarning("PhoneController: unassigned serialized field(s):" + missing + ". Those parts will be skipped.");
            }
        }
    }
}
