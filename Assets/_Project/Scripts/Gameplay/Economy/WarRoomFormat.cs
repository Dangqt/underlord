using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>Colour tone of a War Room element (mapped to Unity colours by the screens; never the only signal).</summary>
    public enum WarTone
    {
        None = 0,
        Cream = 1,
        Amber = 2,
        Muted = 3,
        Red = 4,
        Green = 5,
        Neutral = 6
    }

    /// <summary>
    /// Pure, engine-free copy + formatting for the War Room screens (L5-L7; docs/narrative/hud-spec.md
    /// section 21, copy from docs/narrative/level5-7-statewide.md). No UnityEngine references and no
    /// Underlord.Core types — only strings, ints, floats and lists (BCL only), so it compiles and is
    /// unit-testable anywhere.
    ///
    /// Assembly note: this file lives under Scripts/Gameplay/Economy/ and therefore compiles into
    /// UL.Gameplay (namespace Underlord.UI, like TickReportFormat.cs). UL.Tests.EditMode references
    /// UL.Core + UL.Gameplay (not UL.UI), so the EditMode tests can see it directly; UL.UI
    /// (WarRoomUI / CrisisModalUI) references UL.Gameplay and uses it too.
    ///
    /// Every function here only formats numbers/words handed in by the caller; the screens read the
    /// real state from GameManager and never write it. Words come with every colour: no state,
    /// direction or risk is colour-only.
    /// </summary>
    public static class WarRoomFormat
    {
        // ================================================================== shared frame (21.0)

        public const string Title = "War Room";
        public const string Hint = "[1-6] tab · [Up/Down] row · [A/D] act · [Enter] confirm · [Esc] close";
        public const int TabCount = 6;
        public const int TabLieutenants = 0;
        public const int TabCivic = 1;
        public const int TabConvoys = 2;
        public const int TabMarket = 3;
        public const int TabFronts = 4;
        public const int TabQuests = 5;

        public static readonly string[] TabLabels = { "1 Lieutenants", "2 Civic", "3 Convoys", "4 Market", "5 Fronts", "6 Quests" };

        /// <summary>Tab strip text: "&gt; 1 Lieutenants" while active (the "&gt; " marker, amber in the UI), else "1 Lieutenants".</summary>
        public static string TabLabel(int tabIndex, bool active)
        {
            string label = tabIndex >= 0 && tabIndex < TabLabels.Length ? TabLabels[tabIndex] : "";
            return active ? "> " + label : label;
        }

        /// <summary>Page title word for a tab index ("Lieutenants" ... "Quests"), "" when out of range.</summary>
        public static string TabWord(int tabIndex)
        {
            switch (tabIndex)
            {
                case TabLieutenants: return "Lieutenants";
                case TabCivic: return "Civic";
                case TabConvoys: return "Convoys";
                case TabMarket: return "Market";
                case TabFronts: return "Fronts";
                case TabQuests: return "Quests";
                default: return "";
            }
        }

        /// <summary>Whole dollars with a leading "$" and invariant thousands separators: "$1,234", "-$150".</summary>
        public static string Money(int dollars)
        {
            long value = dollars;
            if (value < 0) return "-$" + (-value).ToString("N0", CultureInfo.InvariantCulture);
            return "$" + value.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>Signed whole dollars: "+$48", "-$12", "+$0".</summary>
        public static string SignedMoney(int amount)
        {
            if (amount < 0) return "-$" + (-(long)amount).ToString("N0", CultureInfo.InvariantCulture);
            return "+$" + amount.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Turns a Core failure message into the panel error line: empty stays "", the two cash
        /// shortfalls become the hud-spec copy ("Not enough clean cash — need $20, have $8."), any
        /// other message gets a capital first letter and a trailing period.
        /// </summary>
        public static string ErrorLine(string coreError)
        {
            string text = coreError == null ? "" : coreError.Trim();
            if (text.Length == 0) return "";
            if (text.StartsWith("insufficient clean cash: ", StringComparison.Ordinal))
            {
                text = "Not enough clean cash — " + text.Substring("insufficient clean cash: ".Length);
            }
            else if (text.StartsWith("insufficient dirty cash: ", StringComparison.Ordinal))
            {
                text = "Not enough dirty cash — " + text.Substring("insufficient dirty cash: ".Length);
            }
            else
            {
                text = char.ToUpperInvariant(text[0]) + text.Substring(1);
            }
            if (!text.EndsWith(".", StringComparison.Ordinal)) text += ".";
            return text;
        }

        // ================================================================== lieutenants (21.1)

        public const int LtMaxRows = 8;
        public const int LtDevotedMin = 60;
        public const int LtRestlessMin = 30;
        public const int LtFilterCount = 3;
        public const int LtFilterAll = 0;
        public const int LtFilterUnassigned = 1;
        public const int LtFilterAssigned = 2;
        public const string LtEmptyLine = "No lieutenants on the payroll yet — hire a hand and give them a crew.";

        public static readonly string[] LtFilterNames = { "All", "Unassigned", "Assigned" };

        /// <summary>Display name for a Core lieutenant archetype id ("bookkeeper" -> "Bookkeeper"), else the raw id.</summary>
        public static string ArchetypeName(string archetypeId)
        {
            switch (archetypeId)
            {
                case "bookkeeper": return "Bookkeeper";
                case "enforcer": return "Enforcer";
                case "connector": return "Connector";
                case "chemist": return "Chemist";
                case "driver": return "Driver";
                case "muscle": return "Muscle";
                default: return archetypeId ?? "";
            }
        }

        /// <summary>
        /// State word for a lieutenant row: Quit / Betrayed / Unassigned from the Core status;
        /// an active lieutenant reads the loyalty band: Devoted &gt;= 60, Restless 30-59, Mutinous &lt; 30.
        /// </summary>
        public static string LieutenantStatusWord(string status, int loyalty)
        {
            switch (status)
            {
                case "quit": return "Quit";
                case "betrayed": return "Betrayed";
                case "unassigned": return "Unassigned";
                default:
                    if (loyalty >= LtDevotedMin) return "Devoted";
                    if (loyalty >= LtRestlessMin) return "Restless";
                    return "Mutinous";
            }
        }

        public static WarTone LieutenantStatusTone(string status, int loyalty)
        {
            switch (status)
            {
                case "quit": return WarTone.Muted;
                case "betrayed": return WarTone.Red;
                case "unassigned": return WarTone.Muted;
                default:
                    if (loyalty >= LtDevotedMin) return WarTone.Green;
                    if (loyalty >= LtRestlessMin) return WarTone.Amber;
                    return WarTone.Red;
            }
        }

        /// <summary>"Della Mae Hobbs · Bookkeeper" (tolerates either part being empty).</summary>
        public static string LieutenantNameLine(string name, string archetypeId)
        {
            string n = (name ?? "").Trim();
            string a = ArchetypeName((archetypeId ?? "").Trim());
            if (n.Length == 0) return a;
            if (a.Length == 0) return n;
            return n + " · " + a;
        }

        /// <summary>"Unassigned" when the city is empty, else "Ashford" or "Ashford · Downtown".</summary>
        public static string LieutenantCityLine(string cityName, string districtName)
        {
            string c = (cityName ?? "").Trim();
            string d = (districtName ?? "").Trim();
            if (c.Length == 0) return "Unassigned";
            if (d.Length == 0) return c;
            return c + " · " + d;
        }

        /// <summary>"Morale 62 · Loyalty 70 · Grudge 12" (clamped 0..100).</summary>
        public static string LieutenantStatsLine(int morale, int loyalty, int grudge)
        {
            return "Morale " + Clamp100(morale).ToString(CultureInfo.InvariantCulture)
                + " · Loyalty " + Clamp100(loyalty).ToString(CultureInfo.InvariantCulture)
                + " · Grudge " + Clamp100(grudge).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>"$20/day" or "No wage" for wage 0 or less.</summary>
        public static string LieutenantWageLine(int wagePerDay)
        {
            return wagePerDay > 0 ? "$" + wagePerDay.ToString(CultureInfo.InvariantCulture) + "/day" : "No wage";
        }

        /// <summary>"Wage $14 · Morale 62 · Loyalty 70 · Grudge 12".</summary>
        public static string LieutenantSummaryLine(int wagePerDay, int morale, int loyalty, int grudge)
        {
            string wage = wagePerDay > 0 ? "$" + wagePerDay.ToString(CultureInfo.InvariantCulture) : "none";
            string text = "Wage " + wage + " · Morale " + Clamp100(morale).ToString(CultureInfo.InvariantCulture)
                + " · Loyalty " + Clamp100(loyalty).ToString(CultureInfo.InvariantCulture)
                + " · Grudge " + Clamp100(grudge).ToString(CultureInfo.InvariantCulture);
            return text;
        }

        /// <summary>"26 lieutenants · 9 unassigned · page 1 / 4".</summary>
        public static string LieutenantHeader(int total, int unassigned, int page, int pageCount)
        {
            int t = total < 0 ? 0 : total;
            int u = unassigned < 0 ? 0 : unassigned;
            int p = page < 1 ? 1 : page;
            int c = pageCount < 1 ? 1 : pageCount;
            return t.ToString(CultureInfo.InvariantCulture) + (t == 1 ? " lieutenant" : " lieutenants")
                + " · " + u.ToString(CultureInfo.InvariantCulture) + " unassigned"
                + " · page " + p.ToString(CultureInfo.InvariantCulture) + " / " + c.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Number of pages for a list of `count` rows at `perPage` rows per page (at least 1).</summary>
        public static int PageCount(int count, int perPage)
        {
            if (perPage <= 0) return 1;
            if (count <= 0) return 1;
            return (count + perPage - 1) / perPage;
        }

        /// <summary>
        /// Red alert banner for an active lieutenant whose loyalty is under 30: "Betrayal risk:
        /// Ollie Strickland is Mutinous (loyalty 18) — pay him or move the stock."; "" otherwise.
        /// </summary>
        public static string BetrayalRiskLine(string name, bool active, int loyalty)
        {
            if (!active || loyalty >= LtRestlessMin) return "";
            string n = (name ?? "").Trim();
            if (n.Length == 0) n = "A lieutenant";
            return "Betrayal risk: " + n + " is " + LieutenantStatusWord("active", loyalty) + " (loyalty "
                + Clamp100(loyalty).ToString(CultureInfo.InvariantCulture) + ") — pay them or move the stock.";
        }

        /// <summary>"DEFECTION: Ollie Strickland is talking to Iron Hogs MC." (faction empty -> "a rival crew").</summary>
        public static string DefectionLine(string name, string factionName)
        {
            string n = (name ?? "").Trim();
            if (n.Length == 0) n = "A lieutenant";
            string f = (factionName ?? "").Trim();
            if (f.Length == 0) f = "a rival crew";
            return "DEFECTION: " + n + " is talking to " + f + ".";
        }

        /// <summary>"Assign to Red Mesa" (or "Assign" when no city is known).</summary>
        public static string AssignActionLine(string cityName)
        {
            string c = (cityName ?? "").Trim();
            return c.Length == 0 ? "Assign" : "Assign to " + c;
        }

        /// <summary>"Pay $20 clean" (wage 0 -> "Pay").</summary>
        public static string PayActionLine(int wagePerDay)
        {
            return wagePerDay > 0 ? "Pay $" + wagePerDay.ToString(CultureInfo.InvariantCulture) + " clean" : "Pay";
        }

        /// <summary>"Dismiss Della Mae? [Enter] yes · [Esc] no".</summary>
        public static string DismissConfirmLine(string name)
        {
            string n = (name ?? "").Trim();
            if (n.Length == 0) n = "this lieutenant";
            return "Dismiss " + n + "? [Enter] yes · [Esc] no";
        }

        /// <summary>"Filter: All" / "Filter: Unassigned" / "Filter: Assigned" (index clamped).</summary>
        public static string FilterLine(int filter)
        {
            int f = filter < 0 ? 0 : (filter >= LtFilterNames.Length ? LtFilterNames.Length - 1 : filter);
            return "Filter: " + LtFilterNames[f];
        }

        /// <summary>Empty-page line: "Everyone is on a city." / "Nobody is unassigned." / the general empty line.</summary>
        public static string FilterEmptyLine(int filter)
        {
            if (filter == LtFilterAssigned) return "Everyone is on a city.";
            if (filter == LtFilterUnassigned) return "Nobody is unassigned.";
            return LtEmptyLine;
        }

        /// <summary>
        /// The action line under the selected row: active -> "[P] Pay $20 clean · [X] dismiss" (or
        /// the confirm prompt while dismissing); unassigned/quit -> "[A] Assign to Red Mesa".
        /// </summary>
        public static string LieutenantActionLine(string status, int wagePerDay, string assignCityName, bool confirmingDismiss, string name)
        {
            if (confirmingDismiss) return DismissConfirmLine(name);
            if (status == "active") return "[P] " + PayActionLine(wagePerDay) + " · [X] dismiss";
            return "[A] " + AssignActionLine(assignCityName);
        }

        // ================================================================== civic pillars (21.2)

        public const int PillarListeningMin = 25;
        public const int PillarPocketMin = 50;
        public const int PillarFavorMax = 100;
        public const int PillarCount = 4;
        public const int PillarMenuOptions = 3;
        public static readonly string[] PillarOrder = { "sheriff", "judge", "mayor", "union_boss" };

        /// <summary>Display name: sheriff -> Sheriff, judge -> District Judge, mayor -> Mayor, union_boss -> Union Boss.</summary>
        public static string PillarName(string pillarId)
        {
            switch (pillarId)
            {
                case "sheriff": return "Sheriff";
                case "judge": return "District Judge";
                case "mayor": return "Mayor";
                case "union_boss": return "Union Boss";
                default: return pillarId ?? "";
            }
        }

        /// <summary>Favor band word: Cold 0-24, Listening 25-49, In your pocket 50-100.</summary>
        public static string PillarStateWord(int favor)
        {
            if (favor >= PillarPocketMin) return "In your pocket";
            if (favor >= PillarListeningMin) return "Listening";
            return "Cold";
        }

        public static WarTone PillarStateTone(int favor)
        {
            if (favor >= PillarPocketMin) return WarTone.Green;
            if (favor >= PillarListeningMin) return WarTone.Amber;
            return WarTone.Muted;
        }

        /// <summary>"Sheriff · Listening".</summary>
        public static string PillarRowLine(string pillarId, int favor)
        {
            return PillarName(pillarId) + " · " + PillarStateWord(favor);
        }

        /// <summary>"Favor 47 / 50" (favor clamped 0..100, the 50 is the threshold where the favor turns active).</summary>
        public static string PillarFavorLine(int favor)
        {
            return "Favor " + Clamp100(favor).ToString(CultureInfo.InvariantCulture) + " / " + PillarPocketMin.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Favor bar fill 0..1 (favor / 100, clamped).</summary>
        public static float PillarFavorFraction(int favor)
        {
            if (favor <= 0) return 0f;
            if (favor >= PillarFavorMax) return 1f;
            return favor / (float)PillarFavorMax;
        }

        /// <summary>"Ashford — civic pillars".</summary>
        public static string PillarHeader(string cityName)
        {
            return (cityName ?? "") + " — civic pillars";
        }

        /// <summary>Role line copy per pillar.</summary>
        public static string PillarRoleLine(string pillarId)
        {
            switch (pillarId)
            {
                case "sheriff": return "County law, the night patrol roster, and a memory for faces.";
                case "judge": return "The docket, the bench, and whose book gets thrown at whom.";
                case "mayor": return "City Hall, the contracts and the permits nobody reads twice.";
                case "union_boss": return "The docks, the trucks and the men who move what's on them.";
                default: return "";
            }
        }

        /// <summary>Benefit line shown once the pillar is friendly (favor &gt;= 50).</summary>
        public static string PillarBenefitLine(string pillarId)
        {
            switch (pillarId)
            {
                case "sheriff": return "Heat decays faster — night patrols turn a blind eye.";
                case "judge": return "Jail drops from 8 → 4 ticks; IRS seizures take less (20% → 10%).";
                case "mayor": return "Site income +5% in that city.";
                case "union_boss": return "Protection & contraband yield +10% (envelopes and Hot Parts).";
                default: return "";
            }
        }

        /// <summary>"No favors on the books in Red Mesa yet — every desk starts Cold."</summary>
        public static string PillarEmptyLine(string cityName)
        {
            string c = string.IsNullOrEmpty(cityName) ? "this city" : cityName;
            return "No favors on the books in " + c + " yet — every desk starts Cold.";
        }

        /// <summary>"The Sheriff is already in your pocket." (friendly pillar; the action menu is non-interactable).</summary>
        public static string PillarPocketLine(string pillarId)
        {
            return "The " + PillarName(pillarId) + " is already in your pocket.";
        }

        /// <summary>The real Core action line: "Bribe — $100 dirty · favor +25".</summary>
        public static string PillarBribeLine(int costDirty, int favorGain)
        {
            return "Bribe — $" + costDirty.ToString(CultureInfo.InvariantCulture) + " dirty · favor +" + favorGain.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>"[1] Bribe — $100 dirty" (numbered action line for the selected row).</summary>
        public static string PillarActionLine(int costDirty)
        {
            return "[1] Bribe — $" + costDirty.ToString(CultureInfo.InvariantCulture) + " dirty";
        }

        /// <summary>
        /// Narrative bribe-menu FLAVOUR lines for a pillar (option 0..2): Donate / Favor / Leverage.
        /// They are not actions: the landed Core exposes one bribe action (TryBribePillar, flat
        /// pillarBribeCost dirty cash -> +pillarBribeFavorGain favor) and the screen calls that via
        /// PillarActionLine / PillarBribeLine. Every line ends with " (flavour)" so it is never
        /// mistaken for a price the Core charges.
        /// </summary>
        public static string PillarMenuLine(string pillarId, int option)
        {
            string donate;
            string favor;
            string leverage;
            switch (pillarId)
            {
                case "sheriff":
                    donate = "[Donate] Campaign fund (flavour)";
                    favor = "[Favor] Forgive the casino marker (flavour)";
                    leverage = "[Leverage] A quiet word about a rival (flavour)";
                    break;
                case "judge":
                    donate = "[Donate] Campaign fund (flavour)";
                    favor = "[Favor] Forgive the riverboat marker (flavour)";
                    leverage = "[Leverage] That file from the courthouse (flavour)";
                    break;
                case "mayor":
                    donate = "[Donate] Campaign fund (flavour)";
                    favor = "[Favor] A board seat for a nephew (flavour)";
                    leverage = "[Leverage] The union-fixed vote (flavour)";
                    break;
                case "union_boss":
                    donate = "[Donate] Strike fund (flavour)";
                    favor = "[Favor] Hire his brother-in-law (flavour)";
                    leverage = "[Leverage] Quiet about the pension (flavour)";
                    break;
                default:
                    return "";
            }
            switch (option)
            {
                case 0: return donate;
                case 1: return favor;
                case 2: return leverage;
                default: return "";
            }
        }

        /// <summary>"Requires Level 3" (city header for a locked city).</summary>
        public static string RequiresLevelLine(int unlockLevel)
        {
            return "Requires Level " + (unlockLevel < 1 ? 1 : unlockLevel).ToString(CultureInfo.InvariantCulture);
        }

        // ================================================================== convoys (21.3)

        public const int ConvoyMaxRows = 6;
        public const int ConvoyWeighChoices = 3;
        public const string ConvoyEmptyLine = "No convoys on the road. Dispatch one from a city you own.";
        public const string ConvoyNoRouteLine = "No route yet — take a city at the other end first.";
        public const string ConvoyAllDriversOutLine = "All the drivers are out. Wait for one to arrive.";
        public const string WeighText = "State troopers are inspecting trucks on the highway. Choose:";
        public const string WeighAutoNote = "Core rolls the inspection as the convoy reaches the station.";
        public const string WeighResultClear = "The trooper waves the truck through.";
        public const string WeighResultTurnedBack = "The convoy turns back — ETA +1 tick.";
        public const string WeighResultImpounded = "The convoy is impounded — cargo lost.";

        /// <summary>"Millport → Ashford".</summary>
        public static string ConvoyRouteLine(string fromName, string toName)
        {
            return (fromName ?? "") + " → " + (toName ?? "");
        }

        /// <summary>"Sealed Packs ×6".</summary>
        public static string ConvoyCargoLine(string productName, int units)
        {
            return (productName ?? "") + " ×" + (units < 1 ? 1 : units).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>"ETA 3 ticks" / "ETA 1 tick" / "Arrived" (0 or less).</summary>
        public static string ConvoyEtaLine(int ticksLeft)
        {
            if (ticksLeft <= 0) return "Arrived";
            return "ETA " + ticksLeft.ToString(CultureInfo.InvariantCulture) + (ticksLeft == 1 ? " tick" : " ticks");
        }

        /// <summary>Risk word from the 0..1 route risk: Low &lt; 0.25, Medium &lt; 0.5, else High.</summary>
        public static string ConvoyRiskWord(float risk)
        {
            if (float.IsNaN(risk) || risk < 0.25f) return "Low";
            if (risk < 0.5f) return "Medium";
            return "High";
        }

        /// <summary>"Risk Medium".</summary>
        public static string ConvoyRiskLine(float risk)
        {
            return "Risk " + ConvoyRiskWord(risk);
        }

        public static WarTone ConvoyRiskTone(float risk)
        {
            if (float.IsNaN(risk) || risk < 0.25f) return WarTone.Green;
            if (risk < 0.5f) return WarTone.Amber;
            return WarTone.Red;
        }

        /// <summary>Status word: en_route -> "On the road", arrived -> "Arrived", intercepted -> "Intercepted"; anything else echoed.</summary>
        public static string ConvoyStatusWord(string status)
        {
            switch (status)
            {
                case "en_route": return "On the road";
                case "arrived": return "Arrived";
                case "intercepted": return "Intercepted";
                default: return status ?? "";
            }
        }

        /// <summary>"Millport → Ashford · Sealed Packs ×6 · ETA 3 ticks · Risk Medium · On the road".</summary>
        public static string ConvoyRowLine(string fromName, string toName, string productName, int units, int etaTicks, float risk, string status)
        {
            return ConvoyRouteLine(fromName, toName) + " · " + ConvoyCargoLine(productName, units) + " · "
                + ConvoyEtaLine(etaTicks) + " · " + ConvoyRiskLine(risk) + " · " + ConvoyStatusWord(status);
        }

        /// <summary>"Convoys · 2 on the road · 1 at a weigh station".</summary>
        public static string ConvoySummary(int onRoad, int atWeighStation)
        {
            int r = onRoad < 0 ? 0 : onRoad;
            int w = atWeighStation < 0 ? 0 : atWeighStation;
            return "Convoys · " + r.ToString(CultureInfo.InvariantCulture) + " on the road · "
                + w.ToString(CultureInfo.InvariantCulture) + " at a weigh station";
        }

        /// <summary>"Dispatch: Millport → Ashford · Sealed Packs ×6 · ETA 4 ticks · Risk Medium".</summary>
        public static string DispatchSummaryLine(string fromName, string toName, string productName, int units, int etaTicks, float risk)
        {
            return "Dispatch: " + ConvoyRouteLine(fromName, toName) + " · " + ConvoyCargoLine(productName, units)
                + " · " + ConvoyEtaLine(etaTicks) + " · " + ConvoyRiskLine(risk);
        }

        public static string DispatchFromLine(string cityName) { return "From: " + (cityName ?? ""); }
        public static string DispatchToLine(string cityName) { return "To: " + (cityName ?? ""); }
        public static string DispatchProductLine(string productName) { return "Product: " + (productName ?? ""); }
        public static string DispatchUnitsLine(int units) { return "Units: " + (units < 1 ? 1 : units).ToString(CultureInfo.InvariantCulture); }
        public const string DispatchConfirmLabel = "Dispatch";

        /// <summary>"Weigh station — Sealed Packs ×6".</summary>
        public static string WeighTitle(string productName, int units)
        {
            return "Weigh station — " + ConvoyCargoLine(productName, units);
        }

        /// <summary>The three hud-spec section 21.3 weigh options; choice 0 carries the fine ($).</summary>
        public static string WeighOptionLine(int choice, int fine)
        {
            switch (choice)
            {
                case 0: return "[1] Bribe the trooper ($" + (fine < 0 ? 0 : fine).ToString(CultureInfo.InvariantCulture) + ")";
                case 1: return "[2] Turn back (lose 1 tick)";
                case 2: return "[3] Run it (risk confiscation)";
                default: return "";
            }
        }

        // ================================================================== market board (21.4)

        public const int MarketMaxRows = 8;
        public const float MarketRisingAbove = 1.005f;
        public const float MarketFallingBelow = 0.995f;
        public const string MarketEmptyLine = "Nothing on the board yet — the market is steady.";

        /// <summary>"Market · Ashford".</summary>
        public static string MarketHeader(string cityName)
        {
            return "Market · " + (cityName ?? "");
        }

        /// <summary>Arrow word: "▲" above 1.005, "▼" below 0.995, "—" steady (1.0 = steady).</summary>
        public static string DemandArrow(float modifier)
        {
            if (float.IsNaN(modifier) || Math.Abs(modifier - 1f) < 0.005f) return "—";
            return modifier > 1f ? "▲" : "▼";
        }

        /// <summary>"rising" / "falling" / "steady".</summary>
        public static string DemandWord(float modifier)
        {
            if (float.IsNaN(modifier) || Math.Abs(modifier - 1f) < 0.005f) return "steady";
            return modifier > 1f ? "rising" : "falling";
        }

        /// <summary>"+15%" / "-20%" / "" for steady (percent = (modifier - 1) * 100, rounded half away from zero).</summary>
        public static string DemandPercent(float modifier)
        {
            if (float.IsNaN(modifier) || Math.Abs(modifier - 1f) < 0.005f) return "";
            int percent = (int)Math.Round((modifier - 1f) * 100f, MidpointRounding.AwayFromZero);
            if (percent == 0) return "";
            return (percent > 0 ? "+" : "-") + Math.Abs(percent).ToString(CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>"▲ rising +15%" / "▼ falling -20%" / "— steady".</summary>
        public static string MarketDemandLine(float modifier)
        {
            string word = DemandWord(modifier);
            if (word == "steady") return "— steady";
            return DemandArrow(modifier) + " " + word + " " + DemandPercent(modifier);
        }

        /// <summary>"Herb ▲ rising +12%" / "Pods — steady".</summary>
        public static string MarketRowLine(string productName, float modifier)
        {
            return (productName ?? "") + " " + MarketDemandLine(modifier);
        }

        /// <summary>
        /// Row line plus the optional craze tag and saturation note: "Herb ▲ rising +12% · Craze: Munchies · Saturated".
        /// (Core has no city-level craze/saturation state yet; the screen passes empty/false.)
        /// </summary>
        public static string MarketRowLine(string productName, float modifier, string crazeTag, bool saturated)
        {
            string line = MarketRowLine(productName, modifier);
            if (!string.IsNullOrEmpty(crazeTag)) line += " · Craze: " + crazeTag;
            if (saturated) line += " · Saturated";
            return line;
        }

        public static WarTone MarketTone(float modifier)
        {
            string word = DemandWord(modifier);
            if (word == "rising") return WarTone.Amber;
            if (word == "falling") return WarTone.Muted;
            return WarTone.Cream;
        }

        // ================================================================== fronts & perks (21.5)

        public const int FrontMaxRows = 10;
        public const string FrontsEmptyLine = "No fronts yet — buy your first business and its perk turns on.";
        public const string FrontsAllActiveLine = "All 10 perks active.";

        /// <summary>The ten front perks in level5-7-statewide.md section 3 order.</summary>
        public static readonly string[] PerkOrder =
        {
            "perk_happy_hour", "perk_no_tell", "perk_bulk_supply", "perk_green_thumb", "perk_house_edge",
            "perk_rare_pulls", "perk_squeeze", "perk_smooth_pull", "perk_velvet_rope", "perk_clean_titles"
        };

        public static string PerkName(string perkId)
        {
            switch (perkId)
            {
                case "perk_happy_hour": return "Happy Hour";
                case "perk_no_tell": return "No-Tell Motel";
                case "perk_bulk_supply": return "Bulk Supply";
                case "perk_green_thumb": return "Green Thumb";
                case "perk_house_edge": return "House Edge";
                case "perk_rare_pulls": return "Rare Pulls";
                case "perk_squeeze": return "The Squeeze";
                case "perk_smooth_pull": return "Smooth Pull";
                case "perk_velvet_rope": return "Velvet Rope";
                case "perk_clean_titles": return "Clean Titles";
                default: return perkId ?? "";
            }
        }

        /// <summary>One-line HUD copy for a perk (level5-7-statewide.md section 3).</summary>
        public static string PerkHudCopy(string perkId)
        {
            switch (perkId)
            {
                // Copy aligned to FrontPerkRules (Core maths; the perkValue defaults are in the comment there):
                case "perk_happy_hour": return "Happy Hour · +1 income/tick per owned site";
                case "perk_no_tell": return "No-Tell · audit heat gain -20%";
                case "perk_bulk_supply": return "Bulk Supply · ingredient cost -10%";
                case "perk_green_thumb": return "Green Thumb · +0.05 production quality";
                case "perk_house_edge": return "House Edge · +2 income/tick, same-kind sites";
                case "perk_rare_pulls": return "Rare Pulls · +1 unit/day";
                case "perk_squeeze": return "The Squeeze · +1 income/tick, same-kind sites";
                case "perk_smooth_pull": return "Smooth Pull · +1 Heat decay/day";
                case "perk_velvet_rope": return "Velvet Rope · +$100 dirty cap";
                case "perk_clean_titles": return "Clean Titles · +1 integrity/day per site";
                default: return "";
            }
        }

        /// <summary>Owner-facing benefit text for a perk (detail line).</summary>
        public static string PerkBenefit(string perkId)
        {
            switch (perkId)
            {
                case "perk_happy_hour": return "Every owned site in that city earns +1 income per tick.";
                case "perk_no_tell": return "The front desk forgets faces: audit heat daily gain ×0.8 (-20%) in that city.";
                case "perk_bulk_supply": return "Hardware ingredients cost 10% less (-floor(cost × 0.10)) in that city.";
                case "perk_green_thumb": return "Production in that city runs greener: +0.05 quality on what it makes.";
                case "perk_house_edge": return "Owned sites of the same kind in that city earn +2 income per tick.";
                case "perk_rare_pulls": return "That city produces +1 extra unit per day.";
                case "perk_squeeze": return "Owned sites of the same kind in that city earn +1 income per tick.";
                case "perk_smooth_pull": return "Heat decays +1 faster per day in that city.";
                case "perk_velvet_rope": return "While you own no laundering front, the dirty-cash ceiling is $100 higher.";
                case "perk_clean_titles": return "Every owned site in that city regains +1 integrity per day (up to its max).";
                default: return "";
            }
        }

        public static WarTone FrontStateTone(bool active)
        {
            return active ? WarTone.Amber : WarTone.Muted;
        }

        /// <summary>"Fronts &amp; perks · 6 of 10 active".</summary>
        public static string FrontHeader(int active, int total)
        {
            int a = active < 0 ? 0 : active;
            int t = total < 0 ? 0 : total;
            return "Fronts & perks · " + a.ToString(CultureInfo.InvariantCulture) + " of " + t.ToString(CultureInfo.InvariantCulture) + " active";
        }

        /// <summary>
        /// Row headline: active -> "The Rusty Spur — Active · Happy Hour · +1 income/tick per owned site"
        /// (business, state word, perk name + HUD copy); locked -> "Card Room — Locked".
        /// </summary>
        public static string FrontRowLine(string businessName, string perkId, bool active)
        {
            string b = (businessName ?? "").Trim();
            if (!active) return b + " — Locked";
            string hud = PerkHudCopy(perkId);
            string name = PerkName(perkId);
            return b + " — Active · " + (hud.Length > 0 ? hud : name);
        }

        /// <summary>Detail line: active -> the owner-facing benefit; locked -> "Locked — own a Card Room".</summary>
        public static string FrontDetailLine(string perkId, bool active, string requiredBusinessName)
        {
            if (active) return PerkBenefit(perkId);
            string req = (requiredBusinessName ?? "").Trim();
            if (req.Length == 0) req = "front";
            if (req.StartsWith("The ", StringComparison.Ordinal)) return "Locked — own " + req;
            return "Locked — own a " + req;
        }

        // ================================================================== crisis modal (21.6)

        public const int CrisisChoiceCount = 2;
        public const string CrisisHint = "[1] / [2] choose";

        /// <summary>"CRISIS · The Missing Skid" (title falls back to the crisis id when the title is empty).</summary>
        public static string CrisisTitle(string title, string crisisId = "")
        {
            string t = (title ?? "").Trim();
            if (t.Length == 0) t = (crisisId ?? "").Trim();
            return t.Length == 0 ? "CRISIS" : "CRISIS · " + t;
        }

        /// <summary>
        /// Visible stakes from a Core CrisisEffect: "-$150 clean · no Heat · morale +1". Zero money
        /// deltas are omitted, zero Heat reads "no Heat"; the rest follow the sign of the number.
        /// </summary>
        public static string CrisisStakesText(int cleanCash, int dirtyCash, int heat, int auditHeat, int morale, int siteIntegrity, int unitLoss)
        {
            List<string> parts = new List<string>();
            if (cleanCash != 0) parts.Add(SignedMoney(cleanCash) + " clean");
            if (dirtyCash != 0) parts.Add(SignedMoney(dirtyCash) + " dirty");
            parts.Add(heat == 0 ? "no Heat" : "Heat " + SignedNumber(heat));
            if (auditHeat != 0) parts.Add("audit heat " + SignedNumber(auditHeat));
            if (morale != 0) parts.Add("morale " + SignedNumber(morale));
            if (siteIntegrity != 0) parts.Add("site integrity " + SignedNumber(siteIntegrity));
            if (unitLoss != 0) parts.Add("units " + SignedNumber(-Math.Abs(unitLoss)));
            return string.Join(" · ", parts.ToArray());
        }

        /// <summary>"[Pay the bond] -$150 clean · no Heat · morale +1" (the choice's label + its visible stakes).</summary>
        public static string CrisisChoiceLine(string choiceText, int cleanCash, int dirtyCash, int heat, int auditHeat, int morale, int siteIntegrity, int unitLoss)
        {
            string label = (choiceText ?? "").Trim();
            string stakes = CrisisStakesText(cleanCash, dirtyCash, heat, auditHeat, morale, siteIntegrity, unitLoss);
            if (label.Length == 0) return stakes;
            return label + " " + stakes;
        }

        // ================================================================== faction quests (21.7)

        public const int QuestMaxRows = 4;
        public const string QuestsEmptyLine = "No faction work on the books yet — talk to a fixer.";
        public const string QuestClaimActionLine = "[Enter] Claim";

        /// <summary>Faction display names for the shipped ids ("reds" -> "Reds", "iron_hogs" -> "Iron Hogs MC"), else the raw id.</summary>
        public static string FactionName(string factionId)
        {
            switch (factionId)
            {
                case "reds": return "Reds";
                case "iron_hogs": return "Iron Hogs MC";
                default: return factionId ?? "";
            }
        }

        /// <summary>Quest row state word: locked -> Locked, available -> Available, active -> Active, completed/claimed -> Done.</summary>
        public static string QuestStateWord(string state)
        {
            switch (state)
            {
                case "locked": return "Locked";
                case "available": return "Available";
                case "active": return "Active";
                case "completed": return "Done";
                case "claimed": return "Done";
                default: return state ?? "";
            }
        }

        public static WarTone QuestStateTone(string state)
        {
            switch (state)
            {
                case "locked": return WarTone.Muted;
                case "active": return WarTone.Amber;
                case "completed": return WarTone.Green;
                case "claimed": return WarTone.Cream;
                default: return WarTone.Cream;
            }
        }

        /// <summary>"Active · The Missing Barrel" (state word + title).</summary>
        public static string QuestRowLine(string state, string title)
        {
            string t = (title ?? "").Trim();
            string w = QuestStateWord(state);
            return t.Length == 0 ? w : w + " · " + t;
        }

        /// <summary>"Reward: $100 dirty · +5 Respect" (zero parts omitted; "No reward" when everything is zero).</summary>
        public static string QuestRewardLine(int cleanCash, int dirtyCash, int respect, int heatRelief, int auditRelief)
        {
            List<string> parts = new List<string>();
            if (cleanCash > 0) parts.Add("$" + cleanCash.ToString(CultureInfo.InvariantCulture) + " clean");
            if (dirtyCash > 0) parts.Add("$" + dirtyCash.ToString(CultureInfo.InvariantCulture) + " dirty");
            if (respect > 0) parts.Add("+" + respect.ToString(CultureInfo.InvariantCulture) + " Respect");
            if (heatRelief > 0) parts.Add("Heat -" + heatRelief.ToString(CultureInfo.InvariantCulture));
            if (auditRelief > 0) parts.Add("audit heat -" + auditRelief.ToString(CultureInfo.InvariantCulture));
            if (parts.Count == 0) return "No reward";
            return "Reward: " + string.Join(" · ", parts.ToArray());
        }

        /// <summary>
        /// Detail line for a quest row: locked -> ""; active -> "&lt;objective&gt; · Progress 3 / 10 · Reward: …";
        /// completed -> "Ready to claim · Reward: …"; claimed -> "Reward claimed".
        /// </summary>
        public static string QuestDetailLine(string state, string objective, int progress, int target,
            int rewardClean, int rewardDirty, int rewardRespect, int rewardHeatRelief, int rewardAuditRelief)
        {
            string reward = QuestRewardLine(rewardClean, rewardDirty, rewardRespect, rewardHeatRelief, rewardAuditRelief);
            switch (state)
            {
                case "locked":
                    return "";
                case "active":
                {
                    string obj = (objective ?? "").Trim();
                    string prog = "Progress " + Math.Max(0, progress).ToString(CultureInfo.InvariantCulture) + " / " + Math.Max(0, target).ToString(CultureInfo.InvariantCulture);
                    return (obj.Length > 0 ? obj + " · " : "") + prog + " · " + reward;
                }
                case "completed":
                    return "Ready to claim · " + reward;
                case "claimed":
                    return "Reward claimed";
                default:
                    return reward;
            }
        }

        /// <summary>"Reds — 2 of 4 done".</summary>
        public static string QuestFactionHeader(string factionName, int done, int total)
        {
            int d = done < 0 ? 0 : done;
            int t = total < 0 ? 0 : total;
            return (factionName ?? "") + " — " + d.ToString(CultureInfo.InvariantCulture) + " of " + t.ToString(CultureInfo.InvariantCulture) + " done";
        }

        /// <summary>"Reds questline complete."</summary>
        public static string QuestlineCompleteLine(string factionName)
        {
            return (factionName ?? "") + " questline complete.";
        }

        // ================================================================== helpers

        private static string SignedNumber(int value)
        {
            return (value >= 0 ? "+" : "-") + Math.Abs((long)value).ToString(CultureInfo.InvariantCulture);
        }

        private static int Clamp100(int value)
        {
            if (value < 0) return 0;
            if (value > 100) return 100;
            return value;
        }
    }
}
