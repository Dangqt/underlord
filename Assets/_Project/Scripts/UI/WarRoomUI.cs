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
    /// Public surface of the War Room screens (also callable through a serialized MonoBehaviour,
    /// e.g. a world "War Room" terminal: Show()/Hide()/Toggle()/OpenTab()/Refresh()/IsVisible).
    /// </summary>
    public interface IWarRoomView
    {
        bool IsVisible { get; }
        void Show();
        void Hide();
        void Toggle();
        void OpenTab(int tabIndex);
        void Refresh();
    }

    /// <summary>
    /// War Room screens (L5-L7; docs/narrative/hud-spec.md section 21). Legacy uGUI Text/Image/
    /// Button only, no TMP. One frame (WAR_Panel) with six tab pages:
    ///   0 Lieutenants, 1 Civic, 2 Convoys, 3 Market, 4 Fronts, 5 Quests.
    ///
    /// Screen + key ownership (Ada UI/UX audit M-4): UIScreenStack screen "war_room" (Meta, sort 0,
    /// IScreen implemented on this component, registered in OnEnable and synced in Show()/Hide()) —
    /// the stack policy owns cursor / timeScale while it is up. `R` toggles only from the bare live
    /// HUD: the toggle is gated by !UIScreenStack.ClosedThisFrame, !UIScreenRules.FrontMenuActive,
    /// !UIScreenStack.WorldInputBlocked, CurrentLayer == WorldHud, nothing open on the stack
    /// (CanToggleFromHud) and !IsBlockedByOverlay(); IsBlockedByOverlay() now treats ANY open screen
    /// on UIScreenStack other than this War Room (LiveOverlay / Meta / System: phone, map, vendor,
    /// container, recipe bench, pause, settings, confirm, report, crisis, ...) as blocking, so R
    /// never opens the War Room beneath a modal or runtime panel. While visible, every legacy key
    /// (Esc, digits, W/A/S/D, Enter, P/X/Tab/K, Q/E, M, arrows) is read only when the War Room is the
    /// sole top screen (CanHandleLegacyKeys: IsTop(this), TopScreenId "war_room", no other open
    /// screen, not on a close frame); R/Esc close it only under the same gate. The world keeps
    /// running behind the panel's own logic (no timeScale writes in this class); the stack layer
    /// policy for Meta applies cursor/timeScale as it does for every Meta panel. Digits 1-6 (and
    /// 7-9/0/M with the extended strip) open a tab. All copy comes from the engine-free
    /// WarRoomFormat / SyndicateFormat (UL.Gameplay namespace Underlord.UI); every number comes
    /// from Core (GameManager / State / Catalog).
    ///
    /// Actions call one GameManager method each and never write WorldState:
    ///   lieutenants: TryHireLieutenant(id, city) / TryPayLieutenant(id) / TryDismissLieutenant(id)
    ///   civic: TryBribePillar(cityId, pillarId)
    ///   convoys: TryDispatchConvoy(from, to, product, units)
    ///   quests: TryClaimQuest(questId)
    /// Refusals land in WAR_Error via WarRoomFormat.ErrorLine(Core result.error).
    ///
    /// Refresh: on Show, on tab/selection/filter/page changes, and (while visible) on
    /// GameEvents.OnStateReplaced / OnWorldEvent / OnCashChanged / OnTimeChanged / OnDayRolled.
    /// No per-frame work while open except the legacy-input block (#if ENABLE_LEGACY_INPUT_MANAGER).
    ///
    /// Serialized nodes follow hud-spec section 21 names (see the notebook handoff for the full
    /// tree and the Wire(...) helpers); any unassigned node is skipped silently.
    /// </summary>
    public sealed class WarRoomUI : MonoBehaviour, IWarRoomView, IScreen
    {
        [Header("Frame (WAR_Panel)")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Text titleText;        // WAR_Title ("War Room")
        [SerializeField] private Text errorText;        // WAR_Error (top-right, red)
        [SerializeField] private Text hintText;         // WAR_Hint
        [SerializeField] private Button closeButton;    // optional close button
        [SerializeField] private KeyCode toggleKey = KeyCode.R; // R toggles; KeyCode.None disables the key
        [Tooltip("WAR_Tab_1..6 buttons.")]
        [SerializeField] private Button[] tabButtons = new Button[0];
        [Tooltip("WAR_Tab_1..6 Text labels.")]
        [SerializeField] private Text[] tabLabels = new Text[0];
        [Tooltip("WAR_Tab_Lieutenants, WAR_Tab_Civic, WAR_Tab_Convoys, WAR_Tab_Market, WAR_Tab_Fronts, WAR_Tab_Quests (index = tab 0..5).")]
        [SerializeField] private GameObject[] pages = new GameObject[0];

        [Header("Lieutenants page (WAR_Tab_Lieutenants)")]
        [SerializeField] private Text ltHeaderText;     // WAR_Lt_Count
        [SerializeField] private Text ltAlertText;      // WAR_Lt_Alert
        [SerializeField] private Text ltEmptyText;      // optional empty / filter-empty line
        [SerializeField] private Text ltActionText;     // optional selected-row action line (+ filter)
        [SerializeField] private GameObject[] ltRowRoots = new GameObject[0]; // WAR_Lt_Row_1..8
        [SerializeField] private Text[] ltRowNames = new Text[0];  // WAR_Lt_Row_n_Name
        [SerializeField] private Text[] ltRowCities = new Text[0]; // WAR_Lt_Row_n_City
        [SerializeField] private Text[] ltRowStats = new Text[0];  // WAR_Lt_Row_n_Stats (Morale / Loyalty / Grudge)
        [SerializeField] private Text[] ltRowWages = new Text[0];  // WAR_Lt_Row_n_Wage
        [SerializeField] private Text[] ltRowStates = new Text[0]; // WAR_Lt_Row_n_State
        [SerializeField] private Button[] ltRowButtons = new Button[0]; // optional: click selects the row
        [SerializeField] private Button ltPrevButton;   // optional page back
        [SerializeField] private Button ltNextButton;   // optional page forward

        [Header("Civic page (WAR_Tab_Civic)")]
        [SerializeField] private Text civicHeaderText;  // WAR_Civic_City
        [SerializeField] private Text civicEmptyText;   // optional
        [SerializeField] private Text civicActionText;  // optional hint (cost / cooldown)
        [SerializeField] private GameObject[] civicRowRoots = new GameObject[0]; // WAR_Civic_Row_1..4
        [SerializeField] private Text[] civicRowNames = new Text[0];  // name + state word
        [SerializeField] private Text[] civicRowFavors = new Text[0]; // WAR_Civic_Row_n_Favor
        [SerializeField] private Image[] civicRowFavorFills = new Image[0]; // optional favor bars
        [SerializeField] private Text[] civicRowRoles = new Text[0];
        [SerializeField] private Text[] civicRowBenefits = new Text[0];
        [SerializeField] private Text[] civicRowActions = new Text[0]; // WAR_Civic_Row_n_Action
        [SerializeField] private Button[] civicRowButtons = new Button[0]; // optional: click = bribe
        [SerializeField] private Button civicPrevButton;
        [SerializeField] private Button civicNextButton;

        [Header("Convoys page (WAR_Tab_Convoys)")]
        [SerializeField] private Text convoyHeaderText; // WAR_Convoy_Summary
        [SerializeField] private Text convoyEmptyText;  // optional
        [SerializeField] private GameObject[] convoyRowRoots = new GameObject[0]; // WAR_Convoy_Row_1..6
        [SerializeField] private Text[] convoyRowTexts = new Text[0];
        [SerializeField] private GameObject dispatchPanel; // WAR_Convoy_Dispatch
        [SerializeField] private Text dispatchText;      // From / To / Product / Units block + summary
        [SerializeField] private Text dispatchSummaryText; // optional summary line only
        [SerializeField] private Button dispatchConfirmButton; // WAR_Convoy_Dispatch_Confirm
        [SerializeField] private Button dispatchFromPrevButton;
        [SerializeField] private Button dispatchFromNextButton;
        [SerializeField] private Button dispatchToPrevButton;
        [SerializeField] private Button dispatchToNextButton;
        [SerializeField] private Button dispatchProductPrevButton;
        [SerializeField] private Button dispatchProductNextButton;
        [SerializeField] private Button dispatchUnitsMinusButton;
        [SerializeField] private Button dispatchUnitsPlusButton;
        [SerializeField] private GameObject weighPanel;  // WAR_Convoy_Weigh
        [SerializeField] private Text weighTitleText;
        [SerializeField] private Text weighText;
        [SerializeField] private Text[] weighOptionTexts = new Text[0]; // 3 lines

        [Header("Market page (WAR_Tab_Market)")]
        [SerializeField] private Text marketHeaderText; // WAR_Market_City
        [SerializeField] private Text marketEmptyText;  // optional
        [SerializeField] private GameObject[] marketRowRoots = new GameObject[0]; // WAR_Market_Row_1..8
        [SerializeField] private Text[] marketRowTexts = new Text[0];
        [SerializeField] private Button marketPrevButton;
        [SerializeField] private Button marketNextButton;

        [Header("Fronts page (WAR_Tab_Fronts)")]
        [SerializeField] private Text frontsHeaderText; // WAR_Fronts_Count
        [SerializeField] private Text frontsEmptyText;  // optional
        [SerializeField] private GameObject[] frontRowRoots = new GameObject[0]; // WAR_Front_Row_1..10
        [SerializeField] private Text[] frontRowTexts = new Text[0];
        [SerializeField] private Text[] frontRowDetails = new Text[0];

        [Header("Quests page (WAR_Tab_Quests)")]
        [SerializeField] private Text questsHeaderText; // WAR_Quests_Tab
        [SerializeField] private Text questsEmptyText;  // optional
        [SerializeField] private GameObject[] questRowRoots = new GameObject[0]; // WAR_Quest_Row_1..4
        [SerializeField] private Text[] questRowTexts = new Text[0];
        [SerializeField] private Text[] questRowDetails = new Text[0];
        [SerializeField] private Button questsPrevButton;
        [SerializeField] private Button questsNextButton;
        [SerializeField] private Button questsClaimButton;


        // ------------------------------------------------------------ L8-L10 pages (hud-spec section 23; appended, v1 nodes untouched)

        [Header("Nemesis page (WAR_Tab_Nemesis, tab 6)")]
        [SerializeField] private Text nemesisHeaderText;    // WAR_Nem_Count
        [SerializeField] private Text nemesisEmptyText;     // optional
        [SerializeField] private Text nemesisDossierText;   // WAR_Nem_Dossier (selected boss: profile + trait + defeat line)
        [SerializeField] private Text nemesisActionText;    // WAR_Nem_Action (Sit-Down / Strike line, armed confirm)
        [Tooltip("WAR_Nem_Row_1..6 roots.")]
        [SerializeField] private GameObject[] nemesisRows = new GameObject[0];
        [SerializeField] private Text[] nemesisRowNames = new Text[0];   // WAR_Nem_Row_n_Name
        [SerializeField] private Text[] nemesisRowStates = new Text[0];  // WAR_Nem_Row_n_State
        [SerializeField] private Text[] nemesisRowDetails = new Text[0]; // WAR_Nem_Row_n_Detail (city · trait · grudge · risk words)
        [SerializeField] private Button[] nemesisRowButtons = new Button[0]; // optional: click selects the row
        [SerializeField] private Button nemesisStrikeButton;  // optional WAR_Nem_Strike (arm / confirm)
        [SerializeField] private Button nemesisSitDownButton; // optional WAR_Nem_SitDown

        [Header("Shells page (WAR_Tab_Shells, tab 7)")]
        [SerializeField] private Text shellHeaderText;      // WAR_Shell_Count
        [SerializeField] private Text shellEmptyText;       // optional
        [SerializeField] private Text shellActionText;      // optional action / confirm line (+ city)
        [Tooltip("WAR_Shell_Row_1..4 roots.")]
        [SerializeField] private GameObject[] shellRows = new GameObject[0];
        [SerializeField] private Text[] shellRowTexts = new Text[0];   // WAR_Shell_Row_n_Text
        [SerializeField] private Text[] shellRowDetails = new Text[0]; // WAR_Shell_Row_n_Detail
        [SerializeField] private Button[] shellRowButtons = new Button[0]; // optional: click selects the row
        [SerializeField] private Button shellConfirmButton;  // optional WAR_Shell_Confirm
        [SerializeField] private Button shellPrevCityButton; // optional city -1
        [SerializeField] private Button shellNextCityButton; // optional city +1

        [Header("Case file page (WAR_Tab_CaseFile, tab 8)")]
        [SerializeField] private Text caseHeaderText;       // WAR_Case_Header
        [SerializeField] private Text caseNoteText;         // WAR_Case_Note (+ law tier + RICO note)
        [SerializeField] private Image caseFill;            // optional WAR_Case_Fill (anchor fill = weight / capacity)
        [SerializeField] private Text caseEndingsText;      // WAR_Case_Endings
        [SerializeField] private Text caseDetailText;       // optional WAR_Case_Detail (selected node: description + defence)
        [SerializeField] private Text caseActionText;       // optional action / confirm line
        [SerializeField] private Text caseEmptyText;        // optional
        [Tooltip("WAR_Case_Row_1..10 roots.")]
        [SerializeField] private GameObject[] caseRows = new GameObject[0];
        [SerializeField] private Text[] caseRowTexts = new Text[0];   // WAR_Case_Row_n_Text
        [SerializeField] private Text[] caseRowDetails = new Text[0]; // WAR_Case_Row_n_Detail
        [SerializeField] private Button[] caseRowButtons = new Button[0]; // optional: click selects the row
        [SerializeField] private Button caseDismissButton;  // optional WAR_Case_Dismiss

        [Header("Stories page (WAR_Tab_Stories, tab 9 / key 0)")]
        [SerializeField] private Text storyHeaderText;      // WAR_Story_Count
        [SerializeField] private Text storyEmptyText;       // optional
        [SerializeField] private Text storyActiveText;      // optional WAR_Story_Active (pending story card)
        [SerializeField] private Text storyActionText;      // optional action / confirm line
        [Tooltip("WAR_Side_Row_1..6 roots (6 per page over 12 templates).")]
        [SerializeField] private GameObject[] sideRows = new GameObject[0];
        [SerializeField] private Text[] sideRowTexts = new Text[0];   // WAR_Side_Row_n_Text
        [SerializeField] private Text[] sideRowDetails = new Text[0]; // WAR_Side_Row_n_Detail
        [SerializeField] private Button[] sideRowButtons = new Button[0]; // optional: click selects the row
        [SerializeField] private Button sidePrevButton;     // optional page back
        [SerializeField] private Button sideNextButton;     // optional page forward
        [SerializeField] private Button sideConfirmButton;  // optional WAR_Story_Confirm

        [Header("Mods page (WAR_Tab_Mods, key M; read-only)")]
        [SerializeField] private Text modHeaderText;        // WAR_Mod_Count
        [SerializeField] private Text modFolderText;        // WAR_Mod_Folder
        [SerializeField] private Text modEmptyText;         // optional
        [Tooltip("WAR_Mod_Row_1..8 roots.")]
        [SerializeField] private GameObject[] modRows = new GameObject[0];
        [SerializeField] private Text[] modRowTexts = new Text[0];   // WAR_Mod_Row_n_Text
        [SerializeField] private Text[] modRowDetails = new Text[0]; // WAR_Mod_Row_n_Detail

        // hud-spec section 21 palette
        private static readonly Color Cream = new Color(0.94510f, 0.92549f, 0.87843f, 1f); // #F1ECE0
        private static readonly Color Amber = new Color(0.94902f, 0.72157f, 0.29412f, 1f); // #F2B84B
        private static readonly Color Muted = new Color(0.74510f, 0.78431f, 0.84706f, 1f); // #BEC8D8
        private static readonly Color Red = new Color(1f, 0.60392f, 0.54902f, 1f);         // #FF9A8C
        private static readonly Color Green = new Color(0.29804f, 0.76471f, 0.54118f, 1f); // #4CC38A

        private readonly List<LieutenantState> _ltVisible = new List<LieutenantState>();
        private readonly List<CityState> _ownedCities = new List<CityState>();
        private readonly string[] _ltRowText = new string[WarRoomFormat.LtMaxRows];
        private readonly string[] _civicRowText = new string[WarRoomFormat.PillarCount];
        private readonly string[] _civicDetailText = new string[WarRoomFormat.PillarCount];
        private readonly string[] _convoyRowText = new string[WarRoomFormat.ConvoyMaxRows];
        private readonly string[] _marketRowText = new string[WarRoomFormat.MarketMaxRows];
        private readonly string[] _frontRowText = new string[WarRoomFormat.FrontMaxRows];
        private readonly string[] _frontDetailText = new string[WarRoomFormat.FrontMaxRows];
        private readonly string[] _questRowText = new string[WarRoomFormat.QuestMaxRows];
        private readonly string[] _questDetailText = new string[WarRoomFormat.QuestMaxRows];

        private int _ltFilter;
        private int _ltPage;
        private int _ltSelected;
        private int _ltAssignCityIndex;
        private bool _ltConfirmDismiss;
        private int _civicCityIndex;
        private int _civicSelected;
        private int _dispatchFrom;
        private int _dispatchTo;
        private int _dispatchProduct;
        private int _dispatchUnits = 1;
        private int _dispatchFocus;
        private WorldEvent _weighEvent;
        private int _marketCityIndex;
        private int _questFactionIndex;
        private int _questSelected;
        private readonly string[] _nemRowText = new string[SyndicateFormat.NemesisMaxRows];
        private readonly string[] _nemDetailText = new string[SyndicateFormat.NemesisMaxRows];
        private readonly string[] _shellRowText = new string[SyndicateFormat.ShellTierCount];
        private readonly string[] _shellDetailText = new string[SyndicateFormat.ShellTierCount];
        private readonly string[] _caseRowText = new string[SyndicateFormat.CaseNodeCount];
        private readonly string[] _caseDetailText = new string[SyndicateFormat.CaseNodeCount];
        private readonly string[] _sideRowText = new string[SyndicateFormat.SideRowsPerPage];
        private readonly string[] _sideDetailText = new string[SyndicateFormat.SideRowsPerPage];
        private readonly string[] _modRowText = new string[SyndicateFormat.ModMaxRows];
        private readonly string[] _modDetailText = new string[SyndicateFormat.ModMaxRows];
        private readonly List<SyndicateFormat.ModSummary> _mods = new List<SyndicateFormat.ModSummary>();
        private int _nemSelected;
        private int _nemRowCount;
        private bool _nemConfirmStrike;
        private int _shellSelected;
        private int _shellCityIndex;
        private bool _shellConfirm;
        private int _caseSelected;
        private bool _caseConfirmDismiss;
        private int _sideSelected;
        private int _sidePage;
        private bool _sideConfirm;
        private string _modsFolder = "";


        private bool _warnedMissingRefs;
        private bool _buttonsBound;
        private UnityAction[] _tabActions;
        private UnityAction[] _ltRowActions;
        private UnityAction[] _civicRowActions;
        private UnityAction _closeAction;
        private UnityAction _ltPrevAction;
        private UnityAction _ltNextAction;
        private UnityAction _civicPrevAction;
        private UnityAction _civicNextAction;
        private UnityAction _marketPrevAction;
        private UnityAction _marketNextAction;
        private UnityAction _questsPrevAction;
        private UnityAction _questsNextAction;
        private UnityAction _questsClaimAction;
        private UnityAction _dispatchConfirmAction;
        private UnityAction _dispatchFromPrevAction;
        private UnityAction _dispatchFromNextAction;
        private UnityAction _dispatchToPrevAction;
        private UnityAction _dispatchToNextAction;
        private UnityAction _dispatchProductPrevAction;
        private UnityAction _dispatchProductNextAction;
        private UnityAction _dispatchUnitsMinusAction;
        private UnityAction _dispatchUnitsPlusAction;
        private UnityAction[] _nemRowActions;
        private UnityAction[] _shellRowActions;
        private UnityAction[] _caseRowActions;
        private UnityAction[] _sideRowActions;
        private UnityAction _nemStrikeAction;
        private UnityAction _nemSitDownAction;
        private UnityAction _shellConfirmAction;
        private UnityAction _shellPrevCityAction;
        private UnityAction _shellNextCityAction;
        private UnityAction _caseDismissAction;
        private UnityAction _sidePrevAction;
        private UnityAction _sideNextAction;
        private UnityAction _sideConfirmAction;


        // ------------------------------------------------------------------ IWarRoomView / IScreen / read-only surface

        /// <summary>UIScreenStack screen id (UIScreenRules.ScreenIdFor("WarRoomUI")).</summary>
        public const string ScreenIdValue = "war_room";

        /// <summary>True while the War Room panel is showing.</summary>
        public bool IsVisible { get; private set; }

        // ---- IScreen (Meta, sort 0 — registered in OnEnable, synced in Show()/Hide()) ----

        public string ScreenId { get { return ScreenIdValue; } }
        public UILayer Layer { get { return UILayer.Meta; } }
        /// <summary>IScreen open flag: same as IsVisible (the War Room is open while its panel shows).</summary>
        public bool IsOpen { get { return IsVisible; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return true; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
        public int SortOrder { get { return 0; } }

        /// <summary>Key that toggles the War Room (the serialized toggleKey; KeyCode.None = keyboard toggle off).</summary>
        public KeyCode ToggleKey { get { return toggleKey; } }

        /// <summary>Active tab index 0..5 (0 Lieutenants ... 5 Quests).</summary>
        public int ActiveTab { get; private set; }

        /// <summary>Displayed WAR_Error line ("" when none).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Text written to the active page's header (WAR_Lt_Count / WAR_Civic_City / ...).</summary>
        public string HeaderText { get; private set; } = "";

        /// <summary>Text written to the active page's empty line ("" when hidden).</summary>
        public string EmptyText { get; private set; } = "";

        /// <summary>Text written to the lieutenants alert banner (WAR_Lt_Alert), "" when none.</summary>
        public string AlertText { get; private set; } = "";

        /// <summary>Text written to the lieutenants action line (WAR_Lt_Action), "" when none.</summary>
        public string ActionText { get; private set; } = "";

        /// <summary>Rows currently shown on the active page.</summary>
        public int VisibleRows { get; private set; }

        /// <summary>Selected row index on the active page (0-based; -1 when the page is empty).</summary>
        public int SelectedRow { get; private set; } = -1;

        /// <summary>Current lieutenants filter: 0 All, 1 Unassigned, 2 Assigned.</summary>
        public int LieutenantFilter { get { return _ltFilter; } }

        /// <summary>1-based current lieutenants page.</summary>
        public int LieutenantPage { get { return _ltPage + 1; } }

        /// <summary>City id the Assign action would hire the selected lieutenant into.</summary>
        public string AssignCityId { get; private set; } = "";

        /// <summary>City id shown on the civic / market pages ("" when none).</summary>
        public string ViewedCityId { get; private set; } = "";

        /// <summary>Quest id the Claim action would claim ("" when none).</summary>
        public string SelectedQuestId { get; private set; } = "";

        /// <summary>True while the weigh-station notice panel (WAR_Convoy_Weigh) is showing.</summary>
        public bool IsWeighPromptVisible { get { return _weighEvent != null; } }

        /// <summary>Tabs the wired strip supports: 6 with only the v1 pages, 11 once the section 23 pages are wired.</summary>
        public int TabCount
        {
            get
            {
                int count = WarRoomFormat.TabCount;
                int pagesCount = pages != null ? pages.Length : 0;
                int tabsCount = tabButtons != null ? tabButtons.Length : 0;
                int wired = pagesCount > tabsCount ? pagesCount : tabsCount;
                if (wired > count) count = wired > SyndicateFormat.TabCount ? SyndicateFormat.TabCount : wired;
                return count;
            }
        }

        /// <summary>Nemesis id the Nemesis page actions target ("" when none / not rendered).</summary>
        public string SelectedNemesisId { get; private set; } = "";

        /// <summary>Shell tier id the Shells page actions target ("" when none).</summary>
        public string SelectedShellTierId { get; private set; } = "";

        /// <summary>City id the Shells page would form the selected tier in ("" when none).</summary>
        public string ShellCityId { get; private set; } = "";

        /// <summary>Evidence id (ev_01..ev_10) the Case File dismiss action targets ("" when none).</summary>
        public string SelectedEvidenceId { get; private set; } = "";

        /// <summary>Storylet id the Stories page actions target ("" when none).</summary>
        public string SelectedSideStoryId { get; private set; } = "";

        /// <summary>WAR_Case_Endings text as last written ("" when not on the Case File page).</summary>
        public string CaseEndingsText { get; private set; } = "";

        /// <summary>Folder path shown on the Mods page ("" -> "persistentDataPath/Mods/").</summary>
        public string ModsFolder { get { return _modsFolder; } }

        /// <summary>1-based Stories page (6 rows per page over the catalog storylets).</summary>
        public int StoryPage { get { return _sidePage + 1; } }

        /// <summary>True while the Nemesis strike confirm is armed.</summary>
        public bool IsStrikeArmed { get { return _nemConfirmStrike; } }
        /// <summary>True while the Shell form confirm is armed.</summary>
        public bool IsShellFormArmed { get { return _shellConfirm; } }
        /// <summary>True while the evidence dismiss confirm is armed.</summary>
        public bool IsDismissArmed { get { return _caseConfirmDismiss; } }
        /// <summary>True while the story resolve confirm is armed.</summary>
        public bool IsStoryArmed { get { return _sideConfirm; } }

        /// <summary>Test read-out: the text of row `rowNumber` (1-based) on the active page as last rendered, or "".</summary>
        public string RowText(int rowNumber)
        {
            int i = rowNumber - 1;
            if (i < 0) return "";
            switch (ActiveTab)
            {
                case WarRoomFormat.TabLieutenants: return i < _ltRowText.Length ? _ltRowText[i] ?? "" : "";
                case WarRoomFormat.TabCivic: return i < _civicRowText.Length ? _civicRowText[i] ?? "" : "";
                case WarRoomFormat.TabConvoys: return i < _convoyRowText.Length ? _convoyRowText[i] ?? "" : "";
                case WarRoomFormat.TabMarket: return i < _marketRowText.Length ? _marketRowText[i] ?? "" : "";
                case WarRoomFormat.TabFronts: return i < _frontRowText.Length ? _frontRowText[i] ?? "" : "";
                case WarRoomFormat.TabQuests: return i < _questRowText.Length ? _questRowText[i] ?? "" : "";
                case SyndicateFormat.TabNemesis: return i < _nemRowText.Length ? _nemRowText[i] ?? "" : "";
                case SyndicateFormat.TabShells: return i < _shellRowText.Length ? _shellRowText[i] ?? "" : "";
                case SyndicateFormat.TabCaseFile: return i < _caseRowText.Length ? _caseRowText[i] ?? "" : "";
                case SyndicateFormat.TabStories: return i < _sideRowText.Length ? _sideRowText[i] ?? "" : "";
                case SyndicateFormat.TabMods: return i < _modRowText.Length ? _modRowText[i] ?? "" : "";
                default: return i < _questRowText.Length ? _questRowText[i] ?? "" : "";
            }
        }

        /// <summary>Test read-out: the detail line of row `rowNumber` (1-based) on the active page as last rendered, or "".</summary>
        public string DetailText(int rowNumber)
        {
            int i = rowNumber - 1;
            if (i < 0) return "";
            switch (ActiveTab)
            {
                case WarRoomFormat.TabCivic: return i < _civicDetailText.Length ? _civicDetailText[i] ?? "" : "";
                case WarRoomFormat.TabFronts: return i < _frontDetailText.Length ? _frontDetailText[i] ?? "" : "";
                case WarRoomFormat.TabQuests: return i < _questDetailText.Length ? _questDetailText[i] ?? "" : "";
                case SyndicateFormat.TabNemesis: return i < _nemDetailText.Length ? _nemDetailText[i] ?? "" : "";
                case SyndicateFormat.TabShells: return i < _shellDetailText.Length ? _shellDetailText[i] ?? "" : "";
                case SyndicateFormat.TabCaseFile: return i < _caseDetailText.Length ? _caseDetailText[i] ?? "" : "";
                case SyndicateFormat.TabStories: return i < _sideDetailText.Length ? _sideDetailText[i] ?? "" : "";
                case SyndicateFormat.TabMods: return i < _modDetailText.Length ? _modDetailText[i] ?? "" : "";
                default: return "";
            }
        }

        /// <summary>
        /// TRUE while any other HUD screen holds the screen: the front-end (title / character
        /// select / boot), ANY open UIScreenStack screen other than this War Room (LiveOverlay:
        /// phone, phone tabs, world map, vendor, container, recipe bench, vehicle, dialogue,
        /// minigame; Meta: report, digest, crisis, sit-down, ending, clipboard, tribute, charter,
        /// reading ...; System: pause, settings, save/load, confirm) and the direct physical checks
        /// below (minigame director, dialogue runners, report views, digest, crisis, sit-down, ending).
        /// </summary>
        public bool IsBlockedByOverlay()
        {
            if (UIScreenRules.FrontMenuActive) return true;
            if (AnyOtherScreenOpen()) return true;
            if (MinigameDirector.IsActive) return true;
            DialogueRunner[] runners = FindObjectsByType<DialogueRunner>(FindObjectsInactive.Include);
            for (int i = 0; i < runners.Length; i++)
            {
                if (runners[i] != null && runners[i].isActiveAndEnabled && runners[i].IsOpen) return true;
            }
            MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
            IWorldReportView[] reports = FilterReports(all);
            for (int i = 0; i < reports.Length; i++) if (reports[i] != null && reports[i].IsVisible) return true;
            AwayDigestUI[] digests = FindObjectsByType<AwayDigestUI>(FindObjectsInactive.Include);
            for (int i = 0; i < digests.Length; i++) if (digests[i] != null && digests[i].IsShowing) return true;
            CrisisModalUI[] crises = FindObjectsByType<CrisisModalUI>(FindObjectsInactive.Include);
            for (int i = 0; i < crises.Length; i++) if (crises[i] != null && crises[i].IsVisible) return true;
            SitDownUI[] sitDowns = FindObjectsByType<SitDownUI>(FindObjectsInactive.Include);
            for (int i = 0; i < sitDowns.Length; i++) if (sitDowns[i] != null && sitDowns[i].IsVisible) return true;
            EndingUI[] endings = FindObjectsByType<EndingUI>(FindObjectsInactive.Include);
            for (int i = 0; i < endings.Length; i++) if (endings[i] != null && endings[i].IsVisible) return true;
            return false;
        }

        /// <summary>
        /// M-4: true when any open UIScreenStack screen in a layer >= LiveOverlay is not this War
        /// Room itself (a direct IScreen on this component, or a BuiltInScreenAdapter targeting it).
        /// </summary>
        private bool AnyOtherScreenOpen()
        {
            try
            {
                IReadOnlyList<IScreen> open = UIScreenStack.OpenScreens;
                if (open == null) return false;
                for (int i = 0; i < open.Count; i++)
                {
                    IScreen screen = open[i];
                    if (screen == null) continue;
                    if (ReferenceEquals(screen, this)) continue;
                    BuiltInScreenAdapter adapter = screen as BuiltInScreenAdapter;
                    if (adapter != null && ReferenceEquals(adapter.Target, this)) continue;
                    if (screen.Layer < UILayer.LiveOverlay) continue;
                    return true;
                }
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// M-4: true while this War Room is the sole top-most owner of legacy keys — no screen
        /// closed this frame (ClosedThisFrame), it is the top of UIScreenStack (IsTop(this)), the
        /// top layer is Meta with TopScreenId "war_room", and no other screen is open on the stack.
        /// </summary>
        private bool CanHandleLegacyKeys()
        {
            try
            {
                if (UIScreenStack.ClosedThisFrame) return false;
                if (!IsVisible) return false;
                if (!UIScreenStack.IsTop(this)) return false;
                if (UIScreenStack.CurrentLayer != UILayer.Meta) return false;
                if (UIScreenStack.TopScreenId != ScreenIdValue) return false;
                IReadOnlyList<IScreen> open = UIScreenStack.OpenScreens;
                if (open == null || open.Count == 0) return false;
                for (int i = 0; i < open.Count; i++)
                {
                    IScreen screen = open[i];
                    if (screen == null) return false;
                    if (ReferenceEquals(screen, this)) continue;
                    BuiltInScreenAdapter adapter = screen as BuiltInScreenAdapter;
                    if (adapter != null && ReferenceEquals(adapter.Target, this)) continue;
                    return false;
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// M-4: true while the bare live HUD owns the keys — nothing open on UIScreenStack, not on
        /// the front-end (title / character select / boot), world input not blocked. The only state
        /// in which the R toggle may open the War Room (same gate shape as CharterBoardHotkey /
        /// ReadingHotkey: WorldInputBlocked + FrontMenuActive + CurrentLayer == WorldHud).
        /// </summary>
        private static bool CanToggleFromHud()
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

        private static IWorldReportView[] FilterReports(MonoBehaviour[] all)
        {
            List<IWorldReportView> views = new List<IWorldReportView>();
            for (int i = 0; i < all.Length; i++)
            {
                IWorldReportView v = all[i] as IWorldReportView;
                if (v != null) views.Add(v);
            }
            return views.ToArray();
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            IsVisible = false;
            SetActiveSafe(panelRoot, false);
        }

        private void OnEnable()
        {
            UIScreenStack.Register(this);
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            GameEvents.OnCashChanged -= HandleCashChanged;
            GameEvents.OnTimeChanged -= HandleTimeChanged;
            GameEvents.OnDayRolled -= HandleDayRolled;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            GameEvents.OnCashChanged += HandleCashChanged;
            GameEvents.OnTimeChanged += HandleTimeChanged;
            GameEvents.OnDayRolled += HandleDayRolled;
            BindButtons();
            ApplyStaticText();
            if (!IsVisible) SetActiveSafe(panelRoot, false);
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            BindButtons();
            ApplyStaticText();
            if (!IsVisible) SetActiveSafe(panelRoot, false);
        }

        private void OnDisable()
        {
            UIScreenStack.Unregister(this);
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            GameEvents.OnCashChanged -= HandleCashChanged;
            GameEvents.OnTimeChanged -= HandleTimeChanged;
            GameEvents.OnDayRolled -= HandleDayRolled;
            UnbindButtons();
            IsVisible = false;
            SetActiveSafe(panelRoot, false);
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            // Legacy Input Manager enabled (Active Input Handling = Old or Both). Under New-only
            // this is compiled out: use Show()/Hide()/OpenTab()/Act*() from the buttons or code.
            // Ada UI/UX audit M-4: R never opens the War Room under a System / Meta / LiveOverlay
            // screen (pause, settings, confirm, vendor, phone, map, crisis ...): opening requires
            // the bare live HUD (CanToggleFromHud) and no other blocker (IsBlockedByOverlay); closing
            // with R and every key below require the War Room to be the sole top screen
            // (CanHandleLegacyKeys: IsTop(this) && !ClosedThisFrame && no other open screen).
            if (toggleKey != KeyCode.None && Input.GetKeyDown(toggleKey))
            {
                if (IsVisible)
                {
                    if (CanHandleLegacyKeys()) Hide();
                }
                else if (CanToggleFromHud() && !IsBlockedByOverlay())
                {
                    Show();
                }
                return;
            }
            if (!IsVisible) return;
            if (!CanHandleLegacyKeys()) return;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_ltConfirmDismiss) { _ltConfirmDismiss = false; Refresh(); }
                else if (_nemConfirmStrike) { _nemConfirmStrike = false; Refresh(); }
                else if (_shellConfirm) { _shellConfirm = false; Refresh(); }
                else if (_caseConfirmDismiss) { _caseConfirmDismiss = false; Refresh(); }
                else if (_sideConfirm) { _sideConfirm = false; Refresh(); }
                else { Hide(); }
                return;
            }
            bool hasExtended = TabCount > WarRoomFormat.TabCount;
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) { OpenTab(0); return; }
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) { OpenTab(1); return; }
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) { OpenTab(2); return; }
            if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) { OpenTab(3); return; }
            if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) { OpenTab(4); return; }
            if (Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6)) { OpenTab(5); return; }
            if (hasExtended)
            {
                // Section 23 strip: 7 Nemesis, 8 Shells, 9 Case File, 0 Stories, M Mods (only when the 11 tabs are wired).
                if (Input.GetKeyDown(KeyCode.Alpha7) || Input.GetKeyDown(KeyCode.Keypad7)) { OpenTab(SyndicateFormat.TabNemesis); return; }
                if (Input.GetKeyDown(KeyCode.Alpha8) || Input.GetKeyDown(KeyCode.Keypad8)) { OpenTab(SyndicateFormat.TabShells); return; }
                if (Input.GetKeyDown(KeyCode.Alpha9) || Input.GetKeyDown(KeyCode.Keypad9)) { OpenTab(SyndicateFormat.TabCaseFile); return; }
                if (Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0)) { OpenTab(SyndicateFormat.TabStories); return; }
                if (Input.GetKeyDown(KeyCode.M)) { OpenTab(SyndicateFormat.TabMods); return; }
                if (ActiveTab >= SyndicateFormat.ExtendedTabStart)
                {
                    // [Q/E] cycles the extended tab strip (only on the new pages; Civic keeps Q/E for its city).
                    if (Input.GetKeyDown(KeyCode.Q)) { CycleTab(-1); return; }
                    if (Input.GetKeyDown(KeyCode.E)) { CycleTab(1); return; }
                }
            }

            bool up = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
            bool down = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);
            bool left = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
            bool right = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
            bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);

            switch (ActiveTab)
            {
                case WarRoomFormat.TabLieutenants:
                    if (up) SelectRow(SelectedRow - 1);
                    else if (down) SelectRow(SelectedRow + 1);
                    else if (left) CycleAssignCity(-1);
                    else if (right) CycleAssignCity(1);
                    else if (Input.GetKeyDown(KeyCode.P)) ActPaySelected();
                    else if (Input.GetKeyDown(KeyCode.X)) ActDismissSelected();
                    else if (enter) { if (_ltConfirmDismiss) ConfirmDismissSelected(); else ActAssignSelected(); }
                    else if (Input.GetKeyDown(KeyCode.Tab)) CycleFilter();
                    break;
                case WarRoomFormat.TabCivic:
                    if (up) SelectCivicRow(SelectedRow - 1);
                    else if (down) SelectCivicRow(SelectedRow + 1);
                    else if (left || Input.GetKeyDown(KeyCode.Q)) CycleCivicCity(-1);
                    else if (right || Input.GetKeyDown(KeyCode.E)) CycleCivicCity(1);
                    else if (enter || Input.GetKeyDown(KeyCode.B)) ActBribeSelected();
                    break;
                case WarRoomFormat.TabConvoys:
                    if (up || down) CycleDispatchFocus(down ? 1 : -1);
                    else if (left) ChangeDispatchField(-1);
                    else if (right) ChangeDispatchField(1);
                    else if (enter) ActDispatch();
                    break;
                case WarRoomFormat.TabMarket:
                    if (left) CycleMarketCity(-1);
                    else if (right) CycleMarketCity(1);
                    break;
                case WarRoomFormat.TabQuests:
                    if (up) SelectQuestRow(SelectedRow - 1);
                    else if (down) SelectQuestRow(SelectedRow + 1);
                    else if (left) CycleQuestFaction(-1);
                    else if (right) CycleQuestFaction(1);
                    else if (enter) ActClaimSelected();
                    break;
                case SyndicateFormat.TabNemesis:
                    // Arrows only for the row (W/S stay free for S = Sit-Down): [S] Sit-Down, [K] Strike (arm then confirm), Enter confirms/opens.
                    if (Input.GetKeyDown(KeyCode.UpArrow)) SelectNemesisRow(_nemSelected - 1);
                    else if (Input.GetKeyDown(KeyCode.DownArrow)) SelectNemesisRow(_nemSelected + 1);
                    else if (Input.GetKeyDown(KeyCode.S)) ActBeginSitDown();
                    else if (Input.GetKeyDown(KeyCode.K)) ActStrikeNemesis();
                    else if (enter) { if (_nemConfirmStrike) ActStrikeNemesis(); else ActBeginSitDown(); }
                    break;
                case SyndicateFormat.TabShells:
                    if (up) SelectShellRow(_shellSelected - 1);
                    else if (down) SelectShellRow(_shellSelected + 1);
                    else if (left) CycleShellCity(-1);
                    else if (right) CycleShellCity(1);
                    else if (enter) ActShellSelected();
                    break;
                case SyndicateFormat.TabCaseFile:
                    if (up) SelectCaseRow(_caseSelected - 1);
                    else if (down) SelectCaseRow(_caseSelected + 1);
                    else if (Input.GetKeyDown(KeyCode.D) || enter) ActDismissEvidenceSelected();
                    break;
                case SyndicateFormat.TabStories:
                    // Enter arms / confirms "take the deal" (choice 0); A = take, D = pass (choice 1); arrow keys page (Left/Right).
                    if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) SelectStoryRow(_sideSelected - 1);
                    else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) SelectStoryRow(_sideSelected + 1);
                    else if (Input.GetKeyDown(KeyCode.LeftArrow)) PageStories(-1);
                    else if (Input.GetKeyDown(KeyCode.RightArrow)) PageStories(1);
                    else if (Input.GetKeyDown(KeyCode.A)) { if (_sideConfirm) ConfirmStoryResolve(0); else ActResolveStory(0); }
                    else if (Input.GetKeyDown(KeyCode.D)) { if (_sideConfirm) ConfirmStoryResolve(1); else ActResolveStory(1); }
                    else if (enter) { if (_sideConfirm) ConfirmStoryResolve(0); else ArmStoryResolve(); }
                    break;
            }
