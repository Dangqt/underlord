using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phone tab strip (docs/design/hands-loop.md section 2.2 + the bank/map update + the Phase 2
    /// Ledger tab). SEVEN tabs: Messages (the existing feed well, PHONE_Feed), Products,
    /// Deliveries, Map, Dealers, Bank, Ledger.
    /// One page root per tab is swapped with the same show/hide pattern as the crew page;
    /// Messages leaves the feed alone. The Bank page shows the clean-money bank (Core
    /// GameManager.BankBalance / BankInterestPerDay / TryBankDeposit / TryBankWithdraw): balance,
    /// interest per day, clean cash, four action rows (Deposit $100, Withdraw $100, Deposit all,
    /// Withdraw all), selection with W/S and Enter to confirm, and a green/red feedback line.
    /// The Ledger page (Phase 2 UI, PM T-36) is read-only: clean / dirty / bank cash, the tribute
    /// countdown (trait-aware SleepSummaryRules.Tribute with gm.Catalog), the current city's
    /// identity trait row (CityTraitRules.LineFor) and today's ledger (gm.Ledger: sales, other income /
    /// expenses, net).
    ///
    /// Coexistence with PhoneController (kept stable — only additive hooks there: PanelRoot,
    /// WireTabs, RefreshFeedCover, NotifyPhoneStateChanged calls, and the feed-cover check):
    ///   - the strip is visible only while the phone is open (PhoneController.NotifyPhoneStateChanged
    ///     tells this component; a light Update sync reads phone.IsOpen / IsCrewPageOpen as a
    ///     fallback);
    ///   - while a non-Messages tab is active, PhoneController.RenderFeed hides the feed rows
    ///     (CoversFeed) and this component hides the wired PHONE_Feed root when one is assigned;
    ///   - the crew page on C still works: while phone.IsCrewPageOpen the strip hides and the crew
    ///     page covers the well; when crew closes the previous tab comes back;
    ///   - with no PhoneController / PhoneTabsUI in the scene the phone behaves exactly as v1.
    ///
    /// Keys (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER, plus clicking): A / D (or Q / E,
    /// Left / Right) cycle tabs; digits 1-7 jump to a tab; Enter on the Map tab opens the
    /// WorldMapController; on the Bank tab W/S (or Up/Down) moves the row selection and Enter /
    /// KeypadEnter / Space confirms it; Deliveries: W/S select, Enter accepts/completes, D/Del
    /// declines. Tab/Esc closing the phone stays PhoneController's job ([Tab] toggle is untouched;
    /// PhoneController's C crew toggle is untouched).
    ///
    /// Key ownership (Ada UI/UX audit M-2): this strip is part of the phone screen (ids "phone" +
    /// "phone_tabs" share one key space). Its legacy keys act ONLY while the strip is visible AND
    /// PhoneController.PhoneOwnsLegacyKeys() is true — the top of UIScreenStack is the phone cluster,
    /// no other screen (map, vendor, container, recipe bench, Meta, System) is open, and no screen
    /// closed this frame (UIScreenStack.ClosedThisFrame). So Enter on the Bank / Deliveries page
    /// never fires together with the map's Enter travel, and A/D on the map never cycles tabs.
    ///
    /// Self-building fallback: when no serialized strip nodes are assigned (stripRoot / tabButtons
    /// empty) BuildRuntimeStrip() creates PHONE_Tabs (a 380 x 600 strip hung to the left of
    /// PHONE_Panel, parented under the phone panel when one exists), PHONE_Tab_1..6 (+ labels),
    /// PHONE_Tab_Hint, PHONE_Page_Products / _Deliveries / _Map / _Dealers / _Bank / _Ledger and
    /// PHONE_Bank_Feedback — legacy uGUI
    /// Text/Button/Image, built-in LegacyRuntime.ttf font, palette #14110F / #1C1815 / cream
    /// #F5F1E6 / amber #FFD27A (active tab) / hint UiKit.Muted #BEC8D8. Prefab nodes (Mika) can be bound with
    /// Wire(...) / WirePages(...) instead.
    /// </summary>
    public sealed class PhoneTabsUI : MonoBehaviour
    {
        /// <summary>UIScreenStack built-in screen id (UIScreenRules.ScreenIdFor("PhoneTabsUI")); ranks with PhoneController.ScreenIdValue ("phone") as one phone key space.</summary>
        public const string ScreenIdValue = "phone_tabs";

        private static readonly Color PhoneColor = new Color(0.07843f, 0.06667f, 0.05882f, 0.92f);   // #14110F alpha 0.92
        private static readonly Color RowColor = UiKit.Panel2;                                          // ui_kit panel-2 #1C1815 alpha 0.95
        private static readonly Color Cream = new Color(0.96078f, 0.94510f, 0.90196f, 1f);              // #F5F1E6
        private static readonly Color Amber = new Color(1f, 0.82353f, 0.47843f, 1f);                    // #FFD27A
        private static readonly Color HintColor = UiKit.Muted;                                           // #BEC8D8 (was #C2B5A4 — kit muted for contrast)
        private static readonly Color Red = UiKit.Red;                                                    // #FF9A8C (bank error feedback)
        private static readonly Color Green = UiKit.Green;                                                // #9AD6A0 (bank success feedback)

        [Header("Phone / map (optional — auto-found in the scene when empty)")]
        [SerializeField] private PhoneController phone;
        [SerializeField] private WorldMapController mapController;

        [Header("Strip nodes (PHONE_Tabs) — leave empty to build the strip in code")]
        [Tooltip("PHONE_Tabs (container of the 5 tab buttons). Empty = built at runtime when buildRuntimeStripWhenMissing is true.")]
        [SerializeField] private GameObject stripRoot;
        [SerializeField] private Button[] tabButtons = new Button[0];   // PHONE_Tab_1..5
        [SerializeField] private Text[] tabLabels = new Text[0];        // PHONE_Tab_n_Label
        [SerializeField] private Image[] tabImages = new Image[0];      // optional pill Image per tab (else the Button's Image)
        [SerializeField] private Text tabHintText;                      // PHONE_Tab_Hint

        [Header("Pages (optional prefab nodes; the runtime strip builds its own)")]
        [SerializeField] private GameObject messagesPageRoot;   // PHONE_Feed (optional — PhoneController hides its rows anyway)
        [SerializeField] private GameObject productsPageRoot;   // PHONE_Page_Products
        [SerializeField] private Text productsText;
        [SerializeField] private GameObject deliveriesPageRoot; // PHONE_Page_Deliveries
        [SerializeField] private Text deliveriesText;
        [SerializeField] private GameObject mapPageRoot;        // PHONE_Page_Map
        [SerializeField] private Text mapText;
        [SerializeField] private Button mapButton;              // PHONE_Page_Map_Open (optional)
        [SerializeField] private GameObject dealersPageRoot;    // PHONE_Page_Dealers
        [SerializeField] private Text dealersText;
        [SerializeField] private GameObject bankPageRoot;       // PHONE_Page_Bank
        [SerializeField] private Text bankText;
        [SerializeField] private Text bankFeedbackText;         // PHONE_Bank_Feedback (optional: green/red feedback; else feedback is appended to bankText)
        [SerializeField] private GameObject ledgerPageRoot;     // PHONE_Page_Ledger (Phase 2, PM T-36; read-only)
        [SerializeField] private Text ledgerText;
        [SerializeField] private GameObject businessesPageRoot; // PHONE_Page_Businesses
        [SerializeField] private Text businessesText;

        [Header("Behaviour")]
        [Tooltip("Build PHONE_Tabs + its pages in code when no serialized nodes are assigned.")]
        [SerializeField] private bool buildRuntimeStripWhenMissing = true;

        private UnityAction[] _tabActions;
        private UnityAction _mapAction;
        private bool _buttonsBound;
        private bool _runtimeBuilt;
        private bool _warned;
        private bool _phoneOpen;
        private bool _crewOpen;
        private bool _phoneResolved;
        private PhoneController _phoneFound;
        private bool _mapResolved;
        private WorldMapController _mapFound;
        private int _activeTab;
        private Font _runtimeFont;
        private string _hintValue = "";
        private string _productsValue = "";
        private string _deliveriesValue = "";
        private string _mapValue = "";
        private string _dealersValue = "";
        private readonly List<string> _dealListIds = new List<string>();
        private readonly List<int> _dealListKinds = new List<int>(); // 0 = open deal offer, 1 = open pending deal
        private int _dealSelectedIndex = -1;
        private string _lastDealLine = "";
        private string _dealError = "";
        private int _bankSelected;
        private string _bankValue = "";
        private string _ledgerValue = "";
        private string _businessesValue = "";
        private int _bizSelected;
        private string _bizFeedback = "";
        private readonly List<string> _bizSiteIds = new List<string>();
        private string _bankPageValue = "";
        private string _bankFeedbackValue = "";
        private bool _bankFeedbackError = false;

        /// <summary>True while the strip is showing on screen (phone open, crew page not covering it).</summary>
        public bool IsVisible { get; private set; }

        /// <summary>True while a non-Messages tab is active on the open phone: PhoneController hides the feed rows.</summary>
        public bool CoversFeed { get { return IsVisible && _activeTab != PhoneTabsFormat.TabMessages; } }

        /// <summary>Active tab 0..6 (0 Messages, 1 Products, 2 Deliveries, 3 Map, 4 Dealers, 5 Bank, 6 Ledger).</summary>
        public int ActiveTab { get { return _activeTab; } }

        /// <summary>Active tab word ("Messages" .. "Dealers", "Bank", "Ledger").</summary>
        public string ActiveTabName { get { return PhoneTabsFormat.TabWord(_activeTab); } }

        /// <summary>Last hint written to PHONE_Tab_Hint.</summary>
        public string HintText { get { return _hintValue; } }

        /// <summary>Last Products page body written (header + lines, or the placeholder).</summary>
        public string ProductsText { get { return _productsValue; } }

        /// <summary>Last Deliveries page body written (placeholder until Core DealRules lands).</summary>
        public string DeliveriesText { get { return _deliveriesValue; } }

        /// <summary>Last Map page body written ("Deal map — open the map screen.").</summary>
        public string MapText { get { return _mapValue; } }

        /// <summary>Last Dealers page body written (active lieutenants, or the placeholder).</summary>
        public string DealersText { get { return _dealersValue; } }

        /// <summary>True when the strip was built in code (no serialized nodes).</summary>
        public bool UsesRuntimeStrip { get { return _runtimeBuilt; } }

        /// <summary>True while a phone controller is resolved and open (read-only mirror used by tests).</summary>
        public bool PhoneOpen { get { return _phoneOpen; } }

        /// <summary>Selected row on the Deliveries list (0-based over offers first, then open pending deals; -1 when the list is empty).</summary>
        public int DealSelection { get { return _dealSelectedIndex; } }

        /// <summary>Rows on the Deliveries list: every open DealOffer, then every open PendingDeal.</summary>
        public int DealRowCount { get { return _dealListIds.Count; } }

        /// <summary>Offer id or pending-deal id of the Deliveries selection ("" when nothing is selected).</summary>
        public string SelectedDealId
        {
            get { return _dealSelectedIndex >= 0 && _dealSelectedIndex < _dealListIds.Count ? _dealListIds[_dealSelectedIndex] : ""; }
        }

        /// <summary>True when the Deliveries selection is an open DealOffer (Enter = Accept, D/Del = Decline).</summary>
        public bool IsOfferSelected
        {
            get { return _dealSelectedIndex >= 0 && _dealSelectedIndex < _dealListKinds.Count && _dealListKinds[_dealSelectedIndex] == 0; }
        }

        /// <summary>True when the Deliveries selection is an open PendingDeal (Enter = Complete).</summary>
        public bool IsDealSelected
        {
            get { return _dealSelectedIndex >= 0 && _dealSelectedIndex < _dealListKinds.Count && _dealListKinds[_dealSelectedIndex] == 1; }
        }

        /// <summary>Last refusal on the Deliveries page (Core error through WarRoomFormat.ErrorLine; "" when clean).</summary>
        public string DealError { get { return _dealError; } }

        /// <summary>"Last: sold 3 Sealed Packs — $81 + $8 curfew + 1 courtesy" from the last completed deal ("" before one).</summary>
        public string LastDealLine { get { return _lastDealLine; } }

        /// <summary>Last Bank page body written (full text, feedback line included; see BankFeedback for the coloured node).</summary>
        public string BankText { get { return _bankValue; } }

        /// <summary>Last Bank feedback line ("Deposited $100" / "Not enough clean cash." / Core error); "" when clean.</summary>
        public string BankFeedback { get { return _bankFeedbackValue; } }

        /// <summary>True when the Bank feedback line is an error (red); false for success (green).</summary>
        public bool BankFeedbackIsError { get { return _bankFeedbackError; } }

        /// <summary>Selected Bank row 0..3 (0 Deposit $100, 1 Withdraw $100, 2 Deposit all, 3 Withdraw all).</summary>
        public int BankSelection { get { return _bankSelected; } }

        /// <summary>Last Ledger page body written (cash line, tribute countdown, today's ledger; or "The ledger is not open yet.").</summary>
        public string LedgerText { get { return _ledgerValue; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            GameEvents.OnStateReplaced -= HandleDataChanged;
            GameEvents.OnTimeChanged -= HandleTimeChanged;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            GameEvents.OnCashChanged -= HandleCashChanged;
            GameEvents.OnBottlesChanged -= HandleBottlesChanged;
            GameEvents.OnStateReplaced += HandleDataChanged;
            GameEvents.OnTimeChanged += HandleTimeChanged;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            GameEvents.OnCashChanged += HandleCashChanged;
            GameEvents.OnBottlesChanged += HandleBottlesChanged;
            SyncFromPhone();
            if (IsVisible) Refresh();
        }

        private void Start()
        {
            WarnMissingRefsOnce();
            SyncFromPhone();
            EnsureStrip();
            Refresh();
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleDataChanged;
            GameEvents.OnTimeChanged -= HandleTimeChanged;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            GameEvents.OnCashChanged -= HandleCashChanged;
            GameEvents.OnBottlesChanged -= HandleBottlesChanged;
            UnbindButtons();
            IsVisible = false;
            if (stripRoot != null) SetActiveSafe(stripRoot, false);
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            // Legacy Input Manager enabled (Active Input Handling = Old or Both). Under New-only
            // this is compiled out: use SetTab / NextTab / OpenMap from buttons or code.
            // Tab (phone toggle) and C (crew page) stay PhoneController's keys.
            // Ada UI/UX audit M-2: the tabs are part of the phone screen and read legacy keys only
            // while the phone cluster owns the top of UIScreenStack — the map, a vendor/container/
            // recipe panel or any Meta/System screen on top takes the keys away, and the frame a
            // screen closed never re-handles the key (ClosedThisFrame inside PhoneOwnsLegacyKeys).
            if (IsVisible && PhoneController.PhoneOwnsLegacyKeys())
            {
                // Digits 1-6 jump to a tab on every tab.
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) { SetTab(0); return; }
                if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) { SetTab(1); return; }
                if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) { SetTab(2); return; }
                if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) { SetTab(3); return; }
                if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) { SetTab(4); return; }
                if (Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6)) { SetTab(5); return; }
                if (Input.GetKeyDown(KeyCode.Alpha7) || Input.GetKeyDown(KeyCode.Keypad7)) { SetTab(6); return; }
                if (Input.GetKeyDown(KeyCode.Alpha8) || Input.GetKeyDown(KeyCode.Keypad8)) { SetTab(7); return; }
                if (_activeTab == PhoneTabsFormat.TabBusinesses)
                {
                    if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { MoveBusinessSelection(-1); return; }
                    if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { MoveBusinessSelection(1); return; }
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) { ActOnSelectedBusiness(); return; }
                    if (Input.GetKeyDown(KeyCode.U)) { UpgradeSelectedBusinessLab(); return; }
                    if (Input.GetKeyDown(KeyCode.C)) { CollectAllCityBusinesses(); return; }
                    if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.E)) { NextTab(1); return; }
                    if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.Q)) { NextTab(-1); return; }
                    return;
                }
                if (_activeTab == PhoneTabsFormat.TabDeliveries)
                {
                    // Deliveries page: W/S (or Up/Down) selects a row, Enter accepts an offer / completes a deal,
                    // D or Del declines a selected offer (D with no offer selected still cycles to the next tab).
                    if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { MoveDealSelection(-1); return; }
                    if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { MoveDealSelection(1); return; }
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) { ActOnSelectedDeal(); return; }
                    if (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace)) { DeclineSelectedOffer(); return; }
                    if (Input.GetKeyDown(KeyCode.D) && IsOfferSelected) { DeclineSelectedOffer(); return; }
                    if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.E)) { NextTab(1); return; }
                    if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.Q)) { NextTab(-1); return; }
                    return;
                }
                if (_activeTab == PhoneTabsFormat.TabBank)
                {
                    // Bank page: W/S (or Up/Down) selects a row; Enter/Space confirms it; A/D cycle tabs.
                    if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { MoveBankSelection(-1); return; }
                    if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { MoveBankSelection(1); return; }
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) { ActOnSelectedBankRow(); return; }
                    if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.E)) { NextTab(1); return; }
                    if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.Q)) { NextTab(-1); return; }
                    return;
                }
                if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.Q)) { NextTab(-1); return; }
                if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.E)) { NextTab(1); return; }
                if (_activeTab == PhoneTabsFormat.TabMap && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) { OpenMap(); return; }
            }
