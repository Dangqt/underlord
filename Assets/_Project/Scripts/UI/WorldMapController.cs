using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// World map screen (map update): the corridor map — one node per catalog city laid out from
    /// CityData.mapPosition into the map area, corridor lines between CityData.neighbors, a
    /// details panel for the selected city and a toggleable city view of the current city's
    /// districts and business sites. Legacy uGUI only (UnityEngine.UI.Text / Image / Button) via
    /// UiKit; no TextMeshPro.
    ///
    /// Two paths, same logic:
    ///   - prefab nodes: serialized `panelRoot` + `mapArea` + `nodes` (MapNodeView[] for the
    ///     MAP_Node_1..n widgets) + `titleText` / `errorText` / `hintText` are used when assigned.
    ///     Missing pieces (corridor links container, details panel, city-view text, error, hint)
    ///     are built at runtime under panelRoot by BuildRuntimeExtras.
    ///   - runtime screen: when `panelRoot` is null and `buildRuntimeWhenMissing` is true,
    ///     BuildRuntimeScreen builds MAP_Panel in code (full-screen #0F0D0C alpha 0.94 backdrop +
    ///     ui_outline_16 frame, MAP_Title "HEARTLAND CORRIDOR", MAP_Nodes area, MAP_Links
    ///     corridor bars, one MAP_Node_i pill per city with a ui_disc marker + name + state text,
    ///     MAP_DetailPanel / MAP_Details right-hand panel, MAP_CityView page, MAP_Error, MAP_Hint).
    ///     Node widgets are grown lazily as cities are known (EnsureNodeCapacity).
    ///
    /// Cartographic frame: 244x80 node cards (Name 16 bold / State 12 / Detail 11 "Tier N · x/y sites",
    /// drawn MAP_Node_Lock padlock on locked cards, hover border, "YOU ARE HERE" amber pill above or
    /// below the current card, route distance pills) placed by MapScreenFormat.LayoutNodes
    /// (deterministic collision-free layout, current city anchored; corridor bars in MAP_Links
    /// follow the laid-out centres and draw behind the cards), MAP_Nodes has a RectMask2D plus a
    /// subtle tinted backdrop / grid / outline (MAP_MapBackground, MAP_GridV1..5, MAP_GridH1..3,
    /// MAP_MapFrame), MAP_DetailPanel wraps + vertically truncates with a RectMask2D, and the
    /// runtime frame adds pill buttons MAP_Btn_CityView ("[C] City View" / "[C] Map") and
    /// MAP_Btn_Close ("[Esc] Close") beside the C / Esc keys.
    ///
    /// Node state (text + colour, never colour-only): Current = amber marker ("You are here"),
    /// Unlocked/captured = cream ("Unlocked"), Locked = muted ("Locked — unlocks at level N").
    /// Selection is the leading "&gt; " on the label. Nodes show name · T&lt;unlockLevel&gt; ·
    /// owned/total sites (WorldCatalog.sites in the city whose BusinessState.owner is the player).
    ///
    /// Details panel (selected city): title "Name · T#", state line, "Sites: o/t owned", heat +
    /// wanted label ("Heat 20 · Wanted" / "Wanted: dead or alive"), city identity trait row
    /// ("Character: Boomtown — sale prices +15% · heat +15%" from CityTraitRules.LineFor(city),
    /// "No trait recorded." when the city has none), districts list, "[Enter] Travel"
    /// when travel would be accepted, and a muted refusal line (last Core error, "Jailed — cannot
    /// travel", or the lock line). Travel goes through the serialized `travelService`
    /// (CityTravelService.TryTravel — GameManager.Travel + scene load) when assigned, else
    /// directly through GameManager.Instance.Travel(cityId). Success closes the map; failure shows
    /// the Core / service error in MAP_Error. Locked and current-city nodes never call travel;
    /// a direct TryTravel on them only shows the lock line / nothing.
    ///
    /// City view ([C]): page of the CURRENT city — header, the city identity trait row, districts (name · kind · sites o/t, counted
    /// from BusinessSiteData.districtId; a single "—" row for single-district cities) and sites
    /// (business name · district · Owned / For sale $X / Other). W/S (Up/Down) scrolls the page
    /// (CityViewRows rows visible, readout via WindowReadout); [C] or [Esc] returns to the
    /// corridor map; [Esc] on the map closes.
    ///
    /// Controls (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER; the public API and Buttons
    /// work under New-only too): toggleKey (default M) or Open()/Close()/Toggle(); on the map
    /// A/D (Left/Right/W/S/Up/Down) cycles the selection over every city, Enter/KeypadEnter/Space
    /// travels to the selected city, C opens the city view, Esc closes. Clicking a node selects
    /// it; clicking the already-selected node travels. Esc is NOT bound to Tab here because Tab is
    /// PhoneController's phone toggle key (documented deviation: the hint reads "[Esc] Back").
    ///
    /// Key ownership (Ada UI/UX audit M-2): the map (UIScreenStack id "world_map") and the phone
    /// ("phone"/"phone_tabs") are sibling LiveOverlay screens that NEVER stack. Only the top-most
    /// screen reads its own keys (MapOwnsLegacyKeys: ClosedThisFrame false, top id "world_map", no
    /// other screen open) — so Enter/A-D/W-S/C/Esc never fire while the phone or another screen is
    /// above, and the map's Enter travel / selection never shares a key press with the phone's Bank
    /// or Deliveries Enter. M toggle rule: it opens the map from the bare live HUD
    /// (HudOwnsLegacyKeys: nothing open, not front-end, world input unblocked); while the phone is
    /// the sole top screen M is the documented handoff — the phone closes and the map opens
    /// (PhoneController.PhoneOwnsLegacyKeys()); while the map itself is top M closes it
    /// (MapOwnsLegacyKeys()); with any other screen up (vendor / Meta / System) M is ignored. The
    /// phone's Map tab [Enter] does the same handoff (closes phone, opens map). Open() closes an
    /// open phone first (CloseOpenPhoneScreens), so map + phone are never key-active (or visible)
    /// together.
    ///
    /// Core is read-only (state, catalog, level, current city, heat, wanted, sites) except
    /// travel. No Time.timeScale change. IsVisible mirrors IsOpen so the host can append this
    /// component to WorldTicker.pauseWhileOpen.
    /// </summary>
    public sealed class WorldMapController : MonoBehaviour
    {
        /// <summary>UIScreenStack built-in screen id (UIScreenRules.ScreenIdFor("WorldMapController")).</summary>
        public const string ScreenIdValue = "world_map";

        [Serializable]
        public sealed class MapNodeView
        {
            [Tooltip("MAP_Node_i root object (toggled for cities beyond the catalog and in city view).")]
            public GameObject root;
            [Tooltip("RectTransform of the node; anchored (0.5, 0.5) inside MAP_Nodes, position set from mapPosition.")]
            public RectTransform rect;
            [Tooltip("Button on the node (click selects; click again travels).")]
            public Button button;
            [Tooltip("MAP_Node_i/MAP_Node_i_Name (name · T# · owned/total sites).")]
            public Text nameText;
            [Tooltip("MAP_Node_i/MAP_Node_i_State (You are here / Unlocked / Locked — unlocks at level N).")]
            public Text stateText;
            [Tooltip("MAP_Node_i/MAP_Node_i_Detail (optional faction/threat line).")]
            public Text detailText;
            [Tooltip("Optional ui_disc marker (runtime nodes set it).")]
            public Image marker;
            [Tooltip("Optional pill background (runtime nodes set it).")]
            public Image pill;
        }

        /// <summary>Rows visible at once in the city view (W/S scrolls the rest).</summary>
        public const int CityViewRows = 18;

        private const float NodePadding = 72f;
        private const float NodeWidth = MapScreenFormat.CardWidth;       // 244
        private const float NodeHeight = MapScreenFormat.CardHeight;     // 80
        private const int NameMaxChars = MapScreenFormat.CardNameMaxChars;       // 21
        private const int DetailRowMaxChars = MapScreenFormat.CardDetailMaxChars; // 30
        private static readonly Color LockedPanelColor = new Color(0.07f, 0.065f, 0.06f, 0.92f);
        private static readonly Color LockedDetailColor = new Color(0.5f, 0.47f, 0.43f, 1f);
        private static readonly Color HoverBorderColor = new Color(1f, 0.93f, 0.66f, 1f);
        private const string OverworldArtResource = "UI/Map_Heartland_Overworld";

        [Header("Panel")]
        [Tooltip("MAP_Panel. Built at runtime when null and buildRuntimeWhenMissing is true.")]
        [SerializeField] private GameObject panelRoot;
        [Tooltip("Key that toggles the map. KeyCode.None disables keyboard toggling (use Open()/Close()).")]
        [SerializeField] private KeyCode toggleKey = KeyCode.M;
        [Tooltip("Build the full map screen in code when no panelRoot is assigned.")]
        [SerializeField] private bool buildRuntimeWhenMissing = true;

        [Header("Texts (optional; runtime-built when missing)")]
        [SerializeField] private Text titleText;    // MAP_Title
        [SerializeField] private Text errorText;    // MAP_Error
        [SerializeField] private Text hintText;     // MAP_Hint
        [SerializeField] private Text detailText;   // MAP_Details (details panel body)
        [SerializeField] private Text cityText;     // MAP_CityView (city view page)

        [Header("Map area and nodes (one MapNodeView per MAP_Node_1..n, in catalog order)")]
        [SerializeField] private RectTransform mapArea;    // MAP_Nodes
        [SerializeField] private RectTransform linksRoot;  // MAP_Links (corridor bars; runtime-built when null)
        [SerializeField] private MapNodeView[] nodes;

        [Header("Travel (optional scene loader)")]
        [Tooltip("Optional CityTravelService on the runtime/bootstrap root. When assigned, TryTravel calls travelService.TryTravel(cityId, out error) (state + scene load) and ignores travel while IsTravelling. When null, GameManager.Travel(cityId) is called directly.")]
        [SerializeField] private CityTravelService travelService;

        [Header("Colours (state is always written in text too)")]
        [SerializeField] private Color nodeNameColor = new Color(0.96078f, 0.94510f, 0.90196f, 1f);       // #F5F1E6
        [SerializeField] private Color highlightNameColor = new Color(1f, 0.82353f, 0.47843f, 1f);         // #FFD27A
        [SerializeField] private Color availableStateColor = new Color(1f, 0.82353f, 0.47843f, 1f);        // #FFD27A
        [SerializeField] private Color currentStateColor = new Color(0.89020f, 0.82353f, 0.68235f, 1f);    // #E3D2AE
        [SerializeField] private Color lockedStateColor = new Color(0.72549f, 0.67451f, 0.60784f, 1f);     // #B9AC9B

        private UnityAction[] _buttonActions;
        private readonly List<GameObject> _runtimeLinks = new List<GameObject>();
        private readonly List<string> _cityLines = new List<string>();
        private string[] _cityIds = new string[0];
        private string[] _cityNames = new string[0];
        private int _cityCount;
        private int _selected = -1;
        private int _cityViewScroll;
        private bool _cityView;
        private bool _uiReady;
        private bool _runtimeBuilt;
        private bool _warnedMissingRefs;
        private bool _subscribed;
        private bool _travelSubscribed;
        private bool _buttonsBound;
        private GameObject _detailPanel;
        private Button _cityViewButton;   // MAP_Btn_CityView ("[C] City View" / "[C] Map")
        private Button _closeButton;      // MAP_Btn_Close ("[Esc] Close")
        private Text _cityViewButtonLabel;
        private Text _closeButtonLabel;
        private UnityAction _cityViewButtonAction;
        private UnityAction _closeButtonAction;
        private float _areaWidth;
        private float _areaHeight;
        private string _hintValue = "";
        private string _detailValue = "";
        private string _errorValue = "";
        private string _cityValue = "";
        private int _linkSignature = -1;
        private int _hover = -1;
        private GameObject _youAreHere;
        private Canvas _canvasCache;
        private readonly List<GameObject> _linkLabels = new List<GameObject>();
        private readonly List<Text> _linkLabelTexts = new List<Text>();

        /// <summary>True while the map panel is open.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Same as IsOpen — public visibility flag for WorldTicker.pauseWhileOpen (reflection).</summary>
        public bool IsVisible { get { return IsOpen; } }

        /// <summary>Key that toggles the map (KeyCode.None = keyboard toggle disabled).</summary>
        public KeyCode ToggleKey { get { return toggleKey; } }

        /// <summary>Number of catalog cities currently shown (0 without a game).</summary>
        public int CityCount { get { return _cityCount; } }

        /// <summary>Selected city index (0..CityCount-1, -1 when none).</summary>
        public int SelectedIndex { get { return _selected; } }

        /// <summary>City id of the selected node ("" when none).</summary>
        public string SelectedCityId { get { return _selected >= 0 && _selected < _cityIds.Length ? (_cityIds[_selected] ?? "") : ""; } }

        /// <summary>Display name of the selected node ("" when none).</summary>
        public string SelectedCityName { get { return _selected >= 0 && _selected < _cityNames.Length ? (_cityNames[_selected] ?? "") : ""; } }

        /// <summary>Last details-panel body written to MAP_Details.</summary>
        public string DetailsText { get { return _detailValue; } }

        /// <summary>Last hint line written to MAP_Hint.</summary>
        public string HintLine { get { return _hintValue; } }

        /// <summary>Last error / refusal line written to MAP_Error ("" when clean).</summary>
        public string LastError { get { return _errorValue; } }

        /// <summary>True while the city view page is showing instead of the corridor map.</summary>
        public bool CityView { get { return _cityView; } }

        /// <summary>Visible city-view page text (CityViewRows rows from CityScroll).</summary>
        public string CityViewText { get { return _cityValue; } }

        /// <summary>Full city-view page lines (before the scroll window).</summary>
        public IList<string> CityViewLines { get { return _cityLines; } }

        /// <summary>Current city-view scroll offset (first visible row of CityViewLines).</summary>
        public int CityScroll { get { return _cityViewScroll; } }

        /// <summary>True when the runtime screen was built in code (serialized panelRoot was null).</summary>
        public bool UsesRuntimeMap { get { return _runtimeBuilt; } }

        /// <summary>MAP_Btn_CityView button ("[C] City View"); null until the runtime extras are built.</summary>
        public Button CityViewButton { get { return _cityViewButton; } }

        /// <summary>MAP_Btn_Close button ("[Esc] Close"); null until the runtime extras are built.</summary>
        public Button CloseButton { get { return _closeButton; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            Subscribe();
            BindButtons();
            Close();
            Refresh();
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            Subscribe();
            EnsureUi();
            BindButtons();
            ApplyStaticText();
            if (!IsOpen)
            {
                UiTransition.Deactivate(panelRoot);
                SetError("");
            }
            Refresh();
        }

        private void OnDisable()
        {
            Unsubscribe();
            UnbindButtons();
            Close();
        }

        private void Subscribe()
        {
            if (!_subscribed)
            {
                GameEvents.OnStateReplaced += HandleStateReplaced;
                GameEvents.OnXpChanged += HandleXpChanged;
                GameEvents.OnLevelUp += HandleLevelUp;
                GameEvents.OnCashChanged += HandleCashChanged;
                GameEvents.OnWorldEvent += HandleWorldEvent;
                _subscribed = true;
            }
            if (!_travelSubscribed && travelService != null)
            {
                travelService.TravelCompleted += HandleTravelCompleted;
                _travelSubscribed = true;
            }
        }

        private void Unsubscribe()
        {
            if (_subscribed)
            {
                GameEvents.OnStateReplaced -= HandleStateReplaced;
                GameEvents.OnXpChanged -= HandleXpChanged;
                GameEvents.OnLevelUp -= HandleLevelUp;
                GameEvents.OnCashChanged -= HandleCashChanged;
                GameEvents.OnWorldEvent -= HandleWorldEvent;
                _subscribed = false;
            }
            if (_travelSubscribed)
            {
                if (travelService != null) travelService.TravelCompleted -= HandleTravelCompleted;
                _travelSubscribed = false;
            }
        }

        private void BindButtons()
        {
            if (_buttonsBound || nodes == null) return;
            if (_buttonActions == null || _buttonActions.Length < nodes.Length) _buttonActions = new UnityAction[nodes.Length];
            for (int i = 0; i < nodes.Length; i++)
            {
                MapNodeView view = nodes[i];
                if (view == null || view.button == null) continue;
                int index = i;
                UnityAction action = _buttonActions[i];
                if (action == null)
                {
                    action = () => OnNodeClicked(index);
                    _buttonActions[i] = action;
                }
                view.button.onClick.RemoveListener(action);
                view.button.onClick.AddListener(action);
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (nodes == null || _buttonActions == null) return;
            int count = nodes.Length < _buttonActions.Length ? nodes.Length : _buttonActions.Length;
            for (int i = 0; i < count; i++)
            {
                MapNodeView view = nodes[i];
                if (view != null && view.button != null && _buttonActions[i] != null)
                {
                    view.button.onClick.RemoveListener(_buttonActions[i]);
                }
            }
        }

        private void ApplyStaticText()
        {
            if (titleText != null && titleText.text != MapScreenFormat.Title) titleText.text = MapScreenFormat.Title;
        }

        // ------------------------------------------------------------------ events

        private void HandleStateReplaced()
        {
            SetError("");
            _cityView = false;
            _cityViewScroll = 0;
            _hover = -1;
            _selected = DefaultSelection(GameManager.Instance);
            Refresh();
        }

        private void HandleXpChanged(int xp, int level)
        {
            Refresh();
        }

        private void HandleLevelUp(int newLevel)
        {
            SetError("");
            Refresh();
        }

        private void HandleCashChanged(int cleanCash, int dirtyCash)
        {
            if (IsOpen) Refresh();
        }

        private void HandleWorldEvent(WorldEvent evt)
        {
            if (IsOpen) Refresh();
        }

        private void HandleTravelCompleted(string cityId, string sceneName)
        {
            SetError("");
            Refresh();
        }

        /// <summary>True while the optional CityTravelService has a scene load in flight.</summary>
        private bool IsTravelInProgress
        {
            get { return travelService != null && travelService.IsTravelling; }
        }

        private void OnNodeClicked(int index)
        {
            if (!IsOpen || _cityView) return;
            bool wasSelected = index == _selected;
            SelectCity(index);
            if (wasSelected) TryTravel(index);
        }

        // ------------------------------------------------------------------ open / close / keys

        /// <summary>Opens the map on the corridor view with the player's current city selected and refreshes everything from Core. M-2: closes an open phone first (the map and the phone never stack).</summary>
        public void Open()
        {
            CloseOpenPhoneScreens();
            EnsureUi();
            IsOpen = true;
            _cityView = false;
            _cityViewScroll = 0;
            _hover = -1;
            SetError("");
            _selected = DefaultSelection(GameManager.Instance);
            UiTransition.Activate(panelRoot);
            Refresh();
        }

        /// <summary>Closes the map, leaves the city view and clears the error line.</summary>
        public void Close()
        {
            IsOpen = false;
            _cityView = false;
            _cityViewScroll = 0;
            _hover = -1;
            SetError("");
            if (panelRoot != null) UiTransition.Deactivate(panelRoot);
        }

        /// <summary>Toggles the map open/closed.</summary>
        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        /// <summary>Back: leaves the city view when it is showing, else closes the map.</summary>
        public void Back()
        {
            if (!IsOpen) return;
            if (_cityView)
            {
                SetCityView(false);
                return;
            }
            Close();
        }

        /// <summary>
        /// M-2 key ownership: true while the map is the sole top-most owner of legacy keys — no
        /// screen closed this frame (UIScreenStack.ClosedThisFrame), the top screen id is "world_map"
        /// and no other screen (phone / vendor / Meta / System ...) is open on the stack.
        /// </summary>
        private static bool MapOwnsLegacyKeys()
        {
            try
            {
                if (UIScreenStack.ClosedThisFrame) return false;
                if (UIScreenStack.TopScreenId != ScreenIdValue) return false;
                IReadOnlyList<IScreen> open = UIScreenStack.OpenScreens;
                if (open == null || open.Count == 0) return false;
                for (int i = 0; i < open.Count; i++)
                {
                    IScreen screen = open[i];
                    if (screen == null) return false;
                    if ((screen.ScreenId ?? "") != ScreenIdValue) return false;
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
        /// in which the M toggle may open the map (the phone's Map tab [Enter] is the phone→map path).
        /// </summary>
        private static bool HudOwnsLegacyKeys()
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

        /// <summary>M-2: closes any open PhoneController so opening the map never leaves the phone underneath (map wins).</summary>
        private static void CloseOpenPhoneScreens()
        {
            try
            {
                PhoneController[] phones = FindObjectsByType<PhoneController>(FindObjectsInactive.Include);
                for (int i = 0; i < phones.Length; i++)
                {
                    if (phones[i] != null && phones[i].IsOpen) phones[i].Close();
                }
            }
            catch (Exception) { }
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            // Legacy Input Manager enabled (Active Input Handling = Old or Both). Under New-only
            // this block is compiled out: use the node Buttons or the public API.
            // Ada UI/UX audit M-2 — the map and the phone are sibling LiveOverlay screens that never
            // stack: M opens the map only from the bare live HUD (HudOwnsLegacyKeys) and toggles it
            // closed only while the map itself owns the top of UIScreenStack (MapOwnsLegacyKeys).
            // Every other key (Esc / C / W-S / A-D / Enter) is read only under MapOwnsLegacyKeys, so
            // the map never shares a key press with the phone (Bank / Deliveries Enter, tab keys),
            // a vendor panel or a Meta/System screen, and never on the frame a screen closed.
            if (toggleKey != KeyCode.None && Input.GetKeyDown(toggleKey))
            {
                if (IsOpen) { if (MapOwnsLegacyKeys()) Toggle(); }
                else if (HudOwnsLegacyKeys() || PhoneController.PhoneOwnsLegacyKeys()) Open();   // bare HUD, or the phone↔map handoff (Open closes the phone first)
                return;
            }
            if (!IsOpen) return;
            if (!MapOwnsLegacyKeys()) return;
            UpdateHover();

            if (_cityView)
            {
                if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.Escape)) { Back(); return; }
                if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { MoveCityScroll(-1); return; }
                if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { MoveCityScroll(1); return; }
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
                return;
            }
            if (Input.GetKeyDown(KeyCode.C))
            {
                SetCityView(true);
                return;
            }
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.UpArrow)
                || Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.W))
            {
                MoveSelection(-1);
            }
            else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.DownArrow)
                || Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.S))
            {
                MoveSelection(1);
            }
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
            {
                if (!IsTravelInProgress) TryTravelSelected();
            }