#endif
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Shows the War Room on the current tab (default Lieutenants) and refreshes it now.</summary>
        public void Show()
        {
            IsVisible = true;
            SetActiveSafe(panelRoot, true);
            UIScreenStack.Sync(this);
            Refresh();
        }

        /// <summary>Hides the War Room (the world keeps running); disarms every pending confirm.</summary>
        public void Hide()
        {
            IsVisible = false;
            _ltConfirmDismiss = false;
            _nemConfirmStrike = false;
            _shellConfirm = false;
            _caseConfirmDismiss = false;
            _sideConfirm = false;
            SetActiveSafe(panelRoot, false);
            UIScreenStack.Sync(this);
        }

        /// <summary>Shows the War Room when hidden, hides it when shown.</summary>
        public void Toggle()
        {
            if (IsVisible) Hide();
            else Show();
        }

        /// <summary>Opens tab `tabIndex` (0..TabCount-1: 0..5 with the v1 strip, 0..10 with the section 23 pages) and refreshes; pending confirms are cleared.</summary>
        public void OpenTab(int tabIndex)
        {
            int maxTab = TabCount - 1;
            int tab = tabIndex < 0 ? 0 : (tabIndex > maxTab ? maxTab : tabIndex);
            ActiveTab = tab;
            _ltConfirmDismiss = false;
            _nemConfirmStrike = false;
            _shellConfirm = false;
            _caseConfirmDismiss = false;
            _sideConfirm = false;
            _weighEvent = null;
            Refresh();
        }

        /// <summary>Re-reads Core state and rewrites the active page, the tab strip and WAR_Error.</summary>
        public void Refresh()
        {
            ApplyStaticText();
            RenderError();

            GameManager gm = GameManager.Instance;
            if (ActiveTab == SyndicateFormat.TabMods)
            {
                // Mods page: read-only host snapshot, works with or without an active game.
                RenderMods();
                return;
            }
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null || gm.Config == null)
            {
                RenderNoGame();
                return;
            }

            switch (ActiveTab)
            {
                case WarRoomFormat.TabLieutenants: RenderLieutenants(gm); break;
                case WarRoomFormat.TabCivic: RenderCivic(gm); break;
                case WarRoomFormat.TabConvoys: RenderConvoys(gm); break;
                case WarRoomFormat.TabMarket: RenderMarket(gm); break;
                case WarRoomFormat.TabFronts: RenderFronts(gm); break;
                case SyndicateFormat.TabNemesis: RenderNemesis(gm); break;
                case SyndicateFormat.TabShells: RenderShells(gm); break;
                case SyndicateFormat.TabCaseFile: RenderCaseFile(gm); break;
                case SyndicateFormat.TabStories: RenderStories(gm); break;
                default: RenderQuests(gm); break;
            }
        }

        /// <summary>Clears WAR_Error (and LastError).</summary>
        public void ClearError()
        {
            LastError = "";
            RenderError();
        }

        // ---- lieutenants actions ----

        /// <summary>Selects a row on the lieutenants page (index into the filtered list; clamped).</summary>
        public void SelectRow(int index)
        {
            int count = _ltVisible.Count;
            _ltSelected = count <= 0 ? 0 : (index < 0 ? 0 : (index >= count ? count - 1 : index));
            _ltConfirmDismiss = false;
            Refresh();
        }

        /// <summary>Cycles the city the Assign action hires into (over the state's cities).</summary>
        public void CycleAssignCity(int delta)
        {
            GameManager gm = GameManager.Instance;
            int count = gm != null && gm.State != null && gm.State.cities != null ? gm.State.cities.Count : 0;
            if (count <= 0) return;
            _ltAssignCityIndex = Wrap(_ltAssignCityIndex + delta, count);
            Refresh();
        }

        /// <summary>"[A] Assign to &lt;city&gt;": calls GameManager.TryHireLieutenant(selected, AssignCityId).</summary>
        public bool ActAssignSelected()
        {
            GameManager gm = GameManager.Instance;
            LieutenantState lt = SelectedLieutenant();
            if (gm == null || !HasGame(gm) || lt == null) { SetError("no lieutenant selected"); return false; }
            string cityId = AssignCityId ?? "";
            CoreResult result = gm.TryHireLieutenant(lt.id, cityId);
            return ApplyResult(result);
        }

        /// <summary>"[P] Pay $N clean": calls GameManager.TryPayLieutenant(selected).</summary>
        public bool ActPaySelected()
        {
            GameManager gm = GameManager.Instance;
            LieutenantState lt = SelectedLieutenant();
            if (gm == null || !HasGame(gm) || lt == null) { SetError("no lieutenant selected"); return false; }
            CoreResult result = gm.TryPayLieutenant(lt.id);
            return ApplyResult(result);
        }

        /// <summary>"[X] dismiss": first press arms the confirm line (no Core call); returns true when armed.</summary>
        public bool ActDismissSelected()
        {
            GameManager gm = GameManager.Instance;
            LieutenantState lt = SelectedLieutenant();
            if (gm == null || !HasGame(gm) || lt == null) { SetError("no lieutenant selected"); return false; }
            if (lt.status != LieutenantStatuses.Active)
            {
                SetError("Not active: '" + lt.id + "'");
                return false;
            }
            _ltConfirmDismiss = true;
            LastError = "";
            Refresh();
            return true;
        }

        /// <summary>Confirms the armed dismiss: calls GameManager.TryDismissLieutenant(selected).</summary>
        public bool ConfirmDismissSelected()
        {
            if (!_ltConfirmDismiss) return false;
            _ltConfirmDismiss = false;
            GameManager gm = GameManager.Instance;
            LieutenantState lt = SelectedLieutenant();
            if (gm == null || !HasGame(gm) || lt == null) { SetError("no lieutenant selected"); return false; }
            CoreResult result = gm.TryDismissLieutenant(lt.id);
            return ApplyResult(result);
        }

        /// <summary>Cancels the armed dismiss.</summary>
        public void CancelDismiss()
        {
            _ltConfirmDismiss = false;
            LastError = "";
            Refresh();
        }

        /// <summary>Cycles the row filter All -> Unassigned -> Assigned and resets to page 1.</summary>
        public void CycleFilter()
        {
            _ltFilter = (_ltFilter + 1) % WarRoomFormat.LtFilterCount;
            _ltPage = 0;
            _ltSelected = 0;
            Refresh();
        }

        /// <summary>Turns the lieutenants page (delta +1 / -1, clamped to the page count).</summary>
        public void PageLieutenants(int delta)
        {
            int pageCount = WarRoomFormat.PageCount(_ltVisible.Count, WarRoomFormat.LtMaxRows);
            int next = _ltPage + delta;
            if (next < 0) next = 0;
            if (next > pageCount - 1) next = pageCount - 1;
            _ltPage = next;
            _ltSelected = _ltPage * WarRoomFormat.LtMaxRows;
            _ltConfirmDismiss = false;
            Refresh();
        }

        // ---- civic actions ----

        public void CycleCivicCity(int delta)
        {
            int count = CityCount();
            if (count <= 0) return;
            _civicCityIndex = Wrap(_civicCityIndex + delta, count);
            Refresh();
        }

        public void SelectCivicRow(int index)
        {
            _civicSelected = index < 0 ? 0 : (index >= WarRoomFormat.PillarCount ? WarRoomFormat.PillarCount - 1 : index);
            Refresh();
        }

        /// <summary>Bribes the selected pillar in ViewedCityId: GameManager.TryBribePillar(cityId, pillarId).</summary>
        public bool ActBribeSelected()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || !HasGame(gm) || string.IsNullOrEmpty(ViewedCityId)) { SetError("no city selected"); return false; }
            string pillarId = WarRoomFormat.PillarOrder[_civicSelected];
            CoreResult result = gm.TryBribePillar(ViewedCityId, pillarId);
            return ApplyResult(result);
        }

        // ---- convoy actions ----

        public void CycleDispatchFocus(int delta)
        {
            _dispatchFocus = Wrap(_dispatchFocus + delta, 4);
            Refresh();
        }

        public void ChangeDispatchField(int delta)
        {
            switch (_dispatchFocus)
            {
                case 0: DispatchCycleFrom(delta); break;
                case 1: DispatchCycleTo(delta); break;
                case 2: DispatchCycleProduct(delta); break;
                default: DispatchChangeUnits(delta); break;
            }
        }

        public void DispatchCycleFrom(int delta) { _dispatchFrom = Wrap(_dispatchFrom + delta, _ownedCities.Count); KeepDispatchDistinct(true); Refresh(); }
        public void DispatchCycleTo(int delta) { _dispatchTo = Wrap(_dispatchTo + delta, _ownedCities.Count); KeepDispatchDistinct(false); Refresh(); }

        public void DispatchCycleProduct(int delta)
        {
            GameManager gm = GameManager.Instance;
            int count = gm != null && gm.Catalog != null && gm.Catalog.products != null ? gm.Catalog.products.Count : 0;
            if (count <= 0) return;
            _dispatchProduct = Wrap(_dispatchProduct + delta, count);
            Refresh();
        }

        public void DispatchChangeUnits(int delta)
        {
            _dispatchUnits += delta;
            if (_dispatchUnits < 1) _dispatchUnits = 1;
            if (_dispatchUnits > 99) _dispatchUnits = 99;
            Refresh();
        }

        /// <summary>Dispatches the configured convoy: GameManager.TryDispatchConvoy(from, to, product, units).</summary>
        public bool ActDispatch()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || !HasGame(gm)) { SetError("no active game"); return false; }
            if (_ownedCities.Count < 2) { SetError("no route yet — own a second city first"); return false; }
            string from = _ownedCities[Wrap(_dispatchFrom, _ownedCities.Count)].cityId;
            string to = _ownedCities[Wrap(_dispatchTo, _ownedCities.Count)].cityId;
            ProductData product = _dispatchProduct >= 0 && _dispatchProduct < gm.Catalog.products.Count ? gm.Catalog.products[_dispatchProduct] : null;
            if (product == null) { SetError("no product selected"); return false; }
            CoreResult result = gm.TryDispatchConvoy(from, to, product.id, _dispatchUnits);
            return ApplyResult(result);
        }

        // ---- market ----

        public void CycleMarketCity(int delta)
        {
            int count = CityCount();
            if (count <= 0) return;
            _marketCityIndex = Wrap(_marketCityIndex + delta, count);
            Refresh();
        }

        // ---- quests ----

        public void CycleQuestFaction(int delta)
        {
            GameManager gm = GameManager.Instance;
            int count = gm != null && gm.Catalog != null && gm.Catalog.factions != null ? gm.Catalog.factions.Count : 0;
            if (count <= 0) return;
            _questFactionIndex = Wrap(_questFactionIndex + delta, count);
            _questSelected = 0;
            Refresh();
        }

        public void SelectQuestRow(int index)
        {
            _questSelected = index < 0 ? 0 : (index >= WarRoomFormat.QuestMaxRows ? WarRoomFormat.QuestMaxRows - 1 : index);
            Refresh();
        }

        /// <summary>Claims the selected quest: GameManager.TryClaimQuest(questId). On success the selection moves to the next unclaimed step.</summary>
        public bool ActClaimSelected()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || !HasGame(gm) || string.IsNullOrEmpty(SelectedQuestId)) { SetError("no quest selected"); return false; }
            CoreResult result = gm.TryClaimQuest(SelectedQuestId);
            if (!result.success) return ApplyResult(result);
            LastError = "";
            AdvanceQuestSelection(gm);
            Refresh();
            return true;
        }

        private void AdvanceQuestSelection(GameManager gm)
        {
            List<FactionData> factions = gm.Catalog.factions;
            if (factions == null || factions.Count == 0) return;
            FactionData faction = factions[Wrap(_questFactionIndex, factions.Count)];
            string factionId = faction != null ? (faction.id ?? "") : "";
            List<QuestDef> allDefs = QuestRules.Definitions(gm.Catalog);
            List<QuestDef> defs = new List<QuestDef>();
            for (int i = 0; i < allDefs.Count; i++)
            {
                if (allDefs[i] != null && allDefs[i].FactionId == factionId) defs.Add(allDefs[i]);
            }
            if (defs.Count == 0) return;
            for (int step = 1; step <= defs.Count; step++)
            {
                int index = (_questSelected + step) % defs.Count;
                QuestState q = QuestRules.Find(gm.State.player.quests, defs[index].Id);
                if (q == null || q.state != QuestStates.Claimed)
                {
                    _questSelected = index;
                    return;
                }
            }
        }

        // ------------------------------------------------------------------ wiring helpers (prefab builder / tests)

        public void WireFrame(GameObject panel, Text title, Text error, Text hint, Button[] tabs, Text[] tabTexts, GameObject[] tabPages)
        {
            panelRoot = panel;
            titleText = title;
            errorText = error;
            hintText = hint;
            tabButtons = tabs ?? new Button[0];
            tabLabels = tabTexts ?? new Text[0];
            pages = tabPages ?? new GameObject[0];
            BindButtons();
            ApplyStaticText();
            if (!IsVisible) SetActiveSafe(panelRoot, false);
        }

        public void WireLieutenants(Text header, Text alert, Text empty, Text action,
            GameObject[] rowRoots, Text[] rowNames, Text[] rowCities, Text[] rowStats, Text[] rowWages, Text[] rowStates,
            Button[] rowButtons = null, Button prev = null, Button next = null)
        {
            ltHeaderText = header;
            ltAlertText = alert;
            ltEmptyText = empty;
            ltActionText = action;
            ltRowRoots = rowRoots ?? new GameObject[0];
            ltRowNames = rowNames ?? new Text[0];
            ltRowCities = rowCities ?? new Text[0];
            ltRowStats = rowStats ?? new Text[0];
            ltRowWages = rowWages ?? new Text[0];
            ltRowStates = rowStates ?? new Text[0];
            ltRowButtons = rowButtons ?? new Button[0];
            ltPrevButton = prev;
            ltNextButton = next;
            BindButtons();
        }

        public void WireCivic(Text header, Text empty, Text action, GameObject[] rowRoots, Text[] rowNames, Text[] rowFavors,
            Image[] rowFavorFills, Text[] rowRoles, Text[] rowBenefits, Text[] rowActions, Button[] rowButtons = null,
            Button prev = null, Button next = null)
        {
            civicHeaderText = header;
            civicEmptyText = empty;
            civicActionText = action;
            civicRowRoots = rowRoots ?? new GameObject[0];
            civicRowNames = rowNames ?? new Text[0];
            civicRowFavors = rowFavors ?? new Text[0];
            civicRowFavorFills = rowFavorFills ?? new Image[0];
            civicRowRoles = rowRoles ?? new Text[0];
            civicRowBenefits = rowBenefits ?? new Text[0];
            civicRowActions = rowActions ?? new Text[0];
            civicRowButtons = rowButtons ?? new Button[0];
            civicPrevButton = prev;
            civicNextButton = next;
            BindButtons();
        }

        public void WireConvoys(Text header, Text empty, GameObject[] rowRoots, Text[] rowTexts,
            GameObject dispatchRoot, Text dispatchBlock, Text dispatchSummary, Button dispatchConfirm,
            Button fromPrev, Button fromNext, Button toPrev, Button toNext, Button productPrev, Button productNext,
            Button unitsMinus, Button unitsPlus, GameObject weighRoot, Text weighTitle, Text weighBody, Text[] weighOptions)
        {
            convoyHeaderText = header;
            convoyEmptyText = empty;
            convoyRowRoots = rowRoots ?? new GameObject[0];
            convoyRowTexts = rowTexts ?? new Text[0];
            dispatchPanel = dispatchRoot;
            dispatchText = dispatchBlock;
            dispatchSummaryText = dispatchSummary;
            dispatchConfirmButton = dispatchConfirm;
            dispatchFromPrevButton = fromPrev;
            dispatchFromNextButton = fromNext;
            dispatchToPrevButton = toPrev;
            dispatchToNextButton = toNext;
            dispatchProductPrevButton = productPrev;
            dispatchProductNextButton = productNext;
            dispatchUnitsMinusButton = unitsMinus;
            dispatchUnitsPlusButton = unitsPlus;
            weighPanel = weighRoot;
            weighTitleText = weighTitle;
            weighText = weighBody;
            weighOptionTexts = weighOptions ?? new Text[0];
            BindButtons();
        }

        public void WireMarket(Text header, Text empty, GameObject[] rowRoots, Text[] rowTexts, Button prev = null, Button next = null)
        {
            marketHeaderText = header;
            marketEmptyText = empty;
            marketRowRoots = rowRoots ?? new GameObject[0];
            marketRowTexts = rowTexts ?? new Text[0];
            marketPrevButton = prev;
            marketNextButton = next;
            BindButtons();
        }

        public void WireFronts(Text header, Text empty, GameObject[] rowRoots, Text[] rowTexts, Text[] rowDetails)
        {
            frontsHeaderText = header;
            frontsEmptyText = empty;
            frontRowRoots = rowRoots ?? new GameObject[0];
            frontRowTexts = rowTexts ?? new Text[0];
            frontRowDetails = rowDetails ?? new Text[0];
        }

        public void WireQuests(Text header, Text empty, GameObject[] rowRoots, Text[] rowTexts, Text[] rowDetails,
            Button prev = null, Button next = null, Button claim = null)
        {
            questsHeaderText = header;
            questsEmptyText = empty;
            questRowRoots = rowRoots ?? new GameObject[0];
            questRowTexts = rowTexts ?? new Text[0];
            questRowDetails = rowDetails ?? new Text[0];
            questsPrevButton = prev;
            questsNextButton = next;
            questsClaimButton = claim;
            BindButtons();
        }

        // ------------------------------------------------------------------ events

        private void HandleStateReplaced()
        {
            _ltPage = 0;
            _ltSelected = 0;
            _ltConfirmDismiss = false;
            _civicSelected = 0;
            _questSelected = 0;
            _weighEvent = null;
            _nemSelected = 0;
            _nemConfirmStrike = false;
            _shellSelected = 0;
            _shellCityIndex = 0;
            _shellConfirm = false;
            _caseSelected = 0;
            _caseConfirmDismiss = false;
            _sideSelected = 0;
            _sidePage = 0;
            _sideConfirm = false;
            if (IsVisible) Refresh();
        }

        private void HandleWorldEvent(WorldEvent evt)
        {
            if (evt != null && evt.type == WorldEventTypes.WeighStationInspection) _weighEvent = evt;
            if (IsVisible) Refresh();
        }

        private void HandleCashChanged(int cleanCash, int dirtyCash) { if (IsVisible) Refresh(); }
        private void HandleTimeChanged(long tick) { if (IsVisible) Refresh(); }
        private void HandleDayRolled(int day) { if (IsVisible) Refresh(); }

        // ------------------------------------------------------------------ rendering: page 0 lieutenants

        private void RenderLieutenants(GameManager gm)
        {
            IReadOnlyList<LieutenantState> all = gm.Lieutenants;
            int total = all != null ? all.Count : 0;
            int unassigned = 0;
            _ltVisible.Clear();
            for (int i = 0; i < total; i++)
            {
                LieutenantState lt = all[i];
                if (lt == null) continue;
                bool active = lt.status == LieutenantStatuses.Active;
                if (!active) unassigned++;
                if (_ltFilter == WarRoomFormat.LtFilterAssigned && !active) continue;
                if (_ltFilter == WarRoomFormat.LtFilterUnassigned && active) continue;
                _ltVisible.Add(lt);
            }

            int pageCount = WarRoomFormat.PageCount(_ltVisible.Count, WarRoomFormat.LtMaxRows);
            if (_ltPage > pageCount - 1) _ltPage = pageCount - 1;
            if (_ltPage < 0) _ltPage = 0;
            if (_ltSelected >= _ltVisible.Count) _ltSelected = _ltVisible.Count - 1;
            if (_ltSelected < 0) _ltSelected = 0;

            // Assign city cycle (over the state's cities)
            List<CityState> cities = gm.State.cities;
            if (cities != null && cities.Count > 0)
            {
                _ltAssignCityIndex = Wrap(_ltAssignCityIndex, cities.Count);
                AssignCityId = cities[_ltAssignCityIndex].cityId;
            }
            else
            {
                AssignCityId = "";
            }

            HeaderText = WarRoomFormat.LieutenantHeader(total, unassigned, _ltPage + 1, pageCount);
            SetText(ltHeaderText, HeaderText);
            if (ltPrevButton != null) ltPrevButton.interactable = _ltPage > 0;
            if (ltNextButton != null) ltNextButton.interactable = _ltPage < pageCount - 1;

            // Alert banner: first mutinous active lieutenant
            AlertText = "";
            for (int i = 0; i < _ltVisible.Count; i++)
            {
                LieutenantState lt = _ltVisible[i];
                if (lt.status != LieutenantStatuses.Active) continue;
                string line = WarRoomFormat.BetrayalRiskLine(DisplayNameOf(lt), true, lt.loyalty);
                if (line.Length > 0) { AlertText = line; break; }
            }
            SetText(ltAlertText, AlertText);
            if (ltAlertText != null)
            {
                ltAlertText.color = Red;
                SetActiveSafe(ltAlertText.gameObject, AlertText.Length > 0);
            }

            // Empty state
            EmptyText = "";
            if (total == 0) EmptyText = WarRoomFormat.LtEmptyLine;
            else if (_ltVisible.Count == 0) EmptyText = WarRoomFormat.FilterEmptyLine(_ltFilter);
            SetText(ltEmptyText, EmptyText);
            if (ltEmptyText != null) SetActiveSafe(ltEmptyText.gameObject, EmptyText.Length > 0);

            int shown = 0;
            for (int row = 0; row < WarRoomFormat.LtMaxRows; row++)
            {
                int index = _ltPage * WarRoomFormat.LtMaxRows + row;
                GameObject root = Get(ltRowRoots, row);
                if (index >= _ltVisible.Count)
                {
                    _ltRowText[row] = "";
                    if (root != null) SetActiveSafe(root, false);
                    continue;
                }

                LieutenantState lt = _ltVisible[index];
                string name = DisplayNameOf(lt);
                string cityId = lt.cityId ?? "";
                string cityName = cityId.Length > 0 ? CityNameOf(gm.Catalog, cityId) : "";
                string nameLine = WarRoomFormat.LieutenantNameLine(name, lt.archetypeId);
                string cityLine = WarRoomFormat.LieutenantCityLine(cityName, "");
                string statsLine = WarRoomFormat.LieutenantStatsLine(lt.morale, lt.loyalty, lt.grudge);
                string wageLine = WarRoomFormat.LieutenantWageLine(lt.wagePerDay);
                string stateWord = WarRoomFormat.LieutenantStatusWord(lt.status, lt.loyalty);
                WarTone tone = WarRoomFormat.LieutenantStatusTone(lt.status, lt.loyalty);
                bool selected = index == _ltSelected;
                string mark = selected ? "> " : "";

                SetText(Get(ltRowNames, row), mark + nameLine);
                SetText(Get(ltRowCities, row), cityLine);
                SetText(Get(ltRowStats, row), statsLine);
                SetText(Get(ltRowWages, row), wageLine);
                Text stateText = Get(ltRowStates, row);
                SetText(stateText, stateWord);
                if (stateText != null) stateText.color = ColourOf(tone);
                if (root != null) SetActiveSafe(root, true);

                _ltRowText[row] = mark + nameLine + " | " + cityLine + " | " + statsLine + " | " + wageLine + " | " + stateWord;
                shown++;
            }
            VisibleRows = shown;
            SelectedRow = _ltVisible.Count > 0 ? _ltSelected : -1;

            LieutenantState sel = SelectedLieutenant();
            string action = "";
            if (sel != null)
            {
                action = WarRoomFormat.LieutenantActionLine(sel.status, sel.wagePerDay, AssignCityName(gm), _ltConfirmDismiss, DisplayNameOf(sel));
            }
            ActionText = action.Length > 0 ? action + " · " + WarRoomFormat.FilterLine(_ltFilter) : WarRoomFormat.FilterLine(_ltFilter);
            SetText(ltActionText, ActionText);
            if (ltActionText != null) ltActionText.color = _ltConfirmDismiss ? Amber : Cream;
        }

        private LieutenantState SelectedLieutenant()
        {
            if (_ltSelected < 0 || _ltSelected >= _ltVisible.Count) return null;
            return _ltVisible[_ltSelected];
        }

        private string AssignCityName(GameManager gm)
        {
            return string.IsNullOrEmpty(AssignCityId) ? "" : CityNameOf(gm.Catalog, AssignCityId);
        }

        // ------------------------------------------------------------------ rendering: page 1 civic

        private void RenderCivic(GameManager gm)
        {
            List<CityState> cities = gm.State.cities;
            int cityCount = cities != null ? cities.Count : 0;
            if (cityCount == 0)
            {
                ViewedCityId = "";
                HeaderText = "";
                SetText(civicHeaderText, "");
                HideRows(civicRowRoots, _civicRowText, _civicDetailText);
                VisibleRows = 0;
                SelectedRow = -1;
                return;
            }
            _civicCityIndex = Wrap(_civicCityIndex, cityCount);
            CityState city = cities[_civicCityIndex];
            ViewedCityId = city != null ? city.cityId : "";
            CityData cityDef = gm.Catalog.FindCity(ViewedCityId);
            string cityName = cityDef != null && !string.IsNullOrEmpty(cityDef.displayName) ? cityDef.displayName : ViewedCityId;

            if (cityDef != null && gm.State.player.level < cityDef.unlockLevel)
            {
                HeaderText = WarRoomFormat.RequiresLevelLine(cityDef.unlockLevel);
                SetText(civicHeaderText, HeaderText);
                HideRows(civicRowRoots, _civicRowText, _civicDetailText);
                EmptyText = "";
                SetText(civicEmptyText, "");
                if (civicEmptyText != null) SetActiveSafe(civicEmptyText.gameObject, false);
                VisibleRows = 0;
                SelectedRow = -1;
                return;
            }

            HeaderText = WarRoomFormat.PillarHeader(cityName);
            SetText(civicHeaderText, HeaderText);

            long tick = gm.State.tickIndex;
            int cost = gm.Config.pillarBribeCost;
            int anyFavor = 0;
            int shown = 0;
            for (int i = 0; i < WarRoomFormat.PillarCount; i++)
            {
                string pillarId = WarRoomFormat.PillarOrder[i];
                PillarState pillar = gm.GetPillar(ViewedCityId, pillarId);
                int favor = pillar != null ? pillar.favor : 0;
                if (favor > 0) anyFavor++;
                bool selected = i == _civicSelected;
                string mark = selected ? "> " : "";
                bool pocket = favor >= WarRoomFormat.PillarPocketMin;
                string nameLine = WarRoomFormat.PillarRowLine(pillarId, favor);
                string favorLine = WarRoomFormat.PillarFavorLine(favor);
                string role = WarRoomFormat.PillarRoleLine(pillarId);
                string benefit = pocket ? WarRoomFormat.PillarBenefitLine(pillarId) : "";
                string blocker = pocket ? "" : CivicRules.BribeBlocker(pillar, gm.Config, tick);
                string action = pocket
                    ? WarRoomFormat.PillarPocketLine(pillarId)
                    : (blocker.Length > 0 ? WarRoomFormat.ErrorLine(blocker) : WarRoomFormat.PillarActionLine(cost));

                Text nameText = Get(civicRowNames, i);
                SetText(nameText, mark + nameLine);
                if (nameText != null) nameText.color = ColourOf(WarRoomFormat.PillarStateTone(favor));
                SetText(Get(civicRowFavors, i), favorLine);
                Image fill = Get(civicRowFavorFills, i);
                if (fill != null)
                {
                    fill.color = ColourOf(WarRoomFormat.PillarStateTone(favor));
                    SetFill(fill, WarRoomFormat.PillarFavorFraction(favor));
                }
                SetText(Get(civicRowRoles, i), role);
                Text benefitText = Get(civicRowBenefits, i);
                SetText(benefitText, benefit);
                if (benefitText != null) SetActiveSafe(benefitText.gameObject, benefit.Length > 0);
                Text actionText = Get(civicRowActions, i);
                SetText(actionText, action);
                if (actionText != null) actionText.color = pocket ? Green : (blocker.Length > 0 ? Muted : Amber);
                Button rowButton = Get(civicRowButtons, i);
                if (rowButton != null) rowButton.interactable = !pocket && blocker.Length == 0;
                GameObject root = Get(civicRowRoots, i);
                if (root != null) SetActiveSafe(root, true);

                _civicRowText[i] = mark + nameLine + " | " + favorLine + " | " + action;
                _civicDetailText[i] = role + (benefit.Length > 0 ? " " + benefit : "");
                shown++;
            }
            VisibleRows = shown;
            SelectedRow = _civicSelected;

            EmptyText = anyFavor == 0 ? WarRoomFormat.PillarEmptyLine(cityName) : "";
            SetText(civicEmptyText, EmptyText);
            if (civicEmptyText != null) SetActiveSafe(civicEmptyText.gameObject, EmptyText.Length > 0);
            ActionText = WarRoomFormat.PillarBribeLine(cost, gm.Config.pillarBribeFavorGain);
            SetText(civicActionText, ActionText);
            if (civicRowRoots == null || civicRowRoots.Length == 0) VisibleRows = 0;
        }

        // ------------------------------------------------------------------ rendering: page 2 convoys

        private void RenderConvoys(GameManager gm)
        {
            IReadOnlyList<ConvoyState> convoys = gm.Convoys;
            int total = convoys != null ? convoys.Count : 0;
            int onRoad = 0;
            for (int i = 0; i < total; i++)
            {
                if (convoys[i] != null && convoys[i].status == ConvoyStatuses.EnRoute) onRoad++;
            }
            HeaderText = WarRoomFormat.ConvoySummary(onRoad, 0);
            SetText(convoyHeaderText, HeaderText);

            int start = total > WarRoomFormat.ConvoyMaxRows ? total - WarRoomFormat.ConvoyMaxRows : 0;
            int shown = 0;
            for (int row = 0; row < WarRoomFormat.ConvoyMaxRows; row++)
            {
                int index = start + row;
                GameObject root = Get(convoyRowRoots, row);
                if (index >= total)
                {
                    _convoyRowText[row] = "";
                    if (root != null) SetActiveSafe(root, false);
                    continue;
                }
                ConvoyState c = convoys[index];
                if (c == null)
                {
                    _convoyRowText[row] = "";
                    if (root != null) SetActiveSafe(root, false);
                    continue;
                }
                float risk = ConvoyRules.RouteRisk(gm.Catalog, gm.Config, c.fromCityId, c.toCityId);
                int eta = c.status == ConvoyStatuses.EnRoute ? (int)Math.Max(0L, c.arriveTick - gm.State.tickIndex) : 0;
                string line = WarRoomFormat.ConvoyRowLine(CityNameOf(gm.Catalog, c.fromCityId), CityNameOf(gm.Catalog, c.toCityId),
                    ProductNameOf(gm.Catalog, c.productId), c.units, eta, risk, c.status);
                Text text = Get(convoyRowTexts, row);
                SetText(text, line);
                if (text != null) text.color = c.status == ConvoyStatuses.Intercepted ? Red : (c.status == ConvoyStatuses.Arrived ? Green : Cream);
                if (root != null) SetActiveSafe(root, true);
                _convoyRowText[row] = line;
                shown++;
            }
            VisibleRows = shown;

            EmptyText = total == 0 ? WarRoomFormat.ConvoyEmptyLine : "";
            SetText(convoyEmptyText, EmptyText);
            if (convoyEmptyText != null) SetActiveSafe(convoyEmptyText.gameObject, EmptyText.Length > 0);

            // Dispatch sub-panel
            _ownedCities.Clear();
            List<CityState> cities = gm.State.cities;
            if (cities != null)
            {
                for (int i = 0; i < cities.Count; i++)
                {
                    CityState city = cities[i];
                    if (city == null || city.businesses == null) continue;
                    for (int b = 0; b < city.businesses.Count; b++)
                    {
                        if (city.businesses[b] != null && city.businesses[b].owner == OwnerIds.Player)
                        {
                            _ownedCities.Add(city);
                            break;
                        }
                    }
                }
            }
            int productCount = gm.Catalog.products != null ? gm.Catalog.products.Count : 0;
            bool canDispatch = _ownedCities.Count >= 2 && productCount > 0;
            if (dispatchPanel != null) SetActiveSafe(dispatchPanel, canDispatch);
            if (canDispatch)
            {
                _dispatchFrom = Wrap(_dispatchFrom, _ownedCities.Count);
                _dispatchTo = Wrap(_dispatchTo, _ownedCities.Count);
                KeepDispatchDistinct(true);
                _dispatchProduct = _dispatchProduct >= productCount ? 0 : (_dispatchProduct < 0 ? 0 : _dispatchProduct);
                if (_dispatchUnits < 1) _dispatchUnits = 1;

                CityState from = _ownedCities[_dispatchFrom];
                CityState to = _ownedCities[_dispatchTo];
                ProductData product = gm.Catalog.products[_dispatchProduct];
                int eta = ConvoyRules.TravelTicks(gm.Catalog, gm.Config, from.cityId, to.cityId);
                float risk = ConvoyRules.RouteRisk(gm.Catalog, gm.Config, from.cityId, to.cityId);
                string summary = eta <= 0
                    ? WarRoomFormat.ConvoyNoRouteLine
                    : WarRoomFormat.DispatchSummaryLine(CityNameOf(gm.Catalog, from.cityId), CityNameOf(gm.Catalog, to.cityId), ProductNameOf(gm.Catalog, product.id), _dispatchUnits, eta, risk);
                string block = WarRoomFormat.DispatchFromLine(CityNameOf(gm.Catalog, from.cityId)) + "\n"
                    + WarRoomFormat.DispatchToLine(CityNameOf(gm.Catalog, to.cityId)) + "\n"
                    + WarRoomFormat.DispatchProductLine(ProductNameOf(gm.Catalog, product.id)) + "\n"
                    + WarRoomFormat.DispatchUnitsLine(_dispatchUnits) + "\n"
                    + summary;
                SetText(dispatchText, block);
                SetText(dispatchSummaryText, summary);
                if (dispatchConfirmButton != null) dispatchConfirmButton.interactable = eta > 0;
                ActionText = summary;
            }
            else
            {
                SetText(dispatchText, WarRoomFormat.ConvoyNoRouteLine);
                SetText(dispatchSummaryText, WarRoomFormat.ConvoyNoRouteLine);
                ActionText = WarRoomFormat.ConvoyNoRouteLine;
            }

            // Weigh-station notice (informational: Core resolves inspections automatically at arrival)
            bool weigh = _weighEvent != null;
            if (weighPanel != null) SetActiveSafe(weighPanel, weigh);
            if (weigh)
            {
                ConvoyState wc = FindConvoy(convoys, _weighEvent.targetId);
                string title = wc != null
                    ? WarRoomFormat.WeighTitle(ProductNameOf(gm.Catalog, wc.productId), wc.units)
                    : "Weigh station — " + (_weighEvent.summary ?? "").Trim();
                SetText(weighTitleText, title);
                SetText(weighText, WarRoomFormat.WeighText + "\n" + WarRoomFormat.WeighAutoNote);
                int fine = gm.Config.weighStationFine;
                for (int i = 0; i < weighOptionTexts.Length; i++)
                {
                    SetText(weighOptionTexts[i], WarRoomFormat.WeighOptionLine(i, fine));
                    if (weighOptionTexts[i] != null) weighOptionTexts[i].color = Muted;
                }
            }
        }

        private static ConvoyState FindConvoy(IReadOnlyList<ConvoyState> convoys, string convoyId)
        {
            if (convoys == null || string.IsNullOrEmpty(convoyId)) return null;
            for (int i = 0; i < convoys.Count; i++)
            {
                if (convoys[i] != null && convoys[i].id == convoyId) return convoys[i];
            }
            return null;
        }

        private void KeepDispatchDistinct(bool fromChanged)
        {
            int count = _ownedCities.Count;
            if (count < 2) return;
            if (_dispatchFrom == _dispatchTo)
            {
                if (fromChanged) _dispatchTo = (_dispatchFrom + 1) % count;
                else _dispatchFrom = (_dispatchTo + 1) % count;
            }
        }

        // ------------------------------------------------------------------ rendering: page 3 market

        private void RenderMarket(GameManager gm)
        {
            List<CityState> cities = gm.State.cities;
            int cityCount = cities != null ? cities.Count : 0;
            if (cityCount == 0)
            {
                ViewedCityId = "";
                HeaderText = "";
                SetText(marketHeaderText, "");
                HideRows(marketRowRoots, _marketRowText, null);
                VisibleRows = 0;
                return;
            }
            _marketCityIndex = Wrap(_marketCityIndex, cityCount);
            CityState city = cities[_marketCityIndex];
            ViewedCityId = city != null ? city.cityId : "";
            string cityName = CityNameOf(gm.Catalog, ViewedCityId);
            HeaderText = WarRoomFormat.MarketHeader(cityName);
            SetText(marketHeaderText, HeaderText);

            int productCount = gm.Catalog.products != null ? gm.Catalog.products.Count : 0;
            int shown = 0;
            for (int row = 0; row < WarRoomFormat.MarketMaxRows; row++)
            {
                GameObject root = Get(marketRowRoots, row);
                if (row >= productCount)
                {
                    _marketRowText[row] = "";
                    if (root != null) SetActiveSafe(root, false);
                    continue;
                }
                ProductData product = gm.Catalog.products[row];
                if (product == null)
                {
                    _marketRowText[row] = "";
                    if (root != null) SetActiveSafe(root, false);
                    continue;
                }
                float modifier = gm.MarketModifier(ViewedCityId, product.id);
                string line = WarRoomFormat.MarketRowLine(ProductNameOf(gm.Catalog, product.id), modifier);
                Text text = Get(marketRowTexts, row);
                SetText(text, line);
                if (text != null) text.color = ColourOf(WarRoomFormat.MarketTone(modifier));
                if (root != null) SetActiveSafe(root, true);
                _marketRowText[row] = line;
                shown++;
            }
            VisibleRows = shown;

            EmptyText = productCount == 0 ? WarRoomFormat.MarketEmptyLine : "";
            SetText(marketEmptyText, EmptyText);
            if (marketEmptyText != null) SetActiveSafe(marketEmptyText.gameObject, EmptyText.Length > 0);
        }

        // ------------------------------------------------------------------ rendering: page 4 fronts

        private void RenderFronts(GameManager gm)
        {
            int shown = 0;
            int activeCount = 0;
            int total = WarRoomFormat.PerkOrder.Length;
            for (int row = 0; row < WarRoomFormat.FrontMaxRows; row++)
            {
                GameObject root = Get(frontRowRoots, row);
                if (row >= total)
                {
                    _frontRowText[row] = "";
                    _frontDetailText[row] = "";
                    if (root != null) SetActiveSafe(root, false);
                    continue;
                }
                string perkId = WarRoomFormat.PerkOrder[row];
                BusinessData business = FindBusinessByPerk(gm.Catalog, perkId);
                bool active = false;
                float value;
                if (FrontPerkRules.HasPerkAnywhere(gm.State, perkId, gm.Catalog, out value)) active = true;
                if (active) activeCount++;
                string businessName = business != null && !string.IsNullOrEmpty(business.displayName) ? business.displayName : WarRoomFormat.PerkName(perkId);
                string headline = WarRoomFormat.FrontRowLine(businessName, perkId, active);
                string detail = WarRoomFormat.FrontDetailLine(perkId, active, businessName);
                Text text = Get(frontRowTexts, row);
                SetText(text, headline);
                if (text != null) text.color = ColourOf(WarRoomFormat.FrontStateTone(active));
                Text detailText = Get(frontRowDetails, row);
                SetText(detailText, detail);
                if (detailText != null) detailText.color = active ? Cream : Muted;
                if (root != null) SetActiveSafe(root, true);
                _frontRowText[row] = headline;
                _frontDetailText[row] = detail;
                shown++;
            }
            VisibleRows = shown;
            HeaderText = WarRoomFormat.FrontHeader(activeCount, total);
            SetText(frontsHeaderText, HeaderText);

            string empty = shown == 0 ? WarRoomFormat.FrontsEmptyLine : (activeCount == total && total > 0 ? WarRoomFormat.FrontsAllActiveLine : "");
            EmptyText = empty;
            SetText(frontsEmptyText, empty);
            if (frontsEmptyText != null) SetActiveSafe(frontsEmptyText.gameObject, empty.Length > 0);
        }

        private static BusinessData FindBusinessByPerk(WorldCatalog catalog, string perkId)
        {
            if (catalog == null || catalog.businesses == null || string.IsNullOrEmpty(perkId)) return null;
            for (int i = 0; i < catalog.businesses.Count; i++)
            {
                BusinessData b = catalog.businesses[i];
                if (b != null && b.perkId == perkId) return b;
            }
            return null;
        }

        // ------------------------------------------------------------------ rendering: page 5 quests

        private void RenderQuests(GameManager gm)
        {
            List<FactionData> factions = gm.Catalog.factions;
            int factionCount = factions != null ? factions.Count : 0;
            if (factionCount == 0)
            {
                SelectedQuestId = "";
                HeaderText = "";
                SetText(questsHeaderText, "");
                HideRows(questRowRoots, _questRowText, _questDetailText);
                VisibleRows = 0;
                EmptyText = WarRoomFormat.QuestsEmptyLine;
                SetText(questsEmptyText, EmptyText);
                if (questsEmptyText != null) SetActiveSafe(questsEmptyText.gameObject, true);
                return;
            }
            _questFactionIndex = Wrap(_questFactionIndex, factionCount);
            FactionData faction = factions[_questFactionIndex];
            string factionId = faction != null ? (faction.id ?? "") : "";
            string factionName = faction != null && !string.IsNullOrEmpty(faction.displayName) ? faction.displayName : WarRoomFormat.FactionName(factionId);

            List<QuestDef> allDefs = QuestRules.Definitions(gm.Catalog);
            List<QuestDef> defs = new List<QuestDef>();
            for (int i = 0; i < allDefs.Count; i++)
            {
                if (allDefs[i] != null && allDefs[i].FactionId == factionId) defs.Add(allDefs[i]);
            }
            int total = defs.Count;
            int done = 0;
            for (int i = 0; i < total; i++)
            {
                QuestState q = QuestRules.Find(gm.State.player.quests, defs[i].Id);
                if (q != null && (q.state == QuestStates.Completed || q.state == QuestStates.Claimed)) done++;
            }
            HeaderText = WarRoomFormat.QuestFactionHeader(factionName, done, total);
            SetText(questsHeaderText, HeaderText);

            if (_questSelected >= total) _questSelected = total > 0 ? total - 1 : 0;
            if (_questSelected < 0) _questSelected = 0;
            int shown = 0;
            SelectedQuestId = "";
            for (int row = 0; row < WarRoomFormat.QuestMaxRows; row++)
            {
                GameObject root = Get(questRowRoots, row);
                if (row >= total)
                {
                    _questRowText[row] = "";
                    _questDetailText[row] = "";
                    if (root != null) SetActiveSafe(root, false);
                    continue;
                }
                QuestDef def = defs[row];
                QuestState q = QuestRules.Find(gm.State.player.quests, def.Id);
                string state = q != null ? (q.state ?? QuestStates.Locked) : QuestStates.Locked;
                int progress = QuestRules.Progress(gm.State, def);
                bool selected = row == _questSelected;
                string mark = selected ? "> " : "";
                string headline = WarRoomFormat.QuestRowLine(state, def.Title);
                string detail = WarRoomFormat.QuestDetailLine(state, def.Detail, progress, q != null ? q.target : def.Target,
                    def.RewardCleanCash, def.RewardDirtyCash, def.RewardRespect, def.RewardHeatRelief, def.RewardAuditRelief);
                Text text = Get(questRowTexts, row);
                SetText(text, mark + headline);
                if (text != null) text.color = ColourOf(WarRoomFormat.QuestStateTone(state));
                Text detailText = Get(questRowDetails, row);
                SetText(detailText, detail);
                if (root != null) SetActiveSafe(root, true);
                _questRowText[row] = mark + headline;
                _questDetailText[row] = detail;
                if (selected && state != QuestStates.Claimed) SelectedQuestId = def.Id;
                shown++;
            }
            VisibleRows = shown;
            SelectedRow = total > 0 ? _questSelected : -1;
            if (questsClaimButton != null) questsClaimButton.interactable = !string.IsNullOrEmpty(SelectedQuestId);

            bool complete = total > 0 && done >= total;
            EmptyText = total == 0 ? WarRoomFormat.QuestsEmptyLine : (complete ? WarRoomFormat.QuestlineCompleteLine(factionName) : "");
            SetText(questsEmptyText, EmptyText);
            if (questsEmptyText != null) SetActiveSafe(questsEmptyText.gameObject, EmptyText.Length > 0);
            ActionText = string.IsNullOrEmpty(SelectedQuestId) ? "" : WarRoomFormat.QuestClaimActionLine;
        }

        // ------------------------------------------------------------------ small helpers

        private void RenderNoGame()
        {
            HeaderText = "";
            EmptyText = "";
            AlertText = "";
            ActionText = "";
            VisibleRows = 0;
            SelectedRow = -1;
            ViewedCityId = "";
            AssignCityId = "";
            SelectedQuestId = "";
            SetText(ltHeaderText, "");
            SetText(ltAlertText, "");
            SetText(ltEmptyText, "");
            SetText(ltActionText, "");
            SetText(civicHeaderText, "");
            SetText(civicEmptyText, "");
            SetText(civicActionText, "");
            SetText(convoyHeaderText, "");
            SetText(convoyEmptyText, "");
            SetText(marketHeaderText, "");
            SetText(marketEmptyText, "");
            SetText(frontsHeaderText, "");
            SetText(frontsEmptyText, "");
            SetText(questsHeaderText, "");
            SetText(questsEmptyText, "");
            HideRows(ltRowRoots, _ltRowText, null);
            HideRows(civicRowRoots, _civicRowText, _civicDetailText);
            HideRows(convoyRowRoots, _convoyRowText, null);
            HideRows(marketRowRoots, _marketRowText, null);
            HideRows(frontRowRoots, _frontRowText, _frontDetailText);
            HideRows(questRowRoots, _questRowText, _questDetailText);
            if (dispatchPanel != null) SetActiveSafe(dispatchPanel, false);
            if (weighPanel != null) SetActiveSafe(weighPanel, false);
            SelectedNemesisId = "";
            SelectedShellTierId = "";
            ShellCityId = "";
            SelectedEvidenceId = "";
            SelectedSideStoryId = "";
            CaseEndingsText = "";
            SetText(nemesisHeaderText, "");
            SetText(nemesisEmptyText, "");
            SetText(nemesisDossierText, "");
            SetText(nemesisActionText, "");
            SetText(shellHeaderText, "");
            SetText(shellEmptyText, "");
            SetText(shellActionText, "");
            SetText(caseHeaderText, "");
            SetText(caseNoteText, "");
            SetText(caseEndingsText, "");
            SetText(caseDetailText, "");
            SetText(caseActionText, "");
            SetText(caseEmptyText, "");
            SetText(storyHeaderText, "");
            SetText(storyEmptyText, "");
            SetText(storyActiveText, "");
            SetText(storyActionText, "");
            SetText(modHeaderText, "");
            SetText(modFolderText, "");
            SetText(modEmptyText, "");
            HideRows(nemesisRows, _nemRowText, _nemDetailText);
            HideRows(shellRows, _shellRowText, _shellDetailText);
            HideRows(caseRows, _caseRowText, _caseDetailText);
            HideRows(sideRows, _sideRowText, _sideDetailText);
            HideRows(modRows, _modRowText, _modDetailText);
        }

        private void HideRows(GameObject[] roots, string[] rowTexts, string[] detailTexts)
        {
            if (roots != null)
            {
                for (int i = 0; i < roots.Length; i++) if (roots[i] != null) SetActiveSafe(roots[i], false);
            }
            if (rowTexts != null) for (int i = 0; i < rowTexts.Length; i++) rowTexts[i] = "";
            if (detailTexts != null) for (int i = 0; i < detailTexts.Length; i++) detailTexts[i] = "";
            VisibleRows = 0;
            SelectedRow = -1;
        }

        private void ApplyStaticText()
        {
            SetText(titleText, WarRoomFormat.Title);
            int total = TabCount;
            SetText(hintText, total > WarRoomFormat.TabCount ? SyndicateFormat.ExtendedHint : WarRoomFormat.Hint);
            for (int i = 0; i < total; i++)
            {
                Text label = Get(tabLabels, i);
                bool active = i == ActiveTab;
                string text = i < WarRoomFormat.TabCount ? WarRoomFormat.TabLabel(i, active) : SyndicateFormat.TabLabel(i, active);
                SetText(label, text);
                if (label != null) label.color = active ? Amber : Cream;
                Button button = Get(tabButtons, i);
                if (button != null) button.interactable = !active;
                GameObject page = Get(pages, i);
                if (page != null) SetActiveSafe(page, IsVisible && active);
            }
        }

        private void RenderError()
        {
            SetText(errorText, LastError);
            if (errorText != null)
            {
                errorText.color = Red;
                SetActiveSafe(errorText.gameObject, LastError.Length > 0);
            }
        }

        private bool ApplyResult(CoreResult result)
        {
            if (!result.success)
            {
                SetError(string.IsNullOrEmpty(result.error) ? "That did not work" : result.error);
                return false;
            }
            LastError = "";
            Refresh();
            return true;
        }

        private void SetError(string coreError)
        {
            LastError = WarRoomFormat.ErrorLine(coreError);
            RenderError();
        }

        private static string DisplayNameOf(LieutenantState lt)
        {
            if (lt == null) return "";
            if (!string.IsNullOrEmpty(lt.name)) return lt.name;
            return lt.id ?? "";
        }

        private static string CityNameOf(WorldCatalog catalog, string cityId)
        {
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }

        private static string ProductNameOf(WorldCatalog catalog, string productId)
        {
            ProductData p = catalog != null ? catalog.FindProduct(productId) : null;
            return p != null && !string.IsNullOrEmpty(p.displayName) ? p.displayName : (productId ?? "");
        }

        private int CityCount()
        {
            GameManager gm = GameManager.Instance;
            return gm != null && gm.State != null && gm.State.cities != null ? gm.State.cities.Count : 0;
        }

        private static bool HasGame(GameManager gm)
        {
            return gm != null && gm.State != null && gm.State.player != null && gm.Catalog != null && gm.Config != null;
        }

        private static int Wrap(int value, int count)
        {
            if (count <= 0) return 0;
            int m = value % count;
            return m < 0 ? m + count : m;
        }

        private static T Get<T>(T[] array, int index) where T : class
        {
            if (array == null || index < 0 || index >= array.Length) return null;
            return array[index];
        }

        private static Color ColourOf(WarTone tone)
        {
            switch (tone)
            {
                case WarTone.Amber: return Amber;
                case WarTone.Muted: return Muted;
                case WarTone.Red: return Red;
                case WarTone.Green: return Green;
                default: return Cream;
            }
        }

        private static void SetFill(Image fill, float fraction)
        {
            RectTransform rt = fill != null ? fill.rectTransform : null;
            if (rt == null) return;
            float f = float.IsNaN(fraction) ? 0f : (fraction < 0f ? 0f : (fraction > 1f ? 1f : fraction));
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(f, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        // ------------------------------------------------------------------ buttons

        private void BindButtons()
        {
            // Idempotent (RemoveListener before AddListener): called from OnEnable, Start and every
            // Wire* method, so references assigned after OnEnable (runtime wiring / editor builder)
            // still get their listeners.
            _buttonsBound = true;

            if (_closeAction == null) _closeAction = OnCloseClicked;
            if (closeButton != null) { closeButton.onClick.RemoveListener(_closeAction); closeButton.onClick.AddListener(_closeAction); }

            if (tabButtons != null)
            {
                if (_tabActions == null || _tabActions.Length < tabButtons.Length) _tabActions = new UnityAction[tabButtons.Length];
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    Button b = tabButtons[i];
                    if (b == null) continue;
                    if (_tabActions[i] == null) { int tab = i; _tabActions[i] = () => OpenTab(tab); }
                    b.onClick.RemoveListener(_tabActions[i]);
                    b.onClick.AddListener(_tabActions[i]);
                }
            }
            if (ltRowButtons != null && ltRowButtons.Length > 0)
            {
                if (_ltRowActions == null || _ltRowActions.Length < ltRowButtons.Length) _ltRowActions = new UnityAction[ltRowButtons.Length];
                for (int i = 0; i < ltRowButtons.Length; i++)
                {
                    Button b = ltRowButtons[i];
                    if (b == null) continue;
                    if (_ltRowActions[i] == null) { int row = i; _ltRowActions[i] = () => OnLieutenantRowClicked(row); }
                    b.onClick.RemoveListener(_ltRowActions[i]);
                    b.onClick.AddListener(_ltRowActions[i]);
                }
            }
            if (civicRowButtons != null && civicRowButtons.Length > 0)
            {
                if (_civicRowActions == null || _civicRowActions.Length < civicRowButtons.Length) _civicRowActions = new UnityAction[civicRowButtons.Length];
                for (int i = 0; i < civicRowButtons.Length; i++)
                {
                    Button b = civicRowButtons[i];
                    if (b == null) continue;
                    if (_civicRowActions[i] == null) { int row = i; _civicRowActions[i] = () => OnCivicRowClicked(row); }
                    b.onClick.RemoveListener(_civicRowActions[i]);
                    b.onClick.AddListener(_civicRowActions[i]);
                }
            }
            if (nemesisRowButtons != null && nemesisRowButtons.Length > 0)
            {
                if (_nemRowActions == null || _nemRowActions.Length < nemesisRowButtons.Length) _nemRowActions = new UnityAction[nemesisRowButtons.Length];
                for (int i = 0; i < nemesisRowButtons.Length; i++)
                {
                    Button b = nemesisRowButtons[i];
                    if (b == null) continue;
                    if (_nemRowActions[i] == null) { int row = i; _nemRowActions[i] = () => SelectNemesisRow(row); }
                    b.onClick.RemoveListener(_nemRowActions[i]);
                    b.onClick.AddListener(_nemRowActions[i]);
                }
            }
            if (shellRowButtons != null && shellRowButtons.Length > 0)
            {
                if (_shellRowActions == null || _shellRowActions.Length < shellRowButtons.Length) _shellRowActions = new UnityAction[shellRowButtons.Length];
                for (int i = 0; i < shellRowButtons.Length; i++)
                {
                    Button b = shellRowButtons[i];
                    if (b == null) continue;
                    if (_shellRowActions[i] == null) { int row = i; _shellRowActions[i] = () => SelectShellRow(row); }
                    b.onClick.RemoveListener(_shellRowActions[i]);
                    b.onClick.AddListener(_shellRowActions[i]);
                }
            }
            if (caseRowButtons != null && caseRowButtons.Length > 0)
            {
                if (_caseRowActions == null || _caseRowActions.Length < caseRowButtons.Length) _caseRowActions = new UnityAction[caseRowButtons.Length];
                for (int i = 0; i < caseRowButtons.Length; i++)
                {
                    Button b = caseRowButtons[i];
                    if (b == null) continue;
                    if (_caseRowActions[i] == null) { int row = i; _caseRowActions[i] = () => SelectCaseRow(row); }
                    b.onClick.RemoveListener(_caseRowActions[i]);
                    b.onClick.AddListener(_caseRowActions[i]);
                }
            }
            if (sideRowButtons != null && sideRowButtons.Length > 0)
            {
                if (_sideRowActions == null || _sideRowActions.Length < sideRowButtons.Length) _sideRowActions = new UnityAction[sideRowButtons.Length];
                for (int i = 0; i < sideRowButtons.Length; i++)
                {
                    Button b = sideRowButtons[i];
                    if (b == null) continue;
                    if (_sideRowActions[i] == null) { int row = i; _sideRowActions[i] = () => OnSideRowClicked(row); }
                    b.onClick.RemoveListener(_sideRowActions[i]);
                    b.onClick.AddListener(_sideRowActions[i]);
                }
            }

            Bind(ltPrevButton, ref _ltPrevAction, OnLtPrev);
            Bind(ltNextButton, ref _ltNextAction, OnLtNext);
            Bind(civicPrevButton, ref _civicPrevAction, OnCivicPrev);
            Bind(civicNextButton, ref _civicNextAction, OnCivicNext);
            Bind(marketPrevButton, ref _marketPrevAction, OnMarketPrev);
            Bind(marketNextButton, ref _marketNextAction, OnMarketNext);
            Bind(questsPrevButton, ref _questsPrevAction, OnQuestsPrev);
            Bind(questsNextButton, ref _questsNextAction, OnQuestsNext);
            Bind(questsClaimButton, ref _questsClaimAction, OnClaimClicked);
            Bind(dispatchConfirmButton, ref _dispatchConfirmAction, OnDispatchClicked);
            Bind(dispatchFromPrevButton, ref _dispatchFromPrevAction, OnFromPrev);
            Bind(dispatchFromNextButton, ref _dispatchFromNextAction, OnFromNext);
            Bind(dispatchToPrevButton, ref _dispatchToPrevAction, OnToPrev);
            Bind(dispatchToNextButton, ref _dispatchToNextAction, OnToNext);
            Bind(dispatchProductPrevButton, ref _dispatchProductPrevAction, OnProductPrev);
            Bind(dispatchProductNextButton, ref _dispatchProductNextAction, OnProductNext);
            Bind(dispatchUnitsMinusButton, ref _dispatchUnitsMinusAction, OnUnitsMinus);
            Bind(dispatchUnitsPlusButton, ref _dispatchUnitsPlusAction, OnUnitsPlus);
            Bind(nemesisStrikeButton, ref _nemStrikeAction, OnNemesisStrikeClicked);
            Bind(nemesisSitDownButton, ref _nemSitDownAction, OnNemesisSitDownClicked);
            Bind(shellConfirmButton, ref _shellConfirmAction, OnShellConfirmClicked);
            Bind(shellPrevCityButton, ref _shellPrevCityAction, OnShellPrevCity);
            Bind(shellNextCityButton, ref _shellNextCityAction, OnShellNextCity);
            Bind(caseDismissButton, ref _caseDismissAction, OnCaseDismissClicked);
            Bind(sidePrevButton, ref _sidePrevAction, OnSidePrev);
            Bind(sideNextButton, ref _sideNextAction, OnSideNext);
            Bind(sideConfirmButton, ref _sideConfirmAction, OnSideConfirmClicked);
        }

        private void Bind(Button button, ref UnityAction action, UnityAction handler)
        {
            if (button == null) return;
            if (action == null) action = handler;
            button.onClick.RemoveListener(action);
            button.onClick.AddListener(action);
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            Unbind(closeButton, _closeAction);
            if (tabButtons != null && _tabActions != null)
                for (int i = 0; i < tabButtons.Length && i < _tabActions.Length; i++) Unbind(tabButtons[i], _tabActions[i]);
            if (ltRowButtons != null && _ltRowActions != null)
                for (int i = 0; i < ltRowButtons.Length && i < _ltRowActions.Length; i++) Unbind(ltRowButtons[i], _ltRowActions[i]);
            if (civicRowButtons != null && _civicRowActions != null)
                for (int i = 0; i < civicRowButtons.Length && i < _civicRowActions.Length; i++) Unbind(civicRowButtons[i], _civicRowActions[i]);
            if (nemesisRowButtons != null && _nemRowActions != null)
                for (int i = 0; i < nemesisRowButtons.Length && i < _nemRowActions.Length; i++) Unbind(nemesisRowButtons[i], _nemRowActions[i]);
            if (shellRowButtons != null && _shellRowActions != null)
                for (int i = 0; i < shellRowButtons.Length && i < _shellRowActions.Length; i++) Unbind(shellRowButtons[i], _shellRowActions[i]);
            if (caseRowButtons != null && _caseRowActions != null)
                for (int i = 0; i < caseRowButtons.Length && i < _caseRowActions.Length; i++) Unbind(caseRowButtons[i], _caseRowActions[i]);
            if (sideRowButtons != null && _sideRowActions != null)
                for (int i = 0; i < sideRowButtons.Length && i < _sideRowActions.Length; i++) Unbind(sideRowButtons[i], _sideRowActions[i]);
            Unbind(ltPrevButton, _ltPrevAction);
            Unbind(ltNextButton, _ltNextAction);
            Unbind(civicPrevButton, _civicPrevAction);
            Unbind(civicNextButton, _civicNextAction);
            Unbind(marketPrevButton, _marketPrevAction);
            Unbind(marketNextButton, _marketNextAction);
            Unbind(questsPrevButton, _questsPrevAction);
            Unbind(questsNextButton, _questsNextAction);
            Unbind(questsClaimButton, _questsClaimAction);
            Unbind(dispatchConfirmButton, _dispatchConfirmAction);
            Unbind(dispatchFromPrevButton, _dispatchFromPrevAction);
            Unbind(dispatchFromNextButton, _dispatchFromNextAction);
            Unbind(dispatchToPrevButton, _dispatchToPrevAction);
            Unbind(dispatchToNextButton, _dispatchToNextAction);
            Unbind(dispatchProductPrevButton, _dispatchProductPrevAction);
            Unbind(dispatchProductNextButton, _dispatchProductNextAction);
            Unbind(dispatchUnitsMinusButton, _dispatchUnitsMinusAction);
            Unbind(dispatchUnitsPlusButton, _dispatchUnitsPlusAction);
            Unbind(nemesisStrikeButton, _nemStrikeAction);
            Unbind(nemesisSitDownButton, _nemSitDownAction);
            Unbind(shellConfirmButton, _shellConfirmAction);
            Unbind(shellPrevCityButton, _shellPrevCityAction);
            Unbind(shellNextCityButton, _shellNextCityAction);
            Unbind(caseDismissButton, _caseDismissAction);
            Unbind(sidePrevButton, _sidePrevAction);
            Unbind(sideNextButton, _sideNextAction);
            Unbind(sideConfirmButton, _sideConfirmAction);
        }

        private static void Unbind(Button button, UnityAction action)
        {
            if (button != null && action != null) button.onClick.RemoveListener(action);
        }

        private void OnCloseClicked() { Hide(); }
        private void OnLieutenantRowClicked(int row) { SelectRow(_ltPage * WarRoomFormat.LtMaxRows + row); }
        private void OnCivicRowClicked(int row) { SelectCivicRow(row); ActBribeSelected(); }
        private void OnLtPrev() { PageLieutenants(-1); }
        private void OnLtNext() { PageLieutenants(1); }
        private void OnCivicPrev() { CycleCivicCity(-1); }
        private void OnCivicNext() { CycleCivicCity(1); }
        private void OnMarketPrev() { CycleMarketCity(-1); }
        private void OnMarketNext() { CycleMarketCity(1); }
        private void OnQuestsPrev() { CycleQuestFaction(-1); }
        private void OnQuestsNext() { CycleQuestFaction(1); }
        private void OnClaimClicked() { ActClaimSelected(); }
        private void OnDispatchClicked() { ActDispatch(); }
        private void OnFromPrev() { DispatchCycleFrom(-1); }
        private void OnFromNext() { DispatchCycleFrom(1); }
        private void OnToPrev() { DispatchCycleTo(-1); }
        private void OnToNext() { DispatchCycleTo(1); }
        private void OnProductPrev() { DispatchCycleProduct(-1); }
        private void OnProductNext() { DispatchCycleProduct(1); }
        private void OnUnitsMinus() { DispatchChangeUnits(-1); }
        private void OnUnitsPlus() { DispatchChangeUnits(1); }

        // ================================================================== L8-L10 pages (hud-spec section 23; appended)

        /// <summary>Opens the next/previous War Room tab (wraps across TabCount: 6 v1 tabs or 11 extended).</summary>
        public void CycleTab(int delta)
        {
            int count = TabCount;
            if (count <= 0) return;
            OpenTab(Wrap(ActiveTab + delta, count));
        }

        // ---- nemesis page (tab 6) ----

        /// <summary>Selects a nemesis row (index into GameManager.Nemeses, clamped 0..5) and disarms a pending strike confirm.</summary>
        public void SelectNemesisRow(int index)
        {
            _nemSelected = ClampIndex(index, 0, NemesisRowCount() - 1);
            _nemConfirmStrike = false;
            Refresh();
        }

        /// <summary>
        /// "[K] Strike": first call arms the confirm (no Core call, returns true); second call runs
        /// GameManager.TryStrikeNemesis(selected). A refusal (unknown / defeated / truce / short
        /// dirty cash) lands in LastError via WarRoomFormat.ErrorLine and disarms.
        /// </summary>
        public bool ActStrikeNemesis()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || !HasGame(gm)) { SetError("no active game"); return false; }
            NemesisState n = SelectedNemesisOf(gm);
            if (n == null) { SetError("no nemesis selected"); return false; }
            if (!_nemConfirmStrike)
            {
                _nemConfirmStrike = true;
                LastError = "";
                Refresh();
                return true;
            }
            _nemConfirmStrike = false;
            CoreResult result = gm.TryStrikeNemesis(n.id);
            return ApplyResult(result);
        }

        /// <summary>Disarms the Nemesis strike confirm.</summary>
        public void CancelStrikeConfirm()
        {
            _nemConfirmStrike = false;
            LastError = "";
            Refresh();
        }

        /// <summary>"[S]/[Enter] Sit-Down": GameManager.TryBeginSitDown(selected). SitDownUI opens on the Core state.</summary>
        public bool ActBeginSitDown()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || !HasGame(gm)) { SetError("no active game"); return false; }
            NemesisState n = SelectedNemesisOf(gm);
            if (n == null) { SetError("no nemesis selected"); return false; }
            _nemConfirmStrike = false;
            CoreResult result = gm.TryBeginSitDown(n.id);
            return ApplyResult(result);
        }

        // ---- shells page (tab 7) ----

        /// <summary>Selects a shell tier row (0..3) and disarms a pending form confirm.</summary>
        public void SelectShellRow(int index)
        {
            _shellSelected = ClampIndex(index, 0, SyndicateFormat.ShellTierCount - 1);
            _shellConfirm = false;
            Refresh();
        }

        /// <summary>Cycles the city the Form action uses (over the state's cities).</summary>
        public void CycleShellCity(int delta)
        {
            GameManager gm = GameManager.Instance;
            int count = gm != null && gm.State != null && gm.State.cities != null ? gm.State.cities.Count : 0;
            if (count <= 0) return;
            _shellCityIndex = Wrap(_shellCityIndex + delta, count);
            _shellConfirm = false;
            Refresh();
        }

        /// <summary>
        /// "[Enter]": first call arms "Form Shell &lt;name&gt; in &lt;city&gt;? [Enter] yes · [Esc]
        /// no" (no Core call, returns true); second call runs
        /// GameManager.TryFormShell(ShellCityId, tierId). A tier already formed ("Open") is refused
        /// locally (Core would stack a second shell of the same tier).
        /// </summary>
        public bool ActShellSelected()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || !HasGame(gm)) { SetError("no active game"); return false; }
            string tierId = SyndicateFormat.ShellTierIds[_shellSelected];
            if (ShellIsOpen(gm, tierId)) { SetError("shell already open: '" + tierId + "'"); return false; }
            if (!_shellConfirm)
            {
                _shellConfirm = true;
                LastError = "";
                Refresh();
                return true;
            }
            _shellConfirm = false;
            string cityId = CurrentShellCityId(gm);
            if (string.IsNullOrEmpty(cityId)) { SetError("no city available"); return false; }
            CoreResult result = gm.TryFormShell(cityId, tierId);
            return ApplyResult(result);
        }

        /// <summary>Disarms the Shell form confirm.</summary>
        public void CancelShellConfirm()
        {
            _shellConfirm = false;
            LastError = "";
            Refresh();
        }

        // ---- case file page (tab 8) ----

        /// <summary>Selects an evidence node row (0..9 = ev_01..ev_10) and disarms a pending dismiss confirm.</summary>
        public void SelectCaseRow(int index)
        {
            _caseSelected = ClampIndex(index, 0, SyndicateFormat.CaseNodeCount - 1);
            _caseConfirmDismiss = false;
            Refresh();
        }

        /// <summary>
        /// "[D]/[Enter] Dismiss": first call arms the confirm (only when the selected node is on
        /// file; no Core call, returns true); second call runs GameManager.TryDismissEvidence(evId).
        /// </summary>
        public bool ActDismissEvidenceSelected()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || !HasGame(gm)) { SetError("no active game"); return false; }
            string id = CurrentEvidenceId();
            if (!CaseFileRules.HasEvidence(gm.State, id)) { SetError("no such evidence: '" + id + "'"); return false; }
            if (!_caseConfirmDismiss)
            {
                _caseConfirmDismiss = true;
                LastError = "";
                Refresh();
                return true;
            }
            _caseConfirmDismiss = false;
            CoreResult result = gm.TryDismissEvidence(id);
            return ApplyResult(result);
        }

        /// <summary>Disarms the evidence dismiss confirm.</summary>
        public void CancelEvidenceDismiss()
        {
            _caseConfirmDismiss = false;
            LastError = "";
            Refresh();
        }

        // ---- stories page (tab 9 / key 0) ----

        /// <summary>Selects a storylet row (global index into Catalog.storylets, clamped) and keeps the page in sync.</summary>
        public void SelectStoryRow(int index)
        {
            int count = StoryletCount();
            _sideSelected = ClampIndex(index, 0, count > 0 ? count - 1 : 0);
            _sidePage = _sideSelected / SyndicateFormat.SideRowsPerPage;
            _sideConfirm = false;
            Refresh();
        }

        /// <summary>Turns the Stories page (delta +1 / -1, clamped over 6 rows/page) and selects the first row of the page.</summary>
        public void PageStories(int delta)
        {
            int count = StoryletCount();
            int pages = SyndicateFormat.SidePageCount(count);
            int next = _sidePage + delta;
            if (next < 0) next = 0;
            if (next > pages - 1) next = pages - 1;
            _sidePage = next;
            int row = next * SyndicateFormat.SideRowsPerPage;
            if (count > 0 && row >= count) row = count - 1;
            _sideSelected = row < 0 ? 0 : row;
            _sideConfirm = false;
            Refresh();
        }

        /// <summary>Arms the resolve confirm for the selected storylet (only when it is GameManager.PendingStoryletId).</summary>
        public bool ArmStoryResolve()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || !HasGame(gm)) { SetError("no active game"); return false; }
            string id = CurrentStoryletId(gm);
            if (string.IsNullOrEmpty(id)) { SetError("no story selected"); return false; }
            string pending = gm.PendingStoryletId ?? "";
            if (pending != id) { SetError("storylet not pending: '" + id + "'"); return false; }
            _sideConfirm = true;
            LastError = "";
            Refresh();
            return true;
        }

        /// <summary>Confirms the armed resolve with choice 0 (take the deal) or 1 (pass).</summary>
        public bool ConfirmStoryResolve(int choice)
        {
            if (!_sideConfirm) return false;
            _sideConfirm = false;
            return ActResolveStory(choice);
        }

        /// <summary>Disarms the story resolve confirm.</summary>
        public void CancelStoryConfirm()
        {
            _sideConfirm = false;
            LastError = "";
            Refresh();
        }

        /// <summary>Resolves the selected storylet: GameManager.TryResolveStorylet(id, choice 0|1).</summary>
        public bool ActResolveStory(int choice)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || !HasGame(gm)) { SetError("no active game"); return false; }
            string id = CurrentStoryletId(gm);
            if (string.IsNullOrEmpty(id)) { SetError("no story selected"); return false; }
            _sideConfirm = false;
            CoreResult result = gm.TryResolveStorylet(id, choice);
            return ApplyResult(result);
        }

        // ---- mods page (tab 10 / key M; read-only) ----

        /// <summary>
        /// Sets the mod rows shown on the Mods page. Core keeps no loaded-mod list on GameManager,
        /// so the host (CoreHost / ModJsonLoader integration) injects the snapshot here; the UI
        /// only displays it. Pass null/empty for the "No mods loaded" state.
        /// </summary>
        public void SetMods(IList<SyndicateFormat.ModSummary> mods)
        {
            _mods.Clear();
            if (mods != null)
            {
                for (int i = 0; i < mods.Count; i++)
                {
                    SyndicateFormat.ModSummary m = mods[i];
                    if (m == null) continue;
                    _mods.Add(new SyndicateFormat.ModSummary(m.fileName, m.keys, m.loaded, m.error));
                }
            }
            if (ActiveTab == SyndicateFormat.TabMods) Refresh();
        }

        /// <summary>Sets the read-only folder line shown on the Mods page (pass Application.persistentDataPath + "/Mods/").</summary>
        public void SetModsFolder(string folder)
        {
            _modsFolder = string.IsNullOrEmpty(folder) ? "" : folder.Trim();
            if (ActiveTab == SyndicateFormat.TabMods) Refresh();
        }

        // ---- extended wiring helpers (prefab builder / tests) ----

        /// <summary>Assigns the extended 11-tab strip (tabs, labels, pages) and rebinds. Same slots WireFrame fills.</summary>
        public void WireSyndicateTabs(Button[] tabs, Text[] tabTexts, GameObject[] tabPages)
        {
            tabButtons = tabs ?? new Button[0];
            tabLabels = tabTexts ?? new Text[0];
            pages = tabPages ?? new GameObject[0];
            BindButtons();
            ApplyStaticText();
            for (int i = 0; i < pages.Length; i++)
            {
                GameObject page = pages[i];
                if (page != null) SetActiveSafe(page, IsVisible && i == ActiveTab);
            }
        }

        /// <summary>Binds the Nemesis page (WAR_Tab_Nemesis) nodes.</summary>
        public void WireNemesis(Text header, Text empty, Text dossier, Text action,
            GameObject[] rowRoots, Text[] rowNames, Text[] rowStates, Text[] rowDetails,
            Button[] rowButtons = null, Button strikeButton = null, Button sitDownButton = null)
        {
            nemesisHeaderText = header;
            nemesisEmptyText = empty;
            nemesisDossierText = dossier;
            nemesisActionText = action;
            nemesisRows = rowRoots ?? new GameObject[0];
            nemesisRowNames = rowNames ?? new Text[0];
            nemesisRowStates = rowStates ?? new Text[0];
            nemesisRowDetails = rowDetails ?? new Text[0];
            nemesisRowButtons = rowButtons ?? new Button[0];
            nemesisStrikeButton = strikeButton;
            nemesisSitDownButton = sitDownButton;
            BindButtons();
        }

        /// <summary>Binds the Shells page (WAR_Tab_Shells) nodes.</summary>
        public void WireShells(Text header, Text empty, Text action,
            GameObject[] rowRoots, Text[] rowTexts, Text[] rowDetails,
            Button[] rowButtons = null, Button confirmButton = null, Button prevCity = null, Button nextCity = null)
        {
            shellHeaderText = header;
            shellEmptyText = empty;
            shellActionText = action;
            shellRows = rowRoots ?? new GameObject[0];
            shellRowTexts = rowTexts ?? new Text[0];
            shellRowDetails = rowDetails ?? new Text[0];
            shellRowButtons = rowButtons ?? new Button[0];
            shellConfirmButton = confirmButton;
            shellPrevCityButton = prevCity;
            shellNextCityButton = nextCity;
            BindButtons();
        }

        /// <summary>Binds the Case File page (WAR_Tab_CaseFile) nodes.</summary>
        public void WireCaseFile(Text header, Text note, Image fill, Text endings, Text nodeDetail, Text action, Text empty,
            GameObject[] rowRoots, Text[] rowTexts, Text[] rowDetails,
            Button[] rowButtons = null, Button dismissButton = null)
        {
            caseHeaderText = header;
            caseNoteText = note;
            caseFill = fill;
            caseEndingsText = endings;
            caseDetailText = nodeDetail;
            caseActionText = action;
            caseEmptyText = empty;
            caseRows = rowRoots ?? new GameObject[0];
            caseRowTexts = rowTexts ?? new Text[0];
            caseRowDetails = rowDetails ?? new Text[0];
            caseRowButtons = rowButtons ?? new Button[0];
            caseDismissButton = dismissButton;
            BindButtons();
        }

        /// <summary>Binds the Stories page (WAR_Tab_Stories) nodes.</summary>
        public void WireStories(Text header, Text empty, Text activeCard, Text action,
            GameObject[] rowRoots, Text[] rowTexts, Text[] rowDetails,
            Button[] rowButtons = null, Button prev = null, Button next = null, Button confirmButton = null)
        {
            storyHeaderText = header;
            storyEmptyText = empty;
            storyActiveText = activeCard;
            storyActionText = action;
            sideRows = rowRoots ?? new GameObject[0];
            sideRowTexts = rowTexts ?? new Text[0];
            sideRowDetails = rowDetails ?? new Text[0];
            sideRowButtons = rowButtons ?? new Button[0];
            sidePrevButton = prev;
            sideNextButton = next;
            sideConfirmButton = confirmButton;
            BindButtons();
        }

        /// <summary>Binds the Mods page (WAR_Tab_Mods) nodes.</summary>
        public void WireMods(Text header, Text folder, Text empty, GameObject[] rowRoots, Text[] rowTexts, Text[] rowDetails)
        {
            modHeaderText = header;
            modFolderText = folder;
            modEmptyText = empty;
            modRows = rowRoots ?? new GameObject[0];
            modRowTexts = rowTexts ?? new Text[0];
            modRowDetails = rowDetails ?? new Text[0];
        }

        // ---- nemesis render (tab 6) ----

        private void RenderNemesis(GameManager gm)
        {
            IReadOnlyList<NemesisState> all = gm.Nemeses;
            int total = all != null ? all.Count : 0;
            if (total > SyndicateFormat.NemesisMaxRows) total = SyndicateFormat.NemesisMaxRows;
            _nemRowCount = total;
            int waiting = gm.SitDown != null && gm.SitDown.active ? 1 : 0;
            if (total == 0)
            {
                SelectedNemesisId = "";
                _nemSelected = 0;
                HeaderText = SyndicateFormat.NemesisHeader(0, waiting);
                SetText(nemesisHeaderText, HeaderText);
                EmptyText = SyndicateFormat.NemesisEmptyLine;
                SetText(nemesisEmptyText, EmptyText);
                if (nemesisEmptyText != null) SetActiveSafe(nemesisEmptyText.gameObject, true);
                ActionText = "";
                SetText(nemesisActionText, "");
                SetText(nemesisDossierText, "");
                HideRows(nemesisRows, _nemRowText, _nemDetailText);
                return;
            }
            _nemSelected = ClampIndex(_nemSelected, 0, total - 1);
            long tick = gm.State.tickIndex;
            HeaderText = SyndicateFormat.NemesisHeader(total, waiting);
            SetText(nemesisHeaderText, HeaderText);
            for (int row = 0; row < SyndicateFormat.NemesisMaxRows; row++)
            {
                GameObject root = Get(nemesisRows, row);
                if (row >= total)
                {
                    _nemRowText[row] = "";
                    _nemDetailText[row] = "";
                    if (root != null) SetActiveSafe(root, false);
                    continue;
                }
                NemesisState n = all[row];
                bool selected = row == _nemSelected;
                string mark = selected ? "> " : "";
                bool inTruce = n.truceUntilTick > tick && !n.defeated;
                string stateWord = SyndicateFormat.NemesisWord(n.defeated, inTruce, n.grudge, n.coupProgress);
                string cityName = CityNameOf(gm.Catalog, n.cityId);
                string nameLine = SyndicateFormat.NemesisNameLine(n.displayName, n.archetypeId);
                string detail = SyndicateFormat.NemesisMetaLine(cityName, n.traitId, n.grudge) + " · "
                    + SyndicateFormat.NemesisRiskLine(n.traitId, gm.Config.nemesisSkimPercent, n.coupProgress, false);
                Text nameText = Get(nemesisRowNames, row);
                SetText(nameText, mark + nameLine);
                if (nameText != null) nameText.color = selected ? Amber : Cream;
                Text stateText = Get(nemesisRowStates, row);
                SetText(stateText, stateWord);
                if (stateText != null) stateText.color = ColourOf(SyndicateFormat.NemesisTone(n.defeated, inTruce, n.grudge, n.coupProgress));
                SetText(Get(nemesisRowDetails, row), detail);
                if (root != null) SetActiveSafe(root, true);
                _nemRowText[row] = mark + nameLine + " | " + detail + " | " + stateWord;
                _nemDetailText[row] = detail;
            }
            VisibleRows = total;
            SelectedRow = _nemSelected;
            NemesisState sel = SelectedNemesisOf(gm);
            SelectedNemesisId = sel != null ? (sel.id ?? "") : "";
            if (sel == null)
            {
                ActionText = "";
                SetText(nemesisActionText, "");
                SetText(nemesisDossierText, "");
                return;
            }
            NemesisData def = gm.Catalog.FindNemesis(sel.id);
            string description = def != null ? (def.description ?? "") : "";
            bool selTruce = sel.truceUntilTick > tick && !sel.defeated;
            string dossier = SyndicateFormat.NemesisDossierLine(description, sel.traitId);
            if (selTruce)
            {
                string truceLine = SyndicateFormat.NemesisTruceLine(sel.truceUntilTick, tick);
                if (truceLine.Length > 0) dossier = dossier.Length > 0 ? dossier + " " + truceLine : truceLine;
            }
            if (!sel.defeated)
            {
                string defeatLine = SyndicateFormat.NemesisDefeatLine(sel.displayName, gm.Config.nemesisDefeatDirtyReward, gm.Config.nemesisDefeatRespectReward);
                dossier = dossier.Length > 0 ? dossier + " " + defeatLine : defeatLine;
            }
            SetText(nemesisDossierText, dossier);
            int chance = NemesisRules.StrikeChancePerMille(sel, gm.Config);
            ActionText = sel.defeated ? "" : SyndicateFormat.NemesisActionLine(sel.displayName, _nemConfirmStrike,
                gm.Config.nemesisStrikeDirtyCost, gm.Config.nemesisStrikeHeatCost, chance, gm.Config.nemesisStrikeGrudgeGain);
            SetText(nemesisActionText, ActionText);
            if (nemesisStrikeButton != null) nemesisStrikeButton.interactable = !sel.defeated;
            if (nemesisSitDownButton != null) nemesisSitDownButton.interactable = !sel.defeated && !selTruce && !(gm.SitDown != null && gm.SitDown.active);
            EmptyText = "";
            SetText(nemesisEmptyText, "");
            if (nemesisEmptyText != null) SetActiveSafe(nemesisEmptyText.gameObject, false);
        }

        // ---- shells render (tab 7) ----

        private void RenderShells(GameManager gm)
        {
            IReadOnlyList<CityState> cities = gm.State.cities;
            int cityCount = cities != null ? cities.Count : 0;
            _shellCityIndex = cityCount > 0 ? Wrap(_shellCityIndex, cityCount) : 0;
            CityState pick = cityCount > 0 ? cities[_shellCityIndex] : null;
            ShellCityId = pick != null ? (pick.cityId ?? "") : "";
            string pickName = pick != null ? CityNameOf(gm.Catalog, pick.cityId) : "";
            _shellSelected = ClampIndex(_shellSelected, 0, SyndicateFormat.ShellTierCount - 1);

            bool[] open = new bool[SyndicateFormat.ShellTierCount];
            string[] cityOf = new string[SyndicateFormat.ShellTierCount];
            int[] auditedOf = new int[SyndicateFormat.ShellTierCount];
            IReadOnlyList<ShellState> formed = gm.Shells;
            if (formed != null)
            {
                for (int i = 0; i < formed.Count; i++)
                {
                    ShellState s = formed[i];
                    if (s == null) continue;
                    int idx = ShellRules.TierIndex(s.tierId);
                    if (idx < 0 || idx >= SyndicateFormat.ShellTierCount) continue;
                    open[idx] = true;
                    cityOf[idx] = CityNameOf(gm.Catalog, s.cityId);
                    auditedOf[idx] += s.audited;
                }
            }
            int formedCount = 0;
            for (int i = 0; i < SyndicateFormat.ShellTierCount; i++) if (open[i]) formedCount++;
            int capacity = ShellRules.TotalDailyCapacity(gm.State, gm.Config);
            HeaderText = SyndicateFormat.ShellHeader(formedCount, SyndicateFormat.ShellTierCount, capacity);
            SetText(shellHeaderText, HeaderText);

            for (int row = 0; row < SyndicateFormat.ShellTierCount; row++)
            {
                string tierId = SyndicateFormat.ShellTierIds[row];
                bool isOpen = open[row];
                bool selected = row == _shellSelected;
                string mark = selected ? "> " : "";
                int cap = ShellRules.DailyCapacity(tierId, gm.Config);
                int risk = ShellRules.AuditRiskPerMille(tierId, gm.Config);
                int cost = ShellRules.SetupCost(tierId, gm.Config);
                string line = SyndicateFormat.ShellRowLine(isOpen, tierId, cap, risk, cost);
                string detail = SyndicateFormat.ShellDetailLine(isOpen, tierId, cap, risk, auditedOf[row]);
                Text text = Get(shellRowTexts, row);
                SetText(text, mark + line);
                if (text != null) text.color = selected ? Amber : (isOpen ? Green : Cream);
                SetText(Get(shellRowDetails, row), detail);
                GameObject root = Get(shellRows, row);
                if (root != null) SetActiveSafe(root, true);
                _shellRowText[row] = mark + line;
                _shellDetailText[row] = detail;
            }
            VisibleRows = SyndicateFormat.ShellTierCount;
            SelectedRow = _shellSelected;
            string selTier = SyndicateFormat.ShellTierIds[_shellSelected];
            SelectedShellTierId = selTier;
            bool selOpen = open[_shellSelected];
            int selCost = ShellRules.SetupCost(selTier, gm.Config);
            string action = SyndicateFormat.ShellActionLine(selOpen, selTier, selOpen ? cityOf[_shellSelected] : pickName, selCost, _shellConfirm && !selOpen);
            if (!selOpen && !_shellConfirm && pickName.Length > 0) action += " · " + SyndicateFormat.ShellCityLine(pickName);
            ActionText = action;
            SetText(shellActionText, ActionText);
            EmptyText = formedCount == 0 ? SyndicateFormat.ShellEmptyLine : (formedCount >= SyndicateFormat.ShellTierCount ? SyndicateFormat.ShellAllFormedLine : "");
            SetText(shellEmptyText, EmptyText);
            if (shellEmptyText != null) SetActiveSafe(shellEmptyText.gameObject, EmptyText.Length > 0);
            if (shellConfirmButton != null) shellConfirmButton.interactable = !selOpen;
        }

        // ---- case file render (tab 8) ----

        private void RenderCaseFile(GameManager gm)
        {
            BalanceConfig cfg = gm.Config;
            int capacity = EvidenceCapacity(cfg);
            int weight = gm.CaseWeight;
            _caseSelected = ClampIndex(_caseSelected, 0, SyndicateFormat.CaseNodeCount - 1);
            HeaderText = SyndicateFormat.CaseHeader(weight, capacity);
            SetText(caseHeaderText, HeaderText);
            if (caseHeaderText != null) caseHeaderText.color = (capacity > 0 && weight * 100 >= capacity * 75) ? Red : Cream;
            EmptyText = weight <= 0 ? SyndicateFormat.CaseEmptyLine : "";
            SetText(caseEmptyText, EmptyText);
            if (caseEmptyText != null) SetActiveSafe(caseEmptyText.gameObject, EmptyText.Length > 0);

            string lawTier = LawTierRules.TierFor(gm.State, gm.State.player.currentCityId ?? "", cfg, gm.Catalog);
            string lawLine = SyndicateFormat.CaseLawLine(LawTierRules.LabelFor(lawTier));
            string ricoNote = SyndicateFormat.CaseRicoNote(weight, cfg.lawTierRicoCaseWeight, cfg.caseWeightFallThreshold, capacity);
            string note = SyndicateFormat.CaseNote(weight, cfg.caseWeightFallThreshold, capacity);
            if (lawLine.Length > 0) note += " · " + lawLine;
            note += " · " + ricoNote;
            SetText(caseNoteText, note);
            if (caseNoteText != null) caseNoteText.color = (capacity > 0 && weight >= capacity) ? Red : Muted;
            SetFill(caseFill, capacity > 0 ? (float)weight / capacity : 1f);
            if (caseFill != null) caseFill.color = (capacity > 0 && weight * 100 >= capacity * 75) ? Red : Amber;

            int dismissCost = CaseFileRules.DismissCost(gm.State, cfg, gm.Catalog);
            for (int row = 0; row < SyndicateFormat.CaseNodeCount; row++)
            {
                string id = CaseFileRules.EvidenceIdFor(row + 1);
                CaseEvidence ev = CaseFileRules.Find(gm.State, id);
                bool known = ev != null;
                int w = CaseFileRules.WeightOf(id, cfg);
                bool selected = row == _caseSelected;
                string mark = selected ? "> " : "";
                string line = SyndicateFormat.CaseRowLine(id, w, known);
                string detail = SyndicateFormat.CaseObtainedLine(id, known, known ? ev.tickAcquired : 0);
                if (known) detail += " · " + SyndicateFormat.CaseActionLine(id, dismissCost);
                Text text = Get(caseRowTexts, row);
                SetText(text, mark + line);
                if (text != null) text.color = selected ? Amber : ColourOf(SyndicateFormat.CaseTone(known, w));
                SetText(Get(caseRowDetails, row), detail);
                GameObject root = Get(caseRows, row);
                if (root != null) SetActiveSafe(root, true);
                _caseRowText[row] = mark + line;
                _caseDetailText[row] = detail;
            }
            VisibleRows = SyndicateFormat.CaseNodeCount;
            SelectedRow = _caseSelected;
            string selId = CurrentEvidenceId();
            SelectedEvidenceId = selId;
            SetText(caseDetailText, SyndicateFormat.CaseDetailLine(selId));
            bool selKnown = CaseFileRules.HasEvidence(gm.State, selId);
            if (selKnown)
            {
                ActionText = _caseConfirmDismiss
                    ? SyndicateFormat.CaseDismissConfirmLine(selId, dismissCost)
                    : SyndicateFormat.CaseActionLine(selId, dismissCost) + " · [Enter]";
            }
            else
            {
                ActionText = "";
            }
            SetText(caseActionText, ActionText);
            if (caseDismissButton != null) caseDismissButton.interactable = selKnown;

            bool controlsEvery = EndingRules.ControlsEveryCity(gm.State);
            bool gateFall = weight >= cfg.caseWeightFallThreshold && weight >= cfg.lawTierRicoCaseWeight;
            bool gateUntouchable = controlsEvery && weight < cfg.caseWeightFallThreshold;
            bool gateKingpin = gm.FinaleComplete && (ShellRules.Count(gm.State) >= cfg.endingKingpinShells || gm.State.player.totalLaundered >= cfg.endingKingpinLaunderTotal);
            bool runOver = RunOutcomes.IsOver(gm.State.player.runOutcome);
            bool gateGhost = !runOver && gm.State.player.dirtyCash >= cfg.endingGhostDirtyCash;
            string reached = RunOutcomes.IsEnding(gm.State.player.runOutcome) ? gm.State.player.runOutcome : "";
            CaseEndingsText = SyndicateFormat.EndingsLine(gateUntouchable, gateKingpin, gateFall, gateGhost, reached);
            SetText(caseEndingsText, CaseEndingsText);
        }

        // ---- stories render (tab 9) ----

        private void RenderStories(GameManager gm)
        {
            List<StoryletData> defs = gm.Catalog.storylets;
            int total = defs != null ? defs.Count : 0;
            if (total == 0)
            {
                SelectedSideStoryId = "";
                HeaderText = SyndicateFormat.SideHeader(0, 0);
                SetText(storyHeaderText, HeaderText);
                EmptyText = SyndicateFormat.SideEmptyLine;
                SetText(storyEmptyText, EmptyText);
                if (storyEmptyText != null) SetActiveSafe(storyEmptyText.gameObject, true);
                SetText(storyActiveText, "");
                ActionText = "";
                SetText(storyActionText, "");
                HideRows(sideRows, _sideRowText, _sideDetailText);
                return;
            }
            string pending = gm.PendingStoryletId ?? "";
            int active = pending.Length > 0 ? 1 : 0;
            HeaderText = SyndicateFormat.SideHeader(active, total);
            SetText(storyHeaderText, HeaderText);
            EmptyText = "";
            SetText(storyEmptyText, "");
            if (storyEmptyText != null) SetActiveSafe(storyEmptyText.gameObject, false);
            SetText(storyActiveText, SyndicateFormat.SideActiveCard(pending));

            int pages = SyndicateFormat.SidePageCount(total);
            _sideSelected = ClampIndex(_sideSelected, 0, total - 1);
            _sidePage = ClampIndex(_sideSelected / SyndicateFormat.SideRowsPerPage, 0, pages - 1);
            long tick = gm.State.tickIndex;
            int shown = 0;
            for (int row = 0; row < SyndicateFormat.SideRowsPerPage; row++)
            {
                int index = _sidePage * SyndicateFormat.SideRowsPerPage + row;
                GameObject root = Get(sideRows, row);
                if (index >= total)
                {
                    _sideRowText[row] = "";
                    _sideDetailText[row] = "";
                    if (root != null) SetActiveSafe(root, false);
                    continue;
                }
                StoryletData def = defs[index];
                string id = def != null ? (def.id ?? "") : "";
                bool isPending = pending.Length > 0 && id == pending;
                bool eligible = def != null && StoryletRules.IsEligible(gm.State, gm.Config, gm.Catalog, def, tick);
                bool history = StoryletRules.HistoryOf(gm.State.player, id) != null;
                string stateWord = SyndicateFormat.SideStateWord(isPending, eligible, history);
                bool selected = index == _sideSelected;
                string mark = selected ? "> " : "";
                string line = SyndicateFormat.SideRowLine(stateWord, SyndicateFormat.SideStoryTitle(id));
                string detail = SyndicateFormat.SideDetailLine(id);
                Text text = Get(sideRowTexts, row);
                SetText(text, mark + line);
                if (text != null) text.color = selected ? Amber : ColourOf(SyndicateFormat.SideStateTone(stateWord));
                SetText(Get(sideRowDetails, row), detail);
                if (root != null) SetActiveSafe(root, true);
                _sideRowText[row] = mark + line;
                _sideDetailText[row] = detail;
                shown++;
            }
            VisibleRows = shown;
            SelectedRow = _sideSelected;
            StoryletData selDef = defs[_sideSelected];
            string selId = selDef != null ? (selDef.id ?? "") : "";
            SelectedSideStoryId = selId;
            bool selPending = pending.Length > 0 && selId == pending;
            ActionText = SyndicateFormat.SideActionLine(SyndicateFormat.SideStoryTitle(selId), selPending, _sideConfirm);
            SetText(storyActionText, ActionText);
            if (sideConfirmButton != null) sideConfirmButton.interactable = selPending;
        }

        // ---- mods render (tab 10; read-only, works without a game) ----

        private void RenderMods()
        {
            int total = _mods.Count;
            HeaderText = SyndicateFormat.ModsHeader(_mods);
            SetText(modHeaderText, HeaderText);
            SetText(modFolderText, SyndicateFormat.ModsFolderLine(_modsFolder));
            EmptyText = total == 0 ? SyndicateFormat.ModEmptyLine : "";
            SetText(modEmptyText, EmptyText);
            if (modEmptyText != null) SetActiveSafe(modEmptyText.gameObject, EmptyText.Length > 0);
            int shown = 0;
            for (int row = 0; row < SyndicateFormat.ModMaxRows; row++)
            {
                GameObject root = Get(modRows, row);
                if (row >= total)
                {
                    _modRowText[row] = "";
                    _modDetailText[row] = "";
                    if (root != null) SetActiveSafe(root, false);
                    continue;
                }
                SyndicateFormat.ModSummary m = _mods[row];
                string line = SyndicateFormat.ModRowLine(m);
                string detail = SyndicateFormat.ModDetailLine(m);
                Text text = Get(modRowTexts, row);
                SetText(text, line);
                if (text != null) text.color = ColourOf(SyndicateFormat.ModTone(m));
                SetText(Get(modRowDetails, row), detail);
                if (root != null) SetActiveSafe(root, true);
                _modRowText[row] = line;
                _modDetailText[row] = detail;
                shown++;
            }
            VisibleRows = shown;
            SelectedRow = -1;
            ActionText = "";
            AlertText = "";
            ViewedCityId = "";
            SelectedNemesisId = "";
            SelectedShellTierId = "";
            ShellCityId = "";
            SelectedEvidenceId = "";
            SelectedSideStoryId = "";
            CaseEndingsText = "";
        }

        // ---- L8-L10 small helpers ----

        private int NemesisRowCount()
        {
            GameManager gm = GameManager.Instance;
            int count = gm != null && gm.State != null && gm.State.player != null && gm.Nemeses != null ? gm.Nemeses.Count : 0;
            return count > SyndicateFormat.NemesisMaxRows ? SyndicateFormat.NemesisMaxRows : count;
        }

        private static int ClampIndex(int index, int min, int max)
        {
            if (max < min) return min;
            if (index < min) return min;
            if (index > max) return max;
            return index;
        }

        private NemesisState SelectedNemesisOf(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.player == null) return null;
            IReadOnlyList<NemesisState> all = gm.Nemeses;
            if (all == null || _nemSelected < 0 || _nemSelected >= all.Count) return null;
            return all[_nemSelected];
        }

        private string CurrentShellCityId(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.cities == null || gm.State.cities.Count == 0) return "";
            CityState city = gm.State.cities[Wrap(_shellCityIndex, gm.State.cities.Count)];
            return city != null ? (city.cityId ?? "") : "";
        }

        private static bool ShellIsOpen(GameManager gm, string tierId)
        {
            if (gm == null || gm.Shells == null) return false;
            for (int i = 0; i < gm.Shells.Count; i++)
            {
                ShellState s = gm.Shells[i];
                if (s != null && s.tierId == tierId) return true;
            }
            return false;
        }

        private string CurrentEvidenceId()
        {
            return CaseFileRules.EvidenceIdFor(ClampIndex(_caseSelected, 0, SyndicateFormat.CaseNodeCount - 1) + 1);
        }

        private int StoryletCount()
        {
            GameManager gm = GameManager.Instance;
            return gm != null && gm.Catalog != null && gm.Catalog.storylets != null ? gm.Catalog.storylets.Count : 0;
        }

        private string CurrentStoryletId(GameManager gm)
        {
            if (gm == null || gm.Catalog == null || gm.Catalog.storylets == null || gm.Catalog.storylets.Count == 0) return "";
            int index = ClampIndex(_sideSelected, 0, gm.Catalog.storylets.Count - 1);
            StoryletData def = gm.Catalog.storylets[index];
            return def != null ? (def.id ?? "") : "";
        }

        private static int EvidenceCapacity(BalanceConfig cfg)
        {
            if (cfg == null || cfg.evidenceWeights == null || cfg.evidenceWeights.Count == 0) return SyndicateFormat.CaseTotalWeight;
            int sum = 0;
            for (int i = 0; i < cfg.evidenceWeights.Count; i++) { if (cfg.evidenceWeights[i] > 0) sum += cfg.evidenceWeights[i]; }
            return sum > 0 ? sum : SyndicateFormat.CaseTotalWeight;
        }

        private void OnNemesisStrikeClicked() { ActStrikeNemesis(); }
        private void OnNemesisSitDownClicked() { ActBeginSitDown(); }
        private void OnShellConfirmClicked() { ActShellSelected(); }
        private void OnShellPrevCity() { CycleShellCity(-1); }
        private void OnShellNextCity() { CycleShellCity(1); }
        private void OnCaseDismissClicked() { ActDismissEvidenceSelected(); }
        private void OnSideRowClicked(int row) { SelectStoryRow(_sidePage * SyndicateFormat.SideRowsPerPage + row); }
        private void OnSidePrev() { PageStories(-1); }
        private void OnSideNext() { PageStories(1); }
        private void OnSideConfirmClicked() { if (_sideConfirm) ConfirmStoryResolve(0); else ArmStoryResolve(); }


        private void WarnMissingRefsOnce()
        {
            if (_warnedMissingRefs) return;
            _warnedMissingRefs = true;
            string missing = "";
            if (panelRoot == null) missing += " panelRoot";
            if (titleText == null) missing += " titleText";
            if (errorText == null) missing += " errorText";
            if (tabButtons == null || tabButtons.Length == 0) missing += " tabButtons";
            if (pages == null || pages.Length == 0) missing += " pages";
            if (missing.Length > 0)
            {
                Debug.LogWarning("WarRoomUI: unassigned serialized field(s):" + missing + ". Those parts will be skipped.");
            }
        }
    }
}
