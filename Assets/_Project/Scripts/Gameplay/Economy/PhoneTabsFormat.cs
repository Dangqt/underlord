using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free copy + formatting for the phone tab strip (docs/design/hands-loop.md
    /// §2.2: Messages / Products / Deliveries / Map / Dealers, + Bank from the bank/map update,
    /// + Ledger from the Phase 2 UI pass — PM T-36): SEVEN tabs. Same pattern as PhoneFormat: no
    /// UnityEngine, no Core types, only strings/ints/lists, so every line is deterministic and
    /// testable in EditMode and in the offline verifiers.
    ///
    /// Products reads the catalog + the player's stack (crate + carried bottles) + market tag,
    /// Deliveries lists the live DealOffers / open PendingDeals, Map points at the
    /// WorldMapController screen, Dealers lists the active lieutenants + staff + regulars, and
    /// Bank shows the clean-money bank (balance, interest per day, clean cash, four action rows
    /// Deposit $100 / Withdraw $100 / Deposit all / Withdraw all, feedback + error lines) and
    /// Ledger is the read-only money page: clean / dirty / bank line, tribute countdown
    /// ("Tribute due Day 7 — $1,000 clean (3 days left)" / "Tribute paid this week"), the current
    /// city's identity trait row ("Ashford: Home Turf — heat -10% · XP +10%"), and today's
    /// ledger (sales, other income / expenses, net).
    /// Keys: A/D (or Q/E / arrows / click) switch tabs; 1-7 jump to a tab; Tab/Esc closing the
    /// phone stays PhoneController's job; on the Bank tab W/S select a row and Enter confirms.
    /// Hint copy: "[A/D] tab · [Tab] close".
    /// </summary>
    public static class PhoneTabsFormat
    {
        public const int TabCount = 8;
        public const int TabMessages = 0;
        public const int TabProducts = 1;
        public const int TabDeliveries = 2;
        public const int TabMap = 3;
        public const int TabDealers = 4;
        public const int TabBank = 5;
        public const int TabLedger = 6;
        public const int TabBusinesses = 7;

        /// <summary>Tab words in strip order.</summary>
        public static readonly string[] TabNames = { "Messages", "Products", "Deliveries", "Map", "Dealers", "Bank", "Ledger", "Businesses" };

        private static readonly string[] PageTitles = { "MESSAGES", "PRODUCTS", "DELIVERIES", "MAP", "DEALERS", "BANK", "LEDGER", "BUSINESSES" };

        /// <summary>Prefab node names of the eight page roots (index = tab index).</summary>
        public static readonly string[] PageNodeNames = { "PHONE_Feed", "PHONE_Page_Products", "PHONE_Page_Deliveries", "PHONE_Page_Map", "PHONE_Page_Dealers", "PHONE_Page_Bank", "PHONE_Page_Ledger", "PHONE_Page_Businesses" };

        // ------------------------------------------------------------------ hints

        /// <summary>"[A/D] tab · [Tab] close" (Tab closing the phone stays PhoneController's job).</summary>
        public const string NavHint = "[A/D] tab · [Tab] close";
        /// <summary>Same hint while PhoneController has a crew page on C.</summary>
        public const string NavHintWithCrew = "[A/D] tab · [C] Crew · [Tab] close";
        /// <summary>Extra hint line on the Map tab (Enter opens the WorldMapController screen).</summary>
        public const string MapActionHint = "[Enter] Open map";
        public const string MapOpenLabel = "Open map";
        /// <summary>Extra hint on the Bank tab (W/S select one of the four rows, Enter confirms it).</summary>
        public const string BankActionHint = "[W/S] row · [Enter] confirm";
        /// <summary>Extra hint on the Deliveries tab (W/S selects an offer/deal row, Enter accepts / completes it, D declines an offer).</summary>
        public const string DeliveriesActionHint = "[W/S] row · [Enter] confirm";
        /// <summary>Extra hint on the Businesses tab (W/S pick site, Enter buy/collect, C collect all, U upgrade lab).</summary>
        public const string BusinessesActionHint = "[W/S] pick · [Enter] act";

        // ------------------------------------------------------------------ placeholder copy (§2.2 / copy table)

        public const string NoDealsLine = "No deals yet — offers arrive daily.";
        public const string NoDeliveriesLine = "No deliveries — the phone stays quiet.";
        public const string DealMapLine = "Deal map — open the map screen.";
        public const string NoDealersLine = "No dealers on the street yet.";

        /// <summary>Products page empty line (no catalog products): the deals placeholder.</summary>
        public const string ProductsEmptyLine = NoDealsLine;
        /// <summary>Deliveries page empty line (no open PendingDeal yet — DealRules lands later).</summary>
        public const string DeliveriesEmptyLine = NoDeliveriesLine;
        /// <summary>Dealers page empty line (no active lieutenants).</summary>
        public const string DealersEmptyLine = NoDealersLine;

        private const string Sep = " · ";

        private static string I(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Clean(string text)
        {
            return text == null ? "" : text.Trim();
        }

        // ------------------------------------------------------------------ tabs

        /// <summary>"Messages" / "Products" / "Deliveries" / "Map" / "Dealers" / "Bank"; "" out of range.</summary>
        public static string TabWord(int tabIndex)
        {
            if (tabIndex < 0 || tabIndex >= TabCount) return "";
            return TabNames[tabIndex];
        }

        /// <summary>Uppercase page title ("MESSAGES" ... "DEALERS", "BANK"); "" out of range.</summary>
        public static string PageTitle(int tabIndex)
        {
            if (tabIndex < 0 || tabIndex >= TabCount) return "";
            return PageTitles[tabIndex];
        }

        /// <summary>"&gt; Messages" when active, "Messages" otherwise; "" out of range.</summary>
        public static string TabLabel(int tabIndex, bool active)
        {
            if (tabIndex < 0 || tabIndex >= TabCount) return "";
            return (active ? "> " : "") + TabNames[tabIndex];
        }

        /// <summary>Prefab node name of the tab button ("PHONE_Tab_1" .. "PHONE_Tab_6"); "" out of range.</summary>
        public static string TabNodeName(int tabIndex)
        {
            if (tabIndex < 0 || tabIndex >= TabCount) return "";
            return "PHONE_Tab_" + I(tabIndex + 1);
        }

        /// <summary>Prefab node name of the tab label ("PHONE_Tab_1_Label" ..); "" out of range.</summary>
        public static string TabLabelNodeName(int tabIndex)
        {
            if (tabIndex < 0 || tabIndex >= TabCount) return "";
            return "PHONE_Tab_" + I(tabIndex + 1) + "_Label";
        }

        /// <summary>Page root node for a tab ("PHONE_Feed", "PHONE_Page_Products", ...); "" out of range.</summary>
        public static string PageNodeName(int tabIndex)
        {
            if (tabIndex < 0 || tabIndex >= TabCount) return "";
            return PageNodeNames[tabIndex];
        }

        /// <summary>Moves the tab index by delta with wrap-around (6 tabs); 0 for any invalid input count.</summary>
        public static int NextTab(int currentIndex, int delta)
        {
            int start = currentIndex < 0 || currentIndex >= TabCount ? 0 : currentIndex;
            int m = (start + delta) % TabCount;
            return m < 0 ? m + TabCount : m;
        }

        /// <summary>Per-tab hint line: "Messages · [A/D] tab · [Tab] close"; the Map tab adds "[Enter] Open map", the Deliveries tab "[W/S] row · [Enter] confirm" and the Bank tab "[W/S] row · [Enter] confirm".</summary>
        public static string TabHint(int tabIndex)
        {
            return TabHint(tabIndex, false);
        }

        /// <summary>Per-tab hint line; crewAvailable inserts "[C] Crew" before "[Tab] close" (PhoneController's crew page).</summary>
        public static string TabHint(int tabIndex, bool crewAvailable)
        {
            string word = TabWord(tabIndex);
            if (word.Length == 0) word = TabNames[0];
            string line = word + Sep + "[A/D] tab";
            if (tabIndex == TabMap) line += Sep + MapActionHint;
            if (tabIndex == TabDeliveries) line += Sep + DeliveriesActionHint;
            if (tabIndex == TabBank) line += Sep + BankActionHint;
            if (tabIndex == TabBusinesses) line += Sep + BusinessesActionHint;
            if (crewAvailable) line += Sep + "[C] Crew";
            line += Sep + "[Tab] close";
            return line;
        }

        // ------------------------------------------------------------------ Products page

        /// <summary>"$24" / "$1,200" (invariant, whole dollars).</summary>
        public static string Money(int dollars)
        {
            return "$" + dollars.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>"Heartland Green · $24 · stack 0" (name · base value · units in the player's stash).</summary>
        public static string ProductLine(string displayName, int baseValue, int stack)
        {
            string name = Clean(displayName);
            if (name.Length == 0) return "";
            int units = stack < 0 ? 0 : stack;
            return name + Sep + Money(baseValue) + Sep + "stack " + I(units);
        }

        public const float MarketRisingAbove = 1.005f;
        public const float MarketFallingBelow = 0.995f;

        /// <summary>"▲ +12%" / "▼ -20%" / "— steady" (arrow + sign + percent words, never colour-only).</summary>
        public static string MarketTag(float modifier)
        {
            if (float.IsNaN(modifier) || (modifier >= MarketFallingBelow && modifier <= MarketRisingAbove)) return "— steady";
            double pct = Math.Round((modifier - 1f) * 100.0, MidpointRounding.AwayFromZero);
            if (pct > 0) return "▲ +" + pct.ToString("0", CultureInfo.InvariantCulture) + "%";
            return "▼ -" + Math.Abs(pct).ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>"Heartland Green · $24 · stack 0 · ▲ +12%" (same line + the market demand tag).</summary>
        public static string ProductLine(string displayName, int baseValue, int stack, float marketModifier)
        {
            string line = ProductLine(displayName, baseValue, stack);
            if (line.Length == 0) return "";
            return line + Sep + MarketTag(marketModifier);
        }

        /// <summary>"Products · 4 in hand".</summary>
        public static string ProductsHeader(int totalStack)
        {
            return "Products" + Sep + I(totalStack < 0 ? 0 : totalStack) + " in hand";
        }

        /// <summary>
        /// Multi-line Products page body: the header, then one line per product; the empty
        /// placeholder ("No deals yet — offers arrive daily.") when there is no product line.
        /// </summary>
        public static string ProductsText(IList<string> productLines, int totalStack)
        {
            List<string> lines = CleanLines(productLines);
            if (lines.Count == 0) return ProductsEmptyLine;
            return ProductsHeader(totalStack) + "\n" + string.Join("\n", lines.ToArray());
        }

        // ------------------------------------------------------------------ Deliveries page

        /// <summary>"Deliveries · 2 open".</summary>
        public static string DeliveriesHeader(int openDeliveries)
        {
            return "Deliveries" + Sep + I(openDeliveries < 0 ? 0 : openDeliveries) + " open";
        }

        /// <summary>Multi-line Deliveries page body: header + open-delivery rows, or the empty placeholder ("No deliveries — the phone stays quiet.").</summary>
        public static string DeliveriesText(int openDeliveries, IList<string> deliveryLines)
        {
            List<string> lines = CleanLines(deliveryLines);
            int open = openDeliveries < 0 ? 0 : openDeliveries;
            if (open <= 0 || lines.Count == 0) return DeliveriesEmptyLine;
            return DeliveriesHeader(open) + "\n" + string.Join("\n", lines.ToArray());
        }

        // ------------------------------------------------------------------ Deliveries page — live deals (Wave B)

        public const string AcceptOfferAction = "[Enter] Accept offer";
        public const string CompleteDealAction = "[Enter] Complete deal";
        public const string DeclineOfferAction = "[D] Decline";
        /// <summary>Deals section placeholder when there are no open PendingDeals.</summary>
        public const string NoOpenDealsLine = "No open deals — accept an offer to take one on.";

        /// <summary>Whole hours as "4h" (1 Core tick = 1 hour); negative values clamp to "0h".</summary>
        public static string HoursText(int ticks)
        {
            int t = ticks < 0 ? 0 : ticks;
            return I(t) + "h";
        }

        /// <summary>"Red Mesa" or "Red Mesa · The Strip" when a district name is given.</summary>
        public static string Destination(string cityName, string districtName)
        {
            string c = Clean(cityName);
            string d = Clean(districtName);
            if (d.Length == 0) return c;
            if (c.Length == 0) return d;
            return c + Sep + d;
        }

        /// <summary>"Offers (2)".</summary>
        public static string OffersHeader(int count)
        {
            return "Offers (" + I(count < 0 ? 0 : count) + ")";
        }

        /// <summary>"Deals (1)".</summary>
        public static string DealsHeader(int count)
        {
            return "Deals (" + I(count < 0 ? 0 : count) + ")";
        }

        /// <summary>
        /// Open-offer row: "Offer: 3 Heartland Green → Red Mesa · $27 each · expires in 4h"
        /// (ticksLeft &lt;= 0 reads "expired"). selected prefixes "&gt; ".
        /// </summary>
        public static string OfferLine(int qty, string productName, string cityName, string districtName, int unitPrice, int ticksLeft, bool selected = false)
        {
            string product = Clean(productName);
            if (product.Length == 0) return "";
            int q = qty < 1 ? 1 : qty;
            string expires = ticksLeft <= 0 ? "expired" : "expires in " + HoursText(ticksLeft);
            return (selected ? "> " : "") + "Offer: " + I(q) + " " + product + " → " + Destination(cityName, districtName)
                + Sep + Money(unitPrice) + " each" + Sep + expires;
        }

        /// <summary>
        /// Pending-deal row: "Take 3 Heartland Green to Red Mesa — 2h left · on time +1 courtesy";
        /// a passed deadline reads "… — LATE". selected prefixes "&gt; ".
        /// </summary>
        public static string PendingDealLine(int qty, string productName, string cityName, string districtName, int ticksLeft, int courtesyUnits, bool selected = false)
        {
            string product = Clean(productName);
            if (product.Length == 0) return "";
            int q = qty < 1 ? 1 : qty;
            string tail;
            if (ticksLeft < 0) tail = "LATE";
            else
            {
                tail = HoursText(ticksLeft) + " left";
                if (courtesyUnits > 0) tail += Sep + "on time +" + I(courtesyUnits) + " courtesy";
            }
            return (selected ? "> " : "") + "Take " + I(q) + " " + product + " to " + Destination(cityName, districtName) + " — " + tail;
        }

        /// <summary>
        /// Completed-deal history line: "Last: sold 3 Heartland Green — $81 + $8 curfew + 1 courtesy"
        /// (basePaid = dirty paid before the curfew bonus; curfew / courtesy parts only when &gt; 0).
        /// </summary>
        public static string LastDealLine(int qty, string productName, int basePaid, int curfewBonus, int courtesyUnits)
        {
            string product = Clean(productName);
            if (product.Length == 0) return "";
            int q = qty < 0 ? 0 : qty;
            string line = "Last: sold " + I(q) + " " + product + " — $" + I(basePaid < 0 ? 0 : basePaid);
            if (curfewBonus > 0) line += " + $" + I(curfewBonus) + " curfew";
            if (courtesyUnits > 0) line += " + " + I(courtesyUnits) + " courtesy";
            return line;
        }

        /// <summary>Action line for the Deliveries selection: offer -> "[Enter] Accept offer · [D] Decline"; deal -> "[Enter] Complete deal"; none -> "".</summary>
        public static string DealActionsLine(bool offerSelected, bool dealSelected)
        {
            if (offerSelected) return AcceptOfferAction + Sep + DeclineOfferAction;
            if (dealSelected) return CompleteDealAction;
            return "";
        }

        /// <summary>
        /// Full Deliveries page body: "Offers (n)" + rows (or NoDealsLine), "Deals (n)" + rows (or
        /// NoOpenDealsLine), then optional last-result line, error line and action line. With no
        /// offers, no deals, no last line, no error and no action -> "No deliveries — the phone stays
        /// quiet." (DeliveriesEmptyLine).
        /// </summary>
        public static string DeliveriesText(IList<string> offerLines, IList<string> dealLines, string lastLine = null, string errorLine = null, string actionLine = null)
        {
            List<string> offers = CleanLines(offerLines);
            List<string> deals = CleanLines(dealLines);
            string last = Clean(lastLine);
            string error = Clean(errorLine);
            string actions = Clean(actionLine);
            if (offers.Count == 0 && deals.Count == 0 && last.Length == 0 && error.Length == 0 && actions.Length == 0) return DeliveriesEmptyLine;
            List<string> lines = new List<string>();
            lines.Add(OffersHeader(offers.Count));
            if (offers.Count == 0) lines.Add(NoDealsLine); else lines.AddRange(offers);
            lines.Add(DealsHeader(deals.Count));
            if (deals.Count == 0) lines.Add(NoOpenDealsLine); else lines.AddRange(deals);
            if (last.Length > 0) lines.Add(last);
            if (error.Length > 0) lines.Add(error);
            if (actions.Length > 0) lines.Add(actions);
            return string.Join("\n", lines.ToArray());
        }

        // ------------------------------------------------------------------ Map page

        /// <summary>"Deal map — open the map screen." (the UI's Map page / Enter opens WorldMapController).</summary>
        public static string MapText()
        {
            return DealMapLine;
        }

        // ------------------------------------------------------------------ Dealers page

        /// <summary>"Dealers · 2 on the street".</summary>
        public static string DealersHeader(int activeDealers)
        {
            return "Dealers" + Sep + I(activeDealers < 0 ? 0 : activeDealers) + " on the street";
        }

        /// <summary>"Rosa · Botanist" (name · archetype label; archetype label is passed in from WarRoomFormat.ArchetypeName).</summary>
        public static string DealerLine(string name, string archetypeLabel)
        {
            string n = Clean(name);
            if (n.Length == 0) return "";
            string a = Clean(archetypeLabel);
            return a.Length == 0 ? n : n + Sep + a;
        }

        /// <summary>Multi-line Dealers page body: header + dealer rows, or the empty placeholder ("No dealers on the street yet.").</summary>
        public static string DealersText(IList<string> dealerLines)
        {
            List<string> lines = CleanLines(dealerLines);
            if (lines.Count == 0) return DealersEmptyLine;
            return DealersHeader(lines.Count) + "\n" + string.Join("\n", lines.ToArray());
        }

        // ------------------------------------------------------------------ Dealers page — regulars (Wave B)

        /// <summary>Regular row: "Regular: Della Mae · Red Mesa · hooked on House Pods (72)" (+ " · demanding" when demanding).</summary>
        public static string RegularLine(string name, string cityName, string productName, int dependence, bool demanding = false)
        {
            string n = Clean(name);
            if (n.Length == 0) return "";
            int dep = dependence < 0 ? 0 : (dependence > 100 ? 100 : dependence);
            string line = "Regular: " + n + Sep + Clean(cityName) + Sep + "hooked on " + Clean(productName) + " (" + I(dep) + ")";
            if (demanding) line += Sep + "demanding";
            return line;
        }

        /// <summary>"Regulars · 2".</summary>
        public static string RegularsHeader(int count)
        {
            return "Regulars" + Sep + I(count < 0 ? 0 : count);
        }

        /// <summary>"Regulars · n" + rows; "" when there are no regular rows.</summary>
        public static string RegularsText(IList<string> regularLines)
        {
            List<string> lines = CleanLines(regularLines);
            if (lines.Count == 0) return "";
            return RegularsHeader(lines.Count) + "\n" + string.Join("\n", lines.ToArray());
        }

        // ------------------------------------------------------------------ Dealers page — staff (Wave C, StaffRoles)

        /// <summary>"Botanist" / "Handler" / "Dealer" from a StaffRoles id; "" for unknown.</summary>
        public static string StaffRoleWord(string role)
        {
            switch (Clean(role).ToLowerInvariant())
            {
                case "botanist": return "Botanist";
                case "handler": return "Handler";
                case "dealer": return "Dealer";
                default: return "";
            }
        }

        /// <summary>"Active" / "Under arrest" / "Quit" for a staff member (inactiveUntilTick &gt; tick = arrested dealer).</summary>
        public static string StaffStatusWord(bool active, long inactiveUntilTick, long tick)
        {
            if (!active) return "Quit";
            return inactiveUntilTick > tick ? "Under arrest" : "Active";
        }

        /// <summary>"Rosa · Botanist · Ashford · $30/day · Active" (name · role · site/city · wage/day · status).</summary>
        public static string StaffLine(string displayName, string roleLabel, string place, int wagePerDay, string statusWord)
        {
            string name = Clean(displayName);
            if (name.Length == 0) return "";
            int wage = wagePerDay < 0 ? 0 : wagePerDay;
            string line = name;
            string role = Clean(roleLabel);
            string where = Clean(place);
            string state = Clean(statusWord);
            if (role.Length > 0) line += Sep + role;
            if (where.Length > 0) line += Sep + where;
            line += Sep + "$" + I(wage) + "/day";
            if (state.Length > 0) line += Sep + state;
            return line;
        }

        /// <summary>"Staff · 2 hired".</summary>
        public static string StaffHeader(int count)
        {
            return "Staff" + Sep + I(count < 0 ? 0 : count) + " hired";
        }

        /// <summary>"Staff · n hired" + rows; "" when there are no staff rows.</summary>
        public static string StaffText(IList<string> staffLines)
        {
            List<string> lines = CleanLines(staffLines);
            if (lines.Count == 0) return "";
            return StaffHeader(lines.Count) + "\n" + string.Join("\n", lines.ToArray());
        }

        // ------------------------------------------------------------------ Bank page (bank / map update)

        /// <summary>"[W/S] row · [Enter] confirm" (screen hint for the Bank tab).</summary>
        public const string BankRowHint = BankActionHint;
        /// <summary>Row labels (fixed order) of the Bank page.</summary>
        public const string Deposit100Label = "Deposit $100";
        public const string Withdraw100Label = "Withdraw $100";
        public const string DepositAllLabel = "Deposit all";
        public const string WithdrawAllLabel = "Withdraw all";

        public const int BankQuickAmount = 100;
        public const int BankRowCount = 4;
        public const int BankRowDeposit = 0;
        public const int BankRowWithdraw = 1;
        public const int BankRowDepositAll = 2;
        public const int BankRowWithdrawAll = 3;

        /// <summary>"Not enough clean cash." (Deposit refused before Core is called).</summary>
        public const string NotEnoughCleanLine = "Not enough clean cash.";
        /// <summary>"Not enough in the bank." (Withdraw refused before Core is called).</summary>
        public const string NotEnoughBankLine = "Not enough in the bank.";
        /// <summary>Shown when there is no active game (no balance to read).</summary>
        public const string BankUnavailableLine = "The bank is not open yet.";
        /// <summary>Default balance at which interest begins (BalanceConfig.bankInterestMinBalance default 100).</summary>
        public const int BankInterestStartsAt = 100;

        private static readonly string[] BankRowLabels = { Deposit100Label, Withdraw100Label, DepositAllLabel, WithdrawAllLabel };

        /// <summary>Row label: "Deposit $100" / "Withdraw $100" / "Deposit all" / "Withdraw all"; "" out of range.</summary>
        public static string BankRowLabel(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= BankRowLabels.Length) return "";
            return BankRowLabels[rowIndex];
        }

        /// <summary>Selection row: "&gt; Deposit $100" when selected, else "Deposit $100"; "" out of range.</summary>
        public static string BankRowLine(int rowIndex, bool selected)
        {
            string label = BankRowLabel(rowIndex);
            if (label.Length == 0) return "";
            return (selected ? "> " : "") + label;
        }

        /// <summary>Leading decimal row for the Bank page ("&gt; " on the selected row).</summary>
        public static string BankRowsText(int selectedIndex)
        {
            List<string> rows = new List<string>();
            for (int i = 0; i < BankRowLabels.Length; i++) rows.Add(BankRowLine(i, i == selectedIndex));
            return string.Join("\n", rows.ToArray());
        }

        /// <summary>"Bank balance: $1,240" (negative clamps to $0).</summary>
        public static string BankBalanceLine(int balance)
        {
            return "Bank balance: " + Money(balance < 0 ? 0 : balance);
        }

        /// <summary>
        /// "Interest: +$6/day (cap $250)" when the balance earns interest today; "(cap …)" is
        /// dropped when cap &lt;= 0. No interest yet ("Interest starts at $100") when interestPerDay
        /// &lt;= 0 (balance under the minimum).
        /// </summary>
        public static string BankInterestLine(int interestPerDay, int capPerDay, int startsAt = BankInterestStartsAt)
        {
            if (interestPerDay > 0)
            {
                string line = "Interest: +" + Money(interestPerDay) + "/day";
                if (capPerDay > 0) line += " (cap " + Money(capPerDay) + ")";
                return line;
            }
            return "Interest starts at " + Money(startsAt < 0 ? 0 : startsAt);
        }

        /// <summary>"Clean cash: $310".</summary>
        public static string BankCleanLine(int cleanCash)
        {
            return "Clean cash: " + Money(cleanCash < 0 ? 0 : cleanCash);
        }

        /// <summary>Success feedback after a deposit: "Deposited $100" / "Deposited $310".</summary>
        public static string BankDepositedLine(int amount)
        {
            return "Deposited " + Money(amount < 0 ? 0 : amount);
        }

        /// <summary>Success feedback after a withdrawal: "Withdrew $100".</summary>
        public static string BankWithdrewLine(int amount)
        {
            return "Withdrew " + Money(amount < 0 ? 0 : amount);
        }

        /// <summary>
        /// Full Bank page body (without feedback): "Bank balance: $1,240" / "Interest: +$6/day
        /// (cap $250)" / "Clean cash: $310" / the row lines (BankRowsText). With feedbackLine the
        /// feedback is appended (when the UI has no separate coloured feedback node); actionLine
        /// is appended last when given.
        /// </summary>
        public static string BankText(int balance, int interestPerDay, int interestCapPerDay, int cleanCash, int selectedRow,
            string feedbackLine = null, string actionLine = null, int interestStartsAt = BankInterestStartsAt)
        {
            List<string> lines = new List<string>();
            lines.Add(BankBalanceLine(balance));
            lines.Add(BankInterestLine(interestPerDay, interestCapPerDay, interestStartsAt));
            lines.Add(BankCleanLine(cleanCash));
            for (int i = 0; i < BankRowLabels.Length; i++) lines.Add(BankRowLine(i, i == selectedRow));
            string feedback = Clean(feedbackLine);
            if (feedback.Length > 0) lines.Add(feedback);
            string action = Clean(actionLine);
            if (action.Length > 0) lines.Add(action);
            return string.Join("\n", lines.ToArray());
        }

        // ------------------------------------------------------------------ Ledger page (Phase 2 UI, PM T-36 — read-only money page)

        /// <summary>Shown when there is no active game.</summary>
        public const string LedgerUnavailableLine = "The ledger is not open yet.";
        /// <summary>Ledger page section header when a day ledger exists.</summary>
        public const string TributePaidLine = "Tribute paid this week";
        /// <summary>Ledger trait row suffix when the current city has no trait on record.</summary>
        public const string LedgerNoTraitSuffix = "no city trait recorded";

        /// <summary>
        /// Current-city identity trait row for the Ledger, fed by CityData + CityTraitRules.LineFor:
        ///   ("Ashford", "Home Turf — heat -10% · XP +10%") -> "Ashford: Home Turf — heat -10% · XP +10%"
        ///   ("Ashford", "")                                -> "Ashford: no city trait recorded"
        ///   ("", "Boomtown — sale prices +15%")            -> "Boomtown — sale prices +15%"
        ///   ("", "")                                       -> ""
        /// </summary>
        public static string LedgerTraitLine(string cityName, string traitLine)
        {
            string city = Clean(cityName);
            string line = Clean(traitLine);
            if (city.Length == 0 && line.Length == 0) return "";
            if (line.Length == 0) return city + ": " + LedgerNoTraitSuffix;
            return city.Length == 0 ? line : city + ": " + line;
        }

        /// <summary>"Clean $1,240 · Dirty $340 · Bank $2,000" (negative values clamp to 0).</summary>
        public static string LedgerCashLine(int cleanCash, int dirtyCash, int bankBalance)
        {
            return "Clean " + Money(cleanCash < 0 ? 0 : cleanCash) + Sep + "Dirty " + Money(dirtyCash < 0 ? 0 : dirtyCash)
                + Sep + "Bank " + Money(bankBalance < 0 ? 0 : bankBalance);
        }

        /// <summary>
        /// Tribute countdown line from Core's SleepSummaryRules.Tribute: "Tribute paid this week"
        /// when settled, "Tribute due Day 7 — $1,000 clean (3 days left)" / "(1 day left)" /
        /// "(today)" while a bill is ahead. "" for an unknown day (&lt;= 0).
        /// </summary>
        public static string LedgerTributeLine(bool paidThisWeek, bool due, int quota, int dueDay, int daysLeft)
        {
            if (paidThisWeek) return TributePaidLine;
            if (!due || dueDay < 1) return "";
            string line = "Tribute due Day " + I(dueDay) + " — " + Money(quota < 0 ? 0 : quota) + " clean";
            if (daysLeft <= 0) return line + " (today)";
            return line + " (" + I(daysLeft) + (daysLeft == 1 ? " day left)" : " days left)");
        }

        /// <summary>"Today · Day 3".</summary>
        public static string LedgerDayHeader(int day)
        {
            return "Today" + Sep + "Day " + I(day < 1 ? 1 : day);
        }

        /// <summary>"Sales: $180 · 12 units".</summary>
        public static string LedgerSalesLine(int salesTotal, int units)
        {
            return "Sales: " + Money(salesTotal < 0 ? 0 : salesTotal) + Sep + I(units < 0 ? 0 : units) + " units";
        }

        /// <summary>"Other income: +$305 · Expenses: −$120".</summary>
        public static string LedgerFlowLine(int incomeOther, int expenses)
        {
            string income = (incomeOther >= 0 ? "+" : "−") + Money(Math.Abs(incomeOther));
            int exp = expenses < 0 ? 0 : expenses;
            return "Other income: " + income + Sep + "Expenses: −" + Money(exp);
        }

        /// <summary>"Net: +$254" / "Net: −$30" / "Net: $0".</summary>
        public static string LedgerNetLine(int netChange)
        {
            if (netChange == 0) return "Net: $0";
            return "Net: " + SignedMoney(netChange);
        }

        private static string SignedMoney(int value)
        {
            if (value == 0) return "$0";
            return (value > 0 ? "+" : "−") + Money(value < 0 ? -value : value);
        }

        /// <summary>
        /// Full Ledger page body without a trait row (kept for existing callers): cash line,
        /// tribute line, then "Today · Day n" + the day lines (sales / flows / net) when given.
        /// Empty cash+tribute and no day lines → LedgerUnavailableLine.
        /// </summary>
        public static string LedgerText(string cashLine, string tributeLine, int day, IList<string> dayLines)
        {
            return LedgerText(cashLine, tributeLine, "", day, dayLines);
        }

        /// <summary>
        /// Full Ledger page body: cash line, tribute line, the current-city trait row
        /// (LedgerTraitLine), then "Today · Day n" + the day lines (sales / flows / net) when
        /// given. Empty cash, tribute, trait and no day lines → LedgerUnavailableLine.
        /// </summary>
        public static string LedgerText(string cashLine, string tributeLine, string traitLine, int day, IList<string> dayLines)
        {
            List<string> lines = new List<string>();
            string cash = Clean(cashLine);
            string tribute = Clean(tributeLine);
            string trait = Clean(traitLine);
            List<string> dayRows = CleanLines(dayLines);
            if (cash.Length == 0 && tribute.Length == 0 && trait.Length == 0 && dayRows.Count == 0) return LedgerUnavailableLine;
            if (cash.Length > 0) lines.Add(cash);
            if (tribute.Length > 0) lines.Add(tribute);
            if (trait.Length > 0) lines.Add(trait);
            if (dayRows.Count > 0)
            {
                lines.Add(LedgerDayHeader(day));
                lines.AddRange(dayRows);
            }
            return string.Join("\n", lines.ToArray());
        }

        // ------------------------------------------------------------------ helpers

        private static List<string> CleanLines(IList<string> source)
        {
            List<string> lines = new List<string>();
            if (source == null) return lines;
            for (int i = 0; i < source.Count; i++)
            {
                string line = Clean(source[i]);
                if (line.Length > 0) lines.Add(line);
            }
            return lines;
        }
    }
}