#endif
        }

        // ------------------------------------------------------------------ selection

        /// <summary>Moves the selection by delta with wrap-around over every catalog city (A/D, arrows, W/S).</summary>
        public void MoveSelection(int delta)
        {
            if (_cityCount <= 0) return;
            int current = _selected < 0 ? 0 : _selected;
            int next = ((current + delta) % _cityCount + _cityCount) % _cityCount;
            if (next == _selected) return;
            _selected = next;
            SetError("");
            Refresh();
        }

        /// <summary>Selects the city at `index` (clamped to 0..CityCount-1); clears the error line when it changes.</summary>
        public void SelectCity(int index)
        {
            if (_cityCount <= 0) return;
            int next = index < 0 ? 0 : (index >= _cityCount ? _cityCount - 1 : index);
            if (next == _selected) return;
            _selected = next;
            SetError("");
            Refresh();
        }

        /// <summary>Selects the city with the given id; false when the catalog has no such city.</summary>
        public bool SelectCityById(string cityId)
        {
            if (_cityIds == null || string.IsNullOrEmpty(cityId)) return false;
            for (int i = 0; i < _cityCount && i < _cityIds.Length; i++)
            {
                if (_cityIds[i] == cityId) { SelectCity(i); return true; }
            }
            return false;
        }

        /// <summary>Travels to the selected city (Enter on the corridor map).</summary>
        public bool TryTravelSelected()
        {
            return TryTravel(_selected);
        }

        // ------------------------------------------------------------------ city view

        /// <summary>Switches between the corridor map and the city view of the player's current city ([C]).</summary>
        public void ToggleCityView()
        {
            SetCityView(!_cityView);
        }

        /// <summary>Shows or hides the city view; opening it resets the scroll to the top and rebuilds it from Core.</summary>
        public void SetCityView(bool on)
        {
            if (!on)
            {
                _cityView = false;
                _cityViewScroll = 0;
                _hover = -1;
                if (IsOpen) Refresh();
                return;
            }
            _cityView = true;
            _cityViewScroll = 0;
            _hover = -1;
            if (IsOpen) Refresh();
        }

        /// <summary>Scrolls the city view by delta rows (W/S, clamped to the page).</summary>
        public void MoveCityScroll(int delta)
        {
            if (!_cityView) return;
            int next = MapScreenFormat.ClampScroll(_cityViewScroll + delta, _cityLines.Count, CityViewRows);
            if (next == _cityViewScroll) return;
            _cityViewScroll = next;
            if (IsOpen) Refresh();
        }

        // ------------------------------------------------------------------ travel

        /// <summary>
        /// Read-only gate: true when cityId exists in the catalog, is not the player's current
        /// city and CharacterSelectRules.IsCityUnlocked(player, city) allows it.
        /// </summary>
        public bool CanTravel(string cityId)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null || string.IsNullOrEmpty(cityId)) return false;
            CityData city = gm.Catalog.FindCity(cityId);
            if (city == null) return false;
            if (string.Equals(city.id, gm.State.player.currentCityId, StringComparison.Ordinal)) return false;
            return CharacterSelectRules.IsCityUnlocked(gm.State.player, city);
        }

        /// <summary>
        /// Travels to the city shown on node `index`: through the serialized `travelService`
        /// (CityTravelService.TryTravel — GameManager.Travel + scene load) when assigned, else
        /// directly through GameManager.Instance.Travel(cityId). While travelService.IsTravelling
        /// the call is refused (no Core call, error line set). Current-city / unknown nodes do
        /// nothing; a locked node only shows the lock line; a failure (locked city, jail, ...)
        /// shows Core's/service's error in MAP_Error; success closes the map. Returns true only
        /// when the travel started/succeeded.
        /// </summary>
        public bool TryTravel(int index)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null) return false;
            if (_cityIds == null || index < 0 || index >= _cityCount || index >= _cityIds.Length) return false;

            string cityId = _cityIds[index];
            if (string.IsNullOrEmpty(cityId)) return false;

            if (IsTravelInProgress)
            {
                string busy = travelService.LastError;
                SetError(MapFormat.ErrorLine(string.IsNullOrEmpty(busy) ? "travel already in progress" : busy));
                Refresh();
                return false;
            }

            CityData city = gm.Catalog.FindCity(cityId);
            if (city == null)
            {
                SetError(MapFormat.ErrorLine("unknown city: '" + cityId + "'"));
                Refresh();
                return false;
            }

            bool isCurrent = string.Equals(city.id, gm.State.player.currentCityId, StringComparison.Ordinal);
            bool unlocked = CharacterSelectRules.IsCityUnlocked(gm.State.player, city);
            MapNodeStatus status = MapFormat.StatusOf(isCurrent, unlocked);

            if (status == MapNodeStatus.Current)
            {
                SetError("");
                Refresh();
                return false;
            }
            if (status == MapNodeStatus.Locked)
            {
                SetError(MapScreenFormat.LockLine(city.unlockLevel));
                Refresh();
                return false;
            }

            if (travelService != null)
            {
                string serviceError;
                bool started = travelService.TryTravel(cityId, out serviceError);
                if (!started)
                {
                    string message = string.IsNullOrEmpty(serviceError) ? travelService.LastError : serviceError;
                    SetError(MapFormat.ErrorLine(message));
                    Refresh();
                    return false;
                }
                SetError("");
                Close();
                return true;
            }

            CoreResult result = gm.Travel(cityId);
            if (!result.success)
            {
                SetError(MapFormat.ErrorLine(result.error));
                Refresh();
                return false;
            }

            Close();
            return true;
        }

        // ------------------------------------------------------------------ refresh

        private void Refresh()
        {
            EnsureUi();
            ApplyStaticText();
            GameManager gm = GameManager.Instance;
            bool hasGame = gm != null && gm.State != null && gm.State.player != null && gm.Catalog != null;
            IList<CityData> cities = hasGame ? gm.Catalog.cities : null;
            int cityCount = cities != null ? cities.Count : 0;
            if (hasGame && cityCount > 0) EnsureNodeCapacity(cityCount);
            EnsureCityArrays(cityCount);
            UpdateNavLabels();

            if (!hasGame || cityCount == 0)
            {
                _cityCount = 0;
                _selected = -1;
                HideAllNodes();
                ClearLinks();
                SetActiveSafe(_youAreHere, false);
                SetHint(MapScreenFormat.MapHint);
                SetDetailText("");
                SetDetailVisible(false);
                SetCityPanel(false, "");
                SetError("");
                return;
            }

            if (_selected < 0 || _selected >= cityCount) _selected = DefaultSelection(gm);
            _cityCount = cityCount;

            float areaW, areaH;
            ResolveAreaSize(out areaW, out areaH);

            string currentId = gm.State.player.currentCityId ?? "";
            List<CorridorNode> corridor = new List<CorridorNode>();
            List<int> corridorCityIndex = new List<int>();
            List<MapScreenPoint> rawLayout = new List<MapScreenPoint>();
            int currentAnchor = -1;

            for (int i = 0; i < cityCount; i++)
            {
                CityData city = cities[i];
                MapNodeView view = nodes != null && i < nodes.Length ? nodes[i] : null;
                if (city == null || string.IsNullOrEmpty(city.id) || view == null)
                {
                    if (i < _cityIds.Length) { _cityIds[i] = null; _cityNames[i] = null; }
                    HideNode(i);
                    continue;
                }

                CityState cs = gm.State.FindCity(city.id);
                int owned, total;
                SiteCounts(gm, city, cs, out owned, out total);
                bool isCurrent = string.Equals(city.id, currentId, StringComparison.Ordinal);
                bool unlocked = CharacterSelectRules.IsCityUnlocked(gm.State.player, city);
                MapNodeTone tone = MapScreenFormat.NodeToneOf(isCurrent, unlocked);
                bool selected = i == _selected;
                string displayName = CityDisplayName(city);

                _cityIds[i] = city.id;
                _cityNames[i] = displayName;

                MapScreenPoint point = MapScreenFormat.NodePosition(city.mapPosition.x, city.mapPosition.y, areaW, areaH, NodePadding);
                corridor.Add(new CorridorNode
                {
                    id = city.id,
                    x = point.x,
                    y = point.y,
                    neighbors = city.neighbors != null ? city.neighbors.ToArray() : new string[0]
                });
                corridorCityIndex.Add(i);
                rawLayout.Add(point);
                if (isCurrent) currentAnchor = rawLayout.Count - 1;

                if (view.root != null) SetActiveSafe(view.root, !_cityView);
                RestyleNodeView(view, selected, isCurrent, unlocked, tone);

                if (view.nameText != null)
                {
                    string prefix = selected ? "> " : "";
                    string label = MapScreenFormat.FitCardText(prefix + displayName, NameMaxChars);
                    if (view.nameText.text != label) view.nameText.text = label;
                    view.nameText.color = selected ? highlightNameColor : ToneColor(tone);
                }
                if (view.stateText != null)
                {
                    string state = MapScreenFormat.FitCardText(
                        MapScreenFormat.NodeStateText(isCurrent, unlocked, city.unlockLevel), MapScreenFormat.CardStateMaxChars);
                    if (view.stateText.text != state) view.stateText.text = state;
                    view.stateText.color = StateColor(tone);
                }
                if (view.detailText != null)
                {
                    // Third fixed row: tier + site count only (faction/threat/trait live in the detail panel).
                    SetActiveSafe(view.detailText.gameObject, true);
                    string row3 = MapScreenFormat.FitCardText(
                        MapScreenFormat.NodeDetailText(city.unlockLevel, owned, total), DetailRowMaxChars);
                    if (view.detailText.text != row3) view.detailText.text = row3;
                    view.detailText.color = unlocked ? lockedStateColor : LockedDetailColor;
                }
                if (view.button != null) view.button.interactable = true;
            }

            for (int i = cityCount; i < nodes.Length; i++)
            {
                if (i < _cityIds.Length) { _cityIds[i] = null; _cityNames[i] = null; }
                HideNode(i);
            }

            // De-overlapped layout (catalog order): apply the laid-out centres to both the node
            // rects and the corridor endpoints so links always connect the drawn pills. The
            // player's current city is the anchor and stays at its raw spot.
            List<MapScreenPoint> laidOut = MapScreenFormat.LayoutNodes(rawLayout, NodeWidth, NodeHeight, areaW, areaH, NodePadding,
                MapScreenFormat.NodeLayoutGap, currentAnchor);
            for (int k = 0; k < corridor.Count && k < laidOut.Count; k++)
            {
                corridor[k].x = laidOut[k].x;
                corridor[k].y = laidOut[k].y;
                MapNodeView laidView = corridorCityIndex[k] >= 0 && corridorCityIndex[k] < nodes.Length ? nodes[corridorCityIndex[k]] : null;
                if (laidView != null && laidView.rect != null)
                    laidView.rect.anchoredPosition = new Vector2(laidOut[k].x, laidOut[k].y);
            }

            RenderLinks(corridor);
            PlaceYouAreHere(corridor, currentAnchor, areaW, areaH);

            // Details panel for the selected city.
            string selId = _cityIds[_selected] ?? "";
            CityData selCity = gm.Catalog.FindCity(selId);
            if (selCity != null)
            {
                CityState selCs = gm.State.FindCity(selId);
                int selOwned, selTotal;
                SiteCounts(gm, selCity, selCs, out selOwned, out selTotal);
                bool selCurrent = string.Equals(selId, currentId, StringComparison.Ordinal);
                bool selUnlocked = CharacterSelectRules.IsCityUnlocked(gm.State.player, selCity);
                SetDetailText(BuildDetail(gm, selCity, selCs, selOwned, selTotal, selCurrent, selUnlocked));
            }
            else
            {
                SetDetailText("");
            }

            // City view page.
            if (_cityView)
            {
                BuildCityView(gm);
                SetCityPanel(true, _cityValue);
            }
            else
            {
                SetCityPanel(false, "");
            }

            SetDetailVisible(!_cityView && _detailValue.Length > 0);
            SetActiveSafe(linksRoot != null ? linksRoot.gameObject : null, !_cityView);
            SetHint(_cityView ? MapScreenFormat.CityHint : MapScreenFormat.MapHint);
        }

        private string BuildDetail(GameManager gm, CityData city, CityState cs, int owned, int total, bool isCurrent, bool unlocked)
        {
            string name = CityDisplayName(city);
            string title = MapScreenFormat.DetailTitle(name, city.unlockLevel);
            string state = MapScreenFormat.StateLabel(isCurrent, unlocked, city.unlockLevel);
            string sites = MapScreenFormat.SitesLine(owned, total);
            string wanted = MapScreenFormat.WantedLabel(gm.IsWanted, gm.IsWantedDeadOrAlive);
            int heat = cs != null ? cs.heat : 0;
            string heatLine = MapScreenFormat.HeatLine(heat, wanted);
            string districts = MapScreenFormat.DistrictsLine(DistrictNames(city));
            string trait = MapScreenFormat.TraitLine(city.traitName, CityTraitRules.LineFor(city));
            bool traveling = IsTravelInProgress;
            bool jailed = gm.IsJailed;
            bool canTravel = unlocked && !isCurrent;
            string action = MapScreenFormat.TravelActionLine(canTravel, isCurrent, jailed, traveling);
            string refusal = MapScreenFormat.RefusalLine(isCurrent, jailed, _errorValue);

            // One fact per line so nothing wraps over anything else (5-row detail banner copy in MapScreenFormat).
            return MapScreenFormat.DetailPanelBody(title, state, sites, heatLine, trait, districts, action, refusal);
        }

        private void BuildCityView(GameManager gm)
        {
            _cityLines.Clear();
            string cityId = gm.State.player.currentCityId ?? "";
            CityData city = gm.Catalog.FindCity(cityId);
            if (city == null)
            {
                _cityLines.Add(MapScreenFormat.NoSitesLine);
                _cityViewScroll = 0;
                _cityValue = MapScreenFormat.CityViewText(_cityLines, _cityViewScroll, CityViewRows);
                return;
            }

            CityState cs = gm.State.FindCity(city.id);
            List<BusinessSiteData> sites = new List<BusinessSiteData>();
            if (gm.Catalog.sites != null)
            {
                for (int i = 0; i < gm.Catalog.sites.Count; i++)
                {
                    BusinessSiteData site = gm.Catalog.sites[i];
                    if (site != null && site.cityId == city.id) sites.Add(site);
                }
            }

            bool[] ownedFlags = new bool[sites.Count];
            string[] owners = new string[sites.Count];
            int ownedTotal = 0;
            for (int i = 0; i < sites.Count; i++)
            {
                CityState siteCity;
                BusinessState bs = gm.State.FindBusiness(sites[i].siteId, out siteCity);
                string owner = bs != null ? (bs.owner ?? "") : "";
                owners[i] = owner;
                bool owned = owner == OwnerIds.Player;
                ownedFlags[i] = owned;
                if (owned) ownedTotal++;
            }

            // Districts (name · kind · sites owned/total, counted by BusinessSiteData.districtId).
            List<string> districtLines = new List<string>();
            if (city.districts != null && city.districts.Count > 0)
            {
                for (int d = 0; d < city.districts.Count; d++)
                {
                    DistrictData district = city.districts[d];
                    if (district == null) continue;
                    int dOwned = 0, dTotal = 0;
                    for (int i = 0; i < sites.Count; i++)
                    {
                        if (sites[i].districtId != district.id) continue;
                        dTotal++;
                        if (ownedFlags[i]) dOwned++;
                    }
                    string dName = !string.IsNullOrEmpty(district.displayName) ? district.displayName : district.id;
                    districtLines.Add(MapScreenFormat.DistrictLine(dName, district.kind, dOwned, dTotal));
                }
            }
            else
            {
                // Single-district city: one row for the whole city (district "—").
                districtLines.Add(MapScreenFormat.DistrictLine(MapScreenFormat.NoneMark, "", ownedTotal, sites.Count));
            }

            // Sites (business name · district · Owned / For sale $X / Other).
            List<string> siteLines = new List<string>();
            for (int i = 0; i < sites.Count; i++)
            {
                BusinessSiteData site = sites[i];
                BusinessData business = !string.IsNullOrEmpty(site.kind) ? gm.Catalog.FindBusinessByKind(site.kind) : null;
                string businessName = business != null && !string.IsNullOrEmpty(business.displayName)
                    ? business.displayName
                    : (!string.IsNullOrEmpty(site.kind) ? site.kind : site.siteId);
                string districtName = DistrictDisplayName(city, site.districtId);
                int askPrice = business != null ? business.askPrice : 0;
                string status = MapScreenFormat.SiteStatus(owners[i], askPrice);
                string line = MapScreenFormat.SiteLine(businessName, districtName, status);
                if (line.Length > 0) siteLines.Add(line);
            }

            string header = MapScreenFormat.CityHeader(CityDisplayName(city), ownedTotal, sites.Count);
            string traitLine = MapScreenFormat.TraitLine(city.traitName, CityTraitRules.LineFor(city));
            _cityLines.AddRange(MapScreenFormat.CityPageLines(header, traitLine, districtLines, siteLines));
            _cityViewScroll = MapScreenFormat.ClampScroll(_cityViewScroll, _cityLines.Count, CityViewRows);
            _cityValue = MapScreenFormat.CityViewText(_cityLines, _cityViewScroll, CityViewRows);
        }

        // ------------------------------------------------------------------ core helpers

        private int DefaultSelection(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null || gm.Catalog.cities == null) return -1;
            string currentId = gm.State.player.currentCityId ?? "";
            int count = gm.Catalog.cities.Count;
            for (int i = 0; i < count; i++)
            {
                CityData c = gm.Catalog.cities[i];
                if (c != null && c.id == currentId) return i;
            }
            return count > 0 ? 0 : -1;
        }

        private static string CityDisplayName(CityData city)
        {
            if (city == null) return "";
            return !string.IsNullOrEmpty(city.displayName) ? city.displayName : (city.id ?? "");
        }

        /// <summary>Sites owned by the player / catalog sites in the city (falls back to CityData.businessSites count when the catalog has no site rows).</summary>
        private static void SiteCounts(GameManager gm, CityData city, CityState cs, out int owned, out int total)
        {
            owned = 0;
            total = 0;
            if (gm == null || gm.Catalog == null || city == null) return;
            int catalogSites = 0;
            if (gm.Catalog.sites != null)
            {
                for (int i = 0; i < gm.Catalog.sites.Count; i++)
                {
                    BusinessSiteData site = gm.Catalog.sites[i];
                    if (site == null || site.cityId != city.id) continue;
                    catalogSites++;
                    CityState siteCity;
                    BusinessState bs = gm.State != null ? gm.State.FindBusiness(site.siteId, out siteCity) : null;
                    if (bs != null && bs.owner == OwnerIds.Player) owned++;
                }
            }
            if (catalogSites > 0)
            {
                total = catalogSites;
                return;
            }
            // No catalog site rows: count from CityState businesses if present, else the city's site ids.
            if (cs != null && cs.businesses != null && cs.businesses.Count > 0)
            {
                for (int i = 0; i < cs.businesses.Count; i++)
                {
                    BusinessState bs = cs.businesses[i];
                    if (bs == null) continue;
                    total++;
                    if (bs.owner == OwnerIds.Player) owned++;
                }
                return;
            }
            total = city.businessSites != null ? city.businessSites.Count : 0;
        }

        private static List<string> DistrictNames(CityData city)
        {
            List<string> names = new List<string>();
            if (city == null || city.districts == null) return names;
            for (int i = 0; i < city.districts.Count; i++)
            {
                DistrictData d = city.districts[i];
                if (d == null) continue;
                string name = !string.IsNullOrEmpty(d.displayName) ? d.displayName : d.id;
                if (!string.IsNullOrEmpty(name)) names.Add(name);
            }
            return names;
        }

        private static string DistrictDisplayName(CityData city, string districtId)
        {
            if (city == null || string.IsNullOrEmpty(districtId)) return "";
            if (city.districts != null)
            {
                for (int i = 0; i < city.districts.Count; i++)
                {
                    DistrictData d = city.districts[i];
                    if (d != null && d.id == districtId) return !string.IsNullOrEmpty(d.displayName) ? d.displayName : d.id;
                }
            }
            return districtId;
        }

        private string OwnerFactionName(GameManager gm, CityData city)
        {
            CityState cityState = gm.State.FindCity(city.id);
            string factionId = cityState != null && !string.IsNullOrEmpty(cityState.ownerFactionId)
                ? cityState.ownerFactionId
                : city.startingFactionId;
            if (string.IsNullOrEmpty(factionId)) return "";
            if (factionId == OwnerIds.Neutral) return "Neutral";
            if (factionId == OwnerIds.Player) return "Yours";
            return gm.FactionName(factionId);
        }

        private Color ToneColor(MapNodeTone tone)
        {
            switch (tone)
            {
                case MapNodeTone.Current: return highlightNameColor;
                case MapNodeTone.Unlocked: return nodeNameColor;
                default: return lockedStateColor;
            }
        }

        private Color StateColor(MapNodeTone tone)
        {
            switch (tone)
            {
                case MapNodeTone.Current: return currentStateColor;
                case MapNodeTone.Unlocked: return availableStateColor;
                default: return lockedStateColor;
            }
        }

        // ------------------------------------------------------------------ ui build / wiring

        private void EnsureUi()
        {
            if (_uiReady && panelRoot != null) return;
            if (panelRoot == null)
            {
                if (!buildRuntimeWhenMissing) return;
                BuildRuntimeScreen();
                _uiReady = true;
                return;
            }
            BuildRuntimeExtras(panelRoot.transform);
            _uiReady = true;
        }

        /// <summary>
        /// Builds the full runtime map screen under this transform: MAP_Panel (full-screen
        /// #0F0D0C alpha 0.94, raycast target) + MAP_Frame (ui_outline_16) + the extras.
        /// </summary>
        public void BuildRuntimeScreen()
        {
            GameObject panel = UiKit.NewUiObject("MAP_Panel", transform);
            panelRoot = panel;
            UiKit.Stretch(UiKit.RectOf(panel));
            Image bg = panel.AddComponent<Image>();
            Color dusk = new Color(UiKit.Bg.r, UiKit.Bg.g, UiKit.Bg.b, 0.94f);
            UiKit.Style(bg, UiKit.Round16(), dusk, true);
            UiKit.MakeImage(panel.transform, "MAP_Frame", UiKit.Outline16(), UiKit.Line,
                Vector2.zero, new Vector2(1f, 1f), new Vector2(20f, 20f), new Vector2(-20f, -20f), false);
            _runtimeBuilt = true;
            BuildRuntimeExtras(panel.transform);
        }

        /// <summary>Creates the parts a prefab (or the runtime panel) does not supply: title, map area, links, details panel, city view, error, hint.</summary>
        private void BuildRuntimeExtras(Transform panel)
        {
            if (panel == null) return;

            if (titleText == null)
            {
                titleText = UiKit.MakeText(panel, "MAP_Title", MapScreenFormat.Title, 32, UiKit.Amber, true, TextAnchor.MiddleLeft,
                    0f, 1f, 0f, 1f, 60f, -44f, 1200f, 44f);
            }

            if (mapArea == null)
            {
                GameObject areaGo = UiKit.NewUiObject("MAP_Nodes", panel);
                RectTransform art = UiKit.RectOf(areaGo);
                UiKit.Place(art, 0f, 1f, 0f, 1f, 60f, -96f, 1800f, 760f);
                mapArea = art;
                _areaWidth = 1800f;
                _areaHeight = 760f;
            }
            else if (mapArea.anchorMin == Vector2.zero && mapArea.anchorMax == Vector2.one)
            {
                // Reserve clean bottom space inside MAP_Frame for the horizontal detail banner so it never overlaps any city node.
                if (mapArea.offsetMin.y < MapScreenFormat.MapAreaBottomInset)
                    mapArea.offsetMin = new Vector2(mapArea.offsetMin.x, MapScreenFormat.MapAreaBottomInset);
            }

            Transform frameHost = (mapArea != null && mapArea.parent != null) ? mapArea.parent : panel;

            EnsureMapFrameAndMask();

            if (linksRoot == null)
            {
                GameObject linksGo = UiKit.NewUiObject("MAP_Links", mapArea);
                RectTransform lrt = UiKit.RectOf(linksGo);
                UiKit.Stretch(lrt);
                linksRoot = lrt;
            }
            // Route lines render BEHIND the node pills but IN FRONT of the illustrated overworld
            // map/frame: MAP_Links sits immediately after MAP_MapFrame under MAP_Nodes.
            if (linksRoot != null && mapArea != null && linksRoot.parent == mapArea)
            {
                Transform frameAnchor = mapArea.Find("MAP_MapFrame");
                if (frameAnchor == null) frameAnchor = mapArea.Find("MAP_OverworldArt");
                if (frameAnchor == null) frameAnchor = mapArea.Find("MAP_MapBackground");
                if (frameAnchor != null && frameAnchor != linksRoot)
                    linksRoot.SetSiblingIndex(frameAnchor.GetSiblingIndex() + 1);
            }

            if (detailText == null)
            {
                // Sleek bottom info banner docked cleanly inside the map frame under MAP_Nodes (zero node overlap).
                GameObject detailGo = UiKit.NewUiObject("MAP_DetailPanel", frameHost);
                RectTransform drt = UiKit.RectOf(detailGo);
                drt.anchorMin = new Vector2(0f, 0f);
                drt.anchorMax = new Vector2(1f, 0f);
                drt.pivot = new Vector2(0.5f, 0f);
                drt.offsetMin = new Vector2(40f, MapScreenFormat.DetailPanelBottomInset);
                drt.offsetMax = new Vector2(-40f, MapScreenFormat.DetailPanelTopInset);
                Image detailPanel = detailGo.AddComponent<Image>();
                UiKit.Style(detailPanel, UiKit.Round16(), new Color(0x14 / 255f, 0x11 / 255f, 0x0F / 255f, 0.96f), false);
                UiKit.MakeStretchedImage(detailGo.transform, "MAP_DetailOutline", UiKit.Outline16(), new Color(UiKit.Amber.r, UiKit.Amber.g, UiKit.Amber.b, 0.55f), false);
                _detailPanel = detailGo;
                detailText = UiKit.MakeText(detailGo.transform, "MAP_Details", "", 15, UiKit.Cream, false, TextAnchor.UpperLeft,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, true);
                UiKit.Stretch(UiKit.RectOf(detailText.gameObject), 20f, 10f, 20f, 10f);
            }
            if (detailText != null)
            {
                detailText.horizontalOverflow = HorizontalWrapMode.Wrap;
                detailText.verticalOverflow = VerticalWrapMode.Truncate;
                GameObject detailMaskHost = _detailPanel != null ? _detailPanel : detailText.transform.parent != null ? detailText.transform.parent.gameObject : null;
                if (detailMaskHost != null && detailMaskHost.GetComponent<RectMask2D>() == null)
                    detailMaskHost.AddComponent<RectMask2D>();
            }

            if (cityText == null)
            {
                cityText = UiKit.MakeText(frameHost, "MAP_CityView", "", 18, UiKit.Cream, false, TextAnchor.UpperLeft,
                    0f, 1f, 0f, 1f, 44f, -104f, 1400f, 660f, true);
            }

            if (errorText == null)
            {
                errorText = UiKit.MakeText(frameHost, "MAP_Error", "", 16, UiKit.Red, true, TextAnchor.MiddleRight,
                    1f, 0f, 1f, 0f, -44f, 16f, 620f, 26f);
            }

            if (hintText == null)
            {
                hintText = UiKit.MakeText(frameHost, "MAP_Hint", MapScreenFormat.MapHint, 16, UiKit.Muted, false, TextAnchor.MiddleLeft,
                    0f, 0f, 0f, 0f, 44f, 16f, 800f, 26f);
            }

            if (_cityViewButton == null)
                _cityViewButton = CreateMapButton(frameHost, "MAP_Btn_CityView", MapScreenFormat.CityViewButtonLabel, 196f, 156f);
            if (_closeButton == null)
                _closeButton = CreateMapButton(frameHost, "MAP_Btn_Close", MapScreenFormat.CloseButtonLabel, 40f, 140f);

            if (nodes == null) nodes = new MapNodeView[0];
        }

        /// <summary>
        /// Illustrated Castle Crashers-style Heartland overworld map backdrop inside MAP_Nodes,
        /// framed by MAP_MapFrame with RectMask2D so routes and pins never bleed outside.
        /// Falls back to tinted cartographic backdrop if the art texture is not present.
        /// </summary>
        private void EnsureMapFrameAndMask()
        {
            if (mapArea == null) return;
            if (mapArea.GetComponent<RectMask2D>() == null) mapArea.gameObject.AddComponent<RectMask2D>();
            if (mapArea.Find("MAP_MapBackground") == null)
                UiKit.MakeStretchedImage(mapArea, "MAP_MapBackground", UiKit.Round16(), UiKit.PanelOpaque, false);

            Texture2D artTex = Resources.Load<Texture2D>(OverworldArtResource);
            Transform existingArt = mapArea.Find("MAP_OverworldArt");
            if (artTex != null && existingArt == null)
            {
                GameObject artGo = UiKit.NewUiObject("MAP_OverworldArt", mapArea);
                UiKit.Stretch(UiKit.RectOf(artGo));
                RawImage raw = artGo.AddComponent<RawImage>();
                raw.texture = artTex;
                raw.color = Color.white;
                raw.raycastTarget = false;
                existingArt = artGo.transform;
            }

            if (mapArea.Find("MAP_MapFrame") == null)
                UiKit.MakeStretchedImage(mapArea, "MAP_MapFrame", UiKit.Outline16(), new Color(UiKit.Amber.r, UiKit.Amber.g, UiKit.Amber.b, 0.72f), false);

            Transform frameT = mapArea.Find("MAP_MapFrame");
            if (frameT != null) frameT.SetAsFirstSibling();
            if (existingArt != null) existingArt.SetAsFirstSibling();
            Transform bgT = mapArea.Find("MAP_MapBackground");
            if (bgT != null) bgT.SetAsFirstSibling();
        }

        /// <summary>
        /// One pill header button (UiKit.Pill, raycast target) with a centred label child. Buttons
        /// live directly under the panel (above the map/city-view region) and are never deactivated
        /// by Refresh, so they stay visible — and clickable — in the city view too.
        /// </summary>
        private Button CreateMapButton(Transform panel, string nodeName, string label, float rightInset, float width)
        {
            Image pill = UiKit.MakeSizedImage(panel, nodeName, UiKit.Pill(), UiKit.Panel2,
                1f, 1f, 1f, 1f, -rightInset, -24f, width, 40f, true);
            Button button = pill.gameObject.AddComponent<Button>();
            button.targetGraphic = pill;
            Text text = UiKit.MakeText(pill.transform, nodeName + "_Label", label, 16, UiKit.Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, false);
            UiKit.Stretch(UiKit.RectOf(text.gameObject), 8f, 0f, 8f, 0f);
            text.verticalOverflow = VerticalWrapMode.Truncate;
            if (nodeName == "MAP_Btn_CityView")
            {
                _cityViewButtonLabel = text;
                _cityViewButtonAction = OnCityViewButtonClicked;
                button.onClick.AddListener(_cityViewButtonAction);
            }
            else
            {
                _closeButtonLabel = text;
                _closeButtonAction = OnCloseButtonClicked;
                button.onClick.AddListener(_closeButtonAction);
            }
            pill.transform.SetAsLastSibling();
            return button;
        }

        /// <summary>Keeps the two nav pill labels in step with the view: "[C] City View" on the map, "[C] Map" in city view.</summary>
        private void UpdateNavLabels()
        {
            string cityLabel = _cityView ? MapScreenFormat.MapViewButtonLabel : MapScreenFormat.CityViewButtonLabel;
            if (_cityViewButtonLabel != null && _cityViewButtonLabel.text != cityLabel) _cityViewButtonLabel.text = cityLabel;
            string closeLabel = MapScreenFormat.CloseButtonLabel;
            if (_closeButtonLabel != null && _closeButtonLabel.text != closeLabel) _closeButtonLabel.text = closeLabel;
        }

        private void OnCityViewButtonClicked()
        {
            if (!IsOpen) return;
            // [C] semantics in both views: enters the city view from the map, returns from it.
            if (_cityView) SetCityView(false);
            else SetCityView(true);
        }

        private void OnCloseButtonClicked()
        {
            Close();
        }

        private void EnsureCityArrays(int count)
        {
            if (_cityIds == null || _cityIds.Length != count)
            {
                _cityIds = new string[count];
                _cityNames = new string[count];
            }
        }

        private void EnsureNodeCapacity(int count)
        {
            int have = nodes != null ? nodes.Length : 0;
            if (count <= have) return;
            if (mapArea == null) return;
            MapNodeView[] grown = new MapNodeView[count];
            if (nodes != null) Array.Copy(nodes, grown, nodes.Length);
            for (int i = have; i < count; i++) grown[i] = CreateRuntimeNode(i);
            nodes = grown;
            _buttonActions = null;
            _buttonsBound = false;
            BindButtons();
        }

        private MapNodeView CreateRuntimeNode(int index)
        {
            string node = "MAP_Node_" + (index + 1);
            MapNodeView view = new MapNodeView();
            Image pill = UiKit.MakeSizedImage(mapArea, node, UiKit.Pill(), UiKit.Panel2,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, NodeWidth, NodeHeight, true);
            view.pill = pill;
            view.root = pill.gameObject;
            view.rect = UiKit.RectOf(pill.gameObject);
            view.button = pill.gameObject.AddComponent<Button>();
            view.marker = UiKit.MakeSizedImage(pill.transform, node + "_Marker", UiKit.Disc(), UiKit.Cream,
                0f, 0.5f, 0f, 0.5f, 14f, 0f, 14f, 14f, false);
            view.nameText = UiKit.MakeText(pill.transform, node + "_Name", "", 16, UiKit.Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 40f, -8f, NodeWidth - 48f, 22f);
            view.stateText = UiKit.MakeText(pill.transform, node + "_State", "", 12, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 40f, -32f, NodeWidth - 48f, 18f);
            view.detailText = UiKit.MakeText(pill.transform, node + "_Detail", "", 11, UiKit.Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 40f, -52f, NodeWidth - 48f, 18f);
            // Node pills always draw after (on top of) MAP_Links.
            pill.transform.SetAsLastSibling();
            return view;
        }

        private void ResolveAreaSize(out float width, out float height)
        {
            if (_areaWidth > 0f && _areaHeight > 0f)
            {
                width = _areaWidth;
                height = _areaHeight;
                return;
            }
            if (mapArea != null)
            {
                Rect r = mapArea.rect;
                width = r.width;
                height = r.height;
                return;
            }
            width = 0f;
            height = 0f;
        }

        private void RestyleNodeView(MapNodeView view, bool selected, bool isCurrent, bool unlocked, MapNodeTone tone)
        {
            if (view == null || view.root == null) return;
            if (view.rect != null) view.rect.sizeDelta = new Vector2(NodeWidth, NodeHeight);
            if (view.pill == null) view.pill = view.root.GetComponent<Image>();
            if (view.pill != null)
            {
                Color bg = selected
                    ? new Color(0.24f, 0.16f, 0.08f, 0.96f)
                    : (isCurrent ? new Color(0.16f, 0.12f, 0.08f, 0.94f) : (unlocked ? new Color(0.10f, 0.08f, 0.07f, 0.90f) : LockedPanelColor));
                UiKit.Style(view.pill, UiKit.Round8(), bg, true);
            }
            Transform outlineT = view.root.transform.Find("MAP_Node_Border");
            Image border = outlineT != null ? outlineT.GetComponent<Image>() : null;
            if (border == null)
            {
                border = UiKit.MakeStretchedImage(view.root.transform, "MAP_Node_Border", UiKit.Outline16(), UiKit.Amber, false);
            }
            if (border != null)
            {
                int viewIndex = nodes != null ? Array.IndexOf(nodes, view) : -1;
                bool hovered = viewIndex >= 0 && viewIndex == _hover && !selected;
                Color borderColor = hovered ? HoverBorderColor : selected
                    ? UiKit.Amber
                    : (isCurrent ? new Color(0.95f, 0.78f, 0.42f, 0.85f)
                        : (unlocked ? new Color(0.85f, 0.78f, 0.64f, 0.55f) : new Color(0.42f, 0.38f, 0.34f, 0.45f)));
                border.color = borderColor;
            }
            if (view.marker == null)
            {
                Transform pinT = view.root.transform.Find("MAP_Node_Pin");
                view.marker = pinT != null ? pinT.GetComponent<Image>() : null;
                if (view.marker == null)
                {
                    view.marker = UiKit.MakeSizedImage(view.root.transform, "MAP_Node_Pin", UiKit.Disc(), UiKit.Amber,
                        0f, 0.5f, 0f, 0.5f, 12f, 0f, 18f, 18f, false);
                }
            }
            if (view.marker != null)
            {
                Color pinColor = isCurrent
                    ? UiKit.Amber
                    : (unlocked ? new Color(0.96f, 0.88f, 0.64f, 1f) : new Color(0.48f, 0.45f, 0.42f, 0.85f));
                UiKit.Style(view.marker, UiKit.Disc(), pinColor, false);
                RectTransform mrt = view.marker.rectTransform;
                UiKit.Place(mrt, 0f, 0.5f, 0f, 0.5f, 14f, 0f, 16f, 16f);
                SetActiveSafe(view.marker.gameObject, unlocked);
            }
            EnsureLockIcon(view.root.transform, !unlocked);
            if (view.nameText != null)
            {
                RectTransform nrt = view.nameText.rectTransform;
                UiKit.Place(nrt, 0f, 1f, 0f, 1f, 40f, -8f, NodeWidth - 48f, 22f);
                view.nameText.fontSize = 16;
                view.nameText.fontStyle = FontStyle.Bold;
                view.nameText.alignment = TextAnchor.MiddleLeft;
                view.nameText.horizontalOverflow = HorizontalWrapMode.Wrap;
                view.nameText.verticalOverflow = VerticalWrapMode.Truncate;
            }
            if (view.stateText != null)
            {
                RectTransform srt = view.stateText.rectTransform;
                UiKit.Place(srt, 0f, 1f, 0f, 1f, 40f, -32f, NodeWidth - 48f, 18f);
                view.stateText.fontSize = 12;
                view.stateText.alignment = TextAnchor.MiddleLeft;
                view.stateText.horizontalOverflow = HorizontalWrapMode.Wrap;
                view.stateText.verticalOverflow = VerticalWrapMode.Truncate;
            }
            if (view.detailText != null)
            {
                RectTransform drt = view.detailText.rectTransform;
                UiKit.Place(drt, 0f, 1f, 0f, 1f, 40f, -52f, NodeWidth - 48f, 18f);
                view.detailText.fontSize = 11;
                view.detailText.alignment = TextAnchor.MiddleLeft;
                view.detailText.horizontalOverflow = HorizontalWrapMode.Wrap;
                view.detailText.verticalOverflow = VerticalWrapMode.Truncate;
            }
        }

        /// <summary>Drawn padlock (body + shackle) on a locked card; no font glyph needed.</summary>
        private static void EnsureLockIcon(Transform card, bool show)
        {
            Transform lockT = card.Find("MAP_Node_Lock");
            if (lockT == null)
            {
                GameObject holder = UiKit.NewUiObject("MAP_Node_Lock", card);
                UiKit.Place(UiKit.RectOf(holder), 0f, 0.5f, 0f, 0.5f, 12f, 0f, 20f, 22f);
                Color metal = new Color(0.78f, 0.7f, 0.55f, 1f);
                UiKit.MakeSizedImage(holder.transform, "Shackle", UiKit.Outline16(), metal, 0.5f, 1f, 0.5f, 1f, 0f, 0f, 12f, 12f, false);
                UiKit.MakeSizedImage(holder.transform, "Body", UiKit.Round8(), metal, 0.5f, 0f, 0.5f, 0f, 0f, 0f, 18f, 12f, false);
                lockT = holder.transform;
            }
            SetActiveSafe(lockT.gameObject, show);
        }

        private void UpdateHover()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            int hover = -1;
            if (!_cityView && nodes != null)
            {
                Vector2 mouse = Input.mousePosition;
                if (_canvasCache == null) _canvasCache = GetComponentInParent<Canvas>();
                Camera cam = _canvasCache != null && _canvasCache.renderMode != RenderMode.ScreenSpaceOverlay ? _canvasCache.worldCamera : null;
                for (int i = 0; i < nodes.Length && i < _cityCount; i++)
                {
                    MapNodeView v = nodes[i];
                    if (v == null || v.rect == null || v.root == null || !v.root.activeInHierarchy) continue;
                    if (RectTransformUtility.RectangleContainsScreenPoint(v.rect, mouse, cam)) { hover = i; break; }
                }
            }
            if (hover != _hover) { _hover = hover; Refresh(); }