#endif
            SyncFromPhone();
        }

        private void HandleDataChanged()
        {
            _lastDealLine = "";
            _dealError = "";
            _dealSelectedIndex = 0;
            _bankFeedbackValue = "";
            _bankFeedbackError = false;
            _bankSelected = 0;
            if (IsVisible) Refresh();
        }

        private void HandleCashChanged(int cleanCash, int dirtyCash)
        {
            if (IsVisible) Refresh();
        }

        private void HandleBottlesChanged(int carriedBottles, int crateBottles)
        {
            if (IsVisible) Refresh();
        }

        private void HandleTimeChanged(long tick)
        {
            if (IsVisible) Refresh();
        }

        private void HandleWorldEvent(WorldEvent evt)
        {
            if (IsVisible) Refresh();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Called by PhoneController whenever the phone opens/closes or the crew page toggles.
        /// Updates the strip visibility (open and not crew page) and refreshes the active page.
        /// </summary>
        public void NotifyPhoneStateChanged(bool phoneOpen, bool crewOpen)
        {
            _phoneOpen = phoneOpen;
            _crewOpen = crewOpen;
            EnsureStrip();
            Refresh();
        }

        /// <summary>Reads phone.IsOpen / phone.IsCrewPageOpen and applies them when they changed (Update fallback).</summary>
        public void SyncFromPhone()
        {
            PhoneController p = ResolvePhone();
            bool open = p != null && p.IsOpen;
            bool crew = p != null && p.IsCrewPageOpen;
            if (open == _phoneOpen && crew == _crewOpen) return;
            _phoneOpen = open;
            _crewOpen = crew;
            EnsureStrip();
            Refresh();
        }

        /// <summary>Switches to tab `index` (0..4, clamped): 0 Messages, 1 Products, 2 Deliveries, 3 Map, 4 Dealers.</summary>
        public void SetTab(int index)
        {
            int tab = index < 0 ? 0 : (index >= PhoneTabsFormat.TabCount ? PhoneTabsFormat.TabCount - 1 : index);
            if (tab != _activeTab) { _dealError = ""; _bankFeedbackValue = ""; }
            _activeTab = tab;
            Refresh();
            NotifyFeedCover();
        }

        /// <summary>Moves the active tab by delta with wrap-around (A/D · Q/E).</summary>
        public void NextTab(int delta)
        {
            int next = PhoneTabsFormat.NextTab(_activeTab, delta);
            if (next != _activeTab) { _dealError = ""; _bankFeedbackValue = ""; }
            _activeTab = next;
            Refresh();
            NotifyFeedCover();
        }

        // ------------------------------------------------------------------ Bank actions (bank / map update)

        /// <summary>Moves the Bank row selection by delta with wrap-around (W/S or Up/Down); clears the feedback line.</summary>
        public void MoveBankSelection(int delta)
        {
            int next = ((_bankSelected + delta) % PhoneTabsFormat.BankRowCount + PhoneTabsFormat.BankRowCount) % PhoneTabsFormat.BankRowCount;
            if (next != _bankSelected)
            {
                _bankSelected = next;
                _bankFeedbackValue = "";
                _bankFeedbackError = false;
            }
            if (IsVisible) Refresh();
        }

        /// <summary>Selects Bank row `index` (clamped to 0..3); clears the feedback line when the row changes.</summary>
        public void SelectBankRow(int index)
        {
            int max = PhoneTabsFormat.BankRowCount - 1;
            int next = index < 0 ? 0 : (index > max ? max : index);
            if (next != _bankSelected)
            {
                _bankSelected = next;
                _bankFeedbackValue = "";
                _bankFeedbackError = false;
            }
            if (IsVisible) Refresh();
        }

        /// <summary>
        /// Enter on the Bank tab: runs the selected row — 0 Deposit $100, 1 Withdraw $100,
        /// 2 Deposit all (clean cash), 3 Withdraw all (bank balance). Returns true when the Core
        /// call succeeded.
        /// </summary>
        public bool ActOnSelectedBankRow()
        {
            switch (_bankSelected)
            {
                case PhoneTabsFormat.BankRowDeposit: return BankDeposit(PhoneTabsFormat.BankQuickAmount);
                case PhoneTabsFormat.BankRowWithdraw: return BankWithdraw(PhoneTabsFormat.BankQuickAmount);
                case PhoneTabsFormat.BankRowDepositAll: return DepositAll();
                case PhoneTabsFormat.BankRowWithdrawAll: return WithdrawAll();
                default: return false;
            }
        }

        /// <summary>
        /// Deposit `amount` clean cash into the bank: refuses "Not enough clean cash." before
        /// Core when cleanCash &lt; amount, else GameManager.TryBankDeposit(amount). Success
        /// feedback "Deposited $X" (green); a Core refusal lands in the feedback line (red,
        /// WarRoomFormat.ErrorLine).
        /// </summary>
        public bool BankDeposit(int amount)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null)
                return SetBankFeedback(PhoneTabsFormat.BankUnavailableLine, true, false);
            if (amount <= 0) return SetBankFeedback("Deposit amount must be at least $1.", true, false);
            if (gm.State.player.cleanCash < amount)
                return SetBankFeedback(PhoneTabsFormat.NotEnoughCleanLine, true, false);
            CoreResult result = gm.TryBankDeposit(amount);
            if (!result.success)
            {
                string error = WarRoomFormat.ErrorLine(result.error);
                return SetBankFeedback(error.Length > 0 ? error : "Deposit failed.", true, false);
            }
            return SetBankFeedback(PhoneTabsFormat.BankDepositedLine(amount), false, true);
        }

        /// <summary>
        /// Withdraw `amount` from the bank: refuses "Not enough in the bank." when the balance is
        /// short, else GameManager.TryBankWithdraw(amount). Success feedback "Withdrew $X" (green).
        /// </summary>
        public bool BankWithdraw(int amount)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null)
                return SetBankFeedback(PhoneTabsFormat.BankUnavailableLine, true, false);
            if (amount <= 0) return SetBankFeedback("Withdraw amount must be at least $1.", true, false);
            if (gm.BankBalance < amount)
                return SetBankFeedback(PhoneTabsFormat.NotEnoughBankLine, true, false);
            CoreResult result = gm.TryBankWithdraw(amount);
            if (!result.success)
            {
                string error = WarRoomFormat.ErrorLine(result.error);
                return SetBankFeedback(error.Length > 0 ? error : "Withdrawal failed.", true, false);
            }
            return SetBankFeedback(PhoneTabsFormat.BankWithdrewLine(amount), false, true);
        }

        /// <summary>Deposits the whole clean-cash balance ("Deposit all"). Nothing to deposit -> "Not enough clean cash."</summary>
        public bool DepositAll()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null)
                return SetBankFeedback(PhoneTabsFormat.BankUnavailableLine, true, false);
            int amount = gm.State.player.cleanCash;
            if (amount <= 0) return SetBankFeedback(PhoneTabsFormat.NotEnoughCleanLine, true, false);
            return BankDeposit(amount);
        }

        /// <summary>Withdraws the whole bank balance ("Withdraw all"). Empty bank -> "Not enough in the bank."</summary>
        public bool WithdrawAll()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null)
                return SetBankFeedback(PhoneTabsFormat.BankUnavailableLine, true, false);
            int amount = gm.BankBalance;
            if (amount <= 0) return SetBankFeedback(PhoneTabsFormat.NotEnoughBankLine, true, false);
            return BankWithdraw(amount);
        }

        private bool SetBankFeedback(string message, bool isError, bool success)
        {
            _bankFeedbackValue = message ?? "";
            _bankFeedbackError = isError;
            if (IsVisible) Refresh();
            return success;
        }

        // ------------------------------------------------------------------ Deliveries actions (Wave B deals)

        /// <summary>Moves the Deliveries selection by delta with wrap-around (W/S or Up/Down).</summary>
        public void MoveDealSelection(int delta)
        {
            RefreshDealList(GameManager.Instance);
            int count = _dealListIds.Count;
            if (count <= 0) { _dealSelectedIndex = -1; Refresh(); return; }
            if (_dealSelectedIndex < 0) _dealSelectedIndex = 0;
            else _dealSelectedIndex = Wrap(_dealSelectedIndex + delta, count);
            Refresh();
        }

        /// <summary>Selects a Deliveries row by index (clamped); -1 selects nothing.</summary>
        public void SelectDeal(int index)
        {
            RefreshDealList(GameManager.Instance);
            int count = _dealListIds.Count;
            if (count <= 0) _dealSelectedIndex = -1;
            else if (index < 0) _dealSelectedIndex = 0;
            else _dealSelectedIndex = index >= count ? count - 1 : index;
            Refresh();
        }

        /// <summary>
        /// Enter on an open offer: GameManager.TryAcceptDeal(offerId) — the offer becomes an open
        /// PendingDeal (deadline = now + dealDeadlineTicks) and the selection moves to it. Core
        /// refusals (unknown / expired offer) land in DealError.
        /// </summary>
        public bool AcceptSelectedOffer()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null)
            {
                _dealError = WarRoomFormat.ErrorLine("no active game");
                Refresh();
                return false;
            }
            RefreshDealList(gm);
            if (!IsOfferSelected)
            {
                _dealError = "";
                Refresh();
                return false;
            }
            string offerId = _dealListIds[_dealSelectedIndex];
            CoreResult result = gm.TryAcceptDeal(offerId);
            if (!result.success)
            {
                _dealError = WarRoomFormat.ErrorLine(result.error);
                Refresh();
                return false;
            }
            _dealError = "";
            string newDealId = NewestDealIdForOffer(gm, offerId);
            RefreshDealList(gm);
            int index = newDealId.Length > 0 ? _dealListIds.IndexOf(newDealId) : -1;
            if (index >= 0) _dealSelectedIndex = index;
            Refresh();
            return true;
        }

        /// <summary>D / Del on a selected open offer: GameManager.TryDeclineDeal(offerId). No-op (false) when a pending deal is selected.</summary>
        public bool DeclineSelectedOffer()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null) return false;
            RefreshDealList(gm);
            if (!IsOfferSelected) return false;
            string offerId = _dealListIds[_dealSelectedIndex];
            CoreResult result = gm.TryDeclineDeal(offerId);
            if (!result.success)
            {
                _dealError = WarRoomFormat.ErrorLine(result.error);
                Refresh();
                return false;
            }
            _dealError = "";
            RefreshDealList(gm);
            Refresh();
            return true;
        }

        /// <summary>
        /// Enter on an open pending deal: GameManager.TryCompleteDeal(dealId). On success the
        /// dirty pay (incl. curfew bonus when in Curfew), courtesy units and any errors are shown
        /// on the page ("Last: sold …"); Core refusals (not open / deadline passed / not enough
        /// carried) land in DealError.
        /// </summary>
        public bool CompleteSelectedDeal()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null)
            {
                _dealError = WarRoomFormat.ErrorLine("no active game");
                Refresh();
                return false;
            }
            RefreshDealList(gm);
            if (!IsDealSelected)
            {
                _dealError = "";
                Refresh();
                return false;
            }
            string dealId = _dealListIds[_dealSelectedIndex];
            PendingDeal deal = gm.FindPendingDeal(dealId);
            string productName = ProductNameOf(gm, deal != null ? deal.productId : "");
            DealCompleteResult result = gm.TryCompleteDeal(dealId);
            if (result == null || !result.success)
            {
                _dealError = WarRoomFormat.ErrorLine(result != null && !string.IsNullOrEmpty(result.error) ? result.error : "deal could not be completed");
                Refresh();
                return false;
            }
            _dealError = "";
            int soldQty = result.paidUnits - result.courtesyUnits;
            if (soldQty < 0) soldQty = 0;
            int basePaid = result.paid - result.curfewBonus;
            if (basePaid < 0) basePaid = 0;
            _lastDealLine = PhoneTabsFormat.LastDealLine(soldQty, productName, basePaid, result.curfewBonus, result.courtesyUnits);
            RefreshDealList(gm);
            Refresh();
            return true;
        }

        /// <summary>Enter on the Deliveries list: accepts the selected offer, or completes the selected pending deal.</summary>
        public bool ActOnSelectedDeal()
        {
            RefreshDealList(GameManager.Instance);
            if (IsOfferSelected) return AcceptSelectedOffer();
            if (IsDealSelected) return CompleteSelectedDeal();
            return false;
        }

        private void RefreshDealList(GameManager gm)
        {
            _dealListIds.Clear();
            _dealListKinds.Clear();
            if (gm != null && gm.State != null && gm.State.player != null && gm.Catalog != null)
            {
                IReadOnlyList<DealOffer> offers = gm.DealOffers;
                if (offers != null)
                {
                    for (int i = 0; i < offers.Count; i++)
                    {
                        DealOffer o = offers[i];
                        if (o == null) continue;
                        _dealListIds.Add(o.id ?? "");
                        _dealListKinds.Add(0);
                    }
                }
                IReadOnlyList<PendingDeal> deals = gm.PendingDeals;
                if (deals != null)
                {
                    for (int i = 0; i < deals.Count; i++)
                    {
                        PendingDeal d = deals[i];
                        if (d == null || d.status != DealStatuses.Open) continue;
                        _dealListIds.Add(d.id ?? "");
                        _dealListKinds.Add(1);
                    }
                }
            }
            int count = _dealListIds.Count;
            if (count <= 0) _dealSelectedIndex = -1;
            else if (_dealSelectedIndex < 0) _dealSelectedIndex = 0;
            else if (_dealSelectedIndex >= count) _dealSelectedIndex = count - 1;
        }

        private static string NewestDealIdForOffer(GameManager gm, string offerId)
        {
            if (gm == null || string.IsNullOrEmpty(offerId)) return "";
            IReadOnlyList<PendingDeal> deals = gm.PendingDeals;
            if (deals == null) return "";
            for (int i = deals.Count - 1; i >= 0; i--)
            {
                PendingDeal d = deals[i];
                if (d != null && d.offerId == offerId && d.status == DealStatuses.Open) return d.id ?? "";
            }
            return "";
        }

        /// <summary>
        /// Map tab action: closes the phone (when open), then opens/focuses the scene's
        /// WorldMapController. Returns false (page stays on the "Deal map — open the map screen."
        /// line) when no WorldMapController exists.
        /// </summary>
        public bool OpenMap()
        {
            WorldMapController map = ResolveMap();
            if (map == null)
            {
                Refresh();
                return false;
            }
            PhoneController p = ResolvePhone();
            if (p != null && p.IsOpen) p.Close();
            map.Open();
            return true;
        }

        /// <summary>Recomputes the tab labels, hint and every page body and applies the visible state.</summary>
        public void Refresh()
        {
            EnsureStrip();
            bool visible = _phoneOpen && !_crewOpen;
            IsVisible = visible;
            ComputePages();

            if (stripRoot != null)
            {
                if (visible) UiTransition.Activate(stripRoot);
                else UiTransition.Deactivate(stripRoot);
            }

            for (int i = 0; i < PhoneTabsFormat.TabCount; i++)
            {
                bool active = visible && i == _activeTab;
                Text label = Get(tabLabels, i);
                SetText(label, PhoneTabsFormat.TabLabel(i, i == _activeTab));
                // ui_kit pill tabs: active = amber fill + dark ink text, others = panel-2 + cream.
                if (label != null) label.color = active ? UiKit.Ink : Cream;
                Image tabImg = TabImage(i);
                if (tabImg != null) UiKit.Style(tabImg, UiKit.Pill(), active ? Amber : RowColor, true);
            }

            _hintValue = PhoneTabsFormat.TabHint(_activeTab);
            SetText(tabHintText, _hintValue);

            SetText(productsText, _productsValue);
            SetText(deliveriesText, _deliveriesValue);
            SetText(mapText, _mapValue);
            SetText(dealersText, _dealersValue);
            // Bank: with a dedicated feedback node the page body drops the feedback line and the
            // node shows it green (success) / red (error); without one the page text carries it.
            SetText(ledgerText, _ledgerValue);
            SetText(businessesText, _businessesValue);
            SetText(bankText, bankFeedbackText != null ? _bankPageValue : _bankValue);
            if (bankFeedbackText != null)
            {
                SetText(bankFeedbackText, _bankFeedbackValue);
                bankFeedbackText.color = _bankFeedbackError ? Red : Green;
                SetActiveSafe(bankFeedbackText.gameObject, visible && _activeTab == PhoneTabsFormat.TabBank && _bankFeedbackValue.Length > 0);
            }

            SetPageVisible(messagesPageRoot, null, visible && _activeTab == PhoneTabsFormat.TabMessages);
            SetPageVisible(productsPageRoot, productsText, visible && _activeTab == PhoneTabsFormat.TabProducts);
            SetPageVisible(deliveriesPageRoot, deliveriesText, visible && _activeTab == PhoneTabsFormat.TabDeliveries);
            SetPageVisible(mapPageRoot, mapText, visible && _activeTab == PhoneTabsFormat.TabMap);
            SetPageVisible(dealersPageRoot, dealersText, visible && _activeTab == PhoneTabsFormat.TabDealers);
            SetPageVisible(bankPageRoot, bankText, visible && _activeTab == PhoneTabsFormat.TabBank);
            SetPageVisible(ledgerPageRoot, ledgerText, visible && _activeTab == PhoneTabsFormat.TabLedger);
            SetPageVisible(businessesPageRoot, businessesText, visible && _activeTab == PhoneTabsFormat.TabBusinesses);
            if (mapButton != null) mapButton.interactable = visible && _activeTab == PhoneTabsFormat.TabMap && ResolveMap() != null;
        }

        // ------------------------------------------------------------------ wiring (prefab builder / tests)

        /// <summary>Binds the strip nodes: PHONE_Tabs root, its 5 tab buttons + labels, PHONE_Tab_Hint.</summary>
        public void Wire(PhoneController phoneController, WorldMapController map, GameObject strip, Button[] buttons, Text[] labels, Text hint)
        {
            phone = phoneController;
            mapController = map;
            _phoneResolved = false;
            _phoneFound = null;
            _mapResolved = false;
            _mapFound = null;
            stripRoot = strip;
            tabButtons = buttons ?? new Button[0];
            tabLabels = labels ?? new Text[0];
            tabImages = new Image[0];
            tabHintText = hint;
            BindButtons();
            if (!IsVisible && stripRoot != null) SetActiveSafe(stripRoot, false);
        }

        /// <summary>Binds the original four page nodes (and the optional PHONE_Feed root + Map "Open map" button). Bank + Ledger stay runtime-built / unwired.</summary>
        public void WirePages(GameObject messagesRoot, GameObject productsRoot, Text products, GameObject deliveriesRoot, Text deliveries,
            GameObject mapRoot, Text map, Button mapOpen, GameObject dealersRoot, Text dealers)
        {
            WirePages(messagesRoot, productsRoot, products, deliveriesRoot, deliveries, mapRoot, map, mapOpen, dealersRoot, dealers, null, null, null, null, null);
        }

        /// <summary>Binds six page nodes (adds PHONE_Page_Bank + its optional green/red PHONE_Bank_Feedback text). Ledger stays runtime-built / unwired.</summary>
        public void WirePages(GameObject messagesRoot, GameObject productsRoot, Text products, GameObject deliveriesRoot, Text deliveries,
            GameObject mapRoot, Text map, Button mapOpen, GameObject dealersRoot, Text dealers,
            GameObject bankRoot, Text bank, Text bankFeedback)
        {
            WirePages(messagesRoot, productsRoot, products, deliveriesRoot, deliveries, mapRoot, map, mapOpen, dealersRoot, dealers,
                bankRoot, bank, bankFeedback, null, null);
        }

        /// <summary>Binds all seven page nodes (adds PHONE_Page_Ledger, the read-only money page).</summary>
        public void WirePages(GameObject messagesRoot, GameObject productsRoot, Text products, GameObject deliveriesRoot, Text deliveries,
            GameObject mapRoot, Text map, Button mapOpen, GameObject dealersRoot, Text dealers,
            GameObject bankRoot, Text bank, Text bankFeedback, GameObject ledgerRoot, Text ledger)
        {
            messagesPageRoot = messagesRoot;
            productsPageRoot = productsRoot;
            productsText = products;
            deliveriesPageRoot = deliveriesRoot;
            deliveriesText = deliveries;
            mapPageRoot = mapRoot;
            mapText = map;
            mapButton = mapOpen;
            dealersPageRoot = dealersRoot;
            dealersText = dealers;
            bankPageRoot = bankRoot;
            bankText = bank;
            bankFeedbackText = bankFeedback;
            ledgerPageRoot = ledgerRoot;
            ledgerText = ledger;
            BindButtons();
        }

        /// <summary>Binds the Bank page nodes only (PHONE_Page_Bank text + optional PHONE_Bank_Feedback).</summary>
        public void WireBank(GameObject bankRoot, Text bank, Text bankFeedback)
        {
            bankPageRoot = bankRoot;
            bankText = bank;
            bankFeedbackText = bankFeedback;
        }

        /// <summary>Binds the Ledger page nodes only (PHONE_Page_Ledger text). Hides a runtime-built ledger node when replaced.</summary>
        public void WireLedger(GameObject ledgerRoot, Text ledger)
        {
            if (ledger != null && ledgerText != null && ledgerText != ledger && ledgerText.gameObject != null)
                SetActiveSafe(ledgerText.gameObject, false);
            ledgerPageRoot = ledgerRoot;
            ledgerText = ledger;
        }

        /// <summary>Test / builder seam: mark the strip as externally supplied (turns the runtime build off).</summary>
        public void UseWiredStrip()
        {
            _runtimeBuilt = false;
        }

        // ------------------------------------------------------------------ runtime-built fallback strip

        /// <summary>
        /// Builds PHONE_Tabs in code (idempotent): a 380 x 520 strip hung to the left of the phone
        /// panel (parented under the phone panel when one exists, else under `parent` / this
        /// transform): Image #14110F alpha 0.92; PHONE_Tab_1..5 (Button + Image #1C1815 + label
        /// PHONE_Tab_n_Label), PHONE_Tab_Hint, PHONE_Page_Products / _Deliveries / _Map / _Dealers.
        /// Fills the serialized fields so Refresh()/BindButtons work exactly as with a prefab.
        /// </summary>
        public void BuildRuntimeStrip(Transform parent)
        {
            if (_runtimeBuilt && stripRoot != null) return;
            PhoneController p = ResolvePhone();
            Transform root = parent;
            if (root == null && p != null && p.PanelRoot != null) root = p.PanelRoot.transform;
            if (root == null) root = transform;
            _runtimeFont = LoadBuiltinFont();

            GameObject tabs = NewUiObject("PHONE_Tabs", root);
            RectTransform trt = RectOf(tabs);
            // 8 tabs x 42 px + hint + page well (210) + bank feedback line: 380 x 650.
            Place(trt, 0.5f, 0.5f, 1f, 0.5f, -400f, 0f, 380f, 650f);
            Image timg = tabs.AddComponent<Image>();
            UiKit.Style(timg, UiKit.Round16(), PhoneColor, true);
            stripRoot = tabs;
            UiKit.EnsureMask(tabs); // phone card clips tab/page text to the strip rect
            // ui_kit outline frame (ui_outline_16) inset 6 px, first child of the strip so it sits under the tabs.
            UiKit.MakeImage(tabs.transform, "PHONE_Tabs_Frame", UiKit.Outline16(), UiKit.Line,
                Vector2.zero, new Vector2(1f, 1f), new Vector2(6f, 6f), new Vector2(-6f, -6f), false);

            tabButtons = new Button[PhoneTabsFormat.TabCount];
            tabLabels = new Text[PhoneTabsFormat.TabCount];
            tabImages = new Image[PhoneTabsFormat.TabCount];
            for (int i = 0; i < PhoneTabsFormat.TabCount; i++)
            {
                GameObject go = NewUiObject(PhoneTabsFormat.TabNodeName(i), tabs.transform);
                RectTransform rt = RectOf(go);
                Place(rt, 0f, 1f, 0f, 1f, 10f, -10f - i * 42f, 360f, 38f);
                Image img = go.AddComponent<Image>();
                UiKit.Style(img, UiKit.Pill(), RowColor, true);
                tabImages[i] = img;
                Button btn = go.AddComponent<Button>();
                Text label = CreateText(go.transform, PhoneTabsFormat.TabLabelNodeName(i), PhoneTabsFormat.TabNames[i], 20, Cream, false, TextAnchor.MiddleLeft, 12f);
                tabButtons[i] = btn;
                tabLabels[i] = label;
            }

            tabHintText = CreateText(tabs.transform, "PHONE_Tab_Hint", PhoneTabsFormat.NavHint, 16, HintColor, false, TextAnchor.UpperLeft, 0f);
            Place(RectOf(tabHintText.gameObject), 0f, 1f, 0f, 1f, 10f, -350f, 360f, 38f);

            productsText = CreatePage(tabs.transform, "PHONE_Page_Products");
            productsPageRoot = productsText.gameObject;
            deliveriesText = CreatePage(tabs.transform, "PHONE_Page_Deliveries");
            deliveriesPageRoot = deliveriesText.gameObject;
            mapText = CreatePage(tabs.transform, "PHONE_Page_Map");
            mapPageRoot = mapText.gameObject;
            dealersText = CreatePage(tabs.transform, "PHONE_Page_Dealers");
            dealersPageRoot = dealersText.gameObject;
            bankText = CreatePage(tabs.transform, "PHONE_Page_Bank");
            bankPageRoot = bankText.gameObject;
            ledgerText = CreatePage(tabs.transform, "PHONE_Page_Ledger");
            ledgerPageRoot = ledgerText.gameObject;
            businessesText = CreatePage(tabs.transform, "PHONE_Page_Businesses");
            businessesPageRoot = businessesText.gameObject;
            bankFeedbackText = CreateText(tabs.transform, "PHONE_Bank_Feedback", "", 17, Green, false, TextAnchor.UpperLeft, 10f);
            Place(RectOf(bankFeedbackText.gameObject), 0f, 1f, 0f, 1f, 10f, -606f, 360f, 24f);
            SetActiveSafe(bankFeedbackText.gameObject, false);

            _runtimeBuilt = true;
            BindButtons();
            SetActiveSafe(stripRoot, false);
        }

        private Image TabImage(int i)
        {
            if (tabImages != null && i >= 0 && i < tabImages.Length && tabImages[i] != null) return tabImages[i];
            Button b = Get(tabButtons, i);
            return b != null ? b.GetComponent<Image>() : null;
        }

        private Text CreatePage(Transform parent, string name)
        {
            Text text = CreateText(parent, name, "", 18, Cream, false, TextAnchor.UpperLeft, 10f);
            RectTransform rt = RectOf(text.gameObject);
            Place(rt, 0f, 1f, 0f, 1f, 10f, -390f, 360f, 210f);
            return text;
        }

        private Text CreateText(Transform parent, string name, string content, int fontSize, Color color, bool bold, TextAnchor alignment, float insetLeft)
        {
            GameObject go = NewUiObject(name, parent);
            Text text = go.AddComponent<Text>();
            if (_runtimeFont != null) text.font = _runtimeFont;
            text.fontSize = fontSize;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.alignment = alignment;
            text.color = color;
            text.text = content ?? "";
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            if (insetLeft != 0f)
            {
                RectTransform rt = RectOf(go);
                Place(rt, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
                Stretch(rt, insetLeft, 4f, 8f, 4f);
            }
            return text;
        }

        private static Font LoadBuiltinFont()
        {
            Font font = null;
            try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch (Exception) { font = null; }
            if (font != null) return font;
            try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
            catch (Exception) { font = null; }
            return font;
        }

        private static GameObject NewUiObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            Transform t = go.transform;
            if (t != null && parent != null) t.SetParent(parent, false);
            return go;
        }

        private static RectTransform RectOf(GameObject go)
        {
            if (go == null) return null;
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt != null) return rt;
            Transform t = go.transform;
            return t as RectTransform;
        }

        private static void Stretch(RectTransform rt, float left, float top, float right, float bottom)
        {
            if (rt == null) return;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void Place(RectTransform rt, float ax, float ay, float px, float py, float x, float y, float w, float h)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(ax, ay);
            rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(px, py);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // ------------------------------------------------------------------ pages

        private void ComputePages()
        {
            GameManager gm = GameManager.Instance;
            bool hasGame = gm != null && gm.State != null && gm.Catalog != null && gm.State.player != null;
            RefreshDealList(hasGame ? gm : null);

            // Products: catalog products, base value, the player's stack (current-city crate + carried bottles) and the market tag.
            if (hasGame && gm.Catalog.products != null && gm.Catalog.products.Count > 0)
            {
                List<string> lines = new List<string>();
                int totalStack = 0;
                string cityId = gm.State.player.currentCityId ?? "";
                CityState city = gm.State.FindCity(cityId);
                List<BottleStock> crate = city != null ? city.crate : null;
                List<BottleStock> carried = gm.State.player.bottles;
                for (int i = 0; i < gm.Catalog.products.Count; i++)
                {
                    ProductData product = gm.Catalog.products[i];
                    if (product == null) continue;
                    int stack = StackOf(crate, product.id) + StackOf(carried, product.id);
                    totalStack += stack;
                    string name = !string.IsNullOrEmpty(product.displayName) ? product.displayName : (product.id ?? "");
                    float modifier = gm.MarketModifier(cityId, product.id);
                    lines.Add(PhoneTabsFormat.ProductLine(name, product.baseValue, stack, modifier));
                }
                _productsValue = PhoneTabsFormat.ProductsText(lines, totalStack);
            }
            else
            {
                _productsValue = PhoneTabsFormat.ProductsEmptyLine;
            }

            ComputeDeliveries(gm, hasGame);
            ComputeBank(gm, hasGame);
            ComputeLedger(gm, hasGame);

            // Map: delegates to the WorldMapController screen.
            _mapValue = PhoneTabsFormat.MapText();

            // Dealers: the active lieutenants as "Name · Archetype" (Core roster, read-only), then regulars (Wave B).
            List<string> dealerLines = new List<string>();
            List<string> regularLines = new List<string>();
            if (hasGame)
            {
                if (gm.State.player.lieutenants != null)
                {
                    for (int i = 0; i < gm.State.player.lieutenants.Count; i++)
                    {
                        LieutenantState lt = gm.State.player.lieutenants[i];
                        if (lt == null || lt.status != LieutenantStatuses.Active) continue;
                        string name = !string.IsNullOrEmpty(lt.name) ? lt.name : (lt.id ?? "");
                        string archetype = WarRoomFormat.ArchetypeName(lt.archetypeId);
                        string line = PhoneTabsFormat.DealerLine(name, archetype);
                        if (line.Length > 0) dealerLines.Add(line);
                    }
                }
                IReadOnlyList<RegularState> regulars = gm.Regulars;
                if (regulars != null)
                {
                    for (int i = 0; i < regulars.Count; i++)
                    {
                        RegularState regular = regulars[i];
                        if (regular == null) continue;
                        string line = PhoneTabsFormat.RegularLine(regular.displayName, gm.CityName(regular.cityId),
                            ProductNameOf(gm, regular.favouriteProductId), regular.dependence, regular.demanding);
                        if (line.Length > 0) regularLines.Add(line);
                    }
                }
            }
            // Staff (Wave C): active staff members as name · role · site/city · $wage/day · status.
            List<string> staffLines = new List<string>();
            if (hasGame)
            {
                IReadOnlyList<StaffMember> staff = gm.Staff;
                if (staff != null)
                {
                    for (int i = 0; i < staff.Count; i++)
                    {
                        StaffMember m = staff[i];
                        if (m == null || !m.active) continue;
                        string display = !string.IsNullOrEmpty(m.displayName) ? m.displayName : (m.id ?? "");
                        string line = PhoneTabsFormat.StaffLine(display, PhoneTabsFormat.StaffRoleWord(m.role), gm.CityName(m.cityId),
                            m.wagePerDay, PhoneTabsFormat.StaffStatusWord(m.active, m.inactiveUntilTick, gm.State.tickIndex));
                        if (line.Length > 0) staffLines.Add(line);
                    }
                }
            }
            string dealersBlock = PhoneTabsFormat.DealersText(dealerLines);
            string staffBlock = PhoneTabsFormat.StaffText(staffLines);
            string regularsBlock = PhoneTabsFormat.RegularsText(regularLines);
            _dealersValue = dealersBlock;
            if (staffBlock.Length > 0) _dealersValue += "\n" + staffBlock;
            if (regularsBlock.Length > 0) _dealersValue += "\n" + regularsBlock;
        }

        /// <summary>
        /// Deliveries page body: every open DealOffer (first) then every open PendingDeal, with the
        /// selection marker on the selected row, then the last-result line, the error line and the
        /// action line for the selection ("[Enter] Accept offer · [D] Decline" / "[Enter] Complete deal").
        /// </summary>
        private void ComputeDeliveries(GameManager gm, bool hasGame)
        {
            List<string> offerLines = new List<string>();
            List<string> dealLines = new List<string>();
            if (hasGame)
            {
                long tick = gm.State.tickIndex;
                int row = 0;
                IReadOnlyList<DealOffer> offers = gm.DealOffers;
                if (offers != null)
                {
                    for (int i = 0; i < offers.Count; i++)
                    {
                        DealOffer o = offers[i];
                        if (o == null) continue;
                        bool selected = row == _dealSelectedIndex;
                        string productName = ProductNameOf(gm, o.productId);
                        string cityName = gm.CityName(o.cityId);
                        string districtName = DistrictNameOf(gm, o.cityId, o.districtId);
                        int ticksLeft = (int)Math.Min(int.MaxValue, o.expiresTick - tick);
                        string line = PhoneTabsFormat.OfferLine(o.qty, productName, cityName, districtName, o.unitPrice, ticksLeft, selected);
                        if (line.Length > 0) offerLines.Add(line);
                        row++;
                    }
                }
                IReadOnlyList<PendingDeal> deals = gm.PendingDeals;
                if (deals != null)
                {
                    for (int i = 0; i < deals.Count; i++)
                    {
                        PendingDeal d = deals[i];
                        if (d == null || d.status != DealStatuses.Open) continue;
                        bool selected = row == _dealSelectedIndex;
                        string productName = ProductNameOf(gm, d.productId);
                        string cityName = gm.CityName(d.cityId);
                        int ticksLeft = (int)Math.Min(int.MaxValue, d.deadlineTick - tick);
                        int courtesy = gm.Config != null ? gm.Config.dealCourtesyBonusUnits : 0;
                        string line = PhoneTabsFormat.PendingDealLine(d.qty, productName, cityName, "", ticksLeft, courtesy, selected);
                        if (line.Length > 0) dealLines.Add(line);
                        row++;
                    }
                }
            }
            string actions = PhoneTabsFormat.DealActionsLine(IsOfferSelected, IsDealSelected);
            _deliveriesValue = PhoneTabsFormat.DeliveriesText(offerLines, dealLines, _lastDealLine, _dealError, actions);
        }

        /// <summary>
        /// Bank page body (Core bank): balance line, interest line (per-day preview + cap, or
        /// "Interest starts at $N"), clean-cash line, the four action rows with the selection
        /// marker, plus the feedback line. Without an active game the page reads
        /// "The bank is not open yet." (BankUnavailableLine).
        /// </summary>
        private void ComputeBank(GameManager gm, bool hasGame)
        {
            if (!hasGame || gm.Config == null)
            {
                _bankPageValue = PhoneTabsFormat.BankUnavailableLine;
                _bankValue = _bankFeedbackValue.Length > 0 && _bankFeedbackValue != _bankPageValue
                    ? _bankPageValue + "\n" + _bankFeedbackValue
                    : _bankPageValue;
                return;
            }
            int balance = gm.BankBalance;
            int interest = gm.BankInterestPerDay;
            int cap = gm.Config.bankInterestCapPerDay;
            int startsAt = gm.Config.bankInterestMinBalance;
            int cleanCash = gm.State.player.cleanCash;
            int rows = _bankSelected < 0 ? 0 : (_bankSelected >= PhoneTabsFormat.BankRowCount ? PhoneTabsFormat.BankRowCount - 1 : _bankSelected);
            _bankPageValue = PhoneTabsFormat.BankText(balance, interest, cap, cleanCash, rows, null, null, startsAt);
            _bankValue = _bankFeedbackValue.Length > 0
                ? PhoneTabsFormat.BankText(balance, interest, cap, cleanCash, rows, _bankFeedbackValue, null, startsAt)
                : _bankPageValue;
        }

        /// <summary>
        /// Ledger page (Phase 2 UI, PM T-36 — read-only): clean / dirty / bank cash, the tribute
        /// countdown from SleepSummaryRules.Tribute with the catalog (trait-aware quota: Tribute
        /// due Day 7 — $1,000 clean (3 days left) / Tribute paid this week), the current city's
        /// identity trait row (CityTraitRules.LineFor -> "Ashford: Home Turf — heat -10% · XP
        /// +10%") and today's ledger from GameManager.Ledger (sales, other income / expenses,
        /// net). Without an active game: "The ledger is not open yet.".
        /// </summary>
        private void ComputeLedger(GameManager gm, bool hasGame)
        {
            if (!hasGame || gm.Config == null)
            {
                _ledgerValue = PhoneTabsFormat.LedgerUnavailableLine;
                return;
            }
            int clean = gm.State.player.cleanCash;
            int dirty = gm.State.player.dirtyCash;
            int bank = gm.BankBalance;
            string cashLine = PhoneTabsFormat.LedgerCashLine(clean, dirty, bank);
            // gm.Catalog keeps the tribute countdown trait-aware (the current city's tributePct).
            SleepTributeInfo tribute = SleepSummaryRules.Tribute(gm.State, gm.Config, gm.State.tickIndex, gm.Catalog);
            string tributeLine = PhoneTabsFormat.LedgerTributeLine(tribute.paidThisWeek, tribute.due, tribute.quota, tribute.dueDay, tribute.daysLeft);
            string cityId = gm.State.player.currentCityId ?? "";
            CityData ledgerCity = gm.Catalog.FindCity(cityId);
            string traitLine = PhoneTabsFormat.LedgerTraitLine(gm.CityName(cityId), CityTraitRules.LineFor(ledgerCity));
            List<string> dayLines = new List<string>();
            int day = GameClock.DayOf(gm.State.tickIndex, gm.Config);
            DailyLedger ledger = gm.Ledger;
            if (ledger != null)
            {
                dayLines.Add(PhoneTabsFormat.LedgerSalesLine(ledger.SalesTotal, ledger.salesUnits));
                dayLines.Add(PhoneTabsFormat.LedgerFlowLine(ledger.IncomeOther, ledger.ExpenseTotal));
                dayLines.Add(PhoneTabsFormat.LedgerNetLine(ledger.NetChange));
            }
            _ledgerValue = PhoneTabsFormat.LedgerText(cashLine, tributeLine, traitLine, day, dayLines);
            ComputeBusinesses(gm, hasGame);
        }

        private void ComputeBusinesses(GameManager gm, bool hasGame)
        {
            _bizSiteIds.Clear();
            if (!hasGame || gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null)
            {
                _businessesValue = "No active run.";
                return;
            }
            string cityId = gm.State.player.currentCityId ?? "";
            CityState cs = gm.State.FindCity(cityId);
            if (cs == null || cs.businesses == null || cs.businesses.Count == 0)
            {
                _businessesValue = "No businesses in this city.";
                return;
            }

            int ownedCount = 0;
            int totalPassiveHr = 0;
            int totalReady = 0;
            for (int i = 0; i < cs.businesses.Count; i++)
            {
                BusinessState b = cs.businesses[i];
                if (b == null) continue;
                _bizSiteIds.Add(b.siteId);
                if (b.owner == OwnerIds.Player)
                {
                    ownedCount++;
                    totalReady += b.stockpile;
                    BusinessSiteData bsite = gm.Catalog.FindSite(b.siteId);
                    if (bsite != null && bsite.incomePerTick > 0) totalPassiveHr += bsite.incomePerTick;
                }
            }
            if (_bizSiteIds.Count == 0) { _businessesValue = "No businesses."; return; }
            if (_bizSelected < 0) _bizSelected = 0;
            if (_bizSelected >= _bizSiteIds.Count) _bizSelected = _bizSiteIds.Count - 1;

            List<string> lines = new List<string>();
            lines.Add("BIZ · " + gm.CityName(cityId) + " (" + ownedCount + "/" + _bizSiteIds.Count + ") · +$" + totalPassiveHr + "/hr · $" + totalReady + " ready");

            int window = 5;
            int start = Mathf.Max(0, Mathf.Min(_bizSelected - 2, _bizSiteIds.Count - window));
            int end = Mathf.Min(_bizSiteIds.Count, start + window);
            for (int i = start; i < end; i++)
            {
                BusinessState bs = cs.businesses[i];
                if (bs == null) continue;
                BusinessData def = gm.Catalog.FindBusinessByKind(bs.kind);
                BusinessSiteData site = gm.Catalog.FindSite(bs.siteId);
                string name = def != null && !string.IsNullOrEmpty(def.displayName) ? def.displayName : bs.kind;
                int rate = site != null ? site.incomePerTick : 0;
                string prefix = i == _bizSelected ? "> " : "  ";
                if (bs.owner == OwnerIds.Player)
                {
                    string extra = bs.stockpile > 0 ? ("$" + bs.stockpile + " ready") : ("+$" + rate + "/hr");
                    if (bs.labLevel > 0) extra += " · L" + bs.labLevel;
                    lines.Add(prefix + name + " · YOURS · " + extra);
                }
                else
                {
                    int ask = def != null ? def.askPrice : 0;
                    lines.Add(prefix + name + " · Buy $" + ask + " (+$" + rate + "/hr)");
                }
            }
            if (!string.IsNullOrEmpty(_bizFeedback))
                lines.Add(_bizFeedback);
            else
                lines.Add("[W/S] pick · [Enter] buy/collect · [C] all · [U] lab");
            _businessesValue = string.Join("\n", lines.ToArray());
        }

        private void MoveBusinessSelection(int delta)
        {
            if (_bizSiteIds.Count <= 0) return;
            _bizSelected = Wrap(_bizSelected + delta, _bizSiteIds.Count);
            _bizFeedback = "";
            Refresh();
        }

        private void ActOnSelectedBusiness()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || _bizSelected < 0 || _bizSelected >= _bizSiteIds.Count) return;
            string siteId = _bizSiteIds[_bizSelected];
            BusinessState bs = gm.State.FindBusiness(siteId, out _);
            if (bs == null) return;
            if (bs.owner == OwnerIds.Player)
            {
                int paid = gm.CollectSite(siteId);
                _bizFeedback = paid > 0 ? ("Collected $" + paid + " passive income!") : "Accruing hourly — check back soon.";
            }
            else
            {
                CoreResult res = gm.TryBuyBusiness(siteId);
                _bizFeedback = res.success ? ("Bought " + bs.kind + "! Passive income active.") : (string.IsNullOrEmpty(res.error) ? "Purchase failed." : res.error);
            }
            Refresh();
        }

        private void CollectAllCityBusinesses()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;
            int paid = gm.CollectCity(gm.State.player.currentCityId ?? "");
            _bizFeedback = paid > 0 ? ("Collected $" + paid + " from all owned sites!") : "No stockpile cash ready yet.";
            Refresh();
        }

        private void UpgradeSelectedBusinessLab()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || _bizSelected < 0 || _bizSelected >= _bizSiteIds.Count) return;
            string siteId = _bizSiteIds[_bizSelected];
            CoreResult res = gm.TryUpgradeLab(siteId);
            _bizFeedback = res.success ? "Upgraded lab!" : (string.IsNullOrEmpty(res.error) ? "Cannot upgrade lab." : res.error);
            Refresh();
        }

        private static string ProductNameOf(GameManager gm, string productId)
        {
            ProductData p = gm != null && gm.Catalog != null ? gm.Catalog.FindProduct(productId) : null;
            return p != null && !string.IsNullOrEmpty(p.displayName) ? p.displayName : (productId ?? "");
        }

        private static string DistrictNameOf(GameManager gm, string cityId, string districtId)
        {
            if (gm == null || gm.Catalog == null || string.IsNullOrEmpty(districtId)) return "";
            CityData city = gm.Catalog.FindCity(cityId);
            if (city == null || city.districts == null) return "";
            for (int i = 0; i < city.districts.Count; i++)
            {
                DistrictData d = city.districts[i];
                if (d != null && d.id == districtId) return string.IsNullOrEmpty(d.displayName) ? d.id : d.displayName;
            }
            return districtId;
        }

        private static int Wrap(int value, int count)
        {
            if (count <= 0) return 0;
            int m = value % count;
            return m < 0 ? m + count : m;
        }

        private static int StackOf(List<BottleStock> stocks, string productId)
        {
            if (stocks == null || string.IsNullOrEmpty(productId)) return 0;
            int total = 0;
            for (int i = 0; i < stocks.Count; i++)
            {
                BottleStock s = stocks[i];
                if (s != null && s.count > 0 && s.productId == productId) total += s.count;
            }
            return total;
        }

        // ------------------------------------------------------------------ internals

        private void EnsureStrip()
        {
            // Only build the runtime strip when there is no wired strip at all; a wired 5-tab
            // prefab keeps working (Bank is then reachable by code / key 6 only).
            bool missing = stripRoot == null || tabButtons == null || tabButtons.Length == 0;
            if (missing)
            {
                if (!buildRuntimeStripWhenMissing) return;
                if (!_runtimeBuilt || stripRoot == null) BuildRuntimeStrip(null);
            }
            if (stripRoot != null) UiKit.EnsureMask(stripRoot);
            BindButtons();
        }

        private void NotifyFeedCover()
        {
            PhoneController p = ResolvePhone();
            if (p != null) p.RefreshFeedCover();
        }

        private PhoneController ResolvePhone()
        {
            if (phone != null) return phone;
            if (_phoneResolved) return _phoneFound;
            _phoneResolved = true;
            PhoneController[] all = FindObjectsByType<PhoneController>(FindObjectsInactive.Include);
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null) { _phoneFound = all[i]; break; }
                }
            }
            return _phoneFound;
        }

        private WorldMapController ResolveMap()
        {
            if (mapController != null) return mapController;
            if (_mapResolved) return _mapFound;
            _mapResolved = true;
            WorldMapController[] all = FindObjectsByType<WorldMapController>(FindObjectsInactive.Include);
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null) { _mapFound = all[i]; break; }
                }
            }
            return _mapFound;
        }

        private void BindButtons()
        {
            // Idempotent (RemoveListener before AddListener): OnEnable/Start, Wire* and BuildRuntimeStrip all call it.
            _buttonsBound = true;
            if (tabButtons != null && tabButtons.Length > 0)
            {
                if (_tabActions == null || _tabActions.Length < tabButtons.Length) _tabActions = new UnityAction[tabButtons.Length];
                for (int i = 0; i < tabButtons.Length && i < PhoneTabsFormat.TabCount; i++)
                {
                    Button b = tabButtons[i];
                    if (b == null) continue;
                    if (_tabActions[i] == null) { int tab = i; _tabActions[i] = () => SetTab(tab); }
                    b.onClick.RemoveListener(_tabActions[i]);
                    b.onClick.AddListener(_tabActions[i]);
                }
            }
            if (mapButton != null)
            {
                if (_mapAction == null) _mapAction = OnMapClicked;
                mapButton.onClick.RemoveListener(_mapAction);
                mapButton.onClick.AddListener(_mapAction);
            }
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (tabButtons != null && _tabActions != null)
            {
                for (int i = 0; i < tabButtons.Length && i < _tabActions.Length; i++)
                {
                    if (tabButtons[i] != null && _tabActions[i] != null) tabButtons[i].onClick.RemoveListener(_tabActions[i]);
                }
            }
            if (mapButton != null && _mapAction != null) mapButton.onClick.RemoveListener(_mapAction);
        }

        private void OnMapClicked() { OpenMap(); }

        private void WarnMissingRefsOnce()
        {
            if (_warned) return;
            _warned = true;
            if (stripRoot == null && !buildRuntimeStripWhenMissing)
            {
                Debug.LogWarning("PhoneTabsUI: no strip nodes assigned and buildRuntimeStripWhenMissing is off; the tab strip stays hidden.");
            }
        }

        private static void SetPageVisible(GameObject root, Text text, bool visible)
        {
            GameObject go = root != null ? root : (text != null ? text.gameObject : null);
            if (go != null) SetActiveSafe(go, visible);
        }

        private static T Get<T>(T[] array, int index) where T : class
        {
            if (array == null || index < 0 || index >= array.Length) return null;
            return array[index];
        }

        private static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }
}