#endif
        }

        /// <summary>Amber callout above (or below, near the top edge) the current city's card.</summary>
        private void PlaceYouAreHere(List<CorridorNode> corridor, int currentAnchor, float areaW, float areaH)
        {
            if (mapArea == null) return;
            if (_youAreHere == null)
            {
                Image tag = UiKit.MakeSizedImage(mapArea, "MAP_YouAreHere", UiKit.Pill(), UiKit.Amber,
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, MapScreenFormat.YouAreHereWidth, MapScreenFormat.YouAreHereHeight, false);
                Text t = UiKit.MakeText(tag.transform, "MAP_YouAreHere_Label", "YOU ARE HERE", 11, new Color(0.1f, 0.07f, 0.04f, 1f), true, TextAnchor.MiddleCenter,
                    0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, false);
                UiKit.Stretch(UiKit.RectOf(t.gameObject), 2f, 0f, 2f, 0f);
                _youAreHere = tag.gameObject;
            }
            bool show = !_cityView && currentAnchor >= 0 && currentAnchor < corridor.Count;
            SetActiveSafe(_youAreHere, show);
            if (!show) return;
            CorridorNode n = corridor[currentAnchor];
            float cy = MapScreenFormat.YouAreHereCenterY(n.y, NodeHeight, areaH);
            UiKit.Place(UiKit.RectOf(_youAreHere), 0.5f, 0.5f, 0.5f, 0.5f, n.x, cy, MapScreenFormat.YouAreHereWidth, MapScreenFormat.YouAreHereHeight);
            _youAreHere.transform.SetAsLastSibling();
        }

        private void RenderLinks(List<CorridorNode> corridor)
        {
            if (linksRoot == null) return;
            List<CorridorSegment> segments = MapScreenFormat.CorridorSegments(corridor);
            Color outlineColor = new Color(0.14f, 0.10f, 0.07f, 0.88f);
            Color roadColor = new Color(0.96f, 0.84f, 0.52f, 0.92f);

            while (_runtimeLinks.Count < segments.Count)
            {
                Image img = UiKit.MakeSizedImage(linksRoot, "MAP_Link_" + _runtimeLinks.Count, UiKit.Round8(), outlineColor,
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 10f, 8f, false);
                UiKit.MakeStretchedImage(img.transform, "RoadFill", UiKit.Round8(), roadColor, false);
                RectTransform fillRt = UiKit.RectOf(img.transform.Find("RoadFill").gameObject);
                if (fillRt != null) UiKit.Stretch(fillRt, 0f, 2f, 0f, 2f);
                _runtimeLinks.Add(img.gameObject);
            }

            for (int i = 0; i < _runtimeLinks.Count; i++)
            {
                GameObject go = _runtimeLinks[i];
                if (go == null) continue;
                if (i >= segments.Count)
                {
                    if (go.activeSelf) go.SetActive(false);
                    continue;
                }
                CorridorSegment s = segments[i];
                RectTransform rt = UiKit.RectOf(go);
                UiKit.Place(rt, 0.5f, 0.5f, 0.5f, 0.5f, s.midX, s.midY, Math.Max(1f, s.length), 8f);
                if (rt != null) rt.localRotation = Quaternion.Euler(0f, 0f, s.angleDeg);
                if (!go.activeSelf) go.SetActive(true);
            }
            _linkSignature = segments.Count;
            RenderLinkLabels(segments);
        }

        /// <summary>Distance pill at each route midpoint (only where the visible stretch between two cards is long enough).</summary>
        private void RenderLinkLabels(List<CorridorSegment> segments)
        {
            while (_linkLabels.Count < segments.Count)
            {
                Image bg = UiKit.MakeSizedImage(linksRoot, "MAP_LinkLabel_" + _linkLabels.Count, UiKit.Pill(), new Color(0.08f, 0.065f, 0.05f, 0.95f),
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, MapScreenFormat.LinkLabelWidth, MapScreenFormat.LinkLabelHeight, false);
                Text t = UiKit.MakeText(bg.transform, "Km", "", 11, UiKit.Cream, false, TextAnchor.MiddleCenter, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, false);
                UiKit.Stretch(UiKit.RectOf(t.gameObject), 2f, 0f, 2f, 0f);
                _linkLabels.Add(bg.gameObject);
                _linkLabelTexts.Add(t);
            }
            for (int i = 0; i < _linkLabels.Count; i++)
            {
                GameObject go = _linkLabels[i];
                if (go == null) continue;
                bool show = false;
                if (i < segments.Count)
                {
                    CorridorSegment s = segments[i];
                    show = MapScreenFormat.LinkLabelVisible(s, NodeWidth, NodeHeight);
                    if (show)
                    {
                        UiKit.Place(UiKit.RectOf(go), 0.5f, 0.5f, 0.5f, 0.5f, s.midX, s.midY, MapScreenFormat.LinkLabelWidth, MapScreenFormat.LinkLabelHeight);
                        Text t = i < _linkLabelTexts.Count ? _linkLabelTexts[i] : null;
                        string label = MapScreenFormat.LinkDistanceKm(s.length) + " km";
                        if (t != null && t.text != label) t.text = label;
                    }
                }
                SetActiveSafe(go, show);
            }
        }

        private void ClearLinks()
        {
            for (int i = 0; i < _runtimeLinks.Count; i++)
            {
                if (_runtimeLinks[i] != null && _runtimeLinks[i].activeSelf) _runtimeLinks[i].SetActive(false);
            }
            for (int i = 0; i < _linkLabels.Count; i++)
            {
                if (_linkLabels[i] != null && _linkLabels[i].activeSelf) _linkLabels[i].SetActive(false);
            }
            _linkSignature = 0;
        }

        private void HideAllNodes()
        {
            if (nodes == null) return;
            for (int i = 0; i < nodes.Length; i++) HideNode(i);
        }

        private void HideNode(int index)
        {
            if (nodes == null || index < 0 || index >= nodes.Length) return;
            MapNodeView view = nodes[index];
            if (view == null) return;
            if (view.nameText != null && view.nameText.text.Length > 0) view.nameText.text = "";
            if (view.stateText != null && view.stateText.text.Length > 0) view.stateText.text = "";
            if (view.detailText != null && view.detailText.text.Length > 0) view.detailText.text = "";
            if (view.button != null) view.button.interactable = false;
            if (view.root != null) SetActiveSafe(view.root, false);
        }

        private void SetDetailText(string text)
        {
            // Length-budget guard (null-safe): each line capped through MapScreenFormat, whole
            // body capped, so the detail panel can never overflow its masked rect.
            string clean = MapScreenFormat.TruncateLines(text, MapScreenFormat.DetailLineMaxChars);
            if (clean.Length > MapScreenFormat.DetailBodyMaxChars) clean = MapScreenFormat.Truncate(clean, MapScreenFormat.DetailBodyMaxChars);
            _detailValue = clean;
            if (detailText != null && detailText.text != _detailValue) detailText.text = _detailValue;
        }

        private void SetDetailVisible(bool visible)
        {
            if (_detailPanel != null) SetActiveSafe(_detailPanel, visible);
            if (detailText != null) SetActiveSafe(detailText.gameObject, visible);
        }

        private void SetCityPanel(bool visible, string text)
        {
            if (cityText == null) return;
            if (cityText.text != (text ?? "")) cityText.text = text ?? "";
            SetActiveSafe(cityText.gameObject, visible);
        }

        private void SetHint(string text)
        {
            _hintValue = text ?? "";
            if (hintText != null && hintText.text != _hintValue) hintText.text = _hintValue;
        }

        private void SetError(string text)
        {
            _errorValue = text ?? "";
            if (errorText == null) return;
            if (errorText.text != _errorValue) errorText.text = _errorValue;
            bool visible = _errorValue.Length > 0;
            if (errorText.gameObject != null && errorText.gameObject.activeSelf != visible)
            {
                errorText.gameObject.SetActive(visible);
            }
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        private void WarnMissingRefsOnce()
        {
            if (_warnedMissingRefs) return;
            _warnedMissingRefs = true;
            if (panelRoot == null && !buildRuntimeWhenMissing)
            {
                Debug.LogWarning("WorldMapController: no panelRoot assigned and buildRuntimeWhenMissing is off; the map screen will not show.");
            }
        }
    }
}
